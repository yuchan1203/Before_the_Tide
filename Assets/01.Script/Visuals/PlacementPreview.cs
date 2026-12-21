using System.Collections.Generic;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    public class PlacementPreview : MonoBehaviour
    {
        private readonly List<GameObject> _pool = new List<GameObject>(32);
        private Material _validMat;
        private Material _invalidMat;
        private BeachGrid _grid;

        public void Initialize(BeachGrid grid)
        {
            _grid = grid;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            _validMat = new Material(shader) { color = new Color(0.25f, 0.90f, 0.45f, 0.42f) };
            _invalidMat = new Material(shader) { color = new Color(0.92f, 0.28f, 0.23f, 0.45f) };
            SetTransparent(_validMat);
            SetTransparent(_invalidMat);
        }

        private static void SetTransparent(Material m)
        {
            if (m == null) return;
            m.SetFloat("_Surface", 1f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.renderQueue = 3050;
        }

        public void Show(IReadOnlyList<Vector2Int> cells, bool valid)
        {
            if (_grid == null || cells == null || cells.Count == 0)
            {
                HideAll();
                return;
            }

            while (_pool.Count < cells.Count)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = $"Preview_{_pool.Count}";
                var col = box.GetComponent<Collider>();
                if (col != null) Destroy(col);
                box.transform.SetParent(transform, false);
                box.transform.localScale = new Vector3(0.96f, 0.14f, 0.96f);
                _pool.Add(box);
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                if (i < cells.Count)
                {
                    var c = cells[i];
                    _pool[i].SetActive(true);
                    _pool[i].transform.position = _grid.CellToWorldCenter(c.x, c.y) + new Vector3(0f, 0.10f, 0f);
                    _pool[i].GetComponent<MeshRenderer>().sharedMaterial = valid ? _validMat : _invalidMat;
                }
                else
                {
                    _pool[i].SetActive(false);
                }
            }
        }

        public void HideAll()
        {
            for (int i = 0; i < _pool.Count; i++)
                if (_pool[i] != null) _pool[i].SetActive(false);
        }
    }
}
