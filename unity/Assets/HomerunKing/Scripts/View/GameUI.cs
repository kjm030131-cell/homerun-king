// GameUI.cs — 경기 HUD. 웹판 client/ui/hud.js · announce.js · index.html(#hud CSS) 를 그대로 옮김 (1280px 웹 → 1920 기준 ×1.5)
//  왼쪽 위: 스코어버그(엠블럼·점수·이닝·주자·B/S/O·규칙) + 매치업(타자·투수 체력·바람·ABS)
//  오른쪽 위: 내 역할 · 상황 도움말 카드 / 가운데 위: 와인드업 신호 · 구종 · ABS 챌린지 / 가운데: 결과 배너(최소 표시 시간 큐) · 피드백
//  아래: 조작 안내(키 칩) · 캐스터 자막 / 오른쪽 아래: 구종 막대 · 타구 정보 · 미니맵 · ABS 판정 카드 / 왼쪽 아래: 스윙 분석
//  그 밖: 타석 소개 · 이닝 종료 카드 · 홈런 패널 · 투구 게이지 · PCI 커서 · 스트라이크존 · 경기 결과 화면
//  금지(HANDOFF 0-3): 공이 올 위치를 미리 보여주는 것. 여기 그리는 건 내 커서·타이밍·이미 지나간 공의 판정뿐
using System.Collections.Generic;
using System.Linq;
using HomerunKing.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static HomerunKing.View.UIKit;

namespace HomerunKing.View
{
    public class GameUI : MonoBehaviour
    {
        public GameDirector D;
        Game G => D != null ? D.G : null;
        const float TOP = 21, SIDE = 21;
        Canvas cv; RectTransform root; float K => cv ? cv.scaleFactor : 1;

        void Start()
        {
            cv = Canvas("HUD"); root = (RectTransform)cv.transform;
            zone = ZoneView.Create(cv);
            BuildPci(); BuildBug(); BuildMatchup(); BuildRole(); BuildCoach(); BuildCue(); BuildPtype(); BuildChal();
            BuildSwa(); BuildHitInfo(); BuildPitchBar(); BuildGauge(); BuildMinimap(); BuildAbs(); BuildBunt();
            BuildHint(); BuildCast(); BuildWalkup(); BuildInnCard(); BuildHrCard(); BuildBanner(); BuildFb(); BuildToast(); BuildAbsRev(); BuildOver(); BuildPause(); BuildImpact();
            muG = mu.gameObject.AddComponent<CanvasGroup>(); muG.blocksRaycasts = false; roleG = roleBg.gameObject.AddComponent<CanvasGroup>(); roleG.blocksRaycasts = false;
            // 화면이 열리면(메뉴 전환이 걷힌 뒤) 점수판·매치업·역할이 차례로 밀려 들어옴
            Tween.SlideIn(bug, new Vector2(-560, 0), 0.9f, 0.6f, bugG); Tween.SlideIn(mu, new Vector2(-420, 0), 1.05f, 0.6f, muG); Tween.SlideIn(roleBg.rectTransform, new Vector2(320, 0), 1.0f, 0.6f, roleG);
            if (D != null) { D.onImpact += Impact; D.onEvent += OnEv; D.onSwing += OnSwing; D.onPitchSent += OnPitchSent; D.onFeedback += Feedback; }
        }
        void OnDestroy() { if (D != null) { D.onImpact -= Impact; D.onEvent -= OnEv; D.onSwing -= OnSwing; D.onPitchSent -= OnPitchSent; D.onFeedback -= Feedback; } }

        // ═════════ 공통 ═════════
        string myTeam => G != null && G.players.TryGetValue(GameDirector.ME, out var p) ? p.team : "away";
        bool Offense => G != null && G.batTeam == myTeam;
        bool MyPitcher => G != null && G.pitcherCtrl() == GameDirector.ME;
        bool Derby => G != null && G.mode == "derby";
        int ClubOf(int side) => G.set.clubs[side];
        static readonly Color DimLine = new Color(1, 1, 1, 0.08f);
        static void SetA(CanvasGroup g, float a) { if (g && !Mathf.Approximately(g.alpha, a)) g.alpha = a; }
        static CanvasGroup Group(RectTransform r) { var g = r.gameObject.AddComponent<CanvasGroup>(); g.blocksRaycasts = false; g.interactable = false; g.alpha = 0; return g; }
        static void On(Component c, bool on) { if (c && c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }
        static void SetT(Text t, string s) { if (t.text != s) t.text = s; }
        // 세로 띠 (CSS border-left/right)
        static Image VBar(RectTransform p, bool right, float w, Color c) { var r = Rect(p, right ? "br" : "bl", new Vector2(right ? 1 : 0, 0), new Vector2(right ? 1 : 0, 0.5f), Vector2.zero, new Vector2(w, 0)); r.anchorMax = new Vector2(right ? 1 : 0, 1); r.sizeDelta = new Vector2(w, 0); return Img(r, c); }
        // 테두리 선 4개 (CSS border)
        static void Frame(RectTransform p, float w, Color c)
        {
            var f = Rect(p, "frame", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(f);
            void E(Vector2 a0, Vector2 a1, Vector2 size) { var r = Rect(f, "e", a0, new Vector2(0.5f, 0.5f), Vector2.zero, size); r.anchorMin = a0; r.anchorMax = a1; r.sizeDelta = size; r.anchoredPosition = Vector2.zero; Img(r, c); }
            E(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, w)); E(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, w)); E(new Vector2(0, 0), new Vector2(0, 1), new Vector2(w, 0)); E(new Vector2(1, 0), new Vector2(1, 1), new Vector2(w, 0));
        }
        static void Clear(RectTransform p) { for (int i = p.childCount - 1; i >= 0; i--) { var c = p.GetChild(i); c.SetParent(null, false); Destroy(c.gameObject); } }

        // ═════════ PCI 커서 · 투수 조준 링 · 존 ═════════
        ZoneView zone; PciGraphic pci; RectTransform pciR; Image aimRing;
        void BuildPci()
        {
            pciR = Rect(root, "PCI", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10)); Img(pciR, Color.white); pci = pciR.gameObject.AddComponent<PciGraphic>(); pci.line = 3.5f;
            aimRing = Box(root, "Aim", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42, 42), Hex("#ff8a3d")); aimRing.sprite = Ring;
        }
        void UpdatePci()
        {
            bool pitchPh = G.phase == "pitch" || G.phase == "pitching";
            var cam = D.cam; var c = new Vector3(D.cursor.x, D.cursor.y, 0); var sc = cam.WorldToScreenPoint(c);
            bool showPci = D.myBat && pitchPh && sc.z > 0 && G.phase != "over";
            On(pci, showPci);
            if (showPci)
            {
                bool bunt = G.buntStance; double ease = G.humanEase("contact");
                float RX = bunt ? 0.19f : (float)(S.PCI["contact"].RX * ease), RY = bunt ? 0.19f : (float)(S.PCI["contact"].RY * ease);
                var ex = cam.WorldToScreenPoint(c + new Vector3(RX, 0, 0)); var ey = cam.WorldToScreenPoint(c + new Vector3(0, RY, 0));
                float rx = Mathf.Abs(ex.x - sc.x) / K, ry = Mathf.Abs(ey.y - sc.y) / K;
                bool hot = false; var p = G.pitch;
                if (G.phase == "pitching" && p != null && !p.swung && G.now > p.t0 && Settings.Assist == 1) hot = System.Math.Abs(G.now - p.arrive) < (bunt ? 0.3 : S.PCI["contact"].W * ease) * 0.55;
                pciR.anchoredPosition = new Vector2(sc.x / K, sc.y / K); pciR.sizeDelta = new Vector2(rx * 2 + 8, ry * 2 + 8);
                pci.ticks = !bunt; pci.line = Mathf.Clamp(rx * 0.06f, 2.5f, 5);
                pci.Set(rx, ry, hot ? Hex("#4fd18b") : bunt ? Hex("#9fd0ff") : Color.white, hot ? 0.95f : 0.6f);
            }
            bool aim = MyPitcher && G.phase == "pitch" && !D.myBat && sc.z > 0; On(aimRing, aim);
            if (aim) aimRing.rectTransform.anchoredPosition = new Vector2(sc.x / K, sc.y / K);
            // 스트라이크존 (웹: 타석 1 · 투구 중 0.9 / 투수 0.85 / 그 밖 0.6)
            bool zonePh = pitchPh || (G.phase == "result" && G.ball == null && G.pitch != null && G.pitch.res != "hit");
            if (zonePh && cam != null) { var z = G.zoneNow(); zone.Show(cam, -(float)z.x1, -(float)z.x0, (float)z.y0, (float)z.y1, D.myBat ? (G.phase == "pitching" ? 1f : 0.9f) : MyPitcher ? 0.85f : 0.6f); }
            else zone.Hide();
        }

        // ═════════ 스코어버그 ═════════
        RectTransform bug; Text[] tName = new Text[2], tScore = new Text[2]; Image[] scoreBox = new Image[2]; RectTransform[] em = new RectTransform[2]; Image[] stripe = new Image[2]; Poly[] rowBg = new Poly[2]; CanvasGroup bugG, muG, roleG;
        Text innN, innH; Image[] bases = new Image[3]; Image[][] dots = new Image[3][]; Poly rulesTag; Text rulesT; float[] flashAt = { -9, -9 }; float[] pulseAt = { -9, -9, -9 };
        int[] lastSc = { 0, 0 }; int[] lastCnt = { 0, 0, 0 };
        void BuildBug()
        {
            bug = TL(root, "Bug", SIDE, TOP, 497, 96); DropShadow(bug, 30, 12, 0.5f);
            for (int i = 0; i < 2; i++)
            {
                var row = TL(bug, i == 0 ? "Away" : "Home", 0, i * 48, 224, 48); rowBg[i] = Poly(row, Color.white); rowBg[i].horizontal = true; rowBg[i].grad = new[] { Ink, Ink };
                stripe[i] = Img(TL(row, "c", 0, 0, 6, 48), Bulb);
                em[i] = Emblem.Make(row, 0, 33); em[i].anchoredPosition = new Vector2(18, -7.5f);
                tName[i] = TTL(row, "n", 60, 0, 102, 48, "", Black, 22, Chalk);
                scoreBox[i] = Img(TL(row, "s", 164, 0, 60, 48), Ink);
                tScore[i] = Txt(Rect(scoreBox[i].transform, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(60, 48)), "0", Num, 38, Chalk, TextAnchor.MiddleCenter);
                if (i == 1) Img(TL(row, "l", 0, 0, 224, 1.5f), DimLine);
            }
            var inn = TL(bug, "Inn", 224, 0, 69, 96); Poly(inn, Color.white).grad = new[] { Ink, Ink3 };
            innN = TTL(inn, "n", 0, 12, 69, 46, "1", Num, 40, Chalk, TextAnchor.MiddleCenter); innH = TTL(inn, "h", 0, 56, 69, 24, "초", Black, 17, Bulb, TextAnchor.MiddleCenter);
            var dia = TL(bug, "Dia", 293, 0, 84, 96); Poly(dia, Color.white).grad = new[] { Ink, Ink3 }; Img(TL(dia, "l", 0, 0, 1.5f, 96), new Color(1, 1, 1, 0.06f));
            Vector2[] bp = { new Vector2(19, -6), new Vector2(0, 13), new Vector2(-19, -6) };
            for (int i = 0; i < 3; i++)
            {
                var b = Rect(dia, $"B{i + 1}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), bp[i] + new Vector2(0, -3), new Vector2(18, 18)); b.localRotation = Quaternion.Euler(0, 0, 45);
                var o = Rect(b, "o", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20, 20)); Img(o, new Color(1, 1, 1, 0.3f));
                bases[i] = Img(Rect(b, "f", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(17, 17)), new Color(0.2f, 0.27f, 0.42f));
            }
            var cnt = TL(bug, "Cnt", 377, 0, 120, 96); Poly(cnt, Color.white, 0, 0, 21, 0).grad = new[] { Ink, Ink3 };
            string[] lab = { "B", "S", "O" }; int[] n = { 3, 2, 2 };
            for (int r = 0; r < 3; r++)
            {
                float y = 48 - 21 + r * 21 - 9;
                TTL(cnt, lab[r], 12, y, 18, 18, lab[r], Num, 20, Steel, TextAnchor.MiddleLeft);
                dots[r] = new Image[n[r]];
                for (int k = 0; k < n[r]; k++) { dots[r][k] = Img(TL(cnt, $"{lab[r]}{k}", 33 + k * 21, y + 1.5f, 15, 15), new Color(1, 1, 1, 0.15f), Circle); }
            }
            Img(TL(bug, "gloss", 0, 0, 497, 1.5f), new Color(1, 1, 1, 0.22f)); // 위 테두리 광택
            bugG = bug.gameObject.AddComponent<CanvasGroup>(); bugG.blocksRaycasts = false;
            var rt = TL(bug, "Rules", 486, 0, 66, 27); rulesTag = Poly(rt, Chalk, 7.5f, 0, 7.5f, 0); rulesT = Txt(Rect(rt, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(80, 27)), "리얼", Black, 16, Ink, TextAnchor.MiddleCenter);
        }
        int[] emClub = { -1, -1 };
        void UpdateBug()
        {
            for (int i = 0; i < 2; i++)
            {
                int ci = ClubOf(i); if (emClub[i] != ci) { emClub[i] = ci; Emblem.Set(em[i], ci); var tc = Emblem.TeamColor(ci); rowBg[i].grad = new[] { Color.Lerp(tc, Ink, 0.55f), Color.Lerp(tc, Ink, 0.12f) }; rowBg[i].SetVerticesDirty(); }
                SetT(tName[i], Clubs.clubOf(ci).@short); bool batting = G.batTeam == (i == 0 ? "away" : "home"); tName[i].color = Color.white; stripe[i].color = batting ? Bulb : new Color(0, 0, 0, 0);
                if (G.score[i] > lastSc[i]) flashAt[i] = Time.time; lastSc[i] = G.score[i];
                SetT(tScore[i], G.score[i].ToString());
                float f = Time.time - flashAt[i]; float k = f < 0.385f ? 1 : Mathf.Clamp01(1 - (f - 0.385f) / 0.715f);
                scoreBox[i].color = Color.Lerp(Ink, Bulb, k); tScore[i].color = Color.Lerp(Chalk, Ink, k);
            }
            SetT(innN, Derby ? "-" : G.inning.ToString()); SetT(innH, Derby ? "연습" : G.half == 0 ? "초" : "말");
            var occ = Occ(); for (int i = 0; i < 3; i++) bases[i].color = occ[i] ? Bulb : new Color(0.2f, 0.27f, 0.42f);
            int[] c = { G.balls, G.strikes, G.outs };
            for (int r = 0; r < 3; r++)
            {
                if (c[r] > lastCnt[r]) pulseAt[r] = Time.time; lastCnt[r] = c[r];
                float s = 1 + 0.35f * Mathf.Clamp01(1 - (Time.time - pulseAt[r]) / 0.5f);
                Color on = r == 0 ? TurfT : r == 1 ? Bulb : Seam;
                for (int k = 0; k < dots[r].Length; k++) { dots[r][k].color = k < c[r] ? on : new Color(1, 1, 1, 0.15f); dots[r][k].rectTransform.localScale = Vector3.one * (k < c[r] ? s : 1); }
            }
            bool casual = G.set.rules == "casual"; SetT(rulesT, casual ? "캐주얼" : "리얼"); rulesTag.color = casual ? Bulb : Chalk;
            float w = Measure(rulesT.text, Black, 16) + 30; if (Mathf.Abs(rulesTag.rectTransform.sizeDelta.x - w) > 0.5f) rulesTag.rectTransform.sizeDelta = new Vector2(w, 27);
        }
        bool[] Occ() { var o = new bool[3]; foreach (var r in G.alive()) { if (r.batter && r.b < 0.01) continue; int k = (int)System.Math.Round(r.b); if (System.Math.Abs(r.b - k) < 0.02 && k >= 1 && k <= 3) o[k - 1] = true; } return o; }

        // ═════════ 매치업 ═════════
        RectTransform mu; Text muBat, muBatS, muPit, muPc, muWind, muWindSp, muWindArr, muAbs; RectTransform muP, muW, muA, staFill; Image staImg; float muBottom;
        RectTransform MuRow(string label, int i, out Text name, out Text right)
        {
            var r = TL(mu, label, 0, i * 48, 345, 45); Img(r, Panel); Img(TL(r, "bl", 0, 0, 4.5f, 45), Line2);
            TTL(r, "b", 18, 0, 42, 45, label, Body, 18, Steel);
            name = TTL(r, "n", 62, 0, 190, 45, "", Black, 20, Chalk); right = TTL(r, "e", 0, 0, 330, 45, "", NumS, 21, Steel, TextAnchor.MiddleRight); return r;
        }
        void BuildMatchup()
        {
            mu = TL(root, "Matchup", SIDE, TOP + 108, 345, 200);
            MuRow("타자", 0, out muBat, out muBatS); muBatS.font = Body; muBatS.fontSize = 18;
            muP = MuRow("투수", 1, out muPit, out muPc);
            var sb = TL(muP, "sta", 200, 19, 84, 7.5f); Img(sb, new Color(1, 1, 1, 0.12f)); staFill = TL(sb, "f", 0, 0, 84, 7.5f); staFill.pivot = new Vector2(0, 0.5f); staFill.anchoredPosition = new Vector2(0, -3.75f); staImg = Img(staFill, TurfT);
            muW = MuRow("바람", 2, out muWind, out muWindSp); muWind.font = Body; muWind.fontSize = 19;
            muWindArr = TTL(muW, "arr", 232, 0, 24, 45, "↑", Black, 22, Hex("#7fd3ff"), TextAnchor.MiddleCenter); muWindArr.rectTransform.pivot = new Vector2(0.5f, 0.5f); muWindArr.rectTransform.anchoredPosition = new Vector2(244, -22.5f);
            muA = MuRow("ABS", 3, out muAbs, out _);
        }
        void UpdateMatchup()
        {
            var bt = G.batter; SetT(muBat, bt != null ? bt.name : "-");
            int row = 1;
            if (Derby && G.dy != null)
            {
                var cur = G.dy.idx < G.dy.order.Count ? G.dy.order[G.dy.idx] : null;
                SetT(muBatS, G.dy.pr ? $"연습 {G.dy.sw}타구 · 홈런 {(cur != null ? cur.hr : 0)}" : cur != null ? $"홈런 {cur.hr} · 아웃 {G.dy.outs}/{G.dy.n}" : "");
                On(muP, false);
            }
            else
            {
                var st = bt != null ? G.statList().FirstOrDefault(s => s.name == bt.name) : null;
                SetT(muBatS, st != null && st.pa > 0 ? $"{st.pa - st.bb}타수 {st.h}안타" + (st.hr > 0 ? $" {st.hr}홈런" : "") : "첫 타석");
                On(muP, true); muP.anchoredPosition = new Vector2(0, -48 * row); row++;
                var cp = G.curPitcher(); var sta = G.fielders.Count > 0 ? G.stamina() : null;
                SetT(muPit, string.IsNullOrEmpty(cp.name) ? "CPU" : cp.name); SetT(muPc, $"{(sta != null ? sta.pc : 0)}구");
                float s = sta != null ? (float)sta.sta / 100f : 1; staFill.localScale = new Vector3(Mathf.Clamp01(s), 1, 1); staImg.color = s < 0.35f ? Seam : TurfT;
            }
            double wx = G.wind[0], wz = G.wind[1], wsp = System.Math.Sqrt(wx * wx + wz * wz);
            bool wOn = !Derby && wsp >= 1; On(muW, wOn);
            if (wOn)
            {
                muW.anchoredPosition = new Vector2(0, -48 * row); row++;
                double outk = wz / (wsp > 0 ? wsp : 1);
                SetT(muWind, outk > 0.55 ? (wsp >= 2 ? "외야로 (타자 유리)" : "외야로") : outk < -0.55 ? (wsp >= 2 ? "홈 쪽으로 (투수 유리)" : "홈 쪽으로") : wx > 0 ? "우→좌" : "좌→우");
                SetT(muWindSp, $"{wsp:0.0}m/s"); muWindArr.rectTransform.localRotation = Quaternion.Euler(0, 0, -(float)(System.Math.Atan2(-wx, wz) * 180 / System.Math.PI));
            }
            bool absOn = !Derby && G.R.abs && G.mode == "game" && G.chalLeft != null; On(muA, absOn);
            if (absOn) { muA.anchoredPosition = new Vector2(0, -48 * row); row++; SetT(muAbs, $"챌린지 {(G.chalLeft.TryGetValue(myTeam, out var cl) ? cl : 0)}"); }
            muBottom = TOP + 108 + 48 * row;
        }

        // ═════════ 역할 (오른쪽 위) ═════════
        Poly roleBg; Image roleBar; Text roleT, roleS;
        void BuildRole()
        {
            var r = Rect(root, "Role", Vector2.one, Vector2.one, new Vector2(-SIDE, -TOP), new Vector2(200, 69)); roleBg = Poly(r, Panel, 21, 0, 0, 0);
            roleBar = Img(Rect(r, "bar", new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(6, 69)), Steel);
            roleT = Txt(Rect(r, "t", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -9), new Vector2(400, 33)), "", Black, 24, Chalk, TextAnchor.MiddleRight);
            roleS = Txt(Rect(r, "s", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -40), new Vector2(400, 22)), "", Body, 17, Steel, TextAnchor.MiddleRight);
        }
        void UpdateRole()
        {
            string r, sub;
            if (Derby) { sub = G.dy != null && G.dy.pr ? "타격 연습" : "홈런 더비"; r = D.myBat ? "타석" : "대기"; }
            else { sub = $"{Clubs.clubOf(ClubOf(myTeam == "away" ? 0 : 1)).name} {(Offense ? "공격" : "수비")}"; r = D.myBat ? "타석" : MyPitcher ? "투수" : Offense ? "공격 대기" : "수비 (CPU 담당)"; }
            if (roleT.text != r || roleS.text != sub)
            {
                roleT.text = r; roleS.text = sub;
                float w = Mathf.Max(Measure(r, Black, 24), Measure(sub, Body, 17)) + 24 + 36; ((RectTransform)roleBg.transform).sizeDelta = new Vector2(w, 69);
            }
            roleBar.color = Offense ? Seam : Sky;
        }

        // ═════════ 도움말 카드 (처음 몇 번만) ═════════
        RectTransform coachR; CanvasGroup coachG; Text coachT, coachB; float coachAt = -99; string coachLast = "";
        static readonly Dictionary<string, string[]> COACH = new Dictionary<string, string[]> {
            { "bat", new[] { "타격", "투수가 다리를 들었다 <b>멈춘 뒤</b> 내딛을 때 공이 나와. 사각 커서(PCI)를 공 길목에 두고, 테두리가 <color=#4fe39a><b>초록</b></color>일 때 클릭. <b>타이밍이 맞으면 커서는 대충 맞아도 맞아</b>." } },
            { "pitch", new[] { "투구", "<b>1~6</b> 구종 고르고, 마우스로 코스, 클릭해서 게이지 시작, <color=#4fe39a><b>초록 구간</b></color>에서 한 번 더 클릭." } },
            { "run", new[] { "주루", "주자 있으면 투구 전 <b>R</b> 도루. 타구 후 <b>E</b> 추가 진루 / <b>Q</b> 귀루." } } };
        void BuildCoach()
        {
            coachR = Rect(root, "Coach", Vector2.one, Vector2.one, new Vector2(-SIDE, -(TOP + 156)), new Vector2(495, 120)); Img(coachR, Panel); coachG = Group(coachR);
            VBar(coachR, false, 6, Bulb);
            coachT = TTL(coachR, "t", 27, 15, 440, 26, "", Black, 19, Bulb);
            coachB = TTL(coachR, "b", 27, 45, 447, 60, "", Body, 20, Chalk, TextAnchor.UpperLeft); coachB.horizontalOverflow = HorizontalWrapMode.Wrap; coachB.lineSpacing = 1.25f;
        }
        void UpdateCoach()
        {
            string k = D.myBat && G.phase == "pitch" ? "bat" : MyPitcher && G.phase == "pitch" ? "pitch" : Offense && !D.myBat && Occ().Any(b => b) && G.phase == "pitch" ? "run" : "";
            if (k != "" && k != coachLast)
            {
                int seen = PlayerPrefs.GetInt("coach_" + k, 0);
                if (seen < 2 && Time.time - coachAt > 6) { PlayerPrefs.SetInt("coach_" + k, seen + 1); coachAt = Time.time; coachT.text = COACH[k][0]; coachB.text = COACH[k][1]; coachR.sizeDelta = new Vector2(495, 45 + coachB.preferredHeight + 21); }
            }
            coachLast = k;
            float a = Time.time - coachAt; float v = a < 0.35f ? a / 0.35f : a > 6.2f ? Mathf.Clamp01(1 - (a - 6.2f) / 0.3f) : 1;
            SetA(coachG, v); coachR.anchoredPosition = new Vector2(-SIDE + 24 * (1 - EaseOut(Mathf.Clamp01(a / 0.35f))), -(TOP + Mathf.Max(156, roleBg.rectTransform.sizeDelta.y + 87)));
        }

        // ═════════ 와인드업 신호 (타자) ═════════
        RectTransform cueR; CanvasGroup cueG; Text cueT; RectTransform cueFill;
        static readonly (float t, string l)[] CUE = { (0, "셋 포지션"), (0.35f, "다리 들기"), (1.25f, "정점, 준비"), (1.45f, "스트라이드") };
        void BuildCue()
        {
            cueR = Rect(root, "Cue", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -(TOP + 72)), new Vector2(570, 60)); cueG = Group(cueR);
            cueT = TTL(cueR, "t", 0, 0, 570, 34, "", Black, 25, Color.white, TextAnchor.MiddleCenter); var sh = cueT.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(0, -3);
            var bar = TL(cueR, "bar", 0, 43, 570, 13.5f); Img(bar, new Color(12 / 255f, 23 / 255f, 54 / 255f, 0.8f)); var ol = bar.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(1, 1, 1, 0.2f);
            cueFill = TL(bar, "f", 0, 0, 570, 13.5f); var p = Poly(cueFill, Color.white); p.horizontal = true; p.grad = new[] { Hex("#8ea6d8"), Bulb, Seam }; p.at = new[] { 0, 0.72f, 1 };
            foreach (var (t, _) in CUE.Skip(1)) Img(TL(bar, "u", 570 * t / (float)S.WINDUP - 1.5f, 0, 3, 13.5f), new Color(1, 1, 1, 0.65f));
        }
        void UpdateCue()
        {
            bool on = false; var p = G.pitch;
            if (D.myBat && G.phase == "pitching" && p != null && !Derby)
            {
                double tau = G.now - (p.t0 - S.WINDUP);
                if (tau >= 0 && G.now < p.t0 + 0.3)
                {
                    on = true; bool go = G.now >= p.t0; string lab = CUE[0].l; foreach (var (t, l) in CUE) if (tau >= t) lab = l;
                    SetT(cueT, go ? "온다!" : lab); cueT.color = go ? Bulb : Color.white; cueT.fontSize = go ? 36 : 25;
                    cueT.rectTransform.localScale = Vector3.one * (go ? 1 + 0.4f * Mathf.Clamp01(1 - (float)(G.now - p.t0) / 0.25f) : 1);
                    cueFill.localScale = new Vector3(Mathf.Min(1, (float)(tau / S.WINDUP)), 1, 1);
                }
            }
            SetA(cueG, on ? 1 : 0);
        }

        // ═════════ 구종 표시 (공이 지나간 뒤, 타자) ═════════
        RectTransform ptR; CanvasGroup ptG; Image ptDot; Text ptName, ptKmh;
        void BuildPtype()
        {
            ptR = Rect(root, "PType", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -(TOP + 144)), new Vector2(300, 48)); Poly(ptR, Panel, 13.5f, 0, 13.5f, 0); ptG = Group(ptR);
            ptDot = Img(TL(ptR, "d", 27, 16.5f, 15, 15), Color.white, Circle);
            ptName = TTL(ptR, "n", 52, 0, 160, 48, "", Black, 24, Chalk); ptKmh = TTL(ptR, "k", 0, 0, 280, 48, "", Num, 33, Chalk, TextAnchor.MiddleRight);
        }
        void UpdatePtype()
        {
            var p = G.pitch; bool on = D.myBat && p != null && !Derby && S.PITCHES.ContainsKey(p.type ?? "") && (G.phase == "pitching" || G.phase == "result") && G.now >= p.arrive + 0.15;
            SetA(ptG, on ? 1 : 0); if (!on) return;
            var pt = S.PITCHES[p.type]; ptDot.color = Hex(pt.col); SetT(ptName, pt.name); SetT(ptKmh, $"{p.kmh}<size=20><color=#8f9cbf> km/h</color></size>");
            float w = 52 + Measure(pt.name, Black, 24) + 18 + Measure(p.kmh + "  km/h", Num, 28) + 30; ptR.sizeDelta = new Vector2(w, 48); ptKmh.rectTransform.sizeDelta = new Vector2(w - 24, 48);
        }

        // ═════════ ABS 챌린지 신청 막대 ═════════
        RectTransform chalR; Text chalT; RectTransform chalBar;
        void BuildChal()
        {
            chalR = Rect(root, "Chal", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -(TOP + 126)), new Vector2(600, 60)); Img(chalR, Ink); Frame(chalR, 1.5f, new Color(90 / 255f, 184 / 255f, 1, 0.6f));
            VBar(chalR, false, 7.5f, Sky);
            chalT = TTL(chalR, "t", 27, 0, 560, 54, "", Body, 21, Chalk);
            var b = Rect(chalR, "cb", new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(600, 6)); b.anchorMax = new Vector2(1, 0); b.sizeDelta = new Vector2(0, 6); Img(b, new Color(1, 1, 1, 0.1f));
            chalBar = Rect(b, "i", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(chalBar); chalBar.pivot = new Vector2(0, 0.5f); Img(chalBar, Sky);
            chalR.gameObject.SetActive(false);
        }
        void UpdateChal()
        {
            var ch = G.chal; bool on = ch != null && ch.req == null && ch.team == myTeam && G.now < ch.until && G.phase == "result" && G.after == "chal" && !revOn;
            On(chalR, on); if (!on) return;
            int left = G.chalLeft != null && G.chalLeft.TryGetValue(myTeam, out var l) ? l : 0;
            SetT(chalT, $"주심 <color=#ffc531>{(ch.call ? "스트라이크" : "볼")}</color> · 억울하면 <color=#ffc531>C</color> ABS 챌린지  <size=17><color=#8f9cbf>남은 {left}회</color></size>");
            chalR.sizeDelta = new Vector2(Measure(chalT.text, Body, 21) + 60, 60);
            chalBar.localScale = new Vector3(Mathf.Clamp01((float)(ch.until - G.now) / 3.2f), 1, 1);
        }

        // ═════════ 스윙 분석 (왼쪽 아래) ═════════
        RectTransform swaR; CanvasGroup swaG; PciGraphic swaPci; RectTransform swaPciR; Text swaTv, swaLv, swaTip; RectTransform swaWin, swaMk; Image swaMkI; float swaAt = -99;
        readonly List<(double dt, double ey, double n, double tq)> swHist = new List<(double, double, double, double)>();
        void BuildSwa()
        {
            swaR = Rect(root, "Swing", Vector2.zero, Vector2.zero, new Vector2(SIDE, 288), new Vector2(450, 186)); Img(swaR, Panel); swaG = Group(swaR);
            var tb = Rect(swaR, "top", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(450, 4.5f)); Img(tb, Chalk);
            TTL(swaR, "h", 18, 12, 300, 26, "스윙 분석", Black, 18, Steel);
            var box = TL(swaR, "plot", 18, 45, 126, 126); Img(box, new Color(1, 1, 1, 0.03f));
            Img(TL(box, "v", 62, 3, 1.5f, 120), new Color(1, 1, 1, 0.07f)); Img(TL(box, "h", 3, 62, 120, 1.5f), new Color(1, 1, 1, 0.07f));
            Frame(TL(box, "fr", 10, 10, 106, 106), 1.5f, new Color(1, 1, 1, 0.16f));
            swaPciR = Rect(box, "pci", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(126, 126)); Img(swaPciR, Color.white); swaPci = swaPciR.gameObject.AddComponent<PciGraphic>(); swaPci.ticks = false; swaPci.dot = false; swaPci.fillA = 0.26f; swaPci.line = 2.5f;
            Img(Rect(box, "ball", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 12)), Color.white, Circle);
            float x = 162;
            var l1 = TTL(swaR, "l1", x, 45, 270, 26, "타이밍", Body, 19, Hex("#cfd6e6")); swaTv = TTL(swaR, "tv", x + 66, 45, 210, 26, "", NumS, 22, TurfT);
            var bar = TL(swaR, "bar", x, 79, 270, 15); Img(bar, new Color(1, 1, 1, 0.1f));
            swaWin = TL(bar, "win", 0, 0, 10, 15); Img(swaWin, new Color(79 / 255f, 227 / 255f, 154 / 255f, 0.4f));
            Img(TL(bar, "mid", 134.25f, -3, 1.5f, 21), new Color(1, 1, 1, 0.6f));
            swaMk = TL(bar, "mk", 0, -4.5f, 9, 24); swaMkI = Img(swaMk, TurfT);
            TTL(swaR, "sl", x, 97, 270, 20, "빠름", Body, 16, Steel); TTL(swaR, "sr", x, 97, 270, 20, "늦음", Body, 16, Steel, TextAnchor.MiddleRight);
            TTL(swaR, "l2", x, 121, 270, 26, "위치", Body, 19, Hex("#cfd6e6")); swaLv = TTL(swaR, "lv", x + 48, 121, 230, 26, "", Body, 19, TurfT);
            swaTip = TTL(swaR, "tip", 18, 186, 414, 26, "", Body, 18, Bulb, TextAnchor.UpperLeft); swaTip.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
        void OnSwing(string mode, double dt, double ax, double ay)
        {
            double ease = mode == "bunt" ? 1 : G.humanEase(mode);
            if (mode == "bunt") { Feedback(System.Math.Abs(dt) > 0.3 ? (dt < 0 ? "번트 너무 빨라" : "번트 늦었어") : "번트!", Hex("#9fd0ff")); return; }
            var J = S.pciJudge(mode, dt, ax, ay, ease); double q = J.contact ? S.pciQ(mode, dt, J, ease) : 0;
            int ms = (int)System.Math.Round(dt * 1000);
            string tm = System.Math.Abs(dt) < 0.02 ? "완벽한 타이밍" : dt < 0 ? $"{-ms}ms 빠름 → 당겨침" : $"{ms}ms 늦음 → 밀어침";
            string text; Color col;
            if (!J.contact) { text = J.why == "early" ? $"너무 빨라 ({-ms}ms)" : J.why == "late" ? $"늦었어 ({ms}ms)" : "커서가 공에서 벗어났어"; col = Hex("#ff8a80"); }
            else { string part = J.ny > 0.33 ? "커서 아래쪽 → 땅볼" : J.ny < -0.33 ? "커서 위쪽 → 뜬공" : "커서 가운데 → 라인드라이브"; text = q > 0.82 ? $"퍼펙트! · {tm}" : $"{tm} · {(J.n > 0.88 ? "커서 끝 → 빗맞음" : part)}"; col = q > 0.5 ? Hex("#4fd18b") : Hex("#ffcf3f"); }
            Feedback(text, col);
            // 분석 창 (웹 swingReport)
            swHist.Add((dt, ay, J.n, J.tq)); if (swHist.Count > 12) swHist.RemoveAt(0);
            const double span = 0.2; float pos = Mathf.Clamp((float)(dt / span), -1, 1);
            float wpx = (float)(J.W / span) * 135; swaWin.anchoredPosition = new Vector2(135 - wpx, 0); swaWin.sizeDelta = new Vector2(wpx * 2, 15);
            bool tOk = J.tq >= 0, lOk = J.n <= 1; swaMk.anchoredPosition = new Vector2(135 + pos * 135 - 4.5f, 4.5f); swaMkI.color = tOk ? TurfT : Hex("#ff6d66");
            swaTv.text = System.Math.Abs(dt) < 0.02 ? "딱 맞음" : $"{System.Math.Abs(ms)}ms {(dt < 0 ? "빠름(당김)" : "늦음(밀어침)")}"; swaTv.color = tOk ? TurfT : Hex("#ff7d76");
            const float kk = 60 / 0.3f * 1.05f; float ex = (float)ax, ey = (float)ay; // 커서 - 공 (m)
            swaPciR.anchoredPosition = new Vector2(ex * kk, ey * kk); swaPci.fillA = 0.26f;
            swaPci.Set((float)J.RX * kk, (float)J.RY * kk, lOk ? Hex("#3fd187") : Hex("#ff5a55"), 1);
            swaLv.text = !lOk ? $"커서 밖 {Mathf.RoundToInt(Mathf.Sqrt(ex * ex + ey * ey) * 100)}cm" : J.ny > 0.33 ? "커서 아래쪽 (땅볼)" : J.ny < -0.33 ? "커서 위쪽 (뜬공)" : "커서 가운데 (라인드라이브)"; swaLv.color = lOk ? TurfT : Hex("#ff7d76");
            string tip = "";
            var last = swHist.Skip(System.Math.Max(0, swHist.Count - 6)).ToList();
            if (last.Count >= 4)
            {
                double mT = last.Average(h => h.dt); int badT = last.Count(h => h.tq < 0), badL = last.Count(h => h.tq >= 0 && h.n > 1); double mY = last.Average(h => h.ey);
                if (badT >= badL && badT >= 2) tip = mT > 0 ? $"타이밍이 늦는 편 (평균 {System.Math.Round(mT * 1000)}ms). '스트라이드' 뜰 때 미리 준비" : $"타이밍이 빠른 편 (평균 {System.Math.Round(-mT * 1000)}ms). 공이 존 앞에 올 때까지 참기";
                else if (badL >= 2) tip = System.Math.Abs(mY) > 0.06 ? $"커서가 공보다 {(mY > 0 ? "위" : "아래")}에 있는 편. {(mY > 0 ? "조금 낮게" : "조금 높게")}" : "커서가 좌우로 흔들림. 공 따라 끝까지 옮기기";
                else tip = "좋아요, 타이밍만 맞으면 커서는 대충 맞아도 맞아";
            }
            swaTip.text = tip; swaR.sizeDelta = new Vector2(450, tip == "" ? 186 : 186 + swaTip.preferredHeight + 6);
            swaAt = Time.time;
        }
        void UpdateSwa() { float a = Time.time - swaAt; SetA(swaG, G.phase == "over" || Settings.SwingInfo == 0 ? 0 : a < 5.0f ? Mathf.Clamp01(a / 0.2f) : Mathf.Clamp01(1 - (a - 5.0f) / 0.2f)); }

        // ═════════ 타구 정보 · 홈런 패널 ═════════
        RectTransform hiR; CanvasGroup hiG; Text hiEv, hiLa, hiD; double ballDist; int ballDistPid = -1;
        RectTransform hrR; Text hrEv, hrLa, hrD; float hrAt = -99; int hrPid = -1;
        void BuildHitInfo()
        {
            hiR = Rect(root, "HitInfo", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-SIDE, 279), new Vector2(276, 153)); Img(hiR, Panel); hiG = Group(hiR);
            VBar(hiR, true, 6, Bulb);
            Text Row(int i, string l) { TTL(hiR, "l" + i, 24, 15 + i * 42, 140, 40, l, Body, 19, Steel); return TTL(hiR, "v" + i, 0, 15 + i * 42, 246, 40, "", Num, 33, Chalk, TextAnchor.MiddleRight); }
            hiEv = Row(0, "타구 속도"); hiLa = Row(1, "발사각"); hiD = Row(2, "비거리");
        }
        void BuildHrCard()
        {
            hrR = Rect(root, "HRCard", new Vector2(0, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(840, 420)); Img(hrR, new Color(0.05f, 0.07f, 0.14f, 0.96f));
            var g = Rect(hrR, "glow", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(g); var gp = Poly(g, Color.white); gp.horizontal = true; gp.grad = new[] { new Color(0.79f, 0.64f, 0.15f, 0.0f), new Color(0.79f, 0.64f, 0.15f, 0.16f) };
            VBar(hrR, true, 4.5f, Hex("#c9a227"));
            var t = TTL(hrR, "h", 66, 42, 740, 130, "HOME RUN", Num, 140, Chalk); t.fontStyle = FontStyle.Italic;
            Img(TL(hrR, "line", 66, 186, 708, 6), Hex("#c9a227"));
            Text Row(int i, string l) { TTL(hrR, "l" + i, 66, 204 + i * 64, 400, 60, l, Black, 26, Hex("#d6dbe6")); Img(TL(hrR, "u" + i, 66, 266 + i * 64, 708, 1.5f), new Color(1, 1, 1, 0.18f)); return TTL(hrR, "v" + i, 66, 204 + i * 64, 708, 60, "", Num, 52, Chalk, TextAnchor.MiddleRight); }
            hrEv = Row(0, "타구 속도"); hrLa = Row(1, "발사각"); hrD = Row(2, "비거리");
            hrR.anchoredPosition = new Vector2(-10, 0);
        }
        void UpdateHit()
        {
            var lh = G.lastHit; var p = G.pitch;
            if (G.ball != null && G.ball.batted && G.ball.state != "dead") { if (ballDistPid != (p != null ? p.id : -1)) { ballDistPid = p != null ? p.id : -1; ballDist = 0; } ballDist = System.Math.Sqrt(G.ball.x * G.ball.x + G.ball.z * G.ball.z); }
            bool hiOn = lh != null && p != null && lh.Value.id == p.id && p.res == "hit" && (G.phase == "live" || G.phase == "result");
            bool hrOn = hiOn && hrPid == p.id && G.phase == "result";
            SetA(hiG, hiOn && !hrOn ? Mathf.MoveTowards(hiG.alpha, 1, Time.deltaTime / 0.3f) : Mathf.MoveTowards(hiG.alpha, 0, Time.deltaTime / 0.3f));
            if (hiOn) { SetT(hiEv, $"{lh.Value.ev}<size=18><color=#8f9cbf> km/h</color></size>"); SetT(hiLa, $"{lh.Value.la}<size=18><color=#8f9cbf> °</color></size>"); SetT(hiD, $"{System.Math.Round(ballDist)}<size=18><color=#8f9cbf> m</color></size>"); }
            // 홈런 패널: 왼쪽에서 밀려 들어옴
            float target = hrOn ? 840 : -10; var ap = hrR.anchoredPosition; ap.x = Mathf.Lerp(ap.x, target, 1 - Mathf.Exp(-Time.deltaTime * 9)); hrR.anchoredPosition = ap;
        }

        // ═════════ 구종 막대 (투수) ═════════
        RectTransform pbR; Image[] pbBg = new Image[6], pbBar = new Image[6]; Text[] pbRep = new Text[6]; RectTransform pbSq; readonly List<Image> pbSqDots = new List<Image>();
        readonly List<string> paSeq = new List<string>(); int seqBatterN = -1, seqPid = -1;
        void BuildPitchBar()
        {
            pbR = Rect(root, "PitchBar", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-SIDE, 279), new Vector2(255, 6 * 52.5f + 40));
            for (int i = 0; i < 6; i++)
            {
                var k = S.PITCH_KEYS[i]; var pt = S.PITCHES[k];
                var b = Rect(pbR, k, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, (5 - i) * 52.5f), new Vector2(255, 48)); pbBg[i] = Img(b, Panel);
                pbBar[i] = Img(Rect(b, "bl", new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(4.5f, 48)), Color.clear);
                var kb = Kbd(b, (i + 1).ToString(), 27, 18); kb.anchoredPosition = new Vector2(15, 0);
                Img(TL(b, "d", 51, 17.25f, 13.5f, 13.5f), Hex(pt.col), Circle);
                TTL(b, "n", 74, 0, 150, 48, pt.name, Body, 21, Chalk);
                pbRep[i] = TTL(b, "r", 74 + Measure(pt.name, Body, 21) + 8, 12, 60, 24, "", Black, 16, Ink, TextAnchor.MiddleCenter);
                TTL(b, "v", 0, 0, 240, 48, ((int)pt.v).ToString(), NumS, 22, Steel, TextAnchor.MiddleRight);
            }
            pbSq = Rect(pbR, "seq", new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 6 * 52.5f), new Vector2(255, 36)); Img(pbSq, Panel);
            TTL(pbSq, "t", 15, 0, 100, 36, "이번 타석", Black, 17, Steel);
        }
        void TrackSeq()
        {
            if (G.batter != null && G.batter.n != seqBatterN) { seqBatterN = G.batter.n; paSeq.Clear(); }
            var p = G.pitch; if (p != null && p.id != seqPid && G.phase == "pitching") { seqPid = p.id; if (!string.IsNullOrEmpty(p.type)) paSeq.Add(p.type); }
        }
        void UpdatePitchBar()
        {
            bool on = MyPitcher && G.phase == "pitch" && D.gauge < 0; On(pbR, on); if (!on) return;
            string last = paSeq.Count > 0 ? paSeq[paSeq.Count - 1] : null; int run = 0; for (int i = paSeq.Count - 1; i >= 0 && paSeq[i] == last; i--) run++;
            for (int i = 0; i < 6; i++)
            {
                bool sel = S.PITCH_KEYS[i] == D.pitchKey; pbBg[i].color = sel ? Ink3 : Panel; pbBar[i].color = sel ? Bulb : Color.clear;
                bool rep = S.PITCH_KEYS[i] == last && run >= 2; On(pbRep[i], rep);
                if (rep) { SetT(pbRep[i], $"연속 {run}"); if (!pbRep[i].GetComponent<Image>()) { } }
            }
            On(pbSq, paSeq.Count > 0);
            while (pbSqDots.Count < paSeq.Count) pbSqDots.Add(Img(TL(pbSq, "d", 0, 12, 12, 12), Color.white, Circle));
            for (int i = 0; i < pbSqDots.Count; i++) { bool v = i < paSeq.Count; On(pbSqDots[i], v); if (v) { pbSqDots[i].color = S.PITCHES.TryGetValue(paSeq[i], out var pt) ? Hex(pt.col) : Color.gray; pbSqDots[i].rectTransform.anchoredPosition = new Vector2(110 + i * 18, -12); } }
        }

        // ═════════ 투구 게이지 ═════════
        RectTransform gR, gBand, gFill; Text gLbl;
        void BuildGauge()
        {
            gR = Rect(root, "Gauge", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(390, 0), new Vector2(45, 390)); Img(gR, Panel); Frame(gR, 1.5f, Line2);
            var over = TL(gR, "over", 0, 0, 45, 390 * 0.13f); Img(over, new Color(229 / 255f, 54 / 255f, 58 / 255f, 0.32f));
            gBand = Rect(gR, "band", new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(45, 40)); Img(gBand, new Color(79 / 255f, 227 / 255f, 154 / 255f, 0.3f));
            var bt = Rect(gBand, "t", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(45, 3)); Img(bt, TurfT); var bb = Rect(gBand, "b", new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(45, 3)); Img(bb, TurfT);
            gFill = Rect(gR, "fill", new Vector2(0, 0), new Vector2(0, 0), new Vector2(7.5f, 6), new Vector2(30, 378)); var fp = Poly(gFill, Color.white); fp.grad = new[] { Hex("#3a74d8"), Bulb, Seam }; fp.at = new[] { 0, 0.72f, 1 };
            gLbl = Txt(Rect(root, "GaugeLbl", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1), new Vector2(390, -204), new Vector2(120, 30)), "", Num, 25, Chalk, TextAnchor.MiddleCenter);
        }
        void UpdateGauge()
        {
            bool on = MyPitcher && D.gauge >= 0 && G.phase == "pitch"; On(gR, on); On(gLbl, on); if (!on) return;
            var pb = G.R.perfectPitch; float b0 = (float)pb[0], b1 = (float)pb[1];
            gBand.anchoredPosition = new Vector2(0, 390 * b0 / 1.15f); gBand.sizeDelta = new Vector2(45, 390 * (b1 - b0) / 1.15f);
            gFill.localScale = new Vector3(1, Mathf.Clamp01(D.gauge / 1.15f), 1);
            SetT(gLbl, $"{Mathf.RoundToInt((float)S.PITCHES[D.pitchKey].v * (0.86f + 0.15f * Mathf.Min(1, D.gauge)))}km");
        }

        // ═════════ 미니맵 ═════════
        RectTransform mmR; readonly List<Image> mmDots = new List<Image>(); int mmUsed;
        const float MMW = 300, MMS = MMW / 270f, MMX = MMW / 2, MMY = MMW - 22, MMV = 234;
        static Vector2 MM(double x, double z) => new Vector2((MMX - (float)x * MMS) * MMV / MMW, (MMW - (MMY - (float)z * MMS)) * MMV / MMW);
        void BuildMinimap()
        {
            mmR = Rect(root, "Minimap", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-SIDE, 18), new Vector2(MMV, MMV)); Img(mmR, new Color(12 / 255f, 23 / 255f, 54 / 255f, 0.72f));
            var t = new Texture2D(300, 300, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; var px = new Color[300 * 300];
            var fan = new List<Vector2> { new Vector2(MMX, MMY + 3 * MMS) };
            for (int i = 0; i <= 40; i++) { double phi = -S.FOUL + i / 40.0 * S.FOUL * 2, r = S.fenceR(phi); fan.Add(new Vector2(MMX - (float)(System.Math.Sin(phi) * r) * MMS, MMY - (float)(System.Math.Cos(phi) * r) * MMS)); }
            var dirt = S.BASES.Select(b => new Vector2(MMX - (float)b[0] * 1.15f * MMS, MMY - ((float)b[1] * 1.08f - 1) * MMS)).ToList();
            bool In(List<Vector2> poly, Vector2 p) { bool c = false; for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++) if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c; return c; }
            for (int y = 0; y < 300; y++) for (int x = 0; x < 300; x++)
                {
                    var p = new Vector2(x + 0.5f, 299.5f - y); Color c = Color.clear; // p: 캔버스 좌표(아래로 +)
                    if (In(fan, p)) c = new Color(47 / 255f, 125 / 255f, 54 / 255f, 0.55f);
                    if (In(dirt, p)) c = Color.Lerp(c, new Color(181 / 255f, 119 / 255f, 74 / 255f, 1), 0.7f);
                    foreach (var b in S.BASES) { float bx = MMX - (float)b[0] * MMS, by = MMY - (float)b[1] * MMS; if (Mathf.Abs(p.x - bx) <= 3 && Mathf.Abs(p.y - by) <= 3) c = Color.white; }
                    px[y * 300 + x] = c;
                }
            t.SetPixels(px); t.Apply(true);
            var f = Rect(mmR, "field", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(f); var ri = f.gameObject.AddComponent<RawImage>(); ri.texture = t; ri.raycastTarget = false; Frame(mmR, 1.5f, Line);
        }
        void Dot(Vector2 p, float r, Color c, bool stroke)
        {
            if (stroke) Dot(p, r + 1.6f, Color.white, false);
            if (mmUsed >= mmDots.Count) mmDots.Add(Img(Rect(mmR, "dot", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one), Color.white, Circle));
            var d = mmDots[mmUsed++]; On(d, true); d.color = c; d.rectTransform.anchoredPosition = p; d.rectTransform.sizeDelta = Vector2.one * r * 2 * MMV / MMW;
        }
        void UpdateMinimap()
        {
            mmUsed = 0; bool on = G.phase != "over"; On(mmR, on);
            if (on)
            {
                Color ft = G.half == 0 ? Hex("#3a6ee0") : Hex("#d13a43"), bt = G.half == 0 ? Hex("#d13a43") : Hex("#3a6ee0");
                foreach (var f in G.fielders) { bool me = f.ctrl == GameDirector.ME; Dot(MM(f.x, f.z), me ? 7 : 5, me ? Hex("#ffcf3f") : ft, false); }
                foreach (var r in G.alive()) { if (r.batter && r.b < 0.01) continue; var xz = S.runnerXZ(r.b); Dot(MM(xz[0], xz[1]), 5, r.pid == GameDirector.ME ? Hex("#ffcf3f") : bt, true); }
                if (G.ball != null && G.ball.state != "dead" && G.phase == "live") Dot(MM(G.ball.x, G.ball.z), 4, Color.white, false);
            }
            for (int i = mmUsed; i < mmDots.Count; i++) On(mmDots[i], false);
        }

        // ═════════ ABS 판정 카드 (투구 판정마다 2.4초) ═════════
        RectTransform absR; CanvasGroup absG; Image absPt; Text absCall, absTop; Image absCallBg; float absAt = -99; int absId = -1; bool absRv;
        const float AW = 120 * 1.5f * 0.83f, AH = 150 * 1.5f * 0.83f, APX = 34 * 1.5f * 0.83f, APY = 30 * 1.5f * 0.83f;
        void BuildAbs()
        {
            float W = AW + APX * 2, Hh = AH + APY * 2;
            absR = Rect(root, "ABS", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-(SIDE + 252), 21), new Vector2(W, Hh + 90)); absG = Group(absR);
            var top = TL(absR, "top", 0, 0, W, 36); Img(top, Ink); Img(TL(top, "b", 0, 0, W, 4.5f), Sky);
            TTL(top, "abs", 12, 3, 60, 33, "ABS", Num, 22, Sky); absTop = TTL(top, "s", 62, 3, W - 70, 33, "투구 판정", Body, 15, Steel);
            var sv = TL(absR, "zone", 0, 36, W, Hh); Img(sv, new Color(9 / 255f, 17 / 255f, 42 / 255f, 0.92f));
            var zb = TL(sv, "zb", APX, APY, AW, AH); Img(zb, new Color(1, 1, 1, 0.06f));
            for (int i = 1; i < 3; i++) { Img(TL(zb, "gv", AW * i / 3f - 0.75f, 0, 1.5f, AH), new Color(1, 1, 1, 0.22f)); Img(TL(zb, "gh", 0, AH * i / 3f - 0.75f, AW, 1.5f), new Color(1, 1, 1, 0.22f)); }
            Frame(zb, 3, new Color(1, 1, 1, 0.85f));
            var pr = Rect(sv, "pt", new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20, 20)); Img(pr, Color.white, Circle); absPt = Img(Rect(pr, "f", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(15, 15)), Bulb, Circle);
            var cb = TL(absR, "call", 0, 36 + Hh, W, 48); absCallBg = Img(cb, Bulb); absCall = Txt(Rect(cb, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, 48)), "STRIKE", Num, 34, Ink, TextAnchor.MiddleCenter); absCall.fontStyle = FontStyle.Italic;
        }
        void ShowAbs(Dictionary<string, object> a)
        {
            var z = a["z"] as double[]; if (z == null) return;
            double x0 = z[0], x1 = z[1], y0 = z[2], y1 = z[3]; double x = System.Convert.ToDouble(a["x"]), y = System.Convert.ToDouble(a["y"]); bool s = System.Convert.ToInt32(a["s"]) == 1;
            float sx = AW / (float)(x1 - x0), sy = AH / (float)(y1 - y0);
            float px = APX + (float)(-x - x0) * sx, py = APY + (float)(y1 - y) * sy; float W = AW + APX * 2, Hh = AH + APY * 2;
            float r = Mathf.Max(7.5f, 0.037f * sx) * 2; var pr = (RectTransform)absPt.transform.parent; pr.anchoredPosition = new Vector2(Mathf.Clamp(px, 9, W - 9), -Mathf.Clamp(py, 9, Hh - 9)); pr.sizeDelta = Vector2.one * (r + 4); absPt.rectTransform.sizeDelta = Vector2.one * r;
            absPt.color = s ? Hex("#ffcf3f") : Hex("#5be08f"); absCall.text = s ? "STRIKE" : "BALL"; absCallBg.color = s ? Bulb : Turf; absCall.color = s ? Ink : Hex("#062012");
            var ht = G.batter != null && G.batter.ht > 0 ? $" · {System.Math.Round(G.batter.ht * 100)}cm" : ""; absTop.text = "투구 판정" + ht;
            absAt = Time.time;
        }
        void UpdateAbs()
        {
            var a = G.absEv; if (a != null && a.TryGetValue("id", out var id) && System.Convert.ToInt32(id) != absId) { absId = System.Convert.ToInt32(id); if (!(a.TryGetValue("rev", out var rv) && System.Convert.ToInt32(rv) == 1)) ShowAbs(a); }
            float t = Time.time - absAt, dur = absRv ? 4.2f : 2.4f; float v = t < 0.25f ? t / 0.25f : t > dur - 0.3f ? Mathf.Clamp01((dur - t) / 0.3f) : 1;
            SetA(absG, G.phase == "over" ? 0 : v); absR.localScale = Vector3.one * (absRv ? 1.13f : 1) * (0.92f + 0.08f * EaseOutBack(Mathf.Clamp01(t / 0.35f)));
            absR.anchoredPosition = absRv ? new Vector2(-42, 108 + 30) : new Vector2(-(SIDE + 252), 21);
        }

        // ═════════ 번트 상태 ═════════
        RectTransform buntR; Image buntBg; Text buntT;
        void BuildBunt()
        {
            buntR = Rect(root, "Bunt", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-SIDE, 279), new Vector2(190, 51)); buntBg = Img(buntR, Panel); Frame(buntR, 1.5f, Sky);
            var k = Kbd(buntR, "B", 27, 18); k.anchoredPosition = new Vector2(15, 0); buntT = TTL(buntR, "t", 54, 0, 130, 51, "번트 자세", Black, 20, Hex("#cfe6ff"));
        }
        void UpdateBunt()
        {
            bool on = D.myBat && (G.phase == "pitch" || G.phase == "pitching") && !Derby; On(buntR, on); if (!on) return;
            bool b = G.buntStance; SetT(buntT, b ? "번트 해제" : "번트 자세"); buntBg.color = b ? Sky : Panel; buntT.color = b ? Ink : Hex("#cfe6ff");
        }

        // ═════════ 조작 안내 (아래 가운데) ═════════
        RectTransform hintR; string hintKey = ""; string hintTitle = "";
        void BuildHint()
        {
            hintR = Rect(root, "Hint", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(600, 50)); Img(hintR, Panel);
            var v = hintR.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(21, 21, 11, 12); v.spacing = 7; v.childAlignment = TextAnchor.UpperCenter; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = false;
            var f = hintR.gameObject.AddComponent<ContentSizeFitter>(); f.horizontalFit = f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
        RectTransform HRow()
        {
            var r = Rect(hintR, "row", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 21; h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false; return r;
        }
        void Chip(RectTransform row, string k, string l)
        {
            var c = Rect(row, "chip", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); var h = c.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = 9; h.childAlignment = TextAnchor.MiddleLeft; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            Kbd(c, k, 30, 20);
            var t = Txt(Rect(c, "l", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), l, Body, 20, Soft, TextAnchor.MiddleLeft); var le = t.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = Measure(l, Body, 20); le.preferredHeight = 32;
        }
        float ChipW(string k, string l) => Mathf.Max(30, Measure(k, Num, 20) + 18) + 9 + Measure(l, Body, 20);
        void UpdateHint()
        {
            string title = "", tip = ""; var keys = new List<(string, string)>(); bool runners = Occ().Any(b => b); bool pitchPh = G.phase == "pitch" || G.phase == "pitching";
            if (G.phase == "over") { }
            else if (D.myBat && pitchPh)
            {
                title = G.buntStance ? "번트" : "타격";
                if (G.buntStance) keys.AddRange(new[] { ("클릭", "번트 대기"), ("마우스", "방향"), ("B", "강공 전환") });
                else
                {
                    keys.AddRange(new[] { ("마우스", "PCI 커서"), ("좌클릭 · Space", "정타"), ("우클릭", "강타(잘 뜸)"), ("공이 커서 위쪽", "뜬공 · 아래쪽은 땅볼") });
                    if (!Derby) keys.Add(("B", "번트")); keys.Add(("V", "시점")); if (runners && G.mode == "game") keys.Add(("R", "도루"));
                    tip = "타이밍이 먼저. 커서 테두리가 초록일 때 스윙하면 커서가 조금 빗나가도 맞아";
                }
                if (G.chal != null && G.after == "chal" && G.phase == "result") keys.Add(("C", "ABS 챌린지"));
            }
            else if (MyPitcher && G.phase == "pitch") { title = "투구"; keys.AddRange(new[] { ("1~6", "구종"), ("마우스", "코스"), ("클릭", "게이지 시작"), ("클릭", "초록에서 투구") }); if (runners) keys.Add(("Q", "견제")); }
            else if (Offense && G.phase == "live") { title = "주루"; keys.AddRange(new[] { ("E", "추가 진루"), ("Q", "귀루") }); tip = "타구가 빠지면 E, 잡힐 것 같으면 Q"; }
            else if (!Offense && G.phase == "live") { title = "수비"; tip = "수비는 CPU가 맡아요. 공 따라 화면만 봐"; }
            else if (G.phase == "result" && G.after == "chal" && G.chal != null && G.chal.team == myTeam) { title = "ABS"; keys.Add(("C", "ABS 챌린지")); }
            else if (Offense) { title = "공격 대기"; if (runners) keys.Add(("R", "도루")); }
            // 익숙해지면 작게 (웹: 같은 안내 5번째부터) — H 누르고 있으면 전체
            if (title != "" && title != hintTitle) { int n = PlayerPrefs.GetInt("hint_" + title, 0) + 1; PlayerPrefs.SetInt("hint_" + title, n); }
            hintTitle = title;
            bool mini = Settings.Hints == 1 && title != "" && PlayerPrefs.GetInt("hint_" + title, 0) > 4 && !(Keyboard.current != null && Keyboard.current.hKey.isPressed);
            if (Settings.Hints == 0 && !(Keyboard.current != null && Keyboard.current.hKey.isPressed)) { title = ""; keys.Clear(); tip = ""; }
            if (mini) { keys = new List<(string, string)> { ("H", "조작법") }; tip = ""; }
            string key = title + "|" + string.Join(",", keys) + "|" + tip + "|" + G.set.rules;
            if (key == hintKey) return; hintKey = key;
            Clear(hintR);
            bool any = title != "" || keys.Count > 0 || tip != ""; On(hintR, any); if (!any) return;
            var row = HRow(); float w = 0;
            if (title != "")
            {
                var tt = Rect(row, "title", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Poly(tt, G.set.rules == "casual" ? Bulb : Chalk, 7.5f, 0, 7.5f, 0);
                var le = tt.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = Measure(title, Black, 19) + 36; le.preferredHeight = 30; w += le.preferredWidth + 21;
                Txt(Rect(tt, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(le.preferredWidth, 30)), title, Black, 19, Ink, TextAnchor.MiddleCenter);
            }
            foreach (var (k, l) in keys) { float cw = ChipW(k, l); if (w + cw > 1240) { row = HRow(); w = 0; } Chip(row, k, l); w += cw + 21; }
            if (tip != "") { var t = Txt(Rect(hintR, "tip", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), tip, Body, 19, Bulb, TextAnchor.MiddleCenter); var le = t.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = Measure(tip, Body, 19); le.preferredHeight = 26; }
        }

        // ═════════ 캐스터 자막 ═════════
        RectTransform castR; CanvasGroup castG; Text castT; float castAt = -99; string castLast = "";
        static readonly (string re, string[] lines, float p)[] CAST = {
            ("끝내기", new[] { "끝냈습니다!! 끝내기!! 선수들이 그라운드로 쏟아져 나옵니다!", "경기 끝! 이 한 방으로 승부가 갈립니다!" }, 1),
            ("만루 홈런", new[] { "만루 홈런!!! 구장이 뒤집어집니다!", "그랜드 슬램! 주자 싹쓸이!" }, 1),
            ("홈런", new[] { "크게 뻗습니다… 담장, 넘어갑니다! 홈런!", "맞는 순간 직감했어요! 이건 넘어갔습니다!", "밤하늘을 가르는 타구! 홈런입니다!", "쭉쭉 뻗어갑니다… 관중석에 꽂힙니다!" }, 1),
            ("병살", new[] { "병살! 한 번에 아웃 두 개를 잡아냅니다!", "6-4-3 깔끔한 병살 플레이!" }, 1),
            ("3루타", new[] { "외야 깊숙이 굴러갑니다! 3루까지 갑니다!", "펜스 앞까지! 여유 있게 3루타!" }, 1),
            ("2루타", new[] { "외야를 가릅니다! 2루까지!", "빠졌습니다! 장타, 2루타!", "라인 따라 굴러가는 2루타!" }, 1),
            ("번트 안타", new[] { "허를 찌르는 번트! 살았습니다!" }, 1),
            ("안타", new[] { "깨끗한 안타!", "내야를 빠져나가는 안타!", "잘 받아쳤습니다, 안타!", "정확하게 맞혔어요!" }, 0.85f),
            ("견제사", new[] { "견제사! 리드가 너무 컸어요!", "빈틈을 놓치지 않는 견제!" }, 1),
            ("도루 저지", new[] { "도루 저지! 포수 어깨가 대단합니다!", "송구 정확! 잡아냅니다!" }, 1),
            ("도루 성공", new[] { "훔쳤습니다! 도루 성공!", "빠른 발! 여유 있게 세이프!" }, 1),
            ("삼진", new[] { "삼진! 투수가 이겼습니다.", "헛스윙 삼진! 완벽하게 속였어요.", "꼼짝 못하고 삼진!" }, 0.75f),
            ("볼넷", new[] { "볼넷, 걸어 나갑니다.", "침착하게 골라냈습니다, 볼넷." }, 0.6f),
            ("실책", new[] { "아, 실책! 공이 빠졌습니다!", "수비가 흔들립니다, 실책!" }, 1),
            ("희생", new[] { "희생 플라이! 한 점 추가합니다.", "제 몫을 해냅니다, 희생타!" }, 1),
            ("플라이 아웃", new[] { "잘 맞았지만 정면이었습니다.", "수비 위치가 좋았어요, 아웃.", "높이 뜬 공, 잡아냅니다." }, 0.35f),
            ("득점", new[] { "홈인! 점수가 납니다!" }, 0.5f) };
        void BuildCast()
        {
            castR = Rect(root, "Cast", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 21 + 225), new Vector2(600, 51)); castG = Group(castR);
            var tag = TL(castR, "tag", 0, 0, 78, 51); Img(tag, Seam); TTL(tag, "t", 0, 0, 78, 51, "캐스터", Black, 18, Color.white, TextAnchor.MiddleCenter);
            var p = TL(castR, "p", 78, 0, 500, 51); Img(p, Panel); castT = TTL(p, "t", 24, 0, 900, 51, "", Body, 23, Color.white);
        }
        void CastLine(string t)
        {
            if (Derby && !t.Contains("홈런")) return;
            foreach (var (re, lines, p) in CAST)
            {
                if (!t.Contains(re)) continue; if (Random.value > p) return;
                var l = lines[Random.Range(0, lines.Length)]; if (l == castLast && lines.Length > 1) l = lines[(System.Array.IndexOf(lines, l) + 1) % lines.Length]; castLast = l;
                castT.text = l; float w = Measure(l, Body, 23) + 48; ((RectTransform)castT.transform.parent).sizeDelta = new Vector2(w, 51); castR.sizeDelta = new Vector2(78 + w, 51); castAt = Time.time; return;
            }
        }
        void UpdateCast() { float a = Time.time - castAt; SetA(castG, G.phase == "over" ? 0 : a < 3.8f ? Mathf.Clamp01(a / 0.25f) : Mathf.Clamp01(1 - (a - 3.8f) / 0.25f)); }

        // ═════════ 타석 소개 ═════════
        RectTransform wuR, wuIn, wuMain; CanvasGroup wuG; Text wuNo, wuNm, wuSt, wuKick; Poly wuNoBg; Image wuLine; float wuAt = -99, wuW = 700;
        void BuildWalkup()
        {
            // 중계 로어서드: 팀 색 번호 블록 + 이름(큰 글씨) + 오늘 기록. 왼쪽에서 오른쪽으로 닦아내듯 열림(마스크)
            wuR = Rect(root, "Walkup", Vector2.zero, Vector2.zero, new Vector2(SIDE + 6, 250), new Vector2(700, 132)); wuG = Group(wuR); wuR.gameObject.AddComponent<RectMask2D>();
            wuIn = TL(wuR, "in", 0, 0, 1000, 132);
            wuMain = TL(wuIn, "main", 96, 0, 600, 132); var mp = Poly(wuMain, Color.white, 0, 30, 0, 0); mp.horizontal = true; mp.grad = new[] { Ink, A(Ink2, 0.92f) };
            wuLine = Img(Rect(wuMain, "line", Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(0, 5)), Bulb); wuLine.rectTransform.anchorMax = new Vector2(1, 0); wuLine.rectTransform.sizeDelta = new Vector2(-30, 5);
            var no = TL(wuIn, "no", 0, 0, 124, 132); wuNoBg = Poly(no, Chalk, 0, 0, 28, 0); wuNo = TTL(no, "t", 0, 0, 106, 132, "1", Num, 88, Ink, TextAnchor.MiddleCenter); wuNo.fontStyle = FontStyle.Italic;
            wuKick = TTL(wuMain, "k", 58, 12, 900, 28, "", Black, 20, Bulb); wuNm = TTL(wuMain, "n", 56, 36, 900, 62, "", Disp, 52, Color.white); wuSt = TTL(wuMain, "s", 58, 96, 900, 28, "", Body, 21, Soft);
        }
        void Walkup()
        {
            var b = G.batter; if (b == null || Derby) return;
            bool me = b.id == GameDirector.ME; int ci = ClubOf(G.batTeam == "away" ? 0 : 1); var tc = Emblem.TeamColor(ci);
            int slot = b.slot > 0 ? b.slot : ((b.n - 1) % 9) + 1;
            wuNo.text = slot.ToString(); wuNoBg.color = me ? Bulb : tc; wuNo.color = me ? Ink : Color.white; wuLine.color = me ? Bulb : tc;
            wuKick.text = (me ? "내 타석 · " : "") + $"{slot}번 타자 · {Clubs.clubOf(ci).name}" + (b.h == -1 ? " · 좌타" : " · 우타");
            wuNm.text = b.name;
            var st = G.statList().FirstOrDefault(x => x.name == b.name);
            string line = "오늘 첫 타석"; if (st != null && st.pa > 0) line = $"오늘 {st.pa - st.bb}타수 {st.h}안타" + (st.hr > 0 ? $" · {st.hr}홈런" : "") + (st.rbi > 0 ? $" · {st.rbi}타점" : "") + (st.bb > 0 ? $" · {st.bb}볼넷" : "");
            var o = Occ(); int n = o.Count(x => x); if (n > 0) line += n == 3 ? " · 만루 찬스" : (o[1] || o[2]) ? " · 득점권 찬스" : "";
            wuSt.text = line;
            float w = Mathf.Max(460, Mathf.Max(Measure(wuNm.text, Disp, 52), Mathf.Max(Measure(wuKick.text, Black, 20), Measure(line, Body, 21))) + 110);
            wuMain.sizeDelta = new Vector2(w, 132); wuW = 96 + w;
            wuAt = Time.time; Sfx.Play("whoosh", 0.25f, 0);
        }
        void UpdateWalkup()
        {
            float a = Time.time - wuAt; float open = EaseOut(Mathf.Clamp01(a / 0.5f)), close = Mathf.Clamp01((a - 4.3f) / 0.35f);
            SetA(wuG, a > 4.65f || G.phase == "over" ? 0 : 1);
            wuR.sizeDelta = new Vector2(wuW * open * (1 - EaseOut(close)) + 0.01f, 132); wuIn.anchoredPosition = new Vector2(-40 * (1 - open), 0);
        }

        // ═════════ 이닝 종료 카드 ═════════
        RectTransform icR; CanvasGroup icG; Text icTop, icFoot; Text[] icName = new Text[2], icSc = new Text[2]; RectTransform[] icEm = new RectTransform[2]; Image[] icBar = new Image[2]; Poly icTopBg; float icAt = -99;
        void BuildInnCard()
        {
            icR = Rect(root, "InnCard", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 1080 * 0.14f), new Vector2(450, 220)); icG = Group(icR); DropShadow(icR, 30, 18, 0.45f);
            var top = TL(icR, "top", 0, 0, 200, 40); icTopBg = Poly(top, Seam, 0, 0, 15, 0); icTop = TTL(top, "t", 24, 0, 300, 40, "", Black, 21, Color.white);
            var body = TL(icR, "body", 0, 40, 450, 4.5f + 2 * 63); Img(body, Ink); Img(TL(body, "tb", 0, 0, 450, 4.5f), Chalk);
            for (int i = 0; i < 2; i++)
            {
                var r = TL(body, "r" + i, 0, 4.5f + i * 63, 450, 63); icBar[i] = Img(TL(r, "c", 0, 0, 7.5f, 63), Steel);
                if (i == 1) Img(TL(r, "l", 0, 0, 450, 1.5f), DimLine);
                icEm[i] = Emblem.Make(r, 0, 39); icEm[i].anchoredPosition = new Vector2(28, -12);
                icName[i] = TTL(r, "n", 81, 0, 280, 63, "", Black, 24, Chalk); icSc[i] = TTL(r, "s", 0, 0, 429, 63, "0", Num, 42, Chalk, TextAnchor.MiddleRight);
            }
            var foot = TL(icR, "foot", 0, 40 + 4.5f + 126, 450, 39); Img(foot, Ink2); icFoot = TTL(foot, "t", 21, 0, 420, 39, "", Body, 19, Steel);
        }
        void InnCard(int inning, int half, int runs, int[] sc)
        {
            icTop.text = $"<size=26><b>{inning}</b></size>회{(half == 0 ? "초" : "말")} 종료"; ((RectTransform)icTopBg.transform).sizeDelta = new Vector2(Measure(icTop.text, Black, 21) + 60, 40);
            for (int i = 0; i < 2; i++)
            {
                int ci = ClubOf(i); Emblem.Set(icEm[i], ci); icBar[i].color = Emblem.TeamColor(ci); icName[i].text = Clubs.clubOf(ci).name; icName[i].color = i == half ? Bulb : Chalk; icSc[i].text = sc[i].ToString();
            }
            icFoot.text = runs > 0 ? $"이번 이닝 <color=#ffc531><size=24>{runs}</size></color>점" : "이번 이닝 무득점";
            icAt = Time.time;
        }
        void UpdateInnCard()
        {
            float a = Time.time - icAt; float v = a < 0.3f ? a / 0.3f : a > 2.9f ? Mathf.Clamp01(1 - (a - 2.9f) / 0.3f) : 1; SetA(icG, G.phase == "over" ? 0 : v);
            icR.anchoredPosition = new Vector2(0, 1080 * 0.14f - 30 * (1 - EaseOutBack(Mathf.Clamp01(a / 0.45f))));
        }

        // ═════════ 결과 배너 (최소 표시 시간 큐) ═════════
        RectTransform bnR, bnSweep; Poly bnBg; Text bnT; float bnAt = -99, bnDur; bool bnBig; readonly List<(string, bool, bool)> bnQ = new List<(string, bool, bool)>(); float bnFlushAt = -1; int lastMsgId = -1;
        const float MIN = 1.1f;
        void BuildBanner()
        {
            bnR = Rect(root, "Banner", new Vector2(0.5f, 0.78f), new Vector2(0.5f, 1), Vector2.zero, new Vector2(600, 140)); bnBg = Poly(bnR, Ink); bnR.gameObject.AddComponent<RectMask2D>();
            bnSweep = Rect(bnR, "sweep", new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220, 400)); var sw = Poly(bnSweep, Color.white, 80, 0, 80, 0); sw.horizontal = true; sw.grad = new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, 0.4f), new Color(1, 1, 1, 0) };
            bnT = Txt(Rect(bnR, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(2000, 200)), "", Disp, 134, Color.white, TextAnchor.MiddleCenter);
            bnR.gameObject.SetActive(false);
        }
        void Banner(string text, bool big, bool hr)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!hr && revOn) return; // ABS 판독 중엔 가운데 배너 안 띄움
            bool showing = Time.time - bnAt < bnDur;
            if (!hr && !(big && !bnBig) && Time.time - bnAt < MIN && showing)
            {
                if (bnQ.Count > 2) bnQ.RemoveAt(0); bnQ.Add((text, big, hr)); if (bnQ.Count == 1) bnFlushAt = bnAt + MIN; return;
            }
            bnQ.Clear(); bnFlushAt = -1; ShowBanner(text, big, hr);
        }
        void ShowBanner(string text, bool big, bool hr)
        {
            bnAt = Time.time; bnBig = big; bnDur = hr ? 3.4f : big ? 2.6f : 1.9f;
            bool outK = System.Text.RegularExpressions.Regex.IsMatch(text, "아웃|삼진|병살|견제사|도루 저지|실책"), good = System.Text.RegularExpressions.Regex.IsMatch(text, "안타|루타|득점|볼넷|사구|도루 성공|세이프");
            bnBg.color = hr ? Bulb : outK ? Seam : good ? Turf : Ink; bnT.color = hr ? Ink : Color.white;
            int fs = hr ? 200 : big ? 134 : 57; bnT.fontSize = fs; bnT.text = text;
            float w = Mathf.Min(1890, Measure(text, Disp, fs) + fs * 1.8f), h = fs * 1.38f; bnR.sizeDelta = new Vector2(w, h); bnBg.Set(fs * 0.45f, 0, fs * 0.45f, 0);
            On(bnR, true); if (big) Sfx.Play("ui_cue", 0.35f, 0);
            float bw = w; Tween.Run(0.18f, 0.55f, u => bnSweep.anchoredPosition = new Vector2(Mathf.Lerp(-200, bw + 200, u), 0), Tween.InOutCubic, null, bnSweep);
            if (big) Tween.Run(0.1f, 0.5f, u => { var s2 = Mathf.LerpUnclamped(hr ? 1.35f : 1.18f, 1, u); bnT.rectTransform.localScale = new Vector3(bnT.rectTransform.localScale.x, s2, 1); }, Tween.OutBack, null, bnT);
            if (big) CastLine(text);
        }
        void UpdateBanner()
        {
            if (G.msgId != lastMsgId) { lastMsgId = G.msgId; bool hr = G.msgBig && G.msg.Contains("홈런"); Banner(G.msg, G.msgBig, hr); }
            if (bnFlushAt > 0 && Time.time >= bnFlushAt && bnQ.Count > 0) { var n = bnQ[0]; bnQ.RemoveAt(0); ShowBanner(n.Item1, n.Item2, n.Item3); bnFlushAt = bnQ.Count > 0 ? Time.time + MIN : -1; }
            float a = Time.time - bnAt; bool on = a < bnDur && G.phase != "over"; On(bnR, on); if (!on) return;
            // 웹 bannerIn: 가운데서 좌우로 열리며(마스크) 기울기가 풀림 (.42s)
            float u = Mathf.Clamp01(a / 0.42f), k = Mathf.Max(0.002f, EaseOutBack(u, 1.1f));
            bnR.localScale = new Vector3(k, 1, 1); bnT.rectTransform.localScale = new Vector3(1 / k, bnT.rectTransform.localScale.y, 1);
            float sk = bnT.fontSize * (0.45f + (1 - u) * 0.3f); bnBg.Set(sk, 0, sk, 0);
        }

        // ═════════ 피드백 한 줄 ═════════
        Text fbT; float fbAt = -99;
        void BuildFb() { fbT = Txt(Rect(root, "FB", new Vector2(0.5f, 0.37f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 50)), "", Black, 27, Color.white, TextAnchor.MiddleCenter); var s = fbT.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, 0.8f); s.effectDistance = new Vector2(0, -3); }
        public void Feedback(string t, Color c) { fbT.text = t; fbT.color = c; fbT.fontSize = 27; fbAt = Time.time; }
        void UpdateFb() { float a = Time.time - fbAt; var c = fbT.color; c.a = G.phase == "over" ? 0 : a < 0.2f ? a / 0.2f : Mathf.Clamp01(1 - (a - 2.6f) / 0.2f); fbT.color = c; }

        // ═════════ 토스트 (시점 바꾸기 등) ═════════
        RectTransform toR; CanvasGroup toG; Text toT; float toAt = -99;
        void BuildToast()
        {
            toR = Rect(root, "Toast", new Vector2(0.5f, 0.84f), new Vector2(0.5f, 1), Vector2.zero, new Vector2(400, 54)); Img(toR, Ink); toG = Group(toR);
            VBar(toR, false, 6, Bulb);
            toT = TTL(toR, "t", 27, 0, 1200, 54, "", Body, 21, Chalk);
        }
        void UpdateToast()
        {
            if (D.toastAt != toAt) { toAt = D.toastAt; toT.text = D.toast; toR.sizeDelta = new Vector2(Measure(D.toast, Body, 21) + 54, 54); }
            float a = Time.time - toAt; SetA(toG, a < 0.25f ? a / 0.25f : Mathf.Clamp01(1 - (a - 2.8f) / 0.25f));
        }

        // ═════════ ABS 챌린지 판독 화면 ═════════
        RectTransform revR; Text revTop, revSub, revResB, revResS; RectTransform revBarT, revBarB, revRes; Poly revResSBg; float revAt = -99; bool revOn; Dictionary<string, object> revEv;
        void BuildAbsRev()
        {
            revR = Rect(root, "AbsRev", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(revR);
            revBarT = Rect(revR, "bt", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 108)); revBarT.anchorMin = new Vector2(0, 1); revBarT.anchorMax = new Vector2(1, 1); Img(revBarT, Color.black);
            revBarB = Rect(revR, "bb", new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 108)); revBarB.anchorMin = new Vector2(0, 0); revBarB.anchorMax = new Vector2(1, 0); Img(revBarB, Color.black);
            var tp = TL(revR, "top", 42, 108 + 27, 420, 60); Img(tp, Ink); Img(TL(tp, "bl", 0, 0, 9, 60), Sky);
            revTop = TTL(tp, "t", 30, 0, 400, 60, "<color=#5ab8ff>ABS</color> CHALLENGE", Num, 45, Color.white); revTop.fontStyle = FontStyle.Italic;
            var sb = TL(revR, "sub", 42, 108 + 99, 500, 39); Img(sb, new Color(9 / 255f, 17 / 255f, 42 / 255f, 0.85f)); revSub = TTL(sb, "t", 18, 0, 600, 39, "", Body, 21, Hex("#cfd6e6"));
            revRes = Rect(revR, "res", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 108 + 21), new Vector2(600, 120));
            revResB = TTL(revRes, "b", 0, 0, 600, 66, "", Disp, 60, Chalk, TextAnchor.MiddleCenter); var sh = revResB.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.6f); sh.effectDistance = new Vector2(0, -6);
            var sp = TL(revRes, "s", 210, 72, 180, 45); revResSBg = Poly(sp, Chalk, 12, 0, 12, 0); revResS = TTL(sp, "t", 0, 0, 180, 45, "", Num, 39, Ink, TextAnchor.MiddleCenter); revResS.fontStyle = FontStyle.Italic;
            revR.gameObject.SetActive(false);
        }
        void UpdateAbsRev()
        {
            float a = Time.time - revAt; revOn = revEv != null && a < 5.0f && G.phase != "over"; On(revR, revOn); absRv = revOn && a > 1.8f;
            if (!revOn) return;
            float k = EaseOut(Mathf.Clamp01(a / 0.4f)); revBarT.sizeDelta = new Vector2(0, 108 * k); revBarB.sizeDelta = new Vector2(0, 108 * k);
            bool done = a > 1.8f; On(revRes, done);
            if (done) { float r = EaseOutBack(Mathf.Clamp01((a - 1.8f) / 0.6f)); revRes.localScale = Vector3.one * (0.7f + 0.3f * r); }
        }
        void AbsReview(GameEvent e)
        {
            revEv = e.d; revAt = Time.time; bool over = System.Convert.ToInt32(e["over"]) == 1, truth = System.Convert.ToInt32(e["truth"]) == 1, call = System.Convert.ToInt32(e["call"]) == 1;
            revSub.text = $"{e["by"]} 신청 · 원심 <color=#ffc531>{(call ? "스트라이크" : "볼")}</color>"; ((RectTransform)revSub.transform.parent).sizeDelta = new Vector2(Measure(revSub.text, Body, 21) + 36, 39);
            revResB.text = over ? "판정 번복" : "원심 유지"; revResB.color = over ? Sky : Chalk; revResS.text = truth ? "STRIKE" : "BALL";
            // 판정 카드도 판독 결과로 (1.8초 뒤 크게)
            var z = e["z"] as double[]; if (z != null) { var d = new Dictionary<string, object> { { "z", z }, { "x", e["x"] }, { "y", e["y"] }, { "s", truth ? 1 : 0 } }; ShowAbs(d); absAt = Time.time + 1.6f; }
        }

        // ═════════ 경기 결과 ═════════
        RectTransform ovR; Text ovT, ovSub; RectTransform ovFinal, ovLine; readonly List<int>[] line = { new List<int>(), new List<int>() };
        void BuildOver()
        {
            ovR = Rect(root, "Over", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(ovR); var bg = Poly(ovR, Color.white); bg.grad = new[] { new Color(5 / 255f, 10 / 255f, 26 / 255f, 0.92f), new Color(5 / 255f, 10 / 255f, 26 / 255f, 0.62f) }; bg.raycastTarget = true;
            ovT = Txt(Rect(ovR, "T", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(1600, 200)), "", Disp, 190, Chalk, TextAnchor.MiddleCenter);
            ovSub = Txt(Rect(ovR, "Sub", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -350), new Vector2(1600, 36)), "", Body, 22, Steel, TextAnchor.MiddleCenter);
            ovFinal = Rect(ovR, "Final", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -400), new Vector2(900, 102));
            ovLine = Rect(ovR, "Line", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -540), new Vector2(1200, 160)); Img(ovLine, Panel);
            OvButton("한 판 더", new Vector2(-170, 160), true, () => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name));
            OvButton("메뉴로", new Vector2(170, 160), false, () => Stinger.Load("Menu", "KBO 2026 · 홈런왕", "MAIN MENU", "", Ink, Ink3, Bulb));
            ovR.gameObject.SetActive(false);
        }
        void OvButton(string label, Vector2 pos, bool go, System.Action click)
        {
            var r = Rect(ovR, label, new Vector2(0.5f, 0), new Vector2(0.5f, 0), pos, new Vector2(300, 72)); var p = Poly(r, go ? Bulb : Panel, 12, 0, 12, 0); p.raycastTarget = true;
            if (!go) Frame(r, 1.5f, Line2);
            Txt(Rect(r, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 72)), label, Black, 28, go ? Ink : Chalk, TextAnchor.MiddleCenter);
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = r.GetComponent<Image>(); var cb = b.colors; cb.highlightedColor = new Color(1.1f, 1.1f, 1.1f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f); b.colors = cb;
            b.onClick.AddListener(() => { Sfx.Play("ui_select", 0.6f, 0); click(); });
        }
        void ShowOver()
        {
            On(ovR, true);
            if (line[G.half].Count < G.inning) line[G.half].Add(G.halfRuns);
            bool derby = Derby; string me = myTeam; int mi = me == "away" ? 0 : 1;
            Tween.Run(0, 0.55f, u => ovT.transform.localScale = Vector3.one * Mathf.LerpUnclamped(1.6f, 1, u), Tween.OutBack, null, ovT.transform);
            Tween.SlideIn(ovFinal, new Vector2(0, -60), 0.25f, 0.5f); Tween.SlideIn(ovLine, new Vector2(0, -60), 0.4f, 0.5f);
            bool win = G.winner == me; string tone = derby ? "derby" : G.winner == null ? "draw" : win ? "win" : "lose";
            ovT.text = derby ? "더비 종료" : G.winner == null ? "무승부" : win ? "승리!" : "패배"; ovT.color = tone == "lose" ? Steel : tone == "draw" ? Chalk : Bulb;
            ovSub.text = derby ? "" : (G.walkoff ? "끝내기로 경기 종료" : G.mercy ? "콜드 게임" : $"{G.inning}회 경기 종료");
            // 최종 점수 띠
            Clear(ovFinal);
            if (!derby)
            {
                float x = 0;
                for (int i = 0; i < 2; i++)
                {
                    int ci = ClubOf(i); bool w = G.score[i] > G.score[1 - i];
                    var fs = TL(ovFinal, "fs" + i, i == 0 ? 0 : 510, 0, 390, 102); Poly(fs, Ink, i == 0 ? 21 : 0, 0, i == 0 ? 0 : 21, 0);
                    Img(Rect(fs, "u", new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(390 - 21, 6)), Emblem.TeamColor(ci));
                    var e = Emblem.Make(fs, ci, 66); e.anchoredPosition = new Vector2(i == 0 ? 36 : 288, -18);
                    TTL(fs, "n", i == 0 ? 114 : 126, 0, 150, 102, Clubs.clubOf(ci).@short, Black, 27, Chalk, i == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
                    TTL(fs, "s", i == 0 ? 270 : 20, 0, 100, 102, G.score[i].ToString(), Num, 72, w ? Chalk : Steel, TextAnchor.MiddleCenter);
                }
                var mid = TL(ovFinal, "x", 390, 0, 120, 102); Img(mid, Seam); TTL(mid, "t", 0, 0, 120, 102, "FINAL", Num, 24, Color.white, TextAnchor.MiddleCenter);
                x = 900; ovFinal.sizeDelta = new Vector2(x, 102);
            }
            // 이닝별 점수
            Clear(ovLine);
            On(ovLine, !derby);
            if (!derby)
            {
                int nInn = Mathf.Max(G.innings, Mathf.Max(line[0].Count, line[1].Count)); float cw = 54, nameW = 200, W = nameW + cw * (nInn + 3) + 48; ovLine.sizeDelta = new Vector2(W, 168);
                var heads = Enumerable.Range(1, nInn).Select(n => n.ToString()).Concat(new[] { "R", "H", "E" }).ToArray();
                for (int c = 0; c < heads.Length; c++) TTL(ovLine, "h" + c, 24 + nameW + c * cw, 12, cw, 36, heads[c], NumS, 22, c >= nInn ? Bulb : Steel, TextAnchor.MiddleCenter);
                Img(TL(ovLine, "hl", 24, 50, W - 48, 1.5f), Line);
                for (int r = 0; r < 2; r++)
                {
                    float y = 58 + r * 48; int ci = ClubOf(r);
                    Img(TL(ovLine, "c" + r, 24, y + 9, 6, 30), Emblem.TeamColor(ci));
                    TTL(ovLine, "n" + r, 42, y, nameW - 20, 48, Clubs.clubOf(ci).name, Black, 21, Chalk);
                    for (int c = 0; c < nInn; c++) { string v = c < line[r].Count ? line[r][c].ToString() : (r == 1 && c == G.inning - 1 && G.half == 0 && G.phase == "over" ? "X" : ""); TTL(ovLine, $"v{r}_{c}", 24 + nameW + c * cw, y, cw, 48, v, Num, 27, Chalk, TextAnchor.MiddleCenter); }
                    int[] rhe = { G.score[r], G.hits[r], G.errs[r] };
                    for (int c = 0; c < 3; c++) TTL(ovLine, $"t{r}_{c}", 24 + nameW + (nInn + c) * cw, y, cw, 48, rhe[c].ToString(), Num, 30, c == 0 ? Bulb : Chalk, TextAnchor.MiddleCenter);
                }
            }
        }

        // ═════════ Esc 일시정지 메뉴 ═════════
        RectTransform psR; bool paused;
        void BuildPause()
        {
            psR = Rect(root, "Pause", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(psR); Img(psR, new Color(5 / 255f, 10 / 255f, 26 / 255f, 0.78f)).raycastTarget = true;
            Txt(Rect(psR, "T", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(1000, 140)), "일시정지", Disp, 110, Chalk, TextAnchor.MiddleCenter);
            PsButton("계속하기", 80, true, () => SetPause(false));
            PsButton("다시 하기", -10, false, () => { SetPause(false); UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name); });
            PsButton("설정", -100, false, () => { settingsOpen = true; psR.gameObject.SetActive(false); SettingsPanel.Open(root, () => { settingsOpen = false; if (paused) psR.gameObject.SetActive(true); }); });
            PsButton("메뉴로", -190, false, () => { SetPause(false); Stinger.Load("Menu", "KBO 2026 · 홈런왕", "MAIN MENU", "", Ink, Ink3, Bulb); });
            Txt(Rect(psR, "H", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -270), new Vector2(1000, 30)), "Esc = 계속", Body, 19, Steel, TextAnchor.MiddleCenter);
            psR.gameObject.SetActive(false);
        }
        void PsButton(string label, float y, bool go, System.Action click)
        {
            var r = Rect(psR, label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(420, 72)); Poly(r, go ? Bulb : Panel, 12, 0, 12, 0); var img = r.GetComponent<Image>(); img.raycastTarget = true;
            if (!go) Frame(r, 1.5f, Line2);
            Txt(Rect(r, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420, 72)), label, Black, 28, go ? Ink : Chalk, TextAnchor.MiddleCenter);
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img; var cb = b.colors; cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f); b.colors = cb;
            b.onClick.AddListener(() => { Sfx.Play("ui_select", 0.6f, 0); click(); });
        }
        bool settingsOpen;
        void SetPause(bool on) { paused = on; Time.timeScale = on ? 0 : 1; AudioListener.pause = on; On(psR, on); }
        void OnDisable() { if (paused) { Time.timeScale = 1; AudioListener.pause = false; } }

        // ═════════ 타격 순간 섬광 ═════════
        Image impFlash, impRing, scrFlash;
        void BuildImpact()
        {
            impRing = Box(root, "ImpactRing", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10), Color.white); impRing.sprite = Ring; impRing.gameObject.SetActive(false);
            impFlash = Box(root, "ImpactFlash", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10), Color.white); impFlash.sprite = Circle; impFlash.gameObject.SetActive(false);
            scrFlash = Box(root, "ScreenFlash", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(1, 1, 1, 0)); Fill(scrFlash.rectTransform); scrFlash.gameObject.SetActive(false);
        }
        void Impact(string grade, float ev, bool foul)
        {
            var sp = D.cam.WorldToScreenPoint(D.ball.position); if (sp.z <= 0) return;
            var pos = new Vector2(sp.x / K, sp.y / K); float big = foul ? 0.6f : grade == "perfect" ? 1.6f : grade == "good" ? 1.15f : 0.8f;
            Color c = grade == "perfect" ? new Color(1f, 0.86f, 0.4f) : Color.white;
            impFlash.rectTransform.anchoredPosition = impRing.rectTransform.anchoredPosition = pos; impFlash.gameObject.SetActive(true); impRing.gameObject.SetActive(true);
            Tween.Run(0, 0.22f, u => { impFlash.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(40, 260 * big, u); impFlash.color = new Color(c.r, c.g, c.b, (1 - u) * 0.85f); }, Tween.OutCubic, () => impFlash.gameObject.SetActive(false), impFlash);
            Tween.Run(0, 0.4f, u => { impRing.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(60, 520 * big, u); impRing.color = new Color(c.r, c.g, c.b, (1 - u) * 0.9f); }, Tween.OutExpo, () => impRing.gameObject.SetActive(false), impRing);
            if (!foul && grade == "perfect") { scrFlash.gameObject.SetActive(true); Tween.Run(0, 0.25f, u => scrFlash.color = new Color(1, 0.97f, 0.88f, 0.38f * (1 - u)), Tween.OutCubic, () => scrFlash.gameObject.SetActive(false), scrFlash); }
        }

        // ═════════ 이벤트 ═════════
        void OnEv(GameEvent e)
        {
            switch (e.e)
            {
                case "batterUp": Walkup(); break;
                case "inningEnd": { int h = System.Convert.ToInt32(e["half"]), runs = System.Convert.ToInt32(e["runs"]); line[h].Add(runs); var sc = e["sc"] as int[] ?? new[] { G.score[0], G.score[1] }; if (!Derby) { innPend = (System.Convert.ToInt32(e["inning"]), h, runs, sc); innPendAt = Time.time + 0.6f; } break; }
                case "gameEnd": GameSet(); break;
                case "absReview": AbsReview(e); break;
                case "hr": if (G.pitch != null) hrPid = G.pitch.id; hrEv.text = $"{e["ev"]}<size=26><color=#d6dbe6> km/h</color></size>"; hrLa.text = $"{e["la"]}<size=26><color=#d6dbe6> °</color></size>"; hrD.text = $"{e["dist"]}<size=26><color=#d6dbe6> m</color></size>"; hrAt = Time.time; break;
                case "contact": if (e["grade"] as string == "perfect" && Time.time - fbAt < 0.5f) { fbT.color = Bulb; fbT.fontSize = 38; } break;
            }
        }
        // 공수 교대: 중계식 와이프 (끝난 이닝 득점 → 다음 공격 팀 · 점수). 경기가 끝나는 이닝이면 GAME SET 이 대신
        (int inn, int half, int runs, int[] sc)? innPend; float innPendAt;
        void InningStinger()
        {
            if (innPend == null || Time.time < innPendAt) return; var p = innPend.Value; innPend = null;
            if (G.phase == "over") return;
            int nextHalf = 1 - p.half, nextInn = p.half == 1 ? p.inn + 1 : p.inn; int bi = nextHalf == 0 ? 0 : 1, fi = 1 - bi;
            var bc = Clubs.clubOf(ClubOf(bi)); var a = Clubs.clubOf(ClubOf(0)); var h = Clubs.clubOf(ClubOf(1));
            string kick = $"{p.inn}회{(p.half == 0 ? "초" : "말")} 종료 · " + (p.runs > 0 ? $"이번 이닝 {p.runs}점" : "무득점");
            Stinger.Play(kick, $"{nextInn}회{(nextHalf == 0 ? "초" : "말")}", $"{bc.name} 공격      {a.@short} {p.sc[0]} : {p.sc[1]} {h.@short}",
                Color.Lerp(Emblem.TeamColor(ClubOf(fi)), Color.black, 0.3f), Ink, Emblem.TeamColor(ClubOf(bi)), null, 1.3f);
        }
        bool overReady; float overAt = -1;
        void GameSet()
        {
            overAt = Time.time + 4f; // 이벤트가 안 와도 결과 화면은 뜨게
            var a = Clubs.clubOf(ClubOf(0)); var h = Clubs.clubOf(ClubOf(1));
            bool win = G.winner == myTeam; string title = Derby ? "DERBY OVER" : G.walkoff ? "WALK-OFF!" : "GAME SET";
            int wi = G.winner == "home" ? 1 : 0;
            Stinger.Play(Derby ? "HOME RUN DERBY" : "FINAL", title, Derby ? "" : $"{a.@short} {G.score[0]} : {G.score[1]} {h.@short}",
                Ink, Color.Lerp(Emblem.TeamColor(ClubOf(1 - wi)), Color.black, 0.3f), win ? Bulb : Emblem.TeamColor(ClubOf(wi)), () => overReady = true, 1.4f);
        }
        void OnPitchSent(float lv)
        {
            var pb = G.R.perfectPitch; bool pf = lv >= pb[0] && lv <= pb[1];
            string txt = lv > 1.0f ? "과투구! 제구 흔들림" : pf ? "퍼펙트 투구! 공 끝 살아있다" : lv < 0.6f ? "힘 빠진 공" : "좋아";
            Feedback($"{txt} ({Mathf.RoundToInt(lv * 100)}%)", pf ? Hex("#4fd18b") : lv > 1 ? Hex("#ff8a80") : Hex("#ffcf3f"));
        }

        // ═════════ 프레임 ═════════
        void Update()
        {
            if (G == null || G.phase == "lobby") return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && G.phase != "over" && !settingsOpen) SetPause(!paused);
            if (paused) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            TrackSeq();
            UpdatePci(); UpdateBug(); UpdateMatchup(); UpdateRole(); UpdateCoach(); UpdateCue(); UpdatePtype(); UpdateChal();
            UpdateSwa(); UpdateHit(); UpdatePitchBar(); UpdateGauge(); UpdateMinimap(); UpdateAbs(); UpdateBunt(); UpdateHint(); UpdateCast();
            UpdateWalkup(); UpdateInnCard(); UpdateAbsRev(); UpdateBanner(); UpdateFb(); UpdateToast();
            InningStinger();
            if (G.phase == "over" && !ovR.gameObject.activeSelf && (overReady || (overAt > 0 && Time.time > overAt) || overAt < 0 && (overAt = Time.time + 4f) < 0)) ShowOver();
            bool hud = G.phase != "over"; On(bug, hud); On(mu, hud); On(roleBg, hud);
            Perf.Add("hud", sw.Elapsed.TotalMilliseconds);
        }
    }
}
