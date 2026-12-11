using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// Flagship v20 Ultimate Fusion — Unified Japanese Cel-Magic Art × Kinetic FF HD-2D Impact & Real-Time Lighting:
    /// - 06 七彩星爆 (rainbow_nova): Antique-gold 7-gem celestial astrolabe, 7 pure jewel star-spirits converging,
    ///   HEAVENLY SKY-TO-EARTH PRISM SPOTLIGHT SLAM ("从天而降 PONG!!" crashing from y=+10 sky -> ground + heavy camera punch shake),
    ///   style-unified Japanese cel-magic 7-color starburst (gpt-image-2.6-sunburst), 7 crashing cathedral prism shafts,
    ///   twin blazing ground shockwaves, 145 radial streaks + 65 ground-rebound bounce sparks + 210 diamond stardust!
    /// - 05 死亡召唤 (dark): Towering dark-horned Grim Reaper rising through dark-flame erosion, twin 3D sculpted black-core
    ///   blood-crimson scythe cleave arcs, full-res screen-space gravity refraction + razor-sharp jagged obsidian spatial rift
    ///   sucking void dust inward -> coiled pinch compression -> MASSIVE DIMENSIONAL SHATTER DETONATION ("爆开!!") with heavy
    ///   camera shake, full-screen shockwave blast, crimson-white detonation flare, twin floor shock rings, and 220 outward shatter sparks!
    /// </summary>
    public sealed partial class HD2DBattleVfxSystem
    {
        // =========================================================================
        // 06. 阿凯 · 七彩星爆 (rainbow_nova) — 2.26s, HitTime = 0.88s
        //     Beat 1 (0.84s->0.91s): Heavenly Prism Spotlight Column CRASHES DOWN from the sky!
        //     Beat 2 (0.91s EXACT): "PONG!!" Touchdown Impact Slam + Camera Shake + 7-Color Cel-Magic Starburst!
        // =========================================================================
        private IEnumerator PlayRainbowNovaUltimate3DRoutine(
            Vector3 footWorldPos, Vector3 centerWorldPos, float scaleMultiplier, float speedScale, float targetWorldHeight)
        {
            EnsureUltimate3DResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier * ComputeTargetFitMultiplier(targetWorldHeight, 1.25f, 0.30f, 0.90f, 1.32f), 0.80f, 1.50f);
            float totalDur = 2.95f / spd;
            // 3-BEAT CHOREOGRAPHY:
            //   Beat 1 (0.00->0.44s): Antique-gold 7-star astrolabe unrolls + 7 gem spirits position on outer star points
            //   Beat 2 (0.44->0.88s): 7 VIVID RAINBOW SPOTLIGHT PILLARS descend FIRST from heaven cleanly across the astrolabe!
            //   Beat 3 (0.85->0.91s -> 2.26s): Central judgment beam slams down ("PONG!!") -> RAZOR-SHARP center starburst & dual-hairline floor rings erupt!
            float pillarsAt = 0.44f / spd;
            float descentAt = 0.84f / spd;
            float slamAt = 0.91f / spd;

            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            if (stage != null) stage.RequestVfxArenaDim(0.70f, totalDur * 0.84f);

            var root = new GameObject("BattleVFX_Flagship_RainbowNova3D");
            root.transform.SetParent(transform, false);
            root.transform.position = centerWorldPos;

            var ownedMats = new List<Material>(34);
            Vector3 floorLocal = new Vector3(0f, (footWorldPos.y - centerWorldPos.y) + 0.032f, 0f);
            Quaternion camFacing = GetCameraFacingRotation(centerWorldPos);

            // LAYER 1: Crisp Hand-Crafted Antique-Gold 7-Gem Astrolabe Ground Seal
            Material floorSealMat;
            bool useTexSeal = _celestialSealTex != null;
            if (useTexSeal)
            {
                floorSealMat = CreateCrispArtMaterial(
                    _celestialSealTex, new Color(1.25f, 1.16f, 0.96f, 0f), new Color(2.6f, 2.0f, 0.75f, 1f),
                    1, true, 0.78f, 1.22f, (int)RenderQueue.Transparent + 4, CompareFunction.LessEqual);
                floorSealMat.SetFloat("_ShimmerAmp", 0.22f);
                floorSealMat.SetFloat("_ShimmerSpeed", 2.4f);
                floorSealMat.SetFloat("_ParchmentBurn", 1.0f);
            }
            else
            {
                floorSealMat = CreateFloorSealMaterial(
                    0, new Color(2.25f, 1.78f, 0.75f, 1f), new Color(0.45f, 1.85f, 2.85f, 1f),
                    0.42f, 1.0f, (int)RenderQueue.Transparent + 4);
            }
            ownedMats.Add(floorSealMat);
            var floorSealTf = CreateQuadLayer(root.transform, "Floor_Celestial7GemAstrolabe", floorSealMat,
                floorLocal, Quaternion.Euler(90f, 0f, 0f), Vector3.one * (4.45f * scl));

            // Soft pure-Gaussian ground bounce radiance
            var floorWarmMat = CreateVfxQuadMaterial(GetOrCreateSoftFloorGlowTexture(),
                new Color(1.00f, 0.78f, 0.34f, 0f), true, (int)RenderQueue.Transparent + 2, CompareFunction.LessEqual);
            ownedMats.Add(floorWarmMat);
            CreateQuadLayer(root.transform, "Floor_SoftWarmRadiance", floorWarmMat,
                floorLocal + new Vector3(0f, -0.005f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one * (5.8f * scl));

            // LAYER 2: 7 Razor-Crisp Faceted Jewel Star-Spirits + Sleek Spectral Ribbon Trails (ZERO blurry bokeh fog balls!)
            const int gemCount = 7;
            var gemNodes = new Transform[gemCount];
            var gemRingTfs = new Transform[gemCount];
            var gemCoreMats = new Material[gemCount];
            var gemRingMats = new Material[gemCount];
            var gemStarMats = new Material[gemCount];
            var gemTrails = new TrailRenderer[gemCount];
            Texture2D gemFacetTex = _crystalGemOrbTex != null ? _crystalGemOrbTex : _pinpointStarTex;
            for (int i = 0; i < gemCount; i++)
            {
                Color c = SevenRainbowGemColors[i];
                var node = new GameObject($"JewelStarSpirit_{i}").transform;
                node.SetParent(root.transform, false);
                gemNodes[i] = node;

                // Pure saturated 512px cut-crystal gemstone core (ZERO square backdrop, ZERO white wash!)
                var cMat = CreateVfxQuadMaterial(gemFacetTex, new Color(c.r * 1.15f, c.g * 1.15f, c.b * 1.15f, 0f), false, (int)RenderQueue.Transparent + 29);
                // Miniature 512px dual-hairline magic ring spinning tightly around each jewel
                var rMat = CreateVfxQuadMaterial(_crispRingTex, new Color(c.r * 1.55f, c.g * 1.55f, c.b * 1.55f, 0f), true, (int)RenderQueue.Transparent + 28);
                // Pure high-chroma 512px optical 4-point needle glint crossing the faceted jewel heart (no white dilution!)
                var sMat = CreateVfxQuadMaterial(_pinpointStarTex, new Color(c.r * 1.72f, c.g * 1.72f, c.b * 1.72f, 0f), true, (int)RenderQueue.Transparent + 30);
                ownedMats.Add(cMat);
                ownedMats.Add(rMat);
                ownedMats.Add(sMat);
                gemCoreMats[i] = cMat;
                gemRingMats[i] = rMat;
                gemStarMats[i] = sMat;

                gemRingTfs[i] = CreateQuadLayer(node, "CrispRuneHalo", rMat, new Vector3(0f, 0f, 0.01f), camFacing, Vector3.one * (0.34f * scl));
                CreateQuadLayer(node, "CutGemFacet", cMat, Vector3.zero, camFacing, Vector3.one * (0.27f * scl));
                CreateQuadLayer(node, "NeedleStarGlint", sMat, new Vector3(0f, 0f, -0.02f), camFacing, Vector3.one * (0.48f * scl));

                var tr = node.gameObject.AddComponent<TrailRenderer>();
                tr.time = 0.22f / spd;
                tr.minVertexDistance = 0.03f;
                tr.startWidth = 0.068f * scl;
                tr.endWidth = 0.006f;
                tr.alignment = LineAlignment.View;
                tr.shadowCastingMode = ShadowCastingMode.Off;
                tr.receiveShadows = false;
                var tMat = CreateTrailMaterial(new Color(c.r * 2.35f, c.g * 2.35f, c.b * 2.35f, 1f), 5.2f, 0.28f, 0.78f, (int)RenderQueue.Transparent + 27);
                ownedMats.Add(tMat);
                tr.sharedMaterial = tMat;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.35f), 0f), new GradientColorKey(c, 0.30f), new GradientColorKey(c * 0.72f, 1f) },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.66f, 0.38f), new GradientAlphaKey(0f, 1f) });
                tr.colorGradient = grad;
                gemTrails[i] = tr;
            }

            // LAYER 3: HEAVENLY SKY-TO-EARTH PRISM SPOTLIGHT COLUMN ("从天而降 PONG!!" Impact Pillar!)
            // Sleek golden-prismatic celestial judgment pillar plunging straight down from y=+10 sky -> crisp 2-frame PONG impact, ZERO foggy white-out!
            var slamCoreBeamMat = CreateVolumetricBeamMaterial(
                new Color(2.35f, 1.72f, 0.78f, 1f), new Color(3.4f, 3.0f, 2.1f, 1f),
                0.24f, 0.18f, -6.4f, (int)RenderQueue.Transparent + 31);
            slamCoreBeamMat.SetFloat("_FresnelPower", 1.85f);
            slamCoreBeamMat.SetFloat("_StrandDensity", 11.0f);
            ownedMats.Add(slamCoreBeamMat);
            var slamCoreBeamTf = CreateMeshLayer(root.transform, "HeavenlySlamSpotlightCore3D", _volBeamMesh, slamCoreBeamMat,
                floorLocal + new Vector3(0f, 9.5f * scl, -0.04f), Quaternion.identity, Vector3.zero);

            // Inner razor-sharp downward golden sky-lance core line that strikes the ground at 0.91s
            var slamLanceMat = CreateVfxQuadMaterial(_anamorphicFlareTex, new Color(3.6f, 3.0f, 1.75f, 0f), true, (int)RenderQueue.Transparent + 37);
            ownedMats.Add(slamLanceMat);
            var slamLanceTf = CreateQuadLayer(root.transform, "HeavenlySlamLanceCore", slamLanceMat,
                floorLocal + new Vector3(0f, 6.0f * scl, -0.15f), camFacing * Quaternion.Euler(0f, 0f, 90f), Vector3.zero);

            // Horizontal impact flare punching wide on the EXACT 0.91s "PONG!!" touchdown!
            var crossMatH = CreateVfxQuadMaterial(_anamorphicFlareTex, new Color(3.4f, 2.55f, 1.25f, 0f), true, (int)RenderQueue.Transparent + 38);
            var coreStarMat = CreateVfxQuadMaterial(_pinpointStarTex, new Color(3.4f, 2.95f, 1.95f, 0f), true, (int)RenderQueue.Transparent + 39);
            ownedMats.Add(crossMatH);
            ownedMats.Add(coreStarMat);
            var crossTfH = CreateQuadLayer(root.transform, "TouchdownHorizontalFlare", crossMatH, new Vector3(0f, 0.16f * scl, -0.20f), camFacing, Vector3.zero);
            var coreStarTf = CreateQuadLayer(root.transform, "TouchdownCoreStar", coreStarMat, new Vector3(0f, 0.18f * scl, -0.21f), camFacing, Vector3.zero);

            // LAYER 4A: Beat 2 HERO VISUAL ANCHOR (0.91s) — Style-Unified Japanese Cel-Magic 7-Color Starburst (gpt-image-2.6-sunburst)!
            Material prismStarMat = null;
            Transform prismStarTf = null;
            if (_prismStarCrossTex != null)
            {
                prismStarMat = CreateCrispArtMaterial(
                    _prismStarCrossTex,
                    new Color(1.36f, 1.36f, 1.36f, 0f),
                    new Color(2.65f, 2.15f, 1.15f, 1f),
                    1, true, 0.52f, 1.24f, (int)RenderQueue.Transparent + 34, CompareFunction.Always);
                prismStarMat.SetFloat("_EdgeWidth", 0.14f);
                prismStarMat.SetFloat("_ShimmerAmp", 0.24f);
                prismStarMat.SetFloat("_ShimmerSpeed", 4.0f);
                prismStarMat.SetFloat("_ParchmentBurn", 1.0f);
                ownedMats.Add(prismStarMat);
                prismStarTf = CreateQuadLayer(root.transform, "HeroAnchor_CelMagicPrismStarburst", prismStarMat,
                    new Vector3(0f, 0.26f * scl, -0.14f), camFacing, Vector3.zero);
            }

            // LAYER 4B: TRUE DIVINE CATHEDRAL HEAVENLY GOD-RAYS ("神照光下来的感觉" @ 0.42s -> 0.90s!)
            // 1. Radiant Heavenly Sky-Break Portal high above the Boss where divine light parts the Demon Hall ceiling!
            var skyBreakHaloMat = CreateVfxQuadMaterial(_bokehOrbTex, new Color(2.4f, 2.05f, 1.35f, 0f), true, (int)RenderQueue.Transparent + 24);
            var skyBreakCoreMat = CreateVfxQuadMaterial(_anamorphicFlareTex, new Color(3.6f, 3.2f, 2.15f, 0f), true, (int)RenderQueue.Transparent + 26);
            var floorPoolMat = CreateVfxQuadMaterial(_bokehOrbTex, new Color(2.2f, 1.85f, 1.15f, 0f), true, (int)RenderQueue.Transparent + 5, CompareFunction.LessEqual);
            ownedMats.Add(skyBreakHaloMat);
            ownedMats.Add(skyBreakCoreMat);
            ownedMats.Add(floorPoolMat);
            var skyBreakHaloTf = CreateQuadLayer(root.transform, "HeavenlySkyBreakHalo", skyBreakHaloMat,
                floorLocal + new Vector3(0f, 4.35f * scl, 0.14f), camFacing, Vector3.zero);
            var skyBreakCoreTf = CreateQuadLayer(root.transform, "HeavenlySkyBreakCore", skyBreakCoreMat,
                floorLocal + new Vector3(0f, 4.25f * scl, 0.12f), camFacing, Vector3.zero);
            var floorPoolTf = CreateQuadLayer(root.transform, "HeavenlyFloorBlessingPool", floorPoolMat,
                floorLocal + new Vector3(0f, 0.015f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            // 2. Grand Outer Heavenly Sunbeam Cone pouring straight down from the celestial apex onto the Boss & 7-star astrolabe!
            var grandConeMat = CreateVolumetricBeamMaterial(
                new Color(1.95f, 1.68f, 1.15f, 1f),
                new Color(3.15f, 2.95f, 2.35f, 1f),
                0.28f, 0.12f, -1.85f, (int)RenderQueue.Transparent + 24);
            grandConeMat.SetFloat("_FresnelPower", 2.65f);
            grandConeMat.SetFloat("_StrandDensity", 14.0f);
            grandConeMat.SetFloat("_GodRayBloom", 1.0f);
            ownedMats.Add(grandConeMat);
            var grandConeTf = CreateMeshLayer(root.transform, "CathedralGrandHeavenlyCone3D", _godRayConeMesh, grandConeMat,
                floorLocal + new Vector3(0f, -0.06f, 0.10f), Quaternion.identity, Vector3.zero);

            // 3. 7 Vivid Stained-Glass 7-Color Prismatic Cathedral God-Rays ALL converging dramatically upward to ONE radiant heavenly apex!
            //    Approved /|\ cathedral fan geometry — sleeker shafts + 100% pure 7-color rainbow jewel chroma (ZERO beige washout!)
            var beamTfs = new Transform[gemCount];
            var beamMats = new Material[gemCount];
            var beamBasePos = new Vector3[gemCount];
            var beamBaseScale = new Vector3[gemCount];
            float[] fanOffsetsX = { -2.62f, -1.75f, -0.88f, 0.00f, 0.88f, 1.75f, 2.62f };
            // Verified in Unity live render: -Z on left tilts +Y RIGHT (+X), +Z on right tilts +Y LEFT (-X) -> ALL 7 rays converge cleanly to ONE radiant heavenly portal at top-center directly above Boss (/|\ divine cathedral sunbeam fan!)
            float[] fanTiltsZ   = { -28.0f, -19.2f,  -9.8f, 0.0f,  9.8f,  19.2f,  28.0f };
            float[] fanDepthZ   = {  0.22f,   0.14f,  0.16f, 0.08f, 0.16f,  0.14f,  0.22f };
            for (int i = 0; i < gemCount; i++)
            {
                bool isCenter = (i == 3);
                Color c = SevenRainbowGemColors[i];
                // 100% pure saturated 7-color stained-glass rainbow hues (Ruby / Amber / Sun-Gold / Emerald / Aqua / Sapphire / Amethyst!)
                Color coreTint = Color.Lerp(c, Color.white, 0.22f);
                Vector3 pos = floorLocal + new Vector3(fanOffsetsX[i] * scl, -0.18f, fanDepthZ[i] * scl);
                beamBasePos[i] = pos;

                var bMat = CreateVolumetricBeamMaterial(
                    new Color(c.r * 2.55f, c.g * 2.55f, c.b * 2.55f, 1f),
                    new Color(coreTint.r * 2.45f, coreTint.g * 2.45f, coreTint.b * 2.45f, 1f),
                    0.0f, i / 7f, isCenter ? -2.4f : (-1.9f - (i % 3) * 0.25f),
                    (int)RenderQueue.Transparent + 25);
                bMat.SetFloat("_FresnelPower", 3.30f);
                bMat.SetFloat("_StrandDensity", 18.0f);
                bMat.SetFloat("_GodRayBloom", 1.0f);
                ownedMats.Add(bMat);
                beamMats[i] = bMat;
                beamBaseScale[i] = isCenter
                    ? new Vector3(0.40f * scl, 7.6f * scl, 0.40f * scl)
                    : new Vector3((0.34f + (i % 2) * 0.03f) * scl, 7.9f * scl, (0.34f + (i % 2) * 0.03f) * scl);
                beamTfs[i] = CreateMeshLayer(root.transform, $"CathedralGodRayCone3D_{i}", _godRayConeMesh, bMat,
                    pos, Quaternion.Euler(0f, 0f, fanTiltsZ[i]), Vector3.zero);
            }

            // Shared 7-color vivid rainbow gradient for all sacred particles & rising god-ray motes!
            var rainbowGrad = new Gradient();
            rainbowGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(SevenRainbowGemColors[0], 0.00f),
                    new GradientColorKey(SevenRainbowGemColors[1], 0.16f),
                    new GradientColorKey(SevenRainbowGemColors[2], 0.33f),
                    new GradientColorKey(SevenRainbowGemColors[3], 0.50f),
                    new GradientColorKey(SevenRainbowGemColors[4], 0.67f),
                    new GradientColorKey(SevenRainbowGemColors[5], 0.83f),
                    new GradientColorKey(SevenRainbowGemColors[6], 1.00f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            var randomRainbow = new ParticleSystem.MinMaxGradient(rainbowGrad) { mode = ParticleSystemGradientMode.RandomColor };

            // 4. 125 Crisp Rising 7-Color Prismatic Diamond Motes swimming gently UPWARD inside the 7-color cathedral god-rays!
            var godMotesPs = CreateConfiguredParticleSystem(root.transform, "PS_HeavenlyGodRayMotes",
                floorLocal + new Vector3(0f, 1.55f * scl, -0.06f), _pinpointStarParticleMat, out _);
            var gm = godMotesPs.main;
            gm.duration = totalDur; gm.loop = false;
            gm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f / spd, 1.15f / spd);
            gm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f * scl * spd, 1.35f * scl * spd);
            gm.startSize = new ParticleSystem.MinMaxCurve(0.055f * scl, 0.135f * scl);
            gm.gravityModifier = -0.24f * spd * spd; // Gently floating upward in the heavenly sunbeam!
            gm.startColor = randomRainbow;
            gm.simulationSpace = ParticleSystemSimulationSpace.World;
            var gmEm = godMotesPs.emission; gmEm.rateOverTime = 0f;
            gmEm.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.06f / spd, 38),
                new ParticleSystem.Burst(pillarsAt + 0.02f / spd, 65),
                new ParticleSystem.Burst(pillarsAt + 0.22f / spd, 60),
            });
            var gmSh = godMotesPs.shape; gmSh.shapeType = ParticleSystemShapeType.Box;
            gmSh.scale = new Vector3(4.2f * scl, 3.4f * scl, 1.2f * scl);
            var gmNoise = godMotesPs.noise; gmNoise.enabled = true; gmNoise.strength = 0.28f; gmNoise.frequency = 1.4f;
            var gmCol = godMotesPs.colorOverLifetime; gmCol.enabled = true;
            var moteFade = new Gradient();
            moteFade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.86f, 0.72f), new GradientAlphaKey(0f, 1f) });
            gmCol.color = moteFade;
            godMotesPs.Play();

            // LAYER 5: RAZOR-SHARP 512px Dual-Hairline Geometric Floor Shock Rings (ZERO blurry screen-distortion donut!)
            var groundWave1Mat = CreateVfxQuadMaterial(_crispRingTex, new Color(3.2f, 2.35f, 0.90f, 0f), true, (int)RenderQueue.Transparent + 22, CompareFunction.LessEqual);
            var groundWave2Mat = CreateVfxQuadMaterial(_crispRingTex, new Color(0.45f, 2.05f, 3.25f, 0f), true, (int)RenderQueue.Transparent + 23, CompareFunction.LessEqual);
            var groundWave3Mat = CreateVfxQuadMaterial(_crispRingTex, new Color(2.75f, 0.65f, 2.85f, 0f), true, (int)RenderQueue.Transparent + 24, CompareFunction.LessEqual);
            ownedMats.Add(groundWave1Mat);
            ownedMats.Add(groundWave2Mat);
            ownedMats.Add(groundWave3Mat);
            var groundWave1Tf = CreateQuadLayer(root.transform, "FloorPrismShockRingGold", groundWave1Mat,
                floorLocal + new Vector3(0f, 0.010f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);
            var groundWave2Tf = CreateQuadLayer(root.transform, "FloorPrismShockRingAqua", groundWave2Mat,
                floorLocal + new Vector3(0f, 0.014f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);
            var groundWave3Tf = CreateQuadLayer(root.transform, "FloorPrismShockRingViolet", groundWave3Mat,
                floorLocal + new Vector3(0f, 0.018f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            // LAYER 6: High-Impact Prismatic Particle Symphony (145 radial blast rays + 65 ground-rebound sparks + 210 diamond stardust!)

            var streakFade = new Gradient();
            streakFade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.84f, 0.52f), new GradientAlphaKey(0f, 1f) });

            // 6A: 145 High-Velocity Radial Prismatic Light Blast Rays on exact "PONG!!" touchdown!
            var streakPs = CreateConfiguredParticleSystem(root.transform, "PS_PrismRadiantStreaks", new Vector3(0f, 0.20f * scl, -0.16f), _sparkStreakParticleMat, out var stPsr);
            stPsr.renderMode = ParticleSystemRenderMode.Stretch;
            stPsr.lengthScale = 6.2f;
            stPsr.velocityScale = 0.095f;
            var stm = streakPs.main;
            stm.duration = totalDur; stm.loop = false;
            stm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f / spd, 0.58f / spd);
            stm.startSpeed = new ParticleSystem.MinMaxCurve(7.2f * scl * spd, 15.5f * scl * spd);
            stm.startSize = new ParticleSystem.MinMaxCurve(0.036f * scl, 0.078f * scl);
            stm.startColor = randomRainbow;
            stm.simulationSpace = ParticleSystemSimulationSpace.World;
            var stEm = streakPs.emission; stEm.rateOverTime = 0f;
            stEm.SetBursts(new[] { new ParticleSystem.Burst(slamAt, 145) });
            var stSh = streakPs.shape; stSh.shapeType = ParticleSystemShapeType.Sphere; stSh.radius = 0.14f * scl;
            var stLim = streakPs.limitVelocityOverLifetime; stLim.enabled = true; stLim.dampen = 0.14f;
            var stCol = streakPs.colorOverLifetime; stCol.enabled = true; stCol.color = streakFade;
            streakPs.Play();

            // 6B: 65 Ground-Rebound Impact Sparks bouncing UPWARD off the temple floor from the sky-slam!
            var reboundPs = CreateConfiguredParticleSystem(root.transform, "PS_PrismGroundBounceSparks", floorLocal + new Vector3(0f, 0.06f, -0.12f), _sparkStreakParticleMat, out var rbPsr);
            rbPsr.renderMode = ParticleSystemRenderMode.Stretch;
            rbPsr.lengthScale = 4.0f;
            rbPsr.velocityScale = 0.08f;
            var rbm = reboundPs.main;
            rbm.duration = totalDur; rbm.loop = false;
            rbm.startLifetime = new ParticleSystem.MinMaxCurve(0.42f / spd, 0.85f / spd);
            rbm.startSpeed = new ParticleSystem.MinMaxCurve(4.2f * scl * spd, 10.2f * scl * spd);
            rbm.startSize = new ParticleSystem.MinMaxCurve(0.042f * scl, 0.092f * scl);
            rbm.gravityModifier = 1.25f * spd * spd;
            rbm.startColor = randomRainbow;
            rbm.simulationSpace = ParticleSystemSimulationSpace.World;
            var rbEm = reboundPs.emission; rbEm.rateOverTime = 0f;
            rbEm.SetBursts(new[] { new ParticleSystem.Burst(slamAt, 65) });
            var rbSh = reboundPs.shape; rbSh.shapeType = ParticleSystemShapeType.Hemisphere; rbSh.radius = 0.55f * scl;
            var rbCol = reboundPs.colorOverLifetime; rbCol.enabled = true; rbCol.color = streakFade;
            reboundPs.Play();

            // 6C: 210 Razor-Crisp Twinkling Diamond 4-Point Stardust Rain
            var dustPs = CreateConfiguredParticleSystem(root.transform, "PS_HD2D_DiamondStardustRain", new Vector3(0f, 1.35f * scl, -0.15f), _pinpointStarParticleMat, out _);
            var dm = dustPs.main;
            dm.duration = totalDur; dm.loop = false;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.68f / spd, 1.32f / spd);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(0.55f * scl * spd, 3.2f * scl * spd);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.068f * scl, 0.175f * scl);
            dm.gravityModifier = 0.22f * spd * spd;
            dm.startColor = randomRainbow;
            dm.simulationSpace = ParticleSystemSimulationSpace.World;
            var dEm = dustPs.emission; dEm.rateOverTime = 0f;
            dEm.SetBursts(new[]
            {
                new ParticleSystem.Burst(slamAt + 0.01f / spd, 145),
                new ParticleSystem.Burst(slamAt + 0.22f / spd, 65),
            });
            var dSh = dustPs.shape; dSh.shapeType = ParticleSystemShapeType.Box; dSh.scale = new Vector3(4.8f * scl, 2.8f * scl, 0.65f * scl);
            var dCol = dustPs.colorOverLifetime; dCol.enabled = true;
            var dustFade = new Gradient();
            dustFade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.10f), new GradientAlphaKey(0.78f, 0.64f), new GradientAlphaKey(0f, 1f) });
            dCol.color = dustFade;
            dustPs.Play();

            // 6D: EPIC BURNING-PARCHMENT ASH FLAKES (180 glowing curling ember shards rising from the burning starburst!)
            Material ashMat = _crystalEmberParticleMat != null ? _crystalEmberParticleMat : _pinpointStarParticleMat;
            var ashPs = CreateConfiguredParticleSystem(root.transform, "PS_ParchmentBurnAshFlakes",
                new Vector3(0f, 0.35f * scl, -0.18f), ashMat, out _);
            var am = ashPs.main;
            am.duration = totalDur; am.loop = false;
            am.startLifetime = new ParticleSystem.MinMaxCurve(0.62f / spd, 1.28f / spd);
            am.startSpeed = new ParticleSystem.MinMaxCurve(0.35f * scl * spd, 1.85f * scl * spd);
            am.startSize = new ParticleSystem.MinMaxCurve(0.046f * scl, 0.125f * scl);
            am.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            am.gravityModifier = -0.34f * spd * spd; // Thermal updraft carrying burning parchment embers skyward!
            am.startColor = new ParticleSystem.MinMaxGradient(
                new Color(4.8f, 3.05f, 0.80f, 0.98f), new Color(4.4f, 1.15f, 0.36f, 0.94f));
            am.simulationSpace = ParticleSystemSimulationSpace.World;
            var aEm = ashPs.emission; aEm.rateOverTime = 0f;
            aEm.SetBursts(new[]
            {
                new ParticleSystem.Burst(slamAt + 0.32f / spd, 52),
                new ParticleSystem.Burst(slamAt + 0.56f / spd, 56),
                new ParticleSystem.Burst(slamAt + 0.80f / spd, 54),
                new ParticleSystem.Burst(slamAt + 1.06f / spd, 44),
                new ParticleSystem.Burst(slamAt + 1.32f / spd, 32),
            });
            var aSh = ashPs.shape; aSh.shapeType = ParticleSystemShapeType.Sphere; aSh.radius = 1.65f * scl;
            var aRot = ashPs.rotationOverLifetime; aRot.enabled = true; aRot.z = new ParticleSystem.MinMaxCurve(-3.8f, 3.8f);
            var aNoise = ashPs.noise; aNoise.enabled = true; aNoise.strength = 0.92f; aNoise.frequency = 1.6f; aNoise.scrollSpeed = 0.85f;
            var aSz = ashPs.sizeOverLifetime; aSz.enabled = true;
            aSz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.30f), new Keyframe(0.14f, 1.05f), new Keyframe(0.68f, 0.75f), new Keyframe(1f, 0.08f)));
            var aCol = ashPs.colorOverLifetime; aCol.enabled = true;
            var ashGrad = new Gradient();
            ashGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.72f), 0.00f), // White-gold burning coal
                    new GradientColorKey(new Color(1.00f, 0.56f, 0.14f), 0.32f), // Molten amber flame
                    new GradientColorKey(new Color(0.92f, 0.24f, 0.38f), 0.68f), // Glowing crimson-rose ash
                    new GradientColorKey(new Color(0.45f, 0.18f, 0.62f), 1.00f), // Cooling violet stardust
                },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.86f, 0.58f), new GradientAlphaKey(0f, 1f) });
            aCol.color = ashGrad;
            ashPs.Play();

            // 6E: ASTROLABE BURNING EMBER CURTAIN (160 glittering gold & 7-color micro-sparks peeling UPWARD off the dissolving 7-gem floor seal!)
            var sealBurnPs = CreateConfiguredParticleSystem(root.transform, "PS_AstrolabeBurnEmberDust",
                floorLocal + new Vector3(0f, 0.06f, 0f), _pinpointStarParticleMat, out _);
            var sbm = sealBurnPs.main;
            sbm.duration = totalDur; sbm.loop = false;
            sbm.startLifetime = new ParticleSystem.MinMaxCurve(0.68f / spd, 1.38f / spd);
            sbm.startSpeed = new ParticleSystem.MinMaxCurve(0.22f * scl * spd, 0.95f * scl * spd);
            sbm.startSize = new ParticleSystem.MinMaxCurve(0.048f * scl, 0.132f * scl);
            sbm.gravityModifier = -0.28f * spd * spd; // Rising curtain of luminous golden ash from the magic circle!
            sbm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(4.2f, 2.95f, 1.05f, 0.98f), new Color(3.2f, 1.95f, 3.8f, 0.94f));
            sbm.simulationSpace = ParticleSystemSimulationSpace.World;
            var sbEm = sealBurnPs.emission; sbEm.rateOverTime = 0f;
            sbEm.SetBursts(new[]
            {
                new ParticleSystem.Burst(slamAt + 0.50f / spd, 52),
                new ParticleSystem.Burst(slamAt + 0.80f / spd, 56),
                new ParticleSystem.Burst(slamAt + 1.12f / spd, 52),
                new ParticleSystem.Burst(slamAt + 1.44f / spd, 42),
            });
            var sbSh = sealBurnPs.shape; sbSh.shapeType = ParticleSystemShapeType.Circle;
            sbSh.radius = 2.25f * scl;
            sbSh.rotation = new Vector3(-90f, 0f, 0f);
            var sbNoise = sealBurnPs.noise; sbNoise.enabled = true; sbNoise.strength = 0.55f; sbNoise.frequency = 1.4f;
            var sbCol = sealBurnPs.colorOverLifetime; sbCol.enabled = true; sbCol.color = ashGrad;
            sealBurnPs.Play();

            bool slamTriggered = false;
            float elapsed = 0f;

            while (elapsed < totalDur)
            {
                elapsed += Time.deltaTime;
                float preU = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, descentAt));
                float postSlamU = Mathf.Clamp01((elapsed - slamAt) / Mathf.Max(0.01f, totalDur - slamAt));

                // 1. 7 Pure Jewel Star-Spirits spiral tightly inward -> explode outward on touchdown!
                for (int i = 0; i < gemCount; i++)
                {
                    Color c = SevenRainbowGemColors[i];
                    float baseAng = (i / (float)gemCount) * Mathf.PI * 2f;
                    float rad, yOff, orbScale, orbAlpha;
                    if (elapsed < descentAt)
                    {
                        float spiral = baseAng + preU * preU * Mathf.PI * 3.2f;
                        rad = Mathf.Lerp(2.35f, 0.04f, Mathf.Pow(preU, 1.45f)) * scl;
                        yOff = Mathf.Lerp(0.88f * Mathf.Sin(baseAng * 2f + preU * 4f) + 0.45f, 0.20f, preU * preU) * scl;
                        orbScale = Mathf.Lerp(0.75f, 1.15f, Mathf.Sin(preU * Mathf.PI));
                        orbAlpha = Mathf.Clamp01(preU / 0.12f);
                        gemNodes[i].localPosition = new Vector3(Mathf.Cos(spiral) * rad, yOff, Mathf.Sin(spiral) * rad * 0.26f - 0.10f);
                    }
                    else if (elapsed < slamAt)
                    {
                        gemNodes[i].localPosition = new Vector3(0f, 0.20f * scl, -0.16f);
                        orbScale = 0.22f;
                        orbAlpha = 0.35f;
                    }
                    else
                    {
                        float burst = 1f - Mathf.Pow(1f - Mathf.Clamp01(postSlamU / 0.52f), 2.8f);
                        float outAng = baseAng + 0.45f + postSlamU * 0.72f;
                        rad = burst * 4.85f * scl;
                        yOff = (0.20f + Mathf.Sin(outAng * 1.5f) * 0.72f + burst * 1.35f) * scl;
                        orbScale = Mathf.Lerp(1.05f, 0f, Mathf.Clamp01(postSlamU / 0.54f));
                        orbAlpha = Mathf.Lerp(0.98f, 0f, Mathf.Clamp01(postSlamU / 0.52f));
                        gemNodes[i].localPosition = new Vector3(Mathf.Cos(outAng) * rad, yOff, Mathf.Sin(outAng) * rad * 0.22f - 0.12f);
                        if (postSlamU > 0.45f) gemTrails[i].emitting = false;
                    }
                    gemNodes[i].localScale = Vector3.one * orbScale;
                    gemRingTfs[i].localRotation = camFacing * Quaternion.Euler(0f, 0f, elapsed * (i % 2 == 0 ? 150f : -150f) + i * 52f);
                    gemCoreMats[i].SetColor("_BaseColor", new Color(c.r * 1.15f, c.g * 1.15f, c.b * 1.15f, orbAlpha));
                    gemRingMats[i].SetColor("_BaseColor", new Color(c.r * 1.55f, c.g * 1.55f, c.b * 1.55f, orbAlpha * 0.45f));
                    gemStarMats[i].SetColor("_BaseColor", new Color(c.r * 1.72f, c.g * 1.72f, c.b * 1.72f, orbAlpha));
                }

                // 2. Crisp Inlaid 7-Gem Celestial Astrolabe Ground Seal (surges on touchdown -> epic burning-parchment dissolve!)
                float sealIn = Mathf.Clamp01(elapsed / (0.28f / spd));
                float sealDissolveStart = totalDur - 1.15f / spd;
                float sealDissolveU = Mathf.Clamp01((elapsed - sealDissolveStart) / (1.10f / spd));
                float sealOut = Mathf.Pow(1f - Mathf.Clamp01((elapsed - (totalDur - 0.24f / spd)) / (0.24f / spd)), 1.35f);
                float sealSlamPulse = elapsed >= slamAt ? (1.0f + 0.55f * Mathf.Exp(-postSlamU * 9.0f)) : 1.0f;
                float sealBase = sealIn * sealOut * (elapsed >= slamAt ? 1.35f : 1.05f) * sealSlamPulse;
                floorSealTf.localRotation = Quaternion.Euler(90f, elapsed * (elapsed >= slamAt ? 24f : 16f), 0f);
                floorSealTf.localScale = Vector3.one * (Mathf.Lerp(2.35f, 4.55f, 1f - Mathf.Pow(1f - sealIn, 3f)) * (elapsed >= slamAt ? 1f + 0.08f * Mathf.Exp(-postSlamU * 10f) : 1f) * scl);
                if (useTexSeal)
                {
                    floorSealMat.SetFloat("_Reveal", Mathf.Lerp(0.10f, 1.25f, sealIn));
                    floorSealMat.SetFloat("_Dissolve", sealDissolveU * 1.14f);
                    floorSealMat.SetFloat("_EdgeWidth", 0.16f);
                    floorSealMat.SetColor("_BaseColor", new Color(1.28f * sealSlamPulse, 1.18f * sealSlamPulse, 0.96f * sealSlamPulse, Mathf.Clamp01(sealBase)));
                }
                else
                {
                    floorSealMat.SetFloat("_Intensity", sealBase * 1.25f * (1f - sealDissolveU));
                }
                floorWarmMat.SetColor("_BaseColor", new Color(1.00f, 0.80f, 0.36f, sealIn * (1f - sealDissolveU * 0.85f) * sealOut * (elapsed >= slamAt ? 0.52f : 0.24f)));

                // 3A. BEAT 2 (0.44s -> 0.88s): HEAVENS PART -> DIVINE CATHEDRAL GOD-RAYS POUR GRACEFULLY DOWN ONTO THE BOSS & ASTROLABE!
                if (elapsed >= pillarsAt)
                {
                    float pillarsAge = elapsed - pillarsAt;
                    float totalPillarsLife = Mathf.Max(0.1f, totalDur - pillarsAt);
                    float heavenOpen = Mathf.Clamp01(pillarsAge / (0.16f / spd));
                    float heavenEase = 1f - Mathf.Pow(1f - heavenOpen, 2.4f);
                    float postDim = elapsed >= slamAt ? Mathf.Lerp(1.0f, 0.34f, Mathf.Clamp01(postSlamU / 0.16f)) : 1.0f;
                    float heavenOut = Mathf.Pow(1f - Mathf.Clamp01((pillarsAge - totalPillarsLife * 0.58f) / (totalPillarsLife * 0.42f)), 1.55f);

                    // Radiant celestial sky-break aperture high above + subtle floor blessing pool (kept clean so 7 rainbow hues pop!)
                    float haloPulse = 0.94f + 0.06f * Mathf.Sin(elapsed * 11f);
                    skyBreakHaloTf.localScale = new Vector3((4.6f + heavenEase * 2.0f) * scl * haloPulse, (1.75f + heavenEase * 0.70f) * scl, 1f);
                    skyBreakCoreTf.localScale = new Vector3((3.2f + heavenEase * 1.6f) * scl, (0.48f + heavenEase * 0.22f) * scl, 1f);
                    skyBreakHaloMat.SetColor("_BaseColor", new Color(2.2f, 2.05f, 1.75f, heavenEase * heavenOut * postDim * 0.42f));
                    skyBreakCoreMat.SetColor("_BaseColor", new Color(3.2f, 3.05f, 2.75f, heavenEase * heavenOut * postDim * 0.58f));

                    floorPoolTf.localScale = Vector3.one * ((2.6f + heavenEase * 2.8f) * scl);
                    floorPoolMat.SetColor("_BaseColor", new Color(2.0f, 1.85f, 1.45f, heavenEase * heavenOut * postDim * 0.22f));

                    // Ultra-airy faint cathedral haze cone ONLY (0.06f) so all 7 stained-glass rainbow rays stay 100% vivid & chromatic!
                    float coneReach = Mathf.Lerp(0.15f, 1.0f, heavenEase);
                    float coneTopShift = (1f - coneReach) * 7.8f * scl;
                    grandConeTf.localPosition = floorLocal + new Vector3(0f, -0.18f + coneTopShift, 0.10f);
                    grandConeTf.localScale = new Vector3(2.35f * scl * (0.85f + 0.15f * heavenEase), 7.8f * scl * coneReach, 2.35f * scl * (0.85f + 0.15f * heavenEase));
                    grandConeTf.Rotate(0f, 7f * Time.deltaTime, 0f);
                    grandConeMat.SetFloat("_Intensity", heavenEase * heavenOut * postDim * 0.06f);

                    // 7 Vivid stained-glass 7-color prismatic god-rays fanning down from the SAME celestial apex!
                    for (int i = 0; i < gemCount; i++)
                    {
                        float distFromCenter = Mathf.Abs(i - 3); // Center divine ray opens first, rainbow wing-rays fan gracefully outward!
                        float delay = distFromCenter * (0.034f / spd);
                        float pAge = pillarsAge - delay;
                        if (pAge <= 0f)
                        {
                            beamTfs[i].localScale = Vector3.zero;
                            continue;
                        }
                        float rayIn = Mathf.Clamp01(pAge / (0.14f / spd));
                        float rayEase = 1f - Mathf.Pow(1f - rayIn, 2.2f);
                        float yTopSlide = (1f - rayEase) * 7.8f * scl;
                        float shimmer = 0.92f + 0.08f * Mathf.Sin(elapsed * (6.5f + i) + i * 1.3f);

                        beamTfs[i].localPosition = beamBasePos[i] + (beamTfs[i].localRotation * new Vector3(0f, yTopSlide, 0f));
                        beamTfs[i].localScale = new Vector3(beamBaseScale[i].x * (0.78f + 0.22f * rayEase), beamBaseScale[i].y * rayEase, beamBaseScale[i].z * (0.78f + 0.22f * rayEase));
                        beamTfs[i].Rotate(0f, (i % 2 == 0 ? 9f : -9f) * Time.deltaTime, 0f);
                        float peakInt = i == 3 ? 0.46f : 0.50f;
                        beamMats[i].SetFloat("_Intensity", rayEase * heavenOut * postDim * peakInt * shimmer);
                    }
                }

                // 3B. BEAT 3A (0.84s -> 0.91s): CENTRAL JUDGMENT COLUMN SLAMS STRAIGHT DOWN INTO THE MAGIC CIRCLE CENTER!
                if (elapsed >= descentAt && elapsed < slamAt)
                {
                    float dU = Mathf.Clamp01((elapsed - descentAt) / Mathf.Max(0.01f, slamAt - descentAt));
                    float fallEase = dU * dU; // Accelerating sky dive!
                    float curY = Mathf.Lerp(9.2f * scl, 0f, fallEase);
                    slamCoreBeamTf.localPosition = floorLocal + new Vector3(0f, curY, -0.04f);
                    slamCoreBeamTf.localScale = new Vector3(Mathf.Lerp(0.32f, 0.72f, dU) * scl, 10.5f * scl, Mathf.Lerp(0.32f, 0.72f, dU) * scl);
                    slamCoreBeamMat.SetFloat("_Intensity", Mathf.Lerp(0.32f, 0.78f, dU));

                    slamLanceTf.localPosition = floorLocal + new Vector3(0f, curY + 4.8f * scl, -0.15f);
                    slamLanceTf.localScale = new Vector3(11.0f * scl, Mathf.Lerp(0.30f, 0.68f, dU) * scl, 1f);
                    slamLanceMat.SetColor("_BaseColor", new Color(3.6f, 3.0f, 1.75f, Mathf.Lerp(0.50f, 0.95f, dU)));
                }

                // 4. BEAT 3B (0.91s EXACT): "PONG!!" CENTER MAGIC-CIRCLE DETONATION + RAZOR-SHARP CEL STARBURST & DUAL-HAIRLINE RINGS!
                if (elapsed >= slamAt)
                {
                    if (!slamTriggered)
                    {
                        slamTriggered = true;
                        if (stage != null)
                        {
                            stage.TriggerCameraShake(0.24f, 0.34f / spd);
                            stage.PulseVfxRimAround(centerWorldPos, new Color(1.00f, 0.90f, 0.52f, 1f), 8.2f * scl, 1.15f / spd, 2.45f);
                            stage.PulseSkyFlash(new Color(1.00f, 0.96f, 0.86f, 1f), 0.65f, 0.08f / spd);
                            stage.PulseCinematicPostFx(0.22f, 0.03f, 0.14f, 0.12f, 0.36f / spd);
                        }
                    }

                    // 4A: Primary Heavenly Slam Column snaps cleanly for 2 impact frames ("PONG!!") then vanishes fast so starburst is 100% crisp!
                    float colPunch = Mathf.Exp(-postSlamU * 20.0f);
                    float colOut = Mathf.Pow(1f - Mathf.Clamp01((postSlamU - 0.02f) / 0.24f), 1.85f);
                    float colWidth = (0.48f + colPunch * 0.82f) * scl;
                    slamCoreBeamTf.localPosition = floorLocal + new Vector3(0f, -0.06f, -0.04f);
                    slamCoreBeamTf.localScale = new Vector3(colWidth, 10.5f * scl, colWidth);
                    slamCoreBeamMat.SetFloat("_Intensity", (0.14f + 0.62f * colPunch) * colOut);

                    float lanceFade = Mathf.Exp(-postSlamU * 24.0f);
                    slamLanceTf.localPosition = floorLocal + new Vector3(0f, 4.8f * scl, -0.15f);
                    slamLanceTf.localScale = new Vector3(11.0f * scl, (0.20f + lanceFade * 0.85f) * scl, 1f);
                    slamLanceMat.SetColor("_BaseColor", new Color(3.6f, 3.0f, 1.75f, lanceFade * 0.90f));

                    // Touchdown crisp horizontal shock-line + pinpoint star ("PONG!!" — clears fast in 0.12s, ZERO white fog!)
                    float cU = Mathf.Clamp01(postSlamU / 0.13f);
                    float cGrow = 1f - Mathf.Pow(1f - Mathf.Clamp01(cU / 0.18f), 3f);
                    float cFade = Mathf.Pow(1f - Mathf.Clamp01((cU - 0.05f) / 0.95f), 2.2f);
                    crossTfH.localScale = new Vector3((1.6f + cGrow * 10.2f) * scl, (0.30f * (1f - cU * 0.72f)) * scl, 1f);
                    coreStarTf.localScale = Vector3.one * ((0.40f + cGrow * 0.95f) * (1f - cU * 0.55f) * scl);
                    crossMatH.SetColor("_BaseColor", new Color(3.2f, 2.45f, 1.25f, cFade * 0.88f));
                    coreStarMat.SetColor("_BaseColor", new Color(3.2f, 2.75f, 1.85f, cFade * 0.88f));

                    // 4B: Hero Style-Unified Japanese Cel-Magic 7-Color Starburst explodes RAZOR-CRISP then dissolves gracefully so the erosion process is clearly visible!
                    if (prismStarMat != null && prismStarTf != null)
                    {
                        float pIn = Mathf.Clamp01(postSlamU / 0.07f);
                        float pGrow = 1f - Mathf.Pow(1f - pIn, 3.6f);
                        // Visible, leisurely glowing-edge dissolve over 0.22->0.95 (~1.3s) while alpha stays legible until the very tail!
                        float pDis = Mathf.Clamp01((postSlamU - 0.22f) / 0.72f);
                        float pAlpha = Mathf.Clamp01(postSlamU / 0.02f) * Mathf.Pow(1f - Mathf.Clamp01((postSlamU - 0.72f) / 0.26f), 1.35f);
                        prismStarTf.localScale = Vector3.one * ((0.65f + pGrow * 4.15f + postSlamU * 0.48f) * scl);
                        prismStarTf.localRotation = camFacing * Quaternion.Euler(0f, 0f, postSlamU * 9f);
                        prismStarMat.SetFloat("_Reveal", Mathf.Lerp(0.28f, 1.25f, pGrow));
                        prismStarMat.SetFloat("_EdgeWidth", 0.14f);
                        prismStarMat.SetFloat("_Dissolve", pDis * 1.18f);
                        prismStarMat.SetColor("_BaseColor", new Color(1.42f, 1.42f, 1.42f, pAlpha * 0.98f));
                    }

                    // 4C: 3 Razor-Sharp 512px Dual-Hairline Geometric Floor Shock Rings expanding crisply across the temple floor!
                    float r1U = Mathf.Clamp01(postSlamU / 0.36f);
                    float r1E = 1f - Mathf.Pow(1f - r1U, 2.8f);
                    groundWave1Tf.localScale = Vector3.one * ((0.75f + r1E * 6.4f) * scl);
                    groundWave1Tf.localRotation = Quaternion.Euler(90f, postSlamU * 35f, 0f);
                    groundWave1Mat.SetColor("_BaseColor", new Color(3.4f, 2.45f, 0.92f, Mathf.Pow(1f - r1U, 1.35f) * 0.96f));

                    float r2U = Mathf.Clamp01((postSlamU - 0.045f) / 0.40f);
                    float r2E = 1f - Mathf.Pow(1f - r2U, 2.6f);
                    groundWave2Tf.localScale = postSlamU > 0.045f ? Vector3.one * ((0.65f + r2E * 6.0f) * scl) : Vector3.zero;
                    groundWave2Tf.localRotation = Quaternion.Euler(90f, -postSlamU * 28f, 0f);
                    groundWave2Mat.SetColor("_BaseColor", new Color(0.42f, 2.15f, 3.45f, postSlamU > 0.045f ? Mathf.Pow(1f - r2U, 1.35f) * 0.92f : 0f));

                    float r3U = Mathf.Clamp01((postSlamU - 0.095f) / 0.44f);
                    float r3E = 1f - Mathf.Pow(1f - r3U, 2.4f);
                    groundWave3Tf.localScale = postSlamU > 0.095f ? Vector3.one * ((0.55f + r3E * 5.6f) * scl) : Vector3.zero;
                    groundWave3Tf.localRotation = Quaternion.Euler(90f, postSlamU * 22f, 0f);
                    groundWave3Mat.SetColor("_BaseColor", new Color(2.85f, 0.68f, 3.05f, postSlamU > 0.095f ? Mathf.Pow(1f - r3U, 1.35f) * 0.84f : 0f));
                }

                // 5. LIVE DUAL-SLOT STAGE LIGHTING (_BattleVfxLight0/1) — explosive heavenly flash on touchdown!
                if (stage != null)
                {
                    if (elapsed < slamAt)
                    {
                        Color orbitCol = Color.HSVToRGB((elapsed * 0.65f) % 1f, 0.92f, 1f);
                        Vector3 orbPos = gemNodes[0].position + new Vector3(0f, 0.3f, -0.5f);
                        stage.SetDynamicVfxLight(0, centerWorldPos + new Vector3(0f, 1.2f, -0.8f), new Color(1.00f, 0.84f, 0.42f), Mathf.Lerp(7f, 24f, preU * preU), 14.5f * scl, 0.16f);
                        stage.SetDynamicVfxLight(1, orbPos, orbitCol, Mathf.Lerp(5f, 16f, preU), 12.0f * scl, 0.16f);
                    }
                    else
                    {
                        Color sweepCol = Color.HSVToRGB((elapsed * 0.78f + 0.52f) % 1f, 0.92f, 1f);
                        float slamSpike = 1f + 0.65f * Mathf.Exp(-postSlamU * 11f);
                        float coreDecay = Mathf.Pow(1f - postSlamU, 1.32f);
                        stage.SetDynamicVfxLight(0, centerWorldPos + new Vector3(0f, 1.25f, -0.9f),
                            Color.Lerp(new Color(1.00f, 0.90f, 0.54f), new Color(0.32f, 0.86f, 1.00f), postSlamU * 0.72f),
                            28.0f * coreDecay * slamSpike, 18.5f * scl, 0.16f);
                        stage.SetDynamicVfxLight(1, centerWorldPos + new Vector3(Mathf.Cos(elapsed * 4.5f) * 2.2f, 0.65f, -0.75f),
                            sweepCol, 21.0f * coreDecay, 15.5f * scl, 0.16f);
                    }
                }

                yield return null;
            }

            if (stage != null)
            {
                stage.ClearDynamicVfxLight(0);
                stage.ClearDynamicVfxLight(1);
            }
            for (int i = 0; i < ownedMats.Count; i++) if (ownedMats[i] != null) Destroy(ownedMats[i]);
            if (root != null) Destroy(root);
        }

        // =========================================================================
        // 05. 丽莎 · 死亡召唤 (dark) — 2.34s, HitTime = 0.90s
        //     Towering Crisp Grim Reaper + Twin 3D Blood-Crimson Scythe Arcs + Full-Res Spatial Rift
        //     -> Coiled Vacuum Pinch (1.72s) -> MASSIVE DIMENSIONAL SHATTER DETONATION ("爆开!!" @ 1.82s)!
        // =========================================================================
        private IEnumerator PlayDarkSingularityUltimate3DRoutine(
            Vector3 footWorldPos, Vector3 centerWorldPos, float scaleMultiplier, float speedScale, float targetWorldHeight)
        {
            EnsureUltimate3DResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier * ComputeTargetFitMultiplier(targetWorldHeight, 1.25f, 0.30f, 0.90f, 1.32f), 0.80f, 1.50f);
            float totalDur = 2.34f / spd;
            float slash1At = 0.88f / spd;
            float slash2At = 1.02f / spd;
            float pinchAt = 1.72f / spd;
            float shatterAt = 1.82f / spd; // Exact dimensional SHATTER DETONATION ("爆开!!")

            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            if (stage != null) stage.RequestVfxArenaDim(0.76f, totalDur * 0.86f);

            var root = new GameObject("BattleVFX_Flagship_DeathSummon3D");
            root.transform.SetParent(transform, false);
            root.transform.position = centerWorldPos;

            var ownedMats = new List<Material>(30);
            Vector3 floorLocal = new Vector3(0f, (footWorldPos.y - centerWorldPos.y) + 0.032f, 0f);
            Quaternion camFacing = GetCameraFacingRotation(centerWorldPos);

            // LAYER 1: Razor-Crisp Procedural Abyssal Eclipse Pentagram Floor Seal (Style = 1)
            var floorSealMat = CreateFloorSealMaterial(
                1, new Color(1.45f, 0.14f, 2.25f, 1f), new Color(3.4f, 0.18f, 0.42f, 1f),
                -0.46f, 0f, (int)RenderQueue.Transparent + 4);
            ownedMats.Add(floorSealMat);
            var floorSealTf = CreateQuadLayer(root.transform, "Floor_AbyssPentagramSeal", floorSealMat,
                floorLocal, Quaternion.Euler(90f, 0f, 0f), Vector3.one * (4.35f * scl));

            // LAYER 2: Towering Crisp Hand-Crafted Grim Reaper Silhouette (dynamic dark-flame erosion!)
            Material reaperShadowMat = null, reaperGlowMat = null;
            Transform reaperTf = null;
            if (_reaperShadowTex != null)
            {
                reaperShadowMat = CreateCrispArtMaterial(
                    _reaperShadowTex, new Color(1.05f, 0.96f, 1.08f, 0f), new Color(2.8f, 0.14f, 0.42f, 1f),
                    0, false, 0.72f, 1.18f, (int)RenderQueue.Transparent + 26, CompareFunction.Always);
                reaperShadowMat.SetFloat("_ShimmerAmp", 0.16f);
                reaperShadowMat.SetFloat("_ShimmerSpeed", 2.8f);
                ownedMats.Add(reaperShadowMat);
                reaperTf = CreateQuadLayer(root.transform, "HeroAnchor_CrispGrimReaper", reaperShadowMat,
                    floorLocal + new Vector3(0.05f * scl, 1.62f * scl, 0.24f), camFacing, Vector3.one * (4.05f * scl));

                if (_reaperGlowTex != null)
                {
                    reaperGlowMat = CreateCrispArtMaterial(
                        _reaperGlowTex, new Color(2.4f, 0.40f, 0.62f, 0f), new Color(3.2f, 0.18f, 0.45f, 1f),
                        0, true, 0.65f, 1.24f, (int)RenderQueue.Transparent + 27, CompareFunction.Always);
                    reaperGlowMat.SetFloat("_ShimmerAmp", 0.28f);
                    reaperGlowMat.SetFloat("_ShimmerSpeed", 4.5f);
                    ownedMats.Add(reaperGlowMat);
                    CreateQuadLayer(reaperTf, "ReaperCrimsonVeins", reaperGlowMat, new Vector3(0f, 0f, -0.02f), Quaternion.identity, Vector3.one);
                }
            }

            // Rising crimson/violet abyssal soul wisps during summon
            var wispPs = CreateConfiguredParticleSystem(root.transform, "PS_AbyssRiseWisps", floorLocal + new Vector3(0f, 0.12f, 0.05f), _sparkStreakParticleMat, out var wPsr);
            wPsr.renderMode = ParticleSystemRenderMode.Stretch;
            wPsr.lengthScale = 3.2f;
            var wm = wispPs.main;
            wm.duration = slash1At; wm.loop = false;
            wm.startLifetime = new ParticleSystem.MinMaxCurve(0.42f / spd, 0.72f / spd);
            wm.startSpeed = new ParticleSystem.MinMaxCurve(1.4f * scl * spd, 3.2f * scl * spd);
            wm.startSize = new ParticleSystem.MinMaxCurve(0.030f * scl, 0.065f * scl);
            wm.gravityModifier = -0.45f * spd * spd;
            wm.simulationSpace = ParticleSystemSimulationSpace.Local;
            wm.startColor = new ParticleSystem.MinMaxGradient(new Color(2.8f, 0.08f, 0.22f, 0.85f), new Color(1.35f, 0.08f, 2.35f, 0.72f));
            var wEm = wispPs.emission; wEm.rateOverTime = 46f * spd;
            var wSh = wispPs.shape; wSh.shapeType = ParticleSystemShapeType.Circle; wSh.radius = 1.45f * scl; wSh.rotation = new Vector3(-90f, 0f, 0f);
            wispPs.Play();

            // LAYER 3: Twin Razor-Crisp 3D Sculpted Black-Core Blood-Crimson Reaper Scythe Arcs (0.88s & 1.02s!)
            var scytheMat1 = CreateCinematicSlashMaterial(
                new Color(4.5f, 0.18f, 0.14f, 1f), new Color(3.2f, 0.04f, 0.08f, 1f), new Color(0.65f, 0.02f, 0.45f, 1f),
                true, (int)RenderQueue.Transparent + 36);
            var scytheMat2 = CreateCinematicSlashMaterial(
                new Color(4.3f, 0.16f, 0.24f, 1f), new Color(2.85f, 0.04f, 0.14f, 1f), new Color(0.95f, 0.03f, 0.85f, 1f),
                true, (int)RenderQueue.Transparent + 37);
            scytheMat1.SetFloat("_ArcLength", 0.54f);
            scytheMat2.SetFloat("_ArcLength", 0.50f);
            ownedMats.Add(scytheMat1);
            ownedMats.Add(scytheMat2);
            CreateMeshLayer(root.transform, "ReaperScytheArc3D_1", _slashArcMesh, scytheMat1,
                new Vector3(0.06f * scl, 0.18f * scl, -0.18f), Quaternion.Euler(18f, 12f, -38f), new Vector3(2.12f * scl, 1.96f * scl, 1.20f * scl));
            CreateMeshLayer(root.transform, "ReaperScytheArc3D_2", _slashArcMesh, scytheMat2,
                new Vector3(-0.08f * scl, 0.24f * scl, -0.19f), Quaternion.Euler(-16f, 168f, -52f), new Vector3(1.94f * scl, 1.82f * scl, 1.20f * scl));

            // LAYER 4: HYBRID DIMENSIONAL SPATIAL RIFT
            Vector3 riftCenter = new Vector3(0f, 0.24f * scl, -0.16f);

            var mainWarpMat = CreateDistortionMaterial(
                1, new Color(2.15f, 0.05f, 0.30f, 1f), new Color(3.6f, 0.18f, 0.28f, 1f),
                0.062f, 0.016f, (int)RenderQueue.Transparent + 39);
            var subWarpMat = CreateDistortionMaterial(
                1, new Color(1.35f, 0.05f, 1.95f, 1f), new Color(3.0f, 0.14f, 0.42f, 1f),
                0.048f, 0.014f, (int)RenderQueue.Transparent + 38);
            ownedMats.Add(mainWarpMat);
            ownedMats.Add(subWarpMat);
            var mainWarpTf = CreateQuadLayer(root.transform, "FullRes_MainGravityWarp", mainWarpMat,
                riftCenter, camFacing * Quaternion.Euler(0f, 0f, 38f), new Vector3(4.85f * scl, 2.35f * scl, 1f));
            var subWarpTf = CreateQuadLayer(root.transform, "FullRes_SubGravityWarp", subWarpMat,
                riftCenter + new Vector3(-0.14f * scl, 0.10f * scl, 0.01f), camFacing * Quaternion.Euler(0f, 0f, -52f), new Vector3(3.85f * scl, 2.00f * scl, 1f));

            Material mainCrispRiftMat = null, subCrispRiftMat = null;
            Transform mainCrispRiftTf = null, subCrispRiftTf = null;
            if (_spatialRiftTex != null)
            {
                mainCrispRiftMat = CreateCrispArtMaterial(
                    _spatialRiftTex, new Color(1.22f, 1.10f, 1.25f, 0f), new Color(3.6f, 0.16f, 0.45f, 1f),
                    2, false, 0.92f, 1.24f, (int)RenderQueue.Transparent + 41, CompareFunction.Always);
                mainCrispRiftMat.SetFloat("_ShimmerAmp", 0.34f);
                mainCrispRiftMat.SetFloat("_ShimmerSpeed", 6.5f);
                subCrispRiftMat = CreateCrispArtMaterial(
                    _spatialRiftTex, new Color(1.12f, 0.98f, 1.28f, 0f), new Color(2.4f, 0.14f, 3.2f, 1f),
                    2, false, 0.90f, 1.22f, (int)RenderQueue.Transparent + 40, CompareFunction.Always);
                subCrispRiftMat.SetFloat("_ShimmerAmp", 0.30f);
                subCrispRiftMat.SetFloat("_ShimmerSpeed", 5.8f);
                ownedMats.Add(mainCrispRiftMat);
                ownedMats.Add(subCrispRiftMat);
                mainCrispRiftTf = CreateQuadLayer(root.transform, "CrispArt_MainJaggedRift", mainCrispRiftMat,
                    riftCenter + new Vector3(0f, 0f, -0.02f), camFacing * Quaternion.Euler(0f, 0f, -7f), Vector3.one * (3.75f * scl));
                subCrispRiftTf = CreateQuadLayer(root.transform, "CrispArt_SubJaggedRift", subCrispRiftMat,
                    riftCenter + new Vector3(-0.14f * scl, 0.10f * scl, -0.01f), camFacing * Quaternion.Euler(0f, 0f, -97f), new Vector3(-2.85f * scl, 2.85f * scl, 1f));
            }

            // LAYER 4C: MASSIVE DIMENSIONAL SHATTER DETONATION ("爆开!!" @ 1.82s!)
            // Full-screen explosive shockwave distortion ring
            var shatterDistortMat = CreateDistortionMaterial(
                0, new Color(3.6f, 0.18f, 0.55f, 1f), new Color(4.8f, 0.72f, 1.25f, 1f),
                0.088f, 0.032f, (int)RenderQueue.Transparent + 44);
            ownedMats.Add(shatterDistortMat);
            var shatterDistortTf = CreateQuadLayer(root.transform, "RiftShatterShockwaveDistort", shatterDistortMat,
                riftCenter + new Vector3(0f, 0f, -0.04f), camFacing, Vector3.one * (8.4f * scl));

            // Blazing crimson-white detonation cross flare + singularity blast star!
            var shatterCrossMat1 = CreateVfxQuadMaterial(_anamorphicFlareTex, new Color(4.6f, 0.45f, 0.95f, 0f), true, (int)RenderQueue.Transparent + 45);
            var shatterCrossMat2 = CreateVfxQuadMaterial(_anamorphicFlareTex, new Color(2.6f, 0.32f, 4.4f, 0f), true, (int)RenderQueue.Transparent + 44);
            var shatterStarMat = CreateVfxQuadMaterial(_pinpointStarTex, new Color(4.8f, 1.45f, 2.15f, 0f), true, (int)RenderQueue.Transparent + 46);
            ownedMats.Add(shatterCrossMat1);
            ownedMats.Add(shatterCrossMat2);
            ownedMats.Add(shatterStarMat);
            var shatterCrossTf1 = CreateQuadLayer(root.transform, "ShatterDetonationFlare1", shatterCrossMat1,
                riftCenter + new Vector3(0f, 0f, -0.05f), camFacing * Quaternion.Euler(0f, 0f, 38f), Vector3.zero);
            var shatterCrossTf2 = CreateQuadLayer(root.transform, "ShatterDetonationFlare2", shatterCrossMat2,
                riftCenter + new Vector3(0f, 0f, -0.05f), camFacing * Quaternion.Euler(0f, 0f, -52f), Vector3.zero);
            var shatterStarTf = CreateQuadLayer(root.transform, "ShatterDetonationCoreStar", shatterStarMat,
                riftCenter + new Vector3(0f, 0f, -0.06f), camFacing, Vector3.zero);

            // Twin fast expanding crimson & violet floor detonation shockwave rings!
            var floorBlast1Mat = CreateVfxQuadMaterial(_crispRingTex, new Color(3.6f, 0.28f, 0.55f, 0f), true, (int)RenderQueue.Transparent + 22, CompareFunction.LessEqual);
            var floorBlast2Mat = CreateVfxQuadMaterial(_crispRingTex, new Color(1.85f, 0.22f, 3.45f, 0f), true, (int)RenderQueue.Transparent + 23, CompareFunction.LessEqual);
            ownedMats.Add(floorBlast1Mat);
            ownedMats.Add(floorBlast2Mat);
            var floorBlast1Tf = CreateQuadLayer(root.transform, "FloorVoidShatterRingCrimson", floorBlast1Mat,
                floorLocal + new Vector3(0f, 0.010f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);
            var floorBlast2Tf = CreateQuadLayer(root.transform, "FloorVoidShatterRingViolet", floorBlast2Mat,
                floorLocal + new Vector3(0f, 0.014f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.zero);

            // LAYER 5: Vacuum Pull Filaments + Scythe Slash Sparks + MASSIVE 220-Particle Shatter Detonation Burst!
            var darkFade = new Gradient();
            darkFade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.88f, 0.16f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.86f, 0.65f), new GradientAlphaKey(0f, 1f) });

            var pullPs = CreateConfiguredParticleSystem(root.transform, "PS_VoidRiftVacuumPull", riftCenter + new Vector3(0f, 0f, -0.03f), _sparkStreakParticleMat, out var pPsr);
            pPsr.renderMode = ParticleSystemRenderMode.Stretch;
            pPsr.lengthScale = 3.8f;
            pPsr.velocityScale = 0.08f;
            var pm = pullPs.main;
            pm.duration = totalDur; pm.loop = false;
            pm.startLifetime = new ParticleSystem.MinMaxCurve(0.24f / spd, 0.44f / spd);
            pm.startSpeed = new ParticleSystem.MinMaxCurve(-5.6f * scl * spd, -10.4f * scl * spd);
            pm.startSize = new ParticleSystem.MinMaxCurve(0.032f * scl, 0.072f * scl);
            pm.simulationSpace = ParticleSystemSimulationSpace.Local;
            pm.startColor = new ParticleSystem.MinMaxGradient(new Color(3.6f, 0.14f, 0.42f, 1f), new Color(2.0f, 0.14f, 3.6f, 1f));
            var pEm = pullPs.emission; pEm.rateOverTime = 0f;
            pEm.SetBursts(new[]
            {
                new ParticleSystem.Burst(slash1At + 0.04f / spd, 48),
                new ParticleSystem.Burst(slash2At + 0.08f / spd, 52),
                new ParticleSystem.Burst(pinchAt - 0.12f / spd, 55),
            });
            var pSh = pullPs.shape; pSh.shapeType = ParticleSystemShapeType.Sphere; pSh.radius = 2.65f * scl; pSh.radiusThickness = 0.25f;
            var pCol = pullPs.colorOverLifetime; pCol.enabled = true; pCol.color = darkFade;
            pullPs.Play();

            var cleavePs = CreateConfiguredParticleSystem(root.transform, "PS_ReaperCleaveSparks", riftCenter, _sparkStreakParticleMat, out var cPsr);
            cPsr.renderMode = ParticleSystemRenderMode.Stretch;
            cPsr.lengthScale = 4.6f;
            cPsr.velocityScale = 0.09f;
            var cm = cleavePs.main;
            cm.duration = totalDur; cm.loop = false;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(0.24f / spd, 0.50f / spd);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(5.0f * scl * spd, 12.0f * scl * spd);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.038f * scl, 0.086f * scl);
            cm.simulationSpace = ParticleSystemSimulationSpace.World;
            cm.startColor = new ParticleSystem.MinMaxGradient(new Color(4.4f, 0.22f, 0.36f, 1f), new Color(2.4f, 0.18f, 3.8f, 1f));
            var cEm = cleavePs.emission; cEm.rateOverTime = 0f;
            cEm.SetBursts(new[]
            {
                new ParticleSystem.Burst(slash1At, 48),
                new ParticleSystem.Burst(slash2At, 48),
            });
            var cSh = cleavePs.shape; cSh.shapeType = ParticleSystemShapeType.Sphere; cSh.radius = 0.24f * scl;
            var cCol = cleavePs.colorOverLifetime; cCol.enabled = true; cCol.color = darkFade;
            cleavePs.Play();

            // 5C: 155 High-Velocity Outward Dimensional Shatter Blast Rays ("爆开!!" @ 1.82s!)
            var shatterBlastPs = CreateConfiguredParticleSystem(root.transform, "PS_RiftShatterBlastStreaks", riftCenter + new Vector3(0f, 0f, -0.04f), _sparkStreakParticleMat, out var sbPsr);
            sbPsr.renderMode = ParticleSystemRenderMode.Stretch;
            sbPsr.lengthScale = 6.2f;
            sbPsr.velocityScale = 0.095f;
            var sbm = shatterBlastPs.main;
            sbm.duration = totalDur; sbm.loop = false;
            sbm.startLifetime = new ParticleSystem.MinMaxCurve(0.24f / spd, 0.48f / spd);
            sbm.startSpeed = new ParticleSystem.MinMaxCurve(8.2f * scl * spd, 18.0f * scl * spd);
            sbm.startSize = new ParticleSystem.MinMaxCurve(0.040f * scl, 0.095f * scl);
            sbm.simulationSpace = ParticleSystemSimulationSpace.World;
            sbm.startColor = new ParticleSystem.MinMaxGradient(new Color(4.8f, 0.38f, 0.72f, 1f), new Color(2.8f, 0.26f, 4.6f, 1f));
            var sbEm = shatterBlastPs.emission; sbEm.rateOverTime = 0f;
            sbEm.SetBursts(new[] { new ParticleSystem.Burst(shatterAt, 155) });
            var sbSh = shatterBlastPs.shape; sbSh.shapeType = ParticleSystemShapeType.Sphere; sbSh.radius = 0.16f * scl;
            var sbLim = shatterBlastPs.limitVelocityOverLifetime; sbLim.enabled = true; sbLim.dampen = 0.14f;
            var sbCol = shatterBlastPs.colorOverLifetime; sbCol.enabled = true; sbCol.color = darkFade;
            shatterBlastPs.Play();

            // 5D: 85 Crisp Explosive Void-Shatter Diamond Shards & Embers bursting outward after the rift explodes!
            var shatterEmberPs = CreateConfiguredParticleSystem(root.transform, "PS_RiftShatterEmbers", riftCenter + new Vector3(0f, 0.10f, -0.04f), _pinpointStarParticleMat, out _);
            var sem = shatterEmberPs.main;
            sem.duration = totalDur; sem.loop = false;
            sem.startLifetime = new ParticleSystem.MinMaxCurve(0.36f / spd, 0.68f / spd);
            sem.startSpeed = new ParticleSystem.MinMaxCurve(3.6f * scl * spd, 11.2f * scl * spd);
            sem.startSize = new ParticleSystem.MinMaxCurve(0.065f * scl, 0.175f * scl);
            sem.gravityModifier = 0.92f * spd * spd;
            sem.simulationSpace = ParticleSystemSimulationSpace.World;
            sem.startColor = new ParticleSystem.MinMaxGradient(new Color(4.8f, 0.45f, 0.85f, 0.96f), new Color(2.6f, 0.35f, 4.8f, 0.92f));
            var seEm = shatterEmberPs.emission; seEm.rateOverTime = 0f;
            seEm.SetBursts(new[] { new ParticleSystem.Burst(shatterAt, 85) });
            var seSh = shatterEmberPs.shape; seSh.shapeType = ParticleSystemShapeType.Sphere; seSh.radius = 0.32f * scl;
            var seCol = shatterEmberPs.colorOverLifetime; seCol.enabled = true; seCol.color = darkFade;
            shatterEmberPs.Play();

            bool firedSlash1 = false;
            bool firedSlash2 = false;
            bool firedShatter = false;
            float elapsed = 0f;
            Color abyssPurple = new Color(0.68f, 0.12f, 1.00f, 1f);
            Color bloodCrimson = new Color(1.00f, 0.12f, 0.24f, 1f);

            while (elapsed < totalDur)
            {
                elapsed += Time.deltaTime;
                float preU = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, slash1At));

                // 1. Floor Abyssal Seal unfolds & surges violently on shatter detonation!
                float sealIn = Mathf.Clamp01(elapsed / (0.24f / spd));
                float sealOut = Mathf.Pow(1f - Mathf.Clamp01((elapsed - (totalDur - 0.36f / spd)) / (0.36f / spd)), 1.4f);
                float shatterPulse = elapsed >= shatterAt ? (1.0f + 0.75f * Mathf.Exp(-(elapsed - shatterAt) * 10f * spd)) : 1.0f;
                floorSealMat.SetFloat("_Intensity", sealIn * sealOut * 1.38f * shatterPulse);
                floorSealTf.localScale = Vector3.one * (Mathf.Lerp(2.2f, 4.45f, 1f - Mathf.Pow(1f - sealIn, 3f)) * scl);

                // 2. Towering Crisp Grim Reaper materializes through dark-flame erosion
                if (reaperShadowMat != null && reaperTf != null)
                {
                    float rIn = Mathf.Clamp01(elapsed / (0.36f / spd));
                    float rYield = elapsed >= slash1At ? Mathf.Clamp01((elapsed - slash1At) / (0.38f / spd)) : 0f;
                    float rAlpha = Mathf.Clamp01(rIn * 1.4f) * (1f - rYield);
                    float riseY = Mathf.Lerp(1.38f, 1.98f, 1f - Mathf.Pow(1f - rIn, 2.4f)) + Mathf.Sin(elapsed * 4.5f) * 0.04f;
                    reaperTf.localPosition = floorLocal + new Vector3(0.05f * scl, riseY * scl, 0.24f);
                    reaperShadowMat.SetFloat("_Reveal", Mathf.Lerp(0.15f, 1.25f, rIn));
                    reaperShadowMat.SetFloat("_Dissolve", rYield * 1.15f);
                    reaperShadowMat.SetColor("_BaseColor", new Color(1.05f, 0.96f, 1.08f, rAlpha * 0.94f));
                    if (reaperGlowMat != null)
                    {
                        float eyeSurge = Mathf.Clamp01((elapsed - 0.20f / spd) / (0.22f / spd)) * (1f + 0.55f * preU * preU);
                        reaperGlowMat.SetFloat("_Reveal", Mathf.Lerp(0.15f, 1.25f, rIn));
                        reaperGlowMat.SetFloat("_Dissolve", rYield * 1.15f);
                        reaperGlowMat.SetColor("_BaseColor", new Color(2.2f * eyeSurge, 0.38f * eyeSurge, 0.58f * eyeSurge, rAlpha));
                    }
                }

                // 3. Twin 3D Sculpted Black-Crimson Reaper Scythe Arcs (0.88s & 1.02s!)
                if (elapsed >= slash1At)
                {
                    if (!firedSlash1)
                    {
                        firedSlash1 = true;
                        if (stage != null)
                        {
                            stage.TriggerCameraShake(0.14f, 0.16f / spd);
                            stage.PulseVfxRimAround(centerWorldPos, bloodCrimson, 6.2f * scl, 0.72f / spd, 2.25f);
                            stage.PulseSkyFlash(new Color(0.95f, 0.18f, 0.36f), 0.65f, 0.11f / spd);
                            stage.PulseCinematicPostFx(0.18f, 0.03f, 0.14f, 0.14f, 0.34f / spd);
                        }
                    }
                    float s1U = Mathf.Clamp01((elapsed - slash1At) / (0.30f / spd));
                    float s1Ease = 1f - Mathf.Pow(1f - s1U, 2.3f);
                    float s1Fade = Mathf.Clamp01(s1U / 0.12f) * Mathf.Pow(1f - Mathf.Clamp01((s1U - 0.28f) / 0.72f), 1.65f);
                    scytheMat1.SetFloat("_Progress", Mathf.Lerp(0.06f, 1.42f, s1Ease));
                    scytheMat1.SetFloat("_Intensity", s1Fade * 1.55f);
                }

                if (elapsed >= slash2At)
                {
                    if (!firedSlash2)
                    {
                        firedSlash2 = true;
                        if (stage != null)
                        {
                            stage.TriggerCameraShake(0.16f, 0.18f / spd);
                            stage.PulseVfxRimAround(centerWorldPos, abyssPurple, 6.4f * scl, 0.78f / spd, 2.20f);
                            stage.PulseSkyFlash(new Color(0.75f, 0.22f, 1.00f), 0.55f, 0.10f / spd);
                            stage.PulseCinematicPostFx(0.16f, 0.03f, 0.12f, 0.12f, 0.32f / spd);
                        }
                    }
                    float s2U = Mathf.Clamp01((elapsed - slash2At) / (0.30f / spd));
                    float s2Ease = 1f - Mathf.Pow(1f - s2U, 2.3f);
                    float s2Fade = Mathf.Clamp01(s2U / 0.12f) * Mathf.Pow(1f - Mathf.Clamp01((s2U - 0.28f) / 0.72f), 1.65f);
                    scytheMat2.SetFloat("_Progress", Mathf.Lerp(0.06f, 1.42f, s2Ease));
                    scytheMat2.SetFloat("_Intensity", s2Fade * 1.45f);
                }

                // 4. HYBRID SPATIAL RIFT -> COILED PINCH (1.72s) -> EXPLOSIVE SHATTER DETONATION ("爆开!!" @ 1.82s)!
                float riftOpen = 0f;
                float riftIntensity = 0f;
                float pinchFlash = 0f;
                float jitterX = 0f, jitterY = 0f;
                float pinchSqueeze = 1f;
                float shatterGlow = 0f;

                if (elapsed >= slash1At + 0.05f / spd && elapsed < shatterAt + 0.44f / spd)
                {
                    if (elapsed < pinchAt)
                    {
                        float tearIn = Mathf.Clamp01((elapsed - (slash1At + 0.05f / spd)) / (0.15f / spd));
                        float pulse = 0.90f + 0.10f * Mathf.Sin(elapsed * 26f);
                        riftOpen = (1f - Mathf.Pow(1f - tearIn, 3f)) * pulse;
                        riftIntensity = Mathf.Clamp01(tearIn * 1.5f);
                        jitterX = Mathf.Sin(elapsed * 48f) * 0.022f * scl;
                        jitterY = Mathf.Cos(elapsed * 54f) * 0.018f * scl;
                    }
                    else if (elapsed < shatterAt)
                    {
                        // Coiled spring-loaded vacuum pinch compression right before shatter blast!
                        float pU = Mathf.Clamp01((elapsed - pinchAt) / Mathf.Max(0.01f, shatterAt - pinchAt));
                        pinchSqueeze = Mathf.Lerp(1.0f, 0.18f, pU * pU);
                        riftOpen = Mathf.Lerp(0.95f, 0.22f, pU);
                        riftIntensity = 1.0f;
                        pinchFlash = pU * pU * 2.2f;
                        jitterX = Mathf.Sin(elapsed * 120f) * 0.045f * scl;
                        jitterY = Mathf.Cos(elapsed * 135f) * 0.038f * scl;
                    }
                    else
                    {
                        if (!firedShatter)
                        {
                            firedShatter = true;
                            if (stage != null)
                            {
                                stage.TriggerCameraShake(0.28f, 0.36f / spd);
                                stage.PulseVfxRimAround(centerWorldPos, bloodCrimson, 8.5f * scl, 0.65f / spd, 2.75f);
                                stage.PulseSkyFlash(new Color(1.00f, 0.30f, 0.52f), 0.95f, 0.12f / spd);
                                stage.PulseCinematicPostFx(0.26f, 0.04f, 0.26f, 0.22f, 0.40f / spd);
                            }
                        }
                        float shU = Mathf.Clamp01((elapsed - shatterAt) / (0.42f / spd));
                        float shFast = Mathf.Clamp01((elapsed - shatterAt) / (0.28f / spd));
                        // Rift blows wide open & shatters apart instantly instead of meekly pinching away!
                        pinchSqueeze = Mathf.Lerp(1.35f, 2.25f, shFast);
                        riftOpen = Mathf.Pow(1f - shFast, 2.4f);
                        riftIntensity = Mathf.Pow(1f - shFast, 2.0f);
                        pinchFlash = Mathf.Exp(-shU * 9.5f) * 2.6f;
                        shatterGlow = Mathf.Exp(-shU * 7.5f);

                        // Full-screen violent shockwave distortion blasting outward!
                        shatterDistortMat.SetFloat("_Progress", shFast);
                        shatterDistortMat.SetFloat("_Intensity", shFast < 0.99f ? Mathf.Sin(shFast * Mathf.PI) * 1.45f : 0f);
                        shatterDistortMat.SetFloat("_DistortStrength", 0.088f * (1f - shFast * 0.50f));

                        // Blazing crimson-violet detonation cross & core star punch!
                        float cfGrow = 1f - Mathf.Pow(1f - Mathf.Clamp01(shFast / 0.22f), 3f);
                        float cfFade = Mathf.Pow(1f - shFast, 1.75f);
                        shatterCrossTf1.localScale = new Vector3((1.6f + cfGrow * 9.6f) * scl, (0.52f * (1f - shFast * 0.65f)) * scl, 1f);
                        shatterCrossTf2.localScale = new Vector3((1.4f + cfGrow * 7.8f) * scl, (0.42f * (1f - shFast * 0.65f)) * scl, 1f);
                        shatterStarTf.localScale = Vector3.one * ((0.85f + cfGrow * 2.65f) * (1f - shFast * 0.48f) * scl);
                        shatterCrossMat1.SetColor("_BaseColor", new Color(4.6f, 0.45f, 0.95f, cfFade * 0.98f));
                        shatterCrossMat2.SetColor("_BaseColor", new Color(2.6f, 0.32f, 4.4f, cfFade * 0.92f));
                        shatterStarMat.SetColor("_BaseColor", new Color(4.8f, 1.45f, 2.15f, cfFade));

                        // Twin fast expanding crimson & violet floor detonation shock rings!
                        float fr1 = 1f - Mathf.Pow(1f - shFast, 3.0f);
                        floorBlast1Tf.localScale = Vector3.one * ((0.85f + fr1 * 8.4f) * scl);
                        floorBlast1Mat.SetColor("_BaseColor", new Color(3.6f, 0.28f, 0.55f, Mathf.Pow(1f - shFast, 1.45f) * 0.95f));

                        float sh2 = Mathf.Clamp01((elapsed - (shatterAt + 0.03f / spd)) / (0.32f / spd));
                        float fr2 = 1f - Mathf.Pow(1f - sh2, 2.8f);
                        floorBlast2Tf.localScale = sh2 > 0.001f ? Vector3.one * ((0.75f + fr2 * 8.0f) * scl) : Vector3.zero;
                        floorBlast2Mat.SetColor("_BaseColor", new Color(1.85f, 0.22f, 3.45f, sh2 > 0.001f ? Mathf.Pow(1f - sh2, 1.45f) * 0.88f : 0f));
                    }
                    mainWarpTf.localPosition = riftCenter + new Vector3(jitterX, jitterY, 0f);
                    subWarpTf.localPosition = riftCenter + new Vector3(-0.14f * scl - jitterX * 0.7f, 0.10f * scl - jitterY * 0.7f, 0.01f);
                }

                mainWarpMat.SetFloat("_OpenAmount", riftOpen * 0.85f);
                mainWarpMat.SetFloat("_Intensity", riftIntensity * 0.85f);
                mainWarpMat.SetFloat("_PinchFlash", pinchFlash);

                float subOpen = elapsed >= slash2At + 0.04f / spd ? riftOpen * 0.75f : 0f;
                float subInt = elapsed >= slash2At + 0.04f / spd ? riftIntensity * 0.78f : 0f;
                subWarpMat.SetFloat("_OpenAmount", subOpen);
                subWarpMat.SetFloat("_Intensity", subInt);
                subWarpMat.SetFloat("_PinchFlash", pinchFlash * 0.85f);

                if (mainCrispRiftMat != null && mainCrispRiftTf != null)
                {
                    mainCrispRiftTf.localPosition = riftCenter + new Vector3(jitterX, jitterY, -0.02f);
                    mainCrispRiftTf.localScale = new Vector3(3.85f * scl * (elapsed >= shatterAt ? 1.25f : 1f), 3.85f * pinchSqueeze * scl, 1f);
                    mainCrispRiftMat.SetFloat("_Reveal", Mathf.Lerp(0.12f, 1.25f, riftOpen));
                    mainCrispRiftMat.SetFloat("_Dissolve", elapsed >= shatterAt ? Mathf.Clamp01((elapsed - shatterAt) / (0.16f / spd)) * 1.20f : 0f);
                    mainCrispRiftMat.SetColor("_BaseColor", new Color(1.22f + shatterGlow * 2.2f, 1.10f + shatterGlow * 0.8f, 1.25f + shatterGlow * 1.4f, riftIntensity * 0.96f));
                }
                if (subCrispRiftMat != null && subCrispRiftTf != null)
                {
                    subCrispRiftTf.localPosition = riftCenter + new Vector3(-0.14f * scl - jitterX * 0.7f, 0.10f * scl - jitterY * 0.7f, -0.01f);
                    subCrispRiftTf.localScale = new Vector3(-2.95f * scl * (elapsed >= shatterAt ? 1.25f : 1f), 2.95f * pinchSqueeze * scl, 1f);
                    subCrispRiftMat.SetFloat("_Reveal", Mathf.Lerp(0.12f, 1.25f, subOpen * 1.3f));
                    subCrispRiftMat.SetFloat("_Dissolve", elapsed >= shatterAt ? Mathf.Clamp01((elapsed - shatterAt) / (0.16f / spd)) * 1.20f : 0f);
                    subCrispRiftMat.SetColor("_BaseColor", new Color(1.12f + shatterGlow * 1.8f, 0.98f + shatterGlow * 0.6f, 1.28f + shatterGlow * 1.8f, subInt * 0.92f));
                }

                // 5. LIVE DUAL-SLOT STAGE LIGHTING — erupts to blinding 40f crimson-white blast on shatter!
                if (stage != null)
                {
                    if (elapsed < slash1At)
                    {
                        stage.SetDynamicVfxLight(0, centerWorldPos + new Vector3(0f, 0.85f, -0.75f), abyssPurple,
                            Mathf.Lerp(5.5f, 16.5f, preU * preU), 13.5f * scl, 0.16f);
                        stage.SetDynamicVfxLight(1, centerWorldPos + new Vector3(0f, 1.75f, -0.55f), bloodCrimson,
                            Mathf.Lerp(2.0f, 14.5f, preU * preU), 11.5f * scl, 0.16f);
                    }
                    else
                    {
                        float s1Flash = Mathf.Exp(-Mathf.Pow((elapsed - slash1At) / (0.18f / spd), 2f));
                        float s2Flash = Mathf.Exp(-Mathf.Pow((elapsed - slash2At) / (0.20f / spd), 2f));
                        float riftHum = riftIntensity * (11.5f + 3.5f * Mathf.Sin(elapsed * 22f));
                        float crimInt = Mathf.Max(25.5f * s1Flash, riftHum * 0.92f + shatterGlow * 42f + pinchFlash * 8f);
                        float purpInt = Mathf.Max(23.0f * s2Flash, riftHum * 1.12f + shatterGlow * 34f);
                        Color blastHue = Color.Lerp(bloodCrimson, new Color(1.0f, 0.72f, 0.86f), shatterGlow * 0.65f);
                        stage.SetDynamicVfxLight(0, centerWorldPos + new Vector3(0f, 0.65f, -0.85f), blastHue, crimInt, 18.0f * scl, 0.16f);
                        stage.SetDynamicVfxLight(1, centerWorldPos + new Vector3(0f, 1.20f, -0.75f), abyssPurple, purpInt, 16.5f * scl, 0.16f);
                    }
                }

                yield return null;
            }

            if (stage != null)
            {
                stage.ClearDynamicVfxLight(0);
                stage.ClearDynamicVfxLight(1);
            }
            for (int i = 0; i < ownedMats.Count; i++) if (ownedMats[i] != null) Destroy(ownedMats[i]);
            if (root != null) Destroy(root);
        }
    }
}
