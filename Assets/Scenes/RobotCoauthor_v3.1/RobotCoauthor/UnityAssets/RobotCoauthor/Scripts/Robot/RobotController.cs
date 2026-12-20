using System;
using System.Collections.Generic;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Единственная дверь к роботу. Здесь же программный слой безопасности:
    ///  1) робот двигается ТОЛЬКО в свой ход (MotionAllowed выставляет SessionManager);
    ///  2) все точки зажимаются внутрь листа с отступом;
    ///  3) скорость ограничена maxRobotSpeedMmS;
    ///  4) СТОП сразу останавливает и запрещает движение.
    /// Python-мост повторяет те же проверки уже в координатах Dobot (двойная защита).
    /// </summary>
    public class RobotController : MonoBehaviour
    {
        public SheetDrawings drawings;
        public Transform penMarker;

        public bool MotionAllowed { get; private set; }
        public bool IsBusy { get; private set; }
        public bool IsConnected => backend != null && backend.IsConnected;
        public string StateKey { get; private set; } = "st_disconnected";
        public string LastMessage { get; private set; } = "";

        public event Action<string> DrawFinished;
        public event Action StateChanged;

        IRobotBackend backend;
        LineRenderer inkLine;
        bool lastPenDown;
        float drawStartTime;

        void Start() => CreateBackend();

        /// <summary>Создаёт симуляцию или подключение к мосту в зависимости от настроек.</summary>
        public void CreateBackend()
        {
            if (backend != null)
            {
                backend.Status -= OnStatus; backend.Pen -= OnPen; backend.Done -= OnDone;
                backend.Disconnect();
            }
            var s = AppSettings.I;
            backend = s.robotMode == RobotMode.Mock ? (IRobotBackend)new MockRobotBackend() : new BridgeRobotBackend(s.bridgeUrl);
            backend.Status += OnStatus; backend.Pen += OnPen; backend.Done += OnDone;
            IsBusy = false;
            backend.Connect();
            if (SessionLogger.I != null) SessionLogger.I.Forward = s.robotMode == RobotMode.Bridge ? backend.SendLog : (Action<string, string>)null;
        }

        void Update() => backend?.Tick(Time.deltaTime);

        public void AllowMotion(bool allowed) => MotionAllowed = allowed;

        public bool Draw(string id, List<List<Vector2>> strokes)
        {
            if (!MotionAllowed) { SessionLogger.I?.Event("robot_blocked", "not robot's turn: " + id); return false; }
            if (IsBusy) { SessionLogger.I?.Event("robot_blocked", "busy: " + id); return false; }
            if (SheetSpace.I == null || !SheetSpace.I.IsPlaced) { SessionLogger.I?.Event("robot_blocked", "sheet not placed"); return false; }
            if (!IsConnected) { SessionLogger.I?.Event("robot_blocked", "robot not connected"); return false; }

            var s = AppSettings.I;
            float speed = Mathf.Min(s.robotSpeedMmS, s.maxRobotSpeedMmS);
            var safe = new List<List<Vector2>>();
            foreach (var stroke in strokes)
            {
                var clamped = new List<Vector2>(stroke.Count);
                foreach (var p in stroke) clamped.Add(SheetSpace.I.Clamp(p, s.safetyMarginMm));
                safe.Add(clamped);
            }
            IsBusy = true;
            drawStartTime = Time.time;
            lastPenDown = false;
            backend.Draw(id, safe, speed);
            SessionLogger.I?.Event("robot_draw_start", id + " speed=" + Json.Num(speed));
            return true;
        }

        public void Home()
        {
            if (!MotionAllowed) return;
            backend.Home();
        }

        public void Head(string look, string emotion, string sayKey) => backend?.Head(look, emotion, sayKey, L10n.LangCode);

        public void EmergencyStop()
        {
            MotionAllowed = false;
            backend?.Stop();
            IsBusy = false;
            SessionLogger.I?.Event("emergency_stop", "");
        }

        void OnStatus(string state, string msg)
        {
            LastMessage = msg ?? "";
            switch (state)
            {
                case "idle": StateKey = "st_connected"; break;
                case "drawing": StateKey = "st_drawing"; break;
                case "stopped": StateKey = "st_stopped"; IsBusy = false; break;
                case "connecting": StateKey = "st_connecting"; break;
                case "disconnected": StateKey = "st_disconnected"; if (IsBusy) { IsBusy = false; } break;
                case "error": StateKey = "st_stopped"; IsBusy = false; SessionLogger.I?.Event("robot_error", msg); break;
            }
            StateChanged?.Invoke();
        }

        void OnPen(Vector2 mm, bool down)
        {
            if (SheetSpace.I == null || !SheetSpace.I.IsPlaced) return;
            if (penMarker != null) penMarker.localPosition = SheetSpace.Local(mm, down ? 3f : 15f);
            // Повторяем след пера в AR: так видно, совпадает ли калибровка с настоящими чернилами
            if (down)
            {
                if (!lastPenDown || inkLine == null) inkLine = drawings.NewLine(DrawLayer.RobotInk, 2.5f);
                drawings.AddPoint(inkLine, mm);
            }
            lastPenDown = down;
        }

        void OnDone(string id)
        {
            IsBusy = false;
            inkLine = null;
            SessionLogger.I?.Event("robot_draw_done", id + " duration_s=" + Json.Num(Time.time - drawStartTime));
            DrawFinished?.Invoke(id);
        }

        void OnDestroy() => backend?.Disconnect();
    }
}
