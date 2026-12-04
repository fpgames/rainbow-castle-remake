/* High-FPS Offscreen-Cached 59-Map / 82-Scene Canvas Viewer */
(function (global) {
  'use strict';

  const TILE = 16;

  class MapViewer {
    constructor() {
      this.core = null;
      this.maps = null;
      this.container = null;
      this.canvas = null;
      this.ctx = null;
      this.imgCache = new Map();
      this.syncImgs = new Map();
      this.offscreen = null;
      this.offscreenSceneId = null;

      this.currentSceneId = 1003;
      this.zoom = 2;
      this.panX = 24;
      this.panY = 24;
      this.dragging = false;
      this.dragStart = null;
      this.movedDuringDrag = false;
      this.rafId = null;

      this.layers = {
        collision: false,
        portals: true,
        npcs: true,
        loots: true,
      };
      this.chapterFilter = 'all';
      this.searchText = '';
      this.onPlayBgm = null;
      this.onJumpStory = null;
      this.portalHitboxes = [];
      this.loadToken = 0;
    }

    init(container, core, maps, callbacks) {
      this.container = container;
      this.core = core;
      this.maps = maps;
      this.onPlayBgm = callbacks && callbacks.onPlayBgm;
      this.onJumpStory = callbacks && callbacks.onJumpStory;
      this.renderShell();
      this.selectScene(this.currentSceneId, true);
    }

    loadImage(src) {
      if (this.imgCache.has(src)) return this.imgCache.get(src);
      const p = new Promise((resolve) => {
        const img = new Image();
        img.onload = () => { this.syncImgs.set(src, img); resolve(img); };
        img.onerror = () => { this.syncImgs.set(src, null); resolve(null); };
        img.src = src;
      });
      this.imgCache.set(src, p);
      return p;
    }

    scheduleDraw() {
      if (this.rafId) return;
      this.rafId = requestAnimationFrame(() => {
        this.rafId = null;
        this.draw();
      });
    }

    buildOffscreen(sc) {
      const m = this.maps[String(sc.mapdata)];
      if (!m) return;
      const cvs = document.createElement('canvas');
      cvs.width = m.w * TILE;
      cvs.height = m.h * TILE;
      const octx = cvs.getContext('2d');
      octx.imageSmoothingEnabled = false;

      const tsImg = this.syncImgs.get(`/assets/game/mappic/${sc.mappic}.png`);
      const cols = tsImg ? Math.floor(tsImg.width / TILE) : 8;

      const drawLayer = (arr) => {
        if (!arr || !tsImg) return;
        for (let y = 0; y < m.h; y++) {
          const rowOff = y * m.w;
          for (let x = 0; x < m.w; x++) {
            const tid = arr[rowOff + x];
            if (tid > 0) {
              octx.drawImage(tsImg, (tid % cols) * TILE, Math.floor(tid / cols) * TILE, TILE, TILE, x * TILE, y * TILE, TILE, TILE);
            }
          }
        }
      };

      drawLayer(m.g);

      for (const npc of sc.npcs) {
        const spImg = this.syncImgs.get(`/assets/game/sprite/${npc.sprite}.png`);
        if (spImg) {
          const fw = (spImg.width === 48 || spImg.width === 32) ? 16 : (spImg.width === 80 && spImg.height === 24 ? 16 : spImg.width);
          const fh = (spImg.height === 96) ? 24 : spImg.height;
          const dirRow = (spImg.height === 96 && npc.dir >= 0 && npc.dir < 4) ? npc.dir : 0;
          const dx = npc.x * TILE - (fw - TILE) / 2;
          const dy = npc.y * TILE - (fh - TILE);
          octx.drawImage(spImg, 0, dirRow * fh, fw, fh, dx, dy, fw, fh);
        } else {
          octx.fillStyle = 'rgba(250, 204, 21, 0.85)';
          octx.fillRect(npc.x * TILE + 2, npc.y * TILE + 2, TILE - 4, TILE - 4);
        }
      }

      if (m.f) drawLayer(m.f);

      this.offscreen = cvs;
      this.offscreenSceneId = sc.id;
    }

    renderShell() {
      const chapters = ['all', '开场', '序章/主城', '第一章·东亚', '第二章·西北', '第三章·西南', '第四章·中心', '终章结局'];
      this.container.innerHTML = `
        <div class="rc-map-layout">
          <aside class="rc-map-sidebar">
            <div style="padding:8px;border-bottom:1px solid var(--rc-border);display:flex;flex-direction:column;gap:6px;">
              <input id="mv-search" class="rc-input" placeholder="搜索场景名 / 编号 / NPC..." />
              <select id="mv-chapter" class="rc-select">
                ${chapters.map((c) => `<option value="${c}">${c === 'all' ? '全部 82 场景' : c}</option>`).join('')}
              </select>
            </div>
            <div id="mv-scene-list" class="rc-map-list"></div>
          </aside>

          <div class="rc-map-stage">
            <div class="rc-map-controls">
              <strong id="mv-title" style="margin-right:auto;">场景预览</strong>
              <label style="display:inline-flex;align-items:center;gap:4px;cursor:pointer;">
                <input type="checkbox" id="mv-chk-portals" checked /> 传送门
              </label>
              <label style="display:inline-flex;align-items:center;gap:4px;cursor:pointer;">
                <input type="checkbox" id="mv-chk-npcs" checked /> NPC名
              </label>
              <label style="display:inline-flex;align-items:center;gap:4px;cursor:pointer;">
                <input type="checkbox" id="mv-chk-loots" checked /> 宝箱
              </label>
              <label style="display:inline-flex;align-items:center;gap:4px;cursor:pointer;">
                <input type="checkbox" id="mv-chk-col" /> 碰撞层
              </label>
              <button id="mv-zoom-out" class="rc-btn rc-btn-sm" type="button">－</button>
              <span id="mv-zoom-label" style="min-width:38px;text-align:center;">2.0x</span>
              <button id="mv-zoom-in" class="rc-btn rc-btn-sm" type="button">＋</button>
              <button id="mv-fit" class="rc-btn rc-btn-sm" type="button">适配</button>
            </div>
            <div id="mv-canvas-wrap" class="rc-canvas-wrap">
              <canvas id="rc-map-canvas"></canvas>
              <div id="mv-hint" class="rc-map-hint">拖拽平移 · 滚轮缩放 · 点击青色传送门直接跨场景跳转</div>
            </div>
          </div>

          <aside class="rc-map-inspector">
            <div style="padding:9px 11px;border-bottom:1px solid var(--rc-border);font-weight:700;">场景详情与连通关系</div>
            <div id="mv-inspector" class="rc-inspector-body"></div>
          </aside>
        </div>
      `;

      this.canvas = this.container.querySelector('#rc-map-canvas');
      this.ctx = this.canvas.getContext('2d');

      let searchTimer = null;
      const searchEl = this.container.querySelector('#mv-search');
      const chEl = this.container.querySelector('#mv-chapter');
      searchEl.addEventListener('input', () => {
        clearTimeout(searchTimer);
        searchTimer = setTimeout(() => {
          this.searchText = searchEl.value.trim().toLowerCase();
          this.renderSceneList();
        }, 140);
      });
      chEl.addEventListener('change', () => {
        this.chapterFilter = chEl.value;
        this.renderSceneList();
      });

      this.container.querySelector('#mv-chk-portals').addEventListener('change', (e) => { this.layers.portals = e.target.checked; this.scheduleDraw(); });
      this.container.querySelector('#mv-chk-npcs').addEventListener('change', (e) => { this.layers.npcs = e.target.checked; this.scheduleDraw(); });
      this.container.querySelector('#mv-chk-loots').addEventListener('change', (e) => { this.layers.loots = e.target.checked; this.scheduleDraw(); });
      this.container.querySelector('#mv-chk-col').addEventListener('change', (e) => { this.layers.collision = e.target.checked; this.scheduleDraw(); });

      this.container.querySelector('#mv-zoom-in').addEventListener('click', () => this.setZoom(this.zoom + 0.5));
      this.container.querySelector('#mv-zoom-out').addEventListener('click', () => this.setZoom(this.zoom - 0.5));
      this.container.querySelector('#mv-fit').addEventListener('click', () => this.fitToCanvas());

      const wrap = this.container.querySelector('#mv-canvas-wrap');
      wrap.addEventListener('mousedown', (e) => {
        this.dragging = true;
        this.movedDuringDrag = false;
        this.dragStart = { x: e.clientX - this.panX, y: e.clientY - this.panY };
      });
      window.addEventListener('mousemove', (e) => {
        if (!this.dragging) return;
        const nx = e.clientX - this.dragStart.x;
        const ny = e.clientY - this.dragStart.y;
        if (Math.abs(nx - this.panX) > 3 || Math.abs(ny - this.panY) > 3) {
          this.movedDuringDrag = true;
        }
        this.panX = nx;
        this.panY = ny;
        this.scheduleDraw();
      });
      window.addEventListener('mouseup', () => {
        this.dragging = false;
      });
      wrap.addEventListener('wheel', (e) => {
        e.preventDefault();
        this.setZoom(this.zoom + (e.deltaY < 0 ? 0.25 : -0.25));
      }, { passive: false });

      this.canvas.addEventListener('click', (e) => {
        if (this.movedDuringDrag) return;
        const rect = this.canvas.getBoundingClientRect();
        const mx = e.clientX - rect.left;
        const my = e.clientY - rect.top;
        for (const hb of this.portalHitboxes) {
          if (mx >= hb.x && mx <= hb.x + hb.w && my >= hb.y && my <= hb.y + hb.h) {
            this.selectScene(hb.target, true);
            return;
          }
        }
      });

      const ro = new ResizeObserver(() => this.resizeCanvas());
      ro.observe(wrap);
      this.renderSceneList();
    }

    resizeCanvas() {
      if (!this.canvas) return;
      const wrap = this.container.querySelector('#mv-canvas-wrap');
      if (!wrap) return;
      const w = Math.max(200, wrap.clientWidth);
      const h = Math.max(200, wrap.clientHeight);
      if (this.canvas.width !== w || this.canvas.height !== h) {
        this.canvas.width = w;
        this.canvas.height = h;
      }
      this.scheduleDraw();
    }

    setZoom(z) {
      this.zoom = Math.max(0.5, Math.min(4, Math.round(z * 4) / 4));
      const lbl = this.container.querySelector('#mv-zoom-label');
      if (lbl) lbl.textContent = `${this.zoom.toFixed(1)}x`;
      this.scheduleDraw();
    }

    fitToCanvas() {
      const sc = this.getScene(this.currentSceneId);
      if (!sc || !this.canvas) return;
      const m = this.maps[String(sc.mapdata)];
      if (!m) return;
      const pw = m.w * TILE;
      const ph = m.h * TILE;
      const zx = (this.canvas.width - 28) / pw;
      const zy = (this.canvas.height - 28) / ph;
      this.zoom = Math.max(0.5, Math.min(3, Math.floor(Math.min(zx, zy) * 4) / 4));
      this.panX = Math.floor((this.canvas.width - pw * this.zoom) / 2);
      this.panY = Math.floor((this.canvas.height - ph * this.zoom) / 2);
      const lbl = this.container.querySelector('#mv-zoom-label');
      if (lbl) lbl.textContent = `${this.zoom.toFixed(1)}x`;
      this.scheduleDraw();
    }

    getScene(sid) {
      return this.core.scenes.find((s) => s.id === sid) || this.core.scenes[0];
    }

    renderSceneList() {
      const listEl = this.container.querySelector('#mv-scene-list');
      if (!listEl) return;
      const filtered = this.core.scenes.filter((s) => {
        if (this.chapterFilter !== 'all' && s.chapter !== this.chapterFilter) return false;
        if (this.searchText) {
          const hay = `${s.id} ${s.name} ${s.chapter} ${s.npcs.map((n) => n.name).join(' ')}`.toLowerCase();
          if (!hay.includes(this.searchText)) return false;
        }
        return true;
      });

      listEl.innerHTML = filtered.map((s) => `
        <button class="rc-scene-item ${s.id === this.currentSceneId ? 'active' : ''}" data-sid="${s.id}" type="button">
          <div><span style="color:var(--rc-accent);font-weight:700;">#${s.id}</span> ${s.name}</div>
          <div style="font-size:0.8rem;color:var(--rc-text-sub);">${s.chapter} · Map ${s.mapdata} · NPC:${s.npcs.length}</div>
        </button>
      `).join('');

      listEl.querySelectorAll('.rc-scene-item').forEach((btn) => {
        btn.addEventListener('click', () => {
          this.selectScene(parseInt(btn.dataset.sid, 10), true);
        });
      });
    }

    async selectScene(sid, autoFit) {
      this.currentSceneId = sid;
      const sc = this.getScene(sid);
      if (!sc) return;

      const token = ++this.loadToken;
      const titleEl = this.container.querySelector('#mv-title');
      if (titleEl) titleEl.textContent = `Scene ${sc.id} · ${sc.name}`;

      this.renderSceneList();
      this.renderInspector(sc);

      const urlSet = new Set([`/assets/game/mappic/${sc.mappic}.png`]);
      for (const n of sc.npcs) {
        if (n.sprite) urlSet.add(`/assets/game/sprite/${n.sprite}.png`);
      }
      await Promise.all(Array.from(urlSet).map((u) => this.loadImage(u)));
      if (token !== this.loadToken) return;

      this.buildOffscreen(sc);
      this.resizeCanvas();
      if (autoFit) this.fitToCanvas();
      else this.scheduleDraw();
    }

    renderInspector(sc) {
      const el = this.container.querySelector('#mv-inspector');
      if (!el) return;
      const m = this.maps[String(sc.mapdata)];
      const propMap = new Map(this.core.properties.map((p) => [p.id, p]));

      const uniquePortals = [];
      const seenT = new Set();
      for (const p of sc.portals) {
        if (!seenT.has(p.target)) {
          seenT.add(p.target);
          uniquePortals.push(p);
        }
      }

      const bgmBtns = (sc.bgms || []).map((b) =>
        `<button class="rc-btn rc-btn-sm rc-btn-secondary mv-bgm-btn" data-bgm="${b}" type="button">▶ 试听 ${b}</button>`
      ).join(' ');

      const encHtml = sc.encounters ? sc.encounters.monsters.map((em) => {
        const mp = propMap.get(em.enemy_id);
        return `<span class="rc-badge">${mp ? mp.name : '#' + em.enemy_id} (${em.weight}%)</span>`;
      }).join(' ') : '<span style="color:var(--rc-text-sub);">安全区（无暗雷）</span>';

      const fightsHtml = sc.fights.length ? sc.fights.map((f) =>
        `<div style="margin-bottom:4px;">⚔️ ${f.enemies.map((e) => e.name).join(' + ')} <span class="rc-badge">${f.canRun ? '可逃' : 'Boss/强制'}</span></div>`
      ).join('') : '';

      const portalBtns = uniquePortals.length ? uniquePortals.map((p) => {
        const tgt = this.getScene(p.target);
        return `<button class="rc-btn rc-btn-sm mv-warp-btn" data-target="${p.target}" type="button" style="text-align:left;">↗ #${p.target} ${tgt ? tgt.name : ''}</button>`;
      }).join('') : '<span style="color:var(--rc-text-sub);">无出口传送门</span>';

      const lootHtml = sc.loots.length ? sc.loots.map((l) =>
        `<span class="rc-badge rc-badge-gold">🎁 ${l.name}×${l.count}</span>`
      ).join(' ') : '<span style="color:var(--rc-text-sub);">无宝箱拾取</span>';

      el.innerHTML = `
        <div>
          <div class="rc-section-title">基础信息</div>
          <div style="display:flex;flex-wrap:wrap;gap:5px;">
            <span class="rc-badge">Map #${sc.mapdata} (${m ? m.w + '×' + m.h : '?'})</span>
            <span class="rc-badge">瓦片集 ${sc.mappic}</span>
            <span class="rc-badge">${sc.canSave ? '✅ 可存档' : '🚫 禁存档'}</span>
          </div>
          <div style="margin-top:8px;display:flex;flex-wrap:wrap;gap:6px;">
            ${bgmBtns || '<span style="color:var(--rc-text-sub);">沿用上张场景 BGM</span>'}
            <button id="mv-open-story" class="rc-btn rc-btn-sm" type="button">📜 看本场景剧本 (${sc.dialogues.length})</button>
          </div>
        </div>
        <div>
          <div class="rc-section-title">连通场景（点击直达）</div>
          <div style="display:flex;flex-direction:column;gap:5px;">${portalBtns}</div>
        </div>
        <div>
          <div class="rc-section-title">宝箱与关键获得</div>
          <div style="display:flex;flex-wrap:wrap;gap:5px;">${lootHtml}</div>
        </div>
        <div>
          <div class="rc-section-title">遇敌池与剧情战</div>
          ${fightsHtml}
          <div style="display:flex;flex-wrap:wrap;gap:5px;">${encHtml}</div>
        </div>
        <div>
          <div class="rc-section-title">本图 NPC (${sc.npcs.length})</div>
          <div style="display:flex;flex-wrap:wrap;gap:5px;">
            ${sc.npcs.filter((n) => n.name).map((n) => `<span class="rc-badge">${n.name} (${n.x},${n.y})</span>`).join('') || '<span style="color:var(--rc-text-sub);">无具名 NPC</span>'}
          </div>
        </div>
      `;

      el.querySelectorAll('.mv-warp-btn').forEach((btn) => {
        btn.addEventListener('click', () => this.selectScene(parseInt(btn.dataset.target, 10), true));
      });
      el.querySelectorAll('.mv-bgm-btn').forEach((btn) => {
        btn.addEventListener('click', () => {
          if (this.onPlayBgm) this.onPlayBgm(btn.dataset.bgm);
        });
      });
      const storyBtn = el.querySelector('#mv-open-story');
      if (storyBtn) {
        storyBtn.addEventListener('click', () => {
          if (this.onJumpStory) this.onJumpStory(sc.id);
        });
      }
    }

    draw() {
      if (!this.ctx || !this.canvas) return;
      const sc = this.getScene(this.currentSceneId);
      if (!sc) return;
      const m = this.maps[String(sc.mapdata)];
      if (!m) return;

      const ctx = this.ctx;
      ctx.clearRect(0, 0, this.canvas.width, this.canvas.height);
      ctx.imageSmoothingEnabled = false;
      this.portalHitboxes = [];

      const ts = TILE * this.zoom;
      ctx.save();
      ctx.translate(this.panX, this.panY);

      ctx.fillStyle = '#090c14';
      ctx.fillRect(-2, -2, m.w * ts + 4, m.h * ts + 4);

      // Single fast blit from pre-rendered offscreen map canvas!
      if (this.offscreen && this.offscreenSceneId === sc.id) {
        ctx.drawImage(this.offscreen, 0, 0, m.w * ts, m.h * ts);
      }

      // Collision overlay
      if (this.layers.collision && m.c) {
        for (let y = 0; y < m.h; y++) {
          const rowOff = y * m.w;
          for (let x = 0; x < m.w; x++) {
            const cv = m.c[rowOff + x];
            if (cv >= 7) {
              ctx.fillStyle = 'rgba(239, 68, 68, 0.36)';
              ctx.fillRect(x * ts, y * ts, ts, ts);
            } else if (cv > 0) {
              ctx.fillStyle = 'rgba(56, 189, 248, 0.28)';
              ctx.fillRect(x * ts, y * ts, ts, ts);
            }
          }
        }
      }

      // Loots overlay
      if (this.layers.loots) {
        for (const loot of sc.loots) {
          for (const [lx, ly] of loot.coords || []) {
            ctx.strokeStyle = '#facc15';
            ctx.lineWidth = 2;
            ctx.strokeRect(lx * ts + 1, ly * ts + 1, ts - 2, ts - 2);
            ctx.fillStyle = 'rgba(250, 204, 21, 0.25)';
            ctx.fillRect(lx * ts, ly * ts, ts, ts);
          }
        }
      }

      // Portals overlay (clickable!)
      if (this.layers.portals) {
        ctx.font = 'bold 12px sans-serif';
        for (const p of sc.portals) {
          if (!p.coords || !p.coords.length) continue;
          const [px, py] = p.coords[0];
          for (const [cx, cy] of p.coords) {
            ctx.fillStyle = 'rgba(0, 187, 249, 0.34)';
            ctx.fillRect(cx * ts, cy * ts, ts, ts);
            ctx.strokeStyle = '#38bdf8';
            ctx.lineWidth = 1.5;
            ctx.strokeRect(cx * ts + 0.5, cy * ts + 0.5, ts - 1, ts - 1);
          }
          const label = `→#${p.target}`;
          const tw = ctx.measureText(label).width + 10;
          const bx = px * ts;
          const by = Math.max(0, py * ts - 20);
          ctx.fillStyle = 'rgba(15, 23, 42, 0.9)';
          ctx.fillRect(bx, by, tw, 18);
          ctx.strokeStyle = '#38bdf8';
          ctx.strokeRect(bx, by, tw, 18);
          ctx.fillStyle = '#7dd3fc';
          ctx.fillText(label, bx + 5, by + 13);

          this.portalHitboxes.push({
            x: this.panX + bx,
            y: this.panY + by,
            w: Math.max(tw, ts),
            h: 18 + ts,
            target: p.target,
          });
        }
      }

      // NPC Name labels
      if (this.layers.npcs) {
        ctx.font = '12px sans-serif';
        for (const npc of sc.npcs) {
          if (!npc.name) continue;
          const tw = ctx.measureText(npc.name).width + 8;
          const nx = npc.x * ts + ts / 2 - tw / 2;
          const ny = npc.y * ts - 16;
          ctx.fillStyle = 'rgba(15, 23, 42, 0.84)';
          ctx.fillRect(nx, ny, tw, 16);
          ctx.fillStyle = '#fde68a';
          ctx.fillText(npc.name, nx + 4, ny + 12);
        }
      }

      ctx.restore();
    }
  }

  global.RCMapViewer = new MapViewer();
})(window);
