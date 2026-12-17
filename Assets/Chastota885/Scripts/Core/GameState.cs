using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chastota885
{
    /// <summary>Хранит параметры, историю решений и состояние текущего дня.</summary>
    public sealed class GameState
    {
        public const int LastDay = 10;
        public const int MinValue = 0;
        public const int MaxValue = 100;

        public float SavedFrequency { get; set; } = 88.5f;
        public int InsomniaDay { get; private set; }
        public int CurrentDay { get; private set; }
        public int Connection { get; private set; }
        public int Paranoia { get; private set; }
        public int Battery { get; private set; }
        public string CurrentSignalId { get; private set; }
        public string FinalEndingId { get; private set; }

        private readonly HashSet<string> activeFlags = new HashSet<string>();
        private readonly HashSet<string> completedSignals = new HashSet<string>();

        public event Action Changed;

        /// <summary>Хранит параметры, историю решений и состояние текущего дня.</summary>
        public GameState()
        {
            Reset();
        }

        /// <summary>Возвращает показатели первого дня и очищает историю.</summary>
        public void Reset()
        {
            CurrentDay = 1;
            InsomniaDay = UnityEngine.Random.Range(1, LastDay + 1);
            Connection = 50;
            Paranoia = 50;
            Battery = 100;
            CurrentSignalId = null;
            FinalEndingId = null;
            activeFlags.Clear();
            completedSignals.Clear();
            NotifyChanged();
        }

        /// <summary>Читает значение указанного параметра.</summary>
        /// <param name="parameter">Изменяемый или проверяемый показатель.</param>
        public int GetValue(GameParameter parameter)
        {
            switch (parameter)
            {
                case GameParameter.Connection: return Connection;
                case GameParameter.Paranoia: return Paranoia;
                case GameParameter.Battery: return Battery;
                default: throw new ArgumentOutOfRangeException(nameof(parameter));
            }
        }

        /// <summary>Изменяет показатель в пределах от нуля до ста.</summary>
        /// <param name="parameter">Изменяемый или проверяемый показатель.</param>
        /// <param name="amount">Величина изменения.</param>
        public void ApplyEffect(GameParameter parameter, int amount)
        {
            int value = Mathf.Clamp(GetValue(parameter) + amount, MinValue, MaxValue);
            SetValue(parameter, value);
        }

        /// <summary>Ограничивает новое значение и уведомляет подписчиков.</summary>
        /// <param name="parameter">Изменяемый или проверяемый показатель.</param>
        /// <param name="value">Новое значение.</param>
        public void SetValue(GameParameter parameter, int value)
        {
            value = Mathf.Clamp(value, MinValue, MaxValue);
            switch (parameter)
            {
                case GameParameter.Connection: Connection = value; break;
                case GameParameter.Paranoia: Paranoia = value; break;
                case GameParameter.Battery: Battery = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(parameter));
            }
            NotifyChanged();
        }

        /// <summary>Проверяет наличие сюжетного признака.</summary>
        /// <param name="flag">Название сюжетного признака.</param>
        public bool HasFlag(string flag)
        {
            return !string.IsNullOrWhiteSpace(flag) && activeFlags.Contains(flag);
        }

        /// <summary>Регистрирует последствие принятого решения.</summary>
        /// <param name="flag">Название сюжетного признака.</param>
        public void AddFlag(string flag)
        {
            if (!string.IsNullOrWhiteSpace(flag) && activeFlags.Add(flag)) NotifyChanged();
        }

        /// <summary>Снимает сюжетный признак, если он установлен.</summary>
        /// <param name="flag">Название сюжетного признака.</param>
        public void RemoveFlag(string flag)
        {
            if (!string.IsNullOrWhiteSpace(flag) && activeFlags.Remove(flag)) NotifyChanged();
        }

        /// <summary>Проверяет, был ли уже отправлен ответ на передачу.</summary>
        /// <param name="signalId">Идентификатор передачи.</param>
        public bool IsSignalCompleted(string signalId)
        {
            return !string.IsNullOrWhiteSpace(signalId) && completedSignals.Contains(signalId);
        }

        /// <summary>Запоминает выбранную передачу до принятия решения.</summary>
        /// <param name="signalId">Идентификатор передачи.</param>
        public void SetCurrentSignal(string signalId)
        {
            CurrentSignalId = signalId;
            NotifyChanged();
        }

        /// <summary>Применяет эффекты ответа один раз после проверки стоимости.</summary>
        /// <param name="signal">Текущий сигнал.</param>
        /// <param name="response">Реплика из списка сигнала.</param>
        public void AcceptResponse(SignalData signal, ResponseData response)
        {
            if (IsSignalCompleted(signal.id) || CurrentSignalId != signal.id || !signal.responses.Contains(response)
                || Battery < response.batteryCost || response.batteryCost < 0)
                throw new InvalidOperationException("Недоступный ответ.");
            ApplyEffect(GameParameter.Battery, -response.batteryCost);
            foreach (var effect in response.effects) ApplyEffect(effect.parameter, effect.amount);
            foreach (var flag in response.flagsToAdd) AddFlag(flag);
            foreach (var flag in response.flagsToRemove) RemoveFlag(flag);
            CompleteSignal(signal.id);
        }

        /// <summary>Фиксирует ответ и закрывает передачу.</summary>
        /// <param name="signalId">Идентификатор передачи.</param>
        public void CompleteSignal(string signalId)
        {
            if (string.IsNullOrWhiteSpace(signalId) || CurrentSignalId != signalId || !completedSignals.Add(signalId))
                throw new InvalidOperationException("Сначала настройтесь на доступную передачу.");
            CurrentSignalId = null;
            NotifyChanged();
        }

        /// <summary>Разрешает приём нового сообщения на следующий день.</summary>
        public void AdvanceDay()
        {
            CurrentDay++;
            CurrentSignalId = null;
            NotifyChanged();
        }

        /// <summary>Фиксирует достигнутую концовку.</summary>
        /// <param name="endingId">Идентификатор финала.</param>
        public void SetEnding(string endingId)
        {
            FinalEndingId = endingId;
            CurrentSignalId = null;
            NotifyChanged();
        }

        /// <summary>Копирует числа и историю в сериализуемый снимок.</summary>
        public SaveData ToSaveData()
        {
            SaveData data = new SaveData
            {
                currentDay = CurrentDay,
                insomniaDay = InsomniaDay,
                frequency = SavedFrequency,
                connection = Connection,
                paranoia = Paranoia,
                battery = Battery,
                currentSignalId = CurrentSignalId,
                finalEndingId = FinalEndingId,
                activeFlags = new List<string>(activeFlags),
                completedSignalIds = new List<string>(completedSignals)
            };
            return data;
        }

        /// <summary>Восстанавливает показатели и множества из сохранения.</summary>
        /// <param name="data">Снимок прогресса.</param>
        public void LoadFrom(SaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            SavedFrequency = data.frequency >= 87.5f && data.frequency <= 108f ? data.frequency : 88.5f;
            CurrentDay = Mathf.Max(1, data.currentDay);
            InsomniaDay = data.insomniaDay >= 1 && data.insomniaDay <= LastDay
                ? data.insomniaDay : UnityEngine.Random.Range(Mathf.Clamp(CurrentDay, 1, LastDay), LastDay + 1);
            Connection = Mathf.Clamp(data.connection, MinValue, MaxValue);
            Paranoia = Mathf.Clamp(data.paranoia, MinValue, MaxValue);
            Battery = Mathf.Clamp(data.battery, MinValue, MaxValue);
            CurrentSignalId = data.currentSignalId;
            FinalEndingId = data.finalEndingId;
            activeFlags.Clear();
            completedSignals.Clear();
            if (data.activeFlags != null)
                foreach (string flag in data.activeFlags)
                    if (!string.IsNullOrWhiteSpace(flag)) activeFlags.Add(flag);
            if (data.completedSignalIds != null)
                foreach (string id in data.completedSignalIds)
                    if (!string.IsNullOrWhiteSpace(id)) completedSignals.Add(id);
            NotifyChanged();
        }

        /// <summary>Оповещает подписчиков об изменении прогресса.</summary>
        private void NotifyChanged() { Changed?.Invoke(); }
    }
}
