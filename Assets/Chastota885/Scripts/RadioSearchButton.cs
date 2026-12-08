
using UnityEngine;
using UnityEngine.EventSystems;

namespace Chastota885
{
    /// <summary>
    /// Обрабатывает нажатие кнопки поиска сигнала на радиоприёмнике.
    /// </summary>
    public sealed class RadioSearchButton :
        MonoBehaviour, IPointerClickHandler
    {
        public void OnPointerClick(PointerEventData eventData)
        {
            if (GameManager.Instance == null)
                return;

            GameManager.Instance.TuneFrequency(
                GameManager.Instance.CurrentFrequency
            );
        }
    }
}
