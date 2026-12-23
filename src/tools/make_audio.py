"""Composes and renders NOXXAZ's original soundtrack and sound effects.

Run:  python tools/make_audio.py     (needs numpy, scipy and ffmpeg)

Every note and sound is defined here and synthesised offline; no samples are used.
"""
import pathlib, subprocess, wave
import numpy as np
from scipy import signal

SR = 44100
ROOT = pathlib.Path(__file__).resolve().parent.parent / "Noxxaz/Content/Audio"
rng = np.random.default_rng(1982)

def t_(n): return np.arange(n) / SR
def hz(midi): return 440 * 2 ** ((midi - 69) / 12)

def filt(x, kind, freq, order=2):
    return signal.sosfilt(signal.butter(order, freq, kind, fs=SR, output="sos"), x, axis=0)

def env(n, attack, decay, sustain, release):
    a, d, r = (int(v * SR) for v in (attack, decay, release))
    e = np.full(n, float(sustain))
    a = min(a, n); e[:a] = np.linspace(0, 1, a)
    d = min(d, n - a); e[a:a + d] = np.linspace(1, sustain, d)
    r = min(r, n); e[n - r:] *= np.linspace(1, 0, r)
    return e

def saw(f, n, detune=0.0, voices=1):
    out = np.zeros(n)
    for v in range(voices):
        fv = f * 2 ** ((v - (voices - 1) / 2) * detune / 1200)
        p = (t_(n) * fv + rng.random()) % 1
        dt = fv / SR
        s = 2 * p - 1
        # polyBLEP removes most of the aliasing at the wrap.
        lo = p < dt; s[lo] -= (p[lo] / dt) * 2 - (p[lo] / dt) ** 2 - 1
        hi = p > 1 - dt; q = (p[hi] - 1) / dt; s[hi] -= q * q + 2 * q + 1
        out += s
    return out / voices

def square(f, n, width=0.5):
    a = saw(f, n)
    b = np.roll(a, int(SR / f * width))
    return (a - b) * 0.7

def kick():
    n = int(.34 * SR); t = t_(n)
    f = 46 + 130 * np.exp(-t * 34)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 9) + np.exp(-t * 400) * .4

def snare():
    n = int(.24 * SR); t = t_(n)
    return (filt(rng.standard_normal(n), "bandpass", [900, 7000]) * np.exp(-t * 18) * .9
            + np.sin(2 * np.pi * 190 * t) * np.exp(-t * 22) * .5)

def hat(open_=False):
    n = int((.22 if open_ else .06) * SR)
    return filt(rng.standard_normal(n), "highpass", 8000) * np.exp(-t_(n) * (16 if open_ else 80))

def put(track, at, sound, gain, pan=0.0):
    i = int(at * SR)
    n = min(len(sound), len(track) - i)
    if n <= 0: return
    track[i:i + n, 0] += sound[:n] * gain * np.sqrt((1 - pan) / 2)
    track[i:i + n, 1] += sound[:n] * gain * np.sqrt((1 + pan) / 2)

def reverb(x, seconds=1.6, mix=0.22):
    n = int(seconds * SR)
    ir = rng.standard_normal((n, 2)) * np.exp(-t_(n) * 6 / seconds)[:, None]
    ir = filt(ir, "bandpass", [300, 6000])
    ir /= np.sqrt((ir ** 2).sum(axis=0))
    wet = np.stack([signal.fftconvolve(x[:, c], ir[:, c])[:len(x)] for c in (0, 1)], axis=1)
    return x + wet * mix

def delay(x, seconds, feedback=0.35, mix=0.35):
    d = int(seconds * SR); out = x.copy(); tap = x.copy()
    for k in range(1, 5):
        tap = np.roll(tap, d, axis=0)[:, ::-1] * (feedback if k > 1 else 1)
        tap[:d] = 0
        out += tap * mix
    return out

def master(x, peak=0.89):
    x = filt(x, "highpass", 28)
    x = np.tanh(x * 1.15 / (np.percentile(np.abs(x), 99.5) + 1e-9) * 0.9)
    return x / np.abs(x).max() * peak

def save(name, x, ogg):
    ROOT.mkdir(parents=True, exist_ok=True)
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    path = ROOT / f"{name}.wav"
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1 if x.ndim == 1 else x.shape[1]); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(pcm.tobytes())
    if ogg:
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", str(path), "-c:a", "libvorbis",
                        "-q:a", "5", str(path.with_suffix(".ogg"))], check=True)
        path.unlink()

# --------------------------------------------------------------------- music
# Each song: tempo, chord progression (root midi, quality), a lead motif per section
# as (step, semitones-above-chord-root, length-in-steps), and drum / bass patterns.
MIN, MAJ, SUS = (0, 3, 7), (0, 4, 7), (0, 5, 7)

def song(name, bpm, chords, motif_a, motif_b, drums="drive", bass="x.xxx.xxx.xxx.xx",
         arp=True, sections="iAABBAAB", cutoff=900):
    step = 60 / bpm / 4
    bar = step * 16
    bars = len(sections) * len(chords)
    n = int(bars * bar * SR)
    drum = np.zeros((n, 2)); low = np.zeros((n, 2)); pad = np.zeros((n, 2))
    seq = np.zeros((n, 2)); lead = np.zeros((n, 2))
    K, S, H, O = kick(), snare(), hat(), hat(True)
    for b in range(bars):
        section = sections[b // len(chords)]
        root, quality = chords[b % len(chords)]
        at = b * bar
        length = int(bar * SR)
        chord = sum(saw(hz(root + 12 + q), length, 14, 5) for q in quality) / 3
        put(pad, at, chord * env(length, .08, .3, .8, .12), .30)
        for s in range(16):
            when = at + s * step
            if section != "i":
                if drums == "drive" and s % 4 == 0 or drums == "break" and s in (0, 7, 10) \
                        or drums == "half" and s == 0:
                    put(drum, when, K, .95)
                if (drums != "half" and s in (4, 12)) or (drums == "half" and s == 8):
                    put(drum, when, S, .55)
            if s % 2 == 0:
                put(drum, when, O if s % 8 == 6 else H, .16 if s % 4 else .10, pan=.25)
            elif section == "B":
                put(drum, when, H, .08, pan=-.3)
            if bass[s] == "x" and section != "i":
                m = int(step * 1.7 * SR)
                note = saw(hz(root - 12), m, 8, 2) * .7 + square(hz(root - 24), m) * .5
                put(low, when, filt(note, "lowpass", cutoff, 4) * env(m, .002, .08, .45, .02), .55)
            if arp:
                tones = [*quality, 12, *[q + 12 for q in quality]]
                m = int(step * .9 * SR)
                pitch = root + 24 + tones[(s * 3 + b) % len(tones)]
                put(seq, when, square(hz(pitch), m, .25) * env(m, .002, .05, .2, .01),
                    .13 if section == "i" else .09, pan=.5 if s % 2 else -.5)
        motif = {"A": motif_a, "B": motif_b}.get(section)
        if motif:
            for s, semi, ln in motif.get(b % len(chords), []):
                m = int(ln * step * SR)
                f = hz(root + 24 + semi)
                vib = 1 + .006 * np.sin(2 * np.pi * 5.5 * t_(m)) * np.clip(t_(m) * 4 - .6, 0, 1)
                phase = np.cumsum(f * vib) / SR
                voice = (2 * (phase % 1) - 1) * .5 + (2 * (phase * 1.006 % 1) - 1) * .5
                put(lead, at + s * step, filt(voice, "lowpass", 5200) * env(m, .008, .12, .65, .06), .30)
    # Sidechain: everything melodic ducks under the kick.
    duck = np.ones(n)
    if drums != "half":
        beat = int(step * 4 * SR)
        shape = 1 - .55 * np.exp(-t_(beat) * 14)
        duck = np.tile(shape, n // beat + 1)[:n]
    music = (filt(pad, "lowpass", 2600) * .8 + delay(seq, step * 3)) * duck[:, None] \
        + low * duck[:, None] + delay(lead, step * 3, mix=.25)
    mix = reverb(music) + reverb(drum, .8, .10)
    save(name, master(mix), ogg=True)
    print(name, f"{n / SR:.0f}s")

def phrase(*bars): return {i: b for i, b in enumerate(bars)}

def music():
    song("title", 112, [(45, MIN), (41, MAJ), (48, MAJ), (43, MAJ)],
         phrase([(0, 0, 6), (6, 7, 2), (8, 12, 8)], [(0, 11, 6), (6, 7, 10)],
                [(0, 4, 4), (4, 7, 4), (8, 16, 8)], [(0, 14, 8), (8, 11, 4), (12, 7, 4)]),
         phrase([(0, 12, 3), (3, 15, 3), (6, 19, 10)], [(0, 16, 8), (8, 12, 8)],
                [(0, 19, 6), (6, 16, 2), (8, 12, 8)], [(0, 14, 16)]), sections="iiAABBAA")
    song("intro", 84, [(50, MIN), (46, MAJ), (43, MIN), (45, SUS)],
         phrase([(0, 7, 8), (8, 12, 8)], [(0, 11, 12)], [(4, 7, 4), (8, 3, 8)], [(0, 5, 16)]),
         phrase([(0, 12, 16)], [(0, 9, 16)], [(0, 10, 16)], [(0, 7, 16)]),
         drums="half", bass="x.......x.......", sections="iAAB", cutoff=500)
    song("stage1", 132, [(40, MIN), (40, MIN), (36, MAJ), (38, MAJ)],
         phrase([(0, 12, 2), (3, 12, 1), (4, 15, 2), (8, 19, 4), (12, 17, 4)], [(0, 15, 6), (8, 12, 6)],
                [(0, 16, 3), (4, 19, 3), (8, 23, 8)], [(0, 21, 4), (4, 19, 4), (8, 16, 8)]),
         phrase([(0, 24, 8), (8, 22, 8)], [(2, 19, 2), (4, 22, 4), (10, 19, 6)],
                [(0, 19, 8), (8, 23, 8)], [(0, 21, 12), (12, 23, 4)]))
    song("stage2", 126, [(38, MIN), (41, MAJ), (43, MIN), (45, MAJ)],
         phrase([(0, 0, 3), (3, 3, 3), (6, 7, 2), (10, 10, 6)], [(0, 7, 4), (6, 4, 2), (8, 0, 8)],
                [(0, 12, 3), (3, 10, 3), (6, 7, 10)], [(0, 4, 6), (8, 7, 4), (12, 10, 4)]),
         phrase([(0, 12, 6), (8, 15, 8)], [(0, 16, 8), (8, 12, 8)],
                [(0, 19, 4), (4, 15, 4), (8, 12, 8)], [(0, 16, 14)]),
         drums="break", bass="x..x..x.x..x.x..", cutoff=700)
    song("stage3", 128, [(42, MIN), (38, MAJ), (45, MAJ), (40, MAJ)],
         phrase([(0, 19, 8), (8, 15, 8)], [(0, 16, 4), (4, 19, 4), (8, 23, 8)],
                [(0, 16, 8), (10, 14, 6)], [(0, 12, 6), (6, 16, 10)]),
         phrase([(0, 12, 2), (2, 15, 2), (4, 19, 2), (6, 24, 10)], [(0, 23, 12)],
                [(0, 19, 2), (2, 16, 2), (4, 19, 12)], [(0, 19, 8), (8, 16, 8)]),
         bass="..x...x...x...x.", cutoff=1400)
    song("stage4", 138, [(37, MIN), (37, MIN), (44, MIN), (42, MIN)],
         phrase([(0, 12, 12), (12, 14, 4)], [(0, 15, 16)], [(0, 7, 8), (8, 10, 8)], [(0, 8, 16)]),
         phrase([(0, 19, 4), (4, 17, 4), (8, 15, 4), (12, 14, 4)], [(0, 12, 16)],
                [(0, 15, 8), (8, 19, 8)], [(0, 20, 12), (12, 19, 4)]),
         bass="xxx.xxx.xxx.xxx.", cutoff=1100)
    song("stage5", 144, [(36, MIN), (37, MAJ), (36, MIN), (34, MAJ)],
         phrase([(0, 12, 2), (2, 13, 2), (4, 12, 4), (10, 19, 6)], [(0, 16, 8), (8, 12, 8)],
                [(0, 15, 2), (2, 19, 2), (4, 24, 8)], [(0, 16, 4), (4, 12, 4), (8, 9, 8)]),
         phrase([(0, 24, 4), (4, 19, 4), (8, 15, 4), (12, 19, 4)], [(0, 23, 8), (8, 19, 8)],
                [(0, 27, 8), (8, 24, 8)], [(0, 26, 16)]),
         bass="xxxxxxxxxxxxxxxx", cutoff=800)
    song("boss", 150, [(40, MIN), (41, MAJ), (40, MIN), (46, MAJ)],
         phrase([(0, 12, 1), (2, 12, 1), (4, 18, 4), (8, 12, 1), (10, 19, 6)], [(0, 16, 4), (6, 12, 10)],
                [(0, 12, 1), (2, 12, 1), (4, 19, 4), (8, 22, 8)], [(0, 18, 8), (8, 16, 8)]),
         phrase([(0, 24, 16)], [(0, 23, 16)], [(0, 24, 8), (8, 27, 8)], [(0, 28, 16)]),
         drums="drive", bass="x.xxx.xxx.xxxxxx", cutoff=1000, sections="AABB")

# --------------------------------------------------------------------- effects

def sweep(f0, f1, n, shape=np.sin):
    f = f0 * (f1 / f0) ** (np.arange(n) / n)
    return shape(2 * np.pi * np.cumsum(f) / SR)

def boom(seconds, low):
    n = int(seconds * SR); t = t_(n)
    noise = rng.standard_normal((n, 2))
    body = filt(noise, "lowpass", low, 2) * np.exp(-t * 3.2 / seconds * 1.4)[:, None] * 2.2
    crack = filt(noise, "highpass", 1800) * np.exp(-t * 30)[:, None]
    thump = sweep(110, 28, n) * np.exp(-t * 5 / seconds)
    debris = filt(noise * (rng.random((n, 1)) > .992), "bandpass", [700, 6000]) * np.exp(-t * 4 / seconds)[:, None] * 5
    x = np.tanh((body + crack + thump[:, None] * 1.3 + debris) * 1.4)
    return reverb(x, 1.1, .2) * np.minimum(1, (n - np.arange(n)) / (.1 * SR))[:, None]

def effects():
    def fx(name, x, peak): save(name, x / np.abs(x).max() * peak, ogg=False)
    n = int(.16 * SR); t = t_(n)
    fx("shot", (sweep(2400, 240, n, lambda p: np.sign(np.sin(p))) * .5 + sweep(1200, 90, n)
                + filt(rng.standard_normal(n), "highpass", 3000) * np.exp(-t * 90)) * np.exp(-t * 22), .55)
    n = int(.22 * SR); t = t_(n)
    fx("enemyshot", (sweep(520, 130, n) + sweep(1040, 260, n) * .4) * (1 + np.sin(2 * np.pi * 55 * t)) * np.exp(-t * 14), .5)
    fx("boom_small", boom(.7, 1400), .8)
    fx("boom_big", boom(2.2, 800), .95)
    n = int(.45 * SR); t = t_(n)
    fx("hit", np.tanh((filt(rng.standard_normal(n), "bandpass", [200, 3000]) * 2
                       + np.sin(2 * np.pi * 96 * t) + sum(np.sin(2 * np.pi * f * t) * .3 for f in (713, 1127, 1693)))
                      * np.exp(-t * 9)), .85)
    n = int(.5 * SR); t = t_(n)
    fx("fuel", sum(np.sin(2 * np.pi * hz(m) * t) * (t > i * .06) * np.exp(-np.maximum(0, t - i * .06) * 9)
                   for i, m in enumerate((76, 80, 83, 88))), .6)
    n = int(.9 * SR); t = t_(n)
    fx("rocket", (filt(rng.standard_normal(n), "bandpass", [300, 2500]) * np.linspace(.3, 1, n)
                  + sweep(90, 420, n) * .4) * env(n, .05, .1, .9, .4), .55)
    n = int(.6 * SR); t = t_(n)
    fx("alarm", np.sign(np.sin(2 * np.pi * np.where((t * 6.7).astype(int) % 2, 660, 880) * t)) * env(n, .005, .01, .8, .03), .28)
    n = int(.08 * SR); t = t_(n)
    fx("blip", np.sin(2 * np.pi * 1320 * t) * np.exp(-t * 40), .5)
    n = int(.12 * SR); t = t_(n)
    fx("squelch", filt(rng.standard_normal(n), "bandpass", [1200, 4000]) * env(n, .002, .02, .7, .05), .3)
    print("effects")

music()
effects()
