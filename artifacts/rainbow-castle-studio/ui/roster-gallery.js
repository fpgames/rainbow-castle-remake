/* 彩虹城堡重制工坊 · 全角色 / NPC / Boss / 野外怪物 分 Tab 图鉴与序列帧动画演播台 */
(() => {
  'use strict';

  const DIR_LABELS = [
    { row: 2, label: '↓ 正面' },
    { row: 3, label: '← 朝左' },
    { row: 1, label: '→ 朝右' },
    { row: 0, label: '↑ 背面' },
  ];

  const WALK_MODES = [
    { key: 'walk', label: '🚶 行走循环' },
    { key: 'idle', label: '💨 待机呼吸' },
    { key: 'patrol', label: '🔄 四向自动巡游' },
    { key: 'quad', label: '🧭 四向同屏齐步' },
    { key: 'battle_left', label: '⚔️ 战场朝左待机' },
  ];

  const BATTLE_MODES = [
    { key: 'idle', label: '💨 战斗呼吸' },
    { key: 'attack', label: '⚔️ 突进重击' },
    { key: 'cast', label: '✨ 蓄力施法' },
    { key: 'hit', label: '💥 受击闪白' },
    { key: 'static', label: '🧱 静止原像素' },
  ];

  const BG_MODES = [
    { key: 'bg-dark', label: '深蓝舞台' },
    { key: 'bg-checker', label: '透明棋盘' },
    { key: 'bg-eclipse', label: '暗夜战场' },
    { key: 'bg-parchment', label: '暖羊皮纸' },
  ];

  const HD_WALK_SEQ = [2, 0, 3, 0];
  const HD_IDLE_SEQ = [0, 1];
  const PATROL_ROWS = [2, 1, 0, 3];
  const HD_COL_NAMES = ['待机A (0)', '呼吸B (1)', '左步C (2)', '右步D (3)'];

  const imgCache = new Map();

  function loadImg(src) {
    if (!src) return Promise.resolve(null);
    if (imgCache.has(src)) return imgCache.get(src);
    const p = new Promise((resolve) => {
      const im = new Image();
      im.onload = () => resolve(im);
      im.onerror = () => resolve(null);
      im.src = src;
    });
    imgCache.set(src, p);
    return p;
  }

  function esc(s) {
    return String(s == null ? '' : s)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  const state = {
    data: null,
    container: null,
    hooks: null,
    mounted: false,
    subTab: 'heroes', // heroes | npcs | bosses | monsters | all | posters
    search: '',
    gridMode: 'both', // both | cel | pixel
    gridPlaying: true,
    gridWalkDir: 2, // default Front (Row 2)
    selectedUid: 'hero_1',

    // Stage inspector state
    artView: 'cel', // cel | portrait | diamond | normal
    playing: true,
    fps: 6,
    scale: 4,
    battleScale: 2.5,
    bgClass: 'bg-dark',
    compareRetro: true,
    showHeroRuler: true,
    walkMode: 'walk',
    walkDir: 2,
    battleMode: 'idle',
    showFull16: false,
    manualStep: 0,
    manualFrameCol: null, // when user clicks a specific frame cell
    manualBattlePhase: null, // 0..1 when paused & clicking keyframe

    // Animation loop tracking
    rafId: null,
    lastTs: 0,
    elapsed: 0,
    stepIndex: 0,
    cardCanvases: [],
    stageCanvas: null,
    stageHudLeft: null,
    stageHudRight: null,
    stripCells: [],
    heroRefImg: null,
    keyHandler: null,
  };

  function getFilteredItems() {
    if (!state.data) return [];
    const q = state.search.trim().toLowerCase();
    return state.data.items.filter((it) => {
      if (state.subTab !== 'all' && it.category !== state.subTab) return false;
      if (!q) return true;
      const hay = `${it.code} ${it.name} ${it.subName || ''} ${it.role || ''} ${it.badge || ''} ${it.note || ''}`.toLowerCase();
      return hay.includes(q);
    });
  }

  function getSelectedItem() {
    if (!state.data) return null;
    const found = state.data.items.find((x) => x.uid === state.selectedUid);
    if (found) return found;
    const list = getFilteredItems();
    return list[0] || state.data.items[0] || null;
  }

  function ensureSelectionInTab() {
    if (state.subTab === 'posters') return;
    const list = getFilteredItems();
    if (!list.length) return;
    if (!list.some((x) => x.uid === state.selectedUid)) {
      state.selectedUid = list[0].uid;
      state.manualFrameCol = null;
      state.manualBattlePhase = null;
    }
  }

  function openLightbox(src, title) {
    if (!src || !state.hooks || !state.hooks.openModal) return;
    state.hooks.openModal(
      title || '高清原图预览',
      `<div style="text-align:center;background:#131726;padding:12px;border-radius:10px;">
        <img src="${esc(src)}" alt="${esc(title)}" style="max-width:100%;max-height:74vh;object-fit:contain;border-radius:8px;" />
      </div>`
    );
  }

  // ===== Walk Animation Computation =====
  function resolveWalkFrame(item, stepIdx) {
    const hdCols = item.anim.hdCols || 4;
    const rtCols = item.anim.retroCols || 2;
    let row = state.walkDir;
    let hdSeq = HD_WALK_SEQ;
    if (state.walkMode === 'idle') {
      hdSeq = hdCols >= 2 ? HD_IDLE_SEQ : [0];
    } else if (state.walkMode === 'patrol') {
      row = PATROL_ROWS[Math.floor(stepIdx / 4) % PATROL_ROWS.length];
      hdSeq = hdCols === 4 ? HD_WALK_SEQ : [0, 1];
    } else if (state.walkMode === 'battle_left') {
      row = 3; // Facing left toward enemy
      hdSeq = hdCols >= 2 ? HD_IDLE_SEQ : [0];
    } else {
      hdSeq = hdCols === 4 ? HD_WALK_SEQ : (hdCols === 3 ? [0, 1, 2, 1] : [0, 1]);
    }

    const hdCol = state.manualFrameCol != null
      ? Math.min(state.manualFrameCol, hdCols - 1)
      : hdSeq[stepIdx % hdSeq.length];

    const rtSeq = rtCols === 3 ? [0, 1, 2, 1] : (rtCols === 2 ? [0, 1] : [0]);
    const rtCol = state.manualFrameCol != null
      ? Math.min(state.manualFrameCol, rtCols - 1)
      : (state.walkMode === 'idle' || state.walkMode === 'battle_left' ? (rtCols === 3 ? 1 : 0) : rtSeq[stepIdx % rtSeq.length]);

    return { row, hdCol, rtCol };
  }

  // ===== Procedural Battle Animation Transform (matches Unity HD2DBattleStage) =====
  function computeBattleAnim(mode, phase) {
    // phase in [0, 1)
    const p = ((phase % 1) + 1) % 1;
    let dx = 0;
    let dy = 0;
    let sx = 1;
    let sy = 1;
    let flashWhite = 0;
    let castGlow = 0;
    let slashAlpha = 0;

    if (mode === 'idle') {
      const s = Math.sin(p * Math.PI * 2);
      sy = 1 + s * 0.032;
      sx = 1 - s * 0.022;
      dy = -Math.max(0, s) * 2.5;
    } else if (mode === 'attack') {
      if (p < 0.25) {
        const t = p / 0.25;
        dx = -14 * t;
        sy = 1 - 0.08 * t;
        sx = 1 + 0.07 * t;
      } else if (p < 0.48) {
        const t = (p - 0.25) / 0.23;
        dx = -14 + 54 * (1 - (1 - t) * (1 - t));
        sy = 0.92 + 0.14 * t;
        sx = 1.07 - 0.08 * t;
        slashAlpha = Math.sin(t * Math.PI);
      } else if (p < 0.62) {
        dx = 40;
        slashAlpha = 0.65 * (1 - (p - 0.48) / 0.14);
      } else {
        const t = (p - 0.62) / 0.38;
        dx = 40 * (1 - t);
      }
    } else if (mode === 'cast') {
      const s = Math.sin(p * Math.PI * 2);
      dy = -8 - Math.sin(p * Math.PI * 4) * 3;
      dx = Math.sin(p * Math.PI * 16) * 1.8;
      castGlow = 0.45 + 0.55 * (0.5 + 0.5 * s);
      sy = 1 + 0.03 * s;
    } else if (mode === 'hit') {
      if (p < 0.16) {
        flashWhite = 1;
        dx = -14;
        sx = 0.9;
        sy = 1.08;
      } else if (p < 0.45) {
        const t = (p - 0.16) / 0.29;
        flashWhite = t < 0.35 ? 0.55 : 0;
        dx = -14 * (1 - t) + Math.sin(t * Math.PI * 6) * 5 * (1 - t);
      }
    }
    return { dx, dy, sx, sy, flashWhite, castGlow, slashAlpha };
  }

  // ===== Render Stage Canvas =====
  async function drawStage(item, stepIdx, continuousTime) {
    const canvas = state.stageCanvas;
    if (!canvas || !item) return;
    const ctx = canvas.getContext('2d');
    ctx.imageSmoothingEnabled = false;

    const hdIm = await loadImg(item.hdSprite);
    const rtIm = state.compareRetro ? await loadImg(item.retroSprite) : null;
    if (!hdIm) return;

    if (item.anim.kind === 'walk_sheet') {
      const fw = item.anim.frameW || 32;
      const fh = item.anim.frameH || 48;
      const rfw = item.anim.retroFrameW || 16;
      const rfh = item.anim.retroFrameH || 24;
      const sc = state.scale;
      const dispW = fw * sc;
      const dispH = fh * sc;

      if (state.walkMode === 'quad') {
        const pad = 18;
        const cw = dispW * 4 + pad * 5;
        const ch = dispH + 54;
        if (canvas.width !== cw || canvas.height !== ch) {
          canvas.width = cw;
          canvas.height = ch;
        }
        ctx.imageSmoothingEnabled = false;
        ctx.clearRect(0, 0, cw, ch);

        const hdCols = item.anim.hdCols || 4;
        const hdSeq = hdCols === 4 ? HD_WALK_SEQ : [0, 1];
        const col = state.manualFrameCol != null ? Math.min(state.manualFrameCol, hdCols - 1) : hdSeq[stepIdx % hdSeq.length];

        DIR_LABELS.forEach((dObj, i) => {
          const x = pad + i * (dispW + pad);
          const y = 26;
          // Ground shadow ellipse
          ctx.fillStyle = 'rgba(0,0,0,0.28)';
          ctx.beginPath();
          ctx.ellipse(x + dispW / 2, y + dispH - 6, dispW * 0.28, 6, 0, 0, Math.PI * 2);
          ctx.fill();
          ctx.drawImage(hdIm, col * fw, dObj.row * fh, fw, fh, x, y, dispW, dispH);
          ctx.fillStyle = state.bgClass === 'bg-parchment' ? '#3d3020' : '#e8dcc0';
          ctx.font = 'bold 12px system-ui, sans-serif';
          ctx.textAlign = 'center';
          ctx.fillText(dObj.label, x + dispW / 2, y + dispH + 18);
        });
        updateHud(`四向同屏齐步 · 第 ${col + 1}/${hdCols} 列 (${HD_COL_NAMES[col] || col})`, `${fw}×${fh} px · ${sc}× 放大`);
        highlightStrip(col, state.walkDir);
        return;
      }

      const { row, hdCol, rtCol } = resolveWalkFrame(item, stepIdx);
      const showBoth = Boolean(state.compareRetro && rtIm);
      const cw = showBoth ? dispW * 2 + 88 : Math.max(dispW + 80, 260);
      const ch = Math.max(dispH + 64, 240);
      if (canvas.width !== cw || canvas.height !== ch) {
        canvas.width = cw;
        canvas.height = ch;
      }
      ctx.imageSmoothingEnabled = false;
      ctx.clearRect(0, 0, cw, ch);

      const baseY = Math.round((ch - dispH) / 2);
      const labelColor = state.bgClass === 'bg-parchment' ? '#3d3020' : '#e8dcc0';

      if (showBoth) {
        const leftX = Math.round(cw / 2 - dispW - 22);
        const rightX = Math.round(cw / 2 + 22);
        // Shadows
        ctx.fillStyle = 'rgba(0,0,0,0.28)';
        ctx.beginPath();
        ctx.ellipse(leftX + dispW / 2, baseY + dispH - 5, dispW * 0.26, 6, 0, 0, Math.PI * 2);
        ctx.ellipse(rightX + dispW / 2, baseY + dispH - 5, dispW * 0.26, 6, 0, 0, Math.PI * 2);
        ctx.fill();

        ctx.drawImage(rtIm, rtCol * rfw, row * rfh, rfw, rfh, leftX, baseY, dispW, dispH);
        ctx.drawImage(hdIm, hdCol * fw, row * fh, fw, fh, rightX, baseY, dispW, dispH);

        ctx.fillStyle = labelColor;
        ctx.font = 'bold 12px system-ui, sans-serif';
        ctx.textAlign = 'center';
        ctx.fillText(`2006 原版 (${rfw}×${rfh})`, leftX + dispW / 2, baseY + dispH + 20);
        ctx.fillText(`HD-2D 新版 (${fw}×${fh})`, rightX + dispW / 2, baseY + dispH + 20);
      } else {
        const cx = Math.round((cw - dispW) / 2);
        ctx.fillStyle = 'rgba(0,0,0,0.28)';
        ctx.beginPath();
        ctx.ellipse(cx + dispW / 2, baseY + dispH - 5, dispW * 0.26, 6, 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.drawImage(hdIm, hdCol * fw, row * fh, fw, fh, cx, baseY, dispW, dispH);
      }

      const dirObj = DIR_LABELS.find((d) => d.row === row) || DIR_LABELS[0];
      updateHud(
        `${dirObj.label} · ${HD_COL_NAMES[hdCol] || `帧 ${hdCol}`}`,
        `${item.anim.hdCols}×${item.anim.hdRows} 序列帧 · ${state.playing ? `${state.fps} FPS` : '已暂停'}`
      );
      highlightStrip(hdCol, row);
    } else {
      // Battle sprite (Boss / Wild Monster) with procedural battle animation preview
      const sc = state.battleScale;
      const dispW = Math.round(hdIm.naturalWidth * sc);
      const dispH = Math.round(hdIm.naturalHeight * sc);
      const heroIm = state.showHeroRuler ? state.heroRefImg : null;
      const showBoth = Boolean(state.compareRetro && rtIm);

      const cw = Math.max(460, dispW + (showBoth ? dispW + 76 : 0) + (heroIm ? 32 * sc + 70 : 0) + 80);
      const ch = Math.max(255, dispH + 88);
      if (canvas.width !== cw || canvas.height !== ch) {
        canvas.width = cw;
        canvas.height = ch;
      }
      ctx.imageSmoothingEnabled = false;
      ctx.clearRect(0, 0, cw, ch);

      const speedMul = state.fps / 6;
      const phase = state.manualBattlePhase != null
        ? state.manualBattlePhase
        : ((continuousTime * 0.65 * speedMul) % 1);
      const anim = computeBattleAnim(state.battleMode, phase);
      const labelColor = state.bgClass === 'bg-parchment' ? '#3d3020' : '#e8dcc0';
      const floorY = ch - 34;

      // Subtle battlefield stage ellipse
      ctx.fillStyle = 'rgba(255,255,255,0.05)';
      ctx.beginPath();
      ctx.ellipse(cw / 2, floorY + 2, cw * 0.42, 16, 0, 0, Math.PI * 2);
      ctx.fill();

      let hdCenterX = cw / 2;
      if (showBoth && heroIm) {
        hdCenterX = cw * 0.52;
      } else if (showBoth) {
        hdCenterX = cw * 0.64;
      } else if (heroIm) {
        hdCenterX = cw * 0.38;
      }

      // Draw 2006 Retro on far left if compare enabled
      if (showBoth) {
        const rtDispW = Math.round(rtIm.naturalWidth * sc * 2);
        const rtDispH = Math.round(rtIm.naturalHeight * sc * 2);
        const rx = Math.round((heroIm ? cw * 0.19 : cw * 0.28) - rtDispW / 2);
        const ry = floorY - rtDispH;
        ctx.fillStyle = 'rgba(0,0,0,0.3)';
        ctx.beginPath();
        ctx.ellipse(rx + rtDispW / 2, floorY, rtDispW * 0.34, 7, 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.drawImage(rtIm, rx, ry, rtDispW, rtDispH);
        ctx.fillStyle = labelColor;
        ctx.font = 'bold 12px system-ui, sans-serif';
        ctx.textAlign = 'center';
        ctx.fillText(`2006 原版 (${rtIm.naturalWidth}×${rtIm.naturalHeight})`, rx + rtDispW / 2, floorY + 20);
      }

      // Cast aura ring behind HD enemy
      if (anim.castGlow > 0.05) {
        const g = ctx.createRadialGradient(
          hdCenterX + anim.dx, floorY - dispH * 0.48 + anim.dy, 8,
          hdCenterX + anim.dx, floorY - dispH * 0.48 + anim.dy, Math.max(dispW, dispH) * 0.68
        );
        g.addColorStop(0, `rgba(198, 120, 255, ${0.42 * anim.castGlow})`);
        g.addColorStop(0.6, `rgba(245, 197, 66, ${0.22 * anim.castGlow})`);
        g.addColorStop(1, 'rgba(0,0,0,0)');
        ctx.fillStyle = g;
        ctx.fillRect(0, 0, cw, ch);
      }

      // HD Enemy ground shadow
      ctx.fillStyle = 'rgba(0,0,0,0.36)';
      ctx.beginPath();
      ctx.ellipse(hdCenterX + anim.dx, floorY, dispW * 0.36 * anim.sx, 8, 0, 0, Math.PI * 2);
      ctx.fill();

      // Draw HD Enemy with anchor at bottom-center
      ctx.save();
      ctx.translate(Math.round(hdCenterX + anim.dx), Math.round(floorY + anim.dy));
      ctx.scale(anim.sx, anim.sy);
      ctx.drawImage(hdIm, Math.round(-dispW / 2), -dispH, dispW, dispH);
      if (anim.flashWhite > 0.05) {
        ctx.globalCompositeOperation = 'source-atop';
        ctx.fillStyle = `rgba(255, 255, 255, ${Math.min(0.88, anim.flashWhite)})`;
        ctx.fillRect(Math.round(-dispW / 2), -dispH, dispW, dispH);
      }
      ctx.restore();

      // Crisp anime slash arc during Attack mode
      if (anim.slashAlpha > 0.05) {
        ctx.save();
        ctx.strokeStyle = `rgba(255, 238, 156, ${anim.slashAlpha})`;
        ctx.lineWidth = 4;
        ctx.beginPath();
        ctx.arc(hdCenterX + dispW * 0.35 + anim.dx, floorY - dispH * 0.46, Math.min(54, dispH * 0.4), -0.9, 0.85);
        ctx.stroke();
        ctx.restore();
      }

      ctx.fillStyle = labelColor;
      ctx.font = 'bold 12px system-ui, sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(`HD-2D 锁格 (${hdIm.naturalWidth}×${hdIm.naturalHeight})`, hdCenterX, floorY + 20);

      // Optional Hero #1 Akai scale ruler on right (facing left, Row 3, breathing!)
      if (heroIm) {
        const hW = 32 * sc;
        const hH = 48 * sc;
        const hx = Math.round(cw * 0.83 - hW / 2);
        const hy = floorY - hH;
        const hCol = (Math.floor(continuousTime * 2.4) % 2);
        ctx.fillStyle = 'rgba(0,0,0,0.32)';
        ctx.beginPath();
        ctx.ellipse(hx + hW / 2, floorY, hW * 0.28, 6, 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.drawImage(heroIm, hCol * 32, 3 * 48, 32, 48, hx, hy, hW, hH);
        ctx.fillStyle = labelColor;
        ctx.fillText('阿凯实机比例', hx + hW / 2, floorY + 20);
      }

      const bm = BATTLE_MODES.find((x) => x.key === state.battleMode) || BATTLE_MODES[0];
      updateHud(
        `${bm.label} · 进度 ${Math.round(phase * 100)}%`,
        `${hdIm.naturalWidth}×${hdIm.naturalHeight} px · ${sc}× 放大`
      );
      highlightBattleStrip(Math.floor(phase * 6) % 6);
    }
  }

  function updateHud(leftText, rightText) {
    if (state.stageHudLeft) state.stageHudLeft.textContent = leftText;
    if (state.stageHudRight) state.stageHudRight.textContent = rightText;
  }

  function highlightStrip(col, row) {
    for (const cell of state.stripCells) {
      const match = cell.kind === 'walk' && cell.col === col && (cell.row == null || cell.row === row);
      cell.el.classList.toggle('current', match);
    }
  }

  function highlightBattleStrip(phaseIdx) {
    for (const cell of state.stripCells) {
      const match = cell.kind === 'battle' && cell.phaseIdx === phaseIdx;
      cell.el.classList.toggle('current', match);
    }
  }

  // ===== Render Mini Card Animations =====
  function tickCardCanvases(stepIdx, continuousTime) {
    if (!state.gridPlaying) return;
    for (const c of state.cardCanvases) {
      if (!c.img) continue;
      const ctx = c.canvas.getContext('2d');
      ctx.imageSmoothingEnabled = false;
      ctx.clearRect(0, 0, c.canvas.width, c.canvas.height);
      if (c.item.anim.kind === 'walk_sheet') {
        const fw = c.item.anim.frameW || 32;
        const fh = c.item.anim.frameH || 48;
        const hdCols = c.item.anim.hdCols || 4;
        const seq = hdCols === 4 ? HD_WALK_SEQ : [0, 1];
        const col = seq[stepIdx % seq.length];
        const row = state.gridWalkDir === -1 ? PATROL_ROWS[Math.floor(stepIdx / 4) % 4] : state.gridWalkDir;
        const sc = 2;
        const dw = fw * sc;
        const dh = fh * sc;
        ctx.drawImage(c.img, col * fw, row * fh, fw, fh, Math.round((c.canvas.width - dw) / 2), Math.round((c.canvas.height - dh) / 2), dw, dh);
      } else {
        const anim = computeBattleAnim('idle', (continuousTime * 0.55 + c.phaseOffset) % 1);
        const maxW = c.canvas.width - 10;
        const maxH = c.canvas.height - 14;
        const sc = Math.min(maxW / c.img.naturalWidth, maxH / c.img.naturalHeight, 1.5);
        const dw = Math.round(c.img.naturalWidth * sc);
        const dh = Math.round(c.img.naturalHeight * sc);
        ctx.save();
        ctx.translate(Math.round(c.canvas.width / 2), Math.round(c.canvas.height - 8 + anim.dy));
        ctx.scale(anim.sx, anim.sy);
        ctx.drawImage(c.img, Math.round(-dw / 2), -dh, dw, dh);
        ctx.restore();
      }
    }
  }

  // ===== Main RAF Loop =====
  function startLoop() {
    if (state.rafId != null) return;
    state.lastTs = performance.now();
    const tick = (now) => {
      if (!state.mounted) {
        state.rafId = null;
        return;
      }
      const dt = Math.min(0.1, (now - state.lastTs) / 1000);
      state.lastTs = now;

      if (state.playing) {
        state.elapsed += dt;
        const newStep = Math.floor(state.elapsed * state.fps);
        if (newStep !== state.stepIndex) {
          state.stepIndex = newStep;
        }
      }

      const item = getSelectedItem();
      if (item && state.subTab !== 'posters') {
        drawStage(item, state.playing ? state.stepIndex : state.manualStep, state.elapsed);
      }
      tickCardCanvases(Math.floor((now / 1000) * 5.2), now / 1000);

      state.rafId = requestAnimationFrame(tick);
    };
    state.rafId = requestAnimationFrame(tick);
  }

  function stopLoop() {
    if (state.rafId != null) {
      cancelAnimationFrame(state.rafId);
      state.rafId = null;
    }
  }

  // ===== Render Frame Strip =====
  async function populateFrameStrip(stripRowEl, item) {
    stripRowEl.innerHTML = '';
    state.stripCells = [];
    const hdIm = await loadImg(item.hdSprite);
    if (!hdIm) return;

    if (item.anim.kind === 'walk_sheet') {
      const fw = item.anim.frameW || 32;
      const fh = item.anim.frameH || 48;
      const hdCols = item.anim.hdCols || 4;
      const rowsToShow = state.showFull16 ? [2, 3, 1, 0] : [state.walkDir];

      for (const r of rowsToShow) {
        const dObj = DIR_LABELS.find((d) => d.row === r) || DIR_LABELS[0];
        for (let col = 0; col < hdCols; col++) {
          const btn = document.createElement('button');
          btn.type = 'button';
          btn.className = 'rg-frame-cell';
          const cv = document.createElement('canvas');
          cv.width = fw * 2;
          cv.height = fh * 2;
          const ctx = cv.getContext('2d');
          ctx.imageSmoothingEnabled = false;
          ctx.drawImage(hdIm, col * fw, r * fh, fw, fh, 0, 0, cv.width, cv.height);
          const lbl = document.createElement('span');
          lbl.textContent = state.showFull16 ? `${dObj.label.slice(0, 1)}·${col}` : (HD_COL_NAMES[col] || `帧 ${col}`);
          btn.appendChild(cv);
          btn.appendChild(lbl);
          btn.addEventListener('click', () => {
            state.playing = false;
            state.walkDir = r;
            state.manualFrameCol = col;
            if (state.walkMode === 'patrol' || state.walkMode === 'quad') state.walkMode = 'walk';
            renderStageOnly();
          });
          stripRowEl.appendChild(btn);
          state.stripCells.push({ kind: 'walk', col, row: r, el: btn });
        }
      }
    } else {
      const phases = [
        { idx: 0, p: 0.0, name: '0% 起势' },
        { idx: 1, p: 0.18, name: '18% 蓄力' },
        { idx: 2, p: 0.36, name: '36% 发力' },
        { idx: 3, p: 0.52, name: '52% 峰值' },
        { idx: 4, p: 0.72, name: '72% 收招' },
        { idx: 5, p: 0.90, name: '90% 回正' },
      ];
      for (const ph of phases) {
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'rg-frame-cell';
        const cv = document.createElement('canvas');
        cv.width = 68;
        cv.height = 60;
        const ctx = cv.getContext('2d');
        ctx.imageSmoothingEnabled = false;
        const anim = computeBattleAnim(state.battleMode, ph.p);
        const sc = Math.min(52 / hdIm.naturalWidth, 46 / hdIm.naturalHeight);
        const dw = Math.round(hdIm.naturalWidth * sc);
        const dh = Math.round(hdIm.naturalHeight * sc);
        ctx.save();
        ctx.translate(Math.round(34 + anim.dx * 0.25), Math.round(54 + anim.dy * 0.5));
        ctx.scale(anim.sx, anim.sy);
        ctx.drawImage(hdIm, Math.round(-dw / 2), -dh, dw, dh);
        ctx.restore();
        const lbl = document.createElement('span');
        lbl.textContent = ph.name;
        btn.appendChild(cv);
        btn.appendChild(lbl);
        btn.addEventListener('click', () => {
          state.playing = false;
          state.manualBattlePhase = ph.p;
          renderStageOnly();
        });
        stripRowEl.appendChild(btn);
        state.stripCells.push({ kind: 'battle', phaseIdx: ph.idx, el: btn });
      }
    }
  }

  // ===== Render Stage Section =====
  function renderStageOnly() {
    if (!state.container) return;
    const host = state.container.querySelector('#rg-stage-host');
    if (!host) return;
    const item = getSelectedItem();
    if (!item || state.subTab === 'posters') {
      host.innerHTML = '';
      state.stageCanvas = null;
      return;
    }

    const isWalk = item.anim.kind === 'walk_sheet';
    let artSrc = item.celFull || item.portrait;
    if (state.artView === 'portrait' || state.artView === 'diamond') artSrc = item.portrait || item.celFull;
    if (state.artView === 'normal') artSrc = item.normalMap || item.hdSprite;
    const flipCel = state.artView === 'cel' && item.flipCelRight;

    const statsHtml = item.stats
      ? `<div class="rg-stats-strip">
          ${item.stats.className ? `<span class="rg-stat">职业<strong>${esc(item.stats.className)}</strong></span>` : ''}
          ${item.stats.hp != null ? `<span class="rg-stat">HP<strong>${item.stats.hp}</strong></span>` : ''}
          ${item.stats.mp != null ? `<span class="rg-stat">MP<strong>${item.stats.mp}</strong></span>` : ''}
          ${item.stats.atk != null ? `<span class="rg-stat">ATK<strong>${item.stats.atk}</strong></span>` : ''}
          ${item.stats.def != null ? `<span class="rg-stat">DEF<strong>${item.stats.def}</strong></span>` : ''}
          ${item.stats.spd != null ? `<span class="rg-stat">SPD<strong>${item.stats.spd}</strong></span>` : ''}
          ${item.stats.exp ? `<span class="rg-stat">EXP<strong>${item.stats.exp}</strong></span>` : ''}
          ${item.stats.gold ? `<span class="rg-stat">GOLD<strong>${item.stats.gold}</strong></span>` : ''}
        </div>`
      : '';

    host.innerHTML = `
      <div class="rg-stage">
        <div class="rg-stage-left">
          <div class="rg-art-box ${state.artView === 'diamond' ? 'diamond-mode' : ''}" id="rg-art-box" title="点击放大查看高清原图">
            <img src="${esc(artSrc)}" alt="${esc(item.name)}" class="${state.artView === 'normal' ? 'pixel-art' : ''}" style="${flipCel ? 'transform:scaleX(-1);' : ''}" />
          </div>
          <div class="rg-art-modes">
            <button type="button" class="rg-pill-btn ${state.artView === 'cel' ? 'active' : ''}" data-art="cel">🎨 高清立绘</button>
            <button type="button" class="rg-pill-btn ${state.artView === 'portrait' ? 'active' : ''}" data-art="portrait">🖼️ 512 头像</button>
            <button type="button" class="rg-pill-btn ${state.artView === 'diamond' ? 'active' : ''}" data-art="diamond">💎 菱形格预览</button>
            ${item.normalMap ? `<button type="button" class="rg-pill-btn ${state.artView === 'normal' ? 'active' : ''}" data-art="normal">🟣 法线贴图</button>` : ''}
          </div>
        </div>

        <div class="rg-stage-right">
          <div class="rg-head-row">
            <div>
              <h3 class="rg-char-title">
                <span class="rg-code-chip">${esc(item.code)}</span>
                <span>${esc(item.name)}</span>
                <span class="rg-badge-chip ${item.isElite ? 'elite' : ''}">${esc(item.badge)}</span>
              </h3>
              <p class="rg-char-desc">${esc(item.role)}${item.note ? ` · ${esc(item.note)}` : ''}</p>
            </div>
            <div class="rg-ctrl-group">
              <button type="button" class="rg-pill-btn" id="rg-prev-char" title="上一个角色">← 上一位</button>
              <button type="button" class="rg-pill-btn" id="rg-next-char" title="下一个角色">下一位 →</button>
            </div>
          </div>

          ${statsHtml}

          <div class="rg-canvas-wrap ${state.bgClass}">
            <div class="rg-stage-hud">
              <span id="rg-hud-left">加载序列帧中...</span>
              <span id="rg-hud-right"></span>
            </div>
            <canvas id="rg-stage-canvas" class="rg-stage-canvas" width="460" height="260"></canvas>
          </div>

          <!-- Animation Mode & Direction Controls -->
          <div class="rg-ctrl-group">
            <span class="rg-ctrl-label">${isWalk ? '序列动画：' : '战斗演出：'}</span>
            ${(isWalk ? WALK_MODES : BATTLE_MODES).map((m) => `
              <button type="button" class="rg-pill-btn ${(isWalk ? state.walkMode : state.battleMode) === m.key ? 'active' : ''}" data-anim-mode="${m.key}">${m.label}</button>
            `).join('')}
          </div>

          ${isWalk ? `
            <div class="rg-ctrl-group">
              <span class="rg-ctrl-label">朝向行：</span>
              ${DIR_LABELS.map((d) => `
                <button type="button" class="rg-pill-btn ${state.walkDir === d.row ? 'active' : ''}" data-dir="${d.row}">${d.label}</button>
              `).join('')}
            </div>
          ` : ''}

          <!-- Playback & Viewport Controls -->
          <div class="rg-ctrl-group">
            <button type="button" class="rg-pill-btn ${state.playing ? 'active' : ''}" id="rg-play-toggle">${state.playing ? '⏸ 暂停' : '▶ 播放'}</button>
            <button type="button" class="rg-pill-btn" id="rg-step-prev" title="上一帧">⏮ 上一帧</button>
            <button type="button" class="rg-pill-btn" id="rg-step-next" title="下一帧">⏭ 下一帧</button>

            <label class="rg-slider-wrap">
              <span>${isWalk ? '帧率' : '速度'}</span>
              <input type="range" id="rg-fps" min="2" max="16" step="1" value="${state.fps}" />
              <strong id="rg-fps-val">${isWalk ? `${state.fps} FPS` : `${(state.fps / 6).toFixed(1)}×`}</strong>
            </label>

            <span class="rg-ctrl-label">缩放：</span>
            ${(isWalk ? [3, 4, 5, 6] : [1.5, 2, 3, 4]).map((z) => `
              <button type="button" class="rg-pill-btn ${(isWalk ? state.scale : state.battleScale) === z ? 'active' : ''}" data-zoom="${z}">${z}×</button>
            `).join('')}

            <button type="button" class="rg-pill-btn ${state.compareRetro ? 'active' : ''}" id="rg-toggle-retro">🆚 对比原版</button>
            ${!isWalk ? `<button type="button" class="rg-pill-btn ${state.showHeroRuler ? 'active' : ''}" id="rg-toggle-ruler">⚔️ 对标阿凯</button>` : ''}
          </div>

          <div class="rg-ctrl-group">
            <span class="rg-ctrl-label">舞台底板：</span>
            ${BG_MODES.map((b) => `
              <button type="button" class="rg-pill-btn ${state.bgClass === b.key ? 'active' : ''}" data-bg="${b.key}">${b.label}</button>
            `).join('')}
          </div>

          <!-- Clickable Sequence Frame Strip -->
          <div class="rg-strip-bar">
            <div class="rg-strip-head">
              <span>🎞️ ${isWalk ? '序列帧单帧切片（点击任意帧立即定格细看像素）' : '战斗演出关键帧时间轴（点击跳转定格）'}</span>
              ${isWalk ? `<button type="button" class="rg-pill-btn ${state.showFull16 ? 'active' : ''}" id="rg-toggle-16">${state.showFull16 ? '收起为当前行 4 帧' : '展开全部 16 帧 (4×4)'}</button>` : ''}
            </div>
            <div class="rg-frames-row" id="rg-frames-row"></div>
          </div>
        </div>
      </div>
    `;

    state.stageCanvas = host.querySelector('#rg-stage-canvas');
    state.stageHudLeft = host.querySelector('#rg-hud-left');
    state.stageHudRight = host.querySelector('#rg-hud-right');

    host.querySelector('#rg-art-box')?.addEventListener('click', () => {
      openLightbox(artSrc, `${item.code} ${item.name}`);
    });

    host.querySelectorAll('[data-art]').forEach((b) => {
      b.addEventListener('click', () => {
        state.artView = b.dataset.art;
        renderStageOnly();
      });
    });

    host.querySelectorAll('[data-anim-mode]').forEach((b) => {
      b.addEventListener('click', () => {
        if (isWalk) {
          state.walkMode = b.dataset.animMode;
          state.manualFrameCol = null;
        } else {
          state.battleMode = b.dataset.animMode;
          state.manualBattlePhase = null;
        }
        state.playing = true;
        renderStageOnly();
      });
    });

    host.querySelectorAll('[data-dir]').forEach((b) => {
      b.addEventListener('click', () => {
        state.walkDir = parseInt(b.dataset.dir, 10);
        if (state.walkMode === 'patrol' || state.walkMode === 'battle_left') state.walkMode = 'walk';
        renderStageOnly();
      });
    });

    host.querySelector('#rg-play-toggle')?.addEventListener('click', () => {
      state.playing = !state.playing;
      if (state.playing) {
        state.manualFrameCol = null;
        state.manualBattlePhase = null;
      }
      renderStageOnly();
    });

    host.querySelector('#rg-step-prev')?.addEventListener('click', () => {
      state.playing = false;
      if (isWalk) {
        const hdCols = item.anim.hdCols || 4;
        const cur = state.manualFrameCol != null ? state.manualFrameCol : (HD_WALK_SEQ[state.stepIndex % HD_WALK_SEQ.length]);
        state.manualFrameCol = (cur - 1 + hdCols) % hdCols;
      } else {
        const curP = state.manualBattlePhase != null ? state.manualBattlePhase : ((state.elapsed * 0.65) % 1);
        state.manualBattlePhase = (curP - 1 / 6 + 1) % 1;
      }
      renderStageOnly();
    });

    host.querySelector('#rg-step-next')?.addEventListener('click', () => {
      state.playing = false;
      if (isWalk) {
        const hdCols = item.anim.hdCols || 4;
        const cur = state.manualFrameCol != null ? state.manualFrameCol : (HD_WALK_SEQ[state.stepIndex % HD_WALK_SEQ.length]);
        state.manualFrameCol = (cur + 1) % hdCols;
      } else {
        const curP = state.manualBattlePhase != null ? state.manualBattlePhase : ((state.elapsed * 0.65) % 1);
        state.manualBattlePhase = (curP + 1 / 6) % 1;
      }
      renderStageOnly();
    });

    const fpsEl = host.querySelector('#rg-fps');
    const fpsValEl = host.querySelector('#rg-fps-val');
    fpsEl?.addEventListener('input', () => {
      state.fps = parseInt(fpsEl.value, 10);
      if (fpsValEl) fpsValEl.textContent = isWalk ? `${state.fps} FPS` : `${(state.fps / 6).toFixed(1)}×`;
    });

    host.querySelectorAll('[data-zoom]').forEach((b) => {
      b.addEventListener('click', () => {
        const z = parseFloat(b.dataset.zoom);
        if (isWalk) state.scale = z;
        else state.battleScale = z;
        renderStageOnly();
      });
    });

    host.querySelector('#rg-toggle-retro')?.addEventListener('click', () => {
      state.compareRetro = !state.compareRetro;
      renderStageOnly();
    });

    host.querySelector('#rg-toggle-ruler')?.addEventListener('click', () => {
      state.showHeroRuler = !state.showHeroRuler;
      renderStageOnly();
    });

    host.querySelectorAll('[data-bg]').forEach((b) => {
      b.addEventListener('click', () => {
        state.bgClass = b.dataset.bg;
        renderStageOnly();
      });
    });

    host.querySelector('#rg-toggle-16')?.addEventListener('click', () => {
      state.showFull16 = !state.showFull16;
      renderStageOnly();
    });

    host.querySelector('#rg-prev-char')?.addEventListener('click', () => cycleSelected(-1));
    host.querySelector('#rg-next-char')?.addEventListener('click', () => cycleSelected(1));

    const stripRow = host.querySelector('#rg-frames-row');
    if (stripRow) {
      populateFrameStrip(stripRow, item);
    }
    drawStage(item, state.playing ? state.stepIndex : state.manualStep, state.elapsed);
  }

  function cycleSelected(delta) {
    const list = getFilteredItems();
    if (!list.length) return;
    const idx = Math.max(0, list.findIndex((x) => x.uid === state.selectedUid));
    const next = list[(idx + delta + list.length) % list.length];
    state.selectedUid = next.uid;
    state.manualFrameCol = null;
    state.manualBattlePhase = null;
    renderStageOnly();
    state.container?.querySelectorAll('.rg-card').forEach((el) => {
      el.classList.toggle('selected', el.dataset.uid === state.selectedUid);
    });
  }

  // ===== Render Full Panel =====
  function renderPanel() {
    if (!state.container || !state.data) return;
    ensureSelectionInTab();
    const counts = state.data.counts;
    const items = getFilteredItems();
    const showWalkDirCtrl = state.subTab === 'heroes' || state.subTab === 'npcs' || state.subTab === 'all';

    state.container.innerHTML = `
      <div class="rg-root">
        <div class="rg-topbar">
          <div class="rg-subtabs" role="tablist">
            <button type="button" class="rg-subtab ${state.subTab === 'heroes' ? 'active' : ''}" data-subtab="heroes">⚔️ 主角团 (${counts.heroes})</button>
            <button type="button" class="rg-subtab ${state.subTab === 'npcs' ? 'active' : ''}" data-subtab="npcs">🏘️ NPC (${counts.npcs})</button>
            <button type="button" class="rg-subtab ${state.subTab === 'bosses' ? 'active' : ''}" data-subtab="bosses">👑 Boss 与魔王 (${counts.bosses})</button>
            <button type="button" class="rg-subtab ${state.subTab === 'monsters' ? 'active' : ''}" data-subtab="monsters">👾 野外怪物 (${counts.monsters})</button>
            <button type="button" class="rg-subtab ${state.subTab === 'all' ? 'active' : ''}" data-subtab="all">🌟 全部角色 (${counts.all})</button>
            <button type="button" class="rg-subtab ${state.subTab === 'posters' ? 'active' : ''}" data-subtab="posters">🖼️ 定稿海报 (${counts.posters})</button>
          </div>
          <div class="rg-tools">
            ${state.subTab !== 'posters' ? `
              <input id="rg-search" class="rg-search" type="search" placeholder="搜索编号、名称、区域..." value="${esc(state.search)}" />
              <button type="button" class="rg-pill-btn ${state.gridPlaying ? 'active' : ''}" id="rg-grid-play">${state.gridPlaying ? '⏸ 暂停卡片动画' : '▶ 播放卡片动画'}</button>
              ${showWalkDirCtrl ? `
                <button type="button" class="rg-pill-btn" id="rg-grid-dir" title="切换所有卡片行走小人朝向">
                  朝向：${state.gridWalkDir === -1 ? '🔄 自动转身' : (DIR_LABELS.find((d) => d.row === state.gridWalkDir)?.label || '↓ 正面')}
                </button>
              ` : ''}
              <button type="button" class="rg-pill-btn ${state.gridMode === 'both' ? 'active' : ''}" data-gmode="both">双览</button>
              <button type="button" class="rg-pill-btn ${state.gridMode === 'cel' ? 'active' : ''}" data-gmode="cel">仅立绘</button>
              <button type="button" class="rg-pill-btn ${state.gridMode === 'pixel' ? 'active' : ''}" data-gmode="pixel">仅像素</button>
            ` : ''}
          </div>
        </div>

        <div id="rg-stage-host"></div>
        <div id="rg-list-host"></div>
      </div>
    `;

    // Bind topbar events
    state.container.querySelectorAll('[data-subtab]').forEach((b) => {
      b.addEventListener('click', () => {
        state.subTab = b.dataset.subtab;
        state.manualFrameCol = null;
        state.manualBattlePhase = null;
        renderPanel();
      });
    });

    const searchInput = state.container.querySelector('#rg-search');
    searchInput?.addEventListener('input', () => {
      state.search = searchInput.value;
      renderGridOnly();
      renderStageOnly();
    });

    state.container.querySelector('#rg-grid-play')?.addEventListener('click', () => {
      state.gridPlaying = !state.gridPlaying;
      renderPanel();
    });

    state.container.querySelector('#rg-grid-dir')?.addEventListener('click', () => {
      const order = [2, 3, 1, 0, -1];
      const next = order[(order.indexOf(state.gridWalkDir) + 1) % order.length];
      state.gridWalkDir = next;
      renderPanel();
    });

    state.container.querySelectorAll('[data-gmode]').forEach((b) => {
      b.addEventListener('click', () => {
        state.gridMode = b.dataset.gmode;
        renderPanel();
      });
    });

    renderStageOnly();
    renderGridOnly();
  }

  function renderGridOnly() {
    const listHost = state.container?.querySelector('#rg-list-host');
    if (!listHost) return;
    state.cardCanvases = [];

    if (state.subTab === 'posters') {
      listHost.innerHTML = `
        <div class="rg-posters-grid">
          ${state.data.posters.map((p) => `
            <article class="rg-poster-card">
              <div class="rg-head-row">
                <div>
                  <h3 class="rg-char-title">${esc(p.title)}</h3>
                  <p class="rg-char-desc">${esc(p.desc)}</p>
                </div>
                <button type="button" class="rg-pill-btn" data-open-poster="${esc(p.id)}">🔍 全屏看大图</button>
              </div>
              <img src="${esc(p.image)}" alt="${esc(p.title)}" data-open-poster="${esc(p.id)}" loading="lazy" />
            </article>
          `).join('')}
        </div>
      `;
      listHost.querySelectorAll('[data-open-poster]').forEach((el) => {
        el.addEventListener('click', () => {
          const p = state.data.posters.find((x) => x.id === el.dataset.openPoster);
          if (p) openLightbox(p.image, p.title);
        });
      });
      return;
    }

    const items = getFilteredItems();
    if (!items.length) {
      listHost.innerHTML = `<div class="rg-empty">没有匹配「${esc(state.search)}」的角色或魔物</div>`;
      return;
    }

    const grid = document.createElement('div');
    grid.className = 'rg-grid';

    items.forEach((it, idx) => {
      const card = document.createElement('article');
      card.className = `rg-card ${it.uid === state.selectedUid ? 'selected' : ''}`;
      card.dataset.uid = it.uid;

      const sizeText = it.anim.kind === 'walk_sheet'
        ? `${it.anim.hdCols}×${it.anim.hdRows} 序列帧`
        : `${it.anim.hdW}×${it.anim.hdH} px`;

      const showCel = state.gridMode !== 'pixel';
      const showPix = state.gridMode !== 'cel';

      card.innerHTML = `
        <div class="rg-card-top">
          <span class="rg-card-name">${esc(it.code)} ${esc(it.name)}</span>
          <span class="rg-badge-chip ${it.isElite ? 'elite' : ''}">${esc(it.badge)}</span>
        </div>
        <div class="rg-card-visuals mode-${state.gridMode}">
          ${showCel ? `
            <div class="rg-card-cel">
              <img src="${esc(it.portrait || it.celFull)}" alt="${esc(it.name)}" loading="lazy" />
            </div>
          ` : ''}
          ${showPix ? `
            <div class="rg-card-pix">
              <canvas width="${state.gridMode === 'pixel' ? 180 : 90}" height="118"></canvas>
            </div>
          ` : ''}
        </div>
        <div class="rg-card-foot">
          <span>${esc(it.role)}</span>
          <span>${esc(sizeText)}</span>
        </div>
      `;

      card.addEventListener('click', () => {
        state.selectedUid = it.uid;
        state.manualFrameCol = null;
        state.manualBattlePhase = null;
        grid.querySelectorAll('.rg-card').forEach((el) => el.classList.toggle('selected', el.dataset.uid === it.uid));
        renderStageOnly();
        state.container.querySelector('#rg-stage-host')?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
      });

      grid.appendChild(card);

      if (showPix) {
        const cv = card.querySelector('canvas');
        const entry = { item: it, canvas: cv, img: null, phaseOffset: (idx % 7) * 0.14 };
        state.cardCanvases.push(entry);
        loadImg(it.hdSprite).then((im) => {
          entry.img = im;
          if (im && !state.gridPlaying) {
            // Draw at least one crisp frame when paused
            state.gridPlaying = true;
            tickCardCanvases(0, 0);
            state.gridPlaying = false;
          }
        });
      }
    });

    listHost.innerHTML = '';
    listHost.appendChild(grid);
  }

  async function mount(container, hooks) {
    state.container = container;
    state.hooks = hooks || {};
    state.mounted = true;

    if (!state.data) {
      try {
        const sp = new URLSearchParams(window.location.search);
        const st = sp.get('subtab');
        if (st && ['heroes', 'npcs', 'bosses', 'monsters', 'all', 'posters'].includes(st)) {
          state.subTab = st;
        }
        const uid = sp.get('uid');
        if (uid) state.selectedUid = uid;
      } catch {}
      container.innerHTML = `<div class="rg-empty">正在加载新版 56 位全角色图鉴与序列帧资产...</div>`;
      try {
        const resp = await fetch(`data/roster_gallery.json?t=${Date.now()}`);
        if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
        state.data = await resp.json();
        if (state.data.heroScaleRef) {
          state.heroRefImg = await loadImg(state.data.heroScaleRef);
        }
      } catch (err) {
        container.innerHTML = `<div class="rg-empty">图鉴数据加载失败：${esc(err.message)}（请先运行 node tools/build_roster_gallery.mjs）</div>`;
        return;
      }
    }

    renderPanel();
    startLoop();

    if (!state.keyHandler) {
      state.keyHandler = (e) => {
        if (!state.mounted || state.subTab === 'posters') return;
        const tag = (e.target && e.target.tagName) || '';
        if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;
        if (e.code === 'Space') {
          e.preventDefault();
          state.playing = !state.playing;
          if (state.playing) {
            state.manualFrameCol = null;
            state.manualBattlePhase = null;
          }
          renderStageOnly();
        } else if (e.key === 'ArrowLeft' && e.shiftKey) {
          e.preventDefault();
          cycleSelected(-1);
        } else if (e.key === 'ArrowRight' && e.shiftKey) {
          e.preventDefault();
          cycleSelected(1);
        }
      };
      window.addEventListener('keydown', state.keyHandler);
    }
  }

  function unmount() {
    state.mounted = false;
    stopLoop();
    if (state.keyHandler) {
      window.removeEventListener('keydown', state.keyHandler);
      state.keyHandler = null;
    }
  }

  window.RCRosterGallery = { mount, unmount };
})();
