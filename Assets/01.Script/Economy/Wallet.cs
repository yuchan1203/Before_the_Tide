using System;

namespace BeforeTheTide.Economy
{
    public enum ResourceKind
    {
        Sand = 0,
        Water = 1,
        Shell = 2,
        SeaGlass = 3
    }

    public class Wallet
    {
        public double Sand { get; private set; }
        public double Water { get; private set; }
        public double Shells { get; private set; }
        public double TotalShellsEarnedInRun { get; private set; }

        public double SandRatePerSec { get; set; }
        public double WaterRatePerSec { get; set; }
        public double ShellRatePerSec { get; set; }

        public event Action OnChanged;
        public event Action<ResourceKind> OnInsufficient;
        public event Action<ResourceKind, double> OnResourceGained;

        public void ResetForRun(double startSand, double startWater, double startShells = 0.0)
        {
            Sand = Math.Max(0.0, startSand);
            Water = Math.Max(0.0, startWater);
            Shells = Math.Max(0.0, startShells);
            TotalShellsEarnedInRun = Shells;
            SandRatePerSec = 0.0;
            WaterRatePerSec = 0.0;
            ShellRatePerSec = 0.0;
            OnChanged?.Invoke();
        }

        public void ResetStageShellCounter()
        {
            TotalShellsEarnedInRun = 0.0;
            NotifyChanged();
        }

        public void AddSand(double amount, bool notifyPopup = false)
        {
            if (amount <= 0.0) return;
            Sand += amount;
            if (notifyPopup) OnResourceGained?.Invoke(ResourceKind.Sand, amount);
            OnChanged?.Invoke();
        }

        public void AddWater(double amount, bool notifyPopup = false)
        {
            if (amount <= 0.0) return;
            Water += amount;
            if (notifyPopup) OnResourceGained?.Invoke(ResourceKind.Water, amount);
            OnChanged?.Invoke();
        }

        public void AddShells(double amount, bool notifyPopup = false)
        {
            if (amount <= 0.0) return;
            Shells += amount;
            TotalShellsEarnedInRun += amount;
            if (notifyPopup) OnResourceGained?.Invoke(ResourceKind.Shell, amount);
            OnChanged?.Invoke();
        }

        public bool CanAfford(double sand, double water, double shells)
        {
            return Sand + 0.0001 >= sand && Water + 0.0001 >= water && Shells + 0.0001 >= shells;
        }

        public bool TrySpend(double sand, double water, double shells)
        {
            if (Sand + 0.0001 < sand)
            {
                OnInsufficient?.Invoke(ResourceKind.Sand);
                return false;
            }
            if (Water + 0.0001 < water)
            {
                OnInsufficient?.Invoke(ResourceKind.Water);
                return false;
            }
            if (Shells + 0.0001 < shells)
            {
                OnInsufficient?.Invoke(ResourceKind.Shell);
                return false;
            }

            Sand = Math.Max(0.0, Sand - sand);
            Water = Math.Max(0.0, Water - water);
            Shells = Math.Max(0.0, Shells - shells);
            OnChanged?.Invoke();
            return true;
        }

        public void NotifyChanged()
        {
            OnChanged?.Invoke();
        }
    }
}
