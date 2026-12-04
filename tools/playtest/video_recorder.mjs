/**
 * GameView Frame-by-Frame MP4 Video Recorder for Rainbow Castle Playtests
 *
 * Strictly uses frames captured via Unity's `unity command capture game_view` (never desktop recording),
 * and encodes a browser-compatible H.264 MP4 (`yuv420p`, `+faststart`) via `imageio_ffmpeg` or system `ffmpeg`.
 * Maintains exact `step -> videoTimeSec` mapping so the Studio UI can seek directly to any beat or bug!
 */

import { execFile } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { promisify } from "node:util";

const execFileAsync = promisify(execFile);

export class PlaytestVideoRecorder {
  constructor({ framesDir }) {
    this.framesDir = path.resolve(framesDir);
    fs.mkdirSync(this.framesDir, { recursive: true });
    this.frames = [];
    this.stepStartTimeSec = {};
    this.totalDurationSec = 0;
  }

  nextFramePath(tag = "frame") {
    const idx = String(this.frames.length + 1).padStart(4, "0");
    return path.join(this.framesDir, `f_${idx}_${tag}.png`);
  }

  addFrame({ filePath, step, sceneId = 0, mode = "", kind = "beat", durationSec = null }) {
    if (!filePath || !fs.existsSync(filePath)) return null;
    const dur =
      durationSec !== null
        ? durationSec
        : kind === "motion"
          ? 0.28
          : kind === "dialogue"
            ? 0.72
            : 1.1;

    const startSec = Number(this.totalDurationSec.toFixed(2));
    if (step !== undefined && step !== null && this.stepStartTimeSec[step] === undefined) {
      this.stepStartTimeSec[step] = startSec;
    }

    const entry = {
      index: this.frames.length,
      filePath: path.resolve(filePath),
      step,
      sceneId,
      mode,
      kind,
      startSec,
      durationSec: dur,
    };
    this.frames.push(entry);
    this.totalDurationSec += dur;
    return entry;
  }

  getTimeForStep(step) {
    if (this.stepStartTimeSec[step] !== undefined) return this.stepStartTimeSec[step];
    // Find nearest earlier recorded step
    let best = 0;
    for (const [s, t] of Object.entries(this.stepStartTimeSec)) {
      if (Number(s) <= step && t >= best) best = t;
    }
    return best;
  }

  async encodeMp4(outputMp4Path, { fps = 24, width = 1280, height = 720 } = {}) {
    if (this.frames.length === 0) {
      return { ok: false, reason: "no_frames", outputPath: null, durationSec: 0 };
    }

    const absOut = path.resolve(outputMp4Path);
    fs.mkdirSync(path.dirname(absOut), { recursive: true });

    const concatPath = path.join(this.framesDir, "_concat.txt");
    const lines = [];
    for (const f of this.frames) {
      const escaped = f.filePath.replace(/\\/g, "/").replace(/'/g, "'\\''");
      lines.push(`file '${escaped}'`);
      lines.push(`duration ${f.durationSec.toFixed(3)}`);
    }
    // ffmpeg concat demuxer requires repeating the last frame without duration
    const lastEsc = this.frames[this.frames.length - 1].filePath.replace(/\\/g, "/").replace(/'/g, "'\\''");
    lines.push(`file '${lastEsc}'`);
    fs.writeFileSync(concatPath, lines.join("\n") + "\n", "utf8");

    const pyCode = `
import shutil, subprocess, sys
concat_path, out_path, fps, w, h = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4], sys.argv[5]
ffmpeg = shutil.which("ffmpeg")
if not ffmpeg:
    try:
        import imageio_ffmpeg
        ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    except Exception as e:
        sys.stderr.write(f"No ffmpeg available: {e}\\n")
        sys.exit(2)

vf = f"scale={w}:{h}:force_original_aspect_ratio=decrease,pad={w}:{h}:(ow-iw)/2:(oh-ih)/2:color=#111522"
cmd = [
    ffmpeg, "-y",
    "-f", "concat", "-safe", "0", "-i", concat_path,
    "-vf", vf,
    "-r", fps,
    "-c:v", "libx264",
    "-g", "12",
    "-keyint_min", "12",
    "-preset", "veryfast",
    "-crf", "24",
    "-pix_fmt", "yuv420p",
    "-movflags", "+faststart",
    out_path,
]
res = subprocess.run(cmd, capture_output=True, text=True)
if res.returncode != 0:
    sys.stderr.write(res.stderr[-1200:])
    sys.exit(res.returncode)
`;

    try {
      await execFileAsync(
        "python",
        ["-c", pyCode, concatPath, absOut, String(fps), String(width), String(height)],
        { timeout: 120_000 }
      );
      const stat = fs.statSync(absOut);
      return {
        ok: true,
        outputPath: absOut,
        frameCount: this.frames.length,
        durationSec: Number(this.totalDurationSec.toFixed(2)),
        sizeBytes: stat.size,
      };
    } catch (err) {
      return {
        ok: false,
        reason: err.stderr || err.message,
        outputPath: null,
        frameCount: this.frames.length,
        durationSec: Number(this.totalDurationSec.toFixed(2)),
      };
    }
  }
}

/**
 * Utility: build an MP4 retroactively from an existing playtest JSON trace & its captured shots.
 */
export async function buildVideoFromExistingRun(runJsonPath, outputMp4Path) {
  const data = JSON.parse(fs.readFileSync(runJsonPath, "utf8"));
  const trace = data.trace || [];
  const runDir = path.dirname(runJsonPath);
  const recorder = new PlaytestVideoRecorder({
    framesDir: path.join(runDir, `${data.summary.runId}_video_tmp`),
  });

  for (const t of trace) {
    if (t.screenshot && fs.existsSync(t.screenshot)) {
      recorder.addFrame({
        filePath: t.screenshot,
        step: t.step,
        sceneId: t.sceneId,
        mode: t.mode,
        kind: t.mode === "Dialogue" || t.mode === "BlackNarration" ? "dialogue" : "beat",
      });
    }
  }

  const res = await recorder.encodeMp4(outputMp4Path);
  return { ...res, stepStartTimeSec: recorder.stepStartTimeSec };
}
