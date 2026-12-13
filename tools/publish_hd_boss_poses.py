"""
Pixel-lock Giant HD-2D Boss 12-frame continuous action sheet at 1.75x Hero texel density for the close-up,
with strict anatomical face/torso anchor registration (zero horizontal/vertical teleporting!)
and frame-aware NeoPixel normal + micro-specular map baking.

12-Frame Continuous Strip (4032x294 = 12 x 336x294):
  0: Idle_A       (Standing breath frame 1)
  1: Idle_B       (Standing breath frame 2 - cape & hair gently alive)
  2: IntroShroud  (Gothic witch entrance shrouded behind cloak, cold eyes peeking)
  3: IntroReveal  (Aristocratic cloak unfurl, upturned curved fingers cradling witch-fire)
  4: Curl         (Draw the wrist toward the chest)
  5: Lift         (One hand draws the wind upward)
  6: Recover      (Lower wrist as cloak settles)
  7: ToStrike     (Smooth anticipation windup Idle/Charge -> Strike)
  8: Strike       (Sharp forward spell-bolt strike)
  9: Flick        (Wrist turns outward)
 10: Release      (Point toward target)
 11: Hurt         (Weighty anchored impact recoil)
"""
import math
import os
import statistics
from collections import deque
from PIL import Image, ImageDraw

CELL_W = 336
CELL_H = 294
FOOT_Y = 287       # Locked ground line for ALL 12 frames (levitation handled smoothly in C#!)
ANCHOR_X = 168      # Locked spine/face X axis inside 336px cell

# (name, raw_path, head_to_boot_ratio, spine_lean_dx)
# Reference Idle_A has head_to_boot ~ 112px (total standing silhouette ~134px = 2.06m @ 65.1px/m)
REF_HEAD_TO_BOOT = 192.5

POSE_SPECS = [
    ("Idle_A", "builds/tmp_boss_poses/v7_0.png", 1.01, 0),
    ("Idle_B", "builds/tmp_boss_poses/v7_5.png", 1.01, 0),
    ("IntroShroud", "builds/tmp_boss_poses/raw_intro_shroud.png",  1.01,  0),
    ("IntroReveal", "builds/tmp_boss_poses/raw_intro_reveal.png",  1.01,  0),
    ("Curl", "builds/tmp_boss_poses/v7_1.png", 1.01, 0),
    ("Lift", "builds/tmp_boss_poses/v7_2.png", 1.01, 0),
    ("Recover", "builds/tmp_boss_poses/v7_6.png", 1.01, 0),
    ("ToStrike",    "builds/tmp_boss_poses/raw_2a_to_strike.png",  0.99,  0),
    ("Strike",      "builds/tmp_boss_poses/raw_2_strike.png",      0.95,  3),
    ("Flick", "builds/tmp_boss_poses/v7_3.png", 1.01, 0),
    ("Release", "builds/tmp_boss_poses/v7_4.png", 1.01, 0),
    ("Hurt",        "builds/tmp_boss_poses/raw_4_hurt.png",        0.97, -3),
]


def remove_detached_islands(im, min_frac=0.20):
    """Keep only connected opaque components >= min_frac of largest body (strips stray sparks)."""
    w, h = im.size
    ds = 4
    sw, sh = max(1, w // ds), max(1, h // ds)
    alpha_s = im.split()[3].resize((sw, sh), Image.Resampling.BILINEAR)
    ap = alpha_s.load()
    grid = [[ap[x, y] >= 140 for x in range(sw)] for y in range(sh)]
    vis = [[False] * sw for _ in range(sh)]
    comps = []
    for y in range(sh):
        for x in range(sw):
            if grid[y][x] and not vis[y][x]:
                q = deque([(x, y)])
                vis[y][x] = True
                pts = []
                while q:
                    cx, cy = q.popleft()
                    pts.append((cx, cy))
                    for dx, dy in ((1,0),(-1,0),(0,1),(0,-1),(1,1),(-1,-1),(1,-1),(-1,1)):
                        nx, ny = cx + dx, cy + dy
                        if 0 <= nx < sw and 0 <= ny < sh and grid[ny][nx] and not vis[ny][nx]:
                            vis[ny][nx] = True
                            q.append((nx, ny))
                comps.append(pts)
    if not comps:
        return im
    max_len = max(len(c) for c in comps)
    keep = set()
    for c in comps:
        if len(c) >= max(4, int(max_len * min_frac)):
            keep.update(c)
    out = im.copy()
    px = out.load()
    for y in range(h):
        sy = min(sh - 1, y // ds)
        for x in range(w):
            sx = min(sw - 1, x // ds)
            if (sx, sy) not in keep:
                px[x, y] = (0, 0, 0, 0)
    return out


def detect_face_and_torso_anchor(crop_im):
    """
    Detect her warm-peach face center (x, y) and overall torso spine X from cropped raw RGBA.
    Far more stable than cloak/foot bbox which swings +-25px when her cape or legs move!
    """
    w, h = crop_im.size
    # Work on a fast 4x downsampled copy for robust cluster detection
    sw, sh = max(24, w // 4), max(24, h // 4)
    small = crop_im.resize((sw, sh), Image.Resampling.BILINEAR)
    px = small.load()

    skin_pts = []
    torso_pts = []
    for y in range(sh):
        for x in range(sw):
            r, g, b, a = px[x, y]
            if a < 160:
                continue
            # Warm peach skin (face / chest / legs)
            if r >= 175 and g >= 125 and b >= 95 and (r - b) >= 22 and (r - g) <= 75 and g >= b:
                skin_pts.append((x, y))
            # Purple corset / bodice core (mid-body 24%..55% height)
            if int(sh * 0.22) <= y <= int(sh * 0.56):
                if r >= 75 and b >= 85 and g < r - 12 and g < b - 10:
                    torso_pts.append((x, y))

    # Top skin cluster = FACE (take upper 35% of skin Y range, ignoring raised fingers at extreme left/right!)
    face_x = sw * 0.5
    face_y = sh * 0.18
    if skin_pts:
        # Filter out extreme horizontal hands (outside central 22%..78% width) when finding face
        central_skin = [p for p in skin_pts if sw * 0.22 <= p[0] <= sw * 0.78]
        use_skin = central_skin if len(central_skin) >= 12 else skin_pts
        ys_sorted = sorted(p[1] for p in use_skin)
        y_top = ys_sorted[max(0, int(len(ys_sorted) * 0.03))]
        # Face pixels lie within 13% of body height below the top-most central skin pixel
        face_band = [p for p in use_skin if p[1] <= y_top + sh * 0.13]
        if face_band:
            face_x = statistics.median(p[0] for p in face_band)
            face_y = statistics.median(p[1] for p in face_band)

    # Blend face X (60%) + corset torso X (40%) for rock-solid spine anchor!
    spine_x = face_x
    if len(torso_pts) >= 10:
        corset_x = statistics.median(p[0] for p in torso_pts)
        spine_x = face_x * 0.55 + corset_x * 0.45

    # Convert back to crop_im pixel coordinates
    return (spine_x * (w / float(sw)), face_y * (h / float(sh)), float(h))


def sample_pixel_lock(crop_im, dst_w, dst_h):
    """Crisp block-center median pixel-lock sampling with hard alpha edge (zero blurry anti-alias halo)."""
    cw, ch = crop_im.size
    src = crop_im.load()
    out = Image.new("RGBA", (dst_w, dst_h), (0, 0, 0, 0))
    dst = out.load()
    sx = cw / float(dst_w)
    sy = ch / float(dst_h)
    for ty in range(dst_h):
        y0 = max(0, int((ty + 0.20) * sy))
        y1 = min(ch, max(y0 + 1, int((ty + 0.80) * sy) + 1))
        for tx in range(dst_w):
            x0 = max(0, int((tx + 0.20) * sx))
            x1 = min(cw, max(x0 + 1, int((tx + 0.80) * sx) + 1))
            total = 0
            rs, gs, bs = [], [], []
            for yy in range(y0, y1):
                for xx in range(x0, x1):
                    r, g, b, a = src[xx, yy]
                    total += 1
                    if a >= 128:
                        rs.append(r); gs.append(g); bs.append(b)
            if total > 0 and (len(rs) / float(total)) >= 0.44:
                dst[tx, ty] = (
                    int(statistics.median(rs)),
                    int(statistics.median(gs)),
                    int(statistics.median(bs)),
                    255,
                )
    px = out.load()
    kill = []
    for y in range(dst_h):
        for x in range(dst_w):
            if px[x, y][3] == 0:
                continue
            nb = 0
            for dx, dy in ((1,0),(-1,0),(0,1),(0,-1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < dst_w and 0 <= ny < dst_h and px[nx, ny][3] > 0:
                    nb += 1
            if nb == 0:
                kill.append((x, y))
    for x, y in kill:
        px[x, y] = (0, 0, 0, 0)
    return out


def quantize_shared_palette(strip_im, max_colors=48):
    """Apply one shared MEDIANCUT palette (dither=NONE) across all 12 frames so colors never flicker."""
    w, h = strip_im.size
    px = strip_im.load()
    opaque_rgb = []
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a >= 128:
                opaque_rgb.append((r, g, b))
    if not opaque_rgb:
        return strip_im
    side = int(math.ceil(math.sqrt(len(opaque_rgb))))
    tmp = Image.new("RGB", (side, side), opaque_rgb[0])
    tmp.putdata(opaque_rgb + [opaque_rgb[0]] * (side * side - len(opaque_rgb)))
    pal_im = tmp.quantize(colors=max_colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    pal_raw = pal_im.getpalette()[:max_colors * 3]
    palette = [(pal_raw[i], pal_raw[i+1], pal_raw[i+2]) for i in range(0, len(pal_raw), 3)]

    cache = {}
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    opx = out.load()
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a < 128:
                continue
            key = (r, g, b)
            best = cache.get(key)
            if best is None:
                bd = 10**9
                for pr, pg, pb in palette:
                    d = (r - pr)*(r - pr)*2 + (g - pg)*(g - pg)*4 + (b - pb)*(b - pb)*3
                    if d < bd:
                        bd = d; best = (pr, pg, pb)
                cache[key] = best
            opx[x, y] = (best[0], best[1], best[2], 255)
    return out


def bake_frame_aware_neopixel_normal(strip_im, cols=10):
    """Exact frame-aware NeoPixel normal + micro-specular map baker matching bake_neopixel_maps.mjs."""
    w, h = strip_im.size
    fw = w // cols
    px = strip_im.load()
    nrm = Image.new("RGBA", (w, h), (128, 128, 255, 0))
    npx = nrm.load()

    for c in range(cols):
        x0 = c * fw
        lum = [[0.0] * fw for _ in range(h)]
        occ = [[False] * fw for _ in range(h)]
        for y in range(h):
            for lx in range(fw):
                r, g, b, a = px[x0 + lx, y]
                if a >= 128:
                    occ[y][lx] = True
                    lum[y][lx] = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0

        for y in range(h):
            for lx in range(fw):
                if not occ[y][lx]:
                    continue
                xl = lx
                while xl > 0 and occ[y][xl - 1]:
                    xl -= 1
                xr = lx
                while xr < fw - 1 and occ[y][xr + 1]:
                    xr += 1
                span = max(1, xr - xl)
                u = ((lx - xl) / float(span)) * 2.0 - 1.0

                l_l = lum[y][lx - 1] if (lx > 0 and occ[y][lx - 1]) else lum[y][lx]
                l_r = lum[y][lx + 1] if (lx < fw - 1 and occ[y][lx + 1]) else lum[y][lx]
                l_u = lum[y - 1][lx] if (y > 0 and occ[y - 1][lx]) else lum[y][lx]
                l_d = lum[y + 1][lx] if (y < h - 1 and occ[y + 1][lx]) else lum[y][lx]

                nx = u * 0.42 + (l_l - l_r) * 0.55
                ny = (l_u - l_d) * 0.55 + 0.12
                nz = math.sqrt(max(0.18, 1.0 - min(0.82, nx * nx + ny * ny)))
                inv = 1.0 / math.sqrt(nx * nx + ny * ny + nz * nz)
                nx *= inv; ny *= inv; nz *= inv

                r, g, b, _ = px[x0 + lx, y]
                mx = max(r, g, b); mn = min(r, g, b)
                sat = (mx - mn) / float(mx) if mx > 0 else 0.0
                l = lum[y][lx]
                spec = int(max(42, min(240, (l * 0.65 + (1.0 - abs(sat - 0.5)) * 0.35) * 210)))

                npx[x0 + lx, y] = (
                    int(max(0, min(255, round((nx * 0.5 + 0.5) * 255)))),
                    int(max(0, min(255, round((ny * 0.5 + 0.5) * 255)))),
                    int(max(0, min(255, round((nz * 0.5 + 0.5) * 255)))),
                    spec,
                )
    return nrm


def bake_witch_exit(source, inbetweens):
    """Register both 4x2 Nano Banana 3 sheets at the same scale and floor."""
    keys = Image.open(source).convert("RGBA")
    fall = Image.open(inbetweens).convert("RGBA")
    if keys.size != (5440, 3060) or fall.size != keys.size:
        raise ValueError("Expected two 5440 x 3060 transparent source sheets")
    # Sheet, cell index, planted boot or pelvis X, ground Y in source pixels.
    cels = [
        (keys, 0, 750, 1512), (keys, 1, 750, 1512), (keys, 2, 747, 1512),
        (keys, 3, 681, 1512), (keys, 4, 688, 1502), (keys, 5, 651, 1502),
        (fall, 2, 660, 1497), (fall, 3, 674, 1483), (keys, 6, 686, 1476),
        (fall, 5, 680, 1477), (fall, 6, 686, 1461), (keys, 7, 690, 1465),
    ]
    strip = Image.new("RGBA", (len(cels) * CELL_W, CELL_H))
    scale = 225.0 / 1512
    for i, (sheet, index, center, floor) in enumerate(cels):
        x, y = (index % 4) * 1360, (index // 4) * 1530
        cel = sheet.crop((x, y, x + 1360, y + 1530))
        locked = sample_pixel_lock(cel, round(1360 * scale), round(1530 * scale))
        strip.alpha_composite(locked, (i*CELL_W + ANCHOR_X - round(center*scale),
                                      FOOT_Y - round(floor*scale)))
    strip = quantize_shared_palette(strip, max_colors=64)
    normal = bake_frame_aware_neopixel_normal(strip, cols=len(cels))
    strip.save("unity/Assets/Resources/HD/fighter/boss_battle_16_exit.png")
    normal.save("unity/Assets/Resources/NeoPixelNormals/HD/fighter/boss_battle_16_exit_nrm.png")


def main():
    cols = len(POSE_SPECS)
    strip = Image.new("RGBA", (CELL_W * cols, CELL_H), (0, 0, 0, 0))
    audit_rows = []

    for i, (name, raw_path, htb_ratio, lean_dx) in enumerate(POSE_SPECS):
        raw = Image.open(raw_path).convert("RGBA")
        cleaned = remove_detached_islands(raw, min_frac=0.18)
        bbox = cleaned.getbbox()
        crop = cleaned.crop(bbox)
        spine_x_raw, face_y_raw, crop_h = detect_face_and_torso_anchor(crop)

        # Scale strictly by anatomical head-to-boot height so head & torso NEVER shrink or grow between poses!
        raw_head_to_boot = max(crop_h * 0.55, crop_h - face_y_raw)
        target_htb = REF_HEAD_TO_BOOT * htb_ratio
        scale_f = target_htb / raw_head_to_boot

        dst_h = int(round(crop.height * scale_f))
        dst_w = int(round(crop.width * scale_f))
        # Soft clamp inside cell bounds while keeping aspect intact
        if dst_h > CELL_H - 6:
            shrink = (CELL_H - 6) / float(dst_h)
            dst_h = CELL_H - 6
            dst_w = int(round(dst_w * shrink))
            scale_f *= shrink
        if dst_w > CELL_W - 6:
            shrink = (CELL_W - 6) / float(dst_w)
            dst_w = CELL_W - 6
            dst_h = int(round(dst_h * shrink))
            scale_f *= shrink

        # All v7 gestures share the reveal drawing's original 1024px canvas.
        # Pin to one coordinate grid so moving fabric never changes skeleton scale.
        if "/v7_" in raw_path or name == "IntroReveal":
            assert raw.size == (1024, 1024)
            crop = cleaned
            dst_w = dst_h = 228
            scale_f = dst_w / 1024.0
            spine_x_raw = 526
            face_y_raw = 148
        locked = sample_pixel_lock(crop, dst_w, dst_h)
        spine_x_locked = int(round(spine_x_raw * scale_f))
        face_y_locked = int(round(face_y_raw * scale_f))

        paste_local_x = ANCHOR_X + round(lean_dx * 1.75) - spine_x_locked
        paste_local_x = max(2, min(CELL_W - dst_w - 2, paste_local_x))
        paste_local_y = max(2, FOOT_Y - dst_h)

        if "/v7_" in raw_path or name == "IntroReveal":
            paste_local_y = FOOT_Y - round(1010 * scale_f)
        strip.alpha_composite(locked, (i * CELL_W + paste_local_x, paste_local_y))
        foot = paste_local_y + locked.getbbox()[3]
        final_spine_x = paste_local_x + spine_x_locked
        final_face_y = paste_local_y + face_y_locked
        audit_rows.append((i, name, locked.size, final_spine_x, final_face_y, foot))
        print(f"  Frame {i:2d} ({name:9s}): crop={crop.size} -> locked={locked.size} spineX={final_spine_x:3d} (target {ANCHOR_X+lean_dx:3d}) faceY={final_face_y:3d} footY={foot:3d}")

    strip_q = quantize_shared_palette(strip, max_colors=96)
    out_sheet = "unity/Assets/Resources/HD/fighter/boss_battle_16.png"
    os.makedirs(os.path.dirname(out_sheet), exist_ok=True)
    strip_q.save(out_sheet)
    print(f"Saved {cols}-frame anchor-locked giant Boss sheet -> {out_sheet} ({strip_q.size})")

    nrm = bake_frame_aware_neopixel_normal(strip_q, cols=cols)
    out_nrm = "unity/Assets/Resources/NeoPixelNormals/HD/fighter/boss_battle_16_nrm.png"
    os.makedirs(os.path.dirname(out_nrm), exist_ok=True)
    nrm.save(out_nrm)
    print(f"Baked {cols}-frame NeoPixel normal map -> {out_nrm} ({nrm.size})")

    # Build 2x6 crisp 2x NEAREST QA sheet with cyan spine crosshair + green ground baseline + face guide!
    sc = 1
    cw_s, ch_s = CELL_W * sc, CELL_H * sc
    hdr_h = 34
    grid_cols = 6
    grid_rows = (cols + grid_cols - 1) // grid_cols
    qa = Image.new("RGBA", (cw_s * grid_cols, (ch_s + hdr_h) * grid_rows), (20, 24, 36, 255))
    draw = ImageDraw.Draw(qa)

    ref_face_y = audit_rows[0][4]
    for i, name, sz, spx, fy, fty in audit_rows:
        r = i // grid_cols
        c = i % grid_cols
        ox = c * cw_s
        oy = r * (ch_s + hdr_h)
        draw.rectangle([ox, oy, ox + cw_s - 1, oy + hdr_h - 1], fill=(30, 34, 48, 255))
        draw.text((ox + 10, oy + 10), f"{i}: {name} | spineX={spx} faceY={fy} footY={fty}", fill=(248, 232, 180, 255))
        # Guides: ground baseline, cyan spine axis, faint gold Idle face height line
        draw.line([(ox, oy + hdr_h + FOOT_Y * sc), (ox + cw_s, oy + hdr_h + FOOT_Y * sc)], fill=(70, 140, 110, 255), width=2)
        draw.line([(ox + ANCHOR_X * sc, oy + hdr_h), (ox + ANCHOR_X * sc, oy + hdr_h + ch_s)], fill=(50, 170, 220, 150), width=1)
        draw.line([(ox, oy + hdr_h + ref_face_y * sc), (ox + cw_s, oy + hdr_h + ref_face_y * sc)], fill=(200, 175, 90, 140), width=1)
        cell_im = strip_q.crop((i * CELL_W, 0, (i + 1) * CELL_W, CELL_H)).resize((cw_s, ch_s), Image.Resampling.NEAREST)
        qa.alpha_composite(cell_im, (ox, oy + hdr_h))
        draw.rectangle([ox, oy, ox + cw_s - 1, oy + hdr_h + ch_s - 1], outline=(52, 58, 78, 255), width=1)

    out_qa = "builds/tmp_boss_poses/qa_boss_battle_16.png"
    qa.save(out_qa)
    print(f"Saved {grid_rows}x{grid_cols} anchor-audit QA sheet -> {out_qa} ({qa.size})")

    # Also build an animated preview GIF cycling IntroShroud -> IntroReveal -> Idle -> Charge -> Release -> Strike -> Hurt!
    seq = [2, 2, 3, 3, 3, 4, 0, 1, 0, 3, 4, 5, 5, 9, 10, 10, 6, 0, 7, 8, 8, 7, 0, 11, 11, 0]
    gif_frames = []
    for idx in seq:
        bg = Image.new("RGBA", (cw_s, ch_s), (22, 26, 38, 255))
        d = ImageDraw.Draw(bg)
        d.line([(0, FOOT_Y * sc), (cw_s, FOOT_Y * sc)], fill=(70, 130, 100, 255), width=2)
        d.line([(ANCHOR_X * sc, 0), (ANCHOR_X * sc, ch_s)], fill=(50, 140, 190, 120), width=1)
        cell_im = strip_q.crop((idx * CELL_W, 0, (idx + 1) * CELL_W, CELL_H)).resize((cw_s, ch_s), Image.Resampling.NEAREST)
        bg.alpha_composite(cell_im, (0, 0))
        d.text((10, 8), f"Frame {idx}: {POSE_SPECS[idx][0]}", fill=(255, 240, 180, 255))
        gif_frames.append(bg.convert("RGB"))
    gif_path = "builds/tmp_boss_poses/qa_witch_motion_test.gif"
    gif_frames[0].save(gif_path, save_all=True, append_images=gif_frames[1:], duration=170, loop=0)
    print(f"Saved motion test GIF -> {gif_path}")


if __name__ == "__main__":
    import sys
    if sys.argv[1:2] == ["--witch-exit"]:
        if len(sys.argv) != 4:
            sys.exit("Usage: --witch-exit <keyframes.png> <inbetweens.png>")
        bake_witch_exit(sys.argv[2], sys.argv[3])
    else:
        main()
