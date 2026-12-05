/* HD-2D 97-Asset Review Workbench Module for Rainbow Castle Remake Studio */
(function () {
  'use strict';

  const STORAGE_KEY = 'rc_studio_hd2d_reviews_v2';
  const DIR_LABELS = ['↑背面', '→朝右', '↓正面', '←朝左'];

  const imgCache = new Map();
  let animTimer = null;
  let animTick = 0;
  const walkAnimators = [];

  let containerEl = null;
  let data = null;
  let loading = false;
  let inited = false;
  let oaDb = null;
  let oaComments = null;
  let hooks = null;
  let dbSubscribed = false;
  let canSendAgent = 'off';
  let dispatchBusy = false;

  const state = {
    cat: 'all',
    mode: 'sbs', // sbs | stab_ab | slider | sheet
    zoom: 'auto',
    bg: 'hd2d-bg-checker',
    qaFilter: 'all',
    search: '',
    reviews: readLocalReviews(),
    walkDir: {},
  };

  function readLocalReviews() {
    try {
      return JSON.parse(localStorage.getItem(STORAGE_KEY) || '{}');
    } catch {
      return {};
    }
  }

  function writeLocalReviews(obj) {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(obj));
    } catch {}
  }

  function esc(str) {
    return String(str == null ? '' : str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function toast(msg) {
    if (hooks && typeof hooks.showToast === 'function') {
      hooks.showToast(msg);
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

  function startAnimLoop() {
    if (animTimer) return;
    animTimer = setInterval(() => {
      animTick++;
      for (const a of walkAnimators) {
        if (!a.origIm || !a.hdIm) continue;
        const origCols = a.item.cols || 2;
        const origSeq = origCols === 3 ? [0, 1, 2, 1] : [0, 1];
        const origCol = origSeq[animTick % origSeq.length];
        const row = state.walkDir[a.item.id] ?? 2;
        const fw = a.item.frameW;
        const fh = a.item.frameH;
        const ls = a.leftScale || 1;
        const hdCols = Math.max(1, Math.round(a.hdIm.naturalWidth / (fw * 2)));
        const hdSeq = hdCols === 4 ? [2, 0, 3, 0] : (hdCols === 3 ? [0, 1, 2, 1] : [0, 1]);
        const hdCol = hdSeq[animTick % hdSeq.length];

        a.cOrig.clearRect(0, 0, a.dispW, a.dispH);
        a.cOrig.drawImage(a.origIm, origCol * fw * ls, row * fh * ls, fw * ls, fh * ls, 0, 0, a.dispW, a.dispH);

        a.cHd.clearRect(0, 0, a.dispW, a.dispH);
        a.cHd.drawImage(a.hdIm, hdCol * fw * 2, row * fh * 2, fw * 2, fh * 2, 0, 0, a.dispW, a.dispH);
      }
    }, 240);
  }

  function stopAnimLoop() {
    if (animTimer) {
      clearInterval(animTimer);
      animTimer = null;
    }
  }

  async function ensureRuntime() {
    const oa = window.openArtifact || null;
    if (!oa || typeof oa.use !== 'function') return;
    if (!oaDb) {
      try { oaDb = await oa.use('db'); } catch { oaDb = null; }
    }
    if (!oaComments) {
      try { oaComments = await oa.use('comments'); } catch { oaComments = null; }
    }
    if (oaComments && typeof oaComments.canSendToAgent === 'function') {
      try { canSendAgent = await oaComments.canSendToAgent(); } catch { canSendAgent = 'off'; }
    }
    if (oaComments && typeof oaComments.onSendToAgent === 'function' && !ensureRuntime._hooked) {
      ensureRuntime._hooked = true;
      try {
        oaComments.onSendToAgent(() => {
          if (!data) return;
          const flagged = data.items
            .filter((it) => state.reviews[it.id]?.status === 'flagged')
            .map((it) => ({ id: it.id, name: it.name, sourceFile: it.sourceFile, note: state.reviews[it.id]?.note || '' }));
          if (!flagged.length) return;
          const note = JSON.stringify({ engine: 'auto-pipeline', source: 'rainbow-castle-studio', flagged: flagged.slice(0, 12) });
          return note.length <= 1800 ? { handoffNote: note } : undefined;
        });
      } catch {}
    }
    if (oaDb && !dbSubscribed) {
      dbSubscribed = true;
      try {
        oaDb.collection('hd2d_reviews').onSnapshot((snap) => {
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
            updateSummary();
            syncCardVisuals();
          }
        });
      } catch (e) {
        console.warn('hd2d_reviews snapshot note:', e);
      }
    }
  }

  async function persistReview(item, rev) {
    state.reviews[item.id] = rev;
    writeLocalReviews(state.reviews);
    updateSummary();
    if (oaDb) {
      try {
        const col = oaDb.collection('hd2d_reviews');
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
        console.warn('hd2d_reviews write note:', e);
      }
    }
  }

  async function dispatchToCindy(itemsToFix, customTitle) {
    if (dispatchBusy) return;
    dispatchBusy = true;
    const submitBtn = containerEl ? containerEl.querySelector('#hd2d-submit-cindy') : null;
    const prevTxt = submitBtn ? submitBtn.textContent : '';
    if (submitBtn) {
      submitBtn.disabled = true;
      submitBtn.textContent = '⏳ 正在唤醒 Cindy...';
    }
    try {
      const lines = [
        `【HD-2D 全自动直连微调指令 · ${customTitle}】`,
        ...itemsToFix.map((x) => `- ${x.id}（${x.name}，${x.sourceFile}）：${x.note || '请按全自动直连流水线（先判物→直连重画→防崩脸去重影锁格→帧间防抖）重新优化'}`),
        '',
        '请按 AGENTS.md 约定走全自动直连流水线（不绕 Mivo Canvas）：先判物定策略 → 直连出图 → 防崩脸/去重影像素锁格（行走动画同步帧间防抖）→ 同步热刷新「彩虹城堡重制工坊」HD-2D 资产验收页。',
      ];
      const text = lines.join('\n');

      if (oaDb) {
        try {
          await oaDb.collection('hd2d_tweak_requests').add({
            title: customTitle,
            engine: 'auto-pipeline',
            items: itemsToFix,
            promptText: text,
            status: 'pending',
            createdAt: Date.now(),
          });
        } catch (e) {
          console.warn('hd2d_tweak_requests write:', e);
        }
      }

      let sent = false;
      let errMsg = '';
      if (oaComments && typeof oaComments.sendToAgent === 'function') {
        try {
          const label = itemsToFix.length === 1 ? `${itemsToFix[0].name} (${itemsToFix[0].id})` : customTitle;
          const detail = itemsToFix.map((x) => x.id).join(', ').slice(0, 120);
          const anchor = {
            tab: 'hd2d',
            kind: itemsToFix.length === 1 ? 'asset' : 'batch',
            itemIds: itemsToFix.map((x) => x.id),
            engine: 'auto-pipeline',
          };
          let handoffNote = JSON.stringify({ engine: 'auto-pipeline', source: 'rainbow-castle-studio', items: itemsToFix.slice(0, 15) });
          if (handoffNote.length > 1800) {
            handoffNote = JSON.stringify({ engine: 'auto-pipeline', source: 'rainbow-castle-studio', itemIds: itemsToFix.map((x) => x.id) });
          }
          const res = await oaComments.sendToAgent({ text, label, detail, anchor, handoffNote });
          if (res && (res.threadId || res.status)) sent = true;
        } catch (e) {
          errMsg = e?.message || String(e);
          console.warn('comments.sendToAgent error:', e);
        }
      }

      if (sent) {
        toast(`⚡ 已直连触发 Cindy（${itemsToFix.length} 项），将自动跑完判物→重画→锁格→防抖并热刷新工坊！`);
        return;
      }

      try { await navigator.clipboard.writeText(text); } catch {}
      if (oaComments) {
        toast(`已写入工坊数据库（${errMsg || '可点击顶部评论 Send to Cindy'}），同时已复制清单备用`);
      } else {
        toast(`已复制 ${itemsToFix.length} 项微调清单，粘贴给 Cindy 即可触发改进`);
      }
    } finally {
      dispatchBusy = false;
      if (submitBtn) {
        submitBtn.disabled = false;
        submitBtn.textContent = prevTxt;
      }
    }
  }

  function calcDisplaySize(item, isModal) {
    const maxW = isModal ? Math.min(window.innerWidth - 110, 780) : (item.kind === 'tileset' ? Math.min(window.innerWidth - 110, 920) : 132);
    const maxH = isModal ? Math.min(window.innerHeight - 280, 560) : (item.kind === 'tileset' ? 500 : 142);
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
    box.className = 'hd2d-slider';
    box.style.width = `${w}px`;
    box.style.height = `${h}px`;
    box.innerHTML = `
      <img class="base-hd" src="${esc(item.hd)}" style="width:${w}px;height:${h}px" draggable="false" />
      <div class="hd2d-slider-overlay" style="width:50%">
        <img class="over-orig" src="${esc(item.orig)}" style="width:${w}px;height:${h}px" draggable="false" />
      </div>
      <div class="hd2d-slider-handle" style="left:50%">⇄</div>
      <span class="hd2d-slider-tag l">原版 1x</span>
      <span class="hd2d-slider-tag r">HD 2x</span>
    `;
    const overlay = box.querySelector('.hd2d-slider-overlay');
    const handle = box.querySelector('.hd2d-slider-handle');
    let dragging = false;
    const setPos = (clientX) => {
      const r = box.getBoundingClientRect();
      const pct = Math.max(0, Math.min(100, ((clientX - r.left) / r.width) * 100));
      overlay.style.width = `${pct}%`;
      handle.style.left = `${pct}%`;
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

  function renderWalkStage(stage, item, compareRaw) {
    const scale = state.zoom === 'auto' ? 3 : Number(state.zoom);
    const dispW = item.frameW * 2 * scale;
    const dispH = item.frameH * 2 * scale;
    const useRaw = compareRaw && item.hdRaw;
    const leftSrc = useRaw ? item.hdRaw : item.orig;
    const leftScale = useRaw ? 2 : 1;
    const leftLabel = useRaw ? 'HD 防抖前' : `原版 ${item.frameW}×${item.frameH}`;
    const rightLabel = useRaw ? 'HD 防抖后' : `HD 防抖 ${item.frameW * 2}×${item.frameH * 2}`;

    const sbs = document.createElement('div');
    sbs.className = 'hd2d-sbs';
    sbs.innerHTML = `
      <div class="hd2d-sbs-col">
        <canvas class="c-orig" width="${dispW}" height="${dispH}"></canvas>
        <span class="hd2d-lbl">${esc(leftLabel)}</span>
      </div>
      <div class="hd2d-divider"></div>
      <div class="hd2d-sbs-col">
        <canvas class="c-hd" width="${dispW}" height="${dispH}"></canvas>
        <span class="hd2d-lbl hd">${esc(rightLabel)}</span>
      </div>
    `;
    stage.appendChild(sbs);

    const cOrig = sbs.querySelector('.c-orig').getContext('2d');
    const cHd = sbs.querySelector('.c-hd').getContext('2d');
    cOrig.imageSmoothingEnabled = false;
    cHd.imageSmoothingEnabled = false;

    const entry = { item, cOrig, cHd, dispW, dispH, leftScale, origIm: null, hdIm: null };
    Promise.all([loadImg(leftSrc), loadImg(item.hd)]).then(([o, h]) => {
      entry.origIm = o;
      entry.hdIm = h;
    });
    walkAnimators.push(entry);
  }

  function openDetailModal(item) {
    if (!hooks || typeof hooks.openModal !== 'function') return;
    let modalMode = 'slider';
    const sub = `${item.sourceFile} · ${item.w}×${item.h} → ${item.hdW}×${item.hdH} · ${item.note}`;
    hooks.openModal(
      `${item.name} (${item.id})`,
      `
        <div style="display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:8px;margin-bottom:10px;">
          <span style="font-size:0.82rem;color:var(--rc-text-sub);">${esc(sub)}</span>
          <div class="hd2d-seg" id="hd2d-mm-seg">
            <button data-mm="slider" class="active" type="button">卷帘拖动</button>
            <button data-mm="sbs" type="button">并排大图</button>
          </div>
        </div>
        <div class="${state.bg}"><div class="hd2d-modal-stage" id="hd2d-mm-stage"></div></div>
      `,
      (body) => {
        const renderStage = () => {
          const st = body.querySelector('#hd2d-mm-stage');
          st.innerHTML = '';
          const sz = calcDisplaySize(item, true);
          if (modalMode === 'slider') {
            st.appendChild(createSliderEl(item, sz.w, sz.h));
          } else {
            const w = Math.round(sz.w * 0.72);
            const h = Math.round(sz.h * 0.72);
            st.innerHTML = `
              <div class="hd2d-sbs" style="flex-wrap:wrap;">
                <div class="hd2d-sbs-col"><img src="${esc(item.orig)}" style="width:${w}px;height:${h}px" /><span class="hd2d-lbl">原版 ${item.w}×${item.h}</span></div>
                <div class="hd2d-sbs-col"><img src="${esc(item.hd)}" style="width:${w}px;height:${h}px" /><span class="hd2d-lbl hd">HD ${item.hdW}×${item.hdH}</span></div>
              </div>
            `;
          }
        };
        body.querySelectorAll('#hd2d-mm-seg button').forEach((b) => {
          b.addEventListener('click', () => {
            modalMode = b.dataset.mm;
            body.querySelectorAll('#hd2d-mm-seg button').forEach((x) => x.classList.toggle('active', x === b));
            renderStage();
          });
        });
        renderStage();
      }
    );
  }

  function getFilteredItems() {
    if (!data) return [];
    const q = state.search.trim().toLowerCase();
    return data.items.filter((it) => {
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

  function updateSummary() {
    if (!containerEl || !data) return;
    const el = containerEl.querySelector('#hd2d-summary');
    if (!el) return;
    const total = data.items.length;
    let approved = 0;
    let flagged = 0;
    for (const it of data.items) {
      const r = state.reviews[it.id];
      if (r?.status === 'approved') approved++;
      else if (r?.status === 'flagged') flagged++;
    }
    el.innerHTML = `共 <b>${total}</b> 项 · 已通过 <b class="g">${approved}</b> · 需微调 <b class="r">${flagged}</b> · 未标 <b>${total - approved - flagged}</b>`;
  }

  function syncCardVisuals() {
    if (!containerEl) return;
    containerEl.querySelectorAll('.hd2d-card[data-id]').forEach((card) => {
      const id = card.dataset.id;
      const rev = state.reviews[id] || {};
      card.classList.toggle('approved', rev.status === 'approved');
      card.classList.toggle('flagged', rev.status === 'flagged');
      const okB = card.querySelector('.hd2d-rev-btn.ok');
      const badB = card.querySelector('.hd2d-rev-btn.bad');
      const inp = card.querySelector('.hd2d-note');
      if (okB) okB.classList.toggle('active', rev.status === 'approved');
      if (badB) badB.classList.toggle('active', rev.status === 'flagged');
      if (inp && document.activeElement !== inp && inp.value !== (rev.note || '')) inp.value = rev.note || '';
    });
  }

  function renderTabs() {
    if (!containerEl || !data) return;
    const el = containerEl.querySelector('#hd2d-cat-tabs');
    if (!el) return;
    el.innerHTML = '';
    for (const c of data.categories) {
      const cnt = c.key === 'all' ? data.items.length : data.items.filter((x) => x.category === c.key).length;
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'hd2d-cat-btn' + (state.cat === c.key ? ' active' : '');
      btn.innerHTML = `${c.icon} ${esc(c.label)}<span class="cnt">${cnt}</span>`;
      btn.addEventListener('click', () => {
        state.cat = c.key;
        renderTabs();
        renderGrid();
      });
      el.appendChild(btn);
    }
  }

  function renderGrid() {
    if (!containerEl || !data) return;
    walkAnimators.length = 0;
    const grid = containerEl.querySelector('#hd2d-grid');
    if (!grid) return;
    grid.innerHTML = '';

    const items = getFilteredItems();
    if (!items.length) {
      grid.innerHTML = '<div style="grid-column:1/-1;text-align:center;color:var(--rc-text-sub);padding:42px 0;">没有匹配的资产项</div>';
      return;
    }

    const catLabel = Object.fromEntries(data.categories.map((c) => [c.key, c.label]));

    for (const item of items) {
      const rev = state.reviews[item.id] || {};
      const card = document.createElement('article');
      card.dataset.id = item.id;
      card.className = 'hd2d-card' +
        (item.kind === 'tileset' ? ' is-map' : '') +
        (rev.status === 'approved' ? ' approved' : '') +
        (rev.status === 'flagged' ? ' flagged' : '');

      const head = document.createElement('div');
      head.className = 'hd2d-card-head';
      head.innerHTML = `
        <div class="hd2d-card-title">
          <span class="hd2d-cat-tag">${esc(catLabel[item.category] || item.category)}</span>
          <span class="nm" title="${esc(item.name)}">${esc(item.name)}</span>
        </div>
        <span class="hd2d-dim">${item.w}×${item.h} → ${item.hdW}×${item.hdH}</span>
      `;
      card.appendChild(head);

      const stage = document.createElement('div');
      stage.className = 'hd2d-stage';
      stage.addEventListener('click', () => openDetailModal(item));

      if (item.kind === 'walk' && state.mode !== 'sheet') {
        if (state.mode === 'slider') {
          const sz = calcDisplaySize(item, false);
          stage.appendChild(createSliderEl(item, sz.w, sz.h));
        } else {
          renderWalkStage(stage, item, state.mode === 'stab_ab');
        }
      } else if (item.kind === 'tileset' || state.mode === 'slider') {
        const sz = calcDisplaySize(item, false);
        if (item.kind === 'tileset' && state.mode !== 'slider') {
          const s = Math.min(400 / item.hdW, 440 / item.hdH, state.zoom === 'auto' ? 2 : Number(state.zoom));
          const w = Math.round(item.hdW * s);
          const h = Math.round(item.hdH * s);
          stage.innerHTML = `
            <div class="hd2d-sbs" style="flex-wrap:wrap;">
              <div class="hd2d-sbs-col"><img src="${esc(item.orig)}" style="width:${w}px;height:${h}px" loading="lazy" /><span class="hd2d-lbl">原版 ${item.w}×${item.h}</span></div>
              <div class="hd2d-sbs-col"><img src="${esc(item.hd)}" style="width:${w}px;height:${h}px" loading="lazy" /><span class="hd2d-lbl hd">HD ${item.hdW}×${item.hdH}</span></div>
            </div>
          `;
        } else {
          stage.appendChild(createSliderEl(item, sz.w, sz.h));
        }
      } else {
        const sz = calcDisplaySize(item, false);
        stage.innerHTML = `
          <div class="hd2d-sbs">
            <div class="hd2d-sbs-col">
              <img src="${esc(item.orig)}" style="width:${sz.w}px;height:${sz.h}px" loading="lazy" />
              <span class="hd2d-lbl">原版 1x</span>
            </div>
            <div class="hd2d-divider"></div>
            <div class="hd2d-sbs-col">
              <img src="${esc(item.hd)}" style="width:${sz.w}px;height:${sz.h}px" loading="lazy" />
              <span class="hd2d-lbl hd">HD 2x</span>
            </div>
          </div>
        `;
      }
      card.appendChild(stage);

      if (item.kind === 'walk' && (state.mode === 'sbs' || state.mode === 'stab_ab')) {
        const wc = document.createElement('div');
        wc.className = 'hd2d-walk-bar';
        const curDir = state.walkDir[item.id] ?? 2;
        DIR_LABELS.forEach((lbl, idx) => {
          const b = document.createElement('button');
          b.type = 'button';
          b.className = 'hd2d-dir-btn' + (curDir === idx ? ' active' : '');
          b.textContent = lbl;
          b.addEventListener('click', (e) => {
            e.stopPropagation();
            state.walkDir[item.id] = idx;
            wc.querySelectorAll('.hd2d-dir-btn').forEach((x, i) => x.classList.toggle('active', i === idx));
          });
          wc.appendChild(b);
        });
        card.appendChild(wc);
      }

      const foot = document.createElement('div');
      foot.className = 'hd2d-card-foot';
      const silTxt = item.silhouette != null ? `轮廓 ${(item.silhouette * 100).toFixed(1)}%` : '';
      const cmTxt = item.colorMatch != null ? ` · 色配 ${(item.colorMatch * 100).toFixed(0)}%` : '';
      foot.innerHTML = `
        <div class="hd2d-metrics">
          <span class="hd2d-qa ${item.qaPass ? 'ok' : 'soft'}">${esc(item.note)}</span>
          <span>${esc(silTxt + cmTxt)}</span>
        </div>
        <div class="hd2d-rev-row">
          <button class="hd2d-rev-btn ok ${rev.status === 'approved' ? 'active' : ''}" type="button">✓ 通过</button>
          <button class="hd2d-rev-btn bad ${rev.status === 'flagged' ? 'active' : ''}" type="button">✎ 微调</button>
          <input class="hd2d-note" placeholder="写修改意见（如：眼睛再亮一点）..." value="${esc(rev.note || '')}" />
          <button class="hd2d-rev-btn send-one" type="button" title="立刻走全自动直连流水线改进此项">⚡改</button>
        </div>
      `;

      const okBtn = foot.querySelector('.hd2d-rev-btn.ok');
      const badBtn = foot.querySelector('.hd2d-rev-btn.bad');
      const sendOneBtn = foot.querySelector('.hd2d-rev-btn.send-one');
      const noteIn = foot.querySelector('.hd2d-note');

      const toggleStatus = (newStatus) => {
        const cur = { ...(state.reviews[item.id] || {}) };
        cur.status = cur.status === newStatus ? null : newStatus;
        persistReview(item, cur);
        card.classList.toggle('approved', cur.status === 'approved');
        card.classList.toggle('flagged', cur.status === 'flagged');
        okBtn.classList.toggle('active', cur.status === 'approved');
        badBtn.classList.toggle('active', cur.status === 'flagged');
      };
      okBtn.addEventListener('click', () => toggleStatus('approved'));
      badBtn.addEventListener('click', () => toggleStatus('flagged'));

      let noteTimer = null;
      noteIn.addEventListener('input', () => {
        const cur = { ...(state.reviews[item.id] || {}) };
        cur.note = noteIn.value;
        if (noteIn.value.trim() && !cur.status) {
          cur.status = 'flagged';
          card.classList.add('flagged');
          badBtn.classList.add('active');
        }
        state.reviews[item.id] = cur;
        clearTimeout(noteTimer);
        noteTimer = setTimeout(() => persistReview(item, cur), 400);
      });

      sendOneBtn.addEventListener('click', async () => {
        const cur = { ...(state.reviews[item.id] || {}), status: 'flagged', note: noteIn.value.trim() };
        await persistReview(item, cur);
        card.classList.add('flagged');
        badBtn.classList.add('active');
        await dispatchToCindy([{ id: item.id, name: item.name, sourceFile: item.sourceFile, note: cur.note }], item.name);
      });

      card.appendChild(foot);
      grid.appendChild(card);
    }
  }

  function renderShell() {
    if (!containerEl || !data) return;
    const total = data.items.length;
    const walkCnt = data.items.filter((x) => x.kind === 'walk').length;
    const battleCnt = data.items.filter((x) => x.category === 'monsters' || x.category === 'hero_fighters').length;
    const envCnt = data.items.filter((x) => x.category === 'maps' || x.category === 'props' || x.category === 'specials').length;
    const sils = data.items.map((x) => x.silhouette).filter((v) => typeof v === 'number');
    const avgSil = sils.length ? (sils.reduce((a, b) => a + b, 0) / sils.length * 100).toFixed(1) : '99.0';
    const cindyBadge = canSendAgent === 'available'
      ? '⚡ 已直连 Cindy · 免复制触发'
      : (oaDb || oaComments ? '⚡ Open Artifact 已同步' : '本地离线模式');

    containerEl.innerHTML = `
      <div class="hd2d-wrap ${state.bg}" id="hd2d-root">
        <div class="hd2d-hero">
          <div class="hd2d-hero-top">
            <div class="hd2d-hero-title">
              <span>💎 HD-2D 全资产验收工作台</span>
              <span class="hd2d-pill hd2d-pill-gold">${total} / ${total} 完成</span>
              <span class="hd2d-pill hd2d-pill-cindy" id="hd2d-cindy-badge">${esc(cindyBadge)}</span>
            </div>
          </div>
          <div class="hd2d-tip">
            ⚡ <strong>全自动直连闭环：</strong>在任意资产卡片写下修改意见直接点 <strong>⚡改</strong>，或标多个「✎ 微调」后点底部 <strong>⚡ 提交微调给 Cindy（全自动流水线）</strong>，Cindy 会直接执行「先判物 → 重画 → 防崩脸去重影锁格 → 帧间防抖」并自动热刷新本工坊。
          </div>
          <div class="hd2d-stats">
            <span class="hd2d-stat">全游戏资产 <b>${total} 项</b></span>
            <span class="hd2d-stat">防抖行走动画 <b>${walkCnt} 套</b></span>
            <span class="hd2d-stat">战斗立绘 <b>${battleCnt} 张</b></span>
            <span class="hd2d-stat">地图·道具·特殊 <b>${envCnt} 项</b></span>
            <span class="hd2d-stat">平均轮廓保真 <b>${avgSil}%</b></span>
          </div>
        </div>

        <div class="hd2d-controls">
          <div class="hd2d-cat-tabs" id="hd2d-cat-tabs"></div>
          <div class="hd2d-toolbar">
            <div class="hd2d-group">
              <div class="hd2d-seg" id="hd2d-mode-seg">
                <button data-mode="sbs" class="${state.mode === 'sbs' ? 'active' : ''}" type="button">原版 vs HD</button>
                <button data-mode="stab_ab" class="${state.mode === 'stab_ab' ? 'active' : ''}" type="button">防抖前后 A/B</button>
                <button data-mode="slider" class="${state.mode === 'slider' ? 'active' : ''}" type="button">卷帘拖动</button>
                <button data-mode="sheet" class="${state.mode === 'sheet' ? 'active' : ''}" type="button">行走整表</button>
              </div>
              <div class="hd2d-seg" id="hd2d-zoom-seg">
                <button data-zoom="auto" class="${state.zoom === 'auto' ? 'active' : ''}" type="button">自适应</button>
                <button data-zoom="2" class="${state.zoom === '2' ? 'active' : ''}" type="button">2x</button>
                <button data-zoom="3" class="${state.zoom === '3' ? 'active' : ''}" type="button">3x</button>
                <button data-zoom="4" class="${state.zoom === '4' ? 'active' : ''}" type="button">4x</button>
              </div>
              <div class="hd2d-seg" id="hd2d-bg-seg">
                <button data-bg="hd2d-bg-checker" class="${state.bg === 'hd2d-bg-checker' ? 'active' : ''}" type="button">棋盘格</button>
                <button data-bg="hd2d-bg-dark" class="${state.bg === 'hd2d-bg-dark' ? 'active' : ''}" type="button">暗夜</button>
                <button data-bg="hd2d-bg-grass" class="${state.bg === 'hd2d-bg-grass' ? 'active' : ''}" type="button">草地</button>
                <button data-bg="hd2d-bg-light" class="${state.bg === 'hd2d-bg-light' ? 'active' : ''}" type="button">浅灰</button>
              </div>
            </div>
            <div class="hd2d-group">
              <select class="hd2d-select" id="hd2d-qa-filter">
                <option value="all">全部状态</option>
                <option value="unreviewed">未审阅</option>
                <option value="approved">已标记通过</option>
                <option value="flagged">已标记需微调</option>
                <option value="check">QA 建议复查</option>
              </select>
              <input class="hd2d-input" id="hd2d-search" placeholder="搜索角色/怪物/道具..." value="${esc(state.search)}" />
            </div>
          </div>
        </div>

        <div class="hd2d-grid" id="hd2d-grid"></div>

        <div class="hd2d-bottom-bar">
          <div class="hd2d-summary" id="hd2d-summary">统计中...</div>
          <div class="hd2d-group">
            <button class="rc-btn rc-btn-sm" id="hd2d-approve-visible" type="button">当前分类全标通过</button>
            <button class="rc-btn rc-btn-sm" id="hd2d-copy-report" type="button">📋 复制清单</button>
            <button class="hd2d-btn-cindy" id="hd2d-submit-cindy" type="button">⚡ 提交微调给 Cindy（全自动流水线）</button>
          </div>
        </div>
      </div>
    `;

    const rootEl = containerEl.querySelector('#hd2d-root');

    containerEl.querySelectorAll('#hd2d-mode-seg button').forEach((b) => {
      b.addEventListener('click', () => {
        state.mode = b.dataset.mode;
        containerEl.querySelectorAll('#hd2d-mode-seg button').forEach((x) => x.classList.toggle('active', x === b));
        renderGrid();
      });
    });

    containerEl.querySelectorAll('#hd2d-zoom-seg button').forEach((b) => {
      b.addEventListener('click', () => {
        state.zoom = b.dataset.zoom;
        containerEl.querySelectorAll('#hd2d-zoom-seg button').forEach((x) => x.classList.toggle('active', x === b));
        renderGrid();
      });
    });

    containerEl.querySelectorAll('#hd2d-bg-seg button').forEach((b) => {
      b.addEventListener('click', () => {
        rootEl.classList.remove(state.bg);
        state.bg = b.dataset.bg;
        rootEl.classList.add(state.bg);
        containerEl.querySelectorAll('#hd2d-bg-seg button').forEach((x) => x.classList.toggle('active', x === b));
      });
    });

    const qaSel = containerEl.querySelector('#hd2d-qa-filter');
    qaSel.value = state.qaFilter;
    qaSel.addEventListener('change', () => {
      state.qaFilter = qaSel.value;
      renderGrid();
    });

    const searchIn = containerEl.querySelector('#hd2d-search');
    searchIn.addEventListener('input', () => {
      state.search = searchIn.value;
      renderGrid();
    });

    containerEl.querySelector('#hd2d-approve-visible').addEventListener('click', async () => {
      for (const it of getFilteredItems()) {
        const cur = { ...(state.reviews[it.id] || {}) };
        if (cur.status !== 'flagged') {
          cur.status = 'approved';
          await persistReview(it, cur);
        }
      }
      syncCardVisuals();
      toast('已将当前显示项全部标记为通过');
    });

    containerEl.querySelector('#hd2d-copy-report').addEventListener('click', async () => {
      const flagged = [];
      let approvedCnt = 0;
      for (const it of data.items) {
        const r = state.reviews[it.id];
        if (r?.status === 'approved') approvedCnt++;
        if (r?.status === 'flagged') flagged.push(`- ${it.id}（${it.name}）：${r.note?.trim() || '需要重画/微调'}`);
      }
      const lines = [
        '【《彩虹城堡1》HD-2D 全资产验收反馈】',
        `- 总资产：${data.items.length} 项｜已标记通过：${approvedCnt} 项｜需微调：${flagged.length} 项`,
        flagged.length
          ? '\n需要微调的资产（请走全自动直连流水线改进并热刷新工坊）：\n' + flagged.join('\n')
          : '\n✅ 全部确认无误，可以直接将这 97 项 HD 资产发布入库到 Unity 工程！',
      ];
      try {
        await navigator.clipboard.writeText(lines.join('\n'));
        toast('已复制验收清单');
      } catch {
        prompt('请复制以下验收清单：', lines.join('\n'));
      }
    });

    containerEl.querySelector('#hd2d-submit-cindy').addEventListener('click', async () => {
      const flagged = [];
      for (const it of data.items) {
        const r = state.reviews[it.id];
        if (r?.status === 'flagged') {
          flagged.push({ id: it.id, name: it.name, sourceFile: it.sourceFile, note: r.note?.trim() || '需要重画/微调' });
        }
      }
      if (!flagged.length) {
        await dispatchToCindy(
          [{ id: 'ALL_97', name: '全部 97 项资产', sourceFile: 'art-hd/full/', note: '全部确认通过，请一键入库 Unity Resources/HD 并进 Play 模式截图验收！' }],
          '全部通过·入库Unity'
        );
        return;
      }
      await dispatchToCindy(flagged, `批量微调 ${flagged.length} 项`);
    });

    renderTabs();
    renderGrid();
    updateSummary();
  }

  async function mount(el, opts) {
    containerEl = el;
    hooks = opts || {};
    await ensureRuntime();
    if (!data && !loading) {
      loading = true;
      containerEl.innerHTML = '<div class="rc-card" style="text-align:center;padding:36px;">正在加载 97 项 HD-2D 资产对比数据...</div>';
      try {
        const res = await fetch('data/hd2d_review.json');
        data = await res.json();
      } catch (e) {
        loading = false;
        containerEl.innerHTML = '<div class="rc-card" style="text-align:center;padding:36px;color:#ef4444;">加载 HD-2D 验收数据失败，请运行 node tools/build_review_web.mjs 重新同步。</div>';
        return;
      }
      loading = false;
    }
    if (!inited && data) {
      inited = true;
      renderShell();
    } else if (data) {
      syncCardVisuals();
      updateSummary();
    }
    startAnimLoop();
  }

  function unmount() {
    stopAnimLoop();
  }

  window.RCHd2dReview = { mount, unmount };
})();
