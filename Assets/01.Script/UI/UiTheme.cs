using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace BeforeTheTide.UI
{
    /// <summary>
    /// Single source for UI colors, type sizes and motion timing (Docs/09 rules 3-2, 4-1, 4-4).
    /// Screens never write their own color or font size.
    /// </summary>
    public static class UiTheme
    {
        // Paper and ink
        public static readonly Color Paper = Hex("#FFF6E4");
        public static readonly Color PaperShade = Hex("#EBD9B4");
        public static readonly Color Ink = Hex("#1F364D");
        public static readonly Color InkSoft = Hex("#5E6B75");
        public static readonly Color Dim = new Color(0.05f, 0.14f, 0.22f, 0.55f);

        // Roles
        public static readonly Color Primary = Hex("#F6C744");   // reward, selection, the one main button
        public static readonly Color Danger = Hex("#E8483B");
        public static readonly Color DangerInk = Hex("#C9352A"); // danger as small text on paper
        public static readonly Color Sea = Hex("#1F7A9C");
        public static readonly Color SeaLight = Hex("#5BBCC4");
        public static readonly Color Good = Hex("#3F9B5B");
        public static readonly Color WetSand = Hex("#C98F55");
        public static readonly Color GoldSand = Hex("#F4B942");

        // Floating words over the world (always outlined)
        public static readonly Color FloatSand = Hex("#FFE3A0");
        public static readonly Color FloatWater = Hex("#A8ECF5");
        public static readonly Color FloatReward = Hex("#FFD84F");
        public static readonly Color FloatGood = Hex("#A6F2B0");
        public static readonly Color FloatDanger = Hex("#FF8A7A");

        // Type scale. Nothing on a player-facing screen goes below Caption.
        public const float Display = 56f;
        public const float Title = 40f;
        public const float Heading = 26f;
        public const float Body = 20f;
        public const float Caption = 16f;

        // Motion (seconds, unscaled)
        public const float Instant = 0.08f;
        public const float Tap = 0.18f;
        public const float Enter = 0.28f;
        public const float Exit = 0.16f;

        private static readonly Dictionary<TMP_FontAsset, Material> OutlineMats = new Dictionary<TMP_FontAsset, Material>();

        public static Color Hex(string hex, float a = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c)) { c.a = a; return c; }
            return new Color(1f, 1f, 1f, a);
        }

        /// <summary>Ink outline for text drawn directly over the beach or sea.</summary>
        public static void ApplyOutline(TextMeshProUGUI text)
        {
            var font = text.font;
            if (font == null || font.material == null) return;
            if (!OutlineMats.TryGetValue(font, out var mat) || mat == null)
            {
                mat = new Material(font.material) { name = font.name + "_Outline", hideFlags = HideFlags.HideAndDontSave };
                mat.EnableKeyword("OUTLINE_ON");
                mat.SetFloat("_FaceDilate", 0.18f);
                mat.SetFloat("_OutlineWidth", 0.26f);
                mat.SetColor("_OutlineColor", Ink);
                OutlineMats[font] = mat;
            }
            text.fontSharedMaterial = mat;
        }
    }
}
