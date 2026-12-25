# MAPS2 · map «Kappa River & Waterfalls» (concept 4: ~/goober-diag/design/mapgen/4_kappa_river.png, spec mapgen/concepts.md §4)
# Rules: ~/goober-diag/design/maplang/MAP_LANGUAGE.md + Kris 25.12: snake route, every loop a different feature, risky/safe
# forks that merge (risky saves 2–5 s), ≥4 convergence points, rotating ≥1.5 per route screen, 104 BPM, leader 60–90 s,
# big ARROW SIGNS at turns / forks / non-obvious spots (placeholder ArrowSign, remapped to Sign 43 by the importer).
# Template: ../onsen/onsen.py. Shared kit: ../common/maplib.py (not edited; the CrossMill placeholder is registered here).
# R1 exception: leader 60–90 s (Kris asked for long maps).
# Our only RIGHT-TO-LEFT map: start top-right, finish top-left.
#
# Box 230 × 68 u = 9.0 × 4.7 screens. y up. Snake: ↓ (bamboo deck drop) ← (basin C1) ↓ (water-wheel shaft / mossy ledges)
# ← (river with current) ↑ (cucumber spin blocks / rope ladder) ← (vine ropes / stepping stones) ↓ (waterfall drop)
# ← (whirlpool crossmills) ↑ (bubble geyser / left ledges) → FINISH at the kappa shrine.
#
#  y68 ┌─[ FINISH shrine ]──────── S5 vines ←←←← C-top ◄ walkway ◄┐                     [ S1 bamboo deck trapdoor ] ┐
#      │ ▲ ladder │ plaza           C3 ◄ stones (safe)            │ ladder             ← upper floor ── hole ── C1 ◄┘│
#  y29 │ ▲geyser ◄─ whirlpool ◄─ bank ▼                           │ ▲ spin (r)          L1 ←  │ water  │             │
#      │  (fork D)                     gorge rock                 │ ▲ (fork C)          L2 → │ wheels  │ rock        │
#  y9  │                                                          C2 ◄◄◄ river current ◄◄◄ bank ◄──┘ (fork A)       │
#  y0  └────────────────────────────────────────────────── water = back to checkpoint ─────────────────────────────┘
#
# Forks (risky / safe) → merge:
#   A shaft : drop through the hole into the water-wheel shaft (3 wheels + chestnut saws) / mossy ledges L1 ← L2 →  → bank
#   B gorge : 5 vine ropes over the gorge / stepping stones down and up (falls from a vine land on the stones)        → C3
#   C climb : cucumber spin-block chain (double jumps, swinging bamboo log) / 15-ledge rope ladder + walkway         → C-top
#   D shrine: bubble geyser from the left bank straight to the shrine plaza / 10-ledge left ladder                    → FINISH
# Convergence: C1 basin · C2 river-end plaza · C3 C-top (climb top) · C4 cliff after the vines · C5 FINISH. Checkpoints at
# every C-point + the river bank (fork A merge) + the whirlpool bank.
# Bots (NavGraph) use only static surfaces: every fork's safe lane is static (no ropes / geyser needed).
# New type (1): CrossMill (47) — see missing_objects.md. Reused: Geyser 44 (colorHex "steam" launcher), Fan 46 (river current,
# colorHex "current", always on), Wheel 40 "waterwheel", Rope "vine", Lava "water", SpinBlock "cucumber", MovingH "log".
#
# Run: python3 kappa.py → kappa.json (same folder). Import as Assets/Resources/Maps/trial_k.json (?trial=K).
import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)   # maplib copied next to this script
import maplib
from maplib import *

CROSSMILL = 47
maplib.PLACEHOLDER[CROSSMILL] = 'CrossMill'      # registered here (common/maplib.py is shared and not edited)

OUT = os.path.join(HERE, 'kappa.json')
W, H = 230.0, 68.0
m = Map("Kappa River & Waterfalls", W, H)
B, ground, plat, wall, cp, crate, crumble, sign = m.B, m.ground, m.plat, m.wall, m.cp, m.crate, m.crumble, m.sign
G = 9.81 * 3.6

def geyser(cx, base, h, phase_beats=0, tag=""):           # Geyser (44) steam/bubble launcher: erupts 1.5 beats of every 4
    return B(GEYSER, cx - 1.0, cx + 1.0, base, base + h, speed=4 * BL, distance=phase_beats * BL, color="steam", tag=tag)
def current(x0, x1, floor, push, h=4.0, tag=""):           # Fan (46) reused as a river current: always on ("xxxx")
    return B(FAN, x0, x1, floor, floor + h, speed=push, distance=0, color="current", beat="xxxx", tag=tag)
def crossmill(cx, cy, r, phase_beats=0, tag=""):          # CrossMill (47, new): 4 arms, +90° snap every 4 beats
    return m.C(CROSSMILL, cx, cy, 2 * r, 0.5, 4 * BL, 4, beat=f"ph{phase_beats}", tag=tag)
def log(cx, y, span, w=3.4, tag='log'):                   # MovingH (2) floating log, ±span, 0.55 rad/s
    return B(MOVH, cx - w / 2, cx + w / 2, y - 0.6, y, speed=0.55, distance=span, color="log", tag=tag)

# ── frame ──
m.section = 'frame'
wall(-2, 0, -2, H + 2); wall(W, W + 2, -2, H + 2); wall(-2, W + 2, -3, 0)

# ══ S1 · BAMBOO DECK START (top right ↓) → flat V-funnel → C1 waterfall basin ══════════════════════════════════
m.section = 'S1'
CX = 219.0
CH_L = 208.0
TRAP_Y = 63.5
B(TRAPDOOR, CH_L + 2, W - 2, TRAP_Y - 0.5, TRAP_Y, speed=0.25, distance=0, tag='pad')
wall(CH_L, CH_L + 2, 50.0, H + 0.6)
C1_Y = 46.0
WING_BOT = 49.4
ground(CH_L + 2, CX - 2, 50.0, WING_BOT, tag='funnel')            # flat wings (T54/T61: stairs jam bots)
ground(CX + 2, W, 50.0, WING_BOT, tag='funnel')
wall(CX + 2, W, C1_Y - SLAB, WING_BOT)                            # no dead pocket under the right wing
ground(198, CX + 2, C1_Y, tag='C1')                               # C1 basin floor, runs ← under the left wing
wall(206, W, 0, C1_Y - SLAB)                                      # rock under the deck
m.cp(212, C1_Y)
for bx, by in ((CX - 4.0, 57.0), (CX + 4.0, 57.0), (CX, 54.2)):    # kappa-statue bumpers in the drop
    m.bumper(bx, by, d=1.8, color='kappa', tag='bumper')
m.windmill(CH_L + 4.6, 56.0, 2.2, beats=8, arms=3, color='bamboo', tag='S1'); m.windmill(W - 2.6, 56.0, 2.2, beats=8, arms=3, color='bamboo', tag='S1')
m.windmill(204.5, C1_Y + 3.4, 3.0, beats=8, arms=3, color='bamboo', tag='C1')
sign(CX, C1_Y, 'left', size=2.6)

# ══ S2 · WATER-WHEEL SHAFT ↓ (fork A): hole → 3 wheels (risky) / mossy ledges L1 ← L2 → (safe) → river bank ═══════
m.section = 'S2'
HOLE = (194.0, 198.0)
ground(168, HOLE[0], C1_Y, tag='upper')                           # upper floor (the safe lane jumps the 4 u hole)
SH_X0, SH_X1 = 182.0, 206.0
wall(180, SH_X0, 11.5, C1_Y - SLAB)                               # shaft / ledge-column divider (open under it: 2.5 u)
ground(SH_X0, SH_X1, 9.0, 0.0, tag='A_risky')                     # shaft floor (wet rock)
for (wx, wy, r, d) in ((199.0, 36.5, 5.0, -1), (189.0, 25.5, 5.0, -1), (199.0, 16.5, 5.0, -1)):
    m.wheel(wx, wy, r, beats=12 * d, cabins=4, color='waterwheel', tag='A_risky')   # clockwise water wheels Ø10
m.saw_arm(193.5, 31.0, 1.3, beats=4, blades=2, tag='A_risky')     # spiky chestnuts between the wheels
m.saw_arm(193.5, 20.5, 1.3, beats=4, blades=2, tag='A_risky')
# safe: mossy ledges (zigzag) left of the divider
L1, L2 = 37.0, 28.0
plat(162, 180, L1, tag='A_safe'); plat(156, 172, L2, tag='A_safe')
wall(154, 156, 11.5, C1_Y - SLAB)                                 # left wall of the ledge column
m.windmill(171.0, L1 + 3.4, 3.0, beats=8, arms=3, color='bamboo', tag='A_safe')
m.windmill(164.0, L2 + 3.4, 3.0, beats=8, arms=3, color='bamboo', tag='A_safe')
m.windmill(176.0, C1_Y + 3.4, 3.0, beats=8, arms=3, color='bamboo', tag='upper')
BANK_Y = 9.0
ground(146, SH_X0, BANK_Y, 0.0, tag='bank')
m.cp(156, BANK_Y)
sign(HOLE[1] + 2.0, C1_Y, 'down', 'risky', size=2.2); sign(HOLE[0] - 2.5, C1_Y, 'left', 'safe', size=2.2)
sign(170.5, C1_Y, 'down-left', size=2.4); sign(163.5, L1, 'down-left', size=2.2); sign(169.0, L2, 'down-right', size=2.2)
sign(178.0, BANK_Y, 'left', size=2.4); sign(148.0, BANK_Y, 'left', size=2.4)

# ══ S3 · RIVER ← (current pushes ←, stepping stones, a cucumber spin stone, lily pad, floating logs) → C2 ═════════
m.section = 'S3'
RX0, RX1 = 121.0, 146.0
m.lava(RX0, RX1, -1.0, 6.5, water=True, tag='water')
ground(139.5, 142.5, BANK_Y, 0.0, tag='S3')
m.spin(134.0, BANK_Y + 0.4, side=2.6, dirn=-1, tag='S3')            # cucumber spin stone (on a post under water)
wall(133.3, 134.7, 0, BANK_Y + 0.4 - 2.6 - 0.1)
ground(126.5, 129.5, BANK_Y, 0.0, tag='S3')
m.bounce(128.0, BANK_Y + 0.3, w=2.2, color='lily', tag='S3')
current(RX0, RX1, 6.5, -4.0, h=5.5, tag='S3')
log(137.0, 7.0, 1.2); log(124.0, 7.0, 1.0)
C2_X0, C2_X1 = 98.0, RX0
ground(C2_X0, C2_X1, BANK_Y, 0.0, tag='C2')
m.cp(115, BANK_Y)
m.windmill(119.0, BANK_Y + 3.4, 2.4, beats=8, arms=3, color='bamboo', tag='C2')
sign(100.2, BANK_Y, 'up', 'safe', size=2.0); sign(117.5, BANK_Y, 'up', 'risky', size=2.0)

# ══ S4 · CLIMB ↑ (fork C): cucumber spin-block chain (risky) / rope ladder + bridge (safe) → C3 mid ledge →
#         ledge over the river → bamboo ladder ↑ → top bamboo bridge ← (zone 4 of the art: lifts, ladder, cucumbers) ═════
m.section = 'S4'
MID_Y = 31.0
LAD = ((98.5, 102.0), (103.0, 106.5))
for k in range(8):                                                # safe: 8-ledge rope ladder, top ledge (103..106.5, 31)
    top = BANK_Y + 2.75 * (k + 1)
    a, b_ = LAD[(k + 1) % 2]
    plat(a, b_, top, tag='C_safe')
plat(106.5, 114.5, MID_Y + 3.5, tag='C_safe')                     # bridge over the spin chain (ladder → mid ledge)
SP_X = (113.2, 108.8)
for k in range(5):                                                # risky: 5 cucumber spin blocks, 4.4 u double jumps
    m.spin(SP_X[k % 2], BANK_Y + 4.4 * (k + 1), side=2.4, dirn=1 if k % 2 else -1, tag='C_risky')
m.pendulum(111.0, MID_Y + 3.0, 6.5, beats=8, phase=0.25, color='bamboo', tag='C_risky')   # swinging bamboo log across the chain
MID_X0, MID_X1 = 115.0, 144.0   # ORCH 14:3x: was 142 — the 5.3 u hop to the first ladder rung missed (k1) and the double jump bonked the rung above (k2)
ground(MID_X0, MID_X1, MID_Y, tag='C3')                           # C3: mossy ledge over the river (fork C merges)
m.cp(120, MID_Y)
m.windmill(127.0, MID_Y + 3.4, 3.0, beats=8, arms=3, color='bamboo', tag='C3')
m.windmill(136.5, MID_Y + 3.4, 3.0, beats=8, arms=3, color='bamboo', tag='C3')
sign(117.5, MID_Y, 'right', size=2.4)
# bamboo ladder up at the right end of the ledge (1 u gap between the columns) with a pinwheel beside it
TOP_Y = 56.0
LAD2 = ((142.5, 146.0), (147.0, 150.5))
for k in range(9):
    top = MID_Y + 2.75 * (k + 1)
    a, b_ = LAD2[(k + 1) % 2]
    plat(a, b_, top, tag='S4')
sign(140.0, MID_Y, 'up-right', size=2.2)
# top bamboo bridge ← (from the ladder top to C-top)
ground(100.0, 141.5, TOP_Y, tag='bridge')
m.windmill(133.0, TOP_Y + 3.4, 3.0, beats=8, arms=3, color='bamboo', tag='bridge')
m.windmill(117.0, TOP_Y + 3.4, 3.0, beats=8, arms=3, color='bamboo', tag='bridge')
crate(125.0, TOP_Y, tag='bridge'); crate(108.0, TOP_Y, tag='bridge')
sign(138.5, TOP_Y, 'left', size=2.4)

# ══ S5 · GORGE ← (fork B): 5 vine ropes (risky) / stepping stones down and up (safe) → C4 cliff ═════════════════════
m.section = 'S5'
CT_X0, CT_X1 = 80.0, 100.0
ground(CT_X0, CT_X1, TOP_Y, tag='Ctop')
m.cp(92, TOP_Y)
m.windmill(87.0, TOP_Y + 3.4, 3.0, beats=8, arms=3, color='bamboo', tag='Ctop')
GF_Y = 40.0
ground(46, 98, GF_Y, 0.0, tag='B_safe')                           # gorge rock (its floor catches falls; a slower route)
C4_X0, C4_X1, C4_Y = 36.0, 52.0, 54.0
wall(44, 46, 0, C4_Y - SLAB)                                      # cliff face under C4: the gorge floor can't skip C4
STONES = [(74.0, 78.0, 50.0), (68.0, 72.0, 46.0), (62.0, 66.0, 42.5), (57.0, 61.0, 46.0), (52.5, 55.5, 50.0)]
for (a, b_, top) in STONES: plat(a, b_, top, tag='B_safe')
m.windmill(70.0, GF_Y + 3.4, 3.0, beats=8, arms=3, color='bamboo', tag='B_safe')   # paddles on the gorge floor
m.windmill(53.0, GF_Y + 3.4, 3.0, beats=8, arms=3, color='bamboo', tag='B_safe')
m.windmill(70.0, 46.0 + 2.9, 2.4, beats=8, arms=2, color='bamboo', tag='B_safe')   # pinwheels sweeping stones 2 and 4
m.windmill(59.0, 46.0 + 2.9, 2.4, beats=8, arms=2, color='bamboo', tag='B_safe')
m.windmill(64.0, 42.5 + 2.9, 2.4, beats=8, arms=2, color='bamboo', tag='B_safe')
ANCH_Y, VINE_L = 65.0, 7.5
VINES = [76.0, 70.5, 65.0, 59.5, 54.0]
for vx in VINES: B(ROPE, vx - 0.15, vx + 0.15, ANCH_Y - VINE_L, ANCH_Y, color='vine', tag='B_risky')
vp = [(CT_X0 + 0.5, TOP_Y + 0.7)] + [(vx, ANCH_Y - VINE_L - 0.6) for vx in VINES] + [(C4_X1 - 1.5, C4_Y + 0.7)]
m.special('ropes', (CT_X0 + 0.5, TOP_Y), (C4_X1 - 1.5, C4_Y), (CT_X0 + 0.5 - C4_X1 + 1.5) / 10.0 + 0.9, vp, tag='B_risky_ropes')
ground(C4_X0, C4_X1, C4_Y, tag='C4')
m.cp(44, C4_Y)
m.windmill(40.0, C4_Y + 3.4, 2.6, beats=8, arms=3, color='bamboo', tag='C4')
sign(CT_X0 + 1.5, TOP_Y, 'left', 'risky', size=2.2); sign(CT_X0 + 5.0, TOP_Y, 'down-left', 'safe', size=2.2)
sign(98.0, TOP_Y, 'left', size=2.0)

# ══ S6 · WATERFALL DROP ↓ → WHIRLPOOL ← (crossmills) → fork D: bubble geyser (risky) / left ladder (safe) → FINISH ═
m.section = 'S6'
BK_Y = 29.0
ground(28, 44, BK_Y, 0.0, tag='bank2')                            # whirlpool right bank (the waterfall lands here)
m.cp(38, BK_Y)
wall(12, 28, 0, 22.0)
m.lava(12, 28, 22.0, 27.5, water=True, tag='water')               # the whirlpool
ground(18, 22, BK_Y, 22.0, tag='S6')                              # mossy stone in the middle
crossmill(15.0, 28.3, 3.4, 0, tag='S6'); crossmill(25.0, 28.3, 3.4, 2, tag='S6')
ground(0, 12, BK_Y, 0.0, tag='bank3')                             # left bank under the shrine cliff
PZ_X0, PZ_X1, PZ_Y = 13.0, 31.0, 53.5
wall(31, 33, 46.0, 66.0)                                          # shrine wall: no hop from C4 onto the plaza
sign(42.0, BK_Y, 'left', size=2.4); sign(C4_X0 + 2.5, C4_Y, 'down-left', size=2.4)
# fork D · risky: bubble geyser at the left wall → shrine plaza
geyser(2.0, BK_Y, PZ_Y + 2.0 - BK_Y, 0, tag='D_risky')
t_rise = math.sqrt(2 * (PZ_Y + 2.0 - BK_Y) / G)
m.special('geyser', (2.0, BK_Y), (15.0, PZ_Y), 2 * BEAT * 0.6 + t_rise + 0.5,
          [(2.0, BK_Y + 0.7), (2.0, PZ_Y + 2.7), (15.0, PZ_Y + 0.7)], tag='D_risky_geyser')
# fork D · safe: left ladder ledges (1 u gap between the columns), top ledge next to the plaza
LADL = ((8.5, 12.0), (4.0, 7.5))
for k in range(9):
    top = BK_Y + 2.75 * (k + 1)
    a, b_ = LADL[k % 2]
    plat(a, b_, top, tag='D_safe')
sign(5.75, BK_Y, 'up', size=2.0)

# ══ S7 · KAPPA SHRINE FINISH (top left) ═══════════════════════════════════════════════════════════════════════════
m.section = 'S7'
ground(PZ_X0, PZ_X1, PZ_Y, tag='C5')
FINX = 24.0
B(FIN, FINX - 0.25, FINX + 0.25, PZ_Y, PZ_Y + 4.4)
m.windmill(19.0, PZ_Y + 3.6, 2.6, beats=8, arms=3, color='bamboo', tag='C5')

# ── look ──
for (t_, x0, y0, x1, y1) in (("bamboo", 146, 0, 232, 70), ("river", 96, -3, 146, 70), ("gorge", 44, -3, 100, 70),
                             ("shrine", -2, -3, 44, 70)):
    m.zone(t_, x0, y0, x1, y1)
m.D('bamboo_gate', CX, TRAP_Y, 1.0, .1); m.D('kappa_statue', 225, C1_Y, .7, .25); m.D('waterfall', 194, 30, 1.0, .3)
m.D('kappa_statue', 108, BANK_Y, .6, .3); m.D('waterfall', 66, 50, 1.0, .5); m.D('torii', FINX, PZ_Y, 1.0, .1)
m.D('stone_lantern', 30, PZ_Y, .6, .2); m.D('kappa_statue', 6, BK_Y, .6, .25); m.D('sakura', 130, 56, 1.0, .6)

# ── checker metadata (kappa_check.py) ──
m.start_probe = [(CX - 1.0, TRAP_Y, -1, 'late'), (CX, TRAP_Y, -1, 'full')]
m.forks = [
    ('A water-wheel shaft', (212.0, C1_Y), (150.0, BANK_Y), ('A_safe',), ('A_risky',)),
    ('C spin chain / ladder', (112.0, BANK_Y), (122.0, MID_Y), ('C_safe',), ('C_risky',)),
    ('B vines / stones', (90.0, TOP_Y), (44.0, C4_Y), ('B_safe',), ('B_risky',)),
    ('D geyser / ladder', (36.0, BK_Y), (22.0, PZ_Y), ('D_safe',), ('D_risky',)),
]
m.cpts = [('C1', 212, C1_Y + 1.5), ('C2', 110, BANK_Y + 1.5), ('C3', 122, MID_Y + 1.5), ('C4', 44, C4_Y + 1.5), ('C5 FINISH', FINX, PZ_Y + 1.5)]
m.secl = [('S1', 'BAMBOO DECK', 196, H - 1.0), ('S2', 'WATER WHEELS / MOSSY LEDGES', 150, 22.0), ('S3', 'RIVER CURRENT ←', 120, 20.0),
          ('S4', 'SPIN CHAIN / LADDER ↑', 96, 34.0), ('S5', 'VINES / STONES ←', 48, 66.0), ('S6', 'WHIRLPOOL · GEYSER ↑', 2, 20.0),
          ('S7', 'KAPPA SHRINE', 2, H - 1.0)]
m.forkl = [('fork A', 186, 48.5), ('fork B', 62, 55.0), ('fork C', 108, 58.0), ('fork D', 3, 50.0)]
m.meta = dict(title="SAKURA DASH · map «Kappa River & Waterfalls» (concept 4)", leader_target=(60, 90),
              concept=os.path.expanduser('~/goober-diag/design/mapgen/4_kappa_river.png'),
              concept_caption="CONCEPT 4 (art, 3:1): right-to-left like the art — bamboo deck top-right, water wheels right, river bottom, climb centre, vine ropes top-centre, whirlpool + shrine top-left",
              palette=dict(sky_top=(150, 215, 235), sky_bot=(90, 160, 140), ground=(110, 160, 80), wall=(105, 115, 110), plat=(170, 140, 80),
                           windmill=(120, 190, 90), pend=(160, 200, 90), rope=(90, 160, 60)),
              legend=[((63, 182, 216), 'water = back to checkpoint'), ((90, 100, 120), 'river current (Fan)'), ((150, 90, 200), 'cucumber spin block'),
                      ((230, 250, 255), 'bubble geyser'), ((242, 181, 68), 'water wheel'), ((200, 160, 90), 'crossmill (new)')],
              bot_ban=('A_risky', 'B_risky_ropes', 'D_risky_geyser'))

LEVEL = m.level(startX=CX, startY=TRAP_Y + 0.8, startSpan=9.0, theme="kappa", parSeconds=0)

if __name__ == '__main__':
    m.save(OUT, startX=CX, startY=TRAP_Y + 0.8, startSpan=9.0, theme="kappa", parSeconds=0)
    print("kappa.json", len(m.blocks), "blocks; box", W, "x", H, "u")
