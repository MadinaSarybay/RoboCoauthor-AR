using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>Режим робота: Mock = робот симулируется прямо в приложении, Bridge = настоящий Dobot через Python-мост.</summary>
    public enum RobotMode { Mock, Bridge }
    public enum ScenarioKind { CoDraw, SunHouse, Template }

    /// <summary>
    /// Все настройки в одном месте. Меняйте их в инспекторе (объект "App")
    /// или прямо в приложении (кнопка режима, поля адреса и кода ребёнка).
    /// Значения из приложения сохраняются в PlayerPrefs и важнее инспектора.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class AppSettings : MonoBehaviour
    {
        public static AppSettings I { get; private set; }

        /// <summary>Режим без AR на планшете: лист на экране, как в редакторе. Включается в панели педагога.</summary>
        public static bool ForceNoAR
        {
            get => PlayerPrefs.GetInt("rc_noar", 0) == 1;
            set { PlayerPrefs.SetInt("rc_noar", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        [Header("Робот")]
        public RobotMode robotMode = RobotMode.Mock;
        [Tooltip("Адрес Python-моста на ноутбуке. IP ноутбука видно в окне моста при запуске.")]
        public string bridgeUrl = "ws://192.168.1.10:8765";

        [Header("Лист бумаги, мм (A5 вертикально)")]
        public float sheetWidthMm = 148f;
        public float sheetHeightMm = 210f;
        [Tooltip("Робот не подходит к краю листа ближе этого расстояния")]
        public float safetyMarginMm = 8f;

        [Header("Скорость робота, мм/с")]
        public float robotSpeedMmS = 40f;
        [Tooltip("Жёсткий предел. Python-мост тоже проверяет скорость.")]
        public float maxRobotSpeedMmS = 60f;

        [Header("Занятие")]
        public string participantId = "P01";
        [Tooltip("Если выключено, педагог сам нажимает «Далее» после каждого шага")]
        public bool autoAdvance = false;
        [Tooltip("Ребёнок рисует пальцем на планшете (иначе рисует фломастером на бумаге)")]
        public bool childDrawsOnTablet = true;
        [Tooltip("CoDraw: ребёнок рисует на планшете, робот переносит и отвечает. SunHouse: старый сценарий «Солнце и дом».")]
        public ScenarioKind scenario = ScenarioKind.CoDraw;
        [Tooltip("Режим «по шаблону»: dino / car / house / rocket")]
        public string templateTheme = "dino";
        [Tooltip("Таймер хода ребёнка на экране, секунды (только подсказка: ход не заканчивается сам)")]
        public float childTurnSeconds = 30f;
        public Language language = Language.RU;

        void Awake()
        {
            I = this;
            Load();
            L10n.Set(language);
        }

        public void Load()
        {
            robotMode = (RobotMode)PlayerPrefs.GetInt("rc_robotMode", (int)robotMode);
            bridgeUrl = PlayerPrefs.GetString("rc_bridgeUrl", bridgeUrl);
            participantId = PlayerPrefs.GetString("rc_participant", participantId);
            language = (Language)PlayerPrefs.GetInt("rc_lang", (int)language);
            scenario = (ScenarioKind)PlayerPrefs.GetInt("rc_scenario", (int)scenario);
            templateTheme = PlayerPrefs.GetString("rc_theme", templateTheme);
        }

        public void Save()
        {
            PlayerPrefs.SetInt("rc_robotMode", (int)robotMode);
            PlayerPrefs.SetString("rc_bridgeUrl", bridgeUrl);
            PlayerPrefs.SetString("rc_participant", participantId);
            PlayerPrefs.SetInt("rc_lang", (int)language);
            PlayerPrefs.SetInt("rc_scenario", (int)scenario);
            PlayerPrefs.SetString("rc_theme", templateTheme ?? "dino");
            PlayerPrefs.Save();
        }
    }
}
