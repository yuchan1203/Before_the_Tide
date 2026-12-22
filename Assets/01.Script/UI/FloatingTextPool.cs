using System.Collections.Generic;
using BeforeTheTide.Core;
using TMPro;
using UnityEngine;

namespace BeforeTheTide.UI
{
    /// <summary>Outlined words that pop over a cell. Repeats on one spot stack instead of overprinting.</summary>
    public class FloatingTextPool : MonoBehaviour
    {
        private const float LifeSec = 0.95f;
        private const float StackPx = 24f;

        private class FloatingEntry
        {
            public RectTransform Rt;
            public TextMeshProUGUI Txt;
            public Vector3 WorldPos;
            public float Life;
            public float Offset;
            public int Cell;
        }

        private GameManager _gm;
        private TMP_FontAsset _font;
        private Transform _floatingRoot;
        private readonly List<FloatingEntry> _pool = new List<FloatingEntry>(24);

        public void Build(Transform root, GameManager gm, TMP_FontAsset font)
        {
            _gm = gm;
            _font = font;

            _floatingRoot = new GameObject("FloatingTexts", typeof(RectTransform)).transform;
            _floatingRoot.SetParent(root, false);
            var fRt = _floatingRoot.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
        }

        public void Spawn(int cellIdx, string text, Color color)
        {
            if (_gm == null || _gm.Grid == null || cellIdx < 0 || cellIdx >= _gm.Grid.CellCount) return;
            ref var cell = ref _gm.Grid.Cells[cellIdx];

            FloatingEntry entry = null;
            for (int i = 0; i < _pool.Count; i++)
            {
                var other = _pool[i];
                if (other.Life <= 0f)
                {
                    entry ??= other;
                    continue;
                }
                // Push fresh neighbours on the same cell up so the newest word is always readable
                if (other.Cell == cellIdx && other.Life > LifeSec * 0.45f) other.Offset += StackPx;
            }

            if (entry == null)
            {
                var txt = UiBuilderHelper.CreateText($"Float_{_pool.Count}", _floatingRoot, "", _font, UiTheme.Heading, color);
                UiTheme.ApplyOutline(txt);
                txt.textWrappingMode = TextWrappingModes.NoWrap;
                txt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                txt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                txt.rectTransform.sizeDelta = new Vector2(360f, 40f);
                entry = new FloatingEntry { Rt = txt.rectTransform, Txt = txt };
                _pool.Add(entry);
            }

            entry.WorldPos = _gm.Grid.CellToWorldTop(cell.X, cell.Y) + new Vector3(0f, 0.35f, 0f);
            entry.Life = LifeSec;
            entry.Offset = 0f;
            entry.Cell = cellIdx;
            entry.Txt.text = text;
            entry.Txt.color = color;
            entry.Rt.localScale = Vector3.zero;
            entry.Txt.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            if (_gm == null || _gm.CameraRig == null) return;
            var cam = _gm.CameraRig.Camera;
            if (cam == null) return;
            float canvasScale = _floatingRoot.lossyScale.x;

            for (int i = 0; i < _pool.Count; i++)
            {
                var fe = _pool[i];
                if (fe.Life <= 0f) continue;
                fe.Life -= dt;
                if (fe.Life <= 0f)
                {
                    fe.Txt.gameObject.SetActive(false);
                    continue;
                }
                float age = LifeSec - fe.Life;
                float rise = 1f - Mathf.Pow(1f - age / LifeSec, 3f);
                Vector3 screen = cam.WorldToScreenPoint(fe.WorldPos);
                screen.y += (fe.Offset + rise * 34f) * canvasScale;
                screen.z = 0f;
                fe.Rt.position = screen;
                float pop = Mathf.Clamp01(age / UiTheme.Tap);
                fe.Rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.5f, 1f, UiMotion.EaseOutBack(pop));
                fe.Txt.alpha = Mathf.Clamp01(fe.Life / 0.28f);
            }
        }
    }
}
