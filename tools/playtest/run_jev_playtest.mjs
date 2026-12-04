#!/usr/bin/env node
/**
 * Rainbow Castle HD-2D — TypeSafe AI Jev Live PlayMode Playtester CLI
 *
 * Examples:
 *   # Blind playtest Chapter 1 with live TypeSafe Jev (reads TYPESAFE_API_KEY)
 *   node tools/playtest/run_jev_playtest.mjs --mode blind --chapter 1 --start castle --max-steps 120 --visual
 *
 *   # Full Chapter 1 regression playthrough from Title screen
 *   node tools/playtest/run_jev_playtest.mjs --mode regression --chapter 1 --start title --max-steps 240 --visual
 *
 *   # Offline dry-run smoke test (no API key needed)
 *   node tools/playtest/run_jev_playtest.mjs --provider mock --scope smoke --start title --max-steps 20 --visual
 *
 *   # Check TypeSafe API connectivity & available Jev models
 *   node tools/playtest/run_jev_playtest.mjs --check-api
 */

import path from "node:path";
import {
  MockJevClient,
  TypeSafeJevClient,
  getMissingApiKeyGuide,
  resolveTypeSafeApiKey,
} from "./jev_client.mjs";
import { runPlaytestSession } from "./playtest_engine.mjs";
import { publishRunToStudio } from "./publish_to_studio.mjs";
import { UnityPlaytestBridge } from "./unity_bridge.mjs";

function parseArgs(argv) {
  const opts = {
    mode: "blind",
    chapter: 1,
    start: "castle",
    scope: "all",
    includeOptional: false,
    maxSteps: null,
    stagnationLimit: 220,
    provider: "jev",
    model: process.env.TYPESAFE_MODEL || "jev-latest",
    visual: true,
    recordVideo: true,
    publishStudio: true,
    stopPlaymode: false,
    checkApi: false,
    reportDir: "project-hub/playtest-reports",
    runId: null,
  };

  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === "--mode") opts.mode = argv[++i];
    else if (a === "--chapter") opts.chapter = Number(argv[++i]);
    else if (a === "--start") opts.start = argv[++i];
    else if (a === "--scope") opts.scope = argv[++i];
    else if (a === "--include-optional") opts.includeOptional = true;
    else if (a === "--max-steps") opts.maxSteps = Number(argv[++i]);
    else if (a === "--stagnation-limit") opts.stagnationLimit = Number(argv[++i]);
    else if (a === "--provider") opts.provider = argv[++i];
    else if (a === "--model") opts.model = argv[++i];
    else if (a === "--visual") opts.visual = true;
    else if (a === "--no-visual") opts.visual = false;
    else if (a === "--video" || a === "--record-video") opts.recordVideo = true;
    else if (a === "--no-video" || a === "--no-record-video") opts.recordVideo = false;
    else if (a === "--no-studio") opts.publishStudio = false;
    else if (a === "--stop-playmode") opts.stopPlaymode = true;
    else if (a === "--check-api") opts.checkApi = true;
    else if (a === "--report-dir") opts.reportDir = argv[++i];
    else if (a === "--run-id") opts.runId = argv[++i];
    else if (a === "--help" || a === "-h") {
      console.log(`
Rainbow Castle Jev System One Playtester
Usage: node tools/playtest/run_jev_playtest.mjs [options]

Options:
  --mode <blind|regression|smoke>   Playtest mode (default: blind)
  --chapter <1..4>                  Target chapter (default: 1)
  --start <title|prologue|castle>   Starting entry point (default: castle)
  --scope <all|smoke>               Session scope (default: all)
  --max-steps <N>                   Max decision steps (default: 60)
  --provider <auto|jev|mock>        Jev provider; auto uses live Jev if TYPESAFE_API_KEY is set
  --model <id>                      TypeSafe model ID (default: jev-latest / jev-1.14.0)
  --visual / --no-visual            Capture GameView PNGs and run Jev Noul/Score/Box visual QA
  --stop-playmode                   Stop Unity PlayMode after session completes
  --report-dir <dir>                Output report directory (default: project-hub/playtest-reports)
  --check-api                       Verify TYPESAFE_API_KEY against GET /v1/models and exit
`);
      process.exit(0);
    }
  }
  return opts;
}

function printMissingKeyGuide() {
  const guide = getMissingApiKeyGuide();
  console.error(`
⚠️  未检测到 TypeSafe AI Jev API Key（环境变量 ${guide.envVar}）！

请先按以下任一方式配置（密钥仅保存在本机，切勿提交到 Git）：
  1. 获取 API Key：${guide.consoleUrl}
  2. 配置方式（三选一）：
     • Windows PowerShell / CMD：${guide.methods.windows}
     • macOS / Linux：${guide.methods.macosLinux}
     • 仓库根目录文件：${guide.methods.dotEnvLocal}

若暂不配置 Key，仅想离线验证 Unity 实机流程，请显式指定 --provider mock：
  ${guide.offlineFallback}
`);
}

async function main() {
  const opts = parseArgs(process.argv.slice(2));
  const repoRoot = process.cwd();
  const keyInfo = resolveTypeSafeApiKey({ repoRoot });

  if (opts.checkApi) {
    if (!keyInfo.apiKey) {
      console.log(
        JSON.stringify(
          {
            ok: false,
            reason: "missing_api_key",
            keySource: "none",
            setupGuide: getMissingApiKeyGuide(),
          },
          null,
          2
        )
      );
      process.exit(2);
    }
    const client = new TypeSafeJevClient({ model: opts.model, repoRoot });
    const models = await client.listModels();
    console.log(
      JSON.stringify(
        {
          ok: true,
          keySource: keyInfo.source,
          baseUrl: client.baseUrl,
          selectedModel: client.model,
          models,
        },
        null,
        2
      )
    );
    return;
  }

  let jevClient;
  if (opts.provider === "mock") {
    jevClient = new MockJevClient({ model: "jev-mock-1.14.0" });
  } else if (opts.provider === "auto") {
    if (keyInfo.apiKey) {
      jevClient = new TypeSafeJevClient({ model: opts.model, repoRoot });
    } else {
      printMissingKeyGuide();
      console.warn("[playtest] --provider auto 回退至离线 Mock 模式（非真实 Jev 决策）。");
      jevClient = new MockJevClient({ model: "jev-mock-1.14.0" });
    }
  } else {
    if (!keyInfo.apiKey) {
      printMissingKeyGuide();
      process.exit(2);
    }
    jevClient = new TypeSafeJevClient({ model: opts.model, repoRoot });
  }

  const bridge = new UnityPlaytestBridge({
    repoRoot,
    unityProjectPath: path.resolve(repoRoot, "unity"),
  });

  const resolvedMaxSteps = opts.maxSteps !== null ? opts.maxSteps : (opts.mode === "regression" ? 0 : 60);
  const maxStepsLabel = resolvedMaxSteps > 0 ? String(resolvedMaxSteps) : "unlimited(goal-driven)";
  console.log(
    `[playtest] Starting session | provider=${jevClient.isLive ? `LIVE Jev (key:${jevClient.apiKeySource})` : "MOCK Jev"} (${jevClient.model}) | mode=${opts.mode} | start=${opts.start} | maxSteps=${maxStepsLabel} | visual=${opts.visual}`
  );

  try {
    const { summary, mdPath, jsonPath } = await runPlaytestSession({
      bridge,
      jevClient,
      mode: opts.mode,
      chapter: opts.chapter,
      startMode: opts.start,
      scope: opts.scope,
      includeOptional: opts.includeOptional,
      maxSteps: resolvedMaxSteps,
      stagnationLimit: opts.stagnationLimit,
      visual: opts.visual,
      recordVideo: opts.recordVideo,
      reportDir: opts.reportDir,
      runId: opts.runId,
      onStep(entry) {
        const conf = entry.confidence !== null ? ` conf=${entry.confidence.toFixed(2)}` : "";
        console.log(
          `  [Step ${String(entry.step).padStart(2, "0")}] [${entry.mode}] SC${entry.sceneId} (${entry.playerTile[0]},${entry.playerTile[1]}) -> ${entry.action}: ${entry.detail}${conf}`
        );
      },
    });

    console.log(`\n[playtest] Finished: stopReason=${summary.stopReason}, steps=${summary.stepsExecuted}, visited=${summary.visitedScenes.length} scenes`);
    console.log(
      `[playtest] Health: softlocks=${summary.findings.softlocks.length}, consoleErrors=${summary.findings.consoleErrors.length}, confusion=${summary.findings.confusionHotspots.length}, visualAlerts=${summary.findings.visualAlerts.length}`
    );
    if (summary.video?.path) {
      console.log(`[playtest] Video:  ${summary.video.path} (${summary.video.durationSec}s, ${summary.video.frameCount} frames)`);
    }
    console.log(`[playtest] Report: ${mdPath}`);
    console.log(`[playtest] Trace:  ${jsonPath}`);

    if (opts.publishStudio) {
      const pub = await publishRunToStudio(jsonPath);
      if (pub.ok) {
        console.log(`[playtest] Studio synced: ${pub.dataPath}`);
      }
    }
  } finally {
    if (opts.stopPlaymode) {
      await bridge.stopPlayMode();
    }
  }
}

main().catch((err) => {
  console.error("[playtest] Fatal error:", err);
  process.exit(1);
});
