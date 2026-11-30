// BatterSetup.cs — 타자 배치 값 한 곳에 (GameDirector · 점검 도구가 같이 씀)
//  RightyYaw/RightyScale: 우타자(sim h=1)의 루트 회전·좌우 배율. 좌타자는 반대편 + 거울
using UnityEngine;

namespace HomerunKing.View
{
    public static class BatterSetup
    {
        // 11-30 점검 도구(BatterProbe)로 확인: Mixamo 타격 클립(Baseball_Idle/Hit)은 회전 0·거울 없이 '우타자'
        //  (가슴이 홈플레이트(+x), 왼발이 투수 쪽, 손이 포수 쪽 어깨 뒤). 좌타자 = 반대편 + x 거울(배트·헬멧 귀가리개도 같이 뒤집힘)
        public static float RightyYaw = 0f, RightyScale = 1f;
        public static Vector3 Pos(int h) => new Vector3(h == 1 ? -0.95f : 0.95f, 0, 0.25f);
        public static float Yaw(int h) => RightyYaw;
        public static float Scale(int h) => h == 1 ? RightyScale : -RightyScale;
    }
}
