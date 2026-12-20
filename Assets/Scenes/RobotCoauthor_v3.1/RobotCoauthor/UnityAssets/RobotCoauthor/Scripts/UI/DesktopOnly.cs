using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>Объект нужен только без AR (ноутбук/редактор): светлый фон рабочего места. На планшете фон — камера.</summary>
    public class DesktopOnly : MonoBehaviour
    {
        void Awake() { if (!SheetPlacer.DesktopMode) gameObject.SetActive(false); }
    }
}
