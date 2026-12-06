#!/usr/bin/env node
/**
 * Deterministic Native 4K (3840x2160) 60fps Watermark-Free Opening Cutscene Recorder (SC100 -> SC104).
 *
 * Uses Unity's embedded HD2DPlaytestHttpServer (/record_start + Time.captureFramerate=60 + ffmpeg raw pipe)
 * so every single frame advances exact 1/60s with zero dropped frames, zero desktop capture, and zero watermark
 * when pointed at a --release Standalone player build.
 *
 * Usage:
 *   node tools/playtest/record_opening_4k60.mjs \
 *     --exe builds/playtest_release/RainbowCastleTrailer.exe \
 *     --out project-hub/screenshots/opening_full_sc100_sc104_4k60.mp4
 */
import fs from "node:fs";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { HttpPlaytestBridge } from "./unity_bridge.mjs";

function parseArgs(argv) {
  const opts = {
    exe: "builds/playtest_release/RainbowCastleTrailer.exe",
    out: "project-hub/screenshots/opening_full_sc100_sc104_4k60.mp4",
    fps: 60,
    superSize: 2,
    width: 1920,
    height: 1080,
    crf: 16,
    codec: "h264_nvenc",
    narrationHoldSec: 1.25,
    dialogueHoldSec: 2.15,
    maxVideoSec: 95,
  };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    const next = () => argv[++i];
    if (a === "--exe") opts.exe = next();
    else if (a === "--out") opts.out = next();
    else if (a === "--fps") opts.fps = Number(next());
    else if (a === "--super-size") opts.superSize = Number(next());
    else if (a === "--width") opts.width = Number(next());
    else if (a === "--height") opts.height = Number(next());
    else if (a === "--crf") opts.crf = Number(next());
    else if (a === "--codec") opts.codec = next();
    else if (a === "--narration-hold") opts.narrationHoldSec = Number(next());
    else if (a === "--dialogue-hold") opts.dialogueHoldSec = Number(next());
  }
  return opts;
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function main() {
  const opts = parseArgs(process.argv.slice(2));
  const outAbs = path.resolve(opts.out);
  const saveDir = path.resolve("builds/playtest/_rec4k60_save");
  fs.rmSync(saveDir, { recursive: true, force: true });

  const bridge = new HttpPlaytestBridge({
    repoRoot: process.cwd(),
    exePath: opts.exe,
    saveDir,
    timeScale: 1.0,
    width: opts.width,
    height: opts.height,
    requestTimeoutMs: 65_000,
  });

  let recordingStarted = false;
  try {
    console.log(`[4K60] Launching clean Standalone player: ${opts.exe} (${opts.width}x${opts.height} x${opts.superSize} = ${opts.width * opts.superSize}x${opts.height * opts.superSize} @ ${opts.fps}fps)`);
    await bridge.ensurePlayMode({ bootTimeoutMs: 50_000 });

    const resetRes = await bridge.reset("prologue");
    console.log("[4K60] Reset to prologue:", JSON.stringify(resetRes));

    const startRes = await bridge.startRecording(outAbs, {
      fps: opts.fps,
      superSize: opts.superSize,
      crf: opts.crf,
      codec: opts.codec,
    });
    recordingStarted = true;
    console.log("[4K60] Recording started:", JSON.stringify(startRes));

    let seenSC104 = false;
    let lastSceneId = -1;
    let lastTextKey = "";
    let textShownVideoSec = 0;
    let lastAdvanceVideoSec = -99;
    const wallStart = Date.now();

    while (Date.now() - wallStart < 420_000) {
      await sleep(120);
      const obs = await bridge.observe(false);
      const rec = obs.recording || (await bridge.recordStatus());
      const videoSec = Number(rec.videoTimeSec ?? 0);
      const sceneId = Number(obs.scene?.id ?? 0);
      const mode = String(obs.mode || "");
      const speaker = String(obs.dialogue?.speaker || "").trim();
      const text = String(obs.dialogue?.text || "").trim();

      if (rec.error) {
        throw new Error(`Recorder reported error at ${videoSec}s: ${rec.error}`);
      }

      if (sceneId !== lastSceneId) {
        lastSceneId = sceneId;
        console.log(`[4K60] t=${videoSec.toFixed(2)}s (frames=${rec.frames}, ${rec.width}x${rec.height}, ${rec.textureFormat}) -> SC${sceneId} [${mode}]`);
      }

      if (sceneId === 104) seenSC104 = true;

      if (seenSC104 && (mode === "Explore" || sceneId > 104)) {
        console.log(`[4K60] Opening completed cleanly at SC${sceneId} (${mode}), videoTime=${videoSec.toFixed(2)}s (frames=${rec.frames})`);
        break;
      }

      if (videoSec >= opts.maxVideoSec) {
        console.log(`[4K60] Reached maxVideoSec=${opts.maxVideoSec}s, stopping.`);
        break;
      }

      if (mode === "BlackNarration" || mode === "Dialogue") {
        const key = `${sceneId}|${mode}|${speaker}|${text}`;
        if (key !== lastTextKey) {
          lastTextKey = key;
          textShownVideoSec = videoSec;
        }
        const holdSec = mode === "BlackNarration" ? opts.narrationHoldSec : opts.dialogueHoldSec;
        if (videoSec - textShownVideoSec >= holdSec && videoSec - lastAdvanceVideoSec >= 0.45) {
          lastAdvanceVideoSec = videoSec;
          await bridge.act("advance");
        }
      } else {
        lastTextKey = "";
      }
    }

    const stopRes = await bridge.stopRecording();
    recordingStarted = false;
    console.log("[4K60] Recording finalized:", JSON.stringify({
      ok: stopRes.ok,
      frames: stopRes.frames,
      writtenFrames: stopRes.writtenFrames,
      fps: stopRes.fps,
      videoTimeSec: stopRes.videoTimeSec,
      width: stopRes.width,
      height: stopRes.height,
      textureFormat: stopRes.textureFormat,
      codec: stopRes.codec,
      elapsedSec: stopRes.elapsedSec,
      fileMB: Number((stopRes.fileBytes / (1024 * 1024)).toFixed(2)),
      outputPath: stopRes.outputPath,
    }));

    // Verify with ffprobe
    const probe = execFileSync("ffprobe", [
      "-v", "error",
      "-select_streams", "v:0",
      "-show_entries", "stream=codec_name,profile,level,width,height,pix_fmt,r_frame_rate,avg_frame_rate,nb_frames,bit_rate,color_space:format=duration,size",
      "-of", "json",
      outAbs,
    ], { encoding: "utf8" });
    console.log("[4K60] ffprobe verification:\n" + probe);
  } finally {
    if (recordingStarted) {
      try { await bridge.stopRecording(); } catch { }
    }
    await bridge.stopPlayMode();
    fs.rmSync(saveDir, { recursive: true, force: true });
  }
}

main().catch((err) => {
  console.error("[4K60] FAILED:", err);
  process.exit(1);
});
