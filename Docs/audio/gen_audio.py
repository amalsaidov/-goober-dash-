#!/usr/bin/env python3
"""SAKURA DASH procedural audio: chiptune-ish SFX + a Japanese-scale (in-scale) music loop.
Writes 22.05 kHz mono 16-bit WAVs into Assets/Resources/Audio/."""
import numpy as np, os, wave
SR = 22050
OUT = os.path.expanduser("~/UnityProjects/Goober Dash/Assets/Resources/Audio")
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)

def t(d): return np.arange(int(SR * d)) / SR
def env(n, a=0.005, r=0.1, d=None):
    e = np.ones(n); A = max(1, int(SR * a)); e[:A] = np.linspace(0, 1, A)
    R = max(1, int(SR * r)); R = min(R, n); e[-R:] *= np.linspace(1, 0, R) ** 2
    return e
def sq(f, tt, duty=0.5): return np.where((np.cumsum(np.broadcast_to(f, tt.shape) / SR) % 1) < duty, 1.0, -1.0)
def sine(f, tt): return np.sin(2 * np.pi * np.cumsum(np.broadcast_to(f, tt.shape) / SR))
def tri(f, tt): ph = np.cumsum(np.broadcast_to(f, tt.shape) / SR) % 1; return 4 * np.abs(ph - 0.5) - 1
def noise(n): return rng.uniform(-1, 1, n)
def lp(x, a=0.2):
    y = np.zeros_like(x); acc = 0.0
    for i, v in enumerate(x): acc += a * (v - acc); y[i] = acc
    return y
def save(name, x, gain=0.8):
    x = np.asarray(x, float); m = np.max(np.abs(x)) or 1; x = x / m * gain
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype(np.int16).tobytes())

# ── SFX ──
d = t(0.16); save("jump", sq(np.linspace(330, 720, d.size), d, 0.25) * env(d.size, r=0.08) * 0.6)
d = t(0.2);  save("djump", (sq(np.linspace(520, 1100, d.size), d, 0.125) * 0.5 + sine(np.linspace(1040, 2200, d.size), d) * 0.3) * env(d.size, r=0.1))
d = t(0.07); save("land", lp(noise(d.size), 0.08) * env(d.size, 0.001, 0.06), 0.5)
d = t(0.28); f = np.where(d < 0.07, 988, 1319); save("coin", sq(f, d, 0.5) * env(d.size, r=0.18) * 0.5, 0.55)
d = t(0.5);  save("shield", (sine(np.linspace(300, 900, d.size), d) + 0.5 * sine(np.linspace(600, 1800, d.size), d) + 0.3 * tri(np.linspace(450, 1350, d.size), d)) * env(d.size, 0.02, 0.3), 0.6)
d = t(0.35); save("shield_pop", (lp(noise(d.size), 0.5) * 0.6 + sine(np.linspace(1200, 300, d.size), d)) * env(d.size, 0.001, 0.3), 0.6)
d = t(0.6);  save("boost", (sq(np.linspace(200, 900, d.size), d, 0.5) * 0.4 + lp(noise(d.size), 0.3) * 0.4) * env(d.size, 0.01, 0.35), 0.55)
def loopable(x, xf=0.25):
    """crossfade the tail into the head so a looping AudioSource never pulses to silence"""
    X = int(SR * xf); y = x.copy(); y[:X] = x[:X] * np.linspace(0, 1, X) + x[-X:] * np.linspace(1, 0, X); return y[:-X]
d = t(1.45); w = lp(noise(d.size), 0.05) * (0.75 + 0.25 * np.sin(2 * np.pi * (1 / 1.2) * d)); save("wind", loopable(w), 0.5)
d = t(0.75); save("zip", loopable(lp(noise(d.size), 0.15) * 0.5 + sq(220, d, 0.5) * 0.12), 0.5)
d = t(0.45); save("death", (sq(np.linspace(600, 90, d.size), d, 0.5) * 0.6 + lp(noise(d.size), 0.4) * 0.3 * np.exp(-d * 8)) * env(d.size, 0.001, 0.2), 0.6)
d = t(0.35); save("crumble", lp(noise(d.size), 0.12) * (np.abs(np.sin(2 * np.pi * 18 * d)) ** 2) * env(d.size, 0.001, 0.25), 0.55)
d = t(0.18); save("bounce", sine(np.linspace(180, 620, d.size), d) * env(d.size, 0.001, 0.12) + 0.2 * sq(np.linspace(180, 620, d.size), d, 0.5) * env(d.size, 0.001, 0.12), 0.65)
d = t(0.5);  save("speed", (sq(np.linspace(400, 1600, d.size), d, 0.25) * 0.3 + lp(noise(d.size), 0.5) * 0.25) * env(d.size, 0.005, 0.3), 0.5)
d = t(0.4);  save("checkpoint", np.concatenate([sq(784, t(0.09), 0.5) * env(int(SR * .09), r=.03), sq(1175, t(0.3), 0.5) * env(int(SR * .3), r=.25)]) * 0.5, 0.5)
d = t(0.12); save("beep", sq(660, d, 0.5) * env(d.size, 0.002, 0.05), 0.5)
d = t(0.5);  save("go", (sq(1320, d, 0.5) * 0.5 + sq(660, d, 0.25) * 0.3) * env(d.size, 0.002, 0.35), 0.55)
d = t(0.06); save("click", sq(1500, d, 0.5) * env(d.size, 0.001, 0.05), 0.35)
# finish fanfare: in-scale arpeggio up + chord
notes = [587.33, 698.46, 880.0, 1174.66]
parts = []
for n in notes: dd = t(0.11); parts.append((sq(n, dd, 0.5) * 0.5 + tri(n * 2, dd) * 0.3) * env(dd.size, 0.002, 0.05))
dd = t(0.9); chord = sum(sq(n, dd, 0.25) for n in (587.33, 880.0, 1174.66)) / 3 * env(dd.size, 0.002, 0.7)
save("finish", np.concatenate(parts + [chord]), 0.6)

# ── MUSIC: ~25 s loop, D "in" scale (D Eb G A C), koto plucks + taiko-ish kick + pad ──
BPM = 104; beat = 60 / BPM; bars = 12; L = int(SR * beat * 4 * bars)
mus = np.zeros(L)
def koto(freq, dur):
    n = int(SR * dur); tt = np.arange(n) / SR
    x = (np.sin(2 * np.pi * freq * tt) + 0.5 * np.sin(2 * np.pi * freq * 2.01 * tt) + 0.25 * np.sin(2 * np.pi * freq * 3.02 * tt))
    return x * np.exp(-tt * 5.5) * np.minimum(1, tt / 0.003)
def add(x, start):
    s = int(start * SR); e = min(L, s + x.size); mus[s:e] += x[:e - s]
scale = [293.66, 311.13, 392.0, 440.0, 523.25, 587.33, 622.25, 783.99, 880.0]
mel = [5, 4, 3, 2, 3, None, 2, 1, 0, None, 2, 3, 4, 3, 2, None,
       3, 4, 5, 7, 6, None, 5, 4, 3, 4, 3, 2, 1, None, 0, None]
step = beat / 2
for rep in range(bars * 8 // len(mel) + 1):
    for i, k in enumerate(mel):
        tm = (rep * len(mel) + i) * step
        if tm >= L / SR - 0.5 or k is None: continue
        add(koto(scale[k], 1.2) * 0.35, tm)
# bass drone pattern + taiko
for b in range(bars * 4):
    tm = b * beat
    if b % 4 in (0, 2):
        n = int(SR * 0.35); tt = np.arange(n) / SR
        add(np.sin(2 * np.pi * (70 + 60 * np.exp(-tt * 30)) * tt) * np.exp(-tt * 9) * 0.9, tm)
    if b % 2 == 1:
        n = int(SR * 0.08); add(lp(noise(n), 0.6) * np.exp(-np.arange(n) / SR * 40) * 0.25, tm)
    root = [146.83, 146.83, 196.0, 130.81][(b // 8) % 4]
    n = int(SR * beat); tt = np.arange(n) / SR
    add((np.sin(2 * np.pi * root * tt) * 0.18 + np.sin(2 * np.pi * root * 1.5 * tt) * 0.08) * np.minimum(1, tt / 0.05) * np.exp(-tt * 1.5), tm)
# seamless loop: crossfade the tail into the head
X = int(SR * 0.3); mus[:X] = mus[:X] * np.linspace(0, 1, X) + mus[-X:] * np.linspace(1, 0, X); mus = mus[:-X]
save("music", lp(mus, 0.55), 0.7)
# ── added 2026-12-19 (review): shove + dash (after the music so its rng stream is unchanged) ──
d = t(0.22); save("bonk", (sine(np.linspace(220, 70, d.size), d) * 0.9 + lp(noise(d.size), 0.35) * 0.5 * np.exp(-d * 30) + sq(np.linspace(440, 160, d.size), d, 0.5) * 0.15) * env(d.size, 0.001, 0.15), 0.75)
d = t(0.24); save("dash", (lp(noise(d.size), 0.25) * np.linspace(1, 0.2, d.size) * 0.7 + sine(np.linspace(900, 300, d.size), d) * 0.2) * env(d.size, 0.003, 0.15), 0.5)
print("audio ok", len(os.listdir(OUT)))
