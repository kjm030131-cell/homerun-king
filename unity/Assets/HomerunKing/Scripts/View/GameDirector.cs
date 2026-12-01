// GameDirector.cs — 1대1 경기: 이식한 Sim(Game)을 돌리고 화면(선수·공·카메라)·입력·소리를 연결
//
// [11-30 개편] 끊김·순간이동 제거
//  - 시뮬은 60Hz 고정 틱(웹 서버 Room 과 같은 간격). 화면은 직전 두 틱 사이를 보간 → 프레임률(30~144)과 무관하게 매끄럽고 같은 결과
//  - 주자 모델은 주자 ID(rid)로 고정. 예전엔 alive() 순번이라 앞 주자가 아웃·득점되면 모델이 다른 주자 자리로 휙 넘어갔음
//  - 타자 → 타자주자: 타석 모델 자리에서 주자 모델이 이어받아 출발(홈플레이트에서 갑자기 나타나지 않음)
//  - 위치·회전·이동 애니메이션은 PlayerMotor(속도 블렌드트리·따라잡기·회전 제한)
//  - 공은 BallView(최소 화면 크기·잔상·그림자·회전), 타구 카메라는 공을 화면 안에 두고 거리 따라 줌
//
// [11-30 2차] 모션·물리·경기장·게임성·멀티
//  - ProceduralMotion: 수비 시선·글러브 IK·스플릿 스텝, 주자 대시 드라이브·뱅킹, 베이스 라운딩(바나나 주로)
//  - ImpactFx: 바운드 흙먼지/잔디, 슬라이딩·다이빙 먼지, 펜스 충돌, 홈런 때 관중석 플래시
//  - 루심 3명 + 1·3루 베이스 코치 (투구 때 루심은 준비 자세)
//  - 구종 예측: 타석에서 1 직구 계열 · 2 변화구 · 3 오프스피드 · 0 해제 (맞히면 컨택 범위 ↑, 틀리면 ↓)
//  - 1:1 온라인(락스텝): NetLink.Current 가 있으면 입력을 Lockstep 으로 보내고 확정된 틱만 진행
using System.Collections.Generic;
using HomerunKing.Net;
using HomerunKing.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HomerunKing.View
{
    public static class MatchSetup { public static int myClub = 1, cpuClub = 0, innings = 3; public static string rules = "casual", mode = "game"; public static bool practice;
        // 온라인: 호스트가 정해서 START 로 보냄
        public static uint seed = 1; public static int hostClub = 1, guestClub = 0; public static string hostName = "호스트", guestName = "게스트"; }

    public class GameDirector : MonoBehaviour
    {
        public GameObject playerPrefab; public RuntimeAnimatorController ctrl; public Transform ball; public Transform pciRoot; public Camera cam;
        // 애니메이션 타이밍(초): 빌더가 클립에서 측정해서 넣음
        public float pitchRelease = 1.9f, pitchLen = 2.8f, swingContact = 0.55f, swingLen = 2f, throwRelease = 0.35f, throwLen = 1.3f;
        public float sprintClipSpeed = 7.2f; // 질주 클립 1배속 지면 속도(m/s) — PlayerMotor 블렌드트리와 맞춤
        public Game G; public static string ME = "me"; public Lockstep net; long simTick; // net: 온라인 대전일 때만
        public const double STEP = 1.0 / 60; // 시뮬 고정 틱
        public System.Action<GameEvent> onEvent; // 전광판·HUD 가 경기 이벤트를 받음
        public System.Action<string, double, double, double> onSwing; public System.Action<float> onPitchSent; public System.Action<string, Color> onFeedback; // HUD: 내 스윙·투구·짧은 피드백
        // 타격 시점 (웹 client/game/camera.js batCam 0~4 그대로, V 로 순환)
        public static readonly string[] BatCamNames = { "기본 (포수 바로 뒤)", "가까이 (존 크게)", "중계 망원", "스트라이크존 정면 (가까이)", "스트라이크존 정면 (멀리)" };
        public int batCam; public string toast; public float toastAt = -9;
        public void Toast(string t) { toast = t; toastAt = Time.time; }
        void Awake() { batCam = Mathf.Clamp(PlayerPrefs.GetInt("batCam", 0), 0, BatCamNames.Length - 1); }
        float excite; // 관중 흥분도(홈런·안타 때 오르고 천천히 식음) → 관중 셰이더 전역값
        public bool myBat => G != null && G.players.TryGetValue(ME, out var p) && p.team == G.batTeam;

        readonly List<PlayerRig> fv = new List<PlayerRig>();
        readonly Dictionary<int, PlayerRig> runnerRigs = new Dictionary<int, PlayerRig>();
        readonly Stack<PlayerRig> runnerPool = new Stack<PlayerRig>();
        readonly Dictionary<PlayerRig, PlayerMotor> motors = new Dictionary<PlayerRig, PlayerMotor>();
        readonly Dictionary<PlayerRig, ProceduralMotion> pms = new Dictionary<PlayerRig, ProceduralMotion>();
        readonly List<PlayerRig> crew = new List<PlayerRig>(); // 루심 3 + 베이스 코치 2 (1B 코치, 3B 코치)
        int splitPid = -1; double lastBallVy; string guessKey;
        PlayerRig bat, ump; BallView ballView;
        public Vector2 cursor = new Vector2(0, 0.8f); public string pitchKey = "FB"; public float gauge = -1, gaugeT; public string lastTiming; public float lastTimingAt = -9; public double lastDtMs;
        int seenPitch = -1, swingAnimPid = -1; float camShake; bool batterHanded; float pitchStartAt; bool pendingPitchAnim;
        double acc; Snap prev = new Snap(), cur = new Snap();
        string lastTeamFielding;

        // 화면에 그리는 시각 = 직전 틱과 현재 틱 사이 (보간 기준)
        public double DisplayNow => G.now - STEP + acc;

        // ── 한 틱의 위치 기록(보간용) ──
        class Snap
        {
            public double now; public int nf; public string team;
            public readonly float[] fx = new float[12], fz = new float[12], fry = new float[12];
            public readonly Dictionary<int, double> rb = new Dictionary<int, double>();
            public bool hasBall; public Vector3 ball;
            public void Capture(Game G)
            {
                now = G.now; team = G.fieldTeam; nf = Mathf.Min(G.fielders.Count, fx.Length);
                for (int i = 0; i < nf; i++) { var f = G.fielders[i]; fx[i] = (float)f.x; fz[i] = (float)f.z; fry[i] = (float)f.ry; }
                rb.Clear(); foreach (var r in G.runners) if (!r.@out && !r.scored) rb[r.rid] = r.b;
                hasBall = G.ball != null && G.ball.state != "dead";
                if (hasBall) ball = U(G.ball.x, G.ball.y, G.ball.z);
            }
            public void CopyFrom(Snap o)
            {
                now = o.now; team = o.team; nf = o.nf;
                System.Array.Copy(o.fx, fx, nf); System.Array.Copy(o.fz, fz, nf); System.Array.Copy(o.fry, fry, nf);
                rb.Clear(); foreach (var kv in o.rb) rb[kv.Key] = kv.Value;
                hasBall = o.hasBall; ball = o.ball;
            }
        }

        void Start()
        {
            PlayerMotor.SprintClipSpeed = sprintClipSpeed;
            if (NetLink.Current != null && NetLink.Current.connected)
            {   // 온라인 1:1 — 양쪽이 같은 시드·같은 순서로 같은 경기를 만듦 (호스트 = 원정 "me", 게스트 = 홈 "p2")
                net = new Lockstep(NetLink.Current); ME = net.localId;
                Rnd.Mulberry(MatchSetup.seed);
                G = new Game(MatchSetup.rules);
                G.addPlayer("me", MatchSetup.hostName); G.addPlayer("p2", MatchSetup.guestName);
                G.applySettings(new Msg { innings = MatchSetup.innings, mode = "game", clubs = new[] { MatchSetup.hostClub, MatchSetup.guestClub }, pitRot = "inning", tod = "night" });
                foreach (var (id, tm) in new[] { ("me", "away"), ("p2", "home") }) { var pl = G.players[id]; pl.team = tm; pl.autoD = true; pl.ping = 300; } // ping: 스윙 유예(입력 왕복 시간 감안)
                G.start();
            }
            else
            {
                ME = "me"; net = null;
                G = new Game(MatchSetup.rules);
                G.addPlayer(ME, "나");
                G.applySettings(new Msg { innings = MatchSetup.innings, mode = MatchSetup.practice ? "practice" : MatchSetup.mode, clubs = new[] { MatchSetup.myClub, MatchSetup.cpuClub }, pitRot = "inning", tod = "night" });
                G.players[ME].team = "away"; G.players[ME].autoD = true; // 수비는 CPU 보조
                bool auto = PlayerPrefs.GetInt("hk_autoplay", 0) == 1; // 점검용: CPU 대 CPU (HomerunKing/Test/모션 점검)
                if (auto) { G.players[ME].team = "spec"; gameObject.AddComponent<MotionProbe>().D = this; }
                G.start();
            }
            for (int i = 0; i < 9; i++) { var f = Spawn($"F{i}"); fv.Add(f); pms[f].kind = i <= 1 ? ProceduralMotion.Kind.None : ProceduralMotion.Kind.Fielder; } // 투수·포수는 클립 위주
            for (int i = 0; i < 5; i++) { var r = Spawn($"R{i}"); r.gameObject.SetActive(false); runnerPool.Push(r); pms[r].kind = ProceduralMotion.Kind.Runner; }
            SpawnCrew();
            bat = Spawn("Batter"); ump = Spawn("Umpire"); ump.SetRole(Role.Umpire); ump.SetUniform(PlayerRig.Ump);
            M(ump).Snap(new Vector3(0.15f, 0, -2.3f), 0); M(ump).Hold("Umpire");
            // 포수·주심은 타격 시점에서 가림(레이어 31, 그림자는 남음)
            foreach (var t in fv[1].GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
            foreach (var t in ump.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
            ballView = ball.GetComponent<BallView>();
            cur.Capture(G); prev.CopyFrom(cur);
        }
        PlayerRig Spawn(string n)
        {
            var g = Instantiate(playerPrefab); g.name = n;
            var a = g.GetComponent<Animator>(); a.runtimeAnimatorController = ctrl; a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (!g.TryGetComponent<PlayerMotor>(out var mo)) mo = g.AddComponent<PlayerMotor>(); // ?? 는 Unity 가짜 null 때문에 쓰면 안 됨
            if (!g.TryGetComponent<ProceduralMotion>(out var pm)) pm = g.AddComponent<ProceduralMotion>();
            var rig = g.GetComponent<PlayerRig>(); motors[rig] = mo; pms[rig] = pm;
            return rig;
        }
        PlayerMotor M(PlayerRig r) => motors[r];
        static Vector3 U(double x, double y, double z) => new Vector3(-(float)x, (float)y, (float)z); // sim → Unity
        static float YawOf(double simRy) => -(float)simRy * Mathf.Rad2Deg;                           // sim ry → Unity yaw(도)

        void Update()
        {
            if (G == null) return;
            if (Time.timeScale == 0) return; // Esc 일시정지 (GameUI)
            if (hitStopUntil > 0 && Time.unscaledTime >= hitStopUntil) { hitStopUntil = -1; Time.timeScale = 1; }
            float fdt = Mathf.Min(Time.deltaTime, 0.1f);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (net != null) net.Pump(Time.unscaledTime);
            HandleInput();
            acc += fdt; int n = 0;
            while (n < 10)
            {
                // 온라인 게스트: 호스트가 확정한 틱까지만. 밀려 있으면(6틱 넘게) 박자와 상관없이 따라잡음
                bool due = acc >= STEP || (net != null && net.Backlog(simTick) > 6);
                if (!due || (net != null && !net.CanTick(simTick))) break;
                if (net != null) { var ins = net.Take(simTick); if (ins != null) foreach (var (pid, m) in ins) G.handle(pid, m); }
                prev.CopyFrom(cur);
                double vy0 = G.ball != null ? G.ball.vy : 0;
                G.tick(STEP); acc = System.Math.Max(0, acc - STEP); n++; simTick++;
                cur.Capture(G);
                BounceFx(vy0);
                foreach (var e in G.takeEvents()) OnEvent(e);
                if (net != null && simTick % 120 == 0) net.Hash(simTick, Lockstep.StateHash(G));
            }
            if (net != null) { net.Flush(); if (acc > STEP * 3) acc = STEP; NetStatus(); }
            else if (acc >= STEP) acc = 0; // 너무 밀리면(로딩 멈춤 등) 버림
            Perf.Add("sim", sw.Elapsed.TotalMilliseconds); sw.Restart();
            SyncView((float)(acc / STEP), fdt);
            Perf.Add("view", sw.Elapsed.TotalMilliseconds);
            excite = Mathf.Max(0, excite - fdt * 0.12f);
            Shader.SetGlobalFloat("_CrowdExcite", excite);
        }

        // ── 입력 ──
        void HandleInput()
        {
            var ms = Mouse.current; var kb = Keyboard.current; if (ms == null) return;
            // 커서: 홈플레이트 평면(z=0)에 마우스 레이
            var ray = cam.ScreenPointToRay(ms.position.ReadValue());
            if (Mathf.Abs(ray.direction.z) > 1e-4f) { float t = (0 - ray.origin.z) / ray.direction.z; var p = ray.origin + ray.direction * t; cursor = new Vector2(Mathf.Clamp(p.x, -0.75f, 0.75f), Mathf.Clamp(p.y, 0.1f, 1.7f)); }
            double now = DisplayNow; // 화면에 보이는 공 기준으로 타이밍 판정
            if (myBat && kb != null && kb.vKey.wasPressedThisFrame) { batCam = (batCam + 1) % BatCamNames.Length; PlayerPrefs.SetInt("batCam", batCam); Toast("타격 시점: " + BatCamNames[batCam]); }
            if (myBat)
            {
                bool c = ms.leftButton.wasPressedThisFrame || (kb != null && kb.spaceKey.wasPressedThisFrame), pw = ms.rightButton.wasPressedThisFrame;
                if ((c || pw) && G.phase == "pitching" && G.pitch != null && !G.pitch.swung && now > G.pitch.t0)
                {
                    var p = G.pitch; double d = now - p.arrive;
                    double sx = -cursor.x, sy = cursor.y; // 커서(Unity) → sim
                    Send(new Msg { t = "swing", pid = p.id, mode = pw ? "power" : "contact", dt = d, ax = sx - p.tx, ay = sy - p.ty });
                    onSwing?.Invoke(G.buntStance ? "bunt" : pw ? "power" : "contact", d, sx - p.tx, sy - p.ty);
                    lastDtMs = d * 1000; lastTiming = d < -0.05 ? "EARLY" : d > 0.05 ? "LATE" : "PERFECT"; lastTimingAt = Time.time;
                }
                if (kb != null && kb.bKey.wasPressedThisFrame) { bool on = !G.buntStance; Send(new Msg { t = "bunt", on = on }); onFeedback?.Invoke(on ? "번트 자세 · 공 들어올 때 클릭" : "강공 자세", new Color(0.62f, 0.82f, 1f)); }
                // 구종 예측 (투구 전·와인드업 초반까지): 1 직구 계열 · 2 변화구 · 3 오프스피드 · 0 해제
                if (kb != null && G.mode == "game" && G.batter != null && G.batter.id == ME)
                {
                    string g = kb.digit1Key.wasPressedThisFrame ? "FB" : kb.digit2Key.wasPressedThisFrame ? "BRK" : kb.digit3Key.wasPressedThisFrame ? "OFF" : kb.digit0Key.wasPressedThisFrame ? "" : null;
                    if (g != null && (G.phase == "pitch" || (G.phase == "pitching" && G.pitch != null && now < G.pitch.t0 - 0.4)))
                    {
                        guessKey = g.Length == 0 ? null : g; Send(new Msg { t = "guess", g = guessKey });
                        onFeedback?.Invoke(guessKey == null ? "예측 해제" : "예측: " + GuessName(guessKey), new Color(0.75f, 0.9f, 1f));
                    }
                }
            }
            else if (G.phase == "pitch" && G.pitcherCtrl() == ME)
            {
                if (kb != null) { var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key }; for (int i = 0; i < 6; i++) if (keys[i].wasPressedThisFrame) pitchKey = S.PITCH_KEYS[i]; }
                if (ms.leftButton.wasPressedThisFrame)
                {
                    if (gauge < 0) { gauge = 0; gaugeT = Time.time; }
                    else { Send(new Msg { t = "pitch", type = pitchKey, tx = -cursor.x, ty = cursor.y, power = gauge }); onPitchSent?.Invoke(gauge); gauge = -1; }
                }
                if (kb != null && kb.qKey.wasPressedThisFrame) Send(new Msg { t = "pick" });
            }
            if (gauge >= 0) gauge = Mathf.PingPong((Time.time - gaugeT) * 1.1f, 1.15f);
            if (myBat && kb != null && kb.rKey.wasPressedThisFrame) Send(new Msg { t = "steal" });
            // ABS 챌린지 (주심 콜 직후 3.2초) · 주루 (E 추가 진루 / Q 귀루)
            if (kb != null && kb.cKey.wasPressedThisFrame && G.chal != null && G.chal.req == null && G.chal.team == G.players[ME].team) { Send(new Msg { t = "challenge" }); onFeedback?.Invoke("ABS 챌린지 신청!", new Color(0.35f, 0.72f, 1f)); }
            if (kb != null && G.phase == "live" && G.batTeam == G.players[ME].team)
            {
                if (kb.eKey.wasPressedThisFrame) { Send(new Msg { t = "run", go = true }); onFeedback?.Invoke("전 주자 추가 진루!", new Color(1f, 0.81f, 0.25f)); }
                if (kb.qKey.wasPressedThisFrame) { Send(new Msg { t = "run", go = false }); onFeedback?.Invoke("귀루!", new Color(0.62f, 0.82f, 1f)); }
            }
        }

        static int I(object o) => o == null ? -1 : System.Convert.ToInt32(o);
        public static string GuessName(string g) => g == "FB" ? "직구 계열" : g == "BRK" ? "변화구" : g == "OFF" ? "오프스피드" : "";
        public string GuessKey => guessKey;

        // 입력: 혼자면 바로 시뮬에, 온라인이면 락스텝으로 (호스트는 다음 틱에 적용, 게스트는 호스트에 보냄)
        void Send(Msg m) { if (net != null) net.Local(m); else G.handle(ME, m); }

        // 온라인 상태(끊김·동기화 어긋남)를 토스트로
        float netWarnAt = -9;
        void NetStatus()
        {
            if (net.error != null && Time.time - netWarnAt > 6) { netWarnAt = Time.time; Toast("온라인: " + net.error); }
            else if (net.desync && Time.time - netWarnAt > 10) { netWarnAt = Time.time; Toast("경고: 두 화면의 경기 상태가 어긋났습니다"); }
        }
        void OnDestroy() { if (net != null) { net.link.Close(); net = null; } }

        // 공이 땅에 튈 때: 흙이면 먼지, 잔디면 파편 + 작은 먼지 (세게 떨어질수록 크게)
        void BounceFx(double vy0)
        {
            var b = G.ball; if (b == null) { lastBallVy = 0; return; }
            if (vy0 < -2.2 && b.vy >= 0 && b.y < 0.25 && b.holder < 0)
            {
                float imp = Mathf.Clamp01((float)(-vy0 - 2.2) / 14f);
                var p = U(b.x, 0.03, b.z); var v = new Vector3(-(float)b.vx, 0, (float)b.vz);
                if (S.surface(b.x, b.z) == "dirt") ImpactFx.Dust(p, v * 0.05f, 0.35f + imp * 0.9f, 4 + (int)(imp * 10));
                else { ImpactFx.Turf(p, v, 3 + (int)(imp * 8)); if (imp > 0.4f) ImpactFx.Dust(p, v * 0.03f, 0.3f, 2); }
            }
            lastBallVy = b.vy;
        }

        // ── 이벤트 → 애니메이션·소리 ──
        void OnEvent(GameEvent e)
        {
            onEvent?.Invoke(e);
            if (e.e == "hr") excite = 1f; else if (e.e == "hit" || e.e == "score") excite = Mathf.Max(excite, 0.55f); else if (e.e == "contact") excite = Mathf.Max(excite, 0.2f);
            switch (e.e)
            {
                case "contact":
                    {
                        string grade = e["grade"] as string; int foul = I(e["foul"]);
                        Sfx.Play(foul == 1 ? "bat_tip" : grade == "perfect" ? "bat_perfect" : grade == "good" ? "bat_good" : "bat_weak", 1, 0.03f);
                        // 타격감: 히트스톱(맞는 순간 아주 잠깐 멈춤) + 타구 속도만큼 화면 흔들림·줌 펀치 + 강한 타구는 관중 함성
                        float ev = e["ev"] != null ? System.Convert.ToSingle(e["ev"]) : 100f;
                        if (foul != 1)
                        {
                            float stop = grade == "perfect" ? 0.11f : grade == "good" ? 0.075f : 0.04f;
                            if (Settings.HitStop == 1) { Time.timeScale = 0.03f; hitStopUntil = Time.unscaledTime + stop; }
                            camShake = Mathf.Max(camShake, Mathf.Clamp01((ev - 90f) / 90f) * 0.35f + (grade == "perfect" ? 0.15f : 0));
                            fovKick = grade == "perfect" ? -7f : grade == "good" ? -4f : -2f;
                            if (ev > 150) Sfx.Swell(0.6f + Mathf.Clamp01((ev - 150) / 40f) * 0.3f, 2.5f);
                        }
                        else camShake = Mathf.Max(camShake, 0.06f);
                        onImpact?.Invoke(grade, ev, foul == 1);
                        if (foul == 1) foulPid = I(e["pid"]); // 파울: 타자는 타석에서 지켜봄 (주자 모델로 안 넘김)
                        hitAt = Time.time;
                        break;
                    }
                case "catch":
                    {
                        if (I(e["pitch"]) == 1) Sfx.Play("mitt_pop", 0.9f); else Sfx.Play("mitt_soft", 0.7f);
                        int i = I(e["i"]);  // 수비수 모델이 시뮬 위치보다 늦으면 포구 순간 공 옆으로 (안 잡았는데 아웃처럼 보이던 것)
                        if (I(e["pitch"]) != 1 && i >= 0 && i < fv.Count && i < G.fielders.Count) { var f = G.fielders[i]; var tp = U(f.x, 0, f.z); tp.y = Ground.Y(tp.x, tp.z); var mo = M(fv[i]); if ((fv[i].transform.position - tp).sqrMagnitude > 0.25f) mo.Snap(tp, fv[i].transform.eulerAngles.y); }
                        break;
                    }
                case "hr": Sfx.Play("crowd_cheer", 1, 0.02f); Sfx.Swell(0.95f, 5f); flashUntil = Time.time + 4.5f; break;
                case "hit": Sfx.Play("crowd_cheer", 0.5f); ImpactFx.CrowdFlashes(25); break;
                case "guessResult":
                    if ((e["bid"] as string ?? (G.batter != null ? G.batter.id : null)) == ME || myBat)
                    { bool ok = I(e["ok"]) == 1; onFeedback?.Invoke(ok ? "예측 적중! 컨택 범위 ↑" : "예측 빗나감", ok ? new Color(0.45f, 1f, 0.6f) : new Color(1f, 0.55f, 0.5f)); }
                    break;
                case "out": if ((e["kind"] as string) == "k") Sfx.Play("crowd_groan", 0.45f); break;
                case "wall": Sfx.Play("fence_hit", 0.8f); if (G.ball != null) ImpactFx.Dust(U(G.ball.x, G.ball.y, G.ball.z), Vector3.up * 0.3f, 0.5f, 5); break;
                case "release": Sfx.Play("whoosh", 0.25f); break;
                case "throw":
                    {   // 송구: 릴리스 순간에 맞춰 송구 클립을 릴리스 프레임부터 (팔로스루)
                        int i = I(e["i"]); if (i < 0 || i >= fv.Count || i >= G.fielders.Count) break;
                        if (G.fielders[i].pos == "P" && G.phase == "pitching") break;
                        float t0 = Mathf.Max(0, throwRelease - 0.18f);
                        M(fv[i]).Action("Throw", throwLen - t0, 0.08f, t0);
                        break;
                    }
                case "dive":
                    {   // 다이빙: 클립이 옆으로 몸을 날리는 동작이라 진행 방향에서 65° 돌려서 고정 (웹 clips.json yaw -65 와 같은 보정)
                        int i = I(e["i"]); if (i < 0 || i >= fv.Count || i >= G.fielders.Count) break;
                        var f = G.fielders[i];
                        M(fv[i]).Action("Dive", 1.9f, 0.06f, 0.55f, YawOf(f.ry) + 65f);
                        diveFx[fv[i]] = Time.time + 0.35f; // 몸이 땅에 닿는 순간쯤 먼지
                        break;
                    }
                case "slide":
                    {
                        int rid = I(e["rid"]);
                        if (runnerRigs.TryGetValue(rid, out var r)) { M(r).Action("Slide", 1.05f, 0.08f); slideFx[r] = Time.time + 0.75f; }
                        break;
                    }
            }
        }
        readonly Dictionary<PlayerRig, float> slideFx = new Dictionary<PlayerRig, float>(), diveFx = new Dictionary<PlayerRig, float>(); float flashUntil = -9;
        readonly List<PlayerRig> fxDone = new List<PlayerRig>();
        void UpdateFx()
        {
            // 슬라이딩: 0.75초 동안 몸 아래에서 계속 먼지
            fxDone.Clear();
            foreach (var kv in slideFx) { if (Time.time > kv.Value || !kv.Key.gameObject.activeInHierarchy) { fxDone.Add(kv.Key); continue; } var p = kv.Key.transform.position; ImpactFx.Dust(new Vector3(p.x, 0.05f, p.z), M(kv.Key).Velocity * 0.25f, 0.55f, 2); }
            foreach (var r in fxDone) slideFx.Remove(r);
            fxDone.Clear();
            foreach (var kv in diveFx) { if (Time.time < kv.Value) continue; fxDone.Add(kv.Key); var p = kv.Key.transform.position + kv.Key.transform.right * -0.8f; if (S.surface(-p.x, p.z) == "dirt") ImpactFx.Dust(new Vector3(p.x, 0.05f, p.z), Vector3.zero, 0.8f, 10); else ImpactFx.Turf(new Vector3(p.x, 0.05f, p.z), Vector3.zero, 10); }
            foreach (var r in fxDone) diveFx.Remove(r);
            // 홈런: 4.5초 동안 관중석 곳곳에서 카메라 플래시
            if (Time.time < flashUntil) ImpactFx.CrowdFlashes(Random.Range(2, 6));
        }
        float hitAt = -9; float hitStopUntil = -1, fovKick; public System.Action<string, float, bool> onImpact; float swingEndAt; bool swingEndPending; int foulPid = -1;

        // ── 화면 동기화 ──
        void SyncView(float alpha, float dt)
        {
            SyncFielders(alpha, dt);
            SyncRunners(alpha, dt);
            SyncBatter();
            SyncCrew(dt);
            UpdateFx();
            SyncBall(alpha, dt);
            pciRoot.gameObject.SetActive(false); // PCI 는 HUD(GameUI)가 화면에 그림
            UpdateCamera(dt);
        }

        void SyncFielders(float alpha, float dt)
        {
            bool interp = prev.nf == cur.nf && prev.team == cur.team;
            bool teamChanged = lastTeamFielding != G.fieldTeam;
            // ── 몸 쓰기 입력 (ProceduralMotion) ──
            var gb = G.ball; bool live = G.phase == "live", pitchLive = G.phase == "pitching";
            Vector3 bpos = cur.hasBall ? cur.ball : Vector3.zero;
            Vector3 bvel = gb != null ? new Vector3(-(float)gb.vx, (float)gb.vy, (float)gb.vz) : Vector3.zero;
            // 글러브 뻗기: 공(뜬공·땅볼·송구)에 가장 가깝고 공이 다가오는 야수 한 명
            int reachI = -1; float best = 3.2f;
            if (live && gb != null && gb.holder < 0 && cur.hasBall)
                for (int i = 2; i < fv.Count && i < G.fielders.Count; i++)
                {
                    var d = bpos - (fv[i].transform.position + Vector3.up * 1.1f); float dist = d.magnitude;
                    if (dist < best && Vector3.Dot(bvel - M(fv[i]).Velocity, d) < 0) { best = dist; reachI = i; }
                }
            // 스플릿 스텝: 공이 홈에 들어오기 직전 한 번
            if (pitchLive && G.pitch != null && splitPid != G.pitch.id && DisplayNow >= G.pitch.arrive - 0.12)
            { splitPid = G.pitch.id; for (int i = 2; i < fv.Count; i++) pms[fv[i]].SplitStep(); }
            Vector3 lookAt = live && cur.hasBall ? bpos : new Vector3(0, 1.0f, 0.4f);
            for (int i = 0; i < fv.Count; i++)
            {
                var r = fv[i]; bool on = i < G.fielders.Count;
                if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on);
                if (!on) continue;
                var f = G.fielders[i]; var mo = M(r);
                {
                    var pm = pms[r]; bool of = f.pos == "LF" || f.pos == "CF" || f.pos == "RF";
                    pm.hasLook = live ? cur.hasBall : (pitchLive || G.phase == "pitch"); pm.look = lookAt;
                    pm.hasReach = i == reachI; if (pm.hasReach) { var rt = bpos + bvel * 0.06f; rt.y = Mathf.Max(0.15f, rt.y); pm.reach = rt; }
                    pm.readyLean = pitchLive && (gb == null || !gb.batted) ? (of ? 0.5f : 1f) : 0f;
                }
                float x = cur.fx[i], z = cur.fz[i], ry = cur.fry[i];
                if (interp && i < prev.nf) { x = Mathf.Lerp(prev.fx[i], x, alpha); z = Mathf.Lerp(prev.fz[i], z, alpha); ry = Mathf.LerpAngle(prev.fry[i] * Mathf.Rad2Deg, ry * Mathf.Rad2Deg, alpha) * Mathf.Deg2Rad; }
                var target = U(x, 0, z); target.y = Ground.Y(target.x, target.z);
                if (teamChanged)
                {   // 공수 교대: 새 팀이 수비 위치에 바로 섬(교대는 화면 전환 사이라 순간 배치가 자연스러움)
                    r.SetRole(f.pos == "C" ? Role.Catcher : f.pos == "P" ? Role.Pitcher : Role.Fielder); Uniformize(r, G.fieldTeam);
                    mo.Snap(target, YawOf(ry)); mo.Release();
                }
                mo.SetMoveState(f.pos == "P" && G.phase != "live" ? "MovePIdle" : "MoveReady");
                // 투수: 투구 동작은 실제 릴리스 시각에 클립의 릴리스 프레임이 오도록
                if (f.pos == "P" && G.phase == "pitching" && G.pitch != null)
                {
                    double now = DisplayNow;
                    if (seenPitch != G.pitch.id)
                    {
                        seenPitch = G.pitch.id; float startIn = (float)(G.pitch.t0 - now) - pitchRelease;
                        if (startIn > 0) { pendingPitchAnim = true; pitchStartAt = Time.time + startIn; }
                        else { pendingPitchAnim = false; M(r).Action("Pitch", pitchLen + startIn, 0.1f, -startIn); }
                    }
                    if (pendingPitchAnim && Time.time >= pitchStartAt) { pendingPitchAnim = false; mo.Action("Pitch", pitchLen, 0.1f); }
                    // 투구 동작 중엔 마운드에 그대로 (예전엔 시뮬 위치를 10.5m/s 로 쫓아가며 다리 안 움직이고 미끄러짐). 동작 끝나면 뛰어서 따라감
                    if (mo.InAction || pendingPitchAnim) mo.Stay(180f, dt); else mo.Drive(target, 180f, dt);
                    continue;
                }
                // 포수: 자리에 있을 땐 앉은 자세, 자리로 돌아가는 중(0.4m 넘게 떨어짐)이면 일어나서 걸어감 — 앉은 채 미끄러지던 것
                bool cHome = (new Vector3(target.x, 0, target.z) - new Vector3(r.transform.position.x, 0, r.transform.position.z)).sqrMagnitude < 0.16f;
                if (f.pos == "C" && G.phase != "live" && cHome) { mo.Hold("Catcher"); mo.Drive(target, 0f, dt, false); continue; }
                if (f.pos == "C" && mo.State == "Catcher") mo.Release();
                mo.accel = G.phase == "live" ? 45f : 18f; mo.Drive(target, YawOf(ry), dt);
            }
            lastTeamFielding = G.fieldTeam;
        }

        readonly HashSet<int> seenRid = new HashSet<int>(); readonly List<int> dropRid = new List<int>();
        void SyncRunners(float alpha, float dt)
        {
            seenRid.Clear();
            if (G.phase != "lobby")
                foreach (var rn in G.runners)
                {
                    if (rn.@out || rn.scored) continue;
                    if (rn.batter && (rn.b < 0.01 || (G.pitch != null && foulPid == G.pitch.id))) continue; // 아직 타석이거나 파울(타자 모델이 그림)
                    seenRid.Add(rn.rid);
                    double b = cur.rb.TryGetValue(rn.rid, out var bc) ? bc : rn.b;
                    if (prev.rb.TryGetValue(rn.rid, out var bp)) b = bp + (b - bp) * alpha;
                    var target = RunnerPos(b, rn);
                    float faceMound = Mathf.Atan2(0 - target.x, Ground.MoundZ - target.z) * Mathf.Rad2Deg;
                    if (!runnerRigs.TryGetValue(rn.rid, out var r))
                    {
                        r = runnerPool.Count > 0 ? runnerPool.Pop() : Spawn($"R{runnerRigs.Count + runnerPool.Count}");
                        runnerRigs[rn.rid] = r;
                        r.gameObject.SetActive(true);
                        r.SetRole(Role.Runner); Uniformize(r, G.batTeam);
                        var mo0 = M(r); mo0.SetMoveState("MoveLead", 0f);
                        if (rn.batter && bat.gameObject.activeSelf)
                        {   // 타자주자: 타석 모델 자리·방향에서 이어받아 1루로 출발
                            var bp0 = bat.transform.position; float H1 = (float)S.H; // 1루 쪽을 보고 출발
                            mo0.Snap(new Vector3(bp0.x, 0, bp0.z), Mathf.Atan2(H1 - bp0.x, H1 - bp0.z) * Mathf.Rad2Deg);
                            batterHanded = true; bat.gameObject.SetActive(false);
                        }
                        else mo0.Snap(target, faceMound);
                    }
                    M(r).SetMoveState("MoveLead");
                    M(r).Drive(target, faceMound, dt);
                    var pmr = pms[r]; pmr.hasLook = true;  // 타구가 있으면 공, 아니면 투수(리드 중)
                    pmr.look = G.ball != null && G.ball.batted && cur.hasBall ? cur.ball : new Vector3(0, 1.6f, Ground.MoundZ);
                    M(r).strideBoost = 1f + pmr.Drive * 0.2f;
                }
            dropRid.Clear();
            foreach (var kv in runnerRigs) if (!seenRid.Contains(kv.Key)) dropRid.Add(kv.Key);
            foreach (var rid in dropRid) { var r = runnerRigs[rid]; runnerRigs.Remove(rid); r.gameObject.SetActive(false); runnerPool.Push(r); }
        }

        // 주자 화면 위치: 시뮬은 루와 루를 직선으로 잇지만, 실제 주자는 다음 루를 '돌아' 갈 때 바깥으로 부풀었다가(바나나 주로)
        //  베이스 안쪽 모서리를 밟고 꺾음. 다음 루가 목표가 아니면(멈출 루) 직선. 부풂 정도는 주자별로 부드럽게 바뀜
        readonly Dictionary<int, float> roundAmp = new Dictionary<int, float>();
        Vector3 RunnerPos(double b, Runner rn)
        {
            var xz = S.runnerXZ(b); var p = U(xz[0], 0, xz[1]);
            int i = (int)System.Math.Floor(b); float f = (float)(b - i);
            bool rounding = i >= 0 && i < 3 && rn.target > i + 1 && f > 0.45f;
            float want = rounding ? (rn.trot ? 1.1f : 2.4f) * Mathf.Sin((f - 0.45f) / 0.55f * Mathf.PI) : 0f;
            roundAmp.TryGetValue(rn.rid, out var a); a = Mathf.MoveTowards(a, want, Time.deltaTime * 6f); roundAmp[rn.rid] = a;
            if (a > 0.01f && i >= 0 && i < 3)
            {
                Vector3 A = BaseU(i), B = BaseU(i + 1), seg = (B - A).normalized, perp = Vector3.Cross(Vector3.up, seg);
                if (Vector3.Dot(perp, (A + B) * 0.5f - new Vector3(0, 0, (float)S.H)) < 0) perp = -perp; // 다이아몬드 바깥쪽
                p += perp * a;
            }
            return p;
        }
        static Vector3 BaseU(int i) { var xz = S.runnerXZ(i); return U(xz[0], 0, xz[1]); }

        // ── 루심 3명 + 베이스 코치 2명 ──
        static readonly (Vector3 pos, bool ump)[] CrewSpots = {
            (new Vector3(23.2f, 0, 21.0f), true),   // 1루심 (파울 지역, 1루 뒤)
            (new Vector3(-6.0f, 0, 43.5f), true),   // 2루심 (2루 뒤 외야 쪽)
            (new Vector3(-23.2f, 0, 21.0f), true),  // 3루심
            (new Vector3(24.5f, 0, 15.5f), false),  // 1루 코치 박스
            (new Vector3(-24.5f, 0, 15.5f), false) }; // 3루 코치 박스
        string crewTeam;
        void SpawnCrew()
        {
            for (int k = 0; k < CrewSpots.Length; k++)
            {
                var c = Spawn(CrewSpots[k].ump ? $"BaseUmp{k}" : $"Coach{k - 2}"); crew.Add(c);
                c.SetRole(Role.Umpire); if (CrewSpots[k].ump) c.SetUniform(PlayerRig.Ump);
                var p = CrewSpots[k].pos; M(c).Snap(p, Mathf.Atan2(0 - p.x, (k == 1 ? 0 : 12f) - p.z) * Mathf.Rad2Deg);
                M(c).SetMoveState("MovePIdle", 0);
            }
        }
        void SyncCrew(float dt)
        {
            bool show = G.mode == "game";
            if (show && crewTeam != G.batTeam) { crewTeam = G.batTeam; for (int k = 3; k < crew.Count; k++) Uniformize(crew[k], G.batTeam); } // 코치 = 공격 팀
            for (int k = 0; k < crew.Count; k++)
            {
                var c = crew[k]; if (c.gameObject.activeSelf != show) c.gameObject.SetActive(show); if (!show) continue;
                var p = CrewSpots[k].pos; var mo = M(c); var pm = pms[c];
                // 루심: 투구 중엔 무릎 굽힌 준비 자세(MoveReady), 아니면 편히 섬. 공이 살아 있으면 공을 봄
                mo.SetMoveState(CrewSpots[k].ump && G.phase == "pitching" ? "MoveReady" : "MovePIdle");
                pm.kind = ProceduralMotion.Kind.Fielder; pm.hasLook = cur.hasBall || G.phase == "pitching"; pm.look = cur.hasBall ? cur.ball : new Vector3(0, 1f, 0);
                mo.Drive(p, Mathf.Atan2(0 - p.x, (k == 1 ? 0 : 12f) - p.z) * Mathf.Rad2Deg, dt);
            }
        }

        void SyncBatter()
        {
            if (G.phase == "pitch") { swingAnimPid = -1; batterHanded = false; }
            bool atBat = G.batter != null && (G.phase == "pitch" || G.phase == "pitching" || (G.phase == "result" && G.play == null && G.ball == null));
            bool foulNow = G.pitch != null && foulPid == G.pitch.id && (G.phase == "live" || G.phase == "result");
            bool afterHit = (G.phase == "live" && G.ball != null && G.ball.batted && !batterHanded && G.play != null && G.now - G.play.t0 < 1.2) || foulNow;
            bool show = (atBat || afterHit) && !batterHanded;
            if (bat.gameObject.activeSelf != show) bat.gameObject.SetActive(show);
            if (!show) return;
            int h = G.batter != null ? G.batter.h : 1;
            var mo = M(bat);
            mo.Snap(BatterSetup.Pos(h), BatterSetup.Yaw(h));
            bat.transform.localScale = new Vector3(BatterSetup.Scale(h), 1, 1); // Mixamo 타격 클립 = 우타. 좌타는 거울
            if (bat.role != Role.Batter) { bat.SetRole(Role.Batter); Uniformize(bat, G.batTeam); }
            var p = G.pitch;
            if (p != null && p.swung && p.swingAt != null && swingAnimPid != p.id)
            {   // 스윙 클립의 '맞는 프레임'을 실제 스윙 시각에 맞춤 (스윙 클립 = 웹처럼 0~1.62초만)
                swingAnimPid = p.id; float into = Mathf.Clamp((float)(DisplayNow - p.swingAt.Value) + swingContact, 0, swingLen);
                bool bunt = G.buntStance;
                mo.HoldAt(bunt ? "Bunt" : "Swing", 0.05f, bunt ? 0 : into);
                swingEndAt = Time.time + Mathf.Max(0.1f, swingLen - into - 0.12f); swingEndPending = true;
            }
            else if (p != null && swingAnimPid == p.id && swingEndPending && Time.time >= swingEndAt)
            {   // 스윙 끝: 헛스윙이면 배트 내리는 반응(BatStrike), 맞혔으면(파울 등) 자연스럽게 타격 자세로
                swingEndPending = false;
                bool hit = G.lastHit != null && G.lastHit.Value.id == p.id;
                if (!hit && !G.buntStance) mo.Hold("BatStrike", 0.3f); else mo.Hold(G.buntStance ? "BuntStance" : "Stance", 0.45f);
            }
            else if (p == null || !p.swung) mo.Hold(G.buntStance ? "BuntStance" : "Stance", 0.35f);
        }

        // ── 공 ──
        void SyncBall(float alpha, float dt)
        {
            if (ballView == null) { ballView = ball.GetComponent<BallView>(); if (ballView == null) return; }
            double now = DisplayNow;
            if (G.phase == "pitching" && G.pitch != null && (G.ball == null || !G.ball.batted))
            {
                var p = G.pitch; double s = (now - p.t0) / p.T;
                if (s < 0) { ballView.Hide(); return; }
                var q = S.pitchPos(p, System.Math.Min(s, 1.25));
                // 투구 회전: 구종별 대략(포심 백스핀, 커브 탑스핀, 슬라이더 자이로)
                Vector3 spin = p.type == "CB" ? new Vector3(-180, 0, 0) : p.type == "SL" ? new Vector3(0, 0, 160) : p.type == "CH" || p.type == "SP" ? new Vector3(90, 0, 0) : new Vector3(230, 0, 0);
                ballView.Show(U(q[0], q[1], q[2]), spin, false, cam, dt);
                return;
            }
            if (G.ball == null || G.ball.state == "dead" || !cur.hasBall) { ballView.Hide(); return; }
            var pos = cur.ball;
            if (prev.hasBall && (cur.ball - prev.ball).sqrMagnitude < 16f) pos = Vector3.Lerp(prev.ball, cur.ball, alpha);
            var b = G.ball;
            var w = new Vector3((float)b.sx, -(float)b.sy, -(float)b.sz); // 축벡터는 x 반전 좌표에서 (x, -y, -z)
            bool flying = b.holder < 0 && (b.state == "air" || b.state == "thrown" || (b.state == "ground" && b.vy * b.vy + b.vx * b.vx + b.vz * b.vz > 9));
            ballView.Show(pos, w, flying && b.state != "ground", cam, dt);
        }

        void Uniformize(PlayerRig r, string team)
        {
            int ci = team == "home" ? G.set.clubs[1] : G.set.clubs[0]; var cl = Clubs.clubOf(ci);
            r.SetUniform(team == "home" ? PlayerRig.Home(PlayerRig.Hex(cl.c1)) : PlayerRig.Away(PlayerRig.Hex(cl.c1), PlayerRig.Hex(cl.c2)));
        }

        // ── 카메라 ──
        // 타격(포수 뒤) / 투구(투수 뒤) / 타구: 중계 카메라
        //  타구 카메라 원칙(사용자 피드백): 공을 '휙휙' 쫓지 않되 공이 화면 밖으로 나가면 안 됨
        //  → 위치는 홈 뒤 높은 곳에서 천천히만 움직이고, 시선은 공(약간 앞)을 빠르게 겨냥, 멀어지면 줌(FOV)으로 크기 유지
        Vector3 camPos; Quaternion camRot; float camFov = 40; bool camInit; int lastBatCam = -1;
        void UpdateCamera(float dt)
        {
            Vector3 pos; Quaternion rot; float fov = 40; float posK = 8f, rotK = 8f;
            bool batted = (G.phase == "live" && G.ball != null && G.ball.batted) || (G.phase == "result" && G.ball != null && G.ball.ghost);
            if (batted)
            {
                var b = ball.position; float since = Time.time - hitAt;
                Vector3 vel = G.ball != null ? new Vector3(-(float)G.ball.vx, (float)G.ball.vy, (float)G.ball.vz) : Vector3.zero;
                var aim = b + vel * 0.12f; aim.y = Mathf.Max(0.3f, aim.y);
                // 처음 0.35초: 타석 뒤 시점 그대로 고개만 → 이후 홈 뒤 높은 중계석으로 천천히
                float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01((since - 0.35f) / 1.4f));
                var low = new Vector3(0.25f, 1.6f, -3.8f);
                var flat = new Vector3(b.x, 0, b.z); float range = flat.magnitude;
                var high = new Vector3(b.x * 0.18f, 13f + range * 0.05f, -22f + Mathf.Min(range, 120f) * 0.12f);
                pos = Vector3.Lerp(low, high, k);
                rot = Quaternion.LookRotation(aim - pos);
                float dist = Vector3.Distance(pos, aim);
                // 공 주변 약 34m(가까우면 넓게)가 화면 높이에 들어오도록 줌
                float frame = Mathf.Lerp(26f, 40f, Mathf.Clamp01(range / 90f));
                fov = Mathf.Clamp(2f * Mathf.Atan(frame * 0.5f / Mathf.Max(dist, 1f)) * Mathf.Rad2Deg, 16f, 55f);
                posK = 2.5f; rotK = 14f;
            }
            else if (!myBat && (G.phase == "pitch" || G.phase == "pitching"))
            {   // 투수: 조준 중엔 투수 머리 위 망원(웹 aim), 던질 땐 같은 줄 조금 뒤(웹 throw)
                if (G.phase == "pitch") { pos = new Vector3(-0.5f, 3.2f, 24.6f); rot = Quaternion.LookRotation(new Vector3(-0.02f, 0.8f, 0) - pos); fov = 9.5f; posK = rotK = 6; }
                else { pos = new Vector3(-0.8f, 3.9f, 28.6f); rot = Quaternion.LookRotation(new Vector3(-0.06f, 0.65f, 3) - pos); fov = 19; posK = rotK = 3.2f; }
            }
            else
            {   // 타격 시점 batCam 0~4 (웹 camera.js). sd: 우타자 1 / 좌타자 -1, 웹 x 에 -sd 를 곱한 값이 유니티 x
                float sd = G.batter != null && G.batter.h == -1 ? -1 : 1; Vector3 look;
                var z = G.zoneNow(); float zx = -(float)(z.x0 + z.x1) / 2, zy = (float)(z.y0 + z.y1) / 2;
                switch (batCam)
                {
                    case 1: pos = new Vector3(0.55f * sd, 1.66f, -3.6f); look = new Vector3(-0.7f * sd, -0.35f, 14); fov = 38; break;
                    case 2: { float H = 1.72f; pos = new Vector3(0.32f * sd, H, -6.6f); look = new Vector3(0.08f * sd, H + (1.26f - H) * (18.6f / 6.6f), 12); fov = 25; break; }
                    case 3: pos = new Vector3(zx, zy + 0.06f, -2.6f); look = new Vector3(zx, zy + 0.55f, 18.4f); fov = 30; break;
                    case 4: pos = new Vector3(zx, zy + 0.32f, -6.2f); look = new Vector3(zx, zy + 0.5f, 18.4f); fov = 27; break;
                    default: pos = new Vector3(0.18f * sd, 1.90f, -3.6f); look = new Vector3(-0.02f * sd, 0.0f, 8); fov = 40; break;
                }
                rot = Quaternion.LookRotation(look - pos);
            }
            bool batView = myBat && G.phase != "live" && !(G.ball != null && G.ball.ghost);
            if (batCam != lastBatCam) { lastBatCam = batCam; if (batView) camInit = false; } // V: 시점은 바로 전환(컷)
            if (!camInit) { camPos = pos; camRot = rot; camFov = fov; camInit = true; }
            camPos = Vector3.Lerp(camPos, pos, 1 - Mathf.Exp(-posK * dt));
            camRot = Quaternion.Slerp(camRot, rot, 1 - Mathf.Exp(-rotK * dt));
            camFov = Mathf.Lerp(camFov, fov, 1 - Mathf.Exp(-4f * dt));
            if ((camPos - pos).sqrMagnitude > 900) { camPos = pos; camRot = rot; }
            // 안전장치: 감쇠 때문에 공이 화면 가장자리 밖으로 나가면 바로 겨냥
            if (batted && ballView != null)
            {
                cam.transform.SetPositionAndRotation(camPos, camRot); cam.fieldOfView = camFov;
                var vp = cam.WorldToViewportPoint(ball.position);
                if (vp.z < 0 || vp.x < 0.08f || vp.x > 0.92f || vp.y < 0.1f || vp.y > 0.9f) camRot = Quaternion.Slerp(camRot, rot, 0.5f);
            }
            // 포수·주심은 카메라가 홈 뒤 낮은 곳(타석 시점·타구 직후)에 있을 때 가림 — 예전엔 타구 직후 주심 등이 화면을 막았음
            cam.cullingMask = batView || (camPos.z < -1.2f && camPos.y < 4f) ? ~(1 << 31) : ~0;
            camShake = Mathf.Max(0, camShake - dt);
            fovKick = Mathf.Lerp(fovKick, 0, 1 - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            cam.fieldOfView = Mathf.Max(5f, camFov + fovKick * Settings.ShakeMul * (camFov / 40f));
            float shk = camShake * Settings.ShakeMul; cam.transform.SetPositionAndRotation(camPos + Random.insideUnitSphere * shk * 0.09f, camRot * Quaternion.Euler(Random.insideUnitSphere * shk * 0.8f));
        }
    }
}
