// MotionProbe.cs — 선수 움직임 '끊김' 계측 (CPU 대 CPU 자동 경기에서만 붙음)
//  매 프레임 선수마다: 위치 순간이동(한 프레임에 너무 멀리), 급회전, 애니메이터 상태가 너무 자주 바뀜(0.3초 안 재전환),
//  달리기 발 미끄러짐(실제 이동 속도 vs 애니메이션 Speed), 전환 중 다른 전환으로 끊기는 것 → 20초마다 요약 로그
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HomerunKing.View
{
    // 스크립트 구간 시간 (점검용)
    public static class Perf
    {
        public static bool On; static readonly Dictionary<string, double> ms = new Dictionary<string, double>();
        public static void Add(string k, double v) { if (On) ms[k] = (ms.TryGetValue(k, out var o) ? o : 0) + v; }
        public static string Take(float frames) { var s = string.Join(" · ", ms.Select(kv => $"{kv.Key} {kv.Value / Mathf.Max(1, frames):0.00}ms")); ms.Clear(); return s; }
    }
    public class MotionProbe : MonoBehaviour
    {
        public GameDirector D;
        class Rec { public Vector3 pos; public float yaw; public int state; public float stateAt; public bool has; }
        readonly Dictionary<PlayerMotor, Rec> recs = new Dictionary<PlayerMotor, Rec>();
        readonly Dictionary<string, int> count = new Dictionary<string, int>();
        readonly Dictionary<string, List<string>> samples = new Dictionary<string, List<string>>();
        float t0, frames, slowFrames; float sumSlide, nSlide;
        void Start() { t0 = Time.time; Perf.On = true; }
        readonly Dictionary<string, (float sum, int n, float max)> phaseDt = new Dictionary<string, (float, int, float)>();
        void Add(string k, string s) { count[k] = (count.TryGetValue(k, out var c) ? c : 0) + 1; if (!samples.TryGetValue(k, out var l)) samples[k] = l = new List<string>(); if (l.Count < 6) l.Add(s); }
        void LateUpdate()
        {
            if (D == null || D.G == null || Time.timeScale == 0) return;
            float dt = Time.deltaTime; if (dt <= 0) return; frames++; if (dt > 1 / 40f) slowFrames++;
            string ph = D.G.phase;
            { var e = phaseDt.TryGetValue(ph, out var v) ? v : (0f, 0, 0f); phaseDt[ph] = (e.Item1 + dt, e.Item2 + 1, Mathf.Max(e.Item3, dt)); }
            foreach (var m in FindObjectsByType<PlayerMotor>(FindObjectsSortMode.None))
            {
                if (!m.isActiveAndEnabled) { recs.Remove(m); continue; }
                var a = m.GetComponent<Animator>(); var tr = m.transform; var info = a.GetCurrentAnimatorStateInfo(0);
                if (!recs.TryGetValue(m, out var r)) { recs[m] = new Rec { pos = tr.position, yaw = tr.eulerAngles.y, state = info.shortNameHash, stateAt = Time.time, has = true }; continue; }
                float d = Vector3.Distance(new Vector3(tr.position.x, 0, tr.position.z), new Vector3(r.pos.x, 0, r.pos.z));
                string who = $"{m.name}({m.State}) {ph}";
                if (d > 0.3f && d / dt > 12f) Add("순간이동", $"{who} {d:0.00}m/{dt * 1000:0}ms");
                float dy = Mathf.Abs(Mathf.DeltaAngle(r.yaw, tr.eulerAngles.y)); if (dy / dt > 720f && dy > 15f) Add("급회전", $"{who} {dy:0}°");
                if (info.shortNameHash != r.state)
                {
                    if (Time.time - r.stateAt < 0.3f) Add("상태 재전환<0.3s", $"{who}");
                    r.state = info.shortNameHash; r.stateAt = Time.time;
                }
                // 발 미끄러짐: 실제 지면 속도와 애니메이션 Speed 차이 (달리는 중만)
                float real = d / dt, sp = a.GetFloat(PlayerMotor.P_SPEED);
                if (real > 1.5f) { sumSlide += Mathf.Abs(real - sp); nSlide++; if (Mathf.Abs(real - sp) > 2.5f) Add("속도 불일치>2.5", $"{who} 실제 {real:0.0} 애니 {sp:0.0} 모터 {m.Speed:0.0} 활성 {a.isActiveAndEnabled} 컨트롤러 {(a.runtimeAnimatorController ? a.runtimeAnimatorController.name : "없음")} 동작중 {m.InAction}"); }
                r.pos = tr.position; r.yaw = tr.eulerAngles.y;
            }
            if (Time.time - t0 > 20f) Report();
        }
        void Report()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"[Motion] {Time.time - t0:0}초 · 프레임 {frames} (느린 {slowFrames}) · 달리기 속도 차 평균 {(nSlide > 0 ? sumSlide / nSlide : 0):0.00}m/s\n");
            foreach (var kv in count.OrderByDescending(k => k.Value)) sb.Append($"  {kv.Key}: {kv.Value}회 — 예: {string.Join(" | ", samples[kv.Key])}\n");
            if (count.Count == 0) sb.Append("  이상 없음\n");
            sb.Append("  프레임(단계별 평균/최대 ms): " + string.Join(" · ", phaseDt.Select(kv => $"{kv.Key} {kv.Value.sum / kv.Value.n * 1000:0.0}/{kv.Value.max * 1000:0}")) + "\n");
            sb.Append("  스크립트: " + Perf.Take(frames) + "\n"); phaseDt.Clear();
            Debug.Log(sb.ToString());
            count.Clear(); samples.Clear(); t0 = Time.time; frames = slowFrames = 0; sumSlide = nSlide = 0;
        }
    }
}
