#!/usr/bin/env node
/**
 * Rainbow Castle Remake (T-010b) — Set B: Pixel VFX Codex -> Unity 6 URP HD-2D Flipbook Baker
 *
 * Uses 888wing/pixel-vfx-codex (MIT License, vendored in tools/vendor/pixel-vfx-codex) to bake
 * 3D-projected, Bayer-dithered, hue-shifted HD-2D spectacle pixel VFX sprite sheets + HDR glow
 * + true 3D depth-buffer Back/Front wrap layers into:
 *   unity/Assets/Resources/VFX/Flipbooks_Codex/
 *
 * Run: node tools/bake_codex_vfx.mjs
 */

import { mkdirSync, writeFileSync, readFileSync, rmSync, existsSync } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";
import vm from "node:vm";
import { encodePNG } from "./vendor/pixelfx/tools/lib/png.mjs";

const __dirname = dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = join(__dirname, "..");
const CODEX_ROOT = join(__dirname, "vendor", "pixel-vfx-codex");
const OUT_DIR = join(REPO_ROOT, "unity", "Assets", "Resources", "VFX", "Flipbooks_Codex");

// Load PXFX headless engine once
vm.runInThisContext(readFileSync(join(CODEX_ROOT, "engine", "pxfx.js"), "utf8"), { filename: "engine/pxfx.js" });
vm.runInThisContext(readFileSync(join(CODEX_ROOT, "engine", "kit.js"), "utf8"), { filename: "engine/kit.js" });
const PXFX = globalThis.PXFX;

const RENDER_W = 144;
const RENDER_H = 128;

/**
 * 16 curated HD-2D JRPG spectacle effects mapped 1:1 to Rainbow Castle's 16 VFX keys.
 * Every effect is rendered with transparent=true, noProps=true at 3D camera pitch ~20deg
 * matching our Unity HD-2D battle stage camera (18.88 deg).
 */
const EFFECTS = [
  {
    key: "slash",
    id: "weapon-smear",
    layerMode: "front",
    tStart: 0.28,
    tEnd: 1.55,
    frames: 20,
    playbackFps: 26,
    worldHeight: 1.48,
    targetFitStrength: 0.65,
    minFitScale: 0.78,
    maxFitScale: 1.65,
    anchorMode: "center",
    defaultFlipX: false,
    pitch: 0.30,
    yaw: 0.25,
    hue: 0,
    lightColor: [0.48, 0.86, 1.0],
    lightIntensity: 6.2,
    hdrGlowBoost: 2.6,
    sparkCount: 12,
    sparkGravity: 1.05,
    sparkSpeedMin: 2.2,
    sparkSpeedMax: 4.8,
    sparkShape: "Sphere",
  },
  {
    key: "double_slash",
    id: "dimensional-rend",
    layerMode: "front",
    tStart: 0.06,
    tEnd: 1.75,
    frames: 24,
    playbackFps: 26,
    worldHeight: 1.58,
    targetFitStrength: 0.65,
    minFitScale: 0.78,
    maxFitScale: 1.68,
    anchorMode: "center",
    defaultFlipX: false,
    pitch: 0.32,
    yaw: 0.0,
    hue: 0,
    lightColor: [0.72, 0.56, 1.0],
    lightIntensity: 7.5,
    hdrGlowBoost: 2.7,
    sparkCount: 14,
    sparkGravity: 0.9,
    sparkSpeedMin: 2.4,
    sparkSpeedMax: 5.2,
    sparkShape: "Sphere",
  },
  {
    key: "crit_slash",
    id: "astral-convergence",
    layerMode: "front",
    tStart: 0.35,
    tEnd: 2.15,
    frames: 24,
    playbackFps: 26,
    worldHeight: 1.68,
    targetFitStrength: 0.62,
    minFitScale: 0.80,
    maxFitScale: 1.65,
    anchorMode: "center",
    defaultFlipX: false,
    pitch: 0.34,
    yaw: 0.0,
    hue: 165, // shift indigo-cyan into dazzling golden-amber crit burst!
    lightColor: [1.0, 0.86, 0.32],
    lightIntensity: 9.5,
    hdrGlowBoost: 2.9,
    sparkCount: 18,
    sparkGravity: 1.0,
    sparkSpeedMin: 2.4,
    sparkSpeedMax: 5.6,
    sparkShape: "Sphere",
  },
  {
    key: "hit_spark",
    id: "energy-burst",
    layerMode: "front",
    tStart: 0.02,
    tEnd: 1.05,
    frames: 16,
    playbackFps: 26,
    worldHeight: 1.32,
    targetFitStrength: 0.65,
    minFitScale: 0.75,
    maxFitScale: 1.65,
    anchorMode: "center",
    defaultFlipX: false,
    pitch: 0.34,
    yaw: 0.0,
    hue: 140, // warm amber-gold strike flash
    lightColor: [1.0, 0.82, 0.38],
    lightIntensity: 5.5,
    hdrGlowBoost: 2.5,
    sparkCount: 10,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.0,
    sparkSpeedMax: 4.8,
    sparkShape: "Sphere",
  },
  {
    key: "fire",
    id: "fire-vortex",
    layerMode: "wrap",
    tStart: 0.25,
    tEnd: 3.45,
    frames: 30,
    playbackFps: 24,
    worldHeight: 1.85,
    targetFitStrength: 0.60,
    minFitScale: 0.78,
    maxFitScale: 1.60,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.34,
    yaw: 0.0,
    hue: 0,
    lightColor: [1.0, 0.46, 0.14],
    lightIntensity: 9.5,
    hdrGlowBoost: 2.7,
    sparkCount: 14,
    sparkGravity: -0.25,
    sparkSpeedMin: 1.8,
    sparkSpeedMax: 4.4,
    sparkShape: "Circle",
  },
  {
    key: "fire_ring",
    id: "flame-surge",
    layerMode: "wrap",
    tStart: 0.10,
    tEnd: 2.25,
    frames: 28,
    playbackFps: 24,
    worldHeight: 1.65,
    targetFitStrength: 0.72,
    minFitScale: 0.76,
    maxFitScale: 1.70,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.36,
    yaw: 0.0,
    hue: 0,
    lightColor: [1.0, 0.50, 0.15],
    lightIntensity: 8.8,
    hdrGlowBoost: 2.6,
    sparkCount: 14,
    sparkGravity: 0.85,
    sparkSpeedMin: 2.0,
    sparkSpeedMax: 4.6,
    sparkShape: "Circle",
  },
  {
    key: "meteor",
    id: "billowing-airburst",
    layerMode: "front",
    tStart: 0.02,
    tEnd: 1.85,
    frames: 30,
    playbackFps: 24,
    worldHeight: 2.25,
    targetFitStrength: 0.40,
    minFitScale: 0.86,
    maxFitScale: 1.48,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.34,
    yaw: 0.2,
    hue: 0,
    lightColor: [1.0, 0.42, 0.10],
    lightIntensity: 11.5,
    hdrGlowBoost: 2.9,
    sparkCount: 20,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.5,
    sparkSpeedMax: 5.8,
    sparkShape: "Sphere",
  },
  {
    key: "dark_fire",
    id: "burning-ground",
    layerMode: "wrap",
    tStart: 0.15,
    tEnd: 2.85,
    frames: 28,
    playbackFps: 22,
    worldHeight: 1.88,
    targetFitStrength: 0.68,
    minFitScale: 0.76,
    maxFitScale: 1.68,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.34,
    yaw: 0.0,
    hue: 265, // hellish violet-magenta abyssal flames!
    lightColor: [0.80, 0.24, 1.0],
    lightIntensity: 8.5,
    hdrGlowBoost: 2.7,
    sparkCount: 12,
    sparkGravity: -0.3,
    sparkSpeedMin: 1.6,
    sparkSpeedMax: 3.8,
    sparkShape: "Circle",
  },
  {
    key: "explosion",
    id: "fire-explosion",
    layerMode: "front",
    tStart: 0.00,
    tEnd: 1.95,
    frames: 28,
    playbackFps: 24,
    worldHeight: 1.92,
    targetFitStrength: 0.56,
    minFitScale: 0.80,
    maxFitScale: 1.58,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.34,
    yaw: 0.0,
    hue: 0,
    lightColor: [1.0, 0.60, 0.18],
    lightIntensity: 10.2,
    hdrGlowBoost: 2.8,
    sparkCount: 18,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.4,
    sparkSpeedMax: 5.4,
    sparkShape: "Sphere",
  },
  {
    key: "storm",
    id: "wind-vortex",
    layerMode: "wrap",
    tStart: 0.25,
    tEnd: 3.30,
    frames: 30,
    playbackFps: 24,
    worldHeight: 1.85,
    targetFitStrength: 0.60,
    minFitScale: 0.76,
    maxFitScale: 1.62,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.34,
    yaw: 0.0,
    hue: 0,
    lightColor: [0.38, 0.96, 0.78],
    lightIntensity: 7.2,
    hdrGlowBoost: 2.4,
    sparkCount: 14,
    sparkGravity: -0.35,
    sparkSpeedMin: 1.8,
    sparkSpeedMax: 4.4,
    sparkShape: "Circle",
  },
  {
    key: "ice",
    id: "frost-lance-rain",
    layerMode: "front",
    tStart: 0.18,
    tEnd: 2.05,
    frames: 28,
    playbackFps: 24,
    worldHeight: 1.85,
    targetFitStrength: 0.62,
    minFitScale: 0.78,
    maxFitScale: 1.62,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.34,
    yaw: 0.0,
    hue: 0,
    lightColor: [0.42, 0.88, 1.0],
    lightIntensity: 8.2,
    hdrGlowBoost: 2.7,
    sparkCount: 14,
    sparkGravity: 1.05,
    sparkSpeedMin: 2.0,
    sparkSpeedMax: 4.8,
    sparkShape: "Sphere",
  },
  {
    key: "thunder",
    id: "thunder-strike",
    layerMode: "front",
    tStart: 0.04,
    tEnd: 1.55,
    frames: 26,
    playbackFps: 26,
    worldHeight: 2.15,
    targetFitStrength: 0.40,
    minFitScale: 0.85,
    maxFitScale: 1.48,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.34,
    yaw: 0.0,
    hue: 0,
    lightColor: [0.76, 0.92, 1.0],
    lightIntensity: 11.2,
    hdrGlowBoost: 3.1,
    sparkCount: 18,
    sparkGravity: 0.85,
    sparkSpeedMin: 2.5,
    sparkSpeedMax: 5.5,
    sparkShape: "Sphere",
  },
  {
    key: "holy",
    id: "sacred-relic-descent",
    layerMode: "front",
    tStart: 0.12,
    tEnd: 3.10,
    frames: 30,
    playbackFps: 24,
    worldHeight: 2.05,
    targetFitStrength: 0.65,
    minFitScale: 0.76,
    maxFitScale: 1.62,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.36,
    yaw: 0.0,
    hue: 0,
    lightColor: [1.0, 0.92, 0.56],
    lightIntensity: 10.2,
    hdrGlowBoost: 2.9,
    sparkCount: 14,
    sparkGravity: -0.38,
    sparkSpeedMin: 1.6,
    sparkSpeedMax: 3.6,
    sparkShape: "Circle",
  },
  {
    key: "dark",
    id: "darkchain-detonation",
    layerMode: "front",
    tStart: 1.40,
    tEnd: 4.65,
    frames: 32,
    playbackFps: 24,
    worldHeight: 2.05,
    targetFitStrength: 0.58,
    minFitScale: 0.80,
    maxFitScale: 1.60,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.36,
    yaw: 0.0,
    hue: 0,
    lightColor: [0.78, 0.22, 1.0],
    lightIntensity: 9.5,
    hdrGlowBoost: 2.8,
    sparkCount: 16,
    sparkGravity: 0.95,
    sparkSpeedMin: 2.2,
    sparkSpeedMax: 5.0,
    sparkShape: "Sphere",
  },
  {
    key: "heal",
    id: "healing-field",
    layerMode: "wrap",
    tStart: 0.15,
    tEnd: 3.15,
    frames: 30,
    playbackFps: 22,
    worldHeight: 1.62,
    targetFitStrength: 0.82,
    minFitScale: 0.76,
    maxFitScale: 1.72,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.38,
    yaw: 0.0,
    hue: 0,
    lightColor: [0.36, 1.0, 0.64],
    lightIntensity: 7.5,
    hdrGlowBoost: 2.6,
    sparkCount: 12,
    sparkGravity: -0.40,
    sparkSpeedMin: 1.2,
    sparkSpeedMax: 2.4,
    sparkShape: "Circle",
  },
  {
    key: "defend",
    id: "prism-guard",
    layerMode: "wrap",
    tStart: 0.10,
    tEnd: 2.75,
    frames: 28,
    playbackFps: 22,
    worldHeight: 1.48,
    targetFitStrength: 0.84,
    minFitScale: 0.76,
    maxFitScale: 1.75,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.34,
    yaw: 0.0,
    hue: 0,
    lightColor: [0.46, 0.88, 1.0],
    lightIntensity: 7.4,
    hdrGlowBoost: 2.5,
    sparkCount: 10,
    sparkGravity: -0.25,
    sparkSpeedMin: 1.3,
    sparkSpeedMax: 2.8,
    sparkShape: "Circle",
  },
  {
    key: "buff_atk",
    id: "revival-bloom",
    layerMode: "wrap",
    tStart: 0.15,
    tEnd: 2.10,
    frames: 26,
    playbackFps: 22,
    worldHeight: 1.40,
    targetFitStrength: 0.82,
    minFitScale: 0.76,
    maxFitScale: 1.72,
    anchorMode: "feet",
    defaultFlipX: false,
    pitch: 0.34,
    yaw: 0.0,
    hue: -118, // shifts green-gold bloom into blazing crimson-gold warrior battle aura!
    lightColor: [1.0, 0.38, 0.18],
    lightIntensity: 7.5,
    hdrGlowBoost: 2.6,
    sparkCount: 12,
    sparkGravity: -0.45,
    sparkSpeedMin: 1.4,
    sparkSpeedMax: 3.2,
    sparkShape: "Circle",
  },
  {
    key: "thunder_slash",
    id: "electric-magic-arrow-strike",
    layerMode: "front",
    tStart: 0.40,
    tEnd: 2.20,
    frames: 24,
    playbackFps: 26,
    worldHeight: 1.05,
    targetFitStrength: 0.62,
    minFitScale: 0.78,
    maxFitScale: 1.65,
    anchorMode: "center",
    defaultFlipX: false,
    pitch: 0.32,
    yaw: 0.0,
    hue: 0,
    lightColor: [0.58, 0.88, 1.0],
    lightIntensity: 9.2,
    hdrGlowBoost: 2.8,
    sparkCount: 16,
    sparkGravity: 0.85,
    sparkSpeedMin: 2.4,
    sparkSpeedMax: 5.4,
    sparkShape: "Sphere",
  },
];

function cropRgba(src, srcW, x0, y0, dstW, dstH) {
  const out = new Uint8ClampedArray(dstW * dstH * 4);
  for (let y = 0; y < dstH; y++) {
    const srcOff = ((y0 + y) * srcW + x0) * 4;
    const dstOff = y * dstW * 4;
    out.set(src.subarray(srcOff, srcOff + dstW * 4), dstOff);
  }
  return out;
}

function packGrid(frameRgbas, w, h) {
  const n = frameRgbas.length;
  const cols = Math.min(n, Math.max(1, Math.ceil(Math.sqrt((n * h) / w))));
  const rows = Math.ceil(n / cols);
  const sheetW = cols * w;
  const sheetH = rows * h;
  const out = new Uint8ClampedArray(sheetW * sheetH * 4);

  for (let i = 0; i < n; i++) {
    const src = frameRgbas[i];
    const col = i % cols;
    const row = Math.floor(i / cols);
    const ox = col * w;
    const oy = row * h;
    for (let y = 0; y < h; y++) {
      const srcOff = y * w * 4;
      const dstOff = ((oy + y) * sheetW + ox) * 4;
      out.set(src.subarray(srcOff, srcOff + w * 4), dstOff);
    }
  }
  return { png: encodePNG(sheetW, sheetH, out), cols, rows, sheetW, sheetH };
}

function applyFadeOutTail(framesArr, tailFrames) {
  const n = framesArr.length;
  if (tailFrames <= 0 || n <= tailFrames) return;
  for (let i = n - tailFrames; i < n; i++) {
    const k = Math.max(0, (n - 1 - i) / tailFrames);
    const rgba = framesArr[i];
    for (let p = 0; p < rgba.length; p += 4) {
      rgba[p] = Math.round(rgba[p] * k);
      rgba[p + 1] = Math.round(rgba[p + 1] * k);
      rgba[p + 2] = Math.round(rgba[p + 2] * k);
      rgba[p + 3] = Math.round(rgba[p + 3] * k);
    }
  }
}

function removeIfExists(p) {
  if (existsSync(p)) rmSync(p, { force: true });
}

function bakeAll() {
  mkdirSync(OUT_DIR, { recursive: true });
  console.log(`Baking ${EFFECTS.length} Set-B (pixel-vfx-codex HD-2D) battle VFX into ${OUT_DIR}...`);

  for (const cfg of EFFECTS) {
    const fxPath = join(CODEX_ROOT, "fx", `${cfg.id}.js`);
    vm.runInThisContext(readFileSync(fxPath, "utf8"), { filename: `fx/${cfg.id}.js` });
    const def = PXFX.get(cfg.id);
    if (!def) throw new Error(`Missing codex effect: ${cfg.id}`);

    const view = new PXFX.View(null, RENDER_W, RENDER_H);
    view.mode = "3d";
    view.yaw = cfg.yaw ?? 0;
    view.pitch = cfg.pitch ?? 0.34;
    view.hue = cfg.hue ?? 0;
    view.transparent = true;
    view.noProps = true;
    view.tune = { gain: 1.15, dither: 0.75 };

    // Project origin (0, 0, 0) to get exact ground pivot & depth split plane
    view.camera(def);
    view.P(0, 0, 0);
    const originX = view.px;
    const originY = view.py;
    const zOrigin = view.pd;

    const frontOnly = cfg.layerMode === "front";
    const n = cfg.frames;
    const rawFront = [];
    const rawFrontGlow = [];
    const rawBack = [];
    const rawBackGlow = [];

    let minX = RENDER_W, minY = RENDER_H, maxX = 0, maxY = 0;
    let totalBackPixels = 0, totalFrontGlow = 0, totalBackGlow = 0;

    for (let fi = 0; fi < n; fi++) {
      const u = n > 1 ? fi / (n - 1) : 0;
      const t = cfg.tStart + (cfg.tEnd - cfg.tStart) * u;
      view.render(def, t);

      const fc = new Uint8ClampedArray(RENDER_W * RENDER_H * 4);
      const fg = new Uint8ClampedArray(RENDER_W * RENDER_H * 4);
      const bc = new Uint8ClampedArray(RENDER_W * RENDER_H * 4);
      const bg = new Uint8ClampedArray(RENDER_W * RENDER_H * 4);

      const pix = view.pix;
      const kind = view.kind;
      const zb = view.zb;
      const ld = view.LD;

      for (let iy = 0; iy < RENDER_H; iy++) {
        for (let ix = 0; ix < RENDER_W; ix++) {
          const i = iy * RENDER_W + ix;
          const c = pix[i];
          const a = c >>> 24;
          if (a === 0 || kind[i] === 1) continue;

          if (ix < minX) minX = ix;
          if (ix > maxX) maxX = ix;
          if (iy < minY) minY = iy;
          if (iy > maxY) maxY = iy;

          const r = c & 255;
          const g = (c >>> 8) & 255;
          const b = (c >>> 16) & 255;
          const off = i * 4;

          // Determine true 3D depth relative to target origin plane (larger pd = closer to viewer)
          const pixDepth = kind[i] === 3 && ld[i] > -1e8 ? ld[i] : zb[i];
          const isBehindBody = !frontOnly && (pixDepth < zOrigin - 0.08) && (iy <= Math.round(originY));

          // Extract pure emissive HDR glow for URP Bloom (emissive pixels + white-hot solid cores)
          const luma = 0.299 * r + 0.587 * g + 0.114 * b;
          const isEmissive = kind[i] === 3 || luma > 185;
          const glowScale = kind[i] === 3 ? (luma > 160 ? 0.92 : 0.62) : (luma > 215 ? 0.55 : 0.28);

          if (isBehindBody) {
            bc[off] = r; bc[off + 1] = g; bc[off + 2] = b; bc[off + 3] = 255;
            totalBackPixels++;
            if (isEmissive) {
              const gr = Math.round(r * glowScale), gg = Math.round(g * glowScale), gb = Math.round(b * glowScale);
              const ga = Math.max(gr, gg, gb);
              if (ga > 18) {
                bg[off] = gr; bg[off + 1] = gg; bg[off + 2] = gb; bg[off + 3] = ga;
                totalBackGlow++;
              }
            }
          } else {
            fc[off] = r; fc[off + 1] = g; fc[off + 2] = b; fc[off + 3] = 255;
            if (isEmissive) {
              const gr = Math.round(r * glowScale), gg = Math.round(g * glowScale), gb = Math.round(b * glowScale);
              const ga = Math.max(gr, gg, gb);
              if (ga > 18) {
                fg[off] = gr; fg[off + 1] = gg; fg[off + 2] = gb; fg[off + 3] = ga;
                totalFrontGlow++;
              }
            }
          }
        }
      }

      rawFront.push(fc);
      rawFrontGlow.push(fg);
      rawBack.push(bc);
      rawBackGlow.push(bg);
    }

    // Tight crop with 3px padding (even dimensions) for zero wasted space & crisp sizing
    if (maxX <= minX || maxY <= minY) {
      minX = 0; minY = 0; maxX = RENDER_W - 1; maxY = RENDER_H - 1;
    }
    const pad = 3;
    const x0 = Math.max(0, minX - pad);
    const y0 = Math.max(0, minY - pad);
    const x1 = Math.min(RENDER_W, maxX + pad + 1);
    const y1 = Math.min(RENDER_H, maxY + pad + 1);
    const cropW = Math.max(16, (x1 - x0) + ((x1 - x0) & 1));
    const cropH = Math.max(16, (y1 - y0) + ((y1 - y0) & 1));
    const safeX0 = Math.min(x0, RENDER_W - cropW);
    const safeY0 = Math.min(y0, RENDER_H - cropH);

    const frontFrames = rawFront.map((f) => cropRgba(f, RENDER_W, safeX0, safeY0, cropW, cropH));
    const frontGlowFrames = rawFrontGlow.map((f) => cropRgba(f, RENDER_W, safeX0, safeY0, cropW, cropH));
    const backFrames = rawBack.map((f) => cropRgba(f, RENDER_W, safeX0, safeY0, cropW, cropH));
    const backGlowFrames = rawBackGlow.map((f) => cropRgba(f, RENDER_W, safeX0, safeY0, cropW, cropH));

    // Smooth fade-out tail so every clip ends cleanly without snapping out
    const fadeTail = Math.min(4, Math.floor(n * 0.16));
    applyFadeOutTail(frontFrames, fadeTail);
    applyFadeOutTail(frontGlowFrames, fadeTail);
    applyFadeOutTail(backFrames, fadeTail);
    applyFadeOutTail(backGlowFrames, fadeTail);

    const hasBack = !frontOnly && totalBackPixels > 48;
    const hasGlow = totalFrontGlow > 32;
    const hasBackGlow = hasBack && totalBackGlow > 32;

    const frontSheet = packGrid(frontFrames, cropW, cropH);
    writeFileSync(join(OUT_DIR, `${cfg.key}.png`), frontSheet.png);

    if (hasGlow) {
      writeFileSync(join(OUT_DIR, `${cfg.key}_glow.png`), packGrid(frontGlowFrames, cropW, cropH).png);
    } else {
      removeIfExists(join(OUT_DIR, `${cfg.key}_glow.png`));
      removeIfExists(join(OUT_DIR, `${cfg.key}_glow.png.meta`));
    }
    if (hasBack) {
      writeFileSync(join(OUT_DIR, `${cfg.key}_back.png`), packGrid(backFrames, cropW, cropH).png);
    } else {
      removeIfExists(join(OUT_DIR, `${cfg.key}_back.png`));
      removeIfExists(join(OUT_DIR, `${cfg.key}_back.png.meta`));
    }
    if (hasBackGlow) {
      writeFileSync(join(OUT_DIR, `${cfg.key}_back_glow.png`), packGrid(backGlowFrames, cropW, cropH).png);
    } else {
      removeIfExists(join(OUT_DIR, `${cfg.key}_back_glow.png`));
      removeIfExists(join(OUT_DIR, `${cfg.key}_back_glow.png.meta`));
    }

    // Pivot relative to cropped frame
    let px = (originX - safeX0) / cropW;
    let py = (originY - safeY0) / cropH;
    if (cfg.anchorMode === "center") {
      px = 0.5;
      py = 0.5;
    } else {
      px = Math.max(0.15, Math.min(0.85, px));
      py = Math.max(0.50, Math.min(0.96, py));
    }

    const runtimeMeta = {
      key: cfg.key,
      pack: "codex",
      sourceId: cfg.id,
      layerMode: cfg.layerMode,
      license: "MIT (888wing/pixel-vfx-codex)",
      fps: cfg.playbackFps,
      sampleFps: cfg.playbackFps,
      loop: false,
      frames: n,
      columns: frontSheet.cols,
      rows: frontSheet.rows,
      frameW: cropW,
      frameH: cropH,
      sheetW: frontSheet.sheetW,
      sheetH: frontSheet.sheetH,
      pivotX: Number(px.toFixed(4)),
      pivotY: Number(py.toFixed(4)),
      hasBack,
      hasGlow,
      hasBackGlow,
      worldHeight: cfg.worldHeight,
      targetRefHeight: 1.0,
      targetFitStrength: cfg.targetFitStrength,
      minFitScale: cfg.minFitScale,
      maxFitScale: cfg.maxFitScale,
      anchorMode: cfg.anchorMode,
      defaultFlipX: !!cfg.defaultFlipX,
      lightColor: cfg.lightColor,
      lightIntensity: cfg.lightIntensity,
      hdrGlowBoost: cfg.hdrGlowBoost,
      hitTime: 0.14,
      hitstop: 0.04,
      sparkCount: cfg.sparkCount,
      sparkGravity: cfg.sparkGravity,
      sparkSpeedMin: cfg.sparkSpeedMin,
      sparkSpeedMax: cfg.sparkSpeedMax,
      sparkShape: cfg.sparkShape,
    };

    writeFileSync(join(OUT_DIR, `${cfg.key}.json`), JSON.stringify(runtimeMeta, null, 2));
    console.log(
      `  [OK] ${cfg.key.padEnd(13)} (${cfg.layerMode.padEnd(5)}) <- ${cfg.id.padEnd(22)} ${n}f ${cropW}x${cropH}px pivot=(${px.toFixed(2)},${py.toFixed(2)}) back=${String(hasBack).padEnd(5)} glow=${hasGlow}`
    );
  }
  console.log("Set B (Codex HD-2D) bake complete!");
}

bakeAll();
