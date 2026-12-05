#!/usr/bin/env python3
"""
Unified 4-Column HD-2D Walk + Breathing Idle Reconstructor (Issue #3)

Upgrades all 17 NeoPixel HD-2D character walk sheets (#1-#5 heroes, #11-#17 & #19-#23 NPCs)
to a single clean 4-column x 4-row layout (128x192, each frame 32x48 HD px):

  Col 0 = Idle Stand A  (grounded neutral standing pose, both feet flat & planted — first frame is ALWAYS Idle!)
  Col 1 = Idle Breath B (gentle +1 HD px breathing settle, feet 100% locked to ground, subtle hem/tail/arm settle)
  Col 2 = Walk Stride A (left stride on Front/Back, Stride A on Side)
  Col 3 = Walk Stride B (right stride on Front/Back, opposite scissor Stride B on Side)

Row convention (matching original RC1 sprite sheets):
  Row 0 = Up (Back)
  Row 1 = Right
  Row 2 = Down (Front)
  Row 3 = Left (exact horizontal mirror of Row 1, column-for-column)

Supports reading from either:
  - 2-col (64x192) / 3-col (96x192) NeoPixel HD sheets (recovers neutral standing on 2-col Front/Back
    from the planted left half of c0 + planted right half of c1 + un-swung neutral arms, and uses c1
    as neutral standing on 3-col heroes), OR
  - Existing 4-col (128x192) sheets (idempotent: preserves Col 0 / Col 2 / Col 3 and rebuilds Col 1).
"""

import argparse
import os
import sys
from PIL import Image

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
DEFAULT_SRC_DIR = os.path.join(REPO_ROOT, "unity", "Assets", "Resources", "HD", "sprite")
DEFAULT_OUT_DIR = os.path.join(REPO_ROOT, "project-hub", "screenshots", "walk_audit", "preview_4col")

# Per-character anatomical configuration (verified on 6x pixel-ruler sheets)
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
    23: dict(kind="cat",         arm_y=30, arm_bot=38, hip_y=38, torso_hw=8, side_head_y=28, bot_y=46),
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


def is_orange_hair(px):
    return px[3] > 128 and px[0] > 135 and px[0] > px[2] + 45 and px[1] < px[0]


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


def get_torso_center_x(im, arm_y, hip_y):
    w, h = im.size
    px = im.load()
    txs = [x for y in range(max(0, arm_y - 4), min(h, hip_y)) for x in range(w) if px[x, y][3] > 128]
    cx = (min(txs) + max(txs)) / 2.0 if txs else 15.5
    return cx, int(round(cx))


def recover_front_back_idle_from_2col(c0, c1, cfg, row_idx, arm_swing=2):
    """
    Recover a crisp, symmetrical, both-feet-planted Neutral Standing frame (Col 0)
    from a 2-col Front (Row 2) or Back (Row 0) alternating-step pair [c0(left planted), c1(right planted)]:
      - Head + inner chest: exact pixels from c0 (identical to c1, zero boiling)
      - Lower body left half (x < cx_int): planted left leg/hem from c0 (un-boosted)
      - Lower body right half (x >= cx_int): planted right leg/hem from c1 (un-boosted)
      - Outer arms: un-swing the downward-swung arm (left arm from c1, right arm from c0)
        back up to exact neutral hanging height, preserving protected hair/braid/staff pixels!
    """
    w, h = c0.size
    kind = cfg["kind"]
    arm_y = cfg["arm_y"]
    arm_bot = cfg["arm_bot"]
    hip_y = cfg["hip_y"]
    torso_hw = cfg["torso_hw"]
    braid_hue = cfg.get("braid_hue")
    is_sage = (kind == "sage")

    p0 = c0.load()
    p1 = c1.load()
    _, cx_int = get_torso_center_x(c0, arm_y, hip_y)

    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    opx = out.load()

    def is_protected(x, y, px):
        if braid_hue == "orange" and row_idx == 2 and x >= cx_int + 3 and y <= 33 and is_orange_hair(px):
            return True
        if is_sage:
            if row_idx == 2 and x <= 7:
                return True
            if row_idx == 0 and x >= 23:
                return True
        return False

    # 1. Copy rigid head + inner upper chest [0 .. hip_y)
    for y in range(0, hip_y):
        for x in range(w):
            opx[x, y] = p0[x, y]

    # 2. Copy planted lower body [hip_y .. h): left half from c0 (planted), right half from c1 (planted)
    bb0 = c0.getbbox()
    bot_y = (bb0[3] - 1) if bb0 else (cfg["bot_y"] - 1)
    for y in range(hip_y, h):
        for x in range(w):
            if is_sage and ((row_idx == 2 and x <= 7) or (row_idx == 0 and x >= 23)):
                opx[x, y] = p0[x, y]
                continue
            src_px = p0[x, y] if x < cx_int else p1[x, y]
            if src_px[3] > 128:
                # Undo the subtle 1.03x planted-boot brightness lift from previous pass
                if y >= bot_y - 3 and not is_dark_outline(src_px):
                    opx[x, y] = scale_rgb(src_px, 1.0 / 1.03)
                else:
                    opx[x, y] = src_px

    # 3. Restore neutral symmetrical arms by un-swinging the downward-extended arm
    #    (left arm was +arm_swing in c1; right arm was +arm_swing in c0)
    for arm_side in (-1, 1):
        src_arm = p1 if arm_side == -1 else p0
        if arm_side == -1:
            xs = list(range(0, max(0, cx_int - torso_hw + 1)))
        else:
            xs = list(range(min(w, cx_int + torso_hw), w))

        # Clear old swung outer-arm pixels below shoulder hinge arm_y + 1
        for y in range(arm_y + 2, min(h, arm_bot + arm_swing + 2)):
            for x in xs:
                if is_protected(x, y, opx[x, y]):
                    continue
                if y < hip_y:
                    opx[x, y] = (0, 0, 0, 0)
                elif kind != "cloak_boots":
                    # Only clear arm pixels that bled outside the lower-body hip silhouette
                    if src_arm[x, y][3] > 128 and (p0[x, y][3] <= 128 or p1[x, y][3] <= 128):
                        opx[x, y] = (0, 0, 0, 0)

        # Re-project forearm pixels back up to neutral position
        # Forward mapping was: y < arm_y+2 -> dy=0; y in [arm_y+2..arm_y+3] -> dy=+1; y >= arm_y+4 -> dy=+2
        for y_orig in range(arm_y, min(h, arm_bot + 1)):
            if y_orig < arm_y + 2:
                dy = 0
            elif y_orig < arm_y + 4:
                dy = int(round(arm_swing * 0.5))
            else:
                dy = arm_swing
            y_src = y_orig + dy
            if y_src >= h:
                continue
            for x in xs:
                p = src_arm[x, y_src]
                if p[3] <= 128 or is_protected(x, y_orig, p) or is_protected(x, y_orig, opx[x, y_orig]):
                    continue
                # Avoid overwriting planted leg/dress/cloak pixels inside hip if the arm hangs outside
                if y_orig >= hip_y and opx[x, y_orig][3] > 128:
                    continue
                opx[x, y_orig] = p if is_dark_outline(p) else scale_rgb(p, 1.0 / 1.03)

        # Close any 1px vertical hinge gap at shoulder/elbow
        for x in xs:
            for y in range(max(1, arm_y), min(h - 1, arm_bot + 1)):
                if opx[x, y][3] <= 128:
                    above = opx[x, y - 1]
                    below = opx[x, y + 1]
                    if above[3] > 128 and below[3] > 128:
                        opx[x, y] = above
        # Clean stray 1px arm tips left right below arm_bot outside lower body
        if kind == "legged":
            for x in xs:
                for y in range(arm_bot + 1, min(h, arm_bot + arm_swing + 2)):
                    if opx[x, y][3] > 128 and (y - 1 >= 0 and opx[x, y - 1][3] <= 128):
                        # Disconnected leftover finger/outline pixel below the un-swung hand
                        opx[x, y] = (0, 0, 0, 0)

    # 4. Re-stamp protected sage staff cleanly from c0 (staff_dy == 0)
    if is_sage:
        staff_xs = range(0, 8) if row_idx == 2 else range(23, w)
        for y in range(0, h):
            for x in staff_xs:
                if p0[x, y][3] > 128:
                    opx[x, y] = p0[x, y]

    # 5. Re-stamp #2 orange braid cleanly on Front Row 2
    if braid_hue == "orange" and row_idx == 2:
        for y in range(0, 34):
            for x in range(cx_int + 3, w):
                if is_orange_hair(p0[x, y]):
                    opx[x, y] = p0[x, y]

    return clean_floating_pixels(out)


def synthesize_idle_breath(idle_a, cfg, row_idx, sid):
    """
    Create Col 1 (Idle Breath B) from Col 0 (Idle Stand A):
      - Feet & lower legs below waist seam stay 100% PLANTED on the ground (0px shift, 0 jitter)
      - Head + face + hair + chest + arms settle gently +1 HD pixel downward (clean 1px exhale)
      - Protected sage staff bottom tip stays planted on the ground while hand/robe breathes
      - Cat (#23) gets a soft +1px breathing settle + cute 1px tail-tip wag
    """
    w, h = idle_a.size
    kind = cfg["kind"]
    hip_y = cfg["hip_y"]
    apx = idle_a.load()

    if kind == "cat":
        return synthesize_cat_idle_breath(idle_a, row_idx)

    # Waist seam row: compress 1px right at the belt/waist line so legs stay 100% locked
    if row_idx in (0, 2):
        seam_y = hip_y
    else:
        # Side view: compress 1px right above the legs/boots
        seam_y = min(h - 7, hip_y + 1)

    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    opx = out.load()

    # 1. Stationary lower body [seam_y + 1 .. h): 100% locked feet & boots!
    for y in range(seam_y + 1, h):
        for x in range(w):
            opx[x, y] = apx[x, y]

    # 2. Gentle +1 HD px downward breath settle for upper body [0 .. seam_y - 1] -> [1 .. seam_y]
    for y in range(0, seam_y):
        ny = y + 1
        if ny < h:
            for x in range(w):
                opx[x, ny] = apx[x, y]

    # 3. Handle arms/hands extending slightly below seam_y (e.g., #11/#12/#19 where arm_bot > hip_y)
    #    Keep outer hanging hand tips moving +1px smoothly with shoulders if they are outside the legs!
    if row_idx in (0, 2) and cfg["arm_bot"] >= seam_y:
        _, cx_int = get_torso_center_x(idle_a, cfg["arm_y"], hip_y)
        torso_hw = cfg["torso_hw"]
        outer_xs = list(range(0, max(0, cx_int - torso_hw + 1))) + list(range(min(w, cx_int + torso_hw), w))
        for x in outer_xs:
            if kind == "sage" and ((row_idx == 2 and x <= 7) or (row_idx == 0 and x >= 23)):
                continue
            for y in range(min(h - 2, cfg["arm_bot"]), seam_y - 1, -1):
                p = apx[x, y]
                if p[3] > 128 and apx[x, y + 1][3] <= 128:
                    opx[x, y + 1] = p

    # 4. Keep #17 Sage's wooden staff bottom planted on the ground while top moves gently with hand
    if kind == "sage":
        if row_idx == 2:
            staff_xs = range(0, 8)
            for y in range(seam_y, h):
                for x in staff_xs:
                    opx[x, y] = apx[x, y]
        elif row_idx == 0:
            staff_xs = range(23, w)
            for y in range(seam_y, h):
                for x in staff_xs:
                    opx[x, y] = apx[x, y]
        elif row_idx == 1:
            # Right side: staff is at the front (x >= 21); keep bottom planted on ground
            for y in range(seam_y, h):
                for x in range(21, w):
                    opx[x, y] = apx[x, y]

    # 5. Seamless waist join: if shifting created a 1px transparent crack at seam_y+1, bridge cleanly
    for x in range(w):
        if seam_y + 1 < h and opx[x, seam_y][3] > 128 and opx[x, seam_y + 1][3] <= 128:
            if seam_y + 2 < h and opx[x, seam_y + 2][3] > 128:
                opx[x, seam_y + 1] = opx[x, seam_y]
        if seam_y < h and opx[x, seam_y][3] <= 128 and seam_y > 0 and seam_y + 1 < h:
            if opx[x, seam_y - 1][3] > 128 and opx[x, seam_y + 1][3] > 128:
                opx[x, seam_y] = opx[x, seam_y + 1]

    return clean_floating_pixels(out)


def synthesize_cat_idle_breath(idle_a, row_idx):
    """Cute breathing idle for #23 White Cat: paws planted, +1px body/ear settle + gentle 1px tail-tip wag."""
    w, h = idle_a.size
    apx = idle_a.load()
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    opx = out.load()

    seam_y = 39  # paws are in y=40..45

    # Paws stay 100% planted
    for y in range(seam_y + 1, h):
        for x in range(w):
            opx[x, y] = apx[x, y]

    if row_idx in (0, 2):
        # Front / Back: gentle +1px head/ears/torso breathing settle
        for y in range(0, seam_y):
            for x in range(w):
                opx[x, y + 1] = apx[x, y]
    else:
        # Side Right (Row 1): body/head +1px down, upright tail tip (x<=12, y<=35) wags 1px left!
        for y in range(0, seam_y):
            for x in range(w):
                p = apx[x, y]
                if p[3] <= 128:
                    continue
                if x <= 12 and y <= 34:
                    # Tail tip gentle 1px wag back
                    nx = max(0, x - (1 if y <= 31 else 0))
                    opx[nx, y + 1] = p
                else:
                    opx[x, y + 1] = p

    # Close any 1px seam gap
    for x in range(w):
        if opx[x, seam_y][3] <= 128 and opx[x, seam_y - 1][3] > 128 and opx[x, seam_y + 1][3] > 128:
            opx[x, seam_y] = opx[x, seam_y + 1]

    return clean_floating_pixels(out)


def build_side_stride_b_2col(idle_a, stride_a, cfg, sid):
    """
    Build clean opposite scissor Stride B (Col 3) on Side Row 1 (Right) for the 14 humanoid
    previously-2-col characters so sideways walking is a true 4-beat alternating walk cycle
    [Stride A -> Idle A -> Stride B -> Idle A] with 0% head boiling!
    """
    w, h = idle_a.size
    kind = cfg["kind"]
    head_y = cfg["side_head_y"]
    hip_y = cfg["hip_y"]
    braid_back_x = cfg.get("braid_back_x", None)

    p_idle = idle_a.load()
    p_sa = stride_a.load()
    bb_sa = stride_a.getbbox()
    ground_bot = bb_sa[3] if bb_sa else cfg["bot_y"]

    # Start from Stride A (which already has head locked to Idle A and clean grounded feet)
    sb = stride_a.copy()
    psb = sb.load()

    if kind == "legged":
        # Clean upper torso [head_y .. hip_y) from Idle A first so Stride A's back-swung arm
        # never leaves a ghost double-arm behind when we swing the near arm forward!
        for y in range(head_y, hip_y):
            for x in range(w):
                psb[x, y] = p_idle[x, y]

        # Swap near/far leg depth shading in lower stride region [hip_y .. ground_bot)
        # Forward leg (right side, x >= 17) becomes the FAR leg (tucked 1px closer & shaded darker 0.82)
        # Rear leg (left side, x <= 14) becomes the NEAR leg (brighter foreground 1.11)
        for y in range(hip_y, min(h, ground_bot)):
            for x in range(w):
                psb[x, y] = (0, 0, 0, 0)

        for y in range(hip_y, min(h, ground_bot)):
            for x in range(w):
                sp = p_sa[x, y]
                if sp[3] <= 128:
                    continue
                if x >= 17:
                    nx = max(0, x - 1)
                    psb[nx, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 0.82)
                elif x <= 14:
                    nx = min(w - 1, x + 1)
                    psb[nx, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 1.11)
                else:
                    psb[x, y] = sp

        # Gentle opposite near-arm forward swing across waist:
        # Since Idle A's arm is already forward of Stride A's back-swung arm, gently advancing
        # the lower forearm by +1..2px keeps the torso/sleeve 100% crisp with zero ghosting!
        arm_y = cfg["arm_y"]
        arm_bot = min(hip_y, cfg["arm_bot"])
        span = max(1.0, float(arm_bot - arm_y))
        for y in range(arm_y + 2, arm_bot + 1):
            t = (y - arm_y) / span
            dx_arm = 1 if t < 0.65 else 2
            for x in range(17, 10, -1):
                q = p_idle[x, y]
                if q[3] > 128 and x + dx_arm < w:
                    psb[x + dx_arm, y] = q if is_dark_outline(q) else scale_rgb(q, 1.03)

    elif kind in ("dress", "cloak_boots", "sage"):
        # Subtle opposite robe/skirt/cloak hem sway + alternating near-arm forward emphasis
        for y in range(hip_y + 2, min(h, ground_bot)):
            for x in range(w):
                sp = p_sa[x, y]
                if sp[3] <= 128:
                    continue
                if kind == "sage" and x >= 21:
                    psb[x, y] = sp
                    continue
                if x >= 18:
                    psb[x, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 0.88)
                elif x <= 13:
                    psb[x, y] = sp if is_dark_outline(sp) else scale_rgb(sp, 1.07)

        # Slightly tuck forward hem by 1px and extend back hem by 1px to differentiate Stride B from Stride A
        tmp = sb.copy().load()
        for y in range(max(hip_y + 3, 38), min(h, ground_bot - 1)):
            for x in range(w - 2, 18, -1):
                if kind == "sage" and x >= 21:
                    continue
                if tmp[x, y][3] > 128 and tmp[x + 1, y][3] <= 128:
                    psb[x, y] = (0, 0, 0, 0)
            for x in range(2, 12):
                if tmp[x, y][3] > 128 and tmp[x - 1, y][3] <= 128:
                    psb[x - 1, y] = tmp[x, y]

    # Re-lock entire head/face/hair/braid from Idle A (0% boiling!)
    for y in range(0, head_y):
        for x in range(w):
            psb[x, y] = p_idle[x, y]

    if braid_back_x is not None:
        for y in range(head_y, min(h, 34)):
            for x in range(0, braid_back_x + 1):
                if p_idle[x, y][3] > 128:
                    psb[x, y] = p_idle[x, y]
    elif cfg.get("braid_hue") == "orange":
        for y in range(head_y, min(h, 35)):
            for x in range(0, 12):
                if is_orange_hair(p_idle[x, y]):
                    psb[x, y] = p_idle[x, y]

    # Seam cleanup across head_y
    for x in range(w):
        if head_y < h - 1 and psb[x, head_y][3] <= 128 and psb[x, head_y - 1][3] > 128 and psb[x, head_y + 1][3] > 128:
            psb[x, head_y] = psb[x, head_y + 1]

    return clean_floating_pixels(sb)


def build_cat_4col(src_im):
    """Build unified 4-col (128x192) sheet for #23 White Cat: [Idle A, Idle B, Stride A, Stride B]."""
    W, H = src_im.size
    cols = W // 32
    fw, fh = 32, 48

    def getf(r, c):
        return src_im.crop((c * fw, r * fh, (c + 1) * fw, (r + 1) * fh))

    out = Image.new("RGBA", (4 * fw, 4 * fh), (0, 0, 0, 0))

    if cols == 4:
        for r in (0, 2):
            idle_a = getf(r, 0)
            idle_b = synthesize_cat_idle_breath(idle_a, r)
            stride_a = getf(r, 2)
            stride_b = getf(r, 3)
            for c, f in enumerate((idle_a, idle_b, stride_a, stride_b)):
                out.paste(f, (c * fw, r * fh))
        r1_idle_a = getf(1, 0)
        r1_idle_b = synthesize_cat_idle_breath(r1_idle_a, 1)
        r1_sa = getf(1, 2)
        r1_sb = getf(1, 3)
    else:
        # From 2-col: merge planted halves for Front/Back Idle A
        for r in (0, 2):
            sa = getf(r, 0)
            sb = getf(r, 1)
            # In build_cat_sheet: c0 lifted right half (x>=16), c1 lifted left half (x<16)
            idle_a = Image.new("RGBA", (fw, fh), (0, 0, 0, 0))
            p0, p1, pi = sa.load(), sb.load(), idle_a.load()
            for y in range(fh):
                for x in range(fw):
                    if y < 38:
                        pi[x, y] = p0[x, y]
                    else:
                        pi[x, y] = p0[x, y] if x < 16 else p1[x, y]
            idle_a = clean_floating_pixels(idle_a)
            idle_b = synthesize_cat_idle_breath(idle_a, r)
            for c, f in enumerate((idle_a, idle_b, sa, sb)):
                out.paste(f, (c * fw, r * fh))

        r1_idle_a = getf(1, 0)
        r1_idle_b = synthesize_cat_idle_breath(r1_idle_a, 1)
        r1_sa = getf(1, 1)
        # Opposite paw stride B: swap front/rear paw lift contrast subtly while keeping head/collar locked
        r1_sb = r1_sa.copy()
        psb = r1_sb.load()
        pia = r1_idle_a.load()
        for y in range(38, fh):
            for x in range(fw):
                if psb[x, y][3] > 128 and not is_dark_outline(psb[x, y]):
                    if x >= 16:
                        psb[x, y] = scale_rgb(psb[x, y], 0.90)
                    else:
                        psb[x, y] = scale_rgb(psb[x, y], 1.08)
        # Gently lift rear paws 1px on Stride B for alternating 4-paw gait
        tmp = r1_sb.copy().load()
        for x in range(6, 15):
            ys = [y for y in range(38, 46) if tmp[x, y][3] > 128]
            if ys and max(ys) >= 44:
                for y in range(39, max(ys) + 1):
                    psb[x, y - 1] = tmp[x, y]
                psb[x, max(ys)] = (0, 0, 0, 0)
        # Re-lock head/collar
        for y in range(18, 38):
            for x in range(16, fw):
                psb[x, y] = pia[x, y]
        r1_sb = clean_floating_pixels(r1_sb)

    for c, f in enumerate((r1_idle_a, r1_idle_b, r1_sa, r1_sb)):
        out.paste(f, (c * fw, 1 * fh))
        out.paste(f.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (c * fw, 3 * fh))

    return out


def reconstruct_character(sid, src_path, out_path):
    cfg = CHAR_CFG[sid]
    im = Image.open(src_path).convert("RGBA")
    W, H = im.size
    cols = W // 32
    fw, fh = 32, 48

    if cfg["kind"] == "cat":
        out = build_cat_4col(im)
        os.makedirs(os.path.dirname(out_path), exist_ok=True)
        out.save(out_path)
        return out

    def getf(r, c):
        return im.crop((c * fw, r * fh, (c + 1) * fw, (r + 1) * fh))

    out = Image.new("RGBA", (4 * fw, 4 * fh), (0, 0, 0, 0))

    if cols == 4:
        # Idempotent rebuild from existing 4-col sheet
        for r in (0, 2):
            idle_a = getf(r, 0)
            idle_b = synthesize_idle_breath(idle_a, cfg, r, sid)
            stride_a = getf(r, 2)
            stride_b = getf(r, 3)
            for c, f in enumerate((idle_a, idle_b, stride_a, stride_b)):
                out.paste(f, (c * fw, r * fh))

        r1_idle_a = getf(1, 0)
        r1_idle_b = synthesize_idle_breath(r1_idle_a, cfg, 1, sid)
        r1_sa = getf(1, 2)
        r1_sb = getf(1, 3)

    elif cols == 3:
        # Hero3 (#1 Akai, #5 Ada): existing layout is [c0=Stride A, c1=Neutral Stand, c2=Stride B]
        for r in (0, 2):
            idle_a = getf(r, 1)
            idle_b = synthesize_idle_breath(idle_a, cfg, r, sid)
            stride_a = getf(r, 0)
            stride_b = getf(r, 2)
            for c, f in enumerate((idle_a, idle_b, stride_a, stride_b)):
                out.paste(f, (c * fw, r * fh))

        r1_idle_a = getf(1, 1)
        r1_idle_b = synthesize_idle_breath(r1_idle_a, cfg, 1, sid)
        r1_sa = getf(1, 0)
        r1_sb = getf(1, 2)

    else:
        # 2-col humanoids (#2-#4, #11-#17, #19-#22):
        # Front/Back: recover grounded Neutral Stand (Idle A) from planted halves + neutral arms
        for r in (0, 2):
            sa = getf(r, 0)
            sb = getf(r, 1)
            idle_a = recover_front_back_idle_from_2col(sa, sb, cfg, r, arm_swing=2)
            idle_b = synthesize_idle_breath(idle_a, cfg, r, sid)
            for c, f in enumerate((idle_a, idle_b, sa, sb)):
                out.paste(f, (c * fw, r * fh))

        # Side Right (Row 1): c0 is already clean grounded Idle A, c1 is Stride A
        r1_idle_a = getf(1, 0)
        r1_idle_b = synthesize_idle_breath(r1_idle_a, cfg, 1, sid)
        r1_sa = getf(1, 1)
        r1_sb = build_side_stride_b_2col(r1_idle_a, r1_sa, cfg, sid)

    # Paste Row 1 (Right) and exact horizontal mirror on Row 3 (Left)
    for c, f in enumerate((r1_idle_a, r1_idle_b, r1_sa, r1_sb)):
        out.paste(f, (c * fw, 1 * fh))
        out.paste(f.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (c * fw, 3 * fh))

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    out.save(out_path)
    return out


def main():
    parser = argparse.ArgumentParser(description="Reconstruct 17 HD walk sheets into unified 4-col (IdleA, IdleB, StrideA, StrideB) format.")
    parser.add_argument("out_dir", nargs="?", default=DEFAULT_OUT_DIR, help="Output directory for 128x192 walk sheets")
    parser.add_argument("--src", default=DEFAULT_SRC_DIR, help="Source directory containing HD sprite sheets")
    parser.add_argument("--apply", action="store_true", help="Write directly to unity/Assets/Resources/HD/sprite and art-hd/full")
    args = parser.parse_args()

    out_dir = DEFAULT_SRC_DIR if args.apply else args.out_dir
    ids = sorted(CHAR_CFG.keys())
    for sid in ids:
        src = os.path.join(args.src, f"{sid}.png")
        dst = os.path.join(out_dir, f"{sid}.png")
        out = reconstruct_character(sid, src, dst)
        if args.apply:
            sub = "heroes" if sid <= 5 else "npcs"
            art_dst = os.path.join(REPO_ROOT, "art-hd", "full", sub, f"walk_{sid}", "hd.png")
            if os.path.exists(os.path.dirname(art_dst)):
                out.save(art_dst)
    print(f"[lock_hd_walks] reconstructed {len(ids)} 4-col (128x192) walk+idle sheets -> {out_dir}")


if __name__ == "__main__":
    main()
