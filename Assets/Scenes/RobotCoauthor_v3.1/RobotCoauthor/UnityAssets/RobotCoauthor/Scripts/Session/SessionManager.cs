using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RobotCoauthor
{
    public enum Turn { None, Robot, Child }

    /// <summary>
    /// Сердце занятия: идёт по шагам сценария и строго соблюдает очерёдность.
    /// Робот получает разрешение двигаться только на шаге RobotDraw и теряет его сразу после.
    /// Педагог управляет кнопками: Старт, Далее, Ход ребёнка завершён, Повторить шаг, СТОП.
    /// </summary>
    public class SessionManager : MonoBehaviour
    {
        public RobotController robot;
        public CharacterHead head;
        public ChildDrawing childDrawing;
        public SheetDrawings drawings;
        public RewardAnimation reward;

        public List<SessionStep> Steps { get; private set; }
        public int CurrentIndex { get; private set; } = -1;
        public SessionStep Current => CurrentIndex >= 0 && CurrentIndex < Steps.Count ? Steps[CurrentIndex] : null;
        public bool Running { get; private set; }
        public bool Stopped { get; private set; }
        public bool Finished { get; private set; }
        public bool WaitingForNext { get; private set; }
        public bool WaitingForChild { get; private set; }
        public Turn Turn { get; private set; } = Turn.None;
        public string CurrentSayKey { get; private set; } = "";

        public event Action Changed;

        Coroutine flow;
        bool childDone;
        float childTurnStart;
        bool childStrokeSeen;

        // Совместное рисование: линии ребёнка за текущий ход и всё, что уже есть на бумаге
        readonly List<List<Vector2>> childTurnStrokes = new List<List<Vector2>>();
        readonly List<List<Vector2>> inkOnPaper = new List<List<Vector2>>();
        List<List<Vector2>> lastChildTurn = new List<List<Vector2>>();
        int round;
        bool isCoDraw;

        public ScenarioKind Scenario { get; private set; }
        public string Theme { get; private set; } = "dino";
        public float ChildTurnStartTime { get; private set; }

        void Awake()
        {
            var settings = AppSettings.I != null ? AppSettings.I : FindAnyObjectByType<AppSettings>();
            SetScenario(settings != null ? settings.scenario : ScenarioKind.CoDraw, settings != null ? settings.templateTheme : "dino");
        }

        /// <summary>Выбор игры в меню: свободный рисунок или по шаблону (тема). Только пока занятие не идёт.</summary>
        public void SetScenario(ScenarioKind kind, string theme)
        {
            if (Running) return;
            Scenario = kind;
            Theme = string.IsNullOrEmpty(theme) ? "dino" : theme;
            Steps = kind == ScenarioKind.SunHouse ? SunHouseScenario.Steps()
                  : kind == ScenarioKind.Template ? TemplateScenario.Steps(Theme)
                  : CoDrawScenario.Steps();
            isCoDraw = kind != ScenarioKind.SunHouse;
            CurrentIndex = -1;
            Finished = false; Stopped = false;
            Changed?.Invoke();
        }

        /// <summary>Ребёнок отменяет последнюю линию (только в свой ход). Робот при этом не двигается.</summary>
        public void UndoChildStroke()
        {
            if (!WaitingForChild || childTurnStrokes.Count == 0) return;
            childTurnStrokes.RemoveAt(childTurnStrokes.Count - 1);
            childDrawing.RemoveLastLine();
            SessionLogger.I.Event("child_undo", "left=" + childTurnStrokes.Count);
            Changed?.Invoke();
        }

        /// <summary>Ластик: стереть всё, что ребёнок нарисовал в этот ход.</summary>
        public void ClearChildTurn()
        {
            if (!WaitingForChild) return;
            int n = childTurnStrokes.Count;
            childTurnStrokes.Clear();
            childDrawing.RemoveTurnLines();
            SessionLogger.I.Event("child_erase", "strokes=" + n);
            Changed?.Invoke();
        }

        public int ChildStrokesThisTurn => childTurnStrokes.Count;

        void OnEnable()
        {
            childDrawing.StrokeStarted += OnChildStrokeStarted;
            childDrawing.StrokeFinished += OnChildStrokeFinished;
        }

        void OnDisable()
        {
            childDrawing.StrokeStarted -= OnChildStrokeStarted;
            childDrawing.StrokeFinished -= OnChildStrokeFinished;
        }

        // ---------- кнопки педагога ----------

        public void StartSession()
        {
            if (SheetSpace.I == null || !SheetSpace.I.IsPlaced) return;
            StopFlow();
            drawings.ClearAll();
            reward.Clear();
            childTurnStrokes.Clear();
            inkOnPaper.Clear();
            lastChildTurn = new List<List<Vector2>>();
            round = 0;
            Stopped = false; Finished = false;
            Running = true;
            SessionLogger.I.Begin(AppSettings.I.participantId);
            SessionLogger.I.Event("game_mode", Scenario + (Scenario == ScenarioKind.Template ? " theme=" + Theme : ""));
            flow = StartCoroutine(RunFrom(0));
        }

        public void Next()
        {
            if (WaitingForNext) { WaitingForNext = false; Changed?.Invoke(); }
        }

        public void ChildTurnDone()
        {
            if (WaitingForChild) childDone = true;
        }

        public void RepeatStep()
        {
            if (CurrentIndex < 0) return;
            if (robot.IsBusy) robot.EmergencyStop();
            StopFlow();
            Stopped = false; Finished = false;
            Running = true;
            SessionLogger.I.Event("step_repeat", Current.id);
            flow = StartCoroutine(RunFrom(CurrentIndex));
        }

        public void EmergencyStop()
        {
            robot.EmergencyStop();
            StopFlow();
            Stopped = true;
            Running = false;
            SessionLogger.I.Event("stop_pressed", Current != null ? Current.id : "");
            Changed?.Invoke();
        }

        // ---------- ход занятия ----------

        void StopFlow()
        {
            if (flow != null) StopCoroutine(flow);
            flow = null;
            robot.AllowMotion(false);
            childDrawing.InputEnabled = false;
            WaitingForNext = false;
            WaitingForChild = false;
            SetTurn(Turn.None);
        }

        IEnumerator RunFrom(int index)
        {
            for (int i = index; i < Steps.Count; i++)
            {
                CurrentIndex = i;
                yield return RunStep(Steps[i]);
                if (i < Steps.Count - 1 && !AppSettings.I.autoAdvance)
                {
                    WaitingForNext = true;
                    Changed?.Invoke();
                    while (WaitingForNext) yield return null;
                }
            }
            Running = false;
            Finished = true;
            SessionLogger.I.End("completed");
            Changed?.Invoke();
        }

        IEnumerator RunStep(SessionStep s)
        {
            SessionLogger.I.SetStep(s.id);
            SessionLogger.I.Event("step_start", s.kind.ToString());
            CurrentSayKey = s.sayKey ?? "";
            if (!string.IsNullOrEmpty(s.sayKey)) SessionLogger.I.Event("robot_say", s.sayKey);
            if (!string.IsNullOrEmpty(s.look)) head.Look(s.look, s.emotion, s.sayKey, s.isBid);

            drawings.Clear(DrawLayer.Ghost);
            drawings.Clear(DrawLayer.StartDot);
            if (!string.IsNullOrEmpty(s.ghost))
            {
                var ghostShape = ShapeLibrary.Get(s.ghost);
                drawings.DrawShape(DrawLayer.Ghost, ghostShape, 2f);
                SessionLogger.I.Event("ar_ghost_show", s.ghost);
                // по шаблону: точка «начни здесь» в начале контура части ребёнка
                if (Scenario == ScenarioKind.Template && s.kind == StepKind.ChildTurn && ghostShape.Count > 0 && ghostShape[0].Count > 0)
                    drawings.ShowStartDot(ghostShape[0][0]);
            }
            Changed?.Invoke();

            switch (s.kind)
            {
                case StepKind.Prepare:
                    robot.AllowMotion(true);
                    robot.Home();
                    robot.AllowMotion(false);
                    yield return Wait(s.duration);
                    break;

                case StepKind.Talk:
                    yield return Wait(s.duration);
                    break;

                case StepKind.RobotDraw:
                    yield return Wait(s.duration); // ребёнок видит пунктир до начала рисования
                    SetTurn(Turn.Robot);
                    robot.AllowMotion(true);
                    bool done = false;
                    Action<string> onDone = id => { if (id == s.id) done = true; };
                    robot.DrawFinished += onDone;
                    if (robot.Draw(s.id, ShapeLibrary.Get(s.drawShape)))
                        while (!done && robot.IsBusy) yield return null; // IsBusy сбросится при СТОП, ошибке или обрыве связи
                    robot.DrawFinished -= onDone;
                    robot.AllowMotion(false);
                    drawings.Clear(DrawLayer.Ghost);
                    SetTurn(Turn.None);
                    if (Scenario == ScenarioKind.Template) inkOnPaper.AddRange(ShapeLibrary.Get(s.drawShape));
                    break;

                case StepKind.ChildTurn:
                    SetTurn(Turn.Child);
                    childTurnStrokes.Clear();
                    childDrawing.BeginTurn();
                    childDone = false;
                    childStrokeSeen = false;
                    childTurnStart = SessionLogger.I.T;
                    ChildTurnStartTime = Time.time;
                    childDrawing.InputEnabled = AppSettings.I.childDrawsOnTablet;
                    WaitingForChild = true;
                    SessionLogger.I.Event("child_turn_start", "since_bid_s=" + Json.Num(SessionLogger.I.SinceLastBid));
                    Changed?.Invoke();
                    while (!childDone) yield return null;
                    WaitingForChild = false;
                    childDrawing.InputEnabled = false;
                    drawings.Clear(DrawLayer.Ghost);
                    drawings.Clear(DrawLayer.StartDot);
                    SessionLogger.I.Event("child_turn_end", "duration_s=" + Json.Num(SessionLogger.I.T - childTurnStart) +
                                                            " strokes=" + childTurnStrokes.Count);
                    lastChildTurn = new List<List<Vector2>>(childTurnStrokes);
                    round++;
                    SetTurn(Turn.None);
                    break;

                case StepKind.ChildCopy:
                {
                    var copy = StrokeUtils.SimplifyAll(lastChildTurn);
                    if (copy.Count == 0) { SessionLogger.I.Event("child_copy_skip", "no strokes"); break; }
                    int pts = 0; foreach (var c in copy) pts += c.Count;
                    SessionLogger.I.Event("child_copy", "strokes=" + copy.Count + " points=" + pts);
                    yield return Wait(s.duration);
                    yield return RobotDrawStrokes(s.id, copy);
                    inkOnPaper.AddRange(copy);
                    break;
                }

                case StepKind.RobotReply:
                {
                    var safety = AppSettings.I.safetyMarginMm;
                    var reply = ResponseGenerator.Generate(StrokeUtils.SimplifyAll(lastChildTurn), inkOnPaper,
                                                           SheetSpace.I.WidthMm, SheetSpace.I.HeightMm, safety, round);
                    SessionLogger.I.Event("robot_reply_rule", reply.rule + (reply.note.Length > 0 ? " note=" + reply.note : ""));
                    if (reply.rule == ReplyRule.None) break;
                    drawings.DrawShape(DrawLayer.Ghost, reply.strokes, 2f); // пунктир: что сейчас нарисует робот
                    yield return Wait(s.duration);                          // пауза для совместного внимания
                    yield return RobotDrawStrokes(s.id, reply.strokes);
                    drawings.Clear(DrawLayer.Ghost);
                    inkOnPaper.AddRange(reply.strokes);
                    break;
                }

                case StepKind.Reward:
                    drawings.Clear(DrawLayer.Ghost);
                    reward.Play(sunFace: !isCoDraw);
                    SessionLogger.I.Event("ar_reward", isCoDraw ? "codraw" : "sun_house");
                    yield return Wait(s.duration);
                    break;
            }
            SessionLogger.I.Event("step_end", "");
        }

        /// <summary>Ход робота для произвольных штрихов: разрешение на движение только на время рисования.</summary>
        IEnumerator RobotDrawStrokes(string id, List<List<Vector2>> strokes)
        {
            SetTurn(Turn.Robot);
            robot.AllowMotion(true);
            bool done = false;
            Action<string> onDone = finishedId => { if (finishedId == id) done = true; };
            robot.DrawFinished += onDone;
            if (robot.Draw(id, strokes))
                while (!done && robot.IsBusy) yield return null; // IsBusy сбросится при СТОП, ошибке или обрыве связи
            robot.DrawFinished -= onDone;
            robot.AllowMotion(false);
            SetTurn(Turn.None);
        }

        IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        void SetTurn(Turn t)
        {
            if (Turn == t) return;
            Turn = t;
            if (SessionLogger.I != null && SessionLogger.I.Active) SessionLogger.I.Event("turn", t.ToString());
            Changed?.Invoke();
        }

        void OnChildStrokeStarted()
        {
            if (!childStrokeSeen)
            {
                childStrokeSeen = true;
                // свободный рисунок: подсказка исчезает, когда ребёнок начинает;
                // по шаблону: пунктир остаётся (ребёнок обводит контур), исчезает только точка «начни здесь»
                if (Scenario == ScenarioKind.Template) drawings.Clear(DrawLayer.StartDot);
                else drawings.Clear(DrawLayer.Ghost);
                SessionLogger.I.Event("child_first_stroke",
                    "latency_from_turn_s=" + Json.Num(SessionLogger.I.T - childTurnStart) +
                    " since_bid_s=" + Json.Num(SessionLogger.I.SinceLastBid));
            }
            else SessionLogger.I.Event("child_stroke_start", "");
        }

        void OnChildStrokeFinished(List<Vector2> pts)
        {
            SessionLogger.I.Stroke("child", pts);
            if (Turn == Turn.Child) childTurnStrokes.Add(new List<Vector2>(pts));
        }
    }
}
