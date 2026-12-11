"""
Generates razor-sharp 2x-supersampled 1024x1024 engraved HD-2D magic floor decals
and 256x256 faceted crystal/star particle textures (Uncompressed RGBA32 Bilinear).
Replaces blurry 256px/64px legacy textures so Ultimates & spells stay razor-crisp at 1080p!
"""
import math, os, re
from PIL import Image, ImageDraw, ImageFilter

FLOOR_DIR = "unity/Assets/Resources/VFX/FloorDecals"
PART_DIR = "unity/Assets/Resources/VFX/Particles"

def patch_meta(png_path, max_size=1024):
    mp = png_path + ".meta"
    if not os.path.exists(mp):
        return
    txt = open(mp, encoding="utf-8").read()
    txt = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {max_size}", txt)
    txt = re.sub(r"textureCompression:\s*\d+", "textureCompression: 0", txt)
    txt = re.sub(r"filterMode:\s*\d+", "filterMode: 1", txt)
    txt = re.sub(r"enableMipMap:\s*\d+", "enableMipMap: 0", txt)
    open(mp, "w", encoding="utf-8").write(txt)

def polar(cx, cy, r, ang):
    return (cx + math.cos(ang) * r, cy + math.sin(ang) * r)

def draw_ring(draw, cx, cy, r, width, color):
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], outline=color, width=width)

def draw_polygon_ring(draw, cx, cy, r, sides, phase, width, color):
    pts = [polar(cx, cy, r, phase + i * 2.0 * math.pi / sides) for i in range(sides)]
    for i in range(sides):
        draw.line([pts[i], pts[(i + 1) % sides]], fill=color, width=width)

def draw_star_poly(draw, cx, cy, r_out, r_in, points, phase, width, color):
    pts = []
    for i in range(points * 2):
        r = r_out if i % 2 == 0 else r_in
        pts.append(polar(cx, cy, r, phase + i * math.pi / points))
    for i in range(len(pts)):
        draw.line([pts[i], pts[(i + 1) % len(pts)]], fill=color, width=width)

def finalize_with_soft_glow(sharp_hi, out_size, glow_radius=12, glow_alpha=0.52):
    # Add subtle crisp bloom halo around razor vector lines before 2x Lanczos downscale
    glow = sharp_hi.filter(ImageFilter.GaussianBlur(radius=glow_radius))
    r, g, b, a = glow.split()
    a = a.point(lambda v: int(v * glow_alpha))
    glow = Image.merge("RGBA", (r, g, b, a))
    comp = Image.alpha_composite(glow, sharp_hi)
    return comp.resize((out_size, out_size), Image.LANCZOS)

def build_celestial_rune():
    N = 2048
    cx = cy = N // 2
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    gold_hi = (255, 252, 232, 255)
    gold_mid = (255, 232, 185, 230)
    gold_soft = (255, 220, 165, 165)

    # Outer engraved double rings + 72 precision degree ticks + 12 celestial pearls
    draw_ring(d, cx, cy, 940, 10, gold_hi)
    draw_ring(d, cx, cy, 908, 4, gold_mid)
    draw_ring(d, cx, cy, 810, 8, gold_hi)
    draw_ring(d, cx, cy, 786, 3, gold_soft)
    draw_ring(d, cx, cy, 560, 6, gold_mid)
    draw_ring(d, cx, cy, 340, 5, gold_mid)
    draw_ring(d, cx, cy, 180, 4, gold_soft)

    # Fine astronomical dial ticks between r=810 and r=908
    for i in range(72):
        ang = i * 2.0 * math.pi / 72.0
        major = (i % 6 == 0)
        r0 = 812 if major else 836
        r1 = 906 if major else 884
        d.line([polar(cx, cy, r0, ang), polar(cx, cy, r1, ang)], fill=gold_hi if major else gold_soft, width=6 if major else 3)

    # 12 engraved diamond medallions & crescent arcs in outer band
    for i in range(12):
        ang = i * 2.0 * math.pi / 12.0 + math.pi / 12.0
        px, py = polar(cx, cy, 858, ang)
        draw_star_poly(d, px, py, 32, 12, 4, ang, 4, gold_hi)
        # Small rune bars beside each star
        for sgn in (-1, 1):
            a2 = ang + sgn * 0.11
            d.line([polar(cx, cy, 836, a2), polar(cx, cy, 880, a2)], fill=gold_mid, width=4)

    # Grand interlocking 8-pointed sacred star (two rotated squares + sharp 8-pt star)
    draw_polygon_ring(d, cx, cy, 782, 4, 0.0, 8, gold_hi)
    draw_polygon_ring(d, cx, cy, 782, 4, math.pi / 4.0, 8, gold_hi)
    draw_star_poly(d, cx, cy, 782, 345, 8, math.pi / 8.0, 6, gold_mid)
    draw_star_poly(d, cx, cy, 558, 220, 8, 0.0, 5, gold_hi)

    # Delicate radial crystal compass rays
    for i in range(16):
        ang = i * 2.0 * math.pi / 16.0
        d.line([polar(cx, cy, 184, ang), polar(cx, cy, 556, ang)], fill=gold_soft, width=3)

    # Center 8-pt miniature compass rose
    draw_star_poly(d, cx, cy, 176, 56, 8, 0.0, 5, gold_hi)

    out = finalize_with_soft_glow(img, 1024, glow_radius=14, glow_alpha=0.50)
    p = os.path.join(FLOOR_DIR, "floor_rune_celestial.png")
    out.save(p)
    patch_meta(p, 1024)
    print("Built 1024x1024", p)

def build_abyss_rune():
    N = 2048
    cx = cy = N // 2
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    vio_hi = (255, 226, 255, 255)
    vio_mid = (232, 165, 255, 230)
    vio_soft = (195, 118, 255, 165)

    draw_ring(d, cx, cy, 944, 11, vio_hi)
    draw_ring(d, cx, cy, 906, 4, vio_mid)
    draw_ring(d, cx, cy, 800, 9, vio_hi)
    draw_ring(d, cx, cy, 590, 6, vio_mid)
    draw_ring(d, cx, cy, 360, 6, vio_hi)

    # 60 sharp abyssal thorn ticks around outer edge
    for i in range(60):
        ang = i * 2.0 * math.pi / 60.0
        r0 = 804
        r1 = 904 if (i % 5 == 0) else 862
        d.line([polar(cx, cy, r0, ang), polar(cx, cy, r1, ang)], fill=vio_hi if (i % 5 == 0) else vio_soft, width=6 if (i % 5 == 0) else 3)

    # 6 cursed crescent-and-fang sigils in the outer band
    for i in range(6):
        ang = i * 2.0 * math.pi / 6.0 + math.pi / 6.0
        px, py = polar(cx, cy, 854, ang)
        draw_ring(d, px, py, 38, 5, vio_hi)
        draw_star_poly(d, px, py, 30, 10, 3, ang, 4, vio_mid)

    # Interlocking cursed hexagram (two opposing sharp triangles + jagged 12-pt eclipse star)
    draw_polygon_ring(d, cx, cy, 792, 3, -math.pi / 2.0, 9, vio_hi)
    draw_polygon_ring(d, cx, cy, 792, 3, math.pi / 2.0, 9, vio_hi)
    draw_polygon_ring(d, cx, cy, 748, 3, -math.pi / 2.0, 4, vio_soft)
    draw_polygon_ring(d, cx, cy, 748, 3, math.pi / 2.0, 4, vio_soft)
    draw_star_poly(d, cx, cy, 586, 360, 12, 0.0, 5, vio_mid)

    # Spiral void tendrils radiating inside inner seal
    for i in range(12):
        ang = i * 2.0 * math.pi / 12.0
        pts = [polar(cx, cy, 120 + k * 42, ang + k * 0.085) for k in range(7)]
        for k in range(len(pts) - 1):
            d.line([pts[k], pts[k + 1]], fill=vio_soft, width=4)

    draw_star_poly(d, cx, cy, 240, 88, 6, 0.0, 6, vio_hi)

    out = finalize_with_soft_glow(img, 1024, glow_radius=14, glow_alpha=0.52)
    p = os.path.join(FLOOR_DIR, "floor_rune_abyss.png")
    out.save(p)
    patch_meta(p, 1024)
    print("Built 1024x1024", p)

def build_arcane_rune():
    N = 2048
    cx = cy = N // 2
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c_hi = (242, 252, 255, 255)
    c_mid = (190, 236, 255, 225)
    c_soft = (145, 215, 255, 160)

    draw_ring(d, cx, cy, 938, 10, c_hi)
    draw_ring(d, cx, cy, 902, 4, c_mid)
    draw_ring(d, cx, cy, 790, 8, c_hi)
    draw_ring(d, cx, cy, 520, 6, c_mid)
    draw_ring(d, cx, cy, 260, 5, c_mid)

    for i in range(48):
        ang = i * 2.0 * math.pi / 48.0
        maj = (i % 6 == 0)
        d.line([polar(cx, cy, 796, ang), polar(cx, cy, 898 if maj else 858, ang)], fill=c_hi if maj else c_soft, width=6 if maj else 3)

    draw_polygon_ring(d, cx, cy, 786, 8, 0.0, 7, c_hi)
    draw_polygon_ring(d, cx, cy, 786, 8, math.pi / 8.0, 5, c_mid)
    draw_star_poly(d, cx, cy, 518, 256, 8, 0.0, 6, c_hi)
    for i in range(8):
        ang = i * 2.0 * math.pi / 8.0
        px, py = polar(cx, cy, 845, ang + math.pi / 8.0)
        draw_polygon_ring(d, px, py, 28, 4, ang, 4, c_hi)

    out = finalize_with_soft_glow(img, 1024, glow_radius=12, glow_alpha=0.48)
    p = os.path.join(FLOOR_DIR, "floor_rune_arcane.png")
    out.save(p)
    patch_meta(p, 1024)
    print("Built 1024x1024", p)

def build_hires_crystal_particle():
    N = 512
    cx = cy = N // 2
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Sharp elongated diamond crystal with internal bright/mid/shadow facets!
    top = (cx, 26)
    bot = (cx, N - 26)
    left = (128, cy - 18)
    right = (N - 128, cy - 18)
    mid_c = (cx - 10, cy - 36)
    d.polygon([top, right, mid_c], fill=(255, 255, 255, 255))
    d.polygon([top, mid_c, left], fill=(220, 232, 255, 245))
    d.polygon([left, mid_c, bot], fill=(145, 165, 215, 235))
    d.polygon([mid_c, right, bot], fill=(195, 212, 245, 245))
    d.line([top, right, bot, left, top], fill=(255, 255, 255, 255), width=6)
    d.line([top, mid_c, bot], fill=(255, 255, 255, 235), width=4)
    d.line([left, mid_c, right], fill=(255, 255, 255, 235), width=4)
    out = finalize_with_soft_glow(img, 256, glow_radius=10, glow_alpha=0.55)
    p = os.path.join(PART_DIR, "p_crystal.png")
    out.save(p)
    patch_meta(p, 256)
    print("Built 256x256", p)

def build_hires_star4_particle():
    N = 512
    cx = cy = N // 2
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Needle-crisp 4-pt diamond star + subtle diagonal sub-spikes
    pts_main = [(cx, 18), (cx + 32, cy - 32), (N - 18, cy), (cx + 32, cy + 32),
                (cx, N - 18), (cx - 32, cy + 32), (18, cy), (cx - 32, cy - 32)]
    d.polygon(pts_main, fill=(255, 255, 255, 255))
    pts_diag = [polar(cx, cy, 130 if i % 2 == 0 else 28, math.pi/4 + i * math.pi/4) for i in range(8)]
    d.polygon(pts_diag, fill=(245, 248, 255, 190))
    out = finalize_with_soft_glow(img, 256, glow_radius=14, glow_alpha=0.62)
    p = os.path.join(PART_DIR, "p_star4.png")
    out.save(p)
    patch_meta(p, 256)
    print("Built 256x256", p)

def build_hires_aurora_vortex():
    # Crisp 512x512 swirling spiral accretion/aurora filaments (zero blurry 256px smudge!)
    N = 512
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    px = img.load()
    half = (N - 1) * 0.5
    for y in range(N):
        dy = (y - half) / half
        for x in range(N):
            dx = (x - half) / half
            r = math.sqrt(dx * dx + dy * dy)
            if r >= 0.99 or r < 0.16:
                continue
            ang = math.atan2(dy, dx)
            # Crisp multi-arm logarithmic vortex filaments
            spiral1 = 0.5 + 0.5 * math.sin(ang * 5.0 + math.log(r + 0.05) * 14.0)
            spiral2 = 0.5 + 0.5 * math.sin(ang * 9.0 + r * 26.0)
            fil = (spiral1 ** 3.2) * 0.72 + (spiral2 ** 4.0) * 0.36
            ring_env = math.sin(max(0.0, min(1.0, (r - 0.16) / 0.80)) * math.pi) ** 1.15
            edge = max(0.0, min(1.0, (0.98 - r) / 0.08))
            a = int(max(0, min(255, fil * ring_env * edge * 255)))
            if a > 2:
                lum = int(max(0, min(255, (0.72 + 0.28 * (spiral1 ** 4)) * 255)))
                px[x, y] = (lum, lum, 255, a)
    p = os.path.join(PART_DIR, "tex_aurora_prism.png")
    img.save(p)
    patch_meta(p, 512)
    print("Built 512x512", p)

build_celestial_rune()
build_abyss_rune()
build_arcane_rune()
build_hires_crystal_particle()
build_hires_star4_particle()
build_hires_aurora_vortex()

def hsv_to_rgb255(h, s, v):
    h = h % 1.0
    i = int(h * 6.0)
    f = h * 6.0 - i
    p = v * (1.0 - s)
    q = v * (1.0 - f * s)
    t = v * (1.0 - (1.0 - f) * s)
    r, g, b = [(v,t,p),(q,v,p),(p,v,t),(p,q,v),(t,p,v),(v,p,q)][i % 6]
    return (int(r*255), int(g*255), int(b*255))

def build_ult_prism_mandala_1024():
    # 2x supersampled 2048 -> 1024 razor-crisp stained-glass 8-pt prism mandala (hollow center!)
    N = 2048
    cx = cy = N // 2
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Draw 8-pointed crystalline flower petals with vivid rainbow edge shift & double filigree lines
    segs = 256
    for layer_idx, (r_base, r_amp, phase, w_line, alpha_l, sat) in enumerate([
        (680, 220, 0.0, 10, 255, 0.72),          # Outer razor stained-glass 8-pt star
        (652, 212, 0.0, 4, 210, 0.85),           # Double hairline bevel inside outer star
        (485, 130, math.pi / 8.0, 7, 230, 0.80), # Inner counter-phase 8-pt prism ring
        (462, 122, math.pi / 8.0, 3, 180, 0.88), # Inner hairline bevel
    ]):
        pts = []
        for i in range(segs):
            ang = i * 2.0 * math.pi / segs
            petal = abs(math.cos((ang + phase) * 4.0)) ** 1.35
            r = r_base + r_amp * petal
            pts.append((ang, polar(cx, cy, r, ang)))
        for i in range(segs):
            ang, p0 = pts[i]
            _, p1 = pts[(i + 1) % segs]
            hue = (ang / (2.0 * math.pi)) % 1.0
            rgb = hsv_to_rgb255(hue, sat, 1.0)
            # Blend slightly toward bright crystal white on primary edge
            if layer_idx == 0:
                rgb = tuple(min(255, int(c * 0.72 + 255 * 0.28)) for c in rgb)
            d.line([p0, p1], fill=(*rgb, alpha_l), width=w_line)

    # Crisp radial prism facet ribs & miniature vertex diamonds at all 8 outer & 8 inner tips
    for i in range(8):
        ang = i * math.pi / 4.0
        hue = (ang / (2.0 * math.pi)) % 1.0
        rgb = hsv_to_rgb255(hue, 0.78, 1.0)
        p_in = polar(cx, cy, 465, ang)
        p_out = polar(cx, cy, 898, ang)
        d.line([p_in, p_out], fill=(*rgb, 215), width=5)
        # Diagonal facet braces linking tip to adjacent inner vertices
        p_adj1 = polar(cx, cy, 610, ang + math.pi / 8.0)
        p_adj2 = polar(cx, cy, 610, ang - math.pi / 8.0)
        d.line([p_out, p_adj1], fill=(*rgb, 165), width=3)
        d.line([p_out, p_adj2], fill=(*rgb, 165), width=3)
        # Vertex sparkling diamond star at each of the 8 tips!
        draw_star_poly(d, p_out[0], p_out[1], 44, 14, 4, ang, 4, (255, 255, 255, 250))

    # Crisp inscribed circular astronomical filigree ring connecting inner valley points
    for i in range(segs):
        ang = i * 2.0 * math.pi / segs
        ang2 = (i + 1) * 2.0 * math.pi / segs
        rgb = hsv_to_rgb255(ang / (2.0 * math.pi), 0.75, 1.0)
        d.line([polar(cx, cy, 680, ang), polar(cx, cy, 680, ang2)], fill=(*rgb, 175), width=4)

    out = finalize_with_soft_glow(img, 1024, glow_radius=12, glow_alpha=0.52)
    p = os.path.join(PART_DIR, "ult_prism_mandala_1024.png")
    out.save(p)
    patch_meta(p, 1024)
    print("Built 1024x1024", p)

def build_ult_crisp_ring_1024():
    # 2x supersampled 2048 -> 1024 razor-crisp double-edge shockwave ring (zero blurry stretch!)
    N = 2048
    cx = cy = N // 2
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Razor-crisp bright leading edge + secondary inner harmonic ring + radial energy ticks
    draw_ring(d, cx, cy, 886, 14, (255, 255, 255, 255))
    draw_ring(d, cx, cy, 858, 6, (230, 240, 255, 210))
    draw_ring(d, cx, cy, 818, 4, (210, 225, 255, 130))
    for i in range(96):
        ang = i * 2.0 * math.pi / 96.0
        amp = 28 + 38 * abs(math.sin(ang * 6.0))
        d.line([polar(cx, cy, 884 - amp, ang), polar(cx, cy, 884, ang)], fill=(235, 245, 255, 120), width=3)
    out = finalize_with_soft_glow(img, 1024, glow_radius=18, glow_alpha=0.62)
    p = os.path.join(PART_DIR, "ult_crisp_ring_1024.png")
    out.save(p)
    patch_meta(p, 1024)
    print("Built 1024x1024", p)

def build_ult_reaper_arc_512():
    # Razor-sharp Japanese HD-2D calligraphic crescent scythe slash arc (1024 -> 512)
    N = 1024
    cx = cy = N // 2
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Sweep crescent from -118 deg to +118 deg, thick razor belly at center tapering to needle tips
    steps = 160
    outer_pts = []
    inner_pts = []
    for i in range(steps + 1):
        u = i / float(steps)
        ang = (-118.0 + 236.0 * u) * math.pi / 180.0
        belly = math.sin(u * math.pi) ** 1.25
        r_out = 438.0
        r_in = 438.0 - 112.0 * belly
        outer_pts.append(polar(cx, cy, r_out, ang))
        inner_pts.append(polar(cx, cy, r_in, ang))
    # Outer dark-violet/crimson aura body
    poly = outer_pts + list(reversed(inner_pts))
    d.polygon(poly, fill=(215, 135, 255, 220))
    # Blazing razor-white inner blade edge
    edge_in = []
    for i in range(steps + 1):
        u = i / float(steps)
        ang = (-116.0 + 232.0 * u) * math.pi / 180.0
        belly = math.sin(u * math.pi) ** 1.35
        edge_in.append(polar(cx, cy, 436.0 - 30.0 * belly, ang))
    d.polygon(outer_pts + list(reversed(edge_in)), fill=(255, 245, 255, 255))
    out = finalize_with_soft_glow(img, 512, glow_radius=12, glow_alpha=0.58)
    p = os.path.join(PART_DIR, "ult_reaper_arc_512.png")
    out.save(p)
    patch_meta(p, 512)
    print("Built 512x512", p)

build_ult_prism_mandala_1024()
build_ult_crisp_ring_1024()
build_ult_reaper_arc_512()
