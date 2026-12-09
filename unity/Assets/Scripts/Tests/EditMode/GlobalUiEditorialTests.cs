using NUnit.Framework;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.UI;
using UnityEngine;
using UnityEngine.UI;
using System.IO;

namespace RainbowEngine.Core.Tests
{
    public sealed class GlobalUiEditorialTests
    {
        [Test]
        public void GlobalEditorialKit_DarkCastleKvAndSprites_LoadCleanly()
        {
            Assert.IsNotNull(JRPGUiArt.EditorialFont);
            Assert.AreEqual("LXGWNeoZhiSong", JRPGUiArt.EditorialFont.name);
            Assert.IsNotNull(JRPGUiArt.GameFont);
            Assert.AreEqual("LXGWNeoZhiSong", JRPGUiArt.GameFont.name,
                "All global UIs sharing JRPGUiArt.GameFont must unify on LXGWNeoZhiSong.ttf!");

            var kv = JRPGUiArt.TitleDarkCastleKvTex;
            Assert.IsNotNull(kv, "Missing UI/Title/title_dark_castle_kv.png in Resources!");
            Assert.AreEqual(1536, kv.width, "Title KV must preserve exact native 1536px width without NPOT rescaling!");
            Assert.AreEqual(1024, kv.height, "Title KV must preserve exact native 1024px height!");
            Assert.AreEqual(1, kv.mipmapCount, "Title KV must disable mipmaps to render crisp original!");

            string[] uiArtAssets =
            {
                "Assets/Resources/UI/Title/title_dark_castle_kv.png",
                "Assets/Resources/UI/RoyalSapphire/ui_minimap_frame.png",
                "Assets/Resources/UI/RoyalSapphire/ui_octagon_mask.png",
                "Assets/Resources/UI/RoyalSapphire/ui_panel_royal.png",
                "Assets/Resources/UI/RoyalSapphire/ui_rainbow_crest.png",
            };
            foreach (var assetPath in uiArtAssets)
            {
                var imp = UnityEditor.AssetImporter.GetAtPath(assetPath) as UnityEditor.TextureImporter;
                Assert.IsNotNull(imp, $"Missing TextureImporter for {assetPath}");
                Assert.IsFalse(imp.mipmapEnabled, $"{assetPath} must have mipmapEnabled=false");
                Assert.AreEqual(UnityEditor.TextureImporterNPOTScale.None, imp.npotScale, $"{assetPath} must disable NPOT scaling");
                Assert.AreEqual(UnityEditor.TextureImporterCompression.Uncompressed, imp.textureCompression, $"{assetPath} must be Uncompressed");
                Assert.AreEqual(FilterMode.Bilinear, imp.filterMode, $"{assetPath} must use Bilinear filtering");
            }

            Assert.IsNotNull(JRPGUiArt.TitleLeftInkVeil);
            Assert.IsNotNull(JRPGUiArt.FieldDialogueVeil);
            Assert.IsNotNull(JRPGUiArt.OctagonGoldBezel);
            Assert.IsNotNull(JRPGUiArt.VirtualJoystickRing);
            Assert.IsNotNull(JRPGUiArt.VirtualJoystickKnob);
            Assert.IsNotNull(JRPGUiArt.SoftGoldDustSprite);
        }

        [Test]
        public void SanitizeDisplayLocation_StripsInternalSceneIdsAndDevNotes()
        {
            Assert.AreEqual("彩虹城堡 · 主城与王宫", RainbowUIManager.SanitizeDisplayLocation("SC1003 · 彩虹城堡·主城与王宫（核心枢纽）"));
            Assert.AreEqual("第一章 · 迷雾森林入口", RainbowUIManager.SanitizeDisplayLocation("SC1008 · 第一章·迷雾森林入口（1层）"));
            Assert.AreEqual("第一章 · 女巫森林深处", RainbowUIManager.SanitizeDisplayLocation("SC1023 · 第一章·女巫森林深处（女巫Boss）"));
            Assert.AreEqual("彩虹城堡 · 阿凯的家", RainbowUIManager.SanitizeDisplayLocation("彩虹城堡·阿凯的家"));
            Assert.AreEqual("彩虹城堡", RainbowUIManager.SanitizeDisplayLocation(""));
        }

        [Test]
        public void TitleAndFieldUi_InstantiateCleanly_HideFieldChromeOnTitle_AndHaveNoGemCrest()
        {
            string packDir = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1");
            var db = ContentDatabase.LoadFromDirectory(packDir);
            var state = new GameState("rc1", db.Manifest.FlagCount) { CurrentSceneId = 1003 };

            var host = new GameObject("TestGlobalUiHost");
            try
            {
                var ui = host.AddComponent<RainbowUIManager>();
                ui.Initialize(db, state, Path.Combine(Path.GetTempPath(), "rc_ui_test_saves"));

                Assert.IsNotNull(ui.TitleOverlay);
                Assert.IsNotNull(ui.BlackNarrationOverlay);

                // Verify Title overlay has NO unwanted gem crest logo above title
                var titleRoot = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay");
                Assert.IsNotNull(titleRoot);
                Assert.IsNull(titleRoot.Find("TitleSafeRoot/TitleLockup/TitleCrest"),
                    "Title lockup must NOT render the deprecated gem crest logo above 彩虹城堡!");
                Assert.IsNotNull(titleRoot.Find("TitleDarkKvBackdrop"),
                    "Title screen must display the Blood-Eclipse Floating Rainbow Castle KV!");

                // Showing Title must hide Field HUD chrome (location ribbon, minimap, party strip)
                ui.TitleOverlay.Show();
                Assert.IsTrue(ui.IsTitleVisible);
                var locRibbon = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/LocationRibbon");
                var minimap = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/MinimapOctagonRoot");
                var partyStrip = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/PartyStrip");
                Assert.IsNotNull(locRibbon);
                Assert.IsNotNull(minimap);
                Assert.IsNotNull(partyStrip);
                Assert.IsFalse(locRibbon.gameObject.activeSelf, "LocationRibbon must be hidden while Title Screen is visible!");
                Assert.IsFalse(minimap.gameObject.activeSelf, "Minimap must be hidden while Title Screen is visible!");
                Assert.IsFalse(partyStrip.gameObject.activeSelf, "PartyStrip must be hidden while Title Screen is visible!");

                // Hiding Title restores Field HUD chrome cleanly
                ui.TitleOverlay.Hide();
                Assert.IsFalse(ui.IsTitleVisible);
                Assert.IsTrue(locRibbon.gameObject.activeSelf, "LocationRibbon must reappear after dismissing Title Screen!");
                Assert.IsTrue(minimap.gameObject.activeSelf, "Minimap must reappear after dismissing Title Screen!");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void PauseMenuAndShopOverlays_InstantiateAndOperateCleanly_WithEditorialFontAndHighClarityControls()
        {
            string packDir = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1");
            var db = ContentDatabase.LoadFromDirectory(packDir);
            var state = new GameState("rc1", db.Manifest.FlagCount)
            {
                CurrentSceneId = 1003,
                Gold = 1200,
            };
            var akai = db.GetActor(1);
            Assert.IsNotNull(akai);
            state.Party.Add(PartyMemberState.FromActorDef(akai));
            state.AddItem(75, 1); // 铁剑
            state.AddItem(30, 3); // 生命药草

            var host = new GameObject("TestMenuShopHost");
            try
            {
                var ui = host.AddComponent<RainbowUIManager>();
                ui.Initialize(db, state, Path.Combine(Path.GetTempPath(), "rc_ui_test_saves"));
                var scene = db.GetScene(1003);

                // 1. Pause Menu across all 4 tabs
                Assert.IsNotNull(ui.PauseMenuOverlay);
                ui.SetScene(scene, db.GetMap(scene.MapId));
                for (int tab = 0; tab < 4; tab++)
                {
                    ui.PauseMenuOverlay.Open(tab);
                    Assert.IsTrue(ui.PauseMenuOverlay.IsOpen);
                }
                var menuRoot = host.transform.Find("RainbowHUD_Canvas/RainbowPauseMenuOverlay");
                Assert.IsNotNull(menuRoot);
                var locRibbon = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/LocationRibbon");
                Assert.IsNotNull(locRibbon);
                Assert.IsFalse(locRibbon.gameObject.activeSelf, "Field HUD must hide while PauseMenu is open!");
                var menuBody = menuRoot.Find("MenuSafeRoot/MenuBodyRoot");
                Assert.IsNotNull(menuBody);
                Assert.Greater(menuBody.childCount, 0, "PauseMenu body must render active tab columns!");
                Assert.IsNotNull(menuRoot.Find("MenuSafeRoot/TopEditorialNav/TopRightMeta/BtnCloseMenu"),
                    "Pause menu must provide explicit clickable '返回游戏 [Esc]' CTA!");
                foreach (var txt in menuRoot.GetComponentsInChildren<Text>(true))
                {
                    Assert.AreEqual("LXGWNeoZhiSong", txt.font.name,
                        $"PauseMenu text '{txt.name}' must use unified LXGWNeoZhiSong font!");
                }
                ui.PauseMenuOverlay.Close();
                Assert.IsFalse(ui.PauseMenuOverlay.IsOpen);
                Assert.IsTrue(locRibbon.gameObject.activeSelf, "Field HUD must restore after closing PauseMenu!");

                // 2. High-Clarity Adventurer Shop: Buy & Sell + Playtest API
                Assert.IsNotNull(ui.ShopOverlay);
                int[] weaponGoods = { 75, 76, 77 }; // 铁剑(100), 钢剑(500), 紫光剑(1800)
                bool closedCalled = false;
                ui.ShopOverlay.Open(db, state, 0, weaponGoods, () => closedCalled = true);
                Assert.IsTrue(ui.ShopOverlay.IsOpen);
                Assert.AreEqual(0, ui.ShopOverlay.CurrentMode);
                Assert.IsFalse(locRibbon.gameObject.activeSelf, "Field HUD must hide while ShopOverlay is open!");

                var shopRoot = host.transform.Find("RainbowHUD_Canvas/RainbowShopOverlay");
                Assert.IsNotNull(shopRoot);
                Assert.IsNotNull(shopRoot.Find("ShopSafeRoot/ShopTopHeader/TopRightCluster/BtnExitShop"),
                    "Shop header must expose explicit clickable '离开商铺 [Esc]' button!");
                Assert.IsNotNull(shopRoot.Find("ShopSafeRoot/ShopBody/RightDetailCol/DetailDynamicRoot/ShopPrimaryCta"),
                    "Shop right column must expose luminous double-hairline Primary CTA bar!");
                foreach (var txt in shopRoot.GetComponentsInChildren<Text>(true))
                {
                    Assert.AreEqual("LXGWNeoZhiSong", txt.font.name,
                        $"Shop text '{txt.name}' must use unified LXGWNeoZhiSong font!");
                }

                // Buy 钢剑 (500G) via playtest API
                Assert.IsTrue(ui.ShopOverlay.TryBuyFromPlaytest(76, out string buyMsg), buyMsg);
                Assert.AreEqual(700, state.Gold);
                Assert.AreEqual(1, state.GetItemCount(76));

                // Sell 铁剑 (50G) via playtest API in Sell mode
                ui.ShopOverlay.Close();
                Assert.IsTrue(closedCalled);
                Assert.IsTrue(ui.ShopOverlay.WasClosedThisFrame,
                    "ShopOverlay.WasClosedThisFrame must be true immediately after Close() so Esc never double-triggers PauseMenu!");
                ui.ShopOverlay.Open(db, state, 1, weaponGoods, null);
                Assert.AreEqual(1, ui.ShopOverlay.CurrentMode);
                Assert.IsTrue(ui.ShopOverlay.TrySellFromPlaytest(75, out string sellMsg), sellMsg);
                Assert.AreEqual(750, state.Gold);
                Assert.AreEqual(0, state.GetItemCount(75));
                ui.ShopOverlay.Close();
                Assert.IsFalse(ui.ShopOverlay.IsOpen);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void MainStartupScene_ExistsLightweight_IsPrimaryBuildScene_AndContainsBootstrap()
        {
            string mainSceneFull = Path.Combine(Application.dataPath, "Scenes", "Main.unity");
            Assert.IsTrue(File.Exists(mainSceneFull), "Standalone startup scene Assets/Scenes/Main.unity must exist!");

            var info = new FileInfo(mainSceneFull);
            Assert.Less(info.Length, 64 * 1024,
                $"Main.unity must stay lightweight (<64KB) with zero pre-baked map bloat, but was {info.Length} bytes!");

            string yaml = File.ReadAllText(mainSceneFull);
            Assert.IsTrue(yaml.Contains("GameBootstrap"), "Main.unity must contain GameBootstrap root object!");
            Assert.IsTrue(yaml.Contains("Main Camera"), "Main.unity must contain Main Camera!");
            Assert.IsFalse(yaml.Contains("Tilemap_M3_Tileset2"),
                "Main.unity must NOT contain statically baked vertical-slice tilemaps!");

            var buildScenes = UnityEditor.EditorBuildSettings.scenes;
            Assert.Greater(buildScenes.Length, 0, "EditorBuildSettings must have at least one enabled scene!");
            Assert.IsTrue(buildScenes[0].enabled, "EditorBuildSettings[0] must be enabled!");
            Assert.AreEqual("Assets/Scenes/Main.unity", buildScenes[0].path,
                "EditorBuildSettings[0] must be Assets/Scenes/Main.unity!");

            string sampleSceneFull = Path.Combine(Application.dataPath, "Scenes", "SampleScene.unity");
            Assert.IsFalse(File.Exists(sampleSceneFull), "Obsolete empty SampleScene.unity must be removed!");

            string legacySliceFull = Path.Combine(Application.dataPath, "Scenes", "VerticalSlice_SC1003.unity");
            Assert.IsFalse(File.Exists(legacySliceFull), "Obsolete 3.2MB VerticalSlice_SC1003.unity must be removed!");
        }
    }
}
