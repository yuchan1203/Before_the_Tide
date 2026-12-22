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
        public event Action<int> OnCoreCastleCollapsed;
        public event Action<int, float> OnStructureDamaged;
        public Func<float> GetExternalDamageMultiplier;

        private static readonly int[] DirX = { 1, -1, 0, 0 };
        private static readonly int[] DirY = { 0, 0, 1, -1 };

        public DamageSystem(GameDesignDatabase db, BeachGrid grid)
        {
            _db = db;
            _grid = grid;
        }

        public void ApplyWaveImpact(FloodSolver solver)
        {
            ApplyWaveImpactScaled(solver, 1f, null, true);
        }

        public void ApplyWaveImpactScaled(
            FloodSolver solver,
            float scale,
            bool[] revealedMask,
            bool collapseTemporary)
        {
            if (solver == null || solver.FloodedCount <= 0) return;
            if (scale <= 0f && !collapseTemporary) return;

            var bal = _db.Balance;
            float finalLevel = solver.FinalLevelCm;

            for (int i = 0; i < _grid.CellCount; i++)
            {
                ref Cell cell = ref _grid.Cells[i];
                if (!cell.IsStandingStructure) continue;

                var bDef = _db.GetBuilding(cell.StructureId);
                bool isFlooded = solver.IsFlooded[i] && (revealedMask == null || revealedMask[i]);
                float eff = cell.EffectiveHeightCm;
                float damage = 0f;

                if (isFlooded && finalLevel > eff)
                {
                    // Overtopped: 3 * (level - ground)
                    damage = bal.OvertopDamageMult * Mathf.Max(0f, finalLevel - cell.BaseGroundCm);
                }
                else
                {
                    // Check adjacency to flooded (and revealed) cell
                    bool touchesFlood = false;
                    bool seaFrontRow = false;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cell.X + DirX[d];
                        int ny = cell.Y + DirY[d];
                        if (!_grid.InBounds(nx, ny)) continue;
                        int nIdx = _grid.Index(nx, ny);
                        if (solver.IsFlooded[nIdx] && (revealedMask == null || revealedMask[nIdx]))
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

                if (scale > 0f && damage > 0f)
                {
                    float reduction = GetProtectionMultiplier(cell.X, cell.Y);
                    if (GetExternalDamageMultiplier != null)
                        reduction *= GetExternalDamageMultiplier();
                    ApplyDamageToCell(i, damage * reduction * scale);
                }

                // One-wave temporary sandbags disappear only when collapseTemporary is true
                if (collapseTemporary && bDef != null && bDef.IsOneWaveTemporary && cell.HasStructure && (isFlooded || damage > 0f))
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
            bool wasCore = cell.IsCoreCastle;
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
            if (wasCore)
                OnCoreCastleCollapsed?.Invoke(idx);
        }

        /// <summary>
        /// Wooden piers protect the 3 cells directly behind them (-35% damage),
        /// and lighthouses grant a protective aura (-40% damage within radius 4).
        /// </summary>
        public float GetProtectionMultiplier(int x, int y)
        {
            float mult = 1f;
            bool hasPierShield = false;
            bool hasLighthouseAura = false;

            for (int i = 0; i < _grid.CellCount; i++)
            {
                ref Cell c = ref _grid.Cells[i];
                if (!c.HasStructure) continue;
                if (!hasPierShield && c.StructureId == "pier")
                {
                    int dy = y - c.Y;
                    int dx = Mathf.Abs(x - c.X);
                    if (dy >= 1 && dy <= 3 && dx <= 1)
                        hasPierShield = true;
                }
                else if (!hasLighthouseAura && c.StructureId == "lighthouse")
                {
                    int d = Mathf.Abs(x - c.X) + Mathf.Abs(y - c.Y);
                    if (d <= 4)
                        hasLighthouseAura = true;
                }
                if (hasPierShield && hasLighthouseAura) break;
            }

            if (hasPierShield) mult *= 0.65f;
            if (hasLighthouseAura) mult *= 0.60f;
            return mult;
        }
    }
}
