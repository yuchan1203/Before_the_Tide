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

        // Left Tool Palette
        private Transform _toolListRoot;
        private readonly Dictionary<string, Button> _toolButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Image> _toolButtonBgs = new Dictionary<string, Image>();
        private readonly Dictionary<string, TextMeshProUGUI> _toolButtonTexts = new Dictionary<string, TextMeshProUGUI>();

        // Right Helper Panel
        private GameObject _helperBody;
        private readonly Dictionary<string, Button> _helperButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, TextMeshProUGUI> _helperTexts = new Dictionary<string, TextMeshProUGUI>();
        private bool _helpersExpanded = true;

        // Bottom Bar
        private TextMeshProUGUI _tipText;
        private GameObject _tipBox;
        private float _tipTimer;
        private TextMeshProUGUI _hoverText;

        // Modals
        private GameObject _equipmentModal;
        private Transform _equipListRoot;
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

        // Refresh throttle
        private float _uiRefreshTimer;

        private readonly (string id, string label, string hotkey)[] _basicTools =
        {
            ("dig", "퍼기", "1"),
            ("water", "물 긷기", "2"),
            ("repair", "수리", "3")
        };

        public void Initialize(GameManager gm)
        {
            _gm = gm;
            _font = gm.DefaultFont;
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
            BuildRightHelperPanel(root);
            BuildBottomBar(root);

            BuildEquipmentModal(root);
            BuildSettlementModal(root);
            BuildShopModal(root);
            BuildEndingModal(root);
            BuildSettingsModal(root);
            BuildDebugPanel(root);
        }

        private void BuildTopBar(Transform root)
        {
            var bar = UiBuilderHelper.CreatePanel("TopBar", root, new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -76), new Vector2(-10, -8), UiBuilderHelper.CreamBg, true);

            // Resources (left)
            _sandText = CreateResBadge(bar, "SandBadge", 10, 114, "모래 0", UiBuilderHelper.Hex("#D9B26F"));
            _waterText = CreateResBadge(bar, "WaterBadge", 130, 108, "물 0", UiBuilderHelper.WaterTeal);
            _shellText = CreateResBadge(bar, "ShellBadge", 244, 114, "조개 0", UiBuilderHelper.ShovelYellow);
            _glassText = CreateResBadge(bar, "GlassBadge", 364, 114, "유리 0", UiBuilderHelper.Hex("#8AD2E8"));

            // Tide Clock (center-right, guaranteed clear of left badges and right buttons)
            var clockPanel = UiBuilderHelper.CreatePanel("ClockPanel", bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-130, -28), new Vector2(360, 28), UiBuilderHelper.SandPanel, true);
            _tideTitleText = UiBuilderHelper.CreateText("TideTitle", clockPanel, "1번째 밀물 | 해변 A", _font, 17f, UiBuilderHelper.NavyInk, TextAlignmentOptions.Left);
            UiBuilderHelper.SetRect(_tideTitleText.rectTransform, new Vector2(0, 0.52f), new Vector2(0.68f, 1), new Vector2(10, 0), new Vector2(-10, 0));

            _tideTimerText = UiBuilderHelper.CreateText("TideTimer", clockPanel, "05:00", _font, 20f, UiBuilderHelper.NavyInk, TextAlignmentOptions.Right);
            UiBuilderHelper.SetRect(_tideTimerText.rectTransform, new Vector2(0.68f, 0.52f), new Vector2(1, 1), new Vector2(-10, 0), new Vector2(-10, 0));

            var progressBg = UiBuilderHelper.CreatePanel("ProgressBg", clockPanel, new Vector2(0, 0), new Vector2(1, 0), new Vector2(8, 17), new Vector2(-8, 29), new Color(0.85f, 0.80f, 0.68f), false);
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
            _tideFillImage.fillAmount = 0f;

            _waveCountdownText = UiBuilderHelper.CreateText("WaveText", clockPanel, "다음 파도 00:20", _font, 15f, UiBuilderHelper.MutedInk, TextAlignmentOptions.Center);
            UiBuilderHelper.SetRect(_waveCountdownText.rectTransform, new Vector2(0, 0), new Vector2(1, 0.34f), Vector2.zero, Vector2.zero);

            // Right utility buttons
            var pauseBtn = UiBuilderHelper.CreateButton("PauseBtn", bar, "정지", _font, 18f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                _gm.SetPaused(!_gm.Run.IsPaused);
            });
            UiBuilderHelper.SetRect(pauseBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-190, 0), new Vector2(72, 42));

            var setBtn = UiBuilderHelper.CreateButton("SettingsBtn", bar, "설정", _font, 18f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                bool next = !_settingsModal.activeSelf;
                _settingsModal.SetActive(next);
                _gm.SetPaused(next);
                if (next) _settingsSaveInfo.text = $"{SessionContext.Auth?.Email ?? "게스트"} · {_gm.SaveStatusText}";
            });
            UiBuilderHelper.SetRect(setBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-112, 0), new Vector2(72, 42));

            var dbgBtn = UiBuilderHelper.CreateButton("DebugBtn", bar, "개발", _font, 18f, UiBuilderHelper.BucketRed, Color.white, () =>
            {
                _debugPanel.SetActive(!_debugPanel.activeSelf);
            });
            UiBuilderHelper.SetRect(dbgBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-38, 0), new Vector2(64, 42));
        }

        private TextMeshProUGUI CreateResBadge(Transform parent, string name, float xPos, float width, string initialText, Color accentColor)
        {
            var box = UiBuilderHelper.CreatePanel(name, parent, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(xPos, -24), new Vector2(xPos + width, 24), UiBuilderHelper.SandPanel, true);
            var dot = UiBuilderHelper.CreatePanel("Dot", box, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, -11), new Vector2(16, 11), accentColor, false);
            _ = dot;
            var txt = UiBuilderHelper.CreateText("Val", box, initialText, _font, 17f, UiBuilderHelper.NavyInk, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(txt.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(11, 0), new Vector2(-22, 0));
            return txt;
        }

        private void BuildLeftToolPalette(Transform root)
        {
            var panel = UiBuilderHelper.CreatePanel("ToolPalette", root, new Vector2(0, 0), new Vector2(0, 1), new Vector2(10, 74), new Vector2(174, -84), UiBuilderHelper.CreamBg, true);
            var hdr = UiBuilderHelper.CreateText("Header", panel, "도구 / 건설", _font, 19f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(hdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -20), new Vector2(0, 32));

            var scrollContent = new GameObject("ToolList", typeof(RectTransform), typeof(VerticalLayoutGroup));
            scrollContent.transform.SetParent(panel, false);
            var rt = scrollContent.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 1);
            rt.offsetMin = new Vector2(6, 6);
            rt.offsetMax = new Vector2(-6, -38);

            var vlg = scrollContent.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = true;
            vlg.childForceExpandWidth = true;

            _toolListRoot = scrollContent.transform;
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
            {
                AddToolButton(bt.id, $"[{bt.hotkey}] {bt.label}");
            }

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
            var btn = UiBuilderHelper.CreateButton($"Tool_{id}", _toolListRoot, label, _font, 16f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                _gm.SelectTool(capturedId);
            });
            _toolButtons[id] = btn;
            _toolButtonBgs[id] = btn.GetComponent<Image>();
            _toolButtonTexts[id] = btn.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void BuildRightHelperPanel(Transform root)
        {
            var panel = UiBuilderHelper.CreatePanel("HelperPanel", root, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-212, 74), new Vector2(-10, -84), UiBuilderHelper.CreamBg, true);
            var hdr = UiBuilderHelper.CreateText("Header", panel, "함께 쌓는 일꾼", _font, 18f, UiBuilderHelper.NavyInk, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(hdr.rectTransform, new Vector2(0, 1), new Vector2(0.75f, 1), new Vector2(10, -20), new Vector2(-10, 32));

            var toggleBtn = UiBuilderHelper.CreateButton("Toggle", panel, "접기", _font, 15f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                _helpersExpanded = !_helpersExpanded;
                _helperBody.SetActive(_helpersExpanded);
            });
            UiBuilderHelper.SetRect(toggleBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-32, -20), new Vector2(52, 28));

            _helperBody = new GameObject("HelperBody", typeof(RectTransform), typeof(VerticalLayoutGroup));
            _helperBody.transform.SetParent(panel, false);
            var rt = _helperBody.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 1);
            rt.offsetMin = new Vector2(6, 6);
            rt.offsetMax = new Vector2(-6, -40);

            var vlg = _helperBody.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = true;
            vlg.childForceExpandWidth = true;

            RebuildHelperButtons();
        }

        private void RebuildHelperButtons()
        {
            if (_helperBody == null || _gm == null) return;
            foreach (Transform child in _helperBody.transform) Destroy(child.gameObject);
            _helperButtons.Clear();
            _helperTexts.Clear();

            foreach (var h in _gm.Database.Helpers)
            {
                string id = h.Id;
                var btn = UiBuilderHelper.CreateButton($"Helper_{id}", _helperBody.transform, h.DisplayName, _font, 15f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
                {
                    bool shift = Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
                    if (_gm.HelperSystem.TryBuy(id, shift ? 10 : 1))
                    {
                        _gm.AudioManager?.PlayUiClick();
                        RefreshHelpers();
                    }
                });
                var txt = btn.GetComponentInChildren<TextMeshProUGUI>();
                txt.alignment = TextAlignmentOptions.Center;
                _helperButtons[id] = btn;
                _helperTexts[id] = txt;
            }
            RefreshHelpers();
        }

        private void BuildBottomBar(Transform root)
        {
            var bar = UiBuilderHelper.CreatePanel("BottomBar", root, new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 8), new Vector2(-10, 66), UiBuilderHelper.CreamBg, true);

            _tipBox = UiBuilderHelper.CreatePanel("TipBubble", bar, new Vector2(0, 0.5f), new Vector2(0.55f, 0.5f), new Vector2(10, -22), new Vector2(0, 22), UiBuilderHelper.SandPanel, true).gameObject;
            _tipText = UiBuilderHelper.CreateText("TipText", _tipBox.transform, "할머니: 해변 아무 칸이나 클릭해서 모래를 퍼 볼까요?", _font, 17f, UiBuilderHelper.NavyInk, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(_tipText.rectTransform, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-20, 0));

            _hoverText = UiBuilderHelper.CreateText("HoverInfo", bar, "", _font, 17f, UiBuilderHelper.MutedInk, TextAlignmentOptions.Center);
            UiBuilderHelper.SetRect(_hoverText.rectTransform, new Vector2(0.56f, 0), new Vector2(0.84f, 1), Vector2.zero, Vector2.zero);

            var equipBtn = UiBuilderHelper.CreateButton("EquipShopBtn", bar, "도구 상점", _font, 20f, UiBuilderHelper.ShovelYellow, UiBuilderHelper.NavyInk, () =>
            {
                OpenEquipmentModal();
            });
            UiBuilderHelper.SetRect(equipBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-95, 0), new Vector2(170, 44));
        }

        private void BuildEquipmentModal(Transform root)
        {
            _equipmentModal = UiBuilderHelper.CreatePanel("EquipmentModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiBuilderHelper.OverlayDim, false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _equipmentModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-340, -230), new Vector2(340, 230), UiBuilderHelper.CreamSolid, true);

            var hdr = UiBuilderHelper.CreateText("Title", card, "모래놀이 도구 상점 (조개로 구매)", _font, 26f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(hdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -30), new Vector2(0, 44));

            var grid = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup));
            grid.transform.SetParent(card, false);
            var grt = grid.GetComponent<RectTransform>();
            grt.anchorMin = Vector2.zero;
            grt.anchorMax = Vector2.one;
            grt.offsetMin = new Vector2(18, 66);
            grt.offsetMax = new Vector2(-18, -60);
            var glg = grid.GetComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(310, 56);
            glg.spacing = new Vector2(12, 8);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;
            _equipListRoot = grid.transform;

            var closeBtn = UiBuilderHelper.CreateButton("CloseBtn", card, "닫기", _font, 22f, UiBuilderHelper.BucketRed, Color.white, () => _equipmentModal.SetActive(false));
            UiBuilderHelper.SetRect(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(160, 44));

            _equipmentModal.SetActive(false);
        }

        private void OpenEquipmentModal()
        {
            _equipmentModal.SetActive(true);
            foreach (Transform c in _equipListRoot) Destroy(c.gameObject);

            foreach (var t in _gm.Database.Tools)
            {
                if (t.ShellCost <= 0) continue;
                string id = t.Id;
                string curId = t.Kind == ToolKind.Sand ? _gm.Run.EquippedSandToolId : _gm.Run.EquippedWaterToolId;
                var curTool = _gm.Database.GetTool(curId);
                bool owned = curTool != null && curTool.TierIndex >= t.TierIndex;
                string kindTxt = t.Kind == ToolKind.Sand ? "퍼기" : "물";
                string label = owned
                    ? $"{t.DisplayName} (보유/상위 사용 중)"
                    : $"{t.DisplayName} ({kindTxt} +{t.Power})\n조개 {NumberFormat.Format(t.ShellCost)}";

                var btn = UiBuilderHelper.CreateButton($"Equip_{id}", _equipListRoot, label, _font, 16f, owned ? UiBuilderHelper.Hex("#D8D2C5") : UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
                {
                    if (_gm.TryBuyEquipmentTool(id))
                        OpenEquipmentModal();
                });
                btn.interactable = !owned && _gm.Wallet.CanAfford(0, 0, t.ShellCost);
            }
        }

        private void BuildSettlementModal(Transform root)
        {
            _settlementModal = UiBuilderHelper.CreatePanel("SettlementModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiBuilderHelper.OverlayDim, false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _settlementModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-280, -210), new Vector2(280, 210), UiBuilderHelper.CreamSolid, true);

            var title = UiBuilderHelper.CreateText("Title", card, "밀물 정산!", _font, 34f, UiBuilderHelper.NavyInk);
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
            UiBuilderHelper.SetRect(openShopBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 42), new Vector2(260, 52));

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
            var card = UiBuilderHelper.CreatePanel("Card", _shopModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460, -280), new Vector2(460, 280), UiBuilderHelper.CreamSolid, true);

            _shopGlassHeader = UiBuilderHelper.CreateText("ShopHeader", card, "바다유리 병 · 보유 0", _font, 28f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(_shopGlassHeader.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -28), new Vector2(0, 44));

            var tabBroad = UiBuilderHelper.CreateButton("TabBroad", card, "넓히기(파랑)", _font, 19f, UiBuilderHelper.Hex("#5AA7D6"), Color.white, () => OpenGlassShop(UpgradeBranch.Broaden));
            UiBuilderHelper.SetRect(tabBroad.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-260, -76), new Vector2(180, 40));

            var tabHigh = UiBuilderHelper.CreateButton("TabHigh", card, "높이기(모래)", _font, 19f, UiBuilderHelper.Hex("#D4A85E"), Color.white, () => OpenGlassShop(UpgradeBranch.Heighten));
            UiBuilderHelper.SetRect(tabHigh.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-60, -76), new Vector2(180, 40));

            var tabDef = UiBuilderHelper.CreateButton("TabDef", card, "막기(초록)", _font, 19f, UiBuilderHelper.Hex("#56B06A"), Color.white, () => OpenGlassShop(UpgradeBranch.Defend));
            UiBuilderHelper.SetRect(tabDef.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(140, -76), new Vector2(180, 40));

            var tabEnd = UiBuilderHelper.CreateButton("TabEnd", card, "대조수", _font, 19f, UiBuilderHelper.BucketRed, Color.white, () => OpenGlassShop(UpgradeBranch.Ending));
            UiBuilderHelper.SetRect(tabEnd.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(315, -76), new Vector2(130, 40));

            var list = new GameObject("ShopList", typeof(RectTransform), typeof(GridLayoutGroup));
            list.transform.SetParent(card, false);
            var lrt = list.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(18, 78);
            lrt.offsetMax = new Vector2(-18, -108);
            var glg = list.GetComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(286, 108);
            glg.spacing = new Vector2(12, 10);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 3;
            _shopListRoot = list.transform;

            var nextBtn = UiBuilderHelper.CreateButton("NextTideBtn", card, "다음 썰물로!", _font, 26f, UiBuilderHelper.BucketRed, Color.white, () =>
            {
                _shopModal.SetActive(false);
                _gm.StartNextTideFromShop();
            });
            UiBuilderHelper.SetRect(nextBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 38), new Vector2(280, 52));

            _shopModal.SetActive(false);
        }

        public void OpenGlassShop(UpgradeBranch branch)
        {
            _selectedBranch = branch;
            _shopModal.SetActive(true);
            _shopGlassHeader.text = $"바다유리 병 · 보유 {NumberFormat.Format(_gm.State.SeaGlass)}  (다음: {_gm.State.TideNumber}번째 밀물)";

            foreach (Transform c in _shopListRoot) Destroy(c.gameObject);
            foreach (var u in _gm.Database.Upgrades)
            {
                if (u.Branch != branch) continue;
                int lv = _gm.State.GetUpgradeLevel(u.Id);
                bool canBuy = _gm.Shop.CanBuy(u, out int cost, out string reason);
                string status = lv >= u.MaxLevel
                    ? $"[완료] Lv.{lv}/{u.MaxLevel}"
                    : canBuy ? $"유리 {cost} · Lv.{lv}/{u.MaxLevel}" : $"{reason} · Lv.{lv}/{u.MaxLevel}";

                string label = $"{u.DisplayName}\n{u.Description}\n{status}";
                string id = u.Id;
                Color bg = lv >= u.MaxLevel ? UiBuilderHelper.Hex("#D4E4C8") : (canBuy ? UiBuilderHelper.SandPanel : UiBuilderHelper.Hex("#DFDCD5"));
                var btn = UiBuilderHelper.CreateButton($"Upg_{id}", _shopListRoot, label, _font, 15f, bg, UiBuilderHelper.NavyInk, () =>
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
            var card = UiBuilderHelper.CreatePanel("Card", _endingModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-320, -180), new Vector2(320, 180), UiBuilderHelper.CreamSolid, true);

            var title = UiBuilderHelper.CreateText("EndTitle", card, "저녁 먹자!", _font, 44f, UiBuilderHelper.BucketRed);
            UiBuilderHelper.SetRect(title.rectTransform, new Vector2(0, 0.65f), new Vector2(1, 0.96f), Vector2.zero, Vector2.zero);

            var body = UiBuilderHelper.CreateText("EndBody", card, "노을 속 대조수를 버텨냈어요!\n1판의 손바닥만 한 모래 더미가\n등대와 마을이 있는 해변 도시가 되었어요.", _font, 22f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(body.rectTransform, new Vector2(0, 0.25f), new Vector2(1, 0.66f), new Vector2(20, 0), new Vector2(-40, 0));

            var contBtn = UiBuilderHelper.CreateButton("ContinueBtn", card, "바다유리 상점으로", _font, 21f, UiBuilderHelper.DeepOcean, Color.white, () =>
            {
                _endingModal.SetActive(false);
                _gm.OpenGlassShopFromSettlement();
                OpenGlassShop(UpgradeBranch.Broaden);
            });
            UiBuilderHelper.SetRect(contBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-115, 42), new Vector2(200, 48));

            var titleBtn = UiBuilderHelper.CreateButton("TitleBtn", card, "타이틀로", _font, 21f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () => _gm.ReturnToTitle());
            UiBuilderHelper.SetRect(titleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(115, 42), new Vector2(160, 48));

            _endingModal.SetActive(false);
        }

        private void OpenEnding()
        {
            _endingModal.SetActive(true);
        }

        private void BuildSettingsModal(Transform root)
        {
            _settingsModal = UiBuilderHelper.CreatePanel("SettingsModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiBuilderHelper.OverlayDim, false).gameObject;
            var card = UiBuilderHelper.CreatePanel("Card", _settingsModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-240, -190), new Vector2(240, 190), UiBuilderHelper.CreamSolid, true);

            var title = UiBuilderHelper.CreateText("Title", card, "설정", _font, 28f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -30), new Vector2(0, 42));

            _settingsSaveInfo = UiBuilderHelper.CreateText("SaveInfo", card, "", _font, 16f, UiBuilderHelper.MutedInk);
            UiBuilderHelper.SetRect(_settingsSaveInfo.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -68), new Vector2(0, 26));

            var exportBtn = UiBuilderHelper.CreateButton("ExportBtn", card, "세이브 복사 (내보내기)", _font, 19f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                string b64 = SessionContext.Repository.ExportBase64(_gm.State.ToSaveData());
                GUIUtility.systemCopyBuffer = b64;
                _settingsSaveInfo.text = "클립보드에 저장 문자열 복사 완료!";
            });
            UiBuilderHelper.SetRect(exportBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(320, 42));

            var importBtn = UiBuilderHelper.CreateButton("ImportBtn", card, "클립보드 불러오기", _font, 19f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                var loaded = SessionContext.Repository.ImportBase64(GUIUtility.systemCopyBuffer);
                if (loaded != null)
                {
                    _gm.State.LoadFromSaveData(loaded);
                    _settingsModal.SetActive(false);
                    _gm.StartRun();
                }
                else
                {
                    _settingsSaveInfo.text = "올바른 세이브 문자열이 아닙니다.";
                }
            });
            UiBuilderHelper.SetRect(importBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -168), new Vector2(320, 42));

            var resetBtn = UiBuilderHelper.CreateButton("ResetBtn", card, "처음부터 다시하기", _font, 19f, UiBuilderHelper.BucketRed, Color.white, () =>
            {
                _settingsModal.SetActive(false);
                _gm.ResetSaveCompletely();
            });
            UiBuilderHelper.SetRect(resetBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -218), new Vector2(320, 42));

            var titleBtn = UiBuilderHelper.CreateButton("ToTitleBtn", card, "타이틀로", _font, 19f, UiBuilderHelper.DeepOcean, Color.white, () => _gm.ReturnToTitle());
            UiBuilderHelper.SetRect(titleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-88, 36), new Vector2(150, 42));

            var closeBtn = UiBuilderHelper.CreateButton("CloseBtn", card, "닫기", _font, 19f, UiBuilderHelper.WaterTeal, UiBuilderHelper.NavyInk, () =>
            {
                _settingsModal.SetActive(false);
                _gm.SetPaused(false);
            });
            UiBuilderHelper.SetRect(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(88, 36), new Vector2(150, 42));

            _settingsModal.SetActive(false);
        }

        private void BuildDebugPanel(Transform root)
        {
            _debugPanel = UiBuilderHelper.CreatePanel("DebugPanel", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(184, -270), new Vector2(440, -84), new Color(0.14f, 0.19f, 0.26f, 0.92f), true).gameObject;
            var dp = _debugPanel.transform;

            _debugSpeedText = UiBuilderHelper.CreateText("DbgTitle", dp, "개발 패널 (F1) · x1", _font, 16f, UiBuilderHelper.ShovelYellow);
            UiBuilderHelper.SetRect(_debugSpeedText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -16), new Vector2(0, 26));

            AddDbgBtn(dp, "x1", 8, -36, 56, () => { _gm.SetTimeSpeed(1f); _debugSpeedText.text = "개발 패널 (F1) · x1"; });
            AddDbgBtn(dp, "x3", 68, -36, 56, () => { _gm.SetTimeSpeed(3f); _debugSpeedText.text = "개발 패널 (F1) · x3"; });
            AddDbgBtn(dp, "x10", 128, -36, 60, () => { _gm.SetTimeSpeed(10f); _debugSpeedText.text = "개발 패널 (F1) · x10"; });
            AddDbgBtn(dp, "닫기", 192, -36, 56, () => _debugPanel.SetActive(false));

            AddDbgBtn(dp, "+모래 1000", 8, -72, 118, () => _gm.Wallet.AddSand(1000, true));
            AddDbgBtn(dp, "+물 500", 132, -72, 116, () => _gm.Wallet.AddWater(500, true));

            AddDbgBtn(dp, "+조개 500", 8, -108, 118, () => _gm.Wallet.AddShells(500, true));
            AddDbgBtn(dp, "+유리 100", 132, -108, 116, () => { _gm.State.SeaGlass += 100; _gm.State.NotifyChanged(); });

            AddDbgBtn(dp, "파도 즉시", 8, -144, 118, () => _gm.TideClock.TriggerWaveNow());
            AddDbgBtn(dp, "만조 정산", 132, -144, 116, () => _gm.TideClock.TriggerHighTideNow());

            AddDbgBtn(dp, "전체 해금", 8, -180, 118, () => { _gm.DebugUnlockAllForTest(); RebuildToolButtons(); });
            AddDbgBtn(dp, "판 +1", 132, -180, 116, () => { _gm.State.TideNumber = Mathf.Min(12, _gm.State.TideNumber + 1); _gm.StartRun(); });

            _debugPanel.SetActive(false);
        }

        private void AddDbgBtn(Transform parent, string label, float x, float y, float w, UnityEngine.Events.UnityAction onClick)
        {
            var btn = UiBuilderHelper.CreateButton("Dbg_" + label, parent, label, _font, 15f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, onClick);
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
            foreach (var kv in _toolButtonBgs)
            {
                bool selected = kv.Key == active;
                kv.Value.color = selected ? UiBuilderHelper.ShovelYellow : UiBuilderHelper.SandPanel;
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
                        txt.text = $"{hk}{bDef.DisplayName}\n<size=12>{costHint}</size>";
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
                    txt.text = $"{h.DisplayName}\n<size=12>[{h.UnlockTide}판 해금]</size>";
                    continue;
                }

                int owned = _gm.HelperSystem.GetCount(h.Id);
                bool capped = h.MaxCount > 0 && owned >= h.MaxCount;
                double cost = _gm.Database.GetHelperCost(h, owned, 1);
                int nextMs = _gm.Database.GetNextHelperMilestone(h, owned);
                string msStr = nextMs > 0 ? $"다음x2:{nextMs - owned}" : "최대배수";

                btn.interactable = !capped && _gm.Wallet.CanAfford(0, 0, cost);
                txt.text = capped
                    ? $"{h.DisplayName} x{owned} (최대)\n<size=12>{h.Description}</size>"
                    : $"{h.DisplayName} x{owned} | 조개 {NumberFormat.Format(cost)}\n<size=12>{h.Description} ({msStr})</size>";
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
            {
                if (_floatingPool[i].Life <= 0f) { entry = _floatingPool[i]; break; }
            }
            if (entry == null)
            {
                var txt = UiBuilderHelper.CreateText($"Float_{_floatingPool.Count}", _floatingRoot, "", _font, 20f, color);
                txt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                txt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                txt.rectTransform.sizeDelta = new Vector2(220f, 36f);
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

            // Tide clock display
            var clock = _gm.TideClock;
            _tideTitleText.text = $"{_gm.State.TideNumber}번째 밀물 | 해변 {_gm.State.GetBeachTierLabel()}";
            _tideTimerText.text = NumberFormat.FormatTime(clock.RemainingSec);
            _tideTimerText.color = clock.RemainingSec <= 30f ? UiBuilderHelper.BucketRed : UiBuilderHelper.NavyInk;
            _tideFillImage.fillAmount = clock.NormalizedProgress;
            _tideFillImage.color = clock.RemainingSec <= 30f ? UiBuilderHelper.BucketRed : UiBuilderHelper.DeepOcean;

            var nextWave = clock.PeekNextWaveSpec();
            int readLv = _gm.State.GetUpgradeLevel("read_sea");
            string bigHint = nextWave.IsGreatTide ? " (대조수!)" : nextWave.IsHighTideWave ? " (만조 파도!)" : nextWave.IsBigWave ? " (큰 파도!)" : "";
            string specHint = readLv >= 2 ? $" [{nextWave.HeightCm:0}cm / 양{nextWave.Volume:0}]" : "";
            _waveCountdownText.text = $"다음 파도 {NumberFormat.FormatTime(clock.NextWaveTimerSec)}{bigHint}{specHint}";
            _waveCountdownText.color = (nextWave.IsBigWave || nextWave.IsHighTideWave || nextWave.IsGreatTide)
                ? UiBuilderHelper.BucketRed
                : UiBuilderHelper.MutedInk;

            // Tip auto-hide
            if (_tipTimer > 0f)
            {
                _tipTimer -= Time.unscaledDeltaTime;
                if (_tipTimer <= 0f) _tipBox.SetActive(false);
            }

            // Hover cell tooltip
            if (_gm.GridInput.HasHoverCell)
            {
                int hx = _gm.GridInput.HoverX;
                int hy = _gm.GridInput.HoverY;
                ref var c = ref _gm.Grid.Cells[_gm.Grid.Index(hx, hy)];
                if (c.HasStructure)
                {
                    var bDef = _gm.Database.GetBuilding(c.StructureId);
                    string hpStr = c.IsStandingStructure ? $" 내구 {Mathf.CeilToInt(c.Hp)}/{Mathf.CeilToInt(c.MaxHp)}" : "";
                    _hoverText.text = $"{bDef?.DisplayName ?? c.StructureId} (높이 {c.EffectiveHeightCm:0}cm){hpStr}";
                }
                else if (c.HasShellDrop)
                {
                    _hoverText.text = $"조개 {c.ShellDropAmount}개! 클릭해서 줍기";
                }
                else
                {
                    int dist = _gm.Grid.GetDistanceToNearestWater(hx, hy);
                    _hoverText.text = $"({hx},{hy}) 지면 {c.BaseGroundCm:0}cm · 물거리 {dist}칸";
                }
            }
            else
            {
                _hoverText.text = "";
            }

            // Throttled helper button affordability refresh
            _uiRefreshTimer += Time.unscaledDeltaTime;
            if (_uiRefreshTimer >= 0.25f)
            {
                _uiRefreshTimer = 0f;
                RefreshHelpers();
            }

            // Animate floating texts
            float dt = Time.unscaledDeltaTime;
            var cam = _gm.CameraRig.Camera;
            for (int i = 0; i < _floatingPool.Count; i++)
            {
                var fe = _floatingPool[i];
                if (fe.Life <= 0f) continue;
                fe.Life -= dt;
                if (fe.Life <= 0f)
                {
                    fe.Txt.gameObject.SetActive(false);
                    continue;
                }
                float p = 1f - fe.Life / fe.MaxLife;
                Vector3 sp = cam.WorldToScreenPoint(fe.WorldPos + new Vector3(0f, p * 0.9f, 0f));
                fe.Rt.position = sp;
                Color col = fe.Txt.color;
                col.a = 1f - p * p;
                fe.Txt.color = col;
            }
        }
    }
}
