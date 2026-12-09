using System;
using System.Collections;
using System.Collections.Generic;
using RainbowEngine.Unity.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// T-010b Pure Config-Driven Multi-Pack HD-2D Battle VFX System:
    /// - Set A ("pixelfx"): Classic 2D Pixel Art Sprite Sheets (patch-gg/pixelfx, MIT)
    /// - Set B ("codex"):   3D-Projected Bayer-Dithered HD-2D Spectacle (888wing/pixel-vfx-codex, MIT)
    ///
    /// Layering & 3D Depth Architecture:
    /// 1. Camera-ray aligned Back & Front passes with perspective scale compensation (0px parallax tear).
    /// 2. Back wrap layer uses ZTest=LEqual so the AlphaTest combatant stands cleanly in front of Back,
    ///    and baked pixels are strictly y <= feet so nothing behind the target clips under the floor.
    /// 3. Front pass uses custom URP shader with ZTest=Always + per-target Z-sorted RenderQueue so
    ///    front impacts, bolts, meteors, and ground magic rings NEVER get sliced horizontally by the 3D floor!
    /// 4. Companion floor impact light ring, URP Point Light, and data-driven 3D HDR pixel sparks.
    /// </summary>
    public sealed class HD2DBattleVfxSystem : MonoBehaviour
    {
        public const string PackPixelFx = "pixelfx";
        public const string PackCodex = "codex";
        public const string PackOctopath = "octopath";
        private const string PrefKeyActivePack = "RC_BattleVfxPack";

        private static string _activePackId;

        public static string ActiveVfxPackId
        {
            get
            {
                if (string.IsNullOrEmpty(_activePackId))
                {
                    _activePackId = PlayerPrefs.GetString(PrefKeyActivePack, PackPixelFx);
                    if (_activePackId != PackPixelFx && _activePackId != PackCodex && _activePackId != PackOctopath)
                        _activePackId = PackPixelFx;
                }
                return _activePackId;
            }
            set
            {
                string norm = PackPixelFx;
                if (string.Equals(value, PackOctopath, StringComparison.OrdinalIgnoreCase)) norm = PackOctopath;
                else if (string.Equals(value, PackCodex, StringComparison.OrdinalIgnoreCase)) norm = PackCodex;
                _activePackId = norm;
                PlayerPrefs.SetString(PrefKeyActivePack, norm);
                PlayerPrefs.Save();
            }
        }

        public static string CycleNextPackId(string current)
        {
            if (string.Equals(current, PackOctopath, StringComparison.OrdinalIgnoreCase)) return PackPixelFx;
            if (string.Equals(current, PackPixelFx, StringComparison.OrdinalIgnoreCase)) return PackCodex;
            return PackOctopath;
        }

        public static string GetPackResourceFolder(string packId)
        {
            if (string.Equals(packId, PackOctopath, StringComparison.OrdinalIgnoreCase)) return "VFX/Flipbooks_Octopath";
            if (string.Equals(packId, PackCodex, StringComparison.OrdinalIgnoreCase)) return "VFX/Flipbooks_Codex";
            return "VFX/Flipbooks";
        }

        public static string GetPackDisplayName(string packId)
        {
            if (string.Equals(packId, PackOctopath, StringComparison.OrdinalIgnoreCase)) return "套C·Effekseer 3D";
            if (string.Equals(packId, PackCodex, StringComparison.OrdinalIgnoreCase)) return "套B·Codex";
            return "套A·经典像素";
        }

        public static Color GetAccentColorForKey(string vfxKey)
        {
            string k = string.IsNullOrWhiteSpace(vfxKey) ? "slash" : vfxKey.Trim().ToLowerInvariant();
            switch (k)
            {
                case "fire": case "fire_ring": case "meteor": case "explosion": return new Color(1.0f, 0.48f, 0.14f);
                case "buff_atk": return new Color(1.0f, 0.36f, 0.18f);
                case "dark_fire": case "dark": return new Color(0.76f, 0.24f, 1.0f);
                case "thunder": case "thunder_slash": return new Color(0.55f, 0.86f, 1.0f);
                case "ice": case "defend": return new Color(0.40f, 0.88f, 1.0f);
                case "storm": case "heal": return new Color(0.36f, 1.0f, 0.68f);
                case "holy": case "crit_slash": return new Color(1.0f, 0.88f, 0.36f);
                default: return new Color(0.65f, 0.90f, 1.0f);
            }
        }

        [Serializable]
        private sealed class PixelFxMeta
        {
            public string key;
            public string pack;
            public string sourceId;
            public string layerMode = "front";
            public float fps = 24f;
            public bool loop;
            public int frames = 6;
            public int columns = 6;
            public int rows = 1;
            public int frameW = 64;
            public int frameH = 64;
            public float pivotX = 0.5f;
            public float pivotY = 0.5f;
            public bool hasBack;
            public bool hasGlow;
            public bool hasBackGlow;
            public float worldHeight = 2.0f;
            public float targetRefHeight = 1.0f;
            public float targetFitStrength = 0.60f;
            public float minFitScale = 0.75f;
            public float maxFitScale = 1.65f;
            public string anchorMode = "feet";
            public bool defaultFlipX;
            public float[] lightColor;
            public float lightIntensity = 6.0f;
            public float hdrGlowBoost = 2.4f;
            public float hitTime = 0.08f;
            public float hitstop = 0f;
            public int sparkCount = 9;
            public float sparkGravity = 1.15f;
            public float sparkSpeedMin = 2.0f;
            public float sparkSpeedMax = 4.8f;
            public string sparkShape = "Sphere";
        }

        private sealed class FlipbookAsset
        {
            public Texture2D FrontColor;
            public Texture2D FrontGlow;
            public Texture2D BackColor;
            public Texture2D BackGlow;
            public int Frames;
            public int Columns;
            public int Rows;
            public int FrameW;
            public int FrameH;
            public float PivotX;
            public float PivotY;
            public float Fps;
            public float WorldHeight;
            public float TargetRefHeight = 1.0f;
            public float TargetFitStrength = 0.60f;
            public float MinFitScale = 0.75f;
            public float MaxFitScale = 1.65f;
            public bool AnchorAtCenter;
            public bool DefaultFlipX;
            public Color LightColor;
            public float LightIntensity;
            public float HdrGlowBoost;
            public bool IsPixelFx;
            public Color FallbackHdrTint;
            public int SparkCount;
            public float SparkGravity;
            public float SparkSpeedMin;
            public float SparkSpeedMax;
            public string SparkShape;
        }

        private readonly Dictionary<string, FlipbookAsset> _cacheByPackKey = new Dictionary<string, FlipbookAsset>(StringComparer.OrdinalIgnoreCase);
        private Material _particleMat;
        private Mesh _quadMesh;
        private Shader _vfxBillboardShader;
        private HD2DEffekseerVfxPlayer _effekseerPlayer;

        private HD2DEffekseerVfxPlayer GetSetCPlayer()
        {
            if (_effekseerPlayer == null)
            {
                _effekseerPlayer = GetComponent<HD2DEffekseerVfxPlayer>();
                if (_effekseerPlayer == null) _effekseerPlayer = gameObject.AddComponent<HD2DEffekseerVfxPlayer>();
            }
            return _effekseerPlayer;
        }

        public Coroutine PlayUltimateChargeAura(Vector3 casterFootPos, string vfxKey, float duration, float casterWorldHeight = 1.0f)
        {
            return GetSetCPlayer().PlayUltimateChargeAura(casterFootPos, GetAccentColorForKey(vfxKey), duration, casterWorldHeight);
        }

        /// <summary>
        /// Directional HDR pixel spark burst sprayed away from physical/elemental impact on HitTime.
        /// Adds crisp arcade impact punch even on basic strikes without cluttering character readability.
        /// </summary>
        public void SpawnHitImpactSparks(Vector3 centerWorldPos, Color accentCol, bool isCrit, bool pushRight)
        {
            EnsureSharedResources();
            var go = new GameObject("BattleImpactSparks");
            go.transform.SetParent(transform, false);
            go.transform.position = centerWorldPos + new Vector3(0f, 0.04f, -0.18f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(isCrit ? 0.22f : 0.16f, isCrit ? 0.38f : 0.26f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(isCrit ? 2.8f : 1.9f, isCrit ? 5.6f : 3.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(isCrit ? 0.068f : 0.052f, isCrit ? 0.140f : 0.105f);
            main.gravityModifier = 0.65f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            Color hdrSpark = Color.Lerp(accentCol, new Color(1.0f, 0.96f, 0.78f), isCrit ? 0.62f : 0.44f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(hdrSpark.r * 2.35f, hdrSpark.g * 2.35f, hdrSpark.b * 2.35f, 1f),
                new Color(2.6f, 2.5f, 2.2f, 1f));
            main.maxParticles = isCrit ? 28 : 16;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(isCrit ? 24 : 14)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = isCrit ? 48f : 36f;
            shape.radius = 0.10f;
            // Spray away from the incoming blow direction!
            go.transform.rotation = Quaternion.Euler(-16f, pushRight ? 90f : -90f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _particleMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;

            ps.Play();
            Destroy(go, 0.55f);
        }

        /// <summary>
        /// Subtle warm-sandstone pixel floor dust kick on melee dash launch, jump-slam landing, or KO collapse.
        /// </summary>
        public void SpawnFloorDustPuff(Vector3 footWorldPos, float scale = 1f, bool kickRight = true)
        {
            EnsureSharedResources();
            var go = new GameObject("BattleFloorDust");
            go.transform.SetParent(transform, false);
            go.transform.position = footWorldPos + new Vector3(0f, 0.05f, -0.06f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.22f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f * scale, 1.45f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f * scale, 0.105f * scale);
            main.gravityModifier = -0.08f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.92f, 0.86f, 0.74f, 0.65f),
                new Color(0.76f, 0.72f, 0.64f, 0.45f));
            main.maxParticles = 12;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(Mathf.RoundToInt(7 * scale), 4, 12)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 52f;
            shape.radius = 0.14f * scale;
            go.transform.rotation = Quaternion.Euler(-24f, kickRight ? 90f : -90f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.75f, 1f, 0f));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _particleMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;

            ps.Play();
            Destroy(go, 0.55f);
        }

        /// <summary>
        /// Issue #49: HD-2D pixel-fragment rising dissolve burst paired with NeoPixelSpriteLit._DissolveAmt.
        /// Spawns crisp square body-tinted pixel fragments + luminous ember sparks drifting upward as the monster vaporizes.
        /// </summary>
        public void SpawnMonsterDissolveEmbers(
            Vector3 centerWorldPos,
            float width,
            float height,
            Color bodyColor,
            Color emberColor,
            bool isCritKill,
            bool isBoss,
            float speedScale)
        {
            EnsureSharedResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float emitDur = (isBoss ? 0.54f : 0.40f) / spd;
            float w = Mathf.Clamp(width, 0.55f, 2.2f);
            float h = Mathf.Clamp(height, 0.65f, 2.2f);

            // Layer 1: Crisp body-tinted + charred pixel fragments drifting upward from the sprite silhouette
            var fragGo = new GameObject("BattleDissolvePixelFragments");
            fragGo.transform.SetParent(transform, false);
            fragGo.transform.position = centerWorldPos + new Vector3(0f, -h * 0.08f, -0.10f);

            var fragPs = fragGo.AddComponent<ParticleSystem>();
            fragPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var fMain = fragPs.main;
            fMain.duration = emitDur;
            fMain.loop = false;
            fMain.startLifetime = new ParticleSystem.MinMaxCurve(0.42f / spd, 0.78f / spd);
            fMain.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.35f);
            fMain.startSize = new ParticleSystem.MinMaxCurve(0.052f, isBoss ? 0.115f : 0.092f);
            fMain.gravityModifier = -0.34f;
            fMain.simulationSpace = ParticleSystemSimulationSpace.World;
            Color bodyBright = new Color(
                Mathf.Clamp(bodyColor.r * 1.25f + 0.12f, 0.2f, 1.4f),
                Mathf.Clamp(bodyColor.g * 1.25f + 0.12f, 0.2f, 1.4f),
                Mathf.Clamp(bodyColor.b * 1.25f + 0.12f, 0.2f, 1.4f),
                0.96f);
            Color hdrEmber = new Color(emberColor.r * 2.0f, emberColor.g * 2.0f, emberColor.b * 2.0f, 1f);
            fMain.startColor = new ParticleSystem.MinMaxGradient(bodyBright, hdrEmber);
            int fragCount = isBoss ? 56 : (isCritKill ? 44 : 32);
            fMain.maxParticles = fragCount + 12;

            var fEmit = fragPs.emission;
            fEmit.rateOverTime = fragCount / Mathf.Max(0.12f, emitDur);
            fEmit.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.02f / spd, (short)(fragCount / 3)),
                new ParticleSystem.Burst(emitDur * 0.45f, (short)(fragCount / 3)),
            });

            var fShape = fragPs.shape;
            fShape.shapeType = ParticleSystemShapeType.Box;
            fShape.scale = new Vector3(w * 0.78f, h * 0.82f, 0.12f);

            var fVel = fragPs.velocityOverLifetime;
            fVel.enabled = true;
            fVel.y = new ParticleSystem.MinMaxCurve(0.75f, 1.85f);

            var fNoise = fragPs.noise;
            fNoise.enabled = true;
            fNoise.strength = 0.42f;
            fNoise.frequency = 1.6f;

            var fSize = fragPs.sizeOverLifetime;
            fSize.enabled = true;
            fSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var fRen = fragGo.GetComponent<ParticleSystemRenderer>();
            fRen.renderMode = ParticleSystemRenderMode.Billboard;
            fRen.sharedMaterial = _particleMat;
            fRen.shadowCastingMode = ShadowCastingMode.Off;
            fragPs.Play();
            Destroy(fragGo, emitDur + 0.95f / spd);

            // Layer 2: Luminous HDR golden/violet ascension sparks for crisp HD-2D finish
            var sparkGo = new GameObject("BattleDissolveEmberSparks");
            sparkGo.transform.SetParent(transform, false);
            sparkGo.transform.position = centerWorldPos + new Vector3(0f, 0f, -0.14f);

            var sparkPs = sparkGo.AddComponent<ParticleSystem>();
            sparkPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sMain = sparkPs.main;
            sMain.duration = emitDur;
            sMain.loop = false;
            sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.32f / spd, 0.64f / spd);
            sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.95f, isCritKill ? 2.8f : 2.1f);
            sMain.startSize = new ParticleSystem.MinMaxCurve(0.036f, isCritKill ? 0.088f : 0.068f);
            sMain.gravityModifier = -0.52f;
            sMain.simulationSpace = ParticleSystemSimulationSpace.World;
            sMain.startColor = new ParticleSystem.MinMaxGradient(hdrEmber, new Color(2.6f, 2.4f, 1.8f, 1f));
            int sparkCount = isBoss ? 38 : (isCritKill ? 30 : 20);
            sMain.maxParticles = sparkCount + 8;

            var sEmit = sparkPs.emission;
            sEmit.rateOverTime = sparkCount / Mathf.Max(0.12f, emitDur);
            if (isCritKill || isBoss)
            {
                sEmit.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(isBoss ? 18 : 14)) });
            }

            var sShape = sparkPs.shape;
            sShape.shapeType = ParticleSystemShapeType.Box;
            sShape.scale = new Vector3(w * 0.64f, h * 0.72f, 0.10f);

            var sSize = sparkPs.sizeOverLifetime;
            sSize.enabled = true;
            sSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var sRen = sparkGo.GetComponent<ParticleSystemRenderer>();
            sRen.renderMode = ParticleSystemRenderMode.Billboard;
            sRen.sharedMaterial = _particleMat;
            sRen.shadowCastingMode = ShadowCastingMode.Off;
            sparkPs.Play();
            Destroy(sparkGo, emitDur + 0.85f / spd);
        }

        /// <summary>
        /// Issue #49: Crisp HD-2D ranged energy bolt / arrow flight for CasterRanged monsters
        /// so mages, witches, priests, and archers launch distinct projectiles instead of running into melee.
        /// </summary>
        public IEnumerator PlayArchetypeProjectileRoutine(
            Vector3 fromWorldPos,
            Vector3 toWorldPos,
            Color projColor,
            bool isArrow,
            float speedScale,
            HD2DBattleStage stage = null)
        {
            EnsureSharedResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float flightDur = (isArrow ? 0.165f : 0.235f) / spd;

            var root = new GameObject(isArrow ? "BattleArchetypeArrow" : "BattleArchetypeOrb");
            root.transform.SetParent(transform, false);
            root.transform.position = fromWorldPos + new Vector3(0f, 0f, -0.14f);

            // Core glowing pixel quad (elongated streak for arrow, compact diamond orb for arcane caster)
            var coreGo = new GameObject("Core");
            coreGo.transform.SetParent(root.transform, false);
            var mf = coreGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _quadMesh;
            var mr = coreGo.AddComponent<MeshRenderer>();
            var coreMat = new Material(_vfxBillboardShader != null
                ? _vfxBillboardShader
                : (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default")));
            coreMat.SetColor("_BaseColor", new Color(projColor.r * 2.5f, projColor.g * 2.5f, projColor.b * 2.5f, 1f));
            coreMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            coreMat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (coreMat.HasProperty("_ZTest")) coreMat.SetFloat("_ZTest", (float)CompareFunction.Always);
            if (coreMat.HasProperty("_ZWrite")) coreMat.SetFloat("_ZWrite", 0f);
            coreMat.renderQueue = (int)RenderQueue.Transparent + 30;
            mr.sharedMaterial = coreMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (isArrow)
            {
                coreGo.transform.localScale = new Vector3(0.72f, 0.085f, 1f);
            }
            else
            {
                coreGo.transform.localScale = new Vector3(0.28f, 0.28f, 1f);
                coreGo.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }

            // Trailing pixel spark ribbon following projectile flight
            var ps = root.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = flightDur + 0.08f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.11f / spd, 0.22f / spd);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(isArrow ? 0.042f : 0.062f, isArrow ? 0.074f : 0.115f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(projColor.r * 2.3f, projColor.g * 2.3f, projColor.b * 2.3f, 1f),
                new Color(2.4f, 2.4f, 2.2f, 0.95f));
            main.maxParticles = 32;
            var em = ps.emission;
            em.rateOverTime = 95f * spd;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = isArrow ? 0.03f : 0.07f;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var psr = root.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _particleMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();

            if (stage != null)
            {
                stage.PulseVfxLight(fromWorldPos, projColor, 7.5f, 5.2f, flightDur + 0.15f / spd);
            }

            Vector3 startP = fromWorldPos + new Vector3(0f, 0f, -0.14f);
            Vector3 endP = toWorldPos + new Vector3(0f, 0f, -0.14f);
            float arcLift = isArrow ? 0.22f : 0.16f;
            float t = 0f;
            while (t < flightDur)
            {
                float u = Mathf.Clamp01(t / flightDur);
                Vector3 prev = root.transform.position;
                Vector3 next = Vector3.Lerp(startP, endP, isArrow ? u : Mathf.SmoothStep(0f, 1f, u));
                next.y += Mathf.Sin(u * Mathf.PI) * arcLift;
                root.transform.position = next;
                if (isArrow)
                {
                    Vector3 d = next - prev;
                    if (d.sqrMagnitude > 0.00001f)
                    {
                        float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                        coreGo.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
                    }
                }
                else
                {
                    float pulse = 0.26f + Mathf.Sin(u * Mathf.PI * 3f) * 0.055f;
                    coreGo.transform.localScale = new Vector3(pulse, pulse, 1f);
                    coreGo.transform.Rotate(0f, 0f, 480f * Time.deltaTime);
                }
                t += Time.deltaTime;
                yield return null;
            }

            root.transform.position = endP;
            if (mr != null) mr.enabled = false;
            em.rateOverTime = 0f;
            Destroy(coreMat);
            Destroy(root, 0.28f / spd);
        }

        /// <summary>
        /// Issue #49: HeavySlam seismic floor dust & pixel debris burst when giants/treants/armored foes land.
        /// </summary>
        public void SpawnHeavyShockwaveRing(Vector3 footWorldPos, Color accentCol, float scale = 1.0f)
        {
            EnsureSharedResources();
            SpawnFloorDustPuff(footWorldPos, 1.45f * scale, true);
            SpawnFloorDustPuff(footWorldPos, 1.45f * scale, false);

            var go = new GameObject("BattleHeavyShockwave");
            go.transform.SetParent(transform, false);
            go.transform.position = footWorldPos + new Vector3(0f, 0.06f, -0.06f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f * scale, 4.4f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.065f * scale, 0.130f * scale);
            main.gravityModifier = 0.85f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            Color dustyGold = Color.Lerp(accentCol, new Color(0.95f, 0.84f, 0.62f, 1f), 0.58f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(dustyGold.r * 1.85f, dustyGold.g * 1.85f, dustyGold.b * 1.85f, 1f),
                new Color(0.76f, 0.68f, 0.56f, 0.90f));
            main.maxParticles = 24;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.28f * scale;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _particleMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            Destroy(go, 0.65f);
        }

        /// <summary>
        /// Universal target-body-size adaptation formula shared identically by 3D Battle Stage & Editor Studio Preview.
        /// </summary>
        public static float ComputeTargetFitMultiplier(
            float targetWorldHeight,
            float refHeight = 1.0f,
            float fitStrength = 0.60f,
            float minFit = 0.75f,
            float maxFit = 1.65f)
        {
            if (targetWorldHeight <= 0.05f || fitStrength <= 0.001f) return 1f;
            float ratio = targetWorldHeight / Mathf.Max(0.25f, refHeight);
            float mult = Mathf.Pow(Mathf.Max(0.2f, ratio), Mathf.Clamp01(fitStrength));
            float lo = Mathf.Max(0.25f, minFit);
            float hi = Mathf.Max(lo, maxFit);
            return Mathf.Clamp(mult, lo, hi);
        }

        public Coroutine PlayEffectByKey(
            string vfxKey, Vector3 footWorldPos, Vector3 centerWorldPos,
            bool reverseDirection, float scaleMultiplier = 1f, float speedScale = 1f,
            float targetWorldHeight = 0f, string packIdOverride = null)
        {
            string key = string.IsNullOrWhiteSpace(vfxKey) ? "slash" : vfxKey.Trim().ToLowerInvariant();
            string packId = string.IsNullOrWhiteSpace(packIdOverride) ? ActiveVfxPackId : packIdOverride;
            if (string.Equals(packId, PackOctopath, StringComparison.OrdinalIgnoreCase))
            {
                return GetSetCPlayer().PlayEffect(
                    key, footWorldPos, centerWorldPos, reverseDirection,
                    Mathf.Clamp(scaleMultiplier, 0.35f, 3.0f), Mathf.Max(0.5f, speedScale), targetWorldHeight);
            }
            return StartCoroutine(PlayEffectRoutine(packId, key, footWorldPos, centerWorldPos, reverseDirection,
                Mathf.Clamp(scaleMultiplier, 0.35f, 3.0f), Mathf.Max(0.5f, speedScale), targetWorldHeight));
        }

        public float GetEffectDurationByKey(string vfxKey, string packIdOverride = null)
        {
            string key = string.IsNullOrWhiteSpace(vfxKey) ? "slash" : vfxKey.Trim().ToLowerInvariant();
            string packId = string.IsNullOrWhiteSpace(packIdOverride) ? ActiveVfxPackId : packIdOverride;
            if (string.Equals(packId, PackOctopath, StringComparison.OrdinalIgnoreCase))
            {
                return GetSetCPlayer().GetDurationForKey(key);
            }
            var asset = GetOrLoadAsset(packId, key);
            return asset.Frames / Mathf.Max(6f, asset.Fps);
        }

        private IEnumerator PlayEffectRoutine(
            string packId, string key, Vector3 footWorldPos, Vector3 centerWorldPos,
            bool reverseDirection, float scaleMultiplier, float speedScale, float targetWorldHeight)
        {
            EnsureSharedResources();
            var asset = GetOrLoadAsset(packId, key);

            float duration = (asset.Frames / Mathf.Max(6f, asset.Fps)) / speedScale;
            bool flipX = reverseDirection ? !asset.DefaultFlipX : asset.DefaultFlipX;

            Vector3 anchor = asset.AnchorAtCenter ? centerWorldPos : footWorldPos;
            var root = new GameObject($"BattleVFX_{packId}_{key}");
            root.transform.SetParent(transform, false);
            root.transform.position = anchor;

            float aspect = asset.FrameH > 0 ? (float)asset.FrameW / asset.FrameH : 1f;
            float targetFit = ComputeTargetFitMultiplier(
                targetWorldHeight, asset.TargetRefHeight, asset.TargetFitStrength, asset.MinFitScale, asset.MaxFitScale);
            float worldH = asset.WorldHeight * scaleMultiplier * targetFit;
            float worldW = worldH * aspect;

            // Offset quad so the exact sprite pivot (pivotX, pivotY from top-left) sits dead-on anchor!
            float pxLocal = (flipX ? (0.5f - asset.PivotX) : (asset.PivotX - 0.5f)) * worldW;
            float pyLocal = (0.5f - asset.PivotY) * worldH;
            Vector3 quadLocalOffset = new Vector3(-pxLocal, -pyLocal, 0f);

            var animatedMats = new List<Material>(4);
            var glowMats = new List<Material>(2);

            // Align strictly along camera-to-anchor ray so Back & Front layers project to identical screen pixels (zero tear!)
            Quaternion billboardTilt = Quaternion.Euler(18f, 0f, 0f);
            Camera cam = Camera.main;
            Vector3 toCam = new Vector3(0f, 0.32f, -0.95f).normalized;
            float camDist = 12.2f;
            if (cam != null)
            {
                Vector3 delta = cam.transform.position - anchor;
                if (delta.sqrMagnitude > 0.25f)
                {
                    camDist = delta.magnitude;
                    toCam = delta / camDist;
                }
            }

            // Back-to-front RenderQueue sort bias across staggered combat rows (larger Z = farther back -> lower queue)
            int depthBias = Mathf.Clamp(Mathf.RoundToInt((2.0f - anchor.z) * 3.0f), 0, 12);
            const float backRayDist = 0.16f;
            const float frontRayDist = 0.22f;
            float backPerspScale = (camDist + backRayDist) / Mathf.Max(1f, camDist);
            float frontPerspScale = (camDist - frontRayDist) / Mathf.Max(1f, camDist);

            // Layer 0 (Floor Ground Glow Pulse): flat on the stone floor under target's feet (never clips!)
            Material floorGlowMat = SpawnFloorImpactGlow(root.transform, footWorldPos - anchor, asset.LightColor,
                Mathf.Clamp(worldW * 0.72f, 0.9f, 2.8f), (int)RenderQueue.Transparent + 1);

            // Layer A (Wrap-around Back Pass behind AlphaTest combatant): ZTest = LEqual (4)
            if (asset.BackColor != null)
            {
                Vector3 pos = -toCam * backRayDist + (billboardTilt * quadLocalOffset) * backPerspScale;
                var mat = SpawnFlipbookQuad(root.transform, "BackColor", asset.BackColor, false,
                    Color.white, worldW * backPerspScale, worldH * backPerspScale, billboardTilt, pos,
                    (int)RenderQueue.Transparent + 2 + depthBias, CompareFunction.LessEqual);
                animatedMats.Add(mat);
            }
            if (asset.BackGlow != null)
            {
                Vector3 pos = -toCam * (backRayDist - 0.02f) + (billboardTilt * quadLocalOffset) * backPerspScale;
                Color hdr = new Color(asset.HdrGlowBoost, asset.HdrGlowBoost, asset.HdrGlowBoost, 1f);
                var mat = SpawnFlipbookQuad(root.transform, "BackGlow", asset.BackGlow, true,
                    hdr, worldW * backPerspScale, worldH * backPerspScale, billboardTilt, pos,
                    (int)RenderQueue.Transparent + 3 + depthBias, CompareFunction.LessEqual);
                animatedMats.Add(mat);
                glowMats.Add(mat);
            }

            // Layer B (Front Pass in front of combatant): ZTest = Always (8) -> ZERO 3D floor slicing!
            Color frontTint = asset.IsPixelFx ? Color.white : asset.FallbackHdrTint;
            Vector3 frontPos = toCam * frontRayDist + (billboardTilt * quadLocalOffset) * frontPerspScale;
            var frontMat = SpawnFlipbookQuad(root.transform, "FrontColor", asset.FrontColor, !asset.IsPixelFx,
                frontTint, worldW * frontPerspScale, worldH * frontPerspScale, billboardTilt, frontPos,
                (int)RenderQueue.Transparent + 16 + depthBias, CompareFunction.Always);
            animatedMats.Add(frontMat);

            if (asset.FrontGlow != null)
            {
                Vector3 frontGlowPos = toCam * (frontRayDist + 0.02f) + (billboardTilt * quadLocalOffset) * frontPerspScale;
                Color hdr = new Color(asset.HdrGlowBoost, asset.HdrGlowBoost, asset.HdrGlowBoost, 1f);
                var mat = SpawnFlipbookQuad(root.transform, "FrontGlow", asset.FrontGlow, true,
                    hdr, worldW * frontPerspScale, worldH * frontPerspScale, billboardTilt, frontGlowPos,
                    (int)RenderQueue.Transparent + 17 + depthBias, CompareFunction.Always);
                animatedMats.Add(mat);
                glowMats.Add(mat);
            }

            // Companion URP Real-Time Point Light casting vibrant elemental reflection on stone floor & pillars!
            var lightGo = new GameObject("VfxPointLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, asset.AnchorAtCenter ? 0.1f : 0.72f, -0.45f);
            var ptLight = lightGo.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = asset.LightColor;
            ptLight.range = 6.2f * Mathf.Clamp(targetFit, 0.85f, 1.5f);
            ptLight.intensity = 0f;

            // Companion 3D HDR Pixel Spark Burst (fully data-driven from flipbook JSON)
            SpawnPixelSparkBurst(root.transform, asset);

            float tileX = 1f / asset.Columns;
            float tileY = 1f / asset.Rows;
            Vector2 uvScale = new Vector2(flipX ? -tileX : tileX, tileY);

            float elapsed = 0f;
            int lastFrame = -1;
            Color floorBase = new Color(asset.LightColor.r * 1.45f, asset.LightColor.g * 1.45f, asset.LightColor.b * 1.45f, 1f);

            while (elapsed < duration)
            {
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
                int frame = Mathf.Clamp(Mathf.FloorToInt(u * asset.Frames), 0, asset.Frames - 1);

                if (frame != lastFrame)
                {
                    lastFrame = frame;
                    int col = frame % asset.Columns;
                    int rowFromTop = frame / asset.Columns;
                    int rowFromBottom = (asset.Rows - 1) - rowFromTop;

                    float offX = flipX ? (col + 1) * tileX : col * tileX;
                    float offY = rowFromBottom * tileY;
                    Vector2 uvOffset = new Vector2(offX, offY);

                    for (int m = 0; m < animatedMats.Count; m++)
                    {
                        var mat = animatedMats[m];
                        mat.SetTextureScale("_BaseMap", uvScale);
                        mat.SetTextureOffset("_BaseMap", uvOffset);
                    }
                }

                float lightEnv = Mathf.Sin(Mathf.Pow(u, 0.72f) * Mathf.PI);
                ptLight.intensity = asset.LightIntensity * lightEnv;

                if (floorGlowMat != null)
                {
                    float gAlpha = lightEnv * 0.62f;
                    floorGlowMat.SetColor("_BaseColor", new Color(floorBase.r * gAlpha, floorBase.g * gAlpha, floorBase.b * gAlpha, gAlpha));
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            ptLight.intensity = 0f;
            for (int i = 0; i < root.transform.childCount; i++)
            {
                var child = root.transform.GetChild(i);
                if (child.name.Contains("Color") || child.name.Contains("Glow") || child.name.Contains("Floor"))
                    child.gameObject.SetActive(false);
            }

            yield return new WaitForSeconds(0.26f / speedScale);

            if (floorGlowMat != null) Destroy(floorGlowMat);
            for (int m = 0; m < animatedMats.Count; m++)
            {
                if (animatedMats[m] != null) Destroy(animatedMats[m]);
            }
            if (root != null) Destroy(root);
        }

        private Material SpawnFloorImpactGlow(Transform parent, Vector3 footOffset, Color tint, float diameter, int renderQueue)
        {
            var tex = JRPGUiArt.BokehOrbTexture;
            if (tex == null) return null;

            var go = new GameObject("FloorImpactGlow");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = footOffset + new Vector3(0f, 0.052f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(diameter, diameter * 0.72f, 1f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _quadMesh;
            var mr = go.AddComponent<MeshRenderer>();

            var shader = _vfxBillboardShader ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, 0f));
            mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.renderQueue = renderQueue;

            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mat;
        }

        private Material SpawnFlipbookQuad(
            Transform parent, string name, Texture2D tex, bool additive, Color tint,
            float worldW, float worldH, Quaternion tilt, Vector3 localPos, int renderQueue, CompareFunction zTest)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = tilt;
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(worldW, worldH, 1f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _quadMesh;
            var mr = go.AddComponent<MeshRenderer>();

            bool useCustom = _vfxBillboardShader != null;
            var shader = useCustom ? _vfxBillboardShader : (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            var mat = new Material(shader);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                mat.SetTexture("_BaseMap", tex);
            }
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_SrcBlend", additive ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_Cull", 0f);
            if (useCustom)
            {
                mat.SetFloat("_ZTest", (float)zTest);
            }
            else
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", additive ? 2f : 0f);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.renderQueue = renderQueue;

            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mat;
        }

        private void SpawnPixelSparkBurst(Transform parent, FlipbookAsset asset)
        {
            var psGo = new GameObject("PixelSparks");
            psGo.transform.SetParent(parent, false);
            psGo.transform.localPosition = new Vector3(0f, 0.55f, -0.22f);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            bool isCircle = string.Equals(asset.SparkShape, "Circle", StringComparison.OrdinalIgnoreCase);
            Color tint = asset.LightColor;

            var main = ps.main;
            main.loop = false;
            main.duration = 0.42f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(asset.SparkSpeedMin, asset.SparkSpeedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.12f);
            main.gravityModifier = asset.SparkGravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(tint.r * 1.95f, tint.g * 1.95f, tint.b * 1.95f, 1f);
            main.maxParticles = Mathf.Max(24, asset.SparkCount + 4);

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            short count = (short)Mathf.Clamp(asset.SparkCount, 1, 32);
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });

            var shape = ps.shape;
            shape.shapeType = isCircle ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Sphere;
            shape.radius = isCircle ? 0.52f : 0.24f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _particleMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;

            ps.Play();
        }

        private void EnsureSharedResources()
        {
            if (_vfxBillboardShader == null)
            {
                _vfxBillboardShader = Shader.Find("RainbowEngine/HD2DVfxBillboard")
                    ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard");
            }

            if (_quadMesh == null)
            {
                _quadMesh = new Mesh { name = "HD2D_VfxQuad" };
                _quadMesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                };
                _quadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                _quadMesh.uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f),
                };
                _quadMesh.RecalculateNormals();
            }

            if (_particleMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                _particleMat = new Material(shader) { name = "HD2D_PixelSparkMat" };
                var pxTex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                var cols = new Color[16];
                for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
                pxTex.SetPixels(cols);
                pxTex.Apply();
                _particleMat.SetTexture("_BaseMap", pxTex);
                _particleMat.SetColor("_BaseColor", Color.white);
                _particleMat.SetFloat("_Surface", 1f);
                _particleMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                _particleMat.SetFloat("_DstBlend", (float)BlendMode.One);
                _particleMat.SetFloat("_ZWrite", 0f);
                _particleMat.renderQueue = (int)RenderQueue.Transparent + 32;
            }
        }

        private FlipbookAsset GetOrLoadAsset(string packId, string key)
        {
            string cacheKey = $"{packId}:{key}";
            if (_cacheByPackKey.TryGetValue(cacheKey, out var cached)) return cached;

            var loaded = TryLoadFromFolder(GetPackResourceFolder(packId), key);
            if (loaded == null && !string.Equals(packId, PackPixelFx, StringComparison.OrdinalIgnoreCase))
            {
                // Graceful fallback to Set A if a custom user key doesn't exist in Set B yet
                loaded = TryLoadFromFolder(GetPackResourceFolder(PackPixelFx), key);
            }
            if (loaded == null)
            {
                loaded = BuildProceduralFallback(key);
            }

            _cacheByPackKey[cacheKey] = loaded;
            return loaded;
        }

        private static FlipbookAsset TryLoadFromFolder(string folder, string key)
        {
            var frontColor = Resources.Load<Texture2D>($"{folder}/{key}");
            var metaAsset = Resources.Load<TextAsset>($"{folder}/{key}");
            if (frontColor == null || metaAsset == null) return null;

            var meta = JsonUtility.FromJson<PixelFxMeta>(metaAsset.text);
            if (meta == null || meta.frames <= 0 || meta.columns <= 0 || meta.rows <= 0) return null;

            frontColor.filterMode = FilterMode.Point;
            var frontGlow = meta.hasGlow ? Resources.Load<Texture2D>($"{folder}/{key}_glow") : null;
            var backColor = meta.hasBack ? Resources.Load<Texture2D>($"{folder}/{key}_back") : null;
            var backGlow = meta.hasBackGlow ? Resources.Load<Texture2D>($"{folder}/{key}_back_glow") : null;
            if (frontGlow != null) frontGlow.filterMode = FilterMode.Point;
            if (backColor != null) backColor.filterMode = FilterMode.Point;
            if (backGlow != null) backGlow.filterMode = FilterMode.Point;

            Color lCol = (meta.lightColor != null && meta.lightColor.Length >= 3)
                ? new Color(meta.lightColor[0], meta.lightColor[1], meta.lightColor[2])
                : Color.white;

            return new FlipbookAsset
            {
                FrontColor = frontColor,
                FrontGlow = frontGlow,
                BackColor = backColor,
                BackGlow = backGlow,
                Frames = meta.frames,
                Columns = meta.columns,
                Rows = meta.rows,
                FrameW = Mathf.Max(1, meta.frameW),
                FrameH = Mathf.Max(1, meta.frameH),
                PivotX = meta.pivotX,
                PivotY = meta.pivotY,
                Fps = Mathf.Max(8f, meta.fps),
                WorldHeight = Mathf.Max(0.8f, meta.worldHeight),
                TargetRefHeight = meta.targetRefHeight > 0.1f ? meta.targetRefHeight : 1.0f,
                TargetFitStrength = Mathf.Clamp01(meta.targetFitStrength),
                MinFitScale = meta.minFitScale > 0.1f ? meta.minFitScale : 0.75f,
                MaxFitScale = meta.maxFitScale > 0.1f ? meta.maxFitScale : 1.65f,
                AnchorAtCenter = string.Equals(meta.anchorMode, "center", StringComparison.OrdinalIgnoreCase),
                DefaultFlipX = meta.defaultFlipX,
                LightColor = lCol,
                LightIntensity = meta.lightIntensity,
                HdrGlowBoost = Mathf.Max(1.0f, meta.hdrGlowBoost),
                IsPixelFx = true,
                FallbackHdrTint = Color.white,
                SparkCount = meta.sparkCount > 0 ? meta.sparkCount : 9,
                SparkGravity = meta.sparkGravity,
                SparkSpeedMin = meta.sparkSpeedMin > 0f ? meta.sparkSpeedMin : 2.0f,
                SparkSpeedMax = meta.sparkSpeedMax > 0f ? meta.sparkSpeedMax : 4.8f,
                SparkShape = string.IsNullOrEmpty(meta.sparkShape) ? "Sphere" : meta.sparkShape,
            };
        }

        private static FlipbookAsset BuildProceduralFallback(string key)
        {
            const int frameSize = 64;
            const int frames = 6;
            var tex = new Texture2D(frameSize * frames, frameSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = $"FallbackVFX_{key}",
            };

            for (int f = 0; f < frames; f++)
            {
                float progress = f / (float)(frames - 1);
                for (int y = 0; y < frameSize; y++)
                {
                    for (int x = 0; x < frameSize; x++)
                    {
                        float nx = (x - 31.5f) / 31.5f;
                        float ny = (y - 31.5f) / 31.5f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float ring = Mathf.Exp(-Mathf.Pow((r - (0.15f + progress * 0.72f)) / 0.14f, 2f)) * (1f - progress * 0.55f);
                        float alpha = ring > 0.14f ? Mathf.Clamp01(ring) : 0f;
                        tex.SetPixel(f * frameSize + x, y, new Color(1f, 0.92f, 0.72f, alpha));
                    }
                }
            }
            tex.Apply();

            return new FlipbookAsset
            {
                FrontColor = tex,
                Frames = frames,
                Columns = frames,
                Rows = 1,
                FrameW = frameSize,
                FrameH = frameSize,
                PivotX = 0.5f,
                PivotY = 0.5f,
                Fps = 16f,
                WorldHeight = 1.95f,
                AnchorAtCenter = true,
                LightColor = new Color(1f, 0.85f, 0.55f),
                LightIntensity = 6.0f,
                HdrGlowBoost = 2.0f,
                IsPixelFx = false,
                FallbackHdrTint = new Color(2.2f, 2.0f, 1.5f, 1f),
                SparkCount = 9,
                SparkGravity = 1.15f,
                SparkSpeedMin = 2.0f,
                SparkSpeedMax = 4.8f,
                SparkShape = "Sphere",
            };
        }
    }
}
