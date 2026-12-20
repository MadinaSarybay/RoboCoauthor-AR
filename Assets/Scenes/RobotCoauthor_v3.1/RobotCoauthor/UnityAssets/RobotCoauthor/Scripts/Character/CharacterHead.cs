using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Голова-персонаж (ESP32-S3). Unity шлёт команду в мост, мост пересылает её на ESP32 по UDP.
    /// Пока головы нет, её действия видны строкой в интерфейсе.
    /// Взгляд НЕ на ребёнка (на лист, солнце, домик) записывается в лог как «приглашение к совместному вниманию» (bid).
    /// </summary>
    public class CharacterHead : MonoBehaviour
    {
        public RobotController robot;
        public string CurrentLook { get; private set; } = "";
        public string CurrentEmotion { get; private set; } = "neutral";
        public event System.Action Changed;

        public void Look(string target, string emotion, string sayKey, bool isBid)
        {
            CurrentLook = target;
            CurrentEmotion = string.IsNullOrEmpty(emotion) ? "neutral" : emotion;
            robot.Head(target, CurrentEmotion, sayKey);
            SessionLogger.I?.Event("head_look", target + " emotion=" + CurrentEmotion);
            if (isBid) SessionLogger.I?.MarkBid(target);
            Changed?.Invoke();
        }

        public string Describe() =>
            string.IsNullOrEmpty(CurrentLook) ? "" : L10n.F("head_looks", L10n.T("look_" + CurrentLook)) + "  (" + CurrentEmotion + ")";
    }
}
