using System;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using BeforeTheTide.Water;
using UnityEngine;

namespace BeforeTheTide.Core
{
    internal struct WaveImpactRewardResult
    {
        public bool Skipped;
        public int CollapsedCount;
        public double SandBonus;
        public double WaterBonus;
        public int ShellsDropped;
        public bool HasClimaxResult;
        public bool IsNearMiss;
        public bool IsPerfect;
        public int ClimaxCellIdx;
        public int NearMissBonusShells;
        public int DefenseStreak;
    }

    /// <summary>
    /// Handles gameplay reward calculations, fever charging, wave collapse counting,
    /// run progress bookkeeping, and near-miss defense detection.
    /// </summary>
    internal sealed class RunRewardEvaluator
    {
        private static readonly int[] DirX = { 1, -1, 0, 0 };
        private static readonly int[] DirY = { 0, 0, 1, -1 };

        private readonly GameManager _gm;

        public int StructuresCollapsedThisWave { get; private set; }

        public RunRewardEvaluator(GameManager gm)
        {
            _gm = gm;
        }

        public void ResetWaveCollapseCount() => StructuresCollapsedThisWave = 0;

        public void RecordStructureCollapsed() => StructuresCollapsedThisWave++;

        public void ApplyBuildEffects(int idx, string id, BuildingData def, out int trenchSandReward)
        {
            _gm.Harvester?.ClearDigCount(idx);
            if (_gm.State.IsFeverUnlocked)
                _gm.Fever.AddCharge(id == "tower" || id == "sand_gate" || id == "seawall" ? 10f : 6f);

            trenchSandReward = id == "trench" && def != null
                ? Mathf.RoundToInt((float)(def.DigSandReward + _gm.State.GetUpgradeLevel("deep_trench") * 4))
                : 0;
        }

        public void ApplyShellPickupEffects()
        {
            if (_gm.State.IsFeverUnlocked)
                _gm.Fever.AddCharge(8f);
        }

        public void ApplyBottlePickupEffects()
        {
            if (_gm.State.IsFeverUnlocked)
                _gm.Fever.AddCharge(18f);
        }

        public void ApplyHarvestBonusAndProgress(
            ResourceKind kind,
            double amount,
            out double totalShown,
            out bool moundNewlyRevealed)
        {
            var state = _gm.State;
            var fever = _gm.Fever;
            var wallet = _gm.Wallet;
            var run = _gm.Run;

            float bonus = (state.IsFeverUnlocked && fever.IsActive) ? fever.MultiplierWhenActive - 1f : 0f;
            if (bonus > 0f)
            {
                if (kind == ResourceKind.Sand) wallet.AddSand(amount * bonus, false);
                else wallet.AddWater(amount * bonus, false);
            }

            totalShown = amount * (1f + bonus);
            if (state.IsFeverUnlocked)
                fever.AddCharge(5f);

            moundNewlyRevealed = false;
            if (kind == ResourceKind.Sand && !run.MoundRevealedThisRun && wallet.Sand >= 5.0)
            {
                run.MoundRevealedThisRun = true;
                moundNewlyRevealed = true;
            }
        }

        public WaveImpactRewardResult ApplyWaveImpactRewards(WaveSpec spec, bool isFinal)
        {
            int collapsedCount = StructuresCollapsedThisWave;
            var run = _gm.Run;
            run.TutorialFirstWaveDone = true;
            if (run.CoreCollapsedThisRun)
                return new WaveImpactRewardResult { Skipped = true, CollapsedCount = collapsedCount };

            run.WavesClearedThisRun = Mathf.Min(_gm.TideClock.TotalWaves, run.WavesClearedThisRun + 1);

            _gm.AppealSystem.DefenseStreak = collapsedCount == 0
                ? Mathf.Min(10, _gm.AppealSystem.DefenseStreak + 1)
                : 0;
            _gm.AppealSystem.MarkDirty();

            var result = new WaveImpactRewardResult
            {
                CollapsedCount = collapsedCount,
                DefenseStreak = _gm.AppealSystem.DefenseStreak
            };

            if (!isFinal)
                GrantWaveClearSupply(ref result);

            if (_gm.State.AreShellsUnlocked)
            {
                float bonusMult = spec.IsEarlyCalled ? (1f + _gm.Database.Balance.EarlyWaveShellBonus) : 1f;
                result.ShellsDropped = _gm.Shells.SpawnFromWave(_gm.WaveDirector.Solver, spec.Volume, bonusMult);
            }

            EvaluateClimaxDefense(_gm.WaveDirector.Solver, collapsedCount, ref result);
            return result;
        }

        private void GrantWaveClearSupply(ref WaveImpactRewardResult result)
        {
            double stageMult = 1.0 + 0.15 * Mathf.Max(0, _gm.State.CurrentStage - 1);
            double sandBonus = Math.Round(_gm.Database.Balance.WaveClearSandBonus * stageMult);
            double waterBonus = Math.Round(_gm.Database.Balance.WaveClearWaterBonus * stageMult);

            if (sandBonus > 0) _gm.Wallet.AddSand(sandBonus, false);
            if (waterBonus > 0 && _gm.State.IsWaterUnlocked) _gm.Wallet.AddWater(waterBonus, false);

            result.SandBonus = sandBonus;
            result.WaterBonus = waterBonus;
        }

        private void EvaluateClimaxDefense(FloodSolver solver, int collapsedCount, ref WaveImpactRewardResult result)
        {
            if (solver == null || solver.FloodedCount <= 0) return;

            var bal = _gm.Database.Balance;
            int coreIdx = _gm.Grid.Index(bal.CoreCastleX, bal.CoreCastleY);
            ref Cell coreCell = ref _gm.Grid.Cells[coreIdx];

            int nearIdx = FindNearMissCell(_gm.Grid, solver, bal.NearMissCm);
            bool coreCritical = coreCell.IsStandingStructure && coreCell.MaxHp > 0f && coreCell.Hp <= coreCell.MaxHp * 0.25f;
            bool isNearMiss = nearIdx >= 0 || coreCritical;
            bool isPerfect = collapsedCount == 0;

            result.HasClimaxResult = true;
            result.IsNearMiss = isNearMiss;
            result.IsPerfect = isPerfect;

            if (isNearMiss)
            {
                int bonusShells = bal.NearMissShellPerStage * Mathf.Max(1, _gm.State.CurrentStage);
                _gm.Wallet.AddShells(bonusShells, true);
                if (_gm.State.IsFeverUnlocked) _gm.Fever.AddCharge(15f);
                result.ClimaxCellIdx = nearIdx >= 0 ? nearIdx : coreIdx;
                result.NearMissBonusShells = bonusShells;
            }
            else if (isPerfect)
            {
                if (_gm.State.IsFeverUnlocked) _gm.Fever.AddCharge(8f);
                result.ClimaxCellIdx = coreIdx;
            }
        }

        public static int FindNearMissCell(BeachGrid grid, FloodSolver solver, float nearMissCm)
        {
            if (grid == null || solver == null || solver.FloodedCount <= 0 || nearMissCm < 0f)
                return -1;

            int bestIdx = -1;
            float bestMargin = float.MaxValue;
            float level = solver.FinalLevelCm;

            for (int i = 0; i < grid.CellCount; i++)
            {
                ref Cell c = ref grid.Cells[i];
                if (!c.IsStandingStructure) continue;

                float margin = c.EffectiveHeightCm - level;
                if (margin < 0f || margin > nearMissCm) continue;

                if (TouchesFlood(grid, solver, i, c.X, c.Y) && margin < bestMargin)
                {
                    bestMargin = margin;
                    bestIdx = i;
                }
            }

            return bestIdx;
        }

        private static bool TouchesFlood(BeachGrid grid, FloodSolver solver, int idx, int x, int y)
        {
            if (solver.IsFlooded[idx]) return true;
            for (int d = 0; d < 4; d++)
            {
                int nx = x + DirX[d];
                int ny = y + DirY[d];
                if (grid.InBounds(nx, ny) && solver.IsFlooded[grid.Index(nx, ny)])
                    return true;
            }
            return false;
        }
    }
}
