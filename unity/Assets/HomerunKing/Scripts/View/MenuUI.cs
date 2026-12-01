// MenuUI.cs — 메인 메뉴 (콘솔 야구 게임식 프런트엔드)
//  메인: 키아트가 천천히 줌인, 왼쪽에 큰 기울임 메뉴(영문 소제목 + 한글)가 차례로 밀려 들어옴, 마우스 올리면 금색 띠가 깔리고 설명이 바뀜
//  매치업: 두 구단 패널(팀 색 그라데이션 · 큰 엠블럼 · ◀▶ 로 바꾸기) + VS + 규칙·이닝 칩 + PLAY BALL → 중계식 전환(Stinger)으로 경기 씬
//  Esc = 뒤로
using HomerunKing.Net;
using HomerunKing.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static HomerunKing.View.UIKit;

namespace HomerunKing.View
{
    public class MenuUI : MonoBehaviour
    {
        public Texture2D background, logo;
        RectTransform root, bgR, main, setup, descR; Text descT, descK; bool practice, inSetup;
        readonly System.Collections.Generic.List<RectTransform> items = new System.Collections.Generic.List<RectTransform>();
        // 매치업
        RectTransform[] teamPanel = new RectTransform[2]; Poly[] teamBg = new Poly[2]; RectTransform[] teamEm = new RectTransform[2]; Text[] teamName = new Text[2], teamCity = new Text[2];
        Text ruleV, innV; RectTransform vs;

        static readonly (string k, string t, string d)[] MENU = {
            ("EXHIBITION", "1대1 경기", "구단을 골라 CPU 와 한 경기. 공격은 타격, 수비는 투구."),
            ("BATTING PRACTICE", "타격 연습", "아웃 걱정 없이 마음껏 치기. 구종·코스 감 잡기."),
            ("HOME RUN DERBY", "홈런 더비", "아웃 10개 전에 몇 개나 넘길 수 있을까."),
            ("ONLINE MATCH", "온라인 대전", "친구와 1대1. 방을 만들고 4자리 코드를 알려 주거나, 받은 코드로 참가."),
            ("SETTINGS", "설정", "화면 · 소리 · 타격 시점 · 화면 흔들림 · 조작 안내."),
            ("QUIT", "종료", "게임을 끝냅니다.") };

        void Start()
        {
            Time.timeScale = 1; AudioListener.pause = false;
            root = (RectTransform)Canvas("Menu").transform;
            // ── 배경: 키아트 + 왼쪽 어둡게 + 아래 비네트 ──
            bgR = Rect(root, "BG", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero); Fill(bgR);
            var bg = Img(bgR, background ? Color.white : NavyD); if (background) bg.sprite = Sprite(background);
            var sh = Rect(root, "Shade", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(sh); var sp = Poly(sh, Color.white); sp.horizontal = true;
            sp.grad = new[] { new Color(0.02f, 0.04f, 0.1f, 0.96f), new Color(0.02f, 0.04f, 0.1f, 0.82f), new Color(0.02f, 0.04f, 0.1f, 0.15f), new Color(0.02f, 0.04f, 0.1f, 0.35f) }; sp.at = new[] { 0, 0.32f, 0.62f, 1 };
            var vg = Rect(root, "Vignette", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(vg); var vp = Poly(vg, Color.white); vp.grad = new[] { new Color(0, 0, 0, 0.7f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.45f) }; vp.at = new[] { 0, 0.3f, 0.8f, 1 };
            // ── 상단 로고 ──
            var lg = Rect(root, "Logo", new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -70), new Vector2(520, 150));
            if (logo) { var li = Img(lg, Color.white); li.sprite = Sprite(logo); li.preserveAspect = true; }
            else
            {
                var t = Txt(lg, "WALK-OFF", Num, 120, Chalk, TextAnchor.MiddleLeft); t.fontStyle = FontStyle.Italic;
                Img(Rect(lg, "Slash", new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, -6), new Vector2(380, 8)), Bulb);
            }
            Tween.Run(0.05f, 0.6f, k => { lg.localScale = Vector3.one * Mathf.LerpUnclamped(1.25f, 1, k); }, Tween.OutBack);
            var ver = Txt(Rect(root, "Ver", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 30), new Vector2(600, 30)), "KBO 2026 · 홈런왕", Body, 20, A(Chalk, 0.4f), TextAnchor.MiddleRight);

            BuildMain(); BuildSetup(); BuildDesc();
            ShowMain(true);
            // 점검용(캡처): PlayerPrefs hk_menutest 1 = 매치업 화면 열기, 2 = 매치업 후 경기 시작 전환
            int mt = PlayerPrefs.GetInt("hk_menutest", 0);
            if (mt >= 1) Tween.Run(1.2f, 0.01f, _ => { }, null, () => Pick(0));
            if (mt >= 2) Tween.Run(3.5f, 0.01f, _ => { }, null, Go);
        }

        // ═════════ 메인 메뉴 ═════════
        void BuildMain()
        {
            main = Rect(root, "Main", new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -270), new Vector2(900, 760));
            for (int i = 0; i < MENU.Length; i++)
            {
                int k = i; var (kick, title, d) = MENU[i];
                var it = Rect(main, title, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -i * 108), new Vector2(760, 116));
                var hl = Rect(it, "HL", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(-30, -6), new Vector2(0, 92)); var hp = Poly(hl, Bulb, 30, 0, 30, 0);
                var kt = Txt(Rect(it, "K", new Vector2(0, 1), new Vector2(0, 1), new Vector2(4, -2), new Vector2(700, 30)), kick, Num, 26, Bulb, TextAnchor.MiddleLeft); kt.fontStyle = FontStyle.Italic;
                var tt = Txt(Rect(it, "T", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -26), new Vector2(760, 86)), title, Black, 66, Chalk, TextAnchor.MiddleLeft);
                var hit = Img(it, new Color(0, 0, 0, 0)); hit.raycastTarget = true;
                var mi = it.gameObject.AddComponent<HoverHit>();
                mi.onEnter = () => { Sfx.Play("ui_hover", 0.35f, 0); Desc(kick, d); Tween.Run(0, 0.22f, u => { hl.sizeDelta = new Vector2(Mathf.Lerp(hl.sizeDelta.x, 640, u), 92); tt.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(0, 34, u), -26); kt.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(4, 38, u), -2); }, Tween.OutExpo, null, hl); tt.color = Ink; kt.color = Ink; };
                mi.onExit = () => { Tween.Run(0, 0.2f, u => { hl.sizeDelta = new Vector2(Mathf.Lerp(hl.sizeDelta.x, 0, u), 92); tt.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(34, 0, u), -26); kt.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(38, 4, u), -2); }, Tween.OutCubic, null, hl); tt.color = Chalk; kt.color = Bulb; };
                mi.onClick = () => { Sfx.Play("ui_select", 0.6f, 0); Pick(k); };
                items.Add(it);
            }
        }
        void BuildDesc()
        {
            descR = Rect(root, "Desc", new Vector2(0, 0), new Vector2(0, 0), new Vector2(110, 90), new Vector2(760, 90));
            Img(Rect(descR, "bar", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(6, 70)), Bulb);
            descK = Txt(Rect(descR, "K", new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -6), new Vector2(700, 28)), "", Num, 24, Bulb, TextAnchor.MiddleLeft); descK.fontStyle = FontStyle.Italic;
            descT = Txt(Rect(descR, "T", new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -38), new Vector2(700, 40)), "", Body, 26, A(Chalk, 0.85f), TextAnchor.MiddleLeft);
            Desc(MENU[0].k, MENU[0].d);
        }
        void Desc(string k, string d) { descK.text = k; descT.text = d; Tween.Run(0, 0.25f, u => descT.color = A(Chalk, 0.85f * u)); }
        void Pick(int i)
        {
            if (i == 5) { Application.Quit(); return; }
            if (i == 4) { SettingsPanel.Open(root); return; }
            if (i == 3) { OpenOnline(); return; }
            if (i == 2) { MatchSetup.mode = "derby"; MatchSetup.practice = false; Go(); return; }
            practice = i == 1; MatchSetup.practice = practice; MatchSetup.mode = practice ? "practice" : "game"; ShowSetup();
        }
        void ShowMain(bool first)
        {
            inSetup = false; main.gameObject.SetActive(true); descR.gameObject.SetActive(true);
            for (int i = 0; i < items.Count; i++) { var g = CG(items[i]); Tween.SlideIn(items[i], new Vector2(-260, 0), (first ? 0.35f : 0.05f) + i * 0.07f, 0.55f, g); }
            if (!first) HideSetup();
        }

        // ═════════ 매치업 ═════════
        void BuildSetup()
        {
            setup = Rect(root, "Setup", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(setup);
            var hd = Txt(Rect(setup, "H", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -200), new Vector2(1200, 50)), "MATCHUP", Num, 44, Bulb, TextAnchor.MiddleCenter); hd.fontStyle = FontStyle.Italic;
            for (int s = 0; s < 2; s++)
            {
                int side = s; float x = s == 0 ? -430 : 430;
                var p = teamPanel[s] = Rect(setup, s == 0 ? "Me" : "Cpu", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 40), new Vector2(680, 470));
                teamBg[s] = Poly(p, Color.white, s == 0 ? 0 : 60, s == 0 ? 60 : 0, s == 0 ? 0 : 0, s == 0 ? 0 : 60); teamBg[s].grad = new[] { Color.black, Color.white };
                var tag = Txt(Rect(p, "Tag", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(600, 34)), s == 0 ? "내 구단 · 원정" : "상대 구단 · 홈", Black, 24, A(Chalk, 0.8f), TextAnchor.MiddleCenter);
                teamEm[s] = Emblem.Make(p, 0, 230); teamEm[s].anchorMin = teamEm[s].anchorMax = new Vector2(0.5f, 1); teamEm[s].pivot = new Vector2(0.5f, 1); teamEm[s].anchoredPosition = new Vector2(0, -70);
                teamName[s] = Txt(Rect(p, "N", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 92), new Vector2(680, 90)), "", Disp, 70, Color.white, TextAnchor.MiddleCenter);
                var nsh = teamName[s].gameObject.AddComponent<UnityEngine.UI.Shadow>(); nsh.effectColor = new Color(0, 0, 0, 0.5f); nsh.effectDistance = new Vector2(0, -5);
                teamCity[s] = Txt(Rect(p, "C", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(680, 40)), "", Num, 30, A(Chalk, 0.85f), TextAnchor.MiddleCenter); teamCity[s].fontStyle = FontStyle.Italic;
                Arrow(p, "◀", new Vector2(0, 0.5f), new Vector2(60, 40), () => ChangeClub(side, -1));
                Arrow(p, "▶", new Vector2(1, 0.5f), new Vector2(-60, 40), () => ChangeClub(side, 1));
            }
            vs = Rect(setup, "VS", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(260, 200));
            var vt = Txt(vs, "VS", Num, 150, Chalk, TextAnchor.MiddleCenter); vt.fontStyle = FontStyle.Italic; var vsh = vt.gameObject.AddComponent<UnityEngine.UI.Shadow>(); vsh.effectColor = new Color(0, 0, 0, 0.6f); vsh.effectDistance = new Vector2(0, -8);
            // 옵션 칩
            ruleV = Chip(new Vector2(-250, -290), "규칙", () => { MatchSetup.rules = MatchSetup.rules == "casual" ? "real" : "casual"; Refresh(); });
            innV = Chip(new Vector2(250, -290), "이닝", () => { int[] o = { 1, 3, 5, 9 }; int i = System.Array.IndexOf(o, MatchSetup.innings); MatchSetup.innings = o[((i < 0 ? 1 : i) + 1) % o.Length]; Refresh(); });
            // 버튼
            BigButton(new Vector2(0, -420), "PLAY BALL", true, Go);
            BigButton(new Vector2(-560, -420), "뒤로  Esc", false, () => ShowMain(false), 300);
            setup.gameObject.SetActive(false);
        }
        void Arrow(RectTransform p, string s, Vector2 anchor, Vector2 pos, System.Action f)
        {
            var r = Rect(p, s, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(80, 120)); var i = Img(r, new Color(0, 0, 0, 0.25f), Round); i.raycastTarget = true;
            var t = Txt(Rect(r, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80, 120)), s, Black, 40, Chalk, TextAnchor.MiddleCenter);
            var mi = r.gameObject.AddComponent<HoverHit>(); mi.onEnter = () => { i.color = new Color(1, 1, 1, 0.25f); }; mi.onExit = () => { i.color = new Color(0, 0, 0, 0.25f); };
            mi.onClick = () => { Sfx.Play("ui_toggle", 0.5f, 0); f(); Tween.Pop(r, 0.8f, 0.25f); };
        }
        Text Chip(Vector2 pos, string label, System.Action f)
        {
            var r = Rect(setup, label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(440, 74)); var bg = Poly(r, Panel, 18, 0, 18, 0); var img = r.GetComponent<Image>(); img.raycastTarget = true;
            Txt(Rect(r, "L", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(120, 74)), label, Body, 26, Steel, TextAnchor.MiddleLeft);
            var v = Txt(Rect(r, "V", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(300, 74)), "", Black, 32, Chalk, TextAnchor.MiddleRight);
            var mi = r.gameObject.AddComponent<HoverHit>(); mi.onEnter = () => { img.color = Ink3; Sfx.Play("ui_hover", 0.3f, 0); }; mi.onExit = () => { img.color = Panel; };
            mi.onClick = () => { Sfx.Play("ui_toggle", 0.5f, 0); f(); Tween.Pop(v.transform, 1.2f, 0.25f); };
            return v;
        }
        void BigButton(Vector2 pos, string label, bool go, System.Action f, float w = 560)
        {
            var r = Rect(setup, label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(w, 100)); Poly(r, go ? Bulb : Panel, 26, 0, 26, 0); var img = r.GetComponent<Image>(); img.raycastTarget = true;
            var t = Txt(Rect(r, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, 100)), label, go ? Num : Black, go ? 58 : 32, go ? Ink : Chalk, TextAnchor.MiddleCenter); if (go) t.fontStyle = FontStyle.Italic;
            var mi = r.gameObject.AddComponent<HoverHit>();
            mi.onEnter = () => { Sfx.Play("ui_hover", 0.35f, 0); Tween.Run(0, 0.2f, u => r.localScale = Vector3.one * Mathf.Lerp(1, 1.06f, u), Tween.OutBack, null, r); if (!go) img.color = Ink3; };
            mi.onExit = () => { Tween.Run(0, 0.2f, u => r.localScale = Vector3.one * Mathf.Lerp(1.06f, 1, u), Tween.OutCubic, null, r); if (!go) img.color = Panel; };
            mi.onClick = () => { Sfx.Play("ui_select", 0.7f, 0); f(); };
        }
        void ChangeClub(int side, int d)
        {
            int n = Clubs.N; if (side == 0) { do MatchSetup.myClub = (MatchSetup.myClub + d + n) % n; while (MatchSetup.myClub == MatchSetup.cpuClub); }
            else { do MatchSetup.cpuClub = (MatchSetup.cpuClub + d + n) % n; while (MatchSetup.myClub == MatchSetup.cpuClub); }
            Refresh(); var e = teamEm[side]; Tween.Run(0, 0.35f, u => e.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1, u), Tween.OutBack, null, e);
        }
        void Refresh()
        {
            int[] c = { MatchSetup.myClub, MatchSetup.cpuClub };
            for (int s = 0; s < 2; s++)
            {
                var cl = Clubs.clubOf(c[s]); Emblem.Set(teamEm[s], c[s]); teamName[s].text = cl.name; teamCity[s].text = $"{cl.city} · {cl.en}";
                var tc = Emblem.TeamColor(c[s]); teamBg[s].grad = new[] { Color.Lerp(tc, Color.black, 0.65f), Color.Lerp(tc, Color.black, 0.1f) }; teamBg[s].SetVerticesDirty();
            }
            ruleV.text = MatchSetup.rules == "casual" ? "캐주얼" : "리얼 (ABS)";
            innV.text = practice ? "—" : $"{MatchSetup.innings}이닝";
        }
        void ShowSetup()
        {
            inSetup = true; Refresh();
            for (int i = 0; i < items.Count; i++) { int k = i; var g = CG(items[k]); Tween.SlideOut(items[k], new Vector2(-320, 0), i * 0.04f, 0.25f, g, () => { if (inSetup) main.gameObject.SetActive(false); }); }
            descR.gameObject.SetActive(false);
            setup.gameObject.SetActive(true);
            var sg = CG(setup); sg.alpha = 0; Tween.Fade(sg, 1, 0.3f, 0.15f);
            Tween.SlideIn(teamPanel[0], new Vector2(-700, 0), 0.15f, 0.6f); Tween.SlideIn(teamPanel[1], new Vector2(700, 0), 0.15f, 0.6f);
            Tween.Run(0.45f, 0.5f, u => vs.localScale = Vector3.one * Mathf.LerpUnclamped(2.4f, 1, u), Tween.OutBack, null, vs);
        }
        void HideSetup() { var sg = CG(setup); Tween.Fade(sg, 0, 0.2f); Tween.Run(0.2f, 0.01f, _ => { if (!inSetup) setup.gameObject.SetActive(false); }); }

        static CanvasGroup CG(RectTransform r) => r.TryGetComponent<CanvasGroup>(out var g) ? g : r.gameObject.AddComponent<CanvasGroup>();
        void Update()
        {
            // 배경 천천히 줌 (켄 번스)
            float z = 1.04f + 0.04f * Mathf.Sin(Time.unscaledTime * 0.05f); bgR.localScale = Vector3.one * z; bgR.anchoredPosition = new Vector2(Mathf.Sin(Time.unscaledTime * 0.03f) * 20, 0);
            if (inSetup && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ShowMain(false);
            if (online != null && online.gameObject.activeSelf) PollOnline();
        }

        // ═════════ 온라인 대전 (1:1 · 락스텝) ═════════
        //  방 만들기: 클라우드플레어 중계 서버에 4자리 방 코드로 접속해 기다림 → 친구가 '참가'에 그 코드 입력
        //  연결되면 게스트가 HELLO(이름·구단) → 호스트가 START(시드·규칙·이닝·양 팀 구단) → 둘 다 경기 씬으로
        RectTransform online; Text onStatus; InputField ipField; NetLink link; bool helloSent, starting;
        void OpenOnline()
        {
            if (online == null) BuildOnline();
            online.gameObject.SetActive(true); var g = CG(online); g.alpha = 0; Tween.Fade(g, 1, 0.25f);
            SetStatus("방을 만들거나, 친구가 알려 준 4자리 방 코드로 참가하세요.");
        }
        void CloseOnline()
        {
            if (link != null && !starting) { link.Close(); link = null; }
            helloSent = false; if (online != null) online.gameObject.SetActive(false);
        }
        void BuildOnline()
        {
            online = Rect(root, "Online", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(online);
            var dim = Img(online, new Color(0.01f, 0.02f, 0.06f, 0.82f)); dim.raycastTarget = true;
            var box = Rect(online, "Box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 640)); Poly(box, Panel, 40, 0, 40, 0);
            var hd = Txt(Rect(box, "H", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(1000, 60)), "ONLINE MATCH", Num, 52, Bulb, TextAnchor.MiddleCenter); hd.fontStyle = FontStyle.Italic;
            Txt(Rect(box, "Sub", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(1000, 36)), "1대1 · 방장 = 원정(선공) · 참가자 = 홈 · 각자 메뉴에서 고른 구단으로", Body, 22, A(Chalk, 0.7f), TextAnchor.MiddleCenter);
            OnButton(box, new Vector2(-250, 60), "방 만들기", true, () =>
            {
                CloseLink(); link = NetLink.Host();
                SetStatus($"방 코드  <size=40><color=#ffc531>{link.Code}</color></size>   친구에게 알려 주세요 · 기다리는 중…");
                GUIUtility.systemCopyBuffer = link.Code;
            });
            // IP 입력칸
            var ir = Rect(box, "IP", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(250, 100), new Vector2(440, 70)); var ibg = Img(ir, Ink3, Round); ibg.raycastTarget = true;
            ipField = ir.gameObject.AddComponent<InputField>();
            var it = Txt(Rect(ir, "T", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), "", Black, 30, Chalk, TextAnchor.MiddleLeft); FillPad(it.rectTransform, 20, 0, 20, 0); it.supportRichText = false;
            var ph = Txt(Rect(ir, "P", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), "방 코드 4자리 (예: K7Q2)", Body, 24, A(Steel, 0.8f), TextAnchor.MiddleLeft); FillPad(ph.rectTransform, 20, 0, 20, 0);
            ipField.textComponent = it; ipField.placeholder = ph; ipField.characterLimit = 4; ipField.characterValidation = InputField.CharacterValidation.Alphanumeric;
            OnButton(box, new Vector2(250, 10), "참가", true, () =>
            {
                var code = (ipField.text ?? "").Trim().ToUpperInvariant(); if (code.Length != 4) { SetStatus("4자리 방 코드를 입력하세요."); return; }
                CloseLink(); link = NetLink.Join(code); helloSent = false;
                SetStatus($"방 {code} 에 접속 중…");
            });
            onStatus = Txt(Rect(box, "Status", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 170), new Vector2(1000, 80)), "", Body, 24, Chalk, TextAnchor.MiddleCenter);
            OnButton(box, new Vector2(0, -250), "뒤로  Esc", false, CloseOnline, 300);
            online.gameObject.SetActive(false);
        }
        void OnButton(RectTransform p, Vector2 pos, string label, bool hot, System.Action f, float w = 420)
        {
            var r = Rect(p, label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(w, 86)); Poly(r, hot ? Bulb : Ink3, 22, 0, 22, 0); var img = r.GetComponent<Image>(); img.raycastTarget = true;
            Txt(Rect(r, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, 86)), label, Black, 34, hot ? Ink : Chalk, TextAnchor.MiddleCenter);
            var mi = r.gameObject.AddComponent<HoverHit>();
            mi.onEnter = () => { Sfx.Play("ui_hover", 0.35f, 0); Tween.Run(0, 0.18f, u => r.localScale = Vector3.one * Mathf.Lerp(1, 1.05f, u), Tween.OutBack, null, r); };
            mi.onExit = () => { Tween.Run(0, 0.18f, u => r.localScale = Vector3.one * Mathf.Lerp(1.05f, 1, u), Tween.OutCubic, null, r); };
            mi.onClick = () => { Sfx.Play("ui_select", 0.6f, 0); f(); };
        }
        void SetStatus(string t) { if (onStatus != null) onStatus.text = t; }
        void CloseLink() { if (link != null) { link.Close(); link = null; } }
        void PollOnline()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !starting) { CloseOnline(); return; }
            if (link == null || starting) return;
            if (link.error != null) { SetStatus(link.error); CloseLink(); return; }
            if (!link.connected) return;
            if (!link.IsHost && !helloSent) { helloSent = true; link.Send($"HELLO|{Clubs.clubOf(MatchSetup.myClub).@short}|{MatchSetup.myClub}"); SetStatus("연결됨 · 방장이 경기를 시작하는 중…"); }
            while (link.TryRecv(out var m))
            {
                var q = m.Split('|');
                if (link.IsHost && q[0] == "HELLO" && q.Length >= 3)
                {   // 방장: 시드·규칙 정해서 START
                    int gc = int.Parse(q[2]); if (gc == MatchSetup.myClub) gc = (gc + 1) % Clubs.N;
                    uint seed = (uint)System.DateTime.Now.Ticks ^ 0x9E3779B9u;
                    var rules = MatchSetup.rules; int inn = MatchSetup.innings;
                    link.Send($"START|{seed}|{rules}|{inn}|{MatchSetup.myClub}|{gc}|{Clubs.clubOf(MatchSetup.myClub).@short}|{q[1]}");
                    BeginOnline(seed, rules, inn, MatchSetup.myClub, gc, Clubs.clubOf(MatchSetup.myClub).@short, q[1]);
                    return;
                }
                if (!link.IsHost && q[0] == "START" && q.Length >= 8)
                {
                    BeginOnline(uint.Parse(q[1]), q[2], int.Parse(q[3]), int.Parse(q[4]), int.Parse(q[5]), q[6], q[7]);
                    return;
                }
            }
        }
        void BeginOnline(uint seed, string rules, int inn, int hc, int gc, string hn, string gn)
        {
            starting = true;
            MatchSetup.seed = seed; MatchSetup.rules = rules; MatchSetup.innings = inn; MatchSetup.hostClub = hc; MatchSetup.guestClub = gc;
            MatchSetup.hostName = hn; MatchSetup.guestName = gn; MatchSetup.mode = "game"; MatchSetup.practice = false;
            NetLink.Current = link;
            SetStatus("경기 시작!");
            var ca = Clubs.clubOf(hc); var ch = Clubs.clubOf(gc);
            Stinger.Load("Game", "KBO 2026 · 잠실 · ONLINE", "PLAY BALL", $"{ca.name}  vs  {ch.name}", Color.Lerp(Emblem.TeamColor(gc), Color.black, 0.35f), Ink, Emblem.TeamColor(hc));
        }

        void Go()
        {
            int a = MatchSetup.myClub, h = MatchSetup.cpuClub; var ca = Clubs.clubOf(a); var ch = Clubs.clubOf(h);
            string sub = MatchSetup.mode == "derby" ? "아웃 10개 전에 최대한 많이" : MatchSetup.practice ? "마음껏 치기" : $"{ca.name}  vs  {ch.name}";
            string title = MatchSetup.mode == "derby" ? "HOME RUN DERBY" : MatchSetup.practice ? "BATTING PRACTICE" : "PLAY BALL";
            Stinger.Load("Game", "KBO 2026 · 잠실", title, sub, Color.Lerp(Emblem.TeamColor(h), Color.black, 0.35f), Ink, Emblem.TeamColor(a));
        }
    }
}
