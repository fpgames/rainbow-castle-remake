#!/usr/bin/env node
/**
 * 将全游戏 97 项 HD-2D 2x 高清资产安全接入 Unity 工程的平行目录 unity/Assets/Resources/HD/
 *
 * 严格遵循「绝不删除、绝不覆盖 unity/Assets/Resources/Retro/ 原版素材」原则：
 *   - unity/Assets/Resources/Retro/  保持 100% 原汁原味（2006 原版 1x 像素）
 *   - unity/Assets/Resources/HD/     与 Retro/ 保持 1:1 镜像路径（HD-2D 2x 像素锁格 + 防抖）
 *     - HD/sprite/{id}.png   (24 个：5 主角 + 12 NPC + 7 特殊精灵)
 *     - HD/fighter/{id}.png  (44 个：39 怪物 + 5 主角战斗图)
 *     - HD/mappic/{id}.png   (3 个：地图瓦片集)
 *     - HD/props/{name}.png  (26 个：3D 场景立体道具)
 */

import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const root = process.cwd();
const I = require(path.join(root, 'plugins/pixel-hd/src/image.js'));

const FULL_DIR = path.join(root, 'art-hd', 'full');
const RETRO_ROOT = path.join(root, 'unity', 'Assets', 'Resources', 'Retro');
const HD_ROOT = path.join(root, 'unity', 'Assets', 'Resources', 'HD');

function ensureDir(d) {
  fs.mkdirSync(d, { recursive: true });
}

const manifest = JSON.parse(fs.readFileSync(path.join(FULL_DIR, 'manifest.json'), 'utf8'));

let published = 0;
let dimErrors = 0;
const counts = { sprite: 0, fighter: 0, mappic: 0, props: 0 };

function publishPair(hdSrcPath, retroRelPath) {
  // retroRelPath looks like "unity/Assets/Resources/Retro/sprite/1.png"
  const norm = retroRelPath.replace(/\\/g, '/');
  const marker = 'unity/Assets/Resources/Retro/';
  const idx = norm.indexOf(marker);
  if (idx < 0) throw new Error(`Unexpected sourceFile path: ${retroRelPath}`);
  const subRel = norm.slice(idx + marker.length); // e.g. "sprite/1.png"
  const subDir = subRel.split('/')[0];

  const retroAbs = path.join(RETRO_ROOT, subRel);
  const hdDstAbs = path.join(HD_ROOT, subRel);

  if (!fs.existsSync(retroAbs)) {
    throw new Error(`Original Retro file missing (safety check): ${retroAbs}`);
  }
  if (!fs.existsSync(hdSrcPath)) {
    throw new Error(`HD output missing: ${hdSrcPath}`);
  }

  const origImg = I.readImage(retroAbs);
  const hdImg = I.readImage(hdSrcPath);
  if (hdImg.w !== origImg.w * 2 || hdImg.h !== origImg.h * 2) {
    dimErrors++;
    console.error(`DIM MISMATCH ${subRel}: orig=${origImg.w}x${origImg.h} hd=${hdImg.w}x${hdImg.h}`);
  }

  ensureDir(path.dirname(hdDstAbs));
  fs.copyFileSync(hdSrcPath, hdDstAbs);
  published++;
  if (counts[subDir] !== undefined) counts[subDir]++;
}

for (const entry of manifest.items) {
  const dir = path.join(FULL_DIR, entry.category, entry.id);
  const meta = JSON.parse(fs.readFileSync(path.join(dir, 'meta.json'), 'utf8'));

  if (meta.kind === 'props_atlas') {
    for (const pe of meta.entries || []) {
      publishPair(path.join(dir, 'hd_props', pe.file), pe.sourceFile);
    }
  } else {
    publishPair(path.join(dir, 'hd.png'), meta.sourceFile);
  }
}

// Double-check every single file in Retro/ has a 1:1 mirror in HD/
let retroTotal = 0;
let missingMirrors = 0;
for (const sub of ['sprite', 'fighter', 'mappic', 'props']) {
  const rDir = path.join(RETRO_ROOT, sub);
  for (const f of fs.readdirSync(rDir)) {
    if (!f.endsWith('.png')) continue;
    retroTotal++;
    const hFile = path.join(HD_ROOT, sub, f);
    if (!fs.existsSync(hFile)) {
      missingMirrors++;
      console.error(`MISSING HD MIRROR: ${sub}/${f}`);
    }
  }
}

console.log(JSON.stringify({
  ok: dimErrors === 0 && missingMirrors === 0,
  published,
  retroTotal,
  counts,
  dimErrors,
  missingMirrors,
  retroUntouched: true,
}, null, 2));

if (dimErrors > 0 || missingMirrors > 0) {
  process.exit(1);
}
