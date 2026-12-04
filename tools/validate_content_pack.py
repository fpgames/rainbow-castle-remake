#!/usr/bin/env python3
"""
Validate any RainbowEngine ContentPack directory (e.g. content/rc1) for structural
and cross-reference integrity. Safe for both humans and AI pipelines (exit 0 = PASS).
"""
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PACK_DIR = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "content", "rc1")

errors = []
warnings = []

def load(name):
    p = os.path.join(PACK_DIR, name)
    if not os.path.exists(p):
        errors.append(f"Missing required file: {name}")
        return None
    return json.load(open(p, encoding="utf-8"))

manifest = load("manifest.json")
rules = load("rules.json")
actors_doc = load("actors.json")
items_doc = load("items.json")
learn_doc = load("learn_table.json")
maps_doc = load("maps.json")
scenes_doc = load("scenes.json")
flags_doc = load("flags.json")

if errors:
    for e in errors:
        print("ERROR:", e)
    sys.exit(1)

actors = {a["id"]: a for a in actors_doc["actors"]}
items = {i["id"]: i for i in items_doc["items"]}
maps = {m["id"]: m for m in maps_doc["maps"]}
scenes = {s["id"]: s for s in scenes_doc["scenes"]}
flags = {f["id"]: f for f in flags_doc["flags"]}

# 1. Validate maps array lengths
for mid, m in maps.items():
    expected = m["width"] * m["height"]
    if len(m["ground"]) != expected:
        errors.append(f"Map {mid}: ground len {len(m['ground'])} != {expected}")
    if len(m["collision"]) != expected:
        errors.append(f"Map {mid}: collision len {len(m['collision'])} != {expected}")

# 2. Validate learn_table references
for cls_id, entries in learn_doc["learnTable"].items():
    for e in entries:
        if e["skillId"] not in items:
            errors.append(f"LearnTable class {cls_id}: missing skill itemId {e['skillId']}")

# 3. Validate scenes, encounters, portals, fights, items, event flags
ev_re = re.compile(r"event\[(\d+)\]")
def check_cmds(cmds, ctx):
    for c in cmds:
        if not c:
            continue
        op = c[0]
        if op == "if" and len(c) > 1:
            for m in ev_re.finditer(c[1]):
                eid = int(m.group(1))
                if eid not in flags:
                    errors.append(f"{ctx}: if references missing event[{eid}]")
        elif op in ("trigger", "clearevent") and len(c) > 1:
            eid = int(c[1])
            if eid not in flags:
                errors.append(f"{ctx}: {op} references missing event[{eid}]")
        elif op == "scene" and len(c) >= 4:
            tsid, tx, ty = int(c[1]), int(c[2]), int(c[3])
            if tsid not in scenes:
                errors.append(f"{ctx}: scene portal targets missing SC{tsid}")
            else:
                tm = maps.get(scenes[tsid]["mapId"])
                if tm and not (0 <= tx < tm["width"] and 0 <= ty < tm["height"]):
                    warnings.append(f"{ctx}: portal to SC{tsid} ({tx},{ty}) outside map {tm['width']}x{tm['height']}")
        elif op == "fight" and len(c) >= 5:
            cnt = int(c[4])
            for raw_eid in c[5:5 + cnt]:
                eid = int(raw_eid)
                if eid not in actors:
                    errors.append(f"{ctx}: fight references missing actor {eid}")
        elif op in ("item", "aitem", "ritem") and len(c) >= 2:
            iid = int(c[1])
            if iid not in items:
                errors.append(f"{ctx}: {op} references missing item {iid}")
        elif op in ("aplayer", "rplayer") and len(c) >= 2:
            pid = int(c[1])
            if pid not in actors:
                errors.append(f"{ctx}: {op} references missing actor {pid}")

for sid, sc in scenes.items():
    if sc["mapId"] not in maps:
        errors.append(f"SC{sid}: missing mapId {sc['mapId']}")
    enc_table = sc.get("encounterTable") or {}
    for enc in (enc_table.get("entries") or []):
        eid = enc["enemyId"]
        if eid not in actors:
            errors.append(f"SC{sid}: encounter references missing actor {eid}")
    check_cmds(sc["enterCommands"], f"SC{sid}.enter")
    for idx, tz in enumerate(sc["triggerZones"]):
        check_cmds(tz["commands"], f"SC{sid}.tz#{idx}")
    for n in sc["npcs"]:
        check_cmds(n["interactCommands"], f"SC{sid}.npc#{n['id']}")

for fid, f in flags.items():
    check_cmds(f["commands"], f"flag[{fid}]")

print(f"Validated ContentPack: {manifest['packId']} ({manifest['title']} v{manifest['version']})")
print(f"  Actors: {len(actors)} | Items/Skills: {len(items)} | Maps: {len(maps)} | Scenes: {len(scenes)} | Flags: {len(flags)}")
print(f"  Errors: {len(errors)} | Warnings: {len(warnings)}")
for w in warnings[:10]:
    print("  WARN:", w)
for e in errors[:20]:
    print("  ERR :", e)

sys.exit(1 if errors else 0)
