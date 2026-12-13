using System;
using System.Collections;
using System.Collections.Generic;
using RainbowEngine.Unity.HD2D;
using RainbowEngine.Unity.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// T-010b Pure Config-Driven Multi-Pack HD-2D Battle VFX System:
    /// - Set A ("pixelfx"): Classic 2D Pixel Art Sprite Sheets (patch-gg/pixelfx, MIT)
    /// - Set B ("codex"):   3D-Projected Bayer-Dithered HD-2D Spectacle (888wing/pixel-vfx-codex, MIT)
    ///
    /// Layering & 3D Depth Architecture:
    /// 1. Camera-ray aligned Back & Front passes with perspective scale compensation (0px parallax tear).
    /// 2. Back wrap layer uses ZTest=LEqual so the AlphaTest combatant stands cleanly in front of Back,
    ///    and baked pixels are strictly y <= feet so nothing behind the target clips under the floor.
    /// 3. Front pass uses custom URP shader with ZTest=Always + per-target Z-sorted RenderQueue so
    ///    front impacts, bolts, meteors, and ground magic rings NEVER get sliced horizontally by the 3D floor!
    /// 4. Companion floor impact light ring, URP Point Light, and data-driven 3D HDR pixel sparks.
    /// </summary>
    public sealed partial class HD2DBattleVfxSystem : MonoBehaviour
    {
        public const string PackFlagship = "flagship";
        public const string PackBlender = "blender";
        public const string PackPixelFx = "pixelfx";
        public const string PackCodex = "codex";
        public const string PackOctopath = "octopath";
        private const string PrefKeyActivePack = "RC_BattleVfxPack_v2";

        private void OnDestroy()
        {
            if (_afEmberMat != null) Destroy(_afEmberMat);
            if (_afSparkMat != null) Destroy(_afSparkMat);
            if (_lfColumnMesh != null) Destroy(_lfColumnMesh);
            if (_lfDomeMesh != null) Destroy(_lfDomeMesh);
            if (_bossCycloneConeMesh != null) Destroy(_bossCycloneConeMesh);
        }

        private static string _activePackId;

        public static string ActiveVfxPackId
        {
            get
            {
                if (string.IsNullOrEmpty(_activePackId))
                {
                    _activePackId = PlayerPrefs.GetString(PrefKeyActivePack, PackBlender);
                    if (_activePackId != PackBlender && _activePackId != PackFlagship && _activePackId != PackPixelFx && _activePackId != PackCodex && _activePackId != PackOctopath)
                        _activePackId = PackBlender;
                }
                return _activePackId;
            }
            set
            {
                string norm = PackBlender;
                if (string.Equals(value, PackFlagship, StringComparison.OrdinalIgnoreCase)) norm = PackFlagship;
                else if (string.Equals(value, PackOctopath, StringComparison.OrdinalIgnoreCase)) norm = PackOctopath;
                else if (string.Equals(value, PackCodex, StringComparison.OrdinalIgnoreCase)) norm = PackCodex;
                else if (string.Equals(value, PackPixelFx, StringComparison.OrdinalIgnoreCase)) norm = PackPixelFx;
                else if (string.Equals(value, PackBlender, StringComparison.OrdinalIgnoreCase)) norm = PackBlender;
                _activePackId = norm;
                PlayerPrefs.SetString(PrefKeyActivePack, norm);
                PlayerPrefs.Save();
            }
        }

        public static string CycleNextPackId(string current)
        {
            if (string.Equals(current, PackBlender, StringComparison.OrdinalIgnoreCase)) return PackPixelFx;
            if (string.Equals(current, PackFlagship, StringComparison.OrdinalIgnoreCase)) return PackPixelFx;
            if (string.Equals(current, PackPixelFx, StringComparison.OrdinalIgnoreCase)) return PackCodex;
            if (string.Equals(current, PackCodex, StringComparison.OrdinalIgnoreCase)) return PackOctopath;
            return PackBlender;
        }

        public static string GetPackResourceFolder(string packId)
        {
            if (string.Equals(packId, PackBlender, StringComparison.OrdinalIgnoreCase)) return "VFX/Flipbooks_Blender";
            if (string.Equals(packId, PackOctopath, StringComparison.OrdinalIgnoreCase)) return "VFX/Flipbooks_Octopath";
            if (string.Equals(packId, PackCodex, StringComparison.OrdinalIgnoreCase)) return "VFX/Flipbooks_Codex";
            return "VFX/Flipbooks";
        }

        public static string GetPackDisplayName(string packId)
        {
            if (string.Equals(packId, PackBlender, StringComparison.OrdinalIgnoreCase)) return "路线C·Blender 2×";
            if (string.Equals(packId, PackFlagship, StringComparison.OrdinalIgnoreCase)) return "旗舰·FF HD-2D";
            if (string.Equals(packId, PackOctopath, StringComparison.OrdinalIgnoreCase)) return "套C·Effekseer 3D";
            if (string.Equals(packId, PackCodex, StringComparison.OrdinalIgnoreCase)) return "套B·Codex";
            return "套A·经典像素";
        }

        public static Color GetAccentColorForKey(string vfxKey)
        {
            string k = string.IsNullOrWhiteSpace(vfxKey) ? "slash" : vfxKey.Trim().ToLowerInvariant();
            switch (k)
            {
                case "fire": case "fire_ball": case "fire_ring": case "fire_pillar": case "meteor":
                case "explosion": case "explosion_lv1": case "mega_explosion": case "demon_flame":
                    return new Color(1.0f, 0.46f, 0.12f);
                case "hit_spark": case "heavy_cleave": case "hero_ko_collapse":
                    return new Color(1.0f, 0.40f, 0.14f);
                case "buff_atk": case "buff_atk_ult":
                    return new Color(1.0f, 0.34f, 0.14f);
                case "dark_fire": case "boss_entrance_aura": case "monster_ranged_bolt":
                    return new Color(0.86f, 0.20f, 0.96f);
                case "dark": case "dark_storm":
                    return new Color(0.62f, 0.20f, 1.0f);
                case "thunder":
                    return new Color(0.69f, 0.37f, 1.0f);
                case "thunder_lv2": case "thunder_bolt": case "thunder_slash":
                    return new Color(0.48f, 0.84f, 1.0f);
                case "double_slash": case "wind_cutter": case "storm_lv2": case "elf_arrow": case "dodge_evade_miss":
                    return new Color(0.30f, 0.96f, 0.84f);
                case "ice": case "defend": case "guard_all": case "guard_block_impact": case "cast_sigil":
                    return new Color(0.36f, 0.80f, 1.0f);
                case "mp_restore": case "staff_bolt":
                    return new Color(0.28f, 0.62f, 1.0f);
                case "storm": case "heal": case "revive_sacred_fruit":
                    return new Color(0.32f, 0.96f, 0.68f);
                case "heal_all": case "status_buff_loop":
                    return new Color(0.48f, 1.0f, 0.78f);
                case "holy": case "crit_slash": case "earth_light": case "victory_levelup_beam":
                case "boss_death_shatter": case "enemy_death_dissolve": case "ultimate_charge_aura":
                    return new Color(1.0f, 0.84f, 0.32f);
                case "dash_dust_shockwave": case "escape_smoke_dash":
                    return new Color(0.92f, 0.84f, 0.68f);
                case "rainbow_nova": case "blessing_aura":
                    return new Color(1.0f, 0.74f, 0.92f);
                default:
                    return new Color(0.62f, 0.90f, 1.0f);
            }
        }

        public readonly struct VfxCatalogEntry
        {
            public readonly int Id;
            public readonly string Group;
            public readonly string Key;
            public readonly string LabelCn;
            public readonly string Tier;
            public readonly HeroBattlePose SuggestedHeroPose;
            public readonly bool TargetSelfOrAlly;

            public VfxCatalogEntry(int id, string group, string key, string labelCn, string tier,
                HeroBattlePose pose = HeroBattlePose.CastRelease, bool targetSelf = false)
            {
                Id = id; Group = group; Key = key; LabelCn = labelCn; Tier = tier;
                SuggestedHeroPose = pose; TargetSelfOrAlly = targetSelf;
            }
        }

        /// <summary>
        /// Single source of truth for all 50 Nano Banana 3 concept-approved HD-2D combat VFX.
        /// Consumed by RainbowActorSkillStudioWindow, BattleSandbox Drawer, and EditMode tests.
        /// </summary>
        public static readonly VfxCatalogEntry[] All50Catalog = new[]
        {
            // Ultimates (5)
            new VfxCatalogEntry(1,  "Ultimates", "rainbow_nova", "七彩星爆", "Ultimate", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(2,  "Ultimates", "earth_light",  "大地之光", "Boss Ultimate", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(3,  "Ultimates", "holy",         "灵魂召唤", "Ultimate Revive", HeroBattlePose.CastRelease, true),
            new VfxCatalogEntry(4,  "Ultimates", "dark",         "死亡召唤", "Boss Ultimate", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(5,  "Ultimates", "meteor",       "四级火焰·天降陨石", "Lv4 Ultimate", HeroBattlePose.CastRelease),
            // A_Melee (5)
            new VfxCatalogEntry(6,  "A_Melee", "hit_spark",     "怪物普攻·狂野三爪", "Lv1 Melee", HeroBattlePose.AttackStrike),
            new VfxCatalogEntry(7,  "A_Melee", "slash",         "阿凯普攻·寒光斩", "Lv1 Sword", HeroBattlePose.AttackStrike),
            new VfxCatalogEntry(8,  "A_Melee", "crit_slash",    "暴击强击/追魂一击", "Lv3 Crit", HeroBattlePose.AttackStrike),
            new VfxCatalogEntry(9,  "A_Melee", "double_slash",  "气连斩", "Lv2 Sword Art", HeroBattlePose.AttackStrike),
            new VfxCatalogEntry(10, "A_Melee", "thunder_slash", "雷霆斩/天雷斩", "Lv3 Sword Ultimate", HeroBattlePose.AttackStrike),
            // B_FireExplosion (6)
            new VfxCatalogEntry(11, "B_FireExplosion", "fire_ball",      "一级火焰", "Lv1 Fire", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(12, "B_FireExplosion", "fire_ring",      "二级火焰", "Lv2 Fire", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(13, "B_FireExplosion", "fire_pillar",    "三级火焰", "Lv3 Fire", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(14, "B_FireExplosion", "dark_fire",      "地狱烈焰", "Boss Fire AOE", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(15, "B_FireExplosion", "explosion",      "二级爆炸", "Lv2 Blast", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(16, "B_FireExplosion", "mega_explosion", "三级爆炸", "Lv3 Blast Ultimate", HeroBattlePose.CastRelease),
            // C_WindThunder (5)
            new VfxCatalogEntry(17, "C_WindThunder", "wind_cutter",  "一级风暴", "Lv1 Wind", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(18, "C_WindThunder", "storm",        "三级风暴", "Lv3 Wind AOE", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(19, "C_WindThunder", "dark_storm",   "恶魔风暴", "Boss Wind AOE", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(20, "C_WindThunder", "thunder_bolt", "一级雷电", "Lv1 Thunder", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(21, "C_WindThunder", "thunder",      "三级雷电", "Lv3 Thunder AOE", HeroBattlePose.CastRelease),
            // D_Support (5)
            new VfxCatalogEntry(22, "D_Support", "heal",       "一~三级治疗", "Heal Single", HeroBattlePose.CastChant, true),
            new VfxCatalogEntry(23, "D_Support", "heal_all",   "一~四级全体回复", "Heal All", HeroBattlePose.CastRelease, true),
            new VfxCatalogEntry(24, "D_Support", "mp_restore", "魔力回复/魔水", "MP Restore", HeroBattlePose.CastChant, true),
            new VfxCatalogEntry(25, "D_Support", "buff_atk",   "愤怒/会心一击(增攻)", "Atk Buff", HeroBattlePose.CastRelease, true),
            new VfxCatalogEntry(26, "D_Support", "defend",     "防御/单体护盾", "Defend", HeroBattlePose.Guard, true),
            // E_HeroMonsterAttacks (5)
            new VfxCatalogEntry(27, "E_HeroMonsterAttacks", "heavy_cleave",        "雷曼重刀·裂地重斩", "Hero Attack", HeroBattlePose.AttackStrike),
            new VfxCatalogEntry(28, "E_HeroMonsterAttacks", "staff_bolt",          "丽莎法杖·星辉魔弹", "Hero Attack", HeroBattlePose.AttackStrike),
            new VfxCatalogEntry(29, "E_HeroMonsterAttacks", "elf_arrow",           "艾亚精灵·翠风穿心箭", "Hero Attack", HeroBattlePose.AttackStrike),
            new VfxCatalogEntry(30, "E_HeroMonsterAttacks", "monster_ranged_bolt", "怪物远程·暗影魔弹", "Enemy Ranged", HeroBattlePose.AttackStrike),
            new VfxCatalogEntry(31, "E_HeroMonsterAttacks", "cast_sigil",          "主角施法咏唱蓄力阵", "Cast Anticipation", HeroBattlePose.CastChant, true),
            // F_TieredAndSpecials (7)
            new VfxCatalogEntry(32, "F_TieredAndSpecials", "explosion_lv1", "一级爆炸", "Lv1 Blast", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(33, "F_TieredAndSpecials", "storm_lv2",     "二级风暴", "Lv2 Wind", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(34, "F_TieredAndSpecials", "thunder_lv2",   "二级雷电", "Lv2 Thunder", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(35, "F_TieredAndSpecials", "buff_atk_ult",  "致命/追魂一击(炎龙增攻)", "Lv3-4 Atk Buff", HeroBattlePose.CastRelease, true),
            new VfxCatalogEntry(36, "F_TieredAndSpecials", "guard_all",     "一~三级全体守护结界", "Party Defend", HeroBattlePose.Guard, true),
            new VfxCatalogEntry(37, "F_TieredAndSpecials", "demon_flame",   "恶魔火焰(单体魔火)", "Enemy Fire", HeroBattlePose.CastRelease),
            new VfxCatalogEntry(38, "F_TieredAndSpecials", "blessing_aura", "祝福光环/轮回之石", "Ultimate Item", HeroBattlePose.CastRelease, true),
            // G_LifecycleDeathStates (12)
            new VfxCatalogEntry(39, "G_LifecycleDeathStates", "enemy_death_dissolve", "普通怪物死亡·像素消散", "Enemy Death", HeroBattlePose.Idle),
            new VfxCatalogEntry(40, "G_LifecycleDeathStates", "boss_death_shatter",   "Boss/魔王死亡·裂光湮灭", "Boss Death", HeroBattlePose.Idle),
            new VfxCatalogEntry(41, "G_LifecycleDeathStates", "hero_ko_collapse",     "主角阵亡倒地瞬间", "Hero KO", HeroBattlePose.Hurt, true),
            new VfxCatalogEntry(42, "G_LifecycleDeathStates", "boss_entrance_aura",   "Boss登场威压气场", "Boss Intro", HeroBattlePose.Idle),
            new VfxCatalogEntry(43, "G_LifecycleDeathStates", "ultimate_charge_aura", "大招咏唱蓄力爆发气场", "Ult Charge", HeroBattlePose.CastChant, true),
            new VfxCatalogEntry(44, "G_LifecycleDeathStates", "dodge_evade_miss",     "闪避/MISS 疾风残影侧滑", "Evade", HeroBattlePose.Guard, true),
            new VfxCatalogEntry(45, "G_LifecycleDeathStates", "guard_block_impact",   "防御格挡受击弹反", "Guard Block", HeroBattlePose.Guard, true),
            new VfxCatalogEntry(46, "G_LifecycleDeathStates", "dash_dust_shockwave",  "近战冲刺踏尘落地波", "Kinetic Dust", HeroBattlePose.AttackWindup, true),
            new VfxCatalogEntry(47, "G_LifecycleDeathStates", "status_buff_loop",     "持续状态微光环", "Buff Loop", HeroBattlePose.BattleReady, true),
            new VfxCatalogEntry(48, "G_LifecycleDeathStates", "revive_sacred_fruit",  "神圣果实·单体复苏", "Revive Item", HeroBattlePose.Victory, true),
            new VfxCatalogEntry(49, "G_LifecycleDeathStates", "victory_levelup_beam", "战斗胜利与升级圣光柱", "Level Up", HeroBattlePose.Victory, true),
            new VfxCatalogEntry(50, "G_LifecycleDeathStates", "escape_smoke_dash",    "逃跑撤离·烟尘闪撤", "Escape", HeroBattlePose.Hurt, true),
        };

        [Serializable]
        private sealed class PixelFxMeta
        {
            public string key;
            public string pack;
            public string sourceId;
            public string layerMode = "front";
            public float fps = 24f;
            public bool loop;
            public int frames = 6;
            public int columns = 6;
            public int rows = 1;
            public int frameW = 64;
            public int frameH = 64;
            public float pivotX = 0.5f;
            public float pivotY = 0.5f;
            public bool hasBack;
            public bool hasGlow;
            public bool hasBackGlow;
            public float worldHeight = 2.0f;
            public float targetRefHeight = 1.0f;
            public float targetFitStrength = 0.60f;
            public float minFitScale = 0.75f;
            public float maxFitScale = 1.65f;
            public string anchorMode = "feet";
            public bool defaultFlipX;
            public float[] lightColor;
            public float lightIntensity = 6.0f;
            public float lightRange = 7.2f;
            public string lightCurve = "Bell";
            public float arenaDimAmount = 0f;
            public float targetRimIntensity = 1.15f;
            public float targetRimRadius = 4.2f;
            public float skyFlashIntensity = 0f;
            public float hdrGlowBoost = 2.4f;
            public float hitTime = 0.08f;
            public float hitstop = 0f;
            public int sparkCount = 9;
            public float sparkGravity = 1.15f;
            public float sparkSpeedMin = 2.0f;
            public float sparkSpeedMax = 4.8f;
            public string sparkShape = "Sphere";
            public string particleStyle = "star4";
            public string floorDecal = "";
            public float floorScale = 1.9f;
            public float floorSpinSpeed = 0f;
            public float floorIntensity = 1.55f;
            public float[] floorColor;
        }

        private sealed class FlipbookAsset
        {
            public string Key;
            public Texture2D FrontColor;
            public Texture2D FrontGlow;
            public Texture2D BackColor;
            public Texture2D BackGlow;
            public Texture2D FloorDecalTex;
            public int Frames;
            public int Columns;
            public int Rows;
            public int FrameW;
            public int FrameH;
            public float PivotX;
            public float PivotY;
            public float Fps;
            public float WorldHeight;
            public float TargetRefHeight = 1.0f;
            public float TargetFitStrength = 0.60f;
            public float MinFitScale = 0.75f;
            public float MaxFitScale = 1.65f;
            public bool AnchorAtCenter;
            public bool DefaultFlipX;
            public Color LightColor;
            public float LightIntensity;
            public float LightRange = 7.2f;
            public string LightCurve = "Bell";
            public float ArenaDimAmount;
            public float TargetRimIntensity = 1.15f;
            public float TargetRimRadius = 4.2f;
            public float SkyFlashIntensity;
            public float HitTime = 0.08f;
            public float HdrGlowBoost;
            public bool IsPixelFx;
            public Color FallbackHdrTint;
            public int SparkCount;
            public float SparkGravity;
            public float SparkSpeedMin;
            public float SparkSpeedMax;
            public string SparkShape;
            public string ParticleStyle = "star4";
            public float FloorScale = 1.9f;
            public float FloorSpinSpeed;
            public float FloorIntensity = 1.55f;
            public Color FloorColor;
        }

        private readonly Dictionary<string, FlipbookAsset> _cacheByPackKey = new Dictionary<string, FlipbookAsset>(StringComparer.OrdinalIgnoreCase);
        private Material _particleMat;
        private Material _starParticleMat;
        private readonly Dictionary<string, Material> _customParticleMats = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        private Texture2D _softFloorGlowTex;
        private Mesh _quadMesh;
        private Shader _vfxBillboardShader;
        private HD2DEffekseerVfxPlayer _effekseerPlayer;
        private HD2DOctopathVfxPlayer _flagshipPlayer;

        /// <summary>Clears cached flipbook metadata/textures so live Battle Editor JSON edits apply immediately.</summary>
        public void InvalidateCache(string key = null)
        {
            if (string.IsNullOrEmpty(key))
            {
                _cacheByPackKey.Clear();
                return;
            }
            string suffix = ":" + key.Trim().ToLowerInvariant();
            var toRemove = new List<string>();
            foreach (var kv in _cacheByPackKey)
            {
                if (kv.Key.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    toRemove.Add(kv.Key);
            }
            for (int i = 0; i < toRemove.Count; i++) _cacheByPackKey.Remove(toRemove[i]);
        }

        private HD2DOctopathVfxPlayer GetFlagshipPlayer()
        {
            if (_flagshipPlayer == null)
            {
                _flagshipPlayer = GetComponent<HD2DOctopathVfxPlayer>();
                if (_flagshipPlayer == null) _flagshipPlayer = gameObject.AddComponent<HD2DOctopathVfxPlayer>();
            }
            return _flagshipPlayer;
        }

        private HD2DEffekseerVfxPlayer GetSetCPlayer()
        {
            if (_effekseerPlayer == null)
            {
                _effekseerPlayer = GetComponent<HD2DEffekseerVfxPlayer>();
                if (_effekseerPlayer == null) _effekseerPlayer = gameObject.AddComponent<HD2DEffekseerVfxPlayer>();
            }
            return _effekseerPlayer;
        }

        private Vector3 _lastCasterCenterWorldPos;
        private float _lastCasterCenterSetTime = -999f;

        /// <summary>
        /// Records the live world-space center of the active caster so projectile spells (e.g. Fire Ball)
        /// ignite directly from the caster's actual raised staff/hand instead of a guessed offset.
        /// </summary>
        public void SetActiveCasterCenter(Vector3 casterCenterWorldPos)
        {
            _lastCasterCenterWorldPos = casterCenterWorldPos;
            _lastCasterCenterSetTime = Time.time;
        }

        internal bool TryGetActiveCasterCenter(out Vector3 casterCenterWorldPos, float maxAgeSec = 2.5f)
        {
            if (Time.time - _lastCasterCenterSetTime <= maxAgeSec)
            {
                casterCenterWorldPos = _lastCasterCenterWorldPos;
                return true;
            }
            casterCenterWorldPos = Vector3.zero;
            return false;
        }

        public Coroutine PlayUltimateChargeAura(
            Vector3 casterFootPos,
            string vfxKey,
            float duration,
            float casterWorldHeight = 1.0f,
            Transform followTarget = null,
            float footOffsetX = 0f,
            float groundY = float.NaN)
        {
            var followActorInit = followTarget != null ? followTarget.GetComponent<HD2DBattleActorView>() : null;
            SetActiveCasterCenter(followActorInit != null
                ? followActorInit.CenterWorldPos
                : casterFootPos + new Vector3(0f, Mathf.Max(0.45f, casterWorldHeight * 0.52f), 0f));

            if (string.Equals(ActiveVfxPackId, PackOctopath, StringComparison.OrdinalIgnoreCase))
            {
                return GetSetCPlayer().PlayUltimateChargeAura(casterFootPos, GetAccentColorForKey(vfxKey), duration, casterWorldHeight);
            }
            return StartCoroutine(PlayRuneChargeAuraRoutine(
                casterFootPos, vfxKey, Mathf.Max(0.22f, duration), casterWorldHeight, followTarget, footOffsetX, groundY));
        }

        private static string ResolveChargeFloorDecal(string vfxKey)
        {
            string k = (vfxKey ?? "").Trim().ToLowerInvariant();
            if (k == "rainbow_nova" || k == "earth_light" || k == "holy" || k == "blessing_aura" || k == "victory_levelup_beam")
                return "floor_rune_celestial";
            if (k == "dark" || k == "dark_fire" || k == "dark_storm" || k == "demon_flame" || k == "boss_entrance_aura")
                return "floor_rune_abyss";
            if (k == "heal" || k == "heal_all" || k == "revive_sacred_fruit" || k == "storm" || k == "storm_lv2" || k == "wind_cutter")
                return "floor_rune_nature";
            if (k == "fire_ball" || k == "fire_ring" || k == "fire_pillar" || k == "meteor" || k == "explosion" || k == "explosion_lv1" || k == "mega_explosion" || k == "buff_atk" || k == "buff_atk_ult")
                return "floor_cracks_magma";
            return "floor_rune_arcane";
        }

        private IEnumerator PlayRuneChargeAuraRoutine(
            Vector3 casterFootPos, string vfxKey, float duration, float casterWorldHeight,
            Transform followTarget, float footOffsetX, float groundY)
        {
            EnsureSharedResources();
            Color accent = GetAccentColorForKey(vfxKey);
            string decalName = ResolveChargeFloorDecal(vfxKey);
            var decalTex = Resources.Load<Texture2D>($"VFX/FloorDecals/{decalName}")
                ?? Resources.Load<Texture2D>("VFX/FloorDecals/floor_rune_arcane");

            var root = new GameObject($"CastRuneAura_{vfxKey}");
            root.transform.SetParent(transform, false);
            float floorY = float.IsNaN(groundY) ? casterFootPos.y : groundY;
            root.transform.position = new Vector3(casterFootPos.x, floorY + 0.024f, casterFootPos.z);

            float size = Mathf.Clamp(casterWorldHeight * 2.15f, 1.55f, 2.85f);
            Material runeMat = null;
            Transform runeTf = null;
            if (decalTex != null)
            {
                var go = new GameObject("FloorRuneSigil");
                go.transform.SetParent(root.transform, false);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                go.transform.localPosition = Vector3.zero;
                go.transform.localScale = new Vector3(size, size, 1f);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _quadMesh;
                var mr = go.AddComponent<MeshRenderer>();
                var sh = _vfxBillboardShader ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                runeMat = new Material(sh);
                runeMat.SetTexture("_BaseMap", decalTex);
                decalTex.filterMode = FilterMode.Bilinear;
                runeMat.SetColor("_BaseColor", new Color(accent.r * 1.85f, accent.g * 1.85f, accent.b * 1.85f, 0f));
                runeMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                runeMat.SetFloat("_DstBlend", (float)BlendMode.One);
                runeMat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
                runeMat.SetFloat("_ZWrite", 0f);
                runeMat.SetFloat("_Cull", 0f);
                runeMat.renderQueue = (int)RenderQueue.Transparent + 1;
                mr.sharedMaterial = runeMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                runeTf = go.transform;
            }

            // Rising 60fps 4-point pixel star motes from the rune ring!
            var psGo = new GameObject("CastRuneMotes");
            psGo.transform.SetParent(root.transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = duration;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.56f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.17f);
            main.gravityModifier = -0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = BuildMagicParticleColor(vfxKey, accent);
            main.maxParticles = 32;
            var em = ps.emission;
            em.rateOverTime = 36f;
            var shP = ps.shape;
            shP.shapeType = ParticleSystemShapeType.Circle;
            shP.radius = size * 0.34f;
            shP.rotation = new Vector3(-90f, 0f, 0f);
            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = GetParticleMaterialForStyle("star4");
            psr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();

            float t = 0f;
            var followActor = followTarget != null ? followTarget.GetComponent<HD2DBattleActorView>() : null;
            while (t < duration)
            {
                if (followActor != null)
                {
                    Vector3 fp = followActor.FootWorldPos;
                    root.transform.position = new Vector3(fp.x, floorY + 0.024f, fp.z);
                }
                else if (followTarget != null)
                {
                    Vector3 fp = followTarget.position;
                    root.transform.position = new Vector3(fp.x + footOffsetX, floorY + 0.024f, fp.z);
                }
                float u = Mathf.Clamp01(t / duration);
                float fadeIn = Mathf.Clamp01(u / 0.22f);
                float fadeOut = Mathf.Clamp01((1f - u) / 0.24f);
                float env = fadeIn * fadeOut;
                float expand = Mathf.Lerp(0.45f, 1.0f, Mathf.SmoothStep(0f, 1f, fadeIn));
                if (runeTf != null && runeMat != null)
                {
                    runeTf.localScale = new Vector3(size * expand, size * expand, 1f);
                    runeTf.localRotation = Quaternion.Euler(90f, 0f, t * 42f);
                    float pulse = 1.45f + 0.35f * Mathf.Sin(t * 14f);
                    runeMat.SetColor("_BaseColor", new Color(accent.r * pulse, accent.g * pulse, accent.b * pulse, env * 0.95f));
                }
                t += Time.deltaTime;
                yield return null;
            }
            if (runeTf != null) runeTf.gameObject.SetActive(false);
            if (runeMat != null) Destroy(runeMat);
            Destroy(root, 0.45f);
        }

        /// <summary>
        /// Directional HDR pixel spark burst sprayed away from physical/elemental impact on HitTime.
        /// Adds crisp arcade impact punch even on basic strikes without cluttering character readability.
        /// </summary>
        public void SpawnHitImpactSparks(Vector3 centerWorldPos, Color accentCol, bool isCrit, bool pushRight)
        {
            EnsureSharedResources();
            var go = new GameObject("BattleImpactSparks");
            go.transform.SetParent(transform, false);
            go.transform.position = centerWorldPos + new Vector3(0f, 0.04f, -0.18f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.28f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(isCrit ? 0.24f : 0.18f, isCrit ? 0.42f : 0.30f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(isCrit ? 3.2f : 2.4f, isCrit ? 6.4f : 4.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(isCrit ? 0.085f : 0.068f, isCrit ? 0.175f : 0.135f);
            main.gravityModifier = 0.58f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            Color hdrSpark = Color.Lerp(accentCol, new Color(1.0f, 0.96f, 0.80f), isCrit ? 0.62f : 0.46f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(hdrSpark.r * 2.45f, hdrSpark.g * 2.45f, hdrSpark.b * 2.45f, 1f),
                new Color(2.6f, 2.5f, 2.2f, 1f));
            main.maxParticles = isCrit ? 42 : 28;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(isCrit ? 36 : 24)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = isCrit ? 48f : 36f;
            shape.radius = 0.10f;
            // Spray away from the incoming blow direction!
            go.transform.rotation = Quaternion.Euler(-16f, pushRight ? 90f : -90f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _particleMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;

            ps.Play();
            Destroy(go, 0.55f);
        }

        /// <summary>
        /// Subtle warm-sandstone pixel floor dust kick on melee dash launch, jump-slam landing, or KO collapse.
        /// </summary>
        public void SpawnFloorDustPuff(Vector3 footWorldPos, float scale = 1f, bool kickRight = true)
        {
            EnsureSharedResources();
            var go = new GameObject("BattleFloorDust");
            go.transform.SetParent(transform, false);
            go.transform.position = footWorldPos + new Vector3(0f, 0.05f, -0.06f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.22f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f * scale, 1.45f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f * scale, 0.105f * scale);
            main.gravityModifier = -0.08f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.92f, 0.86f, 0.74f, 0.65f),
                new Color(0.76f, 0.72f, 0.64f, 0.45f));
            main.maxParticles = 12;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(Mathf.RoundToInt(7 * scale), 4, 12)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 52f;
            shape.radius = 0.14f * scale;
            go.transform.rotation = Quaternion.Euler(-24f, kickRight ? 90f : -90f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.75f, 1f, 0f));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _particleMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;

            ps.Play();
            Destroy(go, 0.55f);
        }

        /// <summary>
        /// Issue #49: HD-2D pixel-fragment rising dissolve burst paired with NeoPixelSpriteLit._DissolveAmt.
        /// Spawns crisp square body-tinted pixel fragments + luminous ember sparks drifting upward as the monster vaporizes.
        /// </summary>
        public void SpawnMonsterDissolveEmbers(
            Vector3 centerWorldPos,
            float width,
            float height,
            Color bodyColor,
            Color emberColor,
            bool isCritKill,
            bool isBoss,
            float speedScale)
        {
            EnsureSharedResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float emitDur = (isBoss ? 0.54f : 0.40f) / spd;
            float w = Mathf.Clamp(width, 0.55f, 2.2f);
            float h = Mathf.Clamp(height, 0.65f, 2.2f);

            // Layer 1: Crisp body-tinted + charred pixel fragments drifting upward from the sprite silhouette
            var fragGo = new GameObject("BattleDissolvePixelFragments");
            fragGo.transform.SetParent(transform, false);
            fragGo.transform.position = centerWorldPos + new Vector3(0f, -h * 0.08f, -0.10f);

            var fragPs = fragGo.AddComponent<ParticleSystem>();
            fragPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var fMain = fragPs.main;
            fMain.duration = emitDur;
            fMain.loop = false;
            fMain.startLifetime = new ParticleSystem.MinMaxCurve(0.42f / spd, 0.78f / spd);
            fMain.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.35f);
            fMain.startSize = new ParticleSystem.MinMaxCurve(0.052f, isBoss ? 0.115f : 0.092f);
            fMain.gravityModifier = -0.34f;
            fMain.simulationSpace = ParticleSystemSimulationSpace.World;
            Color bodyBright = new Color(
                Mathf.Clamp(bodyColor.r * 1.25f + 0.12f, 0.2f, 1.4f),
                Mathf.Clamp(bodyColor.g * 1.25f + 0.12f, 0.2f, 1.4f),
                Mathf.Clamp(bodyColor.b * 1.25f + 0.12f, 0.2f, 1.4f),
                0.96f);
            Color hdrEmber = new Color(emberColor.r * 2.0f, emberColor.g * 2.0f, emberColor.b * 2.0f, 1f);
            fMain.startColor = new ParticleSystem.MinMaxGradient(bodyBright, hdrEmber);
            int fragCount = isBoss ? 56 : (isCritKill ? 44 : 32);
            fMain.maxParticles = fragCount + 12;

            var fEmit = fragPs.emission;
            fEmit.rateOverTime = fragCount / Mathf.Max(0.12f, emitDur);
            fEmit.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.02f / spd, (short)(fragCount / 3)),
                new ParticleSystem.Burst(emitDur * 0.45f, (short)(fragCount / 3)),
            });

            var fShape = fragPs.shape;
            fShape.shapeType = ParticleSystemShapeType.Box;
            fShape.scale = new Vector3(w * 0.78f, h * 0.82f, 0.12f);

            var fVel = fragPs.velocityOverLifetime;
            fVel.enabled = true;
            fVel.x = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
            fVel.y = new ParticleSystem.MinMaxCurve(0.75f, 1.85f);
            fVel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

            var fNoise = fragPs.noise;
            fNoise.enabled = true;
            fNoise.strength = 0.42f;
            fNoise.frequency = 1.6f;

            var fSize = fragPs.sizeOverLifetime;
            fSize.enabled = true;
            fSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var fRen = fragGo.GetComponent<ParticleSystemRenderer>();
            fRen.renderMode = ParticleSystemRenderMode.Billboard;
            fRen.sharedMaterial = _particleMat;
            fRen.shadowCastingMode = ShadowCastingMode.Off;
            fragPs.Play();
            Destroy(fragGo, emitDur + 0.95f / spd);

            // Layer 2: Luminous HDR golden/violet ascension sparks for crisp HD-2D finish
            var sparkGo = new GameObject("BattleDissolveEmberSparks");
            sparkGo.transform.SetParent(transform, false);
            sparkGo.transform.position = centerWorldPos + new Vector3(0f, 0f, -0.14f);

            var sparkPs = sparkGo.AddComponent<ParticleSystem>();
            sparkPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sMain = sparkPs.main;
            sMain.duration = emitDur;
            sMain.loop = false;
            sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.32f / spd, 0.64f / spd);
            sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.95f, isCritKill ? 2.8f : 2.1f);
            sMain.startSize = new ParticleSystem.MinMaxCurve(0.036f, isCritKill ? 0.088f : 0.068f);
            sMain.gravityModifier = -0.52f;
            sMain.simulationSpace = ParticleSystemSimulationSpace.World;
            sMain.startColor = new ParticleSystem.MinMaxGradient(hdrEmber, new Color(2.6f, 2.4f, 1.8f, 1f));
            int sparkCount = isBoss ? 38 : (isCritKill ? 30 : 20);
            sMain.maxParticles = sparkCount + 8;

            var sEmit = sparkPs.emission;
            sEmit.rateOverTime = sparkCount / Mathf.Max(0.12f, emitDur);
            if (isCritKill || isBoss)
            {
                sEmit.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(isBoss ? 18 : 14)) });
            }

            var sShape = sparkPs.shape;
            sShape.shapeType = ParticleSystemShapeType.Box;
            sShape.scale = new Vector3(w * 0.64f, h * 0.72f, 0.10f);

            var sSize = sparkPs.sizeOverLifetime;
            sSize.enabled = true;
            sSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var sRen = sparkGo.GetComponent<ParticleSystemRenderer>();
            sRen.renderMode = ParticleSystemRenderMode.Billboard;
            sRen.sharedMaterial = _particleMat;
            sRen.shadowCastingMode = ShadowCastingMode.Off;
            sparkPs.Play();
            Destroy(sparkGo, emitDur + 0.85f / spd);
        }

        /// <summary>
        /// Issue #49: Crisp HD-2D ranged energy bolt / arrow flight for CasterRanged monsters
        /// so mages, witches, priests, and archers launch distinct projectiles instead of running into melee.
        /// </summary>
        public IEnumerator PlayArchetypeProjectileRoutine(
            Vector3 fromWorldPos,
            Vector3 toWorldPos,
            Color projColor,
            bool isArrow,
            float speedScale,
            HD2DBattleStage stage = null)
        {
            EnsureSharedResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float flightDur = (isArrow ? 0.105f : 0.235f) / spd;

            var root = new GameObject(isArrow ? "BattleArchetypeArrow" : "BattleArchetypeOrb");
            root.transform.SetParent(transform, false);
            Vector3 startP = fromWorldPos + new Vector3(0f, 0f, -0.14f);
            Vector3 endP = toWorldPos + new Vector3(0f, 0f, -0.14f);
            root.transform.position = startP;

            // Core crisp sprite quad (razor hand-painted emerald elven arrow for bows, glowing diamond orb for arcane casters)
            var coreGo = new GameObject("Core");
            coreGo.transform.SetParent(root.transform, false);
            var mf = coreGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _quadMesh;
            var mr = coreGo.AddComponent<MeshRenderer>();
            var coreMat = new Material(_vfxBillboardShader != null
                ? _vfxBillboardShader
                : (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default")));
            var projTex = Resources.Load<Texture2D>(isArrow ? "VFX/Particles/vfx_elf_arrow_bolt_512" : "VFX/Particles/p_star4");
            if (projTex == null && isArrow) projTex = Resources.Load<Texture2D>("VFX/Particles/p_wind_swirl");
            if (projTex != null)
            {
                projTex.filterMode = FilterMode.Bilinear;
                projTex.wrapMode = TextureWrapMode.Clamp;
                projTex.anisoLevel = 8;
                projTex.mipMapBias = -1.25f;
                coreMat.SetTexture("_BaseMap", projTex);
            }
            if (isArrow)
            {
                // AlphaBlend crisp hand-painted emerald arrow so arrowhead, shaft & fletching read razor-sharp in flight!
                coreMat.SetColor("_BaseColor", new Color(1.22f, 1.32f, 1.22f, 1f));
                coreMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                coreMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            }
            else
            {
                coreMat.SetColor("_BaseColor", new Color(projColor.r * 2.15f, projColor.g * 2.15f, projColor.b * 2.15f, 1f));
                coreMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                coreMat.SetFloat("_DstBlend", (float)BlendMode.One);
            }
            if (coreMat.HasProperty("_ZTest")) coreMat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            if (coreMat.HasProperty("_ZWrite")) coreMat.SetFloat("_ZWrite", 0f);
            coreMat.renderQueue = (int)RenderQueue.Transparent + 32;
            mr.sharedMaterial = coreMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Moving real-time URP point light tracking the arrow/bolt across the battlefield!
            var moveLightGo = new GameObject("ProjectilePointLight");
            moveLightGo.transform.SetParent(root.transform, false);
            moveLightGo.transform.localPosition = new Vector3(0f, 0.12f, -0.35f);
            var moveLight = moveLightGo.AddComponent<Light>();
            moveLight.type = LightType.Point;
            moveLight.color = projColor;
            moveLight.range = 5.4f;
            moveLight.intensity = 10.5f;

            Vector3 initDir = endP - startP;
            float initAng = Mathf.Atan2(initDir.y, initDir.x) * Mathf.Rad2Deg;
            Material arrowGlowMat = null;
            if (isArrow)
            {
                // Exact 2.67:1 proportion matching 1024x384 vfx_elf_arrow_bolt_512 + pre-aimed on Frame 0!
                coreGo.transform.localScale = new Vector3(1.52f, 0.57f, 1f);
                coreGo.transform.localRotation = Quaternion.Euler(0f, 0f, initAng);

                // Crisp additive wind-sheath highlight tightly hugging the arrow shaft
                var glowGo = new GameObject("ArrowSheathGlow");
                glowGo.transform.SetParent(coreGo.transform, false);
                glowGo.transform.localPosition = new Vector3(0f, 0f, 0.01f);
                glowGo.transform.localScale = new Vector3(1.08f, 1.10f, 1f);
                glowGo.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
                var gmr = glowGo.AddComponent<MeshRenderer>();
                arrowGlowMat = new Material(coreMat);
                arrowGlowMat.SetColor("_BaseColor", new Color(projColor.r * 1.35f, projColor.g * 1.55f, projColor.b * 1.25f, 0.52f));
                arrowGlowMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                arrowGlowMat.SetFloat("_DstBlend", (float)BlendMode.One);
                arrowGlowMat.renderQueue = (int)RenderQueue.Transparent + 31;
                gmr.sharedMaterial = arrowGlowMat;
                gmr.shadowCastingMode = ShadowCastingMode.Off;
                gmr.receiveShadows = false;
            }
            else
            {
                coreGo.transform.localScale = new Vector3(0.56f, 0.56f, 1f);
                coreGo.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }

            // Silky FF/Octopath HDR ribbon trail following the arrow/arcane orb
            EnsureUltimate3DResources();
            var tr = root.AddComponent<TrailRenderer>();
            tr.time = (isArrow ? 0.085f : 0.22f) / spd;
            tr.minVertexDistance = 0.025f;
            tr.startWidth = isArrow ? 0.115f : 0.22f;
            tr.endWidth = 0.004f;
            tr.alignment = LineAlignment.View;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            var trailMat = CreateTrailMaterial(
                new Color(projColor.r * 2.45f, projColor.g * 2.45f, projColor.b * 2.45f, 1f),
                6.5f, 0.36f, 0.78f, (int)RenderQueue.Transparent + 29);
            tr.sharedMaterial = trailMat;
            var trGrad = new Gradient();
            trGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.Lerp(projColor, Color.white, 0.65f), 0f),
                    new GradientColorKey(projColor, 0.42f),
                    new GradientColorKey(projColor * 0.55f, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0.98f, 0f),
                    new GradientAlphaKey(0.68f, 0.45f),
                    new GradientAlphaKey(0f, 1f),
                });
            tr.colorGradient = trGrad;

            // Bowstring launch wind-snap burst at muzzle (gives unmistakable high-velocity bow release recoil!)
            if (isArrow && _sparkStreakParticleMat != null)
            {
                var muzzleGo = new GameObject("ArrowMuzzleWindSnap");
                muzzleGo.transform.SetParent(transform, false);
                muzzleGo.transform.position = startP;
                var mps = muzzleGo.AddComponent<ParticleSystem>();
                mps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var mm = mps.main;
                mm.duration = 0.22f / spd; mm.loop = false;
                mm.startLifetime = new ParticleSystem.MinMaxCurve(0.08f / spd, 0.16f / spd);
                mm.startSpeed = new ParticleSystem.MinMaxCurve(3.8f * spd, 8.2f * spd);
                mm.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.068f);
                mm.simulationSpace = ParticleSystemSimulationSpace.World;
                mm.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(2.2f, 3.6f, 2.4f, 1f), new Color(0.35f, 2.65f, 1.35f, 0.92f));
                var mem = mps.emission; mem.rateOverTime = 0f;
                mem.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
                var msh = mps.shape; msh.shapeType = ParticleSystemShapeType.Cone;
                msh.angle = 22f; msh.radius = 0.06f;
                muzzleGo.transform.rotation = Quaternion.LookRotation(initDir.normalized, Vector3.up);
                var mpsr = muzzleGo.GetComponent<ParticleSystemRenderer>();
                mpsr.renderMode = ParticleSystemRenderMode.Stretch;
                mpsr.lengthScale = 3.8f; mpsr.velocityScale = 0.06f;
                mpsr.sharedMaterial = _sparkStreakParticleMat;
                mpsr.shadowCastingMode = ShadowCastingMode.Off;
                mps.Play();
                Destroy(muzzleGo, 0.28f / spd);
            }

            // Trailing luminous pinpoint stardust & wind sparks
            var ps = root.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = flightDur + 0.08f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.10f / spd, 0.22f / spd);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(isArrow ? 0.045f : 0.068f, isArrow ? 0.095f : 0.135f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(projColor.r * 2.6f, projColor.g * 2.6f, projColor.b * 2.6f, 1f),
                new Color(2.8f, 2.9f, 2.5f, 0.95f));
            main.maxParticles = 48;
            var em = ps.emission;
            em.rateOverTime = (isArrow ? 220f : 140f) * spd;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = isArrow ? 0.035f : 0.08f;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var psr = root.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _pinpointStarParticleMat != null ? _pinpointStarParticleMat : _particleMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();

            if (stage != null)
            {
                stage.PulseVfxLight(fromWorldPos, projColor, 9.5f, 6.2f, flightDur + 0.15f / spd);
            }

            // Razor-taut flat ballistic arrow trajectory (zero slow floaty arc!) with explosive muzzle-launch ease!
            float arcLift = isArrow ? 0.025f : 0.16f;
            float t = 0f;
            while (t < flightDur)
            {
                float u = Mathf.Clamp01(t / flightDur);
                float moveU = isArrow ? (1f - Mathf.Pow(1f - u, 1.38f)) : Mathf.SmoothStep(0f, 1f, u);
                Vector3 prev = root.transform.position;
                Vector3 next = Vector3.Lerp(startP, endP, moveU);
                next.y += Mathf.Sin(moveU * Mathf.PI) * arcLift;
                root.transform.position = next;
                if (stage != null)
                {
                    stage.SetDynamicVfxLight(0, next + new Vector3(0f, 0.22f, -0.35f), projColor, 14.5f, 7.2f, 0.12f);
                }
                if (isArrow)
                {
                    Vector3 d = next - prev;
                    if (d.sqrMagnitude > 0.00001f)
                    {
                        float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                        coreGo.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
                    }
                }
                else
                {
                    float pulse = 0.28f + Mathf.Sin(u * Mathf.PI * 3f) * 0.055f;
                    coreGo.transform.localScale = new Vector3(pulse, pulse, 1f);
                    coreGo.transform.Rotate(0f, 0f, 480f * Time.deltaTime);
                }
                t += Time.deltaTime;
                yield return null;
            }
            root.transform.position = endP;
            coreGo.SetActive(false);
            if (mr != null) mr.enabled = false;
            em.rateOverTime = 0f;
            Destroy(coreMat);
            if (arrowGlowMat != null) Destroy(arrowGlowMat);
            Destroy(trailMat, 0.30f / spd);
            Destroy(root, 0.32f / spd);
        }

        /// <summary>
        /// Issue #49: HeavySlam seismic floor dust & pixel debris burst when giants/treants/armored foes land.
        /// </summary>
        public void SpawnHeavyShockwaveRing(Vector3 footWorldPos, Color accentCol, float scale = 1.0f)
        {
            EnsureSharedResources();
            SpawnFloorDustPuff(footWorldPos, 1.45f * scale, true);
            SpawnFloorDustPuff(footWorldPos, 1.45f * scale, false);

            var go = new GameObject("BattleHeavyShockwave");
            go.transform.SetParent(transform, false);
            go.transform.position = footWorldPos + new Vector3(0f, 0.06f, -0.06f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f * scale, 4.4f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.065f * scale, 0.130f * scale);
            main.gravityModifier = 0.85f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            Color dustyGold = Color.Lerp(accentCol, new Color(0.95f, 0.84f, 0.62f, 1f), 0.58f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(dustyGold.r * 1.85f, dustyGold.g * 1.85f, dustyGold.b * 1.85f, 1f),
                new Color(0.76f, 0.68f, 0.56f, 0.90f));
            main.maxParticles = 24;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.28f * scale;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _particleMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            Destroy(go, 0.65f);
        }

        /// <summary>
        /// Universal target-body-size adaptation formula shared identically by 3D Battle Stage & Editor Studio Preview.
        /// </summary>
        public static float ComputeTargetFitMultiplier(
            float targetWorldHeight,
            float refHeight = 1.0f,
            float fitStrength = 0.60f,
            float minFit = 0.75f,
            float maxFit = 1.65f)
        {
            if (targetWorldHeight <= 0.05f || fitStrength <= 0.001f) return 1f;
            float ratio = targetWorldHeight / Mathf.Max(0.25f, refHeight);
            float mult = Mathf.Pow(Mathf.Max(0.2f, ratio), Mathf.Clamp01(fitStrength));
            float lo = Mathf.Max(0.25f, minFit);
            float hi = Mathf.Max(lo, maxFit);
            return Mathf.Clamp(mult, lo, hi);
        }

        public Coroutine PlayEffectByKey(
            string vfxKey, Vector3 footWorldPos, Vector3 centerWorldPos,
            bool reverseDirection, float scaleMultiplier = 1f, float speedScale = 1f,
            float targetWorldHeight = 0f, string packIdOverride = null)
        {
            string key = string.IsNullOrWhiteSpace(vfxKey) ? "slash" : vfxKey.Trim().ToLowerInvariant();
            string packId = string.IsNullOrWhiteSpace(packIdOverride) ? ActiveVfxPackId : packIdOverride;
            if (string.Equals(packId, PackFlagship, StringComparison.OrdinalIgnoreCase))
            {
                return GetFlagshipPlayer().PlayEffect(
                    key, footWorldPos, centerWorldPos, reverseDirection,
                    Mathf.Clamp(scaleMultiplier, 0.35f, 3.0f), Mathf.Max(0.5f, speedScale), targetWorldHeight);
            }
            if (string.Equals(packId, PackOctopath, StringComparison.OrdinalIgnoreCase))
            {
                return GetSetCPlayer().PlayEffect(
                    key, footWorldPos, centerWorldPos, reverseDirection,
                    Mathf.Clamp(scaleMultiplier, 0.35f, 3.0f), Mathf.Max(0.5f, speedScale), targetWorldHeight);
            }
            if (string.Equals(packId, PackBlender, StringComparison.OrdinalIgnoreCase)
                && TryStartFlagshipUltimate3D(
                    key, footWorldPos, centerWorldPos, reverseDirection,
                    Mathf.Clamp(scaleMultiplier, 0.35f, 3.0f), Mathf.Max(0.5f, speedScale), targetWorldHeight,
                    out var flagshipUltRoutine))
            {
                return flagshipUltRoutine;
            }
            return StartCoroutine(PlayEffectRoutine(packId, key, footWorldPos, centerWorldPos, reverseDirection,
                Mathf.Clamp(scaleMultiplier, 0.35f, 3.0f), Mathf.Max(0.5f, speedScale), targetWorldHeight));
        }

        public float GetEffectDurationByKey(string vfxKey, string packIdOverride = null)
        {
            string key = string.IsNullOrWhiteSpace(vfxKey) ? "slash" : vfxKey.Trim().ToLowerInvariant();
            string packId = string.IsNullOrWhiteSpace(packIdOverride) ? ActiveVfxPackId : packIdOverride;
            if (string.Equals(packId, PackFlagship, StringComparison.OrdinalIgnoreCase))
            {
                return GetFlagshipPlayer().GetDurationForKey(key);
            }
            if (string.Equals(packId, PackOctopath, StringComparison.OrdinalIgnoreCase))
            {
                return GetSetCPlayer().GetDurationForKey(key);
            }
            if (string.Equals(packId, PackBlender, StringComparison.OrdinalIgnoreCase)
                && TryGetFlagshipUltimate3DDuration(key, out float ultDur))
            {
                return ultDur;
            }
            var asset = GetOrLoadAsset(packId, key);
            return asset.Frames / Mathf.Max(6f, asset.Fps);
        }

        private IEnumerator PlayEffectRoutine(
            string packId, string key, Vector3 footWorldPos, Vector3 centerWorldPos,
            bool reverseDirection, float scaleMultiplier, float speedScale, float targetWorldHeight)
        {
            EnsureSharedResources();
            var asset = GetOrLoadAsset(packId, key);

            float duration = (asset.Frames / Mathf.Max(6f, asset.Fps)) / speedScale;
            bool flipX = reverseDirection ? !asset.DefaultFlipX : asset.DefaultFlipX;

            Vector3 anchor = asset.AnchorAtCenter ? centerWorldPos : footWorldPos;
            var root = new GameObject($"BattleVFX_{packId}_{key}");
            root.transform.SetParent(transform, false);
            root.transform.position = anchor;

            float aspect = asset.FrameH > 0 ? (float)asset.FrameW / asset.FrameH : 1f;
            float targetFit = ComputeTargetFitMultiplier(
                targetWorldHeight, asset.TargetRefHeight, asset.TargetFitStrength, asset.MinFitScale, asset.MaxFitScale);
            float worldH = asset.WorldHeight * scaleMultiplier * targetFit;
            float worldW = worldH * aspect;

            // Offset quad so the exact sprite pivot (pivotX, pivotY from top-left) sits dead-on anchor!
            float pxLocal = (flipX ? (0.5f - asset.PivotX) : (asset.PivotX - 0.5f)) * worldW;
            float pyLocal = (0.5f - asset.PivotY) * worldH;
            Vector3 quadLocalOffset = new Vector3(-pxLocal, -pyLocal, 0f);

            var animatedMats = new List<Material>(4);
            var glowMats = new List<Material>(2);

            // Align strictly along camera-to-anchor ray so Back & Front layers project to identical screen pixels (zero tear!)
            Quaternion billboardTilt = Quaternion.Euler(18f, 0f, 0f);
            Camera cam = Camera.main;
            Vector3 toCam = new Vector3(0f, 0.32f, -0.95f).normalized;
            float camDist = 12.2f;
            if (cam != null)
            {
                Vector3 delta = cam.transform.position - anchor;
                if (delta.sqrMagnitude > 0.25f)
                {
                    camDist = delta.magnitude;
                    toCam = delta / camDist;
                }
            }

            // Back-to-front RenderQueue sort bias across staggered combat rows (larger Z = farther back -> lower queue)
            int depthBias = Mathf.Clamp(Mathf.RoundToInt((2.0f - anchor.z) * 3.0f), 0, 12);
            const float backRayDist = 0.16f;
            const float frontRayDist = 0.28f;
            float backPerspScale = (camDist + backRayDist) / Mathf.Max(1f, camDist);
            float frontPerspScale = (camDist - frontRayDist) / Mathf.Max(1f, camDist);

            // =========================================================================
            // LAYER 1 (FloorPass): Horizontal 3D Ground Glow + Ornate Floor Rune/Cracks
            // Strictly flat at y = footWorldPos.y + 0.025, ZTest = LessEqual -> UNDER ALL FEET!
            // =========================================================================
            Vector3 floorLocalPos = footWorldPos - anchor;
            Material floorGlowMat = SpawnFloorImpactGlow(root.transform, floorLocalPos, asset.LightColor,
                Mathf.Clamp(worldW * 0.78f, 1.0f, 3.4f), (int)RenderQueue.Transparent + 0);

            Material floorDecalMat = null;
            Transform floorDecalTf = null;
            float floorDecalBaseScale = Mathf.Clamp(asset.FloorScale * scaleMultiplier * Mathf.Clamp(targetFit, 0.85f, 1.45f), 0.9f, 4.6f);
            if (asset.FloorDecalTex != null)
            {
                var fdGo = new GameObject("FloorPass_Decal");
                fdGo.transform.SetParent(root.transform, false);
                fdGo.transform.localPosition = new Vector3(floorLocalPos.x, floorLocalPos.y + 0.026f, floorLocalPos.z);
                fdGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                fdGo.transform.localScale = new Vector3(floorDecalBaseScale, floorDecalBaseScale, 1f);
                var mf = fdGo.AddComponent<MeshFilter>();
                mf.sharedMesh = _quadMesh;
                var mr = fdGo.AddComponent<MeshRenderer>();
                var sh = _vfxBillboardShader ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                floorDecalMat = new Material(sh);
                asset.FloorDecalTex.filterMode = FilterMode.Bilinear;
                floorDecalMat.SetTexture("_BaseMap", asset.FloorDecalTex);
                floorDecalMat.SetColor("_BaseColor", new Color(asset.FloorColor.r, asset.FloorColor.g, asset.FloorColor.b, 0f));
                floorDecalMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                floorDecalMat.SetFloat("_DstBlend", (float)BlendMode.One);
                floorDecalMat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
                floorDecalMat.SetFloat("_ZWrite", 0f);
                floorDecalMat.SetFloat("_Cull", 0f);
                floorDecalMat.renderQueue = (int)RenderQueue.Transparent + 1;
                mr.sharedMaterial = floorDecalMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                floorDecalTf = fdGo.transform;
            }

            // =========================================================================
            // LAYER 2 (BackPass): Strictly BEHIND AlphaTest combatant (ZTest = LEqual)
            // =========================================================================
            if (asset.BackColor != null)
            {
                Vector3 pos = -toCam * backRayDist + (billboardTilt * quadLocalOffset) * backPerspScale;
                var mat = SpawnFlipbookQuad(root.transform, "BackColor", asset.BackColor, false,
                    Color.white, worldW * backPerspScale, worldH * backPerspScale, billboardTilt, pos,
                    (int)RenderQueue.Transparent + 2 + depthBias, CompareFunction.LessEqual);
                animatedMats.Add(mat);
            }
            if (asset.BackGlow != null)
            {
                Vector3 pos = -toCam * (backRayDist - 0.02f) + (billboardTilt * quadLocalOffset) * backPerspScale;
                Color hdr = new Color(asset.HdrGlowBoost, asset.HdrGlowBoost, asset.HdrGlowBoost, 1f);
                var mat = SpawnFlipbookQuad(root.transform, "BackGlow", asset.BackGlow, true,
                    hdr, worldW * backPerspScale, worldH * backPerspScale, billboardTilt, pos,
                    (int)RenderQueue.Transparent + 3 + depthBias, CompareFunction.LessEqual);
                animatedMats.Add(mat);
                glowMats.Add(mat);
            }

            // =========================================================================
            // LAYER 4 (FrontPass): TRUE 3D DEPTH (ZTest = LessEqual, NEVER Always!)
            // Stands cleanly in front of target (+toCam * frontRayDist) AND respects
            // occlusion behind closer front-row combatants and stage foreground pillars!
            // =========================================================================
            Color frontTint = asset.IsPixelFx ? Color.white : asset.FallbackHdrTint;
            Vector3 frontPos = toCam * frontRayDist + (billboardTilt * quadLocalOffset) * frontPerspScale;
            var frontMat = SpawnFlipbookQuad(root.transform, "FrontColor", asset.FrontColor, !asset.IsPixelFx,
                frontTint, worldW * frontPerspScale, worldH * frontPerspScale, billboardTilt, frontPos,
                (int)RenderQueue.Transparent + 16 + depthBias, CompareFunction.LessEqual);
            animatedMats.Add(frontMat);

            if (asset.FrontGlow != null)
            {
                Vector3 frontGlowPos = toCam * (frontRayDist + 0.02f) + (billboardTilt * quadLocalOffset) * frontPerspScale;
                Color hdr = new Color(asset.HdrGlowBoost, asset.HdrGlowBoost, asset.HdrGlowBoost, 1f);
                var mat = SpawnFlipbookQuad(root.transform, "FrontGlow", asset.FrontGlow, true,
                    hdr, worldW * frontPerspScale, worldH * frontPerspScale, billboardTilt, frontGlowPos,
                    (int)RenderQueue.Transparent + 17 + depthBias, CompareFunction.LessEqual);
                animatedMats.Add(mat);
                glowMats.Add(mat);
            }

            // =========================================================================
            // REAL-TIME URP LIGHTING, CHROMATIC RIM BOUNCE & STAGE DIMMING (4 UPGRADES)
            // =========================================================================
            var lightGo = new GameObject("VfxPointLight");
            lightGo.transform.SetParent(root.transform, false);
            Vector3 baseLightLocalPos = new Vector3(0f, asset.AnchorAtCenter ? 0.15f : 0.78f, -0.55f);
            lightGo.transform.localPosition = baseLightLocalPos;
            var ptLight = lightGo.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = asset.LightColor;
            ptLight.range = Mathf.Clamp(asset.LightRange * Mathf.Clamp(targetFit, 0.85f, 1.55f), 4.0f, 16.0f);
            ptLight.intensity = 0f;

            var activeStage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            if (activeStage != null && asset.ArenaDimAmount > 0.02f)
            {
                activeStage.RequestVfxArenaDim(asset.ArenaDimAmount, duration * 0.82f);
            }

            // Companion 60fps 3D HDR Hand-Painted Magic Particle Ensemble!
            SpawnPixelSparkBurst(root.transform, asset, duration);

            float tileX = 1f / asset.Columns;
            float tileY = 1f / asset.Rows;
            Vector2 uvScale = new Vector2(flipX ? -tileX : tileX, tileY);

            float elapsed = 0f;
            int lastFrame = -1;
            Color floorBase = new Color(asset.LightColor.r * 1.45f, asset.LightColor.g * 1.45f, asset.LightColor.b * 1.45f, 1f);
            float hitRatio = Mathf.Clamp(asset.HitTime / Mathf.Max(0.05f, duration), 0.08f, 0.72f);
            bool rimTriggered = false;
            bool flashTriggered = false;
            bool strobe2Triggered = false;
            string lCurve = string.IsNullOrEmpty(asset.LightCurve) ? "Bell" : asset.LightCurve;

            while (elapsed < duration)
            {
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
                int frame = Mathf.Clamp(Mathf.FloorToInt(u * asset.Frames), 0, asset.Frames - 1);

                if (frame != lastFrame)
                {
                    lastFrame = frame;
                    int col = frame % asset.Columns;
                    int rowFromTop = frame / asset.Columns;
                    int rowFromBottom = (asset.Rows - 1) - rowFromTop;

                    float offX = flipX ? (col + 1) * tileX : col * tileX;
                    float offY = rowFromBottom * tileY;
                    Vector2 uvOffset = new Vector2(offX, offY);

                    for (int m = 0; m < animatedMats.Count; m++)
                    {
                        var mat = animatedMats[m];
                        mat.SetTextureScale("_BaseMap", uvScale);
                        mat.SetTextureOffset("_BaseMap", uvOffset);
                    }
                }

                // 1. Multi-Phase Real-Time Light Envelope + Moving Meteor / Rainbow Hue Cycling
                float lightEnv = EvaluateLightEnvelope(lCurve, u, hitRatio);
                ptLight.intensity = asset.LightIntensity * lightEnv;
                if (string.Equals(lCurve, "RainbowCycle", StringComparison.OrdinalIgnoreCase))
                {
                    ptLight.color = Color.HSVToRGB(Mathf.Repeat(u * 1.35f + 0.08f, 1f), 0.78f, 1.0f);
                }
                else if (string.Equals(lCurve, "MeteorDescent", StringComparison.OrdinalIgnoreCase))
                {
                    if (u < hitRatio)
                    {
                        float du = u / Mathf.Max(0.01f, hitRatio);
                        lightGo.transform.localPosition = Vector3.Lerp(
                            new Vector3(flipX ? -2.2f : 2.2f, 3.8f, -0.45f),
                            baseLightLocalPos,
                            du * du);
                    }
                    else
                    {
                        lightGo.transform.localPosition = baseLightLocalPos;
                    }
                }

                // 2. Target & Adjacent Combatant Elemental Rim-Light Bounce (preserves albedo!)
                if (!rimTriggered && u >= hitRatio * 0.78f && activeStage != null && asset.TargetRimIntensity > 0.05f)
                {
                    rimTriggered = true;
                    activeStage.PulseVfxRimAround(
                        centerWorldPos,
                        ptLight.color,
                        asset.TargetRimRadius,
                        Mathf.Max(0.28f, duration * (1f - hitRatio * 0.55f)),
                        asset.TargetRimIntensity);
                }

                // 3. Sky / Directional Flash on Lightning Strobe / Detonation Peak
                if (!flashTriggered && u >= hitRatio && activeStage != null && asset.SkyFlashIntensity > 0.05f)
                {
                    flashTriggered = true;
                    activeStage.PulseSkyFlash(ptLight.color, asset.SkyFlashIntensity, 0.14f / speedScale);
                }
                if (!strobe2Triggered && string.Equals(lCurve, "TripleStrobe", StringComparison.OrdinalIgnoreCase)
                    && u >= Mathf.Min(0.85f, hitRatio + 0.22f) && activeStage != null && asset.SkyFlashIntensity > 0.05f)
                {
                    strobe2Triggered = true;
                    activeStage.PulseSkyFlash(ptLight.color, asset.SkyFlashIntensity * 0.85f, 0.11f / speedScale);
                }

                // 4. Synchronized Horizontal FloorPass Decal & Bounce Glow
                if (floorGlowMat != null)
                {
                    float floorStrength = asset.AnchorAtCenter ? 0.08f : 0.24f;
                    float gAlpha = lightEnv * floorStrength;
                    floorGlowMat.SetColor("_BaseColor", new Color(floorBase.r * gAlpha, floorBase.g * gAlpha, floorBase.b * gAlpha, gAlpha));
                }
                if (floorDecalMat != null && floorDecalTf != null)
                {
                    float fdIn = Mathf.Clamp01(u / 0.16f);
                    float fdOut = Mathf.Clamp01((1f - u) / 0.22f);
                    float fdAlpha = fdIn * fdOut;
                    float fdExpand = Mathf.Lerp(0.45f, 1.0f, Mathf.SmoothStep(0f, 1f, fdIn));
                    floorDecalTf.localScale = new Vector3(floorDecalBaseScale * fdExpand, floorDecalBaseScale * fdExpand, 1f);
                    if (Mathf.Abs(asset.FloorSpinSpeed) > 0.1f)
                    {
                        floorDecalTf.localRotation = Quaternion.Euler(90f, 0f, elapsed * asset.FloorSpinSpeed);
                    }
                    float fi = asset.FloorIntensity * (0.75f + 0.45f * lightEnv);
                    Color fc = string.Equals(lCurve, "RainbowCycle", StringComparison.OrdinalIgnoreCase)
                        ? Color.Lerp(asset.FloorColor, ptLight.color, 0.45f)
                        : asset.FloorColor;
                    floorDecalMat.SetColor("_BaseColor", new Color(fc.r * fi, fc.g * fi, fc.b * fi, fdAlpha));
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            ptLight.intensity = 0f;
            if (floorDecalMat != null) Destroy(floorDecalMat);
            for (int i = 0; i < root.transform.childCount; i++)
            {
                var child = root.transform.GetChild(i);
                if (child.name.Contains("Color") || child.name.Contains("Glow") || child.name.Contains("Floor"))
                    child.gameObject.SetActive(false);
            }

            float lingerSec = asset.AnchorAtCenter ? 0.28f : 0.65f;
            yield return new WaitForSeconds(lingerSec / speedScale);

            if (floorGlowMat != null) Destroy(floorGlowMat);
            for (int m = 0; m < animatedMats.Count; m++)
            {
                if (animatedMats[m] != null) Destroy(animatedMats[m]);
            }
            if (root != null) Destroy(root);
        }

        private Texture2D GetOrCreateSoftFloorGlowTexture()
        {
            if (_softFloorGlowTex != null) return _softFloorGlowTex;
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                name = "HD2D_SoftGaussianFloorGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[N * N];
            float half = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r2 = dx * dx + dy * dy;
                    float r = Mathf.Sqrt(r2);
                    // Pure smooth Gaussian falloff reaching exact 0 before texture edge (ZERO visible circle boundary!)
                    float edgeFade = Mathf.Clamp01(1f - r);
                    float g = Mathf.Exp(-r2 * 4.2f) * edgeFade * edgeFade;
                    px[y * N + x] = new Color(g, g, g, g);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            _softFloorGlowTex = tex;
            return _softFloorGlowTex;
        }

        private Material SpawnFloorImpactGlow(Transform parent, Vector3 footOffset, Color tint, float diameter, int renderQueue)
        {
            var tex = GetOrCreateSoftFloorGlowTexture();
            if (tex == null) return null;

            var go = new GameObject("FloorImpactGlow");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = footOffset + new Vector3(0f, 0.048f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(diameter * 1.15f, diameter * 0.82f, 1f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _quadMesh;
            var mr = go.AddComponent<MeshRenderer>();

            var shader = _vfxBillboardShader ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, 0f));
            mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.renderQueue = renderQueue;

            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mat;
        }

        private Material SpawnFlipbookQuad(
            Transform parent, string name, Texture2D tex, bool additive, Color tint,
            float worldW, float worldH, Quaternion tilt, Vector3 localPos, int renderQueue, CompareFunction zTest)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = tilt;
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(worldW, worldH, 1f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _quadMesh;
            var mr = go.AddComponent<MeshRenderer>();

            bool useCustom = _vfxBillboardShader != null;
            var shader = useCustom ? _vfxBillboardShader : (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            var mat = new Material(shader);
            if (tex != null)
            {
                // Preserve the Texture2D's configured FilterMode (Bilinear for 512px Flipbooks_Blender, Point for classic pixel packs).
                mat.SetTexture("_BaseMap", tex);
            }
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_SrcBlend", additive ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_Cull", 0f);
            if (useCustom)
            {
                mat.SetFloat("_ZTest", (float)zTest);
            }
            else
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", additive ? 2f : 0f);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.renderQueue = renderQueue;

            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mat;
        }

        private static ParticleSystem.MinMaxGradient BuildMagicParticleColor(string key, Color tint)
        {
            string k = (key ?? string.Empty).ToLowerInvariant();
            if (k == "rainbow_nova" || k == "heal_all")
            {
                // True 7-color Rainbow Castle gem palette (Ruby, Amber, Gold, Emerald, Cyan, Sapphire, Amethyst)
                var grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1.00f, 0.20f, 0.34f), 0.00f),
                        new GradientColorKey(new Color(1.00f, 0.58f, 0.12f), 0.16f),
                        new GradientColorKey(new Color(1.00f, 0.90f, 0.22f), 0.33f),
                        new GradientColorKey(new Color(0.18f, 0.95f, 0.48f), 0.50f),
                        new GradientColorKey(new Color(0.18f, 0.86f, 1.00f), 0.67f),
                        new GradientColorKey(new Color(0.32f, 0.52f, 1.00f), 0.83f),
                        new GradientColorKey(new Color(0.84f, 0.32f, 1.00f), 1.00f),
                    },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                var mm = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
                return mm;
            }
            if (k == "earth_light")
            {
                var grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1.00f, 0.84f, 0.30f), 0.00f),
                        new GradientColorKey(new Color(1.00f, 0.56f, 0.10f), 0.45f),
                        new GradientColorKey(new Color(0.36f, 0.96f, 0.62f), 0.82f),
                        new GradientColorKey(new Color(1.00f, 0.96f, 0.68f), 1.00f),
                    },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                return new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
            }
            if (k == "dark" || k == "dark_fire" || k == "dark_storm")
            {
                Color cA = new Color(0.76f, 0.22f, 1.00f, 1f);
                Color cB = k == "dark_storm"
                    ? new Color(0.32f, 0.96f, 0.44f, 1f)
                    : new Color(1.00f, 0.30f, 0.72f, 1f);
                return new ParticleSystem.MinMaxGradient(cA * 1.45f, cB * 1.45f);
            }
            Color hi = new Color(
                Mathf.Min(1.75f, tint.r * 1.55f + 0.18f),
                Mathf.Min(1.75f, tint.g * 1.55f + 0.18f),
                Mathf.Min(1.75f, tint.b * 1.55f + 0.18f), 1f);
            Color lo = new Color(tint.r * 1.35f, tint.g * 1.35f, tint.b * 1.35f, 1f);
            return new ParticleSystem.MinMaxGradient(lo, hi);
        }

        private void SpawnPixelSparkBurst(Transform parent, FlipbookAsset asset, float duration)
        {
            string k = (asset.Key ?? string.Empty).ToLowerInvariant();
            bool isUltimate = k == "rainbow_nova" || k == "earth_light" || k == "holy" || k == "meteor"
                || k == "mega_explosion" || k == "dark" || k == "dark_fire" || k == "fire_pillar"
                || k == "thunder" || k == "storm" || k == "dark_storm";
            bool isMagicStar = k == "rainbow_nova" || k == "earth_light" || k == "holy" || k == "heal"
                || k == "heal_all" || k == "mp_restore" || k == "defend" || k == "buff_atk"
                || k == "dark" || k == "thunder" || k == "thunder_bolt" || k == "thunder_slash"
                || k == "storm" || k == "dark_storm" || k == "wind_cutter";

            // Sync peak burst strictly to each skill's visual climax/impact frame (NOT prematurely at t=0!)
            float burstDelay = 0.04f;
            if (k == "meteor") burstDelay = duration * 0.38f;
            else if (k == "rainbow_nova") burstDelay = duration * 0.38f;
            else if (k == "dark") burstDelay = duration * 0.52f;
            else if (k == "mega_explosion") burstDelay = duration * 0.17f;
            else if (k == "fire_ball") burstDelay = duration * 0.34f;
            else if (k == "holy" || k == "earth_light") burstDelay = duration * 0.16f;

            var colorDist = BuildMagicParticleColor(k, asset.LightColor);
            bool isCircle = string.Equals(asset.SparkShape, "Circle", StringComparison.OrdinalIgnoreCase);

            // -----------------------------------------------------------------
            // Layer 1: Impact-Synced High-Impact HDR Star-Flare & Spark Shower
            // -----------------------------------------------------------------
            var psGo = new GameObject("PixelSparks_Impact");
            psGo.transform.SetParent(parent, false);
            psGo.transform.localPosition = new Vector3(0f, asset.AnchorAtCenter ? 0.08f : 0.72f, -0.24f);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            int burstCount = isUltimate
                ? Mathf.Clamp(Mathf.RoundToInt(asset.SparkCount * 2.4f), 42, 78)
                : Mathf.Clamp(Mathf.RoundToInt(asset.SparkCount * 1.35f), 14, 34);

            var main = ps.main;
            main.loop = false;
            main.duration = Mathf.Max(0.45f, duration);
            main.startLifetime = isUltimate
                ? new ParticleSystem.MinMaxCurve(0.42f, 0.88f)
                : new ParticleSystem.MinMaxCurve(0.26f, 0.54f);
            main.startSpeed = isUltimate
                ? new ParticleSystem.MinMaxCurve(asset.SparkSpeedMin * 0.85f, asset.SparkSpeedMax * 1.15f)
                : new ParticleSystem.MinMaxCurve(asset.SparkSpeedMin * 0.9f, asset.SparkSpeedMax);
            main.startSize = isMagicStar
                ? new ParticleSystem.MinMaxCurve(0.08f, isUltimate ? 0.22f : 0.16f)
                : new ParticleSystem.MinMaxCurve(0.055f, isUltimate ? 0.14f : 0.11f);
            main.gravityModifier = (k == "holy" || k == "heal" || k == "heal_all" || k == "mp_restore" || k == "earth_light" || k == "buff_atk")
                ? -0.22f
                : (k == "rainbow_nova" || k == "dark" ? 0.12f : asset.SparkGravity * 0.85f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = colorDist;
            main.maxParticles = burstCount + 32;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            if (isUltimate)
            {
                short wave1 = (short)Mathf.RoundToInt(burstCount * 0.72f);
                short wave2 = (short)Mathf.Max(8, burstCount - wave1);
                emission.SetBursts(new[]
                {
                    new ParticleSystem.Burst(burstDelay, wave1),
                    new ParticleSystem.Burst(burstDelay + 0.14f, wave2),
                });
            }
            else
            {
                emission.SetBursts(new[] { new ParticleSystem.Burst(burstDelay, (short)burstCount) });
            }

            var shape = ps.shape;
            shape.shapeType = isCircle ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Sphere;
            shape.radius = isUltimate ? (isCircle ? 0.88f : 0.42f) : (isCircle ? 0.52f : 0.24f);

            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.dampen = isMagicStar ? 0.14f : 0.08f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = isUltimate ? 0.55f : 0.25f;
            noise.frequency = 1.6f;
            noise.scrollSpeed = 0.8f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            var twinkle = new AnimationCurve(
                new Keyframe(0.00f, 0.25f),
                new Keyframe(0.14f, 1.05f),
                new Keyframe(0.48f, 0.78f),
                new Keyframe(0.72f, 0.92f),
                new Keyframe(1.00f, 0.00f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, twinkle);

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            string pStyle = string.IsNullOrEmpty(asset.ParticleStyle) ? (isMagicStar ? "star4" : "ember") : asset.ParticleStyle;
            psr.sharedMaterial = GetParticleMaterialForStyle(pStyle);
            psr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();

            // -----------------------------------------------------------------
            // Layer 2: Continuous Swirling Magic Stardust / Floating Embers Nebula
            //          (gives ultimates & magic true ethereal richness + lingering afterglow!)
            // -----------------------------------------------------------------
            if (!asset.AnchorAtCenter)
            {
                var dustGo = new GameObject("PixelMagicDust_Nebula");
                dustGo.transform.SetParent(parent, false);
                dustGo.transform.localPosition = new Vector3(0f, 0.42f, -0.18f);
                var dps = dustGo.AddComponent<ParticleSystem>();
                dps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                var dMain = dps.main;
                dMain.loop = false;
                dMain.duration = Mathf.Max(0.45f, duration * 0.96f);
                dMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.02f);
                dMain.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, isUltimate ? 1.45f : 0.85f);
                dMain.startSize = new ParticleSystem.MinMaxCurve(0.065f, isUltimate ? 0.195f : 0.135f);
                dMain.gravityModifier = -0.28f; // Gentle buoyant rise like authentic JRPG magic motes!
                dMain.simulationSpace = ParticleSystemSimulationSpace.World;
                dMain.startColor = colorDist;
                dMain.maxParticles = isUltimate ? 96 : 42;

                var dEm = dps.emission;
                dEm.rateOverTime = isUltimate ? 58f : 22f;
                if (k == "rainbow_nova" || k == "dark" || k == "earth_light" || k == "holy" || k == "blessing_aura" || k == "victory_levelup_beam")
                {
                    // Extra pre-climax shimmering charge-up stardust right from frame 1!
                    dEm.SetBursts(new[] { new ParticleSystem.Burst(0.02f, (short)(isUltimate ? 20 : 10)) });
                }

                var dShape = dps.shape;
                dShape.shapeType = ParticleSystemShapeType.Cone;
                dShape.angle = isUltimate ? 32f : 22f;
                dShape.radius = isUltimate ? 0.95f : 0.58f;
                dShape.rotation = new Vector3(-90f, 0f, 0f);

                var dNoise = dps.noise;
                dNoise.enabled = true;
                dNoise.strength = isUltimate ? 0.72f : 0.42f;
                dNoise.frequency = 1.25f;
                dNoise.scrollSpeed = 0.95f;

                var dSize = dps.sizeOverLifetime;
                dSize.enabled = true;
                var dustCurve = new AnimationCurve(
                    new Keyframe(0.00f, 0.00f),
                    new Keyframe(0.18f, 1.00f),
                    new Keyframe(0.55f, 0.55f),
                    new Keyframe(0.76f, 0.95f),
                    new Keyframe(1.00f, 0.00f));
                dSize.size = new ParticleSystem.MinMaxCurve(1f, dustCurve);

                var dpsr = dustGo.GetComponent<ParticleSystemRenderer>();
                dpsr.renderMode = ParticleSystemRenderMode.Billboard;
                string secondaryStyle = (pStyle == "feather" || pStyle == "crystal" || pStyle == "wind" || pStyle == "smoke" || pStyle == "dust")
                    ? pStyle
                    : "star4";
                dpsr.sharedMaterial = GetParticleMaterialForStyle(secondaryStyle);
                dpsr.shadowCastingMode = ShadowCastingMode.Off;
                dps.Play();
            }
        }

        private Shader _particleUnlitShader;

        private Shader ResolveParticleUnlitShader()
        {
            if (_particleUnlitShader == null)
            {
                _particleUnlitShader = Resources.Load<Shader>("Shaders/HD2DParticleUnlit")
                    ?? Shader.Find("RainbowEngine/HD2DParticleUnlit")
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? _vfxBillboardShader
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
            }
            return _particleUnlitShader;
        }

        private void EnsureSharedResources()
        {
            if (_vfxBillboardShader == null)
            {
                _vfxBillboardShader = Shader.Find("RainbowEngine/HD2DVfxBillboard")
                    ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard");
            }

            if (_quadMesh == null)
            {
                _quadMesh = new Mesh { name = "HD2D_VfxQuad" };
                _quadMesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                };
                _quadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                _quadMesh.uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f),
                };
                _quadMesh.RecalculateNormals();
            }

            if (_particleMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                _particleMat = new Material(shader) { name = "HD2D_PixelSparkMat" };
                // Crisp 8x8 pixel-art diamond ember texture (bright core + stepped square-pixel halo)
                const int S = 8;
                var pxTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var cols = new Color[S * S];
                float c = (S - 1) * 0.5f;
                for (int y = 0; y < S; y++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        float d = Mathf.Abs(x - c) + Mathf.Abs(y - c);
                        float a = d <= 1.6f ? 1f : (d <= 2.7f ? 0.65f : (d <= 3.6f ? 0.25f : 0f));
                        cols[y * S + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                pxTex.SetPixels(cols);
                pxTex.Apply(false, true);
                _particleMat.SetTexture("_BaseMap", pxTex);
                _particleMat.SetColor("_BaseColor", Color.white);
                _particleMat.SetFloat("_Surface", 1f);
                _particleMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                _particleMat.SetFloat("_DstBlend", (float)BlendMode.One);
                _particleMat.SetFloat("_ZWrite", 0f);
                _particleMat.renderQueue = (int)RenderQueue.Transparent + 32;
            }

            if (_starParticleMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                _starParticleMat = new Material(shader) { name = "HD2D_PixelMagicStarMat" };
                // Crisp 16x16 classic FF/Octopath 4-point pixel magic star-glint!
                const int N = 16;
                var starTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var cols = new Color[N * N];
                float c = (N - 1) * 0.5f;
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        float dx = Mathf.Abs(x - c);
                        float dy = Mathf.Abs(y - c);
                        float manhattan = dx + dy;
                        float core = Mathf.Clamp01(1f - manhattan / 3.4f);
                        // Crisp 4-point tapered cross rays
                        float rayH = dy <= 0.85f ? Mathf.Clamp01(1f - dx / 7.5f) : (dy <= 1.6f ? Mathf.Clamp01(1f - dx / 4.2f) * 0.55f : 0f);
                        float rayV = dx <= 0.85f ? Mathf.Clamp01(1f - dy / 7.5f) : (dx <= 1.6f ? Mathf.Clamp01(1f - dy / 4.2f) * 0.55f : 0f);
                        float a = Mathf.Clamp01(Mathf.Max(core, Mathf.Max(rayH, rayV)));
                        cols[y * N + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                starTex.SetPixels(cols);
                starTex.Apply(false, true);
                _starParticleMat.SetTexture("_BaseMap", starTex);
                _starParticleMat.SetColor("_BaseColor", Color.white);
                _starParticleMat.SetFloat("_Surface", 1f);
                _starParticleMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                _starParticleMat.SetFloat("_DstBlend", (float)BlendMode.One);
                _starParticleMat.SetFloat("_ZWrite", 0f);
                _starParticleMat.renderQueue = (int)RenderQueue.Transparent + 33;
            }
        }

        private FlipbookAsset GetOrLoadAsset(string packId, string key)
        {
            string cacheKey = $"{packId}:{key}";
            if (_cacheByPackKey.TryGetValue(cacheKey, out var cached)
                && cached != null
                && cached.FrontColor != null)
            {
                return cached;
            }

            var loaded = TryLoadFromFolder(GetPackResourceFolder(packId), key);
            if (loaded == null && !string.Equals(packId, PackPixelFx, StringComparison.OrdinalIgnoreCase))
            {
                // Graceful fallback to Set A if a custom user key doesn't exist in Set B yet
                loaded = TryLoadFromFolder(GetPackResourceFolder(PackPixelFx), key);
            }
            if (loaded == null)
            {
                loaded = BuildProceduralFallback(key);
            }

            _cacheByPackKey[cacheKey] = loaded;
            return loaded;
        }

        private static float EvaluateLightEnvelope(string curve, float u, float hitRatio)
        {
            u = Mathf.Clamp01(u);
            if (string.Equals(curve, "ImpactSpike", StringComparison.OrdinalIgnoreCase)
                || string.Equals(curve, "MeteorDescent", StringComparison.OrdinalIgnoreCase))
            {
                if (u < hitRatio)
                {
                    float pre = u / Mathf.Max(0.01f, hitRatio);
                    return 0.18f + 0.34f * pre * pre;
                }
                float post = (u - hitRatio) / Mathf.Max(0.01f, 1f - hitRatio);
                return Mathf.Clamp01(1.35f * Mathf.Pow(1f - post, 1.85f));
            }
            if (string.Equals(curve, "TripleStrobe", StringComparison.OrdinalIgnoreCase))
            {
                float s1 = Mathf.Exp(-Mathf.Pow((u - hitRatio) / 0.055f, 2f)) * 1.40f;
                float s2 = Mathf.Exp(-Mathf.Pow((u - Mathf.Min(0.88f, hitRatio + 0.20f)) / 0.055f, 2f)) * 1.25f;
                float s3 = Mathf.Exp(-Mathf.Pow((u - Mathf.Min(0.94f, hitRatio + 0.38f)) / 0.065f, 2f)) * 0.92f;
                return Mathf.Clamp(Mathf.Max(s1, Mathf.Max(s2, s3)) + 0.18f * Mathf.Sin(u * Mathf.PI), 0f, 1.45f);
            }
            if (string.Equals(curve, "SustainedAura", StringComparison.OrdinalIgnoreCase))
            {
                float fin = Mathf.Clamp01(u / 0.18f);
                float fout = Mathf.Clamp01((1f - u) / 0.24f);
                return fin * fout * (0.85f + 0.18f * Mathf.Sin(u * Mathf.PI * 6f));
            }
            if (string.Equals(curve, "RainbowCycle", StringComparison.OrdinalIgnoreCase))
            {
                float fin = Mathf.Clamp01(u / 0.14f);
                float fout = Mathf.Clamp01((1f - u) / 0.22f);
                float burst = Mathf.Exp(-Mathf.Pow((u - hitRatio) / 0.14f, 2f)) * 0.55f;
                return Mathf.Clamp01(fin * fout * 0.92f + burst);
            }
            return Mathf.Sin(Mathf.Pow(u, 0.72f) * Mathf.PI);
        }

        private Material GetParticleMaterialForStyle(string style)
        {
            EnsureSharedResources();
            string k = string.IsNullOrWhiteSpace(style) ? "star4" : style.Trim().ToLowerInvariant();
            if (_customParticleMats.TryGetValue(k, out var cached) && cached != null) return cached;

            string resPath = null;
            bool additive = true;
            switch (k)
            {
                case "star4": case "prism7": case "soul": case "lightning":
                    resPath = "VFX/Particles/p_star4"; additive = true; break;
                case "crystal": case "shard":
                    resPath = "VFX/Particles/p_crystal"; additive = true; break;
                case "feather": case "petal":
                    resPath = "VFX/Particles/p_feather"; additive = true; break;
                case "wind": case "leaf":
                    resPath = "VFX/Particles/p_wind_swirl"; additive = true; break;
                case "smoke":
                    resPath = "VFX/Particles/p_smoke_puff"; additive = false; break;
                case "dust":
                    resPath = "VFX/Particles/p_dust_cloud"; additive = false; break;
                default:
                    return _particleMat;
            }

            var tex = Resources.Load<Texture2D>(resPath);
            if (tex == null) return (k == "star4" || k == "prism7") ? _starParticleMat : _particleMat;

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = $"HD2D_Particle_{k}" };
            tex.filterMode = FilterMode.Bilinear;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)RenderQueue.Transparent + (additive ? 34 : 31);
            _customParticleMats[k] = mat;
            return mat;
        }

        private static FlipbookAsset TryLoadFromFolder(string folder, string key)
        {
            var frontColor = Resources.Load<Texture2D>($"{folder}/{key}");
            var metaAsset = Resources.Load<TextAsset>($"{folder}/{key}");
            if (frontColor == null || metaAsset == null) return null;

            var meta = JsonUtility.FromJson<PixelFxMeta>(metaAsset.text);
            if (meta == null || meta.frames <= 0 || meta.columns <= 0 || meta.rows <= 0) return null;

            // High-res HD-2D cel/AI VFX flipbooks (Flipbooks_Blender) use smooth Bilinear filtering
            // like Octopath Traveler 2 / Star Ocean 2 R to avoid giant nearest-neighbor pixel blocks on full-screen spells.
            bool useBilinear = folder.IndexOf("Flipbooks_Blender", StringComparison.OrdinalIgnoreCase) >= 0;
            FilterMode vfxFilter = useBilinear ? FilterMode.Bilinear : FilterMode.Point;
            frontColor.filterMode = vfxFilter;
            frontColor.wrapMode = TextureWrapMode.Clamp;
            var frontGlow = meta.hasGlow ? Resources.Load<Texture2D>($"{folder}/{key}_glow") : null;
            var backColor = meta.hasBack ? Resources.Load<Texture2D>($"{folder}/{key}_back") : null;
            var backGlow = meta.hasBackGlow ? Resources.Load<Texture2D>($"{folder}/{key}_back_glow") : null;
            if (frontGlow != null) { frontGlow.filterMode = vfxFilter; frontGlow.wrapMode = TextureWrapMode.Clamp; }
            if (backColor != null) { backColor.filterMode = vfxFilter; backColor.wrapMode = TextureWrapMode.Clamp; }
            if (backGlow != null) { backGlow.filterMode = vfxFilter; backGlow.wrapMode = TextureWrapMode.Clamp; }

            Texture2D floorDecalTex = !string.IsNullOrWhiteSpace(meta.floorDecal)
                ? Resources.Load<Texture2D>($"VFX/FloorDecals/{meta.floorDecal.Trim()}")
                : null;
            if (floorDecalTex != null) floorDecalTex.filterMode = FilterMode.Bilinear;

            Color lCol = (meta.lightColor != null && meta.lightColor.Length >= 3)
                ? new Color(meta.lightColor[0], meta.lightColor[1], meta.lightColor[2])
                : Color.white;
            Color fCol = (meta.floorColor != null && meta.floorColor.Length >= 3)
                ? new Color(meta.floorColor[0], meta.floorColor[1], meta.floorColor[2])
                : lCol;

            return new FlipbookAsset
            {
                Key = key,
                FrontColor = frontColor,
                FrontGlow = frontGlow,
                BackColor = backColor,
                BackGlow = backGlow,
                FloorDecalTex = floorDecalTex,
                Frames = meta.frames,
                Columns = meta.columns,
                Rows = meta.rows,
                FrameW = Mathf.Max(1, meta.frameW),
                FrameH = Mathf.Max(1, meta.frameH),
                PivotX = meta.pivotX,
                PivotY = meta.pivotY,
                Fps = Mathf.Max(8f, meta.fps),
                WorldHeight = Mathf.Max(0.8f, meta.worldHeight),
                TargetRefHeight = meta.targetRefHeight > 0.1f ? meta.targetRefHeight : 1.0f,
                TargetFitStrength = Mathf.Clamp01(meta.targetFitStrength),
                MinFitScale = meta.minFitScale > 0.1f ? meta.minFitScale : 0.75f,
                MaxFitScale = meta.maxFitScale > 0.1f ? meta.maxFitScale : 1.65f,
                AnchorAtCenter = string.Equals(meta.anchorMode, "center", StringComparison.OrdinalIgnoreCase),
                DefaultFlipX = meta.defaultFlipX,
                LightColor = lCol,
                LightIntensity = meta.lightIntensity,
                LightRange = meta.lightRange > 0.5f ? meta.lightRange : 7.2f,
                LightCurve = string.IsNullOrEmpty(meta.lightCurve) ? "Bell" : meta.lightCurve,
                ArenaDimAmount = Mathf.Clamp(meta.arenaDimAmount, 0f, 0.78f),
                TargetRimIntensity = meta.targetRimIntensity > 0f ? meta.targetRimIntensity : 1.15f,
                TargetRimRadius = meta.targetRimRadius > 0.5f ? meta.targetRimRadius : 4.2f,
                SkyFlashIntensity = Mathf.Max(0f, meta.skyFlashIntensity),
                HitTime = meta.hitTime > 0f ? meta.hitTime : 0.08f,
                HdrGlowBoost = Mathf.Max(1.0f, meta.hdrGlowBoost),
                IsPixelFx = true,
                FallbackHdrTint = Color.white,
                SparkCount = meta.sparkCount > 0 ? meta.sparkCount : 9,
                SparkGravity = meta.sparkGravity,
                SparkSpeedMin = meta.sparkSpeedMin > 0f ? meta.sparkSpeedMin : 2.0f,
                SparkSpeedMax = meta.sparkSpeedMax > 0f ? meta.sparkSpeedMax : 4.8f,
                SparkShape = string.IsNullOrEmpty(meta.sparkShape) ? "Sphere" : meta.sparkShape,
                ParticleStyle = string.IsNullOrEmpty(meta.particleStyle) ? "star4" : meta.particleStyle,
                FloorScale = meta.floorScale > 0.2f ? meta.floorScale : 1.9f,
                FloorSpinSpeed = meta.floorSpinSpeed,
                FloorIntensity = meta.floorIntensity > 0.1f ? meta.floorIntensity : 1.55f,
                FloorColor = fCol,
            };
        }

        private static FlipbookAsset BuildProceduralFallback(string key)
        {
            const int frameSize = 64;
            const int frames = 6;
            var tex = new Texture2D(frameSize * frames, frameSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = $"FallbackVFX_{key}",
            };

            for (int f = 0; f < frames; f++)
            {
                float progress = f / (float)(frames - 1);
                for (int y = 0; y < frameSize; y++)
                {
                    for (int x = 0; x < frameSize; x++)
                    {
                        float nx = (x - 31.5f) / 31.5f;
                        float ny = (y - 31.5f) / 31.5f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float ring = Mathf.Exp(-Mathf.Pow((r - (0.15f + progress * 0.72f)) / 0.14f, 2f)) * (1f - progress * 0.55f);
                        float alpha = ring > 0.14f ? Mathf.Clamp01(ring) : 0f;
                        tex.SetPixel(f * frameSize + x, y, new Color(1f, 0.92f, 0.72f, alpha));
                    }
                }
            }
            tex.Apply();

            return new FlipbookAsset
            {
                Key = key,
                FrontColor = tex,
                Frames = frames,
                Columns = frames,
                Rows = 1,
                FrameW = frameSize,
                FrameH = frameSize,
                PivotX = 0.5f,
                PivotY = 0.5f,
                Fps = 16f,
                WorldHeight = 1.95f,
                AnchorAtCenter = true,
                LightColor = new Color(1f, 0.85f, 0.55f),
                LightIntensity = 6.0f,
                HdrGlowBoost = 2.0f,
                IsPixelFx = false,
                FallbackHdrTint = new Color(2.2f, 2.0f, 1.5f, 1f),
                SparkCount = 9,
                SparkGravity = 1.15f,
                SparkSpeedMin = 2.0f,
                SparkSpeedMax = 4.8f,
                SparkShape = "Sphere",
            };
        }
    }
}
