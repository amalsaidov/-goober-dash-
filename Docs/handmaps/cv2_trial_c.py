# CONTENT-v2 · task 53 · TRIAL C «Валун горы» v3 — SNAKE per Kris's sketch 24.12 22:36
# (~/goober-diag/design/maplang/kris/route_sketch_2236.jpg): start TOP-LEFT, vertical switchbacks ↓↑↓↑ over the left half,
# a long pass → along the TOP, back ← along a LOWER tier, finish INSIDE the map, bottom-middle. Kris 22:37: «больше движений»
# → every loop has its own trick, never the same one twice in a row. Forks are shortcuts between snake loops.
#
#  y58
#  y46.5 START ┐       W2 ROPES→→(risky)   ┌col┐ C2 ═T1 windmills═╗ ROTOR gap │ crumbles ╗ TT2  ┌steps╗ TT3 ← conveyor ═╗
#        rock  │ L1    ┃══════════════W3   │zig│                  ║  (risky)  │          ║      │     ║                ║ drop
#  y34         │ drop  ┃L2 planks  L3 tilt │zag│                  ╚══ MT safe loop ════════════→ steps ↑              ║  ↓
#              │ spin  ┃ + WIND    planks  │ ↑ │ WHEEL                                                                ║
#  y21         │ blocks┃ lift ↑    ↓       │   │ (ride)        LT ←← saw rail ←← logs ←← crates ←←←←←←←←←←←← C3 landing
#  y 8         └ C1 ───╨──►──────╨──►──────┴───┘ wall │ C4 → koi water + SNAP CAROUSEL → FINISH │ rock
#
# Forks: F1 ropes over the L3 shaft from the W2 top (miss = fall into L3 = the safe loop) · F1b WIND lift beside the plank
# ladder (human fast lane) · F2 ride the rotor beam + crumble bridge (top) vs drop to the MT safe loop and climb the steps.
# Bots plan on static surfaces only (NavGraph): planks, tilt planks (rest pose), ledge column, MT loop, carousel slots.
# Convergence/checkpoints: C1 L1 bottom · L4 floor · C2 column top · MT steps · C3 LT landing · C4 bottom row.
# Single-jump steps 2.4–2.75 u; tiers ≥ 11 u apart (the boulder r 2.7 rolls under the tier above).
#
# Run: python3 Docs/handmaps/cv2_trial_c.py  → Assets/Resources/Maps/trial_c.json, then python3 Docs/handmaps/signs.py trial_c
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Maps/trial_c.json')
(GROUND, PLAT, WIND, KILL, CP, FIN, ROPE, CRUMBLE, WINDMILL, SAWRAIL, CRATE, PENDULUM, LAVA, BUMPER, WHEEL, SPIN, CONV,
 MILL, ROTOR, TILT, ONEWAY) = 0, 1, 12, 7, 8, 9, 10, 13, 22, 26, 29, 30, 33, 39, 40, 41, 42, 47, 48, 49, 50
SOLID = {GROUND, PLAT, CRUMBLE, CRATE, SPIN, CONV, ONEWAY}
blocks, decor, zones = [], [], []

def B(t, x0, x1, y0, y1, speed=2.0, distance=3.2, color="", beat=""):
    blocks.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex=color, beat=beat))
def C(t, cx, cy, w, h, speed=2.0, distance=0.0):
    blocks.append(dict(type=t, x=cx, y=cy, w=w, h=h, speed=speed, distance=distance, colorHex="", beat=""))
def ground(x0, x1, top, bot=None, th=1.2): B(GROUND, x0, x1, top - th if bot is None else bot, top)
def ledge(x0, x1, top): B(GROUND, x0, x1, top - 0.5, top)
def cp(x, top): B(CP, x - 0.2, x + 0.2, top, top + 5)
def D(p, x, y, s=1.0, d=0.35): decor.append(dict(piece=p, x=x, y=y, scale=s, depth=d))

FL, TT, MT, LT, BR = 8.0, 46.4, 34.0, 21.0, 8.0          # switchback floor · top tier · middle (safe) tier · lower tier · bottom row
# ── frame ────────────────────────────────────────────────────────────────────────────────────────────────
B(GROUND, -2, 0, -3, 62)                                  # left cliff
B(GROUND, 170, 172, -3, 62)                               # right cliff
# ── S0 START (top-left): a rock shelf, the crowd drops off its right edge ─────────────────────────────────
ground(0, 16, TT, bot=-3)
# ── L1 ↓ drop shaft (x 16..28): spin blocks snapping on the beat + a taiko bumper scatter the falling crowd ─
ground(16, 57.5, FL, bot=-3)                              # floor under L1/L2/L3 (one slab, the walls hang above it)
for cx, cy in ((20.5, 37.0), (24.8, 29.5), (20.0, 21.0)):
    C(SPIN, cx, cy, 2.2, 2.2, speed=1)
C(BUMPER, 24.5, 14.0, 1.8, 1.8)
B(GROUND, 28, 29.5, 12.0, 52.0)                           # W1 hangs: walk under it at the floor
cp(19, FL)                                                # C1
# ── L2 ↑ (x 29.5..42): bamboo one-way plank ladder (zigzag) — or the WIND lift on the right (fast lane) ───────
for k in range(1, 15):                                    # tops 10.4 … 41.6, 2.4 u apart (one jump each)
    top = FL + 2.4 * k
    if k % 2: B(ONEWAY, 29.5, 34.5, top - 0.35, top)
    else: B(ONEWAY, 33.5, 38.5, top - 0.35, top)
B(WIND, 38.8, 41.8, 11.0, 40.2, speed=13)                 # updraft from head height (walkers under it are not lifted)
B(ONEWAY, 38.5, 42.0, 41.25, 41.6)                         # lid over the lift: jump up through it
ground(42, 43.5, 41.6, bot=FL)                            # W2 (its top continues the ladder exit)
# F1 risky: two ropes over the L3 shaft, let go over W3 into L4 (a miss drops you into L3 = the safe loop)
for x in (47.0, 52.5):
    B(ROPE, x - 0.15, x + 0.15, 55.0 - 9.5, 55.0)
# ── L3 ↓ (x 43.5..56): three rocking tilt planks, zig → zag → down ──────────────────────────────────────────
C(TILT, 49.0, 33.0, 5.0, 0.6, speed=8, distance=20)
C(TILT, 53.0, 25.0, 5.0, 0.6, speed=-8, distance=20)
C(TILT, 47.5, 17.0, 5.0, 0.6, speed=8, distance=20)
B(GROUND, 56, 57.5, 12.0, 45.0)                           # W3 hangs (its top is too high to double-jump from W2)
# ── L4 ↑ (x 57.5..91.5): ride the lantern WHEEL, or climb the single-jump ledge column ───────────────────────
ground(57.5, 91.5, FL, bot=-3)
cp(60, FL)
WX, WY, WR = 67.5, 25.5, 8.5
B(WHEEL, WX - WR, WX + WR, WY - WR, WY + WR, speed=14, distance=6)
ledge(58.5, 63, 11.0); ledge(64, 71, 14.0)                # boarding steps (the bottom cabin passes 17)
ledge(74, 79.5, 34.4)                                     # wheel exit → hop onto the column (not over it: a roof kills the jump)
for k in range(1, 16):                                    # column: bamboo one-way planks 2.4 u apart, overlapping (solid ledges
    top = FL + 2.4 * k                                    # needed double jumps / bonked on the ledge above: a 20 s climb)
    if k % 2: B(ONEWAY, 80, 86, top - 0.35, top)
    else: B(ONEWAY, 85, 91.5, top - 0.35, top)
B(GROUND, 91.5, 93, -3, TT - 1.2)                         # column right wall (keeps the finish room shut)
# ── TOP TIER → : T1 windmills over the walkway ──────────────────────────────────────────────────────────────
ledge(86, 93, TT)                                         # thin over the column (a 1.2 slab bonked the k14 → k15 jump)
ground(93, 106, TT)
cp(89, TT)                                                # C2
for wx, sp in ((96.0, 1.7), (102.0, -1.7)):
    B(WINDMILL, wx - 2.3, wx + 2.3, TT + 2.55 - 0.2, TT + 2.55 + 0.2, speed=sp, distance=2)
# F2 risky: ride the turning beam over the gap, then the crumble bridge → TT2 → hop down onto the last step
C(ROTOR, 113.0, TT + 1.0, 10.0, 0.6, speed=16, distance=0)
for x in (120.0, 123.0, 126.0, 129.0):
    B(CRUMBLE, x, x + 2.8, TT - 0.5, TT, beat="cr:0.8:1.4")
ledge(132, 137, TT)                                       # TT2
# F2 safe: drop to the middle tier MT, run it, climb four steps back up
ground(104, 134, MT)
B(GROUND, 102, 104, MT - 1.2, TT - 1.2)                   # MT left wall: a drop off MT must not fall past the lower tier into the finish room
for i, (x0, x1) in enumerate(((134, 137), (137, 140), (140, 143), (143, 146))):
    ground(x0, x1, MT + 2.25 * (i + 1), bot=MT - 1.2)   # 36.25 / 38.5 / 40.75 / 43.0 (single jumps), then TT
cp(108, MT)
# TT3 → against a conveyor, a crate, then the drop at the right end
ground(146, 148, TT, bot=LT + 5)                            # pillar down to LT: no dropping off the last step under TT3
B(CONV, 148, 160, TT - 1.2, TT, speed=-2.0)
ground(160, 162, TT)
B(CRATE, 154.3, 155.7, TT, TT + 1.3)
# ── LOWER TIER ← : C3 landing, crates (the boulder smashes them), a swinging log, a spin-block hurdle, hole ────────
ground(124, 170, LT, bot=-3)                              # rock under the right half
ground(100, 124, LT)
cp(158, LT)                                               # C3
for c in (152.0, 146.0, 140.5):
    B(CRATE, c - 0.7, c + 0.7, LT, LT + 1.3)
PL = 9.0; PIV = LT + 1.0 + (PL - 0.4)
for px, ph in ((128.0, 0.15),):                          # one log (two jammed the crowd ~15 s and the boulder caught them)
    B(PENDULUM, px - 1.3, px + 1.3, PIV - PL, PIV, speed=2.4, distance=ph)
C(SPIN, 111.0, LT + 1.1, 2.2, 2.2, speed=1)                # spin-block hurdle (a floor saw jammed ~12 bots here and the boulder took them)
# ── BOTTOM ROW → : C4, koi water with the snap carousel, FINISH (inside, bottom-middle) ───────────────────────
ground(93, 99, BR, bot=-3)
cp(96, BR)                                                # C4
B(GROUND, 99, 114, -3, BR - 7.5)
B(LAVA, 99, 114, BR - 7.5, BR - 7.0 + 0.0 + 0.5, color="water")
C(MILL, 106.5, BR + 0.0, 9.0, 9.0, speed=-4)
ground(114, 124, BR, bot=-3)
B(GROUND, 124, 125.5, -3, LT - 1.2)                       # finish room right wall
FINX = 119.5
B(FIN, FINX - 0.25, FINX + 0.25, BR, BR + 6)

# ── auto-split floors under anything standing on them (NavGraph discards a covered surface) ────────────────
def rect(b): return (b['x'] - b['w'] / 2, b['x'] + b['w'] / 2, b['y'] - b['h'] / 2, b['y'] + b['h'] / 2)
def split_pass():
    out = []
    for b in blocks:
        if b['type'] not in (GROUND, PLAT, CONV):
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

# ── look: lantern night on the mountain ───────────────────────────────────────────────────────────────────
zones.append(dict(theme="sakura", x0=-3, y0=-5, x1=58, y1=62))
zones.append(dict(theme="town", x0=58, y0=-5, x1=93, y1=62))
zones.append(dict(theme="sakura", x0=93, y0=30, x1=173, y1=62))
zones.append(dict(theme="town", x0=93, y0=-5, x1=173, y1=30))
D('trees_1', 4, TT, .7, .35); D('props_0', 11, TT, .45, .25); D('props_1', 23, FL, .45, .25); D('props_0', 50, FL, .45, .25)
D('props_1', 76, FL, .45, .25); D('trees_3', 98, TT, .7, .3); D('props_0', 120, MT, .45, .25); D('trees_4', 152, TT, .7, .3)
D('props_1', 166, LT, .45, .25); D('props_0', 135, LT, .45, .25); D('props_1', 110, LT, .45, .25)
D('buildings_4', FINX + 1.5, BR, .8, .12); D('props_0', 95, BR, .45, .25)

L_ = dict(version=1, name="Boulder Mountain", author="Built-in", startX=8.0, startY=TT + 1.0, startSpan=14.0, theme="night",
          parSeconds=95, blocks=blocks, zones=zones, decor=decor)
json.dump(L_, open(OUT, 'w'))
print("trial_c.json", len(blocks), "blocks; world 0 .. 170 x -3 .. 62")
