using System.Collections.Generic;
using BeforeTheTide.Core;
using TMPro;
using UnityEngine;

namespace BeforeTheTide.UI
{
    public class FloatingTextPool : MonoBehaviour
    {
        private class FloatingEntry
        {
            public RectTransform Rt;
            public TextMeshProUGUI Txt;
            public Vector3 WorldPos;
            public float Life;
            public float MaxLife;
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
            Vector3 wp = _gm.Grid.CellToWorldTop(cell.X, cell.Y) + new Vector3(0f, 0.35f, 0f);

            FloatingEntry entry = null;
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i].Life <= 0f)
                {
                    entry = _pool[i];
                    break;
                }
            }

            if (entry == null)
            {
                var txt = UiBuilderHelper.CreateText($"Float_{_pool.Count}", _floatingRoot, "", _font, 19f, color);
                txt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                txt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                txt.rectTransform.sizeDelta = new Vector2(220f, 34f);
                entry = new FloatingEntry { Rt = txt.rectTransform, Txt = txt };
                _pool.Add(entry);
            }

            entry.WorldPos = wp;
            entry.Life = 0.95f;
            entry.MaxLife = 0.95f;
            entry.Txt.text = text;
            entry.Txt.color = color;
            entry.Txt.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            if (_gm == null || _gm.CameraRig == null) return;
            var cam = _gm.CameraRig.Camera;
            if (cam == null) return;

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
                float p = 1f - fe.Life / fe.MaxLife;
                fe.Rt.position = cam.WorldToScreenPoint(fe.WorldPos + new Vector3(0f, p * 0.85f, 0f));
                Color col = fe.Txt.color;
                col.a = 1f - p * p;
                fe.Txt.color = col;
            }
        }
    }
}
