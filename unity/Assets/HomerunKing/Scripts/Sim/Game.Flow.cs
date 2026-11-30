// Game.Flow.cs — sim.js Game: 플레이어·설정·경기 흐름·투구·타격·카운트·기록·홈런 더비 (1:1 이식)
using System;
using System.Collections.Generic;
using System.Linq;
using static HomerunKing.Sim.S;

namespace HomerunKing.Sim
{
    public partial class Game
    {
        // ── 콜백 (서버 연결 시 사용) ──
        public Action<object> emit = _ => { }; public Action onChange = () => { };
        public Action<string, object> sendTo = (_, __) => { };
        public Action<string> onKick = _ => { };
        public Action<Dictionary<string, Dictionary<string, int>>> onGameOver = _ => { };

        public Dictionary<string, Player> players = new Dictionary<string, Player>();
        public int joinSeq; public string hostId; public Settings set = new Settings(); public string password = "";
        public string phase = "lobby"; public double now; public int seq;
        public string msg = ""; public int msgId; public bool msgBig;
        public List<Fielder> fielders = new List<Fielder>();
        public List<Runner> runners = new List<Runner>();
        public Ball ball; public Pitch pitch; public Play play;
        public Dictionary<string, BatStat> stats = new Dictionary<string, BatStat>();
        public Dictionary<string, PStat> pstats = new Dictionary<string, PStat>();
        public PA0 pa0; public Dictionary<string, Stam> stam = new Dictionary<string, Stam>();
        public List<GameEvent> events = new List<GameEvent>();

        // 경기 상태
        public int[] score = { 0, 0 }; public int inning = 1, half, outs, balls, strikes, halfRuns, innLim, pickCount;
        public Dictionary<string, int> lineIdx = new Dictionary<string, int>(), halfCount = new Dictionary<string, int>(), chalLeft;
        public Dictionary<string, string[]> lineup = new Dictionary<string, string[]>();
        public List<int?>[] line = { new List<int?>(), new List<int?>() }; // -1 = 'X'
        public int[] hits = { 0, 0 }, errs = { 0, 0 };
        public bool walkoff, mercy, buntStance, quietCall, pickTried, pitchFar, _quick; public int woExtra;
        public Batter batter; public AiSwing aiSwing; public string guess, after, winner, ppick;
        public double phaseUntil, backUntil, pitchDeadline, pitchReady, pitchWalkT, startT, foulBackDur, pgAt;
        public (string id, Msg m)? pendPitch;
        public List<string> seqHist = new List<string>();
        public double[] wind = { 0, 0 };
        public Chal chal; public Derby dy; public int? _spSeed;
        public List<Runner> runnersBefore = new List<Runner>();
        public (int pid, double at, int kmh)? pitchCatch;
        public (string type, int kmh, int id)? lastPitch;
        public (int id, int ev, int la, double q, string mode)? lastHit;
        public SimpleEv hrEv, throwEv, catchEv, wallEv, callEv;
        public Dictionary<string, object> absEv;

        public Game(string rules = null)
        {
            if (rules != null && Rules.ALL.ContainsKey(rules)) { set.rules = rules; set.innings = Rules.ALL[rules].innings; }
        }
        public string mode => set.mode;
        public int innings => innLim != 0 ? innLim : set.innings;
        public Rules R => Rules.Of(set.rules);
        public Difficulty D => set.diff >= 0 && set.diff < DIFF.Length ? DIFF[set.diff] : DIFF[1];

        public GameEvent ev(string e, params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            var o = new GameEvent { e = e, at = r2(now), d = d };
            events.Add(o);
            if (events.Count > 400) events.RemoveRange(0, events.Count - 300);
            return o;
        }
        public List<GameEvent> takeEvents() { var a = events; events = new List<GameEvent>(); return a; }

        // ───────── 플레이어 ─────────
        public void addPlayer(string id, string name)
        {
            var cnt = new Dictionary<string, int> { { "away", 0 }, { "home", 0 } };
            foreach (var p in players.Values) if (cnt.ContainsKey(p.team)) cnt[p.team]++;
            int cap = teamCap();
            string team = phase != "lobby" ? "spec" : cnt["away"] <= cnt["home"] ? "away" : "home";
            if (team != "spec" && cnt[team] >= cap) team = cnt["away"] < cap ? "away" : cnt["home"] < cap ? "home" : "spec";
            var nm = string.IsNullOrEmpty(name) ? "선수" : name; if (nm.Length > 12) nm = nm.Substring(0, 12);
            players[id] = new Player { id = id, name = nm, team = team, order = joinSeq++ };
            if (hostId == null) hostId = id;
            emitLobby();
            if (phase != "lobby") say($"{players[id].name} 관전 입장", false);
        }
        public void disconnect(string id)
        {
            if (!players.TryGetValue(id, out var p)) return;
            if (phase == "lobby" || phase == "over" || p.team == "spec") { removePlayer(id); return; }
            p.conn = false; p.dcAt = now;
            say($"{p.name} 연결 끊김 · CPU가 대신함", false);
            if (hostId == id) pickHost();
            emitLobby();
        }
        public bool reconnect(string id)
        {
            if (!players.TryGetValue(id, out var p)) return false;
            p.conn = true;
            say($"{p.name} 재접속", false);
            if (!(hostId != null && players.TryGetValue(hostId, out var h) && h.conn)) hostId = id;
            emitLobby();
            return true;
        }
        public void removePlayer(string id)
        {
            players.TryGetValue(id, out var p);
            players.Remove(id);
            if (hostId == id) pickHost();
            foreach (var f in fielders) if (f.ctrl == id) f.ctrl = null;
            if (p != null && phase != "lobby") say($"{p.name} 퇴장", false);
            emitLobby();
        }
        void pickHost() { var next = players.Values.Where(p => p.conn).OrderBy(p => p.order).FirstOrDefault(); hostId = next?.id; }
        public int teamCap() => set.size != 0 ? set.size : Math.Max(1, (int)Math.Ceiling(set.max / 2.0));
        public int teamCount(string team, string except = null) { int n = 0; foreach (var p in players.Values) if (p.team == team && p.id != except) n++; return n; }
        public bool isLive(string id) => id != null && players.TryGetValue(id, out var p) && p.conn;
        public bool isHum(string id) => id != null && players.TryGetValue(id, out var p) && p.conn && !p.autoD && set.mo == 0;
        public void emitLobby() { emit(this); onChange(); }
        public List<Player> humans(string team) => players.Values.Where(p => p.team == team).OrderBy(p => p.order).ToList();
        public int activeCount() => players.Values.Count(p => p.team != "spec");

        public void handle(string id, Msg m)
        {
            if (m == null || !players.TryGetValue(id, out var p)) return;
            bool host = id == hostId, inLobby = phase == "lobby";
            switch (m.t)
            {
                case "ping": sendTo(id, new { t = "pong" }); break;
                case "rtt": p.ping = (int)clamp(m.ms, 0, 9999); break;
                case "team":
                    if (inLobby && (m.team == "away" || m.team == "home" || m.team == "spec") && m.team != p.team)
                    {
                        if (m.team != "spec" && teamCount(m.team, id) >= teamCap()) { sendTo(id, new { t = "toast", text = "그 팀은 자리가 꽉 찼어" }); break; }
                        p.team = m.team; p.ready = false; p.bo = 0; emitLobby();
                    }
                    break;
                case "bo":
                    if (inLobby) { int v = (int)clamp(m.bo, 0, 9); if (v != 0) foreach (var q in players.Values) if (q != p && q.team == p.team && q.bo == v) q.bo = p.bo; p.bo = v; emitLobby(); }
                    break;
                case "club":
                    if (inLobby)
                    {
                        int ti = m.side == "home" ? 1 : m.side == "away" ? 0 : -1, c = m.club;
                        if (ti >= 0 && c >= 0 && c < Clubs.N && (host || p.team == (ti == 1 ? "home" : "away")) && set.clubs[1 - ti] != c) { set.clubs[ti] = c; set.teams[ti] = Clubs.CLUBS[c].name; emitLobby(); }
                    }
                    break;
                case "sw": onSwitch(id); break;
                case "ppick": if (dy != null && dy.pr && (m.type == "MIX" || PITCH_KEYS.Contains(m.type))) { ppick = m.type; say(m.type == "MIX" ? "연습 구종: 섞어서" : $"연습 구종: {PITCHES[m.type].name}", false); } break;
                case "ready": if (inLobby) { p.ready = m.on; emitLobby(); } break;
                case "bats": if (m.v == "R" || m.v == "L" || m.v == "S") p.bats = m.v; break;
                case "pos": if (inLobby && (m.pos == "any" || POS.Contains(m.pos))) { p.pos = m.pos; emitLobby(); } break;
                case "name": { var n = (m.name ?? "").Trim(); if (n.Length > 12) n = n.Substring(0, 12); if (n.Length > 0 && inLobby) { p.name = n; emitLobby(); } break; }
                case "set": if (host && inLobby) { applySettings(m); emitLobby(); } break;
                case "kick":
                    if (host && m.id != id && m.id != null && players.ContainsKey(m.id)) { var k = players[m.id]; sendTo(m.id, new { t = "kicked" }); removePlayer(m.id); onKick(m.id); say($"{k.name} 강퇴", false); }
                    break;
                case "host": if (host && m.id != null && players.ContainsKey(m.id)) { hostId = m.id; emitLobby(); } break;
                case "start": if (host && (inLobby || phase == "over")) start(); break;
                case "lobby": if (host && phase != "lobby") toLobby(); break;
                case "pitch": onPitch(id, m); break;
                case "swing": onSwing(id, m); break;
                case "autoD": p.autoD = m.on; break;
                case "chk": if (phase == "pitching" && pitch != null && batter != null && batter.id == id && !pitch.swung) pitch.chk = true; break;
                case "pad": if (m.on != p.pad) { p.pad = m.on; if (phase == "lobby" || phase == "over") emitLobby(); } break;
                case "bunt": if (batter != null && batter.id == id && (phase == "pitch" || (phase == "pitching" && now < pitch.t0))) buntStance = m.on; break;
                case "steal": onSteal(id); break;
                case "pick": onPick(id, m); break;
                case "mv": onMove(id, m); break;
                case "jump": onJump(id); break;
                case "dive": onDive(id, m); break;
                case "throw": onThrow(id, m); break;
                case "challenge": onChallenge(id); break;
                case "guess": onGuess(id, m); break;
                case "run": onRunCmd(id, m); break;
                case "slide": onSlideCmd(id); break;
                case "chat": { var text = (m.text ?? ""); if (text.Length > 80) text = text.Substring(0, 80); text = text.Trim(); if (text.Length > 0) emit(new { t = "chat", id, name = p.name, text, team = p.team }); break; }
            }
        }
        public void applySettings(Msg m)
        {
            var s = set;
            if (m.name != null) { s.name = m.name.Trim(); if (s.name.Length > 24) s.name = s.name.Substring(0, 24); }
            if (m.mode == "game" || m.mode == "derby") { s.mode = m.mode; s.practice = false; }
            if (m.mode == "practice") { s.mode = "derby"; s.practice = true; }
            if (m.innings >= 0) s.innings = (int)clamp(m.innings, 1, 9);
            if (m.derbyOuts >= 0) s.derbyOuts = (int)clamp(m.derbyOuts, 3, 20);
            if (m.diff >= 0) s.diff = (int)clamp(m.diff, 0, 2);
            if (m.max >= 0) s.max = (int)clamp(m.max, 2, 18);
            if (m.size >= 0) { s.size = (int)clamp(m.size, 0, 3); if (s.size != 0) s.max = s.size * 2; rebalance(); }
            if (m.lineup == "humans" || m.lineup == "nine") s.lineup = m.lineup;
            if (m.pitRot == "inning" || m.pitRot == "batter" || m.pitRot == "fixed" || m.pitRot == "cpu") s.pitRot = m.pitRot;
            if (m.fieldCtl == "auto" || m.fieldCtl == "pos") s.fieldCtl = m.fieldCtl;
            if (m.tod == "day" || m.tod == "night") s.tod = m.tod;
            if (m.hitEase >= 0) s.hitEase = (int)clamp(m.hitEase, 0, 2);
            if (m.clubs != null) { int a = (int)clamp(m.clubs[0], 0, Clubs.N - 1), b = (int)clamp(m.clubs[1], 0, Clubs.N - 1); if (a != b) { s.clubs = new[] { a, b }; if (m.teams == null) s.teams = new[] { Clubs.CLUBS[a].name, Clubs.CLUBS[b].name }; } }
            if (m.pubSet) s.pub = m.pub;
            if (m.teams != null) s.teams = new[] { 0, 1 }.Select(i => { var t = (m.teams.Length > i && !string.IsNullOrEmpty(m.teams[i]) ? m.teams[i] : Clubs.CLUBS[i].name).Trim(); if (t.Length > 8) t = t.Substring(0, 8); return t.Length > 0 ? t : Clubs.CLUBS[i].name; }).ToArray();
            if (m.pw != null) password = m.pw.Length > 20 ? m.pw.Substring(0, 20) : m.pw;
            if (m.rules != null && Rules.ALL.ContainsKey(m.rules) && m.rules != s.rules)
            {
                s.rules = m.rules;
                if (m.innings < 0) s.innings = Rules.ALL[m.rules].innings;
                ev("modeChange", "rules", s.rules, "innings", s.innings);
            }
            if (m.timeLim >= 0) s.timeLim = (int)clamp(m.timeLim, 0, 60);
            if (m.mo >= 0) s.mo = (int)clamp(m.mo, 0, 3);
            if (s.mo >= 2) s.pitRot = "cpu";
            if (s.mo != 0) s.fieldCtl = "auto";
            if (R.forceAutoField) s.fieldCtl = "auto";
        }
        void rebalance()
        {
            int cap = teamCap();
            foreach (var t in new[] { "away", "home" })
            {
                var hs = humans(t);
                foreach (var h in hs.Skip(cap)) { var o = t == "away" ? "home" : "away"; h.team = teamCount(o) < cap ? o : "spec"; h.ready = false; h.bo = 0; }
            }
        }
        public void toLobby()
        {
            phase = "lobby";
            ball = null; pitch = null; play = null; fielders = new List<Fielder>(); runners = new List<Runner>();
            foreach (var kv in players.ToList()) { kv.Value.ready = false; if (!kv.Value.conn) players.Remove(kv.Key); }
            emitLobby();
        }

        public void say(string text, bool big = true) { msg = text; msgBig = big; msgId++; }

        // ───────── 경기 흐름 ─────────
        bool umpCall(Zone zn, double x, double y, bool truth)
        {
            if (R.abs == false) return truth;
            double e = edgeOf(zn, x, y);
            double pErr = e < 0.06 ? 0.3 * (1 - e / 0.06) : 0;
            return Rnd.Value() < pErr ? !truth : truth;
        }
        void applyCall(bool strike, bool quiet = false)
        {
            quietCall = quiet;
            if (strike) countStrike(false); else countBall();
            quietCall = false;
        }
        public List<string> chalBy(bool call)
        {
            if (call) return batter != null && batter.id != null ? new List<string> { batter.id } : new List<string>();
            return fielders.Where(f => (f.pos == "P" || f.pos == "C") && f.ctrl != null && isLive(f.ctrl)).Select(f => f.ctrl).ToList();
        }
        void onChallenge(string id)
        {
            var c = chal; players.TryGetValue(id, out var p);
            if (c == null || c.req != null || phase != "result" || after != "chal" || p == null || p.team != c.team) return;
            if (!chalBy(c.call).Contains(id)) return;
            c.req = id;
            bool over = c.call != c.truth;
            if (!over) chalLeft[c.team] = Math.Max(0, (chalLeft.TryGetValue(c.team, out var cl) ? cl : 0) - 1);
            absEv = new Dictionary<string, object> { { "id", ++seq }, { "pid", c.pid }, { "x", c.x }, { "y", c.y }, { "z", c.z }, { "s", c.truth ? 1 : 0 }, { "c", c.call ? 1 : 0 }, { "abs", 1 }, { "rev", 1 }, { "over", over ? 1 : 0 }, { "by", p.name } };
            ev("absReview", "pid", c.pid, "call", c.call ? 1 : 0, "truth", c.truth ? 1 : 0, "over", over ? 1 : 0, "team", c.team, "by", p.name, "left", chalLeft[c.team], "x", c.x, "y", c.y, "z", c.z);
            say($"{p.name} ABS 챌린지!", false);
            pause(5.2, "chalDone");
        }
        public Zone zoneNow() => R.abs == false || batter == null ? ZONE : absZone(batter.ht != 0 ? batter.ht : 1.8);
        double[] pickWind()
        {
            if (mode != "game") return new double[] { 0, 0 };
            double r = Rnd.Value(), sp = r < 0.18 ? 0 : r < 0.6 ? rand(0.8, 2.5) : r < 0.9 ? rand(2.5, 4.5) : rand(4.5, 6.2);
            double a = Rnd.Value() * Math.PI * 2;
            return new[] { r2(Math.Sin(a) * sp), r2(Math.Cos(a) * sp) };
        }
        public void start()
        {
            _spSeed = null;
            phase = "starting";
            score = new[] { 0, 0 };
            inning = 1; half = 0;
            lineIdx = new Dictionary<string, int> { { "away", 0 }, { "home", 0 } };
            halfCount = new Dictionary<string, int> { { "away", 0 }, { "home", 0 } };
            lineup = new Dictionary<string, string[]> { { "away", new string[9] }, { "home", new string[9] } };
            line = new[] { new List<int?>(), new List<int?>() };
            hits = new[] { 0, 0 }; errs = new[] { 0, 0 };
            stats = new Dictionary<string, BatStat>(); pstats = new Dictionary<string, PStat>(); pa0 = null;
            stam = new Dictionary<string, Stam>();
            ball = null; pitch = null; play = null; walkoff = false;
            lastPitch = null; lastHit = null; hrEv = null;
            innLim = 0; startT = now; mercy = false;
            if (R.forceAutoField) set.fieldCtl = "auto";
            wind = pickWind();
            chalLeft = new Dictionary<string, int> { { "away", 2 }, { "home", 2 } }; chal = null;
            foreach (var p in players.Values) p.ready = false;
            ev("modeChange", "rules", set.rules, "mode", mode, "innings", set.innings, "start", 1);
            emitLobby();
            if (mode == "derby") { startDerby(); return; }
            startHalf();
        }
        public string batTeam => half == 0 ? "away" : "home";
        public string fieldTeam => half == 0 ? "home" : "away";

        void startHalf()
        {
            outs = 0; runners = new List<Runner>(); halfRuns = 0; walkoff = false;
            var hums = humans(fieldTeam);
            string rotMode = set.pitRot;
            var order = rotMode == "cpu" ? HUMAN_ORDER.Where(q => q != "P").ToArray() : HUMAN_ORDER;
            var taken = new Dictionary<string, string>();
            var pc = hums.Where(h => h.pos == "any" || h.pos == "P").ToList();
            if ((rotMode == "inning" || rotMode == "batter") && pc.Count > 0)
            {
                int k = halfCount[fieldTeam]++ % pc.Count;
                taken["P"] = pc[k].id;
            }
            foreach (var h in hums) if (h.pos != "any" && !taken.ContainsKey(h.pos) && !taken.Values.Contains(h.id) && !(rotMode == "cpu" && h.pos == "P")) taken[h.pos] = h.id;
            var rest = hums.Where(h => !taken.Values.Contains(h.id)).Select(h => h.id).ToList();
            foreach (var pos in order) if (!taken.ContainsKey(pos) && rest.Count > 0) { taken[pos] = rest[0]; rest.RemoveAt(0); }
            fielders = POS.Select(pos => { var f = mkFielder(pos, taken.TryGetValue(pos, out var c) ? c : null); f.home = f.ctrl; return f; }).ToList();
            buildLineup(batTeam);
            foreach (var st in stam.Values) st.sta = Math.Min(100, st.sta + 12);
            int lim = (set.timeLim != 0 ? set.timeLim : R.timeLim) * 60;
            string lastNote = "";
            if (lim != 0 && half == 0 && innLim == 0 && inning > 1 && inning < set.innings && now - startT >= lim) { innLim = inning; lastNote = " · 시간 종료, 마지막 이닝!"; }
            say($"{inning}회{(half == 0 ? "초" : "말")} · {set.teams[half]} 공격{lastNote}");
            ev("inningStart", "inning", inning, "half", half, "last", inning >= innings ? 1 : 0, "extra", inning > innings ? 1 : 0);
            nextBatter();
            if (mode == "game" && inning > innings && R.ghost != null)
            {
                foreach (var b in R.ghost) runners.Add(new Runner { rid = ++seq, pid = null, name = "승부치기 주자", b = b, target = b, start = b });
                say($"{inning}회{(half == 0 ? "초" : "말")} · 승부치기 (무사 {string.Join("·", R.ghost)}루)");
            }
            pause(2.4, "pitch");
        }
        Fielder mkFielder(string pos, string ctrl)
        {
            var hs = HOME_SPOT[pos];
            return new Fielder {
                pos = pos, x = hs[0], z = hs[1], ry = pos == "C" ? 0 : Math.Atan2(-hs[0], -hs[1]), ctrl = ctrl,
                tr = new Tr { react = rand(-0.07, 0.1), spd = rand(0.95, 1.05), acc = rand(0.85, 1.15), drift = rand(1.5, 4), curve = Rnd.Value() < 0.5 ? -1 : 1 } };
        }

        int clubIdx(string team) => set.clubs != null ? set.clubs[team == "home" ? 1 : 0] : 0;
        void nextBatter()
        {
            closePA();
            string team = batTeam;
            var hs = humans(team).OrderBy(a => a.bo != 0 ? a.bo : 99).ThenBy(a => a.order).ToList();
            int n = lineIdx[team] + 1, slot = ((n - 1) % 9) + 1;
            if (set.lineup == "nine" && mode == "game")
            {
                var L = lineup.TryGetValue(team, out var l) ? l : new string[9];
                var id = L[slot - 1];
                var h = id != null && players.TryGetValue(id, out var hh) ? hh : null;
                batter = h != null ? new Batter { id = h.id, name = h.name, n = n, slot = slot } : new Batter { id = null, name = cpuName(team, slot), n = n, slot = slot };
            }
            else if (hs.Count > 0)
            {
                var h = hs[lineIdx[team] % hs.Count];
                batter = new Batter { id = h.id, name = h.name, n = n, slot = (lineIdx[team] % hs.Count) + 1 };
            }
            else batter = new Batter { id = null, name = cpuName(team, slot), n = n, slot = slot };
            {
                Player pl = batter.id != null && players.TryGetValue(batter.id, out var pp) ? pp : null;
                batter.ht = pl != null && pl.ht != 0 ? clamp(pl.ht, 1.6, 2.05) : batter.id != null ? 1.8 : r2(cpuHeight(team + slot + (set.clubs != null ? string.Join(",", set.clubs) : "")));
            }
            {
                string bats;
                if (batter.id != null) bats = players.TryGetValue(batter.id, out var pp) ? pp.bats : null;
                else bats = Clubs.batterOf(clubIdx(team), slot)?.bats;
                if (string.IsNullOrEmpty(bats)) bats = cpuBats(clubIdx(team), team, slot);
                batter.h = handOf(bats);
            }
            lineIdx[team]++;
            if (set.pitRot == "batter" && mode == "game" && fielders.Count > 0 && n > 1) rotatePitcher();
            if (mode == "game") { balls = R.startCount[0]; strikes = R.startCount[1]; } else { balls = 0; strikes = 0; }
            pickCount = 0; seqHist = new List<string>();
            buntStance = false;
            openPA();
            ev("batterUp", "id", batter.id, "name", batter.name, "n", batter.n, "slot", batter.slot, "team", team, "cnt", new[] { balls, strikes });
        }
        void buildLineup(string team)
        {
            var L = new string[9]; var hs = humans(team);
            foreach (var h in hs) if (h.bo != 0 && L[h.bo - 1] == null) L[h.bo - 1] = h.id;
            int k = 0;
            foreach (var h in hs) if (!L.Contains(h.id)) { while (k < 9 && L[k] != null) k++; if (k < 9) L[k] = h.id; }
            lineup[team] = L;
        }
        void rotatePitcher()
        {
            var hs = humans(fieldTeam).Where(h => h.conn && (h.pos == "any" || h.pos == "P")).ToList();
            if (hs.Count < 2) return;
            var P = fielders.First(f => f.pos == "P");
            if (!hs.Any(h => h.id == P.home)) return;
            int i = hs.FindIndex(h => h.id == P.home);
            var next = hs[(i + 1) % hs.Count].id;
            var g = fielders.FirstOrDefault(f => f.home == next);
            var cur = P.home;
            P.home = P.ctrl = next;
            if (g != null) g.home = g.ctrl = cur;
        }
        void onSwitch(string id)
        {
            if (phase != "live" || ball == null) return;
            if (!players.TryGetValue(id, out var p) || p.team != fieldTeam) return;
            int cur = ctrlFielder(id);
            if (cur >= 0 && ball.holder == cur) return;
            var b = ball; double tx = play != null && play.chasePt != null && b.holder < 0 ? play.chasePt[0] : b.x, tz = play != null && play.chasePt != null && b.holder < 0 ? play.chasePt[2] : b.z;
            int best = -1; double bd = 1e9;
            for (int i = 0; i < fielders.Count; i++)
            {
                var f = fielders[i];
                if (i == cur || (f.ctrl != null && f.ctrl != id && isHum(f.ctrl))) continue;
                double d = dist2(f.x, f.z, tx, tz);
                if (d < bd) { bd = d; best = i; }
            }
            if (best >= 0) giveCtrl(id, best);
        }
        void giveCtrl(string id, int i)
        {
            int cur = ctrlFielder(id);
            if (cur == i) return;
            if (cur >= 0) fielders[cur].ctrl = null;
            var f = fielders[i];
            f.ctrl = id; f.act = now - 2; f.swT = now;
            if (play != null) play.sw = now;
        }
        void autoSwitch()
        {
            if (set.fieldCtl != "auto" || play == null || ball == null) return;
            var b = ball; var P = play;
            int target = -1;
            if (b.holder >= 0) target = b.holder;
            else if (b.state == "thrown") { double bd = 1e9; for (int i = 0; i < fielders.Count; i++) { if (i == b.thrower) continue; double d = dist2(fielders[i].x, fielders[i].z, b.tx, b.tz); if (d < bd) { bd = d; target = i; } } }
            else
            {
                bool passed = P.chaser >= 0 && now - P.sw > 0.8 && humans(fieldTeam).Any(h => { int ci = ctrlFielder(h.id); if (ci < 0 || ci == P.chaser) return false; var f = fielders[ci]; return hypot(b.x, b.z) > hypot(f.x, f.z) + 6 && dist2(f.x, f.z, b.x, b.z) > 7; });
                if (P.autoChaseDone && !passed && !(P.chaser >= 0 && now - P.sw > 2.5 && humanIdleAll())) return;
                target = P.chaser;
            }
            if (target < 0) return;
            var tf = fielders[target];
            if (tf.ctrl != null && isHum(tf.ctrl)) return;
            var hs = set.mo != 0 ? new List<string>() : humans(fieldTeam).Where(h => h.conn && !h.autoD).Select(h => h.id).ToList();
            if (hs.Count == 0) return;
            string pick = null;
            if (b.state == "thrown" && b.thrower >= 0) { var tc = fielders[b.thrower].ctrl; if (tc != null && hs.Contains(tc)) pick = tc; }
            if (pick == null)
            {
                double best = 1e9;
                foreach (var id in hs)
                {
                    int ci = ctrlFielder(id); var f = ci >= 0 ? fielders[ci] : null;
                    if (f != null && (b.holder == ci || now - f.swT < 1.5)) continue;
                    if (f != null && now - f.act < 0.6 && f.act > f.swT && !(b.holder < 0 && b.state != "thrown" && hypot(b.x, b.z) > hypot(f.x, f.z) + 6 && dist2(f.x, f.z, b.x, b.z) > 7)) continue;
                    double d = f != null ? dist2(f.x, f.z, tf.x, tf.z) : 0;
                    if (d < best) { best = d; pick = id; }
                }
            }
            if (pick != null) { giveCtrl(pick, target); if (b.holder < 0 && b.state != "thrown") P.autoChaseDone = true; }
        }
        bool humanIdleAll() => !fielders.Any(f => f.ctrl != null && isHum(f.ctrl) && now - f.act < 1.2 && f.act > f.swT);
        void restoreCtrl() { foreach (var f in fielders) { f.ctrl = f.home ?? f.ctrl; f.swT = -9; } }
        public bool batterIsCPU() => batter.id == null || !isLive(batter.id);

        public double[] spotOf(string pos)
        {
            var hs = HOME_SPOT[pos];
            if (mode != "game" || outs >= 2) return hs;
            bool on(int k) => runners.Any(r => !r.@out && !r.scored && r.target == k);
            bool close = Math.Abs(score[0] - score[1]) <= 1 && inning >= Math.Max(2, (set.innings != 0 ? set.innings : 9) - 2);
            if (on(3) && close)
            {
                switch (pos) { case "1B": return new[] { -17.0, 22 }; case "3B": return new[] { 17, 22.5 }; case "2B": return new[] { -10, 31.5 }; case "SS": return new[] { 10, 31.5 }; }
            }
            if (on(1)) { if (pos == "2B") return new[] { -9.5, 36.5 }; if (pos == "SS") return new[] { 9.0, 37 }; }
            return shade(pos, hs);
        }
        double[] shade(string pos, double[] hs)
        {
            if (pos == "P" || pos == "C" || batter == null) return hs;
            var B = batter; int h = B.h == -1 ? -1 : 1;
            if (B._sh == null) { B._sh = rand(-1, 1); B._dp = rand(-1, 1); }
            bool of = Array.IndexOf(POS, pos) >= 6;
            double side = (of ? 2.4 : 1.1) * h + B._sh.Value * (of ? 1.8 : 0.8), depth = B._dp.Value * (of ? 3 : 1);
            double r = hypot(hs[0], hs[1]); if (r == 0) r = 1;
            return new[] { hs[0] + side, hs[1] + hs[1] / r * depth };
        }
        void resetFielders(bool soft = false)
        {
            restoreCtrl();
            foreach (var f in fielders)
            {
                var hs = soft ? standSpot(f) : f.shift != null && f.ctrl != null && isHum(f.ctrl) ? f.shift : spotOf(f.pos);
                f.mv = 0; f.jt = f.dv = f.fum = -99;
                if (soft && dist2(f.x, f.z, hs[0], hs[1]) > 0.25) continue;
                f.x = hs[0]; f.z = hs[1];
                f.ry = f.pos == "C" ? 0 : Math.Atan2(-hs[0], -hs[1]);
            }
        }
        public double[] standSpot(Fielder f)
        {
            if (f.shift != null && f.ctrl != null && isHum(f.ctrl)) return f.shift;
            if (f.pos == "1B" && mode == "game" && runners.Any(r => r.b == 1 && !r.@out)) return new[] { -BASES[1][1] + 0.7, BASES[1][1] + 0.6 };
            return spotOf(f.pos);
        }
        bool fieldersHome() => fielders.All(f => { var hs = standSpot(f); return dist2(f.x, f.z, hs[0], hs[1]) < (f.pos == "P" || f.pos == "C" ? 0.4 : 3); });
        void snapBattery() { foreach (var f in fielders) if (f.pos == "P" || f.pos == "C") { var hs = spotOf(f.pos); f.x = hs[0]; f.z = hs[1]; f.mv = 0; f.ry = f.pos == "C" ? 0 : Math.Atan2(-hs[0], -hs[1]); } }

        void enterPitch()
        {
            phase = "pitch";
            pitch = null; ball = null; aiSwing = null; play = null;
            guess = null;
            resetFielders(mode != "derby");
            backUntil = now + 4.5;
            runners = runners.Where(r => !r.@out && !r.scored && !r.trot).Select(r => { var c = r.Clone(); c.b = r.target; c.start = r.target; c.forced = false; c.mustReturn = false; c.manual = 0; c.steal = false; c.trot = false; return c; }).ToList();
            var pc = pitcherCtrl();
            pitchDeadline = now + (isLive(pc) ? 15 : mode == "derby" ? 1.0 : rand(1.4, 2.3));
            pickTried = false;
            pitchReady = now + COMMAND.ready; pendPitch = null;
            if (mode == "game" && balls == 0 && strikes == 0 && !isLive(pc)) pitchDeadline += 2.0;
            if (mode == "derby" && !isLive(batter.id)) { dy.order[dy.idx].done = true; derbyNext(); return; }
            if (mode == "game" && batterIsCPU() && outs == 0 && runners.Any(r => r.b == 1) && !runners.Any(r => r.b == 2) && Rnd.Value() < 0.12) buntStance = true;
        }

        public string pitcherCtrl() => fielders.FirstOrDefault(x => x.pos == "P")?.ctrl;
        string pitcherKey() { var c = pitcherCtrl(); return isLive(c) ? c : "cpu:" + fieldTeam; }
        public Stam stamina()
        {
            var k = pitcherKey();
            if (!stam.TryGetValue(k, out var st)) { st = new Stam(); stam[k] = st; }
            return st;
        }

        void onPitch(string id, Msg m)
        {
            if (phase != "pitch" || pitcherCtrl() != id) return;
            if (now < pitchReady) { pendPitch = (id, m); return; }
            pendPitch = null;
            string type = PITCH_KEYS.Contains(m.type) ? m.type : "FB";
            _quick = m.q && set.mo != 0;
            throwPitch(type, m.tx, m.ty != 0 ? m.ty : 0.8, clamp(m.power != 0 ? m.power : 0.8, 0, 1.15), true);
            _quick = false;
        }

        void aiPitch()
        {
            if (mode == "derby" && dy != null && dy.pr)
            {
                var keys0 = new[] { "FB", "FB", "FB", "TS", "SL", "CB", "CH", "SP" };
                string type0 = ppick != null && ppick != "MIX" && PITCHES.ContainsKey(ppick) ? ppick : keys0[(int)(Rnd.Value() * keys0.Length)];
                bool inZ = Rnd.Value() < 0.7;
                var Z = zoneNow();
                double tx0 = inZ ? rand(Z.x0 + 0.03, Z.x1 - 0.03) : (Rnd.Value() < 0.5 ? -1 : 1) * rand(0.3, 0.4);
                double ty0 = inZ ? rand(Z.y0 + 0.03, Z.y1 - 0.03) : rand(0.25, 1.1);
                throwPitch(type0, tx0, ty0, rand(0.8, 0.95), false, 0.03); return;
            }
            if (mode == "derby") { throwPitch("BP", rand(-0.17, 0.17), rand(0.62, 0.98), 0.9, false, 0.02); return; }
            var D = this.D;
            double zoneP = D.zone;
            if (balls == 3) zoneP = 0.85;
            else if (strikes == 2 && balls < 2) zoneP = 0.38;
            var keys = new[] { "FB", "FB", "FB", "TS", "SL", "SL", "CB", "CH", "SP" };
            if (balls == 3) keys = new[] { "FB", "FB", "TS", "SL" };
            if (strikes == 2) keys = new[] { "FB", "SL", "SL", "CB", "SP", "SP", "CH" };
            string type = keys[(int)(Rnd.Value() * keys.Length)];
            double tx, ty;
            var ZN = zoneNow();
            if (Rnd.Value() < zoneP) { tx = rand(ZN.x0 + 0.03, ZN.x1 - 0.03); ty = rand(ZN.y0 + 0.03, ZN.y1 - 0.03); }
            else
            {
                double side = Rnd.Value() < 0.5 ? -1 : 1;
                if (Rnd.Value() < 0.5) { tx = side * rand(0.3, 0.42); ty = rand(0.4, 1.15); } else { tx = rand(-0.25, 0.25); ty = rand(0.18, 0.4); }
            }
            throwPitch(type, tx, ty, rand(0.78, 0.96), false);
        }

        void throwPitch(string type, double tx, double ty, double power, bool human, double? errOverride = null)
        {
            if (mode == "game") snapBattery();
            var P = PITCHES[type];
            var st = stamina();
            double tired = clamp((50 - st.sta) / 50, 0, 1);
            double pw = Math.Min(1, power); var R = this.R;
            bool perfect = human && power >= R.perfectPitch[0] && power <= R.perfectPitch[1];
            double err; bool mistake = false;
            if (errOverride != null || !human) err = (errOverride ?? D.pitchErr) + tired * 0.05;
            else
            {
                double g = power < 0.6 ? COMMAND.weak : power > 1 ? 1 + COMMAND.over * (power - 1) : 1;
                err = (COMMAND.sd.TryGetValue(type, out var sd) ? sd : 0.11) * g * (perfect ? R.pbErr : 1) * (1 + COMMAND.tired * tired) * R.humanPitchErr;
                double pm = (COMMAND.mistake + 0.08 * Math.Max(0, power - 1) / 0.15 + 0.05 * tired) * (perfect ? 0.6 : 1);
                if (type != "BP" && Rnd.Value() < pm) { mistake = true; tx *= 0.3; ty = 0.84 + (ty - 0.84) * 0.3; err *= 0.6; }
            }
            double kmh = P.v * (0.86 + 0.15 * pw) * (1 - tired * 0.06) * (human ? 1 : D.speed) + gauss() * 1.2;
            double speed = kmh / 3.6;
            tx = clamp(tx + gauss() * err, -0.95, 0.95);
            ty = clamp(ty + gauss() * err, 0.05, 1.85);
            if (type != "BP") { st.sta = Math.Max(0, st.sta - (0.9 + 1.1 * pw) * R.staminaMul); st.pc++; }
            double hs = set.hitEase >= 0 && set.hitEase < HIT_SLOW.Length ? HIT_SLOW[set.hitEase] : 1;
            double T = RELEASE[2] / speed / (mode == "derby" ? 0.85 : D.pitchT) * (batterIsCPU() ? 1 : hs);
            double t0 = now + (_quick ? 0.4 : WINDUP);
            double brkScale = (0.85 + 0.15 * pw) * (perfect ? R.pbBrk : 1) * (mistake && type != "FB" && type != "TS" ? COMMAND.hang : 1);
            pitch = new Pitch {
                id = ++seq, type = type, tx = r2(tx), ty = r2(ty), bx = r2(P.brk[0] * brkScale * (1 + gauss() * 0.08)), by = r2(P.brk[1] * brkScale * (1 + gauss() * 0.08)), k = P.k, dc = P.v < 125 ? 0.12 : P.v < 140 ? 0.06 : 0, t0 = r2(t0),
                T = JsRound(T * 1000) / 1000, kmh = (int)JsRound(kmh), swung = false, swingAt = null, res = null, mode = null };
            pitch.arrive = pitch.t0 + pitch.T;
            if (perfect) pitch.pf = true;
            if (mistake) pitch.mm = true;
            phase = "pitching";
            ev("windup", "pid", pitch.id, "rel", pitch.t0, "arr", r2(pitch.arrive), "human", human ? 1 : 0, "set", 0.35, "kick", 1.25, "peak", 1.45, "dur", WINDUP, "b", balls, "s", strikes, "o", outs,
                "on", new[] { 1, 2, 3 }.Select(k => runners.Any(r => !r.@out && !r.scored && r.b == k) ? 1 : 0).ToArray(), "sc", score.ToArray());
            pitchCatch = (pitch.id, pitch.arrive, pitch.kmh);
            runnersBefore = runners.Select(r => r.Clone()).ToList();
            if (mode == "game" && batterIsCPU() && humans(batTeam).Count == 0 && outs < 2)
            {
                var r1 = runners.FirstOrDefault(r => r.b == 1 && !runners.Any(o => o.b == 2));
                if (r1 != null && Rnd.Value() < 0.04) { r1.steal = true; ev("steal", "rid", r1.rid, "from", 1, "to", 2, "cpu", 1); }
            }
            foreach (var r in runners) if (r.steal) { r.target = (int)r.b + 1; r.stealT = t0 - 0.95; }
            pitch.hbp = tx * (batter.h != 0 ? batter.h : 1) > 0.56 && ty > 0.2 && ty < 1.75;
            aiSwing = null;
            if (batterIsCPU() && !pitch.hbp)
            {
                bool zone = inZoneOf(zoneNow(), tx, ty);
                bool breaking = type != "FB" && type != "TS" && type != "BP";
                double edge = Math.Max(Math.Max(Math.Abs(tx) - 0.25, Math.Abs(ty - 0.78) - 0.3), 0);
                double p = zone ? 0.68 : Math.Max(0.03, (0.36 + (breaking ? 0.1 : 0)) * (1 - D.eye) * 2 - edge * 2.2);
                if (strikes == 2) p += zone ? 0.24 : 0.12;
                if (balls == 3 && strikes < 2) p = zone ? 0.45 : 0.03;
                if (balls >= 2 && strikes == 0 && !zone) p *= 0.5;
                if (buntStance) p = zone ? 0.92 : 0.25;
                if (Rnd.Value() < p)
                {
                    string md = buntStance ? "bunt" : strikes == 2 ? "contact" : (Rnd.Value() < R.cpuPower ? "power" : "contact");
                    var M = SWING[md];
                    double whiff = D.whiff * (breaking ? 1.45 : 1) * (zone ? 1 : 1.9) * (md == "power" ? 1.35 : 1) * (pw > 0.97 ? 1.15 : 1) * (perfect ? 1.12 : 1);
                    double sq = R.seqEffect ? seqFactor(type) : 1;
                    whiff *= sq;
                    whiff *= 0.62;
                    if (md == "bunt") whiff = 0.12;
                    double dt, ax, ay;
                    if (Rnd.Value() < whiff) { dt = (Rnd.Value() < 0.5 ? -1 : 1) * M.W * rand(1.1, 1.6); ax = gauss() * 0.1; ay = gauss() * 0.1; }
                    else
                    {
                        double kw = M.W / 0.15, kr = M.R / 0.34 * 1.22;
                        dt = clamp(gauss() * 0.068 * D.bat * kw * (sq < 1 ? 0.88 : 1), -M.W * 0.95, M.W * 0.95);
                        ax = gauss() * 0.1 * D.bat * kr;
                        ay = clamp((gauss() * 0.15 + (md == "power" ? -0.02 : 0.01)) * kr, -M.R * 0.85, M.R * 0.85);
                        if (md == "bunt") { ax = gauss() * 0.08; ay = 0.02 + gauss() * 0.04; }
                    }
                    aiSwing = new AiSwing { at = pitch.arrive + dt, dt = dt, ax = ax, ay = ay, mode = md };
                }
            }
            if (type != "BP") seqHist.Add(type);
        }
        double seqFactor(string type)
        {
            var h = seqHist; int n = h.Count;
            if (n == 0) return 1;
            string last = h[n - 1];
            if (n >= 2 && h[n - 1] == type && h[n - 2] == type) return 0.72;
            if (last == type) return 0.88;
            if (Math.Abs(PITCHES[last].v - PITCHES[type].v) >= 20) return 1.18;
            return 1.04;
        }
        bool clutchOn()
        {
            var c = R.clutch;
            if (c == null || mode != "game" || inning < innings) return false;
            int d = score[half == 0 ? 1 : 0] - score[half];
            return d >= 1 && d <= c[0];
        }
        public double humanEase(string md)
        {
            if (md == "bunt") return 1;
            double he = set.hitEase >= 0 && set.hitEase < HIT_EASE.Length ? HIT_EASE[set.hitEase] : 1;
            return he * R.hitEase * (clutchOn() ? R.clutch[1] : 1);
        }
        void onGuess(string id, Msg m)
        {
            if (mode != "game" || batter == null || batter.id != id) return;
            if (!(phase == "pitch" || (phase == "pitching" && pitch != null && now < pitch.t0 - 0.4))) return;
            guess = m.g != null && GUESS_CAT.ContainsKey(m.g) ? m.g : null;
        }
        void onSwing(string id, Msg m)
        {
            if (phase != "pitching" || pitch == null || pitch.swung || batter.id != id || m.pid != pitch.id) return;
            string md = mode == "game" && (buntStance || m.mode == "bunt") ? "bunt" : (m.mode == "power" ? "power" : "contact");
            double ease = humanEase(md);
            if (guess != null && md != "bunt") { bool ok = GUESS_CAT[guess].Contains(pitch.type); ease *= ok ? 1.18 : 0.9; ev("guessResult", "pid", pitch.id, "g", guess, "ok", ok ? 1 : 0, "type", pitch.type); }
            resolveSwing(m.dt, m.ax, m.ay, md, ease, true);
        }

        void resolveSwing(double dt, double ax, double ay, string md = "contact", double ease = 1, bool human = false)
        {
            var p = pitch;
            p.swung = true; p.mode = md;
            p.swingAt = r2(p.arrive + (isFinite(dt) ? clamp(dt, -0.5, 0.5) : 0));
            var R = this.R;
            var res = evalSwing(md, dt, ax, ay, p.kmh / 3.6, ease, human, R.humanQ, R.sweetPull, batter.h != 0 ? batter.h : 1);
            lastPitch = (p.type, p.kmh, p.id);
            int dms = isFinite(dt) ? (int)JsRound(clamp(dt, -0.5, 0.5) * 1000) : 0;
            ev("swing", "pid", p.id, "mode", md, "human", human ? 1 : 0, "dt", dms, "bid", batter.id);
            if (res == null)
            {
                p.res = "miss";
                { double W = (human && md != "bunt" ? PCI[md].W : (SWING.TryGetValue(md, out var sm) ? sm : SWING["contact"]).W) * ease; ev("miss", "pid", p.id, "mode", md, "dt", dms, "why", Math.Abs(dt) > W ? (dt < 0 ? "early" : "late") : "off", "human", human ? 1 : 0); }
                if (mode == "derby") { derbyOut("헛스윙"); return; }
                if (md == "bunt") say(strikes >= 2 ? "번트 실패 · 삼진" : "번트 헛스윙", strikes >= 2);
                countStrike(true, true); return;
            }
            if (!res.bunt && !res.foul) res.v *= R.evMul * (clutchOn() ? R.clutch[2] : 1);
            ev("contact", contactInfo(p, res, md, dms, ax, ay, human));
            if (res.foul && strikes == 2 && mode == "game" && Rnd.Value() < R.foulTipK)
            {
                p.res = "miss";
                ev("foul", "pid", p.id, "kind", "tip", "k", 1);
                say("파울팁 삼진!");
                countStrike(true, true, true); return;
            }
            p.res = "hit";
            ball = battedBall(p.tx, p.ty, res);
            ball.batted = true; ball.bounced = false; ball.touched = false; ball.fair = null; ball.holder = -1; ball.thrower = -1; ball.throwAt = 0; ball.ev = (int)JsRound(res.v * 3.6); ball.bunt = res.bunt;
            lastHit = (p.id, ball.ev, (int)JsRound(res.launch), r2(res.q), md);
            if (human) { double lag = clamp(now - p.swingAt.Value, 0, 0.15); for (int i = 0, n = (int)Math.Ceiling(lag * 120); i < n; i++) integrate(ball, lag / n); }
            startPlay();
        }
        // contact 이벤트 데이터 (GameEvent 인자 배열)
        object[] contactInfo(Pitch p, SwingRes res, string md, int dms, double ax, double ay, bool human)
        {
            double q = res.q, la = res.launch; int kmh = (int)JsRound(res.v * 3.6);
            string grade = res.foul ? "tip" : res.bunt ? "bunt" : q > 0.82 ? "perfect" : q > 0.55 ? "good" : q > 0.3 ? "ok" : "weak";
            string kind = res.foul ? "foul" : res.bunt ? "bunt" : la < 10 ? "grounder" : la < 25 ? "liner" : la < 50 ? "fly" : "popup";
            double xd = 0;
            if (!res.foul && !res.bunt && la > 8) { var b = battedBall(0, 0.9, new SwingRes { v = res.v, launch = res.launch, spray = 0, q = res.q }); xd = carry(b); }
            double pow = clamp((kmh - 90) / 90.0, 0, 1) * (grade == "perfect" ? 1 : grade == "good" ? 0.85 : 0.6);
            return new object[] { "pid", p.id, "mode", md, "foul", res.foul ? 1 : 0, "grade", grade, "kind", kind, "q", r2(q), "ev", kmh, "la", (int)JsRound(la), "spray", (int)JsRound(res.spray), "xd", xd, "pow", r2(pow), "dt", dms,
                "off", new[] { (int)JsRound(ax * 100), (int)JsRound(ay * 100) }, "human", human ? 1 : 0, "x", p.tx, "y", p.ty };
        }

        void countStrike(bool swinging, bool afterSwing = false, bool keepMsg = false)
        {
            strikes++;
            var st = stamina();
            int pid = pitch != null ? pitch.id : 0;
            ev("strikeCall", "pid", pid, "swinging", swinging ? 1 : 0, "looking", swinging ? 0 : 1, "b", balls, "s", Math.Min(3, strikes), "k", strikes >= 3 ? 1 : 0);
            if (strikes >= 3)
            {
                outs++;
                ev("out", "kind", "k", "call", "out", "k", 0, "x", 0, "z", 0, "looking", swinging ? 0 : 1, "outs", outs, "bid", batter.id, "name", batter.name);
                st.k++;
                var bs = stat(); bs.pa++; bs.k++;
                if (!keepMsg && (!msg.Contains("번트") || !afterSwing)) say(swinging ? "헛스윙 삼진!" : "루킹 삼진!");
                afterPitchCount(outs >= 3 ? "half" : "next", 1.9); return;
            }
            if (!quietCall && (!afterSwing || !msg.Contains("번트"))) say(swinging ? "헛스윙" : "스트라이크", false);
            afterPitchCount("pitch", 1.1);
        }
        void countBall()
        {
            balls++;
            ev("ballCall", "pid", pitch != null ? pitch.id : 0, "b", Math.Min(4, balls), "s", strikes, "walk", balls >= 4 ? 1 : 0);
            if (balls >= 4)
            {
                say("볼넷");
                var bs = stat(); bs.pa++; bs.bb++;
                foreach (var r in runners) if (r.steal) { r.b = r.target; r.steal = false; }
                var before = play; play = new Play { runs = 0 };
                forceAdvance();
                bs.rbi += play.runs; play = before;
                pause(1.7, "next"); return;
            }
            say("볼", false);
            afterPitchCount("pitch", 1.1);
        }
        void afterPitchCount(string aft, double dur)
        {
            var stealers = runners.Where(r => r.steal && !r.@out).ToList();
            if (stealers.Count > 0 && aft != "half") { startStealPlay(aft); return; }
            foreach (var r in runners) if (r.steal) { r.b = r.start; r.target = (int)r.b; r.steal = false; }
            pause(dur, aft);
        }
        void hitByPitch()
        {
            ev("ballCall", "pid", pitch != null ? pitch.id : 0, "b", balls, "s", strikes, "walk", 1, "hbp", 1);
            say("몸에 맞는 공");
            var bs = stat(); bs.pa++; bs.bb++;
            foreach (var r in runners) if (r.steal) { r.b = r.target; r.steal = false; }
            var before = play; play = new Play { runs = 0 };
            forceAdvance();
            bs.rbi += play.runs; play = before;
            pause(1.8, "next");
        }
        void wildPitch()
        {
            int n = 0;
            foreach (var r in runners.Where(x => !x.@out && !x.scored).OrderByDescending(x => x.b).ToList())
            {
                r.target = Math.Min(4, (int)JsRound(r.b) + 1); r.b = r.target; r.steal = false; n++;
                if (r.target >= 4) { r.scored = true; addRun(r); }
            }
            if (n > 0) { ev("wildPitch", "n", n); say("폭투! 주자 진루"); pause(1.8, "pitch"); }
        }
        void forceAdvance()
        {
            Runner occ(int k) => runners.FirstOrDefault(r => r.target == k && !r.@out && !r.scored);
            int k2 = 1; var chain = new List<Runner>();
            while (occ(k2) != null) { chain.Add(occ(k2)); k2++; }
            chain.Reverse();
            foreach (var r in chain) { r.target++; r.b = r.target; if (r.target >= 4) { r.scored = true; addRun(r); } }
            runners.Add(mkRunner(1, false));
        }
        Runner mkRunner(int b, bool isBatter) => new Runner { rid = ++seq, pid = batter.id, name = batter.name, b = b, target = b == 0 ? 1 : b, start = b, forced = isBatter, batter = isBatter };

        void walkBack(double dt, bool pre = false, double minD = 0)
        {
            if (fielders.Count == 0 || mode == "derby") return;
            foreach (var f in fielders)
            {
                if (pre && f.ctrl != null && isHum(f.ctrl) && isHumanActive(f)) continue;
                if (ball != null && ball.holder >= 0 && fielders[ball.holder] == f && now < phaseUntil - 0.6) continue;
                var hs = pre ? standSpot(f) : spotOf(f.pos); double dx = hs[0] - f.x, dz = hs[1] - f.z, d = hypot(dx, dz);
                if (minD != 0 && d < minD) continue;
                if (d < 0.2) { f.mv = 0; if (pre) f.ry = f.pos == "C" ? 0 : Math.Atan2(-hs[0], -hs[1]); continue; }
                double st = Math.Min(d, (d > 25 ? 6.8 : d > 6 ? 5 : 3.2) * dt);
                f.x += dx / d * st; f.z += dz / d * st; f.ry = Math.Atan2(dx, dz); f.mv = d > 25 ? 2 : 1;
            }
        }
        void keepInPark()
        {
            foreach (var f in fielders)
            {
                double r = hypot(f.x, f.z); if (r < 15) continue;
                double phi = Math.Atan2(f.x, f.z), lim = standR(phi) - 0.6;
                if (r > lim) { double k = lim / r; f.x *= k; f.z *= k; }
            }
        }
        void pause(double dur, string aft) { if (mode != "derby" && dur < 4) dur *= TEMPO; phase = "result"; phaseUntil = now + dur; after = aft; }
        void endPA(double dur) => pause(dur, outs >= 3 ? "half" : "next");

        void addRun(Runner r)
        {
            if (walkoff && mode == "game" && !(r != null && r.trot)) { woExtra++; return; }
            score[half]++;
            halfRuns++;
            if (play != null) play.runs++;
            int lead = score[half] - score[1 - half];
            if (half == 1 && inning >= innings && score[1] > score[0]) walkoff = true;
            ev("score", "half", half, "sc", score.ToArray(), "rid", r != null ? r.rid : 0, "name", r != null ? r.name : "", "lead", lead, "go", lead == 1 ? 1 : 0, "tie", lead == 0 ? 1 : 0, "walkoff", walkoff ? 1 : 0);
        }

        // ───────── 기록 ─────────
        BatStat stat(Batter bat = null) => stat(bat ?? batter, true);
        BatStat stat(string id, string name) => stat(new Batter { id = id, name = name }, true);
        BatStat stat(Batter bat, bool _)
        {
            string key = bat.id ?? "cpu:" + batTeam + bat.name;
            if (!stats.TryGetValue(key, out var st))
            {
                Player p = bat.id != null && players.TryGetValue(bat.id, out var pp) ? pp : null;
                st = new BatStat { id = bat.id, name = bat.name, team = p != null ? p.team : batTeam };
                stats[key] = st;
            }
            return st;
        }
        string cpuName(string team, int slot) { var b = Clubs.batterOf(clubIdx(team), slot); return b != null ? b.Value.name : $"CPU {slot}번"; }
        public string pitcherName()
        {
            var pc = pitcherCtrl(); if (isLive(pc)) return players[pc].name;
            int ti = half == 0 ? 1 : 0, c = set.clubs != null ? set.clubs[ti] : ti;
            if (_spSeed == null) _spSeed = (int)(Rnd.Value() * 1e4);
            return Clubs.starterOf(c, _spSeed.Value + c) ?? $"{set.teams[ti]} 투수";
        }
        PStat pstat(string key, string name, string team)
        {
            if (!pstats.TryGetValue(key, out var p)) { p = new PStat { id = key.StartsWith("cpu") ? null : key, name = name, team = team }; pstats[key] = p; }
            return p;
        }
        (int k, int bb, int hr) sumStats() { int k = 0, bb = 0, hr = 0; foreach (var t in stats.Values) { k += t.k; bb += t.bb; hr += t.hr; } return (k, bb, hr); }
        void openPA()
        {
            if (mode != "game" || fielders.Count == 0) { pa0 = null; return; }
            var t = sumStats();
            pa0 = new PA0 { key = pitcherKey(), name = pitcherName(), team = fieldTeam, half = half, inn = inning, outs = outs, runs = score[half], hits = hits[half], k = t.k, bb = t.bb, hr = t.hr };
        }
        void closePA()
        {
            var a = pa0; if (a == null) return; pa0 = null;
            if (a.half != half || a.inn != inning) return;
            var p = pstat(a.key, a.name, a.team); var t = sumStats();
            p.outs += Math.Max(0, outs - a.outs); p.r += Math.Max(0, score[half] - a.runs); p.h += Math.Max(0, hits[half] - a.hits);
            p.k += Math.Max(0, t.k - a.k); p.bb += Math.Max(0, t.bb - a.bb); p.hr += Math.Max(0, t.hr - a.hr); if (!a.noBF) p.bf++;
        }
        public (string name, int outs, int r, int h, int k, int bb, int pc, string id) curPitcher()
        {
            var key = pitcherKey(); pstats.TryGetValue(key, out var p); stam.TryGetValue(key, out var st);
            return (pitcherName(), p?.outs ?? 0, p?.r ?? 0, p?.h ?? 0, p?.k ?? 0, p?.bb ?? 0, st?.pc ?? 0, isLive(pitcherCtrl()) ? pitcherCtrl() : null);
        }
        public Dictionary<string, Dictionary<string, int>> careerSummary()
        {
            var o = new Dictionary<string, Dictionary<string, int>>();
            Dictionary<string, int> Get(string n) { if (!o.TryGetValue(n, out var d)) { d = new Dictionary<string, int> { { "g", 1 } }; o[n] = d; } return d; }
            foreach (var t in stats.Values) if (t.id != null) { var d = Get(t.name); d["pa"] = t.pa; d["h"] = t.h; d["hr"] = t.hr; d["rbi"] = t.rbi; d["k"] = t.k; d["bb"] = t.bb; d["sb"] = t.sb; d["max"] = (int)t.max; }
            foreach (var p in pstats.Values) if (p.id != null) { var d = Get(p.name); d["outs"] = p.outs; d["r"] = p.r; d["ph"] = p.h; d["pk"] = p.k; d["pbb"] = p.bb; }
            if (winner != null) foreach (var pl in players.Values) if (pl.team == winner && o.ContainsKey(pl.name)) o[pl.name]["w"] = 1;
            return o;
        }
        public List<BatStat> statList() => stats.Values.OrderByDescending(a => a.hr).ThenByDescending(a => a.max).ThenByDescending(a => a.h).ThenByDescending(a => a.rbi).ToList();

        // ───────── 홈런 더비 ─────────
        void startDerby()
        {
            var order = players.Values.Where(p => p.team != "spec").OrderBy(p => p.order).ToList();
            dy = new Derby { order = order.Select(p => new DyEntry { id = p.id, name = p.name }).ToList(), idx = 0, outs = 0, n = set.practice ? 9999 : set.derbyOuts, pr = set.practice, sw = 0, xh = 0 };
            ppick = "MIX";
            inning = 1; half = 0; outs = 0; runners = new List<Runner>();
            fielders = new[] { "P", "C" }.Select(pos => mkFielder(pos, null)).ToList();
            if (dy.order.Count == 0) { gameOver(); return; }
            derbyBatter();
            say(set.practice ? "타격 연습 · 1~6 구종 선택, 0 = 섞어서" : $"홈런 더비 · {batter.name} 타석");
            pause(2.4, "pitch");
        }
        void derbyBatter()
        {
            var cur = dy.order[dy.idx];
            batter = new Batter { id = cur.id, name = cur.name }; // 웹과 같게 h 없음 → 우타(1)
            balls = 0; strikes = 0; dy.outs = 0; buntStance = false;
        }
        double xba(int evk, int la)
        {
            int e = evk < 120 ? 0 : evk < 140 ? 1 : evk < 155 ? 2 : 3;
            var T = la < 10 ? new[] { 0.12, 0.22, 0.38, 0.55 } : la < 25 ? new[] { 0.42, 0.6, 0.72, 0.82 } : la < 35 ? new[] { 0.08, 0.15, 0.4, 0.78 } : la < 50 ? new[] { 0.02, 0.05, 0.12, 0.35 } : new[] { 0.01, 0.01, 0.02, 0.03 };
            return T[e];
        }
        void derbyOut(string reason)
        {
            var d = dy; var cur = d.order[d.idx];
            if (d.pr)
            {
                if (ball != null) ball.ghost = true;
                play = null;
                var lh = lastHit;
                if (lh != null && pitch != null && lh.Value.id == pitch.id && !reason.Contains("헛스윙") && !reason.Contains("파울"))
                {
                    double x = xba(lh.Value.ev, lh.Value.la); d.sw++; d.xh += x;
                    int la = lh.Value.la; string kind = la < 10 ? "땅볼" : la < 25 ? "라인드라이브" : la < 50 ? "플라이" : "팝업";
                    if (System.Text.RegularExpressions.Regex.IsMatch(reason, @"^\d+m$")) reason = la < 10 ? $"{kind} {lh.Value.ev}km/h" : $"{kind} {reason}";
                    say($"{reason} · 예상 타율 {x.ToString("0.000").Substring(1)} {(x >= 0.6 ? "안타성!" : x >= 0.35 ? "반반" : "아웃성")}", false);
                }
                else say(reason, false);
                pause(1.4, "pitch"); return;
            }
            d.outs++;
            if (ball != null) ball.ghost = true;
            play = null;
            if (d.outs >= d.n) { cur.done = true; say($"{reason} · {cur.name} 종료 (홈런 {cur.hr}개)"); pause(2.4, "derbyNext"); }
            else { say($"{reason} · 아웃 {d.outs}/{d.n}", false); pause(1.6, "pitch"); }
        }
        void derbyHR(double dist)
        {
            var cur = dy.order[dy.idx];
            cur.hr++; cur.max = Math.Max(cur.max, dist);
            var st = stat(); st.hr++; st.h++; st.max = Math.Max(st.max, dist);
            ball.ghost = true;
            play = null;
            if (dy.pr) { dy.sw++; dy.xh += 1; }
            say($"홈런! {dist}m");
            hrEv = new SimpleEv { id = ++seq, dist = dist, name = batter.name };
            ev("hr", "dist", dist, "n", 1, "walkoff", 0, "name", batter.name, "bid", batter.id, "derby", 1, "ev", ball.ev);
            pause(3.2, "pitch");
        }
        void derbyNext()
        {
            var d = dy;
            d.idx++;
            while (d.idx < d.order.Count && !isLive(d.order[d.idx].id)) { d.order[d.idx].done = true; d.idx++; }
            if (d.idx >= d.order.Count) { gameOver(); return; }
            derbyBatter();
            say($"{batter.name} 타석");
            pause(2.2, "pitch");
        }
        void derbyLive(double dt)
        {
            var b = ball;
            var e = integrate(b, dt);
            double r = hypot(b.x, b.z), phi = Math.Atan2(b.x, b.z);
            if ((e.over || e.pole) && !b.bounced) { derbyHR(carry(b)); return; }
            if (e.wall) { derbyOut($"펜스 직격 {JsRound(r)}m"); return; }
            if (e.landed && !b.bounced)
            {
                b.bounced = true;
                if (Math.Abs(phi) > FOUL) { derbyOut("파울"); return; }
                derbyOut($"{JsRound(r)}m"); return;
            }
            if (now - play.t0 > 10) derbyOut("아웃");
        }
    }
}
