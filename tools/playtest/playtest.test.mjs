import assert from "node:assert/strict";
import fs from "node:fs";
import http from "node:http";
import os from "node:os";
import path from "node:path";
import test from "node:test";

import {
  MockJevClient,
  TypeSafeJevClient,
  box,
  choice,
  estimateCostUsd,
  getMissingApiKeyGuide,
  noul,
  resolveTypeSafeApiKey,
  score,
} from "./jev_client.mjs";
import {
  buildBattleRequest,
  buildDialogueChoiceRequest,
  buildExploreRequest,
  buildShopRequest,
  buildVisualQaQuestions,
} from "./jev_questions.mjs";
import {
  PlayerMemory,
  formatMarkdownReport,
  isScriptedBossBattle,
  resolveExploreChoice,
  runPlaytestSession,
} from "./playtest_engine.mjs";
import {
  buildHumanVerdict,
  buildStudioRunTitle,
  condenseStoryChapters,
  groupFindingsForHumans,
} from "./publish_to_studio.mjs";
import {
  HttpPlaytestBridge,
  UnityPlaytestBridge,
  readPngDimensions,
  unwrapUnityCommandJson,
} from "./unity_bridge.mjs";

test("TypeSafeJevClient serializes JSON request matching OpenAPI /v1/systemone and tracks cost", async () => {
  let captured = null;
  const fakeFetch = async (url, init) => {
    captured = { url, init };
    return new Response(
      JSON.stringify({
        model: "jev-1.14.0",
        answers: {
          next_action: {
            type: "choice",
            choice: "npc_11",
            confidence: 0.91,
            probabilities: { npc_11: 0.91, portal_0: 0.09 },
          },
          player_confused: { type: "noul", noul: 0.06 },
        },
        usage: { input_tokens: 1000, output_tokens: 8 },
      }),
      { status: 200, headers: { "Content-Type": "application/json" } }
    );
  };

  const client = new TypeSafeJevClient({ apiKey: "ts_test_key", fetch: fakeFetch });
  const res = await client.systemOne({
    state: { scene: "SC1003" },
    questions: {
      next_action: choice("Pick next", { npc_11: "Talk to King", portal_0: "Go Hall" }),
      player_confused: noul("Is player lost?"),
    },
  });

  assert.equal(captured.url, "https://api.typesafe.ai/v1/systemone");
  assert.equal(captured.init.headers.Authorization, "Bearer ts_test_key");
  assert.equal(captured.init.headers["Content-Type"], "application/json");
  assert.equal(captured.init.headers["TypeSafe-Danger-Zone-Images"], undefined);

  const sent = JSON.parse(captured.init.body);
  assert.equal(sent.model, "jev-latest");
  assert.equal(sent.questions.next_action.type, "choice");
  assert.equal(sent.questions.player_confused.type, "noul");

  assert.equal(res.answers.next_action.choice, "npc_11");
  assert.equal(client.stats.requests, 1);
  assert.equal(client.stats.inputTokens, 1000);
  assert.ok(Math.abs(client.stats.estimatedCostUsd - estimateCostUsd(1000)) < 1e-12);
});

test("TypeSafeJevClient sends multipart/form-data + TypeSafe-Danger-Zone-Images header for images and box", async () => {
  let captured = null;
  const fakeFetch = async (url, init) => {
    captured = { url, init };
    return new Response(
      JSON.stringify({
        model: "jev-1.14.0",
        answers: {
          visual_glitch: { type: "noul", noul: 0.85 },
          defect_box: { type: "box", box: { top: 0.1, bottom: 0.4, left: 0.2, right: 0.6 }, confidence: 0.78 },
        },
        usage: { input_tokens: 450, output_tokens: 6 },
      }),
      { status: 200, headers: { "Content-Type": "application/json" } }
    );
  };

  const client = new TypeSafeJevClient({ apiKey: "ts_test_key", fetch: fakeFetch });
  const dummyPng = Buffer.from([0x89, 0x50, 0x4e, 0x47]);
  const res = await client.systemOne({
    state: { frame: "<game_frame>" },
    questions: {
      visual_glitch: noul("Glitch in <game_frame>?"),
      defect_box: box("Locate glitch in <game_frame>"),
    },
    assets: {
      "<game_frame>": { type: "image", format: "png", mime: "image/png", buffer: dummyPng },
    },
  });

  assert.equal(captured.init.headers["TypeSafe-Danger-Zone-Images"], "true");
  assert.ok(captured.init.body instanceof FormData);
  const keys = [...captured.init.body.keys()];
  assert.equal(keys[0], "request"); // OpenAPI spec mandates `request` as first multipart field
  assert.equal(keys[1], "img_0");
  assert.equal(res.answers.defect_box.box.left, 0.2);
});

test("TypeSafeJevClient retries on 429 Too Many Requests", async () => {
  let calls = 0;
  const fakeFetch = async () => {
    calls += 1;
    if (calls === 1) {
      return new Response("rate limited", { status: 429, headers: { "retry-after": "0" } });
    }
    return new Response(
      JSON.stringify({
        model: "jev-1.14.0",
        answers: { ok: { type: "noul", noul: 0.99 } },
        usage: { input_tokens: 20, output_tokens: 1 },
      }),
      { status: 200 }
    );
  };

  const client = new TypeSafeJevClient({ apiKey: "ts_test_key", fetch: fakeFetch, maxRetries: 2 });
  const res = await client.systemOne({
    state: "ping",
    questions: { ok: noul("Is ok?") },
  });
  assert.equal(calls, 2);
  assert.equal(res.answers.ok.noul, 0.99);
});

test("Explore, Shop, Battle, and Visual question builders stay bounded and avoid arithmetic in Jev", () => {
  const memory = new PlayerMemory();
  const obs = {
    mode: "Explore",
    scene: { id: 1003, name: "彩虹城堡" },
    player: { x: 20, y: 24, gold: 250 },
    quest: { objective: "晋见国王", hint: "向北进入王座厅" },
    party: [{ index: 0, name: "阿凯", level: 5, hpPct: 45, mpPct: 80, atk: 20, def: 12, alive: true }],
    inventory: [
      { id: 30, name: "生命药草", count: 3, isConsumable: true, effectKind: "Heal", upgradeForHeroIdx: -1, upgradeStatDelta: 0 },
      { id: 76, name: "钢剑", count: 1, isEquipment: true, upgradeForHeroIdx: 0, upgradeStatDelta: 8 },
    ],
    exploreTargets: {
      npcs: [{ id: 11, name: "国王", reachable: true, distSteps: 6, isShop: false }],
      portals: [{ triggerIndex: 0, targetSceneId: 1004, targetSceneName: "王座厅", reachable: true, distSteps: 8 }],
      triggers: [],
    },
    recentDialogues: [],
  };

  const ex = buildExploreRequest(obs, memory, { mode: "blind", visualRef: "<game_frame>" });
  assert.ok(ex.candidateActions.equip_upgrade);
  assert.ok(ex.candidateActions.heal_party);
  assert.ok(ex.candidateActions.npc_11);
  assert.ok(ex.candidateActions.portal_0);
  assert.equal(ex.questions.next_action.type, "choice");
  assert.equal(ex.questions.player_confused.type, "noul");
  assert.equal(ex.questions.visual_glitch.type, "noul");
  assert.equal(ex.questions.defect_box.type, "box");

  const shopObs = {
    ...obs,
    mode: "Shop",
    shop: {
      mode: "buy",
      gold: 250,
      items: [
        { id: 76, name: "钢剑", price: 180, owned: 0, canAfford: true, isEquipment: true, upgradeForHeroIdx: 0, upgradeStatDelta: 8 },
        { id: 99, name: "天价神剑", price: 9999, owned: 0, canAfford: false, isEquipment: true, upgradeForHeroIdx: 0, upgradeStatDelta: 90 },
      ],
    },
  };
  const sh = buildShopRequest(shopObs);
  assert.ok(sh.candidateActions.buy_76);
  assert.equal(sh.candidateActions.buy_99, undefined); // Code filtered unaffordable item out!
  assert.ok(sh.candidateActions.leave_shop);

  const battleObs = {
    ...obs,
    mode: "Battle",
    battle: {
      turn: 1,
      canRun: true,
      waitingHeroIdx: 0,
      waitingHeroName: "阿凯",
      heroes: [{ index: 0, name: "阿凯", hpPct: 30, mpPct: 75, alive: true }],
      enemies: [{ index: 0, name: "森林守护者", isBoss: true, hpPct: 80, alive: true }],
      usableSkills: [{ id: 201, name: "烈焰斩", mpCost: 6, effectKind: "Damage", targetScope: "SingleEnemy" }],
      usableItems: [{ id: 30, name: "生命药草", count: 3, effectKind: "Heal", targetScope: "SingleAlly" }],
    },
  };
  const bt = buildBattleRequest(battleObs);
  assert.ok(bt.candidateActions.attack_0);
  assert.ok(bt.candidateActions.skill_201);
  assert.ok(bt.candidateActions.item_30);
  assert.equal(bt.candidateActions.run, undefined); // Boss battle disables flee candidate!
});

test("resolveExploreChoice breaks repetitive loops using Jev probability distribution", () => {
  const memory = new PlayerMemory();
  memory.recordAction("1003:npc_11", "SC1003:npc_11");
  memory.recordAction("1003:npc_11", "SC1003:npc_11");

  const ans = {
    type: "choice",
    choice: "npc_11",
    confidence: 0.65,
    probabilities: { npc_11: 0.65, portal_0: 0.25, npc_12: 0.1 },
  };
  const candidates = {
    npc_11: { action: "walk_to_npc", id: 11 },
    portal_0: { action: "walk_to_portal", index: 0 },
    npc_12: { action: "walk_to_npc", id: 12 },
  };
  const picked = resolveExploreChoice(ans, candidates, memory, 1003);
  assert.equal(picked.overridden, true);
  assert.equal(picked.key, "portal_0");
});

test("runPlaytestSession completes simulated multi-mode session and writes Markdown + JSON reports", async () => {
  let stepIdx = 0;
  const states = [
    {
      playing: true,
      mode: "Title",
      agentStatus: "idle",
      scene: { id: 1003, name: "彩虹城堡", canSave: true },
      player: { x: 20, y: 24, gold: 200 },
      quest: { objective: "晋见国王", hint: "去王座厅" },
      party: [{ index: 0, name: "阿凯", level: 5, hpPct: 100, mpPct: 100, alive: true }],
      inventory: [],
      gemsOwned: [],
      recentDialogues: [],
      console: { errorCount: 0, warningCount: 0, recentErrors: [] },
    },
    {
      playing: true,
      mode: "Explore",
      agentStatus: "idle",
      scene: { id: 1003, name: "彩虹城堡", canSave: true },
      player: { x: 20, y: 24, gold: 200 },
      quest: { objective: "晋见国王", hint: "向北与国王对话" },
      party: [{ index: 0, name: "阿凯", level: 5, hpPct: 100, mpPct: 100, alive: true }],
      inventory: [],
      gemsOwned: [],
      recentDialogues: [],
      exploreTargets: {
        npcs: [{ id: 11, name: "国王", reachable: true, distSteps: 5, isShop: false }],
        portals: [{ triggerIndex: 0, targetSceneId: 1004, targetSceneName: "王座厅", reachable: true, distSteps: 8 }],
        triggers: [],
      },
      console: { errorCount: 0, warningCount: 0, recentErrors: [] },
      lastAction: { ok: true, code: "arrived", interruptedBy: "" },
    },
    {
      playing: true,
      mode: "Choice",
      agentStatus: "idle",
      scene: { id: 1003, name: "彩虹城堡", canSave: true },
      player: { x: 20, y: 19, gold: 200 },
      quest: { objective: "晋见国王", hint: "向北与国王对话" },
      party: [{ index: 0, name: "阿凯", level: 5, hpPct: 100, mpPct: 100, alive: true }],
      inventory: [],
      gemsOwned: [],
      dialogue: { speaker: "国王", text: "你愿意寻找七彩宝石吗？", choices: [{ index: 0, label: "愿意" }, { index: 1, label: "再想想" }] },
      recentDialogues: [{ speaker: "国王", text: "你愿意寻找七彩宝石吗？" }],
      console: { errorCount: 0, warningCount: 0, recentErrors: [] },
    },
    {
      playing: true,
      mode: "Explore",
      agentStatus: "idle",
      scene: { id: 1003, name: "彩虹城堡", canSave: true },
      player: { x: 20, y: 19, gold: 200 },
      quest: { objective: "归位宝石", hint: "完成" },
      party: [{ index: 0, name: "阿凯", level: 12, hpPct: 100, mpPct: 100, alive: true }],
      inventory: [],
      gemsOwned: ["黄宝石", "绿宝石"],
      recentDialogues: [],
      exploreTargets: { npcs: [], portals: [], triggers: [] },
      console: { errorCount: 0, warningCount: 0, recentErrors: [] },
    },
  ];

  const fakeBridge = {
    async ensurePlayMode() { return states[0]; },
    async reset() { stepIdx = 0; return { ok: true }; },
    async observe() { return states[Math.min(stepIdx, states.length - 1)]; },
    async act() { return { ok: true }; },
    async actAndWait() {
      stepIdx = Math.min(stepIdx + 1, states.length - 1);
      return { actRes: { ok: true }, obs: states[stepIdx], timedOut: false };
    },
  };

  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), "rc-playtest-"));
  const { summary, mdPath, jsonPath } = await runPlaytestSession({
    bridge: fakeBridge,
    jevClient: new MockJevClient(),
    mode: "blind",
    chapter: 1,
    startMode: "title",
    maxSteps: 10,
    visual: false,
    reportDir: tmpDir,
    runId: "unit_test_run",
  });

  assert.equal(summary.stopReason, "chapter_1_completed");
  assert.equal(summary.findings.softlocks.length, 0);
  assert.ok(fs.existsSync(mdPath));
  assert.ok(fs.existsSync(jsonPath));
  const md = fs.readFileSync(mdPath, "utf8");
  assert.match(md, /Jev System One/);
  assert.match(md, /PASS/);
});

test("resolveTypeSafeApiKey loads .env.local and provides structured onboarding guide when missing", () => {
  const prevEnv = process.env.TYPESAFE_API_KEY;
  delete process.env.TYPESAFE_API_KEY;
  try {
    const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), "rc-env-"));
    const none = resolveTypeSafeApiKey({ repoRoot: tmpDir, checkWindowsRegistry: false });
    assert.equal(none.apiKey, "");
    assert.equal(none.source, "none");

    fs.writeFileSync(path.join(tmpDir, ".env.local"), '# comment\nTYPESAFE_API_KEY="ts_local_123"\n', "utf8");
    const fromFile = resolveTypeSafeApiKey({ repoRoot: tmpDir, checkWindowsRegistry: false });
    assert.equal(fromFile.apiKey, "ts_local_123");
    assert.equal(fromFile.source, ".env.local");

    const guide = getMissingApiKeyGuide();
    assert.equal(guide.envVar, "TYPESAFE_API_KEY");
    assert.match(guide.consoleUrl, /console\.typesafe\.ai/);
  } finally {
    if (prevEnv !== undefined) process.env.TYPESAFE_API_KEY = prevEnv;
  }
});

test("publish_to_studio collapses consecutive dialogues/battles and deduplicates repeated UI alerts", () => {
  const trace = [
    { step: 1, mode: "Dialogue", sceneId: 1003, sceneName: "彩虹城堡", detail: "推进对话 (母亲): 你起来了", videoTimeSec: 0 },
    { step: 2, mode: "Dialogue", sceneId: 1003, sceneName: "彩虹城堡", detail: "推进对话 (阿凯): 我要去找哥哥", videoTimeSec: 1 },
    { step: 3, mode: "Explore", sceneId: 1003, sceneName: "彩虹城堡", action: "walk_to_portal", detail: "通过传送点前往「东亚北部」", videoTimeSec: 2 },
    { step: 4, mode: "Battle", sceneId: 1006, sceneName: "第一章·东亚北部", detail: "阿凯: 普通攻击「飞蛾」", videoTimeSec: 4 },
    { step: 5, mode: "BattleOutcome", sceneId: 1006, sceneName: "第一章·东亚北部", detail: "确认战斗结算 (Victory)", videoTimeSec: 5 },
  ];
  const battles = [{ startStep: 4, enemies: ["飞蛾"], isBoss: false, turns: 1, lowestPartyHpPct: 100, outcome: "Victory" }];
  const chapters = condenseStoryChapters(trace, battles, { 1: 0, 3: 2, 4: 4 });
  assert.equal(chapters.length, 2);
  assert.equal(chapters[0].beats.length, 2); // 2 dialogues collapsed into 1 + 1 portal beat
  assert.match(chapters[0].beats[0].title, /母亲/);
  assert.equal(chapters[1].beats.length, 1); // battle + outcome collapsed into 1 beat
  assert.match(chapters[1].beats[0].title, /飞蛾.*胜利/);

  const summary = {
    mode: "blind",
    visitedScenes: [1003, 1006],
    findings: {
      softlocks: [],
      consoleErrors: [],
      battleRecords: battles,
      confusionHotspots: [{ step: 3, sceneId: 1003, sceneName: "彩虹城堡", confidence: 0.2, note: "指引不明确" }],
      visualAlerts: [
        { step: 1, sceneId: 1006, sceneName: "东亚北部", mode: "Dialogue", glitchProb: 0.7, uiProb: 0.85, screenshot: null },
        { step: 2, sceneId: 1007, sceneName: "亚古太村", mode: "Dialogue", glitchProb: 0.8, uiProb: 0.79, screenshot: null },
      ],
    },
  };
  const cards = groupFindingsForHumans(summary, trace, { 1: 0, 2: 1, 3: 2 });
  assert.equal(cards.length, 2); // 2 repeated dialogue UI overlaps merged into 1 card + 1 UX confusion card!
  assert.equal(cards[0].count, 2);
  assert.match(buildHumanVerdict(summary, cards), /2 张地图/);
});

test("unwrapUnityCommandJson unwraps Unity Pipeline CLI v1.0.1 envelope and preserves flat JSON", () => {
  const wrapped = `Connected to Unity\n${JSON.stringify({
    success: true,
    command: "rc.playtest_observe",
    data: { result: { playing: true, mode: "Explore", scene: { id: 1003 } } },
  })}`;
  const unwrapped = unwrapUnityCommandJson(wrapped);
  assert.equal(unwrapped.playing, true);
  assert.equal(unwrapped.mode, "Explore");
  assert.equal(unwrapped.scene.id, 1003);

  const flat = JSON.stringify({ playing: true, mode: "Battle" });
  assert.deepEqual(unwrapUnityCommandJson(flat), { playing: true, mode: "Battle" });
});

test("isScriptedBossBattle distinguishes true Boss battles (canRun=false) from elite wild encounters", () => {
  assert.equal(
    isScriptedBossBattle({
      canRun: true,
      enemies: [{ name: "火焰鸟", isBoss: true }, { name: "绿袍巫师", isBoss: true }],
    }),
    false
  );
  assert.equal(
    isScriptedBossBattle({
      canRun: false,
      enemies: [{ name: "女巫", isBoss: true }],
    }),
    true
  );
  assert.equal(
    isScriptedBossBattle({
      enemies: [{ name: "森林守护者", isBoss: true }],
    }),
    true
  );
});

test("UnityPlaytestBridge.actAndWait invokes onMotionTick during Busy cutscenes on advance", async () => {
  const bridge = new UnityPlaytestBridge({ repoRoot: process.cwd() });
  bridge.act = async () => ({ ok: true });
  const seq = [
    { agentStatus: "idle", mode: "Busy", scene: { id: 100 } },
    { agentStatus: "idle", mode: "Busy", scene: { id: 100 } },
    { agentStatus: "idle", mode: "Dialogue", scene: { id: 100 } },
  ];
  let idx = 0;
  bridge.observe = async () => seq[Math.min(idx++, seq.length - 1)];

  const ticks = [];
  const res = await bridge.actAndWait("advance", {}, {
    pollMs: 10,
    motionFrameIntervalMs: 0,
    onMotionTick: async (o) => ticks.push(o.mode),
  });
  assert.equal(res.timedOut, false);
  assert.equal(res.obs.mode, "Dialogue");
  assert.ok(ticks.length >= 1);
  assert.equal(ticks[0], "Busy");
});

test("buildStudioRunTitle accurately labels Prologue + Chapter 1 regression runs", () => {
  const fullTitle = buildStudioRunTitle(
    { mode: "regression", chapter: 1, startMode: "title_prologue", visitedScenes: [100, 104, 1001, 1006, 1023] },
    [
      { sceneId: 100, sceneName: "开场动画1" },
      { sceneId: 1006, sceneName: "东亚大陆" },
    ],
    12
  );
  assert.match(fullTitle, /序章 \+ 第 1 章主线全流程回归/);
  assert.match(fullTitle, /含 12 场战斗/);

  const prologueOnly = buildStudioRunTitle(
    { mode: "regression", chapter: 1, startMode: "prologue", visitedScenes: [100, 104, 1001, 1005] },
    [{ sceneId: 100, sceneName: "开场动画1" }],
    3
  );
  assert.match(prologueOnly, /^序章主线全流程回归/);
});

test("HttpPlaytestBridge drives observe/reset/actAndWait(Busy)/capture over loopback HTTP", async () => {
  // Minimal valid 1280x720 PNG header buffer for IHDR fast-path check
  const fakePngHeader = Buffer.alloc(24);
  Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]).copy(fakePngHeader, 0);
  fakePngHeader.writeUInt32BE(13, 8);
  fakePngHeader.write("IHDR", 12);
  fakePngHeader.writeUInt32BE(1280, 16);
  fakePngHeader.writeUInt32BE(720, 20);

  let observeCount = 0;
  const server = http.createServer((req, res) => {
    let body = "";
    req.on("data", (c) => (body += c));
    req.on("end", () => {
      const json = body ? JSON.parse(body) : {};
      res.setHeader("Content-Type", "application/json");
      if (req.url.startsWith("/observe")) {
        observeCount += 1;
        const mode = observeCount === 2 ? "Busy" : "Dialogue";
        res.end(JSON.stringify({ playing: true, mode, agentStatus: "idle", scene: { id: 100 } }));
      } else if (req.url === "/reset") {
        res.end(JSON.stringify({ ok: true, startMode: json.startMode, sceneId: 100, mode: "BlackNarration" }));
      } else if (req.url === "/act") {
        res.end(JSON.stringify({ ok: true, action: json.action }));
      } else if (req.url === "/capture") {
        fs.mkdirSync(path.dirname(json.outputPath), { recursive: true });
        fs.writeFileSync(json.outputPath, fakePngHeader);
        res.end(JSON.stringify({ ok: true, path: json.outputPath, width: 1280, height: 720 }));
      } else {
        res.statusCode = 404;
        res.end(JSON.stringify({ ok: false }));
      }
    });
  });

  await new Promise((resolve) => server.listen(0, "127.0.0.1", resolve));
  const { port } = server.address();
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), "rc-http-bridge-"));

  try {
    const bridge = new HttpPlaytestBridge({ endpoint: `http://127.0.0.1:${port}` });
    const booted = await bridge.ensurePlayMode();
    assert.equal(booted.playing, true);

    const resetRes = await bridge.reset("prologue");
    assert.equal(resetRes.ok, true);
    assert.equal(resetRes.startMode, "prologue");

    const ticks = [];
    const actRes = await bridge.actAndWait("advance", {}, {
      pollMs: 10,
      motionFrameIntervalMs: 0,
      onMotionTick: async (o) => ticks.push(o.mode),
    });
    assert.equal(actRes.timedOut, false);
    assert.deepEqual(ticks, ["Busy"]);

    const shotPath = path.join(tmpDir, "frame.png");
    const captured = await bridge.captureGameView(shotPath);
    assert.equal(captured, shotPath);
    assert.deepEqual(readPngDimensions(shotPath), { width: 1280, height: 720 });
  } finally {
    server.close();
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});
