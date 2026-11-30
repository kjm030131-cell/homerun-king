// ZoneView.cs — 스트라이크존 (웹 client/main.js 존 그림과 같은 모양)
//  옅은 흰 채움 + 점선 3×3 칸 + 검은 테두리 위 흰 테두리 + 노란 모서리 꺾쇠. 화면 HUD 위에 그려서 타자·포수·심판에 안 가림.
//  존 네 모서리를 카메라로 투영한 사각형에 텍스처를 그린다 (타격·투구 시점 모두 존이 거의 정면이라 사각형으로 충분)
using UnityEngine;
using UnityEngine.UI;

namespace HomerunKing.View
{
    public class ZoneView : MonoBehaviour
    {
        RawImage img; RectTransform rt; Canvas canvas; Texture2D tex;
        public static ZoneView Create(Canvas parent)
        {
            var go = new GameObject("StrikeZone", typeof(RectTransform)); go.transform.SetParent(parent.transform, false); go.transform.SetAsFirstSibling();
            var z = go.AddComponent<ZoneView>(); z.canvas = parent; z.rt = (RectTransform)go.transform; z.rt.anchorMin = z.rt.anchorMax = Vector2.zero; z.rt.pivot = Vector2.zero;
            z.img = go.AddComponent<RawImage>(); z.img.raycastTarget = false; z.img.texture = z.tex = Draw(512, 640);
            return z;
        }

        // 존 사각형(유니티 월드, z=0 평면)을 화면에 · alpha = 진하기(타석 1, 투수 0.85, 그 밖 0.6)
        public void Show(Camera cam, float x0, float x1, float y0, float y1, float alpha)
        {
            const float pad = 0.03f; // 웹과 같은 바깥 여백(m) — 테두리가 존 경계 밖에 그려짐
            Vector3[] c = { new Vector3(x0 - pad, y0 - pad, 0), new Vector3(x1 + pad, y0 - pad, 0), new Vector3(x0 - pad, y1 + pad, 0), new Vector3(x1 + pad, y1 + pad, 0) };
            float minX = 1e9f, minY = 1e9f, maxX = -1e9f, maxY = -1e9f; bool behind = false;
            foreach (var p in c) { var s = cam.WorldToScreenPoint(p); if (s.z <= 0) behind = true; minX = Mathf.Min(minX, s.x); maxX = Mathf.Max(maxX, s.x); minY = Mathf.Min(minY, s.y); maxY = Mathf.Max(maxY, s.y); }
            if (behind || alpha <= 0) { img.enabled = false; return; }
            img.enabled = true;
            float k = 1f / canvas.scaleFactor; // 화면 픽셀 → 캔버스 단위
            rt.anchoredPosition = new Vector2(minX * k, minY * k); rt.sizeDelta = new Vector2((maxX - minX) * k, (maxY - minY) * k);
            img.color = new Color(1, 1, 1, alpha);
        }
        public void Hide() { if (img) img.enabled = false; }

        // 웹 캔버스 그림을 픽셀로 (512 폭, 존 비율 0.50m × 0.60m + 여백)
        static Texture2D Draw(int W, int H)
        {
            var px = new Color32[W * H];
            int pad = Mathf.RoundToInt(W * 0.03f / 0.56f);
            int x0 = pad, x1 = W - pad, y0 = pad, y1 = H - pad, w = x1 - x0, h = y1 - y0;
            void Put(int x, int y, Color32 c) { if (x < 0 || y < 0 || x >= W || y >= H) return; var d = px[y * W + x]; float a = c.a / 255f, da = d.a / 255f, oa = a + da * (1 - a); if (oa <= 0) return; px[y * W + x] = new Color32((byte)((c.r * a + d.r * da * (1 - a)) / oa), (byte)((c.g * a + d.g * da * (1 - a)) / oa), (byte)((c.b * a + d.b * da * (1 - a)) / oa), (byte)(oa * 255)); }
            void RectFill(int ax, int ay, int bx, int by, Color32 c) { for (int y = Mathf.Max(0, ay); y < Mathf.Min(H, by); y++) for (int x = Mathf.Max(0, ax); x < Mathf.Min(W, bx); x++) Put(x, y, c); }
            void Frame(float t, Color32 c) { int a = Mathf.CeilToInt(t / 2f); RectFill(x0 - a, y0 - a, x1 + a, y0 + a, c); RectFill(x0 - a, y1 - a, x1 + a, y1 + a, c); RectFill(x0 - a, y0 - a, x0 + a, y1 + a, c); RectFill(x1 - a, y0 - a, x1 + a, y1 + a, c); }
            RectFill(x0, y0, x1, y1, new Color32(255, 255, 255, 19)); // 채움 .075
            var grid = new Color32(255, 255, 255, 87); // 점선 .34
            for (int i = 1; i < 3; i++)
            {
                int gx = x0 + w * i / 3, gy = y0 + h * i / 3;
                for (int y = y0 + 6; y < y1 - 6; y++) if (((y - y0) / 14) % 2 == 0) for (int d = -2; d <= 2; d++) Put(gx + d, y, grid);
                for (int x = x0 + 6; x < x1 - 6; x++) if (((x - x0) / 14) % 2 == 0) for (int d = -2; d <= 2; d++) Put(x, gy + d, grid);
            }
            Frame(26, new Color32(0, 0, 0, 140)); Frame(13, new Color32(255, 255, 255, 245)); // 화면에선 존이 200px 안팎이라 웹보다 굵게
            // 노란 모서리 꺾쇠 (길이 = 짧은 변의 20%, 굵기 10)
            int L = Mathf.RoundToInt(Mathf.Min(w, h) * 0.22f), t2 = 10; var yel = new Color32(255, 211, 74, 255);
            foreach (var (cx, cy, dx, dy) in new[] { (x0, y0, 1, 1), (x1, y0, -1, 1), (x0, y1, 1, -1), (x1, y1, -1, -1) })
            {
                RectFill(Mathf.Min(cx, cx + dx * L) - t2, cy - t2, Mathf.Max(cx, cx + dx * L) + t2, cy + t2, yel);
                RectFill(cx - t2, Mathf.Min(cy, cy + dy * L) - t2, cx + t2, Mathf.Max(cy, cy + dy * L) + t2, yel);
            }
            var tx = new Texture2D(W, H, TextureFormat.RGBA32, true); tx.SetPixels32(px); tx.Apply(true, true); tx.wrapMode = TextureWrapMode.Clamp; tx.anisoLevel = 4; return tx;
        }
    }
}
