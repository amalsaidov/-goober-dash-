# CONTENT-v2 · set «Ночь фонарей» · TRIAL E «Двор-перевёртыш» (Flip Courtyard) — hand-made from the approved scheme
# ~/goober-diag/design/trials/maps/overview_E_flipcrown.jpg (src/mapE.py: Start 560 → GravFlip 1500 → Bridge 1150 → Finish 900,
# mp.py GravFlip: up-pad x0+175, ceiling slabs x0+80..640 | 730..1000 | 1090..x1-150, holes 90 px, down-pad x1-190).
# Scheme px → world u: x × 0.034 (same as trials B/C). Floor top F = 10, ceiling underside C = F + 10.
#
#  ДВОР (start yard, lantern + torii, crown 1 on its pedestal)  → 1 ПЕРЕВЁРТЫШ (blue arrow pad: gravity UP, run on the
#  ceiling over the spike abyss; 2 holes in the ceiling = jump «down» across, or fall into the sky → checkpoint)
#  → CP2 (crown 2)  → 2 РУШАЩИЙСЯ МОСТ (11 tiles shake 1.0 s under your feet, drop, come back after 1.2 s)
#  → CP3  → ВНУТРЕННИЙ ДВОР (crowns 3–4; hold the crown to the end of the timer).
# Rule (СХВАТКА): whoever holds a crown collects seconds; a dash into the holder steals it. Timer round, top half by crown
# seconds goes through. One crown per 8 racers (32 → 4). Falls = back to the checkpoint (the holder drops the crown there).
#
# Run: python3 Docs/handmaps/cv2_trial_e.py  → Assets/Resources/Maps/trial_e.json
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'trial_e_v1.json')   # T55: v1 kept for reference (the game loads v2 from cv2_trial_e.py)
GROUND, WALL, KILL, CRUMBLE, CP, FIN, CROWN, GRAV = 0, 6, 7, 13, 8, 9, 35, 36
F = 10.0
C = F + 10.0
blocks, decor, zones = [], [], []
def B(t, x0, x1, y0, y1, speed=2.0, distance=3.2, beat=""):
    blocks.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex="", beat=beat))
def ground(x0, x1, top=F): B(GROUND, x0, x1, 0, top)
def cp(x): B(CP, x - 0.2, x + 0.2, F, F + 5)
def crown(x, order): B(CROWN, x - 0.5, x + 0.5, F, F + 0.9, speed=order)
def D(p, x, y, s=1.0, d=0.35): decor.append(dict(piece=p, x=x, y=y, scale=s, depth=d))
px = lambda v: round(v * 0.034, 2)

# ── ДВОР x -16..26.9: start yard (32 line up on the left), crown 1 on a pedestal before the pad ─────────────
B(GROUND, -17, -16, 0, F + 30)
ground(-16, px(790))
crown(20.5, 1)
# ── 1 ПЕРЕВЁРТЫШ x 19..70: up-pad 23.8, abyss 26.9..61.9 with spikes, ceiling slabs with 2 holes, down-pad ~65 ─
B(GRAV, px(700), 66.0, F, C)
for x0, x1 in ((px(640), px(1200)), (px(1290), px(1560)), (px(1650), 66.5)):
    B(WALL, x0, x1, C, C + 1.5)                          # shrine-roof slabs (stone, no grass/props on top)
B(KILL, px(790), px(1820), F - 1.0, F - 0.05)            # spikes in the abyss (visible)
B(KILL, px(790), px(1820), F - 9.0, F - 4.0)             # the deep below
B(KILL, 15.0, 70.0, C + 5.0, C + 9.0)                    # the sky above the ceiling (fell through a hole)
# ── landing floor + crown 2 ────────────────────────────────────────────────────────────────────────────────
ground(px(1820), px(2190))
crown(70.5, 2)
# ── 2 РУШАЩИЙСЯ МОСТ x 74.5..104.7: 11 tiles 2.5 u, gap 0.2 ───────────────────────────────────────────────
for i in range(11):
    x = px(2190) + 0.1 + i * 2.73
    B(CRUMBLE, x, x + 2.5, F - 0.55, F, beat="cr:1.0:1.2")
B(KILL, px(2190), px(3080), F - 9.0, F - 5.0)
# ── ВНУТРЕННИЙ ДВОР x 104.7..140: crowns 3–4, the (hidden) finish only steers the bots in ──────────────────
ground(px(3080), 140)
B(GROUND, 140, 141, 0, F + 30)
crown(113.0, 3); crown(131.0, 4)
B(FIN, 124.0, 124.5, F, F + 6)
for x in (16.0, 66.5, 106.5): cp(x)

# ── look: lantern night; shrine roofs over the flip, sakura in the inner courtyard ─────────────────────────
zones.append(dict(theme="town", x0=-18, y0=-5, x1=px(790), y1=45))
zones.append(dict(theme="shrine", x0=px(790), y0=-5, x1=px(3080), y1=45))
zones.append(dict(theme="sakura", x0=px(3080), y0=-5, x1=142, y1=45))
D('props_0', -12, F, .45, .25); D('trees_1', -4, F, .75, .35); D('buildings_4', 19.5, F, .9, .2); D('props_1', 8, F, .45, .25)
D('trees_0', 70, F, .7, .35); D('trees_2', 99, F, .7, .3)
D('trees_4', 109, F, .75, .3); D('buildings_4', 118, F, 1.0, .12); D('trees_3', 126, F, .7, .35); D('props_0', 135, F, .45, .25)

L_ = dict(version=1, name="Flip Courtyard", author="Built-in", startX=-3.0, startY=F + 1.0, startSpan=20.0, theme="night",
          parSeconds=40, blocks=blocks, zones=zones, decor=decor)
json.dump(L_, open(OUT, 'w'))
print("trial_e.json", len(blocks), "blocks; world", -17, "..", 141)
