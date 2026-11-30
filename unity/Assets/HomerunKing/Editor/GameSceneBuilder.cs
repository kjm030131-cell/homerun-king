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
        static AnimationClip Clip(string n) => AssetDatabase.LoadAllAssetsAtPath($"{Anim}/{n}.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        static AnimatorController BuildController()
        {
            var path = $"{Gen}/All.controller"; AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = ac.layers[0].stateMachine;
            (string st, string clip, float spd)[] S = {
                ("Ready","Goalkeeper_Idle",1), ("Run","Fast_Run",0.72f), ("Sprint","Fast_Run",1f), ("Lead","Baseball_Idle_2",1), ("Dive","Goalkeeper_Diving_Save",1.3f),
                ("Slide","Running_Slide",1.2f), ("Pitch","Baseball_Pitching_1",1), ("PIdle","Breathing_Idle",1), ("Catcher","Baseball_Catcher",1), ("Umpire","Baseball_Umpire",1),
                ("Stance","Baseball_Idle",1), ("Swing","Baseball_Hit",1), ("Bunt","Baseball_Bunt",1), ("BuntStance","Baseball_Bunt",0), ("Celebrate","Victory",1) };
            foreach (var (st, cl, spd) in S) { var c = Clip(cl); if (c == null) continue; var s = sm.AddState(st); s.motion = c; s.speed = spd == 0 ? 0.0001f : spd; if (st == "Ready") sm.defaultState = s; }
            return ac;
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
            var ac = BuildController();
            var probe = (GameObject)Object.Instantiate(prefab);
            float rel = PeakHand(probe, Clip("Baseball_Pitching_1"), 0.35f), hit = BatContact(probe, Clip("Baseball_Hit"), PeakHand(probe, Clip("Baseball_Hit"), 0.15f));
            Object.DestroyImmediate(probe);
            Debug.Log($"[Game] 투구 릴리스 {rel:0.00}s · 스윙 임팩트 {hit:0.00}s");
            var sfxClips = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/HomerunKing/Art/SFX" }).Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            System.IO.Directory.CreateDirectory(Scenes);

            // ── 경기 씬 ──
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var st = new GameObject("Stadium").transform; StadiumBuilder.Build(st, true);
            var white = StadiumBuilder.Mat("Chalk", null, Vector2.one, 0.1f, Color.white);
            void prim(PrimitiveType t, string n, Vector3 p, Vector3 s, Material m, float ry = 0) { var g = GameObject.CreatePrimitive(t); g.name = n; g.transform.SetParent(st); g.transform.position = p; g.transform.localScale = s; g.transform.rotation = Quaternion.Euler(0, ry, 0); g.GetComponent<Renderer>().sharedMaterial = m; Object.DestroyImmediate(g.GetComponent<Collider>()); }
            prim(PrimitiveType.Cylinder, "Mound", new Vector3(0, 0.1f, 18.44f), new Vector3(5.48f, 0.12f, 5.48f), StadiumBuilder.Mat("MoundTop", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/HomerunKing/Art/Stadium/mound.jpg"), new Vector2(2, 2), 0.02f, new Color(0.85f, 0.78f, 0.74f)));
            prim(PrimitiveType.Cube, "Rubber", new Vector3(0, 0.235f, 18.44f), new Vector3(0.61f, 0.02f, 0.15f), white);
            prim(PrimitiveType.Cube, "HomePlate", new Vector3(0, 0.008f, 0.2f), new Vector3(0.43f, 0.01f, 0.43f), white);
            float H = (float)S.H; foreach (var (n, p) in new[] { ("1B", new Vector3(H, 0.04f, H)), ("2B", new Vector3(0, 0.04f, 2 * H)), ("3B", new Vector3(-H, 0.04f, H)) }) prim(PrimitiveType.Cube, n, p, new Vector3(0.38f, 0.08f, 0.38f), white, 45);
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere); ball.name = "Ball"; Object.DestroyImmediate(ball.GetComponent<Collider>()); ball.transform.localScale = Vector3.one * 0.074f;
            ball.GetComponent<Renderer>().sharedMaterial = StadiumBuilder.Mat("BallMat", null, Vector2.one, 0.45f, new Color(0.97f, 0.96f, 0.93f));
            // PCI (타격 커서): 둥근 사각 느낌의 금색 틀 + 가운데 점
            var pci = new GameObject("PCI").transform; var pm = StadiumBuilder.Mat("PCIMat", null, Vector2.one, 0.5f, new Color(1f, 0.85f, 0.25f), null, new Color(1.6f, 1.3f, 0.4f));
            foreach (var (n, p, s) in new[] { ("T", new Vector3(0, 0.16f, 0), new Vector3(0.43f, 0.008f, 0.004f)), ("B", new Vector3(0, -0.16f, 0), new Vector3(0.43f, 0.008f, 0.004f)), ("L", new Vector3(-0.215f, 0, 0), new Vector3(0.008f, 0.32f, 0.004f)), ("R", new Vector3(0.215f, 0, 0), new Vector3(0.008f, 0.32f, 0.004f)), ("C", Vector3.zero, new Vector3(0.02f, 0.02f, 0.004f)) })
            { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(pci); g.transform.localPosition = p; g.transform.localScale = s; g.GetComponent<Renderer>().sharedMaterial = pm; g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera"; var cam = camGo.AddComponent<Camera>(); camGo.AddComponent<AudioListener>();
            cam.fieldOfView = 40; cam.nearClipPlane = 0.05f; cam.farClipPlane = 800; cam.clearFlags = CameraClearFlags.Skybox;
            var cd = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); cd.renderPostProcessing = true; cd.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var sfx = new GameObject("Sfx").AddComponent<Sfx>(); sfx.clips = sfxClips;
            var dir = new GameObject("GameDirector").AddComponent<GameDirector>();
            dir.playerPrefab = prefab; dir.ctrl = ac; dir.ball = ball.transform; dir.pciRoot = pci; dir.cam = cam; dir.pitchRelease = rel; dir.swingContact = hit; dir.swingLen = Clip("Baseball_Hit").length;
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
