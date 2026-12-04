'use strict';
// Review board for an Open Artifact "design" canvas.
// Step 1 (assets): one composite PNG per job, cells = frames x [orig, base, ai, hd, diff].
// Step 2 (write):  after the agent uploads the composites, write canvas.json + one .dc.html per job.
const fs = require('node:fs');
const path = require('node:path');
const I = require('./image');

const COLS = [
  { key: 'orig', title: '原图' },
  { key: 'base', title: '2 倍底稿' },
  { key: 'ai', title: 'AI 稿' },
  { key: 'hd', title: '高清成品' },
  { key: 'diff', title: '叠图检查' },
];
const METRIC_LABELS = {
  silhouette: '轮廓重合', colorMatch: '颜色吻合', colorBalance: '色系占比', palette: '色板合规', detail: '新增细节',
};
const STAGE_LABELS = {
  key_pending: '等待生成定稿帧', key_review: '定稿帧待你确认画风', frames_pending: '画风已定，待生成其余帧',
  review: '全部帧待验收', approved: '已全部通过，待接入游戏', published: '已接入游戏',
};
const REVIEW_LABELS = { approved: '已通过', rejected: '已退回', pending: '待验收' };

function cellSize(job) {
  const fw = job.source.frameW * job.scale, fh = job.source.frameH * job.scale;
  const k = Math.max(1, Math.floor(Math.min(240 / fw, 300 / fh)));
  return { w: fw * k, h: fh * k, k };
}

function fitInto(img, w, h) {
  // Scale the AI image (any size) into the cell, keeping aspect ratio (nearest).
  const s = Math.min(w / img.w, h / img.h);
  const tw = Math.max(1, Math.round(img.w * s)), th = Math.max(1, Math.round(img.h * s));
  const out = I.create(tw, th);
  for (let y = 0; y < th; y++) for (let x = 0; x < tw; x++) {
    const sx = Math.min(img.w - 1, Math.floor(x / s)), sy = Math.min(img.h - 1, Math.floor(y / s));
    const si = I.idx(img, sx, sy), di = I.idx(out, x, y);
    out.data[di] = img.data[si]; out.data[di + 1] = img.data[si + 1]; out.data[di + 2] = img.data[si + 2]; out.data[di + 3] = img.data[si + 3];
  }
  return out;
}

/** Build composite PNGs for the given jobs; returns the files the agent must upload. */
function assets(root, cfg, helpers, jobIds) {
  const out = [];
  for (const id of jobIds) {
    const job = helpers.loadJob(root, cfg, id);
    const dir = helpers.jobDir(root, cfg, job.id);
    const cell = cellSize(job);
    const gap = 8;
    const comp = I.fill(I.create(COLS.length * (cell.w + gap), job.frames.length * (cell.h + gap)), [58, 61, 74, 255]);
    const cells = {};
    job.frames.forEach((f, row) => {
      cells[f.id] = {};
      COLS.forEach((c, col) => {
        const x = col * (cell.w + gap), y = row * (cell.h + gap);
        let file = path.join(dir, c.key === 'diff' ? 'shrunk' : c.key, `${f.id}.png`);
        if (c.key === 'diff') file = path.join(dir, 'review', `${f.id}_diff.png`);
        if (!fs.existsSync(file)) return;
        let img = I.readImage(file);
        if (c.key === 'orig') img = I.scaleNearest(img, cell.k * job.scale);
        else if (c.key === 'base' || c.key === 'hd') img = I.scaleNearest(img, cell.k);
        else if (c.key === 'diff') img = fitInto(img, cell.w, cell.h);
        else if (c.key === 'ai') img = fitInto(img, cell.w, cell.h);
        const ox = x + Math.floor((cell.w - img.w) / 2), oy = y + Math.floor((cell.h - img.h) / 2);
        I.blit(comp, img, ox, oy, true);
        cells[f.id][c.key] = { x, y };
      });
    });
    const file = path.join(dir, 'review', 'board.png');
    I.writePng(file, comp);
    fs.writeFileSync(path.join(dir, 'review', 'board.json'), JSON.stringify({ cell, gap, cells }, null, 2));
    out.push({ job: job.id, file, size: `${comp.w}x${comp.h}` });
  }
  return out;
}

const esc = (s) => String(s ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

function frameLabel(src, f) {
  const r = (src.rowLabels || [])[f.row], c = (src.colLabels || [])[f.col];
  if (r || c) return [r, c].filter(Boolean).join(' · ');
  return f.id;
}

const FONT = "system-ui, -apple-system, 'PingFang SC', 'Microsoft YaHei', 'Noto Sans SC', sans-serif";
const COLORS = { ink: '#1d2230', sub: '#4a5265', line: '#d7dbe4', card: '#ffffff', ground: '#f3f4f7', pass: '#1f7a3d', fail: '#b3261e', key: '#8a4b00', stage: '#2a4fa8', imgBg: '#3a3d4a' };

function metricHtml(qa) {
  if (!qa) return `<p style="margin: 0; font-size: 14px; color: ${COLORS.sub}">还没有高清稿</p>`;
  const rows = Object.entries(METRIC_LABELS).map(([k, label]) => {
    const v = qa.metrics[k];
    const failed = (qa.failed || []).includes(k);
    const color = k === 'detail' ? COLORS.ink : failed ? COLORS.fail : COLORS.pass;
    const mark = k === 'detail' ? '' : failed ? ' 不达标' : '';
    return `<div style="display: flex; justify-content: space-between; gap: 12px; font-size: 14px"><span style="color: ${COLORS.sub}">${label}</span><span style="color: ${color}; font-weight: 600">${(v * 100).toFixed(1)}%${mark}</span></div>`;
  }).join('\n');
  const verdict = qa.pass
    ? `<p style="margin: 0 0 6px; font-size: 15px; font-weight: 700; color: ${COLORS.pass}">自动验收通过</p>`
    : `<p style="margin: 0 0 6px; font-size: 15px; font-weight: 700; color: ${COLORS.fail}">自动验收未通过</p>`;
  return verdict + rows;
}

function artboard({ title, width, height, body }) {
  return `<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<title>${esc(title)}</title>
<script src="./support.js"></script>
</head>
<body>
<x-dc>
<helmet>
<style>
body{margin:0}
a{color:#2a4fa8}a:hover{color:#1d3a80}
</style>
</helmet>
<div style="width: ${width}px; height: ${height}px; box-sizing: border-box; padding: 40px; display: flex; flex-direction: column; gap: 24px; background: ${COLORS.ground}; font-family: ${FONT}; color: ${COLORS.ink}">
${body}
</div>
</x-dc>
<script type="text/x-dc" data-dc-script data-props='{"$preview":{"width":${width},"height":${height}}}'>
class Component extends DCLogic {
renderVals() {
return {};
}
}
</script>
</body>
</html>
`;
}

function jobArtboard(root, cfg, helpers, job, blob) {
  const meta = JSON.parse(fs.readFileSync(path.join(helpers.jobDir(root, cfg, job.id), 'review', 'board.json'), 'utf8'));
  const src = cfg.sources.find((s) => s.kind === job.kind) || {};
  const { cell } = meta;
  const labelW = 150, metricW = 250, gap = 16;
  const width = 40 * 2 + labelW + COLS.length * (cell.w + gap) + metricW;
  const rowH = cell.h + 24;
  const headerH = 210;
  const height = 40 * 2 + headerH + 44 + job.frames.length * (rowH + 16) + 20;
  const head = COLS.map((c) => `<div style="width: ${cell.w}px; flex: none; font-size: 15px; font-weight: 600; color: ${COLORS.sub}; text-align: center">${c.title}</div>`).join('\n');
  const rows = job.frames.map((f) => {
    const cells = COLS.map((c) => {
      const pos = meta.cells[f.id] && meta.cells[f.id][c.key];
      if (!pos) return `<div style="width: ${cell.w}px; height: ${cell.h}px; flex: none; border-radius: 6px; background: ${COLORS.line}; display: flex; align-items: center; justify-content: center; font-size: 13px; color: ${COLORS.sub}">待生成</div>`;
      return `<img src="${blob}" alt="${esc(job.name)} ${esc(frameLabel(src, f))} ${c.title}" style="width: ${cell.w}px; height: ${cell.h}px; flex: none; object-fit: none; object-position: -${pos.x}px -${pos.y}px; image-rendering: pixelated; border-radius: 6px; background: ${COLORS.imgBg}">`;
    }).join('\n');
    const isKey = f.id === job.keyFrame;
    const review = REVIEW_LABELS[f.review || 'pending'] || '待验收';
    const reviewColor = f.review === 'approved' ? COLORS.pass : f.review === 'rejected' ? COLORS.fail : COLORS.sub;
    return `<div style="display: flex; gap: ${gap}px; align-items: flex-start; padding: 12px; border-radius: 10px; background: ${COLORS.card}; border: 1px solid ${isKey ? '#d9a441' : COLORS.line}">
<div style="width: ${labelW - 12}px; flex: none; display: flex; flex-direction: column; gap: 6px">
<p style="margin: 0; font-size: 17px; font-weight: 700">${esc(frameLabel(src, f))}</p>
<p style="margin: 0; font-size: 13px; color: ${COLORS.sub}">帧 ${f.id}</p>
${isKey ? `<p style="margin: 0; font-size: 13px; font-weight: 700; color: ${COLORS.key}">定稿帧</p>` : ''}
<p style="margin: 0; font-size: 13px; font-weight: 600; color: ${reviewColor}">${review}</p>
${f.note ? `<p style="margin: 0; font-size: 12px; color: ${COLORS.sub}">备注：${esc(f.note)}</p>` : ''}
</div>
${cells}
<div style="width: ${metricW - 24}px; flex: none; display: flex; flex-direction: column; gap: 6px">
${metricHtml(f.qa)}
</div>
</div>`;
  }).join('\n');
  const done = job.frames.filter((f) => f.qa).length;
  const body = `<div style="height: ${headerH}px; display: flex; flex-direction: column; gap: 10px">
<p style="margin: 0; font-size: 15px; color: ${COLORS.sub}">${esc(job.label)} · ${esc(job.id)} · 原图 ${job.source.frameW}×${job.source.frameH} → 高清 ${job.source.frameW * job.scale}×${job.source.frameH * job.scale}</p>
<h1 style="margin: 0; font-size: 40px; line-height: 1.15">${esc(job.name)}</h1>
<p style="margin: 0; font-size: 18px; font-weight: 700; color: ${COLORS.stage}">${esc(STAGE_LABELS[job.stage] || job.stage)}</p>
<p style="margin: 0; font-size: 15px; color: ${COLORS.sub}">已出高清稿 ${done} / ${job.frames.length} 帧 · 叠图检查：灰色＝与原图一致，黄色＝颜色偏了，红色＝轮廓变了</p>
<p style="margin: 0; font-size: 15px; color: ${COLORS.ink}">验收方法：按 C 点在某一帧上留评论，写「通过」或「退回：原因」，然后点 Send to Cindy。</p>
</div>
<div style="display: flex; gap: ${gap}px; padding: 0 12px"><div style="width: ${labelW - 12}px; flex: none"></div>${head}</div>
${rows}`;
  return { html: artboard({ title: job.name, width, height, body }), width, height };
}

function mainArtboard(cfg, jobs) {
  const width = 1200;
  const items = jobs.map((j) => {
    const done = j.frames.filter((f) => f.qa).length;
    const approved = j.frames.filter((f) => f.review === 'approved').length;
    return `<div style="display: flex; justify-content: space-between; align-items: center; gap: 16px; padding: 18px 22px; border-radius: 10px; background: ${COLORS.card}; border: 1px solid ${COLORS.line}">
<div style="display: flex; flex-direction: column; gap: 4px"><p style="margin: 0; font-size: 22px; font-weight: 700">${esc(j.name)}</p><p style="margin: 0; font-size: 14px; color: ${COLORS.sub}">${esc(j.label)} · ${esc(j.id)}</p></div>
<div style="display: flex; flex-direction: column; gap: 4px; align-items: flex-end"><p style="margin: 0; font-size: 16px; font-weight: 700; color: ${COLORS.stage}">${esc(STAGE_LABELS[j.stage] || j.stage)}</p><p style="margin: 0; font-size: 14px; color: ${COLORS.sub}">高清稿 ${done}/${j.frames.length} · 已通过 ${approved}/${j.frames.length}</p></div>
</div>`;
  }).join('\n');
  const height = 40 * 2 + 260 + jobs.length * 100;
  const body = `<div style="display: flex; flex-direction: column; gap: 10px">
<h1 style="margin: 0; font-size: 44px">${esc(cfg.project || '像素高清化')} · 验收看板</h1>
<p style="margin: 0; font-size: 17px; color: ${COLORS.sub}">流程：原图 → 2 倍底稿（MMPX，只用原有颜色）→ AI 加细节 → 对齐像素网格、按区域锁回原版颜色 → 自动验收 → 你在这里确认 → 接入游戏</p>
<p style="margin: 0; font-size: 17px; color: ${COLORS.ink}">右侧每块画板是一个角色。按 C 点在某一帧上留评论，写「通过」或「退回：原因」，然后点 Send to Cindy。</p>
</div>
${items}`;
  return { html: artboard({ title: '验收总览', width, height, body }), width, height };
}

/** Write canvas.json + artboards into an Open Artifact design canvas root. blobs: { jobId: '/_blob/<id>' }. */
function write(root, cfg, helpers, artifactRoot, blobs) {
  const projectDir = path.join(artifactRoot, 'project');
  fs.mkdirSync(projectDir, { recursive: true });
  const indexFile = path.join(projectDir, 'canvas.json');
  const index = fs.existsSync(indexFile) ? JSON.parse(fs.readFileSync(indexFile, 'utf8')) : {
    v: 3, createdOnFiles: { v: 1, at: new Date().toISOString() }, title: '像素高清化验收看板',
    launch: { view: 'canvas' }, pages: [], boards: {}, order: [], notes: {}, designSystems: [],
  };
  const jobs = Object.keys(blobs).map((id) => helpers.loadJob(root, cfg, id));
  const allIds = new Set(Object.keys(index.boards || {}).filter((k) => k !== 'Main.dc.html').map((k) => k.replace(/\.dc\.html$/, '')));
  for (const id of Object.keys(blobs)) allIds.add(id);
  const listed = [...allIds].filter((id) => fs.existsSync(path.join(helpers.jobDir(root, cfg, id), 'job.json'))).map((id) => helpers.loadJob(root, cfg, id));
  const main = mainArtboard(cfg, listed);
  fs.writeFileSync(path.join(projectDir, 'Main.dc.html'), main.html);
  index.boards = index.boards || {};
  index.boards['Main.dc.html'] = { ...(index.boards['Main.dc.html'] || {}), x: 0, y: 0, w: main.width, h: main.height, title: '验收总览' };
  let x = main.width + 80;
  const order = ['Main.dc.html'];
  for (const j of listed) {
    const name = `${j.id}.dc.html`;
    if (blobs[j.id]) {
      const ab = jobArtboard(root, cfg, helpers, j, blobs[j.id]);
      fs.writeFileSync(path.join(projectDir, name), ab.html);
      index.boards[name] = { ...(index.boards[name] || {}), w: ab.width, h: ab.height, title: `${j.name} · ${j.label}` };
    }
    const b = index.boards[name];
    if (b) { b.x = x; b.y = 0; x += b.w + 80; order.push(name); }
  }
  index.order = order;
  fs.writeFileSync(indexFile, JSON.stringify(index, null, 2));
  return { artifactRoot, boards: order, updated: jobs.map((j) => j.id) };
}

module.exports = { assets, write };
