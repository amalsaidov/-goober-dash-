# CONTENT-v2 · task 60 · FLAGSHIP «Hanami Shrine» (Храм ханами) — Kris 25.12 01:41: «главная карта — самая сложная,
# многоаспектная, много секций, бежать долго». Built from MAPGEN concept 1 (~/goober-diag/design/mapgen/1_hanami_shrine.png)
# with Kris's snake rule (22:36): the route folds over the whole map and the finish is INSIDE, bottom-middle.
#
#   y52  ┌──────[ START balcony = trapdoor ]──────┐          ROPES ←←←← (risky)   C3 ┐
#   y51  │                                        │      catwalk ←← crumble (safe)  │ column
#   y38  R1 ←← conveyor (saw over a hole) ←←  HALL: taiko bumpers + prayer wheels   │ ledges ↑
#   y30  R2 →→ crates + floor saw →→        ┃ SPIN-BLOCK descent ↓                 │ + bells
#   y22  ←← R3 low windmills ←←            ROW A ←← movers over spikes ←←  WHEEL   │ (safe)
#   y14  R4 →→ blink planks over spikes   ROW B →→ swinging logs →→      (ride,   │
#   y16                                    ROW C ←← spin stones → FINISH  risky)  │
#   y 4  bank →→ KOI POND: lily pads under 4-arm mills →→→→→→→→→→→→→→ right bank ─┘
#
# Every loop has its own trick (never the same twice in a row). Forks: R1 hole (risky drop) vs row end; wheel (fast, timed)
# vs ledge column with bells; ropes over the gap vs crumble catwalk under them. Bots plan only on static surfaces (NavGraph):
# the wheel cabins and the trapdoor carry NavSkip, so bots climb the column and run the catwalk — the human can take the
# risky lines. Floors under anything standing on them are split automatically (NavGraph drops a covered surface).
#
# Run: python3 Docs/handmaps/cv2_trial_h.py  → Assets/Resources/Maps/trial_h.json
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Maps/trial_h.json')
(GROUND, PLATFORM, MOVH, BOUNCE, WALL, KILL, CP, FIN, ROPE, CRUMBLE, WINDMILL, SAWARM, SAWRAIL, BLINK, CRATE, PENDULUM,
 LAVA, TRAP, BUMPER, WHEEL, SPIN, CONV) = 0, 1, 2, 4, 6, 7, 8, 9, 10, 13, 22, 25, 26, 27, 29, 30, 33, 38, 39, 40, 41, 42
SOLID = {GROUND, PLATFORM, WALL, CRUMBLE, BLINK, CRATE, SPIN, CONV}
blocks, decor, zones = [], [], []

def B(t, x0, x1, y0, y1, speed=2.0, distance=3.2, color=""):
    blocks.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex=color))
def ground(x0, x1, top, th=1.2): B(GROUND, x0, x1, top - th, top)
def ledge(x0, x1, top): B(GROUND, x0, x1, top - 0.5, top)
def cp(x, top): B(CP, x - 0.2, x + 0.2, top, top + 5)
def spikes(x0, x1, top): B(GROUND, x0, x1, top - 1.0, top); B(KILL, x0, x1, top, top + 0.8)
def D(p, x, y, s=1.0, d=0.35): decor.append(dict(piece=p, x=x, y=y, scale=s, depth=d))

# ── frame ───────────────────────────────────────────────────────────────────────────────────────────────
B(GROUND, -3, 0, -2, 60)                          # left cliff
B(GROUND, 200, 203, -2, 60)                       # right cliff
# ── Z1 START balcony: trapdoor over the hall ────────────────────────────────────────────────────────────
B(TRAP, 88, 112, 51.5, 52)
B(GROUND, 86, 88, 50.5, 55.5); B(GROUND, 112, 114, 50.5, 55.5)       # balcony posts
B(GROUND, 78, 86, 50.5, 51.5); B(GROUND, 114, 124, 50.5, 51.5)       # hall roof beams
# ── Z2 HALL (floor 38): taiko bumpers scatter the drop, prayer wheels over the heads ──────────────────────
HF = 38.0
ground(78, 122, HF, 1.5)
B(GROUND, 122, 124, HF - 1.5, 51.5)               # hall right wall (the descent lane is behind it)
for bx, by in ((93.0, 45.5), (107.0, 45.5), (100.0, 42.8), (86.0, 46.5), (114.0, 46.5)):
    B(BUMPER, bx - 0.9, bx + 0.9, by - 0.9, by + 0.9)
B(WINDMILL, 82.0 - 2.4, 82.0 + 2.4, 43.6 - 0.22, 43.6 + 0.22, speed=1.6, distance=3)
B(WINDMILL, 118.0 - 2.4, 118.0 + 2.4, 43.6 - 0.22, 43.6 + 0.22, speed=-1.6, distance=3)
cp(80, HF)
# ── Z3 CASCADE (left third), four rows, each its own trick ─────────────────────────────────────────────
R1, R2, R3, R4, BANK = 38.0, 30.0, 22.0, 14.0, 4.0
# R1 ← conveyor; a hole with a saw arm over it = risky drop to R2 (skips half a row)
B(CONV, 14, 44, R1 - 1.2, R1, speed=-2.0)
B(CONV, 47.5, 78, R1 - 1.2, R1, speed=-2.0)
B(SAWARM, 45.75 - 2.3, 45.75 + 2.3, 41.2 - 0.5, 41.2 + 0.5, speed=1.4, distance=1)
# R2 → crates and a saw riding the floor
ground(0, 58, R2)
B(CRATE, 12.3, 13.7, R2, R2 + 1.3); B(CRATE, 41.3, 42.7, R2, R2 + 1.3); B(CRATE, 50.3, 51.7, R2, R2 + 1.3)
B(SAWRAIL, 20, 34, R2, R2 + 0.3, speed=3.6, distance=0)
cp(15, R2)
# R3 ← two low prayer wheels sweeping the floor
ground(6, 66, R3)
B(GROUND, 66, 67.5, R3 - 1.2, R1 - 1.2)          # R3 is closed on the right up to R1 (its top was a stepping stone from R2 to the pond)
B(WINDMILL, 48 - 2.3, 48 + 2.3, R3 + 2.55 - 0.2, R3 + 2.55 + 0.2, speed=1.7, distance=2)
B(WINDMILL, 28 - 2.3, 28 + 2.3, R3 + 2.55 - 0.2, R3 + 2.55 + 0.2, speed=-1.7, distance=2)
cp(59, R3)
# R4 → crumbling planks over spikes (they crack under you: keep running)
ground(0, 20, R4)
for x in (21.0, 26.5, 32.0, 37.5):
    B(CRUMBLE, x, x + 3, R4 - 0.5, R4)
spikes(20, 43, 10.0)
ground(43, 60, R4)
cp(6, R4)
# bank under the cascade
ground(0, 62, BANK, 6.0)
cp(61, BANK)
# ── Z4 KOI POND →: lily pads under 4-arm mills; water = back to the checkpoint ───────────────────────────
B(LAVA, 62, 148, -3, 1.2, color="water")
pads = [65, 70.5, 76, 81.5, 87, 92.5, 98, 109, 114.5, 120, 125.5, 131, 136.5, 142, 146]
for x in pads: B(PLATFORM, x - 1.1, x + 1.1, 2.6, 3.0)
ground(101, 106, 3.0, 1.6)                        # island with a checkpoint
cp(103.5, 3.0)
for i, x in enumerate((78.75, 95.25, 111.75, 128.25, 144.5)):
    B(WINDMILL, x - 3.2, x + 3.2, 8.2 - 0.25, 8.2 + 0.25, speed=1.0 if i % 2 == 0 else -1.0, distance=4)   # over the heads: a jump at the wrong beat gets batted
ground(148, 200, BANK, 6.0)
cp(152, BANK)
# ── Z5 WHEEL climb ↑ (fork B): ride the lantern wheel, or the ledge column with bells ────────────────────
WX, WY, WR = 166.0, 24.0, 12.0
B(WHEEL, WX - WR, WX + WR, WY - WR, WY + WR, speed=14, distance=6)
ledge(155, 159, 7.0); ledge(160, 170, 9.5)        # boarding steps (cabin floor passes 12.0 at the bottom)
ledge(177, 185, 37.0)                             # wheel exit → joins the column
cp(181, 37.0)
for k in range(1, 17):                            # column: single-jump zigzag, 2.75 u per step (L 6.75, R 9.5 ... R 48)
    top = 4.0 + 2.75 * k
    if k % 2 == 0: ledge(192.5, 198, top)
    else: ledge(186.5, 191.5, top)
# (a bell swinging across the column jammed 20 bots on one ledge for a minute → the column stays the plain safe line)
# ── C3 at the top-right, then Z6 ← along the top (fork C) ────────────────────────────────────────────────
TOP = 50.75
ledge(168, 191.5, TOP)
cp(188, TOP)
for x in (163.0, 157.0, 151.0, 145.0):            # ropes from the sakura branch (risky, fast)
    B(ROPE, x - 0.15, x + 0.15, 58.5 - 4.5, 58.5)
LT = 50.5
ledge(128, 138, LT)                               # landing over the descent (the hole on its left drops you in)
cp(134, LT)
# safe catwalk under the ropes (crates to hop); it ends at a pillar you climb, then the landing
CW = 45.0
ledge(139.5, 167, CW)
B(CRATE, 149.3, 150.7, CW, CW + 1.3); B(CRATE, 158.3, 159.7, CW, CW + 1.3)
B(GROUND, 138, 139.5, 30.0, 48.0)                 # pillar: catwalk 45 → 48 → landing 50.5
B(GROUND, 136.5, 138, 38.0, LT - 0.5)             # inner column: nobody drops past the zigzag
# ── Z7 ZIGZAG down behind the hall: F1 → hop the spin blocks, F2 ← against a conveyor, drop to row A ──────
ledge(124, 134, 44.0)
B(SPIN, 128.2, 130.4, 44.0, 46.2, speed=1)
B(CONV, 128, 136.5, 38.0 - 0.8, 38.0, speed=2.2)
# ── inner court: ROW A ←, ROW B →, ROW C ← → FINISH (centre bottom) ─────────────────────────────────────
RA, RB, RC = 30.0, 22.0, 16.0
B(GROUND, 78, 80, RC - 1.2, HF - 1.5)             # court left wall (holds the hall floor)
ground(116, 138, RA); ground(84, 100, RA)
B(MOVH, 111.5 - 1.5, 111.5 + 1.5, RA - 0.4, RA, speed=1.4, distance=2.0)
B(MOVH, 104.5 - 1.5, 104.5 + 1.5, RA - 0.4, RA, speed=1.4, distance=2.0)
spikes(100, 116, 25.0)
cp(129, RA)
ground(80, 118, RB)
for px, ph in ((88.5, 0.0), (96.0, 0.5)):        # swinging logs under row A (solid part of it)
    B(PENDULUM, px - 1.3, px + 1.3, RA - 1.4 - 5.4, RA - 1.4, speed=2.4, distance=ph)
cp(83, RB)
ground(116, 124, RC); ground(92, 104, RC)
B(GROUND, 90, 92, RC - 1.2, RB - 1.2)
for cx in (112.5, 107.5):                         # spin stones over the spike strip
    B(SPIN, cx - 1.3, cx + 1.3, RC - 1.6 - 0.6, RC + 0.4, speed=1)
spikes(104, 116, 12.5)
cp(119, RC)
FINX = 98.0
B(FIN, FINX - 0.25, FINX + 0.25, RC, RC + 4.0)

# ── auto-split floors under anything standing on them (NavGraph discards a covered surface) ───────────────
def rect(b): return (b['x'] - b['w'] / 2, b['x'] + b['w'] / 2, b['y'] - b['h'] / 2, b['y'] + b['h'] / 2)
def split_pass():
    out = []
    for b in blocks:
        if b['type'] not in (GROUND, PLATFORM, CONV):
            out.append(b); continue
        x0, x1, y0, y1 = rect(b)
        cuts = []
        for o in blocks:
            if o is b or o['type'] not in SOLID: continue
            a0, a1, b0, b1 = rect(o)
            if a1 <= x0 + 0.05 or a0 >= x1 - 0.05: continue
            if b0 < y1 + 1.3 and b1 > y1 + 0.02 and b0 >= y1 - 0.05:   # resting on / just above the top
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

# ── look: dawn shrine (peach sky, vermilion, sakura) ───────────────────────────────────────────────────────
zones.append(dict(theme="hanami", x0=-5, y0=-5, x1=205, y1=62))
D('trees_1', 4, R2, .7, .3); D('props_0', 30, R3, .45, .25); D('trees_3', 56, R4, .6, .3); D('props_1', 22, R1, .45, .25)
D('trees_4', 30, BANK, .7, .3); D('props_1', 150, BANK, .45, .25); D('trees_2', 196, TOP, .7, .3)
D('buildings_4', FINX - 2, RC, .8, .12); D('trees_0', 64, R1, .7, .35); D('trees_5', 172, TOP, .7, .3)
D('buildings_2', 100, 52, .9, .1)

L_ = dict(version=1, name="Hanami Shrine", author="Built-in", startX=100.0, startY=53.0, startSpan=12.0, theme="dawn",
          parSeconds=110, blocks=blocks, zones=zones, decor=decor)
json.dump(L_, open(OUT, 'w'))
print("trial_h.json", len(blocks), "blocks")
