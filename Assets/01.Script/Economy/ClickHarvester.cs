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
        private readonly int[] _digCounts;

        public event Action<int, ResourceKind, double> OnHarvested;

        public ClickHarvester(GameDesignDatabase db, GameState state, RunState runState, Wallet wallet, BeachGrid grid)
        {
            _db = db;
            _state = state;
            _runState = runState;
            _wallet = wallet;
            _grid = grid;
            _digCounts = new int[grid.CellCount];
        }

        public void ResetDigCounts()
        {
            Array.Clear(_digCounts, 0, _digCounts.Length);
        }

        public void ClearDigCount(int idx)
        {
            if (idx >= 0 && idx < _digCounts.Length)
                _digCounts[idx] = 0;
        }

        public int GetDigCount(int idx)
        {
            return (idx >= 0 && idx < _digCounts.Length) ? _digCounts[idx] : 0;
        }

        public int RecordDigAndCheckTrench(int x, int y, int digsRequired)
        {
            if (digsRequired <= 0) return 0;
            if (!_grid.InBounds(x, y) || !_grid.IsActiveCell(x, y)) return 0;
            int idx = _grid.Index(x, y);
            ref Cell c = ref _grid.Cells[idx];
            if (c.IsStandingStructure || c.StructureId == "drain" || c.StructureId == "shell_decor" || _grid.IsWaterSourceCell(x, y))
                return 0;
            _digCounts[idx]++;
            return _digCounts[idx];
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
