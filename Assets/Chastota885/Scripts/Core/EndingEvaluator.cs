using System.Collections.Generic;
using System.Linq;

namespace Chastota885
{
    /// <summary>Выбирает развязку по условиям и приоритету.</summary>
    public sealed class EndingEvaluator
    {
        private readonly IDataProvider dataProvider;

        /// <summary>Выбирает развязку по условиям и приоритету.</summary>
        /// <param name="dataProvider">Источник сюжета.</param>
        public EndingEvaluator(IDataProvider dataProvider) { this.dataProvider = dataProvider; }

        public IEnumerable<EndingCondition> Unlocked(GameState state)
        {
            return dataProvider.GetAllEndings().Where(e => e.IsSecret && e.requiredFlags.All(state.HasFlag));
        }

        // Тайный путь выбирается только на последней сюжетной станции.
        public EndingCondition ChooseSecret(GameState state, string id)
        {
            if (state.CurrentDay != GameState.LastDay || !string.IsNullOrEmpty(state.FinalEndingId)) return null;
            var signal = dataProvider.GetSignalById(state.CurrentSignalId);
            if (signal == null || state.IsSignalCompleted(signal.id) || !signal.availability.IsMet(state)) return null;
            var choice = Unlocked(state).FirstOrDefault(e => e.id == id && e.IsMet(state));
            if (choice == null) return null;
            var immediate = Evaluate(state, false);
            return immediate ?? choice;
        }

        /// <summary>Возвращает первое выполненное правило по убыванию приоритета.</summary>
        /// <param name="state">Текущее состояние игрока.</param>
        public EndingCondition Evaluate(GameState state, bool dayComplete = true)
        {
            // Наибольший priority проверяется первым. При равенстве порядок в JSON.
            IEnumerable<EndingCondition> ordered =
                dataProvider.GetAllEndings().OrderByDescending(x => x.priority);

            foreach (EndingCondition ending in ordered)
                if (ending != null && !ending.IsSecret && (dayComplete || !ending.finalDayOnly) && ending.IsMet(state))
                    return ending;

            return null;
        }
    }
}
