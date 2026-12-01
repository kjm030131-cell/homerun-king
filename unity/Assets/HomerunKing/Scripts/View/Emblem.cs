// Emblem.cs — 구단 엠블럼 (웹 client/emblem.js 기본 방패 배지와 같은 모양): 방패(c2 테두리 · c1 그라데이션 · 사선 띠) + 구단 약자
using System.Collections.Generic;
using HomerunKing.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace HomerunKing.View
{
    public static class Emblem
    {
        static readonly Dictionary<int, Sprite> cache = new Dictionary<int, Sprite>();
        // 웹 teamColor: c1 이 너무 어두우면 c2, 둘 다 어두우면 회색
        public static Color TeamColor(int i)
        {
            var c = Clubs.clubOf(i); float L(string h) { var k = UIKit.Hex(h); return 0.2126f * k.r * k.r + 0.7152f * k.g * k.g + 0.0722f * k.b * k.b; }
            return L(c.c1) > 0.06f ? UIKit.Hex(c.c1) : L(c.c2) > 0.06f ? UIKit.Hex(c.c2) : UIKit.Hex("#c9ced6");
        }
        static float HalfW(float t) // t: 위 0 → 아래 1, 방패 반폭(0~0.5)
        {
            const float w = 0.41f; if (t < 0.46f) return w;
            float u = (t - 0.46f) / 0.5f; return w * Mathf.Sqrt(Mathf.Max(0, 1 - u * u * u));
        }
        static float Top(float ax) => 0.05f + 0.06f * Mathf.Pow(ax / 0.41f, 1.6f); // 가운데가 살짝 위
        static bool Inside(float x, float y, float s) { float t = (y - 0.5f) / s + 0.5f, xx = (x - 0.5f) / s; return t >= Top(Mathf.Abs(xx)) && t <= 0.97f && Mathf.Abs(xx) <= HalfW(t); }
        public static Sprite Shield(int club)
        {
            if (cache.TryGetValue(club, out var sp) && sp) return sp;
            var C = Clubs.clubOf(club); Color c1 = UIKit.Hex(C.c1), c2 = UIKit.Hex(C.c2);
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    Color acc = Color.clear;
                    for (int sy = 0; sy < 2; sy++) for (int sx = 0; sx < 2; sx++) // 2x2 슈퍼샘플
                        {
                            float u = (x + 0.25f + sx * 0.5f) / N, v = 1 - (y + 0.25f + sy * 0.5f) / N; // v: 위 0
                            Color c = Color.clear;
                            if (Inside(u, v, 1f))
                            {
                                c = c2;
                                if (Inside(u, v, 0.86f))
                                {
                                    c = Color.Lerp(c1 * 1.18f, c1 * 0.75f, v); c.a = 1;
                                    float band = v - (0.69f - 0.28f * u); if (band > 0 && band < 0.08f) c = Color.Lerp(c, c2, 0.9f);
                                    float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)); if (Mathf.Abs(r - 0.36f) < 0.008f) c = Color.Lerp(c, Color.white, 0.18f);
                                }
                            }
                            acc += c * 0.25f;
                        }
                    px[y * N + x] = acc;
                }
            tex.SetPixels(px); tex.Apply(true);
            return cache[club] = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100);
        }
        // 방패 + 약자 글자
        public static RectTransform Make(Transform parent, int club, float size)
        {
            var r = UIKit.Rect(parent, "Emblem", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(size, size));
            UIKit.Img(r, Color.white, Shield(club));
            var C = Clubs.clubOf(club);
            var t = UIKit.Txt(UIKit.Rect(r, "k", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, size * 0.02f), new Vector2(size, size)), C.k, UIKit.Num, Mathf.RoundToInt(size * (C.k.Length > 2 ? 0.3f : C.k.Length > 1 ? 0.4f : 0.5f)), Color.white, TextAnchor.MiddleCenter);
            t.fontStyle = FontStyle.Italic; var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.55f); o.effectDistance = new Vector2(1.2f, -1.2f);
            return r;
        }
        public static void Set(RectTransform r, int club)
        {
            r.GetComponent<Image>().sprite = Shield(club); var C = Clubs.clubOf(club); var t = r.Find("k").GetComponent<Text>(); t.text = C.k;
            float size = r.sizeDelta.x; t.fontSize = Mathf.RoundToInt(size * (C.k.Length > 2 ? 0.3f : C.k.Length > 1 ? 0.4f : 0.5f));
        }
    }
}
