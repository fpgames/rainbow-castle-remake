'use strict';
// Pixel HD pipeline: config -> job -> base -> AI references -> ingest/cleanup/QA -> review -> publish.
const fs = require('node:fs');
const path = require('node:path');
const I = require('./image');
const { upscale } = require('./mmpx');
const P = require('./palette');
const { cleanupFrame } = require('./cleanup');
const { measure } = require('./qa');
const { hex } = require('./color');
const { classifyAsset, formatPromptDirectives } = require('./classify');
const { stabilizeFramesGrid } = require('./stabilize');

const CONFIG_FILE = 'pixel-hd.config.json';

class PipelineError extends Error {
  constructor(code, message) { super(message); this.code = code; }
}

// ---------- config & lookup ----------

function loadConfig(root) {
  const file = path.join(root, CONFIG_FILE);
  if (!fs.existsSync(file)) {
    throw new PipelineError('CONFIG_MISSING', `工程根目录缺少 ${CONFIG_FILE}。先用 init_project 生成，或手动创建后再试。`);
  }
  const cfg = JSON.parse(fs.readFileSync(file, 'utf8'));
  cfg.scale = cfg.scale || 2;
  cfg.workDir = cfg.workDir || 'art-hd';
  if (!Array.isArray(cfg.sources) || !cfg.sources.length) throw new PipelineError('CONFIG_INVALID', `${CONFIG_FILE} 里 sources 不能为空`);
  return cfg;
}

function readJson(file) { return JSON.parse(fs.readFileSync(file, 'utf8')); }

function actorList(data) {
  if (Array.isArray(data)) return data;
  return data.actors || data.items || [];
}

function loadActors(root, cfg) {
  const files = (cfg.actors && cfg.actors.files) || [];
  if (!files.length) return [];
  return actorList(readJson(path.join(root, files[0])));
}

function fmt(template, vars) {
  return template.replace(/\{(\w+)\}/g, (m, k) => (vars[k] !== undefined && vars[k] !== null ? String(vars[k]) : m));
}

function sourceMatches(src, actor, cfg) {
  const playField = (cfg.actors && cfg.actors.playableField) || 'isPlayable';
  if (src.when === 'playable') return !!actor[playField];
  if (src.when === 'enemy') return !actor[playField];
  return true;
}

function sourceVarField(src) {
  const m = /\{(\w+)\}/.exec(src.file);
  return m ? m[1] : null;
}

/** Resolve "阿凯" / "1" / "battle_13" into concrete source images. */
function resolve(root, cfg, query, kind) {
  const actors = loadActors(root, cfg);
  const q = String(query).trim();
  const direct = /^([a-z]+)_(\d+)$/.exec(q);
  const results = [];
  for (const src of cfg.sources) {
    if (kind && src.kind !== kind) continue;
    const field = sourceVarField(src);
    let matched = [];
    if (direct && direct[1] === src.kind) {
      matched = actors.filter((a) => String(a[field]) === direct[2] && sourceMatches(src, a, cfg));
      if (!matched.length) matched = [{ [field]: Number(direct[2]), name: q, id: null }];
    } else {
      matched = actors.filter((a) => (String(a.id) === q || a.name === q) && sourceMatches(src, a, cfg));
    }
    for (const a of matched) {
      const sid = a[field];
      if (sid === undefined || sid === null || sid === 0 || sid === '') continue;
      const rel = fmt(src.file, a);
      if (!fs.existsSync(path.join(root, rel))) continue;
      const id = `${src.kind}_${sid}`;
      if (results.some((r) => r.id === id)) continue;
      const sharing = actors.filter((b) => String(b[field]) === String(sid) && sourceMatches(src, b, cfg));
      results.push({ id, kind: src.kind, sourceId: sid, file: rel, src, actors: sharing.map((b) => ({ id: b.id, name: b.name })) });
    }
  }
  if (!results.length) {
    throw new PipelineError('TARGET_NOT_FOUND', `找不到「${q}」对应的原版图片。可以传角色名、角色 id，或 walk_1 / battle_13 这样的图片编号。`);
  }
  return results;
}

// ---------- job storage ----------

function jobDir(root, cfg, id) { return path.join(root, cfg.workDir, id); }
function rel(root, p) { return path.relative(root, p).split(path.sep).join('/'); }
const frameId = (r, c) => `r${r}c${c}`;

function loadJob(root, cfg, id) {
  const file = path.join(jobDir(root, cfg, id), 'job.json');
  if (!fs.existsSync(file)) throw new PipelineError('JOB_NOT_FOUND', `还没有任务 ${id}，先调用 start 建任务。`);
  return readJson(file);
}

function saveJob(root, cfg, job) {
  job.updatedAt = new Date().toISOString();
  const file = path.join(jobDir(root, cfg, job.id), 'job.json');
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, JSON.stringify(job, null, 2));
}

function framePath(root, cfg, job, layer, fid) {
  return path.join(jobDir(root, cfg, job.id), layer, `${fid}.png`);
}

function loadPalette(root, cfg, job) {
  return P.fromJson(readJson(path.join(jobDir(root, cfg, job.id), 'palette.json')));
}

// ---------- step 1: start (slice + MMPX base + palette) ----------

function start(root, query, opts = {}) {
  const cfg = loadConfig(root);
  const targets = resolve(root, cfg, query, opts.kind);
  const jobs = [];
  for (const t of targets) {
    const dir = jobDir(root, cfg, t.id);
    if (fs.existsSync(path.join(dir, 'job.json')) && !opts.reset) {
      jobs.push(summary(root, cfg, loadJob(root, cfg, t.id), '已存在，沿用原任务（传 reset:true 可重建）'));
      continue;
    }
    if (opts.reset) fs.rmSync(dir, { recursive: true, force: true });
    const sheet = I.binarizeAlpha(I.readImage(path.join(root, t.file)));
    let cols = t.src.cols || 1, rows = t.src.rows || 1;
    if (sheet.w % cols && sheet.h % rows === 0) {
      const fhGuess = sheet.h / rows;
      const fwGuess = t.src.frameW || (fhGuess === 24 ? 16 : 0);
      if (fwGuess && sheet.w % fwGuess === 0) cols = sheet.w / fwGuess;
    }
    if (sheet.w % cols || sheet.h % rows) {
      throw new PipelineError('SHEET_GRID', `${t.file} 是 ${sheet.w}×${sheet.h}，不能整除 ${cols} 列 × ${rows} 行，请检查配置。`);
    }
    const fw = sheet.w / cols, fh = sheet.h / rows;
    const frames = [];
    const origs = [];
    const origGrid = [];
    for (let r = 0; r < rows; r++) {
      for (let c = 0; c < cols; c++) {
        const fid = frameId(r, c);
        const orig = I.crop(sheet, c * fw, r * fh, fw, fh);
        if (!I.bbox(orig)) continue;
        origs.push(orig);
        origGrid.push({ row: r, col: c, id: fid, img: orig });
        I.writePng(path.join(dir, 'orig', `${fid}.png`), orig);
        I.writePng(path.join(dir, 'base', `${fid}.png`), upscale(orig, cfg.scale));
        frames.push({ id: fid, row: r, col: c, status: 'base', attempts: 0 });
      }
    }
    const jobName = t.actors.map((a) => a.name).filter(Boolean).join(' / ') || t.id;
    const profile = classifyAsset({
      id: t.id,
      name: jobName,
      kind: t.kind,
      sourceFile: t.file,
      cols,
      rows,
      frameW: fw,
      frameH: fh,
      image: origGrid.length === 1 ? origGrid[0].img : null,
      frames: origGrid,
      subjectOverride: opts.subject || '',
    });
    const palOpts = { ...(cfg.palette || {}), shadeColors: profile.lockConfig.shadeColors || 48 };
    const palette = P.buildLockedPalette(origs, palOpts);
    fs.writeFileSync(path.join(dir, 'palette.json'), JSON.stringify(P.toJson(palette), null, 2));
    const key = t.src.keyFrame || [0, 0];
    const keyId = frames.some((f) => f.id === frameId(key[0], key[1])) ? frameId(key[0], key[1]) : frames[0].id;
    const job = {
      id: t.id, kind: t.kind, label: t.src.label || t.kind, sourceId: t.sourceId,
      name: jobName,
      actors: t.actors, source: { file: t.file, cols, rows, frameW: fw, frameH: fh },
      scale: cfg.scale, keyFrame: keyId, background: P.pickBackground(palette),
      profile,
      stage: 'key_pending', frames, history: [{ at: new Date().toISOString(), event: 'start', archetype: profile.archetype }],
      createdAt: new Date().toISOString(),
    };
    saveJob(root, cfg, job);
    buildReview(root, cfg, job);
    jobs.push({
      ...summary(root, cfg, job, `已预检识别为【${profile.label}】并建任务：切帧、MMPX 2 倍底稿、锁定色板`),
      profile: {
        archetype: profile.archetype,
        label: profile.label,
        subject: profile.subject,
        materials: profile.materials,
        lockConfig: profile.lockConfig,
        postProcess: profile.postProcess,
      },
    });
  }
  return { jobs };
}

// ---------- step 2: AI references + prompt ----------

const BG_NAMES = { 'ff00ff': 'magenta', '00ff00': 'pure green', '00ffff': 'cyan', 'ffff00': 'yellow', '0000ff': 'pure blue' };

function bgName(rgb) { return BG_NAMES[hex(rgb).slice(1)] || hex(rgb); }

function refScale(w, h, target = 1536) { return Math.max(2, Math.floor(target / Math.max(w, h))); }

function ensureJobProfile(root, cfg, job, subjectOverride) {
  if (job.profile && !subjectOverride) return job.profile;
  const origGrid = job.frames.map((f) => ({
    row: f.row, col: f.col, id: f.id, img: I.readImage(framePath(root, cfg, job, 'orig', f.id)),
  }));
  const profile = classifyAsset({
    id: job.id,
    name: job.name,
    kind: job.kind,
    sourceFile: job.source.file,
    cols: job.source.cols,
    rows: job.source.rows,
    frameW: job.source.frameW,
    frameH: job.source.frameH,
    image: origGrid.length === 1 ? origGrid[0].img : null,
    frames: origGrid,
    subjectOverride: subjectOverride || (job.profile && job.profile.subject) || '',
  });
  job.profile = profile;
  return profile;
}

/**
 * scope 'key'   -> only the key frame (style decision)
 * scope 'sheet' -> every frame laid out as a padded sheet, plus the approved key frame as style anchor
 */
function prepareAi(root, opts = {}) {
  const cfg = loadConfig(root);
  const job = loadJob(root, cfg, opts.job);
  const dir = jobDir(root, cfg, job.id);
  const profile = ensureJobProfile(root, cfg, job, opts.subject || '');
  const scope = opts.scope || (job.stage === 'key_pending' || job.stage === 'key_review' ? 'key' : 'sheet');
  const bg = job.background;
  const isEnemy = job.kind !== 'walk';
  const subject = profile.subject || (isEnemy ? 'monster' : 'character');
  const directives = formatPromptDirectives(profile);
  const style = cfg.style ? `\nProject art direction: ${cfg.style}` : '';
  const note = opts.note ? `\nExtra direction from the reviewer: ${opts.note}` : '';
  const rules = [
    `identical pose, silhouette, proportions${profile.features?.isChibi ? ' (round chibi head-to-body ratio, NO sharp V-chin)' : ''}, hairstyle/shape, outfit pieces and their colors`,
    'keep the single outer dark outline exactly where it is (no double outlines)',
    `keep the flat ${bgName(bg)} background (${hex(bg)}) everywhere outside the subject`,
    'no new accessories or weapons, no text, no frame, no ground shadow, no glow, no gradients, no blur, no soft anti-aliased edges, no painterly brushwork',
  ];
  const improve = (profile.promptDirectives?.enhance || []).join('; ') ||
    ('cleaner shading with 2-3 tone ramps of the existing colors, crisp highlights, clearer face and eyes, cloth folds, material shine — it must stay clearly recognizable as the same ' + subject);
  const base = (fid) => I.readImage(framePath(root, cfg, job, 'base', fid));
  const fw = job.source.frameW * job.scale, fh = job.source.frameH * job.scale;
  let refs = [], prompt, layout;

  if (scope === 'key') {
    const fid = job.keyFrame;
    const pad = { x: Math.round(fw * 0.25), y: Math.round(fh * 0.15) };
    const canvas = I.fill(I.create(fw + pad.x * 2, fh + pad.y * 2), [...bg, 255]);
    I.blit(canvas, base(fid), pad.x, pad.y, true);
    const k = refScale(canvas.w, canvas.h);
    const file = path.join(dir, 'ref', 'key.png');
    I.writePng(file, I.scaleNearest(canvas, k));
    refs.push(rel(root, file));
    layout = { scope, frames: [{ id: fid, x: pad.x / canvas.w, y: pad.y / canvas.h, w: fw / canvas.w, h: fh / canvas.h }], cell: 'whole' };
    prompt = [
      `Pixel art sprite redraw. The image shows ONE game sprite on a flat ${bgName(bg)} background, drawn as big square pixels: a ${fw}x${fh} pixel grid where every pixel is a ${k}x${k} block.`,
      directives,
      `Redraw this exact sprite as a higher-quality HD-2D style pixel art sprite on the SAME ${fw}x${fh} pixel grid (same block size, same position in the image).`,
      `Keep: ${rules.join('; ')}.`,
      `Improve: ${improve}.`,
      'Output must be crisp pixel art made of uniform square blocks.',
    ].filter(Boolean).join('\n') + style + note;
  } else {
    const keyHd = framePath(root, cfg, job, 'hd', job.keyFrame);
    if (!fs.existsSync(keyHd)) throw new PipelineError('KEY_NOT_READY', '定稿帧还没有高清稿，先做 scope:"key" 并在看板上确认。');
    const cols = job.source.cols, rows = job.source.rows;
    const pad = { x: Math.round(fw * 0.5), y: Math.round(fh * 0.25) };
    const cw = fw + pad.x * 2, ch = fh + pad.y * 2;
    const canvas = I.fill(I.create(cw * cols, ch * rows), [...bg, 255]);
    const frames = [];
    const wanted = opts.frames && opts.frames.length ? new Set(opts.frames) : null;
    for (const f of job.frames) {
      const x = f.col * cw + pad.x, y = f.row * ch + pad.y;
      I.blit(canvas, base(f.id), x, y, true);
      if (!wanted || wanted.has(f.id)) frames.push({ id: f.id, x: (f.col * cw) / canvas.w, y: (f.row * ch) / canvas.h, w: cw / canvas.w, h: ch / canvas.h });
    }
    const k = refScale(canvas.w, canvas.h);
    const file = path.join(dir, 'ref', 'sheet.png');
    I.writePng(file, I.scaleNearest(canvas, k));
    const keyCanvas = I.fill(I.create(fw + 16, fh + 16), [...bg, 255]);
    I.blit(keyCanvas, I.readImage(keyHd), 8, 8, true);
    const kk = refScale(keyCanvas.w, keyCanvas.h, 768);
    const keyFile = path.join(dir, 'ref', 'key_hd.png');
    I.writePng(keyFile, I.scaleNearest(keyCanvas, kk));
    refs = [rel(root, file), rel(root, keyFile)];
    layout = { scope, cols, rows, frames, cell: 'grid' };
    const rowNames = (cfgSource(cfg, job).rowNames || []).map((n, i) => `row ${i + 1}: ${n}`).join(', ');
    prompt = [
      `Image 1 is a sprite sheet of ONE game sprite: ${cols} columns x ${rows} rows of animation frames${rowNames ? ` (${rowNames})` : ''}, each frame drawn as big square pixels (${fw}x${fh} pixel grid per frame, every pixel a ${k}x${k} block) on a flat ${bgName(bg)} background.`,
      directives,
      `Image 2 is the approved HD redraw of one frame of this subject — use it as the reference for style, shading and detail.`,
      `Redraw EVERY frame of Image 1 in the style of Image 2. Keep the exact sheet layout: same number of frames, same positions, same order, same per-frame pose differences (walk cycle), each frame on the same pixel grid as in Image 1.`,
      `Keep for every frame: ${rules.join('; ')}.`,
      `Improve: ${improve}.`,
      'All frames must look like the same character drawn by the same artist. Output must be crisp pixel art made of uniform square blocks.',
    ].filter(Boolean).join('\n') + style + note;
  }
  job.pendingAi = { scope, layout, refs, prompt, preparedAt: new Date().toISOString() };
  if (scope === 'key') job.stage = 'key_pending';
  saveJob(root, cfg, job);
  return {
    job: job.id, scope, references: refs, prompt,
    profile: { archetype: profile.archetype, label: profile.label, subject: profile.subject, materials: profile.materials, lockConfig: profile.lockConfig, postProcess: profile.postProcess },
    model: cfg.ai || null,
    inbox: rel(root, path.join(dir, 'inbox')),
    next: 'Import every reference image (paths are relative to the project root) with the media tool, call the image-edit model with all references in this order and this prompt, copy the result into the inbox folder, then call ingest with that relative path and the same job and scope.',
  };
}

function cfgSource(cfg, job) {
  return cfg.sources.find((s) => s.kind === job.kind) || {};
}

// ---------- step 3: ingest AI / artist output ----------

function ingest(root, opts = {}) {
  const cfg = loadConfig(root);
  const job = loadJob(root, cfg, opts.job);
  const dir = jobDir(root, cfg, job.id);
  const file = path.isAbsolute(opts.file) ? opts.file : path.join(root, opts.file);
  if (!fs.existsSync(file)) throw new PipelineError('FILE_NOT_FOUND', `找不到要导入的图片：${opts.file}`);
  const src = I.readImage(file);
  const palette = loadPalette(root, cfg, job);
  const thresholds = cfg.thresholds || {};
  const mode = opts.mode || 'ai';
  const results = [];
  const stamp = Date.now();

  const fw = job.source.frameW * job.scale, fh = job.source.frameH * job.scale;
  let pieces = [];
  if (mode === 'manual') {
    // Artist output on the exact HD grid: a single frame or a whole sheet.
    if (src.w === fw && src.h === fh) {
      pieces = [{ id: opts.frame || job.keyFrame, img: src, exact: true }];
    } else if (src.w === fw * job.source.cols && src.h === fh * job.source.rows) {
      pieces = job.frames.map((f) => ({ id: f.id, img: I.crop(src, f.col * fw, f.row * fh, fw, fh), exact: true }));
    } else {
      throw new PipelineError('MANUAL_SIZE', `画师稿尺寸应为单帧 ${fw}×${fh} 或整张 ${fw * job.source.cols}×${fh * job.source.rows}，收到 ${src.w}×${src.h}。`);
    }
  } else {
    const pending = job.pendingAi;
    if (!pending) throw new PipelineError('NO_PENDING_AI', '没有待导入的 AI 任务，先调用 prepare_ai。');
    const scope = opts.scope || pending.scope;
    if (scope !== pending.scope) throw new PipelineError('SCOPE_MISMATCH', `上一次准备的是 ${pending.scope}，导入时 scope 要一致。`);
    I.writePng(path.join(dir, 'ai', `raw_${scope}_${stamp}.png`), src);
    for (const fr of pending.layout.frames) {
      const x = Math.round(fr.x * src.w), y = Math.round(fr.y * src.h);
      const w = Math.round(fr.w * src.w), h = Math.round(fr.h * src.h);
      const cell = pending.layout.cell === 'whole' ? src : I.crop(src, x, y, w, h);
      pieces.push({ id: fr.id, img: cell, exact: false });
    }
  }

  for (const piece of pieces) {
    const f = job.frames.find((ff) => ff.id === piece.id);
    if (!f) continue;
    if (!piece.exact) I.writePng(framePath(root, cfg, job, 'ai', f.id), piece.img);
    results.push(processFrame(root, cfg, job, f, piece.img, palette, { ...opts, exact: piece.exact, mode }));
  }
  // Automatically apply temporal stabilization on multi-frame animated sheets when profile enables it
  const profile = ensureJobProfile(root, cfg, job);
  if (pieces.length > 1 && profile.postProcess?.temporalStabilize) {
    applyJobStabilization(root, cfg, job, palette, profile);
  }
  if (mode !== 'manual') delete job.pendingAi;
  const keyDone = job.frames.find((f) => f.id === job.keyFrame);
  if (job.stage === 'key_pending' && keyDone && keyDone.qa) job.stage = 'key_review';
  else if (job.frames.every((f) => f.qa)) job.stage = 'review';
  job.history.push({ at: new Date().toISOString(), event: 'ingest', mode, frames: results.map((r) => r.frame), archetype: profile.archetype, stabilized: pieces.length > 1 && Boolean(profile.postProcess?.temporalStabilize) });
  saveJob(root, cfg, job);
  const review = buildReview(root, cfg, job);
  return { job: job.id, stage: job.stage, archetype: profile.archetype, results, review, summary: summary(root, cfg, job) };
}

function cleanupOptions(cfg, opts, profile) {
  const lc = (profile && profile.lockConfig) || {};
  return {
    lockSilhouette: opts.lockSilhouette ?? lc.lockSilhouette ?? cfg.lockSilhouette ?? true,
    lockOutline: opts.lockOutline ?? lc.lockOutline ?? cfg.lockOutline ?? true,
    regionLock: opts.regionLock ?? lc.regionLock ?? cfg.regionLock ?? true,
    regionRadius: opts.regionRadius ?? lc.regionRadius ?? cfg.regionRadius ?? 1,
    optimalAlign: opts.optimalAlign ?? lc.optimalAlign ?? true,
    sameFamilyLock: opts.sameFamilyLock ?? lc.sameFamilyLock ?? false,
    familyDist: opts.familyDist ?? lc.familyDist ?? 0.24,
    neighborSwapDist: opts.neighborSwapDist ?? lc.neighborSwapDist ?? 0.16,
  };
}

function applyJobStabilization(root, cfg, job, palette, profile) {
  const cols = job.source.cols, rows = job.source.rows;
  const origGrid = Array.from({ length: rows }, () => Array(cols).fill(null));
  const hdGrid = Array.from({ length: rows }, () => Array(cols).fill(null));
  const frameByRC = new Map();
  for (const f of job.frames) {
    const hdFile = framePath(root, cfg, job, 'hd', f.id);
    if (!fs.existsSync(hdFile)) continue;
    origGrid[f.row][f.col] = I.readImage(framePath(root, cfg, job, 'orig', f.id));
    hdGrid[f.row][f.col] = I.readImage(hdFile);
    frameByRC.set(`${f.row}:${f.col}`, f);
  }
  stabilizeFramesGrid(origGrid, hdGrid, {
    cols,
    rows,
    scale: job.scale,
    headBobLock: profile.postProcess?.headBobLock !== false,
    lrMirrorLock: profile.postProcess?.lrMirrorLock !== false,
    scoreFn: (r, c) => {
      const f = frameByRC.get(`${r}:${c}`);
      if (!f?.qa?.metrics) return 0;
      return (f.qa.metrics.silhouette || 0) * 1.5 + (f.qa.metrics.colorMatch || 0);
    },
  });
  for (const [k, f] of frameByRC.entries()) {
    const [r, c] = k.split(':').map(Number);
    const hd = hdGrid[r][c];
    const orig = origGrid[r][c];
    const qa = measure(hd, orig, palette, job.scale, cfg.thresholds || {});
    I.writePng(framePath(root, cfg, job, 'hd', f.id), hd);
    I.writePng(framePath(root, cfg, job, 'shrunk', f.id), qa.shrunk);
    f.status = qa.pass ? 'hd' : 'qa_failed';
    f.qa = { metrics: qa.metrics, pass: qa.pass, failed: qa.failed };
  }
}

// Clean (unless exact) + QA one frame and record the outcome on the job.
function processFrame(root, cfg, job, f, img, palette, opts) {
  const base = I.readImage(framePath(root, cfg, job, 'base', f.id));
  const orig = I.readImage(framePath(root, cfg, job, 'orig', f.id));
  const profile = ensureJobProfile(root, cfg, job);
  let hd, info = {};
  try {
    if (opts.exact) {
      hd = I.binarizeAlpha(I.clone(img));
      info = { exact: true };
    } else {
      const res = cleanupFrame(img, base, palette, cleanupOptions(cfg, opts, profile));
      hd = res.img; info = res.info;
    }
  } catch (e) {
    f.status = 'failed'; f.error = e.message; f.attempts = (f.attempts || 0) + 1;
    return { frame: f.id, ok: false, error: e.message };
  }
  const qa = measure(hd, orig, palette, job.scale, cfg.thresholds || {});
  I.writePng(framePath(root, cfg, job, 'hd', f.id), hd);
  I.writePng(framePath(root, cfg, job, 'shrunk', f.id), qa.shrunk);
  f.status = qa.pass ? 'hd' : 'qa_failed';
  f.qa = { metrics: qa.metrics, pass: qa.pass, failed: qa.failed };
  f.source = opts.mode || f.source || 'ai';
  f.attempts = (f.attempts || 0) + 1;
  f.review = 'pending';
  delete f.error;
  return { frame: f.id, ok: true, pass: qa.pass, failed: qa.failed, metrics: qa.metrics, cleanup: info };
}

/** Re-run cleanup + QA on stored AI frames (after tuning options), optionally rebuilding the palette. */
function reprocess(root, opts = {}) {
  const cfg = loadConfig(root);
  const job = loadJob(root, cfg, opts.job);
  const dir = jobDir(root, cfg, job.id);
  const profile = ensureJobProfile(root, cfg, job, opts.subject || '');
  if (opts.rebuildPalette) {
    const origs = job.frames.map((f) => I.readImage(framePath(root, cfg, job, 'orig', f.id)));
    const palOpts = { ...(cfg.palette || {}), shadeColors: profile.lockConfig.shadeColors || 48 };
    fs.writeFileSync(path.join(dir, 'palette.json'), JSON.stringify(P.toJson(P.buildLockedPalette(origs, palOpts)), null, 2));
  }
  const palette = loadPalette(root, cfg, job);
  const wanted = opts.frames && opts.frames.length ? new Set(opts.frames) : null;
  const results = [];
  for (const f of job.frames) {
    if (wanted && !wanted.has(f.id)) continue;
    const aiFile = framePath(root, cfg, job, 'ai', f.id);
    if (!fs.existsSync(aiFile) || f.source === 'manual') continue;
    results.push(processFrame(root, cfg, job, f, I.readImage(aiFile), palette, { ...opts, mode: 'ai' }));
  }
  if (results.length > 1 && profile.postProcess?.temporalStabilize) {
    applyJobStabilization(root, cfg, job, palette, profile);
  }
  job.history.push({ at: new Date().toISOString(), event: 'reprocess', frames: results.map((r) => r.frame), options: cleanupOptions(cfg, opts, profile) });
  saveJob(root, cfg, job);
  const review = buildReview(root, cfg, job);
  return { job: job.id, stage: job.stage, results, review, summary: summary(root, cfg, job) };
}

// ---------- review assets ----------

function diffOverlay(shrunk, orig) {
  // gray = matches, red = silhouette changed, yellow = color drifted
  const { rgbToOklab, dist } = require('./color');
  const out = I.create(orig.w, orig.h);
  for (let i = 0; i < orig.data.length; i += 4) {
    const a = shrunk.data[i + 3] > 0, b = orig.data[i + 3] > 0;
    if (!a && !b) continue;
    let rgb;
    if (a !== b) rgb = [235, 64, 52];
    else {
      const d = dist(rgbToOklab(shrunk.data[i], shrunk.data[i + 1], shrunk.data[i + 2]), rgbToOklab(orig.data[i], orig.data[i + 1], orig.data[i + 2]));
      if (d >= 0.12) rgb = [245, 200, 40];
      else { const g = Math.round((orig.data[i] + orig.data[i + 1] + orig.data[i + 2]) / 3 * 0.6 + 60); rgb = [g, g, g]; }
    }
    out.data[i] = rgb[0]; out.data[i + 1] = rgb[1]; out.data[i + 2] = rgb[2]; out.data[i + 3] = 255;
  }
  return out;
}

// Review images are written at a fixed display height so every column lines up.
function buildReview(root, cfg, job) {
  const dir = jobDir(root, cfg, job.id);
  const outDir = path.join(dir, 'review');
  fs.mkdirSync(outDir, { recursive: true });
  const H = 384;
  const k1 = Math.max(1, Math.floor(H / job.source.frameH));
  const k2 = Math.max(1, Math.floor(H / (job.source.frameH * job.scale)));
  const frames = [];
  for (const f of job.frames) {
    const entry = { id: f.id, row: f.row, col: f.col, status: f.status, review: f.review || null, qa: f.qa || null, images: {} };
    const put = (name, img, k) => {
      const file = path.join(outDir, `${f.id}_${name}.png`);
      I.writePng(file, I.scaleNearest(img, k));
      entry.images[name] = rel(root, file);
    };
    const orig = I.readImage(framePath(root, cfg, job, 'orig', f.id));
    put('orig', orig, k1);
    put('base', I.readImage(framePath(root, cfg, job, 'base', f.id)), k2);
    const hdFile = framePath(root, cfg, job, 'hd', f.id);
    if (fs.existsSync(hdFile)) {
      put('hd', I.readImage(hdFile), k2);
      const shrunk = framePath(root, cfg, job, 'shrunk', f.id);
      if (fs.existsSync(shrunk)) put('diff', diffOverlay(I.readImage(shrunk), orig), k1);
    }
    const aiFile = framePath(root, cfg, job, 'ai', f.id);
    if (fs.existsSync(aiFile)) entry.images.ai = rel(root, aiFile);
    frames.push(entry);
  }
  // Whole-sheet previews (original vs HD) for the board header.
  const sheetOf = (layer, scale) => {
    const fw = job.source.frameW * scale, fh = job.source.frameH * scale;
    const sheet = I.create(fw * job.source.cols, fh * job.source.rows);
    let any = false;
    for (const f of job.frames) {
      const file = framePath(root, cfg, job, layer, f.id);
      if (!fs.existsSync(file)) continue;
      I.blit(sheet, I.readImage(file), f.col * fw, f.row * fh); any = true;
    }
    return any ? sheet : null;
  };
  const sheets = {};
  const so = sheetOf('orig', 1);
  if (so) { const f = path.join(outDir, 'sheet_orig.png'); I.writePng(f, I.scaleNearest(so, 4 * job.scale)); sheets.orig = rel(root, f); }
  const sh = sheetOf('hd', job.scale);
  if (sh) { const f = path.join(outDir, 'sheet_hd.png'); I.writePng(f, I.scaleNearest(sh, 4)); sheets.hd = rel(root, f); }
  const data = { job: job.id, name: job.name, label: job.label, stage: job.stage, keyFrame: job.keyFrame, scale: job.scale,
    source: job.source, sheets, frames, palette: readJson(path.join(dir, 'palette.json')), updatedAt: new Date().toISOString() };
  fs.writeFileSync(path.join(outDir, 'review.json'), JSON.stringify(data, null, 2));
  return { file: rel(root, path.join(outDir, 'review.json')), sheets };
}

// ---------- review decisions ----------

function decide(root, opts = {}) {
  const cfg = loadConfig(root);
  const job = loadJob(root, cfg, opts.job);
  const ids = opts.frames && opts.frames.length ? opts.frames : job.frames.filter((f) => f.qa).map((f) => f.id);
  const verdict = opts.verdict;
  if (!['approve', 'reject'].includes(verdict)) throw new PipelineError('BAD_VERDICT', 'verdict 只能是 approve 或 reject');
  for (const id of ids) {
    const f = job.frames.find((ff) => ff.id === id);
    if (!f) throw new PipelineError('FRAME_NOT_FOUND', `任务 ${job.id} 没有帧 ${id}`);
    if (verdict === 'approve' && !fs.existsSync(framePath(root, cfg, job, 'hd', id))) throw new PipelineError('NO_HD', `帧 ${id} 还没有高清稿，不能通过`);
    f.review = verdict === 'approve' ? 'approved' : 'rejected';
    if (opts.note) f.note = opts.note;
  }
  const key = job.frames.find((f) => f.id === job.keyFrame);
  if (job.stage === 'key_review' && key.review === 'approved') job.stage = job.frames.length > 1 ? 'frames_pending' : 'approved';
  if (job.stage === 'key_review' && key.review === 'rejected') job.stage = 'key_pending';
  if (job.frames.every((f) => f.review === 'approved')) job.stage = 'approved';
  job.history.push({ at: new Date().toISOString(), event: verdict, frames: ids, note: opts.note || null });
  saveJob(root, cfg, job);
  buildReview(root, cfg, job);
  return summary(root, cfg, job);
}

// ---------- step 4: publish into the game ----------

function publish(root, opts = {}) {
  const cfg = loadConfig(root);
  const job = loadJob(root, cfg, opts.job);
  const src = cfgSource(cfg, job);
  if (!src.publish) throw new PipelineError('NO_PUBLISH_RULE', `${CONFIG_FILE} 里 ${job.kind} 没有 publish 配置`);
  const notApproved = job.frames.filter((f) => f.review !== 'approved');
  if (notApproved.length && !opts.force) {
    throw new PipelineError('NOT_APPROVED', `还有 ${notApproved.length} 帧没通过验收（${notApproved.map((f) => f.id).join(', ')}），全部通过后再接入；确需提前接入传 force:true。`);
  }
  const fw = job.source.frameW * job.scale, fh = job.source.frameH * job.scale;
  const sheet = I.create(fw * job.source.cols, fh * job.source.rows);
  for (const f of job.frames) {
    const hdFile = framePath(root, cfg, job, 'hd', f.id);
    const layer = fs.existsSync(hdFile) ? hdFile : framePath(root, cfg, job, 'base', f.id);
    I.blit(sheet, I.readImage(layer), f.col * fw, f.row * fh);
  }
  const vars = { slug: job.id, sourceId: job.sourceId, scale: job.scale, kind: job.kind };
  const outRel = fmt(src.publish.file, vars);
  vars.resourcePath = fmt(src.publish.resourcePath || outRel, vars);
  I.writePng(path.join(root, outRel), sheet);
  const changed = [];
  const field = sourceVarField(src);
  for (const fileRel of (cfg.actors && cfg.actors.files) || []) {
    const file = path.join(root, fileRel);
    if (!fs.existsSync(file)) continue;
    const raw = readJson(file);
    const list = actorList(raw);
    for (const a of list) {
      if (String(a[field]) !== String(job.sourceId) || !sourceMatches(src, a, cfg)) continue;
      for (const [k, v] of Object.entries(src.publish.fields || {})) {
        const val = fmt(String(v), vars);
        a[k] = /^-?\d+(\.\d+)?$/.test(val) ? Number(val) : val;
      }
      if (!changed.some((c) => c.id === a.id)) changed.push({ id: a.id, name: a.name });
    }
    fs.writeFileSync(file, JSON.stringify(raw, null, 2) + '\n');
  }
  job.stage = 'published';
  job.published = { at: new Date().toISOString(), file: outRel, resourcePath: vars.resourcePath, actors: changed };
  job.history.push({ at: job.published.at, event: 'publish', file: outRel });
  saveJob(root, cfg, job);
  return { job: job.id, file: outRel, resourcePath: vars.resourcePath, size: `${sheet.w}x${sheet.h}`, actors: changed, actorFiles: (cfg.actors && cfg.actors.files) || [] };
}

// ---------- status ----------

function summary(root, cfg, job, note) {
  const count = (pred) => job.frames.filter(pred).length;
  return {
    job: job.id, name: job.name, label: job.label, stage: job.stage, keyFrame: job.keyFrame,
    frames: job.frames.length, hd: count((f) => !!f.qa), qaPassed: count((f) => f.qa && f.qa.pass),
    approved: count((f) => f.review === 'approved'), rejected: count((f) => f.review === 'rejected'),
    dir: rel(root, jobDir(root, cfg, job.id)), note: note || undefined,
  };
}

function status(root, opts = {}) {
  const cfg = loadConfig(root);
  if (opts.job) {
    const job = loadJob(root, cfg, opts.job);
    return { summary: summary(root, cfg, job), frames: job.frames.map((f) => ({ id: f.id, status: f.status, review: f.review || null, qa: f.qa || null, note: f.note || null })) };
  }
  const dir = path.join(root, cfg.workDir);
  const jobs = fs.existsSync(dir) ? fs.readdirSync(dir).filter((d) => fs.existsSync(path.join(dir, d, 'job.json'))) : [];
  return { project: cfg.project || null, jobs: jobs.map((id) => summary(root, cfg, loadJob(root, cfg, id))) };
}

// ---------- review board (Open Artifact design canvas) ----------

const board = require('./board');
const helpers = { loadJob, jobDir };

function allJobIds(root, cfg) {
  const dir = path.join(root, cfg.workDir);
  return fs.existsSync(dir) ? fs.readdirSync(dir).filter((d) => fs.existsSync(path.join(dir, d, 'job.json'))) : [];
}

function boardAssets(root, opts = {}) {
  const cfg = loadConfig(root);
  const ids = opts.jobs && opts.jobs.length ? opts.jobs : allJobIds(root, cfg);
  for (const id of ids) buildReview(root, cfg, loadJob(root, cfg, id));
  return { uploads: board.assets(root, cfg, helpers, ids), next: 'Upload every file to the review canvas, then call board_write with { jobId: blobUrl }.' };
}

function boardWrite(root, opts = {}) {
  const cfg = loadConfig(root);
  if (!opts.artifactRoot) throw new PipelineError('ARTIFACT_ROOT_REQUIRED', '缺少看板画布目录 artifactRoot');
  if (!opts.blobs || !Object.keys(opts.blobs).length) throw new PipelineError('BLOBS_REQUIRED', 'blobs 需要是 { 任务编号: "/_blob/<id>" }');
  for (const [id, url] of Object.entries(opts.blobs)) {
    if (!/^\/_blob\/[A-Za-z0-9._-]+$/.test(url)) throw new PipelineError('BLOB_URL', `任务 ${id} 的图片地址应为 /_blob/<id>，收到 ${url}`);
  }
  const artifactRoot = path.isAbsolute(opts.artifactRoot) ? opts.artifactRoot : path.join(root, opts.artifactRoot);
  return board.write(root, cfg, helpers, artifactRoot, opts.blobs);
}

module.exports = { CONFIG_FILE, PipelineError, loadConfig, resolve, start, prepareAi, ingest, reprocess, decide, publish, status, buildReview, boardAssets, boardWrite };
