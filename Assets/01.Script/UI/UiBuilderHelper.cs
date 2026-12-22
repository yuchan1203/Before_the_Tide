using BeforeTheTide.Audio;
using BeforeTheTide.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    public static class UiBuilderHelper
    {
        public static VisualAssetCatalogSO ActiveCatalog;

        private static Sprite _whiteSprite;
        public static Sprite WhiteSprite
        {
            get
            {
                if (_whiteSprite == null)
                {
                    var tex = Texture2D.whiteTexture;
                    _whiteSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                }
                return _whiteSprite;
            }
        }

        public static Canvas CreateMainCanvas(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1.0f;
            return canvas;
        }

        public static RectTransform CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color bgColor, bool withSprite = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var img = go.GetComponent<Image>();
            if (withSprite)
            {
                img.sprite = UiShapes.Panel;
                img.type = Image.Type.Sliced;
            }
            img.color = bgColor;
            return rt;
        }

        public static TextMeshProUGUI CreateText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = raycast;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        public static Button CreateButton(string name, Transform parent, string label, TMP_FontAsset font, float fontSize, Color bgColor, Color textColor, UnityEngine.Events.UnityAction onClick, bool clickSound = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(UiButtonFeel));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = UiShapes.Button;
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            var btn = go.GetComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.selectedColor = Color.white;
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(0.90f, 0.88f, 0.84f, 1f);
            cb.disabledColor = new Color(0.82f, 0.82f, 0.82f, 0.55f);
            cb.fadeDuration = UiTheme.Instant;
            btn.colors = cb;
            // Keyboard focus would leave a clicked tool "selected" and let Space press it again
            btn.navigation = new Navigation { mode = Navigation.Mode.None };

            if (clickSound) btn.onClick.AddListener(() => AudioManager.Instance?.PlayUiClick());
            if (onClick != null) btn.onClick.AddListener(onClick);

            var txt = CreateText("Label", go.transform, label, font, fontSize, textColor, TextAlignmentOptions.Center, false);
            txt.rectTransform.offsetMin = new Vector2(8f, 6f);
            txt.rectTransform.offsetMax = new Vector2(-8f, 0f);
            return btn;
        }

        /// <summary>Icon from the catalog, or null when the catalog has none.</summary>
        public static Image CreateIcon(string iconId, Transform parent, float size, Vector2 anchor, Vector2 pos)
        {
            Sprite sprite = ActiveCatalog != null ? ActiveCatalog.GetIcon(iconId) : null;
            if (sprite == null) return null;
            var go = new GameObject("Icon_" + iconId, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Round-ended gauge. Drive it with <see cref="SetBar"/>.</summary>
        public static Image CreateBar(string name, Transform parent, Color track, Color fill, out RectTransform trackRt)
        {
            var bg = new GameObject(name, typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(parent, false);
            trackRt = bg.GetComponent<RectTransform>();
            var bgImg = bg.GetComponent<Image>();
            bgImg.sprite = UiShapes.Pill;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = track;
            bgImg.raycastTarget = false;

            var go = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(bg.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(0f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = UiShapes.Pill;
            img.type = Image.Type.Sliced;
            img.color = fill;
            img.raycastTarget = false;
            return img;
        }

        public static void SetBar(Image fill, float value01)
        {
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
            fill.enabled = value01 > 0.005f;
        }

        public static TMP_InputField CreateInputField(string name, Transform parent, string placeholderText, TMP_FontAsset font, bool isPassword = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = UiShapes.Panel;
            img.type = Image.Type.Sliced;
            img.color = Color.white;

            var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(go.transform, false);
            var taRt = textArea.GetComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(10f, 4f);
            taRt.offsetMax = new Vector2(-10f, -4f);

            var placeholder = CreateText("Placeholder", textArea.transform, placeholderText, font, UiTheme.Body, UiTheme.InkSoft, TextAlignmentOptions.MidlineLeft, false);
            var inputTxt = CreateText("Text", textArea.transform, "", font, UiTheme.Body, UiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);

            var field = go.GetComponent<TMP_InputField>();
            field.textViewport = taRt;
            field.textComponent = inputTxt;
            field.placeholder = placeholder;
            field.fontAsset = font;
            field.pointSize = UiTheme.Body;
            if (isPassword) field.contentType = TMP_InputField.ContentType.Password;
            return field;
        }

        public static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }
    }
}
