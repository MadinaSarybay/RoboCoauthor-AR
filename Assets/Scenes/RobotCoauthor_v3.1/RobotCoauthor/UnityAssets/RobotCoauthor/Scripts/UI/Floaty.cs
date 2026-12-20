using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>Медленное покачивание вверх-вниз (аватар, декор).</summary>
    public class Floaty : MonoBehaviour
    {
        public float amplitude = 10f;
        public float speed = 1.6f;
        public float phase;
        RectTransform rt;
        Vector2 basePos;

        void Awake() { rt = (RectTransform)transform; basePos = rt.anchoredPosition; }
        void Update() => rt.anchoredPosition = basePos + new Vector2(0f, Mathf.Sin(Time.unscaledTime * speed + phase) * amplitude);
    }
}
