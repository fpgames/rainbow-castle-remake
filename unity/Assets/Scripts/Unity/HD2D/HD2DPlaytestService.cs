using System;
using System.Collections.Generic;
using System.Linq;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.Playtest;
using RainbowEngine.Core.Scripting;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Audio;
using RainbowEngine.Unity.UI;
using UnityEngine;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Pure-Runtime AI Playtest Service shared by both:
    /// - Standalone Playtest Player (.exe) lightweight HTTP bridge (HD2DPlaytestHttpServer)
    /// - Unity Editor Pipeline CLI adapter (RainbowPlaytestBridge)
    /// </summary>
    public static class HD2DPlaytestService
    {
        public static Dictionary<string, object> Observe(bool includeTargets = true)
        {
            if (!Application.isPlaying)
            {
                return new Dictionary<string, object>
                {
                    ["playing"] = false,
                    ["mode"] = "NotPlaying",
                    ["agentStatus"] = "idle",
                    ["error"] = "Unity Editor is not in PlayMode. Run `unity command editor.playmode start` first."
                };
            }

            var bootstrap = FindBootstrap();
            if (bootstrap == null || bootstrap.CurrentDatabase == null || bootstrap.CurrentState == null)
            {
                return new Dictionary<string, object>
                {
                    ["playing"] = true,
                    ["mode"] = "Booting",
                    ["agentStatus"] = "busy",
                    ["error"] = "HD2DVerticalSliceBootstrap not initialized yet."
                };
            }

            var db = bootstrap.CurrentDatabase;
            var state = bootstrap.CurrentState;
            var scene = bootstrap.CurrentScene;
            var map = bootstrap.CurrentMap;
            var ui = bootstrap.CurrentUi;
            var pc = bootstrap.PlayerController;
            var bp = bootstrap.BattlePresenter;
            var agent = bootstrap.PlaytestAgent;

            string mode = ResolveMode(bootstrap);
            string agentStatus = ResolveAgentStatus(bootstrap, mode);

            var payload = new Dictionary<string, object>
            {
                ["playing"] = true,
                ["mode"] = mode,
                ["agentStatus"] = agentStatus,
                ["lastAction"] = agent != null ? BuildActionStatus(agent.LastAction) : new Dictionary<string, object>(),
                ["scene"] = new Dictionary<string, object>
                {
                    ["id"] = bootstrap.SceneId,
                    ["name"] = scene?.Name ?? $"SC{bootstrap.SceneId}",
                    ["mapWidth"] = map?.Width ?? 0,
                    ["mapHeight"] = map?.Height ?? 0,
                    ["canSave"] = scene?.CanSave ?? false,
                    ["hasEncounters"] = scene?.EncounterTable?.Entries != null && scene.EncounterTable.Entries.Count > 0,
                },
                ["player"] = new Dictionary<string, object>
                {
                    ["x"] = pc != null ? pc.CurrentTile.x : state.PlayerX,
                    ["y"] = pc != null ? pc.CurrentTile.y : state.PlayerY,
                    ["dir"] = pc != null ? pc.FacingDir : state.PlayerDir,
                    ["gold"] = state.Gold,
                    ["nearestNpcId"] = pc?.NearestInteractableNpc?.Id ?? -1,
                    ["nearestNpcName"] = pc?.NearestInteractableNpc?.Name ?? "",
                },
                ["quest"] = BuildQuestInfo(state, db),
                ["party"] = BuildPartySummary(state, db),
                ["inventory"] = BuildInventorySummary(state, db),
                ["gemsOwned"] = BuildOwnedGems(state, db),
                ["recentDialogues"] = BuildRecentDialogues(agent, 6),
                ["console"] = new Dictionary<string, object>
                {
                    ["errorCount"] = agent?.ConsoleErrorCount ?? 0,
                    ["warningCount"] = agent?.ConsoleWarningCount ?? 0,
                    ["recentErrors"] = agent != null ? agent.RecentConsoleErrors.ToArray() : Array.Empty<string>(),
                },
                ["audio"] = BuildAudioSummary(),
            };

            if (mode == "Title")
            {
                var slots = SaveSystem.ListSlots(bootstrap.SaveRootDir);
                payload["title"] = new Dictionary<string, object>
                {
                    ["availableSaveSlots"] = slots.Where(s => s.Exists).Select(s => new Dictionary<string, object>
                    {
                        ["slot"] = s.SlotIndex,
                        ["sceneName"] = s.SceneName,
                        ["chapter"] = s.ChapterTitle,
                        ["leaderLevel"] = s.LeadLevel,
                        ["gold"] = s.Gold
                    }).ToArray()
                };
            }
            else if (mode == "Dialogue" || mode == "Choice" || mode == "BlackNarration")
            {
                var y = bootstrap.CurrentYield;
                var choices = new List<Dictionary<string, object>>();
                if (y?.ChoiceOptions != null)
                {
                    for (int i = 0; i < y.ChoiceOptions.Length; i++)
                    {
                        choices.Add(new Dictionary<string, object>
                        {
                            ["index"] = i,
                            ["label"] = y.ChoiceOptions[i] ?? ""
                        });
                    }
                }
                string cleanNarration = ui?.BlackNarrationOverlay != null
                    ? ui.BlackNarrationOverlay.CleanedText
                    : RainbowBlackNarrationOverlay.CleanMarkup(y?.Text);
                payload["dialogue"] = new Dictionary<string, object>
                {
                    ["kind"] = y?.Kind.ToString() ?? mode,
                    ["speaker"] = mode == "BlackNarration" ? "旁白" : (ui?.CurrentDialogueSpeaker ?? ""),
                    ["text"] = mode == "BlackNarration"
                        ? cleanNarration
                        : (!string.IsNullOrEmpty(ui?.CurrentDialogueText) ? ui.CurrentDialogueText : RainbowBlackNarrationOverlay.CleanMarkup(y?.Text)),
                    ["typewriterDone"] = mode == "BlackNarration" ? true : (ui?.IsDialogueTypewriterDone ?? true),
                    ["choices"] = choices,
                    ["canSkipOpening"] = mode == "BlackNarration" && bootstrap.SceneId >= 100 && bootstrap.SceneId <= 104,
                };
            }
            else if (mode == "Shop" && ui?.ShopOverlay != null)
            {
                payload["shop"] = BuildShopSummary(db, state, ui.ShopOverlay.CurrentMode, ui.ShopOverlay.CurrentGoods);
            }
            else if ((mode == "Battle" || mode == "BattleOutcome") && bp != null && bp.ActiveSession != null)
            {
                payload["battle"] = BuildBattleSummary(db, state, bp);
            }
            else if (mode == "Explore" && includeTargets && pc != null && map != null && scene != null)
            {
                payload["exploreTargets"] = BuildExploreTargets(db, state, scene, map, pc.CurrentTile);
            }


            return payload;
        }

        public static (bool Success, Dictionary<string, object> Payload) Act(
            string action,
            int id = -1,
            int x = -1,
            int y = -1,
            int index = -1,
            int slot = 1,
            int target = -1,
            bool sprint = true)
        {
            if (!Application.isPlaying)
            {
                return (false, new Dictionary<string, object> { ["ok"] = false, ["code"] = "not_playing", ["message"] = "Editor is not in PlayMode" });
            }

            var bootstrap = FindBootstrap();
            if (bootstrap == null || bootstrap.CurrentDatabase == null || bootstrap.CurrentState == null)
            {
                return (false, new Dictionary<string, object> { ["ok"] = false, ["code"] = "not_ready", ["message"] = "Bootstrap not initialized" });
            }

            var ui = bootstrap.CurrentUi;
            var pc = bootstrap.PlayerController;
            var bp = bootstrap.BattlePresenter;
            var agent = bootstrap.PlaytestAgent;
            var db = bootstrap.CurrentDatabase;
            var state = bootstrap.CurrentState;

            string act = (action ?? "").Trim().ToLowerInvariant();
            bool ok = false;
            string code = act;
            string msg = "";

            switch (act)
            {
                case "start_prologue":
                    bootstrap.StartNewGame(startPrologue: true);
                    ok = true; msg = "Started new game from Prologue (SC100)";
                    break;

                case "start_castle":
                    bootstrap.StartNewGame(startPrologue: false);
                    ok = true; msg = "Started quick castle game (SC1003)";
                    break;

                case "return_to_title":
                    agent?.CancelMovement("", "");
                    bootstrap.ReturnToTitleScreen();
                    ok = true; msg = "Returned to Title Screen";
                    break;

                case "warp_scene":
                    ok = bootstrap.WarpSceneForPlaytest(id, x, y);
                    msg = ok ? $"Warped to scene SC{id}" : $"Scene SC{id} not found";
                    break;

                case "test_bgm":
                {
                    var aud = HD2DAudioManager.Instance;
                    if (aud != null)
                    {
                        if (id == 1) aud.PlayBattleBgm(true);
                        else if (id == 2) aud.PlayBattleBgm(false, 1);
                        else if (id == 3) aud.PlayVictoryFanfare();
                        else if (id == 20) aud.PlayBattleBgm(false, 8);
                        else if (id == 21) aud.PlayBattleBgm(false, 2);
                        else if (id == 22) aud.PlayBattleBgm(false, 3);
                        else if (id == 23) aud.PlayBattleBgm(false, 6);
                        else if (id == 24) aud.PlayGameOverBgm(250);
                        else aud.PlayFieldBgm(id, 250);
                        ok = aud.CurrentBgmTrackId == id;
                        msg = $"Triggered Play_BGM_{id} (active={aud.CurrentBgmTrackId}, harkenReady={aud.IsHarkenReady})";
                    }
                    else
                    {
                        msg = "HD2DAudioManager unavailable";
                    }
                    break;
                }

                case "test_sfx":
                {
                    var aud = HD2DAudioManager.Instance;
                    var list = HD2DAudioManager.AllPreloadSfxActions;
                    int sfxIdx = index >= 0 ? index : id;
                    if (aud != null && sfxIdx >= 0 && sfxIdx < list.Count)
                    {
                        string actName = list[sfxIdx];
                        int before = aud.SfxPlayedCount;
                        aud.PlaySfx(actName);
                        ok = aud.SfxPlayedCount > before && aud.LastPlayedAction == actName;
                        msg = $"Triggered {actName} (playedCount={aud.SfxPlayedCount}, harkenReady={aud.IsHarkenReady})";
                    }
                    else
                    {
                        msg = $"Invalid test_sfx index={sfxIdx} (count={list.Count}) or HD2DAudioManager unavailable";
                    }
                    break;
                }

                case "preview_battle_arena":
                {
                    int bg = id > 0 ? id : 1;
                    bool isBoss = bg == 6;
                    int[] heroes = { 1, 2, 3 };
                    int[] enemies = bg == 1 ? new[] { 31, 32 }      // Meadow: Field monsters
                        : bg == 2 ? new[] { 36, 37 }                // Cavern: Subterranean monsters
                        : bg == 6 ? new[] { 27 }                    // Ancient Temple: Guardian Boss
                        : new[] { 14, 15 };                         // Castle/Tower: Tower Boss / Guard
                    bootstrap.LaunchCustomTestBattle(heroes, enemies, bg, minHeroLevel: 26, canRun: !isBoss);
                    ok = true; msg = $"Launched live battle arena preview for bgId={bg} (boss={isBoss})";
                    break;
                }

                case "preview_witch_story":
                    ok = bootstrap.PreviewWitchStory(index > 0 ? index : 23);
                    msg = ok ? "Started SC1023 with the sealing bottle" : "Cannot start SC1023 encounter";
                    break;

                // Isolated finishing-blow fixture for recording each boss in the standalone player.
                case "preview_boss_finish":
                case "preview_boss_battle":
                {
                    int bossId = id > 0 ? id : 16; // Default: Chapter 1 Climax Witch Boss (#16)
                    int bg = target > 0 ? target : (bossId == 14 ? 3 : (bossId == 10 || bossId == 23 ? 7 : (bossId == 24 ? 6 : 8)));
                    int lv = index > 0 ? index : (bossId == 10 ? 35 : (bossId == 16 ? 25 : 16));
                    int[] heroes = bossId == 14 ? new[] { 1, 2 } : new[] { 1, 2, 3, 4 };
                    bootstrap.LaunchCustomTestBattle(heroes, new[] { bossId }, bg, minHeroLevel: lv, canRun: false);
                    if (act == "preview_boss_finish" && bp?.ActiveSession != null)
                    {
                        var preview = bp.ActiveSession.Enemies[0];
                        if (preview.ActorId == bossId && preview.IsBoss)
                        {
                            preview.Hp = 1;
                            bp.RequestSkipBossIntro();
                        }
                    }
                    ok = true; msg = $"Launched Epic Boss Cinema preview: bossId={bossId}, bgId={bg}, heroLv={lv}";
                    break;
                }

                case "boss_skip_intro":
                    if (bp != null && bp.IsBossIntroPlaying)
                    {
                        bp.RequestSkipBossIntro();
                        ok = true; msg = "Requested Boss Intro skip";
                    }
                    else
                    {
                        msg = "Boss Intro is not currently playing";
                    }
                    break;

                case "advance":
                    if (ui != null && ui.IsEndingVisible)
                    {
                        ui.TriggerEndingReturn();
                        ok = true; msg = "Dismissed stage ending overlay and returned to title";
                    }
                    else if (bootstrap.CutsceneDirector != null && bootstrap.CutsceneDirector.IsBlockingCutscene)
                    {
                        bootstrap.CutsceneDirector.TryFastForwardBlockingCue();
                        ok = true; msg = "Fast-forwarded active cutscene cue";
                    }
                    else if (ui != null && ui.IsDialogueVisible)
                    {
                        // If typewriter is still typing, complete AND advance cleanly in one authentic step (never double-skip!)
                        if (ui.BlackNarrationOverlay != null && ui.BlackNarrationOverlay.IsVisible)
                        {
                            var beforeYield = bootstrap.CurrentYield;
                            bootstrap.AdvanceDialogueForPlaytest();
                            if (ui.BlackNarrationOverlay.IsVisible && ReferenceEquals(bootstrap.CurrentYield, beforeYield))
                                bootstrap.AdvanceDialogueForPlaytest();
                        }
                        else
                        {
                            if (!ui.IsDialogueTypewriterDone) ui.TryCompleteTypewriterOrAdvance();
                            bootstrap.AdvanceDialogueForPlaytest();
                        }
                        ok = true; msg = "Advanced dialogue/narration";
                    }
                    else
                    {
                        msg = "No active dialogue or narration to advance";
                    }
                    break;

                case "choose":
                    if (bootstrap.CurrentYield?.Kind == ScriptYieldKind.Choose &&
                        bootstrap.CurrentYield.ChoiceOptions != null &&
                        index >= 0 && index < bootstrap.CurrentYield.ChoiceOptions.Length)
                    {
                        string chosen = bootstrap.CurrentYield.ChoiceOptions[index];
                        bootstrap.SelectChoiceForPlaytest(index);
                        ok = true; msg = $"Selected choice [{index}] {chosen}";
                    }
                    else
                    {
                        msg = $"Invalid choice index {index} or not in Choice state";
                    }
                    break;

                case "skip_opening":
                    bootstrap.SkipOpeningForPlaytest();
                    ok = true; msg = "Skipped opening cutscene to SC1002";
                    break;

                case "set_film_bars":
                    ui?.SetFilmBars(id != 0);
                    ok = true; msg = id != 0 ? "Enabled cinema film bars (HUD hidden)" : "Disabled cinema film bars";
                    break;

                case "walk_to_npc":
                    if (agent == null || bootstrap.CurrentScene?.Npcs == null)
                    {
                        msg = "PlaytestAgent or scene unavailable";
                    }
                    else
                    {
                        var npc = bootstrap.CurrentScene.Npcs.Find(n => n.Id == id);
                        if (npc == null)
                        {
                            msg = $"NPC #{id} not found in SC{bootstrap.SceneId}";
                        }
                        else
                        {
                            ok = agent.StartWalkToTile(npc.X, npc.Y, interactNpcId: npc.Id, sprint: sprint);
                            msg = agent.LastAction.Message;
                            code = agent.LastAction.Code;
                        }
                    }
                    break;

                case "walk_to_tile":
                    if (agent == null)
                    {
                        msg = "PlaytestAgent unavailable";
                    }
                    else
                    {
                        ok = agent.StartWalkToTile(x, y, interactNpcId: -1, sprint: sprint);
                        msg = agent.LastAction.Message;
                        code = agent.LastAction.Code;
                    }
                    break;

                case "walk_to_portal":
                case "walk_to_trigger":
                    if (agent == null)
                    {
                        msg = "PlaytestAgent unavailable";
                    }
                    else
                    {
                        ok = agent.StartWalkToTriggerZone(index, sprint: sprint);
                        msg = agent.LastAction.Message;
                        code = agent.LastAction.Code;
                    }
                    break;

                case "interact":
                    if (pc != null && pc.NearestInteractableNpc != null)
                    {
                        string nName = pc.NearestInteractableNpc.Name;
                        pc.TriggerInteractButton();
                        ok = true; msg = $"Interacted with nearest NPC ({nName})";
                    }
                    else
                    {
                        msg = "No interactable NPC within radius";
                    }
                    break;

                case "shop_buy":
                    if (ui?.ShopOverlay != null && ui.ShopOverlay.IsOpen)
                    {
                        ok = ui.ShopOverlay.TryBuyFromPlaytest(id, out msg);
                        ui.RefreshHeader();
                    }
                    else msg = "Shop is not open";
                    break;

                case "shop_sell":
                    if (ui?.ShopOverlay != null && ui.ShopOverlay.IsOpen)
                    {
                        ok = ui.ShopOverlay.TrySellFromPlaytest(id, out msg);
                        ui.RefreshHeader();
                    }
                    else msg = "Shop is not open";
                    break;

                case "shop_close":
                    if (ui?.ShopOverlay != null && ui.ShopOverlay.IsOpen)
                    {
                        ui.ShopOverlay.Close();
                        ok = true; msg = "Closed shop";
                    }
                    else msg = "Shop is not open";
                    break;

                case "equip_item":
                {
                    int memberIdx = index >= 0 ? index : 0;
                    ok = SaveSystem.TryEquipFromInventory(state, db, memberIdx, id, out msg);
                    ui?.RefreshPartyHud();
                    ui?.PauseMenuOverlay?.Refresh();
                    break;
                }

                case "use_item":
                {
                    int memberIdx = index >= 0 ? index : 0;
                    ok = SaveSystem.TryUseFieldConsumable(state, db, id, memberIdx, out msg);
                    ui?.RefreshPartyHud();
                    ui?.PauseMenuOverlay?.Refresh();
                    break;
                }

                case "cast_magic":
                {
                    int casterIdx = index >= 0 ? index : 0;
                    int targetIdx = target >= 0 ? target : 0;
                    ok = SaveSystem.TryCastFieldMagic(state, db, casterIdx, id, targetIdx, out msg);
                    ui?.RefreshPartyHud();
                    ui?.PauseMenuOverlay?.Refresh();
                    break;
                }

                case "open_title_settings":
                    if (ui?.TitleOverlay != null)
                    {
                        ui.TitleOverlay.Show();
                        ui.TitleOverlay.OpenSettingsDrawer(index >= 0 ? index : 0);
                        ok = true; msg = $"Opened title settings drawer (subTab {(index >= 0 ? index : 0)})";
                    }
                    else msg = "TitleOverlay unavailable";
                    break;

                case "preview_gameover":
                    if (index == 1 && ui?.GameOverOverlay != null && ui.GameOverOverlay.IsVisible)
                    {
                        ui.GameOverOverlay.BeginRevivalForSlot(SaveSystem.AutoSaveSlot);
                        ok = true; msg = "Triggered formal Game Over revival ceremony";
                    }
                    else
                    {
                        bootstrap.TriggerFormalGameOver();
                        ok = true; msg = "Displayed formal Game Over overlay";
                    }
                    break;

                case "preview_ch1_finale":
                    bootstrap.PlayChapter1FinaleForPreview(index);
                    ok = true; msg = $"Started Chapter 1 Finale preview (act={index})";
                    break;

                case "trigger_phase1_gate":
                    bootstrap.TriggerPhase1ChapterGateNotice();
                    ok = true; msg = "Triggered Phase 1 Chapter Gate notice";
                    break;

                case "open_pause":
                    if (ui?.PauseMenuOverlay != null)
                    {
                        ui.PauseMenuOverlay.Open(index >= 0 ? index : 0, target);
                        ok = true; msg = $"Opened pause menu (tab {(index >= 0 ? index : 0)}, hero {target})";
                    }
                    else msg = "Pause menu unavailable";
                    break;

                case "seed_ch1_party":
                    if (state != null && db != null)
                    {
                        bootstrap.PlayChapter1FinaleForPreview(-1);
                        ui?.Chapter1EndingOverlay?.Hide();
                        ui?.SetFilmBars(false);
                        // Give Lisa Lv.10 field heal + all-heal + revive & wound Akai/Leiman slightly to exercise field magic
                        if (state.Party.Count >= 4)
                        {
                            var ak = state.Party[0];
                            ak.CurrentHp = Mathf.Max(1, ak.MaxHp / 2);
                            var ls = state.Party[1];
                            if (!ls.KnownSkills.Contains(57)) ls.KnownSkills.Add(57);
                            if (!ls.KnownSkills.Contains(61)) ls.KnownSkills.Add(61);
                            if (!ls.KnownSkills.Contains(72)) ls.KnownSkills.Add(72);
                            var lm = state.Party[2];
                            lm.CurrentHp = Mathf.Max(1, (lm.MaxHp * 2) / 3);
                        }
                        ui?.RefreshPartyHud();
                        ok = true; msg = $"Seeded 4-hero Ch1 party (count={state.Party.Count})";
                    }
                    else msg = "State or DB unavailable";
                    break;

                case "close_pause":
                    if (ui?.PauseMenuOverlay != null)
                    {
                        ui.PauseMenuOverlay.Close();
                        ok = true; msg = "Closed pause menu";
                    }
                    else msg = "Pause menu unavailable";
                    break;

                case "save_slot":
                    if (bootstrap.CurrentScene != null && !bootstrap.CurrentScene.CanSave)
                    {
                        msg = $"Scene SC{bootstrap.SceneId} does not allow saving";
                    }
                    else
                    {
                        bootstrap.SaveToSlot(slot);
                        ok = true; msg = $"Saved to slot {slot}";
                    }
                    break;

                case "load_slot":
                    ok = bootstrap.LoadFromSaveSlot(slot);
                    msg = ok ? $"Loaded save slot {slot}" : $"Save slot {slot} not found or invalid";
                    break;

                case "battle_attack":
                    if (bp != null) ok = bp.SubmitPlaytestBattleAction(ActionKind.Attack, 0, target, out msg);
                    else msg = "BattlePresenter unavailable";
                    break;

                case "battle_skill":
                    if (bp != null) ok = bp.SubmitPlaytestBattleAction(ActionKind.Skill, id, target, out msg);
                    else msg = "BattlePresenter unavailable";
                    break;

                case "battle_item":
                    if (bp != null) ok = bp.SubmitPlaytestBattleAction(ActionKind.Item, id, target, out msg);
                    else msg = "BattlePresenter unavailable";
                    break;

                case "battle_run":
                    if (bp != null) ok = bp.SubmitPlaytestBattleAction(ActionKind.Run, 0, -1, out msg);
                    else msg = "BattlePresenter unavailable";
                    break;

                case "battle_dismiss":
                    if (bp != null && bp.DismissOutcomeForPlaytest())
                    {
                        ok = true; msg = "Dismissed battle outcome modal";
                    }
                    else msg = "No battle outcome modal currently shown";
                    break;

                case "battle_double_speed":
                    if (bp != null)
                    {
                        bp.SetDoubleSpeed(index != 0);
                        ok = true; msg = $"Battle 2x speed = {(index != 0)}";
                    }
                    else msg = "BattlePresenter unavailable";
                    break;

                case "clear_console_stats":
                    agent?.ClearConsoleCounters();
                    ok = true; msg = "Cleared console counters";
                    break;

                default:
                    msg = $"Unknown playtest action: '{action}'";
                    break;
            }

            if (agent != null && act != "walk_to_npc" && act != "walk_to_tile" && act != "walk_to_portal" && act != "walk_to_trigger")
            {
                agent.SetActionStatus(ok, code, msg);
            }

            return (true, new Dictionary<string, object>
            {
                ["ok"] = ok,
                ["action"] = act,
                ["code"] = code,
                ["message"] = msg,
                ["mode"] = ResolveMode(bootstrap),
                ["agentStatus"] = ResolveAgentStatus(bootstrap, ResolveMode(bootstrap)),
            });
        }

        public static (bool Success, Dictionary<string, object> Payload) Reset(string startMode = "title")
        {
            if (!Application.isPlaying)
            {
                return (false, new Dictionary<string, object> { ["ok"] = false, ["message"] = "Editor is not in PlayMode" });
            }

            var bootstrap = FindBootstrap();
            if (bootstrap == null)
            {
                return (false, new Dictionary<string, object> { ["ok"] = false, ["message"] = "HD2DVerticalSliceBootstrap not found" });
            }

            bootstrap.PlaytestAgent?.ResetTelemetry();
            string m = (startMode ?? "title").Trim().ToLowerInvariant();
            if (m == "prologue") bootstrap.StartNewGame(startPrologue: true);
            else if (m == "castle") bootstrap.StartNewGame(startPrologue: false);
            else bootstrap.ReturnToTitleScreen();

            return (true, new Dictionary<string, object>
            {
                ["ok"] = true,
                ["startMode"] = m,
                ["sceneId"] = bootstrap.SceneId,
                ["mode"] = ResolveMode(bootstrap),
            });
        }

        public static Dictionary<string, object> GetHealth(int port)
        {
            var bootstrap = FindBootstrap();
            string mode = bootstrap != null && bootstrap.CurrentDatabase != null && bootstrap.CurrentState != null
                ? ResolveMode(bootstrap)
                : (Application.isPlaying ? "Booting" : "NotPlaying");
            return new Dictionary<string, object>
            {
                ["ok"] = true,
                ["playing"] = Application.isPlaying,
                ["port"] = port,
                ["sceneId"] = bootstrap != null ? bootstrap.SceneId : 0,
                ["mode"] = mode,
                ["saveDir"] = bootstrap != null ? bootstrap.SaveRootDir : (HD2DVerticalSliceBootstrap.SaveRootDirOverride ?? ""),
                ["timeScale"] = Time.timeScale,
                ["width"] = Screen.width,
                ["height"] = Screen.height,
            };
        }

        private static HD2DVerticalSliceBootstrap FindBootstrap()
        {
            return UnityEngine.Object.FindFirstObjectByType<HD2DVerticalSliceBootstrap>();
        }

        private static Dictionary<string, object> BuildAudioSummary()
        {
            var audio = HD2DAudioManager.Instance;
            return new Dictionary<string, object>
            {
                ["harkenReady"] = audio != null && audio.IsHarkenReady,
                ["currentBgmTrackId"] = audio != null ? audio.CurrentBgmTrackId : -1,
                ["fieldBgmTrackId"] = audio != null ? audio.FieldBgmTrackId : -1,
                ["lastPlayedAction"] = audio?.LastPlayedAction ?? "",
                ["masterVolume"] = audio != null ? audio.MasterVolume : 0f,
                ["bgmVolume"] = audio != null ? audio.BgmVolume : 0f,
                ["sfxVolume"] = audio != null ? audio.SfxVolume : 0f,
                ["muted"] = audio != null && audio.IsMuted,
            };
        }

        private static string ResolveMode(HD2DVerticalSliceBootstrap b)
        {
            var bp = b.BattlePresenter;
            if (bp != null && bp.IsBattleActive)
            {
                if (bp.IsOutcomeShown) return "BattleOutcome";
                if (bp.IsWaitingForPlayerInput) return "Battle";
                return "Busy";
            }

            var ui = b.CurrentUi;
            if (ui != null)
            {
                if (ui.IsGameOverVisible) return "GameOver";
                if (ui.IsChapter1EndingVisible) return "Chapter1Finale";
                if (ui.IsEndingVisible) return "Ending";
                if (ui.IsTitleVisible) return "Title";
                if (ui.IsShopOpen) return "Shop";
                if (ui.IsPauseMenuOpen) return "PauseMenu";
                if (ui.BlackNarrationOverlay != null && ui.BlackNarrationOverlay.IsVisible) return "BlackNarration";
                if (ui.IsDialogueVisible)
                {
                    if (b.CurrentYield?.Kind == ScriptYieldKind.Choose) return "Choice";
                    return "Dialogue";
                }
            }

            if (b.CutsceneDirector != null && b.CutsceneDirector.IsBlockingCutscene) return "Busy";

            return "Explore";
        }

        private static string ResolveAgentStatus(HD2DVerticalSliceBootstrap b, string mode)
        {
            if (mode == "Busy") return "busy";
            if (b.PlaytestAgent != null && b.PlaytestAgent.IsDrivingMovement) return "moving";
            return "idle";
        }

        private static Dictionary<string, object> BuildActionStatus(PlaytestActionStatus st)
        {
            if (st == null) return new Dictionary<string, object>();
            return new Dictionary<string, object>
            {
                ["ok"] = st.Ok,
                ["code"] = st.Code ?? "",
                ["message"] = st.Message ?? "",
                ["interruptedBy"] = st.InterruptedBy ?? "",
                ["stepsWalked"] = st.StepsWalked,
                ["elapsedSec"] = Math.Round(st.ElapsedSec, 2),
            };
        }

        private static Dictionary<string, object> BuildQuestInfo(GameState state, ContentDatabase db)
        {
            var q = QuestGuideResolver.Resolve(state, db);
            return new Dictionary<string, object>
            {
                ["chapter"] = q.ChapterTitle ?? "",
                ["objective"] = q.Objective ?? "",
                ["hint"] = q.Hint ?? "",
            };
        }

        private static List<Dictionary<string, object>> BuildPartySummary(GameState state, ContentDatabase db)
        {
            var list = new List<Dictionary<string, object>>();
            for (int i = 0; i < state.Party.Count; i++)
            {
                var m = state.Party[i];
                m.RecalculateEffectiveStats(db.Items);
                int hpPct = m.MaxHp > 0 ? Mathf.RoundToInt(100f * m.CurrentHp / m.MaxHp) : 0;
                int mpPct = m.MaxMp > 0 ? Mathf.RoundToInt(100f * m.CurrentMp / m.MaxMp) : 100;
                var equips = new Dictionary<string, string>();
                for (int s = 0; s < 5; s++)
                {
                    int eid = (m.EquippedItems != null && m.EquippedItems.TryGetValue(s, out int val)) ? val : 0;
                    equips[s.ToString()] = eid > 0 ? (db.GetItem(eid)?.Name ?? $"#{eid}") : "";
                }
                list.Add(new Dictionary<string, object>
                {
                    ["index"] = i,
                    ["actorId"] = m.ActorId,
                    ["name"] = m.Name,
                    ["level"] = m.Level,
                    ["hp"] = m.CurrentHp,
                    ["maxHp"] = m.MaxHp,
                    ["hpPct"] = hpPct,
                    ["mp"] = m.CurrentMp,
                    ["maxMp"] = m.MaxMp,
                    ["mpPct"] = mpPct,
                    ["atk"] = m.Atk,
                    ["def"] = m.Def,
                    ["spd"] = m.Spd,
                    ["alive"] = m.CurrentHp > 0,
                    ["equips"] = equips,
                });
            }
            return list;
        }

        private static List<Dictionary<string, object>> BuildInventorySummary(GameState state, ContentDatabase db)
        {
            var list = new List<Dictionary<string, object>>();
            foreach (var kv in state.Inventory.OrderBy(k => k.Key))
            {
                if (kv.Value <= 0) continue;
                var it = db.GetItem(kv.Key);
                if (it == null) continue;
                var upgrade = ComputeBestEquipmentUpgrade(state, db, it);
                list.Add(new Dictionary<string, object>
                {
                    ["id"] = it.Id,
                    ["name"] = it.Name,
                    ["count"] = kv.Value,
                    ["type"] = it.Type,
                    ["isConsumable"] = it.IsBattleConsumable,
                    ["isEquipment"] = it.IsEquipment,
                    ["isKeyItem"] = it.Type == 3,
                    ["isGem"] = it.IsRainbowGem,
                    ["effectKind"] = it.EffectKind ?? "",
                    ["hpRestore"] = it.HpRestore,
                    ["mpRestore"] = it.MpRestore,
                    ["isRevive"] = it.ResolveEffectKind() == "Revive",
                    ["power"] = it.Power,
                    ["price"] = it.Price,
                    ["upgradeForHeroIdx"] = upgrade.heroIdx,
                    ["upgradeStatDelta"] = upgrade.delta,
                });
            }
            return list;
        }

        private static string[] BuildOwnedGems(GameState state, ContentDatabase db)
        {
            int[] gemIds = { 5, 8, 11, 13, 15, 16, 17 };
            var owned = new List<string>();
            foreach (int gid in gemIds)
            {
                if (state.GetItemCount(gid) > 0)
                    owned.Add(db.GetItem(gid)?.Name ?? $"Gem#{gid}");
            }
            return owned.ToArray();
        }

        private static List<Dictionary<string, object>> BuildRecentDialogues(HD2DPlaytestAgent agent, int limit)
        {
            var list = new List<Dictionary<string, object>>();
            if (agent == null) return list;
            int start = Math.Max(0, agent.RecentDialogues.Count - limit);
            for (int i = start; i < agent.RecentDialogues.Count; i++)
            {
                var d = agent.RecentDialogues[i];
                list.Add(new Dictionary<string, object>
                {
                    ["sceneId"] = d.SceneId,
                    ["speaker"] = d.Speaker,
                    ["text"] = d.Text,
                });
            }
            return list;
        }

        private static Dictionary<string, object> BuildShopSummary(ContentDatabase db, GameState state, int shopMode, int[] goodsIds)
        {
            var items = new List<Dictionary<string, object>>();
            if (shopMode == 0 && goodsIds != null)
            {
                foreach (int itemId in goodsIds)
                {
                    var it = db.GetItem(itemId);
                    if (it == null) continue;
                    var upgrade = ComputeBestEquipmentUpgrade(state, db, it);
                    items.Add(new Dictionary<string, object>
                    {
                        ["id"] = it.Id,
                        ["name"] = it.Name,
                        ["price"] = it.Price,
                        ["owned"] = state.GetItemCount(it.Id),
                        ["canAfford"] = state.Gold >= it.Price,
                        ["isEquipment"] = it.IsEquipment,
                        ["isConsumable"] = it.IsBattleConsumable,
                        ["effectKind"] = it.EffectKind ?? "",
                        ["hpRestore"] = it.HpRestore,
                        ["mpRestore"] = it.MpRestore,
                        ["isRevive"] = it.ResolveEffectKind() == "Revive",
                        ["power"] = it.Power,
                        ["upgradeForHeroIdx"] = upgrade.heroIdx,
                        ["upgradeStatDelta"] = upgrade.delta,
                    });
                }
            }
            else if (shopMode == 1)
            {
                foreach (var kv in state.Inventory.OrderBy(k => k.Key))
                {
                    if (kv.Value <= 0) continue;
                    var it = db.GetItem(kv.Key);
                    if (it == null || it.Price <= 0 || it.Type == 3) continue;
                    items.Add(new Dictionary<string, object>
                    {
                        ["id"] = it.Id,
                        ["name"] = it.Name,
                        ["count"] = kv.Value,
                        ["sellPrice"] = SaveSystem.GetSellPrice(it),
                        ["isEquipment"] = it.IsEquipment,
                    });
                }
            }

            return new Dictionary<string, object>
            {
                ["mode"] = shopMode == 0 ? "buy" : "sell",
                ["gold"] = state.Gold,
                ["items"] = items,
            };
        }

        private static (int heroIdx, int delta) ComputeBestEquipmentUpgrade(GameState state, ContentDatabase db, ItemDef candidate)
        {
            if (candidate == null || !candidate.IsEquipment || state?.Party == null) return (-1, 0);
            int slot = candidate.Type - 10;
            if (slot < 0 || slot >= 5) return (-1, 0);

            int candScore = ScoreEquipmentItem(candidate);
            int bestHero = -1;
            int bestDelta = 0;

            for (int i = 0; i < state.Party.Count; i++)
            {
                var m = state.Party[i];
                if (!m.CanEquip(candidate)) continue;
                int curId = (m.EquippedItems != null && m.EquippedItems.TryGetValue(slot, out int eqId)) ? eqId : 0;
                int curScore = curId > 0 ? ScoreEquipmentItem(db.GetItem(curId)) : 0;
                int delta = candScore - curScore;
                if (delta > bestDelta)
                {
                    bestDelta = delta;
                    bestHero = i;
                }
            }
            return (bestHero, bestDelta);
        }

        private static int ScoreEquipmentItem(ItemDef item)
        {
            if (item == null) return 0;
            int total = 0;
            if (item.EquipBonuses != null && item.EquipBonuses.Count > 0)
            {
                foreach (var b in item.EquipBonuses) total += b.Delta;
            }
            else
            {
                total = item.StatBonus;
            }
            return total;
        }

        private static Dictionary<string, object> BuildBattleSummary(ContentDatabase db, GameState state, HD2DBattlePresenter bp)
        {
            var sess = bp.ActiveSession;
            var enemies = new List<Dictionary<string, object>>();
            for (int i = 0; i < sess.Enemies.Count; i++)
            {
                var e = sess.Enemies[i];
                var def = db.GetActor(e.ActorId);
                int hpPct = e.MaxHp > 0 ? Mathf.RoundToInt(100f * e.Hp / e.MaxHp) : 0;
                enemies.Add(new Dictionary<string, object>
                {
                    ["index"] = i,
                    ["actorId"] = e.ActorId,
                    ["name"] = e.Name,
                    ["isBoss"] = def?.IsBoss ?? false,
                    ["bossTier"] = e.BossTier ?? "",
                    ["bossTitle"] = e.BossTitle ?? "",
                    ["nextSkillId"] = sess.PeekEnemyNextSkillId(i),
                    ["hp"] = e.Hp,
                    ["maxHp"] = e.MaxHp,
                    ["hpPct"] = hpPct,
                    ["alive"] = e.IsActive,
                });
            }

            var heroes = new List<Dictionary<string, object>>();
            for (int i = 0; i < sess.Heroes.Count; i++)
            {
                var h = sess.Heroes[i];
                int hpPct = h.MaxHp > 0 ? Mathf.RoundToInt(100f * h.Hp / h.MaxHp) : 0;
                int mpPct = h.MaxMp > 0 ? Mathf.RoundToInt(100f * h.Mp / h.MaxMp) : 100;
                heroes.Add(new Dictionary<string, object>
                {
                    ["index"] = i,
                    ["actorId"] = h.ActorId,
                    ["name"] = h.Name,
                    ["hp"] = h.Hp,
                    ["maxHp"] = h.MaxHp,
                    ["hpPct"] = hpPct,
                    ["mp"] = h.Mp,
                    ["maxMp"] = h.MaxMp,
                    ["mpPct"] = mpPct,
                    ["alive"] = h.IsAlive,
                });
            }

            var usableSkills = new List<Dictionary<string, object>>();
            var usableItems = new List<Dictionary<string, object>>();
            var wh = sess.WaitingHero;
            if (wh != null && wh.Index >= 0 && wh.Index < state.Party.Count)
            {
                var pm = state.Party[wh.Index];
                if (pm.KnownSkills != null)
                {
                    foreach (int sid in pm.KnownSkills)
                    {
                        var sk = db.GetItem(sid);
                        if (sk == null || wh.Mp < sk.MpCost) continue;
                        usableSkills.Add(new Dictionary<string, object>
                        {
                            ["id"] = sk.Id,
                            ["name"] = sk.Name,
                            ["mpCost"] = sk.MpCost,
                            ["effectKind"] = sk.EffectKind ?? "",
                            ["targetScope"] = sk.ResolveTargetScope(),
                            ["power"] = sk.Power,
                        });
                    }
                }
                foreach (var kv in state.Inventory)
                {
                    if (kv.Value <= 0) continue;
                    var it = db.GetItem(kv.Key);
                    if (it == null || !it.IsBattleConsumable) continue;
                    usableItems.Add(new Dictionary<string, object>
                    {
                        ["id"] = it.Id,
                        ["name"] = it.Name,
                        ["count"] = kv.Value,
                        ["effectKind"] = it.EffectKind ?? "",
                        ["hpRestore"] = it.HpRestore,
                        ["mpRestore"] = it.MpRestore,
                        ["isRevive"] = it.ResolveEffectKind() == "Revive",
                        ["targetScope"] = it.ResolveTargetScope(),
                        ["power"] = it.Power,
                    });
                }
            }

            return new Dictionary<string, object>
            {
                ["turn"] = sess.TurnNumber,
                ["canRun"] = sess.CanRun,
                ["loseIsGameOver"] = sess.LoseIsGameOver,
                ["outcome"] = sess.Outcome.ToString(),
                ["outcomeShown"] = bp.IsOutcomeShown,
                ["doubleSpeed"] = bp.IsDoubleSpeed,
                ["waitingHeroIdx"] = wh?.Index ?? -1,
                ["waitingHeroName"] = wh?.Name ?? "",
                ["enemies"] = enemies,
                ["heroes"] = heroes,
                ["usableSkills"] = usableSkills,
                ["usableItems"] = usableItems,
            };
        }

        private static Dictionary<string, object> BuildExploreTargets(
            ContentDatabase db,
            GameState state,
            SceneDef scene,
            MapDef map,
            Vector2Int playerTile)
        {
            var hidden = new HashSet<int>();
            if (state.HiddenNpcsByScene != null && state.HiddenNpcsByScene.TryGetValue(scene.Id, out var ids) && ids != null)
                foreach (int id in ids) hidden.Add(id);

            var blocked = GridPathfinder.BuildBlockedNpcSet(scene, hidden);
            var start = new GridPoint(playerTile.x, playerTile.y);

            var npcs = new List<Dictionary<string, object>>();
            if (scene.Npcs != null)
            {
                foreach (var npc in scene.Npcs)
                {
                    if (npc.SpriteId <= 0 || hidden.Contains(npc.Id)) continue;
                    if (npc.InteractCommands == null || npc.InteractCommands.Count == 0) continue;

                    var path = GridPathfinder.FindPathAdjacentTo(map, blocked, start, new GridPoint(npc.X, npc.Y));
                    bool hasShop = ScriptContainsOpcode(npc.InteractCommands, "shop");
                    bool hasInn = ScriptContainsOpcode(npc.InteractCommands, "state") && ScriptContainsOpcode(npc.InteractCommands, "choose");
                    npcs.Add(new Dictionary<string, object>
                    {
                        ["id"] = npc.Id,
                        ["name"] = string.IsNullOrEmpty(npc.Name) ? $"NPC#{npc.Id}" : npc.Name,
                        ["x"] = npc.X,
                        ["y"] = npc.Y,
                        ["reachable"] = path.Reachable,
                        ["distSteps"] = path.Steps,
                        ["isShop"] = hasShop,
                        ["isInn"] = hasInn,
                    });
                }
            }

            var portals = new List<Dictionary<string, object>>();
            var triggers = new List<Dictionary<string, object>>();
            if (scene.TriggerZones != null)
            {
                for (int i = 0; i < scene.TriggerZones.Count; i++)
                {
                    var tz = scene.TriggerZones[i];
                    if (tz.Coords == null || tz.Coords.Count == 0) continue;
                    var goals = tz.Coords.Select(c => new GridPoint(c.X, c.Y)).ToList();
                    var path = GridPathfinder.FindPathToAny(map, blocked, start, goals);
                    var anchor = path.Reachable ? path.GoalTile : goals[0];

                    int targetSceneId = ExtractPortalTargetSceneId(tz.Commands);
                    if (targetSceneId > 0)
                    {
                        var dstScene = db.GetScene(targetSceneId);
                        portals.Add(new Dictionary<string, object>
                        {
                            ["triggerIndex"] = i,
                            ["x"] = anchor.X,
                            ["y"] = anchor.Y,
                            ["targetSceneId"] = targetSceneId,
                            ["targetSceneName"] = dstScene?.Name ?? $"SC{targetSceneId}",
                            ["reachable"] = path.Reachable,
                            ["distSteps"] = path.Steps,
                        });
                    }
                    else
                    {
                        if (IsTriggerZoneExhausted(tz.Commands, state)) continue;
                        triggers.Add(new Dictionary<string, object>
                        {
                            ["triggerIndex"] = i,
                            ["x"] = anchor.X,
                            ["y"] = anchor.Y,
                            ["reachable"] = path.Reachable,
                            ["distSteps"] = path.Steps,
                            ["isBossTrigger"] = ScriptContainsOpcode(tz.Commands, "fight"),
                        });
                    }
                }
            }

            bool hasEncounters = scene.EncounterTable?.Entries != null && scene.EncounterTable.Entries.Count > 0;
            Dictionary<string, object> patrolTile = null;
            if (hasEncounters)
            {
                patrolTile = FindSafePatrolTile(scene, map, blocked, start);
            }

            return new Dictionary<string, object>
            {
                ["npcs"] = npcs.OrderBy(n => (bool)n["reachable"] ? 0 : 1).ThenBy(n => (int)n["distSteps"]).ToList(),
                ["portals"] = portals.OrderBy(p => (bool)p["reachable"] ? 0 : 1).ThenBy(p => (int)p["distSteps"]).ToList(),
                ["triggers"] = triggers.OrderBy(t => (bool)t["reachable"] ? 0 : 1).ThenBy(t => (int)t["distSteps"]).ToList(),
                ["hasEncounters"] = hasEncounters,
                ["patrolTile"] = patrolTile,
            };
        }

        private static Dictionary<string, object> FindSafePatrolTile(SceneDef scene, MapDef map, HashSet<GridPoint> blocked, GridPoint start)
        {
            var triggerSet = new HashSet<GridPoint>();
            if (scene.TriggerZones != null)
            {
                foreach (var tz in scene.TriggerZones)
                {
                    if (tz.Coords == null) continue;
                    foreach (var c in tz.Coords) triggerSet.Add(new GridPoint(c.X, c.Y));
                }
            }

            var visited = new HashSet<GridPoint> { start };
            var queue = new Queue<(GridPoint pt, int dist)>();
            queue.Enqueue((start, 0));
            GridPoint best = start;
            int bestDist = 0;
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };

            while (queue.Count > 0)
            {
                var (pt, d) = queue.Dequeue();
                if (d >= 8 && d <= 16 && !triggerSet.Contains(pt) && d > bestDist)
                {
                    best = pt;
                    bestDist = d;
                    if (d >= 14) break;
                }
                if (d >= 16) continue;

                for (int k = 0; k < 4; k++)
                {
                    var np = new GridPoint(pt.X + dx[k], pt.Y + dy[k]);
                    if (visited.Contains(np)) continue;
                    if (!map.IsWalkable(np.X, np.Y) || blocked.Contains(np) || triggerSet.Contains(np)) continue;
                    visited.Add(np);
                    queue.Enqueue((np, d + 1));
                }
            }

            if (bestDist < 5) return null;
            return new Dictionary<string, object> { ["x"] = best.X, ["y"] = best.Y, ["distSteps"] = bestDist };
        }

        private static bool IsTriggerZoneExhausted(List<List<string>> commands, GameState state)
        {
            if (commands == null || commands.Count < 2 || state == null) return false;
            var first = commands[0];
            if (first == null || first.Count < 2 || !string.Equals(first[0], "if", StringComparison.OrdinalIgnoreCase))
                return false;

            // Check if the entire trigger block is guarded by a single top-level `if !event[N] ... end`
            string cond = (first[1] ?? "").Trim();
            if (!cond.StartsWith("!event[", StringComparison.OrdinalIgnoreCase) || !cond.EndsWith("]"))
                return false;
            if (!int.TryParse(cond.Substring(7, cond.Length - 8), out int flagId))
                return false;
            if (!state.GetFlag(flagId))
                return false;

            int depth = 0;
            for (int i = 0; i < commands.Count; i++)
            {
                var c = commands[i];
                if (c == null || c.Count == 0) continue;
                string op = (c[0] ?? "").ToLowerInvariant();
                if (op == "if") depth++;
                else if (op == "end")
                {
                    depth--;
                    if (depth == 0 && i < commands.Count - 1)
                        return false; // There are additional commands after this if-block
                }
            }
            return true;
        }

        private static bool ScriptContainsOpcode(List<List<string>> commands, string opcode)
        {
            if (commands == null) return false;
            foreach (var cmd in commands)
            {
                if (cmd != null && cmd.Count > 0 && string.Equals(cmd[0], opcode, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static int ExtractPortalTargetSceneId(List<List<string>> commands)
        {
            if (commands == null) return 0;
            foreach (var cmd in commands)
            {
                if (cmd == null || cmd.Count < 2) continue;
                string op = (cmd[0] ?? "").ToLowerInvariant();
                if (op == "loadscene" || op == "toscene" || op == "scene" || op == "changescene")
                {
                    if (int.TryParse(cmd[1], out int sid) && sid > 0) return sid;
                }
            }
            return 0;
        }
    }
}
