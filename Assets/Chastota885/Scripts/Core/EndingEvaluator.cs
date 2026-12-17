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

        /// <summary>Возвращает первое выполненное правило по убыванию приоритета.</summary>
        /// <param name="state">Текущее состояние игрока.</param>
        public EndingCondition Evaluate(GameState state)
        {
            // Наибольший priority проверяется первым. При равенстве порядок в JSON.
            IEnumerable<EndingCondition> ordered =
                dataProvider.GetAllEndings().OrderByDescending(x => x.priority);

            foreach (EndingCondition ending in ordered)
                if (ending != null && ending.IsMet(state))
                    return ending;

            return null;
        }
    }
}
