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
            Assert.GreaterOrEqual(kv.width, 1280);
            Assert.GreaterOrEqual(kv.height, 720);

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
    }
}
