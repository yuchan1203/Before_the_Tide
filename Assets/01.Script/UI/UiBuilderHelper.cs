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

        public static readonly Color CreamBg = Hex("#FFF4DC", 0.96f);
        public static readonly Color CreamSolid = Hex("#FFF6E4", 1f);
        public static readonly Color SandPanel = Hex("#F7E6C4", 0.98f);
        public static readonly Color SandBorder = Hex("#C8A26E", 1f);
        public static readonly Color NavyInk = Hex("#1F364D", 1f);
        public static readonly Color MutedInk = Hex("#526576", 1f);
        public static readonly Color BucketRed = Hex("#E8483B", 1f);
        public static readonly Color ShovelYellow = Hex("#F6C744", 1f);
        public static readonly Color WaterTeal = Hex("#5BBCC4", 1f);
        public static readonly Color DeepOcean = Hex("#2F8FA8", 1f);
        public static readonly Color GoodGreen = Hex("#4CAF50", 1f);
        public static readonly Color OverlayDim = new Color(0.08f, 0.14f, 0.22f, 0.58f);

        public static Color Hex(string hex, float a = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c)) { c.a = a; return c; }
            return new Color(1, 1, 1, a);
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
            if (withSprite && ActiveCatalog != null && ActiveCatalog.UiPanelCream != null)
            {
                img.sprite = ActiveCatalog.UiPanelCream;
                img.type = Image.Type.Sliced;
                img.color = bgColor;
            }
            else
            {
                img.color = bgColor;
            }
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

        public static Button CreateButton(string name, Transform parent, string label, TMP_FontAsset font, float fontSize, Color bgColor, Color textColor, UnityEngine.Events.UnityAction onClick, Sprite overrideSprite = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();

            Sprite chosen = overrideSprite != null ? overrideSprite : PickButtonSprite(bgColor);
            if (chosen != null)
            {
                img.sprite = chosen;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.color = bgColor;
            }

            var btn = go.GetComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.06f, 1.04f, 0.96f, 1f);
            cb.pressedColor = new Color(0.84f, 0.82f, 0.78f, 1f);
            cb.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.62f);
            btn.colors = cb;

            if (onClick != null) btn.onClick.AddListener(onClick);

            var txt = CreateText("Label", go.transform, label, font, fontSize, textColor, TextAlignmentOptions.Center, false);
            txt.rectTransform.offsetMin = new Vector2(6f, 4f);
            txt.rectTransform.offsetMax = new Vector2(-6f, -2f);
            return btn;
        }

        private static Sprite PickButtonSprite(Color c)
        {
            if (ActiveCatalog == null) return null;
            if (c.r > 0.80f && c.g < 0.40f) return ActiveCatalog.UiBtnRed;
            if (c.r > 0.85f && c.g > 0.68f && c.b < 0.42f) return ActiveCatalog.UiBtnYellow;
            if (c.g > 0.62f && c.r < 0.45f) return ActiveCatalog.UiBtnGreen;
            if (c.b > 0.58f && c.r < 0.45f) return ActiveCatalog.UiBtnBlue;
            return ActiveCatalog.UiBtnGrey != null ? ActiveCatalog.UiBtnGrey : ActiveCatalog.UiPanelSand;
        }

        public static TMP_InputField CreateInputField(string name, Transform parent, string placeholderText, TMP_FontAsset font, bool isPassword = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            if (ActiveCatalog != null && ActiveCatalog.UiBarBg != null)
            {
                img.sprite = ActiveCatalog.UiBarBg;
                img.type = Image.Type.Sliced;
            }
            img.color = Color.white;

            var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(go.transform, false);
            var taRt = textArea.GetComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(10f, 4f);
            taRt.offsetMax = new Vector2(-10f, -4f);

            var placeholder = CreateText("Placeholder", textArea.transform, placeholderText, font, 18f, new Color(0.55f, 0.55f, 0.55f), TextAlignmentOptions.MidlineLeft, false);
            var inputTxt = CreateText("Text", textArea.transform, "", font, 18f, NavyInk, TextAlignmentOptions.MidlineLeft, false);

            var field = go.GetComponent<TMP_InputField>();
            field.textViewport = taRt;
            field.textComponent = inputTxt;
            field.placeholder = placeholder;
            field.fontAsset = font;
            field.pointSize = 18f;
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
