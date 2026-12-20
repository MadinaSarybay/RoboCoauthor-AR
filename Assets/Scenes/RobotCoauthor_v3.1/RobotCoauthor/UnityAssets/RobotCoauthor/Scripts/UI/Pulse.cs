using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>Мягкая пульсация: привлекает внимание к главной кнопке («Готово!», «Играть»).</summary>
    public class Pulse : MonoBehaviour
    {
        public float amount = 0.05f;
        public float speed = 3f;
        void OnDisable() => transform.localScale = Vector3.one;
        void Update() => transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * speed) * amount);
    }
}
