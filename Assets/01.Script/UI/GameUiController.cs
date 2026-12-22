using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Defense;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    /// <summary>In-game HUD: sand, the wall-against-wave card and the hiring column (Docs/09 rule 4-3).</summary>
    public class GameUiController : MonoBehaviour
    {
        private const float ToastSec = 3.6f;
        private const float TextRefreshSec = 0.12f;
        private const float CenterX = -90f;   // the free area left of the hiring column

        private GameManager _gm;
        private TMP_FontAsset _font;
        private FloatingTextPool _floatingTexts;
        private GameModalsController _modals;
        private SkillTreeController _tree;
        private DebugPanelController _debugPanel;
        private ResourcePillView _sand;
        private BattleBarView _battle;
        private WorkerShopView _shop;
        private WaveBannerView _banner;

        private GameObject _feverGo;
        private Image _feverFill;
        private TextMeshProUGUI _feverText;
        private Button _callWaveBtn;
        private GameObject _treeBadge;

        private UiMotion _toast;
        private RectTransform _toastRt;
        private TextMeshProUGUI _toastText;
        private float _toastTimer;
        private float _textIn;

        public void Initialize(GameManager gm)
        {
            _gm = gm;
            _font = gm.DefaultFont;
            UiBuilderHelper.ActiveCatalog = gm.VisualCatalog;
            BuildUiTree();

            _gm.Feedback.OnFloatingText += (pos, text, color) => _floatingTexts.Spawn(pos, text, color);
            _gm.Feedback.OnTip += ShowTip;
            _gm.Feedback.OnBanner += ShowBanner;
            _gm.Defense.OnDug += _ => _sand.Gain();
            _gm.Defense.OnBraced += _battle.PunchBrace;
            _gm.Defense.OnStageStarted += HandleStageStarted;
            _gm.Defense.OnStageCleared += HandleStageCleared;
            _gm.Economy.OnNotEnoughSand += _ => _sand.Lack();
            _gm.Economy.OnChanged += RefreshTexts;
        }

        private void BuildUiTree()
        {
            var root = UiBuilderHelper.CreateMainCanvas("GameHudCanvas", transform).transform;

            _floatingTexts = gameObject.AddComponent<FloatingTextPool>();
            _floatingTexts.Build(root, _gm, _font);
            _sand = new ResourcePillView(root, "SandPill", "sand", _font, 172f, 52f, UiTheme.Heading);
            _sand.Rect.pivot = new Vector2(0, 1);
            _sand.Rect.anchoredPosition = new Vector2(16, -16);

            _battle = new BattleBarView(root, _gm, _font);
            BuildFeverAndCall(root);
            BuildTopRight(root);
            BuildToast(root);
            _banner = new WaveBannerView(root, _font, CenterX);
            _shop = new WorkerShopView(root, _gm, _font);

            _tree = gameObject.AddComponent<SkillTreeController>();
            _tree.Build(root, _gm, _font, CloseTree);
            _modals = gameObject.AddComponent<GameModalsController>();
            _modals.Build(root, _gm, _font, OpenTree);
            _debugPanel = gameObject.AddComponent<DebugPanelController>();
            _debugPanel.Build(root, _gm, _font);
        }

        private void BuildFeverAndCall(Transform root)
        {
            _feverFill = UiBuilderHelper.CreateBar("FeverBar", root, UiTheme.Ink, UiTheme.GoldSand, out var feverRt);
            UiBuilderHelper.SetRect(feverRt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(102, -90), new Vector2(172, 26));
            _feverGo = feverRt.gameObject;
            _feverText = UiBuilderHelper.CreateText("FeverText", feverRt, "", _font, UiTheme.Caption, Color.white);
            UiTheme.ApplyOutline(_feverText);

            _callWaveBtn = UiBuilderHelper.CreateButton("CallWaveBtn", root, "지금 오기", _font, UiTheme.Body, UiTheme.Sea, Color.white, () => _gm.Defense.CallWave());
            UiBuilderHelper.SetRect(_callWaveBtn.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(102, -136), new Vector2(172, 52));
        }

        private void BuildTopRight(Transform root)
        {
            var tree = UiBuilderHelper.CreateButton("TreeBtn", root, "강화", _font, UiTheme.Body, UiTheme.Primary, UiTheme.Ink, OpenTree);
            UiBuilderHelper.SetRect(tree.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-246, -42), new Vector2(164, 52));
            UiBuilderHelper.CreateIcon("tree", tree.transform, 28f, new Vector2(0f, 0.5f), new Vector2(34f, 3f));

            var badge = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(tree.transform, false);
            UiBuilderHelper.SetRect((RectTransform)badge.transform, Vector2.one, Vector2.one, new Vector2(-10, -8), new Vector2(26, 26));
            var img = badge.GetComponent<Image>();
            img.sprite = UiShapes.Pill;
            img.color = UiTheme.Sea;
            img.raycastTarget = false;
            UiBuilderHelper.CreateText("Mark", badge.transform, "!", _font, UiTheme.Body, Color.white);
            _treeBadge = badge;

            var settings = UiBuilderHelper.CreateButton("SettingsBtn", root, "", _font, UiTheme.Body, UiTheme.Paper, UiTheme.Ink, () => _modals.ToggleSettings());
            UiBuilderHelper.SetRect(settings.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-42, -42), new Vector2(52, 52));
            UiBuilderHelper.CreateIcon("settings", settings.transform, 28f, new Vector2(0.5f, 0.5f), new Vector2(0f, 3f));
        }

        private void BuildToast(Transform root)
        {
            var box = UiBuilderHelper.CreatePanel("Toast", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero, UiTheme.Paper);
            box.pivot = new Vector2(0.5f, 1f);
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

        private void OpenTree()
        {
            _gm.SetPaused(true);
            _tree.Open();
        }

        private void CloseTree()
        {
            _tree.Close();
            _gm.SetPaused(false);
            _gm.Save();
        }

        private void HandleStageStarted()
        {
            _modals.CloseResults();
            _shop.Restock();
            RefreshTexts();
        }

        private void HandleStageCleared(WaveResult r)
        {
            _banner.HideNow();
            _modals.OpenResult(r);
        }

        private void ShowTip(string text)
        {
            _toastText.text = text;
            _toastRt.anchoredPosition = new Vector2(CenterX, _banner.IsShowing ? -292f : -164f);
            _toast.Show();
            _toastTimer = ToastSec;
        }

        private void ShowBanner(string title, string sub, BannerTone tone)
        {
            _toastTimer = 0f;
            _toast.Hide();
            _banner.Show(title, sub, tone);
        }

        private void RefreshTexts()
        {
            var eco = _gm.Economy;
            var def = _gm.Defense;
            _sand.SetValue(_gm.State.Sand);
            _battle.RefreshText();
            _shop.Refresh();
            _treeBadge.SetActive(eco.HasAffordableUpgrade());
            _callWaveBtn.gameObject.SetActive(eco.Has(UpgradeEffect.CallWave));
            _callWaveBtn.interactable = def.CanCallWave;
            _feverGo.SetActive(eco.Has(UpgradeEffect.Fever));
            _feverText.text = def.IsFever ? $"모두 x2  {Mathf.CeilToInt(def.FeverLeft)}초" : "신나는 시간";
        }

        private void Update()
        {
            if (_gm == null || !_gm.IsReady) return;
            float dt = Time.unscaledDeltaTime;

            _debugPanel.CheckToggleHotkey();
            _textIn -= dt;
            if (_textIn <= 0f && !_tree.IsOpen)
            {
                _textIn = TextRefreshSec;
                RefreshTexts();
            }
            _battle.Tick(dt);
            var def = _gm.Defense;
            UiBuilderHelper.SetBar(_feverFill, def.IsFever ? def.FeverLeft / def.FeverSec : (float)(def.FeverCharge / 100.0));
            _feverFill.color = def.IsFever ? UiTheme.Primary : UiTheme.GoldSand;

            if (_toastTimer > 0f)
            {
                _toastTimer -= dt;
                if (_toastTimer <= 0f) _toast.Hide();
            }
            _banner.Tick(dt);
            _sand.Tick(dt);
            _floatingTexts.Tick(dt);
        }
    }
}
