#!/usr/bin/env python3
"""Inspect scene graph, scene names/clues, and story events."""
import json
from collections import defaultdict

props = {x["id"]: x for x in json.load(open("extracted/data/properties.json", encoding="utf-8"))}
items = {x["id"]: x for x in json.load(open("extracted/data/items.json", encoding="utf-8"))}
events = json.load(open("extracted/story/events.json", encoding="utf-8"))
scenes = json.load(open("extracted/story/scenes.json", encoding="utf-8"))
maps = {x["mapdata_id"]: x for x in json.load(open("extracted/maps/maps_summary.json", encoding="utf-8"))}

def summarize_cmds(cmds):
    out = []
    for c in cmds or []:
        if not c:
            continue
        op = c[0]
        if op in ("scene", "black", "info", "fight", "trigger", "aplayer", "dplayer", "fplayer", "jplayer", "stage", "psound"):
            out.append(" ".join(c))
        elif op == "item":
            iid = int(c[1])
            nm = items[iid]["name"] if iid in items else str(iid)
            out.append(f"item {iid}({nm}) {c[2]}")
        elif op == "say":
            out.append(f"say({c[1]}): {c[2][:40]}")
        elif op == "choose":
            out.append(f"choose({c[1]}): {c[2][:30]} [{c[3]}]")
    return out

print("=== KEY EVENTS (non-empty commands) ===")
for ev in events:
    if ev["commands"]:
        s = summarize_cmds(ev["commands"])
        print(f"EV {ev['id']:3d} (rep={int(ev['repeatable'])}, init={int(ev['init_state'])}): " + " | ".join(s[:6]) + (" ..." if len(s) > 6 else ""))

print("\n=== ALL 82 SCENES OVERVIEW ===")
for sc in scenes:
    sid = sc["scene_id"]
    m = maps[sc["mapdata_id"]]
    # Find audio, scene transitions, key NPCs, encounters
    links = set()
    audios = set()
    blacks = []
    chests = []
    fights = []
    def walk(cmds):
        for c in cmds or []:
            if not c: continue
            if c[0] == "scene": links.add(int(c[1]))
            elif c[0] == "psound": audios.add(c[1])
            elif c[0] == "black": blacks.append(" ".join(c[2:]))
            elif c[0] == "fight":
                cnt = int(c[4])
                es = [props[int(x)]["name"] for x in c[5:5+cnt] if int(x) in props]
                fights.append(",".join(es))
            elif c[0] == "item" and int(c[2]) > 0:
                iid = int(c[1])
                nm = items[iid]["name"] if iid in items else str(iid)
                chests.append(f"{nm}x{c[2]}")
            elif c[0] == "money" and int(c[1]) > 0:
                chests.append(f"{c[1]}G")
    walk(sc["enter_commands"])
    for tz in sc["trigger_zones"]: walk(tz["commands"])
    npc_names = []
    for npc in sc["npcs"]:
        walk(npc["interact_commands"])
        if npc["name"]:
            npc_names.append(npc["name"])
    enc_str = ""
    if sc["encounters"]:
        ms = [f"{props[x['enemy_id']]['name']}" for x in sc["encounters"]["monsters"] if x["enemy_id"] in props]
        enc_str = f"bg={sc['encounters']['default_bg_effect_id']} [{','.join(ms)}]"
    print(f"SC {sid:4d} | map={sc['mapdata_id']:2d}({m['width']:2d}x{m['height']:2d}) pic={sc['mappic_id']} save={int(sc['can_save'])} | bgm={list(audios)} | ->{sorted(links)} | npcs={npc_names[:6]} | fights={fights} | enc={enc_str}")
