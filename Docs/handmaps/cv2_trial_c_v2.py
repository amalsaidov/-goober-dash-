# CONTENT-v2 · set «Ночь фонарей» · TRIAL C «Валун горы» (Boulder Mountain) — hand-made, v2 SERPENTINE
# Kris 24.12 17:10: «прикольно, но можно ещё интереснее — верх, вниз, назад». Same rooms as the approved scheme
# (~/goober-diag/design/trials/maps/overview_C_boulder.jpg: pits → crates → swinging logs → wing gate → torii), now laid
# along a mountain path that turns back on itself, and the boulder follows the path (BoulderChase rolls the NavGraph route):
#
#   ROW 3  (→, top 28)  ◄steps  [gap]   LOG   LOG   ────────► mountain top ─┐ drops ▼
#   ROW 2  (←, top 19)  steps► ◄──[gap]──◄ crates ◄────────────────◄ steps   │      ▼ gorge (top 6)
#   ROW 1  (→, top 10)  START field ────── PIT ── PIT ─────────► steps ▲     │        WING GATE over water → TORII
#
#  · ROW 1 →: open start field (no pens, the boulder is already rolling behind) → 2 pits → stair up the rock face
#  · ROW 2 ← BACK: 4 crates (jump or dash through; the boulder smashes them), a hole in the ledge (fall = back to row 1)
#  · ROW 3 → UP: stair up the left cliff, a hole (fall = back to row 2), 2 swinging logs, then the mountain top
#  · DOWN: three drops into the gorge → wing gate over the water between 4 lantern pillars (the boulder falls in) → finish
# Tier spacing 9 u: the boulder (r 2.7) rolls under the ledge above; single-jump steps are 2.2–2.4 u.
#
# Run: python3 Docs/handmaps/cv2_trial_c.py  → (superseded by cv2_trial_c.py v3; writes trial_c_v2.json)
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = '/tmp/trial_c_v2_unused.json'   # v2 kept for reference only; v3 snake = cv2_trial_c.py
GROUND, KILL, CP, FIN, CRATE, PENDULUM, WINGGATE, WINGPILLAR = 0, 7, 8, 9, 29, 30, 31, 32
F1, F2, F3, FG = 10.0, 19.0, 28.0, 6.0          # row tops + gorge floor
SLAB = 1.4
blocks, decor, zones = [], [], []
def B(t, x0, x1, y0, y1, speed=2.0, distance=3.2):
    blocks.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex=""))
def ground(x0, x1, top, bot=0.0): B(GROUND, x0, x1, bot, top)
def ledge(x0, x1, top): B(GROUND, x0, x1, top - SLAB, top)
def cp(x, top): B(CP, x - 0.2, x + 0.2, top, top + 5)
def pit_kill(x0, x1): B(KILL, x0, x1, -3, 1.5)
def D(p, x, y, s=1.0, d=0.35): decor.append(dict(piece=p, x=x, y=y, scale=s, depth=d))

# ── outer walls ────────────────────────────────────────────────────────────────────────────────────────
B(GROUND, -10, -9, 0, 48)                         # left cliff (all three rows)
ground(74, 100, F3)                               # the mountain: row 1/2 turn at its face, row 3 runs over its top
# ── ROW 1 → (top 10): start field, 2 pits, stair up the rock face to row 2 ────────────────────────────────
ground(-9, 36, F1)
pit_kill(36, 41.5)
ground(41.5, 47.5, F1)
pit_kill(47.5, 53)
ground(53, 58, F1)
ground(58, 64, F1 + 2.2)                          # stair: 12.2 / 14.4 / 16.6, then the row-2 ledge at 19
ground(64, 68, F1 + 4.4)                          # (no ledge above steps 2 and 3: full jumps fit)
ground(68, 74, F1 + 6.6)
# ── ROW 2 ← (top 19): back over the start, 4 crates, a hole in the ledge ─────────────────────────────────
CW, CH = 1.4, 1.3
crates = [57.5, 49.0, 46.3, 39.0]
HOLE2 = (27.0, 30.6)
# (NavGraph drops a surface that has a block standing on it → the ledge is split under each crate and at the stair,
#  and the stair steps stand side by side, each from the ledge underside, never stacked)
B2 = F2 - SLAB
x = 64.0
for c in crates:                                  # right → left
    ledge(c + CW / 2, x, F2)
    ledge(c - CW / 2, c + CW / 2, F2)             # the ledge under the crate
    B(CRATE, c - CW / 2, c + CW / 2, F2, F2 + CH)
    x = c - CW / 2
ledge(HOLE2[1], x, F2)
ledge(7, HOLE2[0], F2)
ground(1, 7, F2 + 2.2, B2)                        # stair up the left cliff: 21.2 / 23.4 / 25.6, then row 3 at 28
ground(-3, 1, F2 + 4.4, B2)
ground(-9, -3, F2 + 6.6, B2)
# ── ROW 3 → (top 28): a hole, two swinging logs, the mountain top ─────────────────────────────────────────
HOLE3 = (16.0, 19.6)
ledge(1, HOLE3[0], F3)
ledge(HOLE3[1], 74, F3)
L = 9.2; PIV = F3 + 1.0 + (L - 0.4)              # log centre 1 u above the floor at the bottom of the swing
for px, ph in ((36.0, 0.2), (53.0, 0.65)):
    B(PENDULUM, px - 1.3, px + 1.3, PIV - L, PIV, speed=2.4, distance=ph)
# ── DOWN: three drops into the gorge ─────────────────────────────────────────────────────────────────────
ground(100, 108, F3 - 4.5)
ground(108, 116, F3 - 9.0)
ground(116, 124, F3 - 13.5)
# ── GORGE (top 6) → WING GATE over the water → landing → finish torii ───────────────────────────────────
WG0, WG1 = 140.0, 183.2
ground(124, WG0 + 1.4, FG)
B(WINGGATE, WG0, WG1, FG, FG + 10.5)
GAP = 4.6
for dx, gc in ((10.2, 5.0), (20.0, 7.4), (29.6, 4.1), (38.4, 6.5)):     # pillar offsets from the take-off arch, gap centre
    B(WINGPILLAR, WG0 + dx - 0.75, WG0 + dx + 0.75, FG + gc - GAP / 2, FG + gc + GAP / 2)
ground(WG1 - 0.3, 226, FG)
B(GROUND, 226, 227, 0, FG + 30)
FINX = 196.0
B(FIN, FINX - 0.25, FINX + 0.25, FG, FG + 6)
for x, top in ((56, F1), (71.5, F1 + 6.6), (4.5, F3), (70, F3), (128, FG)): cp(x, top)

# ── look: lantern night; town at the foot, sakura on the mountain and in the gorge ───────────────────────
zones.append(dict(theme="town", x0=-12, y0=-5, x1=100, y1=F2 - 0.2))
zones.append(dict(theme="sakura", x0=-12, y0=F2 - 0.2, x1=100, y1=60))
zones.append(dict(theme="sakura", x0=100, y0=-5, x1=230, y1=60))
# row 1 (under the ledge: low props only)
D('props_0', -4, F1, .45, .25); D('props_1', 22, F1, .45, .25); D('props_0', 55, F1, .45, .25)
# row 2
D('props_1', 62, F2, .45, .25); D('props_0', 33, F2, .45, .25); D('props_1', 12, F2, .45, .25)
# row 3 + mountain top
D('trees_1', 8, F3, .7, .35); D('props_0', 26, F3, .45, .25); D('trees_4', 45, F3, .7, .3); D('props_1', 64, F3, .45, .25)
D('trees_3', 80, F3, .75, .35); D('props_0', 94, F3, .45, .25)
# gorge + finish
D('trees_2', 112, F3 - 9.0, .7, .3); D('props_1', 131, FG, .45, .25)
D('trees_0', 189, FG, .75, .35); D('buildings_4', FINX, FG, 1.0, .12); D('props_1', 206, FG, .45, .25); D('trees_1', 216, FG, .8, .35)

L_ = dict(version=1, name="Boulder Mountain", author="Built-in", startX=20.0, startY=F1 + 1.0, startSpan=16.0, theme="night",
          parSeconds=60, blocks=blocks, zones=zones, decor=decor)
json.dump(L_, open(OUT, 'w'))
print("trial_c.json", len(blocks), "blocks; world -10 .. 227")
