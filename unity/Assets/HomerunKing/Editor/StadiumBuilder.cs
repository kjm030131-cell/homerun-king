// StadiumBuilder.cs — 잠실 구장을 웹 에셋으로 절차 생성: 구운 바닥 텍스처, 관중석, 펜스·광고판, 조명탑, 야간 하늘, 포스트프로세싱
using System.Collections.Generic;
using HomerunKing.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HomerunKing.EditorTools
{
    public static class StadiumBuilder
    {
        const string Art = "Assets/HomerunKing/Art";
        const string Gen = "Assets/HomerunKing/Generated";
        const float FOUL = (float)S.FOUL, WALLH = (float)S.WALL_H;

        static Texture2D Tex(string path, bool repeat, int max = 2048)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                bool dirty = false;
                if (imp.maxTextureSize != max) { imp.maxTextureSize = max; dirty = true; }
                var wm = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (imp.wrapMode != wm) { imp.wrapMode = wm; dirty = true; }
                if (imp.anisoLevel != 8) { imp.anisoLevel = 8; dirty = true; }
                if (imp.mipmapEnabled == false) { imp.mipmapEnabled = true; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        public static Material Mat(string name, Texture tex, Vector2 tiling, float smooth = 0.05f, Color? tint = null, Texture emis = null, Color? emisCol = null)
        {
            System.IO.Directory.CreateDirectory(Gen);
            var path = $"{Gen}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiling);
            m.SetColor("_BaseColor", tint ?? Color.white); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0);
            if (emis != null || emisCol != null)
            {
                m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetTexture("_EmissionMap", emis); m.SetColor("_EmissionColor", emisCol ?? Color.white);
            }
            EditorUtility.SetDirty(m);
            return m;
        }
        static GameObject Quad(string name, Transform parent, Rect r, float y, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad); g.name = name; g.transform.SetParent(parent);
            g.transform.position = new Vector3(r.center.x, y, r.center.y); g.transform.rotation = Quaternion.Euler(90, 0, 0);
            g.transform.localScale = new Vector3(r.width, r.height, 1);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            var mr = g.GetComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }
        static GameObject MeshObj(string name, Transform parent, Mesh mesh, Material m, bool shadows = true)
        {
            var g = new GameObject(name); g.transform.SetParent(parent);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return g;
        }
        static Mesh SaveMesh(Mesh m, string name)
        {
            var path = $"{Gen}/{name}.asset";
            AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path); return m;
        }
        // Unity 좌표 각도(φ: +x = 1루 쪽)에서 그라운드 경계 반지름 (sim 은 x 가 반대지만 대칭이라 같음)
        static float StandR(float phi) => (float)S.standR(phi);

        // 관중석: 경계선(standR)에서 바깥으로 올라가는 계단식 띠. 외야는 낮게, 내야는 높게
        static Mesh Stands(float a0, float a1, float rise, float depth, float tileU)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            int N = Mathf.CeilToInt(Mathf.Abs(a1 - a0) / (1f * Mathf.Deg2Rad));
            float u = 0; Vector3 prev = Vector3.zero;
            for (int i = 0; i <= N; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)N);
                float r0 = StandR(a) + (Mathf.Abs(a) <= FOUL ? 2.2f : 1.0f);
                var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                float h0 = Mathf.Abs(a) <= FOUL ? WALLH + 0.6f : (float)S.WALL_FOUL + 0.4f;
                var p0 = dir * r0 + Vector3.up * h0; var p1 = dir * (r0 + depth) + Vector3.up * (h0 + rise);
                if (i > 0) u += Vector3.Distance(p0, prev) / tileU; prev = p0;
                var g0 = dir * r0; var g1 = dir * (r0 + depth);
                v.Add(g0); v.Add(p0); v.Add(p1); v.Add(g1 + Vector3.up * (h0 + rise + 6));
                uv.Add(new Vector2(u, -0.15f)); uv.Add(new Vector2(u, 0)); uv.Add(new Vector2(u, 3)); uv.Add(new Vector2(u, 3.4f));
                if (i > 0) { int k = v.Count - 8; for (int j = 0; j < 3; j++) { int q0 = k + j, q1 = k + j + 1, q2 = k + 4 + j, q3 = k + 4 + j + 1; tri.AddRange(new[] { q0, q1, q2, q2, q1, q3 }); } }
            }
            var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
        // 하늘 배경: 안쪽을 보는 원통에 야경 띠 (스카이박스로 감싸면 늘어져서 도시가 바닥에 붙었음)
        static Mesh Backdrop(float R, float h, float y0)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); int N = 96;
            for (int i = 0; i <= N; i++) { float a = i / (float)N * Mathf.PI * 2; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * R; v.Add(d + Vector3.up * y0); v.Add(d + Vector3.up * (y0 + h)); uv.Add(new Vector2(i / (float)N * 2, 0)); uv.Add(new Vector2(i / (float)N * 2, 1)); if (i > 0) { int k = v.Count - 4; tri.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); } }
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        // 펜스(벽) 띠: 각 구간 반지름 r(φ), 높이 h
        static Mesh Wall(float a0, float a1, System.Func<float, float> R, float h, float tileU, float y0 = 0)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            int N = Mathf.CeilToInt(Mathf.Abs(a1 - a0) / (0.5f * Mathf.Deg2Rad));
            float u = 0; Vector3 prev = Vector3.zero;
            for (int i = 0; i <= N; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)N);
                var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * R(a);
                if (i > 0) u += Vector3.Distance(p, prev) / tileU; prev = p;
                v.Add(p + Vector3.up * y0); v.Add(p + Vector3.up * (y0 + h)); uv.Add(new Vector2(u, 0)); uv.Add(new Vector2(u, 1));
                if (i > 0) { int k = v.Count - 4; tri.AddRange(new[] { k + 2, k + 1, k, k + 3, k + 1, k + 2 }); }
            }
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        public static void Build(Transform root, bool night = true)
        {
            // ── 바닥: 전체 + 내야 고해상도 겹침 ──
            var full = Mat("FieldFull", Tex($"{Art}/Stadium/field_full.jpg", false, 4096), Vector2.one, 0.02f);
            var inf = Mat("FieldInfield", Tex($"{Art}/Stadium/field_infield.jpg", false, 4096), Vector2.one, 0.02f);
            Quad("Ground", root, Rect.MinMaxRect(-130, -25, 130, 235), 0, full).GetComponent<MeshRenderer>().receiveShadows = true;
            Quad("Infield", root, Rect.MinMaxRect(-32, -8, 32, 56), 0.003f, inf);

            // ── 펜스·파울 벽 ──
            var pad = Mat("WallPad", Tex($"{Art}/Stadium/wall_pad.jpg", true), Vector2.one, 0.15f, new Color(0.75f, 0.8f, 0.78f));
            MeshObj("OutfieldWall", root, SaveMesh(Wall(-FOUL - 0.004f, FOUL + 0.004f, a => (float)S.fenceR(a), WALLH, 7.8f), "WallMesh"), pad);
            var conc = Mat("Concrete", Tex($"{Art}/Stadium/concrete.jpg", true), new Vector2(1, 1), 0.1f, new Color(0.55f, 0.58f, 0.62f));
            MeshObj("FoulWallR", root, SaveMesh(Wall(FOUL, Mathf.PI * 0.999f, StandR, (float)S.WALL_FOUL, 4f), "FoulWallR"), pad);
            MeshObj("FoulWallL", root, SaveMesh(Wall(-Mathf.PI * 0.999f, -FOUL, StandR, (float)S.WALL_FOUL, 4f), "FoulWallL"), pad);
            // 광고판: 외야 펜스 위 LED 띠 (웹 광고 22장 중 11장 고정판)
            for (int i = 0; i < 11; i++)
            {
                float a0 = Mathf.Lerp(-FOUL, FOUL, i / 11f) + 0.004f, a1 = Mathf.Lerp(-FOUL, FOUL, (i + 1) / 11f) - 0.004f;
                var adTex = Tex($"{Art}/Ads/ad{i + 1:00}.jpg", false, 1024);
                var adM = Mat($"Ad{i + 1:00}", adTex, Vector2.one, 0.3f, Color.white, adTex, night ? new Color(0.9f, 0.9f, 0.9f) : new Color(0.25f, 0.25f, 0.25f));
                var mesh = Wall(a0, a1, a => (float)S.fenceR(a) + 0.05f, 1.1f, 1f, WALLH);
                var uvs = new List<Vector2>(); mesh.GetUVs(0, uvs); float umax = uvs[uvs.Count - 1].x; for (int k = 0; k < uvs.Count; k++) uvs[k] = new Vector2(uvs[k].x / umax, uvs[k].y); mesh.SetUVs(0, uvs);
                MeshObj($"Ad{i + 1:00}", root, SaveMesh(mesh, $"AdMesh{i + 1:00}"), adM, false);
            }

            // ── 관중석: 외야(낮고 얕게) / 내야(높고 깊게) — 홈·원정 응원석 색이 다른 텍스처 ──
            var cHome = Mat("CrowdHome", Tex($"{Art}/Stadium/crowd_home.jpg", true), Vector2.one, 0.05f, new Color(0.8f, 0.8f, 0.8f));
            var cAway = Mat("CrowdAway", Tex($"{Art}/Stadium/crowd_away.jpg", true), Vector2.one, 0.05f, new Color(0.8f, 0.8f, 0.8f));
            var cGen = Mat("CrowdGeneral", Tex($"{Art}/Stadium/crowd_general.jpg", true), Vector2.one, 0.05f, new Color(0.75f, 0.75f, 0.75f));
            float d = Mathf.Deg2Rad;
            MeshObj("StandsOutfield", root, SaveMesh(Stands(-FOUL - 4 * d, FOUL + 4 * d, 14, 26, 9), "StandsOF"), cGen);
            MeshObj("StandsHome1B", root, SaveMesh(Stands(FOUL - 1 * d, 174 * d, 22, 34, 9), "Stands1B"), cHome);   // 1루 쪽 = 홈 응원석
            MeshObj("StandsAway3B", root, SaveMesh(Stands(-174 * d, -FOUL + 1 * d, 22, 34, 9), "Stands3B"), cAway);
            MeshObj("StandsBack", root, SaveMesh(Stands(172 * d, 188 * d, 22, 34, 9), "StandsBack"), cGen);
            // 지붕 그림자 대신 관중석 위 차양 띠 (내야)
            var roof = Mat("Roof", null, Vector2.one, 0.2f, new Color(0.12f, 0.13f, 0.15f));
            foreach (var (n, a0, a1) in new[] { ("Roof1B", FOUL + 6 * d, 168 * d), ("Roof3B", -168 * d, -FOUL - 6 * d) })
                MeshObj(n, root, SaveMesh(Wall((float)a0, (float)a1, a => StandR(a) + 38f, 3f, 10f, 30f), n + "M"), roof);

            // ── 하늘 · 조명 ──
            var skyTex = Tex($"{Art}/Stadium/{(night ? "sky_night" : "sky_day")}.jpg", false, 4096);
            var sky = new Material(Shader.Find("Skybox/Procedural")); sky.SetFloat("_SunSize", 0); sky.SetFloat("_AtmosphereThickness", night ? 0.25f : 1f); sky.SetColor("_SkyTint", night ? new Color(0.12f, 0.14f, 0.22f) : new Color(0.5f, 0.6f, 0.8f)); sky.SetColor("_GroundColor", new Color(0.05f, 0.05f, 0.06f)); sky.SetFloat("_Exposure", night ? 0.35f : 1.2f);
            var bdM = new Material(Shader.Find("Universal Render Pipeline/Unlit")); bdM.SetFloat("_Cull", 0); bdM.SetTexture("_BaseMap", skyTex); bdM.SetColor("_BaseColor", night ? new Color(0.85f, 0.85f, 0.9f) : Color.white);
            AssetDatabase.DeleteAsset($"{Gen}/Backdrop.mat"); AssetDatabase.CreateAsset(bdM, $"{Gen}/Backdrop.mat");
            var bd = MeshObj("SkyBackdrop", root, SaveMesh(Backdrop(420, 150, -8), "BackdropMesh"), bdM, false); bd.GetComponent<MeshRenderer>().receiveShadows = false;
            AssetDatabase.DeleteAsset($"{Gen}/Sky.mat"); AssetDatabase.CreateAsset(sky, $"{Gen}/Sky.mat");
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            if (night)
            {
                RenderSettings.ambientSkyColor = new Color(0.32f, 0.36f, 0.45f); RenderSettings.ambientEquatorColor = new Color(0.26f, 0.27f, 0.28f); RenderSettings.ambientGroundColor = new Color(0.12f, 0.14f, 0.1f);
                RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.06f, 0.07f, 0.1f); RenderSettings.fogStartDistance = 260; RenderSettings.fogEndDistance = 1400;
            }
            else
            {
                RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.88f); RenderSettings.ambientEquatorColor = new Color(0.5f, 0.55f, 0.5f); RenderSettings.ambientGroundColor = new Color(0.25f, 0.3f, 0.2f);
                RenderSettings.fog = false;
            }
            // 주광(야간 = 조명탑 합성광): 그림자 담당 하나
            var key = new GameObject("KeyLight").AddComponent<Light>(); key.transform.SetParent(root);
            key.type = LightType.Directional; key.shadows = LightShadows.Soft; key.shadowStrength = night ? 0.75f : 0.9f;
            key.intensity = night ? 1.25f : 1.7f; key.color = night ? new Color(0.92f, 0.95f, 1f) : new Color(1f, 0.96f, 0.9f);
            key.transform.rotation = night ? Quaternion.Euler(62, 205, 0) : Quaternion.Euler(48, 150, 0);
            var fill = new GameObject("FillLight").AddComponent<Light>(); fill.transform.SetParent(root);
            fill.type = LightType.Directional; fill.shadows = LightShadows.None; fill.intensity = night ? 0.45f : 0.3f; fill.color = new Color(0.85f, 0.9f, 1f);
            fill.transform.rotation = Quaternion.Euler(55, 25, 0);
            // 조명탑 6개: 기둥 + 빛나는 패널 (블룸으로 번짐)
            var poleM = Mat("LightPole", null, Vector2.one, 0.4f, new Color(0.2f, 0.21f, 0.23f));
            var panelM = Mat("LightPanel", null, Vector2.one, 0.5f, Color.white, null, night ? new Color(9f, 9f, 8.5f) : new Color(0.5f, 0.5f, 0.5f));
            foreach (float deg in new[] { -128f, -72f, -24f, 24f, 72f, 128f })
            {
                float a = deg * d; float r = StandR(a) + (Mathf.Abs(a) <= FOUL ? 30f : 40f);
                var basePos = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * r;
                var tower = new GameObject($"LightTower{deg}").transform; tower.SetParent(root); tower.position = basePos;
                tower.rotation = Quaternion.LookRotation(new Vector3(-basePos.x, 0, 30 - basePos.z));
                var pole = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(pole.GetComponent<Collider>());
                pole.transform.SetParent(tower, false); pole.transform.localPosition = new Vector3(0, 24, 0); pole.transform.localScale = new Vector3(1.2f, 48, 1.2f); pole.GetComponent<Renderer>().sharedMaterial = poleM;
                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(panel.GetComponent<Collider>());
                panel.transform.SetParent(tower, false); panel.transform.localPosition = new Vector3(0, 50, 0.6f); panel.transform.localScale = new Vector3(12, 6, 0.4f); panel.transform.localRotation = Quaternion.Euler(-20, 0, 0);
                panel.GetComponent<Renderer>().sharedMaterial = panelM; panel.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // ── 포스트프로세싱: ACES 톤매핑 · 블룸 · 색 보정 · 비네팅 ──
            var volGo = new GameObject("PostProcess"); volGo.transform.SetParent(root);
            var vol = volGo.AddComponent<Volume>(); vol.isGlobal = true;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            var bl = prof.Add<Bloom>(true); bl.intensity.Override(night ? 0.9f : 0.35f); bl.threshold.Override(1.05f); bl.scatter.Override(0.72f);
            var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.Override(night ? 0.35f : 0.1f); ca.contrast.Override(12f); ca.saturation.Override(6f);
            var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.22f); vg.smoothness.Override(0.45f);
            var wb = prof.Add<WhiteBalance>(true); wb.temperature.Override(night ? -6f : 4f);
            AssetDatabase.DeleteAsset($"{Gen}/PostProfile.asset"); AssetDatabase.CreateAsset(prof, $"{Gen}/PostProfile.asset");
            foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
            vol.sharedProfile = prof;
            AssetDatabase.SaveAssets();
        }
    }
}
