using System.Collections.Generic;
using System.IO;
using RainbowEngine.Unity.Battle;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RainbowEngine.Editor
{
    /// <summary>
    /// Editor scene builder + Unity Pipeline CLI bridge for the standalone Battle Simulator Scene
    /// (Assets/Scenes/BattleSandbox.unity):
    /// - unity command rc battle_sandbox_open [--rebuild true|false]
    /// - unity command rc battle_sandbox_list
    /// - unity command rc battle_sandbox_start [--preset ...] [--heroes ...] [--enemies ...] [--bg ...] ...
    /// - unity command rc battle_sandbox_observe
    /// - unity command rc battle_sandbox_act --action &lt;name&gt; [--id ...] [--target ...]
    /// </summary>
    public static class RainbowBattleSandboxBridge
    {
        private const string Group = "rc";
        public const string SceneAssetPath = "Assets/Scenes/BattleSandbox.unity";

        [MenuItem("Rainbow Castle/Battle Sandbox/Build & Open BattleSandbox Scene", false, 15)]
        public static void BuildAndOpenBattleSandboxMenu()
        {
            BuildAndSaveSandboxScene();
        }

        public static string BuildAndSaveSandboxScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[RainbowBattleSandbox] Cannot rebuild scene while in PlayMode.");
                return SceneAssetPath;
            }

            var newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            HD2DBattleSandboxBootstrap.CreateDefaultSceneObjects();

            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Scenes"));
            EditorSceneManager.SaveScene(newScene, SceneAssetPath);
            AssetDatabase.Refresh();
            Debug.Log($"[RainbowBattleSandbox] Built and saved standalone Battle Simulator scene at '{SceneAssetPath}'.");
            return SceneAssetPath;
        }

        [CliGroupCommand(Group, "Build (if missing or --rebuild=true) and open Assets/Scenes/BattleSandbox.unity.", Effect = CommandEffect.Additive)]
        internal static ExitCode BattleSandboxOpen(
            CommandContext cmd,
            [CliArg("rebuild", "Force rebuild of Assets/Scenes/BattleSandbox.unity (default: false)")] bool rebuild = false)
        {
            if (EditorApplication.isPlaying)
            {
                cmd.Result.Write(new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["error"] = "Stop PlayMode before opening/rebuilding BattleSandbox.unity.",
                });
                return ExitCode.Failed;
            }

            string fullPath = Path.Combine(Application.dataPath, "Scenes", "BattleSandbox.unity");
            bool built = false;
            if (rebuild || !File.Exists(fullPath))
            {
                BuildAndSaveSandboxScene();
                built = true;
            }
            else
            {
                EditorSceneManager.OpenScene(SceneAssetPath, OpenSceneMode.Single);
            }

            cmd.Result.Write(new Dictionary<string, object>
            {
                ["ok"] = true,
                ["scenePath"] = SceneAssetPath,
                ["rebuilt"] = built,
            });
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "List all Battle Sandbox presets, arenas, heroes, and enemies/bosses.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode BattleSandboxList(
            CommandContext cmd,
            [CliArg("pack-id", "ContentPack ID (default: rc1)")] string packId = "rc1")
        {
            var payload = HD2DBattleSandboxService.ListCatalog(packId);
            cmd.Result.Write(payload);
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Start any preset or custom battle inside BattleSandbox.unity PlayMode without reflection hacks.", Effect = CommandEffect.Additive)]
        internal static ExitCode BattleSandboxStart(
            CommandContext cmd,
            [CliArg("preset", "Preset ID from battle_sandbox_presets.json (optional)")] string preset = "",
            [CliArg("heroes", "Comma-separated hero actor IDs, e.g. 1,2,3,4")] string heroes = "",
            [CliArg("hero-level", "Unified hero level 1..28 (0 = keep preset/default)")] int heroLevel = 0,
            [CliArg("enemies", "Comma-separated enemy/boss actor IDs (1..5), e.g. 14 or 42,49,40")] string enemies = "",
            [CliArg("bg", "Arena bgId: 1=Meadow, 2=Cavern, 3=Castle, 6=Temple, 7=DarkDemonHall, 8=MistyForest (0 = keep preset/default)")] int bg = 0,
            [CliArg("can-run", "Override canRun: true|false (empty = keep preset/default)")] string canRun = "",
            [CliArg("fallen-heroes", "Comma-separated 0-based hero indices starting fallen, e.g. 0 or 1")] string fallenHeroes = "",
            [CliArg("enemy-hp-override", "Override all enemy starting HP (>0 for quick victory/levelup tests)")] int enemyHpOverride = 0,
            [CliArg("give-all-items", "Seed all battle consumables in inventory (default: true)")] bool giveAllItems = true,
            [CliArg("grant-revive", "Grant revive skill #72 to all heroes (default: false)")] bool grantRevive = false,
            [CliArg("reload-pack", "Hot-reload ContentPack & presets JSON from disk before launch (default: true)")] bool reloadPack = true,
            [CliArg("hide-ui", "Hide sandbox overlay UI for clean screenshots/video: true|false (empty = unchanged)")] string hideUi = "",
            [CliArg("open-drawer", "Open/close left configurator drawer: true|false (empty = unchanged)")] string openDrawer = "")
        {
            bool? hideUiOpt = TryParseOptionalBool(hideUi);
            bool? openDrawerOpt = TryParseOptionalBool(openDrawer);

            var (ok, payload) = HD2DBattleSandboxService.StartBattle(
                presetId: preset,
                heroesCsv: heroes,
                heroLevel: heroLevel,
                enemiesCsv: enemies,
                bgId: bg,
                canRunStr: canRun,
                fallenHeroesCsv: fallenHeroes,
                enemyHpOverride: enemyHpOverride,
                giveAllItems: giveAllItems,
                grantReviveSkill: grantRevive,
                reloadPack: reloadPack,
                hideUi: hideUiOpt,
                openDrawer: openDrawerOpt);

            cmd.Result.Write(payload);
            return ok ? ExitCode.Success : ExitCode.Failed;
        }

        [CliGroupCommand(Group, "Observe structured live Battle Sandbox state (heroes, enemies, heights, rewards, console errors).", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode BattleSandboxObserve(CommandContext cmd)
        {
            var payload = HD2DBattleSandboxService.Observe();
            cmd.Result.Write(payload);
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Execute a battle or sandbox action in BattleSandbox.unity PlayMode.", Effect = CommandEffect.Additive)]
        internal static ExitCode BattleSandboxAct(
            CommandContext cmd,
            [CliArg("action", "attack|skill|item|run|dismiss|replay|next|prev|double_speed|open_drawer|open_presets|open_custom|close_drawer|hide_ui|show_ui|clear_console_stats")] string action,
            [CliArg("id", "Skill ID, item ID, or speed flag (0/1)")] int id = -1,
            [CliArg("target", "Target enemy or ally index")] int target = -1)
        {
            var (ok, payload) = HD2DBattleSandboxService.Act(action, id, target);
            cmd.Result.Write(payload);
            return ok ? ExitCode.Success : ExitCode.Failed;
        }

        [CliGroupCommand(Group, "Live-tweak battle arena dimming, preview elemental VFX + NeoPixel pulse light, swap arena bgId, or switch active VFX pack in PlayMode.", Effect = CommandEffect.Additive)]
        internal static ExitCode BattleSandboxTweak(
            CommandContext cmd,
            [CliArg("dim", "Arena spotlight dimming 0.0..0.82 (-1 = unchanged)")] float dim = -1f,
            [CliArg("vfx", "Preview any of the 50 VFX keys (e.g. rainbow_nova, meteor, thunder_slash, elf_arrow, boss_death_shatter)")] string vfx = "",
            [CliArg("bg", "Swap active arena bgId: 1=Meadow, 2=Cavern, 3=Castle, 6=Temple, 7=DarkDemonHall, 8=MistyForest (0 = unchanged)")] int bg = 0,
            [CliArg("target", "Target enemy or hero index for preview VFX (default: 0)")] int target = 0,
            [CliArg("vfx-pack", "Active VFX pack: pixelfx|codex|octopath|blender|flagship (empty = unchanged)")] string vfxPack = "",
            [CliArg("on-hero", "Play preview VFX on hero instead of enemy (default: false)")] bool onHero = false,
            [CliArg("hero-pose", "Set hero battle pose: Idle|AttackWindup|AttackStrike|CastChant|CastRelease|Guard|Hurt|Victory|BattleReady")] string heroPose = "",
            [CliArg("hero-index", "Hero index for pose (-1 = all heroes, default: 0)")] int heroIndex = 0)
        {
            var (ok, payload) = HD2DBattleSandboxService.Tweak(dim, vfx, bg, target, vfxPack, onHero, heroPose, heroIndex);
            cmd.Result.Write(payload);
            return ok ? ExitCode.Success : ExitCode.Failed;
        }

        [CliGroupCommand(Group, "Record a deterministic in-engine PlayMode frame sequence inside BattleSandbox.unity (zero desktop capture).", Effect = CommandEffect.Additive)]
        internal static ExitCode BattleSandboxRecord(
            CommandContext cmd,
            [CliArg("output-dir", "Directory relative to project root (or absolute) for PNG frames")] string outputDir,
            [CliArg("fps", "Deterministic capture frame rate (default: 24)")] int fps = 24,
            [CliArg("max-frames", "Maximum frames to capture (default: 360)")] int maxFrames = 360,
            [CliArg("target-order", "Optional comma-separated enemy target indices per hero turn, e.g. 2,2,0,1,3")] string targetOrder = "",
            [CliArg("script", "Optional semicolon-separated hero actions, e.g. attack:0;skill:173:0;skill:41:1;skill:43:3;skill:49:0;skill:58:1;skill:72:0")] string script = "")
        {
            if (!EditorApplication.isPlaying)
            {
                cmd.Result.Write(new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["error"] = "BattleSandbox must be in PlayMode before recording.",
                });
                return ExitCode.Failed;
            }
            if (string.IsNullOrWhiteSpace(outputDir))
            {
                cmd.Result.Write(new Dictionary<string, object> { ["ok"] = false, ["error"] = "output-dir is required." });
                return ExitCode.Failed;
            }
            string absDir = Path.IsPathRooted(outputDir)
                ? outputDir
                : Path.GetFullPath(Path.Combine(Application.dataPath, "..", outputDir));
            RainbowEngine.Unity.HD2D.HD2DDemoRecorder.RecordBattleSandboxClip(absDir, fps, maxFrames, targetOrder, script);
            cmd.Result.Write(new Dictionary<string, object>
            {
                ["ok"] = true,
                ["outputDir"] = absDir,
                ["fps"] = fps,
                ["maxFrames"] = maxFrames,
                ["script"] = script ?? "",
                ["doneFile"] = Path.Combine(absDir, "DONE.txt"),
            });
            return ExitCode.Success;
        }

        private static bool? TryParseOptionalBool(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            if (bool.TryParse(s.Trim(), out bool v)) return v;
            return null;
        }
    }
}
