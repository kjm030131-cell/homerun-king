// BallparkBuilder.cs — 잠실 볼파크: 웹 client/stadium/*.js 를 C# 으로 1:1 이식
//   layout.js(단면 규격) · field.js(그라운드·마운드·베이스) · fence.js(펜스·광고·파울벽·백네트·폴) · stands.js(1층·스위트·3층·지붕·외야석·백스크린·외벽)
//   structures.js(덕아웃·불펜·조명탑·깃발) · scoreboard.js(전광판) · crowd.js(관중 빌보드 2만 명) · env.js(광장·나무·주변 빌딩)
// 숫자는 웹과 같게 둔다(웹·Unity 가 같은 구장). 좌표: 웹은 +x = 3루 → MeshKit.P/W 가 x 를 뒤집어 Unity(+x = 1루)로.
// 같은 재질은 MeshKit 이 메시 하나로 합침 → 구조물 전체 드로우콜 약 70개.
using System;
using System.Collections.Generic;
using HomerunKing.Sim;
using HomerunKing.View;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static HomerunKing.EditorTools.MeshKit;

namespace HomerunKing.EditorTools
{
    public static class BallparkBuilder
    {
        const string Art = "Assets/HomerunKing/Art", Gen = "Assets/HomerunKing/Generated";
        const float DEG = Mathf.Deg2Rad, PI = Mathf.PI, S2 = 0.70710678f;
        static readonly float FOUL = (float)S.FOUL, WALL_H = (float)S.WALL_H, WALL_FOUL = (float)S.WALL_FOUL;
        static readonly float BEYE = 10 * DEG;
        const float UPPER_A0 = 56, ROOF_A0 = 104;

        // ═════════════ layout.js ═════════════
        static float fenceR(float phi) => (float)S.fenceR(phi);
        static float standR(float phi) => (float)S.standR(phi);
        static float Deg(float phi) => Mathf.Abs(phi) / DEG;
        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        const float DUG_T0 = 17, DUG_T1 = 37, DUG_WALL = 22.2f, DUG_DEPTH = 3.4f;
        static float Pa(float t, float d) => Mathf.Atan2((t + d) * S2, (t - d) * S2) / DEG;
        static readonly float DG0 = Pa(DUG_T1, DUG_WALL), DG1 = Pa(DUG_T0, DUG_WALL); // ≈ 76°, 98°
        static float DugK(float a) => Smooth(DG0 - 3, DG0 + 1, a) * (1 - Smooth(DG1 - 1, DG1 + 3, a));

        struct Lw { public float a, wallR, r0, y0, depth, rise, rT, yT; }
        static Lw LowerAt(float phi)
        {
            float a = Deg(phi), dk = DugK(a), wallR = standR(phi);
            float r0 = wallR + 1.0f + dk * (DUG_DEPTH + 0.4f);
            float y0 = Lerp(3.0f, 1.35f, Smooth(46, 56, a)) + dk * 0.75f;
            float depth = Lerp(15.5f, 21f, Smooth(55, 135, a)), rise = depth * 0.5f;
            return new Lw { a = a, wallR = wallR, r0 = r0, y0 = y0, depth = depth, rise = rise, rT = r0 + depth, yT = y0 + rise };
        }
        const int LOWER_ROWS = 24, UPPER_ROWS = 21, OF_ROWS = 18;
        struct Up { public Lw L; public float suiteR, suiteY0, suiteY1, r0, y0, depth, rise, rT, yT, fasciaY; }
        static Up UpperAt(float phi)
        {
            var L = LowerAt(phi);
            float r0 = L.rT - 4.5f, y0 = L.yT + 6.8f, depth = 18, rise = depth * 0.6f;
            return new Up { L = L, suiteR = L.rT + 3.0f, suiteY0 = L.yT, suiteY1 = L.yT + 3.6f, r0 = r0, y0 = y0, depth = depth, rise = rise, rT = r0 + depth, yT = y0 + rise, fasciaY = y0 - 1.7f };
        }
        struct Rf { public Up U; public float rBack, yBack, rFront, yFront; }
        static Rf RoofAt(float phi) { var U = UpperAt(phi); return new Rf { U = U, rBack = U.rT + 1.5f, yBack = U.yT + 5.5f, rFront = U.r0 + 1.0f, yFront = U.yT + 9.0f }; }
        struct Of { public float f, r0, y0, depth, rise, rT, yT; }
        static Of OutfieldAt(float phi) { float f = fenceR(phi), r0 = f + 1.2f, y0 = 3.1f, depth = 16.5f, rise = depth * 0.5f; return new Of { f = f, r0 = r0, y0 = y0, depth = depth, rise = rise, rT = r0 + depth, yT = y0 + rise }; }
        static Vector2 OuterAt(float phi) // (r, h)
        {
            float a = Deg(phi);
            if (a <= 45) { var O = OutfieldAt(phi); return new Vector2(O.rT + 1.2f, O.yT + 3.4f); }
            if (a >= UPPER_A0) { var U = UpperAt(phi); return new Vector2(U.rT + 1.0f, U.yT + 3.2f); }
            var L = LowerAt(phi); var O2 = OutfieldAt(Mathf.Sign(phi) * FOUL); float k = Smooth(45, UPPER_A0, a);
            return new Vector2(Mathf.Max(L.rT + 1.2f, O2.rT + 1.2f), Lerp(O2.yT + 3.4f, L.yT + 3.6f, k));
        }
        public static float SB_W = 62, SB_H = 19.4f, SB_Y = 25;
        static float SB_Z => fenceR(0) + 21;

        // ═════════════ 재질 ═════════════
        class Mats
        {
            public Material concrete, concreteDark, soffit, steel, steelDark, roof, trim, pad, padNavy, beye, yellow, pole, rail, facade, suite, downlight, lamp, lightStrip,
                glow, net, poleFin, dirt, chalk, dugIn, plaza, treeLeaf, treeTrunk, flags, screen, bpChalk;
            public Material[] ads = new Material[22]; public Material[] windows = new Material[3];
            public Material lowerSeat(float phi) { float a = Deg(phi); for (int i = 0; i < zoneFrom.Length; i++) if (a >= zoneFrom[i] && a <= zoneTo[i]) return zones[i]; return zones[3]; }
            public Material[] zones; public float[] zoneFrom = { 162, 138, 104, 46, 0 }, zoneTo = { 180, 162, 138, 104, 46 };
            public Material upperSeat, ofSeat;
        }
        static Material Lit(string name, Texture tex, Color col, float smooth = 0.1f, float metal = 0f, Texture emisTex = null, Color? emis = null, bool cullOff = false)
        {
            System.IO.Directory.CreateDirectory(Gen);
            var path = $"{Gen}/BP_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            m.SetTextureScale("_BaseMap", Vector2.one);
            if (emis != null) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; m.SetTexture("_EmissionMap", emisTex); m.SetColor("_EmissionColor", emis.Value); }
            else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
            m.SetFloat("_Cull", cullOff ? 0 : 2); m.doubleSidedGI = cullOff;
            EditorUtility.SetDirty(m); return m;
        }
        static Material Custom(string name, string shader, Texture tex, Color col, int queue = -1)
        {
            var path = $"{Gen}/BP_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogError($"[Ballpark] 셰이더 없음: {shader}"); sh = Shader.Find("Universal Render Pipeline/Unlit"); }
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } else m.shader = sh;
            if (tex != null) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (queue > 0) m.renderQueue = queue;
            EditorUtility.SetDirty(m); return m;
        }
        static Color H(string h, float k = 1f) { var c = ProcTex.Hex(h); return new Color(c.r * k, c.g * k, c.b * k, 1); }
        static Texture2D ArtTex(string rel) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{rel}");

        static Mats Materials(bool night)
        {
            var R = new System.Random(21);
            var M = new Mats();
            float nk = night ? 0.62f : 1f;
            var conc = ArtTex("Stadium/concrete.jpg");
            M.concrete = Lit("Concrete", conc, H("#a9adb5", nk), 0.08f);
            M.concreteDark = Lit("ConcreteDark", conc, H("#4a505c", nk), 0.06f);
            M.soffit = Lit("Soffit", null, H("#2a2f39", night ? 0.8f : 1), 0.1f);
            M.steel = Lit("Steel", null, H("#b9c0cc", nk), 0.6f, 0.65f);
            M.steelDark = Lit("SteelDark", null, H("#39414f", nk), 0.5f, 0.5f);
            M.roof = Lit("Roof", null, H("#d9dde4", night ? 0.5f : 1), 0.55f, 0.35f);
            M.trim = Lit("Trim", null, H("#1c2a4a", nk), 0.45f, 0.2f);
            M.pad = Lit("Pad", ArtTex("Stadium/wall_pad.jpg"), new Color(0.8f, 0.85f, 0.83f) * (night ? 0.85f : 1f), 0.15f);
            M.padNavy = Lit("PadNavy", null, H("#16264a", night ? 0.85f : 1), 0.2f);
            M.beye = Lit("BatterEye", null, H("#0c1611"), 0f);
            M.yellow = Lit("Yellow", null, H("#ffd23a"), 0.3f, 0, null, H("#ffd23a", 0.55f));
            M.pole = Lit("FoulPole", null, H("#ffd23a"), 0.5f, 0, null, H("#6a5400"));
            M.rail = Lit("Rail", null, H("#c9ced6", nk), 0.65f, 0.7f);
            M.chalk = Lit("Chalk", null, H("#f7f7f2"), 0.2f);
            M.bpChalk = M.chalk;
            M.dirt = Lit("MoundDirt", ArtTex("Stadium/mound.jpg"), new Color(0.85f, 0.78f, 0.74f), 0.02f);
            M.dugIn = Lit("DugoutIn", null, H("#141a26"), 0.1f);
            M.screen = Lit("ScoreScreen", null, H("#04060a"), 0.85f, 0, null, H("#04060a"));
            // 외벽 파사드: 세로 핀 + 층 띠(밤에 불)
            var fa = new Paint(256, 256, H("#7d8494"));
            for (int x = 0; x < 256; x += 32) { fa.Rect(x, 0, 12, 256, H("#a3aab8")); fa.Rect(x + 12, 0, 3, 256, new Color(0, 0, 0, 0.28f)); }
            for (int y = 36; y < 256; y += 86) fa.Rect(0, y, 256, 16, H("#2b3240"));
            fa.Noise(8, R);
            var faE = new Paint(256, 256, Color.black);
            for (int y = 36; y < 256; y += 86) faE.Rect(0, y + 3, 256, 10, H("#ffd9a0"));
            for (int x = 0; x < 256; x += 32) faE.Rect(x, 0, 12, 256, Color.black);
            M.facade = Lit("Facade", ProcTex.Save("facade", fa, true), Color.white * (night ? 0.75f : 1f), 0.12f, 0, ProcTex.Save("facade_e", faE, true), night ? Color.white * 0.9f : Color.black);
            // 스위트룸 유리(밤 = 안쪽 불빛)
            var su = new Paint(256, 64, H("#1a2230"));
            for (int x = 0; x < 256; x += 32) { bool on = R.NextDouble() < 0.8; su.Rect(x + 2, 6, 28, 64 - 14, on ? new Color(1f, (200 + (float)R.NextDouble() * 30) / 255f, (140 + (float)R.NextDouble() * 40) / 255f, 0.9f) : H("#2a3446")); su.Rect(x + 2, 64 * 0.62f, 28, 3, new Color(0, 0, 0, 0.4f)); }
            var suT = ProcTex.Save("suite", su, true);
            M.suite = Lit("Suite", suT, night ? Color.black : Color.white, 0.8f, 0, suT, night ? Color.white : Color.black);
            // 3층 밑면 다운라이트
            var dl = new Paint(128, 128, H("#20252e"));
            for (int y = 16; y < 128; y += 32) for (int x = 16; x < 128; x += 32) dl.Ellipse(x, y, 9, 9, H("#fff6dc"), false, 0.9f);
            M.downlight = Lit("Downlight", conc, H("#3a3f48"), 0.1f, 0, ProcTex.Save("downlight", dl, true), night ? Color.white * 1.3f : Color.black);
            M.lamp = Lit("Lamp", null, Color.black, 0.5f, 0, null, night ? new Color(7f, 6.7f, 6.0f) : new Color(0.62f, 0.65f, 0.7f), true);
            M.lightStrip = Lit("LightStrip", null, Color.black, 0.5f, 0, null, night ? new Color(2.4f, 2.25f, 2.0f) : new Color(0.7f, 0.72f, 0.76f), true);
            // 빛 번짐 · 그물 · 폴 날개
            var gl = new Paint(128, 128, Color.clear); gl.RadialAlpha(Color.white, 0, 1, 2.2f);
            M.glow = Custom("Glow", "HomerunKing/Additive", ProcTex.Save("glow", gl, false, true, true), night ? new Color(1f, 0.95f, 0.77f, 0.8f) : new Color(0, 0, 0, 0));
            var nt = new Paint(64, 64, Color.clear);
            for (int i = 0; i < 64; i += 8) { nt.RectOver(i, 0, 1, 64, Color.white); nt.RectOver(0, i, 64, 1, Color.white); }
            M.net = Custom("Net", "HomerunKing/AlphaUnlit", ProcTex.Save("net", nt, true, true, true, 8, TextureImporterCompression.Uncompressed), new Color(0.9f, 0.93f, 0.97f, 0.42f));
            M.poleFin = Custom("PoleFin", "HomerunKing/AlphaUnlit", Texture2D.whiteTexture, new Color(1f, 0.82f, 0.23f, 0.5f));
            // 좌석(구역 색 = 재질 색, 텍스처 = 등받이·통로·출입구)
            var lowT = SeatTex("seat_lower", LOWER_ROWS, 9.4f * 3, 9.4f, 10, 11);
            var upT = SeatTex("seat_upper", UPPER_ROWS, 9.4f * 1.15f, 9.4f * 1.15f, -9, -9);
            var ofT = SeatTex("seat_outfield", OF_ROWS, 9.4f, 9.4f, -9, -9);
            float sk = night ? 0.8f : 1f;
            string[] zc = { "#262c3f", "#2c5bb5", "#e2752a", "#b8323a", "#3a7f4a" };
            M.zones = new Material[zc.Length];
            for (int i = 0; i < zc.Length; i++) M.zones[i] = Lit("SeatZone" + i, lowT, Color.Lerp(Color.white, H(zc[i]), 0.85f) * sk, 0.35f);
            M.upperSeat = Lit("SeatUpper", upT, Color.Lerp(Color.white, H("#243464"), 0.85f) * sk, 0.35f);
            M.ofSeat = Lit("SeatOutfield", ofT, Color.Lerp(Color.white, H("#3a7f4a"), 0.85f) * sk, 0.35f);
            // 광고 22장: 1~11 펜스 고정, 12~22 LED
            for (int i = 0; i < 22; i++)
            {
                var t = ArtTex($"Ads/ad{i + 1:00}.jpg");
                M.ads[i] = Lit($"Ad{i + 1:00}", t, Color.white, 0.3f, 0, t, night ? (i < 11 ? new Color(0.8f, 0.8f, 0.8f) : new Color(1.25f, 1.25f, 1.25f)) : new Color(0.2f, 0.2f, 0.2f));
            }
            // 광장 · 나무 · 빌딩 창문
            var pz = new Paint(256, 256, H("#8a8f99"));
            for (int i = 0; i < 3000; i++) pz.Rect((float)R.NextDouble() * 256, (float)R.NextDouble() * 256, 2, 2, R.NextDouble() < 0.5 ? new Color(0, 0, 0, 0.06f) : new Color(1, 1, 1, 0.05f));
            for (int i = 0; i < 256; i += 32) { pz.Rect(i, 0, 1, 256, new Color(0, 0, 0, 0.12f)); pz.Rect(0, i, 256, 1, new Color(0, 0, 0, 0.12f)); }
            M.plaza = Lit("Plaza", ProcTex.Save("plaza", pz, true), night ? H("#2a2f3a") : H("#9aa0aa"), 0.05f);
            M.treeLeaf = Lit("TreeLeaf", null, H("#2f5a30", night ? 0.5f : 1), 0f);
            M.treeTrunk = Lit("TreeTrunk", null, H("#4a3626", night ? 0.5f : 1), 0f);
            float[] lit = { 0.42f, 0.55f, 0.3f }; int[] seeds = { 3, 11, 23 };
            for (int k = 0; k < 3; k++) { var wt = WindowTex($"windows{k}", seeds[k], lit[k]); M.windows[k] = Lit("Windows" + k, wt, night ? H("#20283a") : H("#c3c9d2"), 0.6f, 0, wt, night ? Color.white * 1.1f : Color.black); }
            // 깃발: 구단 10개 색 띠 아틀라스(위 70% 주색, 아래 30% 보조색)
            int nc = Clubs.CLUBS.Length;
            var fl = new Paint(64 * nc, 64, Color.white);
            for (int i = 0; i < nc; i++) { fl.Rect(i * 64, 0, 64, 64 * 0.7f, H(Clubs.CLUBS[i].c1)); fl.Rect(i * 64, 64 * 0.7f, 64, 64 * 0.3f, H(Clubs.CLUBS[i].c2)); }
            M.flags = Lit("Flags", ProcTex.Save("flags", fl, false), Color.white * (night ? 0.8f : 1f), 0.1f, 0, null, null, true);
            return M;
        }

        // 좌석 텍스처: 가로 = 호 길이(period m, 통로 간격 aisle m), 세로 = 행(rows). 행 칸 아래 60% = 발판(좌석), 위 40% = 챔판(그늘)
        // 웹 materials.js 의 좌석 셰이더(통로 계단·출입구)를 텍스처로 굽는다
        static Texture2D SeatTex(string name, int rows, float period, float aisle, int vom0, int vom1)
        {
            int W = Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(period * 36)); W = Mathf.Clamp(W, 256, 1024); int Hh = rows * 32;
            var p = new Paint(W, Hh, Color.white);
            var baseC = H("#d9dbe0"); var aisleC = new Color(0.30f, 0.31f, 0.33f);
            for (int y = 0; y < Hh; y++)
            {
                float v = 1 - (y + 0.5f) / Hh, vr = v * rows; int j = Mathf.FloorToInt(vr); float f = vr - j;
                for (int x = 0; x < W; x++)
                {
                    float arc = (x + 0.5f) / W * period;
                    int ai = Mathf.FloorToInt(arc / aisle + 0.5f); float da = Mathf.Abs(arc - ai * aisle);
                    Color c;
                    if (f >= 0.6f) c = baseC * 0.42f; // 챔판(앞줄 그늘)
                    else
                    {
                        float sfr = arc / 0.56f; sfr -= Mathf.Floor(sfr);
                        c = baseC;
                        if (f > 0.34f) c *= 1.06f;                 // 등받이(밝게)
                        else if (f < 0.08f) c *= 0.7f;              // 앞 모서리
                        if (sfr < 0.09f) c *= 0.55f;                // 좌석 사이
                        if (f > 0.34f && f < 0.4f) c *= 0.8f;       // 등받이 아래 그늘
                    }
                    if (da < 0.6f) c = aisleC * (f > 0.5f ? 1f : 0.8f);
                    if (vom0 >= 0 && ai % 3 == 0 && da < 1.6f && j >= vom0 && j <= vom1) c = new Color(0.015f, 0.015f, 0.018f);
                    c.a = 1; p.px[y * W + x] = c;
                }
            }
            return ProcTex.Save(name, p, true);
        }
        static Texture2D WindowTex(string name, int seed, float lit)
        {
            var R = new System.Random(seed); var p = new Paint(256, 256, H("#121824"));
            float cw = 16, ch = 16;
            for (int r = 0; r < 16; r++)
            {
                p.Rect(0, r * ch + ch - 3, 256, 3, new Color(0, 0, 0, 0.35f));
                for (int c = 0; c < 16; c += 2)
                {
                    bool on = R.NextDouble() < lit, warm = R.NextDouble() < 0.8; float a = 0.55f + (float)R.NextDouble() * 0.4f;
                    p.Rect(c * cw + 2, r * ch + 3, cw * 2 - 4, ch - 7, on ? (warm ? new Color(1f, 0.84f, 0.59f, a) : new Color(0.78f, 0.88f, 1f, a)) : new Color(0.18f, 0.23f, 0.31f, 0.9f));
                }
            }
            return ProcTex.Save(name, p, true);
        }

        // ═════════════ 공용 ═════════════
        static Func<float, float, float, Vector2> UVm(Func<float, float> h, float tile = 4f) => (arc, t, phi) => new Vector2(arc / tile, t * h(phi) / tile);
        static float StepRow(float t, int rows, bool forR) { int j = Mathf.RoundToInt(t * rows * 2); return forR ? Mathf.Floor((j + 1) / 2f) : Mathf.Floor(j / 2f); }

        // 계단식 관중석: 행마다 발판(위 향함) + 챔판(홈 쪽 향함), 정점 공유 없음 → 각진 계단 그대로
        delegate float PF(float phi);
        static void StepStand(MeshKit K, Func<float, Material> matAt, float[] phis, PF r0, PF depth, PF y0, PF rise, int rows, float period)
        {
            float arc = 0;
            for (int i = 0; i < phis.Length - 1; i++)
            {
                float pa = phis[i], pb = phis[i + 1], pm = (pa + pb) / 2;
                float arcB = arc + Mathf.Abs(pb - pa) * r0(pm);
                float ua = arc / period, ub = arcB / period;
                var m = matAt(pm);
                var inward = -P(pm, 1, 0);
                for (int j = 0; j < rows; j++)
                {
                    float raJ = r0(pa) + depth(pa) * j / rows, raJ1 = r0(pa) + depth(pa) * (j + 1) / rows, yaJ = y0(pa) + rise(pa) * j / rows, yaJ1 = y0(pa) + rise(pa) * (j + 1) / rows;
                    float rbJ = r0(pb) + depth(pb) * j / rows, rbJ1 = r0(pb) + depth(pb) * (j + 1) / rows, ybJ = y0(pb) + rise(pb) * j / rows, ybJ1 = y0(pb) + rise(pb) * (j + 1) / rows;
                    float v0 = j / (float)rows, vm = (j + 0.6f) / rows, v1 = (j + 1f) / rows;
                    // 발판: (r_j → r_j+1) at y_j
                    K.Quad(m, P(pa, raJ, yaJ), P(pb, rbJ, ybJ), P(pa, raJ1, yaJ), P(pb, rbJ1, ybJ), Vector3.up, new Vector2(ua, v0), new Vector2(ub, v0), new Vector2(ua, vm), new Vector2(ub, vm));
                    // 챔판: at r_j+1, y_j → y_j+1
                    K.Quad(m, P(pa, raJ1, yaJ), P(pb, rbJ1, ybJ), P(pa, raJ1, yaJ1), P(pb, rbJ1, ybJ1), inward, new Vector2(ua, vm), new Vector2(ub, vm), new Vector2(ua, v1), new Vector2(ub, v1));
                }
                arc = arcB;
            }
        }

        // 좌석 위치(관중 배치): 통로·출입구 피해서 0.56m 간격. flag 1=응원석 2=3층 4=외야 8=3루 쪽
        struct Seat { public Vector3 p; public int f; }
        static void SeatsFor(List<Seat> outS, float[] phis, PF r0, PF depth, PF y0, PF rise, int rows, float aisle, int vom0, int vom1, Func<float, int> flagFn)
        {
            var arcs = new float[phis.Length];
            for (int i = 1; i < phis.Length; i++) arcs[i] = arcs[i - 1] + Mathf.Abs(phis[i] - phis[i - 1]) * r0((phis[i] + phis[i - 1]) / 2);
            float a0 = phis[0], a1 = phis[phis.Length - 1], s = Mathf.Sign(a1 - a0);
            float ArcAt(float phi)
            {
                int lo = 0, hi = phis.Length - 1;
                while (hi - lo > 1) { int mid = (lo + hi) >> 1; if ((phi - phis[mid]) * s >= 0) lo = mid; else hi = mid; }
                float k = (phi - phis[lo]) / ((phis[hi] - phis[lo]) == 0 ? 1 : (phis[hi] - phis[lo]));
                return arcs[lo] + (arcs[hi] - arcs[lo]) * Mathf.Clamp01(k);
            }
            for (int j = 0; j < rows; j++)
            {
                float phi = a0; int guard = 0;
                while ((a1 - phi) * s > 0 && guard++ < 4000)
                {
                    float r = r0(phi) + depth(phi) * (j + 0.62f) / rows;
                    float arc = ArcAt(phi); int ai = Mathf.FloorToInt(arc / aisle + 0.5f); float da = Mathf.Abs(arc - ai * aisle);
                    bool inVom = vom0 >= 0 && ai % 3 == 0 && da < 1.7f && j >= vom0 - 1 && j <= vom1;
                    if (da > 0.75f && !inVom) outS.Add(new Seat { p = P(phi, r, y0(phi) + rise(phi) * j / rows), f = flagFn(phi) });
                    phi += s * 0.56f / r;
                }
            }
        }

        // 광고판 띠: from→to 구간을 panelW 길이로 나눠 슬롯 순서대로 (글자가 그라운드에서 똑바로 읽히게 u 는 phi 가 줄어드는 쪽으로 증가)
        static int Panels(MeshKit K, Mats M, float from, float to, PF rFn, PF y0, float h, float panelW, int slot0, bool led, float gap = 0.0015f)
        {
            float len = Mathf.Abs(to - from) * rFn((from + to) / 2);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / panelW));
            for (int k = 0; k < n; k++)
            {
                float pa = Lerp(from, to, k / (float)n), pb = Lerp(from, to, (k + 1f) / n);
                float lo = Mathf.Min(pa, pb) + gap, hi = Mathf.Max(pa, pb) - gap;
                int slot = slot0 + k; var mat = M.ads[led ? 11 + (slot % 11) : (slot % 11)];
                K.Ribbon(mat, Arc(lo, hi, 6), (p, t) => rFn(p), (p, t) => y0(p) + t * h, 1, (arc, t, p) => new Vector2((hi - p) / (hi - lo), t), true, false);
            }
            return n;
        }

        // ═════════════ 조립 ═════════════
        public static void Build(Transform root, bool night = true)
        {
            var M = Materials(night);
            var K = new MeshKit();
            var seats = new List<Seat>();
            var ground = new GameObject("Ground").transform; ground.SetParent(root, false);
            var structs = new GameObject("Structures").transform; structs.SetParent(root, false);

            BuildField(K, M); K.Flush(ground, "BP_Field");
            BuildFence(K, M, structs);
            BuildStands(K, M, seats);
            BuildDugouts(K, M, structs);
            BuildBullpens(K, M);
            BuildLights(K, M);
            BuildFlags(K, M);
            BuildScoreboard(K, M, structs);
            K.Flush(structs, "BP_Struct");
            var env = new GameObject("Environment").transform; env.SetParent(root, false);
            BuildEnv(K, M); K.Flush(env, "BP_Env");
            BuildCrowd(root, seats, night);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Ballpark] 구장 완성 — 좌석 {seats.Count}개");
        }

        // ── field.js: 그라운드(관중석 경계 안쪽만) · 마운드 · 베이스 · 홈플레이트 ──
        static void BuildField(MeshKit K, Mats M)
        {
            // 그라운드: 영역 마스크 + 실제 크기 반복 텍스처 (Field.shader) — 예전 구운 텍스처 한 장(6cm/픽셀)은 흐리고 고르지 않았음
            var full = FieldMaterial();
            Vector2 UVf(Vector3 p) => new Vector2((p.x + 130f) / 260f, (p.z + 25f) / 260f); // bake_field.py 가 구운 영역
            int N = 360; var c0 = Vector3.zero;
            for (int i = 0; i < N; i++)
            {
                float pa = -PI + i * 2 * PI / N, pb = -PI + (i + 1) * 2 * PI / N;
                float ra = Mathf.Abs(pa) <= FOUL ? fenceR(pa) + 2.3f : standR(pa) + 1.1f, rb = Mathf.Abs(pb) <= FOUL ? fenceR(pb) + 2.3f : standR(pb) + 1.1f;
                var A = P(pa, ra, 0); var B = P(pb, rb, 0);
                K.Tri(full, c0, A, B, Vector3.up, UVf(c0), UVf(A), UVf(B));
            }
            ChalkLines(K, M);
            // 마운드(높이 25cm) — 선수 발 높이(Ground.Y)와 같은 단면
            var prof = new List<Vector2>(Ground.MoundProfile); prof.Reverse();
            K.Lathe(M.dirt, new Vector3(0, Ground.MoundBaseY, Ground.MoundZ), prof.ToArray(), 40, 0.5f);
            K.Box(M.chalk, new Vector3(0, 0.27f, Ground.MoundZ), new Vector3(0.61f, 0.04f, 0.15f), Quaternion.identity);
            // 베이스(윗면 살짝 좁게 = 웹 bag)
            float Hb = (float)S.H;
            foreach (var bp in new[] { new Vector3(Hb, 0.05f, Hb), new Vector3(0, 0.05f, 2 * Hb), new Vector3(-Hb, 0.05f, Hb) })
                K.Box(M.chalk, bp, new Vector3(0.381f, 0.1f, 0.381f), Quaternion.Euler(0, 45, 0));
            // 홈플레이트(오각형, 뾰족한 쪽이 포수)
            var hp = new[] { new Vector3(-0.216f, 0.022f, 0.216f), new Vector3(0.216f, 0.022f, 0.216f), new Vector3(0.216f, 0.022f, 0f), new Vector3(0f, 0.022f, -0.216f), new Vector3(-0.216f, 0.022f, 0f) };
            var hc = new Vector3(0, 0.022f, 0.05f);
            for (int i = 0; i < 5; i++)
            {
                var a = hp[i]; var b = hp[(i + 1) % 5];
                K.Tri(M.chalk, hc, a, b, Vector3.up, Vector2.zero, Vector2.zero, Vector2.zero);
                var out_ = Vector3.Cross(b - a, Vector3.up).normalized; if (Vector3.Dot(out_, (a + b) / 2 - hc) < 0) out_ = -out_;
                K.Quad(M.chalk, new Vector3(a.x, 0, a.z), new Vector3(b.x, 0, b.z), a, b, out_, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        static Material FieldMaterial()
        {
            const string path = "Assets/HomerunKing/Generated/FieldGround.mat"; AssetDatabase.DeleteAsset(path);
            var m = new Material(Shader.Find("HomerunKing/Field"));
            m.SetTexture("_Mask", FieldMask.Bake());
            m.SetTexture("_Grass", FieldMask.Tiled("Assets/HomerunKing/Art/Stadium/grass.jpg"));
            m.SetTexture("_Dirt", FieldMask.Tiled("Assets/HomerunKing/Art/Stadium/dirt_infield.jpg"));
            m.SetTexture("_Track", FieldMask.Tiled("Assets/HomerunKing/Art/Stadium/warning_track.jpg"));
            m.SetTexture("_Outside", FieldMask.Tiled("Assets/HomerunKing/Art/Stadium/concrete.jpg"));
            AssetDatabase.CreateAsset(m, path); return m;
        }
        // 석회 라인: 얇은 메시 (텍스처에 구우면 흐리고 계단짐). 폭 7.6cm(3인치)
        static void ChalkLines(MeshKit K, Mats M)
        {
            const float W = 0.076f, Y = 0.008f;
            void Seg(Vector3 p, Vector3 q)
            {
                var dir = q - p; dir.y = 0; var n = Vector3.Cross(Vector3.up, dir.normalized) * (W / 2); p.y = q.y = Y;
                K.Quad(M.chalk, p - n, p + n, q - n, q + n, Vector3.up, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            }
            void Box(float xa, float xb, float za, float zb, bool top = true, bool bottom = true)
            {
                float h = W / 2;
                Seg(new Vector3(xa, 0, za - h), new Vector3(xa, 0, zb + h)); Seg(new Vector3(xb, 0, za - h), new Vector3(xb, 0, zb + h));
                if (bottom) Seg(new Vector3(xa, 0, za), new Vector3(xb, 0, za)); if (top) Seg(new Vector3(xa, 0, zb), new Vector3(xb, 0, zb));
            }
            // 파울 라인: 타자석 모서리에서 펜스까지
            float L = (float)S.fenceR(FOUL) + 0.5f, r0 = 1.115f * Mathf.Sqrt(2);
            foreach (var sx in new[] { 1f, -1f }) { var d = new Vector3(sx, 0, 1).normalized; Seg(d * r0, d * L); }
            // 타자석 2개 · 포수석
            foreach (var sx in new[] { 1f, -1f }) { float xa = sx * 0.366f, xb = sx * 1.586f; Box(Mathf.Min(xa, xb), Mathf.Max(xa, xb), -0.715f, 1.115f); }
            Seg(new Vector3(-0.545f, 0, -0.715f), new Vector3(-0.545f, 0, -3.155f)); Seg(new Vector3(0.545f, 0, -0.715f), new Vector3(0.545f, 0, -3.155f));
            Seg(new Vector3(-0.545f - W / 2, 0, -3.155f), new Vector3(0.545f + W / 2, 0, -3.155f));
            // 1루 주자 주로(3피트 라인, 홈~1루 뒤쪽 절반) — 파울 쪽 0.914m
            { var d = new Vector3(1, 0, 1).normalized; var side = new Vector3(1, 0, -1).normalized * 0.914f; float hb = (float)S.H * Mathf.Sqrt(2); Seg(d * hb * 0.5f + side, d * hb + side); Seg(d * hb * 0.5f, d * hb * 0.5f + side); }
            // 코치 박스(1·3루 옆)
            foreach (var sx in new[] { 1f, -1f }) { float H = (float)S.H; var c = new Vector3(sx * (H + 4.6f), 0, H - 3.2f); Box(c.x - 0.6f * Mathf.Abs(sx), c.x + 0.6f * Mathf.Abs(sx), c.z - 3.05f, c.z, true, false); }
            // 대기 타석 원(지름 1.5m)
            foreach (var sx in new[] { 1f, -1f })
            {
                var c = new Vector3(sx * 11.5f, Y, -5.5f); int n = 28;
                for (int i = 0; i < n; i++) { float a0 = i * 2 * PI / n, a1 = (i + 1) * 2 * PI / n; Seg(c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 0.76f, c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 0.76f); }
            }
        }

        // ── fence.js ──
        static void BuildFence(MeshKit K, Mats M, Transform labels)
        {
            var fp = Arc(-FOUL, FOUL, 180);
            K.Ribbon(M.pad, fp, (p, t) => fenceR(p), (p, t) => t * (WALL_H - 0.12f), 1, (arc, t, p) => new Vector2(arc / 8f, t));
            K.Ribbon(M.yellow, fp, (p, t) => fenceR(p) - 0.02f, (p, t) => WALL_H - 0.12f + t * 0.14f, 1, null, true, false);
            K.Ribbon(M.steelDark, fp, (p, t) => fenceR(p) + t * 0.4f, (p, t) => WALL_H + 0.02f, 1);
            // 펜스 고정 광고(ad01~11), 백스크린 앞 ±10° 비움
            int nL = Panels(K, M, FOUL - 0.004f, BEYE + 0.002f, p => fenceR(p) - 0.03f, p => 0.62f, 1.62f, 8.1f, 0, false);
            Panels(K, M, -BEYE - 0.002f, -FOUL + 0.004f, p => fenceR(p) - 0.03f, p => 0.62f, 1.62f, 8.1f, nL, false);
            // 거리 표시
            foreach (float d in new[] { 43f, 22.5f, 0f, -22.5f, -43f })
            {
                float phi = d * DEG, r = fenceR(phi) - 0.07f, y = d == 0 ? 1.45f : 2.05f;
                Label(labels, "Dist" + d, Mathf.RoundToInt(fenceR(phi)).ToString(), P(phi, r, y), P(phi, 1, 0), 0.95f, Color.white, H("#1b4d3a"));
            }
            // 파울 지역 벽 + LED (덕아웃 앞 비움)
            for (int s = -1; s <= 1; s += 2)
            {
                var segs = new[] { new Vector2(FOUL + 0.004f, (DG0 - 0.3f) * DEG), new Vector2((DG1 + 0.3f) * DEG, PI) };
                for (int si = 0; si < 2; si++)
                {
                    float a = segs[si].x, b = segs[si].y;
                    var phis = Arc(s * a, s * b, Mathf.Max(8, Mathf.RoundToInt((b - a) / DEG * 1.4f)));
                    K.Ribbon(M.padNavy, phis, (p, t) => standR(p), (p, t) => t * WALL_FOUL, 1);
                    K.Ribbon(M.trim, phis, (p, t) => standR(p) + t * 0.35f, (p, t) => WALL_FOUL + 0.01f, 1);
                    Panels(K, M, s * (a + 0.004f), s * (b - 0.003f), p => standR(p) - 0.03f, p => 0.28f, 0.82f, 4.1f, (s > 0 ? 0 : 5) + si * 3, true, 0f);
                }
            }
            // 백네트 + 내야 보호망
            for (int s = -1; s <= 1; s += 2)
            {
                float a0 = (DG1 + 1) * DEG;
                Func<float, float> hN = p => Lerp(8.5f, 3.6f, Smooth(165 * DEG, a0, Mathf.Abs(p)));
                K.Ribbon(M.net, Arc(s * PI, s * a0, 44), (p, t) => standR(p) + 0.12f, (p, t) => WALL_FOUL + t * hN(p), 1, (arc, t, p) => new Vector2(arc / 1.4f, t * hN(p) / 1.4f), false, false);
                foreach (var p in Arc(s * PI, s * a0, 6)) { float hh = hN(p) + WALL_FOUL; K.Cylinder(M.steelDark, P(p, standR(p) + 0.2f, 0), 0.06f, 0.06f, hh, 6, false); }
                K.Ribbon(M.steelDark, Arc(s * PI, s * a0, 30), (p, t) => standR(p) + 0.12f, (p, t) => WALL_FOUL + hN(p) - 0.03f + t * 0.06f, 1, null, true, false);
            }
            // 폴대(26m) + 그물 날개
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 100 * Mathf.Sin(FOUL), z = 100 * Mathf.Cos(FOUL);
                K.Cylinder(M.pole, W(x + s * 0.18f, 0, z + 0.18f), 0.24f, 0.17f, 26f, 12);
                K.Box(M.pole, W(x + s * 0.18f, 26.1f, z + 0.18f), new Vector3(0.6f, 0.25f, 0.6f), Quaternion.identity);
                var fc = W(x + s * 0.6f, 15f, z - 0.2f); var rot = Quaternion.Euler(0, -s * 45f, 0);
                var ux = rot * Vector3.right * 0.375f; var uy = Vector3.up * 10f;
                K.Quad(M.poleFin, fc - ux - uy, fc + ux - uy, fc - ux + uy, fc + ux + uy, rot * Vector3.forward, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            }
        }

        // ── stands.js ──
        static void BuildStands(MeshKit K, Mats M, List<Seat> seats)
        {
            const float AISLE = 9.4f;
            for (int s = -1; s <= 1; s += 2)
            {
                // ═ 1층 ═
                var phis = Arc(s * (FOUL + 0.012f), s * PI, 240);
                StepStand(K, M.lowerSeat, phis, p => LowerAt(p).r0, p => LowerAt(p).depth, p => LowerAt(p).y0, p => LowerAt(p).rise, LOWER_ROWS, AISLE * 3);
                SeatsFor(seats, phis, p => LowerAt(p).r0, p => LowerAt(p).depth, p => LowerAt(p).y0, p => LowerAt(p).rise, LOWER_ROWS, AISLE, 10, 12, p => { float a = Deg(p); return (a > 104 && a < 138 ? 1 : 0) | (p > 0 ? 8 : 0); });
                var fr = Arc(s * (FOUL + 0.012f), s * PI, 120);
                K.Ribbon(M.concreteDark, fr, (p, t) => LowerAt(p).wallR + 0.01f, (p, t) => Lerp(WALL_FOUL, LowerAt(p).y0, t), 1, UVm(p => LowerAt(p).y0 - WALL_FOUL));
                K.Ribbon(M.concrete, fr, (p, t) => Lerp(LowerAt(p).wallR, LowerAt(p).r0, t), (p, t) => LowerAt(p).y0, 1, UVm(p => LowerAt(p).r0 - LowerAt(p).wallR));
                K.Ribbon(M.rail, fr, (p, t) => LowerAt(p).wallR + 0.06f, (p, t) => LowerAt(p).y0 + 0.95f + t * 0.07f, 1, null, true, false);
                var back = Arc(s * (FOUL + 0.012f), s * UPPER_A0 * DEG, 12);
                K.Ribbon(M.concreteDark, back, (p, t) => LowerAt(p).rT, (p, t) => t * (LowerAt(p).yT + 3.6f), 1, UVm(p => LowerAt(p).yT + 3.6f));
                var up = Arc(s * UPPER_A0 * DEG, s * PI, 144);
                K.Ribbon(M.concrete, up, (p, t) => Lerp(LowerAt(p).rT, UpperAt(p).suiteR, t), (p, t) => LowerAt(p).yT, 1, UVm(p => 3f));
                K.Ribbon(M.suite, up, (p, t) => UpperAt(p).suiteR, (p, t) => Lerp(UpperAt(p).suiteY0, UpperAt(p).suiteY1, t), 1, (arc, t, p) => new Vector2(arc / 8f, t), true, false);
                K.Ribbon(M.downlight, up, (p, t) => Lerp(UpperAt(p).suiteR, UpperAt(p).r0, t), (p, t) => Lerp(UpperAt(p).suiteY1, UpperAt(p).fasciaY, t), 1,
                    (arc, t, p) => new Vector2(arc / 6f, t * (UpperAt(p).suiteR - UpperAt(p).r0) / 6f));
                { float p = s * (FOUL + 0.012f); var L = LowerAt(p);
                  K.Cap(M.concreteDark, p, new[] { new Vector2(L.wallR, 0), new Vector2(L.wallR, L.y0), new Vector2(L.r0, L.y0), new Vector2(L.rT, L.yT), new Vector2(L.rT, L.yT + 3.6f), new Vector2(L.rT + 0.6f, L.yT + 3.6f), new Vector2(L.rT + 0.6f, 0) }); }

                // ═ 3층(오버행) ═
                var uph = Arc(s * UPPER_A0 * DEG, s * PI, 180);
                StepStand(K, p => M.upperSeat, uph, p => UpperAt(p).r0, p => UpperAt(p).depth, p => UpperAt(p).y0, p => UpperAt(p).rise, UPPER_ROWS, AISLE * 1.15f);
                SeatsFor(seats, uph, p => UpperAt(p).r0, p => UpperAt(p).depth, p => UpperAt(p).y0, p => UpperAt(p).rise, UPPER_ROWS, AISLE * 1.15f, -9, -9, p => 2 | (p > 0 ? 8 : 0));
                var ufr = Arc(s * UPPER_A0 * DEG, s * PI, 96);
                K.Ribbon(M.trim, ufr, (p, t) => UpperAt(p).r0 - 0.12f, (p, t) => Lerp(UpperAt(p).fasciaY, UpperAt(p).y0 + 1.0f, t), 1);
                Panels(K, M, s * (UPPER_A0 * DEG + 0.003f), s * (PI - 0.002f), p => UpperAt(p).r0 - 0.2f, p => UpperAt(p).fasciaY + 0.2f, 1.25f, 6.2f, s > 0 ? 2 : 7, true, 0f);
                K.Ribbon(M.concreteDark, ufr, (p, t) => UpperAt(p).rT, (p, t) => Lerp(UpperAt(p).yT, UpperAt(p).yT + 3.2f, t), 1, UVm(p => 3.2f));
                K.Ribbon(M.trim, ufr, (p, t) => Lerp(UpperAt(p).rT, UpperAt(p).rT + 1.0f, t), (p, t) => UpperAt(p).yT + 3.2f, 1);
                { float p = s * UPPER_A0 * DEG; var U = UpperAt(p); var L = U.L;
                  K.Cap(M.concreteDark, p, new[] { new Vector2(L.rT + 1.2f, 0), new Vector2(L.rT + 1.2f, L.yT), new Vector2(U.r0, U.fasciaY), new Vector2(U.r0, U.y0 + 1.0f), new Vector2(U.rT, U.yT + 3.2f), new Vector2(U.rT + 1.0f, U.yT + 3.2f), new Vector2(U.rT + 1.0f, 0) }); }

                // ═ 지붕(홈 뒤 캔틸레버) ═
                var rph = Arc(s * ROOF_A0 * DEG, s * PI, 40);
                K.Ribbon(M.roof, rph, (p, t) => { var R = RoofAt(p); return Lerp(R.rFront, R.rBack, t); }, (p, t) => { var R = RoofAt(p); return Lerp(R.yFront, R.yBack, t); }, 2);
                K.Ribbon(M.trim, rph, (p, t) => RoofAt(p).rFront - 0.05f, (p, t) => RoofAt(p).yFront - 2.0f + t * 2.3f, 1);
                K.Ribbon(M.lightStrip, rph, (p, t) => RoofAt(p).rFront + 0.25f, (p, t) => RoofAt(p).yFront - 2.25f + t * 0.25f, 1, null, true, false);
                foreach (var p in Arc(s * (ROOF_A0 + 2) * DEG, s * 178 * DEG, 18))
                {
                    var R = RoofAt(p);
                    var a = P(p, R.rFront, R.yFront); var b = P(p, R.rBack, R.yBack); var dir = b - a;
                    var rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    K.Box(M.steel, (a + b) / 2 + rot * new Vector3(0, -0.7f, 0), new Vector3(0.45f, 1.1f, dir.magnitude), rot);
                    K.Cylinder(M.steel, P(p, R.rBack - 0.3f, 0), 0.55f, 0.4f, R.yBack, 8);
                }

                // ═ 외야석 ═
                var oph = Arc(s * BEYE, s * FOUL, 108);
                StepStand(K, p => M.ofSeat, oph, p => OutfieldAt(p).r0, p => OutfieldAt(p).depth, p => OutfieldAt(p).y0, p => OutfieldAt(p).rise, OF_ROWS, AISLE);
                SeatsFor(seats, oph, p => OutfieldAt(p).r0, p => OutfieldAt(p).depth, p => OutfieldAt(p).y0, p => OutfieldAt(p).rise, OF_ROWS, AISLE, -9, -9, p => 4 | (p > 0 ? 8 : 0));
                { float p = s * FOUL; var O = OutfieldAt(p);
                  K.Cap(M.concreteDark, p, new[] { new Vector2(O.f, 0), new Vector2(O.r0, 0), new Vector2(O.r0, O.y0), new Vector2(O.rT, O.yT), new Vector2(O.rT, O.yT + 3.4f), new Vector2(O.rT + 1.2f, O.yT + 3.4f), new Vector2(O.rT + 1.2f, 0) }); }
            }
            var all = Arc(-FOUL, FOUL, 90);
            K.Ribbon(M.concreteDark, all, (p, t) => OutfieldAt(p).r0, (p, t) => t * OutfieldAt(p).y0, 1, UVm(p => 3.1f));
            K.Ribbon(M.concreteDark, all, (p, t) => OutfieldAt(p).rT, (p, t) => Lerp(OutfieldAt(p).yT, OutfieldAt(p).yT + 3.4f, t), 1, UVm(p => 3.4f));
            K.Ribbon(M.trim, all, (p, t) => OutfieldAt(p).rT + t * 1.2f, (p, t) => OutfieldAt(p).yT + 3.4f, 1);
            var be = Arc(-BEYE, BEYE, 16);
            K.Ribbon(M.beye, be, (p, t) => OutfieldAt(p).r0 + t * OutfieldAt(p).depth, (p, t) => OutfieldAt(p).y0 + t * OutfieldAt(p).rise, 1);
            K.Ribbon(M.trim, be, (p, t) => OutfieldAt(p).r0 + 0.05f, (p, t) => OutfieldAt(p).y0 - 0.25f + t * 0.25f, 1);
            // ═ 외벽 파사드 ═
            Func<float, float, float, Vector2> fUV = (arc, t, p) => new Vector2(arc / 16f, t * OuterAt(p).y / 16f);
            K.Ribbon(M.facade, Arc(-FOUL, FOUL, 90), (p, t) => OuterAt(p).x, (p, t) => t * OuterAt(p).y, 1, fUV);
            for (int s = -1; s <= 1; s += 2)
            {
                K.Ribbon(M.facade, Arc(s * FOUL, s * UPPER_A0 * DEG, 10), (p, t) => OuterAt(p).x, (p, t) => t * OuterAt(p).y, 1, fUV);
                K.Ribbon(M.facade, Arc(s * UPPER_A0 * DEG, s * PI, 60), (p, t) => OuterAt(p).x, (p, t) => t * OuterAt(p).y, 1, fUV);
                K.Ribbon(M.trim, Arc(s * FOUL, s * UPPER_A0 * DEG, 10), (p, t) => Lerp(LowerAt(p).rT, OuterAt(p).x, t), (p, t) => Mathf.Min(OuterAt(p).y, LowerAt(p).yT + 3.6f), 1);
            }
        }

        // ── structures.js: 덕아웃 ──
        static void BuildDugouts(MeshKit K, Mats M, Transform labels)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float t = (DUG_T0 + DUG_T1) / 2, len = DUG_T1 - DUG_T0 - 0.6f, D = DUG_DEPTH;
                float ux = s * S2, uz = S2, ox = s * S2, oz = -S2;
                float cx = ux * t + ox * DUG_WALL, cz = uz * t + oz * DUG_WALL;
                var c = W(cx, 0, cz);
                var rot = Quaternion.Euler(0, -Mathf.Atan2(-ox, -oz) * Mathf.Rad2Deg, 0); // 로컬 +z = 그라운드 쪽
                Vector3 L(float x, float y, float z) => c + rot * new Vector3(-x, y, z);
                var club = Lit("DugoutClub" + (s > 0 ? "H" : "A"), null, H(s > 0 ? "#16244a" : "#5a1820"), 0.4f);
                var helmet = Lit("Helmet" + (s > 0 ? "H" : "A"), null, H(s > 0 ? "#1c2f66" : "#a12a33"), 0.6f);
                void Bx(Material m, float w, float h, float d, float x, float y, float z) => K.Box(m, L(x, y, z), new Vector3(w, h, d), rot, 2f);
                Bx(M.dugIn, len, 2.4f, 0.3f, 0, 0.35f, -D - 0.25f);
                Bx(M.concrete, len, 0.12f, D + 0.6f, 0, -0.85f, -D / 2);
                Bx(club, len - 1.5f, 0.12f, 0.55f, 0, -0.42f, -D + 0.45f);
                Bx(M.dugIn, len - 1.5f, 0.45f, 0.1f, 0, -0.62f, -D + 0.2f);
                Bx(M.dugIn, 0.3f, 2.4f, D + 0.6f, -len / 2, 0.35f, -D / 2); Bx(M.dugIn, 0.3f, 2.4f, D + 0.6f, len / 2, 0.35f, -D / 2);
                Bx(M.rail, len, 0.08f, 0.08f, 0, 0.98f, 0.42f);
                Bx(club, len, 0.25f, 0.35f, 0, -0.05f, 0.15f);
                Bx(club, len, 0.12f, D, 0, 1.38f, -D / 2 + 0.2f);
                for (int i = -6; i <= 6; i++) Bx(M.rail, 0.06f, 1.0f, 0.06f, i * (len / 13), 0.5f, 0.42f);
                for (int i = 0; i < 9; i++) Bx(helmet, 0.25f, 0.32f, 0.25f, -len / 2 + 2 + i * 1.9f, 1.0f, -D - 0.02f);
                var Lw0 = LowerAt(Mathf.Atan2(cx, cz));
                Label(labels, s > 0 ? "DugoutHome" : "DugoutAway", s > 0 ? "HOME" : "VISITOR", L(0, (WALL_FOUL + Lw0.y0) / 2 + 0.05f, 0.04f), rot * Vector3.back, 0.42f, H("#ffd23a"), H("#0b0f18"));
            }
        }

        // ── 불펜(파울 지역, 라인 따라 52~72m) ──
        static void BuildBullpens(MeshKit K, Mats M)
        {
            var bpProf = new[] { new Vector2(1.9f, 0), new Vector2(1.5f, 0.06f), new Vector2(0.6f, 0.22f), new Vector2(0, 0.22f) };
            var plateProf = new[] { new Vector2(1.4f, 0), new Vector2(0, 0) };
            for (int s = -1; s <= 1; s += 2)
            {
                float ux = s * S2, uz = S2, nx = s * S2, nz = -S2;
                float ry = -Mathf.Atan2(ux, uz) * Mathf.Rad2Deg;
                foreach (float d in new[] { 9.5f, 13f })
                {
                    Vector3 At(float t) => W(ux * t + nx * d, 0, uz * t + nz * d);
                    var mp = At(72); var pp = At(72 - 18.44f);
                    K.Lathe(M.dirt, mp + Vector3.up * 0.01f, bpProf, 20, 0.5f);
                    K.Lathe(M.dirt, pp + Vector3.up * 0.012f, plateProf, 20, 0.5f);
                    K.Box(M.chalk, mp + Vector3.up * 0.24f, new Vector3(0.6f, 0.04f, 0.15f), Quaternion.Euler(0, ry, 0));
                    K.Box(M.chalk, pp + Vector3.up * 0.03f, new Vector3(0.43f, 0.03f, 0.43f), Quaternion.Euler(0, ry + 45, 0));
                }
                var bc = W(ux * 62 + nx * 20.6f, 0, uz * 62 + nz * 20.6f); float bry = ry - 90;
                K.Box(M.steelDark, bc + Vector3.up * 0.22f, new Vector3(12, 0.45f, 0.5f), Quaternion.Euler(0, bry, 0));
                K.Box(M.steelDark, bc + W(nx * -0.3f, 2.2f, nz * -0.3f), new Vector3(12.4f, 0.1f, 1.6f), Quaternion.Euler(0, bry, 0));
                foreach (int k in new[] { -6, 6 }) K.Box(M.steelDark, bc + W(ux * k, 1.1f, uz * k), new Vector3(0.1f, 2.2f, 0.1f), Quaternion.identity);
            }
        }

        // ── 조명탑: 외야 2 + 1·3루 2 마스트 + 홈 뒤 지붕 앞 램프 뱅크 4 ──
        static void BuildLights(MeshKit K, Mats M)
        {
            var target = new Vector3(0, -30, 50);
            void Bank(Vector3 pos, float w, float h, int nx, int ny)
            {
                var rot = Quaternion.LookRotation((target - pos).normalized, Vector3.up);
                K.Box(M.steelDark, pos + rot * new Vector3(0, 0, -0.35f), new Vector3(w + 0.6f, h + 0.6f, 0.8f), rot, 4f, false);
                float cw = w / nx, ch = h / ny;
                for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
                    {
                        var cc = pos + rot * new Vector3(-w / 2 + (i + 0.5f) * cw, -h / 2 + (j + 0.5f) * ch, 0.08f);
                        var hx = rot * Vector3.right * (cw * 0.4f); var hy = rot * Vector3.up * (ch * 0.36f);
                        K.Quad(M.lamp, cc - hx - hy, cc + hx - hy, cc - hx + hy, cc + hx + hy, rot * Vector3.forward, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
                    }
                // 빛 번짐(가산) — 그라운드 쪽에서 보이는 판
                var gc = pos + rot * new Vector3(0, 0, 1.5f); var gx = rot * Vector3.right * (w * 1.2f); var gy = rot * Vector3.up * (h * 1.6f);
                K.Quad(M.glow, gc - gx - gy, gc + gx - gy, gc - gx + gy, gc + gx + gy, rot * Vector3.forward, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                { float p = s * 27 * DEG; var O = OutfieldAt(p); var b = P(p, O.rT + 7, 0); Mast(b, 58); }
                { float p = s * 63 * DEG; var U = UpperAt(p); var b = P(p, U.rT + 6, 0); Mast(b, 62); }
            }
            void Mast(Vector3 b, float Hm)
            {
                K.Cylinder(M.steel, b, 1.6f, 0.7f, Hm, 10);
                K.Cylinder(M.steel, b + Vector3.up * (Hm - 5), 2.2f, 2.2f, 0.3f, 10);
                Bank(b + Vector3.up * Hm, 17, 8, 7, 4);
            }
            foreach (float d in new[] { 128f, 158f })
                for (int s = -1; s <= 1; s += 2) { float p = s * d * DEG; var R = RoofAt(p); Bank(P(p, R.rFront + 1.2f, R.yFront + 2.2f), 13, 3.6f, 8, 2); }
        }

        // ── 외야 뒷벽 위 구단 깃발 10개 ──
        static void BuildFlags(MeshKit K, Mats M)
        {
            int n = Clubs.CLUBS.Length, half = Mathf.Max(1, n / 2);
            for (int i = 0; i < n; i++)
            {
                int side = i < half ? 1 : -1, k = i % half;
                float p = side * (14 + k * 7.2f) * DEG; var O = OutfieldAt(p);
                float r = O.rT + 0.6f, y = O.yT + 3.4f;
                var b = P(p, r, y);
                K.Cylinder(M.rail, b, 0.08f, 0.06f, 7, 6, false);
                var rot = Quaternion.Euler(0, -(p + PI / 2) * Mathf.Rad2Deg, 0);
                Vector3 F(float lx, float ly) => b + Vector3.up * 6.1f + rot * new Vector3(-lx, ly, 0);
                float u0 = i / (float)n, u1 = (i + 1f) / n;
                K.Quad(M.flags, F(0, -0.8f), F(2.6f, -0.8f), F(0, 0.8f), F(2.6f, 0.8f), rot * Vector3.forward, new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u0, 1), new Vector2(u1, 1), true);
            }
        }

        // ── scoreboard.js: 중앙 전광판 + 크라운 간판 + 좌우 LED ──
        static void BuildScoreboard(MeshKit K, Mats M, Transform parent)
        {
            float z = SB_Z, w = SB_W, h = SB_H, y = SB_Y;
            K.Box(M.steelDark, new Vector3(0, y, z + 1.4f), new Vector3(w + 3.2f, h + 3.2f, 2.6f), Quaternion.identity);
            K.Box(M.steelDark, new Vector3(0, y + h / 2 + 1.9f, z + 1.4f), new Vector3(w + 4.4f, 0.6f, 3.2f), Quaternion.identity);
            K.Box(M.steelDark, new Vector3(0, y - h / 2 - 1.9f, z + 1.4f), new Vector3(w + 4.4f, 0.6f, 3.2f), Quaternion.identity);
            foreach (float sx in new[] { -1f, 1f }) K.Box(M.steelDark, new Vector3(sx * w * 0.34f, (y - h / 2) / 2, z + 1.6f), new Vector3(2.4f, y - h / 2, 2.4f), Quaternion.identity);
            K.Box(M.steelDark, new Vector3(0, y + h / 2 + 4.6f, z + 0.8f), new Vector3(46, 4.4f, 1.2f), Quaternion.identity);
            foreach (float sx in new[] { -1f, 1f }) K.Box(M.steelDark, new Vector3(sx * (w / 2 + 10.5f), y - 2.5f, z + 1.2f), new Vector3(15.2f, 9.2f, 1.4f), Quaternion.identity);
            // 화면(어두운 LED 바탕) — 글자는 ScoreboardView 가 실행 시 그림
            K.Quad(M.screen, new Vector3(-w / 2, y - h / 2, z), new Vector3(w / 2, y - h / 2, z), new Vector3(-w / 2, y + h / 2, z), new Vector3(w / 2, y + h / 2, z), Vector3.back, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            var sb = new GameObject("Scoreboard").transform; sb.SetParent(parent, false); sb.position = new Vector3(0, y, z - 0.03f);
            var sv = sb.gameObject.AddComponent<ScoreboardView>(); sv.width = w; sv.height = h;
            Label(parent, "Crown", "JAMSIL BASEBALL STADIUM", new Vector3(0, y + h / 2 + 4.6f, z + 0.15f), Vector3.forward, 3.0f, H("#ffd23a"), H("#0b0f18"));
            // 좌우 보조 화면 = LED 광고 (ad15, ad20)
            foreach (var (sx, slot) in new[] { (-1f, 3), (1f, 8) })
            {
                var cc = new Vector3(sx * (w / 2 + 10.5f), y - 2.5f, z + 0.45f); var m = M.ads[11 + slot];
                K.Quad(m, cc + new Vector3(-7, -4, 0), cc + new Vector3(7, -4, 0), cc + new Vector3(-7, 4, 0), cc + new Vector3(7, 4, 0), Vector3.back, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1));
            }
        }

        // ── env.js: 광장 · 나무 · 주변 아파트·빌딩 ──
        static void BuildEnv(MeshKit K, Mats M)
        {
            var R = new System.Random(5);
            float Rn() => (float)R.NextDouble();
            // 광장(경기장 밖 바닥)
            for (int i = 0; i < 48; i++)
            {
                float a0 = i * 2 * PI / 48, a1 = (i + 1) * 2 * PI / 48; var c = new Vector3(0, -0.35f, 0);
                var A = c + new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)) * 2600; var B = c + new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1)) * 2600;
                K.Tri(M.plaza, c, A, B, Vector3.up, Vector2.zero, new Vector2(A.x, A.z) / 6f, new Vector2(B.x, B.z) / 6f);
            }
            // 나무 180그루
            for (int i = 0; i < 180; i++)
            {
                float a = i / 180f * 2 * PI + Rn() * 0.02f, r = 190 + Rn() * 60, s = 0.8f + Rn() * 0.6f;
                var b = W(Mathf.Sin(a) * r, -0.3f, Mathf.Cos(a) * r + 30);
                K.Cylinder(M.treeTrunk, b, 0.45f * s, 0.35f * s, 4 * s, 5, false);
                K.Cylinder(M.treeLeaf, b + Vector3.up * 3.5f * s, 3.2f * s, 0.02f, 9 * s, 7, false);
            }
            // 아파트 단지 + 먼 빌딩
            float[][] complexes = { new[] { 420f, -300, 0.3f }, new[] { 700f, -120, -0.2f }, new[] { 180f, -620, 0.1f }, new[] { -260f, -700, 0.2f }, new[] { -700f, -420, -0.4f }, new[] { 650f, 380, 0.5f }, new[] { 950f, -600, 0.15f }, new[] { -1100f, -900, 0.3f }, new[] { 300f, -1100, 0f } };
            void Bld(float x, float z, float w, float hgt, float d, float ry, int gi) => K.Box(M.windows[gi], W(x, hgt / 2 - 0.4f, z), new Vector3(w, hgt, d), Quaternion.Euler(0, -ry * Mathf.Rad2Deg, 0), 40f, false, 46f, true);
            foreach (var cx in complexes)
                for (int i = 0; i < 5; i++) for (int j = 0; j < 3; j++)
                    {
                        float lx = (i - 2) * 70, lz = (j - 1) * 80, rot = cx[2];
                        float x = cx[0] + lx * Mathf.Cos(rot) - lz * Mathf.Sin(rot), z = cx[1] + lx * Mathf.Sin(rot) + lz * Mathf.Cos(rot);
                        if (Mathf.Sqrt(x * x + (z - 40) * (z - 40)) < 330) continue;
                        Bld(x, z, 48 + Rn() * 18, 70 + Rn() * 40, 15, rot, (i + j) % 3);
                    }
            // 롯데월드타워 (잠실의 상징): 홈에서 보면 중견수 오른쪽 너머. 실제 555m · 약 2.4km → 안개 안쪽 1.4km 에 같은 겉보기 크기로
            //  위로 갈수록 가늘어지는 8각 몸통(창문 불빛) 마디 6개 + 꼭대기 빛나는 등불 + 첨탑
            {
                var tb = new Vector3(330f, -0.4f, 1350f); float Ht = 330f, y = 0;
                float[] seg = { 0.2f, 0.2f, 0.18f, 0.16f, 0.14f, 0.12f }; float r0 = 30f;
                foreach (var f in seg) { float h = Ht * f, r1 = Mathf.Lerp(30f, 9f, (y + h) / Ht); K.Cylinder(M.windows[1], tb + Vector3.up * y, r0, r1, h, 8, false); y += h; r0 = r1; }
                K.Cylinder(M.glow, tb + Vector3.up * (y - 6), r0 * 1.02f, r0 * 0.7f, 22, 8, false);   // 등불(밤에 빛남)
                K.Cylinder(M.windows[2], tb + Vector3.up * (y + 16), r0 * 0.7f, 1.2f, 34, 8, false);  // 첨탑
                // 주변 높은 빌딩 몇 채 (타워 쪽 스카이라인)
                for (int i = 0; i < 9; i++) { float ox = (Rn() - 0.5f) * 520, oz = Rn() * 220 - 60; Bld(-(tb.x + ox), tb.z + oz, 40 + Rn() * 30, 90 + Rn() * 90, 30, Rn(), i % 3); }
            }
            for (int i = 0; i < 110; i++) { float a = Rn() * 2 * PI, r = 900 + Rn() * 900; Bld(Mathf.Cos(a) * r, Mathf.Sin(a) * r + 40, 30 + Rn() * 40, 30 + Rn() * Rn() * 120, 25 + Rn() * 20, Rn() * 3, i % 3); }
        }

        // ── crowd.js: 관중 빌보드(1명 = 사각형 1장, 12개 각도 구역으로 나눠 화면 밖 구역 컬링) ──
        static void BuildCrowd(Transform root, List<Seat> seats, bool night)
        {
            var atlas = ProcTex.Existing("crowd_atlas") ?? ProcTex.Save("crowd_atlas", CrowdAtlas(), false, false, true, 4, TextureImporterCompression.Uncompressed);
            var mat = Custom("Crowd", "HomerunKing/Crowd", atlas, Color.white);
            mat.SetColor("_Light", night ? new Color(0.66f, 0.64f, 0.62f) : new Color(1f, 0.98f, 0.95f));
            var R = new System.Random(77); float Rn() => (float)R.NextDouble();
            const int SECT = 12; var buckets = new List<int>[SECT]; for (int i = 0; i < SECT; i++) buckets[i] = new List<int>();
            for (int i = 0; i < seats.Count; i++)
            {
                int f = seats[i].f; float occ = (f & 1) != 0 ? 0.96f : (f & 4) != 0 ? 0.7f : (f & 2) != 0 ? 0.74f : 0.84f;
                if (Rn() > occ) continue;
                float ang = Mathf.Atan2(seats[i].p.x, seats[i].p.z);
                buckets[Mathf.Clamp(Mathf.FloorToInt((ang + PI) / (2 * PI) * SECT), 0, SECT - 1)].Add(i);
            }
            string[] shirtsH = { "#e8e1d3", "#f4f4f4", "#7c8aa8", "#202330", "#e2486a", "#3a5fa8", "#d6c9a5", "#556b4f", "#ffffff", "#9a2b33" };
            Color home = H("#1d2f63"), away = H("#c2323b");
            var go = new GameObject("Crowd").transform; go.SetParent(root, false);
            int total = 0;
            for (int si = 0; si < SECT; si++)
            {
                var ids = buckets[si]; if (ids.Count == 0) continue;
                var v = new List<Vector3>(); var uv0 = new List<Vector4>(); var uv1 = new List<Vector4>(); var uv2 = new List<Vector4>(); var col = new List<Color>(); var tri = new List<int>();
                foreach (int i in ids)
                {
                    var st = seats[i]; int f = st.f; var a = st.p + Vector3.up * 0.3f;
                    var c = H(shirtsH[R.Next(shirtsH.Length)]);
                    if ((f & 6) == 0 && Rn() < ((f & 1) != 0 ? 0.7f : 0.4f)) c = (f & 8) != 0 ? home : away;
                    c *= 0.75f + Rn() * 0.3f; c.a = 1;
                    float rnd = Rn(), cheer = (f & 1) != 0 ? 1 : 0, cell = R.Next(4), sc = 0.9f + Rn() * 0.18f;
                    float skin = new[] { 0.62f, 0.5f, 0.42f, 0.3f }[R.Next(4)], shade = 0.82f + Rn() * 0.26f;
                    int k = v.Count;
                    for (int q = 0; q < 4; q++)
                    {
                        float cx = (q & 1) == 0 ? -0.5f : 0.5f, cy = q < 2 ? 0f : 1f;
                        v.Add(a); uv0.Add(new Vector4(cx, cy, cell, 0)); uv1.Add(new Vector4(rnd, cheer, 0, 0)); uv2.Add(new Vector4(skin, shade, sc, 0)); col.Add(c);
                    }
                    tri.Add(k); tri.Add(k + 2); tri.Add(k + 1); tri.Add(k + 1); tri.Add(k + 2); tri.Add(k + 3);
                }
                var mesh = new Mesh { name = $"BP_Crowd{si}", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetUVs(0, uv0); mesh.SetUVs(1, uv1); mesh.SetUVs(2, uv2); mesh.SetColors(col); mesh.SetTriangles(tri, 0);
                mesh.RecalculateBounds(); var bb = mesh.bounds; bb.Expand(5f); mesh.bounds = bb; // 응원 동작·빌보드 폭 여유
                var path = $"{Gen}/{mesh.name}.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
                var g = new GameObject(mesh.name); g.transform.SetParent(go, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                total += ids.Count;
            }
            Debug.Log($"[Ballpark] 관중 {total}명");
        }
        // 사람 아틀라스: 4열(체형·머리 모양) x 2행(아래 = 앉음, 위 = 만세). 채널 R 옷 · G 피부 · B 머리 · A 모양
        static Paint CrowdAtlas()
        {
            const int FW = 128, FH = 256; var p = new Paint(FW * 4, FH * 2, Color.clear);
            Color S(float v) => new Color(v / 255f, 0, 0, 1); Color Kc(float v) => new Color(0, v / 255f, 0, 1); Color Dc(float v) => new Color(0, 0, v / 255f, 1);
            for (int up = 0; up < 2; up++)
                for (int col = 0; col < 4; col++)
                {
                    float x0 = col * FW, y0 = (1 - up) * FH; // 캔버스 위쪽 행 = 텍스처 위 = 만세
                    float cx = x0 + FW / 2f, wide = col == 3 ? 1.12f : col == 2 ? 0.94f : 1f, headY = y0 + 128, headR = 19;
                    p.Poly(new[] { new Vector2(cx - 40 * wide, y0 + 160), new Vector2(cx + 40 * wide, y0 + 160), new Vector2(cx + 34 * wide, y0 + FH), new Vector2(cx - 34 * wide, y0 + FH) }, S(235), true);
                    foreach (int sx in new[] { -1, 1 }) p.Ellipse(cx + sx * 33 * wide, y0 + 168, 11, 11, S(235), true);
                    p.RectOver(cx - 34 * wide, y0 + 172, 12, FH - 172, S(170));
                    if (up == 0)
                    {
                        foreach (int sx in new[] { -1, 1 })
                        {
                            p.Poly(new[] { new Vector2(cx + sx * 36 * wide, y0 + 166), new Vector2(cx + sx * 44 * wide, y0 + 168), new Vector2(cx + sx * 34 * wide, y0 + 236), new Vector2(cx + sx * 24 * wide, y0 + 234) }, S(205), true);
                            p.Ellipse(cx + sx * 26 * wide, y0 + 236, 7, 7, Kc(225), true);
                        }
                    }
                    else
                    {
                        foreach (int sx in new[] { -1, 1 })
                        {
                            p.Line(cx + sx * 34 * wide, y0 + 166, cx + sx * 46, y0 + 112, 13, S(215), true);
                            p.Line(cx + sx * 46, y0 + 112, cx + sx * 50, y0 + 58, 11, Kc(225), true);
                            p.Ellipse(cx + sx * 51, y0 + 50, 8, 8, Kc(235), true);
                        }
                    }
                    p.RectOver(cx - 8, headY + 12, 16, 22, Kc(200));
                    p.Ellipse(cx, headY, headR * 0.9f, headR, Kc(240), true);
                    p.Ellipse(cx - 6, headY + 3, 7, 12, Kc(185), true);
                    if (col == 1) { p.Ellipse(cx, headY - 6, headR * 0.98f, headR * 0.72f, Dc(235), true); p.RectOver(cx - headR, headY - 8, headR * 2, 6, Dc(235)); p.RectOver(cx - 4, headY - 8, headR + 8, 5, Dc(235)); }
                    else if (col == 2) { p.Ellipse(cx, headY - 2, headR * 1.02f, headR * 1.05f, Dc(235), true); p.Ellipse(cx, headY + 4, headR * 0.72f, headR * 0.8f, Kc(240), true); p.RectOver(cx - headR, headY - 2, 8, 34, Dc(235)); p.RectOver(cx + headR - 8, headY - 2, 8, 34, Dc(235)); }
                    else { p.Ellipse(cx, headY - 7, headR * 0.95f, headR * 0.62f, Dc(235), true); }
                }
            return p;
        }

        // 글자판(WorldLabel): pos 에 놓고 forward(사람 반대쪽) 방향으로
        static void Label(Transform parent, string name, string text, Vector3 pos, Vector3 forward, float height, Color color, Color bg)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(forward.normalized, Vector3.up));
            var l = g.AddComponent<WorldLabel>(); l.text = text; l.height = height; l.color = color; l.bg = bg;
        }

        // ═════════════ 공(실밥 야구공) 텍스처 — 테니스공 곡선(구 위의 이음매) + 빨간 실밥 108땀 ═════════════
        public static Texture2D BallTexture()
        {
            var ex = ProcTex.Existing("baseball"); if (ex != null) return ex;
            const int Wt = 1024, Ht = 512, NS = 720; const float b = 0.27f, a = 1 - b;
            var cv = new Vector3[NS]; var tg = new Vector3[NS];
            for (int k = 0; k < NS; k++)
            {
                float t = 2 * PI * k / NS;
                cv[k] = new Vector3(a * Mathf.Cos(t) + b * Mathf.Cos(3 * t), a * Mathf.Sin(t) - b * Mathf.Sin(3 * t), 2 * Mathf.Sqrt(a * b) * Mathf.Sin(2 * t)).normalized;
            }
            for (int k = 0; k < NS; k++) tg[k] = (cv[(k + 1) % NS] - cv[(k + NS - 1) % NS]).normalized;
            var p = new Paint(Wt, Ht, Color.white); var R = new System.Random(9);
            var leather = new Color(0.95f, 0.94f, 0.9f); var red = new Color(0.78f, 0.09f, 0.11f);
            for (int y = 0; y < Ht; y++)
            {
                float v = 1 - (y + 0.5f) / Ht, lat = (v - 0.5f) * PI, cl = Mathf.Cos(lat), sl = Mathf.Sin(lat);
                for (int x = 0; x < Wt; x++)
                {
                    float lon = (x + 0.5f) / Wt * 2 * PI; var q = new Vector3(cl * Mathf.Cos(lon), sl, cl * Mathf.Sin(lon));
                    int best = 0; float bd = -2;
                    for (int k = 0; k < NS; k++) { float d0 = cv[k].x * q.x + cv[k].y * q.y + cv[k].z * q.z; if (d0 > bd) { bd = d0; best = k; } }
                    float d = Mathf.Acos(Mathf.Clamp(bd, -1, 1));
                    var c = leather * (0.97f + (float)R.NextDouble() * 0.04f);
                    if (d < 0.022f) c *= 0.8f; // 이음매 홈
                    if (d > 0.016f && d < 0.075f)
                    {
                        float side = Mathf.Sign(Vector3.Dot(Vector3.Cross(tg[best], cv[best]), q));
                        float phase = best / (NS / 108f) + (d - 0.016f) / 0.059f * 0.42f * side; // 양쪽이 반대로 기운 V자 땀
                        if (phase - Mathf.Floor(phase) < 0.3f) c = red * (0.9f + 0.1f * (1 - (d - 0.016f) / 0.059f));
                    }
                    c.a = 1; p.px[y * Wt + x] = c;
                }
            }
            return ProcTex.Save("baseball", p, true);
        }
        public static Texture2D ShadowTexture()
        {
            var ex = ProcTex.Existing("ball_shadow"); if (ex != null) return ex;
            var p = new Paint(64, 64, Color.clear); p.RadialAlpha(Color.black, 0.15f, 1f, 1.4f);
            return ProcTex.Save("ball_shadow", p, false, true, true, 1, TextureImporterCompression.Uncompressed);
        }
        public static Material CustomMat(string name, string shader, Texture tex, Color col) => Custom(name, shader, tex, col);
        public static Material LitMat(string name, Texture tex, Color col, float smooth, Texture emisTex, Color? emis) => Lit(name, tex, col, smooth, 0, emisTex, emis);
    }
}
