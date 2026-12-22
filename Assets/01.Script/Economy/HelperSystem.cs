using System;
using System.Collections.Generic;
using BeforeTheTide.Build;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using UnityEngine;

namespace BeforeTheTide.Economy
{
    public class HelperSystem : MonoBehaviour
    {
        public event Action OnHelpersChanged;

        private GameDesignDatabase _db;
        private GameState _state;
        private RunState _runState;
        private Wallet _wallet;
        private RepairSystem _repair;
        private Func<float> _getFeverMult;

        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

        public void Initialize(GameDesignDatabase db, GameState state, RunState runState, Wallet wallet, RepairSystem repair, Func<float> getFeverMult = null)
        {
            _db = db;
            _state = state;
            _runState = runState;
            _wallet = wallet;
            _repair = repair;
            _getFeverMult = getFeverMult;
        }

        public void ResetForRun()
        {
            _counts.Clear();
            int neighborLv = _state.GetUpgradeLevel("neighbor_friends");
            if (neighborLv > 0)
            {
                _counts["brother"] = neighborLv;
                _counts["friend"] = neighborLv;
            }
            UpdateRates();
            OnHelpersChanged?.Invoke();
        }

        public int GetCount(string helperId)
        {
            if (string.IsNullOrEmpty(helperId)) return 0;
            return _counts.TryGetValue(helperId, out int c) ? c : 0;
        }

        public int GetTotalCount()
        {
            int total = 0;
            foreach (var kv in _counts) total += kv.Value;
            return total;
        }

        public bool IsUnlocked(HelperData def)
        {
            return def != null && _state.AreHelpersUnlocked && _state.HighestUnlockedStage >= def.UnlockTide;
        }

        public double GetOutputPerSec(HelperData def)
        {
            if (def == null) return 0.0;
            int count = GetCount(def.Id);
            if (count <= 0) return 0.0;
            double mult = _db.GetHelperMilestoneMultiplier(def, count);
            return count * def.ValuePerUnit * mult;
        }

        public bool TryBuy(string helperId, int quantity = 1)
        {
            var def = _db.GetHelper(helperId);
            if (def == null || !IsUnlocked(def)) return false;
            int owned = GetCount(helperId);

            if (def.MaxCount > 0)
            {
                quantity = Mathf.Min(quantity, def.MaxCount - owned);
                if (quantity <= 0) return false;
            }

            double cost = _db.GetHelperCost(def, owned, quantity);
            if (!_wallet.TrySpend(0, 0, cost)) return false;

            _counts[helperId] = owned + quantity;
            UpdateRates();
            OnHelpersChanged?.Invoke();
            return true;
        }

        public void UpdateRates()
        {
            if (_db == null || _wallet == null) return;
            int strongLv = _state != null ? _state.GetUpgradeLevel("strong_hands") : 0;
            double passiveMult = Math.Pow(1.25, Math.Max(0, strongLv - 1));
            double sandRate = _db.Balance.BasePassiveSandPerSec * passiveMult;
            double waterRate = (_state != null && _state.IsWaterUnlocked)
                ? _db.Balance.BasePassiveWaterPerSec * passiveMult
                : 0.0;

            for (int i = 0; i < _db.Helpers.Count; i++)
            {
                var h = _db.Helpers[i];
                if (h.Role == HelperRole.SandPerSec) sandRate += GetOutputPerSec(h);
                else if (h.Role == HelperRole.WaterPerSec) waterRate += GetOutputPerSec(h);
            }

            _wallet.SandRatePerSec = sandRate;
            _wallet.WaterRatePerSec = waterRate;
        }

        private void Update()
        {
            if (_db == null || _runState == null || _runState.IsPaused || _runState.IsSettling || _runState.IsInShop)
                return;

            float dt = Time.deltaTime;
            float feverMult = _getFeverMult != null ? _getFeverMult() : 1f;
            if (_wallet.SandRatePerSec > 0.0) _wallet.AddSand(_wallet.SandRatePerSec * feverMult * dt, false);
            if (_wallet.WaterRatePerSec > 0.0) _wallet.AddWater(_wallet.WaterRatePerSec * feverMult * dt, false);

            var sister = _db.GetHelper("cousin");
            if (sister != null)
            {
                double repairPerSec = GetOutputPerSec(sister);
                if (repairPerSec > 0.0)
                    _repair.AutoRepairMostDamaged((float)(repairPerSec * dt));
            }
        }
    }
}
