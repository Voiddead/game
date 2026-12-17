using System.Collections.Generic;

namespace Chastota885
{
    /// <summary>Отбирает передачи с учётом времени, истории и настройки радио.</summary>
    public sealed class SignalManager
    {
        private readonly IDataProvider dataProvider;
        private readonly GameState state;

        /// <summary>Отбирает передачи с учётом времени, истории и настройки радио.</summary>
        /// <param name="dataProvider">Источник сюжета.</param>
        /// <param name="state">Текущее состояние игрока.</param>
        public SignalManager(IDataProvider dataProvider, GameState state)
        {
            this.dataProvider = dataProvider;
            this.state = state;
        }

        public int DailyCount => System.Linq.Enumerable.Count(dataProvider.GetAllSignals(),
            s => s.availability.IsMet(state));

        /// <summary>Ищет первое доступное сообщение в пределах допуска.</summary>
        /// <param name="tunedFrequency">Настройка приёмника в мегагерцах.</param>
        public SignalData FindSignal(float tunedFrequency)
        {
            if (!string.IsNullOrEmpty(state.FinalEndingId))
                return null;

            foreach (SignalData signal in dataProvider.GetAllSignals())
            {
                if (signal == null || state.IsSignalCompleted(signal.id)) continue;
                if (signal.availability == null || !signal.availability.IsMet(state)) continue;
                if (System.Math.Abs(signal.frequency - tunedFrequency) <= signal.tolerance)
                    return signal;
            }
            return null;
        }

        /// <summary>Собирает доступные и ещё не завершённые передачи.</summary>
        public IReadOnlyList<SignalData> GetAvailableSignals()
        {
            List<SignalData> result = new List<SignalData>();
            if (!string.IsNullOrEmpty(state.FinalEndingId)) return result;

            foreach (SignalData signal in dataProvider.GetAllSignals())
                if (signal != null && !state.IsSignalCompleted(signal.id) &&
                    signal.availability != null && signal.availability.IsMet(state))
                    result.Add(signal);
            return result;
        }
    }
}
