using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>Появление «с пружинкой» при каждом включении объекта (экраны, облачко реплики, баннеры).</summary>
    public class PopIn : MonoBehaviour
    {
        public float duration = 0.35f;
        public float from = 0.6f;
        float t;

        void OnEnable() { t = 0f; transform.localScale = Vector3.one * from; }

        public void Replay() { t = 0f; transform.localScale = Vector3.one * from; }

        void Update()
        {
            if (t >= duration) return;
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            // easeOutBack: лёгкий перелёт за 1 и возврат
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float e = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1f, e);
        }
    }
}
