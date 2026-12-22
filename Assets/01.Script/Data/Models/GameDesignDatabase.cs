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

        public int MaxStage => GameBalanceFormulas.GetMaxStage(Balance);
        public int GetBeachTierForStage(int stage) => GameBalanceFormulas.GetBeachTierForStage(Balance, stage);
        public int GetCheckpointStage(int stage) => GameBalanceFormulas.GetCheckpointStage(Balance, stage);
        public int GetActiveWidthForStage(int stage) => GameBalanceFormulas.GetActiveWidthForStage(Balance, stage);
        public int GetTotalWavesForStage(int stage) => GameBalanceFormulas.GetTotalWavesForStage(Balance, stage);
        public float GetWaveIntervalSec(int longEbbLevel) => GameBalanceFormulas.GetWaveIntervalSec(Balance, longEbbLevel);
        public double CalculateWaterDistanceCost(double baseWaterCost, int distanceToWater) => GameBalanceFormulas.CalculateWaterDistanceCost(Balance, baseWaterCost, distanceToWater);
        public double GetHelperCost(HelperData helper, int ownedCount, int quantity = 1) => GameBalanceFormulas.GetHelperCost(helper, ownedCount, quantity);
        public double GetHelperMilestoneMultiplier(HelperData helper, int ownedCount) => GameBalanceFormulas.GetHelperMilestoneMultiplier(helper, ownedCount);
        public int GetNextHelperMilestone(HelperData helper, int ownedCount) => GameBalanceFormulas.GetNextHelperMilestone(helper, ownedCount);
        public int GetUpgradeCost(UpgradeData upgrade, int currentLevel) => GameBalanceFormulas.GetUpgradeCost(upgrade, currentLevel);
        public double CalculateSettlementScore(double survivingAppeal, double totalShellsEarned, int maxTowerFloor) => GameBalanceFormulas.CalculateSettlementScore(Balance, survivingAppeal, totalShellsEarned, maxTowerFloor);
        public int CalculateSeaGlass(double score, int lensLevel) => GameBalanceFormulas.CalculateSeaGlass(score, lensLevel);
        public float CalculateRunDurationSec(int stageNumber, int longEbbLevel) => GameBalanceFormulas.CalculateRunDurationSec(Balance, stageNumber, longEbbLevel);
        public float CalculateWaveHeightCm(int stageNumber, bool isBigWave, bool isHighTideWave, bool isGreatTide) => GameBalanceFormulas.CalculateWaveHeightCm(Balance, stageNumber, isBigWave, isHighTideWave, isGreatTide);
        public float CalculateWaveVolume(int stageNumber, float normalizedProgress, bool isBigWave, bool isHighTideWave, bool isGreatTide) => GameBalanceFormulas.CalculateWaveVolume(Balance, stageNumber, normalizedProgress, isBigWave, isHighTideWave, isGreatTide);
        public int CalculateSurvivalSeaGlass(int stage, float survivedSec, bool victory, int lensLv) => GameBalanceFormulas.CalculateSurvivalSeaGlass(Balance, stage, survivedSec, victory, lensLv);
        public int CalculateStageSeaGlass(int stage, bool victory, int wavesSurvived, int totalWaves, double bonusScore, int lensLv) => GameBalanceFormulas.CalculateStageSeaGlass(stage, victory, wavesSurvived, totalWaves, bonusScore, lensLv);
    }
}
