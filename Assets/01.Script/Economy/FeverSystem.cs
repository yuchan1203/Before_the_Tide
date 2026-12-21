using System;
using UnityEngine;

namespace BeforeTheTide.Economy
{
    public class FeverSystem
    {
        public float Charge { get; private set; }
        public float MaxCharge { get; private set; } = 100f;
        public float FeverTimeLeft { get; private set; }
        public float FeverDuration { get; private set; } = 10f;
        public float MultiplierWhenActive { get; private set; } = 2.0f;
        public bool IsActive => FeverTimeLeft > 0f;
        public float CurrentMultiplier => IsActive ? MultiplierWhenActive : 1.0f;
        public float NormalizedFill => IsActive ? Mathf.Clamp01(FeverTimeLeft / Mathf.Max(0.1f, FeverDuration)) : Mathf.Clamp01(Charge / Mathf.Max(1f, MaxCharge));

        public event Action OnFeverStarted;
        public event Action OnFeverEnded;

        public void Configure(float maxCharge, float duration, float multiplier)
        {
            MaxCharge = Mathf.Max(10f, maxCharge);
            FeverDuration = Mathf.Max(2f, duration);
            MultiplierWhenActive = Mathf.Max(1.2f, multiplier);
        }

        public void Reset()
        {
            Charge = 0f;
            FeverTimeLeft = 0f;
        }

        public void AddCharge(float amount)
        {
            if (IsActive || amount <= 0f) return;
            Charge = Mathf.Min(MaxCharge, Charge + amount);
            if (Charge >= MaxCharge)
            {
                Charge = 0f;
                FeverTimeLeft = FeverDuration;
                OnFeverStarted?.Invoke();
            }
        }

        public void Tick(float dt)
        {
            if (!IsActive) return;
            FeverTimeLeft = Mathf.Max(0f, FeverTimeLeft - dt);
            if (FeverTimeLeft <= 0f)
            {
                OnFeverEnded?.Invoke();
            }
        }
    }
}
