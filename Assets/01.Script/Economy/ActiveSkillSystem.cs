using System;
using BeforeTheTide.Build;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Economy
{
    public class ActiveSkillSystem
    {
        public float RapidTampCooldownLeft { get; private set; }
        public float RapidTampMaxCooldown => _db != null ? _db.Balance.RapidTampCooldownSec : 22f;
        public float RapidTampShieldLeft { get; private set; }

        public float WaveBreakerCooldownLeft { get; private set; }
        public float WaveBreakerMaxCooldown => _db != null ? _db.Balance.WaveBreakerCooldownSec : 28f;
        public bool IsWaveBreakerPrimed { get; private set; }
        public bool CurrentWaveBreakerActive { get; private set; }

        public Func<bool> OnTryBreakActiveWave;
        public event Action<int> OnRapidTampActivated; // healed structure count
        public event Action<bool> OnWaveBreakerActivated; // true if cut active wave, false if primed for next

        private readonly GameDesignDatabase _db;
        private readonly GameState _state;
        private readonly BeachGrid _grid;
        private readonly RepairSystem _repair;

        public ActiveSkillSystem(
            GameDesignDatabase db,
            GameState state,
            BeachGrid grid,
            RepairSystem repair)
        {
            _db = db;
            _state = state;
            _grid = grid;
            _repair = repair;
        }

        public void ResetForRun()
        {
            RapidTampCooldownLeft = 0f;
            RapidTampShieldLeft = 0f;
            WaveBreakerCooldownLeft = 0f;
            IsWaveBreakerPrimed = false;
            CurrentWaveBreakerActive = false;
        }

        public void ResetCooldowns()
        {
            RapidTampCooldownLeft = 0f;
            WaveBreakerCooldownLeft = 0f;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            if (RapidTampCooldownLeft > 0f) RapidTampCooldownLeft = Mathf.Max(0f, RapidTampCooldownLeft - dt);
            if (RapidTampShieldLeft > 0f) RapidTampShieldLeft = Mathf.Max(0f, RapidTampShieldLeft - dt);
            if (WaveBreakerCooldownLeft > 0f) WaveBreakerCooldownLeft = Mathf.Max(0f, WaveBreakerCooldownLeft - dt);
        }

        public bool TryUseRapidTamp()
        {
            if (_state == null || !_state.IsRapidTampUnlocked) return false;
            if (RapidTampCooldownLeft > 0f) return false;

            float healRatio = _db != null ? _db.Balance.RapidTampHealRatio : 0.45f;
            int healed = 0;
            for (int i = 0; i < _grid.CellCount; i++)
            {
                ref Cell c = ref _grid.Cells[i];
                if (!c.IsStandingStructure || c.MaxHp <= 0f) continue;
                float gain = Mathf.Max(6f, c.MaxHp * healRatio);
                if (c.Hp < c.MaxHp - 0.01f)
                {
                    c.Hp = Mathf.Min(c.MaxHp, c.Hp + gain);
                    _grid.NotifyCellChanged(i);
                    healed++;
                }
            }

            RapidTampShieldLeft = _db != null ? _db.Balance.RapidTampShieldSec : 5f;
            RapidTampCooldownLeft = RapidTampMaxCooldown;
            OnRapidTampActivated?.Invoke(healed);
            return true;
        }

        public bool TryUseWaveBreaker()
        {
            if (_state == null || !_state.IsWaveBreakerUnlocked) return false;
            if (WaveBreakerCooldownLeft > 0f) return false;

            WaveBreakerCooldownLeft = WaveBreakerMaxCooldown;
            bool brokeActive = OnTryBreakActiveWave != null && OnTryBreakActiveWave();
            if (brokeActive)
            {
                CurrentWaveBreakerActive = true;
                IsWaveBreakerPrimed = false;
            }
            else
            {
                IsWaveBreakerPrimed = true;
            }

            OnWaveBreakerActivated?.Invoke(brokeActive);
            return true;
        }

        public bool ConsumeWaveBreakerCharge()
        {
            if (!IsWaveBreakerPrimed)
            {
                CurrentWaveBreakerActive = false;
                return false;
            }
            IsWaveBreakerPrimed = false;
            CurrentWaveBreakerActive = true;
            return true;
        }

        public void ClearWaveBreakerAfterImpact()
        {
            CurrentWaveBreakerActive = false;
        }

        public float GetGlobalDamageMultiplier()
        {
            float mult = 1f;
            if (RapidTampShieldLeft > 0f)
                mult *= (_db != null ? _db.Balance.RapidTampDamageMult : 0.5f);
            if (CurrentWaveBreakerActive)
                mult *= (_db != null ? _db.Balance.WaveBreakerDamageMult : 0.55f);

            int strongWallLv = _state != null ? _state.GetUpgradeLevel("strong_wall") : 0;
            if (strongWallLv > 0)
                mult *= Mathf.Pow(0.94f, strongWallLv);

            return mult;
        }
    }
}
