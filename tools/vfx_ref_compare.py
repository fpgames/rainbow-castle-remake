#!/usr/bin/env python3
"""战斗特效「定稿参考图 vs Unity 实机」放大对照与色彩量化工具。

用法：
  python tools/vfx_ref_compare.py <refs_dir> <unity_dir> <out_dir> [key=frame ...]

  refs_dir   放 01_nb3.png ~ 06_nb3.png 的目录
  unity_dir  放 01_fire_ball/ ... 06_mega_explosion/ 逐帧录屏（f_0000.png）的目录
  out_dir    输出目录：每招一张 cmp_<key>.jpg（左定稿 / 右实机，同一裁切区域等比放大）
  key=frame  可选，覆盖某招的对照帧，例如 02=31

同时打印每招裁切区域内「特效像素」（相对无特效底图明显变亮/变暖的像素）的
亮度 / 饱和度 / 色相分布，以及发白占比（过曝指标），用来量化色调偏差，
避免只靠缩略图目检就判定“已一致”。
"""
import colorsys
import os
import sys

from PIL import Image, ImageDraw, ImageFont

# key -> (ref 文件, unity 子目录, 默认对照帧, 裁切区域 x0,y0,x1,y1 归一化)
SPECS = {
    "01": ("01_nb3.png", "01_fire_ball", 28, (0.04, 0.28, 0.80, 0.78)),
    "02": ("02_nb3.png", "02_fire_ring", 29, (0.00, 0.20, 0.44, 0.82)),
    "03": ("03_nb3.png", "03_fire_pillar", 30, (0.00, 0.00, 0.52, 0.88)),
    "04": ("04_nb3.png", "04_explosion_lv1", 30, (0.04, 0.30, 0.64, 0.80)),
    "05": ("05_nb3.png", "05_explosion", 32, (0.04, 0.22, 0.64, 0.86)),
    "06": ("06_nb3.png", "06_mega_explosion", 44, (0.00, 0.08, 0.74, 0.94)),
}


def load_font(size):
    for p in (r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf"):
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def crop_norm(im, box):
    w, h = im.size
    return im.crop((int(box[0] * w), int(box[1] * h), int(box[2] * w), int(box[3] * h)))


def stats(im, base=None):
    """统计特效像素的色彩分布。base 为同机位无特效底图（可选）。"""
    small = im.resize((im.size[0] // 4, im.size[1] // 4), Image.BILINEAR).convert("RGB")
    bs = base.resize(small.size, Image.BILINEAR).convert("RGB") if base is not None else None
    px = small.load()
    bpx = bs.load() if bs is not None else None
    n = 0
    hue_bins = {"红(<18°)": 0, "橙(18-38°)": 0, "金黄(38-62°)": 0, "其它": 0}
    sat_sum = val_sum = 0.0
    white = 0
    for y in range(small.size[1]):
        for x in range(small.size[0]):
            r, g, b = px[x, y]
            if bpx is not None:
                br, bg, bb = bpx[x, y]
                if (r - br) + (g - bg) * 0.5 < 46:
                    continue
            else:
                # 没有底图时：只取暖色且较亮的像素
                if not (r > 150 and r > b + 40):
                    continue
            h, s, v = colorsys.rgb_to_hsv(r / 255.0, g / 255.0, b / 255.0)
            deg = h * 360.0
            n += 1
            sat_sum += s
            val_sum += v
            if s < 0.28 and v > 0.86:
                white += 1
            if deg < 18 or deg > 345:
                hue_bins["红(<18°)"] += 1
            elif deg < 38:
                hue_bins["橙(18-38°)"] += 1
            elif deg < 62:
                hue_bins["金黄(38-62°)"] += 1
            else:
                hue_bins["其它"] += 1
    total = small.size[0] * small.size[1]
    if n == 0:
        return "无特效像素"
    parts = [f"覆盖{n * 100.0 / total:5.1f}%", f"均饱和{sat_sum / n:.2f}", f"均亮度{val_sum / n:.2f}",
             f"发白{white * 100.0 / n:4.1f}%"]
    parts += [f"{k}{v * 100.0 / n:4.1f}%" for k, v in hue_bins.items()]
    return "  ".join(parts)


def main():
    if len(sys.argv) < 4:
        print(__doc__)
        sys.exit(1)
    refs_dir, unity_dir, out_dir = sys.argv[1:4]
    overrides = dict(a.split("=") for a in sys.argv[4:] if "=" in a)
    only = [a for a in sys.argv[4:] if "=" not in a]
    os.makedirs(out_dir, exist_ok=True)
    font = load_font(26)
    for key, (ref_name, sub, frame, box) in SPECS.items():
        if only and key not in only:
            continue
        frame = int(overrides.get(key, frame))
        ref_path = os.path.join(refs_dir, ref_name)
        uni_path = os.path.join(unity_dir, sub, f"f_{frame:04d}.png")
        if not (os.path.exists(ref_path) and os.path.exists(uni_path)):
            print(f"[{key}] 缺文件: {ref_path if not os.path.exists(ref_path) else uni_path}")
            continue
        ref = Image.open(ref_path).convert("RGB")
        uni = Image.open(uni_path).convert("RGB")
        base_path = os.path.join(unity_dir, sub, "f_0000.png")
        base = Image.open(base_path).convert("RGB") if os.path.exists(base_path) else None
        rc, uc = crop_norm(ref, box), crop_norm(uni, box)
        bc = crop_norm(base, box) if base is not None else None
        th = 760
        tw = int(th * uc.size[0] / uc.size[1])
        rc2 = rc.resize((tw, th), Image.LANCZOS)
        uc2 = uc.resize((tw, th), Image.LANCZOS)
        canvas = Image.new("RGB", (tw * 2 + 12, th + 44), (14, 14, 18))
        canvas.paste(rc2, (0, 44))
        canvas.paste(uc2, (tw + 12, 44))
        d = ImageDraw.Draw(canvas)
        d.text((8, 6), f"{key} 定稿参考图", fill=(120, 200, 255), font=font)
        d.text((tw + 20, 6), f"{key} Unity 实机 f_{frame:04d}", fill=(255, 150, 90), font=font)
        out = os.path.join(out_dir, f"cmp_{key}.jpg")
        canvas.save(out, quality=90)
        ref_base = base.resize(ref.size, Image.LANCZOS) if base is not None else None
        print(f"[{key}] 定稿 : {stats(rc, crop_norm(ref_base, box) if ref_base is not None else None)}")
        print(f"[{key}] 实机 : {stats(uc, bc)}")
        print(f"      -> {out}")


if __name__ == "__main__":
    main()
