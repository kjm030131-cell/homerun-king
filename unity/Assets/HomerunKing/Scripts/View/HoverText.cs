// HoverText.cs — 메뉴 버튼 호버
using UnityEngine;
using UnityEngine.UI;

namespace HomerunKing.View
{
    // 버튼에 마우스 올리면 흰 바탕 + 남색 글자 (레퍼런스 메뉴처럼)
    public class HoverText : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public Text text; public Image accent;
        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { text.color = UIKit.Navy; Sfx.Play("ui_hover", 0.35f, 0); }
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { text.color = UIKit.White; }
    }
}
