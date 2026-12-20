using UnityEngine;
using UnityEngine.UI;

namespace RobotCoauthor
{
    /// <summary>Повесьте на Text и укажите ключ из L10n: текст сам меняется при смене языка.</summary>
    [RequireComponent(typeof(Text))]
    public class LocalizedText : MonoBehaviour
    {
        public string key;
        Text text;

        void OnEnable()
        {
            text = GetComponent<Text>();
            L10n.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => L10n.Changed -= Refresh;

        public void Refresh()
        {
            if (text != null && !string.IsNullOrEmpty(key)) text.text = L10n.T(key);
        }
    }
}
