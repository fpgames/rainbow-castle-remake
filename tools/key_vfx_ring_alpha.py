"""Re-key Boss ring textures: keep only the glowing line-art + a thin halo, make the baked haze fill transparent.

Usage: python tools/key_vfx_ring_alpha.py [--apply]
Also prints each ring's in-disc coverage (fraction of pixels with Alpha>30%%); the VFX standard requires <= 0.35.
Without --apply only writes previews to builds/tmp_demo/ring_key_preview.jpg.
Originals are backed up once to builds/tmp_demo/tex_backup_v5/.
"""
import os
import shutil
import sys
from PIL import Image, ImageChops, ImageFilter, ImageMath, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TEX_DIR = os.path.join(ROOT, "unity", "Assets", "Resources", "VFX", "BossWitch3D")
BACKUP = os.path.join(ROOT, "builds", "tmp_demo", "tex_backup_v5")
PREVIEW = os.path.join(ROOT, "builds", "tmp_demo", "ring_key_preview.jpg")

# name -> (blur radius for haze estimate, detail lo, detail hi, white lo, white hi, glow radius, glow strength)
RINGS = {
    "ring_witch_intro":     (9, 22, 80, 120, 215, 2.2, 0.55),
    "ring_witch_palm_halo": (9, 22, 80, 120, 215, 2.2, 0.55),
    "ring_storm_tempest":   (9, 20, 75, 110, 205, 2.4, 0.60),
    "ring_dawn_shatter":    (9, 22, 80, 125, 220, 2.2, 0.55),
}


def to_f(im):
    return im.convert("F")


def key_ring(src, params):
    blur_r, dlo, dhi, wlo, whi, glow_r, glow_k = params
    rgba = src.convert("RGBA")
    r, g, b, a = [to_f(c) for c in rgba.split()]
    pr = ImageMath.lambda_eval(lambda e: e["r"] * e["a"] / 255.0, r=r, a=a)
    pg = ImageMath.lambda_eval(lambda e: e["g"] * e["a"] / 255.0, g=g, a=a)
    pb = ImageMath.lambda_eval(lambda e: e["b"] * e["a"] / 255.0, b=b, a=a)
    lmax = ImageMath.lambda_eval(lambda e: e["max"](e["max"](e["x"], e["y"]), e["z"]), x=pr, y=pg, z=pb)
    lmin = ImageMath.lambda_eval(lambda e: e["min"](e["min"](e["x"], e["y"]), e["z"]), x=pr, y=pg, z=pb)

    haze = lmax.convert("L").filter(ImageFilter.GaussianBlur(blur_r)).convert("F")
    detail = ImageMath.lambda_eval(lambda e: e["max"](e["l"] - e["h"] * 0.88, 0.0), l=lmax, h=haze)

    def ramp(img, lo, hi):
        return ImageMath.lambda_eval(
            lambda e: e["min"](e["max"]((e["x"] - lo) / float(hi - lo), 0.0), 1.0) * 255.0, x=img)

    line_d = ramp(detail, dlo, dhi)
    line_w = ramp(lmin, wlo, whi)
    line = ImageMath.lambda_eval(lambda e: e["max"](e["x"], e["y"]), x=line_d, y=line_w)
    line_l = line.convert("L")
    glow = line_l.filter(ImageFilter.GaussianBlur(glow_r)).convert("F")
    alpha = ImageMath.lambda_eval(
        lambda e: e["min"](e["max"](e["x"], e["y"] * glow_k), e["o"]), x=line, y=glow, o=a)
    alpha_l = alpha.convert("L")

    # Colour: original hue, lifted so thin lines stay luminous after the haze is removed.
    lift = lambda c: c.point(lambda v: min(255, int(v * 1.08 + 6)))
    out = Image.merge("RGBA", (lift(rgba.getchannel("R")), lift(rgba.getchannel("G")),
                               lift(rgba.getchannel("B")), alpha_l))
    return out


def coverage(im):
    a = im.getchannel("A")
    w, h = a.size
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).ellipse([w * 0.05, h * 0.05, w * 0.95, h * 0.95], fill=255)
    hist = a.histogram(mask)
    tot = float(sum(hist))
    return sum(hist[77:]) / tot, sum(hist[178:]) / tot


def preview_cell(img, bg=(18, 38, 32)):
    cell = Image.new("RGBA", (360, 360 + 140), bg + (255,))
    top = img.copy()
    top.thumbnail((340, 340))
    cell.alpha_composite(top, ((360 - top.width) // 2, 10))
    # simulate the shallow battle camera looking at a floor decal (vertical squash)
    floor = img.resize((340, 118), Image.Resampling.BILINEAR)
    cell.alpha_composite(floor, (10, 370))
    return cell.convert("RGB")


def main():
    apply = "--apply" in sys.argv
    os.makedirs(BACKUP, exist_ok=True)
    cells = []
    for name, params in RINGS.items():
        path = os.path.join(TEX_DIR, name + ".png")
        bak = os.path.join(BACKUP, name + ".png")
        if not os.path.exists(bak):
            shutil.copy2(path, bak)
        src = Image.open(bak).convert("RGBA")
        out = key_ring(src, params)
        c0 = coverage(src)
        c1 = coverage(out)
        print(f"{name}: A>30% {c0[0]:.2f}->{c1[0]:.2f}   A>70% {c0[1]:.2f}->{c1[1]:.2f}")
        cells.append((name, preview_cell(src), preview_cell(out)))
        if apply:
            out.save(path, optimize=True)
            print("  wrote", path)

    sheet = Image.new("RGB", (360 * len(cells), 500 * 2 + 40), (8, 8, 12))
    d = ImageDraw.Draw(sheet)
    for i, (name, before, after) in enumerate(cells):
        sheet.paste(before, (i * 360, 20))
        sheet.paste(after, (i * 360, 540))
        d.text((i * 360 + 6, 4), name + "  BEFORE", fill=(255, 255, 255))
        d.text((i * 360 + 6, 524), name + "  AFTER", fill=(255, 255, 255))
    sheet.save(PREVIEW, quality=90)
    print("preview ->", PREVIEW)


if __name__ == "__main__":
    main()
