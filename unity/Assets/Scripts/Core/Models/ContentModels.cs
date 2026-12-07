using System.Collections.Generic;
using Newtonsoft.Json;

namespace RainbowEngine.Core.Models
{
    public sealed class ContentPackManifest
    {
        [JsonProperty("schemaVersion")] public int SchemaVersion;
        [JsonProperty("packId")] public string PackId;
        [JsonProperty("title")] public string Title;
        [JsonProperty("subtitle")] public string Subtitle;
        [JsonProperty("version")] public string Version;
        [JsonProperty("ruleset")] public string Ruleset;
        [JsonProperty("entryEventId")] public int EntryEventId;
        [JsonProperty("entrySceneId")] public int EntrySceneId;
        [JsonProperty("verticalSliceSceneId")] public int VerticalSliceSceneId;
        [JsonProperty("verticalSliceSpawn")] public SpawnPoint VerticalSliceSpawn;
        [JsonProperty("flagCount")] public int FlagCount;
    }

    public sealed class SpawnPoint
    {
        [JsonProperty("x")] public int X;
        [JsonProperty("y")] public int Y;
        [JsonProperty("dir")] public int Dir;
    }

    public sealed class RulesConfig
    {
        [JsonProperty("rulesetId")] public string RulesetId = "rc1_classic";
        [JsonProperty("maxLevel")] public int MaxLevel = 28;
        [JsonProperty("maxActiveParty")] public int MaxActiveParty = 4;
        [JsonProperty("hitRatePercent")] public int HitRatePercent = 93;
        [JsonProperty("critRatePercent")] public int CritRatePercent = 7;
        [JsonProperty("critMultiplier")] public int CritMultiplier = 2;
        [JsonProperty("physDamageScaleNum")] public int PhysDamageScaleNum = 13;
        [JsonProperty("physDamageScaleDen")] public int PhysDamageScaleDen = 10;
        [JsonProperty("magicDefDivisor")] public int MagicDefDivisor = 10;
        [JsonProperty("playerRunRatePercent")] public int PlayerRunRatePercent = 50;
        [JsonProperty("enemyRunRatePercent")] public int EnemyRunRatePercent = 7;
        [JsonProperty("sellPriceRatePercent")] public int SellPriceRatePercent = 70;
        [JsonProperty("encounterStepMin")] public int EncounterStepMin = 16;
        [JsonProperty("encounterStepMax")] public int EncounterStepMax = 21;
        [JsonProperty("encounterCountWeights")] public int[] EncounterCountWeights = { 100, 80, 60 };
        [JsonProperty("tileWorldSize")] public float TileWorldSize = 1.0f;
        [JsonProperty("defaultOrientation")] public string DefaultOrientation = "portrait_adaptive";
    }

    public sealed class DropEntry
    {
        [JsonProperty("item_id")] public int ItemId;
        [JsonProperty("chance_pct")] public int ChancePercent;
    }

    public sealed class ActorDef
    {
        [JsonProperty("id")] public int Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("isPlayable")] public bool IsPlayable;
        [JsonProperty("classId")] public int ClassId;
        [JsonProperty("className")] public string ClassName;
        [JsonProperty("growthProfile")] public string GrowthProfile;
        [JsonProperty("fighterImgId")] public int FighterImgId;
        [JsonProperty("spriteId")] public int SpriteId;
        [JsonProperty("level")] public int Level;
        [JsonProperty("maxHp")] public int MaxHp;
        [JsonProperty("maxMp")] public int MaxMp;
        [JsonProperty("atk")] public int Atk;
        [JsonProperty("def")] public int Def;
        [JsonProperty("spd")] public int Spd;
        [JsonProperty("expReward")] public int ExpReward;
        [JsonProperty("goldReward")] public int GoldReward;
        [JsonProperty("skillsOrAi")] public List<int> SkillsOrAi = new List<int>();
        [JsonProperty("drops")] public List<DropEntry> Drops = new List<DropEntry>();
        [JsonProperty("element")] public string Element = "neutral";
        [JsonProperty("passives")] public List<string> Passives = new List<string>();

        // Unified visual & combat presentation fields (shared by both playable heroes & enemies/bosses!)
        [JsonProperty("isBoss")] public bool IsBoss;
        // Pure presentation metadata for Boss battles (does NOT alter 1:1 original 2006 combat math!)
        // bossTier: "" / "Normal" | "StoryBoss" | "EpicBoss"
        // bossTitle: e.g. "帝国猛将 · 扎鲁", "灭世魔神 · 黑暗魔神索蒙"
        [JsonProperty("bossTier")] public string BossTier = "";
        [JsonProperty("bossTitle")] public string BossTitle = "";
        [JsonProperty("portraitSprite")] public string PortraitSprite = "";
        [JsonProperty("battleSprite")] public string BattleSprite = "";
        [JsonProperty("battleWorldHeight")] public float BattleWorldHeight;
        [JsonProperty("basicAttackPresentationId")] public int BasicAttackPresentationId;
        [JsonProperty("spriteGridCols")] public int SpriteGridCols;
        [JsonProperty("spriteGridRows")] public int SpriteGridRows;

        [JsonIgnore] public bool IsEpicBoss => string.Equals(BossTier, "EpicBoss", System.StringComparison.OrdinalIgnoreCase);
        [JsonIgnore] public bool IsStoryOrEpicBoss => IsBoss || IsEpicBoss || string.Equals(BossTier, "StoryBoss", System.StringComparison.OrdinalIgnoreCase);

        // HD remaster sprites written by the pixel-hd pipeline (empty = original art).
        // fieldSprite: HD walking sheet (same frame layout as the original, N x bigger).
        // spritePixelScale: texture pixels per original pixel, so world size stays the same.
        [JsonProperty("fieldSprite")] public string FieldSprite = "";
        [JsonProperty("spritePixelScale")] public float SpritePixelScale;
    }

    public sealed class ClassGrowthRule
    {
        [JsonProperty("classId")] public int ClassId;
        [JsonProperty("name")] public string Name = "";
        [JsonProperty("hpAdd")] public int HpAdd = 3;
        [JsonProperty("hpMulNum")] public int HpMulNum = 108;
        [JsonProperty("hpMulDen")] public int HpMulDen = 100;
        [JsonProperty("mpFromHpNum")] public int MpFromHpNum = 40;
        [JsonProperty("mpFromHpDen")] public int MpFromHpDen = 100;
        [JsonProperty("mpAdd")] public int MpAdd = 2;
        [JsonProperty("atkAdd")] public int AtkAdd = 3;
        [JsonProperty("atkMulNum")] public int AtkMulNum = 104;
        [JsonProperty("atkMulDen")] public int AtkMulDen = 100;
        [JsonProperty("defFromAtkNum")] public int DefFromAtkNum = 60;
        [JsonProperty("defFromAtkDen")] public int DefFromAtkDen = 100;
        [JsonProperty("defAdd")] public int DefAdd = 3;
        [JsonProperty("spdFromAtkNum")] public int SpdFromAtkNum = 55;
        [JsonProperty("spdFromAtkDen")] public int SpdFromAtkDen = 100;
        [JsonProperty("spdAdd")] public int SpdAdd = 1;
    }

    public sealed class GrowthProfilesConfig
    {
        [JsonProperty("expBase")] public int ExpBase = 10;
        [JsonProperty("expStepAdd")] public int ExpStepAdd = 20;
        [JsonProperty("expMulNum")] public int ExpMulNum = 13;
        [JsonProperty("expMulDen")] public int ExpMulDen = 10;
        [JsonProperty("classes")] public List<ClassGrowthRule> Classes = new List<ClassGrowthRule>();
        [JsonProperty("defaultClass")] public ClassGrowthRule DefaultClass = new ClassGrowthRule();
    }

    public sealed class BattleArenaThemeDef
    {
        [JsonProperty("id")] public int Id;
        [JsonProperty("name")] public string Name = "";
        [JsonProperty("floorTex")] public string FloorTex = "BattleArt/CastleCourtyard/arena_floor_castle";
        [JsonProperty("wallTex")] public string WallTex = "BattleArt/CastleCourtyard/arena_wall_castle";
        [JsonProperty("skyTex")] public string SkyTex = "BattleArt/CastleCourtyard/arena_sky_twilight";
        [JsonProperty("stoneTint")] public float[] StoneTint = { 1f, 0.96f, 0.88f };
        [JsonProperty("ambientSky")] public float[] AmbientSky = { 0.58f, 0.62f, 0.84f };
        [JsonProperty("ambientEquator")] public float[] AmbientEquator = { 0.88f, 0.70f, 0.56f };
        [JsonProperty("ambientGround")] public float[] AmbientGround = { 0.48f, 0.36f, 0.32f };
        [JsonProperty("sunColor")] public float[] SunColor = { 1f, 0.90f, 0.72f };
        [JsonProperty("skyTint")] public float[] SkyTint = { 1.18f, 1.18f, 1.04f };
    }

    public sealed class BattleConfig
    {
        [JsonProperty("cameraDefaultPos")] public float[] CameraDefaultPos = { 0f, 3.85f, -13.20f };
        [JsonProperty("cameraDefaultLook")] public float[] CameraDefaultLook = { 0f, 0.72f, 0.35f };
        [JsonProperty("cameraDefaultFov")] public float CameraDefaultFov = 28.0f;
        [JsonProperty("cameraSkillFov")] public float CameraSkillFov = 27.5f;
        [JsonProperty("cameraCritFov")] public float CameraCritFov = 27.0f;
        [JsonProperty("heroFormations")] public Dictionary<string, List<float[]>> HeroFormations = new Dictionary<string, List<float[]>>();
        [JsonProperty("enemyFormations")] public Dictionary<string, List<float[]>> EnemyFormations = new Dictionary<string, List<float[]>>();
        [JsonProperty("arenas")] public List<BattleArenaThemeDef> Arenas = new List<BattleArenaThemeDef>();
        [JsonProperty("demoHeroIds")] public List<int> DemoHeroIds = new List<int> { 1, 2 };
        [JsonProperty("demoEnemyIds")] public List<int> DemoEnemyIds = new List<int> { 13, 26 };
    }

    public sealed class EquipBonusEntry
    {
        [JsonProperty("statIdx")] public int StatIdx; // 2=MaxHP, 4=MaxMP, 6=ATK, 7=DEF, 8=SPD
        [JsonProperty("delta")] public int Delta;
        [JsonProperty("isPercent")] public bool IsPercent;
    }

    public sealed class StatusEffectEntry
    {
        [JsonProperty("statSlot")] public int StatSlot; // 40=SPD, 41=ATK, 42=DEF
        [JsonProperty("flatBonus")] public int FlatBonus;
        [JsonProperty("turns")] public int Turns;
    }

    /// <summary>
    /// Data-driven combat skill & basic-attack presentation timeline entry.
    /// Configures action animation, pixelfx VFX key, exact hit peak frame, hitstop, and turn release time.
    /// </summary>
    public sealed class SkillPresentationDef
    {
        [JsonProperty("skillId")] public int SkillId; // 0=Hero Attack, -10=Enemy Attack, -1=Defend, -2=Crit Override, >0=Skill ID
        [JsonProperty("label")] public string Label = "";
        [JsonProperty("actionStyle")] public string ActionStyle = "StepCast"; // MeleeLunge, StepCast, JumpSlam, SelfAura
        [JsonProperty("vfxKey")] public string VfxKey = "slash";
        [JsonProperty("hitTime")] public float HitTime = 0.12f;
        [JsonProperty("hitstop")] public float Hitstop = 0.035f;
        [JsonProperty("releaseTime")] public float ReleaseTime = 0.85f;
        [JsonProperty("shakeAmp")] public float ShakeAmp = 0.028f;
        [JsonProperty("shakeDur")] public float ShakeDur = 0.09f;
        [JsonProperty("cameraCue")] public string CameraCue = "None"; // None, SubtleBreath, CritBreath
        [JsonProperty("vfxScale")] public float VfxScale = 1.0f;
        [JsonProperty("notes")] public string Notes = "";
    }

    public sealed class ItemDef
    {
        [JsonProperty("id")] public int Id;
        [JsonProperty("type")] public int Type;
        [JsonProperty("typeName")] public string TypeName;
        [JsonProperty("name")] public string Name;
        [JsonProperty("desc")] public string Desc;
        [JsonProperty("price")] public int Price;
        [JsonProperty("sellPrice")] public int SellPrice;
        [JsonProperty("iconId")] public int IconId;
        [JsonProperty("isRainbowGem")] public bool IsRainbowGem;
        [JsonProperty("paramsRaw")] public List<int> ParamsRaw = new List<int>();
        [JsonProperty("effectId")] public int EffectId;
        [JsonProperty("mpCost")] public int MpCost;
        [JsonProperty("power")] public int Power;
        [JsonProperty("equipSlot")] public int EquipSlot;
        [JsonProperty("statBonus")] public int StatBonus;
        [JsonProperty("classMask")] public int ClassMask;

        // Explicit data-driven combat skill semantics (100% generic across RC1/RC2/RC3; falls back to legacy Type/Power if empty)
        [JsonProperty("effectKind")] public string EffectKind = "";     // Damage, Heal, BuffAtk, BuffDef, BuffSpd, Revive
        [JsonProperty("targetScope")] public string TargetScope = "";   // SingleEnemy, AllEnemies, SingleAlly, AllAllies, Self, DeadAlly
        [JsonProperty("buffFlatBonus")] public int BuffFlatBonus;       // exact additive stat bonus (original item.bin f[40/41/42])
        [JsonProperty("buffTurns")] public int BuffTurns;               // duration in rounds (original item.bin abs(e[slot]))

        // Consumables (type 0..2), Equipments (type 10..14), and composite status effects (l.java z.f)
        [JsonProperty("isBattleConsumable")] public bool IsBattleConsumable;
        [JsonProperty("hpRestore")] public int HpRestore;
        [JsonProperty("mpRestore")] public int MpRestore;
        [JsonProperty("equipBonuses")] public List<EquipBonusEntry> EquipBonuses = new List<EquipBonusEntry>();
        [JsonProperty("statusEffects")] public List<StatusEffectEntry> StatusEffects = new List<StatusEffectEntry>();

        public bool IsEquipment => Type >= 10 && Type <= 14;
        public bool IsSkill => (Type >= 20 && Type <= 25) || (!IsBattleConsumable && !IsEquipment && (!string.IsNullOrEmpty(EffectKind) || MpCost > 0));

        public string ResolveEffectKind()
        {
            if (!string.IsNullOrEmpty(EffectKind)) return EffectKind;
            if (Type == 22 || Type == 23) return "Revive";
            if (Power < 0 || Type == 24 || Type == 25) return "Damage";
            if (Power > 0) return "Heal";
            if (Type == 20 || Type == 21) return BuffFlatBonus > 0 ? "BuffAtk" : "BuffDef";
            return "Damage";
        }

        public string ResolveTargetScope()
        {
            if (!string.IsNullOrEmpty(TargetScope)) return TargetScope;
            if (Type == 22 || Type == 23) return "DeadAlly";
            if (Type == 21) return "AllAllies";
            if (Type == 20) return "SingleAlly";
            if (Type == 25) return "AllEnemies";
            return "SingleEnemy";
        }

        public bool IsSupportSkill()
        {
            string kind = ResolveEffectKind();
            return kind == "Heal" || kind == "BuffAtk" || kind == "BuffDef" || kind == "BuffSpd" || kind == "Revive";
        }
    }

    public sealed class LearnSkillEntry
    {
        [JsonProperty("level")] public int Level;
        [JsonProperty("skillId")] public int SkillId;
    }

    public sealed class MapDef
    {
        [JsonProperty("id")] public int Id;
        [JsonProperty("width")] public int Width;
        [JsonProperty("height")] public int Height;
        [JsonProperty("ground")] public int[] Ground;
        [JsonProperty("collision")] public int[] Collision;
        [JsonProperty("lightingPreset")] public string LightingPreset;

        public int GetGround(int x, int y) => Ground[y * Width + x];
        public int GetCollision(int x, int y) => Collision[y * Width + x];
        public bool IsWalkable(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height && GetCollision(x, y) < 7;
    }

    public sealed class TileCoord
    {
        [JsonProperty("x")] public int X;
        [JsonProperty("y")] public int Y;
    }

    public sealed class EncounterEntry
    {
        [JsonProperty("enemyId")] public int EnemyId;
        [JsonProperty("weight")] public int Weight;
    }

    public sealed class EncounterTable
    {
        [JsonProperty("defaultBgEffectId")] public int DefaultBgEffectId;
        [JsonProperty("entries")] public List<EncounterEntry> Entries = new List<EncounterEntry>();
    }

    public sealed class TriggerZoneDef
    {
        [JsonProperty("coords")] public List<TileCoord> Coords = new List<TileCoord>();
        [JsonProperty("commands")] public List<List<string>> Commands = new List<List<string>>();
    }

    public sealed class NpcDef
    {
        [JsonProperty("id")] public int Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("x")] public int X;
        [JsonProperty("y")] public int Y;
        [JsonProperty("dir")] public int Dir;
        [JsonProperty("spriteId")] public int SpriteId;
        [JsonProperty("animType")] public string AnimType;
        [JsonProperty("controller")] public string Controller;
        [JsonProperty("interactCommands")] public List<List<string>> InteractCommands = new List<List<string>>();
    }

    public sealed class SceneDef
    {
        [JsonProperty("id")] public int Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("mappicId")] public int MappicId;
        [JsonProperty("mapId")] public int MapId;
        [JsonProperty("canSave")] public bool CanSave;
        [JsonProperty("encounterTable")] public EncounterTable EncounterTable;
        [JsonProperty("enterCommands")] public List<List<string>> EnterCommands = new List<List<string>>();
        [JsonProperty("triggerZones")] public List<TriggerZoneDef> TriggerZones = new List<TriggerZoneDef>();
        [JsonProperty("npcs")] public List<NpcDef> Npcs = new List<NpcDef>();
    }

    public sealed class FlagDef
    {
        [JsonProperty("id")] public int Id;
        [JsonProperty("repeatable")] public bool Repeatable;
        [JsonProperty("initState")] public bool InitState;
        [JsonProperty("commands")] public List<List<string>> Commands = new List<List<string>>();
    }

    public sealed class BillboardPropRule
    {
        [JsonProperty("tileId")] public int TileId;
        [JsonProperty("bgTile")] public int BgTile;
        [JsonProperty("scaleW")] public float ScaleW = 1.0f;
        [JsonProperty("scaleH")] public float ScaleH = 1.0f;
        [JsonProperty("name")] public string Name;
        [JsonProperty("walkableFoliage")] public bool WalkableFoliage;
    }

    public sealed class TilesetElevationProfile
    {
        [JsonProperty("name")] public string Name;
        [JsonProperty("wallHeight")] public float? WallHeight;
        [JsonProperty("tallWallHeight")] public float? TallWallHeight;
        [JsonProperty("fenceHeight")] public float? FenceHeight;
        [JsonProperty("furnitureHeight")] public float? FurnitureHeight;
        [JsonProperty("water")] public List<int> Water = new List<int>();
        [JsonProperty("flatTiles")] public List<int> FlatTiles = new List<int>();
        [JsonProperty("furniture")] public List<int> Furniture = new List<int>();
        [JsonProperty("solidFurniture")] public List<int> SolidFurniture = new List<int>();
        [JsonProperty("fences")] public List<int> Fences = new List<int>();
        [JsonProperty("walls")] public List<int> Walls = new List<int>();
        [JsonProperty("tallWalls")] public List<int> TallWalls = new List<int>();
        [JsonProperty("blockedOnlyWalls")] public List<int> BlockedOnlyWalls = new List<int>();
        [JsonProperty("billboardProps")] public List<BillboardPropRule> BillboardProps = new List<BillboardPropRule>();
    }

    public sealed class TileProfilesConfig
    {
        [JsonProperty("defaultWalkableHeight")] public float DefaultWalkableHeight = 0f;
        [JsonProperty("defaultBlockedHeight")] public float DefaultBlockedHeight = 0.44f;
        [JsonProperty("waterHeight")] public float WaterHeight = -0.14f;
        [JsonProperty("furnitureHeight")] public float FurnitureHeight = 0.38f;
        [JsonProperty("wallHeight")] public float WallHeight = 0.58f;
        [JsonProperty("tilesets")] public Dictionary<string, TilesetElevationProfile> Tilesets = new Dictionary<string, TilesetElevationProfile>();
    }

    public sealed class ActorsDoc { [JsonProperty("actors")] public List<ActorDef> Actors; }
    public sealed class ItemsDoc { [JsonProperty("items")] public List<ItemDef> Items; }
    public sealed class SkillPresentationsDoc { [JsonProperty("presentations")] public List<SkillPresentationDef> Presentations; }
    internal sealed class LearnTableDoc { [JsonProperty("learnTable")] public Dictionary<string, List<LearnSkillEntry>> LearnTable; }
    internal sealed class MapsDoc { [JsonProperty("maps")] public List<MapDef> Maps; }
    internal sealed class ScenesDoc { [JsonProperty("scenes")] public List<SceneDef> Scenes; }
    internal sealed class FlagsDoc { [JsonProperty("flags")] public List<FlagDef> Flags; }
}
