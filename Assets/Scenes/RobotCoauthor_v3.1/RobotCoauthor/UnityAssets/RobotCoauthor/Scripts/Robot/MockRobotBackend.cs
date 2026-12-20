using System;
using System.Collections.Generic;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>Симуляция робота прямо в приложении: перо двигается по листу с заданной скоростью. Железо не нужно.</summary>
    public class MockRobotBackend : IRobotBackend
    {
        public bool IsConnected { get; private set; }
        public event Action<string, string> Status;
        public event Action<Vector2, bool> Pen;
        public event Action<string> Done;

        struct Waypoint { public Vector2 p; public bool down; }

        readonly Queue<Waypoint> queue = new Queue<Waypoint>();
        Vector2 pos = new Vector2(140f, 200f); // «парковка» в дальнем углу
        bool penDown;
        float speed = 40f;
        string currentId;

        public void Connect()
        {
            IsConnected = true;
            Status?.Invoke("idle", "mock");
            Pen?.Invoke(pos, false);
        }

        public void Disconnect() { IsConnected = false; queue.Clear(); }

        public void Draw(string id, List<List<Vector2>> strokes, float speedMmS)
        {
            queue.Clear();
            currentId = id;
            speed = speedMmS;
            foreach (var s in strokes)
            {
                if (s.Count == 0) continue;
                queue.Enqueue(new Waypoint { p = s[0], down = false }); // перелёт с поднятым пером
                for (int i = 0; i < s.Count; i++) queue.Enqueue(new Waypoint { p = s[i], down = true });
            }
            queue.Enqueue(new Waypoint { p = new Vector2(140f, 200f), down = false });
            Status?.Invoke("drawing", id);
        }

        public void Stop()
        {
            queue.Clear();
            currentId = null;
            penDown = false;
            Status?.Invoke("stopped", "");
        }

        public void Home()
        {
            pos = new Vector2(140f, 200f);
            Pen?.Invoke(pos, false);
        }

        public void Head(string look, string emotion, string sayKey, string lang) { /* в симуляции голова видна только как текст в интерфейсе */ }
        public void SendLog(string sessionId, string csvLine) { }

        public void Tick(float dt)
        {
            if (currentId == null) return;
            float budget = dt * speed;
            while (budget > 0f && queue.Count > 0)
            {
                var wp = queue.Peek();
                float travelSpeedFactor = wp.down ? 1f : 2f; // перелёты быстрее
                float d = Vector2.Distance(pos, wp.p);
                float step = budget * travelSpeedFactor;
                if (d <= step)
                {
                    pos = wp.p;
                    budget -= d / travelSpeedFactor;
                    penDown = wp.down;
                    queue.Dequeue();
                }
                else
                {
                    pos = Vector2.MoveTowards(pos, wp.p, step);
                    penDown = wp.down;
                    budget = 0f;
                }
                Pen?.Invoke(pos, penDown);
            }
            if (queue.Count == 0)
            {
                var id = currentId;
                currentId = null;
                penDown = false;
                Status?.Invoke("idle", "");
                Done?.Invoke(id);
            }
        }
    }
}
