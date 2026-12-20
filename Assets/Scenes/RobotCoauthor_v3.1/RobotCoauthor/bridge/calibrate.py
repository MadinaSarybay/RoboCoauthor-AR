"""
Калибровка: связываем углы листа с координатами Dobot.

1. Закрепите лист A5 скотчем перед роботом. Ребёнок сидит напротив робота.
2. Вставьте фломастер в держатель.
3. Запустите:  python calibrate.py --driver dll --port COM5
4. Для каждого угла: зажмите кнопку разблокировки на «руке» Dobot Lite, подведите кончик фломастера
   ровно к углу (слегка касаясь бумаги), отпустите кнопку и нажмите Enter.
Скрипт запишет углы и высоту рисования (z_draw) в config.json.
"""
import argparse
import json
import math
import os

from drivers import make_driver

HERE = os.path.dirname(os.path.abspath(__file__))

CORNERS = [
    ("origin", "ЛЕВЫЙ НИЖНИЙ угол (со стороны ребёнка, слева от ребёнка)"),
    ("x_corner", "ПРАВЫЙ НИЖНИЙ угол (со стороны ребёнка, справа от ребёнка)"),
    ("y_corner", "ЛЕВЫЙ ВЕРХНИЙ угол (ближе к роботу, слева от ребёнка)"),
]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--config", default=os.path.join(HERE, "config.json"))
    ap.add_argument("--driver", choices=["dll", "pydobot", "mock"])
    ap.add_argument("--port")
    a = ap.parse_args()

    with open(a.config, encoding="utf-8") as f:
        cfg = json.load(f)
    if a.driver:
        cfg["driver"] = a.driver
    if a.port:
        cfg["serial_port"] = a.port

    drv = make_driver(cfg)
    drv.connect()
    points = {}
    zs = []
    for key, text in CORNERS:
        input(f"\nПодведите перо к углу: {text}\nЗатем нажмите Enter… ")
        x, y, z = drv.get_pose()[:3]
        print(f"  записано: x={x:.1f}  y={y:.1f}  z={z:.1f}")
        points[key] = [round(x, 1), round(y, 1)]
        zs.append(z)

    o, xc, yc = points["origin"], points["x_corner"], points["y_corner"]
    w = math.dist(o, xc)
    h = math.dist(o, yc)
    print(f"\nИзмерено роботом: ширина {w:.0f} мм, высота {h:.0f} мм "
          f"(в config: {cfg['sheet']['width_mm']} × {cfg['sheet']['height_mm']})")
    if abs(w - cfg["sheet"]["width_mm"]) > 10 or abs(h - cfg["sheet"]["height_mm"]) > 10:
        print("ВНИМАНИЕ: размеры сильно отличаются. Проверьте углы или размер листа в config.json "
              "(если весь A5 не помещается в зону робота, используйте меньшую область и поменяйте width_mm/height_mm "
              "и в config.json, и в Unity → объект App → Sheet Width/Height).")

    cfg["robot_corners"] = {"_comment": cfg["robot_corners"].get("_comment", ""), **points}
    cfg["z_draw"] = round(sum(zs) / len(zs) - 1.0, 1)  # на 1 мм ниже касания — лёгкий прижим
    if cfg["driver"] != "mock":
        cfg["driver"] = drv.name
    with open(a.config, "w", encoding="utf-8") as f:
        json.dump(cfg, f, ensure_ascii=False, indent=2)
    print(f"\nГотово. Сохранено в {a.config}. z_draw = {cfg['z_draw']}")
    drv.close()


if __name__ == "__main__":
    main()
