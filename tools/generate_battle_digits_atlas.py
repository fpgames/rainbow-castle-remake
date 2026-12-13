#!/usr/bin/env python3
"""
Generate bespoke Final Fantasy / HD-2D style chiseled Roman serif battle numeral atlas
& crisp Crit light-glint for 《彩虹城堡1·七彩宝石篇》 using open-source Cinzel (SIL OFL 1.1, wght=750),
matching Square Enix's classic Final Fantasy Jupiter/Trajan display numeral lineage.

Design hallmarks (classic Square Enix FF / HD-2D JRPG):
  - Tall, slightly condensed (0.88x horizontal), razor-crisp UPRIGHT chiseled serif numerals
  - Zero muddy neon halo fog: luminous metallic jewel gradient + subtle top specular sheen + sharp dark outline + crisp drop shadow
  - 13 cols x 5 rows (80x96/cell = 1040x480):
      Cols: 0 1 2 3 4 5 6 7 8 9 + - !
      Row 0: Normal Hit   (pure snow-white -> subtle cool silver-ice bottom, crisp dark outline)
      Row 1: Crit Hit     (bright cream-white -> sunlit gold -> warm amber bottom, crisp dark-bronze outline + tight gold rim)
      Row 2: Ally Damaged (crisp pearl-rose -> vivid coral-crimson, crisp deep-burgundy outline)
      Row 3: HP Heal      (classic FF luminous mint-white -> vibrant emerald-green, crisp dark-forest outline)
      Row 4: MP Restore   (pure ice-white -> vibrant crystal-azure, crisp dark-navy outline)
"""
import os, math
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT_PATH = os.path.join(ROOT, "unity", "Assets", "Resources", "Fonts", "Cinzel.ttf")
FONT_WEIGHT = 750
OUT_DIR = os.path.join(ROOT, "unity", "Assets", "Resources", "HD", "ui")
os.makedirs(OUT_DIR, exist_ok=True)

CHARS = "0123456789+-!"
CELL_W, CELL_H = 80, 96

# (name, top_rgb, mid_rgb, bot_rgb, edge_rgb, shadow_rgb, tight_glow_rgb, tight_glow_strength)
STYLES = [
    ("normal", (255, 255, 255), (244, 248, 255), (186, 200, 224), (12, 14, 24), (6, 8, 16),  None,            0.0),
    ("crit",   (255, 254, 228), (255, 218, 72),  (232, 118, 20),  (38, 12, 4),  (16, 6, 3),  (255, 184, 48),  0.40),
    ("ally",   (255, 236, 234), (255, 110, 98),  (204, 30, 40),   (38, 7, 10),  (16, 4, 6),  None,            0.0),
    ("heal",   (238, 255, 244), (104, 246, 158), (22, 174, 96),   (8, 32, 18),  (4, 16, 10), None,            0.0),
    ("mp",     (238, 252, 255), (96, 218, 255),  (28, 138, 232),  (8, 22, 46),  (4, 12, 24), None,            0.0),
]

def lerp_rgb(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))

def load_cinzel(size_px):
    font = ImageFont.truetype(FONT_PATH, size_px)
    try:
        axes = [a["name"].decode() for a in font.get_variation_axes()]
        if "Weight" in axes:
            font.set_variation_by_axes([FONT_WEIGHT])
    except Exception:
        pass
    return font

def build_tall_upright_mask(ch, font):
    """Render tall, slightly condensed (0.88x) crisp UPRIGHT Cinzel Bold chiseled glyph inside 80x96 cell."""
    W, H = CELL_W * 2, CELL_H * 2
    m = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(m)
    ref_bb = d.textbbox((0, 0), "0", font=font)
    ref_h = ref_bb[3] - ref_bb[1]
    bb = d.textbbox((0, 0), ch, font=font)
    cw, ch_h = bb[2] - bb[0], bb[3] - bb[1]

    tx = (W - cw) // 2 - bb[0]
    if ch in ("+", "-"):
        ty = (H - ch_h) // 2 - bb[1] + 2
    elif ch == "!":
        base_y = (H + ref_h) // 2 - 4
        ty = base_y - bb[3]
    else:
        # Preserve Cinzel's authentic Roman baseline while giving 3/5/9 gentle bottom headroom
        base_y = (H + ref_h) // 2 - 4
        ty = base_y - ref_bb[3]

    # Render crisp native Cinzel Bold (wght=750) without faux-smear
    d.text((tx, ty), ch, font=font, fill=255)

    # Condense horizontally to 0.88x around center for classic tall FF / HD-2D numeral elegance
    condense = 0.88
    cx = W * 0.5
    inv = 1.0 / condense
    m = m.transform(
        (W, H),
        Image.AFFINE,
        (inv, 0.0, cx * (1.0 - inv), 0.0, 1.0, 0.0),
        resample=Image.BICUBIC,
    )
    return m.resize((CELL_W, CELL_H), Image.LANCZOS)

def render_styled_cell(mask, style_spec):
    _, top_rgb, mid_rgb, bot_rgb, edge_rgb, sh_rgb, glow_rgb, glow_s = style_spec
    cell = Image.new("RGBA", (CELL_W, CELL_H), (0, 0, 0, 0))

    # 1. Optional ultra-tight golden aura ONLY on Crit (never hazy fog!)
    if glow_rgb is not None and glow_s > 0.0:
        glow_m = mask.filter(ImageFilter.GaussianBlur(radius=5.2))
        glow_layer = Image.new("RGBA", (CELL_W, CELL_H), (0, 0, 0, 0))
        gp = glow_layer.load()
        gmp = glow_m.load()
        for y in range(CELL_H):
            for x in range(CELL_W):
                v = gmp[x, y]
                if v > 2:
                    gp[x, y] = (glow_rgb[0], glow_rgb[1], glow_rgb[2], min(255, int(round(v * glow_s))))
        cell.alpha_composite(glow_layer)

    # 2. Classic JRPG crisp hard bottom-right drop shadow (+2px X, +3.5px Y)
    sh_m = mask.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(radius=0.55))
    sh_layer = Image.new("RGBA", (CELL_W, CELL_H), (0, 0, 0, 0))
    sp = sh_layer.load()
    smp = sh_m.load()
    for y in range(CELL_H):
        for x in range(CELL_W):
            sy, sx = y - 4, x - 2
            if 0 <= sx < CELL_W and 0 <= sy < CELL_H:
                v = smp[sx, sy]
                if v > 10:
                    sp[x, y] = (sh_rgb[0], sh_rgb[1], sh_rgb[2], min(225, int(v * 0.88)))
    cell.alpha_composite(sh_layer)

    # 3. Razor-clean 2.2px dark outline (classic crisp readability on every backdrop!)
    edge_m = mask.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(radius=0.35))
    edge_layer = Image.new("RGBA", (CELL_W, CELL_H), (0, 0, 0, 0))
    ep = edge_layer.load()
    emp = edge_m.load()
    for y in range(CELL_H):
        for x in range(CELL_W):
            v = emp[x, y]
            if v > 12:
                ep[x, y] = (edge_rgb[0], edge_rgb[1], edge_rgb[2], min(255, int(v * 1.05)))
    cell.alpha_composite(edge_layer)

    # 4. Crisp jewel-clean 3-stop vertical gradient (pure bright top half, subtle refined bottom bevel)
    fill_layer = Image.new("RGBA", (CELL_W, CELL_H), (0, 0, 0, 0))
    fp = fill_layer.load()
    mp = mask.load()
    ys = [y for y in range(CELL_H) for x in range(CELL_W) if mp[x, y] > 64]
    y_lo, y_hi = (min(ys), max(ys)) if ys else (12, CELL_H - 12)
    span = max(1, y_hi - y_lo)
    for y in range(CELL_H):
        t = max(0.0, min(1.0, (y - y_lo) / float(span)))
        if t < 0.48:
            c = lerp_rgb(top_rgb, mid_rgb, t / 0.48)
        else:
            c = lerp_rgb(mid_rgb, bot_rgb, (t - 0.48) / 0.52)
        # Subtle carved-jewel top specular sheen matching FF/HD-2D emblem finish
        hi = max(0.0, 1.0 - abs(t - 0.16) / 0.14) ** 2 * 48.0
        cr = min(255, int(round(c[0] + hi)))
        cg = min(255, int(round(c[1] + hi)))
        cb = min(255, int(round(c[2] + hi)))
        for x in range(CELL_W):
            a = mp[x, y]
            if a > 0:
                fp[x, y] = (cr, cg, cb, a)
    cell.alpha_composite(fill_layer)
    return cell

def generate_atlas():
    font = load_cinzel(146)  # Crisp tall Cinzel Bold numerals inside 80x96 cell
    atlas = Image.new("RGBA", (CELL_W * len(CHARS), CELL_H * len(STYLES)), (0, 0, 0, 0))
    masks = [build_tall_upright_mask(ch, font) for ch in CHARS]

    advs = []
    margins = []
    for ch, m in zip(CHARS, masks):
        bb = m.getbbox()
        advs.append((ch, (bb[2] - bb[0]) if bb else 34))
        if bb:
            margins.append((ch, bb[0], bb[1], CELL_W - bb[2], CELL_H - bb[3]))
    print("Cinzel Bold FF/HD-2D glyph tight widths (in 80px cell):", advs)
    print("Min cell margins (L, T, R, B):",
          min(x[1] for x in margins), min(x[2] for x in margins),
          min(x[3] for x in margins), min(x[4] for x in margins))
    print("C# DigitTightAdvance:", ", ".join(f"{w}f" for _, w in advs))

    for row_idx, style_spec in enumerate(STYLES):
        for col_idx, m in enumerate(masks):
            cell = render_styled_cell(m, style_spec)
            atlas.alpha_composite(cell, (col_idx * CELL_W, row_idx * CELL_H))

    out_path = os.path.join(OUT_DIR, "battle_damage_digits.png")
    atlas.save(out_path)
    print(f"Saved {out_path} ({atlas.size[0]}x{atlas.size[1]})")
    return atlas

def generate_recovery_units():
    """HP, MP and revival HP use the same optical weight and bevel as the numbers."""
    font = load_cinzel(146)
    atlas = Image.new("RGBA", (160, CELL_H * 3))
    for row, (text, style) in enumerate((("HP", 3), ("MP", 4), ("HP", 1))):
        x = 3
        for letter in text:
            mask = build_tall_upright_mask(letter, font)
            left, _, right, _ = mask.getbbox()
            atlas.alpha_composite(render_styled_cell(mask, STYLES[style][:6] + (None, 0.0)), (x - left, row * CELL_H))
            x += right - left + 4
        assert x + 3 < atlas.width
    atlas.save(os.path.join(OUT_DIR, "battle_recovery_units.png"))


def generate_flare():
    W, H = 256, 64
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = im.load()
    cx, cy = (W - 1) * 0.5, (H - 1) * 0.5
    for y in range(H):
        dy = abs(y - cy) / (H * 0.5)
        for x in range(W):
            dx = abs(x - cx) / (W * 0.5)
            h_band = max(0.0, 1.0 - dx) ** 1.85 * math.exp(-(dy * 5.6) ** 2)
            razor = max(0.0, 1.0 - dx * 1.05) ** 2.4 * math.exp(-(dy * 16.0) ** 2)
            v_glint = math.exp(-(dx * 18.0) ** 2) * max(0.0, 1.0 - dy * 1.05) ** 2.2
            val = min(1.0, h_band * 0.65 + razor * 0.95 + v_glint * 0.90)
            if val > 0.004:
                px[x, y] = (255, 255, 255, int(round(val * 255)))
    out_path = os.path.join(OUT_DIR, "battle_damage_flare.png")
    im.save(out_path)
    print(f"Saved {out_path} ({W}x{H})")

if __name__ == "__main__":
    atlas = generate_atlas()
    generate_recovery_units()
    generate_flare()
    prev_dir = os.path.join(ROOT, "project-hub", "screenshots", "batch2_ko", "dmg_atlas_dev")
    os.makedirs(prev_dir, exist_ok=True)
    bg = Image.new("RGBA", (atlas.width + 20, atlas.height + 20), (24, 28, 38, 255))
    d = ImageDraw.Draw(bg)
    d.rectangle([(0, bg.height // 2), (bg.width, bg.height)], fill=(96, 128, 78, 255))
    bg.alpha_composite(atlas, (10, 10))
    bg.convert("RGB").save(os.path.join(prev_dir, "atlas_ff_hd2d_preview.png"))
