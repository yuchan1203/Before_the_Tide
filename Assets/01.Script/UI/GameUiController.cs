using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;
using BeforeTheTide.Prestige;
using BeforeTheTide.Services;
using BeforeTheTide.Water;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    public class GameUiController : MonoBehaviour
    {
        private class FloatingEntry
        {
            public RectTransform Rt;
            public TextMeshProUGUI Txt;
            public Vector3 WorldPos;
            public float Life;
            public float MaxLife;
        }

        private GameManager _gm;
        private TMP_FontAsset _font;
        private Canvas _canvas;

        // Top Bar
        private TextMeshProUGUI _sandText;
        private TextMeshProUGUI _waterText;
        private TextMeshProUGUI _shellText;
        private TextMeshProUGUI _glassText;
        private TextMeshProUGUI _tideTitleText;
        private TextMeshProUGUI _tideTimerText;
        private TextMeshProUGUI _waveCountdownText;
        private Image _tideFillImage;
        private Image _feverFillImage;
        private TextMeshProUGUI _feverText;
        private Button _callWaveBtn;

        // Left Tool Palette
        private Transform _toolListRoot;
        private readonly Dictionary<string, Button> _toolButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Image> _toolButtonBgs = new Dictionary<string, Image>();
        private readonly Dictionary<string, TextMeshProUGUI> _toolButtonTexts = new Dictionary<string, TextMeshProUGUI>();

        // Right Combined Panel (Helpers / Equipment Tools)
        private GameObject _rightBody;
        private GameObject _helperListGo;
        private GameObject _equipListGo;
        private readonly Dictionary<string, Button> _helperButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, TextMeshProUGUI> _helperTexts = new Dictionary<string, TextMeshProUGUI>();
        private bool _rightExpanded = true;
        private bool _showingToolsTab;

        // Bottom Bar
        private TextMeshProUGUI _tipText;
        private GameObject _tipBox;
        private float _tipTimer;
        private TextMeshProUGUI _hoverText;
        private TextMeshProUGUI _streakText;

        // Modals
        private GameObject _settlementModal;
        private TextMeshProUGUI _settlementLinesText;
        private TextMeshProUGUI _settlementGlassText;
        private GameObject _shopModal;
        private TextMeshProUGUI _shopGlassHeader;
        private Transform _shopListRoot;
        private UpgradeBranch _selectedBranch = UpgradeBranch.Broaden;
        private GameObject _endingModal;
        private GameObject _settingsModal;
        private TextMeshProUGUI _settingsSaveInfo;
        private GameObject _debugPanel;
        private TextMeshProUGUI _debugSpeedText;

        // Floating Text Pool
        private readonly List<FloatingEntry> _floatingPool = new List<FloatingEntry>(24);
        private Transform _floatingRoot;
        private float _uiRefreshTimer;

        private readonly (string id, string label, string hotkey)[] _basicTools =
        {
            ("dig", "만능 손", "1"),
            ("water", "물 긷기", "2"),
            ("repair", "수리", "3")
        };

        public void Initialize(GameManager gm)
        {
            _gm = gm;
            _font = gm.DefaultFont;
            UiBuilderHelper.ActiveCatalog = gm.VisualCatalog;

            BuildUiTree();

            _gm.OnFloatingText += SpawnFloatingText;
            _gm.OnTipRequested += ShowTip;
            _gm.OnShowSettlement += OpenSettlement;
            _gm.OnShowEnding += OpenEnding;
            _gm.OnNewRunStarted += OnNewRunStarted;
            _gm.OnToolChanged += RefreshToolButtons;
            _gm.Wallet.OnChanged += RefreshResources;
            _gm.State.OnChanged += RefreshResources;
            _gm.HelperSystem.OnHelpersChanged += RefreshHelpers;

            RefreshAll();
        }

        private void OnDestroy()
        {
            if (_gm == null) return;
            _gm.OnFloatingText -= SpawnFloatingText;
            _gm.OnTipRequested -= ShowTip;
            _gm.OnShowSettlement -= OpenSettlement;
            _gm.OnShowEnding -= OpenEnding;
            _gm.OnNewRunStarted -= OnNewRunStarted;
            _gm.OnToolChanged -= RefreshToolButtons;
            if (_gm.Wallet != null) _gm.Wallet.OnChanged -= RefreshResources;
            if (_gm.State != null) _gm.State.OnChanged -= RefreshResources;
            if (_gm.HelperSystem != null) _gm.HelperSystem.OnHelpersChanged -= RefreshHelpers;
        }

        private void OnNewRunStarted()
        {
            _settlementModal?.SetActive(false);
            _shopModal?.SetActive(false);
            _endingModal?.SetActive(false);
            RebuildToolButtons();
            RebuildHelperButtons();
            RebuildEquipmentButtons();
            RefreshAll();
        }

        private void BuildUiTree()
        {
            _canvas = UiBuilderHelper.CreateMainCanvas("GameHudCanvas", transform);
            var root = _canvas.transform;

            _floatingRoot = new GameObject("FloatingTexts", typeof(RectTransform)).transform;
            _floatingRoot.SetParent(root, false);
            var fRt = _floatingRoot.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;

            BuildTopBar(root);
            BuildLeftToolPalette(root);
            BuildRightPanel(root);
            BuildBottomBar(root);

            BuildSettlementModal(root);
            BuildShopModal(root);
            BuildEndingModal(root);
            BuildSettingsModal(root);
            BuildDebugPanel(root);
        }

        private void BuildTopBar(Transform root)
        {
            var bar = UiBuilderHelper.CreatePanel("TopBar", root, new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -82), new Vector2(-10, -8), UiBuilderHelper.CreamBg, true);

            // Resources (left)
            _sandText = CreateResBadge(bar, "SandBadge", 10, 108, "모래 0", UiBuilderHelper.Hex("#D9B26F"));
            _waterText = CreateResBadge(bar, "WaterBadge", 124, 102, "물 0", UiBuilderHelper.WaterTeal);
            _shellText = CreateResBadge(bar, "ShellBadge", 232, 108, "조개 0", UiBuilderHelper.ShovelYellow);
            _glassText = CreateResBadge(bar, "GlassBadge", 346, 108, "유리 0", UiBuilderHelper.Hex("#7ACCE8"));

            // Center Tide Clock + Fever bar
            var clockPanel = UiBuilderHelper.CreatePanel("ClockPanel", bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-168, -30), new Vector2(204, 30), UiBuilderHelper.SandPanel, true);
            _tideTitleText = UiBuilderHelper.CreateText("TideTitle", clockPanel, "1번째 밀물 | 해변 A", _font, 16f, UiBuilderHelper.NavyInk, TextAlignmentOptions.Left);
            UiBuilderHelper.SetRect(_tideTitleText.rectTransform, new Vector2(0, 0.54f), new Vector2(0.70f, 1), new Vector2(10, 0), new Vector2(-10, 0));

            _tideTimerText = UiBuilderHelper.CreateText("TideTimer", clockPanel, "03:00", _font, 19f, UiBuilderHelper.NavyInk, TextAlignmentOptions.Right);
            UiBuilderHelper.SetRect(_tideTimerText.rectTransform, new Vector2(0.70f, 0.54f), new Vector2(1, 1), new Vector2(-10, 0), new Vector2(-10, 0));

            var progressBg = UiBuilderHelper.CreatePanel("ProgressBg", clockPanel, new Vector2(0, 0), new Vector2(1, 0), new Vector2(8, 22), new Vector2(-8, 34), new Color(0.84f, 0.80f, 0.72f), false);
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(progressBg, false);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _tideFillImage = fillGo.GetComponent<Image>();
            _tideFillImage.color = UiBuilderHelper.DeepOcean;
            _tideFillImage.type = Image.Type.Filled;
            _tideFillImage.fillMethod = Image.FillMethod.Horizontal;

            _waveCountdownText = UiBuilderHelper.CreateText("WaveText", clockPanel, "다음 파도 00:20", _font, 14f, UiBuilderHelper.MutedInk, TextAlignmentOptions.Left);
            UiBuilderHelper.SetRect(_waveCountdownText.rectTransform, new Vector2(0, 0), new Vector2(0.62f, 0.36f), new Vector2(10, 2), new Vector2(-10, 0));

            // Mini Golden Fever gauge inside clockPanel bottom-right
            var feverBg = UiBuilderHelper.CreatePanel("FeverBg", clockPanel, new Vector2(0.58f, 0f), new Vector2(1f, 0f), new Vector2(0, 4), new Vector2(-8, 19), new Color(0.28f, 0.24f, 0.16f, 0.85f), false);
            var fFillGo = new GameObject("FeverFill", typeof(RectTransform), typeof(Image));
            fFillGo.transform.SetParent(feverBg, false);
            var ffRt = fFillGo.GetComponent<RectTransform>();
            ffRt.anchorMin = Vector2.zero;
            ffRt.anchorMax = Vector2.one;
            ffRt.offsetMin = Vector2.zero;
            ffRt.offsetMax = Vector2.zero;
            _feverFillImage = fFillGo.GetComponent<Image>();
            _feverFillImage.color = UiBuilderHelper.ShovelYellow;
            _feverFillImage.type = Image.Type.Filled;
            _feverFillImage.fillMethod = Image.FillMethod.Horizontal;
            _feverText = UiBuilderHelper.CreateText("FeverTxt", feverBg, "피버 0%", _font, 12f, Color.white);

            // Call Wave Early button!
            _callWaveBtn = UiBuilderHelper.CreateButton("CallWaveBtn", bar, "파도 부르기\n<size=12>조개 +50%</size>", _font, 14f, UiBuilderHelper.GoodGreen, Color.white, () =>
            {
                _gm.CallWaveEarly();
            });
            UiBuilderHelper.SetRect(_callWaveBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(262, 0), new Vector2(106, 52));

            // Right utility buttons
            var pauseBtn = UiBuilderHelper.CreateButton("PauseBtn", bar, "정지", _font, 17f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () => _gm.SetPaused(!_gm.Run.IsPaused));
            UiBuilderHelper.SetRect(pauseBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-180, 0), new Vector2(68, 44));

            var setBtn = UiBuilderHelper.CreateButton("SettingsBtn", bar, "설정", _font, 17f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                bool next = !_settingsModal.activeSelf;
                _settingsModal.SetActive(next);
                _gm.SetPaused(next);
                if (next) _settingsSaveInfo.text = $"{SessionContext.Auth?.Email ?? "게스트"} | {_gm.SaveStatusText}";
            });
            UiBuilderHelper.SetRect(setBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-106, 0), new Vector2(68, 44));

            var dbgBtn = UiBuilderHelper.CreateButton("DebugBtn", bar, "개발", _font, 17f, UiBuilderHelper.BucketRed, Color.white, () => _debugPanel.SetActive(!_debugPanel.activeSelf));
            UiBuilderHelper.SetRect(dbgBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-36, 0), new Vector2(62, 44));
        }

        private TextMeshProUGUI CreateResBadge(Transform parent, string name, float xPos, float width, string initialText, Color accentColor)
        {
            var box = UiBuilderHelper.CreatePanel(name, parent, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(xPos, -25), new Vector2(xPos + width, 25), UiBuilderHelper.SandPanel, true);
            UiBuilderHelper.CreatePanel("Dot", box, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, -10), new Vector2(18, 10), accentColor, false);
            var txt = UiBuilderHelper.CreateText("Val", box, initialText, _font, 16f, UiBuilderHelper.NavyInk, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(txt.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(12, 0), new Vector2(-24, 0));
            return txt;
        }

        private void BuildLeftToolPalette(Transform root)
        {
            var panel = UiBuilderHelper.CreatePanel("ToolPalette", root, new Vector2(0, 0), new Vector2(0, 1), new Vector2(10, 74), new Vector2(178, -88), UiBuilderHelper.CreamBg, true);
            var hdr = UiBuilderHelper.CreateText("Header", panel, "건설 / 도구", _font, 18f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(hdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -20), new Vector2(0, 30));

            // ScrollRect so ALL 14+ tools remain crisp and clickable!
            var scrollGo = new GameObject("ToolScroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(panel, false);
            var srt = scrollGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0, 0);
            srt.anchorMax = new Vector2(1, 1);
            srt.offsetMin = new Vector2(6, 8);
            srt.offsetMax = new Vector2(-6, -38);

            var content = new GameObject("ToolList", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scrollGo.transform, false);
            var crt = content.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0, 1);
            crt.anchorMax = new Vector2(1, 1);
            crt.pivot = new Vector2(0.5f, 1);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = Vector2.zero;

            var vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;

            var csf = content.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = srt;
            sr.content = crt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 28f;

            _toolListRoot = content.transform;
            RebuildToolButtons();
        }

        private void RebuildToolButtons()
        {
            if (_toolListRoot == null || _gm == null) return;
            foreach (Transform child in _toolListRoot) Destroy(child.gameObject);
            _toolButtons.Clear();
            _toolButtonBgs.Clear();
            _toolButtonTexts.Clear();

            foreach (var bt in _basicTools)
                AddToolButton(bt.id, $"[{bt.hotkey}] {bt.label}");

            foreach (var bDef in _gm.Database.Buildings)
            {
                if (!_gm.Build.IsBuildingUnlocked(bDef)) continue;
                string hk = string.IsNullOrEmpty(bDef.HotkeyLabel) ? "" : $"[{bDef.HotkeyLabel}] ";
                AddToolButton(bDef.Id, $"{hk}{bDef.DisplayName}");
            }
            RefreshToolButtons();
        }

        private void AddToolButton(string id, string label)
        {
            string capturedId = id;
            var btn = UiBuilderHelper.CreateButton($"Tool_{id}", _toolListRoot, label, _font, 15f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () => _gm.SelectTool(capturedId));
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 46f;
            le.minHeight = 42f;
            _toolButtons[id] = btn;
            _toolButtonBgs[id] = btn.GetComponent<Image>();
            _toolButtonTexts[id] = btn.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void BuildRightPanel(Transform root)
        {
            var panel = UiBuilderHelper.CreatePanel("RightPanel", root, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-222, 74), new Vector2(-10, -88), UiBuilderHelper.CreamBg, true);

            var tabHelpers = UiBuilderHelper.CreateButton("TabHelpers", panel, "일꾼", _font, 15f, UiBuilderHelper.ShovelYellow, UiBuilderHelper.NavyInk, () => SwitchRightTab(false));
            UiBuilderHelper.SetRect(tabHelpers.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0.38f, 1), new Vector2(6, -22), new Vector2(-6, 32));

            var tabTools = UiBuilderHelper.CreateButton("TabTools", panel, "장비", _font, 15f, UiBuilderHelper.DeepOcean, Color.white, () => SwitchRightTab(true));
            UiBuilderHelper.SetRect(tabTools.GetComponent<RectTransform>(), new Vector2(0.38f, 1), new Vector2(0.74f, 1), new Vector2(4, -22), new Vector2(-6, 32));

            var toggleBtn = UiBuilderHelper.CreateButton("Toggle", panel, "접기", _font, 14f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                _rightExpanded = !_rightExpanded;
                _rightBody.SetActive(_rightExpanded);
            });
            UiBuilderHelper.SetRect(toggleBtn.GetComponent<RectTransform>(), new Vector2(0.74f, 1), new Vector2(1, 1), new Vector2(-4, -22), new Vector2(-8, 32));

            _rightBody = new GameObject("RightBody", typeof(RectTransform));
            _rightBody.transform.SetParent(panel, false);
            var rbRt = _rightBody.GetComponent<RectTransform>();
            rbRt.anchorMin = Vector2.zero;
            rbRt.anchorMax = Vector2.one;
            rbRt.offsetMin = new Vector2(6, 8);
            rbRt.offsetMax = new Vector2(-6, -42);

            _helperListGo = CreateVlgChild("HelperList", _rightBody.transform, 5f);
            _equipListGo = CreateVlgChild("EquipList", _rightBody.transform, 4f);
            _equipListGo.SetActive(false);

            RebuildHelperButtons();
            RebuildEquipmentButtons();
        }

        private GameObject CreateVlgChild(string name, Transform parent, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = true;
            vlg.childForceExpandWidth = true;
            return go;
        }

        private void SwitchRightTab(bool showTools)
        {
            _showingToolsTab = showTools;
            _rightExpanded = true;
            _rightBody.SetActive(true);
            _helperListGo.SetActive(!showTools);
            _equipListGo.SetActive(showTools);
            if (showTools) RebuildEquipmentButtons();
            else RefreshHelpers();
        }

        private void RebuildHelperButtons()
        {
            if (_helperListGo == null || _gm == null) return;
            foreach (Transform child in _helperListGo.transform) Destroy(child.gameObject);
            _helperButtons.Clear();
            _helperTexts.Clear();

            foreach (var h in _gm.Database.Helpers)
            {
                string id = h.Id;
                var btn = UiBuilderHelper.CreateButton($"Helper_{id}", _helperListGo.transform, h.DisplayName, _font, 15f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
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

        private void RebuildEquipmentButtons()
        {
            if (_equipListGo == null || _gm == null) return;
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
                    ? $"{t.DisplayName}\n<size=11>[장착 완료]</size>"
                    : $"{t.DisplayName} ({kindTxt}+{t.Power})\n<size=12>조개 {NumberFormat.Format(t.ShellCost)}</size>";

                var btn = UiBuilderHelper.CreateButton($"Equip_{id}", _equipListGo.transform, label, _font, 14f, owned ? UiBuilderHelper.GoodGreen : UiBuilderHelper.SandPanel, owned ? Color.white : UiBuilderHelper.NavyInk, () =>
                {
                    if (_gm.TryBuyEquipmentTool(id))
                        RebuildEquipmentButtons();
                });
                btn.interactable = !owned && _gm.Wallet.CanAfford(0, 0, t.ShellCost);
            }
        }

        private void BuildBottomBar(Transform root)
        {
            var bar = UiBuilderHelper.CreatePanel("BottomBar", root, new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 8), new Vector2(-10, 66), UiBuilderHelper.CreamBg, true);

            _tipBox = UiBuilderHelper.CreatePanel("TipBubble", bar, new Vector2(0, 0.5f), new Vector2(0.54f, 0.5f), new Vector2(10, -22), new Vector2(0, 22), UiBuilderHelper.SandPanel, true).gameObject;
            _tipText = UiBuilderHelper.CreateText("TipText", _tipBox.transform, "해변을 클릭해 모래를 모으고 첫 성벽을 세워 보세요!", _font, 16f, UiBuilderHelper.NavyInk, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(_tipText.rectTransform, Vector2.zero, Vector2.one, new Vector2(12, 0), new Vector2(-24, 0));

            _hoverText = UiBuilderHelper.CreateText("HoverInfo", bar, "", _font, 16f, UiBuilderHelper.MutedInk, TextAlignmentOptions.Center);
            UiBuilderHelper.SetRect(_hoverText.rectTransform, new Vector2(0.55f, 0), new Vector2(0.84f, 1), Vector2.zero, Vector2.zero);

            var streakBox = UiBuilderHelper.CreatePanel("StreakBox", bar, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-190, -22), new Vector2(-10, 22), UiBuilderHelper.SandPanel, true);
            _streakText = UiBuilderHelper.CreateText("StreakTxt", streakBox, "무피해 방어 x0", _font, 17f, UiBuilderHelper.DeepOcean);
        }

        private void BuildSettlementModal(Transform root)
        {
            _settlementModal = UiBuilderHelper.CreatePanel("SettlementModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiBuilderHelper.OverlayDim, false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _settlementModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-290, -215), new Vector2(290, 215), UiBuilderHelper.CreamSolid, true);

            var title = UiBuilderHelper.CreateText("Title", card, "밀물 정산!", _font, 36f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -34), new Vector2(0, 48));

            _settlementLinesText = UiBuilderHelper.CreateText("Lines", card, "", _font, 21f, UiBuilderHelper.NavyInk, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(_settlementLinesText.rectTransform, new Vector2(0, 0.25f), new Vector2(1, 0.80f), new Vector2(36, 0), new Vector2(-72, 0));

            _settlementGlassText = UiBuilderHelper.CreateText("GlassGain", card, "", _font, 30f, UiBuilderHelper.DeepOcean);
            UiBuilderHelper.SetRect(_settlementGlassText.rectTransform, new Vector2(0, 0.16f), new Vector2(1, 0.29f), Vector2.zero, Vector2.zero);

            var openShopBtn = UiBuilderHelper.CreateButton("OpenShopBtn", card, "바다유리 병 열기", _font, 24f, UiBuilderHelper.BucketRed, Color.white, () =>
            {
                _settlementModal.SetActive(false);
                _gm.OpenGlassShopFromSettlement();
                OpenGlassShop(UpgradeBranch.Broaden);
            });
            UiBuilderHelper.SetRect(openShopBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 44), new Vector2(260, 56));

            _settlementModal.SetActive(false);
        }

        private void OpenSettlement(SettlementSummary s)
        {
            _settlementModal.SetActive(true);
            int pct = s.TotalBuiltCount > 0 ? Mathf.RoundToInt(100f * s.SurvivingCount / s.TotalBuiltCount) : 0;
            _settlementLinesText.text =
                $"{s.TideNumber}번째 밀물을 버텼어요!\n" +
                $"살아남은 구조물: {s.SurvivingCount} / {s.TotalBuiltCount} ({pct}%)\n" +
                $"감탄 합계: {s.SurvivingAppeal:0.#}/초  x60 = {NumberFormat.Format(s.AppealScore)}\n" +
                $"조개 총량: {NumberFormat.Format(s.TotalShellsEarned)}  x0.2 = {NumberFormat.Format(s.ShellScore)}\n" +
                $"최고 성탑: {s.MaxTowerFloor}층  x50 = {NumberFormat.Format(s.TowerScore)}";
            _settlementGlassText.text = $"성 점수 {NumberFormat.Format(s.TotalScore)}  ->  바다유리 +{s.SeaGlassEarned}";
            _gm.AudioManager?.PlayGlass();
        }

        private void BuildShopModal(Transform root)
        {
            _shopModal = UiBuilderHelper.CreatePanel("GlassShopModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiBuilderHelper.OverlayDim, false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _shopModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-470, -285), new Vector2(470, 285), UiBuilderHelper.CreamSolid, true);

            _shopGlassHeader = UiBuilderHelper.CreateText("ShopHeader", card, "바다유리 병 | 보유 0", _font, 28f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(_shopGlassHeader.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -28), new Vector2(0, 44));

            var tabBroad = UiBuilderHelper.CreateButton("TabBroad", card, "넓히기(파랑)", _font, 19f, UiBuilderHelper.DeepOcean, Color.white, () => OpenGlassShop(UpgradeBranch.Broaden));
            UiBuilderHelper.SetRect(tabBroad.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-260, -78), new Vector2(180, 42));

            var tabHigh = UiBuilderHelper.CreateButton("TabHigh", card, "높이기(모래)", _font, 19f, UiBuilderHelper.ShovelYellow, UiBuilderHelper.NavyInk, () => OpenGlassShop(UpgradeBranch.Heighten));
            UiBuilderHelper.SetRect(tabHigh.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-60, -78), new Vector2(180, 42));

            var tabDef = UiBuilderHelper.CreateButton("TabDef", card, "막기(초록)", _font, 19f, UiBuilderHelper.GoodGreen, Color.white, () => OpenGlassShop(UpgradeBranch.Defend));
            UiBuilderHelper.SetRect(tabDef.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(140, -78), new Vector2(180, 42));

            var tabEnd = UiBuilderHelper.CreateButton("TabEnd", card, "대조수", _font, 19f, UiBuilderHelper.BucketRed, Color.white, () => OpenGlassShop(UpgradeBranch.Ending));
            UiBuilderHelper.SetRect(tabEnd.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(315, -78), new Vector2(130, 42));

            var list = new GameObject("ShopList", typeof(RectTransform), typeof(GridLayoutGroup));
            list.transform.SetParent(card, false);
            var lrt = list.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(18, 78);
            lrt.offsetMax = new Vector2(-18, -110);
            var glg = list.GetComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(292, 108);
            glg.spacing = new Vector2(12, 10);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 3;
            _shopListRoot = list.transform;

            var nextBtn = UiBuilderHelper.CreateButton("NextTideBtn", card, "다음 썰물로!", _font, 26f, UiBuilderHelper.BucketRed, Color.white, () =>
            {
                _shopModal.SetActive(false);
                _gm.StartNextTideFromShop();
            });
            UiBuilderHelper.SetRect(nextBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(280, 54));

            _shopModal.SetActive(false);
        }

        public void OpenGlassShop(UpgradeBranch branch)
        {
            _selectedBranch = branch;
            _shopModal.SetActive(true);
            _shopGlassHeader.text = $"바다유리 병 | 보유 {NumberFormat.Format(_gm.State.SeaGlass)}  (다음: {_gm.State.TideNumber}번째 밀물)";

            foreach (Transform c in _shopListRoot) Destroy(c.gameObject);
            foreach (var u in _gm.Database.Upgrades)
            {
                if (u.Branch != branch) continue;
                int lv = _gm.State.GetUpgradeLevel(u.Id);
                bool canBuy = _gm.Shop.CanBuy(u, out int cost, out string reason);
                string status = lv >= u.MaxLevel
                    ? $"[완료] Lv.{lv}/{u.MaxLevel}"
                    : canBuy ? $"유리 {cost} | Lv.{lv}/{u.MaxLevel}" : $"{reason} | Lv.{lv}/{u.MaxLevel}";

                string label = $"{u.DisplayName}\n{u.Description}\n{status}";
                string id = u.Id;
                Color bg = lv >= u.MaxLevel ? UiBuilderHelper.GoodGreen : (canBuy ? UiBuilderHelper.ShovelYellow : UiBuilderHelper.SandPanel);
                var btn = UiBuilderHelper.CreateButton($"Upg_{id}", _shopListRoot, label, _font, 15f, bg, lv >= u.MaxLevel ? Color.white : UiBuilderHelper.NavyInk, () =>
                {
                    if (_gm.Shop.TryBuy(id))
                        OpenGlassShop(_selectedBranch);
                });
                btn.interactable = canBuy;
            }
        }

        private void BuildEndingModal(Transform root)
        {
            _endingModal = UiBuilderHelper.CreatePanel("EndingModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.06f, 0.08f, 0.18f, 0.72f), false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _endingModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330, -185), new Vector2(330, 185), UiBuilderHelper.CreamSolid, true);

            var title = UiBuilderHelper.CreateText("EndTitle", card, "저녁 먹자!", _font, 46f, UiBuilderHelper.BucketRed);
            UiBuilderHelper.SetRect(title.rectTransform, new Vector2(0, 0.65f), new Vector2(1, 0.96f), Vector2.zero, Vector2.zero);

            var body = UiBuilderHelper.CreateText("EndBody", card, "노을 속 대조수를 버텨냈어요!\n1판의 손바닥만 한 모래 더미가\n등대와 성문이 있는 해변 도시가 되었어요.", _font, 22f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(body.rectTransform, new Vector2(0, 0.25f), new Vector2(1, 0.66f), new Vector2(20, 0), new Vector2(-40, 0));

            var contBtn = UiBuilderHelper.CreateButton("ContinueBtn", card, "바다유리 상점으로", _font, 21f, UiBuilderHelper.DeepOcean, Color.white, () =>
            {
                _endingModal.SetActive(false);
                _gm.OpenGlassShopFromSettlement();
                OpenGlassShop(UpgradeBranch.Broaden);
            });
            UiBuilderHelper.SetRect(contBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-115, 44), new Vector2(200, 50));

            var titleBtn = UiBuilderHelper.CreateButton("TitleBtn", card, "타이틀로", _font, 21f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () => _gm.ReturnToTitle());
            UiBuilderHelper.SetRect(titleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(115, 44), new Vector2(160, 50));

            _endingModal.SetActive(false);
        }

        private void OpenEnding() => _endingModal.SetActive(true);

        private void BuildSettingsModal(Transform root)
        {
            _settingsModal = UiBuilderHelper.CreatePanel("SettingsModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiBuilderHelper.OverlayDim, false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _settingsModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-245, -195), new Vector2(245, 195), UiBuilderHelper.CreamSolid, true);

            var title = UiBuilderHelper.CreateText("Title", card, "설정", _font, 28f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -30), new Vector2(0, 42));

            _settingsSaveInfo = UiBuilderHelper.CreateText("SaveInfo", card, "", _font, 16f, UiBuilderHelper.MutedInk);
            UiBuilderHelper.SetRect(_settingsSaveInfo.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -68), new Vector2(0, 26));

            var exportBtn = UiBuilderHelper.CreateButton("ExportBtn", card, "세이브 복사 (내보내기)", _font, 19f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                GUIUtility.systemCopyBuffer = SessionContext.Repository.ExportBase64(_gm.State.ToSaveData());
                _settingsSaveInfo.text = "클립보드에 저장 문자열 복사 완료!";
            });
            UiBuilderHelper.SetRect(exportBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(320, 44));

            var importBtn = UiBuilderHelper.CreateButton("ImportBtn", card, "클립보드 불러오기", _font, 19f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                var loaded = SessionContext.Repository.ImportBase64(GUIUtility.systemCopyBuffer);
                if (loaded != null) { _gm.State.LoadFromSaveData(loaded); _settingsModal.SetActive(false); _gm.StartRun(); }
                else _settingsSaveInfo.text = "올바른 세이브 문자열이 아닙니다.";
            });
            UiBuilderHelper.SetRect(importBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(320, 44));

            var resetBtn = UiBuilderHelper.CreateButton("ResetBtn", card, "처음부터 다시하기", _font, 19f, UiBuilderHelper.BucketRed, Color.white, () => { _settingsModal.SetActive(false); _gm.ResetSaveCompletely(); });
            UiBuilderHelper.SetRect(resetBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -222), new Vector2(320, 44));

            var titleBtn = UiBuilderHelper.CreateButton("ToTitleBtn", card, "타이틀로", _font, 19f, UiBuilderHelper.DeepOcean, Color.white, () => _gm.ReturnToTitle());
            UiBuilderHelper.SetRect(titleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-88, 38), new Vector2(150, 44));

            var closeBtn = UiBuilderHelper.CreateButton("CloseBtn", card, "닫기", _font, 19f, UiBuilderHelper.GoodGreen, Color.white, () => { _settingsModal.SetActive(false); _gm.SetPaused(false); });
            UiBuilderHelper.SetRect(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(88, 38), new Vector2(150, 44));

            _settingsModal.SetActive(false);
        }

        private void BuildDebugPanel(Transform root)
        {
            _debugPanel = UiBuilderHelper.CreatePanel("DebugPanel", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(188, -280), new Vector2(448, -90), new Color(0.14f, 0.19f, 0.26f, 0.94f), false).gameObject;
            var dp = _debugPanel.transform;

            _debugSpeedText = UiBuilderHelper.CreateText("DbgTitle", dp, "개발 패널 (F1) | x1", _font, 16f, UiBuilderHelper.ShovelYellow);
            UiBuilderHelper.SetRect(_debugSpeedText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -16), new Vector2(0, 26));

            AddDbgBtn(dp, "x1", 8, -36, 56, () => { _gm.SetTimeSpeed(1f); _debugSpeedText.text = "개발 패널 (F1) | x1"; });
            AddDbgBtn(dp, "x3", 68, -36, 56, () => { _gm.SetTimeSpeed(3f); _debugSpeedText.text = "개발 패널 (F1) | x3"; });
            AddDbgBtn(dp, "x10", 128, -36, 60, () => { _gm.SetTimeSpeed(10f); _debugSpeedText.text = "개발 패널 (F1) | x10"; });
            AddDbgBtn(dp, "닫기", 192, -36, 58, () => _debugPanel.SetActive(false));

            AddDbgBtn(dp, "+모래 1000", 8, -72, 120, () => _gm.Wallet.AddSand(1000, true));
            AddDbgBtn(dp, "+물 500", 132, -72, 118, () => _gm.Wallet.AddWater(500, true));

            AddDbgBtn(dp, "+조개 500", 8, -108, 120, () => _gm.Wallet.AddShells(500, true));
            AddDbgBtn(dp, "+유리 100", 132, -108, 118, () => { _gm.State.SeaGlass += 100; _gm.State.NotifyChanged(); });

            AddDbgBtn(dp, "피버 발동", 8, -144, 120, () => _gm.Fever.AddCharge(100f));
            AddDbgBtn(dp, "만조 정산", 132, -144, 118, () => _gm.TideClock.TriggerHighTideNow());

            AddDbgBtn(dp, "전체 해금", 8, -180, 120, () => { _gm.DebugUnlockAllForTest(); RebuildToolButtons(); });
            AddDbgBtn(dp, "판 +1", 132, -180, 118, () => { _gm.State.TideNumber = Mathf.Min(12, _gm.State.TideNumber + 1); _gm.StartRun(); });

            _debugPanel.SetActive(false);
        }

        private void AddDbgBtn(Transform parent, string label, float x, float y, float w, UnityEngine.Events.UnityAction onClick)
        {
            var btn = UiBuilderHelper.CreateButton("Dbg_" + label, parent, label, _font, 14f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, onClick);
            var rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, 30);
        }

        private void RefreshAll()
        {
            RefreshResources();
            RefreshToolButtons();
            RefreshHelpers();
        }

        private void RefreshResources()
        {
            if (_gm == null || _gm.Wallet == null || _gm.State == null) return;
            _sandText.text = $"모래 {NumberFormat.Format(_gm.Wallet.Sand)}";
            _waterText.text = $"물 {NumberFormat.Format(_gm.Wallet.Water)}";
            _shellText.text = $"조개 {NumberFormat.Format(_gm.Wallet.Shells)}";
            _glassText.text = $"유리 {NumberFormat.Format(_gm.State.SeaGlass)}";
        }

        private void RefreshToolButtons()
        {
            if (_gm == null) return;
            string active = _gm.Run.ActiveToolId;
            var cat = _gm.VisualCatalog;
            foreach (var kv in _toolButtonBgs)
            {
                bool selected = kv.Key == active;
                if (cat != null && cat.UiBtnYellow != null && cat.UiBtnGrey != null)
                {
                    kv.Value.sprite = selected ? cat.UiBtnYellow : cat.UiBtnGrey;
                    kv.Value.color = Color.white;
                }
                else
                {
                    kv.Value.color = selected ? UiBuilderHelper.ShovelYellow : UiBuilderHelper.SandPanel;
                }

                if (_toolButtonTexts.TryGetValue(kv.Key, out var txt))
                {
                    var bDef = _gm.Database.GetBuilding(kv.Key);
                    if (bDef != null)
                    {
                        string hk = string.IsNullOrEmpty(bDef.HotkeyLabel) ? "" : $"[{bDef.HotkeyLabel}] ";
                        string costHint = bDef.BaseShellCost > 0 ? $"조개 {bDef.BaseShellCost}"
                                        : bDef.Id == "trench" ? "무료(+8)"
                                        : bDef.BaseWaterCost > 0 ? $"모{bDef.BaseSandCost}/물{bDef.BaseWaterCost}"
                                        : $"모래 {bDef.BaseSandCost}";
                        txt.text = $"{hk}{bDef.DisplayName}\n<size=11>{costHint}</size>";
                    }
                }
            }
        }

        private void RefreshHelpers()
        {
            if (_gm == null || _gm.HelperSystem == null) return;
            foreach (var h in _gm.Database.Helpers)
            {
                if (!_helperTexts.TryGetValue(h.Id, out var txt) || !_helperButtons.TryGetValue(h.Id, out var btn))
                    continue;
                bool unlocked = _gm.HelperSystem.IsUnlocked(h);
                if (!unlocked)
                {
                    btn.interactable = false;
                    txt.text = $"{h.DisplayName}\n<size=11>[{h.UnlockTide}판 해금]</size>";
                    continue;
                }
                int owned = _gm.HelperSystem.GetCount(h.Id);
                bool capped = h.MaxCount > 0 && owned >= h.MaxCount;
                double cost = _gm.Database.GetHelperCost(h, owned, 1);
                int nextMs = _gm.Database.GetNextHelperMilestone(h, owned);
                string msStr = nextMs > 0 ? $"x2까지 {nextMs - owned}" : "최대";

                btn.interactable = !capped && _gm.Wallet.CanAfford(0, 0, cost);
                txt.text = capped
                    ? $"{h.DisplayName} x{owned} (최대)\n<size=11>{h.Description}</size>"
                    : $"{h.DisplayName} x{owned} | 조개 {NumberFormat.Format(cost)}\n<size=11>{h.Description} ({msStr})</size>";
            }
        }

        private void ShowTip(string text)
        {
            if (string.IsNullOrEmpty(text) || _tipText == null) return;
            _tipText.text = text;
            _tipBox.SetActive(true);
            _tipTimer = 12f;
        }

        private void SpawnFloatingText(int cellIdx, string text, Color color)
        {
            if (_gm == null || _gm.Grid == null || cellIdx < 0 || cellIdx >= _gm.Grid.CellCount) return;
            ref var cell = ref _gm.Grid.Cells[cellIdx];
            Vector3 wp = _gm.Grid.CellToWorldTop(cell.X, cell.Y) + new Vector3(0f, 0.35f, 0f);

            FloatingEntry entry = null;
            for (int i = 0; i < _floatingPool.Count; i++)
                if (_floatingPool[i].Life <= 0f) { entry = _floatingPool[i]; break; }

            if (entry == null)
            {
                var txt = UiBuilderHelper.CreateText($"Float_{_floatingPool.Count}", _floatingRoot, "", _font, 20f, color);
                txt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                txt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                txt.rectTransform.sizeDelta = new Vector2(240f, 38f);
                entry = new FloatingEntry { Rt = txt.rectTransform, Txt = txt };
                _floatingPool.Add(entry);
            }

            entry.WorldPos = wp;
            entry.Life = 1.0f;
            entry.MaxLife = 1.0f;
            entry.Txt.text = text;
            entry.Txt.color = color;
            entry.Txt.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (_gm == null || !_gm.IsReady) return;

            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
                _debugPanel.SetActive(!_debugPanel.activeSelf);

            var clock = _gm.TideClock;
            _tideTitleText.text = $"{_gm.State.TideNumber}번째 밀물 | 해변 {_gm.State.GetBeachTierLabel()}";
            _tideTimerText.text = NumberFormat.FormatTime(clock.RemainingSec);
            _tideTimerText.color = clock.RemainingSec <= 30f ? UiBuilderHelper.BucketRed : UiBuilderHelper.NavyInk;
            _tideFillImage.fillAmount = clock.NormalizedProgress;
            _tideFillImage.color = clock.RemainingSec <= 30f ? UiBuilderHelper.BucketRed : UiBuilderHelper.DeepOcean;

            var nextWave = clock.PeekNextWaveSpec();
            int readLv = _gm.State.GetUpgradeLevel("read_sea");
            string bigHint = nextWave.IsGreatTide ? " (대조수!)" : nextWave.IsHighTideWave ? " (만조!)" : nextWave.IsBigWave ? " (큰파도!)" : "";
            string specHint = readLv >= 2 ? $" {nextWave.HeightCm:0}cm/{nextWave.Volume:0}" : "";
            _waveCountdownText.text = $"파도 {NumberFormat.FormatTime(clock.NextWaveTimerSec)}{bigHint}{specHint}";
            _waveCountdownText.color = (nextWave.IsBigWave || nextWave.IsHighTideWave || nextWave.IsGreatTide)
                ? UiBuilderHelper.BucketRed : UiBuilderHelper.MutedInk;

            // Golden fever bar
            var f = _gm.Fever;
            _feverFillImage.fillAmount = f.NormalizedFill;
            _feverFillImage.color = f.IsActive ? UiBuilderHelper.BucketRed : UiBuilderHelper.ShovelYellow;
            _feverText.text = f.IsActive ? $"피버 x2! {f.FeverTimeLeft:0}초" : $"피버 {Mathf.RoundToInt(f.NormalizedFill * 100f)}%";

            _callWaveBtn.interactable = _gm.WaveDirector.Phase == WavePhase.Idle && !clock.HighTideTriggered;

            int streak = _gm.AppealSystem.DefenseStreak;
            _streakText.text = streak > 0 ? $"무피해 방어 x{streak} (+{streak * 10}%)" : "무피해 방어 x0";

            if (_tipTimer > 0f)
            {
                _tipTimer -= Time.unscaledDeltaTime;
                if (_tipTimer <= 0f) _tipBox.SetActive(false);
            }

            if (_gm.GridInput.HasHoverCell)
            {
                int hx = _gm.GridInput.HoverX;
                int hy = _gm.GridInput.HoverY;
                ref var c = ref _gm.Grid.Cells[_gm.Grid.Index(hx, hy)];
                if (c.HasStructure)
                {
                    var bDef = _gm.Database.GetBuilding(c.StructureId);
                    string hpStr = c.IsStandingStructure ? $" 내구 {Mathf.CeilToInt(c.Hp)}/{Mathf.CeilToInt(c.MaxHp)}" : "";
                    string syn = _gm.AppealSystem.HasCitadelSynergy(hx, hy) ? " [시너지!]" : "";
                    _hoverText.text = $"{bDef?.DisplayName ?? c.StructureId} {c.EffectiveHeightCm:0}cm{hpStr}{syn}";
                }
                else if (c.HasShellDrop)
                {
                    _hoverText.text = c.IsDriftBottle
                        ? $"표류 유리병! (유리 +{c.BottleGlassAmount}) 클릭!"
                        : $"조개 {c.ShellDropAmount}개! 클릭해서 줍기";
                }
                else
                {
                    int dist = _gm.Grid.GetDistanceToNearestWater(hx, hy);
                    _hoverText.text = $"({hx},{hy}) 높이 {c.BaseGroundCm:0}cm | 물거리 {dist}칸";
                }
            }
            else
            {
                _hoverText.text = "";
            }

            _uiRefreshTimer += Time.unscaledDeltaTime;
            if (_uiRefreshTimer >= 0.25f)
            {
                _uiRefreshTimer = 0f;
                if (!_showingToolsTab) RefreshHelpers();
                else RebuildEquipmentButtons();
            }

            float dt = Time.unscaledDeltaTime;
            var cam = _gm.CameraRig.Camera;
            for (int i = 0; i < _floatingPool.Count; i++)
            {
                var fe = _floatingPool[i];
                if (fe.Life <= 0f) continue;
                fe.Life -= dt;
                if (fe.Life <= 0f) { fe.Txt.gameObject.SetActive(false); continue; }
                float p = 1f - fe.Life / fe.MaxLife;
                fe.Rt.position = cam.WorldToScreenPoint(fe.WorldPos + new Vector3(0f, p * 0.9f, 0f));
                Color col = fe.Txt.color;
                col.a = 1f - p * p;
                fe.Txt.color = col;
            }
        }
    }
}
