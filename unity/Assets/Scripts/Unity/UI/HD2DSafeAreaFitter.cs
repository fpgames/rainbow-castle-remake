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
        /// <summary>
        /// Optional normalized [0..1] SafeArea override (e.g. new Rect(0.045f, 0.035f, 0.91f, 0.965f))
        /// for live QA simulation of notched iOS / Android screens inside Desktop Editor.
        /// Null uses the real Screen.safeArea with zero overhead.
        /// </summary>
        public static Rect? SimulatedNormalizedSafeArea { get; set; }

        private RectTransform _rt;
        private Rect _lastSafeArea = Rect.zero;
        private Rect? _lastSimulatedOverride;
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
            if (Screen.safeArea != _lastSafeArea
                || SimulatedNormalizedSafeArea != _lastSimulatedOverride
                || Screen.width != _lastScreenSize.x
                || Screen.height != _lastScreenSize.y)
            {
                ApplySafeArea();
            }
        }

        public static Rect GetEffectiveNormalizedSafeArea()
        {
            if (SimulatedNormalizedSafeArea.HasValue)
            {
                Rect s = SimulatedNormalizedSafeArea.Value;
                float xMin = Mathf.Clamp01(s.xMin);
                float yMin = Mathf.Clamp01(s.yMin);
                float xMax = Mathf.Clamp(s.xMax, xMin + 0.1f, 1f);
                float yMax = Mathf.Clamp(s.yMax, yMin + 0.1f, 1f);
                return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            }
            if (Screen.width <= 0 || Screen.height <= 0) return new Rect(0f, 0f, 1f, 1f);
            Rect safe = Screen.safeArea;
            return Rect.MinMaxRect(safe.xMin / Screen.width, safe.yMin / Screen.height, safe.xMax / Screen.width, safe.yMax / Screen.height);
        }

        public void ApplySafeArea()
        {
            if (_rt == null || Screen.width <= 0 || Screen.height <= 0) return;

            _lastSafeArea = Screen.safeArea;
            _lastSimulatedOverride = SimulatedNormalizedSafeArea;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);

            Rect norm = GetEffectiveNormalizedSafeArea();
            _rt.anchorMin = new Vector2(norm.xMin, norm.yMin);
            _rt.anchorMax = new Vector2(norm.xMax, norm.yMax);
            _rt.offsetMin = Vector2.zero;
            _rt.offsetMax = Vector2.zero;
        }
    }
}
