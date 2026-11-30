// Poly.cs — (UIKit 에서 분리: 유니티는 파일 이름 = 클래스 이름이어야 AddComponent 가 됨)
using UnityEngine;
using UnityEngine.UI;

namespace HomerunKing.View
{
    // 기울인 띠·평행사변형 (CSS clip-path polygon 대응): 네 모서리를 가로로 안쪽으로 밀기(px)
    //  grad: 세로(아래→위) 또는 가로(왼→오) 그라데이션 색 단계
    public class Poly : BaseMeshEffect // Image 위에 얹는 메시 효과(자체 Graphic 은 화면에 안 그려져서 이 방식)
    {
        public Color color { get => graphic.color; set => graphic.color = value; }
        public RectTransform rectTransform => (RectTransform)transform;
        public bool raycastTarget { get => graphic.raycastTarget; set => graphic.raycastTarget = value; }
        public void SetVerticesDirty() { if (graphic) graphic.SetVerticesDirty(); }
        public float tl, tr, br, bl; public Color[] grad; public float[] at; public bool horizontal;
        public void Set(float tl, float tr, float br, float bl) { this.tl = tl; this.tr = tr; this.br = br; this.bl = bl; SetVerticesDirty(); }
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return; vh.Clear(); var r = rectTransform.rect; var color = graphic.color;
            if (r.width <= Mathf.Max(tl, bl) + Mathf.Max(tr, br) + 0.5f && (grad == null || grad.Length < 2)) return; // 너무 좁으면 안 그림(기울기 때문에 뒤집힌 모양이 생김)
            if (grad == null || grad.Length < 2)
            {
                vh.AddVert(new Vector3(r.xMin + bl, r.yMin), color, Vector2.zero); vh.AddVert(new Vector3(r.xMin + tl, r.yMax), color, Vector2.up);
                vh.AddVert(new Vector3(r.xMax - tr, r.yMax), color, Vector2.one); vh.AddVert(new Vector3(r.xMax - br, r.yMin), color, Vector2.right);
                vh.AddTriangle(0, 1, 2); vh.AddTriangle(2, 3, 0); return;
            }
            int n = grad.Length;
            for (int i = 0; i < n; i++)
            {
                float u = at != null && at.Length == n ? at[i] : i / (float)(n - 1); var c = grad[i] * color;
                if (horizontal) { float x = Mathf.Lerp(r.xMin, r.xMax, u); vh.AddVert(new Vector3(x, r.yMin), c, Vector2.zero); vh.AddVert(new Vector3(x, r.yMax), c, Vector2.zero); }
                else { float y = Mathf.Lerp(r.yMin, r.yMax, u); vh.AddVert(new Vector3(r.xMin + Mathf.Lerp(bl, tl, u), y), c, Vector2.zero); vh.AddVert(new Vector3(r.xMax - Mathf.Lerp(br, tr, u), y), c, Vector2.zero); } // 세로 그라데이션도 기울기 반영
                if (i > 0) { int k = (i - 1) * 2; vh.AddTriangle(k, k + 1, k + 3); vh.AddTriangle(k + 3, k + 2, k); }
            }
        }
    }

}
