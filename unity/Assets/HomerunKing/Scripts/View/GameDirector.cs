// GameDirector.cs — 1대1 경기: 이식한 Sim(Game)을 돌리고 화면(선수·공·카메라)·입력·소리를 연결
using System.Collections.Generic;
using System.Linq;
using HomerunKing.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HomerunKing.View
{
    public static class MatchSetup { public static int myClub = 1, cpuClub = 0, innings = 3; public static string rules = "casual", mode = "game"; public static bool practice; }

    public class GameDirector : MonoBehaviour
    {
        public GameObject playerPrefab; public RuntimeAnimatorController ctrl; public Transform ball; public Transform pciRoot; public Camera cam;
        // 애니메이션 타이밍(초): 빌더가 클립에서 측정해서 넣음 (손 속도 최고점)
        public float pitchRelease = 1.9f, swingContact = 0.55f, swingLen = 2f;
        public Game G; public const string ME = "me";
        public bool myBat => G != null && G.players.TryGetValue(ME, out var p) && p.team == G.batTeam;
        readonly List<PlayerRig> fv = new List<PlayerRig>(); readonly List<PlayerRig> rv = new List<PlayerRig>(); PlayerRig bat, ump;
        readonly Dictionary<PlayerRig, string> cur = new Dictionary<PlayerRig, string>();
        public Vector2 cursor = new Vector2(0, 0.8f); public string pitchKey = "FB"; public float gauge = -1, gaugeT; public string lastTiming; public float lastTimingAt = -9; public double lastDtMs;
        int seenPitch = -1, swingAnimPid = -1; float camShake;

        void Start()
        {
            G = new Game(MatchSetup.rules);
            G.addPlayer(ME, "나");
            G.applySettings(new Msg { innings = MatchSetup.innings, mode = MatchSetup.practice ? "practice" : MatchSetup.mode, clubs = new[] { MatchSetup.myClub, MatchSetup.cpuClub }, pitRot = "inning", tod = "night" });
            G.players[ME].team = "away"; G.players[ME].autoD = true; // 수비는 CPU 보조
            G.start();
            for (int i = 0; i < 9; i++) fv.Add(Spawn($"F{i}"));
            for (int i = 0; i < 4; i++) rv.Add(Spawn($"R{i}"));
            bat = Spawn("Batter"); ump = Spawn("Umpire"); ump.SetRole(Role.Umpire); ump.SetUniform(PlayerRig.Ump);
            ump.transform.position = new Vector3(0.15f, 0, -2.3f); Anim(ump, "Umpire");
            // 포수·주심은 타격 시점에서 가림(레이어 31, 그림자는 남음)
            foreach (var t in fv[1].GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
            foreach (var t in ump.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
        }
        PlayerRig Spawn(string n)
        {
            var g = Instantiate(playerPrefab); g.name = n; var a = g.GetComponent<Animator>(); a.runtimeAnimatorController = ctrl; a.applyRootMotion = false;
            return g.GetComponent<PlayerRig>();
        }
        void Anim(PlayerRig r, string state, float fade = 0.15f, float t = 0)
        {
            if (cur.TryGetValue(r, out var s) && s == state) return; cur[r] = state;
            var a = r.GetComponent<Animator>(); if (t > 0) a.CrossFadeInFixedTime(state, fade, 0, t); else a.CrossFadeInFixedTime(state, fade);
        }
        static Vector3 U(double x, double y, double z) => new Vector3(-(float)x, (float)y, (float)z); // sim → Unity
        string lastTeamFielding;

        void Update()
        {
            if (G == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            HandleInput();
            G.tick(dt);
            foreach (var e in G.takeEvents()) OnEvent(e);
            SyncView();
        }

        // ── 입력 ──
        void HandleInput()
        {
            var ms = Mouse.current; var kb = Keyboard.current; if (ms == null) return;
            // 커서: 홈플레이트 평면(z=0)에 마우스 레이
            var ray = cam.ScreenPointToRay(ms.position.ReadValue());
            if (Mathf.Abs(ray.direction.z) > 1e-4f) { float t = (0 - ray.origin.z) / ray.direction.z; var p = ray.origin + ray.direction * t; cursor = new Vector2(Mathf.Clamp(p.x, -0.75f, 0.75f), Mathf.Clamp(p.y, 0.1f, 1.7f)); }
            if (myBat)
            {
                bool c = ms.leftButton.wasPressedThisFrame || (kb != null && kb.spaceKey.wasPressedThisFrame), pw = ms.rightButton.wasPressedThisFrame;
                if ((c || pw) && G.phase == "pitching" && G.pitch != null && !G.pitch.swung && G.now > G.pitch.t0)
                {
                    var p = G.pitch; double d = G.now - p.arrive;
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

        // ── 이벤트 → 애니메이션·소리 ──
        void OnEvent(GameEvent e)
        {
            switch (e.e)
            {
                case "contact":
                    {
                        string grade = e["grade"] as string; int foul = (int)e["foul"];
                        Sfx.Play(foul == 1 ? "bat_tip" : grade == "perfect" ? "bat_perfect" : grade == "good" ? "bat_good" : "bat_weak", 1, 0.03f);
                        if (grade == "perfect") camShake = 0.25f;
                        break;
                    }
                case "catch": if ((int)e["pitch"] == 1) Sfx.Play("mitt_pop", 0.9f); else Sfx.Play("mitt_soft", 0.7f); break;
                case "hr": Sfx.Play("crowd_cheer", 1, 0.02f); Sfx.Swell(0.95f, 5f); break;
                case "hit": Sfx.Play("crowd_cheer", 0.5f); break;
                case "out": if ((string)e["kind"] == "k") Sfx.Play("crowd_groan", 0.45f); break;
                case "wall": Sfx.Play("fence_hit", 0.8f); break;
                case "release": Sfx.Play("whoosh", 0.25f); break;
            }
        }

        // ── 화면 동기화 ──
        void SyncView()
        {
            // 수비수
            for (int i = 0; i < fv.Count; i++)
            {
                var r = fv[i]; bool on = i < G.fielders.Count; r.gameObject.SetActive(on); if (!on) continue;
                var f = G.fielders[i]; var team = G.fieldTeam;
                if (lastTeamFielding != team) { r.SetRole(f.pos == "C" ? Role.Catcher : f.pos == "P" ? Role.Pitcher : Role.Fielder); Uniformize(r, team); }
                var target = U(f.x, 0, f.z); if (f.pos == "P") target.y = 0.25f;
                r.transform.position = Vector3.Lerp(r.transform.position, target, 1 - Mathf.Exp(-25 * Time.deltaTime));
                var yaw = -(float)f.ry * Mathf.Rad2Deg; r.transform.rotation = Quaternion.Slerp(r.transform.rotation, Quaternion.Euler(0, yaw, 0), 1 - Mathf.Exp(-12 * Time.deltaTime));
                if (f.pos == "P" && (G.phase == "pitching") && G.pitch != null)
                {
                    if (seenPitch != G.pitch.id) { seenPitch = G.pitch.id; float startIn = (float)(G.pitch.t0 - G.now) - pitchRelease; cur.Remove(r); Anim(r, "Pitch", 0.1f, Mathf.Max(0, -startIn)); pitchStartAt = Time.time + Mathf.Max(0, startIn); pendingPitchAnim = startIn > 0; }
                    if (pendingPitchAnim && Time.time >= pitchStartAt) { pendingPitchAnim = false; cur.Remove(r); Anim(r, "Pitch", 0.1f); }
                    r.transform.rotation = Quaternion.Euler(0, 180, 0);
                    continue;
                }
                if (f.pos == "C" && G.phase != "live") { Anim(r, "Catcher"); r.transform.rotation = Quaternion.identity; continue; }
                Anim(r, f.mv == 2 ? "Sprint" : f.mv == 1 ? "Run" : (G.phase == "live" ? "Ready" : f.pos == "P" ? "PIdle" : "Ready"));
                if (G.now - f.dv < 0.9) Anim(r, "Dive", 0.05f);
            }
            lastTeamFielding = G.fieldTeam;
            foreach (var r in fv) if (r.gameObject.activeSelf) Pace(r);
            // 주자
            var al = G.alive();
            for (int i = 0; i < rv.Count; i++)
            {
                var r = rv[i]; bool on = i < al.Count && G.phase != "lobby" && !(al[i].batter && al[i].b < 0.01); r.gameObject.SetActive(on); if (!on) continue;
                var rn = al[i]; var xz = S.runnerXZ(rn.b); var p = U(xz[0], 0, xz[1]);
                var prev = r.transform.position; r.transform.position = Vector3.Lerp(prev, p, 1 - Mathf.Exp(-25 * Time.deltaTime));
                var mv = p - prev; mv.y = 0;
                if (mv.sqrMagnitude > 1e-6f) r.transform.rotation = Quaternion.Slerp(r.transform.rotation, Quaternion.LookRotation(mv), 0.3f);
                if (!cur.ContainsKey(r) || r.role != Role.Runner) { r.SetRole(Role.Runner); Uniformize(r, G.batTeam); }
                Anim(r, rn.slide != 0 && G.now - rn.slide < 1 ? "Slide" : mv.magnitude > 0.02f ? "Sprint" : "Lead"); Pace(r);
            }
            // 타자 (타석)
            bool atBat = G.batter != null && (G.phase == "pitch" || G.phase == "pitching" || (G.phase == "result" && G.play == null && G.ball == null));
            bat.gameObject.SetActive(atBat || (G.phase == "live" && G.ball != null && G.ball.batted && G.now - G.play?.t0 < 0.4));
            if (bat.gameObject.activeSelf)
            {
                int h = G.batter != null ? G.batter.h : 1;
                bat.transform.position = new Vector3(h == 1 ? -0.95f : 0.95f, 0, 0.25f); bat.transform.rotation = Quaternion.Euler(0, h == 1 ? 90 : -90, 0);
                bat.transform.localScale = new Vector3(h == 1 ? -1 : 1, 1, 1); // Mixamo 타격 클립은 좌타 → 우타는 거울
                if (bat.role != Role.Batter) { bat.SetRole(Role.Batter); Uniformize(bat, G.batTeam); cur.Remove(bat); }
                var p = G.pitch;
                if (p != null && p.swung && p.swingAt != null && swingAnimPid != p.id)
                {
                    swingAnimPid = p.id; float into = (float)(G.now - p.swingAt.Value) + swingContact; // 스윙 클립의 '맞는 프레임'을 실제 스윙 시각에 맞춤
                    cur.Remove(bat); Anim(bat, G.buntStance ? "Bunt" : "Swing", 0.05f, Mathf.Clamp(into, 0, swingLen));
                }
                else if (p == null || !p.swung) Anim(bat, G.buntStance ? "BuntStance" : "Stance");
            }
            if (G.phase == "pitch") swingAnimPid = -1;
            // 공
            Vector3 bp = new Vector3(0, -10, 0);
            if (G.phase == "pitching" && G.pitch != null)
            {
                var p = G.pitch; double s = (G.now - p.t0) / p.T;
                if (s >= 0) { var q = S.pitchPos(p, System.Math.Min(s, 1.25)); bp = U(q[0], q[1], q[2]); }
            }
            else if (G.ball != null && G.ball.state != "dead") bp = U(G.ball.x, G.ball.y, G.ball.z);
            ball.position = bp;
            pciRoot.gameObject.SetActive(myBat && (G.phase == "pitch" || G.phase == "pitching"));
            Zone(G.mode == "game" ? (G.phase == "pitch" || G.phase == "pitching") : (G.phase == "pitch" || G.phase == "pitching"));
            pciRoot.position = new Vector3(cursor.x, cursor.y, 0.0f);
            UpdateCamera();
        }
        float pitchStartAt; bool pendingPitchAnim;
        Transform zone; LineRenderer zl;
        void Zone(bool on)
        {
            if (zone == null) { zone = new GameObject("StrikeZone").transform; zl = zone.gameObject.AddComponent<LineRenderer>(); zl.loop = true; zl.positionCount = 4; zl.widthMultiplier = 0.008f; zl.useWorldSpace = true;
                zl.material = new Material(Shader.Find("Sprites/Default")); zl.startColor = zl.endColor = new Color(1, 1, 1, 0.75f); zl.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            zone.gameObject.SetActive(on); if (!on) return;
            var z = G.zoneNow(); float x0 = -(float)z.x1, x1 = -(float)z.x0, y0 = (float)z.y0, y1 = (float)z.y1;
            zl.SetPositions(new[] { new Vector3(x0, y0, 0.2f), new Vector3(x1, y0, 0.2f), new Vector3(x1, y1, 0.2f), new Vector3(x0, y1, 0.2f) });
        }
        readonly Dictionary<PlayerRig, Vector3> lastPos = new Dictionary<PlayerRig, Vector3>();
        void Pace(PlayerRig r)
        {
            var p = r.transform.position; float v = lastPos.TryGetValue(r, out var q) ? (p - q).magnitude / Mathf.Max(1e-4f, Time.deltaTime) : 0; lastPos[r] = p;
            var a = r.GetComponent<Animator>(); cur.TryGetValue(r, out var st);
            a.speed = st == "Run" ? Mathf.Clamp(v / 4.2f, 0.45f, 1.2f) : st == "Sprint" ? Mathf.Clamp(v / 7.2f, 0.6f, 1.25f) : 1f;
        }
        void Uniformize(PlayerRig r, string team)
        {
            int ci = team == "home" ? G.set.clubs[1] : G.set.clubs[0]; var cl = Clubs.clubOf(ci);
            r.SetUniform(team == "home" ? PlayerRig.Home(PlayerRig.Hex(cl.c1)) : PlayerRig.Away(PlayerRig.Hex(cl.c1), PlayerRig.Hex(cl.c2)));
        }

        // ── 카메라: 타격(포수 뒤) / 투구(투수 뒤) / 인플레이(높은 중계 시점이 공을 따라감) ──
        Vector3 camPos; Quaternion camRot; bool camInit;
        void UpdateCamera()
        {
            Vector3 pos; Quaternion rot;
            if (G.phase == "live" && G.ball != null && G.ball.batted || (G.phase == "result" && G.ball != null && G.ball.ghost))
            {
                var b = ball.position; var look = new Vector3(b.x * 0.75f, Mathf.Max(0, b.y * 0.6f), b.z * 0.75f + 4);
                pos = new Vector3(look.x * 0.35f, 16 + b.z * 0.05f, -24 + look.z * 0.3f); rot = Quaternion.LookRotation(look - pos);
            }
            else if (!myBat && (G.phase == "pitch" || G.phase == "pitching"))
            { pos = new Vector3(0.6f, 2.6f, 25.5f); rot = Quaternion.LookRotation(new Vector3(0, 0.7f, 0) - pos); }
            else { float hx = G.batter != null && G.batter.h == -1 ? 1 : -1; pos = new Vector3(0.35f * hx, 1.62f, -4.2f); rot = Quaternion.LookRotation(new Vector3(0, 1.0f, 18f) - pos); }
            bool batView = myBat && G.phase != "live" && !(G.ball != null && G.ball.ghost);
            cam.cullingMask = batView ? ~(1 << 31) : ~0;
            if (!camInit) { camPos = pos; camRot = rot; camInit = true; }
            float k = 1 - Mathf.Exp(-(G.phase == "live" ? 5f : 8f) * Time.deltaTime);
            camPos = Vector3.Lerp(camPos, pos, k); camRot = Quaternion.Slerp(camRot, rot, k);
            if ((camPos - pos).sqrMagnitude > 900) { camPos = pos; camRot = rot; }
            camShake = Mathf.Max(0, camShake - Time.deltaTime);
            cam.transform.SetPositionAndRotation(camPos + Random.insideUnitSphere * camShake * 0.06f, camRot);
        }
    }
}
