using System.IO;
using System.Linq;
using NUnit.Framework;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.HD2D;
using RainbowEngine.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RainbowEngine.Core.Tests
{
    public sealed class BattleUiPolishTests
    {
        private static ContentDatabase LoadRc1Database()
        {
            string packDir = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1");
            return ContentDatabase.LoadFromDirectory(packDir);
        }

        [Test]
        public void BattleCursorMemory_RemembersPerHeroMultiLevelSelections_AndResetsChildOnParentSwitch()
        {
            var mem = new BattleCursorMemory();

            // Hero 1 (Akai) chooses Magic -> Skill #44 (index 2)
            mem.RecordMainCommand(1, 1);
            mem.RecordSkillSelection(1, 2, 44);
            mem.RecordEnemyTarget(1, 1);

            // Hero 2 (Lisa) chooses Item -> Item #30 (index 1), Ally 0
            mem.RecordMainCommand(2, 2);
            mem.RecordItemSelection(2, 1, 30);
            mem.RecordAllyTarget(2, 0);

            // Hero 3 (Leiman) chooses Attack (index 0)
            mem.RecordMainCommand(3, 0);

            Assert.AreEqual(1, mem.GetMainCommandIndex(1, canRun: true));
            Assert.AreEqual(2, mem.ResolveSkillIndex(1, new[] { 40, 53, 44, 47 }));
            Assert.AreEqual(1, mem.ResolveEnemyTarget(1, new[] { true, true, true }, 0));

            Assert.AreEqual(2, mem.GetMainCommandIndex(2, canRun: true));
            Assert.AreEqual(1, mem.ResolveItemIndex(2, new[] { 29, 30, 31 }));
            Assert.AreEqual(0, mem.ResolveAllyTarget(2, new[] { true, true, true }, 1));

            Assert.AreEqual(0, mem.GetMainCommandIndex(3, canRun: true));

            // If Hero 1's remembered enemy dies, falls back gracefully to active enemy
            Assert.AreEqual(2, mem.ResolveEnemyTarget(1, new[] { false, false, true }, 0));

            // Exact j.java:462-466: switching parent command from Magic(1) to Item(2) resets newly entered child cursor to 0
            mem.RecordMainCommand(1, 2);
            Assert.AreEqual(2, mem.GetMainCommandIndex(1, canRun: true));
            Assert.AreEqual(0, mem.ResolveItemIndex(1, new[] { 29, 30, 31 }));

            // If Run(3) was remembered but next battle forbids running (Boss), clamps cleanly back to Attack(0)
            mem.RecordMainCommand(3, 3);
            Assert.AreEqual(3, mem.GetMainCommandIndex(3, canRun: true));
            Assert.AreEqual(0, mem.GetMainCommandIndex(3, canRun: false));
        }

        [Test]
        public void BattlePlateLayoutSolver_FiveEnemySwarm_SeparatesAllOverlappingPlatesWithinBounds()
        {
            // Simulate 5 enemies tightly clustered in front/back rows (like form_4v5_swarm)
            var boxes = new[]
            {
                new BattlePlateLayoutSolver.PlateBox { X = -420f, Y = -110f, Width = 212f, Height = 46f, IsPriority = true },
                new BattlePlateLayoutSolver.PlateBox { X = -405f, Y = -102f, Width = 126f, Height = 32f, IsPriority = false },
                new BattlePlateLayoutSolver.PlateBox { X = -390f, Y = -115f, Width = 126f, Height = 32f, IsPriority = false },
                new BattlePlateLayoutSolver.PlateBox { X = -290f, Y = -108f, Width = 126f, Height = 32f, IsPriority = false },
                new BattlePlateLayoutSolver.PlateBox { X = -280f, Y = -98f,  Width = 126f, Height = 32f, IsPriority = false },
            };

            const float minX = -920f, maxX = 920f, minY = -320f, maxY = 420f;
            BattlePlateLayoutSolver.ResolveOverlaps(boxes, minX, maxX, minY, maxY, padding: 6f, iterations: 16);

            for (int i = 0; i < boxes.Length; i++)
            {
                Assert.GreaterOrEqual(boxes[i].X - boxes[i].Width * 0.5f, minX - 0.5f, $"Box {i} left out of bounds");
                Assert.LessOrEqual(boxes[i].X + boxes[i].Width * 0.5f, maxX + 0.5f, $"Box {i} right out of bounds");
                Assert.GreaterOrEqual(boxes[i].Y - boxes[i].Height * 0.5f, minY - 0.5f, $"Box {i} bottom out of bounds");
                Assert.LessOrEqual(boxes[i].Y + boxes[i].Height * 0.5f, maxY + 0.5f, $"Box {i} top out of bounds");

                for (int j = i + 1; j < boxes.Length; j++)
                {
                    float dx = Mathf.Abs(boxes[i].X - boxes[j].X);
                    float dy = Mathf.Abs(boxes[i].Y - boxes[j].Y);
                    bool overlapX = dx < (boxes[i].Width + boxes[j].Width) * 0.5f - 0.5f;
                    bool overlapY = dy < (boxes[i].Height + boxes[j].Height) * 0.5f - 0.5f;
                    Assert.IsFalse(overlapX && overlapY, $"Enemy plates {i} and {j} still overlap after resolution!");
                }
            }
        }

        [Test]
        public void BattleHudCinemaArt_AndAllHdPortraits_LoadCleanlyWithoutDebugVfxButton()
        {
            var db = LoadRc1Database();
            Assert.IsNotNull(db);

            // Verify all new Cinema HD-2D procedural sprites & Buff icons generate cleanly
            Assert.IsNotNull(JRPGUiArt.BattleGlassPanel);
            Assert.IsNotNull(JRPGUiArt.BattleDetailPanel);
            Assert.IsNotNull(JRPGUiArt.BattleHeroCardIdle);
            Assert.IsNotNull(JRPGUiArt.BattleHeroCardActive);
            Assert.IsNotNull(JRPGUiArt.BattleHeroCardDanger);
            Assert.IsNotNull(JRPGUiArt.BattleHeroCardDown);
            Assert.IsNotNull(JRPGUiArt.BattleHeroCardTarget);
            Assert.IsNotNull(JRPGUiArt.BattleCommandGlow);
            Assert.IsNotNull(JRPGUiArt.BattleRoundRibbon);
            Assert.IsNotNull(JRPGUiArt.BattleSpeedPill);
            Assert.IsNotNull(JRPGUiArt.BattleSpeedPillActive);
            Assert.IsNotNull(JRPGUiArt.BattleDiamondGold);
            Assert.IsNotNull(JRPGUiArt.BattleDiamondTarget);
            Assert.IsNotNull(JRPGUiArt.BattleDiamondNextRound);
            Assert.IsNotNull(JRPGUiArt.IconBuffAtk);
            Assert.IsNotNull(JRPGUiArt.IconBuffDef);
            Assert.IsNotNull(JRPGUiArt.IconBuffSpd);
            Assert.IsNotNull(JRPGUiArt.IconBossCrown);
            Assert.IsNotNull(JRPGUiArt.IconSparkleStar);

            // Verify Borderless Editorial Battle UI v2 kit (LXGWNeoZhiSong font, feathered bust shader, ink veils & 4-point star)
            Assert.IsNotNull(JRPGUiArt.EditorialFont);
            Assert.AreEqual("LXGWNeoZhiSong", JRPGUiArt.EditorialFont.name,
                "Battle HUD EditorialFont must load bundled LXGWNeoZhiSong.ttf!");
            Assert.IsNotNull(JRPGUiArt.FeatheredBustMaterial);
            Assert.IsNotNull(JRPGUiArt.FeatheredBustDownMaterial);
            Assert.IsNotNull(JRPGUiArt.BattleVeilCornerTL);
            Assert.IsNotNull(JRPGUiArt.BattleVeilCornerTR);
            Assert.IsNotNull(JRPGUiArt.BattleVeilCornerBL);
            Assert.IsNotNull(JRPGUiArt.BattleVeilBottomStrip);
            Assert.IsNotNull(JRPGUiArt.BattleVeilLocalMist);
            Assert.IsNotNull(JRPGUiArt.BattleVeilVictoryBand);
            Assert.IsNotNull(JRPGUiArt.BattleHairlineFadeRight);
            Assert.IsNotNull(JRPGUiArt.BattleHairlineFadeLeft);
            Assert.IsNotNull(JRPGUiArt.BattleHairlineCenter);
            Assert.IsNotNull(JRPGUiArt.BattleHairlineVertical);
            Assert.IsNotNull(JRPGUiArt.BattleCursorStar4);
            Assert.IsNotNull(JRPGUiArt.BattleHairlineDiamond);
            Assert.IsNotNull(JRPGUiArt.BattleAstrolabeNeedle);
            Assert.IsNotNull(JRPGUiArt.BattleSpeedDiamondClock);
            Assert.IsNotNull(JRPGUiArt.BattleBuffDiamondAtk);
            Assert.IsNotNull(JRPGUiArt.BattleBuffDiamondDef);
            Assert.IsNotNull(JRPGUiArt.BattleBuffDiamondSpd);
            Assert.IsNotNull(JRPGUiArt.BattleVictoryOrnament);
            Assert.IsNotNull(JRPGUiArt.BattleHeroAuraGold);
            Assert.IsNotNull(JRPGUiArt.BattleHeroAuraDanger);
            Assert.IsNotNull(JRPGUiArt.BattleHeroAuraTarget);
            Assert.IsNotNull(JRPGUiArt.BattleKeyMicroOutline);
            Assert.IsNotNull(JRPGUiArt.BattleWireDiamondGold);
            Assert.IsNotNull(JRPGUiArt.BattleWireDiamondTarget);
            Assert.IsNotNull(JRPGUiArt.BattleWireDiamondAlly);
            Assert.IsNotNull(JRPGUiArt.BattleWireDiamondEnemy);
            Assert.IsNotNull(JRPGUiArt.BattleWireDiamondNext);

            // Verify 100% HD 512x512 cel portraits for all 5 playable heroes & all combat enemies
            bool prevHd = HD2DSpriteSource.UseHDAssets;
            try
            {
                HD2DSpriteSource.SetUseHDAssets(true, notify: false);
                for (int heroId = 1; heroId <= 5; heroId++)
                {
                    var p = HD2DSpriteSource.LoadPortrait(heroId);
                    Assert.IsNotNull(p, $"Missing HD hero portrait HD/portrait/{heroId}");
                }

                var enemies = db.Actors.Values.Where(a => a.FighterImgId >= 11 && a.FighterImgId < 60).ToList();
                Assert.Greater(enemies.Count, 30);
                foreach (var e in enemies)
                {
                    var bp = HD2DSpriteSource.LoadBossPortrait(e.FighterImgId);
                    Assert.IsNotNull(bp, $"Missing HD enemy portrait HD/portrait/boss_{e.FighterImgId} for {e.Name}");
                }
            }
            finally
            {
                HD2DSpriteSource.SetUseHDAssets(prevHd, notify: false);
            }

            // Instantiate HD2DBattleHud shell in EditMode and assert zero debug VFX button exists
            var go = new GameObject("TestBattleHudHost");
            try
            {
                var hud = go.AddComponent<HD2DBattleHud>();
                hud.Initialize(JRPGUiArt.GameFont);
                Assert.IsFalse(hud.HasDebugVfxPackButton);
                Assert.IsNull(go.transform.Find("RainbowBattleHUD_Canvas/BattleHudRoot/BtnVfxPack"),
                    "Formal battle HUD must NOT contain the debug BtnVfxPack button!");
                Assert.IsNotNull(go.transform.Find("RainbowBattleHUD_Canvas/BattleHudRoot/BtnSpeed"),
                    "Formal battle HUD must keep the clean 1x/2x speed pill!");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BattleHud_HpMpLabelsAndValues_UseCinzelFont()
        {
            var db = LoadRc1Database();
            Assert.IsNotNull(db);
            Assert.IsNotNull(JRPGUiArt.CinzelFont, "JRPGUiArt.CinzelFont must load bundled Fonts/Cinzel.ttf");
            Assert.AreEqual("Cinzel", JRPGUiArt.CinzelFont.name);

            var state = new GameState("rc1", db.Manifest.FlagCount);
            state.Party.Add(PartyMemberState.FromActorDef(db.GetActor(1)));
            state.Party.Add(PartyMemberState.FromActorDef(db.GetActor(2)));
            var session = new BattleSession(db, state, new[] { 11 }, canRun: true, loseIsGameOver: false, rng: new SeededRandomSource(7));

            var go = new GameObject("TestBattleHudCinzelHost");
            try
            {
                var hud = go.AddComponent<HD2DBattleHud>();
                hud.Initialize(JRPGUiArt.GameFont);
                hud.BindBattle(db, state, session, stage: null, doubleSpeed: false);
                hud.SpawnCombatNumberPopup(Vector3.zero, "+85", HD2DBattleHud.BattlePopupStyle.HealHp, rightSuffix: "HP");
                hud.SpawnCombatNumberPopup(Vector3.zero, "+30", HD2DBattleHud.BattlePopupStyle.HealMp, rightSuffix: "MP");

                var allTexts = go.GetComponentsInChildren<Text>(includeInactive: true);
                var hpKeys = allTexts.Where(t => t.name == "HpKey").ToList();
                var hpVals = allTexts.Where(t => t.name == "HpVal").ToList();
                var mpKeys = allTexts.Where(t => t.name == "MpKey").ToList();
                var mpVals = allTexts.Where(t => t.name == "MpVal").ToList();
                var enemyHps = allTexts.Where(t => t.name == "HpLbl").ToList();
                var suffixes = allTexts.Where(t => t.name == "Suffix").ToList();
                var zhNames = allTexts.Where(t => t.name == "Name" || t.name == "NameLbl").ToList();

                Assert.Greater(hpKeys.Count, 0, "Expected hero HpKey texts");
                Assert.Greater(hpVals.Count, 0, "Expected hero HpVal texts");
                Assert.Greater(mpKeys.Count, 0, "Expected hero MpKey texts");
                Assert.Greater(mpVals.Count, 0, "Expected hero MpVal texts");
                Assert.Greater(enemyHps.Count, 0, "Expected enemy HpLbl texts");
                Assert.AreEqual(2, suffixes.Count, "Expected HP and MP popup suffix texts");
                Assert.Greater(zhNames.Count, 0, "Expected Chinese hero/enemy name texts");

                foreach (var t in hpKeys.Concat(hpVals).Concat(mpKeys).Concat(mpVals).Concat(enemyHps).Concat(suffixes))
                {
                    Assert.IsNotNull(t.font, $"{t.name} font must not be null");
                    Assert.AreEqual("Cinzel", t.font.name, $"Battle HP/MP text '{t.name}' ('{t.text}') must use Cinzel font!");
                }

                foreach (var t in zhNames)
                {
                    Assert.IsNotNull(t.font, $"{t.name} font must not be null");
                    Assert.AreEqual("LXGWNeoZhiSong", t.font.name, $"Chinese battle name '{t.name}' ('{t.text}') must keep LXGWNeoZhiSong!");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void HdPortraits_UseKaiserTrilinearSharpMipmaps_WithoutAffectingPixelSprites()
        {
            bool prevHd = HD2DSpriteSource.UseHDAssets;
            try
            {
                HD2DSpriteSource.SetUseHDAssets(true, notify: false);
                HD2DSpriteSource.ClearCache();

                for (int heroId = 1; heroId <= 5; heroId++)
                {
                    var tex = HD2DSpriteSource.LoadPortrait(heroId);
                    Assert.IsNotNull(tex, $"Missing hero portrait HD/portrait/{heroId}");
                    Assert.AreEqual(FilterMode.Trilinear, tex.filterMode, $"Hero portrait {heroId} must use Trilinear filtering");
                    Assert.Greater(tex.mipmapCount, 1, $"Hero portrait {heroId} must keep Kaiser mipmaps enabled");
                    Assert.LessOrEqual(tex.mipMapBias, -0.5f, $"Hero portrait {heroId} must use negative mipMapBias for sharpness");
                    Assert.GreaterOrEqual(tex.anisoLevel, 4, $"Hero portrait {heroId} must use anisoLevel >= 4");

                    var imp = UnityEditor.AssetImporter.GetAtPath($"Assets/Resources/HD/portrait/{heroId}.png") as UnityEditor.TextureImporter;
                    Assert.IsNotNull(imp, $"Missing TextureImporter for HD/portrait/{heroId}.png");
                    Assert.IsTrue(imp.mipmapEnabled);
                    Assert.AreEqual(UnityEditor.TextureImporterMipFilter.KaiserFilter, imp.mipmapFilter);
                    Assert.AreEqual(UnityEditor.TextureImporterCompression.Uncompressed, imp.textureCompression);
                }

                var bossTex = HD2DSpriteSource.LoadBossPortrait(14);
                Assert.IsNotNull(bossTex);
                Assert.AreEqual(FilterMode.Trilinear, bossTex.filterMode);
                Assert.LessOrEqual(bossTex.mipMapBias, -0.5f);

                // Ensure pixel-art hero sprites were NOT touched (strict isolation!)
                var spriteImp = UnityEditor.AssetImporter.GetAtPath("Assets/Resources/HD/sprite/1.png") as UnityEditor.TextureImporter;
                Assert.IsNotNull(spriteImp);
                Assert.IsFalse(spriteImp.mipmapEnabled, "Pixel sprites must keep mipmaps disabled");
                Assert.AreEqual(FilterMode.Point, spriteImp.filterMode, "Pixel sprites must keep Point filtering");

                // Ensure FeatheredBustMaterial shader exposes micro-sharpening cleanly
                Assert.IsNotNull(JRPGUiArt.FeatheredBustMaterial);
                Assert.IsTrue(JRPGUiArt.FeatheredBustMaterial.HasProperty("_SharpenStrength"),
                    "RainbowUiFeatheredBust.shader must expose _SharpenStrength for RGSS crisp sampling");
            }
            finally
            {
                HD2DSpriteSource.SetUseHDAssets(prevHd, notify: false);
            }
        }
    }
}
