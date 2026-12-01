// GameSceneBuilder.cs — 메뉴 + 1대1 경기 씬 생성, 애니메이터(상태 이름으로 크로스페이드), 애니메이션 타이밍 측정
using System.Linq;
using HomerunKing.Sim;
using HomerunKing.View;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HomerunKing.EditorTools
{
    public static class GameSceneBuilder
    {
        const string Anim = "Assets/HomerunKing/Animations", Gen = "Assets/HomerunKing/Generated", Scenes = "Assets/HomerunKing/Scenes";
        static AnimationClip Clip(string n) => ClipIn(n, n);
        static AnimationClip ClipIn(string fbx, string clip) => AssetDatabase.LoadAllAssetsAtPath($"{Anim}/{fbx}.fbx").OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).OrderByDescending(c => c.name == clip).FirstOrDefault();

        // 애니메이터: 이동은 Speed(m/s) 블렌드트리 상태 하나(서기 → 조깅 → 질주, 같은 클립을 속도만 달리해 섞음 → 재시작 끊김 없음)
        //  서 있을 때 자세만 다른 세 종류: MoveReady(야수 준비) · MoveLead(주자 리드) · MovePIdle(투수 대기)
        //  나머지(투구·스윙·송구·다이빙…)는 상태 이름으로 크로스페이드
        // 반복 클립 다듬기 (웹 client/anim/loader.js smoothTrack 과 같은 처리): 원본 Fast_Run 은 키가 고르지 않아(왼팔 47°→1°→30°)
        //  한 걸음마다 팔·다리가 '툭' 튀었음 → 근육 곡선마다 [1,2,1] 원형 평균 passes 번 + 이음매를 첫 키와 맞춤. 루트 XZ 는 제자리로 고정
        static AnimationClip SmoothLoop(AnimationClip src, string name, int passes)
        {
            if (src == null) return null;
            var path = $"{Gen}/{name}.anim"; AssetDatabase.DeleteAsset(path);
            var dst = new AnimationClip { name = name, frameRate = 60 };
            int smoothed = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                var c = AnimationUtility.GetEditorCurve(src, b); if (c == null || c.length < 4) { if (c != null) AnimationUtility.SetEditorCurve(dst, b, c); continue; }
                bool rootXZ = b.propertyName == "RootT.x" || b.propertyName == "RootT.z" || b.propertyName.StartsWith("MotionT") || b.propertyName.StartsWith("MotionQ");
                var k = c.keys; int n = k.Length;
                if (rootXZ) { float v0 = k[0].value; c = AnimationCurve.Constant(k[0].time, k[n - 1].time, v0); AnimationUtility.SetEditorCurve(dst, b, c); continue; }
                bool rootQ = b.propertyName.StartsWith("RootQ");
                if (!rootQ)
                {
                    // 60fps 로 다시 뽑고(원본 곡선 그대로 따라감) 원형 평균
                    float t0 = k[0].time, t1 = k[n - 1].time; int m = Mathf.Max(4, Mathf.RoundToInt((t1 - t0) * 60)); var v = new float[m];
                    for (int i = 0; i < m; i++) v[i] = c.Evaluate(t0 + (t1 - t0) * i / m); // 마지막(=첫) 키는 빼고 한 바퀴
                    for (int p2 = 0; p2 < passes * 2; p2++) { var w = new float[m]; for (int i = 0; i < m; i++) w[i] = (v[(i - 1 + m) % m] + 2 * v[i] + v[(i + 1) % m]) / 4; v = w; } // 60fps 라 30fps 의 2배 횟수
                    var nk = new Keyframe[m + 1]; for (int i = 0; i <= m; i++) nk[i] = new Keyframe(t0 + (t1 - t0) * i / m, v[i % m]);
                    c = new AnimationCurve(nk); for (int i = 0; i <= m; i++) AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
                    for (int i = 0; i <= m; i++) AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
                    smoothed++;
                }
                AnimationUtility.SetEditorCurve(dst, b, c);
            }
            var st = AnimationUtility.GetAnimationClipSettings(src);
            st.loopTime = true; st.loopBlend = true; st.loopBlendOrientation = true; st.loopBlendPositionY = true; st.loopBlendPositionXZ = true; st.keepOriginalOrientation = true; st.keepOriginalPositionY = true; st.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(dst, st);
            AssetDatabase.CreateAsset(dst, path);
            Debug.Log($"[Game] {src.name} → {name}: 곡선 {smoothed}개 다듬음 (원형 평균 {passes}번)");
            return dst;
        }

        static AnimatorController BuildController(float runClipSpeed)
        {
            var path = $"{Gen}/All.controller"; AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            ac.AddParameter(PlayerMotor.P_SPEED, AnimatorControllerParameterType.Float);
            ac.AddParameter(new AnimatorControllerParameter { name = PlayerMotor.P_MUL, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var sm = ac.layers[0].stateMachine;
            var run = SmoothLoop(Clip("Fast_Run"), "Fast_Run_Smooth", 2) ?? Clip("Fast_Run");
            AnimatorState first = null;
            foreach (var (st, idle) in new[] { ("MoveReady", "Goalkeeper_Idle"), ("MoveLead", "Baseball_Idle_2"), ("MovePIdle", "Breathing_Idle") })
            {
                var state = ac.CreateBlendTreeInController(st, out var bt, 0);
                bt.blendType = BlendTreeType.Simple1D; bt.blendParameter = PlayerMotor.P_SPEED; bt.useAutomaticThresholds = false;
                var ic = Clip(idle); if (ic != null) bt.AddChild(ic, 0f);
                if (run != null)
                {
                    // 조깅 = 질주 클립 0.78배속 (예전 0.45배속은 '슬로모션 질주'처럼 보였음 — 사람은 느리게 뛰어도 발 박자는 크게 안 느려짐)
                    bt.AddChild(run, runClipSpeed * 0.5f);
                    bt.AddChild(run, runClipSpeed);         // 질주 = 1배속 (발 속도 = 실제 이동 속도)
                    var ch = bt.children;
                    if (ch.Length >= 3) { ch[ch.Length - 2].timeScale = 0.78f; ch[ch.Length - 1].timeScale = 1f; }
                    bt.children = ch;
                }
                state.speedParameterActive = true; state.speedParameter = PlayerMotor.P_MUL;
                if (first == null) first = state;
            }
            if (first != null) sm.defaultState = first;
            (string st, AnimationClip clip, float spd)[] S = {
                ("Dive", Clip("Goalkeeper_Diving_Save"), 1.3f), ("Slide", Clip("Running_Slide"), 1.2f), ("Pitch", Clip("Baseball_Pitching_1"), 1),
                ("Catcher", ClipIn("Baseball_Catcher", "CatcherSquat") ?? Clip("Baseball_Catcher"), 1), ("Umpire", Clip("Baseball_Umpire"), 1), ("Stance", Clip("Baseball_Idle"), 1), ("Swing", ClipIn("Baseball_Hit", "SwingT") ?? Clip("Baseball_Hit"), 1), ("BatStrike", ClipIn("Baseball_Strike", "BatStrike"), 1),
                ("Bunt", Clip("Baseball_Bunt"), 1), ("BuntStance", Clip("Baseball_Bunt"), 0), ("Celebrate", Clip("Victory"), 1),
                ("Throw", ClipIn("Baseball_Pitching", "Throw"), 1.15f), ("CatcherThrow", ClipIn("Baseball_Catcher", "CatcherThrow"), 1f) };
            foreach (var (st, c, spd) in S) { if (c == null) { Debug.LogWarning($"[Game] 클립 없음: {st}"); continue; } var s = sm.AddState(st); s.motion = c; s.speed = spd == 0 ? 0.0001f : spd; }
            return ac;
        }

        // 질주 클립의 실제 지면 속도(m/s): 발이 땅에 닿아 있는 동안 발이 몸 뒤로 미끄러지는 속도 = 몸이 앞으로 가는 속도
        static float RunSpeed(GameObject probe, AnimationClip c)
        {
            if (c == null) return 7.2f;
            var an = probe.GetComponent<Animator>(); var feet = new[] { an.GetBoneTransform(HumanBodyBones.LeftFoot), an.GetBoneTransform(HumanBodyBones.RightFoot) };
            if (feet[0] == null || feet[1] == null) return 7.2f;
            int n = Mathf.Max(8, Mathf.RoundToInt(c.length * 120)); float dt = c.length / n;
            var pos = new Vector3[2, n + 1];
            AnimationMode.StartAnimationMode();
            for (int i = 0; i <= n; i++)
            {
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(probe, c, i * dt); AnimationMode.EndSampling();
                for (int f = 0; f < 2; f++) pos[f, i] = probe.transform.InverseTransformPoint(feet[f].position);
            }
            AnimationMode.StopAnimationMode();
            float sum = 0; int cnt = 0;
            for (int f = 0; f < 2; f++)
            {
                float minY = float.MaxValue; for (int i = 0; i <= n; i++) minY = Mathf.Min(minY, pos[f, i].y);
                for (int i = 0; i < n; i++)
                {
                    if (pos[f, i].y > minY + 0.03f || pos[f, i + 1].y > minY + 0.03f) continue; // 발이 땅에 붙은 구간만
                    var d = pos[f, i + 1] - pos[f, i]; d.y = 0; sum += d.magnitude / dt; cnt++;
                }
            }
            float v = cnt > 0 ? sum / cnt : 7.2f;
            if (v < 3.5f || v > 11f) { Debug.LogWarning($"[Game] 질주 클립 속도 측정 이상({v:0.0}m/s) → 7.2 사용"); v = 7.2f; }
            return v;
        }
        // 클립에서 오른손 속도가 가장 빠른 순간 = 투구 릴리스 / 배트 맞는 순간
        static float PeakHand(GameObject probe, AnimationClip c, float from = 0.2f)
        {
            var hand = probe.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightHand);
            AnimationMode.StartAnimationMode(); float best = 0, at = c.length * 0.5f; Vector3 prev = Vector3.zero;
            for (float t = 0; t <= c.length; t += 1f / 60)
            {
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(probe, c, t); AnimationMode.EndSampling();
                var p = hand.position; if (t > 0) { float v = (p - prev).magnitude * 60; if (t > c.length * from && v > best) { best = v; at = t; } } prev = p;
            }
            AnimationMode.StopAnimationMode(); return at;
        }

        // 스윙 '맞는 순간' = 배트가 투구 선(z축)에 수직이 되어 홈플레이트 쪽(+x)을 가리키는 순간 (웹 loader.js 와 같은 방법)
        //  손 속도 최고점은 배트가 아직 포수 쪽으로 누워 있는 채찍 전 순간이라 그보다 조금 뒤. 우타자 배치(회전 0·거울 없음)로 샘플
        static float BatContact(GameObject probe, AnimationClip c, float peak)
        {
            var rig = probe.GetComponent<PlayerRig>(); if (rig) rig.SetRole(Role.Batter);
            var bat = probe.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "bat" && t.parent.name == "BatSocket");
            if (bat == null) return peak;
            probe.transform.SetPositionAndRotation(BatterSetup.Pos(1), Quaternion.Euler(0, BatterSetup.Yaw(1), 0)); probe.transform.localScale = new Vector3(BatterSetup.Scale(1), 1, 1);
            AnimationMode.StartAnimationMode(); float found = -1; Vector3 prev = Vector3.zero;
            for (float t = Mathf.Max(0, peak - 0.05f); t <= Mathf.Min(c.length, peak + 0.45f); t += 1f / 120)
            {
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(probe, c, t); AnimationMode.EndSampling();
                var d = bat.up; d.y = 0;
                if (t > peak - 0.05f + 1e-4f && prev.z < 0 && d.z >= 0 && d.x > 0.2f) { found = t - (1f / 120) * (d.z / Mathf.Max(1e-5f, d.z - prev.z)); break; }
                prev = d;
            }
            AnimationMode.StopAnimationMode();
            Debug.Log($"[Game] 스윙 손 속도 최고 {peak:0.000}s → 배트 수직(컨택) {(found < 0 ? "못 찾음" : found.ToString("0.000") + "s")}");
            return found < 0 ? peak : found;
        }

        [MenuItem("HomerunKing/3. 메뉴 + 1대1 경기 씬 만들기")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; Debug.LogWarning("플레이 중지 후 다시 실행"); return; }
            HomerunSceneBuilder.ImportAnimations();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Gen}/Player.prefab") ?? ArtTools.BuildPlayerPrefab();
            var probe = (GameObject)Object.Instantiate(prefab);
            float rel = PeakHand(probe, Clip("Baseball_Pitching_1"), 0.35f), hit = BatContact(probe, Clip("Baseball_Hit"), PeakHand(probe, Clip("Baseball_Hit"), 0.15f));
            var throwClip = ClipIn("Baseball_Pitching", "Throw");
            float thr = throwClip != null ? PeakHand(probe, throwClip, 0.05f) / 1.15f : 0.35f; // 상태 속도 1.15배
            float runV = RunSpeed(probe, Clip("Fast_Run"));
            Object.DestroyImmediate(probe);
            var ac = BuildController(runV);
            Debug.Log($"[Game] 투구 릴리스 {rel:0.00}s · 스윙 임팩트 {hit:0.00}s · 송구 릴리스 {thr:0.00}s · 질주 클립 {runV:0.0}m/s");
            var sfxClips = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/HomerunKing/Art/SFX" }).Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            System.IO.Directory.CreateDirectory(Scenes);

            // ── 경기 씬 ──
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var st = new GameObject("Stadium").transform; StadiumBuilder.Build(st, true);
            // 공: 실밥 야구공 + 회전 + 최소 화면 크기 + 잔상 + 그림자 (BallView)
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere); ball.name = "Ball"; Object.DestroyImmediate(ball.GetComponent<Collider>()); ball.transform.localScale = Vector3.one * BallView.Diameter;
            var seam = BallparkBuilder.BallTexture();
            ball.GetComponent<Renderer>().sharedMaterial = BallparkBuilder.LitMat("Baseball", seam, Color.white, 0.38f, seam, new Color(0.16f, 0.16f, 0.15f)); // 살짝 자체 발광 → 밤하늘에서도 보임
            var bv = ball.AddComponent<BallView>();
            var tr = ball.AddComponent<TrailRenderer>();
            tr.time = 0.11f; tr.minVertexDistance = 0.03f; tr.numCapVertices = 2; tr.alignment = LineAlignment.View; tr.emitting = false;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; tr.receiveShadows = false;
            tr.widthCurve = new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.25f));
            var grad = new Gradient(); grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f, 0.97f, 0.9f), 1) }, new[] { new GradientAlphaKey(0.55f, 0), new GradientAlphaKey(0f, 1) });
            tr.colorGradient = grad;
            tr.sharedMaterial = BallparkBuilder.CustomMat("BallTrail", "HomerunKing/Additive", null, Color.white);
            bv.trail = tr;
            var sh = GameObject.CreatePrimitive(PrimitiveType.Quad); sh.name = "BallShadow"; Object.DestroyImmediate(sh.GetComponent<Collider>());
            sh.transform.rotation = Quaternion.Euler(90, 0, 0);
            var shr = sh.GetComponent<Renderer>(); shr.sharedMaterial = BallparkBuilder.CustomMat("BallShadow", "HomerunKing/AlphaUnlit", BallparkBuilder.ShadowTexture(), new Color(0, 0, 0, 0.55f));
            shr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; shr.receiveShadows = false;
            bv.shadow = sh.transform;
            // PCI (타격 커서): 둥근 사각 느낌의 금색 틀 + 가운데 점
            var pci = new GameObject("PCI").transform; var pm = StadiumBuilder.Mat("PCIMat", null, Vector2.one, 0.5f, new Color(1f, 0.85f, 0.25f), null, new Color(1.6f, 1.3f, 0.4f));
            foreach (var (n, p, s) in new[] { ("T", new Vector3(0, 0.16f, 0), new Vector3(0.43f, 0.008f, 0.004f)), ("B", new Vector3(0, -0.16f, 0), new Vector3(0.43f, 0.008f, 0.004f)), ("L", new Vector3(-0.215f, 0, 0), new Vector3(0.008f, 0.32f, 0.004f)), ("R", new Vector3(0.215f, 0, 0), new Vector3(0.008f, 0.32f, 0.004f)), ("C", Vector3.zero, new Vector3(0.02f, 0.02f, 0.004f)) })
            { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(pci); g.transform.localPosition = p; g.transform.localScale = s; g.GetComponent<Renderer>().sharedMaterial = pm; g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera"; var cam = camGo.AddComponent<Camera>(); camGo.AddComponent<AudioListener>();
            cam.fieldOfView = 40; cam.nearClipPlane = 0.05f; cam.farClipPlane = 3000; cam.clearFlags = CameraClearFlags.Skybox; // 먼 클립 = 주변 도시까지
            var cd = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); cd.renderPostProcessing = true; cd.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var sfx = new GameObject("Sfx").AddComponent<Sfx>(); sfx.clips = sfxClips;
            var dir = new GameObject("GameDirector").AddComponent<GameDirector>();
            dir.playerPrefab = prefab; dir.ctrl = ac; dir.ball = ball.transform; dir.pciRoot = pci; dir.cam = cam; dir.pitchRelease = rel; dir.swingContact = hit; dir.swingLen = (ClipIn("Baseball_Hit", "SwingT") ?? Clip("Baseball_Hit")).length;
            dir.pitchLen = Clip("Baseball_Pitching_1").length; dir.throwRelease = thr; dir.throwLen = throwClip != null ? throwClip.length / 1.15f : 1.2f; dir.sprintClipSpeed = runV;
            dir.gameObject.AddComponent<GameUI>().D = dir;
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), $"{Scenes}/Game.unity");

            // ── 메뉴 씬 ──
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mc = new GameObject("Main Camera").AddComponent<Camera>(); mc.clearFlags = CameraClearFlags.SolidColor; mc.backgroundColor = new Color(0.03f, 0.06f, 0.14f); mc.gameObject.AddComponent<AudioListener>();
            var msfx = new GameObject("Sfx").AddComponent<Sfx>(); msfx.clips = sfxClips.Where(c => c.name.StartsWith("ui_")).ToArray(); msfx.crowdVolume = 0;
            var menu = new GameObject("Menu").AddComponent<MenuUI>();
            menu.background = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/HomerunKing/Art/UI/home_bg.jpg") ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/HomerunKing/Art/UI/menu_bg.jpg");
            menu.logo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/HomerunKing/Art/UI/logo_walkoff.png");
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), $"{Scenes}/Menu.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene($"{Scenes}/Menu.unity", true), new EditorBuildSettingsScene($"{Scenes}/Game.unity", true) };
            Debug.Log("[Game] 메뉴·경기 씬 생성 완료 — Menu 씬에서 ▶");
        }
    }
}
