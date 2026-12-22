using UnityEngine;

namespace BeforeTheTide.Grid
{
    /// <summary>
    /// Builds a single low-poly mesh for the 40x24 beach grid with pre-allocated arrays (zero GC).
    /// Each cell has a top quad and 4 skirt/side quads so trenches and steps look crisp.
    /// Total vertices: 960 * 20 = 19,200 (fits cleanly in 16-bit index buffer for WebGL2).
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public class TerrainMeshBuilder : MonoBehaviour
    {
        [SerializeField] private Color _drySandColor = new Color(0.914f, 0.835f, 0.659f, 1f); // #E9D5A8
        [SerializeField] private Color _wetSandColor = new Color(0.784f, 0.635f, 0.431f, 1f); // #C8A26E
        [SerializeField] private Color _trenchColor = new Color(0.62f, 0.49f, 0.34f, 1f);
        [SerializeField] private Color _lockedSandColor = new Color(0.73f, 0.66f, 0.54f, 1f);
        [SerializeField] private Color _boundaryTint = new Color(0.93f, 0.80f, 0.54f, 1f);
        [SerializeField] private Color _previewFoamColor = new Color(1f, 1f, 1f, 1f);
        [SerializeField] private Color _previewBandColor = new Color(0.84f, 0.96f, 0.98f, 1f);
        [SerializeField] private Color _previewWeakSpotColor = new Color(0.91f, 0.28f, 0.23f, 1f);

        private BeachGrid _grid;
        private Mesh _mesh;
        private MeshCollider _collider;
        private Vector3[] _vertices;
        private Vector3[] _normals;
        private Color32[] _colors;
        private int[] _triangles;
        private bool _initialized;

        private const int VertsPerCell = 20;
        private const int TrisPerCell = 30; // 5 quads * 2 tris * 3 indices
        private const float SkirtBottomY = -1.2f;

        public void Initialize(BeachGrid grid, Material sandMaterial)
        {
            _grid = grid;
            var mf = GetComponent<MeshFilter>();
            var mr = GetComponent<MeshRenderer>();
            _collider = GetComponent<MeshCollider>();

            if (sandMaterial != null)
            {
                mr.sharedMaterial = sandMaterial;
            }
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;

            int count = _grid.CellCount;
            _vertices = new Vector3[count * VertsPerCell];
            _normals = new Vector3[count * VertsPerCell];
            _colors = new Color32[count * VertsPerCell];
            _triangles = new int[count * TrisPerCell];

            BuildStaticTopology();

            _mesh = new Mesh
            {
                name = "BeachTerrainMesh"
            };
            _mesh.MarkDynamic();
            RebuildMesh(true);
            mf.sharedMesh = _mesh;
            _initialized = true;
        }

        private void BuildStaticTopology()
        {
            for (int i = 0; i < _grid.CellCount; i++)
            {
                int vb = i * VertsPerCell;
                int tb = i * TrisPerCell;

                // Normals: 0-3 top, 4-7 south(-Z), 8-11 north(+Z), 12-15 west(-X), 16-19 east(+X)
                for (int k = 0; k < 4; k++) _normals[vb + k] = Vector3.up;
                for (int k = 4; k < 8; k++) _normals[vb + k] = Vector3.back;
                for (int k = 8; k < 12; k++) _normals[vb + k] = Vector3.forward;
                for (int k = 12; k < 16; k++) _normals[vb + k] = Vector3.left;
                for (int k = 16; k < 20; k++) _normals[vb + k] = Vector3.right;

                for (int q = 0; q < 5; q++)
                {
                    int qv = vb + q * 4;
                    int qt = tb + q * 6;
                    _triangles[qt + 0] = qv + 0;
                    _triangles[qt + 1] = qv + 2;
                    _triangles[qt + 2] = qv + 1;
                    _triangles[qt + 3] = qv + 2;
                    _triangles[qt + 4] = qv + 3;
                    _triangles[qt + 5] = qv + 1;
                }
            }
        }

        public void RebuildMesh(bool updateCollider = false)
        {
            if (_grid == null) return;
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "BeachTerrainMesh" };
                _mesh.MarkDynamic();
            }

            float cmToY = _grid.CmToWorldY;
            int w = _grid.Width;
            int h = _grid.Height;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = _grid.Index(x, y);
                    ref Cell cell = ref _grid.Cells[idx];

                    float topY = (cell.CellFloorCm + (cell.HasRuins && !cell.IsStandingStructure ? cell.RuinsHeightCm : 0f)) * cmToY;
                    float x0 = x;
                    float x1 = x + 1f;
                    float z0 = y;
                    float z1 = y + 1f;

                    float southY = y > 0 ? Mathf.Min(topY, _grid.Cells[_grid.Index(x, y - 1)].CellFloorCm * cmToY) : SkirtBottomY;
                    float northY = y < h - 1 ? Mathf.Min(topY, _grid.Cells[_grid.Index(x, y + 1)].CellFloorCm * cmToY) : SkirtBottomY;
                    float westY = x > 0 ? Mathf.Min(topY, _grid.Cells[_grid.Index(x - 1, y)].CellFloorCm * cmToY) : SkirtBottomY;
                    float eastY = x < w - 1 ? Mathf.Min(topY, _grid.Cells[_grid.Index(x + 1, y)].CellFloorCm * cmToY) : SkirtBottomY;

                    int vb = idx * VertsPerCell;

                    // Top quad (0,1,2,3 = SW, SE, NW, NE)
                    _vertices[vb + 0] = new Vector3(x0, topY, z0);
                    _vertices[vb + 1] = new Vector3(x1, topY, z0);
                    _vertices[vb + 2] = new Vector3(x0, topY, z1);
                    _vertices[vb + 3] = new Vector3(x1, topY, z1);

                    // South face (-Z)
                    _vertices[vb + 4] = new Vector3(x0, southY, z0);
                    _vertices[vb + 5] = new Vector3(x1, southY, z0);
                    _vertices[vb + 6] = new Vector3(x0, topY, z0);
                    _vertices[vb + 7] = new Vector3(x1, topY, z0);

                    // North face (+Z)
                    _vertices[vb + 8] = new Vector3(x1, northY, z1);
                    _vertices[vb + 9] = new Vector3(x0, northY, z1);
                    _vertices[vb + 10] = new Vector3(x1, topY, z1);
                    _vertices[vb + 11] = new Vector3(x0, topY, z1);

                    // West face (-X)
                    _vertices[vb + 12] = new Vector3(x0, westY, z1);
                    _vertices[vb + 13] = new Vector3(x0, westY, z0);
                    _vertices[vb + 14] = new Vector3(x0, topY, z1);
                    _vertices[vb + 15] = new Vector3(x0, topY, z0);

                    // East face (+X)
                    _vertices[vb + 16] = new Vector3(x1, eastY, z0);
                    _vertices[vb + 17] = new Vector3(x1, eastY, z1);
                    _vertices[vb + 18] = new Vector3(x1, topY, z0);
                    _vertices[vb + 19] = new Vector3(x1, topY, z1);

                    // Vertex colors
                    Color col = ComputeCellColor(ref cell);
                    Color32 topCol = col;
                    Color32 sideCol = new Color(col.r * 0.88f, col.g * 0.85f, col.b * 0.80f, 1f);

                    for (int k = 0; k < 4; k++) _colors[vb + k] = topCol;
                    for (int k = 4; k < 20; k++) _colors[vb + k] = sideCol;
                }
            }

            _mesh.SetVertices(_vertices);
            if (!_initialized)
            {
                _mesh.SetNormals(_normals);
                _mesh.SetTriangles(_triangles, 0, true);
            }
            _mesh.SetColors(_colors);
            _mesh.RecalculateBounds();

            if (updateCollider && _collider != null)
            {
                _collider.sharedMesh = null;
                _collider.sharedMesh = _mesh;
            }

            _grid.IsTerrainDirty = false;
        }

        private Color ComputeCellColor(ref Cell cell)
        {
            bool active = _grid.IsActiveCell(cell.X, cell.Y);

            // Deterministic tiny cell variation for natural beach sand look
            int hash = (cell.X * 73856093) ^ (cell.Y * 19349663);
            float noise = ((hash & 255) / 255f - 0.5f) * 0.045f;

            Color c = Color.Lerp(_drySandColor, _wetSandColor, Mathf.Clamp01(cell.Wetness));
            if (cell.IsTrenchOrDrain)
            {
                c = Color.Lerp(c, _trenchColor, 0.72f);
            }
            if ((cell.X + cell.Y) % 2 == 0)
            {
                noise += 0.012f;
            }
            c.r = Mathf.Clamp01(c.r + noise);
            c.g = Mathf.Clamp01(c.g + noise * 0.9f);
            c.b = Mathf.Clamp01(c.b + noise * 0.7f);

            if (!active)
            {
                c = Color.Lerp(c, _lockedSandColor, 0.42f);
            }
            else if (cell.X == _grid.ActiveMinX || cell.X == _grid.ActiveMaxX || cell.Y == _grid.ActiveMaxY)
            {
                c = Color.Lerp(c, _boundaryTint, 0.22f);
            }

            // Wave preview weak spot & white stripe (accessible without color-only distinction)
            if (cell.PreviewWeakSpot)
            {
                c = Color.Lerp(c, _previewWeakSpotColor, 0.90f);
            }
            else if (cell.PreviewEdge)
            {
                c = Color.Lerp(c, _previewFoamColor, 0.85f);
            }
            else if (cell.PreviewFlooded)
            {
                bool stripe = ((cell.X + cell.Y) & 1) == 0;
                c = Color.Lerp(c, stripe ? _previewFoamColor : _previewBandColor, stripe ? 0.52f : 0.28f);
            }

            return c;
        }

        private void LateUpdate()
        {
            if (!_initialized || _grid == null) return;
            if (_grid.IsTerrainDirty)
            {
                RebuildMesh(false);
            }
        }
    }
}
