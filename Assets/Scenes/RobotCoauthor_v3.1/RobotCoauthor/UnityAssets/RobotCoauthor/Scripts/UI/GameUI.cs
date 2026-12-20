using UnityEngine;
using UnityEngine.UI;

namespace RobotCoauthor
{
    /// <summary>
    /// Игровой интерфейс для ребёнка. Две игры:
    ///  • «Рисуем по шаблону» (Динозавр, Машинка, Домик, Ракета): «Нарисуй: голову», пунктир, таймер, палитра;
    ///  • «Свободный рисунок»: ребёнок рисует что хочет, робот переносит и отвечает своей линией.
    /// Экраны: меню → игра → пауза после СТОП → финал. Логику занятия не трогает: только вызывает методы SessionManager.
    /// Панель педагога (режим робота, адрес моста, код ребёнка, «Далее», «Повторить») открывается кнопкой «Педагог».
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        [Header("Логика")]
        public SessionManager session;
        public RobotController robot;
        public SheetPlacer placer;
        public CharacterHead head;
        public ChildDrawing childDrawing;

        [Header("Экраны")]
        public GameObject menuScreen;
        public GameObject hud;
        public GameObject placeBanner;
        public GameObject pauseScreen;
        public GameObject finaleScreen;
        public GameObject therapistDrawer;

        [Header("Меню")]
        public Button btnPlay;
        public Text playLabel;
        public Text playerText;
        public Image robotDot;
        public Text robotChipText;
        public Button btnKZ, btnRU, btnEN;
        public Button btnModeTemplate, btnModeFree;
        public Image modeTemplateBg, modeFreeBg;
        public Text[] modeTemplateTexts, modeFreeTexts;
        public GameObject themeRow;
        public Button[] themeButtons;
        public Image[] themeStars;

        [Header("Игра")]
        public Text roundText;
        public Image[] roundStars;
        public Image childSide, robotSide;
        public Text childSideText, robotSideText;
        public GameObject bubble;
        public Text bubbleText;
        public RobotAvatar avatar;
        [Tooltip("3D-персонаж у листа. Если он есть, плоский робот в углу экрана прячется.")]
        public ARAvatar avatar3D;
        public GameObject doneHolder;
        public Button btnDone;
        public Button btnNext;
        public Button btnStop;
        public Button btnHome;
        public Image hudRobotDot;
        public Text hudRobotText;
        public GameObject turnBanner;
        public Text turnBannerText;
        public Text placeHintText;
        public GameObject taskCard;
        public Text taskTitle, taskText;
        public GameObject timerCard;
        public Image timerRing;
        public Text timerText;
        public GameObject palette;
        public Button[] colorButtons;
        public Image[] colorRings;
        public Button btnUndo, btnErase;
        public Text modeLabel;

        [Header("Пауза")]
        public Button btnResume, btnPauseMenu;
        public RobotAvatar pauseAvatar;

        [Header("Финал")]
        public Image[] stars;
        public Text finaleTitle;
        public Button btnAgain, btnFinaleMenu;
        public Confetti confetti;

        [Header("Общее")]
        public Button btnGear, btnDrawerClose;

        public static readonly Color Green = new Color(0.24f, 0.80f, 0.42f);
        public static readonly Color Teal = new Color(0.27f, 0.77f, 0.72f);
        public static readonly Color Blue = new Color(0.26f, 0.53f, 0.98f);
        public static readonly Color Purple = new Color(0.52f, 0.36f, 0.92f);
        public static readonly Color Yellow = new Color(1f, 0.80f, 0.27f);
        public static readonly Color Orange = new Color(1f, 0.56f, 0.30f);
        public static readonly Color Pink = new Color(0.98f, 0.40f, 0.56f);
        public static readonly Color Red = new Color(0.94f, 0.27f, 0.23f);
        public static readonly Color Navy = new Color(0.12f, 0.16f, 0.29f);
        public static readonly Color StarOff = new Color(0.88f, 0.89f, 0.94f);
        public static readonly Color[] Palette = { Blue, Orange, Purple, Teal, Pink };

        bool inMenu = true;
        bool waitingPlacement;
        string hint = "";
        string lastSay = "";
        Turn lastTurn = Turn.None;
        float bannerUntil;
        bool finaleShown;
        float finaleT;
        int colorIndex;
        ScenarioKind chosenKind = ScenarioKind.Template;
        string chosenTheme = "dino";

        void Awake()
        {
            On(btnPlay, Play);
            On(btnDone, () => session.ChildTurnDone());
            On(btnNext, () => session.Next());
            On(btnStop, () => session.EmergencyStop());
            On(btnHome, ToMenu);
            On(btnResume, () => session.RepeatStep());
            On(btnPauseMenu, ToMenu);
            On(btnAgain, () => { finaleShown = false; session.StartSession(); });
            On(btnFinaleMenu, ToMenu);
            On(btnKZ, () => SetLang(Language.KZ));
            On(btnRU, () => SetLang(Language.RU));
            On(btnEN, () => SetLang(Language.EN));
            On(btnModeTemplate, () => Choose(ScenarioKind.Template, chosenTheme));
            On(btnModeFree, () => Choose(ScenarioKind.CoDraw, chosenTheme));
            On(btnUndo, () => session.UndoChildStroke());
            On(btnErase, () => session.ClearChildTurn());
            if (themeButtons != null)
                for (int i = 0; i < themeButtons.Length && i < TemplateLibrary.Themes.Length; i++)
                {
                    string t = TemplateLibrary.Themes[i];
                    On(themeButtons[i], () => Choose(ScenarioKind.Template, t));
                }
            if (colorButtons != null)
                for (int i = 0; i < colorButtons.Length; i++)
                {
                    int k = i;
                    On(colorButtons[i], () => SetColor(k));
                }
            On(btnGear, () => { if (therapistDrawer != null) therapistDrawer.SetActive(!therapistDrawer.activeSelf); });
            On(btnDrawerClose, () => { if (therapistDrawer != null) therapistDrawer.SetActive(false); });
            if (placer != null) placer.Hint += h => hint = h;
            if (therapistDrawer != null) therapistDrawer.SetActive(false);
        }

        void Start()
        {
            var s = AppSettings.I;
            chosenKind = s.scenario;
            chosenTheme = string.IsNullOrEmpty(s.templateTheme) ? TemplateLibrary.Themes[0] : s.templateTheme;
            SetColor(0);
            AddCenterPlaceButton();
        }

        /// <summary>Кнопка «Поставить лист по центру» под баннером размещения (делается из «В меню», сцену пересобирать не нужно).</summary>
        void AddCenterPlaceButton()
        {
            if (btnHome == null || placeBanner == null || placer == null) return;
            var go = Instantiate(btnHome.gameObject, placeBanner.transform);
            go.name = "BtnPlaceCenter";
            go.SetActive(true);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -24f);
            rt.sizeDelta = new Vector2(640f, 100f);
            var b = go.GetComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(() => placer.PlaceAtScreenCenter());
            var lt = go.GetComponentInChildren<LocalizedText>(true);
            if (lt != null) { lt.key = "place_center"; lt.Refresh(); }
            else { var t = go.GetComponentInChildren<Text>(true); if (t != null) t.text = L10n.T("place_center"); }
        }

        static void On(Button b, UnityEngine.Events.UnityAction a) { if (b != null) b.onClick.AddListener(a); }

        void SetLang(Language l)
        {
            AppSettings.I.language = l;
            AppSettings.I.Save();
            L10n.Set(l);
        }

        void Choose(ScenarioKind kind, string theme)
        {
            chosenKind = kind;
            chosenTheme = theme;
            AppSettings.I.scenario = kind;
            AppSettings.I.templateTheme = theme;
            AppSettings.I.Save();
        }

        void SetColor(int i)
        {
            colorIndex = Mathf.Clamp(i, 0, Palette.Length - 1);
            if (childDrawing != null) childDrawing.InkColor = Palette[colorIndex];
        }

        void Play()
        {
            inMenu = false;
            finaleShown = false;
            playPressedAt = Time.unscaledTime;
            try
            {
                session.SetScenario(chosenKind, chosenTheme);
                if (SheetSpace.I != null && SheetSpace.I.IsPlaced) session.StartSession();
                else { waitingPlacement = true; placer.BeginPlacement(); }
            }
            catch (System.Exception e) { lastError = e.GetType().Name + ": " + e.Message; Debug.LogException(e); }
        }

        // ---- диагностика «пустого экрана»: игра не в меню, но ни один экран не показан ----
        static string lastError = "";
        float playPressedAt = -1f;
        void OnEnable() => Application.logMessageReceived += CatchLog;
        void OnDisable() => Application.logMessageReceived -= CatchLog;
        static void CatchLog(string msg, string stack, LogType type)
        {
            if ((type == LogType.Exception || type == LogType.Error) && lastError.Length == 0)
            {
                var first = stack != null ? stack.Split('\n')[0] : "";
                lastError = msg + (first.Length > 0 ? " @ " + first : "");
                if (lastError.Length > 220) lastError = lastError.Substring(0, 220);
            }
        }

        void ToMenu()
        {
            if (session.Running) session.EmergencyStop(); // выход из игры всегда сначала останавливает робота
            inMenu = true;
            waitingPlacement = false;
            finaleShown = false;
        }

        void Update()
        {
            bool placed = SheetSpace.I != null && SheetSpace.I.IsPlaced;
            if (inMenu && session.Running) inMenu = false; // педагог нажал «Старт» в своей панели

            if (waitingPlacement && placed && !placer.IsPlacing)
            {
                waitingPlacement = false;
                session.StartSession();
            }

            bool started = session.CurrentIndex >= 0;
            bool paused = !inMenu && session.Stopped;
            bool finished = !inMenu && session.Finished;
            bool placing = !inMenu && !paused && !finished && (placer.IsPlacing || waitingPlacement || !placed);
            bool playing = !inMenu && !paused && !finished && !placing && started;

            Show(menuScreen, inMenu);
            Show(placeBanner, placing);
            Show(hud, playing);
            Show(pauseScreen, paused);
            Show(finaleScreen, finished);
            // Застряли: не меню, не поиск листа, не игра, не пауза, не финал. Раньше это был пустой экран без кнопок.
            bool stuck = !inMenu && !placing && !playing && !paused && !finished;
            if (stuck && placed && !session.Running && Time.unscaledTime - playPressedAt > 0.5f && lastError.Length == 0)
            {
                try { session.StartSession(); } catch (System.Exception e) { lastError = e.GetType().Name + ": " + e.Message; }
            }
            if (stuck)
            {
                Show(placeBanner, true);
                if (placeHintText != null)
                    placeHintText.text = "Игра не запустилась. Нажмите «В меню» и пришлите фото.\n"
                        + "running=" + session.Running + " step=" + session.CurrentIndex + " placed=" + placed
                        + (lastError.Length > 0 ? "\n" + lastError : "");
            }
            Show(btnHome != null ? btnHome.gameObject : null, playing || placing || stuck);

            UpdateRobotChip(robotDot, robotChipText);
            UpdateRobotChip(hudRobotDot, hudRobotText);
            HighlightLang();

            if (inMenu) UpdateMenu(placed);

            if (placing && placeHintText != null)
                placeHintText.text = string.IsNullOrEmpty(hint) ? L10n.T("place_scan") : hint;

            if (playing) UpdateHud();

            if (avatar != null) { avatar.sleeping = false; Show(avatar.gameObject, avatar3D == null); }
            if (pauseAvatar != null) pauseAvatar.sleeping = true;

            if (finished) UpdateFinale(); else finaleShown = false;
        }

        // ---------------- меню ----------------
        void UpdateMenu(bool placed)
        {
            if (playLabel != null) playLabel.text = L10n.T(placed ? "g_play" : "g_place_and_play");
            if (playerText != null) playerText.text = L10n.F("g_player", AppSettings.I.participantId);
            bool tpl = chosenKind == ScenarioKind.Template;
            ModeCard(modeTemplateBg, modeTemplateTexts, tpl);
            ModeCard(modeFreeBg, modeFreeTexts, !tpl);
            Show(themeRow, tpl);
            if (themeButtons == null) return;
            for (int i = 0; i < themeButtons.Length && i < TemplateLibrary.Themes.Length; i++)
            {
                bool on = TemplateLibrary.Themes[i] == chosenTheme;
                var img = themeButtons[i].GetComponent<Image>();
                if (img != null) img.color = on ? Teal : Color.white;
                var label = themeButtons[i].GetComponentInChildren<Text>();
                if (label != null) { label.text = L10n.T(TemplateLibrary.ThemeKey(TemplateLibrary.Themes[i])); label.color = on ? Color.white : Navy; }
                if (themeStars != null && i < themeStars.Length) themeStars[i].color = on ? Yellow : StarOff;
            }
        }

        static void ModeCard(Image bg, Text[] texts, bool on)
        {
            if (bg != null) bg.color = on ? Teal : Color.white;
            if (texts != null) foreach (var t in texts) if (t != null) t.color = on ? Color.white : Navy;
        }

        // ---------------- игра ----------------
        void UpdateHud()
        {
            var step = session.Current;
            bool tpl = session.Scenario == ScenarioKind.Template;

            // круг 1/3 и звёзды
            int total, current;
            if (session.Scenario == ScenarioKind.SunHouse) { total = session.Steps.Count; current = session.CurrentIndex + 1; }
            else { total = tpl ? TemplateScenario.Rounds : CoDrawScenario.Rounds; current = RoundOf(step, total); }
            if (roundText != null)
                roundText.text = session.Scenario == ScenarioKind.SunHouse ? L10n.F("g_step", current, total)
                               : current == 0 ? L10n.T("g_get_ready") : L10n.F("g_round", current, total);
            if (roundStars != null)
                for (int i = 0; i < roundStars.Length; i++) roundStars[i].color = i < current ? Yellow : StarOff;

            // чей ход: ребёнок → робот
            bool childTurn = session.Turn == Turn.Child || (step != null && step.kind == StepKind.ChildTurn);
            bool robotTurn = !childTurn && step != null &&
                             (session.Turn == Turn.Robot || step.kind == StepKind.ChildCopy || step.kind == StepKind.RobotReply || step.kind == StepKind.RobotDraw);
            Side(childSide, childSideText, childTurn, Blue);
            Side(robotSide, robotSideText, robotTurn, Purple);

            // реплика робота
            string say = session.CurrentSayKey;
            bool hasSay = !string.IsNullOrEmpty(say);
            Show(bubble, hasSay);
            if (hasSay && bubbleText != null) bubbleText.text = Say(step, say);
            if (say != lastSay)
            {
                lastSay = say;
                var pop = bubble != null ? bubble.GetComponent<PopIn>() : null;
                if (pop != null && hasSay) pop.Replay();
            }
            if (avatar != null) avatar.talking = hasSay && !childTurn;

            // задание: «Нарисуй: голову» (шаблон), «Робот рисует: тело», «Рисуй что хочешь!» (свободно)
            bool robotPart = tpl && step != null && step.kind == StepKind.RobotDraw;
            Show(taskCard, childTurn || robotPart);
            if (taskTitle != null) taskTitle.text = L10n.T(childTurn ? "g_task_draw" : "g_task_robot");
            if (taskText != null)
                taskText.text = step != null && !string.IsNullOrEmpty(step.partKey) && step.partKey.StartsWith("tpl_")
                    ? L10n.T(step.partKey) : L10n.T("g_task_free");

            // таймер и палитра только в ход ребёнка
            Show(timerCard, session.WaitingForChild);
            Show(palette, session.WaitingForChild);
            if (session.WaitingForChild) UpdateTimer();
            if (colorRings != null)
                for (int i = 0; i < colorRings.Length; i++) colorRings[i].enabled = i == colorIndex;
            if (btnUndo != null) btnUndo.interactable = session.ChildStrokesThisTurn > 0;
            if (btnErase != null) btnErase.interactable = session.ChildStrokesThisTurn > 0;

            // большой баннер при передаче хода
            if (session.Turn != lastTurn)
            {
                if (session.Turn == Turn.Child) ShowBanner("g_banner_child");
                else if (session.Turn == Turn.Robot && step != null && (step.kind == StepKind.RobotReply || step.kind == StepKind.RobotDraw)) ShowBanner("g_banner_robot");
                lastTurn = session.Turn;
            }
            Show(turnBanner, Time.unscaledTime < bannerUntil);

            Show(doneHolder, session.WaitingForChild);
            Show(btnNext != null ? btnNext.gameObject : null, session.WaitingForNext);

            if (modeLabel != null)
                modeLabel.text = tpl ? L10n.F("g_mode_label", L10n.T("g_mode_tpl"), L10n.T(TemplateLibrary.ThemeKey(session.Theme)))
                                     : L10n.F("g_mode_label", L10n.T("g_mode_free"), L10n.T("g_card_title"));
            if (modeLabel != null && childDrawing != null && !string.IsNullOrEmpty(childDrawing.Debug))
                modeLabel.text += "   [" + childDrawing.Debug + "]";
        }

        string Say(SessionStep step, string say)
        {
            string text = L10n.T(say);
            if (step != null && !string.IsNullOrEmpty(step.partKey) && text.Contains("{0}"))
                text = string.Format(text, L10n.T(step.partKey));
            return text;
        }

        void UpdateTimer()
        {
            float limit = Mathf.Max(5f, AppSettings.I.childTurnSeconds);
            float left = Mathf.Max(0f, limit - (Time.time - session.ChildTurnStartTime));
            if (timerRing != null)
            {
                timerRing.fillAmount = left / limit;
                timerRing.color = left > 5f ? Blue : Orange;
            }
            if (timerText != null)
            {
                int sec = Mathf.CeilToInt(left);
                timerText.text = $"{sec / 60}:{sec % 60:00}";
            }
        }

        static void Side(Image bg, Text label, bool active, Color color)
        {
            if (bg != null)
            {
                bg.color = active ? color : new Color(0.90f, 0.91f, 0.96f);
                bg.transform.localScale = Vector3.one * (active ? 1f : 0.78f);
            }
            if (label != null) label.color = active ? color : new Color(0.55f, 0.58f, 0.68f);
        }

        void ShowBanner(string key)
        {
            if (turnBannerText != null) turnBannerText.text = L10n.T(key);
            bannerUntil = Time.unscaledTime + 1.6f;
            var pop = turnBanner != null ? turnBanner.GetComponent<PopIn>() : null;
            if (pop != null) { turnBanner.SetActive(true); pop.Replay(); }
        }

        static int RoundOf(SessionStep step, int total)
        {
            if (step == null) return 0;
            if (step.kind == StepKind.Reward) return total;
            var id = step.id;
            if (id.Length > 1 && id[0] == 'r' && char.IsDigit(id[1])) return id[1] - '0';
            return 0;
        }

        void UpdateRobotChip(Image dot, Text text)
        {
            if (dot == null && text == null) return;
            var s = AppSettings.I;
            bool mock = s.robotMode == RobotMode.Mock;
            string state = robot.StateKey;
            Color c = state == "st_connected" || state == "st_drawing" ? Green
                    : state == "st_connecting" ? Yellow : Red;
            if (dot != null) dot.color = c;
            if (text != null)
                text.text = (mock ? L10n.T("g_robot_sim") : L10n.T("g_robot_dobot")) + "  " + L10n.T(state).ToLowerInvariant();
        }

        void HighlightLang()
        {
            Tint(btnKZ, L10n.Current == Language.KZ);
            Tint(btnRU, L10n.Current == Language.RU);
            Tint(btnEN, L10n.Current == Language.EN);
        }

        static void Tint(Button b, bool on)
        {
            if (b == null) return;
            var img = b.GetComponent<Image>();
            if (img != null) img.color = on ? Color.white : new Color(1f, 1f, 1f, 0.45f);
        }

        // ---------------- финал ----------------
        void UpdateFinale()
        {
            if (!finaleShown)
            {
                finaleShown = true;
                finaleT = 0f;
                if (confetti != null) confetti.Burst();
                if (stars != null) foreach (var s in stars) s.transform.localScale = Vector3.zero;
                if (finaleTitle != null)
                    finaleTitle.text = session.Scenario == ScenarioKind.Template
                        ? L10n.F("g_finale_tpl", L10n.T(TemplateLibrary.ThemeKey(session.Theme) + "_acc"))
                        : L10n.T("g_finale_title");
            }
            finaleT += Time.unscaledDeltaTime;
            if (stars == null) return;
            for (int i = 0; i < stars.Length; i++)
            {
                float k = Mathf.Clamp01((finaleT - 0.4f - i * 0.35f) / 0.3f);
                float e = k < 1f ? Mathf.Sin(k * Mathf.PI * 0.75f) / Mathf.Sin(Mathf.PI * 0.75f) : 1f;
                stars[i].transform.localScale = Vector3.one * e;
            }
        }

        static void Show(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
