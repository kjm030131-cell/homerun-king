// Settings.cs — 게임 설정 (PlayerPrefs 저장) + 설정 화면(SettingsPanel). 메인 메뉴 '설정'과 경기 중 Esc 메뉴에서 열림
//  화면: 창/전체 화면 · 그래픽 품질 · 프레임 제한 · 수직 동기화 / 소리: 전체 · 효과음 · 관중
//  게임: 기본 타격 시점 · 화면 흔들림 · 히트스톱 · 조작 안내 · 스윙 분석 · 타이밍 초록 표시
using System;
using UnityEngine;
using UnityEngine.UI;
using static HomerunKing.View.UIKit;

namespace HomerunKing.View
{
    public static class Settings
    {
        static float F(string k, float d) => PlayerPrefs.GetFloat("set_" + k, d);
        static int I(string k, int d) => PlayerPrefs.GetInt("set_" + k, d);
        public static float Master { get => F("master", 0.9f); set { PlayerPrefs.SetFloat("set_master", value); Apply(); } }
        public static float Sfx { get => F("sfx", 1f); set { PlayerPrefs.SetFloat("set_sfx", value); } }
        public static float Crowd { get => F("crowd", 0.8f); set { PlayerPrefs.SetFloat("set_crowd", value); View.Sfx.ApplyVolume(); } }
        public static int Window { get => I("window", 0); set { PlayerPrefs.SetInt("set_window", value); Apply(); } }      // 0 전체 화면 창 · 1 창
        public static int Quality { get => I("quality", 2); set { PlayerPrefs.SetInt("set_quality", value); Apply(); } }    // 0 낮음 · 1 보통 · 2 높음
        public static int Fps { get => I("fps", 1); set { PlayerPrefs.SetInt("set_fps", value); Apply(); } }                // 0 30 · 1 60 · 2 120 · 3 무제한
        public static int VSync { get => I("vsync", 1); set { PlayerPrefs.SetInt("set_vsync", value); Apply(); } }
        public static int Shake { get => I("shake", 2); set => PlayerPrefs.SetInt("set_shake", value); }   // 0 끔 · 1 약하게 · 2 보통
        public static int HitStop { get => I("hitstop", 1); set => PlayerPrefs.SetInt("set_hitstop", value); }
        public static int Hints { get => I("hints", 1); set => PlayerPrefs.SetInt("set_hints", value); }   // 0 끔 · 1 익숙해지면 작게 · 2 항상
        public static int SwingInfo { get => I("swinginfo", 1); set => PlayerPrefs.SetInt("set_swinginfo", value); }
        public static int Assist { get => I("assist", 1); set => PlayerPrefs.SetInt("set_assist", value); } // 타이밍 창 안에서 커서 초록
        public static int BatCam { get => PlayerPrefs.GetInt("batCam", 0); set => PlayerPrefs.SetInt("batCam", value); }
        public static float ShakeMul => Shake == 0 ? 0 : Shake == 1 ? 0.45f : 1f;
        public static bool FxOn => Quality > 0; // 먼지·잔디·플래시 입자 (화질 낮음이면 끔)

        static bool applied;
        public static void Apply()
        {
            AudioListener.volume = Master;
            Screen.fullScreenMode = Window == 0 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            int n = QualitySettings.names.Length; if (n > 0) QualitySettings.SetQualityLevel(Mathf.Clamp(Mathf.RoundToInt(Quality / 2f * (n - 1)), 0, n - 1), true);
            QualitySettings.vSyncCount = VSync == 1 ? 1 : 0;
            Application.targetFrameRate = Fps == 0 ? 30 : Fps == 1 ? 60 : Fps == 2 ? 120 : -1;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Boot() { if (!applied) { applied = true; Apply(); } }
    }

    // 설정 화면: 왼쪽 탭(화면 · 소리 · 게임) + 오른쪽 항목(◀ 값 ▶ 또는 막대). 어디서든 SettingsPanel.Open(부모 캔버스)
    public class SettingsPanel : MonoBehaviour
    {
        RectTransform root, body; CanvasGroup g; int tab; Action onClose; readonly Text[] tabT = new Text[3]; readonly Poly[] tabBg = new Poly[3];
        static readonly string[] TABS = { "화면", "소리", "게임" };
        public static SettingsPanel Open(Transform canvas, Action onClose = null)
        {
            var r = Rect(canvas, "Settings", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Fill(r);
            var p = r.gameObject.AddComponent<SettingsPanel>(); p.root = r; p.onClose = onClose; p.Build(); return p;
        }
        void Build()
        {
            g = root.gameObject.AddComponent<CanvasGroup>();
            Img(root, new Color(0.02f, 0.04f, 0.1f, 0.86f)).raycastTarget = true;
            var panel = Rect(root, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240, 760)); Poly(panel, Panel, 0, 40, 0, 0);
            Img(Rect(panel, "top", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(1240, 5)), Bulb);
            var k = Txt(Rect(panel, "K", new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -34), new Vector2(400, 30)), "SETTINGS", Num, 28, Bulb, TextAnchor.MiddleLeft); k.fontStyle = FontStyle.Italic;
            Txt(Rect(panel, "T", new Vector2(0, 1), new Vector2(0, 1), new Vector2(54, -64), new Vector2(600, 70)), "설정", Disp, 58, Chalk, TextAnchor.MiddleLeft);
            for (int i = 0; i < 3; i++)
            {
                int t = i; var b = Rect(panel, "Tab" + i, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -170 - i * 84), new Vector2(260, 70));
                tabBg[i] = Poly(b, Color.clear, 0, 0, 22, 0); b.GetComponent<Image>().raycastTarget = true;
                tabT[i] = Txt(Rect(b, "t", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(220, 70)), TABS[i], Black, 32, Chalk, TextAnchor.MiddleLeft);
                var h = b.gameObject.AddComponent<HoverHit>(); h.onClick = () => { Sfx.Play("ui_toggle", 0.5f, 0); Show(t); }; h.onEnter = () => { if (tab != t) tabBg[t].color = A(Chalk, 0.08f); }; h.onExit = () => { if (tab != t) tabBg[t].color = Color.clear; };
            }
            body = Rect(panel, "Body", new Vector2(0, 1), new Vector2(0, 1), new Vector2(340, -170), new Vector2(840, 520));
            var close = Rect(panel, "Close", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-50, 40), new Vector2(300, 74)); Poly(close, Bulb, 18, 0, 18, 0); close.GetComponent<Image>().raycastTarget = true;
            Txt(Rect(close, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 74)), "닫기  Esc", Black, 30, Ink, TextAnchor.MiddleCenter);
            var ch = close.gameObject.AddComponent<HoverHit>(); ch.onClick = Close; ch.onEnter = () => Tween.Pop(close, 1.06f, 0.2f);
            Show(0);
            g.alpha = 0; Tween.Fade(g, 1, 0.25f); Tween.SlideIn(panel, new Vector2(0, -50), 0, 0.45f);
        }
        void Show(int t)
        {
            tab = t; for (int i = 0; i < 3; i++) { tabBg[i].color = i == t ? Bulb : Color.clear; tabT[i].color = i == t ? Ink : Chalk; }
            for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);
            int row = 0;
            if (t == 0)
            {
                Opt(row++, "화면 모드", new[] { "전체 화면", "창" }, () => Settings.Window, v => Settings.Window = v);
                Opt(row++, "그래픽 품질", new[] { "낮음", "보통", "높음" }, () => Settings.Quality, v => Settings.Quality = v);
                Opt(row++, "프레임 제한", new[] { "30", "60", "120", "무제한" }, () => Settings.Fps, v => Settings.Fps = v);
                Opt(row++, "수직 동기화", new[] { "끔", "켬" }, () => Settings.VSync, v => Settings.VSync = v);
            }
            else if (t == 1)
            {
                Bar(row++, "전체 볼륨", () => Settings.Master, v => Settings.Master = v);
                Bar(row++, "효과음", () => Settings.Sfx, v => { Settings.Sfx = v; Sfx.Play("bat_good", 0.6f, 0); });
                Bar(row++, "관중 소리", () => Settings.Crowd, v => Settings.Crowd = v);
            }
            else
            {
                Opt(row++, "기본 타격 시점", GameDirector.BatCamNames, () => Settings.BatCam, v => Settings.BatCam = v);
                Opt(row++, "화면 흔들림", new[] { "끔", "약하게", "보통" }, () => Settings.Shake, v => Settings.Shake = v);
                Opt(row++, "타격 순간 멈춤", new[] { "끔", "켬" }, () => Settings.HitStop, v => Settings.HitStop = v);
                Opt(row++, "타이밍 초록 표시", new[] { "끔", "켬" }, () => Settings.Assist, v => Settings.Assist = v);
                Opt(row++, "조작 안내", new[] { "끔", "익숙해지면 작게", "항상" }, () => Settings.Hints, v => Settings.Hints = v);
                Opt(row++, "스윙 분석 창", new[] { "끔", "켬" }, () => Settings.SwingInfo, v => Settings.SwingInfo = v);
            }
            for (int i = 0; i < body.childCount; i++) { var c = (RectTransform)body.GetChild(i); var cg = c.gameObject.AddComponent<CanvasGroup>(); Tween.SlideIn(c, new Vector2(40, 0), i * 0.035f, 0.35f, cg); }
        }
        RectTransform Row(int i, string label)
        {
            var r = Rect(body, label, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -i * 84), new Vector2(840, 72)); var bg = Img(r, A(Chalk, 0.04f)); bg.raycastTarget = true;
            Txt(Rect(r, "L", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(360, 72)), label, Black, 27, Chalk, TextAnchor.MiddleLeft);
            var h = r.gameObject.AddComponent<HoverHit>(); h.onEnter = () => bg.color = A(Chalk, 0.09f); h.onExit = () => bg.color = A(Chalk, 0.04f);
            return r;
        }
        void Opt(int i, string label, string[] vals, Func<int> get, Action<int> set)
        {
            var r = Row(i, label);
            var v = Txt(Rect(r, "V", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-90, 0), new Vector2(330, 72)), vals[Mathf.Clamp(get(), 0, vals.Length - 1)], Black, 26, Bulb, TextAnchor.MiddleCenter);
            void Step(int d) { int n = (get() + d + vals.Length) % vals.Length; set(n); v.text = vals[n]; Tween.Pop(v.transform, 1.18f, 0.22f); Sfx.Play("ui_toggle", 0.5f, 0); }
            Arrow(r, "◀", new Vector2(-426, 0), () => Step(-1)); Arrow(r, "▶", new Vector2(-30, 0), () => Step(1));
        }
        void Arrow(RectTransform r, string s, Vector2 pos, Action f)
        {
            var a = Rect(r, s, new Vector2(1, 0.5f), new Vector2(1, 0.5f), pos, new Vector2(56, 56)); var i = Img(a, A(Chalk, 0.08f), Round); i.raycastTarget = true;
            Txt(Rect(a, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56)), s, Black, 24, Chalk, TextAnchor.MiddleCenter);
            var h = a.gameObject.AddComponent<HoverHit>(); h.onClick = f; h.onEnter = () => i.color = A(Bulb, 0.5f); h.onExit = () => i.color = A(Chalk, 0.08f);
        }
        void Bar(int i, string label, Func<float> get, Action<float> set)
        {
            var r = Row(i, label);
            var track = Rect(r, "Track", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-180, 0), new Vector2(360, 12)); Img(track, A(Chalk, 0.15f), Round);
            var fill = Rect(track, "Fill", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(360 * get(), 12)); Img(fill, Bulb, Round);
            var pct = Txt(Rect(r, "P", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-28, 0), new Vector2(80, 72)), $"{Mathf.RoundToInt(get() * 100)}", Num, 30, Chalk, TextAnchor.MiddleRight);
            void Step(float d) { float v = Mathf.Clamp01(Mathf.Round((get() + d) * 20) / 20); set(v); fill.sizeDelta = new Vector2(360 * v, 12); pct.text = $"{Mathf.RoundToInt(v * 100)}"; }
            Arrow(r, "◀", new Vector2(-546, 0), () => Step(-0.1f)); Arrow(r, "▶", new Vector2(-116, 0), () => Step(0.1f));
            // 막대 클릭으로도 설정
            var hit = Img(track, Color.clear); hit.raycastTarget = true;
            var h = track.gameObject.AddComponent<HoverHit>(); h.onClick = () => { RectTransformUtility.ScreenPointToLocalPointInRectangle(track, UnityEngine.InputSystem.Mouse.current.position.ReadValue(), null, out var lp); float v = Mathf.Clamp01((lp.x + 360) / 360); Step(v - get()); };
        }
        void Update() { if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) Close(); }
        bool closing;
        void Close()
        {
            if (closing) return; closing = true; PlayerPrefs.Save(); Sfx.Play("ui_select", 0.5f, 0);
            Tween.Fade(g, 0, 0.2f); Tween.Run(0.2f, 0.01f, _ => { }, null, () => { onClose?.Invoke(); Destroy(root.gameObject); });
        }
    }
}
