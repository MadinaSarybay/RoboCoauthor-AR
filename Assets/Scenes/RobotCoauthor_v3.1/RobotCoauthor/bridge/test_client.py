"""
Проверка моста без Unity: рисует квадрат и солнце, печатает ответы.
    python test_client.py                      # мост на этом же ноутбуке
    python test_client.py ws://192.168.1.10:8765
    python test_client.py --stop-after 2       # через 2 секунды нажать СТОП
"""
import argparse
import asyncio
import json
import math

import websockets


def circle(cx, cy, r, n=40):
    return [[cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)] for i in range(n + 1)]


async def run(url, stop_after):
    async with websockets.connect(url) as ws:
        await ws.send(json.dumps({"type": "hello", "client": "test"}))
        print("←", await ws.recv())
        await ws.send(json.dumps({"type": "head", "look": "sheet", "emotion": "happy", "say": "say_look_sun", "lang": "ru"}))
        square = [[30, 30], [110, 30], [110, 110], [30, 110], [30, 30]]
        await ws.send(json.dumps({"type": "draw", "id": "test", "speed": 60, "strokes": [square, circle(45, 150, 20)]}))
        if stop_after:
            async def later():
                await asyncio.sleep(stop_after)
                print("→ STOP")
                await ws.send(json.dumps({"type": "stop"}))
            asyncio.create_task(later())
        pens = 0
        while True:
            m = json.loads(await ws.recv())
            if m["type"] == "pen":
                pens += 1
                if pens % 10 == 1:
                    print(f"← pen x={m['x']:.1f} y={m['y']:.1f} down={m['down']}")
                continue
            print("←", m)
            if m["type"] in ("done", "error") or (m["type"] == "status" and m["state"] == "stopped"):
                print(f"Итого точек пера: {pens}")
                break


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("url", nargs="?", default="ws://127.0.0.1:8765")
    ap.add_argument("--stop-after", type=float, default=0)
    a = ap.parse_args()
    asyncio.run(run(a.url, a.stop_after))
