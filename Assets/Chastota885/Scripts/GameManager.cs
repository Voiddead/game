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
        public event Action DayChanged;
        public int Total => Signals.DailyCount;
        public string Error { get; private set; }
        public string SaveWarning { get; private set; }
        public event Action<float> FrequencyChanged;
        public event Action<SignalData> SignalFound;
        public IReadOnlyList<ResponseData> CurrentResponses =>
            CurrentSignal == null ? Array.Empty<ResponseData>() : CurrentSignal.responses;

        private IDataProvider data;
        private EndingEvaluator evaluator;
        public IReadOnlyList<EndingCondition> Unlocked { get; private set; } = Array.Empty<EndingCondition>();

        private void RefreshUnlocks() => Unlocked = evaluator.Unlocked(State).ToArray();

        public void RecordBroadcast(HiddenBroadcast broadcast)
        {
            if (broadcast == null || Ending != null || Error != null ||
                broadcast != HiddenBroadcast.Find(State, Mathf.RoundToInt(CurrentFrequency * 10)) ||
                !broadcast.Complete(State)) return;
            RefreshUnlocks();
            Save();
        }

        public void ChooseSecret(int index)
        {
            if (Error != null || Ending != null || CurrentSignal == null || index < 0 || index >= Unlocked.Count) return;
            var selected = evaluator.ChooseSecret(State, Unlocked[index].id);
            if (selected == null) return;
            State.CompleteSignal(CurrentSignal.id);
            Ending = selected;
            State.SetEnding(Ending.id);
            CurrentSignal = null;
            SignalFound?.Invoke(null);
            Save();
        }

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
                if (!SaveSystem.Ready && !SaveSystem.Refresh())
                {
                    RadioGameUI.NewSession = false;
                    Error = SaveSystem.LastError;
                    return;
                }
                if (RadioGameUI.NewSession)
                {
                    RadioGameUI.NewSession = false;
                    StartNewGame();
                }
                else if (SaveSystem.TryLoad(State))
                    Restore();
                else if (SaveSystem.HasSave)
                    Error = "Не удалось прочитать сохранение MSSQL.";
                else StartNewGame();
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
            HiddenBroadcast.RestoreUnlocks(State);
            RefreshUnlocks();
            if (!string.IsNullOrEmpty(State.FinalEndingId))
            {
                Ending = data.GetAllEndings().FirstOrDefault(e => e.id == State.FinalEndingId);
                if (Ending == null) Error = "Сохранённая концовка отсутствует в сценарии.";
                return;
            }
            TuneFrequency(State.SavedFrequency);
        }

        public void StartNewGame()
        {
            State.Reset();
            RefreshUnlocks();
            Ending = null;
            TuneFrequency(87.5f);
            Save();
        }

        public void AdjustFrequency(float amount)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount)) return;
            float next = Mathf.Clamp(Mathf.Round((CurrentFrequency + amount) * 10f) / 10f, 87.5f, 108f);
            if (next != CurrentFrequency) TuneFrequency(next);
        }

        public void TuneFrequency(float frequency)
        {
            if (Error != null || Ending != null || float.IsNaN(frequency) || frequency < 87.5f || frequency > 108f) return;
            CurrentFrequency = Mathf.Round(frequency * 10f) / 10f;
            CurrentSignal = Signals.FindSignal(CurrentFrequency);
            State.SetCurrentSignal(CurrentSignal?.id);
            FrequencyChanged?.Invoke(CurrentFrequency);
            SignalFound?.Invoke(CurrentSignal);
        }

        public void SelectResponse(string responseId)
        {
            if (CurrentSignal == null || Ending != null) return;
            var response = CurrentSignal.responses.Find(r => r.id == responseId);
            if (response == null || State.Battery < response.batteryCost) return;
            State.AcceptResponse(CurrentSignal, response);
            ResolveSignal();
        }

        private void ResolveSignal()
        {
            CurrentSignal = null;
            State.SetCurrentSignal(null);
            Ending = evaluator.Evaluate(State);
            if (Ending != null) State.SetEnding(Ending.id);
            else
            {
                if (State.CurrentDay >= LastDay) Error = "Не задан финал.";
                else
                {
                    State.AdvanceDay();
                    DayChanged?.Invoke();
                }
            }
            if (Ending == null) TuneFrequency(CurrentFrequency);
            else SignalFound?.Invoke(null);
            Save();
        }

        /// <summary>Фиксирует прогресс и сообщает об ошибке записи.</summary>
        public bool Save()
        {
            if (Error != null || State == null) return false;
            State.SavedFrequency = CurrentFrequency;
            SaveWarning = SaveSystem.Save(State) ? null : SaveSystem.LastError;
            return SaveWarning == null;
        }

        /// <summary>Возвращает передачи, доступные в текущий день.</summary>
        public IReadOnlyList<SignalData> GetAvailableSignals() => Signals.GetAvailableSignals();
    }
}
