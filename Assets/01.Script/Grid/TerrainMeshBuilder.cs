using System.Collections.Generic;
using UnityEngine;

namespace BeforeTheTide.Grid
{
    /// <summary>
    /// Builds a single mesh for the 40x24 beach grid with pre-allocated arrays (zero GC).
    /// Untouched sand is one continuous slope: the top quad follows the beach gradient, so side quads
    /// collapse to nothing and only dug cells show an edge (Docs/09 rule 3-1).
    /// Total vertices: 960 * 20 = 19,200 (fits cleanly in 16-bit index buffer for WebGL2).
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public class TerrainMeshBuilder : MonoBehaviour
    {
        [SerializeField] private Color _drySand = new Color(0.949f, 0.875f, 0.706f, 1f);  // #F2DFB4
        [SerializeField] private Color _wetSand = new Color(0.776f, 0.616f, 0.416f, 1f);  // #C69D6A
        [SerializeField] private Color _seabedSand = new Color(0.60f, 0.56f, 0.44f, 1f);
        [SerializeField] private Color _trenchTint = new Color(0.60f, 0.44f, 0.28f, 1f);
        [SerializeField] private Color _floodPreview = new Color(0.45f, 0.78f, 0.86f, 1f);
        [SerializeField] private Color _floodPreviewEdge = Color.white;
        [SerializeField] private Color _weakSpot = new Color(0.91f, 0.28f, 0.23f, 1f);

        private static readonly int SandDetailId = Shader.PropertyToID("_SandDetail");
        private static readonly int ShoreSlopeId = Shader.PropertyToID("_BttShoreSlope");

        private const int VertsPerCell = 20;
        private const int TrisPerCell = 30; // 5 quads * 2 tris * 3 indices
        private const float ApronSide = 18f;
        private const float ApronSea = 12f;
        private const float ApronBack = 16f;

        private BeachGrid _grid;
        private Mesh _mesh;
        private MeshCollider _collider;
        private Vector3[] _vertices;
        private Vector3[] _normals;
        private Color32[] _colors;
        private int[] _triangles;
        private bool _initialized;

        // Per-corner averages (Width+1 x Height+1) keep wetness and previews smooth between cells
        private float[] _cornerWet;
        private float[] _cornerFlood;
        private float[] _cornerEdge;
        private float[] _cornerActive;
        private float[] _floorY;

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

            var groundProps = new MaterialPropertyBlock();
            groundProps.SetFloat(SandDetailId, 1f);
            mr.SetPropertyBlock(groundProps);
            Shader.SetGlobalFloat(ShoreSlopeId, _grid.SlopeCmPerRow * _grid.CmToWorldY);

            int count = _grid.CellCount;
            _vertices = new Vector3[count * VertsPerCell];
            _normals = new Vector3[count * VertsPerCell];
            _colors = new Color32[count * VertsPerCell];
            _triangles = new int[count * TrisPerCell];

            int corners = (_grid.Width + 1) * (_grid.Height + 1);
            _cornerWet = new float[corners];
            _cornerFlood = new float[corners];
            _cornerEdge = new float[corners];
            _cornerActive = new float[corners];
            _floorY = new float[count];

            BuildStaticTopology();

            _mesh = new Mesh
            {
                name = "BeachTerrainMesh"
            };
            _mesh.MarkDynamic();
            RebuildMesh(true);
            mf.sharedMesh = _mesh;
            BuildApron(mr.sharedMaterial, groundProps);
            _initialized = true;
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat(ShoreSlopeId, 0f);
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
            if (_grid == null || _mesh == null) return;

            float cmToY = _grid.CmToWorldY;
            float halfRise = _grid.SlopeCmPerRow * cmToY * 0.5f;
            int w = _grid.Width;
            int h = _grid.Height;

            for (int i = 0; i < _grid.CellCount; i++)
            {
                ref Cell c = ref _grid.Cells[i];
                _floorY[i] = (c.CellFloorCm + (c.HasRuins && !c.IsStandingStructure ? c.RuinsHeightCm : 0f)) * cmToY;
            }
            ComputeCorners(w, h);

            // Dug walls are damp and darken toward the bottom
            Color wall = Color.Lerp(_wetSand, _trenchTint, 0.35f);
            Color32 wallTop = wall;
            Color32 wallLow = new Color(wall.r * 0.70f, wall.g * 0.66f, wall.b * 0.62f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = _grid.Index(x, y);
                    ref Cell cell = ref _grid.Cells[idx];

                    float sY = _floorY[idx] - halfRise;
                    float nY = _floorY[idx] + halfRise;
                    float x0 = x;
                    float x1 = x + 1f;
                    float z0 = y;
                    float z1 = y + 1f;

                    // Bottom of each side = the neighbour's matching edge, so equal ground gives a zero-height side
                    float southY = y > 0 ? Mathf.Min(sY, _floorY[idx - w] + halfRise) : sY;
                    float northY = y < h - 1 ? Mathf.Min(nY, _floorY[idx + w] - halfRise) : nY;
                    float westDrop = x > 0 ? Mathf.Min(0f, _floorY[idx - 1] - _floorY[idx]) : 0f;
                    float eastDrop = x < w - 1 ? Mathf.Min(0f, _floorY[idx + 1] - _floorY[idx]) : 0f;

                    int vb = idx * VertsPerCell;

                    // Top quad (0,1,2,3 = SW, SE, NW, NE)
                    _vertices[vb + 0] = new Vector3(x0, sY, z0);
                    _vertices[vb + 1] = new Vector3(x1, sY, z0);
                    _vertices[vb + 2] = new Vector3(x0, nY, z1);
                    _vertices[vb + 3] = new Vector3(x1, nY, z1);

                    // South face (-Z)
                    _vertices[vb + 4] = new Vector3(x0, southY, z0);
                    _vertices[vb + 5] = new Vector3(x1, southY, z0);
                    _vertices[vb + 6] = new Vector3(x0, sY, z0);
                    _vertices[vb + 7] = new Vector3(x1, sY, z0);

                    // North face (+Z)
                    _vertices[vb + 8] = new Vector3(x1, northY, z1);
                    _vertices[vb + 9] = new Vector3(x0, northY, z1);
                    _vertices[vb + 10] = new Vector3(x1, nY, z1);
                    _vertices[vb + 11] = new Vector3(x0, nY, z1);

                    // West face (-X)
                    _vertices[vb + 12] = new Vector3(x0, nY + westDrop, z1);
                    _vertices[vb + 13] = new Vector3(x0, sY + westDrop, z0);
                    _vertices[vb + 14] = new Vector3(x0, nY, z1);
                    _vertices[vb + 15] = new Vector3(x0, sY, z0);

                    // East face (+X)
                    _vertices[vb + 16] = new Vector3(x1, sY + eastDrop, z0);
                    _vertices[vb + 17] = new Vector3(x1, nY + eastDrop, z1);
                    _vertices[vb + 18] = new Vector3(x1, sY, z0);
                    _vertices[vb + 19] = new Vector3(x1, nY, z1);

                    int corner = y * (w + 1) + x;
                    _colors[vb + 0] = CornerColor(ref cell, corner);
                    _colors[vb + 1] = CornerColor(ref cell, corner + 1);
                    _colors[vb + 2] = CornerColor(ref cell, corner + w + 1);
                    _colors[vb + 3] = CornerColor(ref cell, corner + w + 2);

                    for (int q = 1; q < 5; q++)
                    {
                        int qv = vb + q * 4;
                        _colors[qv + 0] = wallLow;
                        _colors[qv + 1] = wallLow;
                        _colors[qv + 2] = wallTop;
                        _colors[qv + 3] = wallTop;
                    }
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

        private void ComputeCorners(int w, int h)
        {
            for (int cy = 0; cy <= h; cy++)
            {
                for (int cx = 0; cx <= w; cx++)
                {
                    float wet = 0f, flood = 0f, edge = 0f, active = 0f;
                    int n = 0;
                    for (int dy = -1; dy <= 0; dy++)
                    {
                        for (int dx = -1; dx <= 0; dx++)
                        {
                            int x = cx + dx;
                            int y = cy + dy;
                            if (!_grid.InBounds(x, y)) continue;
                            ref Cell c = ref _grid.Cells[_grid.Index(x, y)];
                            wet += Mathf.Clamp01(c.Wetness);
                            if (c.PreviewFlooded) flood += 1f;
                            if (c.PreviewEdge) edge += 1f;
                            if (_grid.IsActiveCell(x, y)) active += 1f;
                            n++;
                        }
                    }
                    int i = cy * (w + 1) + cx;
                    float inv = 1f / n;
                    _cornerWet[i] = cy == 0 ? 1f : wet * inv;
                    _cornerFlood[i] = flood * inv;
                    _cornerEdge[i] = edge * inv;
                    _cornerActive[i] = active * inv;
                }
            }
        }

        private Color32 CornerColor(ref Cell cell, int corner)
        {
            Color c = Color.Lerp(_drySand, _wetSand, _cornerWet[corner]);
            if (cell.IsTrenchOrDrain) c = Color.Lerp(c, _trenchTint, 0.75f);

            // The forecast is a soft sheet of water with a white rim; weak spots stay hard-edged so they pop
            c = Color.Lerp(c, _floodPreview, _cornerFlood[corner] * 0.62f);
            c = Color.Lerp(c, _floodPreviewEdge, _cornerEdge[corner] * 0.85f);
            if (cell.PreviewWeakSpot) c = Color.Lerp(c, _weakSpot, 0.88f);

            c.a = _cornerActive[corner];
            return c;
        }

        /// <summary>
        /// Static sand around the grid: runs down under the sea in front and out past the screen edges.
        /// </summary>
        private void BuildApron(Material mat, MaterialPropertyBlock props)
        {
            float w = _grid.Width;
            float h = _grid.Height;
            float[] xs = { -ApronSide, 0f, w, w + ApronSide };
            float[] zs = { -ApronSea, -3f, 0f, 1f, h, h + ApronBack };
            float rise = _grid.SlopeCmPerRow * _grid.CmToWorldY;

            var verts = new Vector3[xs.Length * zs.Length];
            var normals = new Vector3[verts.Length];
            var colors = new Color32[verts.Length];
            for (int j = 0; j < zs.Length; j++)
            {
                Color c = j == 0 ? _seabedSand
                    : j == 1 ? Color.Lerp(_wetSand, _seabedSand, 0.5f)
                    : j == 2 ? _wetSand
                    : j == 3 ? Color.Lerp(_drySand, _wetSand, 0.32f)
                    : _drySand;
                c.a = 0f;
                for (int i = 0; i < xs.Length; i++)
                {
                    int v = j * xs.Length + i;
                    verts[v] = new Vector3(xs[i], rise * (zs[j] - 0.5f), zs[j]);
                    normals[v] = Vector3.up;
                    colors[v] = c;
                }
            }

            var tris = new List<int>();
            for (int j = 0; j < zs.Length - 1; j++)
            {
                for (int i = 0; i < xs.Length - 1; i++)
                {
                    bool insideGrid = i == 1 && (j == 2 || j == 3);
                    if (insideGrid) continue;
                    int v = j * xs.Length + i;
                    tris.Add(v); tris.Add(v + xs.Length); tris.Add(v + 1);
                    tris.Add(v + xs.Length); tris.Add(v + xs.Length + 1); tris.Add(v + 1);
                }
            }

            var mesh = new Mesh { name = "BeachApronMesh" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.colors32 = colors;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject("BeachApron", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.SetPropertyBlock(props);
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
