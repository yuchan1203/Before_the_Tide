using UnityEngine;
using UnityEngine.EventSystems;

namespace BeforeTheTide.UI
{
    public class SkillTreePanZoom : MonoBehaviour, IDragHandler, IScrollHandler
    {
        public RectTransform Content;
        public float MinZoom = 0.50f;
        public float MaxZoom = 1.35f;

        public void OnDrag(PointerEventData eventData)
        {
            if (Content == null) return;
            Content.anchoredPosition += eventData.delta;
            ClampContent();
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (Content == null) return;
            float next = Mathf.Clamp(Content.localScale.x + eventData.scrollDelta.y * 0.08f, MinZoom, MaxZoom);
            Content.localScale = Vector3.one * next;
            ClampContent();
        }

        public void ResetView(float defaultZoom = 0.72f)
        {
            if (Content == null) return;
            Content.anchoredPosition = Vector2.zero;
            Content.localScale = Vector3.one * defaultZoom;
        }

        private void ClampContent()
        {
            Vector2 p = Content.anchoredPosition;
            p.x = Mathf.Clamp(p.x, -900f, 900f);
            p.y = Mathf.Clamp(p.y, -700f, 700f);
            Content.anchoredPosition = p;
        }
    }
}
