using UnityEngine;
using UnityEngine.EventSystems;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Smooth 360-degree UGUI Virtual Thumbstick for mobile touch & PC mouse preview testing.
    /// </summary>
    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Background;
        public RectTransform Handle;
        public float MaxRadius = 68f;

        public Vector2 Value { get; private set; }

        public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

        public void OnDrag(PointerEventData eventData)
        {
            if (Background == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(Background, eventData.position, eventData.pressEventCamera, out var localPoint))
            {
                Vector2 clamped = Vector2.ClampMagnitude(localPoint, MaxRadius);
                if (Handle != null) Handle.anchoredPosition = clamped;
                Value = clamped / Mathf.Max(1f, MaxRadius);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            Value = Vector2.zero;
            if (Handle != null) Handle.anchoredPosition = Vector2.zero;
        }
    }
}
