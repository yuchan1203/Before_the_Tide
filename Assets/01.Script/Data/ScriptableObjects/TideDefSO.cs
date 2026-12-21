using UnityEngine;

namespace BeforeTheTide.Data
{
    [CreateAssetMenu(menuName = "BeforeTheTide/Data/TideDef", fileName = "TideDef")]
    public class TideDefSO : ScriptableObject
    {
        public TideData Data = new TideData();
    }
}
