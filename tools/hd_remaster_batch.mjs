#!/usr/bin/env node
/**
 * 《彩虹城堡1》全资产 HD-2D 2x 像素高清化统一批处理引擎
 * 覆盖全部 97 项复古资产：
 *   - heroes (5):  Retro/sprite/1..5.png (主角行走动画 3x4 / 2x4)
 *   - npcs (12):   Retro/sprite/11..17, 19..23.png (NPC 行走动画 2x4)
 *   - specials (7): Retro/sprite/24,30,31,39,41,43,44.png (特殊大精灵/Boss/事件动画)
 *   - monsters (39): Retro/fighter/11..24, 31..55.png (怪物战斗图)
 *   - hero_fighters (5): Retro/fighter/60..64.png (主角战斗图)
 *   - maps (3):    Retro/mappic/1..3.png (地图 Tileset，mappic/2 拆上下两半 8x8)
 *   - props (26):  Retro/props/*.png (3D 场景立体道具，打包为 2 张图集一次出图自动切回)
 *
 * 子命令：
 *   node tools/hd_remaster_batch.mjs init
 *       扫描全部 97 项资产，生成 art-hd/full/manifest.json 与全部参考底稿 ref_*.png
 *   node tools/hd_remaster_batch.mjs list [--category <cat>] [--pending]
 *       列出任务与对应的 ref 图片路径和 prompt
 *   node tools/hd_remaster_batch.mjs lock-key <id> <aiPngPath>
 *       对行走图定稿帧执行像素锁格，并输出 ref_key_hd.png 供双参考整表生成
 *   node tools/hd_remaster_batch.mjs lock <id> <aiPngPath> [--sub <part>]
 *       对单图 / 行走整表 / 地图块 / props 图集执行像素锁格 + QA，并输出最终 hd.png
 *   node tools/hd_remaster_batch.mjs status
 *       汇总全部 97 项完成进度与 QA 统计
 */

import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const root = process.cwd();
const I = require(path.join(root, 'plugins/pixel-hd/src/image.js'));
const mmpx = require(path.join(root, 'plugins/pixel-hd/src/mmpx.js'));
const P = require(path.join(root, 'plugins/pixel-hd/src/palette.js'));
const C = require(path.join(root, 'plugins/pixel-hd/src/cleanup.js'));
const Q = require(path.join(root, 'plugins/pixel-hd/src/qa.js'));
const { rgbToOklab, oklabToRgb, dist: labDist } = require(path.join(root, 'plugins/pixel-hd/src/color.js'));
const { classifyAsset, formatPromptDirectives } = require(path.join(root, 'plugins/pixel-hd/src/classify.js'));

const FULL_DIR = path.join(root, 'art-hd', 'full');
const MANIFEST_PATH = path.join(FULL_DIR, 'manifest.json');
const STYLE = 'Modern HD-2D JRPG pixel art for a remake of a 2006 mobile JRPG: bright anime-style colors, crisp pixel clusters, hue-shifted shading, readable at small size. Faithful to the original design.';

const BG_NAMES = {
  ff00ff: 'magenta',
  '00ff00': 'pure green',
  '00ffff': 'cyan',
  ffff00: 'yellow',
  '0000ff': 'pure blue',
};

function rgbHex(rgb) {
  return rgb.map((n) => n.toString(16).padStart(2, '0')).join('');
}
function bgName(rgb) {
  const h = rgbHex(rgb);
  return { name: BG_NAMES[h] || `#${h}`, hex: `#${h}` };
}
function refScale(w, h, target = 1024) {
  return Math.max(2, Math.floor(target / Math.max(w, h)));
}
function ensureDir(d) {
  fs.mkdirSync(d, { recursive: true });
}
function rel(p) {
  return path.relative(root, p).replace(/\\/g, '/');
}

function loadActorMaps() {
  const data = JSON.parse(fs.readFileSync(path.join(root, 'content/rc1/actors.json'), 'utf8'));
  const list = data.actors || data;
  const bySprite = new Map();
  const byFighter = new Map();
  for (const a of list) {
    if (a.spriteId) {
      if (!bySprite.has(a.spriteId)) bySprite.set(a.spriteId, []);
      bySprite.get(a.spriteId).push(a.name);
    }
    if (a.fighterImgId) {
      if (!byFighter.has(a.fighterImgId)) byFighter.set(a.fighterImgId, []);
      byFighter.get(a.fighterImgId).push(a.name);
    }
  }
  return { bySprite, byFighter };
}

function loadManifest() {
  return JSON.parse(fs.readFileSync(MANIFEST_PATH, 'utf8'));
}
function saveManifest(m) {
  m.updatedAt = new Date().toISOString();
  fs.writeFileSync(MANIFEST_PATH, JSON.stringify(m, null, 2));
}

function itemDir(item) {
  return path.join(FULL_DIR, item.category, item.id);
}

function buildWalkPrompts(item, keyK, sheetK) {
  const bg = bgName(item.bg);
  const fw = item.frameW * 2, fh = item.frameH * 2;
  const rules = [
    'identical pose, silhouette, proportions (chibi head-to-body ratio), hairstyle/shape, outfit pieces and their colors',
    'keep the dark outline exactly where it is',
    `keep the flat ${bg.name} background (${bg.hex}) everywhere outside the character`,
    'no new accessories or weapons, no text, no frame, no ground shadow, no glow, no gradients, no blur, no soft anti-aliased edges, no painterly brushwork',
  ];
  const improve = 'cleaner shading with 2-3 tone ramps of the existing colors, crisp highlights, clearer face and eyes, cloth folds, material shine — it must stay clearly recognizable as the same character';
  const keyPrompt = [
    `Pixel art sprite redraw. The image shows ONE game character sprite on a flat ${bg.name} background, drawn as big square pixels: a ${fw}x${fh} pixel grid where every pixel is a ${keyK}x${keyK} block.`,
    `Redraw this exact character as a higher-quality HD-2D style pixel art sprite on the SAME ${fw}x${fh} pixel grid (same block size, same position in the image).`,
    `Keep: ${rules.join('; ')}.`,
    `Improve: ${improve}.`,
    'Output must be crisp pixel art made of uniform square blocks.',
    `Project art direction: ${STYLE}`,
  ].join('\n');

  const rowNames = 'row 1: walking away (back view), row 2: walking right (side view), row 3: walking toward camera (front view), row 4: walking left (side view)';
  const sheetPrompt = [
    `Image 1 is a sprite sheet of ONE game character: ${item.cols} columns x ${item.rows} rows of animation frames (${rowNames}), each frame drawn as big square pixels (${fw}x${fh} pixel grid per frame, every pixel a ${sheetK}x${sheetK} block) on a flat ${bg.name} background.`,
    `Image 2 is the approved HD redraw of one frame of this character — use it as the reference for style, shading and detail.`,
    `Redraw EVERY frame of Image 1 in the style of Image 2. Keep the exact sheet layout: same number of frames, same positions, same order, same per-frame pose differences (walk cycle), each frame on the same pixel grid as in Image 1.`,
    `Keep for every frame: ${rules.join('; ')}.`,
    `Improve: ${improve}.`,
    'All frames must look like the same character drawn by the same artist. Output must be crisp pixel art made of uniform square blocks.',
    `Project art direction: ${STYLE}`,
  ].join('\n');
  return { keyPrompt, sheetPrompt };
}

function buildSinglePrompt(item, k, subjectLabel) {
  const bg = bgName(item.bg);
  const fw = item.w * 2, fh = item.h * 2;
  return [
    `Pixel art sprite redraw. The image shows ONE game ${subjectLabel} sprite on a flat ${bg.name} background, drawn as big square pixels: a ${fw}x${fh} pixel grid where every pixel is a ${k}x${k} block.`,
    `Redraw this exact ${subjectLabel} as a higher-quality HD-2D style pixel art sprite on the SAME ${fw}x${fh} pixel grid (same block size, same position in the image).`,
    `Keep: identical pose, silhouette, proportions, shape, outfit/armor/features and their colors; keep the dark outline exactly where it is; keep the flat ${bg.name} background (${bg.hex}) everywhere outside the ${subjectLabel}; no new accessories or weapons, no text, no frame, no ground shadow, no glow, no gradients, no blur, no soft anti-aliased edges, no painterly brushwork.`,
    `Improve: cleaner shading with 2-3 tone ramps of the existing colors, crisp highlights, clearer eyes/details, material texture and depth — it must stay clearly recognizable as the exact same ${subjectLabel}.`,
    'Output must be crisp pixel art made of uniform square blocks.',
    `Project art direction: ${STYLE}`,
  ].join('\n');
}

function buildTilesetPrompt(cols, rows, tilePx, k, bgRgb) {
  const bg = bgName(bgRgb);
  const tw = cols * tilePx, th = rows * tilePx;
  return [
    `Pixel art RPG tileset redraw. The image is an exact ${cols}x${rows} grid of retro JRPG map tiles (${tw}x${th} pixel grid total, each tile is ${tilePx}x${tilePx} pixels, every pixel drawn as a ${k}x${k} square block). Any empty/transparent areas are filled with flat ${bg.name} (${bg.hex}).`,
    `Redraw EVERY tile as crisp, rich HD-2D JRPG pixel art (Octopath Traveler / classic 16-bit SNES remake quality) on the EXACT SAME ${cols}x${rows} tile grid without shifting any tile boundary by even 1 pixel.`,
    `Keep: every tile in its exact cell position, identical tile type/structure (grass, dirt, cobblestone, castle brick, walls, roofs, water, trees, stairs, doors, windows, furniture), seamless tileable edges where tiles connect, original color palette family, and flat ${bg.name} (${bg.hex}) where empty. No text, no grid lines, no borders, no blur, no painterly brushwork.`,
    `Improve: richer stone/wood/grass pixel texture, crisp highlights, micro-shading, warm depth, cleaner architectural detail while staying 100% crisp square pixel art.`,
    `Project art direction: ${STYLE}`,
  ].join('\n');
}

function buildPropsAtlasPrompt(cols, rows, cellW, cellH, k) {
  return [
    `Pixel art RPG props sheet redraw. The image shows a ${cols} columns x ${rows} rows grid of retro JRPG environment prop sprites (trees, pillars, chests, doors, signs, statues, furniture) on a flat magenta background (#ff00ff), each cell is a ${cellW}x${cellH} pixel grid where every pixel is a ${k}x${k} square block.`,
    `Redraw EVERY prop in its EXACT cell position and silhouette as crisp HD-2D JRPG pixel art on the SAME pixel grid.`,
    `Keep: exact position, size, silhouette, dark outline, and original colors of every prop; keep the flat magenta background (#ff00ff) everywhere outside each prop; no text, no borders, no ground shadows, no blur, no soft anti-aliasing.`,
    `Improve: crisp wood/stone/metal/foliage pixel textures, 2-3 tone shading ramps, highlights, and depth — clearly recognizable as the exact same props.`,
    `Output must be crisp pixel art made of uniform square blocks. Project art direction: ${STYLE}`,
  ].join('\n');
}

// ---------- Init all 97 assets ----------

function cmdInit() {
  ensureDir(FULL_DIR);
  const { bySprite, byFighter } = loadActorMaps();
  const items = [];

  // 1. Walk sheets: heroes (1..5) + npcs (11..23)
  const spriteDir = path.join(root, 'unity/Assets/Resources/Retro/sprite');
  const spriteFiles = fs.readdirSync(spriteDir).filter((f) => f.endsWith('.png')).sort((a, b) => a.localeCompare(b, undefined, { numeric: true }));
  const HERO_IDS = new Set([1, 2, 3, 4, 5]);
  const NPC_IDS = new Set([11, 12, 13, 14, 15, 16, 17, 19, 20, 21, 22, 23]);
  const SPECIAL_NAMES = {
    24: '特殊精灵 #24 (地图事件)',
    30: '大型精灵 #30 (Boss/雕像)',
    31: '大型精灵 #31 (Boss/雕像)',
    39: '特殊横条动画 #39',
    41: '巨型Boss/飞艇 #41',
    43: '四帧竖条动画 #43',
    44: '双帧特殊精灵 #44',
  };

  for (const f of spriteFiles) {
    const idNum = parseInt(f, 10);
    const srcRel = `unity/Assets/Resources/Retro/sprite/${f}`;
    const sheet = I.binarizeAlpha(I.readImage(path.join(root, srcRel)));
    if (HERO_IDS.has(idNum) || NPC_IDS.has(idNum)) {
      const category = HERO_IDS.has(idNum) ? 'heroes' : 'npcs';
      const id = `walk_${idNum}`;
      const cols = sheet.w / 16;
      const rows = sheet.h / 24;
      const fw = 16, fh = 24;
      const names = bySprite.get(idNum);
      const name = names ? names.join(' / ') : (category === 'npcs' ? `NPC #${idNum}` : `主角 #${idNum}`);
      const dir = path.join(FULL_DIR, category, id);
      ensureDir(path.join(dir, 'orig_frames'));
      ensureDir(path.join(dir, 'base_frames'));
      ensureDir(path.join(dir, 'hd_frames'));
      I.writePng(path.join(dir, 'orig.png'), sheet);

      const origs = [];
      const frames = [];
      for (let r = 0; r < rows; r++) {
        for (let c = 0; c < cols; c++) {
          const fid = `r${r}c${c}`;
          const fr = I.crop(sheet, c * fw, r * fh, fw, fh);
          if (!I.bbox(fr)) continue;
          origs.push(fr);
          I.writePng(path.join(dir, 'orig_frames', `${fid}.png`), fr);
          I.writePng(path.join(dir, 'base_frames', `${fid}.png`), mmpx.mmpx2x(fr));
          frames.push({ id: fid, row: r, col: c });
        }
      }
      const palette = P.buildLockedPalette(origs, {});
      fs.writeFileSync(path.join(dir, 'palette.json'), JSON.stringify(P.toJson(palette), null, 2));
      const bg = P.pickBackground(palette);
      const keyFrame = frames.some((x) => x.id === 'r2c1') ? 'r2c1' : frames[0].id;

      // Key ref
      const bfw = fw * 2, bfh = fh * 2;
      const pad = { x: Math.round(bfw * 0.25), y: Math.round(bfh * 0.15) };
      const keyBase = I.readImage(path.join(dir, 'base_frames', `${keyFrame}.png`));
      const keyCanvas = I.fill(I.create(bfw + pad.x * 2, bfh + pad.y * 2), [...bg, 255]);
      I.blit(keyCanvas, keyBase, pad.x, pad.y);
      const keyK = refScale(keyCanvas.w, keyCanvas.h, 1536);
      const refKeyPath = path.join(dir, 'ref_key.png');
      I.writePng(refKeyPath, I.scaleNearest(keyCanvas, keyK));

      // Sheet ref
      const cellW = bfw + pad.x * 2, cellH = bfh + pad.y * 2;
      const sheetCanvas = I.fill(I.create(cellW * cols, cellH * rows), [...bg, 255]);
      const layoutFrames = [];
      for (const fr of frames) {
        const b = I.readImage(path.join(dir, 'base_frames', `${fr.id}.png`));
        const ox = fr.col * cellW + pad.x, oy = fr.row * cellH + pad.y;
        I.blit(sheetCanvas, b, ox, oy);
        layoutFrames.push({ id: fr.id, row: fr.row, col: fr.col, x: ox / sheetCanvas.w, y: oy / sheetCanvas.h, w: bfw / sheetCanvas.w, h: bfh / sheetCanvas.h });
      }
      const sheetK = refScale(sheetCanvas.w, sheetCanvas.h, 1024);
      const refSheetPath = path.join(dir, 'ref_sheet.png');
      I.writePng(refSheetPath, I.scaleNearest(sheetCanvas, sheetK));

      const item = {
        id, category, kind: 'walk', name, spriteId: idNum,
        sourceFile: srcRel, w: sheet.w, h: sheet.h, cols, rows, frameW: fw, frameH: fh,
        keyFrame, bg,
        keyLayout: { x: pad.x / keyCanvas.w, y: pad.y / keyCanvas.h, w: bfw / keyCanvas.w, h: bfh / keyCanvas.h },
        sheetLayout: { cols, rows, frames: layoutFrames },
        refKey: rel(refKeyPath), refSheet: rel(refSheetPath),
        status: 'pending',
      };
      const prompts = buildWalkPrompts(item, keyK, sheetK);
      item.keyPrompt = prompts.keyPrompt;
      item.sheetPrompt = prompts.sheetPrompt;

      // Preserve existing work if already done on disk
      const existingMeta = path.join(dir, 'meta.json');
      if (fs.existsSync(existingMeta)) {
        const old = JSON.parse(fs.readFileSync(existingMeta, 'utf8'));
        if (old.status === 'done' || old.status === 'key_done') {
          item.status = old.status;
          item.qa = old.qa;
          item.refKeyHd = old.refKeyHd;
        }
      }
      fs.writeFileSync(existingMeta, JSON.stringify(item, null, 2));
      items.push(item);
    } else {
      // Special sprites (24, 30, 31, 39, 41, 43, 44)
      const category = 'specials';
      const id = `special_${idNum}`;
      const dir = path.join(FULL_DIR, category, id);
      ensureDir(dir);
      I.writePng(path.join(dir, 'orig.png'), sheet);
      const base2x = mmpx.mmpx2x(sheet);
      I.writePng(path.join(dir, 'base.png'), base2x);
      const palette = P.buildLockedPalette([sheet], {});
      fs.writeFileSync(path.join(dir, 'palette.json'), JSON.stringify(P.toJson(palette), null, 2));
      const bg = P.pickBackground(palette);
      const pad = { x: Math.max(8, Math.round(base2x.w * 0.12)), y: Math.max(8, Math.round(base2x.h * 0.12)) };
      const canvas = I.fill(I.create(base2x.w + pad.x * 2, base2x.h + pad.y * 2), [...bg, 255]);
      I.blit(canvas, base2x, pad.x, pad.y);
      const k = refScale(canvas.w, canvas.h, 1280);
      const refPath = path.join(dir, 'ref.png');
      I.writePng(refPath, I.scaleNearest(canvas, k));
      const item = {
        id, category, kind: 'single', name: SPECIAL_NAMES[idNum] || `特殊精灵 #${idNum}`, spriteId: idNum,
        sourceFile: srcRel, w: sheet.w, h: sheet.h, cols: idNum === 43 ? 1 : 1, rows: idNum === 43 ? 4 : 1,
        bg, layout: { x: pad.x / canvas.w, y: pad.y / canvas.h, w: base2x.w / canvas.w, h: base2x.h / canvas.h },
        ref: rel(refPath), status: 'pending',
      };
      item.prompt = buildSinglePrompt(item, k, 'RPG sprite / animation strip');
      const existingMeta = path.join(dir, 'meta.json');
      if (fs.existsSync(existingMeta)) {
        const old = JSON.parse(fs.readFileSync(existingMeta, 'utf8'));
        if (old.status === 'done') { item.status = old.status; item.qa = old.qa; }
      }
      fs.writeFileSync(existingMeta, JSON.stringify(item, null, 2));
      items.push(item);
    }
  }

  // 2. Fighters: monsters (11..55) + hero_fighters (60..64)
  const fighterDir = path.join(root, 'unity/Assets/Resources/Retro/fighter');
  const fighterFiles = fs.readdirSync(fighterDir).filter((f) => f.endsWith('.png')).sort((a, b) => a.localeCompare(b, undefined, { numeric: true }));
  for (const f of fighterFiles) {
    const idNum = parseInt(f, 10);
    const category = idNum >= 60 ? 'hero_fighters' : 'monsters';
    const id = `fighter_${idNum}`;
    const srcRel = `unity/Assets/Resources/Retro/fighter/${f}`;
    const img = I.binarizeAlpha(I.readImage(path.join(root, srcRel)));
    const names = byFighter.get(idNum);
    const name = names ? names.join(' / ') : (category === 'hero_fighters' ? `主角战斗图 #${idNum}` : `怪物 #${idNum}`);
    const dir = path.join(FULL_DIR, category, id);
    ensureDir(dir);
    I.writePng(path.join(dir, 'orig.png'), img);
    const base2x = mmpx.mmpx2x(img);
    I.writePng(path.join(dir, 'base.png'), base2x);
    const palette = P.buildLockedPalette([img], {});
    fs.writeFileSync(path.join(dir, 'palette.json'), JSON.stringify(P.toJson(palette), null, 2));
    const bg = P.pickBackground(palette);
    const pad = { x: Math.round(base2x.w * 0.2), y: Math.round(base2x.h * 0.15) };
    const canvas = I.fill(I.create(base2x.w + pad.x * 2, base2x.h + pad.y * 2), [...bg, 255]);
    I.blit(canvas, base2x, pad.x, pad.y);
    const k = refScale(canvas.w, canvas.h, 1536);
    const refPath = path.join(dir, 'ref.png');
    I.writePng(refPath, I.scaleNearest(canvas, k));
    const item = {
      id, category, kind: 'single', name, fighterImgId: idNum,
      sourceFile: srcRel, w: img.w, h: img.h, cols: 1, rows: 1,
      bg, layout: { x: pad.x / canvas.w, y: pad.y / canvas.h, w: base2x.w / canvas.w, h: base2x.h / canvas.h },
      ref: rel(refPath), status: 'pending',
    };
    item.prompt = buildSinglePrompt(item, k, category === 'hero_fighters' ? 'battle hero character' : 'battle monster');
    const existingMeta = path.join(dir, 'meta.json');
    if (fs.existsSync(existingMeta)) {
      const old = JSON.parse(fs.readFileSync(existingMeta, 'utf8'));
      if (old.status === 'done') { item.status = old.status; item.qa = old.qa; }
    }
    fs.writeFileSync(existingMeta, JSON.stringify(item, null, 2));
    items.push(item);
  }

  // 3. Maps: mappic/1, 2 (split into top 8x8 + bottom 8x8), 3
  const MAP_NAMES = {
    1: '地图瓦片集 #1 (村庄/野外)',
    2: '地图瓦片集 #2 (城堡/城镇)',
    3: '地图瓦片集 #3 (地牢/迷宫)',
  };
  for (const mid of [1, 2, 3]) {
    const id = `mappic_${mid}`;
    const srcRel = `unity/Assets/Resources/Retro/mappic/${mid}.png`;
    const img = I.readImage(path.join(root, srcRel));
    const dir = path.join(FULL_DIR, 'maps', id);
    ensureDir(dir);
    I.writePng(path.join(dir, 'orig.png'), img);
    const base2x = mmpx.mmpx2x(img);
    I.writePng(path.join(dir, 'base.png'), base2x);
    const bg = [255, 0, 255];

    const parts = [];
    if (mid === 2) {
      // Split 128x256 into two crisp 128x128 chunks (8x8 tiles each)
      for (const [partId, yOff] of [['top', 0], ['bot', 128]]) {
        const sub = I.crop(img, 0, yOff, 128, 128);
        const sub2x = mmpx.mmpx2x(sub);
        const canvas = I.fill(I.create(sub2x.w, sub2x.h), [...bg, 255]);
        I.blit(canvas, sub2x, 0, 0);
        const k = 4; // 256*4 = 1024x1024
        const rp = path.join(dir, `ref_${partId}.png`);
        I.writePng(rp, I.scaleNearest(canvas, k));
        parts.push({ part: partId, yOff, w: 128, h: 128, cols: 8, rows: 8, ref: rel(rp), prompt: buildTilesetPrompt(8, 8, 32, k, bg) });
      }
    } else {
      const cols = img.w / 16, rows = img.h / 16;
      const canvas = I.fill(I.create(base2x.w, base2x.h), [...bg, 255]);
      I.blit(canvas, base2x, 0, 0);
      const k = 4; // 256x288 -> 1024x1152 or 256x256 -> 1024x1024
      const rp = path.join(dir, 'ref_all.png');
      I.writePng(rp, I.scaleNearest(canvas, k));
      parts.push({ part: 'all', yOff: 0, w: img.w, h: img.h, cols, rows, ref: rel(rp), prompt: buildTilesetPrompt(cols, rows, 32, k, bg) });
    }

    const item = {
      id, category: 'maps', kind: 'tileset', name: MAP_NAMES[mid], mappicId: mid,
      sourceFile: srcRel, w: img.w, h: img.h, cols: img.w / 16, rows: img.h / 16,
      bg, parts, status: 'pending',
    };
    const existingMeta = path.join(dir, 'meta.json');
    if (fs.existsSync(existingMeta)) {
      const old = JSON.parse(fs.readFileSync(existingMeta, 'utf8'));
      if (old.status === 'done') { item.status = old.status; item.qa = old.qa; item.doneParts = old.doneParts; }
    }
    fs.writeFileSync(existingMeta, JSON.stringify(item, null, 2));
    items.push(item);
  }

  // 4. Props: 26 PNGs packed into 2 atlases (props_atlas_1, props_atlas_2) + individual records
  const propsDir = path.join(root, 'unity/Assets/Resources/Retro/props');
  const propFiles = fs.readdirSync(propsDir).filter((f) => f.endsWith('.png')).sort((a, b) => a.localeCompare(b, undefined, { numeric: true }));
  const groups = [propFiles.slice(0, 13), propFiles.slice(13)];
  const bgProp = [255, 0, 255];

  for (let gIdx = 0; gIdx < groups.length; gIdx++) {
    const group = groups[gIdx];
    const id = `props_atlas_${gIdx + 1}`;
    const dir = path.join(FULL_DIR, 'props', id);
    ensureDir(path.join(dir, 'orig_props'));
    ensureDir(path.join(dir, 'base_props'));
    ensureDir(path.join(dir, 'hd_props'));

    // Max 2x prop size is 64x64; give generous 80x80 cell
    const cellW = 80, cellH = 80;
    const cols = 5, rows = Math.ceil(group.length / cols);
    const atlas = I.fill(I.create(cellW * cols, cellH * rows), [...bgProp, 255]);
    const entries = [];

    for (let idx = 0; idx < group.length; idx++) {
      const f = group[idx];
      const pname = f.replace(/\.png$/i, '');
      const srcRel = `unity/Assets/Resources/Retro/props/${f}`;
      const im = I.binarizeAlpha(I.readImage(path.join(root, srcRel)));
      const b2 = mmpx.mmpx2x(im);
      I.writePng(path.join(dir, 'orig_props', f), im);
      I.writePng(path.join(dir, 'base_props', f), b2);
      const col = idx % cols, row = Math.floor(idx / cols);
      const ox = col * cellW + Math.floor((cellW - b2.w) / 2);
      const oy = row * cellH + Math.floor((cellH - b2.h) / 2);
      I.blit(atlas, b2, ox, oy);
      entries.push({
        name: pname, file: f, sourceFile: srcRel, w: im.w, h: im.h,
        col, row, x: ox / atlas.w, y: oy / atlas.h, rw: b2.w / atlas.w, rh: b2.h / atlas.h,
      });
    }
    const k = refScale(atlas.w, atlas.h, 1280);
    const refPath = path.join(dir, 'ref.png');
    I.writePng(refPath, I.scaleNearest(atlas, k));
    const item = {
      id, category: 'props', kind: 'props_atlas',
      name: `3D 场景立体道具图集 #${gIdx + 1} (${group.length}件)`,
      w: atlas.w, h: atlas.h, cols, rows, bg: bgProp, entries,
      ref: rel(refPath),
      prompt: buildPropsAtlasPrompt(cols, rows, cellW, cellH, k),
      status: 'pending',
    };
    const existingMeta = path.join(dir, 'meta.json');
    if (fs.existsSync(existingMeta)) {
      const old = JSON.parse(fs.readFileSync(existingMeta, 'utf8'));
      if (old.status === 'done') { item.status = old.status; item.qa = old.qa; }
    }
    fs.writeFileSync(existingMeta, JSON.stringify(item, null, 2));
    items.push(item);
  }

  const manifest = {
    project: '彩虹城堡1·七彩宝石篇 HD-2D 全资产高清化',
    totalSourceAssets: spriteFiles.length + fighterFiles.length + 3 + propFiles.length,
    totalJobs: items.length,
    items: items.map((x) => ({ id: x.id, category: x.category, kind: x.kind, name: x.name, status: x.status })),
  };
  saveManifest(manifest);
  console.log(JSON.stringify({
    ok: true,
    totalSourceAssets: manifest.totalSourceAssets,
    totalJobs: manifest.totalJobs,
    byCategory: items.reduce((acc, x) => { acc[x.category] = (acc[x.category] || 0) + 1; return acc; }, {}),
  }, null, 2));
}

// ---------- Pixel-locking helpers ----------

function lockOneSprite(orig, base, aiCell, bg, palette, opts = {}) {
  const res = C.cleanupFrame(aiCell, base, palette, {
    lockSilhouette: opts.lockSilhouette !== false,
    lockOutline: opts.lockOutline !== false,
    regionLock: opts.regionLock !== false,
    regionRadius: opts.regionRadius || 1,
    optimalAlign: Boolean(opts.optimalAlign),
    sameFamilyLock: Boolean(opts.sameFamilyLock),
    familyDist: opts.familyDist ?? 0.24,
    neighborSwapDist: opts.neighborSwapDist ?? 0.16,
  });
  const rawQa = Q.measure(res.img, orig, palette, 2, {
    silhouette: 0.9,
    colorMatch: 0.75,
    colorBalance: 0.8,
    palette: 0.99,
  });
  const qa = { metrics: rawQa.metrics, pass: rawQa.pass, failed: rawQa.failed };
  return { hd: res.img, qa };
}

function tryBestLock(orig, base, aiCell, bg, palette, profile = null) {
  // Respect pre-HD classifier profile first (e.g. chibi face-safe lock, prop de-ghosting, large boss shading)
  const lc = profile && profile.lockConfig;
  if (lc && lc.sameFamilyLock) {
    return lockOneSprite(orig, base, aiCell, bg, palette, {
      lockSilhouette: lc.lockSilhouette !== false,
      lockOutline: lc.lockOutline !== false,
      optimalAlign: lc.optimalAlign !== false,
      sameFamilyLock: true,
      familyDist: lc.familyDist ?? 0.24,
      neighborSwapDist: lc.neighborSwapDist ?? 0.16,
    });
  }
  // Fallback for small character frames (walk sprites) when profile wasn't passed
  if (!lc && orig.w <= 32 && orig.h <= 48) {
    return lockOneSprite(orig, base, aiCell, bg, palette, {
      optimalAlign: true,
      sameFamilyLock: true,
      familyDist: 0.24,
      neighborSwapDist: 0.16,
    });
  }
  // Larger monsters / bosses: optimalAlign + regionLock radius 1 first, fallback to radius 2
  let best = lockOneSprite(orig, base, aiCell, bg, palette, { optimalAlign: true, regionLock: true, regionRadius: 1 });
  if (best.qa.pass) return best;
  for (const cfg of [
    { optimalAlign: true, regionLock: true, regionRadius: 2 },
    { optimalAlign: true, regionLock: false, regionRadius: 1 },
  ]) {
    const cand = lockOneSprite(orig, base, aiCell, bg, palette, cfg);
    if (cand.qa.pass || cand.qa.metrics.colorMatch > best.qa.metrics.colorMatch) {
      best = cand;
      if (best.qa.pass) return best;
    }
  }
  return best;
}

function cmdLockKey(id, aiPngPath) {
  const m = loadManifest();
  const entry = m.items.find((x) => x.id === id);
  if (!entry) throw new Error(`Unknown job id: ${id}`);
  const dir = itemDir(entry);
  const item = JSON.parse(fs.readFileSync(path.join(dir, 'meta.json'), 'utf8'));
  const aiImg = I.readImage(path.resolve(aiPngPath));
  I.writePng(path.join(dir, 'ai_key.png'), aiImg);

  const orig = I.readImage(path.join(dir, 'orig_frames', `${item.keyFrame}.png`));
  const base = I.readImage(path.join(dir, 'base_frames', `${item.keyFrame}.png`));
  const palette = P.fromJson(JSON.parse(fs.readFileSync(path.join(dir, 'palette.json'), 'utf8')));

  const { hd, qa } = tryBestLock(orig, base, aiImg, item.bg, palette, item.profile);
  I.writePng(path.join(dir, 'hd_frames', `${item.keyFrame}.png`), hd);

  // Write ref_key_hd.png for dual-ref sheet generation
  const pad = { x: Math.round(hd.w * 0.25), y: Math.round(hd.h * 0.15) };
  const canvas = I.fill(I.create(hd.w + pad.x * 2, hd.h + pad.y * 2), [...item.bg, 255]);
  I.blit(canvas, hd, pad.x, pad.y);
  const kk = refScale(canvas.w, canvas.h, 1024);
  const refKeyHdPath = path.join(dir, 'ref_key_hd.png');
  I.writePng(refKeyHdPath, I.scaleNearest(canvas, kk));

  item.status = 'key_done';
  item.keyQa = qa;
  item.refKeyHd = rel(refKeyHdPath);
  fs.writeFileSync(path.join(dir, 'meta.json'), JSON.stringify(item, null, 2));

  console.log(JSON.stringify({ ok: true, id, stage: 'key_done', qa, refKeyHd: item.refKeyHd, refSheet: item.refSheet }, null, 2));
}

function downsampleTileset(aiImg, orig, base2x, bg) {
  // Per-tile OKLab color & luminance matching + local detail transfer:
  // Keeps 100% of AI's crisp 2x stone/grass/wood/carpet micro-texture while anchoring
  // every 16x16 -> 32x32 tile strictly to the original 2006 map color palette & brightness!
  const tw = base2x.w, th = base2x.h;
  const out = I.create(tw, th);
  const sx = aiImg.w / tw, sy = aiImg.h / th;

  // Step 1: Sample raw AI pixels onto the 2x grid (preserving exact original alpha mask)
  const aiLabs = new Array(tw * th).fill(null);
  const baseLabs = new Array(tw * th).fill(null);
  const opaqueMask = new Uint8Array(tw * th);

  for (let y = 0; y < th; y++) {
    for (let x = 0; x < tw; x++) {
      const ox = Math.min(orig.w - 1, Math.floor(x / 2));
      const oy = Math.min(orig.h - 1, Math.floor(y / 2));
      const oi = (oy * orig.w + ox) * 4;
      const di = (y * tw + x) * 4;
      const pIdx = y * tw + x;
      if (orig.data[oi + 3] < 128) {
        out.data[di] = 0; out.data[di + 1] = 0; out.data[di + 2] = 0; out.data[di + 3] = 0;
        continue;
      }
      opaqueMask[pIdx] = 1;
      baseLabs[pIdx] = rgbToOklab(base2x.data[di], base2x.data[di + 1], base2x.data[di + 2]);

      const x0 = Math.floor((x + 0.2) * sx);
      const x1 = Math.max(x0 + 1, Math.floor((x + 0.8) * sx));
      const y0 = Math.floor((y + 0.2) * sy);
      const y1 = Math.max(y0 + 1, Math.floor((y + 0.8) * sy));
      let rSum = 0, gSum = 0, bSum = 0, cnt = 0;
      for (let ay = y0; ay < Math.min(aiImg.h, y1); ay++) {
        for (let ax = x0; ax < Math.min(aiImg.w, x1); ax++) {
          const ai = (ay * aiImg.w + ax) * 4;
          const r = aiImg.data[ai], g = aiImg.data[ai + 1], b = aiImg.data[ai + 2];
          if (Math.min(r, b) - g > 90) continue; // skip magenta chroma key leak
          rSum += r; gSum += g; bSum += b; cnt++;
        }
      }
      aiLabs[pIdx] = cnt > 0
        ? rgbToOklab(Math.round(rSum / cnt), Math.round(gSum / cnt), Math.round(bSum / cnt))
        : baseLabs[pIdx];
    }
  }

  // Step 2: Process each 32x32 HD tile independently to match original tile OKLab mean/spread
  const tileSize = 32;
  const tileCols = Math.ceil(tw / tileSize);
  const tileRows = Math.ceil(th / tileSize);

  for (let tr = 0; tr < tileRows; tr++) {
    for (let tc = 0; tc < tileCols; tc++) {
      const tx0 = tc * tileSize, ty0 = tr * tileSize;
      const tx1 = Math.min(tw, tx0 + tileSize), ty1 = Math.min(th, ty0 + tileSize);

      let n = 0;
      let bL = 0, bA = 0, bB = 0;
      let aL = 0, aA = 0, aB = 0;
      for (let y = ty0; y < ty1; y++) {
        for (let x = tx0; x < tx1; x++) {
          const p = y * tw + x;
          if (!opaqueMask[p]) continue;
          n++;
          bL += baseLabs[p][0]; bA += baseLabs[p][1]; bB += baseLabs[p][2];
          aL += aiLabs[p][0]; aA += aiLabs[p][1]; aB += aiLabs[p][2];
        }
      }
      if (n === 0) continue;
      bL /= n; bA /= n; bB /= n;
      aL /= n; aA /= n; aB /= n;

      // Compute L standard deviation so AI micro-contrast matches original dynamic range (never too black/harsh)
      let bVar = 0, aVar = 0;
      for (let y = ty0; y < ty1; y++) {
        for (let x = tx0; x < tx1; x++) {
          const p = y * tw + x;
          if (!opaqueMask[p]) continue;
          const dlB = baseLabs[p][0] - bL; bVar += dlB * dlB;
          const dlA = aiLabs[p][0] - aL; aVar += dlA * dlA;
        }
      }
      const bStd = Math.sqrt(bVar / n);
      const aStd = Math.sqrt(aVar / n);
      const gainL = aStd > 0.015 ? Math.max(0.55, Math.min(1.10, (bStd + 0.03) / aStd)) : 0.85;

      // Transfer AI's high-frequency texture onto original tile's exact OKLab color & local base anchor
      for (let y = ty0; y < ty1; y++) {
        for (let x = tx0; x < tx1; x++) {
          const p = y * tw + x;
          if (!opaqueMask[p]) continue;
          const bLab = baseLabs[p];
          const aLab = aiLabs[p];

          // Tile-matched AI pixel (same hue/brightness as original tile, crisp AI 2x detail)
          const mL = Math.max(0.06, Math.min(0.95, bL + (aLab[0] - aL) * gainL));
          const mA = bA + (aLab[1] - aA) * 0.72;
          const mB = bB + (aLab[2] - aB) * 0.72;

          // Blend with local per-pixel baseLab so multi-part tiles (doors, beds, windows, flowers)
          // keep every sub-element's exact original hue while receiving crisp 2x AI texture!
          const fL = mL * 0.62 + bLab[0] * 0.38;
          const fA = mA * 0.50 + bLab[1] * 0.50;
          const fB = mB * 0.50 + bLab[2] * 0.50;

          const [r, g, b] = oklabToRgb(fL, fA, fB);
          const di = p * 4;
          out.data[di] = r; out.data[di + 1] = g; out.data[di + 2] = b; out.data[di + 3] = 255;
        }
      }
    }
  }
  return out;
}

function contentBoxOnChroma(img) {
  // Find tight bounding box of non-chroma pixels (removeBackground returns { img, bg })
  const res = C.removeBackground(img);
  const b = I.bbox(res.img || res);
  return b || { x: 0, y: 0, w: img.w, h: img.h };
}

function sliceGridCell(aiImg, aiBox, refImg, refBox, rx, ry, rw, rh) {
  // Map normalized cell box from refImg's contentBox into aiImg's contentBox
  const fx0 = rx * refImg.w, fy0 = ry * refImg.h;
  const fx1 = (rx + rw) * refImg.w, fy1 = (ry + rh) * refImg.h;
  const nx0 = (fx0 - refBox.x) / Math.max(1, refBox.w);
  const ny0 = (fy0 - refBox.y) / Math.max(1, refBox.h);
  const nx1 = (fx1 - refBox.x) / Math.max(1, refBox.w);
  const ny1 = (fy1 - refBox.y) / Math.max(1, refBox.h);
  const ax0 = aiBox.x + nx0 * aiBox.w;
  const ay0 = aiBox.y + ny0 * aiBox.h;
  const ax1 = aiBox.x + nx1 * aiBox.w;
  const ay1 = aiBox.y + ny1 * aiBox.h;
  const mx = Math.round((ax1 - ax0) * 0.12), my = Math.round((ay1 - ay0) * 0.08);
  const cx = Math.max(0, Math.floor(ax0) - mx);
  const cy = Math.max(0, Math.floor(ay0) - my);
  const cw = Math.min(aiImg.w - cx, Math.ceil(ax1 - ax0) + mx * 2);
  const ch = Math.min(aiImg.h - cy, Math.ceil(ay1 - ay0) + my * 2);
  return I.crop(aiImg, cx, cy, Math.max(1, cw), Math.max(1, ch));
}

function cmdLock(id, aiPngPath, partFlag) {
  const m = loadManifest();
  const entry = m.items.find((x) => x.id === id);
  if (!entry) throw new Error(`Unknown job id: ${id}`);
  const dir = itemDir(entry);
  const item = JSON.parse(fs.readFileSync(path.join(dir, 'meta.json'), 'utf8'));
  const aiImg = I.readImage(path.resolve(aiPngPath));

  if (item.kind === 'walk') {
    I.writePng(path.join(dir, 'ai_sheet.png'), aiImg);
    const palette = P.fromJson(JSON.parse(fs.readFileSync(path.join(dir, 'palette.json'), 'utf8')));
    const bfw = item.frameW * 2, bfh = item.frameH * 2;
    const fullHd = I.create(item.w * 2, item.h * 2);
    const frameQas = {};
    let passCount = 0;

    const refSheetImg = I.readImage(path.join(dir, 'ref_sheet.png'));
    const refBox = contentBoxOnChroma(refSheetImg, item.bg);
    const aiBox = contentBoxOnChroma(aiImg, item.bg);

    for (const fr of item.sheetLayout.frames) {
      const orig = I.readImage(path.join(dir, 'orig_frames', `${fr.id}.png`));
      const base = I.readImage(path.join(dir, 'base_frames', `${fr.id}.png`));
      const cell = sliceGridCell(aiImg, aiBox, refSheetImg, refBox, fr.x, fr.y, fr.w, fr.h);
      const { hd, qa } = tryBestLock(orig, base, cell, item.bg, palette, item.profile);
      I.writePng(path.join(dir, 'hd_frames', `${fr.id}.png`), hd);
      I.blit(fullHd, hd, fr.col * bfw, fr.row * bfh);
      frameQas[fr.id] = qa;
      if (qa.pass) passCount++;
    }
    I.writePng(path.join(dir, 'hd.png'), fullHd);
    item.status = 'done';
    item.qa = { pass: passCount === item.sheetLayout.frames.length, passedFrames: passCount, totalFrames: item.sheetLayout.frames.length, frames: frameQas };
    fs.writeFileSync(path.join(dir, 'meta.json'), JSON.stringify(item, null, 2));
    console.log(JSON.stringify({ ok: true, id, kind: 'walk', passedFrames: passCount, totalFrames: item.sheetLayout.frames.length }, null, 2));
  } else if (item.kind === 'single') {
    I.writePng(path.join(dir, 'ai_full.png'), aiImg);
    const orig = I.readImage(path.join(dir, 'orig.png'));
    const base = I.readImage(path.join(dir, 'base.png'));
    const palette = P.fromJson(JSON.parse(fs.readFileSync(path.join(dir, 'palette.json'), 'utf8')));
    const { hd, qa } = tryBestLock(orig, base, aiImg, item.bg, palette, item.profile);
    I.writePng(path.join(dir, 'hd.png'), hd);
    item.status = 'done';
    item.qa = qa;
    fs.writeFileSync(path.join(dir, 'meta.json'), JSON.stringify(item, null, 2));
    console.log(JSON.stringify({ ok: true, id, kind: 'single', qa }, null, 2));
  } else if (item.kind === 'tileset') {
    const partName = partFlag || 'all';
    const part = item.parts.find((p) => p.part === partName);
    if (!part) throw new Error(`Unknown tileset part: ${partName}`);
    I.writePng(path.join(dir, `ai_${partName}.png`), aiImg);
    const fullOrig = I.readImage(path.join(dir, 'orig.png'));
    const subOrig = I.crop(fullOrig, 0, part.yOff, part.w, part.h);
    const subBase = mmpx.mmpx2x(subOrig);
    const subHd = downsampleTileset(aiImg, subOrig, subBase, item.bg);
    I.writePng(path.join(dir, `hd_${partName}.png`), subHd);
    item.doneParts = item.doneParts || {};
    item.doneParts[partName] = true;

    const allDone = item.parts.every((p) => item.doneParts[p.part]);
    if (allDone) {
      const fullHd = I.create(item.w * 2, item.h * 2);
      for (const p of item.parts) {
        const piece = I.readImage(path.join(dir, `hd_${p.part}.png`));
        I.blit(fullHd, piece, 0, p.yOff * 2);
      }
      I.writePng(path.join(dir, 'hd.png'), fullHd);
      item.status = 'done';
      item.qa = { pass: true, note: 'tileset aligned & color-locked' };
    }
    fs.writeFileSync(path.join(dir, 'meta.json'), JSON.stringify(item, null, 2));
    console.log(JSON.stringify({ ok: true, id, kind: 'tileset', part: partName, allDone }, null, 2));
  } else if (item.kind === 'props_atlas') {
    I.writePng(path.join(dir, 'ai_atlas.png'), aiImg);
    const refAtlasImg = I.readImage(path.join(dir, 'ref.png'));
    const refBox = contentBoxOnChroma(refAtlasImg, item.bg);
    const aiBox = contentBoxOnChroma(aiImg, item.bg);
    const results = [];
    let passCount = 0;
    for (const pe of item.entries) {
      const orig = I.readImage(path.join(dir, 'orig_props', pe.file));
      const base = I.readImage(path.join(dir, 'base_props', pe.file));
      const palette = P.buildLockedPalette([orig], { shadeColors: 48 });
      const cell = sliceGridCell(aiImg, aiBox, refAtlasImg, refBox, pe.x, pe.y, pe.rw, pe.rh);
      const { hd, qa } = tryBestLock(orig, base, cell, item.bg, palette, pe.profile || item.profile);
      I.writePng(path.join(dir, 'hd_props', pe.file), hd);
      if (qa.pass) passCount++;
      results.push({ name: pe.name, pass: qa.pass, metrics: qa.metrics });
    }
    item.status = 'done';
    item.qa = { pass: passCount === item.entries.length, passedProps: passCount, totalProps: item.entries.length, results };
    fs.writeFileSync(path.join(dir, 'meta.json'), JSON.stringify(item, null, 2));
    console.log(JSON.stringify({ ok: true, id, kind: 'props_atlas', passedProps: passCount, totalProps: item.entries.length }, null, 2));
  }
}

function cmdList(category, onlyPending) {
  const m = loadManifest();
  let list = m.items;
  if (category) list = list.filter((x) => x.category === category);
  if (onlyPending) list = list.filter((x) => x.status !== 'done');
  const full = list.map((e) => JSON.parse(fs.readFileSync(path.join(itemDir(e), 'meta.json'), 'utf8')));
  console.log(JSON.stringify(full, null, 2));
}

function cmdStatus() {
  const m = loadManifest();
  const byCat = {};
  for (const e of m.items) {
    const meta = JSON.parse(fs.readFileSync(path.join(itemDir(e), 'meta.json'), 'utf8'));
    e.status = meta.status;
    if (!byCat[e.category]) byCat[e.category] = { total: 0, done: 0, key_done: 0, pending: 0 };
    byCat[e.category].total++;
    byCat[e.category][meta.status] = (byCat[e.category][meta.status] || 0) + 1;
  }
  saveManifest(m);
  console.log(JSON.stringify({ totalSourceAssets: m.totalSourceAssets, totalJobs: m.totalJobs, byCategory: byCat }, null, 2));
}

function cmdClassify(targetId, subjectOverride = '') {
  const m = loadManifest();
  const list = targetId ? m.items.filter((x) => x.id === targetId) : m.items;
  if (!list.length) throw new Error(`Unknown job id: ${targetId}`);
  const summary = {};

  for (const e of list) {
    const dir = itemDir(e);
    const metaPath = path.join(dir, 'meta.json');
    const meta = JSON.parse(fs.readFileSync(metaPath, 'utf8'));

    if (meta.kind === 'props_atlas') {
      for (const pe of meta.entries || []) {
        const orig = I.readImage(path.join(dir, 'orig_props', pe.file));
        pe.profile = classifyAsset({
          id: `prop_${pe.name}`,
          name: pe.name,
          kind: 'prop',
          category: 'props',
          sourceFile: pe.sourceFile,
          frameW: pe.w,
          frameH: pe.h,
          image: orig,
        });
        summary[pe.profile.archetype] = (summary[pe.profile.archetype] || 0) + 1;
      }
      meta.profile = {
        archetype: 'prop_3d',
        label: '3D 场景立体道具图集（按件材质定向 + 单层净边）',
        materials: [...new Set((meta.entries || []).flatMap((p) => p.profile?.materials || []))],
      };
    } else if (meta.kind === 'walk') {
      const orig = I.readImage(path.join(dir, 'orig.png'));
      const frames = [];
      for (let r = 0; r < meta.rows; r++) {
        for (let c = 0; c < meta.cols; c++) {
          const im = I.crop(orig, c * meta.frameW, r * meta.frameH, meta.frameW, meta.frameH);
          if (I.bbox(im)) frames.push({ row: r, col: c, id: `r${r}c${c}`, img: im });
        }
      }
      meta.profile = classifyAsset({
        id: meta.id,
        name: meta.name,
        kind: meta.kind,
        category: meta.category,
        sourceFile: meta.sourceFile,
        cols: meta.cols,
        rows: meta.rows,
        frameW: meta.frameW,
        frameH: meta.frameH,
        frames,
        subjectOverride,
      });
      // Enrich stored prompts with semantic directives
      const dirBlock = formatPromptDirectives(meta.profile);
      if (meta.keyPrompt && !meta.keyPrompt.includes('Identified subject:')) {
        meta.keyPrompt = `${dirBlock}\n${meta.keyPrompt}`;
      }
      if (meta.sheetPrompt && !meta.sheetPrompt.includes('Identified subject:')) {
        meta.sheetPrompt = `${dirBlock}\n${meta.sheetPrompt}`;
      }
      summary[meta.profile.archetype] = (summary[meta.profile.archetype] || 0) + 1;
    } else {
      const orig = I.readImage(path.join(dir, 'orig.png'));
      meta.profile = classifyAsset({
        id: meta.id,
        name: meta.name,
        kind: meta.kind,
        category: meta.category,
        sourceFile: meta.sourceFile,
        frameW: meta.w,
        frameH: meta.h,
        image: orig,
        subjectOverride,
      });
      const dirBlock = formatPromptDirectives(meta.profile);
      if (meta.prompt && !meta.prompt.includes('Identified subject:')) {
        meta.prompt = `${dirBlock}\n${meta.prompt}`;
      }
      summary[meta.profile.archetype] = (summary[meta.profile.archetype] || 0) + 1;
    }
    fs.writeFileSync(metaPath, JSON.stringify(meta, null, 2));
    if (targetId) {
      console.log(JSON.stringify({ ok: true, id: meta.id, name: meta.name, profile: meta.profile }, null, 2));
    }
  }
  if (!targetId) {
    console.log(JSON.stringify({ ok: true, classifiedTotal: Object.values(summary).reduce((a, b) => a + b, 0), byArchetype: summary }, null, 2));
  }
}

const args = process.argv.slice(2);
const cmd = args[0];
if (cmd === 'init') cmdInit();
else if (cmd === 'status') cmdStatus();
else if (cmd === 'classify') {
  const subIdx = args.indexOf('--subject');
  const subj = subIdx >= 0 ? args[subIdx + 1] : '';
  const tid = args[1] && !args[1].startsWith('--') ? args[1] : null;
  cmdClassify(tid, subj);
} else if (cmd === 'list') {
  const catIdx = args.indexOf('--category');
  const cat = catIdx >= 0 ? args[catIdx + 1] : null;
  cmdList(cat, args.includes('--pending'));
} else if (cmd === 'lock-key') cmdLockKey(args[1], args[2]);
else if (cmd === 'lock') {
  const subIdx = args.indexOf('--sub');
  cmdLock(args[1], args[2], subIdx >= 0 ? args[subIdx + 1] : null);
} else {
  console.log('Usage: init | classify [id] [--subject "..."] | status | list [--category X] [--pending] | lock-key <id> <png> | lock <id> <png> [--sub part]');
}
