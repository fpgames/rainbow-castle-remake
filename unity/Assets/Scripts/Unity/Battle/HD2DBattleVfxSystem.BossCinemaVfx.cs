using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// Witch entrance and Dark Storm. Boss-specific defeats use the per-actor theme.
    /// </summary>
    public sealed partial class HD2DBattleVfxSystem
    {
        private GameObject _witchEntrance;

        public void PlayFirstWitchEntrance(Vector3 foot, Vector3 center, float h)
        {
            StartCoroutine(PlayFlagshipBossEntranceAura3DRoutine(foot,center,1f,1f,h,true));
            if (_witchEntrance) StartCoroutine(WitchFarewell.Arrival(_witchEntrance.transform,foot,h));
        }

        public void EndWitchEntrance()
        {
            if (_witchEntrance != null) _witchEntrance.SetActive(false);
        }

        private Shader _bossRibbonShader;
        private Mesh _bossCycloneConeMesh;
        private float _sharedDarkStormMasterEndTime = -10f;

        private static readonly int BrModeId       = Shader.PropertyToID("_Mode");
        private static readonly int BrTintId       = Shader.PropertyToID("_Tint");
        private static readonly int BrAccentId     = Shader.PropertyToID("_AccentColor");
        private static readonly int BrCoreId       = Shader.PropertyToID("_CoreColor");
        private static readonly int BrBloomTintId  = Shader.PropertyToID("_BloomTint");
        private static readonly int BrCustomTimeId = Shader.PropertyToID("_CustomTime");
        private static readonly int BrAlphaId      = Shader.PropertyToID("_Alpha");
        private static readonly int BrOcclId       = Shader.PropertyToID("_Occl");
        private static readonly int BrGainId       = Shader.PropertyToID("_Gain");
        private static readonly int BrBloomId      = Shader.PropertyToID("_Bloom");
        private static readonly int BrScrollId     = Shader.PropertyToID("_Scroll");
        private static readonly int BrFadeId       = Shader.PropertyToID("_Fade");
        private static readonly int BrExtraId      = Shader.PropertyToID("_Extra");

        public static Shader ResolveBossRibbonShader()
        {
            return Resources.Load<Shader>("Shaders/HD2DBossRibbonVfx")
                ?? Shader.Find("RainbowEngine/HD2DBossRibbonVfx")
                ?? Resources.Load<Shader>("Shaders/HD2DParticleUnlit")
                ?? Shader.Find("RainbowEngine/HD2DParticleUnlit");
        }

        // Concept 3 funnel silhouette: narrow twisted base hugging the hero formation, flaring to ~1.5 m radius
        // at the top. (v5a used a 2.28 m top radius, which turned the cyclone into a wide translucent sheet.)
        private const float CycloneBottomR = 0.19f;
        private const float CycloneTopR = 2.52f;
        private const float CycloneTaper = 1.49f; // >1 keeps a narrow twisted waist and flares near the top
        private const float CycloneHeight = 4.6f;
        private const float CycloneGroundFlare = 0.055f;

        private static float CycloneRadiusAt(float y)
        {
            float v = Mathf.Clamp01(y / CycloneHeight);
            return Mathf.Lerp(CycloneBottomR, CycloneTopR, Mathf.Pow(v, CycloneTaper)) + Mathf.Exp(-v * 7.2f) * CycloneGroundFlare;
        }

        private Shader EnsureBossRibbonShader()
        {
            if (_bossRibbonShader == null) _bossRibbonShader = ResolveBossRibbonShader();
            return _bossRibbonShader;
        }

        /// <summary>
        /// Clears lingering scaled-time hero attack VFX (e.g. ElfArrow green rings / Slash stars)
        /// before the last enemy goes into slow motion.
        /// </summary>
        public void ClearLingeringCombatVfxForBossFinisher()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child == null) continue;
                string n = child.name;
                if (n.StartsWith("VFX_BossExit_")) continue;
                if (n.StartsWith("BattleVFX_") || n.StartsWith("VFX_") || n.StartsWith("HitSpark") || n.StartsWith("Vfx"))
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        private static void ApplyAlphaFadeOverLife(ParticleSystem ps, float fadeInEnd, float fadeOutStart)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, Mathf.Clamp(fadeInEnd, 0.02f, 0.45f)),
                    new GradientAlphaKey(1f, Mathf.Clamp(fadeOutStart, 0.50f, 0.92f)),
                    new GradientAlphaKey(0f, 1f),
                });
            col.color = new ParticleSystem.MinMaxGradient(grad);
        }

        private Material CreateAtomicParticleMaterial(Texture2D atlasTex, bool additive, int queue, List<Material> owned)
        {
            Shader sh = ResolveParticleUnlitShader();
            var mat = new Material(sh) { name = "HD2D_BossAtomic_" + (atlasTex != null ? atlasTex.name : "Quad") };
            if (atlasTex != null) mat.SetTexture("_BaseMap", atlasTex);
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZTest")) mat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            mat.renderQueue = queue;
            owned.Add(mat);
            return mat;
        }

        private static void Configure4x1Sheet(ParticleSystem ps)
        {
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = 4;
            tsa.numTilesY = 1;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            tsa.cycleCount = 1;
        }

        public static Material CreateBossRingMaterial(
            Texture2D ringTex,
            Color tint,
            Color poolColor,
            float occl,
            float gain,
            float bloom,
            Color bloomTint,
            int queue)
        {
            Shader sh = ResolveBossRibbonShader();
            var mat = new Material(sh) { name = "HD2D_BossRing_" + (ringTex != null ? ringTex.name : "Mat") };
            if (ringTex != null) mat.SetTexture("_MainTex", ringTex);
            mat.SetFloat(BrModeId, 1f);
            mat.SetColor(BrTintId, tint);
            mat.SetColor(BrAccentId, poolColor);
            mat.SetColor(BrBloomTintId, bloomTint);
            mat.SetFloat(BrAlphaId, 0f);
            mat.SetFloat(BrOcclId, occl);
            mat.SetFloat(BrGainId, gain);
            mat.SetFloat(BrBloomId, bloom);
            mat.SetVector(BrFadeId, new Vector4(0.1f, 0.1f, 0f, 4.2f));
            mat.SetVector(BrExtraId, new Vector4(0.80f, 0f, 1f, UnityEngine.Random.Range(0f, 6f)));
            mat.renderQueue = queue;
            return mat;
        }

        public static Material CreateBossEnergyRibbonMaterial(
            Texture2D brushTex,
            Color midCol,
            Color edgeCol,
            Color coreCol,
            Color bloomTint,
            float scrollSpeedX,
            float tileX,
            float occl,
            float gain,
            float bloom,
            int queue,
            bool usePaletteRemap = true)
        {
            Shader sh = ResolveBossRibbonShader();
            var mat = new Material(sh) { name = "HD2D_BossRibbon_" + (brushTex != null ? brushTex.name : "Mat") };
            if (brushTex != null) mat.SetTexture("_MainTex", brushTex);
            mat.SetFloat(BrModeId, 0f);
            mat.SetColor(BrTintId, midCol);
            mat.SetColor(BrAccentId, new Color(edgeCol.r, edgeCol.g, edgeCol.b, usePaletteRemap ? 1f : 0f));
            mat.SetColor(BrCoreId, coreCol);
            mat.SetColor(BrBloomTintId, bloomTint);
            mat.SetFloat(BrAlphaId, 0f);
            mat.SetFloat(BrOcclId, occl);
            mat.SetFloat(BrGainId, gain);
            mat.SetFloat(BrBloomId, bloom);
            mat.SetVector(BrScrollId, new Vector4(tileX, 1f, scrollSpeedX, 0f));
            mat.SetVector(BrFadeId, new Vector4(-0.16f, 0.22f, 0f, 4f)); // negative X => taper along uv.x (ribbon length!)
            mat.SetVector(BrExtraId, new Vector4(0.75f, 0f, 1f, UnityEngine.Random.Range(0f, 9f)));
            mat.renderQueue = queue;
            return mat;
        }

        // =========================================================================
        // 1. BOSS ENTRANCE AURA — Concept 1 (Pure 3D Rotating Seal + 6 Orbiting 3D Ribbons + Live 3D Witch-Fire!)
        // =========================================================================
        private IEnumerator PlayFlagshipBossEntranceAura3DRoutine(
            Vector3 footWorldPos,
            Vector3 centerWorldPos,
            float scaleMultiplier,
            float speedScale,
            float targetWorldHeight, bool firstWitch = false)
        {
            EnsureUltimate3DResources();
            EnsureBossRibbonShader();

            float spd = Mathf.Max(0.55f, speedScale);
            float bodyH = Mathf.Clamp(targetWorldHeight > 0.2f ? targetWorldHeight : 2.0f, 1.1f, 3.35f);
            float scl = Mathf.Clamp(scaleMultiplier, 0.85f, 1.25f);
            float totalDur = 2.15f / spd;

            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            Vector3 groundOrigin = new Vector3(footWorldPos.x, footWorldPos.y - 0.01f, footWorldPos.z);

            EndWitchEntrance();
            var root = _witchEntrance = new GameObject("VFX_v5_BossEntranceAura3D");
            root.transform.SetParent(transform, false);
            root.transform.position = groundOrigin;
            var ownedMats = new List<Material>(16);
            var ownedMeshes = new List<Mesh>(10);

            var ringTex    = Resources.Load<Texture2D>("VFX/BossWitch3D/ring_witch_intro");
            var ribbonTex  = Resources.Load<Texture2D>("VFX/BossWitch3D/brush_energy_ribbon");
            var fireAtlas  = Resources.Load<Texture2D>("VFX/BossWitch3D/atlas_witch_fire_4x1");
            var wispAtlas  = Resources.Load<Texture2D>("VFX/BossWitch3D/atlas_violet_wisp_4x1");
            var shardAtlas = Resources.Load<Texture2D>("VFX/BossWitch3D/atlas_crystal_shard_4x1");

            // 1A. Single real 3D rotating magenta line-art occult floor circle (one copy only -> crisp runes, no solid disc).
            float sealSize = Mathf.Clamp(bodyH * 1.48f * scl, 3.1f, 4.65f);
            var outerRingMat = CreateBossRingMaterial(
                ringTex, new Color(1.08f, 0.72f, 1.18f, 1f), new Color(0.75f, 0.22f, 1.15f, 0.40f),
                occl: 0.42f, gain: 1.14f, bloom: 0.34f, bloomTint: new Color(1.18f, 0.42f, 1.38f, 1f),
                queue: (int)RenderQueue.Transparent + 12);
            outerRingMat.SetVector("_Seal", new Vector4(0.66f, 0.39f, 0.27f, 0.04f));
            outerRingMat.SetColor(BrAccentId, new Color(1.0f, 0.54f, 1.22f));
            outerRingMat.SetColor(BrTintId, new Color(1.35f, 0.86f, 1.02f));
            outerRingMat.SetFloat(BrGainId, 1.23f);
            ownedMats.Add(outerRingMat);
            var outerRingTf = CreateQuadLayer(root.transform, "FloorSeal_Outer", outerRingMat,
                new Vector3(0f, 0.024f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one * sealSize);

            // 1B. 6 Independent Real-Time 3D Helical Cloak Aura Ribbons (genuinely coiling BEHIND & IN FRONT of her cloak!)
            var violetRibMat = CreateBossEnergyRibbonMaterial(
                ribbonTex,
                midCol: new Color(0.78f, 0.20f, 1.18f, 1f),
                edgeCol: new Color(0.24f, 0.04f, 0.52f, 1f),
                coreCol: new Color(1.22f, 0.72f, 1.48f, 1f),
                bloomTint: new Color(1.18f, 0.45f, 1.42f, 1f),
                scrollSpeedX: -1.85f, tileX: 1.8f, occl: 0.56f, gain: 1.24f, bloom: 0.42f,
                queue: (int)RenderQueue.Transparent + 30);
            var emeraldRibMat = CreateBossEnergyRibbonMaterial(
                ribbonTex,
                midCol: new Color(0.20f, 1.08f, 0.68f, 1f),
                edgeCol: new Color(0.06f, 0.42f, 0.28f, 1f),
                coreCol: new Color(0.72f, 1.42f, 1.08f, 1f),
                bloomTint: new Color(0.45f, 1.35f, 0.98f, 1f),
                scrollSpeedX: -2.15f, tileX: 1.6f, occl: 0.44f, gain: 1.22f, bloom: 0.44f,
                queue: (int)RenderQueue.Transparent + 32);
            ownedMats.Add(violetRibMat);
            ownedMats.Add(emeraldRibMat);

            violetRibMat.SetFloat(BrModeId, 5f);
            emeraldRibMat.SetFloat(BrModeId, 5f);
            var ribTfs = new Transform[6];
            for (int i = 0; i < ribTfs.Length; i++)
            {
                bool isEmerald = i >= 4;
                // Mirror the gesture, keep the lower braid below the knee.
                bool high = i == 2 || i == 3;
                float radius = bodyH * (high ? 0.47f : isEmerald ? 0.51f : 0.55f);
                float width = bodyH * (high ? 0.093f : isEmerald ? 0.057f : 0.145f);
                var msh = Build3DSweepingHelixRibbonMesh(64, high ? 0.40f : 0.43f,
                    radius, radius*0.91f, bodyH*(high ? 0.37f : 0.11f), bodyH*(high ? 0.59f : 0.31f), width, width*0.76f);
                ownedMeshes.Add(msh);
                ribTfs[i] = CreateMeshLayer(root.transform, $"IntroAuraRibbon_{i}", msh,
                    isEmerald ? emeraldRibMat : violetRibMat, Vector3.zero, Quaternion.identity, new Vector3(i%2 == 0 ? 1f : -1f, 1f, 0.62f));
            }

            // 1C. Live 3D Hand-Painted Swirling Violet Aura Wisps Rising Around Cloak Hem (80+ particles!)
            var wispMat = CreateAtomicParticleMaterial(wispAtlas, additive: true, (int)RenderQueue.Transparent + 33, ownedMats);
            var wispPs = CreateConfiguredParticleSystem(root.transform, "PS_IntroSwirlingWisps", new Vector3(0f, 0.16f, 0f), wispMat, out _);
            {
                Configure4x1Sheet(wispPs);
                var m = wispPs.main;
                m.loop = false;
                m.useUnscaledTime = true;
                m.duration = totalDur * 0.80f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.98f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.52f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.32f * scl, 0.66f * scl);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(1.12f, 0.68f, 1.35f, 0.86f),
                    new Color(0.55f, 1.25f, 0.95f, 0.78f));
                m.maxParticles = 84;
                var em = wispPs.emission;
                em.rateOverTime = 18f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.14f / spd, 18) });
                var sh = wispPs.shape;
                sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = 1.08f * scl;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var vel = wispPs.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f);
                vel.y = new ParticleSystem.MinMaxCurve(0.95f);
                vel.z = new ParticleSystem.MinMaxCurve(0f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(2.4f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                vel.radial = new ParticleSystem.MinMaxCurve(-0.18f);
                var rot = wispPs.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-2.8f, 2.8f);
                ApplyAlphaFadeOverLife(wispPs, 0.16f, 0.64f);
                wispPs.Play();
            }

            // 1D. Live 3D Orbiting Hand-Painted Diamond Crystal Shards (120+ particles!)
            var shardMat = CreateAtomicParticleMaterial(shardAtlas, additive: true, (int)RenderQueue.Transparent + 35, ownedMats);
            var shardPs = CreateConfiguredParticleSystem(root.transform, "PS_IntroCrystalShards", new Vector3(0f, 0.22f, -0.05f), shardMat, out _);
            {
                Configure4x1Sheet(shardPs);
                var m = shardPs.main;
                m.loop = false;
                m.useUnscaledTime = true;
                m.duration = totalDur * 0.82f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.68f, 1.25f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.20f, 0.65f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.10f * scl, 0.23f * scl);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(1.18f, 0.68f, 1.48f, 0.94f),
                    new Color(0.55f, 1.38f, 0.98f, 0.92f));
                m.maxParticles = 128;
                var em = shardPs.emission;
                em.rateOverTime = 34f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.46f / spd, 28) });
                var sh = shardPs.shape;
                sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = bodyH * 0.64f;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var vel = shardPs.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f);
                vel.y = new ParticleSystem.MinMaxCurve(1.15f);
                vel.z = new ParticleSystem.MinMaxCurve(0f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(1.95f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                vel.radial = new ParticleSystem.MinMaxCurve(0.16f);
                var rot = shardPs.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-3.6f, 3.6f);
                ApplyAlphaFadeOverLife(shardPs, 0.14f, 0.72f);
                shardPs.Play();
            }

            // 1E. LIVE FLICKERING 3D EMERALD-AMETHYST WITCH-FIRE ORB RIGHT ABOVE HER UPTURNED LEFT PALM!
            // Measured exact fingertip pixel on Frame 3 (IntroReveal): local (+0.158, 0.760) * bodyH tilted 14 deg -> float crisp flame just above fingertips!
            Vector3 palmFirePos = new Vector3(0.176f * bodyH, 0.865f * bodyH * 0.970f + 0.024f, 0.865f * bodyH * 0.242f - 0.11f);
            Material palmCoreMat = null, palmHaloMat = null;
            Transform palmCoreTf = null, palmHaloTf = null;
            // The first encounter ignites on the actual hand reveal in the presenter.
            if (!firstWitch)
            {
                palmCoreMat = new Material(_bossRibbonShader) { renderQueue = (int)RenderQueue.Transparent + 39 };
                palmCoreMat.SetFloat(BrModeId, 8f);
                palmCoreMat.SetFloat(BrAlphaId, 0f);
                palmHaloMat = CreateVfxQuadMaterial(_bokehOrbTex, new Color(1.02f, 0.36f, 1.42f, 0f), true, (int)RenderQueue.Transparent + 36);
                ownedMats.Add(palmCoreMat);
                ownedMats.Add(palmHaloMat);
                Quaternion camRot = GetCameraFacingRotation(centerWorldPos);
                palmCoreTf = CreateQuadLayer(root.transform, "WitchFire_Core", palmCoreMat, palmFirePos, camRot, Vector3.one * 0.24f);
                palmHaloTf = CreateQuadLayer(root.transform, "WitchFire_Halo", palmHaloMat, palmFirePos + new Vector3(0f, 0.04f, 0.02f), camRot, Vector3.one * 0.56f);

                // Hand-painted flame tongues are ALPHA-blended with a near-neutral tint so the painted emerald body and
                // violet tips survive. (v5a stacked them additively over two bokeh orbs -> the palm fire bloomed to a white blob.)
                var fireMat = CreateAtomicParticleMaterial(fireAtlas, additive: false, (int)RenderQueue.Transparent + 38, ownedMats);
                var witchFirePs = CreateConfiguredParticleSystem(root.transform, "PS_LiveWitchFireTongues", palmFirePos, fireMat, out _);
                {
                    Configure4x1Sheet(witchFirePs);
                    var m = witchFirePs.main;
                    m.loop = false;
                    m.useUnscaledTime = true;
                    m.startDelay = 0.44f / spd;
                    m.duration = totalDur * 0.70f;
                    m.startLifetime = new ParticleSystem.MinMaxCurve(0.30f, 0.55f);
                    m.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.22f);
                    m.startSize = new ParticleSystem.MinMaxCurve(0.40f * scl, 0.60f * scl);
                    m.startRotation = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
                    m.gravityModifier = -0.22f;
                    m.startColor = new ParticleSystem.MinMaxGradient(
                        new Color(1.06f, 1.04f, 1.08f, 0.95f),
                        new Color(1.10f, 0.98f, 1.14f, 0.90f));
                    m.maxParticles = 56;
                    var em = witchFirePs.emission;
                    em.rateOverTime = 40f;
                    em.SetBursts(new[] { new ParticleSystem.Burst(0.0f, 10) });
                    var sh = witchFirePs.shape;
                    sh.shapeType = ParticleSystemShapeType.Sphere;
                    sh.radius = 0.06f * scl;
                    var sol = witchFirePs.sizeOverLifetime;
                    sol.enabled = true;
                    sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                        new Keyframe(0f, 0.45f), new Keyframe(0.25f, 1.05f), new Keyframe(0.75f, 0.80f), new Keyframe(1f, 0.15f)));
                    ApplyAlphaFadeOverLife(witchFirePs, 0.14f, 0.62f);
                    witchFirePs.Play();
                }

                var palmSparksPs = CreateConfiguredParticleSystem(root.transform, "PS_WitchFireEmbers", palmFirePos, _hd2dBokehParticleMat, out _);
                {
                    var m = palmSparksPs.main;
                    m.loop = false;
                    m.useUnscaledTime = true;
                    m.startDelay = 0.46f / spd;
                    m.duration = totalDur * 0.68f;
                    m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.92f);
                    m.startSpeed = new ParticleSystem.MinMaxCurve(0.14f, 0.42f);
                    m.startSize = new ParticleSystem.MinMaxCurve(0.028f, 0.075f);
                    m.gravityModifier = -0.32f;
                    m.startColor = new ParticleSystem.MinMaxGradient(
                        new Color(0.42f, 1.48f, 0.92f, 0.95f),
                        new Color(1.25f, 0.52f, 1.88f, 0.90f));
                    m.maxParticles = 64;
                    var em = palmSparksPs.emission;
                    em.rateOverTime = 36f;
                    var sh = palmSparksPs.shape;
                    sh.shapeType = ParticleSystemShapeType.Sphere;
                    sh.radius = 0.14f * scl;
                    ApplyAlphaFadeOverLife(palmSparksPs, 0.12f, 0.68f);
                    palmSparksPs.Play();
                }
            }

            if (stage != null)
            {
                stage.PulseVfxRimAround(centerWorldPos, new Color(0.84f, 0.38f, 1.00f, 1f), 5.6f * scl, totalDur * 0.85f, 0.86f);
            }

            float elapsed = 0f;
            while (elapsed < totalDur && root && root.activeInHierarchy)
            {
                float t = elapsed * spd;
                float u = Mathf.Clamp01(elapsed / totalDur);
                float inEnv = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.18f));
                float outEnv = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.24f));
                float env = inEnv * outEnv;
                float dissolve = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.74f) / 0.26f));

                // Spin real 3D occult floor circles smoothly!
                outerRingTf.localRotation = Quaternion.Euler(90f, t * 20f, 0f);
                outerRingTf.localScale = Vector3.one * (sealSize * Mathf.Lerp(0.58f, 1.0f, inEnv));
                outerRingMat.SetFloat(BrCustomTimeId, t);
                outerRingMat.SetFloat(BrAlphaId, env);
                outerRingMat.SetVector(BrFadeId, new Vector4(0.1f, 0.1f, dissolve, 4.2f));
                outerRingMat.SetVector(BrExtraId, new Vector4(0.80f, 0f, Mathf.Clamp01(u / 0.22f), 1.1f));

                // Physically orbit all 6 3D helical ribbons around her cloak!
                float ribReveal = Mathf.Clamp01(u / 0.24f);
                violetRibMat.SetFloat(BrCustomTimeId, t);
                violetRibMat.SetFloat(BrAlphaId, env * 0.96f);
                violetRibMat.SetVector(BrFadeId, new Vector4(-0.16f, 0.22f, dissolve, 4f));
                violetRibMat.SetVector(BrExtraId, new Vector4(0.74f, 0f, ribReveal, 1.4f));

                emeraldRibMat.SetFloat(BrCustomTimeId, t);
                emeraldRibMat.SetFloat(BrAlphaId, env * 0.92f);
                emeraldRibMat.SetVector(BrFadeId, new Vector4(-0.16f, 0.22f, dissolve, 4f));
                emeraldRibMat.SetVector(BrExtraId, new Vector4(0.74f, 0f, ribReveal, 4.2f));

                for (int i = 0; i < ribTfs.Length; i++)
                {
                    ribTfs[i].localRotation = Quaternion.Euler(0f, (i%2 == 0 ? 1f : -1f) *
                        ((i == 2 || i == 3 ? 72f : 96f) + 15f * Mathf.Sin(t*3.8f+i/2)), 0f);
                }

                float fireEnv = 0;
                if (!firstWitch)
                {
                    // Live flickering palm witch-fire core & halo synced to IntroReveal (t >= 0.44s)!
                    float fireIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.42f) / 0.20f));
                    fireEnv = fireIn * outEnv;
                    float flicker = 0.88f + 0.12f * Mathf.Sin(t * 21f) + 0.06f * Mathf.Cos(t * 33f);
                    Quaternion curCamRot = GetCameraFacingRotation(groundOrigin + palmFirePos);
                    palmCoreTf.rotation = curCamRot;
                    // Tiny emerald heart + faint violet glow only — the painted flame tongues carry the shape and colour.
                    palmCoreTf.localScale = Vector3.one * (0.35f * scl * (0.91f + 0.12f * flicker) * Mathf.Lerp(0.3f, 1f, fireIn));
                    palmCoreMat.SetFloat(BrCustomTimeId, t);
                    palmCoreMat.SetFloat(BrAlphaId, fireEnv);
                    palmHaloTf.rotation = curCamRot;
                    palmHaloTf.localScale = Vector3.one * (0.50f * scl * flicker * Mathf.Lerp(0.3f, 1f, fireIn));
                    palmHaloMat.SetColor("_BaseColor", new Color(0.72f, 0.22f, 1.05f, fireEnv * 0.24f));
                }

                if (stage != null)
                {
                    stage.SetDynamicVfxLight(0, groundOrigin + new Vector3(0f, 0.42f, -0.58f),
                        new Color(0.86f, 0.30f, 1.00f), 2.2f * env, 9.2f * scl, 0.16f);
                    if (!firstWitch) stage.SetDynamicVfxLight(1, groundOrigin + palmFirePos + new Vector3(0f, 0.08f, -0.30f),
                        new Color(0.32f, 0.98f, 0.64f), 1.1f * fireEnv, 7.8f * scl, 0.16f);
                }

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (stage != null)
            {
                stage.ClearDynamicVfxLight(0);
                stage.ClearDynamicVfxLight(1);
            }
            yield return new WaitForSecondsRealtime(0.42f);
            for (int i = 0; i < ownedMats.Count; i++) if (ownedMats[i] != null) Destroy(ownedMats[i]);
            for (int i = 0; i < ownedMeshes.Count; i++) if (ownedMeshes[i] != null) Destroy(ownedMeshes[i]);
            if (root != null) Destroy(root);
        }

        // =========================================================================
        // 2. DARK STORM — 恶魔风暴 (Concept 3 Pure 3D Hand-Painted Vortex + 8 Orbiting 3D Ribbons + 380+ Particles!)
        // =========================================================================
        public void PlayWitchStorm(Vector3 foot, Vector3 center, float scale, float speed)
            => StartCoroutine(PlayFlagshipDarkStorm3DRoutine(foot,center,scale,speed,true));

        // Distinct unlit undersides, lit leading edges and flecks of pollen
        // let the eye follow a few leaves through the darker, much faster core.
        private static void StormLeaves(WitchGeometry g, float t, float env, float width, float height)
        {
            g.Begin();
            // Short shards of light peel out from the footprint of the vortex.
            // The outer tips die before the next fan opens.
            var lavender = new Color(2.08f,1.46f,2.65f);
            var shadow = new Color(0.21f,0.019f,0.41f);
            for (int i=0;i<23;i++)
            {
                float age = Mathf.Repeat(Scatter(i,81)+t*(1.45f+0.64f*Scatter(i,33)),1);
                float a = i*2.4f;
                float fade = env*Envelope(age,0.22f);
                float r = (0.23f+Mathf.Sqrt(age)*1.28f)*width;
                var dir = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var foot = dir*r+Vector3.up*0.043f;
                var kick = dir*(0.16f+0.55f*Scatter(i,22)) + Vector3.up*(0.12f+0.36f*Scatter(i,93));
                Barb(g,foot,kick*fade,0.028f*fade,0.025f,lavender,new Color(0.65f,0.12f,1.28f),fade);
                Vector3 side = new Vector3(-kick.y,kick.x,0).normalized*0.014f;
                g.Fleck(foot+kick*(fade*0.45f),kick*(fade*0.57f),side,lavender,fade,5);
                g.Glow(foot,0.156f,lavender,0.36f*fade);
                Spark(g,foot,kick,0.032f,lavender,fade);
            }
            // Fast, sharp flecks hug the ridges. A handful of warmer
            // embers travel more slowly through the gaps between leaves.
            for (int i=0;i<58;i++)
            {
                float u = Mathf.Repeat(Scatter(i,12)+t*(0.46f+Scatter(i,83)*0.36f),1);
                float a = 2.4f*i-(3.4f+1.6f*Scatter(i,50))*t;
                float sn = Mathf.Sin(a), cs = Mathf.Cos(a);
                float y = u*4.23f;
                float rad = (CycloneRadiusAt(y)*0.86f+0.13f+0.29f*Scatter(i,36))*width;
                Vector3 p = new Vector3(cs*rad,y*height,sn*rad);
                float pulse = 0.5f+0.5f*Mathf.Sin(t*17+i*1.71f);
                float alpha = env*Envelope(u,0.22f)*Mathf.SmoothStep(0,1,(0.18f-sn)*1.8f);
                if (alpha < 0.01f) continue;
                bool warm = i%3!=1;
                var tint = warm ? new Color(3.7f,1.59f,0.58f) : new Color(0.29f,2.73f,1.53f);
                var axis = new Vector3(warm ? 0.47f : 1.0f,0.97f+0.31f*cs,0);
                float size = (0.016f+0.019f*Scatter(i,71))*(0.68f+0.76f*pulse);
                g.Glow(p,3.8f*size,tint,0.21f*alpha);
                g.Fleck(p,axis*size*1.54f,new Vector3(-axis.y,axis.x,0)*size*0.54f,tint,alpha,5);
                g.Glow(p,size*0.89f,new Color(3.8f,3.2f,2.1f),alpha);
            }
            for (int i=0;i<73;i++)
            {
                float u = Mathf.Repeat(Scatter(i,68)+t*(0.53f+0.37f*Scatter(i,4)),1);
                float fade = env*Envelope(u,0.23f);
                if (fade<0.01f) continue;
                float a = i*2.4f-t*(4.5f+2.8f*Scatter(i,2));
                // Transparent funnels cannot occlude other transparent
                // geometry. Fade only the rear arc that falls behind the core.
                float y = u*4.24f;
                float r = (CycloneRadiusAt(y)*0.96f + 0.16f + 1.54f*Scatter(i,99))*width;
                var p = new Vector3(r*Mathf.Cos(a),height*y,r*Mathf.Sin(a));
                if (p.z>0) fade *= Mathf.SmoothStep(0,1,0.6f+4f*(Mathf.Abs(p.x)-CycloneRadiusAt(y)*width));
                Vector3 d = new Vector3(Mathf.Sin(a),0.39f+0.23f*Mathf.Sin(i+9*t),-Mathf.Cos(a));
                if (i%9==1)
                {
                    float size = 0.21f*Mathf.Sqrt(fade);
                    Barb(g,p,d*size,0.032f,0.003f,shadow,lavender,fade);
                }
                else if (i%3==0)
                {
                    float spin = i+7*t;
                    float size = (0.217f+0.097f*Scatter(i,18))*Mathf.Sqrt(fade);
                    var edge = Color.Lerp(new Color(0.59f,1.32f,0.073f),Mint,0.55f*Scatter(i,9));
                    Barb(g,p,d*size,size*(0.14f+0.11f*Mathf.Cos(spin)),size*0.19f*Mathf.Sin(spin),
                        FernShade,edge,fade,true);
                }
                else
                {
                    Color hue = i%2==0 ? Pollen : Mint;
                    float size = 0.019f+0.018f*Scatter(i,38);
                    g.Glow(p,size*3,hue,0.28f*fade);
                    Spark(g,p,d*1.87f,size,hue,fade);
                }
            }
            g.Flush();
        }

        private IEnumerator PlayFlagshipDarkStorm3DRoutine(
            Vector3 footWorldPos,
            Vector3 centerWorldPos,
            float scaleMultiplier,
            float speedScale,
            bool witchStorm = false)
        {
            EnsureUltimate3DResources();
            EnsureBossRibbonShader();

            float spd = Mathf.Max(0.55f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier, 0.85f, 1.45f);
            float totalDur = 1.50f / spd;

            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();

            // Per-target local emerald-violet hit sparks (ensures every target gets crisp impact feedback)
            StartCoroutine(PlayDarkStormPerTargetHitSparksRoutine(footWorldPos, centerWorldPos, scl, spd));

            // Coordinate ONE unified towering master cyclone centered on the full target formation
            if (Time.time < _sharedDarkStormMasterEndTime - 0.15f)
            {
                yield return new WaitForSeconds(totalDur * 0.5f);
                yield break;
            }
            _sharedDarkStormMasterEndTime = Time.time + totalDur * 0.92f;

            Vector3 stormFoot = footWorldPos;
            float formationSpan = 3.2f;
            if (stage != null)
            {
                bool targetIsHeroSide = footWorldPos.x > HD2DBattleStage.StageOrigin.x;
                var list = targetIsHeroSide ? stage.HeroViews : stage.EnemyViews;
                if (list != null && list.Count > 0)
                {
                    float sumX = 0f, sumZ = 0f, minX = 999f, maxX = -999f, minY = footWorldPos.y;
                    int cnt = 0;
                    for (int i = 0; i < list.Count; i++)
                    {
                        var v = list[i];
                        if (v == null || !v.gameObject.activeInHierarchy) continue;
                        Vector3 fp = v.FootWorldPos;
                        sumX += fp.x; sumZ += fp.z;
                        if (fp.x < minX) minX = fp.x;
                        if (fp.x > maxX) maxX = fp.x;
                        if (cnt == 0 || fp.y < minY) minY = fp.y;
                        cnt++;
                    }
                    if (cnt > 0)
                    {
                        stormFoot = new Vector3(sumX / cnt, minY - 0.01f, sumZ / cnt);
                        formationSpan = Mathf.Clamp((maxX - minX) + 2.3f, 3.6f, 5.6f);
                    }
                }
            }

            if (stage != null) stage.RequestVfxArenaDim(0.16f, totalDur * 0.85f);

            var root = new GameObject("VFX_v5_DarkStormCyclone3D");
            root.transform.position = stormFoot;
            var ownedMats = new List<Material>(16);
            var ownedMeshes = new List<Mesh>(14);

            var tempestRingTex = Resources.Load<Texture2D>("VFX/BossWitch3D/ring_storm_tempest");
            var vortexBrushTex = Resources.Load<Texture2D>("VFX/BossWitch3D/brush_tornado_vortex");
            var ribbonBrushTex = Resources.Load<Texture2D>("VFX/BossWitch3D/brush_energy_ribbon");

            // 2A. Real 3D Rapidly Spinning Blazing Emerald & Violet Tempest Floor Circle Spanning All 4 Heroes!
            float sealW = Mathf.Clamp(formationSpan * 1.23f * scl, 4.4f, 6.20f);
            var floorSealMat = CreateBossRingMaterial(
                tempestRingTex, new Color(1.04f, 1.10f, 1.12f, 1f), new Color(0.55f, 0.22f, 1.15f, 0.40f),
                occl: 0.40f, gain: 1.16f, bloom: 0.36f, bloomTint: new Color(0.55f, 1.35f, 1.15f, 1f),
                queue: (int)RenderQueue.Transparent + 12);
            floorSealMat.SetVector("_Seal", new Vector4(0.50f, 0.39f, 0.24f, 0.21f));
            floorSealMat.SetColor(BrTintId, new Color(0.54f, 1.42f, 1.68f));
            if (witchStorm)
            {
                floorSealMat.SetFloat(BrModeId,1.05f);
                floorSealMat.SetVector("_Seal",new Vector4(0.064f,0.26f,0.09f,0.043f));
                floorSealMat.SetColor(BrTintId,new Color(0.79f,1.58f,1.85f));
            }
            ownedMats.Add(floorSealMat);
            var floorSealTf = CreateQuadLayer(root.transform, "TempestSeal_Outer", floorSealMat,
                new Vector3(0f, 0.026f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(sealW, sealW * 0.78f, 1f));

            // 2B. Sculpted 2-Layer 3D Hand-Painted Anime Tornado Vortex (REAL seamless hand-painted wind-brush streaks!)
            // Outer funnel = deep-violet sculpted wind bands (AlphaBlend-like coverage, kept under the Bloom threshold
            // so the twisted bands read as solid painted wind with clear gaps, never a lavender wash).
            var coneOuterMat = CreateBossEnergyRibbonMaterial(
                vortexBrushTex,
                midCol: new Color(0.74f, 0.62f, 0.92f, 1f),
                edgeCol: Color.clear,
                coreCol: Color.white,
                bloomTint: new Color(0.95f, 0.55f, 1.38f, 1f),
                scrollSpeedX: 0f, tileX: 2.0f, occl: 0.92f, gain: 1.00f, bloom: 0.20f,
                queue: (int)RenderQueue.Transparent + 30,
                usePaletteRemap: false);
            coneOuterMat.SetVector(BrScrollId, new Vector4(2.0f, 1.6f, 1.25f, -1.85f));
            coneOuterMat.SetVector(BrFadeId, new Vector4(0.07f, 0.20f, 0f, 4f)); // positive X => fade along uv.y (bottom/top of funnel)
            coneOuterMat.SetVector(BrExtraId, new Vector4(0.85f, 1.45f, 1f, 1.7f));
            coneOuterMat.SetFloat(BrModeId, 4f);
            ownedMats.Add(coneOuterMat);

            // Inner counter-twist = thinner emerald/violet streak layer glimpsed through the outer band gaps.
            var coneInnerMat = CreateBossEnergyRibbonMaterial(
                vortexBrushTex,
                midCol: new Color(0.62f, 1.08f, 0.98f, 1f),
                edgeCol: Color.clear,
                coreCol: Color.white,
                bloomTint: new Color(0.45f, 1.38f, 1.15f, 1f),
                scrollSpeedX: 0f, tileX: 1.5f, occl: 0.30f, gain: 1.05f, bloom: 0.30f,
                queue: (int)RenderQueue.Transparent + 29,
                usePaletteRemap: false);
            coneInnerMat.SetVector(BrScrollId, new Vector4(1.6f, 1.5f, -1.55f, -2.25f));
            coneInnerMat.SetVector(BrFadeId, new Vector4(0.09f, 0.28f, 0f, 4f));
            coneInnerMat.SetVector(BrExtraId, new Vector4(1.0f, -1.25f, 1f, 5.3f));
            ownedMats.Add(coneInnerMat);

            Mesh shell;
            if (witchStorm)
            {
                shell = Build3DSculptedCycloneConeMesh(112,108,CycloneBottomR,CycloneTopR,CycloneHeight,true);
                ownedMeshes.Add(shell);
                // Both walls are translucent. Cull the return folds so their
                // triangles cannot paint over the front at grazing angles.
                coneOuterMat.SetInt("_Cull",(int)CullMode.Back);
                coneInnerMat.SetInt("_Cull",(int)CullMode.Back);
                coneOuterMat.SetFloat(BrModeId,9f);
                coneInnerMat.SetFloat(BrModeId,9f);
            }
            else
            {
                if (_bossCycloneConeMesh == null)
                    _bossCycloneConeMesh = Build3DSculptedCycloneConeMesh(96,108,CycloneBottomR,CycloneTopR,CycloneHeight);
                shell = _bossCycloneConeMesh;
            }
            var coneOuterTf = CreateMeshLayer(root.transform, "CycloneVortex_OuterPainted", shell, coneOuterMat,
                new Vector3(0f, 0.04f, -0.02f), Quaternion.identity, Vector3.one);
            var coneInnerTf = CreateMeshLayer(root.transform, "CycloneVortex_InnerEmerald", shell, coneInnerMat,
                new Vector3(0f, 0.04f, -0.02f), Quaternion.Euler(0f, 75f, 0f), new Vector3(0.78f, 0.98f, 0.78f));

            // Detached crescents and tighter streamers use different radii and pitch.
            var stormLavRibMat = CreateBossEnergyRibbonMaterial(
                ribbonBrushTex,
                midCol: new Color(0.85f, 0.52f, 1.32f, 1f),
                edgeCol: new Color(0.28f, 0.06f, 0.68f, 1f),
                coreCol: new Color(1.32f, 1.15f, 1.55f, 1f),
                bloomTint: new Color(0.95f, 0.65f, 1.45f, 1f),
                scrollSpeedX: -2.85f, tileX: 1.6f, occl: 0.56f, gain: 1.28f, bloom: 0.42f,
                queue: (int)RenderQueue.Transparent + 36);
            var stormEmRibMat = CreateBossEnergyRibbonMaterial(
                ribbonBrushTex,
                midCol: new Color(0.24f, 1.18f, 0.78f, 1f),
                edgeCol: new Color(0.06f, 0.45f, 0.30f, 1f),
                coreCol: new Color(0.85f, 1.48f, 1.18f, 1f),
                bloomTint: new Color(0.42f, 1.42f, 1.05f, 1f),
                scrollSpeedX: -3.15f, tileX: 1.5f, occl: 0.44f, gain: 1.26f, bloom: 0.45f,
                queue: (int)RenderQueue.Transparent + 37);
            stormLavRibMat.SetFloat(BrModeId, witchStorm ? 10f : 7f);
            stormEmRibMat.SetFloat(BrModeId, witchStorm ? 11f : 7f);
            ownedMats.Add(stormLavRibMat);
            ownedMats.Add(stormEmRibMat);

            // Two long lilac crescents break away from the winding core.
            int ribbonCount = witchStorm ? 5 : 8;
            var stormRibTfs = new Transform[ribbonCount];
            var stormRibSpeeds = new float[ribbonCount];
            var stormRibAngles = new float[ribbonCount];
            for (int i = 0; i < ribbonCount; i++)
            {
                float hFrac = i / (float)(ribbonCount - 1);
                bool broad = i == 2 || i == 5;
                bool isEmerald = i == 1 || i == 4 || i == 6;
                float yBot = 0.12f + 3.38f * hFrac;
                float yTop = yBot + (broad ? 0.93f : 1.04f);
                float gap = broad ? 0.69f : 0.075f;
                float turns = broad ? 0.88f : 0.49f;
                if (witchStorm)
                {
                    broad = i==1 || i==3;
                    isEmerald = !broad;
                    turns = broad ? 0.847f : 0.743f;
                    yBot = broad ? (i==1 ? 1.69f : 3.035f) : 0.12f+0.61f*i;
                    yTop = yBot + (broad ? 0.28f : 2.45f);
                    gap = broad ? 0.91f : 0.108f;
                }
                float rBase = CycloneRadiusAt(yBot) + gap;
                float rTop = CycloneRadiusAt(yTop) + gap;
                float w0 = broad ? 0.36f : 0.20f;
                if (witchStorm) w0 = broad ? 0.505f : 0.355f;
                var msh = Build3DSweepingHelixRibbonMesh(72, turns, rBase, rTop, yBot, yTop, w0, w0*0.68f, witchStorm && broad);
                ownedMeshes.Add(msh);
                stormRibAngles[i] = witchStorm ? 53f+i*143f : i*47f;
                stormRibSpeeds[i] = Mathf.Lerp(325f, 215f, hFrac);
                stormRibTfs[i] = CreateMeshLayer(root.transform, $"StormOrbitRibbon_{i}", msh,
                    isEmerald ? stormEmRibMat : stormLavRibMat, Vector3.zero, Quaternion.Euler(0f, stormRibAngles[i], 0f), Vector3.one);
            }

            // Narrow ink strokes sweep beyond the upper lip at different heights.
            var curls = new Transform[witchStorm ? 11 : 5];
            var inkMat = new Material(stormLavRibMat) { name = "VortexInk" };
            inkMat.SetColor(BrTintId, new Color(0.40f, 0.105f, 0.59f));
            inkMat.SetColor(BrCoreId, new Color(0.85f, 0.39f, 1.08f));
            inkMat.SetFloat(BrModeId, witchStorm ? 12f : 5f);
            inkMat.renderQueue = (int)RenderQueue.Transparent + 33;
            ownedMats.Add(inkMat);
            for (int i = 0; i < curls.Length; i++)
            {
                float y = 0.55f + i * (witchStorm ? 0.326f : 0.66f);
                float reach = witchStorm ? 0.26f + 0.43f*Scatter(i,41) : 0.18f + 0.055f*i;
                float rise = witchStorm ? 0.82f+0.25f*Scatter(i,52) : 0.72f;
                Mesh mesh = Build3DSweepingHelixRibbonMesh(56, witchStorm ? 0.23f+0.061f*Scatter(i,37) : 0.57f, CycloneRadiusAt(y)+reach,
                    CycloneRadiusAt(y+rise)+reach, y, y+rise, witchStorm ? 0.26f+0.036f*i : 0.12f+0.043f*i, 0.08f);
                ownedMeshes.Add(mesh);
                curls[i] = CreateMeshLayer(root.transform, $"InkCurl_{i}", mesh, inkMat,
                    Vector3.zero, Quaternion.identity, Vector3.one);
            }

            // The first encounter uses individually tumbling leaves in the dynamic mesh below.
            if (!witchStorm)
            {
                PlayStormParticles(root.transform,ownedMats,totalDur,spd,scl);
            }

            if (stage != null)
            {
                stage.TriggerCameraShake(0.10f, totalDur * 0.55f);
                stage.PulseVfxRimAround(stormFoot + Vector3.up * 0.5f, new Color(0.48f, 1.00f, 0.78f, 1f), 6.2f * scl, totalDur * 0.85f, 1.25f);
                stage.PulseCinematicPostFx(0.05f, 0.018f, 0.06f, 0.04f, totalDur * 0.50f);
            }

            using (var leaves = witchStorm ? new WitchGeometry(root.transform,"VFX_TempestLeaves",stormFoot,1f) : null)
            for (float elapsed = 0f; elapsed < totalDur; elapsed += Time.deltaTime)
            {
                float t = elapsed * spd;
                float u = Mathf.Clamp01(elapsed / totalDur);
                float inEnv = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.14f));
                float outEnv = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.24f));
                float env = inEnv * outEnv;
                float reveal = Mathf.Clamp01(u / 0.16f);
                float dissolve = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.72f) / 0.28f));

                // Spin floor tempest seals rapidly!
                floorSealTf.localRotation = Quaternion.Euler(90f, t * 145f, 0f);
                floorSealTf.localScale = new Vector3(sealW * Mathf.Lerp(0.65f, 1.0f, inEnv), sealW * Mathf.Lerp(0.65f, 1.0f, inEnv), 1f);
                floorSealMat.SetFloat(BrCustomTimeId, t);
                floorSealMat.SetFloat(BrAlphaId, witchStorm ? env*0.83f : env);
                floorSealMat.SetVector(BrFadeId, new Vector4(0.1f, 0.1f, dissolve, 6.5f));
                floorSealMat.SetVector(BrExtraId, new Vector4(witchStorm ? 1.68f : 0.75f, 0f, reveal, 2.2f));

                // Spin sculpted 2-layer hand-painted vortex cones!
                float funnelScl = Mathf.Min(scl, 1.10f);
                float wScale = Mathf.Lerp(0.70f, 1.0f, inEnv) * funnelScl * Mathf.Lerp(1f, 1.06f, u);
                if (witchStorm) wScale *= 0.778f;
                float hScale = Mathf.Lerp(0.84f, 1.0f, inEnv) * funnelScl;
                Vector3 swayPos = new Vector3(Mathf.Sin(t * 11f) * 0.06f * env, 0.04f, -0.02f);
                coneOuterTf.localPosition = swayPos;
                coneOuterTf.localRotation = Quaternion.Euler(0f, t * 240f, 0f);
                coneOuterTf.localScale = new Vector3(wScale, hScale, wScale);
                coneOuterMat.SetFloat(BrCustomTimeId, t);
                coneOuterMat.SetFloat(BrAlphaId, env * 0.98f);
                coneOuterMat.SetVector(BrFadeId, new Vector4(0.07f, 0.24f, dissolve, 4f));
                coneOuterMat.SetVector(BrExtraId, new Vector4(0.85f, 1.45f, reveal, 1.7f));

                coneInnerTf.localPosition = swayPos;
                coneInnerTf.localRotation = Quaternion.Euler(0f, t * (witchStorm ? 276f : -340f) + 75f, 0f);
                coneInnerTf.localScale = new Vector3(wScale * 0.78f, hScale * 0.98f, wScale * 0.78f);
                coneInnerMat.SetFloat(BrCustomTimeId, t);
                coneInnerMat.SetFloat(BrAlphaId, env * (witchStorm ? 0.96f : 0.36f));
                coneInnerMat.SetVector(BrFadeId, new Vector4(0.09f, 0.28f, dissolve, 4f));
                coneInnerMat.SetVector(BrExtraId, new Vector4(1.0f, -1.25f, reveal, 5.3f));

                // Orbit the independent ribbons.
                inkMat.SetFloat(BrCustomTimeId, t);
                inkMat.SetFloat(BrAlphaId, env);
                inkMat.SetVector(BrFadeId, new Vector4(-0.14f, 0.20f, dissolve, 4f));
                inkMat.SetVector(BrExtraId, new Vector4(0.7f, 0f, reveal, 3.1f));
                for (int i = 0; i < curls.Length; i++)
                {
                    curls[i].localPosition = swayPos;
                    curls[i].localRotation = Quaternion.Euler(0f, i*139f+t*(310f-16f*i), 0f);
                    curls[i].localScale = new Vector3(wScale, hScale, wScale);
                }
                stormLavRibMat.SetFloat(BrCustomTimeId, t);
                stormLavRibMat.SetFloat(BrAlphaId, env * 0.96f);
                stormLavRibMat.SetVector(BrFadeId, new Vector4(-0.14f, 0.20f, dissolve, 4f));
                stormLavRibMat.SetVector(BrExtraId, new Vector4(0.70f, 0f, reveal, 2.5f));

                stormEmRibMat.SetFloat(BrCustomTimeId, t);
                stormEmRibMat.SetFloat(BrAlphaId, env * 0.94f);
                stormEmRibMat.SetVector(BrFadeId, new Vector4(-0.14f, 0.20f, dissolve, 4f));
                stormEmRibMat.SetVector(BrExtraId, new Vector4(0.70f, 0f, reveal, 6.1f));

                for (int i = 0; i < ribbonCount; i++)
                {
                    stormRibTfs[i].localPosition = swayPos;
                    stormRibTfs[i].localRotation = Quaternion.Euler(0f, stormRibAngles[i] + t * stormRibSpeeds[i], 0f);
                    stormRibTfs[i].localScale = new Vector3(wScale, hScale, wScale);
                }

                if (stage != null)
                {
                    stage.SetDynamicVfxLight(0, stormFoot + new Vector3(0f, 0.48f, -0.75f),
                        new Color(0.32f, 0.98f, 0.68f), 4.6f * env, 9.8f * scl, 0.14f);
                    stage.SetDynamicVfxLight(1, stormFoot + new Vector3(0f, 2.55f, -0.60f),
                        new Color(0.84f, 0.34f, 1.00f), 3.8f * env, 10.5f * scl, 0.14f);
                }

                if (leaves != null) StormLeaves(leaves,t,env,wScale,hScale);
                yield return null;
            }

            if (stage != null)
            {
                stage.ClearDynamicVfxLight(0);
                stage.ClearDynamicVfxLight(1);
            }
            yield return new WaitForSeconds(0.42f);
            for (int i = 0; i < ownedMats.Count; i++) if (ownedMats[i] != null) Destroy(ownedMats[i]);
            for (int i = 0; i < ownedMeshes.Count; i++) if (ownedMeshes[i] != null) Destroy(ownedMeshes[i]);
            if (root != null) Destroy(root);
        }

        private void PlayStormParticles(Transform parent, List<Material> ownedMats, float totalDur, float spd, float scl)
        {
            var leafAtlas      = Resources.Load<Texture2D>("VFX/BossWitch3D/atlas_cursed_leaf_4x1");
            var wispAtlas      = Resources.Load<Texture2D>("VFX/BossWitch3D/atlas_violet_wisp_4x1");
            var shardAtlas     = Resources.Load<Texture2D>("VFX/BossWitch3D/atlas_crystal_shard_4x1");
            var leafMat = CreateAtomicParticleMaterial(leafAtlas, additive: false, (int)RenderQueue.Transparent + 38, ownedMats);
            var leafPs = CreateConfiguredParticleSystem(parent, "PS_StormCursedLeaves3D", new Vector3(0f, 0.18f, 0f), leafMat, out _);
            {
                Configure4x1Sheet(leafPs);
                var m = leafPs.main;
                m.loop = false;
                m.duration = totalDur * 0.80f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.52f, 1.05f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.11f * scl, 0.25f * scl);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.85f, 1.38f, 1.05f, 0.96f),
                    new Color(1.05f, 1.25f, 1.15f, 0.92f));
                m.maxParticles = 156;
                var em = leafPs.emission;
                em.rateOverTime = 44f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.10f / spd, 19) });
                var sh = leafPs.shape;
                sh.shapeType = ParticleSystemShapeType.Cone;
                sh.angle = 26f;
                sh.radius = 0.85f * scl;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var vel = leafPs.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f);
                vel.y = new ParticleSystem.MinMaxCurve(3.85f);
                vel.z = new ParticleSystem.MinMaxCurve(0f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(5.8f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                vel.radial = new ParticleSystem.MinMaxCurve(0.72f);
                var rot = leafPs.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-5.5f, 5.5f);
                ApplyAlphaFadeOverLife(leafPs, 0.10f, 0.72f);
                leafPs.Play();
            }

            // 2E. 110+ Live 3D Swirling Dark-Violet Base Impact Wind Wisps Around the 4 Heroes' Boots!
            var stormWispMat = CreateAtomicParticleMaterial(wispAtlas, additive: true, (int)RenderQueue.Transparent + 39, ownedMats);
            var stormWispPs = CreateConfiguredParticleSystem(parent, "PS_StormBaseWisps3D", new Vector3(0f, 0.24f, 0f), stormWispMat, out _);
            {
                Configure4x1Sheet(stormWispPs);
                var m = stormWispPs.main;
                m.loop = false;
                m.duration = totalDur * 0.78f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.78f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.30f, 0.95f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.36f * scl, 0.78f * scl);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(1.18f, 0.65f, 1.48f, 0.90f),
                    new Color(0.45f, 1.35f, 0.95f, 0.85f));
                m.maxParticles = 115;
                var em = stormWispPs.emission;
                em.rateOverTime = 29f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.12f / spd, 13) });
                var sh = stormWispPs.shape;
                sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = 1.45f * scl;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var vel = stormWispPs.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f);
                vel.y = new ParticleSystem.MinMaxCurve(1.65f);
                vel.z = new ParticleSystem.MinMaxCurve(0f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(6.4f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                vel.radial = new ParticleSystem.MinMaxCurve(-0.35f);
                var rot = stormWispPs.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-5.0f, 5.0f);
                ApplyAlphaFadeOverLife(stormWispPs, 0.12f, 0.68f);
                stormWispPs.Play();
            }

            // 2F. 120+ Live 3D Faceted Amethyst & Emerald Crystal Shards!
            var stormShardMat = CreateAtomicParticleMaterial(shardAtlas, additive: true, (int)RenderQueue.Transparent + 40, ownedMats);
            var stormShardPs = CreateConfiguredParticleSystem(parent, "PS_StormCrystalShards3D", new Vector3(0f, 0.65f, -0.08f), stormShardMat, out _);
            {
                Configure4x1Sheet(stormShardPs);
                var m = stormShardPs.main;
                m.loop = false;
                m.duration = totalDur * 0.78f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.8f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.10f * scl, 0.23f * scl);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(1.18f, 0.48f, 1.88f, 0.96f),
                    new Color(0.38f, 1.38f, 0.92f, 0.94f));
                m.maxParticles = 128;
                var em = stormShardPs.emission;
                em.rateOverTime = 64f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.14f / spd, 42) });
                var sh = stormShardPs.shape;
                sh.shapeType = ParticleSystemShapeType.Sphere;
                sh.radius = 1.35f * scl;
                var rot = stormShardPs.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-5.0f, 5.0f);
                ApplyAlphaFadeOverLife(stormShardPs, 0.08f, 0.72f);
                stormShardPs.Play();
            }
        }

        private IEnumerator PlayDarkStormPerTargetHitSparksRoutine(
            Vector3 footWorldPos, Vector3 centerWorldPos, float scl, float spd)
        {
            var go = new GameObject("VFX_DarkStormTargetSparks");
            go.transform.position = centerWorldPos + new Vector3(0f, 0.06f, -0.14f);
            var ps = CreateConfiguredParticleSystem(go.transform, "PS_TargetHitSparks", Vector3.zero, _sparkStreakParticleMat, out var psr);
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 1.45f;
            psr.velocityScale = 0.09f;
            var m = ps.main;
            m.loop = false;
            m.duration = 0.55f / spd;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.072f);
            m.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.28f, 1.28f, 0.80f, 0.92f),
                new Color(1.12f, 0.40f, 1.82f, 0.92f));
            m.maxParticles = 28;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.14f / spd, 12),
                new ParticleSystem.Burst(0.34f / spd, 10),
            });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.22f * scl;
            ApplyAlphaFadeOverLife(ps, 0.08f, 0.70f);
            ps.Play();

            yield return new WaitForSeconds(0.95f / spd);
            if (go != null) Destroy(go);
        }

        // =========================================================================
        // 3D PROCEDURAL GEOMETRY BUILDERS (Real-Time Ribbons, Curves, Cones & Lances)
        // =========================================================================

        /// <summary>
        /// Builds a true 3D helical sweeping ribbon wrapping cleanly behind & in front of characters.
        /// uv.x = 0..1 along ribbon length (head->tail), uv.y = 0..1 across width.
        /// </summary>
        public static Mesh Build3DSweepingHelixRibbonMesh(
            int segs, float turns, float rStart, float rEnd, float yStart, float yEnd, float wStart, float wEnd, bool crescent = false)
        {
            int count = segs + 1;
            var verts = new Vector3[count * 2];
            var norms = new Vector3[count * 2];
            var uvs = new Vector2[count * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i < count; i++)
            {
                float u = i / (float)segs;
                float ang = u * turns * Mathf.PI * 2f;
                float r = Mathf.Lerp(rStart, rEnd, u);
                float y = Mathf.Lerp(yStart, yEnd, u);
                if (crescent) y += Mathf.Sin(5.4f*u)*0.054f;
                float halfW = Mathf.Lerp(wStart, wEnd, u) * 0.5f * Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI * 0.92f + 0.12f);

                Vector3 pos = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                // A shallow outward-facing blade has a readable width at both limbs.
                Vector3 upTilt = crescent ? radial*0.91f + Vector3.down*0.41f
                    : (Vector3.up * 0.82f + radial * 0.34f).normalized;

                verts[i * 2]     = pos - upTilt * halfW;
                verts[i * 2 + 1] = pos + upTilt * halfW;
                norms[i * 2]     = radial;
                norms[i * 2 + 1] = radial;
                uvs[i * 2]       = new Vector2(u, 0f);
                uvs[i * 2 + 1]   = new Vector2(u, 1f);
            }

            for (int i = 0; i < segs; i++)
            {
                int b = i * 2;
                int t = i * 6;
                tris[t]     = b;     tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
            }

            var mesh = new Mesh { name = "HD2D_BossHelixRibbon3D" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            return mesh;
        }

        /// <summary>
        /// Builds a smooth quadratic 3D Bezier sweeping energy stream (e.g. outer arena -> Boss palm!).
        /// uv.x = 0 (outer start) -> 1 (palm absorption tip), uv.y = 0..1 across width.
        /// </summary>
        public static Mesh Build3DInwardStreamRibbonMesh(int segs, Vector3 p0, Vector3 p1, Vector3 p2, float width)
        {
            int count = segs + 1;
            var verts = new Vector3[count * 2];
            var norms = new Vector3[count * 2];
            var uvs = new Vector2[count * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i < count; i++)
            {
                float u = i / (float)segs;
                float inv = 1f - u;
                Vector3 pos = inv * inv * p0 + 2f * inv * u * p1 + u * u * p2;
                Vector3 tan = (2f * inv * (p1 - p0) + 2f * u * (p2 - p1)).normalized;
                Vector3 side = Vector3.Cross(tan, Vector3.forward);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.up;
                side.Normalize();

                float taper = Mathf.Lerp(0.35f, 1.0f, Mathf.Sin(u * Mathf.PI)) * Mathf.Lerp(1.15f, 0.55f, u);
                float halfW = width * 0.5f * taper;

                verts[i * 2]     = pos - side * halfW;
                verts[i * 2 + 1] = pos + side * halfW;
                norms[i * 2]     = -Vector3.forward;
                norms[i * 2 + 1] = -Vector3.forward;
                uvs[i * 2]       = new Vector2(u, 0f);
                uvs[i * 2 + 1]   = new Vector2(u, 1f);
            }

            for (int i = 0; i < segs; i++)
            {
                int b = i * 2;
                int t = i * 6;
                tris[t]     = b;     tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
            }

            var mesh = new Mesh { name = "HD2D_BossInwardStream3D" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            return mesh;
        }

        private static Mesh Build3DSculptedCycloneConeMesh(int radSegs, int hSegs, float bottomR, float topR, float height, bool witchStorm = false)
        {
            int cols = radSegs + 1;
            int rows = hSegs + 1;
            var verts = new Vector3[cols * rows];
            var norms = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var tris = new int[radSegs * hSegs * 6];

            for (int y = 0; y < rows; y++)
            {
                float v = y / (float)hSegs;
                float groundFlare = Mathf.Exp(-v * 7.2f) * CycloneGroundFlare;
                float baseR = Mathf.Lerp(bottomR, topR, Mathf.Pow(v, CycloneTaper)) + groundFlare;
                float swayX = Mathf.Sin(v * Mathf.PI * 1.45f) * 0.16f * v;
                float swayZ = Mathf.Cos(v * Mathf.PI * 1.15f) * 0.08f * v;
                float py = v * height;

                for (int x = 0; x < cols; x++)
                {
                    float u = x / (float)radSegs;
                    float ang = u * Mathf.PI * 2f;
                    // Two raised wind crests share the shader's helical pitch.
                    float phase = ang * 2f - v * (5.8f * Mathf.PI * 2f);
                    float ridge = 0.91f + 0.19f * Mathf.Cos(phase) + 0.08f * Mathf.Sin(2f * phase)
                        + 0.09f * Mathf.Cos(ang * 3f - v * 12f);
                    if (witchStorm)
                    {
                        // Keep the pitch in sync with the mode 9 wind shader.
                        phase = ang*3f - v*(8.8f-2.64f*v)*2f*Mathf.PI;
                        ridge = 0.844f + 0.144f*Mathf.Cos(phase) + 0.054f*Mathf.Sin(phase*2f)
                            + 0.047f*Mathf.Cos(ang*2f-v*16f);
                    }
                    float r = baseR * ridge;
                    float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                    int idx = y * cols + x;
                    verts[idx] = new Vector3(swayX + ca * r, py, swayZ + sa * r);
                    norms[idx] = new Vector3(ca, 0.25f, sa).normalized;
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int t = 0;
            for (int y = 0; y < hSegs; y++)
            {
                for (int x = 0; x < radSegs; x++)
                {
                    int i0 = y * cols + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + cols;
                    int i3 = i2 + 1;
                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }

            var mesh = new Mesh { name = "HD2D_BossCycloneCone3D" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            return mesh;
        }
    }
}
