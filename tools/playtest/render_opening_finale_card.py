#!/usr/bin/env python3
"""
Renders the 4K (3840x2160) 60fps Multiplane 90s Cel-Shaded "Demon Lord Omen" Finale
for Rainbow Castle 1 HD-2D Remake using the authentic cel-shaded assets from the project:
  - Layer 0 (Deep BG):   art-hd/full/boss_portraits/dark_storm_castle_cel_bg.png
  - Layer 1 (Storm Sky): art-hd/full/boss_portraits/boss_23.png (Demon Lord Somon shadow + crimson eyes)
  - Layer 2 (Foreground): art-hd/full/portraits/portrait_5.png (Captain Ada, eclipse-lit cel grading)
  - Layer 3 (Atmosphere): Sparse floating blood-eclipse embers & dark lightning sparks
  - Layer 4 (Typography): Crisp JRPG Title Logo + 7-color Prism Divider + Suspense Line

Modes:
  --preview <out.png>   Render 4K keyframe (and 1080p JPG) at peak title visibility for visual QA.
  --video   <out.mp4>   Render the full 60fps slow 2.5D multiplane pull-out H.264 clip.
"""
import argparse
from concurrent.futures import ThreadPoolExecutor
import math
import os
import subprocess
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

W, H = 3840, 2160
FPS = 60

BG_PATH = "art-hd/full/boss_portraits/dark_storm_castle_cel_bg.png"
SOMON_PATH = "art-hd/full/boss_portraits/boss_23.png"
ADA_PATH = "art-hd/full/portraits/portrait_5.png"
FONT_SERIF = "unity/Assets/Resources/Fonts/SourceHanSerifSC-SemiBold.otf"


def premul_resize_rgba(im: Image.Image, size: tuple[int, int]) -> Image.Image:
    """Premultiplied-alpha LANCZOS resize to prevent edge halos on cel linework."""
    arr = np.asarray(im.convert("RGBA"), dtype=np.float32)
    a = arr[:, :, 3:4] / 255.0
    rgb_pre = arr[:, :, :3] * a
    r = Image.fromarray(rgb_pre[:, :, 0], "F").resize(size, Image.Resampling.LANCZOS)
    g = Image.fromarray(rgb_pre[:, :, 1], "F").resize(size, Image.Resampling.LANCZOS)
    b = Image.fromarray(rgb_pre[:, :, 2], "F").resize(size, Image.Resampling.LANCZOS)
    a_im = Image.fromarray(arr[:, :, 3], "F").resize(size, Image.Resampling.LANCZOS)
    a_out = np.clip(np.asarray(a_im, dtype=np.float32), 0.0, 255.0)
    safe = np.where(a_out > 1e-2, a_out / 255.0, 1.0)
    r_out = np.clip(np.asarray(r, dtype=np.float32) / safe, 0.0, 255.0)
    g_out = np.clip(np.asarray(g, dtype=np.float32) / safe, 0.0, 255.0)
    b_out = np.clip(np.asarray(b, dtype=np.float32) / safe, 0.0, 255.0)
    z = a_out < 4.0
    a_out[z] = r_out[z] = g_out[z] = b_out[z] = 0.0
    return Image.fromarray(np.rint(np.stack([r_out, g_out, b_out, a_out], axis=-1)).astype(np.uint8), "RGBA")


def build_bg_canvas(pad_scale: float = 1.085) -> Image.Image:
    """
    Build oversized 4K Blood-Eclipse Floating Castle cel background.
    Preserves full castle spires, blood eclipse, twin waterfalls, and misty mountains by keeping
    y=0..956 of the 1536x1024 painting and seamlessly extending the far-left storm cloud edge ~10%
    so the Demon Lord & Ada on the left have generous compositional breathing room.
    """
    src = Image.open(BG_PATH).convert("RGB")
    sw, sh = src.size  # 1536 x 1024
    crop_h = 956
    src_crop = src.crop((0, 0, sw, crop_h))
    target_w_169 = int(round(crop_h * 16.0 / 9.0))  # ~1700
    extra_left = max(0, target_w_169 - sw)  # ~164px

    canvas = Image.new("RGB", (target_w_169, crop_h), (16, 10, 28))
    canvas.paste(src_crop, (extra_left, 0))

    if extra_left > 0:
        # Mirror & smoothly crossfade the leftmost storm cloud strip to extend storm sky cleanly
        strip_w = extra_left + 72
        strip = src_crop.crop((0, 0, strip_w, crop_h)).transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        strip_arr = np.asarray(strip, dtype=np.float32)
        base_arr = np.asarray(canvas, dtype=np.float32)

        # Slightly deepen the extended far-left sky so Somon's silhouette pops cleanly
        x_grad = np.linspace(0.76, 1.0, strip_w, dtype=np.float32)[None, :, None]
        strip_arr = strip_arr * x_grad

        # Direct fill on 0..extra_left, 72px linear blend across the seam
        base_arr[:, :extra_left, :] = strip_arr[:, :extra_left, :]
        blend_w = 72
        t = np.linspace(1.0, 0.0, blend_w, dtype=np.float32)[None, :, None]
        base_arr[:, extra_left:extra_left + blend_w, :] = (
            strip_arr[:, extra_left:extra_left + blend_w, :] * t
            + base_arr[:, extra_left:extra_left + blend_w, :] * (1.0 - t)
        )
        canvas = Image.fromarray(np.clip(base_arr, 0, 255).astype(np.uint8), "RGB")

    tw = int(round(W * pad_scale))
    th = int(round(H * pad_scale))
    big = canvas.resize((tw, th), Image.Resampling.LANCZOS)

    # Subtle 90s anime cel film grain (very fine, keeps cel paint tactile without AI smoothness)
    rng = np.random.default_rng(1996)
    arr = np.asarray(big, dtype=np.float32)
    grain = rng.normal(0.0, 1.5, (th, tw, 1)).astype(np.float32)
    arr = np.clip(arr + grain, 0, 255).astype(np.uint8)
    return Image.fromarray(arr, "RGB")


def build_somon_shadow_layers(size_px: int = 1920) -> tuple[Image.Image, Image.Image]:
    """
    Transform Demon Lord Somon (boss_23.png) into the iconic 90s anime looming storm-shadow
    aesthetic matching rainbow_castle_bosses_poster.png:
      - Deep obsidian-indigo cel shadow silhouette retaining subtle cloak fold & horn contours
      - Electric neon-magenta / deep-violet cel rim highlight on outer silhouette & massive scythe blade
      - Separate additive crimson eye-glow & scythe-spark layer for subtle 60fps ominous pulsing
    Returns (somon_body_rgba, somon_glow_rgba) at (size_px, size_px).
    """
    src = Image.open(SOMON_PATH).convert("RGBA")
    sw, sh = src.size  # 1024 x 1024
    arr = np.asarray(src, dtype=np.float32)
    r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
    a_norm = a / 255.0

    # Luminance of original cel drawing preserves subtle fold/horn/serpent silhouette definition
    lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0
    # Quantize slightly for sharp 90s cel shadow stepping
    lum_cel = np.where(lum > 0.62, 0.85, np.where(lum > 0.30, 0.42, 0.10))

    # Deep obsidian-violet shadow body (matches boss poster's towering Somon shadow)
    sh_r = 16.0 + lum_cel * 36.0
    sh_g = 7.0 + lum_cel * 12.0
    sh_b = 34.0 + lum_cel * 64.0

    # Detect crisp outer & directional rim via eroded alpha
    a_u8 = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "L")
    eroded_outer = np.asarray(a_u8.filter(ImageFilter.MinFilter(size=11)), dtype=np.float32) / 255.0
    rim_all = np.clip(a_norm - eroded_outer, 0.0, 1.0)

    # Stronger directional rim on upper & right edges (facing the blood eclipse + lightning)
    shifted_down_left = np.roll(np.roll(a_norm, 9, axis=0), -7, axis=1)
    rim_dir = np.clip(a_norm - shifted_down_left, 0.0, 1.0)
    rim_mask = np.clip(rim_all * 0.62 + rim_dir * 0.92, 0.0, 1.0)

    # Preserve original glowing magenta energy arcs on his colossal crescent scythe (upper half)
    yy, xx = np.mgrid[0:sh, 0:sw]
    scythe_zone = (yy < 360) | ((xx < 260) & (yy < 680))
    mag_energy = (
        (a_norm > 0.25)
        & scythe_zone
        & (r > 135.0)
        & (b > 110.0)
        & (g < 105.0)
    ).astype(np.float32)
    # Also catch bright white-magenta blade speculars inside top scythe arc
    blade_spec = (
        (a_norm > 0.25)
        & (yy < 260)
        & (r > 210.0)
        & (b > 195.0)
        & ((r + b) * 0.5 - g > 20.0)
    ).astype(np.float32)
    scythe_glow = np.clip(mag_energy * 0.85 + blade_spec * 1.0, 0.0, 1.0)

    # Blend neon-violet/magenta cel rim & scythe energy onto the obsidian silhouette
    rim_mix = np.clip(rim_mask * 0.90 + scythe_glow * 0.80, 0.0, 1.0)
    out_r = sh_r * (1.0 - rim_mix) + (192.0 + 48.0 * blade_spec) * rim_mix
    out_g = sh_g * (1.0 - rim_mix) + (38.0 + 95.0 * blade_spec) * rim_mix
    out_b = sh_b * (1.0 - rim_mix) + (236.0 + 19.0 * blade_spec) * rim_mix

    # Smooth atmospheric storm-cloud fade on lower body so Somon emerges out of the storm behind Ada
    fade_y = np.clip((0.83 - (yy / float(sh))) / 0.29, 0.0, 1.0)
    fade_y = fade_y * fade_y * (3.0 - 2.0 * fade_y)
    # Softly keep scythe shaft fading cleanly on bottom-left too
    out_a = a * fade_y

    body_arr = np.stack([
        np.clip(out_r, 0, 255),
        np.clip(out_g, 0, 255),
        np.clip(out_b, 0, 255),
        np.clip(out_a, 0, 255),
    ], axis=-1).astype(np.uint8)
    body_im = Image.fromarray(body_arr, "RGBA")

    # Add soft purple outer storm aura behind the silhouette (just like rainbow_castle_bosses_poster.png)
    aura_mask = Image.fromarray(np.clip(out_a * (0.45 + 0.55 * rim_mix), 0, 255).astype(np.uint8), "L")
    aura_blur = aura_mask.filter(ImageFilter.GaussianBlur(radius=16))
    aura_layer = Image.new("RGBA", (sw, sh), (156, 28, 214, 0))
    aura_layer.putalpha(aura_blur.point(lambda p: int(min(255, p * 0.72))))
    body_with_aura = Image.alpha_composite(aura_layer, body_im)

    # --- Separate Additive Crimson Eyes + Subtle Serpent Eye Glint + Scythe Pulse Layer ---
    glow = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
    # 1. Exact crimson eyes of Somon inside face box (verified y=266..286, x=540..584)
    eye_mask = (
        (a_norm > 0.5)
        & (yy >= 265) & (yy <= 286)
        & (xx >= 538) & (xx <= 586)
        & (r > 150.0) & (g < 85.0) & (b < 85.0)
    )
    # Also faint eerie red glint on upper skull serpent eye (y=156..182, x=528..556)
    serp_eye = (
        (a_norm > 0.5)
        & (yy >= 156) & (yy <= 184)
        & (xx >= 526) & (xx <= 558)
        & (r > 165.0) & (g < 80.0) & (b < 80.0)
    )

    eye_core = np.zeros((sh, sw, 4), dtype=np.uint8)
    eye_core[eye_mask] = [255, 58, 62, 255]
    eye_core[serp_eye] = [235, 32, 58, 175]
    eye_core_im = Image.fromarray(eye_core, "RGBA")

    # Tight fiery crimson outer halo + crisp bright core (extra punchy for 1080p/mobile readability)
    eye_halo_wide = Image.new("RGBA", (sw, sh), (255, 18, 42, 0))
    em_u8 = Image.fromarray((eye_mask.astype(np.uint8) * 255 + serp_eye.astype(np.uint8) * 115).clip(0, 255), "L")
    eye_halo_wide.putalpha(em_u8.filter(ImageFilter.GaussianBlur(radius=16)).point(lambda p: int(min(255, p * 2.5))))

    eye_halo_mid = Image.new("RGBA", (sw, sh), (255, 72, 48, 0))
    eye_halo_mid.putalpha(em_u8.filter(ImageFilter.GaussianBlur(radius=6)).point(lambda p: int(min(255, p * 2.8))))

    # Crisp glowing horizontal crimson eye-flare glint (classic 90s anime Demon Lord gleam!)
    flare = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
    fd = ImageDraw.Draw(flare)
    ey_pts = np.where(eye_mask)
    if len(ey_pts[0]) > 0:
        cy_l, cx_l = 273, 554
        cy_r, cx_r = 281, 574
        for cx_e, cy_e, rad in [(cx_l, cy_l, 28), (cx_r, cy_r, 22)]:
            fd.line((cx_e - rad, cy_e, cx_e + rad, cy_e), fill=(255, 96, 86, 205), width=2)
            fd.ellipse((cx_e - 4, cy_e - 4, cx_e + 4, cy_e + 4), fill=(255, 232, 215, 250))
    flare = flare.filter(ImageFilter.GaussianBlur(radius=1.4))

    glow = Image.alpha_composite(glow, eye_halo_wide)
    glow = Image.alpha_composite(glow, eye_halo_mid)
    glow = Image.alpha_composite(glow, eye_core_im)
    glow = Image.alpha_composite(glow, flare)

    return (
        premul_resize_rgba(body_with_aura, (size_px, size_px)),
        premul_resize_rgba(glow, (size_px, size_px)),
    )


def build_ada_cel_portrait(size_px: int = 1520) -> Image.Image:
    """
    Prepare Captain Ada (portrait_5.png) for 90s blood-eclipse night-storm integration while
    strictly preserving his hand-drawn cel ink lineart and crisp flat shading planes:
      - Cool violet-twilight ambient shadow integration (no bright daytime 'pasted sticker' look)
      - Warm crimson-amber eclipse lighting on right-facing highlights
      - Razor-sharp cel-style blood-eclipse rim light along right silhouette + faint violet back-rim on left
      - Smooth bottom ground-mist fade anchoring his waist hem naturally into the dark valley
    """
    src = Image.open(ADA_PATH).convert("RGBA")
    sw, sh = src.size  # 1024 x 1024
    arr = np.asarray(src, dtype=np.float32)
    r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
    a_norm = a / 255.0
    lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0

    # Detect ink outlines (very dark pixels) so we NEVER wash out his crisp 90s black lineart!
    is_ink = np.clip((0.18 - lum) / 0.14, 0.0, 1.0)

    # Night-eclipse color grade:
    # - Deepen shadows & bright daytime steel armor subtly into twilight indigo-crimson storm ambience
    # - Warm right-facing highlights toward fiery blood-eclipse amber while preserving crisp 90s black ink lines
    hi = np.clip((lum - 0.54) / 0.40, 0.0, 1.0)
    sh_w = np.clip((0.62 - lum) / 0.48, 0.0, 1.0)
    # Cool neutral bright armor (low saturation high lum) gets gentle crimson-twilight bounce from eclipse
    sat = (np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)) / 255.0
    is_steel = np.clip((0.26 - sat) / 0.18, 0.0, 1.0) * np.clip((lum - 0.42) / 0.30, 0.0, 1.0)

    nr = r * (0.80 + 0.15 * hi) + sh_w * 9.0 * (1.0 - is_ink) + hi * 16.0 - is_steel * 10.0
    ng = g * (0.73 + 0.09 * hi) - sh_w * 5.0 * (1.0 - is_ink) + hi * 2.0 - is_steel * 22.0
    nb = b * (0.86 - 0.10 * hi) + sh_w * 22.0 * (1.0 - is_ink) - hi * 11.0 - is_steel * 6.0

    # Keep black cel ink lines crisp & dark
    nr = nr * (1.0 - is_ink * 0.60) + r * (is_ink * 0.60)
    ng = ng * (1.0 - is_ink * 0.60) + g * (is_ink * 0.60)
    nb = nb * (1.0 - is_ink * 0.60) + b * (is_ink * 0.60)

    # Crisp 90s cel right-facing eclipse rim highlight (from burning blood-eclipse on upper-right!)
    yy, xx = np.mgrid[0:sh, 0:sw]
    shifted_left_down = np.roll(np.roll(a_norm, 6, axis=0), -8, axis=1)
    rim_right = np.clip(a_norm - shifted_left_down, 0.0, 1.0)
    # Restrict eclipse rim to upper/right-facing surfaces (avoid bottom waist cut edge)
    rim_right *= np.clip((xx / float(sw) - 0.25) / 0.35, 0.0, 1.0) * np.clip((0.92 - yy / float(sh)) / 0.15, 0.0, 1.0)
    # Sharpen rim into clean anime cel stroke!
    rim_right_cel = np.clip((rim_right - 0.18) * 2.4, 0.0, 1.0)

    # Subtle cool violet storm-lightning rim on far-left back edge of hair & cape
    shifted_right_down = np.roll(np.roll(a_norm, 4, axis=0), 6, axis=1)
    rim_left = np.clip(a_norm - shifted_right_down, 0.0, 1.0)
    rim_left *= np.clip((0.55 - xx / float(sw)) / 0.35, 0.0, 1.0) * np.clip((0.90 - yy / float(sh)) / 0.18, 0.0, 1.0)
    rim_left_cel = np.clip((rim_left - 0.22) * 1.9, 0.0, 1.0) * 0.58

    nr = nr * (1.0 - rim_right_cel * 0.80) + 255.0 * (rim_right_cel * 0.80)
    ng = ng * (1.0 - rim_right_cel * 0.80) + 148.0 * (rim_right_cel * 0.80)
    nb = nb * (1.0 - rim_right_cel * 0.80) + 72.0 * (rim_right_cel * 0.80)

    nr = nr * (1.0 - rim_left_cel * 0.65) + 168.0 * (rim_left_cel * 0.65)
    ng = ng * (1.0 - rim_left_cel * 0.65) + 76.0 * (rim_left_cel * 0.65)
    nb = nb * (1.0 - rim_left_cel * 0.65) + 232.0 * (rim_left_cel * 0.65)

    # Gentle atmospheric dark-indigo veil across very bottom 13% so waist anchors cleanly into mist
    bot_veil = np.clip((yy / float(sh) - 0.84) / 0.16, 0.0, 1.0)
    bot_veil = bot_veil * bot_veil
    nr = nr * (1.0 - bot_veil * 0.72) + 14.0 * (bot_veil * 0.72)
    ng = ng * (1.0 - bot_veil * 0.72) + 10.0 * (bot_veil * 0.72)
    nb = nb * (1.0 - bot_veil * 0.72) + 28.0 * (bot_veil * 0.72)

    # Soft 18px feather if cloak touches extreme left/right canvas boundary
    fw = 20
    out_a = a.copy()
    out_a[:, :fw] *= np.linspace(0.0, 1.0, fw, dtype=np.float32)[None, :]
    out_a[:, -fw:] *= np.linspace(1.0, 0.0, fw, dtype=np.float32)[None, :]

    graded = np.stack([
        np.clip(nr, 0, 255),
        np.clip(ng, 0, 255),
        np.clip(nb, 0, 255),
        np.clip(out_a, 0, 255),
    ], axis=-1).astype(np.uint8)
    ada_im = Image.fromarray(graded, "RGBA")

    # Subtle dark silhouette drop-shadow behind Ada so he separates crisply from Somon's dark clouds
    return premul_resize_rgba(ada_im, (size_px, size_px))


def draw_spaced_text(draw, xy, text, font, fill, tracking=0, anchor_x="center"):
    widths = [draw.textbbox((0, 0), ch, font=font)[2] for ch in text]
    total_w = sum(widths) + tracking * max(0, len(text) - 1)
    x, y = xy
    if anchor_x == "center":
        cx = x - total_w / 2.0
    elif anchor_x == "right":
        cx = x - total_w
    else:
        cx = float(x)
    for idx, ch in enumerate(text):
        draw.text((cx, y), ch, font=font, fill=fill)
        cx += widths[idx] + tracking
    return total_w


def build_title_layers() -> tuple[Image.Image, Image.Image]:
    """
    Build native 4K RGBA overlays for the lower-right dark-fantasy JRPG Title Logo and
    bottom suspense hook — zero overlap with Ada (lower-left), Somon (upper-left), or
    the Blood-Eclipse Floating Castle (upper-right).
    """
    font_main = ImageFont.truetype(FONT_SERIF, 212)
    font_sub = ImageFont.truetype(FONT_SERIF, 54)
    font_hook = ImageFont.truetype(FONT_SERIF, 54)

    # Anchor logo cleanly in the lower-right mountain mist stage
    cx = int(W * 0.695)
    y_title = int(H * 0.635)

    logo = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # Subtle dark obsidian-indigo atmospheric plate behind the lower-right typography for effortless contrast
    plate = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    pd = ImageDraw.Draw(plate)
    pd.ellipse((cx - 980, y_title - 120, cx + 980, H + 340), fill=(10, 6, 22, 165))
    plate = plate.filter(ImageFilter.GaussianBlur(radius=110))
    logo.alpha_composite(plate)

    # Deep dark-maroon drop shadow
    shadow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    draw_spaced_text(sd, (cx + 7, y_title + 10), "彩虹城堡", font_main, (18, 4, 14, 225), tracking=54)
    shadow = shadow.filter(ImageFilter.GaussianBlur(radius=10))
    logo.alpha_composite(shadow)

    # Crisp 90s cel dark-obsidian rim outline around main title characters
    rim = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rim)
    for ox, oy in [(-4, 0), (4, 0), (0, -4), (0, 4), (-3, -3), (3, 3), (-3, 3), (3, -3)]:
        draw_spaced_text(rd, (cx + ox, y_title + oy), "彩虹城堡", font_main, (26, 8, 18, 245), tracking=54)
    logo.alpha_composite(rim)

    # Metallic warm ivory-gold -> molten crimson-gold vertical bevel gradient for "彩虹城堡"
    mask = Image.new("L", (W, H), 0)
    md = ImageDraw.Draw(mask)
    draw_spaced_text(md, (cx, y_title), "彩虹城堡", font_main, 255, tracking=54)
    mbbox = mask.getbbox() or (0, y_title + 20, W, y_title + 240)
    y0, y1 = mbbox[1], mbbox[3]

    grad = np.zeros((H, W, 4), dtype=np.uint8)
    ys = np.arange(H, dtype=np.float32)
    t_y = np.clip((ys - y0) / max(1.0, float(y1 - y0)), 0.0, 1.0)
    # Classic JRPG metallic gold: bright champagne ivory top -> rich royal gold -> warm ember bronze bottom
    top_rgb = np.array([255.0, 246.0, 214.0])
    mid_rgb = np.array([248.0, 198.0, 96.0])
    bot_rgb = np.array([204.0, 108.0, 48.0])
    for ch in range(3):
        c = np.where(
            t_y < 0.52,
            top_rgb[ch] + (mid_rgb[ch] - top_rgb[ch]) * (t_y / 0.52),
            mid_rgb[ch] + (bot_rgb[ch] - mid_rgb[ch]) * ((t_y - 0.52) / 0.48),
        )
        grad[:, :, ch] = np.clip(c, 0, 255).astype(np.uint8)[:, None]
    grad[:, :, 3] = np.asarray(mask, dtype=np.uint8)
    logo.alpha_composite(Image.fromarray(grad, "RGBA"))

    # Crisp 7-color Rainbow Prism hairline divider with central jewel star
    div_y = y1 + 42
    bar_w = 1040
    x_l, x_r = cx - bar_w // 2, cx + bar_w // 2
    prism_colors = [
        (255, 78, 92),   # Red
        (255, 164, 62),  # Orange
        (255, 228, 96),  # Yellow
        (92, 232, 150),  # Green
        (78, 206, 255),  # Cyan
        (118, 134, 255), # Indigo
        (214, 106, 255), # Violet
    ]
    bar_glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    bgd = ImageDraw.Draw(bar_glow)
    for x in range(x_l, x_r):
        u = (x - x_l) / max(1.0, float(bar_w - 1))
        edge_a = math.sin(u * math.pi) ** 0.70
        pos = u * (len(prism_colors) - 1)
        idx = min(len(prism_colors) - 2, int(pos))
        f = pos - idx
        c0, c1 = prism_colors[idx], prism_colors[idx + 1]
        col = tuple(int(c0[k] + (c1[k] - c0[k]) * f) for k in range(3))
        bgd.line((x, div_y - 2, x, div_y + 2), fill=(*col, int(245 * edge_a)))
    logo.alpha_composite(bar_glow.filter(ImageFilter.GaussianBlur(radius=6)))
    logo.alpha_composite(bar_glow)

    # Central crisp white-gold prism diamond emblem
    ld = ImageDraw.Draw(logo)
    d_sz = 12
    ld.polygon(
        [(cx, div_y - d_sz), (cx + d_sz, div_y), (cx, div_y + d_sz), (cx - d_sz, div_y)],
        fill=(255, 248, 224, 255),
        outline=(255, 178, 76, 240),
    )

    # Subtitle: 七彩宝石篇 · HD-2D 重制版
    sub_y = div_y + 30
    sub_text = "七 彩 宝 石 篇   ·   HD-2D  重 制 版"
    sub_sh = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ssd = ImageDraw.Draw(sub_sh)
    draw_spaced_text(ssd, (cx + 3, sub_y + 4), sub_text, font_sub, (12, 4, 18, 240), tracking=12)
    logo.alpha_composite(sub_sh.filter(ImageFilter.GaussianBlur(radius=5)))
    draw_spaced_text(ld, (cx, sub_y), sub_text, font_sub, (246, 232, 206, 248), tracking=12)

    # --- Layer 2: Chilling Suspense Hook (fades in slightly later) ---
    hook = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    hook_y = sub_y + 114
    hook_text = "等待着阿达的，是潜伏在暗影中的魔神……"

    hsh = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    hsd = ImageDraw.Draw(hsh)
    draw_spaced_text(hsd, (cx + 3, hook_y + 4), hook_text, font_hook, (10, 2, 16, 245), tracking=10)
    hook.alpha_composite(hsh.filter(ImageFilter.GaussianBlur(radius=6)))

    hd = ImageDraw.Draw(hook)
    # Soft warm crimson-ivory ink matching the ominous Demon Lord mood
    draw_spaced_text(hd, (cx, hook_y), hook_text, font_hook, (255, 224, 212, 248), tracking=10)

    return logo, hook


def precompute_embers(count: int = 34):
    """Precompute deterministic floating crimson-gold & violet embers for slow 60fps drift."""
    rng = np.random.default_rng(777)
    embers = []
    for _ in range(count):
        x0 = float(rng.uniform(0.03 * W, 0.97 * W))
        y0 = float(rng.uniform(0.08 * H, 1.04 * H))
        vx = float(rng.uniform(-16.0, 26.0))
        vy = float(rng.uniform(-44.0, -14.0))
        rad = float(rng.uniform(2.2, 5.2))
        phase = float(rng.uniform(0.0, math.tau))
        is_violet = bool(x0 < 0.46 * W and rng.random() < 0.55)
        col = (210, 96, 255) if is_violet else (255, 134, 66)
        embers.append((x0, y0, vx, vy, rad, phase, col))
    return embers


def alpha_paste_roi(dst: np.ndarray, src_rgba: np.ndarray, x0: int, y0: int, opacity: float = 1.0, additive: bool = False):
    """Fast ROI alpha or additive composite of src_rgba onto float32 RGB dst (H, W, 3)."""
    if opacity <= 0.001:
        return
    sh, sw = src_rgba.shape[:2]
    dh, dw = dst.shape[:2]
    dx0, dy0 = max(0, x0), max(0, y0)
    dx1, dy1 = min(dw, x0 + sw), min(dh, y0 + sh)
    if dx0 >= dx1 or dy0 >= dy1:
        return
    sx0, sy0 = dx0 - x0, dy0 - y0
    sx1, sy1 = sx0 + (dx1 - dx0), sy0 + (dy1 - dy0)

    patch = src_rgba[sy0:sy1, sx0:sx1]
    a = (patch[:, :, 3:4] / 255.0) * opacity
    if additive:
        dst[dy0:dy1, dx0:dx1] = np.minimum(255.0, dst[dy0:dy1, dx0:dx1] + patch[:, :, :3] * a)
    else:
        dst[dy0:dy1, dx0:dx1] = dst[dy0:dy1, dx0:dx1] * (1.0 - a) + patch[:, :, :3] * a


def build_vignette_mask() -> np.ndarray:
    """Subtle dark theatrical bottom & corner vignette keeping the center & eclipse luminous."""
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    nx = (xx / W - 0.52) * 2.0
    ny = (yy / H - 0.44) * 2.0
    radial = np.clip((nx * nx * 0.72 + ny * ny * 0.92 - 0.75) * 0.34, 0.0, 0.42)
    bottom_band = np.clip((yy / H - 0.72) / 0.28, 0.0, 1.0) ** 1.6 * 0.34
    vig = np.clip(1.0 - radial - bottom_band, 0.48, 1.0)
    return vig[:, :, None].astype(np.float32)


def crop_rgba_tight(im: Image.Image) -> tuple[Image.Image, int, int]:
    """Crop RGBA image tightly to its non-zero alpha bbox, returning (cropped_im, ox, oy)."""
    bbox = im.getbbox()
    if not bbox:
        return im.crop((0, 0, 1, 1)), 0, 0
    return im.crop(bbox), bbox[0], bbox[1]


class FinaleCompositor:
    def __init__(self):
        self.bg_big = build_bg_canvas(pad_scale=1.085)
        self.somon_body_im, somon_glow_full = build_somon_shadow_layers(size_px=1790)
        # Tightly crop Somon's sparse crimson eye-glow ROI (~40x faster per-frame resize!)
        self.somon_glow_roi, self.sg_ox, self.sg_oy = crop_rgba_tight(somon_glow_full)
        self.somon_base_sz = float(self.somon_body_im.width)

        self.ada_im = build_ada_cel_portrait(size_px=1420)
        logo_full, hook_full = build_title_layers()
        logo_roi, self.logo_ox, self.logo_oy = crop_rgba_tight(logo_full)
        hook_roi, self.hook_ox, self.hook_oy = crop_rgba_tight(hook_full)

        self.logo_arr = np.asarray(logo_roi, dtype=np.float32)
        self.hook_arr = np.asarray(hook_roi, dtype=np.float32)
        self.vig = build_vignette_mask()
        self.embers = precompute_embers(34)

    def render_frame(self, t: float, dur: float) -> np.ndarray:
        u = min(1.0, max(0.0, t / max(0.001, dur)))
        # Smooth cubic-like ease-out camera pull-out
        ease = 1.0 - (1.0 - u) ** 2.15

        # --- Layer 0: Deep Blood-Eclipse Floating Castle BG (1.072x -> 1.000x) ---
        # Anchor top margin tightly so the tallest castle spire & blood eclipse NEVER clip even at t=0!
        bg_zoom = 1.072 - 0.072 * ease
        cw = int(round(W / bg_zoom))
        ch = int(round(H / bg_zoom))
        cx = self.bg_big.width * (0.506 - 0.006 * ease)
        x0 = int(round(max(0, min(self.bg_big.width - cw, cx - cw / 2.0))))
        y0 = int(round((self.bg_big.height - ch) * (0.04 + 0.46 * ease)))
        bg_crop = self.bg_big.crop((x0, y0, x0 + cw, y0 + ch)).resize((W, H), Image.Resampling.BILINEAR)
        frame = np.asarray(bg_crop, dtype=np.float32).copy()

        # --- Layer 1: Looming Demon Lord Somon Shadow in Upper-Left Storm Sky ---
        # Independent 2.5D mid-plane pull-out (1.085x -> 1.000x) + gradual ominous emergence!
        somon_scale = 1.085 - 0.085 * ease
        s_sz = int(round(self.somon_base_sz * somon_scale))
        somon_body_cur = np.asarray(self.somon_body_im.resize((s_sz, s_sz), Image.Resampling.BILINEAR), dtype=np.float32)

        # Anchor Somon's massive scythe & glowing eyes cleanly inside upper-left sky above Ada
        s_cx = int(round(W * (0.220 + 0.008 * ease)))
        s_cy = int(round(H * (0.415 - 0.012 * ease)))
        sx0 = s_cx - s_sz // 2
        sy0 = s_cy - s_sz // 2

        # Smooth shadow materialization out of storm clouds (0.56 -> 0.96 over first 2.8s)
        somon_emerge = min(1.0, max(0.0, (t + 0.35) / 3.0))
        somon_emerge = somon_emerge * somon_emerge * (3.0 - 2.0 * somon_emerge)
        somon_alpha = 0.56 + 0.40 * somon_emerge

        alpha_paste_roi(frame, somon_body_cur, sx0, sy0, opacity=somon_alpha, additive=False)

        # Piercing crimson demon eyes pulse ominously in the storm darkness (fast cropped ROI!)
        sg_w = max(1, int(round(self.somon_glow_roi.width * somon_scale)))
        sg_h = max(1, int(round(self.somon_glow_roi.height * somon_scale)))
        somon_glow_cur = np.asarray(self.somon_glow_roi.resize((sg_w, sg_h), Image.Resampling.BILINEAR), dtype=np.float32)
        eye_pulse = 0.84 + 0.16 * math.sin(t * 2.15 - 0.4)
        eye_opacity = min(1.0, (0.45 + 0.55 * somon_emerge) * eye_pulse)
        alpha_paste_roi(
            frame,
            somon_glow_cur,
            sx0 + int(round(self.sg_ox * somon_scale)),
            sy0 + int(round(self.sg_oy * somon_scale)),
            opacity=eye_opacity,
            additive=True,
        )

        # --- Layer 2: Foreground Captain Ada (Independent Foreground 2.5D Pull-Out: 1.125x -> 1.000x) ---
        ada_scale = 1.125 - 0.125 * ease
        a_sz = int(round(self.ada_im.width * ada_scale))
        ada_cur = np.asarray(self.ada_im.resize((a_sz, a_sz), Image.Resampling.BILINEAR), dtype=np.float32)

        # Anchor Captain Ada cleanly in lower-left foreground, gazing right toward Blood-Eclipse Castle
        ax0 = int(round(W * (0.018 - 0.010 * ease)))
        ay0 = H - a_sz + int(round(28 * (1.0 - ease)))
        alpha_paste_roi(frame, ada_cur, ax0, ay0, opacity=1.0, additive=False)

        # Apply theatrical vignette before crisp glowing embers & typography
        frame *= self.vig

        # --- Layer 3: Restrained Drifting Blood-Eclipse Embers & Violet Sparks ---
        for (ex0, ey0, vx, vy, rad, phase, col) in self.embers:
            ex = (ex0 + vx * t + 14.0 * math.sin(t * 0.9 + phase)) % W
            ey = (ey0 + vy * t) % (H + 80) - 40
            if 0 <= ey < H:
                twinkle = 0.42 + 0.58 * (0.5 + 0.5 * math.sin(t * 2.6 + phase))
                r_i = int(round(rad))
                ix, iy = int(round(ex)), int(round(ey))
                y_a, y_b = max(0, iy - r_i * 2), min(H, iy + r_i * 2 + 1)
                x_a, x_b = max(0, ix - r_i * 2), min(W, ix + r_i * 2 + 1)
                if y_a < y_b and x_a < x_b:
                    py, px = np.ogrid[y_a:y_b, x_a:x_b]
                    d2 = ((px - ex) ** 2 + (py - ey) ** 2) / max(1.0, rad * rad)
                    w = np.exp(-d2 * 1.15) * (0.72 * twinkle)
                    for ch in range(3):
                        frame[y_a:y_b, x_a:x_b, ch] = np.minimum(
                            255.0, frame[y_a:y_b, x_a:x_b, ch] + col[ch] * w
                        )

        # --- Layer 4: Sequential Title Logo & Suspense Tagline (fast tight ROI paste!) ---
        a_logo = min(1.0, max(0.0, (t - 1.10) / 1.25))
        a_logo = a_logo * a_logo * (3.0 - 2.0 * a_logo)
        if a_logo > 0.001:
            dy_logo = int(round(14.0 * (1.0 - a_logo)))
            alpha_paste_roi(frame, self.logo_arr, self.logo_ox, self.logo_oy + dy_logo, opacity=a_logo, additive=False)

        a_hook = min(1.0, max(0.0, (t - 2.65) / 1.30))
        a_hook = a_hook * a_hook * (3.0 - 2.0 * a_hook)
        if a_hook > 0.001:
            alpha_paste_roi(frame, self.hook_arr, self.hook_ox, self.hook_oy, opacity=a_hook, additive=False)

        # --- Graceful Cinema Fade-to-Black Tail Synced to Symphonic Final Chord Decay ---
        fade_out_dur = 2.45
        if t > dur - fade_out_dur:
            fo = min(1.0, max(0.0, (t - (dur - fade_out_dur)) / fade_out_dur))
            fo = fo * fo * (3.0 - 2.0 * fo)
            frame *= (1.0 - fo)

        return np.clip(frame, 0, 255).astype(np.uint8)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview", default="")
    ap.add_argument("--video", default="")
    ap.add_argument("--duration", type=float, default=10.8)
    args = ap.parse_args()

    comp = FinaleCompositor()

    if args.preview:
        os.makedirs(os.path.dirname(os.path.abspath(args.preview)), exist_ok=True)
        # Render keyframe at t=5.6s (peak title/hook visibility + mid pull-out)
        arr = comp.render_frame(t=5.6, dur=args.duration)
        Image.fromarray(arr, mode="RGB").save(args.preview)
        jpg_prev = args.preview.replace(".png", "_1080p.jpg")
        Image.fromarray(arr, mode="RGB").resize((1920, 1080), Image.Resampling.LANCZOS).save(jpg_prev, quality=93)
        print(f"[FinaleCard] Saved 4K cel preview -> {args.preview} & {jpg_prev}")

    if args.video:
        os.makedirs(os.path.dirname(os.path.abspath(args.video)), exist_ok=True)
        total_frames = int(round(args.duration * FPS))
        cmd = [
            "ffmpeg", "-y", "-hide_banner", "-loglevel", "warning",
            "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "pipe:0",
            "-c:v", "h264_nvenc", "-preset", "p5", "-cq", "16",
            "-pix_fmt", "yuv420p", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
            "-movflags", "+faststart",
            args.video,
        ]
        print(f"[FinaleCard] Rendering {total_frames} 4K60 cel-multiplane frames ({args.duration:.2f}s) with 12 threads -> {args.video} ...")
        proc = subprocess.Popen(cmd, stdin=subprocess.PIPE)
        batch_size = 24
        with ThreadPoolExecutor(max_workers=12) as pool:
            for start in range(0, total_frames, batch_size):
                end = min(total_frames, start + batch_size)
                times = [fi / float(FPS) for fi in range(start, end)]
                frames = list(pool.map(lambda ts: comp.render_frame(t=ts, dur=args.duration).tobytes(), times))
                for fb in frames:
                    proc.stdin.write(fb)
        proc.stdin.close()
        rc = proc.wait()
        if rc != 0:
            raise RuntimeError(f"ffmpeg finale render failed with exit code {rc}")
        print(f"[FinaleCard] Rendered 4K60 cel-shaded finale clip cleanly: {args.video}")


if __name__ == "__main__":
    main()
