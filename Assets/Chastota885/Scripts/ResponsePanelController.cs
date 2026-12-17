
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chastota885
{
    /// <summary>
    /// Создаёт кнопки ответов при обнаружении радиосигнала.
    /// </summary>
    public sealed class ResponsePanelController : MonoBehaviour
    {
        [SerializeField] private GameObject responsesPanel;
        [SerializeField] private Button responseButtonTemplate;

        private readonly List<GameObject> createdButtons = new();

        /// <summary>Подключает обработчик приёма сигнала.</summary>
        private void OnEnable()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.SignalFound += ShowResponses;
        }

        /// <summary>Скрывает шаблон кнопки и панель при запуске.</summary>
        private void Start()
        {
            if (responsesPanel != null)
                responsesPanel.SetActive(false);

            if (responseButtonTemplate != null)
                responseButtonTemplate.gameObject.SetActive(false);
        }

        /// <summary>Создаёт кнопки вариантов ответа на принятую передачу.</summary>
        /// <param name="signal">Принятая передача.</param>
        private void ShowResponses(SignalData signal)
        {
            ClearButtons();

            if (GameManager.Instance == null ||
                responsesPanel == null ||
                responseButtonTemplate == null)
                return;

            var responses = GameManager.Instance.CurrentResponses;

            if (responses.Count == 0)
                return;

            responsesPanel.SetActive(true);

            foreach (ResponseData response in responses)
            {
                Button newButton = Instantiate(
                    responseButtonTemplate,
                    responseButtonTemplate.transform.parent
                );

                newButton.gameObject.SetActive(true);

                TMP_Text buttonText =
                    newButton.GetComponentInChildren<TMP_Text>();

                if (buttonText != null)
                {
                    buttonText.text = response.text;
                }

                string responseId = response.id;

                newButton.onClick.AddListener(() =>
                {
                    GameManager.Instance.SelectResponse(responseId);
                    responsesPanel.SetActive(false);
                    ClearButtons();
                });

                createdButtons.Add(newButton.gameObject);
            }
        }

        /// <summary>Удаляет кнопки предыдущей передачи.</summary>
        private void ClearButtons()
        {
            foreach (GameObject button in createdButtons)
            {
                if (button != null)
                    Destroy(button);
            }

            createdButtons.Clear();
        }

        /// <summary>Снимает подписку при отключении панели.</summary>
        private void OnDisable()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.SignalFound -= ShowResponses;
        }
    }
}
