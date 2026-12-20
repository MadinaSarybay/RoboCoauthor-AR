using System;
using System.Collections.Generic;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Ребёнок рисует пальцем по AR-листу на планшете (если включено в настройках).
    /// Каждый штрих сохраняется в миллиметрах листа и попадает в лог.
    /// </summary>
    public class ChildDrawing : MonoBehaviour
    {
        public Camera cam;
        public SheetDrawings drawings;

        public bool InputEnabled { get; set; }
        /// <summary>Цвет из палитры (только картинка на планшете: у робота одно перо).</summary>
        public Color? InkColor { get; set; }

        readonly List<LineRenderer> turnLines = new List<LineRenderer>();

        /// <summary>Новый ход: «Назад» и ластик работают только с линиями этого хода.</summary>
        public void BeginTurn() => turnLines.Clear();

        public void RemoveLastLine()
        {
            if (turnLines.Count == 0) return;
            var lr = turnLines[turnLines.Count - 1];
            turnLines.RemoveAt(turnLines.Count - 1);
            if (lr != null) Destroy(lr.gameObject);
        }

        public void RemoveTurnLines()
        {
            foreach (var lr in turnLines) if (lr != null) Destroy(lr.gameObject);
            turnLines.Clear();
        }
        public event Action StrokeStarted;
        public event Action<List<Vector2>> StrokeFinished;

        List<Vector2> points;
        LineRenderer line;

        /// <summary>Почему последнее касание не нарисовало (для строки диагностики).</summary>
        public string Debug { get; private set; } = "";
        int strokes;
        float lastPressTime;
        const float ReleaseGrace = 0.12f;
        const float InkLiftMm = 2.4f;   // выше пунктира (1.6) и точки «начни здесь» (1.8): линия ребёнка не прячется под контуром
        const float InkWidthMm = 4f;

        void Update()
        {
            if (!InputEnabled || SheetSpace.I == null || !SheetSpace.I.IsPlaced)
            {
                if (PointerInput.Pressed(out _)) Debug = !InputEnabled ? "input=off" : "sheet=not_placed";
                EndStroke(); return;
            }

            if (!PointerInput.Pressed(out var screen))
            {
                // Перо/палец на планшете иногда «отпускает» на 1–3 кадра посреди линии: не обрываем штрих сразу
                if (points != null && Time.time - lastPressTime < ReleaseGrace) return;
                EndStroke(); return;
            }
            lastPressTime = Time.time;
            if (points == null && PointerInput.OverControl(screen)) { Debug = "ui:" + PointerInput.LastUIHit; return; }

            var ray = cam.ScreenPointToRay(screen);
            var plane = new Plane(SheetSpace.I.transform.up, SheetSpace.I.transform.position);
            if (!plane.Raycast(ray, out float dist)) { Debug = "ray_miss"; return; }
            var mm = SheetSpace.I.ToSheet(ray.GetPoint(dist));
            if (!SheetSpace.I.Contains(mm)) { Debug = "outside " + mm.x.ToString("F0") + "," + mm.y.ToString("F0") + "mm d=" + dist.ToString("F2"); EndStroke(); return; }
            Debug = "draw " + mm.x.ToString("F0") + "," + mm.y.ToString("F0") + " strokes=" + strokes;

            if (points == null)
            {
                points = new List<Vector2>();
                line = drawings.NewLine(DrawLayer.ChildInk, InkWidthMm);
                line.sortingOrder = 10; // прозрачные линии сортируются по расстоянию: чернила ребёнка всегда поверх пунктира
                if (InkColor.HasValue) line.startColor = line.endColor = InkColor.Value;
                StrokeStarted?.Invoke();
            }
            if (points.Count == 0 || Vector2.Distance(points[points.Count - 1], mm) > 0.6f)
            {
                points.Add(mm);
                drawings.AddPoint(line, mm, InkLiftMm);
            }
        }

        void EndStroke()
        {
            if (points == null) return;
            var finished = points;
            var finishedLine = line;
            points = null;
            line = null;
            if (finished.Count > 1)
            {
                strokes++;
                if (finishedLine != null) turnLines.Add(finishedLine);
                StrokeFinished?.Invoke(finished);
            }
            else if (finishedLine != null) Destroy(finishedLine.gameObject); // точка без линии: не оставляем мусор
        }
    }
}
