using System.Collections.Generic;

namespace Chastota885
{
    /// <summary>Предоставляет сценарий для поиска передач и расчёта финала.</summary>
    public interface IDataProvider
    {
        /// <summary>Возвращает передачи в порядке файла.</summary>
        IReadOnlyList<SignalData> GetAllSignals();
        /// <summary>Возвращает набор правил финала.</summary>
        IReadOnlyList<EndingCondition> GetAllEndings();
        /// <summary>Ищет передачу по идентификатору для восстановления.</summary>
        /// <param name="id">Идентификатор передачи.</param>
        SignalData GetSignalById(string id);
    }
}
