using System.Collections.Generic;
using BeforeTheTide.Grid;
using BeforeTheTide.UI;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    /// <summary>
    /// Outlined cells under the cursor plus the faint build grid. Paper-white means "goes here", red means it cannot.
    /// </summary>
    public class PlacementPreview : MonoBehaviour
    {
        private const float FrameWidth = 0.09f;
        private static readonly int GridAlphaId = Shader.PropertyToID("_BttGridAlpha");

        private readonly List<MeshRenderer> _pool = new List<MeshRenderer>(32);
        private readonly Material[] _validMats = new Material[2];
        private readonly Material[] _invalidMats = new Material[2];
        private Mesh _mesh;
        private BeachGrid _grid;
        private float _gridAlpha;
        private float _gridTarget;

        public void Initialize(BeachGrid grid)
        {
            _grid = grid;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            _validMats[0] = CreateMaterial(shader, UiTheme.Paper, 0.95f);
            _validMats[1] = CreateMaterial(shader, UiTheme.Paper, 0.22f);
            _invalidMats[0] = CreateMaterial(shader, UiTheme.Danger, 0.95f);
            _invalidMats[1] = CreateMaterial(shader, UiTheme.Danger, 0.28f);
            _mesh = BuildFrameMesh();
            Shader.SetGlobalFloat(GridAlphaId, 0f);
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat(GridAlphaId, 0f);
            if (_mesh != null) Destroy(_mesh);
            for (int i = 0; i < 2; i++)
            {
                if (_validMats[i] != null) Destroy(_validMats[i]);
                if (_invalidMats[i] != null) Destroy(_invalidMats[i]);
            }
        }

        public void SetGridVisible(bool visible) => _gridTarget = visible ? 0.55f : 0f;

        private void Update()
        {
            if (Mathf.Approximately(_gridAlpha, _gridTarget)) return;
            _gridAlpha = Mathf.MoveTowards(_gridAlpha, _gridTarget, Time.unscaledDeltaTime / UiTheme.Tap);
            Shader.SetGlobalFloat(GridAlphaId, _gridAlpha);
        }

        public void Show(IReadOnlyList<Vector2Int> cells, bool valid)
        {
            if (_grid == null || cells == null || cells.Count == 0)
            {
                HideAll();
                return;
            }

            while (_pool.Count < cells.Count) _pool.Add(CreateCell(_pool.Count));

            for (int i = 0; i < _pool.Count; i++)
            {
                bool on = i < cells.Count;
                if (_pool[i].gameObject.activeSelf != on) _pool[i].gameObject.SetActive(on);
                if (!on) continue;

                var c = cells[i];
                var t = _pool[i].transform;
                t.localPosition = _grid.CellToWorldCenter(c.x, c.y) + new Vector3(0f, 0.09f, 0f);
                t.localRotation = Quaternion.Euler(-SlopeDegrees(c.x, c.y), 0f, 0f);
                _pool[i].sharedMaterials = valid ? _validMats : _invalidMats;
            }
        }

        public void HideAll()
        {
            for (int i = 0; i < _pool.Count; i++)
                if (_pool[i] != null && _pool[i].gameObject.activeSelf) _pool[i].gameObject.SetActive(false);
        }

        /// <summary>Lay the frame along the beach slope so its far edge does not sink into the sand.</summary>
        private float SlopeDegrees(int x, int y)
        {
            int near = Mathf.Max(0, y - 1);
            int far = Mathf.Min(_grid.Height - 1, y + 1);
            if (far == near) return 0f;
            float rise = (_grid.Cells[_grid.Index(x, far)].BaseGroundCm - _grid.Cells[_grid.Index(x, near)].BaseGroundCm) * _grid.CmToWorldY;
            return Mathf.Atan2(rise, far - near) * Mathf.Rad2Deg;
        }

        private MeshRenderer CreateCell(int index)
        {
            var go = new GameObject("Preview_" + index, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        private static Mesh BuildFrameMesh()
        {
            const float o = 0.49f;
            const float n = o - FrameWidth;
            var mesh = new Mesh { name = "PlacementFrame" };
            mesh.vertices = new[]
            {
                new Vector3(-o, 0f, -o), new Vector3(o, 0f, -o), new Vector3(o, 0f, o), new Vector3(-o, 0f, o),
                new Vector3(-n, 0f, -n), new Vector3(n, 0f, -n), new Vector3(n, 0f, n), new Vector3(-n, 0f, n)
            };
            mesh.subMeshCount = 2;
            mesh.SetTriangles(new[] { 0, 4, 5, 0, 5, 1, 1, 5, 6, 1, 6, 2, 2, 6, 7, 2, 7, 3, 3, 7, 4, 3, 4, 0 }, 0);
            mesh.SetTriangles(new[] { 4, 7, 6, 4, 6, 5 }, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material CreateMaterial(Shader shader, Color color, float alpha)
        {
            color.a = alpha;
            var m = new Material(shader) { color = color };
            m.SetFloat("_Surface", 1f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.renderQueue = 3050;
            return m;
        }
    }
}
