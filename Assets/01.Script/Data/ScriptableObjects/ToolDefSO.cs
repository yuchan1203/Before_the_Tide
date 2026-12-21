using UnityEngine;

namespace BeforeTheTide.Data
{
    [CreateAssetMenu(menuName = "BeforeTheTide/Data/ToolDef", fileName = "ToolDef")]
    public class ToolDefSO : ScriptableObject
    {
        public ToolData Data = new ToolData();
    }
}
