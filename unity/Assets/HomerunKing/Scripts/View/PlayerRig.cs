// PlayerRig.cs — 선수 겉모습: 역할별 장비(배트·글러브·헬멧·모자)와 팀 유니폼 색.
// 유니폼 색은 웹판과 같은 방식: 마스크 PNG(R 상의 · G 바지 · B 스타킹)로 흰 유니폼을 팀 색으로 (밝기·주름 유지)
using System.Collections.Generic;
using UnityEngine;

namespace HomerunKing.View
{
    public enum Role { Batter, Runner, Fielder, Pitcher, Catcher, Umpire }

    [System.Serializable] public struct Uniform { public Color jersey, pants, sock, cap; }

    public class PlayerRig : MonoBehaviour
    {
        public Texture2D mask; // Art/Models/player.mask.png
        public Role role = Role.Fielder;
        GameObject bat, glove, helmet, cap;
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static Uniform Home(Color accent) => new Uniform { jersey = Hex("#f4f2ec"), pants = Hex("#f4f2ec"), sock = accent, cap = accent };
        public static Uniform Away(Color main, Color accent) => new Uniform { jersey = main, pants = Hex("#a3aabb"), sock = accent, cap = main };
        public static Uniform Ump => new Uniform { jersey = Hex("#1c1f27"), pants = Hex("#565b68"), sock = Hex("#1c1f27"), cap = Hex("#1c1f27") };
        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        void Find()
        {
            if (bat != null) return;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "bat" && t.parent.name == "BatSocket") bat = t.gameObject;
                else if (t.name == "glove" && t.parent.name == "GloveSocket") glove = t.gameObject;
                else if (t.name == "helmet" && t.parent.name == "HelmetSocket") helmet = t.gameObject;
                else if (t.name == "cap" && t.parent.name == "CapSocket") cap = t.gameObject;
            }
        }

        public void SetRole(Role r)
        {
            Find(); role = r;
            bool batting = r == Role.Batter, running = r == Role.Runner;
            if (bat) bat.SetActive(batting);
            if (glove) glove.SetActive(r == Role.Fielder || r == Role.Pitcher || r == Role.Catcher);
            if (helmet) helmet.SetActive(batting || running || r == Role.Catcher);
            if (cap) cap.SetActive(r == Role.Fielder || r == Role.Pitcher || r == Role.Umpire);
        }
        public void ShowBat(bool on) { Find(); if (bat) bat.SetActive(on); }

        public void SetUniform(Uniform u)
        {
            Find();
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null) return;
            var mat = Inst(smr); // 인스턴스
            var baseTex = GetTex(mat);
            if (baseTex != null && mask != null)
            {
                string key = baseTex.name + baseTex.width + ColorUtility.ToHtmlStringRGB(u.jersey) + ColorUtility.ToHtmlStringRGB(u.pants) + ColorUtility.ToHtmlStringRGB(u.sock);
                if (!cache.TryGetValue(key, out var t)) cache[key] = t = Tint(baseTex, mask, u);
                SetTex(mat, t);
            }
            foreach (var g in new[] { helmet, cap })
                if (g) foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { var m = Inst(r); SetCol(m, Color.Lerp(u.cap, Color.black, 0.05f)); }
        }

        // 플레이 중엔 renderer.material, 에디터(점검 도구)에선 복사본을 sharedMaterial 로 (편집 모드 재질 누수 경고 방지)
        static Material Inst(Renderer r) { if (Application.isPlaying) return r.material; var m = new Material(r.sharedMaterial); r.sharedMaterial = m; return m; }
        static Texture GetTex(Material m) => m.HasProperty("baseColorTexture") ? m.GetTexture("baseColorTexture") : m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
        static void SetTex(Material m, Texture t) { if (m.HasProperty("baseColorTexture")) m.SetTexture("baseColorTexture", t); if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t); }
        static void SetCol(Material m, Color c)
        {
            // 장비는 텍스처 밝기를 살리고 색만 입힘
            if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", c * 1.1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c * 1.1f);
        }

        // 읽기 불가 텍스처도 RenderTexture 로 복사해서 픽셀 읽기
        static Color[] Read(Texture src, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels(); if (Application.isPlaying) Destroy(t); else DestroyImmediate(t); return px;
        }
        static Texture2D Tint(Texture baseTex, Texture2D mask, Uniform u)
        {
            int w = baseTex.width, h = baseTex.height;
            var c = Read(baseTex, w, h); var m = Read(mask, w, h);
            Vector3 J = new Vector3(u.jersey.r, u.jersey.g, u.jersey.b), P = new Vector3(u.pants.r, u.pants.g, u.pants.b), S = new Vector3(u.sock.r, u.sock.g, u.sock.b);
            for (int i = 0; i < c.Length; i++)
            {
                var mk = m[i]; float s = mk.r + mk.g + mk.b; if (s < 0.01f) continue;
                float msk = Mathf.Clamp01(s);
                var zc = (J * mk.r + P * mk.g + S * mk.b) / s;
                var c0 = c[i]; float lum = c0.r * 0.299f + c0.g * 0.587f + c0.b * 0.114f; float k = lum / 0.82f;
                var tinted = new Color(Mathf.Min(zc.x * k, 1), Mathf.Min(zc.y * k, 1), Mathf.Min(zc.z * k, 1), c0.a);
                c[i] = Color.Lerp(c0, tinted, msk);
            }
            var o = new Texture2D(w, h, TextureFormat.RGBA32, true); o.SetPixels(c); o.Apply(true, true); o.anisoLevel = 4; return o;
        }
    }
}
