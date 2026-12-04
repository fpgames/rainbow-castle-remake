using UnityEngine;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Hot-swaps the active extruded map mesh's tileset texture between HD/mappic/{id}
    /// and Retro/mappic/{id} whenever HD2DSpriteSource.UseHDAssets toggles at runtime.
    /// </summary>
    [ExecuteAlways]
    public sealed class HD2DMapTilesetSwitcher : MonoBehaviour
    {
        public int MappicId;
        private Material _material;

        public void Initialize(int mappicId, Material material)
        {
            MappicId = mappicId;
            _material = material;
            ApplyTexture();
        }

        private void OnEnable()
        {
            HD2DSpriteSource.OnAssetModeChanged += HandleAssetModeChanged;
            if (_material == null)
            {
                var mr = GetComponent<MeshRenderer>();
                if (mr != null) _material = mr.sharedMaterial;
            }
            if (MappicId > 0) ApplyTexture();
        }

        private void OnDisable()
        {
            HD2DSpriteSource.OnAssetModeChanged -= HandleAssetModeChanged;
        }

        private void HandleAssetModeChanged(bool _)
        {
            ApplyTexture();
        }

        private void ApplyTexture()
        {
            if (_material == null || MappicId <= 0) return;
            var tex = HD2DSpriteSource.LoadMappic(MappicId);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                _material.SetTexture("_BaseMap", tex);
            }
            if (_material.HasProperty("_HasNormalMap"))
            {
                var nrm = HD2DSpriteSource.LoadMappicNormal(MappicId);
                if (nrm != null)
                {
                    _material.SetTexture("_NormalMap", nrm);
                    _material.SetFloat("_HasNormalMap", 1f);
                }
                else
                {
                    _material.SetFloat("_HasNormalMap", 0f);
                }
            }
        }
    }
}
