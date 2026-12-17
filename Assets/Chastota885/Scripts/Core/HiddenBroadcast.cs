using System;

namespace Chastota885
{
    /// <summary>Пиратская передача не попадает в перечень сюжетных радиостанций.</summary>
    public sealed class HiddenBroadcast
    {
        public readonly int Tenths;
        public readonly string Clip;
        public readonly string Title;
        public readonly string Series;
        public bool IsSpecial => Series == null;
        public string Flag => "heard_" + Clip;
        public string SeriesName => Series == "party" ? "Кассета" : Series == "relay" ? "Узел связи" : "Петля";

        private HiddenBroadcast(int tenths, string clip, string title, string series)
        {
            Tenths = tenths;
            Clip = clip;
            Title = title;
            Series = series;
        }

        private static readonly HiddenBroadcast Insomnia =
            new HiddenBroadcast(944, "insomnia", "Я не мог заснуть", null);

        public static HiddenBroadcast SpecialToday(GameState state) =>
            state.CurrentDay == state.InsomniaDay && string.IsNullOrEmpty(state.FinalEndingId) ? Insomnia : null;

        private static readonly HiddenBroadcast[] Schedule = {
            new HiddenBroadcast(923, "mixtape", "Рикролл", "party"),
            new HiddenBroadcast(1010, "cat", "Меня зовут Вито Скалетта", "relay"),
            new HiddenBroadcast(967, "sixseven", "Берсерк • Огоньки мечты", "party"),
            new HiddenBroadcast(1044, "line", "Коннор • 28 ударов ножом", "relay"),
            new HiddenBroadcast(900, "player", "Да ладно!", "party"),
            new HiddenBroadcast(998, "shift", "Маршрут построен", "loop"),
            new HiddenBroadcast(953, "crown", "Мне уже этот мир абсолютно понятен", "relay"),
            new HiddenBroadcast(1077, "bot", "Не понял… А, понял!", "loop"),
            new HiddenBroadcast(891, "taxi", "Сидим с бобром за столом", "party"),
            new HiddenBroadcast(1036, "alarm", "Хозяин, вставай!", "loop")
        };

        public static HiddenBroadcast Today(GameState state) =>
            state.CurrentDay >= 1 && state.CurrentDay <= Schedule.Length ? Schedule[state.CurrentDay-1] : null;

        public static HiddenBroadcast Find(GameState state, int tenths)
        {
            if (tenths == Insomnia.Tenths) return SpecialToday(state);
            var today = Today(state);
            return today != null && today.Tenths == tenths && string.IsNullOrEmpty(state.FinalEndingId) ? today : null;
        }

        public int Count(GameState state)
        {
            int n = 0;
            foreach (var item in Schedule)
                if (item.Series == Series && state.HasFlag(item.Flag)) n++;
            return n;
        }

        // Старые сохранения помнили только последнюю серию, но содержат все записи.
        public static void RestoreUnlocks(GameState state)
        {
            foreach (var item in Schedule)
                if (item.Count(state) >= 3) state.AddFlag("route_" + item.Series);
        }

        public bool Complete(GameState state)
        {
            if (IsSpecial || Today(state) != this || state.HasFlag(Flag) || !string.IsNullOrEmpty(state.FinalEndingId)) return false;
            state.AddFlag(Flag);
            if (Count(state) >= 3) state.AddFlag("route_" + Series);
            return true;
        }
    }
}
