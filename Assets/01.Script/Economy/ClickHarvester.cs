using System;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Economy
{
    public class ClickHarvester
    {
        private readonly GameDesignDatabase _db;
        private readonly GameState _state;
        private readonly RunState _runState;
        private readonly Wallet _wallet;
        private readonly BeachGrid _grid;

        public event Action<int, ResourceKind, double> OnHarvested;

        public ClickHarvester(GameDesignDatabase db, GameState state, RunState runState, Wallet wallet, BeachGrid grid)
        {
            _db = db;
            _state = state;
            _runState = runState;
            _wallet = wallet;
            _grid = grid;
        }

        public double GetSandPower()
        {
            var tool = _db.GetTool(_runState.EquippedSandToolId);
            double baseP = tool != null ? tool.Power : 1.0;
            int strongLv = _state.GetUpgradeLevel("strong_hands");
            return baseP * Math.Pow(1.5, strongLv);
        }

        public double GetWaterPower()
        {
            var tool = _db.GetTool(_runState.EquippedWaterToolId);
            double baseP = tool != null ? tool.Power : 1.0;
            int strongLv = _state.GetUpgradeLevel("strong_hands");
            return baseP * Math.Pow(1.5, strongLv);
        }

        public bool HarvestSand(int x, int y)
        {
            if (!_grid.InBounds(x, y)) return false;
            double amount = Math.Ceiling(GetSandPower());
            _wallet.AddSand(amount, true);
            OnHarvested?.Invoke(_grid.Index(x, y), ResourceKind.Sand, amount);
            return true;
        }

        public bool HarvestWater(int x, int y)
        {
            if (!_grid.InBounds(x, y)) return false;
            if (!_grid.IsWaterSourceCell(x, y))
            {
                return false;
            }
            double amount = Math.Ceiling(GetWaterPower());
            _wallet.AddWater(amount, true);
            _runState.TutorialGotWater = true;
            OnHarvested?.Invoke(_grid.Index(x, y), ResourceKind.Water, amount);
            return true;
        }
    }
}
