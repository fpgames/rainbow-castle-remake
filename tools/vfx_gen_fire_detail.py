#!/usr/bin/env python3
"""生成活火着色器用的可平铺细节贴图（线性数据，四通道各存一种纹理）。

  R 火丝：沿 V 方向拉长的细丝（横向高频、纵向低频），再被 G 扭弯，像定稿图里一缕缕的火流笔触
  G 云团：各向同性的分形噪声（大形起伏、扭曲场）
  B 裂纹：Voronoi 胞边距离（1 = 裂缝线上），熔岩地面的发亮裂缝
  A 细碎：高频各向同性噪声（火舌边缘的碎边、闪烁）

全部用频域整形 / 周期距离生成，四边无缝。

用法: python tools/vfx_gen_fire_detail.py [输出 png] [--size 512]
"""
import argparse
import numpy as np
from PIL import Image


def spectral_noise(n, rng, amp_fn):
    fx = np.fft.fftfreq(n) * n
    fy = np.fft.fftfreq(n) * n
    FX, FY = np.meshgrid(fx, fy)
    amp = amp_fn(np.abs(FX), np.abs(FY))
    amp[0, 0] = 0.0
    phase = rng.uniform(0, 2 * np.pi, (n, n))
    spec = amp * np.exp(1j * phase)
    img = np.real(np.fft.ifft2(spec))
    img -= img.mean()
    img /= (img.std() + 1e-9)
    return img


def to01(x, lo=-2.2, hi=2.2):
    return np.clip((x - lo) / (hi - lo), 0.0, 1.0)


def warp(img, dx, dy):
    n = img.shape[0]
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float64)
    sx = (xx + dx) % n
    sy = (yy + dy) % n
    x0 = np.floor(sx).astype(int); y0 = np.floor(sy).astype(int)
    fx = sx - x0; fy = sy - y0
    x1 = (x0 + 1) % n; y1 = (y0 + 1) % n
    a = img[y0, x0]; b = img[y0, x1]; c = img[y1, x0]; d = img[y1, x1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def voronoi_edge(n, cells, rng):
    pts = rng.uniform(0, 1, (cells, 2)) * n
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float64)
    d1 = np.full((n, n), 1e9); d2 = np.full((n, n), 1e9)
    for p in pts:
        for ox in (-n, 0, n):
            for oy in (-n, 0, n):
                d = np.hypot(xx - (p[0] + ox), yy - (p[1] + oy))
                closer = d < d1
                d2 = np.where(closer, d1, np.minimum(d2, d))
                d1 = np.where(closer, d, d1)
    return d2 - d1


def main():
    np.seterr(divide='ignore', invalid='ignore')
    ap = argparse.ArgumentParser()
    ap.add_argument("out", nargs="?", default="unity/Assets/Resources/VFX/LivingFire/lf_detail.png")
    ap.add_argument("--size", type=int, default=512)
    ap.add_argument("--seed", type=int, default=20261212)
    a = ap.parse_args()
    n = a.size
    rng = np.random.default_rng(a.seed)

    # G：各向同性分形云团（1/f^1.9，4~48 周期）
    g = spectral_noise(n, rng, lambda fx, fy: np.where((np.hypot(fx, fy) >= 2), np.hypot(fx, fy) ** -1.9, 0) * (np.hypot(fx, fy) <= 64))
    g2 = spectral_noise(n, rng, lambda fx, fy: np.where((np.hypot(fx, fy) >= 3), np.hypot(fx, fy) ** -1.6, 0) * (np.hypot(fx, fy) <= 48))

    # R：火丝。横向 6~90 周期、纵向 0~3 周期 → 细长条；再用云团场横向扭弯，变成一缕缕弯曲的火流
    def strand_amp(fx, fy):
        band = np.where((fx >= 6) & (fx <= 90), fx ** -0.95, 0.0)
        return band * np.exp(-(fy / 2.2) ** 2)
    r = spectral_noise(n, rng, strand_amp)
    r = warp(r, g * n * 0.035, g2 * n * 0.02)
    # 让火丝更“利”：亮丝窄、暗缝宽
    r01 = to01(r, -2.0, 2.4)
    r01 = r01 ** 1.15

    # B：裂纹，两层胞（大裂 12 胞 + 细裂 40 胞），1 = 裂缝线上
    e1 = voronoi_edge(n, 12, rng)
    e2 = voronoi_edge(n, 40, rng)
    jag = spectral_noise(n, rng, lambda fx, fy: np.where(np.hypot(fx, fy) >= 8, np.hypot(fx, fy) ** -1.2, 0) * (np.hypot(fx, fy) <= 80))
    e1 = warp(e1, jag * 3.0, jag * 3.0)
    e2 = warp(e2, jag * 1.6, -jag * 1.6)
    c1 = np.exp(-(e1 / 2.6) ** 2)
    c2 = np.exp(-(e2 / 1.4) ** 2) * 0.62
    b01 = np.clip(np.maximum(c1, c2), 0, 1)

    # A：细碎高频
    f = spectral_noise(n, rng, lambda fx, fy: np.where((np.hypot(fx, fy) >= 24) & (np.hypot(fx, fy) <= 160), 1.0, 0.0))
    a01 = to01(f, -2.0, 2.0)

    g01 = to01(g, -2.3, 2.3)
    rgba = np.stack([r01, g01, b01, a01], -1)
    img = Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA")
    import os
    os.makedirs(os.path.dirname(a.out), exist_ok=True)
    img.save(a.out)
    print(a.out, img.size)


if __name__ == "__main__":
    main()
