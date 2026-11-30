// Stinger.cs — 중계식 화면 전환 (TV 야구 중계의 '와이프'): 팀 색 사선 띠 3장이 왼쪽에서 휙 덮고 → 가운데 제목·부제 → 오른쪽으로 빠짐
//  씬 이동(메뉴 → 경기), 경기 시작(PLAY BALL), 공수 교대(2회초 · LG 공격), 경기 종료(GAME SET)에 씀
//  화면을 다 덮은 순간 onCovered 가 불림(씬 로드·카메라 컷을 이 순간에 하면 끊김이 안 보임)
using System;
using UnityEngine;
using UnityEngine.UI;
using static HomerunKing.View.UIKit;

namespace HomerunKing.View
{
    public class Stinger : MonoBehaviour
    {
        static Stinger I;
        RectTransform root; RectTransform[] bands = new RectTransform[3]; Image[] bandImg = new Image[3]; Poly[] bandPoly = new Poly[3];
        RectTransform title; Text titleT, subT, kickerT; CanvasGroup titleG; Image sweep; RectTransform sweepR, rule;
        public static bool Busy { get; private set; }

        static Stinger Get()
        {
            if (I) return I;
            var cv = Canvas("Stinger"); cv.sortingOrder = 200; DontDestroyOnLoad(cv.gameObject);
            I = cv.gameObject.AddComponent<Stinger>(); I.Build((RectTransform)cv.transform); return I;
        }
        void Build(RectTransform cv)
        {
            root = Rect(cv, "Root", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(root);
            for (int i = 0; i < 3; i++)
            {
                // 화면보다 넓은 평행사변형 띠 (기울기 = 높이의 0.32)
                bands[i] = Rect(root, "Band" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2600, 1300));
                bandPoly[i] = Poly(bands[i], Color.white, 420, 0, 420, 0); bandImg[i] = bands[i].GetComponent<Image>();
            }
            // 빛 줄기 (띠 위를 한 번 훑음)
            sweepR = Rect(root, "Sweep", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260, 1400)); var sp = Poly(sweepR, Color.white, 120, 0, 120, 0); sp.horizontal = true;
            sp.grad = new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, 0.35f), new Color(1, 1, 1, 0) }; sweep = sweepR.GetComponent<Image>();
            title = Rect(root, "Title", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800, 420)); titleG = title.gameObject.AddComponent<CanvasGroup>(); titleG.blocksRaycasts = false;
            kickerT = Txt(Rect(title, "K", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 128), new Vector2(1800, 50)), "", Num, 40, Bulb, TextAnchor.MiddleCenter); kickerT.fontStyle = FontStyle.Italic;
            titleT = Txt(Rect(title, "T", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1800, 200)), "", Disp, 170, Color.white, TextAnchor.MiddleCenter);
            var sh = titleT.gameObject.AddComponent<UnityEngine.UI.Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.45f); sh.effectDistance = new Vector2(0, -8);
            rule = Rect(title, "Rule", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -96), new Vector2(520, 6)); Img(rule, Bulb);
            subT = Txt(Rect(title, "S", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(1800, 60)), "", Black, 40, Chalk, TextAnchor.MiddleCenter);
            root.gameObject.SetActive(false);
        }

        // 띠 색: a(뒤) · b(가운데) · c(앞). hold = 다 덮은 채 머무는 시간
        public static void Play(string kicker, string titleText, string sub, Color a, Color b, Color c, Action onCovered = null, float hold = 1.1f, Action done = null)
        {
            var s = Get(); s.Run(kicker, titleText, sub, a, b, c, onCovered, hold, done);
        }
        // 씬 이동: 덮고 → 로드 → 새 씬에서 걷힘
        public static void Load(string scene, string kicker, string titleText, string sub, Color a, Color b, Color c)
        {
            Play(kicker, titleText, sub, a, b, c, () => UnityEngine.SceneManagement.SceneManager.LoadScene(scene), 0.9f);
        }

        void Run(string kicker, string t, string sub, Color a, Color b, Color c, Action onCovered, float hold, Action done)
        {
            Busy = true; root.gameObject.SetActive(true); Sfx.Play("whoosh", 0.5f, 0);
            Color[] cols = { a, b, c }; for (int i = 0; i < 3; i++) bandImg[i].color = cols[i];
            kickerT.text = kicker ?? ""; titleT.text = t ?? ""; subT.text = sub ?? ""; titleG.alpha = 0; sweep.color = new Color(1, 1, 1, 0);
            float W = 1920 + 2600; // 띠가 화면 밖(왼쪽) → 가운데 → 밖(오른쪽)
            for (int i = 0; i < 3; i++)
            {
                int k = i; float d = i * 0.07f;
                bands[k].anchoredPosition = new Vector2(-W * 0.62f, 0);
                Tween.Run(d, 0.42f, u => bands[k].anchoredPosition = new Vector2(Mathf.Lerp(-W * 0.62f, 0, u), 0), Tween.OutExpo, null, bands[k]);
            }
            // 제목: 옆으로 살짝 밀리며 나타남 + 줄 늘어남 + 빛 훑기
            Tween.Run(0.3f, 0.5f, u => { titleG.alpha = u; title.anchoredPosition = new Vector2(Mathf.Lerp(-80, 0, u), 0); rule.sizeDelta = new Vector2(520 * u, 6); }, Tween.OutExpo, null, title);
            Tween.Run(0.42f, 0.7f, u => { sweepR.anchoredPosition = new Vector2(Mathf.Lerp(-1300, 1300, u), 0); sweep.color = new Color(1, 1, 1, Mathf.Sin(u * Mathf.PI)); }, Tween.InOutCubic, null, sweepR);
            Tween.Run(0.5f, 0.01f, _ => { }, null, () => onCovered?.Invoke());
            // 빠지기
            float outAt = 0.5f + hold;
            Tween.Run(outAt, 0.25f, u => titleG.alpha = 1 - u, Tween.InCubic);
            for (int i = 0; i < 3; i++)
            {
                int k = 2 - i; float d = outAt + 0.12f + i * 0.06f;
                Tween.Run(d, 0.4f, u => bands[k].anchoredPosition = new Vector2(Mathf.Lerp(0, W * 0.62f, u), 0), Tween.InExpo, k == 0 ? (Action)(() => { root.gameObject.SetActive(false); Busy = false; done?.Invoke(); }) : null);
            }
        }
    }
}
