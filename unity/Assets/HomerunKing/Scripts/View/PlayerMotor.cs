// PlayerMotor.cs — 선수 한 명의 '화면 속 움직임' 담당 (위치·회전·이동 애니메이션)
//
// 예전 문제와 해결
//  1) 달리다 멈칫/발이 튐: Run·Sprint 가 같은 클립을 두 상태로 써서 속도가 바뀔 때마다 클립이 0초부터 재시작
//     → 이동은 블렌드트리 상태 하나(Move*)만 쓰고 'Speed' 파라미터만 바꿈. 클립은 끊기지 않고 보폭만 연속으로 바뀜
//  2) 발 미끄러짐: 실제 이동 속도(m/s)를 그대로 Speed 로 넣고, 블렌드트리 임계값 = 클립의 실제 보행 속도(빌더가 측정)
//     최고 속도보다 빠르면 MoveMul 로 재생 속도를 올림
//  3) 순간이동: 시뮬 위치가 한 번에 크게 바뀌면(이닝 교대·투수 리셋·주자 귀루 등) 그대로 따라가지 않고
//     최대 속도 제한으로 '뛰어서' 따라잡음(그동안 달리기 애니메이션). 40m 넘게 벌어지거나 처음 나타날 때만 바로 놓음
//  4) 회전이 뚝뚝: 회전 속도 상한 + 부드러운 감쇠. 움직일 땐 진행 방향, 서 있을 땐 시뮬이 준 방향
using UnityEngine;

namespace HomerunKing.View
{
    [RequireComponent(typeof(Animator))]
    public class PlayerMotor : MonoBehaviour
    {
        public const string P_SPEED = "Speed", P_MUL = "MoveMul";
        static readonly int H_SPEED = Animator.StringToHash(P_SPEED), H_MUL = Animator.StringToHash(P_MUL);
        // 빌더가 클립에서 잰 '전력 질주 클립 1배속의 지면 속도'(m/s). 블렌드트리 맨 위 임계값과 같아야 함
        public static float SprintClipSpeed = 7.2f;

        public float catchUpSpeed = 10.5f;   // 따라잡을 때 최대 속도(m/s) — 사람 최고 속도 근처
        public float snapDistance = 40f;     // 이보다 멀면 그냥 놓음(화면 밖 이동이 대부분)
        public float turnRate = 600f;        // 도/초
        public float accel = 18f;            // 가속 상한(m/s²)
        public string moveState = "MoveReady"; // 서 있을 때 자세가 다른 이동 상태 (MoveReady / MoveLead / MovePIdle)
        public float strideBoost = 1f;       // 발 회전수 배율 (주자 대시 드라이브 때 ProceduralMotion 이 올림)

        Animator anim;
        Vector3 disp, prevDisp, vel; bool placed;
        float yaw, speedS;
        string curState; float actionUntil = -1; bool inAction; float? lockYaw;

        public Vector3 Velocity => vel;
        public float Speed => speedS;
        public bool InAction => inAction && Time.time < actionUntil;
        public string State => curState;

        void Awake() { anim = GetComponent<Animator>(); }

        // 처음 놓기·강제 이동(이닝 교대 등)
        public void Snap(Vector3 p, float yawDeg)
        {
            disp = prevDisp = p; vel = Vector3.zero; speedS = 0; yaw = yawDeg; placed = true;
            transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
            if (anim != null && anim.isActiveAndEnabled) anim.SetFloat(H_SPEED, 0);
        }
        // 제자리 유지 (투구처럼 클립이 몸을 움직이는 동작 중): 위치는 그대로, 속도 0
        public void Stay(float? faceYaw, float dt) { if (!placed) return; Drive(disp, faceYaw, dt, false); }
        public void SnapTo(Transform other) { Snap(other.position, other.eulerAngles.y); }

        // 매 프레임: 목표 위치(이미 보간된 시뮬 위치), 서 있을 때 볼 방향(null = 진행 방향 유지)
        public void Drive(Vector3 target, float? faceYaw, float dt, bool allowRun = true)
        {
            if (!placed) { Snap(target, faceYaw ?? transform.eulerAngles.y); return; }
            if (dt <= 0) return;
            prevDisp = disp;
            var d = target - disp; d.y = 0;
            float dist = d.magnitude;
            if (dist > snapDistance) { Snap(new Vector3(target.x, target.y, target.z), faceYaw ?? yaw); return; }
            // 가속 제한: 멈춰 있다가 갑자기 10m/s 로 미끄러지지 않게, 지금 속도에서 18m/s² 로만 빨라짐 (다리 애니메이션이 같이 따라감)
            float maxStep = Mathf.Min(catchUpSpeed, Mathf.Max(vel.magnitude, 2.5f) + accel * dt) * dt;
            if (dist <= maxStep) disp = target;
            else { disp += d / dist * maxStep; disp.y = target.y; }
            // 속도: 화면 위치 변화로 (시뮬 플래그 대신 실제 움직임 → 애니메이션과 발이 맞음). 0.1초 감쇠로 떨림 제거
            var v = (disp - prevDisp) / dt; v.y = 0;
            float k = 1 - Mathf.Exp(-dt / 0.05f); // 0.1 → 0.05: 출발할 때 다리가 늦게 움직여 미끄러지던 것
            vel = Vector3.Lerp(vel, v, k);
            float sp = vel.magnitude;
            speedS = Mathf.Lerp(speedS, sp, 1 - Mathf.Exp(-dt / 0.05f));
            if (speedS < 0.05f) speedS = 0;

            // 회전: 0.9m/s 넘게 움직이면 진행 방향, 아니면 지정 방향
            float want = yaw;
            if (InAction && lockYaw.HasValue) want = lockYaw.Value;
            else if (sp > 0.9f) want = Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg;
            else if (faceYaw.HasValue) want = faceYaw.Value;
            float delta = Mathf.DeltaAngle(yaw, want);
            float rate = turnRate * (sp > 0.9f ? 1.3f : 0.8f);
            float step = Mathf.Clamp(delta * (1 - Mathf.Exp(-dt * 14f)), -rate * dt, rate * dt);
            yaw += step;
            transform.SetPositionAndRotation(disp, Quaternion.Euler(0, yaw, 0));

            if (anim == null || !anim.isActiveAndEnabled || anim.runtimeAnimatorController == null) return;
            float animSpeed = allowRun ? speedS : 0;
            anim.SetFloat(H_SPEED, animSpeed, 0.04f, dt);
            anim.SetFloat(H_MUL, (animSpeed > SprintClipSpeed ? Mathf.Min(1.35f, animSpeed / SprintClipSpeed) : 1f) * (animSpeed > 1.5f ? strideBoost : 1f));
            // 동작(다이빙·송구·슬라이딩…) 끝나면 이동 상태로 복귀
            if (inAction && Time.time >= actionUntil) { inAction = false; lockYaw = null; Cross(moveState, 0.22f); }
            else if (!inAction && curState != moveState) Cross(moveState, 0.25f);
        }

        // 이동 상태 종류 바꾸기(수비 준비 / 주자 리드 / 투수 대기)
        public void SetMoveState(string s, float fade = 0.25f)
        {
            if (moveState == s) return; moveState = s;
            if (!inAction) Cross(s, fade);
        }

        // 한 번 재생하는 동작. dur = 실제로 보여 줄 시간(초, 이후 자동으로 이동 상태 복귀). t = 클립 안 시작 시각(상태 시간, 초)
        // faceYaw = 동작 동안 고정할 방향(다이빙 등). null 이면 평소처럼
        public void Action(string state, float dur, float fade = 0.12f, float t = 0f, float? faceYaw = null)
        {
            inAction = true; actionUntil = Time.time + Mathf.Max(0.05f, dur); lockYaw = faceYaw;
            curState = state;
            if (anim == null || !anim.isActiveAndEnabled) return;
            if (t > 0) anim.CrossFadeInFixedTime(state, fade, 0, t); else anim.CrossFadeInFixedTime(state, fade);
        }
        // 계속 유지하는 자세(타석·포수·심판 등): 같은 상태면 다시 안 부름
        public void Hold(string state, float fade = 0.2f)
        {
            inAction = true; actionUntil = float.MaxValue; lockYaw = null;
            if (curState == state) return;
            curState = state;
            if (anim != null && anim.isActiveAndEnabled) anim.CrossFadeInFixedTime(state, fade);
        }
        // 유지 자세를 클립 중간(t초)부터 — 같은 상태여도 다시 시작
        public void HoldAt(string state, float fade, float t)
        {
            inAction = true; actionUntil = float.MaxValue; lockYaw = null; curState = state;
            if (anim != null && anim.isActiveAndEnabled) anim.CrossFadeInFixedTime(state, fade, 0, t);
        }
        public void Release() { if (inAction) { inAction = false; actionUntil = -1; lockYaw = null; Cross(moveState, 0.2f); } }

        void Cross(string s, float fade)
        {
            if (curState == s) return;
            curState = s;
            if (anim != null && anim.isActiveAndEnabled) anim.CrossFadeInFixedTime(s, fade);
        }

        void OnDisable() { placed = false; curState = null; inAction = false; lockYaw = null; }
    }

    // 그라운드 높이: 마운드 단면(웹 field.js MOUND_PROFILE 과 같은 값) — 투수 발이 마운드 위에 닿게
    public static class Ground
    {
        public static readonly Vector2[] MoundProfile = { new Vector2(0, 0.254f), new Vector2(0.6f, 0.254f), new Vector2(1.0f, 0.24f), new Vector2(1.6f, 0.17f), new Vector2(2.2f, 0.07f), new Vector2(2.74f, 0f) };
        public const float MoundBaseY = 0.005f, MoundZ = 18.44f;
        public static float Y(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + (z - MoundZ) * (z - MoundZ)); var P = MoundProfile;
            if (r >= P[P.Length - 1].x) return 0;
            for (int i = 1; i < P.Length; i++) if (r <= P[i].x) return MoundBaseY + Mathf.Lerp(P[i - 1].y, P[i].y, (r - P[i - 1].x) / (P[i].x - P[i - 1].x));
            return 0;
        }
    }
}
