using System;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Prestige
{
    public struct SettlementSummary
    {
        public int TideNumber;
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
        public bool IsGreatTideEnding;
        public bool CoreCastleSurvived;
    }

    public class SettlementSystem
    {
        private readonly GameDesignDatabase _db;
        private readonly GameState _state;
        private readonly RunState _runState;
        private readonly BeachGrid _grid;
        private readonly Wallet _wallet;
        private readonly AppealSystem _appeal;

        public SettlementSystem(
            GameDesignDatabase db,
            GameState state,
            RunState runState,
            BeachGrid grid,
            Wallet wallet,
            AppealSystem appeal)
        {
            _db = db;
            _state = state;
            _runState = runState;
            _grid = grid;
            _wallet = wallet;
            _appeal = appeal;
        }

        public SettlementSummary ComputeAndGrant()
        {
            _appeal.Recalculate();

            double appealSum = _appeal.TotalAppeal;
            double shells = _wallet.TotalShellsEarnedInRun;
            int maxFloor = _runState.MaxTowerFloorThisRun;
            double appealScore = _db.Balance.SettlementAppealMult * appealSum;
            double shellScore = _db.Balance.SettlementShellMult * shells;
            double towerScore = _db.Balance.SettlementTowerFloorMult * maxFloor;
            double totalScore = _db.CalculateSettlementScore(appealSum, shells, maxFloor);

            int lensLv = _state.GetUpgradeLevel("sea_glass_lens");
            int glassEarned = _db.CalculateSeaGlass(totalScore, lensLv);

            // Check core castle survival
            int cx = _db.Balance.CoreCastleX;
            int cy = _db.Balance.CoreCastleY;
            bool coreSurvived = _grid.InBounds(cx, cy) && _grid.Cells[_grid.Index(cx, cy)].HasStructure;
            bool isEnding = _state.TideNumber >= 12 && coreSurvived;

            _state.SeaGlass += glassEarned;
            if (isEnding)
            {
                _state.EndingSeen = true;
            }
            else if (_state.TideNumber < 11)
            {
                _state.TideNumber++;
            }
            else if (_state.TideNumber == 11)
            {
                // Move to 12th tide once Great Tide preparation is unlocked; otherwise stay ready at 11/12
                if (_state.GetUpgradeLevel("prepare_great_tide") > 0)
                    _state.TideNumber = 12;
            }
            _state.NotifyChanged();

            return new SettlementSummary
            {
                TideNumber = isEnding ? 12 : Mathf.Max(1, _state.TideNumber - (isEnding ? 0 : 1)),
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
                IsGreatTideEnding = isEnding,
                CoreCastleSurvived = coreSurvived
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

            if (_state.TideNumber < u.MinTide)
            {
                lockReason = $"{u.MinTide}판 이후";
                return false;
            }
            if (!string.IsNullOrEmpty(u.RequiresUpgradeId) && _state.GetUpgradeLevel(u.RequiresUpgradeId) <= 0)
            {
                var req = _db.GetUpgrade(u.RequiresUpgradeId);
                lockReason = req != null ? $"'{req.DisplayName}' 필요" : "선행 강화 필요";
                return false;
            }
            if (u.RequiresBeachLevel > 0 && _state.GetBeachTier() < u.RequiresBeachLevel)
            {
                string label = u.RequiresBeachLevel == 1 ? "B" : u.RequiresBeachLevel == 2 ? "C" : "D";
                lockReason = $"해변 {label} 필요";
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

        public bool CanBuy(UpgradeData u, out int cost, out string reason)
        {
            cost = 0;
            reason = "";
            if (u == null) return false;
            int lv = _state.GetUpgradeLevel(u.Id);
            if (lv >= u.MaxLevel)
            {
                reason = "완료";
                return false;
            }
            if (!CheckPrerequisites(u, out reason))
                return false;

            cost = _db.GetUpgradeCost(u, lv);
            if (_state.SeaGlass + 0.0001 < cost)
            {
                reason = "바다유리 부족";
                return false;
            }
            return true;
        }

        public bool TryBuy(string upgradeId)
        {
            var u = _db.GetUpgrade(upgradeId);
            if (!CanBuy(u, out int cost, out _)) return false;

            _state.SeaGlass = Math.Max(0.0, _state.SeaGlass - cost);
            int nextLv = _state.GetUpgradeLevel(u.Id) + 1;
            _state.SetUpgradeLevel(u.Id, nextLv);

            if (u.EffectType == UpgradeEffectType.PrepareGreatTide)
            {
                _state.TideNumber = 12;
                _state.NotifyChanged();
            }

            OnUpgraded?.Invoke(u, nextLv);
            return true;
        }
    }
}
