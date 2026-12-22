using BeforeTheTide.Data;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BeforeTheTide.UI
{
    public class SkillNodeHoverProxy : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public UpgradeData Data;
        public SkillTreeController Owner;

        public void OnPointerEnter(PointerEventData eventData)
        {
            Owner?.SetHoveredNode(Data);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Owner?.ClearHoveredNode(Data);
        }
    }
}
