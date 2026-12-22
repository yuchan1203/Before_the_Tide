using System.Collections.Generic;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    public class CoastalEnvironmentManager : MonoBehaviour
    {
        private class BoatActor
        {
            public Transform Tr;
            public float Speed;
            public float Dir;
            public float MinX;
            public float MaxX;
            public float BaseZ;
            public float Phase;
        }

        private class BuoyActor
        {
            public Transform Tr;
            public float BaseX;
            public float BaseZ;
            public float Phase;
        }

        private VisualAssetCatalogSO _catalog;
        private BeachGrid _grid;
        private Transform _envRoot;
        private Transform _oceanBoatsRoot;
        private Transform _tierDecorRoot;
        private Transform _boundaryRoot;

        private readonly List<BoatActor> _boats = new List<BoatActor>(8);
        private readonly List<BuoyActor> _buoys = new List<BuoyActor>(6);
        private static readonly Color MarkerCloth = new Color(1f, 0.965f, 0.894f);
        private MaterialPropertyBlock _markerProps;
        private float _seaLevelY;

        public void Initialize(VisualAssetCatalogSO catalog, BeachGrid grid, Transform envRoot)
        {
            _catalog = catalog;
            _grid = grid;
            _envRoot = envRoot;

            if (_catalog == null || _grid == null || _envRoot == null) return;

            ClearChildren(_envRoot);
            _oceanBoatsRoot = new GameObject("OceanBoats").transform;
            _oceanBoatsRoot.SetParent(_envRoot, false);
            _tierDecorRoot = new GameObject("TierDecor").transform;
            _tierDecorRoot.SetParent(_envRoot, false);
            _boundaryRoot = new GameObject("BoundaryMarkers").transform;
            _boundaryRoot.SetParent(_envRoot, false);

            PopulateCoastalPerimeter();
            PopulateBoatsAndBuoys();
            RefreshBoundaryMarkers();
        }

        public void SetSeaLevel(float seaLevelCm)
        {
            _seaLevelY = seaLevelCm * (_grid != null ? _grid.CmToWorldY : 0.025f);
        }

        private void PopulateCoastalPerimeter()
        {
            float slope = _grid.SlopeCmPerRow * _grid.CmToWorldY;

            // Back hillside palms, rocks, beach grass (z = 24.4..26.6, always outside max 40x24 grid)
            var rng = new System.Random(20261221);
            for (int x = 1; x < 39; x += 3)
            {
                float px = x + (float)rng.NextDouble() * 1.4f;
                float pz = 24.4f + (float)rng.NextDouble() * 2.2f;
                float py = pz * slope - 0.05f;
                int pick = rng.Next(4);
                var prefab = pick == 0 ? _catalog.PalmTallPrefab
                           : pick == 1 ? _catalog.PalmBendPrefab
                           : pick == 2 ? _catalog.PalmSmallPrefab
                           : _catalog.RockLargePrefab;
                SpawnStatic(prefab, new Vector3(px, py, pz), rng.Next(0, 360), 0.9f + (float)rng.NextDouble() * 0.35f, _envRoot);

                if (rng.Next(2) == 0)
                {
                    SpawnStatic(_catalog.BeachGrassPrefab, new Vector3(px + 1.0f, (pz - 0.5f) * slope, pz - 0.5f), rng.Next(0, 360), 0.8f + (float)rng.NextDouble() * 0.4f, _envRoot);
                }
            }
        }

        private void RefreshTierDecor()
        {
            if (_tierDecorRoot == null || _grid == null || _catalog == null) return;
            ClearChildren(_tierDecorRoot);

            float slope = _grid.SlopeCmPerRow * _grid.CmToWorldY;
            float leftX = _grid.ActiveMinX;
            float rightX = _grid.ActiveMaxX + 1f;
            float backZ = _grid.ActiveMaxY + 1f;
            float midZ = (_grid.ActiveMinY + _grid.ActiveMaxY + 1f) * 0.5f;

            // Dynamic left/right coastal flank palms & resort props kept strictly outside active grid (skip floating flanks on full 40x24 tier 4)
            if (_grid.ActiveMinX >= 2 && _grid.ActiveMaxX <= _grid.Width - 3)
            {
                Vector3[] flankPalms =
                {
                    new Vector3(leftX - 2.3f, Mathf.Max(2.2f, midZ + 0.5f) * slope, Mathf.Max(2.2f, midZ + 0.5f)),
                    new Vector3(leftX - 1.9f, (backZ - 0.6f) * slope, backZ - 0.6f),
                    new Vector3(rightX + 2.2f, Mathf.Max(2.2f, midZ + 0.7f) * slope, Mathf.Max(2.2f, midZ + 0.7f)),
                    new Vector3(rightX + 1.8f, (backZ - 0.4f) * slope, backZ - 0.4f)
                };
                for (int i = 0; i < flankPalms.Length; i++)
                {
                    var p = (i % 3 == 0) ? _catalog.PalmTallPrefab : (i % 3 == 1) ? _catalog.PalmBendPrefab : _catalog.PalmSmallPrefab;
                    SpawnStatic(p, flankPalms[i], i * 57f, 0.92f + (i % 2) * 0.14f, _tierDecorRoot);
                }

                float pLeftZ = Mathf.Clamp(midZ - 0.6f, 2.5f, backZ - 1.5f);
                float pRightZ = Mathf.Clamp(midZ - 0.3f, 2.5f, backZ - 1.5f);
                SpawnStatic(_catalog.ParasolPrefab, new Vector3(leftX - 1.8f, pLeftZ * slope, pLeftZ), 25f, 1.0f, _tierDecorRoot);
                SpawnStatic(_catalog.BeachChairPrefab, new Vector3(leftX - 1.25f, (pLeftZ - 0.85f) * slope, pLeftZ - 0.85f), 195f, 0.95f, _tierDecorRoot);
                SpawnStatic(_catalog.BeachBallPrefab, new Vector3(leftX - 1.15f, (pLeftZ - 0.15f) * slope, pLeftZ - 0.15f), 40f, 0.95f, _tierDecorRoot);

                SpawnStatic(_catalog.ParasolPrefab, new Vector3(rightX + 1.8f, pRightZ * slope, pRightZ), -35f, 1.0f, _tierDecorRoot);
                SpawnStatic(_catalog.BeachChairPrefab, new Vector3(rightX + 1.25f, (pRightZ - 0.8f) * slope, pRightZ - 0.8f), 165f, 0.95f, _tierDecorRoot);

                SpawnStatic(_catalog.RockLargePrefab, new Vector3(leftX - 2.6f, 2.1f * slope, 2.1f), 45f, 0.95f, _tierDecorRoot);
                SpawnStatic(_catalog.RockSmallPrefab, new Vector3(rightX + 2.5f, 2.3f * slope, 2.3f), 125f, 0.95f, _tierDecorRoot);
            }
            else
            {
                // On full 40x24 beach, place resort accents on back ridge safely above the sand slope
                SpawnStatic(_catalog.ParasolPrefab, new Vector3(4.5f, 24.4f * slope, 24.4f), 20f, 1.05f, _tierDecorRoot);
                SpawnStatic(_catalog.BeachChairPrefab, new Vector3(5.3f, 24.1f * slope, 24.1f), 185f, 1.0f, _tierDecorRoot);
                SpawnStatic(_catalog.ParasolPrefab, new Vector3(35.5f, 24.4f * slope, 24.4f), -25f, 1.05f, _tierDecorRoot);
                SpawnStatic(_catalog.BeachChairPrefab, new Vector3(34.7f, 24.1f * slope, 24.1f), 175f, 1.0f, _tierDecorRoot);
            }

            // Back dune row directly behind active tier (only if inside hillside perimeter)
            if (backZ < 23.2f)
            {
                int count = Mathf.Max(3, (_grid.ActiveMaxX - _grid.ActiveMinX) / 4);
                var rng = new System.Random(1000 + _grid.ActiveTier * 77);
                for (int i = 0; i <= count; i++)
                {
                    float t = count > 0 ? (float)i / count : 0.5f;
                    float gx = Mathf.Lerp(leftX - 0.5f, rightX + 0.5f, t);
                    float gz = backZ + 1.1f + (float)rng.NextDouble() * 1.4f;
                    if (gz > 23.8f) continue;
                    var prefab = (i % 3 == 0) ? _catalog.PalmSmallPrefab : (i % 2 == 0 ? _catalog.BeachGrassPrefab : _catalog.RockSmallPrefab);
                    SpawnStatic(prefab, new Vector3(gx, gz * slope, gz), rng.Next(0, 360), 0.82f + (float)rng.NextDouble() * 0.3f, _tierDecorRoot);
                }
            }
        }

        private void PopulateBoatsAndBuoys()
        {
            _boats.Clear();
            _buoys.Clear();

            if (_catalog.BoatPrefabs != null && _catalog.BoatPrefabs.Length > 0)
            {
                float[] zLanes = { -3.2f, -5.8f, -8.5f, -11.5f, -14.2f };
                float[] speeds = { 0.85f, 0.65f, 1.05f, 0.55f, 0.78f };
                for (int i = 0; i < zLanes.Length; i++)
                {
                    var prefab = _catalog.BoatPrefabs[i % _catalog.BoatPrefabs.Length];
                    if (prefab == null) continue;
                    var go = Instantiate(prefab, _oceanBoatsRoot);
                    float dir = (i % 2 == 0) ? 1f : -1f;
                    float startX = 10f + i * 5.2f;
                    go.transform.position = new Vector3(startX, _seaLevelY, zLanes[i]);
                    go.transform.rotation = Quaternion.Euler(0f, dir > 0f ? 90f : -90f, 0f);
                    _boats.Add(new BoatActor
                    {
                        Tr = go.transform,
                        Speed = speeds[i],
                        Dir = dir,
                        MinX = -4f,
                        MaxX = 44f,
                        BaseZ = zLanes[i],
                        Phase = i * 1.4f
                    });
                }
            }

            if (_catalog.BuoyPrefab != null)
            {
                float[] bx = { 13.5f, 20.0f, 26.5f };
                for (int i = 0; i < bx.Length; i++)
                {
                    var go = Instantiate(_catalog.BuoyPrefab, _oceanBoatsRoot);
                    float bz = -1.6f - (i % 2) * 0.8f;
                    go.transform.position = new Vector3(bx[i], _seaLevelY, bz);
                    _buoys.Add(new BuoyActor { Tr = go.transform, BaseX = bx[i], BaseZ = bz, Phase = i * 2.1f });
                }
            }
        }

        public void RefreshBoundaryMarkers()
        {
            if (_boundaryRoot == null || _grid == null || _catalog == null) return;
            ClearChildren(_boundaryRoot);
            if (_catalog.FlagPrefab == null) return;

            float slope = _grid.SlopeCmPerRow * _grid.CmToWorldY;
            Vector3[] corners =
            {
                new Vector3(_grid.ActiveMinX + 0.1f, _grid.ActiveMinY * slope, _grid.ActiveMinY + 0.1f),
                new Vector3(_grid.ActiveMaxX + 0.9f, _grid.ActiveMinY * slope, _grid.ActiveMinY + 0.1f),
                new Vector3(_grid.ActiveMinX + 0.1f, (_grid.ActiveMaxY + 0.9f) * slope, _grid.ActiveMaxY + 0.9f),
                new Vector3(_grid.ActiveMaxX + 0.9f, (_grid.ActiveMaxY + 0.9f) * slope, _grid.ActiveMaxY + 0.9f)
            };

            for (int i = 0; i < corners.Length; i++)
            {
                SpawnStatic(_catalog.FlagPrefab, corners[i], i * 90f, 0.62f, _boundaryRoot);
            }
            // Red is reserved for the core castle, so beach markers fly plain cloth
            _markerProps ??= new MaterialPropertyBlock();
            _markerProps.SetColor("_BaseColor", MarkerCloth);
            _markerProps.SetColor("_EmissionColor", Color.black);
            foreach (var r in _boundaryRoot.GetComponentsInChildren<Renderer>())
                r.SetPropertyBlock(_markerProps);
            RefreshTierDecor();
        }

        private void SpawnStatic(GameObject prefab, Vector3 pos, float yaw, float scale, Transform parent)
        {
            if (prefab == null) return;
            var go = Instantiate(prefab, parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
        }

        private static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                Destroy(t.GetChild(i).gameObject);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float now = Time.time;

            for (int i = 0; i < _boats.Count; i++)
            {
                var b = _boats[i];
                if (b.Tr == null) continue;
                Vector3 p = b.Tr.position;
                p.x += b.Dir * b.Speed * dt;
                if (b.Dir > 0f && p.x > b.MaxX) p.x = b.MinX;
                else if (b.Dir < 0f && p.x < b.MinX) p.x = b.MaxX;
                p.y = _seaLevelY + Mathf.Sin(now * 1.8f + b.Phase) * 0.06f - 0.05f;
                p.z = b.BaseZ + Mathf.Cos(now * 0.7f + b.Phase) * 0.14f;
                b.Tr.position = p;
                float roll = Mathf.Sin(now * 2.1f + b.Phase) * 4.5f;
                b.Tr.rotation = Quaternion.Euler(roll * 0.4f, b.Dir > 0f ? 90f : -90f, roll);
            }

            for (int i = 0; i < _buoys.Count; i++)
            {
                var bu = _buoys[i];
                if (bu.Tr == null) continue;
                bu.Tr.position = new Vector3(bu.BaseX, _seaLevelY + Mathf.Sin(now * 2.4f + bu.Phase) * 0.08f - 0.08f, bu.BaseZ);
                bu.Tr.rotation = Quaternion.Euler(Mathf.Sin(now * 2.0f + bu.Phase) * 8f, 0f, Mathf.Cos(now * 1.7f + bu.Phase) * 8f);
            }
        }
    }
}
