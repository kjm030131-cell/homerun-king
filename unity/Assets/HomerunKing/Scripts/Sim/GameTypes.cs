// GameTypes.cs — sim.js 의 동적 객체들을 타입으로. 필드 이름은 웹 그대로 (스냅샷·문서와 대응).
using System;
using System.Collections.Generic;

namespace HomerunKing.Sim
{
    public partial class Ball
    {
        public bool batted, bounced, touched, bunt, ghost;
        public bool? fair;
        public int holder = -1, thrower = -1, ev;
        public int bagHit; // [물리+] 이미 맞은 베이스 백 (비트 1·2·3루)
        public double throwAt, tx, tz;
    }

    public class Tr { public double react, spd, acc, drift, curve; }

    public class Fielder
    {
        public string pos, ctrl, home;
        public double x, z, ry, act = -99, jt = -99, dv = -99, dvx, dvz, fum = -99, lastMvT, swT = -9, v, blk, mc;
        public int mv;
        public double[] shift;
        public Tr tr;
    }

    public class Runner
    {
        public int rid, target, start, arrived;
        public string pid, name;
        public double b, manual, stealT, tv, v, rdir, slide, heldUntil, pickWait;
        public bool forced, mustReturn, @out, scored, batter, steal, trot, sbTry, overrun, foulRet, ghostBack, tagUp;
        public Runner Clone() => (Runner)MemberwiseClone();
    }

    public class Batter { public string id, name; public int n, slot; public double ht; public int h = 1; public double? _sh, _dp; }

    public class Pitch
    {
        public int id, kmh; public string type, res, mode;
        public double tx, ty, bx, by, k, dc, t0, T, arrive;
        public bool swung, pf, mm, hbp, chk, rel;
        public double? swingAt;
    }

    public class AiSwing { public double at, dt, ax, ay; public string mode; }

    public class Player
    {
        public string id, name, team, pos = "any", bats = "R";
        public int order, bo, ping; public bool ready, conn = true, autoD, pad; public double dcAt, ht;
    }

    public class Settings
    {
        public string name = "", mode = "game", lineup = "humans", pitRot = "inning", fieldCtl = "auto", tod = "night", rules = "real";
        public int innings = 3, derbyOuts = 10, diff = 1, max = 12, size = 0, mo = 0, hitEase = 1, timeLim = 0;
        public bool pub = true, practice;
        public string[] teams = { Clubs.CLUBS[0].name, Clubs.CLUBS[1].name };
        public int[] clubs = { 0, 1 };
        public Settings Clone() { var s = (Settings)MemberwiseClone(); s.teams = (string[])teams.Clone(); s.clubs = (int[])clubs.Clone(); return s; }
    }

    // 네트워크/입력 메시지 (웹 m 객체). 안 쓰는 필드는 기본값
    public class Msg
    {
        public string t, team, side, type, v, pos, name, id, mode, g, text, pw, rules, lineup, pitRot, fieldCtl, tod;
        public int bo, club, @base, ms, innings = -1, derbyOuts = -1, diff = -1, max = -1, size = -1, hitEase = -1, timeLim = -1, mo = -1;
        public bool on, go, q, pubSet, pub; public int[] clubs; public string[] teams;
        public double dt = double.NaN, ax, ay, tx, ty = 0.8, power = 0.8, p = double.NaN, x = double.NaN, z = double.NaN, ry, c, dx, dz;
        public int pid;
    }

    public class GameEvent { public string e; public double at; public Dictionary<string, object> d; public object this[string k] => d != null && d.TryGetValue(k, out var v) ? v : null; }

    public class BatStat { public string id, name, team; public int pa, h, hr, rbi, k, bb, sb; public double max; }
    public class PStat { public string id, name, team; public int outs, r, h, k, bb, hr, bf; }
    public class Stam { public double sta = 100; public int pc, k; }
    public class PA0 { public string key, name, team; public int half, inn, outs, runs, hits, k, bb, hr; public bool noBF; }
    public class DyEntry { public string id, name; public int hr; public double max; public bool done; }
    public class Derby { public List<DyEntry> order; public int idx, outs, n, sw; public bool pr; public double xh; }
    public class Chal { public int pid; public bool call, truth; public string team, req; public double x, y, until; public double[] z; }

    public class Relay { public int ci, k; public double x, z, at; }
    public class TimedGoal { public int i; public double x, z, until; }
    public class Windup { public int i; public double x, z, pw, at; public Relay relay; }
    public class QueuedThrow { public int i, k; public double p, at; }
    public class Roles { public string key; public double t; public int[] cov = { -1, -1, -1, -1, -1 }; public Relay relay; public List<(int, double[])> backup = new List<(int, double[])>(); }

    public class Play
    {
        public double t0, settleSince = -1, holderSince, nextAI, nextRole, trajT, leadDelay, sw, pickAt;
        public int runs, chaser = -1, outs, pickFrom, pickBase;
        public string result, kind = "bip", after;
        public bool err, highlight, relayRel, autoChaseDone, looked;
        public List<double[]> traj;
        public Relay relay, rl;
        public QueuedThrow queuedThrow;
        public Windup windup;
        public TimedGoal autoRun, hurry;
        public Roles roles;
        public int[] cov;
        public double[][] goals;
        public double[] holderGoal, chasePt;
        public double? chaseT;
        public double?[] tiArr; public double[][] ptArr;
        public Dictionary<int, double[]> readE;
        public HashSet<int> dived, jumpTried;
    }

    public class SimpleEv { public int id, i, n, k; public double w, dist, x, z; public bool dive, jump, @out; public string name; }

    public class Club { public string city, name, @short, en, k, c1, c2; public string[][] lineup; public string[] sp; }

    public static class Clubs
    {
        static string[] L(string n, string p, string b) => new[] { n, p, b };
        public static readonly Club[] CLUBS = {
            new Club { city = "서울", name = "LG 트윈스", @short = "LG", en = "TWINS", k = "LG", c1 = "#121216", c2 = "#c30452",
                lineup = new[] { L("홍창기", "RF", "L"), L("신민재", "2B", "L"), L("오스틴", "1B", "R"), L("문보경", "3B", "L"), L("오지환", "SS", "L"), L("박동원", "C", "R"), L("이재원", "LF", "R"), L("천성호", "DH", "L"), L("박해민", "CF", "L") },
                sp = new[] { "치리노스", "톨허스트", "임찬규", "손주영", "송승기" } },
            new Club { city = "대전", name = "한화 이글스", @short = "한화", en = "EAGLES", k = "HE", c1 = "#f37321", c2 = "#1a1a1f",
                lineup = new[] { L("이원석", "CF", "R"), L("페라자", "RF", "S"), L("문현빈", "LF", "L"), L("강백호", "DH", "L"), L("노시환", "3B", "R"), L("채은성", "1B", "R"), L("하주석", "2B", "L"), L("최재훈", "C", "R"), L("심우준", "SS", "R") },
                sp = new[] { "류현진", "문동주", "왕옌청", "황준서" } },
            new Club { city = "대구", name = "삼성 라이온즈", @short = "삼성", en = "LIONS", k = "SL", c1 = "#074ca1", c2 = "#c0c6cf",
                lineup = new[] { L("김지찬", "CF", "L"), L("김성윤", "RF", "L"), L("구자욱", "LF", "L"), L("디아즈", "1B", "L"), L("최형우", "DH", "L"), L("김영웅", "3B", "L"), L("강민호", "C", "R"), L("류지혁", "2B", "L"), L("이재현", "SS", "R") },
                sp = new[] { "후라도", "원태인", "페덱", "양창섭" } },
            new Club { city = "광주", name = "KIA 타이거즈", @short = "KIA", en = "TIGERS", k = "KIA", c1 = "#ea0029", c2 = "#1a1a1f",
                lineup = new[] { L("김호령", "CF", "R"), L("카스트로", "LF", null), L("김도영", "3B", "R"), L("나성범", "DH", "L"), L("김선빈", "2B", "R"), L("오선우", "RF", "L"), L("한준수", "C", "L"), L("박재현", "1B", null), L("박민", "SS", "R") },
                sp = new[] { "네일", "올러", "양현종", "황동하" } },
            new Club { city = "서울", name = "두산 베어스", @short = "두산", en = "BEARS", k = "DB", c1 = "#131230", c2 = "#ed1c24",
                lineup = new[] { L("박찬호", "SS", "R"), L("정수빈", "CF", "L"), L("박준순", "2B", "R"), L("양의지", "C", "R"), L("세베리노", "1B", null), L("김민석", "LF", "L"), L("안재석", "3B", "L"), L("김대한", "RF", "R"), L("윤준호", "DH", "R") },
                sp = new[] { "곽빈", "잭로그", "플렉센", "최승용", "최민석" } },
            new Club { city = "수원", name = "KT 위즈", @short = "KT", en = "WIZ", k = "KT", c1 = "#141414", c2 = "#eb1c24",
                lineup = new[] { L("최원준", "CF", "L"), L("허경민", "3B", "R"), L("김현수", "1B", "L"), L("안현민", "RF", "R"), L("힐리어드", "LF", "L"), L("장성우", "C", "R"), L("김민혁", "DH", "L"), L("류현인", "2B", null), L("이강민", "SS", null) },
                sp = new[] { "사우어", "보쉴리", "소형준", "오원석" } },
            new Club { city = "인천", name = "SSG 랜더스", @short = "SSG", en = "LANDERS", k = "SSG", c1 = "#ce0e2d", c2 = "#ffb81c",
                lineup = new[] { L("정준재", "2B", "L"), L("박성한", "SS", "L"), L("최정", "3B", "R"), L("에레디아", "LF", "R"), L("김재환", "DH", "L"), L("고명준", "1B", "R"), L("최지훈", "CF", "L"), L("전의산", "RF", "L"), L("조형우", "C", "R") },
                sp = new[] { "화이트", "베니지아노", "김건우", "타케다", "김광현" } },
            new Club { city = "창원", name = "NC 다이노스", @short = "NC", en = "DINOS", k = "NC", c1 = "#315288", c2 = "#c7a079",
                lineup = new[] { L("김주원", "SS", "S"), L("박민우", "2B", "L"), L("박건우", "RF", "R"), L("권희동", "LF", "R"), L("서호철", "3B", "R"), L("김형준", "C", "R"), L("도태훈", "1B", "L"), L("고준휘", "DH", null), L("천재환", "CF", "R") },
                sp = new[] { "라일리", "구창모", "테일러", "토다" } },
            new Club { city = "부산", name = "롯데 자이언츠", @short = "롯데", en = "GIANTS", k = "LT", c1 = "#041e42", c2 = "#d00f31",
                lineup = new[] { L("황성빈", "CF", "L"), L("고승민", "1B", "L"), L("레이예스", "RF", "S"), L("윤동희", "LF", "R"), L("전준우", "DH", "R"), L("손호영", "3B", "R"), L("유강남", "C", "R"), L("한태양", "2B", null), L("전민재", "SS", "R") },
                sp = new[] { "로드리게스", "박세웅", "나균안", "김진욱" } },
            new Club { city = "서울", name = "키움 히어로즈", @short = "키움", en = "HEROES", k = "KH", c1 = "#820024", c2 = "#b07f4a",
                lineup = new[] { L("이주형", "CF", "L"), L("박한결", "2B", null), L("임지열", "LF", "R"), L("히우라", "1B", "R"), L("데이비슨", "DH", "R"), L("최주환", "3B", "L"), L("김건희", "C", "R"), L("임병욱", "RF", "L"), L("어준서", "SS", null) },
                sp = new[] { "알칸타라", "안우진", "하영민", "박준현", "유토" } },
        };
        public static int N => CLUBS.Length;
        public static Club clubOf(int i) => CLUBS[((i % N) + N) % N];
        public static (string name, string pos, string bats)? batterOf(int club, int slot)
        {
            var L = clubOf(club).lineup; if (L == null) return null;
            var b = L[(((slot - 1) % 9) + 9) % 9]; if (b == null) return null;
            return (b[0], b[1], b[2]);
        }
        public static string starterOf(int club, int k) { var r = clubOf(club).sp; return r != null && r.Length > 0 ? r[((k % r.Length) + r.Length) % r.Length] : null; }
    }

    public class Rules
    {
        public string id, name; public bool abs; public int innings, maxExtra; public int[] ghost; public int[] startCount = { 0, 0 };
        public double hitEase, humanQ, sweetPull, evMul, foulTipK, cpuPower; public double[] clutch; // [deficit, ease, ev]
        public double humanPitchErr; public double[] perfectPitch; public double pbErr, pbBrk, staminaMul; public bool seqEffect;
        public double cpuReach, autoThrowWait, autoThrowWaitSwitched, humanReach; public bool humanAutoDive, forceAutoField; public double sendHome; public int mercy, timeLim;

        public static readonly Dictionary<string, Rules> ALL = new Dictionary<string, Rules> {
            { "real", new Rules { id = "real", name = "리얼", abs = true, innings = 9, maxExtra = 3, ghost = null, hitEase = 1.0, humanQ = 1.3, sweetPull = 0.25, evMul = 1.0, foulTipK = 0.08, cpuPower = 0.2, clutch = null,
                humanPitchErr = 1.0, perfectPitch = new[] { 0.84, 0.97 }, pbErr = 0.8, pbBrk = 1.04, staminaMul = 1.0, seqEffect = true,
                cpuReach = 1.0, autoThrowWait = 1.1, autoThrowWaitSwitched = 0.7, humanReach = 1.15, humanAutoDive = true, forceAutoField = false, sendHome = -0.05, mercy = 0, timeLim = 0 } },
            { "casual", new Rules { id = "casual", name = "캐주얼", abs = false, innings = 3, maxExtra = 1, ghost = new[] { 1, 2 }, hitEase = 1.06, humanQ = 1.1, sweetPull = 0.35, evMul = 1.06, foulTipK = 0.12, cpuPower = 0.4, clutch = new[] { 3, 1.12, 1.03 },
                humanPitchErr = 0.8, perfectPitch = new[] { 0.8, 0.98 }, pbErr = 0.75, pbBrk = 1.05, staminaMul = 0.5, seqEffect = true,
                cpuReach = 0.9, autoThrowWait = 0.9, autoThrowWaitSwitched = 0.6, humanReach = 1.3, humanAutoDive = true, forceAutoField = true, sendHome = -0.25, mercy = 10, timeLim = 0 } },
        };
        public static Rules Of(string id) => id != null && ALL.TryGetValue(id, out var r) ? r : ALL["real"];
    }
}
