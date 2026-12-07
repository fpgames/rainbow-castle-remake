#!/usr/bin/env python3
"""
Unified 4-Column HD-2D Pixel-Art Walk & Idle Optimizer (v3)

Optimizes all 17 approved NeoPixel HD-2D character sheets (#1-#5 heroes, #11-#17 & #19-#23 NPCs)
into a rock-solid 4x4 (128x192, 32x48 per cell) layout while preserving 100% of every
character's approved face, hair, colors, outfit, accessories, and pixel-art identity:

  Col 0 = Idle Stand A  (neutral grounded standing pose, planted at y=45, centered on anatomical spine x=15.5)
  Col 1 = Idle Breath B (gentle +1 HD px upper-body exhale, feet 100% locked at y=45)
  Col 2 = Walk Stride A (+1 HD px walk bob, grounded at y=45, crisp opposite arm/leg stride)
  Col 3 = Walk Stride B (+1 HD px walk bob, grounded at y=45, true full-width opposite scissor stride & arm counter-swing)

Row convention (matching RC1 & HD2DBillboardSprite):
  Row 0 = Up (Back)
  Row 1 = Right
  Row 2 = Down (Front)
  Row 3 = Left (exact horizontal mirror of Row 1, column-for-column)

Key v3 improvements over v2:
  1. Zero cross-direction drift & teleport:
     - Universal ground contact line y=45 across all 17 characters, 4 directions, and 4 columns.
     - True anatomical spine/foot centering (excluding trailing capes, braids, plumes, bandana tails, and staffs)
       so turning Left <-> Right or Front <-> Side rotates in place instead of teleporting 3-7 px.
     - Surgical interior seam-row harmonization (never touching face/eyes/outlines) eliminating 2-5 px
       height jumps when turning between Front/Back and Side views.
  2. Natural classic JRPG pixel-art walk feel:
     - Universal +1 HD px walk bob on Stride A & Stride B (replacing stiff 0px gliding and stompy +2px bob).
     - Front/Back: smooth +/-1px + depth-shaded arm counter-swing (no shoulder tearing / rubber-band stretching),
       intact-boot 2px leg lifts (no harsh flat black cuts), and continuous flowing capes/dresses
       (never slicing Ada's, Akai's, King's, or Princess's cape/dress in half).
     - Side Stride B: full-width scissor legs with swapped near/far depth layering (no leg-pinching blobs!)
       plus genuine articulated forward-swinging near arm (replacing smeared torso arms / frozen dress arms).
     - Dedicated natural walking-stick gait for #17 Sage and 4-beat quadruped gait for #23 White Cat.
"""

import argparse
import os
from PIL import Image

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
DEFAULT_SRC_DIR = os.path.join(REPO_ROOT, "project-hub", "screenshots", "walk_audit", "before_fix")
UNITY_SPRITE_DIR = os.path.join(REPO_ROOT, "unity", "Assets", "Resources", "HD", "sprite")
DEFAULT_OUT_DIR = os.path.join(REPO_ROOT, "project-hub", "screenshots", "walk_audit", "v3_preview")

GROUND_Y = 45  # Exact inclusive lowest opaque sole row across ALL 17 chars, ALL 4 dirs, ALL 4 cols!

# Per-character anatomical configuration (measured on 5x pixel-ruler sheets; preserves 100% character design)
CHAR_CFG = {
    1: dict(
        kind="hero_cape",
        arm_y=24, arm_bot=35, hip_y=34, leg_start_y=36, torso_hw=8,
        front_leg_hw=10, leg_tuck_px=2, duck_toe_trim=0, align_to_shin=True,
        side_head_y=23, side_hip_y=35, side_arm_y=23, side_arm_bot=35,
        side_shoulder_x=14, side_arm_mode="idle_shear", side_arm_reach=3.0,
        side_trim_ys=[], rt_dx=1,
        back_cape=True, back_cape_bot=41, hero_old_bob=2,
    ),
    2: dict(
        kind="dress",
        arm_y=24, arm_bot=34, hip_y=32, leg_start_y=35, torso_hw=8,
        side_head_y=22, side_hip_y=33, side_arm_y=23, side_arm_bot=35,
        side_shoulder_x=14, side_arm_mode="idle_shear", side_arm_reach=3.0,
        side_trim_ys=[], rt_dx=0,
        braid_hue="orange",
    ),
    3: dict(
        kind="legged",
        arm_y=25, arm_bot=35, hip_y=34, leg_start_y=36, torso_hw=8,
        leg_tuck_px=2, duck_toe_trim=1,
        side_head_y=22, side_hip_y=35, side_arm_y=24, side_arm_bot=35,
        side_shoulder_x=15, side_arm_mode="reflect_back",
        side_trim_ys=[], rt_dx=-1,
    ),
    4: dict(
        kind="legged",
        arm_y=25, arm_bot=35, hip_y=33, leg_start_y=36, torso_hw=8,
        leg_tuck_px=2, duck_toe_trim=1,
        side_head_y=22, side_hip_y=34, side_arm_y=24, side_arm_bot=35,
        side_shoulder_x=16, side_arm_mode="reflect_back",
        side_trim_ys=[], rt_dx=-1,
    ),
    5: dict(
        kind="hero_cape",
        arm_y=25, arm_bot=35, hip_y=34, leg_start_y=36, torso_hw=8,
        front_leg_hw=10, leg_tuck_px=2, duck_toe_trim=0, align_to_shin=True,
        side_head_y=22, side_hip_y=35, side_arm_y=24, side_arm_bot=35,
        side_shoulder_x=14, side_arm_mode="ada_back_swing",
        side_trim_ys=[37], target_side_h=45, rt_dx=1,
        back_cape=True, back_cape_bot=42, hero_old_bob=2,
    ),
    11: dict(
        kind="cloak_boots",
        arm_y=25, arm_bot=36, hip_y=34, leg_start_y=37, torso_hw=8,
        front_leg_hw=6, leg_tuck_px=1, duck_toe_trim=1,
        side_head_y=22, side_hip_y=35, side_arm_y=24, side_arm_bot=35,
        side_shoulder_x=15, side_arm_mode="idle_shear",
        side_trim_ys=[32, 42], target_side_h=44, rt_dx=1,
        back_cape=True, back_cape_full=True,
    ),
    12: dict(
        kind="cloak_boots",
        arm_y=25, arm_bot=36, hip_y=34, leg_start_y=37, torso_hw=8,
        front_leg_hw=6, leg_tuck_px=1, duck_toe_trim=0,
        side_head_y=22, side_hip_y=35, side_arm_y=24, side_arm_bot=35,
        side_shoulder_x=15, side_arm_mode="idle_shear",
        side_trim_ys=[], rt_dx=0,
        back_cape=True, back_cape_bot=41,
    ),
    13: dict(
        kind="legged",
        arm_y=25, arm_bot=35, hip_y=34, leg_start_y=36, torso_hw=8,
        leg_tuck_px=2, duck_toe_trim=1,
        side_head_y=22, side_hip_y=35, side_arm_y=24, side_arm_bot=35,
        side_shoulder_x=15, side_arm_mode="reflect_back",
        side_trim_ys=[40], target_side_h=46, rt_dx=-1,
        back_cape=True, back_cape_bot=40,
    ),
    14: dict(
        kind="dress",
        arm_y=25, arm_bot=34, hip_y=32, leg_start_y=35, torso_hw=8,
        side_head_y=22, side_hip_y=33, side_arm_y=24, side_arm_bot=34,
        side_shoulder_x=15, side_arm_mode="idle_shear", side_arm_reach=3.0,
        side_trim_ys=[], rt_dx=0,
        braid_back_x=10,
    ),
    15: dict(
        kind="legged",
        arm_y=24, arm_bot=35, hip_y=34, leg_start_y=36, torso_hw=8,
        leg_tuck_px=2, duck_toe_trim=1,
        side_head_y=22, side_hip_y=35, side_arm_y=24, side_arm_bot=35,
        side_shoulder_x=17, side_arm_mode="reflect_back",
        side_trim_ys=[38], target_side_h=45, rt_dx=-2,
    ),
    16: dict(
        kind="dress",
        arm_y=25, arm_bot=34, hip_y=32, leg_start_y=35, torso_hw=8,
        side_head_y=22, side_hip_y=33, side_arm_y=24, side_arm_bot=34,
        side_shoulder_x=15, side_arm_mode="idle_shear", side_arm_reach=3.0,
        side_trim_ys=[], rt_dx=0,
        braid_back_x=10,
    ),
    17: dict(
        kind="sage",
        arm_y=25, arm_bot=35, hip_y=34, leg_start_y=36, torso_hw=8,
        side_head_y=22, side_hip_y=34, side_arm_y=24, side_arm_bot=35,
        side_shoulder_x=14, side_arm_mode="sage_staff",
        side_trim_ys=[31, 34, 38], target_side_h=43, rt_dx=3,
    ),
    19: dict(
        kind="legged",
        arm_y=28, arm_bot=36, hip_y=36, leg_start_y=38, torso_hw=7,
        leg_tuck_px=1, duck_toe_trim=1,
        side_head_y=26, side_hip_y=37, side_arm_y=28, side_arm_bot=36,
        side_shoulder_x=15, side_arm_mode="reflect_back",
        side_trim_ys=[], rt_dx=0,
    ),
    20: dict(
        kind="legged",
        arm_y=25, arm_bot=35, hip_y=34, leg_start_y=36, torso_hw=8,
        leg_tuck_px=2, duck_toe_trim=1,
        side_head_y=23, side_hip_y=35, side_arm_y=25, side_arm_bot=35,
        side_shoulder_x=15, side_arm_mode="reflect_back",
        side_trim_ys=[28, 37], target_side_h=44, rt_dx=0,
    ),
    21: dict(
        kind="legged",
        arm_y=25, arm_bot=35, hip_y=35, leg_start_y=37, torso_hw=8,
        leg_tuck_px=1, duck_toe_trim=1,
        side_head_y=23, side_hip_y=35, side_arm_y=25, side_arm_bot=35,
        side_shoulder_x=15, side_arm_mode="reflect_back",
        side_trim_ys=[3, 26, 37, 41], target_side_h=42, rt_dx=0,
    ),
    22: dict(
        kind="legged",
        arm_y=25, arm_bot=35, hip_y=34, leg_start_y=36, torso_hw=8,
        leg_tuck_px=2, duck_toe_trim=1,
        side_head_y=22, side_hip_y=35, side_arm_y=24, side_arm_bot=35,
        side_shoulder_x=16, side_arm_mode="reflect_back",
        side_trim_ys=[42], target_side_h=45, rt_dx=-1,
        braid_back_x=9,
    ),
    23: dict(
        kind="cat",
        arm_y=30, arm_bot=38, hip_y=38, leg_start_y=39, torso_hw=8,
        side_head_y=28, side_hip_y=38, side_arm_y=30, side_arm_bot=38,
        side_shoulder_x=16, side_arm_mode="cat",
        side_trim_ys=[], rt_dx=1,
    ),
}


def is_opaque(px):
    return px[3] > 128


def luma(px):
    return 0.299 * px[0] + 0.587 * px[1] + 0.114 * px[2]


def is_dark_outline(px):
    return px[3] > 128 and luma(px) < 58


def is_orange_hair(px):
    return px[3] > 128 and px[0] > 135 and px[0] > px[2] + 45 and px[1] < px[0]


def scale_rgb(px, factor):
    if px[3] <= 128:
        return (0, 0, 0, 0)
    r = max(0, min(255, int(round(px[0] * factor))))
    g = max(0, min(255, int(round(px[1] * factor))))
    b = max(0, min(255, int(round(px[2] * factor))))
    return (r, g, b, 255)


def shift_image(im, dx, dy):
    w, h = im.size
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(im, (dx, dy))
    return out


def clean_floating_pixels(im):
    """Remove isolated 1px speckles with 0 opaque 4-neighbors."""
    w, h = im.size
    px = im.load()
    to_clear = []
    for y in range(h):
        for x in range(w):
            if px[x, y][3] <= 128:
                continue
            n = 0
            for ox, oy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                nx, ny = x + ox, y + oy
                if 0 <= nx < w and 0 <= ny < h and px[nx, ny][3] > 128:
                    n += 1
            if n == 0:
                to_clear.append((x, y))
    for x, y in to_clear:
        px[x, y] = (0, 0, 0, 0)
    return im


def get_bbox_opaque(im):
    w, h = im.size
    px = im.load()
    minx, maxx, miny, maxy = w, -1, h, -1
    for y in range(h):
        for x in range(w):
            if px[x, y][3] > 128:
                if x < minx: minx = x
                if x > maxx: maxx = x
                if y < miny: miny = y
                if y > maxy: maxy = y
    if maxx < minx:
        return None
    return (minx, miny, maxx, maxy)


def remove_seam_rows(im, drop_ys):
    """
    Surgically compact height by removing redundant interior horizontal rows (e.g., mid-robe or mid-shin),
    shifting upper pixels down toward the bottom so soles stay grounded and faces/outlines stay 100% crisp.
    """
    if not drop_ys:
        return im.copy()
    w, h = im.size
    drop_set = set(drop_ys)
    kept_rows = [y for y in range(h) if y not in drop_set]
    n_dropped = len(drop_set)
    src = im.load()
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    dst = out.load()
    # Pad n_dropped transparent rows at top, copy kept_rows below so bottom stays aligned!
    for i, sy in enumerate(kept_rows):
        dy = i + n_dropped
        if 0 <= dy < h:
            for x in range(w):
                dst[x, dy] = src[x, sy]
    return out


def straighten_front_back_legs(idle_a, cfg, row_idx):
    """
    Eliminate bow-legged / duck-footed ('八字 / 趴脚') leg splay on Front (Row 2) and Back (Row 0)
    legged characters while keeping 100% of head, torso, arms, cape flanks, boot colors, and design intact:
      - Progressively tucks splayed shins/boots inward toward centerline cx (from hip to sole),
        shrinking wide 7-10px horse-stance gaps to a natural, clean 2-4px parallel JRPG stance!
      - Trims outward-protruding sideways 'duck-toe' pixels into crisp forward-facing boots.
      - Idempotent: checks actual ankle inner gap so re-running never over-tucks already-straight legs!
    """
    tuck_px = cfg.get("leg_tuck_px", 0)
    if tuck_px <= 0:
        return idle_a
    if row_idx == 0 and cfg.get("back_cape_full", False):
        return idle_a

    w, h = idle_a.size
    apx = idle_a.load()
    cx, cx_int = get_torso_center_x(idle_a, cfg["arm_y"], cfg["hip_y"], cfg, row_idx)

    # Determine safe horizontal leg zone (excluding outer cape flanks on #1, #5, #11, #12 Front)
    max_hw = cfg.get("front_leg_hw", 12) if row_idx == 2 else 12
    is_back_cape = (row_idx == 0 and cfg.get("back_cape", False))
    y_start = (cfg.get("back_cape_bot", 41) + 1) if is_back_cape else (cfg["leg_start_y"] + 1)

    # Specialized vertical shin-center alignment for #1 Akai & #5 Ada Front (Row 2):
    # Aligns each boot/lower-shin row (y=41..45) strictly vertically underneath its thigh/knee center (y=38..40),
    # eliminating BOTH outward splay ('外八字') AND inward pigeon-toe bending ('内八字')!
    if row_idx == 2 and cfg.get("align_to_shin", False):
        # Measure thigh/knee center on y=38..40 strictly inside the leg column [cx_int-9 .. cx_int-2] / [cx_int+1 .. cx_int+9]
        def leg_band_cx(y0, y1, x0, x1):
            xs_all = []
            for y in range(y0, y1 + 1):
                rxs = [x for x in range(max(0, x0), min(w, x1)) if apx[x, y][3] > 128]
                if rxs:
                    xs_all.append((min(rxs) + max(rxs)) / 2.0)
            return sum(xs_all) / len(xs_all) if xs_all else None

        # Inner leg bounds (exclude outer cape flanks at x<=4 and x>=27!)
        lx0, lx1 = cx_int - 10, cx_int - 1
        rx0, rx1 = cx_int + 1, cx_int + 10
        knee_l = leg_band_cx(38, 40, lx0, lx1)
        knee_r = leg_band_cx(38, 40, rx0, rx1)
        boot_l = leg_band_cx(43, 45, lx0, lx1)
        boot_r = leg_band_cx(43, 45, rx0, rx1)
        if knee_l is None or knee_r is None or boot_l is None or boot_r is None:
            return idle_a
        # Idempotence: if boots are already aligned directly under knees (within 0.6px), leave untouched!
        if abs(knee_l - boot_l) <= 0.6 and abs(boot_r - knee_r) <= 0.6:
            return idle_a

        out = idle_a.copy()
        opx = out.load()
        # Shift ONLY lower leg & boot rows y=41..45 (strictly inside leg columns, preserving outer cape flanks!)
        # so every row's horizontal center matches knee_l / knee_r directly above it!
        for y in range(41, GROUND_Y + 1):
            # Left leg (exclude isolated outer cape tail separated by a transparent gap on the left!)
            l_all = [x for x in range(max(0, lx0), cx_int) if apx[x, y][3] > 128]
            # Keep only the contiguous component closest to cx_int (the actual leg/boot, NOT outer cape tip!)
            l_leg = []
            if l_all:
                cur = l_all[-1]
                for x in reversed(l_all):
                    if cur - x <= 1:
                        l_leg.append(x)
                        cur = x
                    else:
                        break
                l_leg.reverse()
            if l_leg:
                row_cx = (min(l_leg) + max(l_leg)) / 2.0
                # Shift smoothly toward knee_l (clamped so it NEVER overshoots past knee_l inward!)
                dx_l = max(0, min(2, int(round(knee_l - row_cx))))
                if dx_l > 0:
                    for x in l_leg:
                        opx[x, y] = (0, 0, 0, 0)
                    for x in l_leg:
                        nx = x + dx_l
                        if nx <= cx_int - 2:
                            opx[nx, y] = apx[x, y]

            # Right leg (contiguous component closest to cx_int, excluding outer cape tip!)
            r_all = [x for x in range(cx_int, min(w, rx1 + 1)) if apx[x, y][3] > 128]
            r_leg = []
            if r_all:
                cur = r_all[0]
                for x in r_all:
                    if x - cur <= 1:
                        r_leg.append(x)
                        cur = x
                    else:
                        break
            if r_leg:
                row_cx = (min(r_leg) + max(r_leg)) / 2.0
                dx_r = max(0, min(2, int(round(row_cx - knee_r))))
                if dx_r > 0:
                    for x in r_leg:
                        opx[x, y] = (0, 0, 0, 0)
                    for x in r_leg:
                        nx = x - dx_r
                        if nx >= cx_int + 1:
                            opx[nx, y] = apx[x, y]

        # Ensure crisp straight-forward sole symmetry (never slanted inward!) on y=45
        return clean_floating_pixels(out)

    # Idempotence check: measure inner gap between left and right boots on y=43..45
    left_inner_max = -1
    right_inner_min = w
    for y in range(43, GROUND_Y + 1):
        for x in range(max(0, cx_int - max_hw), cx_int):
            if apx[x, y][3] > 128 and x > left_inner_max:
                left_inner_max = x
        for x in range(cx_int, min(w, cx_int + max_hw + 1)):
            if apx[x, y][3] > 128 and x < right_inner_min:
                right_inner_min = x
    if left_inner_max < 0 or right_inner_min >= w:
        return idle_a
    inner_gap = right_inner_min - left_inner_max - 1
    if inner_gap <= 4:
        # Legs are already straight & cleanly parallel!
        return idle_a

    # Cap tuck so we ALWAYS preserve a clean >= 2px transparent gap between left and right boots!
    max_allowed_tuck = max(0, (inner_gap - 2) // 2)
    eff_tuck = min(tuck_px, max_allowed_tuck)
    if eff_tuck <= 0:
        return idle_a

    # Measure upper-shin outer edges (y = y_start .. min(42, y_start + 3)) to detect sideways duck-toes on y=43..45
    shin_outer_l = min(
        [x for y in range(max(cfg["hip_y"], 39), 43) for x in range(max(0, cx_int - max_hw), cx_int) if apx[x, y][3] > 128],
        default=cx_int - 6
    )
    shin_outer_r = max(
        [x for y in range(max(cfg["hip_y"], 39), 43) for x in range(cx_int, min(w, cx_int + max_hw + 1)) if apx[x, y][3] > 128],
        default=cx_int + 6
    )

    out = idle_a.copy()
    opx = out.load()

    # Clear leg zone [y_start .. GROUND_Y] inside max_hw before re-drawing straight parallel legs
    for y in range(y_start, GROUND_Y + 1):
        for x in range(max(0, cx_int - max_hw), min(w, cx_int + max_hw + 1)):
            opx[x, y] = (0, 0, 0, 0)

    # Progressively shift each leg row smoothly inward from y_start (knee/thigh) down to GROUND_Y (boot sole)
    span_y = max(1.0, float(GROUND_Y - y_start))
    duck_trim = cfg.get("duck_toe_trim", 0)

    for y in range(y_start, GROUND_Y + 1):
        t = (y - y_start) / span_y
        # Smooth progressive ramp from knee -> shin -> boot sole (zero jagged staircase!)
        if is_back_cape:
            row_tuck = min(2, eff_tuck)
        elif eff_tuck >= 3:
            if t < 0.30:
                row_tuck = 1
            elif t < 0.65:
                row_tuck = 2
            else:
                row_tuck = 3
        elif eff_tuck == 2:
            row_tuck = 1 if t < 0.42 else 2
        else:
            row_tuck = 0 if t < 0.35 else 1

        # Left leg (x < cx_int): shift RIGHT (+row_tuck)
        l_xs = [x for x in range(max(0, cx_int - max_hw), cx_int) if apx[x, y][3] > 128]
        if l_xs:
            # Clamp row_tuck so innermost pixel stays <= cx_int - 2 (keeps crisp >=2px center gap)
            lt = min(row_tuck, max(0, (cx_int - 2) - max(l_xs)))
            # Detect sideways duck-toe sticking out past shin_outer_l on boot rows y=43..45
            trim_l = (duck_trim if (y >= 43 and not is_back_cape and min(l_xs) < shin_outer_l) else 0)
            for x in l_xs:
                if trim_l > 0 and x == min(l_xs):
                    # Replace outermost protruding duck-toe pixel by moving its dark outline onto x+1
                    continue
                nx = x + lt
                if 0 <= nx < cx_int:
                    p = apx[x, y]
                    if trim_l > 0 and x == min(l_xs) + 1 and not is_dark_outline(p):
                        # Crisp dark outline caps the trimmed forward-facing outer boot edge!
                        opx[nx, y] = apx[min(l_xs), y] if is_dark_outline(apx[min(l_xs), y]) else scale_rgb(p, 0.35)
                    else:
                        opx[nx, y] = p

        # Right leg (x >= cx_int): shift LEFT (-row_tuck)
        r_xs = [x for x in range(cx_int, min(w, cx_int + max_hw + 1)) if apx[x, y][3] > 128]
        if r_xs:
            # Clamp row_tuck so innermost pixel stays >= cx_int + 1 (keeps crisp >=2px center gap)
            rt = min(row_tuck, max(0, min(r_xs) - (cx_int + 1)))
            trim_r = (duck_trim if (y >= 43 and not is_back_cape and max(r_xs) > shin_outer_r) else 0)
            for x in r_xs:
                if trim_r > 0 and x == max(r_xs):
                    continue
                nx = x - rt
                if cx_int <= nx < w:
                    p = apx[x, y]
                    if trim_r > 0 and x == max(r_xs) - 1 and not is_dark_outline(p):
                        opx[nx, y] = apx[max(r_xs), y] if is_dark_outline(apx[max(r_xs), y]) else scale_rgb(p, 0.35)
                    else:
                        opx[nx, y] = p

    # Smooth 1px hip join at y = y_start if shifting opened a 1px vertical corner notch
    if not is_back_cape and y_start > 1:
        for x in range(max(1, cx_int - max_hw), min(w - 1, cx_int + max_hw)):
            if opx[x, y_start][3] <= 128 and opx[x, y_start - 1][3] > 128 and opx[x, y_start + 1][3] > 128:
                opx[x, y_start] = opx[x, y_start + 1]

    return clean_floating_pixels(out)


def ground_and_center_front_back(im, cfg, row_idx):
    """
    Anchor planted soles strictly to GROUND_Y (45) and center the anatomical core/feet to x=15.5,
    ignoring asymmetric side props (such as #17 Sage's wooden staff).
    """
    w, h = im.size
    bb = get_bbox_opaque(im)
    if not bb:
        return im.copy()
    minx, miny, maxx, maxy = bb
    dy = GROUND_Y - maxy
    if miny + dy < 0:
        dy = -miny

    px = im.load()
    is_sage = (cfg["kind"] == "sage")
    fxs = []
    for y in range(max(0, maxy - 5), maxy + 1):
        for x in range(w):
            if is_sage and ((row_idx == 2 and x <= 7) or (row_idx == 0 and x >= 23)):
                continue
            if px[x, y][3] > 128:
                fxs.append(x)
    if fxs:
        fcx = (min(fxs) + max(fxs)) / 2.0
        dx = int(round(15.5 - fcx))
        # Clamp safely so ZERO pixels clip cell edges [0..31]
        dx = max(-minx, min((w - 1) - maxx, dx))
    else:
        dx = 0
    return shift_image(im, dx, dy)


def ground_side_pair(idle_a, stride_a, cfg):
    """
    Harmonize side height (optional surgical seam compaction, idempotent via max_side_h guard),
    lock planted soles strictly to GROUND_Y=45, and horizontally center both frames together
    by cfg['rt_dx'] (idempotent: only applies shift when feet are not already centered) so
    Left <-> Right rotates in place. Enforces exact +1 HD px walk bob on stride_a relative to idle_a!
    """
    w, h = idle_a.size
    trim_ys = cfg.get("side_trim_ys", [])

    # 1. Idempotent height harmonization: only remove seam rows if current height exceeds target
    bb_orig = get_bbox_opaque(idle_a)
    cur_h = (bb_orig[3] - bb_orig[1] + 1) if bb_orig else 0
    max_h = cfg.get("target_side_h")
    should_trim = bool(trim_ys) and (max_h is None or cur_h > max_h)
    c0 = remove_seam_rows(idle_a, trim_ys) if should_trim else idle_a.copy()
    c2 = remove_seam_rows(stride_a, trim_ys) if should_trim else stride_a.copy()

    # 2. Ground c0 strictly to GROUND_Y=45
    bb0 = get_bbox_opaque(c0)
    dy0 = (GROUND_Y - bb0[3]) if bb0 else 0
    if bb0 and bb0[1] + dy0 < 0:
        dy0 = -bb0[1]
    c0 = shift_image(c0, 0, dy0)

    # 3. Ground c2 strictly to GROUND_Y=45
    bb2 = get_bbox_opaque(c2)
    dy2 = (GROUND_Y - bb2[3]) if bb2 else 0
    if bb2 and bb2[1] + dy2 < 0:
        dy2 = -bb2[1]
    c2 = shift_image(c2, 0, dy2)

    # 4. Idempotent horizontal centering: compute shift needed to bring standing foot center to 15.5,
    #    bounded by safe margins and matching calibrated rt_dx direction
    bb0 = get_bbox_opaque(c0)
    bb2 = get_bbox_opaque(c2)
    p0_tmp = c0.load()
    fxs0 = [x for y in range(max(0, GROUND_Y - 5), GROUND_Y + 1) for x in range(w) if p0_tmp[x, y][3] > 128]
    fcx0 = (sum(fxs0) / len(fxs0)) if fxs0 else 15.5
    req_dx = int(round(15.5 - fcx0))
    # Respect manual cap from cfg['rt_dx'] magnitude when non-zero (prevents over-shifting asymmetrical silhouettes)
    cfg_dx = cfg.get("rt_dx", 0)
    if cfg_dx == 0:
        req_dx = 0
    elif (req_dx * cfg_dx) <= 0:
        req_dx = 0
    else:
        req_dx = max(-abs(cfg_dx), min(abs(cfg_dx), req_dx))
    min_safe = -min(bb0[0], bb2[0])
    max_safe = (w - 1) - max(bb0[2], bb2[2])
    dx = max(min_safe, min(max_safe, req_dx))
    c0 = shift_image(c0, dx, 0)
    c2 = shift_image(c2, dx, 0)

    # 5. Enforce unified +1 HD px walk bob on c2 (upper body at +1px relative to c0, feet strictly at y=45!)
    head_y = cfg["side_head_y"] + dy0
    hip_y = cfg["side_hip_y"] + dy0
    # Compute effective current bob of c2 relative to c0
    bb0_now = get_bbox_opaque(c0)
    bb2_now = get_bbox_opaque(c2)
    cur_bob = (bb2_now[1] - bb0_now[1]) if (bb0_now and bb2_now) else 0
    bob_delta = 1 - cur_bob  # Target bob = +1 HD px!

    if bob_delta != 0 and cfg["kind"] != "cat":
        c2_new = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        p2 = c2.load()
        pn = c2_new.load()
        seam_y = min(GROUND_Y - 6, max(head_y + 4, hip_y))
        if bob_delta > 0:
            # Drop upper body [0 .. seam_y] down by +bob_delta while keeping lower legs [seam_y+1 .. 45] grounded!
            for y in range(seam_y + 1, h):
                for x in range(w):
                    pn[x, y] = p2[x, y]
            for y in range(0, seam_y + 1):
                ny = y + bob_delta
                if 0 <= ny < h:
                    for x in range(w):
                        if p2[x, y][3] > 128:
                            pn[x, ny] = p2[x, y]
        else:
            # Raise upper body [0 .. seam_y] up by bob_delta (-1px for heroes that were bob=2) while keeping legs grounded!
            for y in range(seam_y, h):
                for x in range(w):
                    pn[x, y] = p2[x, y]
            for y in range(0, seam_y):
                ny = y + bob_delta
                if 0 <= ny < h:
                    for x in range(w):
                        pn[x, ny] = p2[x, y]
            # Smoothly bridge the 1px row at seam_y - 1 if needed
            bridge_y = seam_y + bob_delta
            if 1 <= bridge_y < h - 1:
                for x in range(w):
                    if pn[x, bridge_y][3] <= 128 and pn[x, bridge_y - 1][3] > 128 and pn[x, bridge_y + 1][3] > 128:
                        pn[x, bridge_y] = pn[x, bridge_y + 1]
        c2 = clean_floating_pixels(c2_new)

    # 6. Hard-lock head/face/hair/braid on c2 from shift_image(c0, 0, +1) -> 0.0% head boiling!
    if cfg["kind"] != "cat":
        c0_bob = shift_image(c0, 0, 1)
        p0b = c0_bob.load()
        p2 = c2.load()
        lock_y = min(h - 1, head_y + 1)
        for y in range(0, lock_y):
            for x in range(w):
                p2[x, y] = p0b[x, y]
        # Protect trailing braids/long hair behind back
        braid_back_x = cfg.get("braid_back_x")
        if braid_back_x is not None:
            bx = max(0, min(w - 1, braid_back_x + dx))
            for y in range(lock_y, min(h, 35)):
                for x in range(0, bx + 1):
                    if p0b[x, y][3] > 128:
                        p2[x, y] = p0b[x, y]
        elif cfg.get("braid_hue") == "orange":
            for y in range(lock_y, min(h, 36)):
                for x in range(0, min(w, 12 + max(0, dx))):
                    if is_orange_hair(p0b[x, y]):
                        p2[x, y] = p0b[x, y]
        # Bridge any 1px crack right at neck seam lock_y
        for x in range(w):
            if 1 <= lock_y < h - 1 and p2[x, lock_y][3] <= 128:
                if p2[x, lock_y - 1][3] > 128 and p2[x, lock_y + 1][3] > 128:
                    p2[x, lock_y] = p2[x, lock_y + 1]
        c2 = clean_floating_pixels(c2)

    return c0, c2, dx, dy0


def get_torso_center_x(im, arm_y, hip_y, cfg=None, row_idx=2):
    w, h = im.size
    px = im.load()
    is_sage = (cfg is not None and cfg.get("kind") == "sage")
    txs = []
    for y in range(max(0, arm_y - 3), min(h, hip_y)):
        for x in range(w):
            if is_sage and ((row_idx == 2 and x <= 7) or (row_idx == 0 and x >= 23)):
                continue
            if px[x, y][3] > 128:
                txs.append(x)
    cx = (min(txs) + max(txs)) / 2.0 if txs else 15.5
    return cx, int(round(cx))


def synthesize_idle_breath(idle_a, cfg, row_idx):
    """
    Col 1 (Idle Breath B) from Col 0 (Idle Stand A):
      - Feet & lower legs below waist seam stay 100% LOCKED to y=45 (0px jitter)
      - Head + face + hair + chest + arms settle gently +1 HD px downward (clean calm breathing)
      - Sage staff bottom stays planted on the ground
      - Cat gets cute +1px body/ear settle + gentle 1px tail-tip wag
    """
    w, h = idle_a.size
    kind = cfg["kind"]
    hip_y = cfg["hip_y"]
    apx = idle_a.load()

    if kind == "cat":
        return synthesize_cat_idle_breath(idle_a, row_idx)

    seam_y = hip_y if row_idx in (0, 2) else min(GROUND_Y - 6, cfg["side_hip_y"])

    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    opx = out.load()

    # 1. Stationary lower body [seam_y + 1 .. h): 100% locked boots/feet!
    for y in range(seam_y + 1, h):
        for x in range(w):
            opx[x, y] = apx[x, y]

    # 2. Gentle +1 HD px downward exhale settle for upper body [0 .. seam_y - 1] -> [1 .. seam_y]
    for y in range(0, seam_y):
        ny = y + 1
        if ny < h:
            for x in range(w):
                opx[x, ny] = apx[x, y]

    # 3. Outer hanging hands extending past seam_y move smoothly +1px with shoulders
    if row_idx in (0, 2) and cfg["arm_bot"] >= seam_y:
        _, cx_int = get_torso_center_x(idle_a, cfg["arm_y"], hip_y, cfg, row_idx)
        torso_hw = cfg["torso_hw"]
        outer_xs = list(range(0, max(0, cx_int - torso_hw + 1))) + list(range(min(w, cx_int + torso_hw), w))
        for x in outer_xs:
            if kind == "sage" and ((row_idx == 2 and x <= 7) or (row_idx == 0 and x >= 23)):
                continue
            for y in range(min(h - 2, cfg["arm_bot"]), seam_y - 1, -1):
                p = apx[x, y]
                if p[3] > 128 and apx[x, y + 1][3] <= 128:
                    opx[x, y + 1] = p

    # 4. Keep #17 Sage's wooden staff bottom planted on ground
    if kind == "sage":
        if row_idx == 2:
            for y in range(seam_y, h):
                for x in range(0, 9):
                    opx[x, y] = apx[x, y]
        elif row_idx == 0:
            for y in range(seam_y, h):
                for x in range(22, w):
                    opx[x, y] = apx[x, y]
        elif row_idx == 1:
            # Staff sits at front of sage (shifted by rt_dx=+3 -> around x >= 22)
            for y in range(seam_y, h):
                for x in range(22, w):
                    opx[x, y] = apx[x, y]

    # 5. Seamless waist join
    for x in range(w):
        if seam_y + 1 < h and opx[x, seam_y][3] > 128 and opx[x, seam_y + 1][3] <= 128:
            if seam_y + 2 < h and opx[x, seam_y + 2][3] > 128:
                opx[x, seam_y + 1] = opx[x, seam_y]
        if 0 < seam_y < h - 1 and opx[x, seam_y][3] <= 128:
            if opx[x, seam_y - 1][3] > 128 and opx[x, seam_y + 1][3] > 128:
                opx[x, seam_y] = opx[x, seam_y + 1]

    return clean_floating_pixels(out)


def synthesize_front_back_stride(idle_a, cfg, side, row_idx):
    """
    Build a crisp, natural pixel-art Front (Row 2) or Back (Row 0) stride frame from grounded `idle_a`:
      - side = -1 (Col 2 StrideA): Left leg planted on y=45, Right leg steps/lifts cleanly 2px;
        Left arm swings back (-1px, shaded), Right arm swings forward (+1px, bright)
      - side = +1 (Col 3 StrideB): Exact mirror opposite!
      - Universal +1 HD px walk bob (head + upper torso strictly pixel-locked, 0% boiling!)
      - Continuous flowing capes & dresses (ZERO vertical guillotine splits!)
      - Intact boot shapes on lifted feet (ZERO artificial flat black bars!)
    """
    w, h = idle_a.size
    kind = cfg["kind"]
    arm_y = cfg["arm_y"]
    arm_bot = cfg["arm_bot"]
    hip_y = cfg["hip_y"]
    leg_start_y = cfg["leg_start_y"]
    torso_hw = cfg["torso_hw"]
    braid_hue = cfg.get("braid_hue")
    is_sage = (kind == "sage")
    head_bob = 1

    apx = idle_a.load()
    cx, cx_int = get_torso_center_x(idle_a, arm_y, hip_y, cfg, row_idx)

    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    opx = out.load()

    def is_protected(x, y, px):
        if braid_hue == "orange" and row_idx == 2 and x >= cx_int + 3 and y <= 34 and is_orange_hair(px):
            return True
        if is_sage:
            if row_idx == 2 and x <= 8:
                return True
            if row_idx == 0 and x >= 22:
                return True
        return False

    # 1. Copy rigid head + upper torso [0 .. hip_y) with unified +1 HD px walk bob
    for y in range(0, hip_y):
        ny = y + head_bob
        if 0 <= ny < h:
            for x in range(w):
                opx[x, ny] = apx[x, y]

    # 2. Natural 3D-perspective arm counter-swing (+/-1px relative to bobbed shoulder + depth shading!)
    #    ZERO rubber-band stretching, ZERO shoulder hinge tears!
    for arm_side in (-1, 1):
        # Contralateral rule: opposite arm to planted leg swings forward (+1px, bright),
        # same-side arm swings back (-1px, shaded darker for depth)!
        swing_forward = (arm_side != side)
        rel_dy = 1 if swing_forward else -1
        shade = 1.06 if swing_forward else 0.85

        if arm_side == -1:
            xs = list(range(0, max(0, cx_int - torso_hw + 1)))
        else:
            xs = list(range(min(w, cx_int + torso_hw), w))

        arm_pixels = {}
        for y in range(arm_y, min(h, arm_bot + 1)):
            for x in xs:
                p = apx[x, y]
                if p[3] > 128 and not is_protected(x, y, p):
                    arm_pixels[(x, y)] = p

        # Clear old forearm pixels below shoulder cap (arm_y + 2)
        for (x, y) in arm_pixels:
            if y < arm_y + 2:
                continue
            ny = y + head_bob
            if 0 <= ny < hip_y + head_bob:
                opx[x, ny] = (0, 0, 0, 0)

        # Draw softly swung forearm (max +/-1px relative to shoulder -> always connected!)
        for (x, y), p in arm_pixels.items():
            local_dy = 0 if y < arm_y + 2 else rel_dy
            ny = y + head_bob + local_dy
            if 0 <= ny < h:
                if not is_protected(x, ny, opx[x, ny]):
                    if y < arm_y + 2:
                        opx[x, ny] = p
                    else:
                        opx[x, ny] = p if is_dark_outline(p) else scale_rgb(p, shade)

        # Close any 1px vertical gap at shoulder hinge
        for x in xs:
            for y in range(max(1, arm_y + head_bob), min(h - 1, arm_bot + head_bob + 2)):
                if opx[x, y][3] <= 128:
                    above = opx[x, y - 1]
                    below = opx[x, y + 1]
                    if above[3] > 128 and below[3] > 128:
                        opx[x, y] = above

    # 3. Lower body [hip_y .. GROUND_Y] — Archetype-aware clean kinematics!
    hip_dst = hip_y + head_bob
    is_back_cape = (row_idx == 0 and cfg.get("back_cape", False))
    is_back_cape_full = (row_idx == 0 and cfg.get("back_cape_full", False))
    is_front_cloak_boots = (row_idx == 2 and kind == "cloak_boots")
    is_dress_or_sage = kind in ("dress", "sage")

    for x in range(w):
        if is_sage and ((row_idx == 2 and x <= 8) or (row_idx == 0 and x >= 22)):
            continue

        col_ys = [y for y in range(hip_y, h) if apx[x, y][3] > 128]
        if not col_ys:
            continue
        col_bot = max(col_ys)
        leg_side = -1 if x < cx_int else 1
        is_planted = (leg_side == side)
        dist_c = abs(x - cx)

        if is_back_cape_full:
            # #11 King Back Row 0: full ermine cape covers to boots!
            # Keep cape outline 100% continuous with a dignified 1px smooth stride wave!
            hem_lift = 0 if is_planted else (1 if dist_c >= 3.0 else 0)
            dst_bot = min(GROUND_Y, col_bot - hem_lift)
            src_span = max(1, col_bot - hip_y)
            dst_span = max(1, dst_bot - hip_dst)
            trim_keep = min(4, dst_span // 2)  # Preserve crisp white ermine fur trim + dark bottom outline!
            shade = 1.03 if is_planted else 0.90
            for y_dst in range(hip_dst, dst_bot + 1):
                from_bot = dst_bot - y_dst
                if from_bot < trim_keep:
                    y_src = col_bot - from_bot
                else:
                    u = (y_dst - hip_dst) / max(1, dst_span - trim_keep)
                    y_src = hip_y + int(round(u * max(0, src_span - trim_keep)))
                y_src = max(hip_y, min(col_bot, y_src))
                p = apx[x, y_src]
                if p[3] > 128:
                    opx[x, y_dst] = p if is_dark_outline(p) else scale_rgb(p, shade)

        elif is_back_cape:
            # #1 Akai, #5 Ada, #12 Minister, #13 Green Guard on Back Row 0:
            # NEVER slice the cape in half! Cape hangs smoothly down to cape_bot (max 1px soft outer flutter),
            # while ONLY the boot below cape_bot lifts cleanly 2px on the stepping leg!
            cape_bot = cfg.get("back_cape_bot", 41)
            cape_ys = [y for y in col_ys if y <= cape_bot]
            boot_ys = [y for y in col_ys if y > cape_bot]

            # Draw continuous cape down to cape_bot (only 1px gentle outer flutter on stepping side)
            if cape_ys:
                c_bot = max(cape_ys)
                # Smooth flutter: 0px near center, 1px at outer edge on stepping side
                cape_lift = (1 if (not is_planted and dist_c >= 5.5 and c_bot >= cape_bot - 1) else 0)
                dst_cbot = min(GROUND_Y, c_bot + head_bob - cape_lift)
                src_span = max(1, c_bot - hip_y)
                dst_span = max(1, dst_cbot - hip_dst)
                hem_keep = min(3, dst_span // 2)
                c_shade = 1.02 if is_planted else 0.93
                for y_dst in range(hip_dst, dst_cbot + 1):
                    from_bot = dst_cbot - y_dst
                    if from_bot < hem_keep:
                        y_src = c_bot - from_bot
                    else:
                        u = (y_dst - hip_dst) / max(1, dst_span - hem_keep)
                        y_src = hip_y + int(round(u * max(0, src_span - hem_keep)))
                    y_src = max(hip_y, min(c_bot, y_src))
                    p = apx[x, y_src]
                    if p[3] > 128:
                        opx[x, y_dst] = p if is_dark_outline(p) else scale_rgb(p, c_shade)

            # Draw boots peeking cleanly below cape_bot: planted at y=45, stepping lifted 2px (y=43)!
            if boot_ys:
                b_bot = max(boot_ys)
                b_top = min(boot_ys)
                if is_planted:
                    # Planted boot stays firmly grounded at y=45!
                    sole_snap = 1 if b_bot == GROUND_Y - 1 else 0
                    for y_src in range(b_top, b_bot + 1):
                        y_dst = min(GROUND_Y, y_src + sole_snap)
                        p = apx[x, y_src]
                        if p[3] > 128:
                            opx[x, y_dst] = p if is_dark_outline(p) else scale_rgb(p, 1.04)
                else:
                    # Lifted boot shifts cleanly up 2px (intact sole + outline, tucked under cape!)
                    for y_src in range(b_top, b_bot + 1):
                        y_dst = y_src - 2
                        if y_dst >= hip_dst:
                            p = apx[x, y_src]
                            if p[3] > 128:
                                # Only draw below/over cape bottom cleanly (sole visible at y=42..43!)
                                if y_dst >= cape_bot - 1 or opx[x, y_dst][3] <= 128:
                                    opx[x, y_dst] = p if is_dark_outline(p) else scale_rgb(p, 0.85)

        elif is_dress_or_sage:
            # Long dresses (#2, #14, #16) & Sage robe (#17):
            # Continuous graceful hem! Stepping side lifts smoothly by just 1px away from midline (ZERO jagged cliff!),
            # planted side stays grounded at y=45 with gentle highlight fold.
            hem_lift = 0 if is_planted else (1 if dist_c >= 2.5 else 0)
            dst_bot = min(GROUND_Y, col_bot - hem_lift)
            src_span = max(1, col_bot - hip_y)
            dst_span = max(1, dst_bot - hip_dst)
            hem_keep = min(4, dst_span // 2)  # Preserve intact dark bottom outline & skirt edge!
            shade = 1.04 if (is_planted and dist_c >= 1.5) else (0.89 if (not is_planted and dist_c >= 1.5) else 1.0)
            for y_dst in range(hip_dst, dst_bot + 1):
                from_bot = dst_bot - y_dst
                if from_bot < hem_keep:
                    y_src = col_bot - from_bot
                else:
                    u = (y_dst - hip_dst) / max(1, dst_span - hem_keep)
                    y_src = hip_y + int(round(u * max(0, src_span - hem_keep)))
                y_src = max(hip_y, min(col_bot, y_src))
                p = apx[x, y_src]
                if p[3] > 128:
                    opx[x, y_dst] = p if is_dark_outline(p) else scale_rgb(p, shade)

        elif is_front_cloak_boots and dist_c > cfg.get("front_leg_hw", 5):
            # Outer flowing crimson cape flanks on #11 King & #12 Minister Front view:
            # Keep cape flowing cleanly (max 1px flutter on stepping flank, NEVER chopping cape to knees!)
            hem_lift = 0 if is_planted else 1
            dst_bot = min(GROUND_Y, col_bot - hem_lift)
            src_span = max(1, col_bot - hip_y)
            dst_span = max(1, dst_bot - hip_dst)
            hem_keep = min(3, dst_span // 2)
            shade = 1.02 if is_planted else 0.92
            for y_dst in range(hip_dst, dst_bot + 1):
                from_bot = dst_bot - y_dst
                if from_bot < hem_keep:
                    y_src = col_bot - from_bot
                else:
                    u = (y_dst - hip_dst) / max(1, dst_span - hem_keep)
                    y_src = hip_y + int(round(u * max(0, src_span - hem_keep)))
                y_src = max(hip_y, min(col_bot, y_src))
                p = apx[x, y_src]
                if p[3] > 128:
                    opx[x, y_dst] = p if is_dark_outline(p) else scale_rgb(p, shade)

        else:
            # Standard legged zone (all legged heroes/NPCs, plus inner boots of #11/#12 Front, plus #1/#5 Front):
            # Keep belt/tunic smoothly bobbed down to leg_start_y, then lift ONLY the stepping leg/boot cleanly 2px
            # while preserving the FULL intact boot shape & original dark sole outline!
            # Check if this column actually reaches down to a boot/leg (col_bot >= GROUND_Y - 3)
            is_leg_col = (col_bot >= GROUND_Y - 3)
            if is_planted and col_bot == GROUND_Y - 1 and dist_c >= 1.5 and dist_c <= 6.5:
                dst_bot = GROUND_Y
            else:
                col_lift = 0 if is_planted else (2 if is_leg_col else 1)
                dst_bot = min(GROUND_Y, col_bot - col_lift)
            if dst_bot <= hip_dst:
                continue
            src_span = max(1, col_bot - hip_y)
            dst_span = max(1, dst_bot - hip_dst)
            # Keep bottom 4-5 pixels of the boot 100% intact (toe + sole + outline)!
            boot_keep = min(5, max(3, dst_span // 2))
            shade = 1.04 if is_planted else 0.86

            for y_dst in range(hip_dst, dst_bot + 1):
                from_bot = dst_bot - y_dst
                if from_bot < boot_keep:
                    y_src = col_bot - from_bot
                else:
                    u = (y_dst - hip_dst) / max(1, dst_span - boot_keep)
                    y_src = hip_y + int(round(u * max(0, src_span - boot_keep)))
                y_src = max(hip_y, min(col_bot, y_src))
                p = apx[x, y_src]
                if p[3] > 128:
                    if not is_planted and not is_dark_outline(p) and y_dst >= hip_dst + 2:
                        opx[x, y_dst] = scale_rgb(p, shade)
                    elif is_planted and not is_dark_outline(p) and from_bot < 5:
                        opx[x, y_dst] = scale_rgb(p, shade)
                    else:
                        opx[x, y_dst] = p

    # 4. Re-stamp #17 Sage's wooden staff cleanly (planted at y=45 on StrideA, gentle 1px lift on StrideB)
    if is_sage:
        staff_xs = range(0, 9) if row_idx == 2 else range(22, w)
        staff_dy = 0 if side == -1 else -1
        for y in range(0, h):
            for x in staff_xs:
                p = apx[x, y]
                if p[3] > 128:
                    ny = min(GROUND_Y, max(0, y + staff_dy))
                    opx[x, ny] = p

    # 5. Re-stamp #2 Princess's front shoulder braid cleanly with the +1px walk bob
    if braid_hue == "orange" and row_idx == 2:
        for y in range(0, 34):
            ny = y + head_bob
            if ny < h:
                for x in range(cx_int + 3, w):
                    if is_orange_hair(apx[x, y]):
                        opx[x, ny] = apx[x, y]

    return clean_floating_pixels(out)


def find_torso_front_edge(idle_bob, y_start, y_end):
    """Find the rightmost opaque x (chest/belly front silhouette) for each row in idle_bob."""
    w, h = idle_bob.size
    p = idle_bob.load()
    front = {}
    for y in range(max(0, y_start), min(h, y_end)):
        xs = [x for x in range(w) if p[x, y][3] > 128]
        front[y] = max(xs) if xs else 20
    return front


def build_side_stride_b(idle_a, stride_a, cfg, sid, applied_dx, applied_dy):
    """
    Build a TRUE, FULL-WIDTH OPPOSITE SCISSOR STRIDE (Col 3) for Side Row 1 (Right):
      - 0.0% head boiling (head/face/hair hard-locked from idle_a shifted +1px down, identical to stride_a!)
      - FULL stride width preserved (NO leg-pinching!) with cleanly swapped near/far leg depth lighting!
      - Genuine articulated OPPOSITE near-arm counter-swing:
          * reflect_back (#3,#4,#13,#15,#19,#20,#21,#22): reflects the artist-drawn back-swung near arm
            from stride_a across the shoulder pivot so it swings cleanly FORWARD at identical angle & reach!
          * idle_shear (#1,#2,#11,#12,#14,#16): smoothly swings the hanging foreground near arm from idle_a
            FORWARD across the waist/bodice with crisp dark outline closure!
          * ada_back_swing (#5 Ada): swings her forward-reaching silver arm cleanly BACK over her hip/cape!
          * sage_staff (#17 Sage): natural walking-stick gait (staff angles -1px back, opposite boot depth)!
    """
    w, h = idle_a.size
    kind = cfg["kind"]
    arm_mode = cfg["side_arm_mode"]

    head_y = min(h - 2, cfg["side_head_y"] + applied_dy + 1)
    hip_y = min(GROUND_Y - 5, cfg["side_hip_y"] + applied_dy + 1)
    arm_y = min(h - 2, cfg["side_arm_y"] + applied_dy + 1)
    arm_bot = min(GROUND_Y - 3, cfg["side_arm_bot"] + applied_dy + 1)
    sx = max(4, min(w - 5, cfg["side_shoulder_x"] + applied_dx))

    idle_bob = shift_image(idle_a, 0, 1)
    p_ib = idle_bob.load()
    p_sa = stride_a.load()

    # Dedicated handler for #17 Sage (walking staff gait)
    if arm_mode == "sage_staff":
        return build_sage_side_stride_b(idle_a, idle_bob, stride_a, head_y, hip_y, applied_dx)

    sb = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    psb = sb.load()

    # 1. Head/face/hair/crown/helmet: 100% hard-locked from idle_bob (+1px walk bob)
    for y in range(0, head_y):
        for x in range(w):
            psb[x, y] = p_ib[x, y]

    # 2. Clean armless upper torso [head_y .. hip_y):
    #    - Back side (x <= sx - 2): from idle_bob (ZERO back-swung arm!)
    #    - Center/Front side (sx - 2 < x <= chest_front_x[y]): from stride_a (ZERO idle hanging arm,
    #      AND clipped to idle_bob's chest front so stride_a's forward-peeking far arm is cleanly removed!)
    chest_front = find_torso_front_edge(idle_bob, head_y, hip_y + 2)
    for y in range(head_y, hip_y):
        cfx = chest_front.get(y, sx + 5)
        for x in range(w):
            if arm_mode == "ada_back_swing":
                # For Ada, stride_a had her near arm FORWARD; idle_bob has clean chest/back!
                psb[x, y] = p_ib[x, y]
            elif x <= sx - 2:
                psb[x, y] = p_ib[x, y]
            elif x <= cfx:
                # Prefer stride_a (exposes clean vest/tunic where idle arm hung), fallback to idle_bob
                psb[x, y] = p_sa[x, y] if p_sa[x, y][3] > 128 else p_ib[x, y]
            else:
                psb[x, y] = (0, 0, 0, 0)

    # 3. FULL-WIDTH OPPOSITE SCISSOR LOWER BODY [hip_y .. GROUND_Y] (ZERO leg pinching!)
    # Compute hip split axis from stride_a lower body center (below hip_y+3 so hanging hand tips don't skew center!)
    low_xs = [x for y in range(min(GROUND_Y, hip_y + 3), GROUND_Y + 1) for x in range(w) if p_sa[x, y][3] > 128]
    hip_cx = int(round((min(low_xs) + max(low_xs)) / 2.0)) if low_xs else sx

    def is_stray_back_hand_tip(x, y):
        # Detect hanging bottom finger/cuff tips of stride_a's back-swung OR forward-peeking arms
        # that dip into [hip_y .. hip_y+3] outside the thighs (no leg pixel directly below at y+2 or y+3!)
        if y > hip_y + 3:
            return False
        if (hip_cx - 4) < x < (hip_cx + 4):
            return False
        below2 = (y + 2 < h and p_sa[x, y + 2][3] > 128)
        below3 = (y + 3 < h and p_sa[x, y + 3][3] > 128)
        return not (below2 or below3)

    if kind in ("legged", "hero_cape"):
        # Note: for #5 Ada (ada_back_swing), Stride B has near arm BACK so near leg should be FORWARD (bright),
        # and far leg BACK (shaded), while Stride A gets the opposite contralateral shading!
        is_ada = (arm_mode == "ada_back_swing")
        for y in range(hip_y, h):
            for x in range(w):
                sp = p_sa[x, y]
                if sp[3] <= 128:
                    continue
                if is_stray_back_hand_tip(x, y):
                    continue
                if kind == "hero_cape" and x <= hip_cx - 6 and y <= 43:
                    # Keep flowing back cape tail crisp on #1 Akai & #5 Ada (slight shade shift)
                    psb[x, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 1.03)
                elif x < hip_cx:
                    factor = 0.80 if is_ada else 1.15
                    psb[x, y] = sp if is_dark_outline(sp) else scale_rgb(sp, factor)
                elif x > hip_cx:
                    factor = 1.10 if is_ada else 0.78
                    psb[x, y] = sp if is_dark_outline(sp) else scale_rgb(sp, factor)
                else:
                    psb[x, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 1.04)

        # For #5 Ada, also shade Stride A's legs contralaterally (near arm FORWARD -> rear leg bright, front leg darker!)
        if is_ada:
            for y in range(hip_y, h):
                for x in range(w):
                    sp = p_sa[x, y]
                    if sp[3] <= 128 or is_dark_outline(sp):
                        continue
                    if x <= hip_cx - 6 and y <= 43:
                        continue
                    if x < hip_cx:
                        p_sa[x, y] = scale_rgb(sp, 1.14)
                    elif x > hip_cx:
                        p_sa[x, y] = scale_rgb(sp, 0.82)

    elif kind == "cloak_boots":
        # #11 King & #12 Minister: keep full crisp cloak silhouette, swap near/far boot depth below y=37!
        for y in range(hip_y, h):
            for x in range(w):
                sp = p_sa[x, y]
                if sp[3] <= 128 or is_stray_back_hand_tip(x, y):
                    continue
                if y >= 38:
                    if x < hip_cx - 1:
                        psb[x, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 1.12)
                    elif x > hip_cx + 1:
                        psb[x, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 0.80)
                    else:
                        psb[x, y] = sp
                else:
                    psb[x, y] = sp

    elif kind == "dress":
        # #2 Princess, #14 Blue Apron, #16 Yellow Dress:
        # Keep 100% crisp dress outline (NEVER erode holes or blotch the skirt brown!),
        # shift interior skirt pleat shading smoothly and swap peeking boot toe depth!
        for y in range(hip_y, h):
            for x in range(w):
                sp = p_sa[x, y]
                if sp[3] <= 128 or is_stray_back_hand_tip(x, y):
                    continue
                if y >= 42:
                    if x < hip_cx:
                        psb[x, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 1.12)
                    else:
                        psb[x, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 0.82)
                else:
                    if is_dark_outline(sp):
                        psb[x, y] = sp
                    elif x <= hip_cx - 2:
                        psb[x, y] = scale_rgb(sp, 1.06)
                    elif x >= hip_cx + 2:
                        psb[x, y] = scale_rgb(sp, 0.92)
                    else:
                        psb[x, y] = sp

    # 4. ARTICULATED OPPOSITE NEAR-ARM COUNTER-SWING!
    if arm_mode == "reflect_back":
        # Extract the exact artist-drawn back-swung near arm from stride_a (pixels in [arm_y..arm_bot]
        # to the left of sx+1 that differ from idle_bob or lie outside idle_bob's back silhouette!)
        braid_guard = cfg.get("braid_back_x")
        bx_min = (braid_guard + applied_dx + 1) if braid_guard is not None else 0
        arm_px = []
        for y in range(arm_y, min(h, arm_bot + 1)):
            for x in range(max(0, bx_min if y <= 33 else 0), sx + 2):
                sp = p_sa[x, y]
                if sp[3] <= 128:
                    continue
                ib = p_ib[x, y]
                diff_col = (ib[3] <= 128) or (
                    x <= sx and y >= arm_y + 1 and (
                        abs(sp[0] - ib[0]) + abs(sp[1] - ib[1]) + abs(sp[2] - ib[2]) > 35
                    )
                )
                if diff_col:
                    arm_px.append((x, y, sp))

        # Reflect arm pixels cleanly across shoulder pivot sx -> swings FORWARD at exact matching angle!
        # Subtle -1px lift on lowest forearm tip keeps hand cleanly at waist level above the front knee!
        for (x, y, sp) in arm_px:
            nx = 2 * sx - x - 1
            ny = y - (1 if y >= arm_bot - 1 else 0)
            if 0 <= nx < w and 0 <= ny < h:
                psb[nx, ny] = sp if is_dark_outline(sp) else scale_rgb(sp, 1.04)

        # Ensure clean shoulder cap continuity right at (sx-1..sx+1, arm_y..arm_y+3) from idle_bob
        for y in range(arm_y, min(h, arm_y + 3)):
            for x in range(max(0, sx - 1), min(w, sx + 2)):
                if p_ib[x, y][3] > 128 and psb[x, y][3] <= 128:
                    psb[x, y] = p_ib[x, y]

        # Bridge any 1px internal hole inside the reflected arm
        for y in range(arm_y + 1, min(h - 1, arm_bot + 1)):
            for x in range(max(1, sx - 1), min(w - 1, sx + 10)):
                if psb[x, y][3] <= 128:
                    n_cnt = sum(1 for ox, oy in ((-1, 0), (1, 0), (0, -1), (0, 1)) if psb[x + ox, y + oy][3] > 128)
                    if n_cnt >= 3:
                        psb[x, y] = psb[x - 1, y] if psb[x - 1, y][3] > 128 else psb[x, y - 1]

    elif arm_mode == "idle_shear":
        # Smoothly shear the clean foreground hanging near arm from idle_bob FORWARD across the bodice/waist!
        span = max(1.0, float(arm_bot - arm_y))
        reach = float(cfg.get("side_arm_reach", 3.5))
        arm_strip = []
        for y in range(arm_y, min(h, arm_bot + 1)):
            t = (y - arm_y) / span
            dx_a = int(round(t * reach))
            dy_a = -1 if t >= 0.78 else 0
            for x in range(max(0, sx - 2), min(w, sx + 3)):
                p = p_ib[x, y]
                if p[3] > 128:
                    arm_strip.append((x, y, x + dx_a, y + dy_a, p, t))

        arm_mask = set()
        for (_, _, nx, ny, p, t) in arm_strip:
            if 0 <= nx < w and 0 <= ny < h:
                psb[nx, ny] = p if is_dark_outline(p) else scale_rgb(p, 1.05 if t > 0.4 else 1.0)
                if t >= 0.35:
                    arm_mask.add((nx, ny))

        # Subtle crisp 1px dark outline wrap where the forward hand tip extends into transparency
        for (ax, ay) in list(arm_mask):
            if not is_dark_outline(psb[ax, ay]):
                for ox, oy in ((1, 0), (0, 1), (0, -1)):
                    nx, ny = ax + ox, ay + oy
                    if 0 <= nx < w and 0 <= ny < h and psb[nx, ny][3] <= 128:
                        psb[nx, ny] = (32, 24, 30, 255)

    elif arm_mode == "ada_back_swing":
        # #5 Ada: in stride_a her near silver arm is reaching FORWARD (right);
        # in stride_b swing her near silver arm cleanly BACK (left) over her blue cape!
        span = max(1.0, float(arm_bot - arm_y))
        arm_strip = []
        for y in range(arm_y, min(h, arm_bot + 1)):
            t = (y - arm_y) / span
            dx_a = -int(round(t * 4.0))
            dy_a = -1 if t >= 0.80 else 0
            for x in range(max(0, sx - 2), min(w, sx + 3)):
                p = p_ib[x, y]
                if p[3] > 128:
                    arm_strip.append((x, y, x + dx_a, y + dy_a, p, t))
        # First clear where idle arm hung in front center using stride_a's clean chest armor if available
        for y in range(arm_y + 2, hip_y):
            cfx = chest_front.get(y, sx + 5)
            for x in range(sx, min(w, cfx + 1)):
                if p_ib[x, y][3] > 128:
                    psb[x, y] = p_ib[x, y]
        for (_, _, nx, ny, p, t) in arm_strip:
            if 0 <= nx < w and 0 <= ny < h:
                psb[nx, ny] = p if is_dark_outline(p) else scale_rgb(p, 1.04 if t > 0.3 else 1.0)

    # 5. Re-lock head/face/hair/trailing braid on top so arm swing NEVER clips chin/beard/hair!
    for y in range(0, head_y):
        for x in range(w):
            psb[x, y] = p_ib[x, y]

    braid_back_x = cfg.get("braid_back_x")
    if braid_back_x is not None:
        bx = max(0, min(w - 1, braid_back_x + applied_dx))
        for y in range(head_y, min(h, 35)):
            for x in range(0, bx + 1):
                if p_ib[x, y][3] > 128:
                    psb[x, y] = p_ib[x, y]
    elif cfg.get("braid_hue") == "orange":
        for y in range(head_y, min(h, 36)):
            for x in range(0, min(w, 12 + max(0, applied_dx))):
                if is_orange_hair(p_ib[x, y]):
                    psb[x, y] = p_ib[x, y]

    # Seam cleanup right at neck line head_y
    for x in range(w):
        if 1 <= head_y < h - 1 and psb[x, head_y][3] <= 128:
            if psb[x, head_y - 1][3] > 128 and psb[x, head_y + 1][3] > 128:
                psb[x, head_y] = psb[x, head_y + 1]

    return clean_floating_pixels(sb)


def build_sage_side_stride_b(idle_a, idle_bob, stride_a, head_y, hip_y, applied_dx):
    """
    Dedicated dignified walking-staff opposite stride for #17 Sage (Side Row 1 Right):
      - Head/beard 100% locked at +1px bob
      - Blue robe stays crisp & continuous (NO ugly darkened front patch or eroded holes!)
      - Wooden staff + holding sleeve shifts cleanly -1px up (matching Front/Back staff lift cadence!)
      - Front peeking boot is shaded darker (far foot) while rear robe fold brightens gently!
    """
    w, h = stride_a.size
    sb = stride_a.copy()
    psb = sb.load()
    p_ib = idle_bob.load()
    p_sa = stride_a.load()

    def is_staff_wood(px):
        return px[3] > 128 and (px[0] > px[2] + 8) and px[0] < 165 and px[1] < 130

    # 1. Swap lower robe & peeking boot shading cleanly (y >= hip_y)
    for y in range(hip_y, h):
        for x in range(w):
            sp = p_sa[x, y]
            if sp[3] <= 128 or is_dark_outline(sp):
                continue
            if y >= 42 and x >= 19 + applied_dx:
                # Far boot peeking forward: softly shaded darker
                psb[x, y] = scale_rgb(sp, 0.78)
            elif not is_staff_wood(sp):
                if x <= 14 + applied_dx:
                    psb[x, y] = scale_rgb(sp, 1.07)
                elif x >= 18 + applied_dx:
                    psb[x, y] = scale_rgb(sp, 0.92)

    # 2. Lift the vertical staff shaft (x=14..18 after applied_dx=+3 -> x in [12+dx .. 16+dx], y=30..44)
    #    cleanly -1px vertically as one solid piece (ZERO detached brown specks!)
    sx0 = max(0, 11 + applied_dx)
    sx1 = min(w - 1, 16 + applied_dx)
    staff_band = [(x, y, p_sa[x, y]) for y in range(28, 44) for x in range(sx0, sx1 + 1) if is_staff_wood(p_sa[x, y])]
    for (x, y, _) in staff_band:
        # Fill vacated lowest pixel with adjacent blue robe
        for ox in (-1, 1, -2, 2):
            nx = x + ox
            if 0 <= nx < w and p_sa[nx, y][3] > 128 and not is_staff_wood(p_sa[nx, y]):
                psb[x, y] = p_sa[nx, y]
                break
    for (x, y, p) in staff_band:
        ny = max(head_y, y - 1)
        psb[x, ny] = p

    # 3. Re-lock head/beard 100%
    for y in range(0, head_y):
        for x in range(w):
            psb[x, y] = p_ib[x, y]

    return clean_floating_pixels(sb)


def synthesize_cat_idle_breath(idle_a, row_idx):
    """Cute breathing idle for #23 White Cat: paws locked at y=45, +1px body/ear settle + gentle 1px tail-tip wag."""
    w, h = idle_a.size
    apx = idle_a.load()
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    opx = out.load()

    seam_y = 39  # Paws sit in y=40..45

    for y in range(seam_y + 1, h):
        for x in range(w):
            opx[x, y] = apx[x, y]

    if row_idx in (0, 2):
        for y in range(0, seam_y):
            for x in range(w):
                opx[x, y + 1] = apx[x, y]
    else:
        for y in range(0, seam_y):
            for x in range(w):
                p = apx[x, y]
                if p[3] <= 128:
                    continue
                if x <= 13 and y <= 34:
                    nx = max(0, x - (1 if y <= 31 else 0))
                    opx[nx, y + 1] = p
                else:
                    opx[x, y + 1] = p

    for x in range(w):
        if opx[x, seam_y][3] <= 128 and opx[x, seam_y - 1][3] > 128 and opx[x, seam_y + 1][3] > 128:
            opx[x, seam_y] = opx[x, seam_y + 1]

    return clean_floating_pixels(out)


def build_cat_4col(src_im, cfg):
    """
    Build crisp, centered, grounded 4-col (128x192) sheet for #23 White Cat:
      - Grounded strictly at y=45, centered horizontally at x=15.5 across all 4 directions!
      - Front/Back: cute +1px walk bob + clean rounded alternating 2px paw lifts (zero harsh cuts!)
      - Side: +1px walk bob on Stride A & Stride B, genuine opposite 4-paw gait + alternating tail sway!
    """
    fw, fh = 32, 48
    def getf(r, c):
        return src_im.crop((c * fw, r * fh, (c + 1) * fw, (r + 1) * fh))

    out = Image.new("RGBA", (4 * fw, 4 * fh), (0, 0, 0, 0))

    # Front (Row 2) & Back (Row 0)
    for r in (0, 2):
        idle_a = ground_and_center_front_back(getf(r, 0), cfg, r)
        idle_b = synthesize_cat_idle_breath(idle_a, r)

        def cat_fb_stride(side):
            apx = idle_a.load()
            fr = Image.new("RGBA", (fw, fh), (0, 0, 0, 0))
            opx = fr.load()
            # +1px cute bounce on upper head/body [0 .. 38)
            for y in range(0, 38):
                for x in range(fw):
                    opx[x, y + 1] = apx[x, y]
            # Paws [38 .. 45]: planted side grounded at y=45, lifted side cleanly lifted 2px with intact paw pad!
            for x in range(fw):
                col_ys = [y for y in range(38, fh) if apx[x, y][3] > 128]
                if not col_ys:
                    continue
                col_bot = max(col_ys)
                is_planted = (x < 16) if side == -1 else (x >= 16)
                lift = 0 if is_planted else 2
                dst_bot = min(GROUND_Y, col_bot - lift)
                src_span = max(1, col_bot - 38)
                dst_span = max(1, dst_bot - 39)
                paw_keep = min(3, max(2, dst_span // 2))
                shade = 1.03 if is_planted else 0.88
                for y_dst in range(39, dst_bot + 1):
                    from_bot = dst_bot - y_dst
                    if from_bot < paw_keep:
                        y_src = col_bot - from_bot
                    else:
                        u = (y_dst - 39) / max(1, dst_span - paw_keep)
                        y_src = 38 + int(round(u * max(0, src_span - paw_keep)))
                    y_src = max(38, min(col_bot, y_src))
                    p = apx[x, y_src]
                    if p[3] > 128:
                        opx[x, y_dst] = p if is_dark_outline(p) else scale_rgb(p, shade)
            return clean_floating_pixels(fr)

        sa = cat_fb_stride(-1)
        sb = cat_fb_stride(+1)
        for c, f in enumerate((idle_a, idle_b, sa, sb)):
            out.paste(f, (c * fw, r * fh))

    # Side Right (Row 1) & mirror Left (Row 3)
    r1_idle_a_raw = getf(1, 0)
    r1_sa_raw = getf(1, 2)
    r1_idle_a, r1_sa_base, dx, _ = ground_side_pair(r1_idle_a_raw, r1_sa_raw, cfg)
    r1_idle_b = synthesize_cat_idle_breath(r1_idle_a, 1)

    # Give r1_sa clean +1px head/torso walk bob while keeping paws anchored at y=45
    def apply_cat_side_bob(base_im, tail_dx=0):
        bp = base_im.load()
        res = Image.new("RGBA", (fw, fh), (0, 0, 0, 0))
        rp = res.load()
        # Lower paws [40..45] stay grounded
        for y in range(40, fh):
            for x in range(fw):
                rp[x, y] = bp[x, y]
        # Body/head/tail [0..39] bob +1px down (and gentle tail_dx sway on upright tail x<=12, y<=35)
        for y in range(0, 40):
            for x in range(fw):
                p = bp[x, y]
                if p[3] <= 128:
                    continue
                if x <= 12 and y <= 34:
                    nx = max(0, min(fw - 1, x + (tail_dx if y <= 31 else 0)))
                    rp[nx, y + 1] = p
                else:
                    rp[x, y + 1] = p
        for x in range(fw):
            if rp[x, 40][3] <= 128 and rp[x, 39][3] > 128 and rp[x, 41][3] > 128:
                rp[x, 40] = rp[x, 41]
        return clean_floating_pixels(res)

    r1_sa = apply_cat_side_bob(r1_sa_base, tail_dx=-1)
    # Lock cat head/collar from idle_a bobbed +1px
    ib_cat = shift_image(r1_idle_a, 0, 1)
    pib = ib_cat.load()
    psa = r1_sa.load()
    for y in range(18, 39):
        for x in range(16 + dx, fw):
            if pib[x, y][3] > 128:
                psa[x, y] = pib[x, y]

    # Build TRUE crisp opposite 4-paw Stride B for #23 White Cat (ZERO tangled outlines!):
    # Keep all 4 adorable separated paw outlines from Stride A intact, wag tail +1px forward,
    # swap near (crisp bright white) vs far (soft cool-grey shaded) depth across BOTH front & rear pairs,
    # and alternate which diagonal paw pair lifts 1px (Stride A lifts front-right + rear-left; Stride B lifts front-left + rear-right)!
    r1_sb = apply_cat_side_bob(r1_sa_base, tail_dx=+1)
    psb = r1_sb.load()
    psa_ref = r1_sa.load()

    # In r1_sa (after dx=+1): rear-back paw x=5..9, rear-front paw x=11..15, front-back paw x=17..20, front-front paw x=21..25
    # Swap foreground/background shading cleanly AND shift paw-lift phase across the 4 discrete leg zones:
    #   - rear-back (x<=10): becomes NEAR bright pushing paw, lifts 1px (y -> y-1 below y=41)
    #   - rear-front (11..16): becomes FAR shaded planted paw (y=45)
    #   - front-back (17..20): becomes NEAR bright planted paw (y=45)
    #   - front-front (x>=21): becomes FAR shaded reaching paw (reaches down to y=45)
    for y in range(40, fh):
        for x in range(fw):
            psb[x, y] = (0, 0, 0, 0)

    for x in range(fw):
        col_ys = [y for y in range(40, fh) if psa_ref[x, y][3] > 128]
        if not col_ys:
            continue
        if x <= 10:
            # Rear-back paw: bright foreground, gentle 1px push-off lift (keeps intact paw tip!)
            for y in col_ys:
                p = psa_ref[x, y]
                ny = max(40, y - 1) if y >= 42 else y
                psb[x, ny] = p if is_dark_outline(p) else scale_rgb(p, 1.08)
        elif x <= 16:
            # Rear-front paw: soft far-leg depth, planted at y=45
            for y in col_ys:
                p = psa_ref[x, y]
                psb[x, y] = p if is_dark_outline(p) else scale_rgb(p, 0.84)
        elif x <= 20:
            # Front-back paw: bright foreground, planted cleanly at y=45
            for y in col_ys:
                p = psa_ref[x, y]
                psb[x, y] = p if is_dark_outline(p) else scale_rgb(p, 1.08)
        else:
            # Front-front paw: soft far-leg depth, plants down +1px cleanly to y=45!
            for y in col_ys:
                p = psa_ref[x, y]
                ny = min(GROUND_Y, y + 1) if y >= 42 else y
                psb[x, ny] = p if is_dark_outline(p) else scale_rgb(p, 0.84)
                if y == 42 and psb[x, 42][3] <= 128:
                    psb[x, 42] = p if is_dark_outline(p) else scale_rgb(p, 0.84)

    # Re-lock cat head/collar
    for y in range(18, 39):
        for x in range(16 + dx, fw):
            if pib[x, y][3] > 128:
                psb[x, y] = pib[x, y]
    r1_sb = clean_floating_pixels(r1_sb)

    for c, f in enumerate((r1_idle_a, r1_idle_b, r1_sa, r1_sb)):
        out.paste(f, (c * fw, 1 * fh))
        out.paste(f.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (c * fw, 3 * fh))

    return out


def reconstruct_character(sid, src_path, out_path):
    cfg = CHAR_CFG[sid]
    im = Image.open(src_path).convert("RGBA")
    fw, fh = 32, 48

    if cfg["kind"] == "cat":
        out = build_cat_4col(im, cfg)
        os.makedirs(os.path.dirname(out_path), exist_ok=True)
        out.save(out_path)
        return out

    def getf(r, c):
        return im.crop((c * fw, r * fh, (c + 1) * fw, (r + 1) * fh))

    out = Image.new("RGBA", (4 * fw, 4 * fh), (0, 0, 0, 0))

    # Front (Row 2) & Back (Row 0): ground at y=45, center spine to x=15.5, straighten splayed legs, synthesize smooth IdleB + StrideA/B!
    for r in (0, 2):
        idle_a = ground_and_center_front_back(getf(r, 0), cfg, r)
        idle_a = straighten_front_back_legs(idle_a, cfg, r)
        idle_b = synthesize_idle_breath(idle_a, cfg, r)
        stride_a = synthesize_front_back_stride(idle_a, cfg, side=-1, row_idx=r)
        stride_b = synthesize_front_back_stride(idle_a, cfg, side=+1, row_idx=r)
        for c, f in enumerate((idle_a, idle_b, stride_a, stride_b)):
            out.paste(f, (c * fw, r * fh))

    # Side Right (Row 1) & exact horizontal mirror Left (Row 3):
    r1_idle_a, r1_sa, applied_dx, applied_dy = ground_side_pair(getf(1, 0), getf(1, 2), cfg)
    r1_idle_b = synthesize_idle_breath(r1_idle_a, cfg, 1)
    r1_sb = build_side_stride_b(r1_idle_a, r1_sa, cfg, sid, applied_dx, applied_dy)

    for c, f in enumerate((r1_idle_a, r1_idle_b, r1_sa, r1_sb)):
        out.paste(f, (c * fw, 1 * fh))
        out.paste(f.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (c * fw, 3 * fh))

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    out.save(out_path)
    return out


def main():
    parser = argparse.ArgumentParser(description="Optimize all 17 HD character 4-col (128x192) walk & idle sheets (v3).")
    parser.add_argument("out_dir", nargs="?", default=DEFAULT_OUT_DIR, help="Output directory for 128x192 walk sheets")
    parser.add_argument("--src", default=DEFAULT_SRC_DIR, help="Source directory containing baseline 4-col HD sprite sheets")
    parser.add_argument("--apply", action="store_true", help="Write directly to unity/Assets/Resources/HD/sprite and art-hd/full")
    args = parser.parse_args()

    src_dir = args.src if os.path.exists(args.src) else UNITY_SPRITE_DIR
    out_dir = UNITY_SPRITE_DIR if args.apply else args.out_dir
    ids = sorted(CHAR_CFG.keys())
    for sid in ids:
        src = os.path.join(src_dir, f"{sid}.png")
        dst = os.path.join(out_dir, f"{sid}.png")
        out = reconstruct_character(sid, src, dst)
        if args.apply:
            sub = "heroes" if sid <= 5 else "npcs"
            art_dst = os.path.join(REPO_ROOT, "art-hd", "full", sub, f"walk_{sid}", "hd.png")
            if os.path.exists(os.path.dirname(art_dst)):
                out.save(art_dst)
    print(f"[lock_hd_walks v3] optimized {len(ids)} 4-col (128x192) walk+idle sheets -> {out_dir}")


if __name__ == "__main__":
    main()
