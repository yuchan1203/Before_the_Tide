using System;
using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    public class SkillTreeController : MonoBehaviour
    {
        private const float DefaultZoom = 0.74f;

        private GameDesignDatabase _db;
        private GameState _state;
        private SandEconomy _economy;
        private VisualAssetCatalogSO _catalog;
        private TMP_FontAsset _font;
        private Action _onClose;

        private GameObject _rootGo;
        private RectTransform _rootRt;
        private RectTransform _viewportRt;
        private RawImage _sandBg;
        private RectTransform _contentRt;
        private SkillTreePanZoom _panZoom;
        private RectTransform _linesLayer;
        private RectTransform _nodesLayer;

        private TextMeshProUGUI _sandText;
        private UiMotion _sandPill;
        private bool _opened;
        private SkillTreeTooltipView _tooltip;

        private readonly Dictionary<string, SkillTreeNodeView> _nodes = new Dictionary<string, SkillTreeNodeView>();
        private UpgradeData _hovered;

        public bool IsOpen => _rootGo != null && _rootGo.activeSelf;

        public void Build(Transform canvasRoot, GameManager gm, TMP_FontAsset font, Action onClose)
        {
            _db = gm.Database;
            _state = gm.State;
            _economy = gm.Economy;
            _catalog = gm.VisualCatalog;
            _font = font;
            _onClose = onClose;

            _rootRt = UiBuilderHelper.CreatePanel(
                "SkillTreeOverlay",
                canvasRoot,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero,
                UiTheme.PaperShade,
                false);
            _rootGo = _rootRt.gameObject;

            BuildViewport(_rootRt);
            BuildHeader(_rootRt);
            _tooltip = new SkillTreeTooltipView(_rootRt, _font);

            BuildGraphNodes();
            _rootGo.SetActive(false);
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
            vpGo.GetComponent<Image>().color = UiTheme.PaperShade;

            // Sand tiled forever: it follows pan and zoom, so the tree lies on the beach
            var bgGo = new GameObject("SandBg", typeof(RectTransform), typeof(RawImage));
            bgGo.transform.SetParent(vpGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            _sandBg = bgGo.GetComponent<RawImage>();
            _sandBg.raycastTarget = false;
            _sandBg.texture = UiShapes.SandTile;

            var contentGo = new GameObject("GraphContent", typeof(RectTransform));
            contentGo.transform.SetParent(vpGo.transform, false);
            _contentRt = contentGo.GetComponent<RectTransform>();
            _contentRt.anchorMin = new Vector2(0.5f, 0.5f);
            _contentRt.anchorMax = new Vector2(0.5f, 0.5f);
            _contentRt.sizeDelta = new Vector2(2600f, 2000f);
            _contentRt.anchoredPosition = Vector2.zero;
            _contentRt.localScale = Vector3.one * DefaultZoom;

            _panZoom = vpGo.GetComponent<SkillTreePanZoom>();
            _panZoom.Content = _contentRt;

            _linesLayer = CreateFullLayer("LinesLayer", _contentRt);
            _nodesLayer = CreateFullLayer("NodesLayer", _contentRt);
        }

        private void BuildHeader(Transform rtRoot)
        {
            var pill = UiBuilderHelper.CreatePanel("SandPill", rtRoot, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -68), new Vector2(196, -16), UiTheme.Paper);
            UiBuilderHelper.CreateIcon("sand", pill, 32f, new Vector2(0f, 0.5f), new Vector2(28f, 1f));
            _sandText = UiBuilderHelper.CreateText("SandTxt", pill, "0", _font, UiTheme.Heading, UiTheme.Ink, TextAlignmentOptions.MidlineLeft);
            _sandText.rectTransform.offsetMin = new Vector2(52f, 2f);
            _sandText.textWrappingMode = TextWrappingModes.NoWrap;
            _sandPill = UiMotion.On(pill);

            var goBtn = UiBuilderHelper.CreateButton("CloseBtn", rtRoot, "해변으로!", _font, UiTheme.Heading, UiTheme.Primary, UiTheme.Ink, () => _onClose());
            UiBuilderHelper.SetRect(goBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-96, -46), new Vector2(160, 60));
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
            var node = _nodes[upgradeId];
            if (_economy.TryUpgrade(upgradeId))
            {
                RefreshTree();
                node.PlayBought();
                _sandPill.Punch(0.12f);
                return;
            }
            node.PlayRefused();
            if (node.State == NodeState.TooExpensive) _sandPill.Shake();
        }

        public void Open()
        {
            _hovered = null;
            _opened = false;
            _rootGo.SetActive(true);
            _rootRt.SetAsLastSibling();   // also opened from the result window
            _panZoom.ResetView(DefaultZoom);
            RefreshTree();
        }

        public void Close() => _rootGo.SetActive(false);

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
            Sprite lockSprite = _catalog != null ? _catalog.GetIcon("lock") : null;
            foreach (var kv in _nodes)
            {
                var u = kv.Value.Data;
                var state = _economy.GetNodeState(u, out double cost);
                kv.Value.ApplyVisualState(state, _state.GetUpgradeLevel(u.Id), cost, IsTeaserPadlock(u, state), lockSprite, _opened);
            }
            _opened = true;
            _sandText.text = NumberFormat.Format(_state.Sand);
            RefreshTooltip();
        }

        /// <summary>One step past what can be bought shows as a padlock, so there is always something to aim for.</summary>
        private bool IsTeaserPadlock(UpgradeData upgrade, NodeState state)
        {
            if (state != NodeState.Hidden) return false;
            var parent = _db.GetUpgrade(upgrade.RequiresUpgradeId);
            return parent != null && _economy.GetNodeState(parent, out _) != NodeState.Hidden;
        }

        private void RefreshTooltip()
        {
            if (_tooltip == null) return;
            if (_hovered == null || !_nodes.TryGetValue(_hovered.Id, out var node))
            {
                _tooltip.Hide();
                return;
            }

            _tooltip.Show(_hovered, node.State, _db.GetUpgrade(_hovered.RequiresUpgradeId), node.RectTransform);
        }

        private void Update()
        {
            if (!IsOpen) return;

            SyncSandBackground();

            if (_hovered != null && _tooltip != null && _tooltip.IsVisible && _nodes.TryGetValue(_hovered.Id, out var node))
                _tooltip.PositionNearNode(node.RectTransform);
        }

        private void SyncSandBackground()
        {
            if (_sandBg == null || _sandBg.texture == null || _viewportRt == null || _contentRt == null)
                return;

            float scale = Mathf.Max(0.1f, _contentRt.localScale.x);
            const float tileSize = 256f;
            Rect vp = _viewportRt.rect;
            float uvW = (vp.width / scale) / tileSize;
            float uvH = (vp.height / scale) / tileSize;
            Vector2 pan = _contentRt.anchoredPosition;
            float uvX = -pan.x / (tileSize * scale) - uvW * 0.5f;
            float uvY = -pan.y / (tileSize * scale) - uvH * 0.5f;
            _sandBg.uvRect = new Rect(uvX, uvY, uvW, uvH);
        }
    }
}
