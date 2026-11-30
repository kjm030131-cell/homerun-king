// PciGraphic.cs — 타격 커서(PCI) 모양 (웹 client/game/batting.js 와 같음): 슈퍼타원 |x/rx|^3+|y/ry|^3=1
//  바깥 테두리(= 실제 판정 크기) + 옅은 채움 + 위·아래 1/3 눈금(땅볼·라인드라이브·뜬공 구역) + 가운데 점
//  화면 HUD 에 그림: 존·커서가 타자·포수에 가리지 않음. 공 위치는 절대 안 그림 (HANDOFF 0-3)
using UnityEngine;
using UnityEngine.UI;

namespace HomerunKing.View
{
    public class PciGraphic : BaseMeshEffect // Image 위 메시 효과
    {
        public void SetVerticesDirty() { if (graphic) graphic.SetVerticesDirty(); }
        public float rx = 40, ry = 30, line = 3, fillA = 0.07f, lineA = 0.6f, tickA = 0.28f, dotR = 3; public bool ticks = true, dot = true;
        public Color tint = Color.white;
        const float P = 3;
        static Vector2 Pt(float a, float rx, float ry) { float c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector2(rx * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2 / P), ry * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2 / P)); }
        public void Set(float rx, float ry, Color tint, float lineA) { this.rx = rx; this.ry = ry; this.tint = tint; this.lineA = lineA; SetVerticesDirty(); }
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return; vh.Clear(); var c0 = ((RectTransform)transform).rect.center; var color = graphic.color; const int N = 64;
            Color F = tint * color; F.a = fillA * color.a; Color L = tint * color; L.a = lineA * color.a; Color T = tint * color; T.a = tickA * color.a;
            // 채움
            if (fillA > 0)
            {
                int ci = vh.currentVertCount; vh.AddVert(c0, F, Vector2.zero);
                for (int i = 0; i < N; i++) vh.AddVert(c0 + Pt(i * Mathf.PI * 2 / N, rx, ry), F, Vector2.zero);
                for (int i = 0; i < N; i++) vh.AddTriangle(ci, ci + 1 + i, ci + 1 + (i + 1) % N);
            }
            // 테두리
            {
                int b = vh.currentVertCount;
                for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2 / N; vh.AddVert(c0 + Pt(a, rx, ry), L, Vector2.zero); vh.AddVert(c0 + Pt(a, Mathf.Max(1, rx - line), Mathf.Max(1, ry - line)), L, Vector2.zero); }
                for (int i = 0; i < N; i++) { int j = (i + 1) % N; vh.AddTriangle(b + i * 2, b + j * 2, b + j * 2 + 1); vh.AddTriangle(b + j * 2 + 1, b + i * 2 + 1, b + i * 2); }
            }
            void Quad(Vector2 a, Vector2 bb, Color c) { int k = vh.currentVertCount; vh.AddVert(new Vector3(a.x, a.y), c, Vector2.zero); vh.AddVert(new Vector3(a.x, bb.y), c, Vector2.zero); vh.AddVert(new Vector3(bb.x, bb.y), c, Vector2.zero); vh.AddVert(new Vector3(bb.x, a.y), c, Vector2.zero); vh.AddTriangle(k, k + 1, k + 2); vh.AddTriangle(k + 2, k + 3, k); }
            if (ticks) { float w = rx * 0.55f, h = Mathf.Max(0.8f, line * 0.45f), y = ry / 3; Quad(c0 + new Vector2(-w, y - h), c0 + new Vector2(w, y + h), T); Quad(c0 + new Vector2(-w, -y - h), c0 + new Vector2(w, -y + h), T); }
            if (dot)
            {
                Color D = tint * color; D.a = 0.9f * color.a; int k = vh.currentVertCount; vh.AddVert(c0, D, Vector2.zero);
                for (int i = 0; i < 16; i++) vh.AddVert(c0 + new Vector2(Mathf.Cos(i * Mathf.PI / 8), Mathf.Sin(i * Mathf.PI / 8)) * dotR, D, Vector2.zero);
                for (int i = 0; i < 16; i++) vh.AddTriangle(k, k + 1 + i, k + 1 + (i + 1) % 16);
            }
        }
    }
}
