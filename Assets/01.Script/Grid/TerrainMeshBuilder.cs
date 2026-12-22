using System.Collections.Generic;
using UnityEngine;

namespace BeforeTheTide.Grid
{
    /// <summary>One smooth sand slope with vertex colors for wet sand and the area in play (Docs/09 rule 3-1).</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class TerrainMeshBuilder : MonoBehaviour
    {
        [SerializeField] private Color _drySand = new Color(0.949f, 0.875f, 0.706f, 1f);  // #F2DFB4
        [SerializeField] private Color _wetSand = new Color(0.776f, 0.616f, 0.416f, 1f);  // #C69D6A
        [SerializeField] private Color _seabedSand = new Color(0.60f, 0.56f, 0.44f, 1f);

        private static readonly int SandDetailId = Shader.PropertyToID("_SandDetail");
        private static readonly int ShoreSlopeId = Shader.PropertyToID("_BttShoreSlope");

        private const float ApronSide = 18f;
        private const float ApronSea = 12f;
        private const float ApronBack = 16f;
        private const float WetFade = 1.6f;

        private BeachGrid _grid;
        private Mesh _mesh;
        private Color32[] _colors;

        public void Initialize(BeachGrid grid, Material sandMaterial)
        {
            _grid = grid;
            var mr = GetComponent<MeshRenderer>();
            if (sandMaterial != null) mr.sharedMaterial = sandMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var props = new MaterialPropertyBlock();
            props.SetFloat(SandDetailId, 1f);
            mr.SetPropertyBlock(props);
            Shader.SetGlobalFloat(ShoreSlopeId, _grid.SlopeY);

            int vx = _grid.Width + 1;
            int vz = _grid.Height + 1;
            var verts = new Vector3[vx * vz];
            var normals = new Vector3[verts.Length];
            var tris = new int[_grid.Width * _grid.Height * 6];
            _colors = new Color32[verts.Length];
            int ti = 0;
            for (int z = 0; z < vz; z++)
            {
                for (int x = 0; x < vx; x++)
                {
                    int i = z * vx + x;
                    verts[i] = _grid.OnSand(x, z);
                    normals[i] = Vector3.up;
                    if (x == vx - 1 || z == vz - 1) continue;
                    tris[ti++] = i; tris[ti++] = i + vx; tris[ti++] = i + 1;
                    tris[ti++] = i + vx; tris[ti++] = i + vx + 1; tris[ti++] = i + 1;
                }
            }

            _mesh = new Mesh { name = "BeachTerrainMesh", vertices = verts, normals = normals, triangles = tris };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            Recolor();
            BuildApron(mr.sharedMaterial, props);
        }

        private void OnDestroy() => Shader.SetGlobalFloat(ShoreSlopeId, 0f);

        private void Recolor()
        {
            int vx = _grid.Width + 1;
            for (int z = 0; z <= _grid.Height; z++)
            {
                float wet = z == 0 ? 1f : Mathf.Clamp01((_grid.WetLineZ - z) / WetFade + 0.5f);
                Color c = Color.Lerp(_drySand, _wetSand, wet);
                for (int x = 0; x < vx; x++)
                {
                    bool inPlay = x >= _grid.ActiveMinX && x <= _grid.ActiveMaxX + 1 && z <= _grid.ActiveMaxY + 1;
                    c.a = inPlay ? 1f : 0f;
                    _colors[z * vx + x] = c;
                }
            }
            _mesh.SetColors(_colors);
            _grid.IsColorDirty = false;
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
            float rise = _grid.SlopeY;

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
            if (_grid != null && _grid.IsColorDirty) Recolor();
        }
    }
}
