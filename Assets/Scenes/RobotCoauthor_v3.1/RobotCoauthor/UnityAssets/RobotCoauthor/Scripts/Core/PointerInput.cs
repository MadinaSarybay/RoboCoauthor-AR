using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RobotCoauthor
{
    /// <summary>Касание пальцем на планшете или мышь в редакторе. Работает с новой и старой системой ввода.</summary>
    public static class PointerInput
    {
        public static bool Pressed(out Vector2 pos)
        {
#if ENABLE_INPUT_SYSTEM
            var pen = UnityEngine.InputSystem.Pen.current; // S Pen приходит как перо, а не как касание
            if (pen != null && pen.tip.isPressed) { pos = pen.position.ReadValue(); return true; }
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed) { pos = ts.primaryTouch.position.ReadValue(); return true; }
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m != null && m.leftButton.isPressed) { pos = m.position.ReadValue(); return true; }
#else
            if (Input.touchCount > 0) { pos = Input.GetTouch(0).position; return true; }
            if (Input.GetMouseButton(0)) { pos = Input.mousePosition; return true; }
#endif
            pos = default;
            return false;
        }

        /// <summary>Имя элемента интерфейса под последним проверенным касанием (для диагностики).</summary>
        public static string LastUIHit = "";

        static readonly List<RaycastResult> results = new List<RaycastResult>();

        /// <summary>Палец над настоящей кнопкой/полем (Selectable)? Прозрачные картинки и панели не считаются.
        /// Нужен для размещения листа: невидимый элемент интерфейса не должен съедать касание.</summary>
        public static bool OverControl(Vector2 pos)
        {
            if (EventSystem.current == null) return false;
            var ped = new PointerEventData(EventSystem.current) { position = pos };
            results.Clear();
            EventSystem.current.RaycastAll(ped, results);
            var names = new System.Text.StringBuilder();
            bool control = false;
            foreach (var r in results)
            {
                if (r.gameObject == null) continue;
                if (names.Length < 60) names.Append(r.gameObject.name).Append(',');
                if (r.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null) control = true;
                else if (IsPanel(r.gameObject.transform)) control = true;
            }
            LastUIHit = names.ToString();
            return control;
        }

        // Сплошные панели, под которыми рисовать нельзя (остальные прозрачные элементы касание не забирают)
        static readonly string[] Panels = { "TherapistDrawer", "MenuScreen", "PauseScreen", "FinaleScreen", "Palette" };

        static bool IsPanel(Transform t)
        {
            for (; t != null; t = t.parent)
                foreach (var n in Panels) if (t.name == n) return true;
            return false;
        }

        /// <summary>Палец над кнопкой интерфейса? Тогда рисовать нельзя.</summary>
        public static bool OverUI(Vector2 pos)
        {
            if (EventSystem.current == null) return false;
            var ped = new PointerEventData(EventSystem.current) { position = pos };
            results.Clear();
            EventSystem.current.RaycastAll(ped, results);
            LastUIHit = results.Count > 0 && results[0].gameObject != null ? results[0].gameObject.name : "";
            return results.Count > 0;
        }
    }
}
