using BeforeTheTide.Data;
using BeforeTheTide.Prestige;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    internal sealed class SkillTreeTooltipView
    {
        private readonly RectTransform _rootRt;
        private readonly GameObject _cardGo;
        private readonly RectTransform _cardRt;
        private readonly TextMeshProUGUI _titleText;
        private readonly TextMeshProUGUI _descText;

        public bool IsVisible => _cardGo != null && _cardGo.activeSelf;

        public SkillTreeTooltipView(RectTransform rootRt, TMP_FontAsset font)
        {
            _rootRt = rootRt;

            var go = new GameObject("FloatingTooltipCard", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(rootRt, false);
            _cardGo = go;
            _cardRt = go.GetComponent<RectTransform>();
            _cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            _cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            _cardRt.pivot = new Vector2(0f, 1f);
            _cardRt.sizeDelta = new Vector2(336f, 116f);

            var bg = go.GetComponent<Image>();
            bg.raycastTarget = false;
            bg.sprite = UiShapes.Panel;
            bg.type = Image.Type.Sliced;
            bg.color = UiTheme.Paper;

            _titleText = UiBuilderHelper.CreateText("Title", go.transform, "", font, UiTheme.Body, UiTheme.Ink, TextAlignmentOptions.TopLeft, false);
            _titleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _titleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _titleText.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            _titleText.rectTransform.sizeDelta = new Vector2(-40f, 28f);

            _descText = UiBuilderHelper.CreateText("Desc", go.transform, "", font, UiTheme.Caption, UiTheme.InkSoft, TextAlignmentOptions.TopLeft, false);
            _descText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _descText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _descText.rectTransform.offsetMin = new Vector2(20f, 16f);
            _descText.rectTransform.offsetMax = new Vector2(-20f, -48f);

            _cardGo.SetActive(false);
        }

        public void Hide()
        {
            if (_cardGo != null)
                _cardGo.SetActive(false);
        }

        public void Show(
            UpgradeData upgrade,
            SkillNodeState state,
            int cost,
            string reason,
            UpgradeData parentData,
            RectTransform nodeRt)
        {
            if (_cardGo == null) return;

            if (state == SkillNodeState.Hidden)
            {
                _titleText.text = "아직 잠겨 있어요";
                _descText.text = parentData != null
                    ? $"먼저 '{parentData.DisplayName}'을(를) 배워요"
                    : "먼저 이어진 강화를 배워요";
            }
            else
            {
                _titleText.text = upgrade.DisplayName;
                _descText.text = (state == SkillNodeState.Locked && cost <= 0 && !string.IsNullOrEmpty(reason))
                    ? $"{upgrade.Description}\n<color=#C9352A>{reason}</color>"
                    : upgrade.Description;
            }

            _cardGo.SetActive(true);
            PositionNearNode(nodeRt);
        }

        public void PositionNearNode(RectTransform nodeRt)
        {
            if (nodeRt == null || _rootRt == null || _cardRt == null)
                return;

            Vector3 worldPos = nodeRt.position;
            Vector2 localPt = _rootRt.InverseTransformPoint(worldPos);

            float cardW = _cardRt.sizeDelta.x;
            float cardH = _cardRt.sizeDelta.y;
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

            _cardRt.anchoredPosition = new Vector2(x, y);
        }
    }
}
