/* global cindy, BroadcastChannel, fetch */
'use strict';

const CHANNEL_NAME = 'rainbow-castle-studio';
const TASKS_REL_PATH = 'project-hub/tasks.json';
const SHOWCASE_REL_PATH = 'project-hub/showcase.json';
const DEFAULT_PROJECT_FOLDER = 'rainbowcastleremake';

const bc = new BroadcastChannel(CHANNEL_NAME);
const seenReqIds = new Set();
const autoOpenedSessions = new Set();
let seedCache = null;

function nowIso() {
  return new Date().toISOString();
}

function normPath(p) {
  return String(p || '').replace(/\\/g, '/').replace(/\/+$/, '').toLowerCase();
}

function baseName(p) {
  const n = normPath(p);
  const idx = n.lastIndexOf('/');
  return idx >= 0 ? n.slice(idx + 1) : n;
}

function isBoundProjectWorkdir(workdir, kv) {
  if (!workdir) return false;
  const nw = normPath(workdir);
  if (!nw) return false;
  if (kv && kv.boundWorkdir) {
    const nb = normPath(kv.boundWorkdir);
    if (nb && (nw === nb || nw.startsWith(nb + '/'))) return true;
  }
  const bn = baseName(nw);
  if (kv && kv.directoryName && bn === String(kv.directoryName).toLowerCase()) {
    return true;
  }
  return bn === DEFAULT_PROJECT_FOLDER || nw.includes('/' + DEFAULT_PROJECT_FOLDER);
}

async function openTaskViewSafe(sessionId) {
  if (typeof cindy.taskView !== 'function') {
    return { ok: false, errorCode: 'UNSUPPORTED', message: '当前 Cindy 版本不支持 taskView' };
  }
  try {
    return await cindy.taskView(sessionId ? { sessionId } : {});
  } catch (e) {
    return { ok: false, message: String(e && e.message ? e.message : e) };
  }
}

async function getSeedData() {
  if (seedCache) return seedCache;
  try {
    const res = await fetch('/data/core_data.json');
    const json = await res.json();
    seedCache = {
      tasksData: json.seedTasks || { gems: [], tasks: [] },
      showcaseData: json.seedShowcase || { items: [] },
    };
  } catch (e) {
    seedCache = { tasksData: { gems: [], tasks: [] }, showcaseData: { items: [] } };
  }
  return seedCache;
}

async function readKv() {
  try {
    const res = await fetch('/kv');
    if (!res.ok) return {};
    return await res.json();
  } catch (e) {
    return {};
  }
}

async function writeKv(obj) {
  try {
    const res = await fetch('/kv', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(obj),
    });
    return res.ok || res.status === 204;
  } catch (e) {
    return false;
  }
}

async function readJsonFromPicked(directoryRef, relPath) {
  if (!directoryRef) return null;
  try {
    const r = await cindy.fs({
      op: 'read',
      root: 'picked',
      directoryRef,
      path: relPath,
    });
    if (r && r.ok && typeof r.content === 'string') {
      return JSON.parse(r.content);
    }
  } catch (e) {
    // ignore fallback
  }
  return null;
}

async function writeJsonToPicked(directoryRef, relPath, obj) {
  if (!directoryRef) return { ok: false, reason: 'NO_DIRECTORY_REF' };
  try {
    return await cindy.fs({
      op: 'write',
      root: 'picked',
      directoryRef,
      path: relPath,
      content: JSON.stringify(obj, null, 2),
    });
  } catch (e) {
    return { ok: false, message: String(e && e.message ? e.message : e) };
  }
}

async function readJsonFromWorkdir(callId, relPath) {
  if (!callId) return null;
  try {
    const r = await cindy.fs({
      op: 'read',
      root: 'workdir',
      path: relPath,
      callId,
    });
    if (r && r.ok && typeof r.content === 'string') {
      return JSON.parse(r.content);
    }
  } catch (e) {
    // ignore
  }
  return null;
}

async function writeJsonToWorkdir(callId, relPath, obj) {
  if (!callId) return { ok: false };
  try {
    return await cindy.fs({
      op: 'write',
      root: 'workdir',
      path: relPath,
      content: JSON.stringify(obj, null, 2),
      callId,
    });
  } catch (e) {
    return { ok: false, message: String(e && e.message ? e.message : e) };
  }
}

async function loadState(callId) {
  const kv = await readKv();
  const seed = await getSeedData();
  const directoryRef = kv.directoryRef || null;
  const directoryName = kv.directoryName || null;

  let tasksData = null;
  let showcaseData = null;
  let source = 'seed';

  if (callId) {
    const wt = await readJsonFromWorkdir(callId, TASKS_REL_PATH);
    const ws = await readJsonFromWorkdir(callId, SHOWCASE_REL_PATH);
    if (wt) { tasksData = wt; source = 'workdir'; }
    if (ws) { showcaseData = ws; }
  }

  if (!tasksData && directoryRef) {
    const pt = await readJsonFromPicked(directoryRef, TASKS_REL_PATH);
    const ps = await readJsonFromPicked(directoryRef, SHOWCASE_REL_PATH);
    if (pt) { tasksData = pt; source = 'picked'; }
    if (ps) { showcaseData = ps; }
  }

  if (!tasksData && kv.tasksData) {
    tasksData = kv.tasksData;
    source = 'kv';
  }
  if (!showcaseData && kv.showcaseData) {
    showcaseData = kv.showcaseData;
  }

  return {
    tasksData: tasksData || seed.tasksData,
    showcaseData: showcaseData || seed.showcaseData,
    directoryRef,
    directoryName,
    boundWorkdir: kv.boundWorkdir || null,
    source,
    kv,
  };
}

async function saveState({ tasksData, showcaseData, directoryRef, directoryName, boundWorkdir, callId }) {
  const kv = await readKv();
  const nextKv = Object.assign({}, kv);
  if (tasksData) nextKv.tasksData = tasksData;
  if (showcaseData) nextKv.showcaseData = showcaseData;
  if (directoryRef !== undefined) nextKv.directoryRef = directoryRef;
  if (directoryName !== undefined) nextKv.directoryName = directoryName;
  if (boundWorkdir !== undefined) nextKv.boundWorkdir = boundWorkdir;

  const kvOk = await writeKv(nextKv);
  const syncedTo = [];
  if (kvOk) syncedTo.push('kv');

  const ref = nextKv.directoryRef || null;
  if (ref) {
    if (tasksData) {
      const r1 = await writeJsonToPicked(ref, TASKS_REL_PATH, tasksData);
      if (r1 && r1.ok) syncedTo.push('picked:tasks');
    }
    if (showcaseData) {
      const r2 = await writeJsonToPicked(ref, SHOWCASE_REL_PATH, showcaseData);
      if (r2 && r2.ok) syncedTo.push('picked:showcase');
    }
  }

  if (callId) {
    if (tasksData) {
      const w1 = await writeJsonToWorkdir(callId, TASKS_REL_PATH, tasksData);
      if (w1 && w1.ok) syncedTo.push('workdir:tasks');
    }
    if (showcaseData) {
      const w2 = await writeJsonToWorkdir(callId, SHOWCASE_REL_PATH, showcaseData);
      if (w2 && w2.ok) syncedTo.push('workdir:showcase');
    }
  }

  bc.postMessage({
    type: 'state-updated',
    tasksData: nextKv.tasksData,
    showcaseData: nextKv.showcaseData,
    directoryName: nextKv.directoryName || null,
    hasDirectory: Boolean(nextKv.directoryRef),
  });

  return { syncedTo, hasDirectory: Boolean(nextKv.directoryRef), directoryName: nextKv.directoryName || null };
}

function nextId(prefix, list) {
  let maxNum = 0;
  for (const item of list || []) {
    const m = String(item.id || '').match(/(\d+)$/);
    if (m) {
      const n = parseInt(m[1], 10);
      if (n > maxNum) maxNum = n;
    }
  }
  return `${prefix}-${String(maxNum + 1).padStart(3, '0')}`;
}

// Handle UI BroadcastChannel requests from main-view.html (works for both taskView & mainView)
bc.onmessage = async (ev) => {
  const msg = ev.data;
  if (!msg || msg.type !== 'ui-req' || !msg.reqId) return;
  if (seenReqIds.has(msg.reqId)) return;
  seenReqIds.add(msg.reqId);
  if (seenReqIds.size > 200) {
    const first = seenReqIds.values().next().value;
    seenReqIds.delete(first);
  }

  const reply = (ok, data, error) => {
    bc.postMessage({ type: 'ui-res', reqId: msg.reqId, ok, data, error });
  };

  try {
    if (msg.action === 'load-state') {
      const st = await loadState(null);
      reply(true, {
        tasksData: st.tasksData,
        showcaseData: st.showcaseData,
        hasDirectory: Boolean(st.directoryRef),
        directoryName: st.directoryName,
        source: st.source,
      });
      return;
    }

    if (msg.action === 'save-tasks') {
      const tasksData = msg.payload && msg.payload.tasksData;
      if (!tasksData || !Array.isArray(tasksData.tasks)) {
        reply(false, null, '任务数据格式无效');
        return;
      }
      tasksData.updatedAt = nowIso();
      const res = await saveState({ tasksData });
      reply(true, res);
      return;
    }

    if (msg.action === 'save-showcase') {
      const showcaseData = msg.payload && msg.payload.showcaseData;
      if (!showcaseData || !Array.isArray(showcaseData.items)) {
        reply(false, null, '陈列室数据格式无效');
        return;
      }
      showcaseData.updatedAt = nowIso();
      const res = await saveState({ showcaseData });
      reply(true, res);
      return;
    }

    if (msg.action === 'pick-project-dir') {
      if (typeof cindy.pick !== 'function') {
        reply(false, null, '当前 Cindy 宿主暂不支持目录选择（pick），数据已保存在插件内部 KV 中。');
        return;
      }
      const picked = await cindy.pick({
        mode: 'directory',
        access: 'files',
        title: '选择《彩虹城堡》重制项目目录（如 E:\\RainbowCastleRemake）',
      });
      if (!picked || !picked.ok) {
        reply(false, null, (picked && picked.errorCode === 'CANCELLED') ? '已取消选择目录' : (picked && picked.message) || '目录选择未完成');
        return;
      }
      const ref = picked.directoryRef;
      const name = picked.name || '已绑定项目目录';
      if (!ref) {
        reply(false, null, '当前宿主未返回 directoryRef，请确认宿主已启用 files 能力。');
        return;
      }
      const cur = await loadState(null);
      const diskTasks = await readJsonFromPicked(ref, TASKS_REL_PATH);
      const diskShowcase = await readJsonFromPicked(ref, SHOWCASE_REL_PATH);
      const finalTasks = diskTasks || cur.tasksData;
      const finalShowcase = diskShowcase || cur.showcaseData;
      const saveRes = await saveState({
        tasksData: finalTasks,
        showcaseData: finalShowcase,
        directoryRef: ref,
        directoryName: name,
      });
      reply(true, {
        directoryName: name,
        hasDirectory: true,
        tasksData: finalTasks,
        showcaseData: finalShowcase,
        syncedTo: saveRes.syncedTo,
      });
      return;
    }

    if (msg.action === 'sync-from-picked') {
      const st = await loadState(null);
      if (!st.directoryRef) {
        reply(false, null, '尚未绑定项目目录，请先点击「绑定项目目录」。');
        return;
      }
      const diskTasks = await readJsonFromPicked(st.directoryRef, TASKS_REL_PATH);
      const diskShowcase = await readJsonFromPicked(st.directoryRef, SHOWCASE_REL_PATH);
      const finalTasks = diskTasks || st.tasksData;
      const finalShowcase = diskShowcase || st.showcaseData;
      await saveState({ tasksData: finalTasks, showcaseData: finalShowcase });
      reply(true, {
        tasksData: finalTasks,
        showcaseData: finalShowcase,
        directoryName: st.directoryName,
      });
      return;
    }

    reply(false, null, `未知动作: ${msg.action}`);
  } catch (err) {
    reply(false, null, String(err && err.message ? err.message : err));
  }
};

// Handle host events (session switching) AND Agent tool-calls
cindy.onHostMessage(async (msg) => {
  if (!msg) return;

  // Auto-open right-side taskView when user switches to a conversation in the bound project directory
  if (msg.type === 'event') {
    if (msg.dropped) {
      autoOpenedSessions.clear();
    }
    if (msg.name === 'did-session-switched' && msg.data && msg.data.sessionId) {
      const { sessionId, workdir } = msg.data;
      const kv = await readKv();
      if (isBoundProjectWorkdir(workdir, kv) && !autoOpenedSessions.has(sessionId)) {
        autoOpenedSessions.add(sessionId);
        // Remember exact workdir path for future exact matching
        if (workdir && kv.boundWorkdir !== workdir) {
          await writeKv(Object.assign({}, kv, { boundWorkdir: workdir }));
        }
        await openTaskViewSafe(sessionId);
      }
    }
    return;
  }

  if (msg.type !== 'tool-call') return;
  const { callId, tool, args = {} } = msg;
  const ctx = args.session_context || null;

  // Learn project workdir if called inside a local Rainbow Castle session
  if (ctx && ctx.workdir_is_local && ctx.workdir) {
    const kv = await readKv();
    if (isBoundProjectWorkdir(ctx.workdir, kv) && kv.boundWorkdir !== ctx.workdir) {
      await writeKv(Object.assign({}, kv, { boundWorkdir: ctx.workdir }));
    }
  }

  try {
    if (tool === 'open_workbench') {
      const targetSessionId = ctx && ctx.session_id ? ctx.session_id : undefined;
      const opened = await openTaskViewSafe(targetSessionId);
      if (opened && opened.ok) {
        if (opened.sessionId) autoOpenedSessions.add(opened.sessionId);
        if (args.tab || args.sceneId) {
          setTimeout(() => {
            bc.postMessage({ type: 'navigate-tab', tab: args.tab || 'tasks', sceneId: args.sceneId || null });
          }, 300);
        }
        cindy.send({
          type: 'tool-result',
          callId,
          ok: true,
          result: {
            opened: true,
            sessionId: opened.sessionId || targetSessionId || null,
            note: '已在当前会话右侧栏打开「彩虹城堡工坊」，可点页签右上角最大化全屏或弹出为独立窗口拖到副屏。',
          },
        });
      } else {
        cindy.send({
          type: 'tool-result',
          callId,
          ok: false,
          errorCode: (opened && opened.errorCode) || 'OPEN_FAILED',
          message: (opened && opened.message) || '未能自动打开右侧任务页，请点击右侧栏或左侧「彩虹城堡工坊」手动打开。',
        });
      }
      return;
    }

    if (tool === 'get_project_status') {
      const st = await loadState(callId);
      const section = args.section || 'all';
      const payload = {
        source: st.source,
        boundDirectory: st.directoryName || st.boundWorkdir || null,
      };
      if (section === 'all' || section === 'milestones') {
        payload.gems = st.tasksData.gems || [];
      }
      if (section === 'all' || section === 'tasks') {
        payload.tasks = st.tasksData.tasks || [];
      }
      if (section === 'all' || section === 'showcase') {
        payload.showcase = st.showcaseData.items || [];
      }
      cindy.send({ type: 'tool-result', callId, ok: true, result: payload });
      return;
    }

    if (tool === 'upsert_task') {
      const st = await loadState(callId);
      const tasksData = JSON.parse(JSON.stringify(st.tasksData));
      tasksData.tasks = tasksData.tasks || [];
      tasksData.gems = tasksData.gems || [];

      let target = null;
      if (args.id) {
        target = tasksData.tasks.find((t) => t.id === args.id);
      }
      if (target) {
        if (args.phase !== undefined) target.phase = String(args.phase);
        if (args.title !== undefined) target.title = String(args.title);
        if (args.status !== undefined) target.status = String(args.status);
        if (args.priority !== undefined) target.priority = String(args.priority);
        if (args.owner !== undefined) target.owner = String(args.owner);
        if (args.note !== undefined) target.note = String(args.note);
      } else if (args.title) {
        target = {
          id: args.id || nextId('T', tasksData.tasks),
          phase: args.phase || 'M2 HD-2D 垂直切片',
          title: String(args.title),
          status: args.status || 'todo',
          priority: args.priority || 'P1',
          owner: args.owner || 'Lizi + AI',
          note: args.note || '',
        };
        tasksData.tasks.push(target);
      } else if (!args.gemId) {
        cindy.send({
          type: 'tool-result',
          callId,
          ok: false,
          errorCode: 'INVALID_ARGS',
          message: '新增任务必须提供 title，或提供已有任务 id / gemId 进行更新。',
        });
        return;
      }

      let updatedGem = null;
      if (args.gemId) {
        const g = tasksData.gems.find((x) => x.id === args.gemId);
        if (g && typeof args.gemProgress === 'number') {
          g.progress = Math.max(0, Math.min(100, Math.round(args.gemProgress)));
          updatedGem = g;
        }
      }

      tasksData.updatedAt = nowIso();
      const saveRes = await saveState({
        tasksData,
        boundWorkdir: ctx && ctx.workdir_is_local ? ctx.workdir : undefined,
        callId,
      });
      if (ctx && ctx.session_id) {
        await openTaskViewSafe(ctx.session_id);
      }
      cindy.send({
        type: 'tool-result',
        callId,
        ok: true,
        result: {
          task: target,
          gem: updatedGem,
          syncedTo: saveRes.syncedTo,
        },
      });
      return;
    }

    if (tool === 'add_showcase_item') {
      if (!args.title || !args.summary) {
        cindy.send({
          type: 'tool-result',
          callId,
          ok: false,
          errorCode: 'INVALID_ARGS',
          message: 'title 和 summary 为必填字符串。',
        });
        return;
      }
      const st = await loadState(callId);
      const showcaseData = JSON.parse(JSON.stringify(st.showcaseData));
      showcaseData.items = showcaseData.items || [];

      let item = args.id ? showcaseData.items.find((x) => x.id === args.id) : null;
      const today = new Date().toISOString().slice(0, 10);
      if (item) {
        item.title = String(args.title);
        item.summary = String(args.summary);
        if (args.category) item.category = String(args.category);
        if (args.status) item.status = String(args.status);
        if (args.previewAsset) item.previewAsset = String(args.previewAsset);
        if (Array.isArray(args.tags)) item.tags = args.tags.map(String);
        item.date = today;
      } else {
        item = {
          id: args.id || nextId('SH', showcaseData.items),
          category: args.category || '项目新成果',
          title: String(args.title),
          date: today,
          status: args.status || '最新',
          summary: String(args.summary),
          previewAsset: args.previewAsset || 'assets/game/sprite/30.png',
          tags: Array.isArray(args.tags) ? args.tags.map(String) : ['重制进展'],
        };
        showcaseData.items.unshift(item);
      }

      showcaseData.updatedAt = nowIso();
      const saveRes = await saveState({
        showcaseData,
        boundWorkdir: ctx && ctx.workdir_is_local ? ctx.workdir : undefined,
        callId,
      });
      if (ctx && ctx.session_id) {
        await openTaskViewSafe(ctx.session_id);
      }
      cindy.send({
        type: 'tool-result',
        callId,
        ok: true,
        result: {
          item,
          syncedTo: saveRes.syncedTo,
        },
      });
      return;
    }

    if (tool === 'sync_workspace_data') {
      const dir = args.direction || 'pull';
      if (dir === 'pull') {
        const wt = await readJsonFromWorkdir(callId, TASKS_REL_PATH);
        const ws = await readJsonFromWorkdir(callId, SHOWCASE_REL_PATH);
        if (!wt && !ws) {
          cindy.send({
            type: 'tool-result',
            callId,
            ok: false,
            errorCode: 'NOT_FOUND',
            message: '当前工作目录下未找到 project-hub/tasks.json 或 showcase.json，请确认当前任务目录为 E:\\RainbowCastleRemake。',
          });
          return;
        }
        const saveRes = await saveState({
          tasksData: wt || undefined,
          showcaseData: ws || undefined,
          boundWorkdir: ctx && ctx.workdir_is_local ? ctx.workdir : undefined,
        });
        cindy.send({
          type: 'tool-result',
          callId,
          ok: true,
          result: { direction: 'pull', loadedTasks: Boolean(wt), loadedShowcase: Boolean(ws), syncedTo: saveRes.syncedTo },
        });
        return;
      } else {
        const st = await loadState(null);
        const saveRes = await saveState({
          tasksData: st.tasksData,
          showcaseData: st.showcaseData,
          boundWorkdir: ctx && ctx.workdir_is_local ? ctx.workdir : undefined,
          callId,
        });
        cindy.send({
          type: 'tool-result',
          callId,
          ok: true,
          result: { direction: 'push', syncedTo: saveRes.syncedTo },
        });
        return;
      }
    }

    cindy.send({
      type: 'tool-result',
      callId,
      ok: false,
      errorCode: 'UNKNOWN_TOOL',
      message: `未知工具: ${tool}`,
    });
  } catch (err) {
    cindy.send({
      type: 'tool-result',
      callId,
      ok: false,
      errorCode: 'EXECUTION_ERROR',
      message: String(err && err.message ? err.message : err),
    });
  }
});
