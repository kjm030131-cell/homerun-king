// 홈런왕 — 공 비행 물리 (웹판 integrate/aero 이식: 항력 + 매그너스 양력 + 바람)
// 상수는 스탯캐스트 평균 비거리·체공시간에 맞춘 값 (직선타 15° 100mph ≈ 92m · 2.8초)
using UnityEngine;

namespace HomerunKing
{
    public struct BallState
    {
        public Vector3 pos, vel, spin; // spin: 각속도 벡터(rad/s)
        public bool batted;
    }

    public static class BallPhysics
    {
        public const float G = 9.8f;
        const float Radius = 0.0366f, Mass = 0.145f, AirDensity = 1.19f;
        static readonly float AirK = 0.5f * AirDensity * Mathf.PI * Radius * Radius / Mass;
        public static float Cd = 0.28f, Cl = 0.8f, CdV = 0.012f;
        public static Vector3 Wind = Vector3.zero;

        public static void Step(ref BallState b, float dt)
        {
            b.vel.y -= G * dt;
            Vector3 u = b.vel - Wind;
            float v = u.magnitude;
            if (v > 0.3f)
            {
                float w = b.spin.magnitude;
                float sp = w > 0 ? Radius * w / v : 0f;
                float cd = Mathf.Max(0.2f, Cd - CdV * (v - 40f)) + 0.1f * Mathf.Min(sp, 0.3f);
                Vector3 a = -AirK * cd * v * u;
                if (sp > 0 && b.batted)
                {
                    float cl = Cl / (2.32f + 0.4f / sp);
                    a += AirK * cl * v / w * Vector3.Cross(b.spin, u); // 매그너스: ω × v 방향
                    b.spin *= Mathf.Exp(-dt / 30f);
                }
                b.vel += a * dt;
            }
            b.pos += b.vel * dt;
        }

        /// <summary>타구 초기 상태: ev(m/s), 발사각·방향각(도, spray + = 우익수 쪽)</summary>
        public static BallState Launch(Vector3 at, float ev, float launchDeg, float sprayDeg)
        {
            float la = launchDeg * Mathf.Deg2Rad, sp = sprayDeg * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(sp) * Mathf.Cos(la), Mathf.Sin(la), Mathf.Cos(sp) * Mathf.Cos(la));
            // 백스핀: 발사각이 높을수록 많음 (웹판 SPIN_A/SPIN_B 근사, rpm → rad/s)
            float rpm = Mathf.Clamp(1100f + 110f * launchDeg, 300f, 4200f);
            Vector3 axis = Vector3.Cross(dir, Vector3.up).normalized; // 백스핀 축
            return new BallState { pos = at, vel = dir * ev, spin = -axis * rpm * 2f * Mathf.PI / 60f, batted = true };
        }
    }
}
