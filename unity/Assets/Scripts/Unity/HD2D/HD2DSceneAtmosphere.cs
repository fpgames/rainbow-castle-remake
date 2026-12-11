using System.Collections.Generic;
using UnityEngine;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Octopath-inspired HD-2D Scene Atmosphere System:
    /// Spawns lightweight, prewarmed procedural ambient particles (golden sunlit dust motes,
    /// gentle outdoor flower petals, water-basin sun sparkles, and Rainbow Altar prismatic motes).
    /// </summary>
    public static class HD2DSceneAtmosphere
    {
        private static Texture2D _softOrbTex;
        private static Texture2D _starSparkTex;
        private static Material _additiveOrbMat;
        private static Material _additiveStarMat;
        private static Material _petalMat;

        public static void BuildAtmosphere(
            Transform parent,
            int sceneId,
            int mappicId,
            int mapWidth,
            int mapHeight,
            Vector3 heroPos,
            List<Vector3> waterTileCenters,
            NeoPixelLightingProfile? lightingProfile = null)
        {
            var atmosRoot = new GameObject("HD2D_Atmosphere");
            atmosRoot.transform.SetParent(parent, false);

            EnsureMaterials();

            // Determine scene biome mood from per-scene lighting profile when provided
            NeoPixelSceneMood mood = lightingProfile.HasValue
                ? lightingProfile.Value.Mood
                : (mappicId == 3 ? NeoPixelSceneMood.UndergroundCave : NeoPixelSceneMood.SunlitTown);
            bool isDungeon = mood == NeoPixelSceneMood.UndergroundCave
                || mood == NeoPixelSceneMood.DarkTower
                || mood == NeoPixelSceneMood.MysticAltarTower
                || mood == NeoPixelSceneMood.CursedWitchForest
                || mood == NeoPixelSceneMood.TreasureVault;
            bool isOutdoorOrTown = mood == NeoPixelSceneMood.SunlitTown
                || mood == NeoPixelSceneMood.ProloguePeacefulMorning
                || mood == NeoPixelSceneMood.WorldOverworld
                || mood == NeoPixelSceneMood.MistyForest
                || mood == NeoPixelSceneMood.ImperialGoldenDusk
                || mood == NeoPixelSceneMood.EnchantedElfVillage
                || mood == NeoPixelSceneMood.PrologueDawnSky;

            Vector3 mapCenter = new Vector3(mapWidth * 0.5f, 1.85f, mapHeight * 0.5f);
            Vector3 boxSize = new Vector3(Mathf.Min(mapWidth, 42f), 2.8f, Mathf.Min(mapHeight, 42f));

            // 1. Sunlit Golden Dust Motes (or cool mystic cave spores in dungeons)
            Color moteColorA = isDungeon
                ? new Color(0.55f, 0.78f, 1.0f, 0.42f)
                : new Color(1.0f, 0.90f, 0.62f, 0.46f);
            Color moteColorB = isDungeon
                ? new Color(0.75f, 0.62f, 1.0f, 0.34f)
                : new Color(1.0f, 0.96f, 0.80f, 0.36f);

            SpawnAmbientBoxParticles(
                atmosRoot.transform,
                "SunlitDustMotes",
                mapCenter,
                boxSize,
                materialKind: 0,
                maxParticles: 65,
                emissionRate: 11f,
                lifeMin: 4.5f,
                lifeMax: 8.5f,
                sizeMin: 0.055f,
                sizeMax: 0.135f,
                speedMin: 0.06f,
                speedMax: 0.18f,
                driftVel: new Vector3(0.14f, 0.05f, -0.06f),
                colA: moteColorA,
                colB: moteColorB);

            // 2. Gentle Courtyard Flower Petals (town & world outdoor scenes)
            if (isOutdoorOrTown)
            {
                SpawnAmbientBoxParticles(
                    atmosRoot.transform,
                    "CourtyardPetals",
                    heroPos + new Vector3(0f, 2.3f, 0f),
                    new Vector3(24f, 2.4f, 20f),
                    materialKind: 2,
                    maxParticles: 26,
                    emissionRate: 4.2f,
                    lifeMin: 5.0f,
                    lifeMax: 8.0f,
                    sizeMin: 0.075f,
                    sizeMax: 0.13f,
                    speedMin: 0.12f,
                    speedMax: 0.28f,
                    driftVel: new Vector3(0.32f, -0.14f, -0.18f),
                    colA: new Color(1.0f, 0.78f, 0.88f, 0.78f),
                    colB: new Color(1.0f, 0.96f, 0.82f, 0.72f));
            }

            // 3. Water Surface Sun-Sparkles (hovering right over actual water tiles!)
            if (waterTileCenters != null && waterTileCenters.Count > 0)
            {
                // Compute bounding box of water tiles near the central/active area (up to 3 clusters or whole basin)
                Vector3 wMin = waterTileCenters[0];
                Vector3 wMax = waterTileCenters[0];
                foreach (var p in waterTileCenters)
                {
                    wMin = Vector3.Min(wMin, p);
                    wMax = Vector3.Max(wMax, p);
                }
                Vector3 wCenter = (wMin + wMax) * 0.5f + new Vector3(0f, 0.06f, 0f);
                Vector3 wSize = new Vector3(
                    Mathf.Max(0.8f, wMax.x - wMin.x),
                    0.08f,
                    Mathf.Max(0.8f, wMax.z - wMin.z));

                // If water spans a huge overworld, focus sparkles around heroPos; for town ponds, cover full pond
                if (wSize.x > 26f || wSize.z > 26f)
                {
                    wCenter = new Vector3(heroPos.x, wMin.y + 0.06f, heroPos.z);
                    wSize = new Vector3(20f, 0.08f, 18f);
                }

                SpawnAmbientBoxParticles(
                    atmosRoot.transform,
                    "WaterSunSparkles",
                    wCenter,
                    wSize,
                    materialKind: 1,
                    maxParticles: 24,
                    emissionRate: 7.5f,
                    lifeMin: 0.9f,
                    lifeMax: 1.8f,
                    sizeMin: 0.09f,
                    sizeMax: 0.18f,
                    speedMin: 0.01f,
                    speedMax: 0.04f,
                    driftVel: new Vector3(0.02f, 0.02f, 0f),
                    colA: new Color(0.82f, 0.96f, 1.0f, 0.72f),
                    colB: new Color(1.0f, 0.98f, 0.85f, 0.78f));
            }

            // 4. Rainbow Castle Altar Prismatic Motes + NeoPixel Slanted Sunlit God Rays (SC1003 signature landmark)
            if (sceneId == 1003)
            {
                Vector3 altarPos = HD2DMapBuilder.TileToWorld(7, 13, mapHeight, 0.45f);
                SpawnAmbientBoxParticles(
                    atmosRoot.transform,
                    "RainbowAltarMotes",
                    altarPos,
                    new Vector3(3.2f, 1.2f, 3.2f),
                    materialKind: 1,
                    maxParticles: 24,
                    emissionRate: 6.5f,
                    lifeMin: 2.2f,
                    lifeMax: 3.8f,
                    sizeMin: 0.08f,
                    sizeMax: 0.17f,
                    speedMin: 0.08f,
                    speedMax: 0.18f,
                    driftVel: new Vector3(0f, 0.42f, 0f),
                    colA: new Color(0.45f, 0.92f, 1.0f, 0.75f),
                    colB: new Color(1.0f, 0.75f, 0.95f, 0.75f));
            }

            // 4b. HDR Fireflies in Misty Forest & Enchanted Elf Village!
            if (mood == NeoPixelSceneMood.MistyForest || mood == NeoPixelSceneMood.EnchantedElfVillage)
            {
                SpawnAmbientBoxParticles(
                    atmosRoot.transform,
                    "NeoPixel_HDRFireflies",
                    heroPos + new Vector3(0f, 1.35f, 0f),
                    new Vector3(22f, 2.2f, 18f),
                    materialKind: 0,
                    maxParticles: 22,
                    emissionRate: 4.5f,
                    lifeMin: 3.4f,
                    lifeMax: 6.2f,
                    sizeMin: 0.065f,
                    sizeMax: 0.125f,
                    speedMin: 0.08f,
                    speedMax: 0.22f,
                    driftVel: new Vector3(0.08f, 0.10f, -0.05f),
                    colA: new Color(1.25f, 2.55f, 0.45f, 0.92f), // HDR golden-lime kisses Bloom threshold cleanly!
                    colB: new Color(0.65f, 2.15f, 1.45f, 0.85f));
            }
            // 4c. Rising Warm Siege Embers in SC103 (Stormy Slate-Blue Twilight + Flickering Firelight!)
            else if (mood == NeoPixelSceneMood.DisasterCrimsonDusk)
            {
                SpawnAmbientBoxParticles(
                    atmosRoot.transform,
                    "NeoPixel_SiegeEmbers",
                    heroPos + new Vector3(0f, 1.4f, 0f),
                    new Vector3(26f, 2.6f, 22f),
                    materialKind: 0,
                    maxParticles: 34,
                    emissionRate: 7.5f,
                    lifeMin: 2.8f,
                    lifeMax: 5.4f,
                    sizeMin: 0.055f,
                    sizeMax: 0.115f,
                    speedMin: 0.14f,
                    speedMax: 0.36f,
                    driftVel: new Vector3(0.38f, 0.42f, 0.14f),
                    colA: new Color(2.30f, 0.96f, 0.24f, 0.90f),
                    colB: new Color(1.90f, 0.54f, 0.16f, 0.82f));
            }

            // 5. NeoPixel Whisper-Soft "若隐若现" Screen-Blended Tyndall Beams (gentle off-center framing, zero glare!)
            // Skip enclosed tiny warp rooms (SC1005/1026/1039/1058) so beams never float over exterior void
            bool isEnclosedWarpRoom = sceneId == 1005 || sceneId == 1026 || sceneId == 1039 || sceneId == 1058;
            bool spawnRays = !isEnclosedWarpRoom && (lightingProfile.HasValue ? lightingProfile.Value.SpawnGodRays : isOutdoorOrTown);
            Color rayTint = lightingProfile.HasValue ? lightingProfile.Value.GodRayColor : new Color(1.0f, 0.92f, 0.70f, 0.07f);
            if (spawnRays && rayTint.a > 0.005f)
            {
                var godRayShader = Shader.Find("RainbowEngine/NeoPixelGodRay") ?? Resources.Load<Shader>("Shaders/NeoPixelGodRay");
                if (godRayShader != null)
                {
                    var rayMat = new Material(godRayShader) { name = "NeoPixel_TownGodRayMat" };
                    rayMat.SetColor("_BaseColor", rayTint);
                    rayMat.SetFloat("_ShimmerSpeed", 0.28f);
                    rayMat.SetFloat("_Softness", 2.85f);

                    // Frame beams subtly toward upper-left & upper-right periphery instead of glaring across center hero
                    Vector3[] beamOffsets =
                    {
                        new Vector3(-5.6f, 4.0f,  2.8f),
                        new Vector3( 5.4f, 4.1f,  2.4f),
                    };
                    for (int i = 0; i < beamOffsets.Length; i++)
                    {
                        var beam = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        beam.name = $"NeoPixelGodRay_{i}";
                        beam.transform.SetParent(atmosRoot.transform, false);
                        beam.transform.position = heroPos + beamOffsets[i];
                        beam.transform.rotation = Quaternion.Euler(32f, 0f, -26f);
                        beam.transform.localScale = new Vector3(4.6f + i * 0.8f, 11.0f, 1f);
                        var beamCol = beam.GetComponent<Collider>();
                        if (beamCol != null)
                        {
                            if (Application.isPlaying) Object.Destroy(beamCol);
                            else Object.DestroyImmediate(beamCol);
                        }
                        var mr = beam.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = rayMat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
                }
            }
        }

        public static Material GetMaterialByKind(int kind)
        {
            EnsureMaterials();
            if (kind == 1) return _additiveStarMat;
            if (kind == 2) return _petalMat;
            return _additiveOrbMat;
        }

        /// <summary>
        /// Spawns a soft visible glow core + halo at a localized light emitter
        /// so braziers, crystals, warp cores, and cave wall torches show a grounded physical light source.
        /// </summary>
        public static Transform CreateLightGlowOrb(Transform parent, Vector3 worldPos, Color tint, float scale = 0.42f)
        {
            EnsureMaterials();
            if (_softOrbTex == null) return null;

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Sprites/Default");
            if (shader == null) return null;

            var holder = new GameObject("NeoPixel_LightGlowOrb");
            holder.transform.SetParent(parent, false);
            holder.transform.position = worldPos;
            holder.transform.rotation = Quaternion.Euler(36f, 0f, 0f);
            holder.transform.localScale = Vector3.one;

            void AddLayer(string layerName, Color col, float layerScale, float zOff)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = layerName;
                q.transform.SetParent(holder.transform, false);
                q.transform.localPosition = new Vector3(0f, 0f, zOff);
                q.transform.localRotation = Quaternion.identity;
                q.transform.localScale = new Vector3(layerScale, layerScale, 1f);

                var c = q.GetComponent<Collider>();
                if (c != null)
                {
                    if (Application.isPlaying) Object.Destroy(c);
                    else Object.DestroyImmediate(c);
                }

                var mat = new Material(shader) { name = $"HD2D_LightOrb_{layerName}" };
                ConfigureParticleMaterial(mat, _softOrbTex, additive: true);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
                mat.renderQueue = 3045;

                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // Soft colored outer halo + bright warm-white inner flame/crystal core
            Color haloCol = new Color(tint.r * 0.95f, tint.g * 0.95f, tint.b * 0.95f, 0.48f);
            Color coreCol = new Color(
                Mathf.Lerp(tint.r, 1f, 0.55f) * 1.35f,
                Mathf.Lerp(tint.g, 1f, 0.55f) * 1.35f,
                Mathf.Lerp(tint.b, 1f, 0.55f) * 1.35f,
                0.86f);
            AddLayer("Halo", haloCol, scale * 1.45f, 0.01f);
            AddLayer("Core", coreCol, scale * 0.55f, -0.01f);

            return holder.transform;
        }

        private static void SpawnAmbientBoxParticles(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 boxScale,
            int materialKind,
            int maxParticles,
            float emissionRate,
            float lifeMin,
            float lifeMax,
            float sizeMin,
            float sizeMax,
            float speedMin,
            float speedMax,
            Vector3 driftVel,
            Color colA,
            Color colB)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.maxParticles = maxParticles;
            main.gravityModifier = 0f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = emissionRate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(driftVel.x * 0.6f, driftVel.x * 1.4f);
            vel.y = new ParticleSystem.MinMaxCurve(driftVel.y * 0.6f, driftVel.y * 1.4f);
            vel.z = new ParticleSystem.MinMaxCurve(driftVel.z * 0.6f, driftVel.z * 1.4f);

            // Smooth fade-in and fade-out alpha curve so particles never pop abruptly
            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.22f),
                    new GradientAlphaKey(1f, 0.72f),
                    new GradientAlphaKey(0f, 1f),
                });
            colOverLife.color = grad;

            // Gentle organic floating turbulence
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.14f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.2f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = GetMaterialByKind(materialKind);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var binder = go.AddComponent<HD2DAtmosphereBinder>();
            binder.MaterialKind = materialKind;

            ps.Play();
        }

        private static void EnsureMaterials()
        {
            if (_softOrbTex == null) _softOrbTex = CreateSoftOrbTexture(32);
            if (_starSparkTex == null)
            {
                // Prefer Sword of Convallaria NeoPixel crisp dual-tone pixel star across all town fountains & altar motes!
                var neoStar = Resources.Load<Texture2D>("HD/vfx/neopixel_star_spark");
                if (neoStar != null)
                {
                    neoStar.filterMode = FilterMode.Point;
                    neoStar.wrapMode = TextureWrapMode.Clamp;
                    _starSparkTex = neoStar;
                }
                else
                {
                    _starSparkTex = CreateStarSparkleTexture(32);
                }
            }

            var particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Sprites/Default");
            if (particleShader == null) return;

            if (_additiveOrbMat == null)
            {
                _additiveOrbMat = new Material(particleShader) { name = "HD2D_AtmosOrbMat" };
                ConfigureParticleMaterial(_additiveOrbMat, _softOrbTex, additive: true);
            }
            if (_additiveStarMat == null)
            {
                _additiveStarMat = new Material(particleShader) { name = "HD2D_AtmosStarMat" };
                ConfigureParticleMaterial(_additiveStarMat, _starSparkTex, additive: true);
            }
            if (_petalMat == null)
            {
                _petalMat = new Material(particleShader) { name = "HD2D_AtmosPetalMat" };
                ConfigureParticleMaterial(_petalMat, _softOrbTex, additive: false);
            }
        }

        private static void ConfigureParticleMaterial(Material mat, Texture2D tex, bool additive)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f); // 2=Additive, 0=Alpha
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = 3050;
            if (additive)
            {
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_BLENDMODE_ADD");
            }
            else
            {
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
        }

        private static Texture2D CreateSoftOrbTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "HD2D_SoftOrbTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateStarSparkleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "HD2D_StarSparkTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - half) / half;
                    float dy = Mathf.Abs(y - half) / half;
                    float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2.1f);
                    float crossH = Mathf.Clamp01(1f - dx) * Mathf.Clamp01(1f - dy * 5.5f);
                    float crossV = Mathf.Clamp01(1f - dy) * Mathf.Clamp01(1f - dx * 5.5f);
                    float a = Mathf.Clamp01(core * core + Mathf.Max(crossH, crossV) * 0.85f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
