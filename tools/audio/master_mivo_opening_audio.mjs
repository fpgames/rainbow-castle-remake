#!/usr/bin/env node
/**
 * Masters Mivo-generated opening orchestral BGM (Suno V6) and cinema SFX (ElevenLabs v2)
 * into clean 44.1kHz stereo 16-bit PCM WAVs (audio/raw_wav/) and compact 192kbps OGG Vorbis
 * assets (unity/Assets/Resources/Audio/OpeningCinema/).
 *
 * Audio direction: Pure symphonic BGM + cinematic SFX only (no subtitle TTS voiceover).
 */
import fs from "node:fs";
import path from "node:path";
import { execFileSync } from "node:child_process";

const ROOT = process.cwd();
const MIVO_DIR = path.join(ROOT, "audio", "mivo_raw");
const EXISTING_SRC = path.join(ROOT, "audio", "RainbowCastleAudio", "AudioSources");
const RAW_OUT = path.join(ROOT, "audio", "raw_wav");
const UNITY_OGG_OUT = path.join(ROOT, "unity", "Assets", "Resources", "Audio", "OpeningCinema");

fs.mkdirSync(RAW_OUT, { recursive: true });
fs.mkdirSync(UNITY_OGG_OUT, { recursive: true });

// 1. Preserve all unchanged existing WAVs (other 11 BGMs + 10 UI/combat SFX)
let preserved = 0;
if (fs.existsSync(EXISTING_SRC)) {
  for (const f of fs.readdirSync(EXISTING_SRC)) {
    if (!f.endsWith(".wav")) continue;
    fs.copyFileSync(path.join(EXISTING_SRC, f), path.join(RAW_OUT, f));
    preserved++;
  }
}
console.log(`[Master] Seeded ${preserved} existing WAVs from AudioSources -> audio/raw_wav/`);

function runFfmpeg(args) {
  execFileSync("ffmpeg", ["-y", "-hide_banner", "-loglevel", "error", ...args], {
    stdio: "inherit",
  });
}

function probeDuration(filePath) {
  const out = execFileSync(
    "ffprobe",
    ["-v", "error", "-show_entries", "format=duration", "-of", "default=nw=1:nk=1", filePath],
    { encoding: "utf8" }
  ).trim();
  return Number(out);
}

// 2. Master 5 Suno V6 Orchestral BGMs (-16 LUFS, TP -1.5 dBTP, 44.1kHz stereo PCM16)
const BGM_SPECS = [
  { out: "bgm_15.wav", src: "bgm_15_t2.mp3", trimStart: 0.20, fadeIn: 0.14, fadeOut: 0.90, lufs: -16.0 },
  { out: "bgm_16.wav", src: "bgm_16_t1.mp3", trimStart: 0.22, fadeIn: 0.12, fadeOut: 0.90, lufs: -16.0 },
  { out: "bgm_17.wav", src: "bgm_17_t1.mp3", trimStart: 0.18, fadeIn: 0.12, fadeOut: 0.90, lufs: -15.5 },
  { out: "bgm_18.wav", src: "bgm_18_t1.mp3", trimStart: 0.26, fadeIn: 0.12, fadeOut: 0.90, lufs: -15.5 },
  { out: "bgm_11.wav", src: "bgm_11_t2.mp3", trimStart: 0.14, fadeIn: 0.12, fadeOut: 1.00, lufs: -15.5 },
];

console.log("[Master] Mastering 5 Suno V6 Orchestral BGM tracks...");
for (const b of BGM_SPECS) {
  const inp = path.join(MIVO_DIR, b.src);
  const outp = path.join(RAW_OUT, b.out);
  const rawDur = probeDuration(inp);
  const dur = Math.max(5, rawDur - b.trimStart);
  const fadeOutSt = Math.max(0, dur - b.fadeOut);
  const af = [
    `atrim=start=${b.trimStart.toFixed(3)}`,
    `asetpts=PTS-STARTPTS`,
    `afade=t=in:st=0:d=${b.fadeIn.toFixed(3)}`,
    `afade=t=out:st=${fadeOutSt.toFixed(3)}:d=${b.fadeOut.toFixed(3)}`,
    `loudnorm=I=${b.lufs}:TP=-1.5:LRA=11`,
    `aresample=44100`,
  ].join(",");
  runFfmpeg(["-i", inp, "-af", af, "-ac", "2", "-c:a", "pcm_s16le", outp]);
  console.log(`  OK ${b.out} (${probeDuration(outp).toFixed(2)}s) <- ${b.src}`);
}

// 3. Master 6 ElevenLabs Cinematic SFX (44.1kHz stereo PCM16)
const SFX_SPECS = [
  { out: "sfx_magic_wind.wav", src: "sfx_magic_wind_t2.mp3", lufs: -15.5, fadeIn: 0.02, fadeOut: 0.35, extra: "highpass=f=60" },
  { out: "sfx_magic_heal.wav", src: "sfx_magic_heal_t1.mp3", lufs: -15.0, fadeIn: 0.02, fadeOut: 0.35, extra: "highpass=f=120" },
  { out: "sfx_magic_thunder.wav", src: "sfx_magic_thunder_t2.mp3", lufs: -13.0, fadeIn: 0.005, fadeOut: 0.45, extra: "highpass=f=32" },
  { out: "sfx_magic_explode.wav", src: "sfx_magic_explode_t2.mp3", lufs: -13.0, fadeIn: 0.005, fadeOut: 0.45, extra: "highpass=f=35" },
  { out: "sfx_magic_fire.wav", src: "sfx_magic_fire_t1.mp3", lufs: -15.0, fadeIn: 0.05, fadeOut: 0.45, extra: "highpass=f=70" },
  { out: "sfx_sky_waterfall.wav", src: "sfx_sky_waterfall_t1.mp3", lufs: -22.5, fadeIn: 0.55, fadeOut: 0.75, extra: "highpass=f=140,lowpass=f=8500" },
];

console.log("[Master] Mastering 6 ElevenLabs Cinematic SFX...");
for (const s of SFX_SPECS) {
  const inp = path.join(MIVO_DIR, s.src);
  const outp = path.join(RAW_OUT, s.out);
  const rawDur = probeDuration(inp);
  const fadeOutSt = Math.max(0.05, rawDur - s.fadeOut);
  const af = [
    s.extra,
    `afade=t=in:st=0:d=${s.fadeIn.toFixed(3)}`,
    `afade=t=out:st=${fadeOutSt.toFixed(3)}:d=${s.fadeOut.toFixed(3)}`,
    `loudnorm=I=${s.lufs}:TP=-1.5:LRA=11`,
    `aresample=44100`,
  ].filter(Boolean).join(",");
  runFfmpeg(["-i", inp, "-af", af, "-ac", "2", "-c:a", "pcm_s16le", outp]);
  console.log(`  OK ${s.out} (${probeDuration(outp).toFixed(2)}s) <- ${s.src}`);
}

// 4. Encode all 11 upgraded cinema stems into compact 192kbps Vorbis OGGs for Unity Resources/Audio/OpeningCinema/
const upgradedStems = [
  ...BGM_SPECS.map((b) => b.out),
  ...SFX_SPECS.map((s) => s.out),
];
for (const wavName of upgradedStems) {
  const stem = wavName.replace(/\.wav$/i, "");
  runFfmpeg([
    "-i", path.join(RAW_OUT, wavName),
    "-c:a", "libvorbis",
    "-q:a", "6",
    path.join(UNITY_OGG_OUT, `${stem}.ogg`),
  ]);
}
console.log(`[Master] All ${upgradedStems.length} pure BGM+SFX cinema stems mastered & encoded cleanly!`);
