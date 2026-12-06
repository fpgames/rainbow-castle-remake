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
}
