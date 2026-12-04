using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;

namespace RainbowEngine.Core.State
{
    public sealed class SaveSlotData
    {
        public int Version = 1;
        public int SlotIndex;
        public string SavedAtUtc;
        public string SceneName;
        public string ChapterTitle;
        public int LeadLevel;
        public string LeadName;
        public int Gold;
        public int PartyCount;
        public GameState State;
    }

    public sealed class SaveSlotSummary
    {
        public int SlotIndex;
        public bool Exists;
        public string SavedAtUtc;
        public string SceneName;
        public string ChapterTitle;
        public string LeadName;
        public int LeadLevel;
        public int Gold;
        public int PartyCount;
    }

    /// <summary>
    /// Engine-agnostic JSON Save/Load system + Field Inventory/Equipment/Shop operations.
    /// Slot 0 = Auto-Save, Slots 1..3 = Manual Save Slots.
    /// </summary>
    public static class SaveSystem
    {
        public const int AutoSaveSlot = 0;
        public const int ManualSlotCount = 3;

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
        };

        public static string GetSlotPath(string saveRootDir, int slotIndex)
        {
            return Path.Combine(saveRootDir, slotIndex == AutoSaveSlot ? "autosave.json" : $"slot_{slotIndex}.json");
        }

        public static SaveSlotData SaveToDirectory(string saveRootDir, int slotIndex, GameState state, ContentDatabase db)
        {
            if (string.IsNullOrWhiteSpace(saveRootDir)) throw new ArgumentException("saveRootDir required");
            if (state == null) throw new ArgumentNullException(nameof(state));

            Directory.CreateDirectory(saveRootDir);
            var scene = db?.GetScene(state.CurrentSceneId);
            var guide = QuestGuideResolver.Resolve(state, db);
            var lead = state.Party != null && state.Party.Count > 0 ? state.Party[0] : null;

            var data = new SaveSlotData
            {
                Version = 1,
                SlotIndex = slotIndex,
                SavedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
                SceneName = scene != null ? $"SC{scene.Id} · {scene.Name}" : $"SC{state.CurrentSceneId}",
                ChapterTitle = guide.ChapterTitle,
                LeadName = lead != null ? lead.Name : "阿凯",
                LeadLevel = lead != null ? lead.Level : 1,
                Gold = state.Gold,
                PartyCount = state.Party?.Count ?? 0,
                State = state,
            };

            string json = JsonConvert.SerializeObject(data, JsonSettings);
            string path = GetSlotPath(saveRootDir, slotIndex);
            string tmpPath = path + ".tmp";
            File.WriteAllText(tmpPath, json);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmpPath, path);
            return data;
        }

        public static SaveSlotData LoadFromDirectory(string saveRootDir, int slotIndex, ContentDatabase db)
        {
            string path = GetSlotPath(saveRootDir, slotIndex);
            if (!File.Exists(path)) return null;
            string json = File.ReadAllText(path);
            var data = JsonConvert.DeserializeObject<SaveSlotData>(json);
            if (data?.State == null) return null;

            if (data.State.Party == null) data.State.Party = new List<PartyMemberState>();
            if (data.State.Inventory == null) data.State.Inventory = new Dictionary<int, int>();
            if (data.State.HiddenNpcsByScene == null) data.State.HiddenNpcsByScene = new Dictionary<int, List<int>>();
            if (data.State.Flags == null || data.State.Flags.Length < 154)
            {
                var nextFlags = new bool[Math.Max(154, data.State.Flags?.Length ?? 0)];
                if (data.State.Flags != null) Array.Copy(data.State.Flags, nextFlags, data.State.Flags.Length);
                data.State.Flags = nextFlags;
            }

            if (db != null)
            {
                foreach (var pm in data.State.Party)
                {
                    if (pm.KnownSkills == null) pm.KnownSkills = new List<int>();
                    if (pm.EquippedItems == null) pm.EquippedItems = new Dictionary<int, int>();
                    pm.RecalculateEffectiveStats(db.Items);
                }
            }
            return data;
        }

        public static List<SaveSlotSummary> ListSlots(string saveRootDir)
        {
            var list = new List<SaveSlotSummary>();
            for (int slot = 0; slot <= ManualSlotCount; slot++)
            {
                string path = GetSlotPath(saveRootDir, slot);
                if (!File.Exists(path))
                {
                    list.Add(new SaveSlotSummary { SlotIndex = slot, Exists = false });
                    continue;
                }
                try
                {
                    var d = JsonConvert.DeserializeObject<SaveSlotData>(File.ReadAllText(path));
                    list.Add(new SaveSlotSummary
                    {
                        SlotIndex = slot,
                        Exists = d?.State != null,
                        SavedAtUtc = d?.SavedAtUtc ?? "",
                        SceneName = d?.SceneName ?? "",
                        ChapterTitle = d?.ChapterTitle ?? "",
                        LeadName = d?.LeadName ?? "阿凯",
                        LeadLevel = d?.LeadLevel ?? 1,
                        Gold = d?.Gold ?? 0,
                        PartyCount = d?.PartyCount ?? 0,
                    });
                }
                catch
                {
                    list.Add(new SaveSlotSummary { SlotIndex = slot, Exists = false });
                }
            }
            return list;
        }

        public static bool HasAnySave(string saveRootDir)
        {
            if (string.IsNullOrWhiteSpace(saveRootDir) || !Directory.Exists(saveRootDir)) return false;
            for (int slot = 0; slot <= ManualSlotCount; slot++)
            {
                if (File.Exists(GetSlotPath(saveRootDir, slot))) return true;
            }
            return false;
        }

        // ---- Pure C# Field Shop / Equipment / Consumable Operations ----

        public static int GetSellPrice(ItemDef item)
        {
            if (item == null || item.Price <= 0) return 0;
            return Math.Max(1, item.Price / 2);
        }

        public static bool TryBuyItem(GameState state, ContentDatabase db, int itemId, out string message)
        {
            var item = db?.GetItem(itemId);
            if (state == null || item == null) { message = "无效物品"; return false; }
            if (state.Gold < item.Price)
            {
                message = $"银币不足（需要 {item.Price}G，当前 {state.Gold}G）";
                return false;
            }
            state.Gold -= item.Price;
            state.AddItem(itemId, 1);
            message = $"购入【{item.Name}】(-{item.Price}G)";
            return true;
        }

        public static bool TrySellItem(GameState state, ContentDatabase db, int itemId, out string message)
        {
            var item = db?.GetItem(itemId);
            if (state == null || item == null) { message = "无效物品"; return false; }
            if (state.GetItemCount(itemId) <= 0) { message = "背包中无此物品"; return false; }
            if (item.Price <= 0 || item.Type == 3) // Key story items cannot be sold
            {
                message = $"【{item.Name}】是贵重剧情物品，无法出售";
                return false;
            }
            int gain = GetSellPrice(item);
            state.AddItem(itemId, -1);
            state.Gold += gain;
            message = $"售出【{item.Name}】(+{gain}G)";
            return true;
        }

        public static bool TryEquipFromInventory(GameState state, ContentDatabase db, int memberIndex, int itemId, out string message)
        {
            if (state == null || db == null || memberIndex < 0 || memberIndex >= state.Party.Count)
            {
                message = "无效角色";
                return false;
            }
            if (state.GetItemCount(itemId) <= 0) { message = "背包中没有该装备"; return false; }
            var item = db.GetItem(itemId);
            var member = state.Party[memberIndex];
            if (item == null || !item.IsEquipment) { message = "该物品不可装备"; return false; }
            if (!member.CanEquip(item))
            {
                message = $"{member.Name} 无法装备【{item.Name}】";
                return false;
            }

            int slot = item.Type - 10;
            int prevId = member.UnequipSlot(slot, db.Items);
            if (prevId > 0) state.AddItem(prevId, 1);

            state.AddItem(itemId, -1);
            member.EquipItem(item, db.Items);
            message = $"{member.Name} 已装备【{item.Name}】";
            return true;
        }

        public static bool TryUnequipToInventory(GameState state, ContentDatabase db, int memberIndex, int slot, out string message)
        {
            if (state == null || db == null || memberIndex < 0 || memberIndex >= state.Party.Count)
            {
                message = "无效角色";
                return false;
            }
            var member = state.Party[memberIndex];
            int oldId = member.UnequipSlot(slot, db.Items);
            if (oldId <= 0) { message = "该部位未穿戴装备"; return false; }
            state.AddItem(oldId, 1);
            var oldItem = db.GetItem(oldId);
            message = $"{member.Name} 卸下了【{oldItem?.Name ?? ("#" + oldId)}】";
            return true;
        }

        public static bool TryUseFieldConsumable(GameState state, ContentDatabase db, int itemId, int memberIndex, out string message)
        {
            if (state == null || db == null || memberIndex < 0 || memberIndex >= state.Party.Count)
            {
                message = "无效目标";
                return false;
            }
            if (state.GetItemCount(itemId) <= 0) { message = "数量不足"; return false; }
            var item = db.GetItem(itemId);
            if (item == null || !item.IsBattleConsumable) { message = "该道具无法在战外使用"; return false; }

            var target = state.Party[memberIndex];
            target.RecalculateEffectiveStats(db.Items);

            int hpGain = 0;
            int mpGain = 0;
            if (item.EffectKind == "Revive" || item.ResolveTargetScope() == "DeadAlly")
            {
                if (target.CurrentHp > 0)
                {
                    message = $"{target.Name} 当前状态正常，无需复活";
                    return false;
                }
                hpGain = Math.Max(1, item.Power > 0 ? item.Power : target.MaxHp / 2);
                target.CurrentHp = Math.Min(target.MaxHp, hpGain);
            }
            else if (item.EffectKind == "RestoreMp" || item.EffectKind == "HealMp")
            {
                if (target.CurrentMp >= target.MaxMp) { message = $"{target.Name} MP 已满"; return false; }
                int before = target.CurrentMp;
                int add = item.Power > 0 ? item.Power : 40;
                target.CurrentMp = Math.Min(target.MaxMp, target.CurrentMp + add);
                mpGain = target.CurrentMp - before;
            }
            else
            {
                if (target.CurrentHp >= target.MaxHp && target.CurrentMp >= target.MaxMp)
                {
                    message = $"{target.Name} HP 已满";
                    return false;
                }
                int beforeHp = target.CurrentHp;
                int addHp = item.Power > 0 ? item.Power : (item.Power < 0 ? -item.Power : 60);
                target.CurrentHp = Math.Min(target.MaxHp, target.CurrentHp + addHp);
                hpGain = target.CurrentHp - beforeHp;
            }

            state.AddItem(itemId, -1);
            message = mpGain > 0
                ? $"对 {target.Name} 使用【{item.Name}】，恢复 {mpGain} MP"
                : $"对 {target.Name} 使用【{item.Name}】，恢复 {hpGain} HP";
            return true;
        }
    }
}
