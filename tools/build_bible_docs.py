#!/usr/bin/env python3
"""
Generate data-accurate Markdown documents:
- docs/02_data_tables.md (100% of properties, items, skills, shops, growth curves)
- docs/04_maps_and_assets.md (100% of 82 scenes, 59 maps, 101 images, 16 MIDIs + HD-2D asset plan)
"""
import json
import os
from collections import defaultdict

os.makedirs("docs", exist_ok=True)

props = json.load(open("extracted/data/properties.json", encoding="utf-8"))
items = json.load(open("extracted/data/items.json", encoding="utf-8"))
events = json.load(open("extracted/story/events.json", encoding="utf-8"))
scenes = json.load(open("extracted/story/scenes.json", encoding="utf-8"))
maps = json.load(open("extracted/maps/maps_summary.json", encoding="utf-8"))
inv = json.load(open("extracted/assets/inventory.json", encoding="utf-8"))

prop_by_id = {x["id"]: x for x in props}
item_by_id = {x["id"]: x for x in items}
map_by_id = {x["mapdata_id"]: x for x in maps}

# Known scene names derived from script dialogue, black screens, and walkthrough
SCENE_NAMES = {
    100: "开场动画1：天空彩虹城堡",
    101: "开场动画2：和平的亚辛大陆",
    102: "开场动画3：七彩宝石飞散",
    103: "开场动画4：大陆陷入混乱",
    104: "开场动画5：彩虹城堡王宫（阿达领命）",
    1001: "序章·萨班帝都（阿达远征与索蒙初遇）",
    1002: "彩虹城堡·阿凯的家",
    1003: "彩虹城堡·主城与王宫（核心枢纽）",
    1004: "彩虹城堡·学者屋/图书馆",
    1005: "彩虹城堡·东亚大陆传送阵",
    1006: "第一章·东亚大陆（北部大地图）",
    1007: "第一章·初始村庄（猎人切亚村）",
    1008: "第一章·迷雾森林入口（1层）",
    1009: "第一章·迷雾森林深处（森林守护者/百灵树油）",
    1010: "第一章·亚古山洞（通道）",
    1011: "第一章·东亚大陆（中部大地图）",
    1012: "第一章·太和古城（国王/黄宝石）",
    1013: "第一章·金雷克村（战士雷曼/藏宝图一）",
    1014: "第一章·强盗高塔1层",
    1015: "第一章·强盗高塔2层",
    1016: "第一章·强盗高塔顶层（扎鲁/国王印章）",
    1017: "第一章·东亚大陆（南部大地图/远古神殿）",
    1018: "第一章·荒野旅店小屋",
    1019: "第一章·布兰卡村（村长/绿宝石/花种）",
    1020: "第一章·精灵村（精灵族长/艾亚/封魔瓶/精灵树之叶）",
    1021: "第一章·女巫森林1层",
    1022: "第一章·女巫森林2层",
    1023: "第一章·女巫森林深处（女巫Boss）",
    1024: "第一章·藏宝山洞1层（需宝藏地图一）",
    1025: "第一章·藏宝山洞2层（宝藏室）",
    1026: "彩虹城堡·西北大陆传送阵",
    1027: "第二章·西北大陆（大地图）",
    1028: "第二章·边境前哨镇（安多鲁军占领区）",
    1029: "第二章·索比伊王城（国王/红宝石）",
    1030: "第二章·北方村庄（疯狂的馒头/宝藏地图二）",
    1031: "第二章·安多鲁王城（国王/心灵镜子/和平宣言）",
    1032: "第二章·安多鲁城暗道",
    1033: "第二章·魔塔1层（通往巴拉姆）",
    1034: "第二章·魔塔2层",
    1035: "第二章·魔塔顶层（巴拉姆Boss/心灵镜子/紫宝石）",
    1036: "第二章·西北藏宝洞1层（需宝藏地图二）",
    1037: "第二章·西北藏宝洞2层（宝藏室）",
    1038: "第二章·地下旅店（通往魔塔中转）",
    1039: "彩虹城堡·西南大陆传送阵",
    1040: "第三章·西南大陆（大地图/远古神殿）",
    1041: "第三章·萨班帝都（封印空城状态）",
    1042: "第三章·萨班城秘屋（封印状态）",
    1043: "第三章·北方村庄（封印空村状态）",
    1044: "第三章·贤者小庙（贤者/魔法钥匙/祝福光环）",
    1045: "第三章·魔幻之塔1层",
    1046: "第三章·魔幻之塔2层",
    1047: "第三章·魔幻之塔3层",
    1048: "第三章·魔幻之塔顶层（迪奥斯Boss）",
    1049: "第三章·神秘山洞1层（城西北）",
    1050: "第三章·神秘山洞2层",
    1051: "第三章·神秘山洞3层",
    1052: "第三章·神秘山洞深处（橙宝石/银铁矿石）",
    1053: "第三章·西南藏宝洞1层（需宝藏地图三）",
    1054: "第三章·西南藏宝洞2层（海王剑等宝藏）",
    1055: "第三章·萨班帝都（解放后状态）",
    1056: "第三章·萨班城秘屋（解放后/猫诅咒/宝藏地图三）",
    1057: "第三章·北方村庄（解放后/铁匠斧头/修桥/靛宝石）",
    1058: "彩虹城堡·中心大陆传送阵",
    1059: "第四章·中心大陆（大地图）",
    1060: "第四章·黑暗祭坛1（黑暗骑士/黄宝石）",
    1061: "第四章·黑暗祭坛2（黑暗将军/红宝石）",
    1062: "第四章·黑暗祭坛3（黑暗祭司/紫宝石）",
    1063: "第四章·黑暗祭坛4（黑暗精灵王/绿宝石）",
    1064: "第四章·中心大陆免费旅店与贤者屋",
    1065: "第四章·幻天塔1层",
    1066: "第四章·幻天塔迷宫-节点1",
    1067: "第四章·幻天塔迷宫-节点2",
    1068: "第四章·幻天塔迷宫-节点3",
    1069: "第四章·幻天塔迷宫-节点4（四神头盔宝箱）",
    1070: "第四章·幻天塔迷宫-节点5（四神盾牌宝箱）",
    1071: "第四章·幻天塔迷宫-节点6（四神铠甲宝箱）",
    1072: "第四章·幻天塔迷宫-守卫层（四神武器宝箱/岔路）",
    1073: "第四章·幻天塔顶·中央大殿（最终Boss索蒙/蓝宝石）",
    1074: "第四章·幻天塔迷宫-隐藏支路1",
    1075: "第四章·幻天塔隐藏房间（策划者/终极神装彩蛋）",
    1076: "第四章·幻天塔迷宫-隐藏支路2",
    1077: "终章·结局动画与制作人员名单",
}


def exp_needed(lv: int) -> int:
    # Exact replica of ac.c(int lv)
    n3 = 10
    n4 = 0
    for _ in range(1, lv + 1):
        n4 = n3
        n3 = (n3 + 20) * 13 // 10
    return n3 - n4


def simulate_hero(pid: int):
    p = prop_by_id[pid]
    lv = p["level"]
    cls = p["class_id"]
    hp = p["max_hp"]
    mp = p["max_mp"]
    atk = p["atk"]
    df = p["def"]
    spd = p["spd"]
    snaps = {lv: (hp, mp, atk, df, spd)}
    while lv < 28:
        lv += 1
        if cls == 1:  # 剑士
            hp = (hp + 3) * 11 // 10
            mp = hp * 3 // 10 + 2
            atk = (atk + 3) * 104 // 100
            df = atk * 6 // 10 + 3
            spd = atk * 55 // 100 + 1
        elif cls == 2:  # 魔法师
            hp = (hp + 3) * 108 // 100
            mp = hp * 110 // 100 + 2
            atk = (atk + 2) * 104 // 100
            df = atk * 65 // 100 + 3
            spd = atk * 90 // 100 + 1
        elif cls == 3:  # 战士
            hp = (hp + 3) * 11 // 10
            atk = (atk + 3) * 104 // 100
            df = atk * 6 // 10 + 3
            spd = atk * 40 // 100 + 1
        elif cls == 4:  # 弓箭手
            hp = (hp + 3) * 11 // 10
            mp = hp * 5 // 10 + 2
            atk = (atk + 3) * 104 // 100
            df = atk * 6 // 10 + 3
            spd = atk * 55 // 100 + 1
        snaps[lv] = (hp, mp, atk, df, spd)
    return snaps


def build_doc2():
    out = []
    out.append("# 《彩虹城堡1·七彩宝石篇》全量数值表与配表圣经\n")
    out.append("> 数据源：直接从原版 `property.bin`（71 条）、`item.bin`（175 条）、`t.java`、`j.java`、`scene/*.sce` 无损提取。完整机读文件见 `extracted/data/properties.json`、`properties.csv`、`items.json`、`items.csv`。\n")

    # 1. Playable Heroes
    out.append("## 1. 可操作角色与职业成长\n")
    out.append("### 1.1 角色初始属性（`property.bin` ID 1–6）\n")
    out.append("| ID | 角色 | 职业 (`class_id`) | 初始等级 | 初始 HP | 初始 MP | 攻击 | 防御 | 速度 | 战斗图 | 初始技能 | 备注 |")
    out.append("|---:|---|---|---:|---:|---:|---:|---:|---:|---|---|---|")
    notes = {
        1: "第一主角，序章结束后入队",
        2: "青梅竹马，第一章开局入队",
        3: "太和古城战士，无 MP/无魔法",
        4: "精灵族弓箭手，奶妈+复活核心",
        5: "阿凯哥哥，序章独占可操作角色",
        6: "开场动画占位角色（Event 0 临时加入后被 dplayer 删除）",
    }
    for pid in range(1, 7):
        p = prop_by_id[pid]
        sk = ", ".join(f"{item_by_id[s]['name']}({s})" for s in p["skills_or_ai"] if s in item_by_id) or "无"
        out.append(f"| {pid} | {p['name']} | {p['class_name']} ({p['class_id']}) | {p['level']} | {p['max_hp']} | {p['max_mp']} | {p['atk']} | {p['def']} | {p['spd']} | `fighter/{p['fighter_img_id']}.png` | {sk} | {notes[pid]} |")

    out.append("\n### 1.2 4 名主力角色成长快照（按 `j.java` 精确整数公式模拟至满级 Lv28）\n")
    out.append("| 角色 | Lv | 升下级需 EXP | 基础 HP | 基础 MP | 基础攻 | 基础防 | 基础速 |")
    out.append("|---|---:|---:|---:|---:|---:|---:|---:|")
    for pid in (1, 2, 3, 4):
        snaps = simulate_hero(pid)
        nm = prop_by_id[pid]["name"]
        milestones = sorted(set([prop_by_id[pid]["level"], 5, 10, 15, 20, 25, 28]))
        for lv in milestones:
            if lv in snaps:
                hp, mp, atk, df, spd = snaps[lv]
                need = exp_needed(lv) if lv < 28 else 0
                out.append(f"| {nm} | {lv} | {need} | {hp} | {mp} | {atk} | {df} | {spd} |")

    out.append("\n### 1.3 升级技能习得表（`t.java` `t.d` 硬编码）\n")
    learn_table = {
        "剑士（阿凯）": [(7, 57), (8, 64), (9, 50), (16, 58), (17, 65), (18, 51), (24, 59), (25, 66), (26, 52)],
        "魔法师（丽莎）": [(3, 40), (4, 53), (6, 44), (8, 47), (12, 41), (13, 54), (15, 45), (16, 48), (21, 55), (22, 42), (23, 46), (24, 49), (27, 43), (28, 56)],
        "战士（雷曼）": [],
        "弓箭手（艾亚）": [(8, 61), (9, 67), (15, 62), (18, 68), (22, 72), (24, 63), (25, 69)],
    }
    out.append("| 职业 | 习得等级 | 技能 ID | 技能名 | MP 消耗 | 威力/效果 | 说明 |")
    out.append("|---|---:|---:|---|---:|---|---|")
    for cls_nm, pairs in learn_table.items():
        if not pairs:
            out.append(f"| {cls_nm} | — | — | 无魔法技能 | — | — | 纯物理职业 |")
        for lv, sid in pairs:
            it = item_by_id[sid]
            mp_c = it.get("mp_cost", 0)
            pw = it.get("power", 0)
            eff_str = f"威力 {pw}" if pw != 0 else f"Buff {it['status_effects_raw']}"
            out.append(f"| {cls_nm} | Lv {lv} | {sid} | {it['name']} | {mp_c} | {eff_str} | {it['desc']} |")

    # 2. All Monsters
    out.append("\n## 2. 全部怪物与 Boss 数值表（`property.bin` ID 8–71，共 64 个有效敌人）\n")
    out.append("> 注：ID 7 为原版空占位槽位；`AI 循环` 按列表顺序每回合轮流执行，MP 不足时回退普攻。\n")
    out.append("| ID | 名称 | 战斗图 | HP | MP | 攻 | 防 | 速 | EXP | 银币 | AI 行动循环 | 掉落 |")
    out.append("|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---|---|")
    for p in props:
        if p["id"] <= 6 or not p["name"]:
            continue
        ai = " → ".join(item_by_id[s]["name"] if s in item_by_id else ("普攻" if s == 0 else str(s)) for s in p["skills_or_ai"])
        dr = ", ".join(f"{item_by_id[d['item_id']]['name']}({d['chance_pct']}%)" if d['item_id'] in item_by_id else str(d) for d in p["drops"]) or "—"
        out.append(f"| {p['id']} | {p['name']} | `fighter/{p['fighter_img_id']}.png` | {p['max_hp']} | {p['max_mp']} | {p['atk']} | {p['def']} | {p['spd']} | {p['exp_or_reward']} | {p['gold_reward']} | {ai} | {dr} |")

    # 3. Items by category
    out.append("\n## 3. 全量物品、装备与技能表（`item.bin`，共 175 条）\n")

    out.append("### 3.1 消耗品（Type 0–2，共 10 种）\n")
    out.append("| ID | 名称 | 类型 | 买价 | 卖价(70%) | HP 恢复 | MP 恢复 | 说明 |")
    out.append("|---:|---|---|---:|---:|---:|---:|---|")
    for it in items:
        if 0 <= it["type"] <= 5:
            out.append(f"| {it['id']} | {it['name']} | {it['type_name']} | {it['price']} | {it['sell_price']} | {it.get('hp_delta', 0)} | {it.get('mp_delta', 0)} | {it['desc']} |")

    class_req_map = {0: "全职业", 1: "剑士(阿凯)", 2: "法师(丽莎)", 3: "战士(雷曼)", 4: "弓箭手(艾亚)"}
    out.append("\n### 3.2 装备（Type 10–14，共 82 件）\n")
    out.append("| ID | 名称 | 部位 | 限用职业 | 买价 | 卖价 | 属性加成 | 说明 |")
    out.append("|---:|---|---|---|---:|---:|---|---|")
    for it in items:
        if 10 <= it["type"] <= 14:
            mods = []
            for m in it.get("equip_mods", []):
                suffix = "%" if m["slot_mode"] == 2 else ""
                sign = "+" if m["value"] >= 0 else ""
                mods.append(f"{m['stat_name']} {sign}{m['value']}{suffix}")
            out.append(f"| {it['id']} | {it['name']} | {it['type_name'].replace('装备-','')} | {class_req_map.get(it.get('class_req',0), str(it.get('class_req')))} | {it['price']} | {it['sell_price']} | {', '.join(mods) or '无'} | {it['desc']} |")

    out.append("\n### 3.3 魔法与怪物技能（Type 20–25，共 49 种）\n")
    out.append("> 威力为正数代表治疗量，为负数代表攻击基础威力（实际魔伤 = `|power| - 目标DEF/10`，最低 1）；Buff 槽位 `41`=攻击加成、`42`=防御加成，持续回合 `-2` 表示持续 2 回合。\n")
    out.append("| ID | 名称 | 目标类型 | 特效图 | MP 消耗 | 威力 | 状态/Buff | 说明 |")
    out.append("|---:|---|---|---|---:|---:|---|---|")
    for it in items:
        if 20 <= it["type"] <= 25:
            ef = f"`effect/{it.get('effect_id',0)}.png`" if it.get("effect_id") else "—"
            st = str(it["status_effects_raw"]) if it["status_effects_raw"] else "—"
            out.append(f"| {it['id']} | {it['name']} | {it['type_name'].replace('魔法-','')} | {ef} | {it.get('mp_cost',0)} | {it.get('power',0)} | {st} | {it['desc'] or '（敌方技能）'} |")

    out.append("\n### 3.4 特殊 / 剧情物品（Type 30，26 个有效 + 8 个空槽）\n")
    out.append("| ID | 名称 | 说明 |")
    out.append("|---:|---|---|")
    for it in items:
        if it["type"] == 30 and it["name"]:
            out.append(f"| {it['id']} | {it['name']} | {it['desc']} |")

    # 4. Shops & Inns
    out.append("\n## 4. 全游戏商店货架与旅店价格表\n")
    out.append("### 4.1 商店货架清单\n")
    out.append("| 场景 | 地点 | 店主 NPC | 售卖商品（名称与单价） |")
    out.append("|---:|---|---|---|")
    for sc in scenes:
        sid = sc["scene_id"]
        sname = SCENE_NAMES.get(sid, f"Scene {sid}")
        for npc in sc["npcs"]:
            for cmd in npc["interact_commands"] or []:
                if cmd and cmd[0] == "shop" and len(cmd) >= 3 and cmd[1] == "0":
                    goods = ", ".join(f"{item_by_id[int(x)]['name']}({item_by_id[int(x)]['price']}G)" for x in cmd[2:] if int(x) in item_by_id)
                    npc_label = npc["name"] or f"NPC#{npc['id']}"
                    out.append(f"| {sid} | {sname} | {npc_label} | {goods} |")

    out.append("\n### 4.2 旅店住宿价格表\n")
    out.append("| 场景 | 地点 | 费用（银币） | 备注 |")
    out.append("|---:|---|---:|---|")
    for sc in scenes:
        sid = sc["scene_id"]
        sname = SCENE_NAMES.get(sid, f"Scene {sid}")
        for npc in sc["npcs"]:
            nm = npc["name"] or ""
            if "旅店" in nm or "空柜台" in nm or "母亲" in nm:
                cost = 0
                note = ""
                for cmd in npc["interact_commands"] or []:
                    if cmd and cmd[0] == "money" and int(cmd[1]) < 0:
                        cost = abs(int(cmd[1]))
                    if cmd and cmd[0] == "say" and len(cmd) >= 3 and ("免费" in cmd[2] or "休息" in cmd[2] or "住宿" in cmd[2]):
                        note = cmd[2].replace("\\b", "").replace("\\c", "")
                if cost > 0 or "免费" in note or "休息" in note:
                    out.append(f"| {sid} | {sname} | {cost} | {nm}：{note[:36]} |")

    with open("docs/02_data_tables.md", "w", encoding="utf-8") as fp:
        fp.write("\n".join(out) + "\n")
    print(f"Wrote docs/02_data_tables.md ({len(out)} lines)")


def build_doc4():
    out = []
    out.append("# 《彩虹城堡1·七彩宝石篇》地图拓扑与资产盘点圣经（Unity HD-2D 重制清单）\n")
    out.append("> 数据源：全量解析 `mapdata/*.map`（59 张）、`scene/*.sce`（82 个）、101 张 PNG 与 16 首 MIDI。完整瓦片数组与碰撞层见 `extracted/maps/map_*.json`。\n")

    # 1. Scene & Map Topology
    out.append("## 1. 全 82 场景与 59 张地图拓扑总表\n")
    out.append("> **地图复用说明**：59 张 `mapdata/*.map` 被 82 个 `scene/*.sce` 复用（例如萨班帝都 `mapdata/1` 用于序章、第三章封印态、第三章解放态；幻天塔迷宫多层复用 `mapdata/56`；四大黑暗祭坛复用 `mapdata/54`）。重制为 HD-2D 3D 场景时，**实际只需搭建约 45–50 个独立 3D 关卡，其余通过光照/氛围/NPC 状态切换复用**。\n")
    out.append("| Scene | 地点与章节归属 | MapID | 尺寸(格) | 瓦片集 | 存档 | BGM | 连通场景 | 明雷/Boss 与 暗雷池 | 宝箱/关键拾取 |")
    out.append("|---:|---|---:|---|---:|---|---|---|---|---|")

    audio_usage = defaultdict(set)
    for sc in scenes:
        sid = sc["scene_id"]
        m = map_by_id[sc["mapdata_id"]]
        sname = SCENE_NAMES.get(sid, f"Scene {sid}")
        links = set()
        bgms = set()
        bosses = []
        loots = []
        def scan(cmds):
            for c in cmds or []:
                if not c: continue
                if c[0] == "scene" and len(c) >= 2:
                    links.add(int(c[1]))
                elif c[0] == "psound" and len(c) >= 2:
                    bgms.add(c[1])
                    audio_usage[c[1]].add(f"{sid}({sname.split('·')[-1][:8]})")
                elif c[0] == "fight" and len(c) >= 5:
                    cnt = int(c[4])
                    es = [prop_by_id[int(x)]["name"] for x in c[5:5+cnt] if int(x) in prop_by_id]
                    bosses.append("Boss/剧情:" + "+".join(es))
                elif c[0] == "item" and len(c) >= 3 and int(c[2]) > 0:
                    iid = int(c[1])
                    if iid in item_by_id:
                        loots.append(f"{item_by_id[iid]['name']}×{c[2]}")
                elif c[0] == "money" and len(c) >= 2 and int(c[1]) > 0:
                    loots.append(f"{c[1]}G")
        scan(sc["enter_commands"])
        for tz in sc["trigger_zones"]:
            scan(tz["commands"])
        for npc in sc["npcs"]:
            scan(npc["interact_commands"])
        enc = ""
        if sc["encounters"]:
            ms = [prop_by_id[x["enemy_id"]]["name"] for x in sc["encounters"]["monsters"] if x["enemy_id"] in prop_by_id]
            enc = f"暗雷(bg{sc['encounters']['default_bg_effect_id']}): " + "/".join(ms)
        combat_str = "; ".join(bosses + ([enc] if enc else [])) or "安全区"
        loot_str = ", ".join(dict.fromkeys(loots))[:60] or "—"
        out.append(f"| {sid} | {sname} | {sc['mapdata_id']} | {m['width']}×{m['height']} | `mappic/{sc['mappic_id']}` | {'是' if sc['can_save'] else '否'} | {','.join(sorted(bgms)) or '沿用'} | {','.join(str(x) for x in sorted(links)) or '—'} | {combat_str} | {loot_str} |")

    # 2. Mapdata stats
    out.append("\n## 2. 三套原版瓦片集（`mappic/`）与动态瓦片分析\n")
    mappic_groups = defaultdict(list)
    for sc in scenes:
        mappic_groups[sc["mappic_id"]].append(sc["scene_id"])
    anim_maps = [m for m in maps if m["anim_tiles"]]
    out.append("| 瓦片集 | 原图尺寸 | 瓦片数(16×16) | 使用场景数 | 主题用途 | Unity HD-2D 模块化套件建议 |")
    out.append("|---|---|---:|---:|---|---|")
    mp_meta = {
        1: ("大地图（世界地图）", "草地/森林/山脉/桥梁/海面/城镇微缩地标套件（移轴景深微缩风格最出彩）"),
        2: ("城镇、王宫与室内", "石砖街道/欧式房屋/城墙/王座大厅/旅店/商店/水井/传送阵套件"),
        3: ("森林、山洞、高塔与祭坛", "密林树冠+丁达尔光柱、岩洞火把点光源、石塔阶梯、黑暗祭坛与幻天塔大殿"),
    }
    for im in inv["images"]:
        if im["category"] == "mappic":
            mid = int(im["filename"].replace(".png", ""))
            tiles = (im["width"] // 16) * (im["height"] // 16)
            theme, sug = mp_meta[mid]
            out.append(f"| `mappic/{mid}.png` | {im['width']}×{im['height']} | {tiles} | {len(mappic_groups[mid])} | {theme} | {sug} |")
    out.append(f"\n- **含动态瓦片动画的地图**：共 **{len(anim_maps)}** 张（主要是水面波纹、传送阵/火光动画，详情见 `extracted/maps/maps_summary.json`）。")
    out.append("- **碰撞与地形编码**：`mapdata/*.map` 中每个格子对应 1 字节碰撞/地形值：`0`=普通可走、`1..6`=可走且覆盖暗雷战斗背景（对应 `effect/1..6.png`）、`>=7`=不可通行障碍物。\n")

    # 3. Full Visual Asset Inventory
    out.append("## 3. 原版美术资产完整盘点（共 101 张 PNG）\n")

    # Sprites
    sprite_uses = defaultdict(set)
    for sc in scenes:
        for n in sc["npcs"]:
            sprite_uses[n["sprite_id"]].add(n["name"] or f"无名NPC(SC{sc['scene_id']})")
        for blk in [sc["enter_commands"]] + [t["commands"] for t in sc["trigger_zones"]] + [n["interact_commands"] for n in sc["npcs"]]:
            for c in blk or []:
                if c and c[0] == "splayer": sprite_uses[c[1]].add("主角形态")
                if c and c[0] == "csprite": sprite_uses[c[10]].add(c[2])
    out.append("### 3.1 地图行走图与演出精灵（`sprite/`，共 24 张）\n")
    out.append("| 文件 | 原尺寸 | 切帧规格 | 对应角色/用途 |")
    out.append("|---|---|---|---|")
    for im in inv["images"]:
        if im["category"] == "sprite":
            sid = im["filename"].replace(".png", "")
            spec = "4向×3帧(16×24)" if (im["width"], im["height"]) == (48, 96) else ("4向×2帧(16×24)" if (im["width"], im["height"]) == (32, 96) else "特效/宝箱/场景物件")
            uses = ", ".join(sorted(sprite_uses.get(sid, [])))[:60] or "标题云朵/演出"
            out.append(f"| `sprite/{im['filename']}` | {im['width']}×{im['height']} | {spec} | {uses} |")

    # Fighters
    fighter_uses = defaultdict(list)
    for p in props:
        if p["fighter_img_id"] is not None:
            fighter_uses[p["fighter_img_id"]].append(f"{p['name']}(#{p['id']})")
    out.append("\n### 3.2 战斗角色与怪物立绘（`fighter/`，共 44 张）\n")
    out.append("> 其中 `fighter/60..64.png`（41×25）为 5 名我方主角顶部状态栏头像；`fighter/11..55.png` 为 39 张敌方/Boss 战斗图（存在换色/复用关系，重制时可做差异化变体或独立重绘）。\n")
    out.append("| 文件 | 原尺寸 | 使用对象（角色/怪物） |")
    out.append("|---|---|---|")
    for im in inv["images"]:
        if im["category"] == "fighter":
            fid = int(im["filename"].replace(".png", ""))
            uses = ", ".join(fighter_uses.get(fid, [])) or "未使用"
            out.append(f"| `fighter/{im['filename']}` | {im['width']}×{im['height']} | {uses} |")

    # Effects
    effect_uses = defaultdict(list)
    for it in items:
        if it.get("effect_id"):
            effect_uses[it["effect_id"]].append(it["name"])
    out.append("\n### 3.3 战斗背景与技能特效（`effect/`，共 20 张）\n")
    out.append("| 文件 | 原尺寸 | 类型与对应技能 |")
    out.append("|---|---|---|")
    bg_names = {1: "战斗背景：草原/森林", 2: "战斗背景：山洞/地下", 3: "战斗背景：高塔/城内", 6: "战斗背景：祭坛/神殿/大殿"}
    fx_extra = {23: "备用/风系粒子", 43: "备用/爆炸粒子", 61: "普通物理斩击特效", 62: "奋力攻击（暴击）特效"}
    for im in inv["images"]:
        if im["category"] == "effect":
            eid = int(im["filename"].replace(".png", ""))
            desc = bg_names.get(eid) or fx_extra.get(eid) or ("魔法特效：" + ", ".join(effect_uses.get(eid, [])))
            out.append(f"| `effect/{im['filename']}` | {im['width']}×{im['height']} | {desc} |")

    # UI / Other
    out.append("\n### 3.4 UI 与标题/Logo 图（`other/` + `icon.png`，共 10 张）\n")
    other_desc = {
        "other/0.png": "开屏 Logo 1（发行商/厂商）",
        "other/1.png": "开屏 Logo 2（制作组）",
        "other/2.png": "开屏提示/健康游戏忠告",
        "other/3.png": "主标题《彩虹城堡》Logo",
        "other/10.png": "物品/技能小图标图集（10 个 12×12 图标）",
        "other/11.png": "水平切换箭头（2 帧 8×11）",
        "other/12.png": "对话/翻页向下箭头",
        "other/13.png": "银币（金币）图标",
        "other/14.png": "战斗 HP/MP 小数字点阵（11 帧 5×5，含 `/`）",
        "icon.png": "应用图标",
    }
    out.append("| 文件 | 原尺寸 | 用途 |")
    out.append("|---|---|---|")
    for im in inv["images"]:
        if im["category"] in ("other", "root"):
            out.append(f"| `{im['rel_path']}` | {im['width']}×{im['height']} | {other_desc.get(im['rel_path'], '')} |")

    # 4. Audio Inventory
    out.append("\n## 4. 原版音频资产盘点（`audio/`，共 16 首 MIDI）\n")
    out.append("| 文件 | 大小 | 音轨数 | 代码/场景使用位置 |")
    out.append("|---|---:|---:|---|")
    code_audio = {
        "0.mid": "标题界面(`p.java`)、中心大陆旅店、结局名单、隐藏房",
        "1.mid": "Boss / 剧情强制战(`j.java`, canRun=0)",
        "2.mid": "普通遇敌战斗(`j.java`, canRun=1)",
        "3.mid": "战斗胜利 Fanfare(`j.java`, loop=1)",
    }
    for a in inv["audio"]:
        fn = a["filename"]
        usage = code_audio.get(fn) or ", ".join(sorted(audio_usage.get(fn, [])))[:75]
        out.append(f"| `audio/{fn}` | {a['bytes']} B | {a['midi_tracks']} | {usage} |")

    # 5. Unity HD-2D Production Budget Summary
    out.append("\n## 5. Unity URP HD-2D 重制工作量总览（可直接作排期基线）\n")
    out.append("| 资产管线 | 原版体量 | HD-2D 重制目标规格 | 复用优化空间 |")
    out.append("|---|---|---|---|")
    out.append("| **3D 关卡环境** | 59 张 TileMap（3 套瓦片集） | 3 套模块化 3D 环境素材库（大世界、城镇室内、林洞塔殿）+ PBR 像素/手绘贴图 + 烘焙/动态混合光 | 约 45 个核心场景即可覆盖全部 82 个 Scene（其余为同地图不同剧情态/楼层变体） |")
    out.append("| **地图角色精灵** | 24 张 Sprite（5 主角 + 13 通用 NPC + 猫/宝箱/火/云/城堡） | 高清 2D 像素或手绘立绘级 `SpriteRenderer`（挂法线贴图接 3D 光照），4 向/8 向行走动画 | 体量极小，仅 18 套人形精灵就能覆盖全作 |")
    out.append("| **战斗立绘与动画** | 44 张 Fighter（5 主角头像 + 39 敌人图） | 4 名主力高清战斗动作帧 + 约 35–40 种怪物/Boss 精细战斗精灵（Boss 做高规格待机与受击演出） | 原版 64 个敌人复用 39 张图，建议 Boss 全部独立重绘，小怪保留精英变色体系 |")
    out.append("| **战斗场景与 VFX** | 4 张战斗背景 + 16 张技能特效 | 4 套 3D 战斗竞技场（草原/洞窟/高塔/神殿）+ URP Shader Graph / 粒子系统重制火/风/雷/爆/愈特效 | 直接用 3D 镜头动态运镜+受击顿帧，演出升级感最强 |")
    out.append("| **音乐与音效** | 16 首 MIDI（无独立音效） | 按原版 16 首 MIDI 旋律重新编曲（交响/凯尔特北欧风 RPG 编配）+ 补齐现代 UI/脚步/打击/魔法 SFX | 保留原 MIDI 主旋律是唤醒老玩家记忆的最强锚点 |")

    with open("docs/04_maps_and_assets.md", "w", encoding="utf-8") as fp:
        fp.write("\n".join(out) + "\n")
    print(f"Wrote docs/04_maps_and_assets.md ({len(out)} lines)")


if __name__ == "__main__":
    build_doc2()
    build_doc4()
