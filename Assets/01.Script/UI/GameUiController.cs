using BeforeTheTide.Core;
using BeforeTheTide.Economy;
using BeforeTheTide.Prestige;
using BeforeTheTide.Water;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    /// <summary>In-run HUD: resources, wave timeline and tools (Docs/09 rule 4-3).</summary>
    public class GameUiController : MonoBehaviour
    {
        private const float ToastSec = 3.6f;

        private GameManager _gm;
        private TMP_FontAsset _font;
        private Canvas _canvas;
        private FloatingTextPool _floatingTexts;
        private RightDrawerController _rightDrawer;
        private GameModalsController _modals;
        private DebugPanelController _debugPanel;

        private ResourcePillView _sand;
        private ResourcePillView _water;
        private ResourcePillView _shell;
        private ResourcePillView _glass;

        private TextMeshProUGUI _stageText;
        private TextMeshProUGUI _waveText;
        private Image _waveFill;
        private RectTransform _waveTrack;
        private int _tickCount = -1;
        private int _stageKey = -1;
        private int _waveKey = -1;
        private GameObject _feverGo;
        private Image _feverFill;
        private TextMeshProUGUI _feverText;
        private int _feverKey = -1;
        private Button _callWaveBtn;

        private UiMotion _toast;
        private RectTransform _toastRt;
        private TextMeshProUGUI _toastText;
        private float _toastTimer;

        private WaveBannerView _banner;
        private ToolDockView _dock;
        private GameObject _skillsGo;
        private SkillButton _tamp;
        private SkillButton _breaker;

        private sealed class SkillButton
        {
            public Button Button;
            public Image Cover;
            public TextMeshProUGUI Label;
            public int Key = -1;
        }

        public void Initialize(GameManager gm)
        {
            _gm = gm;
            _font = gm.DefaultFont;
            UiBuilderHelper.ActiveCatalog = gm.VisualCatalog;

            BuildUiTree();

            _gm.OnFloatingText += SpawnFloatingText;
            _gm.OnTipRequested += ShowTip;
            _gm.OnBanner += ShowBanner;
            _gm.OnShowSettlement += OpenSettlement;
            _gm.OnShowEnding += OpenEnding;
            _gm.OnNewRunStarted += OnNewRunStarted;
            _gm.OnToolChanged += HandleToolOrUnlockChanged;
            _gm.Wallet.OnChanged += RefreshResources;
            _gm.Wallet.OnInsufficient += HandleInsufficient;
            _gm.Harvester.OnHarvested += HandleHarvested;
            _gm.Shells.OnShellPicked += HandleShellPicked;
            _gm.State.OnChanged += HandleStateChanged;
            _gm.HelperSystem.OnHelpersChanged += RefreshHelpers;

            RefreshAll();
        }

        private void OnDestroy()
        {
            if (_gm == null) return;
            _gm.OnFloatingText -= SpawnFloatingText;
            _gm.OnTipRequested -= ShowTip;
            _gm.OnBanner -= ShowBanner;
            _gm.OnShowSettlement -= OpenSettlement;
            _gm.OnShowEnding -= OpenEnding;
            _gm.OnNewRunStarted -= OnNewRunStarted;
            _gm.OnToolChanged -= HandleToolOrUnlockChanged;
            if (_gm.Wallet != null)
            {
                _gm.Wallet.OnChanged -= RefreshResources;
                _gm.Wallet.OnInsufficient -= HandleInsufficient;
            }
            if (_gm.Harvester != null) _gm.Harvester.OnHarvested -= HandleHarvested;
            if (_gm.Shells != null) _gm.Shells.OnShellPicked -= HandleShellPicked;
            if (_gm.State != null) _gm.State.OnChanged -= HandleStateChanged;
            if (_gm.HelperSystem != null) _gm.HelperSystem.OnHelpersChanged -= RefreshHelpers;
        }

        private void HandleStateChanged()
        {
            RefreshResources();
            RefreshVisibilityByUnlocks();
            _dock.Refresh();
            _rightDrawer?.Rebuild();
        }

        private void HandleToolOrUnlockChanged()
        {
            RefreshVisibilityByUnlocks();
            _dock.Refresh();
        }

        private void OnNewRunStarted()
        {
            _modals?.CloseRunModals();
            _rightDrawer?.Collapse();
            _rightDrawer?.Rebuild();
            RefreshAll();
        }

        private void BuildUiTree()
        {
            _canvas = UiBuilderHelper.CreateMainCanvas("GameHudCanvas", transform);
            var root = _canvas.transform;

            _floatingTexts = gameObject.AddComponent<FloatingTextPool>();
            _floatingTexts.Build(root, _gm, _font);

            BuildResources(root);
            BuildWaveTimeline(root);
            BuildTopRightButtons(root);
            BuildToast(root);
            _banner = new WaveBannerView(root, _font);
            _dock = new ToolDockView(root, _gm, _font);
            BuildSkills(root);

            _rightDrawer = gameObject.AddComponent<RightDrawerController>();
            _rightDrawer.Build(root, _gm, _font);

            _modals = gameObject.AddComponent<GameModalsController>();
            _modals.Build(root, _gm, _font);

            _debugPanel = gameObject.AddComponent<DebugPanelController>();
            _debugPanel.Build(root, _gm, _font, HandleToolOrUnlockChanged, RefreshAll);
        }

        private void BuildResources(Transform root)
        {
            var row = new GameObject("ResourcePills", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(root, false);
            var rt = row.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(16, -16);
            rt.sizeDelta = new Vector2(440, 44);

            var lay = row.GetComponent<HorizontalLayoutGroup>();
            lay.spacing = 4f;
            lay.childControlWidth = false;
            lay.childControlHeight = false;
            lay.childForceExpandWidth = false;
            lay.childForceExpandHeight = false;

            _sand = new ResourcePillView(row.transform, "SandPill", "sand", _font);
            _water = new ResourcePillView(row.transform, "WaterPill", "water", _font);
            _shell = new ResourcePillView(row.transform, "ShellPill", "shell", _font);
            _glass = new ResourcePillView(row.transform, "GlassPill", "glass", _font);
        }

        private void BuildWaveTimeline(Transform root)
        {
            var card = UiBuilderHelper.CreatePanel("WaveTimeline", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-172, -84), new Vector2(172, -16), UiTheme.Paper);

            _stageText = UiBuilderHelper.CreateText("Stage", card, "", _font, UiTheme.Body, UiTheme.Ink, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(_stageText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -21), new Vector2(-32, 26));
            _waveText = UiBuilderHelper.CreateText("Wave", card, "", _font, UiTheme.Body, UiTheme.Ink, TextAlignmentOptions.MidlineRight);
            UiBuilderHelper.SetRect(_waveText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -21), new Vector2(-32, 26));

            _waveFill = UiBuilderHelper.CreateBar("WaveBar", card, UiTheme.PaperShade, UiTheme.Sea, out _waveTrack);
            UiBuilderHelper.SetRect(_waveTrack, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 21), new Vector2(-32, 16));

            _feverFill = UiBuilderHelper.CreateBar("FeverBar", root, UiTheme.Ink, UiTheme.GoldSand, out var feverRt);
            UiBuilderHelper.SetRect(feverRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -102), new Vector2(240, 24));
            _feverGo = feverRt.gameObject;
            _feverText = UiBuilderHelper.CreateText("FeverText", feverRt, "", _font, UiTheme.Caption, Color.white);
            UiTheme.ApplyOutline(_feverText);

            _callWaveBtn = UiBuilderHelper.CreateButton("CallWaveBtn", root, "지금 오기", _font, UiTheme.Body, UiTheme.Sea, Color.white, () => _gm.CallWaveEarly());
            UiBuilderHelper.SetRect(_callWaveBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(240, -44), new Vector2(120, 52));
        }

        private void BuildTopRightButtons(Transform root)
        {
            CreateIconButton("PauseBtn", root, "pause", -96f, () => _gm.SetPaused(!_gm.Run.IsPaused));
            CreateIconButton("SettingsBtn", root, "settings", -40f, () => _modals?.ToggleSettings());
        }

        private void CreateIconButton(string name, Transform root, string iconId, float x, UnityEngine.Events.UnityAction onClick)
        {
            var btn = UiBuilderHelper.CreateButton(name, root, "", _font, UiTheme.Body, UiTheme.Paper, UiTheme.Ink, onClick);
            UiBuilderHelper.SetRect(btn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(x, -40f), new Vector2(48, 48));
            UiBuilderHelper.CreateIcon(iconId, btn.transform, 28f, new Vector2(0.5f, 0.5f), new Vector2(0f, 3f));
        }

        private void BuildToast(Transform root)
        {
            var box = UiBuilderHelper.CreatePanel("Toast", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero, UiTheme.Paper);
            box.pivot = new Vector2(0.5f, 1f);
            box.anchoredPosition = new Vector2(0f, -124f);
            _toastRt = box;
            box.GetComponent<Image>().raycastTarget = false;
            var lay = box.gameObject.AddComponent<HorizontalLayoutGroup>();
            lay.padding = new RectOffset(20, 20, 8, 12);
            var fit = box.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _toastText = UiBuilderHelper.CreateText("Text", box, "", _font, UiTheme.Body, UiTheme.Ink);
            _toastText.textWrappingMode = TextWrappingModes.NoWrap;
            _toast = UiMotion.On(box);
            box.gameObject.SetActive(false);
        }

        private void BuildSkills(Transform root)
        {
            var panel = ToolDockView.CreateRowPanel("ActiveSkillsDock", root, new Vector2(0f, 0f), new Vector2(16f, 124f), UiTheme.PaperShade, 8, 4f);
            _skillsGo = panel.gameObject;
            _tamp = CreateSkillButton(panel, "RapidTamp", "Z", "repair", () => _gm.TryUseRapidTamp());
            _breaker = CreateSkillButton(panel, "WaveBreaker", "X", "wave_breaker", () => _gm.TryUseWaveBreaker());
        }

        private SkillButton CreateSkillButton(Transform parent, string name, string hotkey, string iconId, UnityEngine.Events.UnityAction onClick)
        {
            var s = new SkillButton { Button = UiBuilderHelper.CreateButton(name, parent, "", _font, UiTheme.Caption, UiTheme.Paper, UiTheme.Ink, onClick) };
            s.Button.GetComponent<RectTransform>().sizeDelta = new Vector2(96, 84);
            UiBuilderHelper.CreateIcon(iconId, s.Button.transform, 36f, new Vector2(0.5f, 1f), new Vector2(0f, -28f));

            var coverGo = new GameObject("Cooldown", typeof(RectTransform), typeof(Image));
            coverGo.transform.SetParent(s.Button.transform, false);
            var rt = coverGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            s.Cover = coverGo.GetComponent<Image>();
            s.Cover.sprite = UiShapes.Pill;
            s.Cover.type = Image.Type.Sliced;
            s.Cover.color = new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, 0.45f);
            s.Cover.raycastTarget = false;

            s.Label = s.Button.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            s.Label.transform.SetAsLastSibling();
            s.Label.textWrappingMode = TextWrappingModes.NoWrap;
            UiBuilderHelper.SetRect(s.Label.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 24), new Vector2(0, 20));
            var key = UiBuilderHelper.CreateText("Hotkey", s.Button.transform, hotkey, _font, UiTheme.Caption, UiTheme.InkSoft, TextAlignmentOptions.TopLeft);
            key.rectTransform.offsetMin = new Vector2(8f, 0f);
            key.rectTransform.offsetMax = new Vector2(0f, -5f);
            return s;
        }

        private void RefreshVisibilityByUnlocks()
        {
            if (_gm == null || _gm.State == null) return;
            var st = _gm.State;
            _water.SetVisible(st.IsWaterUnlocked);
            _shell.SetVisible(st.AreShellsUnlocked);
            _glass.SetVisible(st.HasCompletedFirstRun || st.SeaGlass > 0);
            _feverGo.SetActive(st.IsFeverUnlocked);
            _callWaveBtn.gameObject.SetActive(st.IsCallWaveUnlocked);

            _skillsGo.SetActive(st.IsRapidTampUnlocked || st.IsWaveBreakerUnlocked);
            _tamp.Button.gameObject.SetActive(st.IsRapidTampUnlocked);
            _breaker.Button.gameObject.SetActive(st.IsWaveBreakerUnlocked);

            _rightDrawer?.SetVisible(st.AreHelpersUnlocked || st.IsEquipmentUnlocked);
        }

        private void OpenSettlement(SettlementSummary s)
        {
            _banner.HideNow();
            _modals?.OpenSettlement(s);
        }

        private void OpenEnding()
        {
            _banner.HideNow();
            _modals?.OpenEnding();
        }

        private void RefreshAll()
        {
            RefreshResources();
            RefreshVisibilityByUnlocks();
            _dock.Refresh();
            RefreshHelpers();
        }

        private void RefreshResources()
        {
            if (_gm == null || _gm.Wallet == null || _gm.State == null) return;
            _sand.SetValue(_gm.Wallet.Sand);
            _water.SetValue(_gm.Wallet.Water);
            _shell.SetValue(_gm.Wallet.Shells);
            _glass.SetValue(_gm.State.SeaGlass);
            _dock.RefreshCosts();
        }

        private void HandleHarvested(int idx, ResourceKind kind, double amount) => PillOf(kind)?.Gain();
        private void HandleShellPicked(int idx, int amount, int combo) => _shell.Gain();
        private void HandleInsufficient(ResourceKind kind) => PillOf(kind)?.Lack();

        private ResourcePillView PillOf(ResourceKind kind)
            => kind == ResourceKind.Sand ? _sand : kind == ResourceKind.Water ? _water : kind == ResourceKind.Shell ? _shell : null;

        private void RefreshHelpers() => _rightDrawer?.RefreshHelpers();

        private void ShowTip(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _toastText.text = text;
            _toastRt.anchoredPosition = new Vector2(0f, _banner.IsShowing ? -240f : -124f);
            _toast.Show();
            _toastTimer = ToastSec;
        }

        private void ShowBanner(string title, string sub, BannerTone tone)
        {
            _toastTimer = 0f;
            _toast.Hide();
            _banner.Show(title, sub, tone);
        }

        private void SpawnFloatingText(int cellIdx, string text, Color color) => _floatingTexts?.Spawn(cellIdx, text, color);

        private void Update()
        {
            if (_gm == null || !_gm.IsReady) return;

            _debugPanel?.CheckToggleHotkey();
            UpdateWaveTimeline();
            UpdateFeverBar();
            UpdateSkills();

            float dt = Time.unscaledDeltaTime;
            if (_toastTimer > 0f)
            {
                _toastTimer -= dt;
                if (_toastTimer <= 0f) _toast.Hide();
            }
            _banner.Tick(dt);
            _sand.Tick(dt);
            _water.Tick(dt);
            _shell.Tick(dt);
            _rightDrawer?.TickRefresh(dt);
            _floatingTexts?.Tick(dt);
        }

        private void UpdateWaveTimeline()
        {
            var clock = _gm.TideClock;
            var next = clock.PeekNextWaveSpec();
            bool preview = _gm.WaveDirector.Phase == WavePhase.Preview;
            bool final = next.IsHighTideWave || next.IsGreatTide;

            UiBuilderHelper.SetBar(_waveFill, clock.NormalizedProgress);
            _waveFill.color = final || next.IsBossWave ? UiTheme.Danger : UiTheme.Sea;
            if (_tickCount != clock.TotalWaves) RebuildWaveTicks(clock.TotalWaves);

            int stageKey = clock.CurrentStage;
            if (stageKey != _stageKey)
            {
                _stageKey = stageKey;
                bool boss = clock.CurrentStage == _gm.Database.MaxStage || clock.CurrentStage == 5;
                string tag = boss ? "<color=#C9352A>보스</color>" : $"<color=#5E6B75>{_gm.State.GetBeachTierLabel()}</color>";
                _stageText.text = $"스테이지 {clock.CurrentStage}  <size={UiTheme.Caption}>{tag}</size>";
            }

            int wave = Mathf.Clamp(clock.WaveCount + (_gm.WaveDirector.Phase == WavePhase.Idle && !clock.HighTideTriggered ? 1 : 0), 1, clock.TotalWaves);
            int cm = preview ? Mathf.RoundToInt(_gm.WaveDirector.CurrentWave.HeightCm) : 0;
            bool canRead = _gm.State.GetUpgradeLevel("read_sea") >= 1;
            int threat = next.IsGreatTide ? 3 : next.IsHighTideWave ? 2 : !canRead ? 0 : next.IsBigWave ? 1 : 4;
            int key = wave + clock.TotalWaves * 100 + cm * 10000 + threat * 10000000;
            if (key != _waveKey)
            {
                _waveKey = key;
                string word = threat == 3 ? "대조수" : threat == 2 ? "만조" : threat == 1 ? "강함" : threat == 4 ? "약함" : "";
                _waveText.text = preview
                    ? $"높이 {cm}cm"
                    : (word.Length > 0 ? $"<size={UiTheme.Caption}>{word}</size>  " : "") + $"파도 {wave}/{clock.TotalWaves}";
                _waveText.color = preview || threat == 2 || threat == 3 ? UiTheme.DangerInk : UiTheme.Ink;
            }

            if (_callWaveBtn.gameObject.activeSelf)
                _callWaveBtn.interactable = _gm.WaveDirector.Phase == WavePhase.Idle && !clock.HighTideTriggered;
        }

        /// <summary>One notch per wave, so the bar answers "how long until the next one".</summary>
        private void RebuildWaveTicks(int total)
        {
            _tickCount = total;
            for (int i = _waveTrack.childCount - 1; i >= 0; i--)
            {
                var child = _waveTrack.GetChild(i);
                if (child.name == "Tick") Destroy(child.gameObject);
            }
            for (int i = 1; i < total; i++)
            {
                var go = new GameObject("Tick", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_waveTrack, false);
                var rt = go.GetComponent<RectTransform>();
                float x = (float)i / total;
                rt.anchorMin = new Vector2(x, 0f);
                rt.anchorMax = new Vector2(x, 1f);
                rt.sizeDelta = new Vector2(4f, 0f);
                var img = go.GetComponent<Image>();
                img.color = UiTheme.Paper;
                img.raycastTarget = false;
            }
        }

        private void UpdateFeverBar()
        {
            if (!_gm.State.IsFeverUnlocked) return;
            var f = _gm.Fever;
            UiBuilderHelper.SetBar(_feverFill, f.NormalizedFill);
            _feverFill.color = f.IsActive ? UiTheme.Primary : UiTheme.GoldSand;
            int key = f.IsActive ? 1000 + Mathf.CeilToInt(f.FeverTimeLeft) : Mathf.RoundToInt(f.NormalizedFill * 100f);
            if (key == _feverKey) return;
            _feverKey = key;
            _feverText.text = f.IsActive ? $"피버 x2  {key - 1000}초" : $"피버 {key}%";
        }

        private void UpdateSkills()
        {
            var sk = _gm.ActiveSkills;
            if (sk == null || !_skillsGo.activeSelf) return;
            UpdateSkill(_tamp, sk.RapidTampCooldownLeft, sk.RapidTampMaxCooldown, "다지기", false);
            UpdateSkill(_breaker, sk.WaveBreakerCooldownLeft, sk.WaveBreakerMaxCooldown, "파도가르개", sk.IsWaveBreakerPrimed);
        }

        private static void UpdateSkill(SkillButton s, float left, float max, string name, bool primed)
        {
            if (!s.Button.gameObject.activeSelf) return;
            float ratio = max > 0f ? Mathf.Clamp01(left / max) : 0f;
            s.Cover.enabled = ratio > 0f;
            s.Cover.rectTransform.anchorMax = new Vector2(1f, ratio);
            s.Button.interactable = left <= 0f;

            int key = left > 0f ? Mathf.CeilToInt(left) : primed ? -2 : 0;
            if (key == s.Key) return;
            if (s.Key > 0 && key == 0) UiMotion.On(s.Button).Punch(0.2f);
            s.Key = key;
            s.Label.text = key > 0 ? $"{key}초" : key == -2 ? "대기 중" : name;
        }
    }
}
