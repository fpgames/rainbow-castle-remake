using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.HD2D;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RainbowEngine.Editor
{
    /// <summary>
    /// Standardized Rainbow Studio AI & Authoring CLI commands exposed via com.unity.pipeline:
    /// - unity command rc validate_pack
    /// - unity command rc build_scene --scene-id 1008
    /// - unity command rc run_battle_sim --hero-id 1 --level 5 --enemy-id 11
    /// - unity command rc capture_preview --scene-id 1003 --output project-hub/screenshots/sc1003.png
    /// </summary>
    internal static class RainbowPipelineCliCommands
    {
        private const string Group = "rc";

        [CliGroupCommand(Group, "Validate a ContentPack (scenes, maps, portals, actors, items, and Harken audio packs).", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode ValidatePack(
            CommandContext cmd,
            [CliArg("pack-id", "Content pack identifier (default: rc1)")] string packId = "rc1")
        {
            string packPath = Path.Combine(Application.streamingAssetsPath, "ContentPacks", packId);
            if (!Directory.Exists(packPath))
            {
                cmd.Log.Error($"Content pack directory not found: {packPath}");
                return ExitCode.Failed;
            }

            var db = ContentDatabase.LoadFromDirectory(packPath);
            var errors = new List<string>();
            var warnings = new List<string>();

            foreach (var sc in db.Scenes.Values)
            {
                if (db.GetMap(sc.MapId) == null)
                    errors.Add($"Scene SC{sc.Id} ({sc.Name}) references missing MapId={sc.MapId}");

                if (sc.EncounterTable?.Entries != null)
                {
                    foreach (var e in sc.EncounterTable.Entries)
                    {
                        if (db.GetActor(e.EnemyId) == null)
                            errors.Add($"Scene SC{sc.Id} encounter references missing EnemyId={e.EnemyId}");
                    }
                }

                CheckScriptCommands(db, sc.Id, "enter", sc.EnterCommands, errors);
                if (sc.TriggerZones != null)
                {
                    for (int i = 0; i < sc.TriggerZones.Count; i++)
                        CheckScriptCommands(db, sc.Id, $"tz[{i}]", sc.TriggerZones[i].Commands, errors);
                }
                if (sc.Npcs != null)
                {
                    foreach (var npc in sc.Npcs)
                        CheckScriptCommands(db, sc.Id, $"npc[{npc.Id}]", npc.InteractCommands, errors);
                }
            }

            foreach (var actor in db.Actors.Values)
            {
                if (actor.Drops != null)
                {
                    foreach (var d in actor.Drops)
                    {
                        if (d.ItemId > 0 && db.GetItem(d.ItemId) == null)
                            errors.Add($"Actor #{actor.Id} ({actor.Name}) drop references missing ItemId={d.ItemId}");
                    }
                }
            }

            // Check Harken 4-platform GeneratedPacks presence
            string harkenRoot = Path.Combine(Application.streamingAssetsPath, "Audio", "GeneratedPacks");
            string[] platforms = { "Windows", "macOS", "Android", "iOS" };
            int readyPlatforms = 0;
            foreach (var plat in platforms)
            {
                string initBytes = Path.Combine(harkenRoot, plat, "Init.bytes");
                if (File.Exists(initBytes)) readyPlatforms++;
                else warnings.Add($"Missing Harken pack platform '{plat}' ({initBytes})");
            }

            cmd.Result.Write(new Dictionary<string, object>
            {
                ["packId"] = packId,
                ["valid"] = errors.Count == 0,
                ["scenes"] = db.Scenes.Count,
                ["maps"] = db.Maps.Count,
                ["actors"] = db.Actors.Count,
                ["items"] = db.Items.Count,
                ["flags"] = db.Flags.Count,
                ["harkenPlatformsReady"] = readyPlatforms,
                ["errorCount"] = errors.Count,
                ["warningCount"] = warnings.Count,
                ["errors"] = errors.Take(20).ToArray(),
                ["warnings"] = warnings.Take(20).ToArray(),
            });

            return errors.Count == 0 ? ExitCode.Success : ExitCode.Failed;
        }

        [CliGroupCommand(Group, "Build any HD-2D scene from the ContentPack into Unity Editor.", Effect = CommandEffect.Additive)]
        internal static ExitCode BuildScene(
            CommandContext cmd,
            [CliArg("scene-id", "Numeric Scene ID from scenes.json (e.g. 1003, 1006, 1007, 1008)")] int sceneId,
            [CliArg("pack-id", "Content pack identifier (default: rc1)")] string packId = "rc1",
            [CliArg("spawn-x", "Optional spawn tile X (-1 for auto walkable tile)")] int spawnX = -1,
            [CliArg("spawn-y", "Optional spawn tile Y (-1 for auto walkable tile)")] int spawnY = -1,
            [CliArg("save", "Save built scene to Assets/Scenes/VerticalSlice_SC<id>.unity")] bool save = false)
        {
            if (EditorApplication.isPlaying)
            {
                cmd.Log.Error("Cannot build Editor scene while in PlayMode.");
                return ExitCode.Failed;
            }

            string packPath = Path.Combine(Application.streamingAssetsPath, "ContentPacks", packId);
            var db = ContentDatabase.LoadFromDirectory(packPath);
            if (db.GetScene(sceneId) == null)
            {
                cmd.Log.Error($"Scene SC{sceneId} not found in ContentPack '{packId}'.");
                return ExitCode.Failed;
            }

            var newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var result = HD2DMapBuilder.BuildScene(db, sceneId, spawnX, spawnY);
            if (result == null)
            {
                cmd.Log.Error($"HD2DMapBuilder.BuildScene failed for SC{sceneId}.");
                return ExitCode.Failed;
            }

            string savedPath = string.Empty;
            if (save)
            {
                Directory.CreateDirectory(Path.Combine(Application.dataPath, "Scenes"));
                savedPath = $"Assets/Scenes/VerticalSlice_SC{sceneId}.unity";
                EditorSceneManager.SaveScene(newScene, savedPath);
                AssetDatabase.Refresh();
            }

            cmd.Result.Write(new Dictionary<string, object>
            {
                ["sceneId"] = sceneId,
                ["sceneName"] = result.Scene.Name,
                ["mapId"] = result.Map.Id,
                ["width"] = result.Map.Width,
                ["height"] = result.Map.Height,
                ["spawnedNpcs"] = result.SpawnedNpcs,
                ["savedPath"] = savedPath,
            });
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Run deterministic headless CTB BattleEngine balance simulations.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode RunBattleSim(
            CommandContext cmd,
            [CliArg("hero-id", "Hero ActorId (1=Akai, 2=Lisa, 3=Reiman, 4=Aya)")] int heroId = 1,
            [CliArg("level", "Simulated hero level (1..50)")] int level = 5,
            [CliArg("enemy-id", "Enemy ActorId from actors.json")] int enemyId = 11,
            [CliArg("runs", "Number of deterministic battles to simulate (default: 100)")] int runs = 100,
            [CliArg("pack-id", "Content pack identifier (default: rc1)")] string packId = "rc1")
        {
            string packPath = Path.Combine(Application.streamingAssetsPath, "ContentPacks", packId);
            var db = ContentDatabase.LoadFromDirectory(packPath);
            var heroDef = db.GetActor(heroId);
            var enemyDef = db.GetActor(enemyId);
            if (heroDef == null || enemyDef == null)
            {
                cmd.Log.Error($"Invalid heroId={heroId} or enemyId={enemyId}.");
                return ExitCode.Failed;
            }

            runs = Mathf.Clamp(runs, 1, 2000);
            int wins = 0;
            int totalTurns = 0;
            double totalHpPct = 0;
            int totalExp = 0;
            int totalGold = 0;

            var simStats = BattleCalculator.SimulateHeroAtLevel(heroDef, Mathf.Clamp(level, 1, 50), db.GetLearnTable(heroId), db.Rules);

            for (int r = 0; r < runs; r++)
            {
                var state = new GameState(packId, db.Manifest.FlagCount);
                var pm = PartyMemberState.FromActorDef(heroDef);
                pm.Level = simStats.Level;
                pm.BaseMaxHp = simStats.MaxHp;
                pm.BaseMaxMp = simStats.MaxMp;
                pm.BaseAtk = simStats.Atk;
                pm.BaseDef = simStats.Def;
                pm.BaseSpd = simStats.Spd;
                pm.KnownSkills = new List<int>(simStats.Skills);
                pm.RecalculateEffectiveStats(db.Items);
                pm.CurrentHp = pm.MaxHp;
                pm.CurrentMp = pm.MaxMp;
                state.Party.Add(pm);

                var session = new BattleSession(db, state, new[] { enemyId }, false, true, new SeededRandomSource(1000 + r * 37));
                int safety = 0;
                while (session.Outcome == BattleOutcome.Ongoing && safety < 200)
                {
                    safety++;
                    session.AdvanceUntilHeroTurnOrEnd();
                    if (session.Outcome != BattleOutcome.Ongoing) break;
                    if (session.WaitingHero != null)
                    {
                        totalTurns++;
                        session.SubmitHeroAction(new BattleAction
                        {
                            ActorIndex = session.WaitingHero.Index,
                            Kind = ActionKind.Attack,
                            TargetIndex = 0,
                        });
                    }
                }

                if (session.Outcome == BattleOutcome.Victory)
                {
                    wins++;
                    totalHpPct += pm.MaxHp > 0 ? (double)pm.CurrentHp / pm.MaxHp * 100.0 : 0.0;
                    totalExp += session.Reward?.TotalExp ?? 0;
                    totalGold += session.Reward?.TotalGold ?? 0;
                }
            }

            cmd.Result.Write(new Dictionary<string, object>
            {
                ["hero"] = $"{heroDef.Name} (Lv.{simStats.Level}, HP={simStats.MaxHp}, ATK={simStats.Atk}, DEF={simStats.Def})",
                ["enemy"] = $"{enemyDef.Name} (#{enemyDef.Id}, HP={enemyDef.MaxHp}, ATK={enemyDef.Atk}, DEF={enemyDef.Def})",
                ["runs"] = runs,
                ["wins"] = wins,
                ["winRatePct"] = Math.Round((double)wins / runs * 100.0, 1),
                ["avgHeroActions"] = Math.Round((double)totalTurns / runs, 2),
                ["avgRemainingHpPctOnWin"] = wins > 0 ? Math.Round(totalHpPct / wins, 1) : 0.0,
                ["rewardExp"] = wins > 0 ? totalExp / wins : enemyDef.ExpReward,
                ["rewardGold"] = wins > 0 ? totalGold / wins : enemyDef.GoldReward,
            });
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Render a clean HD-2D camera preview PNG for any scene without capturing the desktop.", Effect = CommandEffect.Additive)]
        internal static ExitCode CapturePreview(
            CommandContext cmd,
            [CliArg("scene-id", "Scene ID to preview (0 = capture active scene Main Camera without rebuilding)")] int sceneId = 0,
            [CliArg("output", "Output PNG path (relative to repo root or absolute)")] string output = "project-hub/screenshots/rc_preview.png",
            [CliArg("pack-id", "Content pack identifier (default: rc1)")] string packId = "rc1",
            [CliArg("width", "Image width in pixels (default: 1280)")] int width = 1280,
            [CliArg("height", "Image height in pixels (default: 720)")] int height = 720)
        {
            string prevScenePath = EditorSceneManager.GetActiveScene().path;
            bool rebuilt = false;

            if (sceneId > 0)
            {
                if (EditorApplication.isPlaying)
                {
                    cmd.Log.Error("Stop PlayMode before rebuilding a different scene with --scene-id.");
                    return ExitCode.Failed;
                }
                string packPath = Path.Combine(Application.streamingAssetsPath, "ContentPacks", packId);
                var db = ContentDatabase.LoadFromDirectory(packPath);
                if (db.GetScene(sceneId) == null)
                {
                    cmd.Log.Error($"Scene SC{sceneId} not found.");
                    return ExitCode.Failed;
                }
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var built = HD2DMapBuilder.BuildScene(db, sceneId, -1, -1);
                if (built == null)
                {
                    cmd.Log.Error($"Failed to build preview scene SC{sceneId}.");
                    return ExitCode.Failed;
                }
                rebuilt = true;
            }

            var cam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                cmd.Log.Error("No Camera found in scene to render preview.");
                return ExitCode.Failed;
            }

            width = Mathf.Clamp(width, 320, 3840);
            height = Mathf.Clamp(height, 180, 2160);

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
                string fullOut = Path.IsPathRooted(output) ? output : Path.GetFullPath(Path.Combine(repoRoot, output));
                Directory.CreateDirectory(Path.GetDirectoryName(fullOut) ?? repoRoot);
                File.WriteAllBytes(fullOut, tex.EncodeToPNG());

                cmd.Result.Write(new Dictionary<string, object>
                {
                    ["sceneId"] = sceneId,
                    ["width"] = width,
                    ["height"] = height,
                    ["outputPath"] = fullOut,
                    ["bytes"] = new FileInfo(fullOut).Length,
                });
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);

                // Restore previously open scene if we temporarily built another scene for preview
                if (rebuilt && !string.IsNullOrEmpty(prevScenePath) && File.Exists(Path.Combine(Application.dataPath, "..", prevScenePath)))
                {
                    EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
                }
            }

            return ExitCode.Success;
        }

        private static void CheckScriptCommands(ContentDatabase db, int sceneId, string context, List<List<string>> commands, List<string> errors)
        {
            if (commands == null) return;
            foreach (var cmd in commands)
            {
                if (cmd == null || cmd.Count == 0) continue;
                string op = cmd[0].ToLowerInvariant();
                if (op == "scene" && cmd.Count > 1 && int.TryParse(cmd[1], out int targetSc))
                {
                    if (db.GetScene(targetSc) == null)
                        errors.Add($"SC{sceneId} {context}: portal targets missing scene SC{targetSc}");
                }
                else if (op == "item" && cmd.Count > 1 && int.TryParse(cmd[1], out int itemId))
                {
                    if (itemId > 0 && db.GetItem(itemId) == null)
                        errors.Add($"SC{sceneId} {context}: references missing item #{itemId}");
                }
            }
        }
    }
}
