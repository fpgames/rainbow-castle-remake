/* HD-2D Battle Arenas (4 Original 2006 Themes) Review Workbench for Rainbow Castle Remake Studio */
(function () {
  'use strict';

  const STORAGE_KEY = 'rc_studio_battle_arenas_reviews_v1';

  let containerEl = null;
  let data = null;
  let loading = false;
  let inited = false;
  let hooks = null;
  let oaDb = null;
  let oaComments = null;
  let dbSubscribed = false;
  let dispatchBusy = false;

  const state = {
    selectedId: 'all', // 'all' | 1 | 2 | 3 | 6
    expandedCoverage: {},
    reviews: readLocalReviews(),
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

  function fmtKB(bytes) {
    if (!bytes) return '';
    if (bytes >= 1024 * 1024) return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
    return `${Math.max(1, Math.round(bytes / 1024))} KB`;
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
    if (oaDb && !dbSubscribed) {
      dbSubscribed = true;
      try {
        oaDb.collection('battle_arena_reviews').onSnapshot((snap) => {
          let changed = false;
          for (const d of snap.docs) {
            const val = d.data();
            if (val && val.arenaCode) {
              state.reviews[val.arenaCode] = {
                status: val.status || null,
                note: val.note || '',
              };
              changed = true;
            }
          }
          if (changed) {
            writeLocalReviews(state.reviews);
            if (inited) renderBody();
          }
        });
      } catch (e) {
        console.warn('battle_arena_reviews snapshot note:', e);
      }
    }
  }

  async function persistReview(arena, rev) {
    state.reviews[arena.code] = rev;
    writeLocalReviews(state.reviews);
    updateSummary();
    if (oaDb) {
      try {
        const col = oaDb.collection('battle_arena_reviews');
        const payload = {
          arenaCode: arena.code,
          arenaId: arena.id,
          name: arena.name,
          themeKey: arena.themeKey,
          status: rev.status || null,
          note: rev.note || '',
          updatedAt: Date.now(),
        };
        if (typeof col.doc === 'function') {
          await col.doc(arena.code).set(payload);
        } else {
          await col.add(payload);
        }
      } catch (e) {
        console.warn('battle_arena_reviews write note:', e);
      }
    }
  }

  async function dispatchToCindy(itemsToFix, customTitle) {
    if (dispatchBusy) return;
    dispatchBusy = true;
    const submitBtn = containerEl ? containerEl.querySelector('#ba-submit-cindy') : null;
    const prevTxt = submitBtn ? submitBtn.textContent : '';
    if (submitBtn) {
      submitBtn.disabled = true;
      submitBtn.textContent = '⏳ 正在唤醒 Cindy...';
    }
    try {
      const lines = [
        `【HD-2D 战斗场景微调指令 · ${customTitle}】`,
        ...itemsToFix.map(
          (x) =>
            `- bgId=#${x.id}（${x.name} / ${x.themeKey}）：${x.note || '请优化该战斗场景的贴图氛围、3D 道具构图与打光表现'}`
        ),
        '',
        '约束：保持 scenes.json 原始 bgId 映射零改动；完成后用 `rc preview_battle_arena --id <id>` 重截 Unity 6 实机画面，并运行 `node tools/build_battle_arenas_review.mjs` 热刷新工坊「战斗场景」Tab。',
      ];
      const text = lines.join('\n');

      if (oaDb) {
        try {
          await oaDb.collection('battle_arena_tweak_requests').add({
            title: customTitle,
            items: itemsToFix,
            promptText: text,
            status: 'pending',
            createdAt: Date.now(),
          });
        } catch (e) {
          console.warn('battle_arena_tweak_requests write:', e);
        }
      }

      let sent = false;
      let errMsg = '';
      if (oaComments && typeof oaComments.sendToAgent === 'function') {
        try {
          const label =
            itemsToFix.length === 1
              ? `战斗场景 #${itemsToFix[0].id} ${itemsToFix[0].name}`
              : customTitle;
          const detail = itemsToFix.map((x) => `#${x.id} ${x.name}`).join(', ').slice(0, 120);
          const anchor = {
            tab: 'battle-arenas',
            kind: itemsToFix.length === 1 ? 'arena' : 'batch',
            arenaIds: itemsToFix.map((x) => x.id),
          };
          const handoffNote = JSON.stringify({
            source: 'rainbow-castle-studio',
            tab: 'battle-arenas',
            items: itemsToFix,
          }).slice(0, 1800);
          const res = await oaComments.sendToAgent({ text, label, detail, anchor, handoffNote });
          if (res && (res.threadId || res.status)) sent = true;
        } catch (e) {
          errMsg = e?.message || String(e);
          console.warn('battle-arenas sendToAgent error:', e);
        }
      }

      if (sent) {
        toast(`⚡ 已直连触发 Cindy（${itemsToFix.length} 套战斗场景），调优后将自动热刷新工坊！`);
        return;
      }

      try {
        await navigator.clipboard.writeText(text);
      } catch {}
      toast(
        oaComments
          ? `已写入工坊记录（${errMsg || '可点击顶部评论 Send to Cindy'}），同时已复制微调清单`
          : `已复制 ${itemsToFix.length} 套战斗场景微调清单，粘贴给 Cindy 即可执行`
      );
    } finally {
      dispatchBusy = false;
      if (submitBtn) {
        submitBtn.disabled = false;
        submitBtn.textContent = prevTxt;
      }
    }
  }

  function openLightbox({ title, imgSrc, subtitle, codeText, checker = false, pixelated = false }) {
    if (!hooks || typeof hooks.openModal !== 'function') return;
    const body = `
      <div class="ba-modal-wrap">
        <div class="ba-modal-stage ${checker ? 'checker' : ''}">
          <img src="${esc(imgSrc)}" alt="${esc(title)}" class="${pixelated ? 'pixel-zoom' : ''}" />
        </div>
        <div class="ba-modal-meta">
          <span>${esc(subtitle || '')}</span>
          ${codeText ? `<code>${esc(codeText)}</code>` : ''}
        </div>
      </div>
    `;
    hooks.openModal(title, body);
  }

  function getVisibleArenas() {
    if (!data || !Array.isArray(data.arenas)) return [];
    if (state.selectedId === 'all') return data.arenas;
    return data.arenas.filter((a) => String(a.id) === String(state.selectedId));
  }

  function updateSummary() {
    if (!containerEl || !data) return;
    let approved = 0;
    let flagged = 0;
    for (const a of data.arenas) {
      const r = state.reviews[a.code];
      if (r?.status === 'approved') approved++;
      else if (r?.status === 'flagged') flagged++;
    }
    const pending = data.arenas.length - approved - flagged;
    const sumEl = containerEl.querySelector('#ba-summary');
    if (sumEl) {
      sumEl.innerHTML = `共 <b>${data.arenas.length}</b> 套原版主题战斗场景 · 已通过 <b style="color:#16a34a;">${approved}</b> · 需微调 <b style="color:#ea580c;">${flagged}</b> · 待审 <b>${pending}</b>`;
    }
    const statRev = containerEl.querySelector('#ba-stat-reviewed');
    if (statRev) {
      statRev.textContent = `${approved}/${data.arenas.length}`;
    }
  }

  function renderArenaCard(arena, isSingle) {
    const rev = state.reviews[arena.code] || {};
    const statusCls = rev.status === 'approved' ? 'status-approved' : rev.status === 'flagged' ? 'status-flagged' : '';
    const statusTag =
      rev.status === 'approved'
        ? '<span class="ba-status-tag approved">✅ 已通过</span>'
        : rev.status === 'flagged'
          ? '<span class="ba-status-tag flagged">🔧 需微调</span>'
          : '<span class="ba-status-tag">待验收</span>';

    const showFullCov = isSingle || Boolean(state.expandedCoverage[arena.code]);
    const encPreview = showFullCov ? arena.encounterScenes : arena.encounterScenes.slice(0, 5);
    const encHiddenCount = Math.max(0, arena.encounterScenes.length - encPreview.length);

    const lightingEntries = Object.entries(arena.lighting || {});

    return `
      <article class="ba-card ${statusCls}" data-arena-id="${arena.id}" data-arena-code="${esc(arena.code)}">
        <header class="ba-card-head">
          <div class="ba-card-title-group">
            <span class="ba-id-badge" style="background:${esc(arena.accentColor)};">bgId = ${arena.id}</span>
            <div>
              <div class="ba-card-name">${esc(arena.name)}</div>
              <div class="ba-card-sub">${esc(arena.subtitle)} · ${esc(arena.themeKey)}</div>
            </div>
          </div>
          <div class="ba-card-head-right">
            ${statusTag}
            <button class="rc-btn rc-btn-sm ba-focus-btn" data-target="${isSingle ? 'all' : arena.id}" type="button">
              ${isSingle ? '← 返回 4 场景总览' : '🔍 深度精审'}
            </button>
          </div>
        </header>

        <div class="ba-stage-body">
          <div class="ba-compare-layout">
            <div class="ba-live-frame" data-zoom="live" title="点击放大查看 Unity 6 HD-2D 实机截图">
              <img src="${esc(arena.live.path)}" alt="${esc(arena.name)} Unity 6 HD-2D 实机截图" loading="lazy" />
              <span class="ba-live-badge">Unity 6 HD-2D 3D 实机 · ${arena.live.width}×${arena.live.height}</span>
              <span class="ba-zoom-hint">🔍 点击看大图</span>
            </div>

            <div class="ba-orig-strip">
              <div class="ba-orig-thumb" data-zoom="orig" title="点击放大对比 2006 原版像素背景">
                <img src="${esc(arena.orig.path)}" alt="2006 原版 effect/${arena.id}.png" />
              </div>
              <div class="ba-orig-meta">
                <div class="ba-orig-label">2006 原版主题对照（${esc(arena.originalRef)} · ${arena.orig.width}×${arena.orig.height}）</div>
                <div class="ba-orig-desc">${esc(arena.originalNote)}</div>
              </div>
            </div>
          </div>

          <div>
            <div class="ba-section-title">
              <span>HD-2D 3D 微缩场景升级要点</span>
              <span style="font-weight:500;">实机调试命令：<code>rc preview_battle_arena --id ${arena.id}</code></span>
            </div>
            <ul class="ba-highlights">
              ${(arena.dioramaHighlights || []).map((h) => `<li>${esc(h)}</li>`).join('')}
            </ul>
          </div>

          <div>
            <div class="ba-section-title">
              <span>本场高清环境资产（${arena.textures.length} 张 · 点击可原图放大检查透明通道）</span>
            </div>
            <div class="ba-tex-grid">
              ${arena.textures
                .map(
                  (t, idx) => `
                <div class="ba-tex-card" data-zoom="tex" data-tex-idx="${idx}" title="点击放大查看 ${esc(t.label)}">
                  <div class="ba-tex-preview ${t.alphaCutout ? 'checker' : ''}">
                    <img src="${esc(t.path)}" alt="${esc(t.label)}" loading="lazy" />
                  </div>
                  <div class="ba-tex-meta">
                    <span class="ba-tex-label">${esc(t.label)}</span>
                    <span class="ba-tex-dim">${t.width}×${t.height}${t.alphaCutout ? ' · RGBA去底' : ''}</span>
                  </div>
                </div>
              `
                )
                .join('')}
            </div>
          </div>

          <div>
            <div class="ba-section-title"><span>URP 实时打光与环境色调色板（battle_config.json）</span></div>
            <div class="ba-lighting-row">
              ${lightingEntries
                .map(
                  ([, sw]) => `
                <span class="ba-swatch" title="${esc(sw.label)} ${esc(sw.hex)}">
                  <span class="ba-swatch-chip" style="background:${esc(sw.hex)};"></span>
                  <span>${esc(sw.label)}</span>
                  <code>${esc(sw.hex)}</code>
                </span>
              `
                )
                .join('')}
            </div>
          </div>

          <div class="ba-coverage-box">
            <div class="ba-coverage-summary">
              <div class="ba-section-title">
                <span>原版 scenes.json 覆盖范围（零改动原映射：${arena.encounterScenes.length} 张遇敌图 · ${arena.scriptedFights.length} 场剧情/Boss战）</span>
              </div>
              ${
                !isSingle && arena.encounterScenes.length > 5
                  ? `<button class="rc-btn rc-btn-sm ba-cov-toggle" type="button">${showFullCov ? '收起地图列表' : `展开全部 ${arena.encounterScenes.length} 张地图`}</button>`
                  : ''
              }
            </div>

            ${
              arena.scriptedFights.length
                ? `
              <div class="ba-chip-list">
                ${arena.scriptedFights
                  .map((f) => {
                    const hasBoss = (f.enemies || []).some((e) => e.isBoss);
                    const enemyNames = (f.enemies || []).map((e) => e.name).join(' + ') || '剧情战';
                    return `
                      <button class="ba-scene-chip ${hasBoss ? 'boss' : ''}" data-jump-map="${f.sceneId}" type="button" title="${esc(f.sceneName)}（${esc(f.source)}）— 点击跳转到地图漫游">
                        <span>${hasBoss ? '👑' : '⚔️'}</span>
                        <span>${esc(enemyNames)}</span>
                        <code>SC${f.sceneId}</code>
                      </button>
                    `;
                  })
                  .join('')}
              </div>
            `
                : ''
            }

            <div class="ba-chip-list">
              ${encPreview
                .map(
                  (s) => `
                <button class="ba-scene-chip" data-jump-map="${s.id}" type="button" title="点击跳转到地图漫游：${esc(s.name)}">
                  <code>SC${s.id}</code>
                  <span>${esc(s.name)}</span>
                </button>
              `
                )
                .join('')}
              ${
                encHiddenCount > 0
                  ? `<button class="ba-scene-chip ba-cov-toggle" type="button">+ 其余 ${encHiddenCount} 张遇敌图...</button>`
                  : ''
              }
            </div>
          </div>
        </div>

        <footer class="ba-review-bar">
          <button class="ba-rev-btn ${rev.status === 'approved' ? 'active-approved' : ''}" data-action="approve" type="button">✅ 通过</button>
          <button class="ba-rev-btn ${rev.status === 'flagged' ? 'active-flagged' : ''}" data-action="flag" type="button">🔧 需微调</button>
          <input class="ba-note-input" type="text" placeholder="写下该场景微调意见（如光影暖一点、柱子远一点、某贴图替换...）" value="${esc(rev.note || '')}" />
          <button class="ba-dispatch-mini" data-action="dispatch-one" type="button" title="将该场景意见直接发送给 Cindy 调整">⚡ 改</button>
        </footer>
      </article>
    `;
  }

  function bindCardEvents(gridEl) {
    const arenaById = new Map(data.arenas.map((a) => [String(a.id), a]));

    gridEl.querySelectorAll('.ba-card').forEach((card) => {
      const arena = arenaById.get(card.dataset.arenaId);
      if (!arena) return;

      card.querySelectorAll('.ba-focus-btn').forEach((btn) => {
        btn.addEventListener('click', () => {
          state.selectedId = btn.dataset.target;
          renderFilterPills();
          renderBody();
        });
      });

      const liveEl = card.querySelector('[data-zoom="live"]');
      if (liveEl) {
        liveEl.addEventListener('click', () => {
          openLightbox({
            title: `bgId=#${arena.id} ${arena.name} · Unity 6 HD-2D 实机截图`,
            imgSrc: arena.live.path,
            subtitle: `${arena.subtitle}（${arena.live.width}×${arena.live.height} · ${fmtKB(arena.live.bytes)}）`,
            codeText: arena.verifyCommand,
          });
        });
      }

      const origEl = card.querySelector('[data-zoom="orig"]');
      if (origEl) {
        origEl.addEventListener('click', () => {
          openLightbox({
            title: `bgId=#${arena.id} ${arena.name} · 2006 原版战斗背景`,
            imgSrc: arena.orig.path,
            subtitle: arena.originalNote,
            codeText: `${arena.originalRef} (${arena.orig.width}×${arena.orig.height})`,
            pixelated: true,
          });
        });
      }

      card.querySelectorAll('[data-zoom="tex"]').forEach((texEl) => {
        texEl.addEventListener('click', () => {
          const tex = arena.textures[Number(texEl.dataset.texIdx)];
          if (!tex) return;
          openLightbox({
            title: `${arena.name} · ${tex.label}`,
            imgSrc: tex.path,
            subtitle: `${tex.width}×${tex.height} · ${fmtKB(tex.bytes)}${tex.alphaCutout ? ' · RGBA 真透明通道去底' : ' · 无缝平铺/全景环境贴图'}`,
            codeText: `Resources/${tex.resourcePath}.png`,
            checker: Boolean(tex.alphaCutout),
          });
        });
      });

      card.querySelectorAll('.ba-cov-toggle').forEach((btn) => {
        btn.addEventListener('click', () => {
          state.expandedCoverage[arena.code] = !state.expandedCoverage[arena.code];
          renderBody();
        });
      });

      card.querySelectorAll('[data-jump-map]').forEach((btn) => {
        btn.addEventListener('click', () => {
          const sid = parseInt(btn.dataset.jumpMap, 10);
          if (hooks && typeof hooks.jumpToMap === 'function' && !Number.isNaN(sid)) {
            hooks.jumpToMap(sid);
          }
        });
      });

      const noteInput = card.querySelector('.ba-note-input');
      const saveReview = async (nextStatus) => {
        const cur = state.reviews[arena.code] || {};
        const status = nextStatus === undefined ? cur.status || null : nextStatus;
        await persistReview(arena, {
          status,
          note: noteInput ? noteInput.value : cur.note || '',
        });
        renderBody();
      };

      const approveBtn = card.querySelector('[data-action="approve"]');
      if (approveBtn) {
        approveBtn.addEventListener('click', () => {
          const cur = state.reviews[arena.code] || {};
          saveReview(cur.status === 'approved' ? null : 'approved');
        });
      }

      const flagBtn = card.querySelector('[data-action="flag"]');
      if (flagBtn) {
        flagBtn.addEventListener('click', () => {
          const cur = state.reviews[arena.code] || {};
          saveReview(cur.status === 'flagged' ? null : 'flagged');
        });
      }

      if (noteInput) {
        noteInput.addEventListener('change', async () => {
          const cur = state.reviews[arena.code] || {};
          const nextStatus = noteInput.value.trim() && !cur.status ? 'flagged' : cur.status || null;
          await persistReview(arena, { status: nextStatus, note: noteInput.value });
          if (nextStatus !== cur.status) renderBody();
        });
      }

      const dispOneBtn = card.querySelector('[data-action="dispatch-one"]');
      if (dispOneBtn) {
        dispOneBtn.addEventListener('click', async () => {
          const note = noteInput ? noteInput.value.trim() : '';
          await persistReview(arena, { status: 'flagged', note });
          renderBody();
          await dispatchToCindy(
            [{ id: arena.id, name: arena.name, themeKey: arena.themeKey, note }],
            `单场景微调 · #${arena.id} ${arena.name}`
          );
        });
      }
    });
  }

  function renderFilterPills() {
    if (!containerEl || !data) return;
    const pillsEl = containerEl.querySelector('#ba-filter-pills');
    if (!pillsEl) return;
    pillsEl.innerHTML = [
      `<button class="ba-filter-btn ${state.selectedId === 'all' ? 'active' : ''}" data-sel="all" type="button">🏟️ 全部 4 场景总览</button>`,
      ...data.arenas.map(
        (a) => `
        <button class="ba-filter-btn ${String(state.selectedId) === String(a.id) ? 'active' : ''}" data-sel="${a.id}" type="button">
          <span class="ba-dot" style="background:${esc(a.accentColor)};"></span>
          <span>#${a.id} ${esc(a.name)}</span>
        </button>
      `
      ),
    ].join('');

    pillsEl.querySelectorAll('button').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.selectedId = btn.dataset.sel;
        renderFilterPills();
        renderBody();
      });
    });
  }

  function renderBody() {
    if (!containerEl || !data) return;
    const gridEl = containerEl.querySelector('#ba-grid');
    if (!gridEl) return;
    const list = getVisibleArenas();
    const isSingle = state.selectedId !== 'all';
    gridEl.classList.toggle('ba-single', isSingle);
    gridEl.innerHTML = list.map((a) => renderArenaCard(a, isSingle)).join('');
    bindCardEvents(gridEl);
    updateSummary();
  }

  function renderShell() {
    const s = data.summary || {};
    containerEl.innerHTML = `
      <div class="ba-wrap">
        <section class="ba-hero">
          <div class="ba-hero-top">
            <div class="ba-hero-title">
              <span>🏟️ HD-2D 战斗场景验收台</span>
              <span class="ba-pill ba-pill-gold">4 套原版主题 1:1 归位</span>
              <span class="ba-pill ba-pill-safe">scenes.json 零改动</span>
              <span class="ba-pill">Unity 6 URP 3D 微缩场景</span>
            </div>
            <div class="ba-stats">
              <span class="ba-stat">高清环境资产 <b>${s.totalTextures || 15}</b> 张</span>
              <span class="ba-stat">原版遇敌地图 <b>${s.totalEncounterScenes || 49}</b> 张</span>
              <span class="ba-stat">剧情 / Boss 战 <b>${s.totalScriptedFights || 22}</b> 场</span>
              <span class="ba-stat">验收通过 <b id="ba-stat-reviewed">0/4</b></span>
            </div>
          </div>

          <div class="ba-tip">
            <strong>设计原则：</strong>完全忠实 2006 原版 <code>effect/{1,2,3,6}.png</code> 主题与 <code>scenes.json</code> 原始场景配置（草原还是草原、洞窟还是洞窟、古堡还是古堡、神殿还是神殿），全面升级为 4 套独立 HD-2D 3D 立体微缩战斗舞台。点击任意实机图或环境贴图可放大细看；标记「🔧 需微调」写下意见后点 <strong>⚡ 改</strong> 即可直接唤醒 Cindy 迭代。
          </div>

          <div class="ba-nav-row">
            <div class="ba-filter-pills" id="ba-filter-pills"></div>
          </div>
        </section>

        <section class="ba-grid" id="ba-grid"></section>

        <div class="ba-bottom-bar">
          <div class="ba-summary-text" id="ba-summary">统计中...</div>
          <div class="ba-bottom-actions">
            <button class="rc-btn rc-btn-sm" id="ba-approve-all" type="button">全部标通过</button>
            <button class="rc-btn rc-btn-sm" id="ba-copy-report" type="button">📋 复制验收清单</button>
            <button class="ba-btn-cindy" id="ba-submit-cindy" type="button">⚡ 提交微调给 Cindy</button>
          </div>
        </div>
      </div>
    `;

    containerEl.querySelector('#ba-approve-all').addEventListener('click', async () => {
      for (const a of data.arenas) {
        const cur = state.reviews[a.code] || {};
        if (cur.status !== 'flagged') {
          await persistReview(a, { status: 'approved', note: cur.note || '' });
        }
      }
      renderBody();
      toast('已将未标微调的战斗场景全部标记为通过');
    });

    containerEl.querySelector('#ba-copy-report').addEventListener('click', async () => {
      const flagged = [];
      let approved = 0;
      for (const a of data.arenas) {
        const r = state.reviews[a.code];
        if (r?.status === 'approved') approved++;
        if (r?.status === 'flagged') {
          flagged.push(`- bgId=#${a.id}（${a.name}）：${r.note?.trim() || '需要微调'}`);
        }
      }
      const lines = [
        '【《彩虹城堡1》HD-2D 4 套战斗场景验收反馈】',
        `- 已通过：${approved}/4｜需微调：${flagged.length}/4`,
        flagged.length
          ? '\n需要微调的战斗场景：\n' + flagged.join('\n')
          : '\n✅ 4 套战斗场景全部确认通过，可合并 PR！',
      ];
      try {
        await navigator.clipboard.writeText(lines.join('\n'));
        toast('已复制战斗场景验收反馈');
      } catch {
        prompt('请复制以下反馈：', lines.join('\n'));
      }
    });

    containerEl.querySelector('#ba-submit-cindy').addEventListener('click', async () => {
      const flagged = [];
      for (const a of data.arenas) {
        const r = state.reviews[a.code];
        if (r?.status === 'flagged') {
          flagged.push({
            id: a.id,
            name: a.name,
            themeKey: a.themeKey,
            note: r.note?.trim() || '需要优化场景表现',
          });
        }
      }
      if (!flagged.length) {
        await dispatchToCindy(
          [{ id: 0, name: '全部 4 套战斗场景', themeKey: 'AllArenas', note: '4 套战斗场景验收全部通过，请推进 PR 合并并同步 main！' }],
          '4 套战斗场景全部通过'
        );
        return;
      }
      await dispatchToCindy(flagged, `战斗场景批量微调 (${flagged.length} 套)`);
    });

    renderFilterPills();
    renderBody();
  }

  async function mount(el, opts) {
    containerEl = el;
    hooks = opts || {};
    await ensureRuntime();
    if (!data && !loading) {
      loading = true;
      containerEl.innerHTML =
        '<div class="rc-card" style="text-align:center;padding:36px;">正在加载 4 套 HD-2D 战斗场景实机数据...</div>';
      try {
        const res = await fetch(`data/battle_arenas.json?t=${Date.now()}`, { cache: 'no-store' });
        if (!res.ok) throw new Error(`HTTP ${res.status}`);
        data = await res.json();
      } catch (e) {
        loading = false;
        containerEl.innerHTML =
          '<div class="rc-card" style="text-align:center;padding:36px;color:#ef4444;">加载战斗场景数据失败，请运行 node tools/build_battle_arenas_review.mjs 重新同步。</div>';
        return;
      }
      loading = false;
    }
    if (!inited && data) {
      inited = true;
      renderShell();
    } else if (data) {
      renderBody();
    }
  }

  function unmount() {
    // No background timers to clear
  }

  window.RCBattleArenas = { mount, unmount };
})();
