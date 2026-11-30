// Tween.cs — UI 애니메이션 도우미 (코루틴 없이 Update 하나로). 일시정지(timeScale 0) 중에도 움직이도록 unscaled 시간
//  Tween.Run(지연, 길이, t => ..., 이징) · Slide/Fade/Pop 같은 자주 쓰는 모양
using System;
using System.Collections.Generic;
using UnityEngine;

namespace HomerunKing.View
{
    public class Tween : MonoBehaviour
    {
        class Job { public float start, dur; public Action<float> f; public Func<float, float> ease; public Action done; public object owner; }
        static Tween I; readonly List<Job> jobs = new List<Job>(), add = new List<Job>();
        static Tween Get() { if (I) return I; var g = new GameObject("Tween"); DontDestroyOnLoad(g); return I = g.AddComponent<Tween>(); }

        public static void Run(float delay, float dur, Action<float> f, Func<float, float> ease = null, Action done = null, object owner = null)
        {
            var t = Get(); if (owner != null) Kill(owner);
            var j = new Job { start = Time.unscaledTime + delay, dur = Mathf.Max(0.0001f, dur), f = f, ease = ease ?? OutCubic, done = done, owner = owner };
            if (delay <= 0) f(j.ease(0)); t.add.Add(j);
        }
        public static void Kill(object owner) { if (!I || owner == null) return; I.jobs.RemoveAll(j => j.owner == owner); I.add.RemoveAll(j => j.owner == owner); }
        void Update()
        {
            if (add.Count > 0) { jobs.AddRange(add); add.Clear(); }
            float now = Time.unscaledTime;
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                var j = jobs[i]; if (now < j.start) continue;
                float u = Mathf.Clamp01((now - j.start) / j.dur);
                try { j.f(j.ease(u)); } catch (Exception e) { Debug.LogException(e); jobs.RemoveAt(i); continue; }
                if (u >= 1) { jobs.RemoveAt(i); j.done?.Invoke(); }
            }
        }

        // ── 이징 ──
        public static float Linear(float t) => t;
        public static float OutCubic(float t) { t = 1 - t; return 1 - t * t * t; }
        public static float InCubic(float t) => t * t * t;
        public static float InOutCubic(float t) => t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2;
        public static float OutBack(float t) { const float c1 = 1.70158f, c3 = c1 + 1; return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2); }
        public static float OutExpo(float t) => t >= 1 ? 1 : 1 - Mathf.Pow(2, -10 * t);
        public static float InExpo(float t) => t <= 0 ? 0 : Mathf.Pow(2, 10 * t - 10);

        // ── 자주 쓰는 모양 ──
        // 옆에서 밀려 들어오기 (from: 시작 오프셋)
        public static void SlideIn(RectTransform r, Vector2 from, float delay = 0, float dur = 0.45f, CanvasGroup g = null)
        {
            var to = r.anchoredPosition; r.anchoredPosition = to + from; if (g) g.alpha = 0;
            Run(delay, dur, k => { r.anchoredPosition = to + from * (1 - k); if (g) g.alpha = Mathf.Clamp01(k * 2); }, OutExpo, null, r);
        }
        public static void SlideOut(RectTransform r, Vector2 to, float delay = 0, float dur = 0.3f, CanvasGroup g = null, Action done = null)
        {
            var from = r.anchoredPosition;
            Run(delay, dur, k => { r.anchoredPosition = from + to * k; if (g) g.alpha = 1 - k; }, InCubic, () => { r.anchoredPosition = from; done?.Invoke(); }, r);
        }
        public static void Pop(Transform t, float from = 1.25f, float dur = 0.35f) { Run(0, dur, k => t.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1, k), OutBack, null, t); }
        public static void Fade(CanvasGroup g, float to, float dur = 0.25f, float delay = 0) { float a0 = g.alpha; Run(delay, dur, k => g.alpha = Mathf.Lerp(a0, to, k), OutCubic, null, g); }
    }
}
