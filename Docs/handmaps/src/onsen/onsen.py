# MAPS2 · map «Snowy Onsen Mountain» (concept 3: ~/goober-diag/design/mapgen/3_onsen_mountain.png, spec mapgen/concepts.md §3)
# Rules: ~/goober-diag/design/maplang/MAP_LANGUAGE.md + Kris 25.12: snake route, every loop a different feature, risky/safe
# forks that merge (risky saves 2–5 s), ≥4 convergence points, rotating ≥1.5 per route screen, 104 BPM, leader 60–90 s,
# big ARROW SIGNS at turns / forks / non-obvious spots (placeholder BlockType ArrowSign).
# Template: ~/goober-diag/design/flagship/flagship_hanami.py. Shared kit: ../common/maplib.py.
# R1 exception: leader 60–90 s (Kris asked for long maps for these two concepts).
#
# Box 210 × 68 u = 8.2 × 4.7 screens. y up. Snake: ↓ (shrine drop) ← ↓ → ↓ ← (ice luge zigzag) → (frozen lake)
# ↑ (geyser climb) → (gorge) → ↓ ← ↓ (snow-blower corridors) ↑ (wind column / ladder) ← (stepping stones) FINISH.
#
#  y68 ┌──────────────[ S1 SHRINE trapdoor ]─────────────────────────────────────── S7 stones ← C4 top ──────┐
#      │ L1 ←←← C1 snow plaza ──────────────┘                     gondola ═══════   FINISH onsen  ◄──────── │ ▲ │
#  y40 │ L2 →→→→ (hole) ICE LUGE (safe)      ┌ rim ─ hole ─ rim ─ ropes + icicles ─ C3 ─ fans ←← ──┐ ladder│wind│
#      │   └ icicle cave ← (risky) ┘         │ geysers ↑ / ladder ↑ ─ wide bridge (safe) ┘  ploughs ←← ┘ (safe)│(r)│
#      │ L3 ←←←← ▼                           │                                                     ▼          │   │
#  y8  │ shore ► S3 FROZEN LAKE: ice cubes + cracking tiles ► C2 ┘   hot river (water)      C4 floor ──────────►  │
#  y0  └──────────────────────────────────────────────── water = back to checkpoint ────────────────────────────┘
#
# Forks (risky / safe) → merge:
#   A luge  : hole in L2 → icicle cave under it (no jumping: icicles; swinging icicle) / ride L2 → and L3 ← in full → shore
#   B climb : 3 onsen geysers launch you up a zigzag (timed) / 9 ledge ladder with spin blocks              → gorge rim
#   C gorge : 5 bridge ropes with icicle pendulums between (falls land on the bridge) / wide bridge down and up → C3
#             (+ a gondola above for the brave-but-patient: a timed ride, bots never take it)
#   D right : wind column with 2 rotating snow ploughs inside / ladder ledges + spin blocks beside it          → C5 top
# Convergence: C1 shrine plaza · C2 lake end · C3 gorge end · C4 blower-pit floor · C5 FINISH (onsen house). Checkpoints at
# every C-point + luge shore + gorge rim (R15 ≈ every 10 s).
# Bots (NavGraph) use only static surfaces: every fork's safe lane is static.
# New types (4): ArrowSign (43), Geyser (44), IceSlide (45), Fan (46) — see missing_objects.md.
# Gondola = existing MovingH (2) with colorHex "gondola"; ploughs = Windmill (22) colorHex "plough"; lake = Lava (33) "water".
#
# Run: python3 onsen.py → onsen.json (same folder). Import as Assets/Resources/Maps/trial_o.json (?trial=O).
import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from maplib import *

OUT = os.path.join(HERE, 'onsen.json')
W, H = 210.0, 68.0
m = Map("Snowy Onsen Mountain", W, H)
B, ground, plat, wall, cp, crate, crumble, sign = m.B, m.ground, m.plat, m.wall, m.cp, m.crate, m.crumble, m.sign
G = 9.81 * 3.6

def ice(x0, x1, top, push, tag="", bot=None):          # IceSlide (45): low-friction luge; speed = downhill push (u/s, signed)
    return B(ICESLIDE, x0, x1, top - SLAB if bot is None else bot, top, speed=push, distance=0, color="", tag=tag)
def geyser(cx, base, h, phase_beats=0, tag=""):           # Geyser (44) launcher: jet column base..base+h, erupts 1.5 beats of every 4
    return B(GEYSER, cx - 1.0, cx + 1.0, base, base + h, speed=4 * BL, distance=phase_beats * BL, color="", tag=tag)
def fan(x0, x1, floor, push, h=4.0, phase_beats=0, tag=""):  # Fan (46): sideways wind zone, on 2 beats / off 2 beats
    return B(FAN, x0, x1, floor, floor + h, speed=push, distance=phase_beats * BL, beat="xx..", tag=tag)

# ── frame ──
m.section = 'frame'
wall(-2, 0, -2, H + 2); wall(W, W + 2, -2, H + 2); wall(-2, W + 2, -3, 0)

# ══ S1 · SHRINE START (top centre ↓) → snow V-funnel → C1 plaza ═════════════════════════════════════════════════
m.section = 'S1'
CX = 80.0
CH_L, CH_R = 64.0, 96.0
TRAP_Y = 63.5
B(TRAPDOOR, CH_L + 2, CH_R - 2, TRAP_Y - 0.5, TRAP_Y, speed=0.25, distance=0, tag='pad')
wall(CH_L, CH_L + 2, 50.0, H + 0.6); wall(CH_R - 2, CH_R, 46.0, H + 0.6)
C1_Y = 46.0
WING_N, WING_RISE, WING_BOT = 6, 0.0, 49.4   # T61: flat wings (0.45 u steps jammed bots at every riser, like the forge funnel)
for k in range(WING_N):
    top = 50.0 + WING_RISE * k
    ground(CX - 2 - 2 * (k + 1), CX - 2 - 2 * k, top, WING_BOT, tag='funnel')
    ground(CX + 2 + 2 * k, CX + 2 + 2 * (k + 1), top, WING_BOT, tag='funnel')
wall(CX + 2, CH_R - 2, C1_Y - SLAB, WING_BOT)
ground(30, CX + 2, C1_Y, tag='C1')                                  # C1 snow plaza (runs ← under the left wing, 3.4 u)
m.cp(48, C1_Y)
m.windmill(60.0, C1_Y + 3.4, 3.0, beats=8, arms=3, color='paddle', tag='C1')
m.windmill(38.0, C1_Y + 3.4, 3.0, beats=8, arms=3, color='paddle', tag='C1')
for bx, by in ((CX - 4.0, 57.0), (CX + 4.0, 57.0), (CX, 54.2)):     # snowman bumpers in the drop
    m.bumper(bx, by, d=1.8, color='snowman', tag='bumper')
m.windmill(CX - 9.5, 56.0, 2.4, beats=8, arms=3, color='paddle', tag='S1'); m.windmill(CX + 9.5, 56.0, 2.4, beats=8, arms=3, color='paddle', tag='S1')
sign(CX, C1_Y, 'left', size=2.6)
sign(36.0, C1_Y, 'down-left')

# ══ S2 · ICE LUGE ↙ zigzag (fork A): ride L2 → and L3 ← (safe) / drop through the hole into the icicle cave (risky) ═
m.section = 'S2'
L1, L2, L3 = C1_Y, 37.5, 28.5
ice(4, 30, L1, -4.0, tag='luge')                                   # L1 ← (continues the plaza)
m.windmill(10.0, L1 + 3.0, 3.0, beats=8, arms=3, color='paddle', tag='luge')
m.windmill(22.0, L1 + 3.0, 3.4, beats=8, arms=2, color='paddle', tag='luge')
HOLE = (27.0, 30.0)
ice(0, HOLE[0], L2, +4.0, tag='luge'); ice(HOLE[1], 52, L2, +4.0, tag='A_safe')   # L2 → with a hole at x 27..30
m.bumper(42.0, L2 + 1.2, d=1.8, color='snowball', tag='A_safe')
m.windmill(47.0, L2 + 3.0, 3.0, beats=8, arms=3, color='paddle', tag='A_safe')
ice(6, 54, L3, -4.0, tag='A_safe')                                 # L3 ←
m.windmill(20.0, L3 + 3.0, 3.0, beats=8, arms=3, color='paddle', tag='A_safe')
m.bumper(38.0, L3 + 1.2, d=1.8, color='snowball', tag='A_safe')   # T61: was x 30 (bots pinned under the hole, stuck)
m.windmill(44.0, L3 + 3.0, 3.0, beats=8, arms=3, color='paddle', tag='A_safe')
# icicle cave between L2 and L3 (risky): floor at 32.6, icicles hang from L2's underside → a jump = back to the shore
CAVE_Y = 32.0   # T61: was 32.6 — bots' idle hops touched the icicles (30 deaths / show)
ground(6, HOLE[1] + 1.0, CAVE_Y, tag='A_risky')
B(KILL, 9.0, 26.0, L2 - SLAB - 0.4, L2 - SLAB, tag='A_risky')      # icicle row (kills only if you jump)
m.pendulum(17.5, L2 - SLAB, 3.0, beats=8, phase=0.0, color='icicle', tag='A_risky')   # swinging icicle: time your run
sign(25.0, L2, 'down', 'risky', size=2.2); sign(33.5, L2, 'right', 'safe', size=2.2)
sign(46.0, L3, 'left'); sign(4.5, L2, 'right', size=2.2)
# shore at the bottom-left (luge exit)
SHORE_Y = 12.0
ground(0, 16, SHORE_Y, 0.0, tag='shore')
m.cp(8, SHORE_Y)
sign(13.0, SHORE_Y, 'right')

# ══ S3 · FROZEN LAKE → spinning ice cubes + cracking tiles (water = back to the shore) ══════════════════════════
m.section = 'S3'
m.lava(16, 56, -1.0, 7.0, water=True, tag='water')
x = 16.0
for k in range(4):
    if k % 2: crumble(x + 2.5, x + 5.5, 10.0, tag='S3')            # cracking ice tile
    else: plat(x + 2.5, x + 5.5, 10.0, tag='S3')                   # T61: tiles 1 + 3 solid ice (32 bots broke tile 1 → water loop)
    m.spin(x + 8.0, 11.0, side=2.6, dirn=1 if k % 2 == 0 else -1, tag='S3')   # spinning ice cube
    x += 10.0
wall(54.0, 56.0, 17.0, C1_Y - SLAB)                                # rock spine: the luge can't skip the lake
C2_X0, C2_X1 = 56.0, 92.0
ground(C2_X0, 90.0, 9.0, 0.0, tag='C2')
m.cp(66, 9.0)
m.windmill(80.0, 9.0 + 3.4, 3.0, beats=8, arms=3, color='paddle', tag='C2')
sign(71.0, 9.0, 'up', 'risky', size=2.4); sign(62.0, 9.0, 'up', 'safe', size=2.4)

# ══ S4 · GEYSER CLIMB ↑ (fork B): onsen geysers launch you up (risky, timed) / ledge ladder at the left (safe) ════
m.section = 'S4'
RIM_Y = 36.5
# risky: G1 on the C2 floor → steam ledge → G2 up through a hole in the rim (two big launches, each timed to the jet)
geyser(74.0, 9.0, 14.5, 0, tag='B_risky')
ground(75.5, 84.0, 23.0, tag='B_risky')
geyser(82.0, 23.0, 14.5, 2, tag='B_risky')
for (cx, base, apex, land) in ((74.0, 9.0, 24.0, (79.0, 23.0)), (82.0, 23.0, 38.5, (87.0, RIM_Y))):
    t_rise = math.sqrt(2 * (apex - base) / G)
    m.special('geyser', (cx, base), land, 2 * BEAT * 0.6 + t_rise + 0.35, [(cx, base + 0.7), (cx, apex + 0.7), (land[0], land[1] + 0.7)], tag='B_risky_geyser')
# safe: ladder ledges x 56..64 (a snow paddle sweeps past them), then the rim's left end
LAD_X = ((56.0, 59.5), (60.5, 64.0))   # T61: 1 u gap between the columns (0.5 u: bots hit the ledge above at take-off)
for k in range(9):
    top = 9.0 + 2.75 * (k + 1)
    a, b_ = LAD_X[k % 2]
    plat(a, b_, top, tag='B_safe')
ground(64.0, 80.0, RIM_Y, tag='B_safe'); ground(84.0, 110.0, RIM_Y, tag='rim')   # rim (hole 80..84 over G2)
m.cp(96, RIM_Y)
m.windmill(100.5, RIM_Y + 3.4, 3.0, beats=8, arms=3, color='paddle', tag='rim')
m.windmill(70.0, RIM_Y + 3.3, 3.4, beats=8, arms=3, color='paddle', tag='B_safe')
m.windmill(67.5, 22.0, 3.0, beats=8, arms=2, color='paddle', tag='B_safe')    # paddle beside the ladder
sign(66.0, RIM_Y, 'right'); sign(88.0, RIM_Y, 'right')

# ══ S5 · GORGE → (fork C): bridge ropes + icicle pendulums (risky) / wide bridge down and up (safe) / gondola above ═
m.section = 'S5'
GX0, GX1 = 110.0, 142.0
m.lava(GX0 - 20, GX1 + 18, -1.0, 6.0, water=True, tag='water')    # hot river at the bottom (falls = back to the rim)
wall(90, 110, 0, RIM_Y - SLAB); wall(142, 160, 0, RIM_Y - SLAB)    # gorge cliffs under the rims
# safe: wide bridge 8.5 u below the rims, stairs down and up (crumbling planks in the middle)
BR_Y = 27.5                                                        # T61: wide bridge 9 u below the rims (2.25 u steps: 3 u touching steps stopped bots)
ground(GX0, GX0 + 2.5, 34.25, tag='C_safe'); ground(GX0 + 2.5, GX0 + 5, 32.0, tag='C_safe'); ground(GX0 + 5, GX0 + 7.5, 29.75, tag='C_safe')
plat(GX0 + 7.5, GX0 + 13, BR_Y, tag='C_safe'); crumble(GX0 + 13, GX0 + 16, BR_Y, tag='C_safe'); crumble(GX0 + 16, GX0 + 19, BR_Y, tag='C_safe')
plat(GX0 + 19, GX1 - 7.5, BR_Y, tag='C_safe')
ground(GX1 - 7.5, GX1 - 5, 29.75, tag='C_safe'); ground(GX1 - 5, GX1 - 2.5, 32.0, tag='C_safe'); ground(GX1 - 2.5, GX1, 34.25, tag='C_safe')
m.windmill(GX0 + 22.0, BR_Y + 3.0, 3.0, beats=8, arms=3, color='plough', tag='C_safe')
# risky: 5 bridge ropes from a timber beam; icicle pendulums between them
BEAM_Y, ROPE_L = RIM_Y + 8.5, 7.5
plat(GX0 + 1, GX1 - 1, BEAM_Y + 0.5, tag='beam')                  # rope beam (also the gondola deck's floor line)
ROPES = [GX0 + 4.0, GX0 + 9.5, GX0 + 15.0, GX0 + 20.5, GX0 + 26.0]
for rx in ROPES: m.rope(rx, BEAM_Y, ROPE_L, tag='C_risky')
for k, px in enumerate((GX0 + 12.25, GX0 + 23.25)):
    m.pendulum(px, BEAM_Y, 6.4, beats=8, phase=0.5 * k, color='icicle', tag='C_risky')
rp = [(GX0 - 0.5, RIM_Y + 0.7)] + [(rx, BEAM_Y - ROPE_L - 0.6) for rx in ROPES] + [(GX1 + 1.5, RIM_Y + 0.7)]
m.special('ropes', (GX0 - 0.5, RIM_Y), (GX1 + 1.5, RIM_Y), (GX1 + 1.5 - GX0 + 0.5) / 10.0 + 0.9, rp, tag='C_risky_ropes')
# gondola (MovingH, colorHex "gondola") over the beam: stations at 48.0 on both sides, steps up from the rims
ST_Y = 46.0                                                        # stations at 46.0, cabin rides on the beam like a monorail
plat(102.5, 106.5, 38.9, tag='gondola'); plat(106.5, GX0, 41.3, tag='gondola'); plat(102.0, 105.5, 43.7, tag='gondola'); plat(106.0, GX0, ST_Y, tag='gondola')
GD_D, GD_W, GD_S = (GX1 - GX0) / 2 - 1.6 - 0.2, 3.2, 0.55        # ±14.2 u, 0.55 rad/s → peak 7.8 u/s, period 11.4 s
B(MOVH, (GX0 + GX1) / 2 - GD_W / 2, (GX0 + GX1) / 2 + GD_W / 2, ST_Y - 0.4, ST_Y, speed=GD_S, distance=GD_D,
  color='gondola', tag='gondola')
plat(GX1, GX1 + 6.0, ST_Y, tag='gondola')                          # far station
GD_P = 2 * math.pi / GD_S
m.special('gondola', (107.0, ST_Y), (GX1 + 3.0, ST_Y), GD_P / 4 + GD_P / 2 + 0.4,
          [(107.0, ST_Y + 0.7), (GX0 + 1.6, ST_Y + 0.7), (GX1 - 1.6, ST_Y + 0.7), (GX1 + 3.0, ST_Y + 0.7)], tag='gondola_ride')
C3_X0, C3_X1 = GX1, 160.0
ground(C3_X0, C3_X1, RIM_Y, tag='C3')
m.cp(150, RIM_Y)
m.windmill(154.0, RIM_Y + 3.4, 3.0, beats=8, arms=3, color='paddle', tag='C3')
sign(99.0, RIM_Y, 'up-right', size=2.4); sign(108.2, RIM_Y, 'right', 'risky', size=2.2)
sign(GX0 + 1.5, 34.25, 'down-right', 'safe', size=2.0)

# ══ S6 · SNOW-BLOWER CORRIDORS ↓ (fans →← , ploughs) → C4 pit → ↑ fork D: wind column (risky) / ladder (safe) ═════
m.section = 'S6'
CR1, CR2, PIT = RIM_Y, 23.0, 10.0
ground(C3_X1, 186.0, CR1, tag='S6')
m.spin(177.5, CR1 + 5.0, side=2.4, dirn=1, tag='S6')               # spinning ice cube between the blowers                                # corridor 1 → : blowers push you back ←
fan(166.0, 176.0, CR1, -6.0, phase_beats=0, tag='S6'); fan(179.0, 186.0, CR1, -6.0, phase_beats=2, tag='S6')
m.D('snow_blower', 165.5, CR1 + 2.0, .6, .1); m.D('snow_blower', 178.5, CR1 + 2.0, .6, .1)
sign(183.0, CR1, 'down-right', size=2.4)
ground(169.0, 192.0, CR2, tag='S6')
wall(192.0, 194.0, PIT + 3.6, 47.0)                                # divider: corridors can't skip the pit and fork D                                # corridor 2 ← : two snow ploughs sweep the floor
m.windmill(184.0, CR2 + 4.2, 4.0, beats=8, arms=4, color='plough', tag='S6')
m.windmill(175.0, CR2 + 4.2, 4.0, beats=8, arms=4, color='plough', tag='S6')
sign(171.5, CR2, 'down-left', size=2.4)
ground(160.0, W, PIT, 0.0, tag='C4')                               # C4 blower-pit floor →
m.cp(170, PIT)
fan(176.0, 190.0, PIT, +6.0, phase_beats=0, tag='C4')
m.windmill(168.0, PIT + 3.4, 3.0, beats=8, arms=3, color='plough', tag='C4')
m.spin(183.0, PIT + 4.6, side=2.4, dirn=-1, tag='C4')
m.spin(172.0, CR1 + 5.0, side=2.4, dirn=-1, tag='S6')             # tail wind toward the climb
# fork D · risky: wind column at the right wall with 2 rotating ploughs inside
WX0, WX1, TOP_Y = 202.0, W, 48.5
B(WIND, WX0, WX1, PIT, TOP_Y + 3.0, speed=13.0, distance=0, tag='D_risky')
m.windmill(205.0, 24.0, 2.6, beats=8, arms=2, color='plough', tag='D_risky')
m.windmill(205.0, 38.0, 2.6, beats=8, arms=2, color='plough', tag='D_risky')
m.special('wind', (204.0, PIT), (192.0, TOP_Y), (TOP_Y + 1.5 - PIT) / 13.0 + 0.9 + 2.0,   # +2 s: wait for the ploughs' gap
          [(205.0, PIT + 0.7), (205.0, TOP_Y + 2.5), (192.0, TOP_Y + 0.7)], tag='D_risky_wind')
# fork D · safe: ladder ledges x 194..202 (a plough sweeps the middle)
LADR = ((194.0, 197.5), (198.5, 202.0))   # T61: 1 u gap (touching columns = no bot jump)
for k in range(14):
    top = PIT + 2.75 * (k + 1)
    if top > TOP_Y - 2.0: break
    a, b_ = LADR[(k + 1) % 2]
    plat(a, b_, top, tag='D_safe')
sign(203.5, PIT, 'up', 'risky', size=2.2); sign(196.0, PIT, 'up', 'safe', size=2.2)
m.windmill(190.0, 31.0, 3.2, beats=8, arms=2, color='plough', tag='D_safe')   # plough beside the ladder (knocks you off a ledge)

# ══ S7 · TOP: C-top ledge ← stepping stones over the hot spring → FINISH at the onsen house ═══════════════════════
m.section = 'S7'
ground(176.0, 194.0, TOP_Y, tag='top')
m.windmill(183.0, TOP_Y + 3.4, 3.0, beats=8, arms=3, color='plough', tag='top')
m.lava(160.0, 176.0, TOP_Y - 6.0, TOP_Y - 2.5, water=True, tag='water')
wall(160.0, 176.0, TOP_Y - 7.0, TOP_Y - 6.0)                       # hot-spring basin floor
for k, sx in enumerate((172.0, 167.5, 163.0)):
    if k == 1: m.spin(sx, TOP_Y + 0.5, side=2.4, dirn=1, tag='S7')
    else: ground(sx - 1.2, sx + 1.2, TOP_Y + 0.5 - 0.6 * k, TOP_Y - 6.0, tag='S7')
PLAZA_Y = TOP_Y + 1.5
ground(142.0, 160.0, PLAZA_Y, tag='C5')
wall(140.0, 142.0, 46.0 + 2.0, PLAZA_Y + 6.0)                      # onsen house back wall (no hop up from the gondola station)
FINX = 150.0
B(FIN, FINX - 0.25, FINX + 0.25, PLAZA_Y, PLAZA_Y + 4.4)
sign(190.0, TOP_Y, 'left', size=2.6)
m.windmill(152.0, PLAZA_Y + 3.6, 3.0, beats=8, arms=3, color='paddle', tag='C5')   # prayer-wheel paddle on the finish plaza

# ── look ──
for (t_, x0, y0, x1, y1) in (("snowpeak", 60, 44, 100, 70), ("luge", -2, 10, 60, 50), ("lake", -2, -3, 60, 14),
                             ("onsen", 56, -3, 110, 44), ("gorge", 90, -3, 160, 70), ("snowfield", 160, -3, 212, 70)):
    m.zone(t_, x0, y0, x1, y1)
m.D('shrine_gate', CX, TRAP_Y, 1.0, .1); m.D('torii', 22, L1, .7, .25); m.D('onsen_house', FINX, PLAZA_Y, 1.0, .1)
m.D('snow_pine', 4, SHORE_Y, .7, .3); m.D('snow_pine', 88, 9.0, .7, .3); m.D('cable_tower', GX0 - 1, RIM_Y + 8.25, .8, .2)
m.D('cable_tower', GX1 + 1, RIM_Y + 8.25, .8, .2); m.D('fuji', 120, 56, 1.4, .7); m.D('steam', 168, TOP_Y - 2.5, .6, .2)

# ── checker metadata (onsen_check.py) ──
m.start_probe = [(CX - 1.0, TRAP_Y, -1, 'late'), (CX, TRAP_Y, -1, 'full')]
m.forks = [
    ('A ice luge', (12.0, L2), (8.0, SHORE_Y), ('A_safe',), ('A_risky',)),
    ('B geyser climb', (64.0, 9.0), (100.0, RIM_Y), ('B_safe',), ('B_risky',)),
    ('C gorge', (100.0, RIM_Y), (155.0, RIM_Y), ('C_safe', 'gondola'), ('C_risky', 'gondola')),
    ('C′ gondola vs bridge', (100.0, RIM_Y), (155.0, RIM_Y), ('C_safe', 'C_risky'), ('C_risky', 'gondola'), 'info'),
    ('D wind / ladder', (186.0, PIT), (182.0, TOP_Y), ('D_safe',), ('D_risky',)),
]
m.cpts = [('C1', 48, C1_Y + 1.5), ('C2', 66, 9.0 + 1.5), ('C3', 150, RIM_Y + 1.5), ('C4', 170, PIT + 1.5), ('C5 FINISH', FINX, PLAZA_Y + 1.5)]
m.secl = [('S1', 'SHRINE + SNOW FUNNEL', 62, H - 1.0), ('S2', 'ICE LUGE · ICICLE CAVE', 2, 56.0), ('S3', 'FROZEN LAKE', 18, 21.0),
          ('S4', 'GEYSER CLIMB ↑', 66.5, 26.0),
          ('S5', 'GORGE · ROPES / BRIDGE / GONDOLA', 98, 62.0), ('S6', 'BLOWERS + PLOUGHS ↓ · WIND ↑', 156, 31.0), ('S7', 'STONES → ONSEN', 156, 62.0)]
m.forkl = [('fork A', 37, 43.5), ('fork B', 74, 33.0), ('fork C', 124, 40.0), ('fork D', 196, 56.0)]
m.meta = dict(title="SAKURA DASH · map «Snowy Onsen Mountain» (concept 3)", leader_target=(60, 90),
              concept=os.path.expanduser('~/goober-diag/design/mapgen/3_onsen_mountain.png'),
              concept_caption="CONCEPT 3 (art, 3:1): the build keeps the zones — shrine start top-centre, ice luge left, frozen lake bottom-left, geysers centre, gorge with gondola/ropes/bridge, blowers + ploughs right, onsen finish top-right",
              palette=dict(sky_top=(120, 170, 220), sky_bot=(70, 110, 160), ground=(235, 240, 248), wall=(150, 160, 175), plat=(150, 100, 70),
                           windmill=(220, 70, 60), pend=(200, 235, 255), rope=(150, 110, 70)),
              legend=[((63, 182, 216), 'water = back to checkpoint'), ((200, 240, 255), 'ice slide (new)'), ((150, 90, 200), 'spin block'),
                      ((230, 250, 255), 'geyser (new)'), ((90, 100, 120), 'fan (new)'), ((220, 60, 60), 'gondola')],
              bot_ban=('B_risky_geyser', 'C_risky_ropes', 'gondola', 'D_risky_wind'))

LEVEL = m.level(startX=CX, startY=TRAP_Y + 0.8, startSpan=12.0, theme="snow", parSeconds=0)

if __name__ == '__main__':
    m.save(OUT, startX=CX, startY=TRAP_Y + 0.8, startSpan=12.0, theme="snow", parSeconds=0)
    print("onsen.json", len(m.blocks), "blocks; box", W, "x", H, "u")
