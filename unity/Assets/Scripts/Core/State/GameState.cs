using System;
using System.Collections.Generic;
using RainbowEngine.Core.Models;

namespace RainbowEngine.Core.State
{
    public sealed class PartyMemberState
    {
        public int ActorId;
        public string Name;
        public int ClassId;
        public int Level;
        public int Exp;

        // Base stats (level growth writes ONLY here; equipment never lost on level-up — exact l.java d[idx][0])
        public int BaseMaxHp;
        public int BaseMaxMp;
        public int BaseAtk;
        public int BaseDef;
        public int BaseSpd;

        // Effective stats = ((Base + EquipFlat) * EquipPct) / 100 (exact l.java d[idx][3])
        public int CurrentHp;
        public int MaxHp;
        public int CurrentMp;
        public int MaxMp;
        public int Atk;
        public int Def;
        public int Spd;

        public List<int> KnownSkills = new List<int>();
        public Dictionary<int, int> EquippedItems = new Dictionary<int, int>(); // equipSlot (0..4) -> itemId

        public void EnsureBaseStatsInitialized()
        {
            if (BaseMaxHp <= 0 && MaxHp > 0) BaseMaxHp = MaxHp;
            if (BaseMaxMp <= 0 && MaxMp > 0) BaseMaxMp = MaxMp;
            if (BaseAtk <= 0 && Atk > 0) BaseAtk = Atk;
            if (BaseDef <= 0 && Def > 0) BaseDef = Def;
            if (BaseSpd <= 0 && Spd > 0) BaseSpd = Spd;
        }

        /// <summary>
        /// Exact 1:1 original l.java:429-457 equipment stat aggregation:
        /// Effective[stat] = ((Base[stat] + SumFlat) * (100 + SumPct)) / 100
        /// </summary>
        public void RecalculateEffectiveStats(IReadOnlyDictionary<int, ItemDef> itemsDb)
        {
            EnsureBaseStatsInitialized();
            int fHp = 0, fMp = 0, fAtk = 0, fDef = 0, fSpd = 0;
            int pHp = 100, pMp = 100, pAtk = 100, pDef = 100, pSpd = 100;

            if (EquippedItems != null && itemsDb != null)
            {
                foreach (var kv in EquippedItems)
                {
                    if (!itemsDb.TryGetValue(kv.Value, out var eq) || eq == null || eq.EquipBonuses == null) continue;
                    foreach (var b in eq.EquipBonuses)
                    {
                        switch (b.StatIdx)
                        {
                            case 2: if (b.IsPercent) pHp += b.Delta; else fHp += b.Delta; break;
                            case 4: if (b.IsPercent) pMp += b.Delta; else fMp += b.Delta; break;
                            case 6: if (b.IsPercent) pAtk += b.Delta; else fAtk += b.Delta; break;
                            case 7: if (b.IsPercent) pDef += b.Delta; else fDef += b.Delta; break;
                            case 8: if (b.IsPercent) pSpd += b.Delta; else fSpd += b.Delta; break;
                        }
                    }
                }
            }

            MaxHp = Math.Max(1, ((BaseMaxHp + fHp) * Math.Max(10, pHp)) / 100);
            MaxMp = Math.Max(0, ((BaseMaxMp + fMp) * Math.Max(10, pMp)) / 100);
            Atk = Math.Max(1, ((BaseAtk + fAtk) * Math.Max(10, pAtk)) / 100);
            Def = Math.Max(0, ((BaseDef + fDef) * Math.Max(10, pDef)) / 100);
            Spd = Math.Max(1, ((BaseSpd + fSpd) * Math.Max(10, pSpd)) / 100);

            CurrentHp = Math.Min(CurrentHp, MaxHp);
            CurrentMp = Math.Min(CurrentMp, MaxMp);
        }

        public bool EquipItem(ItemDef equip, IReadOnlyDictionary<int, ItemDef> itemsDb)
        {
            if (equip == null || !equip.IsEquipment) return false;
            if (equip.ClassMask > 0 && equip.ClassMask != ClassId) return false;
            if (EquippedItems == null) EquippedItems = new Dictionary<int, int>();
            int slot = equip.Type - 10;
            EquippedItems[slot] = equip.Id;
            RecalculateEffectiveStats(itemsDb);
            return true;
        }

        public bool CanEquip(ItemDef equip)
        {
            if (equip == null || !equip.IsEquipment) return false;
            return equip.ClassMask <= 0 || equip.ClassMask == ClassId;
        }

        public int UnequipSlot(int slot, IReadOnlyDictionary<int, ItemDef> itemsDb)
        {
            if (EquippedItems == null || !EquippedItems.TryGetValue(slot, out int oldId)) return 0;
            EquippedItems.Remove(slot);
            RecalculateEffectiveStats(itemsDb);
            return oldId;
        }

        public static PartyMemberState FromActorDef(ActorDef def)
        {
            return new PartyMemberState
            {
                ActorId = def.Id,
                Name = def.Name,
                ClassId = def.ClassId,
                Level = Math.Max(1, def.Level),
                Exp = 0,
                BaseMaxHp = def.MaxHp,
                BaseMaxMp = def.MaxMp,
                BaseAtk = def.Atk,
                BaseDef = def.Def,
                BaseSpd = def.Spd,
                CurrentHp = def.MaxHp,
                MaxHp = def.MaxHp,
                CurrentMp = def.MaxMp,
                MaxMp = def.MaxMp,
                Atk = def.Atk,
                Def = def.Def,
                Spd = def.Spd,
                KnownSkills = new List<int>(def.SkillsOrAi ?? new List<int>()),
            };
        }
    }

    public sealed class GameState
    {
        public string PackId;
        public int CurrentSceneId;
        public int PlayerX;
        public int PlayerY;
        public int PlayerDir;
        public int PlayerSpriteId = 1;
        public int Gold;
        public int StepsSinceEncounter;

        public int LastChoiceIndex = -1;
        public int LastBattleResult = 0;
        public bool Chapter1FinaleCompleted;

        public List<PartyMemberState> Party = new List<PartyMemberState>();
        public Dictionary<int, int> Inventory = new Dictionary<int, int>();
        public Dictionary<int, List<int>> HiddenNpcsByScene = new Dictionary<int, List<int>>();
        public bool[] Flags;

        public GameState()
        {
            PackId = "rc1";
            Flags = new bool[154];
        }

        public GameState(string packId, int flagCount = 154)
        {
            PackId = packId;
            Flags = new bool[Math.Max(1, flagCount)];
        }

        public void MarkSceneNpcHidden(int sceneId, int npcId)
        {
            if (HiddenNpcsByScene == null) HiddenNpcsByScene = new Dictionary<int, List<int>>();
            if (!HiddenNpcsByScene.TryGetValue(sceneId, out var list))
            {
                list = new List<int>();
                HiddenNpcsByScene[sceneId] = list;
            }
            if (!list.Contains(npcId)) list.Add(npcId);
        }

        public bool IsSceneNpcHidden(int sceneId, int npcId)
        {
            return HiddenNpcsByScene != null
                && HiddenNpcsByScene.TryGetValue(sceneId, out var list)
                && list.Contains(npcId);
        }

        public bool GetFlag(int flagId)
        {
            return flagId >= 0 && flagId < Flags.Length && Flags[flagId];
        }

        public void SetFlag(int flagId, bool value)
        {
            if (flagId < 0) return;
            if (flagId >= Flags.Length)
            {
                Array.Resize(ref Flags, flagId + 1);
            }
            Flags[flagId] = value;
        }

        public int GetItemCount(int itemId)
        {
            return Inventory.TryGetValue(itemId, out var count) ? count : 0;
        }

        public void AddItem(int itemId, int delta)
        {
            var next = GetItemCount(itemId) + delta;
            if (next <= 0)
            {
                Inventory.Remove(itemId);
            }
            else
            {
                Inventory[itemId] = next;
            }
        }
    }
}
