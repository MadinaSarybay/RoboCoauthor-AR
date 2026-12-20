using System.Collections.Generic;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Фигуры в миллиметрах листа A5 (148 × 210). (0,0) — левый нижний угол со стороны ребёнка.
    /// Каждая фигура — список штрихов, каждый штрих — список точек (робот поднимает перо между штрихами).
    /// Новую фигуру добавить просто: ещё один case в Get().
    /// </summary>
    public static class ShapeLibrary
    {
        public static readonly Vector2 SunCenter = new Vector2(45f, 150f);
        public const float SunRadius = 20f;

        public static List<List<Vector2>> Get(string name)
        {
            var tpl = TemplateLibrary.FromShapeName(name);
            if (tpl != null) return tpl;
            switch (name)
            {
                case "sun": return new List<List<Vector2>> { Circle(SunCenter, SunRadius, 40) };
                case "rays_zone": return new List<List<Vector2>> { Rect(new Vector2(14f, 119f), new Vector2(76f, 181f)) };
                case "house":
                    return new List<List<Vector2>>
                    {
                        Rect(new Vector2(80f, 40f), new Vector2(130f, 85f)),                                        // стены
                        new List<Vector2> { new Vector2(74f, 85f), new Vector2(105f, 115f), new Vector2(136f, 85f) }, // крыша
                        new List<Vector2> { new Vector2(98f, 40f), new Vector2(98f, 62f), new Vector2(112f, 62f), new Vector2(112f, 40f) }, // дверь
                    };
                case "test_square": return new List<List<Vector2>> { Rect(new Vector2(30f, 30f), new Vector2(110f, 110f)) };
                default:
                    Debug.LogWarning("Unknown shape: " + name);
                    return new List<List<Vector2>>();
            }
        }

        public static List<Vector2> Circle(Vector2 c, float r, int segments)
        {
            var pts = new List<Vector2>(segments + 1);
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            return pts;
        }

        public static List<Vector2> Rect(Vector2 min, Vector2 max) => new List<Vector2>
        {
            min, new Vector2(max.x, min.y), max, new Vector2(min.x, max.y), min
        };
    }
}
