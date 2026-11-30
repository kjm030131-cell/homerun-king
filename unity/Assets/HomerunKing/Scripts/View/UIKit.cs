// UIKit.cs — 코드로 만드는 uGUI 도우미. 웹판 index.html :root 색·글꼴을 그대로 쓴다
//  글꼴: Black Han Sans(제목) · Noto Sans KR Bold/Black(본문) · Barlow Condensed(숫자) — Resources/Fonts (없으면 OS 글꼴)
//  모양: Poly(기울인 띠·평행사변형·그라데이션), 원·둥근 사각·부드러운 그림자 스프라이트(절차 생성)
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HomerunKing.View
{
    public static class UIKit
    {
        static Color H(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        // 웹 :root
        public static readonly Color Ink = H("#0c1736"), Ink2 = H("#132249"), Ink3 = H("#1b2f61"), Ink4 = H("#24407f");
        public static readonly Color Panel = new Color(12 / 255f, 23 / 255f, 54 / 255f, 0.94f), Line = new Color(206 / 255f, 218 / 255f, 1, 0.14f), Line2 = new Color(206 / 255f, 218 / 255f, 1, 0.26f);
        public static readonly Color Chalk = H("#f3f4ee"), Steel = H("#8f9cbf"), Bulb = H("#ffc531"), Seam = H("#e5363a"), Turf = H("#2fae6a"), TurfT = H("#4fe39a"), Sky = H("#5ab8ff"), Soft = H("#dfe4f0");
        // 예전 이름 (메뉴)
        public static readonly Color Navy = new Color32(13, 27, 58, 235), NavyD = new Color32(8, 16, 36, 245), Gold = Bulb, White = Chalk, Dim = Steel;
        public static Color A(Color c, float a) { c.a = a; return c; }
        public static Color Hex(string h) => H(h);

        // ── 글꼴 ──
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static Font osKr;
        static Font Load(string n)
        {
            if (fonts.TryGetValue(n, out var f) && f) return f;
            f = Resources.Load<Font>("Fonts/" + n);
            if (!f) f = osKr ? osKr : (osKr = UnityEngine.Font.CreateDynamicFontFromOSFont(new[] { "Apple SD Gothic Neo", "AppleSDGothicNeo-Bold", "Malgun Gothic", "Noto Sans CJK KR", "Noto Sans KR", "Arial" }, 32));
            return fonts[n] = f;
        }
        public static Font Disp => Load("BlackHanSans");          // 큰 제목 (배너·결과)
        public static Font Body => Load("NotoSansKR-Bold");       // 본문 700
        public static Font Black => Load("NotoSansKR-Black");     // 본문 900
        public static Font Num => Load("BarlowCondensed-ExtraBold"); // 숫자 800
        public static Font NumS => Load("BarlowCondensed-SemiBold"); // 숫자 600
        public static Font Font => Body;

        // ── 절차 스프라이트 ──
        static Sprite circle, round, soft, ring;
        public static Sprite Circle => circle ? circle : (circle = MakeCircle(64, false));
        public static Sprite Ring => ring ? ring : (ring = MakeCircle(64, true));
        public static Sprite Round => round ? round : (round = MakeRound(32, 5));
        public static Sprite SoftShadow => soft ? soft : (soft = MakeSoft(64, 24));
        static Sprite MakeCircle(int n, bool hollow)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * n]; float r = n / 2f - 1;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - n / 2f) * (x + 0.5f - n / 2f) + (y + 0.5f - n / 2f) * (y + 0.5f - n / 2f));
                    float a = Mathf.Clamp01(r - d + 0.5f); if (hollow) a *= Mathf.Clamp01(d - (r - 6) + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px); t.Apply(); return UnityEngine.Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
        }
        static Sprite MakeRound(int n, int rad)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, rad, n - rad), cy = Mathf.Clamp(y + 0.5f, rad, n - rad);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(rad - d + 0.5f) * 255));
                }
            t.SetPixels32(px); t.Apply();
            return UnityEngine.Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(rad + 1, rad + 1, rad + 1, rad + 1));
        }
        static Sprite MakeSoft(int n, int b)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0, b - Mathf.Min(x + 0.5f, n - x - 0.5f)), dy = Mathf.Max(0, b - Mathf.Min(y + 0.5f, n - y - 0.5f));
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / b; float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a);
                    px[y * n + x] = new Color32(0, 0, 0, (byte)(a * 255));
                }
            t.SetPixels32(px); t.Apply();
            return UnityEngine.Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        public static Canvas Canvas(string name)
        {
            var go = new GameObject(name); var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 10;
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            { var es = new GameObject("EventSystem"); es.AddComponent<UnityEngine.EventSystems.EventSystem>(); es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(); }
            return c;
        }
        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; return r;
        }
        // 왼쪽 위 기준 배치 (CSS 처럼): x 오른쪽, y 아래로
        public static RectTransform TL(Transform parent, string name, float x, float y, float w, float h) => Rect(parent, name, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
        public static Image Box(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color col)
        { var r = Rect(parent, name, anchor, pivot, pos, size); var i = r.gameObject.AddComponent<Image>(); i.color = col; i.raycastTarget = false; return i; }
        public static Image Img(RectTransform r, Color col, Sprite sp = null) { var i = r.gameObject.AddComponent<Image>(); i.color = col; i.raycastTarget = false; if (sp) { i.sprite = sp; i.type = sp.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple; } return i; }
        public static Poly Poly(RectTransform r, Color col, float tl = 0, float tr = 0, float br = 0, float bl = 0) { Img(r, col); var p = r.gameObject.AddComponent<Poly>(); p.tl = tl; p.tr = tr; p.br = br; p.bl = bl; return p; }
        public static Text Label(Transform parent, string name, string text, int size, Color col, TextAnchor al, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, FontStyle st = FontStyle.Normal)
        {
            var r = Rect(parent, name, anchor, pivot, pos, box); return Txt(r, text, Body, size, col, al);
        }
        public static Text Txt(RectTransform r, string text, Font f, int size, Color col, TextAnchor al)
        {
            var t = r.gameObject.AddComponent<Text>(); t.font = f; t.text = text; t.fontSize = size; t.color = col; t.alignment = al; t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.lineSpacing = 1; return t;
        }
        // 왼쪽 위 기준 글자
        public static Text TTL(Transform parent, string name, float x, float y, float w, float h, string text, Font f, int size, Color col, TextAnchor al = TextAnchor.MiddleLeft) => Txt(TL(parent, name, x, y, w, h), text, f, size, col, al);
        public static void Fill(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        public static void FillPad(RectTransform r, float l, float t, float rr, float b) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f); r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rr, -t); }
        // 부드러운 그림자 (CSS drop-shadow 대신): 컨테이너의 첫 자식으로 깔리는 흐린 검정 사각 (컨테이너 자체엔 그림이 없을 때만)
        public static Image DropShadow(RectTransform target, float spread = 26, float dy = 12, float a = 0.45f)
        {
            var r = Rect(target, "shadow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -dy), target.sizeDelta + new Vector2(spread * 2, spread * 2));
            r.SetAsFirstSibling(); return Img(r, new Color(0, 0, 0, a), SoftShadow);
        }
        public static Sprite Sprite(Texture2D t) => t == null ? null : UnityEngine.Sprite.Create(t, new UnityEngine.Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
        // 키 칩 (웹 .kbd): 흰 둥근 사각 + 남색 숫자체, 아래 그림자
        public static RectTransform Kbd(Transform parent, string key, float h = 30, int fs = 20, Color? bg = null, Color? fg = null)
        {
            var w = Mathf.Max(h, Measure(key, Num, fs) + 18);
            var r = Rect(parent, "kbd", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(w, h));
            var sh = Rect(r, "s", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -3), new Vector2(w, h)); Img(sh, new Color(0, 0, 0, 0.35f), Round);
            Img(r, bg ?? Chalk, Round); var t = Txt(Rect(r, "t", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(w, h)), key, Num, fs, fg ?? Ink, TextAnchor.MiddleCenter);
            var le = r.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = w; le.preferredHeight = h; return r;
        }
        static readonly Dictionary<Font, Text> meas = new Dictionary<Font, Text>();
        public static float Measure(string s, Font f, int size)
        {
            if (!meas.TryGetValue(f, out var t) || !t) { var go = new GameObject("measure") { hideFlags = HideFlags.HideAndDontSave }; t = go.AddComponent<Text>(); t.font = f; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.supportRichText = true; meas[f] = t; }
            t.fontSize = size; t.text = s; return t.preferredWidth;
        }
        public static Button Button(Transform parent, string name, string text, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, System.Action onClick, int fs = 40)
        {
            var img = Box(parent, name, anchor, pivot, pos, size, new Color(1, 1, 1, 0.04f)); img.raycastTarget = true;
            var ol = img.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(1, 1, 1, 0.55f); ol.effectDistance = new Vector2(2, -2);
            var b = img.gameObject.AddComponent<Button>(); var cb = b.colors; cb.normalColor = new Color(1, 1, 1, 0.04f); cb.highlightedColor = new Color(1, 1, 1, 0.95f); cb.pressedColor = Gold; cb.selectedColor = new Color(1, 1, 1, 0.9f); b.colors = cb;
            var accent = Box(img.transform, "Accent", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(10, size.y), Gold);
            var t = Label(img.transform, "Text", text, fs, White, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(42, 0), new Vector2(size.x - 50, size.y)); t.font = Black;
            var hov = img.gameObject.AddComponent<HoverText>(); hov.text = t; hov.accent = accent;
            b.onClick.AddListener(() => { Sfx.Play("ui_select", 0.6f, 0); onClick(); });
            return b;
        }
        // 웹 cubic-bezier(.2,1.1,.3,1) 비슷한 살짝 튀는 감속
        public static float EaseOutBack(float t, float s = 1.4f) { t = Mathf.Clamp01(t) - 1; return 1 + t * t * ((s + 1) * t + s); }
        public static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1 - (1 - t) * (1 - t) * (1 - t); }
    }

}
