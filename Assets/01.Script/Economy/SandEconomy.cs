using System;
using BeforeTheTide.Core;
using BeforeTheTide.Data;

namespace BeforeTheTide.Economy
{
    public enum NodeState { Hidden, Locked, TooExpensive, Purchasable, Completed }

    /// <summary>
    /// One currency, sand, and what it buys. Rates are cached and refreshed only when something is bought.
    /// </summary>
    public class SandEconomy
    {
        private readonly GameDesignDatabase _db;
        private readonly GameState _state;
        private readonly double[] _jobRate = new double[3];

        public event Action OnChanged;
        public event Action<WorkerData, int> OnHired;
        public event Action<UpgradeData, int> OnUpgraded;
        public event Action<double> OnNotEnoughSand;

        /// <summary>Set by fever: multiplies everything workers and hands do.</summary>
        public double Boost { get; set; } = 1.0;

        public double GatherPerSec => _jobRate[0] * Boost;
        public double BuildPerSec => (_db.Balance.BaseBuildPerSec * BuildMult + _jobRate[1]) * Boost;
        public double Hardness => 1.0 + _jobRate[2];
        public double ClickSand { get; private set; }
        public double HireDiscount { get; private set; }
        private double BuildMult { get; set; }

        public SandEconomy(GameDesignDatabase db, GameState state)
        {
            _db = db;
            _state = state;
            Recalculate();
        }

        public bool Has(UpgradeEffect effect) => Sum(effect) > 0.0;

        /// <summary>Added over all levels of every upgrade with this effect.</summary>
        public double Sum(UpgradeEffect effect)
        {
            double total = 0.0;
            foreach (var u in _db.Upgrades)
                if (u.Effect == effect) total += u.EffectValue * _state.GetUpgradeLevel(u.Id);
            return total;
        }

        /// <summary>Multiplied over all levels of every upgrade with this effect.</summary>
        public double Product(UpgradeEffect effect)
        {
            double total = 1.0;
            foreach (var u in _db.Upgrades)
                if (u.Effect == effect) total *= Math.Pow(u.EffectValue, _state.GetUpgradeLevel(u.Id));
            return total;
        }

        public void Recalculate()
        {
            double all = Product(UpgradeEffect.AllMult);
            BuildMult = Product(UpgradeEffect.BuildMult) * all;
            Array.Clear(_jobRate, 0, _jobRate.Length);
            foreach (var w in _db.Workers) _jobRate[(int)w.Job] += GetWorkerOutput(w);
            HireDiscount = Sum(UpgradeEffect.HireDiscount);
            ClickSand = _db.Balance.BaseClickSand * Product(UpgradeEffect.ClickPower) + _jobRate[0] * Sum(UpgradeEffect.ClickShare);
            OnChanged?.Invoke();
        }

        public double GetJobMult(WorkerJob job)
        {
            var effect = job == WorkerJob.Gather ? UpgradeEffect.GatherMult : job == WorkerJob.Build ? UpgradeEffect.BuildMult : UpgradeEffect.WaterMult;
            return Product(effect) * Product(UpgradeEffect.AllMult);
        }

        public double GetWorkerOutput(WorkerData w) => GetWorkerOutput(w, _state.GetWorkerCount(w.Id));

        public double GetWorkerOutput(WorkerData w, int count)
            => count <= 0 ? 0.0 : count * w.Output * GameBalanceFormulas.GetMilestoneMult(_db.Balance, count) * GetJobMult(w.Job);

        public bool IsHireable(WorkerData w)
            => _state.Stage >= w.UnlockStage && w.Tier > _db.GetTier(_state.Stage) - _db.Balance.HireableTiersPerJob;

        public double GetHireCost(WorkerData w, int count)
            => GameBalanceFormulas.GetWorkerCost(_db.Balance, w, _state.GetWorkerCount(w.Id), count, HireDiscount);

        public int GetMaxAffordable(WorkerData w)
            => GameBalanceFormulas.GetMaxAffordable(_db.Balance, w, _state.GetWorkerCount(w.Id), _state.Sand, HireDiscount);

        public bool TryHire(string workerId, int count)
        {
            var w = _db.GetWorker(workerId);
            if (w == null || count <= 0 || !IsHireable(w)) return false;
            if (!TrySpend(GetHireCost(w, count))) return false;
            _state.AddWorkers(w.Id, count);
            Recalculate();
            OnHired?.Invoke(w, count);
            return true;
        }

        public NodeState GetNodeState(UpgradeData u, out double cost)
        {
            int level = _state.GetUpgradeLevel(u.Id);
            cost = 0.0;
            if (level >= u.MaxLevel) return NodeState.Completed;
            if (!string.IsNullOrEmpty(u.RequiresUpgradeId) && _state.GetUpgradeLevel(u.RequiresUpgradeId) <= 0) return NodeState.Hidden;
            if (_state.Stage < u.MinStage) return NodeState.Locked;
            cost = GameBalanceFormulas.GetUpgradeCost(u, level);
            return _state.Sand >= cost ? NodeState.Purchasable : NodeState.TooExpensive;
        }

        public bool TryUpgrade(string id)
        {
            var u = _db.GetUpgrade(id);
            if (u == null) return false;
            var node = GetNodeState(u, out double cost);
            if (node != NodeState.Purchasable && node != NodeState.TooExpensive) return false;
            if (!TrySpend(cost)) return false;
            int level = _state.GetUpgradeLevel(id) + 1;
            _state.SetUpgradeLevel(id, level);
            Recalculate();
            OnUpgraded?.Invoke(u, level);
            return true;
        }

        public bool HasAffordableUpgrade()
        {
            foreach (var u in _db.Upgrades)
                if (GetNodeState(u, out _) == NodeState.Purchasable) return true;
            return false;
        }

        public void Earn(double amount)
        {
            if (amount > 0.0) _state.Sand += amount;
        }

        private bool TrySpend(double cost)
        {
            if (_state.Sand < cost)
            {
                OnNotEnoughSand?.Invoke(cost);
                return false;
            }
            _state.Sand -= cost;
            return true;
        }
    }
}
