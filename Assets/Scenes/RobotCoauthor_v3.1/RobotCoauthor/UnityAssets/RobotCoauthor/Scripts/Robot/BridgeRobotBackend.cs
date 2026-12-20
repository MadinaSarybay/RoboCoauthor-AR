using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RobotCoauthor
{
    /// <summary>
    /// Связь с Python-мостом на ноутбуке по WebSocket (Wi-Fi). Мост уже управляет Dobot по USB.
    /// Протокол описан в README и в bridge/bridge.py.
    /// </summary>
    public class BridgeRobotBackend : IRobotBackend
    {
        public bool IsConnected => ws != null && ws.State == WebSocketState.Open;
        public event Action<string, string> Status;
        public event Action<Vector2, bool> Pen;
        public event Action<string> Done;

        [Serializable]
        class Incoming { public string type; public string id; public string state; public string msg; public float x; public float y; public bool down; }

        readonly string url;
        ClientWebSocket ws;
        CancellationTokenSource cts;
        readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
        readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);
        float reconnectTimer;
        bool wantConnected;
        bool connecting;

        public BridgeRobotBackend(string url) { this.url = url; }

        public void Connect()
        {
            wantConnected = true;
            _ = ConnectAsync();
        }

        async Task ConnectAsync()
        {
            if (connecting) return;
            connecting = true;
            try
            {
                cts?.Cancel();
                cts = new CancellationTokenSource();
                ws = new ClientWebSocket();
                Status?.Invoke("connecting", url);
                await ws.ConnectAsync(new Uri(url), cts.Token);
                Status?.Invoke("idle", "connected");
                await SendRaw("{\"type\":\"hello\",\"client\":\"unity\"}");
                _ = ReceiveLoop(ws, cts.Token);
            }
            catch (Exception e)
            {
                Status?.Invoke("disconnected", e.Message);
            }
            finally { connecting = false; }
        }

        async Task ReceiveLoop(ClientWebSocket socket, CancellationToken token)
        {
            var buffer = new byte[16384];
            var sb = new StringBuilder();
            try
            {
                while (socket.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    var r = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    sb.Append(Encoding.UTF8.GetString(buffer, 0, r.Count));
                    if (r.EndOfMessage) { inbox.Enqueue(sb.ToString()); sb.Clear(); }
                }
            }
            catch (Exception) { /* соединение оборвалось */ }
            inbox.Enqueue("{\"type\":\"status\",\"state\":\"disconnected\",\"msg\":\"connection lost\"}");
        }

        async Task SendRaw(string json)
        {
            if (!IsConnected) return;
            await sendLock.WaitAsync();
            try
            {
                var bytes = Encoding.UTF8.GetBytes(json);
                await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cts.Token);
            }
            catch (Exception e) { Debug.LogWarning("[Bridge] send failed: " + e.Message); }
            finally { sendLock.Release(); }
        }

        void Send(string json) => _ = SendRaw(json);

        public void Disconnect()
        {
            wantConnected = false;
            try { cts?.Cancel(); ws?.Abort(); } catch { }
        }

        public void Draw(string id, List<List<Vector2>> strokes, float speedMmS) =>
            Send("{\"type\":\"draw\",\"id\":" + Json.Str(id) + ",\"speed\":" + Json.Num(speedMmS) + ",\"strokes\":" + Json.Strokes(strokes) + "}");

        public void Stop() => Send("{\"type\":\"stop\"}");
        public void Home() => Send("{\"type\":\"home\"}");

        public void Head(string look, string emotion, string sayKey, string lang) =>
            Send("{\"type\":\"head\",\"look\":" + Json.Str(look) + ",\"emotion\":" + Json.Str(emotion) + ",\"say\":" + Json.Str(sayKey) + ",\"lang\":" + Json.Str(lang) + "}");

        public void SendLog(string sessionId, string csvLine) =>
            Send("{\"type\":\"log\",\"session\":" + Json.Str(sessionId) + ",\"line\":" + Json.Str(csvLine) + "}");

        public void Tick(float dt)
        {
            while (inbox.TryDequeue(out var json))
            {
                Incoming m;
                try { m = JsonUtility.FromJson<Incoming>(json); }
                catch { Debug.LogWarning("[Bridge] bad message: " + json); continue; }
                switch (m.type)
                {
                    case "status": Status?.Invoke(m.state, m.msg); break;
                    case "pen": Pen?.Invoke(new Vector2(m.x, m.y), m.down); break;
                    case "done": Done?.Invoke(m.id); break;
                    case "error": Status?.Invoke("error", m.msg); Debug.LogWarning("[Bridge] " + m.msg); break;
                }
            }

            // Автопереподключение каждые 3 секунды, если связь пропала
            if (wantConnected && !IsConnected && !connecting)
            {
                reconnectTimer += dt;
                if (reconnectTimer > 3f) { reconnectTimer = 0f; _ = ConnectAsync(); }
            }
        }
    }
}
