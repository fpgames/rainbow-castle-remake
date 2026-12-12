"""
Batch A (Fire Lv1-3 & Explosion Lv1-3) Frame-Locked Cinema SFX Builder.
Uses authentic Rainbow Castle battle stems + acoustic sub-bass punch, directional whooshes,
vacuum implosion suction, and crackling debris tails (ZERO cheap metallic 'ding' tones!).

Exact HitTime sync with HD2DBattleVfxSystem.BatchAFireExplosion.cs & skill_presentations.json:
  1. sfx_vfx_fire_ball.ogg      (0.98s) -> 0.00-0.21s swift comet whoosh -> 0.22s crisp fire pop
  2. sfx_vfx_fire_ring.ogg      (1.26s) -> 0.00-0.27s swirling stereo flame ring -> 0.28s encircling roar
  3. sfx_vfx_fire_pillar.ogg    (1.48s) -> 0.00-0.27s magma ground fissure -> 0.30s colossal rising fire pillar eruption
  4. sfx_vfx_explosion_lv1.ogg  (1.06s) -> 0.00-0.20s tight kinetic zip -> 0.22s sharp concussive double-ring snap-boom
  5. sfx_vfx_explosion.ogg      (1.34s) -> 0.00-0.26s pressure swell -> 0.28s forceful shock-boom + rock scatter
  6. sfx_vfx_mega_explosion.ogg (1.80s) -> 0.00-0.29s vacuum implosion suck-in -> 0.30-0.33s pressure silence -> 0.34s KA-BOOM!!
"""
import math, os, random, struct, subprocess, wave
import imageio_ffmpeg

FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
SR = 44100
OUT_DIR = "unity/Assets/Resources/Audio/BattleVfxSfx"
STEM_DIR = "audio/RainbowCastleAudio/AudioSources"
TMP_DIR = "project-hub/vfx_prod/batch_a_raw/_sfx_work"
os.makedirs(TMP_DIR, exist_ok=True)
os.makedirs(OUT_DIR, exist_ok=True)


def load_stem(fname, pitch=1.0, lp_hz=None, hp_hz=None, reverse=False, max_sec=None):
    path = os.path.join(STEM_DIR, fname)
    af = []
    if abs(pitch - 1.0) > 1e-4:
        af.append(f"asetrate={int(round(SR * pitch))},aresample={SR}")
    if hp_hz:
        af.append(f"highpass=f={hp_hz}")
    if lp_hz:
        af.append(f"lowpass=f={lp_hz}")
    if reverse:
        af.append("areverse")
    cmd = [FFMPEG, "-y", "-v", "error", "-i", path]
    if af:
        cmd += ["-af", ",".join(af)]
    cmd += ["-ac", "1", "-ar", str(SR)]
    if max_sec:
        cmd += ["-t", f"{max_sec:.3f}"]
    cmd += ["-f", "s16le", "-"]
    p = subprocess.run(cmd, capture_output=True)
    assert p.returncode == 0, p.stderr.decode("utf-8", "ignore")
    n = len(p.stdout) // 2
    return [x / 32768.0 for x in struct.unpack(f"<{n}h", p.stdout)]


def make_buf(dur):
    n = int(round(dur * SR))
    return [0.0] * n, [0.0] * n


def add_mono(L, R, sig, t0, gain=1.0, pan=0.0, fade_in=0.0, fade_out=0.0):
    i0 = int(round(t0 * SR))
    gL = gain * math.cos((pan + 1.0) * math.pi * 0.25)
    gR = gain * math.sin((pan + 1.0) * math.pi * 0.25)
    n = len(L)
    m = len(sig)
    fi = int(round(fade_in * SR))
    fo = int(round(fade_out * SR))
    for k, s in enumerate(sig):
        idx = i0 + k
        if 0 <= idx < n:
            env = 1.0
            if fi > 0 and k < fi:
                env *= k / float(fi)
            if fo > 0 and k > m - fo:
                env *= max(0.0, (m - k) / float(fo))
            L[idx] += s * env * gL
            R[idx] += s * env * gR


def add_sine_sweep(L, R, t0, dur, f0, f1, gain, env_fn, pan=0.0, overtone=0.0):
    i0 = int(round(t0 * SR))
    ns = int(round(dur * SR))
    n = len(L)
    gL = gain * math.cos((pan + 1.0) * math.pi * 0.25)
    gR = gain * math.sin((pan + 1.0) * math.pi * 0.25)
    phase = 0.0
    for k in range(ns):
        idx = i0 + k
        if idx >= n:
            break
        u = k / float(max(1, ns - 1))
        f = f0 * ((f1 / max(1.0, f0)) ** u)
        phase += 2.0 * math.pi * f / SR
        s = math.sin(phase)
        if overtone > 0.0:
            s += overtone * math.sin(phase * 2.0) + overtone * 0.28 * math.sin(phase * 3.0)
        if idx >= 0:
            e = env_fn(u)
            L[idx] += s * e * gL
            R[idx] += s * e * gR


def make_noise_svf(dur, fc_start, fc_end, q, env_fn, mode="band", seed=42):
    rng = random.Random(seed)
    ns = int(round(dur * SR))
    raw = [(rng.random() * 2.0 - 1.0) for _ in range(ns)]
    out = [0.0] * ns
    low = band = 0.0
    for k in range(ns):
        u = k / float(max(1, ns - 1))
        fc = fc_start * ((fc_end / max(20.0, fc_start)) ** u)
        f = min(0.92, 2.0 * math.sin(math.pi * min(fc, SR * 0.40) / SR))
        damp = 1.0 / max(0.5, q)
        high = raw[k] - low - damp * band
        band += f * high
        low += f * band
        val = low if mode == "low" else (high if mode == "high" else band)
        out[k] = val * env_fn(u)
    return out


def add_crackles(L, R, t0, dur, count, gain=0.45, seed=101):
    rng = random.Random(seed)
    for idx in range(count):
        tc = t0 + rng.random() * dur
        pan = rng.uniform(-0.65, 0.65)
        fc = rng.uniform(1400.0, 4600.0)
        pop = make_noise_svf(0.018, fc, fc * 0.45, 2.4, lambda u: math.exp(-u * 9.0), mode="band", seed=seed + idx * 7)
        add_mono(L, R, pop, tc, gain=gain * rng.uniform(0.45, 1.0), pan=pan)


def add_hall_reverb(L, R, wet=0.20):
    taps = [(0.027, 0.40), (0.045, 0.32), (0.069, 0.24), (0.101, 0.17), (0.143, 0.11)]
    n = len(L)
    oL, oR = list(L), list(R)
    for idx_t, (dt, g) in enumerate(taps):
        d = int(dt * SR)
        wg = g * wet
        if idx_t % 2 == 0:
            for i in range(d, n):
                oL[i] += L[i - d] * wg
                oR[i] += R[i - d] * wg * 0.85
        else:
            for i in range(d, n):
                oL[i] += R[i - d] * wg * 0.85
                oR[i] += L[i - d] * wg
    return oL, oR


def save_ogg(name, L, R, soft_drive=1.45, lp_hz=8200, target_peak=0.92):
    n = len(L)
    sL = [math.tanh(x * soft_drive) for x in L]
    sR = [math.tanh(x * soft_drive) for x in R]
    pk = max(max(abs(x) for x in sL), max(abs(x) for x in sR), 1e-6)
    sc = target_peak / pk
    wav_path = os.path.join(TMP_DIR, f"{name}.wav")
    ogg_path = os.path.join(OUT_DIR, f"{name}.ogg")
    with wave.open(wav_path, "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        frames = bytearray(n * 4)
        for i in range(n):
            vL = max(-32767, min(32767, int(sL[i] * sc * 32767)))
            vR = max(-32767, min(32767, int(sR[i] * sc * 32767)))
            struct.pack_into("<hh", frames, i * 4, vL, vR)
        wf.writeframes(frames)
    cmd = [
        FFMPEG, "-y", "-v", "error", "-i", wav_path,
        "-af", f"lowpass=f={lp_hz},highpass=f=28",
        "-c:a", "libvorbis", "-q:a", "6", ogg_path,
    ]
    p = subprocess.run(cmd, capture_output=True)
    assert p.returncode == 0, p.stderr.decode("utf-8", "ignore")
    print(f"Built {ogg_path} ({os.path.getsize(ogg_path)} bytes)")


# Shared source stems
fire_hi   = load_stem("sfx_magic_fire.wav", pitch=1.22, lp_hz=7200)
fire_mid  = load_stem("sfx_magic_fire.wav", pitch=1.00, lp_hz=6400)
fire_low  = load_stem("sfx_magic_fire.wav", pitch=0.76, lp_hz=4800)
fire_rev  = load_stem("sfx_magic_fire.wav", pitch=1.12, reverse=True, lp_hz=5800)
exp_hi    = load_stem("sfx_magic_explode.wav", pitch=1.30, lp_hz=7600)
exp_mid   = load_stem("sfx_magic_explode.wav", pitch=1.00, lp_hz=6000)
exp_deep  = load_stem("sfx_magic_explode.wav", pitch=0.68, lp_hz=3800)
exp_rev   = load_stem("sfx_magic_explode.wav", pitch=0.92, reverse=True, lp_hz=4400)
wind_hi   = load_stem("sfx_magic_wind.wav", pitch=1.35, hp_hz=240, lp_hz=6200)
wind_mid  = load_stem("sfx_magic_wind.wav", pitch=1.02, hp_hz=180, lp_hz=5200)
wind_rev  = load_stem("sfx_magic_wind.wav", pitch=1.25, reverse=True, lp_hz=5600)
hit_punch = load_stem("sfx_battle_hit.wav", pitch=0.92, lp_hz=5400)

# 1. sfx_vfx_fire_ball.ogg (0.82s, Hit=0.20s, peak=0.66): nimble Lv1 fireball zip -> compact snappy flame pop
L, R = make_buf(0.82)
whoosh = make_noise_svf(0.21, 950, 3400, 1.6, lambda u: (u ** 0.45) * math.exp(-max(0.0, u - 0.72) * 8.0), mode="band", seed=11)
add_mono(L, R, whoosh, 0.00, 0.85, pan=0.28)
add_mono(L, R, wind_hi[:int(0.21 * SR)], 0.00, 0.52, pan=0.22, fade_in=0.02, fade_out=0.04)
add_sine_sweep(L, R, 0.198, 0.20, 165, 62, 0.92, lambda u: math.exp(-u * 7.8), pan=-0.10)
add_mono(L, R, fire_hi[:int(0.46 * SR)], 0.196, 1.15, pan=-0.12, fade_out=0.16)
add_mono(L, R, hit_punch[:int(0.14 * SR)], 0.198, 0.68, pan=-0.10)
pop_air = make_noise_svf(0.20, 4400, 720, 1.1, lambda u: math.exp(-u * 7.6), mode="band", seed=12)
add_mono(L, R, pop_air, 0.198, 0.85, pan=-0.12)
add_crackles(L, R, 0.24, 0.42, count=10, gain=0.34, seed=13)
L, R = add_hall_reverb(L, R, wet=0.14)
save_ogg("sfx_vfx_fire_ball", L, R, soft_drive=1.32, lp_hz=8000, target_peak=0.66)

# 2. sfx_vfx_fire_ring.ogg (1.16s, Hit=0.26s, peak=0.80): circling stereo fire vortex -> richer Lv2 flame ring roar
L, R = make_buf(1.16)
sw1 = make_noise_svf(0.30, 620, 2400, 1.6, lambda u: math.sin(u * math.pi), mode="band", seed=21)
sw2 = make_noise_svf(0.34, 1800, 740, 1.5, lambda u: math.sin(u * math.pi), mode="band", seed=22)
add_mono(L, R, sw1, 0.02, 0.95, pan=-0.45)
add_mono(L, R, sw2, 0.12, 0.95, pan=0.45)
add_mono(L, R, fire_rev[:int(0.28 * SR)], 0.00, 0.85, pan=0.0, fade_in=0.04, fade_out=0.04)
add_sine_sweep(L, R, 0.258, 0.34, 142, 46, 1.30, lambda u: (u ** 0.06) * math.exp(-u * 4.6), pan=0.0)
add_mono(L, R, fire_mid[:int(0.84 * SR)], 0.250, 1.40, pan=-0.22, fade_in=0.02, fade_out=0.22)
add_mono(L, R, fire_hi[:int(0.72 * SR)], 0.270, 1.10, pan=0.24, fade_in=0.02, fade_out=0.22)
sw3 = make_noise_svf(0.52, 2200, 480, 1.2, lambda u: min(1.0, u / 0.12) * math.exp(-u * 2.8), mode="band", seed=23)
add_mono(L, R, sw3, 0.28, 0.85, pan=0.10)
add_crackles(L, R, 0.28, 0.72, count=22, gain=0.42, seed=24)
L, R = add_hall_reverb(L, R, wet=0.19)
save_ogg("sfx_vfx_fire_ring", L, R, soft_drive=1.45, lp_hz=7600, target_peak=0.80)

# 3. sfx_vfx_fire_pillar.ogg (1.38s, Erupt=0.16s / Hit=0.22s, peak=0.92): vent hiss -> towering Lv3 spiral inferno roar
L, R = make_buf(1.38)
rumble = make_noise_svf(0.18, 220, 680, 1.2, lambda u: u ** 0.8, mode="low", seed=31)
add_mono(L, R, rumble, 0.00, 1.05, pan=0.0)
add_mono(L, R, fire_rev[:int(0.18 * SR)], 0.00, 0.90, pan=0.0, fade_in=0.02, fade_out=0.02)
add_sine_sweep(L, R, 0.02, 0.15, 68, 132, 0.62, lambda u: u ** 1.0, pan=0.0)
# 0.16s eruption surge -> 0.22s full towering flame column roar!
add_sine_sweep(L, R, 0.165, 0.62, 168, 34, 1.85, lambda u: (u ** 0.04) * math.exp(-u * 3.0), pan=0.0)
add_mono(L, R, exp_deep[:int(0.78 * SR)], 0.175, 1.32, pan=-0.10, fade_out=0.24)
add_mono(L, R, fire_low[:int(1.12 * SR)], 0.165, 1.56, pan=0.14, fade_out=0.28)
add_mono(L, R, fire_mid[:int(1.02 * SR)], 0.195, 1.28, pan=-0.16, fade_out=0.26)
pillar_jet = make_noise_svf(0.92, 420, 3100, 1.0, lambda u: min(1.0, u / 0.08) * math.exp(-u * 2.1), mode="band", seed=32)
add_mono(L, R, pillar_jet, 0.170, 1.24, pan=0.0)
add_crackles(L, R, 0.24, 0.96, count=36, gain=0.48, seed=33)
L, R = add_hall_reverb(L, R, wet=0.23)
save_ogg("sfx_vfx_fire_pillar", L, R, soft_drive=1.54, lp_hz=7600, target_peak=0.92)

# 4. sfx_vfx_explosion_lv1.ogg (0.90s, pops at 0.06/0.115/0.17s, peak=0.68): snappy crisp Lv1 micro-cascade pop
L, R = make_buf(0.90)
zip_in = make_noise_svf(0.07, 2900, 900, 2.0, lambda u: u ** 1.1, mode="band", seed=41)
add_mono(L, R, zip_in, 0.00, 0.65, pan=0.0)
for idx_k, (tk, pan_k, g_k) in enumerate([(0.058, -0.24, 0.96), (0.115, 0.22, 0.78), (0.172, -0.04, 0.64)]):
    add_sine_sweep(L, R, tk, 0.20, 188, 54, 1.08 * g_k, lambda u: math.exp(-u * 7.8), pan=pan_k)
    add_mono(L, R, exp_hi[:int(0.42 * SR)], tk, 1.02 * g_k, pan=pan_k, fade_out=0.14)
    snap = make_noise_svf(0.11, 5600, 960, 1.1, lambda u: math.exp(-u * 9.0), mode="band", seed=42 + idx_k)
    add_mono(L, R, snap, tk, 0.88 * g_k, pan=pan_k)
add_crackles(L, R, 0.16, 0.50, count=14, gain=0.36, seed=48)
L, R = add_hall_reverb(L, R, wet=0.15)
save_ogg("sfx_vfx_explosion_lv1", L, R, soft_drive=1.38, lp_hz=8200, target_peak=0.68)

# 5. sfx_vfx_explosion.ogg (1.28s, booms at 0.08/0.165/0.25s, peak=0.84): heavy Lv2 rolling blast + rock scatter
L, R = make_buf(1.28)
add_mono(L, R, exp_rev[:int(0.10 * SR)], 0.00, 0.82, pan=0.0, fade_in=0.02, fade_out=0.02)
for idx_b, (tb, pan_b, gb) in enumerate([(0.080, -0.22, 1.0), (0.165, 0.24, 0.88), (0.250, 0.0, 0.78)]):
    add_sine_sweep(L, R, tb, 0.46, 162, 36, 1.55 * gb, lambda u: (u ** 0.03) * math.exp(-u * 4.0), pan=pan_b)
    add_mono(L, R, exp_mid[:int(0.76 * SR)], tb, 1.24 * gb, pan=pan_b, fade_out=0.22)
    add_mono(L, R, exp_deep[:int(0.78 * SR)], tb + 0.006, 1.15 * gb, pan=-pan_b * 0.5, fade_out=0.24)
    shock_air = make_noise_svf(0.24, 6000, 440, 0.95, lambda u: math.exp(-u * 5.6), mode="band", seed=51 + idx_b)
    add_mono(L, R, shock_air, tb, 1.05 * gb, pan=pan_b)
add_crackles(L, R, 0.22, 0.86, count=30, gain=0.48, seed=55)
L, R = add_hall_reverb(L, R, wet=0.21)
save_ogg("sfx_vfx_explosion", L, R, soft_drive=1.54, lp_hz=8000, target_peak=0.84)

# 6. sfx_vfx_mega_explosion.ogg (1.82s, Primers=0.04/0.13/0.22s -> 0.32s KA-BOOM!! peak=0.96)
L, R = make_buf(1.82)
for idx_p, (tp, pan_p, gp) in enumerate([(0.04, -0.35, 0.72), (0.13, 0.35, 0.88), (0.22, 0.0, 1.08)]):
    add_sine_sweep(L, R, tp, 0.11, 195 + idx_p * 38, 58, 0.88 * gp, lambda u: math.exp(-u * 9.0), pan=pan_p)
    add_mono(L, R, exp_hi[:int(0.14 * SR)], tp, 0.74 * gp, pan=pan_p, fade_out=0.05)
    pr_snap = make_noise_svf(0.08, 4800, 900, 1.2, lambda u: math.exp(-u * 10.0), mode="band", seed=61 + idx_p)
    add_mono(L, R, pr_snap, tp, 0.68 * gp, pan=pan_p)
# 0.32s COLOSSAL VOLUMETRIC MUSHROOM CLOUD DETONATION!!
add_sine_sweep(L, R, 0.318, 0.92, 178, 24, 2.45, lambda u: (u ** 0.02) * math.exp(-u * 2.4), pan=0.0)
add_sine_sweep(L, R, 0.320, 0.44, 315, 60, 1.08, lambda u: math.exp(-u * 5.0), pan=0.0, overtone=0.22)
add_mono(L, R, exp_deep[:int(1.42 * SR)], 0.318, 1.88, pan=-0.08, fade_out=0.34)
add_mono(L, R, exp_mid[:int(1.26 * SR)], 0.322, 1.58, pan=0.10, fade_out=0.30)
add_mono(L, R, fire_low[:int(1.32 * SR)], 0.332, 1.32, pan=0.0, fade_out=0.32)
mach_crack = make_noise_svf(0.38, 7400, 260, 0.9, lambda u: math.exp(-u * 4.3), mode="band", seed=62)
add_mono(L, R, mach_crack, 0.320, 1.62, pan=0.0)
aftershock = make_noise_svf(1.20, 290, 64, 0.8, lambda u: min(1.0, u / 0.06) * math.exp(-u * 1.9), mode="low", seed=63)
add_mono(L, R, aftershock, 0.42, 1.26, pan=0.0)
add_crackles(L, R, 0.40, 1.30, count=46, gain=0.54, seed=64)
L, R = add_hall_reverb(L, R, wet=0.28)
save_ogg("sfx_vfx_mega_explosion", L, R, soft_drive=1.64, lp_hz=8400, target_peak=0.96)
print("ALL 6 BATCH A TIER-CALIBRATED SFX BUILT SUCCESSFULLY!")
