using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RainbowEngine.Core.Database;
using RainbowEngine.Unity.Battle;
using UnityEngine;

namespace RainbowEngine.Core.Tests
{
    public sealed class BattleSandboxTests
    {
        private ContentDatabase _db;
        private string _streamingPackDir;

        [OneTimeSetUp]
        public void Setup()
        {
            _streamingPackDir = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1");
            _db = ContentDatabase.LoadFromDirectory(_streamingPackDir);
        }

        [Test]
        public void BattleSandboxPresets_LoadCleanly_CoverAllArenasAndValidEntities()
        {
            string streamingPath = Path.Combine(_streamingPackDir, "battle_sandbox_presets.json");
            Assert.IsTrue(File.Exists(streamingPath), "StreamingAssets battle_sandbox_presets.json must exist.");

            string repoPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "content", "rc1", "battle_sandbox_presets.json"));
            Assert.IsTrue(File.Exists(repoPath), "content/rc1/battle_sandbox_presets.json must exist.");
            Assert.AreEqual(File.ReadAllText(repoPath), File.ReadAllText(streamingPath), "content/rc1 and StreamingAssets preset catalogs must stay byte-identical.");

            var catalog = HD2DBattleSandboxBootstrap.LoadPresetsFromFile(streamingPath);
            Assert.IsNotNull(catalog);
            Assert.IsNotNull(catalog.Presets);
            Assert.GreaterOrEqual(catalog.Presets.Count, 15, "Expected curated preset catalog covering arenas, bosses, formations, and QA.");

            var validBgIds = new HashSet<int>(_db.BattleConfig.Arenas.Select(a => a.Id));
            var coveredBgIds = new HashSet<int>();
            var uniqueIds = new HashSet<string>();

            foreach (var p in catalog.Presets)
            {
                Assert.IsNotEmpty(p.Id);
                Assert.IsTrue(uniqueIds.Add(p.Id), $"Duplicate preset ID '{p.Id}'.");
                Assert.IsNotEmpty(p.Label, $"Preset '{p.Id}' must have a display label.");
                Assert.IsTrue(validBgIds.Contains(p.BgId), $"Preset '{p.Id}' references unknown arena bgId {p.BgId}.");
                coveredBgIds.Add(p.BgId);

                Assert.IsNotNull(p.HeroIds);
                Assert.That(p.HeroIds.Count, Is.InRange(1, 4), $"Preset '{p.Id}' must have 1..4 heroes.");
                foreach (int hid in p.HeroIds)
                {
                    var hDef = _db.GetActor(hid);
                    Assert.IsNotNull(hDef, $"Preset '{p.Id}' references missing hero #{hid}.");
                    Assert.IsTrue(hDef.IsPlayable, $"Preset '{p.Id}' hero #{hid} ({hDef.Name}) is not playable.");
                }

                Assert.IsNotNull(p.EnemyIds);
                Assert.That(p.EnemyIds.Count, Is.InRange(1, 5), $"Preset '{p.Id}' must have 1..5 enemies.");
                foreach (int eid in p.EnemyIds)
                {
                    var eDef = _db.GetActor(eid);
                    Assert.IsNotNull(eDef, $"Preset '{p.Id}' references missing enemy #{eid}.");
                    Assert.IsFalse(eDef.IsPlayable, $"Preset '{p.Id}' enemy #{eid} ({eDef.Name}) cannot be playable.");
                }

                Assert.That(p.HeroLevel, Is.InRange(1, _db.Rules.MaxLevel));
                if (p.FallenHeroIndices != null)
                {
                    foreach (int fi in p.FallenHeroIndices)
                        Assert.That(fi, Is.InRange(0, p.HeroIds.Count - 1), $"Preset '{p.Id}' fallenHeroIndex {fi} out of range.");
                }
                if (p.ExtraHeroSkills != null)
                {
                    foreach (var kv in p.ExtraHeroSkills)
                    {
                        Assert.IsTrue(int.TryParse(kv.Key, out int idx) && idx >= 0 && idx < p.HeroIds.Count, $"Preset '{p.Id}' extraHeroSkills key '{kv.Key}' out of range.");
                        foreach (int sid in kv.Value)
                            Assert.IsNotNull(_db.GetItem(sid), $"Preset '{p.Id}' extra skill #{sid} missing from items.json.");
                    }
                }
            }

            Assert.IsTrue(uniqueIds.Contains(catalog.DefaultPresetId), $"DefaultPresetId '{catalog.DefaultPresetId}' not found in presets.");
            foreach (int bg in validBgIds)
                Assert.IsTrue(coveredBgIds.Contains(bg), $"Arena bgId={bg} has no preset coverage in battle_sandbox_presets.json.");
        }

        [Test]
        public void BattleSandboxSceneAsset_ExistsAndContainsBootstrap()
        {
            string scenePath = Path.Combine(Application.dataPath, "Scenes", "BattleSandbox.unity");
            Assert.IsTrue(File.Exists(scenePath), "Assets/Scenes/BattleSandbox.unity must exist.");
            string yaml = File.ReadAllText(scenePath);
            Assert.IsTrue(yaml.Contains("BattleSandboxBootstrap"), "BattleSandbox.unity must contain BattleSandboxBootstrap GameObject.");
        }

        [Test]
        public void BattleSandboxService_ListCatalog_ReturnsStructuredPresetsAndActors()
        {
            var res = HD2DBattleSandboxService.ListCatalog("rc1");
            Assert.IsTrue((bool)res["ok"]);
            Assert.GreaterOrEqual((int)res["presetCount"], 16);
            Assert.GreaterOrEqual((int)res["enemyCount"], 60);
        }

        [Test]
        public void Issue49_EnemyEcologicalArchetypesAndPixelDissolveShader_AreValidAndComplete()
        {
            // 1. NeoPixelSpriteLit must expose pixel-locked defeat dissolve channels defaulting cleanly to 0
            var shader = Shader.Find("RainbowEngine/NeoPixelSpriteLit") ?? Resources.Load<Shader>("Shaders/NeoPixelSpriteLit");
            Assert.IsNotNull(shader, "NeoPixelSpriteLit shader must load cleanly!");
            var mat = new Material(shader);
            try
            {
                Assert.IsTrue(mat.HasProperty("_DissolveAmt"), "NeoPixelSpriteLit must expose _DissolveAmt!");
                Assert.IsTrue(mat.HasProperty("_DissolveEdgeColor"), "NeoPixelSpriteLit must expose _DissolveEdgeColor!");
                Assert.IsTrue(mat.HasProperty("_DissolvePixelGrid"), "NeoPixelSpriteLit must expose _DissolvePixelGrid!");
                Assert.AreEqual(0f, mat.GetFloat("_DissolveAmt"), 0.0001f, "_DissolveAmt must default to 0 (no dissolve in idle/exploration)!");
                Assert.GreaterOrEqual(mat.GetFloat("_DissolvePixelGrid"), 12f);
            }
            finally
            {
                Object.DestroyImmediate(mat);
            }

            // 2. All 4 ecological archetypes must be populated across RC1 enemies & bosses
            var counts = new Dictionary<EnemyAttackArchetype, int>
            {
                [EnemyAttackArchetype.BeastPounce] = 0,
                [EnemyAttackArchetype.Aerial] = 0,
                [EnemyAttackArchetype.CasterRanged] = 0,
                [EnemyAttackArchetype.HeavySlam] = 0,
            };
            foreach (var a in _db.Actors.Values)
            {
                if (a.IsPlayable) continue;
                counts[HD2DBattleActorView.ResolveEnemyArchetype(a)]++;
            }
            foreach (var kv in counts)
            {
                Assert.Greater(kv.Value, 0, $"Archetype {kv.Key} must classify at least one RC1 enemy!");
            }

            // Iconic archetype spot-checks across all 4 families
            Assert.AreEqual(EnemyAttackArchetype.Aerial, HD2DBattleActorView.ResolveEnemyArchetype(_db.GetActor(34)), "绿蝙蝠 -> Aerial");
            Assert.AreEqual(EnemyAttackArchetype.Aerial, HD2DBattleActorView.ResolveEnemyArchetype(_db.GetActor(31)), "毒黄蜂 -> Aerial");
            Assert.AreEqual(EnemyAttackArchetype.BeastPounce, HD2DBattleActorView.ResolveEnemyArchetype(_db.GetActor(38)), "巫狼 -> BeastPounce");
            Assert.AreEqual(EnemyAttackArchetype.BeastPounce, HD2DBattleActorView.ResolveEnemyArchetype(_db.GetActor(39)), "巨型蜘蛛 -> BeastPounce");
            Assert.AreEqual(EnemyAttackArchetype.CasterRanged, HD2DBattleActorView.ResolveEnemyArchetype(_db.GetActor(48)), "精灵弓手 -> CasterRanged");
            Assert.IsTrue(HD2DBattleActorView.IsArrowArchetype(_db.GetActor(48)), "精灵弓手 must launch arrow streak projectile!");
            Assert.AreEqual(EnemyAttackArchetype.CasterRanged, HD2DBattleActorView.ResolveEnemyArchetype(_db.GetActor(41)), "绿袍巫师 -> CasterRanged");
            Assert.IsFalse(HD2DBattleActorView.IsArrowArchetype(_db.GetActor(41)), "绿袍巫师 must launch arcane orb projectile!");
            Assert.AreEqual(EnemyAttackArchetype.HeavySlam, HD2DBattleActorView.ResolveEnemyArchetype(_db.GetActor(42)), "树精 -> HeavySlam");
            Assert.AreEqual(EnemyAttackArchetype.HeavySlam, HD2DBattleActorView.ResolveEnemyArchetype(_db.GetActor(14)), "扎鲁 -> HeavySlam");
            Assert.AreEqual(EnemyAttackArchetype.HeavySlam, HD2DBattleActorView.ResolveEnemyArchetype(_db.GetActor(10)), "黑暗魔神索蒙 -> HeavySlam");

            // 3. Dedicated #49 BattleSandbox showcase preset must cover all 4 archetypes in one battle
            string streamingPath = Path.Combine(_streamingPackDir, "battle_sandbox_presets.json");
            var catalog = HD2DBattleSandboxBootstrap.LoadPresetsFromFile(streamingPath);
            var showcase = catalog.Presets.FirstOrDefault(p => p.Id == "archetype_dissolve_showcase");
            Assert.IsNotNull(showcase, "BattleSandbox must include 'archetype_dissolve_showcase' preset for #49 interactive demo!");
            var showcaseArchetypes = new HashSet<EnemyAttackArchetype>(
                showcase.EnemyIds.Select(id => HD2DBattleActorView.ResolveEnemyArchetype(_db.GetActor(id))));
            Assert.AreEqual(4, showcaseArchetypes.Count, "archetype_dissolve_showcase must include all 4 enemy ecological archetypes!");

            // 4. KO fallen heroes (both 3D stage sprite and downed HUD bust material) must render in 100% pure monochrome grey,
            //    and enemy IsPerformingAction must toggle cleanly so HP plates hide smoothly while acting
            if (RainbowEngine.Unity.UI.JRPGUiArt.FeatheredBustDownMaterial != null)
            {
                Assert.AreEqual(1.0f, RainbowEngine.Unity.UI.JRPGUiArt.FeatheredBustDownMaterial.GetFloat("_Desaturate"), 0.001f,
                    "Downed hero HUD portrait must be 100% grayscale (_Desaturate == 1.0)!");
            }
            var heroGo = new GameObject("TestKoGrayscaleHero");
            try
            {
                var hv = heroGo.AddComponent<HD2DBattleActorView>();
                hv.InitHero(0, 1, Vector3.zero, 0.86f);
                hv.SetAlive(false);
                var mr = heroGo.GetComponent<MeshRenderer>();
                Assert.IsNotNull(mr);
                Assert.IsNotNull(mr.sharedMaterial);
                Assert.AreEqual(1.0f, mr.sharedMaterial.GetFloat("_DesaturateAmt"), 0.001f,
                    "Fallen 3D battle hero sprite must be 100% monochrome grey (_DesaturateAmt == 1.0)!");
                hv.SetAlive(true);
                Assert.AreEqual(0.0f, mr.sharedMaterial.GetFloat("_DesaturateAmt"), 0.001f,
                    "Revived 3D battle hero sprite must restore full color (_DesaturateAmt == 0.0)!");

                hv.SetPerformingAction(true);
                Assert.IsTrue(hv.IsPerformingAction);
                hv.SetPerformingAction(false);
                Assert.IsFalse(hv.IsPerformingAction);
            }
            finally
            {
                Object.DestroyImmediate(heroGo);
            }
        }

        [Test]
        public void Issue50_FlagshipVfxShadersPackRoutingAndPilotPreset_AreValidAndComplete()
        {
            // 1. Flagship / Blender HD-2D pack routing & cycling
            Assert.AreEqual("路线C·Blender 2×", HD2DBattleVfxSystem.GetPackDisplayName(HD2DBattleVfxSystem.PackBlender));
            Assert.AreEqual("旗舰·FF HD-2D", HD2DBattleVfxSystem.GetPackDisplayName(HD2DBattleVfxSystem.PackFlagship));
            Assert.AreEqual(HD2DBattleVfxSystem.PackPixelFx, HD2DBattleVfxSystem.CycleNextPackId(HD2DBattleVfxSystem.PackBlender));
            Assert.AreEqual(HD2DBattleVfxSystem.PackBlender, HD2DBattleVfxSystem.CycleNextPackId(HD2DBattleVfxSystem.PackOctopath));

            // 2. All 3 upgraded Flagship HD-2D shaders must compile & expose pixel-harmonization uniforms
            var scrollSh = Shader.Find("RainbowEngine/OctopathVfxScroll") ?? Resources.Load<Shader>("Shaders/OctopathVfxScroll");
            var slashSh = Shader.Find("RainbowEngine/OctopathSlashArc") ?? Resources.Load<Shader>("Shaders/OctopathSlashArc");
            var sigilSh = Shader.Find("RainbowEngine/OctopathMagicSigil") ?? Resources.Load<Shader>("Shaders/OctopathMagicSigil");
            Assert.IsNotNull(scrollSh, "OctopathVfxScroll shader must load!");
            Assert.IsNotNull(slashSh, "OctopathSlashArc shader must load!");
            Assert.IsNotNull(sigilSh, "OctopathMagicSigil shader must load!");

            var scrollMat = new Material(scrollSh);
            var slashMat = new Material(slashSh);
            try
            {
                Assert.IsTrue(scrollMat.HasProperty("_PixelGrid"), "OctopathVfxScroll must expose _PixelGrid!");
                Assert.IsTrue(scrollMat.HasProperty("_CelBands"), "OctopathVfxScroll must expose _CelBands!");
                Assert.IsTrue(slashMat.HasProperty("_PixelGrid"), "OctopathSlashArc must expose _PixelGrid!");
                Assert.GreaterOrEqual(scrollMat.GetFloat("_PixelGrid"), 24f);
                Assert.GreaterOrEqual(scrollMat.GetFloat("_CelBands"), 2f);
                Assert.GreaterOrEqual(slashMat.GetFloat("_PixelGrid"), 24f);
            }
            finally
            {
                Object.DestroyImmediate(scrollMat);
                Object.DestroyImmediate(slashMat);
            }

            // 3. Dedicated #50 4-Pilot Showcase Preset must exist & cover fallen monochrome hero + wounded hero + all pilot skills
            string streamingPath = Path.Combine(_streamingPackDir, "battle_sandbox_presets.json");
            var catalog = HD2DBattleSandboxBootstrap.LoadPresetsFromFile(streamingPath);
            var pilot = catalog.Presets.FirstOrDefault(p => p.Id == "vfx_pilot_4combo_showcase");
            Assert.IsNotNull(pilot, "BattleSandbox must include 'vfx_pilot_4combo_showcase' preset for #50 pilot review!");
            Assert.AreEqual(4, pilot.HeroIds.Count);
            Assert.AreEqual(4, pilot.EnemyIds.Count);
            Assert.IsTrue(pilot.FallenHeroIndices.Contains(0), "Hero 0 (阿凯) must start fallen monochrome for Holy Revive showcase!");
            Assert.IsTrue(pilot.WoundedHeroIndices.Contains(1), "Hero 1 (丽莎) must start wounded for Heal showcase!");
            Assert.GreaterOrEqual(pilot.EnemyHpOverride, 2000, "Enemies must survive all 4 flagship pilot skills without premature KO!");

            // 4. Full Route C (Blender 5.3 2x Multi-Pass) 26-VFX Catalog Coverage Check:
            // Every single vfxKey referenced across all 54 skill_presentations + battle consumables must exist in Flipbooks_Blender!
            string blenderDir = Path.Combine(Application.dataPath, "Resources", "VFX", "Flipbooks_Blender");
            Assert.IsTrue(Directory.Exists(blenderDir), "Flipbooks_Blender folder must exist!");
            string presPath = Path.Combine(_streamingPackDir, "skill_presentations.json");
            string presJson = File.ReadAllText(presPath);
            var requiredKeys = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
            {
                "heal", "heal_all", "mp_restore", "holy", "slash", "crit_slash", "hit_spark",
                "double_slash", "thunder_slash", "fire_ball", "fire_ring", "fire_pillar", "meteor",
                "wind_cutter", "storm", "dark_storm", "thunder_bolt", "thunder",
                "explosion", "mega_explosion", "buff_atk", "defend",
                "dark_fire", "dark", "earth_light", "rainbow_nova"
            };
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(presJson, "\"vfxKey\"\\s*:\\s*\"([^\"]+)\""))
            {
                requiredKeys.Add(m.Groups[1].Value);
            }
            Assert.AreEqual(50, HD2DBattleVfxSystem.All50Catalog.Length, "All50Catalog must list all 50 combat VFX!");
            foreach (var entry in HD2DBattleVfxSystem.All50Catalog)
            {
                requiredKeys.Add(entry.Key);
            }
            foreach (string key in requiredKeys)
            {
                string jsonFile = Path.Combine(blenderDir, $"{key}.json");
                string pngFile = Path.Combine(blenderDir, $"{key}.png");
                string glowFile = Path.Combine(blenderDir, $"{key}_glow.png");
                Assert.IsTrue(File.Exists(jsonFile), $"Missing Blender VFX metadata: {key}.json");
                Assert.IsTrue(File.Exists(pngFile), $"Missing Blender VFX front sheet: {key}.png");
                Assert.IsTrue(File.Exists(glowFile), $"Missing Blender VFX front glow sheet: {key}_glow.png");
                string metaText = File.ReadAllText(jsonFile);
                if (metaText.Contains("\"hasBack\": true"))
                {
                    Assert.IsTrue(File.Exists(Path.Combine(blenderDir, $"{key}_back.png")), $"Missing Blender VFX back sheet: {key}_back.png");
                    Assert.IsTrue(File.Exists(Path.Combine(blenderDir, $"{key}_back_glow.png")), $"Missing Blender VFX back glow sheet: {key}_back_glow.png");
                }
            }
            Assert.GreaterOrEqual(requiredKeys.Count, 50, "Hybrid VFX catalog must cover all 50 combat VFX!");

            string floorDir = Path.Combine(Application.dataPath, "Resources", "VFX", "FloorDecals");
            foreach (string fd in new[] { "floor_rune_celestial", "floor_rune_arcane", "floor_rune_abyss", "floor_rune_nature", "floor_cracks_magma", "floor_cracks_shock" })
            {
                Assert.IsTrue(File.Exists(Path.Combine(floorDir, $"{fd}.png")), $"Missing FloorDecal: {fd}.png");
            }

            string partDir = Path.Combine(Application.dataPath, "Resources", "VFX", "Particles");
            foreach (string p in new[] { "p_star4", "p_crystal", "p_feather", "p_smoke_puff", "p_wind_swirl", "p_dust_cloud" })
            {
                Assert.IsTrue(File.Exists(Path.Combine(partDir, $"{p}.png")), $"Missing Particle sprite: {p}.png");
            }

            for (int hid = 1; hid <= 5; hid++)
            {
                var poseSheet = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadHeroBattlePoseSheet(hid);
                Assert.IsNotNull(poseSheet.Texture, $"Missing Hero #{hid} battle pose sheet HD/sprite/battle_{hid}.png");
                Assert.IsNotNull(poseSheet.NormalMap, $"Missing Hero #{hid} battle pose normal NeoPixelNormals/HD/sprite/battle_{hid}_nrm.png");
                Assert.AreEqual(768, poseSheet.Texture.width, $"Hero #{hid} battle pose sheet width must be 768 (8x96)");
                Assert.AreEqual(88, poseSheet.Texture.height, $"Hero #{hid} battle pose sheet height must be 88");
            }
        }
    }
}
