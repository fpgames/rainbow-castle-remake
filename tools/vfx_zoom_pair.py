#!/usr/bin/env python
"""把定稿参考图与 Unity 实机帧的同一局部放大并排，用于逐像素级自检。

用法:
  python tools/vfx_zoom_pair.py <ref.png> <unity_frame.png> <out.jpg> \
      --ref x0,y0,x1,y1 --unity x0,y0,x1,y1 [--height 720]
裁剪框为 0..1 的画面比例。
"""
import argparse
from PIL import Image, ImageDraw


def crop_frac(img, box):
    w, h = img.size
    x0, y0, x1, y1 = box
    return img.crop((int(x0 * w), int(y0 * h), int(x1 * w), int(y1 * h)))


def parse_box(s):
    v = [float(t) for t in s.split(",")]
    assert len(v) == 4
    return v


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("ref")
    ap.add_argument("unity")
    ap.add_argument("out")
    ap.add_argument("--ref", dest="ref_box", default="0,0,1,1")
    ap.add_argument("--unity", dest="unity_box", default="0,0,1,1")
    ap.add_argument("--height", type=int, default=720)
    a = ap.parse_args()
    panels = []
    for path, box, label in ((a.ref, parse_box(a.ref_box), "NB3"), (a.unity, parse_box(a.unity_box), "Unity")):
        im = crop_frac(Image.open(path).convert("RGB"), box)
        w = max(1, int(im.width * a.height / im.height))
        im = im.resize((w, a.height), Image.LANCZOS)
        ImageDraw.Draw(im).text((8, 6), label, fill=(255, 255, 255))
        panels.append(im)
    gap = 8
    out = Image.new("RGB", (sum(p.width for p in panels) + gap, a.height), (12, 12, 16))
    x = 0
    for p in panels:
        out.paste(p, (x, 0))
        x += p.width + gap
    out.save(a.out, quality=93)
    print(a.out, out.size)


if __name__ == "__main__":
    main()
