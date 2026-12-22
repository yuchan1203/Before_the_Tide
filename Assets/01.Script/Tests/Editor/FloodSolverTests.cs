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

        [Test]
        public void Stage1To10MapsToFiveBeachTiers()
        {
            var db = new GameDesignDatabase(_balance, null, null, null, null, null, null);
            Assert.AreEqual(0, db.GetBeachTierForStage(1));
            Assert.AreEqual(0, db.GetBeachTierForStage(2));
            Assert.AreEqual(1, db.GetBeachTierForStage(3));
            Assert.AreEqual(1, db.GetBeachTierForStage(4));
            Assert.AreEqual(2, db.GetBeachTierForStage(5));
            Assert.AreEqual(2, db.GetBeachTierForStage(6));
            Assert.AreEqual(3, db.GetBeachTierForStage(7));
            Assert.AreEqual(3, db.GetBeachTierForStage(8));
            Assert.AreEqual(4, db.GetBeachTierForStage(9));
            Assert.AreEqual(4, db.GetBeachTierForStage(10));

            Assert.AreEqual(8, db.GetActiveWidthForStage(1));
            Assert.AreEqual(14, db.GetActiveWidthForStage(3));
            Assert.AreEqual(22, db.GetActiveWidthForStage(5));
            Assert.AreEqual(30, db.GetActiveWidthForStage(7));
            Assert.AreEqual(40, db.GetActiveWidthForStage(10));
        }

        [Test]
        public void Stage1UndefendedFinalWaveThreatensCoreCastle()
        {
            var db = new GameDesignDatabase(_balance, null, null, null, null, null, null);
            var dmg = new DamageSystem(db, _grid);
            int coreIdx = _grid.Index(_balance.CoreCastleX, _balance.CoreCastleY);
            _grid.Cells[coreIdx].StructureId = "mound";
            _grid.Cells[coreIdx].StructureLevel = 1;
            _grid.Cells[coreIdx].StructureHeightCm = 12f;
            _grid.Cells[coreIdx].MaxHp = _balance.CoreCastleBaseHp;
            _grid.Cells[coreIdx].Hp = _balance.CoreCastleBaseHp;
            _grid.Cells[coreIdx].IsCoreCastle = true;

            float h = db.CalculateWaveHeightCm(1, false, true, false);
            float v = db.CalculateWaveVolume(1, 1f, false, true, false);
            _solver.Solve(_grid, _balance.HighTideCm, h, v, true);
            dmg.ApplyWaveImpact(_solver);

            Assert.IsTrue(_solver.IsFlooded[coreIdx], "Stage 1 final high tide should reach undefended core castle");
            Assert.Less(_grid.Cells[coreIdx].Hp, _balance.CoreCastleBaseHp, "Core castle should take damage when undefended");
        }

        [Test]
        public void SkillTreeProgressiveVisibilityStates()
        {
            var upgrades = new System.Collections.Generic.List<UpgradeData>
            {
                new UpgradeData { Id = "root", BaseCost = 3, MaxLevel = 1, RequiresUpgradeId = "" },
                new UpgradeData { Id = "child", BaseCost = 5, MaxLevel = 1, RequiresUpgradeId = "root" }
            };
            var db = new GameDesignDatabase(_balance, null, null, null, upgrades, null, null);
            var state = new BeforeTheTide.Core.GameState { SeaGlass = 10 };
            var shop = new BeforeTheTide.Prestige.UpgradeShopSystem(db, state);

            Assert.AreEqual(BeforeTheTide.Prestige.SkillNodeState.Purchasable, shop.GetNodeState(upgrades[0], out _, out _));
            Assert.AreEqual(BeforeTheTide.Prestige.SkillNodeState.Hidden, shop.GetNodeState(upgrades[1], out _, out _));

            Assert.IsTrue(shop.TryBuy("root"));
            Assert.AreEqual(BeforeTheTide.Prestige.SkillNodeState.Completed, shop.GetNodeState(upgrades[0], out _, out _));
            Assert.AreEqual(BeforeTheTide.Prestige.SkillNodeState.Purchasable, shop.GetNodeState(upgrades[1], out _, out _));
        }

        [Test]
        public void Q4ControlsAreLockedUntilSkillTreeUnlocked()
        {
            var state = new BeforeTheTide.Core.GameState();
            Assert.IsFalse(state.CanUseHoldDig);
            Assert.IsFalse(state.CanUseDragBuild);
            Assert.IsFalse(state.CanUseSweepPickup);
            Assert.IsFalse(state.IsRapidTampUnlocked);
            Assert.IsFalse(state.IsWaveBreakerUnlocked);

            state.SetUpgradeLevel("unlock_hold_dig", 1);
            state.SetUpgradeLevel("unlock_drag_build", 1);
            state.SetUpgradeLevel("unlock_sweep", 1);
            Assert.IsTrue(state.CanUseHoldDig);
            Assert.IsTrue(state.CanUseDragBuild);
            Assert.IsTrue(state.CanUseSweepPickup);
        }

        [Test]
        public void StarterKitUnlocksCoreActions()
        {
            var balance = new BalanceData();
            var state = new BeforeTheTide.Core.GameState();
            int notifyCount = 0;
            state.OnChanged += () => notifyCount++;

            state.EnsureStarterUpgrades(balance.StarterUpgradeIds);

            Assert.AreEqual(1, notifyCount);
            Assert.IsTrue(state.IsWaterUnlocked);
            Assert.IsTrue(state.CanUseHoldDig);
            Assert.IsTrue(state.CanUseDragBuild);
            Assert.AreEqual(1, state.GetUpgradeLevel("unlock_trench"));

            Assert.IsFalse(state.CanUseSweepPickup);
            Assert.IsFalse(state.IsRapidTampUnlocked);
            Assert.IsFalse(state.AreHelpersUnlocked);

            state.EnsureStarterUpgrades(balance.StarterUpgradeIds);
            Assert.AreEqual(1, notifyCount);
            Assert.AreEqual(1, state.GetUpgradeLevel("unlock_trench"));
            Assert.AreEqual(1, state.GetUpgradeLevel("strong_hands"));
        }

        [Test]
        public void TrenchCanBeFilledByStandingStructure()
        {
            var buildings = new System.Collections.Generic.List<BuildingData>
            {
                new BuildingData
                {
                    Id = "trench",
                    DisplayName = "도랑",
                    HeightPerLevelCm = -20f,
                    BaseMaxLevel = 2,
                    DigSandReward = 8.0,
                    UnlockUpgradeId = "unlock_trench"
                },
                new BuildingData
                {
                    Id = "wall",
                    DisplayName = "성벽",
                    HeightPerLevelCm = 20f,
                    BaseSandCost = 5.0,
                    BaseWaterCost = 2.0,
                    HpPerLevel = 25f,
                    BaseMaxLevel = 1,
                    UnlockUpgradeId = "unlock_water_wall"
                }
            };
            var db = new GameDesignDatabase(_balance, buildings, null, null, null, null, null);
            var state = new BeforeTheTide.Core.GameState();
            state.EnsureStarterUpgrades(_balance.StarterUpgradeIds);
            var run = new BeforeTheTide.Core.RunState();
            var wallet = new BeforeTheTide.Economy.Wallet();
            wallet.ResetForRun(50.0, 50.0, 0.0);
            var build = new BeforeTheTide.Build.BuildSystem(db, state, run, _grid, wallet, null);

            int x = _balance.CoreCastleX;
            int y = 3;
            int idx = _grid.Index(x, y);
            _grid.Cells[idx].StructureId = "trench";
            _grid.Cells[idx].StructureLevel = 1;
            _grid.Cells[idx].StructureHeightCm = -20f;
            _grid.Cells[idx].WaterDepthCm = 0.5f;
            _grid.Cells[idx].DisplayWaterDepthCm = 0.5f;

            Assert.IsTrue(build.CanPlace("wall", x, y, out _, out _));
            Assert.IsTrue(build.TryBuild("wall", x, y, false));
            Assert.AreEqual("wall", _grid.Cells[idx].StructureId);
            Assert.AreEqual(0f, _grid.Cells[idx].WaterDepthCm, 0.001f);
            Assert.AreEqual(0f, _grid.Cells[idx].DisplayWaterDepthCm, 0.001f);
        }

        [Test]
        public void RepeatedDiggingTurnsCellIntoTrench()
        {
            var db = new GameDesignDatabase(_balance, null, null, null, null, null, null);
            var state = new BeforeTheTide.Core.GameState();
            var run = new BeforeTheTide.Core.RunState();
            var wallet = new BeforeTheTide.Economy.Wallet();
            var harvester = new BeforeTheTide.Economy.ClickHarvester(db, state, run, wallet, _grid);

            int x = _balance.CoreCastleX;
            int y = 3;
            Assert.Less(harvester.RecordDigAndCheckTrench(x, y, 4), 4);
            Assert.Less(harvester.RecordDigAndCheckTrench(x, y, 4), 4);
            Assert.Less(harvester.RecordDigAndCheckTrench(x, y, 4), 4);
            Assert.AreEqual(4, harvester.RecordDigAndCheckTrench(x, y, 4));

            // Shoreline water source cell (y == 0) never counts toward trench
            Assert.AreEqual(0, harvester.RecordDigAndCheckTrench(x, 0, 4));

            // Standing structure cell never counts toward trench
            int structIdx = _grid.Index(x, 4);
            _grid.Cells[structIdx].StructureId = "wall";
            _grid.Cells[structIdx].StructureLevel = 1;
            _grid.Cells[structIdx].StructureHeightCm = 20f;
            Assert.AreEqual(0, harvester.RecordDigAndCheckTrench(x, 4, 4));
        }

        [Test]
        public void WeakSpotPicksLowestOvertoppedStructure()
        {
            for (int y = 0; y <= _grid.ActiveMaxY; y++)
                for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
                    _grid.Cells[_grid.Index(x, y)].BaseGroundCm = 0f;

            int lowIdx = _grid.Index(_grid.ActiveMinX, 1);
            _grid.Cells[lowIdx].StructureId = "mound";
            _grid.Cells[lowIdx].StructureLevel = 1;
            _grid.Cells[lowIdx].StructureHeightCm = 15f;

            int highIdx = _grid.Index(_grid.ActiveMinX + 1, 1);
            _grid.Cells[highIdx].StructureId = "seawall";
            _grid.Cells[highIdx].StructureLevel = 1;
            _grid.Cells[highIdx].StructureHeightCm = 30f;

            _solver.Solve(_grid, 0f, 25f, 5000f, true);

            Assert.AreEqual(lowIdx, WaveDirector.FindWeakSpotCell(_grid, _solver));
        }

        [Test]
        public void EbbHealRecoversStandingStructuresAndClearsWater()
        {
            var db = new GameDesignDatabase(_balance, null, null, null, null, null, null);
            int idx = _grid.Index(_balance.CoreCastleX, 3);
            _grid.Cells[idx].StructureId = "wall";
            _grid.Cells[idx].StructureLevel = 1;
            _grid.Cells[idx].StructureHeightCm = 20f;
            _grid.Cells[idx].MaxHp = 100f;
            _grid.Cells[idx].Hp = 20f;
            _grid.Cells[idx].WaterDepthCm = 15f;
            _grid.Cells[idx].DisplayWaterDepthCm = 15f;

            int healed = BeforeTheTide.Core.RunSetupService.ApplyEbbRecovery(_grid, db, 0.30f, 1f, 32f);

            Assert.AreEqual(1, healed);
            Assert.AreEqual(50f, _grid.Cells[idx].Hp, 0.01f);
            Assert.AreEqual(0f, _grid.Cells[idx].WaterDepthCm, 0.001f);
            Assert.AreEqual(0f, _grid.Cells[idx].DisplayWaterDepthCm, 0.001f);
        }

        [Test]
        public void MidWaveWallBlocksUnreachedCells()
        {
            for (int y = 0; y <= _grid.ActiveMaxY; y++)
                for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
                    _grid.Cells[_grid.Index(x, y)].BaseGroundCm = 0f;

            int backIdx = _grid.Index(_grid.ActiveMinX, 4);
            _solver.Solve(_grid, 0f, 30f, 5000f, true);
            Assert.IsTrue(_solver.IsFlooded[backIdx], "Back cell should flood before mid-wave wall is placed");

            for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
            {
                int wIdx = _grid.Index(x, 2);
                _grid.Cells[wIdx].StructureId = "seawall";
                _grid.Cells[wIdx].StructureLevel = 2;
                _grid.Cells[wIdx].StructureHeightCm = 50f;
            }

            _solver.Solve(_grid, 0f, 30f, 5000f, true);
            Assert.IsFalse(_solver.IsFlooded[backIdx], "Back cell should stay dry after mid-wave seawall is built");
        }

        [Test]
        public void ScaledDamageRespectsRevealedMaskAndKeepsSandbag()
        {
            var buildings = new System.Collections.Generic.List<BuildingData>
            {
                new BuildingData { Id = "sandbag", HeightPerLevelCm = 15f, HpPerLevel = 100f, IsOneWaveTemporary = true },
                new BuildingData { Id = "wall", HeightPerLevelCm = 15f, HpPerLevel = 100f, IsOneWaveTemporary = false }
            };
            var db = new GameDesignDatabase(_balance, buildings, null, null, null, null, null);
            var dmg = new DamageSystem(db, _grid);

            for (int y = 0; y <= _grid.ActiveMaxY; y++)
                for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
                    _grid.Cells[_grid.Index(x, y)].BaseGroundCm = 0f;

            int bagIdx = _grid.Index(_grid.ActiveMinX, 1);
            _grid.Cells[bagIdx].StructureId = "sandbag";
            _grid.Cells[bagIdx].StructureLevel = 1;
            _grid.Cells[bagIdx].StructureHeightCm = 15f;
            _grid.Cells[bagIdx].MaxHp = 100f;
            _grid.Cells[bagIdx].Hp = 100f;

            int wallIdx = _grid.Index(_grid.ActiveMinX, 4);
            _grid.Cells[wallIdx].StructureId = "wall";
            _grid.Cells[wallIdx].StructureLevel = 1;
            _grid.Cells[wallIdx].StructureHeightCm = 15f;
            _grid.Cells[wallIdx].MaxHp = 100f;
            _grid.Cells[wallIdx].Hp = 100f;

            _solver.Solve(_grid, 0f, 25f, 5000f, true);

            var revealed = new bool[_grid.CellCount];
            revealed[bagIdx] = true;

            dmg.ApplyWaveImpactScaled(_solver, 0.25f, revealed, false);
            Assert.AreEqual(100f, _grid.Cells[wallIdx].Hp, 0.001f, "Unrevealed cell should take 0 damage");
            Assert.Less(_grid.Cells[bagIdx].Hp, 100f, "Revealed sandbag should take scaled damage");
            Assert.IsTrue(_grid.Cells[bagIdx].HasStructure, "Sandbag should stay standing during surge");

            dmg.ApplyWaveImpactScaled(_solver, 0f, revealed, true);
            Assert.IsFalse(_grid.Cells[bagIdx].HasStructure, "Sandbag should collapse at end of wave");
        }

        [Test]
        public void WaterDepthBlocksBuildingButAllowsDrain()
        {
            var buildings = new System.Collections.Generic.List<BuildingData>
            {
                new BuildingData { Id = "wall", HeightPerLevelCm = 20f, BaseSandCost = 5, BaseWaterCost = 2, HpPerLevel = 25f, UnlockUpgradeId = "unlock_water_wall" },
                new BuildingData { Id = "drain", HeightPerLevelCm = -30f, BaseShellCost = 10, IsDrain = true, UnlockUpgradeId = "unlock_drain" }
            };
            var db = new GameDesignDatabase(_balance, buildings, null, null, null, null, null);
            var state = new BeforeTheTide.Core.GameState();
            state.EnsureStarterUpgrades(_balance.StarterUpgradeIds);
            state.SetUpgradeLevel("unlock_drain", 1);
            var run = new BeforeTheTide.Core.RunState();
            var wallet = new BeforeTheTide.Economy.Wallet();
            var build = new BeforeTheTide.Build.BuildSystem(db, state, run, _grid, wallet, null);

            int x = _balance.CoreCastleX;
            int y = 3;
            int idx = _grid.Index(x, y);
            _grid.Cells[idx].DisplayWaterDepthCm = 5f;

            Assert.IsFalse(build.CanPlace("wall", x, y, out _, out _));
            Assert.IsTrue(build.CanPlace("drain", x, y, out _, out _));
        }

        [Test]
        public void FindNearMissCellDetectsTightHeightMargin()
        {
            for (int y = 0; y <= _grid.ActiveMaxY; y++)
                for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
                    _grid.Cells[_grid.Index(x, y)].BaseGroundCm = 0f;

            for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
            {
                int idx = _grid.Index(x, 1);
                _grid.Cells[idx].StructureId = "seawall";
                _grid.Cells[idx].StructureLevel = 1;
                _grid.Cells[idx].StructureHeightCm = 22f;
            }

            _solver.Solve(_grid, 0f, 20f, 5000f, true);
            int nearIdx = BeforeTheTide.Core.GameFeedbackCoordinator.FindNearMissCell(_grid, _solver, 3f);
            Assert.GreaterOrEqual(nearIdx, 0, "Seawall 2cm above wave level should register as near-miss");

            for (int x = _grid.ActiveMinX; x <= _grid.ActiveMaxX; x++)
                _grid.Cells[_grid.Index(x, 1)].StructureHeightCm = 30f;

            _solver.Solve(_grid, 0f, 20f, 5000f, true);
            Assert.AreEqual(-1, BeforeTheTide.Core.GameFeedbackCoordinator.FindNearMissCell(_grid, _solver, 3f));
        }

        [Test]
        public void CoreCastleCollapseRetriesCurrentStageAndAwardsSurvivalGlass()
        {
            var db = new GameDesignDatabase(_balance, null, null, null, null, null, null);
            var state = new BeforeTheTide.Core.GameState { CurrentStage = 3, HighestUnlockedStage = 3 };
            var run = new BeforeTheTide.Core.RunState();
            var wallet = new BeforeTheTide.Economy.Wallet();
            var appealGo = new GameObject("AppealTest");
            var appeal = appealGo.AddComponent<BeforeTheTide.Economy.AppealSystem>();
            appeal.Initialize(db, state, run, _grid, wallet);

            var dmg = new DamageSystem(db, _grid);
            int coreIdx = _grid.Index(_balance.CoreCastleX, _balance.CoreCastleY);
            _grid.Cells[coreIdx].StructureId = "mound";
            _grid.Cells[coreIdx].StructureLevel = 1;
            _grid.Cells[coreIdx].StructureHeightCm = 12f;
            _grid.Cells[coreIdx].MaxHp = 10f;
            _grid.Cells[coreIdx].Hp = 10f;
            _grid.Cells[coreIdx].IsCoreCastle = true;

            bool defeatFired = false;
            dmg.OnCoreCastleCollapsed += _ => defeatFired = true;
            dmg.ApplyDamageToCell(coreIdx, 25f);
            Assert.IsTrue(defeatFired);

            var settlement = new BeforeTheTide.Prestige.SettlementSystem(db, state, run, _grid, wallet, appeal);
            var defeatSummary = settlement.ComputeAndGrant(false, 1, 3, 20f);
            Assert.IsFalse(defeatSummary.Victory);
            Assert.AreEqual(3, state.CurrentStage);
            Assert.AreEqual(3, state.HighestUnlockedStage);
            Assert.Greater(defeatSummary.SeaGlassEarned, 0);

            var winSummary = settlement.ComputeAndGrant(true, 3, 3, 42f);
            Assert.IsTrue(winSummary.Victory);
            Assert.AreEqual(4, state.CurrentStage);
            Assert.AreEqual(4, state.HighestUnlockedStage);
            Assert.Greater(winSummary.SeaGlassEarned, defeatSummary.SeaGlassEarned);

            // Replaying a lower stage still advances to stage + 1 without lowering HighestUnlockedStage
            state.CurrentStage = 2;
            var replayWin = settlement.ComputeAndGrant(true, 3, 3, 42f);
            Assert.IsTrue(replayWin.Victory);
            Assert.AreEqual(3, state.CurrentStage);
            Assert.AreEqual(4, state.HighestUnlockedStage);

            Object.DestroyImmediate(appealGo);
        }

        [Test]
        public void SurvivalTimeAwardsMoreSeaGlass()
        {
            var db = new GameDesignDatabase(_balance, null, null, null, null, null, null);
            int shortDefeat = db.CalculateSurvivalSeaGlass(1, 10f, false, 0);
            int longDefeat = db.CalculateSurvivalSeaGlass(1, 40f, false, 0);
            int longVictory = db.CalculateSurvivalSeaGlass(1, 40f, true, 0);

            Assert.Greater(longDefeat, shortDefeat);
            Assert.Greater(longVictory, longDefeat);
        }

        [Test]
        public void ActiveSkillsHealShieldAndCutWave()
        {
            var db = new GameDesignDatabase(_balance, null, null, null, null, null, null);
            var state = new BeforeTheTide.Core.GameState();
            var wallet = new BeforeTheTide.Economy.Wallet();
            var repair = new BeforeTheTide.Build.RepairSystem(db, _grid, wallet);
            var skills = new BeforeTheTide.Economy.ActiveSkillSystem(db, state, _grid, repair);

            int coreIdx = _grid.Index(_balance.CoreCastleX, _balance.CoreCastleY);
            _grid.Cells[coreIdx].StructureId = "mound";
            _grid.Cells[coreIdx].StructureLevel = 1;
            _grid.Cells[coreIdx].StructureHeightCm = 12f;
            _grid.Cells[coreIdx].MaxHp = 100f;
            _grid.Cells[coreIdx].Hp = 20f;
            _grid.Cells[coreIdx].IsCoreCastle = true;

            Assert.IsFalse(skills.TryUseRapidTamp());
            state.SetUpgradeLevel("skill_rapid_tamp", 1);
            Assert.IsTrue(skills.TryUseRapidTamp());
            Assert.Greater(_grid.Cells[coreIdx].Hp, 50f);
            Assert.AreEqual(0.5f, skills.GetGlobalDamageMultiplier(), 0.001f);
            Assert.Greater(skills.RapidTampCooldownLeft, 0f);

            state.SetUpgradeLevel("skill_wave_breaker", 1);
            Assert.IsTrue(skills.TryUseWaveBreaker());
            Assert.IsTrue(skills.ConsumeWaveBreakerCharge());
            Assert.IsTrue(skills.CurrentWaveBreakerActive);
            Assert.AreEqual(0.5f * 0.55f, skills.GetGlobalDamageMultiplier(), 0.001f);
        }
    }
}
