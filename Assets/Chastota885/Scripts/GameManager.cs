using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Chastota885
{
    /// <summary>Управляет одним прохождением в игровой сцене.</summary>
    public sealed class GameManager : MonoBehaviour
    {
        public const int LastDay = GameState.LastDay;
        public static GameManager Instance { get; private set; }
        public GameState State { get; private set; }
        public SignalManager Signals { get; private set; }
        public SignalData CurrentSignal { get; private set; }
        public EndingCondition Ending { get; private set; }
        public float CurrentFrequency { get; private set; } = 88.5f;
        public string Status { get; private set; } = "Настройте приёмник и нажмите «Поиск».";
        public string Error { get; private set; }
        public string SaveWarning { get; private set; }
        public event Action<float> FrequencyChanged;
        public event Action<SignalData> SignalFound;
        public IReadOnlyList<ResponseData> CurrentResponses =>
            CurrentSignal == null ? Array.Empty<ResponseData>() : CurrentSignal.responses;

        private IDataProvider data;
        private EndingEvaluator evaluator;

        /// <summary>Подключает данные и восстанавливает последний сеанс.</summary>
        private void Awake()
        {
            Instance = this;
            try
            {
                data = new JsonDataProvider();
                State = new GameState();
                Signals = new SignalManager(data, State);
                evaluator = new EndingEvaluator(data);
                if (RadioGameUI.NewSession)
                {
                    RadioGameUI.NewSession = false;
                    StartNewGame();
                }
                else if (SaveSystem.TryLoad(State))
                    Restore();
                else if (SaveSystem.HasSave)
                    Error = "Не удалось прочитать сохранение. Начните новую игру через меню.";
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Error = "Ошибка загрузки. Проверьте файл StreamingAssets/content.json.";
            }
        }

        /// <summary>Освобождает ссылку при переходе в меню.</summary>
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Возвращает финал, незаконченный разговор или поиск.</summary>
        private void Restore()
        {
            if (!string.IsNullOrEmpty(State.FinalEndingId))
            {
                Ending = data.GetAllEndings().FirstOrDefault(e => e.id == State.FinalEndingId);
                if (Ending == null) Error = "Сохранённая концовка отсутствует в сценарии.";
                return;
            }
            if (State.HasAnsweredToday)
            {
                AdvanceToNextDay();
                return;
            }
            CurrentFrequency = State.SavedFrequency;
            var saved = data.GetSignalById(State.CurrentSignalId);
            if (saved != null && GetAvailableSignals().Contains(saved))
            {
                CurrentSignal = saved;
                CurrentFrequency = saved.frequency;
                Status = "Принятая передача восстановлена.";
            }

        }

        /// <summary>Начинает игру после подтверждения замены прогресса.</summary>
        public void StartNewGame()
        {
            State.Reset();
            CurrentSignal = null;
            Ending = null;
            CurrentFrequency = 88.5f;
            FrequencyChanged?.Invoke(CurrentFrequency);
            Status = "Настройте приёмник и нажмите «Поиск».";
            Save();
        }

        /// <summary>Изменяет настройку в диапазоне FM.</summary>
        /// <param name="amount">Сдвиг в мегагерцах.</param>
        public void AdjustFrequency(float amount)
        {
            if (Error != null || Ending != null || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            SetFrequency(Mathf.Clamp(Mathf.Round((CurrentFrequency + amount) * 10f) / 10f, 87.5f, 108f));
        }

        /// <summary>При смене частоты закрывает прежнюю передачу.</summary>
        /// <param name="frequency">Новая частота в мегагерцах.</param>
        private void SetFrequency(float frequency)
        {
            if (CurrentFrequency != frequency)
            {
                CurrentSignal = null;
                State.SetCurrentSignal(null);
                Status = "Нажмите «Поиск», чтобы прослушать эфир.";
            }
            CurrentFrequency = frequency;
            FrequencyChanged?.Invoke(frequency);
        }

        /// <summary>Проверяет ввод и ищет передачу в допустимом диапазоне.</summary>
        /// <param name="frequency">Частота приёмника в мегагерцах.</param>
        public void TuneFrequency(float frequency)
        {
            if (Error != null || Ending != null || State.HasAnsweredToday) return;
            if (float.IsNaN(frequency) || frequency < 87.5f || frequency > 108f)
            {
                Status = "Диапазон приёмника — от 87,5 до 108 МГц.";
                return;
            }
            SetFrequency(frequency);
            CurrentSignal = Signals.FindSignal(frequency);
            State.SetCurrentSignal(CurrentSignal?.id);
            Status = CurrentSignal == null ? "Только шум. Проверьте частоты в журнале." : "Сигнал принят.";
            Save();
            SignalFound?.Invoke(CurrentSignal);
        }

        /// <summary>Применяет один допустимый ответ и фиксирует новый день или финал.</summary>
        /// <param name="responseId">Идентификатор выбранной реплики.</param>
        public void SelectResponse(string responseId)
        {
            if (CurrentSignal == null || State.HasAnsweredToday || Ending != null) return;
            var response = CurrentSignal.responses.Find(r => r.id == responseId);
            if (response == null || State.Battery < response.batteryCost)
            {
                Status = response == null ? "Ответ не найден." : "Недостаточно заряда.";
                return;
            }
            State.AcceptResponse(CurrentSignal, response);
            CurrentSignal = null;
            if (response.advanceDay || State.CurrentDay >= LastDay) AdvanceToNextDay();
            else Save();
        }

        /// <summary>Оставляет радио выключенным до завтра без расхода заряда.</summary>
        public void SkipDay()
        {
            if (Error != null || Ending != null || State.HasAnsweredToday) return;
            CurrentSignal = null;
            State.CompleteSignal(null);
            AdvanceToNextDay();
        }

        /// <summary>Проверяет последствия до смены дня, включая досрочные финалы.</summary>
        public void AdvanceToNextDay()
        {
            if (!State.HasAnsweredToday || Ending != null) return;
            Ending = evaluator.Evaluate(State);
            if (Ending != null) State.SetEnding(Ending.id);
            else if (State.CurrentDay >= LastDay)
                Error = "В сценарии отсутствует общая развязка.";
            else
            {
                State.AdvanceDay();
                Status = "Наступил день " + State.CurrentDay + ". В журнале новые частоты.";
            }
            Save();
        }

        /// <summary>Фиксирует прогресс и сообщает об ошибке записи.</summary>
        public void Save()
        {
            if (Error != null || State == null) return;
            State.SavedFrequency = CurrentFrequency;
            SaveWarning = SaveSystem.Save(State) ? null : "Не удалось сохранить игру. Проверьте доступ к диску.";
        }

        /// <summary>Возвращает передачи, доступные в текущий день.</summary>
        public IReadOnlyList<SignalData> GetAvailableSignals() => Signals.GetAvailableSignals();
    }
}
