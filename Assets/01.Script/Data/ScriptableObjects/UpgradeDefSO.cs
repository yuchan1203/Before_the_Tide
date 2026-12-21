using UnityEngine;

namespace BeforeTheTide.Data
{
    [CreateAssetMenu(menuName = "BeforeTheTide/Data/UpgradeDef", fileName = "UpgradeDef")]
    public class UpgradeDefSO : ScriptableObject
    {
        public UpgradeData Data = new UpgradeData();
    }
}
