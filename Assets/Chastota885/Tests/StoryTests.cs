using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Chastota885.Tests
{
    /// <summary>Проверяет игровые правила на реальных записях content.json без изменения сохранений.</summary>
    public sealed class StoryTests
    {
        private IDataProvider data;

        [Test]
        public void InsomniaIsOptionalAndSurvivesReload()
        {
            var state = new GameState();
            int chosen = state.InsomniaDay;
            Assert.IsTrue(chosen >= 1 && chosen <= GameState.LastDay);
            int found = 0;
            for (int day = 1; day <= GameState.LastDay; day++)
            {
                var copy = new GameState();
                copy.LoadFrom(UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(state.ToSaveData())));
                Assert.AreEqual(chosen,copy.InsomniaDay);
                var daily = HiddenBroadcast.Today(copy);
                Assert.AreSame(daily,HiddenBroadcast.Find(copy,daily.Tenths));
                var extra = HiddenBroadcast.Find(copy,944);
                Assert.AreEqual(day == chosen, extra != null);
                if (extra != null)
                {
                    found++;
                    var before = UnityEngine.JsonUtility.ToJson(copy.ToSaveData());
                    Assert.IsFalse(extra.Complete(copy));
                    Assert.AreEqual(before,UnityEngine.JsonUtility.ToJson(copy.ToSaveData()));
                }
                if (day < GameState.LastDay) state.AdvanceDay();
            }
            Assert.AreEqual(1,found);
        }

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

        [TestCase("3333333333", "home")]
        [TestCase("1333133333", "evac")]
        [TestCase("3333331313", "evac")]
        [TestCase("3331", "killer")]
        [TestCase("333331", "creature")]
        [TestCase("22222", "blackout")]
        [TestCase("311332", "echo")]
        public void Route(string choices, string expected)
        {
            var state = new GameState();
            var radio = new SignalManager(data, state);
            var evaluator = new EndingEvaluator(data);
            EndingCondition ending = null;
            foreach (char choice in choices)
            {
                Assert.IsNull(ending);
                var signal = radio.GetAvailableSignals()[0];
                state.SetCurrentSignal(signal.id);
                state.AcceptResponse(signal, signal.responses[choice - '1']);
                ending = evaluator.Evaluate(state);
                if (ending == null) state.AdvanceDay();
            }
            Assert.AreEqual(expected, ending?.id);
            if (choices == "3333333333") Assert.AreEqual(100, state.Battery);
        }

        [TestCase(2, 0)]
        [TestCase(2, 1)]
        [TestCase(5, 0)]
        [TestCase(5, 1)]
        public void EitherStation(int day, int first)
        {
            var state = new GameState();
            while (state.CurrentDay < day) state.AdvanceDay();
            var radio = new SignalManager(data, state);
            var all = radio.GetAvailableSignals();
            Assert.AreEqual(2, all.Count);
            var signal = all[first];
            state.SetCurrentSignal(signal.id);
            Assert.AreEqual(day, state.CurrentDay);
            state.AcceptResponse(signal,signal.responses.Single(r=>r.id=="silence"));
            state.AdvanceDay();
            Assert.AreEqual(day+1,state.CurrentDay);
            Assert.AreEqual(100,state.Battery);
            Assert.IsFalse(radio.GetAvailableSignals().Contains(all[1-first]));
        }

        [Test]
        public void ComicAndAnswerData()
        {
            foreach(var end in data.GetAllEndings())
            {
                Assert.AreEqual(3,end.captions.Length);
                Assert.IsNotEmpty(end.comicSheet);
                Assert.That(end.comicRow,Is.InRange(0,2));
            }
            foreach(var signal in data.GetAllSignals())
            {
                Assert.AreEqual(3,signal.responses.Count);
                Assert.AreEqual("silence",signal.responses[2].id);
                Assert.AreEqual(0,signal.responses[2].batteryCost);
            }
        }

        [Test]
        public void OffAirSchedule()
        {
            var state = new GameState();
            var radio = new SignalManager(data, state);
            var frequencies = new HashSet<int>();
            var tracks = new HashSet<string>();
            for (int day = 1; day <= GameState.LastDay; day++)
            {
                var clip = HiddenBroadcast.Today(state);
                Assert.IsTrue(frequencies.Add(clip.Tenths));
                Assert.IsTrue(tracks.Add(clip.Clip));
                Assert.That(clip.Tenths, Is.InRange(875,1080));
                Assert.IsNull(radio.FindSignal(clip.Tenths / 10f));
                Assert.AreSame(clip, HiddenBroadcast.Find(state, clip.Tenths));
                Assert.IsNull(HiddenBroadcast.Find(state, clip.Tenths+1));
                Assert.IsTrue(clip.Complete(state));
                Assert.IsFalse(clip.Complete(state));
                Assert.AreEqual(day, state.CurrentDay);
                Assert.AreEqual(100, state.Battery);
                if (day < GameState.LastDay) state.AdvanceDay();
                Assert.IsFalse(clip.Complete(state));
            }
            Assert.IsTrue(state.HasFlag("route_loop"));
            Assert.IsTrue(state.HasFlag("route_party"));
            Assert.IsTrue(state.HasFlag("route_relay"));
            state.Reset();
            Assert.AreEqual(0,HiddenBroadcast.Today(state).Count(state));
        }

        [TestCase("135", "party")]
        [TestCase("159", "party")]
        [TestCase("247", "relay")]
        [TestCase("680", "loop")]
        [TestCase("13", "home")]
        [TestCase("123457", "relay")]
        public void SecretRoute(string days, string expected)
        {
            var state = new GameState();
            var evaluator = new EndingEvaluator(data);
            for (int i=1;i<=10;i++)
            {
                if (days.Contains((i%10).ToString())) HiddenBroadcast.Today(state).Complete(state);
                var resumed = new GameState();
                resumed.LoadFrom(state.ToSaveData());
                state = resumed;
                var signal = new SignalManager(data,state).GetAvailableSignals()[0];
                state.SetCurrentSignal(signal.id);
                if (i<10)
                {
                    Assert.IsNull(evaluator.ChooseSecret(state,expected));
                    state.AcceptResponse(signal,signal.responses.Single(r=>r.id=="silence"));
                    Assert.IsNull(evaluator.Evaluate(state));
                    state.AdvanceDay();
                }
            }
            Assert.IsNull(evaluator.ChooseSecret(state,"unknown"));
            if (expected=="home") Assert.IsNull(evaluator.ChooseSecret(state,"party"));
            else Assert.AreEqual(expected,evaluator.ChooseSecret(state,expected)?.id);
            if (days=="123457") Assert.AreEqual("party",evaluator.ChooseSecret(state,"party")?.id);
            var last = data.GetSignalById(state.CurrentSignalId);
            state.AcceptResponse(last,last.responses.Single(r=>r.id=="silence"));
            Assert.AreEqual("home",evaluator.Evaluate(state)?.id);
            state.SetValue(GameParameter.Battery,0);
            Assert.AreEqual("blackout", evaluator.Evaluate(state)?.id);
        }

        [Test]
        public void LegacyUnlocks()
        {
            var state = new GameState();
            for(int day=1;day<=10;day++)
            {
                state.AddFlag(HiddenBroadcast.Today(state).Flag);
                if (day<10) state.AdvanceDay();
            }
            state.AddFlag("route_loop");
            HiddenBroadcast.RestoreUnlocks(state);
            var eval = new EndingEvaluator(data);
            Assert.AreEqual(3,eval.Unlocked(state).Count());
            Assert.IsNull(eval.ChooseSecret(state,"relay"));
            state.SetCurrentSignal(new SignalManager(data,state).GetAvailableSignals()[0].id);
            foreach (var id in new[]{"relay","party","loop"})
                Assert.AreEqual(id,eval.ChooseSecret(state,id)?.id);
            state.AddFlag("tower");
            state.AddFlag("dawn");
            Assert.AreEqual("evac",eval.Evaluate(state)?.id);
        }
    }
}
