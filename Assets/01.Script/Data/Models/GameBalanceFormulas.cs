using System;
using UnityEngine;

namespace BeforeTheTide.Data
{
    /// <summary>
    /// Pure gameplay balance formulas for stage scaling, economy costs,
    /// wave parameters, and settlement sea glass rewards.
    /// </summary>
    public static class GameBalanceFormulas
    {
        public static int GetMaxStage(BalanceData balance) => Mathf.Max(1, balance.MaxStage);

        public static int GetBeachTierForStage(BalanceData balance, int stage)
        {
            int maxTier = balance.BeachTierWidths != null && balance.BeachTierWidths.Length > 0
                ? balance.BeachTierWidths.Length - 1
                : 4;
            int stagesPerTier = Mathf.Max(1, GetMaxStage(balance) / (maxTier + 1));
            return Mathf.Clamp((Mathf.Max(1, stage) - 1) / stagesPerTier, 0, maxTier);
        }

        public static int GetCheckpointStage(BalanceData balance, int stage)
        {
            return Mathf.Clamp(stage, 1, GetMaxStage(balance));
        }

        public static int GetActiveWidthForStage(BalanceData balance, int stage)
        {
            int tier = GetBeachTierForStage(balance, stage);
            return balance.BeachTierWidths != null && tier < balance.BeachTierWidths.Length
                ? balance.BeachTierWidths[tier]
                : 8;
        }

        public static int GetTotalWavesForStage(BalanceData balance, int stage)
        {
            int maxStage = GetMaxStage(balance);
            int s = Mathf.Clamp(stage, 1, maxStage);
            int bossBonus = (s == maxStage) ? 1 : 0;
            return Mathf.Clamp(3 + (s - 1) / 3 + bossBonus, 3, 6);
        }

        public static float GetWaveIntervalSec(BalanceData balance, int longEbbLevel)
        {
            return balance.WaveIntervalSec + balance.LongEbbBonusSecPerLv * Mathf.Max(0, longEbbLevel);
        }

        public static double CalculateWaterDistanceCost(BalanceData balance, double baseWaterCost, int distanceToWater)
        {
            if (baseWaterCost <= 0.0) return 0.0;
            return baseWaterCost * (1.0 + balance.WaterDistanceRate * Mathf.Max(0, distanceToWater));
        }

        public static double GetHelperCost(HelperData helper, int ownedCount, int quantity = 1)
        {
            if (helper == null || quantity <= 0) return 0.0;
            double total = 0.0;
            for (int i = 0; i < quantity; i++)
                total += Math.Floor(helper.BaseShellCost * Math.Pow(helper.CostGrowth, ownedCount + i));
            return total;
        }

        public static double GetHelperMilestoneMultiplier(HelperData helper, int ownedCount)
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

        public static int GetNextHelperMilestone(HelperData helper, int ownedCount)
        {
            if (helper == null || helper.Milestones == null) return -1;
            for (int i = 0; i < helper.Milestones.Length; i++)
            {
                if (ownedCount < helper.Milestones[i])
                    return helper.Milestones[i];
            }
            return -1;
        }

        public static int GetUpgradeCost(UpgradeData upgrade, int currentLevel)
        {
            if (upgrade == null || currentLevel >= upgrade.MaxLevel) return 0;
            if (upgrade.FixedCosts != null && upgrade.FixedCosts.Length > 0)
            {
                int idx = Mathf.Clamp(currentLevel, 0, upgrade.FixedCosts.Length - 1);
                return upgrade.FixedCosts[idx];
            }
            return Mathf.RoundToInt(upgrade.BaseCost * Mathf.Pow(upgrade.CostGrowth, currentLevel));
        }

        public static double CalculateSettlementScore(BalanceData balance, double survivingAppeal, double totalShellsEarned, int maxTowerFloor)
        {
            return balance.SettlementAppealMult * survivingAppeal
                 + balance.SettlementShellMult * totalShellsEarned
                 + balance.SettlementTowerFloorMult * maxTowerFloor;
        }

        public static int CalculateSeaGlass(double score, int lensLevel)
        {
            if (score <= 0.0) return 0;
            return Mathf.FloorToInt((float)(Math.Sqrt(score) * (1.0 + 0.1 * lensLevel)));
        }

        public static float CalculateRunDurationSec(BalanceData balance, int stageNumber, int longEbbLevel)
        {
            return GetTotalWavesForStage(balance, stageNumber) * GetWaveIntervalSec(balance, longEbbLevel);
        }

        public static float CalculateWaveHeightCm(BalanceData balance, int stageNumber, bool isBigWave, bool isHighTideWave, bool isGreatTide)
        {
            int maxStage = GetMaxStage(balance);
            int s = Mathf.Clamp(stageNumber, 1, maxStage);
            int tier = GetBeachTierForStage(balance, s);
            bool isBoss = (s == maxStage || s == 5);
            float baseH = 16f + 3.4f * (s - 1) + 3.5f * tier;
            if (isBoss) baseH *= 1.15f;

            if (isGreatTide) return baseH * 1.55f;
            if (isHighTideWave) return baseH * 1.40f;
            if (isBigWave) return baseH * 1.20f;
            return baseH;
        }

        public static float CalculateWaveVolume(BalanceData balance, int stageNumber, float normalizedProgress, bool isBigWave, bool isHighTideWave, bool isGreatTide)
        {
            int maxStage = GetMaxStage(balance);
            int s = Mathf.Clamp(stageNumber, 1, maxStage);
            int w = GetActiveWidthForStage(balance, s);
            bool isBoss = (s == maxStage || s == 5);
            float sm1 = s - 1;
            float volPerCol = (40f + 18f * sm1 + 1.8f * sm1 * sm1) * (0.75f + 1.25f * Mathf.Clamp01(normalizedProgress));
            if (isBoss) volPerCol *= 1.22f;

            if (isGreatTide) volPerCol *= 2.3f;
            else if (isHighTideWave) volPerCol *= 1.85f;
            else if (isBigWave) volPerCol *= 1.35f;
            return volPerCol * w;
        }

        public static int CalculateSurvivalSeaGlass(BalanceData balance, int stage, float survivedSec, bool victory, int lensLv)
        {
            int s = Mathf.Clamp(stage, 1, GetMaxStage(balance));
            float sec = Mathf.Max(1f, survivedSec);
            double stageMult = Math.Pow(balance.SeaGlassStageGrowth, s - 1);
            double raw = sec * balance.BaseSeaGlassPerSec * stageMult;
            if (victory) raw *= balance.VictorySeaGlassMult;
            raw *= (1.0 + 0.12 * Mathf.Max(0, lensLv));
            return Mathf.Max(1, Mathf.RoundToInt((float)raw));
        }

        public static int CalculateStageSeaGlass(int stage, bool victory, int wavesSurvived, int totalWaves, double bonusScore, int lensLv)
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
