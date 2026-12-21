using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using BeforeTheTide.Water;
using NUnit.Framework;
using UnityEngine;

namespace BeforeTheTide.Tests
{
    public class FloodSolverTests
    {
        private BalanceData _balance;
        private BeachGrid _grid;
        private FloodSolver _solver;

        [SetUp]
        public void SetUp()
        {
            _balance = new BalanceData();
            _grid = new BeachGrid(_balance);
            _grid.ResetGrid(0); // Beach A: 8x8 active
            _solver = new FloodSolver(_grid.CellCount);
        }

        [Test]
        public void HighSeawallBlocksWave()
        {
            int yWall = 2;
            for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
            {
                int idx = _grid.Index(x, yWall);
                _grid.Cells[idx].StructureId = "seawall";
                _grid.Cells[idx].StructureLevel = 2;
                _grid.Cells[idx].StructureHeightCm = 50f;
            }

            _solver.Solve(_grid, 0f, 30f, 5000f, true);

            // Nothing behind y=2 should be flooded
            for (int y = yWall; y <= _grid.ActiveMaxY; y++)
            {
                for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
                {
                    Assert.IsFalse(_solver.IsFlooded[_grid.Index(x, y)], $"Cell ({x},{y}) behind seawall should stay dry");
                }
            }
        }

        [Test]
        public void TrenchAbsorbsVolumeAndProtectsBehind()
        {
            // Flat beach slope: make rows 0..3 easy to compare
            for (int y = 0; y <= _grid.ActiveMaxY; y++)
            {
                for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
                {
                    _grid.Cells[_grid.Index(x, y)].BaseGroundCm = 0f;
                }
            }
            // Trench row at y=1 (-20cm deep) across active width (8 cells * 20 = 160 capacity)
            for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
            {
                int idx = _grid.Index(x, 1);
                _grid.Cells[idx].StructureId = "trench";
                _grid.Cells[idx].StructureLevel = 1;
                _grid.Cells[idx].StructureHeightCm = -20f;
            }

            // Wave volume 120 is absorbed by the trenches before rising onto y=2
            _solver.Solve(_grid, 0f, 30f, 120f, true);

            Assert.IsTrue(_solver.StoppedByVolume);
            for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
            {
                Assert.IsFalse(_solver.IsFlooded[_grid.Index(x, 2)], $"Cell ({x},2) behind trench should stay dry");
            }
        }

        [Test]
        public void ZeroVolumeFloodsNothing()
        {
            _solver.Solve(_grid, 0f, 50f, 0f, true);
            Assert.AreEqual(0, _solver.FloodedCount);
        }

        [Test]
        public void PartialVolumeStopsAtExactFormulaLevel()
        {
            // Flat grid at ground = 0
            for (int y = 0; y <= _grid.ActiveMaxY; y++)
                for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
                    _grid.Cells[_grid.Index(x, y)].BaseGroundCm = 0f;

            // Block row y=1 so only row y=0 (8 cells) can flood
            for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
            {
                int idx = _grid.Index(x, 1);
                _grid.Cells[idx].StructureId = "seawall";
                _grid.Cells[idx].StructureLevel = 2;
                _grid.Cells[idx].StructureHeightCm = 50f;
            }

            float vol = 80f; // 8 cells -> expected level = 10cm
            _solver.Solve(_grid, 0f, 25f, vol, true);

            Assert.AreEqual(8, _solver.FloodedCount);
            Assert.AreEqual(10f, _solver.FinalLevelCm, 0.01f);
        }

        [Test]
        public void WaterDistanceCostFormulaMatchesSpec()
        {
            var db = new GameDesignDatabase(_balance, null, null, null, null, null, null);
            double cost = db.CalculateWaterDistanceCost(10.0, 5);
            // 10 * (1 + 0.04 * 5) = 12
            Assert.AreEqual(12.0, cost, 0.0001);
        }

        [Test]
        public void SettlementFormulaMatchesSpec()
        {
            var db = new GameDesignDatabase(_balance, null, null, null, null, null, null);
            // S = 60*38 + 0.2*640 + 50*3 = 2280 + 128 + 150 = 2558
            double score = db.CalculateSettlementScore(38.0, 640.0, 3);
            Assert.AreEqual(2558.0, score, 0.0001);
            // floor(sqrt(2558) * 1.0) = 50
            Assert.AreEqual(50, db.CalculateSeaGlass(score, 0));
            // floor(sqrt(2558) * 1.2) = floor(60.69) = 60
            Assert.AreEqual(60, db.CalculateSeaGlass(score, 2));
        }

        [Test]
        public void FeverSystemActivatesAndExpiresCorrectly()
        {
            var fever = new BeforeTheTide.Economy.FeverSystem();
            fever.Configure(100f, 10f, 2.0f);
            bool started = false;
            fever.OnFeverStarted += () => started = true;

            fever.AddCharge(60f);
            Assert.IsFalse(fever.IsActive);
            Assert.AreEqual(1.0f, fever.CurrentMultiplier, 0.001f);

            fever.AddCharge(50f);
            Assert.IsTrue(started);
            Assert.IsTrue(fever.IsActive);
            Assert.AreEqual(2.0f, fever.CurrentMultiplier, 0.001f);

            fever.Tick(11f);
            Assert.IsFalse(fever.IsActive);
            Assert.AreEqual(1.0f, fever.CurrentMultiplier, 0.001f);
        }

        [Test]
        public void PierAndLighthouseReduceWaveDamage()
        {
            var db = new GameDesignDatabase(_balance, null, null, null, null, null, null);
            var dmg = new DamageSystem(db, _grid);

            int pierIdx = _grid.Index(20, 2);
            _grid.Cells[pierIdx].StructureId = "pier";
            Assert.AreEqual(0.65f, dmg.GetProtectionMultiplier(20, 4), 0.001f);

            int lhIdx = _grid.Index(20, 5);
            _grid.Cells[lhIdx].StructureId = "lighthouse";
            Assert.AreEqual(0.65f * 0.60f, dmg.GetProtectionMultiplier(20, 4), 0.001f);
        }
    }
}
