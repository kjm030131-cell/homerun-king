// ScoreboardView.cs — 중앙 전광판 화면(웹 stadium/scoreboard.js 이식): 라인스코어 · R H E · 타자 · B/S/O · 구속, 홈런 때 큰 글자
// 빌더가 화면 판(screen)과 크기만 놓고, 글자는 실행 시 월드 캔버스로 만든다(OS 한글 폰트).
using System.Collections.Generic;
using HomerunKing.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace HomerunKing.View
{
    public class ScoreboardView : MonoBehaviour
    {
        public float width = 62f, height = 19.4f; // 화면 크기(m) — 이 오브젝트 위치가 화면 중심, +Z 가 화면 뒤쪽
        const float PPM = 30f; // 캔버스 픽셀/m
        GameDirector D;
        RectTransform root, normal, big; Text bigText, bigSub, batName, kmh, pitcherName, ticker; Text[,] cells; Text[] teamNames; Text[,] rhe;
        Image[] dotB, dotS, dotO;
        readonly List<int>[] ls = { new List<int>(), new List<int>() };
        int lastKey = -1; int startScore; float bigUntil;
        const int INN = 9;

        void Start()
        {
            D = FindFirstObjectByType<GameDirector>();
            var cgo = new GameObject("Screen", typeof(RectTransform)); cgo.transform.SetParent(transform, false);
            cgo.transform.localPosition = new Vector3(0, 0, -0.05f);
            var c = cgo.AddComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace;
            root = (RectTransform)cgo.transform; root.sizeDelta = new Vector2(width * PPM, height * PPM); root.localScale = Vector3.one / PPM;
            float W = width * PPM, H = height * PPM;
            normal = Child(root, "Normal"); big = Child(root, "Big");
            Img(normal, "Head", new Vector2(0, H - 70), new Vector2(W, 70), new Color(0.05f, 0.16f, 0.1f));
            Txt(normal, "Logo", "WALK-OFF", 44, new Color(1f, 0.82f, 0.23f), TextAnchor.MiddleLeft, new Vector2(30, H - 70), new Vector2(400, 70));
            float x0 = 300, cw = 74; cells = new Text[2, INN]; rhe = new Text[2, 3]; teamNames = new Text[2];
            var dim = new Color(0.56f, 0.63f, 0.77f);
            for (int i = 0; i < INN; i++) Txt(normal, "I" + i, (i + 1).ToString(), 36, dim, TextAnchor.MiddleCenter, new Vector2(x0 + i * cw, H - 135), new Vector2(cw, 50));
            float rx = x0 + INN * cw + 30;
            string[] hd = { "R", "H", "E" };
            for (int k = 0; k < 3; k++) Txt(normal, hd[k], hd[k], 36, dim, TextAnchor.MiddleCenter, new Vector2(rx + k * 80, H - 135), new Vector2(80, 50));
            for (int r = 0; r < 2; r++)
            {
                float y = H - 220 - r * 82;
                teamNames[r] = Txt(normal, "Team" + r, "", 52, r == 0 ? new Color(1f, 0.48f, 0.48f) : new Color(0.48f, 0.65f, 1f), TextAnchor.MiddleLeft, new Vector2(40, y), new Vector2(x0 - 50, 70));
                for (int i = 0; i < INN; i++) cells[r, i] = Txt(normal, $"C{r}{i}", "", 48, Color.white, TextAnchor.MiddleCenter, new Vector2(x0 + i * cw, y), new Vector2(cw, 70));
                for (int k = 0; k < 3; k++) rhe[r, k] = Txt(normal, $"RHE{r}{k}", "0", 48, k == 0 ? new Color(1f, 0.82f, 0.23f) : Color.white, TextAnchor.MiddleCenter, new Vector2(rx + k * 80, y), new Vector2(80, 70));
            }
            float px = W * 0.66f;
            Img(normal, "Div", new Vector2(px - 20, 80), new Vector2(3, H - 160), new Color(0.09f, 0.13f, 0.23f));
            Txt(normal, "BatL", "타자", 36, dim, TextAnchor.MiddleLeft, new Vector2(px + 10, H - 150), new Vector2(110, 60));
            batName = Txt(normal, "Bat", "", 64, Color.white, TextAnchor.MiddleLeft, new Vector2(px + 110, H - 150), new Vector2(W - px - 130, 70));
            dotB = Dots(normal, "B", px + 10, H - 240, 3, dim); dotS = Dots(normal, "S", px + 10, H - 310, 2, dim); dotO = Dots(normal, "O", px + 10, H - 380, 2, dim);
            kmh = Txt(normal, "Kmh", "", 130, new Color(1f, 0.82f, 0.23f), TextAnchor.MiddleRight, new Vector2(W - 520, H - 360), new Vector2(380, 150));
            Txt(normal, "KmhU", "km/h", 40, dim, TextAnchor.MiddleLeft, new Vector2(W - 140, H - 380), new Vector2(130, 60));
            pitcherName = Txt(normal, "Pit", "", 44, Color.white, TextAnchor.MiddleRight, new Vector2(W - 640, H - 470), new Vector2(600, 60));
            Img(normal, "Foot", new Vector2(0, 0), new Vector2(W, 66), new Color(0.04f, 0.07f, 0.13f));
            ticker = Txt(normal, "Ticker", "잠실 야구장 · WALK-OFF 리그", 32, new Color(0.62f, 0.69f, 0.82f), TextAnchor.MiddleLeft, new Vector2(30, 0), new Vector2(W - 60, 66));
            Img(big, "BigBg", Vector2.zero, new Vector2(W, H), new Color(1f, 0.42f, 0.17f));
            bigText = Txt(big, "BigT", "", 230, Color.white, TextAnchor.MiddleCenter, new Vector2(0, H * 0.3f), new Vector2(W, H * 0.5f));
            bigSub = Txt(big, "BigS", "", 80, new Color(1f, 0.91f, 0.66f), TextAnchor.MiddleCenter, new Vector2(0, H * 0.05f), new Vector2(W, 120));
            big.gameObject.SetActive(false);
            if (D != null) D.onEvent += OnEvent;
        }
        void OnDestroy() { if (D != null) D.onEvent -= OnEvent; }

        void OnEvent(GameEvent e)
        {
            if (e.e == "hr") { Big("HOME RUN!", D.G.batter != null ? D.G.batter.name : ""); }
            else if (e.e == "out" && (e["kind"] as string) == "k") Big("STRIKE OUT", "");
        }
        void Big(string t, string sub) { bigText.text = t; bigSub.text = sub; bigUntil = Time.time + 4.5f; }

        void Update()
        {
            if (D == null || D.G == null || root == null) return;
            var G = D.G;
            bool showBig = Time.time < bigUntil;
            if (big.gameObject.activeSelf != showBig) { big.gameObject.SetActive(showBig); normal.gameObject.SetActive(!showBig); }
            // 라인스코어: (이닝, 초/말) 바뀔 때 기록
            int key = G.inning * 2 + G.half;
            if (G.phase != "lobby" && key != lastKey)
            {
                lastKey = key; startScore = G.score[G.half];
                var row = ls[G.half]; while (row.Count < G.inning) row.Add(0);
            }
            if (G.phase != "lobby" && G.inning >= 1) { var row = ls[G.half]; if (row.Count >= G.inning) row[G.inning - 1] = G.score[G.half] - startScore; }
            for (int r = 0; r < 2; r++)
            {
                int ci = G.set != null && G.set.clubs != null && G.set.clubs.Length > r ? G.set.clubs[r] : r;
                teamNames[r].text = Clubs.clubOf(ci).@short;
                int off = Mathf.Max(0, Mathf.Max(ls[0].Count, ls[1].Count) - INN); // 연장: 최근 9이닝
                for (int i = 0; i < INN; i++) { int k = i + off; cells[r, i].text = k < ls[r].Count ? ls[r][k].ToString() : ""; }
                rhe[r, 0].text = G.score[r].ToString(); rhe[r, 1].text = G.hits[r].ToString(); rhe[r, 2].text = G.errs[r].ToString();
            }
            batName.text = G.batter != null ? G.batter.name : "";
            SetDots(dotB, G.balls, new Color(0.31f, 0.82f, 0.55f)); SetDots(dotS, G.strikes, new Color(1f, 0.81f, 0.25f)); SetDots(dotO, G.outs, new Color(1f, 0.3f, 0.3f));
            if (G.pitch != null && G.pitch.rel) kmh.text = G.pitch.kmh.ToString();
        }

        static readonly Color dotOff = new Color(0.1f, 0.13f, 0.19f);
        static void SetDots(Image[] d, int n, Color on) { for (int i = 0; i < d.Length; i++) d[i].color = i < n ? on : dotOff; }
        Image[] Dots(RectTransform p, string label, float x, float y, int n, Color dim)
        {
            Txt(p, label + "L", label, 44, dim, TextAnchor.MiddleLeft, new Vector2(x, y), new Vector2(60, 60));
            var a = new Image[n];
            for (int i = 0; i < n; i++) a[i] = Img(p, label + i, new Vector2(x + 70 + i * 54, y + 10), new Vector2(40, 40), dotOff);
            return a;
        }
        static RectTransform Child(RectTransform p, string n)
        {
            var r = (RectTransform)new GameObject(n, typeof(RectTransform)).transform; r.SetParent(p, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; return r;
        }
        // 좌표: 왼쪽 아래 기준(px)
        static Image Img(RectTransform p, string n, Vector2 pos, Vector2 size, Color col)
        {
            var r = (RectTransform)new GameObject(n, typeof(RectTransform)).transform; r.SetParent(p, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.zero; r.anchoredPosition = pos; r.sizeDelta = size;
            var i = r.gameObject.AddComponent<Image>(); i.color = col; return i;
        }
        static Text Txt(RectTransform p, string n, string s, int size, Color col, TextAnchor al, Vector2 pos, Vector2 box)
        {
            var r = (RectTransform)new GameObject(n, typeof(RectTransform)).transform; r.SetParent(p, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.zero; r.anchoredPosition = pos; r.sizeDelta = box;
            var t = r.gameObject.AddComponent<Text>(); t.font = UIKit.Font; t.text = s; t.fontSize = size; t.color = col; t.alignment = al; t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
