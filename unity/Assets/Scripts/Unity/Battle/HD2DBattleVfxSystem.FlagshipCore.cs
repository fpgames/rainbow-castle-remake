using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// Flagship FF / Octopath Traveler II HD-2D Real-Time Lighting & Shader VFX Engine for 《彩虹城堡1·七彩宝石篇》.
    /// Zero flat static-PNG sticker scaling: combines procedural 3D sculptural meshes, URP screen-space refraction
    /// distortion, volumetric Tyndall beams, real-time _BattleVfxLight0/1 stage flagstone & character rim bounce,
    /// cinematic Bloom/ChromaticAberration impact breathing, and 3-layer shallow-DOF optical Bokeh + pixel sparks.
    /// </summary>
    public sealed partial class HD2DBattleVfxSystem
    {
        // Shared cinematic shaders
        private Shader _distortionShader;
        private Shader _cinematicSlashShader;
        private Shader _volBeamShader;
        private Shader _floorSealShader;
        private Shader _crispArtShader;
        private Shader _vfxScrollShader;
        private Shader _godRayShader;
        private Shader _trailShader;

        // Shared procedural 3D sculptural meshes (zero per-cast allocation)
        private Mesh _slashArcMesh;
        private Mesh _volBeamMesh;
        private Mesh _godRayConeMesh;
        private Mesh _vortexConeMesh;
        private Mesh _sphereShellMesh;

        // Shared crisp optical, hand-crafted art & particle textures / materials
        private Texture2D _pinpointStarTex;
        private Texture2D _anamorphicFlareTex;
        private Texture2D _bokehOrbTex;
        private Texture2D _trailRibbonTex;
        private Texture2D _crispRingTex;
        private Texture2D _reaperShadowTex;
        private Texture2D _reaperGlowTex;
        private Texture2D _spatialRiftTex;
        private Texture2D _prismStarCrossTex;
        private Texture2D _celestialSealTex;
        private Texture2D _meteorFallingRockTex;
        private Texture2D _thunderStormCloudTex;
        private Texture2D _thunderStormCloudLitTex;
        private Texture2D _crystalGemOrbTex;
        private Material _pinpointStarParticleMat;
        private Material _hd2dBokehParticleMat;
        private Material _sparkStreakParticleMat;
        private Material _stormMistParticleMat;
        private Material _crystalEmberParticleMat;

        // Shared AOE storm-cloud canopy coordinator so multi-target Thunder forms ONE cohesive painterly cloud bank!
        private bool _sharedThunderCanopyActive;
        private float _sharedThunderCanopyEndTime;
        private float _sharedThunderFlashPulse;
        private float _sharedThunderFlashX;
        private float _sharedThunderCloudBellyY;

        private static readonly Color[] SevenRainbowGemColors =
        {
            new Color(1.00f, 0.14f, 0.28f, 1f), // 1. Ruby Crimson
            new Color(1.00f, 0.50f, 0.08f, 1f), // 2. Amber Gold
            new Color(1.00f, 0.84f, 0.16f, 1f), // 3. Imperial Sun
            new Color(0.10f, 0.92f, 0.48f, 1f), // 4. Vivid Emerald
            new Color(0.08f, 0.86f, 1.00f, 1f), // 5. Crystal Aqua
            new Color(0.22f, 0.48f, 1.00f, 1f), // 6. Royal Sapphire
            new Color(0.74f, 0.26f, 1.00f, 1f), // 7. Deep Amethyst
        };

        private bool TryStartFlagshipUltimate3D(
            string key,
            Vector3 footWorldPos,
            Vector3 centerWorldPos,
            bool reverseDirection,
            float scaleMultiplier,
            float speedScale,
            float targetWorldHeight,
            out Coroutine routine)
        {
            int weather = WeatherIndex(key);
            if (weather >= 0)
            {
                var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
                var target = LfFindActor(stage, footWorldPos);
                routine = StartCoroutine(WeatherRoutine(weather, null, target ? new[] { target } : null,
                    speedScale, WeatherHits[weather], scaleMultiplier, stage, footWorldPos,
                    Mathf.Max(.65f, Mathf.Max(targetWorldHeight, (centerWorldPos.y-footWorldPos.y)*2)), reverseDirection));
                return true;
            }
            switch (key)
            {
                case "fire_ball":
                    routine = StartCoroutine(PlayFlagshipFireBall3DRoutine(
                        footWorldPos, centerWorldPos, reverseDirection, scaleMultiplier, speedScale, targetWorldHeight));
                    return true;
                case "fire_ring":
                    routine = StartCoroutine(PlayLivingFireTornadoRoutine(
                        footWorldPos, centerWorldPos, scaleMultiplier, speedScale));
                    return true;
                case "fire_pillar":
                    routine = StartCoroutine(PlayLivingFirePillarRoutine(
                        footWorldPos, centerWorldPos, scaleMultiplier, speedScale));
                    return true;
                case "explosion_lv1":
                    routine = StartCoroutine(PlayLivingExplosionLv1Routine(
                        footWorldPos, centerWorldPos, scaleMultiplier, speedScale));
                    return true;
                case "explosion":
                    routine = StartCoroutine(PlayLivingExplosionLv2Routine(
                        footWorldPos, centerWorldPos, scaleMultiplier, speedScale));
                    return true;
                case "mega_explosion":
                    routine = StartCoroutine(PlayLivingMegaExplosionRoutine(
                        footWorldPos, centerWorldPos, scaleMultiplier, speedScale));
                    return true;
                case "meteor":
                    routine = StartCoroutine(PlayFlagshipMeteor3DRoutine(
                        footWorldPos, centerWorldPos, reverseDirection, scaleMultiplier, speedScale, targetWorldHeight));
                    return true;
                case "slash":
                    routine = StartCoroutine(PlayFlagshipSlash3DRoutine(
                        footWorldPos, centerWorldPos, reverseDirection, scaleMultiplier, speedScale, targetWorldHeight));
                    return true;
                case "elf_arrow":
                    routine = StartCoroutine(PlayFlagshipElfArrow3DRoutine(
                        footWorldPos, centerWorldPos, reverseDirection, scaleMultiplier, speedScale, targetWorldHeight));
                    return true;
                case "dark":
                    routine = StartCoroutine(PlayDarkSingularityUltimate3DRoutine(
                        footWorldPos, centerWorldPos, scaleMultiplier, speedScale, targetWorldHeight));
                    return true;
                case "rainbow_nova":
                    routine = StartCoroutine(PlayRainbowNovaUltimate3DRoutine(
                        footWorldPos, centerWorldPos, scaleMultiplier, speedScale, targetWorldHeight));
                    return true;
                default:
                    routine = null;
                    return false;
            }
        }

        private static bool TryGetFlagshipUltimate3DDuration(string key, out float duration)
        {
            int weather = WeatherIndex(key);
            if (weather >= 0) { duration = WeatherDurations[weather]; return true; }
            switch (key)
            {
                case "fire_ball": duration = 0.86f; return true;
                case "fire_ring": duration = 1.16f; return true;
                case "fire_pillar": duration = 1.42f; return true;
                case "explosion_lv1": duration = 0.98f; return true;
                case "explosion": duration = 1.28f; return true;
                case "mega_explosion": duration = 1.92f; return true;
                case "meteor": duration = 1.48f; return true;
                case "slash": duration = 0.68f; return true;
                case "elf_arrow": duration = 0.64f; return true;
                case "dark": duration = 2.24f; return true;
                case "rainbow_nova": duration = 2.26f; return true;
                default: duration = 0f; return false;
            }
        }

        private static Shader FindOrLoadShader(string shaderName, string resourceName, Shader fallback)
        {
            Shader s = Shader.Find(shaderName);
            if (s != null) return s;
            s = Resources.Load<Shader>("Shaders/" + resourceName);
            return s != null ? s : fallback;
        }

        private void EnsureUltimate3DResources()
        {
            EnsureSharedResources();
            Shader unlitFallback = _vfxBillboardShader
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");

            if (_distortionShader == null)
                _distortionShader = FindOrLoadShader("RainbowEngine/HD2DVfxDistortion", "HD2DVfxDistortion", unlitFallback);
            if (_cinematicSlashShader == null)
                _cinematicSlashShader = FindOrLoadShader("RainbowEngine/HD2DCinematicSlash", "HD2DCinematicSlash", unlitFallback);
            if (_volBeamShader == null)
                _volBeamShader = FindOrLoadShader("RainbowEngine/HD2DVolumetricBeam", "HD2DVolumetricBeam", unlitFallback);
            if (_floorSealShader == null)
                _floorSealShader = FindOrLoadShader("RainbowEngine/HD2DFloorLightingSeal", "HD2DFloorLightingSeal", unlitFallback);
            if (_crispArtShader == null)
                _crispArtShader = FindOrLoadShader("RainbowEngine/HD2DCrispArtVfx", "HD2DCrispArtVfx", unlitFallback);
            if (_vfxScrollShader == null)
                _vfxScrollShader = FindOrLoadShader("RainbowEngine/OctopathVfxScroll", "OctopathVfxScroll", unlitFallback);
            if (_godRayShader == null)
                _godRayShader = FindOrLoadShader("RainbowEngine/NeoPixelGodRay", "NeoPixelGodRay", unlitFallback);
            if (_trailShader == null)
                _trailShader = FindOrLoadShader("RainbowEngine/NeoPixelVfxTrail", "NeoPixelVfxTrail", unlitFallback);

            if (_slashArcMesh == null) _slashArcMesh = Build3DSlashArcMesh(36, 0.30f, 1.0f, 224f, 0.20f);
            if (_volBeamMesh == null) _volBeamMesh = Build3DCylinderFrustumMesh(28, 1.0f, 0.56f, 1.0f);
            if (_godRayConeMesh == null) _godRayConeMesh = Build3DCylinderFrustumMesh(36, 1.58f, 0.16f, 1.0f);
            if (_vortexConeMesh == null) _vortexConeMesh = Build3DVortexConeMesh(28, 8, 0.42f, 1.25f, 1.0f);
            if (_sphereShellMesh == null) _sphereShellMesh = Build3DSphereShellMesh(16, 12);

            if (_pinpointStarTex == null) _pinpointStarTex = BuildOptical4PointStarTexture(512);
            if (_anamorphicFlareTex == null) _anamorphicFlareTex = BuildAnamorphicFlareTexture(256, 64);
            if (_bokehOrbTex == null) _bokehOrbTex = BuildOpticalBokehTexture(128);
            if (_trailRibbonTex == null) _trailRibbonTex = BuildSilkyTrailRibbonTexture(128, 32);
            if (_crispRingTex == null) _crispRingTex = BuildCrispEnergyRingTexture(512);
            if (_crystalGemOrbTex == null) _crystalGemOrbTex = BuildCrispCrystalGemTexture(512);

            if (_reaperShadowTex == null) _reaperShadowTex = LoadCrispArtTexture("VFX/Particles/ult_reaper_shadow_1024");
            if (_reaperGlowTex == null) _reaperGlowTex = LoadCrispArtTexture("VFX/Particles/ult_reaper_glow_1024");
            if (_spatialRiftTex == null) _spatialRiftTex = LoadCrispArtTexture("VFX/Particles/ult_void_spatial_rift_1024");
            if (_prismStarCrossTex == null) _prismStarCrossTex = LoadCrispArtTexture("VFX/Particles/ult_ff_prism_starburst_soft_1024")
                                                               ?? LoadCrispArtTexture("VFX/Particles/ult_prism_star_cross_1024");
            if (_celestialSealTex == null) _celestialSealTex = LoadCrispArtTexture("VFX/FloorDecals/floor_rune_celestial");
            if (_meteorFallingRockTex == null) _meteorFallingRockTex = LoadCrispArtTexture("VFX/Particles/vfx_meteor_falling_rock_1024");
            if (_thunderStormCloudTex == null) _thunderStormCloudTex = LoadCrispArtTexture("VFX/Particles/vfx_thunder_storm_cloud_1024");
            if (_thunderStormCloudLitTex == null) _thunderStormCloudLitTex = LoadCrispArtTexture("VFX/Particles/vfx_thunder_storm_cloud_lit_1024");

            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (_pinpointStarParticleMat == null)
            {
                _pinpointStarParticleMat = CreateAdditiveParticleMat(particleShader, "HD2D_PinpointStarParticle", _pinpointStarTex, (int)RenderQueue.Transparent + 36);
            }
            if (_hd2dBokehParticleMat == null)
            {
                _hd2dBokehParticleMat = CreateAdditiveParticleMat(particleShader, "HD2D_OpticalBokehParticle", _bokehOrbTex, (int)RenderQueue.Transparent + 35);
            }
            if (_sparkStreakParticleMat == null)
            {
                _sparkStreakParticleMat = CreateAdditiveParticleMat(particleShader, "HD2D_SparkStreakParticle", _anamorphicFlareTex, (int)RenderQueue.Transparent + 37);
            }
            if (_stormMistParticleMat == null)
            {
                var mistTex = _thunderStormCloudTex != null ? _thunderStormCloudTex : _bokehOrbTex;
                _stormMistParticleMat = CreateAlphaParticleMat(particleShader, "HD2D_StormCloudMistParticle", mistTex, (int)RenderQueue.Transparent + 34);
            }
            if (_crystalEmberParticleMat == null && _crystalGemOrbTex != null)
            {
                _crystalEmberParticleMat = CreateAdditiveParticleMat(particleShader, "HD2D_CrystalEmberShardParticle", _crystalGemOrbTex, (int)RenderQueue.Transparent + 40);
            }
        }

        private static Material CreateAlphaParticleMat(Shader particleShader, string matName, Texture2D tex, int queue)
        {
            var mat = new Material(particleShader) { name = matName };
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f); // AlphaBlend
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = queue;
            return mat;
        }

        private static Material CreateAdditiveParticleMat(Shader particleShader, string matName, Texture2D tex, int queue)
        {
            var mat = new Material(particleShader) { name = matName };
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = queue;
            return mat;
        }

        private Material CreateVfxQuadMaterial(Texture2D tex, Color color, bool additive, int renderQueue, CompareFunction zTest = CompareFunction.Always)
        {
            Shader sh = _vfxBillboardShader ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZTest")) mat.SetFloat("_ZTest", (float)zTest);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private Material CreateTrailMaterial(Color hdrTint, float scrollSpeed, float dissolveStrength, float coreBoost, int renderQueue)
        {
            var mat = new Material(_trailShader);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _trailRibbonTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrTint);
            if (mat.HasProperty("_ScrollSpeed")) mat.SetFloat("_ScrollSpeed", scrollSpeed);
            if (mat.HasProperty("_DissolveStrength")) mat.SetFloat("_DissolveStrength", dissolveStrength);
            if (mat.HasProperty("_CoreBoost")) mat.SetFloat("_CoreBoost", coreBoost);
            if (mat.HasProperty("_ZTest")) mat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private Material CreateDistortionMaterial(int mode, Color edgeHdr, Color coreHdr, float distortStrength, float chromSplit, int renderQueue)
        {
            var mat = new Material(_distortionShader);
            mat.SetFloat("_Mode", mode);
            mat.SetFloat("_DistortStrength", distortStrength);
            mat.SetFloat("_ChromaticSplit", chromSplit);
            mat.SetFloat("_Progress", 0f);
            mat.SetFloat("_OpenAmount", 0f);
            mat.SetFloat("_PinchFlash", 0f);
            mat.SetFloat("_RingThickness", 0.13f);
            mat.SetColor("_EdgeColor", edgeHdr);
            mat.SetColor("_CoreColor", coreHdr);
            mat.SetColor("_VoidColor", new Color(0.012f, 0.004f, 0.022f, 1f));
            mat.SetFloat("_Intensity", 0f);
            mat.SetFloat("_PixelGrid", 96f);
            mat.SetFloat("_ZTest", (float)CompareFunction.Always);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private Material CreateCinematicSlashMaterial(Color coreHdr, Color trailHdr, Color outerHdr, bool darkReaperMode, int renderQueue)
        {
            var mat = new Material(_cinematicSlashShader);
            mat.SetColor("_CoreColor", coreHdr);
            mat.SetColor("_TrailColor", trailHdr);
            mat.SetColor("_OuterColor", outerHdr);
            mat.SetColor("_DarkColor", new Color(0.018f, 0.005f, 0.032f, 1f));
            mat.SetFloat("_DarkCoreStrength", darkReaperMode ? 1f : 0f);
            mat.SetFloat("_Progress", 0f);
            mat.SetFloat("_ArcLength", darkReaperMode ? 0.70f : 0.60f);
            mat.SetFloat("_Intensity", 0f);
            mat.SetFloat("_PixelGrid", 64f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(darkReaperMode ? BlendMode.OneMinusSrcAlpha : BlendMode.One));
            mat.SetFloat("_ZTest", (float)CompareFunction.Always);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private Material CreateVolumetricBeamMaterial(Color mainHdr, Color coreHdr, float prismSpread, float prismPhase, float scrollSpeed, int renderQueue)
        {
            var mat = new Material(_volBeamShader);
            mat.SetColor("_MainColor", mainHdr);
            mat.SetColor("_CoreColor", coreHdr);
            mat.SetFloat("_PrismSpread", prismSpread);
            mat.SetFloat("_PrismPhase", prismPhase);
            mat.SetFloat("_FresnelPower", 1.85f);
            mat.SetFloat("_ScrollSpeed", scrollSpeed);
            mat.SetFloat("_StrandDensity", 7.8f);
            mat.SetFloat("_SoftDepthFade", 0.68f);
            mat.SetFloat("_Intensity", 0f);
            mat.SetFloat("_PixelGrid", 0f);
            mat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private static Texture2D LoadCrispArtTexture(string resourcePath)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Bilinear;
                tex.anisoLevel = 8;
                tex.mipMapBias = -1.25f;
            }
            return tex;
        }

        private Material CreateCrispArtMaterial(
            Texture2D tex, Color baseColor, Color edgeColor, int revealMode, bool additive,
            float sharpen, float chromaBoost, int renderQueue, CompareFunction zTest = CompareFunction.Always)
        {
            var mat = new Material(_crispArtShader);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_EdgeColor", edgeColor);
            mat.SetFloat("_RevealMode", revealMode);
            mat.SetFloat("_Reveal", 1.25f);
            mat.SetFloat("_Dissolve", 0f);
            mat.SetFloat("_EdgeWidth", 0.085f);
            mat.SetFloat("_ShimmerAmp", 0.18f);
            mat.SetFloat("_ShimmerSpeed", 3.4f);
            mat.SetFloat("_Sharpen", sharpen);
            mat.SetFloat("_ChromaBoost", chromaBoost);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZTest", (float)zTest);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private Material CreateFloorSealMaterial(int style, Color mainHdr, Color accentHdr, float rotSpeed, float prismMode, int renderQueue)
        {
            var mat = new Material(_floorSealShader);
            mat.SetFloat("_Style", style);
            mat.SetColor("_MainColor", mainHdr);
            mat.SetColor("_AccentColor", accentHdr);
            mat.SetFloat("_Progress", 0f);
            mat.SetFloat("_RotSpeed", rotSpeed);
            mat.SetFloat("_Intensity", 0f);
            mat.SetFloat("_PrismMode", prismMode);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private Material CreateVfxScrollMaterial(Color coreHdr, Color mainHdr, Color rimHdr, Vector4 noiseScale, Vector4 scrollSpeed, bool additive, int renderQueue)
        {
            var mat = new Material(_vfxScrollShader);
            mat.SetColor("_CoreColor", coreHdr);
            mat.SetColor("_MainColor", mainHdr);
            mat.SetColor("_RimColor", rimHdr);
            mat.SetVector("_NoiseScale", noiseScale);
            mat.SetVector("_ScrollSpeed", scrollSpeed);
            mat.SetFloat("_Dissolve", 0.16f);
            mat.SetFloat("_FresnelPower", 1.55f);
            mat.SetFloat("_FresnelInvert", 0f);
            mat.SetVector("_EdgeFade", new Vector4(0.16f, 0.24f, 0.0f, 1.0f));
            mat.SetFloat("_PixelGrid", 52f);
            mat.SetFloat("_CelBands", 5f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.renderQueue = renderQueue;
            return mat;
        }

        private static Transform CreateMeshLayer(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        private Transform CreateQuadLayer(Transform parent, string name, Material mat, Vector3 localPos, Quaternion localRot, Vector3 localScale)
            => CreateMeshLayer(parent, name, _quadMesh, mat, localPos, localRot, localScale);

        private static ParticleSystem CreateConfiguredParticleSystem(
            Transform parent, string name, Vector3 localPos, Material mat, out ParticleSystemRenderer psr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private static Quaternion GetCameraFacingRotation(Vector3 worldPos)
        {
            Camera cam = Camera.main;
            if (cam != null) return cam.transform.rotation;
            return Quaternion.Euler(17f, 0f, 0f);
        }

        // =========================================================================
        // PROCEDURAL 3D SCULPTURAL MESH BUILDERS
        // =========================================================================

        private static Mesh Build3DSlashArcMesh(int segments, float innerR, float outerR, float sweepDeg, float zBend)
        {
            var mesh = new Mesh { name = "HD2D_3DSlashArcMesh" };
            int vCount = (segments + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var norms = new Vector3[vCount];
            var tris = new int[segments * 6];
            float startRad = -sweepDeg * 0.5f * Mathf.Deg2Rad;
            float spanRad = sweepDeg * Mathf.Deg2Rad;

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float ang = startRad + u * spanRad;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                float zArc = -Mathf.Sin(u * Mathf.PI) * zBend;
                // Slightly widen the blade body around the middle of the arc for sculptural crescent weight
                float swell = 0.72f + 0.28f * Mathf.Sin(u * Mathf.PI);
                float rIn = Mathf.Lerp(outerR * 0.78f, innerR, swell);

                int vi = i * 2;
                verts[vi] = new Vector3(c * rIn, s * rIn, zArc * 0.5f);
                verts[vi + 1] = new Vector3(c * outerR, s * outerR, zArc);
                uvs[vi] = new Vector2(u, 0f);
                uvs[vi + 1] = new Vector2(u, 1f);
                norms[vi] = new Vector3(0f, 0f, -1f);
                norms[vi + 1] = new Vector3(0f, 0f, -1f);

                if (i < segments)
                {
                    int ti = i * 6;
                    tris[ti] = vi; tris[ti + 1] = vi + 1; tris[ti + 2] = vi + 2;
                    tris[ti + 3] = vi + 1; tris[ti + 4] = vi + 3; tris[ti + 5] = vi + 2;
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh Build3DCylinderFrustumMesh(int radialSegs, float bottomR, float topR, float height)
        {
            var mesh = new Mesh { name = "HD2D_VolumetricBeamMesh" };
            int vCount = (radialSegs + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var norms = new Vector3[vCount];
            var tris = new int[radialSegs * 6];

            for (int i = 0; i <= radialSegs; i++)
            {
                float u = i / (float)radialSegs;
                float ang = u * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                Vector3 n = new Vector3(c, 0f, s).normalized;

                int vi = i * 2;
                verts[vi] = new Vector3(c * bottomR, 0f, s * bottomR);
                verts[vi + 1] = new Vector3(c * topR, height, s * topR);
                uvs[vi] = new Vector2(u, 0f);
                uvs[vi + 1] = new Vector2(u, 1f);
                norms[vi] = n;
                norms[vi + 1] = n;

                if (i < radialSegs)
                {
                    int ti = i * 6;
                    tris[ti] = vi; tris[ti + 1] = vi + 2; tris[ti + 2] = vi + 1;
                    tris[ti + 3] = vi + 1; tris[ti + 4] = vi + 2; tris[ti + 5] = vi + 3;
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh Build3DVortexConeMesh(int radialSegs, int heightSegs, float bottomR, float topR, float height)
        {
            var mesh = new Mesh { name = "HD2D_VortexConeMesh" };
            int cols = radialSegs + 1;
            int rows = heightSegs + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var norms = new Vector3[cols * rows];
            var tris = new int[radialSegs * heightSegs * 6];

            for (int r = 0; r < rows; r++)
            {
                float v = r / (float)heightSegs;
                float radius = Mathf.Lerp(bottomR, topR, Mathf.Pow(v, 0.78f)) * (1f + 0.10f * Mathf.Sin(v * Mathf.PI));
                float y = v * height;
                for (int c = 0; c < cols; c++)
                {
                    float u = c / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);
                    int idx = r * cols + c;
                    verts[idx] = new Vector3(ca * radius, y, sa * radius);
                    uvs[idx] = new Vector2(u, v);
                    norms[idx] = new Vector3(ca, 0.15f, sa).normalized;
                }
            }
            int ti = 0;
            for (int r = 0; r < heightSegs; r++)
            {
                for (int c = 0; c < radialSegs; c++)
                {
                    int a = r * cols + c;
                    int b = a + 1;
                    int d = (r + 1) * cols + c;
                    int e = d + 1;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = d;
                    tris[ti++] = b; tris[ti++] = e; tris[ti++] = d;
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh Build3DSphereShellMesh(int lonSegs, int latSegs)
        {
            var mesh = new Mesh { name = "HD2D_SphereShellMesh" };
            int cols = lonSegs + 1;
            int rows = latSegs + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var norms = new Vector3[cols * rows];
            var tris = new int[lonSegs * latSegs * 6];

            for (int r = 0; r < rows; r++)
            {
                float v = r / (float)latSegs;
                float phi = v * Mathf.PI;
                float sp = Mathf.Sin(phi);
                float cp = Mathf.Cos(phi);
                for (int c = 0; c < cols; c++)
                {
                    float u = c / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 n = new Vector3(sp * Mathf.Cos(theta), cp, sp * Mathf.Sin(theta));
                    int idx = r * cols + c;
                    verts[idx] = n * 0.5f;
                    norms[idx] = n;
                    uvs[idx] = new Vector2(u, v);
                }
            }
            int ti = 0;
            for (int r = 0; r < latSegs; r++)
            {
                for (int c = 0; c < lonSegs; c++)
                {
                    int a = r * cols + c;
                    int b = a + 1;
                    int d = (r + 1) * cols + c;
                    int e = d + 1;
                    tris[ti++] = a; tris[ti++] = d; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = e;
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        // =========================================================================
        // HIGH-CRAFT PROCEDURAL OPTICAL TEXTURES (ZERO HARD PIXEL BLOCKS!)
        // =========================================================================

        /// <summary>
        /// True HLSL/GLSL smoothstep(edge0, edge1, x) returning 0..1 (unlike Unity's Mathf.SmoothStep(from, to, t)!).
        /// </summary>
        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D BuildOptical4PointStarTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false)
            {
                name = "HD2D_Optical4PointStar_Crisp",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    // Razor-sharp anime/HD-2D needle-thin 4-point specular glint (true 0.000 alpha before quad edge!)
                    float core = Mathf.Exp(-r * r * 76f);
                    float diamondHeart = Mathf.Exp(-Mathf.Pow((Mathf.Abs(nx) + Mathf.Abs(ny)) * 6.8f, 2.2f)) * 0.82f;
                    float spikeH = Mathf.Exp(-Mathf.Abs(ny) * 58f) * Mathf.Exp(-nx * nx * 4.2f);
                    float spikeV = Mathf.Exp(-Mathf.Abs(nx) * 58f) * Mathf.Exp(-ny * ny * 4.2f);
                    float diag = Mathf.Exp(-Mathf.Abs(nx + ny) * 70f) * Mathf.Exp(-r * r * 18f) * 0.34f
                               + Mathf.Exp(-Mathf.Abs(nx - ny) * 70f) * Mathf.Exp(-r * r * 18f) * 0.34f;
                    float edgeFade = SmoothStep01(0.96f, 0.56f, r);
                    float a = Mathf.Clamp01((core * 1.02f + diamondHeart + (spikeH + spikeV) * 0.96f + diag) * edgeFade);
                    byte b = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, b);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildCrispCrystalGemTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false)
            {
                name = "HD2D_CrispCutCrystalGem",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float ax = Mathf.Abs(nx);
                    float ay = Mathf.Abs(ny);
                    // Pure pointed fantasy crystal diamond silhouette (true SmoothStep01 -> ZERO square backdrop!)
                    float d = ax * 1.48f + ay * 1.02f;
                    float outerMask = 1f - SmoothStep01(0.745f, 0.785f, d);
                    if (outerMask <= 0.002f)
                    {
                        px[y * size + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }

                    // Rich high-chroma 4-quadrant cut gemstone facets (deep jewel contrast, ZERO chalky white wash!)
                    float quadShade;
                    if (nx <= 0f && ny >= 0f) quadShade = 0.96f;      // Top-left crisp highlight facet
                    else if (nx > 0f && ny >= 0f) quadShade = 0.74f;  // Top-right luminous facet
                    else if (nx <= 0f && ny < 0f) quadShade = 0.58f;  // Bottom-left mid jewel facet
                    else quadShade = 0.38f;                           // Bottom-right deep jewel shadow

                    // Crisp inner crown diamond table & razor-thin sparkling facet bevel ridges
                    float innerTable = 1f - SmoothStep01(0.35f, 0.385f, d);
                    float ridgeAxis = Mathf.Exp(-Mathf.Min(ax, ay) * 80f) * 0.28f;
                    float tableEdge = Mathf.Exp(-Mathf.Pow((d - 0.368f) / 0.014f, 2f)) * 0.45f;
                    float outerRim = Mathf.Exp(-Mathf.Pow((d - 0.735f) / 0.018f, 2f)) * 0.48f;
                    float tableGlow = innerTable * (0.78f + 0.22f * Mathf.Clamp01((-nx + ny) * 1.4f + 0.25f));

                    float lum = Mathf.Clamp01(Mathf.Lerp(quadShade, tableGlow, innerTable * 0.75f) + ridgeAxis + tableEdge + outerRim);
                    byte rgb = (byte)Mathf.RoundToInt(Mathf.Lerp(95f, 245f, lum));
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(outerMask) * 255f);
                    px[y * size + x] = new Color32(rgb, rgb, rgb, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildAnamorphicFlareTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false)
            {
                name = "HD2D_AnamorphicFlare",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y + 0.5f) / h * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w * 2f - 1f;
                    float needle = Mathf.Exp(-ny * ny * 26f) * Mathf.Exp(-nx * nx * 2.2f);
                    float softHalo = Mathf.Exp(-ny * ny * 5.5f) * Mathf.Exp(-nx * nx * 4.5f) * 0.38f;
                    float core = Mathf.Exp(-(nx * nx * 16f + ny * ny * 10f)) * 0.85f;
                    float edge = SmoothStep01(1f, 0.82f, Mathf.Abs(nx)) * SmoothStep01(1f, 0.72f, Mathf.Abs(ny));
                    float a = Mathf.Clamp01((needle + softHalo + core) * edge);
                    byte b = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * w + x] = new Color32(255, 255, 255, b);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildOpticalBokehTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false)
            {
                name = "HD2D_OpticalBokeh",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    // Authentic cinema shallow-DOF bokeh: creamy Gaussian interior + delicate optical outer lens rim
                    float body = Mathf.Exp(-r * r * 3.8f) * 0.72f;
                    float rim = Mathf.Exp(-Mathf.Pow((r - 0.64f) / 0.13f, 2f)) * 0.36f;
                    float falloff = SmoothStep01(0.98f, 0.62f, r);
                    float a = Mathf.Clamp01((body + rim) * falloff);
                    byte b = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, b);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildSilkyTrailRibbonTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false)
            {
                name = "HD2D_SilkyTrailRibbon",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y + 0.5f) / h * 2f - 1f;
                float vMask = Mathf.Exp(-ny * ny * 5.2f);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float headTail = SmoothStep01(0f, 0.12f, u) * SmoothStep01(1f, 0.08f, u);
                    float silk = 0.80f + 0.20f * Mathf.Sin(u * 24f + ny * 4f);
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(vMask * headTail * silk) * 255f);
                    px[y * w + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildCrispEnergyRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false)
            {
                name = "HD2D_CrispEnergyRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);
                    // Razor-sharp 512px dual-hairline cel-magic geometric ring (ZERO blurry foggy innerVeil!)
                    float outerHairline = Mathf.Exp(-Mathf.Pow((r - 0.865f) / 0.0085f, 2f));
                    float innerHairline = Mathf.Exp(-Mathf.Pow((r - 0.775f) / 0.0065f, 2f)) * 0.68f;
                    float runeTicks = Mathf.Exp(-Mathf.Pow((r - 0.820f) / 0.022f, 2f)) * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ang * 14f)), 8f) * 0.55f;
                    float arcMod = 0.84f + 0.16f * Mathf.Cos(ang * 7f);
                    float a = Mathf.Clamp01((outerHairline + innerHairline + runeTicks) * arcMod * SmoothStep01(0.985f, 0.91f, r));
                    byte b = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, b);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static void PopulateJaggedLightningArc(LineRenderer lr, Vector3 topPos, Vector3 botPos, float jitterAmp, int segs, float seed)
        {
            lr.positionCount = segs + 1;
            Vector3 axis = botPos - topPos;
            Vector3 right = Vector3.Cross(axis.normalized, Vector3.forward);
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;
            right.Normalize();
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                Vector3 p = Vector3.Lerp(topPos, botPos, u);
                if (i > 0 && i < segs)
                {
                    float env = Mathf.Sin(u * Mathf.PI);
                    float n1 = Mathf.PerlinNoise(u * 6.5f + seed, seed * 1.37f) * 2f - 1f;
                    float n2 = Mathf.PerlinNoise(seed * 2.13f, u * 7.2f + seed) * 2f - 1f;
                    p += right * (n1 * jitterAmp * env) + Vector3.forward * (n2 * jitterAmp * 0.35f * env);
                }
                lr.SetPosition(i, p);
            }
        }


        // =========================================================================
        // CRISP HAND-PAINTED FLIPBOOK HELPERS (Hybrid FF HD-2D Standard — Matches 05/06)
        // =========================================================================

        private static void ConfigureCrispFlipbookAsset(FlipbookAsset asset)
        {
            if (asset == null) return;
            if (asset.FrontColor != null)
            {
                asset.FrontColor.filterMode = FilterMode.Bilinear;
                asset.FrontColor.anisoLevel = 8;
                asset.FrontColor.mipMapBias = -1.25f;
            }
            if (asset.FrontGlow != null)
            {
                asset.FrontGlow.filterMode = FilterMode.Bilinear;
                asset.FrontGlow.anisoLevel = 8;
                asset.FrontGlow.mipMapBias = -1.25f;
            }
        }

        private static void ApplyFlipbookTile(Material mat, FlipbookAsset asset, int frameIdx, bool flipX)
        {
            if (mat == null || asset == null) return;
            int cols = Mathf.Max(1, asset.Columns);
            int rows = Mathf.Max(1, asset.Rows);
            int safeFrame = Mathf.Clamp(frameIdx, 0, Mathf.Max(0, asset.Frames - 1));
            float tileX = 1f / cols;
            float tileY = 1f / rows;
            int col = safeFrame % cols;
            int rowFromBottom = (rows - 1) - (safeFrame / cols);
            float offX = flipX ? (col + 1) * tileX : col * tileX;
            float offY = rowFromBottom * tileY;
            mat.SetTextureScale("_BaseMap", new Vector2(flipX ? -tileX : tileX, tileY));
            mat.SetTextureOffset("_BaseMap", new Vector2(offX, offY));
        }

        private static Vector3 ComputeFlipbookQuadOffset(FlipbookAsset asset, float worldW, float worldH, bool flipX)
        {
            float pxLocal = (flipX ? (0.5f - asset.PivotX) : (asset.PivotX - 0.5f)) * worldW;
            float pyLocal = (0.5f - asset.PivotY) * worldH;
            return new Vector3(-pxLocal, -pyLocal, 0f);
        }

        // =========================================================================
        // =========================================================================
        // 01. 丽莎 · 天降陨石 (meteor) — Pure Sky-Plunge Hand-Painted Volcanic Boulder (ZERO early blast!)
        //     -> Touchdown Camera Slam + Silky 60fps Dual-Layer Sub-Frame Crossfade Explosion
        //     + 125 Radial Blast Streaks + 85 Ground-Bouncing Lava Cinders + 65 Rising Embers + Voronoi Cracks
        // =========================================================================
        private IEnumerator PlayFlagshipMeteor3DRoutine(
            Vector3 footWorldPos, Vector3 centerWorldPos, bool reverseDirection,
            float scaleMultiplier, float speedScale, float targetWorldHeight)
        {
            EnsureUltimate3DResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier * ComputeTargetFitMultiplier(targetWorldHeight, 1.15f, 0.42f, 0.88f, 1.35f), 0.72f, 1.65f);
            float totalDur = 1.48f / spd;
            float hitAt = 0.23f / spd;

            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            if (stage != null) stage.RequestVfxArenaDim(0.62f, totalDur * 0.78f);

            var root = new GameObject("BattleVFX_Flagship_Meteor3D");
            root.transform.SetParent(transform, false);
            root.transform.position = footWorldPos;
            var ownedMats = new List<Material>(14);

            Quaternion camFacing = GetCameraFacingRotation(centerWorldPos);
            var fbAsset = GetOrLoadAsset(PackBlender, "meteor");
            ConfigureCrispFlipbookAsset(fbAsset);
            bool flipX = fbAsset != null && (reverseDirection ? !fbAsset.DefaultFlipX : fbAsset.DefaultFlipX);
            float dirSign = flipX ? -1f : 1f;

            // 1. Silky 60fps Sub-Frame Cross-Faded Hand-Painted Eruption (LayerA=floor(f), LayerB=ceil(f) -> ZERO choppy step-hold!)
            float aspect = (fbAsset != null && fbAsset.FrameH > 0) ? (float)fbAsset.FrameW / fbAsset.FrameH : 1f;
            float worldH = (fbAsset != null ? fbAsset.WorldHeight : 4.15f) * 1.06f * scl;
            float worldW = worldH * aspect;
            Vector3 baseQuadOffset = fbAsset != null
                ? ComputeFlipbookQuadOffset(fbAsset, worldW, worldH, flipX)
                : new Vector3(0f, 1.45f * scl, 0f);

            var artPivot = new GameObject("MeteorHandArt_Pivot").transform;
            artPivot.SetParent(root.transform, false);
            artPivot.localPosition = new Vector3(0f, 0f, -0.22f);
            artPivot.localRotation = camFacing;

            Material fbColorMatA = null, fbColorMatB = null, fbGlowMat = null;
            if (fbAsset != null && fbAsset.FrontColor != null)
            {
                fbColorMatA = CreateCrispArtMaterial(
                    fbAsset.FrontColor, new Color(1.12f, 1.06f, 1.00f, 0f), new Color(3.4f, 1.55f, 0.35f, 1f),
                    0, false, 0.84f, 1.22f, (int)RenderQueue.Transparent + 31, CompareFunction.Always);
                fbColorMatA.SetFloat("_ShimmerAmp", 0.12f);
                fbColorMatA.SetFloat("_ShimmerSpeed", 6.2f);
                ownedMats.Add(fbColorMatA);
                ApplyFlipbookTile(fbColorMatA, fbAsset, 3, flipX);
                CreateQuadLayer(artPivot, "MeteorHandArt_ColorA", fbColorMatA, baseQuadOffset, Quaternion.identity, new Vector3(worldW, worldH, 1f));

                fbColorMatB = CreateCrispArtMaterial(
                    fbAsset.FrontColor, new Color(1.12f, 1.06f, 1.00f, 0f), new Color(3.4f, 1.55f, 0.35f, 1f),
                    0, false, 0.84f, 1.22f, (int)RenderQueue.Transparent + 32, CompareFunction.Always);
                fbColorMatB.SetFloat("_ShimmerAmp", 0.12f);
                fbColorMatB.SetFloat("_ShimmerSpeed", 6.2f);
                ownedMats.Add(fbColorMatB);
                ApplyFlipbookTile(fbColorMatB, fbAsset, 4, flipX);
                CreateQuadLayer(artPivot, "MeteorHandArt_ColorB", fbColorMatB, baseQuadOffset + new Vector3(0f, 0f, -0.006f), Quaternion.identity, new Vector3(worldW, worldH, 1f));
            }
            if (fbAsset != null && fbAsset.FrontGlow != null)
            {
                fbGlowMat = CreateCrispArtMaterial(
                    fbAsset.FrontGlow, new Color(1.42f, 0.88f, 0.42f, 0f), new Color(3.6f, 1.75f, 0.45f, 1f),
                    0, true, 0.68f, 1.18f, (int)RenderQueue.Transparent + 34, CompareFunction.Always);
                fbGlowMat.SetFloat("_ShimmerAmp", 0.14f);
                fbGlowMat.SetFloat("_ShimmerSpeed", 6.8f);
                ownedMats.Add(fbGlowMat);
                ApplyFlipbookTile(fbGlowMat, fbAsset, 3, flipX);
                CreateQuadLayer(artPivot, "MeteorHandArt_Glow", fbGlowMat, baseQuadOffset + new Vector3(0f, 0f, -0.015f), Quaternion.identity, new Vector3(worldW, worldH, 1f));
            }
            artPivot.gameObject.SetActive(false);

            // 2. Phase 0 Pure Sky Descent: Hand-Painted Cracked Molten Meteorite Boulder + Dense 60fps Falling Embers (ZERO premature ground blast!)
            Vector3 skyStart = new Vector3(dirSign * 3.15f * scl, 4.35f * scl, -0.24f);
            Vector3 impactLocal = new Vector3(0f, 0.36f * scl, -0.22f);
            var cometNode = new GameObject("MeteorSkyTrajectoryStreak").transform;
            cometNode.SetParent(root.transform, false);
            cometNode.localPosition = skyStart;

            Material fallingRockMat = null;
            Transform fallingRockTf = null;
            if (_meteorFallingRockTex != null)
            {
                fallingRockMat = CreateCrispArtMaterial(
                    _meteorFallingRockTex, new Color(1.18f, 1.10f, 1.02f, 1f), new Color(3.6f, 1.80f, 0.42f, 1f),
                    0, false, 0.72f, 1.18f, (int)RenderQueue.Transparent + 35, CompareFunction.Always);
                fallingRockMat.SetFloat("_ShimmerAmp", 0.10f);
                fallingRockMat.SetFloat("_ShimmerSpeed", 6.5f);
                ownedMats.Add(fallingRockMat);
                float rockSize = 3.25f * scl;
                var rockPivot = new GameObject("FallingMeteorRock_Pivot").transform;
                rockPivot.SetParent(cometNode, false);
                rockPivot.localPosition = Vector3.zero;
                rockPivot.localRotation = camFacing;
                fallingRockTf = CreateQuadLayer(rockPivot, "FallingMeteorRock_Art", fallingRockMat,
                    new Vector3(dirSign * 0.16f * rockSize, 0.18f * rockSize, 0f),
                    Quaternion.identity, new Vector3(flipX ? -rockSize : rockSize, rockSize, 1f));
            }

            var cometTrail = cometNode.gameObject.AddComponent<TrailRenderer>();
            cometTrail.time = 0.24f / spd;
            cometTrail.minVertexDistance = 0.035f;
            cometTrail.startWidth = 0.30f * scl;
            cometTrail.endWidth = 0.015f * scl;
            cometTrail.alignment = LineAlignment.View;
            cometTrail.shadowCastingMode = ShadowCastingMode.Off;
            cometTrail.receiveShadows = false;
            var cometTrailMat = CreateTrailMaterial(new Color(3.6f, 1.55f, 0.28f, 1f), 5.2f, 0.35f, 0.85f, (int)RenderQueue.Transparent + 30);
            ownedMats.Add(cometTrailMat);
            cometTrail.sharedMaterial = cometTrailMat;
            var ctGrad = new Gradient();
            ctGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.94f, 0.72f), 0f), new GradientColorKey(new Color(1f, 0.46f, 0.08f), 0.45f), new GradientColorKey(new Color(0.65f, 0.10f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.62f, 0.50f), new GradientAlphaKey(0f, 1f) });
            cometTrail.colorGradient = ctGrad;

            var emberGrad = new Gradient();
            emberGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.94f, 0.70f), 0f), new GradientColorKey(new Color(1f, 0.42f, 0.06f), 0.48f), new GradientColorKey(new Color(0.58f, 0.08f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.90f, 0.50f), new GradientAlphaKey(0f, 1f) });

            // Continuous blazing sky-trail ember stream shedding off falling meteorite at 60fps
            var descentPs = CreateConfiguredParticleSystem(cometNode, "PS_MeteorSkyEmbers", Vector3.zero, _sparkStreakParticleMat, out var dPsr);
            dPsr.renderMode = ParticleSystemRenderMode.Stretch;
            dPsr.lengthScale = 3.8f;
            dPsr.velocityScale = 0.07f;
            var dpm = descentPs.main;
            dpm.duration = hitAt + 0.08f; dpm.loop = false;
            dpm.startLifetime = new ParticleSystem.MinMaxCurve(0.22f / spd, 0.48f / spd);
            dpm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * scl, 3.2f * scl);
            dpm.startSize = new ParticleSystem.MinMaxCurve(0.055f * scl, 0.135f * scl);
            dpm.simulationSpace = ParticleSystemSimulationSpace.World;
            dpm.startColor = new ParticleSystem.MinMaxGradient(new Color(4.4f, 2.35f, 0.52f, 1f), new Color(3.4f, 0.60f, 0.08f, 1f));
            var dpEm = descentPs.emission; dpEm.rateOverTime = 280f * spd;
            var dpSh = descentPs.shape; dpSh.shapeType = ParticleSystemShapeType.Sphere; dpSh.radius = 0.34f * scl;
            var dpCol = descentPs.colorOverLifetime; dpCol.enabled = true; dpCol.color = emberGrad;
            descentPs.Play();

            // 3. Full-Res Screen-Space Heatwave Refraction Ring (pure optical distortion, ZERO white sheen!)
            var shockMat = CreateDistortionMaterial(0, new Color(2.6f, 0.95f, 0.18f, 1f), new Color(3.4f, 1.85f, 0.55f, 1f), 0.048f, 0.0035f, (int)RenderQueue.Transparent + 40);
            ownedMats.Add(shockMat);
            CreateQuadLayer(root.transform, "MeteorHeatwaveRefraction", shockMat,
                new Vector3(0f, 0.55f * scl, -0.34f), camFacing, Vector3.one * (4.6f * scl));

            // 4. Procedural Voronoi Molten Ground Cracks + Fast Expanding Blazing Ground Fire Shock Ring!
            var cracksMat = CreateFloorSealMaterial(2, new Color(3.6f, 0.98f, 0.14f, 1f), new Color(4.6f, 2.85f, 0.88f, 1f), 0f, 0f, (int)RenderQueue.Transparent + 6);
            ownedMats.Add(cracksMat);
            var cracksTf = CreateQuadLayer(root.transform, "Floor_VoronoiMagmaCracks", cracksMat,
                new Vector3(0f, 0.032f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one * (3.75f * scl));

            var fireRingMat = CreateVfxQuadMaterial(_crispRingTex, new Color(3.8f, 1.65f, 0.35f, 0f), true, (int)RenderQueue.Transparent + 22, CompareFunction.LessEqual);
            ownedMats.Add(fireRingMat);
            var fireRingTf = CreateQuadLayer(root.transform, "Floor_MeteorFireShockRing", fireRingMat,
                new Vector3(0f, 0.042f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            // 5. RICH 60FPS MULTI-LAYER 3D PARTICLE FOUNTAIN (Zero flat flipbook feel!)
            // 5A: 125 High-Speed Radial Molten Blast Streaks erupting explosively in a 3D dome!
            var blastStreakPs = CreateConfiguredParticleSystem(root.transform, "PS_MeteorBlastStreaks", new Vector3(0f, 0.28f * scl, -0.22f), _sparkStreakParticleMat, out var bsPsr);
            bsPsr.renderMode = ParticleSystemRenderMode.Stretch;
            bsPsr.lengthScale = 5.0f;
            bsPsr.velocityScale = 0.09f;
            var bsm = blastStreakPs.main;
            bsm.duration = totalDur; bsm.loop = false;
            bsm.startLifetime = new ParticleSystem.MinMaxCurve(0.24f / spd, 0.56f / spd);
            bsm.startSpeed = new ParticleSystem.MinMaxCurve(5.5f * scl * spd, 14.0f * scl * spd);
            bsm.startSize = new ParticleSystem.MinMaxCurve(0.042f * scl, 0.105f * scl);
            bsm.gravityModifier = 0.55f * spd * spd;
            bsm.simulationSpace = ParticleSystemSimulationSpace.World;
            bsm.startColor = new ParticleSystem.MinMaxGradient(new Color(4.8f, 2.85f, 0.72f, 1f), new Color(3.8f, 0.65f, 0.10f, 1f));
            var bsEm = blastStreakPs.emission; bsEm.rateOverTime = 0f;
            bsEm.SetBursts(new[] { new ParticleSystem.Burst(hitAt, 100), new ParticleSystem.Burst(hitAt + 0.07f / spd, 25) });
            var bsSh = blastStreakPs.shape; bsSh.shapeType = ParticleSystemShapeType.Hemisphere; bsSh.radius = 0.35f * scl;
            var bsLim = blastStreakPs.limitVelocityOverLifetime; bsLim.enabled = true; bsLim.dampen = 0.10f;
            var bsCol = blastStreakPs.colorOverLifetime; bsCol.enabled = true; bsCol.color = emberGrad;
            blastStreakPs.Play();

            // 5B: 85 Physical Gravity-Arcing Lava Cinders that BOUNCE & SKITTER across the forest floor!
            var floorPlaneTf = new GameObject("MeteorBounceFloorPlane").transform;
            floorPlaneTf.SetParent(root.transform, false);
            floorPlaneTf.localPosition = new Vector3(0f, 0.04f, 0f);
            floorPlaneTf.localRotation = Quaternion.identity;

            var bouncePs = CreateConfiguredParticleSystem(root.transform, "PS_MeteorBouncingCinders", new Vector3(0f, 0.25f * scl, -0.20f), _sparkStreakParticleMat, out var bcPsr);
            bcPsr.renderMode = ParticleSystemRenderMode.Stretch;
            bcPsr.lengthScale = 2.6f;
            bcPsr.velocityScale = 0.075f;
            var bcm = bouncePs.main;
            bcm.duration = totalDur; bcm.loop = false;
            bcm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f / spd, 1.18f / spd);
            bcm.startSpeed = new ParticleSystem.MinMaxCurve(3.8f * scl * spd, 9.6f * scl * spd);
            bcm.startSize = new ParticleSystem.MinMaxCurve(0.055f * scl, 0.135f * scl);
            bcm.gravityModifier = 1.65f * spd * spd;
            bcm.simulationSpace = ParticleSystemSimulationSpace.World;
            bcm.startColor = new ParticleSystem.MinMaxGradient(new Color(4.6f, 2.2f, 0.45f, 1f), new Color(3.6f, 0.55f, 0.08f, 1f));
            var bcEm = bouncePs.emission; bcEm.rateOverTime = 0f;
            bcEm.SetBursts(new[] { new ParticleSystem.Burst(hitAt, 65), new ParticleSystem.Burst(hitAt + 0.11f / spd, 20) });
            var bcSh = bouncePs.shape; bcSh.shapeType = ParticleSystemShapeType.Hemisphere; bcSh.radius = 0.42f * scl;
            var bcColl = bouncePs.collision;
            bcColl.enabled = true;
            bcColl.type = ParticleSystemCollisionType.Planes;
            bcColl.SetPlane(0, floorPlaneTf);
            bcColl.bounce = 0.48f;
            bcColl.dampen = 0.28f;
            var bcCol = bouncePs.colorOverLifetime; bcCol.enabled = true; bcCol.color = emberGrad;
            bouncePs.Play();

            // 5C: 65 Swirling Rising Hot Glowing Ember Stars & Updraft Sparks!
            var starPs = CreateConfiguredParticleSystem(root.transform, "PS_MeteorThermalEmbers", new Vector3(0f, 0.48f * scl, -0.26f), _pinpointStarParticleMat, out _);
            var sm = starPs.main;
            sm.duration = totalDur; sm.loop = false;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f / spd, 1.12f / spd);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.2f * scl * spd, 3.8f * scl * spd);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.068f * scl, 0.185f * scl);
            sm.gravityModifier = -0.52f * spd * spd;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(4.4f, 2.45f, 0.68f, 0.94f), new Color(3.8f, 0.85f, 0.18f, 0.86f));
            var sEm = starPs.emission; sEm.rateOverTime = 0f;
            sEm.SetBursts(new[] { new ParticleSystem.Burst(hitAt + 0.01f / spd, 42), new ParticleSystem.Burst(hitAt + 0.22f / spd, 23) });
            var sSh = starPs.shape; sSh.shapeType = ParticleSystemShapeType.Sphere; sSh.radius = 0.95f * scl;
            var sNoise = starPs.noise; sNoise.enabled = true; sNoise.strength = 0.95f * scl; sNoise.frequency = 1.6f;
            var sCol = starPs.colorOverLifetime; sCol.enabled = true; sCol.color = emberGrad;
            starPs.Play();

            Color fireHue = new Color(1.0f, 0.44f, 0.10f, 1f);
            Color hotGold = new Color(1.0f, 0.86f, 0.44f, 1f);

            float elapsed = 0f;
            bool impacted = false;
            while (elapsed < totalDur)
            {
                elapsed += Time.deltaTime;
                if (elapsed < hitAt)
                {
                    float u = Mathf.Clamp01(elapsed / Mathf.Max(0.001f, hitAt));
                    float slamU = Mathf.Pow(u, 1.42f);
                    Vector3 pos = Vector3.Lerp(skyStart, impactLocal, slamU);
                    cometNode.localPosition = pos;
                    if (fallingRockMat != null)
                    {
                        float rockIn = Mathf.Clamp01(u / 0.14f);
                        fallingRockMat.SetColor("_BaseColor", new Color(1.18f, 1.10f, 1.02f, rockIn));
                    }

                    if (stage != null)
                    {
                        stage.SetDynamicVfxLight(0, root.transform.TransformPoint(pos) + new Vector3(0f, 0f, -0.45f),
                            Color.Lerp(fireHue, hotGold, u), Mathf.Lerp(12f, 24f, u), 12.5f * scl, 0.14f);
                    }
                }
                else
                {
                    if (!impacted)
                    {
                        impacted = true;
                        cometNode.localPosition = impactLocal;
                        if (fallingRockTf != null) fallingRockTf.gameObject.SetActive(false);
                        artPivot.gameObject.SetActive(true);
                        var dpStop = descentPs.emission;
                        dpStop.rateOverTime = 0f;
                        if (stage != null)
                        {
                            stage.TriggerCameraShake(0.20f, 0.28f / spd);
                            stage.PulseVfxRimAround(centerWorldPos, fireHue, 5.8f * scl, 0.88f / spd, 2.30f);
                            stage.PulseSkyFlash(hotGold, 0.80f, 0.12f / spd);
                            stage.PulseCinematicPostFx(0.20f, 0.04f, 0.15f, 0.12f, 0.42f / spd);
                        }
                    }

                    float postU = Mathf.Clamp01((elapsed - hitAt) / Mathf.Max(0.01f, totalDur - hitAt));

                    // Live stage flagstone & grass dynamic magma illumination
                    if (stage != null)
                    {
                        float flicker = 0.88f + 0.12f * Mathf.Sin(elapsed * 34f);
                        float lInt = 30f * Mathf.Pow(1f - postU, 1.48f) * flicker;
                        stage.SetDynamicVfxLight(0, centerWorldPos + new Vector3(0f, 0.65f, -0.65f),
                            Color.Lerp(hotGold, fireHue, Mathf.Clamp01(postU * 1.7f)), lInt, 15.0f * scl, 0.16f);
                    }

                    // Full-res heatwave shockwave
                    float swU = Mathf.Clamp01(postU / 0.34f);
                    shockMat.SetFloat("_Progress", swU);
                    shockMat.SetFloat("_Intensity", swU < 0.99f ? Mathf.Sin(swU * Mathf.PI) * 1.18f : 0f);
                    shockMat.SetFloat("_DistortStrength", 0.048f * (1f - swU * 0.65f));

                    // Fast blazing ground fire shock ring!
                    float frU = Mathf.Clamp01(postU / 0.32f);
                    float frE = 1f - Mathf.Pow(1f - frU, 2.8f);
                    fireRingTf.localScale = Vector3.one * ((0.7f + frE * 6.4f) * scl);
                    fireRingMat.SetColor("_BaseColor", new Color(3.8f, 1.65f, 0.35f, Mathf.Pow(1f - frU, 1.5f) * 0.88f));

                    // Molten Voronoi ground cracks
                    float crIn = Mathf.Clamp01(postU / 0.07f);
                    float crOut = Mathf.Pow(1f - Mathf.Clamp01((postU - 0.16f) / 0.84f), 1.32f);
                    cracksMat.SetFloat("_Intensity", crIn * crOut * 1.75f);
                    cracksTf.localScale = Vector3.one * (Mathf.Lerp(2.35f, 4.45f, 1f - Mathf.Pow(1f - crIn, 3f)) * scl);

                    // SILKY 60FPS SUB-FRAME CROSS-FADED FLIPBOOK (#3..#15 at crisp 18fps over first 0.66 postU -> smooth organic expansion!)
                    if (fbAsset != null)
                    {
                        float fbNorm = Mathf.Clamp01(postU / 0.68f);
                        float exactF = 3.0f + fbNorm * (fbAsset.Frames - 4.001f);
                        int fA = Mathf.Clamp(Mathf.FloorToInt(exactF), 3, fbAsset.Frames - 1);
                        int fB = Mathf.Clamp(fA + 1, 3, fbAsset.Frames - 1);
                        float frac = exactF - Mathf.Floor(exactF);
                        float fbMaster = Mathf.Pow(1f - Mathf.Clamp01((postU - 0.42f) / 0.44f), 1.35f);
                        float expScale = Mathf.Lerp(0.92f, 1.18f, 1f - Mathf.Pow(1f - fbNorm, 2.2f));
                        artPivot.localScale = Vector3.one * expScale;

                        if (fbColorMatA != null)
                        {
                            ApplyFlipbookTile(fbColorMatA, fbAsset, fA, flipX);
                            fbColorMatA.SetColor("_BaseColor", new Color(1.12f, 1.05f, 0.98f, fbMaster * (1f - frac * 0.78f)));
                        }
                        if (fbColorMatB != null)
                        {
                            ApplyFlipbookTile(fbColorMatB, fbAsset, fB, flipX);
                            fbColorMatB.SetColor("_BaseColor", new Color(1.12f, 1.05f, 0.98f, fbMaster * frac));
                        }
                        if (fbGlowMat != null)
                        {
                            ApplyFlipbookTile(fbGlowMat, fbAsset, fA, flipX);
                            fbGlowMat.SetColor("_BaseColor", new Color(1.42f, 0.88f, 0.42f, fbMaster * 0.78f));
                        }
                    }
                }
                yield return null;
            }

            if (stage != null) stage.ClearDynamicVfxLight(0);
            for (int i = 0; i < ownedMats.Count; i++) if (ownedMats[i] != null) Destroy(ownedMats[i]);
            if (root != null) Destroy(root);
        }

        // =========================================================================
        // 02. 阿凯 · 寒光斩 (slash) — Razor-Crisp Hand-Painted Ice-Silver Crescent Blade & Crystal Shards
        //     + Full-Res Air-Cut Refraction Wake + Delicate Steel Glint + Real-Time Floor & Rim Flash
        // =========================================================================
        private IEnumerator PlayFlagshipSlash3DRoutine(
            Vector3 footWorldPos, Vector3 centerWorldPos, bool reverseDirection,
            float scaleMultiplier, float speedScale, float targetWorldHeight)
        {
            EnsureUltimate3DResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier * ComputeTargetFitMultiplier(targetWorldHeight, 1.15f, 0.38f, 0.90f, 1.35f), 0.78f, 1.55f);
            float totalDur = 0.72f / spd;

            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            var root = new GameObject("BattleVFX_Flagship_Slash3D");
            root.transform.SetParent(transform, false);
            root.transform.position = centerWorldPos;
            var ownedMats = new List<Material>(8);

            Quaternion camFacing = GetCameraFacingRotation(centerWorldPos);
            var fbAsset = GetOrLoadAsset(PackBlender, "slash");
            ConfigureCrispFlipbookAsset(fbAsset);
            bool flipX = fbAsset != null && (reverseDirection ? !fbAsset.DefaultFlipX : fbAsset.DefaultFlipX);
            float flipSign = flipX ? -1f : 1f;

            // 1. Hero Art: Razor-Crisp Hand-Painted 16-Frame Ice-Silver Crescent Blade & Shattering Shards!
            float aspect = (fbAsset != null && fbAsset.FrameH > 0) ? (float)fbAsset.FrameW / fbAsset.FrameH : 1f;
            float worldH = (fbAsset != null ? fbAsset.WorldHeight : 2.45f) * 1.18f * scl;
            float worldW = worldH * aspect;
            Vector3 quadOffset = fbAsset != null ? ComputeFlipbookQuadOffset(fbAsset, worldW, worldH, flipX) : Vector3.zero;

            var artPivot = new GameObject("SlashHandArt_Pivot").transform;
            artPivot.SetParent(root.transform, false);
            artPivot.localPosition = new Vector3(0f, 0.06f * scl, -0.24f);
            artPivot.localRotation = camFacing;

            Material fbColorMat = null;
            Material fbGlowMat = null;
            if (fbAsset != null && fbAsset.FrontColor != null)
            {
                fbColorMat = CreateCrispArtMaterial(
                    fbAsset.FrontColor,
                    new Color(1.12f, 1.16f, 1.24f, 1f),
                    new Color(0.55f, 2.35f, 4.20f, 1f),
                    0, false, 0.94f, 1.24f, (int)RenderQueue.Transparent + 34, CompareFunction.Always);
                fbColorMat.SetFloat("_ShimmerAmp", 0.10f);
                fbColorMat.SetFloat("_ShimmerSpeed", 4.8f);
                ownedMats.Add(fbColorMat);
                ApplyFlipbookTile(fbColorMat, fbAsset, 0, flipX);
                CreateQuadLayer(artPivot, "SlashHandArt_Color", fbColorMat,
                    quadOffset, Quaternion.identity, new Vector3(worldW, worldH, 1f));
            }
            if (fbAsset != null && fbAsset.FrontGlow != null)
            {
                fbGlowMat = CreateCrispArtMaterial(
                    fbAsset.FrontGlow,
                    new Color(1.38f, 1.72f, 2.08f, 0.78f),
                    new Color(0.65f, 2.45f, 4.40f, 1f),
                    0, true, 0.76f, 1.20f, (int)RenderQueue.Transparent + 36, CompareFunction.Always);
                fbGlowMat.SetFloat("_ShimmerAmp", 0.12f);
                fbGlowMat.SetFloat("_ShimmerSpeed", 5.2f);
                ownedMats.Add(fbGlowMat);
                ApplyFlipbookTile(fbGlowMat, fbAsset, 0, flipX);
                CreateQuadLayer(artPivot, "SlashHandArt_Glow", fbGlowMat,
                    quadOffset + new Vector3(0f, 0f, -0.02f), Quaternion.identity, new Vector3(worldW, worldH, 1f));
            }

            // 2. Full-Res Screen-Space Air-Cut Refraction Wake behind blade arc (zero fog!)
            var wakeMat = CreateDistortionMaterial(2, new Color(0.45f, 1.95f, 3.45f, 1f), new Color(3.2f, 4.1f, 4.8f, 1f), 0.028f, 0.007f, (int)RenderQueue.Transparent + 30);
            ownedMats.Add(wakeMat);
            CreateQuadLayer(root.transform, "SlashAirWakeDistortion", wakeMat,
                new Vector3(0f, 0.04f, -0.14f), camFacing * Quaternion.Euler(0f, 0f, flipX ? -34f : 34f),
                new Vector3(2.75f * scl, 1.05f * scl, 1f));

            // 3. Delicate, Razor-Thin Steel Glint Line (strictly slim accent, NEVER a white blob!)
            var glintMat = CreateVfxQuadMaterial(_anamorphicFlareTex, new Color(2.6f, 3.6f, 4.4f, 0f), true, (int)RenderQueue.Transparent + 38);
            ownedMats.Add(glintMat);
            var glintTf = CreateQuadLayer(root.transform, "SlashDelicateGlint", glintMat,
                new Vector3(-0.08f * flipSign, 0.02f, -0.28f), camFacing * Quaternion.Euler(0f, 0f, flipX ? -28f : 28f), Vector3.zero);

            // 4. Directional Stretched Ice-Steel Sparks + Pinpoint Crystal Star Twinkles
            var sparkPs = CreateConfiguredParticleSystem(root.transform, "PS_SlashSteelSparks", new Vector3(0f, 0.06f, -0.20f), _sparkStreakParticleMat, out var spPsr);
            spPsr.renderMode = ParticleSystemRenderMode.Stretch;
            spPsr.lengthScale = 3.8f;
            spPsr.velocityScale = 0.085f;
            var spm = sparkPs.main;
            spm.duration = totalDur; spm.loop = false;
            spm.startLifetime = new ParticleSystem.MinMaxCurve(0.20f / spd, 0.42f / spd);
            spm.startSpeed = new ParticleSystem.MinMaxCurve(3.8f * scl * spd, 8.6f * scl * spd);
            spm.startSize = new ParticleSystem.MinMaxCurve(0.036f * scl, 0.078f * scl);
            spm.gravityModifier = 0.42f * spd * spd;
            spm.simulationSpace = ParticleSystemSimulationSpace.World;
            spm.startColor = new ParticleSystem.MinMaxGradient(new Color(3.6f, 4.4f, 5.0f, 1f), new Color(0.42f, 2.35f, 4.20f, 1f));
            var spEm = sparkPs.emission; spEm.rateOverTime = 0f;
            spEm.SetBursts(new[] { new ParticleSystem.Burst(0.06f / spd, 26) });
            var spSh = sparkPs.shape; spSh.shapeType = ParticleSystemShapeType.Cone; spSh.angle = 36f; spSh.radius = 0.14f * scl;
            spSh.rotation = new Vector3(-16f, flipX ? 90f : -90f, 0f);
            var spCol = sparkPs.colorOverLifetime; spCol.enabled = true;
            var iceGrad = new Gradient();
            iceGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.42f, 0.88f, 1f), 0.55f), new GradientColorKey(new Color(0.18f, 0.42f, 0.95f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.48f), new GradientAlphaKey(0f, 1f) });
            spCol.color = iceGrad;
            sparkPs.Play();

            var starPs = CreateConfiguredParticleSystem(root.transform, "PS_SlashCrystalStars", new Vector3(0f, 0.06f, -0.22f), _pinpointStarParticleMat, out _);
            var strm = starPs.main;
            strm.duration = totalDur; strm.loop = false;
            strm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f / spd, 0.54f / spd);
            strm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f * scl * spd, 2.1f * scl * spd);
            strm.startSize = new ParticleSystem.MinMaxCurve(0.055f * scl, 0.135f * scl);
            strm.simulationSpace = ParticleSystemSimulationSpace.World;
            strm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.6f, 3.4f, 4.8f, 0.90f), new Color(3.6f, 4.4f, 5.0f, 0.85f));
            var strEm = starPs.emission; strEm.rateOverTime = 0f;
            strEm.SetBursts(new[] { new ParticleSystem.Burst(0.12f / spd, 16) });
            var strSh = starPs.shape; strSh.shapeType = ParticleSystemShapeType.Sphere; strSh.radius = 0.65f * scl;
            var strCol = starPs.colorOverLifetime; strCol.enabled = true; strCol.color = iceGrad;
            starPs.Play();

            Color iceCyan = new Color(0.30f, 0.86f, 1.0f, 1f);
            if (stage != null)
            {
                stage.PulseVfxRimAround(centerWorldPos, iceCyan, 4.2f * scl, 0.44f / spd, 1.95f);
                stage.PulseCinematicPostFx(0.14f, 0.03f, 0.08f, 0.05f, 0.28f / spd);
            }

            float elapsed = 0f;
            while (elapsed < totalDur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / totalDur);

                // Play all 16 crisp hand-painted slash frames (#0 glint -> #1..#8 blade sweep -> #9..#15 shattering shards!)
                if (fbAsset != null)
                {
                    int frameIdx = Mathf.Clamp(Mathf.FloorToInt(u * fbAsset.Frames), 0, fbAsset.Frames - 1);
                    float tailFade = Mathf.Pow(1f - Mathf.Clamp01((u - 0.82f) / 0.18f), 1.25f);
                    if (fbColorMat != null)
                    {
                        ApplyFlipbookTile(fbColorMat, fbAsset, frameIdx, flipX);
                        fbColorMat.SetColor("_BaseColor", new Color(1.12f, 1.16f, 1.24f, tailFade));
                    }
                    if (fbGlowMat != null)
                    {
                        ApplyFlipbookTile(fbGlowMat, fbAsset, frameIdx, flipX);
                        fbGlowMat.SetColor("_BaseColor", new Color(1.38f, 1.72f, 2.08f, tailFade * 0.78f));
                    }
                }

                // Air-cut screen refraction wave
                float wU = Mathf.Clamp01(u / 0.48f);
                wakeMat.SetFloat("_Progress", wU);
                wakeMat.SetFloat("_Intensity", wU < 0.99f ? Mathf.Sin(wU * Mathf.PI) * 1.05f : 0f);

                // Compact delicate steel glint on peak cut frames (#4..#6)
                float gU = Mathf.Clamp01((u - 0.14f) / 0.22f);
                float gAlpha = (u >= 0.14f && gU < 0.99f) ? Mathf.Sin(gU * Mathf.PI) * 0.78f : 0f;
                glintTf.localScale = new Vector3((0.65f + gU * 1.15f) * scl, (0.14f * (1f - gU * 0.55f)) * scl, 1f);
                glintMat.SetColor("_BaseColor", new Color(2.4f, 3.5f, 4.4f, gAlpha));

                // Live ice-cyan stage lighting sculpting grass & armor normal maps!
                if (stage != null)
                {
                    float lEnv = Mathf.Clamp01(u / 0.12f) * Mathf.Pow(1f - Mathf.Clamp01((u - 0.16f) / 0.84f), 1.65f);
                    stage.SetDynamicVfxLight(0, centerWorldPos + new Vector3(0f, 0.30f, -0.58f), iceCyan, 19.5f * lEnv, 8.8f * scl, 0.14f);
                }

                yield return null;
            }

            if (stage != null) stage.ClearDynamicVfxLight(0);
            for (int i = 0; i < ownedMats.Count; i++) if (ownedMats[i] != null) Destroy(ownedMats[i]);
            if (root != null) Destroy(root);
        }

        // =========================================================================
        // 03. 艾亚 · 穿心箭 (elf_arrow) — Razor-Crisp Hand-Painted Emerald Arrowhead, 8-Point Elven
        //     Starburst & Swirling Forest Leaves + Full-Res Sonic Air Refraction + Real-Time Emerald Light
        // =========================================================================
        private IEnumerator PlayFlagshipElfArrow3DRoutine(
            Vector3 footWorldPos, Vector3 centerWorldPos, bool reverseDirection,
            float scaleMultiplier, float speedScale, float targetWorldHeight)
        {
            EnsureUltimate3DResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier * ComputeTargetFitMultiplier(targetWorldHeight, 1.15f, 0.38f, 0.90f, 1.35f), 0.78f, 1.55f);
            float totalDur = 0.64f / spd;

            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            var root = new GameObject("BattleVFX_Flagship_ElfArrow3D");
            root.transform.SetParent(transform, false);
            root.transform.position = centerWorldPos;
            var ownedMats = new List<Material>(8);

            Quaternion camFacing = GetCameraFacingRotation(centerWorldPos);
            var fbAsset = GetOrLoadAsset(PackBlender, "elf_arrow");
            ConfigureCrispFlipbookAsset(fbAsset);
            bool flipX = fbAsset != null && (reverseDirection ? !fbAsset.DefaultFlipX : fbAsset.DefaultFlipX);

            // 1. Hero Art: Razor-Crisp Hand-Painted 16-Frame Emerald Arrowhead -> 8-Point Starburst -> Elven Leaf Vortex!
            float aspect = (fbAsset != null && fbAsset.FrameH > 0) ? (float)fbAsset.FrameW / fbAsset.FrameH : 1f;
            float worldH = (fbAsset != null ? fbAsset.WorldHeight : 2.40f) * 1.18f * scl;
            float worldW = worldH * aspect;
            Vector3 quadOffset = fbAsset != null ? ComputeFlipbookQuadOffset(fbAsset, worldW, worldH, flipX) : Vector3.zero;

            var artPivot = new GameObject("ArrowHandArt_Pivot").transform;
            artPivot.SetParent(root.transform, false);
            artPivot.localPosition = new Vector3(0f, 0.04f * scl, -0.24f);
            artPivot.localRotation = camFacing;

            Material fbColorMat = null;
            Material fbGlowMat = null;
            if (fbAsset != null && fbAsset.FrontColor != null)
            {
                fbColorMat = CreateCrispArtMaterial(
                    fbAsset.FrontColor,
                    new Color(1.10f, 1.18f, 1.10f, 1f),
                    new Color(0.45f, 3.60f, 1.65f, 1f),
                    0, false, 0.94f, 1.25f, (int)RenderQueue.Transparent + 34, CompareFunction.Always);
                fbColorMat.SetFloat("_ShimmerAmp", 0.10f);
                fbColorMat.SetFloat("_ShimmerSpeed", 4.6f);
                ownedMats.Add(fbColorMat);
                ApplyFlipbookTile(fbColorMat, fbAsset, 0, flipX);
                CreateQuadLayer(artPivot, "ArrowHandArt_Color", fbColorMat,
                    quadOffset, Quaternion.identity, new Vector3(worldW, worldH, 1f));
            }
            if (fbAsset != null && fbAsset.FrontGlow != null)
            {
                fbGlowMat = CreateCrispArtMaterial(
                    fbAsset.FrontGlow,
                    new Color(1.25f, 1.72f, 1.35f, 0.72f),
                    new Color(0.55f, 3.80f, 1.85f, 1f),
                    0, true, 0.76f, 1.22f, (int)RenderQueue.Transparent + 36, CompareFunction.Always);
                fbGlowMat.SetFloat("_ShimmerAmp", 0.12f);
                fbGlowMat.SetFloat("_ShimmerSpeed", 5.0f);
                ownedMats.Add(fbGlowMat);
                ApplyFlipbookTile(fbGlowMat, fbAsset, 0, flipX);
                CreateQuadLayer(artPivot, "ArrowHandArt_Glow", fbGlowMat,
                    quadOffset + new Vector3(0f, 0f, -0.02f), Quaternion.identity, new Vector3(worldW, worldH, 1f));
            }

            // 2. Full-Res Screen-Space Sonic Air-Refraction Ring behind the starburst (zero white washout!)
            var sonicMat = CreateDistortionMaterial(0, new Color(0.32f, 2.85f, 1.35f, 1f), new Color(2.6f, 4.0f, 2.2f, 1f), 0.032f, 0.007f, (int)RenderQueue.Transparent + 30);
            ownedMats.Add(sonicMat);
            CreateQuadLayer(root.transform, "ArrowSonicRefraction", sonicMat,
                new Vector3(0f, 0.04f, -0.14f), camFacing, Vector3.one * (3.15f * scl));

            // 3. Crisp Piercing Wind-Needle Sparks + Delicate Floating Emerald/Gold Pinpoint Stars
            var streakPs = CreateConfiguredParticleSystem(root.transform, "PS_ArrowWindNeedles", new Vector3(0f, 0.04f, -0.20f), _sparkStreakParticleMat, out var stPsr);
            stPsr.renderMode = ParticleSystemRenderMode.Stretch;
            stPsr.lengthScale = 4.0f;
            stPsr.velocityScale = 0.085f;
            var stm = streakPs.main;
            stm.duration = totalDur; stm.loop = false;
            stm.startLifetime = new ParticleSystem.MinMaxCurve(0.20f / spd, 0.40f / spd);
            stm.startSpeed = new ParticleSystem.MinMaxCurve(4.8f * scl * spd, 9.8f * scl * spd);
            stm.startSize = new ParticleSystem.MinMaxCurve(0.036f * scl, 0.076f * scl);
            stm.simulationSpace = ParticleSystemSimulationSpace.World;
            stm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.38f, 3.2f, 1.55f, 1f), new Color(3.2f, 4.0f, 1.85f, 1f));
            var stEm = streakPs.emission; stEm.rateOverTime = 0f;
            stEm.SetBursts(new[] { new ParticleSystem.Burst(0.09f / spd, 28) });
            var stSh = streakPs.shape; stSh.shapeType = ParticleSystemShapeType.Cone; stSh.angle = 26f; stSh.radius = 0.10f * scl;
            stSh.rotation = new Vector3(0f, flipX ? 90f : -90f, 0f);
            var stCol = streakPs.colorOverLifetime; stCol.enabled = true;
            var windGrad = new Gradient();
            windGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 1f, 0.80f), 0f), new GradientColorKey(new Color(0.26f, 0.98f, 0.56f), 0.55f), new GradientColorKey(new Color(0.10f, 0.62f, 0.34f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.84f, 0.48f), new GradientAlphaKey(0f, 1f) });
            stCol.color = windGrad;
            streakPs.Play();

            var starPs = CreateConfiguredParticleSystem(root.transform, "PS_ArrowSpiritStars", new Vector3(0f, 0.08f, -0.18f), _pinpointStarParticleMat, out _);
            var sm = starPs.main;
            sm.duration = totalDur; sm.loop = false;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.32f / spd, 0.62f / spd);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.75f * scl * spd, 2.3f * scl * spd);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.055f * scl, 0.145f * scl);
            sm.gravityModifier = -0.28f * spd * spd;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.36f, 2.75f, 1.35f, 0.82f), new Color(2.8f, 3.2f, 1.15f, 0.76f));
            var sEm = starPs.emission; sEm.rateOverTime = 0f;
            sEm.SetBursts(new[] { new ParticleSystem.Burst(0.12f / spd, 18) });
            var sSh = starPs.shape; sSh.shapeType = ParticleSystemShapeType.Sphere; sSh.radius = 0.68f * scl;
            var sCol = starPs.colorOverLifetime; sCol.enabled = true; sCol.color = windGrad;
            starPs.Play();

            Color emerald = new Color(0.24f, 0.98f, 0.58f, 1f);
            if (stage != null)
            {
                stage.PulseVfxRimAround(centerWorldPos, emerald, 4.2f * scl, 0.44f / spd, 1.90f);
                stage.PulseCinematicPostFx(0.14f, 0.03f, 0.08f, 0.05f, 0.28f / spd);
            }

            float elapsed = 0f;
            while (elapsed < totalDur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / totalDur);

                // Skip stationary approach frames (#0..#1) since supersonic hand-painted arrow already flew in —
                // erupt immediately from piercing tip (#2) -> razor 8-point emerald starburst (#3..#5) -> swirling leaves (#6..#15)!
                if (fbAsset != null)
                {
                    int startFrame = Mathf.Min(2, Mathf.Max(0, fbAsset.Frames - 1));
                    int playSpan = Mathf.Max(1, fbAsset.Frames - startFrame);
                    int frameIdx = Mathf.Clamp(startFrame + Mathf.FloorToInt(u * playSpan), startFrame, fbAsset.Frames - 1);
                    float tailFade = Mathf.Pow(1f - Mathf.Clamp01((u - 0.80f) / 0.20f), 1.25f);
                    if (fbColorMat != null)
                    {
                        ApplyFlipbookTile(fbColorMat, fbAsset, frameIdx, flipX);
                        fbColorMat.SetColor("_BaseColor", new Color(1.12f, 1.20f, 1.12f, tailFade));
                    }
                    if (fbGlowMat != null)
                    {
                        ApplyFlipbookTile(fbGlowMat, fbAsset, frameIdx, flipX);
                        fbGlowMat.SetColor("_BaseColor", new Color(1.28f, 1.78f, 1.38f, tailFade * 0.72f));
                    }
                }

                // Sonic air-refraction ring triggers immediately on piercing starburst (#3)
                float sU = Mathf.Clamp01((u - 0.04f) / 0.40f);
                sonicMat.SetFloat("_Progress", sU);
                sonicMat.SetFloat("_Intensity", (u >= 0.04f && sU < 0.99f) ? Mathf.Sin(sU * Mathf.PI) * 1.10f : 0f);

                // Live emerald stage lighting illuminating forest grass & enemy normal maps!
                if (stage != null)
                {
                    float lEnv = Mathf.Clamp01(u / 0.14f) * Mathf.Pow(1f - Mathf.Clamp01((u - 0.18f) / 0.82f), 1.60f);
                    stage.SetDynamicVfxLight(0, centerWorldPos + new Vector3(0f, 0.30f, -0.58f), emerald, 19.5f * lEnv, 9.0f * scl, 0.14f);
                }

                yield return null;
            }

            if (stage != null) stage.ClearDynamicVfxLight(0);
            for (int i = 0; i < ownedMats.Count; i++) if (ownedMats[i] != null) Destroy(ownedMats[i]);
            if (root != null) Destroy(root);
        }

        // =========================================================================
        // 04. 丽莎 · 三级雷电 (thunder) — Atmospheric Dark HD-2D Thunderhead Skyline Canopy
        //     + REAL Localized Internal Cloud Sheet-Lightning Flashes & Intra-Cloud Spider-Bolts
        //     + Crisp Hand-Painted Bolts + 3D Electric Ground Web + Strobe Stage Illumination
        // =========================================================================
        private void RegisterSharedThunderCloudCanopy(Vector3 footWorldPos, Quaternion camFacing, float scl, float duration)
        {
            if (_thunderStormCloudTex == null) return;
            float now = Time.time;
            if (!_sharedThunderCanopyActive || now > _sharedThunderCanopyEndTime - 0.15f)
            {
                _sharedThunderCanopyActive = true;
                _sharedThunderCanopyEndTime = now + duration + 0.14f;
                _sharedThunderFlashPulse = 0.0f; // Starts dark brooding -> brews with internal flashes -> CRACKS!
                _sharedThunderFlashX = footWorldPos.x;

                // Compute FULL alive target-side formation center & span IMMEDIATELY on Frame 0!
                // Eliminates any left-to-right slide-in as staggered AOE targets register!
                Vector3 fixedCenter = footWorldPos;
                float minX = footWorldPos.x;
                float maxX = footWorldPos.x;
                float safeRightLimitX = float.PositiveInfinity;
                float safeLeftLimitX = float.NegativeInfinity;

                var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
                if (stage != null)
                {
                    bool targetingEnemySide = true;
                    float bestEnemyDist = float.MaxValue;
                    float bestHeroDist = float.MaxValue;
                    for (int i = 0; i < stage.EnemyViews.Count; i++)
                    {
                        var v = stage.EnemyViews[i];
                        if (v == null || !v.gameObject.activeSelf) continue;
                        bestEnemyDist = Mathf.Min(bestEnemyDist, Mathf.Abs(v.FootWorldPos.x - footWorldPos.x));
                    }
                    for (int i = 0; i < stage.HeroViews.Count; i++)
                    {
                        var v = stage.HeroViews[i];
                        if (v == null || !v.gameObject.activeSelf) continue;
                        bestHeroDist = Mathf.Min(bestHeroDist, Mathf.Abs(v.FootWorldPos.x - footWorldPos.x));
                    }
                    targetingEnemySide = bestEnemyDist <= bestHeroDist;

                    var targetList = targetingEnemySide ? stage.EnemyViews : stage.HeroViews;
                    var opposingList = targetingEnemySide ? stage.HeroViews : stage.EnemyViews;

                    Vector3 sum = Vector3.zero;
                    int count = 0;
                    float tMin = float.PositiveInfinity;
                    float tMax = float.NegativeInfinity;
                    for (int i = 0; i < targetList.Count; i++)
                    {
                        var v = targetList[i];
                        if (v == null || !v.gameObject.activeSelf) continue;
                        Vector3 fp = v.FootWorldPos;
                        sum += fp;
                        count++;
                        tMin = Mathf.Min(tMin, fp.x);
                        tMax = Mathf.Max(tMax, fp.x);
                    }
                    if (count > 0)
                    {
                        minX = tMin;
                        maxX = tMax;
                        Vector3 avg = sum / count;
                        fixedCenter = new Vector3((minX + maxX) * 0.5f, avg.y, avg.z);
                    }

                    // Strict opposing-party safe clearance so clouds/arcs NEVER encroach onto heroes (e.g. Akai)!
                    for (int i = 0; i < opposingList.Count; i++)
                    {
                        var v = opposingList[i];
                        if (v == null || !v.gameObject.activeSelf) continue;
                        float ox = v.FootWorldPos.x;
                        if (targetingEnemySide) safeRightLimitX = Mathf.Min(safeRightLimitX, ox - 1.05f);
                        else safeLeftLimitX = Mathf.Max(safeLeftLimitX, ox + 1.05f);
                    }
                }

                _sharedThunderCloudBellyY = fixedCenter.y + 2.88f * scl;
                StartCoroutine(PlaySharedThunderCloudCanopyRoutine(fixedCenter, minX, maxX, safeLeftLimitX, safeRightLimitX, camFacing, scl));
            }
            else
            {
                _sharedThunderCanopyEndTime = Mathf.Max(_sharedThunderCanopyEndTime, now + duration + 0.12f);
                _sharedThunderFlashX = footWorldPos.x;
            }
        }

        private IEnumerator PlaySharedThunderCloudCanopyRoutine(
            Vector3 fixedCenter, float minX, float maxX, float safeLeftLimitX, float safeRightLimitX, Quaternion camFacing, float scl)
        {
            var root = new GameObject("BattleVFX_SharedThunderStormCanopy");
            root.transform.SetParent(transform, false);
            root.transform.position = fixedCenter; // Locked overhead on Frame 0 — ZERO left-to-right slide!
            var ownedMats = new List<Material>(10);

            Texture2D litTex = _thunderStormCloudLitTex != null ? _thunderStormCloudLitTex : _thunderStormCloudTex;

            // Compute exact fixed overhead span over enemy formation (strictly clear of hero party!)
            float formationSpan = Mathf.Max(0f, maxX - minX);
            float fixedSpan = formationSpan > 0.35f
                ? Mathf.Clamp(formationSpan + 0.85f * scl, 3.6f * scl, 5.1f * scl)
                : 2.2f * scl;
            float halfSpread = Mathf.Min(fixedSpan * 0.34f, 1.52f * scl);

            // 3 MAJESTIC HIGH-SKY DARK-INDIGO STORM CLOUD BANKS (exact 2:1 unstretched ratio!)
            // Placed at the golden upper-sky sweet spot (y = 2.80..3.04): rich full storm mass in top 25% of sky,
            // generous headroom above Treant & damage numbers, while bolts rip cleanly out of the flashing dark belly!
            const int lobeCount = 3;
            var lobeTfs = new Transform[lobeCount];
            var lobeMats = new Material[lobeCount];
            var litTfs = new Transform[lobeCount];
            var litMats = new Material[lobeCount];
            float[] lobeY    = {  2.80f, 3.04f, 2.84f };
            float[] lobeZ    = { -0.26f, -0.32f, -0.28f };
            float[] lobeSc   = {  4.45f, 4.75f, 4.20f }; // Exact 2:1 natural unstretched ratio -> fills upper sky cleanly!
            float[] lobeFlip = {  1f,   -1f,    1f    };

            // Clamp right/left lobe X so cloud belly sits right over ALL enemies (including Green Bat) while keeping safe clearance from heroes!
            float[] lobeBaseX = new float[lobeCount];
            lobeBaseX[0] = -halfSpread;
            lobeBaseX[1] = 0.02f * scl;
            lobeBaseX[2] = halfSpread * 1.00f;
            for (int i = 0; i < lobeCount; i++)
            {
                float halfVisW = lobeSc[i] * scl * 0.42f;
                if (!float.IsPositiveInfinity(safeRightLimitX))
                {
                    float maxLocalX = (safeRightLimitX - fixedCenter.x) - halfVisW + 0.30f * scl;
                    if (lobeBaseX[i] > maxLocalX) lobeBaseX[i] = maxLocalX;
                }
                if (!float.IsNegativeInfinity(safeLeftLimitX))
                {
                    float minLocalX = (safeLeftLimitX - fixedCenter.x) + halfVisW - 0.30f * scl;
                    if (lobeBaseX[i] < minLocalX) lobeBaseX[i] = minLocalX;
                }
            }

            for (int i = 0; i < lobeCount; i++)
            {
                // Render storm cloud canopy (+34/+35) IN FRONT of lightning bolt tops (+32/+33) so bolts emerge directly from INSIDE the high cloud belly!
                var cMat = CreateCrispArtMaterial(
                    _thunderStormCloudTex, new Color(1.06f, 1.04f, 1.14f, 0f), new Color(0.75f, 1.85f, 3.85f, 1f),
                    0, false, 0.42f, 1.14f, (int)RenderQueue.Transparent + 34 + (i == 1 ? 1 : 0), CompareFunction.Always);
                cMat.SetFloat("_ShimmerAmp", 0.03f);
                cMat.SetFloat("_ShimmerSpeed", 1.8f + i * 0.35f);
                ownedMats.Add(cMat);
                lobeMats[i] = cMat;

                var lMat = CreateCrispArtMaterial(
                    litTex, new Color(0.78f, 1.75f, 3.65f, 0f), new Color(1.15f, 2.45f, 4.85f, 1f),
                    0, true, 0.45f, 1.32f, (int)RenderQueue.Transparent + 36, CompareFunction.Always);
                lMat.SetFloat("_ShimmerAmp", 0.16f);
                lMat.SetFloat("_ShimmerSpeed", 7.8f + i * 0.6f);
                ownedMats.Add(lMat);
                litMats[i] = lMat;

                float w0 = lobeSc[i] * scl;
                float h0 = w0 * 0.50f;
                lobeTfs[i] = CreateQuadLayer(root.transform, $"StormCloudLobe_{i}", cMat,
                    new Vector3(lobeBaseX[i], lobeY[i] * scl, lobeZ[i]), camFacing, new Vector3(w0 * lobeFlip[i], h0, 1f));
                litTfs[i] = CreateQuadLayer(root.transform, $"StormCloudLit_{i}", lMat,
                    new Vector3(lobeBaseX[i], (lobeY[i] - 0.02f) * scl, lobeZ[i] - 0.02f), camFacing, new Vector3(w0 * lobeFlip[i], h0, 1f));
            }

            // Volumetric soft internal cloud-belly light glow (sandwiched behind front clouds so light radiates from INSIDE!)
            var innerLightMat = CreateVfxQuadMaterial(_bokehOrbTex, new Color(0.52f, 1.45f, 3.65f, 0f), true, (int)RenderQueue.Transparent + 33);
            ownedMats.Add(innerLightMat);
            var innerLightTf = CreateQuadLayer(root.transform, "StormCloud_VolumetricInnerGlow", innerLightMat,
                new Vector3(0f, 2.82f * scl, -0.18f), camFacing, new Vector3(3.4f * scl, 1.40f * scl, 1f));

            // 4 Crisp Violet-Cyan Horizontal Intra-Cloud Spider-Lightning Arcs crackling INSIDE the high dark clouds!
            var intraArcMat = CreateTrailMaterial(new Color(2.6f, 3.8f, 5.8f, 1f), 9.0f, 0.15f, 1.0f, (int)RenderQueue.Transparent + 37);
            ownedMats.Add(intraArcMat);
            var intraArcs = new LineRenderer[4];
            for (int a = 0; a < 4; a++)
            {
                var aGo = new GameObject($"IntraCloudSpiderArc_{a}");
                aGo.transform.SetParent(root.transform, false);
                var lr = aGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.alignment = LineAlignment.View;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = intraArcMat;
                lr.startWidth = (a < 2 ? 0.068f : 0.044f) * scl;
                lr.endWidth = 0.012f * scl;
                lr.numCornerVertices = 2;
                lr.numCapVertices = 2;
                lr.enabled = false;
                intraArcs[a] = lr;
            }

            // LIVING STORM-CLOUD PARTICLE SYMPHONY ("光和粒子感" — strictly bounded in high upper sky over enemy party!):
            float particleBoxW = Mathf.Min(fixedSpan * 0.92f, 4.65f * scl);
            // P1: Churning dark violet-indigo atmospheric storm mist puffs rolling across the high cloud belly
            ParticleSystem cloudMistPs = null;
            if (_stormMistParticleMat != null)
            {
                cloudMistPs = CreateConfiguredParticleSystem(root.transform, "PS_StormCloudRollingMist",
                    new Vector3(-0.06f * scl, 2.84f * scl, -0.22f), _stormMistParticleMat, out _);
                var mm = cloudMistPs.main;
                mm.duration = 2.0f; mm.loop = true;
                mm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
                mm.startSpeed = new ParticleSystem.MinMaxCurve(0.18f * scl, 0.48f * scl);
                mm.startSize = new ParticleSystem.MinMaxCurve(1.25f * scl, 2.05f * scl);
                mm.startRotation = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
                mm.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.55f, 0.50f, 0.78f, 0.42f), new Color(0.32f, 0.42f, 0.68f, 0.34f));
                mm.simulationSpace = ParticleSystemSimulationSpace.Local;
                var mEm = cloudMistPs.emission; mEm.rateOverTime = 24f;
                var mSh = cloudMistPs.shape; mSh.shapeType = ParticleSystemShapeType.Box;
                mSh.scale = new Vector3(particleBoxW, 0.70f * scl, 0.40f);
                var mCol = cloudMistPs.colorOverLifetime; mCol.enabled = true;
                var mistGrad = new Gradient();
                mistGrad.SetKeys(
                    new[] { new GradientColorKey(new Color(0.72f, 0.75f, 1f), 0f), new GradientColorKey(new Color(0.45f, 0.48f, 0.72f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.28f), new GradientAlphaKey(0.65f, 0.72f), new GradientAlphaKey(0f, 1f) });
                mCol.color = mistGrad;
                cloudMistPs.Play();
            }

            // P2: Sparkling ionized cyan-lavender starlight particles shimmering & drifting out of the high storm clouds!
            var ionStarsPs = CreateConfiguredParticleSystem(root.transform, "PS_StormCloudIonStars",
                new Vector3(-0.06f * scl, 2.66f * scl, -0.34f), _pinpointStarParticleMat, out _);
            var im = ionStarsPs.main;
            im.duration = 2.0f; im.loop = true;
            im.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.82f);
            im.startSpeed = new ParticleSystem.MinMaxCurve(0.28f * scl, 1.05f * scl);
            im.startSize = new ParticleSystem.MinMaxCurve(0.060f * scl, 0.155f * scl);
            im.gravityModifier = 0.22f;
            im.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.4f, 3.2f, 5.2f, 0.95f), new Color(2.6f, 1.6f, 5.2f, 0.90f));
            im.simulationSpace = ParticleSystemSimulationSpace.World;
            var iEm = ionStarsPs.emission; iEm.rateOverTime = 52f;
            var iSh = ionStarsPs.shape; iSh.shapeType = ParticleSystemShapeType.Box;
            iSh.scale = new Vector3(particleBoxW, 0.80f * scl, 0.38f);
            var ionFade = new Gradient();
            ionFade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.55f, 0.86f, 1f), 0.55f), new GradientColorKey(new Color(0.62f, 0.42f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.14f), new GradientAlphaKey(0.75f, 0.65f), new GradientAlphaKey(0f, 1f) });
            var iCol = ionStarsPs.colorOverLifetime; iCol.enabled = true; iCol.color = ionFade;
            ionStarsPs.Play();

            // P3: Crisp electric crackle sparks snapping inside & beneath the high charged cloud belly!
            var cloudSparksPs = CreateConfiguredParticleSystem(root.transform, "PS_StormCloudElectricSparks",
                new Vector3(-0.06f * scl, 2.72f * scl, -0.35f), _sparkStreakParticleMat, out var csPsr);
            csPsr.renderMode = ParticleSystemRenderMode.Stretch;
            csPsr.lengthScale = 3.6f;
            csPsr.velocityScale = 0.08f;
            var csm = cloudSparksPs.main;
            csm.duration = 2.0f; csm.loop = true;
            csm.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.32f);
            csm.startSpeed = new ParticleSystem.MinMaxCurve(1.8f * scl, 4.6f * scl);
            csm.startSize = new ParticleSystem.MinMaxCurve(0.030f * scl, 0.068f * scl);
            csm.gravityModifier = 0.35f;
            csm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(2.6f, 3.8f, 5.6f, 1f), new Color(1.6f, 1.2f, 4.8f, 0.95f));
            csm.simulationSpace = ParticleSystemSimulationSpace.World;
            var csEm = cloudSparksPs.emission; csEm.rateOverTime = 36f;
            var csSh = cloudSparksPs.shape; csSh.shapeType = ParticleSystemShapeType.Box;
            csSh.scale = new Vector3(particleBoxW * 0.92f, 0.55f * scl, 0.32f);
            var csCol = cloudSparksPs.colorOverLifetime; csCol.enabled = true; csCol.color = ionFade;
            cloudSparksPs.Play();

            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            float startTime = Time.time;
            float nextIntraRebuild = 0f;
            int intraStep = 0;
            bool brewFlash1 = false;
            bool brewFlash2 = false;
            float arcMinX = -fixedSpan * 0.50f;
            float arcMaxX = Mathf.Min(fixedSpan * 0.44f, float.IsPositiveInfinity(safeRightLimitX) ? 99f : (safeRightLimitX - fixedCenter.x - 0.35f));

            while (Time.time < _sharedThunderCanopyEndTime)
            {
                float now = Time.time;
                float age = now - startTime;
                float remain = Mathf.Max(0f, _sharedThunderCanopyEndTime - now);

                // Smooth IN-PLACE overhead fade-in (0.00->0.22s, ZERO sliding in from the left!)
                float gatherU = Mathf.Clamp01(age / 0.22f);
                float gatherEase = Mathf.SmoothStep(0f, 1f, gatherU);
                float fadeOut = Mathf.Clamp01(remain / 0.26f);
                float alpha = gatherEase * fadeOut;

                if (remain < 0.30f)
                {
                    if (cloudMistPs != null) cloudMistPs.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                    ionStarsPs.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                    cloudSparksPs.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }

                // Snappy Beat 2 (0.15s & 0.27s): Two ominous brewing internal flashes BEFORE vertical bolts slam down at 0.36s!
                if (!brewFlash1 && age >= 0.15f)
                {
                    brewFlash1 = true;
                    _sharedThunderFlashPulse = 0.90f;
                    _sharedThunderFlashX = fixedCenter.x - fixedSpan * 0.26f;
                }
                if (!brewFlash2 && age >= 0.27f)
                {
                    brewFlash2 = true;
                    _sharedThunderFlashPulse = 1.0f;
                    _sharedThunderFlashX = fixedCenter.x + fixedSpan * 0.20f;
                }

                _sharedThunderFlashPulse = Mathf.MoveTowards(_sharedThunderFlashPulse, 0.0f, Time.deltaTime * 7.2f);
                float flash = _sharedThunderFlashPulse;
                float flicker = 0.82f + 0.18f * Mathf.Sin(age * 66.0f);
                float flashSharp = flash * flash * flicker;

                float localFlashX = Mathf.Clamp(_sharedThunderFlashX - fixedCenter.x, arcMinX, arcMaxX);

                for (int i = 0; i < lobeCount; i++)
                {
                    // Pure in-place overhead fade + subtle vertical breath (ZERO horizontal slide or lateral drift!)
                    float xOff = lobeBaseX[i];
                    float bobY = Mathf.Sin(age * (2.0f + i * 0.5f) + i * 1.9f) * 0.035f * scl;
                    float breathe = 1f + 0.022f * Mathf.Sin(age * 3.2f + i * 1.4f);
                    float wLobe = lobeSc[i] * scl * Mathf.Lerp(0.94f, 1.0f, gatherEase) * breathe;
                    float hLobe = wLobe * 0.50f; // Exact 2:1 natural unstretched upper-sky storm cloud!

                    lobeTfs[i].localPosition = new Vector3(xOff, lobeY[i] * scl + bobY, lobeZ[i]);
                    lobeTfs[i].localScale = new Vector3(wLobe * lobeFlip[i], hLobe, 1f);
                    litTfs[i].localPosition = new Vector3(xOff, (lobeY[i] - 0.02f) * scl + bobY, lobeZ[i] - 0.02f);
                    litTfs[i].localScale = new Vector3(wLobe * lobeFlip[i], hLobe, 1f);

                    // Proximity-weighted illumination: the cloud lobe directly above the striking bolt blazes brightest!
                    float prox = Mathf.Exp(-Mathf.Pow((xOff - localFlashX) / Mathf.Max(1.2f, fixedSpan * 0.52f), 2f));
                    float localFlash = flashSharp * (0.38f + 0.62f * prox);

                    float litR = Mathf.Lerp(1.02f, 1.52f, localFlash);
                    float litG = Mathf.Lerp(1.02f, 1.72f, localFlash);
                    float litB = Mathf.Lerp(1.16f, 2.25f, localFlash);
                    lobeMats[i].SetColor("_BaseColor", new Color(litR, litG, litB, alpha * (i == 1 ? 0.96f : 0.90f)));
                    litMats[i].SetColor("_BaseColor", new Color(0.85f, 1.85f, 3.85f, alpha * (0.08f + localFlash * 1.25f)));
                }

                // Volumetric internal cloud light tucked STRICTLY inside the high dark cloud banks!
                float innerLightX = Mathf.Clamp(localFlashX, arcMinX + 0.45f * scl, arcMaxX - 0.70f * scl);
                innerLightTf.localPosition = new Vector3(innerLightX, 2.78f * scl, -0.18f);
                innerLightTf.localScale = new Vector3((2.2f + flashSharp * 1.15f) * scl, (1.10f + flashSharp * 0.40f) * scl, 1f);
                innerLightMat.SetColor("_BaseColor", new Color(0.58f, 1.55f, 3.85f, alpha * (0.04f + flashSharp * 0.44f)));
                if (stage != null && flashSharp > 0.15f)
                {
                    stage.SetDynamicVfxLight(1, fixedCenter + new Vector3(localFlashX, 2.78f * scl, -0.65f),
                        new Color(0.54f, 0.82f, 1.0f), 16.0f * flashSharp * alpha, 11.5f * scl, 0.14f);
                }

                // 4 Crisp horizontal intra-cloud violet-cyan spider-lightning arcs STRICTLY inside high upper-sky cloud bounds!
                float sympX = Mathf.Clamp(localFlashX > 0f ? localFlashX - fixedSpan * 0.38f : localFlashX + fixedSpan * 0.34f, arcMinX, arcMaxX);
                bool showIntra = flash > 0.34f && alpha > 0.25f;
                if (showIntra && now >= nextIntraRebuild)
                {
                    nextIntraRebuild = now + 0.036f;
                    intraStep++;
                    float sd = intraStep * 13.37f + localFlashX * 3.1f;
                    Vector3 hotSpot = new Vector3(localFlashX, 2.76f * scl, -0.35f);
                    float end0X = Mathf.Clamp(localFlashX - 1.85f * scl, arcMinX, arcMaxX);
                    float end1X = Mathf.Clamp(localFlashX + 1.55f * scl, arcMinX, arcMaxX);
                    PopulateJaggedLightningArc(intraArcs[0], hotSpot,
                        new Vector3(end0X, 2.94f * scl, -0.35f), 0.20f * scl, 9, sd);
                    PopulateJaggedLightningArc(intraArcs[1], hotSpot,
                        new Vector3(end1X, 2.90f * scl, -0.35f), 0.18f * scl, 8, sd + 19.4f);
                    float end2A = Mathf.Clamp(sympX - 1.15f * scl, arcMinX, arcMaxX);
                    float end2B = Mathf.Clamp(sympX + 1.15f * scl, arcMinX, arcMaxX);
                    PopulateJaggedLightningArc(intraArcs[2], new Vector3(end2A, 2.82f * scl, -0.35f),
                        new Vector3(end2B, 3.00f * scl, -0.35f), 0.16f * scl, 8, sd + 41.7f);
                    float end3X = Mathf.Clamp(localFlashX + (localFlashX > 0f ? -1.25f : 1.15f) * scl, arcMinX, arcMaxX);
                    PopulateJaggedLightningArc(intraArcs[3], hotSpot + new Vector3(0.08f * scl, 0.06f * scl, 0f),
                        new Vector3(end3X, 2.60f * scl, -0.35f), 0.15f * scl, 7, sd + 67.1f);
                }
                for (int a = 0; a < 4; a++) intraArcs[a].enabled = showIntra;

                yield return null;
            }

            if (stage != null) stage.ClearDynamicVfxLight(1);
            _sharedThunderCanopyActive = false;
            for (int i = 0; i < ownedMats.Count; i++) if (ownedMats[i] != null) Destroy(ownedMats[i]);
            if (root != null) Destroy(root);
        }

        private IEnumerator PlayFlagshipThunder3DRoutine(
            Vector3 footWorldPos, Vector3 centerWorldPos, bool reverseDirection,
            float scaleMultiplier, float speedScale, float targetWorldHeight)
        {
            EnsureUltimate3DResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier * ComputeTargetFitMultiplier(targetWorldHeight, 1.15f, 0.40f, 0.88f, 1.35f), 0.78f, 1.55f);
            float totalDur = 1.54f / spd;
            // Snappy 3-Beat Rhythm: 0.00->0.14s dark cloud gathers -> 0.15->0.36s brewing internal flashes -> 0.36s CRACK! bolts slam down!
            float strikeDelay = 0.36f / spd;
            float hitAt = 0.38f / spd;

            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            if (stage != null) stage.RequestVfxArenaDim(0.62f, totalDur * 0.82f);

            var root = new GameObject("BattleVFX_Flagship_Thunder3D");
            root.transform.SetParent(transform, false);
            root.transform.position = footWorldPos;
            var ownedMats = new List<Material>(10);

            Quaternion camFacing = GetCameraFacingRotation(centerWorldPos);
            RegisterSharedThunderCloudCanopy(footWorldPos, camFacing, scl, totalDur);

            var fbAsset = GetOrLoadAsset(PackBlender, "thunder");
            ConfigureCrispFlipbookAsset(fbAsset);
            bool flipX = fbAsset != null && (reverseDirection ? !fbAsset.DefaultFlipX : fbAsset.DefaultFlipX);

            // 1. Hero Bolts: Unified sky-to-ground height so EVERY enemy (tall Treant AND low Green Bat) connects cleanly
            //    straight into the EXACT SAME high-altitude storm cloud belly (ZERO gap below, ZERO poking above cloud!)
            float aspect = (fbAsset != null && fbAsset.FrameH > 0) ? (float)fbAsset.FrameW / fbAsset.FrameH : 1f;
            float cloudBellyLocalY = Mathf.Max(2.55f, (_sharedThunderCloudBellyY > 0.5f ? _sharedThunderCloudBellyY : footWorldPos.y + 2.86f) - footWorldPos.y);
            // Active vertical bolt inside thunder.png ends around tileV=0.66..0.72 -> scale worldH so tileV=0.68 sits cleanly inside the high cloud belly!
            float worldH = Mathf.Clamp((cloudBellyLocalY + 0.55f) / 0.66f, 4.95f, 5.75f);
            float worldW = worldH * aspect * 0.42f; // Sleek majestic vertical bolt — stays 1.1+ full world units clear of Akai!
            Vector3 quadOffset = fbAsset != null
                ? ComputeFlipbookQuadOffset(fbAsset, worldW, worldH, flipX)
                : new Vector3(0f, 1.95f, 0f);

            var artPivot = new GameObject("ThunderHandArt_Pivot").transform;
            artPivot.SetParent(root.transform, false);
            artPivot.localPosition = new Vector3(0f, 0f, -0.22f);
            artPivot.localRotation = camFacing;

            Material fbColorMat = null;
            Material fbGlowMat = null;
            if (fbAsset != null && fbAsset.FrontColor != null)
            {
                fbColorMat = CreateCrispArtMaterial(
                    fbAsset.FrontColor, new Color(1.16f, 1.20f, 1.28f, 0f), new Color(0.55f, 1.85f, 4.20f, 1f),
                    0, false, 0.92f, 1.26f, (int)RenderQueue.Transparent + 32, CompareFunction.Always);
                fbColorMat.SetFloat("_ShimmerAmp", 0.08f);
                fbColorMat.SetFloat("_ShimmerSpeed", 5.0f);
                fbColorMat.SetFloat("_TopFeather", 0.68f);
                ownedMats.Add(fbColorMat);
                ApplyFlipbookTile(fbColorMat, fbAsset, 0, flipX);
                CreateQuadLayer(artPivot, "ThunderHandArt_Color", fbColorMat, quadOffset, Quaternion.identity, new Vector3(worldW, worldH, 1f));
            }
            if (fbAsset != null && fbAsset.FrontGlow != null)
            {
                fbGlowMat = CreateCrispArtMaterial(
                    fbAsset.FrontGlow, new Color(1.32f, 1.68f, 2.20f, 0f), new Color(0.65f, 2.15f, 4.50f, 1f),
                    0, true, 0.75f, 1.22f, (int)RenderQueue.Transparent + 33, CompareFunction.Always);
                fbGlowMat.SetFloat("_ShimmerAmp", 0.11f);
                fbGlowMat.SetFloat("_ShimmerSpeed", 5.6f);
                fbGlowMat.SetFloat("_TopFeather", 0.68f);
                ownedMats.Add(fbGlowMat);
                ApplyFlipbookTile(fbGlowMat, fbAsset, 0, flipX);
                CreateQuadLayer(artPivot, "ThunderHandArt_Glow", fbGlowMat, quadOffset + new Vector3(0f, 0f, -0.02f), Quaternion.identity, new Vector3(worldW, worldH, 1f));
            }

            // 1B. Live 3D Jagged Sky-to-Trunk Lightning Leader Bridge (rendered BEHIND dark clouds at Queue +33 — ZERO round bokeh balls!)
            var leaderBridgeMat = CreateTrailMaterial(new Color(2.4f, 3.8f, 5.8f, 1f), 11.0f, 0.12f, 1.0f, (int)RenderQueue.Transparent + 33);
            ownedMats.Add(leaderBridgeMat);
            var leaderBridgeGo = new GameObject("ThunderCloudLeaderBridge3D");
            leaderBridgeGo.transform.SetParent(root.transform, false);
            var leaderBridgeLr = leaderBridgeGo.AddComponent<LineRenderer>();
            leaderBridgeLr.useWorldSpace = false;
            leaderBridgeLr.alignment = LineAlignment.View;
            leaderBridgeLr.shadowCastingMode = ShadowCastingMode.Off;
            leaderBridgeLr.receiveShadows = false;
            leaderBridgeLr.sharedMaterial = leaderBridgeMat;
            leaderBridgeLr.startWidth = 0.085f * scl;
            leaderBridgeLr.endWidth = 0.045f * scl;
            leaderBridgeLr.numCornerVertices = 2;
            leaderBridgeLr.numCapVertices = 2;
            leaderBridgeLr.enabled = false;

            // 2. Procedural 3D Branching High-Voltage Ground Web (Style=3, tightly localized under target feet!)
            var floorWebMat = CreateFloorSealMaterial(3, new Color(0.38f, 1.88f, 3.85f, 1f), new Color(3.6f, 4.5f, 5.4f, 1f), 0f, 0f, (int)RenderQueue.Transparent + 6);
            ownedMats.Add(floorWebMat);
            CreateQuadLayer(root.transform, "Floor_ElectricWeb", floorWebMat,
                new Vector3(0f, 0.034f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one * (2.15f * scl));

            // 3. Full-Res Screen-Space Electric Shockwave Refraction!
            var shockMat = CreateDistortionMaterial(0, new Color(0.45f, 2.15f, 4.2f, 1f), new Color(3.4f, 4.4f, 5.2f, 1f), 0.040f, 0.009f, (int)RenderQueue.Transparent + 38);
            ownedMats.Add(shockMat);
            CreateQuadLayer(root.transform, "ThunderShockRefraction", shockMat,
                new Vector3(0f, 0.45f * scl, -0.32f), camFacing, Vector3.one * (2.85f * scl));

            // 4. Two Ultra-Thin Live 3D Ground-Crackle Arcs
            var microArcMat = CreateTrailMaterial(new Color(2.4f, 3.8f, 5.2f, 1f), 8.0f, 0.16f, 0.92f, (int)RenderQueue.Transparent + 35);
            ownedMats.Add(microArcMat);
            var microArcs = new LineRenderer[2];
            for (int b = 0; b < microArcs.Length; b++)
            {
                var bGo = new GameObject($"ThunderMicroCrackle3D_{b}");
                bGo.transform.SetParent(root.transform, false);
                var lr = bGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.alignment = LineAlignment.View;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = microArcMat;
                lr.startWidth = 0.044f * scl;
                lr.endWidth = 0.014f * scl;
                lr.numCornerVertices = 2;
                lr.numCapVertices = 2;
                lr.enabled = false;
                microArcs[b] = lr;
            }

            // 5. Crisp Stretched Electric Sparks + Pinpoint Ionized Stars (bursts shifted to post-brew strikeDelay!)
            var sparkPs = CreateConfiguredParticleSystem(root.transform, "PS_ThunderSparks", new Vector3(0f, 0.22f * scl, -0.20f), _sparkStreakParticleMat, out var spPsr);
            spPsr.renderMode = ParticleSystemRenderMode.Stretch;
            spPsr.lengthScale = 4.2f;
            spPsr.velocityScale = 0.09f;
            var spm = sparkPs.main;
            spm.duration = totalDur; spm.loop = false;
            spm.startLifetime = new ParticleSystem.MinMaxCurve(0.22f / spd, 0.52f / spd);
            spm.startSpeed = new ParticleSystem.MinMaxCurve(3.6f * scl * spd, 8.8f * scl * spd);
            spm.startSize = new ParticleSystem.MinMaxCurve(0.038f * scl, 0.088f * scl);
            spm.gravityModifier = 0.58f * spd * spd;
            spm.simulationSpace = ParticleSystemSimulationSpace.World;
            spm.startColor = new ParticleSystem.MinMaxGradient(new Color(3.6f, 4.4f, 5.2f, 1f), new Color(0.38f, 1.85f, 4.4f, 1f));
            var spEm = sparkPs.emission; spEm.rateOverTime = 0f;
            spEm.SetBursts(new[]
            {
                new ParticleSystem.Burst(strikeDelay + 0.01f / spd, 24),
                new ParticleSystem.Burst(strikeDelay + 0.36f / spd, 22),
                new ParticleSystem.Burst(strikeDelay + 0.72f / spd, 20),
                new ParticleSystem.Burst(strikeDelay + 0.96f / spd, 16),
            });
            var spSh = sparkPs.shape; spSh.shapeType = ParticleSystemShapeType.Hemisphere; spSh.radius = 0.42f * scl;
            var spCol = sparkPs.colorOverLifetime; spCol.enabled = true;
            var elecGrad = new Gradient();
            elecGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.45f, 0.88f, 1f), 0.5f), new GradientColorKey(new Color(0.28f, 0.36f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            spCol.color = elecGrad;
            sparkPs.Play();

            var starPs = CreateConfiguredParticleSystem(root.transform, "PS_ThunderPinpointStars", new Vector3(0f, 0.95f * scl, -0.24f), _pinpointStarParticleMat, out _);
            var sm = starPs.main;
            sm.duration = totalDur; sm.loop = false;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f / spd, 0.72f / spd);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.7f * scl * spd, 2.2f * scl * spd);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.055f * scl, 0.145f * scl);
            sm.gravityModifier = -0.25f * spd * spd;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.65f, 2.2f, 4.4f, 0.82f), new Color(2.4f, 3.2f, 4.6f, 0.76f));
            var sEm = starPs.emission; sEm.rateOverTime = 0f;
            sEm.SetBursts(new[] { new ParticleSystem.Burst(strikeDelay + 0.02f / spd, 14), new ParticleSystem.Burst(strikeDelay + 0.40f / spd, 12) });
            var sSh = starPs.shape; sSh.shapeType = ParticleSystemShapeType.Box; sSh.scale = new Vector3(1.45f * scl, 2.2f * scl, 0.55f);
            var sCol = starPs.colorOverLifetime; sCol.enabled = true; sCol.color = elecGrad;
            starPs.Play();

            Color boltBlue = new Color(0.46f, 0.84f, 1.0f, 1f);
            Color boltWhite = new Color(0.92f, 0.96f, 1.0f, 1f);

            float elapsed = 0f;
            float nextArcRebuild = 0f;
            int arcStep = 0;
            bool hit1 = false, hit2 = false, hit3 = false;
            while (elapsed < totalDur)
            {
                elapsed += Time.deltaTime;
                bool strikeStarted = elapsed >= strikeDelay;
                float boltU = strikeStarted
                    ? Mathf.Clamp01((elapsed - strikeDelay) / Mathf.Max(0.05f, totalDur - strikeDelay))
                    : 0f;
                int frameIdx = (strikeStarted && fbAsset != null)
                    ? Mathf.Clamp(Mathf.FloorToInt(boltU * fbAsset.Frames), 0, fbAsset.Frames - 1)
                    : 0;

                // Sync strobe intensity EXACTLY with post-brew thunder.png lightning strike frames!
                float strikeEnv = 0f;
                if (strikeStarted)
                {
                    strikeEnv = 0.05f;
                    if (frameIdx <= 1 || frameIdx == 5 || frameIdx == 6 || frameIdx == 10 || frameIdx == 11 || frameIdx == 13 || frameIdx == 14)
                        strikeEnv = 1.0f;
                    else if (frameIdx == 2 || frameIdx == 4 || frameIdx == 9 || frameIdx == 12)
                        strikeEnv = 0.50f;

                    if (strikeEnv >= 0.95f)
                    {
                        _sharedThunderFlashPulse = 1.0f;
                        _sharedThunderFlashX = footWorldPos.x;
                    }
                }

                if (!hit1 && elapsed >= hitAt)
                {
                    hit1 = true;
                    if (stage != null)
                    {
                        stage.TriggerCameraShake(0.13f, 0.18f / spd);
                        stage.PulseVfxRimAround(centerWorldPos, boltBlue, 5.2f * scl, 0.90f / spd, 2.20f);
                        stage.PulseSkyFlash(boltWhite, 0.82f, 0.11f / spd);
                        stage.PulseCinematicPostFx(0.18f, 0.04f, 0.14f, 0.10f, 0.36f / spd);
                    }
                }
                if (strikeStarted && !hit2 && frameIdx >= 5)
                {
                    hit2 = true;
                    if (stage != null)
                    {
                        stage.TriggerCameraShake(0.09f, 0.12f / spd);
                        stage.PulseSkyFlash(boltBlue, 0.62f, 0.10f / spd);
                    }
                }
                if (strikeStarted && !hit3 && frameIdx >= 10)
                {
                    hit3 = true;
                    if (stage != null)
                    {
                        stage.TriggerCameraShake(0.09f, 0.12f / spd);
                        stage.PulseSkyFlash(boltBlue, 0.55f, 0.09f / spd);
                    }
                }

                float boltIn = strikeStarted ? Mathf.Clamp01(boltU / 0.04f) : 0f;
                float boltOut = Mathf.Pow(1f - Mathf.Clamp01((boltU - 0.86f) / 0.14f), 1.25f);
                float artAlpha = boltIn * boltOut;
                if (fbColorMat != null && fbAsset != null)
                {
                    ApplyFlipbookTile(fbColorMat, fbAsset, frameIdx, flipX);
                    fbColorMat.SetColor("_BaseColor", new Color(1.16f, 1.20f, 1.28f, artAlpha));
                }
                if (fbGlowMat != null && fbAsset != null)
                {
                    ApplyFlipbookTile(fbGlowMat, fbAsset, frameIdx, flipX);
                    fbGlowMat.SetColor("_BaseColor", new Color(1.32f, 1.68f, 2.20f, artAlpha * (0.48f + 0.38f * strikeEnv)));
                }

                // Drive live 3D leader bridge right from inside the high dark cloud belly down into the hand-painted lightning trunk!
                bool showLeader = strikeStarted && strikeEnv > 0.45f && artAlpha > 0.15f;
                leaderBridgeLr.enabled = showLeader;

                // During brew phase (0.16->0.36s), subtle ground static crackle warns right beneath the enemy's feet!
                bool brewStatic = !strikeStarted && elapsed >= strikeDelay * 0.45f;
                bool showMicro = strikeEnv > 0.75f || (brewStatic && (Mathf.Sin(elapsed * 42f) > 0.35f));
                if ((showMicro || showLeader) && elapsed >= nextArcRebuild)
                {
                    nextArcRebuild = elapsed + 0.042f / spd;
                    arcStep++;
                    float sd = arcStep * 9.13f + footWorldPos.x * 2.1f;
                    if (showLeader)
                    {
                        PopulateJaggedLightningArc(leaderBridgeLr,
                            new Vector3(0f, cloudBellyLocalY + 0.12f, -0.24f),
                            new Vector3(0f, 0.95f, -0.22f), 0.22f * scl, 9, sd + 3.7f);
                    }
                    if (showMicro)
                    {
                        float mReach = strikeStarted ? 0.48f : 0.30f;
                        PopulateJaggedLightningArc(microArcs[0], new Vector3(0f, 0.12f, -0.05f),
                            new Vector3(-mReach * scl, 0.26f * scl, -0.10f), 0.20f * scl, 7, sd);
                        PopulateJaggedLightningArc(microArcs[1], new Vector3(0f, 0.12f, -0.05f),
                            new Vector3(mReach * scl, 0.22f * scl, -0.10f), 0.20f * scl, 7, sd + 11.7f);
                    }
                }
                for (int b = 0; b < microArcs.Length; b++) microArcs[b].enabled = showMicro;

                float preStaticWeb = !strikeStarted ? Mathf.Clamp01((elapsed - strikeDelay * 0.40f) / (strikeDelay * 0.60f)) * 0.24f : 0f;
                float webFade = strikeStarted
                    ? Mathf.Clamp01(boltU / 0.05f) * Mathf.Pow(1f - Mathf.Clamp01((boltU - 0.24f) / 0.76f), 1.30f) * (0.68f + 1.05f * strikeEnv)
                    : preStaticWeb;
                floorWebMat.SetFloat("_Intensity", webFade);

                if (elapsed >= hitAt)
                {
                    float swU = Mathf.Clamp01((elapsed - hitAt) / (0.36f / spd));
                    shockMat.SetFloat("_Progress", swU);
                    shockMat.SetFloat("_Intensity", swU < 0.99f ? Mathf.Sin(swU * Mathf.PI) * 1.08f : 0f);
                }

                if (stage != null)
                {
                    float lInt = 28f * strikeEnv + 5.5f * webFade;
                    stage.SetDynamicVfxLight(0, centerWorldPos + new Vector3(0f, 1.10f, -0.70f),
                        Color.Lerp(boltBlue, boltWhite, strikeEnv * 0.50f), lInt, 14.5f * scl, 0.14f);
                }

                yield return null;
            }

            if (stage != null) stage.ClearDynamicVfxLight(0);
            for (int i = 0; i < ownedMats.Count; i++) if (ownedMats[i] != null) Destroy(ownedMats[i]);
            if (root != null) Destroy(root);
        }
    }
}
