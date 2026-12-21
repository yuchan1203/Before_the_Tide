using System.Collections.Generic;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Prestige;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    public class SkillNodeHoverProxy : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public UpgradeData Data;
        public SkillTreeController Owner;

        public void OnPointerEnter(PointerEventData eventData)
        {
            Owner?.SetHoveredNode(Data);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Owner?.ClearHoveredNode(Data);
        }
    }

    public class SkillTreePanZoom : MonoBehaviour, IDragHandler, IScrollHandler
    {
        public RectTransform Content;
        public float MinZoom = 0.50f;
        public float MaxZoom = 1.35f;

        public void OnDrag(PointerEventData eventData)
        {
            if (Content == null) return;
            Content.anchoredPosition += eventData.delta;
            ClampContent();
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (Content == null) return;
            float next = Mathf.Clamp(Content.localScale.x + eventData.scrollDelta.y * 0.08f, MinZoom, MaxZoom);
            Content.localScale = Vector3.one * next;
        }

        public void ResetView(float defaultZoom = 0.72f)
        {
            if (Content == null) return;
            Content.anchoredPosition = Vector2.zero;
            Content.localScale = Vector3.one * defaultZoom;
        }

        private void ClampContent()
        {
            Vector2 p = Content.anchoredPosition;
            p.x = Mathf.Clamp(p.x, -900f, 900f);
            p.y = Mathf.Clamp(p.y, -700f, 700f);
            Content.anchoredPosition = p;
        }
    }

    public class SkillTreeController : MonoBehaviour
    {
        private class NodeUi
        {
            public UpgradeData Data;
            public Button Btn;
            public Image Bg;
            public TextMeshProUGUI Label;
            public RectTransform Rt;
            public Image LineToParent;
            public SkillNodeState State;
        }

        private GameManager _gm;
        private TMP_FontAsset _font;
        private GameObject _rootGo;
        private RectTransform _contentRt;
        private SkillTreePanZoom _panZoom;
        private RectTransform _linesLayer;
        private RectTransform _nodesLayer;

        private TextMeshProUGUI _glassText;
        private TextMeshProUGUI _progressText;
        private TextMeshProUGUI _stageText;
        private Button _prevStageBtn;
        private Button _nextStageBtn;
        private TextMeshProUGUI _tooltipText;

        private readonly Dictionary<string, NodeUi> _nodes = new Dictionary<string, NodeUi>();
        private UpgradeData _hovered;
        private int _previewStage = 1;

        public bool IsOpen => _rootGo != null && _rootGo.activeSelf;

        public void Build(Transform canvasRoot, GameManager gm, TMP_FontAsset font)
        {
            _gm = gm;
            _font = font;

            _rootGo = UiBuilderHelper.CreatePanel(
                "SkillTreeOverlay",
                canvasRoot,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero,
                new Color(0.08f, 0.14f, 0.22f, 0.94f),
                false).gameObject;

            var rtRoot = _rootGo.transform;

            // Pannable/Zoomable Viewport
            var vpGo = new GameObject("TreeViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(SkillTreePanZoom));
            vpGo.transform.SetParent(rtRoot, false);
            var vpRt = vpGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(0, 86);
            vpRt.offsetMax = new Vector2(0, -68);
            var vpBg = vpGo.GetComponent<Image>();
            vpBg.color = new Color(0.11f, 0.19f, 0.28f, 1f);

            var contentGo = new GameObject("GraphContent", typeof(RectTransform));
            contentGo.transform.SetParent(vpGo.transform, false);
            _contentRt = contentGo.GetComponent<RectTransform>();
            _contentRt.anchorMin = new Vector2(0.5f, 0.5f);
            _contentRt.anchorMax = new Vector2(0.5f, 0.5f);
            _contentRt.sizeDelta = new Vector2(2000f, 1500f);
            _contentRt.anchoredPosition = Vector2.zero;
            _contentRt.localScale = Vector3.one * 0.72f;

            _panZoom = vpGo.GetComponent<SkillTreePanZoom>();
            _panZoom.Content = _contentRt;

            _linesLayer = CreateFullLayer("LinesLayer", _contentRt);
            var labelsLayer = CreateFullLayer("BranchLabels", _contentRt);
            _nodesLayer = CreateFullLayer("NodesLayer", _contentRt);

            AddBranchAxisLabel(labelsLayer, "건축 / 높이기", new Vector2(0, 635), UiBuilderHelper.ShovelYellow);
            AddBranchAxisLabel(labelsLayer, "채집 / 자동화", new Vector2(-720, 200), UiBuilderHelper.WaterTeal);
            AddBranchAxisLabel(labelsLayer, "물길 / 방어", new Vector2(720, 200), new Color(0.50f, 0.90f, 0.56f));
            AddBranchAxisLabel(labelsLayer, "탐험 / 보상", new Vector2(0, -595), new Color(0.98f, 0.65f, 0.48f));

            // Header bar
            var header = UiBuilderHelper.CreatePanel(
                "TreeHeader", rtRoot,
                new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(10, -64), new Vector2(-10, -8),
                UiBuilderHelper.CreamBg, true);

            var glassPill = UiBuilderHelper.CreatePanel(
                "GlassPill", header,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(12, -21), new Vector2(162, 21),
                UiBuilderHelper.SandPanel, true);
            _glassText = UiBuilderHelper.CreateText("GlassTxt", glassPill, "바다유리 0", _font, 17f, UiBuilderHelper.NavyInk);

            _progressText = UiBuilderHelper.CreateText("ProgTxt", header, "해금 0/0", _font, 16f, UiBuilderHelper.MutedInk, TextAlignmentOptions.MidlineLeft);
            _progressText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _progressText.rectTransform.anchorMax = new Vector2(0f, 1f);
            _progressText.rectTransform.pivot = new Vector2(0f, 0.5f);
            _progressText.rectTransform.anchoredPosition = new Vector2(174f, 0f);
            _progressText.rectTransform.sizeDelta = new Vector2(140f, 0f);

            // Stage Selector (free replay across 1..HighestUnlockedStage)
            var stageBox = UiBuilderHelper.CreatePanel(
                "StageSelector", header,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-200, -22), new Vector2(180, 22),
                UiBuilderHelper.SandPanel, true);

            _prevStageBtn = UiBuilderHelper.CreateButton("PrevStage", stageBox, "<", _font, 20f, UiBuilderHelper.DeepOcean, Color.white, () =>
            {
                _previewStage = Mathf.Max(1, _previewStage - 1);
                RefreshStageSelector();
            });
            UiBuilderHelper.SetRect(_prevStageBtn.GetComponent<RectTransform>(), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(38, 36));

            _stageText = UiBuilderHelper.CreateText("StageLabel", stageBox, "스테이지 1", _font, 16f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(_stageText.rectTransform, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, new Vector2(-90, 0));

            _nextStageBtn = UiBuilderHelper.CreateButton("NextStage", stageBox, ">", _font, 20f, UiBuilderHelper.DeepOcean, Color.white, () =>
            {
                _previewStage = Mathf.Min(_gm.State.HighestUnlockedStage, _previewStage + 1);
                RefreshStageSelector();
            });
            UiBuilderHelper.SetRect(_nextStageBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(38, 36));

            // Center & Deploy buttons
            var centerBtn = UiBuilderHelper.CreateButton("CenterBtn", header, "중앙", _font, 16f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
            {
                _panZoom.ResetView(0.72f);
            });
            UiBuilderHelper.SetRect(centerBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-248, 0), new Vector2(76, 40));

            var closeBtn = UiBuilderHelper.CreateButton("CloseBtn", header, "계속", _font, 16f, UiBuilderHelper.DeepOcean, Color.white, () =>
            {
                Close(false);
            });
            UiBuilderHelper.SetRect(closeBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-164, 0), new Vector2(76, 40));

            var goBtn = UiBuilderHelper.CreateButton("DeployBtn", header, "출격!", _font, 20f, UiBuilderHelper.BucketRed, Color.white, () =>
            {
                _rootGo.SetActive(false);
                _gm.SelectStageAndStart(_previewStage);
            });
            UiBuilderHelper.SetRect(goBtn.GetComponent<RectTransform>(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-62, 0), new Vector2(112, 42));

            // Fixed Bottom Tooltip Bar (never covers graph nodes)
            var tipPanel = UiBuilderHelper.CreatePanel(
                "TooltipBar", rtRoot,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(-430, 10), new Vector2(430, 78),
                UiBuilderHelper.CreamSolid, true);

            _tooltipText = UiBuilderHelper.CreateText(
                "TooltipText", tipPanel,
                "노드 위에 마우스를 올리면 효과가 표시됩니다 | 드래그: 이동 | 휠: 확대/축소",
                _font, 17f, UiBuilderHelper.NavyInk, TextAlignmentOptions.Center);
            UiBuilderHelper.SetRect(_tooltipText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-28, -8));

            BuildGraphNodes();
            _rootGo.SetActive(false);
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

        private void AddBranchAxisLabel(Transform parent, string text, Vector2 pos, Color col)
        {
            var t = UiBuilderHelper.CreateText("Axis_" + text, parent, text, _font, 24f, new Color(col.r, col.g, col.b, 0.65f));
            t.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.anchoredPosition = pos;
            t.rectTransform.sizeDelta = new Vector2(260f, 40f);
        }

        private void BuildGraphNodes()
        {
            foreach (Transform c in _linesLayer) Destroy(c.gameObject);
            foreach (Transform c in _nodesLayer) Destroy(c.gameObject);
            _nodes.Clear();

            var upgrades = _gm.Database.Upgrades;
            for (int i = 0; i < upgrades.Count; i++)
            {
                var u = upgrades[i];
                if (u == null) continue;

                Image lineImg = null;
                if (!string.IsNullOrEmpty(u.RequiresUpgradeId))
                {
                    var parentData = _gm.Database.GetUpgrade(u.RequiresUpgradeId);
                    if (parentData != null)
                        lineImg = CreateConnectorLine(new Vector2(parentData.TreeX, parentData.TreeY), new Vector2(u.TreeX, u.TreeY));
                }

                float w = u.IsActionUnlock ? 154f : 142f;
                float h = u.IsActionUnlock ? 66f : 60f;
                string capturedId = u.Id;
                var btn = UiBuilderHelper.CreateButton($"Node_{u.Id}", _nodesLayer, u.DisplayName, _font, 13f, UiBuilderHelper.SandPanel, UiBuilderHelper.NavyInk, () =>
                {
                    if (_gm.Shop.TryBuy(capturedId))
                    {
                        RefreshTree();
                    }
                    else
                    {
                        _gm.AudioManager?.PlayError();
                    }
                });

                var rt = btn.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(u.TreeX, u.TreeY);
                rt.sizeDelta = new Vector2(w, h);

                var btnLbl = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (btnLbl != null)
                {
                    btnLbl.rectTransform.offsetMin = new Vector2(8f, 9f);
                    btnLbl.rectTransform.offsetMax = new Vector2(-8f, -4f);
                    btnLbl.lineSpacing = -6f;
                }

                var proxy = btn.gameObject.AddComponent<SkillNodeHoverProxy>();
                proxy.Data = u;
                proxy.Owner = this;

                _nodes[u.Id] = new NodeUi
                {
                    Data = u,
                    Btn = btn,
                    Bg = btn.GetComponent<Image>(),
                    Label = btn.GetComponentInChildren<TextMeshProUGUI>(),
                    Rt = rt,
                    LineToParent = lineImg
                };
            }
        }

        private Image CreateConnectorLine(Vector2 a, Vector2 b)
        {
            var go = new GameObject("Line", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_linesLayer, false);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.color = new Color(0.45f, 0.52f, 0.60f, 0.55f);

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            Vector2 dir = b - a;
            rt.sizeDelta = new Vector2(dir.magnitude, 6f);
            rt.anchoredPosition = (a + b) * 0.5f;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            return img;
        }

        public void Open(int defaultStage = -1)
        {
            if (_rootGo == null) return;
            _previewStage = defaultStage > 0
                ? Mathf.Clamp(defaultStage, 1, _gm.State.HighestUnlockedStage)
                : Mathf.Clamp(_gm.State.CurrentStage, 1, _gm.State.HighestUnlockedStage);
            _hovered = null;
            _rootGo.SetActive(true);
            _panZoom.ResetView(0.72f);
            RefreshTree();
        }

        public void Close(bool startRun = false)
        {
            if (_rootGo == null) return;
            _rootGo.SetActive(false);
            if (startRun)
                _gm.SelectStageAndStart(_previewStage);
            else
            {
                _gm.Run.IsInShop = false;
                _gm.TideClock.IsPaused = _gm.Run.IsPaused || _gm.Run.IsSettling;
            }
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
            if (_gm == null || _nodes.Count == 0) return;
            var cat = _gm.VisualCatalog;
            int unlockedNodes = 0;

            foreach (var kv in _nodes)
            {
                var n = kv.Value;
                var u = n.Data;
                int lv = _gm.State.GetUpgradeLevel(u.Id);
                if (lv > 0) unlockedNodes++;

                var state = _gm.Shop.GetNodeState(u, out int cost, out string reason);
                n.State = state;

                bool visible = state != SkillNodeState.Hidden;
                n.Btn.gameObject.SetActive(visible);
                if (n.LineToParent != null)
                {
                    n.LineToParent.gameObject.SetActive(visible);
                    if (visible)
                    {
                        if (lv > 0) n.LineToParent.color = UiBuilderHelper.ShovelYellow; // glowing golden connector!
                        else if (state == SkillNodeState.Purchasable) n.LineToParent.color = new Color(0.98f, 0.94f, 0.80f, 0.95f);
                        else n.LineToParent.color = new Color(0.45f, 0.52f, 0.60f, 0.48f);
                    }
                }
                if (!visible) continue;

                string tag = string.IsNullOrEmpty(u.IconTag) ? (u.IsActionUnlock ? "[행동]" : "[강화]") : u.IconTag;
                string lvTxt = u.MaxLevel > 1 ? $" Lv.{lv}/{u.MaxLevel}" : "";

                if (state == SkillNodeState.Completed)
                {
                    if (cat != null && cat.UiBtnGreen != null) { n.Bg.sprite = cat.UiBtnGreen; n.Bg.color = Color.white; }
                    else n.Bg.color = UiBuilderHelper.GoodGreen;
                    n.Label.color = Color.white;
                    n.Label.text = $"{tag} {u.DisplayName}\n<size=11>[완료]{lvTxt}</size>";
                    n.Btn.interactable = true;
                }
                else if (state == SkillNodeState.Purchasable)
                {
                    if (cat != null && cat.UiBtnYellow != null) { n.Bg.sprite = cat.UiBtnYellow; n.Bg.color = Color.white; }
                    else n.Bg.color = UiBuilderHelper.ShovelYellow;
                    n.Label.color = UiBuilderHelper.NavyInk;
                    n.Label.text = $"{tag} {u.DisplayName}\n<size=11>유리 {cost}{lvTxt}</size>";
                    n.Btn.interactable = true;
                }
                else
                {
                    if (cat != null && cat.UiBtnGrey != null) { n.Bg.sprite = cat.UiBtnGrey; n.Bg.color = new Color(0.55f, 0.60f, 0.68f, 0.90f); }
                    else n.Bg.color = new Color(0.32f, 0.38f, 0.46f, 0.92f);
                    n.Label.color = new Color(0.92f, 0.94f, 0.96f, 0.90f);
                    string sub = cost > 0 ? $"유리 {cost}" : reason;
                    n.Label.text = $"{tag} {u.DisplayName}\n<size=11>{sub}{lvTxt}</size>";
                    n.Btn.interactable = false;
                }
                n.Rt.localScale = Vector3.one;
            }

            _glassText.text = $"바다유리 {NumberFormat.Format(_gm.State.SeaGlass)}";
            _progressText.text = $"해금 {unlockedNodes}/{_nodes.Count}";
            RefreshStageSelector();
            RefreshTooltip();
        }

        private void RefreshStageSelector()
        {
            int tier = _gm.Database.GetBeachTierForStage(_previewStage);
            string tierName = _gm.Database.GetBeachTierName(tier);
            string boss = (_previewStage % 10 == 0) ? " [보스]" : "";
            _stageText.text = $"S{_previewStage}/{_gm.State.HighestUnlockedStage} | {tierName}{boss}";
            _prevStageBtn.interactable = _previewStage > 1;
            _nextStageBtn.interactable = _previewStage < _gm.State.HighestUnlockedStage;
        }

        private void RefreshTooltip()
        {
            if (_tooltipText == null) return;
            if (_hovered == null)
            {
                _tooltipText.text = "노드 위에 마우스를 올리면 효과가 표시됩니다 | 드래그: 이동 | 휠: 확대/축소";
                return;
            }
            var u = _hovered;
            int lv = _gm.State.GetUpgradeLevel(u.Id);
            var st = _gm.Shop.GetNodeState(u, out int cost, out string reason);
            string tag = string.IsNullOrEmpty(u.IconTag) ? (u.IsActionUnlock ? "[행동]" : "[강화]") : u.IconTag;
            string status = st == SkillNodeState.Completed ? "[완료]"
                          : st == SkillNodeState.Purchasable ? $"유리 {cost} (클릭해 구매)"
                          : cost > 0 ? $"{reason} (필요 유리 {cost})"
                          : reason;
            _tooltipText.text = $"{tag} {u.DisplayName} (Lv.{lv}/{u.MaxLevel})  |  {u.Description}\n<color=#2F8FA8>{status}</color>";
        }

        private void Update()
        {
            if (!IsOpen) return;
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.045f;
            foreach (var kv in _nodes)
            {
                var n = kv.Value;
                if (n.State == SkillNodeState.Purchasable && n.Rt != null)
                    n.Rt.localScale = Vector3.one * pulse;
            }
        }
    }
}
