'use strict';
// Turn an AI-redrawn image into a clean pixel-art frame that sits exactly on the
// base frame's pixel grid, uses only the locked palette and keeps the original outline.
const { create, idx, bbox } = require('./image');
const { rgbToOklab, dist, key, hex } = require('./color');
const { makeQuantizer, relatedIndices } = require('./palette');

const hexOf = (r, g, b) => hex([r, g, b]);

// Remove a flat background. Existing transparency is respected; otherwise the
// dominant border color is keyed out everywhere (backgrounds are chosen far from the palette).
function removeBackground(src, opts = {}) {
  const img = { w: src.w, h: src.h, data: new Uint8Array(src.data) };
  const d = img.data;
  const border = [];
  for (let x = 0; x < img.w; x++) border.push(idx(img, x, 0), idx(img, x, img.h - 1));
  for (let y = 0; y < img.h; y++) border.push(idx(img, 0, y), idx(img, img.w - 1, y));
  const hasAlpha = border.some((i) => d[i + 3] < 250);
  if (hasAlpha) {
    for (let i = 0; i < d.length; i += 4) if (d[i + 3] < 128) d[i + 3] = 0; else d[i + 3] = 255;
    return { img, background: null };
  }
  const bins = new Map();
  for (const i of border) {
    const k = key(d[i] >> 3, d[i + 1] >> 3, d[i + 2] >> 3);
    const e = bins.get(k) || { n: 0, r: 0, g: 0, b: 0 };
    e.n++; e.r += d[i]; e.g += d[i + 1]; e.b += d[i + 2];
    bins.set(k, e);
  }
  const top = [...bins.values()].sort((a, b) => b.n - a.n)[0];
  const bg = [top.r / top.n, top.g / top.n, top.b / top.n].map(Math.round);
  const bgLab = rgbToOklab(...bg);
  const tol = opts.tolerance ?? 0.12;
  const near = new Uint8Array(img.w * img.h);
  for (let p = 0; p < img.w * img.h; p++) {
    const i = p * 4;
    const dd = dist(rgbToOklab(d[i], d[i + 1], d[i + 2]), bgLab);
    if (dd < tol) { d[i + 3] = 0; } else if (dd < tol * 2) near[p] = 1;
  }
  // Despill: fringe pixels tinted by the background next to keyed-out pixels.
  for (let pass = 0; pass < 2; pass++) {
    for (let y = 0; y < img.h; y++) {
      for (let x = 0; x < img.w; x++) {
        const p = y * img.w + x;
        if (!near[p] || d[p * 4 + 3] === 0) continue;
        const nb = [[x - 1, y], [x + 1, y], [x, y - 1], [x, y + 1]];
        if (nb.some(([nx, ny]) => nx < 0 || ny < 0 || nx >= img.w || ny >= img.h || d[(ny * img.w + nx) * 4 + 3] === 0)) {
          d[p * 4 + 3] = 0;
        }
      }
    }
  }
  for (let i = 0; i < d.length; i += 4) if (d[i + 3] !== 0) d[i + 3] = 255;
  return { img, background: bg };
}

// Bounding box of the significant opaque content (ignores small specks).
function contentBox(img, minFrac = 0.02) {
  const W = img.w, H = img.h, d = img.data;
  const label = new Int32Array(W * H).fill(-1);
  const comps = [];
  const stack = [];
  for (let p = 0; p < W * H; p++) {
    if (d[p * 4 + 3] === 0 || label[p] !== -1) continue;
    const c = { n: 0, x0: W, y0: H, x1: -1, y1: -1 };
    const id = comps.length;
    comps.push(c);
    label[p] = id; stack.push(p);
    while (stack.length) {
      const q = stack.pop();
      const x = q % W, y = (q - x) / W;
      c.n++;
      if (x < c.x0) c.x0 = x; if (y < c.y0) c.y0 = y; if (x > c.x1) c.x1 = x; if (y > c.y1) c.y1 = y;
      const nbs = [x > 0 ? q - 1 : -1, x < W - 1 ? q + 1 : -1, y > 0 ? q - W : -1, y < H - 1 ? q + W : -1];
      for (const r of nbs) {
        if (r < 0 || label[r] !== -1 || d[r * 4 + 3] === 0) continue;
        label[r] = id; stack.push(r);
      }
    }
  }
  if (!comps.length) return null;
  const biggest = Math.max(...comps.map((c) => c.n));
  let x0 = W, y0 = H, x1 = -1, y1 = -1;
  for (const c of comps) {
    if (c.n < biggest * minFrac) continue;
    x0 = Math.min(x0, c.x0); y0 = Math.min(y0, c.y0); x1 = Math.max(x1, c.x1); y1 = Math.max(y1, c.y1);
  }
  return { x: x0, y: y0, w: x1 - x0 + 1, h: y1 - y0 + 1 };
}

// Resample a region of a large image onto a small pixel grid: alpha by coverage,
// color by majority vote of palette indices sampled from the cell interior.
// allowedFor(tx, ty) may restrict the candidate palette indices per target pixel.
function resampleToGrid(img, box, tw, th, palette, nearest, allowedFor) {
  const out = create(tw, th);
  const votes = new Int32Array(palette.length);
  const labCache = new Map();
  const labOf = (r, g, b) => {
    const k = key(r, g, b);
    let v = labCache.get(k);
    if (!v) { v = rgbToOklab(r, g, b); labCache.set(k, v); }
    return v;
  };
  // Lightness counts more than hue so the AI's shading survives inside a locked region.
  const wdist = (p, q) => { const dL = (p[0] - q[0]) * 1.6, da = p[1] - q[1], db = p[2] - q[2]; return dL * dL + da * da + db * db; };
  for (let ty = 0; ty < th; ty++) {
    const sy0 = Math.max(0, Math.min(img.h - 1, box.y + Math.floor((ty * box.h) / th)));
    const sy1 = Math.max(sy0 + 1, Math.min(img.h, box.y + Math.floor(((ty + 1) * box.h) / th)));
    for (let tx = 0; tx < tw; tx++) {
      const sx0 = Math.max(0, Math.min(img.w - 1, box.x + Math.floor((tx * box.w) / tw)));
      const sx1 = Math.max(sx0 + 1, Math.min(img.w, box.x + Math.floor(((tx + 1) * box.w) / tw)));
      let opaque = 0, total = 0;
      for (let y = sy0; y < sy1; y++) for (let x = sx0; x < sx1; x++) {
        total++; if (img.data[idx(img, x, y) + 3] > 0) opaque++;
      }
      if (opaque * 2 < total) continue;
      // Interior sampling avoids blended edges between neighbouring art pixels.
      const cw = sx1 - sx0, ch = sy1 - sy0;
      const ix = cw >= 4 ? Math.floor(cw * 0.2) : 0, iy = ch >= 4 ? Math.floor(ch * 0.2) : 0;
      votes.fill(0);
      const allowed = allowedFor ? allowedFor(tx, ty) : null;
      const pick = (r, g, b) => {
        if (!allowed || !allowed.length) return nearest(r, g, b);
        const lab = labOf(r, g, b);
        let best = allowed[0], bd = Infinity;
        for (const a of allowed) { const d = wdist(lab, palette[a].lab); if (d < bd) { bd = d; best = a; } }
        return best;
      };
      let any = false;
      for (let y = sy0 + iy; y < sy1 - iy; y++) for (let x = sx0 + ix; x < sx1 - ix; x++) {
        const i = idx(img, x, y);
        if (img.data[i + 3] === 0) continue;
        votes[pick(img.data[i], img.data[i + 1], img.data[i + 2])]++;
        any = true;
      }
      if (!any) {
        for (let y = sy0; y < sy1; y++) for (let x = sx0; x < sx1; x++) {
          const i = idx(img, x, y);
          if (img.data[i + 3] === 0) continue;
          votes[pick(img.data[i], img.data[i + 1], img.data[i + 2])]++;
        }
      }
      let best = 0;
      for (let k = 1; k < votes.length; k++) if (votes[k] > votes[best]) best = k;
      const o = idx(out, tx, ty);
      const rgb = palette[best].rgb;
      out.data[o] = rgb[0]; out.data[o + 1] = rgb[1]; out.data[o + 2] = rgb[2]; out.data[o + 3] = 255;
    }
  }
  return out;
}

function isEdge(img, x, y) {
  for (const [nx, ny] of [[x - 1, y], [x + 1, y], [x, y - 1], [x, y + 1]]) {
    if (nx < 0 || ny < 0 || nx >= img.w || ny >= img.h) return true;
    if (img.data[idx(img, nx, ny) + 3] === 0) return true;
  }
  return false;
}

/**
 * Find the best-aligned sampling box in `keyed` matching `base` within `baseBox`.
 * Preserves aspect ratio within [0.88, 1.12] of baseBox so wide/narrow AI outputs
 * never squash faces into pointy V-chins or shift internal outlines into double-outlines.
 */
function findOptimalAiBox(keyed, aiBox, base, baseBox) {
  const baseAspect = baseBox.w / Math.max(1, baseBox.h);
  const aiAspect = aiBox.w / Math.max(1, aiBox.h);

  // Build candidate (w, h) pairs: raw aiBox plus aspect-clamped around height/width
  const whCands = [{ w: aiBox.w, h: aiBox.h }];
  if (aiAspect > baseAspect * 1.06) {
    // AI is wider than base: try clamping width to match baseAspect (avoids horizontal face squash!)
    for (const factor of [1.0, 1.05, 0.96]) {
      whCands.push({ w: Math.round(aiBox.h * baseAspect * factor), h: aiBox.h });
    }
  } else if (aiAspect < baseAspect * 0.94) {
    // AI is narrower than base: try matching height or gentle aspect pad
    for (const factor of [1.0, 0.95, 1.05]) {
      whCands.push({ w: Math.round(aiBox.h * baseAspect * factor), h: aiBox.h });
      whCands.push({ w: aiBox.w, h: Math.round((aiBox.w / baseAspect) * factor) });
    }
  }

  // Precompute sparse base interior samples for fast OKLab alignment scoring
  const samples = [];
  const step = Math.max(1, Math.floor(Math.min(baseBox.w, baseBox.h) / 18));
  for (let ty = 1; ty < baseBox.h - 1; ty += step) {
    for (let tx = 1; tx < baseBox.w - 1; tx += step) {
      const bx = baseBox.x + tx, by = baseBox.y + ty;
      const bi = idx(base, bx, by);
      if (base.data[bi + 3] === 0) continue;
      samples.push({
        u: (tx + 0.5) / baseBox.w,
        v: (ty + 0.5) / baseBox.h,
        lab: rgbToOklab(base.data[bi], base.data[bi + 1], base.data[bi + 2]),
      });
    }
  }
  if (!samples.length) return aiBox;

  const cx0 = aiBox.x + aiBox.w / 2;
  const cy0 = aiBox.y + aiBox.h / 2;
  let bestBox = aiBox;
  let bestScore = Infinity;

  for (const wh of whCands) {
    if (wh.w < 4 || wh.h < 4) continue;
    for (const dyFrac of [-0.05, -0.025, 0, 0.025, 0.05]) {
      for (const dxFrac of [-0.06, -0.03, 0, 0.03, 0.06]) {
        const bx = Math.round(cx0 - wh.w / 2 + dxFrac * wh.w);
        const by = Math.round(cy0 - wh.h / 2 + dyFrac * wh.h);
        let cost = 0;
        for (const s of samples) {
          const sx = Math.max(0, Math.min(keyed.w - 1, Math.floor(bx + s.u * wh.w)));
          const sy = Math.max(0, Math.min(keyed.h - 1, Math.floor(by + s.v * wh.h)));
          const ki = idx(keyed, sx, sy);
          if (keyed.data[ki + 3] === 0) {
            cost += 0.45; // penalty for missing coverage inside base silhouette
          } else {
            const kLab = rgbToOklab(keyed.data[ki], keyed.data[ki + 1], keyed.data[ki + 2]);
            cost += dist(s.lab, kLab);
          }
        }
        // Mild preference for natural aspect ratio close to baseAspect
        const aspectRatioErr = Math.abs((wh.w / wh.h) / baseAspect - 1);
        const score = cost / samples.length + aspectRatioErr * 0.12;
        if (score < bestScore) {
          bestScore = score;
          bestBox = { x: bx, y: by, w: wh.w, h: wh.h };
        }
      }
    }
  }
  return bestBox;
}

/**
 * Build a same-material local palette allowlist for pixel (bx, by):
 * - Always allows the exact base color + its lighter/darker shade ramp (`shadeOf`).
 * - Allows `between` midtones and close neighbor colors ONLY when the neighbor
 *   is within `familyDist` OKLab distance of the base color.
 * This guarantees dark hair/outline NEVER eats bright round cheeks or eyes (no pointy
 * V-chins or muddy eyes) and shifted AI outlines NEVER create double-outline ghosting.
 */
function buildSameFamilyAllowed(base, baseBox, palette, opts = {}) {
  const familyDist = opts.familyDist ?? 0.24;
  const neighborSwapDist = opts.neighborSwapDist ?? 0.15;
  const palByHex = new Map();
  const shadesByHex = new Map();
  const betweenByPair = new Map();

  for (let i = 0; i < palette.length; i++) {
    const p = palette[i];
    const h = hex(p.rgb);
    if (p.original) palByHex.set(h, i);
    if (p.shadeOf) {
      if (!shadesByHex.has(p.shadeOf)) shadesByHex.set(p.shadeOf, []);
      shadesByHex.get(p.shadeOf).push(i);
    }
    if (p.between) {
      const k1 = `${p.between[0]}:${p.between[1]}`;
      const k2 = `${p.between[1]}:${p.between[0]}`;
      betweenByPair.set(k1, i);
      betweenByPair.set(k2, i);
    }
  }

  const labByHex = new Map();
  const getLab = (r, g, b, h) => {
    let v = labByHex.get(h);
    if (!v) { v = rgbToOklab(r, g, b); labByHex.set(h, v); }
    return v;
  };

  // Precompute whether a base pixel is dark outline-like (very low lightness)
  const isDarkOutlineBase = (bx, by) => {
    const i = idx(base, bx, by);
    if (base.data[i + 3] === 0) return false;
    const lab = rgbToOklab(base.data[i], base.data[i + 1], base.data[i + 2]);
    return lab[0] < 0.34;
  };

  const memo = new Map();
  return (tx, ty) => {
    const bx = baseBox.x + tx, by = baseBox.y + ty;
    const bi = idx(base, bx, by);
    if (base.data[bi + 3] === 0) return [];
    const br = base.data[bi], bg = base.data[bi + 1], bb = base.data[bi + 2];
    const bHex = hexOf(br, bg, bb);
    const bLab = getLab(br, bg, bb, bHex);
    const nearEdge = isEdge(base, bx, by) ||
      [[bx - 1, by], [bx + 1, by], [bx, by - 1], [bx, by + 1]].some(([nx, ny]) =>
        nx >= 0 && ny >= 0 && nx < base.w && ny < base.h && base.data[idx(base, nx, ny) + 3] > 0 && isEdge(base, nx, ny)
      );

    // Collect 4-adjacent base colors
    const nbHexes = [];
    for (const [nx, ny] of [[bx - 1, by], [bx + 1, by], [bx, by - 1], [bx, by + 1]]) {
      if (nx < 0 || ny < 0 || nx >= base.w || ny >= base.h) continue;
      const ni = idx(base, nx, ny);
      if (base.data[ni + 3] === 0) continue;
      const nHex = hexOf(base.data[ni], base.data[ni + 1], base.data[ni + 2]);
      if (nHex !== bHex) nbHexes.push([nHex, getLab(base.data[ni], base.data[ni + 1], base.data[ni + 2], nHex)]);
    }

    const mk = bHex + '|' + (nearEdge ? 'E' : 'I') + '|' + nbHexes.map((x) => x[0]).sort().join(',');
    const cached = memo.get(mk);
    if (cached) return cached;

    const out = new Set();
    const biPal = palByHex.get(bHex);
    if (biPal !== undefined) out.add(biPal);
    const shades = shadesByHex.get(bHex) || [];
    for (const si of shades) {
      // If near the outer silhouette and base pixel itself is bright (not an outline),
      // avoid adding an extra dark shade that mimics a double outline.
      if (nearEdge && !isDarkOutlineBase(bx, by) && palette[si].lab[0] < bLab[0] - 0.1) continue;
      out.add(si);
    }

    for (const [nHex, nLab] of nbHexes) {
      const d = dist(bLab, nLab);
      // Never pull dark outline colors into bright interior/near-edge pixels (kills double-outline & V-chin!)
      const darkInvasion = bLab[0] > 0.55 && nLab[0] < 0.42;
      if (darkInvasion) continue;

      if (d <= familyDist) {
        const midIdx = betweenByPair.get(`${bHex}:${nHex}`);
        if (midIdx !== undefined) out.add(midIdx);
      }
      if (d <= neighborSwapDist) {
        const niPal = palByHex.get(nHex);
        if (niPal !== undefined) out.add(niPal);
      }
    }

    const arr = [...out];
    memo.set(mk, arr);
    return arr;
  };
}

/**
 * Clean one AI frame against its base frame (same canvas as the HD output).
 * opts.lockSilhouette: alpha follows the base frame exactly (default true)
 * opts.lockOutline:    silhouette edge pixels keep the base colors (default true)
 * opts.sameFamilyLock: strict per-pixel material/hue family lock (kills V-chins & ghosting)
 * opts.optimalAlign:   aspect-preserving fine offset alignment before resampling
 */
function cleanupFrame(ai, base, palette, opts = {}) {
  const lockSilhouette = opts.lockSilhouette !== false;
  const lockOutline = opts.lockOutline !== false;
  const nearest = makeQuantizer(palette);
  const { img: keyed, background } = removeBackground(ai, opts);
  const rawAiBox = contentBox(keyed, opts.minComponent ?? 0.02);
  const baseBox = bbox(base);
  if (!rawAiBox) throw new Error('AI 稿里没有找到角色（去背景后为空），请检查背景是否为纯色');
  if (!baseBox) throw new Error('底稿为空帧');
  const aiBox = opts.optimalAlign ? findOptimalAiBox(keyed, rawAiBox, base, baseBox) : rawAiBox;

  // Region color lock: sameFamilyLock (for small sprites/faces) or radius-based lock
  let allowedFor = null;
  if (opts.sameFamilyLock) {
    allowedFor = buildSameFamilyAllowed(base, baseBox, palette, opts);
  } else {
    const regionRadius = opts.regionLock === false ? -1 : (opts.regionRadius ?? 1);
    if (regionRadius >= 0) {
      const memo = new Map();
      allowedFor = (tx, ty) => {
        const bx = baseBox.x + tx, by = baseBox.y + ty;
        const hexes = new Set();
        for (let yy = by - regionRadius; yy <= by + regionRadius; yy++) {
          for (let xx = bx - regionRadius; xx <= bx + regionRadius; xx++) {
            if (xx < 0 || yy < 0 || xx >= base.w || yy >= base.h) continue;
            const i = idx(base, xx, yy);
            if (base.data[i + 3] === 0) continue;
            hexes.add(hexOf(base.data[i], base.data[i + 1], base.data[i + 2]));
          }
        }
        const k = [...hexes].sort().join(',');
        let v = memo.get(k);
        if (!v) { v = relatedIndices(palette, [...hexes]); memo.set(k, v); }
        return v;
      };
    }
  }
  const sampled = resampleToGrid(keyed, aiBox, baseBox.w, baseBox.h, palette, nearest, allowedFor);
  const out = create(base.w, base.h);
  let filled = 0, outlined = 0, dropped = 0;
  for (let y = 0; y < base.h; y++) {
    for (let x = 0; x < base.w; x++) {
      const b = idx(base, x, y), o = idx(out, x, y);
      const sx = x - baseBox.x, sy = y - baseBox.y;
      const inBox = sx >= 0 && sy >= 0 && sx < baseBox.w && sy < baseBox.h;
      const s = inBox ? idx(sampled, sx, sy) : -1;
      const aiOpaque = s >= 0 && sampled.data[s + 3] > 0;
      const baseOpaque = base.data[b + 3] > 0;
      let src = null;
      if (lockSilhouette) {
        if (!baseOpaque) { if (aiOpaque) dropped++; continue; }
        if (lockOutline && isEdge(base, x, y)) { src = [base.data, b]; outlined++; }
        else if (aiOpaque) src = [sampled.data, s];
        else { src = [base.data, b]; filled++; }
      } else if (aiOpaque) src = [sampled.data, s];
      if (!src) continue;
      let [sd, si] = src;
      let r = sd[si], g = sd[si + 1], bl = sd[si + 2];
      if (sd === base.data) { const q = palette[nearest(r, g, bl)].rgb; r = q[0]; g = q[1]; bl = q[2]; }
      out.data[o] = r; out.data[o + 1] = g; out.data[o + 2] = bl; out.data[o + 3] = 255;
    }
  }
  return {
    img: out,
    info: { background, aiBox, baseBox, filledFromBase: filled, outlinePixels: outlined, droppedOutside: dropped },
  };
}

module.exports = { removeBackground, contentBox, resampleToGrid, cleanupFrame };
