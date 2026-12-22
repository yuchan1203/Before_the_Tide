using System;
using System.Collections.Generic;
using System.Text;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;

namespace BeforeTheTide.Defense
{
    /// <summary>
    /// A stand-in player for balance checks: clicks at a fixed pace and buys whatever grows a rate most per sand.
    /// Used by the tests, so a number change that makes a stage impossible or trivial fails there.
    /// </summary>
    public class PlaytestBot
    {
        public double ClicksPerSec = 4.0;
        public double TapsPerSec = 5.0;
        public float DecideEverySec = 0.6f;

        public int Breaches { get; private set; }
        public double[] ClearedAtSec { get; private set; }
        public int[] BreachesByStage { get; private set; }
        /// <summary>Seconds from a worker reaching the shop to the first one hired. Missing = never hired.</summary>
        public Dictionary<string, double> WaitedForWorker { get; } = new Dictionary<string, double>();
        public GameState EndState { get; private set; }
        public StringBuilder Log { get; } = new StringBuilder();

        public bool Play(GameDesignDatabase db, double maxSec)
        {
            var state = new GameState();
            EndState = state;
            WaitedForWorker.Clear();
            Breaches = 0;
            double stageStart = 0.0;
            var eco = new SandEconomy(db, state);
            var game = new TideDefense(db, state, eco);
            ClearedAtSec = new double[db.MaxStage + 1];
            BreachesByStage = new int[db.MaxStage + 1];
            double now = 0.0;
            bool cleared = false;
            eco.OnHired += (w, n) =>
            {
                if (!WaitedForWorker.ContainsKey(w.Id)) WaitedForWorker[w.Id] = now - (state.Stage == w.UnlockStage ? stageStart : ClearedAtSec[w.UnlockStage - 1]);
            };
            game.OnStageStarted += () => stageStart = now;
            game.OnBreached += r => { Breaches++; BreachesByStage[r.Stage]++; };
            game.OnStageCleared += r =>
            {
                cleared = true;
                ClearedAtSec[r.Stage] = now;
                Log.AppendLine($"S{r.Stage,2} {now,6:0}s breaches {BreachesByStage[r.Stage]} wave {r.WavePower:0.##E+0} wall {r.WallPower:0.##E+0} income {eco.GatherPerSec:0.##E+0} build {eco.BuildPerSec:0.##E+0} hard {eco.Hardness:0.##E+0} click {eco.ClickSand:0.##E+0}");
            };

            game.StartStage();
            const float dt = 0.05f;
            double clickDebt = 0.0;
            float decide = 0f;
            while (now < maxSec)
            {
                now += dt;
                clickDebt += dt * (game.Phase == TidePhase.Surge ? TapsPerSec : ClicksPerSec);
                while (clickDebt >= 1.0)
                {
                    clickDebt -= 1.0;
                    game.Press();
                }
                game.Tick(dt);
                decide -= dt;
                if (decide <= 0f)
                {
                    decide = DecideEverySec;
                    BuyBest(db, state, eco);
                }
                if (!cleared) continue;
                cleared = false;
                if (state.Stage >= db.MaxStage) return true;
                now += 4.0;   // reading the result
                game.ContinueToNextStage();
            }
            return false;
        }

        /// <summary>Buys up to four things that raise a rate most per sand, saving up briefly for the best one.</summary>
        public void BuyBest(GameDesignDatabase db, GameState state, SandEconomy eco)
        {
            for (int guard = 0; guard < 4; guard++)
            {
                double income = eco.GatherPerSec + eco.ClickSand * ClicksPerSec;
                double bestScore = 0.0;
                double bestCost = 0.0;
                Action buy = null;

                foreach (var w in db.Workers)
                {
                    if (!eco.IsHireable(w)) continue;
                    int n = state.GetWorkerCount(w.Id);
                    double cost = eco.GetHireCost(w, 1);
                    double gain = eco.GetWorkerOutput(w, n + 1) - eco.GetWorkerOutput(w, n);
                    double share = w.Job == WorkerJob.Gather ? gain / income : w.Job == WorkerJob.Build ? gain / eco.BuildPerSec : gain / eco.Hardness;
                    string id = w.Id;
                    Consider(share, cost, () => eco.TryHire(id, 1));
                }

                foreach (var u in db.Upgrades)
                {
                    var node = eco.GetNodeState(u, out double cost);
                    if (node != NodeState.Purchasable && node != NodeState.TooExpensive) continue;
                    string id = u.Id;
                    Consider(GuessShare(u, eco, income), cost, () => eco.TryUpgrade(id));
                }

                if (buy == null || state.Sand < bestCost) return;
                buy();

                void Consider(double share, double cost, Action action)
                {
                    if (cost > state.Sand + income * 12.0) return;   // people do not save for minutes
                    double score = share / Math.Max(1.0, cost);
                    if (score <= bestScore) return;
                    bestScore = score;
                    bestCost = cost;
                    buy = action;
                }
            }
        }

        private double GuessShare(UpgradeData u, SandEconomy eco, double income)
        {
            double clickPart = eco.ClickSand * ClicksPerSec / Math.Max(1e-6, income);
            switch (u.Effect)
            {
                case UpgradeEffect.ClickPower: return clickPart * (u.EffectValue - 1.0);
                case UpgradeEffect.ClickShare: return u.EffectValue * ClicksPerSec * (1.0 - clickPart);
                case UpgradeEffect.GatherMult: return (u.EffectValue - 1.0) * (1.0 - clickPart);
                case UpgradeEffect.BuildMult: return u.EffectValue - 1.0;
                case UpgradeEffect.WaterMult: return (u.EffectValue - 1.0) * (1.0 - 1.0 / eco.Hardness);
                case UpgradeEffect.AllMult: return (u.EffectValue - 1.0) * 2.5;
                case UpgradeEffect.Fever: return 0.4;
                case UpgradeEffect.WaveReward: return 0.12;
                default: return 0.08;
            }
        }
    }
}
