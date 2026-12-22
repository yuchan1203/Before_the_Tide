using System;
using System.Collections.Generic;
using BeforeTheTide.Audio;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Prestige;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    public class SkillTreeController : MonoBehaviour
    {
        private class NodeUi
        {
            public UpgradeData Data;
            public Button Btn;
            public Image FrameImg;
            public Image IconImg;
            public Sprite NormalIcon;
            public TextMeshProUGUI LevelBadge;
            public TextMeshProUGUI CornerBadge;
            public GameObject RibbonGo;
            public Image RibbonImg;
            public TextMeshProUGUI RibbonCostText;
            public RectTransform Rt;
            public Image LineToParent;
            public SkillNodeState State;
            public bool IsPadlockLocked;
        }

        private GameDesignDatabase _db;
        private GameState _state;
        private UpgradeShopSystem _shop;
        private VisualAssetCatalogSO _catalog;
        private AudioManager _audio;
        private TMP_FontAsset _font;
        private Action<int> _onDeployStage;
        private Action _onReturnTitle;
        private Action _onUpgraded;

        private GameObject _rootGo;
        private RectTransform _rootRt;
        private RectTransform _viewportRt;
        private RawImage _brickBgRaw;
        private RectTransform _contentRt;
        private SkillTreePanZoom _panZoom;
        private RectTransform _linesLayer;
        private RectTransform _nodesLayer;

        private TextMeshProUGUI _glassText;
        private TextMeshProUGUI _stageText;
        private Button _prevStageBtn;
        private Button _nextStageBtn;

        // Floating framed tooltip card
        private GameObject _tooltipCardGo;
        private RectTransform _tooltipCardRt;
        private TextMeshProUGUI _tooltipTitleText;
        private TextMeshProUGUI _tooltipDescText;

        private readonly Dictionary<string, NodeUi> _nodes = new Dictionary<string, NodeUi>();
        private UpgradeData _hovered;
        private int _previewStage = 1;

        private static readonly Color LineGold = new Color(0.92f, 0.78f, 0.42f, 0.96f);
        private static readonly Color LineGreen = new Color(0.48f, 0.86f, 0.56f, 0.95f);
        private static readonly Color LineLocked = new Color(0.38f, 0.48f, 0.62f, 0.68f);
        private static readonly Color TooltipGoldTitle = new Color(0.98f, 0.82f, 0.34f, 1f);
        private static readonly Color BadgeGreen = new Color(0.56f, 0.96f, 0.48f, 1f);
        private static readonly Color BadgeGold = new Color(0.99f, 0.85f, 0.38f, 1f);

        public bool IsOpen => _rootGo != null && _rootGo.activeSelf;

        public void BuildStandalone(
            Transform canvasRoot,
            GameDesignDatabase db,
            GameState state,
            UpgradeShopSystem shop,
            VisualAssetCatalogSO catalog,
            TMP_FontAsset font,
            AudioManager audio,
            Action<int> onDeployStage,
            Action onReturnTitle,
            Action onUpgraded)
        {
            _db = db;
            _state = state;
            _shop = shop;
            _catalog = catalog;
            _font = font;
            _audio = audio;
            _onDeployStage = onDeployStage;
            _onReturnTitle = onReturnTitle;
            _onUpgraded = onUpgraded;

            _rootRt = UiBuilderHelper.CreatePanel(
                "SkillTreeOverlay",
                canvasRoot,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero,
                new Color(0.24f, 0.34f, 0.48f, 1f),
                false);
            _rootGo = _rootRt.gameObject;

            BuildViewport(_rootRt);
            BuildHeader(_rootRt);
            BuildFloatingTooltip(_rootRt);

            BuildGraphNodes();
            Open(_state != null ? _state.CurrentStage : 1);
        }

        private void BuildViewport(Transform rtRoot)
        {
            var vpGo = new GameObject("TreeViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(SkillTreePanZoom));
            vpGo.transform.SetParent(rtRoot, false);
            _viewportRt = vpGo.GetComponent<RectTransform>();
            _viewportRt.anchorMin = Vector2.zero;
            _viewportRt.anchorMax = Vector2.one;
            _viewportRt.offsetMin = Vector2.zero;
            _viewportRt.offsetMax = Vector2.zero;
            vpGo.GetComponent<Image>().color = new Color(0.29f, 0.40f, 0.55f, 1f);

            // Infinite tiled brick background synced with pan & zoom (never clips at any zoom/pan)
            var bgGo = new GameObject("BrickWallBg", typeof(RectTransform), typeof(RawImage));
            bgGo.transform.SetParent(vpGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            _brickBgRaw = bgGo.GetComponent<RawImage>();
            _brickBgRaw.raycastTarget = false;
            var brickSprite = _catalog != null ? _catalog.SkillTreeBgTile : null;
            if (brickSprite != null && brickSprite.texture != null)
            {
                _brickBgRaw.texture = brickSprite.texture;
                _brickBgRaw.color = Color.white;
            }
            else
            {
                _brickBgRaw.color = new Color(0.32f, 0.44f, 0.60f, 1f);
            }

            var contentGo = new GameObject("GraphContent", typeof(RectTransform));
            contentGo.transform.SetParent(vpGo.transform, false);
            _contentRt = contentGo.GetComponent<RectTransform>();
            _contentRt.anchorMin = new Vector2(0.5f, 0.5f);
            _contentRt.anchorMax = new Vector2(0.5f, 0.5f);
            _contentRt.sizeDelta = new Vector2(2600f, 2000f);
            _contentRt.anchoredPosition = Vector2.zero;
            _contentRt.localScale = Vector3.one * 0.78f;

            _panZoom = vpGo.GetComponent<SkillTreePanZoom>();
            _panZoom.Content = _contentRt;

            _linesLayer = CreateFullLayer("LinesLayer", _contentRt);
            _nodesLayer = CreateFullLayer("NodesLayer", _contentRt);
        }

        private void BuildHeader(Transform rtRoot)
        {
            // Floating controls directly over the brick wall (no dark top bar)
            var glassPill = UiBuilderHelper.CreatePanel(
                "GlassPill", rtRoot,
                new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(14, -56), new Vector2(154, -14),
                UiBuilderHelper.SandPanel, true);

            Sprite glassSp = _catalog != null ? _catalog.GetIcon("glass") : null;
            if (glassSp != null)
            {
                var ig = new GameObject("GlassIcon", typeof(RectTransform), typeof(Image));
                ig.transform.SetParent(glassPill, false);
                var irt = ig.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0, 0.5f);
                irt.anchorMax = new Vector2(0, 0.5f);
                irt.pivot = new Vector2(0, 0.5f);
                irt.anchoredPosition = new Vector2(8f, 0f);
                irt.sizeDelta = new Vector2(26f, 26f);
                var iImg = ig.GetComponent<Image>();
                iImg.sprite = glassSp;
                iImg.preserveAspect = true;
                iImg.raycastTarget = false;
            }
            _glassText = UiBuilderHelper.CreateText("GlassTxt", glassPill, "0", _font, 18f, UiBuilderHelper.NavyInk, TextAlignmentOptions.MidlineLeft);
            UiBuilderHelper.SetRect(_glassText.rectTransform, Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-42f, 0f));

            BuildStageSelector(rtRoot);

            var titleBtn = UiBuilderHelper.CreateButton("TitleBtn", rtRoot, "타이틀", _font, 15f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                _onReturnTitle?.Invoke();
            });
            UiBuilderHelper.SetRect(titleBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-186, -35), new Vector2(78, 42));

            var goBtn = UiBuilderHelper.CreateButton("DeployBtn", rtRoot, "출격!", _font, 20f, UiBuilderHelper.BucketRed, Color.white, () =>
            {
                _onDeployStage?.Invoke(_previewStage);
            });
            UiBuilderHelper.SetRect(goBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-76, -35), new Vector2(126, 44));
        }

        private void BuildStageSelector(Transform rtRoot)
        {
            var stageBox = UiBuilderHelper.CreatePanel(
                "StageSelector", rtRoot,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(-118, -56), new Vector2(118, -14),
                UiBuilderHelper.SandPanel, true);

            _prevStageBtn = UiBuilderHelper.CreateButton("PrevStage", stageBox, "<", _font, 20f, UiBuilderHelper.DeepOcean, Color.white, () =>
            {
                _previewStage = Mathf.Max(1, _previewStage - 1);
                RefreshStageSelector();
            });
            UiBuilderHelper.SetRect(_prevStageBtn.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(36, 34));

            _stageText = UiBuilderHelper.CreateText("StageLabel", stageBox, "스테이지 1", _font, 17f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(_stageText.rectTransform, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, new Vector2(-84, 0));

            _nextStageBtn = UiBuilderHelper.CreateButton("NextStage", stageBox, ">", _font, 20f, UiBuilderHelper.DeepOcean, Color.white, () =>
            {
                _previewStage = Mathf.Min(_state.HighestUnlockedStage, _previewStage + 1);
                RefreshStageSelector();
            });
            UiBuilderHelper.SetRect(_nextStageBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(36, 34));
        }

        private void BuildFloatingTooltip(Transform rtRoot)
        {
            var go = new GameObject("FloatingTooltipCard", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(rtRoot, false);
            _tooltipCardGo = go;
            _tooltipCardRt = go.GetComponent<RectTransform>();
            _tooltipCardRt.anchorMin = new Vector2(0.5f, 0.5f);
            _tooltipCardRt.anchorMax = new Vector2(0.5f, 0.5f);
            _tooltipCardRt.pivot = new Vector2(0f, 1f);
            _tooltipCardRt.sizeDelta = new Vector2(310f, 112f);

            var bg = go.GetComponent<Image>();
            bg.raycastTarget = false;
            var frameSp = _catalog != null ? _catalog.SkillTooltipFrame : null;
            if (frameSp != null)
            {
                bg.sprite = frameSp;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;
            }
            else
            {
                bg.color = new Color(0.14f, 0.23f, 0.36f, 0.97f);
            }

            _tooltipTitleText = UiBuilderHelper.CreateText("Title", go.transform, "", _font, 19f, TooltipGoldTitle, TextAlignmentOptions.TopLeft, false);
            _tooltipTitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _tooltipTitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _tooltipTitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _tooltipTitleText.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            _tooltipTitleText.rectTransform.sizeDelta = new Vector2(-40f, 28f);

            _tooltipDescText = UiBuilderHelper.CreateText("Desc", go.transform, "", _font, 15f, Color.white, TextAlignmentOptions.TopLeft, false);
            _tooltipDescText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _tooltipDescText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _tooltipDescText.rectTransform.offsetMin = new Vector2(20f, 16f);
            _tooltipDescText.rectTransform.offsetMax = new Vector2(-20f, -48f);

            _tooltipCardGo.SetActive(false);
        }

        private RectTransform CreateFullLayer(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        private void BuildGraphNodes()
        {
            foreach (Transform c in _linesLayer) Destroy(c.gameObject);
            foreach (Transform c in _nodesLayer) Destroy(c.gameObject);
            _nodes.Clear();

            var upgrades = _db.Upgrades;
            var cat = _catalog;

            for (int i = 0; i < upgrades.Count; i++)
            {
                var u = upgrades[i];
                if (u == null) continue;

                Image lineImg = null;
                if (!string.IsNullOrEmpty(u.RequiresUpgradeId))
                {
                    var parentData = _db.GetUpgrade(u.RequiresUpgradeId);
                    if (parentData != null)
                        lineImg = CreateConnectorLine(new Vector2(parentData.TreeX, parentData.TreeY), new Vector2(u.TreeX, u.TreeY));
                }

                float size = u.Id == "core_seed" ? 98f : (u.IsActionUnlock ? 90f : 84f);
                string capturedId = u.Id;

                var nodeGo = new GameObject($"Node_{u.Id}", typeof(RectTransform), typeof(Image), typeof(Button));
                nodeGo.transform.SetParent(_nodesLayer, false);

                var rt = nodeGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(u.TreeX, u.TreeY);
                rt.sizeDelta = new Vector2(size, size);

                var frameImg = nodeGo.GetComponent<Image>();
                frameImg.preserveAspect = true;

                var btn = nodeGo.GetComponent<Button>();
                var cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.08f, 1.06f, 0.98f, 1f);
                cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
                cb.disabledColor = new Color(0.88f, 0.88f, 0.88f, 0.92f);
                btn.colors = cb;
                btn.onClick.AddListener(() =>
                {
                    if (_shop.TryBuy(capturedId))
                    {
                        _audio?.PlayGlass();
                        RefreshTree();
                        _onUpgraded?.Invoke();
                    }
                    else
                    {
                        _audio?.PlayError();
                    }
                });

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(nodeGo.transform, false);
                var irt = iconGo.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0.5f, 0.5f);
                irt.anchorMax = new Vector2(0.5f, 0.5f);
                irt.anchoredPosition = new Vector2(0f, 1f);
                float iconSize = size * 0.54f;
                irt.sizeDelta = new Vector2(iconSize, iconSize);
                var iconImg = iconGo.GetComponent<Image>();
                Sprite normalIcon = ResolveNodeIcon(cat, u);
                iconImg.sprite = normalIcon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                var lvBadge = UiBuilderHelper.CreateText("LvBadge", nodeGo.transform, "", _font, 12f, Color.white, TextAlignmentOptions.TopLeft, false);
                lvBadge.rectTransform.offsetMin = new Vector2(17f, 0f);
                lvBadge.rectTransform.offsetMax = new Vector2(-14f, -15f);

                var cornerBadge = UiBuilderHelper.CreateText("CornerBadge", nodeGo.transform, "", _font, 13f, BadgeGold, TextAlignmentOptions.BottomRight, false);
                cornerBadge.rectTransform.offsetMin = new Vector2(14f, 16f);
                cornerBadge.rectTransform.offsetMax = new Vector2(-16f, 0f);

                // Hanging pointed price ribbon below the node (green when purchasable, red when unaffordable)
                var ribbonGo = new GameObject("CostRibbon", typeof(RectTransform), typeof(Image));
                ribbonGo.transform.SetParent(nodeGo.transform, false);
                var ribRt = ribbonGo.GetComponent<RectTransform>();
                ribRt.anchorMin = new Vector2(0.5f, 0f);
                ribRt.anchorMax = new Vector2(0.5f, 0f);
                ribRt.pivot = new Vector2(0.5f, 1f);
                ribRt.anchoredPosition = new Vector2(0f, 6f);
                ribRt.sizeDelta = new Vector2(54f, 36f);
                var ribImg = ribbonGo.GetComponent<Image>();
                ribImg.preserveAspect = true;
                ribImg.raycastTarget = false;

                var ribTxt = UiBuilderHelper.CreateText("CostText", ribbonGo.transform, "", _font, 14f, Color.white, TextAlignmentOptions.Center, false);
                ribTxt.rectTransform.offsetMin = new Vector2(2f, 7f);
                ribTxt.rectTransform.offsetMax = new Vector2(-2f, -1f);
                ribbonGo.SetActive(false);

                var proxy = nodeGo.AddComponent<SkillNodeHoverProxy>();
                proxy.Data = u;
                proxy.Owner = this;

                _nodes[u.Id] = new NodeUi
                {
                    Data = u,
                    Btn = btn,
                    FrameImg = frameImg,
                    IconImg = iconImg,
                    NormalIcon = normalIcon,
                    LevelBadge = lvBadge,
                    CornerBadge = cornerBadge,
                    RibbonGo = ribbonGo,
                    RibbonImg = ribImg,
                    RibbonCostText = ribTxt,
                    Rt = rt,
                    LineToParent = lineImg
                };
            }
        }

        private static Sprite ResolveNodeIcon(VisualAssetCatalogSO cat, UpgradeData u)
        {
            if (cat == null || u == null) return null;
            string iconId = MapUpgradeToIconId(u);
            var sp = cat.GetIcon(iconId);
            if (sp != null) return sp;
            return cat.GetIcon("glass");
        }

        private static string MapUpgradeToIconId(UpgradeData u)
        {
            if (!string.IsNullOrEmpty(u.TargetId))
                return u.TargetId;

            switch (u.Id)
            {
                case "core_seed": return "core_seed";
                case "unlock_water_wall": return "wall";
                case "wet_sand_secret": return "wet_sand";
                case "foundation": return "foundation";
                case "strong_hands": return "hands";
                case "unlock_hold_dig": return "hold_dig";
                case "unlock_drag_build": return "drag_build";
                case "early_start": return "early_start";
                case "unlock_helpers": return "helpers";
                case "neighbor_friends": return "friends";
                case "spectator_rumor": return "rumor";
                case "unlock_equipment": return "equipment";
                case "skill_rapid_tamp": return "repair";
                case "core_shield": return "shield";
                case "long_ebb": return "ebb_clock";
                case "deep_trench": return "trench";
                case "fast_drain": return "drain";
                case "strong_wall": return "seawall";
                case "unlock_shells": return "shell";
                case "unlock_sweep": return "sweep";
                case "shell_eye": return "eye";
                case "sweep_radius": return "sweep";
                case "unlock_fever": return "bolt";
                case "skill_wave_breaker": return "wave_breaker";
                case "read_sea": return "wave";
                case "unlock_call_wave": return "call_wave";
                case "sea_glass_lens": return "lens";
                case "lucky_bottle": return "bottle";
                default: return u.IsActionUnlock ? "bolt" : "glass";
            }
        }

        private Image CreateConnectorLine(Vector2 a, Vector2 b)
        {
            var go = new GameObject("Line", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_linesLayer, false);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.color = LineLocked;

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            Vector2 dir = b - a;
            rt.sizeDelta = new Vector2(dir.magnitude, 5f);
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            return img;
        }

        public void Open(int defaultStage = -1)
        {
            if (_rootGo == null || _state == null) return;
            _previewStage = defaultStage > 0
                ? Mathf.Clamp(defaultStage, 1, _state.HighestUnlockedStage)
                : Mathf.Clamp(_state.CurrentStage, 1, _state.HighestUnlockedStage);
            _hovered = null;
            _rootGo.SetActive(true);
            _panZoom.ResetView(0.78f);
            RefreshTree();
        }

        public void SetHoveredNode(UpgradeData data)
        {
            _hovered = data;
            RefreshTooltip();
        }

        public void ClearHoveredNode(UpgradeData data)
        {
            if (_hovered == data)
            {
                _hovered = null;
                RefreshTooltip();
            }
        }

        public void RefreshTree()
        {
            if (_state == null || _shop == null || _nodes.Count == 0) return;
            var cat = _catalog;
            Sprite lockSprite = cat != null ? cat.GetIcon("lock") : null;
            int unlockedNodes = 0;

            foreach (var kv in _nodes)
            {
                var n = kv.Value;
                var u = n.Data;
                int lv = _state.GetUpgradeLevel(u.Id);
                if (lv > 0) unlockedNodes++;

                var state = _shop.GetNodeState(u, out int cost, out string reason);
                n.State = state;

                // Show 1-step-ahead hidden children as silver padlock teaser nodes!
                bool isTeaserPadlock = false;
                if (state == SkillNodeState.Hidden && !string.IsNullOrEmpty(u.RequiresUpgradeId))
                {
                    var parentData = _db.GetUpgrade(u.RequiresUpgradeId);
                    if (parentData != null && _shop.GetNodeState(parentData, out _, out _) != SkillNodeState.Hidden)
                        isTeaserPadlock = true;
                }

                bool visible = state != SkillNodeState.Hidden || isTeaserPadlock;
                n.Btn.gameObject.SetActive(visible);
                if (n.LineToParent != null)
                {
                    n.LineToParent.gameObject.SetActive(visible);
                    if (visible)
                    {
                        if (state == SkillNodeState.Completed || lv > 0)
                            n.LineToParent.color = LineGold;
                        else if (state == SkillNodeState.Purchasable)
                            n.LineToParent.color = LineGreen;
                        else
                            n.LineToParent.color = LineLocked;
                    }
                }
                if (!visible) continue;

                // 4 distinct visual states: Completed (gold), Purchasable (green+ribbon), Unaffordable (red+ribbon), Locked (silver+padlock)
                bool isPadlockLocked = isTeaserPadlock || (state == SkillNodeState.Locked && cost <= 0);
                n.IsPadlockLocked = isPadlockLocked;

                if (isPadlockLocked)
                {
                    if (cat != null && cat.SkillNodeLocked != null) { n.FrameImg.sprite = cat.SkillNodeLocked; n.FrameImg.color = Color.white; }
                    else n.FrameImg.color = new Color(0.55f, 0.62f, 0.70f, 1f);

                    n.IconImg.sprite = lockSprite != null ? lockSprite : n.NormalIcon;
                    n.IconImg.color = Color.white;
                    n.LevelBadge.text = "";
                    n.CornerBadge.text = "";
                    n.RibbonGo.SetActive(false);
                    n.Btn.interactable = false;
                }
                else if (state == SkillNodeState.Completed)
                {
                    if (cat != null && cat.SkillNodeCompleted != null) { n.FrameImg.sprite = cat.SkillNodeCompleted; n.FrameImg.color = Color.white; }
                    else n.FrameImg.color = UiBuilderHelper.GoodGreen;

                    n.IconImg.sprite = n.NormalIcon;
                    n.IconImg.color = Color.white;
                    n.LevelBadge.text = $"{lv}/{u.MaxLevel}";
                    n.LevelBadge.color = Color.white;
                    n.CornerBadge.text = u.MaxLevel > 1 ? "MAX" : "+";
                    n.CornerBadge.color = BadgeGreen;
                    n.RibbonGo.SetActive(false);
                    n.Btn.interactable = true;
                }
                else if (state == SkillNodeState.Purchasable)
                {
                    if (cat != null && cat.SkillNodePurchasable != null) { n.FrameImg.sprite = cat.SkillNodePurchasable; n.FrameImg.color = Color.white; }
                    else n.FrameImg.color = UiBuilderHelper.GoodGreen;

                    n.IconImg.sprite = n.NormalIcon;
                    n.IconImg.color = Color.white;
                    n.LevelBadge.text = $"{lv}/{u.MaxLevel}";
                    n.LevelBadge.color = Color.white;
                    n.CornerBadge.text = "";
                    n.RibbonGo.SetActive(cost > 0);
                    if (cost > 0)
                    {
                        if (cat != null && cat.SkillRibbonGreen != null) { n.RibbonImg.sprite = cat.SkillRibbonGreen; n.RibbonImg.color = Color.white; }
                        else n.RibbonImg.color = UiBuilderHelper.GoodGreen;
                        n.RibbonCostText.text = $"{cost}";
                    }
                    n.Btn.interactable = true;
                }
                else // Locked due to insufficient Sea Glass (Unaffordable -> Red frame + Red ribbon)
                {
                    if (cat != null && cat.SkillNodeUnaffordable != null) { n.FrameImg.sprite = cat.SkillNodeUnaffordable; n.FrameImg.color = Color.white; }
                    else n.FrameImg.color = UiBuilderHelper.BucketRed;

                    n.IconImg.sprite = n.NormalIcon;
                    n.IconImg.color = Color.white;
                    n.LevelBadge.text = $"{lv}/{u.MaxLevel}";
                    n.LevelBadge.color = Color.white;
                    n.CornerBadge.text = "";
                    n.RibbonGo.SetActive(cost > 0);
                    if (cost > 0)
                    {
                        if (cat != null && cat.SkillRibbonRed != null) { n.RibbonImg.sprite = cat.SkillRibbonRed; n.RibbonImg.color = Color.white; }
                        else n.RibbonImg.color = UiBuilderHelper.BucketRed;
                        n.RibbonCostText.text = $"{cost}";
                    }
                    n.Btn.interactable = false;
                }
                n.Rt.localScale = Vector3.one;
            }

            _glassText.text = $"{NumberFormat.Format(_state.SeaGlass)}";
            RefreshStageSelector();
            RefreshTooltip();
        }

        private void RefreshStageSelector()
        {
            _stageText.text = $"스테이지 {_previewStage}";
            _prevStageBtn.interactable = _previewStage > 1;
            _nextStageBtn.interactable = _previewStage < _state.HighestUnlockedStage;
        }

        private void RefreshTooltip()
        {
            if (_tooltipCardGo == null) return;
            if (_hovered == null)
            {
                _tooltipCardGo.SetActive(false);
                return;
            }

            var u = _hovered;
            var st = _shop.GetNodeState(u, out int cost, out string reason);

            if (st == SkillNodeState.Hidden)
            {
                var parentData = !string.IsNullOrEmpty(u.RequiresUpgradeId) ? _db.GetUpgrade(u.RequiresUpgradeId) : null;
                _tooltipTitleText.text = "잠긴 노드";
                _tooltipDescText.text = parentData != null
                    ? $"'{parentData.DisplayName}' 해금 필요"
                    : "선행 강화 해금 필요";
            }
            else
            {
                _tooltipTitleText.text = u.DisplayName;
                _tooltipDescText.text = (st == SkillNodeState.Locked && cost <= 0 && !string.IsNullOrEmpty(reason))
                    ? $"{u.Description}\n<color=#F59090>{reason}</color>"
                    : u.Description;
            }

            _tooltipCardGo.SetActive(true);
            PositionTooltipNearNode(u.Id);
        }

        private void PositionTooltipNearNode(string upgradeId)
        {
            if (!_nodes.TryGetValue(upgradeId, out var node) || _rootRt == null || _tooltipCardRt == null)
                return;

            Vector3 worldPos = node.Rt.position;
            Vector2 localPt = _rootRt.InverseTransformPoint(worldPos);

            float cardW = _tooltipCardRt.sizeDelta.x;
            float cardH = _tooltipCardRt.sizeDelta.y;
            Rect r = _rootRt.rect;

            float x = localPt.x + 56f;
            if (x + cardW > r.xMax - 16f)
                x = localPt.x - 56f - cardW;
            x = Mathf.Clamp(x, r.xMin + 16f, r.xMax - cardW - 16f);

            float y = localPt.y + 42f;
            if (y > r.yMax - 76f)
                y = r.yMax - 76f;
            if (y - cardH < r.yMin + 16f)
                y = r.yMin + cardH + 16f;

            _tooltipCardRt.anchoredPosition = new Vector2(x, y);
        }

        private void Update()
        {
            if (!IsOpen) return;

            SyncBrickBackground();

            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.04f;
            foreach (var kv in _nodes)
            {
                var n = kv.Value;
                if (n.State == SkillNodeState.Purchasable && n.Rt != null)
                    n.Rt.localScale = Vector3.one * pulse;
            }

            if (_hovered != null && _tooltipCardGo != null && _tooltipCardGo.activeSelf)
                PositionTooltipNearNode(_hovered.Id);
        }

        private void SyncBrickBackground()
        {
            if (_brickBgRaw == null || _brickBgRaw.texture == null || _viewportRt == null || _contentRt == null)
                return;

            float scale = Mathf.Max(0.1f, _contentRt.localScale.x);
            const float tileSize = 256f;
            Rect vp = _viewportRt.rect;
            float uvW = (vp.width / scale) / tileSize;
            float uvH = (vp.height / scale) / tileSize;
            Vector2 pan = _contentRt.anchoredPosition;
            float uvX = -pan.x / (tileSize * scale) - uvW * 0.5f;
            float uvY = -pan.y / (tileSize * scale) - uvH * 0.5f;
            _brickBgRaw.uvRect = new Rect(uvX, uvY, uvW, uvH);
        }
    }
}
