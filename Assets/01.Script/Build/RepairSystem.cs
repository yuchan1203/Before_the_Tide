using System;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Build
{
    public class RepairSystem
    {
        private readonly GameDesignDatabase _db;
        private readonly BeachGrid _grid;
        private readonly Wallet _wallet;

        public event Action<int, float> OnRepaired;

        public RepairSystem(GameDesignDatabase db, BeachGrid grid, Wallet wallet)
        {
            _db = db;
            _grid = grid;
            _wallet = wallet;
        }

        public bool CanRepairCell(int idx)
        {
            if (idx < 0 || idx >= _grid.CellCount) return false;
            ref Cell cell = ref _grid.Cells[idx];
            return cell.IsStandingStructure && cell.Hp < cell.MaxHp * _db.Balance.RepairHpThreshold;
        }

        public bool TryManualRepair(int x, int y)
        {
            if (!_grid.InBounds(x, y)) return false;
            int idx = _grid.Index(x, y);
            ref Cell cell = ref _grid.Cells[idx];
            if (!cell.IsStandingStructure || cell.Hp >= cell.MaxHp - 0.1f) return false;

            double cost = _db.Balance.RepairSandCost;
            if (!_wallet.TrySpend(cost, 0, 0)) return false;

            float heal = _db.Balance.RepairHpGain;
            float before = cell.Hp;
            cell.Hp = Mathf.Min(cell.MaxHp, cell.Hp + heal);
            _grid.NotifyCellChanged(idx);
            OnRepaired?.Invoke(idx, cell.Hp - before);
            return true;
        }

        public void AutoRepairMostDamaged(float hpAmount)
        {
            if (hpAmount <= 0f) return;
            int bestIdx = -1;
            float lowestRatio = 0.999f;

            for (int i = 0; i < _grid.CellCount; i++)
            {
                ref Cell cell = ref _grid.Cells[i];
                if (!cell.IsStandingStructure || cell.MaxHp <= 0f) continue;
                float r = cell.Hp / cell.MaxHp;
                if (r < lowestRatio)
                {
                    lowestRatio = r;
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0)
            {
                ref Cell target = ref _grid.Cells[bestIdx];
                target.Hp = Mathf.Min(target.MaxHp, target.Hp + hpAmount);
            }
        }
    }
}
