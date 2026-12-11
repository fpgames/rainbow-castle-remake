"""
Packs Blender 5.3 rendered multi-pass VFX frames into Unity HD2DBattleVfxSystem
crisp 2x pixel-locked flipbook sheets (FrontColor + FrontGlow + BackColor + BackGlow + JSON)
with full FloorPass, 4-mode Real-Time Lighting/Rim/Dimming, and Hand-Painted Particle metadata,
plus generates a pre-Unity visual QA contact sheet.
"""
import os
import sys
import json
import shutil
from PIL import Image, ImageDraw

OUT_DIR = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else "unity/Assets/Resources/VFX/Flipbooks_Blender")
QA_NAME = sys.argv[2] if len(sys.argv) > 2 else "blender_bake_qa.png"
manifest_path = os.path.join(OUT_DIR, "_blender_bake_manifest.json")
with open(manifest_path, encoding="utf-8") as f:
    manifest = json.load(f)


def pixelize_and_extract_glow(src_path, tw, th, glow_thresh=184, glow_gain=0.52, chroma_keep=0.48, step_div=12):
    """Downsample 2x supersampled Blender RGBA frame into crisp 2x HD-2D pixel art
       with stepped cel quantization + clean alpha + alpha-premultiplied chromatic HDR glow."""
    im = Image.open(src_path).convert("RGBA")
    small = im.resize((tw, th), Image.Resampling.BOX)
    px = small.load()

    color_img = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    glow_img = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    cpx = color_img.load()
    gpx = glow_img.load()
    denom = float(max(1, 255 - glow_thresh))

    for y in range(th):
        for x in range(tw):
            r, g, b, a = px[x, y]
            if a < 10:
                continue
            qa = 255 if a > 240 else ((a // 10) * 10 + 5)
            qa = min(255, max(10, qa))
            qr = min(255, (r // step_div) * step_div + step_div // 2)
            qg = min(255, (g // step_div) * step_div + step_div // 2)
            qb = min(255, (b // step_div) * step_div + step_div // 2)
            cpx[x, y] = (qr, qg, qb, qa)

            peak = max(r, g, b)
            lum = int(0.299 * r + 0.587 * g + 0.114 * b)
            score = int(0.65 * peak + 0.35 * lum)
            if score > glow_thresh and a > 24:
                a_norm = a / 255.0
                g_strength = min(1.0, (score - glow_thresh) / denom)
                energy = (g_strength ** 1.70) * (a_norm ** 1.30) * glow_gain
                if energy > 0.014:
                    inv_peak = 1.0 / max(1.0, float(peak))
                    cr = r * ((1.0 - chroma_keep) + chroma_keep * (r * inv_peak))
                    cg = g * ((1.0 - chroma_keep) + chroma_keep * (g * inv_peak))
                    cb = b * ((1.0 - chroma_keep) + chroma_keep * (b * inv_peak))
                    gr = min(255, int(cr * energy))
                    gg = min(255, int(cg * energy))
                    gb = min(255, int(cb * energy))
                    ga = min(255, max(8, int(max(gr, gg, gb) * 1.15)))
                    if max(gr, gg, gb) >= 3:
                        gpx[x, y] = (gr, gg, gb, ga)

    return color_img, glow_img


def pack_sheet(paths, tw, th, cols, rows, out_color, out_glow, glow_thresh=184, glow_gain=0.52, chroma_keep=0.48):
    sheet_c = Image.new("RGBA", (tw * cols, th * rows), (0, 0, 0, 0))
    sheet_g = Image.new("RGBA", (tw * cols, th * rows), (0, 0, 0, 0))
    samples = []
    for idx, p in enumerate(paths):
        c_im, g_im = pixelize_and_extract_glow(
            p, tw, th, glow_thresh=glow_thresh, glow_gain=glow_gain, chroma_keep=chroma_keep
        )
        cx = (idx % cols) * tw
        cy = (idx // cols) * th
        sheet_c.paste(c_im, (cx, cy))
        sheet_g.paste(g_im, (cx, cy))
        samples.append(c_im)
    sheet_c.save(out_color, optimize=True)
    sheet_g.save(out_glow, optimize=True)
    return samples


qa_rows = []
for eff in manifest["effects"]:
    key = eff["key"]
    tw, th = eff["target_w"], eff["target_h"]
    cols, rows = eff["cols"], eff["rows"]
    has_back = bool(eff["has_back"])
    glow_th = eff.get("glowThresh", 184)
    glow_gain = eff.get("glowGain", 0.50)
    chroma_keep = eff.get("chromaKeep", 0.50)

    front_color = os.path.join(OUT_DIR, f"{key}.png")
    front_glow = os.path.join(OUT_DIR, f"{key}_glow.png")
    front_samples = pack_sheet(
        eff["front_paths"], tw, th, cols, rows, front_color, front_glow,
        glow_thresh=glow_th, glow_gain=glow_gain, chroma_keep=chroma_keep,
    )

    back_samples = None
    if has_back and eff.get("back_paths"):
        back_color = os.path.join(OUT_DIR, f"{key}_back.png")
        back_glow = os.path.join(OUT_DIR, f"{key}_back_glow.png")
        back_samples = pack_sheet(
            eff["back_paths"], tw, th, cols, rows, back_color, back_glow,
            glow_thresh=glow_th, glow_gain=glow_gain, chroma_keep=chroma_keep,
        )

    meta = {
        "key": key,
        "pack": "blender",
        "sourceId": f"blender53_nb3/{key}",
        "layerMode": "wrap" if has_back else "front",
        "license": "Original Blender 5.3 + Nano Banana 3 Hybrid Multi-Pass Bake (Rainbow Castle 1)",
        "fps": eff["fps"],
        "sampleFps": eff["fps"],
        "loop": bool(eff.get("loop", False)),
        "frames": eff["frames"],
        "columns": cols,
        "rows": rows,
        "frameW": tw,
        "frameH": th,
        "sheetW": tw * cols,
        "sheetH": th * rows,
        "pivotX": eff["pivotX"],
        "pivotY": eff["pivotY"],
        "hasBack": has_back,
        "hasGlow": True,
        "hasBackGlow": has_back,
        "worldHeight": eff["worldHeight"],
        "targetRefHeight": 1.0,
        "targetFitStrength": eff["targetFitStrength"],
        "minFitScale": eff["minFitScale"],
        "maxFitScale": eff["maxFitScale"],
        "anchorMode": eff["anchorMode"],
        "defaultFlipX": bool(eff.get("defaultFlipX", False)),
        "lightColor": eff["lightColor"],
        "lightIntensity": eff["lightIntensity"],
        "lightRange": eff.get("lightRange", 7.6),
        "lightCurve": eff.get("lightCurve", "Bell"),
        "arenaDimAmount": eff.get("arenaDimAmount", 0.0),
        "targetRimIntensity": eff.get("targetRimIntensity", 1.25),
        "targetRimRadius": eff.get("targetRimRadius", 4.4),
        "skyFlashIntensity": eff.get("skyFlashIntensity", 0.0),
        "hdrGlowBoost": eff["hdrGlowBoost"],
        "hitTime": eff.get("hitTime", 0.14),
        "hitstop": eff.get("hitstop", 0.04),
        "sparkCount": eff["sparkCount"],
        "sparkGravity": eff.get("sparkGravity", 0.95),
        "sparkSpeedMin": eff.get("sparkSpeedMin", 2.0),
        "sparkSpeedMax": eff.get("sparkSpeedMax", 5.2),
        "sparkShape": eff["sparkShape"],
        "particleStyle": eff.get("particleStyle", "star4"),
        "floorDecal": eff.get("floorDecal", ""),
        "floorScale": eff.get("floorScale", 2.0),
        "floorSpinSpeed": eff.get("floorSpinSpeed", 0.0),
        "floorIntensity": eff.get("floorIntensity", 1.55),
        "floorColor": eff.get("floorColor", eff["lightColor"]),
    }
    meta_path = os.path.join(OUT_DIR, f"{key}.json")
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(meta, f, ensure_ascii=False, indent=2)
        f.write("\n")

    n = len(front_samples)
    pick_idxs = [int(round(i * (n - 1) / 5.0)) for i in range(6)]
    row_imgs = []
    for pi in pick_idxs:
        tile = Image.new("RGBA", (tw, th), (16, 24, 32, 255))
        if back_samples:
            tile.alpha_composite(back_samples[pi])
        tile.alpha_composite(front_samples[pi])
        row_imgs.append(tile.resize((160, 160), Image.Resampling.NEAREST))
    qa_rows.append((key, row_imgs))
    print(f"[PackBlenderVfx] Packed {key}: {cols}x{rows}@{tw}x{th} back={has_back} floor={meta['floorDecal'] or 'none'} curve={meta['lightCurve']}")

qa_dir = os.path.abspath("project-hub/vfx_prod/bake_qa")
os.makedirs(qa_dir, exist_ok=True)
qa_w = 180 + 6 * 164
qa_h = max(1, len(qa_rows)) * 168 + 16
qa_img = Image.new("RGB", (qa_w, qa_h), (12, 16, 22))
draw = ImageDraw.Draw(qa_img)
for r_idx, (key, imgs) in enumerate(qa_rows):
    y = 8 + r_idx * 168
    draw.text((10, y + 70), key, fill=(255, 224, 130))
    for c_idx, tile in enumerate(imgs):
        qa_img.paste(tile.convert("RGB"), (180 + c_idx * 164, y))
qa_out = os.path.join(qa_dir, QA_NAME)
qa_img.save(qa_out)
print("[PackBlenderVfx] Saved QA sheet:", qa_out)

temp_root = manifest.get("tempRoot")
if temp_root and os.path.isdir(temp_root):
    shutil.rmtree(temp_root, ignore_errors=True)
if os.path.exists(manifest_path):
    os.remove(manifest_path)
print("[PackBlenderVfx] Done.")
