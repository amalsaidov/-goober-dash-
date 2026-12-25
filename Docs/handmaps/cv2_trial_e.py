# CONTENT-v2 · task 55 · TRIAL E «Гравитационный двор» v2 (Gravity Courtyard) — rebuilt by MAP_LANGUAGE rules, same
# identity as v1 (cv2_trial_e_v1.py): gravity flips (run on the ceiling, holes = jump «down») + the crown brawl (80 s timer,
# top half by crown seconds). Folded like the v3 snake: start TOP-LEFT, → along the top, drop, ← along the middle tier with a
# MIRRORED flip (GravFlip speed < 0), drop into the inner courtyard, bottom-middle.
#
#  y59  [TRAPDOOR balcony]                                                                          right
#  y55   ╲ V-steps ╱   ┌ceiling A (2 holes)─────────┐                                                 cliff
#  y46   C1 ★1 slot▼ ▲pad  FLIP A → → → → → → → ▼pad T2 C2 ★2  windmills ╗ TILT planks (risky) ╗ C3 ┐ shaft
#  y39       ledge ROPES ×5 (risky, human)       steps↑              trench ← conveyor (safe) ╝    │ spin
#  y33   NET (safe) →→→→→→→→→→→→→→→→→→→→→→→→→→→→→→┘   ┌ceiling B (2 holes)─────────────┐            │ blocks
#  y24   rock                         C5 ◄ landing  ▼pad ← ← ← FLIP B ← ← ← ← ← pad▲  crates  log  C4 ◄ bumper
#  y15                                    │drop     ╞════════ lava (under the flip) ═══╡
#  y 4                                    └► COURTYARD ★3  bumper  windmill  bumper ★4  (hidden finish steers bots)
#
# Rules (MAP_LANGUAGE §3): box 162 × 63 u (6.3 × 4.4 screens); leader ≈ 45 s to the yard; direction changes ↓ → ↓ → ↓ ← ↓ →;
# forks A (ceiling flip / ropes / net), B (tilt planks / trench against a conveyor), descent drop; convergence C1 funnel exit,
# C2 T2, C3 shaft top, C4 shaft bottom, C5 flip B landing, the courtyard. Falls are routes: ropes → net, tilt planks → trench.
# Deviations: R4 «≥ 2 screens of climb» — this map's vertical is the gravity flips (falling UP 10 u ×2) + 3 drops (13/22/20 u);
# the sky over a ceiling hole and the lava under flip B send you to the checkpoint (they are the flip's own hazards).
# Bots: NavGraph links each flip (pad floor → landing floor), plans tilt planks at their rest pose, never rides ropes.
#
# Run: python3 Docs/handmaps/cv2_trial_e.py  → Assets/Resources/Maps/trial_e.json, then python3 Docs/handmaps/signs.py trial_e
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Maps/trial_e.json')
(GROUND, WALL, KILL, CP, FIN, ROPE, WINDMILL, CRATE, PENDULUM, LAVA, CROWN, GRAV, TRAP, BUMPER, SPIN, CONV, TILT) = \
    0, 6, 7, 8, 9, 10, 22, 29, 30, 33, 35, 36, 38, 39, 41, 42, 49
SOLID = {GROUND, WALL, CRATE, SPIN, CONV, TRAP}
blocks, decor, zones = [], [], []

def B(t, x0, x1, y0, y1, speed=2.0, distance=3.2, color="", beat=""):
    blocks.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex=color, beat=beat))
def C(t, cx, cy, w, h, speed=2.0, distance=0.0):
    blocks.append(dict(type=t, x=cx, y=cy, w=w, h=h, speed=speed, distance=distance, colorHex="", beat=""))
def ground(x0, x1, top, bot=None, th=1.2): B(GROUND, x0, x1, top - th if bot is None else bot, top)
def ledge(x0, x1, top): B(GROUND, x0, x1, top - 0.5, top)
def cp(x, top): B(CP, x - 0.2, x + 0.2, top, top + 5)
def crown(x, top, order): B(CROWN, x - 0.5, x + 0.5, top, top + 0.9, speed=order)
def D(p, x, y, s=1.0, d=0.35): decor.append(dict(piece=p, x=x, y=y, scale=s, depth=d))

T, NET, M, Y = 46.0, 33.0, 24.0, 4.0                       # top tier · rope net · middle tier · courtyard floor
# ── frame ────────────────────────────────────────────────────────────────────────────────────────────────
B(GROUND, -2, 0, -3, 63)
B(GROUND, 160, 162, -3, 63)
# ── START: trapdoor balcony → V-steps → 4 u exit onto the top tier (C1) ────────────────────────────────────
B(TRAP, 2, 24, 58.5, 59)
for x0, x1, top in ((8.5, 10.5, 51.0), (6.5, 8.5, 52.6), (4.5, 6.5, 54.2), (0, 4.5, 55.8)):
    B(GROUND, x0, x1, T, top)                              # solid to the floor: no dead-end pocket (a crown holder fled
                                                           # into it and 31 bots brawled there all round)                           # left steps (the crowd walks down to the exit; no overlaps:
for x0, x1, top in ((14.5, 16.5, 51.0), (16.5, 18.5, 52.6), (18.5, 20.5, 54.2), (20.5, 24.5, 55.8)):
    B(GROUND, x0, x1, 50.0, top)                           # a covered surface is dropped) · right steps, 4 u headroom under
B(GROUND, 24.5, 25.5, 50.0, 63)                            # balcony right wall (ends before the slot: a clean jump over it)
ground(0, 26, T)                                           # top tier left part (the rope ledge hangs under its right end)
ground(28.5, 32.9, T)                                      # pad floor (the slot 26..28.5 drops to the rope ledge)
cp(18, T)                                                  # C1
crown(22.0, T, 1)
# ── FORK A: FLIP A over the abyss (main) · ROPES from the ledge (risky, human) · NET under them (safe) ───────
B(GRAV, 30, 78, T, 56)                                     # up-pad 30..32.6 on the floor, down-pad 75.4..78 under the ceiling
for x0, x1 in ((29.5, 44.0), (46.5, 60.0), (63.5, 78.5)):
    B(WALL, x0, x1, 56, 57.5)                              # ceiling slabs, holes 44..46.5 and 60..63.5
B(KILL, 28, 80, 61, 65)                                    # the sky over the ceiling (fell UP through a hole)
ledge(23, 34, 39.5)                                        # rope take-off (under the top tier)
for x in (37.0, 42.5, 48.0, 53.5, 59.0):
    B(ROPE, x - 0.15, x + 0.15, 45.5 - 8.0, 45.5)
ground(0, 64, NET, bot=NET - 1.2)                          # the net: a miss = a slower walk, never a death
B(GROUND, 0, 23, NET, T - 1.2)                             # rock between the net and the top tier (left)
for i, (x0, x1) in enumerate(((64, 67), (67, 70), (70, 73), (73, 76))):
    ground(x0, x1, NET + 2.6 * (i + 1), bot=NET - 1.2)     # 35.6 / 38.2 / 40.8 / 43.4 → T2 46
# ── T2: C2, crown 2, two windmills ──────────────────────────────────────────────────────────────────────────
ground(76, 100, T)
B(GROUND, 76, 79.5, 34.0, T - 1.2)                         # T2 left column down to ceiling B (no drop past the steps)
cp(80, T)                                                  # C2
crown(85.0, T, 2)
for wx, sp in ((91.0, 1.7), (97.0, -1.7)):
    B(WINDMILL, wx - 2.3, wx + 2.3, T + 2.55 - 0.2, T + 2.55 + 0.2, speed=sp, distance=2)
# ── FORK B: rocking TILT planks over the trench (risky) · the trench against a conveyor (safe) ─────────────
TR = 40.0
ground(100, 104, TR)
B(CONV, 104, 128, TR - 1.2, TR, speed=-2.0)
ground(128, 131, 42.2, bot=TR - 1.2); ground(131, 134, 44.2, bot=TR - 1.2)   # 2.2 / 2.0 / 1.8 u (3 u rises piled the crowd)
for k, cx in enumerate((105.0, 112.0, 119.0, 126.0)):
    C(TILT, cx, T + 0.3 * (k % 2), 5.0, 0.6, speed=8 if k % 2 == 0 else -8, distance=18)
ground(134, 142, T, bot=28.0)                              # pillar: the middle tier runs on under it
cp(137, T)                                                 # C3
# ── SHAFT ↓ (x 142..160): spin blocks snapping on the beat + a taiko bumper ────────────────────────────────
for cx, cy in ((147.0, 40.5), (153.5, 35.0), (147.5, 30.0)):
    C(SPIN, cx, cy, 2.2, 2.2, speed=1)
C(BUMPER, 155.0, 26.4, 1.8, 1.8)
# ── MIDDLE TIER ← : C4, crates + one swinging log, then FLIP B (mirrored: run ← on the ceiling) over lava ──
ground(121, 160, M, bot=-3)                                # also the courtyard's right wall
cp(157, M)                                                 # C4
# (no crate under the T pillar: jumping it bonked the 28 u ceiling and stacked 25 bots there)
PL = 9.0; PIV = M + 1.0 + (PL - 0.4)
B(PENDULUM, 129.7, 132.3, PIV - PL, PIV, speed=2.4, distance=0.15)   # clear of the T pillar (x ≥ 134)
B(CRATE, 125.6, 127.0, M, M + 1.3)
B(GRAV, 80, 124, M, 34, speed=-1)                          # up-pad 121.4..124, down-pad 80..82.6
for x0, x1 in ((79.5, 93.0), (95.5, 108.5), (111.5, 124.5)):
    B(WALL, x0, x1, 34, 35.5)                              # ceiling slabs, holes 93..95.5 and 108.5..111.5
B(KILL, 78, 126, 36.6, 38.4)                               # the sky over ceiling B
B(GROUND, 82.6, 121, 13.0, 14.5)                           # lava basin = the courtyard's roof
B(LAVA, 82.6, 121, 14.5, 15.5)
ground(58, 83, M)                                          # flip B landing
cp(76, M)                                                  # C5
# ── COURTYARD (bottom-middle): drop off the landing's left end; crowns 3–4, bumpers, a low windmill ───────
B(GROUND, 0, 52, -3, NET - 1.2)                            # the mountain under the net
B(GROUND, 52, 54, -3, NET - 1.2)                           # courtyard left wall
ground(54, 121, Y, bot=-3)
crown(68.0, Y, 3); crown(104.0, Y, 4)
C(BUMPER, 79.0, Y + 1.2, 1.8, 1.8); C(BUMPER, 97.0, Y + 1.2, 1.8, 1.8)
B(WINDMILL, 88 - 2.3, 88 + 2.3, Y + 2.55 - 0.2, Y + 2.55 + 0.2, speed=1.5, distance=2)
B(FIN, 111.75, 112.25, Y, Y + 6)                           # hidden on a crown map: only steers the bots in

# ── auto-split floors under anything standing on them (NavGraph discards a covered surface) ────────────────
def rect(b): return (b['x'] - b['w'] / 2, b['x'] + b['w'] / 2, b['y'] - b['h'] / 2, b['y'] + b['h'] / 2)
def split_pass():
    out = []
    for b in blocks:
        if b['type'] not in (GROUND, CONV):
            out.append(b); continue
        x0, x1, y0, y1 = rect(b)
        cuts = []
        for o in blocks:
            if o is b or o['type'] not in SOLID: continue
            a0, a1, b0, b1 = rect(o)
            if a1 <= x0 + 0.05 or a0 >= x1 - 0.05: continue
            if b0 < y1 + 1.3 and b1 > y1 + 0.02 and b0 >= y1 - 0.05:
                cuts.append((max(a0, x0), min(a1, x1)))
        if not cuts or x1 - x0 < 1.0:
            out.append(b); continue
        cuts.sort(); xs = [x0]
        for c0, c1 in cuts: xs += [c0, c1]
        xs.append(x1)
        xs = sorted(set(round(v, 3) for v in xs))
        for i in range(len(xs) - 1):
            if xs[i + 1] - xs[i] < 0.05: continue
            nb = dict(b); nb['x'] = (xs[i] + xs[i + 1]) / 2; nb['w'] = xs[i + 1] - xs[i]
            out.append(nb)
    return out
blocks[:] = split_pass()

# ── look: lantern night; shrine roofs over the flips, sakura in the courtyard ─────────────────────────────
zones.append(dict(theme="town", x0=-3, y0=40, x1=30, y1=64))
zones.append(dict(theme="shrine", x0=30, y0=28, x1=80, y1=64))
zones.append(dict(theme="sakura", x0=80, y0=40, x1=163, y1=64))
zones.append(dict(theme="shrine", x0=58, y0=16, x1=163, y1=40))
zones.append(dict(theme="town", x0=-3, y0=-5, x1=58, y1=28))
zones.append(dict(theme="sakura", x0=58, y0=-5, x1=163, y1=16))
D('props_0', 3, T, .45, .25); D('trees_1', 12, T, .6, .35); D('props_1', 81.5, T, .45, .25); D('trees_3', 139, T, .6, .3)
D('props_0', 40, NET, .45, .25); D('props_1', 55, NET, .45, .25); D('props_0', 150, M, .45, .25); D('props_1', 64, M, .45, .25)
D('trees_4', 60, Y, .7, .3); D('buildings_4', 86, Y, .55, .12); D('trees_2', 116, Y, .6, .3); D('props_0', 74, Y, .45, .25)

L_ = dict(version=1, name="Flip Courtyard", author="Built-in", startX=13.0, startY=60.0, startSpan=9.0, theme="night",
          parSeconds=45, blocks=blocks, zones=zones, decor=decor)
json.dump(L_, open(OUT, 'w'))
print("trial_e.json", len(blocks), "blocks; world 0 .. 160 x -3 .. 63")
