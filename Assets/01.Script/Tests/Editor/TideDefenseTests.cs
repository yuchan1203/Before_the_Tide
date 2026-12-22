using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Defense;
using BeforeTheTide.Economy;
using NUnit.Framework;

namespace BeforeTheTide.Tests
{
    public class TideDefenseTests
    {
        private GameDesignDatabase _db;
        private GameState _state;
        private SandEconomy _eco;
        private TideDefense _game;

        [SetUp]
        public void SetUp()
        {
            _db = GameDesignDatabase.CreateDefault();
            _state = new GameState();
            _eco = new SandEconomy(_db, _state);
            _game = new TideDefense(_db, _state, _eco);
        }

        private void RunUntil(System.Func<bool> done, double maxSec = 200.0)
        {
            for (double t = 0.0; t < maxSec && !done(); t += 0.05) _game.Tick(0.05f);
            Assert.IsTrue(done(), "condition was never reached");
        }

        [Test]
        public void PressDigsSand()
        {
            _game.StartStage();
            _game.Press();
            Assert.AreEqual(_db.Balance.BaseClickSand, _state.Sand, 1e-9);
        }

        [Test]
        public void HiringSpendsSandAndRaisesEachRate()
        {
            _state.Sand = 1000.0;
            double gather = _eco.GatherPerSec, build = _eco.BuildPerSec, hard = _eco.Hardness;
            Assert.IsTrue(_eco.TryHire("gather_0", 1));
            Assert.IsTrue(_eco.TryHire("build_0", 1));
            Assert.IsTrue(_eco.TryHire("water_0", 1));
            Assert.Less(_state.Sand, 1000.0);
            Assert.Greater(_eco.GatherPerSec, gather);
            Assert.Greater(_eco.BuildPerSec, build);
            Assert.Greater(_eco.Hardness, hard);
        }

        [Test]
        public void HiringWithoutSandChangesNothing()
        {
            Assert.IsFalse(_eco.TryHire("gather_0", 1));
            Assert.AreEqual(0, _state.GetWorkerCount("gather_0"));
            Assert.AreEqual(0.0, _state.Sand);
        }

        [Test]
        public void OnlyTheNewestTwoLooksAreForHire()
        {
            _state.Stage = 5;
            Assert.IsFalse(_eco.IsHireable(_db.GetWorker("gather_0")));
            Assert.IsTrue(_eco.IsHireable(_db.GetWorker("gather_1")));
            Assert.IsTrue(_eco.IsHireable(_db.GetWorker("gather_2")));
            Assert.IsFalse(_eco.IsHireable(_db.GetWorker("gather_3")));
        }

        [Test]
        public void MaxAffordableIsExactlyWhatSandBuys()
        {
            var w = _db.GetWorker("gather_0");
            _state.Sand = 1234.0;
            int n = _eco.GetMaxAffordable(w);
            Assert.LessOrEqual(_eco.GetHireCost(w, n), _state.Sand);
            Assert.Greater(_eco.GetHireCost(w, n + 1), _state.Sand);
        }

        [Test]
        public void TenthWorkerDoublesThatWorker()
        {
            var w = _db.GetWorker("gather_0");
            Assert.AreEqual(9.0 * w.Output, _eco.GetWorkerOutput(w, 9), 1e-9);
            Assert.AreEqual(20.0 * w.Output, _eco.GetWorkerOutput(w, 10), 1e-9);
        }

        [Test]
        public void WallPowerIsHeightTimesHardness()
        {
            _state.AddWorkers("water_0", 10);
            _eco.Recalculate();
            _state.WallHeight = 50.0;
            Assert.AreEqual(50.0 * _eco.Hardness, _game.WallPower, 1e-9);
        }

        [Test]
        public void StrongWallHoldsAndPays()
        {
            WaveResult held = default;
            _game.OnHeld += r => held = r;
            _state.WallHeight = 1000.0;
            _game.StartStage();
            RunUntil(() => _game.Wave == 2);
            Assert.AreEqual(1, held.Wave);
            Assert.Greater(held.Reward, 0.0);
            Assert.IsFalse(held.Braced);
        }

        [Test]
        public void BreachKeepsWorkersStageAndPartOfTheWall()
        {
            _state.Stage = 3;
            _state.WallHeight = 100.0;
            _state.AddWorkers("gather_0", 7);
            _eco.Recalculate();
            _game.StartStage();
            RunUntil(() => _game.Phase == TidePhase.Breach);
            Assert.AreEqual(3, _state.Stage);
            Assert.AreEqual(1, _game.Wave);
            Assert.AreEqual(7, _state.GetWorkerCount("gather_0"));
            Assert.Greater(_state.WallHeight, 40.0);
            RunUntil(() => _game.Phase == TidePhase.Calm);
        }

        [Test]
        public void TappingSavesAWallThatWouldFall()
        {
            _game.StartStage();
            RunUntil(() => _game.Phase == TidePhase.Surge);
            _state.WallHeight = _game.WavePower * 0.75;
            for (int i = 0; i < 400 && _game.Phase == TidePhase.Surge; i++)
            {
                if (i % 3 == 0) _game.Press();
                _game.Tick(0.05f);
            }
            Assert.AreEqual(TidePhase.Calm, _game.Phase);
            Assert.AreEqual(2, _game.Wave);
        }

        [Test]
        public void WallAsStrongAsTheWaveHoldsWithoutTapping()
        {
            _game.StartStage();
            RunUntil(() => _game.Phase == TidePhase.Surge);
            _state.WallHeight = _game.WavePower;
            RunUntil(() => _game.Phase != TidePhase.Surge);
            Assert.AreEqual(TidePhase.Calm, _game.Phase);
        }

        [Test]
        public void ClearingTheLastWaveWaitsForThePlayerThenMovesOn()
        {
            _state.WallHeight = 1e6;
            _game.StartStage();
            RunUntil(() => _game.Phase == TidePhase.Cleared);
            Assert.AreEqual(1, _state.Stage);
            _game.ContinueToNextStage();
            Assert.AreEqual(2, _state.Stage);
            Assert.AreEqual(TidePhase.Calm, _game.Phase);
        }

        [Test]
        public void UpgradesNeedTheirParentAndCostSand()
        {
            _state.Sand = 1e6;
            Assert.AreEqual(NodeState.Hidden, _eco.GetNodeState(_db.GetUpgrade("hold_dig"), out _));
            Assert.IsFalse(_eco.TryUpgrade("hold_dig"));
            Assert.IsTrue(_eco.TryUpgrade("strong_hands"));
            Assert.AreEqual(2.0 * _db.Balance.BaseClickSand, _eco.ClickSand, 1e-9);
            Assert.IsTrue(_eco.TryUpgrade("hold_dig"));
            Assert.AreEqual(NodeState.Completed, _eco.GetNodeState(_db.GetUpgrade("hold_dig"), out _));
        }

        [Test]
        public void EveryUpgradeHasAParentThatExists()
        {
            foreach (var u in _db.Upgrades)
                if (u.Id != DefaultDesign.RootUpgradeId) Assert.IsNotNull(_db.GetUpgrade(u.RequiresUpgradeId), u.Id);
        }

        [Test]
        public void FeverDoublesWorkUntilItEnds()
        {
            _state.SetUpgradeLevel("fever", 1);
            _state.AddWorkers("gather_0", 5);
            _eco.Recalculate();
            _game.StartStage();
            double before = _eco.GatherPerSec;
            for (double c = 0.0; c < 100.0; c += _db.Balance.FeverPerClick) _game.Press();
            Assert.IsTrue(_game.IsFever);
            Assert.AreEqual(before * _db.Balance.FeverMult, _eco.GatherPerSec, 1e-9);
            RunUntil(() => !_game.IsFever);
            Assert.AreEqual(before, _eco.GatherPerSec, 1e-9);
        }

        [Test]
        public void SaveRoundTripKeepsEverything()
        {
            _state.Stage = 4;
            _state.Sand = 12345.5;
            _state.WallHeight = 77.0;
            _state.AddWorkers("build_1", 3);
            _state.SetUpgradeLevel("strong_hands", 2);
            var json = UnityEngine.JsonUtility.ToJson(_state.ToSaveData());
            var copy = new GameState();
            copy.LoadFromSaveData(UnityEngine.JsonUtility.FromJson<SaveData>(json));
            Assert.AreEqual(4, copy.Stage);
            Assert.AreEqual(12345.5, copy.Sand, 1e-6);
            Assert.AreEqual(77.0, copy.WallHeight, 1e-6);
            Assert.AreEqual(3, copy.GetWorkerCount("build_1"));
            Assert.AreEqual(2, copy.GetUpgradeLevel("strong_hands"));
        }

        [TestCase(0.0, "0")]
        [TestCase(9999.0, "9,999")]
        [TestCase(12345.0, "1.23만")]
        [TestCase(4560000000.0, "45.6억")]
        [TestCase(1.59e12, "1.59조")]
        public void NumbersUseKoreanUnits(double value, string expected) => Assert.AreEqual(expected, NumberFormat.Format(value));

        // busy, ordinary, slow and nearly idle players all have to reach the end in jam-sized time
        [TestCase(6.0, 7.0, 30.0)]
        [TestCase(3.0, 4.0, 30.0)]
        [TestCase(1.0, 1.5, 36.0)]
        [TestCase(0.3, 0.0, 45.0)]
        public void EveryKindOfPlayerFinishesTenStages(double clicks, double taps, double maxMinutes)
        {
            var bot = new PlaytestBot { ClicksPerSec = clicks, TapsPerSec = taps };
            Assert.IsTrue(bot.Play(_db, maxMinutes * 60.0), bot.Log.ToString());
            Assert.Greater(bot.Breaches, 0, "a game nobody can lose is not tense");
            foreach (int n in bot.BreachesByStage) Assert.LessOrEqual(n, 10, bot.Log.ToString());
            Assert.Greater(bot.ClearedAtSec[10], 12 * 60);
        }

        [Test]
        public void AnOrdinaryPlayerMeetsEveryWorkerSoonAfterItArrives()
        {
            var bot = new PlaytestBot { ClicksPerSec = 3.0, TapsPerSec = 4.0 };
            Assert.IsTrue(bot.Play(_db, 3600.0));
            foreach (var w in _db.Workers)
            {
                Assert.IsTrue(bot.WaitedForWorker.TryGetValue(w.Id, out double sec), w.DisplayName + " was never hired");
                Assert.Less(sec, 130.0, w.DisplayName);
            }
        }
    }
}
