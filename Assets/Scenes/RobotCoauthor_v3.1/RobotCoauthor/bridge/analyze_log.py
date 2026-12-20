"""
Сводка по логам занятий (для статьи и отчёта руководителю).
    python analyze_log.py                     # все логи из bridge/logs
    python analyze_log.py путь/к/папке/Logs   # логи, скачанные с планшета

Для каждого занятия считает:
  * длительность, число циклов очерёдности (ход робота → ход ребёнка);
  * число приглашений к совместному вниманию (ja_bid);
  * задержку первого штриха ребёнка после передачи хода и после последнего приглашения;
  * длительность хода ребёнка, число нажатий СТОП.
Результат: таблица в консоли и summary.csv рядом с логами.
Важно: RJA/IJA (взгляд ребёнка) по-прежнему размечают по видео два наблюдателя — лог даёт точные метки времени для синхронизации.
"""
import csv
import glob
import os
import re
import sys
from collections import defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))


def num(detail, key):
    m = re.search(rf"{key}=(-?[\d.]+)", detail or "")
    return float(m.group(1)) if m else None


def analyze(path):
    with open(path, encoding="utf-8-sig") as f:
        rows = list(csv.DictReader(f))
    if not rows:
        return None
    s = defaultdict(float)
    for k in ("ja_bids", "robot_draws", "child_strokes", "stops"):
        s[k] = 0
    s["session"] = rows[0]["session"]
    s["participant"] = rows[0]["participant"]
    t = [float(r["t_s"]) for r in rows]
    s["duration_min"] = round((max(t) - min(t)) / 60, 2)
    lat_turn, lat_bid, child_dur = [], [], []
    robot_since_child = False  # цикл = ход робота, затем ход ребёнка
    turns = 0
    for r in rows:
        e, d = r["event"], r["detail"]
        if e == "ja_bid":
            s["ja_bids"] += 1
        elif e == "turn":
            if d == "Robot":
                robot_since_child = True
            elif d == "Child" and robot_since_child:
                turns += 1
                robot_since_child = False
        elif e == "child_first_stroke":
            v = num(d, "latency_from_turn_s")
            if v is not None:
                lat_turn.append(v)
            v = num(d, "since_bid_s")
            if v is not None and v >= 0:
                lat_bid.append(v)
        elif e == "child_stroke_end":
            s["child_strokes"] += 1
        elif e == "child_turn_end":
            v = num(d, "duration_s")
            if v is not None:
                child_dur.append(v)
        elif e in ("stop_pressed", "emergency_stop"):
            s["stops"] += 1
        elif e == "robot_draw_done":
            s["robot_draws"] += 1
    s["turn_cycles"] = turns
    s["child_latency_after_turn_s"] = round(sum(lat_turn) / len(lat_turn), 2) if lat_turn else ""
    s["child_latency_after_bid_s"] = round(sum(lat_bid) / len(lat_bid), 2) if lat_bid else ""
    s["child_turn_duration_s"] = round(sum(child_dur) / len(child_dur), 2) if child_dur else ""
    s["completed"] = any(r["event"] == "session_end" and r["detail"] == "completed" for r in rows)
    return dict(s)


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "logs")
    files = sorted(glob.glob(os.path.join(folder, "events_*.csv")))
    if not files:
        print(f"Логов не найдено в {folder}")
        return
    results = []
    for p in files:
        r = analyze(p)
        if r:
            results.append(r)
    cols = ["participant", "session", "duration_min", "completed", "turn_cycles", "ja_bids", "robot_draws",
            "child_strokes", "child_latency_after_turn_s", "child_latency_after_bid_s", "child_turn_duration_s", "stops"]
    out = os.path.join(folder, "summary.csv")
    with open(out, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for r in results:
            w.writerow(r)
    for r in results:
        print(" | ".join(f"{c}={r.get(c, '')}" for c in cols))
    print(f"\nСводка сохранена: {out}")


if __name__ == "__main__":
    main()
