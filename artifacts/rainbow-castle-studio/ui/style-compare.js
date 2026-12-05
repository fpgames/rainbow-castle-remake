/* NeoPixel HD-2D Art-Style Before/After Comparison Workbench (Scenes + Characters) */
(function () {
  'use strict';

  const STATE_KEY = 'rc_style_compare_state_v2';
  const DIR_LABELS = [
    { row: 2, label: '↓ 正面' },
    { row: 3, label: '← 朝左' },
    { row: 1, label: '→ 朝右' },
    { row: 0, label: '↑ 背面' },
  ];

  let containerEl = null;
  let hostCtx = null;
  let data = null;
  let loading = false;

  const imgCache = new Map();
  let animTimer = null;
  let animTick = 0;
  let activeCanvases = [];
  let keyHandlerBound = null;

  const state = {
    domain: 'scenes',        // 'scenes' | 'characters'
    sceneSub: 'live',        // 'live' | 'tilesets' | 'props'
    sceneBiome: 'all',       // 'all' | 'town' | 'interior' | 'dungeon' | 'cave' | 'overworld'
    sceneViewMode: 'slider', // 'slider' | 'side-by-side' | 'wall'
    selectedSceneId: 1003,
    tilesetViewMode: 'side-by-side', // 'side-by-side' | 'slider'
    selectedTilesetId: 'mappic_2',
    propGroup: 'all',        // 'all' | 'outdoor' | 'indoor'

    charSub: 'walk',         // 'walk' | 'in-scene' | 'battle'
    charFilter: 'all',       // 'all' | 'done' | 'pending' | 'hero' | 'npc'
    charDirRow: 2,           // 2=down, 3=left, 1=right, 0=up
    charPlaying: true,
    showRetro: false,
    heroSceneViewMode: 'slider', // 'slider' | 'side-by-side' | 'wall'
    selectedHeroSceneId: 2001,
    battleGroup: 'all',      // 'all' | 'hero_fighter' | 'special' | 'monster'
    battleSearch: '',

    sliderPct: 50,
  };

  function loadSavedState() {
    try {
      const raw = localStorage.getItem(STATE_KEY);
      if (!raw) return;
      const saved = JSON.parse(raw);
      if (saved && typeof saved === 'object') {
        const keys = [
          'domain', 'sceneSub', 'sceneBiome', 'sceneViewMode', 'selectedSceneId',
          'tilesetViewMode', 'selectedTilesetId', 'propGroup',
          'charSub', 'charFilter', 'charDirRow', 'showRetro',
          'heroSceneViewMode', 'selectedHeroSceneId', 'battleGroup',
        ];
        for (const k of keys) {
          if (saved[k] !== undefined) state[k] = saved[k];
        }
      }
    } catch (e) {}
  }

  function saveState() {
    try {
      localStorage.setItem(STATE_KEY, JSON.stringify({
        domain: state.domain,
        sceneSub: state.sceneSub,
        sceneBiome: state.sceneBiome,
        sceneViewMode: state.sceneViewMode,
        selectedSceneId: state.selectedSceneId,
        tilesetViewMode: state.tilesetViewMode,
        selectedTilesetId: state.selectedTilesetId,
        propGroup: state.propGroup,
        charSub: state.charSub,
        charFilter: state.charFilter,
        charDirRow: state.charDirRow,
        showRetro: state.showRetro,
        heroSceneViewMode: state.heroSceneViewMode,
        selectedHeroSceneId: state.selectedHeroSceneId,
        battleGroup: state.battleGroup,
      }));
    } catch (e) {}
  }

  function esc(str) {
    return String(str == null ? '' : str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function verUrl(p) {
    if (!p) return '';
    if (p.includes('?')) return p;
    const v = (data && data.version) ? `?v=${encodeURIComponent(data.version)}` : '';
    return `${p}${v}`;
  }

  function getImage(url) {
    if (!url) return null;
    const cached = imgCache.get(url);
    if (cached) return cached;
    const im = new Image();
    im.src = url;
    im.onload = () => drawAllAnimCanvases();
    imgCache.set(url, im);
    return im;
  }

  function stopAnimLoop() {
    if (animTimer) {
      clearInterval(animTimer);
      animTimer = null;
    }
    activeCanvases = [];
  }

  function drawAllAnimCanvases() {
    for (const item of activeCanvases) {
      const im = getImage(item.url);
      if (!im || !im.complete || !im.naturalWidth) continue;
      const rows = item.rows || 4;
      const fh = im.naturalHeight / rows;
      const inferredCols = rows === 4 && fh > 0 ? Math.max(1, Math.round(im.naturalWidth / (fh * (16 / 24)))) : (item.cols || 2);
      const cols = inferredCols === 4 ? 4 : (item.cols || 2);
      const fw = im.naturalWidth / cols;
      // 4-col HD sheet: [0=IdleA, 1=IdleB, 2=StrideA, 3=StrideB]
      const seq = cols === 4 ? [2, 0, 3, 0] : (cols === 3 ? [0, 1, 2, 1] : [0, 1]);
      const col = state.charPlaying ? seq[animTick % seq.length] : (cols === 3 ? 1 : 0);
      const row = Math.min(rows - 1, state.charDirRow);
      const ctx = item.canvas.getContext('2d');
      ctx.imageSmoothingEnabled = false;
      ctx.clearRect(0, 0, item.canvas.width, item.canvas.height);
      ctx.drawImage(im, col * fw, row * fh, fw, fh, 0, 0, item.canvas.width, item.canvas.height);
    }
  }

  function startAnimLoop() {
    stopAnimLoop();
    if (!containerEl) return;
    const nodes = containerEl.querySelectorAll('canvas.scmp-anim-canvas');
    if (!nodes.length) return;
    nodes.forEach((canvas) => {
      activeCanvases.push({
        canvas,
        url: canvas.dataset.src,
        cols: parseInt(canvas.dataset.cols || '2', 10),
        rows: parseInt(canvas.dataset.rows || '4', 10),
      });
      getImage(canvas.dataset.src);
    });
    drawAllAnimCanvases();
    animTimer = setInterval(() => {
      if (state.charPlaying) {
        animTick += 1;
        drawAllAnimCanvases();
      }
    }, 240);
  }

  function applySliderPosition(rootEl, pct) {
    const clamped = Math.max(0, Math.min(100, pct));
    state.sliderPct = clamped;
    const afterLayer = rootEl.querySelector('.scmp-after-layer');
    const divider = rootEl.querySelector('.scmp-divider');
    if (afterLayer) afterLayer.style.clipPath = `inset(0 0 0 ${clamped}%)`;
    if (divider) divider.style.left = `${clamped}%`;
  }

  function bindSlider(box) {
    if (!box) return;
    let dragging = false;
    const updateFromClientX = (clientX) => {
      const rect = box.getBoundingClientRect();
      if (rect.width <= 0) return;
      const pct = ((clientX - rect.left) / rect.width) * 100;
      applySliderPosition(box, pct);
    };
    box.addEventListener('pointerdown', (e) => {
      dragging = true;
      box.setPointerCapture(e.pointerId);
      updateFromClientX(e.clientX);
    });
    box.addEventListener('pointermove', (e) => {
      if (!dragging) return;
      updateFromClientX(e.clientX);
    });
    const stop = () => { dragging = false; };
    box.addEventListener('pointerup', stop);
    box.addEventListener('pointercancel', stop);
  }

  function openZoomModal(title, beforeUrl, afterUrl, beforeLbl, afterLbl) {
    if (!hostCtx || !hostCtx.openModal) return;
    const panes = [];
    if (beforeUrl) {
      panes.push(`
        <div class="scmp-zoom-pane">
          <div style="font-size:0.84rem;color:#cbd5e1;margin-bottom:8px;font-weight:600;">${esc(beforeLbl || '旧版 HD')}</div>
          <img src="${esc(beforeUrl)}" alt="before" />
        </div>
      `);
    }
    if (afterUrl) {
      panes.push(`
        <div class="scmp-zoom-pane" style="border-color:rgba(250,204,21,0.5);">
          <div style="font-size:0.84rem;color:#fde047;margin-bottom:8px;font-weight:700;">${esc(afterLbl || '油画像素风 HD')}</div>
          <img src="${esc(afterUrl)}" alt="after" />
        </div>
      `);
    }
    hostCtx.openModal(title, `<div class="scmp-zoom-box">${panes.join('')}</div>`);
  }

  function getPureScenes() {
    if (!data || !Array.isArray(data.scenes)) return [];
    // Support both new schema (pure scenes) and legacy schema (scenes with biome==='heroes')
    return data.scenes.filter((s) => s.biome !== 'heroes');
  }

  function getHeroInScenes() {
    if (!data) return [];
    if (Array.isArray(data.characterScenes) && data.characterScenes.length) return data.characterScenes;
    return (data.scenes || []).filter((s) => s.biome === 'heroes');
  }

  function getFilteredScenes() {
    const all = getPureScenes();
    if (state.sceneBiome === 'all') return all;
    return all.filter((s) => s.biome === state.sceneBiome);
  }

  function renderInteractiveStage(list, selectedId, mode, opts) {
    if (!list.length) {
      return `<div class="scmp-stage-card" style="padding:24px;text-align:center;color:#94a3b8;">当前筛选暂无对照条目</div>`;
    }
    let idx = list.findIndex((s) => s.sceneId === selectedId);
    if (idx < 0) idx = 0;
    const cur = list[idx];
    const beforeLabel = (opts && opts.beforeLabel) || '◀ 旧版 HD（改前）';
    const afterLabel = (opts && opts.afterLabel) || '油画像素风 HD（改后） ▶';

    if (mode === 'wall') {
      return `
        <div class="scmp-wall-grid">
          ${list.map((s) => `
            <div class="scmp-wall-card" data-wall-sid="${s.sceneId}" title="点击进入大图拖拽分屏">
              <div class="scmp-wall-head">
                <div class="scmp-stage-title">
                  <span class="scmp-code">${esc(s.code)}</span>
                  <span style="font-weight:700;font-size:0.93rem;">${esc(s.name)}</span>
                </div>
                <span class="scmp-tag">${esc(s.tileset)}</span>
              </div>
              <div class="scmp-wall-pair">
                <div class="scmp-wall-pane">
                  <img src="${esc(verUrl(s.before))}" alt="${esc(s.code)} before" loading="lazy" />
                  <span class="scmp-wall-cap">旧版 HD</span>
                </div>
                <div class="scmp-wall-pane">
                  <img src="${esc(verUrl(s.after))}" alt="${esc(s.code)} after" loading="lazy" />
                  <span class="scmp-wall-cap after">NeoPixel</span>
                </div>
              </div>
              <div class="scmp-wall-note">${esc(s.note)}</div>
            </div>
          `).join('')}
        </div>
      `;
    }

    const stageBody = mode === 'slider'
      ? `
        <div class="scmp-slider-box" id="scmp-slider-box">
          <img src="${esc(verUrl(cur.before))}" alt="${esc(cur.code)} 旧版 HD" />
          <div class="scmp-after-layer" style="clip-path:inset(0 0 0 ${state.sliderPct}%);">
            <img src="${esc(verUrl(cur.after))}" alt="${esc(cur.code)} 油画像素风" />
          </div>
          <div class="scmp-divider" style="left:${state.sliderPct}%;">
            <div class="scmp-knob">⇄</div>
          </div>
          <div class="scmp-corner-badge scmp-badge-before">${esc(beforeLabel)}</div>
          <div class="scmp-corner-badge scmp-badge-after">${esc(afterLabel)}</div>
        </div>
      `
      : `
        <div class="scmp-sbs">
          <div class="scmp-sbs-pane">
            <div class="scmp-corner-badge scmp-badge-before">${esc(beforeLabel.replace(/^◀\s*/, ''))}</div>
            <img src="${esc(verUrl(cur.before))}" alt="${esc(cur.code)} 旧版 HD" />
          </div>
          <div class="scmp-sbs-pane">
            <div class="scmp-corner-badge scmp-badge-after" style="left:12px;right:auto;">${esc(afterLabel.replace(/\s*▶$/, ''))}</div>
            <img src="${esc(verUrl(cur.after))}" alt="${esc(cur.code)} 油画像素风" />
          </div>
        </div>
      `;

    const quickPresets = mode === 'slider'
      ? `
        <button class="scmp-pill scmp-preset" data-pct="100" type="button">看旧版 100%</button>
        <button class="scmp-pill scmp-preset" data-pct="50" type="button">50% 分屏</button>
        <button class="scmp-pill scmp-preset" data-pct="0" type="button">看新版 100%</button>
      `
      : '';

    const navBtns = list.length > 1
      ? `
        <button class="scmp-pill" data-step="-1" type="button" title="上一张 (←)">‹ 上一张</button>
        <span style="font-size:0.8rem;color:#94a3b8;padding:0 2px;">${idx + 1} / ${list.length}</span>
        <button class="scmp-pill" data-step="1" type="button" title="下一张 (→)">下一张 ›</button>
      `
      : '';

    const thumbsHtml = list.map((s) => `
      <button class="scmp-thumb ${s.sceneId === cur.sceneId ? 'active' : ''}" data-sid="${s.sceneId}" type="button">
        <img src="${esc(verUrl(s.after))}" alt="${esc(s.code)}" loading="lazy" />
        <div class="scmp-thumb-meta">
          <div class="t-top"><span>${esc(s.code)}</span><span>${esc(s.tileset)}</span></div>
          <div class="t-name">${esc(s.name)}</div>
        </div>
      </button>
    `).join('');

    return `
      <div class="scmp-stage-card">
        <div class="scmp-stage-head">
          <div class="scmp-stage-title">
            <span class="scmp-code">${esc(cur.code)}</span>
            <span class="scmp-name">${esc(cur.name)}</span>
            <span class="scmp-tag">${esc(cur.tileset)}</span>
          </div>
          <div class="scmp-pills">
            ${quickPresets}
            ${navBtns}
          </div>
        </div>
        <div class="scmp-note">🎨 风格升级要点：${esc(cur.note)}</div>
        ${stageBody}
      </div>
      <div class="scmp-thumb-grid">${thumbsHtml}</div>
    `;
  }

  function renderScenesSection() {
    const pureScenes = getPureScenes();
    const tilesets = data.tilesets || [];
    const props = data.props || [];

    const subtabsHtml = `
      <div class="scmp-toolbar">
        <div class="scmp-subtabs">
          <button class="scmp-subtab ${state.sceneSub === 'live' ? 'active' : ''}" data-scenesub="live" type="button">🖼️ 实机场景对比 (${pureScenes.length})</button>
          <button class="scmp-subtab ${state.sceneSub === 'tilesets' ? 'active' : ''}" data-scenesub="tilesets" type="button">🧩 瓦片原表对照 (${tilesets.length})</button>
          <button class="scmp-subtab ${state.sceneSub === 'props' ? 'active' : ''}" data-scenesub="props" type="button">🪑 场景道具对照 (${props.length})</button>
        </div>
        <div class="scmp-pills">
          ${state.sceneSub === 'live' ? `
            <button class="scmp-pill ${state.sceneViewMode === 'slider' ? 'active' : ''}" data-sview="slider" type="button">🔀 拖拽分屏</button>
            <button class="scmp-pill ${state.sceneViewMode === 'side-by-side' ? 'active' : ''}" data-sview="side-by-side" type="button">◫ 左右并排</button>
            <button class="scmp-pill ${state.sceneViewMode === 'wall' ? 'active' : ''}" data-sview="wall" type="button">🧱 全景一览墙</button>
          ` : state.sceneSub === 'tilesets' ? `
            <button class="scmp-pill ${state.tilesetViewMode === 'side-by-side' ? 'active' : ''}" data-tsview="side-by-side" type="button">◫ 并排原表</button>
            <button class="scmp-pill ${state.tilesetViewMode === 'slider' ? 'active' : ''}" data-tsview="slider" type="button">🔀 拉帘精比</button>
          ` : `
            <button class="scmp-pill ${state.propGroup === 'all' ? 'active' : ''}" data-pgroup="all" type="button">全部道具 (${props.length})</button>
            <button class="scmp-pill ${state.propGroup === 'outdoor' ? 'active' : ''}" data-pgroup="outdoor" type="button">🌿 户外植被与招牌 (${props.filter((p) => p.group === 'outdoor').length})</button>
            <button class="scmp-pill ${state.propGroup === 'indoor' ? 'active' : ''}" data-pgroup="indoor" type="button">🕯️ 室内家具与摆件 (${props.filter((p) => p.group === 'indoor').length})</button>
          `}
        </div>
      </div>
    `;

    if (state.sceneSub === 'live') {
      const biomeCounts = {
        all: pureScenes.length,
        town: pureScenes.filter((s) => s.biome === 'town').length,
        interior: pureScenes.filter((s) => s.biome === 'interior').length,
        dungeon: pureScenes.filter((s) => s.biome === 'dungeon').length,
        cave: pureScenes.filter((s) => s.biome === 'cave').length,
        overworld: pureScenes.filter((s) => s.biome === 'overworld').length,
      };
      const biomes = [
        { id: 'all', label: `全部实景 (${biomeCounts.all})` },
        { id: 'town', label: `🏰 城镇与王宫 (${biomeCounts.town})` },
        { id: 'interior', label: `🕯️ 室内小屋 (${biomeCounts.interior})` },
        { id: 'dungeon', label: `🌲 森林与高塔 (${biomeCounts.dungeon})` },
        { id: 'cave', label: `⛰️ 地下山洞 (${biomeCounts.cave})` },
        { id: 'overworld', label: `🗺️ 大地图 (${biomeCounts.overworld})` },
      ];
      const filtered = getFilteredScenes();
      if (filtered.length && !filtered.some((s) => s.sceneId === state.selectedSceneId)) {
        state.selectedSceneId = filtered[0].sceneId;
      }
      return `
        ${subtabsHtml}
        <div class="scmp-controls">
          <div class="scmp-pills">
            ${biomes.map((b) => `<button class="scmp-pill ${state.sceneBiome === b.id ? 'active' : ''}" data-biome="${b.id}" type="button">${esc(b.label)}</button>`).join('')}
          </div>
          <div class="scmp-hint">${state.sceneViewMode === 'wall' ? '提示：点击任意对照卡即可切入大图拉帘精看' : '提示：左右拖动金色中缝实时对比，支持键盘 ← / → 切换场景'}</div>
        </div>
        ${renderInteractiveStage(filtered, state.selectedSceneId, state.sceneViewMode, {
          beforeLabel: '◀ 旧版亮色 HD（改前）',
          afterLabel: '油画像素风 HD（改后） ▶',
        })}
      `;
    }

    if (state.sceneSub === 'tilesets') {
      if (state.tilesetViewMode === 'slider') {
        const curTs = tilesets.find((t) => t.id === state.selectedTilesetId) || tilesets[0];
        return `
          ${subtabsHtml}
          <div class="scmp-controls">
            <div class="scmp-pills">
              ${tilesets.map((t) => `<button class="scmp-pill ${curTs && curTs.id === t.id ? 'active' : ''}" data-tsid="${esc(t.id)}" type="button">${esc(t.id)} · ${esc(t.title.split('（')[0])}</button>`).join('')}
            </div>
            <div class="scmp-hint">提示：原生像素点采样 1:1 叠合，左右拖动对比每一格瓦片细节</div>
          </div>
          ${curTs ? `
            <div class="scmp-stage-card">
              <div class="scmp-stage-head">
                <div class="scmp-stage-title">
                  <span class="scmp-code">${esc(curTs.id)}</span>
                  <span class="scmp-name">${esc(curTs.title)}</span>
                  <span class="scmp-tag">${esc(curTs.spec)}</span>
                </div>
                <div class="scmp-pills">
                  <button class="scmp-pill scmp-preset" data-pct="100" type="button">看旧版 100%</button>
                  <button class="scmp-pill scmp-preset" data-pct="50" type="button">50% 分屏</button>
                  <button class="scmp-pill scmp-preset" data-pct="0" type="button">看新版 100%</button>
                </div>
              </div>
              <div class="scmp-slider-box pixel-slider" id="scmp-slider-box" style="aspect-ratio:4/3;max-height:72vh;">
                <img src="${esc(verUrl(curTs.before))}" alt="${esc(curTs.id)} before" />
                <div class="scmp-after-layer" style="clip-path:inset(0 0 0 ${state.sliderPct}%);">
                  <img src="${esc(verUrl(curTs.after))}" alt="${esc(curTs.id)} after" />
                </div>
                <div class="scmp-divider" style="left:${state.sliderPct}%;"><div class="scmp-knob">⇄</div></div>
                <div class="scmp-corner-badge scmp-badge-before">◀ 旧版亮色瓦片表</div>
                <div class="scmp-corner-badge scmp-badge-after">油画像素风瓦片表 ▶</div>
              </div>
            </div>
          ` : ''}
        `;
      }

      return `
        ${subtabsHtml}
        <div class="scmp-tilesets-grid">
          ${tilesets.map((ts) => `
            <div class="scmp-ts-card">
              <h3>${esc(ts.title)}</h3>
              <div class="ts-spec">${esc(ts.spec)} · 原生像素点采样 1:1 对照（点击大图放大）</div>
              <div class="scmp-ts-pair">
                <div class="scmp-ts-pane">
                  <div class="lbl">旧版亮色 HD（2005 配色）</div>
                  <img src="${esc(verUrl(ts.before))}" alt="${esc(ts.id)} before" data-zoom-title="${esc(ts.title)}" data-zoom-before="${esc(verUrl(ts.before))}" data-zoom-after="${esc(verUrl(ts.after))}" />
                </div>
                <div class="scmp-ts-pane" style="border-color:rgba(250,204,21,0.45);">
                  <div class="lbl" style="color:#fde047;">新版油画像素风 HD</div>
                  <img src="${esc(verUrl(ts.after))}" alt="${esc(ts.id)} after" data-zoom-title="${esc(ts.title)}" data-zoom-before="${esc(verUrl(ts.before))}" data-zoom-after="${esc(verUrl(ts.after))}" />
                </div>
              </div>
            </div>
          `).join('')}
        </div>
      `;
    }

    // Props compare
    const filteredProps = state.propGroup === 'all' ? props : props.filter((p) => p.group === state.propGroup);
    return `
      ${subtabsHtml}
      <div class="scmp-props-grid">
        ${filteredProps.map((p) => `
          <div class="scmp-prop-card">
            <div class="scmp-prop-head">
              <span class="scmp-prop-name">${esc(p.name)}</span>
              <span class="scmp-prop-id">${esc(p.id)}</span>
            </div>
            <div style="font-size:0.75rem;color:#94a3b8;">${esc(p.spec)}</div>
            <div class="scmp-prop-pair">
              <div class="scmp-prop-box">
                <img src="${esc(verUrl(p.before))}" alt="${esc(p.name)} 旧版" loading="lazy" data-zoom-title="${esc(p.name)} (${esc(p.id)})" data-zoom-before="${esc(verUrl(p.before))}" data-zoom-after="${esc(verUrl(p.after))}" />
                <span>旧版 HD</span>
              </div>
              <div class="scmp-prop-box after">
                <img src="${esc(verUrl(p.after))}" alt="${esc(p.name)} 油画像素风" loading="lazy" data-zoom-title="${esc(p.name)} (${esc(p.id)})" data-zoom-before="${esc(verUrl(p.before))}" data-zoom-after="${esc(verUrl(p.after))}" />
                <span>NeoPixel HD</span>
              </div>
            </div>
          </div>
        `).join('')}
      </div>
    `;
  }

  function renderCharactersSection() {
    const walkChars = data.walkCharacters || [];
    const heroScenes = getHeroInScenes();
    const battleChars = data.battleCharacters || [];

    const walkHeroes = walkChars.filter((c) => c.group === 'hero');
    const walkNpcs = walkChars.filter((c) => c.group === 'npc');
    const walkDoneCount = walkChars.filter((c) => c.status === 'done').length;
    const walkPendingCount = walkChars.length - walkDoneCount;
    const heroDoneCount = walkHeroes.filter((c) => c.status === 'done').length;
    const npcDoneCount = walkNpcs.filter((c) => c.status === 'done').length;
    const hfCount = battleChars.filter((c) => c.group === 'hero_fighter').length;
    const hfDone = battleChars.filter((c) => c.group === 'hero_fighter' && c.status === 'done').length;
    const spCount = battleChars.filter((c) => c.group === 'special').length;
    const spDone = battleChars.filter((c) => c.group === 'special' && c.status === 'done').length;
    const monCount = battleChars.filter((c) => c.group === 'monster').length;
    const monDone = battleChars.filter((c) => c.group === 'monster' && c.status === 'done').length;

    const progressStripHtml = `
      <div class="scmp-progress-strip">
        <div class="scmp-prog-card">
          <div class="scmp-prog-top"><strong>👑 主角行走图</strong><span>${heroDoneCount} / ${walkHeroes.length}</span></div>
          <div class="scmp-prog-bar"><div class="scmp-prog-fill" style="width:${Math.round((heroDoneCount / Math.max(1, walkHeroes.length)) * 100)}%;"></div></div>
        </div>
        <div class="scmp-prog-card">
          <div class="scmp-prog-top"><strong>🏘️ 城镇 NPC 行走图</strong><span>${npcDoneCount} / ${walkNpcs.length}</span></div>
          <div class="scmp-prog-bar"><div class="scmp-prog-fill" style="width:${Math.round((npcDoneCount / Math.max(1, walkNpcs.length)) * 100)}%;"></div></div>
        </div>
        <div class="scmp-prog-card">
          <div class="scmp-prog-top"><strong>✨ 剧情特殊精灵</strong><span>${spDone} / ${spCount}</span></div>
          <div class="scmp-prog-bar"><div class="scmp-prog-fill" style="width:${Math.round((spDone / Math.max(1, spCount)) * 100)}%;"></div></div>
        </div>
        <div class="scmp-prog-card">
          <div class="scmp-prog-top"><strong>⚔️ 主角战斗图</strong><span>${hfDone} / ${hfCount}</span></div>
          <div class="scmp-prog-bar"><div class="scmp-prog-fill" style="width:${Math.round((hfDone / Math.max(1, hfCount)) * 100)}%;"></div></div>
        </div>
        <div class="scmp-prog-card">
          <div class="scmp-prog-top"><strong>👾 怪物战斗图</strong><span>${monDone} / ${monCount}</span></div>
          <div class="scmp-prog-bar"><div class="scmp-prog-fill" style="width:${Math.round((monDone / Math.max(1, monCount)) * 100)}%;"></div></div>
        </div>
      </div>
    `;

    const subtabsHtml = `
      <div class="scmp-toolbar">
        <div class="scmp-subtabs">
          <button class="scmp-subtab ${state.charSub === 'walk' ? 'active' : ''}" data-charsub="walk" type="button">🚶 全部行走角色 (${walkChars.length})</button>
          <button class="scmp-subtab ${state.charSub === 'in-scene' ? 'active' : ''}" data-charsub="in-scene" type="button">📸 实机入景对比 (${heroScenes.length})</button>
          <button class="scmp-subtab ${state.charSub === 'battle' ? 'active' : ''}" data-charsub="battle" type="button">👾 战斗与特殊精灵 (${battleChars.length})</button>
        </div>
        <div class="scmp-pills">
          ${state.charSub === 'walk' ? `
            ${DIR_LABELS.map((d) => `<button class="scmp-pill ${state.charDirRow === d.row ? 'active' : ''}" data-dirrow="${d.row}" type="button">${esc(d.label)}</button>`).join('')}
            <button class="scmp-pill" data-toggle-play="1" type="button">${state.charPlaying ? '⏸ 暂停步态' : '▶ 播放步态'}</button>
            <button class="scmp-pill ${state.showRetro ? 'active' : ''}" data-toggle-retro="1" type="button">🕹️ 2006 原版</button>
          ` : state.charSub === 'in-scene' ? `
            <button class="scmp-pill ${state.heroSceneViewMode === 'slider' ? 'active' : ''}" data-hsview="slider" type="button">🔀 拖拽分屏</button>
            <button class="scmp-pill ${state.heroSceneViewMode === 'side-by-side' ? 'active' : ''}" data-hsview="side-by-side" type="button">◫ 左右并排</button>
            <button class="scmp-pill ${state.heroSceneViewMode === 'wall' ? 'active' : ''}" data-hsview="wall" type="button">🧱 全部一览</button>
          ` : `
            <input class="scmp-search" id="scmp-battle-search" type="search" placeholder="搜索怪物/精灵名称..." value="${esc(state.battleSearch)}" />
          `}
        </div>
      </div>
    `;

    if (state.charSub === 'in-scene') {
      return `
        ${progressStripHtml}
        ${subtabsHtml}
        <div class="scmp-controls">
          <div class="scmp-hint">说明：同机位实机截图对比，覆盖四主角（城镇/王宫/山洞）与 Stage B 全员城镇 NPC / 王室卫兵，直观检验新贴图 + NeoPixel 着色器的实际融合效果</div>
        </div>
        ${renderInteractiveStage(heroScenes, state.selectedHeroSceneId, state.heroSceneViewMode, {
          beforeLabel: '◀ 旧版角色 HD（改前）',
          afterLabel: 'NeoPixel 角色 HD（定稿） ▶',
        })}
      `;
    }

    if (state.charSub === 'walk') {
      const filters = [
        { id: 'all', label: `全部行走角色 (${walkChars.length})` },
        { id: 'done', label: `✅ 已定稿 NeoPixel (${walkDoneCount})` },
        { id: 'pending', label: `⏳ 待风格重绘 (${walkPendingCount})` },
        { id: 'hero', label: `👑 主角团 (${walkHeroes.length})` },
        { id: 'npc', label: `🏘️ 城镇 NPC (${walkNpcs.length})` },
      ];

      const filtered = walkChars.filter((c) => {
        if (state.charFilter === 'done') return c.status === 'done';
        if (state.charFilter === 'pending') return c.status !== 'done';
        if (state.charFilter === 'hero') return c.group === 'hero';
        if (state.charFilter === 'npc') return c.group === 'npc';
        return true;
      });

      const cardsHtml = filtered.map((c) => {
        const isDone = c.status === 'done';
        const dispW = 64;
        const dispH = 96;
        const beforeUrl = verUrl(c.before);
        const afterUrl = c.after ? verUrl(c.after) : '';
        const retroUrl = verUrl(c.retro);

        return `
          <div class="scmp-char-card ${isDone ? 'is-done' : ''}">
            <div class="scmp-char-head">
              <div>
                <div class="scmp-char-title">${esc(c.title)}</div>
                <div class="scmp-char-role">${esc(c.role)} · ${esc(c.spec)}</div>
              </div>
              <span class="scmp-status-pill ${isDone ? 'done' : 'pending'}">${isDone ? '✅ 风格定稿' : '⏳ 待风格重绘'}</span>
            </div>

            <div class="scmp-anim-stage">
              ${state.showRetro ? `
                <div class="scmp-anim-slot">
                  <div class="scmp-anim-lbl">2006 原版 (1×)</div>
                  <canvas class="scmp-anim-canvas" width="${dispW}" height="${dispH}" data-src="${esc(retroUrl)}" data-cols="${c.cols}" data-rows="${c.rows}"></canvas>
                </div>
              ` : ''}
              <div class="scmp-anim-slot">
                <div class="scmp-anim-lbl">${isDone ? '旧版 HD（改前）' : '当前旧版 HD（待升级）'}</div>
                <canvas class="scmp-anim-canvas" width="${dispW}" height="${dispH}" data-src="${esc(beforeUrl)}" data-cols="${c.cols}" data-rows="${c.rows}"></canvas>
              </div>
              ${isDone ? `
                <div class="scmp-anim-slot after">
                  <div class="scmp-anim-lbl">✨ NeoPixel HD（最新）</div>
                  <canvas class="scmp-anim-canvas" width="${dispW}" height="${dispH}" data-src="${esc(afterUrl)}" data-cols="${c.cols}" data-rows="${c.rows}"></canvas>
                </div>
              ` : `
                <div class="scmp-anim-slot placeholder">
                  <div style="font-size:1.3rem;margin-bottom:4px;">🎨</div>
                  <div>NeoPixel 待重绘</div>
                  <div style="font-size:0.72rem;margin-top:3px;color:#475569;">将按四主角定稿规范批量推进</div>
                </div>
              `}
            </div>

            <div class="scmp-char-note">${esc(c.note)}</div>

            <details class="scmp-sheet-details" ${c.group === 'hero' ? 'open' : ''}>
              <summary>🧩 完整行走原表对照（点击图片可放大）</summary>
              <div class="scmp-ts-pair">
                <div class="scmp-ts-pane">
                  <div class="lbl">${isDone ? '旧版 HD 原表' : '2006 原版 (1×)'}</div>
                  <img src="${esc(isDone ? beforeUrl : retroUrl)}" alt="${esc(c.id)} left" loading="lazy"
                    data-zoom-title="${esc(c.title)} · 完整行走原表"
                    data-zoom-before="${esc(isDone ? beforeUrl : retroUrl)}"
                    data-zoom-after="${esc(isDone ? afterUrl : beforeUrl)}"
                    data-zoom-blbl="${esc(isDone ? '旧版 HD 原表' : '2006 原版 (1×)')}"
                    data-zoom-albl="${esc(isDone ? 'NeoPixel HD 原表' : '当前旧版 HD (2×)')}" />
                </div>
                <div class="scmp-ts-pane" style="${isDone ? 'border-color:rgba(250,204,21,0.45);' : ''}">
                  <div class="lbl" style="${isDone ? 'color:#fde047;' : ''}">${isDone ? 'NeoPixel HD 原表' : '当前旧版 HD (2×)'}</div>
                  <img src="${esc(isDone ? afterUrl : beforeUrl)}" alt="${esc(c.id)} right" loading="lazy"
                    data-zoom-title="${esc(c.title)} · 完整行走原表"
                    data-zoom-before="${esc(isDone ? beforeUrl : retroUrl)}"
                    data-zoom-after="${esc(isDone ? afterUrl : beforeUrl)}"
                    data-zoom-blbl="${esc(isDone ? '旧版 HD 原表' : '2006 原版 (1×)')}"
                    data-zoom-albl="${esc(isDone ? 'NeoPixel HD 原表' : '当前旧版 HD (2×)')}" />
                </div>
              </div>
            </details>
          </div>
        `;
      }).join('');

      return `
        ${progressStripHtml}
        ${subtabsHtml}
        <div class="scmp-controls">
          <div class="scmp-pills">
            ${filters.map((f) => `<button class="scmp-pill ${state.charFilter === f.id ? 'active' : ''}" data-cfilter="${f.id}" type="button">${esc(f.label)}</button>`).join('')}
          </div>
          <div class="scmp-hint">说明：全部 ${walkDoneCount}/${walkChars.length} 位行走角色已同步实时步态动画对照，顶部可切换四方向朝向或叠加「🕹️ 2006 原版」三代同台比对</div>
        </div>
        <div class="scmp-char-grid">${cardsHtml}</div>
      `;
    }

    // Battle & Special sprites
    const bGroups = [
      { id: 'all', label: `全部 (${battleChars.length})` },
      { id: 'special', label: `✨ 剧情特殊精灵 (${spDone}/${spCount} ✅)` },
      { id: 'hero_fighter', label: `⚔️ 主角战斗图 (${hfCount})` },
      { id: 'monster', label: `👾 怪物战斗图 (${monCount})` },
    ];
    const q = state.battleSearch.trim().toLowerCase();
    const filteredBattle = battleChars.filter((c) => {
      if (state.battleGroup !== 'all' && c.group !== state.battleGroup) return false;
      if (q && !c.title.toLowerCase().includes(q) && !c.id.toLowerCase().includes(q)) return false;
      return true;
    });

    return `
      ${progressStripHtml}
      ${subtabsHtml}
      <div class="scmp-controls">
        <div class="scmp-pills">
          ${bGroups.map((g) => `<button class="scmp-pill ${state.battleGroup === g.id ? 'active' : ''}" data-bgroup="${g.id}" type="button">${esc(g.label)}</button>`).join('')}
        </div>
        <div class="scmp-hint">显示 ${filteredBattle.length} / ${battleChars.length} 项（7 件剧情特殊精灵已完成油画像素风格升级；战斗图展示 2006 原版 vs 首轮高清）</div>
      </div>
      <div class="scmp-battle-grid">
        ${filteredBattle.map((c) => {
          const isDone = c.status === 'done' && c.after;
          const leftUrl = verUrl(isDone ? c.before : c.retro);
          const rightUrl = verUrl(isDone ? c.after : c.before);
          const leftLbl = isDone ? '旧版 HD（改前）' : '2006 原版 (1×)';
          const rightLbl = isDone ? '✨ NeoPixel HD' : '当前旧版 HD (2×)';
          return `
            <div class="scmp-battle-card" style="${isDone ? 'border-color:rgba(250,204,21,0.45);' : ''}">
              <div class="scmp-char-head">
                <div>
                  <div class="scmp-prop-name" style="${isDone ? 'color:#fde68a;' : ''}">${esc(c.title)}</div>
                  <div class="scmp-prop-id">${esc(c.id)} · ${esc(c.spec)}</div>
                </div>
                <span class="scmp-status-pill ${isDone ? 'done' : 'pending'}">${isDone ? '✅ 风格定稿' : '⏳ 待风格化'}</span>
              </div>
              <div class="scmp-battle-pair">
                <div class="scmp-battle-pane">
                  <img src="${esc(leftUrl)}" alt="${esc(c.id)} before" loading="lazy"
                    data-zoom-title="${esc(c.title)}" data-zoom-before="${esc(leftUrl)}" data-zoom-after="${esc(rightUrl)}"
                    data-zoom-blbl="${esc(leftLbl)}" data-zoom-albl="${esc(rightLbl)}" />
                  <span>${esc(leftLbl)}</span>
                </div>
                <div class="scmp-battle-pane" style="${isDone ? 'border-color:rgba(250,204,21,0.5);' : ''}">
                  <img src="${esc(rightUrl)}" alt="${esc(c.id)} after" loading="lazy"
                    data-zoom-title="${esc(c.title)}" data-zoom-before="${esc(leftUrl)}" data-zoom-after="${esc(rightUrl)}"
                    data-zoom-blbl="${esc(leftLbl)}" data-zoom-albl="${esc(rightLbl)}" />
                  <span style="${isDone ? 'color:#fde047;font-weight:600;' : ''}">${esc(rightLbl)}</span>
                </div>
              </div>
            </div>
          `;
        }).join('')}
      </div>
    `;
  }

  function render() {
    if (!containerEl) return;
    stopAnimLoop();

    if (!data) {
      containerEl.innerHTML = `<div class="scmp-hero-bar"><h2>加载美术风格对比数据中...</h2></div>`;
      return;
    }

    const st = data.stats || {};
    const pureScenesCount = st.scenesCaptured ?? getPureScenes().length;
    const tilesetsCount = st.tilesetsDone ?? (data.tilesets || []).length;
    const propsCount = st.propsDone ?? (data.props || []).length;
    const walkDone = st.walkDone ?? (data.walkCharacters || []).filter((c) => c.status === 'done').length;
    const walkTotal = st.walkTotal ?? (data.walkCharacters || []).length;
    const spDone = st.specialDone ?? (data.battleCharacters || []).filter((c) => c.group === 'special' && c.status === 'done').length;
    const spTotal = st.specialTotal ?? (data.battleCharacters || []).filter((c) => c.group === 'special').length;
    const heroScenesCount = st.heroScenesCaptured ?? getHeroInScenes().length;
    const battleTotal = st.battleSpecialTotal ?? (data.battleCharacters || []).length;
    const allWalkAndSpecDone = walkTotal > 0 && walkDone === walkTotal && spDone === spTotal;

    const bodyHtml = state.domain === 'scenes' ? renderScenesSection() : renderCharactersSection();

    containerEl.innerHTML = `
      <div class="scmp-wrap">
        <div class="scmp-hero-bar">
          <div class="scmp-hero-top">
            <div>
              <h2>🎨 ${esc(data.title || 'NeoPixel 美术风格升级中心')}</h2>
              <p>${esc(data.summary || '')}</p>
            </div>
          </div>
          <div class="scmp-domain-tabs" role="tablist" aria-label="对标主频道">
            <button class="scmp-domain-btn ${state.domain === 'scenes' ? 'active' : ''}" data-domain="scenes" type="button">
              <div class="scmp-domain-head">
                <span class="scmp-domain-title">🏞️ 场景对比 · 老版 vs 新版</span>
                <span class="scmp-domain-badge done">✅ 已全量完成</span>
              </div>
              <div class="scmp-domain-sub">${pureScenesCount} 组实机场景对比 · ${tilesetsCount} 套核心瓦片原表 · ${propsCount} 件场景道具（覆盖全游戏 ${st.totalGameMaps || 82} 张地图）</div>
            </button>
            <button class="scmp-domain-btn ${state.domain === 'characters' ? 'active' : ''}" data-domain="characters" type="button">
              <div class="scmp-domain-head">
                <span class="scmp-domain-title">⚔️ 角色对比 · 老版 vs 新版</span>
                <span class="scmp-domain-badge ${allWalkAndSpecDone ? 'done' : 'wip'}">${allWalkAndSpecDone ? `✅ 全员 ${walkDone + spDone} 角色/剧情图定稿` : `🔥 行走图 ${walkDone}/${walkTotal} 定稿`}</span>
              </div>
              <div class="scmp-domain-sub">${walkTotal} 位主角/NPC 实时步态与原表 · ${heroScenesCount} 组实机入景对比 · ${battleTotal} 位剧情/战斗图鉴</div>
            </button>
          </div>
        </div>

        ${bodyHtml}
      </div>
    `;

    bindEvents();
    startAnimLoop();
  }

  function stepCurrentList(delta) {
    if (state.domain === 'scenes' && state.sceneSub === 'live') {
      const list = getFilteredScenes();
      if (list.length < 2) return;
      const idx = Math.max(0, list.findIndex((s) => s.sceneId === state.selectedSceneId));
      const next = (idx + delta + list.length) % list.length;
      state.selectedSceneId = list[next].sceneId;
      saveState();
      render();
    } else if (state.domain === 'characters' && state.charSub === 'in-scene') {
      const list = getHeroInScenes();
      if (list.length < 2) return;
      const idx = Math.max(0, list.findIndex((s) => s.sceneId === state.selectedHeroSceneId));
      const next = (idx + delta + list.length) % list.length;
      state.selectedHeroSceneId = list[next].sceneId;
      saveState();
      render();
    }
  }

  function bindEvents() {
    if (!containerEl) return;

    containerEl.querySelectorAll('[data-domain]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.domain = btn.dataset.domain;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-scenesub]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.sceneSub = btn.dataset.scenesub;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-sview]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.sceneViewMode = btn.dataset.sview;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-tsview]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.tilesetViewMode = btn.dataset.tsview;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-tsid]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.selectedTilesetId = btn.dataset.tsid;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-pgroup]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.propGroup = btn.dataset.pgroup;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-biome]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.sceneBiome = btn.dataset.biome;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-charsub]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.charSub = btn.dataset.charsub;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-hsview]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.heroSceneViewMode = btn.dataset.hsview;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-cfilter]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.charFilter = btn.dataset.cfilter;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-dirrow]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.charDirRow = parseInt(btn.dataset.dirrow, 10);
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-toggle-play]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.charPlaying = !state.charPlaying;
        drawAllAnimCanvases();
        btn.textContent = state.charPlaying ? '⏸ 暂停步态' : '▶ 播放步态';
      });
    });

    containerEl.querySelectorAll('[data-toggle-retro]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.showRetro = !state.showRetro;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-bgroup]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.battleGroup = btn.dataset.bgroup;
        saveState();
        render();
      });
    });

    const bSearch = containerEl.querySelector('#scmp-battle-search');
    if (bSearch) {
      bSearch.addEventListener('input', (e) => {
        state.battleSearch = e.target.value;
        const caret = e.target.selectionStart;
        render();
        const nextInput = containerEl.querySelector('#scmp-battle-search');
        if (nextInput) {
          nextInput.focus();
          try { nextInput.setSelectionRange(caret, caret); } catch (err) {}
        }
      });
    }

    containerEl.querySelectorAll('.scmp-thumb').forEach((btn) => {
      btn.addEventListener('click', () => {
        const sid = parseInt(btn.dataset.sid, 10);
        if (state.domain === 'scenes') state.selectedSceneId = sid;
        else state.selectedHeroSceneId = sid;
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-wall-sid]').forEach((card) => {
      card.addEventListener('click', () => {
        const sid = parseInt(card.dataset.wallSid, 10);
        if (state.domain === 'scenes') {
          state.selectedSceneId = sid;
          state.sceneViewMode = 'slider';
        } else {
          state.selectedHeroSceneId = sid;
          state.heroSceneViewMode = 'slider';
        }
        saveState();
        render();
      });
    });

    containerEl.querySelectorAll('[data-step]').forEach((btn) => {
      btn.addEventListener('click', () => {
        stepCurrentList(parseInt(btn.dataset.step, 10));
      });
    });

    containerEl.querySelectorAll('.scmp-preset').forEach((btn) => {
      btn.addEventListener('click', () => {
        const box = containerEl.querySelector('#scmp-slider-box');
        if (box) applySliderPosition(box, parseFloat(btn.dataset.pct));
      });
    });

    containerEl.querySelectorAll('[data-zoom-title]').forEach((img) => {
      img.addEventListener('click', () => {
        openZoomModal(
          img.dataset.zoomTitle,
          img.dataset.zoomBefore,
          img.dataset.zoomAfter,
          img.dataset.zoomBlbl || '旧版 HD',
          img.dataset.zoomAlbl || 'NeoPixel HD',
        );
      });
    });

    bindSlider(containerEl.querySelector('#scmp-slider-box'));
  }

  function attachKeyHandler() {
    if (keyHandlerBound) return;
    keyHandlerBound = (e) => {
      if (!containerEl || !containerEl.classList.contains('active')) return;
      if (e.target && (e.target.tagName === 'INPUT' || e.target.tagName === 'TEXTAREA')) return;
      if (e.key === 'ArrowLeft') stepCurrentList(-1);
      else if (e.key === 'ArrowRight') stepCurrentList(1);
    };
    window.addEventListener('keydown', keyHandlerBound);
  }

  function detachKeyHandler() {
    if (keyHandlerBound) {
      window.removeEventListener('keydown', keyHandlerBound);
      keyHandlerBound = null;
    }
  }

  async function mount(el, ctx) {
    containerEl = el;
    hostCtx = ctx || hostCtx;
    loadSavedState();
    attachKeyHandler();
    if (!data && !loading) {
      loading = true;
      render();
      try {
        const resp = await fetch(`data/style_compare.json?t=${Date.now()}`);
        data = await resp.json();
      } catch (err) {
        containerEl.innerHTML = `<div class="scmp-hero-bar"><h2>无法加载风格对标数据：${esc(err && err.message || err)}</h2></div>`;
        loading = false;
        return;
      }
      loading = false;
    }
    render();
  }

  function unmount() {
    stopAnimLoop();
    detachKeyHandler();
  }

  window.RCStyleCompare = { mount, unmount };
})();
