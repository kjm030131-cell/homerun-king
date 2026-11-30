// 홈런왕 — 경기장 규격 (웹판 shared/sim.js 와 같은 수치, 잠실 기준)
// 좌표: 유니티 월드. 홈플레이트 = 원점, +Z = 투수·중견수 쪽, +X = 1루·우익수 쪽(포수 시점 오른쪽), +Y = 위.
// (웹판은 +x 가 3루 쪽이라 x 부호만 반대)
using UnityEngine;

namespace HomerunKing
{
    public static class Field
    {
        public const float BaseDistance = 27.43f;              // 루간 90피트
        public static readonly float H = BaseDistance / Mathf.Sqrt(2f);
        public static Vector3 Home => Vector3.zero;
        public static Vector3 First => new Vector3(H, 0, H);
        public static Vector3 Second => new Vector3(0, 0, 2 * H);
        public static Vector3 Third => new Vector3(-H, 0, H);
        public static readonly Vector3 Mound = new Vector3(0, 0, 18.44f); // 60피트 6인치
        public const float MoundHeight = 0.254f;               // 10인치
        public const float MoundRadius = 2.74f;                // 9피트
        public const float InfieldDirtRadius = 28.96f;          // 투수판 기준 95피트
        public const float HomeCircleRadius = 3.96f;            // 13피트
        public const float WallHeight = 2.6f;                  // 잠실 펜스
        public const float Foul = Mathf.PI / 4f;               // 파울라인 ±45°

        // 스트라이크존(홈플레이트 위, 가로 ±0.25m, 높이 0.48~1.08m)
        public static readonly Rect Zone = new Rect(-0.25f, 0.48f, 0.5f, 0.6f);

        /// <summary>펜스까지 거리(m). phi: 홈에서 본 각도(라디안, 0 = 중견수, ± = 좌우). 좌우 100m · 좌우중간 120m · 중앙 125m</summary>
        public static float FenceR(float phi)
        {
            float a = Mathf.Abs(phi);
            return 100f + 25f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(2f * a)), 0.644f);
        }

        /// <summary>월드 좌표 → 홈 기준 각도(0 = 중견수)</summary>
        public static float Phi(Vector3 p) => Mathf.Atan2(p.x, p.z);
    }
}
