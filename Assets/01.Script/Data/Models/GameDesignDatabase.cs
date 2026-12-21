using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeforeTheTide.Data
{
    public class GameDesignDatabase
    {
        public BalanceData Balance { get; private set; }
        public List<BuildingData> Buildings { get; private set; } = new List<BuildingData>();
        public List<ToolData> Tools { get; private set; } = new List<ToolData>();
        public List<HelperData> Helpers { get; private set; } = new List<HelperData>();
        public List<UpgradeData> Upgrades { get; private set; } = new List<UpgradeData>();
        public List<TideData> Tides { get; private set; } = new List<TideData>();
        public List<TipData> Tips { get; private set; } = new List<TipData>();

        private readonly Dictionary<string, BuildingData> _buildingsById = new Dictionary<string, BuildingData>();
        private readonly Dictionary<string, ToolData> _toolsById = new Dictionary<string, ToolData>();
        private readonly Dictionary<string, HelperData> _helpersById = new Dictionary<string, HelperData>();
        private readonly Dictionary<string, UpgradeData> _upgradesById = new Dictionary<string, UpgradeData>();
        private readonly Dictionary<int, TideData> _tidesByNumber = new Dictionary<int, TideData>();

        public GameDesignDatabase(
            BalanceData balance,
            List<BuildingData> buildings,
            List<ToolData> tools,
            List<HelperData> helpers,
            List<UpgradeData> upgrades,
            List<TideData> tides,
            List<TipData> tips)
        {
            Balance = balance ?? new BalanceData();
            Buildings = buildings ?? new List<BuildingData>();
            Tools = tools ?? new List<ToolData>();
            Helpers = helpers ?? new List<HelperData>();
            Upgrades = upgrades ?? new List<UpgradeData>();
            Tides = tides ?? new List<TideData>();
            Tips = tips ?? new List<TipData>();
            RebuildIndexes();
        }

        public void RebuildIndexes()
        {
            _buildingsById.Clear();
            foreach (var b in Buildings)
                if (b != null && !string.IsNullOrEmpty(b.Id))
                    _buildingsById[b.Id] = b;

            _toolsById.Clear();
            foreach (var t in Tools)
                if (t != null && !string.IsNullOrEmpty(t.Id))
                    _toolsById[t.Id] = t;

            _helpersById.Clear();
            foreach (var h in Helpers)
                if (h != null && !string.IsNullOrEmpty(h.Id))
                    _helpersById[h.Id] = h;

            _upgradesById.Clear();
            foreach (var u in Upgrades)
                if (u != null && !string.IsNullOrEmpty(u.Id))
                    _upgradesById[u.Id] = u;

            _tidesByNumber.Clear();
            foreach (var td in Tides)
                if (td != null)
                    _tidesByNumber[td.TideNumber] = td;
        }

        public BuildingData GetBuilding(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            _buildingsById.TryGetValue(id, out var data);
            return data;
        }

        public ToolData GetTool(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            _toolsById.TryGetValue(id, out var data);
            return data;
        }

        public HelperData GetHelper(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            _helpersById.TryGetValue(id, out var data);
            return data;
        }

        public UpgradeData GetUpgrade(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            _upgradesById.TryGetValue(id, out var data);
            return data;
        }

        public TideData GetTide(int tideNumber)
        {
            int clamped = Mathf.Clamp(tideNumber, 1, 12);
            if (_tidesByNumber.TryGetValue(clamped, out var td))
                return td;
            return Tides.Count > 0 ? Tides[Tides.Count - 1] : new TideData { TideNumber = clamped, Title = clamped + "번째 밀물" };
        }

        public double CalculateWaterDistanceCost(double baseWaterCost, int distanceToWater)
        {
            if (baseWaterCost <= 0.0) return 0.0;
            return baseWaterCost * (1.0 + Balance.WaterDistanceRate * Mathf.Max(0, distanceToWater));
        }

        public double GetHelperCost(HelperData helper, int ownedCount, int quantity = 1)
        {
            if (helper == null || quantity <= 0) return 0.0;
            double total = 0.0;
            for (int i = 0; i < quantity; i++)
            {
                total += Math.Floor(helper.BaseShellCost * Math.Pow(helper.CostGrowth, ownedCount + i));
            }
            return total;
        }

        public double GetHelperMilestoneMultiplier(HelperData helper, int ownedCount)
        {
            if (helper == null || helper.Milestones == null) return 1.0;
            double mult = 1.0;
            for (int i = 0; i < helper.Milestones.Length; i++)
            {
                if (ownedCount >= helper.Milestones[i])
                    mult *= 2.0;
            }
            return mult;
        }

        public int GetNextHelperMilestone(HelperData helper, int ownedCount)
        {
            if (helper == null || helper.Milestones == null) return -1;
            for (int i = 0; i < helper.Milestones.Length; i++)
            {
                if (ownedCount < helper.Milestones[i])
                    return helper.Milestones[i];
            }
            return -1;
        }

        public int GetUpgradeCost(UpgradeData upgrade, int currentLevel)
        {
            if (upgrade == null || currentLevel >= upgrade.MaxLevel) return 0;
            if (upgrade.FixedCosts != null && upgrade.FixedCosts.Length > 0)
            {
                int idx = Mathf.Clamp(currentLevel, 0, upgrade.FixedCosts.Length - 1);
                return upgrade.FixedCosts[idx];
            }
            return Mathf.RoundToInt(upgrade.BaseCost * Mathf.Pow(upgrade.CostGrowth, currentLevel));
        }

        public double CalculateSettlementScore(double survivingAppeal, double totalShellsEarned, int maxTowerFloor)
        {
            return Balance.SettlementAppealMult * survivingAppeal
                 + Balance.SettlementShellMult * totalShellsEarned
                 + Balance.SettlementTowerFloorMult * maxTowerFloor;
        }

        public int CalculateSeaGlass(double score, int lensLevel)
        {
            if (score <= 0.0) return 0;
            return Mathf.FloorToInt((float)(Math.Sqrt(score) * (1.0 + 0.1 * lensLevel)));
        }

        public float CalculateRunDurationSec(int tideNumber, int longEbbLevel)
        {
            if (tideNumber >= 12) return Balance.GreatTideDurationSec;
            return Balance.BaseRunDurationSec + Balance.LongEbbBonusSecPerLv * longEbbLevel;
        }

        public float CalculateWaveHeightCm(int tideNumber, bool isBigWave, bool isHighTideWave, bool isGreatTide)
        {
            var tide = GetTide(tideNumber);
            float baseH = tide != null && tide.WaveHeightOverride > 0f
                ? tide.WaveHeightOverride
                : Balance.WaveBaseHeightCm + Balance.WaveHeightPerTideCm * Mathf.Max(0, tideNumber - 1);

            if (isGreatTide) return baseH * Balance.GreatTideHeightMult;
            if (isHighTideWave) return baseH * Balance.HighTideWaveHeightMult;
            if (isBigWave) return baseH * Balance.BigWaveHeightMult;
            return baseH;
        }

        public float CalculateWaveVolume(int tideNumber, float normalizedProgress, bool isBigWave, bool isHighTideWave, bool isGreatTide)
        {
            var tide = GetTide(tideNumber);
            float baseV = tide != null && tide.WaveVolumeOverride > 0f
                ? tide.WaveVolumeOverride
                : Balance.WaveBaseVolume * Mathf.Pow(Balance.WaveVolumeGrowth, Mathf.Max(0, tideNumber - 1));

            float v = baseV * (1f + 2f * Mathf.Clamp01(normalizedProgress));
            if (isGreatTide) return v * Balance.GreatTideVolumeMult;
            if (isHighTideWave) return v * Balance.HighTideWaveVolumeMult;
            if (isBigWave) return v * Balance.BigWaveVolumeMult;
            return v;
        }
    }
}
