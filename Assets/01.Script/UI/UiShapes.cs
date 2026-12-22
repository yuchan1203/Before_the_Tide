using UnityEngine;

namespace BeforeTheTide.UI
{
    /// <summary>
    /// UI shapes drawn once at runtime in grayscale, so one sprite takes any theme tint (Docs/09 rule 4-2).
    /// Drawn at 2x and 9-sliced, so corners stay crisp above 720p.
    /// </summary>
    public static class UiShapes
    {
        private const float PixelsPerUnit = 200f;

        private static Sprite _panel;
        private static Sprite _button;
        private static Sprite _pill;
        private static Texture2D _sandTile;

        /// <summary>Paper card with a soft edge.</summary>
        public static Sprite Panel => _panel != null ? _panel : _panel = RoundedBox("UiPanel", 72, 26f, 3f, 0.80f, 4f, 0.74f);

        /// <summary>Paper button with a thick lip: it looks pressable.</summary>
        public static Sprite Button => _button != null ? _button : _button = RoundedBox("UiButton", 72, 22f, 3f, 0.72f, 11f, 0.66f);

        /// <summary>Flat round-ended bar for gauges, chips and lines.</summary>
        public static Sprite Pill => _pill != null ? _pill : _pill = RoundedBox("UiPill", 48, 16f, 0f, 1f, 0f, 1f);

        /// <summary>Seamless pale sand for full-screen menu backgrounds.</summary>
        public static Texture2D SandTile => _sandTile != null ? _sandTile : _sandTile = BuildSandTile(256);

        private static Sprite RoundedBox(string name, int size, float radius, float border, float borderShade, float lip, float lipShade)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float outer = BoxDistance(x + 0.5f - half, y + 0.5f - half, half - 1f, half - 1f, radius);
                    float shade = 1f;
                    if (lip > 0f)
                    {
                        // The face is the same box raised by the lip height
                        float face = BoxDistance(x + 0.5f - half, y + 0.5f - half - lip * 0.5f, half - 1f, half - 1f - lip * 0.5f, radius);
                        shade = Mathf.Lerp(1f, lipShade, Mathf.Clamp01(face + 0.5f));
                        if (border > 0f) shade = Mathf.Min(shade, Mathf.Lerp(1f, borderShade + (1f - borderShade) * 0.45f, Mathf.Clamp01(face + border + 0.5f)));
                    }
                    byte v = (byte)(Mathf.Clamp01(shade) * 255f);
                    byte a = (byte)(Mathf.Clamp01(0.5f - outer) * 255f);
                    px[y * size + x] = new Color32(v, v, v, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);

            float edge = Mathf.Min(half - 1f, radius + 2f);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit, 0,
                SpriteMeshType.FullRect, new Vector4(edge, Mathf.Min(half - 1f, edge + lip), edge, edge));
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static float BoxDistance(float x, float y, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(x) - hx + r;
            float qy = Mathf.Abs(y) - hy + r;
            float ox = Mathf.Max(qx, 0f);
            float oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static Texture2D BuildSandTile(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "UiSandTile",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color baseCol = UiTheme.Hex("#EDD6A6");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float n = TileNoise(u, v, 4) * 0.55f + TileNoise(u, v, 9) * 0.45f;
                    float ripple = Mathf.Sin((v * 5f + TileNoise(u, v, 3) * 0.55f) * Mathf.PI * 2f);
                    float grain = TileNoise(u, v, 128) - 0.5f;
                    float k = 1f + (n - 0.5f) * 0.07f + ripple * 0.012f + grain * 0.05f;
                    px[y * size + x] = new Color(baseCol.r * k, baseCol.g * k, baseCol.b * k, 1f);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        private static float TileNoise(float u, float v, int cells)
        {
            float x = u * cells;
            float y = v * cells;
            int x0 = (int)x;
            int y0 = (int)y;
            float fx = Mathf.SmoothStep(0f, 1f, x - x0);
            float fy = Mathf.SmoothStep(0f, 1f, y - y0);
            return Mathf.Lerp(
                Mathf.Lerp(Hash(x0 % cells, y0 % cells, cells), Hash((x0 + 1) % cells, y0 % cells, cells), fx),
                Mathf.Lerp(Hash(x0 % cells, (y0 + 1) % cells, cells), Hash((x0 + 1) % cells, (y0 + 1) % cells, cells), fx),
                fy);
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }
    }
}
