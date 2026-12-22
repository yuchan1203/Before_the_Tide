using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    /// <summary>
    /// Bottom tool dock. Buttons are rebuilt only when the set of tools changes; selection and
    /// affordability only restyle them. Costs are icon + number (Docs/09 rule 4-1).
    /// </summary>
    internal sealed class ToolDockView
    {
        private const int CompactFrom = 11;   // from this many tools, names move to the info chip

        private struct CostChip
        {
            public GameObject Go;
            public TextMeshProUGUI Text;
            public double Amount;
            public int Kind;                  // 0 sand, 1 water, 2 shell
        }

        private sealed class Slot
        {
            public string Id;
            public Button Button;
            public Image Face;
            public CanvasGroup Group;
            public UiButtonFeel Feel;
            public readonly List<CostChip> Costs = new List<CostChip>(2);
            public BuildingData Def;
        }

        private static readonly string[] CostIcons = { "sand", "water", "shell" };

        private readonly GameManager _gm;
        private readonly TMP_FontAsset _font;
        private readonly RectTransform _dock;
        private readonly GameObject _info;
        private readonly TextMeshProUGUI _infoText;
        private readonly List<Slot> _slots = new List<Slot>(16);
        private string _hoveredId;

        public ToolDockView(Transform root, GameManager gm, TMP_FontAsset font)
        {
            _gm = gm;
            _font = font;
            _dock = CreateRowPanel("BuildDock", root, new Vector2(0.5f, 0f), new Vector2(0f, 12f), UiTheme.PaperShade, 8, 4f);

            var infoRt = UiBuilderHelper.CreatePanel("ToolInfo", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero, UiTheme.Paper);
            infoRt.pivot = new Vector2(0.5f, 0f);
            _info = infoRt.gameObject;
            var fit = _info.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var lay = _info.AddComponent<HorizontalLayoutGroup>();
            lay.padding = new RectOffset(16, 16, 8, 12);
            _infoText = UiBuilderHelper.CreateText("Text", infoRt, "", font, UiTheme.Caption, UiTheme.Ink);
            _infoText.textWrappingMode = TextWrappingModes.NoWrap;
            _info.GetComponent<Image>().raycastTarget = false;
            _info.SetActive(false);
        }

        public static RectTransform CreateRowPanel(string name, Transform root, Vector2 anchor, Vector2 pos, Color color, int padding, float spacing)
        {
            var panel = UiBuilderHelper.CreatePanel(name, root, anchor, anchor, Vector2.zero, Vector2.zero, color);
            panel.pivot = anchor;
            panel.anchoredPosition = pos;
            var row = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(padding, padding, padding, padding + 2);
            row.spacing = spacing;
            row.childControlWidth = false;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            var fit = panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return panel;
        }

        public void Refresh()
        {
            var order = _gm.GetVisibleToolOrder();
            if (!SameTools(order)) Rebuild(order);
            RefreshSelection();
            RefreshCosts();
        }

        public void RefreshSelection()
        {
            string active = _gm.Run.ActiveToolId;
            foreach (var s in _slots)
            {
                bool on = s.Id == active;
                s.Face.color = on ? UiTheme.Primary : UiTheme.Paper;
                float rest = on ? 1.06f : 1f;
                if (on && !Mathf.Approximately(s.Feel.RestScale, rest)) UiMotion.On(s.Button).Punch(0.10f);
                s.Feel.RestScale = rest;
                s.Feel.Refresh();
            }
            RefreshInfo();
        }

        public void RefreshCosts()
        {
            var w = _gm.Wallet;
            foreach (var s in _slots)
            {
                bool all = true;
                foreach (var c in s.Costs)
                {
                    double have = c.Kind == 0 ? w.Sand : c.Kind == 1 ? w.Water : w.Shells;
                    bool ok = have + 0.0001 >= c.Amount;
                    c.Text.color = ok ? UiTheme.Ink : UiTheme.DangerInk;
                    all &= ok;
                }
                if (s.Def != null && !w.CanAfford(s.Def.BaseSandCost, s.Def.BaseWaterCost, s.Def.BaseShellCost)) all = false;
                s.Group.alpha = all ? 1f : 0.62f;
            }
        }

        private bool SameTools(IReadOnlyList<string> order)
        {
            if (order.Count != _slots.Count) return false;
            for (int i = 0; i < order.Count; i++)
                if (_slots[i].Id != order[i]) return false;
            return true;
        }

        private void Rebuild(IReadOnlyList<string> order)
        {
            bool isUpdate = _slots.Count > 0;
            var known = new HashSet<string>();
            foreach (var s in _slots)
            {
                known.Add(s.Id);
                s.Button.gameObject.SetActive(false);
                Object.Destroy(s.Button.gameObject);
            }
            _slots.Clear();
            _hoveredId = null;

            bool compact = order.Count >= CompactFrom;
            for (int i = 0; i < order.Count; i++)
            {
                var slot = CreateSlot(order[i], i, compact);
                _slots.Add(slot);
                if (isUpdate && !known.Contains(slot.Id)) UiMotion.On(slot.Button).Show(0.05f);
            }
            var infoRt = (RectTransform)_info.transform;
            infoRt.anchoredPosition = new Vector2(0f, compact ? 108f : 124f);
        }

        private Slot CreateSlot(string id, int index, bool compact)
        {
            var def = _gm.Database.GetBuilding(id);
            var btn = UiBuilderHelper.CreateButton("Dock_" + id, _dock, "", _font, UiTheme.Caption, UiTheme.Paper, UiTheme.Ink, () => _gm.SelectTool(id), false);
            var rt = btn.GetComponent<RectTransform>();
            rt.sizeDelta = compact ? new Vector2(64f, 78f) : new Vector2(88f, 94f);

            var slot = new Slot
            {
                Id = id,
                Def = def,
                Button = btn,
                Face = btn.GetComponent<Image>(),
                Feel = btn.GetComponent<UiButtonFeel>(),
                Group = btn.gameObject.AddComponent<CanvasGroup>()
            };

            UiBuilderHelper.CreateIcon(id, btn.transform, compact ? 34f : 36f, new Vector2(0.5f, 1f), new Vector2(0f, compact ? -26f : -26f));

            var label = btn.GetComponentInChildren<TextMeshProUGUI>();
            label.text = compact ? "" : ToolName(id, def);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            bool hasCost = def != null && (def.BaseSandCost > 0 || def.BaseWaterCost > 0 || def.BaseShellCost > 0);
            UiBuilderHelper.SetRect(label.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, hasCost ? 40f : 32f), new Vector2(0f, 20f));

            if (index < 10)
            {
                var key = UiBuilderHelper.CreateText("Hotkey", btn.transform, index == 9 ? "0" : (index + 1).ToString(), _font, UiTheme.Caption, UiTheme.InkSoft, TextAlignmentOptions.TopLeft);
                key.rectTransform.offsetMin = new Vector2(8f, 0f);
                key.rectTransform.offsetMax = new Vector2(0f, -5f);
            }

            if (hasCost) CreateCosts(slot, btn.transform, compact ? 1 : 2);

            var hover = btn.gameObject.AddComponent<ToolHoverProxy>();
            hover.OnHover = over =>
            {
                if (over) _hoveredId = id;
                else if (_hoveredId == id) _hoveredId = null;
                RefreshInfo();
            };
            return slot;
        }

        private void CreateCosts(Slot slot, Transform parent, int maxChips)
        {
            var row = new GameObject("Costs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(parent, false);
            UiBuilderHelper.SetRect((RectTransform)row.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 19f), new Vector2(0f, 18f));
            var lay = row.GetComponent<HorizontalLayoutGroup>();
            lay.childAlignment = TextAnchor.MiddleCenter;
            lay.spacing = 2f;
            lay.childControlWidth = true;
            lay.childControlHeight = true;
            lay.childForceExpandWidth = false;
            lay.childForceExpandHeight = false;

            var d = slot.Def;
            for (int kind = 0; kind < 3 && slot.Costs.Count < maxChips; kind++)
            {
                double amount = kind == 0 ? d.BaseSandCost : kind == 1 ? d.BaseWaterCost : d.BaseShellCost;
                if (amount <= 0) continue;
                var icon = UiBuilderHelper.CreateIcon(CostIcons[kind], row.transform, 16f, new Vector2(0.5f, 0.5f), Vector2.zero);
                if (icon != null)
                {
                    var le = icon.gameObject.AddComponent<LayoutElement>();
                    le.preferredWidth = 16f;
                    le.preferredHeight = 16f;
                }
                var txt = UiBuilderHelper.CreateText("Cost", row.transform, NumberFormat.Format(amount), _font, UiTheme.Caption, UiTheme.Ink);
                txt.textWrappingMode = TextWrappingModes.NoWrap;
                slot.Costs.Add(new CostChip { Go = txt.gameObject, Text = txt, Amount = amount, Kind = kind });
            }
        }

        private void RefreshInfo()
        {
            string id = _hoveredId;
            if (id == null && _slots.Count >= CompactFrom) id = _gm.Run.ActiveToolId;
            Slot slot = id == null ? null : _slots.Find(s => s.Id == id);
            _info.SetActive(slot != null);
            if (slot == null) return;

            string role = slot.Def != null ? slot.Def.RoleSummary
                : id == "dig" ? "모래를 모아요. 같은 곳을 계속 파면 도랑이 돼요"
                : id == "water" ? "물가를 눌러 물을 길어요"
                : "금 간 구조물을 고쳐요";
            string text = $"<size={UiTheme.Body}>{ToolName(id, slot.Def)}</size>   <color=#5E6B75>{role}</color>";
            if (slot.Def != null && slot.Costs.Count > 0)
            {
                var d = slot.Def;
                string cost = "";
                if (d.BaseSandCost > 0) cost += $"  모래 {NumberFormat.Format(d.BaseSandCost)}";
                if (d.BaseWaterCost > 0) cost += $"  물 {NumberFormat.Format(d.BaseWaterCost)}";
                if (d.BaseShellCost > 0) cost += $"  조개 {NumberFormat.Format(d.BaseShellCost)}";
                text += $" {cost}";
            }
            _infoText.text = text;
        }

        private static string ToolName(string id, BuildingData def)
        {
            if (def != null) return def.DisplayName;
            return id == "dig" ? "모래 퍼기" : id == "water" ? "물 긷기" : id == "repair" ? "수리" : id;
        }
    }

    internal sealed class ToolHoverProxy : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public System.Action<bool> OnHover;
        public void OnPointerEnter(PointerEventData e) => OnHover?.Invoke(true);
        public void OnPointerExit(PointerEventData e) => OnHover?.Invoke(false);
    }
}
