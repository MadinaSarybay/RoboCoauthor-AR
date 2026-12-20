using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Маленький помощник для JSON. Числа всегда с точкой (InvariantCulture),
    /// иначе на казахской/русской системе получится "12,5" и мост не поймёт.
    /// </summary>
    public static class Json
    {
        public static string Num(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        public static string Str(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder("\"");
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.Append('"').ToString();
        }

        public static string Points(List<Vector2> pts)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('[').Append(Num(pts[i].x)).Append(',').Append(Num(pts[i].y)).Append(']');
            }
            return sb.Append(']').ToString();
        }

        public static string Strokes(List<List<Vector2>> strokes)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < strokes.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Points(strokes[i]));
            }
            return sb.Append(']').ToString();
        }
    }
}
