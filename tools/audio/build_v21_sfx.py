"""
Flagship v21 Frame-Locked SFX Sync for the 3 Upgraded Rhythm Skills:
  1. sfx_vfx_elf_arrow.ogg     -> 0.00s bow snap -> 0.01-0.12s blazing supersonic XIU! -> 0.130s instant pierce!
  2. sfx_vfx_thunder.ogg       -> 0.00-0.37s ominous storm cloud gather + internal brew crackles @ 0.15s & 0.27s
                                  -> 0.38/0.465/0.55/0.635s cascading razor thunderclap strikes!
  3. sfx_vfx_rainbow_nova.ogg  -> 0.00-0.43s astrolabe swell -> 0.44-0.84s 7-pillar rainbow spotlight descent cascade
                                  -> 0.85-0.90s central column dive -> 0.91s colossal cathedral PONG!! slam!
"""
import math, os, random, struct, subprocess, wave
import imageio_ffmpeg

FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
SR = 44100
OUT_DIR = "unity/Assets/Resources/Audio/BattleVfxSfx"
STEM_DIR = "audio/RainbowCastleAudio/AudioSources"
TMP_DIR = "project-hub/screenshots/issue50_final/_sfx_work"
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
            s += overtone * math.sin(phase * 2.0) + overtone * 0.30 * math.sin(phase * 3.0)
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


def add_hall_reverb(L, R, wet=0.22):
    taps = [(0.029, 0.42), (0.047, 0.34), (0.071, 0.26), (0.103, 0.19), (0.149, 0.13)]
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


def save_ogg(name, L, R, soft_drive=1.45, lp_hz=9200):
    L2 = [math.tanh(x * soft_drive) / math.tanh(soft_drive) for x in L]
    R2 = [math.tanh(x * soft_drive) / math.tanh(soft_drive) for x in R]
    fade_n = min(len(L2), int(0.04 * SR))
    for k in range(fade_n):
        f = k / float(fade_n)
        L2[-1 - k] *= f
        R2[-1 - k] *= f
    pk = max(max(abs(x) for x in L2), max(abs(x) for x in R2), 1e-6)
    sc = 0.92 / pk
    wav_path = os.path.join(TMP_DIR, f"{name}.wav")
    ogg_path = os.path.join(OUT_DIR, f"{name}.ogg")
    with wave.open(wav_path, "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        frames = bytearray()
        for a, b in zip(L2, R2):
            ia = max(-32767, min(32767, int(round(a * sc * 32767))))
            ib = max(-32767, min(32767, int(round(b * sc * 32767))))
            frames += struct.pack("<hh", ia, ib)
        wf.writeframes(frames)
    cmd = [FFMPEG, "-y", "-v", "error", "-i", wav_path, "-af", f"lowpass=f={lp_hz}", "-c:a", "libvorbis", "-q:a", "7", ogg_path]
    subprocess.run(cmd, check=True)
    print(f"Saved {ogg_path} ({len(L)/SR:.2f}s, LP={lp_hz}Hz)")


stem_hit = load_stem("sfx_battle_hit.wav", lp_hz=5200)
stem_wind = load_stem("sfx_magic_wind.wav", lp_hz=4800)
stem_thunder = load_stem("sfx_magic_thunder.wav", lp_hz=7200)

# =========================================================================
# 1. sfx_vfx_elf_arrow.ogg (0.68s) — Snappy bowstring twang -> 0.115s supersonic XIU! -> EXACT 0.130s pierce!
# =========================================================================
L, R = make_buf(0.68)
# 0.00-0.04s: Crisp taut bowstring release snap
add_sine_sweep(L, R, 0.00, 0.055, 240, 96, 0.80, lambda u: math.exp(-u * 8.0), pan=0.35, overtone=0.16)
snap = make_noise_svf(0.038, 2800, 1050, 1.4, lambda u: math.exp(-u * 10.0), mode="band", seed=311)
add_mono(L, R, snap, 0.00, 0.96, pan=0.30)

# 0.010-0.125s: Blistering supersonic feathered arrow "XIU!" tearing right -> left across screen
xiu_hi = make_noise_svf(0.118, 4200, 1650, 3.0, lambda u: math.sin(u * math.pi) ** 0.65, mode="band", seed=312)
xiu_air = make_noise_svf(0.118, 2200, 780, 1.3, lambda u: math.sin(u * math.pi), mode="band", seed=313)
add_mono(L, R, xiu_hi, 0.010, 1.24, pan=0.05)
add_mono(L, R, xiu_air, 0.010, 0.84, pan=-0.05)

# 0.130s EXACT IMPACT PEAK: Solid piercing thunk + emerald gale burst (ZERO chime/ding!)
add_sine_sweep(L, R, 0.128, 0.17, 205, 44, 1.56, lambda u: math.exp(-u * 7.2), pan=-0.22, overtone=0.18)
add_mono(L, R, stem_hit[:int(0.24 * SR)], 0.128, 1.48, pan=-0.22)
pierce = make_noise_svf(0.10, 2300, 400, 0.9, lambda u: math.exp(-u * 8.5), mode="low", seed=314)
add_mono(L, R, pierce, 0.130, 1.22, pan=-0.20)
add_mono(L, R, stem_wind[:int(0.30 * SR)], 0.138, 0.64, pan=-0.16, fade_out=0.10)
gale = make_noise_svf(0.26, 1700, 440, 1.5, lambda u: min(1.0, u / 0.12) * math.exp(-u * 4.6), mode="band", seed=315)
add_mono(L, R, gale, 0.138, 0.72, pan=-0.18)

L, R = add_hall_reverb(L, R, wet=0.12)
save_ogg("sfx_vfx_elf_arrow", L, R, soft_drive=1.55, lp_hz=4800)


# =========================================================================
# 2. sfx_vfx_thunder.ogg (2.55s) — 0.00-0.37s Cloud Gather & Internal Brew Flashes -> 0.38s CRACK!
# =========================================================================
L, R = make_buf(2.55)
# Beat 1 (0.00-0.37s): Ominous dark storm cloud rolling in + low pressure rumble
cloud_gather = make_noise_svf(0.38, 180, 460, 1.1, lambda u: (u ** 0.75) * (1.0 - 0.15 * u), mode="low", seed=401)
add_mono(L, R, cloud_gather, 0.00, 0.95, pan=-0.08)
add_sine_sweep(L, R, 0.00, 0.37, 56, 78, 0.55, lambda u: u ** 0.9, pan=0.0, overtone=0.22)

# Beat 2 (0.15s & 0.27s): Two crisp intra-cloud sheet-lightning brew crackles BEFORE bolts slam down!
for k_b, (tb, pan_b, gb) in enumerate([(0.15, -0.28, 0.85), (0.27, 0.22, 1.05)]):
    crackle = make_noise_svf(0.10, 4400, 1450, 1.8, lambda u: math.exp(-u * 7.5), mode="band", seed=405 + k_b)
    add_mono(L, R, crackle, tb, 0.82 * gb, pan=pan_b)
    add_sine_sweep(L, R, tb, 0.14, 118, 48, 0.52 * gb, lambda u: math.exp(-u * 5.0), pan=pan_b)

# Beat 3 (0.38s EXACT!): Cascading razor lightning whip-cracks + chest-slamming thunderclap across enemies!
strikes = [
    (0.380, -0.45, 1.25),
    (0.465, -0.18, 1.32),
    (0.550,  0.14, 1.28),
    (0.635,  0.42, 1.34),
    (0.840, -0.12, 1.22),  # Wave 2 lightning re-strike
    (1.100,  0.05, 1.50),  # Finale super-bolt!
]
for k, (ts, pan, g) in enumerate(strikes):
    whip = make_noise_svf(0.11, 5600, 1150, 0.85, lambda u: math.exp(-u * 8.5), mode="band", seed=420 + k)
    add_mono(L, R, whip, ts, 1.24 * g, pan=pan)
    add_sine_sweep(L, R, ts, 0.34, 162, 30, 1.18 * g, lambda u: math.exp(-u * 4.2), pan=pan, overtone=0.25)
    if k in (0, 2, 5):
        sl = stem_thunder[:int((0.95 if k < 5 else 1.35) * SR)]
        add_mono(L, R, sl, ts, (0.92 if k < 5 else 1.28), pan=pan)
    if k in (1, 3, 5):
        add_mono(L, R, stem_hit[:int(0.22 * SR)], ts, 0.88 * g, pan=pan)

roll = make_noise_svf(1.30, 340, 82, 0.8, lambda u: math.exp(-u * 2.1), mode="low", seed=440)
add_mono(L, R, roll, 1.12, 1.08, pan=0.0)
L, R = add_hall_reverb(L, R, wet=0.24)
save_ogg("sfx_vfx_thunder", L, R, soft_drive=1.60, lp_hz=6800)


# =========================================================================
# 3. sfx_vfx_rainbow_nova.ogg (2.65s) — 3-Beat Rhythm:
#    0.00-0.43s Astrolabe -> 0.44-0.84s 7 Rainbow Pillars Descend First -> 0.91s Central Slam PONG!!
# =========================================================================
L, R = make_buf(2.65)
heal_low = load_stem("sfx_magic_heal.wav", pitch=0.75, lp_hz=4800)
heal_mid = load_stem("sfx_magic_heal.wav", pitch=1.00, lp_hz=6400)
heal_hi  = load_stem("sfx_magic_heal.wav", pitch=1.2599, lp_hz=7200)
heal_oct = load_stem("sfx_magic_heal.wav", pitch=1.4983, lp_hz=7600)
heal_rev = load_stem("sfx_magic_heal.wav", pitch=1.05, reverse=True, lp_hz=6000)
wind_ff  = load_stem("sfx_magic_wind.wav", pitch=1.18, lp_hz=4600, hp_hz=260)
wind_rev = load_stem("sfx_magic_wind.wav", pitch=1.45, reverse=True, lp_hz=5600)
exp_deep  = load_stem("sfx_magic_explode.wav", pitch=0.72, lp_hz=3600)
exp_mid   = load_stem("sfx_magic_explode.wav", pitch=1.04, lp_hz=5600)
thun_crisp = load_stem("sfx_magic_thunder.wav", pitch=1.34, hp_hz=850, lp_hz=7800)

# Beat 1 (0.00-0.44s): Sacred astrolabe unroll swell
add_mono(L, R, heal_rev[:int(0.46 * SR)], 0.02, gain=0.88, pan=-0.16, fade_in=0.10, fade_out=0.05)
add_mono(L, R, heal_low[:int(0.48 * SR)], 0.00, gain=0.72, pan=0.16, fade_in=0.10, fade_out=0.08)
add_sine_sweep(L, R, 0.04, 0.42, 73.4, 110.0, 0.34, lambda u: u ** 1.1, pan=0.0)

# Beat 2 (0.44-0.84s): 7 VIVID RAINBOW SPOTLIGHT PILLARS DESCEND OUTER -> INNER!
pillar_beats = [
    (0.440, -0.58, 392.00, 0.62),  # Outer pair 1
    (0.455,  0.58, 440.00, 0.62),
    (0.485, -0.38, 493.88, 0.68),  # Pair 2
    (0.500,  0.38, 587.33, 0.68),
    (0.530, -0.18, 659.25, 0.74),  # Pair 3
    (0.545,  0.18, 783.99, 0.74),
    (0.575,  0.00, 880.00, 0.82),  # Center pillar lock!
]
for idx_p, (tp, pan_p, fq, gp) in enumerate(pillar_beats):
    sh = make_noise_svf(0.15, 3800, 720, 1.6, lambda u: (u ** 0.25) * math.exp(-u * 4.5), mode="band", seed=850 + idx_p)
    add_mono(L, R, sh, tp, 0.64 * gp, pan=pan_p)
    add_sine_sweep(L, R, tp, 0.26, fq, fq * 0.996, 0.28 * gp, lambda u: min(1.0, u / 0.05) * math.exp(-u * 4.2), pan=pan_p, overtone=0.14)
add_mono(L, R, heal_mid[:int(0.44 * SR)], 0.44, gain=0.84, pan=0.0, fade_in=0.06, fade_out=0.06)
add_mono(L, R, wind_ff[:int(0.42 * SR)], 0.44, gain=0.72, pan=0.0, fade_in=0.05, fade_out=0.05)

# Beat 3A (0.84-0.90s): Central Judgment Spotlight Dive Whoosh!
add_mono(L, R, wind_rev[:int(0.08 * SR)], 0.82, gain=0.95, pan=0.0, fade_in=0.015, fade_out=0.01)
sky_dive = make_noise_svf(0.085, 5800, 420, 1.4, lambda u: (u ** 0.35), mode="band", seed=862)
add_mono(L, R, sky_dive, 0.835, gain=1.48, pan=0.0)
add_sine_sweep(L, R, 0.84, 0.075, 1480, 185, 0.64, lambda u: (u ** 0.5), pan=0.0)

# Beat 3B (0.91s EXACT): COLOSSAL HEAVENLY SLAM ("PONG!!") + RADIANT PRISM BURST!
add_sine_sweep(L, R, 0.908, 0.72, 168, 28, 2.28, lambda u: (u ** 0.03) * math.exp(-u * 2.8), pan=0.0)
add_sine_sweep(L, R, 0.910, 0.55, 220, 218, 0.74, lambda u: math.exp(-u * 5.2), pan=-0.12)
add_sine_sweep(L, R, 0.910, 0.48, 330, 328, 0.54, lambda u: math.exp(-u * 5.8), pan=0.12)
add_mono(L, R, exp_deep[:int(1.25 * SR)], 0.908, gain=1.78, pan=-0.08, fade_out=0.28)
add_mono(L, R, exp_mid[:int(1.05 * SR)], 0.912, gain=1.35, pan=0.08, fade_out=0.24)
add_mono(L, R, thun_crisp[:int(0.90 * SR)], 0.914, gain=1.12, pan=0.0, fade_out=0.28)
slam_air = make_noise_svf(0.28, 6800, 320, 1.0, lambda u: math.exp(-u * 4.8), mode="band", seed=870)
add_mono(L, R, slam_air, 0.910, gain=1.48, pan=0.0)

# Lush stereo rainbow bloom tail
add_mono(L, R, heal_low, 0.925, gain=1.08, pan=-0.35, fade_in=0.02, fade_out=0.30)
add_mono(L, R, heal_mid, 0.930, gain=0.98, pan=0.35, fade_in=0.02, fade_out=0.30)
add_mono(L, R, heal_hi,  0.945, gain=0.82, pan=-0.22, fade_in=0.04, fade_out=0.32)
add_mono(L, R, heal_oct, 0.960, gain=0.66, pan=0.22, fade_in=0.05, fade_out=0.35)
shimmer = make_noise_svf(1.20, 3800, 1400, 1.8, lambda u: min(1.0, u / 0.08) * math.exp(-u * 2.6), mode="band", seed=880)
add_mono(L, R, shimmer, 0.95, gain=0.62, pan=0.0)

L, R = add_hall_reverb(L, R, wet=0.26)
save_ogg("sfx_vfx_rainbow_nova", L, R, soft_drive=1.40, lp_hz=9200)
print("ALL 3 v21 RHYTHM SFX REMASTERED SUCCESSFULLY!")
