#!/usr/bin/env python3
"""
Build initial project-hub live files (tasks.json, showcase.json)
and package compact game data + retro PNG/MIDI assets into cindy-plugin/.
"""
import json
import os
import shutil
from collections import defaultdict

os.makedirs("project-hub", exist_ok=True)
os.makedirs("cindy-plugin/data", exist_ok=True)
os.makedirs("cindy-plugin/assets/game", exist_ok=True)
os.makedirs("cindy-plugin/locales", exist_ok=True)

# 1. Seed project-hub/tasks.json (if not already present)
tasks_path = "project-hub/tasks.json"
if not os.path.exists(tasks_path):
    seed_tasks = {
        "projectName": "《彩虹城堡1·七彩宝石篇》HD-2D 重制计划",
        "engine": "Unity 6 (URP)",
        "platforms": ["Android / iOS（优先）", "Steam (PC)"],
        "updatedAt": "2026-11-30T15:50:00+08:00",
        "gems": [
            {"id": "yellow", "name": "黄宝石", "color": "#f5c542", "milestone": "原版全量拆解与重制圣经", "progress": 100},
            {"id": "green", "name": "绿宝石", "color": "#34c77b", "milestone": "可视化项目工坊插件", "progress": 90},
            {"id": "orange", "name": "橙宝石", "color": "#f58231", "milestone": "Unity 6 URP HD-2D 垂直切片", "progress": 10},
            {"id": "red", "name": "红宝石", "color": "#ef476f", "milestone": "第一章：内乱的东亚大陆", "progress": 0},
            {"id": "purple", "name": "紫宝石", "color": "#9b5de5", "milestone": "第二章：战乱的西北大陆", "progress": 0},
            {"id": "indigo", "name": "靛宝石", "color": "#4361ee", "milestone": "第三章：谜的西南大陆", "progress": 0},
            {"id": "blue", "name": "蓝宝石", "color": "#00bbf9", "milestone": "第四章：中心大陆与幻天塔决战", "progress": 0},
        ],
        "tasks": [
            {"id": "T-001", "phase": "M0 拆解建档", "title": "获取 2006 原版 240×320 .jar 包并校验完整度", "status": "done", "priority": "P0", "owner": "系统", "note": "已校验 2006-12-07 简乐互动 v1.5.0（298 文件）"},
            {"id": "T-002", "phase": "M0 拆解建档", "title": "全量反编译 36 个 .class 与解码 UTF-8 源码", "status": "done", "priority": "P0", "owner": "系统", "note": "已还原 33 条脚本指令与全部战斗/成长/暗雷公式"},
            {"id": "T-003", "phase": "M0 拆解建档", "title": "无损提取 71 角色怪物 / 175 道具技能 / 82 场景 / 59 地图", "status": "done", "priority": "P0", "owner": "系统", "note": "144 个二进制文件全部 0 字节残留导出"},
            {"id": "T-004", "phase": "M0 拆解建档", "title": "产出 4 份重制设计圣经文档（docs/01~04）", "status": "done", "priority": "P0", "owner": "系统", "note": "已完成架构公式、数值表、剧情状态机、资产盘点"},
            {"id": "T-005", "phase": "M1 工坊与工具", "title": "打造《彩虹城堡重制工坊》Cindy 专属插件", "status": "in_progress", "priority": "P0", "owner": "Lizi + AI", "note": "含任务看板、59 地图可视化漫游、图鉴战斗模拟器、剧本与 MIDI 试听"},
            {"id": "T-006", "phase": "M2 HD-2D 垂直切片", "title": "初始化 E:\\RainbowCastleRemake\\unity（Unity 6 URP 手机优先模板）", "status": "todo", "priority": "P0", "owner": "Lizi + AI", "note": "配置移动端 URP、SRP Batcher、移轴景深与点光源方案"},
            {"id": "T-007", "phase": "M2 HD-2D 垂直切片", "title": "编写 C# JSON 导入器与通用脚本虚拟机（ScriptRunner）", "status": "todo", "priority": "P0", "owner": "Lizi + AI", "note": "直接驱动原版 82 场景与 154 事件状态机"},
            {"id": "T-008", "phase": "M2 HD-2D 垂直切片", "title": "搭建「彩虹城堡主城 + 序章萨班帝都」HD-2D 首个可玩切片", "status": "todo", "priority": "P0", "owner": "Lizi + AI", "note": "验证 3D 模块场景 + 2D 精灵法线光照 + 现代触屏交互手感"},
            {"id": "T-009", "phase": "M2 HD-2D 垂直切片", "title": "实现 1:1 原版公式回合制战斗系统 + 2x 倍速切换", "status": "todo", "priority": "P1", "owner": "Lizi + AI", "note": "保留 93% 命中 / 7% 奋力攻击 / 速度行动条与敌方循环 AI"},
            {"id": "T-010", "phase": "M3 美术与音乐升级", "title": "制定 4 主角（阿凯/丽莎/雷曼/艾亚）HD-2D 高清精灵规范与样张", "status": "todo", "priority": "P1", "owner": "Lizi", "note": "参考原版 sprite/1..5.png 与 fighter/60..64.png"},
            {"id": "T-011", "phase": "M3 美术与音乐升级", "title": "基于原版 16 首 MIDI 主旋律启动现代交响/北欧风重编曲", "status": "todo", "priority": "P2", "owner": "Lizi", "note": "优先重编 0.mid 标题曲、2.mid 普通战、4.mid 彩虹城堡、12.mid 大地图"},
            {"id": "T-012", "phase": "M4 全量内容制作", "title": "第一章至第四章关卡白盒生成、3 张藏宝图支线与幻天塔策划者彩蛋验收", "status": "todo", "priority": "P2", "owner": "Lizi + AI", "note": "覆盖全部 82 场景与 45~50 个独立 3D 场景变体"},
        ],
    }
    json.dump(seed_tasks, open(tasks_path, "w", encoding="utf-8"), ensure_ascii=False, indent=2)

# 2. Seed project-hub/showcase.json (if not already present)
showcase_path = "project-hub/showcase.json"
if not os.path.exists(showcase_path):
    seed_showcase = {
        "updatedAt": "2026-11-30T15:50:00+08:00",
        "items": [
            {
                "id": "SH-001",
                "category": "互动演示",
                "title": "全 82 场景 / 59 张原版瓦片地图实时漫游器",
                "date": "2026-11-30",
                "status": "已上线",
                "summary": "直接在插件「地图漫游」页签用原版 mappic/1~3.png 渲染全部 59 张地图，支持缩放、碰撞/NPC/宝箱/传送点叠加层，点击传送门一键穿越亚辛大陆。",
                "actionTab": "maps",
                "actionPayload": {"sceneId": 1003},
                "previewAsset": "assets/game/sprite/30.png",
                "tags": ["Canvas渲染", "59张地图", "传送跳转"]
            },
            {
                "id": "SH-002",
                "category": "核心公式验证",
                "title": "1:1 反编译战斗公式与成长模拟器",
                "date": "2026-11-30",
                "status": "已上线",
                "summary": "完整复刻 l.java 与 j.java 伤害、暴击（奋力攻击×2）、魔法减伤及 Lv1–28 四职业成长算法，可实时对比阿凯/丽莎/雷曼/艾亚挑战任意 Boss 的伤害期望。",
                "actionTab": "codex",
                "actionPayload": {"subTab": "sim"},
                "previewAsset": "assets/game/fighter/23.png",
                "tags": ["战斗公式", "数值验算", "Lv1-28"]
            },
            {
                "id": "SH-003",
                "category": "音乐试听",
                "title": "2006 原版 16 首 MIDI 配乐实时解析试听",
                "date": "2026-11-30",
                "status": "已上线",
                "summary": "内置纯前端 MIDI 解析与 Web Audio 合成器，无需外部依赖即可在「素材与音乐」页签直接播放标题曲、彩虹城堡、大地图、Boss 战与胜利号角。",
                "actionTab": "assets",
                "actionPayload": {"subTab": "audio"},
                "previewAsset": "assets/game/other/3.png",
                "tags": ["16首MIDI", "WebAudio", "原版旋律"]
            },
            {
                "id": "SH-004",
                "category": "隐藏彩蛋档案",
                "title": "幻天塔迷宫走法 & 隐藏「策划者」毕业神装房",
                "date": "2026-11-30",
                "status": "已归档",
                "summary": "已从 SC1066–SC1076 源码验证完整迷宫走法（上上下下左左→下上右进 SC1075），完整保留太阳神之剑/战神之刀/雷神之杖/风神之弓与原班开发名单。",
                "actionTab": "story",
                "actionPayload": {"sceneId": 1075},
                "previewAsset": "assets/game/sprite/31.png",
                "tags": ["幻天塔", "策划者房间", "3张藏宝图"]
            },
            {
                "id": "SH-005",
                "category": "下一步里程碑",
                "title": "Unity 6 URP HD-2D 首个可玩垂直切片（待接入）",
                "date": "规划中",
                "status": "规划中",
                "summary": "完成 Unity 6 URP 场景光照与 2D 精灵法线渲染后，可随时通过 AI 工具 `add_showcase_item` 将实机截图、视频演示与构建记录直接推上本陈列室。",
                "actionTab": "tasks",
                "actionPayload": {},
                "previewAsset": "assets/game/fighter/60.png",
                "tags": ["Unity 6", "URP", "HD-2D"]
            }
        ]
    }
    json.dump(seed_showcase, open(showcase_path, "w", encoding="utf-8"), ensure_ascii=False, indent=2)

# 3. Copy all retro PNG & MIDI assets into cindy-plugin/assets/game/
for folder in ("mappic", "sprite", "fighter", "effect", "other", "audio"):
    src = os.path.join("extracted/raw", folder)
    dst = os.path.join("cindy-plugin/assets/game", folder)
    if os.path.exists(dst):
        shutil.rmtree(dst)
    shutil.copytree(src, dst)
shutil.copy2("extracted/raw/icon.png", "cindy-plugin/assets/game/orig_icon.png")

# 4. Build compact JSON bundles for cindy-plugin/data/
props = json.load(open("extracted/data/properties.json", encoding="utf-8"))
items = json.load(open("extracted/data/items.json", encoding="utf-8"))
scenes = json.load(open("extracted/story/scenes.json", encoding="utf-8"))
flags_xref = json.load(open("extracted/story/event_flags_xref.json", encoding="utf-8"))
maps_summary = json.load(open("extracted/maps/maps_summary.json", encoding="utf-8"))
inventory = json.load(open("extracted/assets/inventory.json", encoding="utf-8"))

# Import scene names from build_bible_docs.py logic
import sys
sys.path.insert(0, "tools")
from build_bible_docs import SCENE_NAMES

# Load all 59 mapdata arrays into a compact dict keyed by mapdata_id
maps_data = {}
for m in maps_summary:
    mid = m["mapdata_id"]
    full = json.load(open(f"extracted/maps/map_{mid}.json", encoding="utf-8"))
    maps_data[str(mid)] = {
        "id": mid,
        "w": full["width"],
        "h": full["height"],
        "layers": full["layer_count"],
        "g": full["ground"],
        "f": full.get("foreground"),
        "c": full["collision"],
        "a": full["anim_tiles"],
    }

# Extract clean per-scene view (portals, dialogues, chests, shops, bosses, npcs)
prop_by_id = {x["id"]: x for x in props}
item_by_id = {x["id"]: x for x in items}

scenes_compact = []
for sc in scenes:
    sid = sc["scene_id"]
    npc_map = {n["id"]: (n["name"] or f"NPC#{n['id']}") for n in sc["npcs"]}
    portals = []
    dialogues = []
    loots = []
    fights = []
    shops = []
    bgms = []

    def walk(cmds, source_label, coords=None):
        for c in cmds or []:
            if not c: continue
            op = c[0]
            if op == "scene" and len(c) >= 5:
                portals.append({
                    "target": int(c[1]),
                    "tx": int(c[2]),
                    "ty": int(c[3]),
                    "dir": int(c[4]),
                    "coords": coords or [],
                    "source": source_label,
                })
            elif op == "say" and len(c) >= 3:
                nid = int(c[1])
                spk = "主角" if nid == 0 else ("旁白" if nid < 0 else npc_map.get(nid, f"NPC#{nid}"))
                dialogues.append({"type": "say", "speaker": spk, "text": c[2], "src": source_label})
            elif op == "choose" and len(c) >= 4:
                nid = int(c[1])
                spk = "主角" if nid == 0 else ("旁白" if nid < 0 else npc_map.get(nid, f"NPC#{nid}"))
                dialogues.append({"type": "choose", "speaker": spk, "text": c[2], "options": c[3].split("|"), "src": source_label})
            elif op == "black" and len(c) >= 3:
                txt = " / ".join(x for x in c[2:] if x.strip())
                if txt:
                    dialogues.append({"type": "black", "speaker": "黑屏字幕", "text": txt, "src": source_label})
            elif op == "item" and len(c) >= 3 and int(c[2]) > 0:
                iid = int(c[1])
                if iid in item_by_id:
                    loots.append({"itemId": iid, "name": item_by_id[iid]["name"], "count": int(c[2]), "coords": coords or [], "src": source_label})
            elif op == "money" and len(c) >= 2 and int(c[1]) > 0:
                loots.append({"itemId": 0, "name": f"{c[1]} 银币", "count": int(c[1]), "coords": coords or [], "src": source_label})
            elif op == "fight" and len(c) >= 5:
                cnt = int(c[4])
                es = [int(x) for x in c[5:5+cnt]]
                fights.append({
                    "canRun": c[1] == "1",
                    "loseGO": c[2] == "1",
                    "bg": int(c[3]),
                    "enemies": [{"id": e, "name": prop_by_id[e]["name"] if e in prop_by_id else str(e)} for e in es],
                    "src": source_label,
                })
            elif op == "shop" and len(c) >= 3 and c[1] == "0":
                shops.append({
                    "npc": source_label,
                    "goods": [int(x) for x in c[2:] if int(x) in item_by_id],
                })
            elif op == "psound" and len(c) >= 2:
                if c[1] not in bgms:
                    bgms.append(c[1])

    walk(sc["enter_commands"], "入场")
    for idx, tz in enumerate(sc["trigger_zones"]):
        walk(tz["commands"], f"触发区#{idx}", tz["coords"])
    npcs_out = []
    for n in sc["npcs"]:
        label = n["name"] or f"NPC#{n['id']}"
        walk(n["interact_commands"], label, [[n["x"], n["y"]]])
        npcs_out.append({
            "id": n["id"],
            "name": n["name"] or "",
            "x": n["x"],
            "y": n["y"],
            "dir": n["dir"],
            "sprite": n["sprite_id"],
            "anim": n["anim_type"],
            "ctrl": n["controller"],
        })

    # Determine chapter tag
    if sid < 1000: ch = "开场"
    elif sid <= 1005: ch = "序章/主城"
    elif sid <= 1026: ch = "第一章·东亚"
    elif sid <= 1039: ch = "第二章·西北"
    elif sid <= 1058: ch = "第三章·西南"
    elif sid <= 1076: ch = "第四章·中心"
    else: ch = "终章结局"

    scenes_compact.append({
        "id": sid,
        "name": SCENE_NAMES.get(sid, f"Scene {sid}"),
        "chapter": ch,
        "mappic": sc["mappic_id"],
        "mapdata": sc["mapdata_id"],
        "canSave": sc["can_save"],
        "bgms": bgms,
        "encounters": sc["encounters"],
        "portals": portals,
        "npcs": npcs_out,
        "loots": loots,
        "fights": fights,
        "shops": shops,
        "dialogues": dialogues,
    })

# Bundle core data into 2 fast-loading JSON files:
# 1) core_data.json (properties, items, learnTable, scenes, flags, inventory, seed tasks/showcase)
# 2) maps_data.json (59 tilemaps)
core_bundle = {
    "meta": {
        "title": "彩虹城堡1·七彩宝石篇",
        "originalRelease": "2006-12-07 (简乐互动 v1.5.0 / NPC.studio)",
        "engineTarget": "Unity 6 (URP) HD-2D",
        "platforms": ["Android / iOS (优先)", "Steam (PC)"],
        "credits": [
            {"role": "制作人", "name": "周 际"},
            {"role": "监 制", "name": "刘云刚"},
            {"role": "程序设计", "name": "陈 勇"},
            {"role": "艺术指导", "name": "杨 峰"},
            {"role": "美术设计", "name": "牟 磊、周娅婧"},
            {"role": "音 乐", "name": "牟 磊"},
        ],
    },
    "learnTable": {
        "1": [[7, 57], [8, 64], [9, 50], [16, 58], [17, 65], [18, 51], [24, 59], [25, 66], [26, 52]],
        "2": [[3, 40], [4, 53], [6, 44], [8, 47], [12, 41], [13, 54], [15, 45], [16, 48], [21, 55], [22, 42], [23, 46], [24, 49], [27, 43], [28, 56]],
        "3": [],
        "4": [[8, 61], [9, 67], [15, 62], [18, 68], [22, 72], [24, 63], [25, 69]],
    },
    "properties": props,
    "items": items,
    "scenes": scenes_compact,
    "flags": flags_xref,
    "inventory": inventory,
    "seedTasks": json.load(open(tasks_path, encoding="utf-8")),
    "seedShowcase": json.load(open(showcase_path, encoding="utf-8")),
}

json.dump(core_bundle, open("cindy-plugin/data/core_data.json", "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))
json.dump(maps_data, open("cindy-plugin/data/maps_data.json", "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))

print("Built project-hub & cindy-plugin data bundles:")
print("  core_data.json:", os.path.getsize("cindy-plugin/data/core_data.json"), "bytes")
print("  maps_data.json:", os.path.getsize("cindy-plugin/data/maps_data.json"), "bytes")
print("  assets/game total files:", sum(len(fs) for _, _, fs in os.walk("cindy-plugin/assets/game")))
