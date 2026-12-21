using System.Collections.Generic;
using UnityEngine;

namespace BeforeTheTide.Data
{
    [CreateAssetMenu(menuName = "BeforeTheTide/Data/TipCatalog", fileName = "Tips")]
    public class TipCatalogSO : ScriptableObject
    {
        public List<TipData> Tips = new List<TipData>();
    }
}
