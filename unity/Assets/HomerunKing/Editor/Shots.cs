// Shots.cs — 열린 씬을 여러 각도로 찍어 Captures/shot_*.jpg 로 (맵 점검용)
using UnityEditor;
using UnityEngine;

namespace HomerunKing.EditorTools
{
    public static class Shots
    {
        // 타자 방향 점검: 회전(+90/-90) × 거울(1/-1) 4가지를 타격 카메라에서
        [MenuItem("HomerunKing/Test/타자 자세 4가지 캡처")]
        public static void Batter()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/HomerunKing/Generated/Player.prefab");
            var clip = System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.OfType<AnimationClip>(AssetDatabase.LoadAllAssetsAtPath("Assets/HomerunKing/Animations/Baseball_Idle.fbx")), c => !c.name.StartsWith("__preview__"));
            var go = new GameObject("ShotCam"); var cam = go.AddComponent<Camera>(); cam.fieldOfView = 40; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.25f, 0.3f, 0.35f);
            var l = new GameObject("L").AddComponent<Light>(); l.type = LightType.Directional; l.transform.rotation = Quaternion.Euler(50, 30, 0);
            go.transform.position = new Vector3(-0.35f, 1.62f, -4.2f); go.transform.LookAt(new Vector3(0, 1.0f, 18f));
            var sheet = new Texture2D(1600, 400, TextureFormat.RGB24, false);
            (float ry, float sx)[] V = { (90, 1), (90, -1), (-90, 1), (-90, -1) };
            for (int i = 0; i < 4; i++)
            {
                var b = (GameObject)Object.Instantiate(prefab); b.transform.position = new Vector3(-0.95f, 0, 0.25f); b.transform.rotation = Quaternion.Euler(0, V[i].ry, 0); b.transform.localScale = new Vector3(V[i].sx, 1, 1);
                AnimationMode.StartAnimationMode(); AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(b, clip, 0.3f); AnimationMode.EndSampling();
                var rt = new RenderTexture(400, 400, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, 400, 400), i * 400, 0);
                RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt);
                AnimationMode.StopAnimationMode(); Object.DestroyImmediate(b);
            }
            sheet.Apply(); System.IO.File.WriteAllBytes("Captures/batter4.jpg", sheet.EncodeToJPG(80));
            Object.DestroyImmediate(sheet); Object.DestroyImmediate(go); Object.DestroyImmediate(l.gameObject);
            Debug.Log("[Shots] batter4: 회전90/거울1 · 90/-1 · -90/1 · -90/-1");
        }

        [MenuItem("HomerunKing/Test/모션 점검 켜기 (CPU 대 CPU + 끊김 로그)")]
        public static void AutoOn() { PlayerPrefs.SetInt("hk_autoplay", 1); PlayerPrefs.Save(); Debug.Log("[Motion] 다음 ▶ 부터 CPU 대 CPU 자동 경기 + 20초마다 끊김 로그"); }
        [MenuItem("HomerunKing/Test/메뉴 점검 (0 끔 · 1 매치업 · 2 경기 전환)")]
        public static void MenuTest() { int v = (PlayerPrefs.GetInt("hk_menutest", 0) + 1) % 3; PlayerPrefs.SetInt("hk_menutest", v); PlayerPrefs.Save(); Debug.Log($"[Menu] hk_menutest = {v}"); }
        [MenuItem("HomerunKing/Test/모션 점검 끄기")]
        public static void AutoOff() { PlayerPrefs.SetInt("hk_autoplay", 0); PlayerPrefs.Save(); Debug.Log("[Motion] 자동 경기 끔"); }

        [MenuItem("HomerunKing/Test/구장 여러 각도 캡처")]
        public static void Run()
        {
            var go = new GameObject("ShotCam"); var cam = go.AddComponent<Camera>(); cam.fieldOfView = 55; cam.farClipPlane = 1500; cam.clearFlags = CameraClearFlags.Skybox;
            var cd = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); cd.renderPostProcessing = true;
            (string n, Vector3 p, Vector3 look)[] S = {
                ("high_home", new Vector3(0, 28, -38), new Vector3(0, 0, 70)), ("cf_cam", new Vector3(-3, 9, 128), new Vector3(0, 1, 0)),
                ("1b_low", new Vector3(30, 1.6f, 8), new Vector3(-10, 0, 45)), ("infield", new Vector3(9, 2.2f, 12), new Vector3(-2, 0, 30)),
                ("lf_corner", new Vector3(-62, 6, 75), new Vector3(30, 2, 40)), ("grass_close", new Vector3(0, 1.4f, 40), new Vector3(0, 0, 55)) };
            System.IO.Directory.CreateDirectory("Captures");
            var sheet = new Texture2D(1200, 600, TextureFormat.RGB24, false);
            for (int i = 0; i < S.Length; i++)
            {
                go.transform.position = S[i].p; go.transform.LookAt(S[i].look);
                var rt = new RenderTexture(400, 300, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, 400, 300), (i % 3) * 400, (1 - i / 3) * 300);
                RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt);
            }
            sheet.Apply(); System.IO.File.WriteAllBytes("Captures/shots.jpg", sheet.EncodeToJPG(80));
            Object.DestroyImmediate(sheet); Object.DestroyImmediate(go);
            Debug.Log("[Shots] Captures/shots.jpg (위: 홈 높이·중견수 높이·1루 옆 / 아래: 3루 낮게·좌익 코너·홈 뒤)");
        }
    }
}
