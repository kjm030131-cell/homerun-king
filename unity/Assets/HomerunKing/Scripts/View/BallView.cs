// BallView.cs — 화면 속 공: 실밥 야구공 모델 + 실제 회전 + 멀어져도 안 사라지는 최소 크기 + 타구 잔상 + 바닥 그림자
//
// 공이 안 보이던 이유: 지름 7.4cm 공이 100m 밖에선 1픽셀도 안 됨(+SMAA 가 지워 버림).
//  → 화면에서 최소 minPixels 픽셀 지름이 되도록 거리 따라 키움(가까울 땐 실제 크기 그대로)
//  → 타구·송구 땐 짧은 잔상(TrailRenderer)으로 궤적 방향이 눈에 들어옴 (투구엔 안 씀 — 공 궤적 미리보기 금지 원칙)
//  → 바닥 그림자(높이 따라 옅어짐)로 높이·거리감
using UnityEngine;

namespace HomerunKing.View
{
    public class BallView : MonoBehaviour
    {
        public const float Diameter = 0.0732f;
        public float minPixels = 4.2f, maxScale = 14f;
        public float maxVisualSpin = 11f; // 회전/초 상한 (60fps 에서 바퀴가 거꾸로 도는 것처럼 보이는 앨리어싱 방지)
        public TrailRenderer trail;
        public Transform shadow;
        Renderer rend; Renderer shadowRend; MaterialPropertyBlock mpb;
        Vector3 lastPos; bool shown;

        void Awake()
        {
            rend = GetComponent<Renderer>();
            if (shadow != null) shadowRend = shadow.GetComponent<Renderer>();
            mpb = new MaterialPropertyBlock();
            shown = true; Hide(); // 시작은 숨김
        }

        public void Hide()
        {
            if (!shown) return; shown = false;
            if (rend) rend.enabled = false;
            if (shadow) shadow.gameObject.SetActive(false);
            if (trail) { trail.emitting = false; trail.Clear(); }
        }

        // pos: 월드 위치 / spin: 회전 속도(rad/s, Unity 좌표 축벡터) / streak: 잔상 켜기 / cam: 크기 계산용
        public void Show(Vector3 pos, Vector3 spin, bool streak, Camera cam, float dt)
        {
            bool jumped = !shown || (pos - lastPos).sqrMagnitude > 25f; // 새 공·순간 위치 변경 → 잔상 끊기
            if (!shown) { shown = true; if (rend) rend.enabled = true; if (shadow) shadow.gameObject.SetActive(true); }
            transform.position = pos;
            // 회전
            float w = spin.magnitude;
            if (w > 1e-3f && dt > 0)
            {
                float rps = Mathf.Min(w / (2 * Mathf.PI), maxVisualSpin);
                transform.rotation = Quaternion.AngleAxis(rps * 360f * dt, spin / w) * transform.rotation;
            }
            // 최소 화면 크기
            float s = 1f;
            if (cam != null)
            {
                float dist = Vector3.Distance(cam.transform.position, pos);
                float pxPerM = Screen.height / (2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
                float px = Diameter * pxPerM;
                if (px < minPixels) s = Mathf.Min(maxScale, minPixels / Mathf.Max(px, 1e-4f));
            }
            transform.localScale = Vector3.one * (Diameter * s);
            // 잔상: 폭은 화면 크기에 맞춰
            if (trail)
            {
                if (jumped) trail.Clear();
                trail.emitting = streak && !jumped;
                trail.widthMultiplier = Diameter * s * 0.85f;
            }
            // 그림자: 지면(마운드 포함) 위, 높을수록 크고 옅게
            if (shadow)
            {
                float gy = Ground.Y(pos.x, pos.z);
                float h = Mathf.Max(0, pos.y - gy);
                shadow.position = new Vector3(pos.x, gy + 0.012f, pos.z);
                float ss = Diameter * Mathf.Max(s, 1f) * (1.1f + h * 0.025f);
                shadow.localScale = new Vector3(ss, ss, ss);
                if (shadowRend)
                {
                    float a = Mathf.Clamp(0.6f - h * 0.018f, 0.12f, 0.6f);
                    shadowRend.GetPropertyBlock(mpb); mpb.SetColor("_Color", new Color(0, 0, 0, a)); shadowRend.SetPropertyBlock(mpb);
                }
            }
            lastPos = pos;
        }
    }
}
