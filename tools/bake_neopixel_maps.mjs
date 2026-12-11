#!/usr/bin/env node
/**
 * Offline NeoPixel Normal + Micro-Specular Map Baker for 《彩虹城堡1》HD-2D
 *
 * Outputs uncompressed linear RGBA PNGs to:
 *   unity/Assets/Resources/NeoPixelNormals/<relPath>_nrm.png
 *
 * Channel packing (exact lossless RGBA, no DXT5nm swizzle):
 *   R = Tangent Normal X  (0..255 -> -1..+1, +X = right)
 *   G = Tangent Normal Y  (0..255 -> -1..+1, +Y = up in Unity UV space)
 *   B = Tangent Normal Z  (0..255 -> -1..+1, +Z = out toward viewer/up)
 *   A = Micro-Specular & Rim Material Mask (0..255)
 *
 * Frame-aware: walking sprite sheets & 32x32 tilesets compute gradients strictly
 * within each individual frame/tile boundary so adjacent frames never bleed!
 */
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const ROOT = path.resolve(__dirname, '..');
const require = createRequire(import.meta.url);
const I = require(path.join(ROOT, 'plugins', 'pixel-hd', 'src', 'image.js'));

const RES_DIR = path.join(ROOT, 'unity', 'Assets', 'Resources');
const OUT_ROOT = path.join(RES_DIR, 'NeoPixelNormals');

function ensureDir(dir) {
  fs.mkdirSync(dir, { recursive: true });
}

function luma(r, g, b) {
  return (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
}

function saturation(r, g, b) {
  const mx = Math.max(r, g, b);
  const mn = Math.min(r, g, b);
  return mx > 0 ? (mx - mn) / mx : 0;
}

/**
 * Exact 2D Euclidean Distance Transform from transparent pixels (alpha < 128)
 * inside a single rectangular frame [x0, x0+fw) x [y0, y0+fh).
 * Uses 2-pass Chamfer/Meijster parabolic envelope in O(fw * fh).
 */
function computeFrameSdf(src, x0, y0, fw, fh) {
  const INF = 1e9;
  const g = new Float32Array(fw * fh);

  // Pass 1: vertical squared distance to nearest transparent pixel or frame border
  for (let x = 0; x < fw; x++) {
    let d = 0;
    for (let y = 0; y < fh; y++) {
      const a = src.data[((y0 + y) * src.w + (x0 + x)) * 4 + 3];
      if (a < 128) {
        d = 0;
      } else {
        d = Math.min(d + 1, y + 1);
      }
      g[y * fw + x] = d;
    }
    d = 0;
    for (let y = fh - 1; y >= 0; y--) {
      const a = src.data[((y0 + y) * src.w + (x0 + x)) * 4 + 3];
      if (a < 128) {
        d = 0;
      } else {
        d = Math.min(d + 1, fh - y);
      }
      if (d < g[y * fw + x]) g[y * fw + x] = d;
    }
  }

  // Pass 2: 1D Euclidean distance transform per row on g^2
  const out = new Float32Array(fw * fh);
  const v = new Int32Array(fw);
  const z = new Float32Array(fw + 1);
  const f = new Float32Array(fw);

  for (let y = 0; y < fh; y++) {
    const rowOff = y * fw;
    for (let x = 0; x < fw; x++) {
      const gv = g[rowOff + x];
      f[x] = gv * gv;
    }
    let k = 0;
    v[0] = 0;
    z[0] = -INF;
    z[1] = INF;
    for (let q = 1; q < fw; q++) {
      let s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2 * (q - v[k]));
      while (s <= z[k]) {
        k--;
        s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2 * (q - v[k]));
      }
      k++;
      v[k] = q;
      z[k] = s;
      z[k + 1] = INF;
    }
    k = 0;
    for (let q = 0; q < fw; q++) {
      while (z[k + 1] < q) k++;
      const dx = q - v[k];
      const dist = Math.sqrt(dx * dx + f[v[k]]);
      // Also respect left/right frame edges gently
      const edgeD = Math.min(q + 1, fw - q);
      out[rowOff + q] = Math.min(dist, edgeD);
    }
  }
  return out;
}

/**
 * Bake sculptural NeoPixel normal + spec map for sprites / fighters / props.
 * Combines smooth spherical-cap silhouette pillow SDF + outline-safe luminance bevel.
 */
function bakeSpriteNormal(src, cols, rows, strength, isLargeProp = false) {
  const out = { w: src.w, h: src.h, data: Buffer.alloc(src.w * src.h * 4) };
  const fw = Math.floor(src.w / cols);
  const fh = Math.floor(src.h / rows);
  const domeR = isLargeProp
    ? Math.max(8, Math.min(26, Math.round(Math.min(fw, fh) * 0.14)))
    : Math.max(4, Math.min(12, Math.round(Math.min(fw, fh) * 0.24)));

  // Fill background with neutral flat normal (128, 128, 255, 0)
  for (let i = 0; i < src.w * src.h; i++) {
    out.data[i * 4 + 0] = 128;
    out.data[i * 4 + 1] = 128;
    out.data[i * 4 + 2] = 255;
    out.data[i * 4 + 3] = 0;
  }

  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      const x0 = c * fw;
      const y0 = r * fh;
      const sdf = computeFrameSdf(src, x0, y0, fw, fh);
      const height = new Float32Array(fw * fh);

      // Build smooth height field per frame (ignoring dark pixel outlines so black ink stays clean!)
      for (let y = 0; y < fh; y++) {
        for (let x = 0; x < fw; x++) {
          const idx = ((y0 + y) * src.w + (x0 + x)) * 4;
          const a = src.data[idx + 3];
          if (a < 128) {
            height[y * fw + x] = 0;
            continue;
          }
          const dNorm = Math.min(1.0, sdf[y * fw + x] / domeR);
          const dome = Math.sqrt(Math.max(0.0, 1.0 - (1.0 - dNorm) * (1.0 - dNorm)));
          const lum = luma(src.data[idx], src.data[idx + 1], src.data[idx + 2]);
          // Dampen dark ink outlines (<0.16) so they don't carve harsh jagged craters
          const cleanLum = lum < 0.16 ? 0.32 : lum;
          height[y * fw + x] = dome * 0.74 + cleanLum * 0.26;
        }
      }

      // One light 3x3 box pass inside opaque pixels for buttery sculptural curvature
      const smoothH = new Float32Array(fw * fh);
      for (let y = 0; y < fh; y++) {
        for (let x = 0; x < fw; x++) {
          const idx = ((y0 + y) * src.w + (x0 + x)) * 4;
          if (src.data[idx + 3] < 128) {
            smoothH[y * fw + x] = 0;
            continue;
          }
          let sum = 0;
          let wt = 0;
          for (let dy = -1; dy <= 1; dy++) {
            const yy = Math.max(0, Math.min(fh - 1, y + dy));
            for (let dx = -1; dx <= 1; dx++) {
              const xx = Math.max(0, Math.min(fw - 1, x + dx));
              const w = dx === 0 && dy === 0 ? 4 : (dx === 0 || dy === 0 ? 2 : 1);
              sum += height[yy * fw + xx] * w;
              wt += w;
            }
          }
          smoothH[y * fw + x] = sum / wt;
        }
      }

      // Compute Sobel gradient -> Unity OpenGL tangent-space normal (+X right, +Y up, +Z out)
      for (let y = 0; y < fh; y++) {
        for (let x = 0; x < fw; x++) {
          const pIdx = ((y0 + y) * src.w + (x0 + x)) * 4;
          const a = src.data[pIdx + 3];
          if (a < 16) continue;

          const sampleH = (sx, sy) => {
            const cx = Math.max(0, Math.min(fw - 1, sx));
            const cy = Math.max(0, Math.min(fh - 1, sy));
            return smoothH[cy * fw + cx];
          };

          const tl = sampleH(x - 1, y - 1);
          const tc = sampleH(x, y - 1);
          const tr = sampleH(x + 1, y - 1);
          const ml = sampleH(x - 1, y);
          const mr = sampleH(x + 1, y);
          const bl = sampleH(x - 1, y + 1);
          const bc = sampleH(x, y + 1);
          const br = sampleH(x + 1, y + 1);

          const gx = (tr + 2 * mr + br) - (tl + 2 * ml + bl);
          const gy = (bl + 2 * bc + br) - (tl + 2 * tc + tr);

          let nx = -gx * strength;
          let ny = gy * strength; // +Y up: downward height increase => top surface faces UP (+Y)
          let nz = 1.0;
          const len = Math.hypot(nx, ny, nz) || 1.0;
          nx /= len;
          ny /= len;
          nz /= len;

          const rr = src.data[pIdx];
          const gg = src.data[pIdx + 1];
          const bb = src.data[pIdx + 2];
          const lum = luma(rr, gg, bb);
          const sat = saturation(rr, gg, bb);
          // Armor/gold/crystal/bright highlights carry stronger rim & micro-spec response
          let spec = Math.max(0.08, Math.min(0.96, (lum - 0.14) * 1.15 + sat * 0.22));
          if (lum < 0.14) spec = 0.05;

          out.data[pIdx + 0] = Math.max(0, Math.min(255, Math.round((nx * 0.5 + 0.5) * 255)));
          out.data[pIdx + 1] = Math.max(0, Math.min(255, Math.round((ny * 0.5 + 0.5) * 255)));
          out.data[pIdx + 2] = Math.max(0, Math.min(255, Math.round((nz * 0.5 + 0.5) * 255)));
          out.data[pIdx + 3] = Math.max(0, Math.min(255, Math.round(spec * 255)));
        }
      }
    }
  }
  return out;
}

/**
 * Bake micro-relief normal + specular mask for tilesets (per-tile clamped)
 * or seamless BattleArt environment surfaces (periodic wrap-around).
 */
function bakeSurfaceNormal(src, tileSize, strength, isSeamless) {
  const out = { w: src.w, h: src.h, data: Buffer.alloc(src.w * src.h * 4) };
  const lumBuf = new Float32Array(src.w * src.h);
  for (let i = 0; i < src.w * src.h; i++) {
    lumBuf[i] = luma(src.data[i * 4], src.data[i * 4 + 1], src.data[i * 4 + 2]);
  }

  // Light 3x3 smoothing pass to prevent high-frequency pixel chatter on 1024+ surfaces
  const smooth = new Float32Array(src.w * src.h);
  const sampleRaw = (x, y, tx0, ty0, tw, th) => {
    if (isSeamless) {
      const wx = ((x % src.w) + src.w) % src.w;
      const wy = ((y % src.h) + src.h) % src.h;
      return lumBuf[wy * src.w + wx];
    }
    const cx = Math.max(tx0, Math.min(tx0 + tw - 1, x));
    const cy = Math.max(ty0, Math.min(ty0 + th - 1, y));
    return lumBuf[cy * src.w + cx];
  };

  for (let y = 0; y < src.h; y++) {
    const ty0 = tileSize > 0 ? Math.floor(y / tileSize) * tileSize : 0;
    const th = tileSize > 0 ? Math.min(tileSize, src.h - ty0) : src.h;
    for (let x = 0; x < src.w; x++) {
      const tx0 = tileSize > 0 ? Math.floor(x / tileSize) * tileSize : 0;
      const tw = tileSize > 0 ? Math.min(tileSize, src.w - tx0) : src.w;
      let sum = 0;
      let wt = 0;
      for (let dy = -1; dy <= 1; dy++) {
        for (let dx = -1; dx <= 1; dx++) {
          const w = dx === 0 && dy === 0 ? 4 : (dx === 0 || dy === 0 ? 2 : 1);
          sum += sampleRaw(x + dx, y + dy, tx0, ty0, tw, th) * w;
          wt += w;
        }
      }
      smooth[y * src.w + x] = sum / wt;
    }
  }

  const sampleS = (x, y, tx0, ty0, tw, th) => {
    if (isSeamless) {
      const wx = ((x % src.w) + src.w) % src.w;
      const wy = ((y % src.h) + src.h) % src.h;
      return smooth[wy * src.w + wx];
    }
    const cx = Math.max(tx0, Math.min(tx0 + tw - 1, x));
    const cy = Math.max(ty0, Math.min(ty0 + th - 1, y));
    return smooth[cy * src.w + cx];
  };

  for (let y = 0; y < src.h; y++) {
    const ty0 = tileSize > 0 ? Math.floor(y / tileSize) * tileSize : 0;
    const th = tileSize > 0 ? Math.min(tileSize, src.h - ty0) : src.h;
    for (let x = 0; x < src.w; x++) {
      const tx0 = tileSize > 0 ? Math.floor(x / tileSize) * tileSize : 0;
      const tw = tileSize > 0 ? Math.min(tileSize, src.w - tx0) : src.w;

      const tl = sampleS(x - 1, y - 1, tx0, ty0, tw, th);
      const tc = sampleS(x, y - 1, tx0, ty0, tw, th);
      const tr = sampleS(x + 1, y - 1, tx0, ty0, tw, th);
      const ml = sampleS(x - 1, y, tx0, ty0, tw, th);
      const mr = sampleS(x + 1, y, tx0, ty0, tw, th);
      const bl = sampleS(x - 1, y + 1, tx0, ty0, tw, th);
      const bc = sampleS(x, y + 1, tx0, ty0, tw, th);
      const br = sampleS(x + 1, y + 1, tx0, ty0, tw, th);

      const gx = (tr + 2 * mr + br) - (tl + 2 * ml + bl);
      const gy = (bl + 2 * bc + br) - (tl + 2 * tc + tr);

      let nx = -gx * strength;
      let ny = gy * strength;
      let nz = 1.0;
      const len = Math.hypot(nx, ny, nz) || 1.0;
      nx /= len;
      ny /= len;
      nz /= len;

      const pIdx = (y * src.w + x) * 4;
      const rr = src.data[pIdx];
      const gg = src.data[pIdx + 1];
      const bb = src.data[pIdx + 2];
      const lum = lumBuf[y * src.w + x];
      const edgeMag = Math.min(1.0, Math.hypot(gx, gy) * 1.4);
      // Warm gold trim & bright stone bevels carry higher micro-spec; matte green grass/moss stays low
      const isFoliage = gg > rr * 1.15 && gg > bb * 1.15;
      const isWarmGold = rr > 145 && gg > 115 && bb < 110;
      let spec = isFoliage
        ? 0.08 + lum * 0.14
        : (isWarmGold ? 0.62 + lum * 0.34 : 0.12 + Math.max(0, lum - 0.25) * 0.52 + edgeMag * 0.28);
      if (lum < 0.16) spec *= 0.25; // recessed dark mortar grout stays matte!
      spec = Math.max(0.04, Math.min(0.98, spec));

      out.data[pIdx + 0] = Math.max(0, Math.min(255, Math.round((nx * 0.5 + 0.5) * 255)));
      out.data[pIdx + 1] = Math.max(0, Math.min(255, Math.round((ny * 0.5 + 0.5) * 255)));
      out.data[pIdx + 2] = Math.max(0, Math.min(255, Math.round((nz * 0.5 + 0.5) * 255)));
      out.data[pIdx + 3] = Math.max(0, Math.min(255, Math.round(spec * 255)));
    }
  }
  return out;
}

function listPngs(dir) {
  if (!fs.existsSync(dir)) return [];
  const results = [];
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) results.push(...listPngs(full));
    else if (entry.isFile() && entry.name.toLowerCase().endsWith('.png')) results.push(full);
  }
  return results.sort();
}

// Explicit grid definitions for non-character cutscene/effect/prop sheets under HD/sprite/.
// Without this, resolveSpriteGrid() would slice single-frame artworks (castle 30, rainbow 31, clouds 39/41)
// into 16x24 character cells and bake harsh waffle-grid normal seams across them!
const SPECIAL_SPRITE_SPECS = {
  '24.png': { cols: 5, rows: 1, strength: 1.45, isLargeProp: false }, // Treasure chest / prop strip
  '30.png': { cols: 1, rows: 1, strength: 1.35, isLargeProp: true },  // Floating Rainbow Castle (single 1x1)
  '31.png': { cols: 1, rows: 1, strength: 0.20, isLargeProp: true },  // Rainbow light beam (single 1x1, soft)
  '39.png': { cols: 1, rows: 1, strength: 0.30, isLargeProp: true },  // Foreground horizon cloud (single 1x1, soft)
  '41.png': { cols: 1, rows: 1, strength: 0.30, isLargeProp: true },  // Parting cumulus cloud sea (single 1x1, soft)
  '43.png': { cols: 2, rows: 4, strength: 1.00, isLargeProp: false }, // Guardian fairy / flying gem (4*2*2)
  '44.png': { cols: 5, rows: 4, strength: 1.15, isLargeProp: false }, // War flames / effects
};

function resolveSpriteGrid(hdPath) {
  const base = path.basename(hdPath).toLowerCase();
  if (SPECIAL_SPRITE_SPECS[base]) {
    return SPECIAL_SPRITE_SPECS[base];
  }
  // Single-frame hero battle KO / fallen sprites (80x56 1x1)
  if (/^ko_\d+\.png$/i.test(base)) {
    return { cols: 1, rows: 1, strength: 1.85, isLargeProp: false };
  }
  // 8-pose hero battle action sheets (768x80 8x1, 96x80 per pose)
  if (/^battle_\d+\.png$/i.test(base)) {
    return { cols: 8, rows: 1, strength: 1.85, isLargeProp: false };
  }
  const hdBuf = fs.readFileSync(hdPath);
  const w = hdBuf.readUInt32BE(16);
  const h = hdBuf.readUInt32BE(20);
  const retroPath = path.join(RES_DIR, 'Retro', 'sprite', path.basename(hdPath));
  if (fs.existsSync(retroPath)) {
    const buf = fs.readFileSync(retroPath);
    const rw = buf.readUInt32BE(16);
    const rh = buf.readUInt32BE(20);
    const rows = Math.max(1, Math.floor(rh / 24));
    // Recognize high-craft 16x4 wide-cell hero sheets (1024x224 or 1024x256, 8f Idle + 8f Walk)
    if (rows === 4 && w === 1024 && (h === 224 || h === 256)) {
      return { cols: 16, rows: 4, strength: 1.85, isLargeProp: false };
    }
    const scale = rh > 0 ? h / rh : 2;
    // Derive columns from actual HD sheet width only when HD expanded columns beyond Retro (e.g., 4-col 128x192 Idle+Walk)
    const hdFrameW = 16 * scale;
    const cols = (Math.abs(w - rw * scale) > 1 && hdFrameW > 0.5)
      ? Math.max(1, Math.round(w / hdFrameW))
      : Math.max(1, Math.floor(rw / 16));
    return { cols, rows, strength: 1.85, isLargeProp: false };
  }
  return {
    cols: Math.max(1, Math.round(w / 32)),
    rows: Math.max(1, Math.round(h / 48)),
    strength: 1.85,
    isLargeProp: false,
  };
}

function main() {
  const targets = [
    ...listPngs(path.join(RES_DIR, 'HD')),
    ...listPngs(path.join(RES_DIR, 'BattleArt')),
  ];

  let baked = 0;
  let skipped = 0;

  for (const absPath of targets) {
    const relFromRes = path.relative(RES_DIR, absPath).replace(/\\/g, '/');
    const baseNoExt = relFromRes.replace(/\.png$/i, '');
    const fileName = path.basename(absPath).toLowerCase();

    // Sky horizons are unlit backdrops — no normal map needed
    if (fileName.includes('arena_sky_')) {
      skipped++;
      continue;
    }

    const src = I.readImage(absPath);
    let nrm;
    if (relFromRes.startsWith('HD/sprite/')) {
      const { cols, rows, strength, isLargeProp } = resolveSpriteGrid(absPath);
      nrm = bakeSpriteNormal(src, cols, rows, strength ?? 1.85, Boolean(isLargeProp));
    } else if (relFromRes.startsWith('HD/fighter/')) {
      nrm = bakeSpriteNormal(src, 1, 1, 1.95, false);
    } else if (relFromRes.startsWith('HD/props/')) {
      nrm = bakeSpriteNormal(src, 1, 1, 1.75, false);
    } else if (relFromRes.startsWith('HD/mappic/')) {
      // HD tilesets are 2x of 16x16 => 32x32 tiles!
      nrm = bakeSurfaceNormal(src, 32, 1.55, false);
    } else if (relFromRes.startsWith('BattleArt/') && fileName.includes('arena_prop_')) {
      nrm = bakeSpriteNormal(src, 1, 1, 1.65, true);
    } else if (relFromRes.startsWith('BattleArt/')) {
      // Seamless floor/wall/rock/marble textures
      nrm = bakeSurfaceNormal(src, 0, 1.75, true);
    } else {
      skipped++;
      continue;
    }

    const outPath = path.join(OUT_ROOT, `${baseNoExt}_nrm.png`);
    ensureDir(path.dirname(outPath));
    I.writePng(outPath, nrm);
    baked++;
  }

  console.log(`Baked ${baked} NeoPixel normal+spec maps -> ${OUT_ROOT} (skipped ${skipped} unlit sky backdrops)`);
}

main();
