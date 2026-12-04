#!/usr/bin/env python3
"""
Retro-Motion-Locked HD-2D Walk Cycle Reconstructor (Issue #37)

Preserves 100% of our approved NeoPixel HD-2D character art, faces,
hairstyles, colors, outlines, and wide chibi proportions while locking every
character's 4-direction walk animation strictly to the 2006 Retro motion grammar:

- All 15 2-col characters (#2,#3,#4,#11-#17,#19-#23):
    * 0.0% upper-body/head pixel boiling (dy = 0 rigid lock across frames)
    * Front (Row 2) & Back (Row 0): true alternating Left-Step <-> Right-Step
      (boot/leg lift + opposite arm swing, or asymmetric skirt/robe hem sway +
      opposite arm swing; protects #2/#14 braids and #17 staff)
    * Side (Row 1 Right): head/face/hair/braid hard-locked from standing anchor
      onto aligned open-stride body on a shared ground line; Row 3 Left = exact
      horizontal mirror of Row 1 (clean idle stop on Col 0 in both directions)
- Both 3-col heroes (#1 Akai, #5 Ada):
    * Exact Retro 3-col grammar: Col 0 = Left Stride (+2 HD px rigid bob),
      Col 1 = Neutral Standing (0 px tall), Col 2 = Right Stride (+2 HD px bob)
    * Side Row 1: Col 1 = neutral standing, Col 0 = near-arm-back wide stride,
      Col 2 = opposite scissor stride (near-arm-forward + swapped leg depth);
      Row 3 = exact reversed-column horizontal mirror of Row 1
- Quadruped #23 White Cat:
    * Locks plump adorable HD-2D head/ears/collar/torso on all 4 rows
      (zero shrinking/inflating) and animates alternating paws + gentle tail wag
"""

import os
import sys
from PIL import Image

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SRC_DIR = os.path.join(REPO_ROOT, "project-hub", "screenshots", "walk_audit", "orig_hd")
DEFAULT_OUT_DIR = os.path.join(REPO_ROOT, "project-hub", "screenshots", "walk_audit", "fixed_preview")

# Per-character anatomical configuration (verified on 4x pixel-ruler sheets)
CHAR_CFG = {
    1:  dict(kind="hero3",       arm_y=25, arm_bot=35, hip_y=36, torso_hw=8, side_head_y=22, bot_y=46),
    5:  dict(kind="hero3",       arm_y=25, arm_bot=35, hip_y=36, torso_hw=8, side_head_y=22, bot_y=46),

    2:  dict(kind="dress",       arm_y=24, arm_bot=35, hip_y=33, torso_hw=8, side_head_y=22, bot_y=46, braid_hue="orange"),
    3:  dict(kind="legged",      arm_y=25, arm_bot=35, hip_y=35, torso_hw=8, side_head_y=22, bot_y=46),
    4:  dict(kind="legged",      arm_y=25, arm_bot=35, hip_y=34, torso_hw=8, side_head_y=22, bot_y=46),

    11: dict(kind="cloak_boots", arm_y=25, arm_bot=37, hip_y=35, torso_hw=8, side_head_y=22, bot_y=46),
    12: dict(kind="cloak_boots", arm_y=25, arm_bot=37, hip_y=35, torso_hw=8, side_head_y=22, bot_y=46),
    13: dict(kind="legged",      arm_y=25, arm_bot=35, hip_y=35, torso_hw=8, side_head_y=22, bot_y=46),
    14: dict(kind="dress",       arm_y=25, arm_bot=34, hip_y=33, torso_hw=8, side_head_y=22, bot_y=46, braid_back_x=10),
    15: dict(kind="legged",      arm_y=24, arm_bot=35, hip_y=35, torso_hw=8, side_head_y=22, bot_y=46),
    16: dict(kind="dress",       arm_y=25, arm_bot=34, hip_y=33, torso_hw=8, side_head_y=22, bot_y=46, braid_back_x=10),
    17: dict(kind="sage",        arm_y=25, arm_bot=35, hip_y=34, torso_hw=8, side_head_y=23, bot_y=46),
    19: dict(kind="legged",      arm_y=29, arm_bot=37, hip_y=37, torso_hw=7, side_head_y=26, bot_y=46),
    20: dict(kind="legged",      arm_y=26, arm_bot=35, hip_y=35, torso_hw=8, side_head_y=23, bot_y=46),
    21: dict(kind="legged",      arm_y=26, arm_bot=35, hip_y=36, torso_hw=8, side_head_y=23, bot_y=46),
    22: dict(kind="legged",      arm_y=25, arm_bot=35, hip_y=35, torso_hw=8, side_head_y=22, bot_y=46, braid_back_x=9),
    23: dict(kind="cat",         bot_y=46),
}


def scale_rgb(px, factor):
    if px[3] <= 128:
        return (0, 0, 0, 0)
    r = max(0, min(255, int(round(px[0] * factor))))
    g = max(0, min(255, int(round(px[1] * factor))))
    b = max(0, min(255, int(round(px[2] * factor))))
    return (r, g, b, 255)


def is_dark_outline(px):
    return px[3] > 128 and (0.299 * px[0] + 0.587 * px[1] + 0.114 * px[2]) < 56


def shift_image(im, dx, dy):
    w, h = im.size
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(im, (dx, dy))
    return out


def normalize_frame(im, target_bot=46, center_x=True):
    """Anchor frame bottom to target_bot (exclusive, so max opaque y = target_bot - 1) and center horizontally."""
    w, h = im.size
    bb = im.getbbox()
    if not bb:
        return im.copy()
    cur_bot = bb[3]
    dy = target_bot - cur_bot
    if bb[1] + dy < 0:
        dy = -bb[1]
    dx = 0
    if center_x:
        px = im.load()
        y_split = bb[1] + int((bb[3] - bb[1]) * 0.65)
        xs = [x for y in range(bb[1], y_split) for x in range(w) if px[x, y][3] > 128]
        if xs:
            cx = (min(xs) + max(xs)) / 2.0
            dx = int(round((w - 1) / 2.0 - cx))
            if bb[0] + dx < 0:
                dx = -bb[0]
            if bb[2] + dx > w:
                dx = w - bb[2]
    return shift_image(im, dx, dy)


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


def find_best_head_alignment(anchor, target, head_y_max, search_dx=(-4, 5), search_dy=(-3, 4)):
    """Find integer (dx, dy) aligning target's head/face pixels to anchor's head/face pixels."""
    w, h = anchor.size
    pa = anchor.load()
    pt = target.load()
    best = (0, 0, 1e18)
    for dx in range(search_dx[0], search_dx[1]):
        for dy in range(search_dy[0], search_dy[1]):
            err = 0.0
            cnt = 0
            for y in range(0, min(h, head_y_max + 2)):
                sy = y - dy
                for x in range(w):
                    sx = x - dx
                    a = pa[x, y]
                    b = pt[sx, sy] if (0 <= sx < w and 0 <= sy < h) else (0, 0, 0, 0)
                    oa, ob = a[3] > 128, b[3] > 128
                    if not (oa or ob):
                        continue
                    cnt += 1
                    if oa != ob:
                        err += 220.0
                    else:
                        err += (abs(a[0] - b[0]) + abs(a[1] - b[1]) + abs(a[2] - b[2])) / 3.0
            score = err / max(1, cnt)
            if score < best[2]:
                best = (dx, dy, score)
    return best[0], best[1]


def is_orange_hair(px):
    return px[3] > 128 and px[0] > 135 and px[0] > px[2] + 45 and px[1] < px[0]


def synthesize_front_back_step(anchor, cfg, side, row_idx, head_bob=0, leg_lift=3, arm_swing=2):
    """
    Create an anatomically grounded Left-Step (side=-1) or Right-Step (side=+1)
    frame for Row 0 (Back) or Row 2 (Front) while keeping head/face/upper torso
    100% pixel-locked to `anchor` (shifted rigidly by `head_bob` on 3-col heroes).
    """
    w, h = anchor.size
    kind = cfg["kind"]
    arm_y = cfg["arm_y"]
    arm_bot = cfg["arm_bot"]
    hip_y = cfg["hip_y"]
    torso_hw = cfg["torso_hw"]
    braid_hue = cfg.get("braid_hue")

    apx = anchor.load()
    bb = anchor.getbbox()
    if not bb:
        return anchor.copy()
    bot_y = bb[3] - 1  # inclusive lowest opaque y
    txs = [x for y in range(max(0, arm_y - 4), min(h, hip_y)) for x in range(w) if apx[x, y][3] > 128]
    cx = (min(txs) + max(txs)) / 2.0 if txs else 15.5
    cx_int = int(round(cx))

    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    opx = out.load()

    # 1. Copy rigid head + upper chest (with head_bob vertical shift)
    for y in range(0, hip_y):
        ny = y + head_bob
        if 0 <= ny < h:
            for x in range(w):
                opx[x, ny] = apx[x, y]

    # 2. Articulate outer forearms/hands cleanly in [arm_y .. arm_bot]
    is_sage = (kind == "sage")
    def is_protected_pixel(x, y, px):
        if braid_hue == "orange" and row_idx == 2 and x >= cx_int + 3 and y <= 33 and is_orange_hair(px):
            return True
        if is_sage:
            if row_idx == 2 and x <= 7:
                return True
            if row_idx == 0 and x >= 23:
                return True
        return False

    for arm_side in (-1, 1):
        swing_dy = arm_swing if (arm_side != side) else -arm_swing
        if arm_side == -1:
            xs = list(range(0, max(0, cx_int - torso_hw + 1)))
        else:
            xs = list(range(min(w, cx_int + torso_hw), w))

        arm_pixels = {}
        for y in range(arm_y, min(h, arm_bot + 1)):
            for x in xs:
                p = apx[x, y]
                if p[3] > 128 and not is_protected_pixel(x, y, p):
                    arm_pixels[(x, y)] = p

        # Clear old arm pixels (strictly below shoulder hinge arm_y + 1)
        for (x, y) in arm_pixels:
            if y < arm_y + 2:
                continue
            ny = y + head_bob
            if 0 <= ny < h and ny < hip_y + head_bob:
                opx[x, ny] = (0, 0, 0, 0)

        shade = 1.03 if swing_dy > 0 else 0.92
        for (x, y), p in arm_pixels.items():
            if y < arm_y + 2:
                local_dy = 0
            elif y < arm_y + 4:
                local_dy = int(round(swing_dy * 0.5))
            else:
                local_dy = swing_dy
            ny = y + head_bob + local_dy
            if 0 <= ny < h:
                if not is_protected_pixel(x, ny, opx[x, ny]):
                    opx[x, ny] = p if is_dark_outline(p) else scale_rgb(p, shade)

        # Seam fill: close any 1px vertical tear created at shoulder hinge for BOTH swing directions
        for x in xs:
            for y in range(max(1, arm_y + head_bob - 1), min(h - 1, arm_bot + head_bob + 2)):
                if opx[x, y][3] <= 128:
                    above = opx[x, y - 1]
                    below = opx[x, y + 1]
                    if above[3] > 128 and below[3] > 128:
                        opx[x, y] = above

    # Sage's wooden staff gentle vertical bob (0 on c0, -1 on c1 — matches Retro #17!)
    if is_sage:
        staff_dy = 0 if side == -1 else -1
        staff_xs = range(0, 8) if row_idx == 2 else range(23, w)
        staff_px = {}
        for y in range(10, min(h, bot_y + 1)):
            for x in staff_xs:
                if apx[x, y][3] > 128:
                    staff_px[(x, y)] = apx[x, y]
                    if 0 <= y + head_bob < h:
                        opx[x, y + head_bob] = (0, 0, 0, 0)
        for (x, y), p in staff_px.items():
            ny = y + head_bob + staff_dy
            if 0 <= ny < h:
                opx[x, ny] = p

    # 3. Synthesize Lower Body [hip_y .. bot_y] with TRUE Left/Right Stride Alternation!
    hip_dst = hip_y + head_bob
    for leg_side in (-1, 1):
        is_planted = (leg_side == side)
        xs = range(0, cx_int) if leg_side == -1 else range(cx_int, w)

        for x in xs:
            if is_sage and ((row_idx == 2 and x <= 7) or (row_idx == 0 and x >= 23)):
                continue

            col_ys = [y for y in range(hip_y, min(h, bot_y + 1)) if apx[x, y][3] > 128]
            if not col_ys:
                continue
            col_bot = max(col_ys)

            if kind in ("dress", "sage"):
                dist_from_center = abs(x - cx)
                t_hem = min(1.0, dist_from_center / 5.0)
                col_lift = 0 if is_planted else int(round(leg_lift * (0.45 + 0.55 * t_hem)))
            elif kind == "cloak_boots":
                dist_from_center = abs(x - cx)
                t_hem = min(1.0, dist_from_center / 3.5)
                col_lift = 0 if is_planted else int(round(leg_lift * (0.5 + 0.5 * t_hem)))
            else:
                col_lift = 0 if is_planted else leg_lift

            dst_bot = min(h - 1, col_bot - col_lift)
            dst_top = hip_dst
            if dst_bot <= dst_top + 1:
                continue

            src_span = max(1, col_bot - hip_y)
            dst_span = max(1, dst_bot - dst_top)
            sole_keep = min(3, dst_span // 2)
            shade = 1.03 if is_planted else 0.89

            for y_dst in range(dst_top, dst_bot + 1):
                from_bottom = dst_bot - y_dst
                if from_bottom < sole_keep:
                    y_src = col_bot - from_bottom
                else:
                    u = (y_dst - dst_top) / max(1, dst_span - sole_keep)
                    y_src = hip_y + int(round(u * max(0, src_span - sole_keep)))
                y_src = max(hip_y, min(col_bot, y_src))
                p = apx[x, y_src]
                if p[3] > 128:
                    if not is_planted and not is_dark_outline(p) and y_dst >= dst_top + 2:
                        p_out = scale_rgb(p, shade)
                    elif is_planted and not is_dark_outline(p) and from_bottom < 4:
                        p_out = scale_rgb(p, shade)
                    else:
                        p_out = p
                    opx[x, y_dst] = p_out

            if not is_planted and dst_bot + 1 < h and opx[x, dst_bot][3] > 128:
                if not is_dark_outline(opx[x, dst_bot]):
                    opx[x, dst_bot] = scale_rgb(opx[x, dst_bot], 0.38)

    return clean_floating_pixels(out)


def build_side_2col(r1c0_raw, r1c1_raw, cfg, sid):
    """Build rock-solid 2-col Row 1 (Right) pair [c0_standing, c1_stride]."""
    w, h = r1c0_raw.size
    bot_y = cfg["bot_y"]
    head_y = cfg["side_head_y"]
    braid_back_x = cfg.get("braid_back_x", None)

    c0 = normalize_frame(r1c0_raw, target_bot=bot_y, center_x=True)
    # Clamp c0 bottom strictly inside [0, bot_y) in case top clamp prevented full shift
    bb0 = c0.getbbox()
    eff_bot = bb0[3] if bb0 else bot_y

    dx_h, _ = find_best_head_alignment(c0, r1c1_raw, head_y)
    bb1 = r1c1_raw.getbbox()
    dy_foot = (eff_bot - bb1[3]) if bb1 else 0
    c1 = shift_image(r1c1_raw, dx_h, dy_foot)

    p0 = c0.load()
    p1 = c1.load()

    # 1. Hard-lock entire head + hair + face + helmet/crown [0 .. head_y)
    for y in range(0, head_y):
        for x in range(w):
            p1[x, y] = p0[x, y]

    # 2. Protect long trailing braids/hair hanging behind the back
    if braid_back_x is not None:
        for y in range(head_y, min(h, 34)):
            for x in range(0, braid_back_x + 1):
                if p0[x, y][3] > 128:
                    p1[x, y] = p0[x, y]
    elif cfg.get("braid_hue") == "orange":
        for y in range(head_y, min(h, 35)):
            for x in range(0, 12):
                if is_orange_hair(p0[x, y]):
                    p1[x, y] = p0[x, y]

    # 3. Refined stride polish for #17 Sage (clean stepping boot tucked under forward-flared robe hem + gentle staff advance)
    if sid == 17:
        p1_copy = c1.copy().load()
        # Gently flare front robe hem +2px forward and back hem -1px back on y=37..44
        for y in range(37, min(h, eff_bot - 1)):
            for x in range(w - 1, 16, -1):
                if p1_copy[x - 2, y][3] > 128 and x >= 18:
                    p1[x, y] = p1_copy[x - 2, y]
            for x in range(1, 11):
                if p1_copy[x + 1, y][3] > 128 and x <= 9:
                    p1[x - 1, y] = p1_copy[x, y]
        # Sculpted rounded leather boot toe peeking cleanly under front robe at x=21..25, y=42..45
        boot_px = [
            (22, 42, (94, 68, 50, 255)), (23, 42, (74, 52, 40, 255)), (24, 42, (36, 26, 28, 255)),
            (21, 43, (112, 82, 58, 255)), (22, 43, (96, 70, 52, 255)), (23, 43, (78, 56, 42, 255)), (24, 43, (40, 28, 30, 255)),
            (21, 44, (78, 56, 42, 255)), (22, 44, (64, 46, 36, 255)), (23, 44, (54, 38, 32, 255)), (24, 44, (32, 22, 24, 255)),
            (21, 45, (28, 20, 24, 255)), (22, 45, (28, 20, 24, 255)), (23, 45, (28, 20, 24, 255)),
        ]
        for bx, by, col in boot_px:
            if by < eff_bot:
                p1[bx, by] = col

    # 4. Seam cleanup across y = head_y
    for x in range(w):
        if p1[x, head_y][3] <= 128:
            above = p1[x, head_y - 1] if head_y > 0 else (0, 0, 0, 0)
            below = p1[x, head_y + 1] if head_y + 1 < h else (0, 0, 0, 0)
            if above[3] > 128 and below[3] > 128:
                p1[x, head_y] = below

    c1 = clean_floating_pixels(c1)
    return c0, c1


def build_hero3_side(orig_c0, orig_c2, cfg, sid):
    """
    Build Retro-locked 3-col Side Row 1 (Right) for #1 Akai & #5 Ada:
      - Col 1 (Neutral Standing): orig_c0 tall (topY = 0, botY = 45..46)
      - Col 0 (Stride A, +2px bob): locked head from Col 1 (+2px) + aligned orig_c2 wide stride
      - Col 2 (Stride B, +2px bob): locked head from Col 1 (+2px) + clean opposite scissor stride
        (near arm forward, far leg forward/darker, near leg back/brighter), strictly anchored to same ground botY!
    """
    w, h = orig_c0.size
    head_y = cfg["side_head_y"]
    bob = 2

    # Col 1: Standing neutral — topY = 0 so +2px bob never clips
    c1 = normalize_frame(orig_c0, target_bot=45, center_x=True)
    bb1 = c1.getbbox()
    if bb1 and bb1[1] > 0:
        c1 = shift_image(c1, 0, -bb1[1])
    bb1 = c1.getbbox()
    ground_bot = min(46, bb1[3] + 1) if bb1 else 46  # exclusive y of ground contact for stride frames

    # Col 0: Stride A — align orig_c2 horizontally to c1, anchor feet at exact ground_bot!
    dx_h, _ = find_best_head_alignment(c1, orig_c2, head_y)
    bb2 = orig_c2.getbbox()
    dy_foot = (ground_bot - bb2[3]) if bb2 else 1
    c0 = shift_image(orig_c2, dx_h, dy_foot)

    p1 = c1.load()
    p0 = c0.load()
    for y in range(0, bob):
        for x in range(w):
            p0[x, y] = (0, 0, 0, 0)
    for y in range(0, head_y):
        ny = y + bob
        if 0 <= ny < h:
            for x in range(w):
                p0[x, ny] = p1[x, y]
    seam_y = head_y + bob
    for x in range(w):
        if seam_y < h - 1 and p0[x, seam_y][3] <= 128 and p0[x, seam_y - 1][3] > 128 and p0[x, seam_y + 1][3] > 128:
            p0[x, seam_y] = p0[x, seam_y + 1]
    c0 = clean_floating_pixels(c0)

    # Col 2: Stride B (OPPOSITE scissor stride!) — strictly clean below y=36 all the way to h=48!
    c2 = shift_image(c1, 0, bob)
    p2 = c2.load()
    p0_ref = c0.load()
    p1_bob = shift_image(c1, 0, bob).load()

    # Clear ENTIRE lower region [36 .. h) so ZERO stray boot pixels from shifted c1 remain!
    for y in range(36, h):
        for x in range(w):
            p2[x, y] = (0, 0, 0, 0)

    # Copy torso/back cape from Col 0 in y = 24..36 cleanly so moving the near arm forward reveals crisp armor/belt
    for y in range(24, 36):
        for x in range(5, 23):
            if p0_ref[x, y][3] > 128:
                p2[x, y] = p0_ref[x, y]

    # Copy cape tail (leftmost cloak x=1..9, y=34..43) smoothly from shifted Col 1 (+1px right gentle sway)
    for y in range(34, min(ground_bot - 2, 44)):
        for x in range(1, 10):
            if p1_bob[x, y][3] > 128:
                p2[min(w - 1, x + 1), y] = p1_bob[x, y]

    # Copy scissor legs from Col 0 within [36 .. ground_bot), swapping near/far leg depth lighting!
    for y in range(36, ground_bot):
        for x in range(8, 29):
            sp = p0_ref[x, y]
            if sp[3] > 128:
                if x >= 17:
                    # Forward-reaching FAR leg (tucked 1px closer & shaded darker for clear far-leg depth)
                    nx = max(0, x - 1)
                    p2[nx, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 0.80)
                elif x <= 14:
                    # Back-pushing NEAR leg (brighter foreground leg!)
                    nx = max(0, x - 1)
                    p2[nx, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 1.12)
                else:
                    p2[x, y] = sp

    # Swing NEAR ARM FORWARD across waist/belly (source arm in standing Col 1: x=10..16, y=25..36)
    arm_box = {}
    for y in range(25, 36):
        for x in range(10, 17):
            q = p1[x, y]
            if q[3] > 128:
                arm_box[(x, y)] = q
    for (x, y), q in arm_box.items():
        t = (y - 25) / 10.0
        dx_arm = int(round(1.0 + 4.5 * t))
        dy_arm = int(round(-1.2 * t))
        nx = x + dx_arm
        ny = y + bob + dy_arm
        if 0 <= nx < w and 0 <= ny < ground_bot:
            p2[nx, ny] = q if is_dark_outline(q) else scale_rgb(q, 1.05)

    # Re-lock Col 1's head + hair + face shifted DOWN +2px cleanly on top of Col 2!
    for y in range(0, bob):
        for x in range(w):
            p2[x, y] = (0, 0, 0, 0)
    for y in range(0, head_y):
        ny = y + bob
        if 0 <= ny < h:
            for x in range(w):
                if p1[x, y][3] > 128 or y < 18:
                    p2[x, ny] = p1[x, y]
    c2 = clean_floating_pixels(c2)

    return c0, c1, c2


def build_cat_sheet(src_im):
    """Build adorable, 100% consistent #23 White Cat walk sheet (64x192, 2x4)."""
    fw, fh = 32, 48
    def getf(r, c):
        return src_im.crop((c * fw, r * fh, (c + 1) * fw, (r + 1) * fh))

    def cat_fb_step(base, side, is_front):
        im = base.copy()
        bp = base.load()
        px = im.load()
        cx = 16
        lift_xs = range(cx, fw) if side == -1 else range(0, cx)
        for x in lift_xs:
            if is_front and x >= 22:
                continue
            ys = [y for y in range(38, 46) if bp[x, y][3] > 128]
            if not ys:
                continue
            cbot = max(ys)
            lift = 3
            for y in range(38, 46):
                px[x, y] = (0, 0, 0, 0)
            dst_bot = cbot - lift
            for yd in range(38, dst_bot + 1):
                u = (yd - 38) / max(1, dst_bot - 38)
                ysrc = 38 + int(round(u * (cbot - 38)))
                p = bp[x, ysrc]
                if p[3] > 128:
                    px[x, yd] = p if is_dark_outline(p) else scale_rgb(p, 0.90)
            if dst_bot < 45 and px[x, dst_bot][3] > 128 and not is_dark_outline(px[x, dst_bot]):
                px[x, dst_bot] = scale_rgb(px[x, dst_bot], 0.42)
        if is_front and side == 1:
            tail = {}
            for y in range(33, 44):
                for x in range(21, fw):
                    if bp[x, y][3] > 128:
                        tail[(x, y)] = bp[x, y]
                        px[x, y] = (0, 0, 0, 0)
            for (x, y), p in tail.items():
                px[x, max(0, y - 1)] = p
        elif not is_front and side == 1:
            for y in range(31, 43):
                for x in range(12, 20):
                    mx = 31 - x
                    if bp[mx, y][3] > 128 and bp[x, y][3] > 128:
                        px[x, y] = bp[mx, y]
        return clean_floating_pixels(im)

    r0_base = normalize_frame(getf(0, 0), target_bot=46, center_x=True)
    r0c0 = cat_fb_step(r0_base, -1, is_front=False)
    r0c1 = cat_fb_step(r0_base, +1, is_front=False)

    r2_base = normalize_frame(getf(2, 0), target_bot=46, center_x=True)
    r2c0 = cat_fb_step(r2_base, -1, is_front=True)
    r2c1 = cat_fb_step(r2_base, +1, is_front=True)

    r1c0 = normalize_frame(getf(1, 0), target_bot=46, center_x=True)
    r1c1_raw = getf(1, 1)
    bb1 = r1c1_raw.getbbox()
    dy_foot = 46 - bb1[3] if bb1 else 0
    p0 = r1c0.load()
    pr = r1c1_raw.load()
    best_dx, best_err = 0, 1e18
    for dx in range(-4, 5):
        err = cnt = 0
        for y in range(20, 38):
            for x in range(15, fw):
                sx, sy = x - dx, y - dy_foot
                a = p0[x, y]
                b = pr[sx, sy] if (0 <= sx < fw and 0 <= sy < fh) else (0, 0, 0, 0)
                if a[3] <= 128 and b[3] <= 128:
                    continue
                cnt += 1
                err += 200 if (a[3] > 128) != (b[3] > 128) else (abs(a[0] - b[0]) + abs(a[1] - b[1]) + abs(a[2] - b[2])) / 3.0
        sc = err / max(1, cnt)
        if sc < best_err:
            best_dx, best_err = dx, sc

    r1c1 = shift_image(r1c1_raw, best_dx, dy_foot)
    p1 = r1c1.load()
    for y in range(18, 38):
        for x in range(16, fw):
            p1[x, y] = p0[x, y]
    for y in range(32, 37):
        for x in range(11, 17):
            if p0[x, y][3] > 128:
                p1[x, y] = p0[x, y]
    r1c1 = clean_floating_pixels(r1c1)

    r3c0 = r1c0.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    r3c1 = r1c1.transpose(Image.Transpose.FLIP_LEFT_RIGHT)

    out = Image.new("RGBA", (64, 192), (0, 0, 0, 0))
    for r, row_frames in enumerate(([r0c0, r0c1], [r1c0, r1c1], [r2c0, r2c1], [r3c0, r3c1])):
        for c, f in enumerate(row_frames):
            out.paste(f, (c * fw, r * fh))
    return out


def reconstruct_character(sid, src_path, out_path):
    cfg = CHAR_CFG[sid]
    im = Image.open(src_path).convert("RGBA")
    W, H = im.size
    cols = 3 if W == 96 else 2
    fw, fh = W // cols, H // 4

    if cfg["kind"] == "cat":
        out = build_cat_sheet(im)
        os.makedirs(os.path.dirname(out_path), exist_ok=True)
        out.save(out_path)
        return out

    def getf(r, c):
        return im.crop((c * fw, r * fh, (c + 1) * fw, (r + 1) * fh))

    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    if cols == 3:
        for r in (0, 2):
            neutral = normalize_frame(getf(r, 0), target_bot=45, center_x=True)
            bb = neutral.getbbox()
            if bb and bb[1] > 0:
                neutral = shift_image(neutral, 0, -min(bb[1], 1))
            c0 = synthesize_front_back_step(neutral, cfg, side=-1, row_idx=r, head_bob=2, leg_lift=3, arm_swing=2)
            c2 = synthesize_front_back_step(neutral, cfg, side=+1, row_idx=r, head_bob=2, leg_lift=3, arm_swing=2)
            out.paste(c0, (0 * fw, r * fh))
            out.paste(neutral, (1 * fw, r * fh))
            out.paste(c2, (2 * fw, r * fh))

        r1c0, r1c1, r1c2 = build_hero3_side(getf(1, 0), getf(1, 2), cfg, sid)
        out.paste(r1c0, (0 * fw, 1 * fh))
        out.paste(r1c1, (1 * fw, 1 * fh))
        out.paste(r1c2, (2 * fw, 1 * fh))

        out.paste(r1c2.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (0 * fw, 3 * fh))
        out.paste(r1c1.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (1 * fw, 3 * fh))
        out.paste(r1c0.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (2 * fw, 3 * fh))
    else:
        for r in (0, 2):
            anchor = normalize_frame(getf(r, 0), target_bot=cfg["bot_y"], center_x=True)
            lift = 3 if cfg["kind"] in ("legged", "cloak_boots") else 2
            c0 = synthesize_front_back_step(anchor, cfg, side=-1, row_idx=r, head_bob=0, leg_lift=lift, arm_swing=2)
            c1 = synthesize_front_back_step(anchor, cfg, side=+1, row_idx=r, head_bob=0, leg_lift=lift, arm_swing=2)
            out.paste(c0, (0 * fw, r * fh))
            out.paste(c1, (1 * fw, r * fh))

        r1c0, r1c1 = build_side_2col(getf(1, 0), getf(1, 1), cfg, sid)
        out.paste(r1c0, (0 * fw, 1 * fh))
        out.paste(r1c1, (1 * fw, 1 * fh))
        out.paste(r1c0.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (0 * fw, 3 * fh))
        out.paste(r1c1.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (1 * fw, 3 * fh))

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    out.save(out_path)
    return out


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT_DIR
    ids = sorted(CHAR_CFG.keys())
    for sid in ids:
        src = os.path.join(SRC_DIR, f"{sid}.png")
        dst = os.path.join(out_dir, f"{sid}.png")
        reconstruct_character(sid, src, dst)
    print(f"[lock_hd_walks] reconstructed {len(ids)} walk sheets -> {out_dir}")


if __name__ == "__main__":
    main()
