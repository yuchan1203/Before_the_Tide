using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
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
        private SkillTreeController _skillTree;

        // Top-left floating resource pills
        private GameObject _sandPill;
        private TextMeshProUGUI _sandText;
        private GameObject _waterPill;
        private TextMeshProUGUI _waterText;
        private GameObject _shellPill;
        private TextMeshProUGUI _shellText;
        private GameObject _glassPill;
        private TextMeshProUGUI _glassText;

        // Top-center floating wave timeline
        private TextMeshProUGUI _stageTitleText;
        private TextMeshProUGUI _waveStatusText;
        private Image _waveFillImage;
        private GameObject _feverBarGo;
        private Image _feverFillImage;
        private TextMeshProUGUI _feverText;
        private Button _callWaveBtn;

        // Top-right floating utility buttons
        private Button _treeBtn;
        private Image _treeBtnImg;
        private RectTransform _treeBtnRt;

        // Transient toast banner
        private GameObject _tipBox;
        private TextMeshProUGUI _tipText;
        private float _tipTimer;

        // Bottom-center floating slim dock
        private Transform _dockRoot;
        private readonly Dictionary<string, Button> _toolButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Image> _toolButtonBgs = new Dictionary<string, Image>();
        private readonly Dictionary<string, TextMeshProUGUI> _toolButtonTexts = new Dictionary<string, TextMeshProUGUI>();

        // Active Skills beside dock
        private GameObject _skillsGroupGo;
        private Button _rapidTampBtn;
        private Image _rapidTampCdOverlay;
        private TextMeshProUGUI _rapidTampLabel;
        private Button _waveBreakerBtn;
        private Image _waveBreakerCdOverlay;
        private TextMeshProUGUI _waveBreakerLabel;

        // Right-edge collapsible helper/equipment drawer
        private GameObject _rightDrawerRoot;
        private Button _rightTabBtn;
        private Image _rightTabImg;
        private GameObject _rightCardGo;
        private GameObject _helperListGo;
        private GameObject _equipListGo;
        private readonly Dictionary<string, Button> _helperButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, TextMeshProUGUI> _helperTexts = new Dictionary<string, TextMeshProUGUI>();
        private bool _rightExpanded;
        private bool _showingToolsTab;

        // Modals
        private GameObject _settlementModal;
        private TextMeshProUGUI _settlementTitleText;
        private TextMeshProUGUI _settlementLinesText;
        private TextMeshProUGUI _settlementGlassText;
        private Button _settlementNextBtn;
        private TextMeshProUGUI _settlementNextLabel;
        private GameObject _endingModal;
        private GameObject _settingsModal;
        private TextMeshProUGUI _settingsSaveInfo;
        private GameObject _debugPanel;
        private TextMeshProUGUI _debugSpeedText;

        // Floating world texts
        private readonly List<FloatingEntry> _floatingPool = new List<FloatingEntry>(24);
        private Transform _floatingRoot;
        private float _uiRefreshTimer;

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
            _gm.OnOpenSkillTree += OpenSkillTreeUi;
            _gm.OnNewRunStarted += OnNewRunStarted;
            _gm.OnToolChanged += HandleToolOrUnlockChanged;
            _gm.Wallet.OnChanged += RefreshResources;
            _gm.State.OnChanged += HandleStateChanged;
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
            _gm.OnOpenSkillTree -= OpenSkillTreeUi;
            _gm.OnNewRunStarted -= OnNewRunStarted;
            _gm.OnToolChanged -= HandleToolOrUnlockChanged;
            if (_gm.Wallet != null) _gm.Wallet.OnChanged -= RefreshResources;
            if (_gm.State != null) _gm.State.OnChanged -= HandleStateChanged;
            if (_gm.HelperSystem != null) _gm.HelperSystem.OnHelpersChanged -= RefreshHelpers;
        }

        private void HandleStateChanged()
        {
            RefreshResources();
            RefreshVisibilityByUnlocks();
            RebuildDockButtons();
            RebuildHelperButtons();
            RebuildEquipmentButtons();
        }

        private void HandleToolOrUnlockChanged()
        {
            RefreshVisibilityByUnlocks();
            RebuildDockButtons();
            RefreshDockHighlights();
        }

        private void OnNewRunStarted()
        {
            _settlementModal?.SetActive(false);
            _endingModal?.SetActive(false);
            _skillTree?.Close(false);
            _rightExpanded = false;
            if (_rightCardGo != null) _rightCardGo.SetActive(false);
            RefreshVisibilityByUnlocks();
            RebuildDockButtons();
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

            BuildFloatingResourcePills(root);
            BuildFloatingWaveTimeline(root);
            BuildTopRightButtons(root);
            BuildTransientToast(root);
            BuildBottomFloatingDock(root);
            BuildCollapsibleRightDrawer(root);

            BuildSettlementModal(root);
            BuildEndingModal(root);
            BuildSettingsModal(root);
            BuildDebugPanel(root);

            _skillTree = gameObject.AddComponent<SkillTreeController>();
            _skillTree.Build(root, _gm, _font);
        }

        private void BuildFloatingResourcePills(Transform root)
        {
            var row = new GameObject("ResourcePills", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(root, false);
            var rt = row.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(12, -12);
            rt.sizeDelta = new Vector2(460, 42);

            var hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            _sandPill = CreatePill(row.transform, "SandPill", 108, UiBuilderHelper.Hex("#D9B26F"), out _sandText);
            _waterPill = CreatePill(row.transform, "WaterPill", 96, UiBuilderHelper.WaterTeal, out _waterText);
            _shellPill = CreatePill(row.transform, "ShellPill", 106, UiBuilderHelper.ShovelYellow, out _shellText);
            _glassPill = CreatePill(row.transform, "GlassPill", 106, UiBuilderHelper.Hex("#7ACCE8"), out _glassText);
        }

        private GameObject CreatePill(Transform parent, string name, float width, Color dotColor, out TextMeshProUGUI txt)
        {
            var box = UiBuilderHelper.CreatePanel(name, parent, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(width, 40), new Color(1f, 0.96f, 0.86f, 0.92f), true);
            box.sizeDelta = new Vector2(width, 40);
            UiBuilderHelper.CreatePanel("Dot", box, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, -8), new Vector2(16, 8), dotColor, false);
            txt = UiBuilderHelper.CreateText("Val", box, "0", _font, 16f, UiBuilderHelper.NavyInk, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-22, 0));
            return box.gameObject;
        }

        private void BuildFloatingWaveTimeline(Transform root)
        {
            var card = UiBuilderHelper.CreatePanel(
                "WaveTimeline", root,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(-180, -68), new Vector2(180, -10),
                new Color(1f, 0.96f, 0.86f, 0.90f), true);

            _stageTitleText = UiBuilderHelper.CreateText("StageTitle", card, "스테이지 1", _font, 15f, UiBuilderHelper.NavyInk, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(_stageTitleText.rectTransform, new Vector2(0, 0.48f), new Vector2(0.64f, 1), new Vector2(8, 0), new Vector2(-12, 0));

            _waveStatusText = UiBuilderHelper.CreateText("WaveStatus", card, "파도 1/3", _font, 15f, UiBuilderHelper.BucketRed, TextAlignmentOptions.MidlineRight);
            UiBuilderHelper.SetRect(_waveStatusText.rectTransform, new Vector2(0.56f, 0.48f), new Vector2(1, 1), new Vector2(-8, 0), new Vector2(-12, 0));

            var barBg = UiBuilderHelper.CreatePanel("WaveBarBg", card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 10), new Vector2(-10, 24), new Color(0.82f, 0.78f, 0.70f, 0.9f), false);
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBg, false);
            var fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            _waveFillImage = fillGo.GetComponent<Image>();
            _waveFillImage.sprite = UiBuilderHelper.WhiteSprite;
            _waveFillImage.color = UiBuilderHelper.DeepOcean;
            _waveFillImage.type = Image.Type.Filled;
            _waveFillImage.fillMethod = Image.FillMethod.Horizontal;
            _waveFillImage.fillAmount = 0f;

            // Slim Golden Fever Bar underneath wave timeline (hidden until unlocked)
            _feverBarGo = UiBuilderHelper.CreatePanel(
                "FeverBar", root,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(-120, -90), new Vector2(120, -72),
                new Color(0.24f, 0.20f, 0.14f, 0.85f), false).gameObject;
            var ffGo = new GameObject("FeverFill", typeof(RectTransform), typeof(Image));
            ffGo.transform.SetParent(_feverBarGo.transform, false);
            var ffRt = ffGo.GetComponent<RectTransform>();
            ffRt.anchorMin = Vector2.zero;
            ffRt.anchorMax = Vector2.one;
            ffRt.offsetMin = Vector2.zero;
            ffRt.offsetMax = Vector2.zero;
            _feverFillImage = ffGo.GetComponent<Image>();
            _feverFillImage.sprite = UiBuilderHelper.WhiteSprite;
            _feverFillImage.color = UiBuilderHelper.ShovelYellow;
            _feverFillImage.type = Image.Type.Filled;
            _feverFillImage.fillMethod = Image.FillMethod.Horizontal;
            _feverFillImage.fillAmount = 0f;
            _feverText = UiBuilderHelper.CreateText("FeverTxt", _feverBarGo.transform, "피버 0%", _font, 11f, Color.white);

            // Early wave call button (hidden until unlocked)
            _callWaveBtn = UiBuilderHelper.CreateButton("CallWaveBtn", root, "지금 오기", _font, 14f, UiBuilderHelper.GoodGreen, Color.white, () => _gm.CallWaveEarly());
            UiBuilderHelper.SetRect(_callWaveBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(236, -39), new Vector2(96, 40));
        }

        private void BuildTopRightButtons(Transform root)
        {
            _treeBtn = UiBuilderHelper.CreateButton("TreeBtn", root, "트리", _font, 16f, UiBuilderHelper.ShovelYellow, UiBuilderHelper.NavyInk, () =>
            {
                _gm.OpenSkillTree();
            });
            _treeBtnRt = _treeBtn.GetComponent<RectTransform>();
            _treeBtnImg = _treeBtn.GetComponent<Image>();
            UiBuilderHelper.SetRect(_treeBtnRt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-204, -32), new Vector2(74, 40));

            var pauseBtn = UiBuilderHelper.CreateButton("PauseBtn", root, "정지", _font, 15f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () => _gm.SetPaused(!_gm.Run.IsPaused));
            UiBuilderHelper.SetRect(pauseBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-132, -32), new Vector2(56, 40));

            var setBtn = UiBuilderHelper.CreateButton("SettingsBtn", root, "설정", _font, 15f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                bool next = !_settingsModal.activeSelf;
                _settingsModal.SetActive(next);
                _gm.SetPaused(next);
                if (next) _settingsSaveInfo.text = $"{SessionContext.Auth?.Email ?? "게스트"} | {_gm.SaveStatusText}";
            });
            UiBuilderHelper.SetRect(setBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-71, -32), new Vector2(54, 40));

            var dbgBtn = UiBuilderHelper.CreateButton("DebugBtn", root, "F1", _font, 13f, UiBuilderHelper.BucketRed, Color.white, () => _debugPanel.SetActive(!_debugPanel.activeSelf));
            UiBuilderHelper.SetRect(dbgBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -32), new Vector2(36, 36));
        }

        private void BuildTransientToast(Transform root)
        {
            _tipBox = UiBuilderHelper.CreatePanel(
                "ToastBanner", root,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(-260, -130), new Vector2(260, -96),
                new Color(0.12f, 0.20f, 0.28f, 0.84f), false).gameObject;
            _tipText = UiBuilderHelper.CreateText("TipText", _tipBox.transform, "", _font, 15f, Color.white);
            _tipBox.SetActive(false);
        }

        private void BuildBottomFloatingDock(Transform root)
        {
            // Main tool/build dock panel anchored cleanly at bottom-center
            var dockPanel = UiBuilderHelper.CreatePanel("BuildDock", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, Vector2.zero, new Color(1f, 0.96f, 0.86f, 0.90f), true);
            dockPanel.pivot = new Vector2(0.5f, 0f);
            dockPanel.anchoredPosition = new Vector2(0f, 10f);
            var dHlg = dockPanel.gameObject.AddComponent<HorizontalLayoutGroup>();
            dHlg.padding = new RectOffset(7, 7, 5, 5);
            dHlg.spacing = 4f;
            dHlg.childControlWidth = false;
            dHlg.childControlHeight = false;
            dHlg.childForceExpandWidth = false;
            dHlg.childForceExpandHeight = false;
            var dCsf = dockPanel.gameObject.AddComponent<ContentSizeFitter>();
            dCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            dCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _dockRoot = dockPanel;

            // Active Skills panel positioned cleanly ABOVE bottom-right so it NEVER collides with BuildDock even at 16 unlocked items!
            var skPanel = UiBuilderHelper.CreatePanel("ActiveSkillsDock", root, new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero, new Color(0.14f, 0.24f, 0.34f, 0.92f), true);
            skPanel.pivot = new Vector2(1f, 0f);
            skPanel.anchoredPosition = new Vector2(-12f, 76f);
            var sHlg = skPanel.gameObject.AddComponent<HorizontalLayoutGroup>();
            sHlg.padding = new RectOffset(6, 6, 6, 6);
            sHlg.spacing = 6f;
            sHlg.childControlWidth = false;
            sHlg.childControlHeight = false;
            sHlg.childForceExpandWidth = false;
            sHlg.childForceExpandHeight = false;
            var sCsf = skPanel.gameObject.AddComponent<ContentSizeFitter>();
            sCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            sCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _skillsGroupGo = skPanel.gameObject;

            _rapidTampBtn = CreateSkillButton(skPanel, "RapidTamp", "[Z] 다지기", UiBuilderHelper.GoodGreen, () => _gm.TryUseRapidTamp(), out _rapidTampCdOverlay, out _rapidTampLabel);
            _waveBreakerBtn = CreateSkillButton(skPanel, "WaveBreaker", "[X] 파도가르개", UiBuilderHelper.DeepOcean, () => _gm.TryUseWaveBreaker(), out _waveBreakerCdOverlay, out _waveBreakerLabel);

            RebuildDockButtons();
        }

        private Button CreateSkillButton(Transform parent, string name, string label, Color col, UnityEngine.Events.UnityAction onClick, out Image cdOverlay, out TextMeshProUGUI lbl)
        {
            var btn = UiBuilderHelper.CreateButton(name, parent, label, _font, 12f, col, Color.white, onClick);
            var rt = btn.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(88, 54);
            lbl = btn.GetComponentInChildren<TextMeshProUGUI>();

            var cdGo = new GameObject("CdOverlay", typeof(RectTransform), typeof(Image));
            cdGo.transform.SetParent(btn.transform, false);
            var cdRt = cdGo.GetComponent<RectTransform>();
            cdRt.anchorMin = Vector2.zero;
            cdRt.anchorMax = Vector2.one;
            cdRt.offsetMin = Vector2.zero;
            cdRt.offsetMax = Vector2.zero;
            cdOverlay = cdGo.GetComponent<Image>();
            cdOverlay.sprite = UiBuilderHelper.WhiteSprite;
            cdOverlay.color = new Color(0f, 0f, 0f, 0.56f);
            cdOverlay.type = Image.Type.Filled;
            cdOverlay.fillMethod = Image.FillMethod.Vertical;
            cdOverlay.fillOrigin = 0;
            cdOverlay.fillAmount = 0f;
            cdOverlay.raycastTarget = false;
            return btn;
        }

        private void RebuildDockButtons()
        {
            if (_dockRoot == null || _gm == null) return;
            foreach (Transform child in _dockRoot) Destroy(child.gameObject);
            _toolButtons.Clear();
            _toolButtonBgs.Clear();
            _toolButtonTexts.Clear();

            var order = _gm.GetVisibleToolOrder();
            for (int i = 0; i < order.Count; i++)
            {
                string id = order[i];
                string hk = i < 9 ? (i + 1).ToString() : (i == 9 ? "0" : "");
                string prefix = string.IsNullOrEmpty(hk) ? "" : $"[{hk}] ";
                string label;
                if (id == "dig") label = $"{prefix}모래 퍼기";
                else if (id == "water") label = $"{prefix}물 긷기";
                else if (id == "repair") label = $"{prefix}수리";
                else
                {
                    var bDef = _gm.Database.GetBuilding(id);
                    string nm = bDef != null ? bDef.DisplayName : id;
                    string cost = bDef == null ? "" :
                                  bDef.Id == "trench" ? "+모래" :
                                  bDef.BaseShellCost > 0 ? $"조{bDef.BaseShellCost:0}" :
                                  bDef.BaseWaterCost > 0 ? $"모{bDef.BaseSandCost:0} 물{bDef.BaseWaterCost:0}" :
                                  $"모{bDef.BaseSandCost:0}";
                    label = $"{prefix}{nm}\n<size=10>{cost}</size>";
                }

                string capturedId = id;
                float btnW = order.Count >= 13 ? 72f : (order.Count > 8 ? 76f : 84f);
                float fSize = order.Count >= 13 ? 10.5f : 12f;
                var btn = UiBuilderHelper.CreateButton($"Dock_{id}", _dockRoot, label, _font, fSize, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () => _gm.SelectTool(capturedId));
                var rt = btn.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(btnW, 52f);
                var lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.rectTransform.offsetMin = new Vector2(3f, 5f);
                    lbl.rectTransform.offsetMax = new Vector2(-3f, -2f);
                }
                _toolButtons[id] = btn;
                _toolButtonBgs[id] = btn.GetComponent<Image>();
                _toolButtonTexts[id] = btn.GetComponentInChildren<TextMeshProUGUI>();
            }
            RefreshDockHighlights();
        }

        private void RefreshDockHighlights()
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
            }
        }

        private void BuildCollapsibleRightDrawer(Transform root)
        {
            _rightDrawerRoot = new GameObject("RightDrawer", typeof(RectTransform));
            _rightDrawerRoot.transform.SetParent(root, false);
            var rRt = _rightDrawerRoot.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(1, 0.5f);
            rRt.anchorMax = new Vector2(1, 0.5f);
            rRt.pivot = new Vector2(1, 0.5f);
            rRt.anchoredPosition = new Vector2(-10, -10);
            rRt.sizeDelta = new Vector2(236, 368);

            _rightTabBtn = UiBuilderHelper.CreateButton("DrawerTab", _rightDrawerRoot.transform, "일꾼 / 장비", _font, 14f, UiBuilderHelper.ShovelYellow, UiBuilderHelper.NavyInk, () =>
            {
                _rightExpanded = !_rightExpanded;
                _rightCardGo.SetActive(_rightExpanded);
                if (_rightExpanded)
                {
                    if (!_gm.State.AreHelpersUnlocked && _gm.State.IsEquipmentUnlocked) SwitchRightTab(true);
                    else RefreshHelpers();
                }
            });
            _rightTabImg = _rightTabBtn.GetComponent<Image>();
            UiBuilderHelper.SetRect(_rightTabBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-56, -20), new Vector2(110, 36));

            _rightCardGo = UiBuilderHelper.CreatePanel("DrawerCard", _rightDrawerRoot.transform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-232, 0), new Vector2(0, -42), new Color(1f, 0.96f, 0.86f, 0.94f), true).gameObject;

            var tabH = UiBuilderHelper.CreateButton("TabH", _rightCardGo.transform, "일꾼", _font, 14f, UiBuilderHelper.ShovelYellow, UiBuilderHelper.NavyInk, () => SwitchRightTab(false));
            UiBuilderHelper.SetRect(tabH.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(4, -20), new Vector2(-10, 32));

            var tabE = UiBuilderHelper.CreateButton("TabE", _rightCardGo.transform, "장비", _font, 14f, UiBuilderHelper.DeepOcean, Color.white, () => SwitchRightTab(true));
            UiBuilderHelper.SetRect(tabE.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(-4, -20), new Vector2(-10, 32));

            _helperListGo = CreateVlgChild("HelperList", _rightCardGo.transform, 4f);
            _equipListGo = CreateVlgChild("EquipList", _rightCardGo.transform, 4f);
            _equipListGo.SetActive(false);
            _rightCardGo.SetActive(false);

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

        private void SwitchRightTab(bool showTools)
        {
            _showingToolsTab = showTools;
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

        private void RebuildEquipmentButtons()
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
                        RebuildEquipmentButtons();
                });
                btn.interactable = !owned && _gm.Wallet.CanAfford(0, 0, t.ShellCost);
            }
        }

        private void RefreshVisibilityByUnlocks()
        {
            if (_gm == null || _gm.State == null) return;
            var st = _gm.State;
            _sandPill?.SetActive(true);
            _waterPill?.SetActive(st.IsWaterUnlocked);
            _shellPill?.SetActive(st.AreShellsUnlocked);
            _glassPill?.SetActive(st.HasCompletedFirstRun || st.SeaGlass > 0);
            _feverBarGo?.SetActive(st.IsFeverUnlocked);
            _callWaveBtn?.gameObject.SetActive(st.IsCallWaveUnlocked);
            _treeBtn?.gameObject.SetActive(st.HasCompletedFirstRun || st.SeaGlass > 0);

            bool hasRapid = st.IsRapidTampUnlocked;
            bool hasBreak = st.IsWaveBreakerUnlocked;
            _skillsGroupGo?.SetActive(hasRapid || hasBreak);
            _rapidTampBtn?.gameObject.SetActive(hasRapid);
            _waveBreakerBtn?.gameObject.SetActive(hasBreak);

            _rightDrawerRoot?.SetActive(st.AreHelpersUnlocked || st.IsEquipmentUnlocked);
        }

        private void BuildSettlementModal(Transform root)
        {
            _settlementModal = UiBuilderHelper.CreatePanel("SettlementModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiBuilderHelper.OverlayDim, false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _settlementModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-280, -195), new Vector2(280, 195), UiBuilderHelper.CreamSolid, true);

            _settlementTitleText = UiBuilderHelper.CreateText("Title", card, "정산", _font, 32f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(_settlementTitleText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -34), new Vector2(0, 48));

            _settlementLinesText = UiBuilderHelper.CreateText("Lines", card, "", _font, 19f, UiBuilderHelper.NavyInk, TextAlignmentOptions.Center);
            UiBuilderHelper.SetRect(_settlementLinesText.rectTransform, new Vector2(0, 0.30f), new Vector2(1, 0.78f), new Vector2(0, 0), new Vector2(-48, 0));

            _settlementGlassText = UiBuilderHelper.CreateText("GlassGain", card, "", _font, 28f, UiBuilderHelper.DeepOcean);
            UiBuilderHelper.SetRect(_settlementGlassText.rectTransform, new Vector2(0, 0.19f), new Vector2(1, 0.33f), Vector2.zero, Vector2.zero);

            var treeBtn = UiBuilderHelper.CreateButton("OpenTreeBtn", card, "스킬 트리 열기", _font, 21f, UiBuilderHelper.ShovelYellow, UiBuilderHelper.NavyInk, () =>
            {
                _settlementModal.SetActive(false);
                _gm.OpenSkillTree();
            });
            UiBuilderHelper.SetRect(treeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-115, 42), new Vector2(210, 52));

            _settlementNextBtn = UiBuilderHelper.CreateButton("NextStageBtn", card, "다음 스테이지", _font, 21f, UiBuilderHelper.BucketRed, Color.white, () =>
            {
                _settlementModal.SetActive(false);
                _gm.StartNextTideFromShop();
            });
            _settlementNextLabel = _settlementNextBtn.GetComponentInChildren<TextMeshProUGUI>();
            UiBuilderHelper.SetRect(_settlementNextBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(115, 42), new Vector2(210, 52));

            _settlementModal.SetActive(false);
        }

        private void OpenSettlement(SettlementSummary s)
        {
            _settlementModal.SetActive(true);
            if (s.Victory)
            {
                _settlementTitleText.text = $"스테이지 {s.StageNumber} 방어 성공!";
                _settlementTitleText.color = UiBuilderHelper.GoodGreen;
                string expand = s.MapExpanded ? $"\n<color=#E8483B>[맵 확장!] {_gm.Database.GetBeachTierName(s.NewBeachTier)} 해금!</color>" : "";
                _settlementLinesText.text =
                    $"막아낸 파도: {s.WavesCleared} / {s.TotalWaves}\n" +
                    $"생존 구조물: {s.SurvivingCount} / {s.TotalBuiltCount}{expand}";
                _settlementNextLabel.text = s.StageNumber < _gm.State.HighestUnlockedStage ? "다음 스테이지" : "다시 도전";
            }
            else
            {
                _settlementTitleText.text = "본성이 무너졌어요!";
                _settlementTitleText.color = UiBuilderHelper.BucketRed;
                _settlementLinesText.text =
                    $"스테이지 {s.StageNumber} | 버틴 파도: {s.WavesCleared} / {s.TotalWaves}\n" +
                    $"스킬 트리에서 강해지고 다시 도전해요!";
                _settlementNextLabel.text = "다시 도전";
            }
            _settlementGlassText.text = $"바다유리 +{s.SeaGlassEarned} 획득!";
            _gm.AudioManager?.PlayGlass();
        }

        private void OpenSkillTreeUi()
        {
            _settlementModal?.SetActive(false);
            _endingModal?.SetActive(false);
            _skillTree?.Open(_gm.State.CurrentStage);
        }

        private void BuildEndingModal(Transform root)
        {
            _endingModal = UiBuilderHelper.CreatePanel("EndingModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.06f, 0.08f, 0.18f, 0.72f), false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _endingModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330, -185), new Vector2(330, 185), UiBuilderHelper.CreamSolid, true);

            var title = UiBuilderHelper.CreateText("EndTitle", card, "최후의 대조수 방어 성공!", _font, 36f, UiBuilderHelper.BucketRed);
            UiBuilderHelper.SetRect(title.rectTransform, new Vector2(0, 0.65f), new Vector2(1, 0.96f), Vector2.zero, Vector2.zero);

            var body = UiBuilderHelper.CreateText("EndBody", card, "50스테이지 대조수를 버텨냈어요!\n작은 모래 더미가 등대와 성문이 있는\n빛나는 해변 왕국이 되었어요.", _font, 21f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(body.rectTransform, new Vector2(0, 0.25f), new Vector2(1, 0.66f), Vector2.zero, new Vector2(-40, 0));

            var contBtn = UiBuilderHelper.CreateButton("ContinueBtn", card, "스킬 트리로", _font, 21f, UiBuilderHelper.DeepOcean, Color.white, () =>
            {
                _endingModal.SetActive(false);
                _gm.OpenSkillTree();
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

            _settingsSaveInfo = UiBuilderHelper.CreateText("SaveInfo", card, "", _font, 15f, UiBuilderHelper.MutedInk);
            UiBuilderHelper.SetRect(_settingsSaveInfo.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -68), new Vector2(0, 26));

            var exportBtn = UiBuilderHelper.CreateButton("ExportBtn", card, "세이브 복사 (내보내기)", _font, 18f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                GUIUtility.systemCopyBuffer = SessionContext.Repository.ExportBase64(_gm.State.ToSaveData());
                _settingsSaveInfo.text = "클립보드에 저장 문자열 복사 완료!";
            });
            UiBuilderHelper.SetRect(exportBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(320, 44));

            var importBtn = UiBuilderHelper.CreateButton("ImportBtn", card, "클립보드 불러오기", _font, 18f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                var loaded = SessionContext.Repository.ImportBase64(GUIUtility.systemCopyBuffer);
                if (loaded != null) { _gm.State.LoadFromSaveData(loaded); _settingsModal.SetActive(false); _gm.StartRun(); }
                else _settingsSaveInfo.text = "올바른 세이브 문자열이 아닙니다.";
            });
            UiBuilderHelper.SetRect(importBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(320, 44));

            var resetBtn = UiBuilderHelper.CreateButton("ResetBtn", card, "처음부터 다시하기", _font, 18f, UiBuilderHelper.BucketRed, Color.white, () => { _settingsModal.SetActive(false); _gm.ResetSaveCompletely(); });
            UiBuilderHelper.SetRect(resetBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -222), new Vector2(320, 44));

            var titleBtn = UiBuilderHelper.CreateButton("ToTitleBtn", card, "타이틀로", _font, 18f, UiBuilderHelper.DeepOcean, Color.white, () => _gm.ReturnToTitle());
            UiBuilderHelper.SetRect(titleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-88, 38), new Vector2(150, 44));

            var closeBtn = UiBuilderHelper.CreateButton("CloseBtn", card, "닫기", _font, 18f, UiBuilderHelper.GoodGreen, Color.white, () => { _settingsModal.SetActive(false); _gm.SetPaused(false); });
            UiBuilderHelper.SetRect(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(88, 38), new Vector2(150, 44));

            _settingsModal.SetActive(false);
        }

        private void BuildDebugPanel(Transform root)
        {
            _debugPanel = UiBuilderHelper.CreatePanel("DebugPanel", root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-272, -310), new Vector2(-10, -58), new Color(0.14f, 0.19f, 0.26f, 0.94f), false).gameObject;
            var dp = _debugPanel.transform;

            _debugSpeedText = UiBuilderHelper.CreateText("DbgTitle", dp, "개발 패널 (F1) | x1", _font, 15f, UiBuilderHelper.ShovelYellow);
            UiBuilderHelper.SetRect(_debugSpeedText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -16), new Vector2(0, 26));

            AddDbgBtn(dp, "x1", 8, -36, 56, () => { _gm.SetTimeSpeed(1f); _debugSpeedText.text = "개발 패널 (F1) | x1"; });
            AddDbgBtn(dp, "x3", 68, -36, 56, () => { _gm.SetTimeSpeed(3f); _debugSpeedText.text = "개발 패널 (F1) | x3"; });
            AddDbgBtn(dp, "x10", 128, -36, 60, () => { _gm.SetTimeSpeed(10f); _debugSpeedText.text = "개발 패널 (F1) | x10"; });
            AddDbgBtn(dp, "닫기", 192, -36, 60, () => _debugPanel.SetActive(false));

            AddDbgBtn(dp, "+모래 1000", 8, -72, 120, () => { _gm.Wallet.AddSand(1000, true); _gm.Run.MoundRevealedThisRun = true; HandleToolOrUnlockChanged(); });
            AddDbgBtn(dp, "+물 500", 134, -72, 118, () => _gm.Wallet.AddWater(500, true));

            AddDbgBtn(dp, "+조개 500", 8, -108, 120, () => _gm.Wallet.AddShells(500, true));
            AddDbgBtn(dp, "+유리 200", 134, -108, 118, () => { _gm.State.SeaGlass += 200; _gm.State.HasCompletedFirstRun = true; _gm.State.NotifyChanged(); });

            AddDbgBtn(dp, "스킬 쿨 초기화", 8, -144, 120, () => _gm.ActiveSkills?.ResetCooldowns());
            AddDbgBtn(dp, "즉시 만조", 134, -144, 118, () => _gm.TideClock.TriggerHighTideNow());

            AddDbgBtn(dp, "전체 해금", 8, -180, 120, () => { _gm.DebugUnlockAllForTest(); RefreshAll(); });
            AddDbgBtn(dp, "스킬 트리", 134, -180, 118, () => _gm.OpenSkillTree());

            AddDbgBtn(dp, "스테이지 +1", 8, -216, 120, () => { _gm.State.HighestUnlockedStage = Mathf.Max(_gm.State.HighestUnlockedStage, Mathf.Min(50, _gm.State.CurrentStage + 1)); _gm.SelectStageAndStart(_gm.State.CurrentStage + 1); });
            AddDbgBtn(dp, "스테이지 +10", 134, -216, 118, () => { int ns = Mathf.Min(50, _gm.State.CurrentStage + 10); _gm.State.HighestUnlockedStage = Mathf.Max(_gm.State.HighestUnlockedStage, ns); _gm.SelectStageAndStart(ns); });

            _debugPanel.SetActive(false);
        }

        private void AddDbgBtn(Transform parent, string label, float x, float y, float w, UnityEngine.Events.UnityAction onClick)
        {
            var btn = UiBuilderHelper.CreateButton("Dbg_" + label, parent, label, _font, 13f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, onClick);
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
            RefreshVisibilityByUnlocks();
            RefreshDockHighlights();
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

        private void RefreshHelpers()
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

            if (_rightTabImg != null)
                _rightTabImg.color = anyAffordable ? new Color(1f, 0.92f, 0.58f, 1f) : Color.white;
        }

        private void ShowTip(string text)
        {
            if (string.IsNullOrEmpty(text) || _tipText == null) return;
            _tipText.text = text;
            _tipBox.SetActive(true);
            _tipTimer = 3.6f;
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
                var txt = UiBuilderHelper.CreateText($"Float_{_floatingPool.Count}", _floatingRoot, "", _font, 19f, color);
                txt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                txt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                txt.rectTransform.sizeDelta = new Vector2(220f, 34f);
                entry = new FloatingEntry { Rt = txt.rectTransform, Txt = txt };
                _floatingPool.Add(entry);
            }

            entry.WorldPos = wp;
            entry.Life = 0.95f;
            entry.MaxLife = 0.95f;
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
            string boss = (clock.CurrentStage % 10 == 0) ? " [보스]" : "";
            _stageTitleText.text = $"S{clock.CurrentStage}{boss} | {_gm.State.GetBeachTierLabel()}";

            var nextWave = clock.PeekNextWaveSpec();
            int readLv = _gm.State.GetUpgradeLevel("read_sea");
            string threat = "";
            if (readLv >= 2)
            {
                threat = nextWave.IsGreatTide ? " [대조수]" : nextWave.IsHighTideWave ? " [만조!]" : nextWave.IsBigWave ? " [강함]" : " [약함]";
            }
            else if (nextWave.IsHighTideWave || nextWave.IsGreatTide)
            {
                threat = " [만조]";
            }
            int dispWave = Mathf.Clamp(clock.WaveCount + (_gm.WaveDirector.Phase == WavePhase.Idle && !clock.HighTideTriggered ? 1 : 0), 1, clock.TotalWaves);
            _waveStatusText.text = $"파도 {dispWave}/{clock.TotalWaves}{threat}";
            _waveFillImage.fillAmount = clock.NormalizedProgress;
            _waveFillImage.color = (nextWave.IsHighTideWave || nextWave.IsGreatTide || nextWave.IsBossWave)
                ? UiBuilderHelper.BucketRed
                : UiBuilderHelper.DeepOcean;

            if (_gm.State.IsFeverUnlocked)
            {
                var f = _gm.Fever;
                _feverFillImage.fillAmount = f.NormalizedFill;
                _feverFillImage.color = f.IsActive ? UiBuilderHelper.BucketRed : UiBuilderHelper.ShovelYellow;
                _feverText.text = f.IsActive ? $"피버 x2! {f.FeverTimeLeft:0}초" : $"피버 {Mathf.RoundToInt(f.NormalizedFill * 100f)}%";
            }

            if (_callWaveBtn != null && _callWaveBtn.gameObject.activeSelf)
                _callWaveBtn.interactable = _gm.WaveDirector.Phase == WavePhase.Idle && !clock.HighTideTriggered;

            // Pulse [트리] button gently when affordable upgrades exist
            if (_treeBtn != null && _treeBtn.gameObject.activeSelf && _gm.Shop != null)
            {
                bool hasBuy = _gm.Shop.HasAnyAffordableUpgrade();
                _treeBtnRt.localScale = hasBuy ? Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.06f) : Vector3.one;
                if (_treeBtnImg != null)
                    _treeBtnImg.color = hasBuy ? new Color(1f, 0.96f, 0.72f, 1f) : Color.white;
            }

            // Active skill cooldown overlays
            if (_gm.ActiveSkills != null)
            {
                var sk = _gm.ActiveSkills;
                if (_rapidTampBtn != null && _rapidTampBtn.gameObject.activeSelf)
                {
                    float r = sk.RapidTampMaxCooldown > 0f ? sk.RapidTampCooldownLeft / sk.RapidTampMaxCooldown : 0f;
                    _rapidTampCdOverlay.fillAmount = r;
                    _rapidTampBtn.interactable = sk.RapidTampCooldownLeft <= 0f;
                    _rapidTampLabel.text = sk.RapidTampCooldownLeft > 0f ? $"[Z] {Mathf.CeilToInt(sk.RapidTampCooldownLeft)}초" : "[Z] 다지기";
                }
                if (_waveBreakerBtn != null && _waveBreakerBtn.gameObject.activeSelf)
                {
                    float r = sk.WaveBreakerMaxCooldown > 0f ? sk.WaveBreakerCooldownLeft / sk.WaveBreakerMaxCooldown : 0f;
                    _waveBreakerCdOverlay.fillAmount = r;
                    _waveBreakerBtn.interactable = sk.WaveBreakerCooldownLeft <= 0f;
                    _waveBreakerLabel.text = sk.WaveBreakerCooldownLeft > 0f ? $"[X] {Mathf.CeilToInt(sk.WaveBreakerCooldownLeft)}초" : (sk.IsWaveBreakerPrimed ? "[X] 대기중" : "[X] 파도가르개");
                }
            }

            if (_tipTimer > 0f)
            {
                _tipTimer -= Time.unscaledDeltaTime;
                if (_tipTimer <= 0f) _tipBox.SetActive(false);
            }

            _uiRefreshTimer += Time.unscaledDeltaTime;
            if (_uiRefreshTimer >= 0.30f)
            {
                _uiRefreshTimer = 0f;
                if (_rightExpanded)
                {
                    if (!_showingToolsTab) RefreshHelpers();
                    else RebuildEquipmentButtons();
                }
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
                fe.Rt.position = cam.WorldToScreenPoint(fe.WorldPos + new Vector3(0f, p * 0.85f, 0f));
                Color col = fe.Txt.color;
                col.a = 1f - p * p;
                fe.Txt.color = col;
            }
        }
    }
}
