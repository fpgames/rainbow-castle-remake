#!/usr/bin/env node
/**
 * Publishes Jev System One playtest runs (MP4 video + plain-Chinese chronological timeline
 * + deduplicated large-preview problem cards) into the live Rainbow Castle Studio:
 *   artifacts/rainbow-castle-studio/data/playtest_runs.json
 *   artifacts/rainbow-castle-studio/assets/playtest/<runId>/
 */

import fs from "node:fs";
import path from "node:path";
import { buildVideoFromExistingRun } from "./video_recorder.mjs";

export function cleanSceneLabel(sceneId, sceneName = "") {
  const clean = String(sceneName || "")
    .replace(/^第一章[·・\s]*/, "")
    .replace(/（核心枢纽）/g, "")
    .replace(/·主城与王宫/g, "")
    .replace(/初始村庄（([^）]+)）/g, "$1")
    .replace(/东亚大陆（北部大地图）/g, "东亚北部大地图")
    .replace(/彩虹城堡·东亚大陆传送阵/g, "东亚传送阵")
    .trim();
  return clean || `SC${sceneId}`;
}

export function formatMmSs(sec) {
  const s = Math.max(0, Math.round(Number(sec || 0)));
  const m = Math.floor(s / 60);
  const rem = s % 60;
  return `${String(m).padStart(2, "0")}:${String(rem).padStart(2, "0")}`;
}

function cleanDialogueText(raw = "") {
  return String(raw)
    .replace(/^推进对话\s*\([^)]*\):\s*/, "")
    .replace(/^旁白[:：]\s*/, "")
    .replace(/\\[bc]/g, " ")
    .replace(/\s+/g, " ")
    .trim();
}

function extractNpcNameFromAction(detail = "") {
  const m = String(detail).match(/[「"]([^」"]+)[」"]/);
  return m ? m[1].trim() : "";
}

function resolveStepTime(step, trace, stepTimeMap = {}) {
  if (stepTimeMap && stepTimeMap[step] !== undefined) return Number(stepTimeMap[step]);
  const hit = trace.find((t) => t.step === step);
  if (hit && typeof hit.videoTimeSec === "number") return hit.videoTimeSec;
  let best = 0;
  for (const [k, v] of Object.entries(stepTimeMap || {})) {
    if (Number(k) <= step && Number(v) >= best) best = Number(v);
  }
  return best;
}

export function condenseStoryChapters(trace = [], battleRecords = [], stepTimeMap = {}) {
  const chapters = [];
  let curChapter = null;

  const ensureChapter = (t) => {
    if (!curChapter || curChapter.sceneId !== t.sceneId) {
      curChapter = {
        index: chapters.length + 1,
        sceneId: t.sceneId,
        sceneName: cleanSceneLabel(t.sceneId, t.sceneName),
        startStep: t.step,
        videoTimeSec: resolveStepTime(t.step, trace, stepTimeMap),
        beats: [],
      };
      chapters.push(curChapter);
    }
    return curChapter;
  };

  let i = 0;
  while (i < trace.length) {
    const t = trace[i];
    const chap = ensureChapter(t);
    const timeSec = resolveStepTime(t.step, trace, stepTimeMap);

    // Merge "walk_to_npc" immediately followed by Dialogue in the same scene into 1 crisp step
    if (
      t.mode === "Explore" &&
      String(t.action).startsWith("walk_to_npc") &&
      i + 1 < trace.length &&
      trace[i + 1].mode === "Dialogue" &&
      trace[i + 1].sceneId === t.sceneId
    ) {
      const npcName = extractNpcNameFromAction(t.detail) || "NPC";
      const startStep = t.step;
      let firstShot = t.screenshot || null;
      const lines = [];
      let highlight = "";
      i++;
      while (i < trace.length && trace[i].mode === "Dialogue" && trace[i].sceneId === t.sceneId) {
        const d = trace[i].detail || "";
        const m = d.match(/推进对话\s*\(([^)]*)\):\s*(.*)/);
        const spk = m ? m[1].trim() : "";
        const txt = cleanDialogueText(m ? m[2] : d);
        if (txt) lines.push(spk && spk !== "旁白" ? `${spk}：${txt}` : txt);
        if (/加入队伍|获得|得到|学会/.test(txt)) highlight = txt;
        if (!firstShot && trace[i].screenshot) firstShot = trace[i].screenshot;
        i++;
      }

      chap.beats.push({
        kind: highlight ? "milestone" : "dialogue",
        icon: highlight ? "✨" : "💬",
        step: startStep,
        endStep: trace[i - 1]?.step ?? startStep,
        sceneId: t.sceneId,
        sceneName: chap.sceneName,
        videoTimeSec: timeSec,
        title: highlight ? `找到「${npcName}」对话 → ${highlight}` : `找到「${npcName}」对话`,
        subtitle: lines.length === 1 ? lines[0] : `完成 ${lines.length} 句剧情交流`,
        details: lines,
        screenshot: firstShot,
      });
      continue;
    }

    if (t.mode === "Dialogue") {
      const lines = [];
      const speakers = new Set();
      let highlight = "";
      let firstShot = t.screenshot || null;
      const startStep = t.step;
      while (i < trace.length && trace[i].mode === "Dialogue" && trace[i].sceneId === t.sceneId) {
        const d = trace[i].detail || "";
        const m = d.match(/推进对话\s*\(([^)]*)\):\s*(.*)/);
        const spk = m ? m[1].trim() : "";
        const txt = cleanDialogueText(m ? m[2] : d);
        if (spk && spk !== "旁白") speakers.add(spk);
        if (txt) lines.push(spk && spk !== "旁白" ? `${spk}：${txt}` : txt);
        if (/加入队伍|获得|得到|学会/.test(txt)) highlight = txt;
        if (!firstShot && trace[i].screenshot) firstShot = trace[i].screenshot;
        i++;
      }

      const spkList = [...speakers].slice(0, 2).join("与");
      let title;
      let subtitle = "";
      let icon = "💬";
      if (highlight) {
        icon = "✨";
        title = highlight;
        subtitle = `共 ${lines.length} 句剧情对话`;
      } else if (lines.length === 1 && speakers.size === 0) {
        icon = "📍";
        title = `抵达「${lines[0]}」`;
      } else if (spkList) {
        title = `${spkList}开场剧情对话`;
        subtitle = `共 ${lines.length} 句对话`;
      } else {
        title = `观看剧情对话（${lines.length} 句）`;
      }

      chap.beats.push({
        kind: highlight ? "milestone" : "dialogue",
        icon,
        step: startStep,
        endStep: trace[i - 1]?.step ?? startStep,
        sceneId: t.sceneId,
        sceneName: chap.sceneName,
        videoTimeSec: timeSec,
        title,
        subtitle,
        details: lines,
        screenshot: firstShot,
      });
      continue;
    }

    if (t.mode === "BlackNarration") {
      const lines = [];
      let firstShot = t.screenshot || null;
      const startStep = t.step;
      while (i < trace.length && trace[i].mode === "BlackNarration" && trace[i].sceneId === t.sceneId) {
        const cleaned = cleanDialogueText(trace[i].detail || "");
        if (cleaned) lines.push(cleaned);
        if (!firstShot && trace[i].screenshot) firstShot = trace[i].screenshot;
        i++;
      }
      const bestLine = lines[lines.length - 1] || "章节开场黑幕";
      chap.beats.push({
        kind: "narration",
        icon: "🎬",
        step: startStep,
        endStep: trace[i - 1]?.step ?? startStep,
        sceneId: t.sceneId,
        sceneName: chap.sceneName,
        videoTimeSec: timeSec,
        title: `观看章节黑幕：${bestLine}`,
        subtitle: "",
        details: lines,
        screenshot: firstShot,
      });
      continue;
    }

    if (t.mode === "Battle" || t.mode === "BattleOutcome") {
      const startStep = t.step;
      const actions = [];
      let firstShot = t.screenshot || null;
      let outcome = "";
      while (
        i < trace.length &&
        (trace[i].mode === "Battle" || trace[i].mode === "BattleOutcome") &&
        trace[i].sceneId === t.sceneId
      ) {
        if (trace[i].mode === "Battle") actions.push(trace[i].detail);
        else {
          const om = (trace[i].detail || "").match(/\(([^)]+)\)/);
          if (om) outcome = om[1];
        }
        if (!firstShot && trace[i].screenshot) firstShot = trace[i].screenshot;
        i++;
      }
      const rec = (battleRecords || []).find((b) => Math.abs(b.startStep - startStep) <= 1);
      const enemyStr = rec?.enemies?.length ? rec.enemies.join("、") : "野生魔物";
      const outcomeCn =
        (rec?.outcome || outcome) === "Victory"
          ? "胜利"
          : (rec?.outcome || outcome) === "Escaped"
            ? "撤离"
            : (rec?.outcome || outcome) === "Defeat"
              ? "战败"
              : "结束";
      const turns = rec?.turns || actions.length;
      const hpNote = rec ? `，全队最低血量 ${rec.lowestPartyHpPct}%` : "";
      chap.beats.push({
        kind: "battle",
        icon: "⚔️",
        step: startStep,
        endStep: trace[i - 1]?.step ?? startStep,
        sceneId: t.sceneId,
        sceneName: chap.sceneName,
        videoTimeSec: timeSec,
        title: `${rec?.isBoss ? "Boss 战" : "随机遇敌"}「${enemyStr}」· ${turns} 回合${outcomeCn}`,
        subtitle: `AI 自主选择出招${hpNote}`,
        details: actions,
        screenshot: firstShot,
      });
      continue;
    }

    if (t.mode === "Shop") {
      const startStep = t.step;
      const bought = [];
      let firstShot = t.screenshot || null;
      while (i < trace.length && trace[i].mode === "Shop" && trace[i].sceneId === t.sceneId) {
        if (trace[i].action === "shop_buy") bought.push(trace[i].detail);
        if (!firstShot && trace[i].screenshot) firstShot = trace[i].screenshot;
        i++;
      }
      chap.beats.push({
        kind: "shop",
        icon: "🛒",
        step: startStep,
        endStep: trace[i - 1]?.step ?? startStep,
        sceneId: t.sceneId,
        sceneName: chap.sceneName,
        videoTimeSec: timeSec,
        title: bought.length > 0 ? `在商铺购入 ${bought.length} 件物品` : "查看商铺货架后离开",
        subtitle: bought.join("；"),
        details: bought,
        screenshot: firstShot,
      });
      continue;
    }

    let icon = "🧭";
    let title = t.detail || t.action;
    if (t.mode === "Title") {
      icon = "🎮";
      title = "从标题页进入游戏";
    } else if (t.mode === "Choice") {
      icon = "🔀";
      title = title.replace(/^选择/, "在剧情选项中选择了");
    } else if (String(t.action).startsWith("walk_to_portal")) {
      icon = "🚪";
      const dst = extractNpcNameFromAction(t.detail).replace(/\s*\(SC\d+\)/g, "");
      title = dst ? `穿过传送门前往「${cleanSceneLabel(0, dst)}」` : title.replace(/^通过传送点前往/, "前往");
    } else if (String(t.action).startsWith("walk_to_npc")) {
      icon = "👣";
      const npcName = extractNpcNameFromAction(t.detail);
      title = npcName ? `步行走向「${npcName}」` : title;
    } else if (String(t.action).startsWith("equip_")) {
      icon = "🛡️";
    } else if (String(t.action).startsWith("use_item")) {
      icon = "🧪";
    }

    chap.beats.push({
      kind: t.mode.toLowerCase(),
      icon,
      step: t.step,
      endStep: t.step,
      sceneId: t.sceneId,
      sceneName: chap.sceneName,
      videoTimeSec: timeSec,
      title,
      subtitle: "",
      details: [],
      screenshot: t.screenshot || null,
    });
    i++;
  }

  return chapters;
}

export function groupFindingsForHumans(summary, trace = [], stepTimeMap = {}) {
  const f = summary.findings || {};
  const cards = [];

  for (const s of f.softlocks || []) {
    cards.push({
      id: `softlock_${s.step}`,
      severity: "blocker",
      severityLabel: "严重 · 卡死软锁",
      title: `在「${cleanSceneLabel(s.sceneId, s.sceneName)}」角色卡住无法继续`,
      explanation: s.reason,
      locations: [cleanSceneLabel(s.sceneId, s.sceneName)],
      count: 1,
      step: s.step,
      affectedSteps: [s.step],
      videoTimeSec: resolveStepTime(s.step, trace, stepTimeMap),
      screenshot: null,
    });
  }

  if ((f.consoleErrors || []).length > 0) {
    cards.push({
      id: "console_errors",
      severity: "blocker",
      severityLabel: "严重 · 程序报错",
      title: `Unity 控制台产生 ${f.consoleErrors.length} 条错误日志`,
      explanation: f.consoleErrors[0].slice(0, 120),
      locations: ["Unity Console"],
      count: f.consoleErrors.length,
      step: 1,
      affectedSteps: [1],
      videoTimeSec: 0,
      screenshot: null,
    });
  }

  const uiOverlap = [];
  const narrationGlitch = [];
  const exploreEdgeGlitch = [];
  const otherVisual = [];

  for (const v of f.visualAlerts || []) {
    if (v.mode === "Dialogue" && (v.uiProb ?? 0) >= 0.6) uiOverlap.push(v);
    else if (v.mode === "BlackNarration") narrationGlitch.push(v);
    else if (v.mode === "Explore" && (v.glitchProb ?? 0) >= 0.6) exploreEdgeGlitch.push(v);
    else otherVisual.push(v);
  }

  if (uiOverlap.length > 0) {
    const rep = uiOverlap.reduce((best, x) => ((x.uiProb ?? 0) > (best.uiProb ?? 0) ? x : best), uiOverlap[0]);
    const scenes = [...new Set(uiOverlap.map((x) => cleanSceneLabel(x.sceneId, x.sceneName)))];
    cards.push({
      id: "ui_dialogue_overlap",
      severity: "visual",
      severityLabel: "UI 遮挡",
      title: `2 人组队后，对话框与左下队伍卡片重叠${uiOverlap.length > 1 ? `（出现 ${uiOverlap.length} 次）` : ""}`,
      explanation: "丽莎入队后底部队伍栏变宽，与居中对话框边缘撞在一起；建议对话时自动收起队伍栏。",
      locations: scenes,
      count: uiOverlap.length,
      step: rep.step,
      affectedSteps: uiOverlap.map((x) => x.step),
      videoTimeSec: resolveStepTime(rep.step, trace, stepTimeMap),
      screenshot: rep.screenshot,
    });
  }

  if (narrationGlitch.length > 0) {
    const rep = narrationGlitch[0];
    const hasRawEscape = trace.some((t) => t.step === rep.step && /\\[bc]/.test(t.detail || ""));
    cards.push({
      id: "visual_black_narration",
      severity: "visual",
      severityLabel: "文案 / 过场",
      title: hasRawEscape ? "章节黑幕直接印出了原始代码符号「\\b」" : "章节黑幕过场画面显示异常",
      explanation: hasRawEscape
        ? "黑幕旁白漏掉了原版剧本 \\b 控制符清洗，玩家屏幕会直接看到「\\b第一章：」。"
        : "Jev 检测到黑幕过场渲染异常，请查看红框截图核实。",
      locations: [cleanSceneLabel(rep.sceneId, rep.sceneName)],
      count: narrationGlitch.length,
      step: rep.step,
      affectedSteps: narrationGlitch.map((x) => x.step),
      videoTimeSec: resolveStepTime(rep.step, trace, stepTimeMap),
      screenshot: rep.screenshot,
    });
  }

  if (exploreEdgeGlitch.length > 0) {
    const rep = exploreEdgeGlitch.reduce((best, x) => ((x.glitchProb ?? 0) > (best.glitchProb ?? 0) ? x : best), exploreEdgeGlitch[0]);
    const scenes = [...new Set(exploreEdgeGlitch.map((x) => cleanSceneLabel(x.sceneId, x.sceneName)))];
    cards.push({
      id: "visual_explore_edge",
      severity: "visual",
      severityLabel: "镜头穿帮",
      title: `角色走到地图边缘时，画面左侧露出空白虚空${exploreEdgeGlitch.length > 1 ? `（${exploreEdgeGlitch.length} 处）` : ""}`,
      explanation: "相机没有锁定在地图边界范围内，出生或贴边移动时会拍到地图外的空背景。",
      locations: scenes,
      count: exploreEdgeGlitch.length,
      step: rep.step,
      affectedSteps: exploreEdgeGlitch.map((x) => x.step),
      videoTimeSec: resolveStepTime(rep.step, trace, stepTimeMap),
      screenshot: rep.screenshot,
    });
  }

  for (const v of otherVisual) {
    cards.push({
      id: `visual_other_${v.step}`,
      severity: "visual",
      severityLabel: "画面异常",
      title: `在「${cleanSceneLabel(v.sceneId, v.sceneName)}」检测到疑似画面缺陷`,
      explanation: "视觉模型标出红框异常区域，点击截图或跳转录像核实。",
      locations: [cleanSceneLabel(v.sceneId, v.sceneName)],
      count: 1,
      step: v.step,
      affectedSteps: [v.step],
      videoTimeSec: resolveStepTime(v.step, trace, stepTimeMap),
      screenshot: v.screenshot,
    });
  }

  for (const c of f.confusionHotspots || []) {
    const confPct = c.confidence !== null && c.confidence !== undefined ? `${Math.round(c.confidence * 100)}%` : "-";
    const shotEntry = trace.find((t) => t.step === c.step && t.screenshot);
    const sceneShort = cleanSceneLabel(c.sceneId, c.sceneName);
    const cleanReason = (c.note || "")
      .replace(/^探索决策低置信度\/易迷路：/, "")
      .replace(/当前目标「([^」]+)」[，,]选择\s*/, "任务指引写着「$1」，但 AI 犹豫后先去做了：");
    cards.push({
      id: `ux_confusion_${c.step}`,
      severity: "ux",
      severityLabel: "引导易迷路",
      title: `新手在「${sceneShort}」拿不准下一步该找谁（把握度仅 ${confPct}）`,
      explanation: cleanReason || "当前地图任务指引与周边可交互对象不够一致，玩家容易犹豫。",
      locations: [sceneShort],
      count: 1,
      step: c.step,
      affectedSteps: [c.step],
      videoTimeSec: resolveStepTime(c.step, trace, stepTimeMap),
      screenshot: shotEntry?.screenshot || null,
    });
  }

  return cards;
}

export function buildHumanVerdict(summary, groupedFindings) {
  const scenes = (summary.visitedScenes || []).length;
  const battles = (summary.findings?.battleRecords || []).length;
  const blockers = groupedFindings.filter((c) => c.severity === "blocker").length;
  const visuals = groupedFindings.filter((c) => c.severity === "visual").length;
  const uxs = groupedFindings.filter((c) => c.severity === "ux").length;

  const modeCn = summary.mode === "blind" ? "盲测" : summary.mode === "regression" ? "主线回归" : "冒烟测试";
  const progressPart = `Jev ${modeCn}走过 ${scenes} 张地图${battles > 0 ? `、打完 ${battles} 场战斗` : ""}`;

  if (blockers > 0) return `${progressPart}，发现 ${blockers} 项严重阻断问题需优先修复。`;
  if (visuals === 0 && uxs === 0) return `${progressPart}，全程零卡死、零报错、画面与引导均正常。`;
  const parts = [];
  if (visuals > 0) parts.push(`${visuals} 项画面/UI 问题`);
  if (uxs > 0) parts.push(`${uxs} 处引导疑点`);
  return `${progressPart}，零卡死零报错；共抓出 ${parts.join("、")}。`;
}

export function inferRunPurpose(summary, routeChain = []) {
  if (summary.purpose) return summary.purpose;
  const startCn =
    summary.startMode === "title_prologue"
      ? "从标题页→序章开局"
      : summary.startMode === "title"
        ? "从标题页开局"
        : summary.startMode === "prologue"
          ? "从序章剧情开局"
          : "从彩虹城堡开局";
  if (summary.mode === "blind") {
    return `不给攻略的新手盲测：${startCn}，验证玩家能否看懂引导自主推进，同时排查界面遮挡与画面穿帮`;
  }
  if (summary.mode === "regression") {
    if (summary.chapter === 0) {
      return `序章全过场主线回归：${startCn}，核验开场动画(SC100~104)、萨班帝都(SC1001)、彩虹城堡招丽莎(SC1003)至东亚大陆抵达闭环`;
    }
    return `第 ${summary.chapter} 章主线通关回归：${startCn}，核验跨图、商店、战斗与存读档闭环`;
  }
  return `快速流程冒烟测试：${startCn}，验证实机桥接与基础游玩链路（${routeChain.length} 张图）`;
}

export function buildStudioRunTitle(summary, chapters = [], battleCount = 0) {
  if (summary.title) return summary.title;
  const routeChain = chapters.map((c) => c.sceneName);
  const sceneIds = new Set([
    ...(summary.visitedScenes || []),
    ...chapters.map((c) => c.sceneId).filter(Boolean),
  ]);
  const hasPrologue =
    summary.startMode === "prologue" ||
    summary.startMode === "title_prologue" ||
    [...sceneIds].some((id) => (id >= 100 && id <= 104) || id === 1001);
  const hasChapter1 = summary.chapter !== 0 && [...sceneIds].some((id) => id >= 1006 && id <= 1025);
  const scopePrefix =
    summary.chapter === 0
      ? "序章全过场"
      : hasPrologue && hasChapter1
        ? `序章 + 第 ${summary.chapter} 章`
        : hasPrologue
          ? "序章"
          : `第 ${summary.chapter} 章`;
  const modeSuffix =
    summary.mode === "regression"
      ? "主线全流程回归"
      : summary.mode === "smoke"
        ? "流程冒烟"
        : battleCount > 0
          ? "深度盲测"
          : "开局盲测";
  if (battleCount > 0 || summary.mode === "regression") {
    const battlePart = battleCount > 0 ? ` · 含 ${battleCount} 场战斗` : "";
    return `${scopePrefix}${modeSuffix}（跨 ${routeChain.length} 图${battlePart}）`;
  }
  return `${scopePrefix}${modeSuffix}（${routeChain.join(" → ")}）`;
}

export async function publishRunToStudio(runJsonPath, { studioDir = "artifacts/rainbow-castle-studio", maxRuns = 12 } = {}) {
  const absJson = path.resolve(runJsonPath);
  const absStudio = path.resolve(studioDir);
  if (!fs.existsSync(absStudio)) {
    return { ok: false, reason: `Studio directory not found: ${absStudio}` };
  }

  const raw = JSON.parse(fs.readFileSync(absJson, "utf8"));
  const summary = raw.summary;
  const trace = raw.trace || [];
  const runId = summary.runId;

  const assetDirRel = `assets/playtest/${runId}`;
  const assetDirAbs = path.join(absStudio, assetDirRel);
  fs.mkdirSync(assetDirAbs, { recursive: true });

  let stepTimeMap = summary.video?.stepStartTimeSec || {};
  let videoSrc = summary.video?.path;
  let videoDurationSec = summary.video?.durationSec || 0;
  let videoFrameCount = summary.video?.frameCount || 0;

  if (!videoSrc || !fs.existsSync(videoSrc)) {
    const fallbackMp4 = path.join(path.dirname(absJson), `${runId}.mp4`);
    const built = await buildVideoFromExistingRun(absJson, fallbackMp4);
    if (built.ok) {
      videoSrc = built.outputPath;
      videoDurationSec = built.durationSec;
      videoFrameCount = built.frameCount;
      stepTimeMap = built.stepStartTimeSec || stepTimeMap;
    }
  }

  let videoRel = null;
  if (videoSrc && fs.existsSync(videoSrc)) {
    const dstMp4 = path.join(assetDirAbs, "playthrough.mp4");
    fs.copyFileSync(videoSrc, dstMp4);
    videoRel = `./${assetDirRel}/playthrough.mp4`;
  }

  const copiedShots = new Map();
  const copyShotRel = (srcPath) => {
    if (!srcPath || !fs.existsSync(srcPath)) return null;
    if (copiedShots.has(srcPath)) return copiedShots.get(srcPath);
    const fname = path.basename(srcPath);
    fs.copyFileSync(srcPath, path.join(assetDirAbs, fname));
    const rel = `./${assetDirRel}/${fname}`;
    copiedShots.set(srcPath, rel);
    return rel;
  };

  const chapters = condenseStoryChapters(trace, summary.findings?.battleRecords, stepTimeMap).map((ch) => ({
    ...ch,
    beats: ch.beats.map((b) => ({
      ...b,
      screenshot: copyShotRel(b.screenshot),
    })),
  }));

  const findings = groupFindingsForHumans(summary, trace, stepTimeMap).map((card) => ({
    ...card,
    screenshot: copyShotRel(card.screenshot),
  }));

  const timeline = [];
  for (const ch of chapters) {
    for (const b of ch.beats) {
      const matchedProblems = findings
        .filter((f) => (f.affectedSteps || [f.step]).some((s) => s >= b.step && s <= (b.endStep ?? b.step)))
        .map((f) => ({ id: f.id, severity: f.severity, label: f.severityLabel, title: f.title }));
      timeline.push({
        seq: timeline.length + 1,
        sceneId: ch.sceneId,
        sceneName: ch.sceneName,
        kind: b.kind,
        icon: b.icon || "🧭",
        step: b.step,
        videoTimeSec: b.videoTimeSec,
        title: b.title,
        subtitle: b.subtitle,
        details: b.details || [],
        screenshot: b.screenshot,
        problems: matchedProblems,
      });
    }
  }

  const routeChain = chapters.map((c) => c.sceneName);
  const purpose = inferRunPurpose(summary, routeChain);
  const battleCount = (summary.findings?.battleRecords || []).length;

  const distinctTitle = buildStudioRunTitle(summary, chapters, battleCount);

  const gallery = [];
  const seenGallery = new Set();
  for (const card of findings) {
    if (card.screenshot && !seenGallery.has(card.screenshot)) {
      seenGallery.add(card.screenshot);
      gallery.push({
        label: card.title,
        tag: card.severityLabel,
        videoTimeSec: card.videoTimeSec,
        image: card.screenshot,
        isAlert: true,
      });
    }
  }
  for (const item of timeline) {
    if (item.screenshot && !seenGallery.has(item.screenshot) && gallery.length < 12) {
      seenGallery.add(item.screenshot);
      gallery.push({
        label: `${item.sceneName} · ${item.title}`,
        tag: formatMmSs(item.videoTimeSec),
        videoTimeSec: item.videoTimeSec,
        image: item.screenshot,
        isAlert: false,
      });
    }
  }

  const record = {
    runId,
    title: distinctTitle,
    purpose,
    routeChain,
    mode: summary.mode,
    chapter: summary.chapter,
    provider: summary.provider,
    model: summary.model,
    isLiveJev: summary.provider === "typesafe-jev-live",
    startedAt: summary.startedAt,
    durationSec: summary.durationSec,
    stepsExecuted: summary.stepsExecuted,
    visitedSceneCount: (summary.visitedScenes || []).length,
    battleCount,
    blockerCount: findings.filter((c) => c.severity === "blocker").length,
    visualCount: findings.filter((c) => c.severity === "visual").length,
    uxCount: findings.filter((c) => c.severity === "ux").length,
    costUsd: Number((summary.jevStats?.estimatedCostUsd || 0).toFixed(6)),
    verdict: buildHumanVerdict(summary, findings),
    status: findings.some((c) => c.severity === "blocker")
      ? "fail"
      : findings.length > 0
        ? "attention"
        : "pass",
    video: videoRel
      ? { url: videoRel, durationSec: videoDurationSec, frameCount: videoFrameCount }
      : null,
    findings,
    timeline,
    chapters,
    gallery,
  };

  const dataPath = path.join(absStudio, "data", "playtest_runs.json");
  fs.mkdirSync(path.dirname(dataPath), { recursive: true });
  let existing = { updatedAt: new Date().toISOString(), runs: [] };
  if (fs.existsSync(dataPath)) {
    try {
      existing = JSON.parse(fs.readFileSync(dataPath, "utf8"));
    } catch {
      existing = { updatedAt: new Date().toISOString(), runs: [] };
    }
  }

  const nextRuns = [record, ...(existing.runs || []).filter((r) => r.runId !== runId)].slice(0, maxRuns);
  fs.writeFileSync(
    dataPath,
    JSON.stringify({ updatedAt: new Date().toISOString(), runs: nextRuns }, null, 2),
    "utf8"
  );

  return { ok: true, dataPath, record };
}

if (
  process.argv[1] &&
  path.resolve(process.argv[1]) === path.resolve(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, "$1"))
) {
  const target = process.argv[2];
  if (!target) {
    console.error("Usage: node tools/playtest/publish_to_studio.mjs <path-to-run.json>");
    process.exit(1);
  }
  publishRunToStudio(target)
    .then((res) => {
      console.log(
        JSON.stringify(
          {
            ok: res.ok,
            runId: res.record?.runId,
            title: res.record?.title,
            timelineSteps: res.record?.timeline?.length,
            findingsCount: res.record?.findings?.length,
            video: res.record?.video,
          },
          null,
          2
        )
      );
    })
    .catch((err) => {
      console.error(err);
      process.exit(1);
    });
}
