using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Unity.HD2D;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// Pure Runtime Battle Sandbox Service consumed by RainbowBattleSandboxBridge (Unity Pipeline CLI)
    /// and any future standalone HTTP bridge. Zero Editor dependencies and zero script-eval hacks.
    /// </summary>
    public static class HD2DBattleSandboxService
    {
        private static int _consoleErrorCount;
        private static int _consoleWarningCount;
        private static readonly List<string> RecentErrors = new List<string>();
        private static bool _logHooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InitConsoleHook()
        {
            _consoleErrorCount = 0;
            _consoleWarningCount = 0;
            RecentErrors.Clear();
            if (!_logHooked)
            {
                Application.logMessageReceived += HandleLogMessage;
                _logHooked = true;
            }
        }

        private static void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _consoleErrorCount++;
                if (RecentErrors.Count >= 10) RecentErrors.RemoveAt(0);
                RecentErrors.Add(string.IsNullOrEmpty(condition) ? type.ToString() : condition);
            }
            else if (type == LogType.Warning)
            {
                _consoleWarningCount++;
            }
        }

        public static void ClearConsoleStats()
        {
            _consoleErrorCount = 0;
            _consoleWarningCount = 0;
            RecentErrors.Clear();
        }

        private static HD2DBattleSandboxBootstrap FindSandbox()
        {
            return HD2DBattleSandboxBootstrap.ActiveInstance
                ?? UnityEngine.Object.FindAnyObjectByType<HD2DBattleSandboxBootstrap>();
        }

        public static Dictionary<string, object> ListCatalog(string packId = "rc1")
        {
            var sb = Application.isPlaying ? FindSandbox() : null;
            ContentDatabase db = sb?.CurrentDatabase;
            BattleSandboxPresetCatalog catalog = sb?.Catalog;

            if (db == null || catalog == null)
            {
                string packDir = Path.Combine(Application.streamingAssetsPath, "ContentPacks", string.IsNullOrWhiteSpace(packId) ? "rc1" : packId);
                if (db == null) db = ContentDatabase.LoadFromDirectory(packDir);
                if (catalog == null) catalog = HD2DBattleSandboxBootstrap.LoadPresetsFromFile(Path.Combine(packDir, "battle_sandbox_presets.json"));
            }

            var presets = new List<Dictionary<string, object>>();
            if (catalog?.Presets != null)
            {
                for (int i = 0; i < catalog.Presets.Count; i++)
                {
                    var p = catalog.Presets[i];
                    presets.Add(new Dictionary<string, object>
                    {
                        ["index"] = i,
                        ["id"] = p.Id,
                        ["category"] = p.Category,
                        ["label"] = p.Label,
                        ["bgId"] = p.BgId,
                        ["canRun"] = p.CanRun,
                        ["heroIds"] = p.HeroIds,
                        ["heroLevel"] = p.HeroLevel,
                        ["enemyIds"] = p.EnemyIds,
                    });
                }
            }

            var arenas = new List<Dictionary<string, object>>();
            if (db?.BattleConfig?.Arenas != null)
            {
                foreach (var a in db.BattleConfig.Arenas)
                {
                    arenas.Add(new Dictionary<string, object>
                    {
                        ["id"] = a.Id,
                        ["name"] = a.Name,
                    });
                }
            }

            var heroes = new List<Dictionary<string, object>>();
            var enemies = new List<Dictionary<string, object>>();
            if (db?.Actors != null)
            {
                foreach (var a in db.Actors.Values.OrderBy(x => x.Id))
                {
                    var row = new Dictionary<string, object>
                    {
                        ["id"] = a.Id,
                        ["name"] = a.Name,
                        ["maxHp"] = a.MaxHp,
                        ["isBoss"] = a.IsBoss,
                        ["fighterImgId"] = a.FighterImgId,
                    };
                    if (a.IsPlayable) heroes.Add(row);
                    else enemies.Add(row);
                }
            }

            return new Dictionary<string, object>
            {
                ["ok"] = true,
                ["presetCount"] = presets.Count,
                ["defaultPresetId"] = catalog?.DefaultPresetId ?? "",
                ["presets"] = presets,
                ["arenas"] = arenas,
                ["heroes"] = heroes,
                ["enemyCount"] = enemies.Count,
                ["enemies"] = enemies,
            };
        }

        public static Dictionary<string, object> Observe()
        {
            if (!Application.isPlaying)
            {
                return new Dictionary<string, object>
                {
                    ["playing"] = false,
                    ["mode"] = "NotPlaying",
                    ["sceneName"] = SceneManager.GetActiveScene().name,
                    ["error"] = "Unity Editor is not in PlayMode. Open BattleSandbox.unity and run `unity command editor.playmode start`.",
                };
            }

            var sb = FindSandbox();
            if (sb == null)
            {
                return new Dictionary<string, object>
                {
                    ["playing"] = true,
                    ["mode"] = "NotBattleSandbox",
                    ["sceneName"] = SceneManager.GetActiveScene().name,
                    ["error"] = "HD2DBattleSandboxBootstrap not found in active scene. Run `unity command rc battle_sandbox_open` first.",
                };
            }

            var bp = sb.BattlePresenter;
            var sess = bp?.ActiveSession;
            var stage = sb.BattleStage;
            var db = sb.CurrentDatabase;
            var st = sb.CurrentState;

            string mode = "Idle";
            if (bp != null && bp.IsBattleActive)
            {
                if (bp.IsOutcomeShown) mode = "BattleOutcome";
                else if (bp.IsPlayingAction || !bp.IsWaitingForPlayerInput) mode = "BattleAnimating";
                else mode = "Battle";
            }

            var payload = new Dictionary<string, object>
            {
                ["playing"] = true,
                ["sceneName"] = SceneManager.GetActiveScene().name,
                ["mode"] = mode,
                ["presetId"] = sb.CurrentSpec?.PresetId ?? "",
                ["presetLabel"] = sb.CurrentSpec?.Label ?? "",
                ["presetIndex"] = sb.CurrentPresetIndex,
                ["presetCount"] = sb.Catalog?.Presets?.Count ?? 0,
                ["arenaBgId"] = sb.CurrentArenaBgId,
                ["resolvedArenaId"] = stage != null ? stage.ResolvedArenaId : sb.CurrentArenaBgId,
                ["arenaDimming"] = stage != null ? Math.Round(stage.CurrentArenaDimming, 3) : 0.0,
                ["arenaDimTarget"] = stage != null ? Math.Round(stage.TargetArenaDimming, 3) : 0.0,
                ["vfxPack"] = HD2DBattleVfxSystem.ActiveVfxPackId,
                ["drawerOpen"] = sb.IsDrawerOpen,
                ["overlayVisible"] = sb.IsOverlayVisible,
                ["lastOutcomeSummary"] = sb.LastOutcomeSummary ?? "",
                ["console"] = new Dictionary<string, object>
                {
                    ["errorCount"] = _consoleErrorCount,
                    ["warningCount"] = _consoleWarningCount,
                    ["recentErrors"] = new List<string>(RecentErrors),
                },
            };

            if (sess != null && db != null)
            {
                payload["battle"] = BuildBattleDetails(db, st, bp, sess, stage);
            }

            return payload;
        }

        public static (bool ok, Dictionary<string, object> payload) StartBattle(
            string presetId = "",
            string heroesCsv = "",
            int heroLevel = 0,
            string enemiesCsv = "",
            int bgId = 0,
            string canRunStr = "",
            string fallenHeroesCsv = "",
            int enemyHpOverride = 0,
            bool giveAllItems = true,
            bool grantReviveSkill = false,
            bool reloadPack = true,
            bool? hideUi = null,
            bool? openDrawer = null)
        {
            if (!Application.isPlaying)
                return (false, new Dictionary<string, object> { ["ok"] = false, ["error"] = "Editor is not in PlayMode." });

            var sb = FindSandbox();
            if (sb == null)
                return (false, new Dictionary<string, object> { ["ok"] = false, ["error"] = "BattleSandbox scene is not active. Run `rc battle_sandbox_open` first." });

            if (reloadPack) sb.ReloadPackAndPresets();

            bool hasPreset = !string.IsNullOrWhiteSpace(presetId);
            bool hasCustomOverrides = !string.IsNullOrWhiteSpace(heroesCsv)
                || !string.IsNullOrWhiteSpace(enemiesCsv)
                || heroLevel > 0
                || bgId > 0
                || !string.IsNullOrWhiteSpace(canRunStr)
                || !string.IsNullOrWhiteSpace(fallenHeroesCsv)
                || enemyHpOverride > 0
                || grantReviveSkill;

            if (hasPreset && !hasCustomOverrides)
            {
                if (!sb.StartPresetById(presetId, hideUi, openDrawer))
                {
                    return (false, new Dictionary<string, object>
                    {
                        ["ok"] = false,
                        ["error"] = $"Preset '{presetId}' not found.",
                    });
                }
                var obs = Observe();
                obs["ok"] = true;
                return (true, obs);
            }

            // Build spec from preset base (if supplied) or fresh default, then apply CLI overrides
            BattleSandboxLaunchSpec spec = null;
            if (hasPreset && sb.Catalog?.Presets != null)
            {
                var found = sb.Catalog.Presets.Find(p => string.Equals(p.Id, presetId.Trim(), StringComparison.OrdinalIgnoreCase));
                if (found != null) spec = found.ToLaunchSpec();
            }
            if (spec == null) spec = new BattleSandboxLaunchSpec();

            if (!string.IsNullOrWhiteSpace(heroesCsv))
            {
                var parsed = ParseIntCsv(heroesCsv);
                if (parsed.Count > 0) spec.HeroIds = parsed;
            }
            if (!string.IsNullOrWhiteSpace(enemiesCsv))
            {
                var parsed = ParseIntCsv(enemiesCsv);
                if (parsed.Count > 0) spec.EnemyIds = parsed;
            }
            if (heroLevel > 0) spec.HeroLevel = Mathf.Clamp(heroLevel, 1, 28);
            if (bgId > 0) spec.BgId = bgId;
            if (!string.IsNullOrWhiteSpace(canRunStr) && bool.TryParse(canRunStr.Trim(), out bool parsedCanRun))
                spec.CanRun = parsedCanRun;
            if (!string.IsNullOrWhiteSpace(fallenHeroesCsv))
                spec.FallenHeroIndices = ParseIntCsv(fallenHeroesCsv);
            if (enemyHpOverride > 0) spec.EnemyHpOverride = enemyHpOverride;
            spec.GiveAllBattleItems = giveAllItems;
            if (grantReviveSkill) spec.GrantReviveSkillToAll = true;

            if (!hasPreset)
                spec.Label = $"CLI · {spec.HeroIds.Count}v{spec.EnemyIds.Count} (bg={spec.BgId})";

            sb.StartCustomBattle(spec, isPresetLaunch: false);
            if (hideUi.HasValue) sb.SetOverlayVisible(!hideUi.Value);
            if (openDrawer.HasValue) sb.SetDrawerOpen(openDrawer.Value);

            var result = Observe();
            result["ok"] = true;
            return (true, result);
        }

        public static (bool ok, Dictionary<string, object> payload) Act(string action, int id = -1, int target = -1)
        {
            if (!Application.isPlaying)
                return (false, new Dictionary<string, object> { ["ok"] = false, ["error"] = "Editor is not in PlayMode." });

            var sb = FindSandbox();
            if (sb == null)
                return (false, new Dictionary<string, object> { ["ok"] = false, ["error"] = "BattleSandbox scene is not active." });

            string act = (action ?? "").Trim().ToLowerInvariant();
            var bp = sb.BattlePresenter;
            bool ok = true;
            string msg = "";

            switch (act)
            {
                case "attack":
                case "battle_attack":
                    ok = bp != null && bp.SubmitPlaytestBattleAction(ActionKind.Attack, 0, target, out msg);
                    break;

                case "skill":
                case "battle_skill":
                    ok = bp != null && bp.SubmitPlaytestBattleAction(ActionKind.Skill, id, target, out msg);
                    break;

                case "item":
                case "battle_item":
                    ok = bp != null && bp.SubmitPlaytestBattleAction(ActionKind.Item, id, target, out msg);
                    break;

                case "run":
                case "battle_run":
                    ok = bp != null && bp.SubmitPlaytestBattleAction(ActionKind.Run, 0, 0, out msg);
                    break;

                case "dismiss":
                case "battle_dismiss":
                    ok = bp != null && bp.DismissOutcomeForPlaytest();
                    msg = ok ? "已关闭结算弹窗" : "当前未显示结算弹窗";
                    break;

                case "double_speed":
                case "battle_double_speed":
                    if (bp != null)
                    {
                        bool nextSpd = id >= 0 ? id != 0 : !bp.IsDoubleSpeed;
                        bp.SetDoubleSpeed(nextSpd);
                        msg = nextSpd ? "已开启 2× 倍速" : "已恢复 1× 原速";
                    }
                    else { ok = false; msg = "BattlePresenter 不可用"; }
                    break;

                case "replay":
                    ok = sb.ReplayCurrentBattle();
                    msg = "已重开本场战斗";
                    break;

                case "next":
                    ok = sb.StartNextPreset();
                    msg = ok ? $"已切至下一场预设：{sb.CurrentSpec?.Label}" : "没有可用预设";
                    break;

                case "prev":
                    ok = sb.StartPrevPreset();
                    msg = ok ? $"已切至上一场预设：{sb.CurrentSpec?.Label}" : "没有可用预设";
                    break;

                case "open_drawer":
                    sb.SetOverlayVisible(true);
                    sb.SetDrawerOpen(true);
                    msg = "已展开配阵控制台";
                    break;

                case "open_presets":
                    sb.SetOverlayVisible(true);
                    sb.SetDrawerOpen(true);
                    sb.SetDrawerTab(0);
                    msg = "已展开预设场次面板";
                    break;

                case "open_custom":
                    sb.SetOverlayVisible(true);
                    sb.SetDrawerOpen(true);
                    sb.SetDrawerTab(1);
                    msg = "已展开自由配阵器面板";
                    break;

                case "close_drawer":
                    sb.SetDrawerOpen(false);
                    msg = "已收起配阵控制台";
                    break;

                case "hide_ui":
                    sb.SetOverlayVisible(false);
                    msg = "已隐藏模拟器叠加 UI（纯净模式）";
                    break;

                case "show_ui":
                    sb.SetOverlayVisible(true);
                    msg = "已恢复模拟器叠加 UI";
                    break;

                case "clear_console_stats":
                    ClearConsoleStats();
                    msg = "已重置控制台计数";
                    break;

                case "hud_open_skill":
                    if (bp?.Hud != null) { bp.Hud.OpenSkillDrawer(); msg = "已展开技能抽屉"; }
                    else { ok = false; msg = "BattleHud 不可用"; }
                    break;

                case "hud_open_item":
                    if (bp?.Hud != null) { bp.Hud.OpenItemDrawer(); msg = "已展开物品抽屉"; }
                    else { ok = false; msg = "BattleHud 不可用"; }
                    break;

                case "hud_close_sub":
                    if (bp?.Hud != null) { bp.Hud.CancelCurrentLayer(true); msg = "已返回上一级菜单"; }
                    else { ok = false; msg = "BattleHud 不可用"; }
                    break;

                case "hud_nav_down":
                    if (bp?.Hud != null) { bp.Hud.MoveCursorVertical(1); msg = "光标下移"; }
                    else { ok = false; msg = "BattleHud 不可用"; }
                    break;

                case "hud_nav_up":
                    if (bp?.Hud != null) { bp.Hud.MoveCursorVertical(-1); msg = "光标上移"; }
                    else { ok = false; msg = "BattleHud 不可用"; }
                    break;

                case "hud_confirm":
                    if (bp?.Hud != null) { bp.Hud.ConfirmFocusedSelection(); msg = "已确认当前焦点项"; }
                    else { ok = false; msg = "BattleHud 不可用"; }
                    break;

                case "hud_input_mode":
                    if (bp?.Hud != null)
                    {
                        if (id < 0)
                        {
                            bp.Hud.SetSimulatedInputMode(null);
                            msg = "已恢复自动设备探测";
                        }
                        else
                        {
                            var mode = (RainbowEngine.Unity.UI.BattleInputMode)Mathf.Clamp(id, 0, 2);
                            bp.Hud.SetSimulatedInputMode(mode);
                            msg = $"已切换模拟输入设备为 {mode}";
                        }
                    }
                    else { ok = false; msg = "BattleHud 不可用"; }
                    break;

                case "hud_safe_area":
                    if (id > 0)
                    {
                        // Simulate typical 19.5:9 / notched landscape mobile SafeArea (left/right notch + bottom gesture bar)
                        RainbowEngine.Unity.UI.HD2DSafeAreaFitter.SimulatedNormalizedSafeArea = new Rect(0.05f, 0.045f, 0.90f, 0.955f);
                        msg = "已开启移动端刘海屏 SafeArea 模拟 (5%左右安全区 + 4.5%底部手势区)";
                    }
                    else
                    {
                        RainbowEngine.Unity.UI.HD2DSafeAreaFitter.SimulatedNormalizedSafeArea = null;
                        msg = "已关闭 SafeArea 模拟，恢复全屏桌面视口";
                    }
                    break;

                default:
                    ok = false;
                    msg = $"不支持的 sandbox 动作: {action}";
                    break;
            }

            var obs = Observe();
            obs["ok"] = ok;
            obs["action"] = act;
            obs["message"] = msg;
            return (ok, obs);
        }

        /// <summary>
        /// Live stage/atmosphere/VFX readability inspection hook for agents and developers:
        /// adjust arena dimming (0..0.82), trigger a preview elemental VFX + NeoPixel pulse light on enemy #0,
        /// or quickly swap the active arena bgId (1, 2, 3, 6, 7) without altering party/enemies.
        /// </summary>
        public static (bool ok, Dictionary<string, object> payload) Tweak(
            float dim = -1f,
            string vfxKey = "",
            int bgId = 0,
            int targetEnemyIndex = 0,
            string vfxPack = "",
            bool onHero = false,
            string heroPose = "",
            int heroIndex = 0)
        {
            if (!Application.isPlaying)
                return (false, new Dictionary<string, object> { ["ok"] = false, ["error"] = "Editor is not in PlayMode." });

            var sb = FindSandbox();
            if (sb == null)
                return (false, new Dictionary<string, object> { ["ok"] = false, ["error"] = "BattleSandbox scene is not active." });

            var actions = new List<string>();
            if (!string.IsNullOrWhiteSpace(vfxPack))
            {
                HD2DBattleVfxSystem.ActiveVfxPackId = vfxPack.Trim().ToLowerInvariant();
                actions.Add($"vfxPack={HD2DBattleVfxSystem.ActiveVfxPackId}");
            }
            if (bgId > 0 && sb.CurrentSpec != null)
            {
                sb.CurrentSpec.BgId = bgId;
                sb.StartCustomBattle(sb.CurrentSpec, isPresetLaunch: false);
                actions.Add($"arenaBg={bgId}");
            }

            var stage = sb.BattleStage;
            if (dim >= 0f && stage != null)
            {
                stage.SetArenaDimming(dim);
                actions.Add($"dim={Mathf.Clamp(dim, 0f, 0.82f):0.00}");
            }

            if (!string.IsNullOrWhiteSpace(heroPose) && stage != null && stage.HeroViews != null && stage.HeroViews.Count > 0)
            {
                if (Enum.TryParse<HeroBattlePose>(heroPose.Trim(), true, out var parsedPose))
                {
                    if (heroIndex < 0)
                    {
                        for (int i = 0; i < stage.HeroViews.Count; i++)
                            stage.HeroViews[i]?.SetBattlePose(parsedPose);
                        actions.Add($"heroPose={parsedPose}@all");
                    }
                    else
                    {
                        int hi = Mathf.Clamp(heroIndex, 0, stage.HeroViews.Count - 1);
                        stage.HeroViews[hi]?.SetBattlePose(parsedPose);
                        actions.Add($"heroPose={parsedPose}@hero[{hi}]");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(vfxKey) && !string.Equals(vfxKey.Trim(), "none", StringComparison.OrdinalIgnoreCase))
            {
                var vfx = sb.BattleVfx;
                var list = onHero ? stage?.HeroViews : stage?.EnemyViews;
                if (vfx != null && stage != null && list != null && list.Count > 0)
                {
                    int idx = Mathf.Clamp(targetEnemyIndex, 0, list.Count - 1);
                    var tv = list[idx];
                    string rawKey = vfxKey.Trim().ToLowerInvariant();
                    string key = rawKey switch
                    {
                        "lightning" or "bolt" => "thunder",
                        "flame" or "inferno" => "fire_pillar",
                        "void" or "shadow" => "dark",
                        "frost" or "blizzard" => "ice",
                        _ => rawKey,
                    };
                    vfx.InvalidateCache(key);
                    if (!onHero && stage.HeroViews != null && stage.HeroViews.Count > 0)
                    {
                        int casterIdx = heroIndex >= 0
                            ? Mathf.Clamp(heroIndex, 0, stage.HeroViews.Count - 1)
                            : (stage.HeroViews.Count > 1 ? 1 : 0);
                        var casterView = stage.HeroViews[casterIdx];
                        if (casterView != null) vfx.SetActiveCasterCenter(casterView.CenterWorldPos);
                    }
                    Color pulseCol = HD2DBattleVfxSystem.GetAccentColorForKey(key);
                    vfx.PlayEffectByKey(key, tv.FootWorldPos, tv.CenterWorldPos, false, 1.08f, 1.0f, tv.BillboardHeight);
                    stage.PulseVfxLight(tv.CenterWorldPos, pulseCol, 15f, 8.5f, 0.95f);
                    actions.Add($"vfx={key}@{(onHero ? "hero" : "enemy")}[{idx}]");
                }
            }

            var obs = Observe();
            obs["ok"] = true;
            obs["applied"] = string.Join(", ", actions);
            return (true, obs);
        }

        private static Dictionary<string, object> BuildBattleDetails(
            ContentDatabase db,
            RainbowEngine.Core.State.GameState state,
            HD2DBattlePresenter bp,
            BattleSession sess,
            HD2DBattleStage stage)
        {
            var enemies = new List<Dictionary<string, object>>();
            for (int i = 0; i < sess.Enemies.Count; i++)
            {
                var e = sess.Enemies[i];
                var def = db.GetActor(e.ActorId);
                float bh = (stage != null && stage.EnemyViews != null && i < stage.EnemyViews.Count && stage.EnemyViews[i] != null)
                    ? stage.EnemyViews[i].BillboardHeight
                    : 0f;

                int peekSkill = 0;
                if (e.IsActive && e.SkillsOrAi != null && e.SkillsOrAi.Count > 0)
                {
                    int cand = e.SkillsOrAi[e.AiCycleIndex % e.SkillsOrAi.Count];
                    var candDef = cand > 0 ? db.GetItem(cand) : null;
                    if (candDef != null && e.Mp >= candDef.MpCost) peekSkill = cand;
                }

                var row = new Dictionary<string, object>
                {
                    ["index"] = i,
                    ["actorId"] = e.ActorId,
                    ["name"] = e.Name,
                    ["isBoss"] = def?.IsBoss ?? false,
                    ["hp"] = e.Hp,
                    ["maxHp"] = e.MaxHp,
                    ["mp"] = e.Mp,
                    ["alive"] = e.IsActive,
                    ["billboardHeight"] = Math.Round(bh, 2),
                    ["peekNextSkillId"] = peekSkill,
                };

                // Optional forward-compatible presentation metadata (populated automatically once PR #52 merges)
                string bossTier = ReadOptionalStringField(def, "BossTier");
                string bossTitle = ReadOptionalStringField(def, "BossTitle");
                if (!string.IsNullOrEmpty(bossTier)) row["bossTier"] = bossTier;
                if (!string.IsNullOrEmpty(bossTitle)) row["bossTitle"] = bossTitle;

                enemies.Add(row);
            }

            var heroes = new List<Dictionary<string, object>>();
            for (int i = 0; i < sess.Heroes.Count; i++)
            {
                var h = sess.Heroes[i];
                heroes.Add(new Dictionary<string, object>
                {
                    ["index"] = i,
                    ["actorId"] = h.ActorId,
                    ["name"] = h.Name,
                    ["level"] = h.SourceHero != null ? h.SourceHero.Level : 1,
                    ["hp"] = h.Hp,
                    ["maxHp"] = h.MaxHp,
                    ["mp"] = h.Mp,
                    ["maxMp"] = h.MaxMp,
                    ["atk"] = h.EffectiveAtk,
                    ["def"] = h.EffectiveDef,
                    ["spd"] = h.EffectiveSpd,
                    ["alive"] = h.IsAlive,
                    ["actionScore"] = h.ActionScore,
                });
            }

            var usableSkills = new List<Dictionary<string, object>>();
            var usableItems = new List<Dictionary<string, object>>();
            var wh = sess.WaitingHero;
            if (wh != null)
            {
                var skills = wh.SourceHero?.KnownSkills ?? wh.SkillsOrAi;
                if (skills != null)
                {
                    foreach (int sid in skills)
                    {
                        var sk = db.GetItem(sid);
                        if (sk == null || wh.Mp < sk.MpCost) continue;
                        usableSkills.Add(new Dictionary<string, object>
                        {
                            ["id"] = sk.Id,
                            ["name"] = sk.Name,
                            ["mpCost"] = sk.MpCost,
                            ["power"] = sk.Power,
                            ["scope"] = sk.ResolveTargetScope(),
                            ["kind"] = sk.ResolveEffectKind(),
                        });
                    }
                }
                if (state?.Inventory != null)
                {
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
                            ["scope"] = it.ResolveTargetScope(),
                            ["kind"] = it.ResolveEffectKind(),
                        });
                    }
                }
            }

            var battleInfo = new Dictionary<string, object>
            {
                ["turn"] = sess.TurnNumber,
                ["canRun"] = sess.CanRun,
                ["outcome"] = sess.Outcome.ToString(),
                ["outcomeShown"] = bp.IsOutcomeShown,
                ["doubleSpeed"] = bp.IsDoubleSpeed,
                ["waitingHeroIdx"] = wh != null ? wh.Index : -1,
                ["waitingHeroName"] = wh != null ? wh.Name : "",
                ["enemies"] = enemies,
                ["heroes"] = heroes,
                ["usableSkills"] = usableSkills,
                ["usableItems"] = usableItems,
            };

            if (sess.Reward != null)
            {
                battleInfo["reward"] = new Dictionary<string, object>
                {
                    ["totalExp"] = sess.Reward.TotalExp,
                    ["totalGold"] = sess.Reward.TotalGold,
                    ["droppedItemIds"] = sess.Reward.DroppedItemIds,
                    ["levelUpMessages"] = sess.Reward.LevelUpMessages,
                };
            }

            return battleInfo;
        }

        private static string ReadOptionalStringField(object obj, string fieldName)
        {
            if (obj == null) return "";
            var f = obj.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
            return f != null ? (f.GetValue(obj) as string ?? "") : "";
        }

        private static List<int> ParseIntCsv(string csv)
        {
            var list = new List<int>();
            if (string.IsNullOrWhiteSpace(csv)) return list;
            foreach (string part in csv.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(part.Trim(), out int v)) list.Add(v);
            }
            return list;
        }
    }
}
