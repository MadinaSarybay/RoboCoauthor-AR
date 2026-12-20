using System.Collections.Generic;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Подготовка штрихов ребёнка для робота. Палец даёт 60–120 точек в секунду;
    /// если отправить все, Dobot будет дёргаться. Здесь штрих прореживается,
    /// упрощается (Дуглас–Пекер) и ограничивается по числу точек.
    /// Все координаты в мм листа.
    /// </summary>
    public static class StrokeUtils
    {
        public const float MinStepMm = 1.0f;     // точки ближе — выбрасываем
        public const float ToleranceMm = 0.4f;   // допуск упрощения (отклонение от линии ребёнка, мм)
        public const int MaxPointsPerStroke = 200;
        public const int MaxPointsPerTurn = 1500;

        public static List<Vector2> Simplify(IList<Vector2> stroke,
            float minStep = MinStepMm, float tolerance = ToleranceMm, int maxPoints = MaxPointsPerStroke)
        {
            var result = new List<Vector2>();
            if (stroke == null || stroke.Count == 0) return result;

            // 1) прореживание по расстоянию
            var thin = new List<Vector2> { stroke[0] };
            for (int i = 1; i < stroke.Count; i++)
                if (Vector2.Distance(thin[thin.Count - 1], stroke[i]) >= minStep) thin.Add(stroke[i]);
            if (thin.Count == 1 && stroke.Count > 1) thin.Add(stroke[stroke.Count - 1]);
            if (thin.Count < 3) return thin;

            // 2) Дуглас–Пекер
            var keep = new bool[thin.Count];
            keep[0] = keep[thin.Count - 1] = true;
            DouglasPeucker(thin, 0, thin.Count - 1, tolerance, keep);
            for (int i = 0; i < thin.Count; i++) if (keep[i]) result.Add(thin[i]);

            // 3) жёсткий лимит: равномерно оставляем maxPoints точек
            if (result.Count > maxPoints)
            {
                var capped = new List<Vector2>(maxPoints);
                for (int i = 0; i < maxPoints; i++)
                    capped.Add(result[Mathf.RoundToInt(i * (result.Count - 1) / (float)(maxPoints - 1))]);
                result = capped;
            }
            return result;
        }

        /// <summary>Упрощает весь ход. Штрихи короче 2 точек выбрасываются. Если точек больше лимита хода, допуск растёт.</summary>
        public static List<List<Vector2>> SimplifyAll(IList<List<Vector2>> strokes)
        {
            float tol = ToleranceMm;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                var all = new List<List<Vector2>>();
                int total = 0;
                foreach (var s in strokes)
                {
                    var simple = Simplify(s, MinStepMm, tol);
                    if (simple.Count < 2) continue;
                    all.Add(simple);
                    total += simple.Count;
                }
                if (total <= MaxPointsPerTurn) return all;
                tol *= 2f;
            }
            // крайний случай: оставляем первые штрихи до лимита
            var limited = new List<List<Vector2>>();
            int sum = 0;
            foreach (var s in strokes)
            {
                var simple = Simplify(s, MinStepMm, tol);
                if (simple.Count < 2) continue;
                if (sum + simple.Count > MaxPointsPerTurn) break;
                limited.Add(simple);
                sum += simple.Count;
            }
            return limited;
        }

        static void DouglasPeucker(List<Vector2> pts, int first, int last, float tol, bool[] keep)
        {
            if (last <= first + 1) return;
            float maxDist = -1f;
            int index = first;
            for (int i = first + 1; i < last; i++)
            {
                float d = DistanceToSegment(pts[i], pts[first], pts[last]);
                if (d > maxDist) { maxDist = d; index = i; }
            }
            if (maxDist > tol)
            {
                keep[index] = true;
                DouglasPeucker(pts, first, index, tol, keep);
                DouglasPeucker(pts, index, last, tol, keep);
            }
        }

        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-9f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return Vector2.Distance(p, a + ab * t);
        }

        public static float Length(IList<Vector2> s)
        {
            float len = 0f;
            for (int i = 1; i < s.Count; i++) len += Vector2.Distance(s[i - 1], s[i]);
            return len;
        }

        public static Rect Bounds(IList<Vector2> s)
        {
            if (s == null || s.Count == 0) return new Rect(0, 0, 0, 0);
            float minX = s[0].x, maxX = s[0].x, minY = s[0].y, maxY = s[0].y;
            foreach (var p in s)
            {
                if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        public static Rect Bounds(IList<List<Vector2>> strokes)
        {
            bool any = false;
            Rect r = new Rect(0, 0, 0, 0);
            foreach (var s in strokes)
            {
                if (s.Count == 0) continue;
                var b = Bounds(s);
                if (!any) { r = b; any = true; }
                else r = Rect.MinMaxRect(Mathf.Min(r.xMin, b.xMin), Mathf.Min(r.yMin, b.yMin), Mathf.Max(r.xMax, b.xMax), Mathf.Max(r.yMax, b.yMax));
            }
            return r;
        }

        /// <summary>Площадь пересечения двух прямоугольников (мм²).</summary>
        public static float OverlapArea(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }

        /// <summary>Штрих замкнут (круг, квадрат, облако), если конец рядом с началом.</summary>
        public static bool IsClosed(IList<Vector2> s)
        {
            if (s.Count < 8) return false;
            var b = Bounds(s);
            if (Mathf.Min(b.width, b.height) < 12f) return false;
            float gap = Vector2.Distance(s[0], s[s.Count - 1]);
            return gap < Mathf.Max(8f, 0.2f * Length(s));
        }

        public static List<Vector2> Translate(IList<Vector2> s, Vector2 offset)
        {
            var r = new List<Vector2>(s.Count);
            foreach (var p in s) r.Add(p + offset);
            return r;
        }
    }
}
