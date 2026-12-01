
using System.Globalization;
using UnityEngine;

namespace Chastota885
{
    /// <summary>
    /// Отвечает за отображение игрового интерфейса и взаимодействие игрока с радио.
    /// </summary>
    public sealed class RadioGameUI : MonoBehaviour
    {
        private string frequencyInput = "88.50";
        private string status = "Загрузка...";

        private SignalData visibleSignal;
        private EndingCondition visibleEnding;

        private Vector2 scroll;
        private bool subscribed;

        /// <summary>
        /// Подключает обработчики событий игрового менеджера.
        /// </summary>
        private void Start()
        {
            if (GameManager.Instance == null)
            {
                status = "GameManager не найден.";
                return;
            }

            SubscribeToEvents();
            RefreshInterface();

            status = "День " + GameManager.Instance.State.CurrentDay
                + ". Настройте радио.";

            Debug.Log("RadioGameUI успешно запущен.");
        }

        /// <summary>
        /// Подписывается на события GameManager.
        /// </summary>
        private void SubscribeToEvents()
        {
            if (subscribed || GameManager.Instance == null)
                return;

            GameManager.Instance.SignalFound += HandleSignalFound;
            GameManager.Instance.StatusChanged += HandleStatus;
            GameManager.Instance.GameEnded += HandleGameEnded;
            GameManager.Instance.StateChanged += HandleStateChanged;

            subscribed = true;
        }

        /// <summary>
        /// Отписывается от событий при отключении объекта.
        /// </summary>
        private void OnDisable()
        {
            UnsubscribeFromEvents();
        }

        /// <summary>
        /// Удаляет подписки на события GameManager.
        /// </summary>
        private void UnsubscribeFromEvents()
        {
            if (!subscribed || GameManager.Instance == null)
                return;

            GameManager.Instance.SignalFound -= HandleSignalFound;
            GameManager.Instance.StatusChanged -= HandleStatus;
            GameManager.Instance.GameEnded -= HandleGameEnded;
            GameManager.Instance.StateChanged -= HandleStateChanged;

            subscribed = false;
        }

        /// <summary>
        /// Восстанавливает отображение текущего состояния игры.
        /// </summary>
        private void RefreshInterface()
        {
            if (GameManager.Instance == null ||
                GameManager.Instance.State == null)
                return;

            GameState state = GameManager.Instance.State;

            visibleSignal = GameManager.Instance.CurrentSignal;
            visibleEnding = null;

            if (!string.IsNullOrEmpty(state.FinalEndingId))
            {
                status = "Игра завершена.";
            }
        }

        /// <summary>
        /// Обрабатывает обнаружение радиосигнала.
        /// </summary>
        /// <param name="signal">Обнаруженный сигнал.</param>
        private void HandleSignalFound(SignalData signal)
        {
            visibleSignal = signal;
            visibleEnding = null;
        }

        /// <summary>
        /// Обновляет текст состояния эфира.
        /// </summary>
        /// <param name="message">Новое сообщение.</param>
        private void HandleStatus(string message)
        {
            status = message;
        }

        /// <summary>
        /// Отображает полученную концовку.
        /// </summary>
        /// <param name="ending">Достигнутая концовка.</param>
        private void HandleGameEnded(EndingCondition ending)
        {
            visibleEnding = ending;
            visibleSignal = null;
            status = "Игра завершена.";
        }

        /// <summary>
        /// Обрабатывает изменение игровых параметров.
        /// </summary>
        private void HandleStateChanged()
        {
            // Состояние обновляется при следующей отрисовке OnGUI.
        }

        /// <summary>
        /// Отображает игровой интерфейс.
        /// </summary>
        private void OnGUI()
        {
            if (GameManager.Instance == null ||
                GameManager.Instance.State == null)
            {
                GUILayout.Label("GameManager не найден.");
                return;
            }

            GameState state = GameManager.Instance.State;

            float width = Mathf.Min(Screen.width - 40, 650);
            float height = Mathf.Max(Screen.height - 40, 200);

            GUILayout.BeginArea(
                new Rect(20, 20, width, height),
                GUI.skin.box
            );

            scroll = GUILayout.BeginScrollView(scroll);

            GUILayout.Label("ЧАСТОТА 88.5", HeaderStyle());

            GUILayout.Space(10);

            GUILayout.Label("День: " + state.CurrentDay);
            GUILayout.Label("Связь: " + state.Connection + " / 100");
            GUILayout.Label("Паранойя: " + state.Paranoia + " / 100");
            GUILayout.Label("Батарея: " + state.Battery + " / 100");

            GUILayout.Space(15);

            GUILayout.Label("НАСТРОЙКА РАДИО", SectionStyle());

            GUILayout.BeginHorizontal();

            GUILayout.Label("Частота (MHz):", GUILayout.Width(120));

            frequencyInput = GUILayout.TextField(
                frequencyInput,
                GUILayout.Width(120)
            );

            if (GUILayout.Button(
                "Поймать сигнал",
                GUILayout.Width(150)))
            {
                TuneRadio();
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(15);

            if (visibleSignal != null)
            {
                DrawSignal();
            }
            else if (visibleEnding != null)
            {
                DrawEnding();
            }
            else if (state.HasAnsweredToday)
            {
                GUILayout.Label("Сегодняшний сигнал обработан.");

                if (GUILayout.Button(
                    "Перейти к следующему дню",
                    GUILayout.Height(35)))
                {
                    GameManager.Instance.AdvanceToNextDay();
                }
            }

            GUILayout.Space(15);

            GUILayout.Label("СОСТОЯНИЕ ЭФИРА", SectionStyle());
            GUILayout.Label(status, GUILayout.MinHeight(40));

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary>
        /// Проверяет частоту и передает ее игровому менеджеру.
        /// </summary>
        private void TuneRadio()
        {
            string normalized = frequencyInput.Replace(',', '.');

            if (!float.TryParse(
                normalized,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out float frequency))
            {
                status = "Введите корректную частоту.";
                return;
            }

            GameManager.Instance.TuneFrequency(frequency);
        }

        /// <summary>
        /// Отображает найденный сигнал и варианты ответа.
        /// </summary>
        private void DrawSignal()
        {
            GUILayout.Label(visibleSignal.title, SectionStyle());
            GUILayout.Label(visibleSignal.body);

            GUILayout.Space(10);

            GUILayout.Label("ВАШ ОТВЕТ", SectionStyle());

            foreach (ResponseData response in visibleSignal.responses)
            {
                if (response == null)
                    continue;

                string caption = response.text
                    + " (расход батареи: "
                    + response.batteryCost + ")";

                if (GUILayout.Button(
                    caption,
                    GUILayout.MinHeight(40)))
                {
                    GameManager.Instance.SelectResponse(response.id);
                }
            }
        }

        /// <summary>
        /// Отображает финальную концовку игры.
        /// </summary>
        private void DrawEnding()
        {
            GUILayout.Label(visibleEnding.title, SectionStyle());
            GUILayout.Label(visibleEnding.body);

            GUILayout.Space(10);

            if (GUILayout.Button(
                "Начать заново",
                GUILayout.Height(40)))
            {
                visibleEnding = null;
                visibleSignal = null;

                GameManager.Instance.StartNewGame();
                RefreshInterface();
            }
        }

        /// <summary>
        /// Создает стиль заголовка игрового интерфейса.
        /// </summary>
        private GUIStyle HeaderStyle()
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold
            };
        }

        /// <summary>
        /// Создает стиль заголовков разделов.
        /// </summary>
        private GUIStyle SectionStyle()
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold
            };
        }
    }
}
