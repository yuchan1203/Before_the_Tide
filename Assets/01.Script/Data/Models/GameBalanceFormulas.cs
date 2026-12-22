using System;

namespace BeforeTheTide.Data
{
    /// <summary>Pure rules. No UnityEngine here, so the balance simulation can run them anywhere.</summary>
    public static class GameBalanceFormulas
    {
        public static int ClampStage(BalanceData b, int stage) => Math.Max(1, Math.Min(b.MaxStage, stage));

        /// <summary>Beach, castle and workers all move up one look every two stages.</summary>
        public static int GetTier(BalanceData b, int stage) => Math.Max(0, Math.Min(4, (ClampStage(b, stage) - 1) / 2));

        public static int GetTotalWaves(BalanceData b, int stage)
        {
            int s = ClampStage(b, stage);
            return s <= 3 ? 3 : s <= 7 ? 4 : 5;
        }

        public static double GetWavePower(BalanceData b, int stage, int wave)
        {
            int s = ClampStage(b, stage);
            double power = b.WavePowerByStage[s - 1] * (1.0 + b.WaveStepGrowth * (wave - 1));
            if (wave < GetTotalWaves(b, s)) return power;
            return power * (s == b.MaxStage ? b.EndingWaveMult : b.FinalWaveMult);
        }

        public static double GetWaveRewardBase(BalanceData b, int stage)
            => b.WaveRewardBase * Math.Pow(b.WaveRewardStageGrowth, ClampStage(b, stage) - 1);

        /// <summary>Price of the next <paramref name="count"/> workers when <paramref name="owned"/> are already hired.</summary>
        public static double GetWorkerCost(BalanceData b, WorkerData w, int owned, int count, double discount)
        {
            double g = b.WorkerCostGrowth;
            double first = w.BaseCost * Math.Pow(g, owned);
            double sum = first * (Math.Pow(g, count) - 1.0) / (g - 1.0);
            return Math.Ceiling(sum * (1.0 - discount));
        }

        public static int GetMaxAffordable(BalanceData b, WorkerData w, int owned, double sand, double discount)
        {
            double g = b.WorkerCostGrowth;
            double first = w.BaseCost * Math.Pow(g, owned) * (1.0 - discount);
            if (first <= 0.0 || sand < first) return 0;
            int n = (int)Math.Floor(Math.Log(sand * (g - 1.0) / first + 1.0, g));
            while (n > 0 && GetWorkerCost(b, w, owned, n, discount) > sand) n--;
            return n;
        }

        public static double GetMilestoneMult(BalanceData b, int owned)
        {
            double m = 1.0;
            foreach (int step in b.Milestones)
                if (owned >= step) m *= b.MilestoneMult;
            return m;
        }

        public static int GetNextMilestone(BalanceData b, int owned)
        {
            foreach (int step in b.Milestones)
                if (owned < step) return step;
            return 0;
        }

        public static double GetUpgradeCost(UpgradeData u, int level) => Math.Ceiling(u.BaseCost * Math.Pow(u.CostGrowth, level));
    }
}
