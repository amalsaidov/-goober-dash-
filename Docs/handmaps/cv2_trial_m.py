# CONTENT-v2 · task 56 · TRIAL M «Ханами-мацури» (Hanami Matsuri) — the live round-1 map «Hanami Festival» (m7_hanami.py,
# 426 × 46 u strip, par 100 s) rebuilt by MAP_LANGUAGE rules + Kris's snake sketch 24.12 22:36. PREVIEW ONLY (?trial=M):
# the live root keeps hanami.json until Kris says «apply». Same identity: festival roofs, the pagoda wall-jump chimney,
# rope swings over the sakura canal, a lantern wheel, fireworks over the festival street, blink stalls, floor pistons,
# stepping stones over koi water, the torii finish.
#
#  y55  [TRAPDOOR balcony]
#  y42  ╲V╱ C1 → ┐                           ┌column┐C4 FIREWORKS street → BLINK stalls (risky) TT2 ┐ TT3 windmills ┐ drop
#       shelf    │ L1 ↓    ┌W1│L2 ↑ chimney ┃ ROPES →→ ↗ │      │                 ╲ MT ← pistons → steps ↑ ┘          │ tilt
#  y32           │ roofs   │  │  + ladder   ┃ (risky)    │ WHEEL│                                                   │ planks
#  y26           │ crumble │  │ ══deck C3══ W2   L3 ↓   W3 ride│ ↑                                                 │
#  y20           │         │  │             ┃  log       │      │          ← ← koi canal: stones + tilt planks ← crates ← log ← C5
#  y 6           └ C2 windmill ──► chimney/ladder ┘──►──────┴──►─┘ │ C6 → bumper → FINISH (inside, bottom-middle) │ rock
#
# Rules (MAP_LANGUAGE §3): box 190 × 62 u (7.4 × 4.3 screens; aspect 3 : 1 — one screen over R2 because the snake keeps the
# four ↑↓ loops side by side, Kris's sketch); direction changes ↓ → ↓ → ↑ → ↓ → ↑ → ↓ ← ↓ → (13); climbs 20 u (chimney /
# ladder) + 36 u (wheel / column, set piece); drops 36 u (roofs) / 20 u (log shaft) / 22 u (tilt shaft).
# Forks: F1 ropes over the log shaft from the deck onto W3 → board the wheel from its side (risky, ~3 s) vs drop + walk + steps;
# F2 blink stalls over the gap (beat timing, ~2 s) vs fall to MT (floor pistons) + 3 steps; L2 chimney vs ladder; L4 wheel vs column.
# Convergence/checkpoints: C1 funnel exit · C2 roofs bottom · C3 deck (chimney + ladder merge) · C4 column top · C5 tilt-shaft
# landing · C6 finish row. Falls are routes: ropes → log shaft, blink stalls → MT, tilt planks → lower tier.
# Bots: NavGraph plans static surfaces (ladder or chimney, column, MT, stones, tilt rest poses); ropes/wheel are human lines.
#
# Run: python3 Docs/handmaps/cv2_trial_m.py  → Assets/Resources/Maps/trial_m.json, then python3 Docs/handmaps/signs.py trial_m
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Maps/trial_m.json')
(GROUND, PLAT, WALL, KILL, CP, FIN, ROPE, CRUMBLE, WINDMILL, PUSHER, BLINK, CRATE, PENDULUM, FIREWORKS, LAVA, TRAP, BUMPER,
 WHEEL, TILT, ONEWAY) = 0, 1, 6, 7, 8, 9, 10, 13, 22, 23, 27, 29, 30, 37, 33, 38, 39, 40, 49, 50
SOLID = {GROUND, PLAT, WALL, CRUMBLE, BLINK, CRATE, ONEWAY, TRAP}
blocks, decor, zones = [], [], []

def B(t, x0, x1, y0, y1, speed=2.0, distance=3.2, color="", beat=""):
    blocks.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex=color, beat=beat))
def C(t, cx, cy, w, h, speed=2.0, distance=0.0):
    blocks.append(dict(type=t, x=cx, y=cy, w=w, h=h, speed=speed, distance=distance, colorHex="", beat=""))
def ground(x0, x1, top, bot=None, th=1.2): B(GROUND, x0, x1, top - th if bot is None else bot, top)
def ledge(x0, x1, top): B(GROUND, x0, x1, top - 0.5, top)
def cp(x, top): B(CP, x - 0.2, x + 0.2, top, top + 5)
def windmill(x, floor, sp): B(WINDMILL, x - 2.3, x + 2.3, floor + 2.55 - 0.2, floor + 2.55 + 0.2, speed=sp, distance=2)
def floor_piston(x, floor, top, period, phase): B(PUSHER, x - 0.6, x + 0.6, floor, top, speed=period, distance=phase)
def D(p, x, y, s=1.0, d=0.35): decor.append(dict(piece=p, x=x, y=y, scale=s, depth=d))

FL, DECK, TT, MT, LT, BR = 6.0, 26.0, 42.0, 32.0, 20.0, 6.0   # loop floor · L2 deck · top tier · middle (safe) · lower tier · finish row
# ── frame ────────────────────────────────────────────────────────────────────────────────────────────────
B(GROUND, -2, 0, -3, 59)
B(GROUND, 190, 192, -3, 59)
# ── START: trapdoor balcony → V-steps → 4 u exit onto the shelf (C1) ───────────────────────────────────────
B(TRAP, 2, 24, 54.5, 55)
for x0, x1, top in ((8.5, 10.5, 47.0), (6.5, 8.5, 48.6), (4.5, 6.5, 50.2), (0, 4.5, 51.8)):
    B(GROUND, x0, x1, TT, top)                             # left steps solid down to the shelf (no pocket under them)
for x0, x1, top in ((14.5, 16.5, 47.0), (16.5, 18.5, 48.6), (18.5, 20.5, 50.2), (20.5, 24.5, 51.8)):
    B(GROUND, x0, x1, 46.0, top)                           # right steps: 4 u headroom under them (the crowd runs right)
B(GROUND, 24.5, 25.5, 46.0, 59)                            # balcony right wall
ground(0, 24, TT, bot=-3)                                  # the shelf (rock down to the floor)
cp(13, TT)                                                 # C1
# ── L1 ↓ (x 24..36): two crumbling festival roofs zig-zag down, a windmill at the bottom ────────────────────
B(CRUMBLE, 24, 30.5, 31.5, 32.0, beat="cr:1.0:1.2")
B(CRUMBLE, 29.5, 35.5, 20.5, 21.0, beat="cr:1.0:1.2")
ground(24, 105.5, FL, bot=-3)                              # one floor slab under all four loops (walls hang above it)
windmill(31.0, FL, 1.7)
cp(26, FL)                                                 # C2
B(WALL, 36, 37.5, 12.0, 40.0)                              # W1 = the chimney's left wall (walk under it at the floor)
# ── L2 ↑ (x 37.5..51): pagoda wall-jump CHIMNEY (37.5..41.5) or the bamboo LADDER beside it, both to the deck ─
B(WALL, 41.5, 42.5, 12.0, DECK)                            # chimney right wall (lower → you leave over it onto the deck)
for k in range(1, 8):                                      # rungs 8.5 … 23.5, 2.5 u apart (one jump each), then the deck
    top = FL + 2.5 * k
    if k % 2: B(ONEWAY, 43.0, 47.5, top - 0.35, top)
    else: B(ONEWAY, 46.5, 51.0, top - 0.35, top)
B(ONEWAY, 42.5, 51.0, DECK - 0.35, DECK)                   # the deck (jump up through it)
ground(51, 52.5, DECK, bot=FL)                             # W2 (solid: no walking past L2 at the floor)
cp(47, DECK)                                               # C3
# F1 risky: three ropes over the log shaft from the deck; let go onto W3 and board the wheel from its side
for x in (56.0, 61.5, 67.0):
    B(ROPE, x - 0.15, x + 0.15, DECK + 0.5, DECK + 8.5)
# ── L3 ↓ (x 52.5..70.5): drop past one swinging log that sweeps the floor ──────────────────────────────────
PL = 7.0; PIV = FL + 1.0 + (PL - 0.4)
B(PENDULUM, 61.5 - 1.3, 61.5 + 1.3, PIV - PL, PIV, speed=3.5, distance=0.15)
B(GROUND, 70.5, 72, 12.0, DECK)                            # W3 hangs; its top = the rope landing next to the wheel
# ── L4 ↑ (x 72..105.5): ride the lantern WHEEL, or climb the bamboo column ─────────────────────────────────
WX, WY, WR = 82.0, 24.5, 8.0
B(WHEEL, WX - WR, WX + WR, WY - WR, WY + WR, speed=14, distance=6)
ledge(73, 77.5, 10.5); ledge(78.5, 85.5, 13.5)             # boarding steps (the bottom cabin passes 16.5)
ledge(88.5, 94, 33.0)                                      # wheel exit → onto the column
for k in range(1, 15):                                     # column rungs 8.4 … 39.6 (2.4 u, overlapping one-way planks)
    top = FL + 2.4 * k
    if k % 2: B(ONEWAY, 94, 100, top - 0.35, top)
    else: B(ONEWAY, 99.5, 105.5, top - 0.35, top)
B(GROUND, 105.5, 107, -3, TT - 1.2)                        # column right wall (keeps the finish row shut)
B(ONEWAY, 94, 107, TT - 0.35, TT)                          # column top (one-way: the k14 → top jump must not bonk)
cp(101, TT)                                                # C4
# ── TOP TIER → : FIREWORKS over the festival street ─────────────────────────────────────────────────────────
ground(107, 128, TT)
B(FIREWORKS, 109, 126.5, TT, TT + 7.5, speed=5)
# F2 risky: BLINK stalls over the gap (two groups swap every bar); a miss drops you onto MT (slower, not a death)
for i, x0 in enumerate((128.6, 132.6, 136.6, 140.6, 144.6)):
    B(BLINK, x0, x0 + 3.0, TT - 0.42, TT, speed=1, distance=i % 2)
ledge(148, 153, TT)                                        # TT2
# F2 safe: MT with a wave of floor pistons, then three steps back up
ground(126, 153, MT)
B(GROUND, 124.5, 126, MT - 1.2, TT - 1.2)                  # MT left wall: nobody drops off MT onto the lower tier (skip)
for i, u in enumerate((135.0, 139.5, 144.0)):
    floor_piston(u, MT, MT + 3.4, 2.4, round(2.4 - 0.6 * i, 2))
for i, (x0, x1) in enumerate(((153, 155.5), (155.5, 158), (158, 160.5))):
    ground(x0, x1, MT + 2.5 * (i + 1), bot=MT - 1.2)       # 34.5 / 37 / 39.5, then TT3 42
# TT3 → two windmills, then the drop at the right end
ground(160.5, 176, TT)
B(GROUND, 160.5, 162, LT + 4.0, TT - 1.2)                  # pillar: no walking off the last step under TT3
windmill(166.0, TT, 1.7); windmill(171.5, TT, -1.7)
# ── TILT SHAFT ↓ (x 176..190): two rocking planks break the fall ────────────────────────────────────────────
C(TILT, 181.0, 33.5, 5.0, 0.6, speed=8, distance=20)
C(TILT, 186.0, 27.0, 5.0, 0.6, speed=-8, distance=20)
# ── LOWER TIER ← : C5, crates, a swinging log, the koi canal (stones + tilt planks), the hole ─────────────────
B(GROUND, 152, 190, -3, LT)                                # rock under the right half
cp(185, LT)                                                # C5
for c in (178.0, 171.5):
    B(CRATE, c - 0.7, c + 0.7, LT, LT + 1.3)
PL2 = 8.0; PIV2 = LT + 1.0 + (PL2 - 0.4)
B(PENDULUM, 162.0 - 1.3, 162.0 + 1.3, PIV2 - PL2, PIV2, speed=3.5, distance=0.6)
B(GROUND, 132, 152, -3, LT - 3.5)                          # canal bed (rock)
B(LAVA, 132, 152, LT - 3.5, LT - 3.0, color="water")
B(GROUND, 148.0, 150.0, LT - 3.5, LT)                      # stone
C(TILT, 144.5, LT - 0.3, 3.2, 0.6, speed=-8, distance=16)  # rocking stepping planks
C(TILT, 139.5, LT - 0.3, 3.2, 0.6, speed=8, distance=16)
B(GROUND, 134.0, 136.0, LT - 3.5, LT)                      # stone
ground(114, 132, LT)                                       # left bank (the finish row is under it)
B(CRATE, 124.3, 125.7, LT, LT + 1.3)
# ── FINISH ROW → (x 107..132): C6, a taiko bumper over the path, the torii finish ─────────────────────────
ground(107, 132, BR, bot=-3)
cp(109.5, BR)                                              # C6
C(BUMPER, 118.5, BR + 3.3, 1.6, 1.6)
FINX = 127.5
B(FIN, FINX - 0.25, FINX + 0.25, BR, BR + 6)

# ── auto-split floors under anything standing on them (NavGraph discards a covered surface) ────────────────
def rect(b): return (b['x'] - b['w'] / 2, b['x'] + b['w'] / 2, b['y'] - b['h'] / 2, b['y'] + b['h'] / 2)
def split_pass():
    out = []
    for b in blocks:
        if b['type'] not in (GROUND, PLAT):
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

# ── look: festival at sunset (sakura loops, town top street, sakura lower tier) ────────────────────────
zones.append(dict(theme="sakura", x0=-3, y0=-5, x1=72, y1=60))
zones.append(dict(theme="town", x0=72, y0=-5, x1=107, y1=60))
zones.append(dict(theme="town", x0=107, y0=30, x1=193, y1=60))   # not "hanami": the vermilion family turns ALL thick rock into big cream shoji slabs
zones.append(dict(theme="sakura", x0=107, y0=-5, x1=193, y1=30))
D('buildings_4', 12.5, TT, .8, .15); D('trees_1', 3, TT, .7, .35); D('props_0', 20, TT, .45, .25)
D('props_1', 33, FL, .45, .25); D('trees_0', 48, DECK, .6, .3); D('props_0', 58, FL, .45, .25); D('trees_2', 66, FL, .7, .3)
D('props_1', 75, FL, .45, .25); D('trees_3', 112, TT, .7, .3); D('props_0', 120, TT, .45, .25); D('props_1', 150, TT, .45, .25)
D('trees_4', 174, TT, .7, .3); D('props_0', 140, MT, .45, .25); D('props_1', 188, LT, .45, .25); D('trees_1', 166, LT, .7, .3)
D('props_0', 128, LT, .45, .25); D('trees_0', 117, LT, .6, .3); D('buildings_4', FINX + 1.0, BR, .8, .12); D('props_1', 113, BR, .45, .25)

L_ = dict(version=1, name="Hanami Matsuri", author="Built-in", startX=13.0, startY=TT + 14.0, startSpan=9.0, theme="sunset",
          parSeconds=60, blocks=blocks, zones=zones, decor=decor)
json.dump(L_, open(OUT, 'w'))
print("trial_m.json", len(blocks), "blocks; world 0 .. 190 x -3 .. 59")
