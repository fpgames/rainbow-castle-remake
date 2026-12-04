using RainbowEngine.Core.Database;

namespace RainbowEngine.Core.State
{
    public readonly struct QuestGuideInfo
    {
        public readonly string ChapterTitle;
        public readonly string Objective;
        public readonly string Hint;

        public QuestGuideInfo(string chapterTitle, string objective, string hint)
        {
            ChapterTitle = chapterTitle;
            Objective = objective;
            Hint = hint;
        }
    }

    /// <summary>
    /// Live spoiler-free JRPG quest guide resolver for Prologue & Chapter 1~4,
    /// reading authentic GameState party, inventory items, and event flags.
    /// Used by both the Pause Menu UI and the JEV AI Playtester!
    /// </summary>
    public static class QuestGuideResolver
    {
        public static QuestGuideInfo Resolve(GameState state, ContentDatabase db = null)
        {
            if (state == null)
                return new QuestGuideInfo("序章 · 彩虹城堡", "踏上寻找七彩宝石的旅程", "在彩虹城堡中探索并与国王对话。");

            bool hasAda = state.Party.Exists(m => m.ActorId == 5);
            bool hasLisa = state.Party.Exists(m => m.ActorId == 2);
            bool hasReiman = state.Party.Exists(m => m.ActorId == 3);
            bool hasAya = state.Party.Exists(m => m.ActorId == 4);

            bool hasYellowGem = state.GetItemCount(5) > 0;
            bool hasGreenGem = state.GetItemCount(8) > 0;

            if (state.CurrentSceneId >= 100 && state.CurrentSceneId <= 104)
                return new QuestGuideInfo("开场序幕 · 七彩宝石飞散", "观看开场剧情，见证彩虹城堡的异变", "按空格或点击屏幕继续剧情。");

            if (hasAda && state.CurrentSceneId == 1001)
                return new QuestGuideInfo("序章 · 萨班帝都", "护卫军首领阿达孤身深入萨班帝都", "向帝都深处前进，调查七彩宝石失踪的真相。");

            if (!hasLisa)
            {
                if (!state.GetFlag(15))
                    return new QuestGuideInfo("序章 · 彩虹城堡启程", "前往彩虹城堡王宫晋见国王", "走出阿凯的家，沿家门口向南走出庭院触发晋见国王领命剧情，随后寻找丽莎同行。");
                return new QuestGuideInfo("序章 · 彩虹城堡启程", "邀请青梅竹马的魔法师丽莎同行", "在彩虹城堡王城广场东侧寻找丽莎并对话，随后经城堡北侧前往东亚大陆传送阵。");
            }

            // Chapter 1: East Asia Continent
            if (!hasYellowGem && !hasReiman)
            {
                bool hasTorch = HasNamedItem(state, db, "引路火把");
                bool hasTreeOil = HasNamedItem(state, db, "百灵树油");
                bool hasLetter = HasNamedItem(state, db, "书信");

                if (hasLetter || state.GetFlag(25))
                    return new QuestGuideInfo("第一章 · 内乱的东亚大陆", "凭国王书信前往金雷克村招募战士雷曼", "离开太和古城，前往东亚中部大陆东侧的金雷克村寻找雷曼。");
                if (hasTorch || state.GetFlag(22))
                    return new QuestGuideInfo("第一章 · 内乱的东亚大陆", "穿越亚古山洞，前往太和古城晋见国王", "亚古山洞通道已开启，穿过北部大陆东南角亚古山洞进入中部大陆，拜访太和古城晋见国王。");
                if (hasTreeOil)
                    return new QuestGuideInfo("第一章 · 内乱的东亚大陆", "将百灵树油带回亚古太村交给切亚", "回到亚古太村把百灵树油交给猎人切亚，制作通行亚古山洞的引路火把。");
                if (state.GetFlag(17))
                    return new QuestGuideInfo("第一章 · 内乱的东亚大陆", "离开亚古太村，前往东北方迷雾森林取得百灵树油", "已从猎人切亚处得知引路火把需要百灵树油，离开亚古太村返回东亚北部大地图，进入东北方迷雾森林击败森林守护者。");

                return new QuestGuideInfo("第一章 · 内乱的东亚大陆", "拜访亚古太村猎人切亚，深入迷雾森林取得百灵树油", "经传送阵抵达东亚北部大陆，先访亚古太村（猎人切亚所在地）对话打听通道，再前往东北方迷雾森林击败森林守护者。");
            }

            if (!hasYellowGem && hasReiman)
            {
                bool hasSeal = HasNamedItem(state, db, "国王印章");
                if (hasSeal || state.GetFlag(30))
                    return new QuestGuideInfo("第一章 · 内乱的东亚大陆", "将国王印章归还太和古城国王", "返回太和古城王宫交还印章，领取第一颗七彩宝石——黄宝石。");
                return new QuestGuideInfo("第一章 · 内乱的东亚大陆", "携雷曼攻上强盗高塔，击败强盗头目扎鲁", "在东亚中部大陆整备装备后，闯入强盗高塔顶层击败扎鲁夺回国王印章。");
            }

            if (!hasGreenGem)
            {
                if (state.GetFlag(37))
                    return new QuestGuideInfo("第一章 · 内乱的东亚大陆", "返回布兰卡村领取绿宝石", "已击败女巫救回孩童！回到布兰卡村先找村长领赏，再与村中的「小孩」对话获得绿宝石。");
                if (!hasAya)
                {
                    bool hasBadge = HasNamedItem(state, db, "精灵徽章");
                    if (hasBadge || state.GetFlag(32))
                        return new QuestGuideInfo("第一章 · 内乱的东亚大陆", "携精灵徽章前往精灵村，招募精灵弓手艾亚", "向东亚南部大陆的精灵村进发，拜见精灵族长取得封魔瓶并迎艾亚入队。");
                    return new QuestGuideInfo("第一章 · 内乱的东亚大陆", "南下东亚南部大陆，拜访布兰卡村", "穿过解封的南部通道前往布兰卡村，与村长对话打听失踪孩童与绿宝石线索。");
                }
                return new QuestGuideInfo("第一章 · 内乱的东亚大陆", "携封魔瓶深入女巫森林击败女巫，救回孩童", "四人主力集齐！闯入女巫森林深处击败女巫，随后回布兰卡村领取绿宝石。");
            }

            if (state.CurrentSceneId <= 1025)
                return new QuestGuideInfo("第一章 · 凯旋彩虹城堡", "带回黄宝石与绿宝石，返回彩虹城堡神坛归位", "经东亚传送阵返回彩虹城堡王宫，归位两颗宝石并开启西北大陆传送阵。");

            return new QuestGuideInfo("冒险征途 · 七彩宝石篇", "继续探索亚辛大陆，收集剩余的七彩宝石", "在彩虹城堡神坛查看已归位的宝石，前往下一座传送阵继续冒险。");
        }

        private static bool HasNamedItem(GameState state, ContentDatabase db, string nameSubstr)
        {
            if (state?.Inventory == null || db == null) return false;
            foreach (var kv in state.Inventory)
            {
                if (kv.Value <= 0) continue;
                var item = db.GetItem(kv.Key);
                if (item != null && !string.IsNullOrEmpty(item.Name) && item.Name.Contains(nameSubstr))
                    return true;
            }
            return false;
        }
    }
}
