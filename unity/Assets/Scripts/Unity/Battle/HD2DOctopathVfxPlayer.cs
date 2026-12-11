using System;
using System.Collections;
using System.Collections.Generic;
using RainbowEngine.Unity.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// Set C ("octopath"): Native Unity 6 URP Real-Time 3D Volumetric HD-2D VFX Engine.
    /// Delivers authentic Octopath Traveler I & II visual contrast:
    /// crisp pixel-art combatants surrounded by lush 60fps 3D glowing volumetric meshes,
    /// UV-scrolling noise shaders, razor-sharp 3D crescent blade arcs, rotating SDF floor magic sigils,
    /// branching 3D lightning bolts, falling 3D meteors, black-hole singularities, real-time HDR Bloom,
    /// and dynamic URP Point Lights — all 100% target-body-size adaptive!
    /// </summary>
    public sealed class HD2DOctopathVfxPlayer : MonoBehaviour
    {
        private Shader _scrollShader;
        private Shader _slashShader;
        private Shader _sigilShader;
        private Shader _billboardShader;
        private Material _softOrbParticleMat;
        private Material _diamondSparkMat;
        private Material _pixelSquareMat;
        private Material _pixelStarMat;

        private Mesh _quadMesh;
        private Mesh _slashArcMesh;
        private Mesh _cylinderMesh;
        private Mesh _coneMesh;
        private Mesh _sphereMesh;
        private Mesh _ringMesh;
        private Mesh _iceLanceMesh;

        private void EnsureResources()
        {
            if (_scrollShader == null)
                _scrollShader = Shader.Find("RainbowEngine/OctopathVfxScroll") ?? Resources.Load<Shader>("Shaders/OctopathVfxScroll");
            if (_slashShader == null)
                _slashShader = Shader.Find("RainbowEngine/OctopathSlashArc") ?? Resources.Load<Shader>("Shaders/OctopathSlashArc");
            if (_sigilShader == null)
                _sigilShader = Shader.Find("RainbowEngine/OctopathMagicSigil") ?? Resources.Load<Shader>("Shaders/OctopathMagicSigil");
            if (_billboardShader == null)
                _billboardShader = Shader.Find("RainbowEngine/HD2DVfxBillboard") ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard");

            if (_quadMesh == null) _quadMesh = BuildCenteredQuad();
            if (_slashArcMesh == null) _slashArcMesh = BuildSlashRibbonMesh(32, 0.56f, 1.0f, 215f);
            if (_cylinderMesh == null) _cylinderMesh = BuildOpenCylinderMesh(28, 0.5f, 0.5f, 1f);
            if (_coneMesh == null) _coneMesh = BuildOpenCylinderMesh(28, 0.22f, 0.72f, 1f);
            if (_sphereMesh == null) _sphereMesh = BuildUvSphereMesh(20, 14);
            if (_ringMesh == null) _ringMesh = BuildFlatRingMesh(36, 0.42f, 1.0f);
            if (_iceLanceMesh == null) _iceLanceMesh = BuildIceLanceMesh();

            if (_softOrbParticleMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                _softOrbParticleMat = new Material(sh) { name = "Octopath_SoftBokehMat" };
                _softOrbParticleMat.SetTexture("_BaseMap", JRPGUiArt.BokehOrbTexture != null ? JRPGUiArt.BokehOrbTexture : Texture2D.whiteTexture);
                _softOrbParticleMat.SetColor("_BaseColor", Color.white);
                _softOrbParticleMat.SetFloat("_Surface", 1f);
                _softOrbParticleMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                _softOrbParticleMat.SetFloat("_DstBlend", (float)BlendMode.One);
                _softOrbParticleMat.SetFloat("_ZWrite", 0f);
                _softOrbParticleMat.renderQueue = (int)RenderQueue.Transparent + 36;
            }

            if (_diamondSparkMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                _diamondSparkMat = new Material(sh) { name = "Octopath_DiamondSparkMat" };
                _diamondSparkMat.SetTexture("_BaseMap", BuildStarSparkTexture());
                _diamondSparkMat.SetColor("_BaseColor", Color.white);
                _diamondSparkMat.SetFloat("_Surface", 1f);
                _diamondSparkMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                _diamondSparkMat.SetFloat("_DstBlend", (float)BlendMode.One);
                _diamondSparkMat.SetFloat("_ZWrite", 0f);
                _diamondSparkMat.renderQueue = (int)RenderQueue.Transparent + 38;
            }

            if (_pixelSquareMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                _pixelSquareMat = new Material(sh) { name = "Flagship_PixelSquareMat" };
                _pixelSquareMat.SetTexture("_BaseMap", BuildCrispPixelSquareTexture());
                _pixelSquareMat.SetColor("_BaseColor", Color.white);
                _pixelSquareMat.SetFloat("_Surface", 1f);
                _pixelSquareMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                _pixelSquareMat.SetFloat("_DstBlend", (float)BlendMode.One);
                _pixelSquareMat.SetFloat("_ZWrite", 0f);
                _pixelSquareMat.renderQueue = (int)RenderQueue.Transparent + 40;
            }

            if (_pixelStarMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                _pixelStarMat = new Material(sh) { name = "Flagship_PixelStarMat" };
                _pixelStarMat.SetTexture("_BaseMap", BuildCrispPixelStarTexture());
                _pixelStarMat.SetColor("_BaseColor", Color.white);
                _pixelStarMat.SetFloat("_Surface", 1f);
                _pixelStarMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                _pixelStarMat.SetFloat("_DstBlend", (float)BlendMode.One);
                _pixelStarMat.SetFloat("_ZWrite", 0f);
                _pixelStarMat.renderQueue = (int)RenderQueue.Transparent + 41;
            }
        }

        public float GetDurationForKey(string key)
        {
            switch (key)
            {
                case "slash": return 0.56f;
                case "double_slash": return 0.72f;
                case "crit_slash": return 0.85f;
                case "hit_spark": return 0.48f;
                case "fire": return 1.28f;
                case "fire_ring": return 1.15f;
                case "meteor": return 1.62f;
                case "dark_fire": return 1.25f;
                case "explosion": return 1.18f;
                case "storm": return 1.32f;
                case "ice": return 1.26f;
                case "thunder": return 1.12f;
                case "holy": return 1.48f;
                case "dark": return 1.56f;
                case "heal": return 1.32f;
                case "defend": return 1.24f;
                case "buff_atk": return 1.18f;
                case "thunder_slash": return 0.96f;
                default: return 0.90f;
            }
        }

        public Coroutine PlayEffect(
            string vfxKey, Vector3 footPos, Vector3 centerPos,
            bool reverseDir, float scaleMul, float speedScale, float targetHeight)
        {
            EnsureResources();
            string key = string.IsNullOrWhiteSpace(vfxKey) ? "slash" : vfxKey.Trim().ToLowerInvariant();
            float fit = HD2DBattleVfxSystem.ComputeTargetFitMultiplier(
                targetHeight > 0.05f ? targetHeight : 1.0f, 1.0f, 0.58f, 0.78f, 1.68f);
            float S = Mathf.Clamp(scaleMul, 0.45f, 2.6f) * fit;
            float spd = Mathf.Max(0.5f, speedScale);

            switch (key)
            {
                case "slash":
                    return StartCoroutine(PlaySlashRoutine(centerPos, reverseDir, S, spd, isDouble: false, isCrit: false));
                case "double_slash":
                    return StartCoroutine(PlaySlashRoutine(centerPos, reverseDir, S, spd, isDouble: true, isCrit: false));
                case "crit_slash":
                    return StartCoroutine(PlaySlashRoutine(centerPos, reverseDir, S * 1.15f, spd, isDouble: true, isCrit: true));
                case "hit_spark":
                    return StartCoroutine(PlayHitSparkRoutine(centerPos, S, spd));
                case "fire":
                    return StartCoroutine(PlayFireVortexRoutine(footPos, S, spd, isDark: false));
                case "dark_fire":
                    return StartCoroutine(PlayFireVortexRoutine(footPos, S, spd, isDark: true));
                case "fire_ring":
                    return StartCoroutine(PlayFireRingRoutine(footPos, S, spd));
                case "meteor":
                    return StartCoroutine(PlayMeteorUltimateRoutine(footPos, S, spd));
                case "explosion":
                    return StartCoroutine(PlayExplosionRoutine(footPos, centerPos, S, spd));
                case "storm":
                    return StartCoroutine(PlayStormTornadoRoutine(footPos, S, spd));
                case "ice":
                    return StartCoroutine(PlayIceLancesRoutine(footPos, S, spd));
                case "thunder":
                    return StartCoroutine(PlayThunderStrikeRoutine(footPos, S, spd));
                case "holy":
                    return StartCoroutine(PlayHolyPillarUltimateRoutine(footPos, S, spd));
                case "dark":
                    return StartCoroutine(PlayDarkSingularityUltimateRoutine(footPos, centerPos, S, spd));
                case "heal":
                    return StartCoroutine(PlayHealVeilRoutine(footPos, S, spd));
                case "defend":
                    return StartCoroutine(PlayDefendShieldRoutine(footPos, centerPos, S, spd));
                case "buff_atk":
                    return StartCoroutine(PlayBuffAtkAuraRoutine(footPos, S, spd));
                case "thunder_slash":
                    return StartCoroutine(PlayThunderSlashRoutine(footPos, centerPos, reverseDir, S, spd));
                default:
                    return StartCoroutine(PlaySlashRoutine(centerPos, reverseDir, S, spd, isDouble: false, isCrit: false));
            }
        }

        /// <summary>
        /// Dramatic Octopath-style latent-power / divine-skill charge ring + rising aura around the caster!
        /// </summary>
        public Coroutine PlayUltimateChargeAura(
            Vector3 casterFootPos,
            Color accentColor,
            float duration,
            float targetHeight = 1.0f,
            Transform followTarget = null,
            float footOffsetX = 0f,
            float groundY = float.NaN)
        {
            EnsureResources();
            return StartCoroutine(PlayChargeAuraRoutine(
                casterFootPos, accentColor, Mathf.Max(0.24f, duration), targetHeight,
                followTarget, footOffsetX, groundY));
        }

        private IEnumerator PlayChargeAuraRoutine(
            Vector3 footPos,
            Color accent,
            float dur,
            float targetH,
            Transform followTarget,
            float footOffsetX,
            float groundY)
        {
            var root = new GameObject("Octopath_UltimateCharge");
            root.transform.SetParent(transform, false);
            float floorY = float.IsNaN(groundY) ? footPos.y : groundY;
            root.transform.position = followTarget != null
                ? new Vector3(followTarget.position.x + footOffsetX, floorY, followTarget.position.z)
                : new Vector3(footPos.x, floorY, footPos.z);

            float S = Mathf.Clamp(targetH, 0.85f, 1.65f);
            var mats = new List<Material>();
            Color core = new Color(2.1f, 1.95f, 1.45f, 1f);
            Color hdr = new Color(accent.r * 1.85f, accent.g * 1.85f, accent.b * 1.85f, 1f);

            // Outer rotating floor rune circle + crisp inner counter-rotating seal (ZERO clunky cylinder!)
            var sigilMat = CreateSigilMat(hdr, core, 2.1f, 8f);
            mats.Add(sigilMat);
            var sigilGo = SpawnMesh(root.transform, "ChargeSigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.048f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1.88f * S, 1.88f * S, 1f));

            var innerMat = CreateSigilMat(core, hdr, 1.6f, 6f);
            mats.Add(innerMat);
            var innerGo = SpawnMesh(root.transform, "ChargeInnerSigil", _quadMesh, innerMat,
                new Vector3(0f, 0.056f, 0f), Quaternion.Euler(90f, 0f, 30f), new Vector3(1.18f * S, 1.18f * S, 1f));

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0.72f, -0.30f), accent, 4.8f);
            SpawnPixelSparkles(root.transform, new Vector3(0f, 0.14f, 0f), accent, 16, 0.62f * S, -0.48f, 1.15f, 2.5f, 0.075f, 0.15f, true);

            float t = 0f;
            while (t < dur)
            {
                if (followTarget != null)
                {
                    root.transform.position = new Vector3(followTarget.position.x + footOffsetX, floorY, followTarget.position.z);
                }

                float u = Mathf.Clamp01(t / dur);
                // Crisp 3-beat choreography: fast snap-unfold [0..0.25] -> steady charge -> release surge & clean fade [0.72..1]
                float unfold = EaseOutCubic(Mathf.Clamp01(u / 0.25f));
                float fadeOut = u < 0.72f ? 1f : Mathf.Clamp01(1f - (u - 0.72f) / 0.28f);
                float releasePulse = u >= 0.68f && u <= 0.88f
                    ? (1f + 0.42f * Mathf.Sin(((u - 0.68f) / 0.20f) * Mathf.PI))
                    : 1f;

                float sc = Mathf.Lerp(0.38f, 1.04f, unfold) + (u > 0.70f ? (u - 0.70f) * 0.65f : 0f);
                sigilGo.transform.localScale = new Vector3(1.88f * S * sc, 1.88f * S * sc, 1f);
                sigilGo.transform.localRotation = Quaternion.Euler(90f, 0f, u * 95f);
                sigilMat.SetFloat("_Progress", u);
                sigilMat.SetFloat("_Intensity", unfold * fadeOut * releasePulse * 1.15f);

                float inSc = Mathf.Lerp(0.30f, 1.0f, unfold) * (u > 0.72f ? Mathf.Lerp(1.0f, 1.22f, (u - 0.72f) / 0.28f) : 1f);
                innerGo.transform.localScale = new Vector3(1.18f * S * inSc, 1.18f * S * inSc, 1f);
                innerGo.transform.localRotation = Quaternion.Euler(90f, 0f, 30f - u * 145f);
                innerMat.SetFloat("_Progress", u);
                innerMat.SetFloat("_Intensity", unfold * fadeOut * releasePulse * 0.92f);

                ptLight.intensity = 6.5f * unfold * fadeOut * releasePulse;

                t += Time.deltaTime;
                yield return null;
            }
            Cleanup(root, mats);
        }

        // =========================================================================
        // 1. SLASH / DOUBLE SLASH / CRIT SLASH (Octopath Curved Crescent Blade Arcs!)
        // =========================================================================
        private IEnumerator PlaySlashRoutine(Vector3 centerPos, bool reverseDir, float S, float spd, bool isDouble, bool isCrit)
        {
            var root = new GameObject("Octopath_Slash");
            root.transform.SetParent(transform, false);
            root.transform.position = centerPos + new Vector3(0f, 0.05f, -0.18f);

            var mats = new List<Material>();
            Color edgeCol = isCrit ? new Color(3.2f, 2.45f, 0.85f, 1f) : new Color(2.8f, 3.15f, 3.65f, 1f);
            Color trailCol = isCrit ? new Color(2.75f, 0.72f, 0.12f, 1f) : new Color(0.18f, 1.35f, 3.20f, 1f);
            Color outerCol = isCrit ? new Color(1.15f, 0.14f, 0.04f, 1f) : new Color(0.06f, 0.38f, 1.45f, 1f);
            Color lightCol = isCrit ? new Color(1.0f, 0.74f, 0.22f) : new Color(0.42f, 0.85f, 1.0f);

            var mat1 = CreateSlashMat(edgeCol, trailCol, outerCol, isCrit ? 0.70f : 0.58f);
            mats.Add(mat1);
            float dirSign = reverseDir ? -1f : 1f;
            float sc1 = (isCrit ? 1.56f : 1.44f) * S;
            Quaternion rot1 = Quaternion.Euler(20f, 0f, dirSign * 28f);
            // Compensate ribbon's +0.36 bisector centroid so EVERY slash arc slices dead-center across target torso!
            Vector3 off1 = rot1 * new Vector3(-0.36f * sc1 * dirSign, 0f, 0f);
            var arc1 = SpawnMesh(root.transform, "SlashArc1", _slashArcMesh, mat1,
                off1, rot1, new Vector3(sc1 * dirSign, sc1, sc1));

            Material mat2 = null;
            GameObject arc2 = null;
            if (isDouble)
            {
                mat2 = CreateSlashMat(edgeCol, isCrit ? new Color(2.85f, 0.32f, 0.14f, 1f) : new Color(0.55f, 1.15f, 3.35f, 1f), outerCol, 0.66f);
                mats.Add(mat2);
                float sc2 = 1.62f * S;
                Quaternion rot2 = Quaternion.Euler(-16f, 0f, -dirSign * 146f);
                Vector3 off2 = rot2 * new Vector3(-0.36f * sc2 * dirSign, 0f, 0f) + new Vector3(0f, 0.04f, -0.04f);
                arc2 = SpawnMesh(root.transform, "SlashArc2", _slashArcMesh, mat2,
                    off2, rot2, new Vector3(sc2 * dirSign, sc2, sc2));
                arc2.SetActive(false);
            }

            // Crisp concise impact glint (NEVER a giant cotton-ball flare hiding the crescent blade!)
            var flareMat = CreateBillboardMat(BuildStarSparkTexture(), edgeCol * 0.72f, true, CompareFunction.Always);
            mats.Add(flareMat);
            var flare = SpawnMesh(root.transform, "ImpactStar", _quadMesh, flareMat,
                new Vector3(0f, 0f, -0.08f), Quaternion.Euler(18f, 0f, 12f), Vector3.zero);

            Material ringMat = null;
            GameObject ring = null;
            if (isCrit)
            {
                ringMat = CreateScrollMat(edgeCol, trailCol, outerCol,
                    new Vector4(6f, 2f, 0f, 0f), new Vector4(0.5f, -1.5f, 0f, 0f),
                    0f, 0f, new Vector4(0.25f, 0.25f, 0f, 0.78f), true, CompareFunction.Always);
                mats.Add(ringMat);
                ring = SpawnMesh(root.transform, "CritRing", _ringMesh, ringMat,
                    new Vector3(0f, 0f, -0.05f), Quaternion.Euler(18f, 0f, 0f), Vector3.zero);
            }

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0.1f, -0.45f), lightCol, isCrit ? 7.2f : 5.5f);
            SpawnPixelDebris(root.transform, Vector3.zero, lightCol, isCrit ? 34 : 18, 0.18f * S, 1.05f, 3.4f, isCrit ? 8.2f : 5.6f, 0.055f, isCrit ? 0.125f : 0.095f, false);
            SpawnPixelSparkles(root.transform, Vector3.zero, isCrit ? new Color(1.0f, 0.92f, 0.58f) : lightCol, isCrit ? 18 : 8, 0.26f * S, 0.45f, 2.2f, 5.2f, 0.09f, isCrit ? 0.22f : 0.14f, false);

            float dur = (isCrit ? 0.68f : isDouble ? 0.58f : 0.44f) / spd;
            float t = 0f;
            bool spawnedSecondSparks = false;

            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);

                // Arc 1 sweeps cleanly 0 -> 1.35 in first 70%
                float u1 = Mathf.Clamp01(u / (isDouble ? 0.68f : 1.0f));
                mat1.SetFloat("_Progress", Mathf.Lerp(0.05f, 1.42f, EaseOutCubic(u1)));
                mat1.SetFloat("_Intensity", u1 < 0.72f ? 1.35f : Mathf.Lerp(1.35f, 0f, (u1 - 0.72f) / 0.28f));

                if (arc2 != null)
                {
                    if (u >= 0.22f)
                    {
                        if (!arc2.activeSelf) arc2.SetActive(true);
                        if (!spawnedSecondSparks)
                        {
                            spawnedSecondSparks = true;
                            SpawnPixelDebris(root.transform, Vector3.zero, isCrit ? new Color(1f, 0.62f, 0.24f) : lightCol,
                                isCrit ? 30 : 14, 0.2f * S, 0.95f, 3.2f, 7.4f, 0.055f, 0.12f, false);
                            SpawnPixelSparkles(root.transform, Vector3.zero, new Color(1f, 0.95f, 0.75f), isCrit ? 14 : 6, 0.25f * S, 0.35f, 2.0f, 4.8f, 0.10f, 0.20f, false);
                        }
                        float u2 = Mathf.Clamp01((u - 0.22f) / 0.78f);
                        mat2.SetFloat("_Progress", Mathf.Lerp(0.05f, 1.42f, EaseOutCubic(u2)));
                        mat2.SetFloat("_Intensity", u2 < 0.72f ? 1.4f : Mathf.Lerp(1.4f, 0f, (u2 - 0.72f) / 0.28f));
                    }
                }

                // Concise razor glint so crescent blade arcs stay 100% hero silhouette!
                float fEnv = Mathf.Sin(Mathf.Pow(Mathf.Clamp01(u / 0.48f), 0.55f) * Mathf.PI) * (u < 0.48f ? 1f : 0f);
                float fSc = (isCrit ? 1.28f : 0.84f) * S * Mathf.Lerp(0.35f, 1.05f, EaseOutCubic(Mathf.Clamp01(u * 2.1f)));
                flare.transform.localScale = new Vector3(fSc, fSc * (isCrit ? 0.92f : 0.72f), 1f);
                flare.transform.localRotation = Quaternion.Euler(18f, 0f, 12f + u * (isCrit ? 85f : 32f));
                flareMat.SetColor("_BaseColor", edgeCol * (fEnv * (isCrit ? 0.85f : 0.65f)));

                if (ring != null && ringMat != null)
                {
                    float rSc = Mathf.Lerp(0.25f, 2.35f * S, EaseOutCubic(u));
                    ring.transform.localScale = new Vector3(rSc, rSc, 1f);
                    ringMat.SetFloat("_Dissolve", Mathf.Lerp(0.05f, 1.15f, u * u));
                }

                ptLight.intensity = (isCrit ? 12.5f : 7.5f) * Mathf.Sin(u * Mathf.PI);
                t += Time.deltaTime;
                yield return null;
            }

            ptLight.intensity = 0f;
            arc1.SetActive(false);
            if (arc2 != null) arc2.SetActive(false);
            flare.SetActive(false);
            if (ring != null) ring.SetActive(false);
            yield return new WaitForSeconds(0.24f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 2. HIT SPARK (Crisp Heavy Impact Burst)
        // =========================================================================
        private IEnumerator PlayHitSparkRoutine(Vector3 centerPos, float S, float spd)
        {
            var root = new GameObject("Octopath_HitSpark");
            root.transform.SetParent(transform, false);
            root.transform.position = centerPos + new Vector3(0f, 0f, -0.20f);

            var mats = new List<Material>();
            Color core = new Color(4.8f, 4.1f, 2.4f, 1f);
            Color warm = new Color(3.2f, 1.6f, 0.35f, 1f);

            var flareMat = CreateBillboardMat(BuildStarSparkTexture(), core, true, CompareFunction.Always);
            mats.Add(flareMat);
            var flare = SpawnMesh(root.transform, "Star", _quadMesh, flareMat, Vector3.zero, Quaternion.Euler(18f, 0f, 20f), Vector3.zero);

            var ringMat = CreateScrollMat(core, warm, new Color(1.2f, 0.3f, 0.1f, 1f),
                new Vector4(5f, 2f, 0f, 0f), new Vector4(0.4f, -1.2f, 0f, 0f),
                0f, 0f, new Vector4(0.28f, 0.28f, 0f, 1.2f), true, CompareFunction.Always);
            mats.Add(ringMat);
            var ring = SpawnMesh(root.transform, "Ring", _ringMesh, ringMat, Vector3.zero, Quaternion.Euler(18f, 0f, 0f), Vector3.zero);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0f, -0.35f), new Color(1f, 0.78f, 0.35f), 4.5f);
            SpawnDiamondSparks(root.transform, Vector3.zero, new Color(1f, 0.80f, 0.32f), 20, 0.15f * S, 1.0f, 2.8f, 5.8f, 0.08f, 0.16f);

            float dur = 0.38f / spd;
            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float env = Mathf.Sin(Mathf.Pow(u, 0.5f) * Mathf.PI);
                float sc = 1.65f * S * Mathf.Lerp(0.25f, 1.1f, EaseOutCubic(u));
                flare.transform.localScale = new Vector3(sc, sc, 1f);
                flareMat.SetColor("_BaseColor", core * env);
                ring.transform.localScale = Vector3.one * (1.55f * S * EaseOutCubic(u));
                ringMat.SetFloat("_Dissolve", Mathf.Lerp(0.05f, 1.15f, u));
                ptLight.intensity = 7.0f * env;
                t += Time.deltaTime;
                yield return null;
            }
            flare.SetActive(false); ring.SetActive(false); ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.20f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 3. FIRE / DARK FIRE (Rotating Floor Sigil + Dual Volumetric 3D Flame Vortex!)
        // =========================================================================
        private IEnumerator PlayFireVortexRoutine(Vector3 footPos, float S, float spd, bool isDark)
        {
            var root = new GameObject(isDark ? "Octopath_DarkFire" : "Octopath_Fire");
            root.transform.SetParent(transform, false);
            root.transform.position = footPos;

            var mats = new List<Material>();
            Color core = isDark ? new Color(4.0f, 1.6f, 4.8f, 1f) : new Color(5.2f, 4.2f, 2.0f, 1f);
            Color main = isDark ? new Color(2.4f, 0.35f, 3.6f, 1f) : new Color(3.6f, 1.15f, 0.18f, 1f);
            Color rim  = isDark ? new Color(0.45f, 0.05f, 0.75f, 1f) : new Color(1.1f, 0.12f, 0.04f, 1f);
            Color lCol = isDark ? new Color(0.76f, 0.25f, 1.0f) : new Color(1.0f, 0.46f, 0.12f);

            var sigilMat = CreateSigilMat(main, core, isDark ? -1.8f : 1.7f, 6f);
            mats.Add(sigilMat);
            var sigil = SpawnMesh(root.transform, "FireSigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.048f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            var outerMat = CreateScrollMat(core, main, rim,
                new Vector4(3.6f, 2.2f, 0.72f, 0f), new Vector4(0.95f, -3.4f, -0.75f, -2.2f),
                1.25f, 0f, new Vector4(0.14f, 0.32f, 0f, 1.15f), true, CompareFunction.LessEqual);
            mats.Add(outerMat);
            var outerPillar = SpawnMesh(root.transform, "OuterFlameVortex", _coneMesh, outerMat,
                new Vector3(0f, 0.04f, 0f), Quaternion.identity, Vector3.zero);

            var innerMat = CreateScrollMat(core * 1.15f, main * 1.1f, rim,
                new Vector4(4.8f, 2.6f, -0.55f, 0f), new Vector4(-1.2f, -4.4f, 0.65f, -3.0f),
                1.4f, 1f, new Vector4(0.10f, 0.28f, 0f, 1.25f), true, CompareFunction.Always);
            mats.Add(innerMat);
            var innerPillar = SpawnMesh(root.transform, "InnerFlameCore", _cylinderMesh, innerMat,
                new Vector3(0f, 0.04f, -0.06f), Quaternion.identity, Vector3.zero);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0.85f, -0.45f), lCol, 6.8f);
            SpawnBokehBurst(root.transform, new Vector3(0f, 0.25f, 0f), lCol, 34, 0.65f * S, -0.75f, 2.2f, 5.2f, 0.07f, 0.18f, true);

            float dur = 1.05f / spd;
            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float rise = EaseOutCubic(Mathf.Clamp01(u / 0.28f));
                float fade = u > 0.65f ? (u - 0.65f) / 0.35f : 0f;

                float sigSc = 2.45f * S * Mathf.Lerp(0.4f, 1.12f, EaseOutCubic(Mathf.Clamp01(u / 0.35f)));
                sigil.transform.localScale = new Vector3(sigSc, sigSc, 1f);
                sigilMat.SetFloat("_Progress", u);
                sigilMat.SetFloat("_Intensity", (1f - fade) * 1.35f);

                float h = 1.98f * S * rise;
                float rOut = 1.26f * S * Mathf.Lerp(0.75f, 1.10f, u);
                outerPillar.transform.localScale = new Vector3(rOut, h, rOut);
                outerPillar.transform.localRotation = Quaternion.Euler(0f, t * 145f, 0f);
                outerMat.SetFloat("_Dissolve", Mathf.Lerp(0.08f, 1.12f, fade * fade));

                float rIn = 0.72f * S * Mathf.Lerp(0.85f, 0.62f, u);
                innerPillar.transform.localScale = new Vector3(rIn, h * 0.90f, rIn);
                innerPillar.transform.localRotation = Quaternion.Euler(0f, -t * 195f, 0f);
                innerMat.SetFloat("_Dissolve", Mathf.Lerp(0.04f, 1.15f, fade * fade));

                ptLight.intensity = 12.0f * rise * (1f - fade * 0.85f) * (0.85f + 0.15f * Mathf.Sin(t * 28f));
                t += Time.deltaTime;
                yield return null;
            }
            sigil.SetActive(false); outerPillar.SetActive(false); innerPillar.SetActive(false); ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.28f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 4. FIRE RING (Expanding Ground Inferno Ring + Crown Wave!)
        // =========================================================================
        private IEnumerator PlayFireRingRoutine(Vector3 footPos, float S, float spd)
        {
            var root = new GameObject("Octopath_FireRing");
            root.transform.SetParent(transform, false);
            root.transform.position = footPos;

            var mats = new List<Material>();
            Color core = new Color(2.85f, 1.95f, 0.55f, 1f);
            Color main = new Color(2.35f, 0.55f, 0.06f, 1f);
            Color rim  = new Color(0.95f, 0.08f, 0.02f, 1f);

            var sigilMat = CreateSigilMat(main, core, 2.0f, 6f);
            mats.Add(sigilMat);
            var sigil = SpawnMesh(root.transform, "Sigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.048f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            var ringMat = CreateScrollMat(core, main, rim,
                new Vector4(6f, 2f, 0.25f, 0f), new Vector4(1.2f, -2.5f, -0.8f, -1.6f),
                0f, 0f, new Vector4(0.22f, 0.25f, 0f, 0.85f), true, CompareFunction.Always);
            mats.Add(ringMat);
            var waveRing = SpawnMesh(root.transform, "FireWaveRing", _ringMesh, ringMat,
                new Vector3(0f, 0.08f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            var crownMat = CreateScrollMat(core, main, rim,
                new Vector4(5.5f, 2.0f, 0.42f, 0f), new Vector4(1.1f, -3.5f, -0.7f, -2.1f),
                0.95f, 1f, new Vector4(0.18f, 0.35f, 0f, 0.82f), true, CompareFunction.LessEqual);
            mats.Add(crownMat);
            var crown = SpawnMesh(root.transform, "FlameCrown", _coneMesh, crownMat,
                new Vector3(0f, 0.04f, 0f), Quaternion.identity, Vector3.zero);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0.65f, -0.35f), new Color(1f, 0.46f, 0.12f), 7.2f);
            SpawnPixelDebris(root.transform, new Vector3(0f, 0.2f, 0f), new Color(1f, 0.52f, 0.12f), 42, 0.88f * S, -0.58f, 2.4f, 5.6f, 0.055f, 0.125f, true);
            SpawnPixelSparkles(root.transform, new Vector3(0f, 0.3f, 0f), new Color(1f, 0.85f, 0.34f), 16, 0.75f * S, -0.35f, 1.4f, 3.6f, 0.08f, 0.16f, true);

            float dur = 0.92f / spd;
            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float fade = u > 0.55f ? (u - 0.55f) / 0.45f : 0f;
                float r = 2.65f * S * EaseOutCubic(u);
                waveRing.transform.localScale = new Vector3(r, r, 1f);
                ringMat.SetFloat("_Dissolve", Mathf.Lerp(0.14f, 1.15f, fade));

                sigil.transform.localScale = new Vector3(2.2f * S * Mathf.Clamp01(u * 2.4f), 2.2f * S * Mathf.Clamp01(u * 2.4f), 1f);
                sigilMat.SetFloat("_Progress", u);
                sigilMat.SetFloat("_Intensity", (1f - fade) * 1.20f);

                crown.transform.localScale = new Vector3(1.85f * S * (0.6f + u * 0.65f), 1.42f * S * Mathf.Sin(u * Mathf.PI), 1.85f * S * (0.6f + u * 0.65f));
                crownMat.SetFloat("_Dissolve", Mathf.Lerp(0.18f, 1.15f, fade));

                ptLight.intensity = 11.0f * Mathf.Sin(u * Mathf.PI);
                t += Time.deltaTime;
                yield return null;
            }
            sigil.SetActive(false); waveRing.SetActive(false); crown.SetActive(false); ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.24f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 5. METEOR ULTIMATE (★ 天陨星爆 — Falling 3D Meteor + Cataclysmic Dome & Pillar!)
        // =========================================================================
        private IEnumerator PlayMeteorUltimateRoutine(Vector3 footPos, float S, float spd)
        {
            var root = new GameObject("Octopath_MeteorUltimate");
            root.transform.SetParent(transform, false);
            root.transform.position = footPos;

            var mats = new List<Material>();
            Color core = new Color(3.05f, 2.05f, 0.58f, 1f);
            Color main = new Color(2.55f, 0.56f, 0.06f, 1f);
            Color rim  = new Color(1.15f, 0.06f, 0.02f, 1f);
            Color lCol = new Color(1.0f, 0.40f, 0.08f);

            // Huge 8-point Crimson-Gold Ultimate Magic Sigil on the floor
            var sigilMat = CreateSigilMat(main, core, 2.2f, 8f);
            mats.Add(sigilMat);
            var sigil = SpawnMesh(root.transform, "UltimateSigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.050f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            // Blazing 3D Falling Meteor Sphere (dark charred crust + molten lava fissures) + Fiery Reentry Cone
            var meteorMat = CreateScrollMat(core, main, new Color(0.28f, 0.04f, 0.02f, 1f),
                new Vector4(3.8f, 3.8f, 0.25f, 0f), new Vector4(1.4f, -2.5f, -1.1f, 1.8f),
                1.2f, 0f, new Vector4(0.01f, 0.01f, 0f, 1.15f), false, CompareFunction.Always);
            mats.Add(meteorMat);
            var meteorPivot = new GameObject("MeteorPivot");
            meteorPivot.transform.SetParent(root.transform, false);
            Vector3 startPos = new Vector3(2.9f * S, 5.2f * S, -0.15f);
            Vector3 impactPos = new Vector3(0f, 0.28f, -0.12f);
            meteorPivot.transform.localPosition = startPos;
            Vector3 fallDir = (impactPos - startPos).normalized;
            meteorPivot.transform.localRotation = Quaternion.FromToRotation(Vector3.down, fallDir);

            SpawnMesh(meteorPivot.transform, "MeteorRock", _sphereMesh, meteorMat,
                Vector3.zero, Quaternion.identity, Vector3.one * (1.12f * S));

            var trailMat = CreateScrollMat(core, main, rim,
                new Vector4(4.5f, 2.2f, 0.55f, 0f), new Vector4(0.8f, -5.2f, -0.8f, -3.5f),
                1.5f, 0f, new Vector4(0.10f, 0.35f, 0f, 0.82f), true, CompareFunction.Always);
            mats.Add(trailMat);
            SpawnMesh(meteorPivot.transform, "ReentryCone", _coneMesh, trailMat,
                new Vector3(0f, 0.25f * S, 0f), Quaternion.identity, new Vector3(1.65f * S, 3.6f * S, 1.65f * S));

            // Impact Cataclysm Objects (feathered volcanic fire dome + swirled flame plume, ZERO hard rails or white-out!)
            var domeMat = CreateScrollMat(core, main, rim,
                new Vector4(4.6f, 3.2f, 0.42f, 0f), new Vector4(1.1f, -3.0f, -1.2f, -1.9f),
                0.95f, 1f, new Vector4(0.05f, 0.16f, 0f, 0.78f), true, CompareFunction.Always);
            mats.Add(domeMat);
            var dome = SpawnMesh(root.transform, "ExplosionDome", _sphereMesh, domeMat,
                new Vector3(0f, 0.35f * S, -0.10f), Quaternion.identity, Vector3.zero);
            dome.SetActive(false);

            var pillarMat = CreateScrollMat(core, main, rim,
                new Vector4(5.4f, 1.8f, 0.48f, 0f), new Vector4(1.2f, -4.4f, -1.0f, -2.8f),
                1.10f, 1f, new Vector4(0.12f, 0.32f, 0f, 0.72f), true, CompareFunction.Always);
            mats.Add(pillarMat);
            var pillar = SpawnMesh(root.transform, "InfernoPillar", _cylinderMesh, pillarMat,
                new Vector3(0f, 0.04f, -0.08f), Quaternion.identity, Vector3.zero);
            pillar.SetActive(false);

            var ringMat = CreateScrollMat(core, main, rim,
                new Vector4(6f, 2f, 0f, 0f), new Vector4(0.8f, -2.2f, 0f, 0f),
                0f, 0f, new Vector4(0.24f, 0.24f, 0f, 0.88f), true, CompareFunction.Always);
            mats.Add(ringMat);
            var shockRing = SpawnMesh(root.transform, "ShockwaveRing", _ringMesh, ringMat,
                new Vector3(0f, 0.12f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);
            shockRing.SetActive(false);

            var flashMat = CreateBillboardMat(BuildStarSparkTexture(), core * 0.85f, true, CompareFunction.Always);
            mats.Add(flashMat);
            var flash = SpawnMesh(root.transform, "ImpactFlash", _quadMesh, flashMat,
                new Vector3(0f, 0.55f * S, -0.25f), Quaternion.Euler(18f, 0f, 0f), Vector3.zero);
            flash.SetActive(false);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 1.1f, -0.55f), lCol, 11.5f);

            // Phase 1: Meteor Descent (0.44s) with dense falling square pixel ember tail!
            float fallDur = 0.44f / spd;
            float t = 0f;
            float nextTrailEmber = 0f;
            while (t < fallDur)
            {
                float u = Mathf.Clamp01(t / fallDur);
                // Smoother u^2 acceleration so the falling volcanic boulder stays clearly visible across mid-sky before slamming!
                float accel = u * u;
                Vector3 curPos = Vector3.Lerp(startPos, impactPos, accel);
                meteorPivot.transform.localPosition = curPos;
                if (t >= nextTrailEmber)
                {
                    nextTrailEmber = t + 0.045f / spd;
                    SpawnPixelDebris(root.transform, curPos, new Color(1f, 0.56f, 0.12f), 12, 0.46f * S, 0.35f, 1.2f, 3.6f, 0.06f, 0.13f, false);
                }
                float sigSc = 3.55f * S * EaseOutCubic(u);
                sigil.transform.localScale = new Vector3(sigSc, sigSc, 1f);
                sigilMat.SetFloat("_Progress", u * 0.4f);
                sigilMat.SetFloat("_Intensity", 1.35f * u);
                ptLight.intensity = 9.0f * u;
                t += Time.deltaTime;
                yield return null;
            }

            // Phase 2: CATACLYSMIC VOLCANIC IMPACT!
            meteorPivot.SetActive(false);
            dome.SetActive(true);
            pillar.SetActive(true);
            shockRing.SetActive(true);
            flash.SetActive(true);

            // Dual-layer crisp HDR square pixel embers + radiant golden pixel stars!
            SpawnPixelDebris(root.transform, new Vector3(0f, 0.35f, 0f), new Color(1f, 0.44f, 0.09f), 64, 1.15f * S, -0.45f, 3.2f, 8.2f, 0.06f, 0.15f, true);
            SpawnPixelSparkles(root.transform, new Vector3(0f, 0.45f, -0.15f), new Color(1f, 0.82f, 0.28f), 28, 0.55f * S, 0.85f, 3.4f, 8.6f, 0.09f, 0.22f, false);

            float blastDur = 1.08f / spd;
            t = 0f;
            while (t < blastDur)
            {
                float u = Mathf.Clamp01(t / blastDur);
                float fade = u > 0.52f ? (u - 0.52f) / 0.48f : 0f;

                float dSc = 2.65f * S * EaseOutCubic(Mathf.Clamp01(u * 2.2f));
                dome.transform.localScale = new Vector3(dSc, dSc * 0.85f, dSc);
                domeMat.SetFloat("_Dissolve", Mathf.Lerp(0.18f, 1.18f, u * u));

                float pH = 4.4f * S * EaseOutCubic(Mathf.Clamp01(u * 3.0f));
                float pR = 1.62f * S * Mathf.Lerp(1.15f, 0.52f, u);
                pillar.transform.localScale = new Vector3(pR, pH, pR);
                pillarMat.SetFloat("_Dissolve", Mathf.Lerp(0.24f, 1.16f, fade * fade));

                float rSc = 4.5f * S * EaseOutCubic(Mathf.Clamp01(u * 1.6f));
                shockRing.transform.localScale = new Vector3(rSc, rSc, 1f);
                ringMat.SetFloat("_Dissolve", Mathf.Lerp(0.14f, 1.18f, u));

                float flEnv = Mathf.Clamp01(1f - u * 4.5f);
                flash.transform.localScale = Vector3.one * (2.2f * S * (0.45f + u * 1.1f));
                flashMat.SetColor("_BaseColor", core * (flEnv * 0.88f));

                sigilMat.SetFloat("_Progress", 0.4f + u * 0.6f);
                sigilMat.SetFloat("_Intensity", (1f - fade) * 1.35f);
                ptLight.intensity = 18.0f * (1f - u * 0.85f);

                t += Time.deltaTime;
                yield return null;
            }
            sigil.SetActive(false); dome.SetActive(false); pillar.SetActive(false); shockRing.SetActive(false); flash.SetActive(false);
            ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.28f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 6. EXPLOSION (Volumetric Fresnel Fireball + Dual Tilted Shockwave Rings!)
        // =========================================================================
        private IEnumerator PlayExplosionRoutine(Vector3 footPos, Vector3 centerPos, float S, float spd)
        {
            var root = new GameObject("Octopath_Explosion");
            root.transform.SetParent(transform, false);
            root.transform.position = centerPos + new Vector3(0f, 0.05f, -0.15f);

            var mats = new List<Material>();
            Color core = new Color(5.4f, 4.6f, 2.2f, 1f);
            Color main = new Color(3.8f, 1.35f, 0.20f, 1f);
            Color rim  = new Color(1.1f, 0.16f, 0.05f, 1f);
            Color lCol = new Color(1.0f, 0.56f, 0.16f);

            var sphereMat = CreateScrollMat(core, main, rim,
                new Vector4(3.8f, 3.2f, 0.3f, 0f), new Vector4(0.9f, -2.4f, -1.1f, 1.6f),
                1.4f, 0f, new Vector4(0.01f, 0.01f, 0f, 1.45f), true, CompareFunction.Always);
            mats.Add(sphereMat);
            var sphere = SpawnMesh(root.transform, "BlastSphere", _sphereMesh, sphereMat, Vector3.zero, Quaternion.identity, Vector3.zero);

            var ringMat = CreateScrollMat(core, main, rim,
                new Vector4(6f, 2f, 0f, 0f), new Vector4(0.6f, -2.0f, 0f, 0f),
                0f, 0f, new Vector4(0.24f, 0.24f, 0f, 1.35f), true, CompareFunction.Always);
            mats.Add(ringMat);
            var ring1 = SpawnMesh(root.transform, "ShockRing1", _ringMesh, ringMat, Vector3.zero, Quaternion.Euler(78f, 0f, 16f), Vector3.zero);
            var ring2 = SpawnMesh(root.transform, "ShockRing2", _ringMesh, ringMat, Vector3.zero, Quaternion.Euler(32f, 0f, -22f), Vector3.zero);

            var flashMat = CreateBillboardMat(BuildStarSparkTexture(), core, true, CompareFunction.Always);
            mats.Add(flashMat);
            var flash = SpawnMesh(root.transform, "Flash", _quadMesh, flashMat, new Vector3(0f, 0f, -0.12f), Quaternion.Euler(18f, 0f, 0f), Vector3.zero);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0.25f, -0.45f), lCol, 8.0f);
            SpawnBokehBurst(root.transform, Vector3.zero, lCol, 34, 0.4f * S, 0.25f, 2.8f, 6.4f, 0.08f, 0.20f, false);
            SpawnDiamondSparks(root.transform, Vector3.zero, new Color(1f, 0.80f, 0.30f), 26, 0.25f * S, 1.2f, 3.2f, 7.2f, 0.08f, 0.18f);

            float dur = 0.92f / spd;
            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float sp = 2.05f * S * EaseOutCubic(Mathf.Clamp01(u * 2.1f));
                sphere.transform.localScale = Vector3.one * sp;
                sphereMat.SetFloat("_Dissolve", Mathf.Lerp(0.05f, 1.18f, u * u));

                float r1 = 2.85f * S * EaseOutCubic(u);
                ring1.transform.localScale = new Vector3(r1, r1, 1f);
                ring2.transform.localScale = new Vector3(r1 * 0.82f, r1 * 0.82f, 1f);
                ringMat.SetFloat("_Dissolve", Mathf.Lerp(0.05f, 1.18f, u));

                float flEnv = Mathf.Clamp01(1f - u * 3.0f);
                flash.transform.localScale = Vector3.one * (2.6f * S * (0.4f + u * 1.2f));
                flashMat.SetColor("_BaseColor", core * (flEnv * 1.3f));

                ptLight.intensity = 13.5f * (1f - u * 0.85f);
                t += Time.deltaTime;
                yield return null;
            }
            sphere.SetActive(false); ring1.SetActive(false); ring2.SetActive(false); flash.SetActive(false); ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.24f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 7. STORM / TORNADO (3D Helical Emerald Funnel + Orbiting Wind Blades!)
        // =========================================================================
        private IEnumerator PlayStormTornadoRoutine(Vector3 footPos, float S, float spd)
        {
            var root = new GameObject("Octopath_Storm");
            root.transform.SetParent(transform, false);
            root.transform.position = footPos;

            var mats = new List<Material>();
            Color core = new Color(3.2f, 5.0f, 4.4f, 1f);
            Color main = new Color(0.35f, 2.8f, 2.0f, 1f);
            Color rim  = new Color(0.08f, 0.75f, 0.65f, 1f);
            Color lCol = new Color(0.36f, 0.96f, 0.78f);

            var sigilMat = CreateSigilMat(main, core, 2.8f, 6f);
            mats.Add(sigilMat);
            var sigil = SpawnMesh(root.transform, "WindSigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.048f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            var funnelMat = CreateScrollMat(core, main, rim,
                new Vector4(3.2f, 2.6f, 1.35f, 0f), new Vector4(2.4f, -3.6f, -1.4f, -2.4f),
                1.3f, 0f, new Vector4(0.14f, 0.25f, 0f, 1.25f), true, CompareFunction.LessEqual);
            mats.Add(funnelMat);
            var funnel = SpawnMesh(root.transform, "TornadoFunnel", _coneMesh, funnelMat,
                new Vector3(0f, 0.04f, 0f), Quaternion.identity, Vector3.zero);

            var bladeMat = CreateSlashMat(core, main, rim, 0.75f);
            mats.Add(bladeMat);
            var blade1 = SpawnMesh(root.transform, "WindBlade1", _slashArcMesh, bladeMat,
                new Vector3(0f, 0.62f * S, 0f), Quaternion.Euler(78f, 0f, 14f), Vector3.one * (1.05f * S));
            var blade2 = SpawnMesh(root.transform, "WindBlade2", _slashArcMesh, bladeMat,
                new Vector3(0f, 1.12f * S, 0f), Quaternion.Euler(78f, 180f, -14f), Vector3.one * (1.28f * S));

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0.95f, -0.4f), lCol, 6.5f);
            SpawnBokehBurst(root.transform, new Vector3(0f, 0.25f, 0f), lCol, 34, 0.75f * S, -0.65f, 2.2f, 4.6f, 0.07f, 0.16f, true);

            float dur = 1.08f / spd;
            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float rise = EaseOutCubic(Mathf.Clamp01(u / 0.25f));
                float fade = u > 0.65f ? (u - 0.65f) / 0.35f : 0f;

                float sigSc = 2.25f * S * rise;
                sigil.transform.localScale = new Vector3(sigSc, sigSc, 1f);
                sigilMat.SetFloat("_Progress", u);
                sigilMat.SetFloat("_Intensity", (1f - fade) * 1.25f);

                funnel.transform.localScale = new Vector3(1.38f * S * rise, 2.02f * S * rise, 1.38f * S * rise);
                funnel.transform.localRotation = Quaternion.Euler(0f, t * 340f, 0f);
                funnelMat.SetFloat("_Dissolve", Mathf.Lerp(0.10f, 1.15f, fade * fade));

                blade1.transform.localRotation = Quaternion.Euler(76f, t * 520f, 12f);
                blade2.transform.localRotation = Quaternion.Euler(76f, -t * 460f + 180f, -12f);
                bladeMat.SetFloat("_Progress", 0.78f);
                bladeMat.SetFloat("_Intensity", (1f - fade) * rise * 1.3f);

                ptLight.intensity = 9.0f * rise * (1f - fade);
                t += Time.deltaTime;
                yield return null;
            }
            sigil.SetActive(false); funnel.SetActive(false); blade1.SetActive(false); blade2.SetActive(false); ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.24f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 8. ICE (6-Point Frost Sigil + 6 Faceted 3D Crystal Ice Lances Slamming Down!)
        // =========================================================================
        private IEnumerator PlayIceLancesRoutine(Vector3 footPos, float S, float spd)
        {
            var root = new GameObject("Octopath_IceLances");
            root.transform.SetParent(transform, false);
            root.transform.position = footPos;

            var mats = new List<Material>();
            Color core = new Color(4.6f, 5.2f, 5.8f, 1f);
            Color main = new Color(0.45f, 2.4f, 4.4f, 1f);
            Color rim  = new Color(0.12f, 0.55f, 1.85f, 1f);
            Color lCol = new Color(0.42f, 0.88f, 1.0f);

            var sigilMat = CreateSigilMat(main, core, 1.2f, 6f);
            mats.Add(sigilMat);
            var sigil = SpawnMesh(root.transform, "FrostSigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.048f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            var lanceMat = CreateScrollMat(core, main, rim,
                new Vector4(2.5f, 3.5f, 0.1f, 0f), new Vector4(0.2f, -1.2f, -0.3f, 0.8f),
                1.5f, 0f, new Vector4(0.01f, 0.01f, 0f, 1.35f), true, CompareFunction.Always);
            mats.Add(lanceMat);

            const int lanceCount = 6;
            var lances = new GameObject[lanceCount];
            var startPos = new Vector3[lanceCount];
            var endPos = new Vector3[lanceCount];
            for (int k = 0; k < lanceCount; k++)
            {
                float ang = (k / (float)lanceCount) * Mathf.PI * 2f + 0.3f;
                float r = 0.58f * S;
                endPos[k] = new Vector3(Mathf.Cos(ang) * r, 0.12f, Mathf.Sin(ang) * r * 0.50f - 0.08f);
                startPos[k] = endPos[k] + new Vector3(Mathf.Cos(ang) * 0.48f * S, 2.35f * S, 0f);
                Quaternion rot = Quaternion.FromToRotation(Vector3.down, (endPos[k] - startPos[k]).normalized);
                lances[k] = SpawnMesh(root.transform, $"IceLance_{k}", _iceLanceMesh, lanceMat,
                    startPos[k], rot, new Vector3(0.24f * S, 1.18f * S, 0.24f * S));
            }

            var ringMat = CreateScrollMat(core, main, rim,
                new Vector4(6f, 2f, 0f, 0f), new Vector4(0.4f, -1.5f, 0f, 0f),
                0f, 0f, new Vector4(0.22f, 0.22f, 0f, 1.3f), true, CompareFunction.Always);
            mats.Add(ringMat);
            var frostRing = SpawnMesh(root.transform, "FrostShockRing", _ringMesh, ringMat,
                new Vector3(0f, 0.08f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);
            frostRing.SetActive(false);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0.85f, -0.45f), lCol, 6.8f);

            float dur = 1.02f / spd;
            float t = 0f;
            bool shattered = false;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float fade = u > 0.62f ? (u - 0.62f) / 0.38f : 0f;
                float sigSc = 2.45f * S * EaseOutCubic(Mathf.Clamp01(u * 2.5f));
                sigil.transform.localScale = new Vector3(sigSc, sigSc, 1f);
                sigilMat.SetFloat("_Progress", u);
                sigilMat.SetFloat("_Intensity", (1f - fade) * 1.35f);

                for (int k = 0; k < lanceCount; k++)
                {
                    float delay = k * 0.04f;
                    float lu = Mathf.Clamp01((u - delay) / 0.28f);
                    lances[k].transform.localPosition = Vector3.Lerp(startPos[k], endPos[k], lu * lu * lu);
                }

                if (u >= 0.34f)
                {
                    if (!shattered)
                    {
                        shattered = true;
                        frostRing.SetActive(true);
                        SpawnDiamondSparks(root.transform, new Vector3(0f, 0.45f * S, -0.1f), lCol, 38, 0.55f * S, 1.0f, 2.8f, 6.6f, 0.08f, 0.20f);
                    }
                    float su = Mathf.Clamp01((u - 0.34f) / 0.66f);
                    float rSc = 2.75f * S * EaseOutCubic(su);
                    frostRing.transform.localScale = new Vector3(rSc, rSc, 1f);
                    ringMat.SetFloat("_Dissolve", Mathf.Lerp(0.05f, 1.18f, su));
                }

                lanceMat.SetFloat("_Dissolve", Mathf.Lerp(0.02f, 1.18f, fade * fade));
                ptLight.intensity = 10.5f * Mathf.Sin(u * Mathf.PI);
                t += Time.deltaTime;
                yield return null;
            }
            sigil.SetActive(false); frostRing.SetActive(false);
            for (int k = 0; k < lanceCount; k++) lances[k].SetActive(false);
            ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.24f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 9. THUNDER (Sky Storm Halo + Live Re-Jittering 3D Branching Lightning Bolts!)
        // =========================================================================
        private IEnumerator PlayThunderStrikeRoutine(Vector3 footPos, float S, float spd)
        {
            var root = new GameObject("Octopath_Thunder");
            root.transform.SetParent(transform, false);
            root.transform.position = footPos;

            var mats = new List<Material>();
            var dynMeshes = new List<Mesh>();
            Color core = new Color(2.55f, 3.10f, 3.85f, 1f);
            Color main = new Color(0.16f, 1.25f, 3.25f, 1f);
            Color rim  = new Color(0.06f, 0.35f, 1.65f, 1f);
            Color lCol = new Color(0.45f, 0.84f, 1.0f);

            var sigilMat = CreateSigilMat(main, core, 2.6f, 8f);
            mats.Add(sigilMat);
            var skyHalo = SpawnMesh(root.transform, "SkyStormHalo", _quadMesh, sigilMat,
                new Vector3(0f, 4.6f * S, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);
            var floorSigil = SpawnMesh(root.transform, "ElectricFloorSigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.052f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            var boltMat = CreateBillboardMat(Texture2D.whiteTexture, core, true, CompareFunction.Always);
            mats.Add(boltMat);
            var glowBoltMat = CreateBillboardMat(Texture2D.whiteTexture, main * 0.62f, true, CompareFunction.Always);
            mats.Add(glowBoltMat);

            // Razor-sharp main bolt + 2 crisp crackling branches (clean electric silhouette, zero white wall!)
            var boltFilters = new MeshFilter[3];
            var boltGlowFilters = new MeshFilter[3];
            for (int b = 0; b < 3; b++)
            {
                var m1 = new Mesh { name = $"BoltCore_{b}" };
                var m2 = new Mesh { name = $"BoltGlow_{b}" };
                dynMeshes.Add(m1); dynMeshes.Add(m2);
                var g1 = SpawnMesh(root.transform, $"BoltCore_{b}", m1, boltMat, Vector3.zero, Quaternion.identity, Vector3.one);
                var g2 = SpawnMesh(root.transform, $"BoltGlow_{b}", m2, glowBoltMat, Vector3.zero, Quaternion.identity, Vector3.one);
                boltFilters[b] = g1.GetComponent<MeshFilter>();
                boltGlowFilters[b] = g2.GetComponent<MeshFilter>();
            }

            var ringMat = CreateScrollMat(core, main, rim,
                new Vector4(6f, 2f, 0f, 0f), new Vector4(1.4f, -2.0f, 0f, 0f),
                0f, 0f, new Vector4(0.24f, 0.24f, 0f, 0.78f), true, CompareFunction.Always);
            mats.Add(ringMat);
            var shockRing = SpawnMesh(root.transform, "ThunderRing", _ringMesh, ringMat,
                new Vector3(0f, 0.10f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            var flashMat = CreateBillboardMat(BuildStarSparkTexture(), core * 0.72f, true, CompareFunction.Always);
            mats.Add(flashMat);
            var flash = SpawnMesh(root.transform, "StrikeFlash", _quadMesh, flashMat,
                new Vector3(0f, 0.50f * S, -0.22f), Quaternion.Euler(18f, 0f, 0f), Vector3.zero);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 1.15f, -0.5f), lCol, 9.5f);
            SpawnPixelDebris(root.transform, new Vector3(0f, 0.45f * S, -0.1f), new Color(0.42f, 0.88f, 1.0f), 36, 0.45f * S, 0.95f, 3.6f, 8.2f, 0.052f, 0.115f, false);
            SpawnPixelSparkles(root.transform, new Vector3(0f, 0.35f * S, -0.14f), new Color(0.86f, 0.96f, 1.0f), 18, 0.68f * S, -0.25f, 1.8f, 4.6f, 0.085f, 0.19f, false);

            // 2 ground-skimming horizontal crackling electric arcs radiating out from impact!
            var groundCoreFilters = new MeshFilter[2];
            var groundGlowFilters = new MeshFilter[2];
            for (int g = 0; g < 2; g++)
            {
                var gm1 = new Mesh { name = $"GroundArcCore_{g}" };
                var gm2 = new Mesh { name = $"GroundArcGlow_{g}" };
                dynMeshes.Add(gm1); dynMeshes.Add(gm2);
                groundCoreFilters[g] = SpawnMesh(root.transform, $"GroundArcCore_{g}", gm1, boltMat, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<MeshFilter>();
                groundGlowFilters[g] = SpawnMesh(root.transform, $"GroundArcGlow_{g}", gm2, glowBoltMat, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<MeshFilter>();
            }

            float dur = 0.90f / spd;
            float t = 0f;
            float nextJitter = 0f;
            int seed = 101;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float fade = u > 0.58f ? (u - 0.58f) / 0.42f : 0f;

                if (t >= nextJitter)
                {
                    nextJitter = t + 0.042f;
                    seed += 17;
                    float widthScale = (1f - fade * 0.7f) * S;
                    UpdateLightningRibbonMesh(boltFilters[0].sharedMesh, new Vector3(0f, 5.4f * S, -0.14f), new Vector3(0f, 0.08f, -0.14f), 0.056f * widthScale, 0.46f * S, seed);
                    UpdateLightningRibbonMesh(boltGlowFilters[0].sharedMesh, new Vector3(0f, 5.4f * S, -0.12f), new Vector3(0f, 0.08f, -0.12f), 0.17f * widthScale, 0.46f * S, seed);

                    for (int b = 1; b < 3; b++)
                    {
                        float ox = (b == 1 ? -0.78f : 0.78f) * S;
                        Vector3 topP = new Vector3(ox * 0.42f, (3.2f + b * 0.45f) * S, -0.16f);
                        Vector3 botP = new Vector3(ox, 0.12f, -0.16f);
                        UpdateLightningRibbonMesh(boltFilters[b].sharedMesh, topP, botP, 0.026f * widthScale, 0.36f * S, seed + b * 31);
                        UpdateLightningRibbonMesh(boltGlowFilters[b].sharedMesh, topP, botP, 0.082f * widthScale, 0.36f * S, seed + b * 31);
                    }

                    // Horizontal ground arcs cracking outward left & right along floor
                    float reach = 1.55f * S * EaseOutCubic(Mathf.Clamp01(u * 2.4f));
                    for (int g = 0; g < 2; g++)
                    {
                        float dir = g == 0 ? -1f : 1f;
                        Vector3 gStart = new Vector3(0f, 0.12f, -0.12f);
                        Vector3 gEnd = new Vector3(dir * reach, 0.16f + (g == 0 ? 0.05f : -0.02f), -0.18f);
                        UpdateLightningRibbonMesh(groundCoreFilters[g].sharedMesh, gStart, gEnd, 0.030f * widthScale, 0.22f * S, seed + 137 + g * 53);
                        UpdateLightningRibbonMesh(groundGlowFilters[g].sharedMesh, gStart, gEnd, 0.095f * widthScale, 0.22f * S, seed + 137 + g * 53);
                    }
                }

                float flicker = (Mathf.Sin(t * 95f) > -0.35f) ? 1.0f : 0.42f;
                boltMat.SetColor("_BaseColor", core * ((1f - fade) * flicker));
                glowBoltMat.SetColor("_BaseColor", main * ((1f - fade) * 0.68f * flicker));

                float sigSc = 2.45f * S * EaseOutCubic(Mathf.Clamp01(u * 2.8f));
                skyHalo.transform.localScale = new Vector3(sigSc * 0.9f, sigSc * 0.9f, 1f);
                floorSigil.transform.localScale = new Vector3(sigSc, sigSc, 1f);
                sigilMat.SetFloat("_Progress", u);
                sigilMat.SetFloat("_Intensity", (1f - fade) * 1.18f);

                float rSc = 2.85f * S * EaseOutCubic(u);
                shockRing.transform.localScale = new Vector3(rSc, rSc, 1f);
                ringMat.SetFloat("_Dissolve", Mathf.Lerp(0.14f, 1.18f, u));

                float flEnv = Mathf.Clamp01(1f - u * 3.4f) * flicker;
                flash.transform.localScale = Vector3.one * (1.45f * S * (0.45f + u * 0.8f));
                flashMat.SetColor("_BaseColor", core * (flEnv * 0.85f));

                ptLight.intensity = 15.0f * (1f - fade) * flicker;
                t += Time.deltaTime;
                yield return null;
            }
            for (int b = 0; b < 3; b++) { boltFilters[b].gameObject.SetActive(false); boltGlowFilters[b].gameObject.SetActive(false); }
            for (int g = 0; g < 2; g++) { groundCoreFilters[g].gameObject.SetActive(false); groundGlowFilters[g].gameObject.SetActive(false); }
            skyHalo.SetActive(false); floorSigil.SetActive(false); shockRing.SetActive(false); flash.SetActive(false); ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.24f / spd);
            for (int i = 0; i < dynMeshes.Count; i++) if (dynMeshes[i] != null) Destroy(dynMeshes[i]);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 10. HOLY ULTIMATE (★ 圣辉审判柱 — Triple-Layer Volumetric God-Ray Pillar!)
        // =========================================================================
        private IEnumerator PlayHolyPillarUltimateRoutine(Vector3 footPos, float S, float spd)
        {
            var root = new GameObject("Octopath_HolyUltimate");
            root.transform.SetParent(transform, false);
            root.transform.position = footPos;

            var mats = new List<Material>();
            Color core = new Color(2.75f, 2.38f, 1.18f, 1f);
            Color main = new Color(2.10f, 1.45f, 0.34f, 1f);
            Color rim  = new Color(0.92f, 0.48f, 0.08f, 1f);
            Color lCol = new Color(1.0f, 0.88f, 0.46f);

            var sigilMat = CreateSigilMat(main, core, 1.35f, 8f);
            mats.Add(sigilMat);
            var floorSigil = SpawnMesh(root.transform, "CelestialFloorSigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.050f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);
            var skySigil = SpawnMesh(root.transform, "CelestialSkySigil", _quadMesh, sigilMat,
                new Vector3(0f, 3.6f * S, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            // Translucent fluted cathedral sunbeam shafts (feathered edges, zero hard vertical rails!)
            var outerRayMat = CreateScrollMat(core, main, rim,
                new Vector4(10.5f, 0.55f, 0.03f, 0f), new Vector4(0.28f, -2.4f, -0.22f, -1.6f),
                1.15f, 1f, new Vector4(0.10f, 0.24f, 0f, 0.54f), true, CompareFunction.LessEqual);
            mats.Add(outerRayMat);
            var outerRay = SpawnMesh(root.transform, "OuterGodRay", _cylinderMesh, outerRayMat,
                new Vector3(0f, 0.04f, 0f), Quaternion.identity, Vector3.zero);

            var innerRayMat = CreateScrollMat(core, main, rim,
                new Vector4(6.5f, 0.50f, -0.04f, 0f), new Vector4(-0.35f, -3.0f, 0.25f, -2.0f),
                1.35f, 1f, new Vector4(0.08f, 0.22f, 0f, 0.44f), true, CompareFunction.LessEqual);
            mats.Add(innerRayMat);
            var innerRay = SpawnMesh(root.transform, "InnerHolyShaft", _cylinderMesh, innerRayMat,
                new Vector3(0f, 0.04f, -0.04f), Quaternion.identity, Vector3.zero);

            var sunburstMat = CreateBillboardMat(BuildStarSparkTexture(), core * 0.78f, true, CompareFunction.Always);
            mats.Add(sunburstMat);
            var sunburst = SpawnMesh(root.transform, "Sunburst", _quadMesh, sunburstMat,
                new Vector3(0f, 1.32f * S, -0.18f), Quaternion.Euler(18f, 0f, 0f), Vector3.zero);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 1.2f, -0.5f), lCol, 10.5f);
            SpawnPixelSparkles(root.transform, new Vector3(0f, 0.15f, 0f), new Color(1.0f, 0.92f, 0.55f), 34, 0.98f * S, -0.42f, 1.4f, 3.8f, 0.095f, 0.23f, true);
            SpawnPixelDebris(root.transform, new Vector3(0f, 0.18f, 0f), new Color(1.0f, 0.84f, 0.38f), 28, 0.82f * S, -0.35f, 1.1f, 3.1f, 0.05f, 0.11f, true);

            float dur = 1.22f / spd;
            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float rise = EaseOutCubic(Mathf.Clamp01(u / 0.26f));
                float fade = u > 0.64f ? (u - 0.64f) / 0.36f : 0f;

                float sigSc = 2.65f * S * rise;
                floorSigil.transform.localScale = new Vector3(sigSc, sigSc, 1f);
                skySigil.transform.localScale = new Vector3(sigSc * 0.72f, sigSc * 0.72f, 1f);
                sigilMat.SetFloat("_Progress", u);
                sigilMat.SetFloat("_Intensity", (1f - fade) * 1.28f);

                float h = 5.4f * S;
                float rOut = 1.55f * S * rise * (1f - fade * 0.25f);
                outerRay.transform.localScale = new Vector3(rOut, h, rOut);
                outerRayMat.SetFloat("_Dissolve", Mathf.Lerp(0.30f, 1.15f, fade * fade));

                float rIn = 0.56f * S * rise * (1f - fade * 0.45f);
                innerRay.transform.localScale = new Vector3(rIn, h, rIn);
                innerRayMat.SetFloat("_Dissolve", Mathf.Lerp(0.28f, 1.15f, fade * fade));

                float sbEnv = Mathf.Sin(u * Mathf.PI);
                sunburst.transform.localScale = Vector3.one * (1.35f * S * (0.42f + 0.58f * sbEnv));
                sunburst.transform.localRotation = Quaternion.Euler(18f, 0f, t * 48f);
                sunburstMat.SetColor("_BaseColor", core * (sbEnv * 0.78f));

                ptLight.intensity = 13.0f * rise * (1f - fade * 0.9f);
                t += Time.deltaTime;
                yield return null;
            }
            floorSigil.SetActive(false); skySigil.SetActive(false); outerRay.SetActive(false); innerRay.SetActive(false); sunburst.SetActive(false);
            ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.28f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 11. DARK ULTIMATE (★ 深渊黑洞崩灭 — 3D Singularity + Accretion Rings + Abyssal Detonation!)
        // =========================================================================
        private IEnumerator PlayDarkSingularityUltimateRoutine(Vector3 footPos, Vector3 centerPos, float S, float spd)
        {
            var root = new GameObject("Octopath_DarkUltimate");
            root.transform.SetParent(transform, false);
            root.transform.position = footPos;

            var mats = new List<Material>();
            var dynMeshes = new List<Mesh>();
            Color core = new Color(4.2f, 1.2f, 5.2f, 1f);
            Color main = new Color(2.2f, 0.25f, 3.8f, 1f);
            Color rim  = new Color(0.28f, 0.02f, 0.55f, 1f);
            Color lCol = new Color(0.74f, 0.20f, 1.0f);
            Vector3 orbPos = new Vector3(0f, Mathf.Max(0.82f, (centerPos.y - footPos.y) + 0.18f), -0.14f);

            var sigilMat = CreateSigilMat(main, core, -2.0f, 8f);
            mats.Add(sigilMat);
            var sigil = SpawnMesh(root.transform, "AbyssSigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.050f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            // Pitch-black singularity void core (alpha blend black center)
            var voidMat = CreateBillboardMat(JRPGUiArt.BokehOrbTexture ?? Texture2D.whiteTexture, new Color(0.02f, 0.0f, 0.05f, 0.96f), false, CompareFunction.Always);
            mats.Add(voidMat);
            var voidCore = SpawnMesh(root.transform, "VoidCore", _quadMesh, voidMat, orbPos, Quaternion.Euler(18f, 0f, 0f), Vector3.zero);

            // Blazing Fresnel event-horizon shell around the black hole
            var horizonMat = CreateScrollMat(core, main, rim,
                new Vector4(4.0f, 3.0f, 0.6f, 0f), new Vector4(1.4f, -2.4f, -1.2f, 1.8f),
                2.2f, 0f, new Vector4(0.01f, 0.01f, 0f, 1.55f), true, CompareFunction.Always);
            mats.Add(horizonMat);
            var horizon = SpawnMesh(root.transform, "EventHorizon", _sphereMesh, horizonMat, orbPos, Quaternion.identity, Vector3.zero);

            // Two counter-rotating tilted 3D accretion rings
            var ringMat = CreateScrollMat(core, main, rim,
                new Vector4(7f, 2f, 0.35f, 0f), new Vector4(2.2f, -1.8f, -1.5f, 1.2f),
                0f, 0f, new Vector4(0.22f, 0.22f, 0f, 1.4f), true, CompareFunction.Always);
            mats.Add(ringMat);
            var acc1 = SpawnMesh(root.transform, "AccretionRing1", _ringMesh, ringMat, orbPos, Quaternion.Euler(72f, 0f, 24f), Vector3.zero);
            var acc2 = SpawnMesh(root.transform, "AccretionRing2", _ringMesh, ringMat, orbPos, Quaternion.Euler(68f, 0f, -28f), Vector3.zero);

            // Detonation Shockwave Dome + 4 Abyssal Lightning Arcs
            var detDomeMat = CreateScrollMat(core * 1.15f, main, rim,
                new Vector4(4.5f, 3.2f, 0.5f, 0f), new Vector4(1.6f, -3.2f, -1.4f, 2.0f),
                1.7f, 0f, new Vector4(0.02f, 0.02f, 0f, 1.5f), true, CompareFunction.Always);
            mats.Add(detDomeMat);
            var detDome = SpawnMesh(root.transform, "AbyssDetonationDome", _sphereMesh, detDomeMat, orbPos, Quaternion.identity, Vector3.zero);
            detDome.SetActive(false);

            var arcMat = CreateBillboardMat(Texture2D.whiteTexture, core, true, CompareFunction.Always);
            mats.Add(arcMat);
            var arcs = new MeshFilter[4];
            for (int k = 0; k < 4; k++)
            {
                var dm = new Mesh { name = $"DarkArc_{k}" };
                dynMeshes.Add(dm);
                arcs[k] = SpawnMesh(root.transform, $"DarkArc_{k}", dm, arcMat, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<MeshFilter>();
                arcs[k].gameObject.SetActive(false);
            }

            var ptLight = SpawnPointLight(root.transform, orbPos + new Vector3(0f, 0f, -0.45f), lCol, 9.0f);

            // Phase 1: Singularity Growth & Compression (0..0.52s)
            float chargeDur = 0.52f / spd;
            float t = 0f;
            while (t < chargeDur)
            {
                float u = Mathf.Clamp01(t / chargeDur);
                float grow = u < 0.72f ? EaseOutCubic(u / 0.72f) : Mathf.Lerp(1.0f, 0.35f, (u - 0.72f) / 0.28f);

                sigil.transform.localScale = Vector3.one * (3.0f * S * EaseOutCubic(u));
                sigilMat.SetFloat("_Progress", u * 0.45f);
                sigilMat.SetFloat("_Intensity", 1.45f * u);

                voidCore.transform.localScale = Vector3.one * (1.55f * S * grow);
                horizon.transform.localScale = Vector3.one * (1.28f * S * grow);
                acc1.transform.localScale = Vector3.one * (2.35f * S * grow);
                acc2.transform.localScale = Vector3.one * (1.95f * S * grow);
                acc1.transform.localRotation = Quaternion.Euler(72f, t * 280f, 24f);
                acc2.transform.localRotation = Quaternion.Euler(68f, -t * 320f, -28f);

                ptLight.intensity = 10.0f * u;
                t += Time.deltaTime;
                yield return null;
            }

            // Phase 2: ABYSSAL DETONATION!
            voidCore.SetActive(false); horizon.SetActive(false);
            detDome.SetActive(true);
            for (int k = 0; k < 4; k++) arcs[k].gameObject.SetActive(true);
            SpawnBokehBurst(root.transform, orbPos, lCol, 46, 0.45f * S, -0.15f, 3.0f, 7.2f, 0.08f, 0.22f, false);
            SpawnDiamondSparks(root.transform, orbPos, new Color(1.0f, 0.42f, 0.95f), 32, 0.35f * S, 0.55f, 3.4f, 8.0f, 0.09f, 0.20f);

            float blastDur = 0.85f / spd;
            t = 0f;
            float nextJitter = 0f;
            int seed = 505;
            while (t < blastDur)
            {
                float u = Mathf.Clamp01(t / blastDur);
                float fade = u > 0.48f ? (u - 0.48f) / 0.52f : 0f;

                float dSc = 2.75f * S * EaseOutCubic(Mathf.Clamp01(u * 1.9f));
                detDome.transform.localScale = Vector3.one * dSc;
                detDomeMat.SetFloat("_Dissolve", Mathf.Lerp(0.05f, 1.18f, u * u));

                float rSc = 3.45f * S * EaseOutCubic(u);
                acc1.transform.localScale = Vector3.one * rSc;
                acc2.transform.localScale = Vector3.one * (rSc * 0.85f);
                ringMat.SetFloat("_Dissolve", Mathf.Lerp(0.05f, 1.18f, u));

                if (t >= nextJitter)
                {
                    nextJitter = t + 0.048f;
                    seed += 23;
                    for (int k = 0; k < 4; k++)
                    {
                        float ang = k * Mathf.PI * 0.5f + 0.45f;
                        Vector3 tip = orbPos + new Vector3(Mathf.Cos(ang) * 1.95f * S, Mathf.Sin(ang) * 1.45f * S, 0f);
                        UpdateLightningRibbonMesh(arcs[k].sharedMesh, orbPos, tip, 0.075f * S * (1f - fade), 0.38f * S, seed + k * 19);
                    }
                }
                arcMat.SetColor("_BaseColor", core * (1f - fade));

                sigilMat.SetFloat("_Progress", 0.45f + u * 0.55f);
                sigilMat.SetFloat("_Intensity", (1f - fade) * 1.4f);
                ptLight.intensity = 16.5f * (1f - u * 0.88f);

                t += Time.deltaTime;
                yield return null;
            }
            sigil.SetActive(false); acc1.SetActive(false); acc2.SetActive(false); detDome.SetActive(false);
            for (int k = 0; k < 4; k++) arcs[k].gameObject.SetActive(false);
            ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.26f / spd);
            for (int i = 0; i < dynMeshes.Count; i++) if (dynMeshes[i] != null) Destroy(dynMeshes[i]);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 12. HEAL (Octopath Cleric Emerald-Gold Magic Circle + Rising Light Veil!)
        // =========================================================================
        private IEnumerator PlayHealVeilRoutine(Vector3 footPos, float S, float spd)
        {
            var root = new GameObject("Octopath_Heal");
            root.transform.SetParent(transform, false);
            root.transform.position = footPos;

            var mats = new List<Material>();
            Color core = new Color(1.65f, 2.55f, 1.75f, 1f);
            Color main = new Color(0.18f, 1.85f, 0.88f, 1f);
            Color rim  = new Color(0.06f, 0.72f, 0.34f, 1f);
            Color lCol = new Color(0.32f, 1.0f, 0.62f);

            var sigilMat = CreateSigilMat(main, core, 1.15f, 6f);
            mats.Add(sigilMat);
            var sigil = SpawnMesh(root.transform, "HealSigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.048f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            var veilMat = CreateScrollMat(core, main, rim,
                new Vector4(5.2f, 1.6f, 0.30f, 0f), new Vector4(0.35f, -2.0f, -0.35f, -1.4f),
                1.15f, 1f, new Vector4(0.16f, 0.36f, 0f, 0.64f), true, CompareFunction.LessEqual);
            mats.Add(veilMat);
            var veil = SpawnMesh(root.transform, "HealLightVeil", _cylinderMesh, veilMat,
                new Vector3(0f, 0.04f, 0f), Quaternion.identity, Vector3.zero);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0.85f, -0.35f), lCol, 6.8f);
            SpawnPixelSparkles(root.transform, new Vector3(0f, 0.15f, 0f), new Color(0.45f, 1.0f, 0.68f), 26, 0.78f * S, -0.38f, 0.95f, 2.5f, 0.085f, 0.19f, true);
            SpawnPixelDebris(root.transform, new Vector3(0f, 0.12f, 0f), new Color(0.95f, 0.92f, 0.56f), 20, 0.68f * S, -0.32f, 0.85f, 2.2f, 0.048f, 0.095f, true);

            float dur = 1.08f / spd;
            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float rise = EaseOutCubic(Mathf.Clamp01(u / 0.28f));
                float fade = u > 0.64f ? (u - 0.64f) / 0.36f : 0f;

                float sigSc = 1.85f * S * rise;
                sigil.transform.localScale = new Vector3(sigSc, sigSc, 1f);
                sigilMat.SetFloat("_Progress", u);
                sigilMat.SetFloat("_Intensity", (1f - fade) * 1.25f);

                veil.transform.localScale = new Vector3(1.06f * S * rise, 1.72f * S * rise, 1.06f * S * rise);
                veil.transform.localRotation = Quaternion.Euler(0f, t * 85f, 0f);
                veilMat.SetFloat("_Dissolve", Mathf.Lerp(0.26f, 1.15f, fade * fade));

                ptLight.intensity = 8.5f * rise * (1f - fade);
                t += Time.deltaTime;
                yield return null;
            }
            sigil.SetActive(false); veil.SetActive(false); ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.24f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 13. DEFEND (3D Translucent Cyan-Gold Geodesic Energy Dome + Rune Floor!)
        // =========================================================================
        private IEnumerator PlayDefendShieldRoutine(Vector3 footPos, Vector3 centerPos, float S, float spd)
        {
            var root = new GameObject("Octopath_Defend");
            root.transform.SetParent(transform, false);
            root.transform.position = footPos;

            var mats = new List<Material>();
            Color core = new Color(4.0f, 4.8f, 5.6f, 1f);
            Color main = new Color(0.45f, 2.25f, 4.4f, 1f);
            Color rim  = new Color(0.12f, 0.55f, 1.85f, 1f);
            Color lCol = new Color(0.42f, 0.86f, 1.0f);

            var sigilMat = CreateSigilMat(main, core, 1.0f, 6f);
            mats.Add(sigilMat);
            var sigil = SpawnMesh(root.transform, "ShieldSigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.048f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            var domeMat = CreateScrollMat(core, main, rim,
                new Vector4(5.5f, 4.0f, 0.15f, 0f), new Vector4(0.65f, -1.6f, -0.55f, 1.1f),
                2.1f, 0f, new Vector4(0.04f, 0.04f, 0f, 1.25f), true, CompareFunction.LessEqual);
            mats.Add(domeMat);
            var dome = SpawnMesh(root.transform, "AegisDome", _sphereMesh, domeMat,
                new Vector3(0f, Mathf.Max(0.55f, centerPos.y - footPos.y), 0f), Quaternion.identity, Vector3.zero);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0.75f, -0.35f), lCol, 5.5f);
            SpawnBokehBurst(root.transform, new Vector3(0f, 0.2f, 0f), lCol, 22, 0.65f * S, -0.3f, 0.9f, 2.4f, 0.08f, 0.18f, true);

            float dur = 1.02f / spd;
            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float pop = EaseOutCubic(Mathf.Clamp01(u / 0.24f));
                float fade = u > 0.65f ? (u - 0.65f) / 0.35f : 0f;

                float sigSc = 1.65f * S * pop;
                sigil.transform.localScale = new Vector3(sigSc, sigSc, 1f);
                sigilMat.SetFloat("_Progress", u);
                sigilMat.SetFloat("_Intensity", (1f - fade) * 1.25f);

                float dSc = 1.26f * S * pop;
                dome.transform.localScale = new Vector3(dSc, dSc * 1.08f, dSc);
                dome.transform.localRotation = Quaternion.Euler(0f, t * 72f, 0f);
                domeMat.SetFloat("_Dissolve", Mathf.Lerp(0.08f, 1.16f, fade * fade));

                ptLight.intensity = 7.8f * pop * (1f - fade);
                t += Time.deltaTime;
                yield return null;
            }
            sigil.SetActive(false); dome.SetActive(false); ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.22f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 14. BUFF ATK (战意咆哮 / 物理强化 — Crimson-Gold Warrior Power-Up Aura!)
        // =========================================================================
        private IEnumerator PlayBuffAtkAuraRoutine(Vector3 footPos, float S, float spd)
        {
            var root = new GameObject("Octopath_BuffAtk");
            root.transform.SetParent(transform, false);
            root.transform.position = footPos;

            var mats = new List<Material>();
            Color core = new Color(5.2f, 4.1f, 1.8f, 1f);
            Color main = new Color(3.8f, 0.72f, 0.22f, 1f);
            Color rim  = new Color(1.3f, 0.12f, 0.08f, 1f);
            Color lCol = new Color(1.0f, 0.38f, 0.18f);

            var sigilMat = CreateSigilMat(main, core, 2.4f, 6f);
            mats.Add(sigilMat);
            var sigil = SpawnMesh(root.transform, "RageSigil", _quadMesh, sigilMat,
                new Vector3(0f, 0.048f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            var auraMat = CreateScrollMat(core, main, rim,
                new Vector4(5.2f, 1.8f, 0.35f, 0f), new Vector4(0.5f, -3.6f, -0.5f, -2.5f),
                1.5f, 0f, new Vector4(0.14f, 0.36f, 0f, 1.25f), true, CompareFunction.LessEqual);
            mats.Add(auraMat);
            var aura = SpawnMesh(root.transform, "WarriorPowerAura", _cylinderMesh, auraMat,
                new Vector3(0f, 0.04f, 0f), Quaternion.identity, Vector3.zero);

            var ringMat = CreateScrollMat(core, main, rim,
                new Vector4(6f, 2f, 0f, 0f), new Vector4(0.8f, -1.8f, 0f, 0f),
                0f, 0f, new Vector4(0.24f, 0.24f, 0f, 1.35f), true, CompareFunction.Always);
            mats.Add(ringMat);
            var pulseRing = SpawnMesh(root.transform, "PowerPulseRing", _ringMesh, ringMat,
                new Vector3(0f, 0.10f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0.75f, -0.35f), lCol, 5.8f);
            SpawnDiamondSparks(root.transform, new Vector3(0f, 0.20f, 0f), lCol, 28, 0.55f * S, -0.85f, 1.6f, 3.8f, 0.08f, 0.18f);

            float dur = 0.96f / spd;
            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float pop = EaseOutCubic(Mathf.Clamp01(u / 0.24f));
                float fade = u > 0.62f ? (u - 0.62f) / 0.38f : 0f;

                float sigSc = 1.65f * S * pop;
                sigil.transform.localScale = new Vector3(sigSc, sigSc, 1f);
                sigilMat.SetFloat("_Progress", u);
                sigilMat.SetFloat("_Intensity", (1f - fade) * 1.35f);

                aura.transform.localScale = new Vector3(1.02f * S * pop, 1.58f * S * pop, 1.02f * S * pop);
                aura.transform.localRotation = Quaternion.Euler(0f, t * 130f, 0f);
                auraMat.SetFloat("_Dissolve", Mathf.Lerp(0.10f, 1.16f, fade * fade));

                float pr = 1.85f * S * EaseOutCubic(u);
                pulseRing.transform.localScale = new Vector3(pr, pr, 1f);
                pulseRing.transform.localPosition = new Vector3(0f, 0.10f + u * 1.15f * S, 0f);
                ringMat.SetFloat("_Dissolve", Mathf.Lerp(0.06f, 1.18f, u));

                ptLight.intensity = 9.5f * pop * (1f - fade);
                t += Time.deltaTime;
                yield return null;
            }
            sigil.SetActive(false); aura.SetActive(false); pulseRing.SetActive(false); ptLight.intensity = 0f;
            yield return new WaitForSeconds(0.22f / spd);
            Cleanup(root, mats);
        }

        // =========================================================================
        // 15. THUNDER SLASH (雷霆斩 / 天雷斩 — Electric Crescent Arc + Branching Lightning!)
        // =========================================================================
        private IEnumerator PlayThunderSlashRoutine(Vector3 footPos, Vector3 centerPos, bool reverseDir, float S, float spd)
        {
            var root = new GameObject("Octopath_ThunderSlash");
            root.transform.SetParent(transform, false);
            root.transform.position = centerPos + new Vector3(0f, 0.04f, -0.18f);

            var mats = new List<Material>();
            var dynMeshes = new List<Mesh>();
            Color edgeCol = new Color(5.4f, 5.5f, 4.2f, 1f);
            Color trailCol = new Color(0.55f, 2.5f, 5.2f, 1f);
            Color outerCol = new Color(0.18f, 0.65f, 2.4f, 1f);
            Color lCol = new Color(0.65f, 0.90f, 1.0f);

            float dirSign = reverseDir ? -1f : 1f;
            var slashMat = CreateSlashMat(edgeCol, trailCol, outerCol, 0.66f);
            mats.Add(slashMat);
            float sc1 = 1.24f * S;
            Quaternion rot1 = Quaternion.Euler(20f, 0f, dirSign * 28f);
            Vector3 off1 = rot1 * new Vector3(-0.36f * sc1 * dirSign, 0f, 0f);
            var arc1 = SpawnMesh(root.transform, "ThunderBladeArc", _slashArcMesh, slashMat,
                off1, rot1, new Vector3(sc1 * dirSign, sc1, sc1));

            var boltMat = CreateBillboardMat(Texture2D.whiteTexture, edgeCol, true, CompareFunction.Always);
            mats.Add(boltMat);
            var glowBoltMat = CreateBillboardMat(Texture2D.whiteTexture, trailCol * 0.78f, true, CompareFunction.Always);
            mats.Add(glowBoltMat);
            var bolts = new MeshFilter[3];
            var boltGlows = new MeshFilter[3];
            for (int b = 0; b < 3; b++)
            {
                var m1 = new Mesh { name = $"TSBolt_{b}" };
                var m2 = new Mesh { name = $"TSBoltGlow_{b}" };
                dynMeshes.Add(m1); dynMeshes.Add(m2);
                bolts[b] = SpawnMesh(root.transform, $"TSBolt_{b}", m1, boltMat, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<MeshFilter>();
                boltGlows[b] = SpawnMesh(root.transform, $"TSBoltGlow_{b}", m2, glowBoltMat, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<MeshFilter>();
            }

            var ringMat = CreateScrollMat(edgeCol, trailCol, outerCol,
                new Vector4(6f, 2f, 0f, 0f), new Vector4(1.2f, -2.0f, 0f, 0f),
                0f, 0f, new Vector4(0.24f, 0.24f, 0f, 1.4f), true, CompareFunction.Always);
            mats.Add(ringMat);
            var shockRing = SpawnMesh(root.transform, "ElectricShockRing", _ringMesh, ringMat,
                Vector3.zero, Quaternion.Euler(18f, 0f, 0f), Vector3.zero);

            var ptLight = SpawnPointLight(root.transform, new Vector3(0f, 0.2f, -0.48f), lCol, 8.2f);
            SpawnDiamondSparks(root.transform, Vector3.zero, lCol, 36, 0.25f * S, 0.9f, 3.4f, 7.6f, 0.08f, 0.20f);

            float dur = 0.72f / spd;
            float t = 0f;
            float nextJitter = 0f;
            int seed = 313;
            float footLocalY = footPos.y - centerPos.y;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float fade = u > 0.56f ? (u - 0.56f) / 0.44f : 0f;

                float su = Mathf.Clamp01(u / 0.72f);
                slashMat.SetFloat("_Progress", Mathf.Lerp(0.05f, 1.42f, EaseOutCubic(su)));
                slashMat.SetFloat("_Intensity", su < 0.72f ? 1.45f : Mathf.Lerp(1.45f, 0f, (su - 0.72f) / 0.28f));

                if (t >= nextJitter)
                {
                    nextJitter = t + 0.042f;
                    seed += 29;
                    float ws = (1f - fade * 0.65f) * S;
                    UpdateLightningRibbonMesh(bolts[0].sharedMesh, new Vector3(0f, 3.6f * S, 0f), new Vector3(0f, footLocalY, 0f), 0.10f * ws, 0.42f * S, seed);
                    UpdateLightningRibbonMesh(boltGlows[0].sharedMesh, new Vector3(0f, 3.6f * S, 0.02f), new Vector3(0f, footLocalY, 0.02f), 0.26f * ws, 0.42f * S, seed);
                    UpdateLightningRibbonMesh(bolts[1].sharedMesh, new Vector3(-0.95f * S, 0.65f * S, 0f), new Vector3(0.95f * S, -0.55f * S, 0f), 0.06f * ws, 0.26f * S, seed + 17);
                    UpdateLightningRibbonMesh(boltGlows[1].sharedMesh, new Vector3(-0.95f * S, 0.65f * S, 0.02f), new Vector3(0.95f * S, -0.55f * S, 0.02f), 0.16f * ws, 0.26f * S, seed + 17);
                    UpdateLightningRibbonMesh(bolts[2].sharedMesh, new Vector3(0.85f * S, 0.75f * S, 0f), new Vector3(-0.75f * S, -0.60f * S, 0f), 0.05f * ws, 0.24f * S, seed + 41);
                    UpdateLightningRibbonMesh(boltGlows[2].sharedMesh, new Vector3(0.85f * S, 0.75f * S, 0.02f), new Vector3(-0.75f * S, -0.60f * S, 0.02f), 0.14f * ws, 0.24f * S, seed + 41);
                }

                float flk = Mathf.Sin(t * 95f) > -0.35f ? 1f : 0.45f;
                boltMat.SetColor("_BaseColor", edgeCol * ((1f - fade) * flk));
                glowBoltMat.SetColor("_BaseColor", trailCol * ((1f - fade) * 0.85f * flk));

                float rSc = 2.45f * S * EaseOutCubic(u);
                shockRing.transform.localScale = new Vector3(rSc, rSc, 1f);
                ringMat.SetFloat("_Dissolve", Mathf.Lerp(0.05f, 1.18f, u));

                ptLight.intensity = 14.0f * (1f - fade) * flk;
                t += Time.deltaTime;
                yield return null;
            }
            arc1.SetActive(false); shockRing.SetActive(false); ptLight.intensity = 0f;
            for (int b = 0; b < 3; b++) { bolts[b].gameObject.SetActive(false); boltGlows[b].gameObject.SetActive(false); }
            yield return new WaitForSeconds(0.24f / spd);
            for (int i = 0; i < dynMeshes.Count; i++) if (dynMeshes[i] != null) Destroy(dynMeshes[i]);
            Cleanup(root, mats);
        }

        // =========================================================================
        // HELPERS: MATERIALS, LIGHTS, GPU PARTICLES & PROCEDURAL 3D MESHES
        // =========================================================================
        private Material CreateScrollMat(
            Color core, Color main, Color rim, Vector4 noiseScale, Vector4 scrollSpeed,
            float fresnelPow, float fresnelInv, Vector4 edgeFade, bool additive, CompareFunction zTest)
        {
            var sh = _scrollShader ?? Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(sh);
            m.SetColor("_CoreColor", core);
            m.SetColor("_MainColor", main);
            m.SetColor("_RimColor", rim);
            m.SetVector("_NoiseScale", noiseScale);
            m.SetVector("_ScrollSpeed", scrollSpeed);
            m.SetFloat("_Dissolve", 0.05f);
            m.SetFloat("_FresnelPower", fresnelPow);
            m.SetFloat("_FresnelInvert", fresnelInv);
            m.SetVector("_EdgeFade", edgeFade);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZTest", (float)zTest);
            m.SetFloat("_Cull", 0f);
            m.renderQueue = (int)RenderQueue.Transparent + (zTest == CompareFunction.Always ? 24 : 12);
            return m;
        }

        private Material CreateSlashMat(Color core, Color trail, Color outer, float arcLen)
        {
            var sh = _slashShader ?? Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(sh);
            m.SetColor("_CoreColor", core);
            m.SetColor("_TrailColor", trail);
            m.SetColor("_OuterColor", outer);
            m.SetFloat("_Progress", 0f);
            m.SetFloat("_ArcLength", arcLen);
            m.SetFloat("_Intensity", 1.3f);
            m.SetFloat("_ZTest", (float)CompareFunction.Always);
            m.renderQueue = (int)RenderQueue.Transparent + 30;
            return m;
        }

        private Material CreateSigilMat(Color main, Color core, float rotSpeed, float starPoints)
        {
            var sh = _sigilShader ?? Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(sh);
            m.SetColor("_MainColor", main);
            m.SetColor("_CoreColor", core);
            m.SetFloat("_RotSpeed", rotSpeed);
            m.SetFloat("_Progress", 0f);
            m.SetFloat("_StarPoints", starPoints);
            m.SetFloat("_Intensity", 1.25f);
            m.renderQueue = (int)RenderQueue.Transparent + 6;
            return m;
        }

        private Material CreateBillboardMat(Texture2D tex, Color tint, bool additive, CompareFunction zTest)
        {
            var sh = _billboardShader ?? Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(sh);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_SrcBlend", additive ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZTest", (float)zTest);
            m.SetFloat("_Cull", 0f);
            m.renderQueue = (int)RenderQueue.Transparent + 32;
            return m;
        }

        private static GameObject SpawnMesh(
            Transform parent, string name, Mesh mesh, Material mat,
            Vector3 localPos, Quaternion localRot, Vector3 localScale)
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
            return go;
        }

        private static Light SpawnPointLight(Transform parent, Vector3 localPos, Color col, float range)
        {
            var go = new GameObject("OctopathLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.intensity = 0f;
            return l;
        }

        private void SpawnBokehBurst(
            Transform parent, Vector3 localPos, Color col, int count, float radius,
            float gravity, float speedMin, float speedMax, float sizeMin, float sizeMax, bool circleUp)
        {
            SpawnParticles(parent, "OctopathBokeh", _softOrbParticleMat, localPos, col, count, radius, gravity, speedMin, speedMax, sizeMin, sizeMax, circleUp);
        }

        private void SpawnDiamondSparks(
            Transform parent, Vector3 localPos, Color col, int count, float radius,
            float gravity, float speedMin, float speedMax, float sizeMin, float sizeMax)
        {
            SpawnParticles(parent, "OctopathSparks", _diamondSparkMat, localPos, col, count, radius, gravity, speedMin, speedMax, sizeMin, sizeMax, false);
        }

        private void SpawnPixelDebris(
            Transform parent, Vector3 localPos, Color col, int count, float radius,
            float gravity, float speedMin, float speedMax, float sizeMin, float sizeMax, bool circleUp)
        {
            SpawnParticles(parent, "FlagshipPixelDebris", _pixelSquareMat != null ? _pixelSquareMat : _diamondSparkMat,
                localPos, col, count, radius, gravity, speedMin, speedMax, sizeMin, sizeMax, circleUp);
        }

        private void SpawnPixelSparkles(
            Transform parent, Vector3 localPos, Color col, int count, float radius,
            float gravity, float speedMin, float speedMax, float sizeMin, float sizeMax, bool circleUp)
        {
            SpawnParticles(parent, "FlagshipPixelStars", _pixelStarMat != null ? _pixelStarMat : _diamondSparkMat,
                localPos, col, count, radius, gravity, speedMin, speedMax, sizeMin, sizeMax, circleUp);
        }

        private static void SpawnParticles(
            Transform parent, string name, Material mat, Vector3 localPos, Color col, int count, float radius,
            float gravity, float speedMin, float speedMax, float sizeMin, float sizeMax, bool circleUp)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            if (circleUp) go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.duration = 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.72f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(col.r * 2.4f, col.g * 2.4f, col.b * 2.4f, 1f);
            main.maxParticles = Mathf.Max(32, count + 8);

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 1, 64)) });

            var shape = ps.shape;
            shape.shapeType = circleUp ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Max(0.1f, radius);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
        }

        private static void Cleanup(GameObject root, List<Material> mats)
        {
            for (int i = 0; i < mats.Count; i++) if (mats[i] != null) Destroy(mats[i]);
            if (root != null) Destroy(root);
        }

        private static float EaseOutCubic(float x)
        {
            x = Mathf.Clamp01(x);
            float inv = 1f - x;
            return 1f - inv * inv * inv;
        }

        // =========================================================================
        // PROCEDURAL 3D MESH GENERATORS (CACHED ONCE)
        // =========================================================================
        private static Mesh BuildCenteredQuad()
        {
            var m = new Mesh { name = "Octopath_Quad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildSlashRibbonMesh(int segs, float innerR, float outerR, float sweepDeg)
        {
            var m = new Mesh { name = "Octopath_SlashRibbon" };
            int vCount = (segs + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segs * 6];
            float startRad = -sweepDeg * 0.5f * Mathf.Deg2Rad;
            float spanRad = sweepDeg * Mathf.Deg2Rad;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = startRad + u * spanRad;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float zArc = Mathf.Sin(u * Mathf.PI) * -0.18f;
                verts[i * 2]     = new Vector3(c * innerR, s * innerR, zArc);
                verts[i * 2 + 1] = new Vector3(c * outerR, s * outerR, zArc);
                uvs[i * 2]     = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                if (i < segs)
                {
                    int b = i * 2, t = i * 6;
                    tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 2;
                    tris[t + 3] = b + 2; tris[t + 4] = b + 1; tris[t + 5] = b + 3;
                }
            }
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildOpenCylinderMesh(int segs, float botR, float topR, float height)
        {
            var m = new Mesh { name = "Octopath_VolCylinder" };
            int vCount = (segs + 1) * 2;
            var verts = new Vector3[vCount];
            var norms = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                Vector3 n = new Vector3(c, 0f, s).normalized;
                verts[i * 2]     = new Vector3(c * botR, 0f, s * botR);
                verts[i * 2 + 1] = new Vector3(c * topR, height, s * topR);
                norms[i * 2] = n; norms[i * 2 + 1] = n;
                uvs[i * 2]     = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                if (i < segs)
                {
                    int b = i * 2, t = i * 6;
                    tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }
            m.vertices = verts; m.normals = norms; m.uv = uvs; m.triangles = tris;
            return m;
        }

        private static Mesh BuildUvSphereMesh(int slices, int stacks)
        {
            var m = new Mesh { name = "Octopath_Sphere" };
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                float phi = v * Mathf.PI;
                for (int sl = 0; sl <= slices; sl++)
                {
                    float u = sl / (float)slices;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 n = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    verts.Add(n * 0.5f);
                    norms.Add(n);
                    uvs.Add(new Vector2(u, v));
                }
            }
            int stride = slices + 1;
            for (int st = 0; st < stacks; st++)
            {
                for (int sl = 0; sl < slices; sl++)
                {
                    int a = st * stride + sl, b = a + 1, c = a + stride, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            return m;
        }

        private static Mesh BuildFlatRingMesh(int segs, float innerR, float outerR)
        {
            var m = new Mesh { name = "Octopath_Ring" };
            int vCount = (segs + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i * 2]     = new Vector3(c * innerR * 0.5f, s * innerR * 0.5f, 0f);
                verts[i * 2 + 1] = new Vector3(c * outerR * 0.5f, s * outerR * 0.5f, 0f);
                uvs[i * 2]     = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                if (i < segs)
                {
                    int b = i * 2, t = i * 6;
                    tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 2;
                    tris[t + 3] = b + 2; tris[t + 4] = b + 1; tris[t + 5] = b + 3;
                }
            }
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildIceLanceMesh()
        {
            var m = new Mesh { name = "Octopath_IceLance" };
            const int sides = 6;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            // Sharp bottom tip (0), middle hexagonal ring (1..6), tapered top tip (7)
            verts.Add(new Vector3(0f, 0f, 0f)); uvs.Add(new Vector2(0.5f, 0f));
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0.72f, Mathf.Sin(a) * 0.5f));
                uvs.Add(new Vector2(i / (float)sides, 0.72f));
            }
            verts.Add(new Vector3(0f, 1.0f, 0f)); uvs.Add(new Vector2(0.5f, 1f));
            for (int i = 0; i < sides; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % sides;
                tris.Add(0); tris.Add(b); tris.Add(a);
                tris.Add(7); tris.Add(a); tris.Add(b);
            }
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }

        private static void UpdateLightningRibbonMesh(Mesh m, Vector3 start, Vector3 end, float halfWidth, float jitterAmp, int seed)
        {
            const int segs = 12;
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];
            Vector3 dir = (end - start).normalized;
            Vector3 right = Vector3.Cross(dir, Vector3.forward);
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;
            right.Normalize();

            var rng = new System.Random(seed);
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                Vector3 p = Vector3.Lerp(start, end, u);
                if (i > 0 && i < segs)
                {
                    float env = Mathf.Sin(u * Mathf.PI);
                    float jx = ((float)rng.NextDouble() * 2f - 1f) * jitterAmp * env;
                    float jz = ((float)rng.NextDouble() * 2f - 1f) * jitterAmp * 0.35f * env;
                    p += right * jx + Vector3.forward * jz;
                }
                float w = halfWidth * Mathf.Lerp(1.15f, 0.55f, u);
                verts[i * 2]     = p - right * w;
                verts[i * 2 + 1] = p + right * w;
                uvs[i * 2]     = new Vector2(0f, u);
                uvs[i * 2 + 1] = new Vector2(1f, u);
                if (i < segs)
                {
                    int b = i * 2, t = i * 6;
                    tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 2;
                    tris[t + 3] = b + 2; tris[t + 4] = b + 1; tris[t + 5] = b + 3;
                }
            }
            m.Clear();
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.RecalculateNormals();
        }

        private static Texture2D BuildStarSparkTexture()
        {
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x - (sz - 1) * 0.5f) / (sz * 0.5f);
                    float ny = (y - (sz - 1) * 0.5f) / (sz * 0.5f);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float core = Mathf.Exp(-r * r * 14f);
                    float crossH = Mathf.Exp(-Mathf.Abs(ny) * 18f) * Mathf.Exp(-Mathf.Abs(nx) * 2.8f);
                    float crossV = Mathf.Exp(-Mathf.Abs(nx) * 18f) * Mathf.Exp(-Mathf.Abs(ny) * 2.8f);
                    float diag1 = Mathf.Exp(-Mathf.Abs(nx - ny) * 16f) * Mathf.Exp(-r * 3.8f) * 0.55f;
                    float diag2 = Mathf.Exp(-Mathf.Abs(nx + ny) * 16f) * Mathf.Exp(-r * 3.8f) * 0.55f;
                    float a = Mathf.Clamp01(core * 1.15f + (crossH + crossV) * 0.92f + diag1 + diag2) * Mathf.Clamp01(1f - r);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildCrispPixelSquareTexture()
        {
            const int sz = 8;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    bool border = x == 0 || y == 0 || x == sz - 1 || y == sz - 1;
                    tex.SetPixel(x, y, border ? new Color(1f, 1f, 1f, 0.35f) : Color.white);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildCrispPixelStarTexture()
        {
            const int sz = 16;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            float mid = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = Mathf.Abs(x - mid);
                    float dy = Mathf.Abs(y - mid);
                    bool core = dx <= 1.5f && dy <= 1.5f;
                    bool armH = dy <= 0.6f && dx <= 6.5f;
                    bool armV = dx <= 0.6f && dy <= 6.5f;
                    bool innerDiamond = (dx + dy) <= 3.2f;
                    float a = core ? 1.0f : (innerDiamond ? 0.88f : ((armH || armV) ? Mathf.Clamp01(1f - Mathf.Max(dx, dy) / 7.5f) : 0f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
