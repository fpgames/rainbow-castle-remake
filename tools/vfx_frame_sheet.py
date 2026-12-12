#!/usr/bin/env python3
"""把一段实机录屏帧序列拼成演进接触表（用于核对特效随时间的运动与层次）。

用法:
  python tools/vfx_frame_sheet.py <帧目录> <输出.jpg> [--frames 6,10,14,...] [--crop x0,y0,x1,y1] [--cols 4] [--width 640]
裁切框为 0..1 归一化坐标。
"""
import argparse, os, sys
from PIL import Image, ImageDraw

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('src'); ap.add_argument('out')
    ap.add_argument('--frames', default='')
    ap.add_argument('--crop', default='0,0,1,1')
    ap.add_argument('--cols', type=int, default=4)
    ap.add_argument('--width', type=int, default=640)
    a = ap.parse_args()
    files = sorted(f for f in os.listdir(a.src) if f.startswith('f_') and f.endswith('.png'))
    if a.frames:
        idx = [int(x) for x in a.frames.split(',')]
    else:
        n = len(files); idx = [int(round(i * (n - 1) / 11)) for i in range(12)]
    x0, y0, x1, y1 = [float(v) for v in a.crop.split(',')]
    tiles = []
    for i in idx:
        p = os.path.join(a.src, 'f_%04d.png' % i)
        if not os.path.exists(p): continue
        im = Image.open(p).convert('RGB')
        W, H = im.size
        im = im.crop((int(x0 * W), int(y0 * H), int(x1 * W), int(y1 * H)))
        h = int(im.size[1] * a.width / im.size[0])
        im = im.resize((a.width, h), Image.LANCZOS)
        d = ImageDraw.Draw(im); d.rectangle((0, 0, 62, 16), fill=(0, 0, 0)); d.text((4, 2), 'f%03d' % i, fill=(255, 220, 120))
        tiles.append(im)
    if not tiles: sys.exit('no frames')
    cols = min(a.cols, len(tiles)); rows = (len(tiles) + cols - 1) // cols
    tw, th = tiles[0].size
    sheet = Image.new('RGB', (cols * tw + (cols - 1) * 4, rows * th + (rows - 1) * 4), (12, 12, 16))
    for k, t in enumerate(tiles):
        sheet.paste(t, ((k % cols) * (tw + 4), (k // cols) * (th + 4)))
    os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)
    sheet.save(a.out, quality=90)
    print(a.out, sheet.size)

if __name__ == '__main__':
    main()
