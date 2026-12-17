
using System.Globalization;
using TMPro;
using UnityEngine;

namespace Chastota885
{
    /// <summary>
    /// Отображает текущую частоту радиоприёмника.
    /// </summary>
    public sealed class FrequencyDisplay : MonoBehaviour
    {
        [SerializeField] private TMP_Text frequencyText;

        /// <summary>Подключает дисплей к приёмнику.</summary>
        private void Start()
        {
            if (frequencyText == null)
            {
                Debug.LogError("Не назначен текст частоты в Inspector!");
                return;
            }

            if (GameManager.Instance == null)
            {
                Debug.LogError("GameManager не найден.");
                return;
            }

            GameManager.Instance.FrequencyChanged += UpdateFrequency;
            UpdateFrequency(GameManager.Instance.CurrentFrequency);
        }

        /// <summary>Выводит частоту в мегагерцах с двумя знаками после точки.</summary>
        /// <param name="frequency">Частота в мегагерцах.</param>
        private void UpdateFrequency(float frequency)
        {
            if (frequencyText == null)
                return;

            frequencyText.text = frequency.ToString(
                "00.00",
                CultureInfo.InvariantCulture
            ) + " МГц";
        }

        /// <summary>Отключает обработчик изменения частоты.</summary>
        private void OnDestroy()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.FrequencyChanged -= UpdateFrequency;
        }
    }
}
