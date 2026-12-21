using System;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Economy
{
    public class AppealSystem : MonoBehaviour
    {
        public double TotalAppeal { get; private set; }
        public double ShellsPerSec { get; private set; }
        public int SpectatorCount { get; private set; }
        public int SurvivingStructureCount { get; private set; }

        private GameDesignDatabase _db;
        private GameState _state;
        private RunState _runState;
        private BeachGrid _grid;
        private Wallet _wallet;
        private bool _dirty = true;

        public void Initialize(GameDesignDatabase db, GameState state, RunState runState, BeachGrid grid, Wallet wallet)
        {
            _db = db;
            _state = state;
            _runState = runState;
            _grid = grid;
            _wallet = wallet;
            _grid.OnCellChanged += OnCellChanged;
            _state.OnChanged += MarkDirty;
            Recalculate();
        }

        private void OnDestroy()
        {
            if (_grid != null) _grid.OnCellChanged -= OnCellChanged;
            if (_state != null) _state.OnChanged -= MarkDirty;
        }

        private void OnCellChanged(int idx) => _dirty = true;
        public void MarkDirty() => _dirty = true;

        public void Recalculate()
        {
            if (_db == null || _grid == null) return;

            double sum = 0.0;
            int standing = 0;
            int rumorLv = _state.GetUpgradeLevel("spectator_rumor");
            double globalMult = Math.Pow(1.3, rumorLv);

            for (int i = 0; i < _grid.CellCount; i++)
            {
                ref Cell cell = ref _grid.Cells[i];
                if (!cell.HasStructure) continue;

                var def = _db.GetBuilding(cell.StructureId);
                if (def == null) continue;
                if (cell.IsStandingStructure) standing++;

                if (def.AppealBase <= 0.0) continue;

                double cellAppeal = def.AppealBase * Math.Pow(def.AppealGrowth, Mathf.Max(0, cell.StructureLevel - 1));
                if (cell.HasFlag) cellAppeal *= 1.2;

                int decorCount = CountAdjacentShellDecor(cell.X, cell.Y);
                if (decorCount > 0)
                {
                    cellAppeal *= (1.0 + 0.1 * decorCount);
                }

                sum += cellAppeal;
            }

            SurvivingStructureCount = standing;
            TotalAppeal = sum * globalMult;
            ShellsPerSec = TotalAppeal * _db.Balance.ShellPerAppealSec;
            SpectatorCount = Mathf.Min(_db.Balance.MaxSpectatorsVisual, Mathf.FloorToInt(Mathf.Sqrt((float)TotalAppeal) * 2f));
            _wallet.ShellRatePerSec = ShellsPerSec;
            _dirty = false;
        }

        private int CountAdjacentShellDecor(int x, int y)
        {
            int count = 0;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = x + dx;
                    int ny = y + dy;
                    if (!_grid.InBounds(nx, ny)) continue;
                    if (_grid.Cells[_grid.Index(nx, ny)].StructureId == "shell_decor")
                        count++;
                }
            }
            return count;
        }

        private void Update()
        {
            if (_db == null || _runState == null || _runState.IsPaused || _runState.IsSettling || _runState.IsInShop)
                return;

            if (_dirty) Recalculate();

            if (ShellsPerSec > 0.0)
            {
                _wallet.AddShells(ShellsPerSec * Time.deltaTime, false);
            }
        }
    }
}
