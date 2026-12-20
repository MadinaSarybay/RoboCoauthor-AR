using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RobotCoauthor.EditorTools
{
    /// <summary>
    /// Меню Robot Coauthor → «Собрать сцену». Создаёт готовую сцену с AR, листом, логикой и панелью педагога,
    /// сохраняет её в Assets/RobotCoauthor/Scenes и добавляет в Build Settings. Можно запускать повторно.
    /// </summary>
    public static class SceneBuilder
    {
        const string Root = "Assets/RobotCoauthor";
        const string GenFolder = Root + "/Generated";
        const string ScenePath = Root + "/Scenes/RobotCoauthor.unity";

        [MenuItem("Robot Coauthor/1. Собрать сцену (Build scene)", priority = 1)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolder(GenFolder);
            EnsureFolder(Root + "/Scenes");

            var lineMat = GetOrCreateMaterial(GenFolder + "/LineMaterial.mat", Color.white);
            var planeMat = GetOrCreateMaterial(GenFolder + "/PlaneMaterial.mat", new Color(1f, 1f, 1f, 0.12f));
            var penMat = GetOrCreateMaterial(GenFolder + "/PenMaterial.mat", new Color(0.05f, 0.48f, 0.54f, 1f));
            var planePrefab = GetOrCreatePlanePrefab(GenFolder + "/ARPlane.prefab", planeMat, lineMat);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- AR ----------
            new GameObject("AR Session", typeof(ARSession), typeof(ARInputManager));

            var originGO = new GameObject("XR Origin");
            var origin = originGO.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGO.transform, false);
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            camGO.transform.SetParent(offset.transform, false);
            camGO.transform.localRotation = Quaternion.Euler(50f, 0f, 0f); // в редакторе смотрим вниз на «стол»; на планшете поворот задаёт AR
            var cam = camGO.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.82f, 0.85f, 0.87f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 20f;
            camGO.AddComponent<ARCameraManager>();
            camGO.AddComponent<ARCameraBackground>();
#if ENABLE_INPUT_SYSTEM
            var tpd = camGO.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            var posAction = new InputAction("Position", InputActionType.Value, expectedControlType: "Vector3");
            posAction.AddBinding("<XRHMD>/centerEyePosition");
            posAction.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rotAction = new InputAction("Rotation", InputActionType.Value, expectedControlType: "Quaternion");
            rotAction.AddBinding("<XRHMD>/centerEyeRotation");
            rotAction.AddBinding("<HandheldARInputDevice>/deviceRotation");
            tpd.positionInput = new InputActionProperty(posAction);
            tpd.rotationInput = new InputActionProperty(rotAction);
#else
            Debug.LogWarning("Input System не включён: добавьте на Main Camera компонент Tracked Pose Driver вручную.");
#endif
            origin.Camera = cam;
            origin.CameraFloorOffsetObject = offset;
            origin.CameraYOffset = 0f;
            var planeManager = originGO.AddComponent<ARPlaneManager>();
            planeManager.planePrefab = planePrefab;
            planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            var raycastManager = originGO.AddComponent<ARRaycastManager>();
            MarkerSetup.AddToOrigin(originGO); // печатный маркер под листом (Robot Coauthor → 6)

            // ---------- лист ----------
            var sheetGO = new GameObject("Sheet");
            sheetGO.SetActive(false); // чтобы Awake не сработал до назначения материала
            var sheet = sheetGO.AddComponent<SheetSpace>();
            sheet.lineMaterial = lineMat;
            var drawings = sheetGO.AddComponent<SheetDrawings>();
            drawings.lineMaterial = lineMat;
            var pen = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pen.name = "RobotPen";
            Object.DestroyImmediate(pen.GetComponent<Collider>());
            pen.GetComponent<Renderer>().sharedMaterial = penMat;
            pen.transform.SetParent(sheetGO.transform, false);
            pen.transform.localScale = Vector3.one * 0.008f;
            sheetGO.SetActive(true);

            // ---------- логика ----------
            var app = new GameObject("App");
            app.AddComponent<AppSettings>();
            app.AddComponent<SessionLogger>();
            var robot = app.AddComponent<RobotController>();
            robot.drawings = drawings;
            robot.penMarker = pen.transform;
            var head = app.AddComponent<CharacterHead>();
            head.robot = robot;
            var placer = app.AddComponent<SheetPlacer>();
            placer.cam = cam;
            placer.raycastManager = raycastManager;
            placer.planeManager = planeManager;
            var child = app.AddComponent<ChildDrawing>();
            child.cam = cam;
            child.drawings = drawings;
            var reward = app.AddComponent<RewardAnimation>();
            reward.drawings = drawings;
            app.SetActive(false); // SessionManager.OnEnable требует ссылки — назначаем до включения
            var session = app.AddComponent<SessionManager>();
            session.robot = robot;
            session.head = head;
            session.childDrawing = child;
            session.drawings = drawings;
            session.reward = reward;

            // ---------- интерфейс ----------
            BuildUI(app, session, robot, placer, head);
            app.SetActive(true);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            AssetDatabase.SaveAssets();
            Debug.Log("Robot Coauthor: сцена собрана → " + ScenePath + ". Нажмите Play.");
            EditorUtility.DisplayDialog("Robot Coauthor", "Сцена собрана и сохранена:\n" + ScenePath + "\n\nНажмите Play, чтобы проверить в редакторе (робот в режиме симуляции).", "OK");
        }

        [MenuItem("Robot Coauthor/2. Открыть папку логов (Open logs folder)", priority = 2)]
        public static void OpenLogs()
        {
            var dir = Path.Combine(Application.persistentDataPath, "Logs");
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }

        [MenuItem("Robot Coauthor/3. Сбросить сохранённые настройки (Reset settings)", priority = 3)]
        public static void ResetPrefs()
        {
            foreach (var k in new[] { "rc_robotMode", "rc_bridgeUrl", "rc_participant", "rc_lang", "rc_scenario", "rc_theme" }) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            Debug.Log("Robot Coauthor: настройки сброшены, снова действуют значения из инспектора (объект App).");
        }

        [MenuItem("Robot Coauthor/4. Обновить только интерфейс (Rebuild UI only)", priority = 4)]
        public static void RebuildUIOnly()
        {
            var session = Object.FindAnyObjectByType<SessionManager>(FindObjectsInactive.Include);
            var robot = Object.FindAnyObjectByType<RobotController>(FindObjectsInactive.Include);
            var placer = Object.FindAnyObjectByType<SheetPlacer>(FindObjectsInactive.Include);
            var head = Object.FindAnyObjectByType<CharacterHead>(FindObjectsInactive.Include);
            if (session == null || robot == null || placer == null || head == null)
            {
                EditorUtility.DisplayDialog("Robot Coauthor",
                    "В открытой сцене нет объекта App со скриптами занятия.\nОткройте Assets/RobotCoauthor/Scenes/RobotCoauthor.unity или нажмите «1. Собрать сцену».", "OK");
                return;
            }
            // старый интерфейс: Canvas и компоненты панели на App
            foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (cv != null && cv.transform.parent == null && (cv.gameObject.name == "Canvas" || cv.gameObject.name == "WorkspaceBG")) Object.DestroyImmediate(cv.gameObject);
            var app = session.gameObject;
            foreach (var p in app.GetComponents<TherapistPanel>()) Object.DestroyImmediate(p);
            foreach (var g in app.GetComponents<GameUI>()) Object.DestroyImmediate(g);
            foreach (var a in app.GetComponents<ARAvatar>()) Object.DestroyImmediate(a);

            bool wasActive = app.activeSelf;
            app.SetActive(false);
            BuildUI(app, session, robot, placer, head);
            app.SetActive(wasActive);

            var scene = app.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Robot Coauthor: игровой интерфейс обновлён в сцене " + scene.path + ". Робот, лист и AR не тронуты.");
            EditorUtility.DisplayDialog("Robot Coauthor", "Игровой интерфейс обновлён.\nAR, лист, робот и настройки объекта App не тронуты.\n\nНажмите Play.", "OK");
        }

        // ================== UI ==================

        static Font font;        // панель педагога: встроенный шрифт (есть все значки)
        static Font gameFont;    // игра: Nunito ExtraBold
        static Font titleFont;   // заголовки: Nunito Black
        static Sprite sRound, sCircle, sStar, sUndo, sSky;
        const float SpriteRadius = 60f; // радиус скругления в RoundRect.png, px

        static readonly Color Sky = new Color(0.56f, 0.82f, 1f);
        static readonly Color Cream = new Color(1f, 0.97f, 0.91f);
        static readonly Color Navy = GameUI.Navy;
        static readonly Color White = Color.white;
        static readonly Color RobotEye = new Color(0.40f, 0.93f, 0.85f);

        static Font FindFont(string fileName, Font fallback)
        {
            foreach (var guid in AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(fileName) + " t:Font"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(path) == fileName) return AssetDatabase.LoadAssetAtPath<Font>(path);
            }
            Debug.LogWarning("Robot Coauthor: шрифт " + fileName + " не найден, взят встроенный.");
            return fallback;
        }

        static void BuildUI(GameObject app, SessionManager session, RobotController robot, SheetPlacer placer, CharacterHead head)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            // шрифты ищем по имени: папку RobotCoauthor можно положить куда угодно внутри Assets
            gameFont = FindFont("Nunito-ExtraBold.ttf", font);
            titleFont = FindFont("Nunito-Black.ttf", gameFont);
            EnsureFolder(GenFolder + "/UI");
            sRound = GetOrCreateSprite("RoundRect", 128, RoundRectAlpha, new Vector4(62, 62, 62, 62));
            sCircle = GetOrCreateSprite("Circle", 128, CircleAlpha, Vector4.zero);
            sStar = GetOrCreateSprite("Star", 256, StarAlpha, Vector4.zero);
            sUndo = GetOrCreateSprite("Undo", 128, UndoAlpha, Vector4.zero);
            sSky = GetOrCreateGradient("SkyGradient", new Color(0.60f, 0.84f, 0.99f), new Color(0.80f, 0.95f, 0.91f));

            var childDrawing = app.GetComponent<ChildDrawing>();
            var cam = placer != null ? placer.cam : Camera.main;

            // ---------- светлое рабочее место (только без AR: ноутбук / редактор) ----------
            if (cam != null)
            {
                var bgGO = new GameObject("WorkspaceBG", typeof(Canvas), typeof(CanvasScaler));
                var bgCanvas = bgGO.GetComponent<Canvas>();
                bgCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                bgCanvas.worldCamera = cam;
                bgCanvas.planeDistance = 5f; // дальше листа: лист рисуется поверх
                var bgScaler = bgGO.GetComponent<CanvasScaler>();
                bgScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                bgScaler.referenceResolution = new Vector2(1920, 1080);
                bgScaler.matchWidthOrHeight = 0.5f;
                bgGO.AddComponent<DesktopOnly>();
                var b = bgGO.transform;
                var sky = Stretch(b, "Sky").gameObject.AddComponent<Image>();
                sky.sprite = sSky; sky.raycastTarget = false;
                Cloud(b, new Vector2(0, 0), new Vector2(180, 40), new Vector2(620, 220));
                Cloud(b, new Vector2(1, 0), new Vector2(-160, 30), new Vector2(560, 240));
                Cloud(b, new Vector2(1, 1), new Vector2(-260, -150), new Vector2(380, 120));
                var card = Box(b, "Card", new Vector2(0.5f, 0.5f), new Vector2(0, -25), new Vector2(1120, 830), new Color(1f, 0.99f, 0.96f), 60);
                AddShadow(card.gameObject, new Color(0.12f, 0.16f, 0.29f, 0.12f), new Vector2(0, -10));
            }

            var canvasGO = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var c = canvasGO.transform;

            if (Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            var ui = app.AddComponent<GameUI>();
            ui.session = session; ui.robot = robot; ui.placer = placer; ui.head = head; ui.childDrawing = childDrawing;

            // 3D-персонаж с эмоциями у листа (вместо физической головы)
            var av3 = app.AddComponent<ARAvatar>();
            av3.session = session; av3.head = head; av3.robot = robot; av3.cam = cam;
            ui.avatar3D = av3;

            // ================= ИГРА =================
            var hud = Stretch(c, "HUD");
            ui.hud = hud.gameObject;

            // СТОП: большая красная кнопка слева сверху (безопасность)
            ui.btnStop = RoundButton(hud, "BtnStop", new Vector2(0, 1), new Vector2(110, -105), 160, GameUI.Red, "g_stop", 40);

            // чей ход: ребёнок → робот
            var turn = Box(hud, "TurnIndicator", new Vector2(0.5f, 1), new Vector2(0, -95), new Vector2(720, 150), White, 60);
            AddShadow(turn.gameObject, new Color(0.12f, 0.16f, 0.29f, 0.12f), new Vector2(0, -8));
            var cs = Box(turn, "ChildSide", new Vector2(0, 0.5f), new Vector2(105, 0), new Vector2(124, 124), GameUI.Blue, 0, sCircle);
            KidFace(cs, 96);
            ui.childSide = cs.GetComponent<Image>();
            ui.childSideText = Label(turn, "ChildText", "g_you", 40, GameUI.Blue, titleFont, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);
            Place(ui.childSideText.rectTransform, new Vector2(0, 0.5f), new Vector2(265, 0), new Vector2(170, 70));
            Arrow(turn, new Vector2(0, 0), new Color(0.65f, 0.69f, 0.82f));
            var rs = Box(turn, "RobotSide", new Vector2(1, 0.5f), new Vector2(-255, 0), new Vector2(124, 124), GameUI.Purple, 0, sCircle);
            var mini = RectAt(rs, "Mini", new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(84, 84));
            BuildAvatar(mini, 84, head, robot);
            ui.robotSide = rs.GetComponent<Image>();
            ui.robotSideText = Label(turn, "RobotText", "g_robot", 40, GameUI.Purple, titleFont, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);
            Place(ui.robotSideText.rectTransform, new Vector2(1, 0.5f), new Vector2(-95, 0), new Vector2(170, 70));

            // круг 1/3 со звёздами + статус робота
            var round = Box(hud, "RoundBox", new Vector2(1, 1), new Vector2(-210, -85), new Vector2(350, 130), White, 55);
            AddShadow(round.gameObject, new Color(0.12f, 0.16f, 0.29f, 0.12f), new Vector2(0, -8));
            ui.roundText = Label(round, "Text", null, 34, Navy, titleFont, TextAnchor.UpperLeft, new Vector2(34, 10), new Vector2(-20, -14));
            ui.roundStars = new Image[3];
            for (int i = 0; i < 3; i++)
                ui.roundStars[i] = Box(round, "Star" + (i + 1), new Vector2(0, 0), new Vector2(64 + i * 62, 38), new Vector2(54, 54), GameUI.StarOff, 0, sStar).GetComponent<Image>();
            var chip = Box(hud, "RobotChip", new Vector2(1, 1), new Vector2(-210, -185), new Vector2(350, 52), new Color(0.12f, 0.16f, 0.29f, 0.85f), 26);
            ui.hudRobotDot = Box(chip, "Dot", new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(22, 22), GameUI.Green, 0, sCircle).GetComponent<Image>();
            ui.hudRobotText = Label(chip, "Text", null, 24, White, gameFont, TextAnchor.MiddleLeft, new Vector2(52, 0), new Vector2(-12, 0));

            // палитра слева: цвета, «назад», ластик (только в ход ребёнка)
            var pal = Box(hud, "Palette", new Vector2(0, 0.5f), new Vector2(115, -30), new Vector2(150, 770), White, 70);
            AddShadow(pal.gameObject, new Color(0.12f, 0.16f, 0.29f, 0.12f), new Vector2(0, -8));
            ui.palette = pal.gameObject;
            ui.colorButtons = new Button[GameUI.Palette.Length];
            ui.colorRings = new Image[GameUI.Palette.Length];
            for (int i = 0; i < GameUI.Palette.Length; i++)
            {
                float y = 300 - i * 112;
                var ring = Box(pal, "Ring" + i, new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(120, 120), GameUI.Blue, 0, sCircle);
                Box(ring, "Gap", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(106, 106), White, 0, sCircle);
                ui.colorRings[i] = ring.GetComponent<Image>();
                ui.colorButtons[i] = CircleButton(pal, "Color" + i, new Vector2(0, y), 92, GameUI.Palette[i]);
            }
            ui.btnUndo = CircleButton(pal, "BtnUndo", new Vector2(0, -250), 90, new Color(0.93f, 0.94f, 0.98f));
            var undoIcon = Box(ui.btnUndo.transform, "Icon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(58, 58), Navy, 0, sUndo);
            ui.btnErase = CircleButton(pal, "BtnErase", new Vector2(0, -340), 80, new Color(0.93f, 0.94f, 0.98f));
            var eraser = Box(ui.btnErase.transform, "Icon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54, 26), GameUI.Pink, 10);
            eraser.localRotation = Quaternion.Euler(0, 0, 35);
            Box(eraser, "Band", new Vector2(0.5f, 0.5f), new Vector2(-12, 0), new Vector2(8, 26), White, 0);

            // реплика робота (облачко) и сам робот справа
            var bubbleBorder = Box(hud, "Bubble", new Vector2(1, 0.5f), new Vector2(-195, 165), new Vector2(330, 250), GameUI.Purple, 50);
            AddShadow(bubbleBorder.gameObject, new Color(0.12f, 0.16f, 0.29f, 0.15f), new Vector2(0, -8));
            Box(bubbleBorder, "Tail", new Vector2(0.5f, 0), new Vector2(-40, -18), new Vector2(40, 40), GameUI.Purple, 0, sCircle);
            Box(bubbleBorder, "Tail2", new Vector2(0.5f, 0), new Vector2(-62, -46), new Vector2(22, 22), GameUI.Purple, 0, sCircle);
            var bubbleIn = Box(bubbleBorder, "Inner", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(316, 236), White, 44);
            ui.bubbleText = Label(bubbleIn, "Text", null, 40, Navy, titleFont, TextAnchor.MiddleLeft, new Vector2(26, 14), new Vector2(-22, -14));
            bubbleBorder.gameObject.AddComponent<PopIn>();
            ui.bubble = bubbleBorder.gameObject;

            var avatarRoot = RectAt(hud, "Avatar", new Vector2(1, 0), new Vector2(-195, 420), new Vector2(220, 220));
            avatarRoot.gameObject.AddComponent<Floaty>().amplitude = 8f;
            RobotBody(avatarRoot, 220);
            ui.avatar = BuildAvatar(avatarRoot, 220, head, robot);

            // задание и таймер внизу карточки
            var task = Box(hud, "TaskCard", new Vector2(0.5f, 0), new Vector2(-230, 165), new Vector2(520, 120), new Color(0.87f, 0.92f, 1f), 55);
            ui.taskTitle = Label(task, "Title", null, 28, GameUI.Blue, gameFont, TextAnchor.UpperLeft, new Vector2(40, 14), new Vector2(-30, -14));
            ui.taskText = Label(task, "Text", null, 50, Navy, titleFont, TextAnchor.LowerLeft, new Vector2(40, 10), new Vector2(-30, -36));
            ui.taskCard = task.gameObject;

            var timer = Box(hud, "TimerCard", new Vector2(0.5f, 0), new Vector2(235, 165), new Vector2(300, 120), White, 55);
            AddShadow(timer.gameObject, new Color(0.12f, 0.16f, 0.29f, 0.12f), new Vector2(0, -6));
            Box(timer, "RingBg", new Vector2(0, 0.5f), new Vector2(70, 0), new Vector2(80, 80), new Color(0.90f, 0.92f, 0.97f), 0, sCircle);
            var ringFill = Box(timer, "Ring", new Vector2(0, 0.5f), new Vector2(70, 0), new Vector2(80, 80), GameUI.Blue, 0, sCircle).GetComponent<Image>();
            ringFill.type = Image.Type.Filled;
            ringFill.fillMethod = Image.FillMethod.Radial360;
            ringFill.fillOrigin = 2; // сверху
            ringFill.fillClockwise = false;
            ringFill.fillAmount = 1f;
            ui.timerRing = ringFill;
            Box(timer, "RingHole", new Vector2(0, 0.5f), new Vector2(70, 0), new Vector2(56, 56), White, 0, sCircle);
            ui.timerText = Label(timer, "Text", null, 52, Navy, titleFont, TextAnchor.MiddleLeft, new Vector2(128, 0), new Vector2(-10, 0));
            ui.timerCard = timer.gameObject;

            ui.modeLabel = Label(hud, "ModeLabel", null, 28, new Color(0.12f, 0.16f, 0.29f, 0.75f), gameFont, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);
            Place(ui.modeLabel.rectTransform, new Vector2(0.5f, 0), new Vector2(-150, 50), new Vector2(1080, 50));

            // «Готово!» — главная кнопка хода ребёнка (пульсирует)
            var doneHolder = RectAt(hud, "DoneHolder", new Vector2(1, 0), new Vector2(-230, 105), new Vector2(400, 140));
            doneHolder.gameObject.AddComponent<Pulse>().amount = 0.04f;
            ui.btnDone = GameButton(doneHolder, "BtnDone", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 140), GameUI.Blue, "g_done", 56, White);
            var doneLabel = ui.btnDone.GetComponentInChildren<Text>().rectTransform;
            doneLabel.offsetMin = new Vector2(100, doneLabel.offsetMin.y);
            Check(ui.btnDone.transform, new Vector2(-120, 2), White);
            ui.doneHolder = doneHolder.gameObject;

            // «Дальше» — для педагога, когда шаг закончился и автопереход выключен (на месте «Готово!»)
            ui.btnNext = GameButton(hud, "BtnNext", new Vector2(1, 0), new Vector2(-230, 105), new Vector2(320, 120), White, "g_next", 44, GameUI.Purple);

            // баннер передачи хода (не ловит касания)
            var banner = Box(hud, "TurnBanner", new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(920, 230), GameUI.Yellow, 70);
            AddShadow(banner.gameObject, new Color(0, 0, 0, 0.25f), new Vector2(0, -10));
            ui.turnBannerText = Label(banner, "Text", null, 96, Navy, titleFont, TextAnchor.MiddleCenter, new Vector2(20, 0), new Vector2(-20, 0));
            banner.gameObject.AddComponent<PopIn>().from = 0.4f;
            ui.turnBanner = banner.gameObject;

            // ---------- размещение листа ----------
            var place = Box(c, "PlaceBanner", new Vector2(0.5f, 1), new Vector2(0, -300), new Vector2(1180, 220), new Color(1f, 1f, 1f, 0.95f), 50);
            AddShadow(place.gameObject, new Color(0, 0, 0, 0.2f), new Vector2(0, -8));
            Label(place, "Title", "g_place_title", 54, GameUI.Purple, titleFont, TextAnchor.UpperCenter, new Vector2(30, -22), new Vector2(-30, -22));
            ui.placeHintText = Label(place, "Hint", null, 36, Navy, gameFont, TextAnchor.LowerCenter, new Vector2(30, 24), new Vector2(-30, -90));
            ui.placeBanner = place.gameObject;

            // ================= МЕНЮ =================
            var menu = Stretch(c, "MenuScreen");
            var bg = menu.gameObject.AddComponent<Image>();
            bg.sprite = sSky; bg.color = White; bg.raycastTarget = true; // меню закрывает камеру и не даёт рисовать
            Deco(menu, new Vector2(0, 1), new Vector2(120, -80), 420, 0f);
            Deco(menu, new Vector2(1, 0), new Vector2(-80, 60), 520, 1.3f);
            Deco(menu, new Vector2(0, 0), new Vector2(200, 120), 260, 0.7f);
            var title = Label(menu, "Title", "g_title", 104, White, titleFont, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -125), new Vector2(1400, 140));
            AddShadow(title.gameObject, new Color(0.12f, 0.16f, 0.29f, 0.35f), new Vector2(0, -6));
            var sub = Label(menu, "Subtitle", "g_subtitle", 40, Navy, gameFont, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            Place(sub.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -215), new Vector2(1400, 60));

            var menuChip = Box(menu, "RobotChip", new Vector2(0, 1), new Vector2(330, -70), new Vector2(560, 64), new Color(1f, 1f, 1f, 0.9f), 32);
            ui.robotDot = Box(menuChip, "Dot", new Vector2(0, 0.5f), new Vector2(38, 0), new Vector2(26, 26), GameUI.Green, 0, sCircle).GetComponent<Image>();
            ui.robotChipText = Label(menuChip, "Text", null, 30, Navy, gameFont, TextAnchor.MiddleLeft, new Vector2(64, 0), new Vector2(-16, 0));
            ui.playerText = Label(menu, "Player", null, 30, Navy, gameFont, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);
            Place(ui.playerText.rectTransform, new Vector2(0, 1), new Vector2(330, -135), new Vector2(520, 50));

            // две игры
            ui.btnModeTemplate = ModeCard(menu, "ModeTemplate", new Vector2(-300, 70), "g_mode_tpl_title", "g_mode_tpl_sub", out ui.modeTemplateBg, out ui.modeTemplateTexts);
            var tplIcon = Box(ui.btnModeTemplate.transform, "Icon", new Vector2(0, 0.5f), new Vector2(115, 0), new Vector2(150, 150), GameUI.Yellow, 0, sStar);
            AddShadow(tplIcon.gameObject, new Color(0.85f, 0.5f, 0.05f, 0.5f), new Vector2(0, -5));
            ui.btnModeFree = ModeCard(menu, "ModeFree", new Vector2(300, 70), "g_mode_free_title", "g_mode_free_sub", out ui.modeFreeBg, out ui.modeFreeTexts);
            var freeIcon = RectAt(ui.btnModeFree.transform, "Icon", new Vector2(0, 0.5f), new Vector2(115, 0), new Vector2(150, 150));
            BuildAvatar(freeIcon, 150, head, robot);

            // «Что рисуем?» — темы шаблона
            var row = RectAt(menu, "ThemeRow", new Vector2(0.5f, 0.5f), new Vector2(0, -200), new Vector2(1360, 170));
            ui.themeRow = row.gameObject;
            var what = Label(row, "Label", "g_what", 40, Navy, titleFont, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);
            Place(what.rectTransform, new Vector2(0, 1), new Vector2(200, -20), new Vector2(400, 56));
            ui.themeButtons = new Button[TemplateLibrary.Themes.Length];
            ui.themeStars = new Image[TemplateLibrary.Themes.Length];
            for (int i = 0; i < TemplateLibrary.Themes.Length; i++)
            {
                var b = GameButton(row, "Theme_" + TemplateLibrary.Themes[i], new Vector2(0.5f, 0.5f), new Vector2(-510 + i * 340, -35), new Vector2(310, 100), White,
                                   TemplateLibrary.ThemeKey(TemplateLibrary.Themes[i]), 40, Navy);
                var lbl = b.GetComponentInChildren<Text>().rectTransform;
                lbl.offsetMin = new Vector2(92, lbl.offsetMin.y);
                ui.themeStars[i] = Box(b.transform, "Star", new Vector2(0, 0.5f), new Vector2(56, 2), new Vector2(58, 58), GameUI.StarOff, 0, sStar).GetComponent<Image>();
                ui.themeButtons[i] = b;
            }

            var playHolder = RectAt(menu, "PlayHolder", new Vector2(0.5f, 0), new Vector2(0, 115), new Vector2(580, 150));
            playHolder.gameObject.AddComponent<Pulse>().amount = 0.035f;
            ui.btnPlay = GameButton(playHolder, "BtnPlay", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580, 150), GameUI.Green, null, 62, White);
            ui.playLabel = ui.btnPlay.GetComponentInChildren<Text>();

            ui.btnKZ = LangButton(menu, "BtnKZ", -350, "KZ");
            ui.btnRU = LangButton(menu, "BtnRU", -220, "RU");
            ui.btnEN = LangButton(menu, "BtnEN", -90, "EN");
            ui.menuScreen = menu.gameObject;

            // ================= ПАУЗА после СТОП =================
            var pause = Stretch(c, "PauseScreen");
            var dim = pause.gameObject.AddComponent<Image>();
            dim.color = new Color(0.12f, 0.16f, 0.29f, 0.55f); dim.raycastTarget = true;
            var pcard = Box(pause, "Card", new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(940, 640), White, 60);
            AddShadow(pcard.gameObject, new Color(0, 0, 0, 0.25f), new Vector2(0, -12));
            pcard.gameObject.AddComponent<PopIn>();
            var pav = RectAt(pcard, "Avatar", new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(220, 220));
            ui.pauseAvatar = BuildAvatar(pav, 220, head, robot);
            var pt = Label(pcard, "Title", "g_pause_title", 86, Navy, titleFont, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            Place(pt.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -200), new Vector2(860, 110));
            var ps = Label(pcard, "Sub", "g_pause_sub", 40, new Color(0.12f, 0.16f, 0.29f, 0.75f), gameFont, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            Place(ps.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(860, 70));
            ui.btnResume = GameButton(pcard, "BtnResume", new Vector2(0.5f, 0), new Vector2(-170, 110), new Vector2(400, 140), GameUI.Green, "g_resume", 50, White);
            ui.btnPauseMenu = GameButton(pcard, "BtnMenu", new Vector2(0.5f, 0), new Vector2(230, 110), new Vector2(300, 140), GameUI.Purple, "g_menu", 50, White);
            ui.pauseScreen = pause.gameObject;

            // ================= ФИНАЛ =================
            var fin = Stretch(c, "FinaleScreen");
            var fdim = fin.gameObject.AddComponent<Image>();
            fdim.color = new Color(0.52f, 0.36f, 0.92f, 0.45f); fdim.raycastTarget = true;
            var fcard = Box(fin, "Card", new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(1040, 640), White, 60);
            AddShadow(fcard.gameObject, new Color(0, 0, 0, 0.25f), new Vector2(0, -12));
            fcard.gameObject.AddComponent<PopIn>();
            ui.stars = new Image[3];
            float[] sx = { -230, 0, 230 }, sy = { -10, 40, -10 }, ss = { 190, 240, 190 };
            for (int i = 0; i < 3; i++)
            {
                var st = Box(fcard, "Star" + (i + 1), new Vector2(0.5f, 1), new Vector2(sx[i], sy[i]), new Vector2(ss[i], ss[i]), GameUI.Yellow, 0, sStar);
                AddShadow(st.gameObject, new Color(0.85f, 0.5f, 0.05f, 0.6f), new Vector2(0, -6));
                ui.stars[i] = st.GetComponent<Image>();
            }
            ui.finaleTitle = Label(fcard, "Title", "g_finale_title", 78, Navy, titleFont, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            Object.DestroyImmediate(ui.finaleTitle.GetComponent<LocalizedText>()); // текст ставит GameUI (с названием темы)
            Place(ui.finaleTitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -210), new Vector2(980, 110));
            var fs = Label(fcard, "Sub", "g_finale_sub", 42, GameUI.Purple, gameFont, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            Place(fs.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -300), new Vector2(980, 70));
            ui.btnAgain = GameButton(fcard, "BtnAgain", new Vector2(0.5f, 0), new Vector2(-170, 110), new Vector2(400, 140), GameUI.Green, "g_again", 50, White);
            ui.btnFinaleMenu = GameButton(fcard, "BtnMenu", new Vector2(0.5f, 0), new Vector2(230, 110), new Vector2(300, 140), GameUI.Purple, "g_menu", 50, White);
            var conf = Stretch(fin, "Confetti");
            ui.confetti = conf.gameObject.AddComponent<Confetti>();
            ui.confetti.sprite = sRound;
            ui.finaleScreen = fin.gameObject;

            // ---------- панель педагога (выдвижная) ----------
            BuildTherapistDrawer(c, app, ui, session, robot, placer, head);

            // «В меню» во время игры и поиска листа (рядом со СТОП): сначала останавливает робота
            ui.btnHome = GameButton(c, "BtnHome", new Vector2(0, 1), new Vector2(295, -105), new Vector2(170, 100), White, "g_home", 32, GameUI.Purple);
            // кнопка «Педагог» поверх всех экранов
            ui.btnGear = GameButton(c, "BtnTherapist", new Vector2(0, 0), new Vector2(130, 45), new Vector2(220, 64), new Color(1f, 1f, 1f, 0.8f), "g_therapist", 24, Navy);
        }

        // ---------- детали интерфейса ----------
        static Button ModeCard(Transform parent, string name, Vector2 pos, string titleKey, string subKey, out Image bg, out Text[] texts)
        {
            var rt = Box(parent, name, new Vector2(0.5f, 0.5f), pos, new Vector2(560, 300), White, 60);
            AddShadow(rt.gameObject, new Color(0.12f, 0.16f, 0.29f, 0.18f), new Vector2(0, -12));
            bg = rt.GetComponent<Image>();
            bg.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            rt.gameObject.AddComponent<PressScale>().pressed = 0.97f;
            var t1 = Label(rt, "Title", titleKey, 44, Navy, titleFont, TextAnchor.LowerLeft, Vector2.zero, Vector2.zero);
            Place(t1.rectTransform, new Vector2(0, 0.5f), new Vector2(380, 45), new Vector2(330, 110));
            var t2 = Label(rt, "Sub", subKey, 30, Navy, gameFont, TextAnchor.UpperLeft, Vector2.zero, Vector2.zero);
            Place(t2.rectTransform, new Vector2(0, 0.5f), new Vector2(380, -55), new Vector2(330, 100));
            texts = new[] { t1, t2 };
            return btn;
        }

        static Button CircleButton(Transform parent, string name, Vector2 pos, float d, Color color)
        {
            var rt = Box(parent, name, new Vector2(0.5f, 0.5f), pos, new Vector2(d, d), color, 0, sCircle);
            var img = rt.GetComponent<Image>();
            img.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
            btn.colors = colors;
            rt.gameObject.AddComponent<PressScale>();
            return btn;
        }

        static void KidFace(RectTransform parent, float s)
        {
            var face = Box(parent, "Face", new Vector2(0.5f, 0.5f), new Vector2(0, -s * 0.04f), new Vector2(s * 0.82f, s * 0.82f), new Color(1f, 0.86f, 0.74f), 0, sCircle);
            Box(parent, "Hair", new Vector2(0.5f, 0.5f), new Vector2(0, s * 0.27f), new Vector2(s * 0.70f, s * 0.26f), new Color(0.40f, 0.25f, 0.16f), s * 0.13f);
            Box(face, "EyeL", new Vector2(0.5f, 0.5f), new Vector2(-s * 0.15f, s * 0.04f), new Vector2(s * 0.11f, s * 0.11f), Navy, 0, sCircle);
            Box(face, "EyeR", new Vector2(0.5f, 0.5f), new Vector2(s * 0.15f, s * 0.04f), new Vector2(s * 0.11f, s * 0.11f), Navy, 0, sCircle);
            Box(face, "CheekL", new Vector2(0.5f, 0.5f), new Vector2(-s * 0.25f, -s * 0.10f), new Vector2(s * 0.10f, s * 0.10f), new Color(1f, 0.55f, 0.55f, 0.6f), 0, sCircle);
            Box(face, "CheekR", new Vector2(0.5f, 0.5f), new Vector2(s * 0.25f, -s * 0.10f), new Vector2(s * 0.10f, s * 0.10f), new Color(1f, 0.55f, 0.55f, 0.6f), 0, sCircle);
            Box(face, "Mouth", new Vector2(0.5f, 0.5f), new Vector2(0, -s * 0.17f), new Vector2(s * 0.26f, s * 0.08f), Navy, s * 0.04f);
        }

        static void RobotBody(RectTransform root, float s)
        {
            var purple = GameUI.Purple;
            var dark = new Color(0.36f, 0.22f, 0.70f);
            var armL = Box(root, "ArmL", new Vector2(0.5f, 0.5f), new Vector2(-s * 0.36f, -s * 0.62f), new Vector2(s * 0.10f, s * 0.38f), dark, s * 0.05f);
            armL.localRotation = Quaternion.Euler(0, 0, -25);
            var armR = Box(root, "ArmR", new Vector2(0.5f, 0.5f), new Vector2(s * 0.36f, -s * 0.62f), new Vector2(s * 0.10f, s * 0.38f), dark, s * 0.05f);
            armR.localRotation = Quaternion.Euler(0, 0, 25);
            Box(root, "FootL", new Vector2(0.5f, 0.5f), new Vector2(-s * 0.13f, -s * 0.92f), new Vector2(s * 0.16f, s * 0.10f), dark, s * 0.05f);
            Box(root, "FootR", new Vector2(0.5f, 0.5f), new Vector2(s * 0.13f, -s * 0.92f), new Vector2(s * 0.16f, s * 0.10f), dark, s * 0.05f);
            var body = Box(root, "Body", new Vector2(0.5f, 0.5f), new Vector2(0, -s * 0.64f), new Vector2(s * 0.56f, s * 0.46f), purple, s * 0.16f);
            Box(body, "Button", new Vector2(0.5f, 0.5f), new Vector2(0, s * 0.02f), new Vector2(s * 0.14f, s * 0.14f), GameUI.Yellow, 0, sCircle);
        }

        static void Arrow(RectTransform parent, Vector2 pos, Color color)
        {
            var a = RectAt(parent, "Arrow", new Vector2(0.5f, 0.5f), pos, new Vector2(80, 40));
            Box(a, "Shaft", new Vector2(0.5f, 0.5f), new Vector2(-6, 0), new Vector2(60, 12), color, 6);
            var h1 = Box(a, "Head1", new Vector2(0.5f, 0.5f), new Vector2(16, 10), new Vector2(34, 12), color, 6);
            h1.localRotation = Quaternion.Euler(0, 0, -40);
            var h2 = Box(a, "Head2", new Vector2(0.5f, 0.5f), new Vector2(16, -10), new Vector2(34, 12), color, 6);
            h2.localRotation = Quaternion.Euler(0, 0, 40);
        }

        static void Check(Transform parent, Vector2 pos, Color color)
        {
            var a = RectAt(parent, "Check", new Vector2(0.5f, 0.5f), pos, new Vector2(60, 60));
            var s1 = Box(a, "Short", new Vector2(0.5f, 0.5f), new Vector2(-12, -6), new Vector2(30, 13), color, 6);
            s1.localRotation = Quaternion.Euler(0, 0, -45);
            var s2 = Box(a, "Long", new Vector2(0.5f, 0.5f), new Vector2(8, 2), new Vector2(50, 13), color, 6);
            s2.localRotation = Quaternion.Euler(0, 0, 50);
        }

        static void Cloud(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = Box(parent, "Cloud", anchor, pos, size, new Color(1f, 1f, 1f, 0.55f), Mathf.Min(size.y * 0.5f, 60f));
            rt.GetComponent<Image>().pixelsPerUnitMultiplier = SpriteRadius / (size.y * 0.5f);
        }

        static void BuildTherapistDrawer(Transform c, GameObject app, GameUI ui, SessionManager session, RobotController robot, SheetPlacer placer, CharacterHead head)
        {
            var dark = new Color(0.08f, 0.13f, 0.16f, 0.96f);
            var teal = new Color(0.05f, 0.48f, 0.54f);
            var purple = new Color(0.48f, 0.30f, 0.85f);
            var orange = new Color(0.85f, 0.38f, 0.12f);
            var grey = new Color(0.35f, 0.40f, 0.44f);

            var d = Rect(c, "TherapistDrawer", new Vector2(0.60f, 0f), new Vector2(1f, 1f));
            var bg = d.gameObject.AddComponent<Image>();
            bg.color = dark; bg.raycastTarget = true; // под панелью рисовать нельзя
            var t = d.transform;

            var title = MakeText(t, "Title", new Vector2(0.04f, 0.92f), new Vector2(0.80f, 0.99f), 34, TextAnchor.MiddleLeft, Color.white);
            title.gameObject.AddComponent<LocalizedText>().key = "g_therapist";
            title.fontStyle = FontStyle.Bold;
            var close = MakeButton(t, "BtnClose", new Vector2(0.84f, 0.925f), new Vector2(0.97f, 0.985f), grey, null, "×");

            var status = MakeText(t, "Status", new Vector2(0.04f, 0.85f), new Vector2(0.96f, 0.92f), 26, TextAnchor.MiddleLeft, Color.white);
            var step = MakeText(t, "Step", new Vector2(0.04f, 0.79f), new Vector2(0.96f, 0.85f), 26, TextAnchor.MiddleLeft, Color.white);
            var headT = MakeText(t, "Head", new Vector2(0.04f, 0.74f), new Vector2(0.96f, 0.79f), 24, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.8f));
            var hint = MakeText(t, "Hint", new Vector2(0.04f, 0.64f), new Vector2(0.96f, 0.74f), 22, TextAnchor.UpperLeft, new Color(1, 1, 1, 0.75f));

            var mode = MakeButton(t, "BtnMode", new Vector2(0.04f, 0.56f), new Vector2(0.48f, 0.63f), grey, null, "Mock");
            var auto = MakeButton(t, "BtnAuto", new Vector2(0.52f, 0.56f), new Vector2(0.96f, 0.63f), grey, null, "Auto");
            var url = MakeInput(t, "UrlField", new Vector2(0.04f, 0.48f), new Vector2(0.96f, 0.55f), "ph_url");
            var participant = MakeInput(t, "ParticipantField", new Vector2(0.04f, 0.40f), new Vector2(0.96f, 0.47f), "ph_participant");

            var placeB = MakeButton(t, "BtnPlace", new Vector2(0.04f, 0.29f), new Vector2(0.48f, 0.38f), purple, "btn_place");
            var start = MakeButton(t, "BtnStart", new Vector2(0.52f, 0.29f), new Vector2(0.96f, 0.38f), teal, "btn_start");
            var next = MakeButton(t, "BtnNext", new Vector2(0.04f, 0.18f), new Vector2(0.48f, 0.27f), teal, "btn_next");
            var repeat = MakeButton(t, "BtnRepeat", new Vector2(0.52f, 0.18f), new Vector2(0.96f, 0.27f), grey, "btn_repeat");
            var childDone = MakeButton(t, "BtnChildDone", new Vector2(0.04f, 0.07f), new Vector2(0.96f, 0.16f), orange, "btn_child_done");

            var panel = app.AddComponent<TherapistPanel>();
            panel.session = session; panel.robot = robot; panel.placer = placer; panel.head = head;
            panel.statusText = status; panel.stepText = step; panel.headText = headT; panel.hintText = hint;
            panel.promptText = null; // реплику показывает облачко GameUI
            panel.btnPlace = placeB; panel.btnStart = start; panel.btnNext = next; panel.btnChildDone = childDone;
            panel.btnRepeat = repeat; panel.btnStop = null; // СТОП один: большая красная кнопка на экране
            panel.btnMode = mode; panel.btnAuto = auto;
            panel.urlField = url; panel.participantField = participant;

            ui.therapistDrawer = d.gameObject;
            ui.btnDrawerClose = close;
        }

        // ---------- робот-аватар из простых фигур ----------
        static RobotAvatar BuildAvatar(RectTransform root, float s, CharacterHead head, RobotController robot)
        {
            var purple = GameUI.Purple;
            var dark = new Color(0.33f, 0.20f, 0.62f);
            Box(root, "Stick", new Vector2(0.5f, 0.5f), new Vector2(0, s * 0.47f), new Vector2(s * 0.045f, s * 0.16f), dark, s * 0.02f);
            var light = Box(root, "AntennaLight", new Vector2(0.5f, 0.5f), new Vector2(0, s * 0.56f), new Vector2(s * 0.13f, s * 0.13f), GameUI.Yellow, 0, sCircle);
            Box(root, "EarL", new Vector2(0.5f, 0.5f), new Vector2(-s * 0.47f, 0), new Vector2(s * 0.09f, s * 0.26f), dark, s * 0.04f);
            Box(root, "EarR", new Vector2(0.5f, 0.5f), new Vector2(s * 0.47f, 0), new Vector2(s * 0.09f, s * 0.26f), dark, s * 0.04f);
            var headImg = Box(root, "Head", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(s * 0.9f, s * 0.78f), purple, s * 0.22f);
            AddShadow(headImg.gameObject, new Color(0, 0, 0, 0.22f), new Vector2(0, -s * 0.03f));
            var face = Box(root, "Face", new Vector2(0.5f, 0.5f), new Vector2(0, -s * 0.01f), new Vector2(s * 0.72f, s * 0.54f), new Color(0.07f, 0.09f, 0.20f), s * 0.17f);
            var eyeL = Box(face, "EyeL", new Vector2(0.5f, 0.5f), new Vector2(-s * 0.15f, s * 0.06f), new Vector2(s * 0.13f, s * 0.13f), RobotEye, 0, sCircle);
            var eyeR = Box(face, "EyeR", new Vector2(0.5f, 0.5f), new Vector2(s * 0.15f, s * 0.06f), new Vector2(s * 0.13f, s * 0.13f), RobotEye, 0, sCircle);
            Box(face, "CheekL", new Vector2(0.5f, 0.5f), new Vector2(-s * 0.25f, -s * 0.09f), new Vector2(s * 0.08f, s * 0.08f), new Color(1f, 0.55f, 0.6f, 0.65f), 0, sCircle);
            Box(face, "CheekR", new Vector2(0.5f, 0.5f), new Vector2(s * 0.25f, -s * 0.09f), new Vector2(s * 0.08f, s * 0.08f), new Color(1f, 0.55f, 0.6f, 0.65f), 0, sCircle);
            var mouth = Box(face, "Mouth", new Vector2(0.5f, 0.5f), new Vector2(0, -s * 0.13f), new Vector2(s * 0.2f, s * 0.07f), RobotEye, s * 0.035f);

            var av = root.gameObject.AddComponent<RobotAvatar>();
            av.head = head; av.robot = robot;
            av.leftEye = eyeL; av.rightEye = eyeR; av.mouth = mouth;
            av.antennaLight = light.GetComponent<Image>();
            return av;
        }

        // ---------- помощники разметки ----------
        static RectTransform Stretch(Transform parent, string name) => Rect(parent, name, Vector2.zero, Vector2.one);

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static RectTransform RectAt(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Place(rt, anchor, pos, size);
            return rt;
        }

        /// <summary>Цветная плашка. radius &gt; 0 — скруглённый прямоугольник, иначе — спрайт как есть (круг, звезда).</summary>
        static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, float radius, Sprite sprite = null)
        {
            var rt = RectAt(parent, name, anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Simple; img.preserveAspect = true; }
            else if (radius > 0f)
            {
                img.sprite = sRound;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = SpriteRadius / radius;
            }
            return rt;
        }

        static Text Label(Transform parent, string name, string key, int size, Color color, Font f, TextAnchor align, Vector2 offMin, Vector2 offMax)
        {
            var rt = Rect(parent, name, Vector2.zero, Vector2.one);
            rt.offsetMin = offMin; rt.offsetMax = offMax;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = f; t.fontSize = size; t.alignment = align; t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(14, size / 2); t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            if (!string.IsNullOrEmpty(key)) t.gameObject.AddComponent<LocalizedText>().key = key;
            return t;
        }

        static Button GameButton(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, string key, int fontSize, Color textColor)
        {
            var rt = Box(parent, name, anchor, pos, size, color, Mathf.Min(size.y * 0.5f, 60f));
            var img = rt.GetComponent<Image>();
            img.raycastTarget = true;
            // «толстая» нижняя грань как у игровых кнопок
            AddShadow(rt.gameObject, Color.Lerp(color, Color.black, 0.28f), new Vector2(0, -10));
            var btn = rt.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.9f, 0.9f, 0.9f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
            btn.colors = colors;
            btn.targetGraphic = img;
            rt.gameObject.AddComponent<PressScale>();
            var label = Label(rt, "Label", key, fontSize, textColor, titleFont, TextAnchor.MiddleCenter, new Vector2(16, 6), new Vector2(-16, -2));
            if (string.IsNullOrEmpty(key)) label.text = "";
            return btn;
        }

        static Button RoundButton(Transform parent, string name, Vector2 anchor, Vector2 pos, float d, Color color, string key, int fontSize)
        {
            var rt = Box(parent, name, anchor, pos, new Vector2(d, d), color, 0, sCircle);
            var img = rt.GetComponent<Image>();
            img.raycastTarget = true;
            AddShadow(rt.gameObject, Color.Lerp(color, Color.black, 0.35f), new Vector2(0, -10));
            Box(rt, "Ring", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d * 0.84f, d * 0.84f), new Color(1f, 1f, 1f, 0.18f), 0, sCircle);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            rt.gameObject.AddComponent<PressScale>();
            Label(rt, "Label", key, fontSize, White, titleFont, TextAnchor.MiddleCenter, new Vector2(8, 0), new Vector2(-8, 0));
            return btn;
        }

        static Button LangButton(Transform parent, string name, float x, string text)
        {
            var b = GameButton(parent, name, new Vector2(1, 1), new Vector2(x, -70), new Vector2(110, 80), White, null, 34, Navy);
            b.GetComponentInChildren<Text>().text = text;
            return b;
        }

        static void Deco(Transform parent, Vector2 anchor, Vector2 pos, float size, float phase)
        {
            var rt = Box(parent, "Deco", anchor, pos, new Vector2(size, size), new Color(1f, 1f, 1f, 0.22f), 0, sCircle);
            var f = rt.gameObject.AddComponent<Floaty>();
            f.amplitude = 14f; f.speed = 0.7f; f.phase = phase;
        }

        static void AddShadow(GameObject go, Color color, Vector2 distance)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = color;
            s.effectDistance = distance;
        }

        // ---------- процедурные спрайты (создаются один раз в Generated/UI) ----------
        static Sprite GetOrCreateSprite(string name, int size, System.Func<float, float, float, float> alpha, Vector4 border)
        {
            string path = GenFolder + "/UI/" + name + ".png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f, size));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spriteBorder = border;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static float RoundRectAlpha(float x, float y, float size)
        {
            float h = size * 0.5f, r = SpriteRadius;
            float qx = Mathf.Abs(x - h) - (h - 1f - r);
            float qy = Mathf.Abs(y - h) - (h - 1f - r);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
            return 0.5f - d;
        }

        static Sprite GetOrCreateGradient(string name, Color top, Color bottom)
        {
            string path = GenFolder + "/UI/" + name + ".png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;
            const int w = 8, h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                Color32 col = Color.Lerp(bottom, top, y / (h - 1f));
                for (int x = 0; x < w; x++) px[y * w + x] = col;
            }
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Значок «назад»: дуга почти по кругу и стрелка на конце.</summary>
        static float UndoAlpha(float x, float y, float size)
        {
            float h = size * 0.5f;
            var p = new Vector2(x - h, y - h);
            float R = size * 0.30f, th = size * 0.055f;
            float ang = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
            if (ang < 0f) ang += 360f;
            float ring = th - Mathf.Abs(p.magnitude - R);
            float a = (ang >= 70f && ang <= 330f) ? Mathf.Clamp01(ring + 0.5f) : 0f;
            // стрелка на конце дуги (70°), смотрит по часовой стрелке
            float rad = 70f * Mathf.Deg2Rad;
            var tip0 = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * R;
            var radial = tip0.normalized;
            var tangent = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
            var A = tip0 + radial * size * 0.13f;
            var B = tip0 - radial * size * 0.13f;
            var C = tip0 + tangent * size * 0.17f;
            if (InTri(p, A, B, C)) a = 1f;
            return a;
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        static float CircleAlpha(float x, float y, float size)
        {
            float h = size * 0.5f;
            return 0.5f - (new Vector2(x - h, y - h).magnitude - (h - 1f));
        }

        static float StarAlpha(float x, float y, float size)
        {
            // 4×4 подвыборки на пиксель для сглаживания
            int hit = 0;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                    if (InStar(x - 0.5f + (i + 0.5f) / 4f, y - 0.5f + (j + 0.5f) / 4f, size)) hit++;
            return hit / 16f;
        }

        static bool InStar(float x, float y, float size)
        {
            float h = size * 0.5f;
            float R = h - 4f, rIn = R * 0.48f;
            var p = new Vector2(x - h, y - h + R * 0.06f);
            // многоугольник из 10 вершин, проверка «чёт-нечет»
            bool inside = false;
            Vector2 prev = StarVertex(9, R, rIn);
            for (int k = 0; k < 10; k++)
            {
                var cur = StarVertex(k, R, rIn);
                if ((cur.y > p.y) != (prev.y > p.y) &&
                    p.x < (prev.x - cur.x) * (p.y - cur.y) / (prev.y - cur.y) + cur.x) inside = !inside;
                prev = cur;
            }
            return inside;
        }

        static Vector2 StarVertex(int k, float R, float rIn)
        {
            float a = Mathf.PI * 0.5f + k * Mathf.PI / 5f;
            float rad = k % 2 == 0 ? R : rIn;
            return new Vector2(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad);
        }
        static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return rt;
        }

        static Image Panel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Color color)
        {
            var img = Rect(parent, name, aMin, aMax).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false; // панели не мешают рисовать пальцем
            return img;
        }

        static Text MakeText(Transform parent, string name, Vector2 aMin, Vector2 aMax, int size, TextAnchor align, Color color)
        {
            var rt = Rect(parent, name, aMin, aMax);
            rt.offsetMin = new Vector2(10, 4); rt.offsetMax = new Vector2(-10, -4);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.alignment = align; t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 14; t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            return t;
        }

        static Button MakeButton(Transform parent, string name, Vector2 aMin, Vector2 aMax, Color color, string key, string fixedLabel = null)
        {
            var rt = Rect(parent, name, aMin, aMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            var btn = rt.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            btn.colors = colors;
            var label = MakeText(rt, "Label", Vector2.zero, Vector2.one, 32, TextAnchor.MiddleCenter, Color.white);
            label.fontStyle = FontStyle.Bold;
            if (!string.IsNullOrEmpty(key)) label.gameObject.AddComponent<LocalizedText>().key = key;
            else label.text = fixedLabel ?? name;
            return btn;
        }

        static InputField MakeInput(Transform parent, string name, Vector2 aMin, Vector2 aMax, string placeholderKey)
        {
            var rt = Rect(parent, name, aMin, aMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.9f);
            var input = rt.gameObject.AddComponent<InputField>();
            var text = MakeText(rt, "Text", Vector2.zero, Vector2.one, 28, TextAnchor.MiddleLeft, Color.black);
            text.resizeTextForBestFit = false;
            text.supportRichText = false;
            var ph = MakeText(rt, "Placeholder", Vector2.zero, Vector2.one, 28, TextAnchor.MiddleLeft, new Color(0, 0, 0, 0.4f));
            ph.fontStyle = FontStyle.Italic;
            ph.gameObject.AddComponent<LocalizedText>().key = placeholderKey;
            input.textComponent = text;
            input.placeholder = ph;
            input.lineType = InputField.LineType.SingleLine;
            return input;
        }

        // ================== ассеты ==================

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Материал с поддержкой цвета вершин и прозрачности (Sprites/Default работает и в URP, и в Built-in).</summary>
        static Material GetOrCreateMaterial(string path, Color color)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Sprites/Default")) { color = color };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static GameObject GetOrCreatePlanePrefab(string path, Material planeMat, Material lineMat)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var go = new GameObject("ARPlane");
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>().sharedMaterial = planeMat;
            go.AddComponent<ARPlane>();
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = 0.003f;
            lr.sharedMaterial = lineMat;
            lr.startColor = lr.endColor = new Color(1f, 1f, 1f, 0.6f);
            go.AddComponent<ARPlaneMeshVisualizer>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }
    }
}
