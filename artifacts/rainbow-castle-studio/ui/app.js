/* Main UI controller for Rainbow Castle Remake Studio (Open Artifact Page Edition) */
(function () {
  'use strict';

  const PAGE_SIZE = 24;
  const oa = window.openArtifact || null;
  let oaDb = null;
  let oaAssets = null;
  let oaDownloads = null;
  let oaUser = null;
  let tasksHydrated = false;
  let showcaseHydrated = false;
  let ignoreNextTasksSnap = false;
  let ignoreNextShowcaseSnap = false;

  const state = {
    core: null,
    maps: null,
    mapsLoading: false,
    storyChapters: null,
    storyChaptersLoading: false,
    tasksData: { gems: [], tasks: [] },
    showcaseData: { items: [] },
    dbMode: 'loading', // 'loading' | 'live' | 'saving' | 'readonly' | 'error'
    dbStatusText: '连接实时库...',
    canEdit: true,
    activeTab: 'tasks',
    taskPhaseFilter: 'all',
    taskStatusFilter: 'all',
    phaseExpanded: {},
    codexSubTab: 'heroes',
    codexSearch: '',
    codexItemType: 'all',
    codexLimit: PAGE_SIZE,
    storyView: 'reader',
    storyReadMode: 'stream',
    storyChapterId: 'ch0',
    vnIndex: 0,
    storySceneId: 1003,
    storyQuery: '',
    storyLimit: 30,
    assetsSubTab: 'sprites',
    simHeroId: 1,
    simLevel: 15,
    simEnemyId: 10,
    simEquips: { 10: 0, 11: 0, 12: 0, 13: 0, 14: 0 },
    simAtkBuff: 0,
    simDefBuff: 0,
    mapInited: false,
    midiPlayingUrl: null,
    fontSize: 15,
  };

  let spriteAnimTimer = null;
  let spriteAnimFrame = 0;

  const $ = (s) => document.querySelector(s);
  const $$ = (s) => Array.from(document.querySelectorAll(s));

  function clone(obj) {
    return JSON.parse(JSON.stringify(obj));
  }

  function resolveAssetUrl(p) {
    if (!p) return 'assets/game/sprite/30.png';
    const s = String(p).trim();
    if (!s) return 'assets/game/sprite/30.png';
    if (/^(https?:|data:|blob:)/i.test(s)) return s;
    if (s.startsWith('/assets/')) return s.slice(1);
    if (s.startsWith('/')) return s;
    return s;
  }

  function isPixelSpritePath(src) {
    return /^assets\/game\//i.test(String(src || ''));
  }

  function esc(str) {
    return String(str == null ? '' : str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function formatRpgText(str) {
    let s = esc(str || '');
    s = s.replace(/\\b/g, '<strong style="color:#fde047;">');
    s = s.replace(/\\c/g, '</strong>');
    s = s.replace(/\\n|\|/g, '<br/>');
    return s;
  }

  let toastTimer = null;
  function showToast(msg) {
    const el = $('#rc-toast');
    if (!el) return;
    el.textContent = msg;
    el.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => { el.hidden = true; }, 2800);
  }

  function applyFontSize(px) {
    state.fontSize = Math.max(13, Math.min(20, px));
    document.documentElement.style.fontSize = `${state.fontSize}px`;
    const lbl = $('#font-size-label');
    if (lbl) lbl.textContent = `${state.fontSize}px`;
    try { localStorage.setItem('rc_font_size', String(state.fontSize)); } catch (e) {}
  }

  function openModal(title, html, onBind) {
    $('#rc-modal-title').textContent = title;
    $('#rc-modal-body').innerHTML = html;
    $('#rc-modal').hidden = false;
    if (onBind) onBind($('#rc-modal-body'));
  }

  function closeModal() {
    $('#rc-modal').hidden = true;
  }

  function updateSyncBadge() {
    const pill = $('#sync-status');
    const txt = $('#sync-status-text');
    if (!pill || !txt) return;
    pill.classList.remove('synced', 'error');
    if (state.dbMode === 'live') {
      pill.classList.add('synced');
      txt.textContent = state.canEdit ? 'Open Artifact 实时同步' : 'Open Artifact 只读同步';
    } else if (state.dbMode === 'saving') {
      pill.classList.add('synced');
      txt.textContent = '同步保存中...';
    } else if (state.dbMode === 'error') {
      pill.classList.add('error');
      txt.textContent = state.dbStatusText || '同步异常';
    } else if (state.dbMode === 'readonly') {
      txt.textContent = '本地预览（只读）';
    } else {
      txt.textContent = '连接实时库...';
    }
  }

  async function saveDownload(filename, obj) {
    const jsonText = JSON.stringify(obj, null, 2);
    if (oaDownloads && typeof oaDownloads.save === 'function') {
      try {
        await oaDownloads.save({ filename, data: jsonText });
        showToast(`已导出 ${filename}`);
        return;
      } catch (e) {
        // fall through to anchor download
      }
    }
    try {
      const blob = new Blob([jsonText], { type: 'application/json;charset=utf-8' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = filename;
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
      showToast(`已导出 ${filename}`);
    } catch (e) {
      showToast('当前环境不支持文件下载');
    }
  }

  function openExportModal() {
    openModal('导出工坊数据 JSON', `
      <p style="margin:0 0 12px;color:var(--rc-text-sub);font-size:0.92rem;">
        可导出标准格式 JSON 文件，直接覆盖写回本地工程的 <code>project-hub/tasks.json</code> 与 <code>project-hub/showcase.json</code>。
      </p>
      <div style="display:flex;flex-direction:column;gap:8px;">
        <button id="exp-tasks" class="rc-btn rc-btn-primary" type="button">导出 tasks.json（七彩宝石 + 任务看板）</button>
        <button id="exp-showcase" class="rc-btn rc-btn-secondary" type="button">导出 showcase.json（演示陈列室）</button>
        <button id="exp-all" class="rc-btn" type="button">导出合并快照 rainbow-castle-hub.json</button>
      </div>
    `, (body) => {
      body.querySelector('#exp-tasks').addEventListener('click', () => saveDownload('tasks.json', state.tasksData));
      body.querySelector('#exp-showcase').addEventListener('click', () => saveDownload('showcase.json', state.showcaseData));
      body.querySelector('#exp-all').addEventListener('click', () => saveDownload('rainbow-castle-hub.json', {
        exportedAt: new Date().toISOString(),
        tasksData: state.tasksData,
        showcaseData: state.showcaseData,
      }));
    });
  }

  function wireScrollbarReveal() {
    let timer = null;
    document.addEventListener('scroll', (e) => {
      const target = e.target;
      if (!target || !target.classList) return;
      target.classList.add('is-scrolling');
      clearTimeout(timer);
      timer = setTimeout(() => target.classList.remove('is-scrolling'), 1600);
    }, true);
  }

  function stopSpriteAnim() {
    if (spriteAnimTimer) {
      clearInterval(spriteAnimTimer);
      spriteAnimTimer = null;
    }
  }

  async function ensureMapsLoaded() {
    if (state.maps) return state.maps;
    if (state.mapsLoading) return null;
    state.mapsLoading = true;
    const panel = $('#panel-maps');
    if (panel && !state.mapInited) {
      panel.innerHTML = '<div class="rc-card" style="text-align:center;padding:36px;">正在加载 59 张原版地图数据...</div>';
    }
    try {
      const res = await fetch('data/maps_data.json');
      state.maps = await res.json();
    } catch (e) {
      showToast('加载地图数据失败');
    } finally {
      state.mapsLoading = false;
    }
    return state.maps;
  }

  async function ensureStoryChaptersLoaded() {
    if (state.storyChapters) return state.storyChapters;
    if (state.storyChaptersLoading) return null;
    state.storyChaptersLoading = true;
    try {
      const res = await fetch('data/story_chapters.json');
      state.storyChapters = await res.json();
    } catch (e) {
      showToast('加载分章剧本数据失败');
    } finally {
      state.storyChaptersLoading = false;
    }
    return state.storyChapters;
  }

  async function switchTab(tabId, opts) {
    if (state.activeTab === 'assets' && tabId !== 'assets') {
      stopSpriteAnim();
    }
    if (state.activeTab === 'hd2d' && tabId !== 'hd2d' && window.RCHd2dReview) {
      window.RCHd2dReview.unmount();
    }
    if (state.activeTab === 'battle-arenas' && tabId !== 'battle-arenas' && window.RCBattleArenas) {
      window.RCBattleArenas.unmount();
    }
    if (state.activeTab === 'playtest' && tabId !== 'playtest' && window.RCPlaytestStudio) {
      window.RCPlaytestStudio.unmount();
    }
    if (state.activeTab === 'roster-gallery' && tabId !== 'roster-gallery' && window.RCRosterGallery) {
      window.RCRosterGallery.unmount();
    }
    state.activeTab = tabId;
    $$('.rc-tab').forEach((b) => {
      const active = b.dataset.tab === tabId;
      b.classList.toggle('active', active);
      b.setAttribute('aria-selected', active ? 'true' : 'false');
    });
    $$('.rc-panel').forEach((p) => p.classList.toggle('active', p.id === `panel-${tabId}`));

    if (tabId === 'tasks') {
      renderTasksPanel();
    } else if (tabId === 'showcase') {
      renderShowcasePanel();
    } else if (tabId === 'maps') {
      const maps = await ensureMapsLoaded();
      if (!maps || !state.core) return;
      if (!state.mapInited) {
        state.mapInited = true;
        window.RCMapViewer.init($('#panel-maps'), state.core, maps, {
          onPlayBgm: (bgm) => playMidiFile(bgm),
          onJumpStory: (sid) => {
            state.storyView = 'transcript';
            state.storySceneId = sid;
            state.storyLimit = 30;
            switchTab('story');
          },
        });
      }
      if (opts && opts.sceneId) {
        window.RCMapViewer.selectScene(opts.sceneId, true);
      } else {
        setTimeout(() => window.RCMapViewer.resizeCanvas(), 30);
      }
    } else if (tabId === 'codex') {
      if (opts && opts.subTab) state.codexSubTab = opts.subTab;
      if (opts && opts.enemyId) state.simEnemyId = opts.enemyId;
      state.codexLimit = PAGE_SIZE;
      renderCodexShell();
    } else if (tabId === 'story') {
      if (opts && opts.sceneId) {
        state.storyView = 'transcript';
        state.storySceneId = opts.sceneId;
      } else if (opts && opts.chapterId) {
        state.storyView = 'reader';
        state.storyChapterId = opts.chapterId;
      }
      state.storyLimit = 30;
      if (state.storyView === 'reader') {
        await ensureStoryChaptersLoaded();
      }
      renderStoryShell();
    } else if (tabId === 'assets') {
      if (opts && opts.subTab) state.assetsSubTab = opts.subTab;
      renderAssetsPanel();
    } else if (tabId === 'hd2d') {
      if (window.RCHd2dReview) {
        await window.RCHd2dReview.mount($('#panel-hd2d'), { showToast, openModal });
      }
    } else if (tabId === 'style-compare') {
      if (window.RCStyleCompare) {
        await window.RCStyleCompare.mount($('#panel-style-compare'), { showToast, openModal });
      }
    } else if (tabId === 'battle-arenas') {
      if (window.RCBattleArenas) {
        await window.RCBattleArenas.mount($('#panel-battle-arenas'), {
          showToast,
          openModal,
          jumpToMap: (sid) => switchTab('maps', { sceneId: sid }),
        });
      }
    } else if (tabId === 'playtest') {
      if (window.RCPlaytestStudio) {
        await window.RCPlaytestStudio.mount($('#panel-playtest'), { showToast, openModal });
      }
    } else if (tabId === 'roster-gallery') {
      if (window.RCRosterGallery) {
        await window.RCRosterGallery.mount($('#panel-roster-gallery'), { showToast, openModal });
      }
    }
  }

  // 1. Seven Rainbow Gems Strip
  function renderGemsStrip() {
    const strip = $('#gems-strip');
    const gems = (state.tasksData && state.tasksData.gems) || [];
    strip.innerHTML = gems.map((g) => `
      <div class="rc-gem-card" data-gem="${esc(g.id)}" title="${esc(g.name)}：${esc(g.milestone)}（点击调整进度）">
        <div class="rc-gem-top">
          <span class="rc-gem-name">
            <span class="rc-gem-orb" style="background:${esc(g.color)};"></span>
            ${esc(g.name)}
          </span>
          <span class="rc-gem-pct">${g.progress}%</span>
        </div>
        <div class="rc-gem-bar"><div class="rc-gem-fill" style="width:${g.progress}%;background:${esc(g.color)};"></div></div>
        <div class="rc-gem-ms">${esc(g.milestone)}</div>
      </div>
    `).join('');

    strip.querySelectorAll('.rc-gem-card').forEach((card) => {
      card.addEventListener('click', () => {
        const g = gems.find((x) => x.id === card.dataset.gem);
        if (!g) return;
        openModal(`调整「${g.name}」里程碑进度`, `
          <div class="rc-form-row">
            <label>里程碑名称</label>
            <input id="gem-ms-input" class="rc-input" value="${esc(g.milestone)}" />
          </div>
          <div class="rc-form-row">
            <label>完成度：<strong id="gem-pct-val">${g.progress}%</strong></label>
            <input id="gem-pct-range" type="range" min="0" max="100" step="5" value="${g.progress}" />
          </div>
          <div style="display:flex;justify-content:flex-end;gap:8px;margin-top:14px;">
            <button id="gem-cancel" class="rc-btn" type="button">取消</button>
            <button id="gem-save" class="rc-btn rc-btn-primary" type="button">保存进度</button>
          </div>
        `, (body) => {
          const range = body.querySelector('#gem-pct-range');
          range.addEventListener('input', () => { body.querySelector('#gem-pct-val').textContent = `${range.value}%`; });
          body.querySelector('#gem-cancel').addEventListener('click', closeModal);
          body.querySelector('#gem-save').addEventListener('click', async () => {
            g.milestone = body.querySelector('#gem-ms-input').value.trim() || g.milestone;
            g.progress = parseInt(range.value, 10);
            closeModal();
            renderGemsStrip();
            await persistTasks();
          });
        });
      });
    });
  }

  async function persistTasks() {
    if (!oaDb) {
      showToast('当前为只读预览，修改仅在本次浏览生效');
      return;
    }
    if (!state.canEdit) {
      showToast('当前访问权限为只读，无法保存修改');
      return;
    }
    state.tasksData.updatedAt = new Date().toISOString();
    state.dbMode = 'saving';
    updateSyncBadge();
    ignoreNextTasksSnap = true;
    try {
      await oaDb.doc('hub/tasks').set(clone(state.tasksData));
      state.dbMode = 'live';
      updateSyncBadge();
      showToast('任务进度已保存到 Open Artifact');
    } catch (err) {
      ignoreNextTasksSnap = false;
      state.dbMode = 'error';
      state.dbStatusText = err && err.code === 'not_granted' ? '无写入权限' : '保存失败';
      updateSyncBadge();
      showToast(`保存失败：${(err && err.message) || '请稍后重试'}`);
    }
  }

  async function persistShowcase() {
    if (!oaDb) {
      showToast('当前为只读预览，修改仅在本次浏览生效');
      return;
    }
    if (!state.canEdit) {
      showToast('当前访问权限为只读，无法保存修改');
      return;
    }
    state.showcaseData.updatedAt = new Date().toISOString();
    state.dbMode = 'saving';
    updateSyncBadge();
    ignoreNextShowcaseSnap = true;
    try {
      await oaDb.doc('hub/showcase').set(clone(state.showcaseData));
      state.dbMode = 'live';
      updateSyncBadge();
      showToast('陈列室已保存到 Open Artifact');
    } catch (err) {
      ignoreNextShowcaseSnap = false;
      state.dbMode = 'error';
      state.dbStatusText = err && err.code === 'not_granted' ? '无写入权限' : '保存失败';
      updateSyncBadge();
      showToast(`保存失败：${(err && err.message) || '请稍后重试'}`);
    }
  }

  // 2. Tasks & Overview Panel
  function renderTasksPanel() {
    const el = $('#panel-tasks');
    const tasks = (state.tasksData && state.tasksData.tasks) || [];
    const doneCnt = tasks.filter((t) => t.status === 'done').length;
    const progCnt = tasks.filter((t) => t.status === 'in_progress').length;
    const pct = tasks.length ? Math.round((doneCnt / tasks.length) * 100) : 0;

    // Identify the exact current / next focal task so the user always knows what comes next at a glance
    const nextTask = tasks.find((t) => t.status === 'in_progress') || tasks.find((t) => t.status === 'todo') || null;

    const phases = ['all', ...Array.from(new Set(tasks.map((t) => t.phase)))];
    const filtered = tasks.filter((t) => {
      if (state.taskPhaseFilter !== 'all' && t.phase !== state.taskPhaseFilter) return false;
      if (state.taskStatusFilter !== 'all' && t.status !== state.taskStatusFilter) return false;
      return true;
    });

    const grouped = new Map();
    for (const t of filtered) {
      if (!grouped.has(t.phase)) grouped.set(t.phase, []);
      grouped.get(t.phase).push(t);
    }

    const statusLabel = { todo: '待开始', in_progress: '进行中', done: '已完成', blocked: '阻塞' };

    const completedPhaseNames = [];
    for (const [ph, list] of grouped.entries()) {
      if (list.length > 0 && list.every((x) => x.status === 'done')) {
        completedPhaseNames.push(ph);
      }
    }
    const anyDoneExpanded = completedPhaseNames.some((ph) => state.phaseExpanded[ph] === true);

    const nextBannerHtml = nextTask ? `
      <div class="rc-next-hero">
        <div class="rc-next-hero-top">
          <span class="rc-next-pill">${nextTask.status === 'in_progress' ? '🔥 当前焦点 · 下一项推进' : '👉 下一项任务 · NEXT UP'}</span>
          <span class="rc-badge">${esc(nextTask.phase)}</span>
          <span class="rc-badge">${esc(nextTask.priority || 'P0')}</span>
        </div>
        <div class="rc-next-title"><span class="rc-next-id">${esc(nextTask.id)}</span>${esc(nextTask.title)}</div>
        ${nextTask.note ? `<div class="rc-next-note">${esc(nextTask.note)}</div>` : ''}
        <div class="rc-next-actions">
          <button id="btn-next-locate" class="rc-btn rc-btn-secondary" type="button">定位到任务 ↓</button>
          <button id="btn-next-done" class="rc-btn rc-btn-primary" type="button">✓ 标记为已完成</button>
        </div>
      </div>
    ` : `
      <div class="rc-next-hero rc-next-all-done">
        <div class="rc-next-title">🎉 当前看板全部任务均已完成！</div>
        <div class="rc-next-note">点击下方「＋ 新建任务」规划下一阶段里程碑。</div>
      </div>
    `;

    el.innerHTML = `
      ${nextBannerHtml}

      <div class="rc-kpi-row">
        <div class="rc-kpi"><div class="rc-kpi-val">${pct}%</div><div class="rc-kpi-label">总完成率（${doneCnt}/${tasks.length}）</div></div>
        <div class="rc-kpi"><div class="rc-kpi-val">${completedPhaseNames.length} / ${grouped.size}</div><div class="rc-kpi-label">已完成阶段</div></div>
        <div class="rc-kpi"><div class="rc-kpi-val">${progCnt}</div><div class="rc-kpi-label">当前推进中</div></div>
        <div class="rc-kpi"><div class="rc-kpi-val">82 / 59</div><div class="rc-kpi-label">原版场景 / 地图</div></div>
      </div>

      <div class="rc-toolbar">
        <div class="rc-toolbar-left">
          <select id="task-phase-filter" class="rc-select">
            ${phases.map((p) => `<option value="${esc(p)}" ${state.taskPhaseFilter === p ? 'selected' : ''}>${p === 'all' ? '全部阶段' : esc(p)}</option>`).join('')}
          </select>
          <select id="task-status-filter" class="rc-select">
            <option value="all" ${state.taskStatusFilter === 'all' ? 'selected' : ''}>全部状态</option>
            <option value="todo" ${state.taskStatusFilter === 'todo' ? 'selected' : ''}>待开始</option>
            <option value="in_progress" ${state.taskStatusFilter === 'in_progress' ? 'selected' : ''}>进行中</option>
            <option value="done" ${state.taskStatusFilter === 'done' ? 'selected' : ''}>已完成</option>
            <option value="blocked" ${state.taskStatusFilter === 'blocked' ? 'selected' : ''}>阻塞</option>
          </select>
          ${completedPhaseNames.length ? `<button id="btn-toggle-done-phases" class="rc-btn" type="button">${anyDoneExpanded ? '收起已完成阶段' : `展开已完成阶段 (${completedPhaseNames.length})`}</button>` : ''}
        </div>
        <div class="rc-toolbar-right">
          <button id="btn-add-task" class="rc-btn rc-btn-primary" type="button">＋ 新建任务</button>
        </div>
      </div>

      <div>
        ${Array.from(grouped.entries()).map(([phase, list]) => {
          const phaseDone = list.filter((x) => x.status === 'done').length;
          const isAllDone = list.length > 0 && phaseDone === list.length;
          const isCurrentPhase = nextTask && nextTask.phase === phase;
          // Auto-collapse completed phases unless the user explicitly expanded them or filtered specifically to "done"
          const isCollapsed = state.phaseExpanded[phase] !== undefined
            ? !state.phaseExpanded[phase]
            : (isAllDone && state.taskStatusFilter !== 'done' && state.taskPhaseFilter === 'all');

          return `
            <div class="rc-phase-group ${isAllDone ? 'is-done-phase' : ''} ${isCurrentPhase ? 'is-current-phase' : ''} ${isCollapsed ? 'is-collapsed' : ''}">
              <button class="rc-phase-header rc-phase-toggle" data-phase="${esc(phase)}" type="button">
                <span class="rc-phase-title-wrap">
                  <span class="rc-phase-caret">${isCollapsed ? '▸' : '▾'}</span>
                  <span>${isAllDone ? '✅ ' : (isCurrentPhase ? '🔥 ' : '📋 ')}${esc(phase)}</span>
                  ${isAllDone ? '<span class="rc-phase-tag rc-phase-tag-done">全部完成</span>' : ''}
                  ${isCurrentPhase ? '<span class="rc-phase-tag rc-phase-tag-active">当前阶段</span>' : ''}
                </span>
                <span class="rc-badge">${phaseDone} / ${list.length}${isCollapsed ? ' · 点击展开' : ''}</span>
              </button>
              <div class="rc-phase-body">
                ${list.map((t) => {
                  const isNext = nextTask && t.id === nextTask.id;
                  return `
                    <div id="task-row-${esc(t.id)}" class="rc-task-row ${t.status === 'done' ? 'done' : ''} ${isNext ? 'is-next' : ''}">
                      <input type="checkbox" class="rc-task-check" data-tid="${esc(t.id)}" ${t.status === 'done' ? 'checked' : ''} />
                      <div class="rc-task-body">
                        <div class="rc-task-title">
                          ${isNext ? `<span class="rc-next-inline-badge">${t.status === 'in_progress' ? '🔥 当前推进' : '👉 下一项'}</span>` : ''}
                          <span style="color:var(--rc-text-sub);margin-right:6px;">${esc(t.id)}</span>${esc(t.title)}
                        </div>
                        ${t.note ? `<div class="rc-task-note">${esc(t.note)}</div>` : ''}
                        <div class="rc-task-meta">
                          <button class="rc-status-pill rc-status-${esc(t.status)}" data-cycle="${esc(t.id)}" type="button" title="点击切换状态">${statusLabel[t.status] || t.status}</button>
                          <span class="rc-badge">${esc(t.priority || 'P1')}</span>
                          <span class="rc-badge">👤 ${esc(t.owner || '未指派')}</span>
                        </div>
                      </div>
                    </div>
                  `;
                }).join('')}
              </div>
            </div>
          `;
        }).join('') || '<div class="rc-card" style="text-align:center;color:var(--rc-text-sub);">当前筛选下没有任务</div>'}
      </div>
    `;

    const btnNextLocate = el.querySelector('#btn-next-locate');
    if (btnNextLocate && nextTask) {
      btnNextLocate.addEventListener('click', () => {
        state.phaseExpanded[nextTask.phase] = true;
        renderTasksPanel();
        const row = el.querySelector(`#task-row-${CSS.escape(nextTask.id)}`);
        if (row) row.scrollIntoView({ behavior: 'smooth', block: 'center' });
      });
    }
    const btnNextDone = el.querySelector('#btn-next-done');
    if (btnNextDone && nextTask) {
      btnNextDone.addEventListener('click', async () => {
        nextTask.status = 'done';
        renderTasksPanel();
        await persistTasks();
      });
    }
    const btnToggleDone = el.querySelector('#btn-toggle-done-phases');
    if (btnToggleDone) {
      btnToggleDone.addEventListener('click', () => {
        const expand = !anyDoneExpanded;
        for (const ph of completedPhaseNames) state.phaseExpanded[ph] = expand;
        renderTasksPanel();
      });
    }
    el.querySelectorAll('.rc-phase-toggle').forEach((btn) => {
      btn.addEventListener('click', () => {
        const ph = btn.dataset.phase;
        const groupEl = btn.closest('.rc-phase-group');
        const currentlyCollapsed = groupEl && groupEl.classList.contains('is-collapsed');
        state.phaseExpanded[ph] = currentlyCollapsed;
        renderTasksPanel();
      });
    });

    el.querySelector('#task-phase-filter').addEventListener('change', (e) => { state.taskPhaseFilter = e.target.value; renderTasksPanel(); });
    el.querySelector('#task-status-filter').addEventListener('change', (e) => { state.taskStatusFilter = e.target.value; renderTasksPanel(); });
    el.querySelectorAll('.rc-task-check').forEach((chk) => {
      chk.addEventListener('change', async () => {
        const t = tasks.find((x) => x.id === chk.dataset.tid);
        if (!t) return;
        t.status = chk.checked ? 'done' : 'todo';
        renderTasksPanel();
        await persistTasks();
      });
    });
    el.querySelectorAll('[data-cycle]').forEach((btn) => {
      btn.addEventListener('click', async () => {
        const order = ['todo', 'in_progress', 'done', 'blocked'];
        const t = tasks.find((x) => x.id === btn.dataset.cycle);
        if (!t) return;
        t.status = order[(order.indexOf(t.status) + 1) % order.length];
        renderTasksPanel();
        await persistTasks();
      });
    });
    el.querySelector('#btn-add-task').addEventListener('click', () => {
      openModal('新建重制任务', `
        <div class="rc-form-row"><label>任务标题 *</label><input id="nt-title" class="rc-input" placeholder="例如：搭建彩虹城堡 3D 灯光白盒" /></div>
        <div class="rc-form-row"><label>所属阶段</label><input id="nt-phase" class="rc-input" value="M2 HD-2D 垂直切片" /></div>
        <div class="rc-grid-2">
          <div class="rc-form-row"><label>优先级</label><select id="nt-prio" class="rc-select"><option value="P0">P0</option><option value="P1" selected>P1</option><option value="P2">P2</option></select></div>
          <div class="rc-form-row"><label>负责人</label><input id="nt-owner" class="rc-input" value="Lizi + AI" /></div>
        </div>
        <div class="rc-form-row"><label>说明备注</label><textarea id="nt-note" class="rc-textarea" rows="3"></textarea></div>
        <div style="display:flex;justify-content:flex-end;gap:8px;margin-top:12px;">
          <button id="nt-cancel" class="rc-btn" type="button">取消</button>
          <button id="nt-save" class="rc-btn rc-btn-primary" type="button">添加任务</button>
        </div>
      `, (body) => {
        body.querySelector('#nt-cancel').addEventListener('click', closeModal);
        body.querySelector('#nt-save').addEventListener('click', async () => {
          const title = body.querySelector('#nt-title').value.trim();
          if (!title) { showToast('请填写任务标题'); return; }
          let maxN = 0;
          for (const x of tasks) {
            const m = String(x.id).match(/(\d+)$/);
            if (m) maxN = Math.max(maxN, parseInt(m[1], 10));
          }
          tasks.push({
            id: `T-${String(maxN + 1).padStart(3, '0')}`,
            phase: body.querySelector('#nt-phase').value.trim() || 'M2 HD-2D 垂直切片',
            title,
            status: 'todo',
            priority: body.querySelector('#nt-prio').value,
            owner: body.querySelector('#nt-owner').value.trim() || 'Lizi',
            note: body.querySelector('#nt-note').value.trim(),
          });
          closeModal();
          renderTasksPanel();
          await persistTasks();
        });
      });
    });
  }

  // 3. Showcase Panel
  function renderShowcasePanel() {
    const el = $('#panel-showcase');
    const items = (state.showcaseData && state.showcaseData.items) || [];
    el.innerHTML = `
      <div class="rc-toolbar">
        <div class="rc-toolbar-left">
          <strong>对外展示与里程碑陈列室</strong>
          <span class="rc-badge">共 ${items.length} 项 · 实时同步</span>
        </div>
        <div class="rc-toolbar-right">
          <button id="btn-add-showcase" class="rc-btn rc-btn-primary" type="button">＋ 添加成果</button>
        </div>
      </div>

      <div class="rc-grid-3">
        ${items.map((it) => {
          const src = resolveAssetUrl(it.previewAsset);
          const imgCls = isPixelSpritePath(src) ? 'pixel-art' : 'rc-showcase-photo';
          return `
            <article class="rc-card rc-showcase-card">
              <div class="rc-showcase-preview">
                <img src="${esc(src)}" alt="${esc(it.title)}" class="${imgCls}" loading="lazy" />
              </div>
              <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;">
                <span class="rc-badge rc-badge-gold">${esc(it.category || '成果')}</span>
                <span class="rc-badge">${esc(it.status || '最新')} · ${esc(it.date || '')}</span>
              </div>
              <h3 style="margin:0;font-size:1.05rem;">${esc(it.title)}</h3>
              <p style="margin:0;color:var(--rc-text-sub);flex:1;">${esc(it.summary)}</p>
              <div style="display:flex;flex-wrap:wrap;gap:5px;">
                ${(it.tags || []).map((tg) => `<span class="rc-badge">#${esc(tg)}</span>`).join('')}
              </div>
              ${it.actionTab ? `<button class="rc-btn rc-btn-secondary sh-jump" data-tab="${esc(it.actionTab)}" data-payload="${esc(JSON.stringify(it.actionPayload || {}))}" type="button">立即体验 / 查看 →</button>` : ''}
            </article>
          `;
        }).join('')}
      </div>
    `;

    el.querySelectorAll('.sh-jump').forEach((btn) => {
      btn.addEventListener('click', () => {
        let payload = {};
        try { payload = JSON.parse(btn.dataset.payload || '{}'); } catch (e) {}
        switchTab(btn.dataset.tab, payload);
      });
    });

    el.querySelector('#btn-add-showcase').addEventListener('click', () => {
      const canUpload = Boolean(oaAssets && typeof oaAssets.upload === 'function');
      openModal('添加演示陈列室条目', `
        <div class="rc-form-row"><label for="sh-title">标题 *</label><input id="sh-title" class="rc-input" placeholder="例如：彩虹城堡主城 HD-2D 光影测试" /></div>
        <div class="rc-grid-2">
          <div class="rc-form-row"><label for="sh-cat">分类</label><input id="sh-cat" class="rc-input" value="HD-2D 实机" /></div>
          <div class="rc-form-row"><label for="sh-st">状态</label><input id="sh-st" class="rc-input" value="可演示" /></div>
        </div>
        ${canUpload ? `
        <div class="rc-form-row">
          <label for="sh-file">上传预览截图（可选，支持 PNG / JPG / WebP）</label>
          <input id="sh-file" type="file" accept="image/*" class="rc-input" />
        </div>
        ` : ''}
        <div class="rc-form-row"><label for="sh-sum">展示说明 *</label><textarea id="sh-sum" class="rc-textarea" rows="3"></textarea></div>
        <div class="rc-form-row"><label for="sh-tags">标签（逗号分隔）</label><input id="sh-tags" class="rc-input" value="Unity 6, URP, HD-2D" /></div>
        <div style="display:flex;justify-content:flex-end;gap:8px;margin-top:12px;">
          <button id="sh-cancel" class="rc-btn" type="button">取消</button>
          <button id="sh-save" class="rc-btn rc-btn-primary" type="button">发布上墙</button>
        </div>
      `, (body) => {
        body.querySelector('#sh-cancel').addEventListener('click', closeModal);
        const saveBtn = body.querySelector('#sh-save');
        saveBtn.addEventListener('click', async () => {
          const title = body.querySelector('#sh-title').value.trim();
          const summary = body.querySelector('#sh-sum').value.trim();
          if (!title || !summary) { showToast('标题和说明必填'); return; }

          let previewAsset = 'assets/game/sprite/30.png';
          const fileInput = body.querySelector('#sh-file');
          const pickedFile = fileInput && fileInput.files && fileInput.files[0];
          if (pickedFile && oaAssets) {
            saveBtn.disabled = true;
            saveBtn.textContent = '上传截图中...';
            try {
              const up = await oaAssets.upload(pickedFile);
              if (up && up.url) previewAsset = up.url;
            } catch (err) {
              saveBtn.disabled = false;
              saveBtn.textContent = '发布上墙';
              showToast(`图片上传失败：${(err && err.message) || '请重试'}`);
              return;
            }
          }

          let maxN = 0;
          for (const x of items) {
            const m = String(x.id || '').match(/(\d+)$/);
            if (m) maxN = Math.max(maxN, parseInt(m[1], 10));
          }
          items.unshift({
            id: `SH-${String(maxN + 1).padStart(3, '0')}`,
            category: body.querySelector('#sh-cat').value.trim() || '项目新成果',
            title,
            date: new Date().toISOString().slice(0, 10),
            status: body.querySelector('#sh-st').value.trim() || '最新',
            summary,
            previewAsset,
            tags: body.querySelector('#sh-tags').value.split(/[,，]/).map((s) => s.trim()).filter(Boolean),
          });
          closeModal();
          renderShowcasePanel();
          await persistShowcase();
        });
      });
    });
  }

  // 4. Codex & Battle Simulator (Separated Shell + List so search never wipes input focus or lags!)
  function renderCodexShell() {
    const el = $('#panel-codex');
    if (!state.core) return;
    const subTabs = [
      { id: 'heroes', label: '🗡️ 角色 (6)' },
      { id: 'monsters', label: '👹 怪物 (64)' },
      { id: 'items', label: '🎒 道具装备 (175)' },
      { id: 'sim', label: '⚔️ 战斗模拟' },
    ];

    let filterHtml = '';
    if (state.codexSubTab === 'monsters') {
      filterHtml = `<input id="cx-q" class="rc-input" placeholder="搜索怪物/Boss..." value="${esc(state.codexSearch)}" />`;
    } else if (state.codexSubTab === 'items') {
      const cats = [
        { v: 'all', l: '全部分类' },
        { v: 'consume', l: '消耗品' },
        { v: 'equip', l: '装备 (82)' },
        { v: 'magic', l: '魔法/技能 (49)' },
        { v: 'key', l: '剧情特殊 (26)' },
      ];
      filterHtml = `
        <select id="cx-type" class="rc-select">${cats.map((c) => `<option value="${c.v}" ${state.codexItemType === c.v ? 'selected' : ''}>${c.l}</option>`).join('')}</select>
        <input id="cx-q" class="rc-input" placeholder="搜索道具/装备/技能..." value="${esc(state.codexSearch)}" />
      `;
    }

    el.innerHTML = `
      <div class="rc-toolbar">
        <div class="rc-toolbar-left">
          ${subTabs.map((t) => `<button class="rc-btn ${state.codexSubTab === t.id ? 'rc-btn-primary' : ''}" data-csub="${t.id}" type="button">${t.label}</button>`).join('')}
        </div>
        <div class="rc-toolbar-right">${filterHtml}</div>
      </div>
      <div id="codex-body"></div>
    `;

    el.querySelectorAll('[data-csub]').forEach((b) => {
      b.addEventListener('click', () => {
        state.codexSubTab = b.dataset.csub;
        state.codexLimit = PAGE_SIZE;
        renderCodexShell();
      });
    });

    const qInput = el.querySelector('#cx-q');
    if (qInput) {
      let tmr = null;
      qInput.addEventListener('input', () => {
        clearTimeout(tmr);
        tmr = setTimeout(() => {
          state.codexSearch = qInput.value.trim();
          state.codexLimit = PAGE_SIZE;
          renderCodexBody();
        }, 160);
      });
    }
    const typeSel = el.querySelector('#cx-type');
    if (typeSel) {
      typeSel.addEventListener('change', () => {
        state.codexItemType = typeSel.value;
        state.codexLimit = PAGE_SIZE;
        renderCodexBody();
      });
    }

    renderCodexBody();
  }

  function renderCodexBody() {
    const body = $('#codex-body');
    if (!body || !state.core) return;
    const itemMap = new Map(state.core.items.map((x) => [x.id, x]));

    if (state.codexSubTab === 'heroes') {
      const heroes = state.core.properties.filter((p) => p.class_id > 0);
      body.innerHTML = `
        <div class="rc-grid-2">
          ${heroes.map((h) => {
            const lv28 = window.RCBattleSim.simulateHeroAtLevel(h, 28, state.core.learnTable);
            const skills = lv28.skills.map((sid) => itemMap.get(sid) ? itemMap.get(sid).name : `#${sid}`);
            return `
              <div class="rc-card">
                <div style="display:flex;align-items:center;gap:12px;margin-bottom:10px;">
                  <div style="width:68px;height:46px;background:#161b2e;border:1px solid var(--rc-rpg-border);border-radius:8px;display:flex;align-items:center;justify-content:center;">
                    <img src="assets/game/fighter/${h.fighter_img_id}.png" class="pixel-art" style="width:54px;" alt="${esc(h.name)}" />
                  </div>
                  <div>
                    <div style="font-size:1.08rem;font-weight:700;">${esc(h.name)} <span class="rc-badge rc-badge-gold">${esc(h.class_name)}</span></div>
                    <div style="color:var(--rc-text-sub);">ID #${h.id} · 初始 Lv.${h.level} → 满级 Lv.28</div>
                  </div>
                </div>
                <div class="rc-table-wrap">
                  <table class="rc-table">
                    <thead><tr><th>阶段</th><th>HP</th><th>MP</th><th>攻</th><th>防</th><th>速</th></tr></thead>
                    <tbody>
                      <tr><td>初始 Lv.${h.level}</td><td>${h.max_hp}</td><td>${h.max_mp}</td><td>${h.atk}</td><td>${h.def}</td><td>${h.spd}</td></tr>
                      <tr><td><strong>满级 Lv.28</strong></td><td><strong>${lv28.hp}</strong></td><td><strong>${lv28.mp}</strong></td><td><strong>${lv28.atk}</strong></td><td><strong>${lv28.def}</strong></td><td><strong>${lv28.spd}</strong></td></tr>
                    </tbody>
                  </table>
                </div>
                <div style="margin-top:9px;">
                  <span style="color:var(--rc-text-sub);">习得技能（${skills.length}）：</span>
                  ${skills.length ? skills.map((s) => `<span class="rc-badge">${esc(s)}</span>`).join(' ') : '<span class="rc-badge">纯物理无魔法</span>'}
                </div>
              </div>
            `;
          }).join('')}
        </div>
      `;
    } else if (state.codexSubTab === 'monsters') {
      const q = state.codexSearch.toLowerCase();
      const allMons = state.core.properties.filter((p) => !p.class_id && p.name && (!q || `${p.id} ${p.name}`.toLowerCase().includes(q)));
      const slice = allMons.slice(0, state.codexLimit);
      body.innerHTML = `
        <div class="rc-table-wrap">
          <table class="rc-table">
            <thead><tr><th>图鉴</th><th>ID/名称</th><th>HP</th><th>攻/防/速</th><th>EXP / 银币</th><th>AI 行动循环</th><th>掉落</th></tr></thead>
            <tbody>
              ${slice.map((m) => {
                const ai = (m.skills_or_ai || []).map((s) => s === 0 ? '普攻' : (itemMap.get(s) ? itemMap.get(s).name : `#${s}`)).join(' → ');
                const drops = (m.drops || []).map((d) => `${itemMap.get(d.item_id) ? itemMap.get(d.item_id).name : '#' + d.item_id} (${d.chance_pct}%)`).join(', ') || '—';
                return `
                  <tr>
                    <td><img src="assets/game/fighter/${m.fighter_img_id}.png" class="pixel-art" style="height:40px;" loading="lazy" alt="" /></td>
                    <td><strong>#${m.id} ${esc(m.name)}</strong></td>
                    <td>${m.max_hp}</td>
                    <td>${m.atk} / ${m.def} / ${m.spd}</td>
                    <td>${m.exp_or_reward} / ${m.gold_reward}G</td>
                    <td style="max-width:260px;">${esc(ai)}</td>
                    <td>${esc(drops)}</td>
                  </tr>
                `;
              }).join('')}
            </tbody>
          </table>
        </div>
        ${allMons.length > slice.length ? `<div class="rc-pager"><button id="cx-more" class="rc-btn rc-btn-secondary" type="button">加载更多（已显示 ${slice.length} / ${allMons.length}）</button></div>` : ''}
      `;
      const moreBtn = body.querySelector('#cx-more');
      if (moreBtn) moreBtn.addEventListener('click', () => { state.codexLimit += PAGE_SIZE; renderCodexBody(); });
    } else if (state.codexSubTab === 'items') {
      const q = state.codexSearch.toLowerCase();
      const allItems = state.core.items.filter((it) => {
        if (!it.name) return false;
        if (state.codexItemType === 'consume' && !(it.type >= 0 && it.type <= 5)) return false;
        if (state.codexItemType === 'equip' && !(it.type >= 10 && it.type <= 14)) return false;
        if (state.codexItemType === 'magic' && !(it.type >= 20 && it.type <= 25)) return false;
        if (state.codexItemType === 'key' && it.type !== 30) return false;
        if (q && !`${it.id} ${it.name} ${it.desc || ''}`.toLowerCase().includes(q)) return false;
        return true;
      });
      const slice = allItems.slice(0, state.codexLimit);
      body.innerHTML = `
        <div class="rc-table-wrap">
          <table class="rc-table">
            <thead><tr><th>ID</th><th>名称</th><th>分类</th><th>买 / 卖价</th><th>核心数值/效果</th><th>说明</th></tr></thead>
            <tbody>
              ${slice.map((it) => {
                let eff = '—';
                if (it.equip_mods && it.equip_mods.length) {
                  eff = it.equip_mods.map((m) => `${m.stat_name} ${m.value >= 0 ? '+' : ''}${m.value}${m.slot_mode === 2 ? '%' : ''}`).join(', ');
                } else if (it.type >= 20 && it.type <= 25) {
                  eff = `MP:${it.mp_cost || 0} / 威力:${it.power || 0}`;
                } else if (it.hp_delta || it.mp_delta) {
                  eff = `HP+${it.hp_delta || 0} MP+${it.mp_delta || 0}`;
                }
                return `
                  <tr>
                    <td>#${it.id}</td>
                    <td><strong>${esc(it.name)}</strong></td>
                    <td><span class="rc-badge">${esc(it.type_name)}</span></td>
                    <td>${it.price} / ${it.sell_price}G</td>
                    <td>${esc(eff)}</td>
                    <td style="color:var(--rc-text-sub);">${esc(it.desc || '')}</td>
                  </tr>
                `;
              }).join('')}
            </tbody>
          </table>
        </div>
        ${allItems.length > slice.length ? `<div class="rc-pager"><button id="cx-more" class="rc-btn rc-btn-secondary" type="button">加载更多（已显示 ${slice.length} / ${allItems.length}）</button></div>` : ''}
      `;
      const moreBtn = body.querySelector('#cx-more');
      if (moreBtn) moreBtn.addEventListener('click', () => { state.codexLimit += PAGE_SIZE; renderCodexBody(); });
    } else if (state.codexSubTab === 'sim') {
      renderBattleSimulator(body, itemMap);
    }
  }

  function renderBattleSimulator(body, itemMap) {
    const heroes = state.core.properties.filter((p) => p.id >= 1 && p.id <= 5);
    const enemies = state.core.properties.filter((p) => !p.class_id && p.name);
    const hero = heroes.find((h) => h.id === state.simHeroId) || heroes[0];
    const enemy = enemies.find((e) => e.id === state.simEnemyId) || enemies[0];

    const base = window.RCBattleSim.simulateHeroAtLevel(hero, state.simLevel, state.core.learnTable);
    const slotNames = { 10: '武器', 11: '头部', 12: '身体', 13: '手部', 14: '饰品' };
    const chosenEquips = [];
    for (const slot of [10, 11, 12, 13, 14]) {
      const eid = state.simEquips[slot];
      const eq = eid ? itemMap.get(eid) : null;
      if (eq && (eq.class_req === 0 || eq.class_req === hero.class_id)) {
        chosenEquips.push(eq);
      } else {
        state.simEquips[slot] = 0;
      }
    }
    const finalStats = window.RCBattleSim.applyEquipment(base, chosenEquips);
    const effAtk = finalStats.atk + state.simAtkBuff;
    const effDef = finalStats.def + state.simDefBuff;

    const normDmg = window.RCBattleSim.calcPhysDamage(effAtk, enemy.def, 1);
    const critDmg = window.RCBattleSim.calcPhysDamage(effAtk, enemy.def, 2);
    const expDmg = Math.round(0.93 * (0.93 * normDmg + 0.07 * critDmg));
    const enemyPhys = window.RCBattleSim.calcPhysDamage(enemy.atk, effDef, 1);
    const enemyCrit = window.RCBattleSim.calcPhysDamage(enemy.atk, effDef, 2);
    const ttk = Math.ceil(enemy.max_hp / Math.max(1, expDmg));
    const heroMagics = base.skills.map((sid) => itemMap.get(sid)).filter((s) => s && s.power < 0);

    body.innerHTML = `
      <div class="rc-arena">
        <div class="rc-combatant">
          <img src="assets/game/fighter/${hero.fighter_img_id}.png" class="pixel-art" alt="${esc(hero.name)}" />
          <div style="font-weight:700;margin-top:4px;font-size:1.05rem;">${esc(hero.name)} Lv.${base.lv}</div>
          <div style="font-size:0.88rem;color:#cbd5e1;">HP ${finalStats.hp} · MP ${finalStats.mp} · 攻 ${effAtk} · 防 ${effDef} · 速 ${finalStats.spd}</div>
        </div>
        <div class="rc-vs">VS</div>
        <div class="rc-combatant">
          <img src="assets/game/fighter/${enemy.fighter_img_id}.png" class="pixel-art" alt="${esc(enemy.name)}" />
          <div style="font-weight:700;margin-top:4px;font-size:1.05rem;">${esc(enemy.name)}</div>
          <div style="font-size:0.88rem;color:#cbd5e1;">HP ${enemy.max_hp} · 攻 ${enemy.atk} · 防 ${enemy.def} · 速 ${enemy.spd}</div>
        </div>
      </div>

      <div class="rc-grid-2">
        <div class="rc-card">
          <div class="rc-section-title">参战配置（1:1 原版公式）</div>
          <div class="rc-grid-2">
            <div class="rc-form-row">
              <label>我方角色</label>
              <select id="sim-hero" class="rc-select">${heroes.map((h) => `<option value="${h.id}" ${h.id === hero.id ? 'selected' : ''}>${esc(h.name)} (${esc(h.class_name)})</option>`).join('')}</select>
            </div>
            <div class="rc-form-row">
              <label>敌方目标</label>
              <select id="sim-enemy" class="rc-select">${enemies.map((e) => `<option value="${e.id}" ${e.id === enemy.id ? 'selected' : ''}>#${e.id} ${esc(e.name)} (HP:${e.max_hp})</option>`).join('')}</select>
            </div>
          </div>
          <div class="rc-form-row">
            <label>角色等级：<strong>Lv.${base.lv}</strong>（升下级需 ${base.nextExp} EXP）</label>
            <input id="sim-lv" type="range" min="${hero.level}" max="28" value="${base.lv}" />
          </div>
          <div class="rc-grid-2">
            ${[10, 11, 12, 13, 14].map((slot) => {
              const opts = state.core.items.filter((it) => it.type === slot && (it.class_req === 0 || it.class_req === hero.class_id));
              return `
                <div class="rc-form-row">
                  <label>${slotNames[slot]}</label>
                  <select class="rc-select sim-eq" data-slot="${slot}">
                    <option value="0">无装备</option>
                    ${opts.map((o) => `<option value="${o.id}" ${state.simEquips[slot] === o.id ? 'selected' : ''}>${esc(o.name)}</option>`).join('')}
                  </select>
                </div>
              `;
            }).join('')}
          </div>
          <div class="rc-grid-2">
            <div class="rc-form-row">
              <label>攻击 Buff</label>
              <select id="sim-abuff" class="rc-select">
                <option value="0" ${state.simAtkBuff === 0 ? 'selected' : ''}>无</option>
                <option value="28" ${state.simAtkBuff === 28 ? 'selected' : ''}>愤怒一击 (+28)</option>
                <option value="80" ${state.simAtkBuff === 80 ? 'selected' : ''}>会心一击 (+80)</option>
                <option value="140" ${state.simAtkBuff === 140 ? 'selected' : ''}>致命一击 (+140)</option>
                <option value="250" ${state.simAtkBuff === 250 ? 'selected' : ''}>追魂一击 (+250)</option>
              </select>
            </div>
            <div class="rc-form-row">
              <label>防御 Buff</label>
              <select id="sim-dbuff" class="rc-select">
                <option value="0" ${state.simDefBuff === 0 ? 'selected' : ''}>无</option>
                <option value="20" ${state.simDefBuff === 20 ? 'selected' : ''}>一级防御 (+20)</option>
                <option value="35" ${state.simDefBuff === 35 ? 'selected' : ''}>二级防御 (+35)</option>
                <option value="60" ${state.simDefBuff === 60 ? 'selected' : ''}>三级防御 (+60)</option>
              </select>
            </div>
          </div>
        </div>

        <div class="rc-card">
          <div class="rc-section-title">实时公式验算结果</div>
          <div class="rc-kpi-row">
            <div class="rc-kpi"><div class="rc-kpi-val">${normDmg}</div><div class="rc-kpi-label">普攻伤害 (93%命中)</div></div>
            <div class="rc-kpi"><div class="rc-kpi-val">${critDmg}</div><div class="rc-kpi-label">奋力攻击 (7%×2)</div></div>
            <div class="rc-kpi"><div class="rc-kpi-val">${ttk} 回合</div><div class="rc-kpi-label">期望普攻击杀回合</div></div>
          </div>
          <div class="rc-rpg-box">
            <div><span class="rc-rpg-speaker">先手判定：</span>${finalStats.spd >= enemy.spd ? `我方先手（速 ${finalStats.spd} ≥ ${enemy.spd}）` : `敌方先手（速 ${enemy.spd} > ${finalStats.spd}）`}</div>
            <div><span class="rc-rpg-speaker">敌方普攻反击：</span>普通 ${enemyPhys} 点 / 暴击 ${enemyCrit} 点（可抗约 ${Math.ceil(finalStats.hp / Math.max(1, enemyPhys))} 击）</div>
            <div><span class="rc-rpg-speaker">源码公式：</span><code>max(1, floor((ATK - DEF) * 13 * crit / 10))</code></div>
          </div>
          <div class="rc-section-title" style="margin-top:10px;">已解锁攻击魔法伤害</div>
          ${heroMagics.length ? `
            <div class="rc-table-wrap">
              <table class="rc-table">
                <thead><tr><th>魔法</th><th>MP</th><th>基础威力</th><th>对 ${esc(enemy.name)} 实伤</th></tr></thead>
                <tbody>
                  ${heroMagics.map((mg) => `<tr><td>${esc(mg.name)}</td><td>${mg.mp_cost}</td><td>${Math.abs(mg.power)}</td><td><strong>${window.RCBattleSim.calcMagicDamage(mg.power, enemy.def)}</strong></td></tr>`).join('')}
                </tbody>
              </table>
            </div>
          ` : '<div style="color:var(--rc-text-sub);">当前等级暂无攻击魔法</div>'}
        </div>
      </div>
    `;

    body.querySelector('#sim-hero').addEventListener('change', (e) => {
      state.simHeroId = parseInt(e.target.value, 10);
      const nh = heroes.find((x) => x.id === state.simHeroId);
      if (nh && state.simLevel < nh.level) state.simLevel = nh.level;
      renderCodexBody();
    });
    body.querySelector('#sim-enemy').addEventListener('change', (e) => { state.simEnemyId = parseInt(e.target.value, 10); renderCodexBody(); });
    body.querySelector('#sim-lv').addEventListener('change', (e) => { state.simLevel = parseInt(e.target.value, 10); renderCodexBody(); });
    body.querySelectorAll('.sim-eq').forEach((sel) => {
      sel.addEventListener('change', () => { state.simEquips[parseInt(sel.dataset.slot, 10)] = parseInt(sel.value, 10); renderCodexBody(); });
    });
    body.querySelector('#sim-abuff').addEventListener('change', (e) => { state.simAtkBuff = parseInt(e.target.value, 10); renderCodexBody(); });
    body.querySelector('#sim-dbuff').addEventListener('change', (e) => { state.simDefBuff = parseInt(e.target.value, 10); renderCodexBody(); });
  }

  // 5. Story Bible, Chapter-by-Chapter Screenplay Reader & Transcript Search
  function formatStoryText(str) {
    let s = esc(str || '');
    s = s.replace(/\\b(.*?)\\c/g, '<strong>$1</strong>');
    s = s.replace(/\\b/g, '<strong>').replace(/\\c/g, '</strong>');
    s = s.replace(/\\n|\|/g, '<br/>');
    return s;
  }

  function renderAvatarHtml(avatar, speaker) {
    if (avatar && avatar.kind === 'sprite' && avatar.id) {
      return `
        <div class="rc-script-avatar" title="${esc(speaker)}">
          <div class="rc-avatar-sprite-crop">
            <img src="assets/game/sprite/${avatar.id}.png" alt="${esc(speaker)}" loading="lazy" />
          </div>
        </div>
      `;
    }
    if (avatar && avatar.kind === 'fighter' && avatar.id) {
      return `
        <div class="rc-script-avatar" title="${esc(speaker)}">
          <img class="rc-avatar-fighter-img" src="assets/game/fighter/${avatar.id}.png" alt="${esc(speaker)}" loading="lazy" />
        </div>
      `;
    }
    const ch = (speaker || '旁').slice(0, 1);
    return `<div class="rc-script-avatar"><span class="rc-avatar-fallback">${esc(ch)}</span></div>`;
  }

  function renderStoryEntryHtml(entry) {
    if (!entry) return '';
    if (entry.type === 'black') {
      if (entry.isTitle) {
        return `<div class="rc-avg-titlecard">✦ ${formatStoryText(entry.text)} ✦</div>`;
      }
      const paras = (entry.paragraphs && entry.paragraphs.length ? entry.paragraphs : [entry.text]).filter(Boolean);
      // Split out trailing short scene-transition cue like "彩虹城堡内"
      const mainParas = [];
      const cues = [];
      paras.forEach((p) => {
        const clean = p.trim();
        if (clean.length <= 8 && (clean.endsWith('内') || clean === '．．．' || clean === '……')) {
          cues.push(clean);
        } else {
          mainParas.push(clean);
        }
      });
      let html = '';
      if (mainParas.length) {
        html += `
          <div class="rc-avg-narration">
            <div class="rc-avg-narration-tag">旁白</div>
            ${mainParas.map((p) => `<p>${formatStoryText(p)}</p>`).join('')}
          </div>
        `;
      }
      cues.forEach((c) => {
        if (c !== '．．．' && c !== '……') {
          html += `<div class="rc-avg-stagecue">── ${esc(c)} ──</div>`;
        }
      });
      return html;
    }
    if (entry.type === 'credits') {
      const lines = entry.lines || [];
      return `
        <div class="rc-avg-credits">
          <div class="rc-avg-credits-title">✦ 原作制作人员名单（2006 简乐互动）✦</div>
          ${lines.map((l) => `<div>${esc(l)}</div>`).join('')}
        </div>
      `;
    }
    if (entry.type === 'say') {
      return renderAvgTurnHtml(entry, [entry.text]);
    }
    if (entry.type === 'choose') {
      const opts = (entry.options || []).map((o) => `<span class="rc-badge rc-badge-gold">▸ ${esc(o)}</span>`).join('');
      return `
        <div class="rc-script-choice">
          <strong>🔀 玩家抉择：</strong>
          ${entry.prompt ? `<span>${esc(entry.prompt)}</span>` : ''}
          ${opts}
        </div>
      `;
    }
    if (entry.type === 'fight') {
      const enemies = entry.enemies || [];
      const firstBoss = enemies.find((e) => e.id >= 8) || enemies[0];
      const badges = [];
      if (!entry.loseGO) badges.push('<span class="rc-badge" style="background:rgba(245,197,66,0.22);color:#fde047;">剧情战（战败不结束）</span>');
      if (!entry.canRun) badges.push('<span class="rc-badge" style="background:rgba(239,71,111,0.22);color:#fda4af;">不可逃跑</span>');
      const allDrops = [];
      enemies.forEach((e) => {
        (e.drops || []).forEach((d) => {
          allDrops.push(`<span class="rc-badge ${d.isGem ? 'rc-badge-gold' : ''}">${d.isGem ? '💎 ' : '🎁 '}${esc(d.name)} (${d.chance}%)</span>`);
        });
      });
      return `
        <div class="rc-script-fight">
          <div class="rc-fight-head">
            <div class="rc-fight-title">⚔️ 剧情战斗 ${badges.join(' ')}</div>
            ${firstBoss ? `<button class="rc-btn rc-btn-sm rc-btn-secondary st-to-sim" data-eid="${firstBoss.id}" type="button">⚔️ 去战斗模拟器试打</button>` : ''}
          </div>
          <div class="rc-fight-enemies">
            ${enemies.map((e) => `
              <div class="rc-fight-enemy-pill">
                ${e.fighter ? `<img src="assets/game/fighter/${e.fighter}.png" alt="${esc(e.name)}" loading="lazy" />` : ''}
                <div>
                  <div style="font-weight:700;">${esc(e.name)}</div>
                  <div style="font-size:0.78rem;opacity:0.82;">HP ${e.hp} · ATK ${e.atk} · DEF ${e.def}</div>
                </div>
              </div>
            `).join('')}
          </div>
          ${allDrops.length ? `<div style="display:flex;flex-wrap:wrap;gap:6px;align-items:center;font-size:0.84rem;"><span style="opacity:0.8;">战利品掉落：</span>${allDrops.join('')}</div>` : ''}
        </div>
      `;
    }
    if (entry.type === 'milestone') {
      const icon = entry.kind === 'gem' ? '💎' : entry.kind === 'join' ? '🤝' : entry.kind === 'gold' ? '🪙' : '🎒';
      const dot = entry.color ? `<span class="rc-ch-dot" style="background:${esc(entry.color)};width:12px;height:12px;"></span>` : '';
      return `
        <div class="rc-script-milestone kind-${esc(entry.kind || 'item')}">
          <span>${icon}</span>${dot}<span>${esc(entry.label)}</span>
        </div>
      `;
    }
    if (entry.type === 'branch') {
      const inner = renderStoryEntriesFlow(entry.items || []);
      return `
        <div class="rc-script-branch">
          <div class="rc-script-branch-label">↳ ${esc(entry.label)}</div>
          ${inner}
        </div>
      `;
    }
    return '';
  }

  function renderAvgTurnHtml(meta, texts) {
    const isHero = meta.role === 'hero';
    const sideCls = isHero ? 'side-right' : 'side-left';
    const roleCls = meta.role ? `role-${meta.role}` : 'role-npc';
    const roleTag = meta.role === 'boss'
      ? '<span class="rc-badge" style="background:rgba(239,71,111,0.2);color:#ef476f;">BOSS</span>'
      : '';
    return `
      <div class="rc-avg-turn ${sideCls} ${roleCls}">
        ${renderAvatarHtml(meta.avatar, meta.speaker)}
        <div class="rc-avg-turn-body">
          <div class="rc-script-speaker"><span>${esc(meta.speaker)}</span>${roleTag}</div>
          <div class="rc-avg-bubble">
            ${texts.map((t) => `<p>${formatStoryText(t)}</p>`).join('')}
          </div>
        </div>
      </div>
    `;
  }

  // Group consecutive same-speaker dialogues into one AVG speech bubble,
  // and compact consecutive item/gold milestones into a single badge strip.
  function renderStoryEntriesFlow(entries) {
    const out = [];
    let i = 0;
    const list = entries || [];
    while (i < list.length) {
      const cur = list[i];
      if (cur.type === 'say') {
        const texts = [cur.text];
        let j = i + 1;
        while (j < list.length && list[j].type === 'say' && list[j].speaker === cur.speaker) {
          texts.push(list[j].text);
          j += 1;
        }
        out.push(renderAvgTurnHtml(cur, texts));
        i = j;
        continue;
      }
      if (cur.type === 'milestone' && (cur.kind === 'item' || cur.kind === 'gold')) {
        const pack = [cur];
        let j = i + 1;
        while (j < list.length && list[j].type === 'milestone' && (list[j].kind === 'item' || list[j].kind === 'gold')) {
          pack.push(list[j]);
          j += 1;
        }
        if (pack.length >= 2) {
          out.push(`
            <div class="rc-milestone-strip">
              <strong style="color:var(--rc-text-sub);">🎒 获得补给/装备：</strong>
              ${pack.map((m) => `<span class="rc-badge">${m.kind === 'gold' ? '🪙 ' : '📦 '}${esc(m.label.replace(/^获得(道具|银币)：/, ''))}</span>`).join('')}
            </div>
          `);
          i = j;
          continue;
        }
      }
      out.push(renderStoryEntryHtml(cur));
      i += 1;
    }
    return out.join('');
  }

  function buildTheaterSlides(ch) {
    const slides = [];
    function pushEntry(beat, beatIdx, entry, branchLabel) {
      if (!entry) return;
      if (entry.type === 'black') {
        if (entry.isTitle) {
          slides.push({ kind: 'title', beat, beatIdx, branchLabel, text: entry.text });
        } else {
          const paras = (entry.paragraphs && entry.paragraphs.length ? entry.paragraphs : [entry.text]).filter(Boolean);
          paras.forEach((p) => {
            if (p !== '．．．' && p !== '……') {
              slides.push({ kind: 'narration', beat, beatIdx, branchLabel, text: p });
            }
          });
        }
      } else if (entry.type === 'say') {
        slides.push({
          kind: 'say',
          beat,
          beatIdx,
          branchLabel,
          speaker: entry.speaker,
          text: entry.text,
          avatar: entry.avatar,
          role: entry.role || 'npc',
        });
      } else if (entry.type === 'fight') {
        slides.push({ kind: 'fight', beat, beatIdx, branchLabel, entry });
      } else if (entry.type === 'choose') {
        slides.push({ kind: 'choose', beat, beatIdx, branchLabel, entry });
      } else if (entry.type === 'milestone' && (entry.kind === 'gem' || entry.kind === 'join')) {
        slides.push({ kind: 'milestone', beat, beatIdx, branchLabel, entry });
      } else if (entry.type === 'credits') {
        slides.push({ kind: 'credits', beat, beatIdx, branchLabel, lines: entry.lines || [] });
      } else if (entry.type === 'branch') {
        (entry.items || []).forEach((sub) => pushEntry(beat, beatIdx, sub, entry.label));
      }
    }
    (ch.beats || []).forEach((b, idx) => {
      (b.entries || []).forEach((e) => pushEntry(b, idx, e, ''));
    });
    return slides;
  }

  function renderVnActorSprite(actor) {
    if (!actor || !actor.avatar) return '';
    const av = actor.avatar;
    if (av.kind === 'sprite' && av.id) {
      return `<div class="rc-vn-sprite-3x"><img src="assets/game/sprite/${av.id}.png" alt="${esc(actor.speaker)}" /></div>`;
    }
    if (av.kind === 'fighter' && av.id) {
      return `<img class="rc-vn-fighter-lg" src="assets/game/fighter/${av.id}.png" alt="${esc(actor.speaker)}" />`;
    }
    return '';
  }

  function renderStoryShell() {
    const el = $('#panel-story');
    if (!state.core) return;
    const views = [
      { id: 'reader', label: '📖 分章剧本阅读' },
      { id: 'guide', label: '🌟 总览与彩蛋' },
      { id: 'transcript', label: '🔍 全场景检索' },
      { id: 'flags', label: '🚩 154 事件标记' },
    ];

    let toolHtml = '';
    if (state.storyView === 'reader') {
      toolHtml = `
        <div class="rc-btn-group" style="display:flex;gap:6px;">
          <button class="rc-btn rc-btn-sm ${state.storyReadMode === 'stream' ? 'rc-btn-primary' : ''}" data-rmode="stream" type="button">💬 AVG 对话流</button>
          <button class="rc-btn rc-btn-sm ${state.storyReadMode === 'theater' ? 'rc-btn-primary' : ''}" data-rmode="theater" type="button">🎬 AVG 剧场（逐句演）</button>
        </div>
      `;
    } else if (state.storyView === 'transcript') {
      toolHtml = `
        <select id="st-scene-sel" class="rc-select">
          <option value="0" ${state.storySceneId === 0 ? 'selected' : ''}>全部场景（按关键词检索）</option>
          ${state.core.scenes.filter((s) => s.dialogues.length).map((s) => `<option value="${s.id}" ${state.storySceneId === s.id ? 'selected' : ''}>#${s.id} ${esc(s.name)} (${s.dialogues.length})</option>`).join('')}
        </select>
        <input id="st-query" class="rc-input" placeholder="搜台词，如 索蒙 / 馒头 / 策划..." value="${esc(state.storyQuery)}" />
      `;
    } else if (state.storyView === 'flags') {
      toolHtml = `<input id="fl-q" class="rc-input" placeholder="搜索 event ID 或 scene 编号..." value="${esc(state.storyQuery)}" />`;
    }

    el.innerHTML = `
      <div class="rc-toolbar">
        <div class="rc-toolbar-left">
          ${views.map((v) => `<button class="rc-btn ${state.storyView === v.id ? 'rc-btn-primary' : ''}" data-sv="${v.id}" type="button">${v.label}</button>`).join('')}
        </div>
        <div class="rc-toolbar-right">${toolHtml}</div>
      </div>
      <div id="story-body"></div>
    `;

    el.querySelectorAll('[data-sv]').forEach((b) => {
      b.addEventListener('click', async () => {
        state.storyView = b.dataset.sv;
        state.storyLimit = 30;
        if (state.storyView === 'reader' && !state.storyChapters) {
          await ensureStoryChaptersLoaded();
        }
        renderStoryShell();
      });
    });

    el.querySelectorAll('[data-rmode]').forEach((b) => {
      b.addEventListener('click', () => {
        state.storyReadMode = b.dataset.rmode;
        try { localStorage.setItem('rc_story_read_mode', state.storyReadMode); } catch (e) {}
        renderStoryShell();
      });
    });

    const scSel = el.querySelector('#st-scene-sel');
    if (scSel) {
      scSel.addEventListener('change', () => {
        state.storySceneId = parseInt(scSel.value, 10);
        state.storyLimit = 30;
        renderStoryBody();
      });
    }
    const qEl = el.querySelector('#st-query') || el.querySelector('#fl-q');
    if (qEl) {
      let tmr = null;
      qEl.addEventListener('input', () => {
        clearTimeout(tmr);
        tmr = setTimeout(() => {
          state.storyQuery = qEl.value.trim();
          state.storyLimit = 30;
          if (state.storyView === 'transcript' && state.storyQuery && state.storySceneId !== 0) {
            state.storySceneId = 0;
            if (scSel) scSel.value = '0';
          }
          renderStoryBody();
        }, 180);
      });
    }

    renderStoryBody();
  }

  function renderStoryBody() {
    const body = $('#story-body');
    if (!body || !state.core) return;

    if (state.storyView === 'reader') {
      if (!state.storyChapters) {
        body.innerHTML = '<div class="rc-card" style="text-align:center;padding:36px;">正在加载分章完整剧本...</div>';
        ensureStoryChaptersLoaded().then(() => {
          if (state.activeTab === 'story' && state.storyView === 'reader') renderStoryBody();
        });
        return;
      }

      const chapters = state.storyChapters.chapters || [];
      let chIdx = chapters.findIndex((c) => c.id === state.storyChapterId);
      if (chIdx < 0) chIdx = 0;
      const ch = chapters[chIdx];
      if (!ch) return;

      const prevCh = chIdx > 0 ? chapters[chIdx - 1] : null;
      const nextCh = chIdx < chapters.length - 1 ? chapters[chIdx + 1] : null;

      const selectChapter = (cid) => {
        state.storyChapterId = cid;
        state.vnIndex = 0;
        try { localStorage.setItem('rc_story_chapter', cid); } catch (e) {}
        renderStoryBody();
        const panel = $('#panel-story');
        if (panel) panel.scrollTop = 0;
      };

      const chStripHtml = `
        <div class="rc-ch-strip">
          ${chapters.map((c) => `
            <button class="rc-ch-pill ${c.id === ch.id ? 'active' : ''}" data-chid="${esc(c.id)}" type="button">
              <div class="rc-ch-pill-top">
                <span class="rc-ch-dot" style="background:${esc(c.gemColor)};"></span>
                <span>${esc(c.num)}</span>
              </div>
              <div class="rc-ch-pill-title">${esc(c.title)}</div>
              <div class="rc-ch-pill-meta">${c.beatCount} 幕 · ${c.lineCount} 句 · ${c.fightCount} 战</div>
            </button>
          `).join('')}
        </div>
      `;

      // MODE B: Interactive AVG Visual Novel Theater
      if (state.storyReadMode === 'theater') {
        const slides = buildTheaterSlides(ch);
        if (!slides.length) {
          body.innerHTML = `${chStripHtml}<div class="rc-card">本章暂无剧场演出数据。</div>`;
          return;
        }
        if (state.vnIndex < 0) state.vnIndex = 0;
        if (state.vnIndex >= slides.length) state.vnIndex = slides.length - 1;
        const cur = slides[state.vnIndex];

        // Determine standing left (NPC/Boss) & right (Hero) actors up to current slide in the same beat
        let leftActor = null;
        let rightActor = null;
        for (let k = 0; k <= state.vnIndex; k += 1) {
          const sl = slides[k];
          if (sl.beat.id !== cur.beat.id) {
            leftActor = null;
            rightActor = null;
            continue;
          }
          if (sl.kind === 'say') {
            if (sl.role === 'hero') rightActor = sl;
            else if (sl.role !== 'system') leftActor = sl;
          }
        }

        const isBossMood = (cur.kind === 'fight') || (cur.kind === 'say' && cur.role === 'boss') || (leftActor && leftActor.role === 'boss');
        const showActors = cur.kind === 'say';
        const leftCls = !showActors || !leftActor
          ? 'hidden-slot'
          : (cur.kind === 'say' && cur.role !== 'hero' ? 'speaking' : 'dimmed');
        const rightCls = !showActors || !rightActor
          ? 'hidden-slot'
          : (cur.kind === 'say' && cur.role === 'hero' ? 'speaking' : 'dimmed');

        let centerHtml = '';
        let nameplate = '旁白';
        let nameplateCls = 'role-narration';
        let boxTextHtml = '';

        if (cur.kind === 'title') {
          centerHtml = `<div class="rc-vn-narration-center" style="font-size:1.3rem;font-weight:800;color:#fde047;letter-spacing:2px;">✦ ${formatStoryText(cur.text)} ✦</div>`;
          nameplate = '幕标';
          boxTextHtml = `<span style="opacity:0.78;">${esc(cur.beat.title)}（点击画面或按空格继续）</span>`;
        } else if (cur.kind === 'narration') {
          centerHtml = `<div class="rc-vn-narration-center">${formatStoryText(cur.text)}</div>`;
          nameplate = '旁白';
          boxTextHtml = `<span style="opacity:0.86;font-style:italic;">${formatStoryText(cur.text)}</span>`;
        } else if (cur.kind === 'say') {
          nameplate = cur.speaker;
          nameplateCls = cur.role === 'boss' ? 'role-boss' : (cur.role === 'hero' ? 'role-hero' : 'role-npc');
          boxTextHtml = formatStoryText(cur.text);
        } else if (cur.kind === 'fight') {
          centerHtml = `<div style="width:100%;max-width:580px;">${renderStoryEntryHtml(cur.entry)}</div>`;
          nameplate = '⚔️ 剧情战斗';
          nameplateCls = 'role-boss';
          const names = (cur.entry.enemies || []).map((e) => e.name).join(' + ');
          boxTextHtml = `遭遇强敌：<strong>${esc(names)}</strong>！可点击上方按钮去战斗模拟器试打，或直接继续看战后剧情。`;
        } else if (cur.kind === 'choose') {
          const opts = (cur.entry.options || []).map((o) => `<span class="rc-badge rc-badge-gold">▸ ${esc(o)}</span>`).join(' ');
          centerHtml = `<div class="rc-vn-narration-center"><strong>🔀 玩家抉择</strong><div style="margin-top:10px;display:flex;gap:8px;justify-content:center;flex-wrap:wrap;">${opts}</div></div>`;
          nameplate = '抉择';
          boxTextHtml = esc(cur.entry.prompt || '做出你的选择……');
        } else if (cur.kind === 'milestone') {
          centerHtml = `<div style="width:100%;max-width:520px;">${renderStoryEntryHtml(cur.entry)}</div>`;
          nameplate = cur.entry.kind === 'gem' ? '💎 彩虹宝石' : '🤝 旅途里程碑';
          nameplateCls = 'role-hero';
          boxTextHtml = esc(cur.entry.label);
        } else if (cur.kind === 'credits') {
          centerHtml = `<div style="width:100%;max-width:460px;">${renderStoryEntryHtml({ type: 'credits', lines: cur.lines })}</div>`;
          nameplate = '🎞️ Staff';
          boxTextHtml = '感谢 2006 年原班制作团队，以及正在开启的 HD-2D 重制新征程。';
        }

        const beatFirstSlideIdx = new Map();
        slides.forEach((sl, idx) => {
          if (!beatFirstSlideIdx.has(sl.beat.id)) beatFirstSlideIdx.set(sl.beat.id, idx);
        });
        const pct = Math.round(((state.vnIndex + 1) / slides.length) * 100);

        body.innerHTML = `
          ${chStripHtml}
          <div class="rc-vn-wrap">
            <div class="rc-vn-topbar">
              <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
                <span class="rc-badge rc-badge-gold">${esc(ch.num)} · 第 ${cur.beatIdx + 1} 幕</span>
                <select id="vn-beat-sel" class="rc-select" style="padding:5px 9px;">
                  ${ch.beats.map((b, i) => `<option value="${beatFirstSlideIdx.get(b.id) || 0}" ${b.id === cur.beat.id ? 'selected' : ''}>${i + 1}. ${esc(b.title)}</option>`).join('')}
                </select>
              </div>
              <div style="display:flex;gap:6px;">
                <button class="rc-btn rc-btn-sm st-to-map" data-sid="${cur.beat.sceneId}" type="button">🗺️ 看地图 #${cur.beat.sceneId}</button>
                <button class="rc-btn rc-btn-sm" id="vn-exit-btn" type="button">💬 切回对话流</button>
              </div>
            </div>

            <div class="rc-vn-stage ${isBossMood ? 'mood-boss' : ''}" id="vn-stage" title="点击舞台推进到下一句（快捷键：空格 / → / ←）">
              <div class="rc-vn-stage-header">
                <span>📍 ${esc(cur.beat.location)}${cur.branchLabel ? ` · ↳ ${esc(cur.branchLabel)}` : ''}</span>
                <span>第 ${state.vnIndex + 1} / ${slides.length} 句</span>
              </div>

              <div class="rc-vn-actors">
                <div class="rc-vn-slot ${leftCls}">
                  ${renderVnActorSprite(leftActor)}
                  ${leftActor ? `<span class="rc-vn-slot-name">${esc(leftActor.speaker)}</span>` : ''}
                </div>
                ${centerHtml ? `<div class="rc-vn-center-overlay">${centerHtml}</div>` : ''}
                <div class="rc-vn-slot ${rightCls}">
                  ${renderVnActorSprite(rightActor)}
                  ${rightActor ? `<span class="rc-vn-slot-name">${esc(rightActor.speaker)}</span>` : ''}
                </div>
              </div>

              <div class="rc-vn-textbox-wrap">
                <div class="rc-vn-nameplate ${nameplateCls}">${esc(nameplate)}</div>
                <div class="rc-vn-textbox">
                  <div class="rc-vn-text">${boxTextHtml}</div>
                  <div class="rc-vn-next-hint">${state.vnIndex < slides.length - 1 ? '▼ 点击或按空格继续' : (nextCh ? '✦ 本章终 · 点右下进入下一章' : '✦ 全剧终')}</div>
                </div>
              </div>
            </div>

            <div class="rc-vn-controls">
              <button class="rc-btn rc-btn-sm" id="vn-prev" type="button" ${state.vnIndex <= 0 ? 'disabled' : ''}>◀ 上一句 (←)</button>
              <div class="rc-vn-progress-bar"><div class="rc-vn-progress-fill" style="width:${pct}%;"></div></div>
              <span style="font-size:0.84rem;color:var(--rc-text-sub);">${state.vnIndex + 1} / ${slides.length}</span>
              ${state.vnIndex < slides.length - 1
                ? `<button class="rc-btn rc-btn-sm rc-btn-primary" id="vn-next" type="button">下一句 (Space / →) ▶</button>`
                : (nextCh ? `<button class="rc-btn rc-btn-sm rc-btn-primary" data-chid="${esc(nextCh.id)}" type="button">下一章：${esc(nextCh.num)} →</button>` : `<span class="rc-badge rc-badge-gold">🎉 全剧终</span>`)}
            </div>
          </div>
        `;

        body.querySelectorAll('[data-chid]').forEach((btn) => btn.addEventListener('click', () => selectChapter(btn.dataset.chid)));
        const sel = body.querySelector('#vn-beat-sel');
        if (sel) {
          sel.addEventListener('change', () => {
            state.vnIndex = parseInt(sel.value, 10) || 0;
            renderStoryBody();
          });
        }
        const exitBtn = body.querySelector('#vn-exit-btn');
        if (exitBtn) {
          exitBtn.addEventListener('click', () => {
            state.storyReadMode = 'stream';
            try { localStorage.setItem('rc_story_read_mode', 'stream'); } catch (e) {}
            renderStoryShell();
          });
        }
        const prevBtn = body.querySelector('#vn-prev');
        if (prevBtn) prevBtn.addEventListener('click', () => { if (state.vnIndex > 0) { state.vnIndex -= 1; renderStoryBody(); } });
        const nextBtn = body.querySelector('#vn-next');
        if (nextBtn) nextBtn.addEventListener('click', () => { if (state.vnIndex < slides.length - 1) { state.vnIndex += 1; renderStoryBody(); } });
        const stage = body.querySelector('#vn-stage');
        if (stage) {
          stage.addEventListener('click', (e) => {
            if (e.target.closest('button')) return;
            if (state.vnIndex < slides.length - 1) {
              state.vnIndex += 1;
              renderStoryBody();
            } else if (nextCh) {
              selectChapter(nextCh.id);
            }
          });
        }
        body.querySelectorAll('.st-to-map').forEach((btn) => btn.addEventListener('click', (e) => { e.stopPropagation(); switchTab('maps', { sceneId: parseInt(btn.dataset.sid, 10) }); }));
        body.querySelectorAll('.st-to-sim').forEach((btn) => btn.addEventListener('click', (e) => { e.stopPropagation(); switchTab('codex', { subTab: 'sim', enemyId: parseInt(btn.dataset.eid, 10) }); }));
        return;
      }

      // MODE A: Clean AVG Dialogue Stream (Left/Right Bubbles + Frameless Editorial Narration)
      const slidesForIdx = buildTheaterSlides(ch);
      const beatStartIndex = new Map();
      slidesForIdx.forEach((sl, idx) => {
        if (!beatStartIndex.has(sl.beat.id)) beatStartIndex.set(sl.beat.id, idx);
      });

      body.innerHTML = `
        ${chStripHtml}

        <section class="rc-ch-hero" style="border-left-color:${esc(ch.gemColor)};">
          <div class="rc-ch-hero-head">
            <h2 class="rc-ch-hero-title">${esc(ch.num)} · ${esc(ch.title)}</h2>
            <div style="display:flex;gap:6px;align-items:center;">
              <span class="rc-badge rc-badge-gold">${esc(ch.gemLabel)}</span>
              <button class="rc-btn rc-btn-sm rc-btn-primary st-play-beat" data-vn-idx="0" type="button">🎬 用 AVG 剧场看本章</button>
            </div>
          </div>
          <div class="rc-ch-hero-sub">${esc(ch.subtitle)}</div>
          <p class="rc-ch-hero-summary">${esc(ch.summary)}</p>
        </section>

        <div class="rc-beat-nav">
          <span style="font-size:0.84rem;font-weight:700;color:var(--rc-text-sub);align-self:center;margin-right:4px;">📑 本章目录：</span>
          ${ch.beats.map((b, i) => `
            <button class="rc-beat-chip" data-beat-jump="${esc(b.id)}" type="button">${i + 1}. ${esc(b.title.split('·')[0].trim())}</button>
          `).join('')}
        </div>

        ${ch.beats.map((b, i) => `
          <article class="rc-beat-card" id="beat-${esc(b.id)}">
            <header class="rc-beat-head">
              <div>
                <div class="rc-beat-title">
                  <span class="rc-beat-num">${i + 1}</span>
                  <span>${esc(b.title)}</span>
                </div>
                <div class="rc-beat-loc">
                  <span>📍 ${esc(b.location)}</span>
                  ${(b.tags || []).map((t) => `<span class="rc-badge">${esc(t)}</span>`).join('')}
                </div>
              </div>
              <div style="display:flex;gap:6px;flex-wrap:wrap;">
                <button class="rc-btn rc-btn-sm st-play-beat" data-vn-idx="${beatStartIndex.get(b.id) || 0}" type="button">▶ 剧场演这幕</button>
                <button class="rc-btn rc-btn-sm st-to-map" data-sid="${b.sceneId}" type="button">🗺️ 看地图 #${b.sceneId}</button>
              </div>
            </header>
            <div class="rc-script-flow">
              ${renderStoryEntriesFlow(b.entries || [])}
            </div>
          </article>
        `).join('')}

        ${ch.townChatter && ch.townChatter.length ? `
          <details class="rc-town-details">
            <summary>🏘️ 本章城镇 NPC 风物闲聊（共 ${ch.townLineCount} 条未在主线出现的居民对白，点击展开）</summary>
            ${ch.townChatter.map((tw) => `
              <div class="rc-town-group">
                <div class="rc-town-group-head">
                  <span>Scene #${tw.sceneId} · ${esc(tw.sceneName)} (${tw.lines.length} 条)</span>
                  <button class="rc-btn rc-btn-sm st-to-map" data-sid="${tw.sceneId}" type="button">🗺️ 查看地图</button>
                </div>
                <div class="rc-script-flow">
                  ${renderStoryEntriesFlow(tw.lines || [])}
                </div>
              </div>
            `).join('')}
          </details>
        ` : ''}

        <footer class="rc-ch-footer-nav">
          <div>
            ${prevCh ? `<button class="rc-btn rc-btn-secondary st-ch-nav" data-chid="${esc(prevCh.id)}" type="button">← 上一章：${esc(prevCh.num)} · ${esc(prevCh.title)}</button>` : '<span></span>'}
          </div>
          <div>
            ${nextCh ? `<button class="rc-btn rc-btn-primary st-ch-nav" data-chid="${esc(nextCh.id)}" type="button">下一章：${esc(nextCh.num)} · ${esc(nextCh.title)} →</button>` : '<span class="rc-badge rc-badge-gold">🎉 已读完全部篇章</span>'}
          </div>
        </footer>
      `;

      body.querySelectorAll('[data-chid]').forEach((btn) => {
        btn.addEventListener('click', () => selectChapter(btn.dataset.chid));
      });
      body.querySelectorAll('[data-beat-jump]').forEach((btn) => {
        btn.addEventListener('click', () => {
          const target = body.querySelector(`#beat-${btn.dataset.beatJump}`);
          if (target) target.scrollIntoView({ behavior: 'smooth', block: 'start' });
        });
      });
      body.querySelectorAll('.st-play-beat').forEach((btn) => {
        btn.addEventListener('click', () => {
          state.vnIndex = parseInt(btn.dataset.vnIdx, 10) || 0;
          state.storyReadMode = 'theater';
          try { localStorage.setItem('rc_story_read_mode', 'theater'); } catch (e) {}
          renderStoryShell();
          const panel = $('#panel-story');
          if (panel) panel.scrollTop = 0;
        });
      });
      body.querySelectorAll('.st-to-map').forEach((btn) => {
        btn.addEventListener('click', () => switchTab('maps', { sceneId: parseInt(btn.dataset.sid, 10) }));
      });
      body.querySelectorAll('.st-to-sim').forEach((btn) => {
        btn.addEventListener('click', () => switchTab('codex', { subTab: 'sim', enemyId: parseInt(btn.dataset.eid, 10) }));
      });
      return;
    }

    if (state.storyView === 'guide') {
      const gemsGuide = [
        ['黄宝石 (#5)', '第一章·太和古城(SC1012)→强盗塔打扎鲁交印章', '第四章黑暗祭坛1(SC1060) 黑暗骑士'],
        ['绿宝石 (#8)', '第一章·布兰卡村(SC1019)→封魔瓶打女巫找小孩', '第四章黑暗祭坛4(SC1063) 黑暗精灵王'],
        ['紫宝石 (#11)', '第二章·安多鲁暗道→魔塔顶(SC1035)打巴拉姆', '第四章黑暗祭坛3(SC1062) 黑暗祭司'],
        ['红宝石 (#13)', '第二章·心灵镜子醒国王→和平宣言换荣誉勋章后门拿', '第四章黑暗祭坛2(SC1061) 黑暗将军'],
        ['橙宝石 (#15)', '第三章·解放萨班帝都→西北神秘山洞深处(SC1052)', '随身保留'],
        ['靛宝石 (#16)', '第三章·矿石打斧头修桥→北方村过桥水井旁(SC1057)', '随身保留'],
        ['蓝宝石 (#17)', '序章阿达追踪未果', '第四章幻天塔顶(SC1073) 最终Boss索蒙100%掉落'],
      ];
      body.innerHTML = `
        <div class="rc-grid-2">
          <div class="rc-card">
            <div class="rc-section-title">五幕主线结构</div>
            <div class="rc-rpg-box"><span class="rc-rpg-speaker">序章·英雄的远征：</span>阿达赴萨班帝都寻蓝宝石，遭魔界四魔神索蒙重创失踪；弟弟阿凯与丽莎请命出征。</div>
            <div class="rc-rpg-box"><span class="rc-rpg-speaker">第一章·内乱的东亚大陆：</span>猎人切亚制火把过亚古山洞；招募雷曼、艾亚集齐 4 人小队，夺回黄、绿宝石。</div>
            <div class="rc-rpg-box"><span class="rc-rpg-speaker">第二章·战乱的西北大陆：</span>调停索比伊与安多鲁战争，魔塔破巴拉姆得紫宝石与心灵镜子，促成和平获红宝石。</div>
            <div class="rc-rpg-box"><span class="rc-rpg-speaker">第三章·谜的西南大陆：</span>解开迪奥斯全境封印，神秘山洞得橙宝石与矿石，打斧修桥获阿达暗留的靛宝石。</div>
            <div class="rc-rpg-box"><span class="rc-rpg-speaker">第四章·中心大陆与结局：</span>神坛四宝石被劫→破四大祭坛→闯幻天塔决战索蒙夺蓝宝石；阿达现身同行赴魔界。</div>
          </div>

          <div class="rc-card">
            <div class="rc-section-title">核心隐藏要素与彩蛋（重制必保留）</div>
            <ul style="padding-left:20px;margin:0 0 12px;line-height:1.7;">
              <li><strong>藏宝图一（鲜花链）</strong>：布兰卡买种子→太和古城育花→金雷克交少女→开 SC1024–1025（闪电剑/镜盾）。</li>
              <li><strong>藏宝图二（疯狂的馒头）</strong>：北方村(SC1030)拿馒头给井边小孩→厨师让路拿图→开 SC1036–1037（破天剑/希望之光）。</li>
              <li><strong>藏宝图三（黑猫解咒）</strong>：精灵村拿树叶→萨班秘屋(SC1056)给猫解咒→开 SC1053–1054（海王剑/降魔杖）。</li>
              <li><strong>幻天塔迷宫与策划者房（SC1075）</strong>：破四祭坛后入塔走 <code>上→上→下→下→左→左</code> 抵 SC1072；走<code>上</code>决战索蒙，走<code>下→上→右</code>进 SC1075 见<strong>策划者</strong>领 6 件终极神装！</li>
              <li><strong>亚辛守护神（SC1017/1040）</strong>：远古神殿入口 HP 9999 / DEF 999 彩蛋守门神。</li>
            </ul>
            <div class="rc-section-title">2006 原创团队名单（SC1077 源码提取）</div>
            <div style="display:flex;flex-wrap:wrap;gap:6px;">
              ${state.core.meta.credits.map((c) => `<span class="rc-badge">${esc(c.role)}：${esc(c.name)}</span>`).join('')}
            </div>
          </div>
        </div>

        <div class="rc-card" style="margin-top:12px;">
          <div class="rc-section-title">七颗彩虹宝石完整流转表</div>
          <div class="rc-table-wrap">
            <table class="rc-table">
              <thead><tr><th>宝石</th><th>初次获取路径</th><th>终章被劫与夺回</th></tr></thead>
              <tbody>
                ${gemsGuide.map((r) => `<tr><td><strong>${r[0]}</strong></td><td>${r[1]}</td><td>${r[2]}</td></tr>`).join('')}
              </tbody>
            </table>
          </div>
        </div>
      `;
    } else if (state.storyView === 'transcript') {
      const q = state.storyQuery.toLowerCase();
      const targetScenes = state.storySceneId === 0
        ? state.core.scenes
        : state.core.scenes.filter((s) => s.id === state.storySceneId);

      const flatMatches = [];
      for (const sc of targetScenes) {
        const matched = sc.dialogues.filter((d) => !q || `${d.speaker} ${d.text}`.toLowerCase().includes(q));
        for (const d of matched) {
          flatMatches.push({ sc, d });
        }
      }

      const slice = flatMatches.slice(0, state.storyLimit);
      // Group visible slice by scene
      const grouped = new Map();
      for (const item of slice) {
        if (!grouped.has(item.sc.id)) grouped.set(item.sc.id, { sc: item.sc, list: [] });
        grouped.get(item.sc.id).list.push(item.d);
      }

      body.innerHTML = Array.from(grouped.values()).map(({ sc, list }) => `
        <div class="rc-card" style="margin-bottom:10px;">
          <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:8px;">
            <strong>Scene #${sc.id} · ${esc(sc.name)}</strong>
            <button class="rc-btn rc-btn-sm st-to-map" data-sid="${sc.id}" type="button">🗺️ 查看地图</button>
          </div>
          ${list.map((d) => `
            <div class="rc-rpg-box">
              <span class="rc-rpg-speaker">${esc(d.speaker)}：</span>
              <span>${formatRpgText(d.text)}</span>
              ${d.options ? `<div style="margin-top:6px;display:flex;gap:6px;">${d.options.map((o) => `<span class="rc-badge rc-badge-gold">▸ ${esc(o)}</span>`).join('')}</div>` : ''}
            </div>
          `).join('')}
        </div>
      `).join('') || '<div class="rc-card" style="text-align:center;color:var(--rc-text-sub);">没有匹配的对白，换个关键词试试</div>';

      if (flatMatches.length > slice.length) {
        body.insertAdjacentHTML('beforeend', `<div class="rc-pager"><button id="st-more" class="rc-btn rc-btn-secondary" type="button">加载更多对白（已显示 ${slice.length} / ${flatMatches.length} 条）</button></div>`);
        body.querySelector('#st-more').addEventListener('click', () => { state.storyLimit += 30; renderStoryBody(); });
      }

      body.querySelectorAll('.st-to-map').forEach((btn) => {
        btn.addEventListener('click', () => switchTab('maps', { sceneId: parseInt(btn.dataset.sid, 10) }));
      });
    } else if (state.storyView === 'flags') {
      const q = state.storyQuery.toLowerCase();
      const allFlags = state.core.flags.filter((f) => !q || `${f.id} ${f.triggered_in.join(' ')} ${f.checked_in.join(' ')}`.toLowerCase().includes(q));
      const slice = allFlags.slice(0, state.storyLimit);
      body.innerHTML = `
        <div class="rc-table-wrap">
          <table class="rc-table">
            <thead><tr><th>Event ID</th><th>可重复</th><th>触发源 (trigger)</th><th>条件判定点 (if event[id])</th></tr></thead>
            <tbody>
              ${slice.map((f) => `
                <tr>
                  <td><strong>event[${f.id}]</strong></td>
                  <td>${f.repeatable ? '是' : '否'}</td>
                  <td>${esc(f.triggered_in.join(', ') || '—')}</td>
                  <td style="color:var(--rc-text-sub);">${esc(f.checked_in.slice(0, 4).join(' ; ') || '—')}</td>
                </tr>
              `).join('')}
            </tbody>
          </table>
        </div>
        ${allFlags.length > slice.length ? `<div class="rc-pager"><button id="fl-more" class="rc-btn rc-btn-secondary" type="button">加载更多（已显示 ${slice.length} / ${allFlags.length}）</button></div>` : ''}
      `;
      const moreBtn = body.querySelector('#fl-more');
      if (moreBtn) moreBtn.addEventListener('click', () => { state.storyLimit += 30; renderStoryBody(); });
    }
  }

  // 6. Assets & MIDI Player Panel
  function playMidiFile(filename) {
    const url = `assets/game/audio/${filename}`;
    window.RCMidiPlayer.play(url).catch((e) => showToast(`MIDI 播放失败: ${e.message}`));
  }

  function renderAssetsPanel() {
    stopSpriteAnim();
    const el = $('#panel-assets');
    if (!state.core) return;

    const tabs = [
      { id: 'sprites', label: '🚶 行走图 (24)' },
      { id: 'fighters', label: '⚔️ 战斗图 (44)' },
      { id: 'effects', label: '✨ 背景特效 (20)' },
      { id: 'mappic', label: '🧱 瓦片UI (13)' },
      { id: 'audio', label: '🎵 16 首 MIDI 试听' },
    ];

    el.innerHTML = `
      <div class="rc-toolbar">
        <div class="rc-toolbar-left">
          ${tabs.map((t) => `<button class="rc-btn ${state.assetsSubTab === t.id ? 'rc-btn-primary' : ''}" data-asub="${t.id}" type="button">${t.label}</button>`).join('')}
        </div>
        <div class="rc-toolbar-right">
          <button id="btn-stop-midi" class="rc-btn rc-btn-sm" type="button">⏹ 停止音乐</button>
        </div>
      </div>
      <div id="assets-body"></div>
    `;

    el.querySelectorAll('[data-asub]').forEach((b) => {
      b.addEventListener('click', () => { state.assetsSubTab = b.dataset.asub; renderAssetsPanel(); });
    });
    el.querySelector('#btn-stop-midi').addEventListener('click', () => window.RCMidiPlayer.stop());

    const body = el.querySelector('#assets-body');
    const imgs = state.core.inventory.images;

    if (state.assetsSubTab === 'audio') {
      const audioDesc = {
        '0.mid': '标题界面 / 中心大陆旅店 / 结局名单 / 隐藏房',
        '1.mid': 'Boss 战 / 剧情强制战',
        '2.mid': '普通暗雷遇敌战斗',
        '3.mid': '战斗胜利 Fanfare',
        '4.mid': '彩虹城堡主城与王宫',
        '5.mid': '王城主题（太和古城 / 索比伊 / 安多鲁 / 解放后萨班）',
        '7.mid': '城镇与村庄（切亚村 / 金雷克 / 布兰卡 / 精灵村）',
        '8.mid': '传送阵神殿',
        '10.mid': '森林与山洞探索',
        '11.mid': '高塔迷宫与幻天塔',
        '12.mid': '亚辛大陆大地图主题',
        '13.mid': '决战与紧张事件（序章萨班 / 黑暗祭坛 / 索蒙大殿）',
        '15.mid': '开场动画 1',
        '16.mid': '开场动画 2',
        '17.mid': '开场动画 3',
        '18.mid': '开场动画 4',
      };
      body.innerHTML = `
        <div class="rc-card" style="margin-bottom:10px;color:var(--rc-text-sub);">
          内置纯前端 MIDI 解析器 + Web Audio 复古合成器（零外网依赖），点击即可回味 2006 原版配乐旋律。
        </div>
        ${state.core.inventory.audio.map((a) => {
          const url = `assets/game/audio/${a.filename}`;
          const isPlaying = state.midiPlayingUrl === url;
          return `
            <div class="rc-midi-row">
              <div>
                <strong>🎵 ${esc(a.filename)}</strong>
                <span class="rc-badge" style="margin-left:6px;">${a.midi_tracks} 音轨 · ${a.bytes} B</span>
                <div style="color:var(--rc-text-sub);margin-top:2px;">${esc(audioDesc[a.filename] || '游戏配乐')}</div>
              </div>
              <button class="rc-btn ${isPlaying ? 'rc-btn-primary' : 'rc-btn-secondary'} midi-play-btn" data-fn="${esc(a.filename)}" type="button">${isPlaying ? '⏹ 停止' : '▶ 试听'}</button>
            </div>
          `;
        }).join('')}
      `;
      body.querySelectorAll('.midi-play-btn').forEach((btn) => {
        btn.addEventListener('click', () => playMidiFile(btn.dataset.fn));
      });
      return;
    }

    if (state.assetsSubTab === 'sprites') {
      const list = imgs.filter((x) => x.category === 'sprite');
      body.innerHTML = `
        <div class="rc-grid-4">
          ${list.map((im) => {
            const isChar = (im.width === 32 || im.width === 48) && im.height === 96;
            return `
              <div class="rc-asset-tile">
                <div class="rc-asset-stage">
                  ${isChar
                    ? `<canvas class="pixel-art sp-anim-cvs" width="48" height="72" data-src="assets/game/${esc(im.rel_path)}" data-cols="${im.width / 16}"></canvas>`
                    : `<img src="assets/game/${esc(im.rel_path)}" class="pixel-art" loading="lazy" alt="${esc(im.filename)}" />`}
                </div>
                <div style="font-weight:700;">${esc(im.filename)}</div>
                <div style="font-size:0.84rem;color:var(--rc-text-sub);">${im.width}×${im.height} ${isChar ? '· 4向动画' : ''}</div>
              </div>
            `;
          }).join('')}
        </div>
      `;

      const canvases = Array.from(body.querySelectorAll('.sp-anim-cvs')).map((cvs) => {
        const img = new Image();
        img.src = cvs.dataset.src;
        return { cvs, ctx: cvs.getContext('2d'), img, cols: parseInt(cvs.dataset.cols, 10) };
      });
      const tick = () => {
        if (state.activeTab !== 'assets' || state.assetsSubTab !== 'sprites') {
          stopSpriteAnim();
          return;
        }
        spriteAnimFrame++;
        const dir = Math.floor(spriteAnimFrame / 6) % 4;
        for (const item of canvases) {
          if (!item.img.complete || !item.img.naturalWidth) continue;
          const col = spriteAnimFrame % item.cols;
          item.ctx.imageSmoothingEnabled = false;
          item.ctx.clearRect(0, 0, 48, 72);
          item.ctx.drawImage(item.img, col * 16, dir * 24, 16, 24, 0, 0, 48, 72);
        }
      };
      spriteAnimTimer = setInterval(tick, 280);
      setTimeout(tick, 80);
      return;
    }

    const catMap = { fighters: ['fighter'], effects: ['effect'], mappic: ['mappic', 'other', 'root'] };
    const cats = catMap[state.assetsSubTab] || ['fighter'];
    const list = imgs.filter((x) => cats.includes(x.category));
    const propByFighter = new Map();
    for (const p of state.core.properties) {
      if (p.fighter_img_id != null && p.name) {
        const arr = propByFighter.get(p.fighter_img_id) || [];
        arr.push(p.name);
        propByFighter.set(p.fighter_img_id, arr);
      }
    }

    body.innerHTML = `
      <div class="rc-grid-4">
        ${list.map((im) => {
          const src = im.rel_path === 'icon.png' ? 'assets/game/orig_icon.png' : `assets/game/${im.rel_path}`;
          let extra = `${im.width}×${im.height}`;
          if (im.category === 'fighter') {
            const fid = parseInt(im.filename, 10);
            const names = propByFighter.get(fid);
            if (names) extra = names.join(' / ');
          }
          return `
            <div class="rc-asset-tile">
              <div class="rc-asset-stage">
                <img src="${esc(src)}" class="pixel-art" loading="lazy" alt="${esc(im.filename)}" />
              </div>
              <div style="font-weight:700;">${esc(im.rel_path)}</div>
              <div style="font-size:0.84rem;color:var(--rc-text-sub);">${esc(extra)}</div>
            </div>
          `;
        }).join('')}
      </div>
    `;
  }

  // Boot
  async function boot() {
    wireScrollbarReveal();

    try {
      const savedFs = parseInt(localStorage.getItem('rc_font_size') || '15', 10);
      applyFontSize(isNaN(savedFs) ? 15 : savedFs);
      const savedCh = localStorage.getItem('rc_story_chapter');
      if (savedCh) state.storyChapterId = savedCh;
      const savedMode = localStorage.getItem('rc_story_read_mode');
      if (savedMode === 'stream' || savedMode === 'theater') state.storyReadMode = savedMode;
    } catch (e) {
      applyFontSize(15);
    }

    document.addEventListener('keydown', (e) => {
      if (state.activeTab !== 'story' || state.storyView !== 'reader' || state.storyReadMode !== 'theater') return;
      const tag = (e.target && e.target.tagName) || '';
      if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;
      if (e.key === 'ArrowRight' || e.key === ' ' || e.key === 'Enter') {
        e.preventDefault();
        const nextBtn = $('#vn-next');
        if (nextBtn) nextBtn.click();
      } else if (e.key === 'ArrowLeft') {
        e.preventDefault();
        const prevBtn = $('#vn-prev');
        if (prevBtn) prevBtn.click();
      }
    });

    $('#btn-font-dec').addEventListener('click', () => applyFontSize(state.fontSize - 1));
    $('#btn-font-inc').addEventListener('click', () => applyFontSize(state.fontSize + 1));

    $('#rc-modal-close').addEventListener('click', closeModal);
    $('#rc-modal').addEventListener('click', (e) => {
      if (e.target === $('#rc-modal')) closeModal();
    });

    $$('.rc-tab').forEach((btn) => {
      btn.addEventListener('click', () => switchTab(btn.dataset.tab));
    });

    window.RCMidiPlayer.onStateChange = (st) => {
      state.midiPlayingUrl = st.playing ? st.url : null;
      if (state.activeTab === 'assets' && state.assetsSubTab === 'audio') {
        renderAssetsPanel();
      }
    };

    const exportBtn = $('#btn-export-data');
    if (exportBtn) {
      exportBtn.addEventListener('click', openExportModal);
    }

    // Initialize Open Artifact runtime capabilities safely
    if (oa && typeof oa.use === 'function') {
      try { oaDb = await oa.use('db'); } catch (e) { oaDb = null; }
      try { oaAssets = await oa.use('assets'); } catch (e) { oaAssets = null; }
      try { oaDownloads = await oa.use('downloads'); } catch (e) { oaDownloads = null; }
      try { oaUser = await oa.use('user'); } catch (e) { oaUser = null; }
      if (oaUser && typeof oaUser.canEdit === 'function') {
        try { state.canEdit = Boolean(await oaUser.canEdit()); } catch (e) {}
      }
    }

    // Load only core_data on boot (maps_data & story_chapters are lazy-loaded on demand!)
    try {
      const coreRes = await fetch('data/core_data.json');
      state.core = await coreRes.json();
      state.tasksData = clone(state.core.seedTasks || { gems: [], tasks: [] });
      state.showcaseData = clone(state.core.seedShowcase || { items: [] });
    } catch (e) {
      showToast('加载内置游戏数据失败');
      return;
    }

    const initialTab = (() => {
      try {
        const sp = new URLSearchParams(window.location.search);
        const t = sp.get('tab') || (window.location.hash ? window.location.hash.slice(1) : '');
        if (t && $(`.rc-tab[data-tab="${t}"]`)) return t;
      } catch {}
      return null;
    })();

    if (!oaDb) {
      state.dbMode = 'readonly';
      updateSyncBadge();
      renderGemsStrip();
      if (initialTab && initialTab !== 'tasks') {
        await switchTab(initialTab);
      } else {
        renderTasksPanel();
      }
      return;
    }

    // Render immediately from fallback while subscribing to live Open Artifact db (read-only on load)
    updateSyncBadge();
    renderGemsStrip();
    if (initialTab && initialTab !== 'tasks') {
      await switchTab(initialTab);
    } else {
      renderTasksPanel();
    }

    try {
      oaDb.doc('hub/tasks').onSnapshot((snap) => {
        if (snap && snap.exists) {
          const data = snap.data();
          if (data && Array.isArray(data.tasks)) {
            state.tasksData = clone(data);
          }
        }
        const wasHydrated = tasksHydrated;
        tasksHydrated = true;
        state.dbMode = 'live';
        updateSyncBadge();
        renderGemsStrip();
        if (state.activeTab === 'tasks') renderTasksPanel();
        if (wasHydrated && !ignoreNextTasksSnap) {
          showToast('任务看板已实时同步');
        }
        ignoreNextTasksSnap = false;
      }, (err) => {
        state.dbMode = 'error';
        state.dbStatusText = '任务库连接失败';
        updateSyncBadge();
        console.warn('hub/tasks snapshot error:', err);
      });

      oaDb.doc('hub/showcase').onSnapshot((snap) => {
        if (snap && snap.exists) {
          const data = snap.data();
          if (data && Array.isArray(data.items)) {
            state.showcaseData = clone(data);
          }
        }
        const wasHydrated = showcaseHydrated;
        showcaseHydrated = true;
        state.dbMode = 'live';
        updateSyncBadge();
        if (state.activeTab === 'showcase') renderShowcasePanel();
        if (wasHydrated && !ignoreNextShowcaseSnap) {
          showToast('演示陈列室已实时同步');
        }
        ignoreNextShowcaseSnap = false;
      }, (err) => {
        state.dbMode = 'error';
        state.dbStatusText = '陈列室库连接失败';
        updateSyncBadge();
        console.warn('hub/showcase snapshot error:', err);
      });
    } catch (err) {
      state.dbMode = 'readonly';
      updateSyncBadge();
    }
  }

  boot();
})();
