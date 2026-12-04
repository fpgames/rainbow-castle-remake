'use strict';
/**
 * Reusable Frame-to-Frame Temporal Coherence Stabilizer (防像素抖动稳定器)
 *
 * Used automatically by pixel-hd pipeline (`ingest` / `reprocess`) and batch tools
 * whenever `profile.postProcess.temporalStabilize` is enabled.
 */

function pxEq(a, ax, ay, b, bx, by) {
  if (ax < 0 || ay < 0 || ax >= a.w || ay >= a.h) return false;
  if (bx < 0 || by < 0 || bx >= b.w || by >= b.h) return false;
  const ia = (ay * a.w + ax) * 4;
  const ib = (by * b.w + bx) * 4;
  const aa = a.data[ia + 3] >= 128 ? 255 : 0;
  const ab = b.data[ib + 3] >= 128 ? 255 : 0;
  if (aa !== ab) return false;
  if (aa === 0) return true;
  return a.data[ia] === b.data[ib] && a.data[ia + 1] === b.data[ib + 1] && a.data[ia + 2] === b.data[ib + 2];
}

function isOpaque(im, x, y) {
  if (x < 0 || y < 0 || x >= im.w || y >= im.h) return false;
  return im.data[(y * im.w + x) * 4 + 3] >= 128;
}

function neighborMatchCount(origA, ax, ay, origB, bx, by, flipX = false) {
  let cnt = 0;
  for (const [ox, oy] of [[-1, 0], [1, 0], [0, -1], [0, 1]]) {
    const bx2 = flipX ? bx - ox : bx + ox;
    if (pxEq(origA, ax + ox, ay + oy, origB, bx2, by + oy)) cnt++;
  }
  return cnt;
}

function getEdgeGuard(origC, cx, cy, origRef, rx, ry, flipX = false) {
  const dirs = [['left', -1, 0], ['right', 1, 0], ['top', 0, -1], ['bottom', 0, 1]];
  let any = false;
  const g = { left: false, right: false, top: false, bottom: false };
  for (const [k, ox, oy] of dirs) {
    const cOp = isOpaque(origC, cx + ox, cy + oy);
    const rOx = flipX ? -ox : ox;
    const rOp = isOpaque(origRef, rx + rOx, ry + oy);
    if (!cOp && rOp) { g[k] = true; any = true; }
  }
  return any ? g : null;
}

function copyBlock(dst, dx, dy, src, sx, sy, scale, flipX = false, edgeGuard = null) {
  for (let py = 0; py < scale; py++) {
    for (let px = 0; px < scale; px++) {
      if (edgeGuard) {
        if (edgeGuard.left && px === 0) continue;
        if (edgeGuard.right && px === scale - 1) continue;
        if (edgeGuard.top && py === 0) continue;
        if (edgeGuard.bottom && py === scale - 1) continue;
      }
      const spx = flipX ? (scale - 1 - px) : px;
      const si = ((sy * scale + py) * src.w + (sx * scale + spx)) * 4;
      const di = ((dy * scale + py) * dst.w + (dx * scale + px)) * 4;
      dst.data[di] = src.data[si];
      dst.data[di + 1] = src.data[si + 1];
      dst.data[di + 2] = src.data[si + 2];
      dst.data[di + 3] = src.data[si + 3];
    }
  }
}

/**
 * Stabilize a grid of HD frames in place (`hdGrid[r][c]`) against `origGrid[r][c]`.
 * opts: { cols, rows, scale=2, headBobLock=true, lrMirrorLock=true, scoreFn(r,c) }
 */
function stabilizeFramesGrid(origGrid, hdGrid, opts = {}) {
  const cols = opts.cols || 1;
  const rows = opts.rows || 1;
  const scale = opts.scale || 2;
  const headBobLock = opts.headBobLock !== false;
  const lrMirrorLock = opts.lrMirrorLock !== false;
  const scoreFn = opts.scoreFn || (() => 0);

  for (let r = 0; r < rows; r++) {
    if (!origGrid[r] || !hdGrid[r]) continue;
    let refCol = cols === 3 ? 1 : 0;
    if (cols === 2 && scoreFn(r, 1) > scoreFn(r, 0) + 0.03) refCol = 1;
    const oRef = origGrid[r][refCol];
    const hRef = hdGrid[r][refCol];
    if (!oRef || !hRef) continue;
    const fw = oRef.w, fh = oRef.h;
    const topLimit = Math.floor(fh * 0.65);

    for (let c = 0; c < cols; c++) {
      if (c === refCol) continue;
      const oCur = origGrid[r][c], hCur = hdGrid[r][c];
      if (!oCur || !hCur) continue;

      let headBob = 0;
      if (headBobLock) {
        let m0 = 0, mp = 0, mm = 0, opTop = 0;
        for (let y = 0; y < topLimit; y++) {
          for (let x = 0; x < fw; x++) {
            if (!isOpaque(oCur, x, y)) continue;
            opTop++;
            if (pxEq(oCur, x, y, oRef, x, y)) m0++;
            if (pxEq(oCur, x, y, oRef, x, y - 1)) mp++;
            if (pxEq(oCur, x, y, oRef, x, y + 1)) mm++;
          }
        }
        if (opTop > 0) {
          if (mp > m0 && mp >= mm && mp / opTop >= 0.55) headBob = 1;
          else if (mm > m0 && mm > mp && mm / opTop >= 0.55) headBob = -1;
        }
      }

      for (let y = 0; y < fh; y++) {
        for (let x = 0; x < fw; x++) {
          if (!isOpaque(oCur, x, y)) continue;
          const match0 = pxEq(oCur, x, y, oRef, x, y);
          const n0 = match0 ? neighborMatchCount(oCur, x, y, oRef, x, y) : -1;
          const matchBob = headBob !== 0 && pxEq(oCur, x, y, oRef, x, y - headBob);
          const nBob = matchBob ? neighborMatchCount(oCur, x, y, oRef, x, y - headBob) : -1;

          if (matchBob && (!match0 || nBob > n0 || (y < topLimit && nBob >= 2))) {
            const eg = getEdgeGuard(oCur, x, y, oRef, x, y - headBob, false);
            copyBlock(hCur, x, y, hRef, x, y - headBob, scale, false, eg);
          } else if (match0) {
            const eg = getEdgeGuard(oCur, x, y, oRef, x, y, false);
            copyBlock(hCur, x, y, hRef, x, y, scale, false, eg);
          }
        }
      }
    }

    // 3-col front/back step mirror symmetry (c=0 <-> c=2 moving legs/arms only)
    if (cols === 3 && (r === 0 || r === 2) && origGrid[r][0] && origGrid[r][2] && hdGrid[r][0] && hdGrid[r][2]) {
      const o0 = origGrid[r][0], o2 = origGrid[r][2];
      let tot = 0, same = 0;
      for (let y = 0; y < fh; y++) for (let x = 0; x < fw; x++) {
        if (!isOpaque(o0, x, y) && !isOpaque(o2, fw - 1 - x, y)) continue;
        tot++;
        if (pxEq(o0, x, y, o2, fw - 1 - x, y)) same++;
      }
      if (tot > 0 && same / tot >= 0.72) {
        const srcC = scoreFn(r, 0) >= scoreFn(r, 2) ? 0 : 2;
        const dstC = srcC === 0 ? 2 : 0;
        const oSrc = origGrid[r][srcC], hSrc = hdGrid[r][srcC];
        const oDst = origGrid[r][dstC], hDst = hdGrid[r][dstC];
        for (let y = 0; y < fh; y++) for (let x = 0; x < fw; x++) {
          if (!isOpaque(oDst, x, y)) continue;
          if (pxEq(oDst, x, y, oRef, x, y)) continue;
          if (pxEq(oDst, x, y, oRef, x, y - 1) || pxEq(oDst, x, y, oRef, x, y + 1)) continue;
          const mx = fw - 1 - x;
          if (pxEq(oDst, x, y, oSrc, mx, y)) {
            const eg = getEdgeGuard(oDst, x, y, oSrc, mx, y, true);
            copyBlock(hDst, x, y, hSrc, mx, y, scale, true, eg);
          }
        }
      }
    }
  }

  // Cross-row Left/Right mirror lock (row 1 <-> row 3)
  if (lrMirrorLock && rows >= 4 && origGrid[1] && origGrid[3] && hdGrid[1] && hdGrid[3]) {
    let directSame = 0, revSame = 0, totalPx = 0;
    for (let c = 0; c < cols; c++) {
      const a = origGrid[1][c], b1 = origGrid[3][c], b2 = origGrid[3][cols - 1 - c];
      if (!a) continue;
      for (let y = 0; y < a.h; y++) for (let x = 0; x < a.w; x++) {
        totalPx++;
        if (b1 && pxEq(a, x, y, b1, a.w - 1 - x, y)) directSame++;
        if (b2 && pxEq(a, x, y, b2, a.w - 1 - x, y)) revSame++;
      }
    }
    const useRev = revSame > directSame;
    if (Math.max(directSame, revSame) / Math.max(1, totalPx) >= 0.85) {
      let s1 = 0, s3 = 0;
      for (let c = 0; c < cols; c++) { s1 += scoreFn(1, c); s3 += scoreFn(3, c); }
      const srcRow = s1 >= s3 ? 1 : 3;
      const dstRow = srcRow === 1 ? 3 : 1;
      for (let c = 0; c < cols; c++) {
        const sc = useRev ? (cols - 1 - c) : c;
        const oSrc = origGrid[srcRow][sc], hSrc = hdGrid[srcRow][sc];
        const oDst = origGrid[dstRow][c], hDst = hdGrid[dstRow][c];
        if (!oSrc || !hSrc || !oDst || !hDst) continue;
        for (let y = 0; y < oDst.h; y++) for (let x = 0; x < oDst.w; x++) {
          if (!isOpaque(oDst, x, y)) continue;
          const mx = oDst.w - 1 - x;
          if (pxEq(oDst, x, y, oSrc, mx, y)) {
            const eg = getEdgeGuard(oDst, x, y, oSrc, mx, y, true);
            copyBlock(hDst, x, y, hSrc, mx, y, scale, true, eg);
          }
        }
      }
    }
  }
}

module.exports = { stabilizeFramesGrid };
