"""Synthesize all SFX and music loops with numpy (no external samples)."""
import math
import os
import sys
import wave

import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "audio")
SR = 22050


def tt(dur):
    return np.arange(int(dur * SR)) / SR


def write(name, x, peak=0.85):
    x = np.asarray(x, dtype=np.float64)
    m = np.max(np.abs(x)) or 1.0
    x = x / m * peak
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    path = os.path.join(OUT, name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


def sine(freq, dur, phase=0.0):
    t = tt(dur)
    f = np.asarray(freq)
    if f.ndim == 0:
        return np.sin(2 * np.pi * f * t + phase)
    # frequency sweep array
    ph = 2 * np.pi * np.cumsum(f) / SR
    return np.sin(ph + phase)


def saw(freq, dur, harmonics=12):
    t = tt(dur)
    f = np.asarray(freq)
    if f.ndim == 0:
        f = np.full(len(t), float(f))
    ph = np.cumsum(f) / SR
    out = np.zeros(len(t))
    for k in range(1, harmonics + 1):
        out += np.sin(2 * np.pi * k * ph) / k
    return out * (2 / np.pi)


def square(freq, dur, duty=0.5):
    t = tt(dur)
    f = np.asarray(freq)
    if f.ndim == 0:
        f = np.full(len(t), float(f))
    ph = np.cumsum(f) / SR
    return np.where((ph % 1.0) < duty, 1.0, -1.0)


def noise(dur, seed=0):
    rng = np.random.default_rng(seed)
    return rng.uniform(-1, 1, int(dur * SR))


def env_ad(n, attack=0.005, decay_pow=2.0):
    """Fast attack, exponential-ish decay."""
    a = max(1, int(attack * SR))
    e = np.ones(n)
    if a < n:
        e[:a] = np.linspace(0, 1, a)
    tail = np.linspace(1, 0, n - a) ** decay_pow
    e[a:] = tail
    return e


def env_adsr(n, a=0.01, d=0.1, s=0.6, r=0.1):
    a_n, d_n, r_n = int(a * SR), int(d * SR), int(r * SR)
    s_n = max(0, n - a_n - d_n - r_n)
    e = np.concatenate([
        np.linspace(0, 1, max(1, a_n)),
        np.linspace(1, s, max(1, d_n)),
        np.full(s_n, s),
        np.linspace(s, 0, max(1, r_n)),
    ])
    if len(e) < n:
        e = np.pad(e, (0, n - len(e)))
    return e[:n]


def fft_filter(x, fn):
    n = len(x)
    X = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    X *= fn(freqs)
    return np.fft.irfft(X, n)


def lowpass(x, cutoff, order=2):
    return fft_filter(x, lambda f: 1.0 / np.sqrt(1.0 + (f / cutoff) ** (2 * order)))


def highpass(x, cutoff, order=2):
    return fft_filter(x, lambda f: 1.0 / np.sqrt(1.0 + (cutoff / np.maximum(f, 1e-6)) ** (2 * order)))


def bandpass(x, lo, hi, order=2):
    return lowpass(highpass(x, lo, order), hi, order)


def sweep_noise(dur, f_start, f_end, seed=0, q=1.0):
    """Noise whose spectral center glides from f_start to f_end (crossfaded banks)."""
    n = int(dur * SR)
    src = noise(dur, seed)
    stages = 6
    out = np.zeros(n)
    for i in range(stages):
        t = i / (stages - 1)
        fc = f_start * (f_end / f_start) ** t
        bank = bandpass(src, max(30, fc / (1.6 * q)), fc * 1.6 * q, 1)
        # triangular weight centered at t
        pos = np.linspace(0, 1, n)
        w = np.clip(1 - np.abs(pos - t) * (stages - 1), 0, 1)
        out += bank * w
    return out


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[:len(p)] += p
    return out


def pad_to(x, n):
    if len(x) >= n:
        return x[:n]
    return np.concatenate([x, np.zeros(n - len(x))])


def place(buf, x, start):
    s = int(start * SR)
    e = min(len(buf), s + len(x))
    if s < len(buf):
        buf[s:e] += x[:e - s]


def reverb(x, delays=(0.09, 0.17, 0.29), decay=0.45, wet=0.35):
    out = x.copy()
    for d in delays:
        n = int(d * SR)
        tail = np.zeros(len(x))
        tail[n:] = x[:len(x) - n] * decay
        out += lowpass(tail, 2500, 1) * wet
    return out


# ------------------------------------------------------------------ SFX

def gen_sfx():
    # swing
    dur = 0.2
    n = int(dur * SR)
    x = sweep_noise(dur, 1800, 500, 1) * env_ad(n, 0.012, 2.2)
    x += sine(np.linspace(600, 250, n), dur) * env_ad(n, 0.01, 3.0) * 0.25
    write("sfx/swing.wav", x, 0.55)

    # cleave (bigger)
    dur = 0.3
    n = int(dur * SR)
    x = sweep_noise(dur, 2400, 380, 2) * env_ad(n, 0.02, 1.8)
    x += sine(np.linspace(160, 70, n), dur) * env_ad(n, 0.01, 3.0) * 0.5
    write("sfx/cleave.wav", x, 0.7)

    # whirlwind
    dur = 0.7
    n = int(dur * SR)
    base = sweep_noise(dur, 700, 1600, 3) * 0.6 + sweep_noise(dur, 1600, 600, 4) * 0.4
    t = tt(dur)
    am = 0.55 + 0.45 * np.sin(2 * np.pi * 11 * t)
    x = base * am * env_adsr(n, 0.05, 0.1, 0.8, 0.2)
    write("sfx/whirlwind.wav", x, 0.65)

    # hit flesh
    dur = 0.16
    n = int(dur * SR)
    x = sine(np.linspace(170, 55, n), dur) * env_ad(n, 0.002, 2.8) * 1.0
    x += lowpass(noise(dur, 5), 900, 2) * env_ad(n, 0.002, 4.0) * 0.8
    write("sfx/hit_flesh.wav", x, 0.8)

    # hit bone
    dur = 0.14
    n = int(dur * SR)
    x = sine(np.full(n, 950.0), dur) * env_ad(n, 0.001, 5.0) * 0.6
    x += sine(np.full(n, 1700.0), dur) * env_ad(n, 0.001, 6.0) * 0.3
    x += highpass(noise(dur, 6), 1200, 2) * env_ad(n, 0.001, 4.5) * 0.9
    x += sine(np.linspace(140, 70, n), dur) * env_ad(n, 0.002, 3.0) * 0.5
    write("sfx/hit_bone.wav", x, 0.7)

    # hurt
    dur = 0.24
    n = int(dur * SR)
    x = np.tanh(saw(np.linspace(230, 85, n), dur, 10) * 2.2) * env_ad(n, 0.004, 1.8)
    x += bandpass(noise(dur, 7), 300, 1400, 1) * env_ad(n, 0.003, 3.0) * 0.5
    write("sfx/hurt.wav", x, 0.7)

    # enemy die
    dur = 0.38
    n = int(dur * SR)
    x = np.tanh(saw(np.linspace(180, 45, n), dur, 8) * 1.8) * env_ad(n, 0.004, 1.5) * 0.8
    x += lowpass(noise(dur, 8), 700, 1) * env_ad(n, 0.003, 2.5) * 0.9
    write("sfx/enemy_die.wav", x, 0.7)

    # player die
    dur = 1.0
    n = int(dur * SR)
    x = sine(np.linspace(220, 38, n), dur) * env_ad(n, 0.01, 1.2) * 0.8
    x += np.tanh(saw(np.linspace(110, 30, n), dur, 8) * 1.5) * env_ad(n, 0.02, 1.5) * 0.6
    x += lowpass(noise(dur, 9), 400, 1) * env_ad(n, 0.05, 1.5) * 0.5
    write("sfx/player_die.wav", reverb(x, decay=0.5, wet=0.5), 0.75)

    # fire cast
    dur = 0.32
    n = int(dur * SR)
    x = sweep_noise(dur, 350, 1500, 10) * env_adsr(n, 0.03, 0.08, 0.7, 0.1)
    x += sine(np.linspace(90, 55, n), dur) * env_ad(n, 0.02, 2.0) * 0.6
    write("sfx/fire_cast.wav", x, 0.7)

    # explosion
    dur = 0.6
    n = int(dur * SR)
    x = sweep_noise(dur, 2200, 180, 11, 1.2) * env_ad(n, 0.004, 1.9) * 1.2
    x += sine(np.linspace(110, 38, n), dur) * env_ad(n, 0.003, 2.2) * 1.0
    x += np.tanh(noise(dur, 12) * 2.5) * env_ad(n, 0.002, 6.0) * 0.25
    write("sfx/explosion.wav", lowpass(x, 5000, 1), 0.9)

    # enemy cast
    dur = 0.28
    n = int(dur * SR)
    t = tt(dur)
    x = sweep_noise(dur, 400, 1300, 13) * (0.6 + 0.4 * np.sin(2 * np.pi * 18 * t)) * env_adsr(n, 0.02, 0.06, 0.7, 0.1)
    x += sine(np.linspace(160, 220, n), dur) * 0.2 * env_adsr(n, 0.02, 0.05, 0.5, 0.1)
    write("sfx/enemy_cast.wav", x, 0.6)

    # arrow
    dur = 0.13
    n = int(dur * SR)
    x = sine(np.linspace(620, 260, n), dur) * env_ad(n, 0.002, 3.0) * 0.6
    x += highpass(noise(dur, 14), 2000, 1) * env_ad(n, 0.001, 5.0) * 0.5
    write("sfx/arrow.wav", x, 0.55)

    # pickup
    dur = 0.14
    a = sine(np.full(int(0.06 * SR), 660.0), 0.06) * env_ad(int(0.06 * SR), 0.002, 1.5)
    b = sine(np.full(int(0.09 * SR), 990.0), 0.09) * env_ad(int(0.09 * SR), 0.002, 1.8)
    x = mix(pad_to(a, int(0.14 * SR)), np.concatenate([np.zeros(int(0.05 * SR)), b]))
    write("sfx/pickup.wav", x, 0.5)

    # gold
    dur = 0.2
    x = mix(
        sine(np.full(int(dur * SR), 1760.0), dur) * env_ad(int(dur * SR), 0.001, 4.0) * 0.5,
        np.concatenate([np.zeros(int(0.04 * SR)), sine(np.full(int(0.16 * SR), 2637.0), 0.16) * env_ad(int(0.16 * SR), 0.001, 5.0) * 0.4]),
        np.concatenate([np.zeros(int(0.08 * SR)), sine(np.full(int(0.12 * SR), 3520.0), 0.12) * env_ad(int(0.12 * SR), 0.001, 5.0) * 0.3]),
    )
    write("sfx/gold.wav", x, 0.45)

    # potion
    dur = 0.4
    n = int(dur * SR)
    x = np.zeros(n)
    for i, (f0, f1) in enumerate(((520, 300), (460, 270), (380, 230))):
        m = int(0.1 * SR)
        g = sine(np.linspace(f0, f1, m), 0.1) * env_ad(m, 0.005, 1.5) * (0.8 - i * 0.12)
        place(x, g, 0.03 + i * 0.1)
    x += highpass(noise(dur, 15), 1500, 1) * env_adsr(n, 0.05, 0.1, 0.3, 0.2) * 0.12
    write("sfx/potion.wav", x, 0.55)

    # level up
    dur = 0.9
    n = int(dur * SR)
    x = np.zeros(n)
    for i, f in enumerate((440.0, 554.37, 659.25, 880.0)):
        m = int(0.3 * SR)
        g = (sine(f, 0.3) + 0.35 * sine(f * 2, 0.3) + 0.2 * square(f, 0.3, 0.5)) * env_ad(m, 0.004, 2.2) * (0.7 + i * 0.08)
        place(x, g, i * 0.1)
    x = reverb(x, decay=0.4, wet=0.4)
    write("sfx/levelup.wav", x, 0.6)

    # equip
    dur = 0.13
    n = int(dur * SR)
    x = sine(np.full(n, 1250.0), dur) * env_ad(n, 0.001, 5.0) * 0.6 + sine(np.full(n, 2480.0), dur) * env_ad(n, 0.001, 6.0) * 0.35
    x += highpass(noise(dur, 16), 2500, 1) * env_ad(n, 0.001, 6.0) * 0.4
    write("sfx/equip.wav", x, 0.5)

    # ui click / hover
    dur = 0.05
    n = int(dur * SR)
    write("sfx/ui_click.wav", square(np.full(n, 880.0), dur, 0.5) * env_ad(n, 0.001, 2.5) * 0.6 + sine(np.full(n, 1320.0), dur) * env_ad(n, 0.001, 3.0) * 0.4, 0.35)
    dur = 0.035
    n = int(dur * SR)
    write("sfx/ui_hover.wav", sine(np.full(n, 1480.0), dur) * env_ad(n, 0.001, 3.0), 0.22)

    # error
    dur = 0.16
    x = np.zeros(int(dur * SR))
    for i in range(2):
        m = int(0.06 * SR)
        place(x, square(np.full(m, 170.0), 0.06, 0.5) * env_ad(m, 0.002, 1.5) * 0.7, i * 0.08)
    write("sfx/error.wav", lowpass(x, 1200, 1), 0.45)

    # stairs
    dur = 0.8
    n = int(dur * SR)
    x = sweep_noise(dur, 900, 200, 17) * env_adsr(n, 0.1, 0.2, 0.5, 0.3) * 0.8
    for i, f in enumerate((220.0, 174.61, 146.83)):
        m = int(0.35 * SR)
        place(x, sine(f, 0.35) * env_ad(m, 0.01, 1.8) * 0.35, 0.1 + i * 0.16)
    write("sfx/stairs.wav", reverb(x, decay=0.4, wet=0.4), 0.65)

    # boss roar
    dur = 1.15
    n = int(dur * SR)
    t = tt(dur)
    f = 62 - 14 * (t / dur) + 4 * np.sin(2 * np.pi * 7 * t)
    x = np.tanh(saw(f, dur, 14) * 3.0) * env_adsr(n, 0.08, 0.2, 0.75, 0.35)
    x += bandpass(noise(dur, 18), 120, 700, 1) * env_adsr(n, 0.06, 0.2, 0.6, 0.35) * 0.7
    x = reverb(x, decay=0.5, wet=0.5)
    write("sfx/boss_roar.wav", lowpass(x, 2600, 1), 0.85)

    # boss slam
    dur = 0.6
    n = int(dur * SR)
    x = sine(np.linspace(95, 30, n), dur) * env_ad(n, 0.003, 2.0) * 1.2
    x += sweep_noise(dur, 1400, 120, 19) * env_ad(n, 0.004, 2.4) * 0.9
    write("sfx/boss_slam.wav", lowpass(x, 3500, 1), 0.95)

    # chest open
    dur = 0.4
    n = int(dur * SR)
    x = bandpass(noise(dur, 20), 400, 1200, 1) * env_adsr(n, 0.05, 0.1, 0.4, 0.2) * 0.4
    x += sine(np.linspace(180, 260, n), dur) * env_adsr(n, 0.04, 0.1, 0.5, 0.2) * 0.3
    for i, f in enumerate((1046.5, 1318.5, 1568.0, 2093.0)):
        m = int(0.14 * SR)
        place(x, sine(f, 0.14) * env_ad(m, 0.002, 3.0) * 0.3, 0.16 + i * 0.05)
    write("sfx/chest_open.wav", reverb(x, decay=0.35, wet=0.3), 0.6)

    # select / target
    dur = 0.07
    n = int(dur * SR)
    write("sfx/select.wav", sine(np.linspace(700, 1000, n), dur) * env_ad(n, 0.002, 2.0), 0.35)


# ------------------------------------------------------------------ music

def midi(n):
    return 440.0 * 2 ** ((n - 69) / 12.0)


def gen_dungeon_loop(name="dungeon.wav", bars=8, bar_len=6.0, seed=5, dark=True):
    rng = np.random.default_rng(seed)
    total = bars * bar_len
    n = int(total * SR)
    buf = np.zeros(n)
    t = np.arange(n) / SR

    # --- drone (integer cycles over loop => seamless) ---
    def cyc_f(f):
        return round(f * total) / total
    drone = (np.sin(2 * np.pi * cyc_f(36.71) * t) * 0.5
             + np.sin(2 * np.pi * cyc_f(55.0) * t + 0.4) * 0.32
             + np.sin(2 * np.pi * cyc_f(73.42) * t + 1.1) * 0.28
             + np.sin(2 * np.pi * cyc_f(73.9) * t) * 0.14)
    lfo = 0.72 + 0.28 * np.sin(2 * np.pi * (2 / total) * t)
    buf += drone * lfo * 0.32

    # --- wind ---
    wind = lowpass(noise(total, seed + 1), 420, 2)
    wind *= 0.5 + 0.5 * np.sin(2 * np.pi * (3 / total) * t + 0.7)
    buf += wind * 0.16

    # --- pad chords: Dm, Bb, Gm, A (repeat) ---
    chords = [
        (50, 53, 57),   # D3 F3 A3
        (46, 50, 53),   # Bb2 D3 F3
        (43, 46, 50),   # G2 Bb2 D3
        (45, 49, 52),   # A2 C#3 E3
    ]
    for b in range(bars):
        ch = chords[b % 4]
        dur = bar_len
        m = int(dur * SR)
        seg = np.zeros(m)
        tt_ = np.arange(m) / SR
        for k, note in enumerate(ch):
            f = midi(note)
            vib = 1 + 0.003 * np.sin(2 * np.pi * 0.25 * tt_ + k)
            ph = 2 * np.pi * f * np.cumsum(vib) / SR
            seg += (np.sin(ph) * 0.6 + np.sin(2 * ph) * 0.2 + np.sin(3 * ph) * 0.08) * (0.8 - k * 0.1)
        env = np.minimum(1, np.minimum(tt_ / 1.6, (dur - tt_) / 1.8))
        env = np.clip(env, 0, 1) ** 1.4
        seg *= env * 0.11
        place(buf, seg, b * bar_len)

    # --- sparse bells / plucks ---
    scale = [62, 65, 67, 69, 72, 74, 77, 79, 81, 84]  # D minor pentatonic-ish
    for b in range(bars):
        for step in range(4):
            if rng.random() < 0.42:
                note = scale[rng.integers(0, len(scale))]
                f = midi(note)
                m = int(1.6 * SR)
                tm = np.arange(m) / SR
                bell = (np.sin(2 * np.pi * f * tm) + 0.4 * np.sin(2 * np.pi * f * 2.01 * tm) + 0.2 * np.sin(2 * np.pi * f * 3.02 * tm)) * np.exp(-tm * 3.2)
                bell[:int(0.004 * SR)] *= np.linspace(0, 1, int(0.004 * SR))
                bell *= 0.16 if dark else 0.2
                start = b * bar_len + step * (bar_len / 4) + rng.uniform(-0.05, 0.05)
                place(buf, bell, max(0, start))
                # echo
                place(buf, lowpass(bell, 2200, 1) * 0.4, max(0, start + 0.34))
    buf = reverb(buf, delays=(0.23, 0.41, 0.67), decay=0.4, wet=0.3)
    # loop-safe: fade edges very slightly
    fade = int(0.02 * SR)
    buf[:fade] *= np.linspace(0, 1, fade)
    buf[-fade:] *= np.linspace(1, 0, fade)
    write(name, buf, 0.72)


def gen_title_loop():
    gen_dungeon_loop("title.wav", bars=6, bar_len=6.5, seed=21, dark=False)


def gen_boss_loop():
    bpm = 132
    beat = 60.0 / bpm
    bars = 16
    total = bars * 4 * beat
    n = int(total * SR)
    buf = np.zeros(n)

    # kick on 1 and 3 (+ syncopation), snare on 2 and 4, hats on 8ths
    for b in range(bars * 4):
        start = b * beat
        if b % 4 in (0, 2) or (b % 8 == 7):
            m = int(0.22 * SR)
            tm = np.arange(m) / SR
            kick = np.sin(2 * np.pi * (95 * np.exp(-tm * 14) + 42) * tm) * np.exp(-tm * 16)
            kick[:int(0.002 * SR)] *= np.linspace(0, 1, int(0.002 * SR))
            place(buf, kick * 0.62, start)
        if b % 4 in (1, 3):
            m = int(0.16 * SR)
            tm = np.arange(m) / SR
            sn = bandpass(noise(0.16, 1000 + b), 700, 4200, 1) * np.exp(-tm * 22)
            place(buf, sn * 0.26, start)
        # hats
        m = int(0.04 * SR)
        tm = np.arange(m) / SR
        hat = highpass(noise(0.04, 2000 + b), 6000, 1) * np.exp(-tm * 90)
        place(buf, hat * (0.1 if b % 2 else 0.06), start)
        place(buf, hat * 0.05, start + beat * 0.5)

    # bass ostinato in D minor: D2 D2 D3 C3 | D2 D2 F2 E2 ... (8th notes)
    pattern = [38, 38, 50, 48, 38, 38, 41, 40, 38, 38, 50, 48, 43, 43, 45, 45]
    for b in range(bars):
        for i, note in enumerate(pattern):
            f = midi(note - 12 if note > 45 else note)
            dur = beat * 0.46
            m = int(dur * SR)
            tm = np.arange(m) / SR
            g = np.tanh(saw(f, dur, 10) * 2.0) * 0.5 + np.sin(2 * np.pi * f * tm) * 0.4
            g *= np.exp(-tm * 6) * np.clip(tm / 0.005, 0, 1)
            place(buf, lowpass(g, 520, 2) * 0.33, b * 4 * beat + i * beat * 0.5)

    # pad chords every 4 bars: Dm, Bb, Gm, A
    chords = [(50, 53, 57), (46, 50, 53), (43, 46, 50), (45, 49, 52)]
    for c in range(4):
        dur = 4 * 4 * beat
        m = int(dur * SR)
        tm = np.arange(m) / SR
        seg = np.zeros(m)
        for k, note in enumerate(chords[c]):
            f = midi(note)
            seg += np.sin(2 * np.pi * f * tm + k) * 0.6 + np.sin(2 * np.pi * f * 2 * tm) * 0.15
        env = np.clip(np.minimum(tm / 0.6, (dur - tm) / 0.8), 0, 1)
        place(buf, seg * env * 0.075, c * 4 * 4 * beat)

    # lead arpeggio (quiet, 16th) in second half
    arp = [74, 77, 81, 77, 74, 77, 79, 77, 74, 77, 81, 86, 84, 81, 79, 77]
    for b in range(bars):
        if b % 2 == 0:
            for i, note in enumerate(arp):
                f = midi(note)
                dur = beat * 0.22
                m = int(dur * SR)
                tm = np.arange(m) / SR
                g = (square(f, dur, 0.25) * 0.35 + np.sin(2 * np.pi * f * tm) * 0.5) * np.exp(-tm * 12)
                g[:int(0.003 * SR)] *= np.linspace(0, 1, int(0.003 * SR))
                place(buf, g * 0.085, b * 4 * beat + i * beat * 0.25)

    # drone
    t = np.arange(n) / SR
    cyc_f = lambda f: round(f * total) / total
    buf += (np.sin(2 * np.pi * cyc_f(36.71) * t) * 0.5 + np.sin(2 * np.pi * cyc_f(55) * t) * 0.3) * 0.18
    buf = reverb(buf, delays=(0.18, 0.37), decay=0.35, wet=0.18)
    fade = int(0.01 * SR)
    buf[:fade] *= np.linspace(0, 1, fade)
    buf[-fade:] *= np.linspace(1, 0, fade)
    write("boss.wav", buf, 0.78)


def main():
    os.makedirs(OUT, exist_ok=True)
    gen_sfx()
    gen_dungeon_loop()
    gen_title_loop()
    gen_boss_loop()
    print("audio generated:", len(os.listdir(os.path.join(OUT, "sfx"))), "sfx")


if __name__ == "__main__":
    main()
