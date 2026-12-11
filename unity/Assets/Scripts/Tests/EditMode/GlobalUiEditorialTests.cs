using NUnit.Framework;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Scripting;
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
                "All global Chinese UIs sharing JRPGUiArt.GameFont must unify on LXGWNeoZhiSong.ttf!");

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
            Assert.IsNotNull(JRPGUiArt.TitleSaveDrawerVeil);
            Assert.IsNotNull(JRPGUiArt.SaveCardSelectedFrame);
            Assert.IsNotNull(JRPGUiArt.SaveCardIdleFrame);
            Assert.IsNotNull(JRPGUiArt.SaveCardEmptyFrame);
            Assert.IsNotNull(JRPGUiArt.SaveCardSelectedSheen);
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

                // 1. Pause Menu across all 5 tabs (Equip / Magic & Skills / Inventory / Gems & Guide / Save & System)
                Assert.IsNotNull(ui.PauseMenuOverlay);
                ui.SetScene(scene, db.GetMap(scene.MapId));
                for (int tab = 0; tab < 5; tab++)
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
                    bool isCinzelNumOrKey = txt.name == "Lv" || txt.name == "HPK" || txt.name == "HPV" || txt.name == "MPK" || txt.name == "MPV"
                        || txt.name == "经验值V" || (txt.name == "VolPct" && txt.text.EndsWith("%"))
                        || (txt.name == "K" && (txt.text == "Q" || txt.text == "E" || txt.text == "F8" || txt.text == "F9"));
                    string expectedFont = isCinzelNumOrKey ? "Cinzel" : "LXGWNeoZhiSong";
                    Assert.AreEqual(expectedFont, txt.font.name,
                        $"PauseMenu text '{txt.name}' ('{txt.text}') must use unified {expectedFont} font!");
                    if (!isCinzelNumOrKey)
                    {
                        Assert.GreaterOrEqual(txt.fontSize, JRPGUiArt.FontLabel,
                            $"PauseMenu Chinese text '{txt.name}' ('{txt.text}') must respect T4 floor (>= {JRPGUiArt.FontLabel}px)!");
                    }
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
                    bool isCinzelNumOrKey = txt.name == "Lv" || txt.name == "StatK" || txt.name == "StatV"
                        || (txt.name == "K" && (txt.text == "Q" || txt.text == "E"));
                    string expectedFont = isCinzelNumOrKey ? "Cinzel" : "LXGWNeoZhiSong";
                    Assert.AreEqual(expectedFont, txt.font.name,
                        $"Shop text '{txt.name}' ('{txt.text}') must use unified {expectedFont} font!");
                    if (!isCinzelNumOrKey)
                    {
                        Assert.GreaterOrEqual(txt.fontSize, JRPGUiArt.FontLabel,
                            $"Shop Chinese text '{txt.name}' ('{txt.text}') must respect T4 floor (>= {JRPGUiArt.FontLabel}px)!");
                    }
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

        [Test]
        public void UiReadabilityAndCutsceneHarmony_EnforcesLegibleSizesAndSuppressesBottomFilmBarDuringDialogue()
        {
            string packDir = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1");
            var db = ContentDatabase.LoadFromDirectory(packDir);
            var state = new GameState("rc1", db.Manifest.FlagCount) { CurrentSceneId = 1003, Gold = 200 };
            var akai = db.GetActor(1);
            Assert.IsNotNull(akai);
            state.Party.Add(PartyMemberState.FromActorDef(akai));

            var host = new GameObject("TestReadabilityHarmonyHost");
            try
            {
                var ui = host.AddComponent<RainbowUIManager>();
                ui.Initialize(db, state, Path.Combine(Path.GetTempPath(), "rc_ui_readability_saves"));
                var scene = db.GetScene(1003);
                ui.SetScene(scene, db.GetMap(scene.MapId));
                ui.RefreshPartyHud();

                // 1. Field HUD strict 5-tier LXGWNeoZhiSong scale (74/40/28/24/19) + Cinzel party numerals
                var locTxt = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/LocationRibbon/LocationText")?.GetComponent<Text>();
                var goldTxt = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/LocationRibbon/GoldText")?.GetComponent<Text>();
                var questTxt = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/LocationRibbon/QuestObjective")?.GetComponent<Text>();
                var sprintTxt = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/QuickToolbar/SprintBadge")?.GetComponent<Text>();
                Assert.IsNotNull(locTxt);
                Assert.IsNotNull(goldTxt);
                Assert.IsNotNull(questTxt);
                Assert.IsNotNull(sprintTxt);
                Assert.AreEqual(JRPGUiArt.FontBody, locTxt.fontSize, "LocationText must use T3 FontBody (24px)");
                Assert.AreEqual(JRPGUiArt.FontLabel, goldTxt.fontSize, "GoldText must use T4 FontLabel (19px)");
                Assert.AreEqual(JRPGUiArt.FontLabel, questTxt.fontSize, "QuestObjective must use T4 FontLabel (19px)");
                Assert.AreEqual(JRPGUiArt.FontLabel, sprintTxt.fontSize, "SprintBadge must use T4 FontLabel (19px)");
                Assert.AreEqual(FontStyle.Bold, locTxt.fontStyle, "LocationText structural anchor must be Bold!");
                Assert.AreEqual(FontStyle.Bold, goldTxt.fontStyle, "GoldText key readout must be Bold!");
                Assert.AreEqual(FontStyle.Normal, questTxt.fontStyle, "QuestObjective secondary copy must stay Regular!");
                Assert.AreEqual(FontStyle.Normal, sprintTxt.fontStyle, "SprintBadge hint must stay Regular!");
                Assert.AreEqual("LXGWNeoZhiSong", locTxt.font.name);
                Assert.IsNull(questTxt.GetComponent<Outline>(), "QuestObjective T4 label must not add muddy dark outline!");

                var hpVal = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/PartyStrip/PartyRow/Party_1/HPV")?.GetComponent<Text>();
                Assert.IsNotNull(hpVal);
                Assert.AreEqual("Cinzel", hpVal.font.name, "Exploration party HP numerals must unify on Cinzel Bold!");
                Assert.AreEqual(JRPGUiArt.FontNumeral, hpVal.fontSize);

                // 2. Title & Black Narration strict 5-tier scale + Bold/Regular weight hierarchy + Save Drawer
                var titleLockup = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay/TitleSafeRoot/TitleLockup");
                var titleMain = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay/TitleSafeRoot/TitleLockup/TitleMain")?.GetComponent<Text>();
                var titleSub = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay/TitleSafeRoot/TitleLockup/TitleSub")?.GetComponent<Text>();
                var titleRow0 = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay/TitleSafeRoot/TitleMainMenu/TitleRow_0/Label")?.GetComponent<Text>();
                var titleRow1 = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay/TitleSafeRoot/TitleMainMenu/TitleRow_1/Label")?.GetComponent<Text>();
                var titleLegend = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay/TitleSafeRoot/TitleLegend")?.GetComponent<Text>();
                Assert.IsNotNull(titleLockup);
                Assert.IsNotNull(titleMain);
                Assert.IsNotNull(titleSub);
                Assert.IsNotNull(titleRow0);
                Assert.IsNotNull(titleRow1);
                Assert.IsNotNull(titleLegend);
                Assert.AreEqual(JRPGUiArt.FontBody, titleSub.fontSize);
                Assert.AreEqual(JRPGUiArt.FontTitle, titleRow0.fontSize);
                Assert.AreEqual(JRPGUiArt.FontLabel, titleLegend.fontSize);
                Assert.AreEqual(FontStyle.Bold, titleMain.fontStyle, "TitleMain monumental logo must be Bold!");
                Assert.AreEqual(FontStyle.Normal, titleSub.fontStyle, "TitleSub subtitle must stay Regular!");
                Assert.AreEqual(FontStyle.Bold, titleRow0.fontStyle, "Focused TitleRow_0 must switch to Bold!");
                Assert.AreEqual(FontStyle.Normal, titleRow1.fontStyle, "Unfocused TitleRow_1 must stay Regular!");
                Assert.AreEqual(FontStyle.Normal, titleLegend.fontStyle, "Bottom control legend must stay Regular!");

                // Verify Save Select Drawer hides TitleLockup & renders structured 3-column cards with Bold/Regular contrast
                string saveDir = Path.Combine(Path.GetTempPath(), "rc_ui_readability_saves");
                SaveSystem.SaveToDirectory(saveDir, 1, state, db);
                ui.TitleOverlay.Show();
                ui.TitleOverlay.RefreshContinueAvailability();
                var contBtn = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay/TitleSafeRoot/TitleMainMenu/TitleRow_2")?.GetComponent<Button>();
                Assert.IsNotNull(contBtn);
                contBtn.onClick.Invoke();
                Assert.IsFalse(titleLockup.gameObject.activeSelf, "Save Select drawer must hide monumental TitleLockup to eliminate clutter!");
                var drawerSpine = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay/TitleSafeRoot/DrawerSpineLine");
                Assert.IsNotNull(drawerSpine);
                Assert.IsTrue(drawerSpine.gameObject.activeSelf, "Save Select drawer must show delicate vertical DrawerSpineLine!");
                var drawerTitle = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay/TitleSafeRoot/ContinueSlotDrawer/DrawerTitle")?.GetComponent<Text>();
                Assert.IsNotNull(drawerTitle);
                Assert.AreEqual(FontStyle.Bold, drawerTitle.fontStyle, "Save drawer header must be Bold!");
                var slot1 = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay/TitleSafeRoot/ContinueSlotDrawer/SlotList/Slot_1");
                Assert.IsNotNull(slot1, "Save Select drawer must render structured Slot_1 card!");
                Assert.IsNotNull(slot1.Find("ColDivider"), "Save card must include clean column divider!");
                var slot1Info = slot1.Find("Info")?.GetComponent<Text>();
                var slot1Meta = slot1.Find("Meta")?.GetComponent<Text>();
                Assert.AreEqual(JRPGUiArt.FontBody, slot1Info?.fontSize);
                Assert.AreEqual(FontStyle.Bold, slot1Info?.fontStyle, "Populated save slot location must be Bold!");
                Assert.AreEqual(JRPGUiArt.FontLabel, slot1Meta?.fontSize);
                Assert.AreEqual(FontStyle.Normal, slot1Meta?.fontStyle, "Save slot party metadata must stay Regular!");
                Assert.AreEqual("Cinzel", slot1.Find("Tag")?.GetComponent<Text>()?.font?.name);
                Assert.IsTrue(titleLegend.text.Contains("返回标题"), "Bottom legend must dynamically switch to save drawer context!");
                ui.TitleOverlay.Hide();

                var narrRoot = host.transform.Find("RainbowHUD_Canvas/RainbowBlackNarrationOverlay/NarrationSafeRoot");
                var narrTxt = narrRoot?.Find("NarrationText")?.GetComponent<Text>();
                var narrHint = narrRoot?.Find("NarrationHint")?.GetComponent<Text>();
                var skipKey = narrRoot?.Find("BtnSkipCutscene/KeyCap/K")?.GetComponent<Text>();
                Assert.IsNotNull(narrTxt);
                Assert.IsNotNull(narrHint);
                Assert.IsNotNull(skipKey, "Black narration Skip button must use unified Cinzel ESC micro-keycap!");
                Assert.AreEqual("Cinzel", skipKey.font.name);
                Assert.IsNull(narrRoot.Find("NarrationTopRule"), "Black narration overlay must omit redundant top framing rule (pure cinema minimalism)!");
                Assert.IsNull(narrRoot.Find("NarrationBotRule"), "Black narration overlay must omit redundant bottom framing rule (pure cinema minimalism)!");
                Assert.AreEqual(JRPGUiArt.FontDisplay, narrTxt.fontSize);
                Assert.AreEqual(JRPGUiArt.FontLabel, narrHint.fontSize);

                // 3. Director cutscene & field dialogue (Issue #89 Plan B):
                //    - Zero redundant DialogueTopRule ceiling line crushing SpeakerName
                //    - Spacious 96/36px exploration margins; dialogue auto-hides non-interactive top exploration chrome
                //    - Balanced 304x304 portrait, 36px bottom breathing margin, and 148px golden reading band for narrator
                var locRibbonRt = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/LocationRibbon")?.GetComponent<RectTransform>();
                var quickBarGo = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/QuickToolbar")?.gameObject;
                var minimapGo = host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/MinimapOctagonRoot")?.gameObject;
                Assert.IsNotNull(locRibbonRt);
                Assert.IsNotNull(quickBarGo);
                Assert.IsNotNull(minimapGo);
                Assert.AreEqual(96f, locRibbonRt.anchoredPosition.x, 0.1f, "LocationRibbon must sit at spacious 96px left safe margin!");
                Assert.AreEqual(-36f, locRibbonRt.anchoredPosition.y, 0.1f, "LocationRibbon must sit at spacious 36px top safe margin!");
                Assert.IsTrue(locRibbonRt.gameObject.activeSelf, "LocationRibbon must be visible during normal field exploration!");

                ui.SetFilmBars(true);
                ui.ShowDialogue(new ScriptYield
                {
                    Kind = ScriptYieldKind.Say,
                    SpeakerId = 0,
                    SpeakerName = "阿凯",
                    Text = "哥哥奉命去亚辛大陆寻找宝石都两个多月了，我每天四处打听，结果都没他们的消息。",
                }, scene);

                var filmBottom = host.transform.Find("RainbowHUD_Canvas/FilmLetterboxBottom");
                var bustRt = host.transform.Find("RainbowHUD_Canvas/DialoguePanel/DialogueSafeArea/PortraitBustHD")?.GetComponent<RectTransform>();
                var dlgColRt = host.transform.Find("RainbowHUD_Canvas/DialoguePanel/DialogueSafeArea/DialogueContentColumn")?.GetComponent<RectTransform>();
                var spkTxt = host.transform.Find("RainbowHUD_Canvas/DialoguePanel/DialogueSafeArea/DialogueContentColumn/SpeakerHeader/SpeakerName")?.GetComponent<Text>();
                var bodyTxt = host.transform.Find("RainbowHUD_Canvas/DialoguePanel/DialogueSafeArea/DialogueContentColumn/BodyText")?.GetComponent<Text>();
                var contTxt = host.transform.Find("RainbowHUD_Canvas/DialoguePanel/DialogueSafeArea/DialogueContentColumn/ContinueHint")?.GetComponent<Text>();

                Assert.IsNotNull(filmBottom);
                Assert.IsFalse(filmBottom.gameObject.activeSelf, "FilmLetterboxBottom must be suppressed while DialoguePanel is active so BotGoldTrim never slices across portraits!");
                Assert.IsNull(host.transform.Find("RainbowHUD_Canvas/DialoguePanel/DialogueSafeArea/DialogueTopRule"),
                    "DialoguePanel must omit redundant DialogueTopRule ceiling line so SpeakerName never jams against a double-line sandwich!");
                Assert.IsNotNull(bustRt);
                Assert.AreEqual(304f, bustRt.sizeDelta.x, 0.5f, "Dialogue bust must keep harmonious 304x304 ratio");
                Assert.AreEqual(304f, bustRt.sizeDelta.y, 0.5f);
                Assert.IsNotNull(dlgColRt);
                Assert.GreaterOrEqual(dlgColRt.offsetMin.x, 400f, "Portrait dialogue text column must begin with generous clearance to the right of the 304px bust!");
                Assert.AreEqual(36f, dlgColRt.offsetMin.y, 0.1f, "Dialogue column must maintain generous 36px bottom breathing margin!");
                Assert.IsNotNull(spkTxt);
                Assert.IsNotNull(bodyTxt);
                Assert.IsNotNull(contTxt);
                Assert.AreEqual(JRPGUiArt.FontTitle, spkTxt.fontSize);
                Assert.AreEqual(FontStyle.Bold, spkTxt.fontStyle, "Dialogue SpeakerName must be Bold!");
                Assert.AreEqual(JRPGUiArt.FontBody, bodyTxt.fontSize);
                Assert.AreEqual(FontStyle.Normal, bodyTxt.fontStyle, "Dialogue narrative prose must stay Regular!");
                Assert.AreEqual(JRPGUiArt.FontLabel, contTxt.fontSize);
                Assert.AreEqual(FontStyle.Normal, contTxt.fontStyle, "Dialogue ContinueHint must stay Regular!");
                Assert.AreEqual("LXGWNeoZhiSong", bodyTxt.font.name);

                // 3b. Field (non-film) narrator dialogue must auto-hide top exploration HUD and use 148px cinema reading band,
                //     then cleanly restore exploration HUD upon HideDialogue()!
                ui.SetFilmBars(false);
                ui.ShowDialogue(new ScriptYield
                {
                    Kind = ScriptYieldKind.Info,
                    SpeakerId = -1,
                    SpeakerName = "",
                    Text = "彩虹城堡",
                }, scene);
                Assert.IsFalse(locRibbonRt.gameObject.activeSelf, "Top-left LocationRibbon must auto-hide while field dialogue is open!");
                Assert.IsFalse(quickBarGo.activeSelf, "Top-right QuickToolbar must auto-hide while field dialogue is open!");
                Assert.IsFalse(minimapGo.activeSelf, "Top-right Minimap must auto-hide while field dialogue is open!");
                Assert.AreEqual(148f, dlgColRt.offsetMin.x, 0.1f,
                    "No-portrait narrator dialogue must sit in balanced 148px cinema reading zone!");
                Assert.AreEqual(-148f, dlgColRt.offsetMax.x, 0.1f,
                    "No-portrait narrator dialogue must keep symmetrical -148px right margin!");
                Assert.AreEqual(36f, dlgColRt.offsetMin.y, 0.1f,
                    "No-portrait narrator dialogue must keep generous 36px bottom margin!");

                ui.HideDialogue();
                Assert.IsTrue(locRibbonRt.gameObject.activeSelf, "LocationRibbon must restore cleanly after HideDialogue()!");
                Assert.IsTrue(quickBarGo.activeSelf, "QuickToolbar must restore cleanly after HideDialogue()!");
                Assert.IsTrue(minimapGo.activeSelf, "Minimap must restore cleanly after HideDialogue()!");

                // Re-open dialogue to verify PauseMenu overlay isolation below
                ui.ShowDialogue(new ScriptYield
                {
                    Kind = ScriptYieldKind.Info,
                    SpeakerId = -1,
                    SpeakerName = "",
                    Text = "彩虹城堡",
                }, scene);

                // 4. Minimalism & overlay isolation checks (Issue #83):
                //    - Zero permanent RowSep double-lines on Title main menu
                //    - Zero PartyBaseline wire under exploration party strip
                //    - DialoguePanel hides visually (CanvasGroup alpha == 0) while PauseMenu is open
                //    - Compact save timestamp formatter strips redundant year/seconds
                var titleMenu = host.transform.Find("RainbowHUD_Canvas/RainbowTitleOverlay/TitleSafeRoot/TitleMainMenu");
                Assert.IsNotNull(titleMenu);
                Assert.IsNull(titleMenu.Find("RowSep"), "Title main menu must not render permanent RowSep dividers (only active row gold underline)!");
                Assert.IsNull(host.transform.Find("RainbowHUD_Canvas/SafeAreaRoot/PartyStrip/PartyBaseline"),
                    "Exploration PartyStrip must omit redundant bottom PartyBaseline wire!");

                var dlgCg = host.transform.Find("RainbowHUD_Canvas/DialoguePanel")?.GetComponent<CanvasGroup>();
                Assert.IsNotNull(dlgCg);
                Assert.AreEqual(1f, dlgCg.alpha, 0.01f);
                ui.PauseMenuOverlay.Open(4);
                Assert.AreEqual(0f, dlgCg.alpha, 0.01f, "DialoguePanel must obscure (alpha == 0) while PauseMenu is open to prevent bleed-through!");
                ui.PauseMenuOverlay.Close();
                Assert.AreEqual(1f, dlgCg.alpha, 0.01f);

                // 4b. Formal GameOver, Chapter1Ending & Title Settings Drawer editorial compliance (Issue #101)
                Assert.IsNotNull(ui.GameOverOverlay);
                ui.GameOverOverlay.Show("SC1016 · 强盗高塔顶层", state);
                Assert.IsTrue(ui.IsGameOverVisible);
                Assert.AreEqual(0f, dlgCg.alpha, 0.01f, "DialoguePanel must obscure while GameOverOverlay is visible!");
                var goRoot = host.transform.Find("RainbowHUD_Canvas/RainbowGameOverOverlay");
                Assert.IsNotNull(goRoot);
                foreach (var txt in goRoot.GetComponentsInChildren<Text>(true))
                {
                    Assert.AreEqual("LXGWNeoZhiSong", txt.font.name, $"GameOver text '{txt.name}' must use LXGWNeoZhiSong");
                    Assert.GreaterOrEqual(txt.fontSize, JRPGUiArt.FontLabel, $"GameOver text '{txt.name}' must respect T4 >= 19px");
                }
                var fallenStage = goRoot.Find("GameOverSafeRoot/GameOverCenter/FallenHeroStage");
                Assert.IsNotNull(fallenStage, "GameOver must stage fallen monochrome pixel heroes above the title!");
                Assert.GreaterOrEqual(fallenStage.childCount, 1);
                ui.GameOverOverlay.BeginRevivalForSlot(0);
                Assert.IsTrue(ui.GameOverOverlay.IsReviving, "Selecting a save slot on GameOver must launch the revival ceremony!");
                ui.GameOverOverlay.Hide();
                Assert.IsFalse(ui.IsGameOverVisible);

                Assert.IsNotNull(ui.Chapter1EndingOverlay);
                // Verify unified typewriter playback & advance cadence across Acts 0 -> 1 -> 2 -> 3
                ui.Chapter1EndingOverlay.BeginSequence(null, db, state, jumpToAct: -1);
                Assert.IsTrue(ui.IsChapter1EndingVisible);
                Assert.AreEqual(0, ui.Chapter1EndingOverlay.CurrentAct);
                Assert.IsFalse(ui.Chapter1EndingOverlay.IsTypewriterDone, "Act 0 must use unified typewriter reveal!");
                Assert.IsTrue(ui.Chapter1EndingOverlay.TryCompleteOrAdvance(), "First advance must complete Act 0 typewriter!");
                Assert.IsTrue(ui.Chapter1EndingOverlay.IsTypewriterDone);
                Assert.IsTrue(ui.Chapter1EndingOverlay.TryCompleteOrAdvance(), "Second advance must move to Act 1 Grand Showcase!");
                Assert.AreEqual(1, ui.Chapter1EndingOverlay.CurrentAct);
                Assert.IsTrue(ui.Chapter1EndingOverlay.TryCompleteOrAdvance()); // complete Act 1 typewriter
                Assert.IsTrue(ui.Chapter1EndingOverlay.TryCompleteOrAdvance()); // move to Act 2 epic fade epilogue
                Assert.AreEqual(2, ui.Chapter1EndingOverlay.CurrentAct);
                var narMain = host.transform.Find("RainbowHUD_Canvas/RainbowChapter1EndingOverlay/HorizonVistaBackdrop/HorizonNarration/NarrationSafeRoot/NarMain")?.GetComponent<Text>();
                Assert.IsNotNull(narMain);
                Assert.AreEqual(ui.Chapter1EndingOverlay.ActiveNarrationText, narMain.text, "Act 2 epic 'To Be Continued' copy must render full sentence with cinema fade-in/out rather than typewriter slicing!");

                ui.Chapter1EndingOverlay.BeginSequence(null, db, state, jumpToAct: 3);
                Assert.IsTrue(ui.IsChapter1EndingVisible);
                var finRoot = host.transform.Find("RainbowHUD_Canvas/RainbowChapter1EndingOverlay");
                Assert.IsNotNull(finRoot);
                foreach (var txt in finRoot.GetComponentsInChildren<Text>(true))
                {
                    bool isCinzelElem = txt.name == "SkipKeyTxt" || txt.name == "NumTag";
                    string expectedFont = isCinzelElem ? "Cinzel" : "LXGWNeoZhiSong";
                    Assert.AreEqual(expectedFont, txt.font.name, $"Chapter1Ending text '{txt.name}' must use {expectedFont}");
                    Assert.IsFalse(txt.text.Contains("✦"), $"Chapter1Ending text '{txt.name}' must not use U+2726 missing from LXGWNeoZhiSong");
                    if (!isCinzelElem)
                    {
                        Assert.GreaterOrEqual(txt.fontSize, JRPGUiArt.FontLabel, $"Chapter1Ending text '{txt.name}' must respect T4 >= 19px");
                        if (txt.fontSize <= JRPGUiArt.FontLabel)
                            Assert.AreEqual(FontStyle.Normal, txt.fontStyle, $"Chapter1Ending 19px label '{txt.name}' must stay Regular to avoid faux-bold distortion");
                    }
                }
                ui.Chapter1EndingOverlay.Hide();
                Assert.IsFalse(ui.IsChapter1EndingVisible);

                ui.TitleOverlay.Show();
                ui.TitleOverlay.OpenSettingsDrawer(0);
                ui.TitleOverlay.OpenSettingsDrawer(1);
                ui.TitleOverlay.Hide();

                Assert.AreEqual("12-09 05:31", RainbowTitleOverlay.FormatCompactSaveTime("2026-12-09 05:31:13"));

                // 5. Interact indicator must use unified single-language Chinese prompt ("空格", zero English "[Space]")
                var ind = RainbowEngine.Unity.HD2D.HD2DInteractIndicator.Create(JRPGUiArt.EditorialFont);
                try
                {
                    ind.ShowAt(Vector3.zero, "丽莎");
                    var lbl = ind.GetComponentInChildren<Text>(true);
                    Assert.IsNotNull(lbl);
                    Assert.IsTrue(lbl.text.Contains("空格"), $"Interact indicator must use Chinese '空格', got '{lbl.text}'");
                    Assert.IsFalse(lbl.text.Contains("Space"), $"Interact indicator must not mix English 'Space', got '{lbl.text}'");
                }
                finally
                {
                    Object.DestroyImmediate(ind.gameObject);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
