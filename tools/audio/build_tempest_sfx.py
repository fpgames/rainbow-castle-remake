"""Build wind/lightning cues from the project's own wind and thunder.
Thunder III uses an independent cloud bed and four timed contacts. Requires numpy and imageio-ffmpeg.
"""
from pathlib import Path
import subprocess as sp
import imageio_ffmpeg
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "audio/RainbowCastleAudio/AudioSources"
TARGET = ROOT / "unity/Assets/Resources/Audio/BattleVfxSfx"
RATE = 48000
FF = [imageio_ffmpeg.get_ffmpeg_exe(), "-loglevel", "error", "-y"]


def sample(name):
    raw = sp.check_output([*FF, "-i", SOURCE / f"sfx_magic_{name}.wav",
                           "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"])
    x = np.frombuffer(raw, "<f4")
    return x / np.max(np.abs(x))


def bed(x, t, rate, offset=0):
    return np.interp((rate*t+offset)*RATE, np.arange(len(x)), x, left=0, right=0)


def band(x, low, high):
    freq = np.fft.rfftfreq(len(x), 1 / RATE)
    return np.fft.irfft(np.fft.rfft(x) * (1-np.exp(-(freq/low)**2))
                        * np.exp(-(freq/high)**2), n=len(x))


def shape(t, attack, decay):
    return np.clip(t/attack, 0, 1) * np.exp(-np.maximum(t-attack, 0)/decay)


def stereo(x, pan):
    return np.stack([x * np.sqrt(1-pan), x * np.sqrt(1+pan)], axis=-1)


def save(key, data, gain):
    # Short, decorrelated early reflections. No pitch change to the original game mix.
    dry = data.copy()
    for lag, weight in [(1283, .17), (2197, .12), (4004, .085), (7856, .052)]:
        data[lag:] += dry[:-lag, ::-1]*weight
    data[:120] *= np.linspace(0, 1, 120)[:, None]
    data[-4800:] *= np.linspace(1, 0, 4800)[:, None]
    data = gain*np.tanh(1.28*data/np.max(np.abs(data)))
    out = TARGET / f"sfx_vfx_{key}.ogg"
    sp.run([*FF, "-f", "f32le", "-ar", str(RATE), "-ac", "2", "-i", "-",
            "-c:a", "libvorbis", "-q:a", "7", out], input=data.astype("<f4").tobytes(), check=True)
    print(out.name, 'peak at', round(np.argmax(np.mean(data**2, axis=1))/RATE, 3))


def build_accents(wind, thunder):
    # The presenter fires one clip per contact for the whole formation. Keeping
    # them separate from the air/rumble beds also preserves timing in fast mode.
    t = np.arange(int(RATE*.55)) / RATE
    for name, gain, pitch, side in (("storm_lift", .44, 1.86, 0),
                                    ("storm_turn", .68, 1.54, -.16),
                                    ("storm_finish", .93, 1.24, .10)):
        body = np.sin(2*np.pi*(49*t + 3.1*(1-np.exp(-52*t))))
        gust = band(bed(wind, t, pitch, .59), 390, 7400)
        snap = band(bed(wind, t, 2.23, .42), 90, 3600)
        accent = ((.09+.78*gain)*body*shape(t,.003,.028+.058*gain) + .72*gust*np.exp(-(t/.113)**2)
                  + snap*shape(t,.001,.046))
        save(name, stereo(accent, side), gain)
    build_thunder_accents(thunder)


def build_thunder_accents(thunder):
    # Keep the cloud bed free of strikes: only the four contact callbacks can clap.
    rng = np.random.default_rng(4914)

    def unit(x):
        return x / max(np.sqrt(np.mean(x*x)), 1e-8)

    def air(t, low, high):
        return unit(band(rng.standard_normal(len(t)), low, high))

    def layer(t, offset, rate, low, high):
        return unit(band(bed(thunder, t, rate, offset), low, high))

    t = np.arange(round(1.80*RATE))/RATE
    clouds = stereo(layer(t, .12, .64, 34, 206), -.09)
    clouds += stereo(air(t, 51, 370), .7)*.47 + stereo(air(t, 43, 274), -.7)*.47
    swell = np.interp(t, [0, .21, .56, .75, .845, 1.11, 1.23, 1.57, 1.69, 1.8],
                      [0, .33, .64, .71, .18, .06, .14, 1, .12, 0])
    save("thunder_roll", np.tanh(clouds*.36)*swell[:, None], .39)

    # Three short, progressively wider cracks. The silence between them matters
    # more than the pitch difference. The last one throws a low echo into the gap.
    for i, (key, rate, pan, offset) in enumerate((
            ("impact", 1.44, -.19, .044), ("left", 1.82, .09, .23), ("right", 1.21, .23, .112))):
        t = np.arange(round((.46 if i == 2 else .27)*RATE))/RATE
        split = layer(t, offset, rate, 720, 8100) + .31*air(t, 1950, 8600)
        body = layer(t, offset+.067, rate, 130, 2240)
        crack = .69*split*shape(t, .001, .016) + body*shape(t, .002, .036)
        crack += .65*air(t, 55, 392)*shape(t-.008, .004, .042)
        sound = stereo(crack, pan)
        sound += stereo(.46*split[::-1]*shape(t-.017, .001, .018), -pan)
        if i == 2:
            sound += stereo(.40*air(t, 52, 421)*shape(t-.046, .019, .108), -.22)
        else:
            sound *= np.exp(-np.maximum(t-.048, 0)/.026)[:, None]
        save("thunder_"+key, np.tanh(sound*.42), (.67, .68, .74)[i])

    # A close thunderclap starts with a sharp, tearing crack. Near portions
    # of the channel reach the listener together. Distant portions arrive
    # later, spread out in stereo and lose high frequencies. Keep the initial
    # low pressure front centred and the 150-700 Hz body audible in mono.
    t = np.arange(round(1.86*RATE))/RATE
    snap = layer(t, .017, 1.5, 830, 7500) + .50*air(t, 1780, 8700)
    impact = snap*shape(t, .001, .024)
    impact += 1.10*layer(t, .082, .94, 135, 1440)*shape(t, .003, .121)
    impact += 1.92*air(t, 38, 146)*shape(t-.004, .009, .157)
    sound = stereo(impact, 0)
    for lag, pan, amp, cutoff in ((.009, -.38, .79, 6100), (.024, .43, .95, 4100),
                                  (.042, -.25, .74, 2700), (.077, .28, .50, 1750)):
        fragment = air(t, 172, cutoff)*shape(t-lag, .001+lag*.047, .028+lag*.55)
        sound += stereo(fragment*amp, pan)

    # Uneven, overlapping reflections merge into a sustained rolling tail.
    # Their attacks are deliberately slow so they never read as further hits.
    for lag, pan, amp, cutoff in ((.035, -.07, .85, 680), (.118, .56, .73, 485),
                                  (.194, -.61, .71, 375), (.327, .18, .62, 298),
                                  (.488, -.37, .50, 249), (.705, .57, .31, 195),
                                  (1.045, -.42, .19, 167)):
        echo = .76*air(t, 39, cutoff) + .44*layer(t, .13+lag*.35, .62, 33, cutoff)
        sound += stereo(echo*.78*amp*shape(t-lag, .019+.081*lag, .156+lag*.40), pan)
    sound *= np.clip((1.8-t)/.52, 0, 1)[:, None]
    save("thunder_finish", np.tanh(sound*.46), .96)


def build():
    wind, thunder = sample("wind"), sample("thunder")
    build_accents(wind, thunder)
    for level, key in enumerate(("wind_cutter", "storm_lv2", "storm")):
        t = np.arange(int(RATE * (1.32, 1.202, 2.32)[level])) / RATE
        hit = (.31, .30, .34)[level]
        speed = (1.72, 1.31, 1.08)[level]
        air = bed(wind, t-hit, speed, .57)
        pan = .48*np.sin(t*11+.2)
        sound = stereo(air, pan)
        if level == 0:
            sound += stereo(bed(wind, t-hit-.186, 1.93, .56)*.78, -pan)
        else:
            if level == 1:
                u = np.maximum(0, t-hit)
                thump = np.sin(2*np.pi*(57*u + 3.4*(1-np.exp(-42*u))))
                sound += stereo(.57*thump*shape(t-hit, .004, .079), 0)
            body = band(bed(wind, t, .92-.17*level, .08), 45, 1250)
            sound += stereo(body * (.57+.20*level), -pan)
            for j in range(3+level):
                velocity = 2.3+j*.14
                leaf = band(bed(wind, t-.18*j-.15, velocity), 1850, 7800)
                sound += stereo(leaf*.26, pan*(-1)**j)
        if level == 1:
            # Lengthen the tail with the vortex without stretching the initial transient.
            sound *= np.exp(-np.maximum((t-hit)/1.10-.10, 0)/.215)[:, None]
        save(key, sound, (.68,.80,.64)[level])

    t = np.arange(int(1.25*RATE)) / RATE
    sound = stereo(band(bed(thunder,t,2.6),1200,7700)*shape(t,.12,.18),.17)
    for j in range(4):
        u = t-.20-.085*j
        arc = band(bed(thunder,u,1.94+j*.13,.04+j*.11),470,8500)
        sound += stereo(arc*shape(u,.002,.043),.35-.21*j)
    save("thunder_bolt",sound,.73)

    t = np.arange(int(1.7*RATE)) / RATE
    sound = stereo(band(bed(thunder,t,1.84,.39),1800,6500)*shape(t,.34,.045)*.61,0)
    for j in range(2):
        u = t-.384-.024*j
        stroke = bed(thunder,u,1.12+.22*j,.06*j)*shape(u,.004,.34)
        sound += stereo(stroke,.51*(-1)**j)
    save("thunder_lv2",sound,.94)


if __name__ == "__main__":
    build()
