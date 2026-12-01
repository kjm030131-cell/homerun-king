// Lockstep.cs — 1:1 대전 동기화: '입력만 주고받는' 결정적 락스텝
//
// 왜 이 방식인가
//  · 시뮬(Game)은 60Hz 고정 틱 + 시드 난수(mulberry32)라 같은 입력을 같은 틱에 넣으면 양쪽 결과가 비트 단위로 같음
//  · 그래서 위치·공·주자 상태를 매번 보낼 필요 없이 '몇 번째 틱에 누가 무슨 입력을 했나'만 보내면 됨 (대역폭 거의 0)
//  · 타격 판정은 원래부터 입력 메시지에 dt(공 도착 대비 스윙 시각)가 들어 있어서, 입력이 늦게 도착해도 판정은 공정함
//
// 흐름
//  호스트: 틱 t 직전에 쌓인 입력(내 것 + 상대 것)을 그 틱에 적용하고 → "F|t까지|입력들" 을 상대에게 보냄
//  게스트: "F" 로 확정된 틱까지만 진행(호스트보다 반 RTT 뒤에서 같은 경기를 재생). 내 입력은 "I|..." 로 호스트에 보냄
//  검사: 120틱마다 상태 해시를 비교 → 어긋나면 화면에 경고
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HomerunKing.Sim;

namespace HomerunKing.Net
{
    public class Lockstep
    {
        public readonly NetLink link; public readonly bool host;
        public readonly string localId, remoteId;
        public long confirmed = -1;   // 게스트: 받은 마지막 틱
        public bool desync; public float rttMs; public string error;
        readonly Dictionary<long, List<(string, Msg)>> frames = new Dictionary<long, List<(string, Msg)>>();
        readonly List<(string, Msg)> pending = new List<(string, Msg)>();
        readonly StringBuilder outBuf = new StringBuilder(); long outUpTo = -1;
        readonly Dictionary<long, int> myHash = new Dictionary<long, int>();
        float pingSent = -1; float pingEvery = 1f, pingT;

        public Lockstep(NetLink l)
        {
            link = l; host = l.IsHost; localId = host ? "me" : "p2"; remoteId = host ? "p2" : "me";
        }

        // ── 입력 ──
        public void Local(Msg m) { if (host) pending.Add((localId, m)); else link.Send("I|" + Enc(m)); }

        /// <summary>틱 t 에 적용할 입력. 호스트는 쌓인 입력을 꺼내 기록, 게스트는 받은 프레임에서</summary>
        public List<(string, Msg)> Take(long t)
        {
            if (host)
            {
                var list = new List<(string, Msg)>(pending); pending.Clear();
                foreach (var (pid, m) in list) { outBuf.Append(';').Append(t).Append('~').Append(pid).Append('~').Append(Enc(m)); }
                outUpTo = t;
                return list;
            }
            if (frames.TryGetValue(t, out var f)) { frames.Remove(t); return f; }
            return null;
        }
        public bool CanTick(long t) => host || t <= confirmed;
        public long Backlog(long simTick) => host ? 0 : confirmed - simTick;

        /// <summary>프레임마다 한 번: 받은 메시지 처리 + 호스트는 확정 프레임 전송</summary>
        public void Pump(float time)
        {
            if (link.error != null && error == null) error = link.error;
            while (link.TryRecv(out var s))
            {
                int bar = s.IndexOf('|'); string k = bar < 0 ? s : s.Substring(0, bar), rest = bar < 0 ? "" : s.Substring(bar + 1);
                switch (k)
                {
                    case "F": // 게스트: 확정 프레임
                        {
                            var parts = rest.Split(';');
                            long upTo = long.Parse(parts[0], CultureInfo.InvariantCulture);
                            for (int i = 1; i < parts.Length; i++)
                            {
                                if (parts[i].Length == 0) continue;
                                var q = parts[i].Split('~'); long t = long.Parse(q[0], CultureInfo.InvariantCulture);
                                if (!frames.TryGetValue(t, out var l)) frames[t] = l = new List<(string, Msg)>();
                                l.Add((q[1], Dec(q[2])));
                            }
                            if (upTo > confirmed) confirmed = upTo;
                            break;
                        }
                    case "I": if (host) pending.Add((remoteId, Dec(rest))); break; // 상대 id 는 호스트가 정함(위조 방지)
                    case "H":
                        {
                            var q = rest.Split('|'); long t = long.Parse(q[0], CultureInfo.InvariantCulture); int h = int.Parse(q[1], CultureInfo.InvariantCulture);
                            if (myHash.TryGetValue(t, out var mine) && mine != h) desync = true;
                            break;
                        }
                    case "P": link.Send("Q|" + rest); break;
                    case "Q": if (pingSent >= 0) { rttMs = UnityEngine.Mathf.Lerp(rttMs <= 0 ? (time - pingSent) * 1000 : rttMs, (time - pingSent) * 1000, 0.3f); pingSent = -1; } break;
                    case "BYE": error = "상대가 경기를 나갔습니다"; break;
                }
            }
            if (time - pingT > pingEvery && pingSent < 0) { pingT = time; pingSent = time; link.Send("P|0"); }
        }
        long sentUpTo = -1;
        public void Flush()
        {
            if (!host || outUpTo < 0) return;
            // 중계 서버 메시지 수 절약: 입력이 없으면 2틱(30Hz)마다만 보냄. 입력이 있으면 바로
            if (outBuf.Length == 0 && outUpTo - sentUpTo < 2) return;
            sentUpTo = outUpTo;
            link.Send("F|" + outUpTo.ToString(CultureInfo.InvariantCulture) + outBuf.ToString());
            outBuf.Clear(); outUpTo = -1;
        }

        public void Hash(long t, int h)
        {
            if (host) { myHash[t] = h; if (myHash.Count > 64) { var old = new List<long>(); foreach (var kv in myHash) if (kv.Key < t - 120 * 60) old.Add(kv.Key); foreach (var o in old) myHash.Remove(o); } }
            else link.Send("H|" + t.ToString(CultureInfo.InvariantCulture) + "|" + h.ToString(CultureInfo.InvariantCulture));
        }

        // ── Msg 직렬화 (게임 입력에 쓰는 필드만) ──
        static string D(double v) => v.ToString("R", CultureInfo.InvariantCulture);
        public static string Enc(Msg m)
        {
            var sb = new StringBuilder();
            void S(string k, string v) { if (v != null) sb.Append(k).Append('=').Append(v).Append('&'); }
            S("t", m.t); S("mode", m.mode); S("type", m.type); S("g", m.g);
            sb.Append("pid=").Append(m.pid).Append('&');
            sb.Append("dt=").Append(D(m.dt)).Append("&ax=").Append(D(m.ax)).Append("&ay=").Append(D(m.ay));
            sb.Append("&tx=").Append(D(m.tx)).Append("&ty=").Append(D(m.ty)).Append("&power=").Append(D(m.power));
            sb.Append("&p=").Append(D(m.p)).Append("&x=").Append(D(m.x)).Append("&z=").Append(D(m.z));
            sb.Append("&on=").Append(m.on ? 1 : 0).Append("&go=").Append(m.go ? 1 : 0);
            return sb.ToString();
        }
        public static Msg Dec(string s)
        {
            var m = new Msg();
            foreach (var kv in s.Split('&'))
            {
                int e = kv.IndexOf('='); if (e <= 0) continue; string k = kv.Substring(0, e), v = kv.Substring(e + 1);
                double dv() => double.Parse(v, NumberStyles.Float, CultureInfo.InvariantCulture);
                switch (k)
                {
                    case "t": m.t = v; break; case "mode": m.mode = v; break; case "type": m.type = v; break; case "g": m.g = v; break;
                    case "pid": m.pid = int.Parse(v, CultureInfo.InvariantCulture); break;
                    case "dt": m.dt = dv(); break; case "ax": m.ax = dv(); break; case "ay": m.ay = dv(); break;
                    case "tx": m.tx = dv(); break; case "ty": m.ty = dv(); break; case "power": m.power = dv(); break;
                    case "p": m.p = dv(); break; case "x": m.x = dv(); break; case "z": m.z = dv(); break;
                    case "on": m.on = v == "1"; break; case "go": m.go = v == "1"; break;
                }
            }
            return m;
        }

        /// <summary>상태 해시 (양쪽 시뮬이 같은지 확인용)</summary>
        public static int StateHash(Game G)
        {
            unchecked
            {
                int h = 17;
                void A(int v) { h = h * 31 + v; }
                void F(double v) { A((int)System.Math.Round(v * 100)); }
                A(G.score[0]); A(G.score[1]); A(G.inning); A(G.half); A(G.outs); A(G.balls); A(G.strikes); foreach (var ch in G.phase) A(ch); // string.GetHashCode 는 런타임마다 다를 수 있어 직접
                F(G.now);
                if (G.ball != null) { F(G.ball.x); F(G.ball.y); F(G.ball.z); }
                foreach (var f in G.fielders) { F(f.x); F(f.z); }
                foreach (var r in G.runners) { A(r.rid); F(r.b); A(r.@out ? 1 : 0); }
                return h;
            }
        }
    }
}
