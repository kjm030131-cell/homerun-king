// 홈런왕 — 타격 1:1 장면 컨트롤러 (세로 슬라이스)
// 흐름: 대기 → 투수 와인드업 → 릴리스 → 공 비행(구종별 휨) → 스윙 판정 → 타구 비행(항력·양력) → 결과 → 다음 투구
// 조작: 마우스 = 타격 커서(PCI) · 좌클릭/Space = 정타 · 우클릭/Shift+Space = 강타
using UnityEngine;
using UnityEngine.InputSystem;

namespace HomerunKing
{
    public class AtBatController : MonoBehaviour
    {
        [Header("장면 참조")]
        public Animator pitcher, batter, catcher, umpire;
        public Transform ball, pci;
        public Camera cam;

        [Header("타이밍")]
        public float idleTime = 1.6f;
        [Tooltip("와인드업 시작부터 손에서 공이 떠나기까지(초) — 투구 애니메이션의 릴리스 프레임에 맞춤")]
        public float releaseAt = 1.55f;

        enum Phase { Idle, Windup, Pitch, Batted, Result }
        Phase phase = Phase.Idle;
        float t0;
        PitchPath path;
        float swingAt = -1f; bool swingPower;
        BallState fly;
        ContactResult last;
        string msg = "", sub = "";
        int balls, strikes, outs, hits, hr;
        float bestDist;
        Vector2 cursor;

        static readonly int SwingHash = Animator.StringToHash("Swing");
        static readonly int PitchHash = Animator.StringToHash("Pitch");

        void Start() { ResetBall(); t0 = Time.time; }

        void Update()
        {
            UpdateCursor();
            float t = Time.time - t0;
            switch (phase)
            {
                case Phase.Idle:
                    if (t > idleTime) { phase = Phase.Windup; t0 = Time.time; if (pitcher) pitcher.SetTrigger(PitchHash); msg = ""; }
                    break;
                case Phase.Windup:
                    ball.position = HandPos();
                    if (t >= releaseAt) StartPitch();
                    break;
                case Phase.Pitch: UpdatePitch(t); break;
                case Phase.Batted: UpdateBatted(); break;
                case Phase.Result:
                    if (t > 2.4f) { ResetBall(); phase = Phase.Idle; t0 = Time.time; }
                    break;
            }
        }

        Vector3 HandPos() => pitcher ? pitcher.transform.position + Vector3.up * 1.8f + pitcher.transform.right * -0.4f : Pitches.Release;

        void UpdateCursor()
        {
            if (!cam || Mouse.current == null) return;
            Ray r = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (Mathf.Abs(r.direction.z) > 1e-4f)
            {
                float k = (0f - r.origin.z) / r.direction.z; // 홈플레이트 평면(z = 0)
                Vector3 p = r.origin + r.direction * k;
                cursor = new Vector2(Mathf.Clamp(p.x, -0.6f, 0.6f), Mathf.Clamp(p.y, 0.2f, 1.5f));
            }
            if (pci) pci.position = new Vector3(cursor.x, cursor.y, 0f);

            bool click = Mouse.current.leftButton.wasPressedThisFrame || (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame);
            bool power = Mouse.current.rightButton.wasPressedThisFrame || (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && Keyboard.current.leftShiftKey.isPressed);
            if ((click || power) && swingAt == -1f && phase == Phase.Pitch)
            {
                swingAt = Time.time; swingPower = power;
                if (batter) batter.SetTrigger(SwingHash);
            }
        }

        void StartPitch()
        {
            var type = Pitches.All[Random.Range(0, Pitches.All.Length)];
            // 존 안 65% · 바깥 35%
            Vector2 tgt = Random.value < 0.65f
                ? new Vector2(Random.Range(Field.Zone.xMin, Field.Zone.xMax), Random.Range(Field.Zone.yMin, Field.Zone.yMax))
                : new Vector2(Random.Range(-0.55f, 0.55f), Random.Range(0.25f, 1.35f));
            path = new PitchPath(type, tgt);
            phase = Phase.Pitch; t0 = Time.time; swingAt = -1f;
            sub = $"{type.name} {type.kmh + Random.Range(-3f, 3f):0}km/h";
        }

        void UpdatePitch(float t)
        {
            float u = t / path.duration;
            ball.position = path.At(Mathf.Min(u, 1.15f));
            if (u > 1.15f) u = 1.15f;
            // 스윙 판정: 공이 홈에 오는 시각과 스윙 시각의 차
            if (swingAt >= 0)
            {
                float arrive = t0 + path.duration;
                float swingContact = swingAt + 0.12f; // 스윙 시작 → 배트가 존에 닿기까지
                if (Time.time >= Mathf.Min(arrive, swingContact) + 0.02f || u >= 1f)
                {
                    var tg = path.Target;
                    last = BattingModel.Swing(swingContact - arrive, new Vector2(tg.x - cursor.x, tg.y - cursor.y), swingPower);
                    swingAt = -2f; // 이번 투구 판정 끝
                    if (last.contact) View.Sfx.Play(last.foul ? "bat_tip" : last.quality > 0.8f ? "bat_perfect" : last.quality > 0.5f ? "bat_good" : "bat_weak", 1f, 0.03f);
                    else View.Sfx.Play("mitt_pop", 0.9f);
                    if (last.contact) { fly = BallPhysics.Launch(new Vector3(tg.x, tg.y, 0.2f), last.ev, last.launch, last.spray); phase = Phase.Batted; t0 = Time.time; msg = last.foul ? "파울" : ""; return; }
                    msg = "헛스윙"; strikes++;
                }
            }
            if (u >= 1.12f)
            {
                if (swingAt != -2f)
                {
                    View.Sfx.Play("mitt_pop", 1f);
                    var tg = path.Target;
                    bool strike = Field.Zone.Contains(new Vector2(tg.x, tg.y));
                    if (strike) { strikes++; msg = "스트라이크"; } else { balls++; msg = "볼"; }
                }
                CountCheck();
                phase = Phase.Result; t0 = Time.time;
            }
        }

        void UpdateBatted()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < 4; i++) BallPhysics.Step(ref fly, dt / 4f);
            ball.position = fly.pos;
            float r = new Vector2(fly.pos.x, fly.pos.z).magnitude, phi = Field.Phi(fly.pos);
            bool fair = Mathf.Abs(phi) <= Field.Foul;
            if (fair && r >= Field.FenceR(phi) && fly.pos.y > Field.WallHeight) { End($"홈런! {r:0}m", true); hr++; hits++; View.Sfx.Play("crowd_cheer", 1f, 0.02f); View.Sfx.Swell(0.9f, 4f); return; }
            if (fly.pos.y <= 0.0f)
            {
                if (!fair || last.foul) { if (strikes < 2) strikes++; End("파울", false); return; }
                // 간이 결과: 비거리·발사각으로 안타/아웃 (수비수 AI 이식 전 임시)
                bool hit = (r > 70f && last.launch > 10f) || (last.launch < 12f && last.ev > 36f) || Random.value < 0.25f;
                View.Sfx.Play(Field.Phi(fly.pos) != 0 && r > 28 ? "bounce_grass" : "bounce_dirt", 0.7f);
                if (hit) { View.Sfx.Play("crowd_cheer", 0.45f); hits++; End(r > 90f ? $"2루타 {r:0}m" : $"안타 {r:0}m", true); }
                else { outs++; End(last.launch > 25f ? "뜬공 아웃" : last.launch < 5f ? "땅볼 아웃" : "직선타 아웃", true); }
            }
        }

        void End(string m, bool pa)
        {
            msg = m; sub = last.ToString();
            bestDist = Mathf.Max(bestDist, new Vector2(fly.pos.x, fly.pos.z).magnitude);
            if (pa) { balls = strikes = 0; if (outs >= 3) outs = 0; }
            phase = Phase.Result; t0 = Time.time;
        }

        void CountCheck()
        {
            if (strikes >= 3) { outs++; msg = "삼진!"; View.Sfx.Play("crowd_groan", 0.5f); balls = strikes = 0; }
            if (balls >= 4) { msg = "볼넷"; balls = strikes = 0; }
            if (outs >= 3) outs = 0;
        }

        void ResetBall() { swingAt = -1f; if (ball) ball.position = HandPos(); }

        void OnGUI()
        {
            var big = new GUIStyle(GUI.skin.label) { fontSize = 42, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var small = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            var hud = new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 12, 8, 8) };
            GUI.Box(new Rect(16, 16, 300, 64), $"B {balls}  S {strikes}  O {outs}\n안타 {hits} · 홈런 {hr} · 최장 {bestDist:0}m", hud);
            if (!string.IsNullOrEmpty(msg)) GUI.Label(new Rect(0, Screen.height * 0.22f, Screen.width, 60), msg, big);
            if (!string.IsNullOrEmpty(sub)) GUI.Label(new Rect(0, Screen.height * 0.22f + 56, Screen.width, 30), sub, small);
            GUI.Label(new Rect(0, Screen.height - 36, Screen.width, 30), "마우스 = 타격 커서 · 좌클릭/Space = 정타 · 우클릭 = 강타", small);
        }
    }
}
