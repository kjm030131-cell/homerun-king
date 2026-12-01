// ProcTex.cs — 코드로 그리는 텍스처(웹 stadium 의 canvasTex 대응). 좌표는 캔버스처럼 왼쪽 위 원점, y 아래로.
// 저장할 때 위아래 뒤집어 PNG 로 Generated/Tex 에 쓰고 가져오기 설정(반복·밉맵·sRGB)까지 맞춘다.
using System;
using UnityEditor;
using UnityEngine;

namespace HomerunKing.EditorTools
{
    public class Paint
    {
        public readonly int w, h; public readonly Color[] px;
        public Paint(int w, int h, Color fill) { this.w = w; this.h = h; px = new Color[w * h]; for (int i = 0; i < px.Length; i++) px[i] = fill; }
        public void Set(int x, int y, Color c, float a = 1f)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            int i = y * w + x;
            if (a >= 1f && c.a >= 1f) { px[i] = c; return; }
            float k = a * c.a; var d = px[i];
            px[i] = new Color(d.r + (c.r - d.r) * k, d.g + (c.g - d.g) * k, d.b + (c.b - d.b) * k, Mathf.Max(d.a, k + d.a * (1 - k)));
        }
        public void Over(int x, int y, Color c) { if (x < 0 || y < 0 || x >= w || y >= h) return; px[y * w + x] = c; } // 덮어쓰기(알파 포함)
        public void Rect(float x, float y, float rw, float rh, Color c, float a = 1f)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y), x1 = Mathf.CeilToInt(x + rw), y1 = Mathf.CeilToInt(y + rh);
            for (int yy = y0; yy < y1; yy++) for (int xx = x0; xx < x1; xx++) Set(xx, yy, c, a);
        }
        public void RectOver(float x, float y, float rw, float rh, Color c)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y), x1 = Mathf.CeilToInt(x + rw), y1 = Mathf.CeilToInt(y + rh);
            for (int yy = y0; yy < y1; yy++) for (int xx = x0; xx < x1; xx++) Over(xx, yy, c);
        }
        public void Ellipse(float cx, float cy, float rx, float ry, Color c, bool over = false, float a = 1f)
        {
            for (int yy = Mathf.FloorToInt(cy - ry); yy <= Mathf.CeilToInt(cy + ry); yy++)
                for (int xx = Mathf.FloorToInt(cx - rx); xx <= Mathf.CeilToInt(cx + rx); xx++)
                {
                    float dx = (xx + 0.5f - cx) / rx, dy = (yy + 0.5f - cy) / ry;
                    if (dx * dx + dy * dy <= 1) { if (over) Over(xx, yy, c); else Set(xx, yy, c, a); }
                }
        }
        // 볼록·오목 다각형 채우기(짝수-홀수 규칙)
        public void Poly(Vector2[] p, Color c, bool over = false)
        {
            float minY = float.MaxValue, maxY = float.MinValue, minX = float.MaxValue, maxX = float.MinValue;
            foreach (var v in p) { minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y); minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); }
            for (int yy = Mathf.FloorToInt(minY); yy <= Mathf.CeilToInt(maxY); yy++)
                for (int xx = Mathf.FloorToInt(minX); xx <= Mathf.CeilToInt(maxX); xx++)
                {
                    float X = xx + 0.5f, Y = yy + 0.5f; bool inside = false;
                    for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                        if ((p[i].y > Y) != (p[j].y > Y) && X < (p[j].x - p[i].x) * (Y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
                    if (inside) { if (over) Over(xx, yy, c); else Set(xx, yy, c); }
                }
        }
        // 굵은 선(끝 둥글게)
        public void Line(float x0, float y0, float x1, float y1, float width, Color c, bool over = false)
        {
            float r = width * 0.5f; var a = new Vector2(x0, y0); var b = new Vector2(x1, y1); var ab = b - a; float L2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
            for (int yy = Mathf.FloorToInt(Mathf.Min(y0, y1) - r); yy <= Mathf.CeilToInt(Mathf.Max(y0, y1) + r); yy++)
                for (int xx = Mathf.FloorToInt(Mathf.Min(x0, x1) - r); xx <= Mathf.CeilToInt(Mathf.Max(x0, x1) + r); xx++)
                {
                    var p = new Vector2(xx + 0.5f, yy + 0.5f); float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / L2);
                    if ((a + ab * t - p).sqrMagnitude <= r * r) { if (over) Over(xx, yy, c); else Set(xx, yy, c); }
                }
        }
        public void Noise(float amt, System.Random R, Vector3? chroma = null)
        {
            var ch = chroma ?? Vector3.one;
            for (int i = 0; i < px.Length; i++) { float n = ((float)R.NextDouble() - 0.5f) * amt / 255f; var c = px[i]; px[i] = new Color(c.r + n * ch.x, c.g + n * ch.y, c.b + n * ch.z, c.a); }
        }
        public void RadialAlpha(Color c, float p0 = 0f, float p1 = 1f, float curve = 1.6f)
        {
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2 - 1, dy = (y + 0.5f) / h * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 1 - Mathf.Clamp01((d - p0) / (p1 - p0)); a = Mathf.Pow(a, curve);
                    px[y * w + x] = new Color(c.r, c.g, c.b, a * c.a);
                }
        }
    }

    public static class ProcTex
    {
        const string Dir = "Assets/HomerunKing/Generated/Tex";
        // force=false 면 이미 있는 텍스처는 다시 안 그림(공 실밥처럼 오래 걸리는 것)
        public static Texture2D Save(string name, Paint p, bool repeat, bool srgb = true, bool alpha = false, int aniso = 8, TextureImporterCompression comp = TextureImporterCompression.CompressedHQ)
        {
            System.IO.Directory.CreateDirectory(Dir);
            var t = new Texture2D(p.w, p.h, TextureFormat.RGBA32, false);
            var flipped = new Color[p.px.Length];
            for (int y = 0; y < p.h; y++) Array.Copy(p.px, y * p.w, flipped, (p.h - 1 - y) * p.w, p.w);
            t.SetPixels(flipped); t.Apply();
            string path = $"{Dir}/{name}.png";
            System.IO.File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default; imp.sRGBTexture = srgb; imp.alphaIsTransparency = alpha; imp.mipmapEnabled = true;
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; imp.anisoLevel = aniso; imp.textureCompression = comp;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        public static Texture2D Existing(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/{name}.png");
        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    }
}
