#!/usr/bin/env python3
"""
Compile chronological Chapter-by-Chapter Story Script directly from extracted/story/scenes.json.
Outputs:
  1) cindy-plugin/data/story_chapters.json  (for the Plugin v1.3 Chapter Story Reader)
  2) docs/05_story_script_by_chapter.md     (complete human-readable screenplay by chapter)
"""
import json
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.chdir(ROOT)

scenes_list = json.load(open("extracted/story/scenes.json", encoding="utf-8"))
scenes_by_id = {s["scene_id"]: s for s in scenes_list}
items_by_id = {x["id"]: x for x in json.load(open("extracted/data/items.json", encoding="utf-8"))}
props_by_id = {x["id"]: x for x in json.load(open("extracted/data/properties.json", encoding="utf-8"))}

# Load scene names from core_data.json if available
core_data = json.load(open("cindy-plugin/data/core_data.json", encoding="utf-8"))
SCENE_NAMES = {s["id"]: s["name"] for s in core_data["scenes"]}

GEM_ITEM_IDS = {
    5: ("黄宝石", "#f5c542"),
    8: ("绿宝石", "#34c77b"),
    11: ("紫宝石", "#9b5de5"),
    13: ("红宝石", "#ef476f"),
    15: ("橙宝石", "#f58231"),
    16: ("靛宝石", "#4361ee"),
    17: ("蓝宝石", "#00bbf9"),
}

# Known speaker name -> avatar mapping (for speaker == -1 or hero leads)
HERO_AVATARS = {
    "阿凯": {"kind": "sprite", "id": 1, "role": "hero"},
    "丽莎": {"kind": "sprite", "id": 2, "role": "hero"},
    "雷曼": {"kind": "sprite", "id": 3, "role": "hero"},
    "艾亚": {"kind": "sprite", "id": 4, "role": "hero"},
    "阿达": {"kind": "sprite", "id": 5, "role": "hero"},
}

BOSS_AVATAR_BY_NAME = {
    "索蒙": {"kind": "fighter", "id": 23, "role": "boss"},
    "黑暗魔神索蒙": {"kind": "fighter", "id": 23, "role": "boss"},
    "强盗头扎鲁": {"kind": "fighter", "id": 14, "role": "boss"},
    "扎鲁": {"kind": "fighter", "id": 14, "role": "boss"},
    "森林守护者": {"kind": "fighter", "id": 12, "role": "boss"},
    "女巫": {"kind": "fighter", "id": 15, "role": "boss"},
    "弓箭手": {"kind": "fighter", "id": 40, "role": "boss"},
    "安多鲁战士": {"kind": "fighter", "id": 43, "role": "boss"},
    "安多鲁将军": {"kind": "fighter", "id": 16, "role": "boss"},
    "巴拉姆": {"kind": "fighter", "id": 17, "role": "boss"},
    "迪奥斯": {"kind": "fighter", "id": 18, "role": "boss"},
    "黑暗骑士": {"kind": "fighter", "id": 19, "role": "boss"},
    "黑暗将军": {"kind": "fighter", "id": 20, "role": "boss"},
    "黑暗祭司": {"kind": "fighter", "id": 21, "role": "boss"},
    "黑暗精灵王": {"kind": "fighter", "id": 22, "role": "boss"},
    "亚辛守护神": {"kind": "fighter", "id": 24, "role": "boss"},
    "宝箱守卫": {"kind": "fighter", "id": 51, "role": "boss"},
    "幻天塔守卫": {"kind": "fighter", "id": 54, "role": "boss"},
    "卫兵队长": {"kind": "sprite", "id": 13, "role": "npc"},
}

# Build dynamic name -> fighter_img_id fallback from properties.json
for p in props_by_id.values():
    if p.get("name") and p.get("fighter_img_id") and p["name"] not in BOSS_AVATAR_BY_NAME and p["id"] >= 8:
        BOSS_AVATAR_BY_NAME[p["name"]] = {"kind": "fighter", "id": p["fighter_img_id"], "role": "boss"}


def parse_tree(cmds):
    """Parse flat if/else/end bytecode into nested AST."""
    stack = [[]]
    if_stack = []
    for c in cmds:
        op = c[0]
        if op == "if":
            node = {"type": "if", "cond": c[1], "then": [], "else": []}
            stack[-1].append(node)
            if_stack.append(node)
            stack.append(node["then"])
        elif op == "else":
            if if_stack:
                stack.pop()
                stack.append(if_stack[-1]["else"])
        elif op == "end":
            if if_stack:
                stack.pop()
                if_stack.pop()
        else:
            stack[-1].append({"type": "cmd", "cmd": c})
    return stack[0]


def get_source_cmds(sc, source_key):
    if source_key == "enter":
        return sc["enter_commands"]
    if source_key.startswith("tz#"):
        idx = int(source_key.split("#")[1])
        return sc["trigger_zones"][idx]["commands"]
    if source_key.startswith("npc#"):
        nid = int(source_key.split("#")[1])
        for n in sc["npcs"]:
            if n["id"] == nid:
                return n["interact_commands"]
    raise ValueError(f"Unknown source {source_key} in SC{sc['scene_id']}")


def clean_black_text(args):
    """Combine multi-line black arguments and normalize spacing."""
    parts = [p.strip() for p in args if p and p.strip()]
    return " ".join(parts).strip()


def normalize_for_dedupe(s):
    s2 = re.sub(r"\\[bc]", "", s)
    return re.sub(r"[\s\u3000]+", "", s2)


def clean_markup(s):
    """Normalize J2ME \\b...\\c highlight tags so they never leave dangling tags."""
    if not s:
        return ""
    # Replace paired \b...\c first; then strip any stray \b or \c
    s = re.sub(r"\\b([^\\]+?)\\c", r"\1", s)
    s = s.replace("\\b", "").replace("\\c", "")
    return re.sub(r"\s{2,}", " ", s).strip()


def join_narration_fragments(frags):
    """Join short J2ME screen-wrapped narration lines into a natural Chinese sentence."""
    cleaned = [f.strip() for f in frags if f and f.strip()]
    if not cleaned:
        return ""
    if len(cleaned) == 1:
        return cleaned[0]
    out = cleaned[0]
    for nxt in cleaned[1:]:
        if nxt in ("．．．", "...", "……"):
            out = out.rstrip("，。、") + "……"
        elif out.endswith(("，", "。", "！", "？", "…", "．", "：")):
            out += nxt
        else:
            out += "，" + nxt
    if not out.endswith(("。", "！", "？", "…", "．", "内", "城")):
        out += "。"
    return out


def merge_narration_and_credits(entries):
    """
    Merge consecutive non-title narration blocks into one clean narration paragraph group,
    and merge ending staff roll lines into a single credits card.
    """
    out = []
    i = 0
    n = len(entries)
    while i < n:
        cur = entries[i]
        # Merge ending credits lines (制作人 / 监制 / 程序设计 / ... / 简乐互动)
        if cur["type"] == "black" and cur.get("isCredit"):
            lines = []
            while i < n and entries[i]["type"] == "black" and entries[i].get("isCredit"):
                lines.append(clean_markup(entries[i]["text"]))
                i += 1
            out.append({"type": "credits", "lines": lines})
            continue
        # Merge consecutive non-title narration paragraphs into one unified narration block
        if cur["type"] == "black" and not cur.get("isTitle"):
            paras = []
            while i < n and entries[i]["type"] == "black" and not entries[i].get("isTitle") and not entries[i].get("isCredit"):
                p = cur_p = entries[i].get("paragraphs")
                if p:
                    paras.extend(p)
                else:
                    t = entries[i]["text"].strip()
                    if t:
                        paras.append(t)
                i += 1
            # Clean trailing lone ellipsis into previous paragraph if possible
            cleaned_paras = []
            for p in paras:
                if p in ("．．．", "...", "……") and cleaned_paras:
                    cleaned_paras[-1] = cleaned_paras[-1].rstrip("。，") + "……"
                else:
                    cleaned_paras.append(p)
            if cleaned_paras:
                out.append({
                    "type": "black",
                    "isTitle": False,
                    "paragraphs": cleaned_paras,
                    "text": "\n".join(cleaned_paras),
                })
            continue
        # Clean title card markup
        if cur["type"] == "black" and cur.get("isTitle"):
            cur = dict(cur)
            cur["text"] = clean_markup(cur["text"])
            out.append(cur)
            i += 1
            continue
        out.append(cur)
        i += 1
    return out


def dedupe_blacks(entries):
    """Collapse progressive reveal/sliding black frames into the final complete frame,
    and join consecutive J2ME wrapped narration fragments from the same source into one sentence."""
    out = []
    for item in entries:
        if item["type"] != "black":
            out.append(item)
            continue
        cur_norm = normalize_for_dedupe(item["text"])
        if not cur_norm:
            continue
        if out and out[-1]["type"] == "black":
            prev_norm = normalize_for_dedupe(out[-1]["text"])
            # Progressive reveal (new starts with previous) or sliding animation (identical stripped)
            if cur_norm == prev_norm or cur_norm.startswith(prev_norm):
                out[-1] = item
                continue
        out.append(item)

    # Collapse consecutive non-title narration fragments within a single source into 1 sentence
    grouped = []
    buf = []
    def flush_buf():
        nonlocal buf
        if not buf:
            return
        sentence = join_narration_fragments(buf)
        if sentence:
            grouped.append({"type": "black", "isTitle": False, "text": sentence, "paragraphs": [sentence]})
        buf = []

    for item in out:
        if item["type"] == "black" and not item.get("isTitle") and not item.get("isCredit"):
            buf.append(item["text"])
        else:
            flush_buf()
            grouped.append(item)
    flush_buf()
    return grouped


def resolve_say(sc, raw_speaker, raw_text):
    sid = sc["scene_id"]
    npc_map = {n["id"]: n for n in sc["npcs"]}
    text = raw_text or ""
    speaker = ""
    avatar = None
    role = "npc"

    if raw_speaker == "0":
        speaker = "阿达" if sid <= 1001 else "阿凯"
        av = HERO_AVATARS[speaker]
        avatar = {"kind": av["kind"], "id": av["id"]}
        role = "hero"
    elif raw_speaker == "-1":
        # Check inline \bNAME：\c prefix
        m = re.match(r"^\\b([^：:\\]+)[：:]\\c\s*(.*)$", text, re.S)
        if m:
            speaker = m.group(1).strip()
            text = m.group(2).strip()
            if speaker in HERO_AVATARS:
                av = HERO_AVATARS[speaker]
                avatar = {"kind": av["kind"], "id": av["id"]}
                role = "hero"
            elif speaker in BOSS_AVATAR_BY_NAME:
                av = BOSS_AVATAR_BY_NAME[speaker]
                avatar = {"kind": av["kind"], "id": av["id"]}
                role = av["role"]
            else:
                role = "npc"
        else:
            # Special iconic off-screen voice in SC1077
            if sid == 1077 and "阿凯" in text:
                speaker = "神秘声音（阿达）"
                avatar = {"kind": "sprite", "id": 5}
                role = "hero"
            else:
                speaker = "旁白"
                role = "system"
    else:
        try:
            nid = int(raw_speaker)
        except ValueError:
            nid = -1
        npc = npc_map.get(nid)
        if npc:
            speaker = npc["name"] or f"人物#{nid}"
            if speaker in HERO_AVATARS:
                av = HERO_AVATARS[speaker]
                avatar = {"kind": av["kind"], "id": av["id"]}
                role = "hero"
            elif speaker in BOSS_AVATAR_BY_NAME:
                av = BOSS_AVATAR_BY_NAME[speaker]
                avatar = {"kind": av["kind"], "id": av["id"]}
                role = av["role"]
            else:
                if npc.get("sprite_id"):
                    avatar = {"kind": "sprite", "id": npc["sprite_id"]}
                role = "npc"
        else:
            speaker = f"人物#{raw_speaker}"

    return {
        "type": "say",
        "speaker": speaker,
        "text": text,
        "avatar": avatar,
        "role": role,
    }


def extract_entries_from_ast(sc, ast, cond_match=None, active_conds=(), include_branch_labels=True):
    """
    Walk AST and extract readable story entries.
    cond_match:
      - None: include all branches (annotating nested result=1 / result=0 / choice branches)
      - string: only enter top-level `if` matching this condition string (substring or exact)
      - 'TOP_UNCOND': only commands at top level outside `if`
    """
    entries = []

    def walk(nodes, cur_conds):
        for node in nodes:
            if node["type"] == "if":
                c = node["cond"]
                # If we are filtering at root level
                if cur_conds == () and cond_match is not None:
                    if cond_match == "TOP_UNCOND":
                        continue
                    if cond_match != c:
                        continue
                    # Matched! Walk inside without extra branch wrapper
                    walk(node["then"], cur_conds + (c,))
                    continue

                # Nested condition inside a beat (e.g. result=1, result=0, choice=0)
                sub_then = []
                # Collect sub-entries
                then_entries = extract_entries_from_ast(sc, node["then"], None, cur_conds + (c,), include_branch_labels)
                else_entries = extract_entries_from_ast(sc, node["else"], None, cur_conds + (f"!{c}",), include_branch_labels) if node["else"] else []

                if then_entries:
                    if c == "result=1":
                        entries.append({"type": "branch", "tag": "victory", "label": "战斗胜利后", "items": then_entries})
                    elif c == "result=0":
                        entries.append({"type": "branch", "tag": "defeat", "label": "战败后", "items": then_entries})
                    elif c.startswith("choice="):
                        idx = int(c.split("=")[1]) + 1
                        entries.append({"type": "branch", "tag": "choice", "label": f"若选择第 {idx} 项", "items": then_entries})
                    elif include_branch_labels and cur_conds != ():
                        entries.append({"type": "branch", "tag": "cond", "label": f"条件：{c}", "items": then_entries})
                    else:
                        entries.extend(then_entries)

                if else_entries:
                    entries.append({"type": "branch", "tag": "else", "label": f"否则（不满足 {c}）", "items": else_entries})
            else:
                if cur_conds == () and cond_match not in (None, "TOP_UNCOND"):
                    continue
                cmd = node["cmd"]
                op = cmd[0]
                if op == "say" and len(cmd) >= 3:
                    if cmd[1] == "-1" and not (cmd[2] or "").strip():
                        continue
                    entries.append(resolve_say(sc, cmd[1], cmd[2]))
                elif op == "black":
                    txt = clean_black_text(cmd[2:])
                    if txt:
                        is_credit = any(k in txt for k in ("制作人", "监  制", "程序设计", "艺术指导", "美术设计", "音乐：", "简乐互动"))
                        is_title = ("章：" in txt) or ("序章：" in txt) or ("七彩宝石篇" in txt)
                        entries.append({"type": "black", "text": txt, "isTitle": is_title, "isCredit": is_credit})
                elif op == "choose" and len(cmd) >= 4:
                    prompt = (cmd[2] or "").strip()
                    opts = [o.strip() for o in (cmd[3] or "").split("|") if o.strip()]
                    if opts or prompt:
                        entries.append({"type": "choose", "prompt": prompt, "options": opts})
                elif op == "fight" and len(cmd) >= 5:
                    cnt = int(cmd[4])
                    eids = [int(x) for x in cmd[5:5 + cnt]]
                    enemies = []
                    for eid in eids:
                        p = props_by_id.get(eid, {})
                        drops = []
                        for dr in p.get("drops") or []:
                            di = items_by_id.get(dr["item_id"], {})
                            if di.get("name"):
                                drops.append({"id": dr["item_id"], "name": di["name"], "chance": dr["chance_pct"], "isGem": dr["item_id"] in GEM_ITEM_IDS})
                        enemies.append({
                            "id": eid,
                            "name": p.get("name", f"怪物#{eid}"),
                            "hp": p.get("max_hp", 0),
                            "atk": p.get("atk", 0),
                            "def": p.get("def", 0),
                            "exp": p.get("exp_or_reward", 0),
                            "gold": p.get("gold_reward", 0),
                            "fighter": p.get("fighter_img_id"),
                            "drops": drops,
                        })
                    entries.append({
                        "type": "fight",
                        "canRun": cmd[1] == "1",
                        "loseGO": cmd[2] == "1",
                        "bg": int(cmd[3]),
                        "enemies": enemies,
                    })
                elif op == "aplayer" and len(cmd) >= 2:
                    pid = int(cmd[1])
                    p = props_by_id.get(pid, {})
                    pname = p.get("name", f"角色#{pid}")
                    entries.append({"type": "milestone", "kind": "join", "label": f"同伴加入：{pname}", "sprite": pid if pid <= 5 else None})
                elif op in ("item", "aitem") and len(cmd) >= 2:
                    iid = int(cmd[1])
                    cnt = int(cmd[2]) if len(cmd) >= 3 else 1
                    if cnt > 0:
                        it = items_by_id.get(iid, {})
                        iname = it.get("name", f"物品#{iid}")
                        if iid in GEM_ITEM_IDS:
                            gname, gcolor = GEM_ITEM_IDS[iid]
                            entries.append({"type": "milestone", "kind": "gem", "label": f"获得七彩宝石：{gname}", "color": gcolor})
                        else:
                            suffix = f" ×{cnt}" if cnt > 1 else ""
                            entries.append({"type": "milestone", "kind": "item", "label": f"获得道具：{iname}{suffix}"})
                elif op == "money" and len(cmd) >= 2:
                    amt = int(cmd[1])
                    if amt > 0:
                        entries.append({"type": "milestone", "kind": "gold", "label": f"获得银币：+{amt} G"})

    walk(ast, active_conds)
    return dedupe_blacks(entries)


def pull(sid, source_key, cond=None):
    sc = scenes_by_id[sid]
    ast = parse_tree(get_source_cmds(sc, source_key))
    return extract_entries_from_ast(sc, ast, cond_match=cond)


def collect_town_chatter(scene_ids, exclude_texts=None):
    """Collect ambient NPC dialogues (excluding shops/inns/empty/already-in-main-beats) for a chapter's towns."""
    exclude_texts = exclude_texts or set()
    towns = []
    for sid in scene_ids:
        sc = scenes_by_id[sid]
        lines = []
        seen_texts = set(exclude_texts)
        for n in sc["npcs"]:
            ast = parse_tree(n["interact_commands"])
            def grab(nodes):
                res = []
                for nd in nodes:
                    if nd["type"] == "if":
                        res.extend(grab(nd["then"]))
                        res.extend(grab(nd["else"]))
                    else:
                        c = nd["cmd"]
                        if c[0] == "say" and len(c) >= 3:
                            res.append(c)
                return res
            says = grab(ast)
            for s in says:
                txt = (s[2] or "").strip()
                if not txt:
                    continue
                if any(k in txt for k in ("出售上好的", "欢迎光临", "住宿一晚", "买些武器防身", "买些防具防身", "一夜过去", "老板不在，免费住宿")):
                    continue
                item = resolve_say(sc, s[1], txt)
                key = item["text"]
                if key in seen_texts:
                    continue
                seen_texts.add(key)
                lines.append(item)
        if lines:
            towns.append({
                "sceneId": sid,
                "sceneName": SCENE_NAMES.get(sid, f"Scene #{sid}"),
                "lines": lines,
            })
    return towns


# ==============================================================================
# CURATED CHRONOLOGICAL CHAPTERS & BEATS (100% VERBATIM FROM ORIGINAL BYTECODE)
# ==============================================================================
CHAPTER_SPECS = [
    {
        "id": "ch0",
        "num": "序章",
        "title": "英雄的远征",
        "subtitle": "七彩宝石飞散、阿达孤身赴险失踪，阿凯与丽莎自彩虹城堡启程",
        "gemColor": "#f4c95d",
        "gemLabel": "彩虹传说启幕",
        "summary": "神灵筑于亚辛大陆天空的彩虹城堡突发异变，七颗彩虹宝石散落人间。护卫军首领阿达奉命下界追查蓝宝石，却在萨班帝都遭遇魔界黑暗四魔神之一索蒙而重伤失踪。两个月后，弟弟阿凯从噩梦中惊醒，决意寻兄并集齐宝石，在青梅竹马魔法师丽莎的坚持下结伴踏上征程。",
        "townScenes": [1003, 1004],
        "beats": [
            {
                "id": "ch0-b1",
                "title": "开场传说 · 七彩宝石飞散与阿达领命",
                "sceneId": 104,
                "location": "彩虹城堡（开场动画 SC100–SC104）",
                "tags": ["开场动画", "世界观"],
                "sources": [
                    (100, "enter", None),
                    (101, "enter", None),
                    (102, "enter", None),
                    (103, "enter", None),
                    (104, "enter", None),
                ],
            },
            {
                "id": "ch0-b2",
                "title": "序章启幕 · 阿达独闯萨班帝都王宫",
                "sceneId": 1001,
                "location": "萨班帝都（序章操控阿达 Lv20）",
                "tags": ["序章", "首战"],
                "sources": [
                    (1001, "enter", "!event[67]"),
                    (1001, "tz#0", None),
                    (1001, "tz#1", "!event[11]"),
                ],
            },
            {
                "id": "ch0-b3",
                "title": "宿命初遇 · 黑暗魔神索蒙与阿达失踪",
                "sceneId": 1001,
                "location": "萨班帝都王宫前",
                "tags": ["核心伏笔", "剧情必败战"],
                "sources": [
                    (1001, "tz#2", None),
                ],
            },
            {
                "id": "ch0-b4",
                "title": "噩梦惊醒 · 两个月后的彩虹城堡",
                "sceneId": 1003,
                "location": "彩虹城堡 · 阿凯家",
                "tags": ["主角登场"],
                "sources": [
                    (1002, "enter", "!event[12]"),
                    (1003, "enter", "!event[14]"),
                ],
            },
            {
                "id": "ch0-b5",
                "title": "王宫请命 · 继承哥哥的使命",
                "sceneId": 1003,
                "location": "彩虹城堡 · 王宫大殿",
                "tags": ["主线领命"],
                "sources": [
                    (1003, "tz#2", "!event[15]"),
                    (1003, "tz#3", "!event[16]"),
                ],
            },
            {
                "id": "ch0-b6",
                "title": "青梅竹马 · 魔法师丽莎入队",
                "sceneId": 1003,
                "location": "彩虹城堡 · 丽莎家",
                "tags": ["同伴入队"],
                "sources": [
                    (1003, "npc#11", None),
                ],
            },
        ],
    },
    {
        "id": "ch1",
        "num": "第一章",
        "title": "内乱的东亚大陆",
        "subtitle": "突破山谷封锁、结识雷曼与艾亚，先后夺回【黄宝石】与【绿宝石】",
        "gemColor": "#34c77b",
        "gemLabel": "黄宝石 · 绿宝石",
        "summary": "穿过彩虹传送阵，阿凯与丽莎来到陷入内乱的东亚大陆。他们在亚古太村帮猎人切亚采得百灵树油从而借道太和古城；接受国王委托后与战士雷曼并肩攻上强盗塔击败扎鲁夺回印章，赢得第一颗「黄宝石」。随后二人深入南端布兰卡村调查孩童失踪案，得精灵弓箭手艾亚相助并携封魔瓶击败女巫，获孩童赠予「绿宝石」。",
        "townScenes": [1007, 1012, 1013, 1019, 1020],
        "beats": [
            {
                "id": "ch1-b1",
                "title": "初踏亚辛 · 封锁的山谷与亚古太村猎人切亚",
                "sceneId": 1007,
                "location": "东亚大地图 → 亚古太村",
                "tags": ["章节开幕"],
                "sources": [
                    (1006, "enter", "!event[68]"),
                    (1006, "npc#2", None),
                    (1007, "tz#1", "!event[17]"),
                ],
            },
            {
                "id": "ch1-b2",
                "title": "百灵树林 · 战胜森林守护者取百灵树油",
                "sceneId": 1009,
                "location": "百灵树林深处 → 返回亚古太村",
                "tags": ["Boss战"],
                "sources": [
                    (1009, "tz#1", "!event[23]"),
                    (1009, "npc#2", "!event[20]"),
                    (1007, "npc#9", "!event[21]"),
                ],
            },
            {
                "id": "ch1-b3",
                "title": "太和古城 · 国王委托夺回印章",
                "sceneId": 1012,
                "location": "太和古城王宫",
                "tags": ["黄宝石线"],
                "sources": [
                    (1012, "tz#1", "!event[25]"),
                ],
            },
            {
                "id": "ch1-b4",
                "title": "金雷克村 · 太和战士雷曼加入队伍",
                "sceneId": 1013,
                "location": "金雷克村",
                "tags": ["同伴入队"],
                "sources": [
                    (1013, "npc#9", "event[25]"),
                ],
            },
            {
                "id": "ch1-b5",
                "title": "强盗塔顶 · 激战强盗头扎鲁夺回印章",
                "sceneId": 1016,
                "location": "东亚强盗塔顶层",
                "tags": ["Boss战"],
                "sources": [
                    (1016, "tz#1", "!event[72]"),
                    (1016, "npc#1", "!event[30]"),
                ],
            },
            {
                "id": "ch1-b6",
                "title": "凯旋太和 · 获赠【黄宝石】与精灵徽章",
                "sceneId": 1012,
                "location": "太和古城王宫",
                "tags": ["获得黄宝石"],
                "sources": [
                    (1012, "npc#9", "event[30]"),
                ],
            },
            {
                "id": "ch1-b7",
                "title": "布兰卡村 · 村口误袭与孩童神秘失踪案",
                "sceneId": 1019,
                "location": "东亚南端大地图 → 布兰卡村",
                "tags": ["绿宝石线"],
                "sources": [
                    (1017, "tz#6", "!event[73]"),
                    (1019, "tz#1", "!event[32]"),
                ],
            },
            {
                "id": "ch1-b8",
                "title": "精灵之村 · 弓箭手艾亚入队与封魔瓶",
                "sceneId": 1020,
                "location": "精灵之村",
                "tags": ["同伴入队", "四人集齐"],
                "sources": [
                    (1020, "tz#1", "!event[33]"),
                ],
            },
            {
                "id": "ch1-b9",
                "title": "女巫森林 · 封魔瓶破女巫魔咒救出孩童",
                "sceneId": 1023,
                "location": "女巫森林深处",
                "tags": ["Boss战"],
                "sources": [
                    (1023, "tz#1", "!event[33]"),
                    (1023, "tz#1", "event[33]&!event[37]"),
                ],
            },
            {
                "id": "ch1-b10",
                "title": "海边的漂亮石头 · 获赠【绿宝石】并回归神坛",
                "sceneId": 1019,
                "location": "布兰卡村 → 彩虹城堡神坛",
                "tags": ["获得绿宝石", "章节完结"],
                "sources": [
                    (1019, "npc#11", "event[37]"),
                    (1019, "npc#12", "event[37]"),
                    (1003, "tz#5", "event[38]&!event[47]"),
                ],
            },
        ],
    },
    {
        "id": "ch2",
        "num": "第二章",
        "title": "战乱的西北大陆",
        "subtitle": "调停索比伊与安多鲁两国战火，揭开魔将操控阴谋，赢得【紫宝石】与【红宝石】",
        "gemColor": "#9b5de5",
        "gemLabel": "紫宝石 · 红宝石",
        "summary": "放回两颗宝石后，西北大陆传送阵开启。原本和平共处的森林王国索比伊与北方强国安多鲁突发战乱。四人击退攻打恩多尔村的敌军、过安索之桥击败心怀愧疚的安多鲁将军后，发现安多鲁国王实则中了魔界诅咒。众人经城中暗道登上心灵魔塔击败魔将巴拉姆夺得「紫宝石」与心灵镜子，唤醒国王签署和平宣言，最终以荣誉勋章向索比伊道具商换取「红宝石」。",
        "townScenes": [1028, 1029, 1030, 1031],
        "beats": [
            {
                "id": "ch2-b1",
                "title": "烽烟初起 · 救援遭袭的恩多尔村",
                "sceneId": 1027,
                "location": "西北大地图 · 恩多尔村口",
                "tags": ["章节开幕", "战斗"],
                "sources": [
                    (1027, "enter", "!event[69]"),
                    (1027, "tz#6", "!event[49]"),
                    (1027, "tz#10", "!event[75]"),
                ],
            },
            {
                "id": "ch2-b2",
                "title": "森林王都索比伊 · 国王托付和平使命",
                "sceneId": 1029,
                "location": "索比伊城王宫 & 道具店",
                "tags": ["红宝石线索"],
                "sources": [
                    (1029, "tz#1", "!event[50]"),
                    (1029, "npc#15", "!event[58]"),
                ],
            },
            {
                "id": "ch2-b3",
                "title": "强渡安索之桥 · 连破边境军与安多鲁将军",
                "sceneId": 1027,
                "location": "西北大地图 · 安索之桥 → 安多鲁前线",
                "tags": ["Boss战"],
                "sources": [
                    (1027, "tz#7", "!event[50]"),
                    (1027, "tz#11", "!event[76]"),
                    (1027, "tz#4", "!event[77]"),
                ],
            },
            {
                "id": "ch2-b4",
                "title": "失心王城 · 被邪恶诅咒操控的安多鲁国王",
                "sceneId": 1031,
                "location": "安多鲁王城",
                "tags": ["阴谋浮现"],
                "sources": [
                    (1031, "npc#14", "!event[56]"),
                    (1031, "npc#15", "!event[57]"),
                ],
            },
            {
                "id": "ch2-b5",
                "title": "心灵魔塔顶 · 决战魔将巴拉姆夺【紫宝石】",
                "sceneId": 1035,
                "location": "心灵之塔顶层",
                "tags": ["Boss战", "获得紫宝石"],
                "sources": [
                    (1035, "tz#1", "!event[55]"),
                    (1035, "npc#2", "!event[56]"),
                ],
            },
            {
                "id": "ch2-b6",
                "title": "心灵镜子破咒 · 两国重归和平",
                "sceneId": 1031,
                "location": "安多鲁王宫大殿",
                "tags": ["和平宣言"],
                "sources": [
                    (1031, "tz#2", "event[56]&!event[57]"),
                ],
            },
            {
                "id": "ch2-b7",
                "title": "荣誉勋章换珍宝 · 获得【红宝石】并开启西南传送",
                "sceneId": 1029,
                "location": "索比伊城 → 彩虹城堡神坛",
                "tags": ["获得红宝石", "章节完结"],
                "sources": [
                    (1029, "npc#25", "event[57]&!event[58]"),
                    (1029, "npc#15", "event[58]&!event[59]"),
                    (1003, "tz#7", "event[59]&!event[60]"),
                ],
            },
        ],
    },
    {
        "id": "ch3",
        "num": "第三章",
        "title": "谜的西南大陆",
        "subtitle": "空城萨班帝都、破除迪奥斯封印、夺【橙宝石】与神秘人暗留的【靛宝石】，后院起火！",
        "gemColor": "#f58231",
        "gemLabel": "橙宝石 · 靛宝石 · 神坛遭劫",
        "summary": "西南大陆竟空无一人——阿凯认出萨班帝都正是梦中哥哥出事之处。隐居贤者道出全大陆居民遭魔幻塔魔将迪奥斯诅咒封印的真相。击败迪奥斯解放萨班帝都后，众人从西北神秘山洞夺得「橙宝石」与银铁矿石，并在遗忘之村锻斧修桥，于枯井中拾获神秘人（暗中护航的阿达）留下的「靛宝石」。不料返回彩虹城堡时，晴天霹雳降临——黑暗将军趁机劫走了已归位神坛的四颗宝石！",
        "townScenes": [1055, 1057],
        "beats": [
            {
                "id": "ch3-b1",
                "title": "死寂空城 · 阿凯认出噩梦中的萨班帝都",
                "sceneId": 1041,
                "location": "西南大地图 → 封印中的萨班帝都",
                "tags": ["章节开幕", "阿达线索"],
                "sources": [
                    (1040, "enter", "!event[70]"),
                    (1041, "tz#2", "!event[79]"),
                ],
            },
            {
                "id": "ch3-b2",
                "title": "隐居贤者 · 揭秘迪奥斯诅咒封印",
                "sceneId": 1044,
                "location": "西南山间贤者小屋",
                "tags": ["剧情指引"],
                "sources": [
                    (1044, "npc#2", "!event[80]"),
                ],
            },
            {
                "id": "ch3-b3",
                "title": "魔幻塔顶 · 击败迪奥斯解放西南大陆",
                "sceneId": 1048,
                "location": "魔幻塔顶层",
                "tags": ["Boss战", "阿达暗线"],
                "sources": [
                    (1048, "tz#1", "!event[88]"),
                    (1048, "npc#3", "!event[87]"),
                ],
            },
            {
                "id": "ch3-b4",
                "title": "苏醒的萨班帝都 · 国王忏悔与山洞情报",
                "sceneId": 1055,
                "location": "解放后的萨班帝都王宫",
                "tags": ["蓝宝石去向"],
                "sources": [
                    (1055, "tz#2", "!event[91]"),
                ],
            },
            {
                "id": "ch3-b5",
                "title": "西北神秘山洞 · 击败守卫获【橙宝石】与矿石",
                "sceneId": 1052,
                "location": "萨班西北神秘山洞深处",
                "tags": ["Boss战", "获得橙宝石"],
                "sources": [
                    (1052, "tz#1", "!event[115]"),
                    (1052, "npc#2", "!event[97]"),
                ],
            },
            {
                "id": "ch3-b6",
                "title": "遗忘之村 · 锻斧修桥与神秘人留下的【靛宝石】",
                "sceneId": 1057,
                "location": "北方遗忘之村",
                "tags": ["获得靛宝石", "阿达暗助"],
                "sources": [
                    (1057, "npc#9", "event[97]&!event[98]"),
                    (1057, "npc#11", "event[98]&!event[99]"),
                    (1057, "npc#12", None),
                    (1057, "tz#1", "!event[100]"),
                ],
            },
            {
                "id": "ch3-b7",
                "title": "惊天变故 · 彩虹城堡神坛四颗宝石遭劫！",
                "sceneId": 1003,
                "location": "彩虹城堡神坛 & 王宫",
                "tags": ["剧情大转折", "终局开启"],
                "sources": [
                    (1003, "tz#9", "event[100]&!event[101]"),
                    (1003, "npc#10", "event[101]"),
                    (1003, "npc#24", "event[101]"),
                ],
            },
        ],
    },
    {
        "id": "ch4",
        "num": "第四章 · 终章",
        "title": "决战中心大陆与阿达归来",
        "subtitle": "连破四暗影祭坛、破解幻天塔迷宫决战魔神索蒙夺【蓝宝石】，兄弟重逢共赴魔界",
        "gemColor": "#00bbf9",
        "gemLabel": "夺回四宝石 · 蓝宝石 · 完结",
        "summary": "众人踏入决战之地中心大陆，在四大黑暗祭坛逐一斩杀黑暗骑士、黑暗将军、黑暗祭司、黑暗精灵王，夺回被劫的四颗宝石。在免费驿站贤者「上上下下左左上」的口诀指引下，四人突破无尽迷宫幻天塔，击败最终 Boss 黑暗魔神索蒙赢得最后一片拼图「蓝宝石」。索蒙临败抛出「改造人类计划」伏笔，阿凯决意孤身远赴魔界追查，失踪已久的哥哥阿达在终章现身，与弟弟并肩踏上续作《魔界双星篇》的征途。",
        "townScenes": [1064],
        "beats": [
            {
                "id": "ch4-b1",
                "title": "决战之地 · 中心大陆免费驿站与贤者试炼",
                "sceneId": 1064,
                "location": "中心大陆 → 免费驿站",
                "tags": ["终章开幕"],
                "sources": [
                    (1059, "enter", "!event[71]"),
                    (1064, "npc#3", "!event[102]|!event[103]|!event[104]|!event[105]"),
                    (1064, "npc#4", None),
                ],
            },
            {
                "id": "ch4-b2",
                "title": "四大黑暗祭坛 · 逐一击破护法夺回四颗宝石",
                "sceneId": 1060,
                "location": "中心大陆 · 黑暗祭坛 1~4（SC1060–1063）",
                "tags": ["四连Boss战", "夺回黄/红/紫/绿宝石"],
                "sources": [
                    (1060, "npc#1", "!event[102]"),
                    (1061, "npc#1", "!event[103]"),
                    (1062, "npc#1", "!event[104]"),
                    (1063, "npc#1", "!event[105]"),
                ],
            },
            {
                "id": "ch4-b3",
                "title": "迷宫真言 · 贤者揭晓「上上下下左左上」",
                "sceneId": 1064,
                "location": "中心大陆 · 免费驿站",
                "tags": ["幻天塔解法"],
                "sources": [
                    (1064, "npc#3", "event[102]&event[103]&event[104]&event[105]&!event[106]"),
                ],
            },
            {
                "id": "ch4-b4",
                "title": "幻天塔守卫层 · 突破暗夜守卫获四神兵器",
                "sceneId": 1072,
                "location": "幻天塔 · 守卫层（SC1072）",
                "tags": ["最终迷宫", "强敌战"],
                "sources": [
                    (1072, "tz#4", "!event[144]"),
                ],
            },
            {
                "id": "ch4-b5",
                "title": "幻天塔顶中央大殿 · 终极决战黑暗魔神索蒙",
                "sceneId": 1073,
                "location": "幻天塔顶 · 中央大殿",
                "tags": ["最终Boss", "获得蓝宝石", "续作伏笔"],
                "sources": [
                    (1073, "tz#1", "!event[132]"),
                ],
            },
            {
                "id": "ch4-b6",
                "title": "大结局 · 七宝石重聚、阿达现身与制作人员名单",
                "sceneId": 1077,
                "location": "幻天塔外（SC1077 完结演出）",
                "tags": ["真结局", "兄弟重逢", "Staff字幕"],
                "sources": [
                    (1077, "enter", "event[132]"),
                    (1077, "enter", "TOP_UNCOND"),
                ],
            },
        ],
    },
    {
        "id": "side",
        "num": "支线与彩蛋",
        "title": "三大藏宝图、策划者密室与神界守护神",
        "subtitle": "2006 年原汁原味的隐藏任务链、时代热梗「疯狂的馒头」与开发者终极彩蛋房",
        "gemColor": "#ef476f",
        "gemLabel": "全隐藏内容 100% 收录",
        "summary": "除主线外，原作埋藏了 5 条极具魅力的支线与彩蛋：贯穿三块大陆的三张藏宝图任务链（含 2006 年网络热梗「一个馒头引发的血案」致敬、解救被变成黑猫的萨班卫兵队长）、幻天塔逆向迷宫隐藏房间与「策划者」对话赢取全游毕业神装，以及远古神殿中通往神界大门的彩蛋级 Boss「亚辛守护神」。",
        "townScenes": [],
        "beats": [
            {
                "id": "side-b1",
                "title": "藏宝图一 · 精灵鲜花奇缘（东亚藏宝洞）",
                "sceneId": 1013,
                "location": "布兰卡村 → 太和古城后花园 → 金雷克村 → 东亚藏宝洞",
                "tags": ["支线任务", "藏宝图一"],
                "sources": [
                    (1019, "npc#20", "!event[134]"),
                    (1012, "npc#14", "event[134]&!event[135]"),
                    (1013, "npc#21", "event[135]&!event[45]"),
                    (1013, "npc#21", "event[45]"),
                    (1025, "npc#4", "!event[44]"),
                ],
            },
            {
                "id": "side-b2",
                "title": "藏宝图二 · 疯狂的馒头（2006 时代热梗！）",
                "sceneId": 1030,
                "location": "古鲁村暗道 → 索比伊城水井旁 → 古鲁村 → 西北藏宝洞",
                "tags": ["支线任务", "2006名梗", "藏宝图二"],
                "sources": [
                    (1030, "npc#18", "!event[136]"),
                    (1029, "npc#23", "!event[136]"),
                    (1029, "npc#23", "event[136]&!event[137]"),
                    (1030, "npc#18", "event[137]&!event[138]"),
                    (1037, "npc#1", "!event[63]"),
                ],
            },
            {
                "id": "side-b3",
                "title": "藏宝图三 · 黑猫诅咒与失踪的萨班卫兵队长",
                "sceneId": 1055,
                "location": "遗忘之村 → 第一章精灵村 → 萨班帝都秘屋",
                "tags": ["跨大陆支线", "藏宝图三"],
                "sources": [
                    (1057, "npc#17", "!event[139]"),
                    (1020, "npc#4", "event[139]&!event[140]"),
                    (1055, "npc#23", "!event[140]"),
                    (1055, "npc#23", "event[140]&!event[141]"),
                    (1055, "npc#11", "event[141]"),
                ],
            },
            {
                "id": "side-b4",
                "title": "幻天塔隐藏密室 · 对话开发者「策划者」（毕业神装）",
                "sceneId": 1075,
                "location": "幻天塔 SC1072 改走「下 → 上 → 右」→ 隐藏室 SC1075",
                "tags": ["终极彩蛋", "开发者房间", "毕业神装"],
                "sources": [
                    (1075, "tz#1", "!event[145]"),
                    (1075, "npc#1", "!event[133]"),
                    (1075, "npc#1", "event[133]"),
                ],
            },
            {
                "id": "side-b5",
                "title": "远古神殿 · 彩蛋 Boss「亚辛守护神」",
                "sceneId": 1017,
                "location": "东亚/西南远古神殿入口（SC1017 / SC1040）",
                "tags": ["隐藏神殿", "世界观伏笔"],
                "sources": [
                    (1017, "tz#7", None),
                ],
            },
        ],
    },
]


def count_items(entries):
    say_c = 0
    fight_c = 0
    for it in entries:
        t = it["type"]
        if t in ("say", "black"):
            say_c += 1
        elif t == "fight":
            fight_c += 1
        elif t == "branch":
            s2, f2 = count_items(it["items"])
            say_c += s2
            fight_c += f2
    return say_c, fight_c


compiled_chapters = []
total_beats = 0
total_lines = 0
total_fights = 0
total_town_lines = 0

def collect_all_beat_texts(entries, out_set):
    for it in entries:
        if it["type"] == "say":
            out_set.add(it["text"])
        elif it["type"] == "branch":
            collect_all_beat_texts(it["items"], out_set)


# First pass: compile all beats so we know every dialogue line used in main/side beats
all_beat_texts = set()
compiled_raw = []
for spec in CHAPTER_SPECS:
    beats_out = []
    ch_lines = 0
    ch_fights = 0
    for b in spec["beats"]:
        items = []
        for sid, src_key, cond in b["sources"]:
            items.extend(pull(sid, src_key, cond))
        items = merge_narration_and_credits(items)
        collect_all_beat_texts(items, all_beat_texts)
        s_cnt, f_cnt = count_items(items)
        ch_lines += s_cnt
        ch_fights += f_cnt
        beats_out.append({
            "id": b["id"],
            "title": b["title"],
            "sceneId": b["sceneId"],
            "sceneName": SCENE_NAMES.get(b["sceneId"], f"Scene #{b['sceneId']}"),
            "location": b["location"],
            "tags": b["tags"],
            "lineCount": s_cnt,
            "fightCount": f_cnt,
            "entries": items,
        })
    compiled_raw.append((spec, beats_out, ch_lines, ch_fights))

for spec, beats_out, ch_lines, ch_fights in compiled_raw:
    town_chatter = collect_town_chatter(spec["townScenes"], exclude_texts=all_beat_texts)
    t_lines = sum(len(t["lines"]) for t in town_chatter)
    total_beats += len(beats_out)
    total_lines += ch_lines
    total_fights += ch_fights
    total_town_lines += t_lines

    compiled_chapters.append({
        "id": spec["id"],
        "num": spec["num"],
        "title": spec["title"],
        "subtitle": spec["subtitle"],
        "gemColor": spec["gemColor"],
        "gemLabel": spec["gemLabel"],
        "summary": spec["summary"],
        "beatCount": len(beats_out),
        "lineCount": ch_lines,
        "fightCount": ch_fights,
        "townLineCount": t_lines,
        "beats": beats_out,
        "townChatter": town_chatter,
    })

out_json_path = "cindy-plugin/data/story_chapters.json"
payload = {
    "version": "1.3.0",
    "stats": {
        "chapters": len(compiled_chapters),
        "beats": total_beats,
        "mainLines": total_lines,
        "fights": total_fights,
        "townLines": total_town_lines,
    },
    "chapters": compiled_chapters,
}
json.dump(payload, open(out_json_path, "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))

# ==============================================================================
# ALSO EXPORT HUMAN-READABLE MARKDOWN SCREENPLAY: docs/05_story_script_by_chapter.md
# ==============================================================================
def fmt_md_text(s):
    s = re.sub(r"\\b(.*?)\\c", r"**\1**", s)
    s = s.replace("\\b", "").replace("\\c", "")
    return s.strip()


def render_entries_md(entries, indent=""):
    lines = []
    for it in entries:
        t = it["type"]
        if t == "black":
            if it.get("isTitle"):
                lines.append(f"{indent}> 🎬 **【幕标】{fmt_md_text(it['text'])}**")
            else:
                paras = it.get("paragraphs") or [it["text"]]
                for p in paras:
                    lines.append(f"{indent}> *{fmt_md_text(p)}*")
        elif t == "credits":
            lines.append(f"{indent}> 🎞️ **制作人员名单**：")
            for cl in it.get("lines") or []:
                lines.append(f"{indent}> - {cl}")
        elif t == "say":
            txt = fmt_md_text(it["text"])
            lines.append(f"{indent}- **{it['speaker']}**：「{txt}」")
        elif t == "choose":
            opts = " / ".join(f"`{o}`" for o in it["options"])
            pr = f"{it['prompt']} → " if it.get("prompt") else ""
            lines.append(f"{indent}- 🔀 **玩家选项**：{pr}{opts}")
        elif t == "fight":
            es = " + ".join(f"{e['name']}(HP {e['hp']}, ATK {e['atk']})" for e in it["enemies"])
            flags = []
            if not it["loseGO"]:
                flags.append("战败不GameOver")
            if not it["canRun"]:
                flags.append("不可逃跑")
            fnote = f"（{'、'.join(flags)}）" if flags else ""
            drops = [f"{d['name']}({d['chance']}%)" for e in it["enemies"] for d in (e.get("drops") or [])]
            dnote = f" · 掉落：`{'` / `'.join(drops)}`" if drops else ""
            lines.append(f"{indent}- ⚔️ **剧情战斗**：{es}{fnote}{dnote}")
        elif t == "milestone":
            icon = {"join": "🤝", "gem": "💎", "item": "🎒", "gold": "🪙"}.get(it["kind"], "✨")
            lines.append(f"{indent}- {icon} **{it['label']}**")
        elif t == "branch":
            lines.append(f"{indent}- ↳ *{it['label']}*：")
            lines.extend(render_entries_md(it["items"], indent + "  "))
    return lines


md = [
    "# 《彩虹城堡1·七彩宝石篇》全章节完整游玩剧本（按时间线整理）",
    "",
    f"> 由 `tools/build_story_chapters.py` 从原版 82 个 `scene/*.sce` 字节码 100% 原文编译生成。",
    f"> 共收录 **{len(compiled_chapters)} 个篇章**、**{total_beats} 个主/支线剧情节点**、**{total_lines} 条主支线台词与旁白**、**{total_fights} 场剧情战斗**，另附 **{total_town_lines} 条城镇 NPC 风物对白**。",
    "",
    "---",
    "",
]

for ch in compiled_chapters:
    md.append(f"## {ch['num']} · {ch['title']}（{ch['gemLabel']}）")
    md.append("")
    md.append(f"> {ch['summary']}")
    md.append("")
    for idx, b in enumerate(ch["beats"], 1):
        tags = " ".join(f"`{tg}`" for tg in b["tags"])
        md.append(f"### {idx}. {b['title']}")
        md.append(f"- **场景**：`SC{b['sceneId']}` {b['location']}　{tags}")
        md.append("")
        md.extend(render_entries_md(b["entries"]))
        md.append("")
    if ch["townChatter"]:
        md.append("<details>")
        md.append(f"<summary>🏘️ 本章城镇 NPC 风物闲聊（共 {ch['townLineCount']} 条，点击展开）</summary>")
        md.append("")
        for tw in ch["townChatter"]:
            md.append(f"#### SC{tw['sceneId']} · {tw['sceneName']}")
            for ln in tw["lines"]:
                md.append(f"- **{ln['speaker']}**：「{fmt_md_text(ln['text'])}」")
            md.append("")
        md.append("</details>")
        md.append("")
    md.append("---")
    md.append("")

md_path = "docs/05_story_script_by_chapter.md"
open(md_path, "w", encoding="utf-8").write("\n".join(md))

print(f"Compiled {out_json_path} ({os.path.getsize(out_json_path)} bytes)")
print(f"Exported {md_path} ({os.path.getsize(md_path)} bytes)")
print(f"Summary: {len(compiled_chapters)} chapters, {total_beats} beats, {total_lines} story lines, {total_fights} battles, {total_town_lines} town NPC lines")
for ch in compiled_chapters:
    print(f"  - [{ch['id']}] {ch['num']} {ch['title']}: {ch['beatCount']} beats, {ch['lineCount']} lines, {ch['fightCount']} fights, {ch['townLineCount']} town lines")
