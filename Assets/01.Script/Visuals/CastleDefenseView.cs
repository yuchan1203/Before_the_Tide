using System.Collections.Generic;
using BeforeTheTide.Data;
using BeforeTheTide.Defense;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    /// <summary>The castle behind and the wall in front. Wall height on screen follows wall power against the last wave of the stage.</summary>
    public class CastleDefenseView : MonoBehaviour
    {
        private sealed class Segment
        {
            public Transform Tr;
            public float Phase;
            public float Tilt;     // knocked over on a breach, then straightens
        }

        private BeachGrid _grid;
        private TideDefense _defense;
        private BalanceData _balance;
        private VisualAssetCatalogSO _catalog;
        private Transform _root;
        private Transform _wallRoot;
        private Transform _castleRoot;
        private readonly List<Segment> _segments = new List<Segment>(32);
        private float _segmentUnitHeight = 1f;
        private float _height;
        private float _punch;
        private float _castleShake;

        /// <summary>World height of the wall top above the sand.</summary>
        public float WallHeight => _height;
        public Vector3 WallTop => _grid.OnSand(_grid.CenterX, _grid.WallZ) + Vector3.up * _height;

        public void Initialize(BeachGrid grid, TideDefense defense, BalanceData balance, VisualAssetCatalogSO catalog, Transform root)
        {
            _grid = grid;
            _defense = defense;
            _balance = balance;
            _catalog = catalog;
            _root = root;
            _grid.OnTierChanged += Rebuild;
            Rebuild();
        }

        private void OnDestroy()
        {
            if (_grid != null) _grid.OnTierChanged -= Rebuild;
        }

        public void Punch(float amount) => _punch = Mathf.Max(_punch, amount);

        public void Knock()
        {
            foreach (var s in _segments) s.Tilt = Random.Range(35f, 80f);
            _castleShake = 1f;
        }

        public Vector3 RandomWallPoint()
        {
            float x = _grid.CenterX + Random.Range(-0.5f, 0.5f) * _grid.WallWidth;
            return _grid.OnSand(x, _grid.WallZ);
        }

        private void Rebuild()
        {
            if (_wallRoot != null) Destroy(_wallRoot.gameObject);
            if (_castleRoot != null) Destroy(_castleRoot.gameObject);
            _wallRoot = NewRoot("Wall");
            _castleRoot = NewRoot("Castle");
            _castleRoot.position = _grid.CastlePos;
            BuildWall();
            BuildCastle(_grid.ActiveTier);
        }

        private Transform NewRoot(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_root, false);
            return t;
        }

        private void BuildWall()
        {
            _segments.Clear();
            int count = Mathf.RoundToInt(_grid.WallWidth);
            for (int i = 0; i < count; i++)
            {
                var go = Instantiate(_catalog.WallStraightPrefab, _wallRoot);
                go.transform.position = _grid.OnSand(_grid.CenterX + i - (count - 1) * 0.5f, _grid.WallZ);
                if (i == 0) _segmentUnitHeight = Mathf.Max(0.1f, MeasureHeight(go));
                _segments.Add(new Segment { Tr = go.transform, Phase = i * 1.7f });
            }
        }

        private static float MeasureHeight(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return 1f;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b.max.y - go.transform.position.y;
        }

        private void BuildCastle(int tier)
        {
            if (tier == 0)
            {
                Instantiate(_catalog.CoreMoundPrefab, _castleRoot).transform.localScale = Vector3.one * 1.25f;
                return;
            }
            float scale = 1f + tier * 0.38f;
            BuildTower(Vector3.zero, tier + 2, scale, true);
            int pairs = Mathf.Min(tier, 3);
            for (int i = 0; i < pairs; i++)
            {
                float x = (1.05f + i * 0.85f) * scale;
                float z = (i % 2 == 0 ? -0.55f : 0.45f) * scale;
                BuildTower(new Vector3(-x, 0f, z), Mathf.Max(1, tier - i), scale * 0.8f, false);
                BuildTower(new Vector3(x, 0f, z), Mathf.Max(1, tier - i), scale * 0.8f, false);
            }
            Place(_catalog.GatePrefab, new Vector3(0f, 0f, -0.95f * scale), scale, true);
        }

        private void BuildTower(Vector3 at, int floors, float scale, bool flag)
        {
            float y = 0f;
            for (int f = 0; f < floors; f++)
            {
                var prefab = f == 0 ? _catalog.TowerBasePrefab : f == floors - 1 ? _catalog.TowerMidWindowPrefab : _catalog.TowerMidPrefab;
                Place(prefab, at + Vector3.up * y, scale, true);
                y += (f == 0 ? 0.56f : 0.48f) * scale;
            }
            Place(_catalog.TowerTopPrefab, at + Vector3.up * y, scale, true);
            y += 0.24f * scale;
            Place(_catalog.TowerRoofPrefab, at + Vector3.up * y, scale * 0.9f, false);
            if (flag) Place(_catalog.FlagPrefab, at + Vector3.up * (y + 0.42f * scale), scale * 0.8f, false);
        }

        private void Place(GameObject prefab, Vector3 local, float scale, bool gold)
        {
            if (prefab == null) return;
            var go = Instantiate(prefab, _castleRoot);
            local.y += _grid.SlopeY * local.z;
            go.transform.localPosition = local;
            go.transform.localScale = Vector3.one * scale;
            if (!gold || _catalog.SculptedSandGoldMat == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++) mats[m] = _catalog.SculptedSandGoldMat;
                r.sharedMaterials = mats;
            }
        }

        private void Update()
        {
            if (_defense == null) return;
            float dt = Time.deltaTime;

            double ratio = _defense.WallPower / System.Math.Max(1e-6, _defense.FinalWavePower);
            float grown = Mathf.Clamp(Mathf.Pow((float)System.Math.Min(ratio, 10.0), 0.45f), 0f, 1.3f);
            float target = Mathf.Max(0.14f, _balance.WallHeightByTier[_grid.ActiveTier] * grown);
            bool fallen = _defense.Phase == TidePhase.Breach;
            if (fallen) target *= 0.35f;   // stays in ruins until the water has gone
            _height = Mathf.Lerp(_height, target, 1f - Mathf.Exp((fallen ? -9f : -3f) * dt));
            _punch = Mathf.MoveTowards(_punch, 0f, dt * 1.2f);

            float strain = 0f;
            if (_defense.Phase == TidePhase.Surge)
                strain = Mathf.Clamp01((float)(_defense.Pressure / System.Math.Max(1e-6, _defense.BracedWallPower)));

            float thick = 1f + _height * 0.22f;
            float now = Time.time;
            for (int i = 0; i < _segments.Count; i++)
            {
                var s = _segments[i];
                if (!fallen) s.Tilt = Mathf.Lerp(s.Tilt, 0f, 1f - Mathf.Exp(-2.2f * dt));
                float sway = strain * strain * 7f * Mathf.Sin(now * 34f + s.Phase);
                s.Tr.localScale = new Vector3(1f, _height * (1f + _punch) / _segmentUnitHeight, thick);
                s.Tr.localRotation = Quaternion.Euler(s.Tilt + sway, 0f, 0f);
            }

            _castleShake = Mathf.MoveTowards(_castleShake, 0f, dt * 0.8f);
            _castleRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 30f) * 4f * _castleShake);
        }
    }
}
