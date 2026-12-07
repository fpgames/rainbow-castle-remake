#!/usr/bin/env python3
"""
Renders the 4K (3840x2160) 60fps Sunlit 90s Cel-Shaded Family-Portrait Key Visual
Video Cover & Opening Intro for Rainbow Castle 1 HD-2D Remake.

Uses the approved 90s cel-shaded cast poster (rainbow_castle_family_portrait.png):
  - Crops cleanly above the bottom pixel-showcase bar (y=0..1238) and seamlessly extends
    the twilight-blue mountain mist valley to exact full-bleed 16:9 (2400x1350 -> 3840x2160).
  - Anchors the grand gold-beveled Title Logo + 7-Color Rainbow Prism Divider cleanly in the
    lower valley mist band — ZERO overlap with any of the 17 characters, the rainbow arc, or
    the Floating Rainbow Castle!
  - Frame 0 (t=0.00s) starts at 100% full brightness & crisp title visibility so video players
    and chat apps (WeChat, Explorer, QuickTime, Bilibili) display it cleanly as the video cover.
  - Smooth 60fps slow push-in (1.000x -> 1.055x) toward the Floating Rainbow Castle with subtle
    sunlit prism motes so it dissolves naturally into SC100's live sky castle.

Modes:
  --cover <out.jpg>     Save native 4K (3840x2160) hero cover JPEG (and 1080p preview).
  --video <out.mp4>     Render full 4K 60fps opening intro clip (default 3.60s).
"""
import argparse
from concurrent.futures import ThreadPoolExecutor
import math
import os
import subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

W, H = 3840, 2160
FPS = 60

POSTER_PATH = "project-hub/screenshots/portrait_audit/rainbow_castle_family_portrait.png"
FONT_SERIF = "unity/Assets/Resources/Fonts/SourceHanSerifSC-SemiBold.otf"


def build_cover_base_canvas(pad_scale: float = 1.075) -> Image.Image:
    """
    Convert the 2400x1500 (16:10) family portrait poster into a full-bleed 16:9 oversized 4K canvas
    without slicing the bottom pixel-showcase strip:
      - Keeps y=0..1236 (100% of sky, rainbow arc, Floating Castle, and all 17 cel-shaded characters).
      - Smoothly extends the deep twilight-blue misty valley from y=1236 to y=1350 (exact 16:9)
        creating a serene dark-blue bottom horizon band for crisp gold-embossed cover typography.
    """
    src = Image.open(POSTER_PATH).convert("RGB")
    sw, sh = src.size  # 2400 x 1500
    cut_y = 1234
    target_h_169 = int(round(sw * 9.0 / 16.0))  # 1350

    crop_arr = np.asarray(src.crop((0, 0, sw, cut_y)), dtype=np.float32)
    out = np.zeros((target_h_169, sw, 3), dtype=np.float32)
    out[:cut_y, :, :] = crop_arr

    # Sample the clean misty valley band right above cut_y (y=1210..1234), horizontally smooth it
    # to eliminate vertical tree-edge streaks, and fade smoothly into royal twilight navy!
    band_top = crop_arr[cut_y - 24:cut_y, :, :].mean(axis=0)  # (sw, 3)
    k = 61
    pad = k // 2
    padded = np.pad(band_top, ((pad, pad), (0, 0)), mode="edge")
    cs = np.cumsum(np.vstack([np.zeros((1, 3), dtype=np.float32), padded]), axis=0)
    band_top = (cs[k:] - cs[:-k]) / float(k)
    deep_navy = np.array([18.0, 26.0, 56.0], dtype=np.float32)[None, :]

    ext_h = target_h_169 - cut_y
    t_ext = np.linspace(0.0, 1.0, ext_h, dtype=np.float32)[:, None, None]
    t_ease = t_ext * t_ext * (3.0 - 2.0 * t_ext)
    out[cut_y:, :, :] = band_top[None, :, :] * (1.0 - t_ease) + deep_navy[None, :, :] * t_ease

    # Smooth 96px atmospheric valley-mist glaze straddling cut_y (y=1140..1350) so there is zero seam
    # and the lower cover title sits effortlessly on rich twilight indigo mist!
    glaze_y0 = 1110
    glaze_h = target_h_169 - glaze_y0
    gy = np.linspace(0.0, 1.0, glaze_h, dtype=np.float32)[:, None, None]
    glaze_alpha = (gy ** 1.65) * 0.68
    glaze_col = np.array([16.0, 24.0, 52.0], dtype=np.float32)[None, None, :]
    out[glaze_y0:, :, :] = out[glaze_y0:, :, :] * (1.0 - glaze_alpha) + glaze_col * glaze_alpha

    canvas_169 = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGB")
    tw = int(round(W * pad_scale))
    th = int(round(H * pad_scale))
    big = canvas_169.resize((tw, th), Image.Resampling.LANCZOS)

    # Very fine organic anime cel photography grain (1.2 std) so 4K upscale stays crisp & tactile
    rng = np.random.default_rng(2006)
    arr = np.asarray(big, dtype=np.float32)
    grain = rng.normal(0.0, 1.2, (th, tw, 1)).astype(np.float32)
    arr = np.clip(arr + grain, 0, 255).astype(np.uint8)
    return Image.fromarray(arr, "RGB")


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


def build_cover_title_layer() -> Image.Image:
    """
    Build native 4K RGBA cover title overlay positioned cleanly across the lower misty valley band
    (y=72%..96%), keeping ALL 17 cel-shaded character faces, the full rainbow arc, and the
    Floating Rainbow Castle 100% unobstructed!
    """
    font_main = ImageFont.truetype(FONT_SERIF, 242)
    font_sub = ImageFont.truetype(FONT_SERIF, 58)

    cx = W // 2
    y_title = int(H * 0.722)

    logo = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # Subtle rich royal-indigo misty backdrop glow strictly behind the lower title band
    plate = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    pd = ImageDraw.Draw(plate)
    pd.ellipse((cx - 1220, y_title - 50, cx + 1220, H + 260), fill=(12, 20, 48, 175))
    plate = plate.filter(ImageFilter.GaussianBlur(radius=90))
    logo.alpha_composite(plate)

    # Crisp deep-indigo theatrical drop shadow
    shadow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    draw_spaced_text(sd, (cx + 8, y_title + 11), "彩虹城堡", font_main, (8, 14, 38, 235), tracking=68)
    shadow = shadow.filter(ImageFilter.GaussianBlur(radius=11))
    logo.alpha_composite(shadow)

    # Sharp 90s cel dark royal-navy ink outline around each glyph
    rim = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rim)
    for ox, oy in [(-5, 0), (5, 0), (0, -5), (0, 5), (-4, -4), (4, 4), (-4, 4), (4, -4)]:
        draw_spaced_text(rd, (cx + ox, y_title + oy), "彩虹城堡", font_main, (18, 28, 66, 250), tracking=68)
    logo.alpha_composite(rim)

    # Luminous sunlit champagne-ivory -> royal-gold -> rich honey-amber bevel gradient
    mask = Image.new("L", (W, H), 0)
    md = ImageDraw.Draw(mask)
    draw_spaced_text(md, (cx, y_title), "彩虹城堡", font_main, 255, tracking=68)
    mbbox = mask.getbbox() or (0, y_title + 20, W, y_title + 265)
    y0, y1 = mbbox[1], mbbox[3]

    grad = np.zeros((H, W, 4), dtype=np.uint8)
    ys = np.arange(H, dtype=np.float32)
    t_y = np.clip((ys - y0) / max(1.0, float(y1 - y0)), 0.0, 1.0)
    top_rgb = np.array([255.0, 252.0, 232.0])
    mid_rgb = np.array([255.0, 214.0, 102.0])
    bot_rgb = np.array([224.0, 134.0, 44.0])
    for ch in range(3):
        c = np.where(
            t_y < 0.50,
            top_rgb[ch] + (mid_rgb[ch] - top_rgb[ch]) * (t_y / 0.50),
            mid_rgb[ch] + (bot_rgb[ch] - mid_rgb[ch]) * ((t_y - 0.50) / 0.50),
        )
        grad[:, :, ch] = np.clip(c, 0, 255).astype(np.uint8)[:, None]
    grad[:, :, 3] = np.asarray(mask, dtype=np.uint8)
    logo.alpha_composite(Image.fromarray(grad, "RGBA"))

    # Crisp 7-color Rainbow Prism hairline divider with central white-gold diamond star
    div_y = y1 + 44
    bar_w = 1360
    x_l, x_r = cx - bar_w // 2, cx + bar_w // 2
    prism_colors = [
        (255, 78, 92),   # Red
        (255, 168, 60),  # Orange
        (255, 232, 92),  # Yellow
        (88, 238, 152),  # Green
        (76, 212, 255),  # Cyan
        (114, 138, 255), # Indigo
        (216, 110, 255), # Violet
    ]
    bar = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    bd = ImageDraw.Draw(bar)
    for x in range(x_l, x_r):
        u = (x - x_l) / max(1.0, float(bar_w - 1))
        edge_a = math.sin(u * math.pi) ** 0.65
        pos = u * (len(prism_colors) - 1)
        idx = min(len(prism_colors) - 2, int(pos))
        f = pos - idx
        c0, c1 = prism_colors[idx], prism_colors[idx + 1]
        col = tuple(int(c0[k] + (c1[k] - c0[k]) * f) for k in range(3))
        bd.line((x, div_y - 2, x, div_y + 2), fill=(*col, int(250 * edge_a)))
    logo.alpha_composite(bar.filter(ImageFilter.GaussianBlur(radius=6)))
    logo.alpha_composite(bar)

    ld = ImageDraw.Draw(logo)
    d_sz = 13
    ld.polygon(
        [(cx, div_y - d_sz), (cx + d_sz, div_y), (cx, div_y + d_sz), (cx - d_sz, div_y)],
        fill=(255, 252, 235, 255),
        outline=(255, 190, 82, 245),
    )

    # Crisp subtitle: 七彩宝石篇 · HD-2D 重制版
    sub_y = div_y + 30
    sub_text = "七 彩 宝 石 篇   ·   HD-2D  重 制 版"
    sub_sh = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ssd = ImageDraw.Draw(sub_sh)
    draw_spaced_text(ssd, (cx + 3, sub_y + 4), sub_text, font_sub, (8, 14, 38, 245), tracking=14)
    logo.alpha_composite(sub_sh.filter(ImageFilter.GaussianBlur(radius=5)))
    draw_spaced_text(ld, (cx, sub_y), sub_text, font_sub, (248, 242, 224, 252), tracking=14)

    return logo


def precompute_sunlit_motes(count: int = 28):
    """Subtle floating sunlit golden-prism motes drifting gently across the sky & rainbow arc."""
    rng = np.random.default_rng(2026)
    motes = []
    palette = [
        (255, 246, 206),
        (255, 214, 134),
        (178, 238, 255),
        (255, 198, 238),
    ]
    for i in range(count):
        x0 = float(rng.uniform(0.06 * W, 0.94 * W))
        y0 = float(rng.uniform(0.04 * H, 0.68 * H))
        vx = float(rng.uniform(-14.0, 22.0))
        vy = float(rng.uniform(-28.0, -8.0))
        rad = float(rng.uniform(2.4, 5.6))
        phase = float(rng.uniform(0.0, math.tau))
        col = palette[i % len(palette)]
        motes.append((x0, y0, vx, vy, rad, phase, col))
    return motes


def crop_rgba_tight(im: Image.Image) -> tuple[Image.Image, int, int]:
    bbox = im.getbbox()
    if not bbox:
        return im.crop((0, 0, 1, 1)), 0, 0
    return im.crop(bbox), bbox[0], bbox[1]


def alpha_paste_roi(dst: np.ndarray, src_rgba: np.ndarray, x0: int, y0: int, opacity: float = 1.0):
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
    dst[dy0:dy1, dx0:dx1] = dst[dy0:dy1, dx0:dx1] * (1.0 - a) + patch[:, :, :3] * a


class CoverIntroCompositor:
    def __init__(self):
        self.bg_big = build_cover_base_canvas(pad_scale=1.075)
        logo_full = build_cover_title_layer()
        logo_roi, self.logo_ox, self.logo_oy = crop_rgba_tight(logo_full)
        self.logo_arr = np.asarray(logo_roi, dtype=np.float32)
        self.motes = precompute_sunlit_motes(28)

    def render_frame(self, t: float, dur: float) -> np.ndarray:
        """
        Frame 0 (t=0.00s): 100% full-clarity Hero Cover (ideal for platform auto-thumbnails!).
        Slow graceful push-in (1.000x -> 1.058x) drifting gently up toward the Floating Castle
        so the dissolve into live SC100's sky castle feels seamlessly motivated.
        """
        u = min(1.0, max(0.0, t / max(0.001, dur)))
        # Smooth S-curve acceleration into the Floating Castle
        ease = u * u * (3.0 - 2.0 * u)
        zoom = 1.000 + 0.058 * ease

        cw = int(round(self.bg_big.width / zoom))
        ch = int(round(self.bg_big.height / zoom))
        # Start centered (0.50, 0.50) at Frame 0, drift slightly upward toward the Floating Castle (y=0.36)
        cx = self.bg_big.width * 0.50
        cy = self.bg_big.height * (0.50 - 0.045 * ease)
        x0 = int(round(max(0, min(self.bg_big.width - cw, cx - cw / 2.0))))
        y0 = int(round(max(0, min(self.bg_big.height - ch, cy - ch / 2.0))))
        crop = self.bg_big.crop((x0, y0, x0 + cw, y0 + ch)).resize((W, H), Image.Resampling.BILINEAR)
        frame = np.asarray(crop, dtype=np.float32).copy()

        # Subtle sunlit prism motes sparkling softly in the upper sky
        for (mx0, my0, vx, vy, rad, phase, col) in self.motes:
            mx = (mx0 + vx * t + 10.0 * math.sin(t * 1.1 + phase)) % W
            my = (my0 + vy * t) % (H * 0.72)
            twinkle = 0.35 + 0.65 * (0.5 + 0.5 * math.sin(t * 3.0 + phase))
            r_i = int(round(rad))
            ix, iy = int(round(mx)), int(round(my))
            y_a, y_b = max(0, iy - r_i * 2), min(H, iy + r_i * 2 + 1)
            x_a, x_b = max(0, ix - r_i * 2), min(W, ix + r_i * 2 + 1)
            if y_a < y_b and x_a < x_b:
                py, px = np.ogrid[y_a:y_b, x_a:x_b]
                d2 = ((px - mx) ** 2 + (py - my) ** 2) / max(1.0, rad * rad)
                w = np.exp(-d2 * 1.2) * (0.62 * twinkle)
                for ch in range(3):
                    frame[y_a:y_b, x_a:x_b, ch] = np.minimum(
                        255.0, frame[y_a:y_b, x_a:x_b, ch] + col[ch] * w
                    )

        # Keep title 100% solid at Frame 0..2.35s, then let it gracefully lift & fade right as SC100 dissolves in
        if t < dur - 1.25:
            a_logo = 1.0
        else:
            fo = min(1.0, max(0.0, (t - (dur - 1.25)) / 0.95))
            fo = fo * fo * (3.0 - 2.0 * fo)
            a_logo = 1.0 - fo

        if a_logo > 0.001:
            alpha_paste_roi(frame, self.logo_arr, self.logo_ox, self.logo_oy, opacity=a_logo)

        return np.clip(frame, 0, 255).astype(np.uint8)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--cover", default="")
    ap.add_argument("--video", default="")
    ap.add_argument("--duration", type=float, default=3.6)
    args = ap.parse_args()

    comp = CoverIntroCompositor()

    if args.cover:
        os.makedirs(os.path.dirname(os.path.abspath(args.cover)), exist_ok=True)
        arr = comp.render_frame(t=0.0, dur=args.duration)
        im = Image.fromarray(arr, mode="RGB")
        im.save(args.cover, quality=95, subsampling=0)
        prev = os.path.join("builds", "_cover_1080p_preview.jpg")
        os.makedirs("builds", exist_ok=True)
        im.resize((1920, 1080), Image.Resampling.LANCZOS).save(prev, quality=93)
        print(f"[CoverIntro] Saved 4K cover -> {args.cover} & preview -> {prev}")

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
        print(f"[CoverIntro] Rendering {total_frames} 4K60 opening cover frames ({args.duration:.2f}s) with 12 threads -> {args.video} ...")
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
            raise RuntimeError(f"ffmpeg cover intro render failed with exit code {rc}")
        print(f"[CoverIntro] Rendered 4K60 opening cover clip cleanly: {args.video}")


if __name__ == "__main__":
    main()
