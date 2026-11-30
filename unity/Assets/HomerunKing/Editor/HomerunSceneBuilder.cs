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
                var clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.name = name;
                    c.loopTime = Loops.Contains(name);
                    c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true; // 제자리 동작(루트 이동은 게임 코드가)
                    c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
                }
                imp.clipAnimations = clips; dirty = true;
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
            return AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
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
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Anim}/{fbx}.fbx");
            var g = (GameObject)PrefabUtility.InstantiatePrefab(model);
            g.name = name; g.transform.position = pos; g.transform.rotation = Quaternion.Euler(0, rotY, 0);
            var a = g.GetComponent<Animator>() ?? g.AddComponent<Animator>();
            a.runtimeAnimatorController = ac; a.applyRootMotion = false;
            return a;
        }

        [MenuItem("HomerunKing/2. Build Batting Scene")]
        public static void Build()
        {
            ImportAnimations();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 조명: 낮 경기 햇빛 + 하늘색 환경광
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.6f; sun.shadows = LightShadows.Soft; sun.color = new Color(1f, 0.96f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(48, 150, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.88f); RenderSettings.ambientEquatorColor = new Color(0.5f, 0.55f, 0.5f); RenderSettings.ambientGroundColor = new Color(0.25f, 0.3f, 0.2f);

            // 경기장
            var field = new GameObject("Field").transform;
            var grass = Mat("Grass", new Color(0.22f, 0.5f, 0.2f), 0.05f);
            var grass2 = Mat("GrassInfield", new Color(0.26f, 0.56f, 0.22f), 0.05f);
            var dirt = Mat("Dirt", new Color(0.62f, 0.42f, 0.27f), 0.02f);
            var white = Mat("Chalk", Color.white, 0.1f);
            var wall = Mat("Wall", new Color(0.08f, 0.22f, 0.16f), 0.3f);
            float H = Field.H;
            Prim(PrimitiveType.Plane, "Outfield", field, new Vector3(0, 0, 60), new Vector3(28, 1, 22), grass);
            Prim(PrimitiveType.Cylinder, "InfieldDirt", field, new Vector3(0, 0.005f, Field.Mound.z), new Vector3(Field.InfieldDirtRadius * 2, 0.005f, Field.InfieldDirtRadius * 2), dirt);
            Prim(PrimitiveType.Cube, "InfieldGrass", field, new Vector3(0, 0.012f, H), new Vector3(Field.BaseDistance - 2.2f, 0.01f, Field.BaseDistance - 2.2f), grass2, 45);
            Prim(PrimitiveType.Cylinder, "HomeCircle", field, new Vector3(0, 0.016f, 0), new Vector3(Field.HomeCircleRadius * 2, 0.004f, Field.HomeCircleRadius * 2), dirt);
            Prim(PrimitiveType.Cylinder, "Mound", field, Field.Mound + Vector3.up * (Field.MoundHeight / 2), new Vector3(Field.MoundRadius * 2, Field.MoundHeight / 2, Field.MoundRadius * 2), dirt);
            Prim(PrimitiveType.Cube, "Rubber", field, Field.Mound + Vector3.up * (Field.MoundHeight + 0.01f), new Vector3(0.61f, 0.02f, 0.15f), white);
            Prim(PrimitiveType.Cube, "HomePlate", field, new Vector3(0, 0.022f, 0.2f), new Vector3(0.43f, 0.01f, 0.43f), white);
            foreach (var (n, p) in new[] { ("1B", Field.First), ("2B", Field.Second), ("3B", Field.Third) })
                Prim(PrimitiveType.Cube, n, field, p + Vector3.up * 0.04f, new Vector3(0.38f, 0.08f, 0.38f), white, 45);
            // 파울라인 (홈 → 폴대 100m)
            foreach (int s in new[] { -1, 1 })
            {
                var dir = new Vector3(s * Mathf.Sin(Field.Foul), 0, Mathf.Cos(Field.Foul));
                Prim(PrimitiveType.Cube, s > 0 ? "FoulLine1B" : "FoulLine3B", field, dir * 50f + Vector3.up * 0.02f, new Vector3(0.08f, 0.005f, 100f), white, s * 45f);
            }
            // 펜스: 1° 간격 판
            var fence = new GameObject("Fence").transform; fence.SetParent(field);
            for (int deg = -45; deg < 45; deg++)
            {
                float a0 = deg * Mathf.Deg2Rad, a1 = (deg + 1) * Mathf.Deg2Rad;
                Vector3 p0 = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)) * Field.FenceR(a0), p1 = new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1)) * Field.FenceR(a1);
                var mid = (p0 + p1) / 2; float len = Vector3.Distance(p0, p1);
                var seg = Prim(PrimitiveType.Cube, $"F{deg}", fence, mid + Vector3.up * Field.WallHeight / 2, new Vector3(len + 0.05f, Field.WallHeight, 0.3f), wall);
                seg.transform.rotation = Quaternion.LookRotation(p1 - p0) * Quaternion.Euler(0, 90, 0);
            }

            // 선수
            var cPitch = Controller("Pitcher", "Breathing_Idle", "Pitch", "Baseball_Pitching_1");
            var cBat = Controller("Batter", "Baseball_Idle", "Swing", "Baseball_Hit");
            var cCatch = Controller("Catcher", "Baseball_Catcher");
            var cUmp = Controller("Umpire", "Baseball_Umpire");
            var pitcher = Player("Baseball_Pitching_1", cPitch, Field.Mound + Vector3.up * Field.MoundHeight, 180, "Pitcher");
            var batter = Player("Baseball_Idle", cBat, new Vector3(-0.95f, 0, 0.25f), 90, "Batter");
            var catcher = Player("Baseball_Catcher", cCatch, new Vector3(0, 0, -1.1f), 0, "Catcher");
            var umpire = Player("Baseball_Umpire", cUmp, new Vector3(0.15f, 0, -2.0f), 0, "Umpire");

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

            // 카메라: 포수 뒤 타격 시점
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>(); camGo.AddComponent<AudioListener>();
            cam.fieldOfView = 38; cam.nearClipPlane = 0.05f; cam.farClipPlane = 600;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.72f, 0.92f);
            // 포수 시점: 포수·주심은 타격 카메라에서 숨김(레이어 31), 그림자는 유지
            const int HiddenLayer = 31;
            foreach (var t in catcher.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = HiddenLayer;
            foreach (var t in umpire.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = HiddenLayer;
            cam.cullingMask = ~(1 << HiddenLayer);
            camGo.transform.position = new Vector3(0, 1.35f, -2.6f); camGo.transform.LookAt(new Vector3(0, 1.05f, 14f));
            cam.fieldOfView = 44;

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
