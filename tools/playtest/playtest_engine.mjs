/**
 * Jev System One Playtest Engine (Code-Owned Truth Table + Memory + Telemetry + Markdown Report)
 *
 * Architecture:
 * - Jev answers atomic typed questions (Choice / Noul / Score / Box) with calibrated probabilities.
 * - Code owns exact state tracking, anti-loop protection, auto-save before danger, truth-table routing,
 *   calibrated-confidence player-confusion detection, visual defect box flagging, and final report generation.
 */

import fs from "node:fs";
import path from "node:path";
import { imageAssetFromFile } from "./jev_client.mjs";
import {
  THRESHOLDS,
  buildBattleRequest,
  buildDialogueChoiceRequest,
  buildExploreRequest,
  buildShopRequest,
  buildVisualQaQuestions,
} from "./jev_questions.mjs";
import { drawDefectBoxAnnotation } from "./unity_bridge.mjs";
import { PlaytestVideoRecorder } from "./video_recorder.mjs";

export class PlayerMemory {
  constructor() {
    this.visitedScenes = new Set();
    this.talkedNpcsByScene = new Map();
    this.triggeredZonesByScene = new Map();
    this.recentActions = [];
    this.lastObjective = "";
    this.lastKeyItemsSig = "";
    this.sameActionStreak = 0;
    this.lastActionSig = "";
    this.shopVisitedInScene = new Set();
    this.shopCheckedGoldByScene = new Map();
    this.defeatedBossScenes = new Set();
    this.grindTargetLevel = 0;
    this.needsTownResupply = false;
  }

  recordScene(sceneId) {
    if (sceneId > 0) this.visitedScenes.add(sceneId);
  }

  getTalkedNpcs(sceneId) {
    if (!this.talkedNpcsByScene.has(sceneId)) this.talkedNpcsByScene.set(sceneId, new Set());
    return this.talkedNpcsByScene.get(sceneId);
  }

  getTriggeredZones(sceneId) {
    if (!this.triggeredZonesByScene.has(sceneId)) this.triggeredZonesByScene.set(sceneId, new Set());
    return this.triggeredZonesByScene.get(sceneId);
  }

  /**
   * When story objective or key items advance, clear "already talked" marks so NPCs
   * whose dialogue unlocks new quests become fresh candidates again!
   */
  syncStoryProgress(obs) {
    const obj = obs.quest?.objective || "";
    const keySig = (obs.inventory || [])
      .filter((i) => i.isKeyItem || i.isGem)
      .map((i) => `${i.id}:${i.count}`)
      .join(",");

    if (this.lastObjective && (obj !== this.lastObjective || keySig !== this.lastKeyItemsSig)) {
      this.talkedNpcsByScene.clear();
      this.triggeredZonesByScene.clear();
    }
    this.lastObjective = obj;
    this.lastKeyItemsSig = keySig;
  }

  recordAction(sig, summary) {
    if (sig === this.lastActionSig) this.sameActionStreak += 1;
    else {
      this.sameActionStreak = 1;
      this.lastActionSig = sig;
    }
    this.recentActions.push(summary);
    if (this.recentActions.length > 16) this.recentActions.shift();
  }
}

/**
 * Distinguish true scripted Boss encounters (canRun === false) from random wild encounters
 * whose elite-sized monsters (e.g. Witch Forest 绿袍巫师/树精/蝎子王/火焰鸟) carry ActorDef.IsBoss = true
 * for 3D sprite scaling while remaining escapable wild battles (canRun === true).
 */
export function isScriptedBossBattle(battle) {
  if (!battle) return false;
  if (typeof battle.canRun === "boolean") return !battle.canRun;
  return (battle.enemies || []).some((e) => e.isBoss);
}

/**
 * Pure Truth-Table selector for Explore mode:
 * Prevents infinite loops if Jev repeats the same action >= 3 times by falling back to the
 * highest-probability alternative that hasn't been spammed.
 */
export function resolveExploreChoice(choiceAnswer, candidateActions, memory, sceneId) {
  const keys = Object.keys(candidateActions);
  if (keys.length === 0) return { key: null, candidate: null, overridden: false };

  let picked = choiceAnswer?.choice;
  if (!picked || !candidateActions[picked]) picked = keys[0];

  const sig = `${sceneId}:${picked}`;
  let overridden = false;
  if (picked !== "patrol_grind" && memory.lastActionSig === sig && memory.sameActionStreak >= 2 && keys.length > 1) {
    // Pick next highest probability candidate from Jev's calibrated distribution
    const probs = choiceAnswer?.probabilities || {};
    const sorted = [...keys].sort((a, b) => (probs[b] ?? 0) - (probs[a] ?? 0));
    const alt = sorted.find((k) => k !== picked);
    if (alt) {
      picked = alt;
      overridden = true;
    }
  }
  return { key: picked, candidate: candidateActions[picked], overridden };
}

export async function runPlaytestSession({
  bridge,
  jevClient,
  mode = "blind",
  chapter = 1,
  startMode = "castle",
  scope = "all",
  includeOptional = false,
  maxSteps = 0,
  stagnationLimit = 220,
  visual = true,
  recordVideo = null,
  reportDir = "project-hub/playtest-reports",
  runId = null,
  onStep = null,
}) {
  const startedAt = new Date();
  const safeStamp = startedAt.toISOString().replace(/[:.]/g, "-").slice(0, 19);
  const id = runId || `${safeStamp}_${mode}_ch${chapter}`;
  const absReportDir = path.resolve(reportDir);
  const shotsDir = path.join(absReportDir, `${id}_shots`);
  const wantVideo = recordVideo !== null ? Boolean(recordVideo) : Boolean(visual && typeof bridge.captureGameView === "function");
  fs.mkdirSync(absReportDir, { recursive: true });
  if (visual || wantVideo) fs.mkdirSync(shotsDir, { recursive: true });
  const recorder = wantVideo
    ? new PlaytestVideoRecorder({ framesDir: path.join(absReportDir, `${id}_video_frames`) })
    : null;

  const memory = new PlayerMemory();
  const trace = [];
  const findings = {
    softlocks: [],
    confusionHotspots: [],
    visualAlerts: [],
    battleRecords: [],
    consoleErrors: [],
    milestonesReached: [],
    screenshots: [],
  };

  let activeBattle = null;
  let lastVisualKey = "";
  let battleSpeedSet = false;
  let autoSavedScenes = new Set();

  // 1. Ensure Unity PlayMode & clean reset (or resume from a real Save Slot via startMode="load:3")
  await bridge.ensurePlayMode();
  if (typeof startMode === "string" && startMode.startsWith("load:")) {
    const slot = Number(startMode.slice(5)) || 3;
    await bridge.reset("title");
    await bridge.actAndWait("load_slot", { slot });
  } else if (startMode === "title_prologue") {
    await bridge.reset("title");
  } else {
    await bridge.reset(startMode);
  }
  let obs = await bridge.observe(true);
  memory.recordScene(obs.scene?.id ?? 0);
  memory.syncStoryProgress(obs);

  const captureVisualCheck = async (tag, modeLabel, sceneId) => {
    if (!visual) return { imagePath: null, asset: null };
    const shotName = `step_${String(trace.length + 1).padStart(3, "0")}_${tag}_SC${sceneId}.png`;
    const shotPath = path.join(shotsDir, shotName);
    try {
      await bridge.captureGameView(shotPath, { maxDim: 1280 });
      findings.screenshots.push({ step: trace.length + 1, mode: modeLabel, sceneId, path: shotPath });
      return { imagePath: shotPath, asset: imageAssetFromFile(shotPath) };
    } catch (err) {
      return { imagePath: null, asset: null, error: err.message };
    }
  };

  const inspectVisualAnswers = async (answers, shotPath, stepNum, obsSnap) => {
    if (!answers || !shotPath) return;
    const glitchProb = answers.visual_glitch?.noul ?? 0;
    const uiProb = answers.ui_defect?.noul ?? 0;
    const qualScore = answers.visual_quality?.score ?? null;
    if (glitchProb >= THRESHOLDS.NOUL_VISUAL_GLITCH || uiProb >= THRESHOLDS.NOUL_UI_DEFECT) {
      const boxCoords = answers.defect_box?.box ?? null;
      let annotatedPath = null;
      if (boxCoords) {
        annotatedPath = shotPath.replace(/\.png$/i, "_annotated.png");
        await drawDefectBoxAnnotation(
          shotPath,
          annotatedPath,
          boxCoords,
          `glitch=${glitchProb.toFixed(2)} ui=${uiProb.toFixed(2)}`
        );
      }
      findings.visualAlerts.push({
        step: stepNum,
        sceneId: obsSnap.scene?.id,
        sceneName: obsSnap.scene?.name,
        mode: obsSnap.mode,
        glitchProb,
        uiProb,
        qualityScore: qualScore,
        box: boxCoords,
        screenshot: annotatedPath || shotPath,
      });
    }
  };

  let stopReason = "max_steps_reached";
  const effectiveMaxSteps = typeof maxSteps === "number" && maxSteps > 0 ? maxSteps : Number.POSITIVE_INFINITY;
  const maxStagnantSteps = typeof stagnationLimit === "number" && stagnationLimit > 0 ? stagnationLimit : 220;
  let lastProgressSig = "";
  let stepsSinceProgress = 0;
  let consecutiveBusyTicks = 0;

  try {
  for (let step = 1; step <= effectiveMaxSteps; step++) {
    obs = await bridge.observe(obs.mode === "Explore" || true);
    if (!obs.playing || obs.mode === "NotPlaying") {
      stopReason = "playmode_stopped";
      break;
    }
    const sceneId = obs.scene?.id ?? 0;
    const sceneName = obs.scene?.name ?? `SC${sceneId}`;
    memory.recordScene(sceneId);
    memory.syncStoryProgress(obs);

    // If Unity is mid-cutscene/animation (Busy/Booting), capture motion frames and wait without consuming progress budget
    if (obs.mode === "Busy" || obs.mode === "Booting") {
      consecutiveBusyTicks += 1;
      if (recorder && typeof bridge.captureGameView === "function" && obs.mode === "Busy") {
        const dst = recorder.nextFramePath(`b${step}_${consecutiveBusyTicks}_busy`);
        try {
          const p = await bridge.captureGameView(dst, { maxDim: 1280 });
          recorder.addFrame({ filePath: p, step, sceneId, mode: "Busy", kind: "motion" });
        } catch {
          // Non-fatal frame drop while cutscene plays
        }
      }
      if (consecutiveBusyTicks >= 120) {
        findings.softlocks.push({
          step,
          sceneId,
          sceneName,
          reason: `连续 ${consecutiveBusyTicks} 次处于 ${obs.mode} 状态未能恢复交互，疑似过场卡死`,
        });
        stopReason = "busy_softlock";
        break;
      }
      await new Promise((resolve) => setTimeout(resolve, 320));
      step -= 1;
      continue;
    }
    consecutiveBusyTicks = 0;

    // Track real progress for unlimited-step goal-driven runs (level-up, new scene, new key item/gem, new milestone)
    const partyLvSum = (obs.party || []).reduce((acc, m) => acc + (m.level ?? 1), 0);
    const partyCount = (obs.party || []).length;
    const keySig = (obs.inventory || [])
      .filter((i) => i.isKeyItem || i.isGem)
      .map((i) => `${i.id}:${i.count}`)
      .join(",");
    const progSig = `${memory.visitedScenes.size}|${obs.quest?.objective || ""}|${partyCount}|${partyLvSum}|${keySig}|${(obs.gemsOwned || []).join(",")}`;
    if (progSig !== lastProgressSig) {
      lastProgressSig = progSig;
      stepsSinceProgress = 0;
    } else {
      stepsSinceProgress += 1;
      if (!Number.isFinite(effectiveMaxSteps) && stepsSinceProgress >= maxStagnantSteps) {
        stopReason = "stagnation_detected";
        findings.softlocks.push({
          step,
          sceneId,
          sceneName,
          reason: `连续 ${stepsSinceProgress} 步未产生任何实质进度（无新场景/无升级/无新道具/无新里程碑），触发停滞熔断`,
        });
        break;
      }
    }

    // Track milestone progress
    const curObj = obs.quest?.objective || "";
    if (curObj && !findings.milestonesReached.some((m) => m.objective === curObj)) {
      findings.milestonesReached.push({ step, sceneId, sceneName, objective: curObj });
    }

    // Track console errors
    if ((obs.console?.errorCount ?? 0) > findings.consoleErrors.length) {
      for (const errLine of obs.console.recentErrors || []) {
        if (!findings.consoleErrors.includes(errLine)) findings.consoleErrors.push(errLine);
      }
    }

    // Check victory/goal termination for Prologue (chapter=0) and Chapter 1 (chapter=1)
    if (chapter === 0 && sceneId === 1006 && obs.mode === "Explore") {
      if (obs.scene?.canSave) await bridge.act("save_slot", { slot: 3 });
      stopReason = "prologue_completed";
      break;
    }
    const gems = obs.gemsOwned || [];
    if (chapter === 1 && gems.includes("黄宝石") && gems.includes("绿宝石") && sceneId === 1003) {
      stopReason = "chapter_1_completed";
      break;
    }

    // Visual QA trigger: capture whenever mode or scene changes (keeps cost & runtime super crisp)
    const visualKey = `${obs.mode}:${sceneId}`;
    let shot = { imagePath: null, asset: null };
    if (visual && visualKey !== lastVisualKey && obs.mode !== "Busy") {
      shot = await captureVisualCheck(obs.mode.toLowerCase(), obs.mode, sceneId);
      lastVisualKey = visualKey;
    }

    // Record step frame for MP4 replay (reuse visual QA frame if already captured, else grab frame)
    if (recorder && typeof bridge.captureGameView === "function" && obs.mode !== "Busy") {
      let framePath = shot.imagePath;
      if (!framePath) {
        const dst = recorder.nextFramePath(`s${step}_${obs.mode.toLowerCase()}`);
        try {
          framePath = await bridge.captureGameView(dst, { maxDim: 1280 });
        } catch {
          framePath = null;
        }
      }
      if (framePath) {
        recorder.addFrame({
          filePath: framePath,
          step,
          sceneId,
          mode: obs.mode,
          kind: obs.mode === "Dialogue" || obs.mode === "BlackNarration" ? "dialogue" : "beat",
        });
      }
    }

    const motionTickOpt =
      recorder && typeof bridge.captureGameView === "function"
        ? {
            motionFrameIntervalMs: 420,
            onMotionTick: async (tickObs) => {
              const dst = recorder.nextFramePath(`m${step}`);
              const p = await bridge.captureGameView(dst, { maxDim: 1280 });
              recorder.addFrame({
                filePath: p,
                step,
                sceneId: tickObs?.scene?.id ?? sceneId,
                mode: tickObs?.mode ?? "Motion",
                kind: "motion",
              });
            },
          }
        : {};

    let stepEntry = {
      step,
      mode: obs.mode,
      sceneId,
      sceneName,
      playerTile: [obs.player?.x ?? 0, obs.player?.y ?? 0],
      gold: obs.player?.gold ?? 0,
      action: "",
      detail: "",
      jevModel: null,
      confidence: null,
      latencyMs: null,
      screenshot: shot.imagePath,
      videoTimeSec: recorder ? recorder.getTimeForStep(step) : null,
    };

    // === TRUTH TABLE BY GAME MODE ===
    if (obs.mode === "Title") {
      if (shot.asset) {
        const qaRes = await jevClient.systemOne({
          state: { screen: "Title Screen", frame: "<game_frame>" },
          questions: buildVisualQaQuestions("<game_frame>"),
          assets: { "<game_frame>": shot.asset },
        });
        await inspectVisualAnswers(qaRes.answers, shot.imagePath, step, obs);
      }
      const actName = startMode === "prologue" || startMode === "title_prologue" ? "start_prologue" : "start_castle";
      stepEntry.action = actName;
      stepEntry.detail = actName === "start_prologue" ? "标题页开始序章新游戏" : "标题页进入彩虹城堡主线";
      const r = await bridge.actAndWait(actName, {}, motionTickOpt);
      obs = r.obs;
    } else if (obs.mode === "BlackNarration" || obs.mode === "Dialogue") {
      if (shot.asset) {
        const qaRes = await jevClient.systemOne({
          state: { screen: obs.mode, speaker: obs.dialogue?.speaker || "", text: obs.dialogue?.text || "", frame: "<game_frame>" },
          questions: buildVisualQaQuestions("<game_frame>"),
          assets: { "<game_frame>": shot.asset },
        });
        await inspectVisualAnswers(qaRes.answers, shot.imagePath, step, obs);
      }
      stepEntry.action = "advance";
      stepEntry.detail = `推进对话 (${obs.dialogue?.speaker || "旁白"}): ${(obs.dialogue?.text || "").slice(0, 36)}`;
      const r = await bridge.actAndWait("advance", {}, motionTickOpt);
      obs = r.obs;
    } else if (obs.mode === "Choice") {
      const req = buildDialogueChoiceRequest(obs, memory, { mode, visualRef: shot.asset ? "<game_frame>" : null });
      const res = await jevClient.systemOne({
        state: req.state,
        questions: req.questions,
        assets: shot.asset ? { "<game_frame>": shot.asset } : null,
      });
      await inspectVisualAnswers(res.answers, shot.imagePath, step, obs);

      const ans = res.answers.dialogue_choice;
      const ambig = res.answers.choice_ambiguity?.noul ?? 0;
      const picked = req.candidateActions[ans?.choice] || Object.values(req.candidateActions)[0];
      stepEntry.jevModel = res.model;
      stepEntry.confidence = ans?.confidence ?? null;
      stepEntry.latencyMs = res.latencyMs;
      stepEntry.action = `choose:${picked.index}`;
      stepEntry.detail = picked.label;

      if ((ans?.confidence ?? 1) < THRESHOLDS.LOW_CONFIDENCE_CONFUSION || ambig >= THRESHOLDS.NOUL_CHOICE_AMBIGUOUS) {
        findings.confusionHotspots.push({
          step,
          sceneId,
          sceneName,
          type: "dialogue_choice_ambiguity",
          confidence: ans?.confidence ?? null,
          noulProb: ambig,
          note: `对话选项歧义：${obs.dialogue?.text || ""} → 选择 ${picked.label}`,
        });
      }

      if (picked.label.includes("离开") && (obs.dialogue?.speaker || "").includes("店")) {
        memory.shopCheckedGoldByScene.set(sceneId, obs.player?.gold ?? 0);
        memory.needsTownResupply = false;
      }
      const r = await bridge.actAndWait("choose", { index: picked.index }, motionTickOpt);
      obs = r.obs;
    } else if (obs.mode === "Shop") {
      const req = buildShopRequest(obs, { visualRef: shot.asset ? "<game_frame>" : null });
      const candidateKeys = Object.keys(req.candidateActions);
      let picked = req.candidateActions.leave_shop;

      // Only ask Jev if there's an actual affordable upgrade/consumable choice OR a visual screenshot to inspect
      if (candidateKeys.length > 1 || shot.asset) {
        const res = await jevClient.systemOne({
          state: req.state,
          questions: req.questions,
          assets: shot.asset ? { "<game_frame>": shot.asset } : null,
        });
        await inspectVisualAnswers(res.answers, shot.imagePath, step, obs);
        const ans = res.answers.shop_pick;
        picked = req.candidateActions[ans?.choice] || req.candidateActions.leave_shop;
        stepEntry.jevModel = res.model;
        stepEntry.confidence = ans?.confidence ?? null;
        stepEntry.latencyMs = res.latencyMs;
      }

      stepEntry.action = picked.action;
      stepEntry.detail = picked.label;
      const r = await bridge.actAndWait(picked.action, { id: picked.id });
      obs = r.obs;

      if (picked.action === "shop_buy" && r.actRes.ok) {
        memory.needsTownResupply = false;
        if (picked.autoEquipHeroIdx >= 0) {
          await bridge.act("equip_item", { index: picked.autoEquipHeroIdx, id: picked.id });
        }
      } else if (picked.action === "shop_close") {
        memory.shopCheckedGoldByScene.set(sceneId, obs.player?.gold ?? 0);
        memory.needsTownResupply = false;
      }
    } else if (obs.mode === "BattleOutcome") {
      const outcomeStr = obs.battle?.outcome || "Unknown";
      const party = obs.party || [];
      const avgLv = party.length > 0 ? party.reduce((a, m) => a + (m.level ?? 1), 0) / party.length : 1;
      const wasBoss = activeBattle ? activeBattle.isBoss : isScriptedBossBattle(obs.battle);
      const bossLevelCap = sceneId === 1009 ? 5 : sceneId === 1016 ? 10 : sceneId === 1023 ? 14 : 16;
      const isScriptedPrologueDefeat = sceneId === 1001;
      if (outcomeStr === "Defeat" && wasBoss && !isScriptedPrologueDefeat) {
        memory.defeatedBossScenes.add(sceneId);
        const nextTarget = Math.min(bossLevelCap, Math.max(memory.grindTargetLevel || 0, Math.ceil(avgLv) + 2));
        memory.grindTargetLevel = nextTarget;
        memory.needsTownResupply = true;
        memory.talkedNpcsByScene.clear();
      } else if (outcomeStr === "Victory") {
        if (wasBoss) {
          memory.defeatedBossScenes.delete(sceneId);
          memory.grindTargetLevel = 0;
          memory.needsTownResupply = false;
        } else if (memory.grindTargetLevel > 0 && avgLv >= memory.grindTargetLevel) {
          memory.grindTargetLevel = 0;
        }
      }
      if (activeBattle) {
        activeBattle.outcome = outcomeStr;
        activeBattle.endStep = step;
        findings.battleRecords.push(activeBattle);
        activeBattle = null;
      }
      stepEntry.action = "battle_dismiss";
      stepEntry.detail = `确认战斗结算 (${outcomeStr})`;
      const r = await bridge.actAndWait("battle_dismiss");
      obs = r.obs;
    } else if (obs.mode === "Battle") {
      if (!battleSpeedSet) {
        await bridge.act("battle_double_speed", { index: 1 });
        battleSpeedSet = true;
      }
      if (!activeBattle) {
        activeBattle = {
          startStep: step,
          sceneId,
          sceneName,
          enemies: (obs.battle?.enemies || []).map((e) => e.name),
          isBoss: isScriptedBossBattle(obs.battle),
          lowestPartyHpPct: 100,
          turns: 0,
          outcome: "Ongoing",
        };
      }
      activeBattle.turns += 1;
      for (const h of obs.battle?.heroes || []) {
        if (h.hpPct < activeBattle.lowestPartyHpPct) activeBattle.lowestPartyHpPct = h.hpPct;
      }

      const req = buildBattleRequest(obs, { visualRef: shot.asset ? "<game_frame>" : null });
      const res = await jevClient.systemOne({
        state: req.state,
        questions: req.questions,
        assets: shot.asset ? { "<game_frame>": shot.asset } : null,
      });
      await inspectVisualAnswers(res.answers, shot.imagePath, step, obs);

      const ans = res.answers.battle_action;
      const picked = req.candidateActions[ans?.choice] || Object.values(req.candidateActions)[0];
      stepEntry.jevModel = res.model;
      stepEntry.confidence = ans?.confidence ?? null;
      stepEntry.latencyMs = res.latencyMs;
      stepEntry.action = picked.action;
      stepEntry.detail = `${obs.battle?.waitingHeroName || ""}: ${picked.label}`;

      const r = await bridge.actAndWait(picked.action, { id: picked.id, target: picked.target }, motionTickOpt);
      obs = r.obs;
      if (r.timedOut) {
        findings.softlocks.push({ step, sceneId, sceneName, reason: "Battle action timed out waiting for next turn" });
      }
    } else if (obs.mode === "PauseMenu") {
      if (shot.asset) {
        const qaRes = await jevClient.systemOne({
          state: { screen: "PauseMenu", frame: "<game_frame>" },
          questions: buildVisualQaQuestions("<game_frame>"),
          assets: { "<game_frame>": shot.asset },
        });
        await inspectVisualAnswers(qaRes.answers, shot.imagePath, step, obs);
      }
      stepEntry.action = "close_pause";
      stepEntry.detail = "关闭暂停菜单返回探索";
      const r = await bridge.actAndWait("close_pause");
      obs = r.obs;
    } else if (obs.mode === "Explore") {
      // Auto-save to slot 3 on first entry into saveable hub scenes or whenever a new milestone is reached
      const saveKey = `${sceneId}:${obs.quest?.objective || ""}`;
      if (obs.scene?.canSave && !autoSavedScenes.has(saveKey) && scope === "all" && step > 2) {
        autoSavedScenes.add(saveKey);
        await bridge.act("save_slot", { slot: 3 });
      }

      const req = buildExploreRequest(obs, memory, {
        mode,
        chapter,
        includeOptional,
        visualRef: shot.asset ? "<game_frame>" : null,
      });

      if (Object.keys(req.candidateActions).length === 0) {
        findings.softlocks.push({
          step,
          sceneId,
          sceneName,
          reason: `No reachable NPCs, portals, or triggers from tile (${obs.player?.x},${obs.player?.y})`,
        });
        stopReason = "no_reachable_targets_softlock";
        trace.push(stepEntry);
        break;
      }

      const res = await jevClient.systemOne({
        state: req.state,
        questions: req.questions,
        assets: shot.asset ? { "<game_frame>": shot.asset } : null,
      });
      await inspectVisualAnswers(res.answers, shot.imagePath, step, obs);

      const nextAns = res.answers.next_action;
      const lostProb = res.answers.player_confused?.noul ?? 0;
      const clarityScore = res.answers.guidance_clarity?.score ?? null;
      const { key: chosenKey, candidate: picked, overridden } = resolveExploreChoice(
        nextAns,
        req.candidateActions,
        memory,
        sceneId
      );

      stepEntry.jevModel = res.model;
      stepEntry.confidence = nextAns?.confidence ?? null;
      stepEntry.latencyMs = res.latencyMs;
      stepEntry.action = `${picked.action}${overridden ? " (anti-loop)" : ""}`;
      stepEntry.detail = picked.label;

      // Calibrated Confidence = Automatic Player Confusion Probe!
      if (
        (nextAns?.confidence !== undefined && nextAns.confidence < THRESHOLDS.LOW_CONFIDENCE_CONFUSION) ||
        lostProb >= THRESHOLDS.NOUL_PLAYER_LOST
      ) {
        findings.confusionHotspots.push({
          step,
          sceneId,
          sceneName,
          type: "explore_guidance_confusion",
          confidence: nextAns?.confidence ?? null,
          noulProb: lostProb,
          clarityScore,
          note: `探索决策低置信度/易迷路：当前目标「${obs.quest?.objective || ""}」，选择 ${picked.label}`,
        });
      }

      memory.recordAction(`${sceneId}:${chosenKey}`, `SC${sceneId}:${picked.label}`);
      if (picked.action === "walk_to_npc") memory.getTalkedNpcs(sceneId).add(picked.id);
      if (picked.action === "walk_to_trigger") memory.getTriggeredZones(sceneId).add(picked.index);

      const r = await bridge.actAndWait(
        picked.action,
        {
          id: picked.id,
          index: picked.index,
          x: picked.x,
          y: picked.y,
        },
        motionTickOpt
      );
      obs = r.obs;

      const interrupted = obs.lastAction?.interruptedBy || "";
      // If a walk toward a portal/NPC was interrupted halfway by a random battle, do NOT count it as a stuck loop!
      if (interrupted === "battle" && memory.sameActionStreak > 0) {
        memory.sameActionStreak -= 1;
      }
      if (r.timedOut || interrupted === "stuck_timeout" || interrupted === "walk_timeout") {
        findings.softlocks.push({
          step,
          sceneId,
          sceneName,
          reason: obs.lastAction?.message || `Walk timed out executing ${picked.label}`,
        });
      }
    }

    trace.push(stepEntry);
    if (onStep) onStep(stepEntry, obs);

    // Optional scope early completion (e.g. smoke test)
    if (scope === "smoke" && step >= 12 && memory.visitedScenes.size >= 2) {
      stopReason = "smoke_passed";
      break;
    }
  }
  } catch (loopErr) {
    stopReason = `bridge_error:${loopErr?.message?.slice(0, 80) || "unknown"}`;
    findings.softlocks.push({
      step: trace.length + 1,
      sceneId: obs?.scene?.id ?? 0,
      sceneName: obs?.scene?.name ?? "Unknown",
      reason: `运行期间 Unity 桥接中断（已保留录像与轨迹）：${loopErr?.message || loopErr}`,
    });
  }

  let videoInfo = null;
  if (recorder && recorder.frames.length > 0) {
    const mp4Path = path.join(absReportDir, `${id}.mp4`);
    const enc = await recorder.encodeMp4(mp4Path);
    if (enc.ok) {
      videoInfo = {
        path: enc.outputPath,
        frameCount: enc.frameCount,
        durationSec: enc.durationSec,
        sizeBytes: enc.sizeBytes,
        stepStartTimeSec: recorder.stepStartTimeSec,
      };
    }
  }

  const finishedAt = new Date();
  const summary = {
    runId: id,
    mode,
    chapter,
    startMode,
    scope,
    provider: jevClient.isLive ? "typesafe-jev-live" : "typesafe-jev-mock",
    model: jevClient.model,
    startedAt: startedAt.toISOString(),
    finishedAt: finishedAt.toISOString(),
    durationSec: Number(((finishedAt - startedAt) / 1000).toFixed(1)),
    stepsExecuted: trace.length,
    stopReason,
    visitedScenes: [...memory.visitedScenes],
    finalScene: { id: obs.scene?.id, name: obs.scene?.name },
    finalQuest: obs.quest,
    gemsOwned: obs.gemsOwned || [],
    jevStats: { ...jevClient.stats },
    video: videoInfo,
    findings,
  };

  const mdReport = formatMarkdownReport(summary, trace);
  const mdPath = path.join(absReportDir, `${id}.md`);
  const jsonPath = path.join(absReportDir, `${id}.json`);
  fs.writeFileSync(mdPath, mdReport, "utf8");
  fs.writeFileSync(jsonPath, JSON.stringify({ summary, trace }, null, 2), "utf8");

  return { summary, trace, mdPath, jsonPath };
}

export function formatMarkdownReport(summary, trace) {
  const f = summary.findings;
  const avgLatency =
    summary.jevStats.requests > 0
      ? Math.round(summary.jevStats.totalLatencyMs / summary.jevStats.requests)
      : 0;
  const healthBadge =
    f.softlocks.length === 0 && f.consoleErrors.length === 0 && f.visualAlerts.length === 0
      ? "✅ PASS（0 软锁 / 0 报错 / 0 视觉异常）"
      : "⚠️ ATTENTION（检测到卡点或异常，请核查下方详情）";

  const lines = [
    `# 《彩虹城堡1》Jev System One 真机玩法体检战报`,
    ``,
    `- **Run ID**：\`${summary.runId}\``,
    `- **测试结论**：${healthBadge}`,
    `- **测试模式**：\`${summary.mode}\`（章节：第 ${summary.chapter} 章，起点：\`${summary.startMode}\`，范围：\`${summary.scope}\`）`,
    `- **决策引擎**：\`${summary.provider}\` · 模型 \`${summary.model}\``,
    `- **运行时长 / 决策步数**：${summary.durationSec}s · ${summary.stepsExecuted} 步（结束原因：\`${summary.stopReason}\`）`,
    `- **Jev API 统计**：${summary.jevStats.requests} 次并行请求 · 输入 ${summary.jevStats.inputTokens} tokens · 平均延迟 ${avgLatency}ms · 估算费用 $${summary.jevStats.estimatedCostUsd.toFixed(6)}`,
    `- **已访问场景（${summary.visitedScenes.length} 个）**：${summary.visitedScenes.map((s) => `SC${s}`).join(", ")}`,
    `- **最终位置与进度**：SC${summary.finalScene?.id} ${summary.finalScene?.name || ""} · 目标「${summary.finalQuest?.objective || "-"}」 · 宝石：${summary.gemsOwned.length ? summary.gemsOwned.join("、") : "暂无"}`,
    ``,
    `## 1. 关键缺陷与体验体检汇总`,
    ``,
    `| 维度 | 数量 | 状态 |`,
    `| :--- | :---: | :--- |`,
    `| 软锁 / 碰撞卡死 | ${f.softlocks.length} | ${f.softlocks.length === 0 ? "✅ 正常" : "❌ 需修复"} |`,
    `| Unity Console Error | ${f.consoleErrors.length} | ${f.consoleErrors.length === 0 ? "✅ 0 报错" : "❌ 需修复"} |`,
    `| 玩家困惑度热点（低置信度 / 迷路） | ${f.confusionHotspots.length} | ${f.confusionHotspots.length === 0 ? "✅ 引导清晰" : "⚠️ 建议优化引导"} |`,
    `| 视觉与 UI 自动质检告警 | ${f.visualAlerts.length} | ${f.visualAlerts.length === 0 ? "✅ 画面无异常" : "⚠️ 发现画面/排版问题"} |`,
    `| 实机战斗场次 | ${f.battleRecords.length} | 详见下方战斗曲线 |`,
    ``,
  ];

  if (f.softlocks.length > 0) {
    lines.push(`### ❌ 软锁与碰撞卡死记录`, ``);
    for (const s of f.softlocks) {
      lines.push(`- **Step ${s.step} · SC${s.sceneId} ${s.sceneName}**：${s.reason}`);
    }
    lines.push(``);
  }

  if (f.consoleErrors.length > 0) {
    lines.push(`### ❌ Unity Console 报错`, ``);
    for (const e of f.consoleErrors) lines.push(`- \`${e}\``);
    lines.push(``);
  }

  if (f.confusionHotspots.length > 0) {
    lines.push(`### ⚠️ 玩家困惑度热点（Jev 校准置信度探针）`, ``);
    for (const c of f.confusionHotspots) {
      lines.push(
        `- **Step ${c.step} · SC${c.sceneId} ${c.sceneName}**（\`${c.type}\`，confidence=${c.confidence ?? "-"}，noul=${c.noulProb?.toFixed?.(2) ?? "-"}）：${c.note}`
      );
    }
    lines.push(``);
  }

  if (f.visualAlerts.length > 0) {
    lines.push(`### ⚠️ 视觉与 UI 质检告警（含 Jev Box 定位）`, ``);
    for (const v of f.visualAlerts) {
      lines.push(
        `- **Step ${v.step} · SC${v.sceneId} ${v.sceneName} (${v.mode})**：glitch=${v.glitchProb.toFixed(2)}, uiDefect=${v.uiProb.toFixed(2)}, quality=${v.qualityScore ?? "-"} · 截图：\`${v.screenshot}\``
      );
    }
    lines.push(``);
  }

  if (f.battleRecords.length > 0) {
    lines.push(`## 2. 战斗数值与生存记录`, ``);
    lines.push(`| 场次 | 场景 | 敌人 | Boss | 回合数 | 队伍最低 HP% | 结果 |`);
    lines.push(`| :---: | :--- | :--- | :---: | :---: | :---: | :--- |`);
    f.battleRecords.forEach((b, idx) => {
      lines.push(
        `| #${idx + 1} | SC${b.sceneId} ${b.sceneName} | ${b.enemies.join("、")} | ${b.isBoss ? "★" : "-"} | ${b.turns} | ${b.lowestPartyHpPct}% | ${b.outcome} |`
      );
    });
    lines.push(``);
  }

  lines.push(`## 3. 主线阶段推进`, ``);
  for (const m of f.milestonesReached) {
    lines.push(`- **Step ${m.step}**（SC${m.sceneId} ${m.sceneName}）：${m.objective}`);
  }
  lines.push(``);

  if (f.screenshots.length > 0) {
    lines.push(`## 4. 实机关键节点截图`, ``);
    for (const sc of f.screenshots.slice(0, 12)) {
      lines.push(`- Step ${sc.step}（${sc.mode} · SC${sc.sceneId}）：\`${sc.path}\``);
    }
    lines.push(``);
  }

  lines.push(`## 5. 决策轨迹（前 40 步）`, ``);
  lines.push(`| Step | 界面 | 场景 | 坐标 | 动作 | 详情 | 置信度 |`);
  lines.push(`| :---: | :--- | :--- | :---: | :--- | :--- | :---: |`);
  for (const t of trace.slice(0, 40)) {
    lines.push(
      `| ${t.step} | ${t.mode} | SC${t.sceneId} ${t.sceneName} | (${t.playerTile[0]},${t.playerTile[1]}) | \`${t.action}\` | ${t.detail} | ${t.confidence !== null ? t.confidence.toFixed(2) : "-"} |`
    );
  }
  lines.push(``);
  return lines.join("\n");
}
