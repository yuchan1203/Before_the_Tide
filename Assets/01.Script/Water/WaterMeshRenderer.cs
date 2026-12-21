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
        private WaveDirector _waveDirector;
        private Transform _oceanTransform;
        private MeshFilter _landFilter;
        private Mesh _landMesh;

        private Vector3[] _landVerts;
        private Color32[] _landColors;
        private int[] _landTris;

        // 3D curling wave crest wall
        private GameObject _waveWallGo;
        private Mesh _waveWallMesh;
        private Vector3[] _wallVerts;
        private Color32[] _wallColors;
        private int[] _wallTris;
        private const int WallSegX = 48;
        private const int WallRings = 7;

        private bool _initialized;

        public void SetWaveDirector(WaveDirector wd)
        {
            _waveDirector = wd;
        }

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

            BuildWaveCrestWall(landMat);
            _initialized = true;
        }

        private void BuildWaveCrestWall(Material landMat)
        {
            if (_waveWallGo != null) Destroy(_waveWallGo);
            _waveWallGo = new GameObject("WaveCrestWall", typeof(MeshFilter), typeof(MeshRenderer));
            _waveWallGo.transform.SetParent(transform, false);
            var mr = _waveWallGo.GetComponent<MeshRenderer>();
            if (landMat != null) mr.sharedMaterial = landMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            int vx = WallSegX + 1;
            _wallVerts = new Vector3[vx * WallRings];
            _wallColors = new Color32[vx * WallRings];
            _wallTris = new int[WallSegX * (WallRings - 1) * 6];

            int ti = 0;
            for (int r = 0; r < WallRings - 1; r++)
            {
                for (int x = 0; x < WallSegX; x++)
                {
                    int i0 = r * vx + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + vx;
                    int i3 = i2 + 1;
                    _wallTris[ti++] = i0;
                    _wallTris[ti++] = i2;
                    _wallTris[ti++] = i1;
                    _wallTris[ti++] = i2;
                    _wallTris[ti++] = i3;
                    _wallTris[ti++] = i1;
                }
            }

            _waveWallMesh = new Mesh { name = "WaveCrestWallMesh" };
            _waveWallMesh.MarkDynamic();
            UpdateWaveCrestWallGeometry(16f, 24f, 0f, 1f, 0f, false);
            _waveWallMesh.SetTriangles(_wallTris, 0, true);
            _waveWallGo.GetComponent<MeshFilter>().sharedMesh = _waveWallMesh;
            _waveWallGo.SetActive(false);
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
            UpdateWaveCrestWall();
        }

        private void UpdateWaveCrestWall()
        {
            if (_waveWallGo == null || _waveDirector == null) return;
            var phase = _waveDirector.Phase;
            if (phase == WavePhase.Idle)
            {
                if (_waveWallGo.activeSelf) _waveWallGo.SetActive(false);
                return;
            }

            if (!_waveWallGo.activeSelf) _waveWallGo.SetActive(true);

            var spec = _waveDirector.CurrentWave;
            float minX = _grid.ActiveMinX - 1.5f;
            float maxX = _grid.ActiveMaxX + 2.5f;
            float baseHeight = Mathf.Clamp(spec.HeightCm * 0.022f, 0.42f, 2.5f);
            bool isBoss = spec.IsBossWave || spec.IsGreatTide;

            if (phase == WavePhase.Preview)
            {
                float p = _waveDirector.PreviewProgress01;
                float h = baseHeight * Mathf.Lerp(0.18f, 0.85f, p);
                float z = Mathf.Lerp(-2.6f, -1.6f, p);
                float alpha = Mathf.Lerp(0.25f, 0.82f, p);
                UpdateWaveCrestWallGeometry(minX, maxX, z, h, alpha, isBoss);
            }
            else
            {
                float p = _waveDirector.SurgeProgress01;
                float targetZ = Mathf.Max(1.2f, _waveDirector.MaxFloodedRow + 0.65f);
                float z = Mathf.Lerp(-1.6f, targetZ, Mathf.SmoothStep(0f, 1f, p));
                float h = baseHeight * (p < 0.72f ? Mathf.Lerp(0.9f, 1.15f, p / 0.72f) : Mathf.Lerp(1.15f, 0.25f, (p - 0.72f) / 0.28f));
                float alpha = p < 0.75f ? 0.92f : Mathf.Lerp(0.92f, 0f, (p - 0.75f) / 0.25f);
                UpdateWaveCrestWallGeometry(minX, maxX, z, h, alpha, isBoss);
            }
        }

        private void UpdateWaveCrestWallGeometry(float minX, float maxX, float zFront, float height, float alpha, bool bossTint)
        {
            float baseY = _clock != null ? _clock.SeaLevelCm * _grid.CmToWorldY - 0.12f : -0.2f;
            float slope = _grid != null ? _grid.SlopeCmPerRow * _grid.CmToWorldY : 0.1f;
            float zGroundY = Mathf.Max(baseY, zFront * slope - 0.05f);
            float now = Time.time;

            // Profile curving from back tail -> crest lip -> curling foam front
            float[] profZ = { -1.9f, -1.15f, -0.45f, 0.05f, 0.34f, 0.42f, 0.18f };
            float[] profY = { 0.02f, 0.42f, 0.86f, 1.04f, 0.96f, 0.56f, 0.06f };
            float[] foamMix = { 0.05f, 0.14f, 0.42f, 0.92f, 1.0f, 0.82f, 0.28f };

            Color bodyCol = bossTint ? new Color(0.14f, 0.36f, 0.54f, alpha) : new Color(0.18f, 0.62f, 0.76f, alpha);
            Color foamCol = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha * 1.1f));

            int vx = WallSegX + 1;
            for (int x = 0; x < vx; x++)
            {
                float fx = (float)x / WallSegX;
                float px = Mathf.Lerp(minX, maxX, fx);
                float ripple = Mathf.Sin(fx * 18f + now * 5.2f) * 0.16f + Mathf.Cos(fx * 9f - now * 3.1f) * 0.09f;
                float edgeFade = Mathf.Sin(fx * Mathf.PI);
                float localH = height * (0.68f + 0.32f * edgeFade) + ripple * 0.22f;

                for (int r = 0; r < WallRings; r++)
                {
                    int i = r * vx + x;
                    float z = zFront + profZ[r] * Mathf.Lerp(0.7f, 1.25f, Mathf.Clamp01(height * 0.5f)) + ripple * 0.35f;
                    float y = zGroundY + profY[r] * localH;
                    _wallVerts[i] = new Vector3(px, y, z);

                    Color c = Color.Lerp(bodyCol, foamCol, foamMix[r]);
                    c.a = Mathf.Clamp01(c.a * (0.35f + 0.65f * edgeFade));
                    _wallColors[i] = c;
                }
            }

            _waveWallMesh.SetVertices(_wallVerts);
            _waveWallMesh.SetColors(_wallColors);
            _waveWallMesh.RecalculateNormals();
            _waveWallMesh.RecalculateBounds();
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
