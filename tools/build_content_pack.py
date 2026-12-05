#!/usr/bin/env python3
"""
Compile extracted 2006 Rainbow Castle 1 data into the standardized, engine-agnostic
ContentPack v1 format under content/rc1/ and mirror it into Unity StreamingAssets.

Designed so Rainbow Castle 1, 2, 3 and spin-offs all share the exact same ContentPack schema.
"""
import json
import os
import shutil

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.chdir(ROOT)

OUT_DIR = os.path.join("content", "rc1")
UNITY_STREAM_DIR = os.path.join("unity", "Assets", "StreamingAssets", "ContentPacks", "rc1")
os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(UNITY_STREAM_DIR, exist_ok=True)

props = json.load(open("extracted/data/properties.json", encoding="utf-8"))
items = json.load(open("extracted/data/items.json", encoding="utf-8"))
scenes = json.load(open("extracted/story/scenes.json", encoding="utf-8"))
events = json.load(open("extracted/story/events.json", encoding="utf-8"))
core_data = json.load(open("cindy-plugin/data/core_data.json", encoding="utf-8"))
scene_names = {s["id"]: s["name"] for s in core_data["scenes"]}

GEM_ITEM_IDS = {5, 8, 11, 13, 15, 16, 17}

# 1. manifest.json
manifest = {
    "schemaVersion": 1,
    "packId": "rc1",
    "title": "彩虹城堡1·七彩宝石篇",
    "subtitle": "HD-2D Remake",
    "version": "1.0.0-alpha",
    "ruleset": "rc1_classic",
    "entryEventId": 0,
    "entrySceneId": 100,
    "verticalSliceSceneId": 1003,
    "verticalSliceSpawn": {"x": 14, "y": 14, "dir": 0},
    "flagCount": len(events),
    "files": {
        "rules": "rules.json",
        "actors": "actors.json",
        "items": "items.json",
        "learnTable": "learn_table.json",
        "maps": "maps.json",
        "scenes": "scenes.json",
        "flags": "flags.json",
        "tileProfiles": "tile_profiles.json",
    },
}

# 2. rules.json (exact 1:1 original math constants, tunable per sequel/spinoff)
rules = {
    "rulesetId": "rc1_classic",
    "maxLevel": 28,
    "maxActiveParty": 4,
    "hitRatePercent": 93,
    "critRatePercent": 7,
    "critMultiplier": 2,
    "physDamageScaleNum": 13,
    "physDamageScaleDen": 10,
    "magicDefDivisor": 10,
    "playerRunRatePercent": 50,
    "enemyRunRatePercent": 7,
    "sellPriceRatePercent": 70,
    "encounterStepMin": 16,
    "encounterStepMax": 21,
    "encounterCountWeights": [100, 80, 60],
    "tileWorldSize": 1.0,
    "defaultOrientation": "landscape_16_9",
}

# 3. actors.json (playable heroes + monsters/bosses)
actors_out = []
for p in props:
    if not p.get("name"):
        continue
    is_hero = p["id"] <= 6
    actors_out.append({
        "id": p["id"],
        "name": p["name"],
        "isPlayable": is_hero,
        "classId": p["class_id"],
        "className": p["class_name"],
        "growthProfile": "rc1_classic" if is_hero else "none",
        "fighterImgId": p["fighter_img_id"],
        "spriteId": p["id"] if p["id"] <= 5 else 0,
        "level": p["level"],
        "maxHp": p["max_hp"],
        "maxMp": p["max_mp"],
        "atk": p["atk"],
        "def": p["def"],
        "spd": p["spd"],
        "expReward": p["exp_or_reward"] if not is_hero else 0,
        "goldReward": p["gold_reward"] if not is_hero else 0,
        "skillsOrAi": p["skills_or_ai"],
        "drops": p["drops"],
        "element": "neutral",
        "passives": [],
    })

# 4. items.json (consumables, equips, skills, key items)
items_out = []
for it in items:
    if not it.get("name"):
        continue
    items_out.append({
        "id": it["id"],
        "type": it["type"],
        "typeName": it["type_name"],
        "name": it["name"],
        "desc": it.get("desc") or "",
        "price": it.get("price", 0),
        "sellPrice": it.get("sell_price", 0),
        "iconId": it.get("icon_id", 0),
        "isRainbowGem": it["id"] in GEM_ITEM_IDS,
        "paramsRaw": it.get("params_raw") or [],
        "effectId": it.get("effect_id", 0),
        "mpCost": it.get("mp_cost", 0),
        "power": it.get("power", 0),
        "equipSlot": it["type"] if 10 <= it["type"] <= 14 else 0,
        "statBonus": it.get("stat_bonus", 0),
        "classMask": it.get("class_mask", 0),
    })

# 5. learn_table.json
learn_table = {
    "1": [{"level": lv, "skillId": sid} for lv, sid in [[7, 57], [8, 64], [9, 50], [16, 58], [17, 65], [18, 51], [24, 59], [25, 66], [26, 52]]],
    "2": [{"level": lv, "skillId": sid} for lv, sid in [[3, 40], [4, 53], [6, 44], [8, 47], [12, 41], [13, 54], [15, 45], [16, 48], [21, 55], [22, 42], [23, 46], [24, 49], [27, 43], [28, 56]]],
    "3": [],
    "4": [{"level": lv, "skillId": sid} for lv, sid in [[8, 61], [9, 67], [15, 62], [18, 68], [22, 72], [24, 63], [25, 69]]],
}

# 6. maps.json (all 59 tilemaps, ready for 3D HD-2D builder + future elevation/lighting extensions)
maps_out = []
for mid in range(59):
    mp = json.load(open(f"extracted/maps/map_{mid}.json", encoding="utf-8"))
    # Flatten 2D arrays to 1D row-major for fast C# deserialization
    w, h = mp["width"], mp["height"]
    ground_flat = [cell for row in mp["ground"] for cell in row] if (mp["ground"] and isinstance(mp["ground"][0], list)) else list(mp["ground"])
    coll_flat = [cell for row in mp["collision"] for cell in row] if (mp["collision"] and isinstance(mp["collision"][0], list)) else list(mp["collision"])
    maps_out.append({
        "id": mp["mapdata_id"],
        "width": w,
        "height": h,
        "ground": ground_flat,
        "collision": coll_flat,
        "lightingPreset": "day_classic",
        "elevation": [],
        "props3d": [],
    })

# 7. scenes.json (all 82 scenes with full commands, triggers, npcs, encounters)
scenes_out = []
for sc in scenes:
    sid = sc["scene_id"]
    enc = sc.get("encounters")
    enc_table = {
        "defaultBgEffectId": enc["default_bg_effect_id"] if enc else 0,
        "entries": [
            {"enemyId": m["enemy_id"], "weight": m["weight"]}
            for m in (enc["monsters"] if enc else [])
        ],
    }
    scenes_out.append({
        "id": sid,
        "name": scene_names.get(sid, f"Scene {sid}"),
        "mappicId": sc["mappic_id"],
        "mapId": sc["mapdata_id"],
        "canSave": bool(sc["can_save"]),
        "encounterTable": enc_table,
        "enterCommands": sc["enter_commands"] or [],
        "triggerZones": [
            {
                "coords": [{"x": c[0], "y": c[1]} for c in tz["coords"]],
                "commands": tz["commands"],
            }
            for tz in sc["trigger_zones"]
        ],
        "npcs": [
            {
                "id": n["id"],
                "name": n["name"] or "",
                "x": n["x"],
                "y": n["y"],
                "dir": n["dir"],
                "spriteId": n["sprite_id"],
                "animType": n["anim_type"],
                "controller": n["controller"],
                "interactCommands": n["interact_commands"],
            }
            for n in sc["npcs"]
        ],
    })

# 8. flags.json
flags_out = [
    {
        "id": ev["id"],
        "repeatable": bool(ev["repeatable"]),
        "initState": bool(ev["init_state"]),
        "commands": ev["commands"],
    }
    for ev in events
]

# 9. tile_profiles.json (Data-driven 3D semantic elevation + angled HD-2D billboard props per tileset)
# Format of billboardProps entries: { tileId, bgTile (0 = auto-detect nearby floor), scaleW, scaleH, name, walkableFoliage? }
M1_BILLBOARD_PROPS = [
    {"tileId": 23, "bgTile": 1, "scaleW": 1.22, "scaleH": 1.32, "name": "Overworld_SnowMountain"},
    {"tileId": 30, "bgTile": 1, "scaleW": 1.10, "scaleH": 1.18, "name": "Overworld_TreeRound"},
    {"tileId": 31, "bgTile": 1, "scaleW": 1.02, "scaleH": 1.14, "name": "Overworld_Cactus"},
    {"tileId": 38, "bgTile": 1, "scaleW": 1.12, "scaleH": 1.22, "name": "Overworld_PalmTree"},
    {"tileId": 39, "bgTile": 1, "scaleW": 0.96, "scaleH": 0.80, "name": "Overworld_FloweringBush", "walkableFoliage": True},
    {"tileId": 46, "bgTile": 1, "scaleW": 0.96, "scaleH": 1.08, "name": "Overworld_PineTree", "walkableFoliage": True},
    {"tileId": 47, "bgTile": 1, "scaleW": 0.92, "scaleH": 0.76, "name": "Overworld_Mushrooms", "walkableFoliage": True},
    {"tileId": 54, "bgTile": 1, "scaleW": 1.12, "scaleH": 1.20, "name": "Overworld_TreeBroadleaf"},
    {"tileId": 55, "bgTile": 1, "scaleW": 1.06, "scaleH": 1.06, "name": "Overworld_BushRound"},
    {"tileId": 61, "bgTile": 1, "scaleW": 1.10, "scaleH": 1.22, "name": "Overworld_StoneTower"},
]

M2_BILLBOARD_PROPS = [
    # Outdoor foliage & flowers (stand upright at 28-deg on clean grass t1)
    {"tileId": 30, "bgTile": 1,  "scaleW": 1.05, "scaleH": 1.05, "name": "Bush_Hedge"},
    {"tileId": 31, "bgTile": 1,  "scaleW": 1.05, "scaleH": 1.05, "name": "Bush_Dark"},
    {"tileId": 39, "bgTile": 1,  "scaleW": 0.94, "scaleH": 0.72, "name": "Flowers_Purple", "walkableFoliage": True},
    {"tileId": 47, "bgTile": 1,  "scaleW": 0.94, "scaleH": 0.72, "name": "Flowers_Red", "walkableFoliage": True},
    {"tileId": 54, "bgTile": 1,  "scaleW": 1.10, "scaleH": 1.12, "name": "Bush_Round"},
    {"tileId": 55, "bgTile": 1,  "scaleW": 1.10, "scaleH": 1.12, "name": "Bush_Tall"},
    # Outdoor village props on sand/grass (bgTile: 0 = auto-detect nearby floor, 2 = seamless sand)
    {"tileId": 58, "bgTile": 0,  "scaleW": 0.96, "scaleH": 1.08, "name": "Sign_Inn"},
    {"tileId": 59, "bgTile": 0,  "scaleW": 0.96, "scaleH": 1.08, "name": "Sign_Armor"},
    {"tileId": 60, "bgTile": 0,  "scaleW": 0.96, "scaleH": 1.08, "name": "Sign_Weapon"},
    {"tileId": 61, "bgTile": 0,  "scaleW": 0.96, "scaleH": 1.08, "name": "Sign_Item"},
    {"tileId": 74, "bgTile": 0,  "scaleW": 0.94, "scaleH": 1.00, "name": "Outdoor_ClayPot"},
    {"tileId": 75, "bgTile": 2,  "scaleW": 1.04, "scaleH": 1.08, "name": "Stone_Well"},
    {"tileId": 76, "bgTile": 0,  "scaleW": 1.02, "scaleH": 1.02, "name": "Outdoor_Boulder"},
    {"tileId": 78, "bgTile": 0,  "scaleW": 0.96, "scaleH": 1.08, "name": "Wood_Signpost"},
    {"tileId": 95, "bgTile": 1,  "scaleW": 0.96, "scaleH": 0.96, "name": "Tree_Stump"},
    # Wooden fences (transparent cutouts on grass instead of solid grass-sided 3D cubes)
    {"tileId": 104, "bgTile": 1, "scaleW": 1.04, "scaleH": 0.88, "name": "Wood_Fence_TL"},
    {"tileId": 105, "bgTile": 1, "scaleW": 1.04, "scaleH": 0.88, "name": "Wood_Fence_H"},
    {"tileId": 106, "bgTile": 1, "scaleW": 1.04, "scaleH": 0.88, "name": "Wood_Fence_TR"},
    {"tileId": 107, "bgTile": 1, "scaleW": 1.04, "scaleH": 0.88, "name": "Wood_Fence_V"},
    {"tileId": 108, "bgTile": 1, "scaleW": 1.04, "scaleH": 0.88, "name": "Wood_Fence_EndL"},
    {"tileId": 109, "bgTile": 1, "scaleW": 1.04, "scaleH": 0.88, "name": "Wood_Fence_BR"},
    {"tileId": 110, "bgTile": 1, "scaleW": 1.04, "scaleH": 0.88, "name": "Wood_Fence_BL"},
    {"tileId": 111, "bgTile": 1, "scaleW": 1.04, "scaleH": 0.88, "name": "Wood_Fence_EndR"},
    # Indoor props on red carpet (t53) & royal carpet (t113)
    {"tileId": 63,  "bgTile": 53,  "scaleW": 0.96, "scaleH": 0.96, "name": "Firewood_Stack"},
    {"tileId": 66,  "bgTile": 53,  "scaleW": 0.96, "scaleH": 1.04, "name": "Wooden_Barrel"},
    {"tileId": 68,  "bgTile": 53,  "scaleW": 1.02, "scaleH": 0.98, "name": "Round_Table"},
    {"tileId": 69,  "bgTile": 53,  "scaleW": 1.02, "scaleH": 0.98, "name": "Square_Table"},
    {"tileId": 70,  "bgTile": 53,  "scaleW": 0.86, "scaleH": 0.94, "name": "Chair_Left"},
    {"tileId": 71,  "bgTile": 53,  "scaleW": 0.86, "scaleH": 0.94, "name": "Chair_Right"},
    {"tileId": 77,  "bgTile": 53,  "scaleW": 0.92, "scaleH": 0.98, "name": "Flour_Sack"},
    {"tileId": 79,  "bgTile": 53,  "scaleW": 0.96, "scaleH": 1.06, "name": "Crystal_Altar"},
    {"tileId": 84,  "bgTile": 53,  "scaleW": 0.94, "scaleH": 0.98, "name": "Treasure_Chest_Closed"},
    {"tileId": 85,  "bgTile": 53,  "scaleW": 0.94, "scaleH": 0.98, "name": "Treasure_Chest"},
    {"tileId": 87,  "bgTile": 37,  "scaleW": 1.02, "scaleH": 1.18, "name": "Crystal_Pillar_Base"},
    {"tileId": 91,  "bgTile": 53,  "scaleW": 0.86, "scaleH": 0.94, "name": "Chair_Up"},
    {"tileId": 92,  "bgTile": 53,  "scaleW": 0.86, "scaleH": 0.94, "name": "Chair_Down"},
    {"tileId": 93,  "bgTile": 53,  "scaleW": 0.92, "scaleH": 0.92, "name": "Wooden_Stools"},
    {"tileId": 94,  "bgTile": 53,  "scaleW": 0.96, "scaleH": 0.98, "name": "Supply_Crate"},
    {"tileId": 124, "bgTile": 113, "scaleW": 1.04, "scaleH": 1.18, "name": "Royal_Throne"},
    {"tileId": 125, "bgTile": 53,  "scaleW": 0.98, "scaleH": 1.02, "name": "Potion_Table"},
]

M3_BILLBOARD_PROPS = [
    {"tileId": 53, "bgTile": 0, "scaleW": 0.94, "scaleH": 0.98, "name": "Dungeon_Chest_Closed"},
    {"tileId": 54, "bgTile": 0, "scaleW": 0.94, "scaleH": 0.98, "name": "Dungeon_Chest_Open"},
]

# Auto-extract pixel-exact alpha-cutout prop PNGs via background tile subtraction + border flood-fill
def export_billboard_prop_cutouts():
    try:
        from PIL import Image
        from collections import deque
    except Exception:
        return
    src_path = "unity/Assets/Resources/Retro/mappic/2.png"
    if not os.path.exists(src_path):
        return
    out_dir = "unity/Assets/Resources/Retro/props"
    os.makedirs(out_dir, exist_ok=True)
    atlas = Image.open(src_path).convert("RGBA")
    cols = atlas.width // 16

    def grab_tile(tid):
        r, c = divmod(tid, cols)
        return atlas.crop((c * 16, r * 16, (c + 1) * 16, (r + 1) * 16))

    def cutout_image(im, bg_tile_im, mode="default"):
        w, h = im.size
        px = im.load()
        bpx = bg_tile_im.load()
        corners = [px[0, 0], px[w - 1, 0], px[0, h - 1], px[w - 1, h - 1]]

        def is_bg_pixel(x, y):
            r, g, b, a = px[x, y]
            if a < 40:
                return True
            br, bgc, bb, _ = bpx[x % 16, y % 16]
            if mode == "well_sand":
                # Warm bright sand surrounding circular stone well (distinct from cool gray stone)
                if r > 220 and g > 190 and b > 140 and (r - b) >= 22:
                    return True
            elif mode == "sign_grass":
                # Remove tiny green grass/sand margin pixels at bottom of wooden shop signs
                if g > r + 15 and g > b + 30:
                    return True
            if abs(r - br) + abs(g - bgc) + abs(b - bb) <= 38:
                return True
            for cr, cg, cb, _ in corners:
                if abs(r - cr) + abs(g - cg) + abs(b - cb) <= 22:
                    if abs(cr - br) + abs(cg - bgc) + abs(cb - bb) <= 80:
                        return True
            return False

        visited = [[False] * w for _ in range(h)]
        q = deque()
        for x in range(w):
            for y in (0, h - 1):
                if not visited[y][x] and is_bg_pixel(x, y):
                    visited[y][x] = True
                    q.append((x, y))
        for y in range(h):
            for x in (0, w - 1):
                if not visited[y][x] and is_bg_pixel(x, y):
                    visited[y][x] = True
                    q.append((x, y))
        while q:
            cx, cy = q.popleft()
            px[cx, cy] = (0, 0, 0, 0)
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = cx + dx, cy + dy
                if 0 <= nx < w and 0 <= ny < h and not visited[ny][nx] and is_bg_pixel(nx, ny):
                    visited[ny][nx] = True
                    q.append((nx, ny))
        return im

    # Preserve existing Retro cutouts and generate only missing/requested M2 legacy props safely (bgTile == 0 -> sand t4)
    legacy_m2_tids = {30, 31, 39, 47, 54, 55, 58, 59, 60, 61, 63, 66, 68, 69, 70, 71, 75, 77, 79, 85, 91, 92, 125}
    for spec in M2_BILLBOARD_PROPS:
        tid = spec["tileId"]
        out_path = os.path.join(out_dir, f"m2_t{tid}.png")
        if tid not in legacy_m2_tids and os.path.exists(out_path):
            continue
        bg_tid = spec["bgTile"] if spec["bgTile"] > 0 else 4
        mode = "well_sand" if tid == 75 else ("sign_grass" if tid in (58, 59, 60, 61) else "default")
        im = cutout_image(grab_tile(tid), grab_tile(bg_tid), mode=mode)
        im.save(out_path)

    # Multi-tile composite HD-2D billboards: 2-tile wide Beds & 2-tile tall Castle Pillars
    bg_carpet = grab_tile(53)
    for left_t, right_t, fname in ((80, 81, "m2_wide_80_81.png"), (82, 83, "m2_wide_82_83.png")):
        comp = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
        comp.paste(grab_tile(left_t), (0, 0))
        comp.paste(grab_tile(right_t), (16, 0))
        cutout_image(comp, bg_carpet).save(os.path.join(out_dir, fname))

    bg_marble = grab_tile(37)
    tall_pillar = Image.new("RGBA", (16, 32), (0, 0, 0, 0))
    tall_pillar.paste(grab_tile(86), (0, 0))
    tall_pillar.paste(grab_tile(87), (0, 16))
    cutout_image(tall_pillar, bg_marble).save(os.path.join(out_dir, "m2_tall_86_87.png"))

export_billboard_prop_cutouts()

tile_profiles = {
    "defaultWalkableHeight": 0.0,
    "defaultBlockedHeight": 0.44,
    "waterHeight": -0.14,
    "furnitureHeight": 0.42,
    "wallHeight": 0.96,
    "tilesets": {
        "1": {
            "name": "overworld",
            "wallHeight": 0.56,
            "tallWallHeight": 0.62,
            "furnitureHeight": 0.40,
            "water": [5, 6, 7, 10, 11, 12, 13, 18, 19, 20, 21],
            "flatTiles": [22],
            "furniture": [],
            "solidFurniture": [],
            "fences": [],
            "walls": [],
            "tallWalls": [],
            "blockedOnlyWalls": [],
            "billboardProps": M1_BILLBOARD_PROPS,
        },
        "2": {
            "name": "town_castle_interior",
            "wallHeight": 0.96,
            "tallWallHeight": 1.14,
            "fenceHeight": 0.50,
            "furnitureHeight": 0.42,
            "water": [5, 6, 7, 12, 13, 14, 15, 20, 21, 22, 23],
            "flatTiles": [],
            "furniture": [67, 79, 80, 83, 85, 86, 125],
            "solidFurniture": [99, 100, 101],
            "fences": [],
            "walls": [56, 57],
            "tallWalls": [24, 25, 26, 27, 28, 29, 32, 33, 102, 103, 119],
            "blockedOnlyWalls": [],
            "billboardProps": M2_BILLBOARD_PROPS,
        },
        "3": {
            "name": "dungeon_tower",
            "wallHeight": 0.90,
            "furnitureHeight": 0.42,
            "water": [],
            "furniture": [],
            "solidFurniture": [],
            "fences": [],
            "walls": [2, 3, 4, 8, 9, 10, 11, 12, 18, 19, 20, 24, 25, 26, 27, 28, 29, 32, 33, 34, 35, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 48, 49, 50, 51, 52, 55],
            "tallWalls": [],
            "blockedOnlyWalls": [47],
            "billboardProps": M3_BILLBOARD_PROPS,
        },
    },
}

files_to_write = {
    "manifest.json": manifest,
    "rules.json": rules,
    "actors.json": {"actors": actors_out},
    "items.json": {"items": items_out},
    "learn_table.json": {"learnTable": learn_table},
    "maps.json": {"maps": maps_out},
    "scenes.json": {"scenes": scenes_out},
    "flags.json": {"flags": flags_out},
    "tile_profiles.json": tile_profiles,
}

total_bytes = 0
for fname, data in files_to_write.items():
    p1 = os.path.join(OUT_DIR, fname)
    p2 = os.path.join(UNITY_STREAM_DIR, fname)
    # Pretty-print small config files, compact large maps/scenes
    if fname in ("manifest.json", "rules.json", "learn_table.json", "tile_profiles.json"):
        txt = json.dumps(data, ensure_ascii=False, indent=2)
    else:
        txt = json.dumps(data, ensure_ascii=False, separators=(",", ":"))
    open(p1, "w", encoding="utf-8").write(txt)
    shutil.copy2(p1, p2)
    sz = os.path.getsize(p1)
    total_bytes += sz
    print(f"  {fname:18s}: {sz:7d} bytes -> content/rc1 & Unity StreamingAssets")

print(f"ContentPack rc1 compiled successfully ({total_bytes} bytes total).")
