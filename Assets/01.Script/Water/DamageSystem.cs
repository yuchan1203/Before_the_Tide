using System;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Water
{
    public class DamageSystem
    {
        private readonly GameDesignDatabase _db;
        private readonly BeachGrid _grid;

        public event Action<int, string> OnStructureCollapsed; // cellIndex, oldStructureId
        public event Action<int, float> OnStructureDamaged;

        private static readonly int[] DirX = { 1, -1, 0, 0 };
        private static readonly int[] DirY = { 0, 0, 1, -1 };

        public DamageSystem(GameDesignDatabase db, BeachGrid grid)
        {
            _db = db;
            _grid = grid;
        }

        public void ApplyWaveImpact(FloodSolver solver)
        {
            if (solver == null || solver.FloodedCount <= 0) return;
            var bal = _db.Balance;
            float finalLevel = solver.FinalLevelCm;

            for (int i = 0; i < _grid.CellCount; i++)
            {
                ref Cell cell = ref _grid.Cells[i];
                if (!cell.IsStandingStructure) continue;

                var bDef = _db.GetBuilding(cell.StructureId);
                bool isFlooded = solver.IsFlooded[i];
                float eff = cell.EffectiveHeightCm;
                float damage = 0f;

                if (isFlooded && finalLevel > eff)
                {
                    // Overtopped: 3 * (level - ground)
                    damage = bal.OvertopDamageMult * Mathf.Max(0f, finalLevel - cell.BaseGroundCm);
                }
                else
                {
                    // Check adjacency to flooded cell
                    bool touchesFlood = false;
                    bool seaFrontRow = false;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cell.X + DirX[d];
                        int ny = cell.Y + DirY[d];
                        if (!_grid.InBounds(nx, ny)) continue;
                        int nIdx = _grid.Index(nx, ny);
                        if (solver.IsFlooded[nIdx])
                        {
                            touchesFlood = true;
                            if (ny < cell.Y) seaFrontRow = true;
                        }
                    }

                    if (touchesFlood)
                    {
                        float mult = seaFrontRow ? bal.AdjacentDamageMult * bal.FrontRowAdjacentMult : bal.AdjacentDamageMult;
                        damage = mult * Mathf.Max(0f, finalLevel - cell.BaseGroundCm);
                    }
                }

                if (damage > 0f)
                {
                    ApplyDamageToCell(i, damage);
                }

                // One-wave temporary sandbags disappear after taking wave impact
                if (bDef != null && bDef.IsOneWaveTemporary && cell.HasStructure && (isFlooded || damage > 0f))
                {
                    CollapseCell(i);
                }
            }
        }

        public void TickStandingWaterDamage(float dt)
        {
            float mult = _db.Balance.StandingWaterDamagePerSec;
            for (int i = 0; i < _grid.CellCount; i++)
            {
                ref Cell cell = ref _grid.Cells[i];
                if (cell.IsStandingStructure && cell.WaterDepthCm > 0.25f)
                {
                    ApplyDamageToCell(i, mult * cell.WaterDepthCm * dt);
                }
            }
        }

        public void ApplyDamageToCell(int idx, float amount)
        {
            ref Cell cell = ref _grid.Cells[idx];
            if (!cell.IsStandingStructure || amount <= 0f) return;

            cell.Hp = Mathf.Max(0f, cell.Hp - amount);
            OnStructureDamaged?.Invoke(idx, amount);
            if (cell.Hp <= 0.01f)
            {
                CollapseCell(idx);
            }
        }

        public void CollapseCell(int idx)
        {
            ref Cell cell = ref _grid.Cells[idx];
            if (!cell.HasStructure) return;

            string oldId = cell.StructureId;
            float oldHeight = Mathf.Max(0f, cell.StructureHeightCm);
            cell.StructureId = null;
            cell.StructureLevel = 0;
            cell.StructureHeightCm = 0f;
            cell.Hp = 0f;
            cell.MaxHp = 0f;
            cell.HasFlag = false;
            if (oldHeight > 0f)
            {
                cell.HasRuins = true;
                cell.RuinsHeightCm = oldHeight * _db.Balance.RuinsHeightRatio;
            }
            _grid.NotifyCellChanged(idx);
            OnStructureCollapsed?.Invoke(idx, oldId);
        }
    }
}
