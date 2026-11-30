// 홈런왕 — 타격 판정 (웹판 swingResult 단순 이식)
// 타이밍 오차(초)와 PCI(타격 커서)와 공의 거리로 '맞은 질' q 를 구하고 타구 속도·발사각·방향을 정함
using UnityEngine;

namespace HomerunKing
{
    public struct ContactResult
    {
        public bool contact, foul; public float ev, launch, spray, quality;
        public override string ToString() => !contact ? "헛스윙" : foul ? "파울" : $"타구 {ev * 3.6f:0}km/h · 발사각 {launch:0}° · 방향 {spray:0}°";
    }

    public static class BattingModel
    {
        public const float TimingWindow = 0.11f; // ±110ms 안에 휘둘러야 맞음
        public const float CursorRadius = 0.16f;  // 커서 중심에서 16cm 안
        public static float Gauss() { float u = 1f - Random.value, v = Random.value; return Mathf.Sqrt(-2f * Mathf.Log(u)) * Mathf.Cos(2f * Mathf.PI * v); }

        /// <param name="dt">스윙 시각 - 공 도착 시각(초, - 빠름 / + 늦음)</param>
        /// <param name="off">공 위치 - 커서 위치(m, 존 평면)</param>
        /// <param name="power">강타면 비거리↑ 커서↓</param>
        public static ContactResult Swing(float dt, Vector2 off, bool power, int hand = 1)
        {
            float R = CursorRadius * (power ? 0.75f : 1f);
            float d = off.magnitude;
            if (Mathf.Abs(dt) > TimingWindow || d > R) return new ContactResult { contact = false };
            float qt = 1f - Mathf.Abs(dt) / TimingWindow, qa = 1f - d / R;
            float q = Mathf.Pow(qt, 0.5f) * Mathf.Pow(qa, 0.6f);
            if (q < 0.2f || (qt < 0.3f && Random.value < 0.6f))
                return new ContactResult { contact = true, foul = true, ev = Random.Range(14f, 24f), launch = Random.Range(25f, 70f), spray = (Random.value < 0.5f ? -1 : 1) * Random.Range(60f, 125f), quality = q };
            // 공보다 커서가 위(off.y < 0) = 공 윗부분을 침 → 땅볼, 아래면 뜬공
            float launch = Mathf.Clamp(12f - off.y / R * 38f + Gauss() * 7f, -30f, 70f);
            // 빠르면 당겨침(우타 → 좌익수 쪽 = spray -), 늦으면 밀어침
            float spray = Mathf.Clamp(hand * (dt / TimingWindow) * 38f + Gauss() * 10f, -60f, 60f);
            float ev = (power ? 41f : 37f) * Mathf.Lerp(0.55f, 1.05f, q) + Gauss() * 1.5f;
            if (launch > 50f) ev *= 0.8f;
            bool foul = Mathf.Abs(spray) > 45f;
            return new ContactResult { contact = true, foul = foul, ev = ev, launch = launch, spray = spray, quality = q };
        }
    }
}
