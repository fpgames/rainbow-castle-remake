#!/usr/bin/env node
/**
 * Rainbow Castle Remake (T-010b) — Set A: PixelFX -> Unity 6 URP HD-2D Flipbook Baker
 *
 * Uses patch-gg/pixelfx (MIT License, vendored in tools/vendor/pixelfx) to bake
 * crisp, dual-pass (Base Color + Pure Additive HDR Glow) and properly layered
 * (Wrap Back+Front vs Direct-Impact Front) pixel sprite sheets + runtime metadata JSON into:
 *   unity/Assets/Resources/VFX/Flipbooks/
 *
 * Layering fix:
 * - Direct strikes/impacts/bolts/explosions/meteors/beams ("front") composite all layers into Front
 *   so 80-92% of the spell is never occluded behind the target combatant.
 * - Wrap-around spells/auras ("wrap") split cleanly into Back (behind body, strictly y <= feet)
 *   and Front (in front of body + any ground skirt y > feet so nothing clips under the 3D floor).
 *
 * Run: node tools/bake_pixelfx_vfx.mjs
 */

import { mkdirSync, writeFileSync, rmSync, existsSync } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";
import { loadEffect, edgeFade } from "./vendor/pixelfx/tools/lib/fxlib.mjs";
import { encodePNG } from "./vendor/pixelfx/tools/lib/png.mjs";
import { createFrame, clearFrame, createFx, actTiming } from "./vendor/pixelfx/src/core/index.js";

const __dirname = dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = join(__dirname, "..");
const OUT_DIR = join(REPO_ROOT, "unity", "Assets", "Resources", "VFX", "Flipbooks");

const EFFECTS = [
  {
    key: "slash",
    id: "melee/sword-slash",
    layerMode: "front",
    sampleFps: 24,
    playbackFps: 26,
    maxDur: 0.75,
    worldHeight: 1.22,
    targetFitStrength: 0.65,
    minFitScale: 0.75,
    maxFitScale: 1.65,
    anchorMode: "center",
    lightColor: [0.65, 0.88, 1.0],
    lightIntensity: 4.5,
    hdrGlowBoost: 2.3,
    defaultFlipX: true,
    sparkCount: 9,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.0,
    sparkSpeedMax: 4.6,
    sparkShape: "Sphere",
    options: { palette: ["#102048", "#1d428a", "#3a7bd5", "#7ec8ff", "#d4f2ff", "#ffffff", "#fff8d6"] },
  },
  {
    key: "double_slash",
    id: "melee/double-slash",
    layerMode: "front",
    sampleFps: 24,
    playbackFps: 26,
    maxDur: 0.80,
    worldHeight: 1.42,
    targetFitStrength: 0.65,
    minFitScale: 0.75,
    maxFitScale: 1.65,
    anchorMode: "center",
    lightColor: [0.55, 0.85, 1.0],
    lightIntensity: 5.5,
    hdrGlowBoost: 2.5,
    defaultFlipX: true,
    sparkCount: 9,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.0,
    sparkSpeedMax: 4.6,
    sparkShape: "Sphere",
  },
  {
    key: "crit_slash",
    id: "impacts/crit-hit",
    layerMode: "front",
    sampleFps: 24,
    playbackFps: 24,
    maxDur: 0.88,
    worldHeight: 1.48,
    targetFitStrength: 0.65,
    minFitScale: 0.78,
    maxFitScale: 1.68,
    anchorMode: "center",
    lightColor: [1.0, 0.84, 0.28],
    lightIntensity: 8.5,
    hdrGlowBoost: 2.8,
    defaultFlipX: false,
    sparkCount: 16,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.2,
    sparkSpeedMax: 5.0,
    sparkShape: "Sphere",
  },
  {
    key: "hit_spark",
    id: "impacts/hit-spark",
    layerMode: "front",
    sampleFps: 24,
    playbackFps: 24,
    maxDur: 0.50,
    worldHeight: 1.20,
    targetFitStrength: 0.65,
    minFitScale: 0.75,
    maxFitScale: 1.65,
    anchorMode: "center",
    lightColor: [1.0, 0.82, 0.42],
    lightIntensity: 4.2,
    hdrGlowBoost: 2.3,
    defaultFlipX: false,
    sparkCount: 9,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.0,
    sparkSpeedMax: 4.6,
    sparkShape: "Sphere",
  },
  {
    key: "fire",
    id: "fire/flame-pillar",
    layerMode: "wrap",
    sampleFps: 18,
    playbackFps: 26,
    maxDur: 2.20,
    worldHeight: 1.68,
    targetFitStrength: 0.60,
    minFitScale: 0.76,
    maxFitScale: 1.60,
    anchorMode: "feet",
    lightColor: [1.0, 0.45, 0.12],
    lightIntensity: 9.0,
    hdrGlowBoost: 2.6,
    defaultFlipX: false,
    sparkCount: 12,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.0,
    sparkSpeedMax: 4.6,
    sparkShape: "Sphere",
  },
  {
    key: "fire_ring",
    id: "fire/fire-ring",
    layerMode: "wrap",
    sampleFps: 18,
    playbackFps: 26,
    maxDur: 1.85,
    worldHeight: 1.25,
    targetFitStrength: 0.80,
    minFitScale: 0.74,
    maxFitScale: 1.75,
    anchorMode: "feet",
    lightColor: [1.0, 0.48, 0.14],
    lightIntensity: 8.0,
    hdrGlowBoost: 2.5,
    defaultFlipX: false,
    sparkCount: 10,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.0,
    sparkSpeedMax: 4.6,
    sparkShape: "Circle",
  },
  {
    key: "meteor",
    id: "fire/meteor",
    layerMode: "front",
    sampleFps: 16,
    playbackFps: 24,
    maxDur: 2.40,
    worldHeight: 2.05,
    targetFitStrength: 0.38,
    minFitScale: 0.85,
    maxFitScale: 1.45,
    anchorMode: "feet",
    lightColor: [1.0, 0.38, 0.10],
    lightIntensity: 10.5,
    hdrGlowBoost: 2.8,
    defaultFlipX: false,
    sparkCount: 18,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.4,
    sparkSpeedMax: 5.2,
    sparkShape: "Sphere",
  },
  {
    key: "dark_fire",
    id: "shadow/shadow-flames",
    layerMode: "wrap",
    sampleFps: 18,
    playbackFps: 22,
    maxDur: 1.80,
    worldHeight: 1.90,
    targetFitStrength: 0.62,
    minFitScale: 0.76,
    maxFitScale: 1.62,
    anchorMode: "feet",
    lightColor: [0.76, 0.25, 1.0],
    lightIntensity: 7.5,
    hdrGlowBoost: 2.6,
    defaultFlipX: false,
    sparkCount: 10,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.0,
    sparkSpeedMax: 4.6,
    sparkShape: "Sphere",
  },
  {
    key: "explosion",
    id: "explosions/small-explosion",
    layerMode: "front",
    sampleFps: 16,
    playbackFps: 24,
    maxDur: 2.10,
    worldHeight: 1.75,
    targetFitStrength: 0.58,
    minFitScale: 0.78,
    maxFitScale: 1.58,
    anchorMode: "feet",
    lightColor: [1.0, 0.58, 0.18],
    lightIntensity: 9.5,
    hdrGlowBoost: 2.7,
    defaultFlipX: false,
    sparkCount: 16,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.2,
    sparkSpeedMax: 5.0,
    sparkShape: "Sphere",
  },
  {
    key: "storm",
    id: "nature/tornado",
    layerMode: "wrap",
    sampleFps: 18,
    playbackFps: 22,
    maxDur: 1.65,
    worldHeight: 1.62,
    targetFitStrength: 0.60,
    minFitScale: 0.76,
    maxFitScale: 1.60,
    anchorMode: "feet",
    lightColor: [0.42, 0.94, 0.82],
    lightIntensity: 6.2,
    hdrGlowBoost: 2.1,
    defaultFlipX: false,
    sparkCount: 10,
    sparkGravity: -0.25,
    sparkSpeedMin: 1.8,
    sparkSpeedMax: 4.2,
    sparkShape: "Circle",
  },
  {
    key: "ice",
    id: "ice/frost-nova",
    layerMode: "front",
    sampleFps: 18,
    playbackFps: 24,
    maxDur: 1.90,
    worldHeight: 1.58,
    targetFitStrength: 0.65,
    minFitScale: 0.76,
    maxFitScale: 1.65,
    anchorMode: "feet",
    lightColor: [0.35, 0.85, 1.0],
    lightIntensity: 7.5,
    hdrGlowBoost: 2.5,
    defaultFlipX: false,
    sparkCount: 12,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.0,
    sparkSpeedMax: 4.6,
    sparkShape: "Sphere",
  },
  {
    key: "thunder",
    id: "lightning/lightning-strike",
    layerMode: "front",
    sampleFps: 20,
    playbackFps: 26,
    maxDur: 1.75,
    worldHeight: 1.98,
    targetFitStrength: 0.38,
    minFitScale: 0.85,
    maxFitScale: 1.45,
    anchorMode: "feet",
    lightColor: [0.85, 0.92, 1.0],
    lightIntensity: 10.5,
    hdrGlowBoost: 3.0,
    defaultFlipX: false,
    sparkCount: 16,
    sparkGravity: 0.80,
    sparkSpeedMin: 2.4,
    sparkSpeedMax: 5.2,
    sparkShape: "Sphere",
  },
  {
    key: "holy",
    id: "holy/holy-pillar",
    layerMode: "front",
    sampleFps: 18,
    playbackFps: 24,
    maxDur: 1.90,
    worldHeight: 1.72,
    targetFitStrength: 0.75,
    minFitScale: 0.74,
    maxFitScale: 1.70,
    anchorMode: "feet",
    lightColor: [1.0, 0.94, 0.58],
    lightIntensity: 9.0,
    hdrGlowBoost: 2.7,
    defaultFlipX: false,
    sparkCount: 12,
    sparkGravity: -0.35,
    sparkSpeedMin: 1.5,
    sparkSpeedMax: 3.4,
    sparkShape: "Circle",
  },
  {
    key: "dark",
    id: "shadow/dark-explosion",
    layerMode: "front",
    sampleFps: 18,
    playbackFps: 24,
    maxDur: 1.85,
    worldHeight: 1.85,
    targetFitStrength: 0.58,
    minFitScale: 0.78,
    maxFitScale: 1.60,
    anchorMode: "feet",
    lightColor: [0.68, 0.24, 1.0],
    lightIntensity: 8.2,
    hdrGlowBoost: 2.6,
    defaultFlipX: false,
    sparkCount: 12,
    sparkGravity: 1.15,
    sparkSpeedMin: 2.0,
    sparkSpeedMax: 4.6,
    sparkShape: "Sphere",
  },
  {
    key: "heal",
    id: "holy/heal",
    layerMode: "wrap",
    sampleFps: 20,
    playbackFps: 22,
    maxDur: 1.80,
    worldHeight: 1.72,
    targetFitStrength: 0.85,
    minFitScale: 0.75,
    maxFitScale: 1.75,
    anchorMode: "feet",
    lightColor: [0.35, 1.0, 0.62],
    lightIntensity: 6.5,
    hdrGlowBoost: 2.4,
    defaultFlipX: false,
    sparkCount: 10,
    sparkGravity: -0.35,
    sparkSpeedMin: 1.1,
    sparkSpeedMax: 2.2,
    sparkShape: "Circle",
    options: { palette: ["#0c3b28", "#166b43", "#24a864", "#4ce08a", "#8dffb8", "#c8ffdc", "#ecfff2", "#ffffff"] },
  },
  {
    key: "defend",
    id: "holy/divine-shield",
    layerMode: "wrap",
    sampleFps: 20,
    playbackFps: 22,
    maxDur: 1.60,
    worldHeight: 1.38,
    targetFitStrength: 0.85,
    minFitScale: 0.75,
    maxFitScale: 1.75,
    anchorMode: "feet",
    lightColor: [0.42, 0.84, 1.0],
    lightIntensity: 6.0,
    hdrGlowBoost: 2.3,
    defaultFlipX: false,
    sparkCount: 9,
    sparkGravity: -0.20,
    sparkSpeedMin: 1.4,
    sparkSpeedMax: 3.0,
    sparkShape: "Circle",
    options: { palette: ["#102658", "#1d4696", "#3174d6", "#58a8ff", "#98d4ff", "#d4efff", "#f0f9ff", "#ffffff"] },
  },
  {
    key: "buff_atk",
    id: "status/rage",
    layerMode: "wrap",
    sampleFps: 20,
    playbackFps: 22,
    maxDur: 1.50,
    worldHeight: 1.32,
    targetFitStrength: 0.82,
    minFitScale: 0.76,
    maxFitScale: 1.72,
    anchorMode: "feet",
    lightColor: [1.0, 0.36, 0.18],
    lightIntensity: 7.2,
    hdrGlowBoost: 2.5,
    defaultFlipX: false,
    sparkCount: 12,
    sparkGravity: -0.45,
    sparkSpeedMin: 1.4,
    sparkSpeedMax: 3.2,
    sparkShape: "Circle",
  },
  {
    key: "thunder_slash",
    id: "melee/heavy-cleave",
    layerMode: "front",
    sampleFps: 24,
    playbackFps: 26,
    maxDur: 0.85,
    worldHeight: 1.55,
    targetFitStrength: 0.65,
    minFitScale: 0.78,
    maxFitScale: 1.65,
    anchorMode: "center",
    lightColor: [0.55, 0.88, 1.0],
    lightIntensity: 8.8,
    hdrGlowBoost: 2.8,
    defaultFlipX: true,
    sparkCount: 16,
    sparkGravity: 0.90,
    sparkSpeedMin: 2.4,
    sparkSpeedMax: 5.4,
    sparkShape: "Sphere",
    options: { palette: ["#0e1f4d", "#1b45a8", "#3580ff", "#6bd4ff", "#c4f4ff", "#fff5a8", "#ffffff"] },
  },
];

function bufferColorToRgba(u32, w, h) {
  const out = new Uint8ClampedArray(w * h * 4);
  let nonZero = 0;
  for (let i = 0; i < w * h; i++) {
    const c = u32[i];
    const a = c >>> 24;
    if (a === 0) continue;
    nonZero++;
    const j = i * 4;
    out[j] = c & 255;
    out[j + 1] = (c >>> 8) & 255;
    out[j + 2] = (c >>> 16) & 255;
    out[j + 3] = a;
  }
  return { rgba: out, nonZero };
}

function bufferLightToRgba(u32, w, h) {
  const out = new Uint8ClampedArray(w * h * 4);
  let nonZero = 0;
  for (let i = 0; i < w * h; i++) {
    const l = u32[i] & 0xffffff;
    if (l === 0) continue;
    const r = l & 255;
    const g = (l >>> 8) & 255;
    const b = (l >>> 16) & 255;
    const a = Math.max(r, g, b);
    if (a === 0) continue;
    nonZero++;
    const j = i * 4;
    out[j] = r;
    out[j + 1] = g;
    out[j + 2] = b;
    out[j + 3] = a;
  }
  return { rgba: out, nonZero };
}

function alphaOverPixel(dst, src, off) {
  const sa = src[off + 3];
  if (sa === 0) return;
  const da = dst[off + 3];
  if (da === 0 || sa === 255) {
    dst[off] = src[off];
    dst[off + 1] = src[off + 1];
    dst[off + 2] = src[off + 2];
    dst[off + 3] = sa;
    return;
  }
  const sA = sa / 255;
  const dA = da / 255;
  const outA = sA + dA * (1 - sA);
  if (outA <= 0) return;
  dst[off] = Math.round((src[off] * sA + dst[off] * dA * (1 - sA)) / outA);
  dst[off + 1] = Math.round((src[off + 1] * sA + dst[off + 1] * dA * (1 - sA)) / outA);
  dst[off + 2] = Math.round((src[off + 2] * sA + dst[off + 2] * dA * (1 - sA)) / outA);
  dst[off + 3] = Math.round(outA * 255);
}

function additivePixel(dst, src, off) {
  const sa = src[off + 3];
  if (sa === 0) return;
  dst[off] = Math.min(255, dst[off] + src[off]);
  dst[off + 1] = Math.min(255, dst[off + 1] + src[off + 1]);
  dst[off + 2] = Math.min(255, dst[off + 2] + src[off + 2]);
  dst[off + 3] = Math.max(dst[off], dst[off + 1], dst[off + 2]);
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

async function bakeAll() {
  mkdirSync(OUT_DIR, { recursive: true });
  console.log(`Baking ${EFFECTS.length} Set-A (pixelfx) battle VFX into ${OUT_DIR}...`);

  for (const cfg of EFFECTS) {
    const fx = await loadEffect(cfg.id);
    const m = fx.meta;
    const [W, H] = m.size;
    const [OX, OY] = m.origin;
    const dur = Math.min(m.duration, cfg.maxDur ?? m.duration);
    const trimmed = dur < m.duration - 0.05;
    const fps = cfg.sampleFps ?? 20;
    const n = Math.max(2, Math.round(dur * fps) + (m.loop ? 0 : 1));
    const frontOnly = cfg.layerMode === "front";
    const feetLineY = Math.round(OY);

    const inst = createFx(fx.mod, {
      x: OX,
      y: OY,
      seed: 42,
      ...(cfg.options ?? {}),
    });

    const fFront = createFrame(W, H, 0, 0);
    const fBack = createFrame(W, H, 0, 0);

    const frontColorFrames = [];
    const frontGlowFrames = [];
    const backColorFrames = [];
    const backGlowFrames = [];
    let totalBackPixels = 0;
    let totalFrontGlow = 0;
    let totalBackGlow = 0;

    for (let i = 0; i < n; i++) {
      if (i > 0) inst.update(1 / fps);
      clearFrame(fFront);
      clearFrame(fBack);

      if (frontOnly) {
        // Composite back then front into the Front layer so direct strikes/bolts/explosions
        // NEVER get 80-92% occluded behind the target combatant!
        inst.draw(fFront, "back");
        inst.draw(fFront, "front");
        edgeFade(fFront, 6);

        const fc = bufferColorToRgba(fFront.color, W, H);
        const fg = bufferLightToRgba(fFront.light, W, H);
        totalFrontGlow += fg.nonZero;
        frontColorFrames.push(fc.rgba);
        frontGlowFrames.push(fg.rgba);
      } else {
        // True wrap-around spell: keep Back behind the body, but promote any pixel strictly below
        // the feet line (y > OY) to Front so ground rings never hide behind heels or clip the 3D floor!
        inst.draw(fBack, "back");
        inst.draw(fFront, "front");
        edgeFade(fBack, 6);
        edgeFade(fFront, 6);

        const fc = bufferColorToRgba(fFront.color, W, H);
        const fg = bufferLightToRgba(fFront.light, W, H);
        const bc = bufferColorToRgba(fBack.color, W, H);
        const bg = bufferLightToRgba(fBack.light, W, H);

        if (cfg.anchorMode === "feet") {
          for (let y = feetLineY + 1; y < H; y++) {
            for (let x = 0; x < W; x++) {
              const off = (y * W + x) * 4;
              if (bc.rgba[off + 3] > 0) {
                // Move below-feet back pixel behind existing front pixel -> composite front over promoted back
                const savedR = fc.rgba[off], savedG = fc.rgba[off + 1], savedB = fc.rgba[off + 2], savedA = fc.rgba[off + 3];
                fc.rgba[off] = bc.rgba[off];
                fc.rgba[off + 1] = bc.rgba[off + 1];
                fc.rgba[off + 2] = bc.rgba[off + 2];
                fc.rgba[off + 3] = bc.rgba[off + 3];
                if (savedA > 0) {
                  const sA = savedA / 255, dA = bc.rgba[off + 3] / 255;
                  const outA = sA + dA * (1 - sA);
                  fc.rgba[off] = Math.round((savedR * sA + bc.rgba[off] * dA * (1 - sA)) / outA);
                  fc.rgba[off + 1] = Math.round((savedG * sA + bc.rgba[off + 1] * dA * (1 - sA)) / outA);
                  fc.rgba[off + 2] = Math.round((savedB * sA + bc.rgba[off + 2] * dA * (1 - sA)) / outA);
                  fc.rgba[off + 3] = Math.round(outA * 255);
                }
                bc.rgba[off] = bc.rgba[off + 1] = bc.rgba[off + 2] = bc.rgba[off + 3] = 0;
              }
              if (bg.rgba[off + 3] > 0) {
                additivePixel(fg.rgba, bg.rgba, off);
                bg.rgba[off] = bg.rgba[off + 1] = bg.rgba[off + 2] = bg.rgba[off + 3] = 0;
              }
            }
          }
        }

        let bNonZero = 0, bgNonZero = 0, fgNonZero = 0;
        for (let p = 3; p < bc.rgba.length; p += 4) if (bc.rgba[p] > 0) bNonZero++;
        for (let p = 3; p < bg.rgba.length; p += 4) if (bg.rgba[p] > 0) bgNonZero++;
        for (let p = 3; p < fg.rgba.length; p += 4) if (fg.rgba[p] > 0) fgNonZero++;
        totalBackPixels += bNonZero + bgNonZero;
        totalBackGlow += bgNonZero;
        totalFrontGlow += fgNonZero;

        frontColorFrames.push(fc.rgba);
        frontGlowFrames.push(fg.rgba);
        backColorFrames.push(bc.rgba);
        backGlowFrames.push(bg.rgba);
      }
    }

    if (trimmed && !m.loop) {
      const fadeFrames = Math.min(5, Math.floor(n * 0.16));
      applyFadeOutTail(frontColorFrames, fadeFrames);
      applyFadeOutTail(frontGlowFrames, fadeFrames);
      if (!frontOnly) {
        applyFadeOutTail(backColorFrames, fadeFrames);
        applyFadeOutTail(backGlowFrames, fadeFrames);
      }
    }

    const hasBack = !frontOnly && totalBackPixels > 32;
    const hasGlow = totalFrontGlow > 16;
    const hasBackGlow = hasBack && totalBackGlow > 16;

    const frontSheet = packGrid(frontColorFrames, W, H);
    writeFileSync(join(OUT_DIR, `${cfg.key}.png`), frontSheet.png);

    if (hasGlow) {
      const glowSheet = packGrid(frontGlowFrames, W, H);
      writeFileSync(join(OUT_DIR, `${cfg.key}_glow.png`), glowSheet.png);
    } else {
      removeIfExists(join(OUT_DIR, `${cfg.key}_glow.png`));
      removeIfExists(join(OUT_DIR, `${cfg.key}_glow.png.meta`));
    }
    if (hasBack) {
      const backSheet = packGrid(backColorFrames, W, H);
      writeFileSync(join(OUT_DIR, `${cfg.key}_back.png`), backSheet.png);
    } else {
      removeIfExists(join(OUT_DIR, `${cfg.key}_back.png`));
      removeIfExists(join(OUT_DIR, `${cfg.key}_back.png.meta`));
    }
    if (hasBackGlow) {
      const backGlowSheet = packGrid(backGlowFrames, W, H);
      writeFileSync(join(OUT_DIR, `${cfg.key}_back_glow.png`), backGlowSheet.png);
    } else {
      removeIfExists(join(OUT_DIR, `${cfg.key}_back_glow.png`));
      removeIfExists(join(OUT_DIR, `${cfg.key}_back_glow.png.meta`));
    }

    const act = fx.mod.act ? actTiming(fx.mod) : null;
    const firstHit = act?.hits?.length ? act.hits[0] : null;

    let px = OX / W;
    let py = OY / H;
    if (cfg.anchorMode === "center") {
      let minX = W, minY = H, maxX = 0, maxY = 0;
      for (const rgba of frontColorFrames) {
        for (let y = 0; y < H; y++) {
          for (let x = 0; x < W; x++) {
            if (rgba[(y * W + x) * 4 + 3] > 20) {
              if (x < minX) minX = x;
              if (x > maxX) maxX = x;
              if (y < minY) minY = y;
              if (y > maxY) maxY = y;
            }
          }
        }
      }
      if (maxX > minX && maxY > minY) {
        px = (minX + maxX) * 0.5 / W;
        py = (minY + maxY) * 0.5 / H;
      }
    }

    const runtimeMeta = {
      key: cfg.key,
      pack: "pixelfx",
      sourceId: cfg.id,
      layerMode: cfg.layerMode,
      license: "MIT (patch-gg/pixelfx)",
      fps: cfg.playbackFps ?? fps,
      sampleFps: fps,
      loop: !!m.loop,
      frames: n,
      columns: frontSheet.cols,
      rows: frontSheet.rows,
      frameW: W,
      frameH: H,
      sheetW: frontSheet.sheetW,
      sheetH: frontSheet.sheetH,
      pivotX: Number(px.toFixed(4)),
      pivotY: Number(py.toFixed(4)),
      hasBack,
      hasGlow,
      hasBackGlow,
      worldHeight: cfg.worldHeight,
      targetRefHeight: 1.0,
      targetFitStrength: cfg.targetFitStrength ?? 0.60,
      minFitScale: cfg.minFitScale ?? 0.75,
      maxFitScale: cfg.maxFitScale ?? 1.65,
      anchorMode: cfg.anchorMode,
      defaultFlipX: !!cfg.defaultFlipX,
      lightColor: cfg.lightColor,
      lightIntensity: cfg.lightIntensity,
      hdrGlowBoost: cfg.hdrGlowBoost,
      hitTime: firstHit ? firstHit.t : 0.08,
      hitstop: firstHit ? Math.min(0.08, firstHit.freeze ?? 0) : 0.0,
      sparkCount: cfg.sparkCount ?? 9,
      sparkGravity: cfg.sparkGravity ?? 1.15,
      sparkSpeedMin: cfg.sparkSpeedMin ?? 2.0,
      sparkSpeedMax: cfg.sparkSpeedMax ?? 4.6,
      sparkShape: cfg.sparkShape ?? "Sphere",
    };

    writeFileSync(join(OUT_DIR, `${cfg.key}.json`), JSON.stringify(runtimeMeta, null, 2));
    console.log(
      `  [OK] ${cfg.key.padEnd(13)} (${cfg.layerMode.padEnd(5)}) <- ${cfg.id.padEnd(26)} ${n}f (${frontSheet.cols}x${frontSheet.rows}) back=${String(hasBack).padEnd(5)} glow=${hasGlow}`
    );
  }
  console.log("Set A bake complete!");
}

bakeAll().catch((e) => {
  console.error(e);
  process.exit(1);
});
