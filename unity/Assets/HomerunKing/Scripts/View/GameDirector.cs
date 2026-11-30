// GameDirector.cs — 1대1 경기: 이식한 Sim(Game)을 돌리고 화면(선수·공·카메라)·입력·소리를 연결
//
// [11-30 개편] 끊김·순간이동 제거
//  - 시뮬은 60Hz 고정 틱(웹 서버 Room 과 같은 간격). 화면은 직전 두 틱 사이를 보간 → 프레임률(30~144)과 무관하게 매끄럽고 같은 결과
//  - 주자 모델은 주자 ID(rid)로 고정. 예전엔 alive() 순번이라 앞 주자가 아웃·득점되면 모델이 다른 주자 자리로 휙 넘어갔음
//  - 타자 → 타자주자: 타석 모델 자리에서 주자 모델이 이어받아 출발(홈플레이트에서 갑자기 나타나지 않음)
//  - 위치·회전·이동 애니메이션은 PlayerMotor(속도 블렌드트리·따라잡기·회전 제한)
//  - 공은 BallView(최소 화면 크기·잔상·그림자·회전), 타구 카메라는 공을 화면 안에 두고 거리 따라 줌
using System.Collections.Generic;
using HomerunKing.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HomerunKing.View
{
    public static class MatchSetup { public static int myClub = 1, cpuClub = 0, innings = 3; public static string rules = "casual", mode = "game"; public static bool practice; }

    public class GameDirector : MonoBehaviour
    {
        public GameObject playerPrefab; public RuntimeAnimatorController ctrl; public Transform ball; public Transform pciRoot; public Camera cam;
        // 애니메이션 타이밍(초): 빌더가 클립에서 측정해서 넣음
        public float pitchRelease = 1.9f, pitchLen = 2.8f, swingContact = 0.55f, swingLen = 2f, throwRelease = 0.35f, throwLen = 1.3f;
        public float sprintClipSpeed = 7.2f; // 질주 클립 1배속 지면 속도(m/s) — PlayerMotor 블렌드트리와 맞춤
        public Game G; public const string ME = "me";
        public const double STEP = 1.0 / 60; // 시뮬 고정 틱
        public System.Action<GameEvent> onEvent; // 전광판 등 화면 요소가 경기 이벤트를 받음
        float excite; // 관중 흥분도(홈런·안타 때 오르고 천천히 식음) → 관중 셰이더 전역값
        public bool myBat => G != null && G.players.TryGetValue(ME, out var p) && p.team == G.batTeam;

        readonly List<PlayerRig> fv = new List<PlayerRig>();
        readonly Dictionary<int, PlayerRig> runnerRigs = new Dictionary<int, PlayerRig>();
        readonly Stack<PlayerRig> runnerPool = new Stack<PlayerRig>();
        readonly Dictionary<PlayerRig, PlayerMotor> motors = new Dictionary<PlayerRig, PlayerMotor>();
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
            G = new Game(MatchSetup.rules);
            G.addPlayer(ME, "나");
            G.applySettings(new Msg { innings = MatchSetup.innings, mode = MatchSetup.practice ? "practice" : MatchSetup.mode, clubs = new[] { MatchSetup.myClub, MatchSetup.cpuClub }, pitRot = "inning", tod = "night" });
            G.players[ME].team = "away"; G.players[ME].autoD = true; // 수비는 CPU 보조
            G.start();
            for (int i = 0; i < 9; i++) fv.Add(Spawn($"F{i}"));
            for (int i = 0; i < 5; i++) { var r = Spawn($"R{i}"); r.gameObject.SetActive(false); runnerPool.Push(r); }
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
            var rig = g.GetComponent<PlayerRig>(); motors[rig] = mo;
            return rig;
        }
        PlayerMotor M(PlayerRig r) => motors[r];
        static Vector3 U(double x, double y, double z) => new Vector3(-(float)x, (float)y, (float)z); // sim → Unity
        static float YawOf(double simRy) => -(float)simRy * Mathf.Rad2Deg;                           // sim ry → Unity yaw(도)

        void Update()
        {
            if (G == null) return;
            float fdt = Mathf.Min(Time.deltaTime, 0.1f);
            HandleInput();
            acc += fdt; int n = 0;
            while (acc >= STEP && n < 10)
            {
                prev.CopyFrom(cur);
                G.tick(STEP); acc -= STEP; n++;
                cur.Capture(G);
                foreach (var e in G.takeEvents()) OnEvent(e);
            }
            if (acc >= STEP) acc = 0; // 너무 밀리면(로딩 멈춤 등) 버림
            SyncView((float)(acc / STEP), fdt);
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
            if (myBat)
            {
                bool c = ms.leftButton.wasPressedThisFrame || (kb != null && kb.spaceKey.wasPressedThisFrame), pw = ms.rightButton.wasPressedThisFrame;
                if ((c || pw) && G.phase == "pitching" && G.pitch != null && !G.pitch.swung && now > G.pitch.t0)
                {
                    var p = G.pitch; double d = now - p.arrive;
                    double sx = -cursor.x, sy = cursor.y; // 커서(Unity) → sim
                    G.handle(ME, new Msg { t = "swing", pid = p.id, mode = pw ? "power" : "contact", dt = d, ax = sx - p.tx, ay = sy - p.ty });
                    lastDtMs = d * 1000; lastTiming = d < -0.05 ? "EARLY" : d > 0.05 ? "LATE" : "PERFECT"; lastTimingAt = Time.time;
                }
                if (kb != null && kb.bKey.wasPressedThisFrame) G.handle(ME, new Msg { t = "bunt", on = !G.buntStance });
            }
            else if (G.phase == "pitch" && G.pitcherCtrl() == ME)
            {
                if (kb != null) { var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key }; for (int i = 0; i < 6; i++) if (keys[i].wasPressedThisFrame) pitchKey = S.PITCH_KEYS[i]; }
                if (ms.leftButton.wasPressedThisFrame)
                {
                    if (gauge < 0) { gauge = 0; gaugeT = Time.time; }
                    else { G.handle(ME, new Msg { t = "pitch", type = pitchKey, tx = -cursor.x, ty = cursor.y, power = gauge }); gauge = -1; }
                }
                if (kb != null && kb.qKey.wasPressedThisFrame) G.handle(ME, new Msg { t = "pick" });
            }
            if (gauge >= 0) gauge = Mathf.PingPong((Time.time - gaugeT) * 1.1f, 1.15f);
            if (myBat && kb != null && kb.rKey.wasPressedThisFrame) G.handle(ME, new Msg { t = "steal" });
        }

        static int I(object o) => o == null ? -1 : System.Convert.ToInt32(o);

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
                        if (grade == "perfect") camShake = 0.25f;
                        hitAt = Time.time;
                        break;
                    }
                case "catch": if (I(e["pitch"]) == 1) Sfx.Play("mitt_pop", 0.9f); else Sfx.Play("mitt_soft", 0.7f); break;
                case "hr": Sfx.Play("crowd_cheer", 1, 0.02f); Sfx.Swell(0.95f, 5f); break;
                case "hit": Sfx.Play("crowd_cheer", 0.5f); break;
                case "out": if ((e["kind"] as string) == "k") Sfx.Play("crowd_groan", 0.45f); break;
                case "wall": Sfx.Play("fence_hit", 0.8f); break;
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
                        break;
                    }
                case "slide":
                    {
                        int rid = I(e["rid"]);
                        if (runnerRigs.TryGetValue(rid, out var r)) M(r).Action("Slide", 1.05f, 0.08f);
                        break;
                    }
            }
        }
        float hitAt = -9;

        // ── 화면 동기화 ──
        void SyncView(float alpha, float dt)
        {
            SyncFielders(alpha, dt);
            SyncRunners(alpha, dt);
            SyncBatter();
            SyncBall(alpha, dt);
            pciRoot.gameObject.SetActive(myBat && (G.phase == "pitch" || G.phase == "pitching"));
            pciRoot.position = new Vector3(cursor.x, cursor.y, 0.0f);
            UpdateCamera(dt);
        }

        void SyncFielders(float alpha, float dt)
        {
            bool interp = prev.nf == cur.nf && prev.team == cur.team;
            bool teamChanged = lastTeamFielding != G.fieldTeam;
            for (int i = 0; i < fv.Count; i++)
            {
                var r = fv[i]; bool on = i < G.fielders.Count;
                if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on);
                if (!on) continue;
                var f = G.fielders[i]; var mo = M(r);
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
                    mo.Drive(target, 180f, dt, false);
                    continue;
                }
                if (f.pos == "C" && G.phase != "live") { mo.Hold("Catcher"); mo.Drive(target, 0f, dt, false); continue; }
                if (f.pos == "C" && mo.State == "Catcher") mo.Release();
                mo.Drive(target, YawOf(ry), dt);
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
                    if (rn.batter && rn.b < 0.01) continue; // 아직 타석(타자 모델이 그림)
                    seenRid.Add(rn.rid);
                    double b = cur.rb.TryGetValue(rn.rid, out var bc) ? bc : rn.b;
                    if (prev.rb.TryGetValue(rn.rid, out var bp)) b = bp + (b - bp) * alpha;
                    var xz = S.runnerXZ(b); var target = U(xz[0], 0, xz[1]);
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
                            mo0.Snap(new Vector3(bat.transform.position.x, 0, bat.transform.position.z), bat.transform.lossyScale.x < 0 ? -90f : 90f);
                            batterHanded = true; bat.gameObject.SetActive(false);
                        }
                        else mo0.Snap(target, faceMound);
                    }
                    M(r).SetMoveState("MoveLead");
                    M(r).Drive(target, faceMound, dt);
                }
            dropRid.Clear();
            foreach (var kv in runnerRigs) if (!seenRid.Contains(kv.Key)) dropRid.Add(kv.Key);
            foreach (var rid in dropRid) { var r = runnerRigs[rid]; runnerRigs.Remove(rid); r.gameObject.SetActive(false); runnerPool.Push(r); }
        }

        void SyncBatter()
        {
            if (G.phase == "pitch") { swingAnimPid = -1; batterHanded = false; }
            bool atBat = G.batter != null && (G.phase == "pitch" || G.phase == "pitching" || (G.phase == "result" && G.play == null && G.ball == null));
            bool afterHit = G.phase == "live" && G.ball != null && G.ball.batted && !batterHanded && G.play != null && G.now - G.play.t0 < 1.2;
            bool show = (atBat || afterHit) && !batterHanded;
            if (bat.gameObject.activeSelf != show) bat.gameObject.SetActive(show);
            if (!show) return;
            int h = G.batter != null ? G.batter.h : 1;
            var mo = M(bat);
            mo.Snap(new Vector3(h == 1 ? -0.95f : 0.95f, 0, 0.25f), h == 1 ? 90 : -90);
            bat.transform.localScale = new Vector3(h == 1 ? 1 : -1, 1, 1);
            if (bat.role != Role.Batter) { bat.SetRole(Role.Batter); Uniformize(bat, G.batTeam); }
            var p = G.pitch;
            if (p != null && p.swung && p.swingAt != null && swingAnimPid != p.id)
            {   // 스윙 클립의 '맞는 프레임'을 실제 스윙 시각에 맞춤
                swingAnimPid = p.id; float into = Mathf.Clamp((float)(DisplayNow - p.swingAt.Value) + swingContact, 0, swingLen);
                mo.Action(G.buntStance ? "Bunt" : "Swing", swingLen - into + 5f, 0.05f, into); // 끝 자세 유지 → 다음 투구 때 Stance 로
            }
            else if (p == null || !p.swung) mo.Hold(G.buntStance ? "BuntStance" : "Stance");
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
        Vector3 camPos; Quaternion camRot; float camFov = 40; bool camInit;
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
            { pos = new Vector3(0.6f, 2.6f, 25.5f); rot = Quaternion.LookRotation(new Vector3(0, 0.7f, 0) - pos); }
            else { pos = new Vector3(0.25f, 1.5f, -3.6f); rot = Quaternion.LookRotation(new Vector3(0, 1.0f, 16f) - pos); }
            bool batView = myBat && G.phase != "live" && !(G.ball != null && G.ball.ghost);
            cam.cullingMask = batView ? ~(1 << 31) : ~0;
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
            camShake = Mathf.Max(0, camShake - dt);
            cam.fieldOfView = camFov;
            cam.transform.SetPositionAndRotation(camPos + Random.insideUnitSphere * camShake * 0.06f, camRot);
        }
    }
}
