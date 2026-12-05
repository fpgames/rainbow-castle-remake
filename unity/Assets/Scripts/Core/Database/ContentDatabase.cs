using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using RainbowEngine.Core.Models;

namespace RainbowEngine.Core.Database
{
    /// <summary>
    /// Engine-agnostic ContentPack loader and O(1) lookup database.
    /// Reusable across Rainbow Castle 1, 2, 3 and spin-off packs.
    /// </summary>
    public sealed class ContentDatabase
    {
        public ContentPackManifest Manifest { get; private set; }
        public RulesConfig Rules { get; private set; }
        public TileProfilesConfig TileProfiles { get; private set; }
        public GrowthProfilesConfig GrowthProfiles { get; private set; }
        public BattleConfig BattleConfig { get; private set; }

        private readonly Dictionary<int, HashSet<int>> _waterTiles = new Dictionary<int, HashSet<int>>();
        private readonly Dictionary<int, HashSet<int>> _flatTiles = new Dictionary<int, HashSet<int>>();
        private readonly Dictionary<int, HashSet<int>> _furnitureTiles = new Dictionary<int, HashSet<int>>();
        private readonly Dictionary<int, HashSet<int>> _solidFurnitureTiles = new Dictionary<int, HashSet<int>>();
        private readonly Dictionary<int, HashSet<int>> _fenceTiles = new Dictionary<int, HashSet<int>>();
        private readonly Dictionary<int, HashSet<int>> _wallTiles = new Dictionary<int, HashSet<int>>();
        private readonly Dictionary<int, HashSet<int>> _tallWallTiles = new Dictionary<int, HashSet<int>>();
        private readonly Dictionary<int, HashSet<int>> _blockedOnlyWallTiles = new Dictionary<int, HashSet<int>>();
        private readonly Dictionary<int, TilesetElevationProfile> _tilesetProfiles = new Dictionary<int, TilesetElevationProfile>();
        private readonly Dictionary<int, Dictionary<int, BillboardPropRule>> _billboardProps = new Dictionary<int, Dictionary<int, BillboardPropRule>>();

        private readonly Dictionary<int, ActorDef> _actors = new Dictionary<int, ActorDef>();
        private readonly Dictionary<int, ItemDef> _items = new Dictionary<int, ItemDef>();
        private readonly Dictionary<int, SkillPresentationDef> _skillPresentations = new Dictionary<int, SkillPresentationDef>();
        private readonly Dictionary<int, List<LearnSkillEntry>> _learnTable = new Dictionary<int, List<LearnSkillEntry>>();
        private readonly Dictionary<int, MapDef> _maps = new Dictionary<int, MapDef>();
        private readonly Dictionary<int, SceneDef> _scenes = new Dictionary<int, SceneDef>();
        private readonly Dictionary<int, FlagDef> _flags = new Dictionary<int, FlagDef>();

        public IReadOnlyDictionary<int, ActorDef> Actors => _actors;
        public IReadOnlyDictionary<int, ItemDef> Items => _items;
        public IReadOnlyDictionary<int, SkillPresentationDef> SkillPresentations => _skillPresentations;
        public IReadOnlyDictionary<int, MapDef> Maps => _maps;
        public IReadOnlyDictionary<int, SceneDef> Scenes => _scenes;
        public IReadOnlyDictionary<int, FlagDef> Flags => _flags;

        public static ContentDatabase LoadFromDirectory(string packDirectory)
        {
            if (string.IsNullOrEmpty(packDirectory) || !Directory.Exists(packDirectory))
            {
                throw new DirectoryNotFoundException($"ContentPack directory not found: {packDirectory}");
            }

            var db = new ContentDatabase();
            db.Manifest = ReadJson<ContentPackManifest>(packDirectory, "manifest.json");
            db.Rules = ReadJson<RulesConfig>(packDirectory, "rules.json");

            var actorsDoc = ReadJson<ActorsDoc>(packDirectory, "actors.json");
            if (actorsDoc?.Actors != null)
            {
                foreach (var a in actorsDoc.Actors) db._actors[a.Id] = a;
            }

            var itemsDoc = ReadJson<ItemsDoc>(packDirectory, "items.json");
            if (itemsDoc?.Items != null)
            {
                foreach (var it in itemsDoc.Items) db._items[it.Id] = it;
            }

            var presPath = Path.Combine(packDirectory, "skill_presentations.json");
            if (File.Exists(presPath))
            {
                var presDoc = JsonConvert.DeserializeObject<SkillPresentationsDoc>(File.ReadAllText(presPath));
                if (presDoc?.Presentations != null)
                {
                    foreach (var p in presDoc.Presentations) db._skillPresentations[p.SkillId] = p;
                }
            }

            var growthPath = Path.Combine(packDirectory, "growth_profiles.json");
            db.GrowthProfiles = File.Exists(growthPath)
                ? JsonConvert.DeserializeObject<GrowthProfilesConfig>(File.ReadAllText(growthPath))
                : new GrowthProfilesConfig();

            var battleCfgPath = Path.Combine(packDirectory, "battle_config.json");
            db.BattleConfig = File.Exists(battleCfgPath)
                ? JsonConvert.DeserializeObject<BattleConfig>(File.ReadAllText(battleCfgPath))
                : new BattleConfig();

            var learnDoc = ReadJson<LearnTableDoc>(packDirectory, "learn_table.json");
            if (learnDoc?.LearnTable != null)
            {
                foreach (var kv in learnDoc.LearnTable)
                {
                    if (int.TryParse(kv.Key, out var classId))
                    {
                        db._learnTable[classId] = kv.Value ?? new List<LearnSkillEntry>();
                    }
                }
            }

            var mapsDoc = ReadJson<MapsDoc>(packDirectory, "maps.json");
            if (mapsDoc?.Maps != null)
            {
                foreach (var m in mapsDoc.Maps) db._maps[m.Id] = m;
            }

            var scenesDoc = ReadJson<ScenesDoc>(packDirectory, "scenes.json");
            if (scenesDoc?.Scenes != null)
            {
                foreach (var s in scenesDoc.Scenes) db._scenes[s.Id] = s;
            }

            var flagsDoc = ReadJson<FlagsDoc>(packDirectory, "flags.json");
            if (flagsDoc?.Flags != null)
            {
                foreach (var f in flagsDoc.Flags) db._flags[f.Id] = f;
            }

            var tileProfPath = Path.Combine(packDirectory, "tile_profiles.json");
            if (File.Exists(tileProfPath))
            {
                db.TileProfiles = JsonConvert.DeserializeObject<TileProfilesConfig>(File.ReadAllText(tileProfPath));
                if (db.TileProfiles?.Tilesets != null)
                {
                    foreach (var kv in db.TileProfiles.Tilesets)
                    {
                        if (!int.TryParse(kv.Key, out var mpId) || kv.Value == null) continue;
                        db._tilesetProfiles[mpId] = kv.Value;
                        db._waterTiles[mpId] = new HashSet<int>(kv.Value.Water ?? new List<int>());
                        db._flatTiles[mpId] = new HashSet<int>(kv.Value.FlatTiles ?? new List<int>());
                        db._furnitureTiles[mpId] = new HashSet<int>(kv.Value.Furniture ?? new List<int>());
                        db._solidFurnitureTiles[mpId] = new HashSet<int>(kv.Value.SolidFurniture ?? new List<int>());
                        db._fenceTiles[mpId] = new HashSet<int>(kv.Value.Fences ?? new List<int>());
                        db._wallTiles[mpId] = new HashSet<int>(kv.Value.Walls ?? new List<int>());
                        db._tallWallTiles[mpId] = new HashSet<int>(kv.Value.TallWalls ?? new List<int>());
                        db._blockedOnlyWallTiles[mpId] = new HashSet<int>(kv.Value.BlockedOnlyWalls ?? new List<int>());
                        var bpDict = new Dictionary<int, BillboardPropRule>();
                        if (kv.Value.BillboardProps != null)
                        {
                            foreach (var bp in kv.Value.BillboardProps) bpDict[bp.TileId] = bp;
                        }
                        db._billboardProps[mpId] = bpDict;
                    }
                }
            }
            else
            {
                db.TileProfiles = new TileProfilesConfig();
            }

            return db;
        }

        public BillboardPropRule GetBillboardPropRule(int mappicId, int tileId)
        {
            if (_billboardProps.TryGetValue(mappicId, out var dict) && dict.TryGetValue(tileId, out var rule))
                return rule;
            return null;
        }

        public float ResolveTileVisualHeight(int mappicId, int tileId, bool isBlocked, bool hasInvisiblePropNpc, bool isReachableWalkable)
        {
            var cfg = TileProfiles ?? new TileProfilesConfig();
            _tilesetProfiles.TryGetValue(mappicId, out var ts);
            float wallH = ts?.WallHeight ?? cfg.WallHeight;
            float tallWallH = ts?.TallWallHeight ?? wallH;
            float fenceH = ts?.FenceHeight ?? cfg.FurnitureHeight;
            float furnH = ts?.FurnitureHeight ?? cfg.FurnitureHeight;

            if (_waterTiles.TryGetValue(mappicId, out var waters) && waters.Contains(tileId))
                return cfg.WaterHeight;

            // Explicitly flat terrain tiles (e.g. overworld hills t22) never extrude even when a legacy map cell has collision=7
            if (_flatTiles.TryGetValue(mappicId, out var flatTiles) && flatTiles.Contains(tileId))
                return cfg.DefaultWalkableHeight;

            // Structural 3D walls, fences, mountains, and always-solid furniture must ALWAYS rise
            // even where original 2005 J2ME maps left collision=0 on wall interiors/edges.
            if (_tallWallTiles.TryGetValue(mappicId, out var tallWalls) && tallWalls.Contains(tileId))
                return tallWallH;
            if (_wallTiles.TryGetValue(mappicId, out var walls) && walls.Contains(tileId))
                return wallH;
            if (_fenceTiles.TryGetValue(mappicId, out var fences) && fences.Contains(tileId))
                return fenceH;
            if (_solidFurnitureTiles.TryGetValue(mappicId, out var solidFurns) && solidFurns.Contains(tileId))
                return furnH;

            // Never extrude dual-purpose walkable tiles (door thresholds, decorative floor tiles, overworld shrines)
            if (isReachableWalkable && !hasInvisiblePropNpc)
                return cfg.DefaultWalkableHeight;

            if (_blockedOnlyWallTiles.TryGetValue(mappicId, out var blockedWalls) && blockedWalls.Contains(tileId))
                return wallH;
            if (_furnitureTiles.TryGetValue(mappicId, out var furns) && furns.Contains(tileId))
                return furnH;
            if (hasInvisiblePropNpc)
                return furnH;
            return isBlocked ? cfg.DefaultBlockedHeight : cfg.DefaultWalkableHeight;
        }

        public ActorDef GetActor(int id) => _actors.TryGetValue(id, out var v) ? v : null;
        public ItemDef GetItem(int id) => _items.TryGetValue(id, out var v) ? v : null;
        public SkillPresentationDef GetSkillPresentation(int skillId) => _skillPresentations.TryGetValue(skillId, out var v) ? v : null;
        public MapDef GetMap(int id) => _maps.TryGetValue(id, out var v) ? v : null;
        public SceneDef GetScene(int id) => _scenes.TryGetValue(id, out var v) ? v : null;
        public FlagDef GetFlag(int id) => _flags.TryGetValue(id, out var v) ? v : null;

        /// <summary>
        /// Resolves the exact data-driven presentation timeline for any battle action.
        /// Priority: explicit skillId entry -> crit/basic-attack preset -> safe default.
        /// </summary>
        public SkillPresentationDef ResolveSkillPresentation(
            int skillId, bool actorIsPlayer, bool isCrit, bool isHeal, int actorBasicAttackPresId = 0)
        {
            if (skillId == -1)
            {
                if (_skillPresentations.TryGetValue(-1, out var defPres)) return defPres;
                return new SkillPresentationDef
                {
                    SkillId = -1, Label = "防御", ActionStyle = "SelfAura", VfxKey = "defend",
                    HitTime = 0.22f, Hitstop = 0f, ReleaseTime = 0.92f, ShakeAmp = 0f, ShakeDur = 0f, CameraCue = "None",
                };
            }

            if (skillId > 0 && _skillPresentations.TryGetValue(skillId, out var exact))
                return exact;

            if (skillId == 0)
            {
                if (isCrit && _skillPresentations.TryGetValue(-2, out var critPres))
                    return critPres;
                if (actorBasicAttackPresId != 0 && _skillPresentations.TryGetValue(actorBasicAttackPresId, out var actorAtk))
                    return actorAtk;
                int key = actorIsPlayer ? 0 : -10;
                if (_skillPresentations.TryGetValue(key, out var stdAtk))
                    return stdAtk;
                return new SkillPresentationDef
                {
                    SkillId = key, Label = actorIsPlayer ? "普通斩击" : "怪物普攻",
                    ActionStyle = "MeleeLunge", VfxKey = actorIsPlayer ? "slash" : "hit_spark",
                    HitTime = 0.06f, Hitstop = 0.03f, ReleaseTime = 0.60f, ShakeAmp = 0.022f, ShakeDur = 0.08f, CameraCue = "None",
                };
            }

            if (isHeal)
            {
                return new SkillPresentationDef
                {
                    SkillId = skillId, Label = "回复", ActionStyle = "SelfAura", VfxKey = "heal",
                    HitTime = 0.42f, Hitstop = 0f, ReleaseTime = 1.20f, ShakeAmp = 0f, ShakeDur = 0f, CameraCue = "None",
                };
            }

            return new SkillPresentationDef
            {
                SkillId = skillId, Label = "法术", ActionStyle = "StepCast", VfxKey = "holy",
                HitTime = 0.34f, Hitstop = 0.045f, ReleaseTime = 1.15f, ShakeAmp = 0.040f, ShakeDur = 0.11f, CameraCue = "SubtleBreath",
            };
        }

        public void UpsertActor(ActorDef actor)
        {
            if (actor == null) return;
            _actors[actor.Id] = actor;
        }

        public bool RemoveActor(int id) => _actors.Remove(id);

        public void UpsertItem(ItemDef item)
        {
            if (item == null) return;
            _items[item.Id] = item;
        }

        public void UpsertSkillPresentation(SkillPresentationDef pres)
        {
            if (pres == null) return;
            _skillPresentations[pres.SkillId] = pres;
        }

        public bool RemoveSkillPresentation(int skillId) => _skillPresentations.Remove(skillId);

        public void SaveMutableTables(string packDirectory, string mirrorDirectory = null)
        {
            var actorsList = new List<ActorDef>(_actors.Values);
            actorsList.Sort((a, b) => a.Id.CompareTo(b.Id));
            var itemsList = new List<ItemDef>(_items.Values);
            itemsList.Sort((a, b) => a.Id.CompareTo(b.Id));
            var presList = new List<SkillPresentationDef>(_skillPresentations.Values);
            presList.Sort((a, b) => a.SkillId.CompareTo(b.SkillId));

            string actorsJson = JsonConvert.SerializeObject(new ActorsDoc { Actors = actorsList }, Formatting.Indented);
            string itemsJson = JsonConvert.SerializeObject(new ItemsDoc { Items = itemsList }, Formatting.Indented);
            string presJson = JsonConvert.SerializeObject(new SkillPresentationsDoc { Presentations = presList }, Formatting.Indented);

            WriteAll(packDirectory, actorsJson, itemsJson, presJson);
            if (!string.IsNullOrEmpty(mirrorDirectory) && Directory.Exists(mirrorDirectory))
            {
                WriteAll(mirrorDirectory, actorsJson, itemsJson, presJson);
            }
        }

        private static void WriteAll(string dir, string actorsJson, string itemsJson, string presJson)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "actors.json"), actorsJson);
            File.WriteAllText(Path.Combine(dir, "items.json"), itemsJson);
            File.WriteAllText(Path.Combine(dir, "skill_presentations.json"), presJson);
        }

        public IReadOnlyList<LearnSkillEntry> GetLearnTable(int classId)
        {
            return _learnTable.TryGetValue(classId, out var list) ? list : Array.Empty<LearnSkillEntry>();
        }

        private static T ReadJson<T>(string dir, string fileName)
        {
            var path = Path.Combine(dir, fileName);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"Missing ContentPack file: {path}");
            }
            var raw = File.ReadAllText(path);
            return JsonConvert.DeserializeObject<T>(raw);
        }
    }
}
