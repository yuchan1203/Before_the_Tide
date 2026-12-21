using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    public static class UiBuilderHelper
    {
        public static readonly Color CreamBg = Hex("#FAF3E0", 0.94f);
        public static readonly Color CreamSolid = Hex("#FAF3E0", 1f);
        public static readonly Color SandPanel = Hex("#EFE1C2", 0.95f);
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

        public static RectTransform CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color bgColor, bool withOutline = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var img = go.GetComponent<Image>();
            img.color = bgColor;

            if (withOutline)
            {
                var outline = go.AddComponent<Outline>();
                outline.effectColor = SandBorder;
                outline.effectDistance = new Vector2(2f, -2f);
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

        public static Button CreateButton(string name, Transform parent, string label, TMP_FontAsset font, float fontSize, Color bgColor, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = bgColor;

            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0.35f, 0.25f, 0.14f, 0.45f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var btn = go.GetComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 0.98f, 0.90f, 1f);
            cb.pressedColor = new Color(0.86f, 0.84f, 0.78f, 1f);
            cb.disabledColor = new Color(0.72f, 0.72f, 0.72f, 0.65f);
            btn.colors = cb;

            if (onClick != null) btn.onClick.AddListener(onClick);

            var txt = CreateText("Label", go.transform, label, font, fontSize, textColor, TextAlignmentOptions.Center, false);
            txt.rectTransform.offsetMin = new Vector2(4f, 2f);
            txt.rectTransform.offsetMax = new Vector2(-4f, -2f);
            return btn;
        }

        public static TMP_InputField CreateInputField(string name, Transform parent, string placeholderText, TMP_FontAsset font, bool isPassword = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField), typeof(Outline));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = Color.white;
            var ol = go.GetComponent<Outline>();
            ol.effectColor = SandBorder;
            ol.effectDistance = new Vector2(1.5f, -1.5f);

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
