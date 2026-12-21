using System.Collections.Generic;
using UnityEngine;

namespace BeforeTheTide.Data
{
    [CreateAssetMenu(menuName = "BeforeTheTide/Data/DesignDatabase", fileName = "DesignDatabase")]
    public class DesignDatabaseSO : ScriptableObject
    {
        public BalanceConfigSO BalanceConfig;
        public List<BuildingDefSO> Buildings = new List<BuildingDefSO>();
        public List<ToolDefSO> Tools = new List<ToolDefSO>();
        public List<HelperDefSO> Helpers = new List<HelperDefSO>();
        public List<UpgradeDefSO> Upgrades = new List<UpgradeDefSO>();
        public List<TideDefSO> Tides = new List<TideDefSO>();
        public TipCatalogSO TipCatalog;

        public GameDesignDatabase ToRuntimeData()
        {
            var bal = BalanceConfig != null ? BalanceConfig.Data : new BalanceData();
            var bList = new List<BuildingData>(Buildings.Count);
            foreach (var b in Buildings) if (b != null) bList.Add(b.Data);
            var tList = new List<ToolData>(Tools.Count);
            foreach (var t in Tools) if (t != null) tList.Add(t.Data);
            var hList = new List<HelperData>(Helpers.Count);
            foreach (var h in Helpers) if (h != null) hList.Add(h.Data);
            var uList = new List<UpgradeData>(Upgrades.Count);
            foreach (var u in Upgrades) if (u != null) uList.Add(u.Data);
            var tdList = new List<TideData>(Tides.Count);
            foreach (var td in Tides) if (td != null) tdList.Add(td.Data);
            var tips = TipCatalog != null ? new List<TipData>(TipCatalog.Tips) : new List<TipData>();
            return new GameDesignDatabase(bal, bList, tList, hList, uList, tdList, tips);
        }
    }
}
