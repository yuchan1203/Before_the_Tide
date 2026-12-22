using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Prestige;
using BeforeTheTide.Water;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    public class GameUiController : MonoBehaviour
    {
        private GameManager _gm;
        private TMP_FontAsset _font;
        private Canvas _canvas;
        private FloatingTextPool _floatingTexts;
        private RightDrawerController _rightDrawer;
        private GameModalsController _modals;
        private DebugPanelController _debugPanel;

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

        // Top-right floating utility buttons (no mid-run skill tree access)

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
            _rightDrawer?.RebuildHelpers();
            _rightDrawer?.RebuildEquipment();
        }

        private void HandleToolOrUnlockChanged()
        {
            RefreshVisibilityByUnlocks();
            RebuildDockButtons();
            RefreshDockHighlights();
        }

        private void OnNewRunStarted()
        {
            _modals?.CloseRunModals();
            _rightDrawer?.Collapse();
            RefreshVisibilityByUnlocks();
            RebuildDockButtons();
            _rightDrawer?.RebuildHelpers();
            _rightDrawer?.RebuildEquipment();
            RefreshAll();
        }

        private void BuildUiTree()
        {
            _canvas = UiBuilderHelper.CreateMainCanvas("GameHudCanvas", transform);
            var root = _canvas.transform;

            _floatingTexts = gameObject.AddComponent<FloatingTextPool>();
            _floatingTexts.Build(root, _gm, _font);

            BuildFloatingResourcePills(root);
            BuildFloatingWaveTimeline(root);
            BuildTopRightButtons(root);
            BuildTransientToast(root);
            BuildBottomFloatingDock(root);

            _rightDrawer = gameObject.AddComponent<RightDrawerController>();
            _rightDrawer.Build(root, _gm, _font);

            _modals = gameObject.AddComponent<GameModalsController>();
            _modals.Build(root, _gm, _font);

            _debugPanel = gameObject.AddComponent<DebugPanelController>();
            _debugPanel.Build(root, _gm, _font, HandleToolOrUnlockChanged, RefreshAll);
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

            _sandPill = CreatePill(row.transform, "SandPill", 122, "sand", UiBuilderHelper.Hex("#D9B26F"), out _sandText);
            _waterPill = CreatePill(row.transform, "WaterPill", 110, "water", UiBuilderHelper.WaterTeal, out _waterText);
            _shellPill = CreatePill(row.transform, "ShellPill", 112, "shell", UiBuilderHelper.ShovelYellow, out _shellText);
            _glassPill = CreatePill(row.transform, "GlassPill", 116, "glass", UiBuilderHelper.Hex("#7ACCE8"), out _glassText);
        }

        private GameObject CreatePill(Transform parent, string name, float width, string iconId, Color fallbackColor, out TextMeshProUGUI txt)
        {
            var box = UiBuilderHelper.CreatePanel(name, parent, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(width, 42), new Color(1f, 0.96f, 0.86f, 0.94f), true);
            box.sizeDelta = new Vector2(width, 42);

            Sprite iconSprite = _gm != null && _gm.VisualCatalog != null ? _gm.VisualCatalog.GetIcon(iconId) : null;
            if (iconSprite != null)
            {
                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(box, false);
                var irt = iconGo.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0, 0.5f);
                irt.anchorMax = new Vector2(0, 0.5f);
                irt.pivot = new Vector2(0, 0.5f);
                irt.anchoredPosition = new Vector2(8f, 0f);
                irt.sizeDelta = new Vector2(26f, 26f);
                var iImg = iconGo.GetComponent<Image>();
                iImg.sprite = iconSprite;
                iImg.preserveAspect = true;
                iImg.raycastTarget = false;
            }
            else
            {
                UiBuilderHelper.CreatePanel("Dot", box, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, -8), new Vector2(16, 8), fallbackColor, false);
            }

            txt = UiBuilderHelper.CreateText("Val", box, "0", _font, 16f, UiBuilderHelper.NavyInk, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(18, 0), new Vector2(-38, 0));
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
            _waveFillImage = CreateHorizontalFill(barBg, "Fill", UiBuilderHelper.DeepOcean);

            // Slim Golden Fever Bar underneath wave timeline (hidden until unlocked)
            _feverBarGo = UiBuilderHelper.CreatePanel(
                "FeverBar", root,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(-120, -90), new Vector2(120, -72),
                new Color(0.24f, 0.20f, 0.14f, 0.85f), false).gameObject;
            _feverFillImage = CreateHorizontalFill(_feverBarGo.transform, "FeverFill", UiBuilderHelper.ShovelYellow);
            _feverText = UiBuilderHelper.CreateText("FeverTxt", _feverBarGo.transform, "피버 0%", _font, 11f, Color.white);

            // Early wave call button (hidden until unlocked)
            _callWaveBtn = UiBuilderHelper.CreateButton("CallWaveBtn", root, "지금 오기", _font, 14f, UiBuilderHelper.GoodGreen, Color.white, () => _gm.CallWaveEarly());
            UiBuilderHelper.SetRect(_callWaveBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(236, -39), new Vector2(96, 40));
        }

        private static Image CreateHorizontalFill(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = UiBuilderHelper.WhiteSprite;
            img.color = color;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 0f;
            return img;
        }

        private void BuildTopRightButtons(Transform root)
        {
            var pauseBtn = CreateIconUtilButton("PauseBtn", root, "pause", "", UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () => _gm.SetPaused(!_gm.Run.IsPaused));
            UiBuilderHelper.SetRect(pauseBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-136, -32), new Vector2(44, 40));

            var setBtn = CreateIconUtilButton("SettingsBtn", root, "settings", "", UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () => _modals?.ToggleSettings());
            UiBuilderHelper.SetRect(setBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-84, -32), new Vector2(44, 40));

            var dbgBtn = UiBuilderHelper.CreateButton("DebugBtn", root, "F1", _font, 13f, UiBuilderHelper.BucketRed, Color.white, () => _debugPanel?.Toggle());
            UiBuilderHelper.SetRect(dbgBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-34, -32), new Vector2(40, 38));
        }

        private Button CreateIconUtilButton(string name, Transform parent, string iconId, string label, Color bgCol, Color txtCol, UnityEngine.Events.UnityAction onClick)
        {
            Sprite sp = _gm != null && _gm.VisualCatalog != null ? _gm.VisualCatalog.GetIcon(iconId) : null;
            var btn = UiBuilderHelper.CreateButton(name, parent, sp != null && string.IsNullOrEmpty(label) ? "" : label, _font, 15f, bgCol, txtCol, onClick);
            if (sp != null)
            {
                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(btn.transform, false);
                var irt = iconGo.GetComponent<RectTransform>();
                if (string.IsNullOrEmpty(label))
                {
                    irt.anchorMin = new Vector2(0.5f, 0.5f);
                    irt.anchorMax = new Vector2(0.5f, 0.5f);
                    irt.anchoredPosition = new Vector2(0f, 1f);
                    irt.sizeDelta = new Vector2(24f, 24f);
                }
                else
                {
                    irt.anchorMin = new Vector2(0f, 0.5f);
                    irt.anchorMax = new Vector2(0f, 0.5f);
                    irt.pivot = new Vector2(0f, 0.5f);
                    irt.anchoredPosition = new Vector2(8f, 1f);
                    irt.sizeDelta = new Vector2(22f, 22f);
                    var lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
                    if (lbl != null)
                    {
                        lbl.alignment = TextAlignmentOptions.MidlineLeft;
                        lbl.rectTransform.offsetMin = new Vector2(34f, 4f);
                        lbl.rectTransform.offsetMax = new Vector2(-6f, -2f);
                    }
                }
                var img = iconGo.GetComponent<Image>();
                img.sprite = sp;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            return btn;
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
            var dockPanel = CreateAutoSizedDockPanel("BuildDock", root, new Vector2(0.5f, 0), new Vector2(0f, 10f), new Color(1f, 0.96f, 0.86f, 0.90f), new RectOffset(7, 7, 5, 5), 4f);
            _dockRoot = dockPanel;

            // Active Skills panel positioned cleanly ABOVE bottom-right so it never collides with BuildDock
            var skPanel = CreateAutoSizedDockPanel("ActiveSkillsDock", root, new Vector2(1f, 0f), new Vector2(-12f, 76f), new Color(0.14f, 0.24f, 0.34f, 0.92f), new RectOffset(6, 6, 6, 6), 6f);
            _skillsGroupGo = skPanel.gameObject;

            _rapidTampBtn = CreateSkillButton(skPanel, "RapidTamp", "[Z] 다지기", UiBuilderHelper.GoodGreen, () => _gm.TryUseRapidTamp(), out _rapidTampCdOverlay, out _rapidTampLabel);
            _waveBreakerBtn = CreateSkillButton(skPanel, "WaveBreaker", "[X] 파도가르개", UiBuilderHelper.DeepOcean, () => _gm.TryUseWaveBreaker(), out _waveBreakerCdOverlay, out _waveBreakerLabel);

            RebuildDockButtons();
        }

        private static RectTransform CreateAutoSizedDockPanel(string name, Transform root, Vector2 anchorAndPivot, Vector2 anchoredPos, Color bgColor, RectOffset padding, float spacing)
        {
            var panel = UiBuilderHelper.CreatePanel(name, root, anchorAndPivot, anchorAndPivot, Vector2.zero, Vector2.zero, bgColor, true);
            panel.pivot = anchorAndPivot;
            panel.anchoredPosition = anchoredPos;
            var hlg = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = padding;
            hlg.spacing = spacing;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            var csf = panel.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return panel;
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
                string label = FormatToolLabel(id, "");

                string capturedId = id;
                float btnW = order.Count >= 13 ? 72f : (order.Count > 8 ? 78f : 86f);
                float btnH = 74f;
                float fSize = order.Count >= 13 ? 10.5f : 11.5f;
                var btn = UiBuilderHelper.CreateButton($"Dock_{id}", _dockRoot, label, _font, fSize, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () => _gm.SelectTool(capturedId));
                btn.GetComponent<RectTransform>().sizeDelta = new Vector2(btnW, btnH);

                Sprite iconSprite = _gm.VisualCatalog != null ? _gm.VisualCatalog.GetIcon(id) : null;
                var lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (iconSprite != null)
                {
                    var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                    iconGo.transform.SetParent(btn.transform, false);
                    var irt = iconGo.GetComponent<RectTransform>();
                    irt.anchorMin = new Vector2(0.5f, 1f);
                    irt.anchorMax = new Vector2(0.5f, 1f);
                    irt.pivot = new Vector2(0.5f, 1f);
                    irt.anchoredPosition = new Vector2(0f, -6f);
                    irt.sizeDelta = new Vector2(32f, 32f);
                    var iImg = iconGo.GetComponent<Image>();
                    iImg.sprite = iconSprite;
                    iImg.preserveAspect = true;
                    iImg.raycastTarget = false;

                    if (lbl != null)
                    {
                        lbl.alignment = TextAlignmentOptions.Bottom;
                        lbl.lineSpacing = -6f;
                        lbl.rectTransform.offsetMin = new Vector2(3f, 6f);
                        lbl.rectTransform.offsetMax = new Vector2(-3f, -38f);
                    }
                }
                else if (lbl != null)
                {
                    lbl.rectTransform.offsetMin = new Vector2(3f, 5f);
                    lbl.rectTransform.offsetMax = new Vector2(-3f, -2f);
                }

                if (!string.IsNullOrEmpty(hk))
                {
                    var hkTxt = UiBuilderHelper.CreateText("Hotkey", btn.transform, hk, _font, 11f, UiBuilderHelper.MutedInk, TextAlignmentOptions.TopLeft, false);
                    hkTxt.rectTransform.offsetMin = new Vector2(6f, 0f);
                    hkTxt.rectTransform.offsetMax = new Vector2(0f, -4f);
                }

                _toolButtons[id] = btn;
                _toolButtonBgs[id] = btn.GetComponent<Image>();
                _toolButtonTexts[id] = lbl;
            }
            RefreshDockHighlights();
        }

        private string FormatToolLabel(string id, string prefix)
        {
            if (id == "dig") return $"{prefix}모래 퍼기";
            if (id == "water") return $"{prefix}물 긷기";
            if (id == "repair") return $"{prefix}수리";

            var bDef = _gm.Database.GetBuilding(id);
            string nm = bDef != null ? bDef.DisplayName : id;
            string cost = bDef == null ? "" :
                          bDef.Id == "trench" ? "+모래" :
                          bDef.BaseShellCost > 0 ? $"조{bDef.BaseShellCost:0}" :
                          bDef.BaseWaterCost > 0 ? $"모{bDef.BaseSandCost:0} 물{bDef.BaseWaterCost:0}" :
                          $"모{bDef.BaseSandCost:0}";
            return $"{prefix}{nm}\n<size=10>{cost}</size>";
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

            bool hasRapid = st.IsRapidTampUnlocked;
            bool hasBreak = st.IsWaveBreakerUnlocked;
            _skillsGroupGo?.SetActive(hasRapid || hasBreak);
            _rapidTampBtn?.gameObject.SetActive(hasRapid);
            _waveBreakerBtn?.gameObject.SetActive(hasBreak);

            _rightDrawer?.SetVisible(st.AreHelpersUnlocked || st.IsEquipmentUnlocked);
        }

        private void OpenSettlement(SettlementSummary s) => _modals?.OpenSettlement(s);
        private void OpenEnding() => _modals?.OpenEnding();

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
            _sandText.text = $"{NumberFormat.Format(_gm.Wallet.Sand)}";
            _waterText.text = $"{NumberFormat.Format(_gm.Wallet.Water)}";
            _shellText.text = $"{NumberFormat.Format(_gm.Wallet.Shells)}";
            _glassText.text = $"{NumberFormat.Format(_gm.State.SeaGlass)}";
        }

        private void RefreshHelpers() => _rightDrawer?.RefreshHelpers();

        private void ShowTip(string text)
        {
            if (string.IsNullOrEmpty(text) || _tipText == null) return;
            _tipText.text = text;
            _tipBox.SetActive(true);
            _tipTimer = 3.6f;
        }

        private void SpawnFloatingText(int cellIdx, string text, Color color) => _floatingTexts?.Spawn(cellIdx, text, color);

        private void Update()
        {
            if (_gm == null || !_gm.IsReady) return;

            _debugPanel?.CheckToggleHotkey();
            UpdateWaveTimeline();
            UpdateFeverBar();
            UpdateActiveSkillCooldowns();

            float dt = Time.unscaledDeltaTime;
            UpdateToastTimer(dt);
            _rightDrawer?.TickRefresh(dt);
            _floatingTexts?.Tick(dt);
        }

        private void UpdateWaveTimeline()
        {
            var clock = _gm.TideClock;
            string boss = (clock.CurrentStage == _gm.Database.MaxStage || clock.CurrentStage == 5) ? " [보스]" : "";
            _stageTitleText.text = $"S{clock.CurrentStage}{boss} | {_gm.State.GetBeachTierLabel()}";

            var nextWave = clock.PeekNextWaveSpec();
            int readLv = _gm.State.GetUpgradeLevel("read_sea");
            string threat = "";
            if (readLv >= 1)
                threat = nextWave.IsGreatTide ? " [대조수]" : nextWave.IsHighTideWave ? " [만조!]" : nextWave.IsBigWave ? " [강함]" : " [약함]";
            else if (nextWave.IsHighTideWave || nextWave.IsGreatTide)
                threat = " [만조]";

            int dispWave = Mathf.Clamp(clock.WaveCount + (_gm.WaveDirector.Phase == WavePhase.Idle && !clock.HighTideTriggered ? 1 : 0), 1, clock.TotalWaves);
            if (_gm.WaveDirector.Phase == WavePhase.Preview)
                _waveStatusText.text = $"파도 {dispWave}/{clock.TotalWaves} | 예고 {Mathf.RoundToInt(_gm.WaveDirector.CurrentWave.HeightCm)}cm{threat}";
            else
                _waveStatusText.text = $"파도 {dispWave}/{clock.TotalWaves}{threat}";
            _waveFillImage.fillAmount = clock.NormalizedProgress;
            _waveFillImage.color = (nextWave.IsHighTideWave || nextWave.IsGreatTide || nextWave.IsBossWave)
                ? UiBuilderHelper.BucketRed
                : UiBuilderHelper.DeepOcean;

            if (_callWaveBtn != null && _callWaveBtn.gameObject.activeSelf)
                _callWaveBtn.interactable = _gm.WaveDirector.Phase == WavePhase.Idle && !clock.HighTideTriggered;
        }

        private void UpdateFeverBar()
        {
            if (!_gm.State.IsFeverUnlocked) return;
            var f = _gm.Fever;
            _feverFillImage.fillAmount = f.NormalizedFill;
            _feverFillImage.color = f.IsActive ? UiBuilderHelper.BucketRed : UiBuilderHelper.ShovelYellow;
            _feverText.text = f.IsActive ? $"피버 x2! {f.FeverTimeLeft:0}초" : $"피버 {Mathf.RoundToInt(f.NormalizedFill * 100f)}%";
        }

        private void UpdateActiveSkillCooldowns()
        {
            if (_gm.ActiveSkills == null) return;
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

        private void UpdateToastTimer(float dt)
        {
            if (_tipTimer <= 0f) return;
            _tipTimer -= dt;
            if (_tipTimer <= 0f) _tipBox.SetActive(false);
        }
    }
}
