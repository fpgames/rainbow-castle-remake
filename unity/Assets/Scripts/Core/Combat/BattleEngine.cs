using System;
using System.Collections.Generic;
using System.Linq;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.State;

namespace RainbowEngine.Core.Combat
{
    public enum BattleOutcome
    {
        Ongoing,
        Victory,
        Defeat,
        Escaped,
    }

    public enum ActionKind
    {
        Attack,
        Skill,
        Item,
        Run,
    }

    public sealed class BattleAction
    {
        public int ActorIndex;
        public ActionKind Kind;
        public int SkillOrItemId;
        public int TargetIndex;
    }

    public sealed class Combatant
    {
        public int Index;
        public bool IsPlayer;
        public int ActorId;
        public string Name;
        public int Hp;
        public int MaxHp;
        public int Mp;
        public int MaxMp;
        public int Atk;
        public int Def;
        public int Spd;
        public bool HasEscaped;

        // Exact 1:1 original j.java:554-587 CTB action score (d[8][4])
        public int ActionScore;
        public bool HasActedThisRound;

        // Exact 1:1 original l.java additive Buff slots (slot 40=SPD, 41=ATK, 42=DEF)
        public int AtkBuffTurns;
        public int AtkBuffFlat;
        public int DefBuffTurns;
        public int DefBuffFlat;
        public int SpdBuffTurns;
        public int SpdBuffFlat;

        public int AiCycleIndex;
        public List<int> SkillsOrAi = new List<int>();
        public List<DropEntry> Drops = new List<DropEntry>();
        public int ExpReward;
        public int GoldReward;
        public PartyMemberState SourceHero;

        // Pure presentation metadata mirrored from ActorDef (zero effect on 1:1 combat math)
        public bool IsBoss;
        public string BossTier = "";
        public string BossTitle = "";

        public bool IsAlive => Hp > 0;
        public bool IsActive => Hp > 0 && !HasEscaped;
        public int EffectiveAtk => Math.Max(1, Atk + (AtkBuffTurns > 0 ? AtkBuffFlat : 0));
        public int EffectiveDef => Math.Max(0, Def + (DefBuffTurns > 0 ? DefBuffFlat : 0));
        public int EffectiveSpd => Math.Max(1, Spd + (SpdBuffTurns > 0 ? SpdBuffFlat : 0));
    }

    public sealed class BattleLogEntry
    {
        public int ActionGroupId;
        public bool ActorIsPlayer;
        public int ActorIndex;
        public string ActorName;
        public string ActionName;
        public int SkillId; // 0=physical, >0=skill/item, -2=run
        public bool TargetIsPlayer;
        public int TargetIndex;
        public string TargetName;
        public int Value;
        public int MpValue;
        public int TargetHpAfter;
        public int TargetMpAfter;
        public int ActorMpAfter;
        public bool IsCrit;
        public bool Missed;
        public bool IsHeal;
        public bool IsBuff;
        public bool IsRevive;
        public bool IsItem;
        public bool IsEnemyEscape;
        public string BuffTag;
        public string Message;
    }

    public sealed class HeroLevelUpDelta
    {
        public int HeroIndex;
        public int ActorId;
        public string Name;
        public int LevelBefore;
        public int LevelAfter;
        public int MaxHpBefore;
        public int MaxHpAfter;
        public int MaxMpBefore;
        public int MaxMpAfter;
        public int AtkBefore;
        public int AtkAfter;
        public int DefBefore;
        public int DefAfter;
        public int SpdBefore;
        public int SpdAfter;
        public bool WasRevivedByLevelUp;
        public List<int> LearnedSkillIds = new List<int>();
        public List<string> LearnedSkillNames = new List<string>();
    }

    public sealed class BattleReward
    {
        public int TotalExp;
        public int TotalGold;
        public List<int> DroppedItemIds = new List<int>();
        public List<string> LevelUpMessages = new List<string>();
        public List<HeroLevelUpDelta> LevelUpDeltas = new List<HeroLevelUpDelta>();
    }

    /// <summary>
    /// 100% data-driven, strict 1:1 original 2006 Rainbow Castle CTB BattleEngine (j.java + l.java):
    /// - True CTB per-actor speed queue (ActionScore = EffectiveSpd, stable tie-break, revived actors act same round)
    /// - Authentic 4 commands only (Attack / Skill / Item / Run) — no invented combat rules
    /// - Real equipment stat integration via PartyMemberState.RecalculateEffectiveStats
    /// - Exact 93% hit rate (physical & offensive magic), 7% crit, additive Buffs, 7% enemy escape,
    ///   50% player escape (sets LastBattleResult=0; disallowed run in Boss fights never consumes a turn),
    ///   battle consumables, strict DeadAlly revive validation, composite status effects,
    ///   and 1-level-per-victory cap (reviving fallen heroes on level-up) preserving equipment & story skills.
    /// </summary>
    public sealed class BattleSession
    {
        private readonly ContentDatabase _db;
        private readonly GameState _state;
        private readonly IRandomSource _rng;
        private int _nextActionGroupId;

        public bool CanRun { get; }
        public bool LoseIsGameOver { get; }
        public int TurnNumber { get; private set; }
        public BattleOutcome Outcome { get; private set; } = BattleOutcome.Ongoing;
        public BattleReward Reward { get; private set; }

        /// <summary>When Outcome == Ongoing and waiting for player input, holds the exact active Hero.</summary>
        public Combatant WaitingHero { get; private set; }

        public List<Combatant> Heroes { get; } = new List<Combatant>();
        public List<Combatant> Enemies { get; } = new List<Combatant>();
        public List<BattleLogEntry> Log { get; } = new List<BattleLogEntry>();

        public BattleSession(
            ContentDatabase db,
            GameState state,
            int[] enemyIds,
            bool canRun,
            bool loseIsGameOver,
            IRandomSource rng)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _rng = rng ?? new SeededRandomSource(Environment.TickCount);
            CanRun = canRun;
            LoseIsGameOver = loseIsGameOver;

            int maxParty = _db.Rules != null ? _db.Rules.MaxActiveParty : 4;
            for (int i = 0; i < Math.Min(maxParty, _state.Party.Count); i++)
            {
                var pm = _state.Party[i];
                pm.RecalculateEffectiveStats(_db.Items);
                Heroes.Add(new Combatant
                {
                    Index = i,
                    IsPlayer = true,
                    ActorId = pm.ActorId,
                    Name = pm.Name,
                    Hp = pm.CurrentHp,
                    MaxHp = pm.MaxHp,
                    Mp = pm.CurrentMp,
                    MaxMp = pm.MaxMp,
                    Atk = pm.Atk,
                    Def = pm.Def,
                    Spd = pm.Spd,
                    SkillsOrAi = new List<int>(pm.KnownSkills),
                    SourceHero = pm,
                });
            }

            for (int i = 0; i < enemyIds.Length; i++)
            {
                var def = _db.GetActor(enemyIds[i]);
                if (def == null) continue;
                Enemies.Add(new Combatant
                {
                    Index = Enemies.Count,
                    IsPlayer = false,
                    ActorId = def.Id,
                    Name = def.Name,
                    Hp = def.MaxHp,
                    MaxHp = def.MaxHp,
                    Mp = def.MaxMp,
                    MaxMp = def.MaxMp,
                    Atk = def.Atk,
                    Def = def.Def,
                    Spd = def.Spd,
                    SkillsOrAi = new List<int>(def.SkillsOrAi ?? new List<int>()),
                    Drops = new List<DropEntry>(def.Drops ?? new List<DropEntry>()),
                    ExpReward = def.ExpReward,
                    GoldReward = def.GoldReward,
                    IsBoss = def.IsBoss,
                    BossTier = def.BossTier ?? "",
                    BossTitle = def.BossTitle ?? "",
                });
            }

            BeginNextRound(isFirstRound: true);
        }

        private void BeginNextRound(bool isFirstRound)
        {
            TurnNumber++;
            // Exact j.java:572-573 order:
            // 1. Refill ActionScore = EffectiveSpd FIRST (so 2-turn SPD buff affects 2 full speed draws!)
            // 2. THEN decrement buff timers at round boundary (skip on Turn 1 start)
            foreach (var c in Heroes)
            {
                c.HasActedThisRound = false;
                c.ActionScore = c.IsActive ? c.EffectiveSpd : 0;
            }
            foreach (var c in Enemies)
            {
                c.HasActedThisRound = false;
                c.ActionScore = c.IsActive ? c.EffectiveSpd : 0;
            }

            if (!isFirstRound)
            {
                TickBuffsDown(Heroes);
                TickBuffsDown(Enemies);
            }
        }

        private static void TickBuffsDown(List<Combatant> list)
        {
            foreach (var c in list)
            {
                if (c.AtkBuffTurns > 0 && --c.AtkBuffTurns == 0) c.AtkBuffFlat = 0;
                if (c.DefBuffTurns > 0 && --c.DefBuffTurns == 0) c.DefBuffFlat = 0;
                if (c.SpdBuffTurns > 0 && --c.SpdBuffTurns == 0) c.SpdBuffFlat = 0;
            }
        }

        /// <summary>
        /// Deterministic stable sort matching j.java:558-566:
        /// Highest ActionScore first -> Heroes win ties -> Lower Index wins ties.
        /// </summary>
        private static int CompareTurnOrder(Combatant a, Combatant b, bool useActionScore)
        {
            int sa = useActionScore ? a.ActionScore : a.EffectiveSpd;
            int sb = useActionScore ? b.ActionScore : b.EffectiveSpd;
            int cmp = sb.CompareTo(sa);
            if (cmp != 0) return cmp;
            cmp = b.IsPlayer.CompareTo(a.IsPlayer);
            if (cmp != 0) return cmp;
            return a.Index.CompareTo(b.Index);
        }

        private Combatant PickNextPendingActor()
        {
            Combatant best = null;
            void Consider(Combatant c)
            {
                if (!c.IsActive || c.ActionScore <= 0) return;
                if (best == null || CompareTurnOrder(c, best, true) < 0) best = c;
            }
            foreach (var h in Heroes) Consider(h);
            foreach (var e in Enemies) Consider(e);
            return best;
        }

        /// <summary>
        /// Returns real CTB upcoming order: remaining actors this round (by ActionScore)
        /// followed by next-round preview (by EffectiveSpd) up to all active units.
        /// </summary>
        public List<Combatant> GetPredictedTurnOrder()
        {
            var remaining = new List<Combatant>();
            foreach (var h in Heroes) if (h.IsActive && h.ActionScore > 0) remaining.Add(h);
            foreach (var e in Enemies) if (e.IsActive && e.ActionScore > 0) remaining.Add(e);
            remaining.Sort((a, b) => CompareTurnOrder(a, b, true));

            if (remaining.Count > 0) return remaining;

            var next = new List<Combatant>();
            foreach (var h in Heroes) if (h.IsActive) next.Add(h);
            foreach (var e in Enemies) if (e.IsActive) next.Add(e);
            next.Sort((a, b) => CompareTurnOrder(a, b, false));
            return next;
        }

        /// <summary>
        /// Extended CTB turn-order preview that returns remaining current-round actors followed by
        /// next-round actors (capped at maxSlots) and exposes the exact current-round boundary count.
        /// </summary>
        public List<Combatant> GetPredictedTurnOrderDetailed(int maxSlots, out int currentRoundCount)
        {
            int cap = Math.Max(1, maxSlots);
            var result = new List<Combatant>();

            var remaining = new List<Combatant>();
            foreach (var h in Heroes) if (h.IsActive && h.ActionScore > 0) remaining.Add(h);
            foreach (var e in Enemies) if (e.IsActive && e.ActionScore > 0) remaining.Add(e);
            remaining.Sort((a, b) => CompareTurnOrder(a, b, true));

            for (int i = 0; i < remaining.Count && result.Count < cap; i++)
                result.Add(remaining[i]);
            currentRoundCount = result.Count;

            if (result.Count < cap)
            {
                var next = new List<Combatant>();
                foreach (var h in Heroes) if (h.IsActive) next.Add(h);
                foreach (var e in Enemies) if (e.IsActive) next.Add(e);
                next.Sort((a, b) => CompareTurnOrder(a, b, false));
                for (int i = 0; i < next.Count && result.Count < cap; i++)
                    result.Add(next[i]);
            }

            return result;
        }

        /// <summary>
        /// Strictly read-only preview of an enemy's next scheduled skill ID in its 1:1 original
        /// SkillsOrAi cycle (0 = physical attack, >0 = castable skill ID). Never mutates AiCycleIndex!
        /// </summary>
        public int PeekEnemyNextSkillId(int enemyIndex)
        {
            if (enemyIndex < 0 || enemyIndex >= Enemies.Count) return 0;
            var enemy = Enemies[enemyIndex];
            if (enemy == null || !enemy.IsActive || enemy.SkillsOrAi == null || enemy.SkillsOrAi.Count == 0)
                return 0;

            int skillId = enemy.SkillsOrAi[enemy.AiCycleIndex % enemy.SkillsOrAi.Count];
            if (skillId <= 0) return 0;

            var skill = _db.GetItem(skillId);
            if (skill == null || enemy.Mp < skill.MpCost) return 0;

            string scope = skill.ResolveTargetScope();
            if (scope == "DeadAlly" && FirstDeadIndex(Enemies) < 0) return 0;

            return skillId;
        }

        /// <summary>
        /// Strict 1:1 original j.java legality validation before consuming a hero's CTB turn, MP, or item:
        /// - Run when CanRun == false is rejected without spending the turn (j.java:410)
        /// - DeadAlly revive skills/items require a fallen ally (j.java:187, 427)
        /// - Skills require sufficient MP; items require battle-consumable inventory count > 0
        /// </summary>
        public bool CanExecuteHeroAction(Combatant hero, BattleAction act, out string rejectReason)
        {
            rejectReason = "";
            if (Outcome != BattleOutcome.Ongoing) { rejectReason = "战斗已结束"; return false; }
            if (hero == null || !hero.IsPlayer || !hero.IsActive) { rejectReason = "当前角色无法行动"; return false; }
            if (act == null) return FirstActiveIndex(Enemies) >= 0;

            switch (act.Kind)
            {
                case ActionKind.Run:
                    if (!CanRun)
                    {
                        rejectReason = "此战无法逃跑！";
                        return false;
                    }
                    return true;

                case ActionKind.Skill:
                {
                    var skill = _db.GetItem(act.SkillOrItemId);
                    if (skill == null || !skill.IsSkill)
                    {
                        rejectReason = "无效技能";
                        return false;
                    }
                    if (hero.Mp < skill.MpCost)
                    {
                        rejectReason = $"MP 不足（需要 {skill.MpCost}）";
                        return false;
                    }
                    string scope = skill.ResolveTargetScope();
                    if (scope == "DeadAlly" && ResolveDeadTarget(Heroes, act.TargetIndex) == null)
                    {
                        rejectReason = "当前没有阵亡的队友";
                        return false;
                    }
                    if ((scope == "SingleEnemy" || scope == "AllEnemies") && FirstActiveIndex(Enemies) < 0)
                    {
                        rejectReason = "没有可攻击的目标";
                        return false;
                    }
                    return true;
                }

                case ActionKind.Item:
                {
                    var item = _db.GetItem(act.SkillOrItemId);
                    if (item == null || !item.IsBattleConsumable)
                    {
                        rejectReason = "该物品无法在战斗中使用";
                        return false;
                    }
                    if (_state.GetItemCount(item.Id) <= 0)
                    {
                        rejectReason = $"{item.Name} 数量不足";
                        return false;
                    }
                    string scope = item.ResolveTargetScope();
                    if (scope == "DeadAlly" && ResolveDeadTarget(Heroes, act.TargetIndex) == null)
                    {
                        rejectReason = "当前没有阵亡的队友";
                        return false;
                    }
                    return true;
                }

                case ActionKind.Attack:
                default:
                    if (ResolveActiveTarget(Enemies, act.TargetIndex) == null)
                    {
                        rejectReason = "没有可攻击的目标";
                        return false;
                    }
                    return true;
            }
        }

        /// <summary>
        /// True CTB step (j.java:530-588): executes AI turns one by one until either
        /// a Playable Hero's turn arrives (sets WaitingHero) or battle ends.
        /// Returns the newly generated BattleLogEntry list for immediate playback!
        /// </summary>
        public List<BattleLogEntry> AdvanceUntilHeroTurnOrEnd()
        {
            int start = Log.Count;
            WaitingHero = null;

            while (Outcome == BattleOutcome.Ongoing)
            {
                var next = PickNextPendingActor();
                if (next == null)
                {
                    BeginNextRound(isFirstRound: false);
                    next = PickNextPendingActor();
                    if (next == null) break;
                }

                if (next.IsPlayer)
                {
                    WaitingHero = next;
                    break;
                }

                next.ActionScore = 0;
                next.HasActedThisRound = true;
                int groupId = ++_nextActionGroupId;
                ExecuteEnemyAiTurn(next, groupId);
                CheckOutcome();
            }

            SyncPartyStatsBack();
            if (Outcome == BattleOutcome.Victory && Reward == null)
            {
                GrantRewards();
            }
            return Log.GetRange(start, Log.Count - start);
        }

        /// <summary>
        /// Executes the single waiting Hero's chosen command immediately (CTB) and returns its log entries!
        /// Illegal commands (e.g. Run when CanRun==false, DeadAlly revive when no ally is dead, insufficient MP)
        /// return an empty list WITHOUT consuming the hero's turn, MP, or item (exact j.java:410, 427).
        /// </summary>
        public List<BattleLogEntry> SubmitHeroAction(BattleAction act)
        {
            int start = Log.Count;
            if (Outcome != BattleOutcome.Ongoing) return new List<BattleLogEntry>();

            var hero = WaitingHero ?? PickNextPendingActor();
            if (hero == null || !hero.IsPlayer || !hero.IsActive) return new List<BattleLogEntry>();

            if (act == null)
            {
                act = new BattleAction { ActorIndex = hero.Index, Kind = ActionKind.Attack, TargetIndex = FirstActiveIndex(Enemies) };
            }

            if (!CanExecuteHeroAction(hero, act, out _))
            {
                // Preserve WaitingHero and ActionScore so the player can pick a valid command.
                WaitingHero = hero;
                return new List<BattleLogEntry>();
            }

            WaitingHero = null;
            hero.ActionScore = 0;
            hero.HasActedThisRound = true;
            int groupId = ++_nextActionGroupId;

            ExecuteHeroAction(hero, act, groupId);
            CheckOutcome();

            SyncPartyStatsBack();
            if (Outcome == BattleOutcome.Victory && Reward == null)
            {
                GrantRewards();
            }
            return Log.GetRange(start, Log.Count - start);
        }

        /// <summary>
        /// Convenience batch helper (keeps headless simulations & EditMode tests 100% compatible):
        /// drives the exact CTB engine through one full round using the supplied hero action map.
        /// </summary>
        public BattleOutcome ExecuteRound(IReadOnlyList<BattleAction> heroActions)
        {
            if (Outcome != BattleOutcome.Ongoing) return Outcome;
            var actionMap = new Dictionary<int, BattleAction>();
            if (heroActions != null)
            {
                foreach (var a in heroActions) actionMap[a.ActorIndex] = a;
            }

            int startRound = TurnNumber;
            int guard = 0;
            while (Outcome == BattleOutcome.Ongoing && guard++ < 32)
            {
                var next = PickNextPendingActor();
                if (next == null)
                {
                    BeginNextRound(isFirstRound: false);
                    if (TurnNumber > startRound) break;
                    continue;
                }

                if (next.IsPlayer)
                {
                    WaitingHero = next;
                    if (!actionMap.TryGetValue(next.Index, out var act) || !CanExecuteHeroAction(next, act, out _))
                    {
                        act = new BattleAction { ActorIndex = next.Index, Kind = ActionKind.Attack, TargetIndex = FirstActiveIndex(Enemies) };
                    }
                    SubmitHeroAction(act);
                }
                else
                {
                    next.ActionScore = 0;
                    next.HasActedThisRound = true;
                    ExecuteEnemyAiTurn(next, ++_nextActionGroupId);
                    CheckOutcome();
                    SyncPartyStatsBack();
                    if (Outcome == BattleOutcome.Victory && Reward == null) GrantRewards();
                }

                if (Outcome == BattleOutcome.Ongoing && PickNextPendingActor() == null)
                {
                    BeginNextRound(isFirstRound: false);
                    break;
                }
            }

            return Outcome;
        }

        private void ExecuteHeroAction(Combatant hero, BattleAction act, int groupId)
        {
            if (act.Kind == ActionKind.Run)
            {
                int runPct = _db.Rules != null ? _db.Rules.PlayerRunRatePercent : 50;
                if (CanRun && _rng.NextInt(100) < runPct)
                {
                    Outcome = BattleOutcome.Escaped;
                    _state.LastBattleResult = 0; // Exact j.java:222
                    Log.Add(new BattleLogEntry
                    {
                        ActionGroupId = groupId,
                        ActorIsPlayer = true, ActorIndex = hero.Index, ActorName = hero.Name,
                        ActionName = "逃跑", SkillId = -2,
                        TargetIsPlayer = true, TargetIndex = hero.Index, TargetName = hero.Name,
                        TargetHpAfter = hero.Hp, TargetMpAfter = hero.Mp, ActorMpAfter = hero.Mp,
                        Message = "成功逃离了战斗！",
                    });
                }
                else
                {
                    Log.Add(new BattleLogEntry
                    {
                        ActionGroupId = groupId,
                        ActorIsPlayer = true, ActorIndex = hero.Index, ActorName = hero.Name,
                        ActionName = "逃跑", SkillId = -2, Missed = true,
                        TargetIsPlayer = true, TargetIndex = hero.Index, TargetName = hero.Name,
                        TargetHpAfter = hero.Hp, TargetMpAfter = hero.Mp, ActorMpAfter = hero.Mp,
                        Message = CanRun ? "逃跑失败！" : "此战无法逃跑！",
                    });
                }
                return;
            }

            if (act.Kind == ActionKind.Item)
            {
                var item = _db.GetItem(act.SkillOrItemId);
                if (item != null && item.IsBattleConsumable && _state.GetItemCount(item.Id) > 0)
                {
                    _state.AddItem(item.Id, -1);
                    ExecuteConsumableItem(hero, item, act.TargetIndex, groupId);
                    return;
                }
            }

            if (act.Kind == ActionKind.Skill)
            {
                var skill = _db.GetItem(act.SkillOrItemId);
                if (skill != null && hero.Mp >= skill.MpCost)
                {
                    hero.Mp -= skill.MpCost;
                    ExecuteSkillEffect(hero, skill, act.TargetIndex, groupId);
                    return;
                }
            }

            var target = ResolveActiveTarget(Enemies, act.TargetIndex);
            if (target == null) return;
            PerformPhysicalAttack(hero, target, groupId);
        }

        private void ExecuteConsumableItem(Combatant user, ItemDef item, int targetIndex, int groupId)
        {
            var allies = user.IsPlayer ? Heroes : Enemies;
            string scope = item.ResolveTargetScope();
            string kind = item.ResolveEffectKind();
            var targets = ResolveSkillTargets(user, allies, user.IsPlayer ? Enemies : Heroes, scope, targetIndex);

            foreach (var t in targets)
            {
                bool wasDead = !t.IsAlive;
                if (kind == "Revive" && wasDead)
                {
                    int hpVal = Math.Max(1, item.HpRestore > 0 ? item.HpRestore : Math.Abs(item.Power));
                    t.Hp = Math.Min(t.MaxHp, hpVal);
                    if (item.MpRestore > 0) t.Mp = Math.Min(t.MaxMp, t.Mp + item.MpRestore);
                    // Original j.java:543-551: revived ally who hasn't acted this round can act this round!
                    if (!t.HasActedThisRound) t.ActionScore = t.EffectiveSpd;
                    ApplyCompositeStatusEffects(t, item.StatusEffects);
                    Log.Add(new BattleLogEntry
                    {
                        ActionGroupId = groupId,
                        ActorIsPlayer = user.IsPlayer, ActorIndex = user.Index, ActorName = user.Name,
                        ActionName = item.Name, SkillId = item.Id,
                        TargetIsPlayer = t.IsPlayer, TargetIndex = t.Index, TargetName = t.Name,
                        Value = t.Hp, MpValue = item.MpRestore,
                        TargetHpAfter = t.Hp, TargetMpAfter = t.Mp, ActorMpAfter = user.Mp,
                        IsHeal = true, IsRevive = true, IsItem = true,
                        Message = $"{user.Name} 使用「{item.Name}」，{t.Name} 复活并恢复 {t.Hp} HP！",
                    });
                }
                else
                {
                    int hpGain = 0;
                    int mpGain = 0;
                    if (item.HpRestore > 0)
                    {
                        int before = t.Hp;
                        t.Hp = Math.Min(t.MaxHp, t.Hp + item.HpRestore);
                        hpGain = t.Hp - before;
                    }
                    if (item.MpRestore > 0)
                    {
                        int beforeMp = t.Mp;
                        t.Mp = Math.Min(t.MaxMp, t.Mp + item.MpRestore);
                        mpGain = t.Mp - beforeMp;
                    }
                    ApplyCompositeStatusEffects(t, item.StatusEffects);
                    Log.Add(new BattleLogEntry
                    {
                        ActionGroupId = groupId,
                        ActorIsPlayer = user.IsPlayer, ActorIndex = user.Index, ActorName = user.Name,
                        ActionName = item.Name, SkillId = item.Id,
                        TargetIsPlayer = t.IsPlayer, TargetIndex = t.Index, TargetName = t.Name,
                        Value = hpGain > 0 ? hpGain : item.HpRestore,
                        MpValue = mpGain > 0 ? mpGain : item.MpRestore,
                        TargetHpAfter = t.Hp, TargetMpAfter = t.Mp, ActorMpAfter = user.Mp,
                        IsHeal = true, IsItem = true,
                        Message = $"{user.Name} 使用「{item.Name}」，{t.Name} 回复 {(item.HpRestore > 0 ? $"{item.HpRestore} HP " : "")}{(item.MpRestore > 0 ? $"{item.MpRestore} MP" : "")}。",
                    });
                }
            }
        }

        private void ExecuteEnemyAiTurn(Combatant enemy, int groupId)
        {
            int enemyRunPct = _db.Rules != null ? _db.Rules.EnemyRunRatePercent : 7;
            if (CanRun && enemyRunPct > 0 && _rng.NextInt(100) < enemyRunPct)
            {
                enemy.HasEscaped = true;
                Log.Add(new BattleLogEntry
                {
                    ActionGroupId = groupId,
                    ActorIsPlayer = false, ActorIndex = enemy.Index, ActorName = enemy.Name,
                    ActionName = "逃跑", SkillId = -2,
                    TargetIsPlayer = false, TargetIndex = enemy.Index, TargetName = enemy.Name,
                    TargetHpAfter = enemy.Hp, TargetMpAfter = enemy.Mp, ActorMpAfter = enemy.Mp,
                    IsEnemyEscape = true,
                    Message = $"{enemy.Name} 逃跑了！",
                });
                return;
            }

            int skillId = 0;
            if (enemy.SkillsOrAi != null && enemy.SkillsOrAi.Count > 0)
            {
                skillId = enemy.SkillsOrAi[enemy.AiCycleIndex % enemy.SkillsOrAi.Count];
                enemy.AiCycleIndex++;
            }

            if (skillId > 0)
            {
                var skill = _db.GetItem(skillId);
                if (skill != null && enemy.Mp >= skill.MpCost)
                {
                    string scope = skill.ResolveTargetScope();
                    string kind = skill.ResolveEffectKind();
                    int targetIdx;

                    if (scope == "DeadAlly")
                    {
                        targetIdx = FirstDeadIndex(Enemies);
                        if (targetIdx < 0) skill = null;
                    }
                    else if (scope == "SingleAlly")
                    {
                        targetIdx = kind == "Heal" ? LowestHpActiveIndex(Enemies) : PickRandomActiveIndex(Enemies);
                    }
                    else if (scope == "Self" || scope == "AllAllies")
                    {
                        targetIdx = enemy.Index;
                    }
                    else
                    {
                        targetIdx = PickRandomActiveIndex(Heroes);
                    }

                    if (skill != null)
                    {
                        enemy.Mp -= skill.MpCost;
                        ExecuteSkillEffect(enemy, skill, targetIdx, groupId);
                        return;
                    }
                }
            }

            int idx = PickRandomActiveIndex(Heroes);
            var target = ResolveActiveTarget(Heroes, idx);
            if (target != null) PerformPhysicalAttack(enemy, target, groupId);
        }

        private void PerformPhysicalAttack(Combatant attacker, Combatant target, int groupId)
        {
            var res = BattleCalculator.RollPhysicalAttack(attacker.EffectiveAtk, target.EffectiveDef, _db.Rules, _rng);
            if (!res.Hit)
            {
                Log.Add(new BattleLogEntry
                {
                    ActionGroupId = groupId,
                    ActorIsPlayer = attacker.IsPlayer, ActorIndex = attacker.Index, ActorName = attacker.Name,
                    ActionName = "攻击", SkillId = 0,
                    TargetIsPlayer = target.IsPlayer, TargetIndex = target.Index, TargetName = target.Name,
                    TargetHpAfter = target.Hp, TargetMpAfter = target.Mp, ActorMpAfter = attacker.Mp,
                    Missed = true,
                    Message = $"{attacker.Name} 攻击 {target.Name}，但是落空了！",
                });
                return;
            }

            target.Hp = Math.Max(0, target.Hp - res.Damage);
            if (!target.IsAlive) target.ActionScore = 0;

            Log.Add(new BattleLogEntry
            {
                ActionGroupId = groupId,
                ActorIsPlayer = attacker.IsPlayer, ActorIndex = attacker.Index, ActorName = attacker.Name,
                ActionName = res.IsCrit ? "奋力攻击" : "攻击", SkillId = 0,
                TargetIsPlayer = target.IsPlayer, TargetIndex = target.Index, TargetName = target.Name,
                Value = res.Damage,
                TargetHpAfter = target.Hp, TargetMpAfter = target.Mp, ActorMpAfter = attacker.Mp,
                IsCrit = res.IsCrit,
                Message = res.IsCrit
                    ? $"{attacker.Name} 发动奋力攻击！对 {target.Name} 造成 {res.Damage} 点伤害！"
                    : $"{attacker.Name} 攻击 {target.Name}，造成 {res.Damage} 点伤害。",
            });
        }

        private void ExecuteSkillEffect(Combatant caster, ItemDef skill, int targetIndex, int groupId)
        {
            var allies = caster.IsPlayer ? Heroes : Enemies;
            var foes = caster.IsPlayer ? Enemies : Heroes;

            string kind = skill.ResolveEffectKind();
            string scope = skill.ResolveTargetScope();
            var targets = ResolveSkillTargets(caster, allies, foes, scope, targetIndex);
            if (targets.Count == 0) return;

            if (kind == "Revive")
            {
                int healVal = Math.Max(1, Math.Abs(skill.Power));
                foreach (var t in targets)
                {
                    bool wasDead = !t.IsAlive;
                    // CRITICAL FIX: additive if alive fallback (NEVER subtract HP from a living ally!)
                    t.Hp = wasDead
                        ? Math.Min(t.MaxHp, healVal)
                        : Math.Min(t.MaxHp, t.Hp + healVal);
                    if (wasDead && !t.HasActedThisRound)
                    {
                        t.ActionScore = t.EffectiveSpd; // Exact j.java:543-551
                    }
                    ApplyCompositeStatusEffects(t, skill.StatusEffects);
                    Log.Add(new BattleLogEntry
                    {
                        ActionGroupId = groupId,
                        ActorIsPlayer = caster.IsPlayer, ActorIndex = caster.Index, ActorName = caster.Name,
                        ActionName = skill.Name, SkillId = skill.Id,
                        TargetIsPlayer = t.IsPlayer, TargetIndex = t.Index, TargetName = t.Name,
                        Value = wasDead ? t.Hp : healVal,
                        TargetHpAfter = t.Hp, TargetMpAfter = t.Mp, ActorMpAfter = caster.Mp,
                        IsHeal = true, IsRevive = wasDead,
                        Message = wasDead
                            ? $"{caster.Name} 施放「{skill.Name}」，{t.Name} 复活并恢复 {t.Hp} HP！"
                            : $"{caster.Name} 施放「{skill.Name}」，{t.Name} 恢复 {healVal} HP。",
                    });
                }
                return;
            }

            if (kind == "BuffAtk" || kind == "BuffDef" || kind == "BuffSpd")
            {
                int turns = Math.Max(1, skill.BuffTurns > 0 ? skill.BuffTurns : 2);
                int flat = Math.Max(1, skill.BuffFlatBonus > 0 ? skill.BuffFlatBonus : 20);
                string tag = kind == "BuffDef" ? $"🛡️ 防御+{flat}" : (kind == "BuffSpd" ? $"⚡ 速度+{flat}" : $"⚔️ 攻击+{flat}");
                string statCn = kind == "BuffDef" ? "防御力" : (kind == "BuffSpd" ? "速度" : "攻击力");

                foreach (var t in targets)
                {
                    if (skill.StatusEffects != null && skill.StatusEffects.Count > 0)
                    {
                        ApplyCompositeStatusEffects(t, skill.StatusEffects);
                    }
                    else
                    {
                        if (kind == "BuffAtk") { t.AtkBuffFlat = flat; t.AtkBuffTurns = turns; }
                        else if (kind == "BuffDef") { t.DefBuffFlat = flat; t.DefBuffTurns = turns; }
                        else { t.SpdBuffFlat = flat; t.SpdBuffTurns = turns; }
                    }

                    Log.Add(new BattleLogEntry
                    {
                        ActionGroupId = groupId,
                        ActorIsPlayer = caster.IsPlayer, ActorIndex = caster.Index, ActorName = caster.Name,
                        ActionName = skill.Name, SkillId = skill.Id,
                        TargetIsPlayer = t.IsPlayer, TargetIndex = t.Index, TargetName = t.Name,
                        Value = flat, TargetHpAfter = t.Hp, TargetMpAfter = t.Mp, ActorMpAfter = caster.Mp,
                        IsBuff = true, BuffTag = tag,
                        Message = $"{caster.Name} 施放「{skill.Name}」，{t.Name} {statCn} +{flat}（{turns} 回合）！",
                    });
                }
                return;
            }

            if (kind == "Heal")
            {
                int healVal = Math.Max(1, Math.Abs(skill.Power));
                foreach (var t in targets)
                {
                    int before = t.Hp;
                    t.Hp = Math.Min(t.MaxHp, t.Hp + healVal);
                    ApplyCompositeStatusEffects(t, skill.StatusEffects);
                    Log.Add(new BattleLogEntry
                    {
                        ActionGroupId = groupId,
                        ActorIsPlayer = caster.IsPlayer, ActorIndex = caster.Index, ActorName = caster.Name,
                        ActionName = skill.Name, SkillId = skill.Id,
                        TargetIsPlayer = t.IsPlayer, TargetIndex = t.Index, TargetName = t.Name,
                        Value = Math.Max(0, t.Hp - before) > 0 ? t.Hp - before : healVal,
                        TargetHpAfter = t.Hp, TargetMpAfter = t.Mp, ActorMpAfter = caster.Mp,
                        IsHeal = true,
                        Message = $"{caster.Name} 施放「{skill.Name}」，{t.Name} 恢复 {healVal} HP。",
                    });
                }
                return;
            }

            // Offensive Magic Damage (93% hit rate, base+equip DEF/10, plus composite statusEffects if any)
            foreach (var t in targets)
            {
                if (!BattleCalculator.RollHit(_db.Rules, _rng))
                {
                    Log.Add(new BattleLogEntry
                    {
                        ActionGroupId = groupId,
                        ActorIsPlayer = caster.IsPlayer, ActorIndex = caster.Index, ActorName = caster.Name,
                        ActionName = skill.Name, SkillId = skill.Id,
                        TargetIsPlayer = t.IsPlayer, TargetIndex = t.Index, TargetName = t.Name,
                        TargetHpAfter = t.Hp, TargetMpAfter = t.Mp, ActorMpAfter = caster.Mp,
                        Missed = true,
                        Message = $"{t.Name} 闪过了「{skill.Name}」！",
                    });
                    continue;
                }

                int dmg = BattleCalculator.CalculateMagicDamage(skill.Power, t.Def, _db.Rules);
                t.Hp = Math.Max(0, t.Hp - dmg);
                if (!t.IsAlive) t.ActionScore = 0;
                ApplyCompositeStatusEffects(t, skill.StatusEffects);

                Log.Add(new BattleLogEntry
                {
                    ActionGroupId = groupId,
                    ActorIsPlayer = caster.IsPlayer, ActorIndex = caster.Index, ActorName = caster.Name,
                    ActionName = skill.Name, SkillId = skill.Id,
                    TargetIsPlayer = t.IsPlayer, TargetIndex = t.Index, TargetName = t.Name,
                    Value = dmg, TargetHpAfter = t.Hp, TargetMpAfter = t.Mp, ActorMpAfter = caster.Mp,
                    Message = $"{caster.Name} 施放「{skill.Name}」，对 {t.Name} 造成 {dmg} 点魔法伤害！",
                });
            }
        }

        private static void ApplyCompositeStatusEffects(Combatant t, List<StatusEffectEntry> effects)
        {
            if (effects == null || effects.Count == 0) return;
            foreach (var ef in effects)
            {
                int turns = Math.Max(1, ef.Turns);
                if (ef.StatSlot == 41) { t.AtkBuffFlat = ef.FlatBonus; t.AtkBuffTurns = turns; }
                else if (ef.StatSlot == 42) { t.DefBuffFlat = ef.FlatBonus; t.DefBuffTurns = turns; }
                else if (ef.StatSlot == 40) { t.SpdBuffFlat = ef.FlatBonus; t.SpdBuffTurns = turns; }
            }
        }

        private static List<Combatant> ResolveSkillTargets(
            Combatant caster, List<Combatant> allies, List<Combatant> foes, string scope, int targetIndex)
        {
            var res = new List<Combatant>();
            switch (scope)
            {
                case "Self":
                    if (caster.IsActive) res.Add(caster);
                    break;
                case "DeadAlly":
                    var dead = ResolveDeadTarget(allies, targetIndex);
                    if (dead != null) res.Add(dead);
                    break;
                case "SingleAlly":
                    var ally = ResolveActiveTarget(allies, targetIndex);
                    if (ally != null) res.Add(ally);
                    break;
                case "AllAllies":
                    res.AddRange(allies.Where(a => a.IsActive));
                    break;
                case "AllEnemies":
                    res.AddRange(foes.Where(f => f.IsActive));
                    break;
                default:
                    var foe = ResolveActiveTarget(foes, targetIndex);
                    if (foe != null) res.Add(foe);
                    break;
            }
            return res;
        }

        private void CheckOutcome()
        {
            if (Outcome != BattleOutcome.Ongoing) return;
            if (Enemies.All(e => !e.IsActive))
            {
                Outcome = BattleOutcome.Victory;
                _state.LastBattleResult = 1;
            }
            else if (Heroes.All(h => !h.IsActive))
            {
                Outcome = BattleOutcome.Defeat;
                _state.LastBattleResult = 0;
            }
        }

        private void SyncPartyStatsBack()
        {
            foreach (var h in Heroes)
            {
                if (h.SourceHero == null) continue;
                h.SourceHero.CurrentHp = h.Hp;
                h.SourceHero.CurrentMp = h.Mp;
            }
        }

        private void GrantRewards()
        {
            Reward = new BattleReward();
            foreach (var e in Enemies.Where(x => !x.HasEscaped))
            {
                Reward.TotalExp += e.ExpReward;
                Reward.TotalGold += e.GoldReward;
                foreach (var drop in e.Drops)
                {
                    if (drop.ChancePercent >= 100 || _rng.NextInt(100) < drop.ChancePercent)
                    {
                        Reward.DroppedItemIds.Add(drop.ItemId);
                        _state.AddItem(drop.ItemId, 1);
                    }
                }
            }
            _state.Gold += Reward.TotalGold;

            int maxLv = _db.Rules != null ? _db.Rules.MaxLevel : 28;
            foreach (var h in Heroes.Where(x => x.SourceHero != null))
            {
                var pm = h.SourceHero;
                pm.Exp += Reward.TotalExp;
                if (pm.Level < maxLv)
                {
                    int need = BattleCalculator.ExpNeededForNextLevel(pm.Level, _db.GrowthProfiles);
                    if (pm.Exp >= need)
                    {
                        bool wasDead = !h.IsAlive;
                        var delta = new HeroLevelUpDelta
                        {
                            HeroIndex = h.Index,
                            ActorId = pm.ActorId,
                            Name = pm.Name,
                            LevelBefore = pm.Level,
                            MaxHpBefore = pm.MaxHp,
                            MaxMpBefore = pm.MaxMp,
                            AtkBefore = pm.Atk,
                            DefBefore = pm.Def,
                            SpdBefore = pm.Spd,
                            WasRevivedByLevelUp = wasDead,
                        };
                        var skillsBefore = new HashSet<int>(pm.KnownSkills ?? new List<int>());

                        pm.Exp -= need;
                        BattleCalculator.ApplyOneLevelUp(pm, _db.GetLearnTable(pm.ClassId), _db.GrowthProfiles, _db.Items);
                        h.Hp = pm.CurrentHp;
                        h.MaxHp = pm.MaxHp;
                        h.Mp = pm.CurrentMp;
                        h.MaxMp = pm.MaxMp;
                        h.Atk = pm.Atk;
                        h.Def = pm.Def;
                        h.Spd = pm.Spd;
                        h.SkillsOrAi = new List<int>(pm.KnownSkills ?? new List<int>());

                        delta.LevelAfter = pm.Level;
                        delta.MaxHpAfter = pm.MaxHp;
                        delta.MaxMpAfter = pm.MaxMp;
                        delta.AtkAfter = pm.Atk;
                        delta.DefAfter = pm.Def;
                        delta.SpdAfter = pm.Spd;

                        if (pm.KnownSkills != null)
                        {
                            foreach (int sid in pm.KnownSkills)
                            {
                                if (skillsBefore.Add(sid))
                                {
                                    delta.LearnedSkillIds.Add(sid);
                                    var skDef = _db.GetItem(sid);
                                    string skName = skDef != null && !string.IsNullOrEmpty(skDef.Name) ? skDef.Name : $"技能#{sid}";
                                    delta.LearnedSkillNames.Add(skName);
                                }
                            }
                        }

                        Reward.LevelUpDeltas.Add(delta);
                        Reward.LevelUpMessages.Add($"{pm.Name} 升到了 Lv.{pm.Level}！");
                        foreach (string skName in delta.LearnedSkillNames)
                        {
                            Reward.LevelUpMessages.Add($"{pm.Name} 学会了「{skName}」！");
                        }
                    }
                }
            }
        }

        private static int FirstActiveIndex(List<Combatant> list)
        {
            for (int i = 0; i < list.Count; i++) if (list[i].IsActive) return i;
            return -1;
        }

        private static int FirstDeadIndex(List<Combatant> list)
        {
            for (int i = 0; i < list.Count; i++) if (!list[i].IsAlive && !list[i].HasEscaped) return i;
            return -1;
        }

        private static int LowestHpActiveIndex(List<Combatant> list)
        {
            int best = -1;
            float bestRatio = 2f;
            for (int i = 0; i < list.Count; i++)
            {
                if (!list[i].IsActive) continue;
                float r = list[i].MaxHp > 0 ? (float)list[i].Hp / list[i].MaxHp : 1f;
                if (r < bestRatio) { bestRatio = r; best = i; }
            }
            return best;
        }

        private int PickRandomActiveIndex(List<Combatant> list)
        {
            var alive = new List<int>();
            for (int i = 0; i < list.Count; i++) if (list[i].IsActive) alive.Add(i);
            if (alive.Count == 0) return -1;
            return alive[_rng.NextInt(alive.Count)];
        }

        private static Combatant ResolveActiveTarget(List<Combatant> list, int preferredIndex)
        {
            if (preferredIndex >= 0 && preferredIndex < list.Count && list[preferredIndex].IsActive)
                return list[preferredIndex];
            for (int i = 0; i < list.Count; i++)
                if (list[i].IsActive) return list[i];
            return null;
        }

        private static Combatant ResolveDeadTarget(List<Combatant> list, int preferredIndex)
        {
            if (preferredIndex >= 0 && preferredIndex < list.Count && !list[preferredIndex].IsAlive && !list[preferredIndex].HasEscaped)
                return list[preferredIndex];
            for (int i = 0; i < list.Count; i++)
                if (!list[i].IsAlive && !list[i].HasEscaped) return list[i];
            return null;
        }
    }
}
