/**
 * Rainbow Castle Studio — 实机测试 (Pro Studio 3-Pane Full-Height Workspace)
 *
 * - Left Rail (244px): Clean test run history list (zero boxes inside boxes)
 * - Center Theater: Title + purpose + edge-to-edge 16:9 cinema player + interactive route scrubber
 * - Right Inspector (396px, 100% viewport height): Underline tabs for Timeline / Issues
 *   Switching tabs updates in-place without interrupting video playback.
 */
(function () {
  const state = {
    container: null,
    helpers: null,
    runs: [],
    selectedRunId: null,
    inspTab: 'steps', // 'steps' | 'bugs'
    videoEl: null,
    videoBlobUrl: null,
    videoSourceUrl: null,
    nowTextEl: null,
    nowTimeEl: null,
  };

  function revokeVideoBlob() {
    if (state.videoBlobUrl) {
      try {
        URL.revokeObjectURL(state.videoBlobUrl);
      } catch {}
      state.videoBlobUrl = null;
      state.videoSourceUrl = null;
    }
  }

  /**
   * Load MP4 into a local Blob URL so Chromium always supports instant random-access
   * seeking & progress-bar scrubbing even when the local artifact server omits HTTP Range (206).
   */
  async function attachSeekableVideo(videoEl, rawUrl, pendingSeekSec = null) {
    if (!videoEl || !rawUrl) return;
    if (state.videoBlobUrl && state.videoSourceUrl === rawUrl) {
      videoEl.src = state.videoBlobUrl;
      return;
    }
    revokeVideoBlob();
    try {
      const res = await fetch(rawUrl, { cache: 'force-cache' });
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      const blob = await res.blob();
      const objUrl = URL.createObjectURL(blob);
      // Guard if user already switched away while fetching
      if (state.videoEl !== videoEl) {
        URL.revokeObjectURL(objUrl);
        return;
      }
      state.videoBlobUrl = objUrl;
      state.videoSourceUrl = rawUrl;
      videoEl.src = objUrl;
      videoEl.load();
      if (typeof pendingSeekSec === 'number' && pendingSeekSec > 0) {
        videoEl.addEventListener(
          'loadedmetadata',
          () => {
            videoEl.currentTime = pendingSeekSec;
          },
          { once: true }
        );
      }
    } catch {
      // Fallback to direct URL if fetch fails
      if (state.videoEl === videoEl) videoEl.src = rawUrl;
    }
  }

  function esc(str) {
    return String(str ?? '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function fmtTime(sec) {
    const s = Math.max(0, Math.round(Number(sec || 0)));
    const m = Math.floor(s / 60);
    const rem = s % 60;
    return `${String(m).padStart(2, '0')}:${String(rem).padStart(2, '0')}`;
  }

  function fmtShortDate(iso) {
    if (!iso) return '';
    try {
      const d = new Date(iso);
      const pad = (n) => String(n).padStart(2, '0');
      return `${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}`;
    } catch {
      return '';
    }
  }

  function stripLeadingEmoji(str) {
    return String(str || '').replace(/^[\p{Emoji_Presentation}\p{Extended_Pictographic}\u2600-\u27BF\uFE0F\s]+/u, '').trim();
  }

  async function fetchRuns() {
    try {
      const res = await fetch(`./data/playtest_runs.json?t=${Date.now()}`, { cache: 'no-store' });
      if (!res.ok) return [];
      const data = await res.json();
      return Array.isArray(data.runs) ? data.runs : [];
    } catch {
      return [];
    }
  }

  function currentRun() {
    if (!state.runs.length) return null;
    return state.runs.find((r) => r.runId === state.selectedRunId) || state.runs[0];
  }

  function seekVideo(sec, autoPlay = true) {
    const v = state.videoEl;
    if (!v) return;
    const t = Math.max(0, Number(sec || 0));
    try {
      v.currentTime = t;
      if (autoPlay) v.play().catch(() => {});
    } catch {}
  }

  function openImageLightbox(title, imgUrl, sec) {
    if (!state.helpers?.openModal) return;
    const body = `
      <div style="display:flex;flex-direction:column;gap:12px;">
        <img class="pt-modal-img" src="${esc(imgUrl)}" alt="${esc(title)}" />
        <div style="display:flex;justify-content:space-between;align-items:center;gap:8px;">
          <span style="font-size:0.84rem;color:var(--rc-text-sub);">红框为 Jev 视觉模型定位的疑似异常区域</span>
          ${typeof sec === 'number' ? `<button id="pt-modal-jump" class="rc-btn rc-btn-sm" type="button">跳至录像 ${fmtTime(sec)}</button>` : ''}
        </div>
      </div>
    `;
    state.helpers.openModal(title, body);
    const jumpBtn = document.getElementById('pt-modal-jump');
    if (jumpBtn) {
      jumpBtn.addEventListener('click', () => {
        document.getElementById('rc-modal-close')?.click();
        seekVideo(sec, true);
      });
    }
  }

  function getFlatTimeline(run) {
    if (Array.isArray(run.timeline) && run.timeline.length > 0) return run.timeline;
    const items = [];
    for (const ch of run.chapters || []) {
      for (const b of ch.beats || []) {
        items.push({
          seq: items.length + 1,
          sceneId: ch.sceneId,
          sceneName: ch.sceneName,
          videoTimeSec: b.videoTimeSec ?? 0,
          title: stripLeadingEmoji(b.title),
          subtitle: b.subtitle,
          details: b.details || [],
          problems: [],
        });
      }
    }
    return items;
  }

  function syncLivePlayback(run) {
    if (!state.videoEl || !state.nowTextEl || !run) return;
    const t = state.videoEl.currentTime || 0;
    if (state.nowTimeEl) state.nowTimeEl.textContent = fmtTime(t);

    const timeline = getFlatTimeline(run);
    let active = timeline[0] || null;
    for (const item of timeline) {
      if ((item.videoTimeSec ?? 0) <= t + 0.35) active = item;
    }
    if (active) {
      state.nowTextEl.textContent = `${active.sceneName} · ${stripLeadingEmoji(active.title)}`;
      state.container?.querySelectorAll('.pt-tl-row').forEach((row) => {
        row.classList.toggle('active', Number(row.dataset.seq) === active.seq);
      });
      state.container?.querySelectorAll('.pt-waypoint').forEach((wp) => {
        wp.classList.toggle('active', wp.dataset.sceneName === active.sceneName);
      });
    }
  }

  function renderTimelineHtml(timeline) {
    // Group strictly by consecutive scene visit so every scene has a clean header + connected vertical rail
    const groups = [];
    for (const item of timeline) {
      const last = groups[groups.length - 1];
      if (!last || last.sceneName !== item.sceneName) {
        groups.push({ sceneName: item.sceneName, startSec: item.videoTimeSec ?? 0, items: [item] });
      } else {
        last.items.push(item);
      }
    }

    return groups
      .map(
        (g) => `
      <div class="pt-tl-group">
        <div class="pt-tl-scene">
          <span>${esc(g.sceneName)}</span>
          <span class="pt-tl-scene-time">${fmtTime(g.startSec)}</span>
        </div>
        <div class="pt-tl-list">
          ${g.items
            .map((item) => {
              const probs = item.problems || [];
              const hasLines = Array.isArray(item.details) && item.details.length > 1;
              // Omit redundant filler subtitles like "共 9 句对话" / "完成 9 句剧情交流"
              const showSub =
                item.subtitle &&
                !/^(共\s*\d+\s*句|完成\s*\d+\s*句)/.test(item.subtitle.trim());
              const flagsHtml = probs
                .map(
                  (p) =>
                    `<button class="pt-chip pt-chip-${esc(p.severity)}" data-goto-bugs="1" type="button">${esc(p.label)}</button>`
                )
                .join('');
              const toggleBtn = hasLines
                ? `<button class="pt-chip pt-chip-muted" data-toggle-lines="tl-lines-${item.seq}" type="button">${item.details.length} 句 ▾</button>`
                : '';
              const hasMeta = Boolean(flagsHtml || toggleBtn);
              return `
                <div class="pt-tl-row ${probs.length ? 'has-issue' : ''}" data-seq="${item.seq}" data-seek="${item.videoTimeSec ?? 0}">
                  <div class="pt-tl-time">${fmtTime(item.videoTimeSec)}</div>
                  <div class="pt-tl-rail-col"><span class="pt-tl-node"></span></div>
                  <div class="pt-tl-content">
                    <div class="pt-tl-title">${esc(stripLeadingEmoji(item.title))}</div>
                    ${showSub ? `<div class="pt-tl-sub">${esc(item.subtitle)}</div>` : ''}
                    ${hasMeta ? `<div class="pt-tl-meta-row">${flagsHtml}${toggleBtn}</div>` : ''}
                    ${
                      hasLines
                        ? `<div id="tl-lines-${item.seq}" class="pt-tl-drawer" hidden>
                            <ol class="pt-tl-lines">${item.details.map((l) => `<li>${esc(l)}</li>`).join('')}</ol>
                          </div>`
                        : ''
                    }
                  </div>
                </div>
              `;
            })
            .join('')}
        </div>
      </div>
    `
      )
      .join('');
  }

  function renderIssuesHtml(run) {
    const findings = run.findings || [];
    if (!findings.length) {
      return `<div class="pt-empty-state">本次实测未发现卡死、报错、UI 遮挡或引导异常。</div>`;
    }
    return findings
      .map(
        (f, idx) => `
      <article class="pt-issue-item">
        <div class="pt-issue-meta">
          <span class="pt-issue-kind">
            <span class="pt-dot pt-dot-${esc(f.severity)}"></span>
            <span>${esc(f.severityLabel)}</span>
          </span>
          <span>${esc((f.locations || []).join(' · '))}</span>
        </div>
        <div class="pt-issue-title">${esc(f.title)}</div>
        <div class="pt-issue-desc">${esc(f.explanation)}</div>
        ${
          f.screenshot
            ? `<div class="pt-issue-shot" data-zoom-idx="${idx}" title="点击放大查看红框原图">
                <img src="${esc(f.screenshot)}" alt="${esc(f.title)}" />
              </div>`
            : ''
        }
        <div class="pt-issue-foot">
          ${run.video ? `<button class="pt-ghost-link" data-seek="${f.videoTimeSec ?? 0}" type="button">跳至录像 ${fmtTime(f.videoTimeSec)} →</button>` : '<span></span>'}
          ${f.screenshot ? `<button class="pt-ghost-link" data-zoom-idx="${idx}" type="button" style="color:var(--rc-text-sub);font-weight:500;">放大原图</button>` : ''}
        </div>
      </article>
    `
      )
      .join('');
  }

  function renderEmpty() {
    state.container.innerHTML = `
      <div class="pt-workspace" style="display:flex;align-items:center;justify-content:center;">
        <div class="pt-empty-state">
          <div style="font-size:1.05rem;font-weight:600;color:var(--rc-text);margin-bottom:6px;">暂无实机测试记录</div>
          <div>对我说「用 Jev 盲测第一章」后，录像与分析会自动出现在这里。</div>
          <button id="pt-refresh-btn" class="rc-btn rc-btn-sm" type="button" style="margin-top:14px;">重新检查</button>
        </div>
      </div>
    `;
    state.container.querySelector('#pt-refresh-btn')?.addEventListener('click', reload);
  }

  function render() {
    if (!state.container) return;
    const run = currentRun();
    if (!run) {
      renderEmpty();
      return;
    }

    const totalRuns = state.runs.length;
    const timeline = getFlatTimeline(run);
    const findingsCount = (run.findings || []).length;
    const blockerCount = run.blockerCount ?? (run.findings || []).filter((f) => f.severity === 'blocker').length;
    const routeChapters = run.chapters || [];

    const railHtml = state.runs
      .map((r, idx) => {
        const num = totalRuns - idx;
        const dotCls = r.status === 'pass' ? 'pt-dot-pass' : r.status === 'fail' ? 'pt-dot-fail' : 'pt-dot-attention';
        const issueLabel = (r.findings || []).length > 0 ? `${r.findings.length} 项发现` : '全部通过';
        return `
          <button class="pt-run-item ${r.runId === run.runId ? 'active' : ''}" data-run-id="${esc(r.runId)}" type="button">
            <div class="pt-run-row1">
              <span class="pt-dot ${dotCls}"></span>
              <span class="pt-run-name">#${num} ${esc(r.title)}</span>
            </div>
            <div class="pt-run-row2">
              <span>${fmtShortDate(r.startedAt)}</span>
              <span>${esc(issueLabel)}</span>
            </div>
            <div class="pt-run-row3">${esc((r.routeChain || []).join(' → '))}</div>
          </button>
        `;
      })
      .join('');

    const timelineHtml = renderTimelineHtml(timeline);
    const issuesHtml = renderIssuesHtml(run);

    state.container.innerHTML = `
      <div class="pt-workspace">
        <aside class="pt-rail" aria-label="历史实机测试">
          <div class="pt-rail-head">
            <span class="pt-rail-title">测试记录 (${totalRuns})</span>
            <button id="pt-refresh-btn" class="pt-icon-action" type="button" title="刷新最新测试记录">↻</button>
          </div>
          <div class="pt-rail-list">${railHtml}</div>
        </aside>

        <section class="pt-theater">
          <header class="pt-theater-head">
            <div class="pt-theater-top">
              <h2 class="pt-theater-title">${esc(run.title)}</h2>
              <div class="pt-theater-stats">
                <span class="pt-stat-item"><span class="pt-dot ${blockerCount ? 'pt-dot-fail' : 'pt-dot-pass'}"></span>${blockerCount ? `${blockerCount} 阻断` : '0 报错 0 卡死'}</span>
                <span>${run.isLiveJev ? 'Jev 1.14' : 'Mock'}</span>
                <span>$${Number(run.costUsd || 0).toFixed(4)}</span>
              </div>
            </div>
            <p class="pt-theater-desc">${esc(run.purpose || run.verdict)}</p>
          </header>

          <div class="pt-player-frame">
            ${
              run.video
                ? `<video id="pt-video" controls playsinline preload="auto"></video>`
                : `<div class="pt-video-empty">本次运行未录制视频</div>`
            }
          </div>

          ${
            run.video
              ? `<div class="pt-caption-bar">
                  <div class="pt-caption-now">
                    <span id="pt-now-time" class="pt-timecode">00:00</span>
                    <span id="pt-now-text" class="pt-caption-text">播放录像即可与右侧步骤实时同步</span>
                  </div>
                  <span style="font-size:0.78rem;color:var(--rc-text-sub);flex-shrink:0;">总长 ${fmtTime(run.video.durationSec)}</span>
                </div>`
              : ''
          }

          ${
            routeChapters.length
              ? `<div class="pt-route-bar">
                  <span class="pt-route-label">途经场景</span>
                  ${routeChapters
                    .map(
                      (ch, i) =>
                        `<button class="pt-waypoint" data-scene-name="${esc(ch.sceneName)}" data-seek="${ch.videoTimeSec ?? 0}" type="button">
                          <span>${esc(ch.sceneName)}</span>
                          <span class="pt-waypoint-t">${fmtTime(ch.videoTimeSec)}</span>
                        </button>${i === routeChapters.length - 1 ? '' : '<span class="pt-waypoint-sep">/</span>'}`
                    )
                    .join('')}
                </div>`
              : ''
          }
        </section>

        <aside class="pt-inspector" aria-label="过程与问题分析">
          <div class="pt-insp-tabs" role="tablist">
            <button class="pt-insp-tab ${state.inspTab === 'steps' ? 'active' : ''}" data-insp-tab="steps" type="button">
              <span>游玩过程</span>
              <span class="pt-tab-count">${timeline.length}</span>
            </button>
            <button class="pt-insp-tab ${state.inspTab === 'bugs' ? 'active' : ''}" data-insp-tab="bugs" type="button">
              <span>测出问题</span>
              <span class="pt-tab-count">${findingsCount}</span>
            </button>
          </div>
          <div id="pt-insp-body" class="pt-insp-body">
            ${state.inspTab === 'steps' ? timelineHtml : issuesHtml}
          </div>
        </aside>
      </div>
    `;

    state.videoEl = state.container.querySelector('#pt-video');
    state.nowTextEl = state.container.querySelector('#pt-now-text');
    state.nowTimeEl = state.container.querySelector('#pt-now-time');

    if (state.videoEl && run.video?.url) {
      state.videoEl.addEventListener('timeupdate', () => syncLivePlayback(run));
      state.videoEl.addEventListener('seeked', () => syncLivePlayback(run));
      state.videoEl.addEventListener('loadedmetadata', () => syncLivePlayback(run));
      attachSeekableVideo(state.videoEl, run.video.url);
    }

    const bindInteractions = (rootEl) => {
      rootEl.querySelectorAll('[data-seek]').forEach((el) => {
        el.addEventListener('click', (e) => {
          if (
            e.target.closest('.pt-tl-drawer') ||
            e.target.closest('[data-toggle-lines]') ||
            e.target.closest('[data-goto-bugs]') ||
            e.target.closest('[data-zoom-idx]')
          ) {
            return;
          }
          seekVideo(Number(el.dataset.seek || 0), true);
        });
      });
      rootEl.querySelectorAll('[data-toggle-lines]').forEach((btn) => {
        btn.addEventListener('click', (e) => {
          e.stopPropagation();
          const target = document.getElementById(btn.dataset.toggleLines);
          if (!target) return;
          const opening = target.hidden;
          target.hidden = !opening;
          btn.textContent = btn.textContent.replace(/[▾▴]/, opening ? '▴' : '▾');
        });
      });
      rootEl.querySelectorAll('[data-zoom-idx]').forEach((el) => {
        el.addEventListener('click', (e) => {
          e.stopPropagation();
          const f = run.findings[Number(el.dataset.zoomIdx)];
          if (f && f.screenshot) openImageLightbox(f.title, f.screenshot, f.videoTimeSec);
        });
      });
      rootEl.querySelectorAll('[data-goto-bugs]').forEach((btn) => {
        btn.addEventListener('click', (e) => {
          e.stopPropagation();
          switchInspTab('bugs');
        });
      });
    };

    const switchInspTab = (tab) => {
      state.inspTab = tab;
      state.container.querySelectorAll('[data-insp-tab]').forEach((b) => {
        b.classList.toggle('active', b.dataset.inspTab === tab);
      });
      const bodyEl = state.container.querySelector('#pt-insp-body');
      if (bodyEl) {
        bodyEl.innerHTML = tab === 'steps' ? timelineHtml : issuesHtml;
        bindInteractions(bodyEl);
        if (tab === 'steps') syncLivePlayback(run);
      }
    };

    state.container.querySelectorAll('[data-run-id]').forEach((btn) => {
      btn.addEventListener('click', () => {
        state.selectedRunId = btn.dataset.runId;
        render();
      });
    });

    state.container.querySelectorAll('[data-insp-tab]').forEach((btn) => {
      btn.addEventListener('click', () => switchInspTab(btn.dataset.inspTab));
    });

    state.container.querySelector('#pt-refresh-btn')?.addEventListener('click', reload);
    bindInteractions(state.container);
  }

  async function reload() {
    state.runs = await fetchRuns();
    if (state.runs.length && !state.runs.some((r) => r.runId === state.selectedRunId)) {
      state.selectedRunId = state.runs[0].runId;
    }
    render();
    state.helpers?.showToast?.(state.runs.length ? `已刷新 ${state.runs.length} 条实机测试记录` : '暂无实机测试记录');
  }

  window.RCPlaytestStudio = {
    async mount(container, helpers) {
      state.container = container;
      state.helpers = helpers || {};
      state.runs = await fetchRuns();
      if (state.runs.length && !state.selectedRunId) {
        state.selectedRunId = state.runs[0].runId;
      }
      render();
    },
    unmount() {
      if (state.videoEl) {
        try {
          state.videoEl.pause();
        } catch {}
      }
      revokeVideoBlob();
    },
  };
})();
