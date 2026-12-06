/**
 * Unity Editor PlayMode CLI Bridge for Rainbow Castle HD-2D
 *
 * Wraps `unity command rc playtest_observe / playtest_act / playtest_reset`
 * and `unity command capture game_view` (strictly following AGENTS.md: never desktop capture).
 * Provides an Event-Driven Decision Barrier (`actAndWait`) so every playtest action
 * resolves at the next authentic player decision point (or softlock timeout).
 */

import { execFile, spawn } from "node:child_process";
import fs from "node:fs";
import net from "node:net";
import os from "node:os";
import path from "node:path";
import { promisify } from "node:util";

const execFileAsync = promisify(execFile);

function sleep(ms) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

export function findFreePort() {
  return new Promise((resolve, reject) => {
    const srv = net.createServer();
    srv.unref();
    srv.on("error", reject);
    srv.listen(0, "127.0.0.1", () => {
      const addr = srv.address();
      const port = typeof addr === "object" && addr ? addr.port : 0;
      srv.close(() => resolve(port));
    });
  });
}

/**
 * Fast-path PNG header dimension reader (reads bytes 16..24 of IHDR without spawning Python).
 */
export function readPngDimensions(imagePath) {
  try {
    const fd = fs.openSync(imagePath, "r");
    const buf = Buffer.alloc(24);
    const bytesRead = fs.readSync(fd, buf, 0, 24, 0);
    fs.closeSync(fd);
    if (bytesRead < 24) return null;
    // PNG signature: 89 50 4E 47 0D 0A 1A 0A
    if (buf[0] !== 0x89 || buf[1] !== 0x50 || buf[2] !== 0x4e || buf[3] !== 0x47) return null;
    const width = buf.readUInt32BE(16);
    const height = buf.readUInt32BE(20);
    return { width, height };
  } catch {
    return null;
  }
}

/**
 * Parses JSON output from `unity command ... --json` and unwraps the
 * Unity Pipeline CLI v1.0.1 envelope `{ success, command, data: { result: {...} } }`
 * while staying compatible with direct/flat JSON payloads.
 */
export function unwrapUnityCommandJson(rawStdout) {
  const trimmed = String(rawStdout || "").trim();
  const firstBrace = trimmed.indexOf("{");
  const lastBrace = trimmed.lastIndexOf("}");
  if (firstBrace < 0 || lastBrace <= firstBrace) {
    throw new Error(`Unexpected non-JSON Unity CLI output: ${trimmed.slice(0, 400)}`);
  }
  const parsed = JSON.parse(trimmed.slice(firstBrace, lastBrace + 1));
  if (
    parsed &&
    typeof parsed === "object" &&
    parsed.data &&
    typeof parsed.data === "object" &&
    parsed.data.result &&
    typeof parsed.data.result === "object"
  ) {
    return parsed.data.result;
  }
  return parsed;
}

export class UnityPlaytestBridge {
  constructor(options = {}) {
    this.repoRoot = options.repoRoot ?? process.cwd();
    this.unityProjectPath = options.unityProjectPath ?? path.resolve(this.repoRoot, "unity");
    this.unityBin = options.unityBin ?? "unity";
    this.commandTimeoutMs = options.commandTimeoutMs ?? 30_000;
  }

  async _runUnity(args, { parseJson = true, timeoutMs = this.commandTimeoutMs } = {}) {
    const fullArgs = parseJson ? ["command", ...args, "--json"] : ["command", ...args];
    const env = { ...process.env, UNITY_PROJECT_PATH: this.unityProjectPath };
    const { stdout, stderr } = await execFileAsync(this.unityBin, fullArgs, {
      cwd: this.repoRoot,
      env,
      timeout: timeoutMs,
      maxBuffer: 10 * 1024 * 1024,
    });
    const trimmed = String(stdout || "").trim();
    if (!parseJson) return { stdout: trimmed, stderr: String(stderr || "").trim() };
    return unwrapUnityCommandJson(trimmed);
  }

  async observe(includeTargets = true) {
    const args = ["rc", "playtest_observe"];
    if (!includeTargets) args.push("--include-targets", "false");
    return this._runUnity(args, { parseJson: true });
  }

  async ensurePlayMode({ bootTimeoutMs = 35_000 } = {}) {
    let obs = await this.observe(false);
    if (obs.playing && obs.mode !== "Booting") return obs;

    if (!obs.playing) {
      await this._runUnity(["editor.playmode", "start"], { parseJson: false, timeoutMs: 30_000 });
    }

    const deadline = Date.now() + bootTimeoutMs;
    while (Date.now() < deadline) {
      await sleep(500);
      try {
        obs = await this.observe(false);
        if (obs.playing && obs.mode !== "Booting" && obs.mode !== "NotPlaying") {
          return obs;
        }
      } catch {
        // Editor domain reload / PlayMode entry transition
      }
    }
    throw new Error("Timed out waiting for Unity PlayMode bootstrap to initialize.");
  }

  async stopPlayMode() {
    try {
      await this._runUnity(["editor.playmode", "stop"], { parseJson: false, timeoutMs: 20_000 });
    } catch {
      // Ignore if already stopped
    }
  }

  async reset(startMode = "title") {
    return this._runUnity(["rc", "playtest_reset", "--start-mode", String(startMode)], { parseJson: true });
  }

  async act(action, params = {}) {
    const args = ["rc", "playtest_act", "--action", String(action)];
    if (params.id !== undefined && params.id !== null) args.push("--id", String(params.id));
    if (params.x !== undefined && params.x !== null) args.push("--x", String(params.x));
    if (params.y !== undefined && params.y !== null) args.push("--y", String(params.y));
    if (params.index !== undefined && params.index !== null) args.push("--index", String(params.index));
    if (params.slot !== undefined && params.slot !== null) args.push("--slot", String(params.slot));
    if (params.target !== undefined && params.target !== null) args.push("--target", String(params.target));
    if (params.sprint !== undefined && params.sprint !== null) args.push("--sprint", params.sprint ? "true" : "false");
    return this._runUnity(args, { parseJson: true });
  }

  /**
   * Event-Driven Decision Barrier:
   * Issues an authentic player action, then waits until Unity finishes walking or battle animation
   * and arrives at the next stable decision point (agentStatus === "idle" && mode !== "Busy").
   */
  async actAndWait(
    action,
    params = {},
    { timeoutMs = 28_000, pollMs = 260, includeTargets = true, onMotionTick = null, motionFrameIntervalMs = 450 } = {}
  ) {
    const actRes = await this.act(action, params);
    if (!actRes.ok) {
      const obs = await this.observe(includeTargets);
      return { actRes, obs, timedOut: false };
    }

    const deadline = Date.now() + timeoutMs;
    const isAnimated = action.startsWith("walk_") || action.startsWith("battle_");
    await sleep(isAnimated ? 260 : 120);

    let lastMotionCaptureAt = 0;
    while (Date.now() < deadline) {
      const obs = await this.observe(false);
      if (obs.agentStatus === "idle" && obs.mode !== "Busy" && obs.mode !== "Booting") {
        const finalObs = includeTargets && obs.mode === "Explore" ? await this.observe(true) : obs;
        return { actRes, obs: finalObs, timedOut: false };
      }
      if (onMotionTick && (isAnimated || obs.mode === "Busy") && Date.now() - lastMotionCaptureAt >= motionFrameIntervalMs) {
        lastMotionCaptureAt = Date.now();
        try {
          await onMotionTick(obs);
        } catch {
          // Non-fatal frame drop during motion capture
        }
      }
      await sleep(pollMs);
    }

    const timeoutObs = await this.observe(includeTargets);
    return { actRes, obs: timeoutObs, timedOut: true };
  }

  /**
   * Capture Unity GameView PNG strictly via `unity command capture game_view` (never desktop screenshot),
   * then ensure image dimensions fit TypeSafe Jev's 280..1568px requirement (default 1280x720 baseline JPEG/PNG).
   */
  async captureGameView(outputAbsPath, { maxDim = 1280 } = {}) {
    const absPath = path.resolve(outputAbsPath);
    fs.mkdirSync(path.dirname(absPath), { recursive: true });
    await this._runUnity(["capture", "game_view", "--output-path", absPath], {
      parseJson: false,
      timeoutMs: 20_000,
    });
    if (!fs.existsSync(absPath)) {
      throw new Error(`GameView capture did not produce file: ${absPath}`);
    }
    await normalizeImageForJev(absPath, maxDim);
    return absPath;
  }
}

/**
 * Isolated Standalone Playtest Player (.exe) HTTP Bridge:
 * Connects directly to HD2DPlaytestHttpServer on 127.0.0.1:<port> (2~30ms latency,
 * 100% isolated from main Unity Editor, zero desktop capture, automatic process lifecycle).
 */
export class HttpPlaytestBridge {
  constructor(options = {}) {
    this.repoRoot = options.repoRoot ?? process.cwd();
    this.endpoint = options.endpoint ? String(options.endpoint).replace(/\/+$/, "") : null;
    this.exePath = options.exePath ? path.resolve(this.repoRoot, options.exePath) : null;
    this.saveDir = options.saveDir ? path.resolve(this.repoRoot, options.saveDir) : null;
    this.timeScale = options.timeScale ?? 1.0;
    this.width = options.width ?? 1280;
    this.height = options.height ?? 720;
    this.requestTimeoutMs = options.requestTimeoutMs ?? 25_000;
    this._child = null;
    this._ownsProcess = false;
  }

  get ownsProcess() {
    return this._ownsProcess;
  }

  async _fetchJson(urlPath, { method = "GET", body = null, timeoutMs = this.requestTimeoutMs } = {}) {
    if (!this.endpoint) throw new Error("HttpPlaytestBridge has no endpoint configured.");
    let lastErr;
    for (let attempt = 0; attempt < 3; attempt++) {
      const controller = new AbortController();
      const timer = setTimeout(() => controller.abort(), timeoutMs);
      try {
        const init = {
          method,
          signal: controller.signal,
          headers: {},
        };
        if (body !== null) {
          init.headers["Content-Type"] = "application/json";
          init.body = JSON.stringify(body);
        }
        const res = await fetch(`${this.endpoint}${urlPath}`, init);
        const text = await res.text();
        let json;
        try {
          json = text ? JSON.parse(text) : {};
        } catch {
          throw new Error(`Non-JSON response (${res.status}) from ${urlPath}: ${text.slice(0, 240)}`);
        }
        if (!res.ok && json.ok === undefined) {
          throw new Error(`HTTP ${res.status} from ${urlPath}: ${json.error || text.slice(0, 240)}`);
        }
        return json;
      } catch (err) {
        lastErr = err;
        if (attempt < 2) await sleep(200 * (attempt + 1));
      } finally {
        clearTimeout(timer);
      }
    }
    throw lastErr;
  }

  async ensurePlayMode({ bootTimeoutMs = 45_000 } = {}) {
    if (!this.endpoint) {
      if (!this.exePath || !fs.existsSync(this.exePath)) {
        throw new Error(`Standalone playtest player executable not found: ${this.exePath || "(unset)"}`);
      }
      const port = await findFreePort();
      const saveDir = this.saveDir || path.join(os.tmpdir(), "rainbow_castle_playtest_saves", `p_${port}`);
      fs.mkdirSync(saveDir, { recursive: true });
      this.saveDir = saveDir;
      this.endpoint = `http://127.0.0.1:${port}`;

      const args = [
        "-screen-fullscreen", "0",
        "-screen-width", String(this.width),
        "-screen-height", String(this.height),
        "--playtest-port", String(port),
        "--playtest-save-dir", saveDir,
        "--playtest-timescale", String(this.timeScale),
      ];
      this._child = spawn(this.exePath, args, {
        cwd: path.dirname(this.exePath),
        stdio: "ignore",
        windowsHide: false,
      });
      this._ownsProcess = true;
      this._child.on("exit", () => {
        this._child = null;
      });
    }

    const deadline = Date.now() + bootTimeoutMs;
    while (Date.now() < deadline) {
      try {
        const obs = await this.observe(false);
        if (obs.playing && obs.mode !== "Booting" && obs.mode !== "NotPlaying") {
          return obs;
        }
      } catch {
        // Player still booting Unity runtime
      }
      await sleep(250);
    }
    throw new Error(`Timed out waiting for Standalone Playtest Player at ${this.endpoint} to initialize.`);
  }

  async observe(includeTargets = true) {
    return this._fetchJson(`/observe?includeTargets=${includeTargets ? 1 : 0}`, { method: "GET" });
  }

  async reset(startMode = "title") {
    return this._fetchJson("/reset", { method: "POST", body: { startMode: String(startMode) } });
  }

  async act(action, params = {}) {
    const body = { action: String(action) };
    if (params.id !== undefined && params.id !== null) body.id = Number(params.id);
    if (params.x !== undefined && params.x !== null) body.x = Number(params.x);
    if (params.y !== undefined && params.y !== null) body.y = Number(params.y);
    if (params.index !== undefined && params.index !== null) body.index = Number(params.index);
    if (params.slot !== undefined && params.slot !== null) body.slot = Number(params.slot);
    if (params.target !== undefined && params.target !== null) body.target = Number(params.target);
    if (params.sprint !== undefined && params.sprint !== null) body.sprint = Boolean(params.sprint);
    return this._fetchJson("/act", { method: "POST", body });
  }

  async actAndWait(
    action,
    params = {},
    { timeoutMs = 28_000, pollMs = 120, includeTargets = true, onMotionTick = null, motionFrameIntervalMs = 360 } = {}
  ) {
    const actRes = await this.act(action, params);
    if (!actRes.ok) {
      const obs = await this.observe(includeTargets);
      return { actRes, obs, timedOut: false };
    }

    const deadline = Date.now() + timeoutMs;
    const isAnimated = action.startsWith("walk_") || action.startsWith("battle_");
    await sleep(isAnimated ? 140 : 70);

    let lastMotionCaptureAt = 0;
    while (Date.now() < deadline) {
      const obs = await this.observe(false);
      if (obs.agentStatus === "idle" && obs.mode !== "Busy" && obs.mode !== "Booting") {
        const finalObs = includeTargets && obs.mode === "Explore" ? await this.observe(true) : obs;
        return { actRes, obs: finalObs, timedOut: false };
      }
      if (onMotionTick && (isAnimated || obs.mode === "Busy") && Date.now() - lastMotionCaptureAt >= motionFrameIntervalMs) {
        lastMotionCaptureAt = Date.now();
        try {
          await onMotionTick(obs);
        } catch {
          // Non-fatal frame drop during motion capture
        }
      }
      await sleep(pollMs);
    }

    const timeoutObs = await this.observe(includeTargets);
    return { actRes, obs: timeoutObs, timedOut: true };
  }

  async captureGameView(outputAbsPath, { maxDim = 1280, superSize = 1 } = {}) {
    const absPath = path.resolve(outputAbsPath);
    fs.mkdirSync(path.dirname(absPath), { recursive: true });
    const res = await this._fetchJson("/capture", {
      method: "POST",
      body: { outputPath: absPath, superSize },
      timeoutMs: 25_000,
    });
    if (!res.ok || !fs.existsSync(absPath)) {
      throw new Error(`HTTP capture failed for ${absPath}: ${res.error || "file missing"}`);
    }
    if (maxDim > 0) {
      await normalizeImageForJev(absPath, maxDim);
    }
    return absPath;
  }

  async startRecording(outputAbsPath, { fps = 60, superSize = 2, crf = 16, codec = "h264_nvenc" } = {}) {
    const absPath = path.resolve(outputAbsPath);
    fs.mkdirSync(path.dirname(absPath), { recursive: true });
    const res = await this._fetchJson("/record_start", {
      method: "POST",
      body: { outputPath: absPath, fps, superSize, crf, codec },
      timeoutMs: 20_000,
    });
    if (!res.ok) {
      throw new Error(`HTTP record_start failed: ${res.error || JSON.stringify(res)}`);
    }
    return res;
  }

  async recordStatus() {
    return this._fetchJson("/record_status", { method: "GET", timeoutMs: 15_000 });
  }

  async stopRecording() {
    const res = await this._fetchJson("/record_stop", {
      method: "POST",
      body: {},
      timeoutMs: 65_000,
    });
    if (!res.ok) {
      throw new Error(`HTTP record_stop failed: ${res.error || JSON.stringify(res)}`);
    }
    return res;
  }

  async stopPlayMode() {
    if (!this._ownsProcess && !this._child) return;
    try {
      await this._fetchJson("/quit", { method: "POST", body: {}, timeoutMs: 3000 });
    } catch {
      // Process may already be shutting down
    }
    if (this._child) {
      const proc = this._child;
      await sleep(1200);
      try {
        if (!proc.killed) proc.kill();
      } catch {
        // Already exited
      }
      this._child = null;
    }
  }
}

export async function normalizeImageForJev(imagePath, maxDim = 1280) {
  const dims = readPngDimensions(imagePath);
  if (dims && Math.max(dims.width, dims.height) <= maxDim && Math.min(dims.width, dims.height) >= 280) {
    return;
  }
  const pyCode = `
import sys
from PIL import Image
p, max_dim = sys.argv[1], int(sys.argv[2])
with Image.open(p) as im:
    im = im.convert("RGB")
    w, h = im.size
    if max(w, h) > max_dim or min(w, h) < 280:
        scale = min(max_dim / max(w, h), 1.0) if max(w, h) > max_dim else max(280 / min(w, h), 1.0)
        nw, nh = max(280, min(1568, int(round(w * scale)))), max(280, min(1568, int(round(h * scale))))
        im = im.resize((nw, nh), Image.Resampling.LANCZOS)
        im.save(p, format="PNG")
`;
  try {
    await execFileAsync("python", ["-c", pyCode, imagePath, String(maxDim)], { timeout: 10_000 });
  } catch {
    // If python/PIL unavailable, leave original Unity PNG intact
  }
}

export async function drawDefectBoxAnnotation(srcImagePath, dstImagePath, boxCoords, label = "Jev Visual Alert") {
  if (!boxCoords) return null;
  const pyCode = `
import sys, json
from PIL import Image, ImageDraw
src, dst, box_json, lbl = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4]
b = json.loads(box_json)
with Image.open(src) as im:
    im = im.convert("RGB")
    w, h = im.size
    x0 = max(0, min(w - 1, int(round(b["left"] * w))))
    y0 = max(0, min(h - 1, int(round(b["top"] * h))))
    x1 = max(x0 + 2, min(w - 1, int(round(b["right"] * w))))
    y1 = max(y0 + 2, min(h - 1, int(round(b["bottom"] * h))))
    draw = ImageDraw.Draw(im)
    for pad in range(4):
        draw.rectangle([max(0, x0 - pad), max(0, y0 - pad), min(w - 1, x1 + pad), min(h - 1, y1 + pad)], outline=(255, 48, 48))
    draw.rectangle([x0, max(0, y0 - 22), min(w - 1, x0 + max(180, len(lbl) * 9)), y0], fill=(200, 24, 24))
    draw.text((x0 + 6, max(0, y0 - 18)), lbl, fill=(255, 255, 255))
    im.save(dst, format="PNG")
`;
  try {
    await execFileAsync("python", ["-c", pyCode, srcImagePath, dstImagePath, JSON.stringify(boxCoords), label], {
      timeout: 10_000,
    });
    return dstImagePath;
  } catch {
    return null;
  }
}
