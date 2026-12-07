#!/usr/bin/env python3
"""Publish all 25 remastered Wild Monster & Mid-Boss assets (fighter #31..#55) into Unity:
  1) Crisp 2x locked HD-2D battle pixel sprites -> unity/Assets/Resources/HD/fighter/{id}.png
     (and synced to art-hd/full/monsters/fighter_{id}/hd.png + ai_full.png), all facing RIGHT toward heroes.
  2) Normalized 512x512 RGBA transparent cel-shaded portraits ->
     unity/Assets/Resources/HD/portrait/boss_{id}.png (loaded by HD2DBattleHud turn diamonds & dialogues).
"""
from __future__ import annotations

import shutil
from pathlib import Path
import numpy as np
from PIL import Image

WILD_IDS = list(range(31, 56))

# Sprites whose raw art faces left and should be horizontally mirrored to face RIGHT toward heroes in battle
FLIP_PIXEL_RIGHT = {31, 33, 36, 38, 41, 43, 44, 45, 46, 47, 48, 49, 51}

# Vertical crop fraction from top of creature bbox for clean 512x512 turn-diamond & portrait framing
PORTRAIT_CROP_FRAC = {
    31: 0.96,  # 毒黄蜂
    32: 0.98,  # 飞蛾
    33: 0.94,  # 食虫蚯蚓
    34: 0.98,  # 绿蝙蝠
    35: 0.78,  # 食人花 (focus on maw + petals + upper vines)
    36: 0.92,  # 血蜈蚣
    37: 0.84,  # 绿斑毒蛇 (cobra hood + upper coils)
    38: 0.64,  # 巫狼 (upper torso + wolf head + scimitar)
    39: 0.96,  # 巨型蜘蛛
    40: 0.82,  # 炎灵
    41: 0.64,  # 绿袍巫师
    42: 0.96,  # 蝎子王
    43: 0.78,  # 火焰鸟
    44: 0.62,  # 复古兽 (upper body + face + magenta wings)
    45: 0.74,  # 恶魔使者
    46: 0.96,  # 地灵
    47: 0.96,  # 财 / 猛 (红野猪魔兽)
    48: 0.94,  # 金属蚯蚓 / 黑暗蚯蚓
    49: 0.92,  # 金属蜈蚣 / 黑暗蜈蚣
    50: 0.82,  # 暗夜幽灵王
    51: 0.64,  # 黑暗法师 / 暗夜法王
    52: 0.96,  # 黑暗蝎子王 / 暗夜蝎子王
    53: 0.96,  # 暗夜野猪王
    54: 0.96,  # 蟾蜍精
    55: 0.98,  # 风月魔
}


def premul_resize_rgba(img: Image.Image, size: tuple[int, int]) -> Image.Image:
    arr = np.asarray(img.convert("RGBA"), dtype=np.float32)
    alpha = arr[:, :, 3:4] / 255.0
    rgb_pre = arr[:, :, :3] * alpha
    r = Image.fromarray(rgb_pre[:, :, 0], "F").resize(size, Image.Resampling.LANCZOS)
    g = Image.fromarray(rgb_pre[:, :, 1], "F").resize(size, Image.Resampling.LANCZOS)
    b = Image.fromarray(rgb_pre[:, :, 2], "F").resize(size, Image.Resampling.LANCZOS)
    a = Image.fromarray(arr[:, :, 3], "F").resize(size, Image.Resampling.LANCZOS)
    a_out = np.clip(np.asarray(a, dtype=np.float32), 0.0, 255.0)
    safe = np.where(a_out > 1e-2, a_out / 255.0, 1.0)
    r_out = np.clip(np.asarray(r, dtype=np.float32) / safe, 0.0, 255.0)
    g_out = np.clip(np.asarray(g, dtype=np.float32) / safe, 0.0, 255.0)
    b_out = np.clip(np.asarray(b, dtype=np.float32) / safe, 0.0, 255.0)
    z = a_out < 6.0
    a_out[z] = r_out[z] = g_out[z] = b_out[z] = 0.0
    return Image.fromarray(np.rint(np.stack([r_out, g_out, b_out, a_out], axis=-1)).astype(np.uint8), "RGBA")


def lock_pixel_sprite(src_path: Path, target_h: int, flip: bool = False, n_colors: int = 36) -> Image.Image:
    im = Image.open(src_path).convert("RGBA")
    if flip:
        im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    arr = np.asarray(im)
    mask = arr[:, :, 3] >= 128
    ys, xs = np.where(mask)
    y0, y1, x0, x1 = int(ys.min()), int(ys.max()) + 1, int(xs.min()), int(xs.max()) + 1
    cropped = im.crop((x0, y0, x1, y1))
    cw, ch = cropped.size
    target_w = max(16, int(round(cw * (target_h / float(ch)))))

    c_arr = np.asarray(cropped, dtype=np.float32)
    out = np.zeros((target_h, target_w, 4), dtype=np.uint8)
    for ty in range(target_h):
        sy0 = int(ty * ch / target_h)
        sy1 = max(sy0 + 1, int((ty + 1) * ch / target_h))
        my0 = sy0 + (sy1 - sy0) // 5
        my1 = max(my0 + 1, sy1 - (sy1 - sy0) // 5)
        for tx in range(target_w):
            sx0 = int(tx * cw / target_w)
            sx1 = max(sx0 + 1, int((tx + 1) * cw / target_w))
            mx0 = sx0 + (sx1 - sx0) // 5
            mx1 = max(mx0 + 1, sx1 - (sx1 - sx0) // 5)
            patch = c_arr[my0:my1, mx0:mx1]
            if float((patch[:, :, 3] >= 128).mean()) >= 0.45:
                opaque = patch[patch[:, :, 3] >= 128][:, :3]
                out[ty, tx, :3] = np.clip(np.rint(np.median(opaque, axis=0)), 0, 255).astype(np.uint8)
                out[ty, tx, 3] = 255

    # Remove isolated 1px orphan specks
    a = out[:, :, 3] > 0
    for ty in range(target_h):
        for tx in range(target_w):
            if a[ty, tx]:
                nb = sum(
                    1 for dy, dx in [(-1, 0), (1, 0), (0, -1), (0, 1)]
                    if 0 <= ty + dy < target_h and 0 <= tx + dx < target_w and a[ty + dy, tx + dx]
                )
                if nb == 0:
                    out[ty, tx] = 0

    rgb_im = Image.fromarray(out[:, :, :3], "RGB")
    q_arr = np.asarray(rgb_im.quantize(colors=n_colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB"))
    final = np.zeros_like(out)
    final[:, :, :3] = np.where(out[:, :, 3:4] > 0, q_arr, 0)
    final[:, :, 3] = out[:, :, 3]
    return Image.fromarray(final, "RGBA")


def build_monster_portrait(cel_path: Path, crop_frac: float, flip: bool = False) -> Image.Image:
    im = Image.open(cel_path).convert("RGBA")
    if flip:
        im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    arr = np.asarray(im)
    mask = arr[:, :, 3] >= 12
    ys, xs = np.where(mask)
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    bh = y1 - y0
    cut_y1 = min(im.height, y0 + int(round(bh * crop_frac)))
    cut_y0 = max(0, y0 - int(round(bh * 0.03)))
    bust_h = cut_y1 - cut_y0

    sub_mask = arr[cut_y0:cut_y1, :, 3] >= 12
    _, sub_xs = np.where(sub_mask)
    cx = int(round((int(sub_xs.min()) + int(sub_xs.max())) / 2.0))
    bw = int(sub_xs.max()) - int(sub_xs.min()) + 1

    if crop_frac >= 0.90:
        # Full-creature centered framing inside 512x512 with crisp 4% padding
        side = int(round(max(bust_h, bw) * 1.08))
        canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
        src_crop = im.crop((0, cut_y0, im.width, cut_y1))
        paste_x = side // 2 - cx
        paste_y = (side - bust_h) // 2
        canvas.paste(src_crop, (paste_x, paste_y), src_crop)
    else:
        # Bust / upper-body framing flush at bottom edge (matching Boss portrait standard)
        side = min(max(bust_h, int(round(bw * 0.88))), int(round(bust_h * 1.15)))
        canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
        src_crop = im.crop((0, cut_y0, im.width, cut_y1))
        paste_x = side // 2 - cx
        paste_y = side - bust_h
        canvas.paste(src_crop, (paste_x, paste_y), src_crop)

    out_im = premul_resize_rgba(canvas, (512, 512))
    out_arr = np.asarray(out_im, dtype=np.uint8).copy()
    fw = 8
    if int((out_arr[:, 0, 3] > 20).sum()) > 0:
        out_arr[:, :fw, 3] = np.rint(out_arr[:, :fw, 3] * np.linspace(0.0, 1.0, fw)[None, :]).astype(np.uint8)
    if int((out_arr[:, -1, 3] > 20).sum()) > 0:
        out_arr[:, -fw:, 3] = np.rint(out_arr[:, -fw:, 3] * np.linspace(1.0, 0.0, fw)[None, :]).astype(np.uint8)
    return Image.fromarray(out_arr, "RGBA")


def main() -> int:
    repo = Path(__file__).resolve().parent.parent
    cel_dir = repo / "art-hd" / "full" / "wild_portraits"
    pix_dir = repo / "art-hd" / "full" / "wild_pixels_raw"
    retro_dir = repo / "unity" / "Assets" / "Resources" / "Retro" / "fighter"
    hd_fighter_dir = repo / "unity" / "Assets" / "Resources" / "HD" / "fighter"
    hd_portrait_dir = repo / "unity" / "Assets" / "Resources" / "HD" / "portrait"

    for fid in WILD_IDS:
        retro_im = Image.open(retro_dir / f"{fid}.png").convert("RGBA")
        target_h = retro_im.height * 2
        flip = fid in FLIP_PIXEL_RIGHT

        # 1. Locked HD-2D battle pixel sprite
        pix_im = lock_pixel_sprite(pix_dir / f"pixraw_{fid}.png", target_h, flip=flip)
        dst_fighter = hd_fighter_dir / f"{fid}.png"
        pix_im.save(dst_fighter, format="PNG", optimize=True)

        # Sync to art-hd/full/monsters/fighter_{fid}/ for studio review workbench
        hub_dir = repo / "art-hd" / "full" / "monsters" / f"fighter_{fid}"
        if hub_dir.exists():
            pix_im.save(hub_dir / "hd.png", format="PNG", optimize=True)
            shutil.copy2(cel_dir / f"monster_{fid}.png", hub_dir / "ai_full.png")

        # 2. 512x512 RGBA transparent portrait for battle turn-order diamonds
        port_im = build_monster_portrait(cel_dir / f"monster_{fid}.png", PORTRAIT_CROP_FRAC[fid], flip=flip)
        dst_port = hd_portrait_dir / f"boss_{fid}.png"
        port_im.save(dst_port, format="PNG", optimize=True)

        p_arr = np.asarray(port_im)
        assert port_im.size == (512, 512) and p_arr[0, 0, 3] == 0 and p_arr[0, -1, 3] == 0
        print(f"  Wild #{fid:2d}: fighter={pix_im.size} (retro={retro_im.size}, flip={str(flip):5s}) | portrait=512x512 ({dst_port.stat().st_size/1024:.0f} KB)")

    print(f"Published all {len(WILD_IDS)} Wild Monster fighters & portraits!")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
