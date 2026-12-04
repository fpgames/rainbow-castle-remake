/* Lightweight pure-JS Standard MIDI File (SMF) parser & WebAudio synth */
(function (global) {
  'use strict';

  function readVarLen(view, state) {
    let value = 0;
    while (state.pos < view.byteLength) {
      const b = view.getUint8(state.pos++);
      value = (value << 7) | (b & 0x7f);
      if ((b & 0x80) === 0) break;
    }
    return value;
  }

  function parseMidi(buffer) {
    const view = new DataView(buffer);
    if (view.byteLength < 14) throw new Error('MIDI 文件过短');
    const headerId = String.fromCharCode(
      view.getUint8(0), view.getUint8(1), view.getUint8(2), view.getUint8(3)
    );
    if (headerId !== 'MThd') throw new Error('非标准 MIDI 文件');

    const headerLen = view.getUint32(4);
    const trackCount = view.getUint16(10);
    const division = view.getUint16(12);
    const ticksPerBeat = division & 0x7fff || 480;

    let pos = 8 + headerLen;
    const rawEvents = [];

    for (let t = 0; t < trackCount && pos + 8 <= view.byteLength; t++) {
      const chunkId = String.fromCharCode(
        view.getUint8(pos), view.getUint8(pos + 1), view.getUint8(pos + 2), view.getUint8(pos + 3)
      );
      const chunkLen = view.getUint32(pos + 4);
      pos += 8;
      const trackEnd = Math.min(view.byteLength, pos + chunkLen);
      if (chunkId !== 'MTrk') {
        pos = trackEnd;
        continue;
      }

      const st = { pos };
      let absTick = 0;
      let runningStatus = 0;

      while (st.pos < trackEnd) {
        const delta = readVarLen(view, st);
        absTick += delta;
        if (st.pos >= trackEnd) break;
        let status = view.getUint8(st.pos);
        if (status < 0x80) {
          status = runningStatus;
        } else {
          st.pos++;
          if (status < 0xf0) runningStatus = status;
        }

        if (status === 0xff) {
          const metaType = view.getUint8(st.pos++);
          const len = readVarLen(view, st);
          if (metaType === 0x51 && len === 3 && st.pos + 3 <= trackEnd) {
            const usPerBeat =
              (view.getUint8(st.pos) << 16) |
              (view.getUint8(st.pos + 1) << 8) |
              view.getUint8(st.pos + 2);
            rawEvents.push({ tick: absTick, type: 'tempo', usPerBeat });
          }
          st.pos += len;
        } else if (status === 0xf0 || status === 0xf7) {
          const len = readVarLen(view, st);
          st.pos += len;
        } else {
          const cmd = status & 0xf0;
          const ch = status & 0x0f;
          if (cmd === 0x90 || cmd === 0x80) {
            const note = view.getUint8(st.pos++);
            const vel = view.getUint8(st.pos++);
            rawEvents.push({
              tick: absTick,
              type: (cmd === 0x90 && vel > 0) ? 'on' : 'off',
              ch,
              note,
              vel,
              track: t,
            });
          } else if (cmd === 0xc0 || cmd === 0xd0) {
            st.pos += 1;
          } else if (cmd === 0xa0 || cmd === 0xb0 || cmd === 0xe0) {
            st.pos += 2;
          } else {
            break;
          }
        }
      }
      pos = trackEnd;
    }

    rawEvents.sort((a, b) => a.tick - b.tick);

    // Convert ticks to seconds and pair note-on / note-off
    let tempo = 500000; // 120 BPM default
    let lastTick = 0;
    let curSec = 0;
    const active = new Map();
    const notes = [];

    for (const ev of rawEvents) {
      const dt = ev.tick - lastTick;
      if (dt > 0) {
        curSec += (dt * tempo) / (ticksPerBeat * 1000000);
        lastTick = ev.tick;
      }
      if (ev.type === 'tempo') {
        tempo = ev.usPerBeat;
      } else if (ev.type === 'on') {
        const key = `${ev.ch}:${ev.note}`;
        active.set(key, { start: curSec, note: ev.note, vel: ev.vel, ch: ev.ch, track: ev.track });
      } else if (ev.type === 'off') {
        const key = `${ev.ch}:${ev.note}`;
        const open = active.get(key);
        if (open) {
          notes.push({
            start: open.start,
            dur: Math.max(0.05, Math.min(3.0, curSec - open.start)),
            note: open.note,
            vel: open.vel,
            ch: open.ch,
          });
          active.delete(key);
        }
      }
    }
    for (const open of active.values()) {
      notes.push({ start: open.start, dur: 0.35, note: open.note, vel: open.vel, ch: open.ch });
    }

    const duration = notes.reduce((mx, n) => Math.max(mx, n.start + n.dur), 0);
    return { notes, duration, trackCount };
  }

  function midiToFreq(note) {
    return 440 * Math.pow(2, (note - 69) / 12);
  }

  class MidiPlayer {
    constructor() {
      this.ctx = null;
      this.timer = null;
      this.activeNodes = [];
      this.playingUrl = null;
      this.onStateChange = null;
      this.startTime = 0;
      this.duration = 0;
    }

    stop() {
      if (this.timer) {
        clearInterval(this.timer);
        this.timer = null;
      }
      for (const n of this.activeNodes) {
        try { n.stop(); } catch (e) {}
        try { n.disconnect(); } catch (e) {}
      }
      this.activeNodes = [];
      this.playingUrl = null;
      if (this.onStateChange) this.onStateChange({ playing: false, url: null, progress: 0, duration: 0 });
    }

    async play(url) {
      if (this.playingUrl === url) {
        this.stop();
        return;
      }
      this.stop();

      const res = await fetch(url);
      if (!res.ok) throw new Error(`无法加载音频 ${url}`);
      const buf = await res.arrayBuffer();
      const parsed = parseMidi(buf);

      const AudioCtx = global.AudioContext || global.webkitAudioContext;
      if (!this.ctx) this.ctx = new AudioCtx();
      if (this.ctx.state === 'suspended') await this.ctx.resume();

      const master = this.ctx.createGain();
      master.gain.value = 0.22;
      master.connect(this.ctx.destination);

      const base = this.ctx.currentTime + 0.06;
      const waves = ['triangle', 'square', 'sawtooth', 'sine'];

      for (const n of parsed.notes) {
        if (n.ch === 9) continue; // skip percussion channel for clean melody synth
        const osc = this.ctx.createOscillator();
        const gain = this.ctx.createGain();
        osc.type = waves[n.ch % waves.length];
        osc.frequency.setValueAtTime(midiToFreq(n.note), base + n.start);

        const amp = Math.max(0.04, Math.min(0.32, (n.vel / 127) * 0.25));
        const t0 = base + n.start;
        const t1 = t0 + n.dur;
        gain.gain.setValueAtTime(0.0001, t0);
        gain.gain.linearRampToValueAtTime(amp, t0 + 0.015);
        gain.gain.exponentialRampToValueAtTime(Math.max(0.001, amp * 0.45), t1);
        gain.gain.linearRampToValueAtTime(0.0001, t1 + 0.04);

        osc.connect(gain);
        gain.connect(master);
        osc.start(t0);
        osc.stop(t1 + 0.05);
        this.activeNodes.push(osc);
      }

      this.playingUrl = url;
      this.startTime = this.ctx.currentTime;
      this.duration = parsed.duration;

      if (this.onStateChange) {
        this.onStateChange({ playing: true, url, progress: 0, duration: parsed.duration });
      }
      this.timer = setInterval(() => {
        if (!this.ctx || !this.playingUrl) return;
        const elapsed = this.ctx.currentTime - this.startTime;
        if (elapsed >= this.duration + 0.2) {
          this.stop();
          return;
        }
        if (this.onStateChange) {
          this.onStateChange({
            playing: true,
            url: this.playingUrl,
            progress: Math.min(1, elapsed / Math.max(0.1, this.duration)),
            elapsed,
            duration: this.duration,
          });
        }
      }, 150);
    }
  }

  global.RCMidiPlayer = new MidiPlayer();
})(window);
