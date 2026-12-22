using System;
using System.Collections.Generic;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using BeforeTheTide.UI;
using UnityEngine;

namespace BeforeTheTide.Core
{
    /// <summary>
    /// Handles tool visibility/selection, grid input routing, placement preview updates,
    /// and equipment tool purchasing.
    /// </summary>
    public class ToolInputRouter
    {
        private readonly GameManager _gm;
        private readonly Action<int, string, Color> _emitFloatingText;
        private readonly Action _emitToolChanged;
        private readonly List<string> _visibleToolOrder = new List<string>(16);

        public ToolInputRouter(
            GameManager gm,
            Action<int, string, Color> emitFloatingText,
            Action emitToolChanged)
        {
            _gm = gm;
            _emitFloatingText = emitFloatingText;
            _emitToolChanged = emitToolChanged;
        }

        public void BindInputEvents()
        {
            var input = _gm.GridInput;
            input.OnCellClicked += HandleCellClicked;
            input.OnCellHovered += HandleCellHovered;
            input.OnLineDragCommitted += HandleLineDrag;
            input.OnRightClickCancel += () => SelectTool("dig");
            input.OnHotkeyPressed += HandleHotkey;
            input.OnSkillHotkeyPressed += HandleSkillHotkey;
        }

        public void SelectTool(string toolId)
        {
            if (string.IsNullOrEmpty(toolId)) toolId = "dig";
            _gm.Run.ActiveToolId = toolId;
            _gm.AudioManager?.PlayUiClick();
            _emitToolChanged?.Invoke();
        }

        public IReadOnlyList<string> GetVisibleToolOrder()
        {
            _visibleToolOrder.Clear();
            _visibleToolOrder.Add("dig");
            if (_gm.Run.MoundRevealedThisRun || _gm.State.HasCompletedFirstRun)
                _visibleToolOrder.Add("mound");
            if (_gm.State.IsWaterUnlocked)
            {
                _visibleToolOrder.Add("water");
                _visibleToolOrder.Add("repair");
            }
            foreach (var bDef in _gm.Database.Buildings)
            {
                if (bDef == null || bDef.Id == "mound") continue;
                if (_gm.Build.IsBuildingUnlocked(bDef))
                    _visibleToolOrder.Add(bDef.Id);
            }
            return _visibleToolOrder;
        }

        public bool IsCurrentToolDraggable()
        {
            if (!_gm.State.CanUseDragBuild) return false;
            var b = _gm.Database?.GetBuilding(_gm.Run.ActiveToolId);
            return b != null && b.IsDraggable;
        }

        public bool IsCurrentToolRepeatable()
        {
            if (!_gm.State.CanUseHoldDig) return false;
            return _gm.Run.ActiveToolId == "dig" || _gm.Run.ActiveToolId == "water";
        }

        public bool TryBuyEquipmentTool(string toolId)
        {
            var tool = _gm.Database.GetTool(toolId);
            if (tool == null) return false;
            if (tool.Kind == ToolKind.Sand)
            {
                var cur = _gm.Database.GetTool(_gm.Run.EquippedSandToolId);
                if (cur != null && cur.TierIndex >= tool.TierIndex) return false;
            }
            else
            {
                var cur = _gm.Database.GetTool(_gm.Run.EquippedWaterToolId);
                if (cur != null && cur.TierIndex >= tool.TierIndex) return false;
            }

            if (!_gm.Wallet.TrySpend(0, 0, tool.ShellCost)) return false;
            if (tool.Kind == ToolKind.Sand) _gm.Run.EquippedSandToolId = tool.Id;
            else _gm.Run.EquippedWaterToolId = tool.Id;

            _gm.AudioManager?.PlayConfirm();
            _emitToolChanged?.Invoke();
            return true;
        }

        public void UpdatePlacementPreview()
        {
            var preview = _gm.PlacementPreview;
            var input = _gm.GridInput;
            if (preview == null || input == null) return;

            var run = _gm.Run;
            preview.SetGridVisible(!IsInputBlocked() && _gm.Database.GetBuilding(run.ActiveToolId) != null);
            if (!run.IsPaused && !run.IsSettling && !run.IsInShop && input.PreviewCells.Count > 0)
            {
                bool valid = true;
                string t = run.ActiveToolId;
                if (t != "dig" && t != "water" && t != "repair")
                {
                    var p0 = input.PreviewCells[0];
                    valid = _gm.Build.CanPlace(t, p0.x, p0.y, out var cost, out _)
                        && _gm.Wallet.CanAfford(cost.Sand, cost.Water, cost.Shells);
                }
                else if (t == "water")
                {
                    var p0 = input.PreviewCells[0];
                    valid = _gm.Grid.IsWaterSourceCell(p0.x, p0.y);
                }
                preview.Show(input.PreviewCells, valid);
            }
            else
            {
                preview.HideAll();
            }
        }

        private void HandleHotkey(int slot)
        {
            var order = GetVisibleToolOrder();
            int idx = slot - 1;
            if (idx >= 0 && idx < order.Count)
                SelectTool(order[idx]);
        }

        private void HandleSkillHotkey(int slot)
        {
            if (slot == 1) _gm.TryUseRapidTamp();
            else if (slot == 2) _gm.TryUseWaveBreaker();
        }

        private void HandleCellHovered(int x, int y)
        {
            if (IsInputBlocked()) return;
            if (_gm.State.CanUseSweepPickup && _gm.State.AreShellsUnlocked)
                _gm.Shells.TrySweepAround(x, y, 1);
        }

        private void HandleCellClicked(int x, int y)
        {
            if (IsInputBlocked()) return;
            if (_gm.State.AreShellsUnlocked && _gm.Shells.TryPickShell(x, y)) return;

            string tool = _gm.Run.ActiveToolId;
            if (tool == "dig")
            {
                int idx = _gm.Grid.Index(x, y);
                ref Cell c = ref _gm.Grid.Cells[idx];
                var bal = _gm.Database.Balance;

                if (c.IsStandingStructure)
                {
                    if (c.Hp < c.MaxHp * bal.SmartRepairThreshold)
                    {
                        if (_gm.Repair.TryManualRepair(x, y))
                            return;
                    }
                    else
                    {
                        string upgradeId = null;
                        if (c.StructureId == "mound" && c.IsCoreCastle && _gm.Build.IsBuildingUnlocked(_gm.Database.GetBuilding("tower")))
                        {
                            upgradeId = "tower";
                        }
                        else
                        {
                            var def = _gm.Database.GetBuilding(c.StructureId);
                            if (def != null && def.IsStackable)
                                upgradeId = c.StructureId;
                        }

                        if (!string.IsNullOrEmpty(upgradeId)
                            && _gm.Build.CanPlace(upgradeId, x, y, out var cost, out _)
                            && _gm.Wallet.CanAfford(cost.Sand, cost.Water, cost.Shells))
                        {
                            _gm.Build.TryBuild(upgradeId, x, y, true);
                            return;
                        }
                    }

                    _gm.Harvester.HarvestSand(x, y);
                    return;
                }

                if (_gm.State.IsWaterUnlocked && _gm.Grid.IsWaterSourceCell(x, y))
                {
                    _gm.Harvester.HarvestWater(x, y);
                    return;
                }

                _gm.Harvester.HarvestSand(x, y);
                int count = _gm.Harvester.RecordDigAndCheckTrench(x, y, bal.DigsPerTrenchLevel);
                if (count >= bal.DigsPerTrenchLevel && _gm.Build.CanPlace("trench", x, y, out _, out _))
                {
                    _gm.Harvester.ClearDigCount(idx);
                    _gm.Build.TryBuild("trench", x, y, false);
                }
                return;
            }
            if (tool == "water")
            {
                if (!_gm.State.IsWaterUnlocked) return;
                if (!_gm.Harvester.HarvestWater(x, y))
                {
                    _gm.AudioManager?.PlayError();
                    _emitFloatingText?.Invoke(_gm.Grid.Index(x, y), "물가를 클릭해요!", UiTheme.FloatWater);
                }
                return;
            }
            if (tool == "repair")
            {
                if (!_gm.Repair.TryManualRepair(x, y))
                    _emitFloatingText?.Invoke(_gm.Grid.Index(x, y), "수리할 곳을 눌러요", UiTheme.FloatSand);
                return;
            }

            if (!_gm.Build.TryBuild(tool, x, y, true))
            {
                int idx = _gm.Grid.Index(x, y);
                if (_gm.Repair.CanRepairCell(idx)) _gm.Repair.TryManualRepair(x, y);
            }
        }

        private void HandleLineDrag(List<Vector2Int> cells)
        {
            if (IsInputBlocked()) return;
            _gm.Build.BuildLine(_gm.Run.ActiveToolId, cells);
        }

        private bool IsInputBlocked()
        {
            var run = _gm.Run;
            return run.IsPaused || run.IsSettling || run.IsInShop || run.IsEndingShown;
        }
    }
}
