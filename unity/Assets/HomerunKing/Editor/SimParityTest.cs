// SimParityTest.cs — 웹 sim.js 와 C# 이식판이 같은 야구를 하는지 확인: CPU 대 CPU 9이닝 N경기 통계.
// 웹 기준값은 tools 의 node 스크립트로 같은 방식으로 뽑아 비교 (README 참고).
using System.Diagnostics;
using HomerunKing.Sim;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace HomerunKing.EditorTools
{
    public static class SimParityTest
    {
        [MenuItem("HomerunKing/Test/CPU 대 CPU 50경기 (웹 비교)")]
        public static void Run50() => Run(50);

        [MenuItem("HomerunKing/Test/결정적 비교 (seed 12345 이벤트 로그)")]
        public static void Deterministic()
        {
            Rnd.Mulberry(12345);
            bool hq = S.HQ; S.HQ = true; // [12-02] 웹 sim 도 같은 240Hz 서브스텝·땅볼 불규칙성 → HQ 켠 채로 비교
            var G = new Game();
            G.applySettings(new Msg { innings = 9, rules = "real" });
            G.addPlayer("h", "host"); G.players["h"].team = "spec";
            G.start();
            var sb = new System.Text.StringBuilder();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            double t = 0;
            while (G.phase != "over" && t < 7200) { G.tick(1.0 / 60); t += 1.0 / 60; foreach (var e in G.takeEvents()) sb.Append(e.e).Append('@').Append(e.at.ToString("0.00", inv)).Append('\n'); }
            sb.Append($"END {G.score[0]}-{G.score[1]} h{G.hits[0]}-{G.hits[1]} inn{G.inning}");
            System.IO.Directory.CreateDirectory("Captures");
            System.IO.File.WriteAllText("Captures/cs_ev.txt", sb.ToString());
            Rnd.Seed(System.Environment.TickCount); S.HQ = hq;
            Debug.Log("[SimParity] 결정적 로그 저장: Captures/cs_ev.txt");
        }

        public static void Run(int N)
        {
            var sw = Stopwatch.StartNew();
            bool hq = S.HQ; S.HQ = true; // [12-02] 웹도 HQ 물리
            double runs = 0, hits = 0, hr = 0, k = 0, bb = 0, pa = 0, errs = 0, sb = 0; int games = 0;
            for (int g = 0; g < N; g++)
            {
                var G = new Game();
                G.applySettings(new Msg { innings = 9, rules = "real" });
                G.addPlayer("h", "host"); G.players["h"].team = "spec";
                G.start();
                double t = 0;
                while (G.phase != "over" && t < 7200) { G.tick(1.0 / 60); t += 1.0 / 60; }
                games++; runs += G.score[0] + G.score[1]; hits += G.hits[0] + G.hits[1]; errs += G.errs[0] + G.errs[1];
                foreach (var s in G.stats.Values) { hr += s.hr; k += s.k; bb += s.bb; pa += s.pa; sb += s.sb; }
            }
            S.HQ = hq;
            string pg(double v) => (v / games).ToString("0.00");
            Debug.Log($"[SimParity] {{\"games\":{games},\"runsPG\":\"{pg(runs)}\",\"hitsPG\":\"{pg(hits)}\",\"hrPG\":\"{pg(hr)}\",\"kPct\":\"{k / pa * 100:0.0}\",\"bbPct\":\"{bb / pa * 100:0.0}\",\"paPG\":\"{pg(pa)}\",\"errPG\":\"{pg(errs)}\",\"sbPG\":\"{pg(sb)}\"}} {sw.Elapsed.TotalSeconds:0.0}s");
        }
    }
}
