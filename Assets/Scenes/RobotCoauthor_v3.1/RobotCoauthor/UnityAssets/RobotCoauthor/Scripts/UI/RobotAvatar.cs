using UnityEngine;
using UnityEngine.UI;

namespace RobotCoauthor
{
    /// <summary>
    /// Мультяшное лицо робота в интерфейсе. Повторяет то, что делает голова-персонаж:
    /// смотрит на ребёнка (зрачки по центру) или на лист (зрачки вниз), радуется, моргает,
    /// «говорит», пока видна реплика, и мигает антенной, пока Dobot рисует.
    /// Части лица собирает SceneBuilder; если какой-то части нет, она просто пропускается.
    /// </summary>
    public class RobotAvatar : MonoBehaviour
    {
        public CharacterHead head;
        public RobotController robot;
        public RectTransform leftEye, rightEye, mouth;
        public Image antennaLight;
        public bool sleeping;    // пауза/СТОП: глаза закрыты
        public bool talking;     // видна реплика: рот двигается

        Vector2 lBase, rBase;
        float nextBlink = 2f, blinkT = -1f;
        Vector2 look, lookTarget;
        static readonly Color lightIdle = new Color(1f, 0.79f, 0.24f);
        static readonly Color lightBusy = new Color(1f, 0.35f, 0.25f);

        void Awake()
        {
            if (leftEye != null) lBase = leftEye.anchoredPosition;
            if (rightEye != null) rBase = rightEye.anchoredPosition;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            string target = head != null ? head.CurrentLook : "child";
            bool happy = head != null && head.CurrentEmotion == "happy";

            // куда смотрим: на ребёнка — прямо, на лист/перо/фигуру — вниз и немного в сторону
            switch (target)
            {
                case "sheet": lookTarget = new Vector2(0f, -10f); break;
                case "pen": lookTarget = new Vector2(8f, -10f); break;
                case "sun": lookTarget = new Vector2(-8f, -6f); break;
                case "house": lookTarget = new Vector2(8f, -6f); break;
                default: lookTarget = Vector2.zero; break;
            }
            look = Vector2.Lerp(look, lookTarget, dt * 6f);

            // моргание
            float eyeY = 1f;
            if (sleeping) eyeY = 0.12f;
            else
            {
                if (blinkT < 0f && Time.unscaledTime > nextBlink) blinkT = 0f;
                if (blinkT >= 0f)
                {
                    blinkT += dt;
                    eyeY = Mathf.Lerp(1f, 0.1f, 1f - Mathf.Abs(blinkT / 0.08f - 1f));
                    if (blinkT > 0.16f) { blinkT = -1f; nextBlink = Time.unscaledTime + Random.Range(2.2f, 4.5f); eyeY = 1f; }
                }
                if (happy) eyeY = Mathf.Min(eyeY, 0.55f); // «улыбающиеся» глаза
            }

            if (leftEye != null) { leftEye.anchoredPosition = lBase + look; leftEye.localScale = new Vector3(1f, eyeY, 1f); }
            if (rightEye != null) { rightEye.anchoredPosition = rBase + look; rightEye.localScale = new Vector3(1f, eyeY, 1f); }

            if (mouth != null)
            {
                float w = happy ? 1.35f : 1f;
                float h = talking && !sleeping ? 0.6f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 11f)) * 0.9f : 0.6f;
                mouth.localScale = new Vector3(w, h, 1f);
            }

            if (antennaLight != null)
            {
                bool busy = robot != null && robot.IsBusy;
                antennaLight.color = busy
                    ? Color.Lerp(lightIdle, lightBusy, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f))
                    : sleeping ? new Color(0.6f, 0.6f, 0.65f) : lightIdle;
            }
        }
    }
}
