using System;
using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Build
{
    public struct BuildCost
    {
        public double Sand;
        public double Water;
        public double Shells;
        public int WaterDistance;
        public bool IsRebuildDiscount;
        public int TargetLevel;
    }

    public class BuildSystem
    {
        private readonly GameDesignDatabase _db;
        private readonly GameState _state;
        private readonly RunState _runState;
        private readonly BeachGrid _grid;
        private readonly Wallet _wallet;
        private readonly Func<int> _getGrandmaCount;

        public event Action<int, string, int> OnBuilt; // idx, structureId, newLevel
        public event Action<int> OnFlagPlaced;
        public event Action<int, string> OnBuildRejected;

        private static readonly int[] AdjX = { 1, -1, 0, 0 };
        private static readonly int[] AdjY = { 0, 0, 1, -1 };

        public BuildSystem(
            GameDesignDatabase db,
            GameState state,
            RunState runState,
            BeachGrid grid,
            Wallet wallet,
            Func<int> getGrandmaCount)
        {
            _db = db;
            _state = state;
            _runState = runState;
            _grid = grid;
            _wallet = wallet;
            _getGrandmaCount = getGrandmaCount;
        }

        public bool IsBuildingUnlocked(BuildingData def)
        {
            if (def == null) return false;
            if (def.Id == "mound") return true;
            if (!string.IsNullOrEmpty(def.UnlockUpgradeId))
            {
                return _state.GetUpgradeLevel(def.UnlockUpgradeId) > 0;
            }
            return _state.HighestUnlockedStage >= def.UnlockTide;
        }

        public int GetMaxLevel(BuildingData def)
        {
            if (def == null) return 1;
            int max = def.BaseMaxLevel;
            if (def.FoundationScalesMaxLevel)
            {
                max += _state.GetUpgradeLevel("foundation");
            }
            return max;
        }

        public float GetDurabilityMultiplier()
        {
            int wetLv = _state.GetUpgradeLevel("wet_sand_secret");
            int grandma = _getGrandmaCount != null ? _getGrandmaCount() : 0;
            return Mathf.Pow(1.25f, wetLv) * (1f + 0.15f * grandma);
        }

        public bool CanPlace(string buildingId, int x, int y, out BuildCost cost, out string reason)
        {
            cost = default;
            reason = "";
            var def = _db.GetBuilding(buildingId);
            if (def == null) { reason = "알 수 없는 구조물"; return false; }
            if (!_grid.InBounds(x, y) || !_grid.IsActiveCell(x, y)) { reason = "잠긴 구역"; return false; }
            if (!IsBuildingUnlocked(def)) { reason = "잠김"; return false; }

            ref Cell cell = ref _grid.Cells[_grid.Index(x, y)];

            if (def.IsFlagAttachment)
            {
                if (cell.StructureId != "tower" || cell.HasFlag)
                {
                    reason = "성탑 위에만 꽂을 수 있어요";
                    return false;
                }
                cost.Shells = def.BaseShellCost;
                cost.TargetLevel = 1;
                return true;
            }

            if (def.Id == "trench")
            {
                if (cell.IsStandingStructure) { reason = "구조물이 있어요"; return false; }
                if (cell.DisplayWaterDepthCm >= _db.Balance.BuildBlockWaterDepthCm) { reason = "물에 잠겼어요"; return false; }
                if (cell.StructureId == "trench" && cell.StructureLevel >= GetMaxLevel(def))
                {
                    reason = "최대 깊이예요";
                    return false;
                }
                if (cell.StructureId == "drain") { reason = "배수로가 있어요"; return false; }
                cost.TargetLevel = cell.StructureId == "trench" ? cell.StructureLevel + 1 : 1;
                return true;
            }

            if (def.IsDrain)
            {
                if (cell.IsStandingStructure) { reason = "구조물이 있어요"; return false; }
                if (cell.StructureId == "drain") { reason = "이미 배수로예요"; return false; }
                cost.Shells = def.BaseShellCost;
                cost.TargetLevel = 1;
                return true;
            }

            if (def.IsShellDecor)
            {
                if (cell.HasStructure) { reason = "빈 모래에 놓아요"; return false; }
                cost.Shells = def.BaseShellCost;
                cost.TargetLevel = 1;
                return true;
            }

            float blockDepth = _db.Balance.BuildBlockWaterDepthCm;
            if (cell.WaterDepthCm >= blockDepth || cell.DisplayWaterDepthCm >= blockDepth)
            {
                reason = "물에 잠긴 칸이에요";
                return false;
            }

            // Stackable standing structures (tower, seawall)
            int maxLv = GetMaxLevel(def);
            if (cell.HasStructure && cell.StructureId != "trench")
            {
                if (def.IsStackable && cell.StructureId == def.Id)
                {
                    if (cell.StructureLevel >= maxLv)
                    {
                        reason = $"최대 {maxLv}층";
                        return false;
                    }
                    cost = ComputeLevelCost(def, x, y, cell.StructureLevel + 1, false);
                    return true;
                }
                // Allow upgrading core mound directly to tower
                if (def.Id == "tower" && cell.StructureId == "mound" && cell.IsCoreCastle)
                {
                    cost = ComputeLevelCost(def, x, y, 1, false);
                    return true;
                }
                reason = "이미 지어졌어요";
                return false;
            }

            cost = ComputeLevelCost(def, x, y, 1, cell.HasRuins);
            return true;
        }

        private BuildCost ComputeLevelCost(BuildingData def, int x, int y, int targetLevel, bool ruinsDiscount)
        {
            int d = def.BaseWaterCost > 0.0 ? _grid.GetDistanceToNearestWater(x, y) : 0;
            double sand = def.BaseSandCost * Math.Pow(def.SandCostGrowth, targetLevel - 1);
            double water = _db.CalculateWaterDistanceCost(def.BaseWaterCost * Math.Pow(def.WaterCostGrowth, targetLevel - 1), d);
            double shells = def.BaseShellCost;

            if (ruinsDiscount)
            {
                sand *= _db.Balance.RuinsRebuildCostRatio;
                water *= _db.Balance.RuinsRebuildCostRatio;
                shells *= _db.Balance.RuinsRebuildCostRatio;
            }

            return new BuildCost
            {
                Sand = Math.Ceiling(sand),
                Water = Math.Ceiling(water),
                Shells = Math.Ceiling(shells),
                WaterDistance = d,
                IsRebuildDiscount = ruinsDiscount,
                TargetLevel = targetLevel
            };
        }

        public bool TryBuild(string buildingId, int x, int y, bool allowToolBonus = true)
        {
            if (!CanPlace(buildingId, x, y, out BuildCost cost, out string reason))
            {
                if (!string.IsNullOrEmpty(reason) && _grid.InBounds(x, y))
                    OnBuildRejected?.Invoke(_grid.Index(x, y), reason);
                return false;
            }

            var def = _db.GetBuilding(buildingId);
            int idx = _grid.Index(x, y);
            ref Cell cell = ref _grid.Cells[idx];

            if (def.IsFlagAttachment)
                return TryPlaceFlag(idx, ref cell, cost);

            if (def.Id == "trench")
                return TryDigTrenchWithBonus(def, x, y, idx, allowToolBonus);

            if (!_wallet.TrySpend(cost.Sand, cost.Water, cost.Shells)) return false;

            bool wasTrench = cell.StructureId == "trench";
            bool isNewStructure = !cell.HasStructure || wasTrench || (def.Id == "tower" && cell.StructureId == "mound" && cell.IsCoreCastle);
            if (wasTrench)
            {
                cell.WaterDepthCm = 0f;
                cell.DisplayWaterDepthCm = 0f;
            }
            cell.StructureId = def.Id;
            cell.StructureLevel = cost.TargetLevel;
            cell.HasRuins = false;
            cell.RuinsHeightCm = 0f;

            ApplyStructureStats(def, ref cell, isNewStructure);

            if (def.Id == "tower")
            {
                _runState.TutorialBuiltTower = true;
                RecordTowerFloor(cell.StructureLevel);
                if (allowToolBonus)
                    TryApplyTowerDoubleFloorBonus(def, x, y, ref cell);
            }
            else if (def.Id == "lighthouse")
            {
                _state.EverBuiltLighthouse = true;
                _state.NotifyChanged();
            }

            _grid.NotifyCellChanged(idx);
            OnBuilt?.Invoke(idx, def.Id, cell.StructureLevel);
            return true;
        }

        private bool TryPlaceFlag(int idx, ref Cell cell, BuildCost cost)
        {
            if (!_wallet.TrySpend(0, 0, cost.Shells)) return false;
            cell.HasFlag = true;
            _grid.NotifyCellChanged(idx);
            OnFlagPlaced?.Invoke(idx);
            return true;
        }

        private bool TryDigTrenchWithBonus(BuildingData def, int x, int y, int idx, bool allowToolBonus)
        {
            ApplyTrenchDig(def, idx);
            if (!allowToolBonus) return true;

            var sandTool = _db.GetTool(_runState.EquippedSandToolId);
            if (sandTool == null || !sandTool.TrenchDoubleCell) return true;

            for (int d = 0; d < 4; d++)
            {
                int nx = x + AdjX[d];
                int ny = y + AdjY[d];
                if (CanPlace("trench", nx, ny, out _, out _))
                {
                    ApplyTrenchDig(def, _grid.Index(nx, ny));
                    break;
                }
            }
            return true;
        }

        private void ApplyStructureStats(BuildingData def, ref Cell cell, bool isNewStructure)
        {
            if (def.IsDrain)
            {
                cell.StructureHeightCm = def.HeightPerLevelCm; // negative
                cell.Hp = 999f;
                cell.MaxHp = 999f;
                return;
            }
            if (def.IsShellDecor)
            {
                cell.StructureHeightCm = 0f;
                cell.Hp = 999f;
                cell.MaxHp = 999f;
                return;
            }

            cell.StructureHeightCm = def.HeightPerLevelCm * cell.StructureLevel;
            float newMaxHp = def.HpPerLevel * cell.StructureLevel * GetDurabilityMultiplier();
            if (isNewStructure)
            {
                cell.MaxHp = newMaxHp;
                cell.Hp = newMaxHp;
                _runState.TotalBuiltCount++;
            }
            else
            {
                float gain = newMaxHp - cell.MaxHp;
                cell.MaxHp = newMaxHp;
                cell.Hp = Mathf.Min(newMaxHp, cell.Hp + Mathf.Max(def.HpPerLevel, gain));
            }
        }

        private void TryApplyTowerDoubleFloorBonus(BuildingData def, int x, int y, ref Cell cell)
        {
            var waterTool = _db.GetTool(_runState.EquippedWaterToolId);
            if (waterTool == null || !waterTool.TowerDoubleFloor || cell.StructureLevel >= GetMaxLevel(def))
                return;

            var extraCost = ComputeLevelCost(def, x, y, cell.StructureLevel + 1, false);
            if (!_wallet.TrySpend(extraCost.Sand, extraCost.Water, extraCost.Shells))
                return;

            cell.StructureLevel++;
            cell.StructureHeightCm = def.HeightPerLevelCm * cell.StructureLevel;
            float boostMax = def.HpPerLevel * cell.StructureLevel * GetDurabilityMultiplier();
            float delta = boostMax - cell.MaxHp;
            cell.MaxHp = boostMax;
            cell.Hp = Mathf.Min(boostMax, cell.Hp + Mathf.Max(def.HpPerLevel, delta));
            RecordTowerFloor(cell.StructureLevel);
        }

        private void ApplyTrenchDig(BuildingData def, int idx)
        {
            ref Cell cell = ref _grid.Cells[idx];
            int deepLv = _state.GetUpgradeLevel("deep_trench");
            cell.StructureId = def.Id;
            cell.StructureLevel = cell.StructureLevel + 1;
            cell.StructureHeightCm = (def.HeightPerLevelCm - 5f * deepLv) * cell.StructureLevel; // negative
            cell.HasRuins = false;
            cell.RuinsHeightCm = 0f;
            cell.Hp = 999f;
            cell.MaxHp = 999f;
            _wallet.AddSand(def.DigSandReward + deepLv * 4.0, true);
            _grid.NotifyCellChanged(idx);
            OnBuilt?.Invoke(idx, def.Id, cell.StructureLevel);
        }

        private void RecordTowerFloor(int floor)
        {
            if (floor > _runState.MaxTowerFloorThisRun) _runState.MaxTowerFloorThisRun = floor;
            if (floor > _state.EverMaxTowerFloor)
            {
                _state.EverMaxTowerFloor = floor;
                _state.NotifyChanged();
            }
        }

        public int BuildLine(string buildingId, List<Vector2Int> cells)
        {
            if (cells == null || cells.Count == 0) return 0;
            int built = 0;
            for (int i = 0; i < cells.Count; i++)
            {
                if (TryBuild(buildingId, cells[i].x, cells[i].y, i == 0))
                    built++;
            }
            return built;
        }
    }
}
