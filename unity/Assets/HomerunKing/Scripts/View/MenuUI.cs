// MenuUI.cs — 메인 메뉴 (웹판 키아트·로고): 1대1 경기 / 타격 연습, 구단·규칙·이닝 고르기
using HomerunKing.Sim;
using UnityEngine;
using UnityEngine.UI;
using static HomerunKing.View.UIKit;

namespace HomerunKing.View
{
    public class MenuUI : MonoBehaviour
    {
        public Texture2D background, logo;
        Text myT, cpuT, ruleT, innT; RectTransform main, setup; bool practice;

        void Start()
        {
            var c = Canvas("Menu").transform;
            var bg = Box(c, "BG", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.white); Fill(bg.rectTransform);
            if (background) { bg.sprite = Sprite(background); bg.preserveAspect = false; } else bg.color = NavyD;
            var shade = Box(c, "Shade", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(900, 1080), new Color(0.03f, 0.06f, 0.14f, 0.62f)); shade.rectTransform.anchorMin = new Vector2(0, 0); shade.rectTransform.anchorMax = new Vector2(0, 1); shade.rectTransform.sizeDelta = new Vector2(900, 0);
            // 상단 바 + 로고
            var top = Box(c, "Top", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 96), new Color(0.03f, 0.06f, 0.14f, 0.9f)); top.rectTransform.anchorMin = new Vector2(0, 1); top.rectTransform.anchorMax = new Vector2(1, 1); top.rectTransform.sizeDelta = new Vector2(0, 96);
            Box(top.transform, "Line", new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(4000, 2), new Color(1, 1, 1, 0.6f));
            if (logo) { var li = Box(top.transform, "Logo", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(60, 0), new Vector2(300, 70), Color.white); li.sprite = Sprite(logo); li.preserveAspect = true; }
            else { Box(top.transform, "Slash", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(60, 0), new Vector2(14, 56), Gold).transform.localRotation = Quaternion.Euler(0, 0, -18); Label(top.transform, "Title", "WALK-OFF", 56, White, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(90, 0), new Vector2(500, 80)); }
            Label(top.transform, "Sub", "KBO 2026", 28, Dim, TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-60, 0), new Vector2(400, 60));

            // 메인 버튼
            main = Rect(c, "Main", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(80, -20), new Vector2(640, 620));
            Button(main, "Play", "1대1 경기", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(620, 112), () => Open(false), 52);
            Button(main, "Practice", "타격 연습", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -140), new Vector2(620, 112), () => Open(true), 52);
            Button(main, "Derby", "홈런 더비", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -280), new Vector2(620, 112), () => { MatchSetup.mode = "derby"; MatchSetup.practice = false; Go(); }, 52);
            Button(main, "Quit", "종료", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -420), new Vector2(620, 112), Application.Quit, 52);

            // 경기 설정
            setup = Rect(c, "Setup", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(80, -20), new Vector2(760, 700));
            Label(setup, "H", "경기 설정", 44, Gold, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(700, 70));
            myT = Row(setup, "내 팀", -100, () => Club(ref MatchSetup.myClub, -1), () => Club(ref MatchSetup.myClub, 1));
            cpuT = Row(setup, "상대 팀", -210, () => Club(ref MatchSetup.cpuClub, -1), () => Club(ref MatchSetup.cpuClub, 1));
            ruleT = Row(setup, "규칙", -320, ToggleRule, ToggleRule);
            innT = Row(setup, "이닝", -430, () => Inn(-1), () => Inn(1));
            Button(setup, "Start", "경기 시작", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -560), new Vector2(360, 100), Go, 44);
            Button(setup, "Back", "뒤로", new Vector2(0, 1), new Vector2(0, 1), new Vector2(390, -560), new Vector2(260, 100), () => { setup.gameObject.SetActive(false); main.gameObject.SetActive(true); }, 40);
            setup.gameObject.SetActive(false);
            Refresh();
        }
        Text Row(Transform p, string name, float y, System.Action prev, System.Action next)
        {
            Label(p, name, name, 34, Dim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, y), new Vector2(200, 80), FontStyle.Normal);
            var box = Box(p, name + "Box", new Vector2(0, 1), new Vector2(0, 1), new Vector2(200, y), new Vector2(460, 80), Navy).transform;
            var t = Label(box, "V", "", 38, White, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(340, 80));
            Arrow(box, "◀", new Vector2(0, 0.5f), new Vector2(0, 0.5f), prev); Arrow(box, "▶", new Vector2(1, 0.5f), new Vector2(1, 0.5f), next);
            return t;
        }
        void Arrow(Transform p, string s, Vector2 a, Vector2 pv, System.Action f)
        {
            var i = Box(p, s, a, pv, Vector2.zero, new Vector2(64, 80), new Color(1, 1, 1, 0.06f)); i.raycastTarget = true; var b = i.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.onClick.AddListener(() => { Sfx.Play("ui_toggle", 0.5f, 0); f(); Refresh(); });
            Label(i.transform, "T", s, 30, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 80));
        }
        void Club(ref int v, int d) { int n = Clubs.N; do v = (v + d + n) % n; while (MatchSetup.myClub == MatchSetup.cpuClub); }
        void ToggleRule() => MatchSetup.rules = MatchSetup.rules == "casual" ? "real" : "casual";
        void Inn(int d) { int[] o = { 1, 3, 5, 9 }; int i = System.Array.IndexOf(o, MatchSetup.innings); MatchSetup.innings = o[Mathf.Clamp((i < 0 ? 1 : i) + d, 0, o.Length - 1)]; }
        void Refresh()
        {
            if (myT == null) return;
            myT.text = Clubs.clubOf(MatchSetup.myClub).name; myT.color = White;
            cpuT.text = Clubs.clubOf(MatchSetup.cpuClub).name;
            ruleT.text = MatchSetup.rules == "casual" ? "캐주얼" : "리얼 (ABS)";
            innT.text = practice ? "—" : $"{MatchSetup.innings}이닝";
        }
        void Open(bool pr) { practice = pr; MatchSetup.practice = pr; MatchSetup.mode = pr ? "practice" : "game"; main.gameObject.SetActive(false); setup.gameObject.SetActive(true); Refresh(); }
        void Go() { UnityEngine.SceneManagement.SceneManager.LoadScene("Game"); }
    }
}
