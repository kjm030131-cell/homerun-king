// 홈런왕 — 구종 (웹판 PITCHES 이식). brk: 처음 겨냥한 선에서 홈까지 휘는 양(m, x+ = 1루 쪽, y- = 떨어짐), k: 휘는 시점(클수록 끝에서 꺾임)
using UnityEngine;

namespace HomerunKing
{
    [System.Serializable]
    public struct PitchType
    {
        public string key, name; public float kmh; public Vector2 brk; public float k; public Color color;
        public PitchType(string key, string name, float kmh, float bx, float by, float k, string hex)
        { this.key = key; this.name = name; this.kmh = kmh; brk = new Vector2(-bx, by); this.k = k; ColorUtility.TryParseHtmlString(hex, out color); }
    }

    public static class Pitches
    {
        public static readonly PitchType[] All =
        {
            new PitchType("FB", "포심", 150, 0.12f, 0.22f, 2.0f, "#ff5a4f"),
            new PitchType("TS", "투심", 145, 0.5f, -0.24f, 2.4f, "#ff9f43"),
            new PitchType("SL", "슬라이더", 134, -0.8f, -0.3f, 3.0f, "#4fc3ff"),
            new PitchType("CB", "커브", 118, -0.38f, -1.25f, 2.0f, "#b18cff"),
            new PitchType("CH", "체인지업", 129, 0.38f, -0.64f, 2.6f, "#5be08f"),
            new PitchType("SP", "스플리터", 137, 0.04f, -0.95f, 3.4f, "#ffd23a"),
        };
        public static readonly Vector3 Release = new Vector3(-0.45f, 1.85f, 17.0f);
    }

    /// <summary>한 번의 투구 궤적: 릴리스 → (겨냥점 + 휨) 홈플레이트(z=0)</summary>
    public class PitchPath
    {
        public PitchType type; public Vector3 from, aim; public float duration;
        public PitchPath(PitchType t, Vector2 target)
        {
            type = t; from = Pitches.Release;
            aim = new Vector3(target.x - t.brk.x, target.y - t.brk.y, 0f); // 휘어서 target 에 오도록 겨냥점을 반대로
            float v = t.kmh / 3.6f * 0.92f; // 홈까지 평균 속도(감속 포함)
            duration = Vector3.Distance(from, aim) / v;
        }
        /// <summary>u: 0(릴리스)~1(홈) — 직선 + 중력 처짐 보정 없이 웹판처럼 '겨냥선 + 휨' 모델</summary>
        public Vector3 At(float u)
        {
            Vector3 p = Vector3.Lerp(from, aim, u);
            float f = Mathf.Pow(Mathf.Clamp01(u), type.k);
            p.x += type.brk.x * f; p.y += type.brk.y * f;
            return p;
        }
        public Vector3 Target => At(1f);
    }
}
