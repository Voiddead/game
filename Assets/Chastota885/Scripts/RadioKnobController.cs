
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Chastota885
{
    /// <summary>Преобразует прокрутку колеса над регулятором в шаг настройки.</summary>
    public sealed class RadioKnobController :
        MonoBehaviour, IScrollHandler
    {
        /// <summary>Изменяет шаг регулировки при удержании Shift.</summary>
        /// <param name="eventData">Данные события указателя.</param>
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
