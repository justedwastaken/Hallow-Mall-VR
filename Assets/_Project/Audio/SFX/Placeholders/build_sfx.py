"""Placeholder SFX generator for Hollow Mall.

Synthesizes 16-bit mono 44.1 kHz WAV placeholders using only the Python
standard library (wave, struct, math, random).

Run from anywhere:
    python build_sfx.py

Output layout (relative to this file):
    Gore/       gore_arm_rip_01..03, gore_head_rip_01..02, bone_snap_01..02,
                jaw_rip_01, torso_split_01, blood_drip_01..03
    Heartbeat/  heartbeat_01..02
    Ambience/   ambience_hvac_loop (60 s seamless), ambience_muzak_creepy
"""

import math
import os
import random
import struct
import wave

SR = 44100
TAU = 2.0 * math.pi
ROOT = os.path.dirname(os.path.abspath(__file__))
DIRS = {name: os.path.join(ROOT, name) for name in ("Gore", "Heartbeat", "Ambience")}


# ---------------------------------------------------------------- utilities

def one_pole_lp(xs, cutoff):
    """Simple one-pole low-pass filter."""
    a = 1.0 - math.exp(-TAU * cutoff / SR)
    out = []
    y = 0.0
    for x in xs:
        y += a * (x - y)
        out.append(y)
    return out


def highpass(xs, cutoff):
    return [x - l for x, l in zip(xs, one_pole_lp(xs, cutoff))]


def white(n, rng):
    return [rng.uniform(-1.0, 1.0) for _ in range(n)]


def random_mod(n, rng, block, lo, hi, smooth=80.0):
    """Random stepped envelope, smoothed, for squelchy wet modulation."""
    vals = []
    while len(vals) < n:
        vals.extend([rng.uniform(lo, hi)] * block)
    return one_pole_lp(vals[:n], smooth)


def mix(*tracks):
    n = max(len(t) for t in tracks)
    out = [0.0] * n
    for track in tracks:
        for i, v in enumerate(track):
            out[i] += v
    return out


def place(track, seconds, total):
    """Add a track into a buffer of `total` samples starting at `seconds`."""
    buf = [0.0] * total
    start = int(seconds * SR)
    for i, v in enumerate(track):
        j = start + i
        if j < total:
            buf[j] += v
    return buf


def normalize(xs, peak):
    m = max(abs(x) for x in xs) or 1.0
    g = peak / m
    return [x * g for x in xs]


def write_wav(path, samples, peak=0.85):
    xs = normalize(samples, peak)
    frames = bytearray()
    pack = struct.Struct("<h").pack
    for s in xs:
        v = int(max(-1.0, min(1.0, s)) * 32767)
        frames += pack(v)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(bytes(frames))


# ---------------------------------------------------------------- primitives

def thump(dur, f0, f1, tau, rng, noise=0.0, drive=1.0):
    """Pitch-dropped sine thump with a fast attack and exponential decay."""
    n = int(dur * SR)
    out = []
    phase = 0.0
    for i in range(n):
        t = i / SR
        f = f1 + (f0 - f1) * math.exp(-t / (dur * 0.28))
        phase += TAU * f / SR
        env = (1.0 - math.exp(-t / 0.002)) * math.exp(-t / tau)
        s = math.sin(phase)
        if noise:
            s += noise * rng.uniform(-1.0, 1.0)
        out.append(drive * env * s)
    return out


def crack(rng, amp=1.0, tau=0.006, cutoff=1800.0):
    """Sharp transient crack: high-passed noise with a very short decay."""
    dur = 0.06
    n = int(dur * SR)
    xs = highpass(white(n, rng), cutoff)
    out = []
    for i in range(n):
        t = i / SR
        out.append(amp * xs[i] * math.exp(-t / tau))
    out[0] += amp * 0.8  # single-sample click
    return out


def wet_tear(dur, rng, brightness=1800.0, tau=0.3, amp=1.0):
    """Band-passed noise with squelchy random modulation and a long decay."""
    n = int(dur * SR)
    noise = white(n, rng)
    hi = one_pole_lp(noise, brightness)
    lo = one_pole_lp(noise, brightness * 0.12)
    band = [h - l for h, l in zip(hi, lo)]
    mod = random_mod(n, rng, int(SR * 0.018), 0.25, 1.0, smooth=90.0)
    out = []
    for i in range(n):
        t = i / SR
        env = (1.0 - math.exp(-t / 0.008)) * math.exp(-t / tau)
        out.append(amp * band[i] * mod[i] * env)
    return out


def squelch_burst(rng, dur=0.12, amp=0.5):
    """Short wet squelch accent."""
    n = int(dur * SR)
    noise = white(n, rng)
    band = [h - l for h, l in zip(one_pole_lp(noise, 2500), one_pole_lp(noise, 300))]
    mod = random_mod(n, rng, int(SR * 0.01), 0.1, 1.0, smooth=120.0)
    out = []
    for i in range(n):
        t = i / SR
        out.append(amp * band[i] * mod[i] * math.exp(-t / (dur * 0.35)))
    return out


def render_rip(dur, rng, brightness, tear_tau, thump_f0, thump_tau, accents):
    """Common gore recipe: wet tear + low thump + crack + squelch accents."""
    total = int(dur * SR)
    parts = [
        place(wet_tear(dur, rng, brightness=brightness, tau=tear_tau), 0.0, total),
        place(thump(0.4, thump_f0, 35, thump_tau, rng, noise=0.22), rng.uniform(0.02, 0.08), total),
        place(crack(rng, amp=0.9, tau=0.01), rng.uniform(0.03, 0.12), total),
    ]
    for _ in range(accents):
        parts.append(
            place(
                squelch_burst(rng, dur=rng.uniform(0.08, 0.2), amp=rng.uniform(0.3, 0.7)),
                rng.uniform(0.0, dur * 0.6),
                total,
            )
        )
    return mix(*parts)


# ---------------------------------------------------------------- gore events

def arm_rip(rng):
    return render_rip(
        rng.uniform(0.6, 1.0), rng,
        brightness=rng.uniform(1400, 2400), tear_tau=rng.uniform(0.18, 0.3),
        thump_f0=rng.uniform(90, 120), thump_tau=0.09,
        accents=rng.randint(1, 3),
    )


def head_rip(rng):
    dur = rng.uniform(1.5, 1.9)
    total = int(dur * SR)
    parts = [
        place(wet_tear(dur, rng, brightness=rng.uniform(900, 1600), tau=dur * 0.35), 0.0, total),
        place(thump(0.5, rng.uniform(70, 95), 30, 0.18, rng, noise=0.28), rng.uniform(0.02, 0.08), total),
        place(crack(rng, amp=1.0, tau=0.012), rng.uniform(0.04, 0.14), total),
        place(crack(rng, amp=0.6, tau=0.008), rng.uniform(0.3, 0.7), total),
    ]
    for _ in range(rng.randint(2, 4)):
        parts.append(
            place(
                squelch_burst(rng, dur=rng.uniform(0.1, 0.25), amp=rng.uniform(0.4, 0.8)),
                rng.uniform(0.0, dur * 0.7),
                total,
            )
        )
    return mix(*parts)


def bone_snap(rng):
    total = int(0.5 * SR)
    parts = [
        place(crack(rng, amp=1.0, tau=rng.uniform(0.004, 0.007), cutoff=rng.uniform(2000, 3200)), 0.0, total),
        place(crack(rng, amp=0.5, tau=0.003), rng.uniform(0.01, 0.03), total),
        place(thump(0.18, 140, 60, 0.05, rng, noise=0.15), 0.0, total),
        place(squelch_burst(rng, dur=0.08, amp=0.35), 0.02, total),
    ]
    return mix(*parts)


def jaw_rip(rng):
    total = int(0.8 * SR)
    parts = [
        place(wet_tear(0.8, rng, brightness=2200, tau=0.3), 0.0, total),
        place(thump(0.3, 100, 45, 0.08, rng, noise=0.2), 0.03, total),
        place(crack(rng, amp=0.8), 0.06, total),
    ]
    for _ in range(3):
        parts.append(place(squelch_burst(rng, amp=0.5), rng.uniform(0.0, 0.5), total))
    return mix(*parts)


def torso_split(rng):
    dur = 2.0
    total = int(dur * SR)
    parts = [
        place(wet_tear(dur, rng, brightness=1500, tau=0.9), 0.0, total),
        place(wet_tear(dur, rng, brightness=700, tau=1.1), 0.1, total),
        place(thump(0.6, 80, 30, 0.2, rng, noise=0.3), 0.08, total),
    ]
    for _ in range(4):
        parts.append(place(crack(rng, amp=rng.uniform(0.4, 0.9), tau=0.008), rng.uniform(0.1, 1.6), total))
        parts.append(
            place(
                squelch_burst(rng, dur=rng.uniform(0.15, 0.3), amp=rng.uniform(0.4, 0.8)),
                rng.uniform(0.0, 1.5),
                total,
            )
        )
    return mix(*parts)


def blood_drip(rng):
    total = int(0.5 * SR)
    parts = []
    for k, when in enumerate((0.0, rng.uniform(0.15, 0.3))):
        f0 = rng.uniform(700, 1300) / (1 + k)
        f1 = rng.uniform(180, 320) / (1 + k)
        n = int(0.25 * SR)
        plop = []
        phase = 0.0
        for i in range(n):
            t = i / SR
            f = f1 + (f0 - f1) * math.exp(-t / 0.02)
            phase += TAU * f / SR
            env = (1.0 - math.exp(-t / 0.001)) * math.exp(-t / 0.045)
            plop.append(math.sin(phase) * env)
        tick = [
            v * 0.3 * math.exp(-i / SR / 0.006)
            for i, v in enumerate(highpass(white(int(0.02 * SR), rng), 2500))
        ]
        parts.append(place(mix(plop, tick), when, total))
    return mix(*parts)


# ---------------------------------------------------------------- heartbeat

def heartbeat(rng, hard=False):
    total = int(1.0 * SR)
    lub = thump(0.3, 95 if hard else 80, 40, 0.06 if hard else 0.075, rng, noise=0.1)
    dub = thump(0.26, 75 if hard else 65, 34, 0.05, rng, noise=0.08)
    gap = 0.26 if hard else 0.30
    body = one_pole_lp(mix(place(lub, 0.0, total), place(dub, gap, total)), 260)
    room = [v * 0.01 for v in one_pole_lp(white(total, rng), 400)]
    return mix(body, room)


# ---------------------------------------------------------------- ambience

def hvac_loop(seconds=60, xfade=2.0):
    """Low brown-noise hum + 60 Hz drone, crossfaded into a seamless loop."""
    rng = random.Random(777)
    L = int(seconds * SR)
    F = int(xfade * SR)
    n = L + F

    brown = []
    b = 0.0
    for _ in range(n):
        b = 0.996 * b + 0.04 * rng.uniform(-1.0, 1.0)
        brown.append(b)
    brown = highpass(one_pole_lp(brown, 260), 18)

    x = []
    for i in range(n):
        t = i / SR
        wob = 0.75 + 0.25 * math.sin(TAU * t / 11.0) * math.sin(TAU * t / 4.7 + 1.3)
        drone = (
            math.sin(TAU * 60.0 * t) * 0.50
            + math.sin(TAU * 120.0 * t) * 0.18
            + math.sin(TAU * 59.3 * t) * 0.14
            + math.sin(TAU * 180.0 * t) * 0.06
        )
        drone *= 1.0 + 0.2 * math.sin(TAU * t / 9.0)
        x.append(brown[i] * 0.9 * wob + drone * 0.28)
    x = one_pole_lp(x, 2000)
    x = normalize(x, 0.55)

    out = x[:L]
    for i in range(F):
        w = i / F
        out[i] = x[i] * w + x[L + i] * (1.0 - w)
    return out


def muzak_creepy():
    """Slow minor-key sine melody with vibrato, detune, pad and echo."""
    rng = random.Random(4242)
    note_dur = 1.15
    seq = [69, 72, 76, 74, 72, 71, 69, 67, 64, 69, 72, 76, 79, 77, 76, 74, 72, 71, 69]
    total_s = note_dur * len(seq) + 3.0
    n = int(total_s * SR)
    buf = [0.0] * n

    for idx, midi in enumerate(seq):
        f = 440.0 * (2.0 ** ((midi - 69) / 12.0))
        start = int(idx * note_dur * SR)
        nn = int(note_dur * 1.9 * SR)
        for i in range(nn):
            j = start + i
            if j >= n:
                break
            t = i / SR
            vib = 1.0 + 0.0035 * math.sin(TAU * 4.6 * t + idx * 0.7) * min(1.0, t / 0.35)
            det = 1.0 + 0.0018 * math.sin(TAU * 0.27 * t + idx)
            s = (
                math.sin(TAU * f * vib * t)
                + 0.65 * math.sin(TAU * f * det * t + 1.1)
                + 0.10 * math.sin(TAU * 2.0 * f * t)
            )
            env = min(1.0, t / 0.07) * math.exp(-t / 0.85)
            buf[j] += 0.10 * s * env

    # Low minor drone pad underneath (A2 / E3 / A1).
    for i in range(n):
        t = i / SR
        env = min(1.0, t / 2.0) * min(1.0, (total_s - t) / 2.0)
        s = (
            math.sin(TAU * 110.0 * t) * 0.5
            + math.sin(TAU * 164.81 * t) * 0.25
            + 0.15 * math.sin(TAU * 55.0 * t)
        )
        buf[i] += 0.045 * s * env * (0.8 + 0.2 * math.sin(TAU * t / 6.0))

    # Cheap feedback echo for a haunted-room feel.
    d = int(0.36 * SR)
    for i in range(d, n):
        buf[i] += 0.30 * buf[i - d]
    return buf


# ---------------------------------------------------------------- main

def main():
    for d in DIRS.values():
        os.makedirs(d, exist_ok=True)

    jobs = []
    for i in range(1, 4):
        jobs.append(("Gore", f"gore_arm_rip_{i:02d}.wav", arm_rip, random.Random(10 + i), 0.85))
    for i in range(1, 3):
        jobs.append(("Gore", f"gore_head_rip_{i:02d}.wav", head_rip, random.Random(20 + i), 0.85))
    for i in range(1, 3):
        jobs.append(("Gore", f"bone_snap_{i:02d}.wav", bone_snap, random.Random(30 + i), 0.85))
    jobs.append(("Gore", "jaw_rip_01.wav", jaw_rip, random.Random(41), 0.85))
    jobs.append(("Gore", "torso_split_01.wav", torso_split, random.Random(51), 0.85))
    for i in range(1, 4):
        jobs.append(("Gore", f"blood_drip_{i:02d}.wav", blood_drip, random.Random(60 + i), 0.8))
    jobs.append(("Heartbeat", "heartbeat_01.wav", lambda r: heartbeat(r, False), random.Random(71), 0.9))
    jobs.append(("Heartbeat", "heartbeat_02.wav", lambda r: heartbeat(r, True), random.Random(72), 0.9))
    jobs.append(("Ambience", "ambience_hvac_loop.wav", lambda r: hvac_loop(), random.Random(81), 0.55))
    jobs.append(("Ambience", "ambience_muzak_creepy.wav", lambda r: muzak_creepy(), random.Random(82), 0.6))

    rows = []
    for sub, name, fn, rng, peak in jobs:
        samples = fn(rng)
        path = os.path.join(DIRS[sub], name)
        write_wav(path, samples, peak)
        rows.append((f"{sub}/{name}", len(samples) / SR, os.path.getsize(path)))

    width = max(len(r[0]) for r in rows)
    print(f"{'file':<{width}}  {'sec':>6}  {'KB':>7}  status")
    print("-" * (width + 22))
    all_ok = True
    for name, dur, size in rows:
        ok = size > 1024
        all_ok = all_ok and ok
        print(f"{name:<{width}}  {dur:6.2f}  {size / 1024:7.1f}  {'OK' if ok else 'TOO SMALL'}")
    print("-" * (width + 22))
    print(f"{len(rows)} files written, all > 1 KB: {all_ok}")


if __name__ == "__main__":
    main()
