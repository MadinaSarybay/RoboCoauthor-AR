using System;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Виртуальный лист бумаги в AR. Объект стоит в ЛЕВОМ НИЖНЕМ углу листа (со стороны ребёнка).
    /// Координаты листа в миллиметрах: X вправо, Y от ребёнка к роботу.
    /// Те же миллиметры получает Python-мост и переводит их в координаты Dobot.
    /// </summary>
    public class SheetSpace : MonoBehaviour
    {
        public static SheetSpace I { get; private set; }
        public Material lineMaterial;
        public Color outlineColor = new Color(0.48f, 0.30f, 0.85f, 0.9f);

        public bool IsPlaced { get; private set; }
        public event Action Placed;

        public float WidthMm => AppSettings.I != null ? AppSettings.I.sheetWidthMm : 148f;
        public float HeightMm => AppSettings.I != null ? AppSettings.I.sheetHeightMm : 210f;

        LineRenderer outline;
        BoxCollider box;
        GameObject visual;

        void Awake()
        {
            I = this;
            transform.localScale = Vector3.one; // масштаб листа всегда 1, иначе миллиметры поедут
            visual = new GameObject("Outline");
            visual.transform.SetParent(transform, false);
            outline = visual.AddComponent<LineRenderer>();
            outline.useWorldSpace = false;
            outline.loop = true;
            outline.sharedMaterial = lineMaterial;
            outline.widthMultiplier = 0.002f;
            outline.startColor = outline.endColor = outlineColor;
            box = gameObject.AddComponent<BoxCollider>(); // нужен, чтобы попадать пальцем в лист
            Rebuild();
            visual.SetActive(false);
            box.enabled = false;
        }

        public void Place(Vector3 originWorld, Quaternion rotation)
        {
            transform.SetPositionAndRotation(originWorld, rotation);
            Rebuild();
            IsPlaced = true;
            visual.SetActive(true);
            box.enabled = true;
            Placed?.Invoke();
        }

        void Rebuild()
        {
            float w = WidthMm / 1000f, h = HeightMm / 1000f;
            outline.positionCount = 4;
            outline.SetPositions(new[] { new Vector3(0, 0.001f, 0), new Vector3(w, 0.001f, 0), new Vector3(w, 0.001f, h), new Vector3(0, 0.001f, h) });
            box.center = new Vector3(w / 2f, 0f, h / 2f);
            box.size = new Vector3(w, 0.002f, h);
        }

        /// <summary>
        /// Без AR (ноутбук): рисуем белый лист с мягкой тенью, чтобы рабочее место было светлым.
        /// На планшете не вызывается: там под линиями настоящая бумага в камере.
        /// </summary>
        public void ShowPaper()
        {
            if (transform.Find("Paper") != null) return;
            float w = WidthMm / 1000f, h = HeightMm / 1000f;
            MakeQuad("PaperShadow", new Vector3(w / 2f + 0.002f, -0.0006f, h / 2f - 0.003f), new Vector2(w + 0.006f, h + 0.006f), new Color(0.12f, 0.16f, 0.29f, 0.12f));
            MakeQuad("Paper", new Vector3(w / 2f, -0.0003f, h / 2f), new Vector2(w, h), Color.white);
            outline.startColor = outline.endColor = new Color(0.48f, 0.30f, 0.85f, 0.35f);
        }

        void MakeQuad(string name, Vector3 center, Vector2 size, Color color)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            var col = q.GetComponent<Collider>();
            if (col != null) Destroy(col);
            q.transform.SetParent(transform, false);
            q.transform.localPosition = center;
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // смотрит вверх
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = q.GetComponent<Renderer>();
            // Бумага прозрачная, как и линии: без явного порядка Unity сортирует их по расстоянию до камеры,
            // и бумага иногда рисуется ПОВЕРХ линий (часть штрихов ребёнка/робота «пропадала»). Бумага всегда раньше линий.
            r.material = new Material(lineMaterial) { color = color, renderQueue = name == "Paper" ? 2901 : 2900 };
        }

        /// <summary>Миллиметры листа → локальная точка (для линий, привязанных к листу).</summary>
        public static Vector3 Local(Vector2 mm, float liftMm = 1f) => new Vector3(mm.x / 1000f, liftMm / 1000f, mm.y / 1000f);

        public Vector3 ToWorld(Vector2 mm, float liftMm = 1f) => transform.TransformPoint(Local(mm, liftMm));

        public Vector2 ToSheet(Vector3 world)
        {
            var l = transform.InverseTransformPoint(world);
            return new Vector2(l.x * 1000f, l.z * 1000f);
        }

        public bool Contains(Vector2 mm, float marginMm = 0f) =>
            mm.x >= marginMm && mm.y >= marginMm && mm.x <= WidthMm - marginMm && mm.y <= HeightMm - marginMm;

        public Vector2 Clamp(Vector2 mm, float marginMm) =>
            new Vector2(Mathf.Clamp(mm.x, marginMm, WidthMm - marginMm), Mathf.Clamp(mm.y, marginMm, HeightMm - marginMm));
    }
}
