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

        public int MaxStage => Mathf.Max(1, Balance.MaxStage);

        public int GetBeachTierForStage(int stage)
        {
            int maxTier = Balance.BeachTierWidths != null && Balance.BeachTierWidths.Length > 0
                ? Balance.BeachTierWidths.Length - 1
                : 4;
            int stagesPerTier = Mathf.Max(1, MaxStage / (maxTier + 1));
            return Mathf.Clamp((Mathf.Max(1, stage) - 1) / stagesPerTier, 0, maxTier);
        }

        public int GetCheckpointStage(int stage)
        {
            return Mathf.Clamp(stage, 1, MaxStage);
        }

        public string GetBeachTierName(int tier)
        {
            switch (Mathf.Clamp(tier, 0, 4))
            {
                case 0: return "아기 모래사장";
                case 1: return "햇살 만";
                case 2: return "조개 해변";
                case 3: return "노을 곶";
                default: return "별빛 대조수 해안";
            }
        }

        public int GetActiveWidthForStage(int stage)
        {
            int tier = GetBeachTierForStage(stage);
            return Balance.BeachTierWidths != null && tier < Balance.BeachTierWidths.Length
                ? Balance.BeachTierWidths[tier]
                : 8;
        }

        public int GetTotalWavesForStage(int stage)
        {
            int s = Mathf.Clamp(stage, 1, MaxStage);
            int bossBonus = (s == MaxStage) ? 1 : 0;
            return Mathf.Clamp(3 + (s - 1) / 3 + bossBonus, 3, 6);
        }

        public float GetWaveIntervalSec(int longEbbLevel)
        {
            return Balance.WaveIntervalSec + Balance.LongEbbBonusSecPerLv * Mathf.Max(0, longEbbLevel);
        }

        public TideData GetTide(int stageNumber)
        {
            int s = Mathf.Clamp(stageNumber, 1, MaxStage);
            int tier = GetBeachTierForStage(s);
            bool isBoss = (s == MaxStage || s == 5);
            bool isNight = tier >= 4;

            TideData preset = null;
            if (_tidesByNumber.TryGetValue(tier + 1, out var byKey))
                preset = byKey;
            else if (Tides.Count > 0)
                preset = Tides[Mathf.Clamp(tier, 0, Tides.Count - 1)];

            if (preset == null)
            {
                return new TideData
                {
                    TideNumber = s,
                    Title = isBoss ? $"스테이지 {s} [보스]" : $"스테이지 {s}",
                    UnlockSummary = GetBeachTierName(tier),
                    IsNightFinale = isNight
                };
            }

            return new TideData
            {
                TideNumber = s,
                Title = isBoss ? $"스테이지 {s} [보스]" : $"스테이지 {s}",
                UnlockSummary = preset.UnlockSummary,
                SkyColorHex = isBoss && !isNight ? "#B86E68" : preset.SkyColorHex,
                SunColorHex = isBoss ? "#FF9C72" : preset.SunColorHex,
                AmbientColorHex = preset.AmbientColorHex,
                SunPitch = Mathf.Clamp(preset.SunPitch - ((s - 1) % 10) * 1.1f, 12f, 65f),
                SunYaw = preset.SunYaw + ((s - 1) % 10) * 1.5f,
                SunIntensity = isBoss ? preset.SunIntensity * 0.92f : preset.SunIntensity,
                WaveHeightOverride = preset.WaveHeightOverride,
                WaveVolumeOverride = preset.WaveVolumeOverride,
                TargetSeaGlass = preset.TargetSeaGlass,
                IsNightFinale = isNight
            };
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

        public float CalculateRunDurationSec(int stageNumber, int longEbbLevel)
        {
            return GetTotalWavesForStage(stageNumber) * GetWaveIntervalSec(longEbbLevel);
        }

        public float CalculateWaveHeightCm(int stageNumber, bool isBigWave, bool isHighTideWave, bool isGreatTide)
        {
            int s = Mathf.Clamp(stageNumber, 1, MaxStage);
            int tier = GetBeachTierForStage(s);
            bool isBoss = (s == MaxStage || s == 5);
            float baseH = 16f + 3.4f * (s - 1) + 3.5f * tier;
            if (isBoss) baseH *= 1.15f;

            if (isGreatTide) return baseH * 1.55f;
            if (isHighTideWave) return baseH * 1.40f;
            if (isBigWave) return baseH * 1.20f;
            return baseH;
        }

        public float CalculateWaveVolume(int stageNumber, float normalizedProgress, bool isBigWave, bool isHighTideWave, bool isGreatTide)
        {
            int s = Mathf.Clamp(stageNumber, 1, MaxStage);
            int w = GetActiveWidthForStage(s);
            bool isBoss = (s == MaxStage || s == 5);
            float sm1 = s - 1;
            float volPerCol = (40f + 18f * sm1 + 1.8f * sm1 * sm1) * (0.75f + 1.25f * Mathf.Clamp01(normalizedProgress));
            if (isBoss) volPerCol *= 1.22f;

            if (isGreatTide) volPerCol *= 2.3f;
            else if (isHighTideWave) volPerCol *= 1.85f;
            else if (isBigWave) volPerCol *= 1.35f;
            return volPerCol * w;
        }

        public int CalculateSurvivalSeaGlass(int stage, float survivedSec, bool victory, int lensLv)
        {
            int s = Mathf.Clamp(stage, 1, MaxStage);
            float sec = Mathf.Max(1f, survivedSec);
            double stageMult = Math.Pow(Balance.SeaGlassStageGrowth, s - 1);
            double raw = sec * Balance.BaseSeaGlassPerSec * stageMult;
            if (victory) raw *= Balance.VictorySeaGlassMult;
            raw *= (1.0 + 0.12 * Mathf.Max(0, lensLv));
            return Mathf.Max(1, Mathf.RoundToInt((float)raw));
        }

        public int CalculateStageSeaGlass(int stage, bool victory, int wavesSurvived, int totalWaves, double bonusScore, int lensLv)
        {
            int s = Mathf.Clamp(stage, 1, 50);
            bool isBoss = (s % 10 == 0);
            double baseClear = (12.0 + 4.5 * Math.Pow(s, 1.25)) * (isBoss ? 2.5 : 1.0);
            double scoreBonus = Math.Sqrt(Math.Max(0.0, bonusScore)) * 0.35;
            double total = baseClear + scoreBonus;
            if (!victory)
            {
                double ratio = 0.15 + 0.55 * ((double)Mathf.Clamp(wavesSurvived, 0, totalWaves) / Math.Max(1, totalWaves));
                total *= ratio;
            }
            total *= (1.0 + 0.12 * Mathf.Max(0, lensLv));
            return Mathf.Max(victory ? 10 : 4, Mathf.FloorToInt((float)total));
        }
    }
}
