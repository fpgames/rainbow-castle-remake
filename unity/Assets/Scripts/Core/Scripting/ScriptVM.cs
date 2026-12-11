using System;
using System.Collections.Generic;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.State;

namespace RainbowEngine.Core.Scripting
{
    public enum ScriptYieldKind
    {
        Completed,
        Say,
        BlackNarration,
        Info,
        Choose,
        Fight,
        Shop,
        SceneTransition,
        PlaySound,
        StopSound,
        Backward,
        HideNpc,
        CameraOrStageCue,
        SetFilmBars,
        Delay,
        SpawnCutsceneSprite,
        MoveActor,
        SetActorVisible,
        RunSerialPath,
        SetCameraTarget,
        PanCameraToTile,
        SetPlayerSprite,
        StageTransition,
    }

    public readonly struct SerialStep
    {
        public readonly string Op;
        public readonly int Arg;

        public SerialStep(string op, int arg = 0)
        {
            Op = op;
            Arg = arg;
        }
    }

    public sealed class ScriptYield
    {
        public ScriptYieldKind Kind;
        public int SpeakerId;
        public string SpeakerName;
        public string Text;
        public string[] ChoiceOptions;
        public bool FightCanRun;
        public bool FightLoseGameOver;
        public int FightBgId;
        public int[] FightEnemyIds;
        public int ShopMode;
        public int[] ShopItemIds;
        public int TargetSceneId;
        public int TargetX;
        public int TargetY;
        public int TargetDir;
        public string SoundFile;
        public int SoundLoop;
        public int NpcId;
        public string RawCommand;

        // Cutscene choreography payloads (Issue #16: 1:1 ad.java + i.java)
        public bool BoolFlag;
        public int DelayFrames;
        public int CutsceneSpriteId;
        public string SpriteAnimType;
        public int SpritePixelW;
        public int SpritePixelH;
        public int SpriteSpeedLevel;
        public int SerialId;
        public List<SerialStep> SerialSteps;
        public bool SerialBlocksScript;
        public int StageId;
        public int StageSubId;
    }

    /// <summary>
    /// Engine-agnostic bytecode VM executing Rainbow Castle's 33 script opcodes
    /// (plus forward-compatible HD-2D cutscene directives).
    /// Yields UI/Scene/Battle actions to the host layer and resumes cleanly with results.
    /// </summary>
    public sealed class ScriptVM
    {
        private sealed class Frame
        {
            public readonly List<List<string>> Commands;
            public int Pc;
            public Frame(List<List<string>> commands) { Commands = commands ?? new List<List<string>>(); Pc = 0; }
        }

        private readonly ContentDatabase _db;
        private readonly GameState _state;
        private readonly SceneDef _sceneContext;
        private readonly bool _emitCutsceneCues;
        private readonly Stack<Frame> _callStack = new Stack<Frame>();
        private readonly HashSet<int> _hiddenNpcs = new HashSet<int>();
        private readonly Dictionary<int, List<SerialStep>> _serialPaths;

        public bool IsRunning => _callStack.Count > 0;
        public IReadOnlyCollection<int> HiddenNpcs => _hiddenNpcs;

        public ScriptVM(
            ContentDatabase db,
            GameState state,
            SceneDef sceneContext = null,
            bool emitCutsceneCues = false,
            Dictionary<int, List<SerialStep>> sharedSerialPaths = null)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _sceneContext = sceneContext;
            _emitCutsceneCues = emitCutsceneCues;
            _serialPaths = sharedSerialPaths ?? new Dictionary<int, List<SerialStep>>();
        }

        public static List<SerialStep> ParseSerialPath(string raw)
        {
            var steps = new List<SerialStep>();
            if (string.IsNullOrWhiteSpace(raw)) return steps;
            var parts = raw.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                var tok = parts[i].Trim();
                if (tok.Length == 0) continue;
                var kv = tok.Split(',');
                string op = kv[0].Trim().ToLowerInvariant();
                int arg = (kv.Length > 1 && int.TryParse(kv[1].Trim(), out var v)) ? v : 0;
                steps.Add(new SerialStep(op, arg));
            }
            return steps;
        }

        private static bool SerialHasPause(List<SerialStep> steps)
        {
            if (steps == null) return false;
            for (int i = 0; i < steps.Count; i++)
            {
                if (steps[i].Op == "pause") return true;
            }
            return false;
        }

        public void Load(List<List<string>> commands)
        {
            _callStack.Clear();
            if (commands != null && commands.Count > 0)
            {
                _callStack.Push(new Frame(commands));
            }
        }

        public void ProvideChoiceResult(int choiceIndex) => _state.LastChoiceIndex = choiceIndex;
        public void ProvideBattleResult(bool playerWon) => _state.LastBattleResult = playerWon ? 1 : 0;

        /// <summary>
        /// Advances execution until the next host-facing yield (Say, Choose, Fight, SceneTransition, etc.)
        /// or until the script terminates (ScriptYieldKind.Completed).
        /// </summary>
        public ScriptYield Step()
        {
            while (_callStack.Count > 0)
            {
                var frame = _callStack.Peek();
                if (frame.Pc >= frame.Commands.Count)
                {
                    _callStack.Pop();
                    continue;
                }

                var cmd = frame.Commands[frame.Pc++];
                if (cmd == null || cmd.Count == 0) continue;

                var op = cmd[0];
                switch (op)
                {
                    case "if":
                    {
                        var expr = cmd.Count > 1 ? cmd[1] : "";
                        bool cond = ScriptConditionEvaluator.Evaluate(expr, _state);
                        if (!cond)
                        {
                            JumpToMatchingElseOrEnd(frame);
                        }
                        break;
                    }
                    case "else":
                    {
                        // Reached else after executing the true branch -> skip to matching end
                        JumpToMatchingEnd(frame);
                        break;
                    }
                    case "end":
                        break;

                    case "halt":
                    case "return":
                        _callStack.Clear();
                        return new ScriptYield { Kind = ScriptYieldKind.Completed };

                    case "trigger":
                    {
                        if (cmd.Count >= 2 && int.TryParse(cmd[1], out var flagId))
                        {
                            _state.SetFlag(flagId, true);
                            var fdef = _db.GetFlag(flagId);
                            if (fdef != null && fdef.Commands != null && fdef.Commands.Count > 0)
                            {
                                _callStack.Push(new Frame(fdef.Commands));
                            }
                        }
                        break;
                    }

                    case "clearevent":
                    {
                        if (cmd.Count >= 2 && int.TryParse(cmd[1], out var flagId))
                        {
                            _state.SetFlag(flagId, false);
                        }
                        break;
                    }

                    case "item":
                    case "aitem":
                    {
                        if (cmd.Count >= 2 && int.TryParse(cmd[1], out var itemId))
                        {
                            int delta = (cmd.Count >= 3 && int.TryParse(cmd[2], out var d)) ? d : 1;
                            _state.AddItem(itemId, delta);
                        }
                        break;
                    }

                    case "ritem":
                    {
                        if (cmd.Count >= 2 && int.TryParse(cmd[1], out var itemId))
                        {
                            int delta = (cmd.Count >= 3 && int.TryParse(cmd[2], out var d)) ? Math.Abs(d) : 1;
                            _state.AddItem(itemId, -delta);
                        }
                        break;
                    }

                    case "money":
                    {
                        if (cmd.Count >= 2 && int.TryParse(cmd[1], out var delta))
                        {
                            _state.Gold = Math.Max(0, _state.Gold + delta);
                        }
                        break;
                    }

                    case "aplayer":
                    {
                        if (cmd.Count >= 2 && int.TryParse(cmd[1], out var actorId))
                        {
                            var actor = _db.GetActor(actorId);
                            if (actor != null && !_state.Party.Exists(m => m.ActorId == actorId))
                            {
                                _state.Party.Add(PartyMemberState.FromActorDef(actor));
                            }
                        }
                        break;
                    }

                    case "rplayer":
                    case "dplayer":
                    case "fplayer":
                    {
                        if (cmd.Count >= 2 && int.TryParse(cmd[1], out var actorId))
                        {
                            _state.Party.RemoveAll(m => m.ActorId == actorId);
                        }
                        break;
                    }

                    case "splayer":
                    {
                        // Original ad.java: switches player's overworld sprite ("sprite_" + arg)
                        if (cmd.Count >= 2 && int.TryParse(cmd[1], out var spId))
                        {
                            _state.PlayerSpriteId = spId;
                            var idx = _state.Party.FindIndex(m => m.ActorId == spId);
                            if (idx > 0)
                            {
                                var m = _state.Party[idx];
                                _state.Party.RemoveAt(idx);
                                _state.Party.Insert(0, m);
                            }
                            if (_emitCutsceneCues)
                            {
                                return new ScriptYield
                                {
                                    Kind = ScriptYieldKind.SetPlayerSprite,
                                    CutsceneSpriteId = spId,
                                };
                            }
                        }
                        break;
                    }

                    case "heal":
                    case "rest":
                    {
                        foreach (var m in _state.Party)
                        {
                            m.CurrentHp = m.MaxHp;
                            m.CurrentMp = m.MaxMp;
                        }
                        break;
                    }

                    case "dsprite":
                    {
                        if (cmd.Count >= 2 && int.TryParse(cmd[1], out var npcId))
                        {
                            _hiddenNpcs.Add(npcId);
                            return new ScriptYield { Kind = ScriptYieldKind.HideNpc, NpcId = npcId };
                        }
                        break;
                    }

                    case "say":
                    {
                        int spId = (cmd.Count >= 2 && int.TryParse(cmd[1], out var s)) ? s : -1;
                        string text = cmd.Count >= 3 ? cmd[2] : "";
                        if (spId == -1 && string.IsNullOrWhiteSpace(text)) break;
                        return new ScriptYield
                        {
                            Kind = ScriptYieldKind.Say,
                            SpeakerId = spId,
                            SpeakerName = ResolveSpeakerName(spId),
                            Text = text,
                        };
                    }

                    case "black":
                    {
                        int frames = (cmd.Count > 1 && int.TryParse(cmd[1], out var bf)) ? bf : 20;
                        string text = ExtractBlackText(cmd);
                        if (string.IsNullOrEmpty(text)) break;
                        // Collapse 1..2 frame horizontal spacing animation duplicates (e.g. SC1077's 8 sliding "——完" frames)
                        // when the immediately following black card renders the exact same trimmed multi-line text.
                        if (frames <= 2 && frame.Pc < frame.Commands.Count)
                        {
                            var nextCmd = frame.Commands[frame.Pc];
                            if (nextCmd != null && nextCmd.Count >= 2 &&
                                string.Equals(nextCmd[0], "black", StringComparison.OrdinalIgnoreCase) &&
                                string.Equals(ExtractBlackText(nextCmd), text, StringComparison.Ordinal))
                            {
                                break;
                            }
                        }
                        return new ScriptYield
                        {
                            Kind = ScriptYieldKind.BlackNarration,
                            Text = text,
                            DelayFrames = frames,
                        };
                    }

                    case "info":
                    {
                        string text = cmd.Count >= 2 ? cmd[1] : "";
                        return new ScriptYield
                        {
                            Kind = ScriptYieldKind.Info,
                            SpeakerId = -1,
                            SpeakerName = "旁白",
                            Text = text,
                        };
                    }

                    case "choose":
                    {
                        int spId = (cmd.Count >= 2 && int.TryParse(cmd[1], out var s)) ? s : 0;
                        string prompt = cmd.Count >= 3 ? cmd[2] : "";
                        string rawOpts = cmd.Count >= 4 ? cmd[3] : "";
                        var opts = rawOpts.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                        return new ScriptYield
                        {
                            Kind = ScriptYieldKind.Choose,
                            SpeakerId = spId,
                            SpeakerName = ResolveSpeakerName(spId),
                            Text = prompt,
                            ChoiceOptions = opts,
                        };
                    }

                    case "fight":
                    {
                        bool canRun = cmd.Count > 1 && cmd[1] == "1";
                        // Authentic 1:1 original j.java:215 (this.a.m == 0 exempts must-lose story fights;
                        // non-zero values such as "1" and boss "8" in SC1009/SC1023 trigger Game Over on wipe)
                        bool loseGo = cmd.Count > 2 && !string.Equals(cmd[2], "0", StringComparison.Ordinal);
                        int bgId = (cmd.Count > 3 && int.TryParse(cmd[3], out var bg)) ? bg : 0;
                        int count = (cmd.Count > 4 && int.TryParse(cmd[4], out var cnt)) ? cnt : 0;
                        var enemies = new int[count];
                        for (int i = 0; i < count && (5 + i) < cmd.Count; i++)
                        {
                            int.TryParse(cmd[5 + i], out enemies[i]);
                        }
                        return new ScriptYield
                        {
                            Kind = ScriptYieldKind.Fight,
                            FightCanRun = canRun,
                            FightLoseGameOver = loseGo,
                            FightBgId = bgId,
                            FightEnemyIds = enemies,
                        };
                    }

                    case "shop":
                    {
                        int mode = (cmd.Count > 1 && int.TryParse(cmd[1], out var m)) ? m : 0;
                        var goods = new List<int>();
                        for (int i = 2; i < cmd.Count; i++)
                        {
                            if (int.TryParse(cmd[i], out var gid)) goods.Add(gid);
                        }
                        return new ScriptYield
                        {
                            Kind = ScriptYieldKind.Shop,
                            ShopMode = mode,
                            ShopItemIds = goods.ToArray(),
                        };
                    }

                    case "scene":
                    {
                        int tsid = (cmd.Count > 1 && int.TryParse(cmd[1], out var sid)) ? sid : 0;
                        int tx = (cmd.Count > 2 && int.TryParse(cmd[2], out var x)) ? x : 0;
                        int ty = (cmd.Count > 3 && int.TryParse(cmd[3], out var y)) ? y : 0;
                        int tdir = (cmd.Count > 4 && int.TryParse(cmd[4], out var d)) ? d : 0;
                        _state.CurrentSceneId = tsid;
                        _state.PlayerX = tx;
                        _state.PlayerY = ty;
                        _state.PlayerDir = tdir;
                        return new ScriptYield
                        {
                            Kind = ScriptYieldKind.SceneTransition,
                            TargetSceneId = tsid,
                            TargetX = tx,
                            TargetY = ty,
                            TargetDir = tdir,
                        };
                    }

                    case "equip":
                    {
                        int pid = (cmd.Count > 1 && int.TryParse(cmd[1], out var p)) ? p : 0;
                        int itemId = (cmd.Count > 2 && int.TryParse(cmd[2], out var iid)) ? iid : 0;
                        var member = _state.Party.Find(m => m.ActorId == pid) ?? (_state.Party.Count > 0 && pid == 0 ? _state.Party[0] : null);
                        var eq = _db.GetItem(itemId);
                        if (member != null && eq != null && eq.IsEquipment && member.CanEquip(eq))
                        {
                            int slot = eq.Type - 10;
                            int oldId = member.EquippedItems != null && member.EquippedItems.TryGetValue(slot, out var prev) ? prev : 0;
                            if (member.EquipItem(eq, _db.Items))
                            {
                                // Consume 1 copy from inventory (prevents phantom starter-gear duplication vs original ad.java)
                                if (_state.GetItemCount(itemId) > 0) _state.AddItem(itemId, -1);
                                if (oldId > 0 && oldId != itemId) _state.AddItem(oldId, 1);
                            }
                        }
                        break;
                    }

                    case "magic":
                    {
                        int pid = (cmd.Count > 1 && int.TryParse(cmd[1], out var p)) ? p : 0;
                        int skillId = (cmd.Count > 2 && int.TryParse(cmd[2], out var sid)) ? sid : 0;
                        var member = _state.Party.Find(m => m.ActorId == pid) ?? (_state.Party.Count > 0 && pid == 0 ? _state.Party[0] : null);
                        if (member != null && skillId > 0 && !member.KnownSkills.Contains(skillId))
                            member.KnownSkills.Add(skillId);
                        break;
                    }

                    case "state":
                    {
                        int hpArg = (cmd.Count > 1 && int.TryParse(cmd[1], out var h)) ? h : -1;
                        int mpArg = (cmd.Count > 2 && int.TryParse(cmd[2], out var m)) ? m : -1;
                        foreach (var pm in _state.Party)
                        {
                            pm.RecalculateEffectiveStats(_db.Items);
                            pm.CurrentHp = hpArg < 0 ? pm.MaxHp : Math.Max(0, Math.Min(pm.MaxHp, hpArg));
                            pm.CurrentMp = mpArg < 0 ? pm.MaxMp : Math.Max(0, Math.Min(pm.MaxMp, mpArg));
                        }
                        break;
                    }

                    case "psound":
                    {
                        string file = cmd.Count > 1 ? cmd[1] : "";
                        int loop = (cmd.Count > 2 && int.TryParse(cmd[2], out var lp)) ? lp : 1;
                        return new ScriptYield
                        {
                            Kind = ScriptYieldKind.PlaySound,
                            SoundFile = file,
                            SoundLoop = loop,
                        };
                    }

                    case "ssound":
                        return new ScriptYield { Kind = ScriptYieldKind.StopSound };

                    case "backward":
                        return new ScriptYield { Kind = ScriptYieldKind.Backward };

                    case "cserial":
                    {
                        if (cmd.Count >= 3 && int.TryParse(cmd[1], out var sid))
                        {
                            _serialPaths[sid] = ParseSerialPath(cmd[2]);
                        }
                        break;
                    }

                    case "sserial":
                    {
                        if (_emitCutsceneCues && cmd.Count >= 3 &&
                            int.TryParse(cmd[1], out var actorId) &&
                            int.TryParse(cmd[2], out var sid) &&
                            _serialPaths.TryGetValue(sid, out var steps) &&
                            steps.Count > 0)
                        {
                            return new ScriptYield
                            {
                                Kind = ScriptYieldKind.RunSerialPath,
                                NpcId = actorId,
                                SerialId = sid,
                                SerialSteps = new List<SerialStep>(steps),
                                SerialBlocksScript = SerialHasPause(steps),
                            };
                        }
                        break;
                    }

                    case "csprite":
                    {
                        if (_emitCutsceneCues && cmd.Count >= 11)
                        {
                            int npcId = int.TryParse(cmd[1], out var nid) ? nid : 0;
                            string spName = cmd[2];
                            int tx = int.TryParse(cmd[3], out var x) ? x : 0;
                            int ty = int.TryParse(cmd[4], out var y) ? y : 0;
                            int dir = int.TryParse(cmd[5], out var d) ? d : 2;
                            int spdLvl = (cmd.Count > 7 && int.TryParse(cmd[7], out var sl)) ? sl : 1;
                            string anim = cmd[9];
                            int spId = int.TryParse(cmd[10], out var spriteNum) ? spriteNum : 1;
                            string ctrl = cmd.Count > 11 ? cmd[11] : "still";
                            int serialId = (cmd.Count > 12 && int.TryParse(cmd[12], out var srid)) ? srid : 0;
                            int pw = (cmd.Count > 15 && int.TryParse(cmd[15], out var w)) ? w : 16;
                            int ph = (cmd.Count > 16 && int.TryParse(cmd[16], out var h)) ? h : 24;
                            List<SerialStep> attachedSteps = null;
                            if (ctrl == "serial" && serialId > 0 && _serialPaths.TryGetValue(serialId, out var stored))
                            {
                                attachedSteps = new List<SerialStep>(stored);
                            }
                            return new ScriptYield
                            {
                                Kind = ScriptYieldKind.SpawnCutsceneSprite,
                                NpcId = npcId,
                                SpeakerName = spName,
                                TargetX = tx,
                                TargetY = ty,
                                TargetDir = dir,
                                SpriteSpeedLevel = spdLvl,
                                SpriteAnimType = anim,
                                CutsceneSpriteId = spId,
                                SerialId = serialId,
                                SerialSteps = attachedSteps,
                                SerialBlocksScript = SerialHasPause(attachedSteps),
                                SpritePixelW = pw,
                                SpritePixelH = ph,
                            };
                        }
                        break;
                    }

                    case "msprite":
                    {
                        if (_emitCutsceneCues && cmd.Count >= 5 &&
                            int.TryParse(cmd[1], out var actorId) &&
                            int.TryParse(cmd[2], out var tx) &&
                            int.TryParse(cmd[3], out var ty))
                        {
                            int dir = int.TryParse(cmd[4], out var d) ? d : 2;
                            return new ScriptYield
                            {
                                Kind = ScriptYieldKind.MoveActor,
                                NpcId = actorId,
                                TargetX = tx,
                                TargetY = ty,
                                TargetDir = dir,
                            };
                        }
                        break;
                    }

                    case "show":
                    {
                        if (_emitCutsceneCues && cmd.Count >= 2 && int.TryParse(cmd[1], out var actorId))
                        {
                            bool visible = cmd.Count >= 3 && cmd[2] == "1";
                            return new ScriptYield
                            {
                                Kind = ScriptYieldKind.SetActorVisible,
                                NpcId = actorId,
                                BoolFlag = visible,
                            };
                        }
                        break;
                    }

                    case "film":
                    {
                        if (_emitCutsceneCues && cmd.Count >= 2)
                        {
                            return new ScriptYield
                            {
                                Kind = ScriptYieldKind.SetFilmBars,
                                BoolFlag = cmd[1] == "1",
                            };
                        }
                        break;
                    }

                    case "delay":
                    {
                        if (_emitCutsceneCues)
                        {
                            int frames = (cmd.Count >= 2 && int.TryParse(cmd[1], out var f)) ? f : 1;
                            if (frames > 0)
                            {
                                return new ScriptYield
                                {
                                    Kind = ScriptYieldKind.Delay,
                                    DelayFrames = frames,
                                };
                            }
                        }
                        break;
                    }

                    case "scenter":
                    {
                        if (_emitCutsceneCues && cmd.Count >= 2 && int.TryParse(cmd[1], out var actorId))
                        {
                            return new ScriptYield
                            {
                                Kind = ScriptYieldKind.SetCameraTarget,
                                NpcId = actorId,
                            };
                        }
                        break;
                    }

                    case "pcenter":
                    {
                        if (_emitCutsceneCues && cmd.Count >= 4 &&
                            int.TryParse(cmd[1], out var tx) &&
                            int.TryParse(cmd[2], out var ty))
                        {
                            int spd = int.TryParse(cmd[3], out var s) ? s : 4;
                            return new ScriptYield
                            {
                                Kind = ScriptYieldKind.PanCameraToTile,
                                TargetX = tx,
                                TargetY = ty,
                                SpriteSpeedLevel = spd,
                            };
                        }
                        break;
                    }

                    case "stage":
                    {
                        int stageId = (cmd.Count >= 2 && int.TryParse(cmd[1], out var sid)) ? sid : 0;
                        int subId = (cmd.Count >= 3 && int.TryParse(cmd[2], out var sub)) ? sub : 0;
                        if (_emitCutsceneCues || (stageId == 0 && subId == 2))
                        {
                            return new ScriptYield
                            {
                                Kind = ScriptYieldKind.StageTransition,
                                StageId = stageId,
                                StageSubId = subId,
                            };
                        }
                        break;
                    }

                    default:
                        break;
                }
            }

            return new ScriptYield { Kind = ScriptYieldKind.Completed };
        }

        private string ResolveSpeakerName(int speakerId)
        {
            if (speakerId == 0)
            {
                return _state.Party.Count > 0 ? _state.Party[0].Name : "阿凯";
            }
            if (speakerId > 0 && _sceneContext != null && _sceneContext.Npcs != null)
            {
                var npc = _sceneContext.Npcs.Find(n => n.Id == speakerId);
                if (npc != null && !string.IsNullOrEmpty(npc.Name)) return npc.Name;
            }
            return speakerId < 0 ? "旁白" : $"NPC#{speakerId}";
        }

        private static string ExtractBlackText(List<string> cmd)
        {
            if (cmd == null || cmd.Count <= 2) return "";
            var parts = new List<string>();
            for (int i = 2; i < cmd.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(cmd[i])) parts.Add(cmd[i].Trim());
            }
            return parts.Count == 0 ? "" : string.Join("\n", parts);
        }

        private static void JumpToMatchingElseOrEnd(Frame frame)
        {
            int depth = 0;
            while (frame.Pc < frame.Commands.Count)
            {
                var op = frame.Commands[frame.Pc++][0];
                if (op == "if") depth++;
                else if (op == "else" && depth == 0) return;
                else if (op == "end")
                {
                    if (depth == 0) return;
                    depth--;
                }
            }
        }

        private static void JumpToMatchingEnd(Frame frame)
        {
            int depth = 0;
            while (frame.Pc < frame.Commands.Count)
            {
                var op = frame.Commands[frame.Pc++][0];
                if (op == "if") depth++;
                else if (op == "end")
                {
                    if (depth == 0) return;
                    depth--;
                }
            }
        }
    }
}
