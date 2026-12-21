using UnityEngine;

namespace BeforeTheTide.Data
{
    [CreateAssetMenu(menuName = "BeforeTheTide/Data/HelperDef", fileName = "HelperDef")]
    public class HelperDefSO : ScriptableObject
    {
        public HelperData Data = new HelperData();
    }
}
