using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BeforeTheTide.Grid
{
    public class GridInput : MonoBehaviour
    {
        public bool HasHoverCell { get; private set; }
        public int HoverX { get; private set; }
        public int HoverY { get; private set; }
        public bool IsDraggingLine { get; private set; }
        public IReadOnlyList<Vector2Int> PreviewCells => _previewCells;

        public event Action<int, int> OnCellClicked;
        public event Action<int, int> OnCellHovered;
        public event Action<List<Vector2Int>> OnLineDragCommitted;
        public event Action OnRightClickCancel;
        public event Action<int> OnHotkeyPressed;
        public event Action<int> OnSkillHotkeyPressed;

        private BeachGrid _grid;
        private Camera _cam;
        private Func<bool> _isCurrentToolDraggable;
        private Func<bool> _isCurrentToolRepeatable;
        private Func<bool> _isInputBlockedByUi;

        private Vector2Int _dragStart;
        private Vector2Int _dragLastEnd;
        private float _repeatTimer;
        private readonly List<Vector2Int> _previewCells = new List<Vector2Int>(64);

        public void Initialize(
            BeachGrid grid,
            Camera cam,
            Func<bool> isCurrentToolDraggable,
            Func<bool> isCurrentToolRepeatable,
            Func<bool> isInputBlockedByUi)
        {
            _grid = grid;
            _cam = cam;
            _isCurrentToolDraggable = isCurrentToolDraggable;
            _isCurrentToolRepeatable = isCurrentToolRepeatable;
            _isInputBlockedByUi = isInputBlockedByUi;
        }

        private void Update()
        {
            if (_grid == null || _cam == null) return;

            HandleHotkeys();

            var mouse = Mouse.current;
            if (mouse == null) return;

            if (mouse.rightButton.wasPressedThisFrame)
            {
                IsDraggingLine = false;
                _previewCells.Clear();
                OnRightClickCancel?.Invoke();
                return;
            }

            bool blocked = (_isInputBlockedByUi != null && _isInputBlockedByUi())
                        || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());

            if (blocked && !IsDraggingLine)
            {
                HasHoverCell = false;
                _previewCells.Clear();
                return;
            }

            Vector2 screenPos = mouse.position.ReadValue();
            int prevX = HoverX;
            int prevY = HoverY;
            bool wasHover = HasHoverCell;
            if (RaycastBeachCell(screenPos, out int cx, out int cy))
            {
                HasHoverCell = true;
                HoverX = cx;
                HoverY = cy;
                if (!blocked && (!wasHover || prevX != cx || prevY != cy))
                {
                    OnCellHovered?.Invoke(cx, cy);
                }
            }
            else
            {
                HasHoverCell = false;
            }

            bool draggable = _isCurrentToolDraggable != null && _isCurrentToolDraggable();
            bool repeatable = _isCurrentToolRepeatable != null && _isCurrentToolRepeatable();

            if (mouse.leftButton.wasPressedThisFrame && HasHoverCell && !blocked)
            {
                if (draggable)
                {
                    IsDraggingLine = true;
                    _dragStart = new Vector2Int(HoverX, HoverY);
                    _dragLastEnd = _dragStart;
                    FillBresenhamLine(_dragStart, _dragLastEnd, _previewCells);
                }
                else
                {
                    OnCellClicked?.Invoke(HoverX, HoverY);
                    _repeatTimer = 0.22f;
                }
            }
            else if (mouse.leftButton.isPressed && HasHoverCell)
            {
                if (IsDraggingLine)
                {
                    var curEnd = new Vector2Int(HoverX, HoverY);
                    if (curEnd != _dragLastEnd)
                    {
                        _dragLastEnd = curEnd;
                        FillBresenhamLine(_dragStart, _dragLastEnd, _previewCells);
                    }
                }
                else if (repeatable && !blocked)
                {
                    _repeatTimer -= Time.unscaledDeltaTime;
                    if (_repeatTimer <= 0f)
                    {
                        OnCellClicked?.Invoke(HoverX, HoverY);
                        _repeatTimer = 0.16f;
                    }
                }
            }
            else if (mouse.leftButton.wasReleasedThisFrame && IsDraggingLine)
            {
                IsDraggingLine = false;
                if (_previewCells.Count > 0)
                {
                    OnLineDragCommitted?.Invoke(_previewCells);
                }
                _previewCells.Clear();
            }

            if (!IsDraggingLine)
            {
                _previewCells.Clear();
                if (HasHoverCell)
                {
                    _previewCells.Add(new Vector2Int(HoverX, HoverY));
                }
            }
        }

        private void HandleHotkeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                OnRightClickCancel?.Invoke();
                return;
            }
            if (kb.digit1Key.wasPressedThisFrame) OnHotkeyPressed?.Invoke(1);
            else if (kb.digit2Key.wasPressedThisFrame) OnHotkeyPressed?.Invoke(2);
            else if (kb.digit3Key.wasPressedThisFrame) OnHotkeyPressed?.Invoke(3);
            else if (kb.digit4Key.wasPressedThisFrame) OnHotkeyPressed?.Invoke(4);
            else if (kb.digit5Key.wasPressedThisFrame) OnHotkeyPressed?.Invoke(5);
            else if (kb.digit6Key.wasPressedThisFrame) OnHotkeyPressed?.Invoke(6);
            else if (kb.digit7Key.wasPressedThisFrame) OnHotkeyPressed?.Invoke(7);
            else if (kb.digit8Key.wasPressedThisFrame) OnHotkeyPressed?.Invoke(8);
            else if (kb.digit9Key.wasPressedThisFrame) OnHotkeyPressed?.Invoke(9);
            else if (kb.digit0Key.wasPressedThisFrame) OnHotkeyPressed?.Invoke(10);
            else if (kb.zKey.wasPressedThisFrame) OnSkillHotkeyPressed?.Invoke(1);
            else if (kb.xKey.wasPressedThisFrame) OnSkillHotkeyPressed?.Invoke(2);
        }

        private bool RaycastBeachCell(Vector2 screenPos, out int cx, out int cy)
        {
            Ray ray = _cam.ScreenPointToRay(screenPos);
            // Intersect ray with the analytical sloped beach plane: y = SlopeCmPerRow * CmToWorldY * z
            float m = _grid.SlopeCmPerRow * _grid.CmToWorldY;
            float denom = ray.direction.y - m * ray.direction.z;
            if (Mathf.Abs(denom) > 0.0001f)
            {
                float t = (m * ray.origin.z - ray.origin.y) / denom;
                if (t >= 0f)
                {
                    Vector3 hit = ray.origin + ray.direction * t;
                    if (_grid.WorldToCell(hit, out cx, out cy))
                    {
                        return true;
                    }
                }
            }

            // Fallback to Physics raycast (handles deep trenches)
            if (Physics.Raycast(ray, out RaycastHit hitInfo, 150f))
            {
                return _grid.WorldToCell(hitInfo.point, out cx, out cy);
            }

            cx = -1;
            cy = -1;
            return false;
        }

        private void FillBresenhamLine(Vector2Int a, Vector2Int b, List<Vector2Int> output)
        {
            output.Clear();
            int x0 = a.x, y0 = a.y;
            int x1 = b.x, y1 = b.y;
            int dx = Mathf.Abs(x1 - x0);
            int dy = Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int err = dx - dy;

            int safety = 128;
            while (safety-- > 0)
            {
                if (_grid.InBounds(x0, y0) && _grid.IsActiveCell(x0, y0))
                {
                    output.Add(new Vector2Int(x0, y0));
                }
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 > -dy) { err -= dy; x0 += sx; }
                if (e2 < dx) { err += dx; y0 += sy; }
            }
        }
    }
}
