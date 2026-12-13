using System;
using System.Collections.Generic;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Models;
using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    public enum BossExit
    {
        None,
        NightVeil, // 暗幕垂落，紫羽向两侧滑落
        Eclipse, // 赤黑漩涡收缩，余烬向外反冲
        FallenGuard, // 碎甲落地，金屑弹起
        ForestBreath, // 青叶随林风向右上飘散
        EmberWake, // 橙红余火向后飞散
        NightMoths, // 披风散作夜蛾，掠向林梢
        StandardFall, // 铜色碎片斜落，分两道贴地滑开
        TowerRuin, // 紫晶先抬升，再层层坠落
        PrismSplit, // 冰蓝棱晶沿六个方向碎开
        ShadowRetreat, // 残影被抽向身后，留下绯红火星
        TrialStars, // 金蓝星屑沿双弧升空
        CovenReturn, // 夜蛾逆飞，收进最后一簇咒火
        BrokenOath, // 紫黑甲片沿斜线错开后坠地
        WarPyre, // 赤焰从脚下卷起，火星散尽
        PrayerBreak, // 祷文碎成弯折的紫电
        ForsakenGale, // 青叶分成两股反向回旋
        CavernEcho, // 幽紫余辉分三层向中心收拢
    }

    public readonly struct BossDefeat
    {
        public readonly BossExit Motion;
        // xy = erosion direction, z = radial bias. The same front drives the fragments and the sprite.
        public readonly Vector4 Front;
        public readonly float Duration;

        public BossDefeat(BossExit motion, float x, float y, float radial, float duration)
        {
            Motion = motion;
            Front = new Vector4(x, y, radial, 1f);
            Duration = duration;
        }
    }

    public struct BossCinemaTheme
    {
        public BossDefeat Defeat;
        public Color PrimaryColor;
        public Color RimShiftColor;
        public Color HazeShiftColor;
        public string Phase2Quote;
        public string Phase3Quote;
    }

    public struct BossTelegraphInfo
    {
        public bool IsActive;
        public int SkillId;
        public string SkillName;
        public string SealGlyph;
        public Color ElementColor;
        public bool IsHealOrSupport;
    }

    /// <summary>
    /// Pure data-driven catalog for Issue #51 Epic Boss Cinema:
    /// - Theme palettes & authentic lore-faithful 50% / 25% phase quotes for all 17 StoryBoss & EpicBoss encounters
    /// - Read-only AI telegraph classifier (maps BattleEngine.PeekEnemyNextSkillId -> crisp 1-char elemental seal)
    /// - Primary Boss resolution & phase threshold helpers (zero mutation of battle rules/math)
    /// </summary>
    public static class HD2DBossCinemaCatalog
    {
        private static readonly Dictionary<int, BossCinemaTheme> ThemesByActorId = new Dictionary<int, BossCinemaTheme>
        {
            // Chapter 0 / 1 Bosses
            [13] = new BossCinemaTheme // 迷雾古灵 · 森林守护者
            {
                Defeat = new BossDefeat(BossExit.ForestBreath, 0.25f, 0.38f, 0f, 1.93f),
                PrimaryColor = new Color(0.42f, 0.90f, 0.66f, 1f),
                RimShiftColor = new Color(0.36f, 0.96f, 0.72f, 1f),
                HazeShiftColor = new Color(0.14f, 0.42f, 0.36f, 0.48f),
                Phase2Quote = "迷雾的怒火，开始沸腾了……",
                Phase3Quote = "外来者，承受古林最后的裁决！",
            },
            [14] = new BossCinemaTheme // 帝国猛将 · 扎鲁
            {
                Defeat = new BossDefeat(BossExit.EmberWake, -0.48f, 0.2f, 0f, 1.55f),
                PrimaryColor = new Color(0.98f, 0.46f, 0.24f, 1f),
                RimShiftColor = new Color(1.00f, 0.56f, 0.26f, 1f),
                HazeShiftColor = new Color(0.68f, 0.26f, 0.16f, 0.46f),
                Phase2Quote = "哼，不错！认真陪你们玩玩！",
                Phase3Quote = "帝国的荣耀……绝不在此倒下！",
            },
            [16] = new BossCinemaTheme // 黑森咒巫 · 暗夜女巫（第一章压轴）
            {
                Defeat = new BossDefeat(BossExit.NightMoths, 0.36f, 0.33f, 0f, WitchFarewell.Duration),
                PrimaryColor = new Color(0.76f, 0.44f, 1.00f, 1f),
                RimShiftColor = new Color(0.82f, 0.48f, 1.00f, 1f),
                HazeShiftColor = new Color(0.32f, 0.14f, 0.48f, 0.50f),
                Phase2Quote = "有点意思……尝尝黑森的诅咒吧！",
                Phase3Quote = "不可原谅……全部化作暗影灰烬！",
            },
            [25] = new BossCinemaTheme // 黑森咒巫 · 暗夜女巫（分支/强化）
            {
                Defeat = new BossDefeat(BossExit.CovenReturn, 0f, 0f, -0.75f, 1.96f),
                PrimaryColor = new Color(0.76f, 0.44f, 1.00f, 1f),
                RimShiftColor = new Color(0.82f, 0.48f, 1.00f, 1f),
                HazeShiftColor = new Color(0.32f, 0.14f, 0.48f, 0.50f),
                Phase2Quote = "咒术之力，岂是凡人所能撼动！",
                Phase3Quote = "在黑夜的吞噬中颤抖吧！",
            },
            [11] = new BossCinemaTheme // 帝都禁卫 · 卫兵队长
            {
                Defeat = new BossDefeat(BossExit.FallenGuard, 0f, -0.6f, 0f, 1.38f),
                PrimaryColor = new Color(0.95f, 0.72f, 0.34f, 1f),
                RimShiftColor = new Color(1.00f, 0.76f, 0.36f, 1f),
                HazeShiftColor = new Color(0.52f, 0.34f, 0.18f, 0.42f),
                Phase2Quote = "休想踏过禁卫的防线一步！",
                Phase3Quote = "誓死捍卫帝都之威！",
            },
            [23] = new BossCinemaTheme // 暗影魔将 · 索蒙（序章/中段）
            {
                Defeat = new BossDefeat(BossExit.ShadowRetreat, -0.66f, 0f, 0f, 1.7f),
                PrimaryColor = new Color(0.90f, 0.24f, 0.42f, 1f),
                RimShiftColor = new Color(0.98f, 0.30f, 0.52f, 1f),
                HazeShiftColor = new Color(0.38f, 0.08f, 0.22f, 0.52f),
                Phase2Quote = "这就是七彩宝石的力量么……",
                Phase3Quote = "暗影绝不会就此熄灭！",
            },
            [24] = new BossCinemaTheme // 远古裁决 · 亚辛守护神
            {
                Defeat = new BossDefeat(BossExit.TrialStars, 0f, 0f, 0.68f, 2.1f),
                PrimaryColor = new Color(1.00f, 0.84f, 0.40f, 1f),
                RimShiftColor = new Color(0.68f, 0.94f, 1.00f, 1f),
                HazeShiftColor = new Color(0.46f, 0.40f, 0.22f, 0.44f),
                Phase2Quote = "试炼升级，展现你们的觉悟！",
                Phase3Quote = "承受远古最后的裁决之光！",
            },
            // Chapter 2 - 4 Bosses
            [20] = new BossCinemaTheme // 安多鲁统帅 · 安多鲁将军
            {
                Defeat = new BossDefeat(BossExit.StandardFall, 0.36f, -0.36f, 0f, 1.7f),
                PrimaryColor = new Color(0.96f, 0.56f, 0.28f, 1f),
                RimShiftColor = new Color(1.00f, 0.64f, 0.30f, 1f),
                HazeShiftColor = new Color(0.56f, 0.28f, 0.18f, 0.44f),
                Phase2Quote = "拿出全部本事来吧！",
                Phase3Quote = "安多鲁的剑锋，永不折断！",
            },
            [21] = new BossCinemaTheme // 魔塔统领 · 巴拉姆
            {
                Defeat = new BossDefeat(BossExit.TowerRuin, 0f, 0.48f, 0.19f, 1.89f),
                PrimaryColor = new Color(0.86f, 0.38f, 0.96f, 1f),
                RimShiftColor = new Color(0.92f, 0.44f, 1.00f, 1f),
                HazeShiftColor = new Color(0.36f, 0.14f, 0.46f, 0.48f),
                Phase2Quote = "魔塔的禁术，才刚刚开始！",
                Phase3Quote = "随这座高塔一同化为尘埃吧！",
            },
            [22] = new BossCinemaTheme // 幻塔魔导师 · 迪奥斯
            {
                Defeat = new BossDefeat(BossExit.PrismSplit, 0f, 0f, 0.78f, 1.78f),
                PrimaryColor = new Color(0.44f, 0.80f, 1.00f, 1f),
                RimShiftColor = new Color(0.54f, 0.88f, 1.00f, 1f),
                HazeShiftColor = new Color(0.16f, 0.28f, 0.52f, 0.48f),
                Phase2Quote = "元素听吾号令，化作风暴！",
                Phase3Quote = "见识真正的究极奥术吧！",
            },
            [27] = new BossCinemaTheme // 暗黑四天王 · 黑暗骑士
            {
                Defeat = new BossDefeat(BossExit.BrokenOath, 0.31f, 0.39f, 0f, 1.65f),
                PrimaryColor = new Color(0.82f, 0.34f, 0.96f, 1f),
                RimShiftColor = new Color(0.88f, 0.42f, 1.00f, 1f),
                HazeShiftColor = new Color(0.28f, 0.10f, 0.38f, 0.50f),
                Phase2Quote = "漆黑之刃，斩断一切希望！",
                Phase3Quote = "以暗黑骑士之名，绝不退让！",
            },
            [28] = new BossCinemaTheme // 暗黑四天王 · 黑暗将军
            {
                Defeat = new BossDefeat(BossExit.WarPyre, 0f, 0.65f, 0f, 1.88f),
                PrimaryColor = new Color(0.98f, 0.36f, 0.28f, 1f),
                RimShiftColor = new Color(1.00f, 0.46f, 0.32f, 1f),
                HazeShiftColor = new Color(0.46f, 0.12f, 0.14f, 0.50f),
                Phase2Quote = "战场的烈火，烧得更旺些吧！",
                Phase3Quote = "迎接毁灭的轰鸣吧！",
            },
            [29] = new BossCinemaTheme // 暗黑四天王 · 黑暗祭司
            {
                Defeat = new BossDefeat(BossExit.PrayerBreak, -0.25f, -0.42f, 0f, 1.74f),
                PrimaryColor = new Color(0.66f, 0.40f, 1.00f, 1f),
                RimShiftColor = new Color(0.74f, 0.48f, 1.00f, 1f),
                HazeShiftColor = new Color(0.24f, 0.12f, 0.42f, 0.50f),
                Phase2Quote = "深渊的祷言，已然降临……",
                Phase3Quote = "让雷霆与暗夜吞没汝等！",
            },
            [30] = new BossCinemaTheme // 暗黑四天王 · 黑暗精灵王
            {
                Defeat = new BossDefeat(BossExit.ForsakenGale, -0.32f, 0.42f, 0f, 2.05f),
                PrimaryColor = new Color(0.46f, 0.92f, 0.80f, 1f),
                RimShiftColor = new Color(0.56f, 0.98f, 0.88f, 1f),
                HazeShiftColor = new Color(0.14f, 0.36f, 0.38f, 0.48f),
                Phase2Quote = "堕落精灵的怒意，不可轻视！",
                Phase3Quote = "终焉之暗，将笼罩苍穹！",
            },
            [8] = new BossCinemaTheme // 幻天守卫 · 暗夜祭司
            {
                Defeat = new BossDefeat(BossExit.NightVeil, 0f, -0.56f, 0f, 1.64f),
                PrimaryColor = new Color(0.72f, 0.44f, 0.98f, 1f),
                RimShiftColor = new Color(0.78f, 0.50f, 1.00f, 1f),
                HazeShiftColor = new Color(0.26f, 0.12f, 0.42f, 0.48f),
                Phase2Quote = "幻天之境，岂容尔等亵渎！",
                Phase3Quote = "化作暗夜的祭品吧！",
            },
            [64] = new BossCinemaTheme // 幽窟秘术师 · 暗夜法师
            {
                Defeat = new BossDefeat(BossExit.CavernEcho, 0f, 0f, -0.66f, 1.76f),
                PrimaryColor = new Color(0.62f, 0.48f, 0.98f, 1f),
                RimShiftColor = new Color(0.72f, 0.56f, 1.00f, 1f),
                HazeShiftColor = new Color(0.22f, 0.16f, 0.40f, 0.46f),
                Phase2Quote = "秘术之力，才刚苏醒！",
                Phase3Quote = "绝不会让你们离开幽窟！",
            },
            [10] = new BossCinemaTheme // 灭世魔神 · 黑暗魔神索蒙（最终决战）
            {
                Defeat = new BossDefeat(BossExit.Eclipse, 0f, 0f, -0.8f, 2.25f),
                PrimaryColor = new Color(0.96f, 0.22f, 0.38f, 1f),
                RimShiftColor = new Color(1.00f, 0.28f, 0.54f, 1f),
                HazeShiftColor = new Color(0.40f, 0.06f, 0.18f, 0.56f),
                Phase2Quote = "区区凡人……竟敢伤我魔躯！",
                Phase3Quote = "归于虚无吧——灭世终焉！",
            },
        };

        public static BossCinemaTheme ResolveTheme(int actorId, bool isEpicBoss)
        {
            if (ThemesByActorId.TryGetValue(actorId, out var theme))
                return theme;

            return isEpicBoss
                ? new BossCinemaTheme
                {
                    PrimaryColor = new Color(0.94f, 0.34f, 0.46f, 1f),
                    RimShiftColor = new Color(0.98f, 0.42f, 0.56f, 1f),
                    HazeShiftColor = new Color(0.36f, 0.10f, 0.24f, 0.48f),
                    Phase2Quote = "很好……让我拿出真正的实力吧！",
                    Phase3Quote = "承受最后的全力一击！",
                }
                : new BossCinemaTheme
                {
                    PrimaryColor = new Color(0.96f, 0.72f, 0.32f, 1f),
                    RimShiftColor = new Color(1.00f, 0.78f, 0.38f, 1f),
                    HazeShiftColor = new Color(0.42f, 0.26f, 0.16f, 0.42f),
                    Phase2Quote = "休想轻易取胜！",
                    Phase3Quote = "这绝不是结束！",
                };
        }

        // Actor 25 shares the witch's artwork, but belongs to a different encounter.
        // A theme in the catalog alone does not opt a boss into the staged battle.
        public static bool IsEnabledFor(int actorId) => actorId == 16;

        public static bool IsCinemaBoss(Combatant c)
        {
            if (c == null || c.IsPlayer || !IsEnabledFor(c.ActorId)) return false;
            return c.IsBoss
                || string.Equals(c.BossTier, "EpicBoss", StringComparison.OrdinalIgnoreCase)
                || string.Equals(c.BossTier, "StoryBoss", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsEpicTier(Combatant c)
        {
            if (c == null) return false;
            return string.Equals(c.BossTier, "EpicBoss", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Resolves the highest-priority living Boss in the current BattleSession (EpicBoss > StoryBoss > IsBoss).
        /// Returns -1 for standard wild encounters.
        /// </summary>
        public static int ResolvePrimaryBossIndex(BattleSession session)
        {
            if (session == null || session.Enemies == null) return -1;
            int bestIdx = -1;
            int bestScore = -1;
            for (int i = 0; i < session.Enemies.Count; i++)
            {
                var e = session.Enemies[i];
                if (!e.IsActive || !IsCinemaBoss(e)) continue;
                int tierScore = IsEpicTier(e) ? 200000 : 100000;
                int score = tierScore + e.MaxHp;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        /// <summary>
        /// Returns true if the battle started with at least one Cinema Boss (even if currently defeated).
        /// </summary>
        public static bool HasAnyCinemaBoss(BattleSession session)
        {
            if (session == null || session.Enemies == null) return false;
            for (int i = 0; i < session.Enemies.Count; i++)
            {
                if (IsCinemaBoss(session.Enemies[i])) return true;
            }
            return false;
        }

        /// <summary>
        /// Counts living Cinema Bosses (used to trigger the 0.18x Epic Slow-Mo Finisher on the final Boss kill).
        /// </summary>
        public static int CountAliveCinemaBosses(BattleSession session, int excludeEnemyIndex = -1)
        {
            if (session == null || session.Enemies == null) return 0;
            int count = 0;
            for (int i = 0; i < session.Enemies.Count; i++)
            {
                if (i == excludeEnemyIndex) continue;
                var e = session.Enemies[i];
                if (e.IsActive && IsCinemaBoss(e)) count++;
            }
            return count;
        }

        // Encounter 16 follows one fixed action cycle, including after self-heals.
        public static bool ShowsHealthPhases(int actorId) => actorId != 16;

        /// <summary>
        /// Maps remaining HP ratio to Boss phase:
        /// 1 = >50% HP, 2 = <=50% && >25% HP, 3 = <=25% && >0 HP, 0 = defeated.
        /// </summary>
        public static int ComputePhaseFromHp(int hp, int maxHp)
        {
            if (hp <= 0 || maxHp <= 0) return 0;
            float ratio = (float)hp / maxHp;
            if (ratio <= 0.25f) return 3;
            if (ratio <= 0.50f) return 2;
            return 1;
        }

        /// <summary>
        /// Splits curated BossTitle ("黑森咒巫 · 暗夜女巫") cleanly into epithet ("黑森咒巫") + display name ("暗夜女巫").
        /// </summary>
        public static void SplitBossTitle(string rawTitle, string fallbackName, out string epithet, out string displayName)
        {
            string fallback = string.IsNullOrWhiteSpace(fallbackName) ? "强敌" : fallbackName.Trim();
            if (string.IsNullOrWhiteSpace(rawTitle))
            {
                epithet = "";
                displayName = fallback;
                return;
            }

            string clean = rawTitle.Trim();
            int dot = clean.IndexOf('·');
            if (dot < 0) dot = clean.IndexOf('・');
            if (dot > 0 && dot < clean.Length - 1)
            {
                epithet = clean.Substring(0, dot).Trim();
                displayName = clean.Substring(dot + 1).Trim();
                if (string.IsNullOrEmpty(displayName)) displayName = fallback;
            }
            else
            {
                epithet = "";
                displayName = clean;
            }
        }

        /// <summary>
        /// Classifies a read-only upcoming Boss skillId (from BattleEngine.PeekEnemyNextSkillId) into
        /// an icon-first elemental seal glyph + color (zero text bloat!).
        /// </summary>
        public static BossTelegraphInfo ClassifyTelegraph(int skillId, ItemDef skill)
        {
            if (skillId <= 0)
            {
                return new BossTelegraphInfo { IsActive = false, SkillId = 0 };
            }

            string name = skill != null ? (skill.Name ?? "") : "";
            switch (skillId)
            {
                // Dark / Shadow / Curse
                case 160:
                case 161:
                case 163:
                case 164:
                case 175:
                    return new BossTelegraphInfo
                    {
                        IsActive = true,
                        SkillId = skillId,
                        SkillName = name,
                        SealGlyph = "暗",
                        ElementColor = new Color(0.80f, 0.46f, 1.00f, 1f),
                        IsHealOrSupport = false,
                    };
                // Fire / Inferno / Mega Explosion
                case 169:
                case 171:
                    return new BossTelegraphInfo
                    {
                        IsActive = true,
                        SkillId = skillId,
                        SkillName = name,
                        SealGlyph = "炎",
                        ElementColor = new Color(1.00f, 0.44f, 0.24f, 1f),
                        IsHealOrSupport = false,
                    };
                // Thunder / Storm Slash
                case 168:
                case 170:
                case 174:
                case 176:
                    return new BossTelegraphInfo
                    {
                        IsActive = true,
                        SkillId = skillId,
                        SkillName = name,
                        SealGlyph = "雷",
                        ElementColor = new Color(0.42f, 0.88f, 1.00f, 1f),
                        IsHealOrSupport = false,
                    };
                // Celestial / Earth Judgement
                case 177:
                case 200:
                    return new BossTelegraphInfo
                    {
                        IsActive = true,
                        SkillId = skillId,
                        SkillName = name,
                        SealGlyph = "裁",
                        ElementColor = new Color(1.00f, 0.84f, 0.36f, 1f),
                        IsHealOrSupport = false,
                    };
                // Restore / Self Heal
                case 162:
                case 165:
                case 167:
                case 172:
                case 60:
                    return new BossTelegraphInfo
                    {
                        IsActive = true,
                        SkillId = skillId,
                        SkillName = name,
                        SealGlyph = "愈",
                        ElementColor = new Color(0.38f, 0.94f, 0.64f, 1f),
                        IsHealOrSupport = true,
                    };
                // Heavy Martial / Cleave
                case 166:
                case 173:
                    return new BossTelegraphInfo
                    {
                        IsActive = true,
                        SkillId = skillId,
                        SkillName = name,
                        SealGlyph = "斩",
                        ElementColor = new Color(1.00f, 0.64f, 0.28f, 1f),
                        IsHealOrSupport = false,
                    };
                default:
                    // Fallback inspection via skill effectKind / name
                    string ek = skill != null ? (skill.EffectKind ?? "") : "";
                    bool isHeal = ek.IndexOf("Heal", StringComparison.OrdinalIgnoreCase) >= 0
                        || ek.IndexOf("Revive", StringComparison.OrdinalIgnoreCase) >= 0
                        || name.Contains("疗") || name.Contains("愈") || name.Contains("复");
                    if (isHeal)
                    {
                        return new BossTelegraphInfo
                        {
                            IsActive = true,
                            SkillId = skillId,
                            SkillName = name,
                            SealGlyph = "愈",
                            ElementColor = new Color(0.38f, 0.94f, 0.64f, 1f),
                            IsHealOrSupport = true,
                        };
                    }
                    return new BossTelegraphInfo
                    {
                        IsActive = true,
                        SkillId = skillId,
                        SkillName = name,
                        SealGlyph = "破",
                        ElementColor = new Color(1.00f, 0.56f, 0.32f, 1f),
                        IsHealOrSupport = false,
                    };
            }
        }
    }
}
