using UnityEngine;

namespace BeforeTheTide.Data
{
    [CreateAssetMenu(menuName = "BeforeTheTide/Data/WorkerDef", fileName = "WorkerDef")]
    public class WorkerDefSO : ScriptableObject
    {
        public WorkerData Data = new WorkerData();
    }
}
