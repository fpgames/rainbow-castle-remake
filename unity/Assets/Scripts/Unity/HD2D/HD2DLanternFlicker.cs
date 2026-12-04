using UnityEngine;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Subtle organic breathing flicker for warm lanterns, torches, and rainbow crystal beacons.
    /// Optionally breathes a paired visible glow orb in sync with the Point Light.
    /// </summary>
    public sealed class HD2DLanternFlicker : MonoBehaviour
    {
        public float BaseIntensity = 1.4f;
        public float Amplitude = 0.05f;
        public float Speed = 2.4f;
        public float PhaseOffset = 0f;
        public Transform GlowOrb;
        public Vector3 GlowOrbBaseScale = Vector3.one;

        private Light _light;

        private void Awake()
        {
            _light = GetComponent<Light>();
            if (_light != null && BaseIntensity <= 0.01f)
                BaseIntensity = _light.intensity;
            if (GlowOrb != null && GlowOrbBaseScale == Vector3.one)
                GlowOrbBaseScale = GlowOrb.localScale;
        }

        private void Update()
        {
            float t = Time.time * Speed + PhaseOffset;
            float wave = Mathf.Sin(t) * 0.65f + Mathf.Sin(t * 2.37f + 1.1f) * 0.35f;
            if (_light != null)
            {
                _light.intensity = Mathf.Max(0.1f, BaseIntensity * (1f + wave * Amplitude));
            }
            if (GlowOrb != null)
            {
                float s = 1f + wave * Mathf.Min(0.12f, Amplitude * 0.9f);
                GlowOrb.localScale = GlowOrbBaseScale * s;
            }
        }
    }
}
