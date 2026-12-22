using System.Collections.Generic;
using UnityEngine;

namespace BeforeTheTide.Data
{
    [CreateAssetMenu(menuName = "BeforeTheTide/Data/DesignDatabase", fileName = "DesignDatabase")]
    public class DesignDatabaseSO : ScriptableObject
    {
        public BalanceConfigSO BalanceConfig;
        public List<WorkerDefSO> Workers = new List<WorkerDefSO>();
        public List<UpgradeDefSO> Upgrades = new List<UpgradeDefSO>();
        public List<TideDefSO> Tides = new List<TideDefSO>();

        public GameDesignDatabase ToRuntimeData()
        {
            var workers = new List<WorkerData>(Workers.Count);
            foreach (var w in Workers) if (w != null) workers.Add(w.Data);
            var upgrades = new List<UpgradeData>(Upgrades.Count);
            foreach (var u in Upgrades) if (u != null) upgrades.Add(u.Data);
            var tides = new List<TideData>(Tides.Count);
            foreach (var t in Tides) if (t != null) tides.Add(t.Data);
            return new GameDesignDatabase(BalanceConfig != null ? BalanceConfig.Data : null, workers, upgrades, tides);
        }
    }
}
