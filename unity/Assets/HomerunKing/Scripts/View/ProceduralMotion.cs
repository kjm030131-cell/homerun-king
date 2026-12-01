// ProceduralMotion.cs — 애니메이션 위에 얹는 '절차적 몸 쓰기' 레이어 (LateUpdate 에서 뼈를 살짝 비틂)
//
// Mixamo 클립(달리기·대기)만으로는 몸이 늘 똑같아서 로봇처럼 보였음. 클립은 그대로 두고 그 위에:
//  · 가속/감속 기울기 — 출발할 땐 상체를 숙이고, 급정지하면 뒤로 젖힘 (실제 가속도에서 계산)
//  · 회전 기울기(뱅킹) — 커브를 돌 때 원심력 반대쪽으로 몸을 눕힘 (atan(v·ω/g))
//  · 주자 대시 드라이브 — 출발 0.9초 동안 깊게 숙인 드라이브 자세 + 발 회전수(보폭 빈도) 상승, 이후 꼿꼿한 질주로
//  · 시선 — 머리·목·가슴이 나눠서 공을 봄(뒤로 넘어가는 뜬공은 어깨 너머로)
//  · 글러브 IK — 공이 가까우면 왼팔(글러브 손)을 공 쪽으로 뻗음(2본 IK, 팔꿈치 평면 유지)
//  · 스플릿 스텝 — 투구가 홈에 들어올 때 야수가 살짝 뛰어올라 착지(타구 반응 준비)
//  · 발 먼지 — 흙 위를 질주하면 발 디딜 때마다 작은 먼지 (ImpactFx)
// 동작 클립(송구·다이빙·슬라이딩·투구) 중엔 가중치를 거의 0으로 → 클립을 망치지 않음
using UnityEngine;

namespace HomerunKing.View
{
    [DefaultExecutionOrder(500)]
    public class ProceduralMotion : MonoBehaviour
    {
        public enum Kind { None, Fielder, Runner }
        public Kind kind = Kind.None;

        // GameDirector 가 매 프레임 채움
        [System.NonSerialized] public bool hasLook; [System.NonSerialized] public Vector3 look;
        [System.NonSerialized] public bool hasReach; [System.NonSerialized] public Vector3 reach;
        [System.NonSerialized] public float readyLean; // 0~1 투구 중 준비 자세(상체 숙임)

        PlayerMotor mo; Animator an;
        Transform hips, spine, chest, upper, neck, head, lArm, lFore, lHand, lFoot, rFoot;
        Vector3 prevVel, accS; float prevYaw, yawRateS, moveT, leanP, leanR, lookW, reachW, hopT = -9, hopY, stepAcc; bool ok;
        public float Drive { get; private set; } // 0~1 대시 드라이브 정도 (보폭 빈도 가산용)

        void Awake()
        {
            mo = GetComponent<PlayerMotor>(); an = GetComponent<Animator>();
            if (an == null || !an.isHuman) return;
            hips = an.GetBoneTransform(HumanBodyBones.Hips); spine = an.GetBoneTransform(HumanBodyBones.Spine);
            chest = an.GetBoneTransform(HumanBodyBones.Chest); upper = an.GetBoneTransform(HumanBodyBones.UpperChest);
            neck = an.GetBoneTransform(HumanBodyBones.Neck); head = an.GetBoneTransform(HumanBodyBones.Head);
            lArm = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); lFore = an.GetBoneTransform(HumanBodyBones.LeftLowerArm); lHand = an.GetBoneTransform(HumanBodyBones.LeftHand);
            lFoot = an.GetBoneTransform(HumanBodyBones.LeftFoot); rFoot = an.GetBoneTransform(HumanBodyBones.RightFoot);
            ok = hips != null && spine != null && head != null;
        }
        void OnEnable() { prevVel = accS = Vector3.zero; yawRateS = 0; moveT = 0; leanP = leanR = lookW = reachW = 0; prevYaw = transform.eulerAngles.y; hopT = -9; }

        public void SplitStep() { if (kind == Kind.Fielder && (mo == null || !mo.InAction)) hopT = Time.time; }

        void LateUpdate()
        {
            if (!ok || kind == Kind.None || mo == null) return;
            float dt = Time.deltaTime; if (dt <= 1e-5f) return;
            var v = mo.Velocity; float sp = v.magnitude;
            var a = (v - prevVel) / dt; prevVel = v;
            accS = Vector3.Lerp(accS, a, 1 - Mathf.Exp(-dt / 0.09f));
            float yaw = transform.eulerAngles.y, yr = Mathf.DeltaAngle(prevYaw, yaw) / dt; prevYaw = yaw;
            yawRateS = Mathf.Lerp(yawRateS, yr, 1 - Mathf.Exp(-dt / 0.12f));
            if (sp > 1.4f) moveT += dt; else moveT = 0;

            bool action = mo.InAction; float w = action ? 0.12f : 1f;
            var fwd = transform.forward; var right = transform.right;
            float aF = Vector3.Dot(accS, fwd);

            // ── 몸 기울기 ──
            Drive = kind == Kind.Runner ? Mathf.Clamp01(1 - moveT / 0.9f) * Mathf.Clamp01((sp - 1.4f) / 2.5f) : 0;
            float pitchT = Mathf.Clamp01(sp / 8f) * 7f + Mathf.Clamp(aF * 1.3f, -14f, 14f) + Drive * 16f + readyLean * 12f;
            float roll = Mathf.Atan(sp * yawRateS * Mathf.Deg2Rad / 9.8f) * Mathf.Rad2Deg * 0.7f; // 커브 안쪽으로
            float rollT = Mathf.Clamp(-roll, -20f, 20f) * Mathf.Clamp01(sp / 3f);
            leanP = Mathf.Lerp(leanP, pitchT * w, 1 - Mathf.Exp(-dt / 0.1f));
            leanR = Mathf.Lerp(leanR, rollT * w, 1 - Mathf.Exp(-dt / 0.12f));
            // 뱅킹은 골반부터(다리까지 같이 눕는 게 자연스러움), 숙임은 척추 사슬에 나눠서
            Rot(hips, fwd, leanR * 0.55f);
            Rot(spine, right, leanP * 0.4f); Rot(chest, right, leanP * 0.32f); Rot(upper, right, leanP * 0.2f);
            Rot(spine, fwd, leanR * 0.25f);

            // ── 스플릿 스텝(작은 점프) ──
            float ht = Time.time - hopT;
            float hop = ht >= 0 && ht < 0.3f ? Mathf.Sin(ht / 0.3f * Mathf.PI) * 0.055f : 0f;
            hopY = Mathf.Lerp(hopY, hop, 1 - Mathf.Exp(-dt / 0.02f));
            if (hopY > 1e-4f) hips.position += Vector3.up * hopY;

            // ── 시선 ──
            lookW = Mathf.Lerp(lookW, hasLook && !action ? 1f : 0f, 1 - Mathf.Exp(-dt / 0.15f));
            if (lookW > 0.01f && neck != null)
            {
                var dir = look - head.position; float dist = dir.magnitude;
                if (dist > 0.3f)
                {
                    dir /= dist;
                    var local = Quaternion.Inverse(transform.rotation) * dir;
                    float yawL = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -115f, 115f);
                    float pitchL = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y, -1, 1)) * Mathf.Rad2Deg, -55f, 40f);
                    // 가슴 35% · 목 30% · 머리 35% — 한 뼈만 꺾으면 부엉이처럼 보임
                    float[] k = { 0.35f, 0.3f, 0.35f }; var bones = new[] { upper != null ? upper : chest, neck, head };
                    for (int i = 0; i < 3; i++)
                    {
                        if (bones[i] == null) continue;
                        Rot(bones[i], Vector3.up, yawL * k[i] * lookW);
                        Rot(bones[i], transform.right, pitchL * k[i] * lookW);
                    }
                }
            }

            // ── 글러브 IK ──
            reachW = Mathf.Lerp(reachW, hasReach && !action ? 1f : 0f, 1 - Mathf.Exp(-dt / 0.07f));
            if (reachW > 0.01f && lArm != null && lFore != null && lHand != null) TwoBone(lArm, lFore, lHand, reach, reachW);

            // ── 질주 발 먼지 ──
            if (sp > 4.8f && lFoot != null)
            {
                stepAcc += dt * sp / 2.1f; // 대략 보폭 2.1m
                if (stepAcc >= 1f)
                {
                    stepAcc -= 1f; var f = (lFoot.position.y < rFoot.position.y ? lFoot : rFoot).position;
                    if (Sim.S.surface(-f.x, f.z) == "dirt") ImpactFx.Dust(new Vector3(f.x, 0.02f, f.z), -v * 0.08f, 0.45f + Drive * 0.4f, 3);
                }
            }
        }

        static void Rot(Transform b, Vector3 axis, float deg) { if (b != null && Mathf.Abs(deg) > 1e-3f) b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation; }

        // 2본 IK: 팔꿈치 각도로 어깨-손 거리를 맞추고, 어깨를 돌려 손이 목표를 향하게. w 로 애니메이션과 섞음
        static void TwoBone(Transform up, Transform lo, Transform hand, Vector3 t, float w)
        {
            Quaternion upL0 = up.localRotation, loL0 = lo.localRotation;
            Vector3 a = up.position, b = lo.position, c = hand.position;
            float lab = (b - a).magnitude, lbc = (c - b).magnitude; if (lab < 1e-4f || lbc < 1e-4f) return;
            float lat = Mathf.Clamp((t - a).magnitude, Mathf.Abs(lab - lbc) + 0.02f, lab + lbc - 0.02f);
            var n = Vector3.Cross(c - a, b - a); if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(t - a, Vector3.up); n.Normalize();
            float cur = Vector3.Angle(a - b, c - b);
            float want = Mathf.Acos(Mathf.Clamp((lab * lab + lbc * lbc - lat * lat) / (2 * lab * lbc), -1f, 1f)) * Mathf.Rad2Deg;
            lo.rotation = Quaternion.AngleAxis(want - cur, n) * lo.rotation; // n=(c-a)×(b-a) 축으로 + 회전 = 팔꿈치가 펴짐
            up.rotation = Quaternion.FromToRotation(hand.position - a, t - a) * up.rotation;
            // 로컬 회전끼리 섞어야 부모·자식이 같이 자연스럽게 보간됨
            up.localRotation = Quaternion.Slerp(upL0, up.localRotation, w);
            lo.localRotation = Quaternion.Slerp(loL0, lo.localRotation, w);
        }
    }
}
