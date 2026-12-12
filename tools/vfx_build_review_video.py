#!/usr/bin/env python
"""把 Batch A 六招的逐帧录屏拼成一条 1080p30 有声验收视频。

用法: python tools/vfx_build_review_video.py <录制目录> <out.mp4> [--sfx-delay-ms 600]
每招的音效按施法前摇对齐（默认特效在第 18 帧 ≈ 0.6s 起爆），BGM 存在时低音量垫底。
"""
import argparse, glob, os, subprocess, sys
import imageio_ffmpeg

SKILLS = [
    ("01_fire_ball", "fire_ball"), ("02_fire_ring", "fire_ring"), ("03_fire_pillar", "fire_pillar"),
    ("04_explosion_lv1", "explosion_lv1"), ("05_explosion", "explosion"), ("06_mega_explosion", "mega_explosion"),
]
SFX_DIR = "unity/Assets/Resources/Audio/BattleVfxSfx"
BGM = "audio/RainbowCastleAudio/AudioSources/bgm_1.wav"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("rec_dir")
    ap.add_argument("out")
    ap.add_argument("--sfx-delay-ms", type=int, default=600)
    ap.add_argument("--hold", type=float, default=0.5)
    a = ap.parse_args()
    ff = imageio_ffmpeg.get_ffmpeg_exe()
    cmd = [ff, "-y", "-hide_banner", "-loglevel", "error"]
    parts, total = [], 0.0
    for i, (folder, key) in enumerate(SKILLS):
        frames = len(glob.glob(os.path.join(a.rec_dir, folder, "f_*.png")))
        if frames == 0:
            sys.exit("missing frames: " + folder)
        dur = frames / 30.0 + a.hold
        total += dur
        cmd += ["-framerate", "30", "-i", os.path.join(a.rec_dir, folder, "f_%04d.png"),
                "-i", os.path.join(SFX_DIR, "sfx_vfx_%s.ogg" % key)]
        parts.append(
            "[%d:v]scale=1920:1080:flags=lanczos,fps=30,tpad=stop_mode=clone:stop_duration=%.2f,format=yuv420p[v%d];"
            "[%d:a]aresample=48000,adelay=%d|%d,apad,atrim=0:%.3f,asetpts=N/SR/TB[a%d];"
            % (2 * i, a.hold, i, 2 * i + 1, a.sfx_delay_ms, a.sfx_delay_ms, dur, i))
    n = len(SKILLS)
    fc = "".join(parts) + "".join("[v%d][a%d]" % (i, i) for i in range(n)) + "concat=n=%d:v=1:a=1[vc][ac]" % n
    amap = "[ac]"
    if os.path.exists(BGM):
        cmd += ["-stream_loop", "-1", "-i", BGM]
        fc += ";[%d:a]aresample=48000,volume=0.22,atrim=0:%.3f[bg];[ac][bg]amix=inputs=2:duration=first:normalize=0[am]" % (2 * n, total)
        amap = "[am]"
    cmd += ["-filter_complex", fc, "-map", "[vc]", "-map", amap, "-c:v", "libx264", "-crf", "17", "-preset", "medium",
            "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", a.out]
    subprocess.check_call(cmd)
    print(a.out, "%.1fs" % total, "%.1f MB" % (os.path.getsize(a.out) / 1e6))


if __name__ == "__main__":
    main()
