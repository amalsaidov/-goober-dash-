# MAPS2 · map «Lantern Festival Night» (concept 2: ~/goober-diag/design/mapgen/2_lantern_night.png, spec mapgen/concepts.md §2)
# Rules: ~/goober-diag/design/maplang/MAP_LANGUAGE.md + Kris 25.12: snake route, every loop a different feature, risky/safe
# forks that merge (risky saves 2–5 s), ≥4 convergence points, rotating ≥1.5 per route screen, 104 BPM, leader 60–90 s,
# big ARROW SIGNS at turns / forks / non-obvious spots (maplib ArrowSign → builder remaps to Sign 43).
# Template: ../onsen/onsen.py. Shared kit: ../common/maplib.py. Builder lessons T54/T61 applied up front (flat funnel,
# 1 u gaps in ladders, ≤2.25 u stair rises, no saws on bot lanes, no crumble-only crossing on a safe lane).
# R1 exception: leader 60–90 s (Kris asked for long maps for these concepts).
#
# Box 210 × 68 u = 8.2 × 4.7 screens. y up. Snake: ↓ (festival stage) → ← → ← → (switchback belt stack) → (lantern river)
# ↑ (updraft pagoda) ← (paper bridge / stall street) ↑ (drum tower) → (lantern street, firework wheels) ↓ ← → ↓ (dragon slide)
#
#  y68 ┌[ S1 STAGE trapdoor ]┐                         ┌──── S6 LANTERN STREET → firework wheels (risky) ─── C4 ┐
#      │ C1 →→→→→→→→→→→→→→→→ ▼    S5 drum tower ↑ C3 ◄─┤ paper bridge ←← (risky) ◄ rim ◄┐ catwalk (safe) ─┘   ▼ │
#  y40 │ ←←← belt ← (hole: risky) │                    └ stall street ←← (safe, hop roofs)│ ladder│wind       DRAGON │
#      │ →→→ belt →               │                                                       │ (safe)│(risky)   SLIDE  │
#      │ ←←← belt ←               │ walkway (safe) ─────────────────────────┐             │  S4 PAGODA      ← → ←  │
#  y8  │ →→→ belt → shore ► S3 LANTERN LIFTS over the river (risky) ────────► C2 plaza ───┘          FINISH C5 ► │
#  y0  └───────────────────────────── water = back to checkpoint ─────────────────────────────────────────────────┘
#
# Forks (risky / safe) → merge:
#   A belts  : drop through the hole in belt 1 onto a spinning lantern box / ride belts 1 and 2 to their ends      → belt 2
#   B river  : hop the 8 bobbing lantern lifts (MovingV) over the water / high walkway with pinwheels                → C2
#   C pagoda : updraft column (Wind) with pinwheels inside and saw arms at its mouth / ladder ledges + pinwheels     → rim
#   D centre : crumbling paper bridge under swinging lanterns / drop to the stall street, hop the stall roofs        → C3
#   E top    : ride 3 firework wheels over the gap / catwalk under them, pinwheels                                   → C4
# Convergence: C1 stage plaza · C2 river plaza · C3 drum tower · C4 dragon head · C5 FINISH. Checkpoints at every C-point
# + the shore + the pagoda rim.
# Bots (NavGraph) use only static surfaces: every fork's safe lane is static (lanterns, wind, wheels are bot-banned).
# New types: none (all ids exist on content-v2: Sign 43 via ArrowSign remap, IceSlide 45 = dragon slide). Skins only.
#
# Run: python3 lantern.py → lantern.json (same folder). Import as Assets/Resources/Maps/trial_l.json (?trial=L).
import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)   # maplib copied next to this script
from maplib import *

OUT = os.path.join(HERE, 'lantern.json')
W, H = 210.0, 68.0
m = Map("Lantern Festival Night", W, H)
B, ground, plat, wall, cp, crate, crumble, sign = m.B, m.ground, m.plat, m.wall, m.cp, m.crate, m.crumble, m.sign

def ice(x0, x1, top, push, tag="", bot=None):          # IceSlide (45): dragon-scale slide; speed = push (u/s, signed)
    return B(ICESLIDE, x0, x1, top - 0.8 if bot is None else bot, top, speed=push, distance=0, color="dragon", tag=tag)
def pin(x, y, r=3.0, arms=2, tag=""):                  # festival pinwheel = Windmill 22 colorHex "pinwheel", 8 beats (ORCH 14:3x: 3 → 2 arms: with 3 the crowd queued at every pinwheel, leader > 200 s)
    return m.windmill(x, y, r, beats=8, arms=arms, color='pinwheel', tag=tag)

# ── frame ──
m.section = 'frame'
wall(-2, 0, -2, H + 2); wall(W, W + 2, -2, H + 2); wall(-2, W + 2, -3, 0)

# ══ S1 · FESTIVAL STAGE (top-left ↓) → flat funnel → C1 stage plaza → ═════════════════════════════════════════
m.section = 'S1'
CX = 20.0
CH_L, CH_R = 4.0, 36.0
TRAP_Y = 63.5
B(TRAPDOOR, CH_L + 2, CH_R - 2, TRAP_Y - 0.5, TRAP_Y, speed=0.25, distance=0, tag='pad')
wall(CH_L, CH_L + 2, 50.0, H + 0.6); wall(CH_R - 2, CH_R, 50.0, H + 0.6)
WING_Y, WING_BOT = 50.0, 49.4
ground(CH_L + 2, CX - 2, WING_Y, WING_BOT, tag='funnel'); ground(CX + 2, CH_R - 2, WING_Y, WING_BOT, tag='funnel')   # flat wings, 4 u exit
C1_Y = 44.0
ground(0, 43, C1_Y, tag='C1')
m.cp(28, C1_Y)
pin(36.5, C1_Y + 3.4, 3.0, tag='C1')
for bx in (CX - 5.0, CX + 5.0): m.bumper(bx, 56.5, d=1.8, color='lantern', tag='bumper')
pin(CX - 10.0, 57.5, 2.4, tag='S1'); pin(CX + 10.0, 57.5, 2.4, tag='S1')
sign(CX + 3.0, C1_Y, 'right', size=2.6)
sign(40.5, C1_Y, 'down', size=2.2)

# ══ S2 · SWITCHBACK BELT STACK ↓ (fork A): ride belts to the ends (safe) / drop through the hole in belt 1 (risky) ═
m.section = 'S2'
B1, B2 = 35.5, 27.0
wall(50.0, 52.0, 19.0, 62.0)                                      # stack spine / drum-tower back wall (no skipping the belts)
HOLE = (24.0, 27.0)
m.belt(7, HOLE[0], B1, -4.0, tag='A_safe'); m.belt(HOLE[1], 50, B1, -4.0, tag='belt')
plat(20.0, 30.0, B1 - 3.2, tag='A_risky')                         # paper-lantern awning under the hole (risky landing)
pin(25.5, B1 + 3.3, 3.0, tag='belt')                               # pinwheel sweeping the hole
pin(13.0, B1 + 3.3, 3.0, tag='A_safe'); pin(39.0, B1 + 3.3, 3.0, tag='belt')
m.belt(0, 23, B2, +4.0, tag='A_safe'); m.belt(23, 43, B2, +4.0, tag='belt')
pin(9.0, B2 + 3.3, 3.0, tag='A_safe'); pin(34.0, B2 + 3.3, 3.0, tag='belt')
wall(0, 43, 0, B2 - 0.6)                                           # festival scaffolding under the last belt
sign(30.0, B1, 'down', 'risky', size=2.2); sign(46.0, B1, 'left', 'safe', size=2.2)
sign(3.0, B2, 'right', size=2.0); sign(40.5, B2, 'down-right', size=2.0)

# ══ S3 · LANTERN RIVER → (fork B): hop the lantern lifts (risky) / high walkway (safe) → C2 river plaza ══════════
m.section = 'S3'
SH_Y = 11.0
ground(43, 58, SH_Y, 0.0, tag='shore')
m.cp(46, SH_Y)
ground(50, 54, SH_Y + 2.25, SH_Y, tag='shore'); ground(54, 58, SH_Y + 4.5, SH_Y, tag='shore')   # 2 lantern-box steps
RV0, RV1 = 58.0, 112.0
m.lava(RV0, RV1, -1.0, 5.0, water=True, tag='water')
LIFT_S = 2 * math.pi / (8 * BEAT)                                 # MovingV: y = y0 + sin(t·speed)·distance → 8 beats
LIFTS = [61.5 + 6.6 * k for k in range(8)]
for k, lx in enumerate(LIFTS):
    B(MOVV, lx - 1.5, lx + 1.5, 9.0 - 0.25, 9.0 + 0.25, speed=LIFT_S if k % 2 == 0 else -LIFT_S, distance=1.6, color='lantern', tag='B_risky')
rp = [(57.5, SH_Y + 4.5 + 0.7)] + [(lx, 9.25 + 0.7) for lx in LIFTS] + [(114.0, SH_Y + 0.7)]
m.special('lanterns', (57.0, SH_Y + 4.5), (114.0, SH_Y), (114.0 - 57.0) / 8.0, rp, tag='B_risky_lanterns')
WK_Y = SH_Y + 6.75
for k, (a, b_) in enumerate(((58.5, 70.0), (74.0, 84.0), (88.0, 98.0), (102.0, RV1))):     # walkway: 4 boards, spinning lantern boxes between
    plat(a, b_, WK_Y, tag='B_safe')
    if k < 3: m.spin(b_ + 2.0, WK_Y, side=2.4, dirn=1 if k % 2 == 0 else -1, tag='B_safe')
for cx_ in (80.0, 93.0): crate(cx_, WK_Y, tag='B_safe')
for px in (64.0, 78.0, 98.5, 108.0): pin(px, WK_Y + 3.3, 3.0 if px in (64.0, 108.0) else 2.4, tag='B_safe')
m.pendulum(86.0, WK_Y + 6.0, 4.5, beats=8, phase=0.25, color='lantern', tag='B_safe')   # paper lantern swinging under the street
C2_X0, C2_X1 = RV1, 150.0
ground(C2_X0, C2_X1, SH_Y, 0.0, tag='C2')
m.cp(120, SH_Y)
pin(127.0, SH_Y + 3.4, 3.2, tag='C2')
sign(56.0, SH_Y + 4.5, 'down-right', 'risky', size=2.0); sign(52.0, SH_Y + 2.25, 'up-right', 'safe', size=2.0)
sign(109.0, WK_Y, 'down-right', size=2.2)

# ══ S4 · UPDRAFT PAGODA ↑ (fork C): wind column + pinwheels (risky) / ladder ledges (safe) → rim ════════════════
m.section = 'S4'
RIM_Y = 46.0
LADR = ((134.0, 138.0), (139.0, 143.0))                            # 1 u gap between the columns (T61)
for k in range(20):
    top = SH_Y + 2.5 * (k + 1)
    if top > RIM_Y - 1.5: break
    a, b_ = LADR[k % 2]
    plat(a, b_, top, tag='C_safe')
pin(131.0, 34.0, 2.2, arms=2, tag='C_safe')   # ORCH 14:3x: was (138.5, 30) r 2.6 = sweeping the ladder rungs → 32 bots jammed waiting on it; now beside the ladder
WX0, WX1 = 144.0, 150.0
B(WIND, WX0, WX1, SH_Y, RIM_Y + 4.0, speed=13.0, distance=0, color='updraft', tag='C_risky')
pin(147.0, 24.0, 2.4, arms=2, tag='C_risky'); pin(147.0, 37.0, 2.4, arms=2, tag='C_risky')
wall(150.0, 152.0, 0.0, 51.0)                                      # pagoda back wall (dragon side)
ground(147.5, 155.0, 52.0, 51.0, tag='roof')                       # pagoda roof
m.special('wind', (147.0, SH_Y), (130.0, RIM_Y), (RIM_Y + 1.5 - SH_Y) / 13.0 + 0.9 + 1.5,
          [(147.0, SH_Y + 0.7), (147.0, RIM_Y + 2.5), (130.0, RIM_Y + 0.7)], tag='C_risky_wind')
sign(147.0, SH_Y, 'up', 'risky', size=2.2); sign(140.0, SH_Y, 'up', 'safe', size=2.2)

# ══ S5 · CENTRE ← (fork D): paper bridge under swinging lanterns (risky) / stall street, hop the roofs (safe) → C3 ═
m.section = 'S5'
ground(116.0, 134.0, RIM_Y, tag='rim')
m.cp(126, RIM_Y)
pin(121.0, RIM_Y + 3.4, 3.0, tag='rim')
for x in (68, 79, 90, 101): crumble(x, x + 11, RIM_Y, tag='D_risky')   # paper bridge 68..112 (4 long paper planks)
m.pendulum(100.0, RIM_Y + 8.0, 6.0, beats=8, phase=0.0, color='lantern', tag='D_risky')
ST_Y = 24.0
plat(70.0, 116.0, ST_Y, tag='D_safe')                              # stall street (drop through the gap 112..116)
for sx in (106.0, 94.0, 82.0):
    ground(sx - 3.0, sx + 3.0, ST_Y + 2.25, ST_Y, tag='D_safe')    # stall counter + roof
for bx in (100.0, 88.0): m.bounce(bx, ST_Y, w=2.0, color='drum', tag='D_safe')   # festival spring pads between the stalls
for cx_ in (110.5, 77.5): crate(cx_, ST_Y, tag='D_safe')
crate(91.5, ST_Y + 2.25, tag='D_safe'); crate(103.5, ST_Y + 2.25, tag='D_safe')   # ORCH 14:3x: fork D risky saved only 1.9 s → crates on two stall roofs
m.pendulum(88.0, ST_Y + 8.0, 5.5, beats=8, phase=0.5, color='lantern', tag='D_safe')   # over the stall street

C3_Y = 40.0
for k in range(6):
    a, b_ = ((72.5, 76.5), (67.0, 71.0))[k % 2]
    plat(a, b_, ST_Y + 2.6 * (k + 1), tag='D_safe')                                 # drum-tower ledges
ground(52.0, 66.0, C3_Y, tag='C3')                                 # C3 drum tower deck
m.cp(55, C3_Y)
m.bumper(63.5, C3_Y + 1.5, d=2.4, color='taiko', tag='C3')          # the big taiko drum
sign(119.0, RIM_Y, 'left', 'risky', size=2.2)
sign(113.0, ST_Y, 'left', 'safe', size=2.2)
sign(52.8, C3_Y, 'up', size=1.6)

# ── drum tower ↑: spin-block stair to the lantern street ──
TOP_Y = 58.0
for k, top in enumerate((42.5, 45.0, 47.5, 50.0, 52.5, 55.0, 57.5)):
    if k % 2: plat(59.0, 63.0, top, tag='S5')
    else: plat(54.0, 58.0, top, tag='S5')
pin(66.0, 50.0, 2.6, arms=2, tag='S5'); pin(49.0, 53.0, 2.6, arms=2, tag='S5')   # pinwheels beside the drum-tower stair

# ══ S6 · LANTERN STREET → (fork E): ride 3 firework wheels over the gap (risky) / catwalk under them (safe) → C4 ═══
m.section = 'S6'
ground(64.0, 146.0, TOP_Y, tag='S6')
for px in (74.0, 98.0, 122.0, 140.0): pin(px, TOP_Y + 3.4, 3.0, tag='S6')
m.pendulum(86.0, H - 0.5, 7.5, beats=8, phase=0.25, color='lantern', tag='S6')
m.pendulum(110.0, H - 0.5, 7.5, beats=8, phase=0.75, color='lantern', tag='S6')
FW = [156.0, 169.0, 182.0]
for k, fx in enumerate(FW): m.wheel(fx, TOP_Y + 2.0, 5.0, beats=16, cabins=4, color='firework', tag='E_risky')
CW_Y = 48.0
m.special('wheels', (145.0, TOP_Y), (196.0, CW_Y), (196.0 - 145.0) / 8.0,
          [(145.0, TOP_Y + 0.7)] + [(fx, TOP_Y + 7.6) for fx in FW] + [(196.0, CW_Y + 0.7)], tag='E_risky_wheels')
ground(155.0, 186.0, CW_Y, CW_Y - 1.5, tag='E_safe')                # catwalk under the wheels (trestle roof over the dragon)
ground(186.0, 204.0, CW_Y, CW_Y - 1.5, tag='C4')                    # C4 dragon-head deck; hole 204..210 = way down
wall(154.0, 155.0, CW_Y - 1.5, 51.0)                               # trestle end post under the pagoda roof
for px in (163.0, 177.0): pin(px, CW_Y + 3.3, 3.0, tag='E_safe')
for cx_ in (159.0, 165.5, 170.0, 176.0, 182.0): crate(cx_, CW_Y, tag='E_safe')
crate(170.0, CW_Y + 1.3, tag='E_safe')   # ORCH 14:3x (risky saved only 1.9 s): +2 crates and a stacked one = a double jump on the catwalk
m.pendulum(175.5, CW_Y + 7.0, 5.5, beats=8, phase=0.5, color='lantern', tag='E_safe')   # lantern swinging under the wheels
m.cp(194, CW_Y)
pin(199.0, CW_Y + 3.4, 2.6, arms=2, tag='C4')
sign(143.0, TOP_Y, 'right', 'risky', size=2.2); sign(153.0, 52.0, 'down-right', 'safe', size=1.8)
sign(202.0, CW_Y, 'down-right', size=2.0)

# ══ S7 · DRAGON SLIDE ↓ ← → : dragon-scale ice slide in an S → FINISH bottom-right ═══════════════════════════════
m.section = 'S7'
def slide(xa, xb, ytop, push, n, tag='S7'):          # sloped slide = n IceSlide pieces, each 0.5 u lower in the travel direction
    d = 1 if xb > xa else -1; L = abs(xb - xa) / n
    for k in range(n):
        a = xa + d * k * L; b_ = a + d * L
        ice(min(a, b_), max(a, b_), ytop - 0.5 * k, push, tag=tag)
D1, D2 = 42.0, 27.0
slide(W, 158.0, D1, -7.0, 5)                                       # D1 ←
slide(152.0, 204.0, D2, +7.0, 5)                                   # D2 →
for px, D_, k in ((193.0, D1, 1), (172.0, D1, 3), (167.0, D2, 1), (188.0, D2, 3)):
    pin(px, D_ - 0.5 * k + 2.3, 2.0, tag='S7')
FIN_Y = 11.0
ground(152.0, W, FIN_Y, 0.0, tag='C5')
pin(172.0, FIN_Y + 3.4, 3.2, tag='C5')
FINX = 200.0
B(FIN, FINX - 0.25, FINX + 0.25, FIN_Y, FIN_Y + 4.4)
sign(161.5, D1 - 2.0, 'down-left', size=2.0); sign(200.5, D2 - 2.0, 'down-right', size=2.0)

# ── look ──
for (t_, x0, y0, x1, y1) in (("stage", -2, 44, 50, 70), ("belts", -2, -3, 52, 44), ("river", 52, -3, 152, 24),
                             ("stalls", 52, 24, 152, 52), ("street", 52, 52, 190, 70), ("dragon", 152, -3, 212, 56)):
    m.zone(t_, x0, y0, x1, y1)
m.D('festival_stage', CX, TRAP_Y, 1.0, .1); m.D('moon', 100, 64, 1.2, .8); m.D('pagoda', 147, RIM_Y + 6, 1.0, .2)
m.D('taiko_drum', 62, C3_Y, 1.0, .1); m.D('dragon_head', 200, TOP_Y, 1.0, .1); m.D('finish_gate', FINX, FIN_Y, 1.0, .1)
m.D('food_stall', 94, ST_Y, .8, .2); m.D('lantern_string', 90, RIM_Y + 8, 1.0, .3); m.D('sakura', 30, B1, .7, .4)

# ── checker metadata (lantern_check.py) ──
m.start_probe = [(CX - 1.0, TRAP_Y, -1, 'late'), (CX, TRAP_Y, -1, 'full')]
m.forks = [
    ('A belt stack', (45.0, B1), (40.0, B2), ('A_safe',), ('A_risky',)),
    ('B lantern river', (57.0, SH_Y + 4.5), (125.0, SH_Y), ('B_safe',), ('B_risky',)),
    ('C updraft pagoda', (130.0, SH_Y), (126.0, RIM_Y), ('C_safe',), ('C_risky',)),
    ('D paper bridge / stalls', (126.0, RIM_Y), (58.0, C3_Y), ('D_safe',), ('D_risky',)),
    ('E firework wheels', (120.0, TOP_Y), (196.0, CW_Y), ('E_safe',), ('E_risky',)),
]
m.cpts = [('C1', 28, C1_Y + 1.5), ('C2', 120, SH_Y + 1.5), ('C3', 58, C3_Y + 1.5), ('C4', 194, CW_Y + 1.5), ('C5 FINISH', FINX, FIN_Y + 1.5)]
m.secl = [('S1', 'FESTIVAL STAGE', 38, H - 1.0), ('S2', 'SWITCHBACK BELTS', 1, 9.0),
          ('S3', 'LANTERN LIFTS · RIVER', 62, 4.6),
          ('S4', 'UPDRAFT PAGODA ↑', 126, 36.0), ('S5', 'PAPER BRIDGE / STALLS', 78, 40.0),
          ('S6', 'LANTERN STREET · FIREWORKS', 66, 66.0), ('S7', 'DRAGON SLIDE ↓', 165, 30.0)]
m.forkl = [('fork A', 28, 34.0), ('fork B', 98, 14.5), ('fork C', 128, 30.0), ('fork D', 96, 37.0), ('fork E', 160, 48.5)]
m.meta = dict(title="SAKURA DASH · map «Lantern Festival Night» (concept 2)", leader_target=(60, 90),
              concept=os.path.expanduser('~/goober-diag/design/mapgen/2_lantern_night.png'),
              concept_caption="CONCEPT 2 (art, 3:1): the build keeps the zones — stage top-left, switchback belts left, lantern lifts over the river, paper bridge vs stalls to the drum tower, updraft pagoda, firework wheels top-right, dragon slide to the finish bottom-right",
              palette=dict(sky_top=(30, 30, 80), sky_bot=(60, 40, 110), ground=(150, 90, 60), wall=(80, 60, 90), plat=(200, 120, 60),
                           windmill=(250, 120, 160), pend=(255, 170, 60), rope=(150, 110, 70)),
              legend=[((63, 182, 216), 'water = back to checkpoint'), ((200, 240, 255), 'dragon slide (IceSlide)'), ((150, 90, 200), 'spin block'),
                      ((242, 181, 68), 'firework wheel'), ((170, 255, 230), 'updraft'), ((220, 60, 60), 'lantern lift (MovingV)')],
              bot_ban=('B_risky_lanterns', 'C_risky_wind', 'E_risky_wheels'))

LEVEL = m.level(startX=CX, startY=TRAP_Y + 0.8, startSpan=12.0, theme="night", parSeconds=0)

if __name__ == '__main__':
    m.save(OUT, startX=CX, startY=TRAP_Y + 0.8, startSpan=12.0, theme="night", parSeconds=0)
    print("lantern.json", len(m.blocks), "blocks; box", W, "x", H, "u")
