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
        private SkillTreeTooltipView _tooltip;

        private readonly Dictionary<string, SkillTreeNodeView> _nodes = new Dictionary<string, SkillTreeNodeView>();
        private UpgradeData _hovered;
        private int _previewStage = 1;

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
            _tooltip = new SkillTreeTooltipView(_rootRt, _catalog, _font);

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

        private static RectTransform CreateFullLayer(string name, Transform parent)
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
            for (int i = 0; i < upgrades.Count; i++)
            {
                var u = upgrades[i];
                if (u == null) continue;

                UpgradeData parentData = !string.IsNullOrEmpty(u.RequiresUpgradeId)
                    ? _db.GetUpgrade(u.RequiresUpgradeId)
                    : null;

                _nodes[u.Id] = SkillTreeNodeView.Create(
                    u,
                    parentData,
                    _nodesLayer,
                    _linesLayer,
                    _catalog,
                    _font,
                    this,
                    HandleNodeClick);
            }
        }

        private void HandleNodeClick(string upgradeId)
        {
            if (_shop.TryBuy(upgradeId))
            {
                _audio?.PlayGlass();
                RefreshTree();
                _onUpgraded?.Invoke();
            }
            else
            {
                _audio?.PlayError();
            }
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
            Sprite lockSprite = _catalog != null ? _catalog.GetIcon("lock") : null;

            foreach (var kv in _nodes)
            {
                var node = kv.Value;
                var u = node.Data;
                int lv = _state.GetUpgradeLevel(u.Id);
                var state = _shop.GetNodeState(u, out int cost, out _);
                bool isTeaserPadlock = IsTeaserPadlock(u, state);

                node.ApplyVisualState(state, lv, cost, isTeaserPadlock, _catalog, lockSprite);
            }

            _glassText.text = $"{NumberFormat.Format(_state.SeaGlass)}";
            RefreshStageSelector();
            RefreshTooltip();
        }

        private bool IsTeaserPadlock(UpgradeData upgrade, SkillNodeState state)
        {
            if (state != SkillNodeState.Hidden || string.IsNullOrEmpty(upgrade.RequiresUpgradeId))
                return false;

            var parentData = _db.GetUpgrade(upgrade.RequiresUpgradeId);
            return parentData != null && _shop.GetNodeState(parentData, out _, out _) != SkillNodeState.Hidden;
        }

        private void RefreshStageSelector()
        {
            _stageText.text = $"스테이지 {_previewStage}";
            _prevStageBtn.interactable = _previewStage > 1;
            _nextStageBtn.interactable = _previewStage < _state.HighestUnlockedStage;
        }

        private void RefreshTooltip()
        {
            if (_tooltip == null) return;
            if (_hovered == null || !_nodes.TryGetValue(_hovered.Id, out var node))
            {
                _tooltip.Hide();
                return;
            }

            var st = _shop.GetNodeState(_hovered, out int cost, out string reason);
            UpgradeData parentData = !string.IsNullOrEmpty(_hovered.RequiresUpgradeId)
                ? _db.GetUpgrade(_hovered.RequiresUpgradeId)
                : null;
            _tooltip.Show(_hovered, st, cost, reason, parentData, node.RectTransform);
        }

        private void Update()
        {
            if (!IsOpen) return;

            SyncBrickBackground();

            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.04f;
            foreach (var kv in _nodes)
                kv.Value.ApplyPulseScale(pulse);

            if (_hovered != null && _tooltip != null && _tooltip.IsVisible && _nodes.TryGetValue(_hovered.Id, out var node))
                _tooltip.PositionNearNode(node.RectTransform);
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
