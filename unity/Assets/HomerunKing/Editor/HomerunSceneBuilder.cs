// 홈런왕 — 타격 1:1 장면을 코드로 만드는 에디터 도구
// 메뉴: HomerunKing > Build Batting Scene
//  1) Mixamo FBX(Animations 폴더)를 Humanoid 로 가져오고 대기 동작은 반복 재생으로
//  2) 투수·타자·포수·심판 애니메이터 컨트롤러 생성
//  3) 잠실 규격 경기장(잔디·내야 흙·마운드·베이스·파울라인·펜스)과 선수·공·카메라·조명 배치
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HomerunKing.EditorTools
{
    public static class HomerunSceneBuilder
    {
        const string Root = "Assets/HomerunKing";
        const string Anim = Root + "/Animations";
        const string Gen = Root + "/Generated";

        // (원본 FBX, 클립 이름, 시작초, 끝초) — 야수 송구는 투구 동작의 스트라이드~팔로스루 (웹 clips.json "throw")
        public static readonly (string src, string clip, float t0, float t1, bool loop)[] Extra = {
            ("Baseball_Pitching", "Throw", 1.45f, 2.75f, false),
            ("Baseball_Catcher", "CatcherThrow", 4.3f, 6.6f, false),
            ("Baseball_Catcher", "CatcherSquat", 6.9f, 9.17f, true), // 포수 앉은 자세 반복 구간 (웹 catcherSquat) — 전체 클립엔 일어나서 뜬공 잡는 동작까지 있음
            ("Baseball_Hit", "SwingT", 0f, 1.62f, false),            // 스윙만 (웹 swing trim) — 뒤쪽 동작이 어색했음
            ("Baseball_Strike", "BatStrike", 1.75f, 6.93f, false),   // 헛스윙 뒤 반응: 배트 내리고 → 다시 타격 자세 (웹 batStrike)
        };
        static readonly string[] Loops = { "Baseball_Idle", "Baseball_Idle_1", "Baseball_Idle_2", "Breathing_Idle", "Baseball_Catcher", "Baseball_Umpire", "Goalkeeper_Idle", "Fast_Run", "Baseball_Milling_Idle" };

        [MenuItem("HomerunKing/1. Import Animations (Humanoid)")]
        public static void ImportAnimations()
        {
            CopyMixamoFromRepo();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Anim }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                if (imp == null) continue;
                bool dirty = false;
                if (imp.animationType != ModelImporterAnimationType.Human) { imp.animationType = ModelImporterAnimationType.Human; imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; dirty = true; }
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                var defs = imp.defaultClipAnimations;
                if (defs.Length == 0) continue;
                var main = defs[0];
                main.name = name;
                main.loopTime = Loops.Contains(name);
                main.lockRootRotation = true; main.lockRootHeightY = true; main.lockRootPositionXZ = true; // 제자리 동작(루트 이동은 게임 코드가)
                main.keepOriginalOrientation = true; main.keepOriginalPositionY = true; main.keepOriginalPositionXZ = true;
                var clips = new System.Collections.Generic.List<ModelImporterClipAnimation> { main };
                // 한 FBX 에서 구간을 잘라 쓰는 추가 클립 (웹 clips.json 의 trim 과 같은 구간)
                foreach (var (src, clipName, t0, t1, loop) in Extra)
                {
                    if (src != name) continue;
                    var loaded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                    float fps = loaded != null && loaded.frameRate > 0 ? loaded.frameRate : 30f;
                    clips.Add(new ModelImporterClipAnimation {
                        name = clipName, takeName = main.takeName,
                        firstFrame = Mathf.Max(main.firstFrame, t0 * fps), lastFrame = Mathf.Min(main.lastFrame, t1 * fps),
                        loopTime = loop, lockRootRotation = true, lockRootHeightY = true, lockRootPositionXZ = true,
                        keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true,
                    });
                }
                imp.clipAnimations = clips.ToArray(); dirty = true;
                if (dirty) imp.SaveAndReimport();
            }
            Debug.Log("[HomerunKing] 애니메이션 Humanoid 가져오기 완료");
        }

        // 저장소 루트의 assets-src/mixamo(웹판과 공유) → Assets/HomerunKing/Animations 로 복사. FBX 중복 커밋 방지.
        static void CopyMixamoFromRepo()
        {
            var src = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../../assets-src/mixamo"));
            var dst = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../" + Anim));
            if (!System.IO.Directory.Exists(src)) return;
            System.IO.Directory.CreateDirectory(dst);
            int n = 0;
            foreach (var f in System.IO.Directory.GetFiles(src, "*.fbx"))
            {
                var to = System.IO.Path.Combine(dst, System.IO.Path.GetFileName(f));
                if (!System.IO.File.Exists(to)) { System.IO.File.Copy(f, to); n++; }
            }
            if (n > 0) { AssetDatabase.Refresh(); Debug.Log($"[HomerunKing] Mixamo FBX {n}개 복사"); }
        }

        static AnimationClip Clip(string fbx)
        {
            var p = $"{Anim}/{fbx}.fbx";
            return AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).OrderByDescending(c => c.name == fbx).FirstOrDefault();
        }

        static AnimatorController Controller(string name, string idle, string actionTrigger = null, string action = null)
        {
            System.IO.Directory.CreateDirectory(Gen);
            var path = $"{Gen}/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = ac.layers[0].stateMachine;
            var sIdle = sm.AddState("Idle"); sIdle.motion = Clip(idle); sm.defaultState = sIdle;
            if (actionTrigger != null)
            {
                ac.AddParameter(actionTrigger, AnimatorControllerParameterType.Trigger);
                var sAct = sm.AddState(actionTrigger); sAct.motion = Clip(action);
                var go = sIdle.AddTransition(sAct); go.AddCondition(AnimatorConditionMode.If, 0, actionTrigger); go.hasExitTime = false; go.duration = 0.12f;
                var back = sAct.AddTransition(sIdle); back.hasExitTime = true; back.exitTime = 0.92f; back.duration = 0.35f;
            }
            return ac;
        }

        static Material Mat(string name, Color c, float smooth = 0.2f)
        {
            System.IO.Directory.CreateDirectory(Gen);
            var path = $"{Gen}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, float rotY = 0)
        {
            var g = GameObject.CreatePrimitive(t); g.name = name; g.transform.SetParent(parent);
            g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localRotation = Quaternion.Euler(0, rotY, 0);
            g.GetComponent<Renderer>().sharedMaterial = m;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        static Animator Player(string fbx, AnimatorController ac, Vector3 pos, float rotY, string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Gen}/Player.prefab") ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{Anim}/{fbx}.fbx"); // 웹판 유니폼 선수 모델(휴머노이드) 우선
            var g = (GameObject)PrefabUtility.InstantiatePrefab(model);
            g.name = name; g.transform.position = pos; g.transform.rotation = Quaternion.Euler(0, rotY, 0);
            if (!g.TryGetComponent<Animator>(out var a)) a = g.AddComponent<Animator>();
            a.runtimeAnimatorController = ac; a.applyRootMotion = false;
            return a;
        }

        [MenuItem("HomerunKing/2. Build Batting Scene")]
        public static void Build()
        {
            ImportAnimations();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 경기장: 웹 에셋으로 잠실 구장 (StadiumBuilder)
            var field = new GameObject("Stadium").transform;
            StadiumBuilder.Build(field, night: true);
            var white = Mat("Chalk", Color.white, 0.1f);
            // 마운드·베이스·홈플레이트는 BallparkBuilder 가 만듦(웹과 같은 단면)

            // 선수
            var cPitch = Controller("Pitcher", "Breathing_Idle", "Pitch", "Baseball_Pitching_1");
            var cBat = Controller("Batter", "Baseball_Idle", "Swing", "Baseball_Hit");
            var cCatch = Controller("Catcher", "Baseball_Catcher");
            var cUmp = Controller("Umpire", "Baseball_Umpire");
            var pitcher = Player("Baseball_Pitching_1", cPitch, Field.Mound + Vector3.up * Field.MoundHeight, 180, "Pitcher");
            var batter = Player("Baseball_Idle", cBat, new Vector3(-0.95f, 0, 0.25f), 90, "Batter");
            var catcher = Player("Baseball_Catcher", cCatch, new Vector3(0, 0, -1.1f), 0, "Catcher");
            var umpire = Player("Baseball_Umpire", cUmp, new Vector3(0.15f, 0, -2.0f), 0, "Umpire");
            // 역할별 장비 + 팀 유니폼 (홈 = 수비: 흰 유니폼, 원정 = 타격: 팀 색) — 런타임에 다시 적용(텍스처는 씬에 저장 안 함)
            void Look(Animator a, View.Role r, string side) { var rig = a.GetComponent<View.PlayerRig>(); if (rig == null) return; rig.SetRole(r); var lk = a.gameObject.AddComponent<View.RigLook>(); lk.role = r; lk.side = side; }
            Look(pitcher, View.Role.Pitcher, "home"); Look(batter, View.Role.Batter, "away"); Look(catcher, View.Role.Catcher, "home"); Look(umpire, View.Role.Umpire, "ump");

            // 공 · 타격 커서
            var ball = Prim(PrimitiveType.Sphere, "Ball", null, Pitches.Release, Vector3.one * 0.074f, Mat("Ball", new Color(0.97f, 0.97f, 0.95f), 0.4f));
            var pci = new GameObject("PCI");
            var pciMat = Mat("PCI", new Color(1f, 0.85f, 0.2f), 0.5f);
            foreach (var (n, pos, sc) in new[] { ("T", new Vector3(0, 0.16f, 0), new Vector3(0.32f, 0.008f, 0.008f)), ("B", new Vector3(0, -0.16f, 0), new Vector3(0.32f, 0.008f, 0.008f)), ("L", new Vector3(-0.16f, 0, 0), new Vector3(0.008f, 0.32f, 0.008f)), ("R", new Vector3(0.16f, 0, 0), new Vector3(0.008f, 0.32f, 0.008f)) })
                Prim(PrimitiveType.Cube, n, pci.transform, pos, sc, pciMat);
            // 스트라이크존 틀(흐리게)
            var zoneMat = Mat("ZoneLine", new Color(1f, 1f, 1f, 1f), 0f);
            var zone = new GameObject("StrikeZone").transform; var z = Field.Zone; float zw = z.width, zh = z.height, zc = z.center.y;
            Prim(PrimitiveType.Cube, "ZT", zone, new Vector3(0, z.yMax, 0), new Vector3(zw, 0.006f, 0.006f), zoneMat);
            Prim(PrimitiveType.Cube, "ZB", zone, new Vector3(0, z.yMin, 0), new Vector3(zw, 0.006f, 0.006f), zoneMat);
            Prim(PrimitiveType.Cube, "ZL", zone, new Vector3(z.xMin, zc, 0), new Vector3(0.006f, zh, 0.006f), zoneMat);
            Prim(PrimitiveType.Cube, "ZR", zone, new Vector3(z.xMax, zc, 0), new Vector3(0.006f, zh, 0.006f), zoneMat);

            // 효과음: Art/SFX 의 합성 WAV (tools/unity/make_sfx.py)
            var sfx = new GameObject("Sfx").AddComponent<View.Sfx>();
            sfx.clips = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/HomerunKing/Art/SFX" }).Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).ToArray();

            // 카메라: 포수 뒤 타격 시점
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>(); camGo.AddComponent<AudioListener>();
            cam.fieldOfView = 38; cam.nearClipPlane = 0.05f; cam.farClipPlane = 600;
            cam.clearFlags = CameraClearFlags.Skybox;
            var camData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); camData.renderPostProcessing = true; camData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            // 포수 시점: 포수·주심은 타격 카메라에서 숨김(레이어 31), 그림자는 유지
            const int HiddenLayer = 31;
            foreach (var t in catcher.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = HiddenLayer;
            foreach (var t in umpire.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = HiddenLayer;
            cam.cullingMask = ~(1 << HiddenLayer);
            camGo.transform.position = new Vector3(0.25f, 1.5f, -3.6f); camGo.transform.LookAt(new Vector3(0, 1.0f, 16f));
            cam.fieldOfView = 40;

            var ctl = new GameObject("AtBat").AddComponent<AtBatController>();
            ctl.pitcher = pitcher; ctl.batter = batter; ctl.catcher = catcher; ctl.umpire = umpire;
            ctl.ball = ball.transform; ctl.pci = pci.transform; ctl.cam = cam;

            System.IO.Directory.CreateDirectory(Root + "/Scenes");
            EditorSceneManager.SaveScene(scene, Root + "/Scenes/BattingPractice.unity");
            AssetDatabase.SaveAssets();
            Debug.Log("[HomerunKing] 타격 장면 생성 완료: Assets/HomerunKing/Scenes/BattingPractice.unity");
        }
    }
}
