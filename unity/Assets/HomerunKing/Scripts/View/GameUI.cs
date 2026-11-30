// GameUI.cs — 경기 HUD (중계 스타일): 점수판·이닝·주자·볼카운트, 메시지, 타이밍 바, 구종·게이지, 투수/타자 카드, 경기 종료 화면
using System.Linq;
using HomerunKing.Sim;
using UnityEngine;
using UnityEngine.UI;
using static HomerunKing.View.UIKit;

namespace HomerunKing.View
{
    public class GameUI : MonoBehaviour
    {
        public GameDirector D;
        Text awayN, homeN, awayS, homeS, inn, cnt, pc, msgBig, msgSmall, batCard, pitCard, help, pitchList, overTitle, overSub;
        Image[] bases = new Image[3], bDots = new Image[3], sDots = new Image[2], oDots = new Image[2], timing = new Image[3];
        RectTransform pitchPanel, gaugeFill, over; Image gaugeBg; CanvasGroup msgGroup; int lastMsgId = -1; float msgAt; ZoneView zone; Text toast;

        void Start()
        {
            var cv = Canvas("HUD"); var c = cv.transform;
            zone = ZoneView.Create(cv); // 스트라이크존: HUD 맨 뒤(다른 패널 아래)
            // ── 점수판 ──
            var sb = Box(c, "Scoreboard", new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -36), new Vector2(600, 112), Navy).transform;
            Box(sb, "GoldTop", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(600, 5), Gold);
            awayN = Label(sb, "AwayN", "", 34, White, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -10), new Vector2(130, 46));
            homeN = Label(sb, "HomeN", "", 34, White, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -58), new Vector2(130, 46));
            var scBg = Box(sb, "ScoreBg", new Vector2(0, 1), new Vector2(0, 1), new Vector2(150, -8), new Vector2(64, 98), new Color(1, 1, 1, 0.93f)).transform;
            awayS = Label(scBg, "AwayS", "0", 38, NavyD, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(64, 46));
            homeS = Label(scBg, "HomeS", "0", 38, NavyD, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(64, 46));
            inn = Label(sb, "Inning", "", 36, White, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(222, 0), new Vector2(90, 60));
            Box(sb, "Sep", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(318, 0), new Vector2(2, 80), new Color(1, 1, 1, 0.25f));
            var dia = Rect(sb, "Bases", new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(380, 2), new Vector2(100, 100));
            Vector2[] bp = { new Vector2(28, -6), new Vector2(0, 22), new Vector2(-28, -6) }; // 1·2·3루
            for (int i = 0; i < 3; i++) { bases[i] = Box(dia, $"B{i + 1}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), bp[i], new Vector2(26, 26), new Color(1, 1, 1, 0.18f)); bases[i].transform.localRotation = Quaternion.Euler(0, 0, 45); bases[i].gameObject.AddComponent<Outline>().effectColor = new Color(1, 1, 1, 0.8f); }
            cnt = Label(sb, "Count", "0-0", 36, White, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(448, -8), new Vector2(80, 46));
            for (int i = 0; i < 2; i++) { oDots[i] = Box(sb, $"O{i}", new Vector2(0, 1), new Vector2(0, 1), new Vector2(452 + i * 26, -66), new Vector2(18, 18), new Color(1, 1, 1, 0.2f)); }
            pc = Label(sb, "PC", "", 26, Dim, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -60), new Vector2(90, 40));
            // ── 메시지 ──
            var mg = Rect(c, "Msg", new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 200)); msgGroup = mg.gameObject.AddComponent<CanvasGroup>();
            msgBig = Label(mg, "Big", "", 92, White, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1200, 120));
            var sh = msgBig.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.6f); sh.effectDistance = new Vector2(3, -4);
            msgSmall = Label(c, "Small", "", 34, White, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.86f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 50));
            msgSmall.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.7f);
            // ── 타이밍 바 ──
            var tb = Rect(c, "Timing", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 54), new Vector2(540, 46));
            string[] tn = { "EARLY", "PERFECT", "LATE" };
            for (int i = 0; i < 3; i++) { timing[i] = Box(tb, tn[i], new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(i * 180, 0), new Vector2(178, 46), Navy); Label(timing[i].transform, "T", tn[i], 24, White, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(178, 46)); }
            // ── 투수/타자 카드 ──
            var pcB = Box(c, "PitcherCard", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 40), new Vector2(420, 96), Navy).transform;
            Box(pcB, "Gold", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(56, 96), Gold);
            Label(pcB, "P", "P", 40, NavyD, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(56, 96));
            pitCard = Label(pcB, "Info", "", 28, White, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(72, 0), new Vector2(340, 90), FontStyle.Normal);
            var bcB = Box(c, "BatterCard", new Vector2(0, 0), new Vector2(0, 0), new Vector2(40, 40), new Vector2(420, 96), Navy).transform;
            Box(bcB, "Gold", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(56, 96), Gold);
            Label(bcB, "B", "B", 40, NavyD, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(56, 96));
            batCard = Label(bcB, "Info", "", 28, White, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(72, 0), new Vector2(340, 90), FontStyle.Normal);
            // ── 구종·게이지 (내가 투수일 때) ──
            pitchPanel = Box(c, "PitchPanel", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-40, 40), new Vector2(330, 380), Navy).rectTransform;
            pitchList = Label(pitchPanel, "List", "", 30, White, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -20), new Vector2(290, 300), FontStyle.Normal);
            gaugeBg = Box(c, "Gauge", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 130), new Vector2(600, 26), NavyD);
            Box(gaugeBg.transform, "Perfect", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(600 * 0.8f / 1.15f, 0), new Vector2(600 * 0.18f / 1.15f, 26), new Color(0.2f, 0.85f, 0.4f, 0.6f));
            gaugeFill = Box(gaugeBg.transform, "Fill", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(0, 18), Gold).rectTransform;
            toast = Label(c, "Toast", "", 30, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.8f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 50));
            toast.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.7f);
            help = Label(c, "Help", "", 22, Dim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(1400, 30), FontStyle.Normal);
            // ── 경기 종료 ──
            over = Box(c, "Over", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10), new Color(0.02f, 0.04f, 0.1f, 0.82f)).rectTransform; Fill(over);
            overTitle = Label(over, "Title", "", 96, White, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 130));
            overSub = Label(over, "Sub", "", 40, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 60));
            Button(over, "Again", "다시 하기", new Vector2(0.5f, 0.32f), new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(360, 84), () => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name));
            Button(over, "Menu", "메뉴로", new Vector2(0.5f, 0.32f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(360, 84), () => UnityEngine.SceneManagement.SceneManager.LoadScene("Menu"));
            over.gameObject.SetActive(false);
        }

        static Color On(int kind) => kind == 0 ? new Color32(80, 200, 120, 255) : kind == 1 ? new Color32(250, 200, 60, 255) : new Color32(235, 80, 70, 255);
        void Update()
        {
            var G = D != null ? D.G : null; if (G == null || G.phase == "lobby") return;
            var a = Clubs.clubOf(G.set.clubs[0]); var h = Clubs.clubOf(G.set.clubs[1]);
            awayN.text = a.@short; homeN.text = h.@short; awayS.text = G.score[0].ToString(); homeS.text = G.score[1].ToString();
            bool derby = G.mode == "derby";
            inn.text = derby ? "연습" : $"{(G.half == 0 ? "▲" : "▼")}{G.inning}";
            cnt.text = $"{G.balls}-{G.strikes}";
            for (int i = 0; i < 2; i++) oDots[i].color = i < G.outs ? On(2) : new Color(1, 1, 1, 0.2f);
            var occ = new bool[3]; foreach (var r in G.alive()) { int k = r.b == r.target ? r.target : -1; if (k >= 1 && k <= 3) occ[k - 1] = true; }
            for (int i = 0; i < 3; i++) bases[i].color = occ[i] ? Gold : new Color(1, 1, 1, 0.12f);
            var st = G.fielders.Count > 0 ? G.stamina() : null; pc.text = st != null ? $"P {st.pc}" : "";
            // 메시지: 큰 건 가운데 1.8초, 작은 건 위쪽
            if (G.msgId != lastMsgId) { lastMsgId = G.msgId; msgAt = Time.time; msgBig.text = G.msgBig ? G.msg : ""; msgSmall.text = G.msgBig ? "" : G.msg; if (G.msgBig) Sfx.Play("ui_cue", 0.35f, 0); }
            float age = Time.time - msgAt; msgGroup.alpha = Mathf.Clamp01(2.2f - age); msgBig.transform.localScale = Vector3.one * (1 + 0.25f * Mathf.Exp(-age * 9));
            msgSmall.color = new Color(1, 1, 1, Mathf.Clamp01(2.6f - age));
            // 스트라이크존 (웹: 타석 1 · 투구 중 0.9 / 투수 0.85 / 그 밖 0.6)
            bool pitchPh = G.phase == "pitch" || G.phase == "pitching" || (G.phase == "result" && G.ball == null && G.pitch != null && G.pitch.res != "hit");
            if (pitchPh && D.cam != null) { var z = G.zoneNow(); zone.Show(D.cam, -(float)z.x1, -(float)z.x0, (float)z.y0, (float)z.y1, D.myBat ? (G.phase == "pitching" ? 1f : 0.9f) : G.pitcherCtrl() == GameDirector.ME ? 0.85f : 0.6f); }
            else zone.Hide();
            float tg = Time.time - D.toastAt; toast.text = tg < 2.2f ? D.toast : ""; toast.color = new Color(UIKit.Gold.r, UIKit.Gold.g, UIKit.Gold.b, Mathf.Clamp01(2.2f - tg) * 2);
            // 타이밍 바
            float ta = Time.time - D.lastTimingAt;
            for (int i = 0; i < 3; i++) { bool hit = ta < 1.4f && ((i == 0 && D.lastTiming == "EARLY") || (i == 1 && D.lastTiming == "PERFECT") || (i == 2 && D.lastTiming == "LATE")); timing[i].color = hit ? Gold : Navy; }
            timing[0].transform.parent.gameObject.SetActive(D.myBat);
            // 카드
            var cp = G.mode == "game" ? G.curPitcher() : default;
            pitCard.text = G.mode == "game" ? $"<b>{cp.name}</b>\n투구 {cp.pc}  ·  삼진 {cp.k}  ·  볼넷 {cp.bb}" : "타격 연습";
            var bs = G.batter != null ? G.statList().FirstOrDefault(s => s.name == G.batter.name) : null;
            batCard.text = G.batter != null ? $"<b>{G.batter.name}</b>{(G.batter.slot > 0 ? $"  {G.batter.slot}번" : "")}\n오늘 {(bs != null ? $"{bs.h}안타 {bs.hr}홈런" : "첫 타석")}  ·  {(G.batter.h == 1 ? "우타" : "좌타")}" : "";
            // 투구 UI
            bool myPitch = !D.myBat && G.phase == "pitch" && G.pitcherCtrl() == GameDirector.ME;
            pitchPanel.gameObject.SetActive(myPitch); gaugeBg.gameObject.SetActive(myPitch && D.gauge >= 0);
            if (myPitch) pitchList.text = "<b>구종</b>\n" + string.Join("\n", S.PITCH_KEYS.Select((k, i) => (k == D.pitchKey ? "<color=#d4a83a>▶ " : "   ") + $"{i + 1}  {S.PITCHES[k].name}" + (k == D.pitchKey ? "</color>" : "")));
            if (D.gauge >= 0) gaugeFill.sizeDelta = new Vector2(600 * D.gauge / 1.15f, 18);
            help.text = D.myBat ? "마우스 = 타격 커서 · 좌클릭/Space = 정타 · 우클릭 = 강타 · B = 번트 · R = 도루 · V = 시점"
                : myPitch ? "1~6 구종 · 마우스로 코스 · 클릭 = 게이지 시작 · 초록에서 다시 클릭 = 투구 · Q = 견제" : "수비는 자동";
            // 경기 종료
            if (G.phase == "over" && !over.gameObject.activeSelf)
            {
                over.gameObject.SetActive(true);
                bool win = G.winner == "away"; // 나는 원정
                overTitle.text = G.winner == null ? "무승부" : win ? "승리!" : "패배";
                overSub.text = $"{a.@short} {G.score[0]} : {G.score[1]} {h.@short}" + (G.walkoff ? "  · 끝내기" : "");
            }
        }
    }
}
