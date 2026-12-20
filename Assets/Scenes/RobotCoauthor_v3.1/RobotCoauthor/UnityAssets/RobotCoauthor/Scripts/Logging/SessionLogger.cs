using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Лог занятия для исследования.
    ///  events_*.csv  — все события с метками времени (шаги, взгляды головы, ходы, СТОП);
    ///  strokes_*.jsonl — каждый штрих робота и ребёнка в мм листа.
    /// Папка: Application.persistentDataPath/Logs (на Android: Android/data/&lt;пакет&gt;/files/Logs).
    /// В режиме Dobot копия событий уходит в мост и пишется на ноутбуке (bridge/logs).
    /// Анализ: python bridge/analyze_log.py
    /// </summary>
    public class SessionLogger : MonoBehaviour
    {
        public static SessionLogger I { get; private set; }

        public string SessionId { get; private set; } = "";
        public string Folder => Path.Combine(Application.persistentDataPath, "Logs");
        public string EventsPath { get; private set; } = "";
        public bool Active { get; private set; }

        /// <summary>Пересылка строки лога в мост (sessionId, csvLine). Ставит RobotController.</summary>
        public Action<string, string> Forward;

        string participant = "";
        string currentStep = "";
        float t0;
        float lastBidTime = -1f;
        string lastBidTarget = "";
        string strokesPath = "";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        void Awake() => I = this;

        public void Begin(string participantId)
        {
            participant = participantId;
            SessionId = participantId + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", Inv);
            Directory.CreateDirectory(Folder);
            EventsPath = Path.Combine(Folder, "events_" + SessionId + ".csv");
            strokesPath = Path.Combine(Folder, "strokes_" + SessionId + ".jsonl");
            File.WriteAllText(EventsPath, "time_iso,t_s,participant,session,step,event,detail\n", new UTF8Encoding(true));
            t0 = Time.realtimeSinceStartup;
            lastBidTime = -1f;
            Active = true;
            Event("session_start", "lang=" + L10n.LangCode + " robot=" + AppSettings.I.robotMode);
        }

        public void SetStep(string stepId) => currentStep = stepId;

        public float T => Time.realtimeSinceStartup - t0;

        public void Event(string evt, string detail = "")
        {
            Debug.Log($"[Log] {currentStep} {evt} {detail}");
            if (!Active) return;
            string line = string.Join(",",
                DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fff", Inv),
                T.ToString("F3", Inv),
                Csv(participant), Csv(SessionId), Csv(currentStep), Csv(evt), Csv(detail));
            try { File.AppendAllText(EventsPath, line + "\n"); } catch (Exception e) { Debug.LogWarning(e.Message); }
            Forward?.Invoke(SessionId, line);
        }

        /// <summary>Робот пригласил к совместному вниманию (посмотрел на лист). Нужен для задержки ответа ребёнка.</summary>
        public void MarkBid(string target)
        {
            lastBidTime = T;
            lastBidTarget = target;
            Event("ja_bid", target);
        }

        /// <summary>Секунды с последнего приглашения или -1.</summary>
        public float SinceLastBid => lastBidTime < 0 ? -1f : T - lastBidTime;

        public void Stroke(string who, List<Vector2> pts)
        {
            if (!Active) return;
            float length = 0f;
            for (int i = 1; i < pts.Count; i++) length += Vector2.Distance(pts[i - 1], pts[i]);
            var sb = new StringBuilder();
            sb.Append("{\"t\":").Append(T.ToString("F3", Inv))
              .Append(",\"session\":").Append(Json.Str(SessionId))
              .Append(",\"step\":").Append(Json.Str(currentStep))
              .Append(",\"who\":").Append(Json.Str(who))
              .Append(",\"length_mm\":").Append(Json.Num(length))
              .Append(",\"points\":").Append(Json.Points(pts)).Append("}");
            try { File.AppendAllText(strokesPath, sb + "\n"); } catch (Exception e) { Debug.LogWarning(e.Message); }
            Event(who + "_stroke_end", "points=" + pts.Count + " length_mm=" + Json.Num(length));
        }

        public void End(string reason)
        {
            if (!Active) return;
            Event("session_end", reason);
            Active = false;
        }

        static string Csv(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.IndexOfAny(new[] { ',', '"', '\n' }) < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        void OnApplicationQuit() => End("app_quit");
    }
}
