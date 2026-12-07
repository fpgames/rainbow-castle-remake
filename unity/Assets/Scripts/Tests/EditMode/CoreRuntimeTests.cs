using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Scripting;
using RainbowEngine.Core.State;
using UnityEngine;

namespace RainbowEngine.Core.Tests
{
    public sealed class CoreRuntimeTests
    {
        private ContentDatabase _db;

        [OneTimeSetUp]
        public void Setup()
        {
            var packPath = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1");
            _db = ContentDatabase.LoadFromDirectory(packPath);
        }

        [Test]
        public void ContentPack_LoadsAllRc1EntitiesCleanly()
        {
            Assert.AreEqual("rc1", _db.Manifest.PackId);
            Assert.GreaterOrEqual(_db.Actors.Count, 68);
            Assert.GreaterOrEqual(_db.Items.Count, 167);
            Assert.AreEqual(59, _db.Maps.Count);
            Assert.AreEqual(82, _db.Scenes.Count);
            Assert.AreEqual(154, _db.Flags.Count);

            var somon = _db.GetActor(10);
            Assert.IsNotNull(somon);
            Assert.AreEqual("黑暗魔神索蒙", somon.Name);
            Assert.AreEqual(23000, somon.MaxHp);
            Assert.AreEqual(1, somon.Drops.Count);
            Assert.AreEqual(17, somon.Drops[0].ItemId); // Blue Gem
        }

        [Test]
        public void BattleCalculator_MatchesOriginalHeroGrowthAndFormulas()
        {
            var akai = _db.GetActor(1);
            var lv28 = BattleCalculator.SimulateHeroAtLevel(akai, 28, _db.GetLearnTable(1), _db.Rules);
            Assert.AreEqual(28, lv28.Level);
            Assert.AreEqual(0, lv28.NextExp);
            Assert.Greater(lv28.MaxHp, 500);
            Assert.Contains(52, (System.Collections.ICollection)lv28.Skills);

            Assert.AreEqual(130, BattleCalculator.CalculatePhysicalDamage(200, 100, false, _db.Rules));
            Assert.AreEqual(260, BattleCalculator.CalculatePhysicalDamage(200, 100, true, _db.Rules));
            Assert.AreEqual(1, BattleCalculator.CalculatePhysicalDamage(50, 200, false, _db.Rules));
            Assert.AreEqual(168, BattleCalculator.CalculateMagicDamage(-175, 70, _db.Rules));
        }

        [Test]
        public void ScriptConditionEvaluator_HandlesCompoundFlagsAndState()
        {
            var state = new GameState("rc1", 154) { Gold = 120, LastChoiceIndex = 0, LastBattleResult = 1 };
            state.SetFlag(102, true);
            state.SetFlag(103, true);
            state.SetFlag(104, true);
            state.SetFlag(105, true);

            Assert.IsTrue(ScriptConditionEvaluator.Evaluate("event[102]&event[103]&event[104]&event[105]&!event[106]", state));
            Assert.IsFalse(ScriptConditionEvaluator.Evaluate("!event[102]|!event[103]|!event[104]|!event[105]", state));
            Assert.IsTrue(ScriptConditionEvaluator.Evaluate("choice=0&money>49", state));
            Assert.IsTrue(ScriptConditionEvaluator.Evaluate("result=1", state));

            state.SetFlag(106, true);
            Assert.IsFalse(ScriptConditionEvaluator.Evaluate("event[102]&event[103]&event[104]&event[105]&!event[106]", state));
        }

        [Test]
        public void ScriptVM_ExecutesPrologueRainbowCastleKingAndLisaJoin()
        {
            var state = new GameState("rc1", 154);
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(1))); // Akai

            var sc1003 = _db.GetScene(1003);
            Assert.IsNotNull(sc1003);

            // 1. Trigger King commission (tz#2 in SC1003): grants +200G and sets event[15]
            var vm = new ScriptVM(_db, state, sc1003);
            vm.Load(sc1003.TriggerZones[2].Commands);
            int sayCount = 0;
            while (true)
            {
                var y = vm.Step();
                if (y.Kind == ScriptYieldKind.Completed) break;
                if (y.Kind == ScriptYieldKind.Say) sayCount++;
            }
            Assert.GreaterOrEqual(sayCount, 5);
            Assert.IsTrue(state.GetFlag(15));
            Assert.AreEqual(200, state.Gold);

            // 2. Talk to Lisa (npc#11 in SC1003): Lisa joins party (actorId=2) and sets event[16]
            var lisaNpc = sc1003.Npcs.Find(n => n.Id == 11);
            Assert.IsNotNull(lisaNpc);
            vm.Load(lisaNpc.InteractCommands);
            while (vm.Step().Kind != ScriptYieldKind.Completed) { }

            Assert.IsTrue(state.GetFlag(16));
            Assert.AreEqual(2, state.Party.Count);
            Assert.AreEqual("丽莎", state.Party[1].Name);
        }

        [Test]
        public void BattleEngine_RunsDeterministicBossBattleAndDropsBlueGem()
        {
            var state = new GameState("rc1", 154);
            // Create Lv28 full 4-hero end-game party with strong endgame ATK/DEF boost (simulating God weapons)
            for (int heroId = 1; heroId <= 4; heroId++)
            {
                var def = _db.GetActor(heroId);
                var snap = BattleCalculator.SimulateHeroAtLevel(def, 28, _db.GetLearnTable(def.ClassId), _db.Rules);
                state.Party.Add(new PartyMemberState
                {
                    ActorId = def.Id,
                    Name = def.Name,
                    ClassId = def.ClassId,
                    Level = 28,
                    CurrentHp = snap.MaxHp + 1800,
                    MaxHp = snap.MaxHp + 1800,
                    CurrentMp = snap.MaxMp + 300,
                    MaxMp = snap.MaxMp + 300,
                    Atk = snap.Atk + 480,
                    Def = snap.Def + 320,
                    Spd = snap.Spd + 60,
                    KnownSkills = new List<int>(snap.Skills),
                });
            }

            // Battle final boss Somon (actorId = 10, HP 23000, 100% drops Blue Gem #17)
            var session = new BattleSession(_db, state, new[] { 10 }, canRun: false, loseIsGameOver: true, rng: new SeededRandomSource(42));
            int guard = 0;
            while (session.Outcome == BattleOutcome.Ongoing && guard++ < 60)
            {
                var acts = new List<BattleAction>
                {
                    new BattleAction { ActorIndex = 0, Kind = ActionKind.Attack, TargetIndex = 0 },
                    new BattleAction { ActorIndex = 1, Kind = ActionKind.Skill, SkillOrItemId = 56, TargetIndex = 0 }, // Lisa heal/magic
                    new BattleAction { ActorIndex = 2, Kind = ActionKind.Attack, TargetIndex = 0 },
                    new BattleAction { ActorIndex = 3, Kind = ActionKind.Attack, TargetIndex = 0 },
                };
                session.ExecuteRound(acts);
            }

            Assert.AreEqual(BattleOutcome.Victory, session.Outcome, "Endgame party should defeat Somon.");
            Assert.IsNotNull(session.Reward);
            Assert.AreEqual(10000, session.Reward.TotalExp);
            Assert.AreEqual(10000, session.Reward.TotalGold);
            Assert.Contains(17, session.Reward.DroppedItemIds); // Blue Gem 100% drop!
            Assert.AreEqual(1, state.GetItemCount(17));
        }

        [Test]
        public void ConfigTables_LoadGrowthProfilesAndBattleConfigCleanly()
        {
            Assert.IsNotNull(_db.GrowthProfiles);
            Assert.GreaterOrEqual(_db.GrowthProfiles.Classes.Count, 4);
            Assert.IsNotNull(_db.BattleConfig);
            Assert.GreaterOrEqual(_db.BattleConfig.Arenas.Count, 4);
            Assert.IsTrue(_db.BattleConfig.HeroFormations.ContainsKey("4"));
            Assert.IsTrue(_db.BattleConfig.EnemyFormations.ContainsKey("3"));
            Assert.IsTrue(_db.GetItem(30).IsBattleConsumable);
            Assert.IsTrue(_db.GetItem(75).IsEquipment);
            Assert.IsTrue(_db.GetItem(40).IsSkill);
        }

        [Test]
        public void BattleEngine_CtbSingleActorOrder_InterleavesFastEnemyAndAllowsRevivedHeroSameRound()
        {
            var state = new GameState("rc1", 154);
            var h0 = PartyMemberState.FromActorDef(_db.GetActor(1));
            h0.BaseSpd = 50; h0.Spd = 50; h0.BaseMaxHp = 300; h0.MaxHp = 300; h0.CurrentHp = 300;
            var h1 = PartyMemberState.FromActorDef(_db.GetActor(2));
            h1.BaseSpd = 10; h1.Spd = 10; h1.BaseMaxHp = 200; h1.MaxHp = 200; h1.CurrentHp = 0; // Starts fallen!
            state.Party.Add(h0);
            state.Party.Add(h1);
            state.AddItem(35, 1); // 神圣果实 (Revive)

            // Enemy 13 has lower SPD than h0 (50) — let's make enemy faster than h1 (10)
            var session = new BattleSession(_db, state, new[] { 13 }, canRun: true, loseIsGameOver: false, rng: new SeededRandomSource(7));
            session.Enemies[0].Spd = 30;
            session.Enemies[0].ActionScore = 30;

            // Step 1: Fastest active actor is Hero 0 (SPD 50)
            var pre = session.AdvanceUntilHeroTurnOrEnd();
            Assert.AreEqual(0, pre.Count);
            Assert.IsNotNull(session.WaitingHero);
            Assert.AreEqual(0, session.WaitingHero.Index);

            // Hero 0 uses Revive item (35) on fallen Hero 1!
            var reviveLogs = session.SubmitHeroAction(new BattleAction
            {
                ActorIndex = 0,
                Kind = ActionKind.Item,
                SkillOrItemId = 35,
                TargetIndex = 1,
            });
            Assert.IsTrue(reviveLogs.Count == 1 && reviveLogs[0].IsRevive && reviveLogs[0].IsItem);
            Assert.IsTrue(session.Heroes[1].IsAlive);
            Assert.AreEqual(0, state.GetItemCount(35));

            // Step 2: Advance CTB -> Enemy (SPD 30) acts FIRST, then newly-revived Hero 1 (SPD 10) gets a turn in the SAME Round 1!
            var enemyLogs = session.AdvanceUntilHeroTurnOrEnd();
            Assert.GreaterOrEqual(enemyLogs.Count, 1);
            Assert.IsFalse(enemyLogs[0].ActorIsPlayer);
            Assert.AreEqual(1, session.TurnNumber, "Revived hero must act in the SAME round before Round 2 starts!");
            Assert.IsNotNull(session.WaitingHero);
            Assert.AreEqual(1, session.WaitingHero.Index);
        }

        [Test]
        public void Equipment_AggregatesBonuses_AndPreservesOnLevelUpWithStorySkills()
        {
            var state = new GameState("rc1", 154);
            var akaiDef = _db.GetActor(1);
            var akai = PartyMemberState.FromActorDef(akaiDef);
            int baseAtkBefore = akai.BaseAtk;

            // Equip Iron Sword (id=75) and grant a custom story skill #999
            var sword = _db.GetItem(75);
            Assert.IsNotNull(sword);
            Assert.IsTrue(akai.EquipItem(sword, _db.Items));
            int atkWithSword = akai.Atk;
            Assert.Greater(atkWithSword, baseAtkBefore, "Equipping Iron Sword should increase effective ATK.");

            akai.KnownSkills.Add(999);
            BattleCalculator.ApplyOneLevelUp(akai, _db.GetLearnTable(akai.ClassId), _db.GrowthProfiles, _db.Items);

            Assert.AreEqual(akaiDef.Level + 1, akai.Level);
            Assert.Greater(akai.Atk, akai.BaseAtk, "Equipment ATK bonus must survive level-up!");
            Assert.Contains(999, akai.KnownSkills, "Story-granted skills must not be wiped on level-up!");
        }

        [Test]
        public void BattleEngine_Consumables_RestoreHpAndMp_AndReviveFallbackNeverLowersHp()
        {
            var state = new GameState("rc1", 154);
            var h0 = PartyMemberState.FromActorDef(_db.GetActor(1));
            h0.BaseMaxHp = 300; h0.MaxHp = 300; h0.CurrentHp = 180;
            h0.BaseMaxMp = 100; h0.MaxMp = 100; h0.CurrentMp = 20;
            state.Party.Add(h0);
            state.AddItem(30, 1); // 生命药草 (+HP)
            state.AddItem(33, 1); // 魔法药水 (+MP)
            state.AddItem(35, 1); // 神圣果实 (Revive)

            var session = new BattleSession(_db, state, new[] { 26 }, canRun: false, loseIsGameOver: false, rng: new SeededRandomSource(11));
            session.Heroes[0].Spd = 999; session.Heroes[0].ActionScore = 999;

            // Use HP herb
            session.AdvanceUntilHeroTurnOrEnd();
            var hpLogs = session.SubmitHeroAction(new BattleAction { ActorIndex = 0, Kind = ActionKind.Item, SkillOrItemId = 30, TargetIndex = 0 });
            Assert.IsTrue(hpLogs[0].IsItem && hpLogs[0].Value > 0);
            Assert.Greater(session.Heroes[0].Hp, 180);
            Assert.AreEqual(0, state.GetItemCount(30));

            // Use MP potion next turn
            session.AdvanceUntilHeroTurnOrEnd();
            var mpLogs = session.SubmitHeroAction(new BattleAction { ActorIndex = 0, Kind = ActionKind.Item, SkillOrItemId = 33, TargetIndex = 0 });
            Assert.IsTrue(mpLogs[0].IsItem && mpLogs[0].MpValue > 0);
            Assert.Greater(session.Heroes[0].Mp, 20);
            Assert.AreEqual(0, state.GetItemCount(33));

            // Revive item when no ally is fallen: strictly rejected (j.java:427) without lowering HP, consuming item, or wasting turn!
            session.AdvanceUntilHeroTurnOrEnd();
            int hpBeforeRevive = session.Heroes[0].Hp;
            var rejectedReviveLogs = session.SubmitHeroAction(new BattleAction { ActorIndex = 0, Kind = ActionKind.Item, SkillOrItemId = 35, TargetIndex = 0 });
            Assert.AreEqual(0, rejectedReviveLogs.Count, "DeadAlly revive item must not fire when no ally is fallen.");
            Assert.AreEqual(hpBeforeRevive, session.Heroes[0].Hp, "Revive item when no ally is fallen must never alter alive HP.");
            Assert.AreEqual(1, state.GetItemCount(35), "Rejected revive item must not be consumed.");
            Assert.AreSame(session.Heroes[0], session.WaitingHero, "Rejected revive item must preserve the hero's turn.");
        }

        [Test]
        public void BattleEngine_PlayerEscape_SetsLastBattleResultZero_AndAoeSharesGroupId()
        {
            var state = new GameState("rc1", 154) { LastBattleResult = 1 };
            var h0 = PartyMemberState.FromActorDef(_db.GetActor(2));
            h0.BaseMaxHp = 400; h0.MaxHp = 400; h0.CurrentHp = 400;
            h0.BaseMaxMp = 200; h0.MaxMp = 200; h0.CurrentMp = 200;
            h0.BaseSpd = 200; h0.Spd = 200;
            h0.KnownSkills.Add(44); // 一级风暴 (type=25, AllEnemies)
            state.Party.Add(h0);

            var session = new BattleSession(_db, state, new[] { 11, 12 }, canRun: true, loseIsGameOver: false, rng: new SeededRandomSource(1));
            session.AdvanceUntilHeroTurnOrEnd();
            var aoeLogs = session.SubmitHeroAction(new BattleAction { ActorIndex = 0, Kind = ActionKind.Skill, SkillOrItemId = 44, TargetIndex = 0 });
            Assert.AreEqual(2, aoeLogs.Count, "AllEnemies skill should hit both enemies.");
            Assert.Greater(aoeLogs[0].ActionGroupId, 0);
            Assert.AreEqual(aoeLogs[0].ActionGroupId, aoeLogs[1].ActionGroupId, "All targets of one AOE cast must share ActionGroupId.");

            // Test escape sets LastBattleResult == 0 (retry up to 10 seeds to hit 50% escape)
            bool escaped = false;
            for (int seed = 1; seed <= 20 && !escaped; seed++)
            {
                state.LastBattleResult = 1;
                var escSession = new BattleSession(_db, state, new[] { 11 }, canRun: true, loseIsGameOver: false, rng: new SeededRandomSource(seed));
                escSession.AdvanceUntilHeroTurnOrEnd();
                escSession.SubmitHeroAction(new BattleAction { ActorIndex = 0, Kind = ActionKind.Run, TargetIndex = 0 });
                if (escSession.Outcome == BattleOutcome.Escaped)
                {
                    escaped = true;
                    Assert.AreEqual(0, state.LastBattleResult, "Successful escape must set LastBattleResult = 0 per j.java:222.");
                }
            }
            Assert.IsTrue(escaped);
        }

        [Test]
        public void ScriptVM_InfoCommand_EmitsNarratorSpeakerIdMinusOne()
        {
            var state = new GameState("rc1", _db.Manifest.FlagCount);
            state.Party.Add(PartyMemberState.FromActorDef(_db.GetActor(1)));
            var sc1006 = _db.GetScene(1006);
            var vm = new ScriptVM(_db, state, sc1006);
            vm.Load(new List<List<string>> { new List<string> { "info", "亚辛大陆东北部" } });

            var y = vm.Step();
            Assert.AreEqual(ScriptYieldKind.Info, y.Kind);
            Assert.AreEqual(-1, y.SpeakerId, "info command must emit SpeakerId = -1 so UI never displays hero portrait for narrator.");
            Assert.AreEqual("旁白", y.SpeakerName);
            Assert.AreEqual("亚辛大陆东北部", y.Text);
        }

        [Test]
        public void BattleEngine_CannotRunInBossBattle_DoesNotConsumeHeroTurn()
        {
            var state = new GameState("rc1", _db.Manifest.FlagCount);
            var h0 = PartyMemberState.FromActorDef(_db.GetActor(1));
            h0.BaseSpd = 99; h0.Spd = 99;
            state.Party.Add(h0);

            var session = new BattleSession(_db, state, new[] { 14 }, canRun: false, loseIsGameOver: true, rng: new SeededRandomSource(5));
            session.AdvanceUntilHeroTurnOrEnd();
            Assert.AreSame(session.Heroes[0], session.WaitingHero);
            int scoreBefore = session.Heroes[0].ActionScore;

            var runAction = new BattleAction { ActorIndex = 0, Kind = ActionKind.Run, TargetIndex = 0 };
            Assert.IsFalse(session.CanExecuteHeroAction(session.Heroes[0], runAction, out string reason));
            Assert.IsNotEmpty(reason);

            var logs = session.SubmitHeroAction(runAction);
            Assert.AreEqual(0, logs.Count, "Disallowed run in Boss fight must emit zero execution logs (j.java:410).");
            Assert.AreSame(session.Heroes[0], session.WaitingHero, "Disallowed run must keep WaitingHero intact.");
            Assert.AreEqual(scoreBefore, session.Heroes[0].ActionScore, "Disallowed run must not zero ActionScore.");
            Assert.IsFalse(session.Heroes[0].HasActedThisRound, "Disallowed run must not mark hero as having acted.");
            Assert.AreEqual(BattleOutcome.Ongoing, session.Outcome);
        }

        [Test]
        public void BattleEngine_ReviveSkill_RejectsWhenNoDeadAlly_AndSucceedsWhenDead()
        {
            var state = new GameState("rc1", _db.Manifest.FlagCount);
            var caster = PartyMemberState.FromActorDef(_db.GetActor(2));
            caster.BaseMaxMp = 100; caster.MaxMp = 100; caster.CurrentMp = 60;
            caster.BaseSpd = 90; caster.Spd = 90;
            caster.KnownSkills.Add(72); // 灵魂召唤 (MP 25, DeadAlly)
            var ally = PartyMemberState.FromActorDef(_db.GetActor(1));
            ally.BaseMaxHp = 150; ally.MaxHp = 150; ally.CurrentHp = 150;
            state.Party.Add(caster);
            state.Party.Add(ally);

            var session = new BattleSession(_db, state, new[] { 26 }, canRun: true, loseIsGameOver: false, rng: new SeededRandomSource(9));
            session.AdvanceUntilHeroTurnOrEnd();
            Assert.AreSame(session.Heroes[0], session.WaitingHero);

            // 1. All allies alive -> Revive skill must be rejected without spending MP or turn!
            var reviveAct = new BattleAction { ActorIndex = 0, Kind = ActionKind.Skill, SkillOrItemId = 72, TargetIndex = 1 };
            Assert.IsFalse(session.CanExecuteHeroAction(session.Heroes[0], reviveAct, out _));
            var rejected = session.SubmitHeroAction(reviveAct);
            Assert.AreEqual(0, rejected.Count);
            Assert.AreEqual(60, session.Heroes[0].Mp, "Rejected revive skill must not spend MP.");
            Assert.AreSame(session.Heroes[0], session.WaitingHero, "Rejected revive skill must preserve hero turn.");

            // 2. Ally falls -> Revive skill now succeeds, spends 25 MP, revives ally and lets them act same round!
            session.Heroes[1].Hp = 0;
            session.Heroes[1].ActionScore = 0;
            Assert.IsTrue(session.CanExecuteHeroAction(session.Heroes[0], reviveAct, out _));
            var okLogs = session.SubmitHeroAction(reviveAct);
            Assert.AreEqual(1, okLogs.Count);
            Assert.IsTrue(okLogs[0].IsRevive);
            Assert.AreEqual(35, session.Heroes[0].Mp);
            Assert.IsTrue(session.Heroes[1].IsAlive);
            Assert.Greater(session.Heroes[1].ActionScore, 0);
        }

        [Test]
        public void BattleEngine_VictoryLevelUp_RevivesDeadHero_CapturesDelta_AndRespectsCaps()
        {
            var state = new GameState("rc1", _db.Manifest.FlagCount);
            var h0 = PartyMemberState.FromActorDef(_db.GetActor(1));
            h0.BaseAtk = 999; h0.Atk = 999; h0.BaseSpd = 99; h0.Spd = 99;
            h0.Level = 28; // Already at max level cap!
            var h1 = PartyMemberState.FromActorDef(_db.GetActor(2));
            h1.Level = 2; // Lv.2 -> Lv.3 teaches Lisa skill #40 (一级火焰) per learn_table.json
            h1.CurrentHp = 0; // Starts dead to test j.java:325-327 dead-hero level-up revival!
            h1.CurrentMp = 0;
            state.Party.Add(h0);
            state.Party.Add(h1);

            // Enemy #14 (扎鲁) grants plenty of EXP for lv2 -> lv3 (single-level-per-victory cap)
            var session = new BattleSession(_db, state, new[] { 14 }, canRun: false, loseIsGameOver: true, rng: new SeededRandomSource(3));
            session.Enemies[0].Hp = 1;
            session.AdvanceUntilHeroTurnOrEnd();

            var logs = session.SubmitHeroAction(new BattleAction { ActorIndex = 0, Kind = ActionKind.Attack, TargetIndex = 0 });
            Assert.AreEqual(BattleOutcome.Victory, session.Outcome);
            Assert.IsNotNull(session.Reward);

            // Hero 0 stays capped at Lv.28; Hero 1 levels up exactly once (Lv.2 -> Lv.3) and revives at full HP/MP!
            Assert.AreEqual(28, h0.Level);
            Assert.AreEqual(3, h1.Level, "Original j.java:257 grants at most 1 level-up per victory.");
            Assert.AreEqual(h1.MaxHp, h1.CurrentHp, "Dead hero leveling up must revive with full HP (j.java:325-327).");
            Assert.AreEqual(h1.MaxMp, h1.CurrentMp, "Dead hero leveling up must restore full MP.");

            Assert.AreEqual(1, session.Reward.LevelUpDeltas.Count);
            var delta = session.Reward.LevelUpDeltas[0];
            Assert.AreEqual(1, delta.HeroIndex);
            Assert.AreEqual(2, delta.LevelBefore);
            Assert.AreEqual(3, delta.LevelAfter);
            Assert.IsTrue(delta.WasRevivedByLevelUp);
            Assert.Greater(delta.MaxHpAfter, delta.MaxHpBefore);
            Assert.Greater(delta.AtkAfter, delta.AtkBefore);
            Assert.Contains(40, delta.LearnedSkillIds, "Lisa Lv.3 must learn skill #40 (一级火焰) and expose it in HeroLevelUpDelta.");
            Assert.Contains("一级火焰", delta.LearnedSkillNames);
        }

        [Test]
        public void BattleEngine_BuffTicksAfterRoundRefill_AndTieBreaksHeroBeforeEnemy()
        {
            var state = new GameState("rc1", _db.Manifest.FlagCount);
            var h0 = PartyMemberState.FromActorDef(_db.GetActor(1));
            h0.BaseSpd = 30; h0.Spd = 30; h0.BaseMaxHp = 500; h0.MaxHp = 500; h0.CurrentHp = 500;
            h0.BaseMaxMp = 100; h0.MaxMp = 100; h0.CurrentMp = 100;
            h0.KnownSkills.Add(53); // 愤怒一击: ATK +28 for 2 turns
            state.Party.Add(h0);

            var session = new BattleSession(_db, state, new[] { 13 }, canRun: false, loseIsGameOver: false, rng: new SeededRandomSource(4));
            session.Enemies[0].Spd = 30;
            session.Enemies[0].ActionScore = 30; // Exact speed tie!

            // Equal speed: Hero MUST act before Enemy (j.java:562)
            var pre = session.AdvanceUntilHeroTurnOrEnd();
            Assert.AreEqual(0, pre.Count, "On equal speed tie, Hero must act before Enemy.");
            Assert.AreSame(session.Heroes[0], session.WaitingHero);

            // Cast 愤怒一击 (ATK +28, 2 turns) in Round 1
            int baseAtk = session.Heroes[0].Atk;
            session.SubmitHeroAction(new BattleAction { ActorIndex = 0, Kind = ActionKind.Skill, SkillOrItemId = 53, TargetIndex = 0 });
            Assert.AreEqual(2, session.Heroes[0].AtkBuffTurns);
            Assert.AreEqual(baseAtk + 28, session.Heroes[0].EffectiveAtk);

            // Round 2 starts: buff ticks down 2 -> 1 (still active!)
            session.AdvanceUntilHeroTurnOrEnd();
            Assert.AreEqual(2, session.TurnNumber);
            Assert.AreEqual(1, session.Heroes[0].AtkBuffTurns);
            Assert.AreEqual(baseAtk + 28, session.Heroes[0].EffectiveAtk);

            // Round 3 starts: buff ticks down 1 -> 0 and clears flat bonus!
            session.SubmitHeroAction(new BattleAction { ActorIndex = 0, Kind = ActionKind.Attack, TargetIndex = 0 });
            session.AdvanceUntilHeroTurnOrEnd();
            Assert.AreEqual(3, session.TurnNumber);
            Assert.AreEqual(0, session.Heroes[0].AtkBuffTurns);
            Assert.AreEqual(baseAtk, session.Heroes[0].EffectiveAtk);
        }

        [Test]
        public void BattleEngine_PeekEnemyNextSkillId_AndTurnOrderDetailed_AreReadOnly()
        {
            var state = new GameState("rc1", _db.Manifest.FlagCount);
            var h0 = PartyMemberState.FromActorDef(_db.GetActor(1));
            h0.BaseSpd = 50; h0.Spd = 50; h0.BaseMaxHp = 999; h0.MaxHp = 999; h0.CurrentHp = 999;
            state.Party.Add(h0);

            // Boss #21 巴拉姆 skillsOrAi = [168, 164, 0, 164, 167]
            var session = new BattleSession(_db, state, new[] { 21 }, canRun: false, loseIsGameOver: false, rng: new SeededRandomSource(2));
            session.Enemies[0].Spd = 20;
            session.Enemies[0].ActionScore = 20;
            session.AdvanceUntilHeroTurnOrEnd();

            int cycleBefore = session.Enemies[0].AiCycleIndex;
            Assert.AreEqual(168, session.PeekEnemyNextSkillId(0), "Peek must read upcoming skill #168.");
            Assert.AreEqual(cycleBefore, session.Enemies[0].AiCycleIndex, "Peek must never mutate AiCycleIndex.");

            // If enemy has insufficient MP, Peek must return 0 (falls back to basic attack)
            int mpBackup = session.Enemies[0].Mp;
            session.Enemies[0].Mp = 0;
            Assert.AreEqual(0, session.PeekEnemyNextSkillId(0));
            session.Enemies[0].Mp = mpBackup;

            // Detailed turn order separates current round (2 active) vs next round preview
            var slots = session.GetPredictedTurnOrderDetailed(4, out int currentRoundCount);
            Assert.AreEqual(2, currentRoundCount);
            Assert.AreEqual(4, slots.Count);
            Assert.IsTrue(slots[0].IsPlayer);
            Assert.IsFalse(slots[1].IsPlayer);
            Assert.IsTrue(slots[2].IsPlayer);
            Assert.IsFalse(slots[3].IsPlayer);
        }

        [Test]
        public void ContentPack_BossClassification_SeparatesTrueBossesFromRandomEncounters()
        {
            var randomEncounterIds = new HashSet<int>();
            foreach (var sc in _db.Scenes.Values)
            {
                if (sc.EncounterTable?.Entries == null) continue;
                foreach (var entry in sc.EncounterTable.Entries)
                    randomEncounterIds.Add(entry.EnemyId);
            }

            foreach (int wildId in randomEncounterIds)
            {
                var def = _db.GetActor(wildId);
                Assert.IsNotNull(def);
                Assert.IsFalse(def.IsBoss, $"Random-encounter wild monster #{wildId} ({def.Name}) must not be tagged isBoss=true.");
            }

            int epicCount = 0;
            int storyCount = 0;
            foreach (var actor in _db.Actors.Values)
            {
                if (!actor.IsBoss) continue;
                Assert.IsFalse(actor.IsPlayable, $"Playable hero #{actor.Id} cannot be a Boss.");
                Assert.IsNotEmpty(actor.BossTitle, $"Boss #{actor.Id} ({actor.Name}) must have a BossTitle.");
                if (actor.IsEpicBoss) epicCount++;
                else if (actor.BossTier == "StoryBoss") storyCount++;
                else Assert.Fail($"Boss #{actor.Id} ({actor.Name}) has invalid BossTier '{actor.BossTier}'.");
            }

            Assert.AreEqual(11, epicCount, "Expected 11 EpicBoss entries across all 4 chapters.");
            Assert.AreEqual(6, storyCount, "Expected 6 StoryBoss entries across all 4 chapters.");
            Assert.IsTrue(_db.GetActor(10).IsEpicBoss);
            Assert.IsTrue(_db.GetActor(14).IsEpicBoss);
            Assert.AreEqual("StoryBoss", _db.GetActor(13).BossTier);
        }
    }
}
