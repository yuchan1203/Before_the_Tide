using System.Collections.Generic;

namespace BeforeTheTide.Data
{
    public class GameDesignDatabase
    {
        public BalanceData Balance { get; }
        public List<WorkerData> Workers { get; }
        public List<UpgradeData> Upgrades { get; }
        public List<TideData> Tides { get; }

        private readonly Dictionary<string, WorkerData> _workersById = new Dictionary<string, WorkerData>();
        private readonly Dictionary<string, UpgradeData> _upgradesById = new Dictionary<string, UpgradeData>();

        public int MaxStage => Balance.MaxStage;

        public GameDesignDatabase(BalanceData balance, List<WorkerData> workers, List<UpgradeData> upgrades, List<TideData> tides)
        {
            Balance = balance ?? new BalanceData();
            Workers = workers ?? new List<WorkerData>();
            Upgrades = upgrades ?? new List<UpgradeData>();
            Tides = tides ?? new List<TideData>();
            foreach (var w in Workers) _workersById[w.Id] = w;
            foreach (var u in Upgrades) _upgradesById[u.Id] = u;
        }

        public WorkerData GetWorker(string id) => id != null && _workersById.TryGetValue(id, out var w) ? w : null;
        public UpgradeData GetUpgrade(string id) => id != null && _upgradesById.TryGetValue(id, out var u) ? u : null;

        public int GetTier(int stage) => GameBalanceFormulas.GetTier(Balance, stage);

        public TideData GetTide(int stage)
        {
            int tier = GetTier(stage);
            foreach (var t in Tides)
                if (t.Tier == tier) return t;
            return new TideData { Tier = tier, Title = "해변" };
        }

        public static GameDesignDatabase CreateDefault()
            => new GameDesignDatabase(new BalanceData(), DefaultDesign.Workers(), DefaultDesign.Upgrades(), DefaultDesign.Tides());
    }
}
