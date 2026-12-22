using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    /// <summary>
    /// Helper and equipment shop on the right edge. Rows are restyled in place: rebuilding them on a timer
    /// swallowed clicks that straddled a rebuild.
    /// </summary>
    public class RightDrawerController : MonoBehaviour
    {
        private const float Width = 304f;
        private const float RowHeight = 60f;

        private sealed class Row
        {
            public Button Button;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Desc;
            public TextMeshProUGUI Cost;
            public Image CostIcon;
            public CanvasGroup Group;
        }

        private GameManager _gm;
        private TMP_FontAsset _font;
        private GameObject _root;
        private UiMotion _tab;
        private UiMotion _card;
        private RectTransform _cardRt;
        private Button _helperTab;
        private Button _equipTab;
        private GameObject _helperList;
        private GameObject _equipList;
        private readonly Dictionary<string, Row> _helperRows = new Dictionary<string, Row>();
        private readonly Dictionary<string, Row> _equipRows = new Dictionary<string, Row>();
        private bool _expanded;
        private bool _showEquip;
        private bool _couldAfford;
        private float _refreshTimer;

        public void Build(Transform root, GameManager gm, TMP_FontAsset font)
        {
            _gm = gm;
            _font = font;

            _root = new GameObject("RightDrawer", typeof(RectTransform));
            _root.transform.SetParent(root, false);
            var rt = _root.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-16, -76);
            rt.sizeDelta = new Vector2(Width, 0);

            var tabBtn = UiBuilderHelper.CreateButton("DrawerTab", _root.transform, "일꾼 / 장비", _font, UiTheme.Body, UiTheme.Paper, UiTheme.Ink, ToggleExpanded);
            var tabRt = tabBtn.GetComponent<RectTransform>();
            UiBuilderHelper.SetRect(tabRt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-70, -24), new Vector2(140, 48));
            _tab = UiMotion.On(tabBtn);

            _cardRt = UiBuilderHelper.CreatePanel("DrawerCard", _root.transform, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero, UiTheme.PaperShade);
            _cardRt.pivot = new Vector2(1f, 1f);
            _cardRt.anchoredPosition = new Vector2(0f, -56f);
            _card = UiMotion.On(_cardRt);

            _helperTab = UiBuilderHelper.CreateButton("TabHelpers", _cardRt, "일꾼", _font, UiTheme.Body, UiTheme.Paper, UiTheme.Ink, () => SwitchTab(false));
            UiBuilderHelper.SetRect(_helperTab.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(3, -30), new Vector2(-14, 44));
            _equipTab = UiBuilderHelper.CreateButton("TabEquip", _cardRt, "장비", _font, UiTheme.Body, UiTheme.Paper, UiTheme.Ink, () => SwitchTab(true));
            UiBuilderHelper.SetRect(_equipTab.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(-3, -30), new Vector2(-14, 44));

            _helperList = CreateList("HelperList");
            _equipList = CreateList("EquipList");
            _cardRt.gameObject.SetActive(false);
            Rebuild();
            SwitchTab(false);
        }

        private GameObject CreateList(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(_cardRt, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(8, 10);
            rt.offsetMax = new Vector2(-8, -60);
            var lay = go.GetComponent<VerticalLayoutGroup>();
            lay.spacing = 4f;
            lay.childControlHeight = false;
            lay.childControlWidth = true;
            lay.childForceExpandHeight = false;
            lay.childForceExpandWidth = true;
            return go;
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.SetActive(visible);
        }

        public void Collapse()
        {
            _expanded = false;
            if (_cardRt != null) _cardRt.gameObject.SetActive(false);
        }

        private void ToggleExpanded()
        {
            _expanded = !_expanded;
            if (!_expanded)
            {
                _card.Hide();
                return;
            }
            SwitchTab(_gm.State.IsEquipmentUnlocked && (!_gm.State.AreHelpersUnlocked || _showEquip));
            _card.Show();
        }

        private void SwitchTab(bool equip)
        {
            _showEquip = equip;
            _helperList.SetActive(!equip);
            _equipList.SetActive(equip);
            _helperTab.gameObject.SetActive(_gm.State.AreHelpersUnlocked);
            _equipTab.gameObject.SetActive(_gm.State.IsEquipmentUnlocked);
            _helperTab.GetComponent<Image>().color = equip ? UiTheme.Paper : UiTheme.Primary;
            _equipTab.GetComponent<Image>().color = equip ? UiTheme.Primary : UiTheme.Paper;
            RefreshHelpers();
            RefreshEquipment();
            FitCard();
        }

        private void FitCard()
        {
            var rows = _showEquip ? _equipRows : _helperRows;
            int n = 0;
            foreach (var r in rows.Values) if (r.Button.gameObject.activeSelf) n++;
            _cardRt.sizeDelta = new Vector2(0f, 70f + Mathf.Max(1, n) * (RowHeight + 4f));
        }

        /// <summary>Add rows for anything newly unlocked, then restyle.</summary>
        public void Rebuild()
        {
            if (_gm == null || _helperList == null) return;
            foreach (var h in _gm.Database.Helpers)
            {
                if (_helperRows.ContainsKey(h.Id) || !_gm.HelperSystem.IsUnlocked(h)) continue;
                string id = h.Id;
                _helperRows[id] = CreateRow(_helperList.transform, "Helper_" + id, () => BuyHelper(id));
            }
            foreach (var t in _gm.Database.Tools)
            {
                if (t.ShellCost <= 0 || _equipRows.ContainsKey(t.Id)) continue;
                string id = t.Id;
                _equipRows[id] = CreateRow(_equipList.transform, "Equip_" + id, () => BuyEquipment(id));
            }
            if (_helperTab != null) SwitchTab(_showEquip);
        }

        private void BuyHelper(string id)
        {
            bool ten = Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
            bool ok = _gm.HelperSystem.TryBuy(id, ten ? 10 : 1);
            React(_helperRows[id], ok, true);
            RefreshHelpers();
        }

        private void BuyEquipment(string id)
        {
            bool ok = _gm.TryBuyEquipmentTool(id);
            React(_equipRows[id], ok, false);   // the buy itself already plays the confirm sound
            RefreshEquipment();
            FitCard();
        }

        private void React(Row row, bool ok, bool playConfirm)
        {
            var motion = UiMotion.On(row.Button);
            if (ok)
            {
                motion.Punch(0.08f);
                if (playConfirm) _gm.AudioManager?.PlayConfirm();
            }
            else
            {
                motion.Shake();
                _gm.AudioManager?.PlayError();
            }
        }

        private Row CreateRow(Transform parent, string name, UnityEngine.Events.UnityAction onClick)
        {
            var btn = UiBuilderHelper.CreateButton(name, parent, "", _font, UiTheme.Body, UiTheme.Paper, UiTheme.Ink, onClick, false);
            btn.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, RowHeight);
            var row = new Row { Button = btn, Group = btn.gameObject.AddComponent<CanvasGroup>() };

            row.Name = btn.GetComponentInChildren<TextMeshProUGUI>();
            row.Name.alignment = TextAlignmentOptions.TopLeft;
            row.Name.rectTransform.offsetMin = new Vector2(12f, 0f);
            row.Name.rectTransform.offsetMax = new Vector2(-88f, -7f);
            row.Name.textWrappingMode = TextWrappingModes.NoWrap;
            row.Desc = UiBuilderHelper.CreateText("Desc", btn.transform, "", _font, UiTheme.Caption, UiTheme.InkSoft, TextAlignmentOptions.BottomLeft);
            row.Desc.rectTransform.offsetMin = new Vector2(12f, 11f);
            row.Desc.rectTransform.offsetMax = new Vector2(-88f, 0f);
            row.Desc.textWrappingMode = TextWrappingModes.NoWrap;
            row.Cost = UiBuilderHelper.CreateText("Cost", btn.transform, "", _font, UiTheme.Body, UiTheme.Ink, TextAlignmentOptions.MidlineRight);
            row.Cost.rectTransform.offsetMin = new Vector2(180f, 6f);
            row.Cost.rectTransform.offsetMax = new Vector2(-12f, 0f);
            row.CostIcon = UiBuilderHelper.CreateIcon("shell", btn.transform, 20f, new Vector2(1f, 0.5f), new Vector2(-76f, 3f));
            return row;
        }

        private static void Style(Row row, string name, string desc, string cost, bool isPrice, bool canBuy)
        {
            if (row.Name.text != name) row.Name.text = name;
            if (row.Desc.text != desc) row.Desc.text = desc;
            if (row.Cost.text != cost) row.Cost.text = cost;
            row.Cost.color = isPrice && !canBuy ? UiTheme.DangerInk : UiTheme.Ink;
            row.Cost.fontSize = isPrice ? UiTheme.Body : UiTheme.Caption;
            if (row.CostIcon != null) row.CostIcon.enabled = isPrice;
            row.Group.alpha = canBuy || !isPrice ? 1f : 0.66f;
        }

        public void RefreshHelpers()
        {
            if (_gm == null || _gm.HelperSystem == null) return;
            bool any = false;
            foreach (var h in _gm.Database.Helpers)
            {
                if (!_helperRows.TryGetValue(h.Id, out var row)) continue;
                int owned = _gm.HelperSystem.GetCount(h.Id);
                bool capped = h.MaxCount > 0 && owned >= h.MaxCount;
                double cost = _gm.Database.GetHelperCost(h, owned, 1);
                bool canBuy = !capped && _gm.Wallet.CanAfford(0, 0, cost);
                any |= canBuy;
                Style(row, owned > 0 ? $"{h.DisplayName} x{owned}" : h.DisplayName, h.Description, capped ? "최대" : NumberFormat.Format(cost), !capped, canBuy);
            }

            // Announce once when a helper becomes affordable, instead of a permanent highlight
            if (any && !_couldAfford && _root != null && _root.activeInHierarchy) _tab.Punch(0.12f);
            _couldAfford = any;
        }

        private void RefreshEquipment()
        {
            if (!_gm.State.IsEquipmentUnlocked) return;
            foreach (var t in _gm.Database.Tools)
            {
                if (!_equipRows.TryGetValue(t.Id, out var row)) continue;
                bool sand = t.Kind == ToolKind.Sand;
                var current = _gm.Database.GetTool(sand ? _gm.Run.EquippedSandToolId : _gm.Run.EquippedWaterToolId);
                bool equipped = current != null && current.Id == t.Id;
                bool outdated = current != null && current.TierIndex > t.TierIndex;
                row.Button.gameObject.SetActive(!outdated);
                row.Button.interactable = !equipped;
                Style(row, t.DisplayName, $"{(sand ? "모래" : "물")} +{t.Power}", equipped ? "쓰는 중" : NumberFormat.Format(t.ShellCost), !equipped, _gm.Wallet.CanAfford(0, 0, t.ShellCost));
            }
        }

        public void TickRefresh(float dt)
        {
            _refreshTimer += dt;
            if (_refreshTimer < 0.30f) return;
            _refreshTimer = 0f;
            if (_expanded && _showEquip) RefreshEquipment();
            else RefreshHelpers();
        }
    }
}
