'use strict';
// Palette locking: HD frames may only use the original colors plus derived
// in-between shades, so the remake keeps the original color scheme.
const { rgbToOklab, oklabToRgb, dist, key, hex } = require('./color');

// Count opaque colors and 4-neighbour adjacencies across the given images.
function analyze(images) {
  const counts = new Map();
  const pairs = new Map();
  for (const img of images) {
    const d = img.data;
    for (let y = 0; y < img.h; y++) {
      for (let x = 0; x < img.w; x++) {
        const i = (y * img.w + x) * 4;
        if (d[i + 3] === 0) continue;
        const k = key(d[i], d[i + 1], d[i + 2]);
        counts.set(k, (counts.get(k) || 0) + 1);
        for (const [nx, ny] of [[x + 1, y], [x, y + 1]]) {
          if (nx >= img.w || ny >= img.h) continue;
          const j = (ny * img.w + nx) * 4;
          if (d[j + 3] === 0) continue;
          const k2 = key(d[j], d[j + 1], d[j + 2]);
          if (k2 === k) continue;
          const pk = k < k2 ? `${k}:${k2}` : `${k2}:${k}`;
          pairs.set(pk, (pairs.get(pk) || 0) + 1);
        }
      }
    }
  }
  return { counts, pairs };
}

const unkey = (k) => [(k >> 16) & 0xff, (k >> 8) & 0xff, k & 0xff];

/**
 * Build the locked palette.
 * - every original color is kept ("original": true)
 * - for frequently adjacent color pairs that are moderately different, add the
 *   OKLab midpoint as a transition shade (shading ramps / anti-aliasing)
 */
function buildLockedPalette(images, opts = {}) {
  const { counts, pairs } = analyze(images);
  const minPair = opts.minPairDistance ?? 0.04;
  const maxPair = opts.maxPairDistance ?? 0.32;
  const originals = [...counts.entries()].sort((a, b) => b[1] - a[1]).map(([k, n]) => {
    const rgb = unkey(k);
    return { rgb, lab: rgbToOklab(...rgb), count: n, original: true };
  });
  const maxExtra = opts.maxExtra ?? Math.min(48, Math.max(8, originals.length));
  const extras = [];
  const sortedPairs = [...pairs.entries()].sort((a, b) => b[1] - a[1]);
  for (const [pk] of sortedPairs) {
    if (extras.length >= maxExtra) break;
    const [k1, k2] = pk.split(':').map(Number);
    const c1 = unkey(k1), c2 = unkey(k2);
    const l1 = rgbToOklab(...c1), l2 = rgbToOklab(...c2);
    const d = dist(l1, l2);
    if (d < minPair || d > maxPair) continue;
    const mid = [(l1[0] + l2[0]) / 2, (l1[1] + l2[1]) / 2, (l1[2] + l2[2]) / 2];
    const rgb = oklabToRgb(...mid);
    const lab = rgbToOklab(...rgb);
    const all = originals.concat(extras);
    if (all.some((p) => dist(p.lab, lab) < 0.02)) continue;
    extras.push({ rgb, lab, count: 0, original: false, between: [hex(c1), hex(c2)] });
  }
  // Shade variants (one darker, one lighter) of the most used colors, slightly
  // hue-shifted like hand-made pixel art ramps, so AI shading can survive locking.
  const shadeCount = opts.shadeColors ?? 16;
  const shades = [];
  for (const o of originals.slice(0, shadeCount)) {
    for (const dir of [-1, 1]) {
      const [L, a, b] = o.lab;
      const dL = dir < 0 ? -0.075 : 0.06;
      const nl = Math.max(0.05, Math.min(0.97, L + dL));
      const shift = dir < 0 ? 0.92 : 1.04; // darker shades lose a bit of chroma
      const rgb = oklabToRgb(nl, a * shift, b * shift);
      const lab = rgbToOklab(...rgb);
      const all = originals.concat(extras, shades);
      if (all.some((p) => dist(p.lab, lab) < 0.025)) continue;
      shades.push({ rgb, lab, count: 0, original: false, shadeOf: hex(o.rgb) });
    }
  }
  return originals.concat(extras, shades);
}

/**
 * Colors allowed around one base pixel: the original colors found in its
 * neighbourhood, transitions between two of them, and shades of them.
 */
function relatedIndices(palette, neighbourHexes) {
  const set = new Set(neighbourHexes);
  const out = [];
  for (let i = 0; i < palette.length; i++) {
    const p = palette[i];
    const h = hex(p.rgb);
    if (p.original && set.has(h)) out.push(i);
    else if (p.between && set.has(p.between[0]) && set.has(p.between[1])) out.push(i);
    else if (p.shadeOf && set.has(p.shadeOf)) out.push(i);
  }
  return out;
}

function toJson(palette) {
  return palette.map((p) => ({ hex: hex(p.rgb), original: p.original, count: p.count, between: p.between, shadeOf: p.shadeOf }));
}

function fromJson(list) {
  return list.map((p) => {
    const rgb = [1, 3, 5].map((i) => parseInt(p.hex.slice(i, i + 2), 16));
    return { rgb, lab: rgbToOklab(...rgb), original: p.original, count: p.count || 0, between: p.between, shadeOf: p.shadeOf };
  });
}

// Nearest palette entry in OKLab, cached per RGB.
function makeQuantizer(palette) {
  const cache = new Map();
  return function nearest(r, g, b) {
    const k = key(r, g, b);
    let hit = cache.get(k);
    if (hit !== undefined) return hit;
    const lab = rgbToOklab(r, g, b);
    let best = 0, bd = Infinity;
    for (let i = 0; i < palette.length; i++) {
      const d = dist(lab, palette[i].lab);
      if (d < bd) { bd = d; best = i; }
    }
    cache.set(k, best);
    return best;
  };
}

// Pick a flat background color that is far from every palette color (for AI references).
function pickBackground(palette) {
  const candidates = [[255, 0, 255], [0, 255, 0], [0, 255, 255], [255, 255, 0], [0, 0, 255]];
  let best = candidates[0], bd = -1;
  for (const c of candidates) {
    const lab = rgbToOklab(...c);
    const d = Math.min(...palette.map((p) => dist(p.lab, lab)));
    if (d > bd) { bd = d; best = c; }
  }
  return best;
}

module.exports = { analyze, buildLockedPalette, relatedIndices, toJson, fromJson, makeQuantizer, pickBackground };
