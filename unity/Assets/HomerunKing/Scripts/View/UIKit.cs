// UIKit.cs — 코드로 만드는 uGUI 도우미 (한글: OS 글꼴 동적 폰트) · 남색+금색 중계 스타일
using UnityEngine;
using UnityEngine.UI;

namespace HomerunKing.View
{
    public static class UIKit
    {
        public static readonly Color Navy = new Color32(13, 27, 58, 235), NavyD = new Color32(8, 16, 36, 245), Gold = new Color32(212, 168, 58, 255), White = new Color32(244, 242, 236, 255), Dim = new Color32(160, 170, 190, 255);
        static Font kr;
        public static Font Font => kr != null ? kr : (kr = UnityEngine.Font.CreateDynamicFontFromOSFont(new[] { "Apple SD Gothic Neo", "AppleSDGothicNeo-Bold", "Malgun Gothic", "Noto Sans CJK KR", "Noto Sans KR", "Arial" }, 32));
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
        public static Image Box(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color col)
        { var r = Rect(parent, name, anchor, pivot, pos, size); var i = r.gameObject.AddComponent<Image>(); i.color = col; return i; }
        public static Text Label(Transform parent, string name, string text, int size, Color col, TextAnchor al, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, FontStyle st = FontStyle.Bold)
        {
            var r = Rect(parent, name, anchor, pivot, pos, box); var t = r.gameObject.AddComponent<Text>(); t.font = Font; t.text = text; t.fontSize = size; t.color = col; t.alignment = al; t.fontStyle = st;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }
        public static void Fill(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        public static Sprite Sprite(Texture2D t) => t == null ? null : UnityEngine.Sprite.Create(t, new UnityEngine.Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
        public static Button Button(Transform parent, string name, string text, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, System.Action onClick, int fs = 40)
        {
            var img = Box(parent, name, anchor, pivot, pos, size, new Color(1, 1, 1, 0.04f));
            var ol = img.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(1, 1, 1, 0.55f); ol.effectDistance = new Vector2(2, -2);
            var b = img.gameObject.AddComponent<Button>(); var cb = b.colors; cb.normalColor = new Color(1, 1, 1, 0.04f); cb.highlightedColor = new Color(1, 1, 1, 0.95f); cb.pressedColor = Gold; cb.selectedColor = new Color(1, 1, 1, 0.9f); b.colors = cb;
            var accent = Box(img.transform, "Accent", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(10, size.y), Gold);
            var t = Label(img.transform, "Text", text, fs, White, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(42, 0), new Vector2(size.x - 50, size.y));
            var hov = img.gameObject.AddComponent<HoverText>(); hov.text = t; hov.accent = accent;
            b.onClick.AddListener(() => { Sfx.Play("ui_select", 0.6f, 0); onClick(); });
            return b;
        }
    }
    // 버튼에 마우스 올리면 흰 바탕 + 남색 글자 (레퍼런스 메뉴처럼)
    public class HoverText : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public Text text; public Image accent;
        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { text.color = UIKit.Navy; Sfx.Play("ui_hover", 0.35f, 0); }
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { text.color = UIKit.White; }
    }
}
