using System;
using System.Collections.Generic;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Что умеет «робот» с точки зрения Unity. Две реализации:
    /// MockRobotBackend (симуляция, без железа) и BridgeRobotBackend (Python-мост → Dobot).
    /// Все координаты в миллиметрах листа.
    /// </summary>
    public interface IRobotBackend
    {
        bool IsConnected { get; }
        void Connect();
        void Disconnect();
        void Draw(string id, List<List<Vector2>> strokes, float speedMmS);
        void Stop();
        void Home();
        void Head(string look, string emotion, string sayKey, string lang);
        void SendLog(string sessionId, string csvLine);
        void Tick(float dt);

        /// <summary>state, message</summary>
        event Action<string, string> Status;
        /// <summary>положение пера (мм листа), перо опущено?</summary>
        event Action<Vector2, bool> Pen;
        /// <summary>id команды рисования, которая закончилась</summary>
        event Action<string> Done;
    }
}
