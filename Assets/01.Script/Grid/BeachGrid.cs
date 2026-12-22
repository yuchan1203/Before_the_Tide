using System;
using BeforeTheTide.Data;
using UnityEngine;

namespace BeforeTheTide.Grid
{
    /// <summary>The beach as geometry: one slope, an active area that widens by tier, and where castle and wall stand.</summary>
    public class BeachGrid
    {
        private readonly BalanceData _balance;
        private float _wetLineZ;

        public int Width => _balance.GridWidth;
        public int Height => _balance.GridHeight;
        public float SlopeY { get; }              // world Y per world Z
        public int ActiveTier { get; private set; }
        public int ActiveMinX { get; private set; }
        public int ActiveMaxX { get; private set; }
        public int ActiveMinY => 0;
        public int ActiveMaxY { get; private set; }

        public float CenterX => _balance.CastleX + 0.5f;
        public float WallZ => _balance.WallZByTier[ActiveTier];
        public float WallWidth => _balance.WallWidthByTier[ActiveTier];
        public float CastleZ => _balance.CastleZByTier[ActiveTier];
        public Vector3 CastlePos => OnSand(CenterX, CastleZ);

        /// <summary>Sand seaward of this line is dark. The water view moves it.</summary>
        public float WetLineZ
        {
            get => _wetLineZ;
            set
            {
                if (Mathf.Abs(value - _wetLineZ) < 0.04f) return;
                _wetLineZ = value;
                IsColorDirty = true;
            }
        }

        public bool IsColorDirty { get; set; } = true;
        public event Action OnTierChanged;

        public BeachGrid(BalanceData balance, int tier)
        {
            _balance = balance;
            SlopeY = balance.GroundSlopeCmPerRow * balance.CmToWorldY;
            ApplyTier(tier);
        }

        public void SetActiveTier(int tier)
        {
            if (tier == ActiveTier) return;
            ApplyTier(tier);
            OnTierChanged?.Invoke();
        }

        private void ApplyTier(int tier)
        {
            ActiveTier = Mathf.Clamp(tier, 0, _balance.BeachTierWidths.Length - 1);
            int w = _balance.BeachTierWidths[ActiveTier];
            ActiveMinX = Mathf.Clamp(_balance.CastleX - w / 2, 0, Width - w);
            ActiveMaxX = ActiveMinX + w - 1;
            ActiveMaxY = _balance.BeachTierHeights[ActiveTier] - 1;
            IsColorDirty = true;
        }

        public float GroundY(float z) => SlopeY * (z - 0.5f);
        public Vector3 OnSand(float x, float z) => new Vector3(x, GroundY(z), z);

        public Vector3 GetActiveCenterWorld() => OnSand((ActiveMinX + ActiveMaxX + 1) * 0.5f, (ActiveMaxY + 1) * 0.5f);

        /// <summary>Where a view ray meets the sand, held inside the active beach.</summary>
        public Vector3 RaycastSand(Ray ray)
        {
            Vector3 n = new Vector3(0f, 1f, -SlopeY).normalized;
            var plane = new Plane(n, OnSand(0f, 0f));
            Vector3 p = plane.Raycast(ray, out float d) ? ray.GetPoint(d) : CastlePos;
            return OnSand(Mathf.Clamp(p.x, ActiveMinX, ActiveMaxX + 1f), Mathf.Clamp(p.z, 0f, ActiveMaxY + 1f));
        }
    }
}
