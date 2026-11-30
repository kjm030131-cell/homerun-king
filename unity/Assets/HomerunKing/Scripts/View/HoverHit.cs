// HoverHit.cs — 마우스 올림·내림·클릭을 콜백으로 (메뉴 항목·버튼 공용)
using UnityEngine;
using UnityEngine.EventSystems;

namespace HomerunKing.View
{
    public class HoverHit : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public System.Action onEnter, onExit, onClick;
        public void OnPointerEnter(PointerEventData e) => onEnter?.Invoke();
        public void OnPointerExit(PointerEventData e) => onExit?.Invoke();
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) onClick?.Invoke(); }
    }
}
