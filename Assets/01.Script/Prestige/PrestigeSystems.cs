using System;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Prestige
{
    public enum SkillNodeState
    {
        Hidden = 0,
        Locked = 1,
        Purchasable = 2,
        Completed = 3
    }

    public struct SettlementSummary
    {
        public int StageNumber;
        public int TideNumber;
        public bool Victory;
        public bool MapExpanded;
        public int NewBeachTier;
        public int WavesCleared;
        public int TotalWaves;
        public int SurvivingCount;
        public int TotalBuiltCount;
        public double SurvivingAppeal;
        public double AppealScore;
        public double TotalShellsEarned;
        public double ShellScore;
        public int MaxTowerFloor;
        public double TowerScore;
        public double TotalScore;
        public int SeaGlassEarned;
        public float SurvivedSec;
        public bool IsGreatTideEnding;
        public bool CoreCastleSurvived;
        public int CheckpointStage;
        public bool IsExpeditionReset;
        public int StartStructures;
        public int StartHelpers;
        public int EndHelpers;
        public int StartSpectators;
        public int EndSpectators;
    }

    public class SettlementSystem
    {
        private readonly GameDesignDatabase _db;
        private readonly GameState _state;
        private readonly RunState _runState;
        private readonly BeachGrid _grid;
        private readonly Wallet _wallet;
        private readonly AppealSystem _appeal;
        private readonly Func<int> _getTotalHelpers;

        public SettlementSystem(
            GameDesignDatabase db,
            GameState state,
            RunState runState,
            BeachGrid grid,
            Wallet wallet,
            AppealSystem appeal,
            Func<int> getTotalHelpers = null)
        {
            _db = db;
            _state = state;
            _runState = runState;
            _grid = grid;
            _wallet = wallet;
            _appeal = appeal;
            _getTotalHelpers = getTotalHelpers;
        }

        public SettlementSummary ComputeAndGrant(bool victory, int wavesCleared, int totalWaves, float survivedSec = -1f)
        {
            _appeal.Recalculate();

            int stage = Mathf.Clamp(_state.CurrentStage, 1, _db.MaxStage);
            int prevTier = _db.GetBeachTierForStage(stage);
            double appealSum = _appeal.TotalAppeal;
            double shells = _wallet.TotalShellsEarnedInRun;
            int maxFloor = _runState.MaxTowerFloorThisRun;
            double appealScore = _db.Balance.SettlementAppealMult * appealSum;
            double shellScore = _db.Balance.SettlementShellMult * shells;
            double towerScore = _db.Balance.SettlementTowerFloorMult * maxFloor;
            double totalScore = _db.CalculateSettlementScore(appealSum, shells, maxFloor);

            float actualSurvivedSec = survivedSec >= 0f
                ? survivedSec
                : Mathf.Max(1f, wavesCleared * _db.Balance.WaveIntervalSec);

            int lensLv = _state.GetUpgradeLevel("sea_glass_lens");
            int glassEarned = _db.CalculateSurvivalSeaGlass(stage, actualSurvivedSec, victory, lensLv);

            int cx = _db.Balance.CoreCastleX;
            int cy = _db.Balance.CoreCastleY;
            bool coreSurvived = victory && _grid.InBounds(cx, cy) && _grid.Cells[_grid.Index(cx, cy)].HasStructure;
            bool isEnding = victory && stage >= _db.MaxStage;
            bool mapExpanded = false;
            int newTier = prevTier;

            _state.SeaGlass += glassEarned;
            _state.HasCompletedFirstRun = true;

            if (victory)
            {
                if (isEnding)
                {
                    _state.EndingSeen = true;
                }
                else
                {
                    int nextStage = Mathf.Min(_db.MaxStage, stage + 1);
                    _state.CurrentStage = nextStage;
                    if (nextStage > _state.HighestUnlockedStage)
                        _state.HighestUnlockedStage = nextStage;
                    newTier = _db.GetBeachTierForStage(_state.CurrentStage);
                    mapExpanded = (newTier > prevTier);
                }
            }
            // Defeat: keep CurrentStage unchanged so the player retries the same stage after upgrading!
            _state.NotifyChanged();

            int endHelpers = _getTotalHelpers != null ? _getTotalHelpers() : 0;

            return new SettlementSummary
            {
                StageNumber = stage,
                TideNumber = stage,
                Victory = victory,
                MapExpanded = mapExpanded,
                NewBeachTier = newTier,
                WavesCleared = wavesCleared,
                TotalWaves = totalWaves,
                SurvivingCount = _appeal.SurvivingStructureCount,
                TotalBuiltCount = Mathf.Max(_appeal.SurvivingStructureCount, _runState.TotalBuiltCount),
                SurvivingAppeal = appealSum,
                AppealScore = appealScore,
                TotalShellsEarned = shells,
                ShellScore = shellScore,
                MaxTowerFloor = maxFloor,
                TowerScore = towerScore,
                TotalScore = totalScore,
                SeaGlassEarned = glassEarned,
                SurvivedSec = actualSurvivedSec,
                IsGreatTideEnding = isEnding,
                CoreCastleSurvived = coreSurvived,
                CheckpointStage = stage,
                IsExpeditionReset = true,
                StartStructures = _runState.StageStartStructures,
                StartHelpers = _runState.StageStartHelpers,
                EndHelpers = endHelpers,
                StartSpectators = _runState.StageStartSpectators,
                EndSpectators = _appeal.SpectatorCount
            };
        }
    }

    public class UpgradeShopSystem
    {
        private readonly GameDesignDatabase _db;
        private readonly GameState _state;

        public event Action<UpgradeData, int> OnUpgraded;

        public UpgradeShopSystem(GameDesignDatabase db, GameState state)
        {
            _db = db;
            _state = state;
        }

        public bool CheckPrerequisites(UpgradeData u, out string lockReason)
        {
            lockReason = "";
            if (u == null) { lockReason = "없음"; return false; }

            if (_state.HighestUnlockedStage < u.MinTide)
            {
                lockReason = $"스테이지 {u.MinTide} 해금 필요";
                return false;
            }
            if (!string.IsNullOrEmpty(u.RequiresUpgradeId) && _state.GetUpgradeLevel(u.RequiresUpgradeId) <= 0)
            {
                var req = _db.GetUpgrade(u.RequiresUpgradeId);
                lockReason = req != null ? $"'{req.DisplayName}' 필요" : "선행 노드 필요";
                return false;
            }
            int highestTier = _db.GetBeachTierForStage(_state.HighestUnlockedStage);
            if (u.RequiresBeachLevel > 0 && highestTier < u.RequiresBeachLevel)
            {
                lockReason = $"{_db.GetBeachTierName(u.RequiresBeachLevel)} 도달 필요";
                return false;
            }
            if (u.RequiresTowerFloor > 0 && _state.EverMaxTowerFloor < u.RequiresTowerFloor)
            {
                lockReason = $"성탑 {u.RequiresTowerFloor}층 기록 필요";
                return false;
            }
            if (u.RequiresLighthouseBuilt && !_state.EverBuiltLighthouse)
            {
                lockReason = "등대 건설 기록 필요";
                return false;
            }
            return true;
        }

        public SkillNodeState GetNodeState(UpgradeData u, out int cost, out string reason)
        {
            cost = 0;
            reason = "";
            if (u == null) return SkillNodeState.Hidden;

            int lv = _state.GetUpgradeLevel(u.Id);
            if (lv >= u.MaxLevel)
            {
                reason = "완료";
                return SkillNodeState.Completed;
            }

            // Strict progressive reveal: nodes remain hidden until direct parent has >= 1 level
            if (!string.IsNullOrEmpty(u.RequiresUpgradeId) && _state.GetUpgradeLevel(u.RequiresUpgradeId) <= 0)
            {
                reason = "미공개";
                return SkillNodeState.Hidden;
            }

            if (!CheckPrerequisites(u, out reason))
                return SkillNodeState.Locked;

            cost = _db.GetUpgradeCost(u, lv);
            if (_state.SeaGlass + 0.0001 < cost)
            {
                reason = "바다유리 부족";
                return SkillNodeState.Locked;
            }
            return SkillNodeState.Purchasable;
        }

        public bool HasAnyAffordableUpgrade()
        {
            if (_db == null || _db.Upgrades == null) return false;
            for (int i = 0; i < _db.Upgrades.Count; i++)
            {
                if (GetNodeState(_db.Upgrades[i], out _, out _) == SkillNodeState.Purchasable)
                    return true;
            }
            return false;
        }

        public bool CanBuy(UpgradeData u, out int cost, out string reason)
        {
            return GetNodeState(u, out cost, out reason) == SkillNodeState.Purchasable;
        }

        public bool TryBuy(string upgradeId)
        {
            var u = _db.GetUpgrade(upgradeId);
            if (!CanBuy(u, out int cost, out _)) return false;

            _state.SeaGlass = Math.Max(0.0, _state.SeaGlass - cost);
            int nextLv = _state.GetUpgradeLevel(u.Id) + 1;
            _state.SetUpgradeLevel(u.Id, nextLv);
            _state.HasCompletedFirstRun = true;

            OnUpgraded?.Invoke(u, nextLv);
            return true;
        }
    }
}
