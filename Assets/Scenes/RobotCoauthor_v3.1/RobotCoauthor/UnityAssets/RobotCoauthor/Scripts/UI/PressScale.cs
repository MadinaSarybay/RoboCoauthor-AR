using UnityEngine;
using UnityEngine.EventSystems;

namespace RobotCoauthor
{
    /// <summary>Кнопка «проседает» под пальцем. Не ставить вместе с Pulse/PopIn на один объект: пульсирует родитель.</summary>
    public class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float pressed = 0.93f;
        bool down;
        float s = 1f;

        public void OnPointerDown(PointerEventData e) => down = true;
        public void OnPointerUp(PointerEventData e) => down = false;
        public void OnPointerExit(PointerEventData e) => down = false;
        void OnDisable() { down = false; s = 1f; transform.localScale = Vector3.one; }

        void Update()
        {
            float target = down ? pressed : 1f;
            if (s == target) return;
            s = Mathf.MoveTowards(s, target, Time.unscaledDeltaTime * 2.5f);
            transform.localScale = Vector3.one * s;
        }
    }
}
