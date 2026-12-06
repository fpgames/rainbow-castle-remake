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

const AUDIO_SRC_DIR = path.resolve("audio/RainbowCastleAudio/AudioSources");
const SCENE_FALLBACK_BGM = {
  100: "Play_BGM_15",
  101: "Play_BGM_16",
  102: "Play_BGM_17",
  103: "Play_BGM_18",
  104: "Play_BGM_11",
};

function resolveActionWavPath(actionName) {
  if (!actionName || typeof actionName !== "string") return null;
  let m = /^Play_BGM_(\d+)$/i.exec(actionName.trim());
  if (m) {
    const p = path.join(AUDIO_SRC_DIR, `bgm_${m[1]}.wav`);
    return fs.existsSync(p) ? p : null;
  }
  m = /^Play_SFX_(.+)$/i.exec(actionName.trim());
  if (m) {
    const p = path.join(AUDIO_SRC_DIR, `sfx_${m[1].toLowerCase()}.wav`);
    return fs.existsSync(p) ? p : null;
  }
  return null;
}

function muxDeterministicAudio(videoPath, videoDurationSec, rawAudioCues, sceneTransitions) {
  const cues = Array.isArray(rawAudioCues) ? [...rawAudioCues] : [];
  // Ensure every opening scene transition has its BGM represented even if Harken initialized slightly after reset
  const hasAnyBgm = cues.some((c) => c.kind === "bgm");
  if (!hasAnyBgm && Array.isArray(sceneTransitions)) {
    for (const st of sceneTransitions) {
      const act = SCENE_FALLBACK_BGM[st.sceneId];
      if (act) cues.push({ timeSec: st.timeSec, kind: "bgm", action: act });
    }
  }
  cues.sort((a, b) => Number(a.timeSec ?? 0) - Number(b.timeSec ?? 0));

  // Build deduplicated BGM timeline windows
  const bgmSegments = [];
  for (const c of cues) {
    if (c.kind !== "bgm") continue;
    const wav = resolveActionWavPath(c.action);
    if (!wav) continue;
    const t = Math.max(0, Math.min(videoDurationSec, Number(c.timeSec ?? 0)));
    if (bgmSegments.length > 0 && bgmSegments[bgmSegments.length - 1].action === c.action) continue;
    bgmSegments.push({ timeSec: t, action: c.action, wav });
  }
  // Cap SFX list and deduplicate ultra-dense identical blips (< 0.08s apart)
  const sfxCues = [];
  const lastSfxAt = new Map();
  for (const c of cues) {
    if (c.kind !== "sfx") continue;
    const wav = resolveActionWavPath(c.action);
    if (!wav) continue;
    const t = Math.max(0, Math.min(videoDurationSec - 0.05, Number(c.timeSec ?? 0)));
    const prev = lastSfxAt.get(c.action) ?? -99;
    if (t - prev < 0.08) continue;
    lastSfxAt.set(c.action, t);
    sfxCues.push({ timeSec: t, action: c.action, wav });
  }

  if (bgmSegments.length === 0 && sfxCues.length === 0) {
    console.log("[4K60] No audio cues / WAV stems available; keeping video-only MP4.");
    return false;
  }

  const ffArgs = ["-y", "-loglevel", "warning", "-i", videoPath];
  const filterParts = [];
  const mixLabels = [];

  // Input 0 is the silent 4K60 video; generate an exact-length 48kHz stereo silence bed as mix anchor
  filterParts.push(`anullsrc=r=48000:cl=stereo,atrim=0:${videoDurationSec.toFixed(3)}[bed]`);
  mixLabels.push("[bed]");

  let inputIdx = 1;
  for (let i = 0; i < bgmSegments.length; i++) {
    const seg = bgmSegments[i];
    const nextStart = i + 1 < bgmSegments.length ? bgmSegments[i + 1].timeSec : videoDurationSec;
    const xfade = i + 1 < bgmSegments.length ? 0.55 : 0.0;
    const segDur = Math.max(0.25, Math.min(videoDurationSec - seg.timeSec, (nextStart - seg.timeSec) + xfade));
    const fadeIn = i === 0 ? 0.25 : 0.45;
    const fadeOut = i + 1 < bgmSegments.length ? 0.55 : Math.min(1.2, segDur * 0.4);
    const delayMs = Math.round(seg.timeSec * 1000);
    const lbl = `[bgm${i}]`;

    ffArgs.push("-stream_loop", "-1", "-i", seg.wav);
    filterParts.push(
      `[${inputIdx}:a]aformat=sample_rates=48000:channel_layouts=stereo,` +
      `atrim=0:${segDur.toFixed(3)},asetpts=PTS-STARTPTS,` +
      `afade=t=in:st=0:d=${fadeIn.toFixed(3)},` +
      `afade=t=out:st=${Math.max(0, segDur - fadeOut).toFixed(3)}:d=${fadeOut.toFixed(3)},` +
      `volume=0.72,adelay=${delayMs}|${delayMs}${lbl}`
    );
    mixLabels.push(lbl);
    inputIdx++;
  }

  for (let i = 0; i < sfxCues.length; i++) {
    const sfx = sfxCues[i];
    const delayMs = Math.round(sfx.timeSec * 1000);
    const isSoftUi = /dialog_blip|ui_/i.test(sfx.action);
    const vol = isSoftUi ? 0.42 : (/explode|thunder/i.test(sfx.action) ? 0.90 : 0.76);
    const lbl = `[sfx${i}]`;

    ffArgs.push("-i", sfx.wav);
    filterParts.push(
      `[${inputIdx}:a]aformat=sample_rates=48000:channel_layouts=stereo,` +
      `volume=${vol.toFixed(2)},adelay=${delayMs}|${delayMs}${lbl}`
    );
    mixLabels.push(lbl);
    inputIdx++;
  }

  const endFadeSt = Math.max(0, videoDurationSec - 0.85);
  filterParts.push(
    `${mixLabels.join("")}amix=inputs=${mixLabels.length}:duration=first:normalize=0,` +
    `alimiter=limit=0.92:attack=5:release=60,` +
    `afade=t=out:st=${endFadeSt.toFixed(3)}:d=0.85[aout]`
  );

  const tmpOut = videoPath.replace(/\.mp4$/i, ".with_audio.tmp.mp4");
  ffArgs.push(
    "-filter_complex", filterParts.join(";"),
    "-map", "0:v:0",
    "-map", "[aout]",
    "-c:v", "copy",
    "-c:a", "aac",
    "-b:a", "320k",
    "-ar", "48000",
    "-ac", "2",
    "-shortest",
    "-movflags", "+faststart",
    tmpOut
  );

  console.log(`[4K60] Muxing deterministic studio audio (${bgmSegments.length} BGM segments + ${sfxCues.length} SFX cues)...`);
  for (const b of bgmSegments) console.log(`  BGM @ ${b.timeSec.toFixed(2)}s -> ${b.action}`);
  for (const s of sfxCues) console.log(`  SFX @ ${s.timeSec.toFixed(2)}s -> ${s.action}`);

  execFileSync("ffmpeg", ffArgs, { stdio: "inherit" });
  fs.renameSync(tmpOut, videoPath);
  return true;
}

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
    const sceneTransitions = [];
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
        sceneTransitions.push({ timeSec: videoSec, sceneId });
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
      audioCues: Array.isArray(stopRes.audioCues) ? stopRes.audioCues.length : 0,
      outputPath: stopRes.outputPath,
    }));

    // Mux deterministic 48kHz stereo BGM + SFX audio directly into the 4K60 master MP4 (zero video re-encode)
    const videoDur = Number(stopRes.videoTimeSec || 0);
    if (videoDur > 0.5) {
      muxDeterministicAudio(outAbs, videoDur, stopRes.audioCues, sceneTransitions);
    }

    // Verify BOTH video and audio streams with ffprobe
    const probe = execFileSync("ffprobe", [
      "-v", "error",
      "-show_entries", "stream=codec_type,codec_name,profile,level,width,height,pix_fmt,r_frame_rate,avg_frame_rate,nb_frames,sample_rate,channels,bit_rate,color_space:format=duration,size",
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
