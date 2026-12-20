"""
Python-мост: Unity (планшет, Wi-Fi) ⇄ этот ноутбук ⇄ Dobot Magician Lite (USB).

Запуск:
    python bridge.py            # драйвер из config.json ("mock" по умолчанию)
    python bridge.py --mock     # принудительно без робота
    python bridge.py --driver dll --port COM5

Протокол (JSON по WebSocket, порт 8765):
  Unity → мост:
    {"type":"hello","client":"unity"}
    {"type":"draw","id":"s4_draw_sun","speed":40,"strokes":[[[x,y],[x,y],...], ...]}   # мм листа
    {"type":"stop"}      {"type":"home"}      {"type":"ping"}
    {"type":"head","look":"sheet","emotion":"happy","say":"say_hello","lang":"kz"}
    {"type":"log","session":"P01_2026...","line":"<строка CSV>"}
  мост → Unity:
    {"type":"status","state":"idle|drawing|stopped|error","msg":"..."}
    {"type":"pen","x":..,"y":..,"down":true}      # положение пера в мм листа
    {"type":"done","id":"s4_draw_sun"}
    {"type":"error","msg":"..."}

Безопасность (дублирует проверки Unity):
  * точки зажимаются внутрь листа с отступом margin_mm;
  * каждая точка проверяется на досягаемость (reach_min/max) и высоту (z_min/max) — иначе команда отклоняется целиком;
  * скорость не выше max_speed_mm_s;
  * одновременно выполняется только одна команда рисования;
  * {"type":"stop"} немедленно останавливает очередь Dobot;
  * если планшет отключился во время рисования — робот останавливается (watchdog).
"""
import argparse
import asyncio
import csv
import json
import math
import os
import socket
import threading
import time

import websockets

from drivers import StopRequested, make_driver

HERE = os.path.dirname(os.path.abspath(__file__))


def load_config(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


class SheetTransform:
    """Миллиметры листа (u, v) → координаты Dobot (x, y). Аффинное преобразование по трём углам."""

    def __init__(self, cfg):
        s = cfg["sheet"]
        c = cfg["robot_corners"]
        self.w, self.h, self.margin = s["width_mm"], s["height_mm"], s["margin_mm"]
        self.o, self.xc, self.yc = c["origin"], c["x_corner"], c["y_corner"]

    def clamp(self, u, v):
        m = self.margin
        return min(max(u, m), self.w - m), min(max(v, m), self.h - m)

    def to_robot(self, u, v):
        a, b = u / self.w, v / self.h
        x = self.o[0] + a * (self.xc[0] - self.o[0]) + b * (self.yc[0] - self.o[0])
        y = self.o[1] + a * (self.xc[1] - self.o[1]) + b * (self.yc[1] - self.o[1])
        return x, y


class HeadLink:
    """Пересылает команды головы на ESP32 по UDP (одна JSON-строка). Если голова выключена — просто печатает."""

    def __init__(self, cfg):
        h = cfg.get("head", {})
        self.enabled = h.get("enabled", False)
        self.addr = (h.get("esp32_ip", "192.168.1.50"), int(h.get("esp32_port", 4210)))
        self.sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM) if self.enabled else None

    def send(self, msg):
        line = json.dumps({k: msg.get(k) for k in ("look", "emotion", "say", "lang")}, ensure_ascii=False)
        if self.enabled:
            self.sock.sendto(line.encode("utf-8"), self.addr)
        print(f"[голова] {line}{'' if self.enabled else '  (голова выключена в config.json)'}")


class Bridge:
    def __init__(self, cfg):
        self.cfg = cfg
        self.tf = SheetTransform(cfg)
        self.driver = make_driver(cfg)
        self.head = HeadLink(cfg)
        self.stop_event = threading.Event()
        self.draw_task = None
        self.clients = set()
        self.log_dir = os.path.join(HERE, "logs")
        os.makedirs(self.log_dir, exist_ok=True)

    # ---------- безопасность ----------
    def check_point(self, x, y, z):
        r = math.hypot(x, y)
        c = self.cfg
        if not (c["reach_min_mm"] <= r <= c["reach_max_mm"]):
            return f"точка ({x:.0f}, {y:.0f}) вне досягаемости: радиус {r:.0f} мм, допустимо {c['reach_min_mm']}–{c['reach_max_mm']}"
        if not (c["z_min"] <= z <= c["z_max"]):
            return f"высота z={z:.0f} вне допустимого {c['z_min']}–{c['z_max']}"
        return None

    def plan(self, strokes):
        """Строит путь робота: для каждого штриха — подлёт с поднятым пером, опускание, линия, подъём.
        Возвращает (points_robot, meta) где meta[i] = (u, v, pen_down)."""
        z_draw = self.cfg["z_draw"]
        z_up = z_draw + self.cfg["pen_lift_mm"]
        pts, meta = [], []
        for stroke in strokes:
            if not stroke:
                continue
            sheet_pts = [self.tf.clamp(float(p[0]), float(p[1])) for p in stroke]
            u0, v0 = sheet_pts[0]
            x0, y0 = self.tf.to_robot(u0, v0)
            pts.append((x0, y0, z_up)); meta.append((u0, v0, False))
            for (u, v) in sheet_pts:
                x, y = self.tf.to_robot(u, v)
                pts.append((x, y, z_draw)); meta.append((u, v, True))
            ul, vl = sheet_pts[-1]
            xl, yl = self.tf.to_robot(ul, vl)
            pts.append((xl, yl, z_up)); meta.append((ul, vl, False))
        for (x, y, z) in pts:
            err = self.check_point(x, y, z)
            if err:
                raise ValueError(err + ". Проверьте калибровку (calibrate.py) и config.json.")
        return pts, meta

    # ---------- связь ----------
    async def send(self, ws, obj):
        try:
            await ws.send(json.dumps(obj, ensure_ascii=False))
        except Exception:
            pass

    async def handler(self, ws, path=None):
        self.clients.add(ws)
        peer = getattr(ws, "remote_address", "?")
        print(f"[мост] Подключился планшет {peer}")
        await self.send(ws, {"type": "status", "state": "idle", "msg": f"bridge ok, driver={self.driver.name}"})
        try:
            async for raw in ws:
                try:
                    msg = json.loads(raw)
                except json.JSONDecodeError:
                    await self.send(ws, {"type": "error", "msg": "bad json"})
                    continue
                await self.on_message(ws, msg)
        except websockets.ConnectionClosed:
            pass
        finally:
            self.clients.discard(ws)
            print(f"[мост] Планшет отключился {peer}")
            if self.draw_task and not self.draw_task.done():
                print("[мост] WATCHDOG: связь пропала во время рисования → СТОП")
                self.stop_event.set()

    async def on_message(self, ws, msg):
        t = msg.get("type")
        if t == "hello" or t == "ping":
            await self.send(ws, {"type": "status", "state": "drawing" if self.busy else "idle", "msg": "pong"})
        elif t == "draw":
            if self.busy:
                await self.send(ws, {"type": "error", "msg": "robot busy"})
                return
            self.draw_task = asyncio.create_task(self.draw(ws, msg))
        elif t == "stop":
            self.stop_event.set()
            await asyncio.get_running_loop().run_in_executor(None, self.driver.stop)
            print("[мост] СТОП от планшета")
            await self.send(ws, {"type": "status", "state": "stopped", "msg": "stop"})
        elif t == "home":
            if not self.busy:
                await asyncio.get_running_loop().run_in_executor(None, self.driver.home)
        elif t == "head":
            self.head.send(msg)
        elif t == "log":
            self.write_log(msg.get("session", "unknown"), msg.get("line", ""))
        else:
            await self.send(ws, {"type": "error", "msg": f"unknown type {t}"})

    @property
    def busy(self):
        return self.draw_task is not None and not self.draw_task.done()

    async def draw(self, ws, msg):
        cmd_id = msg.get("id", "")
        loop = asyncio.get_running_loop()
        try:
            pts, meta = self.plan(msg.get("strokes", []))
        except ValueError as e:
            print(f"[мост] ОТКЛОНЕНО {cmd_id}: {e}")
            await self.send(ws, {"type": "error", "msg": str(e)})
            return
        speed = min(float(msg.get("speed", self.cfg["speed_mm_s"])), self.cfg["max_speed_mm_s"])
        self.stop_event.clear()
        print(f"[мост] Рисую {cmd_id}: {len(pts)} точек, {speed:.0f} мм/с")
        await self.send(ws, {"type": "status", "state": "drawing", "msg": cmd_id})

        def on_point(i, _p):
            u, v, down = meta[i]
            asyncio.run_coroutine_threadsafe(
                self.send(ws, {"type": "pen", "x": round(u, 2), "y": round(v, 2), "down": down}), loop)

        def work():
            self.driver.set_speed(speed, self.cfg["accel_mm_s2"])
            self.driver.run_path(pts, self.stop_event, on_point)

        try:
            await loop.run_in_executor(None, work)
            await self.send(ws, {"type": "done", "id": cmd_id})
            await self.send(ws, {"type": "status", "state": "idle", "msg": ""})
            print(f"[мост] Готово {cmd_id}")
        except StopRequested:
            print(f"[мост] Остановлено {cmd_id}")
            await self.send(ws, {"type": "status", "state": "stopped", "msg": cmd_id})
        except Exception as e:
            print(f"[мост] ОШИБКА {cmd_id}: {e}")
            self.stop_event.set()
            await self.send(ws, {"type": "error", "msg": str(e)})

    def write_log(self, session, line):
        safe = "".join(ch for ch in session if ch.isalnum() or ch in "_-") or "unknown"
        path = os.path.join(self.log_dir, f"events_{safe}.csv")
        new = not os.path.exists(path)
        with open(path, "a", encoding="utf-8-sig" if new else "utf-8", newline="") as f:
            if new:
                f.write("time_iso,t_s,participant,session,step,event,detail\n")
            f.write(line + "\n")


def local_ips():
    ips = set()
    try:
        s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        s.connect(("10.255.255.255", 1))
        ips.add(s.getsockname()[0])
        s.close()
    except Exception:
        pass
    try:
        for info in socket.getaddrinfo(socket.gethostname(), None, socket.AF_INET):
            ips.add(info[4][0])
    except Exception:
        pass
    return sorted(ip for ip in ips if not ip.startswith("127."))


async def main():
    ap = argparse.ArgumentParser(description="Мост Unity ⇄ Dobot Magician Lite")
    ap.add_argument("--config", default=os.path.join(HERE, "config.json"))
    ap.add_argument("--mock", action="store_true", help="без робота")
    ap.add_argument("--driver", choices=["mock", "dll", "pydobot"])
    ap.add_argument("--port", help="COM-порт Dobot, например COM5 или /dev/ttyUSB0")
    args = ap.parse_args()

    cfg = load_config(args.config)
    if args.driver:
        cfg["driver"] = args.driver
    if args.mock:
        cfg["driver"] = "mock"
    if args.port:
        cfg["serial_port"] = args.port

    bridge = Bridge(cfg)
    bridge.driver.connect()
    bridge.driver.set_speed(cfg["speed_mm_s"], cfg["accel_mm_s2"])

    async with websockets.serve(bridge.handler, cfg["host"], cfg["port"]):
        print("=" * 60)
        print(f" Мост запущен. Драйвер: {bridge.driver.name}")
        for ip in local_ips() or ["<IP ноутбука>"]:
            print(f" В приложении на планшете введите:  ws://{ip}:{cfg['port']}")
        print(" Остановить мост: Ctrl+C")
        print("=" * 60)
        await asyncio.Future()


if __name__ == "__main__":
    try:
        asyncio.run(main())
    except KeyboardInterrupt:
        print("\nМост остановлен.")
