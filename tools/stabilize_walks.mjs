#!/usr/bin/env node
/**
 * 序列帧像素级时间一致性防抖稳定器 (Temporal Coherence Stabilizer)
 *
 * 解决像素行走动画高清化后的“像素偏移 / 抖动闪烁 (Pixel Boiling)”问题：
 *   1. 静态像素硬锁定 (dy = 0)：原版 1x 帧间未变化的像素，其 2x2 HD 块强制与基准帧完全一致（0 像素漂移、0% 闪烁）。
 *   2. 刚体上下起伏锁定 (Head-Bob, dy = ±1)：检测行走步态中上半身/头部的整体 1px 上下位移（如阿凯、阿达），
 *      把基准帧头部的 2x2 HD 块整块刚性平移 2 HD 像素，杜绝眼睛/头发/脸部在起伏时闪烁变形。
 *   3. 左右朝向镜像一致性锁定 (Row 1 ↔ Row 3)：原版左右行走帧通常有 90%~100% 水平镜像对称，
 *      选 QA 更高的一侧作为源，对原版严格镜像重合的像素直接水平翻转 HD 2x2 块，仅在原版真正不对称处保留原画差异。
 *   4. 3 帧步态左右脚对称锁定 (c=0 ↔ c=2 on Front/Back)：在正面/背面行走中，
 *      对原版左迈步与右迈步严格镜像重合的动态区域同步镜像 HD 块，让左右步态节奏完全均衡。
 *   5. 边界外露保护 (Exposed Edge Guard)：若某静态像素的邻居从不透明变为透明（手臂摆开露出新边缘），
 *      仅对贴近新透明边的子像素保留当前帧轮廓，防止切边伪影。
 */

import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const root = process.cwd();
const I = require(path.join(root, 'plugins/pixel-hd/src/image.js'));
const Q = require(path.join(root, 'plugins/pixel-hd/src/qa.js'));
const P = require(path.join(root, 'plugins/pixel-hd/src/palette.js'));

const FULL_DIR = path.join(root, 'art-hd', 'full');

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

function cloneImg(im) {
  return { w: im.w, h: im.h, data: Buffer.from(im.data) };
}

function copyBlock2x2(dst, dx, dy, src, sx, sy, flipX = false, edgeGuard = null) {
  for (let py = 0; py < 2; py++) {
    for (let px = 0; px < 2; px++) {
      // Optional edge guard: skip subpixel directly touching a newly exposed transparent cardinal neighbor
      if (edgeGuard) {
        if (edgeGuard.left && px === 0) continue;
        if (edgeGuard.right && px === 1) continue;
        if (edgeGuard.top && py === 0) continue;
        if (edgeGuard.bottom && py === 1) continue;
      }
      const spx = flipX ? (1 - px) : px;
      const si = ((sy * 2 + py) * src.w + (sx * 2 + spx)) * 4;
      const di = ((dy * 2 + py) * dst.w + (dx * 2 + px)) * 4;
      dst.data[di] = src.data[si];
      dst.data[di + 1] = src.data[si + 1];
      dst.data[di + 2] = src.data[si + 2];
      dst.data[di + 3] = src.data[si + 3];
    }
  }
}

function getEdgeGuard(origC, cx, cy, origRef, rx, ry, flipX = false) {
  // Check if a cardinal neighbor is transparent in origC but was opaque in origRef
  const dirs = [
    ['left', -1, 0],
    ['right', 1, 0],
    ['top', 0, -1],
    ['bottom', 0, 1],
  ];
  let any = false;
  const g = { left: false, right: false, top: false, bottom: false };
  for (const [k, ox, oy] of dirs) {
    const cOp = isOpaque(origC, cx + ox, cy + oy);
    const rOx = flipX ? -ox : ox;
    const rOp = isOpaque(origRef, rx + rOx, ry + oy);
    if (!cOp && rOp) {
      g[k] = true;
      any = true;
    }
  }
  return any ? g : null;
}

function neighborMatchCount(origA, ax, ay, origB, bx, by, flipX = false) {
  let cnt = 0;
  for (const [ox, oy] of [[-1, 0], [1, 0], [0, -1], [0, 1]]) {
    const bx2 = flipX ? bx - ox : bx + ox;
    if (pxEq(origA, ax + ox, ay + oy, origB, bx2, by + oy)) cnt++;
  }
  return cnt;
}

function measureBoiling(orig, hd, fw, fh, cols, rows) {
  let staticTotal = 0, staticBoil = 0, bobTotal = 0, bobBoil = 0;
  for (let r = 0; r < rows; r++) {
    const refCol = cols === 3 ? 1 : 0;
    for (let c = 0; c < cols; c++) {
      if (c === refCol) continue;
      // Detect upper-body bob
      let m0 = 0, mp = 0, mm = 0;
      for (let y = 0; y < Math.floor(fh * 0.65); y++) {
        for (let x = 0; x < fw; x++) {
          if (!isOpaque(orig, c * fw + x, r * fh + y)) continue;
          if (pxEq(orig, c * fw + x, r * fh + y, orig, refCol * fw + x, r * fh + y)) m0++;
          if (pxEq(orig, c * fw + x, r * fh + y, orig, refCol * fw + x, r * fh + y - 1)) mp++;
          if (pxEq(orig, c * fw + x, r * fh + y, orig, refCol * fw + x, r * fh + y + 1)) mm++;
        }
      }
      const topLimit = Math.floor(fh * 0.65);
      const bestBob = (mp > m0 && mp >= mm) ? 1 : (mm > m0 && mm > mp) ? -1 : 0;
      for (let y = 0; y < fh; y++) {
        for (let x = 0; x < fw; x++) {
          if (!isOpaque(orig, c * fw + x, r * fh + y)) continue;
          const same0 = pxEq(orig, c * fw + x, r * fh + y, orig, refCol * fw + x, r * fh + y);
          const sameBob = bestBob !== 0 && pxEq(orig, c * fw + x, r * fh + y, orig, refCol * fw + x, r * fh + y - bestBob);
          const n0 = same0 ? neighborMatchCount(orig, c * fw + x, r * fh + y, orig, refCol * fw + x, r * fh + y) : -1;
          const nBob = sameBob ? neighborMatchCount(orig, c * fw + x, r * fh + y, orig, refCol * fw + x, r * fh + y - bestBob) : -1;
          if (sameBob && nBob >= 3 && (!same0 || nBob > n0 || y < topLimit)) {
            bobTotal++;
            let diff = false;
            for (let py = 0; py < 2; py++) for (let px = 0; px < 2; px++) {
              if (!pxEq(hd, (c * fw + x) * 2 + px, (r * fh + y) * 2 + py, hd, (refCol * fw + x) * 2 + px, (r * fh + y - bestBob) * 2 + py)) diff = true;
            }
            if (diff) bobBoil++;
          } else if (same0 && n0 >= 3) {
            staticTotal++;
            let diff = false;
            for (let py = 0; py < 2; py++) for (let px = 0; px < 2; px++) {
              if (!pxEq(hd, (c * fw + x) * 2 + px, (r * fh + y) * 2 + py, hd, (refCol * fw + x) * 2 + px, (r * fh + y) * 2 + py)) diff = true;
            }
            if (diff) staticBoil++;
          }
        }
      }
    }
  }
  return {
    staticTotal,
    staticBoilPct: staticTotal ? +(staticBoil / staticTotal * 100).toFixed(1) : 0,
    bobTotal,
    bobBoilPct: bobTotal ? +(bobBoil / bobTotal * 100).toFixed(1) : 0,
  };
}

function frameScore(meta, r, c) {
  const f = meta.qa?.frames?.[`r${r}c${c}`];
  if (!f?.metrics) return 0;
  return (f.metrics.silhouette || 0) * 1.5 + (f.metrics.colorMatch || 0);
}

function stabilizeOne(dir) {
  const metaPath = path.join(dir, 'meta.json');
  const meta = JSON.parse(fs.readFileSync(metaPath, 'utf8'));
  const orig = I.readImage(path.join(dir, 'orig.png'));
  const rawBackup = path.join(dir, 'hd_raw.png');
  const hdPath = path.join(dir, 'hd.png');
  if (!fs.existsSync(rawBackup)) {
    fs.copyFileSync(hdPath, rawBackup);
  }
  const srcHd = I.readImage(rawBackup);
  const outHd = cloneImg(srcHd);
  const { frameW: fw, frameH: fh, cols, rows } = meta;

  const before = measureBoiling(orig, srcHd, fw, fh, cols, rows);

  // Extract per-frame images for clean indexing
  const origF = [];
  const hdF = [];
  for (let r = 0; r < rows; r++) {
    origF[r] = [];
    hdF[r] = [];
    for (let c = 0; c < cols; c++) {
      origF[r][c] = I.crop(orig, c * fw, r * fh, fw, fh);
      hdF[r][c] = I.crop(outHd, c * fw * 2, r * fh * 2, fw * 2, fh * 2);
    }
  }

  // Step 1: Within each direction row, stabilize non-anchor frames against anchor frame
  for (let r = 0; r < rows; r++) {
    let refCol = cols === 3 ? 1 : 0;
    if (cols === 2) {
      refCol = frameScore(meta, r, 1) > frameScore(meta, r, 0) + 0.03 ? 1 : 0;
    }
    const oRef = origF[r][refCol];
    const hRef = hdF[r][refCol];

    for (let c = 0; c < cols; c++) {
      if (c === refCol) continue;
      const oCur = origF[r][c];
      const hCur = hdF[r][c];

      // Detect rigid vertical head-bob (dy = +1 means cur is shifted DOWN by 1px vs ref)
      let m0 = 0, mp = 0, mm = 0, opTop = 0;
      const topLimit = Math.floor(fh * 0.65);
      for (let y = 0; y < topLimit; y++) {
        for (let x = 0; x < fw; x++) {
          if (!isOpaque(oCur, x, y)) continue;
          opTop++;
          if (pxEq(oCur, x, y, oRef, x, y)) m0++;
          if (pxEq(oCur, x, y, oRef, x, y - 1)) mp++;
          if (pxEq(oCur, x, y, oRef, x, y + 1)) mm++;
        }
      }
      let headBob = 0;
      if (opTop > 0) {
        if (mp > m0 && mp >= mm && mp / opTop >= 0.55) headBob = 1;
        else if (mm > m0 && mm > mp && mm / opTop >= 0.55) headBob = -1;
      }

      for (let y = 0; y < fh; y++) {
        for (let x = 0; x < fw; x++) {
          if (!isOpaque(oCur, x, y)) continue;

          const match0 = pxEq(oCur, x, y, oRef, x, y);
          const n0 = match0 ? neighborMatchCount(oCur, x, y, oRef, x, y) : -1;

          const matchBob = headBob !== 0 && pxEq(oCur, x, y, oRef, x, y - headBob);
          const nBob = matchBob ? neighborMatchCount(oCur, x, y, oRef, x, y - headBob) : -1;

          // Prefer headBob in upper body when bobbing strongly, otherwise prefer dy=0
          if (matchBob && (!match0 || nBob > n0 || (y < topLimit && nBob >= 2))) {
            const eg = getEdgeGuard(oCur, x, y, oRef, x, y - headBob, false);
            copyBlock2x2(hCur, x, y, hRef, x, y - headBob, false, eg);
          } else if (match0) {
            const eg = getEdgeGuard(oCur, x, y, oRef, x, y, false);
            copyBlock2x2(hCur, x, y, hRef, x, y, false, eg);
          }
        }
      }
    }

    // Step 2: For 3-col front/back rows (r=0 back, r=2 front), mirror-sync moving step pixels between c=0 and c=2
    if (cols === 3 && (r === 0 || r === 2)) {
      const o0 = origF[r][0], o2 = origF[r][2];
      let tot = 0, same = 0;
      for (let y = 0; y < fh; y++) for (let x = 0; x < fw; x++) {
        if (!isOpaque(o0, x, y) && !isOpaque(o2, fw - 1 - x, y)) continue;
        tot++;
        if (pxEq(o0, x, y, o2, fw - 1 - x, y)) same++;
      }
      if (tot > 0 && same / tot >= 0.72) {
        const srcC = frameScore(meta, r, 0) >= frameScore(meta, r, 2) ? 0 : 2;
        const dstC = srcC === 0 ? 2 : 0;
        const oSrc = origF[r][srcC], hSrc = hdF[r][srcC];
        const oDst = origF[r][dstC], hDst = hdF[r][dstC];
        const oRef = origF[r][1];
        for (let y = 0; y < fh; y++) for (let x = 0; x < fw; x++) {
          if (!isOpaque(oDst, x, y)) continue;
          // Only mirror pixels that were NOT already locked to refCol (neither static nor head-bobbing!)
          if (pxEq(oDst, x, y, oRef, x, y)) continue;
          if (pxEq(oDst, x, y, oRef, x, y - 1) || pxEq(oDst, x, y, oRef, x, y + 1)) continue;
          const mx = fw - 1 - x;
          if (pxEq(oDst, x, y, oSrc, mx, y)) {
            const eg = getEdgeGuard(oDst, x, y, oSrc, mx, y, true);
            copyBlock2x2(hDst, x, y, hSrc, mx, y, true, eg);
          }
        }
      }
    }
  }

  // Step 3: Cross-row Left/Right Mirror Lock (row 1 = right, row 3 = left)
  if (rows >= 4) {
    // Test direct col mapping (c -> c) vs reversed (c -> cols-1-c)
    let directSame = 0, revSame = 0, totalPx = 0;
    for (let c = 0; c < cols; c++) {
      for (let y = 0; y < fh; y++) for (let x = 0; x < fw; x++) {
        totalPx++;
        if (pxEq(origF[1][c], x, y, origF[3][c], fw - 1 - x, y)) directSame++;
        if (pxEq(origF[1][c], x, y, origF[3][cols - 1 - c], fw - 1 - x, y)) revSame++;
      }
    }
    const useRev = revSame > directSame;
    const lrRatio = Math.max(directSame, revSame) / Math.max(1, totalPx);

    if (lrRatio >= 0.85) {
      let s1 = 0, s3 = 0;
      for (let c = 0; c < cols; c++) {
        s1 += frameScore(meta, 1, c);
        s3 += frameScore(meta, 3, c);
      }
      const srcRow = s1 >= s3 ? 1 : 3;
      const dstRow = srcRow === 1 ? 3 : 1;

      for (let c = 0; c < cols; c++) {
        const sc = useRev ? (cols - 1 - c) : c;
        const oSrc = origF[srcRow][sc], hSrc = hdF[srcRow][sc];
        const oDst = origF[dstRow][c], hDst = hdF[dstRow][c];
        for (let y = 0; y < fh; y++) {
          for (let x = 0; x < fw; x++) {
            if (!isOpaque(oDst, x, y)) continue;
            const mx = fw - 1 - x;
            if (pxEq(oDst, x, y, oSrc, mx, y)) {
              const eg = getEdgeGuard(oDst, x, y, oSrc, mx, y, true);
              copyBlock2x2(hDst, x, y, hSrc, mx, y, true, eg);
            }
          }
        }
      }
    }
  }

  // Reassemble stabilized sheet & update per-frame hd_frames + QA
  const finalSheet = I.create(orig.w * 2, orig.h * 2);
  const palette = P.fromJson(JSON.parse(fs.readFileSync(path.join(dir, 'palette.json'), 'utf8')));
  const frameQas = {};
  let passCount = 0;

  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      const fid = `r${r}c${c}`;
      I.writePng(path.join(dir, 'hd_frames', `${fid}.png`), hdF[r][c]);
      I.blit(finalSheet, hdF[r][c], c * fw * 2, r * fh * 2);
      const qaRaw = Q.measure(hdF[r][c], origF[r][c], palette, 2, {
        silhouette: 0.9,
        colorMatch: 0.75,
        colorBalance: 0.8,
        palette: 0.99,
      });
      const qa = { metrics: qaRaw.metrics, pass: qaRaw.pass, failed: qaRaw.failed };
      frameQas[fid] = qa;
      if (qa.pass) passCount++;
    }
  }
  I.writePng(hdPath, finalSheet);

  const after = measureBoiling(orig, finalSheet, fw, fh, cols, rows);

  meta.qa = {
    pass: passCount === cols * rows,
    passedFrames: passCount,
    totalFrames: cols * rows,
    frames: frameQas,
    temporalStabilized: true,
    beforeBoil: before,
    afterBoil: after,
  };
  fs.writeFileSync(metaPath, JSON.stringify(meta, null, 2));

  return { id: meta.id, name: meta.name, before, after, passCount, totalFrames: cols * rows };
}

const manifest = JSON.parse(fs.readFileSync(path.join(FULL_DIR, 'manifest.json'), 'utf8'));
const walks = manifest.items.filter((x) => x.kind === 'walk');

console.log(`Stabilizing ${walks.length} walk sheets...`);
for (const e of walks) {
  const dir = path.join(FULL_DIR, e.category, e.id);
  const res = stabilizeOne(dir);
  console.log(
    `${res.id.padEnd(8)} (${res.name.padEnd(6)}) | staticBoil: ${String(res.before.staticBoilPct).padStart(4)}% -> ${String(res.after.staticBoilPct).padStart(4)}% | bobBoil: ${String(res.before.bobBoilPct).padStart(4)}% -> ${String(res.after.bobBoilPct).padStart(4)}% | qaPass: ${res.passCount}/${res.totalFrames}`
  );
}
