using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RobotCoauthor
{
    /// <summary>Конфетти поверх экрана награды. Только картинка: не ловит касания.</summary>
    public class Confetti : MonoBehaviour
    {
        public Sprite sprite;
        public int count = 70;
        public Color[] colors =
        {
            new Color(1f, 0.79f, 0.24f), new Color(0.24f, 0.80f, 0.42f), new Color(0.48f, 0.30f, 0.85f),
            new Color(1f, 0.54f, 0.24f), new Color(0.09f, 0.72f, 0.65f), new Color(0.94f, 0.36f, 0.55f)
        };

        class Bit { public RectTransform rt; public Vector2 v; public float spin; }
        readonly List<Bit> bits = new List<Bit>();

        public void Burst()
        {
            Clear();
            var area = ((RectTransform)transform).rect;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("c", typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(transform, false);
                rt.sizeDelta = new Vector2(Random.Range(14f, 26f), Random.Range(22f, 38f));
                rt.anchoredPosition = new Vector2(Random.Range(area.xMin, area.xMax), area.yMax + Random.Range(0f, 400f));
                rt.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                var img = go.GetComponent<Image>();
                img.sprite = sprite;
                img.color = colors[Random.Range(0, colors.Length)];
                img.raycastTarget = false;
                bits.Add(new Bit { rt = rt, v = new Vector2(Random.Range(-60f, 60f), Random.Range(-420f, -260f)), spin = Random.Range(-240f, 240f) });
            }
        }

        public void Clear()
        {
            foreach (var b in bits) if (b.rt != null) Destroy(b.rt.gameObject);
            bits.Clear();
        }

        void OnDisable() => Clear();

        void Update()
        {
            if (bits.Count == 0) return;
            float dt = Time.unscaledDeltaTime;
            float bottom = ((RectTransform)transform).rect.yMin - 60f;
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.rt.anchoredPosition += new Vector2(b.v.x + Mathf.Sin(Time.unscaledTime * 3f + i) * 40f, b.v.y) * dt;
                b.rt.localRotation *= Quaternion.Euler(0, 0, b.spin * dt);
                if (b.rt.anchoredPosition.y < bottom) { Destroy(b.rt.gameObject); bits.RemoveAt(i); }
            }
        }
    }
}
