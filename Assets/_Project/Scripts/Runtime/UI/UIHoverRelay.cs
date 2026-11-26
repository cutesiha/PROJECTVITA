using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectVita.UI
{
    /// <summary>마우스가 올라오고 나가는 것을 코드에 알려 준다 (타이틀 메뉴 커서 등). 실행 중에 붙인다.</summary>
    public sealed class UIHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public event Action Entered;
        public event Action Exited;

        public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => Exited?.Invoke();
    }
}
