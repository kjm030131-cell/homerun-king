// Game.Play.cs — sim.js Game: 인플레이 시작·입력(이동/송구/주루)·포구·파울·홈런·아웃·플레이 종료·틱·견제·이닝/경기 종료 (1:1 이식)
using System;
using System.Collections.Generic;
using System.Linq;
using static HomerunKing.Sim.S;

namespace HomerunKing.Sim
{
    public partial class Game
    {
        void startPlay()
        {
            phase = "live";
            play = new Play { t0 = now, runs = 0, settleSince = -1, holderSince = 0, nextAI = 0, nextRole = 0, traj = null, chaser = -1, result = null, kind = "bip", outs = 0 };
            if (mode == "derby") { say($"타구 속도 {ball.ev}km/h", false); return; }
            stat().pa++;
            var on = new bool[5];
            foreach (var r in runners) if (!r.@out && !r.scored) on[r.start] = true;
            foreach (var r in runners)
            {
                int bs = r.steal ? r.start : r.target;
                r.start = bs; r.mustReturn = false; r.manual = 0;
                r.forced = bs == 1 || (bs == 2 && on[1]) || (bs == 3 && on[1] && on[2]);
                if (r.forced || r.steal) r.target = Math.Max(r.target, bs + 1);
                if (ball.bunt && !r.steal) r.b = Math.Min(r.target, r.b + 0.1);
                else if (!r.steal && r.b == bs && bs < 4)
                {
                    r.b = bs + (bs == 2 ? 0.14 : bs == 1 ? 0.09 : 0.05);
                    r.v = RUN_TOP / BASE_D * (r.forced ? 0.45 : 0.25); r.rdir = 1;
                }
                r.steal = false;
            }
            runners.Add(mkRunner(0, true));
            say(ball.bunt ? "번트!" : $"타구 속도 {ball.ev}km/h", false);
        }
        void startStealPlay(string aft)
        {
            int c = fielders.FindIndex(f => f.pos == "C");
            var cf = fielders[c];
            ball = new Ball { x = cf.x, y = 1.2, z = cf.z, state = "held", batted = false, bounced = true, touched = true, fair = true, holder = c, thrower = -1, throwAt = 0 };
            phase = "live";
            play = new Play { t0 = now, runs = 0, settleSince = -1, holderSince = now, nextAI = Math.Max(now + 0.05, (pitch != null ? pitch.arrive : now) + rand(0.62, 1.0)), nextRole = 0, chaser = -1, kind = "steal", after = aft, outs = 0 };
            foreach (var r in runners) { r.mustReturn = false; r.forced = false; r.manual = now + 99; r.sbTry = r.steal; }
        }

        public List<Runner> alive() => runners.Where(r => !r.@out && !r.scored).ToList();

        void onSteal(string id)
        {
            if (!players.TryGetValue(id, out var p) || p.team != batTeam || mode != "game") return;
            if (!(phase == "pitch" || (phase == "pitching" && now < pitch.t0 - 0.2))) { if (phase == "pitching") sendTo(id, new { t = "toast", text = "도루는 투수가 공 놓기 전에 눌러야 해" }); return; }
            var occ = new HashSet<double>(runners.Select(r => r.b));
            bool any = false;
            foreach (var r in runners.OrderByDescending(a => a.b).ToList())
            {
                if (r.b >= 3 || occ.Contains(r.b + 1) && !(runners.FirstOrDefault(o => o.b == r.b + 1)?.steal ?? false)) continue;
                r.steal = true; any = true;
                ev("steal", "rid", r.rid, "from", r.b, "to", r.b + 1);
                if (phase == "pitching") { r.target = (int)r.b + 1; r.stealT = pitch.t0 - 0.95; }
            }
            if (any) say("도루 시도!", false);
            else sendTo(id, new { t = "toast", text = runners.Any(r => !r.@out && r.b >= 1 && r.b <= 3) ? "앞 베이스가 막혀 있어 도루할 수 없어" : "도루할 주자가 없어" });
        }

        public int ctrlFielder(string id) => fielders.FindIndex(x => x.ctrl == id);
        void onMove(string id, Msg m)
        {
            int i = ctrlFielder(id); if (i < 0) return; var f = fielders[i];
            bool pre = phase == "pitch" || (phase == "pitching" && now < pitch.t0);
            if (phase != "live" && !(pre && f.pos != "P" && f.pos != "C")) return;
            if (now - f.dv < 1.2) return;
            if (play != null && play.windup != null && play.windup.i == i) { f.act = now; return; }
            if (play != null && play.autoRun != null && play.autoRun.i == i && now < play.autoRun.until) { f.act = now; return; }
            double x = m.x, z = m.z;
            if (!isFinite(x) || !isFinite(z)) return;
            double el = Math.Max(0.02, now - (f.lastMvT != 0 ? f.lastMvT : now - 0.1));
            double d = dist2(f.x, f.z, x, z), maxd = SPRINT_SPEED * el * 1.6 + 0.6;
            double k = d > maxd ? maxd / d : 1;
            f.mv = d / el > 0.5 ? (d / el > FIELD_SPEED + 0.5 ? 2 : 1) : 0;
            f.x = clamp(f.x + (x - f.x) * k, -135, 135); f.z = clamp(f.z + (z - f.z) * k, -20, 135);
            f.ry = m.ry;
            f.act = now; f.lastMvT = now;
            f.mc = m.c > 0 ? JsRound(m.c) : 0;
            if (pre) { f.x = clamp(f.x, -60, 60); f.z = clamp(f.z, 8, 110); f.shift = new[] { f.x, f.z }; }
        }
        void onJump(string id)
        {
            int i = ctrlFielder(id); if (i < 0) return; var f = fielders[i];
            if (phase == "live" && now - f.jt > 0.9 && now - f.dv > 1.2) { f.jt = now; f.act = now; }
        }
        void onDive(string id, Msg m)
        {
            int i = ctrlFielder(id); if (i < 0) return; var f = fielders[i];
            if (phase != "live" || now - f.dv < 1.4 || (ball != null && ball.holder >= 0 && fielders[ball.holder] == f)) return;
            double l = hypot(m.dx, m.dz); if (l == 0) l = 1;
            startDive(f, m.dx / l, m.dz / l);
            f.act = now;
        }
        void startDive(Fielder f, double dx, double dz) { f.dv = now; f.dvx = dx; f.dvz = dz; f.ry = Math.Atan2(dx, dz); double l = hypot(dx, dz); if (l == 0) l = 1; ev("dive", "i", fielders.IndexOf(f), "pos", f.pos, "dx", r2(dx / l), "dz", r2(dz / l), "human", f.ctrl != null && isHum(f.ctrl) ? 1 : 0); }
        void slide(Runner r, int bs) { r.slide = now; ev("slide", "rid", r.rid, "base", bs, "back", bs <= r.b ? 1 : 0); }

        bool throwRelay(int i, int k, double pw = 0.5)
        {
            var f = fielders[i];
            if (i < 6 || k < 2) return false;
            var rp = relayPlan(f.x, f.z, k);
            if (rp == null || rp.ci == i) return false;
            var c = fielders[rp.ci];
            if (dist2(c.x, c.z, rp.x, rp.z) > 7) return false;
            play.relay = new Relay { ci = rp.ci, k = k, at = now };
            throwTo(i, c.x, c.z, pw);
            if (alive().Any(r => r.target == k && r.b < k && !r.trot)) say("중계 플레이!", false);
            return true;
        }
        static double pOr(double v, double d) => isFinite(v) && v != 0 ? v : d; // Number(m.p) || d
        void onThrow(string id, Msg m)
        {
            if (phase != "live" || ball == null || ball.holder < 0) return;
            int i = ball.holder; var f = fielders[i];
            if (f.ctrl != id) return;
            int k = (int)clamp(m.@base, 0, 5);
            if (now - play.holderSince < 0.2) { play.queuedThrow = new QueuedThrow { i = i, k = k, p = clamp(pOr(m.p, 0.4), 0, 1), at = play.holderSince + 0.2 }; f.act = now; return; }
            f.act = now;
            if (k == 5)
            {
                int tk = relayTarget();
                if (throwRelay(i, tk, clamp(pOr(m.p, 0.5), 0, 1))) return;
                var bp = BASES[tk % 4]; throwTo(i, bp[0], bp[1], clamp(pOr(m.p, 0.5), 0, 1)); return;
            }
            var pt = k == 0 ? MOUND : BASES[k % 4];
            if (k >= 1 && k <= 4 && smartThrow(i, k, clamp(pOr(m.p, 0.4), 0, 1))) return;
            if (dist2(f.x, f.z, pt[0], pt[1]) < 2.5) return;
            throwTo(i, pt[0], pt[1], clamp(pOr(m.p, 0.4), 0, 1));
        }
        int coverFor(int q, int i, int[] cov, double[] bp)
        {
            int ci = cov[q] >= 0 && cov[q] != i ? cov[q] : -1;
            if (ci < 0) { double bd = 1e9; for (int j = 0; j < fielders.Count; j++) { if (j == i) continue; var g = fielders[j]; double d = dist2(g.x, g.z, bp[0], bp[1]); if (d < bd) { bd = d; ci = j; } } }
            return ci;
        }
        bool smartThrow(int i, int k, double pw)
        {
            var P = play; var f = fielders[i]; var bp = BASES[k % 4];
            double dSelf = dist2(f.x, f.z, bp[0], bp[1]);
            var cov = P.roles != null ? P.roles.cov : coverMap(-1);
            int ci = coverFor(k, i, cov, bp);
            var c = ci >= 0 ? fielders[ci] : null; double dC = c != null ? dist2(c.x, c.z, bp[0], bp[1]) : 1e9;
            double tC = dC < 1.2 ? 0 : dC / SPRINT_SPEED + 0.15;
            if (dSelf < 7 && dSelf / SPRINT_SPEED <= tC + 0.1) { P.autoRun = new TimedGoal { i = i, x = bp[0], z = bp[1], until = now + 2.5 }; return true; }
            if (c == null || tC < 0.05) return false;
            double w0 = 0.45, T = throwT(dSelf) / (0.9 + 0.32 * pw);
            P.hurry = new TimedGoal { i = ci, x = bp[0], z = bp[1], until = now + tC + 1.5 };
            double lag = tC - (w0 + T);
            if (lag > 0.05) P.leadDelay = Math.Min(0.9, lag);
            return false;
        }

        void onRunCmd(string id, Msg m)
        {
            if (phase != "live" || !players.TryGetValue(id, out var p) || p.team != batTeam || (play != null && play.kind == "pick")) return;
            var al = (m.go ? alive().Where(r => !r.trot).OrderByDescending(r => r.b) : alive().Where(r => !r.trot).OrderBy(r => r.b)).ToList();
            bool taken(int k, Runner r) => al.Any(o => o != r && (o.target == k || (o.b == k && o.target == k)));
            foreach (var r in al)
            {
                if (m.go)
                {
                    if (r.mustReturn || r.target >= 4) continue;
                    int k = r.b == r.target ? r.target + 1 : r.target < r.b ? (int)Math.Ceiling(r.b) : -1;
                    if (k < 0 || (k < 4 && taken(k, r)) || al.Any(o => o != r && o.b > r.b && o.b < k && o.target <= o.b)) continue;
                    r.target = k; r.manual = now + 1.5;
                }
                else if (!r.forced && r.b < r.target && r.b > Math.Floor(r.b))
                {
                    int k = (int)Math.Floor(r.b);
                    if ((k < 1 && r.batter) || (k >= 1 && taken(k, r))) continue;
                    r.target = k; r.manual = now + 1.5;
                }
            }
        }
        void onSlideCmd(string id)
        {
            if (phase != "live" || !players.TryGetValue(id, out var p) || p.team != batTeam) return;
            bool any = false;
            foreach (var r in alive())
            {
                if (r.b == r.target || r.slide != 0) continue;
                int dir = r.target > r.b ? 1 : -1, nb = dir > 0 ? (int)Math.Ceiling(r.b) : (int)Math.Floor(r.b);
                if (nb >= 1 && Math.Abs(nb - r.b) * BASE_D < 4.5) { slide(r, nb); any = true; }
            }
            if (any) sendTo(id, new { t = "toast", text = "슬라이딩!" });
        }
        void throwTo(int i, double x, double z, double pw = 0.4)
        {
            var P = play; var f = fielders[i];
            if (P == null || ball.holder != i) return;
            if (P.windup != null && P.windup.i == i) { P.leadDelay = 0; return; }
            double bse = f.pos == "C" ? 0.4 : f.pos == "P" ? 0.42 : i >= 6 ? 0.64 : 0.42;
            double quick = P.kind == "pick" ? 0.5 : 1;
            double transfer = P.kind == "pick" ? 0 : Math.Max(0, 0.16 - (now - P.holderSince));
            double w = r2((bse * quick + transfer) * (1.04 - 0.1 * pw) + P.leadDelay); P.leadDelay = 0;
            P.windup = new Windup { i = i, x = x, z = z, pw = pw, at = now + w, relay = P.relay != null && P.relay.at == now ? P.relay : null };
            if (P.hurry == null || now >= P.hurry.until) for (int q = 1; q <= 4; q++)
            {
                var bp = BASES[q % 4]; if (dist2(x, z, bp[0], bp[1]) > 3) continue;
                bool occ = false; for (int j = 0; j < fielders.Count; j++) if (j != i && dist2(fielders[j].x, fielders[j].z, bp[0], bp[1]) < 1.5) { occ = true; break; }
                if (occ) break;
                var cov = P.roles != null ? P.roles.cov : coverMap(-1);
                int ci = coverFor(q, i, cov, bp);
                if (ci >= 0) P.hurry = new TimedGoal { i = ci, x = bp[0], z = bp[1], until = now + w + 3 };
                break;
            }
            f.mv = 0; f.v = 0; f.ry = Math.Atan2(x - f.x, z - f.z);
            throwEv = new SimpleEv { id = ++seq, i = i, w = w };
        }
        void releaseThrow(int i, double x, double z, double pw = 0.4)
        {
            var b = ball; var f = fielders[i];
            double d0 = Math.Max(1, dist2(f.x, f.z, x, z));
            double ek = 0.75 + 1.4 * pw * pw;
            double eD = 0.25 + d0 * 0.006 + Math.Max(0, d0 - 50) * 0.025;
            double ox = gauss() * eD * ek, oz = gauss() * eD * ek;
            if (Rnd.Value() < D.err * 0.6) { double a = Rnd.Value() * Math.PI * 2, mm = rand(3, 6); ox = Math.Cos(a) * mm; oz = Math.Sin(a) * mm; }
            x += ox; z += oz;
            double d = Math.Max(1, dist2(f.x, f.z, x, z));
            double T = throwT(d) / (f.pos == "C" ? 1.25 : 1) / (0.9 + 0.32 * pw);
            b.x = f.x; b.z = f.z; b.y = 1.8;
            b.vx = (x - f.x) / T; b.vz = (z - f.z) / T;
            b.vy = (1.3 - 1.8 + 0.5 * G * T * T) / T;
            b.sx = b.sy = b.sz = 0;
            aimThrow(b, x, z, T);
            b.state = "thrown"; b.batted = false; b.holder = -1; b.thrower = i; b.throwAt = now; b.tx = x; b.tz = z;
            play.traj = null; play.nextRole = 0;
            int bs = -1; for (int k = 0; k < 4; k++) if (dist2(x, z, BASES[k][0], BASES[k][1]) < 6) bs = k == 0 ? 4 : k;
            ev("throw", "i", i, "pos", f.pos, "from", new[] { r2(f.x), r2(f.z) }, "to", new[] { r2(x), r2(z) }, "base", bs, "T", r2(T), "pw", r2(pw), "relay", play.relayRel ? 1 : 0, "pick", play.kind == "pick" ? 1 : 0);
        }

        bool reach(Fielder f, Ball b)
        {
            double t = now;
            double h = 1.25, maxY = 2.45;
            double ja = t - f.jt;
            if (ja > 0.06 && ja < 0.6) maxY = 2.45 + 1.0 * Math.Sin(Math.PI * clamp((ja - 0.06) / 0.54, 0, 1));
            double da = t - f.dv;
            if (da > 0.05 && da < 0.55) { h = 1.85; maxY = 1.3; }
            else if (da >= 0.55 && da < 1.2) return false;
            if (t - f.fum < 0.5) return false;
            if (b.batted && play != null && !(f.ctrl != null && isHum(f.ctrl)) && !(da > 0.05 && da < 0.55))
            {
                double sp = hypot(b.vx, b.vz);
                h = (!b.bounced ? 1.12 * clamp(1.2 - (sp - 15) / 22, 0.5, 1) : 1.42) * R.cpuReach;
            }
            if (b.batted && play != null)
            {
                double el = t - play.t0;
                if (el < 0.22) h = Math.Min(h, 0.45);
                else if (el < 0.5) h = Math.Min(h, f.pos == "P" ? 0.5 : 0.85);
            }
            if (b.batted && f.ctrl != null && isHum(f.ctrl)) h *= R.humanReach != 0 ? R.humanReach : 1;
            if (b.state == "thrown") { h = Math.Max(h, 1.4); maxY = Math.Max(maxY, 2.7); }
            return b.y < maxY && dist2(f.x, f.z, b.x, b.z) < h;
        }

        void catchBall(int i)
        {
            var b = ball; var f = fielders[i];
            bool wasFly = b.batted && !b.bounced && !b.touched && b.state == "air";
            double sp = hypot(b.vx, b.vy, b.vz);
            bool diving = now - f.dv < 0.6;
            double pErr = D.err * (b.state == "thrown" ? 0.5 : sp > 28 ? 1.6 : 0.6);
            if (diving) pErr = 0.08;
            if (b.state != "thrown" && Rnd.Value() < pErr)
            {
                f.fum = now;
                b.vx = -b.vx * rand(0.1, 0.3) + gauss() * 2; b.vz = -b.vz * rand(0.1, 0.3) + gauss() * 2; b.vy = Math.Abs(b.vy) * 0.2 + 1;
                b.sx = b.sy = b.sz = 0;
                b.touched = true; b.state = "ground"; b.bounced = true;
                if (b.batted && b.fair == null) { double ph = Math.Atan2(b.x, b.z); if (Math.Abs(ph) <= FOUL) b.fair = true; }
                play.err = true;
                errs[half == 0 ? 1 : 0]++;
                ev("error", "i", i, "pos", f.pos, "kind", "field", "dive", diving ? 1 : 0);
                say(diving ? "다이빙! 공이 빠졌다" : $"{POS_KO[f.pos]} 실책!", !diving);
                play.traj = null;
                return;
            }
            if (b.state == "thrown" && Rnd.Value() < D.err * 0.4)
            {
                f.fum = now;
                b.vx *= -0.15; b.vz *= -0.15; b.vy = 1.5; b.state = "ground";
                errs[half == 0 ? 1 : 0]++; play.err = true;
                ev("error", "i", i, "pos", f.pos, "kind", "catch");
                say("포구 실책!", false);
                return;
            }
            bool fromThrow = b.state == "thrown";
            b.holder = i; b.state = "held"; b.vx = b.vy = b.vz = 0; b.sx = b.sy = b.sz = 0;
            play.holderSince = now;
            play.holderGoal = null;
            play.nextAI = now + (fromThrow ? rand(0.12, 0.3) : D.react * 0.4 + rand(0.15, 0.35));
            f.v = 0;
            catchEv = new SimpleEv { id = ++seq, i = i, dive = diving, jump = now - f.jt < 0.7 };
            {
                double fr = hypot(b.x, b.z), fp = Math.Atan2(b.x, b.z);
                ev("catch", "pitch", 0, "kmh", b.ev, "i", i, "pos", f.pos, "fly", wasFly ? 1 : 0, "dive", diving ? 1 : 0, "jump", catchEv.jump ? 1 : 0, "thrown", fromThrow ? 1 : 0,
                    "robbed", wasFly && Math.Abs(fp) <= FOUL && fr > fenceR(fp) - 1.5 && b.y > WALL_H - 0.3 ? 1 : 0, "x", r2(b.x), "y", r2(b.y), "z", r2(b.z), "human", f.ctrl != null && isHum(f.ctrl) ? 1 : 0);
            }
            if (wasFly && (diving || catchEv.jump)) play.highlight = true;
            if (b.batted && b.fair == null && !wasFly)
            {
                double ph = Math.Atan2(b.x, b.z);
                if (Math.Abs(ph) > FOUL) { b.touched = true; foulBall(); return; }
                b.fair = true;
            }
            b.touched = true;
            if (wasFly)
            {
                var br = runners.FirstOrDefault(r => r.batter && !r.@out);
                if (br != null) { br.@out = true; outs++; ev("out", "kind", "fly", "call", "out", "k", 0, "x", r2(b.x), "z", r2(b.z), "rid", br.rid, "i", i, "pos", f.pos, "outs", outs, "name", br.name); }
                double r0 = hypot(b.x, b.z), phi = Math.Atan2(b.x, b.z);
                bool robbed = Math.Abs(phi) <= FOUL && r0 > fenceR(phi) - 1.5 && b.y > WALL_H - 0.3;
                say(robbed ? "홈런 강탈!!" : diving ? "다이빙 캐치!" : $"{POS_KO[f.pos]} {(b.vy > -8 && hypot(b.x, b.z) < 40 && b.ev > 120 ? "직선타" : "플라이")} 아웃");
                play.result = "fly";
                b.fair = true;
                if (outs >= 3) voidRuns();
                foreach (var rr in alive())
                    if (rr.b != rr.start || rr.target != rr.start) { rr.target = rr.start; rr.mustReturn = rr.b != rr.start; rr.forced = false; }
                if (outs >= 3) endPlay();
            }
        }

        void foulBall()
        {
            if (play != null && play.runs > 0) { score[half] -= play.runs; halfRuns -= play.runs; walkoff = false; woExtra = 0; ev("scoreVoid", "half", half, "runs", play.runs, "sc", score.ToArray(), "foul", 1); play.runs = 0; }
            if (mode == "game") stat().pa--;
            ev("foul", "pid", pitch != null ? pitch.id : 0, "kind", ball != null && ball.bunt ? "bunt" : "ball", "s", Math.Min(2, strikes + 1), "x", ball != null ? r2(ball.x) : 0, "z", ball != null ? r2(ball.z) : 0);
            say(ball != null && ball.bunt ? "번트 파울" : "파울", false);
            var now0 = runners.ToDictionary(r => r.rid, r => r);
            double far = 0;
            var back = runnersBefore.Select(r =>
            {
                now0.TryGetValue(r.rid, out var cur); double st = r.start;
                double bb = cur != null && !cur.@out && !cur.scored ? Math.Max(st, Math.Min(st + 1, cur.b)) : st;
                far = Math.Max(far, (bb - st) * BASE_D);
                var c = r.Clone(); c.steal = false; c.slide = 0; c.b = bb > st + 0.01 ? bb : st; c.target = (int)st; c.foulRet = bb > st + 0.01; return c;
            }).ToList();
            var bat = runners.FirstOrDefault(r => r.batter && !r.@out);
            if (bat != null && bat.b > 0.02) { var c = bat.Clone(); c.b = Math.Min(1, bat.b); c.target = 0; c.foulRet = true; c.ghostBack = true; c.steal = false; c.slide = 0; back.Add(c); far = Math.Max(far, Math.Min(1, bat.b) * BASE_D); }
            runners = back;
            foulBackDur = far;
            if (strikes < 2) strikes++;
            else if (ball != null && ball.bunt)
            {
                ball.ghost = true; play = null; strikes = 3; outs++;
                ev("strikeCall", "pid", pitch != null ? pitch.id : 0, "swinging", 1, "looking", 0, "b", balls, "s", 3, "k", 1, "bunt", 1);
                ev("out", "kind", "k", "call", "out", "k", 0, "x", 0, "z", 0, "bunt", 1, "outs", outs, "bid", batter.id, "name", batter.name);
                var bs = stat(); bs.k++; bs.pa++; stamina().k++; say("스리번트 파울 · 삼진"); endPA(1.8); return;
            }
            ball.ghost = true;
            play = null;
            pause(Math.Min(3.6, Math.Max(1.4, foulBackDur / 6.2 + 0.5)), "pitch");
        }

        void homeRun()
        {
            double dist = carry(ball);
            ball.ghost = true;
            hits[half]++;
            var st = stat(); st.hr++; st.h++; st.max = Math.Max(st.max, dist);
            var al = alive();
            int n = al.Count;
            var sc0 = score.ToArray();
            int wo = half == 1 && inning >= innings && score[1] + n > score[0] ? 1 : 0;
            ev("hr", "dist", dist, "n", n, "walkoff", wo, "name", batter.name, "bid", batter.id, "ev", ball.ev, "la", lastHit != null ? lastHit.Value.la : 0, "x", r2(ball.x), "z", r2(ball.z), "before", sc0);
            double arrive = 0;
            foreach (var r in al) { r.trot = true; r.target = 4; r.manual = 0; r.tv = clamp((4 - r.b) * BASE_D / HR_ARRIVE, 5.2, 9.2); arrive = Math.Max(arrive, (4 - r.b) * BASE_D / r.tv); addRun(r); }
            st.rbi += n;
            say($"{(n >= 4 ? "만루 홈런!!!" : n > 1 ? $"{n}점 홈런!" : "솔로 홈런!")} {dist}m");
            hrEv = new SimpleEv { id = ++seq, dist = dist, name = batter.name, n = n };
            foreach (var r in runners) { r.batter = false; r.overrun = false; }
            play = null;
            pause(clamp(arrive + HR_GREET, 8, 11.2), outs >= 3 ? "half" : "next");
        }

        void call(bool o, int k, double x, double z) { callEv = new SimpleEv { id = ++seq, @out = o, k = k, x = r2(x), z = r2(z) }; }
        void outRunner(Runner r, string kind)
        {
            { var xz = kind == "force" ? BASES[r.target % 4] : runnerXZ(r.b); call(true, r.target, xz[0], xz[1]); }
            r.@out = true;
            outs++;
            play.outs++;
            if (play.kind == "bip" && !r.mustReturn) { int s0 = r.batter ? 0 : r.start; foreach (var o in runners) if (o != r && !o.@out && !o.scored && o.forced && !o.batter && o.start > s0) o.forced = false; }
            {
                int h = ball != null ? ball.holder : -1; var hf = h >= 0 && h < fielders.Count ? fielders[h] : null; int bs = kind == "force" ? r.target : (int)JsRound(r.b);
                string k2 = play.kind == "pick" ? "pick" : play.kind == "steal" ? "cs" : kind;
                if (kind == "tag") ev("tag", "i", h, "pos", hf != null ? hf.pos : "", "rid", r.rid, "base", bs);
                var c = kind == "force" ? BASES[r.target % 4] : runnerXZ(r.b);
                ev("out", "kind", k2, "call", "out", "k", r.target, "x", r2(c[0]), "z", r2(c[1]), "rid", r.rid, "base", r.target, "i", h, "pos", hf != null ? hf.pos : "", "outs", outs, "dp", play.outs, "name", r.name);
            }
            string where = r.target >= 4 ? "홈" : $"{r.target}루";
            bool steal = play.kind == "steal";
            say(play.kind == "pick" ? $"견제사! {r.start}루 주자 아웃" : steal ? $"도루 저지! {where}에서 아웃" : kind == "force" ? $"{where} 포스아웃" : $"{where} 태그아웃", true);
            if (play.outs == 2) say("병살!");
            if (play.outs == 3) say("삼중살!!");
            if (outs >= 3)
            {
                if (kind == "force" || (r.batter && r.b < 1)) voidRuns();
                endPlay();
            }
        }
        void voidRuns()
        {
            var P = play; if (P == null || !(P.runs > 0)) return;
            score[half] -= P.runs; halfRuns -= P.runs; walkoff = false;
            ev("scoreVoid", "half", half, "runs", P.runs, "sc", score.ToArray());
            P.runs = 0;
            say("쓰리아웃 · 득점 무효");
        }
        void keepBatter() { if (mode == "game" && lineIdx != null) { lineIdx[batTeam] = Math.Max(0, lineIdx[batTeam] - 1); if (pa0 != null) pa0.noBF = true; } }
        void endPlay()
        {
            if (play == null) return;
            var P = play;
            if (P.kind == "pick")
            {
                foreach (var r in alive()) { r.b = r.start; r.target = (int)r.b; r.steal = false; r.mustReturn = false; }
                if (!msg.Contains("견제사")) { say("세이프! 귀루 성공", false); var b0 = BASES[P.pickBase % 4]; ev("safe", "call", "safe", "k", P.pickBase, "base", P.pickBase, "pick", 1, "x", r2(b0[0]), "z", r2(b0[1])); }
                play = null;
                if (ball != null && ball.state != "held") ball.ghost = true;
                if (outs >= 3) keepBatter();
                pause(1.3, outs >= 3 ? "half" : "pitch"); return;
            }
            if (P.kind == "steal")
            {
                foreach (var r in alive()) { if (r.b != Math.Floor(r.b)) r.target = (int)Math.Floor(r.b); r.b = r.target; }
                if (!(msg.Contains("저지") || msg.Contains("아웃")))
                {
                    say("도루 성공!");
                    { int k = 0; foreach (var r in alive()) if (r.sbTry) k = Math.Max(k, (int)r.b); var bp = BASES[k % 4]; ev("safe", "call", "safe", "steal", 1, "base", k, "k", k, "x", r2(bp[0]), "z", r2(bp[1])); }
                    foreach (var r in alive()) if (r.sbTry) { var st = stat(r.pid, r.name); st.sb++; }
                }
                play = null;
                if (ball != null && ball.state != "held") ball.ghost = true;
                if (outs >= 3 && P.after != "next") keepBatter();
                pause(1.8, outs >= 3 ? "half" : P.after); return;
            }
            var br = runners.FirstOrDefault(r => r.batter);
            if (br != null && !br.@out)
            {
                int reached = br.scored ? 4 : br.target;
                if (P.result != "fly" && !P.err && P.outs > 0)
                {
                    if (!(msg.Contains("아웃") || msg.Contains("병살") || msg.Contains("삼중살"))) say("야수 선택");
                }
                else if (P.result != "fly" && !P.err)
                {
                    hits[half]++;
                    stat().h++;
                    var names = new[] { "", "안타", "2루타", "3루타", "그라운드 홈런!" };
                    if (!(msg.Contains("아웃") || msg.Contains("실책")) || outs < 3) say(ball.bunt && reached == 1 ? "번트 안타!" : names[Math.Min(4, Math.Max(0, reached))] is string nm && nm.Length > 0 ? nm : "안타");
                    ev("hit", "bases", Math.Min(4, reached), "bunt", ball.bunt ? 1 : 0, "rbi", P.runs, "name", batter.name, "bid", batter.id);
                }
                else if (P.err && !msg.Contains("아웃")) say("실책으로 출루");
            }
            else if (br != null && br.@out && ball.bunt && P.runs == 0 && alive().Any(r => r.target > r.start)) say("희생번트 성공");
            stat().rbi += P.err ? 0 : Math.Max(0, P.runs);
            foreach (var r in runners) { r.batter = false; r.overrun = false; }
            foreach (var r in alive()) { if (outs >= 3) { r.target = Math.Min(4, Math.Max(1, (int)Math.Ceiling(r.b))); continue; } if (r.b != Math.Floor(r.b)) r.target = (int)Math.Floor(r.b); r.b = r.target; }
            play = null;
            if (ball != null && ball.state != "held") ball.ghost = true;
            ev("playEnd", "runs", P.runs, "outs", outs, "hl", P.highlight ? 1 : 0);
            endPA(P.highlight ? 4.6 : 2.0);
        }

        // ───────── 틱 ─────────
        public void tick(double dt)
        {
            now += dt;
            setWind(wind);
            if (set.mo == 3 && mode == "game" && phase == "pitch" && !humans(batTeam).Any(h => h.conn))
            {
                int r = new[] { 0, 0, 0, 0, 0, 0, 1, 1, 1, 2, 3 }[(int)Math.Floor(Rnd.Value() * 11)];
                score[half] += r; halfRuns = r;
                say(r != 0 ? $"상대 공격 {r}점" : "상대 공격 무득점", false);
                endHalf(); return;
            }
            if (pitchCatch != null && now >= pitchCatch.Value.at)
            {
                var pc = pitchCatch.Value; pitchCatch = null;
                var p = pitch;
                if (p != null && p.id == pc.pid && p.res != "hit" && !p.hbp) ev("catch", "pitch", 1, "i", 1, "pos", "C", "kmh", pc.kmh, "x", p.tx, "y", p.ty, "z", 0, "dive", 0, "fly", 0, "jump", 0, "thrown", 0, "robbed", 0, "human", 0);
            }
            if (phase != "lobby") foreach (var kv in players.ToList()) if (!kv.Value.conn && now - kv.Value.dcAt > 120) removePlayer(kv.Key);
            switch (phase)
            {
                case "pitch":
                    if (backUntil != 0 && mode != "derby")
                    {
                        if (fieldersHome()) backUntil = 0;
                        else if (now >= backUntil) { backUntil = 0; snapBattery(); }
                        else
                        {
                            walkBack(dt, true);
                            pitchReady = Math.Max(pitchReady, now + 0.1);
                            pitchDeadline = Math.Max(pitchDeadline, now + 1.2);
                        }
                    }
                    buntDefense(dt);
                    holdRunner(dt);
                    if (pendPitch != null && now >= pitchReady) { var q = pendPitch.Value; onPitch(q.id, q.m); if (phase != "pitch") break; }
                    if (now >= pitchDeadline - 0.5 && !pickTried && cpuPickoff()) break;
                    if (now >= pitchDeadline) aiPitch();
                    break;
                case "pitching":
                    {
                        var p = pitch;
                        if (mode != "derby" && now - pitchWalkT > 0.25) { pitchWalkT = now; pitchFar = !fieldersHome(); }
                        if (pitchFar) walkBack(dt, true, 3);
                        if (!p.rel && now >= p.t0) { p.rel = true; ev("release", "pid", p.id, "type", p.type, "kmh", p.kmh, "arr", r2(p.arrive), "T", p.T, "pf", p.pf ? 1 : 0); }
                        buntDefense(dt);
                        stealCover(dt);
                        foreach (var r in runners) if (r.steal && now >= r.stealT && r.b < r.target) { if (r.b == Math.Floor(r.b)) r.b += 0.09; r.b = Math.Min(r.target, r.b + RUN_SPEED / BASE_D * dt); }
                        if (aiSwing != null && !p.swung && now >= aiSwing.at)
                        {
                            var s = aiSwing; aiSwing = null;
                            resolveSwing(s.dt, s.ax, s.ay, s.mode);
                        }
                        else if (!p.swung && now >= p.arrive + swingGrace())
                        {
                            p.swung = true; p.res = "take";
                            lastPitch = (p.type, p.kmh, p.id);
                            if (mode == "derby") { say(dy != null && dy.pr ? (inZone(p.tx, p.ty) ? "스트라이크 (놓침)" : "볼 · 잘 참았어") : "패스", false); pause(dy != null && dy.pr ? 1.1 : 0.9, "pitch"); }
                            else if (p.hbp) hitByPitch();
                            else
                            {
                                bool wild = (p.ty < 0.22 || Math.Abs(p.tx) > 0.62) && runners.Any(r => !r.@out && !r.scored && !r.steal) && Rnd.Value() < 0.14;
                                var zn = zoneNow(); bool strike = inZoneOf(zn, p.tx, p.ty);
                                bool cl = umpCall(zn, p.tx, p.ty, strike);
                                bool chkSw = !cl && p.chk && Rnd.Value() < 0.4;
                                if (chkSw) cl = true;
                                string tm = cl ? batTeam : batTeam == "home" ? "away" : "home";
                                if (chkSw) say("체크스윙 — 스윙!", true);
                                bool can = !chkSw && R.abs != false && mode == "game" && !runners.Any(r => r.steal && !r.@out) && (chalLeft.TryGetValue(tm, out var cleft) ? cleft : 0) > 0 && chalBy(cl).Count > 0 && edgeOf(zn, p.tx, p.ty) < 0.12;
                                absEv = new Dictionary<string, object> { { "id", ++seq }, { "pid", p.id }, { "x", r2(p.tx) }, { "y", r2(p.ty) }, { "z", new[] { zn.x0, zn.x1, zn.y0, zn.y1 } }, { "s", strike ? 1 : 0 }, { "c", cl ? 1 : 0 }, { "abs", 0 } };
                                if (can)
                                {
                                    chal = new Chal { pid = p.id, call = cl, truth = strike, team = tm, x = r2(p.tx), y = r2(p.ty), z = new[] { zn.x0, zn.x1, zn.y0, zn.y1 }, until = now + 3.2, req = null };
                                    say(cl ? "스트라이크" : "볼", false);
                                    ev("chalOpen", "pid", p.id, "call", cl ? 1 : 0, "team", tm, "left", chalLeft[tm], "T", 3.2);
                                    pause(3.2, "chal");
                                }
                                else applyCall(cl);
                                if (wild && phase == "result" && after == "pitch") wildPitch();
                            }
                        }
                        break;
                    }
                case "live":
                    {
                        int n = Math.Max(1, (int)Math.Ceiling(dt / (1.0 / 120)));
                        for (int i = 0; i < n && phase == "live"; i++) liveStep(dt / n);
                        keepInPark();
                        break;
                    }
                case "result":
                    {
                        var b = ball;
                        if (b != null && b.ghost && b.state != "dead")
                        {
                            integrate(b, dt);
                            double r = hypot(b.x, b.z), phi = Math.Atan2(b.x, b.z);
                            if ((r > fenceR(phi) + 1 && b.y < 7) || (Math.Abs(phi) > FOUL && r * Math.Sin(Math.Abs(phi) - FOUL) > 22 && b.y < 4) || b.z < -18 || (b.vy == 0 && hypot(b.vx, b.vz) < 0.2)) b.state = "dead";
                        }
                        if (runners.Any(r => r.foulRet))
                        {
                            foreach (var r in runners) if (r.foulRet) { double v = 6.2 / BASE_D; r.b = Math.Max(r.target, r.b - v * dt); if (r.b <= r.target + 1e-4) { r.b = r.target; r.foulRet = false; } }
                            runners = runners.Where(r => !(r.ghostBack && !r.foulRet)).ToList();
                        }
                        foreach (var r in runners) if (r.trot && !r.scored) { r.b = Math.Min(4, r.b + (r.tv != 0 ? r.tv : TROT_SPEED) / BASE_D * dt); if (r.b >= 4) r.scored = true; }
                        walkBack(dt);
                        if (now >= phaseUntil) afterResult();
                        break;
                    }
            }
        }

        void holdRunner(double dt)
        {
            if (mode != "game" || !runners.Any(r => r.b == 1 && !r.@out)) return;
            var f = fielders.FirstOrDefault(x => x.pos == "1B");
            if (f == null || isHumanActive(f) || (f.shift != null && f.ctrl != null && isHum(f.ctrl))) return;
            double gx = -BASES[1][1] + 0.7, gz = BASES[1][1] + 0.6;
            double dx = gx - f.x, dz = gz - f.z, d = hypot(dx, dz);
            if (d > 0.15) { double st = Math.Min(d, FIELD_SPEED * 0.8 * dt); f.x += dx / d * st; f.z += dz / d * st; f.mv = d > 0.5 ? 1 : 0; }
            f.ry = Math.Atan2(MOUND[0] - f.x, MOUND[1] - f.z);
        }
        void onPick(string id, Msg m)
        {
            if (mode != "game" || phase != "pitch") { if (id != "cpu" && mode == "game" && phase == "pitching") sendTo(id, new { t = "toast", text = "견제는 투구 동작 들어가기 전에만 돼" }); return; }
            int pi = fielders.FindIndex(f => f.pos == "P");
            if (pi < 0 || (id != "cpu" && fielders[pi].ctrl != id)) return;
            int bs = m != null && m.@base != 0 ? (int)clamp(m.@base, 1, 3) : 0;
            bool occ(int k) => runners.Any(r => !r.@out && r.b == k);
            if (bs == 0) bs = occ(2) && !occ(3) ? 2 : occ(1) ? 1 : occ(2) ? 2 : occ(3) ? 3 : 0;
            if (bs == 0 || !occ(bs)) { if (id != "cpu") sendTo(id, new { t = "toast", text = "견제할 주자가 없어" }); return; }
            if (pickCount >= 3) { if (id != "cpu") sendTo(id, new { t = "toast", text = "견제는 타석당 3번까지" }); return; }
            pickCount++;
            var pf = fielders[pi];
            foreach (var r in runners)
            {
                if (r.@out || r.b >= 4 || r.b != Math.Floor(r.b)) continue;
                r.start = (int)r.b;
                double lead = r.steal ? 0.13 : r.pid != null ? 0.095 : 0.085;
                r.b = r.b + lead; r.target = r.start; r.mustReturn = true; r.forced = false; r.manual = now + 99;
                r.pickWait = now + (r.steal ? rand(0.15, 0.4) : r.pid != null ? rand(0.08, 0.42) : rand(0.08, 0.3)); r.steal = false;
            }
            ball = new Ball { x = pf.x, y = 1.5, z = pf.z, state = "held", batted = false, bounced = true, touched = true, fair = true, holder = pi, thrower = -1, throwAt = 0 };
            phase = "live";
            play = new Play { t0 = now, runs = 0, settleSince = -1, holderSince = now, nextAI = now + 99, nextRole = 0, chaser = -1, kind = "pick", after = "pitch", outs = 0, pickAt = now + 0.1, pickFrom = pi, pickBase = bs };
            say($"{bs}루 견제!", false);
            ev("pick", "base", bs, "cpu", id == "cpu" ? 1 : 0);
        }
        bool cpuPickoff()
        {
            pickTried = true;
            if (mode != "game" || isLive(pitcherCtrl())) return false;
            var r = runners.FirstOrDefault(q => !q.@out && (q.b == 1 || q.b == 2));
            if (r == null) return false;
            double p = r.steal ? 0.6 : r.pid != null ? 0.07 : 0.035;
            if (Rnd.Value() >= p) return false;
            onPick("cpu", new Msg { @base = (int)r.b });
            return true;
        }
        double swingGrace()
        {
            double bp = batter != null && batter.id != null && players.TryGetValue(batter.id, out var pl) ? pl.ping : 0;
            double bse = runners.Any(r => r.steal) ? 0.22 : 0.65;
            return batterIsCPU() ? bse : Math.Min(1.1, Math.Max(bse, 0.2 + bp / 1000 * 0.75));
        }
        void stealCover(double dt)
        {
            foreach (var r in runners)
            {
                if (!r.steal || now < r.stealT) continue;
                int k = r.target; string pos = k == 2 ? "SS" : k == 3 ? "3B" : null;
                var f = pos != null ? fielders.FirstOrDefault(x => x.pos == pos) : null;
                if (f == null || isHumanActive(f)) continue;
                var bs = BASES[k % 4];
                double dx = bs[0] - f.x, dz = bs[1] + 0.3 - f.z, d = hypot(dx, dz);
                if (d > 0.2) { double st = Math.Min(d, FIELD_SPEED * dt); f.x += dx / d * st; f.z += dz / d * st; f.mv = 2; f.ry = Math.Atan2(dx, dz); }
            }
        }
        void buntDefense(double dt)
        {
            if (mode != "game" || fielders.Count == 0) return;
            foreach (var pos in new[] { "1B", "3B" })
            {
                var f = fielders.FirstOrDefault(x => x.pos == pos);
                if (f == null || isHumanActive(f)) continue;
                if (pos == "1B" && !buntStance && runners.Any(r => r.b == 1 && !r.@out)) continue;
                var g = buntStance ? BUNT_SPOT[pos] : spotOf(pos);
                double dx = g[0] - f.x, dz = g[1] - f.z, d = hypot(dx, dz);
                if (d > 0.1) { double st = Math.Min(d, 5 * dt); f.x += dx / d * st; f.z += dz / d * st; f.mv = 1; } else f.mv = 0;
            }
        }

        void afterResult()
        {
            if (runners.Any(r => r.foulRet || r.ghostBack)) { runners = runners.Where(r => !r.ghostBack).ToList(); foreach (var r in runners) if (r.foulRet) { r.b = r.target; r.foulRet = false; } }
            if (walkoff) { say("끝내기!!"); gameOver(); return; }
            var a = after;
            if (a == "pitch") enterPitch();
            else if (a == "next") { nextBatter(); enterPitch(); }
            else if (a == "half") endHalf();
            else if (a == "derbyNext") derbyNext();
            else if (a == "chal") { var c = chal; chal = null; if (c != null) applyCall(c.call, true); else enterPitch(); }
            else if (a == "chalDone") { var c = chal; chal = null; if (c != null) { say(c.call != c.truth ? $"판정 번복! {(c.truth ? "스트라이크" : "볼")}" : $"원심 유지 · {(c.call ? "스트라이크" : "볼")}", true); applyCall(c.truth, true); } else enterPitch(); }
        }

        void setLine(int h, int inn, int? v) { var L = line[h]; while (L.Count < inn) L.Add(null); L[inn - 1] = v; }
        void endHalf()
        {
            closePA();
            setLine(half, inning, halfRuns);
            int aw = score[0], hm = score[1];
            ev("inningEnd", "inning", inning, "half", half, "runs", halfRuns, "sc", new[] { aw, hm });
            int M = R.mercy;
            if (M != 0 && mode == "game" && inning >= 2 && inning < innings && Math.Abs(aw - hm) >= M && (half == 1 || hm > aw))
            {
                if (half == 0) setLine(1, inning, -1);
                mercy = true; say($"{M}점 차 콜드게임"); gameOver(); return;
            }
            if (half == 0)
            {
                if (inning >= innings && hm > aw) { setLine(1, inning, -1); gameOver(); return; }
                half = 1;
            }
            else
            {
                if (inning >= innings && aw != hm) { gameOver(); return; }
                if (inning >= innings + R.maxExtra) { gameOver(); return; }
                half = 0; inning++;
            }
            startHalf();
        }

        void gameOver()
        {
            closePA();
            phase = "over";
            play = null;
            if (mode == "derby")
            {
                var best = dy.order.OrderByDescending(a => a.hr).ThenByDescending(a => a.max).FirstOrDefault();
                say(best != null ? $"홈런왕 · {best.name}" : "더비 종료");
                ev("gameEnd", "derby", 1, "best", best?.name, "hr", best != null ? best.hr : 0);
                emitLobby();
                return;
            }
            int aw = score[0], hm = score[1];
            if (line != null && (line[half].Count < inning || line[half][inning - 1] == null)) setLine(half, inning, halfRuns);
            winner = aw > hm ? "away" : hm > aw ? "home" : null;
            ev("gameEnd", "sc", new[] { aw, hm }, "win", winner, "walkoff", walkoff ? 1 : 0, "mercy", mercy ? 1 : 0, "inning", inning, "rules", set.rules);
            say(winner != null ? $"경기 종료 · {set.teams[winner == "away" ? 0 : 1]} 승리" : "경기 종료 · 무승부");
            try { onGameOver(careerSummary()); } catch { }
            emitLobby();
        }
    }
}
