using UnityEngine;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Automatically fits a full-stretch UGUI container to Screen.safeArea
    /// so notched / punch-hole iOS & Android screens never clip corner HUD controls,
    /// while staying 100% full-frame on 16:9 PC & Steam Deck displays.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class HD2DSafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rt;
        private Rect _lastSafeArea = Rect.zero;
        private Vector2Int _lastScreenSize = Vector2Int.zero;

        private void Awake()
        {
            _rt = GetComponent<RectTransform>();
            ApplySafeArea();
        }

        private void OnEnable()
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            ApplySafeArea();
        }

        private void Update()
        {
            if (Screen.safeArea != _lastSafeArea || Screen.width != _lastScreenSize.x || Screen.height != _lastScreenSize.y)
            {
                ApplySafeArea();
            }
        }

        public void ApplySafeArea()
        {
            if (_rt == null || Screen.width <= 0 || Screen.height <= 0) return;

            Rect safe = Screen.safeArea;
            _lastSafeArea = safe;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);

            Vector2 anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            Vector2 anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);

            _rt.anchorMin = anchorMin;
            _rt.anchorMax = anchorMax;
            _rt.offsetMin = Vector2.zero;
            _rt.offsetMax = Vector2.zero;
        }
    }
}
