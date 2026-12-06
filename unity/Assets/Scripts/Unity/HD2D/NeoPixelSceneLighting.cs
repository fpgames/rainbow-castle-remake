using UnityEngine;
using RainbowEngine.Core.Models;

namespace RainbowEngine.Unity.HD2D
{
    public enum NeoPixelSceneMood
    {
        SunlitTown,
        CozyInterior,
        WorldOverworld,
        MistyForest,
        UndergroundCave,
        DarkTower,
        SealedCurseTown,
        MysticAltarTower,
        // Specialized Prologue & Chapter 1 dramatic atmospheres:
        PrologueDawnSky,
        ProloguePeacefulMorning,
        PrologueShatterStorm,
        DisasterCrimsonDusk,
        ImperialGoldenDusk,
        EnchantedElfVillage,
        CursedWitchForest,
        TreasureVault
    }

    /// <summary>
    /// NeoPixel single-main-light + localized point-light pool lighting profiles
    /// covering all 82 exploration scenes of Rainbow Castle 1.
    ///
    /// Core lighting design principles:
    ///   - Single real-time directional light only (zero double-sun white-wash)
    ///   - Cool blue/slate shadow foundation ALWAYS preserved (never monochrome red/purple screen tint!)
    ///   - Global linear RenderSettings.fog disabled (crisp, clear pixel midground)
    ///   - Warm-Key x Cool-Indigo-Shadow contrast + vibrant painterly oil saturation (+10~+12 day, +4~+10 indoor/dungeon)
    ///     so dark stone caves & interiors remain rich, readable, and sculptural instead of crushed black
    ///   - Per-scene sprite lighting decoupling (indirect ~0.62-0.72 day/dusk, direct 1.50-2.15 night/cave)
    ///   - Zero vignette in sunlit outdoor scenes; soft slate-blue vignette in dim/night/interior scenes
    ///   - Whisper-soft Screen-blended Tyndall rays (alpha 0.065-0.09, zero harsh glare)
    /// </summary>
    public readonly struct NeoPixelLightingProfile
    {
        public readonly NeoPixelSceneMood Mood;
        public readonly Vector3 SunEuler;
        public readonly Color SunColor;
        public readonly float SunIntensity;
        public readonly float ShadowStrength;

        public readonly Color AmbientSky;
        public readonly Color AmbientEquator;
        public readonly Color AmbientGround;

        public readonly bool EnableFog;
        public readonly Color FogColor;
        public readonly float FogStart;
        public readonly float FogEnd;

        public readonly Vector4 SpriteDirectTint;
        public readonly Vector4 SpriteIndirectTint;
        public readonly float RealTimeShadowIntensity;

        public readonly float BloomThreshold;
        public readonly float BloomIntensity;
        public readonly float BloomScatter;
        public readonly Color SplitShadows;
        public readonly Color SplitHighlights;
        public readonly float SplitBalance;
        public readonly float PostExposure;
        public readonly float Contrast;
        public readonly float Saturation;
        public readonly float VignetteIntensity;
        public readonly Color VignetteColor;
        public readonly float VignetteSmoothness;

        // Localized lighting & atmosphere pools
        public readonly bool DarkenIndoorFloorTiles;
        public readonly bool EnableHeroLantern;
        public readonly Color HeroLanternColor;
        public readonly float HeroLanternRange;
        public readonly float HeroLanternIntensity;
        public readonly Color LocalPoolColor;
        public readonly float LocalPoolRange;
        public readonly float LocalPoolIntensity;
        public readonly Color SecondaryCoolPoolColor;
        public readonly float SecondaryCoolPoolIntensity;
        public readonly bool SpawnGodRays;
        public readonly Color GodRayColor;

        public NeoPixelLightingProfile(
            NeoPixelSceneMood mood,
            Vector3 sunEuler, Color sunColor, float sunIntensity, float shadowStrength,
            Color ambientSky, Color ambientEquator, Color ambientGround,
            bool enableFog, Color fogColor, float fogStart, float fogEnd,
            Vector4 spriteDirectTint, Vector4 spriteIndirectTint, float realTimeShadowIntensity,
            float bloomThreshold, float bloomIntensity, float bloomScatter,
            Color splitShadows, Color splitHighlights, float splitBalance,
            float postExposure, float contrast, float saturation,
            float vignetteIntensity, Color vignetteColor, float vignetteSmoothness,
            bool darkenIndoorFloorTiles,
            bool enableHeroLantern, Color heroLanternColor, float heroLanternRange, float heroLanternIntensity,
            Color localPoolColor, float localPoolRange, float localPoolIntensity,
            Color secondaryCoolPoolColor, float secondaryCoolPoolIntensity,
            bool spawnGodRays, Color godRayColor)
        {
            Mood = mood;
            SunEuler = sunEuler;
            SunColor = sunColor;
            SunIntensity = sunIntensity;
            ShadowStrength = shadowStrength;
            AmbientSky = ambientSky;
            AmbientEquator = ambientEquator;
            AmbientGround = ambientGround;
            EnableFog = enableFog;
            FogColor = fogColor;
            FogStart = fogStart;
            FogEnd = fogEnd;
            SpriteDirectTint = spriteDirectTint;
            SpriteIndirectTint = spriteIndirectTint;
            RealTimeShadowIntensity = realTimeShadowIntensity;
            BloomThreshold = bloomThreshold;
            BloomIntensity = bloomIntensity;
            BloomScatter = bloomScatter;
            SplitShadows = splitShadows;
            SplitHighlights = splitHighlights;
            SplitBalance = splitBalance;
            PostExposure = postExposure;
            Contrast = contrast;
            Saturation = saturation;
            VignetteIntensity = vignetteIntensity;
            VignetteColor = vignetteColor;
            VignetteSmoothness = vignetteSmoothness;
            DarkenIndoorFloorTiles = darkenIndoorFloorTiles;
            EnableHeroLantern = enableHeroLantern;
            HeroLanternColor = heroLanternColor;
            HeroLanternRange = heroLanternRange;
            HeroLanternIntensity = heroLanternIntensity;
            LocalPoolColor = localPoolColor;
            LocalPoolRange = localPoolRange;
            LocalPoolIntensity = localPoolIntensity;
            SecondaryCoolPoolColor = secondaryCoolPoolColor;
            SecondaryCoolPoolIntensity = secondaryCoolPoolIntensity;
            SpawnGodRays = spawnGodRays;
            GodRayColor = godRayColor;
        }
    }

    public static class NeoPixelSceneLighting
    {
        /// <summary>
        /// Sword of Convallaria style drifting sunlit cloud shadow intensity on 3D terrain & water.
        /// Active on sunlit outdoor towns/overworlds (including SC101 & playable SC1029/SC1003/SC1001/SC1007);
        /// disabled (0) in interiors, caves, night/storm scenes, and sky cutscenes.
        /// </summary>
        public static float ResolveCloudShadowStrength(NeoPixelSceneMood mood)
        {
            switch (mood)
            {
                case NeoPixelSceneMood.ProloguePeacefulMorning: return 0.22f;
                case NeoPixelSceneMood.SunlitTown:              return 0.20f;
                case NeoPixelSceneMood.WorldOverworld:          return 0.24f;
                case NeoPixelSceneMood.ImperialGoldenDusk:      return 0.16f;
                case NeoPixelSceneMood.MistyForest:             return 0.18f;
                default:                                        return 0f;
            }
        }

        public static NeoPixelSceneMood ClassifyScene(SceneDef scene, MapDef map)
        {
            if (scene == null) return NeoPixelSceneMood.SunlitTown;
            int id = scene.Id;
            string name = scene.Name ?? string.Empty;

            // 0. Specialized Prologue Cutscene Moods (dramatic storytelling contrast without monochrome filters!)
            if (id == 100) return NeoPixelSceneMood.PrologueDawnSky;         // 天空彩虹城堡：晴朗自然日光蓝天
            if (id == 101) return NeoPixelSceneMood.ProloguePeacefulMorning; // 和平的亚辛大陆：温暖晨曦微缩群像
            if (id == 102) return NeoPixelSceneMood.PrologueShatterStorm;    // 七彩宝石飞散：蓝夜雷暴裂空
            if (id == 103) return NeoPixelSceneMood.DisasterCrimsonDusk;   // 大陆陷入混乱：冷蓝阴云压城 + 暖橙战火余烬
            if (id == 1001 || id == 1012) return NeoPixelSceneMood.ImperialGoldenDusk; // 萨班帝都序幕 & 太和古城

            // 1. Sealed / Occupied Curse Towns (overcast blue-grey gloom -> sunlit relief after liberation SC1055-1057)
            if (id == 1028 || id == 1041 || id == 1042 || id == 1043 || name.Contains("封印"))
                return NeoPixelSceneMood.SealedCurseTown;

            // 2. Enchanted Elven Village (SC1020) — serene moonlit woodland + golden elder tree + bioluminescent lake
            if (id == 1020 || name.Contains("精灵村"))
                return NeoPixelSceneMood.EnchantedElfVillage;

            // 3. Cursed Witch Forest (SC1021-1023) — cool haunted moonlight marsh + restrained arcane cauldron accents
            if ((id >= 1021 && id <= 1023) || name.Contains("女巫森林"))
                return NeoPixelSceneMood.CursedWitchForest;

            // 4. Treasure Vault Chambers (SC1025, SC1037, SC1054) — readable sapphire stone vault + golden hoard pools
            if (id == 1025 || id == 1037 || id == 1054 || name.Contains("宝藏室") || name.Contains("宝藏"))
                return NeoPixelSceneMood.TreasureVault;

            // 5. Cozy Indoor Rooms, Homes, Libraries, Inns & Secret Houses
            if (id == 1002 || id == 1004 || id == 1018 || id == 1038 || id == 1056 || id == 1064
                || name.Contains("的家") || name.Contains("旅店") || name.Contains("小屋")
                || name.Contains("学者屋") || name.Contains("秘屋") || name.Contains("贤者屋"))
                return NeoPixelSceneMood.CozyInterior;

            // 6. Portals, Sanctums, Dark Altars & Final Sky Tower (SC1005/1026/1039/1058, SC1044, SC1060-1076)
            if (id == 1005 || id == 1026 || id == 1039 || id == 1058 || id == 1044
                || (id >= 1060 && id <= 1076)
                || name.Contains("传送阵") || name.Contains("祭坛") || name.Contains("幻天塔") || name.Contains("贤者小庙"))
                return NeoPixelSceneMood.MysticAltarTower;

            // 7. Underground Caves, Treasure Tunnels & Secret Passages
            if (id == 1010 || id == 1024 || id == 1032 || id == 1036
                || (id >= 1049 && id <= 1053)
                || name.Contains("山洞") || name.Contains("藏宝洞") || name.Contains("暗道"))
                return NeoPixelSceneMood.UndergroundCave;

            // 8. Misty Forests (SC1008-1009)
            if (id == 1008 || id == 1009 || name.Contains("森林"))
                return NeoPixelSceneMood.MistyForest;

            // 9. Bandit / Demon / Illusion Towers (SC1014-1016, SC1033-1035, SC1045-1048)
            if ((id >= 1014 && id <= 1016) || (id >= 1033 && id <= 1035) || (id >= 1045 && id <= 1048)
                || name.Contains("高塔") || name.Contains("魔塔") || name.Contains("魔幻之塔"))
                return NeoPixelSceneMood.DarkTower;

            // 10. World Overworld Continents (mappic=1: SC1006/1011/1017/1027/1040/1059)
            if (scene.MappicId == 1 || name.Contains("大地图"))
                return NeoPixelSceneMood.WorldOverworld;

            // 11. Default: Sunlit Castle Towns & Villages (SC101, SC104, SC1003, SC1007, SC1013, SC1019, SC1055...)
            return NeoPixelSceneMood.SunlitTown;
        }

        public static NeoPixelLightingProfile Resolve(SceneDef scene, MapDef map)
        {
            return GetProfile(ClassifyScene(scene, map));
        }

        public static NeoPixelLightingProfile GetProfile(NeoPixelSceneMood mood)
        {
            switch (mood)
            {
                case NeoPixelSceneMood.PrologueDawnSky:
                    // SC100 天空彩虹城堡: balanced natural sunlit daylight!
                    // Compensates NeoPixelSpriteLit _SpriteAlbedoScale (0.784) so the sunlit ivory castle lands at
                    // crisp natural 1.05-1.20 brightness (below Bloom threshold 1.28 => zero white-wash & zero dim gloom),
                    // while HDR Rainbow/Fairy/Star VFX (>1.45) bloom cleanly!
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(30f, -26f, 0f),
                        sunColor: new Color(1.00f, 0.96f, 0.88f),
                        sunIntensity: 1.38f,
                        shadowStrength: 0.72f,
                        ambientSky: new Color(0.28f, 0.48f, 0.78f),
                        ambientEquator: new Color(0.36f, 0.54f, 0.78f),
                        ambientGround: new Color(0.18f, 0.28f, 0.46f),
                        enableFog: false,
                        fogColor: new Color(0.36f, 0.66f, 0.94f),
                        fogStart: 30f,
                        fogEnd: 80f,
                        spriteDirectTint: new Vector4(1.16f, 1.13f, 1.08f, 0.94f),
                        spriteIndirectTint: new Vector4(0.62f, 0.68f, 0.80f, 0.92f),
                        realTimeShadowIntensity: 0.68f,
                        bloomThreshold: 1.28f,
                        bloomIntensity: 0.26f,
                        bloomScatter: 0.52f,
                        splitShadows: new Color(0.24f, 0.40f, 0.70f, 1f),
                        splitHighlights: new Color(1.00f, 0.96f, 0.88f, 1f),
                        splitBalance: 6f,
                        postExposure: 0.04f,
                        contrast: 10f,
                        saturation: 12f,
                        vignetteIntensity: 0.0f,
                        vignetteColor: new Color(0.10f, 0.22f, 0.44f, 1f),
                        vignetteSmoothness: 0.88f,
                        darkenIndoorFloorTiles: false,
                        enableHeroLantern: false,
                        heroLanternColor: Color.clear,
                        heroLanternRange: 0f,
                        heroLanternIntensity: 0f,
                        localPoolColor: new Color(1.00f, 0.95f, 0.82f),
                        localPoolRange: 10.5f,
                        localPoolIntensity: 0.0f,
                        secondaryCoolPoolColor: new Color(0.42f, 0.78f, 1.00f),
                        secondaryCoolPoolIntensity: 0.0f,
                        spawnGodRays: false,
                        godRayColor: new Color(1.00f, 0.98f, 0.88f, 0.0f));

                case NeoPixelSceneMood.ProloguePeacefulMorning:
                    // SC101 和平的亚辛大陆: warm sunlit morning diorama (crisp sunny gold x cool sky shadows,
                    // cozy indoor hearths, high Bloom threshold 1.18 so architecture stays crisp while sparkles/lamps glow;
                    // sets up stark emotional contrast before SC103 DisasterCrimsonDusk!)
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(32f, -34f, 0f),
                        sunColor: new Color(1.00f, 0.94f, 0.80f),
                        sunIntensity: 1.46f,
                        shadowStrength: 0.78f,
                        ambientSky: new Color(0.28f, 0.44f, 0.72f),
                        ambientEquator: new Color(0.36f, 0.42f, 0.54f),
                        ambientGround: new Color(0.16f, 0.18f, 0.28f),
                        enableFog: false,
                        fogColor: new Color(0.24f, 0.34f, 0.52f),
                        fogStart: 32f,
                        fogEnd: 82f,
                        spriteDirectTint: new Vector4(1.20f, 1.16f, 1.10f, 0.92f),
                        spriteIndirectTint: new Vector4(0.64f, 0.68f, 0.78f, 0.90f),
                        realTimeShadowIntensity: 0.82f,
                        bloomThreshold: 1.18f,
                        bloomIntensity: 0.28f,
                        bloomScatter: 0.58f,
                        splitShadows: new Color(0.22f, 0.36f, 0.68f, 1f),
                        splitHighlights: new Color(1.00f, 0.92f, 0.74f, 1f),
                        splitBalance: 10f,
                        postExposure: 0.05f,
                        contrast: 10f,
                        saturation: 11f,
                        vignetteIntensity: 0.0f,
                        vignetteColor: new Color(0.14f, 0.18f, 0.30f, 1f),
                        vignetteSmoothness: 0.90f,
                        darkenIndoorFloorTiles: true,
                        enableHeroLantern: false,
                        heroLanternColor: Color.clear,
                        heroLanternRange: 0f,
                        heroLanternIntensity: 0f,
                        localPoolColor: new Color(1.00f, 0.76f, 0.36f),
                        localPoolRange: 5.5f,
                        localPoolIntensity: 2.9f,
                        secondaryCoolPoolColor: new Color(0.42f, 0.84f, 1.00f),
                        secondaryCoolPoolIntensity: 2.2f,
                        spawnGodRays: true,
                        godRayColor: new Color(1.00f, 0.92f, 0.70f, 0.045f));

                case NeoPixelSceneMood.PrologueShatterStorm:
                    // SC102 七彩宝石飞散: brooding stormy sapphire night (clear castle silhouette, crisp HDR rainbow/gem bloom, zero grey haze)
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(40f, -36f, 0f),
                        sunColor: new Color(0.56f, 0.72f, 1.00f),
                        sunIntensity: 1.05f,
                        shadowStrength: 0.92f,
                        ambientSky: new Color(0.16f, 0.24f, 0.48f),
                        ambientEquator: new Color(0.22f, 0.28f, 0.50f),
                        ambientGround: new Color(0.08f, 0.08f, 0.20f),
                        enableFog: false,
                        fogColor: new Color(0.10f, 0.13f, 0.26f),
                        fogStart: 24f,
                        fogEnd: 64f,
                        spriteDirectTint: new Vector4(1.26f, 1.28f, 1.38f, 0.92f),
                        spriteIndirectTint: new Vector4(0.62f, 0.70f, 0.90f, 0.90f),
                        realTimeShadowIntensity: 0.88f,
                        bloomThreshold: 1.16f,
                        bloomIntensity: 0.46f,
                        bloomScatter: 0.72f,
                        splitShadows: new Color(0.18f, 0.30f, 0.82f, 1f),
                        splitHighlights: new Color(0.96f, 0.86f, 0.62f, 1f),
                        splitBalance: 8f,
                        postExposure: 0.06f,
                        contrast: 12f,
                        saturation: 6f,
                        vignetteIntensity: 0.22f,
                        vignetteColor: new Color(0.10f, 0.14f, 0.28f, 1f),
                        vignetteSmoothness: 0.88f,
                        darkenIndoorFloorTiles: false,
                        enableHeroLantern: false,
                        heroLanternColor: Color.clear,
                        heroLanternRange: 0f,
                        heroLanternIntensity: 0f,
                        localPoolColor: new Color(0.76f, 0.84f, 1.00f),
                        localPoolRange: 9.0f,
                        localPoolIntensity: 2.2f,
                        secondaryCoolPoolColor: new Color(0.36f, 0.72f, 1.00f),
                        secondaryCoolPoolIntensity: 2.4f,
                        spawnGodRays: true,
                        godRayColor: new Color(0.52f, 0.74f, 1.00f, 0.065f));

                case NeoPixelSceneMood.DisasterCrimsonDusk:
                    // SC103 大陆陷入混乱: dramatic stormy slate-indigo night + blazing amber firelight pools!
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(36f, -40f, 0f),
                        sunColor: new Color(0.52f, 0.60f, 0.88f),
                        sunIntensity: 0.86f,
                        shadowStrength: 0.92f,
                        ambientSky: new Color(0.14f, 0.20f, 0.36f),
                        ambientEquator: new Color(0.22f, 0.25f, 0.38f),
                        ambientGround: new Color(0.08f, 0.06f, 0.14f),
                        enableFog: false,
                        fogColor: new Color(0.12f, 0.15f, 0.24f),
                        fogStart: 22f,
                        fogEnd: 60f,
                        spriteDirectTint: new Vector4(1.80f, 1.72f, 1.66f, 0.90f),
                        spriteIndirectTint: new Vector4(0.70f, 0.74f, 0.86f, 0.88f),
                        realTimeShadowIntensity: 0.90f,
                        bloomThreshold: 0.68f,
                        bloomIntensity: 0.48f,
                        bloomScatter: 0.74f,
                        splitShadows: new Color(0.22f, 0.38f, 0.80f, 1f),
                        splitHighlights: new Color(1.00f, 0.62f, 0.28f, 1f),
                        splitBalance: 8f,
                        postExposure: 0.16f,
                        contrast: 14f,
                        saturation: 0f,
                        vignetteIntensity: 0.28f,
                        vignetteColor: new Color(0.10f, 0.14f, 0.24f, 1f),
                        vignetteSmoothness: 0.86f,
                        darkenIndoorFloorTiles: true,
                        enableHeroLantern: false,
                        heroLanternColor: Color.clear,
                        heroLanternRange: 0f,
                        heroLanternIntensity: 0f,
                        localPoolColor: new Color(1.00f, 0.56f, 0.18f),
                        localPoolRange: 7.4f,
                        localPoolIntensity: 6.2f,
                        secondaryCoolPoolColor: new Color(0.38f, 0.58f, 0.96f),
                        secondaryCoolPoolIntensity: 3.4f,
                        spawnGodRays: false,
                        godRayColor: Color.clear);

                case NeoPixelSceneMood.ImperialGoldenDusk:
                    // SC1001 萨班帝都 & SC1012 太和古城: rich amber sunset vs deep royal indigo shadows!
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(28f, -44f, 0f),
                        sunColor: new Color(1.00f, 0.82f, 0.58f),
                        sunIntensity: 1.38f,
                        shadowStrength: 0.94f,
                        ambientSky: new Color(0.20f, 0.28f, 0.50f),
                        ambientEquator: new Color(0.28f, 0.28f, 0.44f),
                        ambientGround: new Color(0.12f, 0.08f, 0.18f),
                        enableFog: false,
                        fogColor: new Color(0.20f, 0.20f, 0.32f),
                        fogStart: 28f,
                        fogEnd: 74f,
                        spriteDirectTint: new Vector4(1.36f, 1.28f, 1.20f, 0.90f),
                        spriteIndirectTint: new Vector4(0.66f, 0.68f, 0.80f, 0.88f),
                        realTimeShadowIntensity: 0.90f,
                        bloomThreshold: 0.80f,
                        bloomIntensity: 0.36f,
                        bloomScatter: 0.70f,
                        splitShadows: new Color(0.30f, 0.42f, 0.88f, 1f),
                        splitHighlights: new Color(1.00f, 0.76f, 0.48f, 1f),
                        splitBalance: 10f,
                        postExposure: 0.06f,
                        contrast: 11f,
                        saturation: 4f,
                        vignetteIntensity: 0.14f,
                        vignetteColor: new Color(0.14f, 0.16f, 0.28f, 1f),
                        vignetteSmoothness: 0.88f,
                        darkenIndoorFloorTiles: true,
                        enableHeroLantern: false,
                        heroLanternColor: Color.clear,
                        heroLanternRange: 0f,
                        heroLanternIntensity: 0f,
                        localPoolColor: new Color(1.00f, 0.62f, 0.22f),
                        localPoolRange: 6.6f,
                        localPoolIntensity: 5.6f,
                        secondaryCoolPoolColor: new Color(0.40f, 0.76f, 1.00f),
                        secondaryCoolPoolIntensity: 3.0f,
                        spawnGodRays: true,
                        godRayColor: new Color(1.00f, 0.78f, 0.46f, 0.08f));

                case NeoPixelSceneMood.EnchantedElfVillage:
                    // SC1020 精灵村: luminous emerald-gold dappled grove + turquoise bioluminescent pond!
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(34f, -38f, 0f),
                        sunColor: new Color(1.00f, 0.94f, 0.76f),
                        sunIntensity: 1.32f,
                        shadowStrength: 0.90f,
                        ambientSky: new Color(0.16f, 0.30f, 0.46f),
                        ambientEquator: new Color(0.24f, 0.36f, 0.40f),
                        ambientGround: new Color(0.08f, 0.12f, 0.18f),
                        enableFog: false,
                        fogColor: new Color(0.10f, 0.22f, 0.30f),
                        fogStart: 24f,
                        fogEnd: 64f,
                        spriteDirectTint: new Vector4(1.28f, 1.24f, 1.18f, 0.90f),
                        spriteIndirectTint: new Vector4(0.64f, 0.70f, 0.78f, 0.88f),
                        realTimeShadowIntensity: 0.88f,
                        bloomThreshold: 0.74f,
                        bloomIntensity: 0.42f,
                        bloomScatter: 0.72f,
                        splitShadows: new Color(0.18f, 0.40f, 0.76f, 1f),
                        splitHighlights: new Color(1.00f, 0.92f, 0.66f, 1f),
                        splitBalance: 8f,
                        postExposure: 0.06f,
                        contrast: 12f,
                        saturation: 12f,
                        vignetteIntensity: 0.12f,
                        vignetteColor: new Color(0.10f, 0.18f, 0.26f, 1f),
                        vignetteSmoothness: 0.92f,
                        darkenIndoorFloorTiles: true,
                        enableHeroLantern: false,
                        heroLanternColor: Color.clear,
                        heroLanternRange: 0f,
                        heroLanternIntensity: 0f,
                        localPoolColor: new Color(1.00f, 0.82f, 0.40f),
                        localPoolRange: 6.8f,
                        localPoolIntensity: 5.0f,
                        secondaryCoolPoolColor: new Color(0.24f, 0.94f, 0.86f),
                        secondaryCoolPoolIntensity: 4.4f,
                        spawnGodRays: true,
                        godRayColor: new Color(0.84f, 1.00f, 0.76f, 0.08f));

                case NeoPixelSceneMood.CursedWitchForest:
                    // SC1021-1023 女巫森林: crisp moonlit deep emerald & violet arcane glow (never flat mud!)
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(40f, -34f, 0f),
                        sunColor: new Color(0.56f, 0.68f, 1.00f),
                        sunIntensity: 0.80f,
                        shadowStrength: 0.92f,
                        ambientSky: new Color(0.14f, 0.22f, 0.38f),
                        ambientEquator: new Color(0.20f, 0.28f, 0.38f),
                        ambientGround: new Color(0.07f, 0.08f, 0.16f),
                        enableFog: false,
                        fogColor: new Color(0.10f, 0.14f, 0.24f),
                        fogStart: 20f,
                        fogEnd: 54f,
                        spriteDirectTint: new Vector4(1.66f, 1.60f, 1.56f, 0.90f),
                        spriteIndirectTint: new Vector4(0.68f, 0.74f, 0.88f, 0.88f),
                        realTimeShadowIntensity: 0.88f,
                        bloomThreshold: 0.68f,
                        bloomIntensity: 0.46f,
                        bloomScatter: 0.74f,
                        splitShadows: new Color(0.22f, 0.40f, 0.78f, 1f),
                        splitHighlights: new Color(0.96f, 0.80f, 0.52f, 1f),
                        splitBalance: 6f,
                        postExposure: 0.22f,
                        contrast: 13f,
                        saturation: 4f,
                        vignetteIntensity: 0.26f,
                        vignetteColor: new Color(0.09f, 0.13f, 0.24f, 1f),
                        vignetteSmoothness: 0.88f,
                        darkenIndoorFloorTiles: false,
                        enableHeroLantern: true,
                        heroLanternColor: new Color(1.00f, 0.82f, 0.48f),
                        heroLanternRange: 7.2f,
                        heroLanternIntensity: 3.8f,
                        localPoolColor: new Color(0.84f, 0.56f, 0.98f),
                        localPoolRange: 6.8f,
                        localPoolIntensity: 4.8f,
                        secondaryCoolPoolColor: new Color(0.32f, 0.92f, 0.74f),
                        secondaryCoolPoolIntensity: 4.0f,
                        spawnGodRays: true,
                        godRayColor: new Color(0.62f, 0.82f, 1.00f, 0.08f));

                case NeoPixelSceneMood.TreasureVault:
                    // SC1025 藏宝山洞2层（宝藏室）: dramatic indigo stone vault + blazing golden treasure glow!
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(44f, -32f, 0f),
                        sunColor: new Color(0.58f, 0.70f, 0.96f),
                        sunIntensity: 0.66f,
                        shadowStrength: 0.90f,
                        ambientSky: new Color(0.18f, 0.24f, 0.42f),
                        ambientEquator: new Color(0.24f, 0.28f, 0.44f),
                        ambientGround: new Color(0.09f, 0.09f, 0.18f),
                        enableFog: false,
                        fogColor: new Color(0.08f, 0.12f, 0.22f),
                        fogStart: 20f,
                        fogEnd: 54f,
                        spriteDirectTint: new Vector4(1.60f, 1.46f, 1.24f, 0.90f),
                        spriteIndirectTint: new Vector4(0.66f, 0.74f, 0.94f, 0.88f),
                        realTimeShadowIntensity: 0.88f,
                        bloomThreshold: 0.66f,
                        bloomIntensity: 0.48f,
                        bloomScatter: 0.74f,
                        splitShadows: new Color(0.28f, 0.44f, 0.82f, 1f),
                        splitHighlights: new Color(1.00f, 0.80f, 0.36f, 1f),
                        splitBalance: 6f,
                        postExposure: 0.24f,
                        contrast: 13f,
                        saturation: 6f,
                        vignetteIntensity: 0.28f,
                        vignetteColor: new Color(0.08f, 0.10f, 0.20f, 1f),
                        vignetteSmoothness: 0.84f,
                        darkenIndoorFloorTiles: false,
                        enableHeroLantern: true,
                        heroLanternColor: new Color(1.00f, 0.76f, 0.32f),
                        heroLanternRange: 8.2f,
                        heroLanternIntensity: 4.8f,
                        localPoolColor: new Color(1.00f, 0.76f, 0.24f),
                        localPoolRange: 7.8f,
                        localPoolIntensity: 6.4f,
                        secondaryCoolPoolColor: new Color(0.32f, 0.80f, 1.00f),
                        secondaryCoolPoolIntensity: 3.6f,
                        spawnGodRays: false,
                        godRayColor: Color.clear);

                case NeoPixelSceneMood.CozyInterior:
                    // Cozy interior / study: deep cool-indigo corners + glowing honey-amber hearth pools!
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(40f, -34f, 0f),
                        sunColor: new Color(0.62f, 0.72f, 0.92f),
                        sunIntensity: 0.46f,
                        shadowStrength: 0.94f,
                        ambientSky: new Color(0.14f, 0.19f, 0.32f),
                        ambientEquator: new Color(0.22f, 0.22f, 0.32f),
                        ambientGround: new Color(0.08f, 0.06f, 0.12f),
                        enableFog: false,
                        fogColor: new Color(0.08f, 0.10f, 0.18f),
                        fogStart: 20f,
                        fogEnd: 52f,
                        spriteDirectTint: new Vector4(1.66f, 1.48f, 1.24f, 0.90f),
                        spriteIndirectTint: new Vector4(0.68f, 0.72f, 0.84f, 0.88f),
                        realTimeShadowIntensity: 0.88f,
                        bloomThreshold: 0.74f,
                        bloomIntensity: 0.42f,
                        bloomScatter: 0.72f,
                        splitShadows: new Color(0.24f, 0.38f, 0.72f, 1f),
                        splitHighlights: new Color(1.00f, 0.76f, 0.44f, 1f),
                        splitBalance: -6f,
                        postExposure: 0.30f,
                        contrast: 12f,
                        saturation: 8f,
                        vignetteIntensity: 0.24f,
                        vignetteColor: new Color(0.07f, 0.09f, 0.16f, 1f),
                        vignetteSmoothness: 0.76f,
                        darkenIndoorFloorTiles: false,
                        enableHeroLantern: true,
                        heroLanternColor: new Color(1.00f, 0.76f, 0.42f),
                        heroLanternRange: 6.8f,
                        heroLanternIntensity: 2.8f,
                        localPoolColor: new Color(1.00f, 0.70f, 0.32f),
                        localPoolRange: 7.0f,
                        localPoolIntensity: 4.8f,
                        secondaryCoolPoolColor: new Color(0.32f, 0.72f, 1.00f),
                        secondaryCoolPoolIntensity: 3.8f,
                        spawnGodRays: false,
                        godRayColor: Color.clear);

                case NeoPixelSceneMood.UndergroundCave:
                    // Sculpted cool-slate cavern walls carved out by generous warm golden-amber torch pools (readable & dramatic!)
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(44f, -34f, 0f),
                        sunColor: new Color(0.72f, 0.80f, 0.98f),
                        sunIntensity: 0.88f,
                        shadowStrength: 0.90f,
                        ambientSky: new Color(0.24f, 0.30f, 0.46f),
                        ambientEquator: new Color(0.28f, 0.32f, 0.44f),
                        ambientGround: new Color(0.11f, 0.11f, 0.20f),
                        enableFog: false,
                        fogColor: new Color(0.08f, 0.11f, 0.20f),
                        fogStart: 18f,
                        fogEnd: 52f,
                        spriteDirectTint: new Vector4(1.48f, 1.40f, 1.28f, 0.90f),
                        spriteIndirectTint: new Vector4(0.68f, 0.74f, 0.88f, 0.88f),
                        realTimeShadowIntensity: 0.86f,
                        bloomThreshold: 0.72f,
                        bloomIntensity: 0.44f,
                        bloomScatter: 0.72f,
                        splitShadows: new Color(0.28f, 0.44f, 0.78f, 1f),
                        splitHighlights: new Color(1.00f, 0.76f, 0.42f, 1f),
                        splitBalance: 4f,
                        postExposure: 0.44f,
                        contrast: 12f,
                        saturation: 4f,
                        vignetteIntensity: 0.24f,
                        vignetteColor: new Color(0.08f, 0.10f, 0.20f, 1f),
                        vignetteSmoothness: 0.84f,
                        darkenIndoorFloorTiles: false,
                        enableHeroLantern: true,
                        heroLanternColor: new Color(1.00f, 0.72f, 0.34f),
                        heroLanternRange: 10.4f,
                        heroLanternIntensity: 6.4f,
                        localPoolColor: new Color(1.00f, 0.68f, 0.28f),
                        localPoolRange: 9.8f,
                        localPoolIntensity: 7.4f,
                        secondaryCoolPoolColor: new Color(0.32f, 0.80f, 1.00f),
                        secondaryCoolPoolIntensity: 3.8f,
                        spawnGodRays: false,
                        godRayColor: Color.clear);

                case NeoPixelSceneMood.MistyForest:
                    // Lush golden-dappled sunlit woodland: rich deep emerald canopy, warm sunbeams & earthy paths!
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(36f, -38f, 0f),
                        sunColor: new Color(0.96f, 0.98f, 0.82f),
                        sunIntensity: 1.22f,
                        shadowStrength: 0.92f,
                        ambientSky: new Color(0.18f, 0.34f, 0.50f),
                        ambientEquator: new Color(0.22f, 0.36f, 0.38f),
                        ambientGround: new Color(0.08f, 0.14f, 0.16f),
                        enableFog: false,
                        fogColor: new Color(0.10f, 0.19f, 0.24f),
                        fogStart: 22f,
                        fogEnd: 58f,
                        spriteDirectTint: new Vector4(1.36f, 1.32f, 1.24f, 0.90f),
                        spriteIndirectTint: new Vector4(0.64f, 0.70f, 0.76f, 0.88f),
                        realTimeShadowIntensity: 0.88f,
                        bloomThreshold: 0.78f,
                        bloomIntensity: 0.38f,
                        bloomScatter: 0.72f,
                        splitShadows: new Color(0.16f, 0.42f, 0.72f, 1f),
                        splitHighlights: new Color(0.98f, 0.92f, 0.70f, 1f),
                        splitBalance: 6f,
                        postExposure: 0.10f,
                        contrast: 11f,
                        saturation: 6f,
                        vignetteIntensity: 0.16f,
                        vignetteColor: new Color(0.08f, 0.16f, 0.20f, 1f),
                        vignetteSmoothness: 0.90f,
                        darkenIndoorFloorTiles: false,
                        enableHeroLantern: true,
                        heroLanternColor: new Color(1.00f, 0.90f, 0.56f),
                        heroLanternRange: 6.8f,
                        heroLanternIntensity: 2.8f,
                        localPoolColor: new Color(1.00f, 0.86f, 0.46f),
                        localPoolRange: 7.0f,
                        localPoolIntensity: 4.8f,
                        secondaryCoolPoolColor: new Color(0.32f, 0.88f, 0.74f),
                        secondaryCoolPoolIntensity: 3.4f,
                        spawnGodRays: true,
                        godRayColor: new Color(1.00f, 0.96f, 0.72f, 0.10f));

                case NeoPixelSceneMood.DarkTower:
                    // Sculpted medieval dungeon tower: readable stonework carved by wide glowing amber braziers!
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(38f, -40f, 0f),
                        sunColor: new Color(0.70f, 0.76f, 0.96f),
                        sunIntensity: 0.86f,
                        shadowStrength: 0.92f,
                        ambientSky: new Color(0.22f, 0.26f, 0.44f),
                        ambientEquator: new Color(0.26f, 0.28f, 0.42f),
                        ambientGround: new Color(0.10f, 0.09f, 0.18f),
                        enableFog: false,
                        fogColor: new Color(0.09f, 0.11f, 0.20f),
                        fogStart: 20f,
                        fogEnd: 54f,
                        spriteDirectTint: new Vector4(1.48f, 1.38f, 1.24f, 0.90f),
                        spriteIndirectTint: new Vector4(0.68f, 0.74f, 0.88f, 0.88f),
                        realTimeShadowIntensity: 0.88f,
                        bloomThreshold: 0.72f,
                        bloomIntensity: 0.44f,
                        bloomScatter: 0.72f,
                        splitShadows: new Color(0.26f, 0.40f, 0.78f, 1f),
                        splitHighlights: new Color(1.00f, 0.72f, 0.36f, 1f),
                        splitBalance: -4f,
                        postExposure: 0.40f,
                        contrast: 12f,
                        saturation: 4f,
                        vignetteIntensity: 0.24f,
                        vignetteColor: new Color(0.08f, 0.10f, 0.18f, 1f),
                        vignetteSmoothness: 0.84f,
                        darkenIndoorFloorTiles: false,
                        enableHeroLantern: true,
                        heroLanternColor: new Color(1.00f, 0.70f, 0.34f),
                        heroLanternRange: 9.6f,
                        heroLanternIntensity: 5.4f,
                        localPoolColor: new Color(1.00f, 0.64f, 0.24f),
                        localPoolRange: 9.6f,
                        localPoolIntensity: 7.4f,
                        secondaryCoolPoolColor: new Color(0.38f, 0.60f, 0.98f),
                        secondaryCoolPoolIntensity: 3.4f,
                        spawnGodRays: false,
                        godRayColor: Color.clear);

                case NeoPixelSceneMood.SealedCurseTown:
                    // Overcast cursed town: moody slate twilight while keeping painterly clarity and warm lantern contrast
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(40f, -38f, 0f),
                        sunColor: new Color(0.70f, 0.76f, 0.92f),
                        sunIntensity: 0.88f,
                        shadowStrength: 0.90f,
                        ambientSky: new Color(0.18f, 0.26f, 0.44f),
                        ambientEquator: new Color(0.24f, 0.28f, 0.38f),
                        ambientGround: new Color(0.09f, 0.09f, 0.16f),
                        enableFog: false,
                        fogColor: new Color(0.14f, 0.17f, 0.26f),
                        fogStart: 22f,
                        fogEnd: 60f,
                        spriteDirectTint: new Vector4(1.56f, 1.54f, 1.52f, 0.88f),
                        spriteIndirectTint: new Vector4(0.68f, 0.72f, 0.82f, 0.86f),
                        realTimeShadowIntensity: 0.88f,
                        bloomThreshold: 0.74f,
                        bloomIntensity: 0.40f,
                        bloomScatter: 0.70f,
                        splitShadows: new Color(0.26f, 0.44f, 0.80f, 1f),
                        splitHighlights: new Color(0.84f, 0.86f, 0.94f, 1f),
                        splitBalance: 10f,
                        postExposure: 0.10f,
                        contrast: 10f,
                        saturation: -14f,
                        vignetteIntensity: 0.22f,
                        vignetteColor: new Color(0.16f, 0.20f, 0.32f, 1f),
                        vignetteSmoothness: 0.90f,
                        darkenIndoorFloorTiles: true,
                        enableHeroLantern: true,
                        heroLanternColor: new Color(0.92f, 0.92f, 1.00f),
                        heroLanternRange: 6.0f,
                        heroLanternIntensity: 2.2f,
                        localPoolColor: new Color(0.56f, 0.70f, 0.98f),
                        localPoolRange: 6.2f,
                        localPoolIntensity: 3.6f,
                        secondaryCoolPoolColor: new Color(0.96f, 0.68f, 0.34f),
                        secondaryCoolPoolIntensity: 2.8f,
                        spawnGodRays: false,
                        godRayColor: Color.clear);

                case NeoPixelSceneMood.MysticAltarTower:
                    // Sacred sapphire sanctum + radiant turquoise/gold arcane core!
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(38f, -36f, 0f),
                        sunColor: new Color(0.66f, 0.78f, 1.00f),
                        sunIntensity: 0.78f,
                        shadowStrength: 0.92f,
                        ambientSky: new Color(0.16f, 0.22f, 0.42f),
                        ambientEquator: new Color(0.24f, 0.28f, 0.44f),
                        ambientGround: new Color(0.08f, 0.08f, 0.18f),
                        enableFog: false,
                        fogColor: new Color(0.10f, 0.12f, 0.24f),
                        fogStart: 22f,
                        fogEnd: 60f,
                        spriteDirectTint: new Vector4(1.64f, 1.58f, 1.56f, 0.90f),
                        spriteIndirectTint: new Vector4(0.66f, 0.72f, 0.86f, 0.88f),
                        realTimeShadowIntensity: 0.88f,
                        bloomThreshold: 0.66f,
                        bloomIntensity: 0.50f,
                        bloomScatter: 0.74f,
                        splitShadows: new Color(0.24f, 0.42f, 0.88f, 1f),
                        splitHighlights: new Color(1.00f, 0.84f, 0.50f, 1f),
                        splitBalance: 4f,
                        postExposure: 0.20f,
                        contrast: 13f,
                        saturation: 6f,
                        vignetteIntensity: 0.24f,
                        vignetteColor: new Color(0.09f, 0.12f, 0.24f, 1f),
                        vignetteSmoothness: 0.88f,
                        darkenIndoorFloorTiles: false,
                        enableHeroLantern: true,
                        heroLanternColor: new Color(0.46f, 0.88f, 1.00f),
                        heroLanternRange: 6.4f,
                        heroLanternIntensity: 2.8f,
                        localPoolColor: new Color(0.32f, 0.84f, 1.00f),
                        localPoolRange: 7.4f,
                        localPoolIntensity: 5.4f,
                        secondaryCoolPoolColor: new Color(1.00f, 0.78f, 0.36f),
                        secondaryCoolPoolIntensity: 4.4f,
                        spawnGodRays: true,
                        godRayColor: new Color(0.56f, 0.86f, 1.00f, 0.085f));

                case NeoPixelSceneMood.WorldOverworld:
                    // Vibrant storybook sunlit golden-hour continent: lush green plains, warm roads, sapphire seas!
                    return new NeoPixelLightingProfile(
                        mood: mood,
                        sunEuler: new Vector3(36f, -40f, 0f),
                        sunColor: new Color(1.00f, 0.93f, 0.80f),
                        sunIntensity: 1.44f,
                        shadowStrength: 0.90f,
                        ambientSky: new Color(0.22f, 0.33f, 0.54f),
                        ambientEquator: new Color(0.28f, 0.30f, 0.38f),
                        ambientGround: new Color(0.12f, 0.10f, 0.16f),
                        enableFog: false,
                        fogColor: new Color(0.20f, 0.30f, 0.48f),
                        fogStart: 36f,
                        fogEnd: 90f,
                        spriteDirectTint: new Vector4(1.24f, 1.20f, 1.16f, 0.90f),
                        spriteIndirectTint: new Vector4(0.64f, 0.66f, 0.76f, 0.88f),
                        realTimeShadowIntensity: 0.88f,
                        bloomThreshold: 0.80f,
                        bloomIntensity: 0.34f,
                        bloomScatter: 0.70f,
                        splitShadows: new Color(0.22f, 0.40f, 0.84f, 1f),
                        splitHighlights: new Color(1.00f, 0.88f, 0.68f, 1f),
                        splitBalance: 12f,
                        postExposure: 0.06f,
                        contrast: 11f,
                        saturation: 7f,
                        vignetteIntensity: 0.0f,
                        vignetteColor: new Color(0.14f, 0.18f, 0.30f, 1f),
                        vignetteSmoothness: 0.90f,
                        darkenIndoorFloorTiles: false,
                        enableHeroLantern: false,
                        heroLanternColor: Color.clear,
                        heroLanternRange: 0f,
                        heroLanternIntensity: 0f,
                        localPoolColor: new Color(1.00f, 0.76f, 0.34f),
                        localPoolRange: 6.0f,
                        localPoolIntensity: 3.4f,
                        secondaryCoolPoolColor: new Color(0.42f, 0.86f, 1.00f),
                        secondaryCoolPoolIntensity: 2.8f,
                        spawnGodRays: true,
                        godRayColor: new Color(1.00f, 0.92f, 0.70f, 0.08f));

                case NeoPixelSceneMood.SunlitTown:
                default:
                    // Golden-afternoon castle town: warm honey sun x deep cool indigo shadow x glowing cozy interiors!
                    return new NeoPixelLightingProfile(
                        mood: NeoPixelSceneMood.SunlitTown,
                        sunEuler: new Vector3(34f, -42f, 0f),
                        sunColor: new Color(1.00f, 0.92f, 0.78f),
                        sunIntensity: 1.48f,
                        shadowStrength: 0.92f,
                        ambientSky: new Color(0.20f, 0.29f, 0.48f),
                        ambientEquator: new Color(0.28f, 0.28f, 0.36f),
                        ambientGround: new Color(0.11f, 0.09f, 0.16f),
                        enableFog: false,
                        fogColor: new Color(0.18f, 0.24f, 0.38f),
                        fogStart: 32f,
                        fogEnd: 82f,
                        spriteDirectTint: new Vector4(1.22f, 1.20f, 1.18f, 0.90f),
                        spriteIndirectTint: new Vector4(0.64f, 0.66f, 0.76f, 0.88f),
                        realTimeShadowIntensity: 0.90f,
                        bloomThreshold: 0.82f,
                        bloomIntensity: 0.34f,
                        bloomScatter: 0.70f,
                        splitShadows: new Color(0.22f, 0.40f, 0.82f, 1f),
                        splitHighlights: new Color(1.00f, 0.88f, 0.68f, 1f),
                        splitBalance: 10f,
                        postExposure: 0.06f,
                        contrast: 11f,
                        saturation: 6f,
                        vignetteIntensity: 0.0f,
                        vignetteColor: new Color(0.14f, 0.18f, 0.30f, 1f),
                        vignetteSmoothness: 0.90f,
                        darkenIndoorFloorTiles: true,
                        enableHeroLantern: false,
                        heroLanternColor: Color.clear,
                        heroLanternRange: 0f,
                        heroLanternIntensity: 0f,
                        localPoolColor: new Color(1.00f, 0.68f, 0.30f),
                        localPoolRange: 6.0f,
                        localPoolIntensity: 4.0f,
                        secondaryCoolPoolColor: new Color(0.38f, 0.82f, 1.00f),
                        secondaryCoolPoolIntensity: 3.2f,
                        spawnGodRays: true,
                        godRayColor: new Color(1.00f, 0.92f, 0.70f, 0.085f));
            }
        }
    }
}
