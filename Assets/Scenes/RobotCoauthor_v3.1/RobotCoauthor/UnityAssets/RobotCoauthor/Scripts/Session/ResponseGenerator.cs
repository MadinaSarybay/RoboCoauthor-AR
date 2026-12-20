using System.Collections.Generic;
using UnityEngine;

namespace RobotCoauthor
{
    public enum ReplyRule { None, Rays, Mirror, Echo, Accent }

    public class RobotReply
    {
        public ReplyRule rule;
        public List<List<Vector2>> strokes = new List<List<Vector2>>();
        public string note = "";
    }

    /// <summary>
    /// Ответ робота-соавтора на ход ребёнка. Правила простые и объяснимые (их легко описать в статье):
    ///   Rays   — ребёнок нарисовал замкнутую фигуру → робот добавляет вокруг неё лучи («солнышко»);
    ///   Mirror — робот отражает рисунок ребёнка относительно вертикальной середины листа (симметрия);
    ///   Echo   — робот повторяет последний штрих рядом, в свободном месте («я тоже так могу»);
    ///   Accent — запасной вариант, если ничего не поместилось: маленький кружок в самом свободном углу листа.
    /// Порядок выбора: Rays, если есть замкнутая фигура; иначе Mirror и Echo по очереди.
    /// Если правило не помещается на лист или накрывает чужие линии, берётся следующее.
    /// Все координаты в мм листа, (0,0) — левый нижний угол со стороны ребёнка.
    /// </summary>
    public static class ResponseGenerator
    {
        public static RobotReply Generate(List<List<Vector2>> childTurn, List<List<Vector2>> inkSoFar,
                                          float widthMm, float heightMm, float marginMm, int round)
        {
            var safe = Rect.MinMaxRect(marginMm, marginMm, widthMm - marginMm, heightMm - marginMm);
            var reply = new RobotReply { rule = ReplyRule.None };
            if (childTurn == null || childTurn.Count == 0) { reply.note = "no child strokes"; return reply; }

            var order = new List<ReplyRule>();
            if (FindLargestClosed(childTurn) != null) order.Add(ReplyRule.Rays);
            if (round % 2 == 1) { order.Add(ReplyRule.Mirror); order.Add(ReplyRule.Echo); }
            else { order.Add(ReplyRule.Echo); order.Add(ReplyRule.Mirror); }
            order.Add(ReplyRule.Accent);

            foreach (var rule in order)
            {
                List<List<Vector2>> strokes = null;
                switch (rule)
                {
                    case ReplyRule.Rays: strokes = Rays(FindLargestClosed(childTurn), safe); break;
                    case ReplyRule.Mirror: strokes = Mirror(childTurn, widthMm, safe); break;
                    case ReplyRule.Echo: strokes = Echo(childTurn[childTurn.Count - 1], inkSoFar, safe); break;
                    case ReplyRule.Accent: strokes = Accent(inkSoFar, safe); break;
                }
                if (strokes != null && strokes.Count > 0)
                {
                    reply.rule = rule;
                    reply.strokes = strokes;
                    return reply;
                }
                reply.note += rule + " did not fit; ";
            }
            return reply;
        }

        // ---------- правила ----------

        static List<Vector2> FindLargestClosed(List<List<Vector2>> strokes)
        {
            List<Vector2> best = null;
            float bestArea = 0f;
            foreach (var s in strokes)
            {
                if (!StrokeUtils.IsClosed(s)) continue;
                var b = StrokeUtils.Bounds(s);
                if (b.width * b.height > bestArea) { bestArea = b.width * b.height; best = s; }
            }
            return best;
        }

        /// <summary>8 лучей вокруг замкнутой фигуры. Лучи, выходящие за безопасную зону, пропускаются; нужно хотя бы 4.</summary>
        public static List<List<Vector2>> Rays(List<Vector2> shape, Rect safe, int count = 8)
        {
            if (shape == null) return null;
            var b = StrokeUtils.Bounds(shape);
            Vector2 c = b.center;
            float r = 0f;
            foreach (var p in shape) r += Vector2.Distance(p, c);
            r /= shape.Count;
            float inner = r * 1.2f + 2f;
            float outer = inner + Mathf.Max(8f, 0.5f * r);

            var rays = new List<List<Vector2>>();
            for (int i = 0; i < count; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / count;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 p1 = c + dir * inner, p2 = c + dir * outer;
                if (safe.Contains(p1) && safe.Contains(p2)) rays.Add(new List<Vector2> { p1, p2 });
            }
            return rays.Count >= count / 2 ? rays : null;
        }

        /// <summary>Отражение всего хода ребёнка: x' = W − x. Не подходит, если ребёнок рисовал в середине и отражение ляжет на его же линии.</summary>
        public static List<List<Vector2>> Mirror(List<List<Vector2>> turn, float widthMm, Rect safe)
        {
            var mirrored = new List<List<Vector2>>();
            foreach (var s in turn)
            {
                var m = new List<Vector2>(s.Count);
                foreach (var p in s) m.Add(new Vector2(widthMm - p.x, p.y));
                mirrored.Add(m);
            }
            var orig = StrokeUtils.Bounds(turn);
            var mb = StrokeUtils.Bounds(mirrored);
            float area = Mathf.Max(1f, orig.width * orig.height);
            if (StrokeUtils.OverlapArea(orig, mb) / area > 0.4f) return null;
            if (!Inside(mb, safe)) return null;
            return mirrored;
        }

        /// <summary>Повтор последнего штриха рядом: пробуем сдвиги вправо, влево, вверх, вниз, выбираем тот, что меньше всего накрывает уже нарисованное.</summary>
        public static List<List<Vector2>> Echo(List<Vector2> last, List<List<Vector2>> inkSoFar, Rect safe)
        {
            var src = new List<Vector2>(last);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var b = StrokeUtils.Bounds(src);
                float gapX = b.width + 10f, gapY = b.height + 10f;
                var offsets = new[] { new Vector2(gapX, 0), new Vector2(-gapX, 0), new Vector2(0, gapY), new Vector2(0, -gapY),
                                      new Vector2(gapX, gapY), new Vector2(-gapX, gapY), new Vector2(gapX, -gapY), new Vector2(-gapX, -gapY) };
                List<Vector2> best = null;
                float bestOverlap = float.MaxValue;
                foreach (var o in offsets)
                {
                    var moved = new Rect(b.position + o, b.size);
                    if (!Inside(moved, safe)) continue;
                    float overlap = 0f;
                    if (inkSoFar != null) foreach (var s in inkSoFar) overlap += StrokeUtils.OverlapArea(moved, StrokeUtils.Bounds(s));
                    if (overlap < bestOverlap) { bestOverlap = overlap; best = StrokeUtils.Translate(src, o); }
                }
                if (best != null) return new List<List<Vector2>> { best };
                src = Scale(src, b.center, 0.6f); // не влезло — уменьшаем и пробуем снова
            }
            return null;
        }

        /// <summary>Кружок радиусом 8 мм в центре той четверти листа, где меньше всего линий.</summary>
        public static List<List<Vector2>> Accent(List<List<Vector2>> inkSoFar, Rect safe, float radius = 8f)
        {
            Vector2 best = safe.center;
            float bestOverlap = float.MaxValue;
            for (int qx = 0; qx < 2; qx++)
                for (int qy = 0; qy < 2; qy++)
                {
                    var quarter = new Rect(safe.xMin + qx * safe.width / 2f, safe.yMin + qy * safe.height / 2f, safe.width / 2f, safe.height / 2f);
                    float overlap = 0f;
                    if (inkSoFar != null) foreach (var s in inkSoFar) overlap += StrokeUtils.OverlapArea(quarter, StrokeUtils.Bounds(s));
                    if (overlap < bestOverlap) { bestOverlap = overlap; best = quarter.center; }
                }
            if (safe.width < 2f * radius || safe.height < 2f * radius) return null;
            var circle = new List<Vector2>();
            for (int i = 0; i <= 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24;
                circle.Add(best + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
            return new List<List<Vector2>> { circle };
        }

        // ---------- вспомогательное ----------

        static bool Inside(Rect inner, Rect outer) =>
            inner.xMin >= outer.xMin && inner.yMin >= outer.yMin && inner.xMax <= outer.xMax && inner.yMax <= outer.yMax;

        static List<Vector2> Scale(List<Vector2> s, Vector2 c, float k)
        {
            var r = new List<Vector2>(s.Count);
            foreach (var p in s) r.Add(c + (p - c) * k);
            return r;
        }
    }
}
