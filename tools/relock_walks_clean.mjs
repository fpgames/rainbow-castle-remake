#!/usr/bin/env node
/**
 * 对全部 17 套角色行走图（主角 + NPC）使用升级版「防崩脸 + 去双层重影 + 等比最佳对齐」像素锁格器重跑锁格。
 *
 * 解决两个典型问题：
 *   1. 尖瓜子脸 / 眼睛发糊：sameFamilyLock 严格禁止深色头发/描边入侵浅色皮肤与眼白，100% 保留原版圆润 Q 版脸型与清晰眼神；
 *   2. 边缘叠影（双层轮廓）：optimalAlign 保持比例做亚像素最佳对齐 + 近边缘防深色入侵，消除手臂/衣摆内侧的双重描边重影。
 *
 * 同时保留旧版截图到 hd_before_facefix.png 方便前后对比，然后刷新 hd_raw.png 供 stabilize_walks.mjs 跑帧间防抖。
 */

import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const root = process.cwd();
const I = require(path.join(root, 'plugins/pixel-hd/src/image.js'));
const C = require(path.join(root, 'plugins/pixel-hd/src/cleanup.js'));
const P = require(path.join(root, 'plugins/pixel-hd/src/palette.js'));
const Q = require(path.join(root, 'plugins/pixel-hd/src/qa.js'));

const FULL_DIR = path.join(root, 'art-hd', 'full');
const manifest = JSON.parse(fs.readFileSync(path.join(FULL_DIR, 'manifest.json'), 'utf8'));
const walks = manifest.items.filter((x) => x.kind === 'walk');

console.log(`Re-locking ${walks.length} walk sheets with optimalAlign + sameFamilyLock...`);

for (const e of walks) {
  const dir = path.join(FULL_DIR, e.category, e.id);
  const metaPath = path.join(dir, 'meta.json');
  const meta = JSON.parse(fs.readFileSync(metaPath, 'utf8'));
  const aiSheetPath = path.join(dir, 'ai_sheet.png');
  if (!fs.existsSync(aiSheetPath)) {
    console.log(`SKIP ${e.id}: no ai_sheet.png`);
    continue;
  }

  // Keep a backup of the previous HD sheet for before/after visual verification
  const hdPath = path.join(dir, 'hd.png');
  const prevBak = path.join(dir, 'hd_before_facefix.png');
  if (!fs.existsSync(prevBak) && fs.existsSync(hdPath)) {
    fs.copyFileSync(hdPath, prevBak);
  }

  const orig = I.readImage(path.join(dir, 'orig.png'));
  const ai = I.readImage(aiSheetPath);
  const richPalette = P.buildLockedPalette([orig], { shadeColors: 48 });
  fs.writeFileSync(path.join(dir, 'palette.json'), JSON.stringify(P.toJson(richPalette), null, 2));

  const { cols, rows, frameW: fw, frameH: fh } = meta;
  const cw = Math.floor(ai.w / cols);
  const ch = Math.floor(ai.h / rows);

  // Measure old average colorMatch
  const oldFs = Object.values(meta.qa?.frames || {});
  const oldCm = oldFs.length ? oldFs.reduce((s, f) => s + (f.metrics?.colorMatch || 0), 0) / oldFs.length : 0;

  const sheet = I.create(orig.w * 2, orig.h * 2);
  const frameQas = {};
  let passCount = 0;
  let newCmSum = 0;

  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      const fid = `r${r}c${c}`;
      const origF = I.readImage(path.join(dir, 'orig_frames', `${fid}.png`));
      const baseF = I.readImage(path.join(dir, 'base_frames', `${fid}.png`));
      const aiCell = I.crop(ai, c * cw, r * ch, cw, ch);

      const res = C.cleanupFrame(aiCell, baseF, richPalette, {
        lockSilhouette: true,
        lockOutline: true,
        optimalAlign: true,
        sameFamilyLock: true,
        familyDist: 0.24,
        neighborSwapDist: 0.16,
      });

      const qaRaw = Q.measure(res.img, origF, richPalette, 2, {
        silhouette: 0.9,
        colorMatch: 0.75,
        colorBalance: 0.8,
        palette: 0.99,
      });
      const qa = { metrics: qaRaw.metrics, pass: qaRaw.pass, failed: qaRaw.failed };
      frameQas[fid] = qa;
      if (qa.pass) passCount++;
      newCmSum += qa.metrics.colorMatch || 0;

      I.writePng(path.join(dir, 'hd_frames', `${fid}.png`), res.img);
      I.blit(sheet, res.img, c * fw * 2, r * fh * 2);
    }
  }

  // Write both hd_raw.png (un-stabilized) and hd.png (ready for stabilize_walks.mjs)
  I.writePng(path.join(dir, 'hd_raw.png'), sheet);
  I.writePng(hdPath, sheet);

  meta.qa = {
    pass: passCount === cols * rows,
    passedFrames: passCount,
    totalFrames: cols * rows,
    frames: frameQas,
    faceSafeRelocked: true,
  };
  fs.writeFileSync(metaPath, JSON.stringify(meta, null, 2));

  const newCm = newCmSum / (cols * rows);
  console.log(
    `${e.id.padEnd(8)} (${(meta.name || '').padEnd(7)}) | colorMatch: ${(oldCm * 100).toFixed(1)}% -> ${(newCm * 100).toFixed(1)}% | qaPass: ${passCount}/${cols * rows}`
  );
}
