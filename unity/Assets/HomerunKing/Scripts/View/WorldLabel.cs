// WorldLabel.cs — 구장 안 글자판(펜스 거리 숫자, 덕아웃 HOME/VISITOR, 전광판 위 간판).
// 글꼴은 OS 동적 폰트(UIKit.Font)라 씬에 저장할 수 없어서 실행 시 월드 캔버스로 만든다.
// 이 오브젝트의 +Z 가 '글자를 보는 사람 반대쪽'(= 사람은 -Z 쪽에서 봄)
using UnityEngine;
using UnityEngine.UI;

namespace HomerunKing.View
{
    public class WorldLabel : MonoBehaviour
    {
        public string text = "";
        public float height = 1f;              // 글자판 높이(m)
        public Color color = Color.white;
        public Color bg = new Color(0, 0, 0, 0); // 알파 0 = 배경 없음
        public bool glow;                      // 밤에 빛나는 글자(블룸) — HDR 색
        public Text Label { get; private set; }
        const int PX = 64;

        void Start() { Build(); }

        public Text Build()
        {
            if (Label != null) return Label;
            var cgo = new GameObject("Canvas", typeof(RectTransform)); cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)cgo.transform; rt.localScale = Vector3.one * (height / (PX * 1.25f));
            Image bgImg = null;
            if (bg.a > 0.001f)
            {
                bgImg = new GameObject("Bg", typeof(RectTransform)).AddComponent<Image>(); bgImg.transform.SetParent(rt, false);
                var br = bgImg.rectTransform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero; bgImg.color = bg;
            }
            var t = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>(); t.transform.SetParent(rt, false);
            var tr = t.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            t.font = UIKit.Font; t.fontSize = PX; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.color = color; t.text = text;
            rt.sizeDelta = new Vector2(t.preferredWidth + PX * 0.6f, PX * 1.25f);
            Label = t;
            return t;
        }
        public void Set(string s) { text = s; if (Label != null) Label.text = s; }
    }
}
