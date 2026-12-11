"""
Pixel-lock the 5 hero 8-pose battle sprite sheets (1536x1024 raw transparent sheets)
into crisp 2x HD-2D 768x80 (8 cols x 96x80) Unity sprite sheets strictly matching
each hero's existing HD/sprite/{1..5}.png body scale, 1px sel-out crispness, and foot baseline.
Pure PIL + stdlib (zero numpy dependency).

Output:
  unity/Assets/Resources/HD/sprite/battle_{1..5}.png
  project-hub/vfx_prod/hero_poses_raw/battle_poses_locked_qa.png
"""
import os
import math
import statistics
from collections import deque
from PIL import Image, ImageDraw

RAW_DIR = "project-hub/vfx_prod/hero_poses_raw"
SPRITE_DIR = "unity/Assets/Resources/HD/sprite"
CELL_W = 96
CELL_H = 88
FOOT_Y = 86  # 2px bottom margin matching 54/56 in walk sheets!
POSE_NAMES = [
    "Windup", "Strike", "Chant", "Release",
    "Guard", "Hurt", "Victory", "Ready",
]


def extract_8_components(raw_im):
    """Segment the 4x2 raw sheet cleanly into 8 pose crops using 4x-block connected components
    assigned to the nearest 4x2 grid center so raised weapons never get sliced."""
    w, h = raw_im.size
    sw, sh = w // 4, h // 4
    alpha_small = raw_im.split()[3].resize((sw, sh), Image.Resampling.BILINEAR)
    as_px = alpha_small.load()
    sm = [[as_px[x, y] >= 12 for x in range(sw)] for y in range(sh)]

    visited = [[False] * sw for _ in range(sh)]
    comps = []
    for y in range(sh):
        for x in range(sw):
            if sm[y][x] and not visited[y][x]:
                q = deque([(y, x)])
                visited[y][x] = True
                pts = []
                min_x = max_x = x
                min_y = max_y = y
                while q:
                    cy, cx = q.popleft()
                    pts.append((cy, cx))
                    if cx < min_x: min_x = cx
                    if cx > max_x: max_x = cx
                    if cy < min_y: min_y = cy
                    if cy > max_y: max_y = cy
                    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < sh and 0 <= nx < sw and sm[ny][nx] and not visited[ny][nx]:
                            visited[ny][nx] = True
                            q.append((ny, nx))
                if len(pts) >= 10:
                    cx_avg = sum(p[1] for p in pts) / len(pts) * 4.0
                    cy_avg = sum(p[0] for p in pts) / len(pts) * 4.0
                    comps.append({
                        "pts": pts,
                        "cx": cx_avg,
                        "cy": cy_avg,
                        "bbox": (min_x * 4, min_y * 4, min(w, (max_x + 1) * 4), min(h, (max_y + 1) * 4)),
                    })

    slot_centers = [((c + 0.5) * (w / 4.0), (r + 0.5) * (h / 2.0)) for r in range(2) for c in range(4)]
    buckets = [[] for _ in range(8)]
    for comp in comps:
        best_s = min(
            range(8),
            key=lambda s: (comp["cx"] - slot_centers[s][0]) ** 2 + (comp["cy"] - slot_centers[s][1]) ** 2,
        )
        buckets[best_s].append(comp)

    raw_px = raw_im.load()
    crops = []
    for s in range(8):
        if not buckets[s]:
            r, c = divmod(s, 4)
            crops.append(raw_im.crop((int(c * w / 4), int(r * h / 2), int((c + 1) * w / 4), int((r + 1) * h / 2))))
            continue
        x0 = max(0, min(b["bbox"][0] for b in buckets[s]) - 4)
        y0 = max(0, min(b["bbox"][1] for b in buckets[s]) - 4)
        x1 = min(w, max(b["bbox"][2] for b in buckets[s]) + 4)
        y1 = min(h, max(b["bbox"][3] for b in buckets[s]) + 4)

        slot_set = set()
        for b in buckets[s]:
            for py, px in b["pts"]:
                for dy in (-1, 0, 1):
                    for dx in (-1, 0, 1):
                        slot_set.add((py + dy, px + dx))

        pw, ph = x1 - x0, y1 - y0
        patch = Image.new("RGBA", (pw, ph), (0, 0, 0, 0))
        ppx = patch.load()
        for yy in range(ph):
            sy = (y0 + yy) // 4
            for xx in range(pw):
                if (sy, (x0 + xx) // 4) in slot_set:
                    ppx[xx, yy] = raw_px[x0 + xx, y0 + yy]
        bb = patch.getbbox()
        if bb:
            patch = patch.crop(bb)
        crops.append(patch)
    return crops


def pixel_lock_crop(crop_im, scale):
    """Crisp 2x grid-center median pixel-locking matching rainbow-character-art skill standard."""
    sw, sh = crop_im.size
    tw = max(4, int(round(sw * scale)))
    th = max(4, int(round(sh * scale)))
    spx = crop_im.load()

    out = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    opx = out.load()
    cell_w = sw / float(tw)
    cell_h = sh / float(th)

    for ty in range(th):
        y0 = max(0, min(sh - 1, int(math.floor((ty + 0.2) * cell_h))))
        y1 = max(y0 + 1, min(sh, int(math.ceil((ty + 0.8) * cell_h))))
        for tx in range(tw):
            x0 = max(0, min(sw - 1, int(math.floor((tx + 0.2) * cell_w))))
            x1 = max(x0 + 1, min(sw, int(math.ceil((tx + 0.8) * cell_w))))
            rs, gs, bs = [], [], []
            total = (y1 - y0) * (x1 - x0)
            for yy in range(y0, y1):
                for xx in range(x0, x1):
                    r, g, b, a = spx[xx, yy]
                    if a >= 128:
                        rs.append(r)
                        gs.append(g)
                        bs.append(b)
            if len(rs) >= total * 0.45:
                rs.sort(); gs.sort(); bs.sort()
                mid = len(rs) // 2
                opx[tx, ty] = (rs[mid], gs[mid], bs[mid], 255)

    # Remove 4-neighbor isolated 1px orphan specks
    to_clear = []
    for ty in range(th):
        for tx in range(tw):
            if opx[tx, ty][3] == 0:
                continue
            n = 0
            if ty > 0 and opx[tx, ty - 1][3] > 0: n += 1
            if ty + 1 < th and opx[tx, ty + 1][3] > 0: n += 1
            if tx > 0 and opx[tx - 1, ty][3] > 0: n += 1
            if tx + 1 < tw and opx[tx + 1, ty][3] > 0: n += 1
            if n == 0:
                to_clear.append((tx, ty))
    for tx, ty in to_clear:
        opx[tx, ty] = (0, 0, 0, 0)

    return out


def quantize_sheet_clean(sheet_im, colors=40):
    """Quantize opaque pixels to a unified crisp JRPG palette (zero dither, zero halo)."""
    w, h = sheet_im.size
    rgb = sheet_im.convert("RGB")
    q = rgb.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    spx = sheet_im.load()
    qpx = q.load()
    res = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    rpx = res.load()
    for y in range(h):
        for x in range(w):
            if spx[x, y][3] > 0:
                r, g, b = qpx[x, y]
                rpx[x, y] = (r, g, b, 255)
    return res


def measure_body_height_px(im):
    """Estimate character standing height (ignoring thin protruding high weapon tips)."""
    w, h = im.size
    px = im.load()
    counts = []
    for y in range(h):
        c = 0
        for x in range(w):
            if px[x, y][3] >= 128:
                c += 1
        counts.append(c)
    mx = max(counts) if counts else 0
    if mx == 0:
        return h
    thresh = max(3, int(mx * 0.22))
    body_rows = [y for y, c in enumerate(counts) if c >= thresh]
    if len(body_rows) < 4:
        nz = [y for y, c in enumerate(counts) if c > 0]
        return (nz[-1] - nz[0] + 1) if nz else h
    return body_rows[-1] - body_rows[0] + 1


def process_hero(hid):
    walk = Image.open(os.path.join(SPRITE_DIR, f"{hid}.png")).convert("RGBA")
    idle_left = walk.crop((0, 3 * 56, 64, 4 * 56))
    idle_bb = idle_left.getbbox()
    idle_h = idle_bb[3] - idle_bb[1]  # ~52..54px exact height in game!

    raw = Image.open(os.path.join(RAW_DIR, f"hero_{hid}_raw.png")).convert("RGBA")
    crops = extract_8_components(raw)

    ready_body_h = measure_body_height_px(crops[7])
    guard_body_h = measure_body_height_px(crops[4])
    ref_raw_h = 0.5 * (ready_body_h + guard_body_h)
    scale = float(idle_h) / max(1.0, ref_raw_h)

    max_w = max(c.width for c in crops)
    max_h = max(c.height for c in crops)
    fit_scale = min(scale, (CELL_W - 4.0) / max(1.0, max_w), (FOOT_Y - 2.0) / max(1.0, max_h))
    if fit_scale < scale:
        print(f"  Hero {hid}: clamped scale {scale:.4f} -> {fit_scale:.4f} (max raw {max_w}x{max_h})")
        scale = fit_scale

    sheet = Image.new("RGBA", (CELL_W * 8, CELL_H), (0, 0, 0, 0))
    for idx, crop in enumerate(crops):
        locked = pixel_lock_crop(crop, scale)
        lw, lh = locked.size
        lpx = locked.load()
        pts = [(x, y) for y in range(lh) for x in range(lw) if lpx[x, y][3] > 0]
        if not pts:
            continue
        min_y = min(p[1] for p in pts)
        max_y = max(p[1] for p in pts)
        y_mid = int(min_y + 0.45 * (max_y - min_y))
        torso_xs = [p[0] for p in pts if p[1] >= y_mid]
        cx_local = statistics.median(torso_xs) if torso_xs else (sum(p[0] for p in pts) / len(pts))
        bot_local = max_y

        stance_dx = -4 if idx == 1 else (4 if idx == 5 else 0)
        paste_x = int(round((CELL_W * 0.5 + stance_dx) - cx_local))
        paste_y = int(FOOT_Y - bot_local)

        paste_x = max(1, min(CELL_W - lw - 1, paste_x))
        paste_y = max(1, min(CELL_H - lh - 1, paste_y))

        sheet.alpha_composite(locked, (idx * CELL_W + paste_x, paste_y))

    sheet = quantize_sheet_clean(sheet, colors=40)
    out_path = os.path.join(SPRITE_DIR, f"battle_{hid}.png")
    sheet.save(out_path, optimize=True)
    print(f"[Hero {hid}] Saved {out_path} ({sheet.size}, idle_h={idle_h}, scale={scale:.4f})")
    return idle_left, sheet


def main():
    scale_vis = 3
    row_h = CELL_H * scale_vis + 24
    col_w = CELL_W * scale_vis
    qa = Image.new("RGBA", (col_w * 9 + 20, row_h * 5 + 32), (20, 26, 36, 255))
    draw = ImageDraw.Draw(qa)

    headers = ["LIVE IDLE (ref)"] + [f"{i}:{n}" for i, n in enumerate(POSE_NAMES)]
    for ci, htxt in enumerate(headers):
        draw.text((10 + ci * col_w + 16, 8), htxt, fill=(255, 224, 130, 255))

    for hid in range(1, 6):
        idle_left, sheet = process_hero(hid)
        ry = 32 + (hid - 1) * row_h
        base_y_vis = ry + FOOT_Y * scale_vis
        draw.line([(10, base_y_vis), (col_w * 9 + 10, base_y_vis)], fill=(80, 140, 220, 140), width=1)

        idle_cell = Image.new("RGBA", (CELL_W, CELL_H), (0, 0, 0, 0))
        ibb = idle_left.getbbox()
        idle_bot = ibb[3] - 1 if ibb else 54
        idle_cell.alpha_composite(idle_left, ((CELL_W - 64) // 2, FOOT_Y - idle_bot))
        qa.alpha_composite(idle_cell.resize((col_w, CELL_H * scale_vis), Image.Resampling.NEAREST), (10, ry))

        for pi in range(8):
            cell = sheet.crop((pi * CELL_W, 0, (pi + 1) * CELL_W, CELL_H))
            qa.alpha_composite(cell.resize((col_w, CELL_H * scale_vis), Image.Resampling.NEAREST), (10 + (pi + 1) * col_w, ry))

    qa_out = os.path.join(RAW_DIR, "battle_poses_locked_qa.png")
    qa.save(qa_out)
    print("Saved QA sheet:", qa_out)


if __name__ == "__main__":
    main()
