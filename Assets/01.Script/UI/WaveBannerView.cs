using BeforeTheTide.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    /// <summary>Big outlined words for the few moments that decide a run: a wave coming, a wave held.</summary>
    internal sealed class WaveBannerView
    {
        private const float AnnounceSec = 1.6f;
        private const float ResultSec = 2.8f;

        private readonly UiMotion _motion;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _sub;
        private float _left;

        public WaveBannerView(Transform root, TMP_FontAsset font, float centerX)
        {
            var go = new GameObject("WaveBanner", typeof(RectTransform));
            go.transform.SetParent(root, false);
            UiBuilderHelper.SetRect((RectTransform)go.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(centerX, -232f), new Vector2(900f, 110f));

            _title = CreateLine(go.transform, "Title", font, UiTheme.Display, 18f, 72f);

            // Outlined small text washes out on pale sand, so the detail sits on paper
            var chip = UiBuilderHelper.CreatePanel("Detail", go.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UiTheme.Paper);
            chip.anchoredPosition = new Vector2(0f, -36f);
            chip.GetComponent<Image>().raycastTarget = false;
            var lay = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            lay.padding = new RectOffset(18, 18, 5, 9);
            var fit = chip.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _sub = UiBuilderHelper.CreateText("Sub", chip, "", font, UiTheme.Body, UiTheme.Ink);
            _sub.textWrappingMode = TextWrappingModes.NoWrap;

            _motion = UiMotion.On(go);
            go.SetActive(false);
        }

        public void Show(string title, string sub, BannerTone tone)
        {
            _title.text = title;
            _title.color = tone == BannerTone.Danger ? UiTheme.FloatDanger : tone == BannerTone.Good ? UiTheme.FloatReward : UiTheme.Paper;
            _sub.text = sub;
            _left = tone == BannerTone.Good || sub.Length > 12 ? ResultSec : AnnounceSec;
            _motion.Show();
        }

        public bool IsShowing => _left > 0f;

        public void HideNow()
        {
            _left = 0f;
            _motion.gameObject.SetActive(false);
        }

        public void Tick(float dt)
        {
            if (_left <= 0f) return;
            _left -= dt;
            if (_left <= 0f) _motion.Hide();
        }

        private static TextMeshProUGUI CreateLine(Transform parent, string name, TMP_FontAsset font, float size, float y, float height)
        {
            var t = UiBuilderHelper.CreateText(name, parent, "", font, size, UiTheme.Paper);
            UiTheme.ApplyOutline(t);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            UiBuilderHelper.SetRect(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, y), new Vector2(0f, height));
            return t;
        }
    }
}
