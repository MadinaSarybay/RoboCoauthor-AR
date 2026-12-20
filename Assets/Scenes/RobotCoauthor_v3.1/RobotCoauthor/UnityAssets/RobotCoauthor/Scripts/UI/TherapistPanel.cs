using UnityEngine;
using UnityEngine.UI;

namespace RobotCoauthor
{
    /// <summary>
    /// Панель педагога (в v3 спрятана в выдвижную панель за шестерёнкой). Любое поле можно оставить пустым.
    /// Ссылки проставляет сборщик сцены (меню Robot Coauthor → Собрать сцену).
    /// </summary>
    public class TherapistPanel : MonoBehaviour
    {
        [Header("Логика")]
        public SessionManager session;
        public RobotController robot;
        public SheetPlacer placer;
        public CharacterHead head;

        [Header("Надписи")]
        public Text statusText;
        public Text stepText;
        public Text promptText;
        public Text headText;
        public Text hintText;

        [Header("Кнопки")]
        public Button btnPlace, btnStart, btnNext, btnChildDone, btnRepeat, btnStop;
        public Button btnMode, btnKZ, btnRU, btnEN;
        [Tooltip("Необязательно: переключатель автоперехода между шагами")]
        public Button btnAuto;
        public InputField urlField, participantField;

        string hint = "";

        void Awake()
        {
            On(btnPlace, () => placer.BeginPlacement());
            On(btnStart, () => session.StartSession());
            On(btnNext, () => session.Next());
            On(btnChildDone, () => session.ChildTurnDone());
            On(btnRepeat, () => session.RepeatStep());
            On(btnStop, () => session.EmergencyStop());
            On(btnMode, ToggleMode);
            On(btnAuto, () => AppSettings.I.autoAdvance = !AppSettings.I.autoAdvance);
            On(btnKZ, () => SetLang(Language.KZ));
            On(btnRU, () => SetLang(Language.RU));
            On(btnEN, () => SetLang(Language.EN));
            if (urlField != null) urlField.onEndEdit.AddListener(OnUrlEdited);
            if (participantField != null)
                participantField.onEndEdit.AddListener(v => { AppSettings.I.participantId = v.Trim(); AppSettings.I.Save(); });
            placer.Hint += h => hint = h;
        }

        static void On(Button b, UnityEngine.Events.UnityAction a) { if (b != null) b.onClick.AddListener(a); }

        void Start()
        {
            AddQuitButton();
            AddArToggle();
            if (urlField != null) urlField.text = AppSettings.I.bridgeUrl;
            if (participantField != null) participantField.text = AppSettings.I.participantId;
        }

        // ---------- выход из приложения ----------
        Button btnQuit;
        LocalizedText quitLabel;
        float quitArmedUntil = -1f;

        /// <summary>Кнопку «Выйти» делаем из кнопки «Ход ребёнка завершён»: сцену пересобирать не нужно.
        /// Нужно нажать дважды за 3 секунды, чтобы ребёнок не закрыл игру случайно.</summary>
        void AddQuitButton()
        {
            if (btnChildDone == null || btnQuit != null) return;
            var src = (RectTransform)btnChildDone.transform;
            var go = Instantiate(btnChildDone.gameObject, src.parent);
            go.name = "BtnQuit";
            var rt = (RectTransform)go.transform;
            // делим ряд: слева «Ход ребёнка завершён», справа «Выйти»
            src.anchorMax = new Vector2(src.anchorMin.x + (src.anchorMax.x - src.anchorMin.x) * 0.64f, src.anchorMax.y);
            rt.anchorMin = new Vector2(src.anchorMax.x + 0.02f, rt.anchorMin.y);
            rt.offsetMin = src.offsetMin; rt.offsetMax = src.offsetMax;
            btnQuit = go.GetComponent<Button>();
            btnQuit.onClick = new Button.ButtonClickedEvent();
            btnQuit.onClick.AddListener(OnQuit);
            var img = go.GetComponent<Image>();
            if (img != null) img.color = new Color(0.35f, 0.40f, 0.44f);
            quitLabel = go.GetComponentInChildren<LocalizedText>(true);
            if (quitLabel == null)
            {
                var t = go.GetComponentInChildren<Text>(true);
                if (t != null) quitLabel = t.gameObject.AddComponent<LocalizedText>();
            }
            SetQuitLabel("btn_quit");
        }

        /// <summary>«AR: вкл/выкл» справа от «Повторить шаг». Выкл = лист на экране без камеры (запасной режим).
        /// Переключение перезапускает сцену.</summary>
        void AddArToggle()
        {
            if (btnRepeat == null || !Application.isMobilePlatform) return;
            var src = (RectTransform)btnRepeat.transform;
            var go = Instantiate(btnRepeat.gameObject, src.parent);
            go.name = "BtnArToggle";
            var rt = (RectTransform)go.transform;
            float w = src.anchorMax.x - src.anchorMin.x;
            src.anchorMax = new Vector2(src.anchorMin.x + w * 0.48f, src.anchorMax.y);
            rt.anchorMin = new Vector2(src.anchorMax.x + w * 0.04f, rt.anchorMin.y);
            rt.offsetMin = src.offsetMin; rt.offsetMax = src.offsetMax;
            var b = go.GetComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(() =>
            {
                if (robot != null) robot.EmergencyStop();
                AppSettings.ForceNoAR = !AppSettings.ForceNoAR;
                SessionLogger.I?.Event("ar_toggle", AppSettings.ForceNoAR ? "off" : "on");
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            });
            var lt = go.GetComponentInChildren<LocalizedText>(true);
            if (lt == null) { var t = go.GetComponentInChildren<Text>(true); if (t != null) lt = t.gameObject.AddComponent<LocalizedText>(); }
            if (lt != null) { lt.key = AppSettings.ForceNoAR ? "btn_ar_off" : "btn_ar_on"; lt.Refresh(); }
        }

        void SetQuitLabel(string key)
        {
            if (quitLabel == null) return;
            quitLabel.key = key;
            quitLabel.Refresh();
        }

        void OnQuit()
        {
            if (Time.unscaledTime > quitArmedUntil)
            {
                quitArmedUntil = Time.unscaledTime + 3f;
                SetQuitLabel("btn_quit_confirm");
                return;
            }
            if (robot != null) robot.EmergencyStop(); // робот не должен доехать штрих после выхода
            SessionLogger.I?.Event("app_quit_button");
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        void LateUpdate()
        {
            if (quitArmedUntil > 0f && Time.unscaledTime > quitArmedUntil)
            {
                quitArmedUntil = -1f;
                SetQuitLabel("btn_quit");
            }
        }

        void SetLang(Language l)
        {
            AppSettings.I.language = l;
            AppSettings.I.Save();
            L10n.Set(l);
        }

        void ToggleMode()
        {
            var s = AppSettings.I;
            s.robotMode = s.robotMode == RobotMode.Mock ? RobotMode.Bridge : RobotMode.Mock;
            s.Save();
            robot.CreateBackend();
        }

        void OnUrlEdited(string v)
        {
            AppSettings.I.bridgeUrl = v.Trim();
            AppSettings.I.Save();
            if (AppSettings.I.robotMode == RobotMode.Bridge) robot.CreateBackend();
        }

        void Update()
        {
            bool placed = SheetSpace.I != null && SheetSpace.I.IsPlaced;
            var s = AppSettings.I;

            if (btnStart != null) btnStart.interactable = placed && !session.Running;
            if (btnNext != null) btnNext.interactable = session.WaitingForNext;
            if (btnChildDone != null) btnChildDone.interactable = session.WaitingForChild;
            if (btnRepeat != null) btnRepeat.interactable = session.CurrentIndex >= 0 && !session.Finished;
            if (btnPlace != null) btnPlace.interactable = !session.Running;
            if (btnMode != null)
            {
                btnMode.interactable = !session.Running;
                btnMode.GetComponentInChildren<Text>().text = L10n.T(s.robotMode == RobotMode.Mock ? "mode_mock" : "mode_bridge");
            }
            if (btnAuto != null) btnAuto.GetComponentInChildren<Text>().text = L10n.T(s.autoAdvance ? "g_auto_on" : "g_auto_off");
            if (urlField != null) urlField.gameObject.SetActive(s.robotMode == RobotMode.Bridge);

            // Строка статуса: робот + чей ход
            string status = L10n.T(robot.StateKey);
            if (session.Stopped) status = L10n.T("st_stopped");
            if (session.Turn == Turn.Robot) status += "  •  " + L10n.T("turn_robot");
            if (session.Turn == Turn.Child) status += "  •  " + L10n.T("turn_child");
            if (!string.IsNullOrEmpty(robot.LastMessage) && robot.StateKey == "st_disconnected") status += "  (" + robot.LastMessage + ")";
            if (statusText != null) statusText.text = status;

            var step = session.Current;
            if (stepText != null) stepText.text = step != null ? L10n.T(step.titleKey) + $"   [{session.CurrentIndex + 1}/{session.Steps.Count}]" : "";
            if (promptText != null)
            {
                promptText.text = L10n.T(session.CurrentSayKey);
                promptText.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(session.CurrentSayKey));
            }
            if (headText != null) headText.text = head.Describe();

            if (hintText != null)
            {
                if (session.Finished) hintText.text = L10n.T("st_finished") + "\n" + SessionLogger.I.EventsPath;
                else if (!placed && !placer.IsPlacing) hintText.text = L10n.T("place_need");
                else hintText.text = hint;
            }
        }
    }
}
