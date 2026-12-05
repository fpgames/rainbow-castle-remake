using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Angled HD-2D Environmental Prop Cutout Billboard (Bushes, Flowers, Wells, Chairs, Barrels, Sacks, Tables, Signs).
    /// Shares the EXACT SAME 28-deg tilt angle, URP Lit alpha-clip lighting, and real 3D cast/receive shadows as characters!
    /// Replaces retro cutout PNGs seamlessly when formal HD-2D transparent PNG prop art drops into Resources/Retro/props/.
    /// </summary>
    [ExecuteAlways]
    public sealed class HD2DPropBillboard : MonoBehaviour
    {
        public string ResourcePath;
        public float WorldWidth = 1.0f;
        public float WorldHeight = 1.0f;
        public float TiltDegrees = 28f;
        public bool IsWalkableFoliage;

        private static readonly Dictionary<string, Material> SharedMatCache = new Dictionary<string, Material>();
        private static readonly List<HD2DPropBillboard> ActiveProps = new List<HD2DPropBillboard>(256);
        private static Mesh _unitQuad;

        private Vector3 _basePos;
        private bool _basePosCaptured;
        private float _currentZOffset;
        private float _currentSwayTilt;
        private Transform _contactShadowTf;

        public const int DecorativePropRenderQueue = (int)RenderQueue.AlphaTest;
        public const int SilhouettePropRenderQueue = (int)RenderQueue.AlphaTest + 5;

        public static bool ShouldEnableOcclusionSilhouette(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return false;
            return resourcePath.EndsWith("m2_t84", System.StringComparison.OrdinalIgnoreCase)
                || resourcePath.EndsWith("m2_t85", System.StringComparison.OrdinalIgnoreCase)
                || resourcePath.EndsWith("m3_t53", System.StringComparison.OrdinalIgnoreCase)
                || resourcePath.EndsWith("m3_t54", System.StringComparison.OrdinalIgnoreCase)
                || resourcePath.IndexOf("chest", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static int ResolvePropRenderQueue(string resourcePath)
        {
            return ShouldEnableOcclusionSilhouette(resourcePath)
                ? SilhouettePropRenderQueue
                : DecorativePropRenderQueue;
        }

        public void Initialize(string resourcePath, float width, float height, float tiltDegrees = 28f, bool isWalkableFoliage = false)
        {
            ResourcePath = resourcePath;
            WorldWidth = width;
            WorldHeight = height;
            TiltDegrees = tiltDegrees;
            IsWalkableFoliage = isWalkableFoliage;
            _basePos = transform.position;
            _basePosCaptured = true;
            _currentZOffset = 0f;
            _currentSwayTilt = 0f;
            ApplyVisuals();
        }

        private void OnEnable()
        {
            HD2DSpriteSource.OnAssetModeChanged += HandleAssetModeChanged;
            if (!ActiveProps.Contains(this)) ActiveProps.Add(this);
            if (!string.IsNullOrEmpty(ResourcePath))
            {
                if (ResourcePath.EndsWith("m2_t39", System.StringComparison.OrdinalIgnoreCase)
                    || ResourcePath.EndsWith("m2_t47", System.StringComparison.OrdinalIgnoreCase))
                {
                    IsWalkableFoliage = true;
                    WorldHeight = Mathf.Min(WorldHeight, 0.72f);
                }
                else if (ResourcePath.EndsWith("m1_t39", System.StringComparison.OrdinalIgnoreCase)
                    || ResourcePath.EndsWith("m1_t46", System.StringComparison.OrdinalIgnoreCase)
                    || ResourcePath.EndsWith("m1_t47", System.StringComparison.OrdinalIgnoreCase))
                {
                    IsWalkableFoliage = true;
                }
            }
            if (!_basePosCaptured)
            {
                var p = transform.position;
                // Deterministic checkerboard micro Z-stagger so adjacent overlapping props never Z-fight
                int ix = Mathf.FloorToInt(p.x);
                int iz = Mathf.FloorToInt(p.z);
                float stagger = ((ix + iz) & 1) == 0 ? 0.015f : -0.015f;
                if (Mathf.Abs((p.z - Mathf.Floor(p.z)) - 0.5f) < 0.005f)
                {
                    p.z += stagger;
                    transform.position = p;
                }
                _basePos = p;
                _basePosCaptured = true;
            }
            if (!string.IsNullOrEmpty(ResourcePath)) ApplyVisuals();
        }

        private void OnDisable()
        {
            HD2DSpriteSource.OnAssetModeChanged -= HandleAssetModeChanged;
            ActiveProps.Remove(this);
        }

        private void HandleAssetModeChanged(bool _)
        {
            if (!string.IsNullOrEmpty(ResourcePath)) ApplyVisuals();
        }

        /// <summary>
        /// Guarantees zero coplanar Z-fighting whenever a character walks onto or past an angled 28-deg prop.
        /// Also adds subtle natural rustle/sway when walking through walkable flowerbeds.
        /// </summary>
        public static void ResolveOverlapWith(Vector3 subjectPos)
        {
            const float minZGap = 0.09f;
            float dt = Time.deltaTime;
            float lerpT = Mathf.Clamp01(dt * 24f);

            for (int i = ActiveProps.Count - 1; i >= 0; i--)
            {
                var p = ActiveProps[i];
                if (p == null)
                {
                    ActiveProps.RemoveAt(i);
                    continue;
                }
                if (!p._basePosCaptured)
                {
                    p._basePos = p.transform.position;
                    p._basePosCaptured = true;
                }

                float dx = subjectPos.x - p._basePos.x;
                float dz = subjectPos.z - p._basePos.z;
                float halfSpanX = p.WorldWidth * 0.5f + 0.58f;

                float targetZOffset = 0f;
                float targetSway = 0f;

                if (Mathf.Abs(dx) < halfSpanX && Mathf.Abs(dz) < minZGap)
                {
                    // Exact gap algebra: propZ - heroZ == targetZOffset - dz == ±minZGap
                    if (p.IsWalkableFoliage)
                    {
                        // Walkable flowers stay cleanly behind hero's feet when stepped on + gently sway
                        targetZOffset = dz <= 0.035f ? (dz + minZGap) : (dz - minZGap);
                        targetSway = 10f;
                    }
                    else
                    {
                        targetZOffset = dz <= 0.0f ? (dz + minZGap) : (dz - minZGap);
                    }
                }

                if (Mathf.Abs(targetZOffset - p._currentZOffset) > 0.0005f || Mathf.Abs(targetSway - p._currentSwayTilt) > 0.05f)
                {
                    // Snap Z-separation immediately when entering the coplanar danger zone so not even 1 frame flickers
                    p._currentZOffset = Mathf.Abs(targetZOffset) > 0.001f
                        ? targetZOffset
                        : Mathf.Lerp(p._currentZOffset, 0f, lerpT);
                    p._currentSwayTilt = Mathf.Lerp(p._currentSwayTilt, targetSway, Mathf.Clamp01(dt * 14f));

                    p.transform.position = new Vector3(p._basePos.x, p._basePos.y, p._basePos.z + p._currentZOffset);
                    p.transform.rotation = Quaternion.Euler(p.TiltDegrees + p._currentSwayTilt, 0f, 0f);
                    p.UpdateContactShadowPose();
                }
            }
        }

        private void ApplyVisuals()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf == null) mf = gameObject.AddComponent<MeshFilter>();
            var mr = GetComponent<MeshRenderer>();
            if (mr == null) mr = gameObject.AddComponent<MeshRenderer>();

            if (_unitQuad == null)
            {
                _unitQuad = new Mesh { name = "HD2D_UnitPropQuad" };
                _unitQuad.vertices = new[]
                {
                    new Vector3(-0.5f, 0f, 0f),
                    new Vector3( 0.5f, 0f, 0f),
                    new Vector3( 0.5f, 1f, 0f),
                    new Vector3(-0.5f, 1f, 0f),
                };
                _unitQuad.normals = new[]
                {
                    new Vector3(0f, 0.42f, -0.907f),
                    new Vector3(0f, 0.42f, -0.907f),
                    new Vector3(0f, 0.42f, -0.907f),
                    new Vector3(0f, 0.42f, -0.907f),
                };
                _unitQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                _unitQuad.uv = new[]
                {
                    new Vector2(0.005f, 0.005f),
                    new Vector2(0.995f, 0.005f),
                    new Vector2(0.995f, 0.995f),
                    new Vector2(0.005f, 0.995f),
                };
            }
            mf.sharedMesh = _unitQuad;

            string matKey = (HD2DSpriteSource.UseHDAssets ? "HD:" : "RETRO:") + ResourcePath;
            if (!SharedMatCache.TryGetValue(matKey, out var mat) || mat == null)
            {
                var tex = HD2DSpriteSource.LoadProp(ResourcePath);
                var nrm = HD2DSpriteSource.LoadPropNormal(ResourcePath);
                var shader = Shader.Find("RainbowEngine/NeoPixelSpriteLit")
                    ?? Resources.Load<Shader>("Shaders/NeoPixelSpriteLit")
                    ?? Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Standard");
                mat = new Material(shader) { name = $"NeoPixel_PropMat_{matKey}" };
                bool isPainterlyBattleArt = !string.IsNullOrEmpty(ResourcePath) && ResourcePath.StartsWith("BattleArt/", System.StringComparison.Ordinal);
                if (tex != null)
                {
                    tex.filterMode = isPainterlyBattleArt ? FilterMode.Bilinear : FilterMode.Point;
                    mat.SetTexture("_BaseMap", tex);
                }
                if (mat.HasProperty("_HasNormalMap"))
                {
                    if (nrm != null)
                    {
                        mat.SetTexture("_NormalMap", nrm);
                        mat.SetFloat("_HasNormalMap", 1f);
                        mat.SetFloat("_NormalStrength", isPainterlyBattleArt ? 0.78f : 0.85f);
                    }
                    else
                    {
                        mat.SetFloat("_HasNormalMap", 0f);
                    }
                    // Luminous crystals & braziers get crisper specular/rim catch!
                    bool isGlowingProp = !string.IsNullOrEmpty(ResourcePath) &&
                        (ResourcePath.Contains("crystal") || ResourcePath.Contains("brazier"));
                    mat.SetFloat("_RimStrength", isGlowingProp ? 0.34f : 0.24f);
                    mat.SetFloat("_SpecStrength", isGlowingProp ? 0.34f : 0.18f);
                    mat.SetFloat("_AmbientLift", isGlowingProp ? 0.14f : 0.03f);
                }
                mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.42f);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                bool enableSil = ShouldEnableOcclusionSilhouette(ResourcePath);
                if (mat.HasProperty("_OcclusionSilhouette"))
                    mat.SetFloat("_OcclusionSilhouette", enableSil ? 1f : 0f);
                if (mat.HasProperty("_CharacterStencilWrite"))
                    mat.SetFloat("_CharacterStencilWrite", 0f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = ResolvePropRenderQueue(ResourcePath);
                SharedMatCache[matKey] = mat;
            }
            else
            {
                bool enableSil = ShouldEnableOcclusionSilhouette(ResourcePath);
                if (mat.HasProperty("_OcclusionSilhouette"))
                    mat.SetFloat("_OcclusionSilhouette", enableSil ? 1f : 0f);
                if (mat.HasProperty("_CharacterStencilWrite"))
                    mat.SetFloat("_CharacterStencilWrite", 0f);
                mat.renderQueue = ResolvePropRenderQueue(ResourcePath);
            }

            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.TwoSided;
            mr.receiveShadows = true;

            transform.localScale = new Vector3(WorldWidth, WorldHeight, 1f);
            transform.rotation = Quaternion.Euler(TiltDegrees, 0f, 0f);
            EnsureContactShadow();
        }

        private void EnsureContactShadow()
        {
            bool isBattleBackdrop = !string.IsNullOrEmpty(ResourcePath)
                && ResourcePath.StartsWith("BattleArt/", System.StringComparison.Ordinal);
            bool shouldShow = !IsWalkableFoliage && !isBattleBackdrop;
            if (!shouldShow)
            {
                if (_contactShadowTf != null) _contactShadowTf.gameObject.SetActive(false);
                return;
            }

            if (_contactShadowTf == null)
            {
                var existing = transform.Find("NeoPixel_PropContactShadow");
                if (existing != null)
                {
                    _contactShadowTf = existing;
                }
                else
                {
                    var sh = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    sh.name = "NeoPixel_PropContactShadow";
                    sh.transform.SetParent(transform, false);
                    var col = sh.GetComponent<Collider>();
                    if (col != null)
                    {
                        if (Application.isPlaying) Destroy(col);
                        else DestroyImmediate(col);
                    }
                    var smr = sh.GetComponent<MeshRenderer>();
                    if (smr != null)
                    {
                        smr.sharedMaterial = HD2DBillboardSprite.GetSharedContactShadowMaterial();
                        smr.shadowCastingMode = ShadowCastingMode.Off;
                        smr.receiveShadows = false;
                    }
                    _contactShadowTf = sh.transform;
                }
            }

            _contactShadowTf.gameObject.SetActive(true);
            float sx = Mathf.Clamp(WorldWidth * 0.96f, 0.56f, 2.05f);
            float sz = Mathf.Clamp(WorldWidth * 0.58f, 0.42f, 0.96f);
            // Counteract parent localScale so shadow quad keeps crisp world-space oval footprint
            float invX = WorldWidth > 0.01f ? (1f / WorldWidth) : 1f;
            float invY = WorldHeight > 0.01f ? (1f / WorldHeight) : 1f;
            _contactShadowTf.localScale = new Vector3(sx * invX, sz * invY, 1f);
            UpdateContactShadowPose();
        }

        private void UpdateContactShadowPose()
        {
            if (_contactShadowTf == null || !_contactShadowTf.gameObject.activeSelf) return;
            _contactShadowTf.rotation = Quaternion.Euler(90f, 0f, 0f);
            _contactShadowTf.position = new Vector3(transform.position.x, transform.position.y + 0.014f, transform.position.z + 0.03f);
        }
    }
}
