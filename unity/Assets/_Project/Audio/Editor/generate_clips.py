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
    return normalize(fade_ends(0.8 * body + 0.7 * thump), 0.5)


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


def purchase():
    n = int(0.95 * SR)
    sig = np.zeros(n)
    add_at(sig, 0.0, 0.5 * bell(1760, 0.7))
    add_at(sig, 0.09, 0.4 * bell(2637, 0.6))
    add_at(sig, 0.20, 0.3 * bell(1318.5, 0.7))
    m = int(0.04 * SR)
    tt = tv(m)
    add_at(sig, 0.0, 0.5 * unit(bandpass(rng.standard_normal(m), 3000, 7000)) * np.exp(-tt * 110))
    return normalize(fade_ends(sig), 0.5)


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
    ("SFX_Purchase.wav", purchase),
    ("SFX_DangerBeep.wav", danger_beep),
    ("SFX_ExcavatorEngine.wav", excavator_engine),
    ("SFX_TruckEngine.wav", truck_engine),
    ("SFX_KidsLaugh.wav", kids_laugh),
    ("SFX_KidsCheer.wav", kids_cheer),
]

VO_JOBS = [
    ("VO_Storm.wav", "Cepat naik! Banjir!"),
    ("VO_Bark1.wav", "Selamat pagi, Pak!"),
    ("VO_Bark2.wav", "Hati-hati di sungai ya."),
    ("VO_Bark3.wav", "Sudah makan belum?"),
    ("VO_Bark4.wav", "Terima kasih sudah bersih-bersih!"),
]


def main():
    os.makedirs(CLIPS_DIR, exist_ok=True)
    for name, fn in JOBS:
        x = fn()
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
