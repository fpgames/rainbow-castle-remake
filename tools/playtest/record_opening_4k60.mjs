#!/usr/bin/env node
/**
 * Deterministic Native 4K (3840x2160) 60fps Watermark-Free Opening Cutscene Recorder (SC100 -> SC104 -> SC1001 -> KV Finale).
 *
 * Flow:
 *   1. Records native 4K 60fps SC100..SC104 + SC1001 ("序章：英雄的远征" chapter card -> live Saban Imperial Capital
 *      with cinema letterbox bars & Ada marching 4 resolute steps north toward the guarded palace stairs).
 *   2. Renders a native 4K 60fps Multiplane 90s Cel-Shaded Demon Lord Finale (Blood-Eclipse Floating Castle +
 *      looming Demon Lord Somon shadow + Captain Ada + Gold-Beveled Title Logo & Suspense Hook)
 *      via tools/playtest/render_opening_finale_card.py and dissolves smoothly (1.15s fade) from live SC1001 into it.
 *   3. Muxes pure Suno V6 orchestral BGM + ElevenLabs cinema SFX (zero subtitle TTS), aligning bgm_11's authentic
 *      symphonic brass climax & real final cadence chord directly onto the slow pull-out Cel Finale.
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
    narrationHoldSec: 1.35,
    dialogueHoldSec: 2.25,
    finaleDurSec: 10.8,
    finaleXfadeSec: 1.15,
    maxVideoSec: 115,
    sc100Only: false,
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
    else if (a === "--finale-dur") opts.finaleDurSec = Number(next());
    else if (a === "--sc100-only") opts.sc100Only = true;
  }
  return opts;
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const RAW_WAV_DIR = path.resolve("audio/raw_wav");
const CINEMA_OGG_DIR = path.resolve("unity/Assets/Resources/Audio/OpeningCinema");
const HARKEN_SRC_DIR = path.resolve("audio/RainbowCastleAudio/AudioSources");

const SCENE_FALLBACK_BGM = {
  100: "Play_BGM_15",
  101: "Play_BGM_16",
  102: "Play_BGM_17",
  103: "Play_BGM_18",
  104: "Play_BGM_11",
};

function resolveAudioStemPath(stemBase) {
  if (!stemBase) return null;
  const candidates = [
    path.join(RAW_WAV_DIR, `${stemBase}.wav`),
    path.join(CINEMA_OGG_DIR, `${stemBase}.ogg`),
    path.join(HARKEN_SRC_DIR, `${stemBase}.wav`),
  ];
  for (const p of candidates) {
    if (fs.existsSync(p)) return p;
  }
  return null;
}

function resolveActionAudioPath(actionName) {
  if (!actionName || typeof actionName !== "string") return null;
  const trimmed = actionName.trim();
  let m = /^Play_BGM_(\d+)$/i.exec(trimmed);
  if (m) return resolveAudioStemPath(`bgm_${m[1]}`);
  m = /^Play_SFX_(.+)$/i.exec(trimmed);
  if (m) return resolveAudioStemPath(`sfx_${m[1].toLowerCase()}`);
  return null;
}

function probeDurationSec(filePath) {
  const out = execFileSync(
    "ffprobe",
    ["-v", "error", "-show_entries", "format=duration", "-of", "default=nw=1:nk=1", filePath],
    { encoding: "utf8" }
  ).trim();
  return Number(out) || 0;
}

function computeReadingHoldSec(sceneId, mode, text, opts) {
  const clean = String(text || "").replace(/\\[a-zA-Z]/g, "").trim();
  if (mode === "BlackNarration") {
    if (sceneId === 1001) {
      // Chapter curtain: "序章：" (1.20s) -> "序章：\n\n英雄的远征" (2.55s)
      return clean.includes("英雄的远征") ? 2.55 : 1.20;
    }
    if (clean.includes("…") || clean.includes("．．．")) return 1.35;
    return Math.min(1.65, Math.max(opts.narrationHoldSec, 0.90 + clean.length * 0.055));
  }
  if (sceneId === 1001 && clean.includes("萨班帝都城")) {
    return 1.50;
  }
  if (clean.includes("阿达领命")) return 2.35;
  return Math.min(3.35, Math.max(opts.dialogueHoldSec, 1.35 + clean.length * 0.06));
}

function appendCelDemonLordFinale(rawVideoPath, finaleDurSec, xfadeSec, codec) {
  const finaleClip = path.resolve("builds/_finale_kv_4k60.mp4");
  const stitchedOut = rawVideoPath.replace(/\.mp4$/i, ".stitched.tmp.mp4");

  console.log(`[4K60] Rendering 4K 60fps Multiplane 90s Cel-Shaded Demon Lord Finale (${finaleDurSec.toFixed(2)}s)...`);
  execFileSync("python", [
    path.resolve("tools/playtest/render_opening_finale_card.py"),
    "--video", finaleClip,
    "--duration", String(finaleDurSec),
  ], { stdio: "inherit" });

  const baseDur = probeDurationSec(rawVideoPath);
  const offset = Math.max(1.0, baseDur - xfadeSec);
  console.log(`[4K60] Dissolving live SC1001 (${baseDur.toFixed(2)}s) -> 90s Cel Demon Lord Finale via ${xfadeSec.toFixed(2)}s fade @ ${offset.toFixed(2)}s...`);

  const encArgs = codec === "h264_nvenc"
    ? ["-c:v", "h264_nvenc", "-preset", "p5", "-cq", "16"]
    : ["-c:v", "libx264", "-preset", "medium", "-crf", "16"];

  execFileSync("ffmpeg", [
    "-y", "-hide_banner", "-loglevel", "warning",
    "-i", rawVideoPath,
    "-i", finaleClip,
    "-filter_complex",
    `[0:v]fps=60,settb=AVTB,format=yuv420p[v0];` +
    `[1:v]fps=60,settb=AVTB,format=yuv420p[v1];` +
    `[v0][v1]xfade=transition=fade:duration=${xfadeSec.toFixed(3)}:offset=${offset.toFixed(3)},format=yuv420p[vout]`,
    "-map", "[vout]",
    ...encArgs,
    "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
    "-movflags", "+faststart",
    stitchedOut,
  ], { stdio: "inherit" });

  fs.renameSync(stitchedOut, rawVideoPath);
  fs.rmSync(finaleClip, { force: true });
  const newDur = probeDurationSec(rawVideoPath);
  console.log(`[4K60] Seamless 90s Cel Finale stitched! New master video duration = ${newDur.toFixed(3)}s`);
  return newDur;
}

function muxDeterministicAudio(videoPath, videoDurationSec, rawAudioCues, sceneTransitions) {
  const cues = Array.isArray(rawAudioCues) ? [...rawAudioCues] : [];
  const existingBgmActions = new Set(cues.filter((c) => c.kind === "bgm").map((c) => c.action));
  if (Array.isArray(sceneTransitions)) {
    for (const st of sceneTransitions) {
      const act = SCENE_FALLBACK_BGM[st.sceneId];
      if (act && !existingBgmActions.has(act)) {
        cues.push({ timeSec: st.timeSec, kind: "bgm", action: act });
        existingBgmActions.add(act);
      }
    }
  }
  cues.sort((a, b) => Number(a.timeSec ?? 0) - Number(b.timeSec ?? 0));

  // Deduplicated BGM timeline windows:
  // Ignore SC1001's legacy Play_BGM_13 so Suno V6's heroic Play_BGM_11 flows uninterrupted from SC104
  // across "序章：英雄的远征", Saban arrival, and all the way into its authentic final symphonic chord!
  const bgmSegments = [];
  for (const c of cues) {
    if (c.kind !== "bgm") continue;
    if (/^Play_BGM_13$/i.test(c.action || "")) continue;
    const stem = resolveActionAudioPath(c.action);
    if (!stem) continue;
    const t = Math.max(0, Math.min(videoDurationSec, Number(c.timeSec ?? 0)));
    if (bgmSegments.length > 0 && videoDurationSec - t < 0.65) continue;
    if (bgmSegments.length > 0 && bgmSegments[bgmSegments.length - 1].action === c.action) continue;
    bgmSegments.push({ timeSec: t, action: c.action, file: stem });
  }

  // Cinematic SFX cues (skip retro dialog_blip / UI blips in trailer mix)
  const sfxCues = [];
  const lastSfxAt = new Map();
  for (const c of cues) {
    if (c.kind !== "sfx") continue;
    if (/dialog_blip|ui_/i.test(c.action || "")) continue;
    const stem = resolveActionAudioPath(c.action);
    if (!stem) continue;
    const t = Math.max(0, Math.min(videoDurationSec - 0.05, Number(c.timeSec ?? 0)));
    const prev = lastSfxAt.get(c.action) ?? -99;
    if (t - prev < 0.10) continue;
    lastSfxAt.set(c.action, t);
    sfxCues.push({ timeSec: t, action: c.action, file: stem });
  }

  if (bgmSegments.length === 0 && sfxCues.length === 0) {
    console.log("[4K60] No audio cues / stems available; keeping video-only MP4.");
    return false;
  }

  const ffArgs = ["-y", "-loglevel", "warning", "-i", videoPath];
  const filterParts = [];
  const mixLabels = ["[bed]"];
  let inputIdx = 1;

  filterParts.push(`anullsrc=r=48000:cl=stereo,atrim=0:${videoDurationSec.toFixed(3)},asetpts=PTS-STARTPTS[bed]`);

  // 1. Orchestral BGM segments with silky 0.90s crossfades between acts.
  // For the final segment (Play_BGM_11), film-edit seamlessly into its true symphonic climax & final chord (46.20s..59.85s)
  // so the orchestral brass crest lands right on the Key Visual dissolve and rings out naturally into silence!
  for (let i = 0; i < bgmSegments.length; i++) {
    const seg = bgmSegments[i];
    const isLast = i === bgmSegments.length - 1;
    const nextT = !isLast ? bgmSegments[i + 1].timeSec : videoDurationSec;
    const overlapOut = !isLast ? 0.90 : 0.0;
    const segDur = Math.max(0.4, (nextT - seg.timeSec) + overlapOut);
    const fadeIn = i === 0 ? 0.25 : 0.70;
    const delayMs = Math.round(seg.timeSec * 1000);
    const lbl = `[bgm${i}]`;

    const fileDur = probeDurationSec(seg.file);
    const tailStart = 46.20;
    const tailDur = Math.max(0, fileDur - tailStart);
    const xfadeMusic = 1.40;
    const canSpliceRealCadence = isLast && /Play_BGM_11$/i.test(seg.action) && fileDur >= 58.0 && segDur > tailDur + 6.0 && segDur < fileDur - 1.5;

    if (canSpliceRealCadence) {
      const headDur = segDur - tailDur + xfadeMusic;
      console.log(`[4K60] Film-scoring ${seg.action}: 0.00s..${headDur.toFixed(2)}s xfade(${xfadeMusic}s) -> true symphonic finale ${tailStart.toFixed(2)}s..${fileDur.toFixed(2)}s (exact ${segDur.toFixed(2)}s)`);
      ffArgs.push("-i", seg.file);
      filterParts.push(
        `[${inputIdx}:a]aformat=sample_rates=48000:channel_layouts=stereo,asplit=2[b11_a][b11_b];` +
        `[b11_a]atrim=start=0:end=${headDur.toFixed(3)},asetpts=PTS-STARTPTS,afade=t=in:st=0:d=${fadeIn.toFixed(3)}[b11_head];` +
        `[b11_b]atrim=start=${tailStart.toFixed(3)}:end=${fileDur.toFixed(3)},asetpts=PTS-STARTPTS[b11_tail];` +
        `[b11_head][b11_tail]acrossfade=d=${xfadeMusic.toFixed(3)}:c1=tri:c2=tri,volume=0.86,adelay=${delayMs}|${delayMs}${lbl}`
      );
      mixLabels.push(lbl);
      inputIdx++;
    } else {
      const fadeOut = isLast ? 1.60 : Math.min(1.10, segDur * 0.35);
      ffArgs.push("-stream_loop", "-1", "-i", seg.file);
      filterParts.push(
        `[${inputIdx}:a]aformat=sample_rates=48000:channel_layouts=stereo,` +
        `atrim=0:${segDur.toFixed(3)},asetpts=PTS-STARTPTS,` +
        `afade=t=in:st=0:d=${fadeIn.toFixed(3)},` +
        `afade=t=out:st=${Math.max(0, segDur - fadeOut).toFixed(3)}:d=${fadeOut.toFixed(3)},` +
        `volume=0.86,adelay=${delayMs}|${delayMs}${lbl}`
      );
      mixLabels.push(lbl);
      inputIdx++;
    }
  }

  // 2. Cinematic SFX & Waterfall Ambience
  for (let i = 0; i < sfxCues.length; i++) {
    const sfx = sfxCues[i];
    const delayMs = Math.round(sfx.timeSec * 1000);
    const isWaterfall = /waterfall/i.test(sfx.action);
    const isBigImpact = /explode|thunder/i.test(sfx.action);
    const vol = isWaterfall ? 0.38 : (isBigImpact ? 0.90 : 0.76);
    const lbl = `[sfx${i}]`;

    ffArgs.push("-i", sfx.file);
    filterParts.push(
      `[${inputIdx}:a]aformat=sample_rates=48000:channel_layouts=stereo,` +
      `volume=${vol.toFixed(2)},adelay=${delayMs}|${delayMs}${lbl}`
    );
    mixLabels.push(lbl);
    inputIdx++;
  }

  // Gentle 0.45s safety tail polish (natural symphonic hall reverb already rings out to silence!)
  const endFadeSt = Math.max(0, videoDurationSec - 0.45);
  filterParts.push(
    `${mixLabels.join("")}amix=inputs=${mixLabels.length}:duration=first:normalize=0,` +
    `alimiter=limit=0.94:attack=5:release=60,` +
    `afade=t=out:st=${endFadeSt.toFixed(3)}:d=0.45[aout]`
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

  console.log(`[4K60] Muxing pure orchestral BGM + cinema SFX (${bgmSegments.length} BGM + ${sfxCues.length} SFX)...`);
  for (const b of bgmSegments) console.log(`  BGM @ ${b.timeSec.toFixed(2)}s -> ${b.action} (${path.basename(b.file)})`);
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

    let seenSC1001 = false;
    let sc1001FilmBarsSet = false;
    let sc1001WalkIssued = false;
    let sc1001WalkIssuedAtSec = -1;
    let sc1001WalkDoneAtSec = -1;
    let lastSceneId = -1;
    let lastTextKey = "";
    let textShownVideoSec = 0;
    let currentHoldSec = opts.narrationHoldSec;
    let lastAdvanceVideoSec = -99;
    const sceneTransitions = [];
    const wallStart = Date.now();

    while (Date.now() - wallStart < 540_000) {
      await sleep(100);
      const obs = await bridge.observe(false);
      const rec = obs.recording || (await bridge.recordStatus());
      const videoSec = Number(rec.videoTimeSec ?? 0);
      const sceneId = Number(obs.scene?.id ?? 0);
      const mode = String(obs.mode || "");
      const speaker = String(obs.dialogue?.speaker || "").trim();
      const text = String(obs.dialogue?.text || "").trim();
      const agentStatus = String(obs.agent?.status || "idle");
      const playerY = Number(obs.player?.y ?? 23);

      if (rec.error) {
        throw new Error(`Recorder reported error at ${videoSec}s: ${rec.error}`);
      }

      if (sceneId !== lastSceneId) {
        lastSceneId = sceneId;
        sceneTransitions.push({ timeSec: videoSec, sceneId });
        console.log(`[4K60] t=${videoSec.toFixed(2)}s (frames=${rec.frames}, ${rec.width}x${rec.height}, ${rec.textureFormat}) -> SC${sceneId} [${mode}]`);
        if (opts.sc100Only && sceneId === 101) {
          console.log(`[4K60] --sc100-only reached SC101 cleanly at videoTime=${videoSec.toFixed(2)}s!`);
          await sleep(250);
          break;
        }
      }

      if (sceneId === 1001) {
        seenSC1001 = true;
        // Enable clean cinema letterbox bars BEFORE the black chapter curtain lifts so zero HUD ever flashes!
        if (!sc1001FilmBarsSet) {
          sc1001FilmBarsSet = true;
          await bridge.act("set_film_bars", { id: 1 });
          console.log(`[4K60] t=${videoSec.toFixed(2)}s Enabled cinema letterbox bars in SC1001 (HUD hidden before curtain lift)`);
        }

        // Once SC1001 enters Explore after "萨班帝都城" banner, ensure cinema film bars stay ON (no HUD!)
        // and march Ada 4 resolute steps north (7,23) -> (7,19) right up to the guarded palace gate stairs!
        if (mode === "Explore" && !sc1001WalkIssued) {
          sc1001WalkIssued = true;
          sc1001WalkIssuedAtSec = videoSec;
          await bridge.act("set_film_bars", { id: 1 });
          console.log(`[4K60] t=${videoSec.toFixed(2)}s SC1001 Explore: cinema bars locked, marching Ada north (7, ${playerY}) -> (7, 19) toward palace guards...`);
          await bridge.act("walk_to_tile", { x: 7, y: 19, sprint: false });
        } else if (sc1001WalkIssued) {
          const walkTimedOut = sc1001WalkIssuedAtSec > 0 && (videoSec - sc1001WalkIssuedAtSec >= 4.0);
          if (sc1001WalkDoneAtSec < 0 && (playerY <= 19 || walkTimedOut || (agentStatus === "idle" && videoSec - sc1001WalkIssuedAtSec >= 1.2 && playerY < 23))) {
            sc1001WalkDoneAtSec = videoSec;
            console.log(`[4K60] t=${videoSec.toFixed(2)}s Ada halted at (7, ${playerY}) facing guarded imperial palace; holding 1.85s before KV dissolve...`);
          }
          if (sc1001WalkDoneAtSec > 0 && videoSec - sc1001WalkDoneAtSec >= 1.85) {
            console.log(`[4K60] Live SC1001 arrival showcase complete at videoTime=${videoSec.toFixed(2)}s (frames=${rec.frames})`);
            break;
          }
        }
      }

      if (seenSC1001 && sceneId !== 1001 && sceneId > 104) {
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
          currentHoldSec = computeReadingHoldSec(sceneId, mode, text, opts);
          console.log(`[4K60]   t=${videoSec.toFixed(2)}s [${mode}] hold=${currentHoldSec.toFixed(2)}s | ${text.replace(/\n+/g, " / ").slice(0, 40)}`);
        }
        if (videoSec - textShownVideoSec >= currentHoldSec && videoSec - lastAdvanceVideoSec >= 0.45) {
          lastAdvanceVideoSec = videoSec;
          await bridge.act("advance");
          // Immediately re-lock cinema film bars when advancing out of SC1001's "萨班帝都城" banner so zero HUD flashes!
          if (sceneId === 1001 && mode === "Dialogue") {
            await bridge.act("set_film_bars", { id: 1 });
          }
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

    if (!opts.sc100Only) {
      // Dissolve smoothly from live SC1001 into our 4K 60fps Multiplane 90s Cel-Shaded Demon Lord Finale!
      const finalVideoDur = appendCelDemonLordFinale(outAbs, opts.finaleDurSec, opts.finaleXfadeSec, opts.codec);

      // Mux pure orchestral BGM + cinema SFX synced to bgm_11's authentic symphonic final chord!
      if (finalVideoDur > 0.5) {
        muxDeterministicAudio(outAbs, finalVideoDur, stopRes.audioCues, sceneTransitions);
      }
    }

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
