#!/usr/bin/env python3
"""
Extract all structured game data from unpacked Rainbow Castle 1 (七彩宝石篇) J2ME jar.
Exact binary format mirrors ac.java, a.java, h.java.
"""
import csv
import glob
import json
import os
import struct

RAW_DIR = "extracted/raw"
OUT_DATA = "extracted/data"
OUT_STORY = "extracted/story"
OUT_MAPS = "extracted/maps"
OUT_ASSETS = "extracted/assets"

for d in (OUT_DATA, OUT_STORY, OUT_MAPS, OUT_ASSETS):
    os.makedirs(d, exist_ok=True)


def split_positions(s: str, sep: str, start: int, end: int):
    in_normal = True
    pos = [start - 1]
    for i in range(start, end):
        ch = s[i]
        if sep == " " and ch == '"' and (i == 0 or s[i - 1] != "\\"):
            in_normal = not in_normal
        if in_normal and ch == sep:
            pos.append(i)
    pos.append(end)
    return pos


def parse_delimited(s: str, c2: str, c3: str):
    if not s:
        return []
    outer = split_positions(s, c2, 0, len(s))
    count = len(outer) - 2  # matches ac.a: (f2.a - 1) - 1
    result = []
    for i in range(max(0, count)):
        seg_start = outer[i] + 1
        seg_end = outer[i + 1]
        inner = split_positions(s, c3, seg_start, seg_end)
        tokens = []
        for j in range(len(inner) - 1):
            a = inner[j] + 1
            b = inner[j + 1]
            if a < b and s[a] == '"':
                a += 1
            if b > a and s[b - 1] == '"':
                b -= 1
            tokens.append(s[a:b])
        result.append(tokens)
    return result


class BinReader:
    def __init__(self, data: bytes):
        self.data = data
        self.pos = 0

    def remaining(self):
        return len(self.data) - self.pos

    def read_u8(self):
        v = self.data[self.pos]
        self.pos += 1
        return v

    def read_i8(self):
        (v,) = struct.unpack_from(">b", self.data, self.pos)
        self.pos += 1
        return v

    def read_bool(self):
        return self.read_u8() != 0

    def read_i16(self):
        (v,) = struct.unpack_from(">h", self.data, self.pos)
        self.pos += 2
        return v

    def read_u16_le_from_be_swap(self):
        # Java: n2 = dis.readUnsignedShort(); n2 = n2 >> 8 | (n2 & 0xFF) << 8;
        (v,) = struct.unpack_from("<H", self.data, self.pos)
        self.pos += 2
        return v

    def read_i32(self):
        (v,) = struct.unpack_from(">i", self.data, self.pos)
        self.pos += 4
        return v

    def read_bytes(self, n: int):
        b = self.data[self.pos : self.pos + n]
        self.pos += n
        return b

    def read_str(self):
        if self.remaining() <= 0:
            return None
        n = self.read_u8()
        if n == 0:
            return None
        if n == 255:
            n = self.read_u16_le_from_be_swap()
        raw = self.read_bytes(n)
        return raw.decode("utf-8", errors="replace")

    def read_commands(self):
        s = self.read_str()
        if s:
            return parse_delimited(s, ";", " ")
        return []

    def read_shorts(self):
        cmds = self.read_commands()
        if cmds and cmds[0]:
            return [int(x) for x in cmds[0]]
        return None


def extract_properties():
    r = BinReader(open(os.path.join(RAW_DIR, "property.bin"), "rb").read())
    count = r.read_i32()
    class_names = {0: "怪物/通用", 1: "剑士", 2: "魔法师", 3: "战士", 4: "弓箭手"}
    rows = []
    for _ in range(count):
        pid = r.read_i32()
        name = r.read_str()
        base = r.read_shorts() or []
        status = r.read_shorts()
        skills = r.read_shorts()
        drops = r.read_shorts()
        # Base array indices from l.java:
        # base[0]=fighterImgId, base[1]=classId
        # base[2..]=d[0..]:
        # d[0]=level, d[1]=exp(enemy reward / hero init), d[2]=maxHP, d[3]=curHP,
        # d[4]=maxMP, d[5]=curMP, d[6]=ATK, d[7]=DEF, d[8]=SPD, d[9]=?, d[10]=?, d[11]=goldReward
        d = base[2:] if len(base) >= 2 else []
        parsed_drops = []
        if drops:
            for i in range(0, len(drops) - 1, 2):
                parsed_drops.append({"item_id": drops[i], "chance_pct": drops[i + 1]})
        parsed_status = []
        if status:
            for i in range(0, len(status) - 1, 2):
                parsed_status.append({"slot": status[i], "value": status[i + 1]})
        row = {
            "id": pid,
            "name": name,
            "fighter_img_id": base[0] if len(base) > 0 else None,
            "class_id": base[1] if len(base) > 1 else None,
            "class_name": class_names.get(base[1], f"type_{base[1]}") if len(base) > 1 else None,
            "level": d[0] if len(d) > 0 else None,
            "exp_or_reward": d[1] if len(d) > 1 else None,
            "max_hp": d[2] if len(d) > 2 else None,
            "init_hp": d[3] if len(d) > 3 else None,
            "max_mp": d[4] if len(d) > 4 else None,
            "init_mp": d[5] if len(d) > 5 else None,
            "atk": d[6] if len(d) > 6 else None,
            "def": d[7] if len(d) > 7 else None,
            "spd": d[8] if len(d) > 8 else None,
            "extra_9": d[9] if len(d) > 9 else None,
            "extra_10": d[10] if len(d) > 10 else None,
            "gold_reward": d[11] if len(d) > 11 else None,
            "raw_base": base,
            "status_init": parsed_status,
            "skills_or_ai": skills or [],
            "drops": parsed_drops,
        }
        rows.append(row)
    assert r.remaining() == 0, f"property.bin leftover bytes: {r.remaining()}"
    with open(os.path.join(OUT_DATA, "properties.json"), "w", encoding="utf-8") as fp:
        json.dump(rows, fp, ensure_ascii=False, indent=2)
    with open(os.path.join(OUT_DATA, "properties.csv"), "w", encoding="utf-8-sig", newline="") as fp:
        w = csv.writer(fp)
        w.writerow(["id", "name", "fighter_img_id", "class_id", "class_name", "level", "exp_or_reward", "max_hp", "max_mp", "atk", "def", "spd", "gold_reward", "skills_or_ai", "drops", "status_init"])
        for row in rows:
            w.writerow([
                row["id"], row["name"], row["fighter_img_id"], row["class_id"], row["class_name"],
                row["level"], row["exp_or_reward"], row["max_hp"], row["max_mp"],
                row["atk"], row["def"], row["spd"], row["gold_reward"],
                json.dumps(row["skills_or_ai"], ensure_ascii=False),
                json.dumps(row["drops"], ensure_ascii=False),
                json.dumps(row["status_init"], ensure_ascii=False),
            ])
    return rows


def extract_items():
    r = BinReader(open(os.path.join(RAW_DIR, "item.bin"), "rb").read())
    count = r.read_i32()
    type_names = {
        0: "消耗品-单体恢复",
        1: "消耗品-全体恢复",
        2: "消耗品-单体复活",
        3: "消耗品-全体复活",
        4: "消耗品-敌单体",
        5: "消耗品-敌全体",
        10: "装备-武器",
        11: "装备-头部",
        12: "装备-身体",
        13: "装备-手部",
        14: "装备-饰品",
        20: "魔法-友方单体治疗/增益",
        21: "魔法-友方全体治疗/增益",
        22: "魔法-友方单体复活",
        23: "魔法-友方全体复活",
        24: "魔法-敌单体攻击",
        25: "魔法-敌全体攻击",
        30: "特殊/剧情物品",
    }
    rows = []
    for _ in range(count):
        iid = r.read_i32()
        itype = r.read_i8()
        name = r.read_str()
        desc = r.read_str()
        price = r.read_i16()
        status_fx = r.read_shorts()  # z.f
        params = r.read_shorts()     # z.g
        row = {
            "id": iid,
            "type": itype,
            "type_name": type_names.get(itype, f"type_{itype}"),
            "name": name,
            "desc": desc,
            "price": price,
            "sell_price": price * 70 // 100,
            "status_effects_raw": status_fx or [],
            "params_raw": params or [],
        }
        # Decode common params
        if params:
            row["icon_id"] = params[0]
            if 0 <= itype <= 5 and len(params) >= 4:
                row["hp_delta"] = params[2]
                row["mp_delta"] = params[3]
            elif 10 <= itype <= 14 and len(params) >= 2:
                row["class_req"] = params[1]
                mods = []
                stat_map = {2: "max_hp", 4: "max_mp", 6: "atk", 7: "def", 8: "spd"}
                for i in range(2, len(params) - 2, 3):
                    mods.append({
                        "stat_idx": params[i],
                        "stat_name": stat_map.get(params[i], f"stat_{params[i]}"),
                        "value": params[i + 1],
                        "slot_mode": params[i + 2],  # 1=flat bonus, 2=pct modifier
                    })
                row["equip_mods"] = mods
            elif 20 <= itype <= 25 and len(params) >= 4:
                row["effect_id"] = params[1]
                row["mp_cost"] = params[2]
                row["power"] = params[3]
        rows.append(row)
    assert r.remaining() == 0, f"item.bin leftover bytes: {r.remaining()}"
    with open(os.path.join(OUT_DATA, "items.json"), "w", encoding="utf-8") as fp:
        json.dump(rows, fp, ensure_ascii=False, indent=2)
    with open(os.path.join(OUT_DATA, "items.csv"), "w", encoding="utf-8-sig", newline="") as fp:
        w = csv.writer(fp)
        w.writerow(["id", "type", "type_name", "name", "desc", "price", "sell_price", "params_raw", "status_effects_raw"])
        for row in rows:
            w.writerow([
                row["id"], row["type"], row["type_name"], row["name"], row["desc"],
                row["price"], row["sell_price"],
                json.dumps(row["params_raw"], ensure_ascii=False),
                json.dumps(row["status_effects_raw"], ensure_ascii=False),
            ])
    return rows


def extract_events():
    r = BinReader(open(os.path.join(RAW_DIR, "event.bin"), "rb").read())
    count = r.read_i32()
    rows = []
    for _ in range(count):
        eid = r.read_i32()
        repeatable = r.read_bool()
        init_state = r.read_bool()
        commands = r.read_commands()
        rows.append({
            "id": eid,
            "repeatable": repeatable,
            "init_state": init_state,
            "commands": commands,
        })
    assert r.remaining() == 0, f"event.bin leftover bytes: {r.remaining()}"
    with open(os.path.join(OUT_STORY, "events.json"), "w", encoding="utf-8") as fp:
        json.dump(rows, fp, ensure_ascii=False, indent=2)
    return rows


def extract_scenes():
    sce_files = sorted(
        glob.glob(os.path.join(RAW_DIR, "scene", "*.sce")),
        key=lambda p: int(os.path.splitext(os.path.basename(p))[0]),
    )
    scenes = []
    for path in sce_files:
        sid = int(os.path.splitext(os.path.basename(path))[0])
        r = BinReader(open(path, "rb").read())
        mappic_id = r.read_u8()
        mapdata_id = r.read_u8()
        enc_raw = r.read_shorts()
        encounters = None
        if enc_raw:
            monsters = []
            for i in range(1, len(enc_raw) - 1, 2):
                monsters.append({"enemy_id": enc_raw[i], "weight": enc_raw[i + 1]})
            encounters = {
                "default_bg_effect_id": enc_raw[0],
                "monsters": monsters,
            }
        can_save = r.read_bool()
        tz_str = r.read_str()
        trigger_zones = []
        if tz_str:
            outer = parse_delimited(tz_str, "$", "#")
            for pair in outer:
                if len(pair) >= 2:
                    coord_pairs = parse_delimited(pair[0], "/", ",")
                    coords = [[int(c[0]), int(c[1])] for c in coord_pairs if len(c) >= 2]
                    script = parse_delimited(pair[1], ";", " ")
                    trigger_zones.append({"coords": coords, "commands": script})
        enter_script = r.read_commands()
        npc_count = r.read_i32()
        npcs = []
        for _ in range(npc_count):
            nid = r.read_i8()
            nname = r.read_str()
            x = r.read_i16()
            y = r.read_i16()
            direction = r.read_i8()
            state = r.read_i8()
            speed = r.read_i8()
            anim_speed = r.read_i8()
            anim_type = r.read_str()
            sprite_id = r.read_str()
            controller = r.read_str()
            serial_cmds = r.read_commands()
            wander_radius = r.read_i8()
            interact_cmds = r.read_commands()
            npcs.append({
                "id": nid,
                "name": nname,
                "x": x,
                "y": y,
                "dir": direction,
                "state": state,
                "speed": speed,
                "anim_speed": anim_speed,
                "anim_type": anim_type,
                "sprite_id": sprite_id,
                "controller": controller,
                "serial_commands": serial_cmds,
                "wander_radius": wander_radius,
                "interact_commands": interact_cmds,
            })
        assert r.remaining() == 0, f"scene/{sid}.sce leftover bytes: {r.remaining()}"
        scenes.append({
            "scene_id": sid,
            "mappic_id": mappic_id,
            "mapdata_id": mapdata_id,
            "can_save": can_save,
            "encounters": encounters,
            "trigger_zones": trigger_zones,
            "enter_commands": enter_script,
            "npcs": npcs,
        })
    with open(os.path.join(OUT_STORY, "scenes.json"), "w", encoding="utf-8") as fp:
        json.dump(scenes, fp, ensure_ascii=False, indent=2)
    return scenes


def extract_maps():
    map_files = sorted(
        glob.glob(os.path.join(RAW_DIR, "mapdata", "*.map")),
        key=lambda p: int(os.path.splitext(os.path.basename(p))[0]),
    )
    maps = []
    for path in map_files:
        mid = int(os.path.splitext(os.path.basename(path))[0])
        r = BinReader(open(path, "rb").read())
        w = r.read_i32()
        h = r.read_i32()
        layers = r.read_i8()
        size = w * h
        ground = list(struct.unpack(f">{size}b", r.read_bytes(size)))
        foreground = list(struct.unpack(f">{size}b", r.read_bytes(size))) if layers > 2 else None
        collision = list(struct.unpack(f">{size}b", r.read_bytes(size)))
        anim_count = r.read_i8()
        anims = []
        for _ in range(anim_count):
            alen = r.read_i8()
            seq = list(struct.unpack(f">{alen + 1}b", r.read_bytes(alen + 1)))
            anims.append({"delay": seq[0], "frames": seq[1:]})
        assert r.remaining() == 0, f"mapdata/{mid}.map leftover bytes: {r.remaining()}"
        walkable = sum(1 for c in collision if c < 7)
        blocked = sum(1 for c in collision if c >= 7)
        terrain_bgs = sorted(set(c for c in collision if 0 < c < 7))
        m_obj = {
            "mapdata_id": mid,
            "width": w,
            "height": h,
            "pixel_width": w * 16,
            "pixel_height": h * 16,
            "layer_count": layers,
            "walkable_tiles": walkable,
            "blocked_tiles": blocked,
            "terrain_battle_bgs": terrain_bgs,
            "anim_tiles": anims,
        }
        maps.append(m_obj)
        # Save full tile arrays per map
        full_map = dict(m_obj)
        full_map["ground"] = ground
        if foreground is not None:
            full_map["foreground"] = foreground
        full_map["collision"] = collision
        with open(os.path.join(OUT_MAPS, f"map_{mid}.json"), "w", encoding="utf-8") as fp:
            json.dump(full_map, fp, ensure_ascii=False)
    with open(os.path.join(OUT_MAPS, "maps_summary.json"), "w", encoding="utf-8") as fp:
        json.dump(maps, fp, ensure_ascii=False, indent=2)
    return maps


def png_dimensions(path: str):
    with open(path, "rb") as fp:
        hdr = fp.read(24)
    if hdr[:8] == b"\x89PNG\r\n\x1a\n" and hdr[12:16] == b"IHDR":
        w, h = struct.unpack(">II", hdr[16:24])
        return w, h
    return None, None


def extract_assets_inventory(props, items, scenes):
    inv = {"images": [], "audio": []}
    for folder in ("mappic", "sprite", "fighter", "effect", "other"):
        paths = sorted(glob.glob(os.path.join(RAW_DIR, folder, "*.png")))
        for p in paths:
            w, h = png_dimensions(p)
            inv["images"].append({
                "category": folder,
                "filename": os.path.basename(p),
                "rel_path": os.path.relpath(p, RAW_DIR).replace("\\", "/"),
                "width": w,
                "height": h,
                "bytes": os.path.getsize(p),
            })
    icon_p = os.path.join(RAW_DIR, "icon.png")
    if os.path.exists(icon_p):
        w, h = png_dimensions(icon_p)
        inv["images"].append({
            "category": "root",
            "filename": "icon.png",
            "rel_path": "icon.png",
            "width": w,
            "height": h,
            "bytes": os.path.getsize(icon_p),
        })
    for p in sorted(glob.glob(os.path.join(RAW_DIR, "audio", "*.mid"))):
        data = open(p, "rb").read()
        tracks = struct.unpack(">H", data[10:12])[0] if data[:4] == b"MThd" else None
        inv["audio"].append({
            "filename": os.path.basename(p),
            "rel_path": os.path.relpath(p, RAW_DIR).replace("\\", "/"),
            "bytes": len(data),
            "midi_tracks": tracks,
        })
    with open(os.path.join(OUT_ASSETS, "inventory.json"), "w", encoding="utf-8") as fp:
        json.dump(inv, fp, ensure_ascii=False, indent=2)
    return inv


def main():
    props = extract_properties()
    items = extract_items()
    events = extract_events()
    scenes = extract_scenes()
    maps = extract_maps()
    inv = extract_assets_inventory(props, items, scenes)
    print(f"OK! Extracted:")
    print(f"  properties: {len(props)}")
    print(f"  items/skills: {len(items)}")
    print(f"  events: {len(events)}")
    print(f"  scenes: {len(scenes)}")
    print(f"  maps: {len(maps)}")
    print(f"  images: {len(inv['images'])}, audio: {len(inv['audio'])}")


if __name__ == "__main__":
    main()
