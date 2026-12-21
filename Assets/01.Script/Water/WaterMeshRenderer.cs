using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Water
{
    public class WaterMeshRenderer : MonoBehaviour
    {
        [SerializeField] private Color _shallowColor = new Color(0.498f, 0.839f, 0.816f, 0.78f); // #7FD6D0
        [SerializeField] private Color _deepColor = new Color(0.184f, 0.561f, 0.659f, 0.92f);    // #2F8FA8
        [SerializeField] private Color _foamColor = new Color(1f, 1f, 1f, 0.85f);

        private BeachGrid _grid;
        private TideClock _clock;
        private Transform _oceanTransform;
        private MeshFilter _landFilter;
        private Mesh _landMesh;

        private Vector3[] _landVerts;
        private Color32[] _landColors;
        private int[] _landTris;
        private bool _initialized;

        public void Initialize(BeachGrid grid, TideClock clock, Transform oceanTransform, MeshFilter landFilter, Material oceanMat, Material landMat)
        {
            _grid = grid;
            _clock = clock;
            _oceanTransform = oceanTransform;
            _landFilter = landFilter;

            if (_oceanTransform != null)
            {
                var omf = _oceanTransform.GetComponent<MeshFilter>();
                var omr = _oceanTransform.GetComponent<MeshRenderer>();
                if (omf != null && omf.sharedMesh == null)
                {
                    omf.sharedMesh = BuildOceanPlaneMesh(64, 24, 90f, 32f);
                }
                if (omr != null && oceanMat != null)
                {
                    omr.sharedMaterial = oceanMat;
                }
            }

            int count = _grid.CellCount;
            _landVerts = new Vector3[count * 4];
            _landColors = new Color32[count * 4];
            _landTris = new int[count * 6];

            for (int i = 0; i < count; i++)
            {
                int vb = i * 4;
                int tb = i * 6;
                _landTris[tb + 0] = vb + 0;
                _landTris[tb + 1] = vb + 2;
                _landTris[tb + 2] = vb + 1;
                _landTris[tb + 3] = vb + 2;
                _landTris[tb + 4] = vb + 3;
                _landTris[tb + 5] = vb + 1;
            }

            _landMesh = new Mesh { name = "LandWaterMesh" };
            _landMesh.MarkDynamic();
            UpdateLandWaterMesh();
            _landMesh.SetTriangles(_landTris, 0, true);

            if (_landFilter != null)
            {
                _landFilter.sharedMesh = _landMesh;
                var lmr = _landFilter.GetComponent<MeshRenderer>();
                if (lmr != null && landMat != null)
                    lmr.sharedMaterial = landMat;
            }

            _initialized = true;
        }

        private static Mesh BuildOceanPlaneMesh(int segX, int segZ, float width, float depth)
        {
            var mesh = new Mesh { name = "OceanPlaneMesh" };
            int vx = segX + 1;
            int vz = segZ + 1;
            var verts = new Vector3[vx * vz];
            var uvs = new Vector2[vx * vz];
            var tris = new int[segX * segZ * 6];

            for (int z = 0; z < vz; z++)
            {
                float fz = (float)z / segZ;
                float pz = Mathf.Lerp(-depth + 8f, 8f, fz);
                for (int x = 0; x < vx; x++)
                {
                    float fx = (float)x / segX;
                    float px = Mathf.Lerp(-width * 0.5f + 20f, width * 0.5f + 20f, fx);
                    int i = z * vx + x;
                    verts[i] = new Vector3(px, 0f, pz);
                    uvs[i] = new Vector2(fx, fz);
                }
            }

            int ti = 0;
            for (int z = 0; z < segZ; z++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i = z * vx + x;
                    tris[ti++] = i;
                    tris[ti++] = i + vx;
                    tris[ti++] = i + 1;
                    tris[ti++] = i + vx;
                    tris[ti++] = i + vx + 1;
                    tris[ti++] = i + 1;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void LateUpdate()
        {
            if (!_initialized || _grid == null || _clock == null) return;

            if (_oceanTransform != null)
            {
                float surgeLift = Mathf.Sin(Time.time * 1.4f) * 0.02f;
                Vector3 pos = _oceanTransform.position;
                pos.y = _clock.SeaLevelCm * _grid.CmToWorldY + surgeLift;
                _oceanTransform.position = pos;
            }

            UpdateLandWaterMesh();
        }

        private void UpdateLandWaterMesh()
        {
            float cmToY = _grid.CmToWorldY;
            int w = _grid.Width;
            int h = _grid.Height;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = _grid.Index(x, y);
                    ref Cell cell = ref _grid.Cells[idx];
                    int vb = idx * 4;
                    float depth = cell.DisplayWaterDepthCm;

                    if (depth <= 0.15f)
                    {
                        float hiddenY = -5f;
                        _landVerts[vb + 0] = new Vector3(x, hiddenY, y);
                        _landVerts[vb + 1] = new Vector3(x + 1f, hiddenY, y);
                        _landVerts[vb + 2] = new Vector3(x, hiddenY, y + 1f);
                        _landVerts[vb + 3] = new Vector3(x + 1f, hiddenY, y + 1f);
                        Color32 clear = new Color32(127, 214, 208, 0);
                        _landColors[vb + 0] = clear;
                        _landColors[vb + 1] = clear;
                        _landColors[vb + 2] = clear;
                        _landColors[vb + 3] = clear;
                        continue;
                    }

                    float surfY = (cell.CellFloorCm + depth) * cmToY + 0.03f;
                    _landVerts[vb + 0] = new Vector3(x, surfY, y);
                    _landVerts[vb + 1] = new Vector3(x + 1f, surfY, y);
                    _landVerts[vb + 2] = new Vector3(x, surfY, y + 1f);
                    _landVerts[vb + 3] = new Vector3(x + 1f, surfY, y + 1f);

                    float t = Mathf.Clamp01(depth / 35f);
                    Color baseCol = Color.Lerp(_shallowColor, _deepColor, t);
                    baseCol.a = Mathf.Clamp(0.45f + t * 0.45f, 0.45f, 0.90f);

                    bool isNorthEdge = y < h - 1 && _grid.Cells[_grid.Index(x, y + 1)].DisplayWaterDepthCm <= 0.15f;
                    bool isSouthEdge = y > 0 && _grid.Cells[_grid.Index(x, y - 1)].DisplayWaterDepthCm <= 0.15f;
                    bool isEastEdge = x < w - 1 && _grid.Cells[_grid.Index(x + 1, y)].DisplayWaterDepthCm <= 0.15f;
                    bool isWestEdge = x > 0 && _grid.Cells[_grid.Index(x - 1, y)].DisplayWaterDepthCm <= 0.15f;

                    _landColors[vb + 0] = (isSouthEdge || isWestEdge) ? _foamColor : baseCol;
                    _landColors[vb + 1] = (isSouthEdge || isEastEdge) ? _foamColor : baseCol;
                    _landColors[vb + 2] = (isNorthEdge || isWestEdge) ? _foamColor : baseCol;
                    _landColors[vb + 3] = (isNorthEdge || isEastEdge) ? _foamColor : baseCol;
                }
            }

            _landMesh.SetVertices(_landVerts);
            _landMesh.SetColors(_landColors);
            _landMesh.RecalculateBounds();
        }
    }
}
