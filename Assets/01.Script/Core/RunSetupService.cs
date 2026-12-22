using System;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Core
{
    /// <summary>
    /// Handles new-run state resets, core castle &amp; starting resource calculations,
    /// scene view synchronization on run start, and test unlock-all setup.
    /// </summary>
    public class RunSetupService
    {
        private readonly GameManager _gm;
        private int _lastStartedTier = -1;

        public RunSetupService(GameManager gm)
        {
            _gm = gm;
        }

        public string PrepareAndStartNewRun()
        {
            _gm.Run.ResetForNewRun();
            _gm.Fever.Reset();
            _gm.ActiveSkills.ResetForRun();
            _gm.AppealSystem.DefenseStreak = 0;

            int beachTier = _gm.State.GetBeachTier();
            bool expandedNow = _lastStartedTier >= 0 && beachTier > _lastStartedTier;
            _lastStartedTier = beachTier;

            _gm.Grid.ResetGrid(beachTier);
            _gm.Harvester.ResetDigCounts();
            _gm.WaveDirector.ResetState();
            _gm.Shells.ClearAll();

            PlaceCoreCastle(out int cx, out int cy);

            double startSand = ComputeStartingSand();
            double startWater = ComputeStartingWater();
            _gm.Wallet.ResetForRun(startSand, startWater, 0.0);
            _gm.Run.MoundRevealedThisRun = startSand >= 5.0 || _gm.State.HasCompletedFirstRun;

            _gm.HelperSystem.ResetForRun();
            _gm.AppealSystem.Recalculate();
            RecordStageStartSnapshot();

            int longEbbLv = _gm.State.GetUpgradeLevel("long_ebb");
            _gm.TideClock.StartNewRun(_gm.State.CurrentStage, longEbbLv);
            _gm.TideClock.IsPaused = false;

            var tideData = _gm.Database.GetTide(_gm.State.CurrentStage);
            _gm.SkyController.ApplyTide(tideData, true);
            _gm.StructureViews.SetNightMode(tideData.IsNightFinale);
            _gm.StructureViews.SyncAll();
            _gm.StructureViews.PlaceStarterProps(cx, cy);
            _gm.AgentViews.SyncAgents();
            _gm.EnvironmentManager?.RefreshBoundaryMarkers();
            _gm.TerrainBuilder.RebuildMesh(true);

            if (expandedNow) _gm.CameraRig.PlayExpansionZoomOut(beachTier);
            else _gm.CameraRig.SnapToBeachTier(beachTier, false);

            return ResolveStartTip(expandedNow);
        }

        public string ContinueToNextStage()
        {
            _gm.Run.ResetForNextStage();
            _gm.Fever.Reset();
            _gm.ActiveSkills.ResetCooldowns();

            int beachTier = _gm.State.GetBeachTier();
            bool expandedNow = _lastStartedTier >= 0 && beachTier > _lastStartedTier;
            _lastStartedTier = beachTier;

            _gm.Grid.SetActiveTier(beachTier);
            _gm.WaveDirector.ResetState();
            _gm.Shells.ClearAll();

            float healRatio = _gm.Database.Balance.EbbHealRatio;
            int sparkleCount = 0;
            int healedCount = ApplyEbbRecovery(
                _gm.Grid,
                _gm.Database,
                healRatio,
                _gm.Build.GetDurabilityMultiplier(),
                ComputeCoreCastleMaxHp(),
                idx =>
                {
                    if (sparkleCount < 10)
                    {
                        sparkleCount++;
                        _gm.VfxManager?.PlaySparkle(_gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width), 6);
                    }
                });
            if (healedCount > 0)
                _gm.AudioManager?.PlayWater();

            int coreIdx = _gm.Grid.Index(_gm.Database.Balance.CoreCastleX, _gm.Database.Balance.CoreCastleY);
            if (!_gm.Grid.Cells[coreIdx].IsStandingStructure)
                PlaceCoreCastle(out _, out _);

            _gm.Wallet.ResetStageShellCounter();
            _gm.HelperSystem.UpdateRates();
            _gm.AppealSystem.Recalculate();
            RecordStageStartSnapshot();

            int longEbbLv = _gm.State.GetUpgradeLevel("long_ebb");
            _gm.TideClock.StartNewRun(_gm.State.CurrentStage, longEbbLv);
            _gm.TideClock.IsPaused = false;

            var tideData = _gm.Database.GetTide(_gm.State.CurrentStage);
            _gm.SkyController.ApplyTide(tideData, true);
            _gm.StructureViews.SetNightMode(tideData.IsNightFinale);
            _gm.StructureViews.SyncAll();
            _gm.AgentViews.SyncAgents();
            _gm.EnvironmentManager?.RefreshBoundaryMarkers();
            _gm.TerrainBuilder.RebuildMesh(true);

            if (expandedNow) _gm.CameraRig.PlayExpansionZoomOut(beachTier);
            else _gm.CameraRig.SnapToBeachTier(beachTier, false);

            _gm.Grid.IsTerrainDirty = true;

            if (expandedNow)
                return ResolveStartTip(true);
            if (healedCount > 0)
                return $"썰물 회복! 구조물 {healedCount}개 수리(+{Mathf.RoundToInt(healRatio * 100f)}%)";
            return ResolveStartTip(false);
        }

        public static int ApplyEbbRecovery(
            BeachGrid grid,
            GameDesignDatabase db,
            float healRatio,
            float durabilityMult,
            float coreMaxHp,
            Action<int> onHealedCell = null)
        {
            if (grid == null) return 0;
            int healedCount = 0;
            for (int i = 0; i < grid.CellCount; i++)
            {
                ref Cell cell = ref grid.Cells[i];
                cell.WaterDepthCm = 0f;
                cell.DisplayWaterDepthCm = 0f;
                cell.PreviewFlooded = false;
                cell.PreviewEdge = false;
                cell.PreviewWeakSpot = false;

                if (!cell.IsStandingStructure) continue;

                if (cell.IsCoreCastle)
                {
                    if (coreMaxHp > cell.MaxHp)
                    {
                        cell.Hp += coreMaxHp - cell.MaxHp;
                        cell.MaxHp = coreMaxHp;
                    }
                }
                else
                {
                    var def = db != null ? db.GetBuilding(cell.StructureId) : null;
                    if (def != null)
                    {
                        float newMax = def.HpPerLevel * cell.StructureLevel * durabilityMult;
                        if (newMax > cell.MaxHp)
                        {
                            cell.Hp += newMax - cell.MaxHp;
                            cell.MaxHp = newMax;
                        }
                    }
                }

                float heal = cell.MaxHp * healRatio;
                if (cell.Hp < cell.MaxHp - 0.1f)
                {
                    cell.Hp = Mathf.Min(cell.MaxHp, cell.Hp + heal);
                    healedCount++;
                    onHealedCell?.Invoke(i);
                }
                grid.NotifyCellChanged(i);
            }
            return healedCount;
        }

        private void RecordStageStartSnapshot()
        {
            _gm.Run.StageStartStructures = _gm.AppealSystem.SurvivingStructureCount;
            _gm.Run.StageStartHelpers = _gm.HelperSystem.GetTotalCount();
            _gm.Run.StageStartSpectators = _gm.AppealSystem.SpectatorCount;
        }

        public float ComputeCoreCastleMaxHp()
        {
            return _gm.Database.Balance.CoreCastleBaseHp
                * Mathf.Pow(1.30f, _gm.State.GetUpgradeLevel("core_shield"))
                * _gm.Build.GetDurabilityMultiplier();
        }

        public double ComputeStartingSand()
        {
            int earlyLv = _gm.State.GetUpgradeLevel("early_start");
            return _gm.Database.Balance.BaseStartSand
                + (earlyLv > 0 ? 25.0 * Math.Pow(1.85, earlyLv) : 0.0);
        }

        public double ComputeStartingWater()
        {
            if (!_gm.State.IsWaterUnlocked) return 0.0;
            int earlyLv = _gm.State.GetUpgradeLevel("early_start");
            return _gm.Database.Balance.BaseStartWater
                + (earlyLv > 0 ? 10.0 * Math.Pow(1.85, earlyLv) : 0.0);
        }

        public void UnlockAllForTest()
        {
            foreach (var u in _gm.Database.Upgrades)
            {
                if (u != null && !string.IsNullOrEmpty(u.Id))
                    _gm.State.SetUpgradeLevel(u.Id, Mathf.Max(1, u.MaxLevel));
            }
            _gm.State.HighestUnlockedStage = _gm.Database.MaxStage;
            _gm.State.HasCompletedFirstRun = true;
            _gm.State.NotifyChanged();
            _gm.Run.MoundRevealedThisRun = true;

            int tier = _gm.State.GetBeachTier();
            _gm.Grid.SetActiveTier(tier);
            _gm.CameraRig.SnapToBeachTier(tier, true);
            _gm.EnvironmentManager?.RefreshBoundaryMarkers();
            _gm.TerrainBuilder.RebuildMesh(true);
        }

        private void PlaceCoreCastle(out int coreX, out int coreY)
        {
            coreX = _gm.Database.Balance.CoreCastleX;
            coreY = _gm.Database.Balance.CoreCastleY;
            int coreIdx = _gm.Grid.Index(coreX, coreY);
            var mound = _gm.Database.GetBuilding("mound");
            float coreHp = ComputeCoreCastleMaxHp();

            _gm.Grid.Cells[coreIdx].StructureId = "mound";
            _gm.Grid.Cells[coreIdx].StructureLevel = 1;
            _gm.Grid.Cells[coreIdx].StructureHeightCm = mound != null ? mound.HeightPerLevelCm : 12f;
            _gm.Grid.Cells[coreIdx].MaxHp = coreHp;
            _gm.Grid.Cells[coreIdx].Hp = coreHp;
            _gm.Grid.Cells[coreIdx].IsCoreCastle = true;
        }

        private string ResolveStartTip(bool expandedNow)
        {
            if (_gm.State.CurrentStage == 1 && !_gm.State.HasCompletedFirstRun)
                return "모래를 퍼고, 바다 앞에 성벽을 쭉 그어 보세요!";
            if (expandedNow)
                return $"새 해변 개방! {_gm.State.GetBeachTierLabel()}에 도착했어요!";
            if (_gm.State.CurrentStage == _gm.Database.MaxStage || _gm.State.CurrentStage == 5)
                return $"스테이지 {_gm.State.CurrentStage} 보스 만조! 끝까지 버텨 내세요!";
            return $"스테이지 {_gm.State.CurrentStage} 시작 - {_gm.State.GetBeachTierLabel()}";
        }
    }
}
