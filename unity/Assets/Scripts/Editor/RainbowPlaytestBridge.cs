using RainbowEngine.Unity.HD2D;
using Unity.Pipeline.Commands;

namespace RainbowEngine.Editor
{
    /// <summary>
    /// Unity Editor Pipeline CLI adapter delegating to pure-runtime HD2DPlaytestService:
    /// - unity command rc playtest_observe
    /// - unity command rc playtest_act --action &lt;name&gt; ...
    /// - unity command rc playtest_reset --start-mode title|prologue|castle
    /// </summary>
    internal static class RainbowPlaytestBridge
    {
        private const string Group = "rc";

        [CliGroupCommand(Group, "Observe compact structured live PlayMode game state for AI playtesting.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode PlaytestObserve(
            CommandContext cmd,
            [CliArg("include-targets", "Include A* reachable NPC/portal/trigger targets in Explore mode (default: true)")] bool includeTargets = true)
        {
            var payload = HD2DPlaytestService.Observe(includeTargets);
            cmd.Result.Write(payload);
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Execute an authentic player action in PlayMode (non-blocking for walks/battle animations).", Effect = CommandEffect.Additive)]
        internal static ExitCode PlaytestAct(
            CommandContext cmd,
            [CliArg("action", "Action name: start_prologue|start_castle|advance|choose|skip_opening|walk_to_npc|walk_to_tile|walk_to_portal|walk_to_trigger|interact|shop_buy|shop_sell|shop_close|equip_item|use_item|open_pause|close_pause|save_slot|load_slot|battle_attack|battle_skill|battle_item|battle_run|battle_dismiss|battle_double_speed|return_to_title|clear_console_stats")] string action,
            [CliArg("id", "Target NPC id, item id, or skill id")] int id = -1,
            [CliArg("x", "Target tile X")] int x = -1,
            [CliArg("y", "Target tile Y")] int y = -1,
            [CliArg("index", "Choice index, portal/trigger index, member index, tab index, or bool flag")] int index = -1,
            [CliArg("slot", "Save slot index (0=auto, 1..3=manual)")] int slot = 1,
            [CliArg("target", "Battle target index (enemy or ally index)")] int target = -1,
            [CliArg("sprint", "Hold sprint while walking (default: true)")] bool sprint = true)
        {
            var (success, payload) = HD2DPlaytestService.Act(action, id, x, y, index, slot, target, sprint);
            cmd.Result.Write(payload);
            return success ? ExitCode.Success : ExitCode.Failed;
        }

        [CliGroupCommand(Group, "Reset PlayMode playtest telemetry and optionally start from title, prologue, or castle.", Effect = CommandEffect.Additive)]
        internal static ExitCode PlaytestReset(
            CommandContext cmd,
            [CliArg("start-mode", "Starting point: title|prologue|castle (default: title)")] string startMode = "title")
        {
            var (success, payload) = HD2DPlaytestService.Reset(startMode);
            cmd.Result.Write(payload);
            return success ? ExitCode.Success : ExitCode.Failed;
        }
    }
}
