using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Water
{
    /// <summary>
    /// Simulates natural seepage, sea-connected drain channels, display water smoothing,
    /// and wet sand drying across the beach grid.
    /// </summary>
    public class WaterDrainageSystem
    {
        private readonly GameDesignDatabase _db;
        private readonly BeachGrid _grid;
        private readonly TideClock _clock;
        private readonly GameState _state;

        public WaterDrainageSystem(GameDesignDatabase db, BeachGrid grid, TideClock clock, GameState state)
        {
            _db = db;
            _grid = grid;
            _clock = clock;
            _state = state;
        }

        public void Tick(float dt)
        {
            _grid.UpdateTideSubmersion(_clock.SeaLevelCm);

            int fastDrainLv = _state != null ? _state.GetUpgradeLevel("fast_drain") : 0;
            float drainMult = 1f + 0.35f * fastDrainLv;
            float naturalSeep = _db.Balance.NaturalSeepageCmPerSec * (1f + 0.12f * fastDrainLv);
            float drainBonus = _db.Balance.DrainChannelBonusCmPerSec * drainMult;
            float dryRate = 1f / Mathf.Max(1f, _db.Balance.WetSandDrySec);
            bool anyWetChange = false;

            for (int i = 0; i < _grid.CellCount; i++)
            {
                ref Cell cell = ref _grid.Cells[i];

                if (cell.WaterDepthCm > 0f)
                {
                    float drainRate = naturalSeep;
                    if (cell.StructureId == "drain" && _grid.IsDrainConnectedToSea(cell.X, cell.Y))
                        drainRate += drainBonus;
                    else if (cell.IsTrenchOrDrain && HasConnectedSeaDrainNearby(cell.X, cell.Y))
                        drainRate += drainBonus * 0.7f;

                    cell.WaterDepthCm = Mathf.Max(0f, cell.WaterDepthCm - drainRate * dt);
                }

                // Smoothly relax display water down to actual water depth
                float targetDisplay = cell.IsSubmergedByTide
                    ? Mathf.Max(cell.WaterDepthCm, _clock.SeaLevelCm - cell.CellFloorCm)
                    : cell.WaterDepthCm;
                cell.DisplayWaterDepthCm = Mathf.MoveTowards(cell.DisplayWaterDepthCm, targetDisplay, (naturalSeep * 2.2f + 3f) * dt);

                if (cell.WaterDepthCm <= 0.1f && !cell.IsSubmergedByTide && cell.Y > 0 && cell.Wetness > 0f)
                {
                    float prev = cell.Wetness;
                    cell.Wetness = Mathf.Max(0f, cell.Wetness - dryRate * dt);
                    if (Mathf.Abs(prev - cell.Wetness) > 0.01f) anyWetChange = true;
                }
            }

            if (anyWetChange) _grid.IsTerrainDirty = true;
        }

        private bool HasConnectedSeaDrainNearby(int x, int y)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    int nx = x + dx;
                    int ny = y + dy;
                    if (!_grid.InBounds(nx, ny)) continue;
                    ref Cell nc = ref _grid.Cells[_grid.Index(nx, ny)];
                    if (nc.StructureId == "drain" && _grid.IsDrainConnectedToSea(nx, ny))
                        return true;
                }
            }
            return false;
        }
    }
}
