// Game.AI.cs — sim.js Game: 인플레이 한 스텝(liveStep)·인정 2루타·낙구 예측·수비 분담·수비 AI·중계·공 든 야수 AI·주루 AI (1:1 이식)
using System;
using System.Collections.Generic;
using System.Linq;
using static HomerunKing.Sim.S;

namespace HomerunKing.Sim
{
    public partial class Game
    {
        void liveStep(double dt)
        {
            var b = ball; var P = play;
            if (P == null) return;
            if (P.windup != null && now >= P.windup.at)
            {
                var w = P.windup; P.windup = null;
                if (b.holder == w.i)
                {
                    var fw = fielders[w.i]; bool human = fw.ctrl != null && isHum(fw.ctrl);
                    int k = -1; for (int q = 0; q < 4; q++) if (dist2(w.x, w.z, BASES[q][0], BASES[q][1]) < 6) k = q == 0 ? 4 : q;
                    bool moot = !human && k > 0 && P.kind != "pick" && w.relay == null && !alive().Any(r => r.target == k && r.b < k && !r.trot) && alive().Any(r => r.b == k);
                    if (moot) P.nextAI = now + 0.15;
                    else { P.relayRel = w.relay != null; releaseThrow(w.i, w.x, w.z, w.pw); P.relayRel = false; }
                }
            }
            if (P.queuedThrow != null && now >= P.queuedThrow.at)
            {
                var q = P.queuedThrow; P.queuedThrow = null;
                if (b.holder == q.i) { var pt = q.k == 0 ? MOUND : BASES[q.k % 4]; var qf = fielders[q.i]; if (dist2(qf.x, qf.z, pt[0], pt[1]) >= 2.5) throwTo(q.i, pt[0], pt[1], q.p); }
            }
            if (P.kind == "pick" && P.pickAt != 0 && b.holder == P.pickFrom)
            {
                var bs = BASES[P.pickBase]; int cv = -1;
                for (int i = 0; i < fielders.Count; i++) if (i != P.pickFrom && dist2(fielders[i].x, fielders[i].z, bs[0], bs[1]) < 2.2) { cv = i; break; }
                if (now >= P.pickAt && (cv >= 0 || now >= P.pickAt + 0.6)) { P.pickAt = 0; throwTo(P.pickFrom, bs[0], bs[1] + 0.3, 0.55); P.nextAI = now + 0.6; }
            }
            if (P.kind == "pick" && P.pickAt == 0 && b.holder >= 0 && now - P.holderSince > 0.6 && alive().All(r => r.b == r.target)) { endPlay(); return; }
            if (mode == "derby") { derbyLive(dt); return; }
            foreach (var f in fielders)
            {
                double da = now - f.dv;
                if (da > 0.05 && da < 0.5) { f.x += f.dvx * 5.5 * dt; f.z += f.dvz * 5.5 * dt; }
            }
            if (b.holder >= 0)
            {
                var f = fielders[b.holder];
                b.x = f.x; b.z = f.z; b.y = 1.2;
            }
            else
            {
                var e = integrate(b, dt);
                if ((e.over || e.pole) && b.batted && !b.bounced && !b.touched)
                {
                    for (int i = 0; i < fielders.Count; i++) if (reach(fielders[i], b)) { catchBall(i); if (play == null || play.result != null) return; }
                    if (b.holder < 0) { homeRun(); return; }
                }
                if (e.wall) { b.bounced = true; if (b.batted && b.fair == null) b.fair = true; P.traj = null; wallEv = new SimpleEv { id = ++seq }; ev("wall", "x", r2(b.x), "y", r2(b.y), "z", r2(b.z), "impact", r2(e.impact)); }
                if (e.fwall)
                {
                    if (b.batted && b.fair == null) { foulBall(); return; }
                    b.bounced = true; P.traj = null;
                    if (e.impact > 3) ev("wall", "x", r2(b.x), "y", r2(b.y), "z", r2(b.z), "impact", r2(e.impact), "foul", 1);
                }
                if (e.landed && b.batted && !b.bounced)
                {
                    b.bounced = true;
                    double r = hypot(b.x, b.z), ph = Math.Atan2(b.x, b.z);
                    if (r >= 28) { if (Math.Abs(ph) > FOUL) { foulBall(); return; } b.fair = true; }
                    P.traj = null;
                }
                else if (e.landed) P.traj = null;
                if (b.batted && b.fair == null && b.bounced)
                {
                    double r = hypot(b.x, b.z), ph = Math.Atan2(b.x, b.z);
                    double sp = hypot(b.vx, b.vz);
                    if (r >= 28 || sp < 0.5) { if (Math.Abs(ph) > FOUL) { foulBall(); return; } b.fair = true; }
                    else if (b.z < 0 && Math.Abs(ph) > FOUL) { foulBall(); return; }
                }
                {
                    double phi = Math.Atan2(b.x, b.z), r = hypot(b.x, b.z);
                    if (Math.Abs(phi) > FOUL)
                    {
                        double perp = r * Math.Sin(Math.Abs(phi) - FOUL);
                        if ((perp > 22 || b.z < -16) && b.fair != true) { foulBall(); return; }
                        if ((perp > 22 || b.z < -16) && b.fair == true) { groundRule(b.batted ? "인정 2루타" : "악송구 · 안전진루"); return; }
                    }
                    if (r > fenceR(phi) + 6 || r > 140)
                    {
                        if (b.fair == true) { groundRule("인정 2루타"); return; }
                        foulBall(); return;
                    }
                }
                for (int i = 0; i < fielders.Count; i++)
                {
                    if (i == b.thrower && now - b.throwAt < 0.45) continue;
                    var f = fielders[i];
                    if (b.state == "thrown" && dist2(f.x, f.z, b.tx, b.tz) > 4.5) continue;
                    if (reach(f, b)) { catchBall(i); if (play == null) return; break; }
                }
                if (b.holder < 0 && b.state != "thrown" && b.y < 1.5)
                {
                    foreach (var f in fielders)
                    {
                        double dx = b.x - f.x, dz = b.z - f.z, d = hypot(dx, dz);
                        if (d > 0.34 || d < 1e-3 || now - f.blk < 0.3) continue;
                        double nx = dx / d, nz = dz / d, vr = b.vx * nx + b.vz * nz;
                        if (vr >= 0) continue;
                        f.blk = now;
                        b.vx -= 1.35 * vr * nx; b.vz -= 1.35 * vr * nz; b.vx *= 0.6; b.vz *= 0.6; b.vy = Math.Abs(b.vy) * 0.3;
                        b.sx = b.sy = b.sz = 0; b.touched = true; if (b.state == "air") b.state = "ground"; b.bounced = true;
                        if (b.batted && b.fair == null) { double ph = Math.Atan2(b.x, b.z); if (Math.Abs(ph) <= FOUL) b.fair = true; }
                        P.traj = null;
                    }
                }
            }
            if (play == null) return;
            fieldAI(dt);
            runAI(dt);
            if (play == null) return;
            if (b.holder >= 0)
            {
                var f = fielders[b.holder];
                foreach (var r in alive())
                {
                    if (r.trot) continue;
                    int k = r.target;
                    if ((r.forced || r.mustReturn) && Math.Abs(r.b - k) * BASE_D > 0.45)
                    {
                        var bs = BASES[k % 4];
                        if (dist2(f.x, f.z, bs[0], bs[1]) < 1.3) { outRunner(r, "force"); if (play == null) return; continue; }
                    }
                    double fr = r.b - Math.Floor(r.b);
                    double toNext = (1 - fr) * BASE_D, fromPrev = fr * BASE_D;
                    double rch = play.kind == "pick" ? 0 : r.slide != 0 ? 0.95 : 0.7;
                    bool onBase = r.b == Math.Floor(r.b) || Math.Min(toNext, fromPrev) < rch || (r.overrun && r.target <= 1);
                    if (!onBase)
                    {
                        var rxz = runnerXZ(r.b);
                        if (dist2(f.x, f.z, rxz[0], rxz[1]) < 1.2) { outRunner(r, "tag"); if (play == null) return; }
                    }
                }
            }
            if (walkoff && !runners.Any(r => r.batter && !r.@out && !r.scored && r.b < 1)) { endPlay(); return; }
            bool settled = b.holder >= 0 && alive().All(r => r.b == r.target && !r.mustReturn);
            if (settled)
            {
                if (P.settleSince < 0) P.settleSince = now;
                if (now - P.settleSince > 0.7) { endPlay(); return; }
            }
            else P.settleSince = -1;
            if (now - P.t0 > 45) endPlay();
        }

        void groundRule(string text)
        {
            say(text);
            if (!ball.batted)
            {
                int ti = ball.thrower; var tf = ti >= 0 && ti < fielders.Count ? fielders[ti] : null;
                errs[half == 0 ? 1 : 0]++; play.err = true;
                ev("error", "i", ti, "pos", tf != null ? tf.pos : "", "kind", "throw");
            }
            foreach (var r in alive())
            {
                int t = Math.Min(4, (r.batter ? 0 : r.start) + 2);
                r.target = t; r.b = t;
                if (t >= 4) { r.scored = true; addRun(r); }
            }
            play.result = "gr";
            if (ball.batted) { hits[half]++; var st = stat(); st.h++; st.rbi += play.runs; ev("hit", "bases", 2, "gr", 1, "rbi", play.runs, "name", batter.name, "bid", batter.id); }
            foreach (var r in runners) { r.batter = false; r.overrun = false; }
            play = null;
            ball.ghost = true;
            endPA(2.0);
        }

        public List<double[]> predict()
        {
            var b = ball.Clone();
            var o = new List<double[]>();
            var tmp = new IntegrateEv();
            for (int k = 0; k < 120; k++)
            {
                integrate(b, 0.05, true, tmp);
                o.Add(new[] { b.x, b.y, b.z });
                if (b.vy == 0 && hypot(b.vx, b.vz) < 0.05) break;
            }
            return o;
        }

        public bool isHumanActive(Fielder f) => f.ctrl != null && isHum(f.ctrl) && now - f.act < 0.35;

        Roles defRoles(int chaser)
        {
            var b = ball; var P = play; int I(string p) => Array.IndexOf(POS, p);
            int h = b.holder;
            var srcF = h >= 0 ? fielders[h] : null;
            double sx = srcF != null ? srcF.x : P.chasePt != null ? P.chasePt[0] : b.x, sz = srcF != null ? srcF.z : P.chasePt != null ? P.chasePt[2] : b.z;
            int F = h >= 0 ? h : chaser;
            double rad = hypot(sx, sz); bool outfield = rad > 44 || F >= 6;
            string side = sx > 6 ? "L" : sx < -6 ? "R" : "C";
            bool thrown = b.state == "thrown";
            string key = $"{F}|{(outfield ? "O" : "I")}|{side}|{(thrown ? b.thrower.ToString() : "")}|{(rad > 55 ? "D" : "")}";
            if (P.roles != null && P.roles.key == key && !(P.roles.relay != null && rad > 55 && now - P.roles.t > 0.6)) return P.roles;
            var res = new Roles { key = key, t = now };
            var cov = res.cov; var backup = res.backup; var used = new HashSet<int> { F };
            if (thrown) used.Add(b.thrower);
            int take(params string[] ps) { foreach (var p in ps) { int i = I(p); if (i >= 0 && !used.Contains(i)) { used.Add(i); return i; } } return -1; }
            Relay relay = null;
            if (!outfield)
            {
                string fp = F >= 0 && F < POS.Length ? POS[F] : "";
                cov[1] = fp == "1B" ? take("P", "2B") : take("1B", "P");
                cov[2] = (fp == "2B" || fp == "1B" || (fp == "P" && sx < 0)) ? take("SS", "2B") : take("2B", "SS");
                cov[3] = fp == "3B" ? take("SS", "P") : take("3B", "SS");
                cov[4] = fp == "C" ? take("P", "3B") : take("C", "P");
                var bk = new Dictionary<string, double[]> { { "RF", new[] { -30.0, 12 } }, { "CF", new[] { 0.0, 52 } }, { "LF", new[] { 30.0, 12 } } };
                foreach (var p in new[] { "RF", "CF", "LF" }) { int i = I(p); if (!used.Contains(i)) backup.Add((i, bk[p])); }
            }
            else
            {
                string Rr = side == "R" ? "2B" : "SS", K = Rr == "SS" ? "2B" : "SS";
                int ri = I(Rr);
                cov[1] = take("1B", "P"); cov[3] = take("3B"); cov[4] = take("C");
                if (!used.Contains(ri))
                {
                    used.Add(ri);
                    int tk = relayTarget(); var bs = BASES[tk % 4];
                    double d = dist2(sx, sz, bs[0], bs[1]);
                    if (rad > 55 && d > 40) { double s2 = clamp(d * 0.45, 22, 42), ux = (sx - bs[0]) / d, uz = (sz - bs[1]) / d; relay = new Relay { ci = ri, k = tk, x = bs[0] + ux * s2, z = bs[1] + uz * s2 }; }
                    else { var B2 = BASES[2]; double d2b = dist2(sx, sz, B2[0], B2[1]); if (d2b == 0) d2b = 1; relay = new Relay { ci = ri, k = 2, x = B2[0] + (sx - B2[0]) / d2b * 12, z = B2[1] + (sz - B2[1]) / d2b * 12 }; }
                }
                cov[2] = take(K, "P");
                int pi = I("P");
                if (!used.Contains(pi))
                {
                    var al = alive(); int lead = 0; foreach (var r in al) lead = Math.Max(lead, r.target);
                    bool others = al.Any(r => r.b >= 1 || r.target >= 2);
                    bool hrBall = b.state == "air" && b.y > 6 && rad > 70 && hypot(b.vx, b.vz) > 18;
                    if (others && !hrBall) { backup.Add((pi, lead >= 4 || al.Any(r => r.b >= 2) ? new[] { 6.0, -9 } : new[] { 26.0, 12 })); used.Add(pi); }
                }
                foreach (var p in new[] { "LF", "CF", "RF" })
                {
                    int i = I(p); if (used.Contains(i)) continue;
                    var hs = HOME_SPOT[p]; double cx = srcF != null ? srcF.x : sx, cz = srcF != null ? srcF.z : sz;
                    bool near = dist2(hs[0], hs[1], cx, cz) < 45;
                    double hl = hypot(cx, cz); if (hl == 0) hl = 1;
                    backup.Add((i, near ? new[] { cx + cx / hl * 5 + (hs[0] - cx) * 0.25, cz + cz / hl * 5 + (hs[1] - cz) * 0.25 } : hs));
                }
            }
            res.relay = relay;
            return P.roles = res;
        }

        int[] coverMap(int chaser, int extra = -1)
        {
            var b = ball;
            int idx(string p) => Array.IndexOf(POS, p);
            var busy = new HashSet<int> { chaser, b.holder, extra };
            int pick(params string[] ps) { foreach (var p in ps) { int i = idx(p); if (!busy.Contains(i)) { busy.Add(i); return i; } } return -1; }
            var m = new[] { -1, -1, -1, -1, -1 };
            m[1] = pick("1B", "P", "2B");
            m[2] = b.x > 0 ? pick("2B", "SS") : pick("SS", "2B");
            m[3] = pick("3B", "SS");
            m[4] = pick("C", "P");
            return m;
        }

        void fieldAI(double dt)
        {
            var b = ball; var P = play;
            int N = fielders.Count;
            if (now >= P.nextRole)
            {
                P.nextRole = now + 0.2;
                var goals = new double[N][];
                int chaser = -1;
                if (b.holder < 0)
                {
                    if (b.state == "thrown")
                    {
                        double best = 1e9;
                        for (int i = 0; i < N; i++) { if (i == b.thrower) continue; double d = dist2(fielders[i].x, fielders[i].z, b.tx, b.tz); if (d < best) { best = d; chaser = i; } }
                        if (chaser >= 0) goals[chaser] = new[] { b.tx, b.tz };
                        P.chaseT = null;
                    }
                    else
                    {
                        if (P.traj == null || now - P.trajT > 0.25) { P.traj = predict(); P.trajT = now; }
                        double bestT = 1e9; double[] bestPt = null;
                        P.tiArr = new double?[N]; P.ptArr = new double[N][];
                        for (int i = 0; i < N; i++)
                        {
                            if (i == b.thrower && now - b.throwAt < 0.45) continue;
                            var f = fielders[i];
                            double spd = f.ctrl != null ? SPRINT_SPEED : FIELD_SPEED;
                            double ti = 1e9; double[] pt = null;
                            double acc = i >= 6 ? 5.5 : 10, v0 = f.v, el = now - P.t0;
                            double wait = Math.Max(0, (i >= 6 ? D.react + 0.2 : D.react) - el);
                            double runT(double d) { if (d <= 0) return 0; double dA = (spd * spd - v0 * v0) / (2 * acc); if (d <= dA) return (-v0 + Math.Sqrt(v0 * v0 + 2 * acc * d)) / acc; return (spd - v0) / acc + (d - dA) / spd; }
                            for (int k = 0; k < P.traj.Count; k++)
                            {
                                var q = P.traj[k]; double t = (k + 1) * 0.05;
                                if (q[1] > 2.4) continue;
                                if (wait + runT(dist2(f.x, f.z, q[0], q[2]) - 1.2) <= t) { ti = t; pt = q; break; }
                            }
                            if (pt == null) { var q = P.traj[P.traj.Count - 1]; pt = q; ti = 6 + dist2(f.x, f.z, q[0], q[2]) / spd; }
                            if (f.pos == "P" && b.batted && !isHumanActive(f) && dist2(MOUND[0], MOUND[1], pt[0], pt[2]) > 10) continue;
                            P.tiArr[i] = ti; P.ptArr[i] = pt;
                            if (ti < bestT) { bestT = ti; chaser = i; bestPt = pt; }
                        }
                        bool airBall = b.batted && !b.bounced && b.vy > -2 && bestPt != null && bestPt[1] > 0.4;
                        if (airBall && chaser >= 0 && chaser < 6)
                        {
                            foreach (int o in new[] { 7, 6, 8 }) if (o < N && P.tiArr[o] != null && P.tiArr[o] <= bestT + 0.4 && P.tiArr[o] < 6) { chaser = o; bestT = P.tiArr[o].Value; bestPt = P.ptArr[o]; break; }
                        }
                        else if (airBall && (chaser == 6 || chaser == 8) && N > 7 && P.tiArr[7] != null && P.tiArr[7] < 6 && P.tiArr[7] <= bestT + 0.75) { chaser = 7; bestT = P.tiArr[7].Value; bestPt = P.ptArr[7]; }
                        int prev = P.chaser;
                        bool cfCall = airBall && chaser == 7 && (prev == 6 || prev == 8);
                        if (!cfCall && prev >= 0 && prev != chaser && prev < N && P.tiArr[prev] != null && P.tiArr[prev] < 6 && P.tiArr[prev] <= bestT + 0.3 && prev != b.thrower) { chaser = prev; bestT = P.tiArr[prev].Value; bestPt = P.ptArr[prev]; }
                        if (chaser >= 0)
                        {
                            double gx = bestPt[0], gz = bestPt[2];
                            var cf = fielders[chaser];
                            if (b.batted && !isHumanActive(cf))
                            {
                                if (P.readE == null) P.readE = new Dictionary<int, double[]>();
                                if (!P.readE.TryGetValue(chaser, out var e))
                                {
                                    double vl = hypot(b.vx, b.vz); if (vl == 0) vl = 1; double ux = b.vx / vl, uz = b.vz / vl;
                                    double dist = Math.Min(35, dist2(cf.x, cf.z, gx, gz) + 6);
                                    bool air = !b.bounced && b.vy > 2;
                                    double dep = gauss() * (air ? 0.2 : 0.03) * dist, side = gauss() * (air ? 0.06 : 0.02) * dist;
                                    e = P.readE[chaser] = new[] { ux * dep - uz * side, uz * dep + ux * side };
                                }
                                double k = clamp(1 - (now - P.t0 - D.react) / (D.read != 0 ? D.read : 0.8), 0, 1);
                                gx += e[0] * k; gz += e[1] * k;
                            }
                            goals[chaser] = new[] { gx, gz }; P.chaseT = now + bestT; P.chasePt = bestPt;
                        }
                    }
                }
                P.chaser = chaser;
                var R = defRoles(chaser);
                P.rl = R.relay;
                if (R.relay != null) goals[R.relay.ci] = new[] { R.relay.x, R.relay.z };
                P.cov = R.cov;
                foreach (int k in new[] { 1, 2, 3, 4 }) { int ci = R.cov[k]; if (ci >= 0 && goals[ci] == null) { var bs = BASES[k % 4]; goals[ci] = k == 4 ? new[] { 0, -0.5 } : new[] { bs[0], bs[1] + 0.4 }; } }
                foreach (var (ci, g) in R.backup) if (goals[ci] == null) goals[ci] = g;
                for (int i = 0; i < N; i++)
                {
                    if (goals[i] != null || i == b.holder) continue;
                    var f = fielders[i]; var hs = f.pos == "P" ? MOUND : standSpot(f); var tr = f.tr ?? new Tr { drift = 2.5 };
                    double bx = b.holder >= 0 ? fielders[b.holder].x : b.x, bz = b.holder >= 0 ? fielders[b.holder].z : b.z;
                    double dx = bx - hs[0], dz = bz - hs[1], dd = hypot(dx, dz); if (dd == 0) dd = 1;
                    double k = Math.Min(tr.drift, dd * 0.12) * (f.pos == "C" ? 0.3 : 1);
                    goals[i] = new[] { hs[0] + dx / dd * k, hs[1] + dz / dd * k };
                }
                P.goals = goals;
                autoSwitch();
            }
            if (b.holder < 0 && b.state != "thrown" && b.batted != false)
            {
                for (int i = 0; i < N; i++)
                {
                    var f = fielders[i];
                    bool hum = f.ctrl != null && isHum(f.ctrl);
                    if (hum && !R.humanAutoDive && (isHumanActive(f) || now - f.act < 3)) continue;
                    if (now - f.dv < 2 || (P.dived != null && P.dived.Contains(i))) continue;
                    double d = dist2(f.x, f.z, b.x, b.z);
                    bool closing = (b.vx * (f.x - b.x) + b.vz * (f.z - b.z)) > 0;
                    if (closing && d > 1.3 && d < 3.2 && b.y < 1.2 && hypot(b.vx, b.vz) > 6)
                    {
                        double vx = b.vx, vz = b.vz, vl = hypot(vx, vz);
                        double t = ((f.x - b.x) * vx + (f.z - b.z) * vz) / (vl * vl);
                        double px = b.x + vx * t, pz = b.z + vz * t;
                        double off = dist2(f.x, f.z, px, pz);
                        if (off > 1.1 && off < 2.8 && t < 0.6 && (hum || Rnd.Value() < (b.bounced ? 0.6 : 0.3))) { (P.dived ??= new HashSet<int>()).Add(i); startDive(f, px - f.x, pz - f.z); }
                        else if (off <= 1.1) (P.dived ??= new HashSet<int>()).Add(i);
                    }
                    if (d < 1.1 && b.y > 2.4 && b.y < 3.4 && now - f.jt > 1 && !(P.jumpTried != null && P.jumpTried.Contains(i))) { (P.jumpTried ??= new HashSet<int>()).Add(i); if (hum || Rnd.Value() < 0.28) f.jt = now; }
                }
            }
            if (b.holder >= 0)
            {
                var f = fielders[b.holder];
                double waitT = f.swT > 0 && f.act <= f.swT ? R.autoThrowWaitSwitched : R.autoThrowWait;
                bool human = isHumanActive(f) || (f.ctrl != null && isHum(f.ctrl) && now - P.holderSince < waitT);
                if (!human && now >= P.nextAI) { P.nextAI = now + 0.25; holderAI(b.holder); }
            }
            double react = now - P.t0;
            for (int i = 0; i < N; i++)
            {
                if (play == null) return;
                var f = fielders[i];
                if (P.windup != null && P.windup.i == i) { f.mv = 0; continue; }
                var ar = P.autoRun != null && P.autoRun.i == i && b.holder == i && now < P.autoRun.until ? P.autoRun : null;
                var hu = ar == null && P.hurry != null && P.hurry.i == i && now < P.hurry.until && !isHumanActive(f) ? P.hurry : null;
                if (ar != null || hu != null)
                {
                    var t = ar ?? hu; double dx = t.x - f.x, dz = t.z - f.z, d = hypot(dx, dz);
                    if (d > 0.35) { f.v = Math.Min(SPRINT_SPEED, f.v + 12 * dt); double st = Math.Min(d, f.v * dt); f.x += dx / d * st; f.z += dz / d * st; f.ry = Math.Atan2(dx, dz); f.mv = 2; }
                    else { f.mv = 0; f.v = 0; if (ar != null) P.autoRun = null; }
                    continue;
                }
                if (isHumanActive(f)) continue;
                if (now - f.dv < 1.2) { f.mv = 0; continue; }
                var tr = f.tr ?? new Tr { react = 0, spd = 1, acc = 1, curve = 1 };
                if (P.kind != "steal" && P.kind != "pick" && react < (i >= 6 ? D.react + 0.2 : D.react) + tr.react) continue;
                var g = i == b.holder ? P.holderGoal : P.goals != null ? P.goals[i] : null;
                if (g == null) { f.mv = 0; continue; }
                if (i == P.chaser && i >= 6 && b.state == "air")
                {
                    double gd = hypot(g[0] - f.x, g[1] - f.z);
                    if (gd > 6) { double gr = hypot(g[0], g[1]); if (gr == 0) gr = 1; double back = Math.Min(2.5, gd * 0.12), px = -(g[1] - f.z) / gd, pz = (g[0] - f.x) / gd, side = Math.Min(2.2, gd * 0.1) * tr.curve; g = new[] { g[0] + g[0] / gr * back + px * side, g[1] + g[1] / gr * back + pz * side }; }
                }
                double ddx = g[0] - f.x, ddz = g[1] - f.z, dd = hypot(ddx, ddz);
                bool idle = i != P.chaser && P.goals != null && P.goals[i] != null && !(P.roles != null && P.roles.cov.Skip(1).Contains(i)) && !(P.roles != null && P.roles.backup.Any(q => q.Item1 == i)) && !(P.roles != null && P.roles.relay != null && P.roles.relay.ci == i);
                double top = (idle ? 2.2 : (i == P.chaser ? FIELD_SPEED : FIELD_SPEED * 0.9) * (dd > 8 ? 1.06 : 1)) * tr.spd;
                f.v = Math.Min(top, f.v + (i >= 6 ? 5.5 : 10) * tr.acc * dt);
                double spd2 = Math.Min(f.v, dd > 0.12 ? top : 0); if (spd2 == 0) spd2 = f.v;
                if (dd > 0.12)
                {
                    double st = Math.Min(dd, spd2 * dt);
                    f.x += ddx / dd * st; f.z += ddz / dd * st; f.ry = Math.Atan2(ddx, ddz); f.mv = dd > 8 ? 2 : 1;
                }
                else
                {
                    f.mv = 0; f.v = 0;
                    f.ry = Math.Atan2(b.x - f.x, b.z - f.z);
                }
            }
        }

        int relayTarget()
        {
            int k = 0;
            foreach (var r in alive()) if (!r.trot && r.target >= 1 && r.target <= 4 && r.target > k) k = r.target;
            return k != 0 ? k : 2;
        }
        Relay relayPlan(double fx, double fz, int k)
        {
            var bs = BASES[k % 4]; double d = dist2(fx, fz, bs[0], bs[1]);
            if (d < 58) return null;
            string pos = k == 4 ? (fx >= 0 ? "SS" : "2B") : k == 3 ? (fx >= -8 ? "SS" : "2B") : (fx >= 0 ? "SS" : "2B");
            int ci = Array.IndexOf(POS, pos);
            if (ci < 0) return null;
            double s = clamp(d * 0.45, 22, 42), ux = (fx - bs[0]) / d, uz = (fz - bs[1]) / d;
            return new Relay { ci = ci, k = k, x = bs[0] + ux * s, z = bs[1] + uz * s };
        }
        class Best { public int k; public string mode; public double margin; public double[] bs; }
        void holderAI(int i)
        {
            var f = fielders[i]; var P = play;
            P.holderGoal = null;
            Best best = null;
            var cov = P.roles != null ? P.roles.cov : coverMap(-1);
            foreach (var r in alive())
            {
                if (r.trot || (r.b == r.target && !r.mustReturn)) continue;
                int k = r.target; var bs = BASES[k % 4];
                double trn = Math.Abs(r.target - r.b) * BASE_D / RUN_SPEED;
                double dHold = dist2(f.x, f.z, bs[0], bs[1]);
                if (dHold < 1.0) { best = new Best { k = k, mode = "wait" }; break; }
                double tRun = dHold / FIELD_SPEED;
                int ci = cov[k];
                double tCover = ci >= 0 ? dist2(fielders[ci].x, fielders[ci].z, bs[0], bs[1]) / FIELD_SPEED : 9;
                double tThrow = Math.Max(throwT(dHold) + (i >= 6 ? 0.64 : 0.42), tCover);
                string md = tRun <= tThrow ? "run" : "throw";
                double margin = trn - Math.Min(tRun, tThrow);
                bool lead = best == null || k > best.k;
                double need = ball.bunt && !r.batter ? 0.6 : 0.05;
                if (margin > need && (lead || margin > best.margin + 1)) best = new Best { k = k, mode = md, margin = margin, bs = bs };
            }
            if (best == null)
            {
                var adv = alive().Where(r => r.b < r.target && !r.trot).OrderByDescending(r => r.target).FirstOrDefault();
                if (adv != null)
                {
                    var bs = BASES[adv.target % 4];
                    if (dist2(f.x, f.z, bs[0], bs[1]) > 12) best = new Best { k = adv.target, mode = "throw", bs = bs };
                }
            }
            if (best == null || best.mode == "wait") return;
            if (best.k == 1 && !P.looked && i < 6 && best.mode == "throw")
            {
                var chk = alive().Where(r => !r.batter && !r.forced && !r.trot && r.start >= 2 && r.target > r.start && r.b - r.start < 0.45 && !(r.pid != null && isHum(r.pid) && now < r.manual)).ToList();
                if (chk.Count > 0)
                {
                    P.looked = true;
                    var r = chk.OrderByDescending(a => a.start).First(); var bs = BASES[r.start % 4];
                    f.ry = Math.Atan2(bs[0] - f.x, bs[1] - f.z);
                    foreach (var q in chk) { q.target = q.start; q.heldUntil = now + 0.6; }
                    P.nextAI = now + 0.35;
                    ev("look", "i", i, "k", r.start);
                    return;
                }
            }
            if (best.mode == "run") P.holderGoal = new[] { best.bs[0], best.bs[1] };
            else if (!throwRelay(i, best.k)) throwTo(i, best.bs[0], best.bs[1]);
        }

        void runAI(double dt)
        {
            var b = ball; var P = play;
            bool flyPending = b.batted && !b.bounced && b.holder < 0 && !b.touched && !(P.chasePt != null && P.chaseT != null && P.chasePt[1] < 0.6);
            var alv = alive().OrderByDescending(r => r.b).ToList();
            foreach (var r in alv)
            {
                if (play == null) return;
                if (r.batter && now - P.t0 < (ball.bunt ? 0.2 : 0.38)) continue;
                if (P.kind == "pick")
                {
                    if (r.b <= r.target) { r.mustReturn = false; continue; }
                    if (now < r.pickWait) continue;
                    double v = 6.4 / BASE_D * Math.Min(1, (now - r.pickWait) / 0.3 + 0.4);
                    r.b = Math.Max(r.target, r.b - v * dt);
                    if ((r.b - r.target) * BASE_D < 2.4 && r.slide == 0) slide(r, r.target);
                    continue;
                }
                double cap = 99;
                if (flyPending && outs < 2 && !r.batter && now >= r.manual)
                {
                    double land = P.chasePt != null ? hypot(P.chasePt[0], P.chasePt[2]) : 60;
                    int st = r.start;
                    cap = st + (land > 68 && st >= 2 ? 0 : land > 45 ? 0.22 : 0.4);
                    r.tagUp = land > 68 && st >= 2;
                }
                double top = RUN_TOP / BASE_D; int dir = r.b < Math.Min(r.target, cap) ? 1 : r.b > r.target ? -1 : 0;
                if (dir != 0 && r.rdir != 0 && dir != r.rdir) r.v = top * 0.25;
                r.v = dir != 0 ? Math.Min(top, r.v + top * dt / 0.95) : Math.Max(0, r.v - top * dt / 0.35);
                if (dir != 0) r.rdir = dir;
                double stp = Math.Max(r.v, top * 0.15) * dt;
                if (dir > 0) r.b = Math.Min(Math.Min(r.target, cap), r.b + stp);
                else if (dir < 0) r.b = Math.Max(r.target, r.b - stp);
                if (r.b == r.target && r.arrived == 0)
                {
                    r.arrived = r.target;
                    var bs = BASES[r.target % 4];
                    bool close = false;
                    if (b.holder >= 0) { var f = fielders[b.holder]; close = dist2(f.x, f.z, bs[0], bs[1]) < 7; }
                    else if (b.state == "thrown") close = dist2(b.tx, b.tz, bs[0], bs[1]) < 4 && dist2(b.x, b.z, bs[0], bs[1]) < 22;
                    if (close && r.target >= 1) { call(false, r.target, bs[0], bs[1]); ev("safe", "call", "safe", "k", r.target, "rid", r.rid, "base", r.target, "x", r2(bs[0]), "z", r2(bs[1]), "close", 1); if (r.target < 4) say("세이프!", false); }
                }
                if (r.b != r.target) r.arrived = 0;
                if (r.b != r.target && r.slide == 0)
                {
                    int dr = r.target > r.b ? 1 : -1, nb = dr > 0 ? (int)Math.Ceiling(r.b) : (int)Math.Floor(r.b);
                    double left = Math.Abs(nb - r.b) * BASE_D;
                    if (left < 3.2 && nb >= 1)
                    {
                        var bs = BASES[nb % 4];
                        bool threat = (b.holder >= 0 && dist2(fielders[b.holder].x, fielders[b.holder].z, bs[0], bs[1]) < 9) || (b.state == "thrown" && dist2(b.tx, b.tz, bs[0], bs[1]) < 5);
                        if (threat && !(nb == 1 && dr > 0 && r.batter)) slide(r, nb);
                    }
                }
                if (r.b == r.target || (r.slide != 0 && now - r.slide > 1.2)) r.slide = 0;
                if (r.b == r.target) { r.forced = false; r.mustReturn = false; if (r.batter && r.target == 1) r.overrun = true; }
                if (r.overrun && r.target >= 2) r.overrun = false;
                if (r.b >= 4 && !r.scored) { r.scored = true; addRun(r); say("득점!", false); continue; }
                if (now < r.manual) continue;
                Runner ahead = null, behind = null;
                foreach (var o in alv)
                {
                    if (o == r || o.scored || o.@out) continue;
                    if (o.b > r.b && (ahead == null || o.b < ahead.b)) ahead = o;
                    if (o.b < r.b && (behind == null || o.b > behind.b)) behind = o;
                }
                if (r.target >= 4) continue;
                int nk = r.target + 1;
                bool blocked = ahead != null && (ahead.target <= nk || ahead.b < nk - 0.05);
                bool approaching = r.b >= r.target - 0.35;
                if (approaching && !blocked && !r.mustReturn && !(flyPending && outs < 2) && now >= r.heldUntil)
                {
                    double tRun = (nk - r.b) * BASE_D / Math.Max(RUN_SPEED, r.v * BASE_D);
                    double tDef = defTime(nk);
                    if (tDef > tRun + (r.target == 3 ? (outs == 2 ? -0.3 : R.sendHome) : 0.3)) { r.target = nk; r.forced = false; continue; }
                }
                if (r.b < r.target && !r.forced && b.holder >= 0 && r.b > Math.Floor(r.b))
                {
                    double remain = (r.target - r.b) * BASE_D / RUN_SPEED;
                    double back = (r.b - Math.Floor(r.b)) * BASE_D / RUN_SPEED;
                    double tDef = defTime(r.target);
                    int stop = Math.Ceiling(r.b) < r.target ? (int)Math.Ceiling(r.b) : (int)Math.Floor(r.b);
                    if (tDef < remain - 0.6 && back < remain && !(behind != null && behind.target >= stop) && !(stop < 1 && r.batter)) r.target = stop;
                }
            }
        }

        double defTime(int k)
        {
            var b = ball; var bs = BASES[k % 4];
            if (b.holder >= 0)
            {
                var f = fielders[b.holder];
                double d = dist2(f.x, f.z, bs[0], bs[1]);
                if (d < 2) return 0;
                return Math.Min(d / FIELD_SPEED, throwT(d) + (b.holder >= 6 ? 0.65 : 0.45));
            }
            if (b.state == "thrown") return Math.Max(0, b.throwAt + dist2(b.x, b.z, b.tx, b.tz) / THROW_SPEED - now) + (dist2(b.tx, b.tz, bs[0], bs[1]) > 3 ? 1.5 : 0);
            var P = play;
            if (P != null && P.chaseT != null) return Math.Max(0, P.chaseT.Value - now) + (P.chaser >= 6 ? 0.65 : 0.45) + throwT(dist2(P.chasePt[0], P.chasePt[2], bs[0], bs[1]));
            double tf = 1e9;
            foreach (var f in fielders) tf = Math.Min(tf, Math.Max(0, dist2(f.x, f.z, b.x, b.z) - 1.5) / FIELD_SPEED);
            return tf + 0.45 + throwT(dist2(b.x, b.z, bs[0], bs[1]));
        }
    }
}
