using UnityEngine;

namespace BeforeTheTide.Data
{
    [CreateAssetMenu(menuName = "BeforeTheTide/Data/BuildingDef", fileName = "BuildingDef")]
    public class BuildingDefSO : ScriptableObject
    {
        public BuildingData Data = new BuildingData();
    }
}
