#!/usr/bin/env node
/**
 * Masters all 11 newly generated XD Mivo (Suno V6 / ElevenLabs v2) symphonic BGM stems
 * for Chapter 0/1 & full-game completion (Issue #103), plus syncs the 5 existing OpeningCinema
 * Suno V6 orchestral tracks into audio/raw_wav/ and audio/RainbowCastleAudio/AudioSources/
 * so 100% of all 16 BGMs in Harken Studio & Unity are unified concert-hall symphonic masters.
 *
 * Mastering targets (2-pass linear EBU R128 loudnorm, 44.1kHz stereo 16-bit PCM WAV):
 *   - Calm / Peaceful Exploration (bgm_4, 5, 7, 8, 10): -15.5 LUFS, TP -1.5 dBTP
 *   - Heroic / Overworld / Crisis (bgm_0, 12, 13):      -15.0 LUFS, TP -1.5 dBTP
 *   - Combat & Victory Fanfare (bgm_1, 2, 3):           -14.5 LUFS, TP -1.5 dBTP
 */
import fs from "node:fs";
import path from "node:path";
import { execFileSync, spawnSync } from "node:child_process";

const ROOT = process.cwd();
const EXTRA_ONLY = process.argv.includes("--extra-only");
const RAW_IN_DIR = path.join(ROOT, "audio", "mivo_raw_ch1");
const EXTRA_IN_DIR = path.join(ROOT, "audio", "mivo_raw_extra");
const OPENING_OGG_DIR = path.join(ROOT, "unity", "Assets", "Resources", "Audio", "OpeningCinema");
const RAW_WAV_OUT = path.join(ROOT, "audio", "raw_wav");
const HARKEN_SRC_DIR = path.join(ROOT, "audio", "RainbowCastleAudio", "AudioSources");

fs.mkdirSync(RAW_WAV_OUT, { recursive: true });
fs.mkdirSync(HARKEN_SRC_DIR, { recursive: true });

function resolveFfmpeg() {
  try {
    execFileSync("ffmpeg", ["-version"], { stdio: "ignore" });
    return "ffmpeg";
  } catch {
    const pyOut = execFileSync(
      "python",
      ["-c", "import imageio_ffmpeg; print(imageio_ffmpeg.get_ffmpeg_exe())"],
      { encoding: "utf8" }
    ).trim();
    if (!pyOut || !fs.existsSync(pyOut)) {
      throw new Error("Could not find ffmpeg on PATH or via Python imageio_ffmpeg.");
    }
    return pyOut;
  }
}

const FFMPEG = resolveFfmpeg();

function ffmpegRun(args) {
  const res = spawnSync(FFMPEG, ["-y", "-hide_banner", ...args], {
    encoding: "utf8",
    maxBuffer: 32 * 1024 * 1024,
  });
  if (res.status !== 0) {
    throw new Error(`ffmpeg exited ${res.status}:\n${res.stderr}`);
  }
  return res;
}

function probeStats(filePath, filterPrefix = "", targetI = -15.5, targetTP = -1.5, targetLRA = 11.0) {
  const af = [
    filterPrefix,
    `loudnorm=I=${targetI}:TP=${targetTP}:LRA=${targetLRA}:print_format=json`,
  ].filter(Boolean).join(",");
  const res = ffmpegRun(["-i", filePath, "-af", af, "-f", "null", "-"]);
  const durMatch = res.stderr.match(/Duration:\s*(\d+):(\d+):([\d.]+)/);
  const rawDuration = durMatch
    ? Number(durMatch[1]) * 3600 + Number(durMatch[2]) * 60 + Number(durMatch[3])
    : 0;
  const jsonMatch = res.stderr.match(/\{[^{}]*"input_i"[^{}]*\}/s);
  if (!jsonMatch) {
    throw new Error(`Could not parse loudnorm JSON for ${filePath}`);
  }
  const ln = JSON.parse(jsonMatch[0]);
  return {
    rawDuration,
    input_i: Number(ln.input_i),
    input_tp: Number(ln.input_tp),
    input_lra: Number(ln.input_lra),
    input_thresh: Number(ln.input_thresh),
    target_offset: Number(ln.target_offset),
  };
}

// Selected winning takes from quantitative + spectrogram QA audit (Issue #103)
const NEW_BGM_SPECS = [
  // Heroic / Overworld / Dark Crisis (-15.0 LUFS)
  { id: 0,  label: "Title Overture",        src: "bgm_0_t2.mp3",  trimStart: 0.40, trimEnd: 57.95, fadeIn: 0.08, fadeOut: 0.65, lufs: -15.0, loop: true },
  { id: 12, label: "Overworld March",       src: "bgm_12_t2.mp3", trimStart: 0.03, trimEnd: 68.15, fadeIn: 0.04, fadeOut: 0.65, lufs: -15.0, loop: true },
  { id: 13, label: "Saban Crisis Organ",    src: "bgm_13_t1.mp3", trimStart: 0.30, trimEnd: 63.60, fadeIn: 0.10, fadeOut: 0.70, lufs: -15.0, loop: true },
  // Combat & Victory Fanfare (-14.5 LUFS)
  { id: 1,  label: "Boss Battle",           src: "bgm_1_t2.mp3",  trimStart: 0.02, trimEnd: 68.70, fadeIn: 0.03, fadeOut: 0.60, lufs: -14.5, loop: true },
  { id: 2,  label: "Normal Battle",         src: "bgm_2_t2.mp3",  trimStart: 0.02, trimEnd: 66.85, fadeIn: 0.03, fadeOut: 0.60, lufs: -14.5, loop: true },
  { id: 3,  label: "Victory Fanfare (1x)",  src: "bgm_3_e1.mp3",  trimStart: 0.00, trimEnd: 4.80,  fadeIn: 0.005, fadeOut: 0.55, lufs: -14.5, loop: false },
  // Calm / Peaceful Exploration (-15.5 LUFS)
  { id: 4,  label: "Rainbow Castle Hub",    src: "bgm_4_t2.mp3",  trimStart: 0.10, trimEnd: 68.35, fadeIn: 0.12, fadeOut: 0.75, lufs: -15.5, loop: true },
  { id: 5,  label: "Taihe Ancient City",    src: "bgm_5_t2.mp3",  trimStart: 0.20, trimEnd: 62.85, fadeIn: 0.10, fadeOut: 0.70, lufs: -15.5, loop: true },
  { id: 7,  label: "Village Pastoral",      src: "bgm_7_t2.mp3",  trimStart: 0.10, trimEnd: 64.30, fadeIn: 0.10, fadeOut: 0.65, lufs: -15.5, loop: true },
  { id: 8,  label: "Teleport Shrine",       src: "bgm_8_t1.mp3",  trimStart: 0.30, trimEnd: 45.30, fadeIn: 0.12, fadeOut: 0.75, lufs: -15.5, loop: true },
  { id: 10, label: "Mist Forest Dungeon",   src: "bgm_10_t2.mp3", trimStart: 0.10, trimEnd: 68.80, fadeIn: 0.12, fadeOut: 0.80, lufs: -15.5, loop: true },
];

// Biome-specific Normal Battle BGMs (bg8/bg2/bg3/bg6-7, v2 high-contrast biome identity) + Game Over Elegy
const EXTRA_BGM_SPECS = [
  { id: 20, label: "Mist Forest Battle",    dir: EXTRA_IN_DIR, src: "bgm_20_t2.mp3", trimStart: 0.02, trimEnd: 67.85, fadeIn: 0.03, fadeOut: 0.55, lufs: -14.5, loop: true },
  { id: 21, label: "Crystal Cavern Battle", dir: EXTRA_IN_DIR, src: "bgm_21_t1.mp3", trimStart: 0.02, trimEnd: 67.70, fadeIn: 0.03, fadeOut: 0.55, lufs: -14.5, loop: true },
  { id: 22, label: "Castle Tower Battle",   dir: EXTRA_IN_DIR, src: "bgm_22_t2.mp3", trimStart: 0.02, trimEnd: 66.50, fadeIn: 0.02, fadeOut: 0.55, lufs: -14.5, loop: true },
  { id: 23, label: "Ancient Temple Battle", dir: EXTRA_IN_DIR, src: "bgm_23_t2.mp3", trimStart: 0.02, trimEnd: 66.95, fadeIn: 0.02, fadeOut: 0.60, lufs: -14.5, loop: true },
  { id: 24, label: "Game Over Elegy",       dir: EXTRA_IN_DIR, src: "bgm_24_t2.mp3", trimStart: 0.05, trimEnd: 59.65, fadeIn: 0.12, fadeOut: 0.90, lufs: -16.0, loop: true },
];

const EXISTING_OPENING_IDS = [11, 15, 16, 17, 18];

// 1. Seed existing SFX WAVs into audio/raw_wav/ so full raw_wav dir stays complete
let sfxCopied = 0;
for (const f of fs.readdirSync(HARKEN_SRC_DIR)) {
  if (f.startsWith("sfx_") && f.endsWith(".wav")) {
    fs.copyFileSync(path.join(HARKEN_SRC_DIR, f), path.join(RAW_WAV_OUT, f));
    sfxCopied++;
  }
}
console.log(`[Master] Preserved ${sfxCopied} existing SFX WAVs in audio/raw_wav/.`);

// 2. Sync the 5 already-mastered OpeningCinema Suno V6 tracks into AudioSources & raw_wav
if (!EXTRA_ONLY) {
  console.log(`[Master] Syncing 5 existing OpeningCinema Suno V6 tracks into Harken AudioSources...`);
  for (const id of EXISTING_OPENING_IDS) {
    const oggPath = path.join(OPENING_OGG_DIR, `bgm_${id}.ogg`);
    if (!fs.existsSync(oggPath)) {
      throw new Error(`Missing existing OpeningCinema OGG: ${oggPath}`);
    }
    const rawWav = path.join(RAW_WAV_OUT, `bgm_${id}.wav`);
    const harkenWav = path.join(HARKEN_SRC_DIR, `bgm_${id}.wav`);
    ffmpegRun(["-i", oggPath, "-ar", "44100", "-ac", "2", "-c:a", "pcm_s16le", rawWav]);
    fs.copyFileSync(rawWav, harkenWav);
    const v = probeStats(harkenWav);
    console.log(`  SYNC bgm_${String(id).padEnd(2)} | ${v.rawDuration.toFixed(2).padStart(6)}s | I=${v.input_i.toFixed(2).padStart(6)} LUFS | TP=${v.input_tp.toFixed(2).padStart(6)} dBTP | LRA=${v.input_lra.toFixed(1)}`);
  }
}

// 3. Master selected symphonic BGMs with 2-pass linear EBU R128 loudnorm
const activeSpecs = EXTRA_ONLY
  ? EXTRA_BGM_SPECS.filter((s) => fs.existsSync(path.join(s.dir, s.src)))
  : [...NEW_BGM_SPECS, ...EXTRA_BGM_SPECS.filter((s) => fs.existsSync(path.join(s.dir, s.src)))];
console.log(`[Master] Mastering ${activeSpecs.length} symphonic BGM tracks (2-pass linear loudnorm -> 44.1kHz stereo PCM16)...`);
const summary = [];
for (const spec of activeSpecs) {
  const srcPath = path.join(spec.dir || RAW_IN_DIR, spec.src);
  if (!fs.existsSync(srcPath)) {
    throw new Error(`Missing raw Mivo candidate: ${srcPath}`);
  }
  const clipDur = Math.max(1.0, spec.trimEnd - spec.trimStart);
  const fadeOutStart = Math.max(0.1, clipDur - spec.fadeOut);
  const trimFilter = [
    `atrim=start=${spec.trimStart.toFixed(3)}:end=${spec.trimEnd.toFixed(3)}`,
    `asetpts=PTS-STARTPTS`,
    `afade=t=in:st=0:d=${spec.fadeIn.toFixed(3)}`,
    `afade=t=out:st=${fadeOutStart.toFixed(3)}:d=${spec.fadeOut.toFixed(3)}`,
  ].join(",");

  // Pass 1: measure trimmed clip
  const measured = probeStats(srcPath, trimFilter, spec.lufs, -1.5, 11.0);
  // Pass 2: linear loudnorm + 44.1kHz stereo 16-bit PCM
  const pass2Filter = [
    trimFilter,
    `loudnorm=I=${spec.lufs}:TP=-1.5:LRA=11.0:measured_I=${measured.input_i}:measured_TP=${measured.input_tp}:measured_LRA=${measured.input_lra}:measured_thresh=${measured.input_thresh}:offset=${measured.target_offset}:linear=true`,
    `aresample=44100`,
  ].join(",");

  const rawWav = path.join(RAW_WAV_OUT, `bgm_${spec.id}.wav`);
  const harkenWav = path.join(HARKEN_SRC_DIR, `bgm_${spec.id}.wav`);
  ffmpegRun(["-i", srcPath, "-af", pass2Filter, "-ar", "44100", "-ac", "2", "-c:a", "pcm_s16le", rawWav]);
  fs.copyFileSync(rawWav, harkenWav);

  // Verify final mastered WAV
  const v = probeStats(harkenWav);
  const errI = Math.abs(v.input_i - spec.lufs);
  if (v.input_tp > -0.9) {
    throw new Error(`bgm_${spec.id} True Peak too hot: ${v.input_tp} dBTP`);
  }
  if (errI > 0.8 && spec.loop) {
    throw new Error(`bgm_${spec.id} LUFS drift too high: got ${v.input_i}, target ${spec.lufs}`);
  }
  if (spec.id === 3 && (v.rawDuration < 4.0 || v.rawDuration > 5.5)) {
    throw new Error(`bgm_3 Victory Fanfare duration out of range (4.0..5.5s): ${v.rawDuration}`);
  }
  summary.push({ ...spec, dur: v.rawDuration, lufsOut: v.input_i, tpOut: v.input_tp, lraOut: v.input_lra });
  console.log(
    `  OK   bgm_${String(spec.id).padEnd(2)} (${spec.label.padEnd(20)}) | ${v.rawDuration.toFixed(2).padStart(6)}s | I=${v.input_i.toFixed(2).padStart(6)} (tgt ${spec.lufs.toFixed(1)}) | TP=${v.input_tp.toFixed(2).padStart(6)} dBTP | LRA=${v.input_lra.toFixed(1)}`
  );
}

console.log(`[Master] All 16 symphonic BGM WAVs mastered & synced to audio/RainbowCastleAudio/AudioSources/!`);
