#!/usr/bin/env python
"""粗检一条录屏里目标是否真的被命中：命中帧附近怪物会整只闪白，统计近纯白像素即可。
用法: python tools/vfx_hit_check.py <frames_dir> [--frames 22,24,26,28,30,36,38,40]
输出 HIT / MISS 及最大白像素数（随机 MISS 的录屏要重录，不能拿来做对照）。"""
import argparse, os
from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument("dir")
ap.add_argument("--frames", default="22,23,24,25,26,27,28,30,34,36,38,40")
a = ap.parse_args()
best = 0
for f in a.frames.split(","):
    p = os.path.join(a.dir, "f_%04d.png" % int(f))
    if not os.path.exists(p):
        continue
    im = Image.open(p).convert("RGB").resize((480, 270))
    raw = im.tobytes()
    n = sum(1 for i in range(0, len(raw), 3) if raw[i] > 248 and raw[i + 1] > 248 and raw[i + 2] > 248)
    best = max(best, n)
print("HIT" if best > 30 else "MISS", best)
