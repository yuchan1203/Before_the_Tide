using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    public class RightDrawerController : MonoBehaviour
    {
        private GameManager _gm;
        private TMP_FontAsset _font;

        private GameObject _root;
        private Button _tabBtn;
        private Image _tabImg;
        private GameObject _cardGo;
        private GameObject _helperListGo;
        private GameObject _equipListGo;
        private readonly Dictionary<string, Button> _helperButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, TextMeshProUGUI> _helperTexts = new Dictionary<string, TextMeshProUGUI>();
        private bool _expanded;
        private bool _showingToolsTab;
        private float _refreshTimer;

        public void Build(Transform root, GameManager gm, TMP_FontAsset font)
        {
            _gm = gm;
            _font = font;

            _root = new GameObject("RightDrawer", typeof(RectTransform));
            _root.transform.SetParent(root, false);
            var rRt = _root.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(1, 0.5f);
            rRt.anchorMax = new Vector2(1, 0.5f);
            rRt.pivot = new Vector2(1, 0.5f);
            rRt.anchoredPosition = new Vector2(-10, -10);
            rRt.sizeDelta = new Vector2(236, 368);

            _tabBtn = UiBuilderHelper.CreateButton("DrawerTab", _root.transform, "일꾼 / 장비", _font, 14f, UiBuilderHelper.ShovelYellow, UiBuilderHelper.NavyInk, () =>
            {
                _expanded = !_expanded;
                _cardGo.SetActive(_expanded);
                if (_expanded)
                {
                    if (!_gm.State.AreHelpersUnlocked && _gm.State.IsEquipmentUnlocked) SwitchTab(true);
                    else RefreshHelpers();
                }
            });
            _tabImg = _tabBtn.GetComponent<Image>();
            UiBuilderHelper.SetRect(_tabBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-56, -20), new Vector2(110, 36));

            _cardGo = UiBuilderHelper.CreatePanel("DrawerCard", _root.transform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-232, 0), new Vector2(0, -42), new Color(1f, 0.96f, 0.86f, 0.94f), true).gameObject;

            var tabH = UiBuilderHelper.CreateButton("TabH", _cardGo.transform, "일꾼", _font, 14f, UiBuilderHelper.ShovelYellow, UiBuilderHelper.NavyInk, () => SwitchTab(false));
            UiBuilderHelper.SetRect(tabH.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(4, -20), new Vector2(-10, 32));

            var tabE = UiBuilderHelper.CreateButton("TabE", _cardGo.transform, "장비", _font, 14f, UiBuilderHelper.DeepOcean, Color.white, () => SwitchTab(true));
            UiBuilderHelper.SetRect(tabE.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(-4, -20), new Vector2(-10, 32));

            _helperListGo = CreateVlgChild("HelperList", _cardGo.transform, 4f);
            _equipListGo = CreateVlgChild("EquipList", _cardGo.transform, 4f);
            _equipListGo.SetActive(false);
            _cardGo.SetActive(false);

            RebuildHelpers();
            RebuildEquipment();
        }

        private GameObject CreateVlgChild(string name, Transform parent, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(6, 6);
            rt.offsetMax = new Vector2(-6, -40);
            var vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = true;
            vlg.childForceExpandWidth = true;
            return go;
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.SetActive(visible);
        }

        public void Collapse()
        {
            _expanded = false;
            if (_cardGo != null) _cardGo.SetActive(false);
        }

        private void SwitchTab(bool showTools)
        {
            _showingToolsTab = showTools;
            _helperListGo.SetActive(!showTools);
            _equipListGo.SetActive(showTools);
            if (showTools) RebuildEquipment();
            else RefreshHelpers();
        }

        public void RebuildHelpers()
        {
            if (_helperListGo == null || _gm == null) return;
            foreach (Transform child in _helperListGo.transform) Destroy(child.gameObject);
            _helperButtons.Clear();
            _helperTexts.Clear();

            foreach (var h in _gm.Database.Helpers)
            {
                if (!_gm.HelperSystem.IsUnlocked(h)) continue;
                string id = h.Id;
                var btn = UiBuilderHelper.CreateButton($"Helper_{id}", _helperListGo.transform, h.DisplayName, _font, 13f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
                {
                    bool shift = Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
                    if (_gm.HelperSystem.TryBuy(id, shift ? 10 : 1))
                    {
                        _gm.AudioManager?.PlayConfirm();
                        RefreshHelpers();
                    }
                });
                _helperButtons[id] = btn;
                _helperTexts[id] = btn.GetComponentInChildren<TextMeshProUGUI>();
            }
            RefreshHelpers();
        }

        public void RebuildEquipment()
        {
            if (_equipListGo == null || _gm == null || !_gm.State.IsEquipmentUnlocked) return;
            foreach (Transform child in _equipListGo.transform) Destroy(child.gameObject);

            foreach (var t in _gm.Database.Tools)
            {
                if (t.ShellCost <= 0) continue;
                string id = t.Id;
                string curId = t.Kind == ToolKind.Sand ? _gm.Run.EquippedSandToolId : _gm.Run.EquippedWaterToolId;
                var curTool = _gm.Database.GetTool(curId);
                bool owned = curTool != null && curTool.TierIndex >= t.TierIndex;
                string kindTxt = t.Kind == ToolKind.Sand ? "퍼기" : "물";
                string label = owned
                    ? $"{t.DisplayName} [장착]"
                    : $"{t.DisplayName} ({kindTxt}+{t.Power})\n<size=11>조개 {NumberFormat.Format(t.ShellCost)}</size>";

                var btn = UiBuilderHelper.CreateButton($"Equip_{id}", _equipListGo.transform, label, _font, 12f, owned ? UiBuilderHelper.GoodGreen : UiBuilderHelper.SandPanel, owned ? Color.white : UiBuilderHelper.NavyInk, () =>
                {
                    if (_gm.TryBuyEquipmentTool(id))
                        RebuildEquipment();
                });
                btn.interactable = !owned && _gm.Wallet.CanAfford(0, 0, t.ShellCost);
            }
        }

        public void RefreshHelpers()
        {
            if (_gm == null || _gm.HelperSystem == null) return;
            bool anyAffordable = false;
            foreach (var h in _gm.Database.Helpers)
            {
                if (!_helperTexts.TryGetValue(h.Id, out var txt) || !_helperButtons.TryGetValue(h.Id, out var btn))
                    continue;
                int owned = _gm.HelperSystem.GetCount(h.Id);
                bool capped = h.MaxCount > 0 && owned >= h.MaxCount;
                double cost = _gm.Database.GetHelperCost(h, owned, 1);
                bool canBuy = !capped && _gm.Wallet.CanAfford(0, 0, cost);
                if (canBuy) anyAffordable = true;

                btn.interactable = canBuy;
                txt.text = capped
                    ? $"{h.DisplayName} x{owned} (최대)"
                    : $"{h.DisplayName} x{owned} | 조{NumberFormat.Format(cost)}\n<size=10>{h.Description}</size>";
            }

            if (_tabImg != null)
                _tabImg.color = anyAffordable ? new Color(1f, 0.92f, 0.58f, 1f) : Color.white;
        }

        public void TickRefresh(float dt)
        {
            _refreshTimer += dt;
            if (_refreshTimer < 0.30f) return;
            _refreshTimer = 0f;

            if (!_expanded) return;
            if (!_showingToolsTab) RefreshHelpers();
            else RebuildEquipment();
        }
    }
}
