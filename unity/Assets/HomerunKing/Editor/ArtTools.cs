// ArtTools.cs — 웹판 에셋(glb 모델 등)을 유니티용으로 준비: 재가져오기, 선수 휴머노이드 아바타·프리팹 생성
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HomerunKing.EditorTools
{
    public static class ArtTools
    {
        const string Models = "Assets/HomerunKing/Art/Models";
        const string Gen = "Assets/HomerunKing/Generated";

        // 저장소 원본 에셋 → Assets/HomerunKing/Art (웹판과 같은 파일을 공유, 중복 커밋 없음)
        [MenuItem("HomerunKing/Art/설치 (저장소 에셋 복사)")]
        public static void InstallArt()
        {
            string repo = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../.."));
            string dst = System.IO.Path.Combine(Application.dataPath, "HomerunKing/Art");
            void copy(string from, string to, string pat)
            {
                var src = System.IO.Path.Combine(repo, from); if (!System.IO.Directory.Exists(src)) return;
                var d = System.IO.Path.Combine(dst, to); System.IO.Directory.CreateDirectory(d);
                foreach (var f in System.IO.Directory.GetFiles(src, pat)) { var t = System.IO.Path.Combine(d, System.IO.Path.GetFileName(f)); if (!System.IO.File.Exists(t)) System.IO.File.Copy(f, t); }
            }
            copy("assets-src/models", "Models", "*.glb"); copy("public/assets/models", "Models", "player.mask.png");
            copy("assets-src/stadium", "Stadium", "*.jpg"); copy("assets-src/ui", "UI", "*.jpg"); copy("assets-src/ui", "UI", "*.png");
            copy("public/assets/sfx", "SFX", "*.mp3"); copy("public/assets/ads", "Ads", "*.jpg");
            AssetDatabase.Refresh();
            if (!System.IO.File.Exists(System.IO.Path.Combine(dst, "Stadium/field_full.jpg"))) Debug.LogWarning("[Art] 바닥 텍스처 없음: python3 tools/unity/bake_field.py 실행 후 다시 열기");
        }

        [MenuItem("HomerunKing/Art/0. glb 다시 가져오기")]
        public static void ReimportGlb()
        {
            foreach (var g in AssetDatabase.FindAssets("", new[] { Models }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith(".glb")) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            }
        }

        // Mixamo 뼈 이름 → 유니티 휴머노이드
        static readonly (string human, string bone)[] Map = {
            ("Hips","Hips"),("Spine","Spine"),("Chest","Spine1"),("UpperChest","Spine2"),("Neck","Neck"),("Head","Head"),
            ("LeftShoulder","LeftShoulder"),("LeftUpperArm","LeftArm"),("LeftLowerArm","LeftForeArm"),("LeftHand","LeftHand"),
            ("RightShoulder","RightShoulder"),("RightUpperArm","RightArm"),("RightLowerArm","RightForeArm"),("RightHand","RightHand"),
            ("LeftUpperLeg","LeftUpLeg"),("LeftLowerLeg","LeftLeg"),("LeftFoot","LeftFoot"),("LeftToes","LeftToeBase"),
            ("RightUpperLeg","RightUpLeg"),("RightLowerLeg","RightLeg"),("RightFoot","RightFoot"),("RightToes","RightToeBase"),
            ("Left Thumb Proximal","LeftHandThumb1"),("Left Thumb Intermediate","LeftHandThumb2"),("Left Thumb Distal","LeftHandThumb3"),
            ("Left Index Proximal","LeftHandIndex1"),("Left Index Intermediate","LeftHandIndex2"),("Left Index Distal","LeftHandIndex3"),
            ("Left Middle Proximal","LeftHandMiddle1"),("Left Middle Intermediate","LeftHandMiddle2"),("Left Middle Distal","LeftHandMiddle3"),
            ("Left Ring Proximal","LeftHandRing1"),("Left Ring Intermediate","LeftHandRing2"),("Left Ring Distal","LeftHandRing3"),
            ("Left Little Proximal","LeftHandPinky1"),("Left Little Intermediate","LeftHandPinky2"),("Left Little Distal","LeftHandPinky3"),
            ("Right Thumb Proximal","RightHandThumb1"),("Right Thumb Intermediate","RightHandThumb2"),("Right Thumb Distal","RightHandThumb3"),
            ("Right Index Proximal","RightHandIndex1"),("Right Index Intermediate","RightHandIndex2"),("Right Index Distal","RightHandIndex3"),
            ("Right Middle Proximal","RightHandMiddle1"),("Right Middle Intermediate","RightHandMiddle2"),("Right Middle Distal","RightHandMiddle3"),
            ("Right Ring Proximal","RightHandRing1"),("Right Ring Intermediate","RightHandRing2"),("Right Ring Distal","RightHandRing3"),
            ("Right Little Proximal","RightHandPinky1"),("Right Little Intermediate","RightHandPinky2"),("Right Little Distal","RightHandPinky3"),
        };

        public const float BodyHeight = 1.85f;
        public static Vector3 BatEuler = new Vector3(0, 0, 90), BatPos = new Vector3(0.0f, 0.09f, 0.03f);
        public static Vector3 GloveEuler = new Vector3(0, -90, 180), GlovePos = new Vector3(0.0f, 0.08f, 0.02f);

        // 장비 정규화: 메시 경계로 크기를 웹 FIT 값에 맞추고, 배트는 손잡이 끝을 원점·배럴을 +Y 로
        static Bounds LocalBounds(GameObject g, out List<Vector3> verts)
        {
            verts = new List<Vector3>();
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh; if (m == null) continue;
                var toRoot = g.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in m.vertices) verts.Add(toRoot.MultiplyPoint3x4(v));
            }
            var b = new Bounds(verts.Count > 0 ? verts[0] : Vector3.zero, Vector3.zero);
            foreach (var v in verts) b.Encapsulate(v);
            return b;
        }
        // 머리 경계상자(월드, T포즈): Head·HeadTop_End 뼈 가중치 합 ≥ 0.5 인 정점 — 웹 loader.js headBox 와 같은 방법
        public static Bounds HeadBox(GameObject body)
        {
            var b = new Bounds(); bool any = false;
            foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = smr.sharedMesh; if (mesh == null) continue;
                int hi = System.Array.FindIndex(smr.bones, t => t != null && (t.name == "Head" || t.name == "mixamorig:Head"));
                int ti = System.Array.FindIndex(smr.bones, t => t != null && t.name.EndsWith("HeadTop_End"));
                if (hi < 0) continue;
                // 스키닝 직접 계산: 월드 = Σ w · (뼈 월드행렬 × 바인드포즈) × 정점 (T포즈 그대로라 정확)
                var vs = mesh.vertices; var bw = mesh.boneWeights; var bp = mesh.bindposes;
                var M = new Matrix4x4[smr.bones.Length];
                for (int j = 0; j < M.Length; j++) M[j] = smr.bones[j] != null ? smr.bones[j].localToWorldMatrix * bp[j] : Matrix4x4.identity;
                for (int i = 0; i < vs.Length && i < bw.Length; i++)
                {
                    var w = bw[i]; float s = 0;
                    if (w.boneIndex0 == hi || w.boneIndex0 == ti) s += w.weight0; if (w.boneIndex1 == hi || w.boneIndex1 == ti) s += w.weight1;
                    if (w.boneIndex2 == hi || w.boneIndex2 == ti) s += w.weight2; if (w.boneIndex3 == hi || w.boneIndex3 == ti) s += w.weight3;
                    if (s < 0.5f) continue;
                    var v = vs[i];
                    var p = M[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0 + M[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1 + M[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2 + M[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }
        // 웹 FIT.cap / FIT.helmet (client/anim/clips.js) 그대로: 폭 = 머리 폭 × width, 축별 stretch, 정수리 위 top, 뒤통수 기준 back
        static readonly Dictionary<string, (float width, Vector3 stretch, float top, float back)> HeadFit = new Dictionary<string, (float, Vector3, float, float)> {
            { "cap", (1.08f, new Vector3(1, 0.93f, 1.1f), 0.01f, -0.006f) },
            { "helmet", (1.27f, new Vector3(1, 0.87f, 1.13f), 0.02f, -0.02f) },
        };
        static Bounds WorldBounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<MeshFilter>(); var b = new Bounds(); bool any = false;
            foreach (var mf in rs) { if (mf.sharedMesh == null) continue; foreach (var v in mf.sharedMesh.vertices) { var p = mf.transform.TransformPoint(v); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); } }
            return b;
        }
        static GameObject FitHeadItem(string glb, Transform socket, Bounds hb)
        {
            var a = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{glb}.glb"); if (a == null || socket == null) return null;
            var F = HeadFit[glb];
            var frame = new GameObject(glb).transform; // 월드(T포즈 캐릭터 공간)에서 맞춘 뒤 머리 소켓에 붙임
            var raw = (GameObject)Object.Instantiate(a, frame); raw.name = glb + "Mesh";
            var ib = WorldBounds(frame.gameObject);
            float k = hb.size.x * F.width / Mathf.Max(1e-4f, ib.size.x);
            frame.localScale = Vector3.Scale(Vector3.one * k, F.stretch);
            ib = WorldBounds(frame.gameObject);
            frame.position += new Vector3(hb.center.x - ib.center.x, hb.max.y + F.top - ib.max.y, hb.min.z + F.back - ib.min.z);
            frame.SetParent(socket, true);
            return frame.gameObject;
        }
        static GameObject FitEquip(string glb, Transform socket, string kind)
        {
            var a = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{glb}.glb"); if (a == null || socket == null) return null;
            var raw = (GameObject)Object.Instantiate(a); raw.name = glb + "Mesh";
            var b = LocalBounds(raw, out var verts);
            var frame = new GameObject(glb).transform; frame.SetParent(socket, false);
            var inner = new GameObject("fit").transform; inner.SetParent(frame, false);
            raw.transform.SetParent(inner, false);
            if (kind == "bat")
            {
                int ax = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : b.size.y >= b.size.z ? 1 : 2;
                float L = b.size[ax], lo = b.min[ax], hi = b.max[ax];
                float rad(bool atLo) { float s = 0; int n = 0; foreach (var v in verts) { float t = v[ax]; if (atLo ? t < lo + L * 0.08f : t > hi - L * 0.08f) { var c = v - b.center; c[ax] = 0; s += c.magnitude; n++; } } return n > 0 ? s / n : 0; }
                bool knobLo = rad(true) < rad(false); // 가는 쪽 = 손잡이
                var knob = b.center; knob[ax] = knobLo ? lo : hi;
                var axis = Vector3.zero; axis[ax] = knobLo ? 1 : -1;
                float k = 0.86f / L; // 웹 FIT.bat.fit
                raw.transform.localPosition = -knob;
                inner.localRotation = Quaternion.FromToRotation(axis, Vector3.up);
                inner.localScale = Vector3.one * k;
                frame.localPosition = BatPos; frame.localEulerAngles = BatEuler;
            }
            else if (kind == "glove")
            {
                float k = 0.29f / Mathf.Max(b.size.x, b.size.y, b.size.z); // 웹 FIT.glove.fit
                raw.transform.localPosition = -b.center;
                inner.localScale = new Vector3(-k, k, k); // 오른손용 모델 → 왼손 (거울)
                frame.localPosition = GlovePos; frame.localEulerAngles = GloveEuler;
            }
            else
            {
                float w = kind == "helmet" ? 0.2f : 0.19f; // 머리 폭 × 웹 FIT width
                float k = w / Mathf.Max(0.01f, b.size.x);
                var bottom = new Vector3(b.center.x, b.min.y, b.center.z);
                raw.transform.localPosition = -bottom; inner.localScale = Vector3.one * k;
                frame.localPosition = new Vector3(0, 0.075f, 0.005f);
            }
            return frame.gameObject;
        }

        [MenuItem("HomerunKing/Art/1. 선수 프리팹 만들기 (휴머노이드)")]
        public static GameObject BuildPlayerPrefab()
        {
            System.IO.Directory.CreateDirectory(Gen);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/player.glb");
            foreach (var old in Object.FindObjectsByType<Transform>().Where(t => t.parent == null && t.name == "Player").ToList()) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("Player");
            var body = (GameObject)Object.Instantiate(src, go.transform); body.name = "Body";
            { var smr0 = body.GetComponentInChildren<SkinnedMeshRenderer>(); float h0 = smr0.bounds.size.y; body.transform.localScale = Vector3.one * (BodyHeight / Mathf.Max(0.01f, h0)); } // 웹 BODY.height 1.85m
            var all = go.GetComponentsInChildren<Transform>(true);
            Transform find(string n) => all.FirstOrDefault(t => t.name == "mixamorig:" + n || t.name == n);
            var hd = new HumanDescription {
                human = Map.Where(m => find(m.bone) != null).Select(m => new HumanBone { humanName = m.human, boneName = find(m.bone).name, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
                skeleton = all.Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f, armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0, hasTranslationDoF = false,
            };
            var avatar = AvatarBuilder.BuildHumanAvatar(go, hd);
            avatar.name = "PlayerAvatar";
            Debug.Log($"[Art] 아바타 valid={avatar.isValid} human={avatar.isHuman} bones={hd.human.Length}");
            AssetDatabase.DeleteAsset($"{Gen}/PlayerAvatar.asset");
            AssetDatabase.CreateAsset(avatar, $"{Gen}/PlayerAvatar.asset");
            if (!go.TryGetComponent<Animator>(out var anim)) anim = go.AddComponent<Animator>();
            anim.avatar = avatar; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) { smr.updateWhenOffscreen = false; smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }

            // 장비 소켓: 오른손 배트, 왼손 글러브, 머리 헬멧/모자 (켜고 끄는 건 런타임 PlayerRig)
            Transform socket(Transform bone, string name, Vector3 pos, Vector3 euler)
            {
                var s = new GameObject(name).transform; s.SetParent(bone, false); s.localPosition = pos; s.localEulerAngles = euler; return s;
            }
            var rh = find("RightHand"); var lh = find("LeftHand"); var head = find("Head");
            // 소켓은 뼈 스케일을 상쇄한 월드 미터 단위 (몸을 키운 배율만큼 나눔)
            Transform sock(Transform bone, string n) { var t = socket(bone, n, Vector3.zero, Vector3.zero); t.localScale = Vector3.one / Mathf.Max(1e-4f, bone.lossyScale.x); return t; }
            FitEquip("bat", sock(rh, "BatSocket"), "bat");
            FitEquip("glove", sock(lh, "GloveSocket"), "glove");
            var hb = HeadBox(body);
            Debug.Log($"[Art] 머리 상자 {hb.center.ToString("0.000")} 크기 {hb.size.ToString("0.000")} · 머리뼈 {head.position.ToString("0.000")}");
            FitHeadItem("helmet", sock(head, "HelmetSocket"), hb);
            FitHeadItem("cap", sock(head, "CapSocket"), hb).SetActive(false);

            // 배트: 웹 FIT.bat 그대로 — T포즈에서 손잡이 끝 = 오른손 뼈 + knob, 배트 축 = dir (캐릭터 공간, 웹 x → 유니티 -x)
            //  (예전: 타격 준비 자세의 두 손을 잇는 선에 맞춤 → 그 자세에선 맞지만 스윙 때 손목이 돌면 배트가 땅을 향함)
            {
                var batF = rh.Find("BatSocket/bat");
                if (batF != null)
                {
                    batF.position = rh.position + new Vector3(0.085f, -0.03f, -0.13f);
                    batF.rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(0, 0.15f, 1).normalized);
                    BatPos = batF.localPosition; BatEuler = batF.localEulerAngles;
                    Debug.Log($"[Art] 배트 손잡이 {BatPos} 회전 {BatEuler}");
                }
            }
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            var rig = go.AddComponent<HomerunKing.View.PlayerRig>();
            rig.mask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Models}/player.mask.png");
            var r = go.GetComponentInChildren<SkinnedMeshRenderer>();
            Debug.Log($"[Art] 선수 높이 {r.bounds.size.y:0.00}m, 루트 스케일 {go.transform.lossyScale.x}");
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Gen}/Player.prefab");
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            return prefab;
        }
    

        [MenuItem("HomerunKing/Art/2. 선수 미리보기 캡처")]
        public static void Preview()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Gen}/Player.prefab");
            var go = (GameObject)Object.Instantiate(prefab); go.name = "PreviewPlayer";
            go.transform.position = new Vector3(500, 0, 500);
            var pr = go.GetComponent<HomerunKing.View.PlayerRig>();
            if (pr != null) { pr.SetRole(HomerunKing.View.Role.Batter); pr.SetUniform(HomerunKing.View.PlayerRig.Away(HomerunKing.View.PlayerRig.Hex("#14254a"), HomerunKing.View.PlayerRig.Hex("#d4213d"))); }
            var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/HomerunKing/Animations/Baseball_Idle.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip != null) { AnimationMode.StartAnimationMode(); AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, 0.3f); AnimationMode.EndSampling(); }
            var camGo = new GameObject("PreviewCam"); var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.22f, 0.26f); cam.fieldOfView = 30;
            var lightGo = new GameObject("PreviewLight"); var l = lightGo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.4f; lightGo.transform.rotation = Quaternion.Euler(40, 150, 0);
            System.IO.Directory.CreateDirectory("Captures");
            foreach (var (n, off) in new[] { ("front", new Vector3(0, 1.1f, 4.2f)), ("side", new Vector3(4.2f, 1.1f, 0)), ("hand", new Vector3(1.0f, 1.4f, 1.3f)) })
            {
                cam.transform.position = go.transform.position + off; cam.transform.LookAt(go.transform.position + new Vector3(0, n == "hand" ? 1.2f : 0.95f, 0));
                var rt = new RenderTexture(720, 720, 24); cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(720, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 720, 720), 0, 0); tex.Apply();
                System.IO.File.WriteAllBytes($"Captures/player_{n}.jpg", tex.EncodeToJPG(85));
                RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            Object.DestroyImmediate(go); Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo);
            Debug.Log("[Art] 미리보기 저장: Captures/player_*.jpg");
        }
    }
}
