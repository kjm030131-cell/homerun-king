// NetLink.cs — 1:1 대전 연결: 클라우드플레어 중계 서버(Duel DO)를 통한 WebSocket
//  · 방장: 4자리 방 코드를 만들고 wss://…/ws/duel/CODE?r=h 로 접속해 기다림
//  · 참가: 친구에게 받은 코드로 ?r=g 접속. 포트포워딩·IP 필요 없음 (인터넷 어디서든)
//  · 서버는 받은 문자열을 상대에게 그대로 전달만 함. 경기 계산은 방장 PC(Lockstep)
//  · "PEER|방장|참가자" 알림은 여기서 소비 → connected = 내 소켓 열림 && 상대도 있음
//  · 받기·보내기는 백그라운드 작업, 메인 스레드는 TryRecv/Send 만 (ClientWebSocket 은 동시 Send 불가 → 보내기 큐 1개)
using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HomerunKing.Net
{
    public class NetLink
    {
        public const string DefaultServer = "wss://homerun-king.jaemin-poker.workers.dev";
        public static string Server => UnityEngine.PlayerPrefs.GetString("net_server", DefaultServer);
        public static NetLink Current; // 메뉴 → 경기 씬으로 넘겨 주는 연결
        const string CODE_CHARS = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // 서버(src/index.js)와 같은 글자 (헷갈리는 0/O·1/I 없음)

        public bool IsHost { get; private set; }
        public string Code { get; private set; }
        public volatile bool open, peer, closed;
        public bool connected => open && peer && !closed;
        public volatile string error;
        bool everPaired;
        ClientWebSocket ws; readonly CancellationTokenSource cts = new CancellationTokenSource();
        readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
        readonly BlockingCollection<string> outbox = new BlockingCollection<string>();

        public static string NewCode()
        {
            var r = new System.Random(); var sb = new StringBuilder();
            for (int i = 0; i < 4; i++) sb.Append(CODE_CHARS[r.Next(CODE_CHARS.Length)]);
            return sb.ToString();
        }
        public static NetLink Host() { var n = new NetLink { IsHost = true, Code = NewCode() }; n.Start(); return n; }
        public static NetLink Join(string code) { var n = new NetLink { IsHost = false, Code = code.Trim().ToUpperInvariant() }; n.Start(); return n; }

        void Start()
        {
            ws = new ClientWebSocket();
            var uri = new Uri($"{Server}/ws/duel/{Code}?r={(IsHost ? "h" : "g")}");
            Task.Run(async () =>
            {
                try { await ws.ConnectAsync(uri, cts.Token); open = true; }
                catch (Exception e) { error = "서버 접속 실패: " + e.Message; return; }
                _ = Task.Run(SendLoop);
                await ReadLoop();
            });
        }

        async Task ReadLoop()
        {
            var buf = new byte[16384]; var sb = new StringBuilder();
            try
            {
                while (!closed && ws.State == WebSocketState.Open)
                {
                    var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), cts.Token);
                    if (r.MessageType == WebSocketMessageType.Close)
                    {
                        if (!closed) error = CloseReason((int?)ws.CloseStatus ?? 0, ws.CloseStatusDescription);
                        break;
                    }
                    sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count));
                    if (!r.EndOfMessage) continue;
                    var s = sb.ToString(); sb.Clear();
                    if (s.StartsWith("PEER|"))
                    {   // PEER|방장|참가자
                        var q = s.Split('|'); bool other = (IsHost ? q[2] : q[1]) == "1";
                        if (other) everPaired = true;
                        else if (everPaired && !closed) error = "상대가 나갔습니다";
                        peer = other; continue;
                    }
                    inbox.Enqueue(s);
                }
            }
            catch (Exception e) { if (!closed && error == null) error = "연결 끊김: " + e.Message; }
            open = false;
            if (!closed && error == null) error = "서버 연결이 끊겼습니다";
        }
        static string CloseReason(int code, string desc) =>
            code == 4003 ? "이미 쓰는 방 코드 — 다시 만들어 주세요" : code == 4002 ? "방이 꽉 찼습니다" : code == 4005 ? "없는 방 코드입니다" : (string.IsNullOrEmpty(desc) ? "연결이 닫혔습니다" : desc);

        async Task SendLoop()
        {
            try
            {
                foreach (var s in outbox.GetConsumingEnumerable(cts.Token))
                {
                    if (ws.State != WebSocketState.Open) break;
                    var b = Encoding.UTF8.GetBytes(s);
                    await ws.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, cts.Token);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (!closed) error = "전송 실패: " + e.Message; }
        }

        public void Send(string s) { if (open && !closed) try { outbox.Add(s); } catch { } }
        public bool TryRecv(out string s) => inbox.TryDequeue(out s);

        public void Close()
        {
            if (closed) return;
            try { if (connected) { var b = Encoding.UTF8.GetBytes("BYE"); ws.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, CancellationToken.None).Wait(200); } } catch { }
            closed = true;
            try { ws?.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None).Wait(300); } catch { }
            try { cts.Cancel(); outbox.CompleteAdding(); } catch { }
            try { ws?.Dispose(); } catch { }
            open = false;
            if (Current == this) Current = null;
        }
    }
}
