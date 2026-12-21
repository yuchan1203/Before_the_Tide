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
        private Transform _boundaryRoot;

        private readonly List<BoatActor> _boats = new List<BoatActor>(8);
        private readonly List<BuoyActor> _buoys = new List<BuoyActor>(6);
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

            // Back hillside palms, rocks, beach grass (z = 24..28)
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
                    SpawnStatic(_catalog.BeachGrassPrefab, new Vector3(px + 1.0f, (pz - 0.8f) * slope, pz - 0.8f), rng.Next(0, 360), 0.8f + (float)rng.NextDouble() * 0.4f, _envRoot);
                }
            }

            // Left & right coastal rock/palm accents near active beach A so even Tide 1 looks lush!
            Vector3[] sidePalms =
            {
                new Vector3(13.2f, 6.2f * slope, 6.2f),
                new Vector3(14.0f, 8.8f * slope, 8.8f),
                new Vector3(26.6f, 6.5f * slope, 6.5f),
                new Vector3(25.8f, 9.2f * slope, 9.2f),
                new Vector3(9.5f, 12.0f * slope, 12.0f),
                new Vector3(30.5f, 11.8f * slope, 11.8f),
                new Vector3(3.2f, 8.0f * slope, 8.0f),
                new Vector3(36.8f, 8.5f * slope, 8.5f)
            };
            for (int i = 0; i < sidePalms.Length; i++)
            {
                var p = (i % 3 == 0) ? _catalog.PalmTallPrefab : (i % 3 == 1) ? _catalog.PalmBendPrefab : _catalog.PalmSmallPrefab;
                SpawnStatic(p, sidePalms[i], i * 47f, 0.92f + (i % 3) * 0.14f, _envRoot);
            }

            // Resort parasol & chair vignette flanking starter beach A
            SpawnStatic(_catalog.ParasolPrefab, new Vector3(14.2f, 4.6f * slope, 4.6f), 25f, 1.05f, _envRoot);
            SpawnStatic(_catalog.BeachChairPrefab, new Vector3(14.9f, 3.8f * slope, 3.8f), 195f, 1.0f, _envRoot);
            SpawnStatic(_catalog.BeachBallPrefab, new Vector3(15.2f, 4.4f * slope, 4.4f), 40f, 1.0f, _envRoot);

            SpawnStatic(_catalog.ParasolPrefab, new Vector3(25.8f, 4.9f * slope, 4.9f), -35f, 1.0f, _envRoot);
            SpawnStatic(_catalog.BeachChairPrefab, new Vector3(25.1f, 4.0f * slope, 4.0f), 165f, 1.0f, _envRoot);

            // Scattered coastal rocks & starfish
            Vector3[] rocks =
            {
                new Vector3(12.2f, 2.2f * slope, 2.2f),
                new Vector3(27.8f, 2.4f * slope, 2.4f),
                new Vector3(7.0f, 4.0f * slope, 4.0f),
                new Vector3(33.2f, 3.8f * slope, 3.8f),
                new Vector3(11.0f, 15.0f * slope, 15.0f),
                new Vector3(29.0f, 16.0f * slope, 16.0f)
            };
            for (int i = 0; i < rocks.Length; i++)
            {
                var rPrefab = i % 2 == 0 ? _catalog.RockLargePrefab : _catalog.RockSmallPrefab;
                SpawnStatic(rPrefab, rocks[i], i * 65f, 0.9f + (i % 2) * 0.2f, _envRoot);
            }

            // Little beach grasses along the mid dune
            for (int i = 0; i < 14; i++)
            {
                float gx = 10f + (float)rng.NextDouble() * 20f;
                float gz = 10.5f + (float)rng.NextDouble() * 12f;
                if (gz > 23.2f) gz = 23.2f;
                if (gx > 15.5f && gx < 24.5f && gz < 8.5f) continue;
                SpawnStatic(_catalog.BeachGrassPrefab, new Vector3(gx, gz * slope, gz), rng.Next(0, 360), 0.75f + (float)rng.NextDouble() * 0.4f, _envRoot);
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
                SpawnStatic(_catalog.FlagPrefab, corners[i], i * 90f, 0.78f, _boundaryRoot);
            }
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
