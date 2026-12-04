#!/usr/bin/env node
/**
 * Mivo Canvas <-> pixel-hd 桥接脚本
 *
 * 用法：
 *   node tools/mivo_pixel_hd.mjs prepare <角色名或编号> [--note "意见"]
 *       建任务 + 生成定稿底稿 ref/key.png + 生成整张底稿 ref/sheet.png（若为多帧行走图）
 *       输出 Mivo Canvas 上板与出图所需的绝对路径、提示词、推荐画幅和模型。
 *
 *   node tools/mivo_pixel_hd.mjs lock <jobId> <key|sheet> <本地PNG路径>
 *       将从 Mivo Canvas 导出的高清成图收进 inbox，执行像素锁格/锁色板/锁轮廓与 QA 质检，
 *       输出 QA 指标及可直接回贴到 Mivo Canvas ④ 区的预览图路径。
 *
 *   node tools/mivo_pixel_hd.mjs publish <jobId>
 *       标记全部通过并写入 Unity Resources/HD/ 与 actors.json。
 */

import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const root = process.cwd();
const pipeline = require(path.join(root, 'plugins/pixel-hd/src/pipeline.js'));
const I = require(path.join(root, 'plugins/pixel-hd/src/image.js'));
const { classifyAsset, formatPromptDirectives } = require(path.join(root, 'plugins/pixel-hd/src/classify.js'));

function parseArgs(argv) {
  const pos = [];
  const flags = {};
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a.startsWith('--')) {
      const key = a.slice(2);
      const next = argv[i + 1];
      if (next && !next.startsWith('--')) {
        flags[key] = next;
        i++;
      } else {
        flags[key] = true;
      }
    } else {
      pos.push(a);
    }
  }
  return { pos, flags };
}

function closestAspectRatio(w, h) {
  const target = w / h;
  const supported = [
    ['1:1', 1], ['2:3', 2 / 3], ['3:2', 3 / 2], ['3:4', 3 / 4], ['4:3', 4 / 3],
    ['9:16', 9 / 16], ['16:9', 16 / 9], ['4:5', 4 / 5], ['5:4', 5 / 4],
  ];
  let best = '1:1';
  let bestDiff = Infinity;
  for (const [label, ratio] of supported) {
    const d = Math.abs(ratio - target);
    if (d < bestDiff) {
      bestDiff = d;
      best = label;
    }
  }
  return best;
}

function buildSheetReference(jobId, cfg, job) {
  const dir = path.join(root, cfg.workDir, jobId);
  const fw = job.source.frameW * job.scale;
  const fh = job.source.frameH * job.scale;
  const cols = job.source.cols;
  const rows = job.source.rows;
  const bg = job.background;
  const pad = { x: Math.round(fw * 0.25), y: Math.round(fh * 0.15) };
  const cellW = fw + pad.x * 2;
  const cellH = fh + pad.y * 2;
  const sheet = I.fill(I.create(cellW * cols, cellH * rows), [...bg, 255]);
  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      const f = I.readImage(path.join(dir, 'base', `r${r}c${c}.png`));
      I.blit(sheet, f, c * cellW + pad.x, r * cellH + pad.y);
    }
  }
  const k = Math.max(1, Math.floor(1024 / Math.max(sheet.w, sheet.h)));
  const scaled = I.scaleNearest(sheet, k);
  const out = path.join(dir, 'ref', 'sheet.png');
  fs.mkdirSync(path.dirname(out), { recursive: true });
  I.writePng(out, scaled);
  return { file: out, width: scaled.w, height: scaled.h, k, fw, fh, cols, rows };
}

function bgLabel(rgb) {
  const hex = rgb.map((n) => n.toString(16).padStart(2, '0')).join('');
  const map = { ff00ff: 'magenta', '00ff00': 'pure green', '00ffff': 'cyan', ffff00: 'yellow', '0000ff': 'pure blue' };
  return { name: map[hex] || `#${hex}`, hex: `#${hex}` };
}

function buildSheetPrompt(cfg, job, sheetInfo, note) {
  const src = (cfg.sources || []).find((s) => s.kind === job.kind) || {};
  const profile = job.profile || null;
  const directives = formatPromptDirectives(profile);
  const bg = bgLabel(job.background);
  const rowNames = (src.rowNames || []).map((n, i) => `row ${i + 1}: ${n}`).join(', ');
  const rules = [
    `identical pose, silhouette, proportions${profile?.features?.isChibi ? ' (round chibi head-to-body ratio, NO pointy V-chin)' : ''}, hairstyle/shape, outfit pieces and their colors`,
    'keep the single outer dark outline exactly where it is (NO double outlines)',
    `keep the flat ${bg.name} background (${bg.hex}) everywhere outside the subject`,
    'no new accessories or weapons, no text, no frame, no ground shadow, no glow, no gradients, no blur, no soft anti-aliased edges, no painterly brushwork',
  ];
  const improve = (profile?.promptDirectives?.enhance || []).join('; ') ||
    'cleaner shading with 2-3 tone ramps of the existing colors, crisp highlights, clearer face and eyes, cloth folds, material shine';
  const lines = [
    `Image 1 is a sprite sheet of ONE game sprite: ${sheetInfo.cols} columns x ${sheetInfo.rows} rows of animation frames${rowNames ? ` (${rowNames})` : ''}, each frame drawn as big square pixels (${sheetInfo.fw}x${sheetInfo.fh} pixel grid per frame, every pixel a ${sheetInfo.k}x${sheetInfo.k} block) on a flat ${bg.name} background.`,
    directives,
    'Image 2 is the approved HD redraw of one frame of this subject — use it as the reference for style, shading and detail.',
    'Redraw EVERY frame of Image 1 in the style of Image 2. Keep the exact sheet layout: same number of frames, same positions, same order, same per-frame pose differences (walk cycle), each frame on the same pixel grid as in Image 1.',
    `Keep for every frame: ${rules.join('; ')}.`,
    `Improve: ${improve}.`,
    'All frames must look like the same character drawn by the same artist, with non-moving head/torso pixels consistent across frames. Output must be crisp pixel art made of uniform square blocks.',
  ].filter(Boolean);
  if (cfg.style) lines.push(`Project art direction: ${cfg.style}`);
  if (note) lines.push(`Additional user note: ${note}`);
  return lines.join('\n');
}

const { pos, flags } = parseArgs(process.argv.slice(2));
const cmd = pos[0];

if (!cmd || cmd === 'help' || cmd === '--help') {
  console.log('Usage:\n  node tools/mivo_pixel_hd.mjs classify <target> [--subject "..."]\n  node tools/mivo_pixel_hd.mjs prepare <target> [--subject "..."] [--note "..."]\n  node tools/mivo_pixel_hd.mjs lock <jobId> <key|sheet> <pngPath>\n  node tools/mivo_pixel_hd.mjs publish <jobId>');
  process.exit(0);
}

if (cmd === 'classify') {
  const target = pos[1];
  if (!target) throw new Error('请提供角色名、怪物名或编号，例如：阿凯、丽莎、battle_13');
  const cfg = pipeline.loadConfig(root);
  const targets = pipeline.resolve(root, cfg, target);
  const profiles = targets.map((t) => {
    const sheet = I.binarizeAlpha(I.readImage(path.join(root, t.file)));
    let cols = t.src.cols || 1, rows = t.src.rows || 1;
    if (sheet.w % cols && sheet.h % rows === 0) {
      const fhGuess = sheet.h / rows;
      const fwGuess = t.src.frameW || (fhGuess === 24 ? 16 : 0);
      if (fwGuess && sheet.w % fwGuess === 0) cols = sheet.w / fwGuess;
    }
    const fw = Math.floor(sheet.w / cols), fh = Math.floor(sheet.h / rows);
    const frames = [];
    for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) {
      const im = I.crop(sheet, c * fw, r * fh, fw, fh);
      if (I.bbox(im)) frames.push({ row: r, col: c, id: `r${r}c${c}`, img: im });
    }
    const name = t.actors.map((a) => a.name).filter(Boolean).join(' / ') || t.id;
    const profile = classifyAsset({
      id: t.id, name, kind: t.kind, sourceFile: t.file, cols, rows, frameW: fw, frameH: fh,
      image: frames.length === 1 ? frames[0].img : null, frames,
      subjectOverride: flags.subject || '',
    });
    return { id: t.id, name, file: t.file, profile };
  });
  console.log(JSON.stringify({ ok: true, results: profiles }, null, 2));
} else if (cmd === 'prepare') {
  const target = pos[1];
  if (!target) throw new Error('请提供角色名或编号，例如：阿凯、丽莎、13');
  const cfg = pipeline.loadConfig(root);
  const started = pipeline.start(root, target, { subject: flags.subject || '' });
  const results = [];
  for (const j of started.jobs) {
    const prep = pipeline.prepareAi(root, { job: j.job, scope: 'key', note: flags.note || '', subject: flags.subject || '' });
    const jobFile = path.join(root, cfg.workDir, j.job, 'job.json');
    const job = JSON.parse(fs.readFileSync(jobFile, 'utf8'));
    const keyAbs = path.resolve(root, prep.references[0]);
    const keyImg = I.readImage(keyAbs);
    const out = {
      job: j.job,
      name: job.name,
      kind: job.kind,
      label: job.label,
      profile: prep.profile || job.profile,
      grid: `${job.source.frameW * job.scale}x${job.source.frameH * job.scale}`,
      frames: job.frames.length,
      model: (cfg.ai && cfg.ai.model) || 'gemini-3-pro-image',
      keyRef: keyAbs,
      keyAspectRatio: closestAspectRatio(keyImg.w, keyImg.h),
      keyPrompt: prep.prompt,
      inboxDir: path.resolve(root, cfg.workDir, j.job, 'inbox'),
    };
    if (job.frames.length > 1) {
      const sheetInfo = buildSheetReference(j.job, cfg, job);
      out.sheetRef = sheetInfo.file;
      out.sheetAspectRatio = closestAspectRatio(sheetInfo.width, sheetInfo.height);
      out.sheetPrompt = buildSheetPrompt(cfg, job, sheetInfo, flags.note || '');
    }
    results.push(out);
  }
  console.log(JSON.stringify({ ok: true, jobs: results }, null, 2));
} else if (cmd === 'lock') {
  const [, jobId, scope, srcPng] = pos;
  if (!jobId || !scope || !srcPng) throw new Error('用法：lock <jobId> <key|sheet> <pngPath>');
  const cfg = pipeline.loadConfig(root);
  const inboxDir = path.join(root, cfg.workDir, jobId, 'inbox');
  fs.mkdirSync(inboxDir, { recursive: true });
  const dstName = `mivo_${scope}_${Date.now()}.png`;
  const dstPath = path.join(inboxDir, dstName);
  fs.copyFileSync(path.resolve(srcPng), dstPath);
  if (scope === 'sheet') {
    pipeline.prepareAi(root, { job: jobId, scope: 'sheet' });
  }
  const relInbox = path.relative(root, dstPath).replace(/\\/g, '/');
  const ingested = pipeline.ingest(root, { job: jobId, scope, file: relInbox });
  const revDir = path.join(root, cfg.workDir, jobId, 'review');
  const boardPng = path.join(revDir, 'board.png');
  console.log(JSON.stringify({
    ok: true,
    job: jobId,
    scope,
    ingested,
    reviewBoard: fs.existsSync(boardPng) ? boardPng : null,
    reviewDir: revDir,
  }, null, 2));
} else if (cmd === 'publish') {
  const jobId = pos[1];
  if (!jobId) throw new Error('用法：publish <jobId>');
  const cfg = pipeline.loadConfig(root);
  const jobFile = path.join(root, cfg.workDir, jobId, 'job.json');
  const job = JSON.parse(fs.readFileSync(jobFile, 'utf8'));
  const readyFrames = job.frames.filter((f) => f.status === 'hd').map((f) => f.id);
  if (readyFrames.length > 0) {
    pipeline.decide(root, { job: jobId, verdict: 'approve', frames: readyFrames });
  }
  const pub = pipeline.publish(root, { job: jobId });
  console.log(JSON.stringify({ ok: true, published: pub }, null, 2));
} else {
  throw new Error(`未知子命令：${cmd}`);
}
