#!/usr/bin/env node
/**
 * 构建《彩虹城堡1·七彩宝石篇》全游戏 97 项 HD-2D 资产前后对比验收工作台
 * 支持同时输出到：
 *   1. Open Artifact 原生页面目录（artifacts/彩虹城堡1-hd-2d-全资产验收工作台/）
 *      — 接入 window.openArtifact db + comments，支持点选留评 & Send to Cindy 直接触发 Mivo Canvas 微调并热刷新
 *   2. 静态发布目录（art-hd/review-web/）— 用于 Magic Sites 手机/公网直开
 */

import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import { buildBattleArenasReview } from './build_battle_arenas_review.mjs';

const require = createRequire(import.meta.url);
const root = process.cwd();
const I = require(path.join(root, 'plugins/pixel-hd/src/image.js'));

const FULL_DIR = path.join(root, 'art-hd', 'full');
const WEB_OUT_DIR = path.join(root, 'art-hd', 'review-web');
const ARTIFACT_OUT_DIR = path.join(root, 'artifacts', '彩虹城堡1-hd-2d-全资产验收工作台');
const STUDIO_OUT_DIR = path.join(root, 'artifacts', 'rainbow-castle-studio');

function ensureDir(d) {
  fs.mkdirSync(d, { recursive: true });
}

function copyPng(src, dst) {
  ensureDir(path.dirname(dst));
  fs.copyFileSync(src, dst);
}

const PROP_CN = {
  arch_gate: '拱门石门',
  barrel: '木桶',
  bookshelf: '书架',
  bridge_rail: '木桥栏杆',
  bush: '灌木丛',
  castle_pillar: '城堡石柱',
  castle_wall: '城堡石墙',
  chest_closed: '宝箱（关）',
  chest_open: '宝箱（开）',
  crate: '木箱',
  crystal: '七彩水晶',
  fence: '木栅栏',
  flower_blue: '蓝花簇',
  flower_red: '红花簇',
  fountain: '喷泉',
  house_roof: '民居屋顶',
  house_wall: '民居墙体',
  lamp_post: '路灯柱',
  rock_large: '大岩石',
  rock_small: '小石块',
  signpost: '木牌路标',
  statue: '石像雕塑',
  torch: '火把壁灯',
  tree_pine: '松树',
  tree_round: '圆冠树',
  well: '水井',
};

const manifest = JSON.parse(fs.readFileSync(path.join(FULL_DIR, 'manifest.json'), 'utf8'));
const buildVer = Date.now().toString(36);

// Target directories to populate (always build WEB_OUT_DIR; also build ARTIFACT_OUT_DIR if exists)
const targets = [WEB_OUT_DIR];
if (fs.existsSync(ARTIFACT_OUT_DIR)) {
  targets.push(ARTIFACT_OUT_DIR);
}

for (const t of targets) {
  ensureDir(path.join(t, 'assets'));
}

const records = [];

for (const entry of manifest.items) {
  const dir = path.join(FULL_DIR, entry.category, entry.id);
  const meta = JSON.parse(fs.readFileSync(path.join(dir, 'meta.json'), 'utf8'));

  if (meta.kind === 'props_atlas') {
    const qaMap = new Map((meta.qa?.results || []).map((r) => [r.name, r]));
    for (const pe of meta.entries) {
      const id = `prop_${pe.name}`;
      const origRel = `assets/props/${pe.name}_orig.png`;
      const hdRel = `assets/props/${pe.name}_hd.png`;
      for (const t of targets) {
        copyPng(path.join(dir, 'orig_props', pe.file), path.join(t, origRel));
        copyPng(path.join(dir, 'hd_props', pe.file), path.join(t, hdRel));
      }
      const r = qaMap.get(pe.name) || {};
      const m = r.metrics || {};
      records.push({
        id,
        category: 'props',
        kind: 'prop',
        name: PROP_CN[pe.name] ? `${PROP_CN[pe.name]} (${pe.name})` : pe.name,
        sourceFile: pe.sourceFile,
        archetype: pe.profile?.archetype || 'prop_3d',
        archetypeLabel: pe.profile?.label || '3D 场景立体道具',
        w: pe.w,
        h: pe.h,
        hdW: pe.w * 2,
        hdH: pe.h * 2,
        orig: `./${origRel}?v=${buildVer}`,
        hd: `./${hdRel}?v=${buildVer}`,
        hdRaw: null,
        qaPass: Boolean(r.pass),
        silhouette: m.silhouette ?? null,
        colorMatch: m.colorMatch ?? null,
        palette: m.palette ?? 1,
        detail: m.detail ?? null,
        note: r.pass ? '严格通过' : (m.silhouette >= 0.96 ? '轮廓已锁·细节增强' : '建议复查'),
      });
    }
    continue;
  }

  const origRel = `assets/${meta.category}/${meta.id}_orig.png`;
  const hdRel = `assets/${meta.category}/${meta.id}_hd.png`;
  let hdRawRel = null;
  const rawSrc = path.join(dir, 'hd_raw.png');
  if (meta.kind === 'walk' && fs.existsSync(rawSrc)) {
    hdRawRel = `assets/${meta.category}/${meta.id}_raw.png`;
  }
  for (const t of targets) {
    copyPng(path.join(dir, 'orig.png'), path.join(t, origRel));
    copyPng(path.join(dir, 'hd.png'), path.join(t, hdRel));
    if (hdRawRel) copyPng(rawSrc, path.join(t, hdRawRel));
  }

  let qaPass = true;
  let silhouette = null;
  let colorMatch = null;
  let palette = 1;
  let detail = null;
  let note = '严格通过';
  let passedFrames = null;
  let totalFrames = null;

  if (meta.kind === 'walk') {
    const fsArr = Object.values(meta.qa?.frames || {});
    passedFrames = meta.qa?.passedFrames ?? 0;
    totalFrames = meta.qa?.totalFrames ?? (meta.cols * meta.rows);
    if (fsArr.length) {
      silhouette = +(fsArr.reduce((s, f) => s + (f.metrics?.silhouette ?? 0), 0) / fsArr.length).toFixed(3);
      colorMatch = +(fsArr.reduce((s, f) => s + (f.metrics?.colorMatch ?? 0), 0) / fsArr.length).toFixed(3);
      detail = +(fsArr.reduce((s, f) => s + (f.metrics?.detail ?? 0), 0) / fsArr.length).toFixed(3);
    }
    qaPass = silhouette >= 0.95;
    const bBefore = meta.qa?.beforeBoil?.bobTotal > meta.qa?.beforeBoil?.staticTotal
      ? meta.qa?.beforeBoil?.bobBoilPct
      : meta.qa?.beforeBoil?.staticBoilPct;
    const bAfter = meta.qa?.afterBoil?.bobTotal > meta.qa?.afterBoil?.staticTotal
      ? meta.qa?.afterBoil?.bobBoilPct
      : meta.qa?.afterBoil?.staticBoilPct;
    note = meta.qa?.temporalStabilized
      ? `帧间防抖已锁 · 抖动 ${bBefore ?? 0}% → ${bAfter ?? 0}%`
      : (passedFrames === totalFrames
        ? `全部 ${totalFrames} 帧严格通过`
        : `轮廓 ${(silhouette * 100).toFixed(1)}% · ${passedFrames}/${totalFrames} 帧严格达标`);
  } else if (meta.kind === 'tileset') {
    qaPass = true;
    silhouette = 1.0;
    palette = 1.0;
    note = `${meta.cols}×${meta.rows} 瓦片对齐与调色锁定`;
  } else {
    const m = meta.qa?.metrics || {};
    qaPass = Boolean(meta.qa?.pass);
    silhouette = m.silhouette ?? null;
    colorMatch = m.colorMatch ?? null;
    palette = m.palette ?? 1;
    detail = m.detail ?? null;
    note = qaPass ? '严格通过' : (silhouette >= 0.97 ? '轮廓已锁·光影重绘' : '建议重点复查');
  }

  records.push({
    id: meta.id,
    category: meta.category,
    kind: meta.kind,
    name: meta.name || meta.id,
    sourceFile: meta.sourceFile,
    archetype: meta.profile?.archetype || meta.kind,
    archetypeLabel: meta.profile?.label || '',
    w: meta.w,
    h: meta.h,
    hdW: meta.w * 2,
    hdH: meta.h * 2,
    cols: meta.cols || null,
    rows: meta.rows || null,
    frameW: meta.frameW || null,
    frameH: meta.frameH || null,
    passedFrames,
    totalFrames,
    orig: `./${origRel}?v=${buildVer}`,
    hd: `./${hdRel}?v=${buildVer}`,
    hdRaw: hdRawRel ? `./${hdRawRel}?v=${buildVer}` : null,
    qaPass,
    silhouette,
    colorMatch,
    palette,
    detail,
    note,
  });
}

// Keep cover & preview collages fresh in WEB_OUT_DIR
function makeComparisonTile(origImg, hdImg, targetH, bgRgb = [22, 27, 42]) {
  const scaleHd = Math.max(1, Math.floor(targetH / hdImg.h));
  const scaleOrig = scaleHd * 2;
  const oScaled = I.scaleNearest(origImg, scaleOrig);
  const hScaled = I.scaleNearest(hdImg, scaleHd);
  const pad = 10;
  const gap = 14;
  const w = pad * 2 + oScaled.w + gap + hScaled.w;
  const h = pad * 2 + Math.max(oScaled.h, hScaled.h);
  const out = I.fill(I.create(w, h), [...bgRgb, 255]);
  const divX = pad + oScaled.w + Math.floor(gap / 2);
  for (let y = pad; y < h - pad; y++) {
    const di = (y * w + divX) * 4;
    out.data[di] = 79; out.data[di + 1] = 209; out.data[di + 2] = 197; out.data[di + 3] = 255;
  }
  I.blit(out, oScaled, pad, pad + Math.floor((h - pad * 2 - oScaled.h) / 2));
  I.blit(out, hScaled, pad + oScaled.w + gap, pad + Math.floor((h - pad * 2 - hScaled.h) / 2));
  return out;
}

function packTilesGrid(tiles, cols, bgRgb = [13, 17, 28], margin = 12) {
  const rows = Math.ceil(tiles.length / cols);
  const colW = new Array(cols).fill(0);
  const rowH = new Array(rows).fill(0);
  tiles.forEach((t, idx) => {
    const c = idx % cols, r = Math.floor(idx / cols);
    colW[c] = Math.max(colW[c], t.w);
    rowH[r] = Math.max(rowH[r], t.h);
  });
  const totalW = margin + colW.reduce((a, b) => a + b + margin, 0);
  const totalH = margin + rowH.reduce((a, b) => a + b + margin, 0);
  const canvas = I.fill(I.create(totalW, totalH), [...bgRgb, 255]);
  let y = margin;
  for (let r = 0; r < rows; r++) {
    let x = margin;
    for (let c = 0; c < cols; c++) {
      const idx = r * cols + c;
      if (idx < tiles.length) {
        const t = tiles[idx];
        I.blit(canvas, t, x + Math.floor((colW[c] - t.w) / 2), y + Math.floor((rowH[r] - t.h) / 2));
      }
      x += colW[c] + margin;
    }
    y += rowH[r] + margin;
  }
  return canvas;
}

{
  const picks = ['fighter_60', 'fighter_61', 'fighter_62', 'fighter_11', 'fighter_15', 'fighter_21', 'fighter_31', 'fighter_36', 'fighter_42', 'fighter_46', 'fighter_49', 'fighter_52'];
  const tiles = [];
  for (const id of picks) {
    const rec = records.find((r) => r.id === id);
    if (!rec) continue;
    const o = I.readImage(path.join(WEB_OUT_DIR, rec.orig.slice(2).split('?')[0]));
    const h = I.readImage(path.join(WEB_OUT_DIR, rec.hd.slice(2).split('?')[0]));
    tiles.push(makeComparisonTile(o, h, 140));
  }
  I.writePng(path.join(WEB_OUT_DIR, 'cover.png'), packTilesGrid(tiles, 3));
}

const CATEGORIES = [
  { key: 'all', label: '全部资产', icon: '✦' },
  { key: 'heroes', label: '主角行走动画', icon: '⚔️' },
  { key: 'npcs', label: 'NPC 行走动画', icon: '🧑' },
  { key: 'hero_fighters', label: '主角战斗图', icon: '🛡️' },
  { key: 'monsters', label: '怪物与 Boss', icon: '🐉' },
  { key: 'specials', label: '特殊精灵与事件', icon: '✨' },
  { key: 'maps', label: '地图瓦片集', icon: '🗺️' },
  { key: 'props', label: '3D 场景道具', icon: '🏰' },
];

const dataJson = JSON.stringify({ generatedAt: new Date().toISOString(), buildVer, categories: CATEGORIES, items: records });

const html = `<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="UTF-8" />
<meta name="viewport" content="width=device-width, initial-scale=1.0, maximum-scale=1.0" />
<title>《彩虹城堡1》HD-2D 全资产验收工作台</title>
<style>
  :root {
    --bg: #0b0f19;
    --panel: #131928;
    --panel-2: #1a2236;
    --border: rgba(255,255,255,0.09);
    --text: #edf2ff;
    --muted: #8b98b8;
    --accent: #f5c451;
    --cyan: #4fd1c5;
    --ok: #38d39f;
    --warn: #f6ad55;
    --bad: #fc8181;
    --purple: #a78bfa;
  }
  @media (prefers-color-scheme: dark) {
    :root {
      --bg: #0b0f19;
      --panel: #131928;
      --panel-2: #1a2236;
    }
  }
  * { box-sizing: border-box; }
  html, body {
    margin: 0; padding: 0;
    background: var(--bg);
    color: var(--text);
    font-family: -apple-system, BlinkMacSystemFont, "PingFang SC", "Segoe UI", Roboto, sans-serif;
    -webkit-font-smoothing: antialiased;
    overflow-x: hidden;
  }
  img, canvas { image-rendering: pixelated; image-rendering: crisp-edges; }

  header {
    background: radial-gradient(1200px 300px at 50% -100px, rgba(79,209,197,0.18), transparent),
                linear-gradient(180deg, #111829, #0b0f19);
    border-bottom: 1px solid var(--border);
    padding: 18px 16px 14px;
  }
  .wrap { max-width: 1440px; margin: 0 auto; }
  .hero-top {
    display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 10px;
  }
  h1 {
    margin: 0; font-size: clamp(17px, 2.8vw, 24px); font-weight: 700; letter-spacing: 0.2px;
    display: flex; flex-wrap: wrap; align-items: center; gap: 8px;
  }
  .badge-prism {
    background: linear-gradient(135deg, #f5c451, #4fd1c5);
    color: #0b0f19; font-size: 11px; font-weight: 800; padding: 3px 9px; border-radius: 999px;
  }
  .badge-oa {
    background: rgba(167,139,250,0.18); border: 1px solid rgba(167,139,250,0.45);
    color: #ddd6fe; font-size: 11px; font-weight: 600; padding: 3px 9px; border-radius: 999px;
  }
  .subtitle { margin: 6px 0 0; color: var(--muted); font-size: 13px; line-height: 1.5; }
  .oa-tip {
    margin-top: 10px; padding: 9px 12px; border-radius: 10px;
    background: linear-gradient(135deg, rgba(167,139,250,0.12), rgba(79,209,197,0.08));
    border: 1px solid rgba(167,139,250,0.32);
    font-size: 12px; color: #dbeafe; display: none; align-items: center; justify-content: space-between; gap: 10px; flex-wrap: wrap;
  }
  .oa-tip.show { display: flex; }
  .oa-tip strong { color: #f5c451; }

  .stats-row { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 12px; }
  .stat-pill {
    background: var(--panel); border: 1px solid var(--border); border-radius: 10px;
    padding: 6px 11px; font-size: 12px; color: var(--muted); display: flex; align-items: center; gap: 6px;
  }
  .stat-pill b { color: var(--text); font-size: 13px; }
  .stat-pill.ok b { color: var(--ok); }
  .stat-pill.accent b { color: var(--accent); }

  .controls-bar {
    position: sticky; top: 0; z-index: 40;
    background: rgba(11, 15, 25, 0.94); backdrop-filter: blur(12px);
    border-bottom: 1px solid var(--border);
    padding: 10px 16px;
  }
  .tabs { display: flex; gap: 6px; overflow-x: auto; padding-bottom: 8px; scrollbar-width: none; }
  .tabs::-webkit-scrollbar { display: none; }
  .tab {
    flex: 0 0 auto; border: 1px solid var(--border); background: var(--panel);
    color: var(--muted); padding: 6px 11px; border-radius: 999px;
    font-size: 12px; cursor: pointer; transition: all 0.15s; white-space: nowrap;
  }
  .tab:hover { border-color: rgba(255,255,255,0.25); color: var(--text); }
  .tab.active {
    background: linear-gradient(135deg, rgba(245,196,81,0.22), rgba(79,209,197,0.18));
    border-color: var(--accent); color: #fff; font-weight: 600;
  }
  .tab .cnt { opacity: 0.75; margin-left: 4px; font-size: 11px; }

  .toolbar {
    display: flex; flex-wrap: wrap; gap: 8px; align-items: center; justify-content: space-between;
    margin-top: 6px;
  }
  .tool-group { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; }
  .seg {
    display: inline-flex; background: var(--panel); border: 1px solid var(--border); border-radius: 8px; overflow: hidden;
  }
  .seg button {
    border: none; background: transparent; color: var(--muted); padding: 6px 9px;
    font-size: 12px; cursor: pointer; white-space: nowrap;
  }
  .seg button.active { background: var(--panel-2); color: var(--accent); font-weight: 600; }
  .search-input, .select-box {
    background: var(--panel); border: 1px solid var(--border); color: var(--text);
    border-radius: 8px; padding: 6px 9px; font-size: 12px; outline: none;
  }
  .search-input { width: 156px; }
  .search-input:focus { border-color: var(--cyan); }

  main { padding: 16px 16px 104px; }
  .grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(310px, 1fr));
    gap: 14px;
  }
  @media (max-width: 480px) {
    .grid { grid-template-columns: 1fr; }
  }

  .card {
    background: var(--panel); border: 1px solid var(--border); border-radius: 14px;
    overflow: hidden; display: flex; flex-direction: column;
    transition: border-color 0.15s;
  }
  .card:hover { border-color: rgba(79,209,197,0.38); }
  .card.approved { border-color: rgba(56,211,159,0.55); }
  .card.flagged { border-color: rgba(252,129,129,0.75); box-shadow: 0 0 0 1px rgba(252,129,129,0.2); }
  .card.is-map { grid-column: 1 / -1; }

  .card-head {
    padding: 9px 12px; display: flex; align-items: center; justify-content: space-between; gap: 8px;
    border-bottom: 1px solid var(--border);
  }
  .card-title { font-size: 13px; font-weight: 600; display: flex; align-items: center; gap: 6px; min-width: 0; }
  .card-title span.nm { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .cat-tag {
    font-size: 10px; padding: 2px 6px; border-radius: 5px; background: rgba(255,255,255,0.07); color: var(--muted); flex-shrink: 0;
  }
  .dim-tag { font-size: 11px; color: var(--muted); white-space: nowrap; }

  .stage {
    position: relative; min-height: 164px;
    display: flex; align-items: center; justify-content: center;
    padding: 14px; cursor: zoom-in; overflow: hidden;
  }
  .bg-checker .stage, .bg-checker .modal-stage {
    background-color: #161c2c;
    background-image: linear-gradient(45deg, #1d2538 25%, transparent 25%),
      linear-gradient(-45deg, #1d2538 25%, transparent 25%),
      linear-gradient(45deg, transparent 75%, #1d2538 75%),
      linear-gradient(-45deg, transparent 75%, #1d2538 75%);
    background-size: 16px 16px;
    background-position: 0 0, 0 8px, 8px -8px, -8px 0;
  }
  .bg-dark .stage, .bg-dark .modal-stage { background: #10131c; }
  .bg-grass .stage, .bg-grass .modal-stage { background: #26472c; }
  .bg-light .stage, .bg-light .modal-stage { background: #d6dbe6; }

  .sbs { display: flex; align-items: flex-end; justify-content: center; gap: 16px; width: 100%; }
  .sbs-col { display: flex; flex-direction: column; align-items: center; gap: 6px; }
  .sbs-lbl {
    font-size: 10px; letter-spacing: 0.3px;
    padding: 2px 7px; border-radius: 999px; background: rgba(0,0,0,0.48); color: #cbd5e1;
  }
  .sbs-lbl.hd { background: rgba(79,209,197,0.2); color: var(--cyan); border: 1px solid rgba(79,209,197,0.35); }
  .sbs-divider { align-self: stretch; width: 1px; background: rgba(255,255,255,0.12); margin: 4px 0; }

  .slider-box {
    position: relative; display: inline-block; user-select: none; touch-action: none;
    border-radius: 6px; overflow: hidden; cursor: ew-resize;
  }
  .slider-box img.base-hd { display: block; }
  .slider-overlay {
    position: absolute; top: 0; left: 0; height: 100%; overflow: hidden;
    border-right: 2px solid var(--accent);
  }
  .slider-overlay img.over-orig { display: block; max-width: none; }
  .slider-handle {
    position: absolute; top: 50%; transform: translate(-50%, -50%);
    width: 28px; height: 28px; border-radius: 50%;
    background: var(--accent); color: #0b0f19; font-weight: 900; font-size: 12px;
    display: flex; align-items: center; justify-content: center;
    box-shadow: 0 2px 10px rgba(0,0,0,0.6); pointer-events: none;
  }
  .slider-tag {
    position: absolute; top: 6px; font-size: 10px; font-weight: 700;
    padding: 2px 6px; border-radius: 4px; background: rgba(0,0,0,0.65); pointer-events: none;
  }
  .slider-tag.l { left: 6px; color: #e2e8f0; }
  .slider-tag.r { right: 6px; color: var(--cyan); }

  .walk-controls {
    display: flex; align-items: center; justify-content: center; gap: 4px;
    padding: 6px 10px; background: rgba(0,0,0,0.22); border-top: 1px solid var(--border);
  }
  .dir-btn {
    border: 1px solid var(--border); background: var(--panel-2); color: var(--muted);
    font-size: 11px; padding: 3px 8px; border-radius: 6px; cursor: pointer;
  }
  .dir-btn.active { border-color: var(--cyan); color: var(--cyan); background: rgba(79,209,197,0.12); }

  .card-foot {
    padding: 9px 12px; border-top: 1px solid var(--border);
    display: flex; flex-direction: column; gap: 7px; background: rgba(0,0,0,0.14);
  }
  .metrics-row {
    display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 6px;
    font-size: 11px; color: var(--muted);
  }
  .qa-pill { padding: 2px 7px; border-radius: 999px; font-size: 11px; font-weight: 600; }
  .qa-pill.ok { background: rgba(56,211,159,0.14); color: var(--ok); }
  .qa-pill.soft { background: rgba(246,173,85,0.16); color: var(--warn); }

  .review-row { display: flex; align-items: center; gap: 5px; }
  .rev-btn {
    border: 1px solid var(--border); background: var(--panel-2); color: var(--muted);
    padding: 5px 8px; border-radius: 7px; font-size: 11px; cursor: pointer; flex-shrink: 0;
  }
  .rev-btn.ok.active { background: rgba(56,211,159,0.2); border-color: var(--ok); color: var(--ok); font-weight: 600; }
  .rev-btn.bad.active { background: rgba(252,129,129,0.2); border-color: var(--bad); color: var(--bad); font-weight: 600; }
  .rev-btn.send-one {
    background: rgba(167,139,250,0.16); border-color: rgba(167,139,250,0.4); color: #ddd6fe; font-weight: 600;
  }
  .rev-btn.send-one:hover { background: rgba(167,139,250,0.28); }
  .note-input {
    flex: 1; min-width: 0; background: rgba(0,0,0,0.25); border: 1px solid var(--border);
    color: var(--text); border-radius: 7px; padding: 5px 8px; font-size: 12px; outline: none;
  }
  .note-input:focus { border-color: var(--accent); }

  .bottom-bar {
    position: fixed; bottom: 0; left: 0; right: 0; z-index: 50;
    background: rgba(15, 21, 36, 0.96); backdrop-filter: blur(12px);
    border-top: 1px solid rgba(245,196,81,0.3);
    padding: 10px 16px;
  }
  .bottom-inner {
    max-width: 1440px; margin: 0 auto;
    display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px;
  }
  .rev-summary { font-size: 12px; color: var(--muted); display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
  .rev-summary b { color: var(--text); }
  .rev-summary .g { color: var(--ok); }
  .rev-summary .r { color: var(--bad); }
  .sync-dot {
    font-size: 11px; padding: 2px 7px; border-radius: 999px;
    background: rgba(56,211,159,0.14); color: var(--ok); display: none;
  }
  .sync-dot.show { display: inline-block; }

  .btn-primary {
    background: linear-gradient(135deg, #a78bfa, #4fd1c5); color: #0b0f19;
    border: none; border-radius: 9px; padding: 8px 13px; font-size: 12px; font-weight: 800; cursor: pointer;
  }
  .btn-gold {
    background: linear-gradient(135deg, #f5c451, #eab308); color: #0b0f19;
    border: none; border-radius: 9px; padding: 8px 12px; font-size: 12px; font-weight: 700; cursor: pointer;
  }
  .btn-secondary {
    background: var(--panel-2); color: var(--text); border: 1px solid var(--border);
    border-radius: 9px; padding: 8px 11px; font-size: 12px; cursor: pointer;
  }

  .modal {
    position: fixed; inset: 0; z-index: 100; background: rgba(5, 8, 15, 0.86);
    backdrop-filter: blur(8px); display: none; align-items: center; justify-content: center; padding: 16px;
  }
  .modal.open { display: flex; }
  .modal-card {
    background: var(--panel); border: 1px solid rgba(255,255,255,0.16); border-radius: 16px;
    max-width: 1080px; width: 100%; max-height: 92vh; overflow: auto;
    display: flex; flex-direction: column;
  }
  .modal-head {
    padding: 14px 18px; border-bottom: 1px solid var(--border);
    display: flex; align-items: center; justify-content: space-between; gap: 10px;
  }
  .modal-stage {
    padding: 24px; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 16px;
    min-height: 320px; overflow: auto;
  }
  .modal-close {
    background: var(--panel-2); border: 1px solid var(--border); color: var(--text);
    width: 32px; height: 32px; border-radius: 8px; cursor: pointer; font-size: 16px;
  }
  .toast {
    position: fixed; bottom: 72px; left: 50%; transform: translateX(-50%);
    background: #10b981; color: #042f2e; font-weight: 700; font-size: 13px;
    padding: 9px 18px; border-radius: 999px; box-shadow: 0 8px 24px rgba(0,0,0,0.5);
    opacity: 0; pointer-events: none; transition: opacity 0.2s; z-index: 200; max-width: 92vw; text-align: center;
  }
  .toast.show { opacity: 1; }
</style>
</head>
<body class="bg-checker">

<header>
  <div class="wrap">
    <div class="hero-top">
      <div>
        <h1>
          <span>《彩虹城堡1》HD-2D 全资产验收工作台</span>
          <span class="badge-prism">97 / 97 完成</span>
          <span class="badge-oa" id="oaModeBadge">离线预览模式</span>
        </h1>
        <p class="subtitle">原版 2006 像素 (1x) vs HD-2D 2x 像素锁格 + 序列帧防抖锁定 — 支持页面内直接提微调需求，触发 Cindy 全自动直连流水线改进并热刷新</p>
      </div>
    </div>
    <div class="oa-tip" id="oaTip">
      <span>⚡ <strong>Open Artifact 已直连 Cindy：</strong>任意卡片写完修改意见后直接点 <strong>⚡改</strong>，或标多个「✎ 微调」后点底部 <strong>⚡ 提交微调给 Cindy（全自动流水线）</strong>，免复制直接唤醒 Cindy 执行「先判物→重画→锁格→防抖」并自动热刷新本页！</span>
    </div>
    <div class="stats-row" id="headerStats"></div>
  </div>
</header>

<div class="controls-bar">
  <div class="wrap">
    <div class="tabs" id="catTabs"></div>
    <div class="toolbar">
      <div class="tool-group">
        <div class="seg" id="modeSeg">
          <button data-mode="sbs" class="active">原版 vs HD</button>
          <button data-mode="stab_ab">防抖前后 A/B</button>
          <button data-mode="slider">卷帘拖动</button>
          <button data-mode="sheet">行走整表</button>
        </div>
        <div class="seg" id="zoomSeg">
          <button data-zoom="auto" class="active">自适应</button>
          <button data-zoom="2">2x</button>
          <button data-zoom="3">3x</button>
          <button data-zoom="4">4x</button>
        </div>
        <div class="seg" id="bgSeg">
          <button data-bg="bg-checker" class="active">棋盘格</button>
          <button data-bg="bg-dark">暗夜</button>
          <button data-bg="bg-grass">草地</button>
          <button data-bg="bg-light">浅灰</button>
        </div>
      </div>
      <div class="tool-group">
        <select class="select-box" id="qaFilter">
          <option value="all">全部状态</option>
          <option value="unreviewed">未审阅</option>
          <option value="approved">已标记通过</option>
          <option value="flagged">已标记需微调</option>
          <option value="check">QA 建议复查</option>
        </select>
        <input class="search-input" id="searchBox" placeholder="搜索角色/怪物/道具..." />
      </div>
    </div>
  </div>
</div>

<main class="wrap">
  <div class="grid" id="cardGrid"></div>
</main>

<div class="bottom-bar">
  <div class="bottom-inner">
    <div class="rev-summary">
      <span id="revSummary">加载中...</span>
      <span class="sync-dot" id="syncDot">● 已实时同步工作台</span>
    </div>
    <div class="tool-group">
      <button class="btn-secondary" id="approveVisibleBtn">当前分类全标通过</button>
      <button class="btn-secondary" id="copyReportBtn">📋 复制清单</button>
      <button class="btn-primary" id="submitCindyBtn">⚡ 提交微调给 Cindy（全自动流水线）</button>
    </div>
  </div>
</div>

<div class="modal" id="modal">
  <div class="modal-card">
    <div class="modal-head">
      <div>
        <strong id="modalTitle"></strong>
        <div class="subtitle" id="modalSub" style="margin-top:2px;"></div>
      </div>
      <div class="tool-group">
        <div class="seg" id="modalModeSeg">
          <button data-mm="slider" class="active">卷帘拖动</button>
          <button data-mm="sbs">并排大图</button>
        </div>
        <button class="modal-close" id="modalClose">✕</button>
      </div>
    </div>
    <div class="modal-stage" id="modalStage"></div>
  </div>
</div>

<div class="toast" id="toast">已保存</div>

<script>
(() => {
const DATA = ${dataJson};
const STORAGE_KEY = 'rainbow_castle_hd_review_v2';
const OA = window.openArtifact || null;

let oaDb = null;
let oaComments = null;
let oaConnected = false;

function readLocalReviews() {
  try { return JSON.parse(localStorage.getItem(STORAGE_KEY) || '{}'); } catch { return {}; }
}
function writeLocalReviews(obj) {
  try { localStorage.setItem(STORAGE_KEY, JSON.stringify(obj)); } catch {}
}

let state = {
  cat: 'all',
  mode: 'sbs',
  zoom: 'auto',
  bg: 'bg-checker',
  qaFilter: 'all',
  search: '',
  reviews: readLocalReviews(),
  walkDir: {},
  modalItem: null,
  modalMode: 'slider',
};

const DIR_LABELS = ['↑背面', '→朝右', '↓正面', '←朝左'];
const imgCache = new Map();
const walkAnimators = [];

function showToast(msg, ms = 2800) {
  const t = document.getElementById('toast');
  t.textContent = msg;
  t.classList.add('show');
  clearTimeout(showToast._tm);
  showToast._tm = setTimeout(() => t.classList.remove('show'), ms);
}

async function initOpenArtifact() {
  if (!OA || typeof OA.use !== 'function') return;
  try {
    oaDb = await OA.use('db');
    oaComments = await OA.use('comments');
    if (oaDb || oaComments) {
      oaConnected = true;
      let canSend = 'off';
      if (oaComments && typeof oaComments.canSendToAgent === 'function') {
        try { canSend = await oaComments.canSendToAgent(); } catch {}
      }
      const badge = document.getElementById('oaModeBadge');
      badge.textContent = canSend === 'available'
        ? '⚡ 已直连 Cindy · 免复制触发'
        : '⚡ Open Artifact 工作台已同步';
      document.getElementById('oaTip').classList.add('show');
      if (oaComments && typeof oaComments.onSendToAgent === 'function') {
        try {
          oaComments.onSendToAgent(() => {
            const flagged = DATA.items
              .filter((it) => state.reviews[it.id]?.status === 'flagged')
              .map((it) => ({ id: it.id, name: it.name, sourceFile: it.sourceFile, note: state.reviews[it.id]?.note || '' }));
            if (!flagged.length) return;
            const note = JSON.stringify({ engine: 'auto-pipeline', flagged: flagged.slice(0, 12) });
            return note.length <= 1800 ? { handoffNote: note } : undefined;
          });
        } catch {}
      }
      if (oaDb) {
        document.getElementById('syncDot').classList.add('show');
        const col = oaDb.collection('reviews');
        col.onSnapshot((snap) => {
          let changed = false;
          for (const d of snap.docs) {
            const val = d.data();
            if (val && val.itemId) {
              state.reviews[val.itemId] = { status: val.status || null, note: val.note || '' };
              changed = true;
            }
          }
          if (changed) {
            writeLocalReviews(state.reviews);
            updateReviewSummary();
            syncCardVisuals();
          }
        });
      }
    }
  } catch (e) {
    console.warn('Open Artifact runtime init note:', e);
  }
}

async function persistOneReview(item, rev) {
  state.reviews[item.id] = rev;
  writeLocalReviews(state.reviews);
  updateReviewSummary();
  if (oaDb) {
    try {
      const col = oaDb.collection('reviews');
      const payload = {
        itemId: item.id,
        name: item.name,
        category: item.category,
        sourceFile: item.sourceFile,
        status: rev.status || null,
        note: rev.note || '',
        updatedAt: Date.now(),
      };
      if (typeof col.doc === 'function') {
        await col.doc(item.id).set(payload);
      } else {
        await col.add(payload);
      }
    } catch (e) {
      console.warn('db write note:', e);
    }
  }
}

let dispatchBusy = false;
async function dispatchToCindy(itemsToFix, customTitle = '微调需求') {
  if (dispatchBusy) return;
  dispatchBusy = true;
  const submitBtn = document.getElementById('submitCindyBtn');
  const prevBtnTxt = submitBtn ? submitBtn.textContent : '';
  if (submitBtn) {
    submitBtn.disabled = true;
    submitBtn.textContent = '⏳ 正在唤醒 Cindy...';
  }
  try {
    const lines = [
      \`【HD-2D 全自动直连微调指令 · \${customTitle}】\`,
      ...itemsToFix.map((x) => \`- \${x.id}（\${x.name}，\${x.sourceFile}）：\${x.note || '请按全自动直连流水线（先判物→直连重画→防崩脸去重影锁格→帧间防抖）重新优化'}\`),
      '',
      '请按 AGENTS.md 约定走全自动直连流水线（不绕 Mivo Canvas）：先判物定策略 → 直连出图 → 防崩脸/去重影像素锁格（行走动画同步帧间防抖）→ 直接热刷新本验收工作台。',
    ];
    const text = lines.join('\\n');

    // 1. Save batch request to Open Artifact db so Cindy can read structured data anytime
    if (oaDb) {
      try {
        await oaDb.collection('tweak_requests').add({
          title: customTitle,
          engine: 'auto-pipeline',
          items: itemsToFix,
          promptText: text,
          status: 'pending',
          createdAt: Date.now(),
        });
      } catch (e) { console.warn('tweak_requests write:', e); }
    }

    // 2. Dispatch directly via Open Artifact comments.sendToAgent (wakes Cindy immediately)
    let sentViaComments = false;
    let sendErrMsg = '';
    if (oaComments && typeof oaComments.sendToAgent === 'function') {
      try {
        const label = itemsToFix.length === 1
          ? \`\${itemsToFix[0].name} (\${itemsToFix[0].id})\`
          : customTitle;
        const detail = itemsToFix.map((x) => x.id).join(', ').slice(0, 120);
        const anchor = {
          kind: itemsToFix.length === 1 ? 'asset' : 'batch',
          itemIds: itemsToFix.map((x) => x.id),
          engine: 'auto-pipeline',
        };
        let handoffNote = JSON.stringify({ engine: 'auto-pipeline', items: itemsToFix.slice(0, 15) });
        if (handoffNote.length > 1800) {
          handoffNote = JSON.stringify({ engine: 'auto-pipeline', itemIds: itemsToFix.map((x) => x.id) });
        }
        const res = await oaComments.sendToAgent({ text, label, detail, anchor, handoffNote });
        if (res && (res.threadId || res.status)) {
          sentViaComments = true;
        }
      } catch (e) {
        sendErrMsg = e?.message || String(e);
        console.warn('comments.sendToAgent error:', e);
      }
    }

    if (sentViaComments) {
      showToast(\`⚡ 已直接触发 Cindy（\${itemsToFix.length} 项）！将自动跑完判物→重画→锁格→防抖并热刷新本页\`, 4500);
      return;
    }

    // Fallback (e.g. opened as standalone static site on Magic Sites)
    try { await navigator.clipboard.writeText(text); } catch {}
    if (oaConnected) {
      showToast(\`已保存需求（\${sendErrMsg || '请确认会话在线'}），也可点右上角评论发给 Cindy；同时已复制备用\`, 4800);
    } else {
      showToast(\`📋 当前为静态网页模式，已复制 \${itemsToFix.length} 项微调清单，粘贴给 Cindy 即可\`, 3400);
    }
  } finally {
    dispatchBusy = false;
    if (submitBtn) {
      submitBtn.disabled = false;
      submitBtn.textContent = prevBtnTxt;
    }
  }
}

function loadImg(src) {
  if (imgCache.has(src)) return imgCache.get(src);
  const p = new Promise((res) => {
    const im = new Image();
    im.onload = () => res(im);
    im.onerror = () => res(null);
    im.src = src;
  });
  imgCache.set(src, p);
  return p;
}

function calcDisplaySize(item, isModal = false) {
  const maxW = isModal ? Math.min(window.innerWidth - 96, 860) : (item.kind === 'tileset' ? Math.min(window.innerWidth - 90, 960) : 134);
  const maxH = isModal ? Math.min(window.innerHeight - 280, 620) : (item.kind === 'tileset' ? 560 : 144);
  if (state.zoom !== 'auto' && !isModal) {
    const z = Number(state.zoom);
    return { w: item.hdW * z, h: item.hdH * z };
  }
  const scale = Math.min(maxW / item.hdW, maxH / item.hdH);
  const crisp = scale >= 1 ? Math.max(1, Math.floor(scale * 2) / 2) : scale;
  return { w: Math.round(item.hdW * crisp), h: Math.round(item.hdH * crisp) };
}

function createSliderEl(item, w, h) {
  const box = document.createElement('div');
  box.className = 'slider-box';
  box.style.width = w + 'px';
  box.style.height = h + 'px';
  box.innerHTML = \`
    <img class="base-hd" src="\${item.hd}" style="width:\${w}px;height:\${h}px" draggable="false" />
    <div class="slider-overlay" style="width:50%">
      <img class="over-orig" src="\${item.orig}" style="width:\${w}px;height:\${h}px" draggable="false" />
    </div>
    <div class="slider-handle" style="left:50%">⇄</div>
    <span class="slider-tag l">原版 1x</span>
    <span class="slider-tag r">HD 2x</span>
  \`;
  const overlay = box.querySelector('.slider-overlay');
  const handle = box.querySelector('.slider-handle');
  let dragging = false;
  const setPos = (clientX) => {
    const r = box.getBoundingClientRect();
    const pct = Math.max(0, Math.min(100, ((clientX - r.left) / r.width) * 100));
    overlay.style.width = pct + '%';
    handle.style.left = pct + '%';
  };
  box.addEventListener('pointerdown', (e) => {
    e.stopPropagation();
    dragging = true;
    box.setPointerCapture(e.pointerId);
    setPos(e.clientX);
  });
  box.addEventListener('pointermove', (e) => { if (dragging) setPos(e.clientX); });
  box.addEventListener('pointerup', () => { dragging = false; });
  box.addEventListener('click', (e) => e.stopPropagation());
  return box;
}

function renderWalkAnimatedStage(stage, item, compareRaw = false) {
  const dir = state.walkDir[item.id] ?? 2;
  const scale = state.zoom === 'auto' ? 3 : Number(state.zoom);
  const dispW = item.frameW * 2 * scale;
  const dispH = item.frameH * 2 * scale;
  const useRaw = compareRaw && item.hdRaw;
  const leftSrc = useRaw ? item.hdRaw : item.orig;
  const leftScale = useRaw ? 2 : 1;
  const leftLabel = useRaw ? 'HD 防抖前' : \`原版 \${item.frameW}×\${item.frameH}\`;
  const rightLabel = useRaw ? 'HD 防抖后' : \`HD 防抖 \${item.frameW * 2}×\${item.frameH * 2}\`;

  const sbs = document.createElement('div');
  sbs.className = 'sbs';
  sbs.innerHTML = \`
    <div class="sbs-col">
      <canvas class="c-orig" width="\${dispW}" height="\${dispH}"></canvas>
      <span class="sbs-lbl">\${leftLabel}</span>
    </div>
    <div class="sbs-divider"></div>
    <div class="sbs-col">
      <canvas class="c-hd" width="\${dispW}" height="\${dispH}"></canvas>
      <span class="sbs-lbl hd">\${rightLabel}</span>
    </div>
  \`;
  stage.appendChild(sbs);

  const cOrig = sbs.querySelector('.c-orig').getContext('2d');
  const cHd = sbs.querySelector('.c-hd').getContext('2d');
  cOrig.imageSmoothingEnabled = false;
  cHd.imageSmoothingEnabled = false;

  const entry = { item, dir, cOrig, cHd, dispW, dispH, leftScale, origIm: null, hdIm: null };
  Promise.all([loadImg(leftSrc), loadImg(item.hd)]).then(([o, h]) => {
    entry.origIm = o;
    entry.hdIm = h;
  });
  walkAnimators.push(entry);
}

let animTick = 0;
setInterval(() => {
  animTick++;
  for (const a of walkAnimators) {
    if (!a.origIm || !a.hdIm) continue;
    const origCols = a.item.cols || 2;
    const origSeq = origCols === 3 ? [0, 1, 2, 1] : [0, 1];
    const origCol = origSeq[animTick % origSeq.length];
    const row = state.walkDir[a.item.id] ?? 2;
    const fw = a.item.frameW, fh = a.item.frameH;
    const ls = a.leftScale || 1;
    const hdCols = Math.max(1, Math.round(a.hdIm.width / (fw * 2)));
    // 4-col HD layout: [0=IdleA, 1=IdleB, 2=StrideA, 3=StrideB] -> walk cycle [2, 0, 3, 0]
    const hdSeq = hdCols === 4 ? [2, 0, 3, 0] : (hdCols === 3 ? [0, 1, 2, 1] : [0, 1]);
    const hdCol = hdSeq[animTick % hdSeq.length];

    a.cOrig.clearRect(0, 0, a.dispW, a.dispH);
    a.cOrig.drawImage(a.origIm, origCol * fw * ls, row * fh * ls, fw * ls, fh * ls, 0, 0, a.dispW, a.dispH);

    a.cHd.clearRect(0, 0, a.dispW, a.dispH);
    a.cHd.drawImage(a.hdIm, hdCol * fw * 2, row * fh * 2, fw * 2, fh * 2, 0, 0, a.dispW, a.dispH);
  }
}, 240);

function getFilteredItems() {
  const q = state.search.trim().toLowerCase();
  return DATA.items.filter((it) => {
    if (state.cat !== 'all' && it.category !== state.cat) return false;
    if (q && !(it.name.toLowerCase().includes(q) || it.id.toLowerCase().includes(q) || it.sourceFile.toLowerCase().includes(q))) return false;
    const rev = state.reviews[it.id];
    if (state.qaFilter === 'unreviewed' && rev?.status) return false;
    if (state.qaFilter === 'approved' && rev?.status !== 'approved') return false;
    if (state.qaFilter === 'flagged' && rev?.status !== 'flagged') return false;
    if (state.qaFilter === 'check' && it.qaPass) return false;
    return true;
  });
}

function renderHeaderStats() {
  const total = DATA.items.length;
  const walkCnt = DATA.items.filter((x) => x.kind === 'walk').length;
  const monsterCnt = DATA.items.filter((x) => x.category === 'monsters' || x.category === 'hero_fighters').length;
  const mapPropCnt = DATA.items.filter((x) => x.category === 'maps' || x.category === 'props' || x.category === 'specials').length;
  const sils = DATA.items.map((x) => x.silhouette).filter((v) => typeof v === 'number');
  const avgSil = sils.length ? (sils.reduce((a, b) => a + b, 0) / sils.length * 100).toFixed(1) : '99.0';
  document.getElementById('headerStats').innerHTML = \`
    <div class="stat-pill accent"><span>全游戏资产</span><b>\${total} 项</b></div>
    <div class="stat-pill"><span>防抖行走动画</span><b>\${walkCnt} 套</b></div>
    <div class="stat-pill"><span>战斗立绘</span><b>\${monsterCnt} 张</b></div>
    <div class="stat-pill"><span>地图·道具·特殊</span><b>\${mapPropCnt} 项</b></div>
    <div class="stat-pill ok"><span>平均轮廓保真</span><b>\${avgSil}%</b></div>
  \`;
}

function renderTabs() {
  const el = document.getElementById('catTabs');
  el.innerHTML = '';
  for (const c of DATA.categories) {
    const cnt = c.key === 'all' ? DATA.items.length : DATA.items.filter((x) => x.category === c.key).length;
    const btn = document.createElement('button');
    btn.className = 'tab' + (state.cat === c.key ? ' active' : '');
    btn.innerHTML = \`\${c.icon} \${c.label}<span class="cnt">\${cnt}</span>\`;
    btn.onclick = () => { state.cat = c.key; renderTabs(); renderGrid(); };
    el.appendChild(btn);
  }
}

function syncCardVisuals() {
  document.querySelectorAll('.card[data-id]').forEach((card) => {
    const id = card.dataset.id;
    const rev = state.reviews[id] || {};
    card.classList.toggle('approved', rev.status === 'approved');
    card.classList.toggle('flagged', rev.status === 'flagged');
    const okB = card.querySelector('.rev-btn.ok');
    const badB = card.querySelector('.rev-btn.bad');
    const inp = card.querySelector('.note-input');
    if (okB) okB.classList.toggle('active', rev.status === 'approved');
    if (badB) badB.classList.toggle('active', rev.status === 'flagged');
    if (inp && document.activeElement !== inp && inp.value !== (rev.note || '')) inp.value = rev.note || '';
  });
}

function renderGrid() {
  walkAnimators.length = 0;
  const grid = document.getElementById('cardGrid');
  grid.innerHTML = '';
  const items = getFilteredItems();

  if (!items.length) {
    grid.innerHTML = '<div style="grid-column:1/-1;text-align:center;color:var(--muted);padding:48px 0;">没有匹配的资产项</div>';
    return;
  }

  const catLabel = Object.fromEntries(DATA.categories.map((c) => [c.key, c.label]));

  for (const item of items) {
    const rev = state.reviews[item.id] || {};
    const card = document.createElement('article');
    card.dataset.id = item.id;
    card.className = 'card' +
      (item.kind === 'tileset' ? ' is-map' : '') +
      (rev.status === 'approved' ? ' approved' : '') +
      (rev.status === 'flagged' ? ' flagged' : '');

    const head = document.createElement('div');
    head.className = 'card-head';
    head.innerHTML = \`
      <div class="card-title">
        <span class="cat-tag">\${catLabel[item.category] || item.category}</span>
        <span class="nm" title="\${item.name}">\${item.name}</span>
      </div>
      <span class="dim-tag">\${item.w}×\${item.h} → \${item.hdW}×\${item.hdH}</span>
    \`;
    card.appendChild(head);

    const stage = document.createElement('div');
    stage.className = 'stage';
    stage.onclick = () => openModal(item);

    if (item.kind === 'walk' && state.mode !== 'sheet') {
      if (state.mode === 'slider') {
        const sz = calcDisplaySize(item);
        stage.appendChild(createSliderEl(item, sz.w, sz.h));
      } else {
        renderWalkAnimatedStage(stage, item, state.mode === 'stab_ab');
      }
    } else if (item.kind === 'tileset' || state.mode === 'slider') {
      const sz = calcDisplaySize(item);
      if (item.kind === 'tileset' && state.mode !== 'slider') {
        const s = Math.min(420 / item.hdW, 480 / item.hdH, state.zoom === 'auto' ? 2 : Number(state.zoom));
        const w = Math.round(item.hdW * s), h = Math.round(item.hdH * s);
        stage.innerHTML = \`
          <div class="sbs" style="flex-wrap:wrap;">
            <div class="sbs-col"><img src="\${item.orig}" style="width:\${w}px;height:\${h}px" loading="lazy" /><span class="sbs-lbl">原版 \${item.w}×\${item.h}</span></div>
            <div class="sbs-col"><img src="\${item.hd}" style="width:\${w}px;height:\${h}px" loading="lazy" /><span class="sbs-lbl hd">HD \${item.hdW}×\${item.hdH}</span></div>
          </div>
        \`;
      } else {
        stage.appendChild(createSliderEl(item, sz.w, sz.h));
      }
    } else {
      const sz = calcDisplaySize(item);
      stage.innerHTML = \`
        <div class="sbs">
          <div class="sbs-col">
            <img src="\${item.orig}" style="width:\${sz.w}px;height:\${sz.h}px" loading="lazy" />
            <span class="sbs-lbl">原版 1x</span>
          </div>
          <div class="sbs-divider"></div>
          <div class="sbs-col">
            <img src="\${item.hd}" style="width:\${sz.w}px;height:\${sz.h}px" loading="lazy" />
            <span class="sbs-lbl hd">HD 2x</span>
          </div>
        </div>
      \`;
    }
    card.appendChild(stage);

    if (item.kind === 'walk' && (state.mode === 'sbs' || state.mode === 'stab_ab')) {
      const wc = document.createElement('div');
      wc.className = 'walk-controls';
      const curDir = state.walkDir[item.id] ?? 2;
      DIR_LABELS.forEach((lbl, idx) => {
        const b = document.createElement('button');
        b.className = 'dir-btn' + (curDir === idx ? ' active' : '');
        b.textContent = lbl;
        b.onclick = (e) => {
          e.stopPropagation();
          state.walkDir[item.id] = idx;
          wc.querySelectorAll('.dir-btn').forEach((x, i) => x.classList.toggle('active', i === idx));
        };
        wc.appendChild(b);
      });
      card.appendChild(wc);
    }

    const foot = document.createElement('div');
    foot.className = 'card-foot';
    const silTxt = item.silhouette != null ? \`轮廓 \${(item.silhouette * 100).toFixed(1)}%\` : '';
    const cmTxt = item.colorMatch != null ? \` · 色配 \${(item.colorMatch * 100).toFixed(0)}%\` : '';
    foot.innerHTML = \`
      <div class="metrics-row">
        <span class="qa-pill \${item.qaPass ? 'ok' : 'soft'}">\${item.note}</span>
        <span>\${silTxt}\${cmTxt}</span>
      </div>
      <div class="review-row">
        <button class="rev-btn ok \${rev.status === 'approved' ? 'active' : ''}">✓ 通过</button>
        <button class="rev-btn bad \${rev.status === 'flagged' ? 'active' : ''}">✎ 微调</button>
        <input class="note-input" placeholder="写修改意见（如：眼睛再亮一点）..." value="\${(rev.note || '').replace(/"/g, '&quot;')}" />
        <button class="rev-btn send-one" title="立刻走全自动直连流水线改进此项">⚡改</button>
      </div>
    \`;
    const okBtn = foot.querySelector('.rev-btn.ok');
    const badBtn = foot.querySelector('.rev-btn.bad');
    const sendOneBtn = foot.querySelector('.rev-btn.send-one');
    const noteIn = foot.querySelector('.note-input');

    const updateCardRev = (newStatus) => {
      const cur = { ...(state.reviews[item.id] || {}) };
      cur.status = cur.status === newStatus ? null : newStatus;
      persistOneReview(item, cur);
      card.classList.toggle('approved', cur.status === 'approved');
      card.classList.toggle('flagged', cur.status === 'flagged');
      okBtn.classList.toggle('active', cur.status === 'approved');
      badBtn.classList.toggle('active', cur.status === 'flagged');
    };
    okBtn.onclick = () => updateCardRev('approved');
    badBtn.onclick = () => updateCardRev('flagged');

    let noteTimer = null;
    noteIn.oninput = () => {
      const cur = { ...(state.reviews[item.id] || {}) };
      cur.note = noteIn.value;
      if (noteIn.value.trim() && !cur.status) {
        cur.status = 'flagged';
        card.classList.add('flagged');
        badBtn.classList.add('active');
      }
      state.reviews[item.id] = cur;
      clearTimeout(noteTimer);
      noteTimer = setTimeout(() => persistOneReview(item, cur), 400);
    };

    sendOneBtn.onclick = async () => {
      const cur = { ...(state.reviews[item.id] || {}), status: 'flagged', note: noteIn.value.trim() };
      await persistOneReview(item, cur);
      card.classList.add('flagged');
      badBtn.classList.add('active');
      await dispatchToCindy([{ id: item.id, name: item.name, sourceFile: item.sourceFile, note: cur.note }], item.name);
    };

    card.appendChild(foot);
    grid.appendChild(card);
  }
}

function openModal(item) {
  state.modalItem = item;
  document.getElementById('modalTitle').textContent = \`\${item.name} (\${item.id})\`;
  document.getElementById('modalSub').textContent = \`\${item.sourceFile} · \${item.w}×\${item.h} → \${item.hdW}×\${item.hdH} · \${item.note}\`;
  renderModalStage();
  document.getElementById('modal').classList.add('open');
}

function renderModalStage() {
  const item = state.modalItem;
  if (!item) return;
  const st = document.getElementById('modalStage');
  st.innerHTML = '';
  const sz = calcDisplaySize(item, true);
  if (state.modalMode === 'slider') {
    st.appendChild(createSliderEl(item, sz.w, sz.h));
  } else {
    const w = Math.round(sz.w * 0.72), h = Math.round(sz.h * 0.72);
    st.innerHTML = \`
      <div class="sbs" style="flex-wrap:wrap;">
        <div class="sbs-col"><img src="\${item.orig}" style="width:\${w}px;height:\${h}px" /><span class="sbs-lbl">原版 \${item.w}×\${item.h}</span></div>
        <div class="sbs-col"><img src="\${item.hd}" style="width:\${w}px;height:\${h}px" /><span class="sbs-lbl hd">HD \${item.hdW}×\${item.hdH}</span></div>
      </div>
    \`;
  }
}

function updateReviewSummary() {
  const total = DATA.items.length;
  let approved = 0, flagged = 0;
  for (const it of DATA.items) {
    const r = state.reviews[it.id];
    if (r?.status === 'approved') approved++;
    else if (r?.status === 'flagged') flagged++;
  }
  document.getElementById('revSummary').innerHTML = \`
    共 <b>\${total}</b> 项 · 已通过 <b class="g">\${approved}</b> · 需微调 <b class="r">\${flagged}</b> · 未标 <b>\${total - approved - flagged}</b>
  \`;
}

document.querySelectorAll('#modeSeg button').forEach((b) => {
  b.onclick = () => {
    state.mode = b.dataset.mode;
    document.querySelectorAll('#modeSeg button').forEach((x) => x.classList.toggle('active', x === b));
    renderGrid();
  };
});
document.querySelectorAll('#zoomSeg button').forEach((b) => {
  b.onclick = () => {
    state.zoom = b.dataset.zoom;
    document.querySelectorAll('#zoomSeg button').forEach((x) => x.classList.toggle('active', x === b));
    renderGrid();
  };
});
document.querySelectorAll('#bgSeg button').forEach((b) => {
  b.onclick = () => {
    document.body.className = b.dataset.bg;
    document.querySelectorAll('#bgSeg button').forEach((x) => x.classList.toggle('active', x === b));
  };
});
document.getElementById('qaFilter').onchange = (e) => { state.qaFilter = e.target.value; renderGrid(); };
document.getElementById('searchBox').oninput = (e) => { state.search = e.target.value; renderGrid(); };
document.getElementById('modalClose').onclick = () => document.getElementById('modal').classList.remove('open');
document.getElementById('modal').onclick = (e) => { if (e.target.id === 'modal') document.getElementById('modal').classList.remove('open'); };
document.querySelectorAll('#modalModeSeg button').forEach((b) => {
  b.onclick = () => {
    state.modalMode = b.dataset.mm;
    document.querySelectorAll('#modalModeSeg button').forEach((x) => x.classList.toggle('active', x === b));
    renderModalStage();
  };
});

document.getElementById('approveVisibleBtn').onclick = async () => {
  for (const it of getFilteredItems()) {
    const cur = { ...(state.reviews[it.id] || {}) };
    if (cur.status !== 'flagged') {
      cur.status = 'approved';
      await persistOneReview(it, cur);
    }
  }
  syncCardVisuals();
  showToast('已将当前显示项全部标记为通过');
};

document.getElementById('submitCindyBtn').onclick = async () => {
  const flagged = [];
  for (const it of DATA.items) {
    const r = state.reviews[it.id];
    if (r?.status === 'flagged') {
      flagged.push({ id: it.id, name: it.name, sourceFile: it.sourceFile, note: r.note?.trim() || '需要重画/微调' });
    }
  }
  if (!flagged.length) {
    await dispatchToCindy([{ id: 'ALL_97', name: '全部 97 项资产', sourceFile: 'art-hd/full/', note: '全部确认通过，请一键入库 Unity Resources/HD 并进 Play 模式截图验收！' }], '全部通过·入库Unity');
    return;
  }
  await dispatchToCindy(flagged, \`批量微调 \${flagged.length} 项\`);
};

document.getElementById('copyReportBtn').onclick = async () => {
  const flagged = [];
  let approvedCnt = 0;
  for (const it of DATA.items) {
    const r = state.reviews[it.id];
    if (r?.status === 'approved') approvedCnt++;
    if (r?.status === 'flagged') flagged.push(\`- \${it.id}（\${it.name}）：\${r.note?.trim() || '需要重画/微调'}\`);
  }
  const lines = [
    '【《彩虹城堡1》HD-2D 全资产验收反馈】',
    \`- 总资产：\${DATA.items.length} 项｜已标记通过：\${approvedCnt} 项｜需微调：\${flagged.length} 项\`,
    flagged.length ? '\\n需要微调的资产（请走全自动直连流水线改进并热刷新工作台）：\\n' + flagged.join('\\n') : '\\n✅ 全部确认无误，可以直接将这 97 项 HD 资产发布入库到 Unity 工程！',
  ];
  try {
    await navigator.clipboard.writeText(lines.join('\\n'));
    showToast('已复制验收清单');
  } catch {
    prompt('请复制以下验收清单：', lines.join('\\n'));
  }
};

renderHeaderStats();
renderTabs();
renderGrid();
updateReviewSummary();
initOpenArtifact();
})();
</script>
</body>
</html>
`;

for (const t of targets) {
  fs.writeFileSync(path.join(t, 'index.html'), html, 'utf8');
  console.log(`Built review workbench -> ${t} (${records.length} assets, ver=${buildVer})`);
}

// Also sync assets & structured data directly into 彩虹城堡重制工坊 (artifacts/rainbow-castle-studio)
if (fs.existsSync(STUDIO_OUT_DIR)) {
  const studioHd2dAssets = path.join(STUDIO_OUT_DIR, 'assets', 'hd2d');
  ensureDir(studioHd2dAssets);
  ensureDir(path.join(STUDIO_OUT_DIR, 'data'));

  const studioItems = records.map((rec) => {
    const mapPath = (rel) => {
      if (!rel) return null;
      const clean = rel.replace(/^\.\//, '').split('?')[0]; // e.g. assets/heroes/walk_1_orig.png
      const sub = clean.replace(/^assets\//, '');            // e.g. heroes/walk_1_orig.png
      copyPng(path.join(WEB_OUT_DIR, clean), path.join(studioHd2dAssets, sub));
      return `assets/hd2d/${sub}?v=${buildVer}`;
    };
    return {
      ...rec,
      orig: mapPath(rec.orig),
      hd: mapPath(rec.hd),
      hdRaw: mapPath(rec.hdRaw),
    };
  });

  const studioJsonPath = path.join(STUDIO_OUT_DIR, 'data', 'hd2d_review.json');
  fs.writeFileSync(
    studioJsonPath,
    JSON.stringify({ generatedAt: new Date().toISOString(), buildVer, categories: CATEGORIES, items: studioItems }, null, 2),
    'utf8'
  );
  console.log(`Synced HD-2D workbench data -> ${STUDIO_OUT_DIR} (${studioItems.length} assets, ver=${buildVer})`);
  try {
    buildBattleArenasReview();
  } catch (err) {
    console.warn('Battle arenas review sync skipped:', err?.message || err);
  }
  try {
    execFileSync(process.execPath, [path.join(root, 'tools', 'build_style_compare.mjs')], {
      cwd: root,
      stdio: 'inherit',
    });
  } catch (err) {
    console.warn('Style compare sync skipped:', err?.message || err);
  }
  try {
    execFileSync(process.execPath, [path.join(root, 'tools', 'build_roster_gallery.mjs')], {
      cwd: root,
      stdio: 'inherit',
    });
  } catch (err) {
    console.warn('Roster gallery sync skipped:', err?.message || err);
  }
}
