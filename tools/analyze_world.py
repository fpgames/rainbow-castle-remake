#!/usr/bin/env python3
"""Analyze extracted properties, items, events, scenes, maps, and assets."""
import json
from collections import defaultdict

props = json.load(open("extracted/data/properties.json", encoding="utf-8"))
items = json.load(open("extracted/data/items.json", encoding="utf-8"))
events = json.load(open("extracted/story/events.json", encoding="utf-8"))
scenes = json.load(open("extracted/story/scenes.json", encoding="utf-8"))
maps = json.load(open("extracted/maps/maps_summary.json", encoding="utf-8"))
inv = json.load(open("extracted/assets/inventory.json", encoding="utf-8"))

item_by_id = {x["id"]: x for x in items}
prop_by_id = {x["id"]: x for x in props}
map_by_id = {x["mapdata_id"]: x for x in maps}

print("=== HEROES / PLAYABLE (class_id > 0) ===")
for p in props:
    if p["class_id"] and p["class_id"] > 0:
        sk = [f"{s}:{item_by_id[s]['name']}" if s in item_by_id else str(s) for s in p["skills_or_ai"]]
        print(f"ID={p['id']:2d} {p['name']} ({p['class_name']}) Lv={p['level']} HP={p['max_hp']} MP={p['max_mp']} ATK={p['atk']} DEF={p['def']} SPD={p['spd']} img=fighter/{p['fighter_img_id']}.png initSkills={sk}")

print(f"\n=== MONSTERS (class_id == 0): {sum(1 for p in props if not p['class_id'])} ===")
for p in props:
    if not p["class_id"]:
        ai = [f"{s}:{item_by_id[s]['name']}" if s in item_by_id else ("普攻" if s == 0 else str(s)) for s in p["skills_or_ai"]]
        dr = [f"{d['item_id']}:{item_by_id[d['item_id']]['name']}({d['chance_pct']}%)" if d['item_id'] in item_by_id else str(d) for d in p["drops"]]
        nm = p["name"] or "(空)"
        print(f"ID={p['id']:2d} {nm:10s} img={str(p['fighter_img_id']):>2s} Lv={str(p['level']):>2s} HP={str(p['max_hp']):>5s} MP={str(p['max_mp']):>3s} ATK={str(p['atk']):>3s} DEF={str(p['def']):>3s} SPD={str(p['spd']):>3s} EXP={str(p['exp_or_reward']):>5s} G={str(p['gold_reward']):>5s} AI={ai} drops={dr}")

# Scene graph & audio & shops & boss fights
scene_links = defaultdict(set)
scene_audio = defaultdict(set)
scene_fights = defaultdict(list)
scene_shops = defaultdict(list)
audio_usage = defaultdict(set)
item_usage = defaultdict(set)
all_opcodes = defaultdict(int)

def scan_cmds(cmds, ctx_label, scene_id=None):
    for cmd in cmds or []:
        if not cmd:
            continue
        op = cmd[0]
        all_opcodes[op] += 1
        if op == "scene" and len(cmd) >= 5:
            dst = int(cmd[1])
            if scene_id is not None:
                scene_links[scene_id].add((dst, int(cmd[2]), int(cmd[3]), int(cmd[4])))
        elif op == "psound" and len(cmd) >= 2:
            audio_usage[cmd[1]].add(ctx_label)
            if scene_id is not None:
                scene_audio[scene_id].add(cmd[1])
        elif op == "fight" and len(cmd) >= 5:
            can_run = cmd[1]
            lose_gameover = cmd[2]
            bg = cmd[3]
            cnt = int(cmd[4])
            enemies = [int(x) for x in cmd[5:5+cnt]]
            ename = [prop_by_id[e]["name"] if e in prop_by_id else str(e) for e in enemies]
            scene_fights[ctx_label].append({"can_run": can_run, "lose_go": lose_gameover, "bg": bg, "enemies": list(zip(enemies, ename))})
        elif op == "shop" and len(cmd) >= 2:
            mode = "buy" if cmd[1] == "0" else "sell"
            goods = [f"{int(x)}:{item_by_id[int(x)]['name']}" for x in cmd[2:] if int(x) in item_by_id]
            scene_shops[ctx_label].append((mode, goods))
        elif op == "item" and len(cmd) >= 3:
            item_usage[int(cmd[1])].add(ctx_label)

for ev in events:
    scan_cmds(ev["commands"], f"event_{ev['id']}")

for sc in scenes:
    sid = sc["scene_id"]
    scan_cmds(sc["enter_commands"], f"scene_{sid}_enter", sid)
    for idx, tz in enumerate(sc["trigger_zones"]):
        scan_cmds(tz["commands"], f"scene_{sid}_tz{idx}", sid)
    for npc in sc["npcs"]:
        scan_cmds(npc["interact_commands"], f"scene_{sid}_npc{npc['id']}({npc['name']})", sid)

print("\n=== ALL SCRIPT OPCODES USED ===")
for op, cnt in sorted(all_opcodes.items(), key=lambda x: -x[1]):
    print(f"  {op:12s}: {cnt}")

print("\n=== AUDIO USAGE ===")
for a in inv["audio"]:
    fn = a["filename"]
    print(f"  {fn:8s} ({a['bytes']:4d}B, {a['midi_tracks']} tracks) -> {sorted(audio_usage.get(fn, []))[:8]}")

print("\n=== SCRIPTED FIGHTS (BOSSES / STORY BATTLES) ===")
for ctx, flist in sorted(scene_fights.items()):
    for f in flist:
        print(f"  {ctx:28s}: run={f['can_run']} go={f['lose_go']} bg={f['bg']} enemies={f['enemies']}")

print("\n=== SHOPS ===")
for ctx, slist in sorted(scene_shops.items()):
    for mode, goods in slist:
        if mode == "buy":
            print(f"  {ctx:28s}: BUY {goods}")
