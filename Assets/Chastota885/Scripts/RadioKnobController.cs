
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Chastota885
{
    public sealed class RadioKnobController :
        MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IScrollHandler
    {
        public void OnPointerEnter(PointerEventData eventData)
        {
        }

        public void OnPointerExit(PointerEventData eventData)
        {
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (GameManager.Instance == null)
                return;

            bool shiftPressed = Keyboard.current != null &&
                (Keyboard.current.leftShiftKey.isPressed ||
                 Keyboard.current.rightShiftKey.isPressed);

            float step = shiftPressed ? 1f : 0.1f;
            float direction = Mathf.Sign(eventData.scrollDelta.y);

            GameManager.Instance.AdjustFrequency(direction * step);
        }
    }
}
