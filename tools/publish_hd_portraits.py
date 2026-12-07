#!/usr/bin/env python3
"""Publish normalized 512x512 RGBA HD-2D Sword-of-Convallaria style character portraits.

Reads high-res masters from `art-hd/full/portraits/portrait_<id>.png` and exports
Unity-ready textures to `unity/Assets/Resources/HD/portrait/<id>.png`:
  - Premultiplied-alpha Lanczos downsampling (prevents dark halos on fine watercolor edges)
  - Bottom-anchored flush at y=512 (eliminates floating gaps above dialogue box border)
  - Removes stray alpha dust (<6) and softly feathers extreme left/right cloak hem touches
"""
from __future__ import annotations

import os
import sys
from pathlib import Path
import numpy as np
from PIL import Image

PORTRAIT_IDS = [1, 2, 3, 4, 5, 11, 12, 13, 14, 15, 16, 17, 19, 20, 21, 22, 23]
TARGET_SIZE = 512


def premul_resize_rgba(img: Image.Image, size: tuple[int, int]) -> Image.Image:
    """Resize RGBA image in premultiplied alpha space to keep translucent edges halo-free."""
    arr = np.asarray(img.convert("RGBA"), dtype=np.float32)
    alpha = arr[:, :, 3:4] / 255.0
    rgb_pre = arr[:, :, :3] * alpha

    # Resize each channel independently with LANCZOS via float32 PIL images
    r_ch = Image.fromarray(rgb_pre[:, :, 0], mode="F").resize(size, Image.Resampling.LANCZOS)
    g_ch = Image.fromarray(rgb_pre[:, :, 1], mode="F").resize(size, Image.Resampling.LANCZOS)
    b_ch = Image.fromarray(rgb_pre[:, :, 2], mode="F").resize(size, Image.Resampling.LANCZOS)
    a_ch = Image.fromarray(arr[:, :, 3], mode="F").resize(size, Image.Resampling.LANCZOS)

    a_out = np.clip(np.asarray(a_ch, dtype=np.float32), 0.0, 255.0)
    a_norm = a_out / 255.0
    safe_a = np.where(a_norm > 1e-4, a_norm, 1.0)

    r_out = np.clip(np.asarray(r_ch, dtype=np.float32) / safe_a, 0.0, 255.0)
    g_out = np.clip(np.asarray(g_ch, dtype=np.float32) / safe_a, 0.0, 255.0)
    b_out = np.clip(np.asarray(b_ch, dtype=np.float32) / safe_a, 0.0, 255.0)

    # Zero RGB on fully transparent pixels to keep PNG compression clean & bilinear safe
    zero_mask = a_out < 6.0
    a_out[zero_mask] = 0.0
    r_out[zero_mask] = 0.0
    g_out[zero_mask] = 0.0
    b_out[zero_mask] = 0.0

    out = np.stack([r_out, g_out, b_out, a_out], axis=-1)
    return Image.fromarray(np.rint(out).astype(np.uint8), mode="RGBA")


def normalize_portrait(src_path: Path, dst_path: Path) -> dict:
    im = Image.open(src_path).convert("RGBA")
    arr = np.asarray(im, dtype=np.uint8).copy()

    # Flush bottom gap if subject sits slightly above canvas floor (e.g. #23 white cat paws)
    mask = arr[:, :, 3] >= 12
    ys, xs = np.where(mask)
    if len(ys) == 0:
        raise ValueError(f"Empty transparent image: {src_path}")
    y1 = int(ys.max())
    bottom_gap = (arr.shape[0] - 1) - y1
    if bottom_gap > 0:
        shifted = np.zeros_like(arr)
        shifted[bottom_gap:, :, :] = arr[: arr.shape[0] - bottom_gap, :, :]
        arr = shifted
        im = Image.fromarray(arr, mode="RGBA")

    out_im = premul_resize_rgba(im, (TARGET_SIZE, TARGET_SIZE))
    out_arr = np.asarray(out_im, dtype=np.uint8).copy()

    # Softly feather extreme left/right 8px ONLY if opaque cloak pixels touch the vertical wall
    feather_w = 8
    if int((out_arr[:, 0, 3] > 20).sum()) > 0:
        ramp = np.linspace(0.0, 1.0, feather_w, dtype=np.float32)[None, :]
        out_arr[:, :feather_w, 3] = np.rint(out_arr[:, :feather_w, 3] * ramp).astype(np.uint8)
    if int((out_arr[:, -1, 3] > 20).sum()) > 0:
        ramp = np.linspace(1.0, 0.0, feather_w, dtype=np.float32)[None, :]
        out_arr[:, -feather_w:, 3] = np.rint(out_arr[:, -feather_w:, 3] * ramp).astype(np.uint8)

    # Verify invariants
    tl_a = int(out_arr[0, 0, 3])
    tr_a = int(out_arr[0, -1, 3])
    nz_y = np.where(out_arr[:, :, 3] >= 12)[0]
    out_bottom_gap = (TARGET_SIZE - 1) - int(nz_y.max())
    assert tl_a == 0 and tr_a == 0, f"{src_path.name}: opaque top corners ({tl_a}, {tr_a})"
    assert out_bottom_gap <= 1, f"{src_path.name}: unexpected bottom_gap={out_bottom_gap}"

    dst_path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(out_arr, mode="RGBA").save(dst_path, format="PNG", optimize=True)
    return {
        "size": (TARGET_SIZE, TARGET_SIZE),
        "shifted_down": bottom_gap,
        "top_y": int(nz_y.min()),
        "bottom_gap": out_bottom_gap,
        "kb": dst_path.stat().st_size / 1024.0,
    }


def main() -> int:
    repo = Path(__file__).resolve().parent.parent
    src_dir = repo / "art-hd" / "full" / "portraits"
    dst_dir = repo / "unity" / "Assets" / "Resources" / "HD" / "portrait"

    total_kb = 0.0
    for cid in PORTRAIT_IDS:
        src = src_dir / f"portrait_{cid}.png"
        dst = dst_dir / f"{cid}.png"
        if not src.exists():
            print(f"MISSING master: {src}", file=sys.stderr)
            return 1
        info = normalize_portrait(src, dst)
        total_kb += info["kb"]
        print(
            f"  #{cid:2d} -> {dst.relative_to(repo)} "
            f"({info['size'][0]}x{info['size'][1]}, {info['kb']:5.1f} KB, "
            f"top_y={info['top_y']:2d}, bottom_gap={info['bottom_gap']}, shift={info['shifted_down']})"
        )
    print(f"Published {len(PORTRAIT_IDS)} HD portraits ({total_kb/1024.0:.2f} MB total).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
