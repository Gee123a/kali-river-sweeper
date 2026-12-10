#!/usr/bin/env python3
"""Kampung animal and cat voices for KaliAnimal / KaliCat (JC 11 Dec: "tambahin suara hewan"; the cat: angry when it
scratches, happy when it licks). Writes ../Resources/AnimalSounds/SFX_<Animal>_<Kind>.wav, 22050 Hz mono 16-bit,
peak 0.55 like Audio/Editor/generate_clips.py, whose filters it reuses.

Run with any python3 that has numpy, e.g. Blender's:
  "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" generate_animal_sounds.py

Each voice is source-filter synthesis: a harmonic pulse train on a pitch contour (with jitter) whose harmonics are
weighted by moving formant peaks (the mouth), plus breath noise. Contours follow the shape of the real calls: a moo
opens from a closed "mm" and its pitch rises then sinks; a bleat trembles ~10 times a second; a bark is a short noisy
falling burst; a cluck is a 70 ms knock; a meow glides "mi-a-ow"; a purr is ~25 thumps a second on the breath.
"""
import os
import sys
import wave

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "..", "Audio", "Editor")))
import generate_clips as gc  # noqa: E402  (Ivan's: SR, lowpass, bandpass, _filter, normalize, fade_ends, add_at)

SR = gc.SR
OUT = os.path.normpath(os.path.join(HERE, "..", "Resources", "AnimalSounds"))
rng = np.random.default_rng(1211)  # fixed seed: reproducible WAVs


def track(points, n):
    """[(t 0..1, value), ...] -> one value per sample, linear between the points."""
    t, v = zip(*points)
    return np.interp(np.linspace(0.0, 1.0, n), t, v)


def drift(n, depth):
    """Slow random pitch wander (jitter), +-depth as a fraction."""
    w = gc.lowpass(rng.standard_normal(n), 30.0)
    return 1.0 + depth * w / (np.max(np.abs(w)) + 1e-9)


def voice(dur, f0, formants, amp, jitter=0.01, tilt=0.8, breath=0.05, vib=None, rough=0.0):
    """f0 / amp: contour points; formants: [(F contour points, bandwidth Hz, gain)];
    vib: (Hz, pitch depth, loudness depth) flutter; rough: period doubling (growl, vocal fry)."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = track(f0, n) * drift(n, jitter)
    if vib:
        f *= 1.0 + vib[1] * np.sin(2 * np.pi * vib[0] * t)
    phase = 2 * np.pi * np.cumsum(f) / SR
    tracks = [(track(F, n), bw, g) for F, bw, g in formants]
    out = np.zeros(n)
    for k in range(1, int(0.45 * SR / np.min(f)) + 1):
        fk = k * f
        w = sum(g * np.exp(-0.5 * ((fk - F) / bw) ** 2) for F, bw, g in tracks) + 0.01
        out += w * k ** -tilt * (fk < 0.45 * SR) * np.sin(k * phase + rng.uniform(0, 2 * np.pi))
    if rough:
        out *= 1.0 + rough * np.sin(0.5 * phase)
    if breath:
        mid = [(float(np.mean(F)), bw * 2.0, g) for F, bw, g in tracks]
        b = gc._filter(rng.standard_normal(n), lambda fr: sum(g * np.exp(-0.5 * ((fr - F) / bw) ** 2) for F, bw, g in mid))
        out += breath * b * np.std(out) / (np.std(b) + 1e-9)
    if vib:
        out *= 1.0 - vib[2] * (0.5 - 0.5 * np.cos(2 * np.pi * vib[0] * t))
    return out * track(amp, n)


def mix(dur, parts):
    """parts: [(start s, signal)] -> one clip."""
    buf = np.zeros(int(dur * SR))
    for t0, sig in parts:
        gc.add_at(buf, t0, sig)
    return buf


def finish(x):
    return gc.fade_ends(gc.normalize(x))


# ---------- sapi (Bali cattle): "mmboooh" ----------
def moo(dur, peak, sharp=False):
    return voice(dur,
                 f0=[(0, 82), (0.25, peak * 0.9), (0.45, peak), (0.75, peak * 0.88), (1, peak * 0.6)],
                 formants=[([(0, 250), (0.2, 420), (0.5, 560), (0.8, 470), (1, 320)], 90, 1.0),   # "m" opening to "oo-a"
                           ([(0, 780), (0.3, 950), (0.6, 1050), (1, 780)], 130, 0.55),
                           ([(0, 2300), (1, 2400)], 220, 0.12)],
                 amp=[(0, 0), (0.06, 1), (0.6, 0.9), (1, 0)] if sharp else [(0, 0), (0.15, 0.75), (0.3, 1), (0.8, 0.9), (1, 0)],
                 jitter=0.02, tilt=0.9, breath=0.08, rough=0.3 if sharp else 0.15)


# ---------- kambing: "mbeee-e-eh" ----------
def bleat(dur, hz, rate, loud=0.55):
    return voice(dur,
                 f0=[(0, hz * 0.85), (0.15, hz), (0.7, hz * 1.02), (1, hz * 0.8)],
                 formants=[([(0, 300), (0.12, 560), (1, 520)], 100, 1.0),          # "m" then "eh"
                           ([(0, 1100), (0.12, 1800), (1, 1700)], 160, 0.7),
                           ([(0, 2600), (1, 2600)], 220, 0.25)],
                 amp=[(0, 0), (0.08, 0.9), (0.2, 1), (0.85, 0.8), (1, 0)],
                 vib=(rate, 0.05, loud), jitter=0.02, tilt=0.8, breath=0.12)


# ---------- anjing kampung: "guk", yelp "kaing" ----------
def bark(hz, dur=0.16):
    return voice(dur,
                 f0=[(0, hz * 0.8), (0.15, hz), (1, hz * 0.6)],
                 formants=[([(0, 500), (0.2, 760), (1, 540)], 150, 1.0),
                           ([(0, 1200), (0.2, 1500), (1, 1200)], 200, 0.6),
                           ([(0, 2600), (1, 2500)], 300, 0.2)],
                 amp=[(0, 0), (0.04, 1), (0.3, 0.7), (1, 0)], jitter=0.06, tilt=0.7, breath=0.45, rough=0.35)


def yelp(hz, dur):
    return voice(dur,
                 f0=[(0, hz * 0.65), (0.2, hz), (1, hz * 0.6)],
                 formants=[([(0, 700), (1, 450)], 130, 1.0), ([(0, 1500), (0.3, 2100), (1, 2000)], 200, 0.7),
                           ([(0, 3000), (1, 3000)], 300, 0.2)],
                 amp=[(0, 0), (0.05, 1), (0.5, 0.8), (1, 0)], jitter=0.03, tilt=0.6, breath=0.1)


# ---------- ayam: "tok", "petoook", squawk ----------
def cluck(hz, dur=0.07):
    return voice(dur,
                 f0=[(0, hz * 1.15), (1, hz * 0.8)],
                 formants=[([(0, 900), (1, 750)], 180, 1.0), ([(0, 1700), (1, 1500)], 250, 0.6),
                           ([(0, 3000), (1, 3000)], 300, 0.2)],
                 amp=[(0, 0), (0.08, 1), (0.4, 0.6), (1, 0)], jitter=0.04, tilt=0.6, breath=0.3)


def petok():
    return voice(0.42,
                 f0=[(0, 450), (0.15, 650), (0.6, 620), (1, 480)],
                 formants=[([(0, 500), (0.2, 850), (1, 700)], 150, 1.0), ([(0, 1500), (0.2, 1300), (1, 1100)], 220, 0.6),
                           ([(0, 2900), (1, 2800)], 300, 0.2)],
                 amp=[(0, 0), (0.1, 1), (0.7, 0.8), (1, 0)], vib=(28, 0.03, 0.3), jitter=0.03, tilt=0.5, breath=0.2)


def squawk(dur, hz):
    return voice(dur,
                 f0=[(0, hz * 0.8), (0.2, hz), (1, hz * 0.72)],
                 formants=[([(0, 1100), (1, 950)], 200, 1.0), ([(0, 2200), (1, 2000)], 280, 0.6),
                           ([(0, 3400), (1, 3300)], 350, 0.25)],
                 amp=[(0, 0), (0.05, 1), (0.6, 0.8), (1, 0)], jitter=0.08, tilt=0.5, breath=0.5, rough=0.4)


def flaps(dur, rate=14.0):
    """Wing beats: short bursts of band-limited air."""
    buf = np.zeros(int(dur * SR))
    grain = int(0.05 * SR)
    for i in range(int(dur * rate)):
        g = gc.bandpass(rng.standard_normal(grain), 600, 3500) * np.exp(-np.arange(grain) / (0.012 * SR))
        gc.add_at(buf, i / rate + rng.uniform(0, 0.01), g * (1.0 - i / (dur * rate)) ** 0.5)
    return buf


# ---------- kucing: "mi-a-ow", purr, hiss + growl ----------
def meow(dur, hz):
    return voice(dur,
                 f0=[(0, hz * 0.7), (0.2, hz * 0.92), (0.45, hz), (0.75, hz * 0.82), (1, hz * 0.63)],
                 formants=[([(0, 350), (0.2, 550), (0.45, 950), (0.75, 800), (1, 550)], 120, 1.0),
                           ([(0, 1800), (0.2, 2100), (0.45, 1700), (0.75, 1200), (1, 1000)], 180, 0.7),
                           ([(0, 3200), (1, 3000)], 300, 0.25)],
                 amp=[(0, 0), (0.1, 0.8), (0.4, 1), (0.8, 0.7), (1, 0)], jitter=0.015, tilt=0.8, breath=0.05)


def purr_loop(length=2.4, rate=25.0):
    """Seamless loop: thumps at 25 Hz on a breath cycle (out louder, in softer), wrapped onto itself."""
    buf = np.zeros(int(length * SR))
    grain = int(0.03 * SR)
    for i in range(int(length * rate)):
        t = i / rate
        breath = 1.0 if (t % 1.2) < 0.7 else 0.55            # breathing out / in, twice a loop
        g = rng.standard_normal(grain) * np.sin(np.pi * np.arange(grain) / grain) ** 2   # soft thump, no click
        gc.add_at(buf, t + rng.uniform(-0.002, 0.002), g * breath, wrap=True)
    swell = 0.75 + 0.25 * np.sin(np.pi * ((np.arange(len(buf)) / SR) % 1.2) / 1.2) ** 2
    return gc.normalize(gc.lowpass(buf * swell, 500))        # FFT filter is circular: still loops; no fades


def hiss(dur):
    n = int(dur * SR)
    x = gc.bandpass(rng.standard_normal(n), 2500, 9000)
    e = track([(0, 0), (0.04, 1), (0.7, 0.85), (1, 0)], n)
    spit = np.zeros(n)
    k = int(0.03 * SR)
    spit[:k] = rng.standard_normal(k) * np.exp(-np.arange(k) / (0.006 * SR))
    return x * e + gc.bandpass(spit, 300, 8000)


def growl(dur):
    return voice(dur,
                 f0=[(0, 180), (0.3, 260), (0.6, 320), (1, 220)],
                 formants=[([(0, 500), (0.5, 800), (1, 600)], 130, 1.0), ([(0, 1300), (0.5, 1500), (1, 1100)], 200, 0.6),
                           ([(0, 2800), (1, 2700)], 300, 0.2)],
                 amp=[(0, 0), (0.12, 0.8), (0.5, 1), (1, 0)], vib=(22, 0.04, 0.6), jitter=0.05, tilt=0.7, breath=0.35,
                 rough=0.5)


JOBS = {
    "SFX_Sapi_Call1": lambda: moo(1.7, 145),
    "SFX_Sapi_Call2": lambda: moo(1.25, 165),
    "SFX_Sapi_Alarm": lambda: moo(0.8, 190, sharp=True),
    "SFX_Kambing_Call1": lambda: bleat(0.85, 330, 9.5),
    "SFX_Kambing_Call2": lambda: mix(1.4, [(0, bleat(0.6, 350, 10.5)), (0.75, bleat(0.55, 320, 9.0))]),
    "SFX_Kambing_Alarm": lambda: bleat(0.65, 460, 12.0, loud=0.35),
    "SFX_Anjing_Call1": lambda: mix(0.6, [(0, bark(560)), (0.3, bark(520))]),
    "SFX_Anjing_Call2": lambda: mix(0.85, [(0, bark(600, 0.13)), (0.22, bark(570, 0.13)), (0.5, bark(540, 0.17))]),
    "SFX_Anjing_Alarm": lambda: mix(0.8, [(0, yelp(1100, 0.32)), (0.42, yelp(950, 0.28))]),
    "SFX_Ayam_Call1": lambda: mix(1.2, [(0, cluck(380)), (0.31, cluck(350)), (0.48, cluck(400)), (0.9, cluck(360))]),
    "SFX_Ayam_Call2": lambda: mix(1.15, [(0, cluck(420)), (0.14, cluck(430)), (0.28, cluck(440)), (0.55, petok())]),
    "SFX_Ayam_Alarm": lambda: mix(1.0, [(0, squawk(0.35, 1050)), (0.42, squawk(0.18, 950)), (0.66, squawk(0.16, 900)),
                                        (0.02, 0.5 * flaps(0.7))]),
    "SFX_Kucing_Meong1": lambda: meow(0.75, 760),
    "SFX_Kucing_Meong2": lambda: mix(0.95, [(0, cluck(520, 0.09) * 0.4), (0.12, meow(0.6, 820))]),   # "mrrp-meow"
    "SFX_Kucing_Marah": lambda: mix(1.4, [(0.02, hiss(0.6)), (0.45, growl(0.9))]),
}


def write(name, x):
    pcm = np.round(np.clip(x, -1.0, 1.0) * 32767).astype("<i2")
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, fn in JOBS.items():
        x = finish(fn())
        assert np.all(np.isfinite(x)) and 0.5 < np.max(np.abs(x)) <= 0.56, name
        write(name, x)
        print(name, f"{len(x) / SR:.2f}s")
    loop = purr_loop()
    assert abs(loop[0] - loop[-1]) < 0.05, "purr loop seam"
    write("SFX_Kucing_Dengkur", loop)
    print("SFX_Kucing_Dengkur", f"{len(loop) / SR:.2f}s loop")


if __name__ == "__main__":
    main()
