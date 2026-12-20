using System.Collections.Generic;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Режим «Рисуем по шаблону»: картинка разбита на 6 частей. Ребёнок рисует нечётные части (по пунктиру),
    /// робот дорисовывает чётные. 3 круга × (часть ребёнка + часть робота).
    /// Координаты частей заданы в квадрате 0..1 и переводятся в миллиметры листа (квадрат в центре листа).
    /// Добавить тему: новый case в Parts() и ключи "tpl_*" в L10n.
    /// </summary>
    public static class TemplateLibrary
    {
        public static readonly string[] Themes = { "dino", "car", "house", "rocket" };
        public const int PartCount = 6;

        /// <summary>Ключ L10n названия части в винительном падеже: «Нарисуй: голову».</summary>
        public static string PartKey(string theme, int part) => $"tpl_{theme}_{part}";
        public static string ThemeKey(string theme) => "theme_" + theme;
        public static string ShapeName(string theme, int part) => $"tpl:{theme}:{part}";

        /// <summary>«tpl:dino:0» → штрихи в миллиметрах листа. null, если имя не шаблонное.</summary>
        public static List<List<Vector2>> FromShapeName(string name)
        {
            if (string.IsNullOrEmpty(name) || !name.StartsWith("tpl:")) return null;
            var p = name.Split(':');
            if (p.Length != 3 || !int.TryParse(p[2], out int part)) return new List<List<Vector2>>();
            return ToSheet(Parts(p[1], part));
        }

        static List<List<Vector2>> ToSheet(List<List<Vector2>> unit)
        {
            float w = SheetSpace.I != null ? SheetSpace.I.WidthMm : (AppSettings.I != null ? AppSettings.I.sheetWidthMm : 148f);
            float h = SheetSpace.I != null ? SheetSpace.I.HeightMm : (AppSettings.I != null ? AppSettings.I.sheetHeightMm : 210f);
            float side = Mathf.Min(w * 0.80f, h * 0.60f);
            var origin = new Vector2((w - side) / 2f, (h - side) / 2f);
            var res = new List<List<Vector2>>();
            foreach (var s in unit)
            {
                var o = new List<Vector2>(s.Count);
                foreach (var q in s) o.Add(origin + q * side);
                res.Add(o);
            }
            return res;
        }

        // ---------- рисунки в квадрате 0..1 (y вверх = от ребёнка к роботу) ----------
        static List<List<Vector2>> Parts(string theme, int part)
        {
            switch (theme)
            {
                case "dino":
                    switch (part)
                    {
                        case 0: return S(Circle(0.78f, 0.72f, 0.11f));                                              // голова
                        case 1: return S(Ellipse(0.44f, 0.42f, 0.26f, 0.15f),                                       // тело и шея
                                         L(0.62f, 0.51f, 0.71f, 0.64f), L(0.67f, 0.45f, 0.82f, 0.62f));
                        case 2: return S(L(0.19f, 0.47f, 0.03f, 0.30f, 0.20f, 0.38f));                               // хвост
                        case 3: return S(L(0.33f, 0.29f, 0.33f, 0.12f, 0.41f, 0.12f, 0.41f, 0.28f),                 // лапы
                                         L(0.50f, 0.28f, 0.50f, 0.12f, 0.58f, 0.12f, 0.58f, 0.29f));
                        case 4: return S(L(0.26f, 0.55f, 0.32f, 0.65f, 0.38f, 0.57f, 0.45f, 0.67f, 0.52f, 0.57f, 0.58f, 0.64f, 0.62f, 0.53f)); // шипы
                        default: return S(Circle(0.81f, 0.75f, 0.025f), Arc(0.78f, 0.70f, 0.06f, 200f, 330f)); // глаз и улыбка
                    }
                case "car":
                    switch (part)
                    {
                        case 0: return S(Rect(0.08f, 0.30f, 0.92f, 0.50f));                                          // кузов
                        case 1: return S(L(0.24f, 0.50f, 0.34f, 0.72f, 0.66f, 0.72f, 0.78f, 0.50f));                 // кабина
                        case 2: return S(Circle(0.28f, 0.28f, 0.10f));                                               // колесо
                        case 3: return S(Circle(0.72f, 0.28f, 0.10f));                                               // второе колесо
                        case 4: return S(Rect(0.39f, 0.54f, 0.61f, 0.67f));                                          // окно
                        default: return S(Circle(0.86f, 0.43f, 0.035f), L(0.92f, 0.43f, 0.98f, 0.46f));              // фара
                    }
                case "house":
                    switch (part)
                    {
                        case 0: return S(Rect(0.20f, 0.08f, 0.80f, 0.55f));                                          // стены
                        case 1: return S(L(0.12f, 0.55f, 0.50f, 0.86f, 0.88f, 0.55f));                               // крыша
                        case 2: return S(L(0.42f, 0.08f, 0.42f, 0.34f, 0.58f, 0.34f, 0.58f, 0.08f));                 // дверь
                        case 3: return S(Rect(0.25f, 0.30f, 0.38f, 0.44f), L(0.315f, 0.30f, 0.315f, 0.44f));         // окно
                        case 4: return S(L(0.64f, 0.70f, 0.64f, 0.84f, 0.74f, 0.84f, 0.74f, 0.62f));                 // труба
                        default: return S(Circle(0.88f, 0.92f, 0.06f));                                              // солнце
                    }
                case "rocket":
                    switch (part)
                    {
                        case 0: return S(Rect(0.40f, 0.20f, 0.60f, 0.70f));                                          // корпус
                        case 1: return S(L(0.40f, 0.70f, 0.50f, 0.93f, 0.60f, 0.70f));                               // нос
                        case 2: return S(L(0.40f, 0.34f, 0.25f, 0.16f, 0.40f, 0.20f), L(0.60f, 0.34f, 0.75f, 0.16f, 0.60f, 0.20f)); // крылья
                        case 3: return S(Circle(0.50f, 0.54f, 0.065f));                                              // окошко
                        case 4: return S(L(0.43f, 0.20f, 0.46f, 0.07f, 0.50f, 0.15f, 0.54f, 0.06f, 0.57f, 0.20f));   // огонь
                        default: return S(L(0.12f, 0.80f, 0.20f, 0.80f), L(0.16f, 0.76f, 0.16f, 0.84f),             // звёзды
                                          L(0.80f, 0.72f, 0.88f, 0.72f), L(0.84f, 0.68f, 0.84f, 0.76f));
                    }
                default:
                    Debug.LogWarning("Unknown template: " + theme);
                    return new List<List<Vector2>>();
            }
        }

        static List<List<Vector2>> S(params List<Vector2>[] strokes) => new List<List<Vector2>>(strokes);

        static List<Vector2> L(params float[] xy)
        {
            var pts = new List<Vector2>(xy.Length / 2);
            for (int i = 0; i + 1 < xy.Length; i += 2) pts.Add(new Vector2(xy[i], xy[i + 1]));
            return pts;
        }

        static List<Vector2> Rect(float x0, float y0, float x1, float y1) => L(x0, y0, x1, y0, x1, y1, x0, y1, x0, y0);
        static List<Vector2> Circle(float cx, float cy, float r) => Ellipse(cx, cy, r, r);

        static List<Vector2> Ellipse(float cx, float cy, float rx, float ry)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i <= 36; i++)
            {
                float a = i * Mathf.PI * 2f / 36f;
                pts.Add(new Vector2(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry));
            }
            return pts;
        }

        static List<Vector2> Arc(float cx, float cy, float r, float fromDeg, float toDeg)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, i / 12f) * Mathf.Deg2Rad;
                pts.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
            }
            return pts;
        }
    }
}
