// BatterProbe.cs — 타자 자세 점검 도구: 클립 한 프레임을 여러 배치(회전·거울)로 샘플해서
//  ① 수치(몸 방향·앞발·손 위치·배트 방향)를 콘솔에 찍고 ② 포수 뒤·투수 쪽·위·옆 4방향 캡처를 Captures/probe_*.jpg 로 남긴다.
//  사람 눈 대신 이 수치로 "우타자 = 왼발이 투수 쪽, 가슴이 홈플레이트 쪽, 손이 포수 쪽 어깨 뒤" 를 판정한다.
using System.Linq;
using HomerunKing.View;
using UnityEditor;
using UnityEngine;

namespace HomerunKing.EditorTools
{
    public static class BatterProbe
    {
        const string Gen = "Assets/HomerunKing/Generated", Anim = "Assets/HomerunKing/Animations";
        public static AnimationClip Clip(string n) => AssetDatabase.LoadAllAssetsAtPath($"{Anim}/{n}.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        // 배치 하나를 샘플해서 판정 문자열
        public static string Measure(GameObject b, bool mirrored)
        {
            var an = b.GetComponent<Animator>();
            Transform B(HumanBodyBones h) => an.GetBoneTransform(h);
            var lf = B(HumanBodyBones.LeftFoot).position; var rf = B(HumanBodyBones.RightFoot).position;
            var ls = B(HumanBodyBones.LeftUpperArm).position; var rs = B(HumanBodyBones.RightUpperArm).position;
            var hips = B(HumanBodyBones.Hips).position; var head = B(HumanBodyBones.Head).position;
            var lh = B(HumanBodyBones.LeftHand).position; var rh = B(HumanBodyBones.RightHand).position;
            // 거울이면 뼈 이름과 '보이는' 좌우가 반대
            Vector3 visR = mirrored ? ls : rs, visL = mirrored ? rs : ls, visLF = mirrored ? rf : lf, visRF = mirrored ? lf : rf;
            var facing = Vector3.Cross(visR - visL, Vector3.up); facing.y = 0; facing.Normalize();
            bool leftLead = visLF.z > visRF.z; // 투수(+z) 쪽 발
            var hands = (lh + rh) / 2;
            var batT = b.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "bat" && t.gameObject.activeInHierarchy);
            string bat = batT ? $"배트축 {(batT.up).ToString("0.00")} 손잡이 {(batT.position - hips).ToString("0.00")}" : "배트 없음";
            var helm = b.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "helmet" && t.gameObject.activeInHierarchy);
            string hel = "";
            if (helm)
            {
                var rs2 = helm.GetComponentsInChildren<Renderer>(); var bb = rs2[0].bounds; foreach (var r in rs2) bb.Encapsulate(r.bounds);
                var hd = B(HumanBodyBones.Head); var top = hd.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.EndsWith("HeadTop_End"));
                hel = $" 헬멧 중심-머리 {(bb.center - head).ToString("0.000")} 크기 {bb.size.ToString("0.000")} 정수리 {(top ? (top.position - head).ToString("0.000") : "-")}";
            }
            return $"몸방향 {facing.ToString("0.00")} 앞발 {(leftLead ? "왼발" : "오른발")} → {(leftLead ? "우타" : "좌타")} · 손-엉덩이 {(hands - hips).ToString("0.00")} · {bat}{hel}";
        }

        static void Sample(GameObject g, AnimationClip c, float t)
        {
            AnimationMode.StartAnimationMode(); AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(g, c, t); AnimationMode.EndSampling();
        }

        // 지정 배치로 타자를 세워 4방향 캡처를 한 장(1600x400)으로
        public static void Sheet(string file, AnimationClip clip, float t, float ry, float sx, Vector3 pos)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Gen}/Player.prefab");
            var b = (GameObject)Object.Instantiate(prefab); b.name = "ProbeBatter";
            b.transform.position = pos; b.transform.rotation = Quaternion.Euler(0, ry, 0); b.transform.localScale = new Vector3(sx, 1, 1);
            var rig = b.GetComponent<PlayerRig>(); if (rig) { rig.SetRole(Role.Batter); rig.SetUniform(PlayerRig.Away(PlayerRig.Hex("#14254a"), PlayerRig.Hex("#d4213d"))); }
            Sample(b, clip, t);
            Debug.Log($"[Probe] {file} ry={ry} sx={sx} t={t:0.00}: " + Measure(b, sx < 0));
            var camGo = new GameObject("ProbeCam"); var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 30; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.22f, 0.25f, 0.3f); cam.nearClipPlane = 0.05f;
            var lg = new GameObject("ProbeLight"); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.3f; lg.transform.rotation = Quaternion.Euler(45, 20, 0);
            var c = pos + Vector3.up * 1.0f; float side = pos.x < 0 ? 1 : -1; // 홈플레이트 쪽
            (Vector3 p, Vector3 look)[] V = { (new Vector3(0, 1.4f, -4.5f), c), (new Vector3(0, 1.6f, 8f), c), (c + new Vector3(0.01f, 4.5f, 0), c), (c + new Vector3(4.5f * side, 0.3f, 0), c), };
            // 아래 줄: 머리 근접(앞·옆·뒤·위) — 헬멧/모자 맞춤 점검
            var hd = b.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * 0.08f;
            var fwd = Vector3.Cross(Vector3.up, Vector3.Cross(Vector3.up, Vector3.right * side)) * -1; // 몸 앞 = 홈플레이트 쪽(±x)
            fwd = new Vector3(side, 0, 0);
            (Vector3 p, Vector3 look)[] Hd = { (hd + fwd * 0.9f, hd), (hd + new Vector3(0, 0, 0.9f), hd), (hd - fwd * 0.9f, hd), (hd + new Vector3(0, 0, -0.9f), hd) };
            var sheet = new Texture2D(1600, 800, TextureFormat.RGB24, false);
            for (int i = 0; i < 8; i++)
            {
                var v = i < 4 ? V[i] : Hd[i - 4];
                cam.fieldOfView = i < 4 ? 30 : 28;
                camGo.transform.position = v.p; camGo.transform.LookAt(v.look);
                var rt = new RenderTexture(400, 400, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, 400, 400), (i % 4) * 400, i < 4 ? 400 : 0);
                RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt);
            }
            sheet.Apply(); System.IO.Directory.CreateDirectory("Captures"); System.IO.File.WriteAllBytes($"Captures/{file}.jpg", sheet.EncodeToJPG(85));
            AnimationMode.StopAnimationMode();
            Object.DestroyImmediate(sheet); Object.DestroyImmediate(camGo); Object.DestroyImmediate(lg); Object.DestroyImmediate(b);
        }

        [MenuItem("HomerunKing/Test/타자 진단 (우타·좌타 수치 + 캡처)")]
        public static void Run()
        {
            var idle = Clip("Baseball_Idle");
            Sheet("probe_R", idle, 0.3f, BatterSetup.Yaw(1), BatterSetup.Scale(1), BatterSetup.Pos(1));
            Sheet("probe_L", idle, 0.3f, BatterSetup.Yaw(-1), BatterSetup.Scale(-1), BatterSetup.Pos(-1));
            Debug.Log("[Probe] 완료 — Captures/probe_R·probe_L.jpg (포수 뒤 · 투수 쪽 · 위 · 옆)");
        }

        // 달리기 클립: 원본 vs 다듬은 것 — 프레임 사이 뼈 회전 최대 튐(도) + 다듬은 클립 8장 옆모습
        [MenuItem("HomerunKing/Test/달리기 클립 비교")]
        public static void RunCompare()
        {
            var orig = Clip("Fast_Run"); var sm = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Gen}/Fast_Run_Smooth.anim");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Gen}/Player.prefab"); var b = (GameObject)Object.Instantiate(prefab); var an = b.GetComponent<Animator>();
            HumanBodyBones[] bones = { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.Spine };
            string Jump(AnimationClip c)
            {
                if (c == null) return "없음"; int n = 120; var prev = new Quaternion[bones.Length]; float worst = 0; string wb = ""; float hipY0 = 0, hipY1 = 0;
                AnimationMode.StartAnimationMode();
                for (int i = 0; i <= n; i++)
                {
                    AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(b, c, c.length * i / n); AnimationMode.EndSampling();
                    for (int k = 0; k < bones.Length; k++) { var q = an.GetBoneTransform(bones[k]).localRotation; if (i > 0) { float d = Quaternion.Angle(prev[k], q); if (d > worst) { worst = d; wb = bones[k] + $"@{c.length * i / n:0.00}s"; } } prev[k] = q; }
                    float hy = an.GetBoneTransform(HumanBodyBones.Hips).position.y; if (i == 0) hipY0 = hipY1 = hy; hipY0 = Mathf.Min(hipY0, hy); hipY1 = Mathf.Max(hipY1, hy);
                }
                AnimationMode.StopAnimationMode();
                return $"길이 {c.length:0.00}s · 1/120 간격 최대 뼈 회전 튐 {worst:0.0}° ({wb}) · 엉덩이 높이 {hipY0:0.00}~{hipY1:0.00}";
            }
            Debug.Log($"[Run] 원본: {Jump(orig)}\n[Run] 다듬음: {Jump(sm)}");
            Object.DestroyImmediate(b);
            if (sm != null) for (int i = 0; i < 2; i++) Sheet(i == 0 ? "run_orig" : "run_smooth", i == 0 ? orig : sm, (i == 0 ? orig : sm).length * 0.37f, 90, 1, Vector3.zero);
        }

        [MenuItem("HomerunKing/Test/타자 스윙 진단")]
        public static void Swing()
        {
            var hit = Clip("Baseball_Hit");
            foreach (var t in new[] { 0.95f, 1.05f, 1.12f, 1.2f, 1.35f })
                Sheet($"swing_{(int)(t * 100):000}", hit, t, BatterSetup.RightyYaw, BatterSetup.RightyScale, new Vector3(-0.95f, 0, 0.25f));
        }
    }
}
