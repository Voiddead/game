using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Chastota885.Tests
{
    /// <summary>Проверяет игровые правила на реальных записях content.json без изменения сохранений.</summary>
    public sealed class StoryTests
    {
        private IDataProvider data;

        /// <summary>Заново читает сценарий перед каждым испытанием.</summary>
        [SetUp]
        public void ReadContent() => data = new JsonDataProvider();

        /// <summary>Проверяет допуск настройки приёмника.</summary>
        /// <param name="frequency">Частота в мегагерцах.</param>
        /// <param name="found">Ожидается ли первая передача.</param>
        [TestCase(88.53f, true)]
        [TestCase(88.55f, false)]
        [TestCase(91.2f, false)]
        public void Tune(float frequency, bool found)
        {
            var signals = new SignalManager(data, new GameState());
            Assert.AreEqual(found, signals.FindSignal(frequency) != null);
        }

        /// <summary>Проверяет границы заряда и отклонение слишком дорогой реплики.</summary>
        [Test]
        public void BatteryLimits()
        {
            var state = new GameState();
            var first = data.GetSignalById("signal_station_01");
            state.SetCurrentSignal(first.id);
            state.SetValue(GameParameter.Battery, 4);
            Assert.Throws<System.InvalidOperationException>(() => state.AcceptResponse(first, first.responses[0]));
            Assert.AreEqual(4, state.Battery);
            state.ApplyEffect(GameParameter.Battery, -10);
            Assert.AreEqual(0, state.Battery);
            state.ApplyEffect(GameParameter.Battery, 200);
            Assert.AreEqual(100, state.Battery);
        }

        /// <summary>Убеждается, что снимок сохраняет принятое решение и историю.</summary>
        [Test]
        public void RestoreAfterFirstAnswer()
        {
            var state = new GameState();
            var first = data.GetSignalById("signal_station_01");
            state.SetCurrentSignal(first.id);
            state.AcceptResponse(first, first.responses.Single(r => r.id == "station_help"));
            state.AdvanceDay();
            var copy = new GameState();
            copy.LoadFrom(state.ToSaveData());
            Assert.AreEqual(2, copy.CurrentDay);
            Assert.AreEqual(95, copy.Battery);
            Assert.IsTrue(copy.IsSignalCompleted(first.id));
            Assert.IsTrue(copy.HasFlag("tower"));
            Assert.AreEqual(2, new SignalManager(data, copy).GetAvailableSignals().Count);
        }

        /// <summary>Проверяет конкретные последовательности решений. Дефис означает пропуск.</summary>
        [TestCase("----------", "home")]
        [TestCase("1---------", "home")]
        [TestCase("1---1-----", "evac")]
        [TestCase("------1-1-", "evac")]
        [TestCase("---1", "killer")]
        [TestCase("-----1", "creature")]
        [TestCase("22222", "blackout")]
        [TestCase("-11--2", "echo")]
        public void Route(string choices, string expected)
        {
            var state = new GameState();
            var radio = new SignalManager(data, state);
            var evaluator = new EndingEvaluator(data);
            EndingCondition ending = null;
            foreach (char choice in choices)
            {
                Assert.IsNull(ending);
                if (choice == '-') state.CompleteSignal(null);
                else
                {
                    var signal = radio.GetAvailableSignals()[0];
                    state.SetCurrentSignal(signal.id);
                    state.AcceptResponse(signal, signal.responses[choice - '1']);
                }
                ending = evaluator.Evaluate(state);
                if (ending == null) state.AdvanceDay();
            }
            Assert.AreEqual(expected, ending?.id);
            if (choices == "----------") Assert.AreEqual(100, state.Battery);
        }

        /// <summary>Обходит все допустимые решения, в том числе пропуски.</summary>
        [Test]
        public void AllRoutesHaveAnEnding()
        {
            var signals = new HashSet<string>();
            var endings = new HashSet<string>();
            var evaluator = new EndingEvaluator(data);
            void Explore(GameState state)
            {
                if (state.CurrentDay > GameState.LastDay) Assert.Fail("Нет финала");
                var radio = new SignalManager(data, state);
                var available = radio.GetAvailableSignals();
                if (available.Count == 0) Assert.Fail("Пустой эфир");
                void Next(GameState branch)
                {
                    var ending = evaluator.Evaluate(branch);
                    if (ending != null) endings.Add(ending.id);
                    else
                    {
                        branch.AdvanceDay();
                        Explore(branch);
                    }
                }
                foreach (var signal in available)
                {
                    if (signals.Add(signal.id)) Assert.AreSame(signal, radio.FindSignal(signal.frequency));
                    foreach (var response in signal.responses)
                    {
                        if (response.batteryCost > state.Battery) continue;
                        var branch = new GameState();
                        branch.LoadFrom(state.ToSaveData());
                        branch.SetCurrentSignal(signal.id);
                        branch.AcceptResponse(signal, response);
                        Next(branch);
                    }
                }
                state.CompleteSignal(null);
                Next(state);
            }
            Explore(new GameState());
            CollectionAssert.AreEquivalent(data.GetAllSignals().Select(s => s.id), signals);
            CollectionAssert.AreEquivalent(data.GetAllEndings().Select(e => e.id), endings);
        }
    }
}
