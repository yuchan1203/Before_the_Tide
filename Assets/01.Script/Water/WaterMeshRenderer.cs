using BeforeTheTide.Data;
using BeforeTheTide.Defense;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Water
{
    /// <summary>
    /// Sea, wave crest and the sheet of water behind it, all posed from TideDefense.
    /// The crest rolls in, leans on the wall for the whole surge, and runs up to the castle only on a breach.
    /// </summary>
    public class WaterMeshRenderer : MonoBehaviour
    {
        private const float SeaJoinZ = -2.2f;
        private const float CrestReach = 16f;     // how far the crest runs past the playable width
        private const float SeaPullBack = 0.11f;  // the sea visibly draws back before a wave
        private const float ArriveAt = 0.22f;     // share of the surge spent rolling in
        private const int WallSegX = 72;
        private const int WallRings = 7;
        private const int SheetCols = 48;
        private const int SheetRows = 8;

        private static readonly int ShoreSlopeId = Shader.PropertyToID("_ShoreSlope");

        private BeachGrid _grid;
        private TideDefense _defense;
        private BalanceData _balance;
        private Core.GameState _state;
        private Transform _oceanTransform;

        private Mesh _sheetMesh;
        private Vector3[] _sheetVerts;
        private Color32[] _sheetColors;
        private Vector2[] _sheetUvs;

        private GameObject _waveWallGo;
        private Mesh _waveWallMesh;
        private Vector3[] _wallVerts;
        private Color32[] _wallColors;
        private Vector2[] _wallUvs;
        private int[] _wallTris;

        // Crest profile from back tail -> lip -> curling foam front
        private static readonly float[] ProfZ = { -2.6f, -1.5f, -0.55f, 0.05f, 0.40f, 0.50f, 0.22f };
        private static readonly float[] ProfY = { 0.00f, 0.40f, 0.86f, 1.04f, 0.95f, 0.52f, 0.00f };
        private static readonly float[] ProfFoam = { 0.00f, 0.10f, 0.38f, 0.70f, 0.90f, 0.72f, 0.84f };
        private static readonly float[] ProfDepth = { 0.55f, 0.75f, 0.85f, 0.35f, 0.25f, 0.95f, 1.00f };

        private bool _initialized;
        private float _seaOffset;
        private float _seaY;
        private float _sheetZ = SeaJoinZ;
        private float _sheetDepth;
        private float _crestAlpha;
        private float _crestZ;
        private float _crestHeight;

        public float SeaY => _seaY;

        /// <summary>World height of the wave this stage sends, later waves a little taller.</summary>
        public float WaveHeight
        {
            get
            {
                float step = (float)_defense.Wave / _defense.TotalWaves;
                return _balance.WaveHeightByStage[_state.Stage - 1] * Mathf.Lerp(0.72f, 1f, step);
            }
        }

        public void Initialize(BeachGrid grid, TideDefense defense, BalanceData balance, Core.GameState state, Transform oceanTransform, MeshFilter sheetFilter, Material oceanMat, Material landMat)
        {
            _grid = grid;
            _defense = defense;
            _balance = balance;
            _state = state;
            _oceanTransform = oceanTransform;

            _oceanTransform.GetComponent<MeshFilter>().sharedMesh = BuildOceanPlaneMesh(64, 24, 110f, 40f);
            var omr = _oceanTransform.GetComponent<MeshRenderer>();
            if (oceanMat != null) omr.sharedMaterial = oceanMat;
            var props = new MaterialPropertyBlock();
            props.SetFloat(ShoreSlopeId, _grid.SlopeY);
            omr.SetPropertyBlock(props);

            BuildSheet(sheetFilter, landMat);
            BuildWaveCrestWall(landMat);
            _initialized = true;
        }

        private void BuildSheet(MeshFilter filter, Material mat)
        {
            int vx = SheetCols + 1;
            _sheetVerts = new Vector3[vx * (SheetRows + 1)];
            _sheetColors = new Color32[_sheetVerts.Length];
            _sheetUvs = new Vector2[_sheetVerts.Length];
            var tris = new int[SheetCols * SheetRows * 6];
            int ti = 0;
            for (int r = 0; r < SheetRows; r++)
            {
                for (int x = 0; x < SheetCols; x++)
                {
                    int i = r * vx + x;
                    tris[ti++] = i; tris[ti++] = i + vx; tris[ti++] = i + 1;
                    tris[ti++] = i + vx; tris[ti++] = i + vx + 1; tris[ti++] = i + 1;
                }
            }
            _sheetMesh = new Mesh { name = "FloodSheetMesh" };
            _sheetMesh.MarkDynamic();
            _sheetMesh.SetVertices(_sheetVerts);
            _sheetMesh.SetTriangles(tris, 0, false);
            filter.sharedMesh = _sheetMesh;
            var mr = filter.GetComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
            UpdateCrestGeometry(0f, 1f, 0f, false);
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
            if (!_initialized) return;
            float dt = Time.deltaTime;
            var phase = _defense.Phase;

            float tide = (_defense.Wave - 1 + (phase == TidePhase.Calm ? _defense.PhaseProgress : 1f)) / _defense.TotalWaves;
            float pull = phase == TidePhase.Warning ? -SeaPullBack : phase == TidePhase.Surge ? SeaPullBack * 0.7f : 0f;
            _seaOffset = Mathf.Lerp(_seaOffset, pull + Mathf.Lerp(_balance.LowTideCm, _balance.HighTideCm, tide) * _balance.CmToWorldY, 1f - Mathf.Exp(-1.8f * dt));
            _seaY = _seaOffset + Mathf.Sin(Time.time * 1.4f) * 0.02f;
            Vector3 pos = _oceanTransform.position;
            pos.y = _seaY;
            _oceanTransform.position = pos;

            PoseWave(phase, dt);
            _waveWallGo.SetActive(_crestAlpha > 0.01f);
            if (_crestAlpha > 0.01f) UpdateCrestGeometry(_crestZ, _crestHeight, _crestAlpha, _defense.IsFinalWave);
            UpdateSheet();

            // Wet sand follows the water in at once and dries slowly after it
            float reach = Mathf.Max(1f, _sheetZ);
            _grid.WetLineZ = reach > _grid.WetLineZ ? reach : Mathf.MoveTowards(_grid.WetLineZ, reach, dt * 0.45f);
        }

        private void PoseWave(TidePhase phase, float dt)
        {
            float full = WaveHeight;
            float p = _defense.PhaseProgress;
            float wallZ = _grid.WallZ - 0.55f;

            if (phase == TidePhase.Warning)
            {
                _crestZ = Mathf.Lerp(-8f - full * 1.6f, -2.6f, p * p);
                _crestHeight = full * Mathf.Lerp(0.15f, 0.85f, p);
                _crestAlpha = Mathf.SmoothStep(0f, 0.94f, p * 2f);
                return;
            }
            if (phase == TidePhase.Surge)
            {
                float arrive = Mathf.Clamp01(p / ArriveAt);
                _crestZ = Mathf.Lerp(-2.6f, wallZ, arrive * arrive * (3f - 2f * arrive)) + Mathf.Sin(Time.time * 5f) * 0.08f * arrive;
                _crestHeight = full * Mathf.Lerp(0.85f, 1.1f, p);
                _crestAlpha = 0.94f;
                _sheetZ = Mathf.Max(SeaJoinZ, _crestZ + 0.3f);
                _sheetDepth = full * 0.30f * arrive;
                return;
            }
            if (phase == TidePhase.Breach)
            {
                float run = 1f - Mathf.Pow(1f - Mathf.Clamp01(p / 0.55f), 2f);
                _crestZ = Mathf.Lerp(wallZ, _grid.CastleZ, run);
                _crestHeight = full * Mathf.Lerp(1f, 0.15f, p);
                _crestAlpha = 0.94f * (1f - Mathf.Clamp01((p - 0.5f) / 0.5f));
                _sheetZ = _crestZ + 0.8f;
                _sheetDepth = full * Mathf.Lerp(0.30f, 0.08f, p);
                return;
            }

            // Held or washed out: everything slides back into the sea
            float ease = 1f - Mathf.Exp(-2.6f * dt);
            _crestAlpha = Mathf.MoveTowards(_crestAlpha, 0f, dt * 1.6f);
            _crestHeight = Mathf.Lerp(_crestHeight, 0f, ease * 1.6f);
            _crestZ = Mathf.Lerp(_crestZ, SeaJoinZ - 1f, ease);
            _sheetZ = Mathf.Lerp(_sheetZ, SeaJoinZ, ease * 0.6f);
            _sheetDepth = Mathf.Lerp(_sheetDepth, 0f, ease);
        }

        private void UpdateSheet()
        {
            int vx = SheetCols + 1;
            float left = _grid.ActiveMinX - CrestReach;
            float right = _grid.ActiveMaxX + 1f + CrestReach;
            bool hidden = _sheetZ < SeaJoinZ + 0.15f;
            float now = Time.time;
            for (int x = 0; x < vx; x++)
            {
                float px = Mathf.Lerp(left, right, (float)x / SheetCols);
                float front = _sheetZ + Mathf.Sin(px * 0.9f + now * 1.3f) * 0.22f + Mathf.Sin(px * 0.37f - now * 0.8f) * 0.18f;
                for (int r = 0; r <= SheetRows; r++)
                {
                    int i = r * vx + x;
                    float t = (float)r / SheetRows;
                    float z = Mathf.Lerp(SeaJoinZ, Mathf.Max(SeaJoinZ, front), t);
                    float depth = _sheetDepth * (1f - t * t) + 0.04f;
                    _sheetVerts[i] = hidden ? new Vector3(px, -5f, z) : new Vector3(px, Mathf.Max(_seaY + 0.01f, _grid.GroundY(z) + depth), z);
                    _sheetUvs[i] = new Vector2(r == SheetRows ? 1f : 0f, 0.15f + 0.6f * (1f - t));
                    _sheetColors[i] = new Color32(255, 255, 255, (byte)(r == 0 ? 0 : 215));
                }
            }
            _sheetMesh.SetVertices(_sheetVerts);
            _sheetMesh.SetColors(_sheetColors);
            _sheetMesh.SetUVs(0, _sheetUvs);
            _sheetMesh.RecalculateBounds();
        }

        private void UpdateCrestGeometry(float zFront, float height, float alpha, bool bossTint)
        {
            float seaY = _seaY - 0.02f;
            float now = Time.time;
            float onLand = Mathf.Clamp01((zFront + 2.2f) / 2.5f);
            float left = _grid.ActiveMinX;
            float right = _grid.ActiveMaxX + 1f;
            float zScale = 0.7f + height * 0.28f;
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
                float baseY = Mathf.Max(seaY, _grid.GroundY(zHere));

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
    }
}
