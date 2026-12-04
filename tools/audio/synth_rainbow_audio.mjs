#!/usr/bin/env node
/**
 * HD-2D Orchestral MIDI Synthesizer + JRPG SFX Generator for Rainbow Castle 1
 * Reads all 16 original MIDI files from extracted/raw/audio/*.mid
 * Outputs 44.1kHz 16-bit stereo WAVs into audio/raw_wav/ for Harken Studio import.
 */
import fs from "fs";
import path from "path";

const SAMPLE_RATE = 44100;
const MIDI_DIR = path.resolve("extracted/raw/audio");
const OUT_DIR = path.resolve("audio/raw_wav");
fs.mkdirSync(OUT_DIR, { recursive: true });

// ---- WAV Writer (Stereo 16-bit PCM) ----
function writeStereoWav(filePath, left, right) {
  const numSamples = left.length;
  const numChannels = 2;
  const bytesPerSample = 2;
  const dataSize = numSamples * numChannels * bytesPerSample;
  const buf = Buffer.alloc(44 + dataSize);
  buf.write("RIFF", 0);
  buf.writeUInt32LE(36 + dataSize, 4);
  buf.write("WAVE", 8);
  buf.write("fmt ", 12);
  buf.writeUInt32LE(16, 16);
  buf.writeUInt16LE(1, 20); // PCM
  buf.writeUInt16LE(numChannels, 22);
  buf.writeUInt32LE(SAMPLE_RATE, 24);
  buf.writeUInt32LE(SAMPLE_RATE * numChannels * bytesPerSample, 28);
  buf.writeUInt16LE(numChannels * bytesPerSample, 32);
  buf.writeUInt16LE(16, 34);
  buf.write("data", 36);
  buf.writeUInt32LE(dataSize, 40);
  let off = 44;
  for (let i = 0; i < numSamples; i++) {
    const l = Math.max(-1, Math.min(1, left[i]));
    const r = Math.max(-1, Math.min(1, right[i]));
    buf.writeInt16LE(Math.round(l * 32767), off);
    buf.writeInt16LE(Math.round(r * 32767), off + 2);
    off += 4;
  }
  fs.writeFileSync(filePath, buf);
}

// ---- Deterministic PRNG for noise ----
let rngState = 0x12345678;
function rand() {
  rngState ^= rngState << 13;
  rngState ^= rngState >>> 17;
  rngState ^= rngState << 5;
  return ((rngState >>> 0) / 4294967296) * 2 - 1;
}

// ---- Stereo Hall Reverb (Schroeder-Moorer) ----
function applyStereoReverb(left, right, wet = 0.22, decay = 0.76) {
  const n = left.length;
  const combDelaysL = [1557, 1617, 1491, 1422];
  const combDelaysR = [1580, 1640, 1514, 1445];
  const apDelaysL = [225, 556];
  const apDelaysR = [248, 579];

  function processMono(inp, combD, apD) {
    const out = new Float32Array(n);
    const combs = combD.map((d) => ({ buf: new Float32Array(d), idx: 0, lp: 0 }));
    const aps = apD.map((d) => ({ buf: new Float32Array(d), idx: 0 }));
    const damp = 0.28;
    for (let i = 0; i < n; i++) {
      const x = inp[i];
      let sum = 0;
      for (let c = 0; c < combs.length; c++) {
        const cb = combs[c];
        const y = cb.buf[cb.idx];
        cb.lp = y * (1 - damp) + cb.lp * damp;
        cb.buf[cb.idx] = x + cb.lp * decay;
        cb.idx = (cb.idx + 1) % cb.buf.length;
        sum += y;
      }
      let sig = sum * 0.25;
      for (let a = 0; a < aps.length; a++) {
        const ap = aps[a];
        const bufOut = ap.buf[ap.idx];
        const y = -sig + bufOut;
        ap.buf[ap.idx] = sig + bufOut * 0.5;
        ap.idx = (ap.idx + 1) % ap.buf.length;
        sig = y;
      }
      out[i] = sig;
    }
    return out;
  }

  const monoL = new Float32Array(n);
  const monoR = new Float32Array(n);
  for (let i = 0; i < n; i++) {
    monoL[i] = left[i] * 0.7 + right[i] * 0.3;
    monoR[i] = right[i] * 0.7 + left[i] * 0.3;
  }
  const revL = processMono(monoL, combDelaysL, apDelaysL);
  const revR = processMono(monoR, combDelaysR, apDelaysR);
  const dry = 1 - wet * 0.35;
  for (let i = 0; i < n; i++) {
    left[i] = left[i] * dry + revL[i] * wet;
    right[i] = right[i] * dry + revR[i] * wet;
  }
}

// ---- Master Normalizer + Soft Limiter ----
function masterBuffer(left, right, targetPeak = 0.84) {
  let peak = 1e-6;
  for (let i = 0; i < left.length; i++) {
    const a = Math.abs(left[i]);
    const b = Math.abs(right[i]);
    if (a > peak) peak = a;
    if (b > peak) peak = b;
  }
  const gain = targetPeak / peak;
  for (let i = 0; i < left.length; i++) {
    left[i] = Math.tanh(left[i] * gain * 1.12) / Math.tanh(1.12);
    right[i] = Math.tanh(right[i] * gain * 1.12) / Math.tanh(1.12);
  }
}

// ---- MIDI Parser ----
function parseMidi(filePath) {
  const buf = fs.readFileSync(filePath);
  const ntrks = buf.readUInt16BE(10);
  const division = buf.readUInt16BE(12);
  let off = 14;
  const events = [];
  for (let t = 0; t < ntrks && off < buf.length; t++) {
    const len = buf.readUInt32BE(off + 4);
    off += 8;
    const end = off + len;
    let tick = 0;
    let running = 0;
    while (off < end) {
      let dt = 0, b;
      do { b = buf[off++]; dt = (dt << 7) | (b & 0x7f); } while (b & 0x80);
      tick += dt;
      let st = buf[off];
      if (st & 0x80) { off++; if (st < 0xf0) running = st; } else { st = running; }
      if (st === 0xff) {
        const meta = buf[off++];
        let mlen = 0;
        do { b = buf[off++]; mlen = (mlen << 7) | (b & 0x7f); } while (b & 0x80);
        if (meta === 0x51 && mlen === 3) {
          const us = (buf[off] << 16) | (buf[off + 1] << 8) | buf[off + 2];
          events.push({ tick, type: "tempo", us });
        }
        off += mlen;
      } else if (st === 0xf0 || st === 0xf7) {
        let slen = 0;
        do { b = buf[off++]; slen = (slen << 7) | (b & 0x7f); } while (b & 0x80);
        off += slen;
      } else {
        const kind = st & 0xf0;
        const ch = st & 0x0f;
        if (kind === 0xc0) {
          events.push({ tick, type: "prog", ch, prog: buf[off++] });
        } else if (kind === 0xd0) {
          off += 1;
        } else {
          const d1 = buf[off++];
          const d2 = buf[off++];
          if (kind === 0x90 && d2 > 0) events.push({ tick, type: "on", ch, note: d1, vel: d2 });
          else if (kind === 0x80 || (kind === 0x90 && d2 === 0)) events.push({ tick, type: "off", ch, note: d1 });
          else if (kind === 0xb0) events.push({ tick, type: "cc", ch, cc: d1, val: d2 });
        }
      }
    }
    off = end;
  }
  events.sort((a, b) => a.tick - b.tick);

  // Convert ticks to seconds using tempo map
  let curTick = 0;
  let curSec = 0;
  let usPerQuarter = 500000;
  const chProg = new Array(16).fill(0);
  const chVol = new Array(16).fill(100);
  const chPan = new Array(16).fill(64);
  const active = new Map();
  const notes = [];

  for (const ev of events) {
    const dt = ev.tick - curTick;
    curSec += (dt / division) * (usPerQuarter / 1e6);
    curTick = ev.tick;
    if (ev.type === "tempo") {
      usPerQuarter = ev.us;
    } else if (ev.type === "prog") {
      chProg[ev.ch] = ev.prog;
    } else if (ev.type === "cc") {
      if (ev.cc === 7) chVol[ev.ch] = ev.val;
      if (ev.cc === 10) chPan[ev.ch] = ev.val;
    } else if (ev.type === "on") {
      const key = `${ev.ch}:${ev.note}`;
      if (active.has(key)) {
        const prev = active.get(key);
        prev.end = curSec;
        notes.push(prev);
      }
      active.set(key, {
        ch: ev.ch,
        prog: chProg[ev.ch],
        note: ev.note,
        vel: (ev.vel / 127) * (chVol[ev.ch] / 127),
        pan: (chPan[ev.ch] - 64) / 64,
        start: curSec,
        end: curSec + 0.5,
      });
    } else if (ev.type === "off") {
      const key = `${ev.ch}:${ev.note}`;
      if (active.has(key)) {
        const n = active.get(key);
        n.end = Math.max(n.start + 0.04, curSec);
        notes.push(n);
        active.delete(key);
      }
    }
  }
  for (const n of active.values()) {
    n.end = Math.max(n.start + 0.15, curSec);
    notes.push(n);
  }
  return { notes, duration: curSec };
}

function midiToFreq(note) {
  return 440 * Math.pow(2, (note - 69) / 12);
}

// ---- Orchestral Instrument Voices ----
function renderDrum(left, right, note, vel, startSec) {
  const startIdx = Math.floor(startSec * SAMPLE_RATE);
  const amp = vel * 0.42;
  const pan = ((note % 7) - 3) * 0.12;
  const gl = Math.cos(((pan + 1) * Math.PI) / 4);
  const gr = Math.sin(((pan + 1) * Math.PI) / 4);

  let dur = 0.25;
  if (note === 35 || note === 36) dur = 0.32; // Kick
  else if (note === 49 || note === 51 || note === 57) dur = 0.85; // Crash/Ride
  else if (note === 46) dur = 0.35; // Open HH
  else if (note === 42 || note === 44) dur = 0.08; // Closed HH

  const len = Math.min(Math.floor(dur * SAMPLE_RATE), left.length - startIdx);
  if (len <= 0) return;

  let lp = 0;
  let phase = 0;
  for (let i = 0; i < len; i++) {
    const t = i / SAMPLE_RATE;
    let s = 0;
    if (note === 35 || note === 36) {
      // Warm orchestral kick
      const f = 52 + 125 * Math.exp(-t * 28);
      phase += (2 * Math.PI * f) / SAMPLE_RATE;
      s = Math.sin(phase) * Math.exp(-t * 11) + rand() * 0.15 * Math.exp(-t * 60);
    } else if (note === 38 || note === 40 || note === 37) {
      // Crisp snare
      const tone = Math.sin(2 * Math.PI * 185 * t) * Math.exp(-t * 22);
      const noise = rand() * Math.exp(-t * 16);
      s = tone * 0.45 + noise * 0.55;
    } else if (note === 42 || note === 44 || note === 46) {
      // Hi-hat (high-passed metallic noise)
      const decay = note === 46 ? 8 : 42;
      const n = rand();
      const hp = n - lp;
      lp = lp * 0.55 + n * 0.45;
      s = hp * 0.45 * Math.exp(-t * decay);
    } else if (note === 49 || note === 51 || note === 57) {
      // Cymbal shimmer
      const n = rand();
      const hp = n - lp;
      lp = lp * 0.65 + n * 0.35;
      const ring = Math.sin(2 * Math.PI * 3120 * t) * 0.15 + Math.sin(2 * Math.PI * 4680 * t) * 0.1;
      s = (hp * 0.5 + ring) * Math.exp(-t * 3.8);
    } else {
      // Toms / perc
      const baseF = 85 + (note - 40) * 14;
      const f = baseF * (1 + 0.45 * Math.exp(-t * 18));
      phase += (2 * Math.PI * f) / SAMPLE_RATE;
      s = Math.sin(phase) * Math.exp(-t * 12);
    }
    const v = s * amp;
    left[startIdx + i] += v * gl;
    right[startIdx + i] += v * gr;
  }
}

function renderVoice(left, right, n) {
  if (n.ch === 9) {
    renderDrum(left, right, n.note, n.vel, n.start);
    return;
  }
  const prog = n.prog;
  const freq = midiToFreq(n.note);
  const startIdx = Math.floor(n.start * SAMPLE_RATE);
  const noteDur = Math.max(0.05, n.end - n.start);

  // Voice class parameters
  let attack = 0.015;
  let release = 0.25;
  let decayRate = 0.6;
  let mode = "strings";
  let gainScale = 0.24;

  if (prog === 46) { // Orchestral Harp
    mode = "harp"; attack = 0.004; release = 1.1; decayRate = 2.1; gainScale = 0.26;
  } else if (prog === 45) { // Pizzicato
    mode = "pizz"; attack = 0.003; release = 0.35; decayRate = 5.5; gainScale = 0.28;
  } else if (prog === 47) { // Timpani
    mode = "timpani"; attack = 0.004; release = 0.9; decayRate = 3.2; gainScale = 0.40;
  } else if (prog === 48 || prog === 49) { // Strings / Slow Strings
    mode = "strings"; attack = prog === 49 ? 0.14 : 0.065; release = 0.35; decayRate = 0.12; gainScale = 0.20;
  } else if (prog === 42) { // Cello
    mode = "cello"; attack = 0.06; release = 0.28; decayRate = 0.15; gainScale = 0.25;
  } else if (prog === 9 || prog === 11 || prog === 14) { // Glockenspiel / Vibe / Tubular Bells
    mode = "bell"; attack = 0.002; release = prog === 14 ? 1.8 : 1.0; decayRate = prog === 14 ? 1.5 : 3.0; gainScale = 0.22;
  } else if (prog === 0 || prog === 1) { // Bright Piano
    mode = "piano"; attack = 0.003; release = 0.45; decayRate = 1.9; gainScale = 0.25;
  } else if (prog === 16) { // Drawbar Organ
    mode = "organ"; attack = 0.012; release = 0.14; decayRate = 0.0; gainScale = 0.20;
  } else if (prog === 68 || prog === 60 || prog === 76) { // Oboe / French Horn / Flute
    mode = prog === 60 ? "horn" : (prog === 68 ? "oboe" : "flute");
    attack = 0.04; release = 0.22; decayRate = 0.1; gainScale = 0.24;
  } else if (prog === 33 || prog === 34 || prog === 37) { // Basses
    mode = "bass"; attack = 0.006; release = 0.20; decayRate = 2.4; gainScale = 0.34;
  } else if (prog === 30) { // Distortion Guitar
    mode = "guitar"; attack = 0.008; release = 0.18; decayRate = 0.8; gainScale = 0.20;
  } else if (prog === 80) { // Square Lead (warm retro-HD2D)
    mode = "lead"; attack = 0.01; release = 0.16; decayRate = 0.35; gainScale = 0.20;
  } else { // Pads / Atmos (88, 101)
    mode = "pad"; attack = 0.16; release = 0.55; decayRate = 0.1; gainScale = 0.18;
  }

  const totalDur = noteDur + release;
  const totalSamples = Math.min(Math.floor(totalDur * SAMPLE_RATE), left.length - startIdx);
  if (totalSamples <= 0) return;

  // Natural orchestral stereo stage placement by channel & pitch
  const autoPan = Math.max(-0.65, Math.min(0.65, n.pan + ((n.note - 64) / 48) * 0.22 + ((n.ch % 3) - 1) * 0.14));
  const gl = Math.cos(((autoPan + 1) * Math.PI) / 4);
  const gr = Math.sin(((autoPan + 1) * Math.PI) / 4);
  const amp = n.vel * gainScale;

  let lp = 0;
  const w0 = 2 * Math.PI * freq;

  for (let i = 0; i < totalSamples; i++) {
    const t = i / SAMPLE_RATE;
    // Envelope
    let env = 1.0;
    if (t < attack) env = t / attack;
    else if (t < noteDur) env = Math.exp(-(t - attack) * decayRate);
    else {
      const held = Math.exp(-Math.max(0, noteDur - attack) * decayRate);
      env = held * Math.max(0, 1 - (t - noteDur) / release);
    }
    if (env <= 0.0001) continue;

    let s = 0;
    const ph = w0 * t;
    if (mode === "harp") {
      // Plucked acoustic harp: rich bright attack that mellows over time
      const bright = Math.exp(-t * 5.0);
      s = Math.sin(ph) * 0.58 +
          Math.sin(ph * 2) * (0.28 * (0.35 + 0.65 * bright)) +
          Math.sin(ph * 3) * (0.14 * bright) +
          Math.sin(ph * 4) * (0.07 * bright * bright);
    } else if (mode === "pizz") {
      const bright = Math.exp(-t * 14.0);
      s = Math.sin(ph) * 0.65 + Math.sin(ph * 2) * 0.25 * bright + Math.sin(ph * 3) * 0.12 * bright;
    } else if (mode === "timpani") {
      const pDrop = 1 + 0.09 * Math.exp(-t * 24);
      const p = w0 * pDrop * t;
      s = Math.sin(p) * 0.72 + Math.sin(p * 1.50) * 0.22 * Math.exp(-t * 5) + Math.sin(p * 2.0) * 0.12 * Math.exp(-t * 9);
    } else if (mode === "strings" || mode === "cello") {
      const vib = 1 + 0.0038 * Math.sin(2 * Math.PI * 5.3 * t) * Math.min(1, t * 3);
      const p1 = w0 * vib * t;
      const p2 = w0 * 1.0035 * t + 0.7;
      const p3 = w0 * 0.9965 * t + 1.9;
      // Soft saw-like harmonic blend
      const raw =
        (Math.sin(p1) + 0.5 * Math.sin(2 * p1) + 0.28 * Math.sin(3 * p1) + 0.16 * Math.sin(4 * p1)) * 0.42 +
        (Math.sin(p2) + 0.42 * Math.sin(2 * p2) + 0.2 * Math.sin(3 * p2)) * 0.29 +
        (Math.sin(p3) + 0.42 * Math.sin(2 * p3) + 0.2 * Math.sin(3 * p3)) * 0.29;
      const alpha = mode === "cello" ? 0.16 : 0.22;
      lp = lp + alpha * (raw - lp);
      s = lp;
    } else if (mode === "bell") {
      // Shimmering FM glockenspiel/chime
      const mod = Math.sin(ph * 2.756) * 1.15 * Math.exp(-t * 6.5);
      s = Math.sin(ph + mod) * 0.68 + Math.sin(ph * 2.0) * 0.20 * Math.exp(-t * 3.5) + Math.sin(ph * 3.98) * 0.12 * Math.exp(-t * 8.0);
    } else if (mode === "piano") {
      const b = Math.exp(-t * 4.5);
      s = Math.sin(ph) * 0.54 + Math.sin(ph * 2) * 0.28 * (0.3 + 0.7 * b) +
          Math.sin(ph * 3) * 0.14 * b + Math.sin(ph * 4) * 0.07 * b * b;
    } else if (mode === "organ") {
      const rot = 1 + 0.06 * Math.sin(2 * Math.PI * 5.8 * t);
      s = (Math.sin(ph * 0.5) * 0.28 + Math.sin(ph) * 0.44 + Math.sin(ph * 2) * 0.20 + Math.sin(ph * 3) * 0.08) * rot;
    } else if (mode === "horn") {
      const br = Math.min(1, t * 7);
      const raw = Math.sin(ph) * 0.55 + Math.sin(ph * 2) * (0.34 * br) + Math.sin(ph * 3) * (0.20 * br) + Math.sin(ph * 4) * (0.09 * br);
      lp = lp + 0.20 * (raw - lp);
      s = lp;
    } else if (mode === "oboe") {
      const vib = 1 + 0.004 * Math.sin(2 * Math.PI * 5.5 * t);
      const p = w0 * vib * t;
      s = Math.sin(p) * 0.36 + Math.sin(p * 2) * 0.38 + Math.sin(p * 3) * 0.22 + Math.sin(p * 4) * 0.10;
    } else if (mode === "flute") {
      const vib = 1 + 0.0045 * Math.sin(2 * Math.PI * 5.0 * t);
      const p = w0 * vib * t;
      s = Math.sin(p) * 0.78 + Math.sin(p * 2) * 0.16 + rand() * 0.03 * Math.exp(-t * 12);
    } else if (mode === "bass") {
      const b = Math.exp(-t * 7.5);
      s = Math.sin(ph) * 0.70 + Math.sin(ph * 2) * (0.25 * (0.3 + 0.7 * b)) + Math.sin(ph * 3) * (0.10 * b);
    } else if (mode === "guitar") {
      const raw = Math.sin(ph) * 0.55 + Math.sin(ph * 2) * 0.35 + Math.sin(ph * 3) * 0.22;
      s = Math.tanh(raw * 2.4) * 0.65;
    } else if (mode === "lead") {
      // Warm JRPG square-triangle hybrid
      const vib = 1 + 0.003 * Math.sin(2 * Math.PI * 5.6 * t);
      const p = w0 * vib * t;
      s = Math.sin(p) * 0.58 + Math.sin(p * 3) * 0.22 + Math.sin(p * 5) * 0.09 + Math.sin(p * 2) * 0.12;
    } else {
      // Pad / Atmosphere
      const p2 = w0 * 1.004 * t;
      s = Math.sin(ph) * 0.50 + Math.sin(p2) * 0.35 + Math.sin(ph * 2) * 0.15;
    }

    const v = s * env * amp;
    left[startIdx + i] += v * gl;
    right[startIdx + i] += v * gr;
  }
}

// ---- Render All 16 Original MIDI Tracks ----
const midiFiles = fs.readdirSync(MIDI_DIR).filter((f) => f.endsWith(".mid")).sort((a, b) => parseInt(a) - parseInt(b));
console.log(`Rendering ${midiFiles.length} original MIDI tracks to HD-2D stereo WAV...`);

for (const file of midiFiles) {
  const id = path.basename(file, ".mid");
  const { notes, duration } = parseMidi(path.join(MIDI_DIR, file));
  const tail = id === "3" ? 1.1 : 1.5;
  const totalSamples = Math.ceil((duration + tail) * SAMPLE_RATE);
  const left = new Float32Array(totalSamples);
  const right = new Float32Array(totalSamples);

  for (const n of notes) renderVoice(left, right, n);

  applyStereoReverb(left, right, id === "1" || id === "2" ? 0.16 : 0.24, 0.76);
  masterBuffer(left, right, 0.84);

  // Smooth 15ms fade-in & 250ms fade-out for clean loop boundary
  const fi = Math.min(Math.floor(0.015 * SAMPLE_RATE), totalSamples);
  for (let i = 0; i < fi; i++) {
    const k = i / fi;
    left[i] *= k; right[i] *= k;
  }
  const fo = Math.min(Math.floor(0.25 * SAMPLE_RATE), totalSamples);
  for (let i = 0; i < fo; i++) {
    const k = i / fo;
    left[totalSamples - 1 - i] *= k; right[totalSamples - 1 - i] *= k;
  }

  const outFile = path.join(OUT_DIR, `bgm_${id}.wav`);
  writeStereoWav(outFile, left, right);
  console.log(`  [BGM] bgm_${id}.wav (${(totalSamples / SAMPLE_RATE).toFixed(2)}s, ${notes.length} notes)`);
}

// ---- Synthesize 15 HD-2D JRPG SFX WAVs ----
function makeSfx(name, durSec, fn) {
  const n = Math.ceil(durSec * SAMPLE_RATE);
  const l = new Float32Array(n);
  const r = new Float32Array(n);
  fn(l, r, n);
  masterBuffer(l, r, 0.82);
  writeStereoWav(path.join(OUT_DIR, `${name}.wav`), l, r);
  console.log(`  [SFX] ${name}.wav (${durSec.toFixed(2)}s)`);
}

console.log("Synthesizing 15 HD-2D JRPG SFX WAVs...");

// 1. UI Cursor
makeSfx("sfx_ui_cursor", 0.075, (l, r, n) => {
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const f = 880 + 220 * Math.exp(-t * 45);
    const s = (Math.sin(2 * Math.PI * f * t) * 0.7 + Math.sin(2 * Math.PI * f * 2 * t) * 0.25) * Math.exp(-t * 48);
    l[i] = r[i] = s;
  }
});

// 2. UI Confirm
makeSfx("sfx_ui_confirm", 0.24, (l, r, n) => {
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    let s = Math.sin(2 * Math.PI * 784 * t) * Math.exp(-t * 18) * 0.5;
    if (t >= 0.055) {
      const t2 = t - 0.055;
      s += (Math.sin(2 * Math.PI * 1174.66 * t2) * 0.65 + Math.sin(2 * Math.PI * 1568 * t2) * 0.25) * Math.exp(-t2 * 14);
    }
    l[i] = s * 0.96; r[i] = s * 1.0;
  }
});

// 3. UI Cancel
makeSfx("sfx_ui_cancel", 0.18, (l, r, n) => {
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const f = t < 0.06 ? 520 : 370;
    const s = (Math.sin(2 * Math.PI * f * t) * 0.7 + Math.sin(2 * Math.PI * f * 2 * t) * 0.18) * Math.exp(-t * 19);
    l[i] = r[i] = s;
  }
});

// 4. Dialog Blip
makeSfx("sfx_dialog_blip", 0.045, (l, r, n) => {
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const s = Math.sin(2 * Math.PI * 620 * t) * Math.exp(-t * 75) * 0.65;
    l[i] = r[i] = s;
  }
});

// 5. Footstep (soft stone/grass tap)
makeSfx("sfx_footstep", 0.09, (l, r, n) => {
  let lp = 0;
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const raw = rand();
    lp = lp * 0.82 + raw * 0.18;
    const thud = Math.sin(2 * Math.PI * (120 - 50 * t) * t) * 0.35;
    const s = (lp * 0.8 + thud) * Math.exp(-t * 45);
    l[i] = r[i] = s;
  }
});

// 6. Chest Open / Item Get
makeSfx("sfx_chest_open", 0.72, (l, r, n) => {
  const freqs = [523.25, 659.25, 783.99, 1046.5, 1318.5];
  for (let idx = 0; idx < freqs.length; idx++) {
    const st = Math.floor(idx * 0.065 * SAMPLE_RATE);
    const f = freqs[idx];
    for (let i = st; i < n; i++) {
      const t = (i - st) / SAMPLE_RATE;
      const s = (Math.sin(2 * Math.PI * f * t) * 0.65 + Math.sin(2 * Math.PI * f * 2 * t) * 0.25) * Math.exp(-t * 5.2);
      const pan = (idx - 2) * 0.22;
      l[i] += s * (1 - pan * 0.4);
      r[i] += s * (1 + pan * 0.4);
    }
  }
});

// 7. Battle Encounter
makeSfx("sfx_battle_encounter", 0.68, (l, r, n) => {
  let ph = 0;
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const f = 180 + 720 * Math.pow(t / 0.68, 1.4);
    ph += (2 * Math.PI * f) / SAMPLE_RATE;
    const sweep = Math.sin(ph) * 0.45 + Math.sin(ph * 1.5) * 0.25;
    const whoosh = rand() * 0.35 * Math.sin(Math.PI * Math.min(1, t / 0.68));
    const env = Math.sin(Math.PI * Math.min(1, t / 0.68)) * Math.exp(-t * 1.2);
    l[i] = (sweep + whoosh * 0.8) * env;
    r[i] = (sweep + whoosh * 1.0) * env;
  }
});

// 8. Battle Slash
makeSfx("sfx_battle_slash", 0.28, (l, r, n) => {
  let lp = 0;
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const raw = rand();
    lp = lp * 0.65 + raw * 0.35;
    const whoosh = (raw - lp) * Math.exp(-t * 16) * 0.75;
    const ring = Math.sin(2 * Math.PI * (1450 - 700 * t) * t) * Math.exp(-t * 20) * 0.45;
    l[i] = whoosh + ring * 0.9;
    r[i] = whoosh * 0.92 + ring;
  }
});

// 9. Battle Crit
makeSfx("sfx_battle_crit", 0.45, (l, r, n) => {
  let ph = 0;
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const f = 140 * Math.exp(-t * 14) + 52;
    ph += (2 * Math.PI * f) / SAMPLE_RATE;
    const boom = Math.sin(ph) * Math.exp(-t * 8) * 0.8;
    const flash = (Math.sin(2 * Math.PI * 1760 * t) + Math.sin(2 * Math.PI * 2637 * t) * 0.5) * Math.exp(-t * 12) * 0.45;
    const crack = rand() * Math.exp(-t * 28) * 0.6;
    l[i] = boom + flash + crack;
    r[i] = boom + flash * 0.95 + crack * 0.9;
  }
});

// 10. Battle Hit
makeSfx("sfx_battle_hit", 0.22, (l, r, n) => {
  let ph = 0;
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const f = 160 * Math.exp(-t * 22) + 48;
    ph += (2 * Math.PI * f) / SAMPLE_RATE;
    const thud = Math.sin(ph) * Math.exp(-t * 14) * 0.8;
    const snap = rand() * Math.exp(-t * 36) * 0.5;
    l[i] = r[i] = thud + snap;
  }
});

// 11. Magic Fire
makeSfx("sfx_magic_fire", 0.72, (l, r, n) => {
  let lp1 = 0, lp2 = 0;
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const raw = rand();
    lp1 = lp1 * 0.92 + raw * 0.08;
    lp2 = lp2 * 0.75 + raw * 0.25;
    const crackle = Math.abs(raw) > 0.94 ? raw * 0.6 : 0;
    const env = Math.min(1, t * 14) * Math.exp(-t * 3.4);
    l[i] = (lp1 * 1.4 + lp2 * 0.5 + crackle) * env;
    r[i] = (lp1 * 1.3 + lp2 * 0.6 + crackle * 0.8) * env;
  }
});

// 12. Magic Wind
makeSfx("sfx_magic_wind", 0.75, (l, r, n) => {
  let y1 = 0, y2 = 0;
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const fc = 320 + 680 * Math.sin(Math.PI * t / 0.75);
    const f = 2 * Math.sin((Math.PI * fc) / SAMPLE_RATE);
    const x = rand();
    y1 += f * (x - y2 - 0.18 * y1);
    y2 += f * y1;
    const env = Math.sin(Math.PI * Math.min(1, t / 0.75));
    const shimmer = Math.sin(2 * Math.PI * (fc * 1.5) * t) * 0.08;
    l[i] = (y1 * 0.5 + shimmer) * env;
    r[i] = (y1 * 0.5 - shimmer) * env;
  }
});

// 13. Magic Thunder
makeSfx("sfx_magic_thunder", 0.82, (l, r, n) => {
  let lp = 0;
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const raw = rand();
    lp = lp * 0.96 + raw * 0.04;
    const zap = (Math.sin(2 * Math.PI * (900 + 2100 * Math.random()) * t) * 0.35 + raw * 0.6) * Math.exp(-t * 22);
    const rumble = lp * 2.4 * Math.exp(-Math.max(0, t - 0.04) * 3.2);
    l[i] = zap + rumble;
    r[i] = zap * 0.9 + rumble * 1.05;
  }
});

// 14. Magic Explode
makeSfx("sfx_magic_explode", 0.88, (l, r, n) => {
  let lp = 0;
  let ph = 0;
  for (let i = 0; i < n; i++) {
    const t = i / SAMPLE_RATE;
    const f = 95 * Math.exp(-t * 6) + 32;
    ph += (2 * Math.PI * f) / SAMPLE_RATE;
    const sub = Math.sin(ph) * Math.exp(-t * 4.5) * 0.9;
    const raw = rand();
    lp = lp * 0.93 + raw * 0.07;
    const blast = (lp * 2.2 + raw * 0.35 * Math.exp(-t * 14)) * Math.exp(-t * 3.2);
    l[i] = sub + blast;
    r[i] = sub + blast * 0.95;
  }
});

// 15. Magic Heal
makeSfx("sfx_magic_heal", 0.85, (l, r, n) => {
  const freqs = [587.33, 739.99, 880.0, 1174.66, 1479.98, 1760.0];
  for (let idx = 0; idx < freqs.length; idx++) {
    const st = Math.floor(idx * 0.07 * SAMPLE_RATE);
    const f = freqs[idx];
    for (let i = st; i < n; i++) {
      const t = (i - st) / SAMPLE_RATE;
      const mod = Math.sin(2 * Math.PI * f * 2 * t) * 0.4 * Math.exp(-t * 6);
      const s = Math.sin(2 * Math.PI * f * t + mod) * Math.exp(-t * 4.2) * 0.45;
      const pan = (idx - 2.5) * 0.2;
      l[i] += s * (1 - pan * 0.35);
      r[i] += s * (1 + pan * 0.35);
    }
  }
  applyStereoReverb(l, r, 0.32, 0.78);
});

console.log("Done! All 31 WAV files written to audio/raw_wav/");
