#!/usr/bin/env python3
"""Generates KALI audio clips into ../Clips (22050 Hz, mono, 16-bit, peak <= 0.6).

Run: python3 generate_clips.py   (python3 + numpy only)

Loops are synthesized as circular buffers: FFT filters and wrapped events join
back onto themselves, so the wrap point is sample-continuous (no click).
Continuous tones are snapped to whole cycles per loop (fq). VO_* barks use the
macOS `say` voice Damayanti, converted with afconvert.
"""
import os
import subprocess
import tempfile
import wave
import zlib

import numpy as np

SR = 22050
PEAK = 0.55
CLIPS_DIR = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Clips"))
rng = np.random.default_rng(1207)  # fixed seed: reproducible WAVs


# ---------- helpers ----------
def tv(n):
    return np.arange(n) / SR


def fq(freq, length):
    """Snap a continuous tone to a whole number of cycles per loop length."""
    return round(freq * length) / length


def env(n, rate, attack=0.003):
    e = np.exp(-rate * tv(n))
    a = min(n, max(1, int(attack * SR)))
    e[:a] *= np.linspace(0.0, 1.0, a)
    return e


def unit(x):
    m = np.max(np.abs(x))
    return x / m if m > 0 else x


def normalize(x, peak=PEAK):
    x = x - np.mean(x)
    m = np.max(np.abs(x))
    return x * (peak / m) if m > 0 else x


def fade_ends(x, fin=0.004, fout=0.015):
    n = len(x)
    a, b = min(int(fin * SR), n // 2), min(int(fout * SR), n // 2)
    x[:a] *= np.linspace(0.0, 1.0, a)
    x[n - b:] *= np.linspace(1.0, 0.0, b)
    return x


def _filter(x, gain):
    f = np.fft.rfftfreq(len(x), 1.0 / SR)
    return np.fft.irfft(np.fft.rfft(x) * gain(f), n=len(x))


def lowpass(x, fc):
    return _filter(x, lambda f: 1.0 / np.sqrt(1.0 + (f / fc) ** 4))


def highpass(x, fc):
    return _filter(x, lambda f: 1.0 / np.sqrt(1.0 + (fc / np.maximum(f, 1e-6)) ** 4))


def bandpass(x, lo, hi):
    return highpass(lowpass(x, hi), lo)


def noise(n, slope=0.0):
    """White (slope 0), pink (1) or brown (2) noise."""
    f = np.fft.rfftfreq(n, 1.0 / SR)
    f[0] = 1.0
    return np.fft.irfft(np.fft.rfft(rng.standard_normal(n)) / f ** (slope / 2.0), n=n)


def add_at(buf, t0, sig, wrap=False):
    """Mix sig into buf starting at t0 seconds. wrap=True treats buf as a loop."""
    idx = np.arange(len(sig)) + int(round(t0 * SR))
    if wrap:
        buf[idx % len(buf)] += sig
    else:
        keep = idx < len(buf)
        buf[idx[keep]] += sig[keep]


def bell(freq, dur):
    n = int(dur * SR)
    t = tv(n)
    tone = np.sin(2 * np.pi * freq * t) + 0.35 * np.sin(2 * np.pi * 2.76 * freq * t) * np.exp(-6 * t)
    return tone * env(n, 2.4)


def pluck(freq, dur):
    n = int(dur * SR)
    t = tv(n)
    return (np.sin(2 * np.pi * freq * t) + 0.2 * np.sin(4 * np.pi * freq * t)) * env(n, 5.0, attack=0.002)


def blip(f0, f1, dur, rate):
    n = int(dur * SR)
    f = np.linspace(f0, f1, n)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * env(n, rate)


def syllable(dur, f_start, f_end, formants=(800.0, 1200.0)):
    """Voiced vowel-like syllable: harmonic stack shaped by two formant bumps."""
    n = int(dur * SR)
    f0 = np.linspace(f_start, f_end, n)
    phase = 2 * np.pi * np.cumsum(f0) / SR
    mean_f = float(np.mean(f0))
    out = np.zeros(n)
    for k in range(1, 14):
        fk = k * mean_f
        w = (np.exp(-((fk - formants[0]) / 220.0) ** 2)
             + 0.6 * np.exp(-((fk - formants[1]) / 260.0) ** 2) + 0.04) / k ** 0.6
        out += w * np.sin(k * phase)
    return out * np.sin(np.pi * np.linspace(0.0, 1.0, n)) ** 0.7


def speed_up(x, factor):
    """Resample faster: pitch rises by factor, duration shrinks."""
    m = int(len(x) / factor)
    return np.interp(np.linspace(0, len(x) - 1, m), np.arange(len(x)), x)


# ---------- loops ----------
def bgm_kalimas():
    """24 s slendro-style (equal pentatonic) gamelan melody with bass plucks and a drone."""
    L = 24.0
    beat = 0.5
    ring = np.zeros(int(L * SR))
    base = 293.66  # D4 anchor

    def freq_of(deg):
        octave, idx = divmod(deg, 5)
        return base * 2 ** (octave + idx / 5.0)

    phrases = [
        [(0, 1.5), (2, 0.5), (3, 1), (2, 1), (4, 2), (3, 1), (2, 1), (1, 2), (0, 2)],
        [(4, 1), (3, 1), (2, 2), (1, 1), (2, 1), (3, 2), (4, 2), (2, 2)],
        [(5, 2), (4, 1), (2, 1), (3, 2), (1, 1), (0, 1), (1, 2), (2, 2)],
        [(2, 1), (3, 1), (4, 2), (5, 1), (4, 1), (3, 2), (2, 1), (1, 1), (0, 2)],
    ]
    cursor = 0.0
    for phrase in phrases:
        for deg, beats in phrase:
            dur = min(beats * beat * 1.1 + 0.9, 3.0)
            add_at(ring, cursor, 0.8 * bell(freq_of(deg), dur), wrap=True)
            cursor += beats * beat
    assert abs(cursor - L) < 1e-9, cursor

    roots = [0, 3, 2, 0, 0, 3, 4, 0, 0, 3, 2, 0]  # one bass root per 4-beat bar
    for bar, deg in enumerate(roots):
        for b in (0, 2):
            add_at(ring, (bar * 4 + b) * beat, 0.28 * pluck(freq_of(deg) / 2, 0.9), wrap=True)

    n = len(ring)
    t = tv(n)
    swell = 0.8 + 0.2 * np.sin(2 * np.pi * fq(1 / 12.0, L) * t)
    pad = (np.sin(2 * np.pi * fq(146.83, L) * t) + 0.5 * np.sin(2 * np.pi * fq(220.25, L) * t)) * swell
    ring += 0.10 * pad
    return normalize(ring, 0.5)


def amb_river_calm():
    """24 s calm river: pink water wash with slow swell, brown rumble, sparse bubbles."""
    L = 24.0
    n = int(L * SR)
    t = tv(n)
    water = unit(bandpass(noise(n, 1.0), 180, 1400))
    swell = 0.65 + 0.35 * np.sin(2 * np.pi * 2 * t / L)  # 2 cycles per loop
    rumble = unit(lowpass(noise(n, 2.0), 260))
    sig = 0.8 * water * swell + 0.6 * rumble
    for _ in range(40):
        f = rng.uniform(500, 1200)
        add_at(sig, rng.uniform(0, L), 0.05 * blip(f, f * 1.3, 0.03, 120), wrap=True)
    return normalize(sig, 0.5)


def amb_boat_engine():
    """2 s outboard idle loop: 14 firings per second with a low rumble."""
    L = 2.0
    n = int(L * SR)
    sig = np.zeros(n)
    m = int(0.07 * SR)
    tt = tv(m)
    thump = (np.sin(2 * np.pi * 95 * tt) + 0.5 * np.sin(2 * np.pi * 190 * tt)) * np.exp(-tt * 45)
    burst = unit(bandpass(rng.standard_normal(m), 800, 2500)) * np.exp(-tt * 60)
    template = 0.8 * unit(thump) + 0.4 * burst
    pulses = 28
    for k in range(pulses):
        add_at(sig, k * L / pulses, (1.0 if k % 2 == 0 else 0.8) * template, wrap=True)
    sig += 0.5 * unit(lowpass(noise(n, 2.0), 220))
    return normalize(sig, 0.5)


def amb_trash_dense():
    """12 s dense floating-trash bed: plastic knocks, a water wash and buzzing flies."""
    L = 12.0
    n = int(L * SR)
    t = tv(n)
    sig = 0.25 * unit(lowpass(noise(n, 1.0), 600))
    m = int(0.05 * SR)
    tt = tv(m)
    knock_noise = unit(bandpass(rng.standard_normal(m), 1000, 3500)) * np.exp(-tt * 180)
    for _ in range(360):
        f = rng.uniform(250, 420)
        knock = 0.6 * knock_noise + 0.35 * np.sin(2 * np.pi * f * tt) * np.exp(-tt * 60)
        sign = 1.0 if rng.random() < 0.5 else -1.0
        add_at(sig, rng.uniform(0, L), sign * rng.uniform(0.4, 1.0) * knock, wrap=True)
    am = 0.6 + 0.4 * np.sin(2 * np.pi * 3 * t / L)  # 3 cycles per loop
    buzz = sum(np.sin(2 * np.pi * fq(f, L) * t) for f in (118, 177, 236)) / 3.0
    sig += 0.25 * buzz * am
    return normalize(sig, 0.5)


def excavator_engine():
    """3 s diesel chug with hydraulic whine (not wired yet)."""
    L = 3.0
    n = int(L * SR)
    t = tv(n)
    sig = np.zeros(n)
    m = int(0.09 * SR)
    tt = tv(m)
    chug = unit(lowpass(rng.standard_normal(m), 450)) * np.exp(-tt * 32)
    for k in range(48):  # 16 chugs per second
        add_at(sig, k * L / 48, rng.uniform(0.7, 1.0) * chug, wrap=True)
    sig += 0.55 * unit(lowpass(noise(n, 2.0), 180))
    sig += 0.12 * np.sin(2 * np.pi * fq(1180, L) * t) * (0.6 + 0.4 * np.sin(2 * np.pi * 2 * t / L))
    return normalize(sig, 0.5)


def truck_engine():
    """3 s heavy truck idle with gravel bed (not wired yet)."""
    L = 3.0
    n = int(L * SR)
    t = tv(n)
    sig = np.zeros(n)
    m = int(0.12 * SR)
    tt = tv(m)
    chug = unit(lowpass(rng.standard_normal(m), 260)) * np.exp(-tt * 22)
    for k in range(33):  # 11 firings per second
        add_at(sig, k * L / 33, rng.uniform(0.7, 1.0) * chug, wrap=True)
    sig += 0.6 * np.sin(2 * np.pi * fq(62, L) * t) + 0.3 * np.sin(2 * np.pi * fq(124, L) * t)
    sig += 0.35 * unit(bandpass(noise(n, 0.0), 300, 1200))
    return normalize(sig, 0.5)


# ---------- one-shots ----------
def footstep(v):
    dur = (0.22, 0.26, 0.19)[v]
    n = int(dur * SR)
    t = tv(n)
    body = unit(bandpass(rng.standard_normal(n), 220 + 80 * v, 950 - 150 * v)) * np.exp(-t * (22 + 4 * v))
    thump = np.sin(2 * np.pi * (70 - 8 * v) * t) * np.exp(-t * 34)
    return level_step(normalize(fade_ends(0.8 * body + 0.7 * thump), 0.5))


def scoop_big():
    dur = 1.1
    n = int(dur * SR)
    t = tv(n)
    water = unit(bandpass(rng.standard_normal(n), 300, 2600)) * np.minimum(t / 0.08, 1) * np.exp(-t * 2.2)
    sig = 0.9 * water
    for _ in range(40):
        f = rng.uniform(350, 950)
        add_at(sig, rng.uniform(0.02, 0.95), 0.25 * blip(f, f * 1.4, 0.05, 90))
    sweep = np.linspace(170, 55, n)
    sig += 0.7 * np.sin(2 * np.pi * np.cumsum(sweep) / SR) * np.exp(-t * 3.5)
    return normalize(fade_ends(sig), 0.55)


def dump():
    dur = 1.7
    n = int(dur * SR)
    t = tv(n)
    gush = unit(bandpass(rng.standard_normal(n), 250, 1400)) * (0.2 + 0.8 * np.sin(np.pi * np.clip(t / dur, 0, 1)) ** 1.5)
    sig = 0.8 * gush
    for i in range(6):
        m = int(0.14 * SR)
        tt = tv(m)
        glide = np.linspace(420, 130, m)
        add_at(sig, 0.15 + i * 0.22, 0.5 * np.sin(2 * np.pi * np.cumsum(glide) / SR) * np.exp(-tt * 14))
    return normalize(fade_ends(sig), 0.55)


def danger_beep():
    sig = np.zeros(int(0.42 * SR))
    for t0, f in ((0.0, 880.0), (0.21, 1100.0)):
        m = int(0.18 * SR)
        tt = tv(m)
        tone = np.sin(2 * np.pi * f * tt) + 0.25 * np.sin(2 * np.pi * 3 * f * tt)
        tone *= np.clip(tt / 0.005, 0, 1) * np.clip((0.18 - tt) / 0.012, 0, 1)
        add_at(sig, t0, tone)
    return normalize(sig, 0.55)


def syllable_clip(parts, formants, speed):
    seq = []
    for dur, f0, f1, gap in parts:
        seq.append(syllable(dur, f0, f1, formants=formants))
        seq.append(np.zeros(int(gap * SR)))
    return speed_up(np.concatenate(seq), speed)


def kids_laugh():
    # Generated low, then resampled up 1.35x for a child's pitch.
    x = syllable_clip([(0.16, 210, 190, 0.05), (0.16, 210, 190, 0.05), (0.16, 215, 195, 0.05),
                       (0.26, 230, 255, 0.0)], (800.0, 1200.0), 1.35)
    return normalize(fade_ends(x), 0.55)


def kids_cheer():
    x = syllable_clip([(0.20, 250, 340, 0.09), (0.16, 260, 360, 0.09), (0.22, 240, 330, 0.09),
                       (0.18, 270, 380, 0.09), (0.30, 260, 300, 0.0)], (700.0, 1900.0), 1.15)
    x = unit(x)
    m = int(0.03 * SR)
    tt = tv(m)
    clap = unit(bandpass(rng.standard_normal(m), 2000, 6000)) * np.exp(-tt * 150)
    for t0 in (0.05, 0.35, 0.60, 0.85, 1.10, 1.30):
        add_at(x, t0, 0.3 * clap)
    return normalize(fade_ends(x), 0.55)


# ---------- paper foley, swimming, deposits, footsteps ----------
def hit(dur, lo, hi, rate, attack=0.002):
    """Decaying band-limited noise: the dry body of every tap, thud and slap."""
    n = int(dur * SR)
    return unit(bandpass(rng.standard_normal(n), lo, hi)) * env(n, rate, attack)


def swish(dur, lo, hi, peak_at=0.5):
    """Noise that swells to peak_at (0..1) and dies away: friction, water movement."""
    n = int(dur * SR)
    shape = np.interp(np.linspace(0, 1, n), [0.0, peak_at, 1.0], [0.0, 1.0, 0.0]) ** 1.5
    return unit(bandpass(rng.standard_normal(n), lo, hi)) * shape


def crackle(dur, rate, lo, hi):
    """Many tiny random snaps (rate per second): paper fibres, grass, grit."""
    buf = np.zeros(int(dur * SR))
    for _ in range(int(rate * dur)):
        add_at(buf, rng.uniform(0, dur * 0.95), rng.uniform(0.15, 1.0) ** 2 * hit(rng.uniform(0.003, 0.012), lo, hi, 400, 0.0004))
    return unit(buf)


def ring(dur, partials, rate):
    """Damped inharmonic partials: struck wood, glass, coin or drum (never a musical interval)."""
    n = int(dur * SR)
    t = tv(n)
    return unit(sum(a * np.sin(2 * np.pi * f * t) * np.exp(-rate * (1 + 0.4 * i) * t)
                    for i, (f, a) in enumerate(partials))) * env(n, 0.0, 0.001)


def mix(dur, *layers):
    """layers: (start seconds, gain, signal)."""
    buf = np.zeros(int(dur * SR))
    for t0, gain, sig in layers:
        add_at(buf, t0, gain * sig)
    return buf


def finish(x, peak):
    return normalize(fade_ends(x, 0.002, 0.012), peak)


def bubbles(buf, count, t0, t1, lo, hi, gain):
    for _ in range(count):
        f = rng.uniform(lo, hi)
        add_at(buf, rng.uniform(t0, t1), gain * rng.uniform(0.4, 1.0) * blip(f, f * 1.35, 0.04, 100))
    return buf


def paper_open():
    return finish(mix(0.5, (0.0, 0.7, swish(0.46, 700, 5200, 0.65)), (0.05, 0.6, crackle(0.38, 90, 1800, 7000))), 0.45)


def paper_close():
    return finish(mix(0.42, (0.0, 0.6, swish(0.28, 600, 4200, 0.35)), (0.02, 0.35, crackle(0.2, 70, 1500, 6000)),
                      (0.25, 0.9, hit(0.12, 80, 700, 40))), 0.45)


def page_flip():
    return finish(mix(0.34, (0.0, 0.8, swish(0.26, 1200, 6500, 0.7)), (0.03, 0.4, crackle(0.18, 80, 2000, 7500)),
                      (0.23, 0.7, hit(0.07, 900, 4500, 70))), 0.45)


def pencil_tick():
    return finish(mix(0.07, (0.0, 0.9, hit(0.045, 2200, 6000, 150, 0.0005)), (0.0, 0.5, hit(0.06, 500, 1200, 120))), 0.32)


def card_flip():
    return finish(mix(0.16, (0.0, 0.5, swish(0.07, 1500, 7000, 0.8)), (0.055, 1.0, hit(0.05, 1300, 7500, 130, 0.0004)),
                      (0.085, 0.35, hit(0.05, 700, 3000, 100))), 0.45)


def stamp():
    return finish(mix(0.34, (0.0, 1.0, hit(0.16, 50, 420, 32)), (0.0, 0.5, ring(0.14, [(92, 1.0), (151, 0.4)], 30)),
                      (0.004, 0.55, hit(0.06, 1200, 4200, 90)), (0.19, 0.2, crackle(0.1, 120, 1800, 6000))), 0.55)


def refuse_crumple():
    n = int(0.55 * SR)
    shape = np.interp(np.linspace(0, 1, n), [0.0, 0.08, 0.5, 0.7, 1.0], [0.2, 1.0, 0.45, 0.8, 0.0])
    x = (crackle(0.55, 260, 700, 6500) + 0.25 * swish(0.55, 500, 3000)) * shape
    return finish(x, 0.5)


def paper_slide():
    n = int(0.36 * SR)
    grain = 0.75 + 0.25 * unit(lowpass(rng.standard_normal(n), 40))
    return finish(swish(0.36, 900, 3800, 0.45) * grain, 0.38)


def purchase():
    """Receipt torn off the pad, then set down."""
    return finish(mix(0.5, (0.0, 0.7, crackle(0.2, 220, 1600, 7500)), (0.0, 0.35, swish(0.22, 1500, 6000, 0.8)),
                      (0.27, 0.8, hit(0.1, 120, 900, 45)), (0.27, 0.3, hit(0.05, 1500, 5000, 100))), 0.45)


def equip_click():
    """Wooden handle taken from the paper wrap."""
    return finish(mix(0.18, (0.0, 0.3, crackle(0.08, 100, 1800, 6000)), (0.045, 0.8, hit(0.09, 500, 2400, 75)),
                      (0.045, 0.6, ring(0.1, [(230, 1.0), (540, 0.45)], 48))), 0.42)


def station_pass():
    """Rubber stamp then two pencil ticks; the lead-in lets the deposit sound land first."""
    return finish(mix(0.85, (0.28, 1.0, stamp()), (0.58, 0.7, pencil_tick()), (0.70, 0.9, pencil_tick())), 0.52)


def station_fine():
    """Form crumpled and a fist on the table."""
    return finish(mix(1.05, (0.28, 0.9, refuse_crumple()), (0.28, 1.0, hit(0.18, 45, 300, 24)),
                      (0.72, 0.9, hit(0.22, 45, 260, 20))), 0.55)


def swim_stroke():
    x = mix(0.55, (0.0, 0.9, swish(0.5, 220, 2400, 0.35)), (0.08, 0.4, swish(0.35, 90, 500)))
    return finish(bubbles(x, 9, 0.12, 0.48, 380, 900, 0.18), 0.48)


def swim_tread():
    x = mix(0.7, (0.0, 0.7, swish(0.66, 140, 950, 0.5)))
    return finish(bubbles(x, 6, 0.15, 0.6, 300, 650, 0.2), 0.32)


def swim_enter():
    n = int(0.9 * SR)
    plunge = np.sin(2 * np.pi * np.cumsum(np.linspace(160, 55, n)) / SR) * env(n, 6.0)
    x = mix(0.9, (0.0, 1.0, hit(0.7, 200, 4200, 7, 0.012)), (0.0, 0.7, plunge))
    return finish(bubbles(x, 22, 0.12, 0.8, 350, 1100, 0.2), 0.55)


def swim_exit():
    x = mix(0.8, (0.0, 0.8, swish(0.4, 300, 3000, 0.25)))
    return finish(bubbles(x, 14, 0.2, 0.74, 800, 2200, 0.22), 0.45)


def deposit_normal():
    return finish(mix(0.65, (0.0, 0.8, crackle(0.36, 190, 900, 7500)), (0.30, 1.0, hit(0.22, 70, 600, 24)),
                      (0.32, 0.35, crackle(0.2, 90, 700, 4000))), 0.5)


def deposit_medical():
    layers = [(0.0, 0.4, crackle(0.15, 80, 2000, 7000))]
    for t0, f, g in ((0.06, 2310, 0.9), (0.15, 3170, 0.6), (0.27, 2690, 0.45), (0.33, 3620, 0.3)):
        layers.append((t0, g, ring(0.12, [(f, 1.0), (f * 1.63, 0.5), (f * 2.41, 0.2)], 55)))
        layers.append((t0, 0.5 * g, hit(0.03, 900, 3500, 180)))
    return finish(mix(0.5, *layers), 0.42)


def deposit_bio():
    drum = ring(0.9, [(118, 1.0), (197, 0.7), (287, 0.55), (463, 0.35), (731, 0.2)], 6.0)
    return finish(mix(1.0, (0.0, 1.0, drum), (0.0, 0.7, hit(0.09, 300, 3000, 55)),
                      (0.24, 0.3, drum), (0.24, 0.35, hit(0.05, 800, 4000, 90))), 0.55)


def payout_coins():
    layers = [(0.0, 0.35, swish(0.2, 1200, 5000))]
    for i, t0 in enumerate((0.05, 0.14, 0.21, 0.33, 0.41)):
        f = rng.uniform(2700, 3500)
        layers.append((t0, 1.0 - 0.12 * i, ring(0.09, [(f, 1.0), (f * 1.47, 0.6), (f * 2.09, 0.3)], 65)))
        layers.append((t0, 0.7, hit(0.07, 150, 1400, 70)))
    return finish(mix(0.55, *layers), 0.45)


def level_step(x, target=0.14):
    """Same loudness for every surface: scale the loudest 50 ms to the target RMS, keeping the peak under 0.58."""
    w = int(0.05 * SR)
    loudest = np.sqrt(max(np.mean(x[i:i + w] ** 2) for i in range(0, max(1, len(x) - w), w // 5)))
    gain = target / loudest
    return x * min(gain, 0.58 / np.max(np.abs(x)))


def step_grass(v):
    x = mix(0.24, (0.0, 0.55, crackle(0.17 + 0.02 * v, 190 - 25 * v, 1500, 6500)),
            (0.0, 0.5, swish(0.18, 900, 4500, 0.2)), (0.0, 0.8, hit(0.12, 60, 360 + 40 * v, 38)))
    return level_step(finish(x, 0.42))


def step_wood(v):
    f = (172, 196, 154)[v]
    x = mix(0.22, (0.0, 1.0, ring(0.2, [(f, 1.0), (f * 2.31, 0.5), (f * 3.87, 0.2)], 28)),
            (0.0, 0.5, hit(0.04, 600, 2600, 130)), (0.07 + 0.01 * v, 0.25, hit(0.05, 250, 1100, 80)))
    return level_step(finish(x, 0.5))


def step_concrete(v):
    x = mix(0.16, (0.0, 0.8, hit(0.07, 900 + 150 * v, 4800, 95, 0.0008)), (0.0, 0.7, hit(0.09, 70, 420, 55)),
            (0.02, 0.25, crackle(0.08 + 0.015 * v, 150, 2500, 8000)))
    return level_step(finish(x, 0.45))


def step_wading(v):
    x = mix(0.4, (0.0, 0.9, hit(0.3, 250, 2300 + 300 * v, 14, 0.018)), (0.09, 0.4, swish(0.28, 400, 3000, 0.3)))
    return level_step(finish(bubbles(x, 5 + v, 0.06, 0.33, 450, 1200, 0.2), 0.48))


def step_boat(v):
    f = (96, 111, 87)[v]
    n = int(0.22 * SR)
    wobble = 0.5 + 0.5 * np.sin(2 * np.pi * (34 + 6 * v) * tv(n))  # stick-slip creak of a plank
    creak = unit(bandpass(rng.standard_normal(n), 380 + 60 * v, 800 + 60 * v)) * wobble ** 3 * np.sin(np.pi * np.linspace(0, 1, n))
    x = mix(0.45, (0.0, 1.0, ring(0.32, [(f, 1.0), (f * 2.18, 0.45), (f * 3.4, 0.2)], 15)),
            (0.05, 0.35, creak), (0.15, 0.2, swish(0.28, 250, 1500)))
    return level_step(finish(x, 0.48))


# ---------- voice (macOS say, Damayanti) ----------
def read_wav(path):
    with wave.open(path, "rb") as w:
        assert w.getnchannels() == 1 and w.getsampwidth() == 2, "expected mono 16-bit"
        raw = w.readframes(w.getnframes())
    return np.frombuffer(raw, dtype="<i2").astype(np.float64) / 32768.0


def say_clip(text):
    with tempfile.TemporaryDirectory() as tmp:
        aiff = os.path.join(tmp, "v.aiff")
        wav = os.path.join(tmp, "v.wav")
        subprocess.run(["say", "-v", "Damayanti", "-o", aiff, text], check=True)
        subprocess.run(["afconvert", "-f", "WAVE", "-d", "LEI16@22050", "-c", "1", aiff, wav], check=True)
        x = read_wav(wav)
    assert len(x) / SR < 3.0, f"bark too long ({len(x) / SR:.2f}s): {text}"
    return normalize(fade_ends(x), 0.55)


# ---------- output ----------
def write_wav(name, x):
    pcm = np.round(np.clip(x, -1.0, 1.0) * 32767).astype("<i2")
    with wave.open(os.path.join(CLIPS_DIR, name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


JOBS = [
    ("BGM_KalimasTheme.wav", bgm_kalimas),
    ("AMB_RiverCalm.wav", amb_river_calm),
    ("AMB_BoatEngine.wav", amb_boat_engine),
    ("AMB_TrashDense.wav", amb_trash_dense),
    ("SFX_Footstep1.wav", lambda: footstep(0)),
    ("SFX_Footstep2.wav", lambda: footstep(1)),
    ("SFX_Footstep3.wav", lambda: footstep(2)),
    ("SFX_ScoopBig.wav", scoop_big),
    ("SFX_Dump.wav", dump),
    ("", lambda: rng.standard_normal(int(0.04 * SR))),  # old purchase draw: keeps the clips below bit-identical
    ("SFX_DangerBeep.wav", danger_beep),
    ("SFX_ExcavatorEngine.wav", excavator_engine),
    ("SFX_TruckEngine.wav", truck_engine),
    ("SFX_KidsLaugh.wav", kids_laugh),
    ("SFX_KidsCheer.wav", kids_cheer),
]

# Each of these gets its own seed (from the file name), so adding one never changes another.
FOLEY_JOBS = [(f"SFX_UI_{name}.wav", fn) for name, fn in (
    ("PaperOpen", paper_open), ("PaperClose", paper_close), ("PageFlip", page_flip), ("Tick", pencil_tick),
    ("CardFlip", card_flip), ("Stamp", stamp), ("Refuse", refuse_crumple), ("Slide", paper_slide))] + [
    ("SFX_Purchase.wav", purchase),
    ("SFX_EquipClick.wav", equip_click),
    ("SFX_StationPass.wav", station_pass),
    ("SFX_StationFineBuzzer.wav", station_fine),
    ("SFX_SwimStroke.wav", swim_stroke),
    ("SFX_SwimTread.wav", swim_tread),
    ("SFX_SwimEnter.wav", swim_enter),
    ("SFX_SwimExit.wav", swim_exit),
    ("SFX_DepositNormal.wav", deposit_normal),
    ("SFX_DepositMedical.wav", deposit_medical),
    ("SFX_DepositBio.wav", deposit_bio),
    ("SFX_PayoutCoins.wav", payout_coins),
] + [(f"SFX_Step_{surface}{v + 1}.wav", lambda fn=fn, v=v: fn(v))  # dirt reuses SFX_Footstep1..3
     for surface, fn in (("Grass", step_grass), ("Wood", step_wood), ("Concrete", step_concrete),
                         ("Wading", step_wading), ("Boat", step_boat))
     for v in range(3)]

VO_JOBS = [
    ("VO_Storm.wav", "Cepat naik! Banjir!"),
    ("VO_Bark1.wav", "Selamat pagi, Pak!"),
    ("VO_Bark2.wav", "Hati-hati di sungai ya."),
    ("VO_Bark3.wav", "Sudah makan belum?"),
    ("VO_Bark4.wav", "Terima kasih sudah bersih-bersih!"),
]


def main():
    global rng
    os.makedirs(CLIPS_DIR, exist_ok=True)
    for name, fn in JOBS + FOLEY_JOBS:
        if (name, fn) in FOLEY_JOBS:
            rng = np.random.default_rng(zlib.crc32(name.encode()))
        x = fn()
        if not name:
            continue
        assert np.max(np.abs(x)) <= 0.6, name
        write_wav(name, x)
        print(f"{name}: {len(x) / SR:.2f}s peak {np.max(np.abs(x)):.3f}")
    for name, text in VO_JOBS:
        x = say_clip(text)
        assert np.max(np.abs(x)) <= 0.6, name
        write_wav(name, x)
        print(f"{name}: {len(x) / SR:.2f}s peak {np.max(np.abs(x)):.3f} ({text})")


if __name__ == "__main__":
    main()
