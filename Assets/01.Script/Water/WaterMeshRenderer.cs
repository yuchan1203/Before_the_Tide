using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Water
{
    public class WaterMeshRenderer : MonoBehaviour
    {
        private const float WetThresholdCm = 0.15f;
        private const float FullDepthCm = 45f;
        private const float SurfaceLift = 0.03f;
        private const float SeaJoinZ = -2.2f;
        private const float CrestReach = 16f;     // how far the crest runs past the playable width
        private const float SeaPullBack = 0.11f;  // the sea visibly draws back before a wave

        private static readonly int ShoreSlopeId = Shader.PropertyToID("_ShoreSlope");

        private BeachGrid _grid;
        private TideClock _clock;
        private WaveDirector _waveDirector;
        private Transform _oceanTransform;
        private MeshFilter _landFilter;
        private Mesh _landMesh;

        private Vector3[] _landVerts;
        private Color32[] _landColors;
        private Vector2[] _landUvs;
        private float[] _cornerSurf;
        private float[] _cornerDepth;
        private float[] _cornerRim;
        private int[] _landTris;

        // 3D curling wave crest wall
        private GameObject _waveWallGo;
        private Mesh _waveWallMesh;
        private Vector3[] _wallVerts;
        private Color32[] _wallColors;
        private Vector2[] _wallUvs;
        private int[] _wallTris;
        private const int WallSegX = 72;
        private const int WallRings = 7;

        // Crest profile from back tail -> lip -> curling foam front
        private static readonly float[] ProfZ = { -2.6f, -1.5f, -0.55f, 0.05f, 0.40f, 0.50f, 0.22f };
        private static readonly float[] ProfY = { 0.00f, 0.40f, 0.86f, 1.04f, 0.95f, 0.52f, 0.00f };
        private static readonly float[] ProfFoam = { 0.00f, 0.10f, 0.38f, 0.70f, 0.90f, 0.72f, 0.84f };
        private static readonly float[] ProfDepth = { 0.55f, 0.75f, 0.85f, 0.35f, 0.25f, 0.95f, 1.00f };

        private bool _initialized;
        private float _seaOffset;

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
                    var props = new MaterialPropertyBlock();
                    props.SetFloat(ShoreSlopeId, _grid.SlopeCmPerRow * _grid.CmToWorldY);
                    omr.SetPropertyBlock(props);
                }
            }

            int count = _grid.CellCount;
            // One quad per cell plus a strip that joins the first row to the sea
            int quads = count + _grid.Width;
            _landVerts = new Vector3[quads * 4];
            _landColors = new Color32[quads * 4];
            _landUvs = new Vector2[quads * 4];
            _landTris = new int[quads * 6];
            int corners = (_grid.Width + 1) * (_grid.Height + 1);
            _cornerSurf = new float[corners];
            _cornerDepth = new float[corners];
            _cornerRim = new float[corners];

            for (int i = 0; i < quads; i++)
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
            _wallUvs = new Vector2[vx * WallRings];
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
            UpdateWaveCrestWallGeometry(0f, 1f, 0f, false);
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
                _seaOffset = Mathf.Lerp(_seaOffset, TargetSeaOffset(), 1f - Mathf.Exp(-1.8f * Time.deltaTime));
                pos.y = _clock.SeaLevelCm * _grid.CmToWorldY + surgeLift + _seaOffset;
                _oceanTransform.position = pos;
            }

            UpdateLandWaterMesh();
            UpdateWaveCrestWall();
        }

        private float TargetSeaOffset()
        {
            if (_waveDirector == null) return 0f;
            if (_waveDirector.Phase == WavePhase.Preview) return -SeaPullBack;
            return _waveDirector.Phase == WavePhase.Surge ? SeaPullBack * 0.7f : 0f;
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
            float baseHeight = Mathf.Clamp(spec.HeightCm * 0.022f, 0.42f, 2.5f);
            bool isBoss = spec.IsBossWave || spec.IsGreatTide;

            if (phase == WavePhase.Preview)
            {
                float p = _waveDirector.PreviewProgress01;
                float h = baseHeight * Mathf.Lerp(0.10f, 0.90f, p);
                float z = Mathf.Lerp(-9.0f, -2.2f, p * p);
                float alpha = Mathf.SmoothStep(0f, 0.94f, p * 2f);
                UpdateWaveCrestWallGeometry(z, h, alpha, isBoss);
            }
            else
            {
                float p = _waveDirector.SurgeProgress01;
                float targetZ = Mathf.Max(1.2f, _waveDirector.MaxFloodedRow + 0.65f);
                float z = Mathf.Lerp(-2.2f, targetZ, Mathf.SmoothStep(0f, 1f, p));
                float h = baseHeight * (p < 0.72f ? Mathf.Lerp(0.9f, 1.15f, p / 0.72f) : Mathf.Lerp(1.15f, 0.25f, (p - 0.72f) / 0.28f));
                float alpha = p < 0.75f ? 0.94f : Mathf.Lerp(0.94f, 0f, (p - 0.75f) / 0.25f);
                UpdateWaveCrestWallGeometry(z, h, alpha, isBoss);
            }
        }

        private void UpdateWaveCrestWallGeometry(float zFront, float height, float alpha, bool bossTint)
        {
            float cmToY = _grid.CmToWorldY;
            float slope = _grid.SlopeCmPerRow * cmToY;
            float seaY = _clock.SeaLevelCm * cmToY + _seaOffset - 0.02f;
            float now = Time.time;
            float onLand = Mathf.Clamp01((zFront + 2.2f) / 2.5f);
            float left = _grid.ActiveMinX;
            float right = _grid.ActiveMaxX + 1f;
            float zScale = Mathf.Lerp(0.7f, 1.25f, Mathf.Clamp01(height * 0.5f));
            Color tint = bossTint ? new Color(0.72f, 0.74f, 0.92f, alpha) : new Color(1f, 1f, 1f, alpha);

            int vx = WallSegX + 1;
            for (int x = 0; x < vx; x++)
            {
                float px = Mathf.Lerp(left - CrestReach, right + CrestReach, (float)x / WallSegX);
                // 1 in front of the beach, fading to 0 at both ends so the crest never looks cut off
                float outside = Mathf.Max(0f, Mathf.Max(left - px, px - right));
                // Once the crest climbs the sand it only exists in front of the playable beach
                float fade = Mathf.Lerp(CrestReach, 1.6f, onLand);
                float reach = 1f - Mathf.SmoothStep(0f, 1f, outside / fade);
                float zHere = zFront - outside * 0.55f * onLand;

                float ripple = Mathf.Sin(px * 0.85f + now * 2.6f) * 0.16f + Mathf.Cos(px * 0.42f - now * 1.7f) * 0.12f;
                float localH = Mathf.Max(0f, height * reach * (0.92f + ripple * 0.45f));
                float baseY = Mathf.Max(seaY, slope * (zHere - 0.5f));

                for (int r = 0; r < WallRings; r++)
                {
                    int i = r * vx + x;
                    _wallVerts[i] = new Vector3(px, baseY + ProfY[r] * localH, zHere + ProfZ[r] * zScale + ripple * 0.7f);
                    Color c = tint;
                    c.a *= Mathf.Clamp01(reach * 1.6f) * (r == 0 ? 0f : 1f);
                    _wallColors[i] = c;
                    _wallUvs[i] = new Vector2(ProfFoam[r], ProfDepth[r]);
                }
            }

            _waveWallMesh.SetVertices(_wallVerts);
            _waveWallMesh.SetColors(_wallColors);
            _waveWallMesh.SetUVs(0, _wallUvs);
            _waveWallMesh.RecalculateBounds();
        }

        /// <summary>
        /// Flood water is one sheet: neighbouring wet cells share corner height and depth, and only corners
        /// touching dry ground carry the foam rim (uv.x = 1).
        /// </summary>
        private void UpdateLandWaterMesh()
        {
            int w = _grid.Width;
            int h = _grid.Height;
            float cmToY = _grid.CmToWorldY;
            ComputeWaterCorners(w, h, cmToY);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = _grid.Index(x, y);
                    int vb = idx * 4;
                    if (_grid.Cells[idx].DisplayWaterDepthCm <= WetThresholdCm)
                    {
                        HideQuad(vb, x, y);
                        continue;
                    }

                    int c = y * (w + 1) + x;
                    SetWaterVertex(vb + 0, x, y, c);
                    SetWaterVertex(vb + 1, x + 1f, y, c + 1);
                    SetWaterVertex(vb + 2, x, y + 1f, c + w + 1);
                    SetWaterVertex(vb + 3, x + 1f, y + 1f, c + w + 2);
                }
            }

            float seaY = _clock.SeaLevelCm * cmToY + _seaOffset;
            for (int x = 0; x < w; x++)
            {
                int vb = (_grid.CellCount + x) * 4;
                bool wet = _grid.Cells[x].DisplayWaterDepthCm > WetThresholdCm;
                if (!wet || Mathf.Min(_cornerSurf[x], _cornerSurf[x + 1]) <= seaY)
                {
                    HideQuad(vb, x, 0);
                    continue;
                }

                SetWaterVertex(vb + 2, x, 0f, x);
                SetWaterVertex(vb + 3, x + 1f, 0f, x + 1);
                for (int k = 0; k < 2; k++)
                {
                    _landVerts[vb + k] = new Vector3(x + k, seaY + 0.01f, SeaJoinZ);
                    _landUvs[vb + k] = new Vector2(_landUvs[vb + 2 + k].x, 0.30f);
                    _landColors[vb + k] = new Color32(255, 255, 255, 0);
                }
            }

            _landMesh.SetVertices(_landVerts);
            _landMesh.SetColors(_landColors);
            _landMesh.SetUVs(0, _landUvs);
            _landMesh.RecalculateBounds();
        }

        private void ComputeWaterCorners(int w, int h, float cmToY)
        {
            for (int cy = 0; cy <= h; cy++)
            {
                for (int cx = 0; cx <= w; cx++)
                {
                    int wet = 0;
                    int dry = 0;
                    float surf = 0f;
                    float depth = 0f;
                    for (int dy = -1; dy <= 0; dy++)
                    {
                        for (int dx = -1; dx <= 0; dx++)
                        {
                            int x = cx + dx;
                            int y = cy + dy;
                            if (!_grid.InBounds(x, y)) continue;
                            ref Cell cell = ref _grid.Cells[_grid.Index(x, y)];
                            float d = cell.DisplayWaterDepthCm;
                            if (d <= WetThresholdCm)
                            {
                                dry++;
                                continue;
                            }
                            wet++;
                            surf += cell.CellFloorCm + d;
                            depth += d;
                        }
                    }

                    int i = cy * (w + 1) + cx;
                    _cornerRim[i] = dry > 0 ? 1f : 0f;
                    _cornerSurf[i] = wet > 0 ? (surf / wet) * cmToY + SurfaceLift : 0f;
                    _cornerDepth[i] = wet > 0 ? Mathf.Clamp01(depth / wet / FullDepthCm) : 0f;
                }
            }
        }

        private void SetWaterVertex(int v, float x, float z, int corner)
        {
            float d = _cornerDepth[corner];
            _landVerts[v] = new Vector3(x, _cornerSurf[corner], z);
            _landUvs[v] = new Vector2(_cornerRim[corner], 0.12f + d * 0.88f);
            _landColors[v] = new Color32(255, 255, 255, (byte)Mathf.Lerp(150f, 238f, d * 1.6f));
        }

        private void HideQuad(int vb, int x, int y)
        {
            var hidden = new Vector3(x, -5f, y);
            for (int k = 0; k < 4; k++)
            {
                _landVerts[vb + k] = hidden;
                _landColors[vb + k] = default;
            }
        }
    }
}
