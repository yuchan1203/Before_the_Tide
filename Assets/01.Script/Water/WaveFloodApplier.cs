using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Water
{
    internal struct WaveDefenseSummary
    {
        public float FrontDefenseCm;
        public bool StoppedByVolume;
        public bool StoppedByHeight;
        public int OvertoppedCount;
    }

    /// <summary>
    /// Projects FloodSolver results onto the beach grid (preview markers, surge reveal,
    /// retained water, flatten wash) and evaluates front-line defense and weak spots.
    /// </summary>
    internal sealed class WaveFloodApplier
    {
        private static readonly int[] AdjX = { 1, -1, 0, 0 };
        private static readonly int[] AdjY = { 0, 0, 1, -1 };

        private readonly BeachGrid _grid;
        private readonly FloodSolver _solver;

        public WaveFloodApplier(BeachGrid grid, FloodSolver solver)
        {
            _grid = grid;
            _solver = solver;
        }

        public static int FindWeakSpotCell(BeachGrid grid, FloodSolver solver)
        {
            if (grid == null || solver == null) return -1;
            int bestIdx = -1;
            float bestEff = float.MaxValue;
            int bestY = int.MaxValue;
            for (int i = 0; i < solver.FloodedCount; i++)
            {
                int idx = solver.FloodedOrder[i];
                ref Cell c = ref grid.Cells[idx];
                if (!c.IsStandingStructure) continue;
                float eff = c.EffectiveHeightCm;
                if (solver.FinalLevelCm <= eff) continue;
                if (eff < bestEff - 0.001f || (Mathf.Abs(eff - bestEff) <= 0.001f && c.Y < bestY))
                {
                    bestEff = eff;
                    bestY = c.Y;
                    bestIdx = idx;
                }
            }
            return bestIdx;
        }

        public void ApplyPreview(float seaLevelCm, WaveSpec spec, out int maxFloodedRow, out int weakSpotIndex)
        {
            _grid.UpdateTideSubmersion(seaLevelCm);
            _solver.Solve(_grid, seaLevelCm, spec.HeightCm, spec.Volume, true);

            maxFloodedRow = _grid.ActiveMinY;
            _grid.ClearWavePreview();
            for (int i = 0; i < _solver.FloodedCount; i++)
            {
                int idx = _solver.FloodedOrder[i];
                int y = _grid.Cells[idx].Y;
                if (y > maxFloodedRow) maxFloodedRow = y;
                _grid.Cells[idx].PreviewFlooded = true;
                if (_solver.IsEdge[idx])
                    _grid.Cells[idx].PreviewEdge = true;
            }

            weakSpotIndex = FindWeakSpotCell(_grid, _solver);
            if (weakSpotIndex >= 0)
                _grid.Cells[weakSpotIndex].PreviewWeakSpot = true;
            _grid.IsTerrainDirty = true;
        }

        public int ResolveLiveSurge(float seaLevelCm, WaveSpec spec)
        {
            _solver.Solve(_grid, seaLevelCm, spec.HeightCm, spec.Volume, true);
            int maxFloodedRow = _grid.ActiveMinY;
            for (int i = 0; i < _solver.FloodedCount; i++)
            {
                int y = _grid.Cells[_solver.FloodedOrder[i]].Y;
                if (y > maxFloodedRow) maxFloodedRow = y;
            }
            return maxFloodedRow;
        }

        public void RevealSurgeUpTo(bool[] revealedMask, float revealRatio)
        {
            int targetReveal = Mathf.RoundToInt(_solver.FloodedCount * Mathf.Clamp01(revealRatio));
            for (int k = 0; k < targetReveal && k < _solver.FloodedCount; k++)
            {
                int idx = _solver.FloodedOrder[k];
                if (revealedMask != null) revealedMask[idx] = true;
                ref Cell cell = ref _grid.Cells[idx];
                float d = Mathf.Max(1.5f, _solver.CellWaterDepthCm[idx]);
                if (d > cell.DisplayWaterDepthCm) cell.DisplayWaterDepthCm = d;
                cell.Wetness = 1f;
            }
            _grid.IsTerrainDirty = true;
        }

        public void CommitFloodWater()
        {
            for (int i = 0; i < _solver.FloodedCount; i++)
            {
                int idx = _solver.FloodedOrder[i];
                ref Cell cell = ref _grid.Cells[idx];
                float d = _solver.CellWaterDepthCm[idx];
                float retain = cell.IsTrenchOrDrain ? 1.0f : 0.45f;
                cell.WaterDepthCm = Mathf.Max(cell.WaterDepthCm, d * retain);
                cell.DisplayWaterDepthCm = Mathf.Max(cell.DisplayWaterDepthCm, d);
                cell.Wetness = 1f;
            }
            _grid.IsTerrainDirty = true;
        }

        public void ApplyFlattenStep(float dt, float normalizedProgress)
        {
            for (int i = 0; i < _grid.CellCount; i++)
            {
                ref Cell cell = ref _grid.Cells[i];
                cell.Wetness = Mathf.Lerp(cell.Wetness, 1f, dt * 2.5f);
                if (normalizedProgress > 0.55f)
                    cell.DisplayWaterDepthCm = Mathf.Lerp(cell.DisplayWaterDepthCm, 0f, dt * 3f);
            }
            _grid.IsTerrainDirty = true;
        }

        public WaveDefenseSummary EvaluateDefenseSummary()
        {
            int overtoppedCount = 0;
            float minDefense = float.MaxValue;

            for (int i = 0; i < _solver.FloodedCount; i++)
            {
                int idx = _solver.FloodedOrder[i];
                ref Cell c = ref _grid.Cells[idx];
                if (c.IsStandingStructure)
                {
                    float eff = c.EffectiveHeightCm;
                    if (_solver.FinalLevelCm > eff)
                        overtoppedCount++;
                    if (eff < minDefense)
                        minDefense = eff;
                }
                if (_solver.IsEdge[idx])
                    UpdateMinAdjacentDefense(c.X, c.Y, ref minDefense);
            }

            return new WaveDefenseSummary
            {
                FrontDefenseCm = minDefense < float.MaxValue ? minDefense : 0f,
                StoppedByVolume = _solver.StoppedByVolume,
                StoppedByHeight = _solver.StoppedByHeight,
                OvertoppedCount = overtoppedCount
            };
        }

        private void UpdateMinAdjacentDefense(int x, int y, ref float minDefense)
        {
            for (int d = 0; d < 4; d++)
            {
                int nx = x + AdjX[d];
                int ny = y + AdjY[d];
                if (!_grid.InBounds(nx, ny)) continue;
                int nIdx = _grid.Index(nx, ny);
                if (_solver.IsFlooded[nIdx]) continue;
                ref Cell nc = ref _grid.Cells[nIdx];
                if (!nc.IsStandingStructure) continue;
                float eff = nc.EffectiveHeightCm;
                if (eff < minDefense)
                    minDefense = eff;
            }
        }
    }
}
