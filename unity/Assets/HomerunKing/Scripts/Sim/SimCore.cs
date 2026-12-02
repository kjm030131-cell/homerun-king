// SimCore.cs — shared/sim.js 상단(상수·투구 궤적·타격 판정·공 물리) 1:1 이식.
// 좌표계는 웹과 동일: 홈 원점, +z 중견수, +x 3루(좌익), y 위. Unity 표시 때만 x 를 뒤집는다 (SimView).
// double 정밀도 유지 (JS number = double) → 웹 서버와 같은 결과.
using System;
using System.Collections.Generic;

namespace HomerunKing.Sim
{
    public static class Rnd
    {
        static Random r = new Random();
        static bool det; static uint a;
        public static void Seed(int s) { r = new Random(s); det = false; }
        // 결정적 모드: 웹 테스트와 같은 mulberry32 → 같은 시드면 JS 와 같은 난수열 (이식 검증용)
        public static void Mulberry(uint seed) { det = true; a = seed; }
        public static double Value()
        {
            if (!det) return r.NextDouble(); // Math.random()
            unchecked
            {
                a = a + 0x6D2B79F5u;
                uint t = (a ^ (a >> 15)) * (1u | a);
                t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
                return ((t ^ (t >> 14))) / 4294967296.0;
            }
        }
    }

    public struct Zone { public double x0, x1, y0, y1; public Zone(double a, double b, double c, double d) { x0 = a; x1 = b; y0 = c; y1 = d; } }

    public class PitchType
    {
        public string key, name, col; public double v, k; public double[] brk;
        public PitchType(string key, string name, double v, double bx, double by, double k, string col) { this.key = key; this.name = name; this.v = v; brk = new[] { bx, by }; this.k = k; this.col = col; }
    }

    public class SwingMode { public double W, R, pow, lift; public SwingMode(double W, double R, double pow = 1, double lift = 12) { this.W = W; this.R = R; this.pow = pow; this.lift = lift; } }
    public class PciMode { public double RX, RY, W, pow; public PciMode(double rx, double ry, double w, double pow) { RX = rx; RY = ry; W = w; this.pow = pow; } }

    public class SwingRes { public double v, launch, spray, q; public bool foul, bunt; }

    public class PciJ { public bool contact; public string why; public double tq, g, nx, ny, n, W, RX, RY; }

    public class Difficulty
    {
        public string name; public double bat, whiff, eye, pitchErr, zone, react, read, err, speed, pitchT;
    }

    // 공 (웹의 동적 객체 b). 필요한 필드는 Game 쪽 partial 에서 더함
    public partial class Ball
    {
        public double x, y, z, vx, vy, vz, sx, sy, sz;
        public string state = "air";
        public Ball Clone() => (Ball)MemberwiseClone();
    }

    public class IntegrateEv { public bool landed, wall, over, pole, fwall; public string surf; public double impact; }

    public static class S
    {
        // ═════════════ 상수 ═════════════
        public const double G = 9.8;
        public const double BASE_D = 27.43;
        public static readonly double H = BASE_D / Math.Sqrt(2);
        public static readonly double[][] BASES = { new[] { 0.0, 0.0 }, new[] { -H, H }, new[] { 0, 2 * H }, new[] { H, H } };
        public static readonly double[] MOUND = { 0, 18.44 };
        public const double WALL_H = 2.6;
        public const double RUN_SPEED = 7.2, RUN_TOP = 8.0, TROT_SPEED = 6.5;
        public const double HR_ARRIVE = 9.6, HR_GREET = 1.3;
        public const double FIELD_SPEED = 6.7, SPRINT_SPEED = 8.9, THROW_SPEED = 31;
        public const double DRAG = 0.0062, MAGNUS = 0.00049, BALL_R = 0.037;
        public static readonly Zone ZONE = new Zone(-0.25, 0.25, 0.48, 1.08);
        public static readonly double[] RELEASE = { 0.45, 1.85, 17.0 };
        public const double FOUL = Math.PI / 4;
        public const double TEMPO = 1.15, WINDUP = 1.85;
        public static readonly double[][] POLE = {
            new[] { 100 * Math.Sin(FOUL) + 0.18, 100 * Math.Cos(FOUL) + 0.18 },
            new[] { -100 * Math.Sin(FOUL) - 0.18, 100 * Math.Cos(FOUL) + 0.18 } };
        public const double POLE_H = 26.2, WALL_FOUL = 1.25;
        static double dugA(double t, double d) => Math.Atan2((t + d) * Math.Sqrt(0.5), (t - d) * Math.Sqrt(0.5)) * 180 / Math.PI;
        public static readonly double[] DUG_SPAN = { dugA(37, 22.2), dugA(17, 22.2) };
        public static double netH(double ad)
        {
            double a0 = DUG_SPAN[1] + 1, t = Math.Min(1, Math.Max(0, (ad - 165) / (a0 - 165)));
            return 8.5 + (3.6 - 8.5) * t * t * (3 - 2 * t);
        }
        public static double fenceR(double phi)
        {
            double a = Math.Min(Math.Abs(phi), FOUL);
            return 100 + 25 * Math.Pow(Math.Max(0, Math.Cos(2 * a)), 0.644);
        }
        public static double standR(double phi)
        {
            double a = Math.Abs(phi);
            if (a <= FOUL) return fenceR(phi);
            if (a > 3 * Math.PI / 4) return 18 + 4 * (Math.PI - a) / (Math.PI / 4);
            return Math.Max(18, Math.Min(100, 22 / Math.Sin(a - FOUL)));
        }
        public static string surface(double x, double z)
        {
            double r = hypot(x, z), phi = Math.Atan2(x, z), a = Math.Abs(phi);
            if (a <= FOUL ? r > fenceR(phi) - 4.5 : r > standR(phi) - 2.8) return "dirt";
            if (r < 3.96) return "dirt";
            if (hypot(x - MOUND[0], z - MOUND[1]) < 2.74) return "dirt";
            for (int i = 1; i < 4; i++) if (hypot(x - BASES[i][0], z - BASES[i][1]) < 3.0) return "dirt";
            foreach (int i in new[] { 1, 3 }) { double bx = BASES[i][0], bz = BASES[i][1], L = BASE_D, t = clamp((x * bx + z * bz) / (L * L), 0, 1); if (hypot(x - bx * t, z - bz * t) < 0.85) return "dirt"; }
            double k = 0.86 * H;
            if (Math.Abs(x) / k + Math.Abs(z - H) / k <= 1) return "grass";
            if (hypot(x - MOUND[0], z - MOUND[1]) < 28.96 && z + 2.55 >= Math.Abs(x)) return "dirt";
            return "grass";
        }

        public static readonly string[] POS = { "P", "C", "1B", "2B", "SS", "3B", "LF", "CF", "RF" };
        public static readonly Dictionary<string, string> POS_KO = new Dictionary<string, string> {
            { "P", "투수" }, { "C", "포수" }, { "1B", "1루수" }, { "2B", "2루수" }, { "SS", "유격수" }, { "3B", "3루수" }, { "LF", "좌익수" }, { "CF", "중견수" }, { "RF", "우익수" } };
        public static readonly Dictionary<string, double[]> HOME_SPOT = new Dictionary<string, double[]> {
            { "P", new[] { 0, 18.44 } }, { "C", new[] { 0, -1.25 } }, { "1B", new[] { -20, 25.5 } }, { "2B", new[] { -12, 39.5 } }, { "SS", new[] { 11.5, 40.0 } },
            { "3B", new[] { 20.0, 26 } }, { "LF", new[] { 33.0, 83 } }, { "CF", new[] { 0.0, 95 } }, { "RF", new[] { -33.0, 83 } } };
        public static readonly Dictionary<string, double[]> BUNT_SPOT = new Dictionary<string, double[]> { { "1B", new[] { -14.0, 13 } }, { "3B", new[] { 14.0, 13 } } };
        public static readonly string[] HUMAN_ORDER = { "P", "SS", "CF", "2B", "3B", "1B", "LF", "RF", "C" };

        public static readonly Dictionary<string, PitchType> PITCHES = new Dictionary<string, PitchType> {
            { "FB", new PitchType("FB", "포심", 150, 0.12, 0.22, 2.0, "#ff5a4f") },
            { "TS", new PitchType("TS", "투심", 145, 0.5, -0.24, 2.4, "#ff9f43") },
            { "SL", new PitchType("SL", "슬라이더", 134, -0.8, -0.3, 3.0, "#4fc3ff") },
            { "CB", new PitchType("CB", "커브", 118, -0.38, -1.25, 2.0, "#b18cff") },
            { "CH", new PitchType("CH", "체인지업", 129, 0.38, -0.64, 2.6, "#5be08f") },
            { "SP", new PitchType("SP", "스플리터", 137, 0.04, -0.95, 3.4, "#ffd23a") },
            { "BP", new PitchType("BP", "배팅볼", 112, 0, -0.12, 2.0, "#ffffff") } };
        public static readonly string[] PITCH_KEYS = { "FB", "TS", "SL", "CB", "CH", "SP" };

        public static class COMMAND
        {
            public static readonly Dictionary<string, double> sd = new Dictionary<string, double> { { "FB", 0.13 }, { "TS", 0.135 }, { "SL", 0.145 }, { "CH", 0.145 }, { "SP", 0.155 }, { "CB", 0.16 }, { "BP", 0.03 } };
            public const double weak = 1.3, over = 3.2, tired = 0.6, mistake = 0.04, hang = 0.55, ready = 1.1;
        }

        public static readonly Difficulty[] DIFF = {
            new Difficulty { name = "쉬움", bat = 1.35, whiff = 0.36, eye = 0.6, pitchErr = 0.085, zone = 0.62, react = 0.5, read = 1.0, err = 0.022, speed = 0.92, pitchT = 0.68 },
            new Difficulty { name = "보통", bat = 1.0, whiff = 0.29, eye = 0.8, pitchErr = 0.06, zone = 0.51, react = 0.36, read = 0.8, err = 0.01, speed = 0.97, pitchT = 0.8 },
            new Difficulty { name = "어려움", bat = 0.8, whiff = 0.24, eye = 0.92, pitchErr = 0.04, zone = 0.5, react = 0.26, read = 0.6, err = 0.005, speed = 1.0, pitchT = 0.93 } };

        // ═════════════ 헬퍼 ═════════════
        public static double clamp(double v, double a, double b) => Math.Max(a, Math.Min(b, v));
        public static double rand(double a, double b) => a + Rnd.Value() * (b - a);
        public static double gauss() { double u = 0, v = 0; while (u == 0) u = Rnd.Value(); while (v == 0) v = Rnd.Value(); return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v); }
        public static double dist2(double ax, double az, double bx, double bz) => hypot(ax - bx, az - bz);
        public static double r2(double v) => JsRound(v * 100) / 100;
        public static double hypot(double a, double b) => Math.Sqrt(a * a + b * b);
        public static double hypot(double a, double b, double c) => Math.Sqrt(a * a + b * b + c * c);
        public static double JsRound(double v) => Math.Floor(v + 0.5); // JS Math.round (.5 는 +∞ 쪽)
        public static bool isFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        public static double throwT(double d) => d / (THROW_SPEED + Math.Min(d, 35) * 0.08 - Math.Max(0, d - 45) * 0.06);

        public static void aimThrow(Ball b, double x, double z, double T)
        {
            double dt = 1.0 / 120; int n = Math.Max(1, (int)JsRound(T / dt));
            for (int it = 0; it < 3; it++)
            {
                var s = new Ball { x = b.x, y = b.y, z = b.z, vx = b.vx, vy = b.vy, vz = b.vz, state = "thrown" };
                for (int k = 0; k < n; k++) integrate(s, dt, false);
                double want = hypot(x - b.x, z - b.z), got = hypot(s.x - b.x, s.z - b.z); if (got == 0) got = 1e-6;
                double kx = clamp(want / got, 0.8, 1.6);
                b.vx *= kx; b.vz *= kx;
                b.vy += (1.3 - s.y) / T;
                if (Math.Abs(want - got) < 0.15 && Math.Abs(1.3 - s.y) < 0.1) break;
            }
        }

        // ═════════════ 투구 궤적 ═════════════
        public static double[] pitchPos(Pitch p, double s)
        {
            double ax = p.tx - p.bx, ay = p.ty - p.by;
            double k = p.k != 0 ? p.k : 2, e = s > 0 ? Math.Pow(s, k) : 0;
            double zs = s + p.dc * s * (1 - s);
            return new[] {
                RELEASE[0] + (ax - RELEASE[0]) * s + p.bx * e,
                RELEASE[1] + (ay - RELEASE[1]) * s + p.by * e,
                RELEASE[2] * (1 - zs) };
        }
        public static bool inZone(double x, double y) => x >= ZONE.x0 - BALL_R && x <= ZONE.x1 + BALL_R && y >= ZONE.y0 - BALL_R && y <= ZONE.y1 + BALL_R;
        public static readonly Dictionary<string, string[]> GUESS_CAT = new Dictionary<string, string[]> { { "FB", new[] { "FB", "TS", "BP" } }, { "BRK", new[] { "SL", "CB" } }, { "OFF", new[] { "CH", "SP" } } };
        public const double ABS_top = 0.5575, ABS_bot = 0.2704, ABS_halfW = 0.2159 + 0.02;
        public static Zone absZone(double h) => new Zone(-ABS_halfW, ABS_halfW, r2(ABS_bot * h), r2(ABS_top * h));
        public static double edgeOf(Zone z, double x, double y)
        {
            double ix = Math.Min(x - (z.x0 - BALL_R), z.x1 + BALL_R - x), iy = Math.Min(y - (z.y0 - BALL_R), z.y1 + BALL_R - y);
            return ix >= 0 && iy >= 0 ? Math.Min(ix, iy) : hypot(Math.Max(0, -ix), Math.Max(0, -iy));
        }
        public static bool inZoneOf(Zone z, double x, double y) => x >= z.x0 - BALL_R && x <= z.x1 + BALL_R && y >= z.y0 - BALL_R && y <= z.y1 + BALL_R;
        public static double cpuHeight(string key)
        {
            uint h = 2166136261;
            foreach (char c in key) { h ^= c; h = unchecked(h * 16777619); }
            return 1.72 + (h % 2001) / 10000.0;
        }

        // ═════════════ 타격 판정 ═════════════
        public static readonly Dictionary<string, SwingMode> SWING = new Dictionary<string, SwingMode> {
            { "contact", new SwingMode(0.11, 0.22, 0.98, 12) }, { "power", new SwingMode(0.085, 0.17, 1.08, 20) }, { "bunt", new SwingMode(0.3, 0.32) } };
        public static readonly double[] HIT_EASE = { 1.2, 1.0, 0.82 };
        public static readonly double[] HIT_SLOW = { 1.14, 1.06, 1.0 };
        public static Dictionary<string, double> LIFT_H = new Dictionary<string, double> { { "contact", 12 }, { "power", 21 } };
        public static double LIFT_SLOPE_H = 34, LIFT_NOISE_H = 8, SWEET_H = 15;

        static SwingMode SwingOf(string mode) => SWING.TryGetValue(mode ?? "", out var m) ? m : SWING["contact"];
        static double LiftOf(string mode, double dflt) => LIFT_H.TryGetValue(mode ?? "", out var v) ? v : dflt;

        public static SwingRes evalSwing(string mode, double dt, double ax, double ay, double pitchV = 40, double ease = 1, bool human = false, double hq = 0.85, double pull = 0.35, double hand = 1)
        {
            if (human && mode != "bunt") return evalPCI(mode, dt, ax, ay, pitchV, ease, hq, pull, hand);
            var M0 = SwingOf(mode);
            var M = ease == 1 ? M0 : new SwingMode(M0.W * ease, M0.R * ease, M0.pow, M0.lift);
            double d = hypot(ax, ay);
            if (!isFinite(dt) || Math.Abs(dt) > M.W || d > M.R) return null;
            if (mode == "bunt")
            {
                double qa0 = 1 - d / M.R;
                double launch0 = clamp(-6 - (ay / M.R) * 42 + gauss() * 6, -35, 65);
                double spray0 = clamp(-(ax / M.R) * 38 + gauss() * 9, -75, 75);
                double v0 = 5.5 + 5 * (1 - qa0) + rand(0, 3);
                if (launch0 > 35) v0 = rand(9, 14);
                return new SwingRes { v = v0, launch = launch0, spray = spray0, q = qa0, bunt = true };
            }
            double qt = 1 - Math.Abs(dt) / M.W, qa = 1 - d / M.R;
            double q = Math.Pow(qt, 0.5) * Math.Pow(qa, 0.6);
            if (human) q = 1 - (1 - q) * hq;
            if (q < 0.2 || (qt < 0.3 && Rnd.Value() < 0.6)) return new SwingRes { v = rand(14, 24), launch = rand(25, 70), spray = (Rnd.Value() < 0.5 ? -1 : 1) * rand(60, 125), q = q, foul = true };
            double hx = ax * hand;
            if (!human && Rnd.Value() < 0.3 + 0.35 * (1 - qt))
            {
                bool back = Rnd.Value() < 0.45;
                return back ? new SwingRes { v = rand(18, 34), launch = rand(15, 60), spray = (Rnd.Value() < 0.5 ? -1 : 1) * rand(100, 170), q = q, foul = true }
                    : new SwingRes { v = rand(24, 42), launch = rand(-5, 45), spray = hand * (dt < 0 ? 1 : -1) * rand(47, 80), q = q, foul = true };
            }
            if (qa < 0.3 && Rnd.Value() < (human ? 0.55 : 0.7)) return new SwingRes { v = rand(18, 30), launch = ay > 0 ? rand(-20, 5) : human ? rand(18, 55) : rand(45, 75), spray = hand * clamp(-(dt / M.W) * 40 + gauss() * 12, -78, 78), q = q * 0.5 };
            double v = (31.5 + 20.2 * q) * M.pow + 0.18 * (pitchV - 35) + rand(-1.2, 1.2);
            double lift = human ? LiftOf(mode, M.lift) : M.lift;
            double launch = clamp(lift - (ay / M.R) * (human ? LIFT_SLOPE_H : 42) + gauss() * (human ? LIFT_NOISE_H : 6), -25, 70);
            if (human && q > 0.55) launch += (SWEET_H - launch) * Math.Min(pull, (q - 0.55) * 0.9);
            double spray = hand * clamp(-(dt / M.W) * 52 - (hx / M.R) * 20 + 5 + gauss() * 12, -78, 78);
            return new SwingRes { v = v, launch = launch, spray = spray, q = q };
        }

        // ═════════════ 사람 타자: PCI ═════════════
        public static readonly Dictionary<string, PciMode> PCI = new Dictionary<string, PciMode> {
            { "contact", new PciMode(0.215, 0.16, 0.145, 0.98) }, { "power", new PciMode(0.165, 0.12, 0.11, 1.08) } };
        public const double PCI_grow = 0.6, PCI_P = 3, PCI_qT = 0.85, PCI_qN = 0.45, PCI_qE = 0.4;
        static PciMode PciOf(string mode) => PCI.TryGetValue(mode ?? "", out var m) ? m : PCI["contact"];

        public static PciJ pciJudge(string mode, double dt, double ax, double ay, double ease = 1)
        {
            var P = PciOf(mode);
            double W = P.W * ease, RX = P.RX * ease, RY = P.RY * ease;
            double tq = isFinite(dt) ? 1 - Math.Abs(dt) / W : -1;
            double g = 1 + PCI_grow * Math.Max(0, tq);
            double nx = ax / (RX * g), ny = ay / (RY * g);
            double n = Math.Pow(Math.Pow(Math.Abs(nx), PCI_P) + Math.Pow(Math.Abs(ny), PCI_P), 1 / PCI_P);
            bool contact = tq >= 0 && n <= 1;
            string why = contact ? null : tq < 0 ? (dt < 0 ? "early" : "late") : "off";
            return new PciJ { contact = contact, why = why, tq = tq, g = g, nx = nx, ny = ny, n = n, W = W, RX = RX, RY = RY };
        }
        public static double pciQ(string mode, double dt, PciJ J, double ease = 1)
        {
            double W = PciOf(mode).W * Math.Pow(ease, PCI_qE);
            double tq = Math.Max(0, 1 - Math.Abs(dt) / W);
            return Math.Pow(tq, PCI_qT) * (1 - PCI_qN * J.n * J.n);
        }
        public static SwingRes evalPCI(string mode, double dt, double ax, double ay, double pitchV = 40, double ease = 1, double hq = 0.85, double pull = 0.35, double hand = 1)
        {
            var J = pciJudge(mode, dt, ax, ay, ease);
            if (!J.contact) return null;
            var P = PciOf(mode);
            double q = pciQ(mode, dt, J, ease);
            q = Math.Max(0, 1 - (1 - q) * hq);
            double pf = (J.tq < 0.25 ? 0.55 * (1 - J.tq / 0.25) : 0) + (J.n > 0.8 ? 0.5 * (J.n - 0.8) / 0.2 : 0) + 0.12;
            if (Rnd.Value() < pf) return new SwingRes { v = rand(14, 26), launch = rand(20, 70), spray = hand * (dt < 0 ? 1 : -1) * rand(55, 125), q = q * 0.5, foul = true };
            if (J.n > 0.88 && Rnd.Value() < 0.5) return new SwingRes { v = rand(19, 31), launch = J.ny > 0 ? rand(-18, 4) : rand(25, 58), spray = hand * clamp(-(dt / J.W) * 40 + gauss() * 12, -78, 78), q = q * 0.5 };
            double v = (31.5 + 20.2 * q) * P.pow + 0.18 * (pitchV - 35) + rand(-1.2, 1.2);
            double launch = clamp(LiftOf(mode, 12) - J.ny * LIFT_SLOPE_H + gauss() * LIFT_NOISE_H, -25, 70);
            if (q > 0.55) launch += (SWEET_H - launch) * Math.Min(pull, (q - 0.55) * 0.9);
            double spray = hand * clamp(-(dt / J.W) * 46 - J.nx * hand * 10 + 4 + gauss() * 10, -78, 78);
            return new SwingRes { v = v, launch = launch, spray = spray, q = q };
        }

        public static Ball battedBall(double x, double y, SwingRes res)
        {
            double L = res.launch * Math.PI / 180, Sr = res.spray * Math.PI / 180;
            double dx = Math.Sin(Sr), dz = Math.Cos(Sr);
            double la = res.launch;
            double rpm = la < 0 ? -900 + la * 20 : la < 16 ? 200 + la * 28 : Math.Min(4200, Math.Max(650, SPIN_A + la * SPIN_B));
            rpm *= 0.85 + Rnd.Value() * 0.3;
            if (res.bunt) rpm = -200;
            double back = rpm * Math.PI / 30;
            double side = clamp(res.spray / 40, -1.3, 1.3) * 600 * Math.PI / 30 * (la > 5 ? 1 : 0.3);
            return new Ball {
                x = x, y = Math.Max(0.3, y), z = 0.3,
                vx = res.v * Math.Cos(L) * dx, vy = res.v * Math.Sin(L), vz = res.v * Math.Cos(L) * dz,
                sx = back * -dz, sy = side, sz = back * dx, state = "air" };
        }

        // ═════════════ 공 물리 ═════════════
        public static readonly double AIR_K = 0.5 * 1.19 * Math.PI * 0.0366 * 0.0366 / 0.145;
        public static double AERO_CD = 0.28, AERO_CL = 0.8, AERO_CDV = 0.012;
        public static double SPIN_A = -1100, SPIN_B = 110;
        public static double WIND_X = 0, WIND_Z = 0;
        public static void setWind(double[] w) { WIND_X = w != null && w.Length > 0 ? w[0] : 0; WIND_Z = w != null && w.Length > 1 ? w[1] : 0; }
        public static void setAero(double cd, double cl, double cdv = 0, double? sa = null, double? sb = null) { AERO_CD = cd; AERO_CL = cl; AERO_CDV = cdv; if (sa != null) { SPIN_A = sa.Value; SPIN_B = sb.Value; } }

        static void aero(Ball b, double dt)
        {
            double ux = b.vx - WIND_X, uz = b.vz - WIND_Z;
            double v = hypot(ux, b.vy, uz);
            if (v < 0.3) return;
            double w = hypot(b.sx, b.sy, b.sz);
            double Sp = w > 0 ? 0.0366 * w / v : 0;
            double cd = Math.Max(0.2, AERO_CD - AERO_CDV * (v - 40)) + 0.1 * Math.Min(Sp, 0.3);
            double kd = AIR_K * cd * v;
            double ax = -kd * ux, ay = -kd * b.vy, az = -kd * uz;
            if (Sp > 0 && b.state == "air")
            {
                double cl = AERO_CL / (2.32 + 0.4 / Sp), kl = AIR_K * cl * v / w;
                ax += kl * (b.sy * uz - b.sz * b.vy);
                ay += kl * (b.sz * ux - b.sx * uz);
                az += kl * (b.sx * b.vy - b.sy * ux);
                double sd = Math.Exp(-dt / 30); b.sx *= sd; b.sy *= sd; b.sz *= sd;
            }
            b.vx += ax * dt; b.vy += ay * dt; b.vz += az * dt;
        }

        // [Unity 물리] 공 적분 서브스텝: 한 번에 최대 1/SUBSTEP_HZ 초씩 나눠 적분 → 빠른 타구(45m/s)도 한 스텝 19cm 이하.
        // 펜스 관통·바운드 높이 오차가 사라지고, 화면 프레임률과 무관하게 같은 궤적. [12-02] 웹 sim(shared/sim.js PHYS)도 같은 방식이라 HQ=true 가 웹과 같음.
        public static bool HQ = true;
        public const double SUBSTEP_HZ = 240;
        static readonly IntegrateEv subEv = new IntegrateEv();
        public static IntegrateEv integrate(Ball b, double dt, bool world = true, IntegrateEv o = null)
        {
            int n = HQ ? (int)Math.Ceiling(dt * SUBSTEP_HZ - 1e-9) : 1;
            if (n <= 1) return integrate1(b, dt, world, o);
            var ev = o ?? new IntegrateEv();
            ev.landed = ev.wall = ev.over = ev.pole = ev.fwall = false; ev.surf = null; ev.impact = 0;
            double h = dt / n;
            for (int i = 0; i < n; i++)
            {
                integrate1(b, h, world, subEv);
                ev.landed |= subEv.landed; ev.wall |= subEv.wall; ev.over |= subEv.over; ev.pole |= subEv.pole; ev.fwall |= subEv.fwall;
                if (subEv.surf != null) ev.surf = subEv.surf;
                if (subEv.impact > ev.impact) ev.impact = subEv.impact;
            }
            return ev;
        }
        static IntegrateEv integrate1(Ball b, double dt, bool world, IntegrateEv o)
        {
            var ev = o ?? new IntegrateEv();
            ev.landed = ev.wall = ev.over = ev.pole = ev.fwall = false; ev.surf = null; ev.impact = 0;
            b.vy -= G * dt;
            if (b.state == "thrown")
            {
                double sp = hypot(b.vx, b.vy, b.vz), k = 1 - DRAG * 0.5 * sp * dt;
                b.vx *= k; b.vy *= k; b.vz *= k;
            }
            else if (b.state == "air" || b.y > 0.06) aero(b, dt);
            double r0 = hypot(b.x, b.z), px0 = b.x, pz0 = b.z;
            b.x += b.vx * dt; b.y += b.vy * dt; b.z += b.vz * dt;
            if (!world) return ev;
            double r = hypot(b.x, b.z), phi = Math.Atan2(b.x, b.z);
            foreach (var p in POLE) if (b.y < POLE_H && b.y > WALL_H && dist2(b.x, b.z, p[0], p[1]) < 0.35) ev.pole = true;
            if (Math.Abs(phi) <= FOUL + 0.004)
            {
                double R = fenceR(phi);
                if (r >= R - 0.12 && r0 < R + 0.3)
                {
                    if (b.y > WALL_H) { if (r >= R) ev.over = true; }
                    else if (HQ && b.y > WALL_H - 0.1 && b.vx * b.x + b.vz * b.z > 0)
                    {   // [물리+] 펜스 위 레일(쿠션 없는 쇠 모서리): 위로 튀며 넘어가거나(홈런) 그라운드로 튕겨 들어옴
                        double nx = b.x / r, nz = b.z / r, vr = b.vx * nx + b.vz * nz; ev.impact = vr;
                        double h = Hash01(b.x, b.z, 3.1);
                        b.vy = Math.Abs(b.vy) * 0.3 + vr * (0.35 + 0.25 * h) + 0.8;
                        if (h < 0.45) { b.vx -= 0.7 * vr * nx; b.vz -= 0.7 * vr * nz; b.y = WALL_H + 0.02; } // 넘어감
                        else { b.vx -= 1.55 * vr * nx; b.vz -= 1.55 * vr * nz; b.x = nx * (R - 0.15); b.z = nz * (R - 0.15); ev.wall = true; }
                        b.sx = b.sy = b.sz = 0;
                    }
                    else
                    {
                        double nx = b.x / r, nz = b.z / r, vr = b.vx * nx + b.vz * nz;
                        if (vr > 0)
                        {
                            ev.impact = vr;
                            double e = b.y > WALL_H - 0.25 ? 0.25 : 0.42;
                            b.vx -= (1 + e) * vr * nx; b.vz -= (1 + e) * vr * nz;
                            b.vx *= 0.8; b.vz *= 0.8; b.vy *= 0.75;
                            b.sx = b.sy = b.sz = 0;
                        }
                        b.x = nx * (R - 0.15); b.z = nz * (R - 0.15);
                        ev.wall = true;
                    }
                }
            }
            if (Math.Abs(phi) > FOUL + 0.004)
            {
                double R = standR(phi);
                if (r >= R - 0.1 && r0 < R + 0.3)
                {
                    double ad = Math.Abs(phi) * 180 / Math.PI;
                    bool inDug = ad > DUG_SPAN[0] - 0.3 && ad < DUG_SPAN[1] + 0.3;
                    double hTop = ad > DUG_SPAN[1] + 1 ? WALL_FOUL + netH(ad) : WALL_FOUL;
                    if (!inDug && b.y < hTop)
                    {
                        double nx = b.x / r, nz = b.z / r, vr = b.vx * nx + b.vz * nz;
                        if (vr > 0)
                        {
                            ev.impact = vr;
                            bool net = b.y > WALL_FOUL; double e = net ? 0.08 : 0.35;
                            b.vx -= (1 + e) * vr * nx; b.vz -= (1 + e) * vr * nz;
                            double d = net ? 0.3 : 0.8; b.vx *= d; b.vz *= d; b.vy *= net ? 0.3 : 0.75;
                            b.sx = b.sy = b.sz = 0;
                        }
                        b.x = nx * (R - 0.12); b.z = nz * (R - 0.12);
                        ev.fwall = true;
                    }
                }
            }
            if (b.y <= BALL_R)
            {
                b.y = BALL_R;
                string surf = surface(b.x, b.z); bool dirt = surf == "dirt";
                ev.surf = surf;
                double R_ = BALL_R;
                if (b.vy < 0)
                {
                    ev.landed = true;
                    double vin = -b.vy;
                    ev.impact = vin;
                    double e = clamp((dirt ? 0.56 : 0.5) - (dirt ? 0.011 : 0.013) * vin, dirt ? 0.3 : 0.24, 0.56);
                    double mu = dirt ? 0.42 : 0.5;
                    b.vy = vin * e;
                    double slx = b.vx + b.sz * R_, slz = b.vz - b.sx * R_, sl = hypot(slx, slz);
                    if (sl > 1e-6)
                    {
                        double Jt = Math.Min(mu * (1 + e) * vin, sl / 3.5), ux = slx / sl, uz = slz / sl;
                        b.vx -= Jt * ux; b.vz -= Jt * uz;
                        b.sx = b.sx + 2.5 * Jt * uz / R_; b.sz = b.sz - 2.5 * Jt * ux / R_;
                    }
                    b.sy *= 0.5;
                    if (dirt && vin > 2.5)
                    {
                        double hs = Math.Sin(JsRound(b.x * 4) * 12.9898 + JsRound(b.z * 4) * 78.233) * 43758.5453, j = (hs - Math.Floor(hs) - 0.5) * 0.07;
                        double c = Math.Cos(j), sn = Math.Sin(j); double vx = b.vx; b.vx = vx * c - b.vz * sn; b.vz = vx * sn + b.vz * c;
                    }
                    if (HQ && !dirt && vin > 4)
                    {   // [물리+] 잔디도 고르지 않음 — 흙보다 작게 방향이 틀어짐
                        double j = (Hash01(b.x, b.z, 7.7) - 0.5) * 0.045, c = Math.Cos(j), sn = Math.Sin(j); double vx = b.vx; b.vx = vx * c - b.vz * sn; b.vz = vx * sn + b.vz * c;
                    }
                    if (b.vy < 1.0) b.vy = 0;
                    if (b.state == "air" || b.state == "thrown") b.state = "ground";
                }
                if (b.vy == 0)
                {
                    double vh = hypot(b.vx, b.vz);
                    double slx = b.vx + b.sz * R_, slz = b.vz - b.sx * R_, sl = hypot(slx, slz);
                    if (sl > 0.25 && vh > 0.05)
                    {
                        double mk = (dirt ? 0.38 : 0.45) * G, dJ = Math.Min(mk * dt, sl / 3.5), ux = slx / sl, uz = slz / sl;
                        b.vx -= dJ * ux; b.vz -= dJ * uz;
                        b.sx = b.sx + 2.5 * dJ * uz / R_; b.sz = b.sz - 2.5 * dJ * ux / R_;
                    }
                    else
                    {
                        double dec = (dirt ? 2.5 : 4.4) + (dirt ? 0.06 : 0.13) * vh;
                        double ns = Math.Max(0, vh - dec * dt);
                        if (vh > 0) { b.vx *= ns / vh; b.vz *= ns / vh; }
                        b.sx = b.vz / R_; b.sz = -b.vx / R_; b.sy *= 0.9;
                    }
                }
            }
            if (HQ) GroundQuirks(b, px0, pz0);
            return ev;
        }

        // ═════════ [물리+] 땅볼의 불규칙성 (HQ — 웹 sim groundQuirks 와 같음) ═════════
        //  난수 대신 위치 해시 → 같은 타구면 언제나 같은 결과(온라인 락스텝·리플레이에서 양쪽이 같음)
        static double Hash01(double x, double z, double salt)
        {
            double hs = Math.Sin(JsRound(x * 8) * 12.9898 + JsRound(z * 8) * 78.233 + salt * 37.719) * 43758.5453;
            return hs - Math.Floor(hs);
        }
        const double BAG_HALF = 0.19, BAG_H = 0.09;
        static void GroundQuirks(Ball b, double px0, double pz0)
        {
            if (b.holder >= 0 || b.state == "thrown") return;
            double vh = hypot(b.vx, b.vz);
            // 1) 베이스 백(1·2·3루) 맞고 튐 — 낮게 굴러오던 공이 갑자기 솟거나 방향이 틀어짐
            if (b.y < BAG_H + BALL_R && vh > 2.5)
            {
                for (int i = 1; i <= 3; i++)
                {
                    double bx = BASES[i][0], bz = BASES[i][1];
                    if (Math.Abs(b.x - bx) > BAG_HALF + BALL_R || Math.Abs(b.z - bz) > BAG_HALF + BALL_R) continue;
                    if ((b.bagHit & (1 << i)) != 0) continue;
                    b.bagHit |= 1 << i;
                    double h = Hash01(b.x, b.z, i), j = (h - 0.5) * 0.7, c = Math.Cos(j), sn = Math.Sin(j);
                    double vx = b.vx * 0.8, vz = b.vz * 0.8; b.vx = vx * c - vz * sn; b.vz = vx * sn + vz * c;
                    b.vy = Math.Max(b.vy, 1.2 + vh * (0.18 + 0.2 * h)); b.y = Math.Max(b.y, BAG_H);
                    b.sx *= 0.3; b.sz *= 0.3;
                    return;
                }
            }
            // 2) 내야 흙 → 잔디 경계(립)에서 빠른 땅볼이 가끔 튐 (불규칙 바운드)
            if (b.y <= BALL_R + 1e-6 && b.vy == 0 && vh > 9)
            {
                double r0 = hypot(px0, pz0), r1 = hypot(b.x, b.z);
                if (Math.Abs(r1 - r0) > 1e-4 && surface(px0, pz0) == "dirt" && surface(b.x, b.z) == "grass")
                {
                    double h = Hash01(b.x, b.z, 5.3);
                    if (h < 0.35) { b.vy = 0.6 + vh * (0.06 + 0.12 * h); double j = (h - 0.17) * 0.5, c = Math.Cos(j), sn = Math.Sin(j); double vx = b.vx; b.vx = vx * c - b.vz * sn; b.vz = vx * sn + b.vz * c; }
                }
            }
        }
        public static double carry(Ball b0)
        {
            var b = b0.Clone(); b.state = "air";
            for (int i = 0; i < 1500 && b.y > 0; i++) integrate(b, 1.0 / 120, false);
            return JsRound(hypot(b.x, b.z));
        }
        public static double[] runnerXZ(double bp)
        {
            int i = (int)Math.Floor(bp); double f = bp - i;
            var a = BASES[((i % 4) + 4) % 4]; var c = BASES[(((i + 1) % 4) + 4) % 4];
            return new[] { a[0] + (c[0] - a[0]) * f, a[1] + (c[1] - a[1]) * f };
        }
        public const int PITCHER_HAND = 1;
        public static int handOf(string bats) => bats == "L" ? -1 : bats == "S" ? -PITCHER_HAND : 1;
        public static string cpuBats(int club, string team, int slot) { int k = (club * 7 + slot * 5 + (team == "home" ? 3 : 0)) % 14; return k < 4 ? "L" : k == 4 ? "S" : "R"; }
    }
}
