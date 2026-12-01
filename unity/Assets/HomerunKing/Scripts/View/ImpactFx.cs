// ImpactFx.cs — 땅·벽·주자에서 나는 입자 효과 (코드로 만든 파티클 3종, 씬 준비 없이 첫 호출 때 생성)
//  Dust  : 흙먼지(바운드·슬라이딩·다이빙·질주 발걸음) — 알파 블렌드, 천천히 퍼지며 사라짐
//  Turf  : 잔디 파편(잔디 바운드) — 작은 초록 조각이 튀었다 떨어짐(중력)
//  Flash : 관중석 카메라 플래시(홈런·큰 안타) — 가산 혼합, 아주 짧게 반짝
using UnityEngine;

namespace HomerunKing.View
{
    public static class ImpactFx
    {
        static ParticleSystem dust, turf, flash;
        static readonly Color DirtCol = new Color(0.62f, 0.47f, 0.34f, 0.55f), DirtColD = new Color(0.5f, 0.37f, 0.27f, 0.5f);

        static Texture2D softTex;
        static Texture2D Soft()
        {
            if (softTex) return softTex;
            int n = 64; softTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "fx_soft" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy);
                    // 가장자리를 약간 울퉁불퉁하게(먼지 덩어리 느낌)
                    float wob = 0.08f * Mathf.Sin(Mathf.Atan2(dy, dx) * 5 + d * 7);
                    float a = Mathf.Clamp01(1 - (d + wob)); a = a * a * (3 - 2 * a);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            softTex.SetPixels32(px); softTex.Apply(); return softTex;
        }

        static ParticleSystem Make(string name, string shader, float life, bool gravity, int max)
        {
            var go = new GameObject("FX_" + name); Object.DontDestroyOnLoad(go);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.loop = false; m.playOnAwake = false; m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = life; m.gravityModifier = gravity ? 1f : -0.02f; m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, gravity ? AnimationCurve.Linear(0, 1, 1, 0.7f) : AnimationCurve.EaseInOut(0, 0.5f, 1, 1.6f));
            var vl = ps.limitVelocityOverLifetime; vl.enabled = !gravity; vl.drag = 2.2f; vl.dampen = 0;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var sh0 = Shader.Find(shader); var mat = new Material(sh0 != null ? sh0 : Shader.Find("Sprites/Default")) { mainTexture = Soft() };
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard; r.sortingFudge = gravity ? 0 : 5; r.minParticleSize = 0.0005f; r.maxParticleSize = 0.5f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }
        static ParticleSystem D => dust != null ? dust : (dust = Make("Dust", "HomerunKing/AlphaUnlit", 1.6f, false, 1500));
        static ParticleSystem T => turf != null ? turf : (turf = Make("Turf", "HomerunKing/AlphaUnlit", 0.9f, true, 600));
        static ParticleSystem F => flash != null ? flash : (flash = Make("Flash", "HomerunKing/Additive", 0.12f, false, 800));

        /// <summary>흙먼지. vel = 퍼지는 방향 기본 속도, size = 대략 지름(m), n = 입자 수</summary>
        public static void Dust(Vector3 pos, Vector3 vel, float size, int n)
        {
            if (!Settings.FxOn) return;
            var ps = D; var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                var rnd = Random.insideUnitSphere; rnd.y = Mathf.Abs(rnd.y) * 0.6f + 0.15f;
                ep.position = pos + new Vector3(rnd.x, 0, rnd.z) * size * 0.25f;
                ep.velocity = vel + rnd * (0.6f + size * 1.2f);
                ep.startSize = size * Random.Range(0.55f, 1.1f);
                ep.startLifetime = Random.Range(0.9f, 1.8f) * (0.6f + size * 0.5f);
                ep.startColor = Color.Lerp(DirtCol, DirtColD, Random.value);
                ep.rotation = Random.Range(0, 360f);
                ps.Emit(ep, 1);
            }
        }
        /// <summary>잔디 파편 (작은 초록 조각)</summary>
        public static void Turf(Vector3 pos, Vector3 vel, int n)
        {
            if (!Settings.FxOn) return;
            var ps = T; var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                var rnd = Random.insideUnitSphere; rnd.y = Mathf.Abs(rnd.y) + 0.4f;
                ep.position = pos; ep.velocity = vel * 0.25f + rnd * 2.2f;
                ep.startSize = Random.Range(0.025f, 0.05f); ep.startLifetime = Random.Range(0.5f, 0.9f);
                ep.startColor = Color.Lerp(new Color(0.22f, 0.45f, 0.18f, 0.95f), new Color(0.4f, 0.32f, 0.2f, 0.9f), Random.value * 0.4f);
                ps.Emit(ep, 1);
            }
        }
        /// <summary>관중석 카메라 플래시 n 개 (홈 기준 각도 범위 phiA~phiB 라디안, 0 = 중견수)</summary>
        public static void CrowdFlashes(int n, float phiA = -2.3f, float phiB = 2.3f)
        {
            if (!Settings.FxOn) return;
            var ps = F; var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                float phi = Random.Range(phiA, phiB);
                float r = Mathf.Abs(phi) <= Field.Foul ? Field.FenceR(phi) + Random.Range(4f, 22f) : (float)Sim.S.standR(phi) + Random.Range(3f, 30f);
                float y = Mathf.Abs(phi) <= Field.Foul ? 3.5f + (r - Field.FenceR(phi)) * 0.5f : 1.5f + Random.Range(0f, 22f);
                ep.position = new Vector3(-Mathf.Sin(phi) * r, y, Mathf.Cos(phi) * r); // sim x(3루+) → Unity x(1루+) 반전
                ep.velocity = Vector3.zero; ep.startSize = Random.Range(0.5f, 1.1f);
                ep.startLifetime = Random.Range(0.06f, 0.14f); ep.startColor = new Color(1f, 0.97f, 0.9f, 1f);
                ps.Emit(ep, 1);
            }
        }
    }
}
