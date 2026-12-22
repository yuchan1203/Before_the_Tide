using System.Collections.Generic;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    /// <summary>
    /// Manages world-space shell and drift-bottle pickup meshes, bobbing animation,
    /// and flying pickup arcs toward the core castle.
    /// </summary>
    public class ShellPickupViewController
    {
        private class FlyingPickup
        {
            public GameObject Go;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public float Timer;
            public float Duration;
        }

        private readonly BeachGrid _grid;
        private readonly Material _sandMat;
        private readonly VisualAssetCatalogSO _catalog;
        private readonly Transform _parent;

        private readonly Dictionary<int, GameObject> _shellViews = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, bool> _shellIsBottle = new Dictionary<int, bool>();
        private readonly List<FlyingPickup> _flyingPickups = new List<FlyingPickup>(16);

        public ShellPickupViewController(BeachGrid grid, Material sandMat, VisualAssetCatalogSO catalog, Transform parent)
        {
            _grid = grid;
            _sandMat = sandMat;
            _catalog = catalog;
            _parent = parent;
        }

        public void ClearAll()
        {
            foreach (var kv in _shellViews)
                if (kv.Value != null) Object.Destroy(kv.Value);
            _shellViews.Clear();
            _shellIsBottle.Clear();

            for (int i = 0; i < _flyingPickups.Count; i++)
                if (_flyingPickups[i].Go != null) Object.Destroy(_flyingPickups[i].Go);
            _flyingPickups.Clear();
        }

        public void SyncCell(int idx, ref Cell cell)
        {
            if (cell.HasShellDrop)
            {
                bool needRecreate = !_shellViews.ContainsKey(idx)
                    || (_shellIsBottle.TryGetValue(idx, out bool oldBottle) && oldBottle != cell.IsDriftBottle);
                if (!needRecreate) return;

                if (_shellViews.TryGetValue(idx, out var old))
                {
                    if (old != null) Object.Destroy(old);
                    _shellViews.Remove(idx);
                }

                GameObject sObj;
                if (cell.IsDriftBottle && _catalog != null && _catalog.DriftBottlePrefab != null)
                    sObj = Object.Instantiate(_catalog.DriftBottlePrefab);
                else if (_catalog != null && _catalog.ShellPickupPrefab != null)
                    sObj = Object.Instantiate(_catalog.ShellPickupPrefab);
                else
                    sObj = ProceduralMeshFactory.BuildShellPickup(_sandMat);

                sObj.transform.SetParent(_parent, false);
                sObj.transform.position = _grid.CellToWorldCenter(cell.X, cell.Y) + new Vector3(0f, 0.14f, 0f);
                _shellViews[idx] = sObj;
                _shellIsBottle[idx] = cell.IsDriftBottle;
            }
            else if (_shellViews.TryGetValue(idx, out var oldShell))
            {
                if (oldShell != null) Object.Destroy(oldShell);
                _shellViews.Remove(idx);
                _shellIsBottle.Remove(idx);
            }
        }

        public void LaunchPickupVisual(int idx, Vector3 targetWorldPos)
        {
            if (!_shellViews.TryGetValue(idx, out var sObj) || sObj == null) return;
            _shellViews.Remove(idx);
            _shellIsBottle.Remove(idx);
            _flyingPickups.Add(new FlyingPickup
            {
                Go = sObj,
                StartPos = sObj.transform.position,
                EndPos = targetWorldPos,
                Timer = 0f,
                Duration = 0.26f
            });
        }

        public void Tick(float dt)
        {
            float bob = Mathf.Sin(Time.time * 3.6f) * 0.08f;
            float rot = Time.time * 65f;
            foreach (var kv in _shellViews)
            {
                var s = kv.Value;
                if (s == null) continue;
                ref Cell c = ref _grid.Cells[kv.Key];
                bool isBottle = _shellIsBottle.TryGetValue(kv.Key, out bool b) && b;
                s.transform.position = _grid.CellToWorldCenter(c.X, c.Y) + new Vector3(0f, (isBottle ? 0.22f : 0.14f) + bob, 0f);
                s.transform.rotation = Quaternion.Euler(isBottle ? 18f : 0f, rot, 0f);
            }

            for (int i = _flyingPickups.Count - 1; i >= 0; i--)
            {
                var fp = _flyingPickups[i];
                if (fp.Go == null)
                {
                    _flyingPickups.RemoveAt(i);
                    continue;
                }
                fp.Timer += dt;
                float t = Mathf.Clamp01(fp.Timer / fp.Duration);
                Vector3 p = Vector3.Lerp(fp.StartPos, fp.EndPos, t);
                p.y += Mathf.Sin(t * Mathf.PI) * 1.35f;
                fp.Go.transform.position = p;
                fp.Go.transform.Rotate(0f, 720f * dt, 0f, Space.World);
                fp.Go.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.15f, t * t);
                if (t >= 1f)
                {
                    Object.Destroy(fp.Go);
                    _flyingPickups.RemoveAt(i);
                }
            }
        }
    }
}
