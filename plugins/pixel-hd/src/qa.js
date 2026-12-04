'use strict';
// Consistency checks: shrink the HD frame back to the original size and compare.
const { create, idx, scaleNearest } = require('./image');
const { rgbToOklab, dist, key } = require('./color');
const { makeQuantizer } = require('./palette');

// k x k block -> 1 pixel: opaque if at least half the block is opaque, color = most frequent.
function downscale(img, k) {
  const out = create(Math.floor(img.w / k), Math.floor(img.h / k));
  for (let y = 0; y < out.h; y++) {
    for (let x = 0; x < out.w; x++) {
      const counts = new Map();
      let opaque = 0;
      for (let yy = 0; yy < k; yy++) for (let xx = 0; xx < k; xx++) {
        const i = idx(img, x * k + xx, y * k + yy);
        if (img.data[i + 3] === 0) continue;
        opaque++;
        const c = key(img.data[i], img.data[i + 1], img.data[i + 2]);
        counts.set(c, (counts.get(c) || 0) + 1);
      }
      if (opaque * 2 < k * k) continue;
      let best = 0, bn = -1;
      for (const [c, n] of counts) if (n > bn) { bn = n; best = c; }
      const o = idx(out, x, y);
      out.data[o] = (best >> 16) & 0xff; out.data[o + 1] = (best >> 8) & 0xff; out.data[o + 2] = best & 0xff; out.data[o + 3] = 255;
    }
  }
  return out;
}

const DEFAULT_THRESHOLDS = { silhouette: 0.9, colorMatch: 0.75, colorBalance: 0.8, palette: 0.99 };

// Group near-identical original colors (one shading ramp) so moving between shades
// of the same material does not count as a color-balance change.
// Leader clustering (most used colors first) so groups cannot chain across materials.
function rampGroups(originals, threshold = 0.09) {
  const order = originals.map((_, i) => i).sort((a, b) => (originals[b].count || 0) - (originals[a].count || 0));
  const leaders = [];
  const group = new Array(originals.length);
  for (const i of order) {
    let best = -1, bd = threshold;
    for (let g = 0; g < leaders.length; g++) {
      const d = dist(originals[i].lab, originals[leaders[g]].lab);
      if (d < bd) { bd = d; best = g; }
    }
    if (best < 0) { leaders.push(i); best = leaders.length - 1; }
    group[i] = best;
  }
  return group;
}

/**
 * metrics:
 *  silhouette   - alpha IoU between shrunk HD and original (outline/proportions kept)
 *  colorMatch   - share of shared pixels whose color stayed close to the original
 *  colorBalance - similarity of how much of each original color ramp (material) is used
 *  palette      - share of HD pixels drawn from the locked palette
 *  detail       - share of HD pixels that differ from a plain nearest-neighbour enlargement
 */
function measure(hd, orig, palette, k, thresholds = {}) {
  const t = { ...DEFAULT_THRESHOLDS, ...thresholds };
  const down = downscale(hd, k);
  let inter = 0, union = 0, both = 0, close = 0;
  const originals = palette.filter((p) => p.original);
  const nearestOrigColor = makeQuantizer(originals);
  const group = rampGroups(originals);
  const nearestOrig = (r, g, b) => group[nearestOrigColor(r, g, b)];
  const nGroups = Math.max(1, ...group.map((g) => g + 1));
  const hA = new Float64Array(nGroups), hB = new Float64Array(nGroups);
  let nA = 0, nB = 0;
  for (let y = 0; y < orig.h; y++) {
    for (let x = 0; x < orig.w; x++) {
      const a = idx(down, x, y), b = idx(orig, x, y);
      const oa = down.data[a + 3] > 0, ob = orig.data[b + 3] > 0;
      if (oa || ob) union++;
      if (oa && ob) {
        inter++; both++;
        const da = rgbToOklab(down.data[a], down.data[a + 1], down.data[a + 2]);
        const db = rgbToOklab(orig.data[b], orig.data[b + 1], orig.data[b + 2]);
        if (dist(da, db) < 0.12) close++;
      }
      if (oa) { hA[nearestOrig(down.data[a], down.data[a + 1], down.data[a + 2])]++; nA++; }
      if (ob) { hB[nearestOrig(orig.data[b], orig.data[b + 1], orig.data[b + 2])]++; nB++; }
    }
  }
  let l1 = 0;
  for (let i = 0; i < hA.length; i++) l1 += Math.abs(hA[i] / (nA || 1) - hB[i] / (nB || 1));
  const palSet = new Set(palette.map((p) => key(...p.rgb)));
  const plain = scaleNearest(orig, k);
  let hdOpaque = 0, inPal = 0, differs = 0;
  for (let i = 0; i < hd.data.length; i += 4) {
    if (hd.data[i + 3] === 0) continue;
    hdOpaque++;
    if (palSet.has(key(hd.data[i], hd.data[i + 1], hd.data[i + 2]))) inPal++;
    if (plain.data[i + 3] === 0 || plain.data[i] !== hd.data[i] || plain.data[i + 1] !== hd.data[i + 1] || plain.data[i + 2] !== hd.data[i + 2]) differs++;
  }
  const m = {
    silhouette: union ? inter / union : 1,
    colorMatch: both ? close / both : 1,
    colorBalance: 1 - l1 / 2,
    palette: hdOpaque ? inPal / hdOpaque : 1,
    detail: hdOpaque ? differs / hdOpaque : 0,
  };
  const failed = Object.keys(t).filter((name) => m[name] < t[name]);
  for (const name of Object.keys(m)) m[name] = Math.round(m[name] * 1000) / 1000;
  return { metrics: m, thresholds: t, pass: failed.length === 0, failed, shrunk: down };
}

module.exports = { downscale, measure, DEFAULT_THRESHOLDS };
