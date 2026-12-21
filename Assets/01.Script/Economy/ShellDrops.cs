using System;
using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using BeforeTheTide.Water;
using UnityEngine;

namespace BeforeTheTide.Economy
{
    public class ShellDrops
    {
        private readonly GameDesignDatabase _db;
        private readonly GameState _state;
        private readonly BeachGrid _grid;
        private readonly Wallet _wallet;

        private readonly List<int> _candidateCells = new List<int>(128);
        private float _lastPickupTime;
        private int _comboCount;

        public event Action<int> OnBeforePickup;
        public event Action<int, int, int> OnShellPicked; // idx, amount, combo
        public event Action<int, int, int> OnBottlePicked; // idx, seaGlass, bonusShells

        public ShellDrops(GameDesignDatabase db, GameState state, BeachGrid grid, Wallet wallet)
        {
            _db = db;
            _state = state;
            _grid = grid;
            _wallet = wallet;
        }

        public void ClearAll()
        {
            for (int i = 0; i < _grid.CellCount; i++)
            {
                _grid.Cells[i].HasShellDrop = false;
                _grid.Cells[i].ShellDropAmount = 0;
                _grid.Cells[i].IsDriftBottle = false;
                _grid.Cells[i].BottleGlassAmount = 0;
            }
            _grid.IsTerrainDirty = true;
        }

        public int SpawnFromWave(FloodSolver solver, float waveVolume, float bonusMultiplier = 1f)
        {
            ClearAll();
            if (!_state.AreShellsUnlocked) return 0;
            if (solver == null || solver.FloodedCount <= 0) return 0;

            int shellEyeLv = _state.GetUpgradeLevel("shell_eye");
            int rawCount = Mathf.FloorToInt((waveVolume / _db.Balance.WaveShellVolumeDivisor) * (1f + 0.5f * shellEyeLv) * bonusMultiplier);
            rawCount = Mathf.Max(1, rawCount);

            _candidateCells.Clear();
            for (int i = 0; i < solver.FloodedCount; i++)
            {
                int idx = solver.FloodedOrder[i];
                if (!_grid.Cells[idx].IsStandingStructure)
                    _candidateCells.Add(idx);
            }

            if (_candidateCells.Count == 0) return 0;

            int spawnPoints = Mathf.Min(rawCount, Mathf.Min(18, _candidateCells.Count));
            int perDrop = Mathf.Max(1, rawCount / spawnPoints);
            int remainder = rawCount - perDrop * spawnPoints;

            // Shuffle prefix slightly
            for (int i = 0; i < spawnPoints; i++)
            {
                int swap = UnityEngine.Random.Range(i, _candidateCells.Count);
                int tmp = _candidateCells[i];
                _candidateCells[i] = _candidateCells[swap];
                _candidateCells[swap] = tmp;

                int idx = _candidateCells[i];
                _grid.Cells[idx].HasShellDrop = true;
                _grid.Cells[idx].ShellDropAmount = perDrop + (i < remainder ? 1 : 0);
                _grid.Cells[idx].IsDriftBottle = false;
                _grid.Cells[idx].BottleGlassAmount = 0;
                _grid.NotifyCellChanged(idx);
            }

            // Chance to wash ashore a shiny drift bottle containing permanent sea glass!
            int luckyLv = _state.GetUpgradeLevel("lucky_bottle");
            float bottleChance = Mathf.Clamp01(_db.Balance.BaseDriftBottleChance + luckyLv * 0.14f);
            if (_candidateCells.Count > 0 && UnityEngine.Random.value <= bottleChance)
            {
                int bIdx = _candidateCells[0];
                _grid.Cells[bIdx].HasShellDrop = true;
                _grid.Cells[bIdx].IsDriftBottle = true;
                _grid.Cells[bIdx].BottleGlassAmount = 1 + Mathf.Min(4, luckyLv + (bonusMultiplier > 1.2f ? 1 : 0));
                _grid.Cells[bIdx].ShellDropAmount = Mathf.Max(3, perDrop * 2);
                _grid.NotifyCellChanged(bIdx);
            }

            return rawCount;
        }

        public int TrySweepAround(int cx, int cy, int radius = 1)
        {
            if (!_state.AreShellsUnlocked) return 0;
            int bonusR = _state.GetUpgradeLevel("sweep_radius");
            int r = Mathf.Clamp(radius + bonusR, 0, 3);
            int picked = 0;
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (TryPickShell(cx + dx, cy + dy))
                        picked++;
                }
            }
            return picked;
        }

        public bool TryPickShell(int x, int y)
        {
            if (!_grid.InBounds(x, y)) return false;
            int idx = _grid.Index(x, y);
            ref Cell cell = ref _grid.Cells[idx];
            if (!cell.HasShellDrop) return false;

            bool isBottle = cell.IsDriftBottle;
            int glassAmt = cell.BottleGlassAmount;
            int amount = cell.ShellDropAmount;

            OnBeforePickup?.Invoke(idx);

            cell.HasShellDrop = false;
            cell.ShellDropAmount = 0;
            cell.IsDriftBottle = false;
            cell.BottleGlassAmount = 0;

            if (Time.unscaledTime - _lastPickupTime < 1.8f) _comboCount++;
            else _comboCount = 1;
            _lastPickupTime = Time.unscaledTime;

            if (isBottle)
            {
                _state.SeaGlass += glassAmt;
                _state.NotifyChanged();
                _wallet.AddShells(amount, true);
                _grid.NotifyCellChanged(idx);
                OnBottlePicked?.Invoke(idx, glassAmt, amount);
            }
            else
            {
                _wallet.AddShells(amount, true);
                _grid.NotifyCellChanged(idx);
                OnShellPicked?.Invoke(idx, amount, _comboCount);
            }
            return true;
        }
    }
}
