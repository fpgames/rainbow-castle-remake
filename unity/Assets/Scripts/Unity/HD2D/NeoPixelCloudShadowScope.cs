using UnityEngine;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Scene-level Sword of Convallaria style drifting sunlit cloud shadow controller.
    /// Sets global shader float _NeoPixelCloudShadow (0 in interiors/caves/night/sky; ~0.16-0.24 in sunlit outdoor maps).
    /// </summary>
    [ExecuteAlways]
    public sealed class NeoPixelCloudShadowScope : MonoBehaviour
    {
        public static readonly int CloudShadowId = Shader.PropertyToID("_NeoPixelCloudShadow");

        public float CloudShadowStrength = 0f;

        private void OnEnable() => ApplyGlobal();

        public void ApplyGlobal()
        {
            Shader.SetGlobalFloat(CloudShadowId, CloudShadowStrength);
        }
    }
}
