using UnityEngine;

namespace BeforeTheTide.Data
{
    [CreateAssetMenu(menuName = "BeforeTheTide/Data/BalanceConfig", fileName = "BalanceConfig")]
    public class BalanceConfigSO : ScriptableObject
    {
        public BalanceData Data = new BalanceData();
    }
}
