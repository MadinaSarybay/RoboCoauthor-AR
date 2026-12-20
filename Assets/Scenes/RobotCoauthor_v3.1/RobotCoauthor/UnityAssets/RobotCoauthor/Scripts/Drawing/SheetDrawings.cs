using System.Collections.Generic;
using UnityEngine;

namespace RobotCoauthor
{
    public enum DrawLayer { RobotInk, ChildInk, Ghost, Reward, StartDot }

    /// <summary>Все линии, нарисованные на виртуальном листе: чернила робота и ребёнка, пунктир-подсказка, награда.</summary>
    [RequireComponent(typeof(SheetSpace))]
    public class SheetDrawings : MonoBehaviour
    {
        public Material lineMaterial;
        public Color robotInk = new Color(0.04f, 0.37f, 0.42f, 1f);
        public Color childInk = new Color(0.77f, 0.32f, 0.10f, 1f);
        public Color ghost = new Color(0.48f, 0.30f, 0.85f, 0.85f);
        public Color reward = new Color(0.48f, 0.30f, 0.85f, 1f);

        readonly Dictionary<DrawLayer, Transform> roots = new Dictionary<DrawLayer, Transform>();

        void Awake()
        {
            foreach (DrawLayer layer in System.Enum.GetValues(typeof(DrawLayer)))
            {
                var go = new GameObject(layer.ToString());
                go.transform.SetParent(transform, false);
                roots[layer] = go.transform;
            }
        }

        public Color ColorOf(DrawLayer layer) =>
            layer == DrawLayer.RobotInk ? robotInk : layer == DrawLayer.ChildInk ? childInk : layer == DrawLayer.Ghost ? ghost
            : layer == DrawLayer.StartDot ? startDot : reward;

        public Color startDot = new Color(0.24f, 0.80f, 0.42f, 1f);

        /// <summary>Яркая пульсирующая точка «начни здесь» в начале пунктира хода ребёнка.</summary>
        public void ShowStartDot(Vector2 mm)
        {
            Clear(DrawLayer.StartDot);
            var lr = NewLine(DrawLayer.StartDot, 5f); // «точка» = маленькое толстое кольцо (без вырожденных отрезков)
            var core = ShapeLibrary.Circle(mm, 2.5f, 16);
            lr.positionCount = core.Count;
            for (int i = 0; i < core.Count; i++) lr.SetPosition(i, SheetSpace.Local(core[i], 1.8f));
            lr.loop = true;
            var ring = NewLine(DrawLayer.StartDot, 1.5f);
            var pts = ShapeLibrary.Circle(mm, 7f, 24);
            ring.positionCount = pts.Count;
            for (int i = 0; i < pts.Count; i++) ring.SetPosition(i, SheetSpace.Local(pts[i], 1.8f));
        }

        public LineRenderer NewLine(DrawLayer layer, float widthMm = 2.5f)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(roots[layer], false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.sharedMaterial = lineMaterial;
            lr.widthMultiplier = widthMm / 1000f;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 2;
            lr.startColor = lr.endColor = ColorOf(layer);
            lr.positionCount = 0;
            // порядок поверх друг друга: пунктир < точка «начни здесь» < чернила робота < чернила ребёнка < награда
            lr.sortingOrder = layer == DrawLayer.Ghost ? 1 : layer == DrawLayer.StartDot ? 2 : layer == DrawLayer.RobotInk ? 5
                            : layer == DrawLayer.ChildInk ? 10 : 12;
            return lr;
        }

        public void AddPoint(LineRenderer lr, Vector2 mm, float liftMm = 1.5f)
        {
            lr.positionCount++;
            lr.SetPosition(lr.positionCount - 1, SheetSpace.Local(mm, liftMm));
        }

        public LineRenderer DrawPolyline(DrawLayer layer, IList<Vector2> pts, float widthMm = 2.5f)
        {
            var lr = NewLine(layer, widthMm);
            lr.positionCount = pts.Count;
            for (int i = 0; i < pts.Count; i++) lr.SetPosition(i, SheetSpace.Local(pts[i], 1.5f));
            return lr;
        }

        public void DrawShape(DrawLayer layer, List<List<Vector2>> strokes, float widthMm = 2.5f)
        {
            if (layer == DrawLayer.Ghost) { foreach (var s in strokes) DrawDotted(layer, s, widthMm * 1.4f); return; }
            foreach (var s in strokes) DrawPolyline(layer, s, widthMm);
        }

        /// <summary>Пунктир (подсказка «рисуй здесь»): штрихи ~3 мм через ~5.5 мм вдоль контура.
        /// Раньше рисовались «точки» из двух почти совпадающих вершин: на части устройств LineRenderer
        /// такие отрезки не показывает, и пунктир пропадал. Теперь каждый штрих — настоящий отрезок по контуру.</summary>
        public void DrawDotted(DrawLayer layer, IList<Vector2> pts, float dotMm = 3.5f, float stepMm = 5.5f)
        {
            if (pts == null || pts.Count < 2) return;
            float dashMm = Mathf.Max(2.5f, stepMm * 0.55f);
            // длины сегментов
            var cum = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++) cum[i] = cum[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
            float total = cum[pts.Count - 1];
            for (float t = 0f; t < total; t += stepMm)
            {
                float t1 = Mathf.Min(total, t + dashMm);
                var lr = NewLine(layer, dotMm * 0.8f);
                lr.numCapVertices = 3;
                var dash = new List<Vector3>();
                dash.Add(SheetSpace.Local(PointAt(pts, cum, t), 1.6f));
                for (int i = 1; i < pts.Count - 1; i++) if (cum[i] > t && cum[i] < t1) dash.Add(SheetSpace.Local(pts[i], 1.6f));
                dash.Add(SheetSpace.Local(PointAt(pts, cum, t1), 1.6f));
                if (Vector3.Distance(dash[0], dash[dash.Count - 1]) < 0.0005f && dash.Count == 2) { Destroy(lr.gameObject); continue; }
                lr.positionCount = dash.Count;
                lr.SetPositions(dash.ToArray());
            }
        }

        static Vector2 PointAt(IList<Vector2> pts, float[] cum, float d)
        {
            for (int i = 1; i < pts.Count; i++)
                if (d <= cum[i])
                {
                    float seg = cum[i] - cum[i - 1];
                    return Vector2.Lerp(pts[i - 1], pts[i], seg > 0f ? (d - cum[i - 1]) / seg : 0f);
                }
            return pts[pts.Count - 1];
        }

        public void Clear(DrawLayer layer)
        {
            var root = roots[layer];
            for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);
        }

        public void ClearAll()
        {
            foreach (var layer in roots.Keys) Clear(layer);
        }

        void Update()
        {
            // точка «начни здесь» пульсирует
            var dotRoot = roots[DrawLayer.StartDot];
            if (dotRoot.childCount > 0)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
                for (int i = 0; i < dotRoot.childCount; i++)
                {
                    var lr = dotRoot.GetChild(i).GetComponent<LineRenderer>();
                    if (lr == null) continue;
                    var dc = startDot; dc.a = i == 0 ? 1f : 0.3f + 0.7f * k;
                    lr.startColor = lr.endColor = dc;
                    if (i == 0) lr.widthMultiplier = (4f + 2f * k) / 1000f;
                }
            }

            // Пунктир-подсказка мягко «дышит», чтобы привлечь взгляд ребёнка
            var root = roots[DrawLayer.Ghost];
            if (root.childCount == 0) return;
            var c = ghost;
            c.a = ghost.a * (0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.time * 3f)));
            for (int i = 0; i < root.childCount; i++)
            {
                var lr = root.GetChild(i).GetComponent<LineRenderer>();
                if (lr != null) lr.startColor = lr.endColor = c;
            }
        }
    }
}
