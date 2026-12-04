using UnityEngine;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Ensures procedural ambient particle materials rebind cleanly after scene reload in EditMode & PlayMode.
    /// </summary>
    [ExecuteAlways]
    public sealed class HD2DAtmosphereBinder : MonoBehaviour
    {
        public int MaterialKind; // 0 = Additive Orb, 1 = Additive Star, 2 = Soft Petal

        private void OnEnable()
        {
            Apply();
        }

        public void Apply()
        {
            var r = GetComponent<ParticleSystemRenderer>();
            if (r == null) return;
            r.sharedMaterial = HD2DSceneAtmosphere.GetMaterialByKind(MaterialKind);
        }
    }

    /// <summary>
    /// Scene-level global sprite lighting decoupling controller.
    /// Persists _SpriteDirectLightTint, _SpriteIndirectLightTint, and _RealTimeShadowIntensity
    /// across EditMode scene reloads and PlayMode startups so NeoPixelSpriteLit always matches scene mood.
    /// </summary>
    [ExecuteAlways]
    public sealed class NeoPixelSpriteLightScope : MonoBehaviour
    {
        public static readonly int DirectTintId = Shader.PropertyToID("_SpriteDirectLightTint");
        public static readonly int IndirectTintId = Shader.PropertyToID("_SpriteIndirectLightTint");
        public static readonly int RealTimeShadowId = Shader.PropertyToID("_RealTimeShadowIntensity");

        public Vector4 DirectLightTint = new Vector4(1.42f, 1.38f, 1.32f, 0.92f);
        public Vector4 IndirectLightTint = new Vector4(0.64f, 0.66f, 0.74f, 0.90f);
        public float RealTimeShadowIntensity = 0.78f;

        private void OnEnable() => ApplyGlobals();

        public void ApplyGlobals()
        {
            Shader.SetGlobalVector(DirectTintId, DirectLightTint);
            Shader.SetGlobalVector(IndirectTintId, IndirectLightTint);
            Shader.SetGlobalFloat(RealTimeShadowId, RealTimeShadowIntensity);
        }
    }
}
