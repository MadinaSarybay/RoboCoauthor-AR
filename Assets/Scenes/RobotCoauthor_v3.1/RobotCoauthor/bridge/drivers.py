"""
Драйверы робота. Мост работает с любым из них одинаково:
  mock   — без робота, только печатает и «рисует» с реальной скоростью (для проверки связи с Unity);
  dll    — официальный Dobot API (DobotDllType.py + DobotDll.dll из демо Dobot Magician Lite). РЕКОМЕНДУЕТСЯ для Lite;
  pydobot — библиотека pydobot (сделана для Magician; с Lite может не заработать).

Все координаты здесь уже в системе Dobot (мм).
"""
import math
import os
import sys
import threading
import time


class StopRequested(Exception):
    pass


class MockDriver:
    name = "mock"

    def __init__(self, cfg):
        self.cfg = cfg
        self.pos = list(cfg["safe_pose"])
        self.speed = cfg["speed_mm_s"]

    def connect(self):
        print("[mock] Робот-симулятор готов (Dobot не нужен)")

    def set_speed(self, v, a):
        self.speed = v

    def run_path(self, points, stop_event, on_point=None):
        """points: [(x, y, z), ...]. Блокирует до конца пути или до СТОП."""
        for i, p in enumerate(points):
            if stop_event.is_set():
                raise StopRequested()
            dist = math.dist(self.pos, p)
            t_end = time.time() + dist / max(self.speed, 1)
            while time.time() < t_end:
                if stop_event.is_set():
                    raise StopRequested()
                time.sleep(0.01)
            self.pos = list(p)
            if on_point:
                on_point(i, p)

    def get_pose(self):
        return tuple(self.pos)

    def home(self):
        self.pos = list(self.cfg["safe_pose"])
        print("[mock] home")

    def stop(self):
        print("[mock] STOP")

    def close(self):
        pass


class DllDriver:
    """Официальный API. Скопируйте файлы из демо Dobot (DobotDllType.py, DobotDll.dll и соседние dll)
    в папку bridge/dobot_dll/ — см. README."""
    name = "dll"

    def __init__(self, cfg):
        self.cfg = cfg
        here = os.path.dirname(os.path.abspath(__file__))
        dll_dir = os.path.join(here, "dobot_dll")
        sys.path.insert(0, dll_dir)
        os.chdir(dll_dir)  # DobotDll.dll ищет зависимости в текущей папке
        import DobotDllType as dType  # noqa
        self.d = dType
        self.api = None

    def connect(self):
        d = self.d
        self.api = d.load()
        state = d.ConnectDobot(self.api, self.cfg["serial_port"], 115200)[0]
        if state != d.DobotConnect.DobotConnect_NoError:
            raise RuntimeError(f"Не удалось подключиться к Dobot на {self.cfg['serial_port']} (код {state}). "
                               "Закройте DobotStudio/DobotLab и проверьте порт.")
        d.SetQueuedCmdClear(self.api)
        d.SetQueuedCmdStartExec(self.api)
        print(f"[dll] Dobot подключён на {self.cfg['serial_port']}")

    def set_speed(self, v, a):
        d = self.d
        d.SetPTPCoordinateParams(self.api, v, v, a, a, isQueued=0)
        d.SetPTPCommonParams(self.api, 100, 100, isQueued=0)

    def run_path(self, points, stop_event, on_point=None):
        d = self.d
        indices = []
        for p in points:
            idx = d.SetPTPCmd(self.api, d.PTPMode.PTPMOVLXYZMode, p[0], p[1], p[2], 0, isQueued=1)[0]
            indices.append(idx)
        reported = -1
        while True:
            if stop_event.is_set():
                self.stop()
                raise StopRequested()
            cur = d.GetQueuedCmdCurrentIndex(self.api)[0]
            while reported + 1 < len(indices) and cur >= indices[reported + 1]:
                reported += 1
                if on_point:
                    on_point(reported, points[reported])
            if reported >= len(indices) - 1:
                return
            time.sleep(0.02)

    def get_pose(self):
        p = self.d.GetPose(self.api)
        return (p[0], p[1], p[2])

    def home(self):
        x, y, z = self.cfg["safe_pose"]
        ev = threading.Event()
        self.run_path([(x, y, z)], ev)

    def stop(self):
        d = self.d
        d.SetQueuedCmdForceStopExec(self.api)
        d.SetQueuedCmdClear(self.api)
        d.SetQueuedCmdStartExec(self.api)

    def close(self):
        if self.api is not None:
            self.d.DisconnectDobot(self.api)


class PydobotDriver:
    name = "pydobot"

    def __init__(self, cfg):
        self.cfg = cfg
        from pydobot import Dobot  # pip install pydobot
        self.Dobot = Dobot
        self.dev = None

    def connect(self):
        self.dev = self.Dobot(port=self.cfg["serial_port"], verbose=False)
        print(f"[pydobot] Dobot подключён на {self.cfg['serial_port']}")

    def set_speed(self, v, a):
        self.dev.speed(v, a)

    def run_path(self, points, stop_event, on_point=None):
        for i, p in enumerate(points):
            if stop_event.is_set():
                self.stop()
                raise StopRequested()
            self.dev.move_to(p[0], p[1], p[2], 0, wait=True)
            if on_point:
                on_point(i, p)

    def get_pose(self):
        p = self.dev.pose()
        return (p[0], p[1], p[2])

    def home(self):
        x, y, z = self.cfg["safe_pose"]
        self.dev.move_to(x, y, z, 0, wait=True)

    def stop(self):
        for name in ("_set_queued_cmd_stop_exec", "_set_queued_cmd_clear", "_set_queued_cmd_start_exec"):
            fn = getattr(self.dev, name, None)
            if fn:
                fn()

    def close(self):
        if self.dev:
            self.dev.close()


def make_driver(cfg):
    kind = cfg.get("driver", "mock")
    if kind == "dll":
        return DllDriver(cfg)
    if kind == "pydobot":
        return PydobotDriver(cfg)
    return MockDriver(cfg)
