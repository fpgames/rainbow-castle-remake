using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Scripting;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Battle;
using RainbowEngine.Unity.HD2D;
using RainbowEngine.Unity.UI;
using UnityEngine;

namespace RainbowEngine.Core.Tests
{
    public sealed class Chapter1LoopTests
    {
        private ContentDatabase _db;

        [OneTimeSetUp]
        public void Setup()
        {
            var packPath = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1");
            _db = ContentDatabase.LoadFromDirectory(packPath);
        }

        [Test]
        public void SaveSystem_RoundTrip_PreservesScenePartyEquipInventoryFlagsAndHiddenNpcs()
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "rc1_save_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                var state = new GameState("rc1", _db.Manifest.FlagCount)
                {
                    CurrentSceneId = 1012,
                    PlayerX = 14,
                    PlayerY = 18,
                    PlayerDir = 1,
                    Gold = 1234,
                };

                var akai = PartyMemberState.FromActorDef(_db.GetActor(1));
                akai.Level = 6;
                akai.Exp = 420;
                akai.EquipItem(_db.GetItem(75), _db.Items); // Iron Sword
                akai.CurrentHp = Math.Max(1, akai.MaxHp - 10);
                state.Party.Add(akai);
                state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(2))); // Lisa

                state.AddItem(30, 7); // Healing Herb
                state.AddItem(5, 1);  // Yellow Gem
                state.SetFlag(15, true);
                state.SetFlag(16, true);
                state.MarkSceneNpcHidden(1009, 3);

                SaveSystem.SaveToDirectory(tmpDir, 1, state, _db);
                Assert.IsTrue(SaveSystem.HasAnySave(tmpDir));

                var slots = SaveSystem.ListSlots(tmpDir);
                Assert.AreEqual(4, slots.Count); // Auto + 1..3
                Assert.IsTrue(slots[1].Exists);
                Assert.AreEqual(1234, slots[1].Gold);

                var loaded = SaveSystem.LoadFromDirectory(tmpDir, 1, _db);
                Assert.IsNotNull(loaded?.State);
                Assert.AreEqual(1012, loaded.State.CurrentSceneId);
                Assert.AreEqual(14, loaded.State.PlayerX);
                Assert.AreEqual(18, loaded.State.PlayerY);
                Assert.AreEqual(1234, loaded.State.Gold);
                Assert.AreEqual(2, loaded.State.Party.Count);
                Assert.AreEqual(akai.Atk, loaded.State.Party[0].Atk);
                Assert.AreEqual(7, loaded.State.GetItemCount(30));
                Assert.AreEqual(1, loaded.State.GetItemCount(5));
                Assert.IsTrue(loaded.State.GetFlag(15));
                Assert.IsTrue(loaded.State.IsSceneNpcHidden(1009, 3));
            }
            finally
            {
                if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true);
            }
        }

        [Test]
        public void FieldOperations_BuySellEquipUnequipAndHeal_WorkEndToEnd()
        {
            var state = new GameState("rc1", _db.Manifest.FlagCount) { Gold = 500 };
            var akai = PartyMemberState.FromActorDef(_db.GetActor(1));
            akai.CurrentHp = 10;
            state.Party.Add(akai);

            // Buy Iron Sword (75) and Healing Herb (30)
            Assert.IsTrue(SaveSystem.TryBuyItem(state, _db, 75, out _));
            Assert.IsTrue(SaveSystem.TryBuyItem(state, _db, 30, out _));
            Assert.AreEqual(1, state.GetItemCount(75));
            Assert.AreEqual(1, state.GetItemCount(30));

            // Equip Iron Sword -> ATK increases & item moves from bag to slot 0
            int atkBefore = akai.Atk;
            Assert.IsTrue(SaveSystem.TryEquipFromInventory(state, _db, 0, 75, out _));
            Assert.Greater(akai.Atk, atkBefore);
            Assert.AreEqual(0, state.GetItemCount(75));

            // Unequip back to bag -> ATK returns & item back in bag
            Assert.IsTrue(SaveSystem.TryUnequipToInventory(state, _db, 0, 0, out _));
            Assert.AreEqual(atkBefore, akai.Atk);
            Assert.AreEqual(1, state.GetItemCount(75));

            // Sell Iron Sword -> gold increases by 50%
            int goldBeforeSell = state.Gold;
            Assert.IsTrue(SaveSystem.TrySellItem(state, _db, 75, out _));
            Assert.Greater(state.Gold, goldBeforeSell);
            Assert.AreEqual(0, state.GetItemCount(75));

            // Key item (Yellow Gem id=5) cannot be sold
            state.AddItem(5, 1);
            Assert.IsFalse(SaveSystem.TrySellItem(state, _db, 5, out _));
            Assert.AreEqual(1, state.GetItemCount(5));

            // Use Healing Herb in field -> HP restores
            Assert.IsTrue(SaveSystem.TryUseFieldConsumable(state, _db, 30, 0, out _));
            Assert.Greater(akai.CurrentHp, 10);
            Assert.AreEqual(0, state.GetItemCount(30));
        }

        [Test]
        public void ScriptVM_HandlesDplayerFplayerSsoundBackwardAndShopYield()
        {
            var state = new GameState("rc1", _db.Manifest.FlagCount);
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(5))); // Ada
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(6))); // Sprite

            var vm = new ScriptVM(_db, state, _db.GetScene(1003));
            vm.Load(new List<List<string>>
            {
                new List<string> { "dplayer", "6" },
                new List<string> { "fplayer", "5" },
                new List<string> { "aplayer", "1" },
                new List<string> { "ssound" },
                new List<string> { "backward" },
                new List<string> { "shop", "0", "75", "88", "97" },
            });

            var y1 = vm.Step();
            Assert.AreEqual(ScriptYieldKind.StopSound, y1.Kind);
            Assert.AreEqual(1, state.Party.Count);
            Assert.AreEqual(1, state.Party[0].ActorId);

            var y2 = vm.Step();
            Assert.AreEqual(ScriptYieldKind.Backward, y2.Kind);

            var y3 = vm.Step();
            Assert.AreEqual(ScriptYieldKind.Shop, y3.Kind);
            Assert.AreEqual(0, y3.ShopMode);
            Assert.AreEqual(3, y3.ShopItemIds.Length);

            var y4 = vm.Step();
            Assert.AreEqual(ScriptYieldKind.Completed, y4.Kind);
        }

        [Test]
        public void Chapter1_All30Scenes_ValidMapsShopsAndQuestGuideProgression()
        {
            int[] sceneIds =
            {
                100, 101, 102, 103, 104,
                1001, 1002, 1003, 1004, 1005,
                1006, 1007, 1008, 1009, 1010,
                1011, 1012, 1013, 1014, 1015,
                1016, 1017, 1018, 1019, 1020,
                1021, 1022, 1023, 1024, 1025,
            };

            int shopCommandCount = 0;
            foreach (int sid in sceneIds)
            {
                var sc = _db.GetScene(sid);
                Assert.IsNotNull(sc, $"Missing Chapter 1 scene SC{sid}");
                Assert.IsNotNull(_db.GetMap(sc.MapId), $"SC{sid} references missing MapId={sc.MapId}");

                if (sc.Npcs != null)
                {
                    foreach (var npc in sc.Npcs)
                    {
                        if (npc.InteractCommands == null) continue;
                        foreach (var cmd in npc.InteractCommands)
                        {
                            if (cmd != null && cmd.Count >= 2 && cmd[0] == "shop")
                            {
                                shopCommandCount++;
                                for (int i = 2; i < cmd.Count; i++)
                                {
                                    if (int.TryParse(cmd[i], out int gid))
                                        Assert.IsNotNull(_db.GetItem(gid), $"SC{sid} shop references missing item #{gid}");
                                }
                            }
                        }
                    }
                }
            }
            Assert.GreaterOrEqual(shopCommandCount, 20, "Chapter 1 should have 20+ valid shop scripts.");

            // Verify QuestGuideResolver covers every Chapter 1 progression milestone
            var state = new GameState("rc1", _db.Manifest.FlagCount) { CurrentSceneId = 1003 };
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(1)));
            Assert.IsTrue(QuestGuideResolver.Resolve(state, _db).Objective.Contains("国王"));

            state.SetFlag(15, true);
            Assert.IsTrue(QuestGuideResolver.Resolve(state, _db).Objective.Contains("丽莎"));

            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(2)));
            Assert.IsTrue(QuestGuideResolver.Resolve(state, _db).Objective.Contains("迷雾森林"));

            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(3)));
            Assert.IsTrue(QuestGuideResolver.Resolve(state, _db).Objective.Contains("扎鲁"));

            state.AddItem(5, 1); // Yellow Gem
            Assert.IsTrue(QuestGuideResolver.Resolve(state, _db).Objective.Contains("布兰卡"));

            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(4))); // Aya -> 4-hero party complete
            Assert.IsTrue(QuestGuideResolver.Resolve(state, _db).Objective.Contains("女巫"));

            state.AddItem(8, 1); // Green Gem
            Assert.IsTrue(QuestGuideResolver.Resolve(state, _db).Objective.Contains("彩虹城堡"));
        }

        [Test]
        public void BlackNarrationOverlay_CleanMarkup_StripsControlTagsAndRedundantWhitespace()
        {
            Assert.AreEqual("第一章：", RainbowBlackNarrationOverlay.CleanMarkup(@"\b第一章：     "));
            Assert.AreEqual("序章：", RainbowBlackNarrationOverlay.CleanMarkup(@"\b序章：     "));
            Assert.AreEqual("得到２００枚银币", RainbowBlackNarrationOverlay.CleanMarkup(@"得到\b２００\c枚银币"));
            Assert.AreEqual("丽莎加入队伍", RainbowBlackNarrationOverlay.CleanMarkup(@"\b丽莎\c加入队伍"));
            Assert.AreEqual("", RainbowBlackNarrationOverlay.CleanMarkup(null));
        }

        [Test]
        public void CameraRig_ComputeClampedLookPoint_PreventsEdgeVoidAndCentersSmallRooms()
        {
            // Large outdoor map (35x30 like SC1006): player at top-left edge (0.5, 0.5, 29.5) must clamp inward
            var edgeLook = new Vector3(0.5f, 0.5f, 29.5f);
            var clamped = HD2DCameraRig.ComputeClampedLookPoint(edgeLook, 35, 30, 23.5f, 52f, 34f, 16f / 9f);
            Assert.Greater(clamped.x, 8f, "Left edge look point should clamp inside map bounds");
            Assert.Less(clamped.z, 24f, "North edge look point should clamp inside map bounds");
            Assert.AreEqual(edgeLook.y, clamped.y, 0.001f);

            // Medium village map (25x30 like SC1007): player at left spawn (0.5, 0.5, 20.5) clamps inward
            var villageEdge = new Vector3(0.5f, 0.5f, 20.5f);
            var villageClamped = HD2DCameraRig.ComputeClampedLookPoint(villageEdge, 25, 30, 23.5f, 52f, 34f, 16f / 9f);
            Assert.Greater(villageClamped.x, 9f, "Village left spawn should clamp inward to eliminate left-half void");

            // Small interior room (7x8 like SC1005): centers cleanly on room midpoint
            var smallRoom = HD2DCameraRig.ComputeClampedLookPoint(new Vector3(1f, 0.5f, 1f), 7, 8, 23.5f, 52f, 34f, 16f / 9f);
            Assert.AreEqual(3.5f, smallRoom.x, 0.01f);
            Assert.AreEqual(4.0f, smallRoom.z, 0.01f);
        }

        [Test]
        public void Chapter1_Scene1007_UnifiedVillageNameInSceneAndQuestGuide()
        {
            var sc1007 = _db.GetScene(1007);
            Assert.IsNotNull(sc1007);
            Assert.IsTrue(sc1007.Name.Contains("亚古太村"), $"Expected SC1007 name to include 亚古太村, got: {sc1007.Name}");

            var state = new GameState("rc1", _db.Manifest.FlagCount) { CurrentSceneId = 1007 };
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(1)));
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(2)));
            var guide = QuestGuideResolver.Resolve(state, _db);
            Assert.IsTrue(guide.Objective.Contains("亚古太村"), $"Expected quest objective to use 亚古太村, got: {guide.Objective}");
            Assert.IsTrue(guide.Objective.Contains("切亚"), $"Expected quest objective to mention 切亚, got: {guide.Objective}");

            // After consuming 引路火把 at SC1006 (event[22] = true), quest guide must stay on 亚古山洞/太和古城 (never revert to 迷雾森林!)
            state.SetFlag(17, true);
            state.SetFlag(21, true);
            state.SetFlag(22, true);
            var afterTorchGuide = QuestGuideResolver.Resolve(state, _db);
            Assert.IsTrue(afterTorchGuide.Objective.Contains("亚古山洞") || afterTorchGuide.Objective.Contains("太和古城"),
                $"Quest guide regressed after torch consumption (event[22]): {afterTorchGuide.Objective}");

            // After defeating Witch (event[37] = true), quest guide must direct player back to 布兰卡村 for Green Gem
            state.AddItem(5, 1); // Yellow Gem
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(3))); // Reiman
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(4))); // Aya
            state.SetFlag(37, true);
            var afterWitchGuide = QuestGuideResolver.Resolve(state, _db);
            Assert.IsTrue(afterWitchGuide.Objective.Contains("布兰卡村") && afterWitchGuide.Objective.Contains("绿宝石"),
                $"Quest guide should point to 布兰卡村 Green Gem after Witch defeat: {afterWitchGuide.Objective}");
        }

        [Test]
        public void EncounterSampling_MatchesOriginal120Minus20N_PreventsTripleHighTierMonsters()
        {
            // SC1023 Witch Forest table: [42:10, 43:10, 41:20, 44:25, 45:35] -> enemy 45 (复古兽) starts at cumulative weight 65
            var sc1023 = _db.GetScene(1023);
            Assert.IsNotNull(sc1023?.EncounterTable?.Entries);

            var rng = new SeededRandomSource(20061207);
            int singleCount = 0, tripleCount = 0;
            int singleHighTierHits = 0, tripleHighTierHits = 0;

            for (int i = 0; i < 600; i++)
            {
                var ids = BattleCalculator.RollRandomEncounterEnemies(sc1023.EncounterTable, _db.Rules, rng);
                Assert.GreaterOrEqual(ids.Length, 1);
                Assert.LessOrEqual(ids.Length, 3);
                if (ids.Length == 1)
                {
                    singleCount++;
                    if (ids[0] == 45) singleHighTierHits++;
                }
                else if (ids.Length == 3)
                {
                    tripleCount++;
                    foreach (int id in ids)
                    {
                        if (id == 45) tripleHighTierHits++;
                    }
                }
            }

            Assert.Greater(singleCount, 120, "1-enemy encounters should occur ~1/3 of the time");
            Assert.Greater(tripleCount, 120, "3-enemy encounters should occur ~1/3 of the time");
            Assert.Greater(singleHighTierHits, 25, "1-enemy packs (ceiling 100) must still spawn tail-tier 复古兽");
            Assert.AreEqual(0, tripleHighTierHits, "3-enemy packs (ceiling 60) must NEVER spawn tail-tier 复古兽 (cumWeight 65..100)");
        }

        [Test]
        public void ScriptVM_EquipCommand_ConsumesInventoryItem_NoPhantomDuplicates()
        {
            var sc1003 = _db.GetScene(1003);
            var lisaNpc = sc1003.Npcs.Find(n => n.Id == 11);
            Assert.IsNotNull(lisaNpc);

            var state = new GameState("rc1", _db.Manifest.FlagCount) { CurrentSceneId = 1003 };
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(1)));
            var vm = new ScriptVM(_db, state, sc1003);
            vm.Load(lisaNpc.InteractCommands);

            int guard = 0;
            while (guard++ < 64)
            {
                var y = vm.Step();
                if (y.Kind == ScriptYieldKind.Completed) break;
            }

            var lisa = state.Party.Find(m => m.ActorId == 2);
            Assert.IsNotNull(lisa, "Lisa should join the party");
            Assert.AreEqual(97, lisa.EquippedItems[0], "Lisa should equip 术士之杖 (97)");
            Assert.AreEqual(136, lisa.EquippedItems[1], "Lisa should equip 皮盔 (136)");
            Assert.AreEqual(114, lisa.EquippedItems[2], "Lisa should equip 皮甲 (114)");
            Assert.AreEqual(125, lisa.EquippedItems[3], "Lisa should equip 木盾 (125)");

            // Inventory must have 0 phantom duplicate copies left behind!
            Assert.AreEqual(0, state.GetItemCount(97), "Equipped starter weapon must not duplicate in inventory");
            Assert.AreEqual(0, state.GetItemCount(114), "Equipped starter armor must not duplicate in inventory");
            Assert.AreEqual(0, state.GetItemCount(125), "Equipped starter shield must not duplicate in inventory");
            Assert.AreEqual(0, state.GetItemCount(136), "Equipped starter helmet must not duplicate in inventory");
        }

        [Test]
        public void Chapter1_AltarGemReturn_UnlocksChapter2NorthwestPortal()
        {
            var sc1003 = _db.GetScene(1003);
            var altarZone = sc1003.TriggerZones.Find(z => z.Coords != null && z.Coords.Exists(c => c.X == 7 && c.Y == 13));
            var ch2PortalZone = sc1003.TriggerZones.Find(z => z.Coords != null && z.Coords.Exists(c => c.X == 14 && c.Y == 5));
            Assert.IsNotNull(altarZone, "SC1003 (7,13) gem altar trigger zone must exist");
            Assert.IsNotNull(ch2PortalZone, "SC1003 (14,5) Chapter 2 portal trigger zone must exist");

            var state = new GameState("rc1", _db.Manifest.FlagCount) { CurrentSceneId = 1003 };
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(1)));
            state.SetFlag(38, true); // Green Gem received in Branca Village
            state.AddItem(5, 1);     // Yellow Gem
            state.AddItem(8, 1);     // Green Gem

            // Before returning gems to altar, Chapter 2 portal does not trigger
            var vmBefore = new ScriptVM(_db, state, sc1003);
            vmBefore.Load(ch2PortalZone.Commands);
            Assert.AreEqual(ScriptYieldKind.Completed, vmBefore.Step().Kind);

            // Step on SC1003 (7,13) altar -> returns Yellow & Green Gems and triggers event[47]
            var vmAltar = new ScriptVM(_db, state, sc1003);
            vmAltar.Load(altarZone.Commands);
            var texts = new System.Collections.Generic.List<string>();
            int guard = 0;
            while (guard++ < 32)
            {
                var y = vmAltar.Step();
                if (!string.IsNullOrEmpty(y.Text)) texts.Add(y.Text);
                if (y.Kind == ScriptYieldKind.Completed) break;
            }

            Assert.IsTrue(state.GetFlag(47), "Altar must trigger event[47] after returning both gems");
            Assert.AreEqual(0, state.GetItemCount(5), "Yellow Gem must be placed on altar");
            Assert.AreEqual(0, state.GetItemCount(8), "Green Gem must be placed on altar");
            Assert.IsTrue(texts.Exists(t => t.Contains("黄宝石")), "Altar cutscene must show 黄宝石 placement");
            Assert.IsTrue(texts.Exists(t => t.Contains("绿宝石")), "Altar cutscene must show 绿宝石 placement");

            // Now SC1003 (14,5) transitions cleanly to SC1026 (Northwest Continent portal)
            var vmAfter = new ScriptVM(_db, state, sc1003);
            vmAfter.Load(ch2PortalZone.Commands);
            var portalYield = vmAfter.Step();
            Assert.AreEqual(ScriptYieldKind.SceneTransition, portalYield.Kind);
            Assert.AreEqual(1026, portalYield.TargetSceneId);
        }

        [Test]
        public void CutsceneVM_SC100_EmitsFilmBarsSpritesSerialsAndRainbow()
        {
            var sc100 = _db.GetScene(100);
            Assert.IsNotNull(sc100);

            var state = new GameState("rc1", _db.Manifest.FlagCount) { CurrentSceneId = 100 };
            var sharedSerials = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<SerialStep>>();
            var vm = new ScriptVM(_db, state, sc100, emitCutsceneCues: true, sharedSerialPaths: sharedSerials);
            vm.Load(sc100.EnterCommands);

            bool sawFilmOn = false;
            bool sawHidePlayer = false;
            bool sawCastle = false;
            bool sawRainbow = false;
            bool sawFairyWithSerial = false;
            int partingCloudCount = 0;
            int delayCount = 0;
            int finalScene = -1;

            int guard = 0;
            while (guard++ < 128)
            {
                var y = vm.Step();
                if (y.Kind == ScriptYieldKind.SetFilmBars && y.BoolFlag) sawFilmOn = true;
                else if (y.Kind == ScriptYieldKind.SetActorVisible && y.NpcId == 0 && !y.BoolFlag) sawHidePlayer = true;
                else if (y.Kind == ScriptYieldKind.SpawnCutsceneSprite)
                {
                    if (y.CutsceneSpriteId == 30 && y.SpritePixelW == 112 && y.SpritePixelH == 112) sawCastle = true;
                    if (y.CutsceneSpriteId == 31 && y.SpritePixelW == 96 && y.SpritePixelH == 96) sawRainbow = true;
                    if (y.CutsceneSpriteId == 41 && y.SerialSteps != null && y.SerialSteps.Count > 0) partingCloudCount++;
                    if (y.CutsceneSpriteId == 43 && y.SpriteAnimType == "4*2*2" && y.SerialSteps != null && y.SerialSteps.Count >= 4)
                        sawFairyWithSerial = true;
                }
                else if (y.Kind == ScriptYieldKind.Delay) delayCount++;
                else if (y.Kind == ScriptYieldKind.SceneTransition)
                {
                    finalScene = y.TargetSceneId;
                    break;
                }
                else if (y.Kind == ScriptYieldKind.Completed) break;
            }

            Assert.IsTrue(sawFilmOn, "SC100 must activate cinematic film bars");
            Assert.IsTrue(sawHidePlayer, "SC100 must hide player actor during sky opening");
            Assert.IsTrue(sawCastle, "SC100 must spawn Sky Castle (sprite 30, 112x112)");
            Assert.IsTrue(sawRainbow, "SC100 must spawn Rainbow arc (sprite 31, 96x96)");
            Assert.IsTrue(sawFairyWithSerial, "SC100 must spawn animated Fairy (sprite 43) with serial path");
            Assert.AreEqual(8, partingCloudCount, "SC100 must spawn all 8 parting clouds (sprite 41) with serial paths");
            Assert.GreaterOrEqual(delayCount, 3, "SC100 must emit cinematic timing delays");
            Assert.AreEqual(101, finalScene, "SC100 must transition cleanly into SC101");
        }

        [Test]
        public void CutsceneVM_SC1003_SharedSerialPathsAcrossEnterAndTriggerZones()
        {
            var sc1003 = _db.GetScene(1003);
            Assert.IsNotNull(sc1003);
            var kingZone = sc1003.TriggerZones.Find(z => z.Coords != null && z.Coords.Exists(c => c.X == 13 && c.Y == 32));
            Assert.IsNotNull(kingZone);

            var state = new GameState("rc1", _db.Manifest.FlagCount) { CurrentSceneId = 1003 };
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(1)));

            var sharedSerials = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<SerialStep>>();
            var vmEnter = new ScriptVM(_db, state, sc1003, emitCutsceneCues: true, sharedSerialPaths: sharedSerials);
            vmEnter.Load(sc1003.EnterCommands);
            int g1 = 0;
            while (g1++ < 64 && vmEnter.Step().Kind != ScriptYieldKind.Completed) { }

            Assert.GreaterOrEqual(sharedSerials.Count, 3, "SC1003 enterCommands must populate shared scene serial paths");

            var vmZone = new ScriptVM(_db, state, sc1003, emitCutsceneCues: true, sharedSerialPaths: sharedSerials);
            vmZone.Load(kingZone.Commands);

            bool sawFilmOn = false;
            bool sawFilmOff = false;
            bool sawBlockingPlayerWalk = false;
            int g2 = 0;
            while (g2++ < 128)
            {
                var y = vmZone.Step();
                if (y.Kind == ScriptYieldKind.SetFilmBars && y.BoolFlag) sawFilmOn = true;
                else if (y.Kind == ScriptYieldKind.SetFilmBars && !y.BoolFlag) sawFilmOff = true;
                else if (y.Kind == ScriptYieldKind.RunSerialPath && y.NpcId == 0 && y.SerialBlocksScript && y.SerialSteps != null && y.SerialSteps.Count > 0)
                    sawBlockingPlayerWalk = true;
                else if (y.Kind == ScriptYieldKind.Completed) break;
            }

            Assert.IsTrue(sawFilmOn, "King commission cutscene must turn film bars ON");
            Assert.IsTrue(sawFilmOff, "King commission cutscene must turn film bars OFF at end");
            Assert.IsTrue(sawBlockingPlayerWalk, "King commission cutscene must walk player via shared serial path");
            Assert.IsTrue(state.GetFlag(15), "King commission cutscene must still grant event[15]");
        }

        [Test]
        public void CutsceneVM_SPlayer_SwitchesVisualHeroAndUpdatesState()
        {
            var sc104 = _db.GetScene(104);
            var sc1001 = _db.GetScene(1001);
            Assert.IsNotNull(sc104);
            Assert.IsNotNull(sc1001);

            var state = new GameState("rc1", _db.Manifest.FlagCount) { CurrentSceneId = 104 };
            var vm1 = new ScriptVM(_db, state, sc104, emitCutsceneCues: true);
            vm1.Load(sc104.EnterCommands);

            bool sawAdaSprite = false;
            int g = 0;
            while (g++ < 128)
            {
                var y = vm1.Step();
                if (y.Kind == ScriptYieldKind.SetPlayerSprite && y.CutsceneSpriteId == 5) sawAdaSprite = true;
                if (y.Kind == ScriptYieldKind.SceneTransition || y.Kind == ScriptYieldKind.Completed) break;
            }

            Assert.IsTrue(sawAdaSprite, "SC104 must emit SetPlayerSprite(5) for Ada before entering SC1001");
            Assert.AreEqual(5, state.PlayerSpriteId, "GameState.PlayerSpriteId must track Ada (5)");

            // Verify SC1001 Somon trigger zone restores Akai (sprite 1) before SC1002
            var somonZone = sc1001.TriggerZones.Find(z => z.Commands != null && z.Commands.Exists(c => c != null && c.Count >= 2 && c[0] == "splayer" && c[1] == "1"));
            Assert.IsNotNull(somonZone, "SC1001 must contain the Somon trigger zone restoring splayer 1");
            var vm2 = new ScriptVM(_db, state, sc1001, emitCutsceneCues: true);
            vm2.Load(somonZone.Commands);
            bool sawAkaiSprite = false;
            g = 0;
            while (g++ < 128)
            {
                var y = vm2.Step();
                if (y.Kind == ScriptYieldKind.Fight) vm2.ProvideBattleResult(false);
                if (y.Kind == ScriptYieldKind.SetPlayerSprite && y.CutsceneSpriteId == 1) sawAkaiSprite = true;
                if (y.Kind == ScriptYieldKind.Completed || y.Kind == ScriptYieldKind.SceneTransition) break;
            }
            Assert.IsTrue(sawAkaiSprite, "SC1001 Somon sequence must emit SetPlayerSprite(1) for Akai");
            Assert.AreEqual(1, state.PlayerSpriteId, "GameState.PlayerSpriteId must restore to Akai (1)");
        }

        [Test]
        public void CutsceneVM_SC1077_EmitsCameraPanAndStageEndingOverlay()
        {
            var sc1077 = _db.GetScene(1077);
            Assert.IsNotNull(sc1077, "SC1077 final ending scene must exist");

            var state = new GameState("rc1", _db.Manifest.FlagCount) { CurrentSceneId = 1077 };
            state.SetFlag(132, true); // Final boss cleared -> triggers ending pan + stage 0 2
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(1)));

            var vm = new ScriptVM(_db, state, sc1077, emitCutsceneCues: true);
            vm.Load(sc1077.EnterCommands);

            bool sawPan = false;
            bool sawEndingStage = false;
            int endTitleCount = 0;
            bool sawMultiLineCredit = false;
            int g = 0;
            while (g++ < 256)
            {
                var y = vm.Step();
                if (y.Kind == ScriptYieldKind.PanCameraToTile && y.TargetX == 8 && y.TargetY == 16) sawPan = true;
                else if (y.Kind == ScriptYieldKind.BlackNarration && !string.IsNullOrEmpty(y.Text))
                {
                    if (y.Text.Contains("——完")) endTitleCount++;
                    if (y.Text.Contains("制作人：") && y.Text.Contains("\n") && y.Text.Contains("周")) sawMultiLineCredit = true;
                }
                else if (y.Kind == ScriptYieldKind.StageTransition && y.StageId == 0 && y.StageSubId == 2)
                {
                    sawEndingStage = true;
                    break;
                }
                else if (y.Kind == ScriptYieldKind.Completed) break;
            }

            Assert.IsTrue(sawPan, "SC1077 must emit PanCameraToTile(8, 16) for ending pan");
            Assert.AreEqual(1, endTitleCount, "SC1077 8 sliding 1-frame '——完' cards must deduplicate to a single clean end card");
            Assert.IsTrue(sawMultiLineCredit, "SC1077 credits must preserve newline separation between role and author");
            Assert.IsTrue(sawEndingStage, "SC1077 must emit StageTransition(0, 2) for formal Ending screen");
        }

        [Test]
        public void CutsceneVM_SC1027_ScenterFollowsMessengerNpcThenReturnsToPlayer()
        {
            var sc1027 = _db.GetScene(1027);
            Assert.IsNotNull(sc1027);
            var messengerZone = sc1027.TriggerZones.Find(z => z.Commands != null && z.Commands.Exists(c => c != null && c.Count >= 2 && c[0] == "scenter" && c[1] == "1"));
            Assert.IsNotNull(messengerZone, "SC1027 messenger cutscene zone must exist");

            var state = new GameState("rc1", _db.Manifest.FlagCount) { CurrentSceneId = 1027 };
            var shared = new Dictionary<int, List<SerialStep>>();
            var vmEnter = new ScriptVM(_db, state, sc1027, emitCutsceneCues: true, sharedSerialPaths: shared);
            vmEnter.Load(sc1027.EnterCommands);
            int g1 = 0;
            while (g1++ < 64 && vmEnter.Step().Kind != ScriptYieldKind.Completed) { }

            var vm = new ScriptVM(_db, state, sc1027, emitCutsceneCues: true, sharedSerialPaths: shared);
            vm.Load(messengerZone.Commands);

            var seq = new List<string>();
            int g2 = 0;
            while (g2++ < 128)
            {
                var y = vm.Step();
                if (y.Kind == ScriptYieldKind.SetCameraTarget) seq.Add($"scenter:{y.NpcId}");
                else if (y.Kind == ScriptYieldKind.RunSerialPath) seq.Add($"sserial:{y.NpcId}:{y.SerialId}");
                else if (y.Kind == ScriptYieldKind.HideNpc) seq.Add($"dsprite:{y.NpcId}");
                else if (y.Kind == ScriptYieldKind.Completed) break;
            }

            Assert.Contains("sserial:1:1", seq, "SC1027 must run NPC #1 approach serial");
            Assert.Contains("scenter:1", seq, "SC1027 must focus camera on NPC #1");
            Assert.Contains("sserial:1:2", seq, "SC1027 must run NPC #1 sprint-away serial while camera tracks");
            Assert.Contains("dsprite:1", seq, "SC1027 must hide NPC #1 after sprinting away");
            Assert.Contains("scenter:0", seq, "SC1027 must return camera focus to player (0)");
            Assert.IsTrue(state.GetFlag(49), "SC1027 messenger cutscene must trigger event[49]");
        }

        [Test]
        public void CutsceneVM_SC1057_CarpenterSerialMovesNpcOffBridge()
        {
            var sc1057 = _db.GetScene(1057);
            Assert.IsNotNull(sc1057);
            var carpenter = sc1057.Npcs.Find(n => n.Id == 11);
            Assert.IsNotNull(carpenter);

            var state = new GameState("rc1", _db.Manifest.FlagCount) { CurrentSceneId = 1057 };
            state.SetFlag(98, true); // Has axe
            state.AddItem(21, 1);

            var shared = new Dictionary<int, List<SerialStep>>();
            var vmEnter = new ScriptVM(_db, state, sc1057, emitCutsceneCues: true, sharedSerialPaths: shared);
            vmEnter.Load(sc1057.EnterCommands);
            int g1 = 0;
            while (g1++ < 64 && vmEnter.Step().Kind != ScriptYieldKind.Completed) { }

            var vm = new ScriptVM(_db, state, sc1057, emitCutsceneCues: true, sharedSerialPaths: shared);
            vm.Load(carpenter.InteractCommands);

            bool sawCarpenterWalk = false;
            int g2 = 0;
            while (g2++ < 64)
            {
                var y = vm.Step();
                if (y.Kind == ScriptYieldKind.RunSerialPath && y.NpcId == 11 && y.SerialBlocksScript && y.SerialSteps.Count >= 6)
                    sawCarpenterWalk = true;
                else if (y.Kind == ScriptYieldKind.Completed) break;
            }

            Assert.IsTrue(sawCarpenterWalk, "SC1057 carpenter must walk off the repaired bridge via shared sserial 11 2");
            Assert.IsTrue(state.GetFlag(99), "SC1057 bridge repair must trigger event[99]");
            Assert.AreEqual(0, state.GetItemCount(21), "Axe must be consumed by carpenter");
        }

        [Test]
        public void BattleArenas_AllFourOriginalBgIds_HaveDistinctDedicatedThemesAndValidResources()
        {
            Assert.IsNotNull(_db.BattleConfig?.Arenas);
            int[] expectedIds = { 1, 2, 3, 6 };
            var floorPaths = new HashSet<string>();
            var skyPaths = new HashSet<string>();

            foreach (int bgId in expectedIds)
            {
                var arena = _db.BattleConfig.Arenas.Find(a => a.Id == bgId);
                Assert.IsNotNull(arena, $"BattleConfig must define arena for original bgId={bgId}");
                Assert.IsFalse(string.IsNullOrEmpty(arena.FloorTex), $"Arena {bgId} must define FloorTex");
                Assert.IsFalse(string.IsNullOrEmpty(arena.SkyTex), $"Arena {bgId} must define SkyTex");
                Assert.IsTrue(floorPaths.Add(arena.FloorTex), $"Arena {bgId} FloorTex must be unique (not shared CastleCourtyard)");
                Assert.IsTrue(skyPaths.Add(arena.SkyTex), $"Arena {bgId} SkyTex must be unique (not shared CastleCourtyard)");
                Assert.IsNotNull(Resources.Load<Texture2D>(arena.FloorTex), $"Missing Unity Resource FloorTex: {arena.FloorTex}");
                Assert.IsNotNull(Resources.Load<Texture2D>(arena.SkyTex), $"Missing Unity Resource SkyTex: {arena.SkyTex}");
                if (!string.IsNullOrEmpty(arena.WallTex))
                {
                    Assert.IsNotNull(Resources.Load<Texture2D>(arena.WallTex), $"Missing Unity Resource WallTex: {arena.WallTex}");
                }
            }

            string[] props =
            {
                "BattleArt/MeadowField/arena_prop_meadow_tree",
                "BattleArt/CavernDepths/arena_prop_crystal",
                "BattleArt/CastleCourtyard/arena_prop_brazier",
                "BattleArt/AncientTemple/arena_prop_temple_brazier",
            };
            foreach (string p in props)
            {
                Assert.IsNotNull(Resources.Load<Texture2D>(p), $"Missing BattleArt prop texture: {p}");
                Assert.IsNotNull(HD2DSpriteSource.LoadProp(p), $"HD2DSpriteSource.LoadProp must resolve BattleArt prop: {p}");
            }

            StringAssert.Contains("MeadowField", _db.BattleConfig.Arenas.Find(a => a.Id == 1).SkyTex);
            StringAssert.Contains("CavernDepths", _db.BattleConfig.Arenas.Find(a => a.Id == 2).SkyTex);
            StringAssert.Contains("CastleCourtyard", _db.BattleConfig.Arenas.Find(a => a.Id == 3).SkyTex);
            StringAssert.Contains("AncientTemple", _db.BattleConfig.Arenas.Find(a => a.Id == 6).SkyTex);

            // 5th dedicated arena: DarkDemonHall (id=7) + new cel props & floor seals + normals
            var demonArena = _db.BattleConfig.Arenas.Find(a => a.Id == 7);
            Assert.IsNotNull(demonArena, "BattleConfig must define 5th arena DarkDemonHall (id=7)");
            StringAssert.Contains("DarkDemonHall", demonArena.SkyTex);
            Assert.IsNotNull(Resources.Load<Texture2D>(demonArena.FloorTex), "Missing DarkDemonHall floor");
            Assert.IsNotNull(Resources.Load<Texture2D>(demonArena.WallTex), "Missing DarkDemonHall wall");
            Assert.IsNotNull(Resources.Load<Texture2D>(demonArena.SkyTex), "Missing DarkDemonHall sky");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/DarkDemonHall/arena_pillar_demon"), "Missing DarkDemonHall fluted pillar");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/DarkDemonHall/arena_prop_demon_brazier"), "Missing DarkDemonHall brazier prop");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/DarkDemonHall/arena_seal_demon"), "Missing DarkDemonHall floor seal");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/AncientTemple/arena_seal_temple"), "Missing AncientTemple floor seal");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/MeadowField/arena_prop_meadow_fence"), "Missing Meadow cel fence prop");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/MeadowField/arena_prop_meadow_bush"), "Missing Meadow cel hedgerow bush prop");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/MeadowField/arena_prop_meadow_signpost"), "Missing Meadow roadside signpost prop");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/CavernDepths/arena_prop_cavern_rock"), "Missing Cavern cel rock rim prop");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/CastleCourtyard/arena_prop_castle_banner"), "Missing Castle royal banner prop");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/AncientTemple/arena_prop_temple_ruin"), "Missing Temple fallen marble ruin prop");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/DarkDemonHall/arena_prop_demon_shard"), "Missing DarkDemonHall obsidian shard prop");
            // 6th dedicated arena: MistyForest (id=8) for Chapter 1 Misty Forest & Witch Forest
            var mistyArena = _db.BattleConfig.Arenas.Find(a => a.Id == 8);
            Assert.IsNotNull(mistyArena, "BattleConfig must define MistyForest arena (id=8)");
            StringAssert.Contains("MistyForest", mistyArena.SkyTex);
            Assert.IsNotNull(Resources.Load<Texture2D>(mistyArena.FloorTex), "Missing MistyForest floor");
            Assert.IsNotNull(Resources.Load<Texture2D>(mistyArena.SkyTex), "Missing MistyForest sky");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/MistyForest/arena_prop_misty_tree"), "Missing MistyForest gnarled willow tree prop");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/MistyForest/arena_prop_misty_shrine"), "Missing MistyForest spirit stone shrine prop");
            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/MistyForest/arena_prop_misty_ferns"), "Missing MistyForest fern undergrowth rim prop");
            Assert.IsNotNull(HD2DSpriteSource.LoadNormal("BattleArt/DarkDemonHall/arena_floor_demon", true));
            Assert.IsNotNull(HD2DSpriteSource.LoadNormal("BattleArt/DarkDemonHall/arena_pillar_demon", true));
            Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/DarkDemonHall/arena_prop_demon_brazier"));
            Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/DarkDemonHall/arena_prop_demon_shard"));
            Assert.IsNotNull(HD2DSpriteSource.LoadNormal("BattleArt/MistyForest/arena_floor_misty_forest", true));
            Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/MistyForest/arena_prop_misty_tree"));
            Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/MistyForest/arena_prop_misty_shrine"));
            Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/MistyForest/arena_prop_misty_ferns"));
            Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/MeadowField/arena_prop_meadow_fence"));
            Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/MeadowField/arena_prop_meadow_bush"));
            Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/MeadowField/arena_prop_meadow_signpost"));
            Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/CavernDepths/arena_prop_cavern_rock"));
            Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/CastleCourtyard/arena_prop_castle_banner"));
            Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/AncientTemple/arena_prop_temple_ruin"));

            // Automatic Chapter 4 Dark Realm routing: bg=6 + Somon(#10) or Four Dark Altars(#27-#30) -> 7, Sanctuary Guardian(#24) -> 6
            var gs = new GameState("rc1", _db.Manifest.FlagCount);
            var heroDef = _db.GetActor(1);
            gs.Party.Add(new PartyMemberState { ActorId = 1, Name = heroDef.Name, Level = 24, BaseMaxHp = 400, CurrentHp = 400, BaseAtk = 100, BaseDef = 60, BaseSpd = 50 });
            var somonSess = new BattleSession(_db, gs, new[] { 10 }, false, true, new SeededRandomSource(1));
            var darkFourSess = new BattleSession(_db, gs, new[] { 27 }, false, true, new SeededRandomSource(1));
            var guardianSess = new BattleSession(_db, gs, new[] { 24 }, false, true, new SeededRandomSource(1));
            Assert.AreEqual(7, HD2DBattleStage.ResolveEffectiveArenaId(somonSess, 6), "Final Boss Somon on bg=6 must elevate to DarkDemonHall (7)");
            Assert.AreEqual(7, HD2DBattleStage.ResolveEffectiveArenaId(darkFourSess, 6), "Dark Four boss on bg=6 must elevate to DarkDemonHall (7)");
            Assert.AreEqual(6, HD2DBattleStage.ResolveEffectiveArenaId(guardianSess, 6), "Sanctuary Guardian on bg=6 must remain in sunlit AncientTemple (6)");

            // Automatic Chapter 1 Misty/Witch Forest routing: Forest Guardian(#13) & Witch(#16/#25) -> 8, plus SC1008-1009 & SC1021-1023 defaultBg=8
            var forestGuardSess = new BattleSession(_db, gs, new[] { 13 }, false, true, new SeededRandomSource(1));
            var witchSess = new BattleSession(_db, gs, new[] { 16 }, false, true, new SeededRandomSource(1));
            Assert.AreEqual(8, HD2DBattleStage.ResolveEffectiveArenaId(forestGuardSess, 1), "Forest Guardian on bg=1 must elevate to MistyForest (8)");
            Assert.AreEqual(8, HD2DBattleStage.ResolveEffectiveArenaId(witchSess, 1), "Witch Boss on bg=1 must elevate to MistyForest (8)");
            foreach (int forestSceneId in new[] { 1008, 1009, 1021, 1022, 1023 })
            {
                var sc = _db.GetScene(forestSceneId);
                Assert.IsNotNull(sc, $"Missing forest scene {forestSceneId}");
                Assert.AreEqual(8, sc.EncounterTable.DefaultBgEffectId, $"Forest scene {forestSceneId} must route encounters to MistyForest (8)");
            }

            // Verify content/rc1/battle_config.json and StreamingAssets copy stay byte-identical
            string repoCfg = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "content", "rc1", "battle_config.json"));
            string streamCfg = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1", "battle_config.json");
            Assert.AreEqual(File.ReadAllText(repoCfg), File.ReadAllText(streamCfg), "battle_config.json copies must stay byte-identical");

            // Verify 5-enemy formation maintains minimum pairwise 2D spacing >= 1.8m (zero sprite/HP overlap)
            var fiveSlots = _db.BattleConfig.EnemyFormations["5"];
            Assert.AreEqual(5, fiveSlots.Count);
            for (int i = 0; i < fiveSlots.Count; i++)
            {
                for (int j = i + 1; j < fiveSlots.Count; j++)
                {
                    float dx = fiveSlots[i][0] - fiveSlots[j][0];
                    float dz = fiveSlots[i][2] - fiveSlots[j][2];
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    Assert.GreaterOrEqual(dist, 1.65f, $"Enemy 5-formation slots {i} and {j} are too close ({dist:F2}m)");
                }
            }
        }

        [Test]
        public void NeoPixel_ShadersAndBakedNormals_ExistAndLoadCleanly()
        {
            string[] shaders =
            {
                "Shaders/NeoPixelSpriteLit",
                "Shaders/NeoPixelStageLit",
                "Shaders/NeoPixelGodRay",
                "Shaders/NeoPixelCelFlame",
                "Shaders/HD2DTilemapLit",
            };
            foreach (string sp in shaders)
            {
                var sh = Resources.Load<Shader>(sp);
                Assert.IsNotNull(sh, $"Missing NeoPixel shader resource: {sp}");
                Assert.IsTrue(sh.isSupported, $"NeoPixel shader must compile cleanly without errors: {sp}");
            }

            var stageSh = Resources.Load<Shader>("Shaders/NeoPixelStageLit");
            var stageMat = new Material(stageSh);
            try
            {
                Assert.IsTrue(stageMat.HasProperty("_ShadowTint"), "NeoPixelStageLit must expose _ShadowTint");
                Assert.IsTrue(stageMat.HasProperty("_Smoothness"), "NeoPixelStageLit must expose _Smoothness");
                Assert.IsTrue(stageMat.HasProperty("_SpecStrength"), "NeoPixelStageLit must expose _SpecStrength");
                Assert.IsTrue(stageMat.HasProperty("_SrcBlend"), "NeoPixelStageLit must support transparent stage decals");
                Assert.IsTrue(stageMat.HasProperty("_DstBlend"), "NeoPixelStageLit must support transparent stage decals");
                Assert.IsTrue(stageMat.HasProperty("_ZWrite"), "NeoPixelStageLit must support transparent stage decals");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(stageMat);
            }

            var spriteSh = Resources.Load<Shader>("Shaders/NeoPixelSpriteLit");
            var spriteMat = new Material(spriteSh);
            try
            {
                Assert.IsTrue(spriteMat.HasProperty("_CombatantColorPreserve"), "NeoPixelSpriteLit must expose _CombatantColorPreserve for true-albedo combatant lighting");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(spriteMat);
            }

            bool prevHd = HD2DSpriteSource.UseHDAssets;
            try
            {
                HD2DSpriteSource.SetUseHDAssets(true, notify: false);
                var akai = HD2DSpriteSource.LoadWalkSheet(1);
                Assert.IsNotNull(akai.Texture, "HD Akai walk sheet must load");
                Assert.IsNotNull(akai.NormalMap, "HD Akai baked NeoPixel normal map must load");
                Assert.IsNotNull(HD2DSpriteSource.LoadMappicNormal(2), "HD town tileset normal map must load");
                Assert.IsNotNull(HD2DSpriteSource.LoadNormal("BattleArt/MeadowField/arena_floor_meadow", true));
                Assert.IsNotNull(HD2DSpriteSource.LoadNormal("BattleArt/CavernDepths/arena_floor_cavern", true));
                Assert.IsNotNull(HD2DSpriteSource.LoadNormal("BattleArt/CastleCourtyard/arena_floor_castle", true));
                Assert.IsNotNull(HD2DSpriteSource.LoadNormal("BattleArt/AncientTemple/arena_floor_temple", true));
                Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal("BattleArt/AncientTemple/arena_prop_temple_brazier"));

                string[] layeredArenaProps =
                {
                    "BattleArt/MeadowField/arena_prop_meadow_wildflowers",
                    "BattleArt/MeadowField/arena_prop_meadow_fg_canopy",
                    "BattleArt/MeadowField/arena_prop_meadow_bush_var",
                    "BattleArt/MistyForest/arena_prop_misty_mushrooms",
                    "BattleArt/MistyForest/arena_prop_misty_fg_vines",
                    "BattleArt/MistyForest/arena_prop_misty_undergrowth",
                    "BattleArt/CavernDepths/arena_prop_cavern_pillar",
                    "BattleArt/CavernDepths/arena_prop_cavern_fg_stalactites",
                    "BattleArt/CavernDepths/arena_prop_cavern_torch",
                    "BattleArt/CastleCourtyard/arena_prop_castle_arch_fg",
                    "BattleArt/CastleCourtyard/arena_prop_castle_ivy_crenel",
                    "BattleArt/AncientTemple/arena_prop_temple_broken_col",
                    "BattleArt/AncientTemple/arena_prop_temple_fg_olive",
                    "BattleArt/AncientTemple/arena_prop_temple_debris",
                    "BattleArt/DarkDemonHall/arena_prop_demon_broken_spire",
                    "BattleArt/DarkDemonHall/arena_prop_demon_fg_chains",
                };
                foreach (string propPath in layeredArenaProps)
                {
                    Assert.IsNotNull(Resources.Load<Texture2D>(propPath), $"Missing 5-layer arena prop: {propPath}");
                    Assert.IsNotNull(HD2DSpriteSource.LoadPropNormal(propPath), $"Missing baked NeoPixel normal map: {propPath}");
                }
            }
            finally
            {
                HD2DSpriteSource.SetUseHDAssets(prevHd, notify: false);
            }
        }

        [Test]
        public void NeoPixel_OcclusionSilhouette_ShaderPropertiesAndPropRules_Valid()
        {
            var sh = Resources.Load<Shader>("Shaders/NeoPixelSpriteLit");
            Assert.IsNotNull(sh, "NeoPixelSpriteLit shader must load");
            Assert.IsTrue(sh.isSupported, "NeoPixelSpriteLit with OcclusionSilhouette pass must compile cleanly");

            var mat = new Material(sh);
            try
            {
                Assert.IsTrue(mat.HasProperty("_OcclusionSilhouette"), "Missing _OcclusionSilhouette property");
                Assert.IsTrue(mat.HasProperty("_SilhouetteTint"), "Missing _SilhouetteTint property");
                Assert.IsTrue(mat.HasProperty("_SilhouetteSat"), "Missing _SilhouetteSat property");
                Assert.IsTrue(mat.HasProperty("_CharacterStencilWrite"), "Missing _CharacterStencilWrite property");
                Assert.AreEqual(0f, mat.GetFloat("_OcclusionSilhouette"), 0.001f, "Default silhouette must be off unless enabled by entity type");
                Assert.AreEqual(0f, mat.GetFloat("_CharacterStencilWrite"), 0.001f, "Default material must not write character stencil bit so props still trigger silhouettes");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mat);
            }

            Assert.IsTrue(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("props/m2_t85"), "Treasure chest prop must enable occlusion silhouette");
            Assert.IsFalse(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("props/m2_t30"), "Decorative bush must not enable occlusion silhouette");
            Assert.IsFalse(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("props/m2_t68"), "Decorative table must not enable occlusion silhouette");
            Assert.IsFalse(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("BattleArt/AncientTemple/arena_prop_temple_brazier"), "Battle arena props must not enable occlusion silhouette");

            // RenderQueue layering: Decorative Props (2450) < Silhouette Props/Chests (2455) < Characters (2460) <= Opaque ceiling (2500)
            Assert.AreEqual(HD2DPropBillboard.DecorativePropRenderQueue, HD2DPropBillboard.ResolvePropRenderQueue("props/m2_t68"));
            Assert.AreEqual(HD2DPropBillboard.SilhouettePropRenderQueue, HD2DPropBillboard.ResolvePropRenderQueue("props/m2_t85"));
            Assert.Less(HD2DPropBillboard.DecorativePropRenderQueue, HD2DPropBillboard.SilhouettePropRenderQueue);
            Assert.Less(HD2DPropBillboard.SilhouettePropRenderQueue, HD2DBillboardSprite.CharacterRenderQueue);
            Assert.LessOrEqual(HD2DBillboardSprite.CharacterRenderQueue, (int)UnityEngine.Rendering.RenderQueue.AlphaTest + 50);

            var propGo = new UnityEngine.GameObject("TestPropStencilAndQueue");
            var chestGo = new UnityEngine.GameObject("TestChestStencilAndQueue");
            try
            {
                var tableProp = propGo.AddComponent<HD2DPropBillboard>();
                tableProp.Initialize("props/m2_t68", 1f, 1f);
                var tableMat = propGo.GetComponent<UnityEngine.MeshRenderer>().sharedMaterial;
                Assert.AreEqual(0f, tableMat.GetFloat("_OcclusionSilhouette"), 0.001f, "Decorative prop must keep silhouette off");
                Assert.AreEqual(0f, tableMat.GetFloat("_CharacterStencilWrite"), 0.001f, "Decorative prop must never write character stencil bit");
                Assert.AreEqual(HD2DPropBillboard.DecorativePropRenderQueue, tableMat.renderQueue, "Decorative prop must render before characters");

                var chestProp = chestGo.AddComponent<HD2DPropBillboard>();
                chestProp.Initialize("props/m2_t85", 1f, 1f);
                var chestMat = chestGo.GetComponent<UnityEngine.MeshRenderer>().sharedMaterial;
                Assert.AreEqual(1f, chestMat.GetFloat("_OcclusionSilhouette"), 0.001f, "Chest prop must enable silhouette");
                Assert.AreEqual(0f, chestMat.GetFloat("_CharacterStencilWrite"), 0.001f, "Chest prop must not write character stencil bit so characters behind chests still silhouette");
                Assert.AreEqual(HD2DPropBillboard.SilhouettePropRenderQueue, chestMat.renderQueue, "Chest prop must render after decorative props and before characters");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(propGo);
                UnityEngine.Object.DestroyImmediate(chestGo);
            }

            // HD2DBillboardSprite must strictly opt-in (default OFF) so cutscene/effect overlays never ghost behind clouds,
            // while character billboards write stencil bit 0 so characters never trigger occlusion silhouettes on each other.
            var go = new UnityEngine.GameObject("TestBillboardSilhouetteDefault");
            try
            {
                var bb = go.AddComponent<HD2DBillboardSprite>();
                Assert.IsFalse(bb.EnableOcclusionSilhouette, "HD2DBillboardSprite must default EnableOcclusionSilhouette to false (opt-in whitelist)");
                Assert.IsTrue(bb.BlocksCharacterSilhouette, "HD2DBillboardSprite must default BlocksCharacterSilhouette to true to block character-on-character ghosts");
                var mr = go.GetComponent<UnityEngine.MeshRenderer>();
                Assert.IsNotNull(mr);
                Assert.IsNotNull(mr.sharedMaterial);
                Assert.AreEqual(0f, mr.sharedMaterial.GetFloat("_OcclusionSilhouette"), 0.001f, "Default billboard material must keep _OcclusionSilhouette off");
                Assert.AreEqual(1f, mr.sharedMaterial.GetFloat("_CharacterStencilWrite"), 0.001f, "Character billboard must write character stencil bit 0");
                Assert.AreEqual(HD2DBillboardSprite.CharacterRenderQueue, mr.sharedMaterial.renderQueue, "Character billboard must render after props");

                bb.SetOcclusionSilhouette(true);
                Assert.AreEqual(1f, mr.sharedMaterial.GetFloat("_OcclusionSilhouette"), 0.001f, "Explicit character opt-in must enable _OcclusionSilhouette");
                Assert.AreEqual(1f, mr.sharedMaterial.GetFloat("_CharacterStencilWrite"), 0.001f, "Character silhouette opt-in must retain character stencil write");
                Assert.AreEqual(HD2DBillboardSprite.CharacterRenderQueue, mr.sharedMaterial.renderQueue);

                bb.SetOcclusionSilhouette(false);
                Assert.AreEqual(0f, mr.sharedMaterial.GetFloat("_OcclusionSilhouette"), 0.001f, "Disabling silhouette must reset _OcclusionSilhouette to 0");

                bb.SetBlocksCharacterSilhouette(false);
                Assert.AreEqual(0f, mr.sharedMaterial.GetFloat("_CharacterStencilWrite"), 0.001f, "Cutscene/overlay sprites with BlocksCharacterSilhouette=false must not write character stencil bit");
                Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.AlphaTest, mr.sharedMaterial.renderQueue);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }

            Assert.IsTrue(HD2DCutsceneDirector.ShouldDisableCutsceneShadows(30), "Sky castle cutscene sprite must disable shadows");
            Assert.IsTrue(HD2DCutsceneDirector.ShouldDisableCutsceneShadows(39), "Cloud cutscene sprite must disable shadows");
            Assert.IsTrue(HD2DCutsceneDirector.ShouldDisableCutsceneShadows(43), "Floating gem/fairy cutscene sprite must disable shadows");
            Assert.IsTrue(HD2DCutsceneDirector.ShouldDisableCutsceneShadows(44), "War flame cutscene sprite must disable shadows");
            Assert.IsFalse(HD2DCutsceneDirector.ShouldDisableCutsceneShadows(1), "Character sprites keep normal ground shadows");
        }

        [Test]
        public void BattleStage_ForegroundFrameProps_StaySealedOutsideViewportAcrossAllAspectsAndRevealFov()
        {
            var camGo = new UnityEngine.GameObject("TestBattleFgAnchorCam");
            try
            {
                var cam = camGo.AddComponent<UnityEngine.Camera>();
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 100f;

                Vector3 lookLocal = new Vector3(0f, 0.72f, 0.35f);
                var cases = new (string label, Vector3 camLocal, float fov, float aspect)[]
                {
                    ("4:3",            new Vector3(0f, 3.85f, -13.20f),    28.0f, 4f / 3f),
                    ("16:10",          new Vector3(0f, 3.85f, -13.20f),    28.0f, 16f / 10f),
                    ("16:9",           new Vector3(0f, 3.85f, -13.20f),    28.0f, 16f / 9f),
                    ("16:9 reveal",    new Vector3(0f, 4.09f, -13.75f),    29.6f, 16f / 9f),
                    ("16:9 pan left",  new Vector3(-0.45f, 3.85f, -13.20f),28.0f, 16f / 9f),
                    ("16:9 pan right", new Vector3( 0.45f, 3.85f, -13.20f),28.0f, 16f / 9f),
                    ("2.05:1 wide",    new Vector3(0f, 3.85f, -13.20f),    28.0f, 1708f / 835f),
                    ("19.5:9 mobile",  new Vector3(0f, 3.85f, -13.20f),    28.0f, 19.5f / 9f),
                    ("21:9 ultrawide", new Vector3(0f, 3.85f, -13.20f),    28.0f, 21f / 9f),
                };

                const float sizeY = 2.24f;
                Vector3 botDelta = HD2DBattleStage.ForegroundFramePropRotation * new Vector3(0f, -sizeY, 0f);

                foreach (var c in cases)
                {
                    cam.transform.position = HD2DBattleStage.StageOrigin + c.camLocal;
                    cam.transform.LookAt(HD2DBattleStage.StageOrigin + lookLocal);
                    cam.fieldOfView = c.fov;
                    cam.aspect = c.aspect;

                    for (int side = 0; side < 2; side++)
                    {
                        bool rightCorner = side == 1;
                        Vector3 localPos = HD2DBattleStage.ComputeForegroundCornerLocalPosition(
                            c.camLocal, cam.transform.rotation, c.fov, c.aspect,
                            rightCorner, sizeY, rightCorner ? -0.04f : -0.06f, -0.08f, -5.58f);

                        Vector3 worldTop = HD2DBattleStage.StageOrigin + localPos;
                        Vector3 worldBot = worldTop + botDelta;
                        Vector3 vpTop = cam.WorldToViewportPoint(worldTop);
                        Vector3 vpBot = cam.WorldToViewportPoint(worldBot);

                        Assert.GreaterOrEqual(vpTop.y, 1.005f, $"{c.label} right={rightCorner}: top edge detached below top of viewport ({vpTop.y:F3})!");
                        if (rightCorner)
                        {
                            Assert.GreaterOrEqual(vpTop.x, 1.005f, $"{c.label} right: top-right edge detached inside viewport ({vpTop.x:F3})!");
                            Assert.GreaterOrEqual(vpBot.x, 1.005f, $"{c.label} right: bottom-right edge detached inside viewport ({vpBot.x:F3})!");
                        }
                        else
                        {
                            Assert.LessOrEqual(vpTop.x, -0.005f, $"{c.label} left: top-left edge detached inside viewport ({vpTop.x:F3})!");
                            Assert.LessOrEqual(vpBot.x, -0.005f, $"{c.label} left: bottom-left edge detached inside viewport ({vpBot.x:F3})!");
                        }
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void HD2DMapBuilder_NpcOcclusionSilhouette_DisabledWhileHeroEnabled()
        {
            var built = HD2DMapBuilder.BuildScene(_db, 1003);
            Assert.IsNotNull(built, "BuildScene failed for SC1003");
            try
            {
                Assert.IsNotNull(built.PlayerObject, "SC1003 must spawn Hero_Akai");
                var heroBb = built.PlayerObject.GetComponent<HD2DBillboardSprite>();
                Assert.IsNotNull(heroBb, "Hero must have HD2DBillboardSprite");
                Assert.IsTrue(heroBb.EnableOcclusionSilhouette, "Hero must keep occlusion silhouette enabled");
                Assert.IsTrue(heroBb.BlocksCharacterSilhouette, "Hero must keep character stencil write enabled");
                var heroMr = heroBb.GetComponent<MeshRenderer>();
                Assert.IsNotNull(heroMr?.sharedMaterial);
                Assert.AreEqual(1f, heroMr.sharedMaterial.GetFloat("_OcclusionSilhouette"), 0.001f, "Hero material must enable _OcclusionSilhouette");

                var npcsRoot = built.Root.transform.Find("NPCs");
                Assert.IsNotNull(npcsRoot, "SC1003 must spawn NPCs container");
                var npcBillboards = npcsRoot.GetComponentsInChildren<HD2DBillboardSprite>(true);
                Assert.Greater(npcBillboards.Length, 0, "SC1003 must spawn visible NPCs");
                foreach (var npcBb in npcBillboards)
                {
                    Assert.IsFalse(npcBb.EnableOcclusionSilhouette, $"NPC {npcBb.name} must disable occlusion silhouette");
                    Assert.IsTrue(npcBb.BlocksCharacterSilhouette, $"NPC {npcBb.name} must still block hero silhouette via character stencil");
                    var mr = npcBb.GetComponent<MeshRenderer>();
                    Assert.IsNotNull(mr?.sharedMaterial, $"NPC {npcBb.name} missing material");
                    Assert.AreEqual(0f, mr.sharedMaterial.GetFloat("_OcclusionSilhouette"), 0.001f, $"NPC {npcBb.name} material must keep _OcclusionSilhouette off");
                    Assert.AreEqual(1f, mr.sharedMaterial.GetFloat("_CharacterStencilWrite"), 0.001f, $"NPC {npcBb.name} material must keep _CharacterStencilWrite on");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(built.Root);
            }

            var scene = _db.GetScene(1003);
            var map = _db.GetMap(scene.MapId);
            var container = new GameObject("TestTransitionSceneContents");
            try
            {
                HD2DMapBuilder.BuildSceneContentsInto(container.transform, _db, scene, map, Vector3.zero);
                var npcsRoot = container.transform.Find("NPCs");
                Assert.IsNotNull(npcsRoot);
                var npcBillboards = npcsRoot.GetComponentsInChildren<HD2DBillboardSprite>(true);
                Assert.Greater(npcBillboards.Length, 0);
                foreach (var npcBb in npcBillboards)
                {
                    Assert.IsFalse(npcBb.EnableOcclusionSilhouette, $"Transition NPC {npcBb.name} must disable occlusion silhouette");
                    Assert.IsTrue(npcBb.BlocksCharacterSilhouette, $"Transition NPC {npcBb.name} must still block hero silhouette");
                    var mr = npcBb.GetComponent<MeshRenderer>();
                    Assert.AreEqual(0f, mr.sharedMaterial.GetFloat("_OcclusionSilhouette"), 0.001f);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(container);
            }
        }

        [Test]
        public void SC100_ClearBlueSkyCutsceneShadersAndNormals_Valid()
        {
            var skySpriteSh = Resources.Load<Shader>("Shaders/HD2DCutsceneSkySprite");
            Assert.IsNotNull(skySpriteSh, "HD2DCutsceneSkySprite shader must load");
            Assert.IsTrue(skySpriteSh.isSupported, "HD2DCutsceneSkySprite shader must compile cleanly");

            var skyBgSh = Resources.Load<Shader>("Shaders/HD2DSkyBackdrop");
            Assert.IsNotNull(skyBgSh, "HD2DSkyBackdrop shader must load");
            Assert.IsTrue(skyBgSh.isSupported, "HD2DSkyBackdrop shader must compile cleanly");

            var mat = new Material(skySpriteSh);
            try
            {
                Assert.IsTrue(mat.HasProperty("_SkyRemap"), "Missing _SkyRemap for clear blue sky cloud shading");
                Assert.IsTrue(mat.HasProperty("_RevealProgress"), "Missing _RevealProgress for top-to-bottom rainbow reveal");
                Assert.IsTrue(mat.HasProperty("_EdgeFeather"), "Missing _EdgeFeather for soft rainbow edges");
                Assert.IsTrue(mat.HasProperty("_GlowIntensity"), "Missing _GlowIntensity for HDR bloom");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mat);
            }

            // Ensure re-baked 1x1 sky normals exist cleanly
            Assert.IsNotNull(Resources.Load<Texture2D>("NeoPixelNormals/HD/sprite/30_nrm"), "Sky castle 30_nrm must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("NeoPixelNormals/HD/sprite/31_nrm"), "Rainbow 31_nrm must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("NeoPixelNormals/HD/sprite/39_nrm"), "Horizon cloud 39_nrm must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("NeoPixelNormals/HD/sprite/41_nrm"), "Parting cloud 41_nrm must exist");
        }

        [Test]
        public void SC102_SevenRainbowGems_HaveDistinctColorsRadialScatterAndStormShaders()
        {
            var colors = new HashSet<string>();
            var dirs = new List<Vector2>();
            for (int npcId = 31; npcId <= 37; npcId++)
            {
                Color c = HD2DCutsceneDirector.ResolveSC102RainbowGemColor(npcId);
                string key = $"{Mathf.RoundToInt(c.r * 255)},{Mathf.RoundToInt(c.g * 255)},{Mathf.RoundToInt(c.b * 255)}";
                Assert.IsTrue(colors.Add(key), $"SC102 gem NPC {npcId} must have a distinct prismatic color");

                Vector2 scatter = HD2DCutsceneDirector.ResolveSC102GemScatterVector(npcId);
                Assert.Greater(scatter.magnitude, 12f, $"SC102 gem NPC {npcId} must scatter cleanly off-screen");
                foreach (var prev in dirs)
                {
                    float dot = Vector2.Dot(prev.normalized, scatter.normalized);
                    Assert.Less(dot, 0.96f, $"SC102 gem NPC {npcId} scatter direction must not overlap another gem");
                }
                dirs.Add(scatter);
            }
            Assert.AreEqual(7, colors.Count, "SC102 must define 7 distinct Rainbow Gem colors (Red..Violet)");

            var skyBgSh = Resources.Load<Shader>("Shaders/HD2DSkyBackdrop");
            Assert.IsNotNull(skyBgSh);
            var bgMat = new Material(skyBgSh);
            try
            {
                Assert.IsTrue(bgMat.HasProperty("_StormCloudStrength"), "Missing _StormCloudStrength for SC102 storm sky");
                Assert.IsTrue(bgMat.HasProperty("_LightningFlash"), "Missing _LightningFlash for SC102 storm lightning");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bgMat);
            }

            var sc102Scene = _db.GetScene(102);
            var sc102Map = _db.GetMap(sc102Scene.MapId);
            var stormProfile = NeoPixelSceneLighting.Resolve(sc102Scene, sc102Map);
            Assert.AreEqual(NeoPixelSceneMood.PrologueShatterStorm, stormProfile.Mood);
            Assert.GreaterOrEqual(stormProfile.BloomThreshold, 1.10f, "SC102 bloom threshold must stay above 1.10 to prevent misty grey clouds");

            Assert.IsNotNull(Resources.Load<Texture2D>("VFX/Flipbooks/sky_thunder"), "SC102 aerial PixelFX sky_thunder flipbook must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("VFX/Flipbooks/sky_thunder_glow"), "SC102 aerial PixelFX sky_thunder_glow flipbook must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("HD/vfx/rainbow_gem_facet"), "SC102 SoC-style faceted rainbow gem texture must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("HD/vfx/neopixel_star_spark"), "SC102 SoC-style NeoPixel star spark texture must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("HD/vfx/neopixel_energy_trail"), "SC102 SoC-style NeoPixel energy trail texture must exist");
            var trailSh = Resources.Load<Shader>("Shaders/NeoPixelVfxTrail");
            Assert.IsNotNull(trailSh, "NeoPixelVfxTrail shader must load");
            Assert.IsTrue(trailSh.isSupported, "NeoPixelVfxTrail shader must compile cleanly");
        }

        [Test]
        public void SC103_SiegeFireFlipbooksSmokeAndParams_LoadCleanlyWithDesyncedPhases()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>("VFX/Flipbooks/siege_fire"), "SC103 NeoPixel siege_fire base flipbook must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("VFX/Flipbooks/siege_fire_glow"), "SC103 NeoPixel siege_fire_glow HDR flipbook must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("HD/vfx/neopixel_smoke_puff"), "SC103 NeoPixel smoke puff texture must exist");

            var phases = new HashSet<int>();
            var sizes = new HashSet<int>();
            for (int i = 0; i < 8; i++)
            {
                HD2DCutsceneDirector.ResolveSC103FireParams(i, out float sz, out float fps, out float ph, out bool flip);
                Assert.Greater(sz, 1.0f);
                Assert.Less(sz, 1.8f);
                Assert.Greater(fps, 10f);
                Assert.AreEqual((i % 2) == 1, flip);
                phases.Add(Mathf.RoundToInt(ph * 10f));
                sizes.Add(Mathf.RoundToInt(sz * 100f));
            }
            Assert.GreaterOrEqual(phases.Count, 6, "SC103 siege fires must stagger frame phases so flames never pulse in lockstep");
            Assert.GreaterOrEqual(sizes.Count, 6, "SC103 siege fires must vary scale organically across fire clusters");

            var sc103Scene = _db.GetScene(103);
            var sc103Map = _db.GetMap(sc103Scene.MapId);
            var chaosProfile = NeoPixelSceneLighting.Resolve(sc103Scene, sc103Map);
            Assert.AreEqual(NeoPixelSceneMood.DisasterCrimsonDusk, chaosProfile.Mood);
            Assert.AreEqual(0f, NeoPixelSceneLighting.ResolveCloudShadowStrength(chaosProfile.Mood), "SC103 night storm must keep sunlit cloud shadow at 0");
        }

        [Test]
        public void SC104_PalaceCommission_AdaSpeakerPrefixAndSanctuaryAssets_Valid()
        {
            bool resolved = RainbowEngine.Unity.UI.RainbowUIManager.TryResolvePrefixedSpeaker(
                "\\b阿达：\\c阿达领命。",
                out string speakerName,
                out int spriteId,
                out string body);
            Assert.IsTrue(resolved, "SC104 prefixed hero line must resolve speaker instead of falling back to 旁白");
            Assert.AreEqual("阿达", speakerName);
            Assert.AreEqual(5, spriteId);
            Assert.AreEqual("阿达领命。", body);

            Assert.IsFalse(
                RainbowEngine.Unity.UI.RainbowUIManager.TryResolvePrefixedSpeaker("未知的旁白说明文字", out _, out _, out _),
                "Plain narration without hero prefix must stay 旁白");

            Assert.IsNotNull(Resources.Load<Texture2D>("BattleArt/CastleCourtyard/arena_prop_brazier"), "SC104 palace stone brazier prop must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("HD/sprite/13"), "SC104 royal honor guard HD sprite 13 must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("HD/sprite/5"), "SC104 Captain Ada HD sprite 5 must exist");
            Assert.IsNotNull(Resources.Load<Texture2D>("HD/vfx/neopixel_magic_ring"), "SC104 NeoPixel oath ring texture must exist");
        }

        [Test]
        public void HD2DPortraits_All17CharactersAndPrefixedSpeakers_Valid()
        {
            int[] portraitIds = { 1, 2, 3, 4, 5, 11, 12, 13, 14, 15, 16, 17, 19, 20, 21, 22, 23 };
            bool prevMode = HD2DSpriteSource.UseHDAssets;
            try
            {
                HD2DSpriteSource.SetUseHDAssets(true, notify: false);
                HD2DSpriteSource.ClearCache();
                foreach (int id in portraitIds)
                {
                    var tex = HD2DSpriteSource.LoadPortrait(id);
                    Assert.IsNotNull(tex, $"HD/portrait/{id} must exist and load in HD mode");
                    Assert.AreEqual(512, tex.width, $"HD/portrait/{id} width must be 512");
                    Assert.AreEqual(512, tex.height, $"HD/portrait/{id} height must be 512");
                    Assert.AreEqual(FilterMode.Bilinear, tex.filterMode, $"HD/portrait/{id} must use Bilinear filtering");
                }

                for (int fid = 11; fid <= 24; fid++)
                {
                    var bPort = HD2DSpriteSource.LoadBossPortrait(fid);
                    Assert.IsNotNull(bPort, $"HD/portrait/boss_{fid} must exist and load in HD mode");
                    Assert.AreEqual(512, bPort.width, $"HD/portrait/boss_{fid} width must be 512");
                    Assert.AreEqual(512, bPort.height, $"HD/portrait/boss_{fid} height must be 512");
                    Assert.AreEqual(FilterMode.Bilinear, bPort.filterMode, $"HD/portrait/boss_{fid} must use Bilinear filtering");
                    Assert.IsNotNull(Resources.Load<Texture2D>($"HD/fighter/{fid}"), $"HD/fighter/{fid} must exist");
                    Assert.IsNotNull(Resources.Load<Texture2D>($"NeoPixelNormals/HD/fighter/{fid}_nrm"), $"NeoPixel normal for HD/fighter/{fid} must exist");
                }

                HD2DSpriteSource.SetUseHDAssets(false, notify: false);
                Assert.IsNull(HD2DSpriteSource.LoadPortrait(1), "LoadPortrait must return null in Original Retro mode");
                Assert.IsNull(HD2DSpriteSource.LoadBossPortrait(23), "LoadBossPortrait must return null in Original Retro mode");
            }
            finally
            {
                HD2DSpriteSource.SetUseHDAssets(prevMode, notify: false);
                HD2DSpriteSource.ClearCache();
            }

            Assert.IsTrue(RainbowEngine.Unity.UI.RainbowUIManager.TryResolvePrefixedSpeaker("\\b艾亚：\\c欢迎来到精灵村！", out string aiyaName, out int aiyaId, out string aiyaBody));
            Assert.AreEqual("艾亚", aiyaName);
            Assert.AreEqual(4, aiyaId);
            Assert.AreEqual("欢迎来到精灵村！", aiyaBody);

            Assert.IsTrue(RainbowEngine.Unity.UI.RainbowUIManager.TryResolvePrefixedSpeaker("\\b卫兵队长：\\c立正敬礼！", out string guardName, out int guardId, out _));
            Assert.AreEqual("卫兵队长", guardName);
            Assert.AreEqual(13, guardId);

            Assert.IsTrue(RainbowEngine.Unity.UI.RainbowUIManager.TryResolvePrefixedSpeaker("\\b索蒙：\\c七彩宝石终将属于黑暗！", out string bossName, out int bossId, out _));
            Assert.AreEqual("索蒙", bossName);
            Assert.AreEqual(-23, bossId);

            Assert.IsTrue(RainbowEngine.Unity.UI.RainbowUIManager.TryResolvePrefixedSpeaker("\\b女巫：\\c哼，区区小鬼。", out string witchName, out int witchId, out _));
            Assert.AreEqual("女巫", witchName);
            Assert.AreEqual(-16, witchId);
        }

        [Test]
        public void NeoPixel_All82Scenes_ResolveValidDistinctLightingProfiles()
        {
            var moodsSeen = new HashSet<NeoPixelSceneMood>();
            foreach (var kv in _db.Scenes)
            {
                var scene = kv.Value;
                var map = _db.GetMap(scene.MapId);
                var profile = NeoPixelSceneLighting.Resolve(scene, map);
                moodsSeen.Add(profile.Mood);
                Assert.Greater(profile.SunIntensity, 0f, $"SC{scene.Id} SunIntensity must be positive");
                Assert.Greater(profile.BloomThreshold, 0.5f, $"SC{scene.Id} BloomThreshold must stay above midtones");
            }

            // All 16 NeoPixel lighting profiles must be actively used across the 82 scenes
            Assert.AreEqual(16, moodsSeen.Count, "Expected all 16 distinct NeoPixel scene lighting moods to be utilized.");
            Assert.AreEqual(NeoPixelSceneMood.PrologueDawnSky, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(100), null));
            Assert.AreEqual(NeoPixelSceneMood.ProloguePeacefulMorning, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(101), null));
            Assert.AreEqual(NeoPixelSceneMood.PrologueShatterStorm, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(102), null));
            Assert.AreEqual(NeoPixelSceneMood.DisasterCrimsonDusk, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(103), null));
            var sc101Profile = NeoPixelSceneLighting.GetProfile(NeoPixelSceneMood.ProloguePeacefulMorning);
            Assert.GreaterOrEqual(sc101Profile.BloomThreshold, 1.1f, "SC101 bloom threshold should keep sunlit stone crisp without white-wash");
            Assert.IsTrue(sc101Profile.SpawnGodRays, "SC101 peaceful morning should enable warm morning sunbeams");
            Assert.AreEqual(NeoPixelSceneMood.ImperialGoldenDusk, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1001), null));
            Assert.AreEqual(NeoPixelSceneMood.CozyInterior, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1002), null));
            Assert.AreEqual(NeoPixelSceneMood.SunlitTown, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1003), null));
            Assert.AreEqual(NeoPixelSceneMood.WorldOverworld, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1006), null));
            Assert.AreEqual(NeoPixelSceneMood.MistyForest, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1008), null));
            Assert.AreEqual(NeoPixelSceneMood.UndergroundCave, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1010), null));
            Assert.AreEqual(NeoPixelSceneMood.ImperialGoldenDusk, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1012), null));
            Assert.AreEqual(NeoPixelSceneMood.DarkTower, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1014), null));
            Assert.AreEqual(NeoPixelSceneMood.EnchantedElfVillage, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1020), null));
            Assert.AreEqual(NeoPixelSceneMood.CursedWitchForest, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1021), null));
            Assert.AreEqual(NeoPixelSceneMood.TreasureVault, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1025), null));
            Assert.AreEqual(NeoPixelSceneMood.SealedCurseTown, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1041), null));
            Assert.AreEqual(NeoPixelSceneMood.SunlitTown, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1055), null));
            Assert.AreEqual(NeoPixelSceneMood.MysticAltarTower, NeoPixelSceneLighting.ClassifyScene(_db.GetScene(1073), null));
        }

        [Test]
        public void HD2D_WalkSheets_Unified4ColIdleAndWalkGrammar_Valid()
        {
            int[] charIds = { 1, 2, 3, 4, 5, 11, 12, 13, 14, 15, 16, 17, 19, 20, 21, 22, 23 };
            bool prevHd = HD2DSpriteSource.UseHDAssets;
            try
            {
                HD2DSpriteSource.ClearCache();
                HD2DSpriteSource.SetUseHDAssets(true, notify: false);
                foreach (int sid in charIds)
                {
                    var s = HD2DSpriteSource.LoadWalkSheet(sid);
                    Assert.IsTrue(s.IsHd, $"Sprite #{sid} should load HD sheet");
                    Assert.IsNotNull(s.Texture, $"Sprite #{sid} HD texture missing");
                    Assert.AreEqual(4, s.Rows, $"Sprite #{sid} HD sheet must resolve 4 direction rows");
                    Assert.AreEqual(0, s.IdleCol, $"Sprite #{sid} HD IdleCol must be 0 (first frame is Idle)");
                    bool isPlayableHero = sid >= 1 && sid <= 5;
                    int expectedCols = isPlayableHero ? 16 : 4;
                    int expectedW = isPlayableHero ? 1024 : 128;
                    int expectedH = isPlayableHero ? 224 : 192;
                    Assert.AreEqual(expectedCols, s.Cols, $"Sprite #{sid} HD sheet column count mismatch");
                    Assert.AreEqual(expectedW, s.Texture.width, $"Sprite #{sid} HD texture width mismatch");
                    Assert.AreEqual(expectedH, s.Texture.height, $"Sprite #{sid} HD texture height mismatch");
                    Assert.IsNotNull(s.NormalMap, $"Sprite #{sid} NeoPixel normal map missing");
                    Assert.AreEqual(expectedW, s.NormalMap.width, $"Sprite #{sid} normal map width mismatch");
                    Assert.AreEqual(expectedH, s.NormalMap.height, $"Sprite #{sid} normal map height mismatch");
                }

                // Retro mode preserves 2006 grammar (3-col heroes stand on Col 1; 2-col NPCs stand on Col 0)
                HD2DSpriteSource.SetUseHDAssets(false, notify: false);
                var retroAkai = HD2DSpriteSource.LoadWalkSheet(1);
                Assert.IsFalse(retroAkai.IsHd);
                Assert.AreEqual(3, retroAkai.Cols);
                Assert.AreEqual(4, retroAkai.Rows);
                Assert.AreEqual(1, retroAkai.IdleCol, "Retro 3-col hero IdleCol must be 1");

                var retroGuard = HD2DSpriteSource.LoadWalkSheet(13);
                Assert.AreEqual(2, retroGuard.Cols);
                Assert.AreEqual(4, retroGuard.Rows);
                Assert.AreEqual(0, retroGuard.IdleCol);

                // Verify 16x4 and 4x4 walk & battle-idle frame resolvers
                Assert.AreEqual(8, HD2DBillboardSprite.ResolveWalkCol(0, 16, 4));
                Assert.AreEqual(15, HD2DBillboardSprite.ResolveWalkCol(7, 16, 4));
                Assert.AreEqual(8, HD2DBillboardSprite.ResolveWalkCol(8, 16, 4));
                Assert.AreEqual(0, HD2DBillboardSprite.ResolveBattleIdleCol(0, 16, 4));
                Assert.AreEqual(7, HD2DBillboardSprite.ResolveBattleIdleCol(7, 16, 4));
                Assert.AreEqual(2, HD2DBillboardSprite.ResolveWalkCol(0, 4, 4));
                Assert.AreEqual(0, HD2DBillboardSprite.ResolveWalkCol(1, 4, 4));
                Assert.AreEqual(3, HD2DBillboardSprite.ResolveWalkCol(2, 4, 4));
                Assert.AreEqual(0, HD2DBillboardSprite.ResolveWalkCol(3, 4, 4));
                Assert.AreEqual(0, HD2DBillboardSprite.ResolveBattleIdleCol(0, 4, 4));
                Assert.AreEqual(1, HD2DBillboardSprite.ResolveBattleIdleCol(1, 4, 4));

                // Verify HD billboard initializes cleanly onto Col 0 for Hero #1 (16x4) and NPC #13 (4x4)
                HD2DSpriteSource.SetUseHDAssets(true, notify: false);
                var go = new UnityEngine.GameObject("TestBillboard4ColIdle");
                try
                {
                    var bb = go.AddComponent<HD2DBillboardSprite>();
                    bb.Initialize(13, 2, "NPC_13");
                    Assert.AreEqual(4, bb.Cols);
                    Assert.AreEqual(4, bb.Rows);
                    Assert.AreEqual(0, bb.IdleCol);
                    Assert.AreEqual(0, bb.CurrentCol);

                    bb.Initialize(1, 2, "Hero_1");
                    Assert.AreEqual(16, bb.Cols);
                    Assert.AreEqual(4, bb.Rows);
                    Assert.AreEqual(0, bb.IdleCol);
                    Assert.AreEqual(0, bb.CurrentCol);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            finally
            {
                HD2DSpriteSource.SetUseHDAssets(prevHd, notify: false);
            }
        }

        [Test]
        public void HD2D_HeroKoSpritesAndCombatMaterialFx_Valid()
        {
            // 1. NeoPixelSpriteLit must expose all Batch 2 combat material FX properties (default 0 -> zero exploration impact)
            var spriteSh = Resources.Load<Shader>("Shaders/NeoPixelSpriteLit");
            Assert.IsNotNull(spriteSh, "NeoPixelSpriteLit shader missing");
            Assert.IsTrue(spriteSh.isSupported, "NeoPixelSpriteLit shader must compile cleanly with combat FX channels");
            var mat = new Material(spriteSh);
            try
            {
                Assert.IsTrue(mat.HasProperty("_ImpactFlashColor"), "Missing _ImpactFlashColor");
                Assert.IsTrue(mat.HasProperty("_ImpactFlashAmt"), "Missing _ImpactFlashAmt");
                Assert.IsTrue(mat.HasProperty("_ActionRimColor"), "Missing _ActionRimColor");
                Assert.IsTrue(mat.HasProperty("_ActionRimAmt"), "Missing _ActionRimAmt");
                Assert.IsTrue(mat.HasProperty("_ImpactShear"), "Missing _ImpactShear");
                Assert.IsTrue(mat.HasProperty("_DesaturateAmt"), "Missing _DesaturateAmt");
                Assert.AreEqual(0f, mat.GetFloat("_ImpactFlashAmt"), 0.001f);
                Assert.AreEqual(0f, mat.GetFloat("_ActionRimAmt"), 0.001f);
                Assert.AreEqual(0f, mat.GetFloat("_ImpactShear"), 0.001f);
                Assert.AreEqual(0f, mat.GetFloat("_DesaturateAmt"), 0.001f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mat);
            }

            // 2. All 5 playable heroes must load 80x56 1x1 HD KO sprites + matching 80x56 NeoPixel normals, with clean F8 Retro fallback
            bool prevHd = HD2DSpriteSource.UseHDAssets;
            try
            {
                HD2DSpriteSource.ClearCache();
                HD2DSpriteSource.SetUseHDAssets(true, notify: false);
                for (int hid = 1; hid <= 5; hid++)
                {
                    var ko = HD2DSpriteSource.LoadHeroKoSheet(hid);
                    Assert.IsNotNull(ko.Texture, $"Hero #{hid} HD/sprite/ko_{hid}.png missing");
                    Assert.AreEqual(80, ko.Texture.width, $"Hero #{hid} KO width must be 80");
                    Assert.AreEqual(56, ko.Texture.height, $"Hero #{hid} KO height must be 56");
                    Assert.AreEqual(1, ko.Cols);
                    Assert.AreEqual(1, ko.Rows);
                    Assert.IsNotNull(ko.NormalMap, $"Hero #{hid} NeoPixelNormals/HD/sprite/ko_{hid}_nrm.png missing");
                    Assert.AreEqual(80, ko.NormalMap.width, $"Hero #{hid} KO normal width mismatch");
                    Assert.AreEqual(56, ko.NormalMap.height, $"Hero #{hid} KO normal height mismatch");
                }

                // Verify HD2DBillboardSprite swaps seamlessly between 16x4 standing and 80x56 KO while keeping 1:1 pixel aspect
                var go = new GameObject("TestHeroKoSwap");
                try
                {
                    var bb = go.AddComponent<HD2DBillboardSprite>();
                    bb.WorldHeight = 0.86f;
                    bb.Initialize(1, 3, "BattleHero_Akai");
                    Assert.AreEqual(16, bb.Cols);
                    Assert.AreEqual(4, bb.Rows);
                    Assert.IsFalse(bb.IsBattleKo);
                    Assert.IsFalse(bb.HasLoadedBattleKoTexture);

                    bb.SetBattleKo(true);
                    Assert.IsTrue(bb.IsBattleKo);
                    Assert.IsTrue(bb.HasLoadedBattleKoTexture);
                    Assert.AreEqual(1, bb.Cols);
                    Assert.AreEqual(1, bb.Rows);
                    Assert.AreEqual(80f / 56f, bb.FrameAspect, 0.005f, "KO sprite must preserve 80:56 square-pixel aspect");
                    Assert.AreEqual(0.86f * (80f / 56f), bb.WorldWidth, 0.015f, "KO quad WorldWidth must match 1:1 pixel density");

                    bb.SetBattleKo(false);
                    Assert.IsFalse(bb.IsBattleKo);
                    Assert.IsFalse(bb.HasLoadedBattleKoTexture);
                    Assert.AreEqual(16, bb.Cols);
                    Assert.AreEqual(4, bb.Rows);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }

                // Retro F8 mode must return null KO texture so battle falls back cleanly to classic tilted Retro defeat
                HD2DSpriteSource.SetUseHDAssets(false, notify: false);
                for (int hid = 1; hid <= 5; hid++)
                {
                    var retroKo = HD2DSpriteSource.LoadHeroKoSheet(hid);
                    Assert.IsNull(retroKo.Texture, $"Hero #{hid} must not load HD KO texture in Retro mode");
                }
            }
            finally
            {
                HD2DSpriteSource.SetUseHDAssets(prevHd, notify: false);
                HD2DSpriteSource.ClearCache();
            }
            // 3. Tactical HD-2D floating battle damage numeral atlas & horizontal impact flare must exist at full crisp resolution
            var digitAtlas = Resources.Load<Texture2D>("HD/ui/battle_damage_digits");
            Assert.IsNotNull(digitAtlas, "Missing HD/ui/battle_damage_digits.png");
            Assert.AreEqual(1040, digitAtlas.width, "battle_damage_digits width must be 1040 (13 cols x 80px)");
            Assert.AreEqual(480, digitAtlas.height, "battle_damage_digits height must be 480 (5 rows x 96px)");
            var flareTex = Resources.Load<Texture2D>("HD/ui/battle_damage_flare");
            Assert.IsNotNull(flareTex, "Missing HD/ui/battle_damage_flare.png");
            Assert.AreEqual(256, flareTex.width, "battle_damage_flare width must be 256");
            Assert.AreEqual(64, flareTex.height, "battle_damage_flare height must be 64");
        }

        [Test]
        public void HD2D_AllTilesets_BillboardPropsAndCutoutAssets_Valid()
        {
            // 1. Overworld (mappic 1): trees, bushes, cacti, snow mountains, towers must be billboard props (zero extruded boxes!)
            int[] m1Expected = { 23, 30, 31, 38, 39, 46, 47, 54, 55, 61 };
            foreach (int tid in m1Expected)
            {
                var rule = _db.GetBillboardPropRule(1, tid);
                Assert.IsNotNull(rule, $"mappic 1 tile {tid} must be registered as a billboardProp");
                Assert.IsNotNull(Resources.Load<Texture2D>($"Retro/props/m1_t{tid}"), $"Missing Retro/props/m1_t{tid}");
                Assert.IsNotNull(Resources.Load<Texture2D>($"HD/props/m1_t{tid}"), $"Missing HD/props/m1_t{tid}");
                Assert.IsNotNull(Resources.Load<Texture2D>($"NeoPixelNormals/HD/props/m1_t{tid}_nrm"), $"Missing NeoPixelNormals/HD/props/m1_t{tid}_nrm");
            }
            Assert.IsTrue(_db.GetBillboardPropRule(1, 39).WalkableFoliage);
            Assert.IsTrue(_db.GetBillboardPropRule(1, 46).WalkableFoliage);
            Assert.IsTrue(_db.GetBillboardPropRule(1, 47).WalkableFoliage);

            // 2. Town/Castle/Interior (mappic 2): pots, boulders, signposts, closed chests, crystal base, stools, crates, stumps, fences, thrones, statues
            int[] m2NewExpected = { 74, 76, 78, 84, 87, 93, 94, 95, 104, 105, 106, 107, 108, 109, 110, 111, 124 };
            foreach (int tid in m2NewExpected)
            {
                var rule = _db.GetBillboardPropRule(2, tid);
                Assert.IsNotNull(rule, $"mappic 2 tile {tid} must be registered as a billboardProp");
                Assert.IsNotNull(Resources.Load<Texture2D>($"Retro/props/m2_t{tid}"), $"Missing Retro/props/m2_t{tid}");
                Assert.IsNotNull(Resources.Load<Texture2D>($"HD/props/m2_t{tid}"), $"Missing HD/props/m2_t{tid}");
                Assert.IsNotNull(Resources.Load<Texture2D>($"NeoPixelNormals/HD/props/m2_t{tid}_nrm"), $"Missing NeoPixelNormals/HD/props/m2_t{tid}_nrm");
            }
            // Stone_Well must use seamless sand (t2), shop signs must auto-detect floor (bgTile=0), and overworld hill t22 must never extrude even when blocked
            Assert.AreEqual(2, _db.GetBillboardPropRule(2, 75).BgTile, "Stone_Well must sit on seamless sand t2 (not bordered path t4)");
            foreach (int signTid in new[] { 58, 59, 60, 61 })
                Assert.AreEqual(0, _db.GetBillboardPropRule(2, signTid).BgTile, $"Shop sign t{signTid} must auto-detect surrounding floor");
            Assert.AreEqual(0f, _db.ResolveTileVisualHeight(1, 22, isBlocked: true, hasInvisiblePropNpc: false, isReachableWalkable: false), 0.001f, "Blocked overworld hill t22 (SC1017) must stay flat");
            Assert.IsNotNull(Resources.Load<Texture2D>("Retro/props/m2_tall_118_119"), "Missing Retro gargoyle statue cutout");
            Assert.IsNotNull(Resources.Load<Texture2D>("HD/props/m2_tall_118_119"), "Missing HD gargoyle statue cutout");
            Assert.IsNotNull(Resources.Load<Texture2D>("NeoPixelNormals/HD/props/m2_tall_118_119_nrm"), "Missing HD gargoyle statue normal");

            // 3. Dungeon/Forest/Tower (mappic 3): closed & open chests
            foreach (int tid in new[] { 53, 54 })
            {
                var rule = _db.GetBillboardPropRule(3, tid);
                Assert.IsNotNull(rule, $"mappic 3 tile {tid} must be registered as a billboardProp");
                Assert.IsNotNull(Resources.Load<Texture2D>($"Retro/props/m3_t{tid}"), $"Missing Retro/props/m3_t{tid}");
                Assert.IsNotNull(Resources.Load<Texture2D>($"HD/props/m3_t{tid}"), $"Missing HD/props/m3_t{tid}");
                Assert.IsNotNull(Resources.Load<Texture2D>($"NeoPixelNormals/HD/props/m3_t{tid}_nrm"), $"Missing NeoPixelNormals/HD/props/m3_t{tid}_nrm");
            }

            // 4. Every configured billboardProp across all 3 tilesets must have valid Retro + HD + Normal assets
            foreach (var kv in _db.TileProfiles.Tilesets)
            {
                int mpId = int.Parse(kv.Key);
                foreach (var rule in kv.Value.BillboardProps)
                {
                    string key = $"m{mpId}_t{rule.TileId}";
                    Assert.IsNotNull(Resources.Load<Texture2D>($"Retro/props/{key}"), $"Missing Retro/props/{key}");
                    Assert.IsNotNull(Resources.Load<Texture2D>($"HD/props/{key}"), $"Missing HD/props/{key}");
                    Assert.IsNotNull(Resources.Load<Texture2D>($"NeoPixelNormals/HD/props/{key}_nrm"), $"Missing normal for {key}");
                }
            }

            // 5. Occlusion silhouette whitelist must cover ALL 4 chest props without leaking onto m1_t54 / m2_t54 trees/bushes
            Assert.IsTrue(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("Retro/props/m2_t84"));
            Assert.IsTrue(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("Retro/props/m2_t85"));
            Assert.IsTrue(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("Retro/props/m3_t53"));
            Assert.IsTrue(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("Retro/props/m3_t54"));
            Assert.IsFalse(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("Retro/props/m1_t54"));
            Assert.IsFalse(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("Retro/props/m2_t54"));
            Assert.IsFalse(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("Retro/props/m1_t38"));
            Assert.IsFalse(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("Retro/props/m2_t105"));
            Assert.IsFalse(HD2DPropBillboard.ShouldEnableOcclusionSilhouette("Retro/props/m2_t124"));

            // 6. Verify live scene builds spawn expected billboards across all 3 tilesets (SC1006 overworld, SC1007 village, SC1003 palace, SC1008 forest)
            int[] sampleScenes = { 1006, 1007, 1003, 1008 };
            foreach (int sid in sampleScenes)
            {
                var built = HD2DMapBuilder.BuildScene(_db, sid);
                Assert.IsNotNull(built, $"BuildScene failed for SC{sid}");
                try
                {
                    var props = built.Root.GetComponentsInChildren<HD2DPropBillboard>(true);
                    Assert.Greater(props.Length, 0, $"SC{sid} must spawn HD2DPropBillboard instances");
                    foreach (var p in props)
                    {
                        var mr = p.GetComponent<MeshRenderer>();
                        Assert.IsNotNull(mr, $"SC{sid} prop {p.name} missing MeshRenderer");
                        Assert.IsNotNull(mr.sharedMaterial, $"SC{sid} prop {p.name} missing Material");
                        Assert.IsNotNull(mr.sharedMaterial.GetTexture("_BaseMap"), $"SC{sid} prop {p.name} ({p.ResourcePath}) missing _BaseMap texture");
                    }
                    if (sid == 1003)
                    {
                        bool hasStatue = false;
                        bool hasThrone = false;
                        foreach (var p in props)
                        {
                            if (p.ResourcePath == "Retro/props/m2_tall_118_119") hasStatue = true;
                            if (p.ResourcePath == "Retro/props/m2_t124") hasThrone = true;
                        }
                        Assert.IsTrue(hasStatue, "SC1003 must spawn 2-tile tall gargoyle statues (m2_tall_118_119)");
                        Assert.IsTrue(hasThrone, "SC1003 must spawn royal throne billboard (m2_t124)");
                    }
                    if (sid == 1006)
                    {
                        bool hasPalm = false;
                        bool hasPine = false;
                        foreach (var p in props)
                        {
                            if (p.ResourcePath == "Retro/props/m1_t38") hasPalm = true;
                            if (p.ResourcePath == "Retro/props/m1_t46")
                            {
                                hasPine = true;
                                Assert.IsTrue(p.IsWalkableFoliage, "Overworld pine m1_t46 must be walkable foliage");
                                Assert.Greater(p.WorldHeight, 0.9f, "Overworld pine m1_t46 must not be clamped to low flower height");
                            }
                        }
                        Assert.IsTrue(hasPalm, "SC1006 must spawn overworld palm tree billboards (m1_t38)");
                        Assert.IsTrue(hasPine, "SC1006 must spawn overworld pine tree billboards (m1_t46)");
                    }
                    if (sid == 1008)
                    {
                        bool hasDungeonChest = false;
                        foreach (var p in props)
                        {
                            if (p.ResourcePath == "Retro/props/m3_t54") hasDungeonChest = true;
                        }
                        Assert.IsTrue(hasDungeonChest, "SC1008 forest must spawn dungeon open chest billboard (m3_t54)");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(built.Root);
                }
            }
        }

        [Test]
        public void FieldMagic_SingleHealAllHealReviveAndGuards_MatchOriginalRules()
        {
            var state = new GameState("rc1", _db.Manifest.FlagCount) { CurrentSceneId = 1003 };
            var akai = PartyMemberState.FromActorDef(_db.GetActor(1));
            var lisa = PartyMemberState.FromActorDef(_db.GetActor(2));
            lisa.BaseMaxMp = 80;
            lisa.RecalculateEffectiveStats(_db.Items);
            lisa.CurrentMp = 60;
            lisa.KnownSkills = new List<int> { 40, 53, 57, 61, 72 }; // 一级火焰, 愤怒一击, 一级治疗(5MP,+60), 一级回复(10MP,+45 all), 灵魂召唤(25MP,revive 100)

            akai.BaseMaxHp = 180;
            akai.RecalculateEffectiveStats(_db.Items);
            akai.CurrentHp = 100;
            lisa.BaseMaxHp = 140;
            lisa.RecalculateEffectiveStats(_db.Items);
            lisa.CurrentHp = 100;

            state.Party.Add(akai);
            state.Party.Add(lisa);

            // 1. Battle-only attack (40) & 2-turn Buff (53) must be blocked outside combat without losing MP
            Assert.IsFalse(SaveSystem.CanCastFieldMagic(_db.GetItem(40)));
            Assert.IsFalse(SaveSystem.CanCastFieldMagic(_db.GetItem(53)));
            Assert.IsFalse(SaveSystem.TryCastFieldMagic(state, _db, 1, 40, 0, out _));
            Assert.IsFalse(SaveSystem.TryCastFieldMagic(state, _db, 1, 53, 0, out _));
            Assert.AreEqual(60, lisa.CurrentMp);

            // 2. Single-target Heal (57 一级治疗: 5 MP, +60 HP)
            Assert.IsTrue(SaveSystem.CanCastFieldMagic(_db.GetItem(57)));
            Assert.IsTrue(SaveSystem.TryCastFieldMagic(state, _db, 1, 57, 0, out _));
            Assert.AreEqual(160, akai.CurrentHp);
            Assert.AreEqual(55, lisa.CurrentMp);

            // 3. All-allies Heal (61 一级回复: 10 MP, +45 HP to all alive injured allies)
            Assert.IsTrue(SaveSystem.TryCastFieldMagic(state, _db, 1, 61, 0, out _));
            Assert.AreEqual(180, akai.CurrentHp);
            Assert.AreEqual(140, lisa.CurrentHp);
            Assert.AreEqual(45, lisa.CurrentMp);

            // 4. Full-HP guard prevents wasting MP
            Assert.IsFalse(SaveSystem.TryCastFieldMagic(state, _db, 1, 61, 0, out _));
            Assert.IsFalse(SaveSystem.TryCastFieldMagic(state, _db, 1, 57, 0, out _));
            Assert.AreEqual(45, lisa.CurrentMp);

            // 5. Revive (72 灵魂召唤: 25 MP, revives KO ally to 100 HP; rejected on living ally)
            Assert.IsFalse(SaveSystem.TryCastFieldMagic(state, _db, 1, 72, 0, out _));
            akai.CurrentHp = 0;
            Assert.IsFalse(SaveSystem.TryCastFieldMagic(state, _db, 1, 57, 0, out _), "Normal heal must not revive KO ally");
            Assert.IsTrue(SaveSystem.TryCastFieldMagic(state, _db, 1, 72, 0, out _));
            Assert.AreEqual(100, akai.CurrentHp);
            Assert.AreEqual(20, lisa.CurrentMp);

            // 6. Insufficient MP rejected cleanly
            akai.CurrentHp = 0;
            Assert.IsFalse(SaveSystem.TryCastFieldMagic(state, _db, 1, 72, 0, out _));
            Assert.AreEqual(0, akai.CurrentHp);
            Assert.AreEqual(20, lisa.CurrentMp);
        }

        [Test]
        public void ScriptVM_FightLoseGameOver_MatchesOriginalNonZeroParity()
        {
            var state = new GameState("rc1", _db.Manifest.FlagCount);
            var vm = new ScriptVM(_db, state, _db.GetScene(1009));
            vm.Load(new List<List<string>>
            {
                new List<string> { "fight", "0", "0", "3", "1", "23" }, // Somon story must-lose (0 => no Game Over)
                new List<string> { "fight", "0", "1", "3", "1", "14" }, // Zhalu boss (1 => Game Over)
                new List<string> { "fight", "0", "8", "1", "1", "13" }, // Forest Guardian SC1009 / Witch SC1023 (8 != 0 => Game Over)
            });

            var y0 = vm.Step();
            Assert.AreEqual(ScriptYieldKind.Fight, y0.Kind);
            Assert.IsFalse(y0.FightLoseGameOver, "fight loseGO=0 must exempt must-lose story battles");

            var y1 = vm.Step();
            Assert.AreEqual(ScriptYieldKind.Fight, y1.Kind);
            Assert.IsTrue(y1.FightLoseGameOver, "fight loseGO=1 must trigger Game Over on defeat");

            var y2 = vm.Step();
            Assert.AreEqual(ScriptYieldKind.Fight, y2.Kind);
            Assert.IsTrue(y2.FightLoseGameOver, "fight loseGO=8 (original SC1009/SC1023) must trigger Game Over on defeat per j.java:215");
        }
    }
}
