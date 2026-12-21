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
        public int DefenseStreak { get; set; }
        public int SynergyBonusCount { get; private set; }

        private GameDesignDatabase _db;
        private GameState _state;
        private RunState _runState;
        private BeachGrid _grid;
        private Wallet _wallet;
        private Func<float> _getFeverMult;
        private bool _dirty = true;

        public void Initialize(GameDesignDatabase db, GameState state, RunState runState, BeachGrid grid, Wallet wallet, Func<float> getFeverMult = null)
        {
            _db = db;
            _state = state;
            _runState = runState;
            _grid = grid;
            _wallet = wallet;
            _getFeverMult = getFeverMult;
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
            int synergies = 0;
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

                // Citadel synergy: tower adjacent to 2+ walls/gates gets +25% appeal!
                if (cell.StructureId == "tower" && CountAdjacentWallOrGate(cell.X, cell.Y) >= 2)
                {
                    cellAppeal *= 1.25;
                    synergies++;
                }

                // Gate synergy: adjacent to a sand gate gives +40% appeal!
                if ((cell.StructureId == "tower" || cell.StructureId == "wall") && HasAdjacentBuilding(cell.X, cell.Y, "sand_gate"))
                {
                    cellAppeal *= 1.40;
                    synergies++;
                }

                int decorCount = CountAdjacentShellDecor(cell.X, cell.Y);
                if (decorCount > 0)
                {
                    cellAppeal *= (1.0 + 0.1 * decorCount);
                }

                sum += cellAppeal;
            }

            SurvivingStructureCount = standing;
            SynergyBonusCount = synergies;
            TotalAppeal = sum * globalMult;
            double streakMult = 1.0 + Mathf.Clamp(DefenseStreak, 0, 10) * 0.1;
            ShellsPerSec = TotalAppeal * _db.Balance.ShellPerAppealSec * streakMult;
            SpectatorCount = Mathf.Min(_db.Balance.MaxSpectatorsVisual, Mathf.FloorToInt(Mathf.Sqrt((float)TotalAppeal) * 2f));
            _wallet.ShellRatePerSec = ShellsPerSec;
            _dirty = false;
        }

        public bool HasCitadelSynergy(int x, int y)
        {
            if (!_grid.InBounds(x, y)) return false;
            ref Cell c = ref _grid.Cells[_grid.Index(x, y)];
            if (c.StructureId == "tower" && CountAdjacentWallOrGate(x, y) >= 2) return true;
            if ((c.StructureId == "tower" || c.StructureId == "wall") && HasAdjacentBuilding(x, y, "sand_gate")) return true;
            return false;
        }

        private int CountAdjacentWallOrGate(int x, int y)
        {
            int count = 0;
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };
            for (int d = 0; d < 4; d++)
            {
                int nx = x + dx[d];
                int ny = y + dy[d];
                if (!_grid.InBounds(nx, ny)) continue;
                string id = _grid.Cells[_grid.Index(nx, ny)].StructureId;
                if (id == "wall" || id == "sand_gate" || id == "seawall") count++;
            }
            return count;
        }

        private bool HasAdjacentBuilding(int x, int y, string targetId)
        {
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };
            for (int d = 0; d < 4; d++)
            {
                int nx = x + dx[d];
                int ny = y + dy[d];
                if (!_grid.InBounds(nx, ny)) continue;
                if (_grid.Cells[_grid.Index(nx, ny)].StructureId == targetId) return true;
            }
            return false;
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
                float feverMult = _getFeverMult != null ? _getFeverMult() : 1f;
                _wallet.AddShells(ShellsPerSec * feverMult * Time.deltaTime, false);
            }
        }
    }
}
