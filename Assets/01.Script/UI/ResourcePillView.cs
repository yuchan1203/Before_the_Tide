using BeforeTheTide.Core;
using TMPro;
using UnityEngine;

namespace BeforeTheTide.UI
{
    /// <summary>One resource on the HUD: icon + number, with gain and shortage reactions.</summary>
    internal sealed class ResourcePillView
    {
        private const float DangerSec = 0.6f;

        public readonly RectTransform Rect;
        private readonly TextMeshProUGUI _value;
        private readonly UiMotion _motion;
        private string _shown;
        private float _dangerLeft;

        public ResourcePillView(Transform parent, string name, string iconId, TMP_FontAsset font, float width = 104f)
        {
            Rect = UiBuilderHelper.CreatePanel(name, parent, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero, UiTheme.Paper);
            Rect.sizeDelta = new Vector2(width, 44f);
            UiBuilderHelper.CreateIcon(iconId, Rect, 28f, new Vector2(0f, 0.5f), new Vector2(22f, 1f));
            _value = UiBuilderHelper.CreateText("Value", Rect, "0", font, UiTheme.Body, UiTheme.Ink, TextAlignmentOptions.MidlineLeft);
            _value.rectTransform.offsetMin = new Vector2(40f, 2f);
            _value.rectTransform.offsetMax = new Vector2(-4f, 0f);
            _value.textWrappingMode = TextWrappingModes.NoWrap;
            _motion = UiMotion.On(Rect);
        }

        public void SetVisible(bool visible) => Rect.gameObject.SetActive(visible);

        public void SetValue(double amount)
        {
            string text = NumberFormat.Format(amount);
            if (text == _shown) return;
            _shown = text;
            _value.text = text;
        }

        public void Gain() => _motion.Punch(0.12f);

        public void Lack()
        {
            _motion.Shake();
            _value.color = UiTheme.DangerInk;
            _dangerLeft = DangerSec;
        }

        public void Tick(float dt)
        {
            if (_dangerLeft <= 0f) return;
            _dangerLeft -= dt;
            if (_dangerLeft <= 0f) _value.color = UiTheme.Ink;
        }
    }
}
