# MAPS2 · map «Sky Temple of Kites» (concept 6: ~/goober-diag/design/mapgen/6_sky_temple.png, spec mapgen/concepts.md §6)
# Rules: ~/goober-diag/design/maplang/MAP_LANGUAGE.md + Kris 25.12: snake route, every loop a different feature, risky/safe
# forks that merge (risky saves 2–5 s), ≥4 convergence points, rotating ≥1.5 per route screen, 104 BPM, leader 60–90 s,
# big ARROW SIGNS at turns / forks / non-obvious spots (ArrowSign placeholder → importer remaps to Sign 43).
# Template: ../onsen/onsen.py. Shared kit: ../common/maplib.py. Builder lessons T54/T61 applied up front: flat funnel wings,
# ladders with 1 u gaps between the columns, touching stair steps of 2.25 u, no hazard parked over a bot-safe lane.
# R1 exception: leader 60–90 s (Kris asked for long maps for these concepts). R5 exception: first fork at the shelf bottom
# (~15 s) because the concept puts the bounce-cloud zigzag between the ship and the wind tunnel.
#
# Box 210 × 68 u = 8.2 × 4.7 screens. y up. Snake: ↓ (ship hatch) ← ↓ → ↓ ← ↓ → (bounce-cloud shelves) → (wind tunnel)
# ↑ (lift column / ladder) → (kite swings / cloud bridge) → ↓ ← ↓ → ↓ ← ↓ (prayer-wheel corkscrew) ← ↑ FINISH pagoda.
#
#  y68 ┌─[ S1 SKY-SHIP trapdoor ]──┐                                                                              │
#      │  ▼ funnel                 │              ladder top ═ deck → 7 KITE ROPES (risky) ──────► C3 ──┐         │
#  y44 │ C1 plaza ←── (hole)       │                     ▲ │   └ cloud bridge, steps down/up (safe) ┘   ▼ T1 ←   │
#      │ L2 → → → bounce clouds    │              lift ▲ │ │ ladder                                 shaft ▼ T2 → │
#      │ L3 ← ← ← bounce clouds    │              tiles│ │ │      FLOATING PAGODA (FINISH) ◄─ stairs ◄─ T3 ←   │
#  y10 │ L4 → fork A: pad ↗ CATWALK (chimes, tengu tail-wind) ─► C2 ┘                              C4 floor ←    │
#  y0  └── lower cloud lane (headwind fans, paddles) ─► steps ↗ ──────────────────── cloud sea (kill) ──────────┘
#
# Forks (risky / safe) → merge:
#   A wind tunnel : bounce cloud up onto the catwalk (3 wind-chime saws, tengu tail-wind) / drop to the lower cloud lane
#                   (2 tengu headwind fans, paddles, steps back up)                                          → C2
#   B lift column : 6 lift tiles (MovingV, staggered) past the big rotating bell bar / 15-ledge ladder         → ladder top
#   C kite swings : 7 kite ropes / cloud bridge (touching steps down and up, pinwheels; nothing to fall through) → C3
#   D corkscrew   : drop shaft T1 → spin block → T2 (paddle at the exit) / ride T1 ← and T2 → in full          → T2
# Convergence: C1 ship plaza · C2 tunnel end (lift foot) · C3 kite landing · C4 corkscrew floor · C5 FINISH pagoda.
# Bots (NavGraph) use only static surfaces: every fork's safe lane is static (no pad, lift or rope needed).
# New types: none. Existing: Bounce 4 "cloud", SawArm 25 "chime", Fan 46 "tengu", MovingV 3 "tile", Windmill 22
# "bell"/"prayer"/"pinwheel", Rope 10 "kite", SpinBlock 41 "prayer", Kill 7 "cloudsea", ArrowSign → Sign 43.
#
# Run: python3 sky.py → sky.json (same folder). Import as Assets/Resources/Maps/trial_s.json (?trial=S).
import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)   # maplib copied next to this script
from maplib import *

OUT = os.path.join(HERE, 'sky.json')
W, H = 210.0, 68.0
m = Map("Sky Temple of Kites", W, H)
B, ground, plat, wall, cp, crate, sign = m.B, m.ground, m.plat, m.wall, m.cp, m.crate, m.sign

def cloud(x0, x1, top, tag=""): return plat(x0, x1, top, tag=tag)          # cloud shelf = Platform (0.5 thick)
def pad(cx, top, tag="pad"): return m.bounce(cx, top + 0.3, w=2.2, color='cloud', tag=tag)   # bounce cloud on a floor
def fan(x0, x1, floor, push, h=4.0, phase_beats=0, tag=""):  # Fan (46), skin tengu: sideways wind, 2 beats on / 2 off
    return B(FAN, x0, x1, floor, floor + h, speed=push, distance=phase_beats * BL, color='tengu', beat="xx..", tag=tag)
def chime(x, y, r=1.5, tag=""): return m.saw_arm(x, y, r, beats=4, blades=2, tag=tag)      # wind-chime blades (kill)
def prayer(x, y, r=3.0, tag=""): return m.windmill(x, y, r, beats=8, arms=3, color='prayer', tag=tag)
def cloudsea(x0, x1): B(KILL, x0, x1, 0.0, 0.8, color='cloudsea', tag='cloudsea')

# ── frame ──
m.section = 'frame'
wall(-2, 0, -2, H + 2); wall(W, W + 2, -2, H + 2); wall(-2, W + 2, -3, 0)

# ══ S1 · SKY-SHIP START (top-left ↓) → flat cloud funnel → C1 plaza (runs ← under the left wing) ═════════════════
m.section = 'S1'
CX = 22.0
CH_L, CH_R = 4.0, 40.0
TRAP_Y = 63.5
B(TRAPDOOR, CH_L + 2, CH_R - 2, TRAP_Y - 0.5, TRAP_Y, speed=0.25, distance=0, tag='pad_start')
wall(CH_L, CH_L + 2, 50.0, H + 0.6)                                 # hull walls
C1_Y = 44.5
wall(CH_R - 2, CH_R, C1_Y - SLAB, H + 0.6)
WING_Y, WING_BOT = 50.0, 49.4                                      # flat wings (T54/T61: no stairs in a funnel)
ground(CH_L + 2, CX - 2, WING_Y, WING_BOT, tag='funnel')
ground(CX + 2, CH_R - 2, WING_Y, WING_BOT, tag='funnel')
wall(CX + 2, CH_R - 2, C1_Y - SLAB, WING_BOT)                      # fill under the right wing (no dead pocket)
ground(CH_L, CX + 2, C1_Y, tag='C1')                               # C1 deck plaza x 4..24 (hole 0..4 at its left end)
m.cp(14, C1_Y)
m.windmill(11.0, C1_Y + 2.5, 2.2, beats=8, arms=3, color='pinwheel', tag='C1')
for bx, by in ((CX - 4.0, 57.0), (CX + 4.0, 57.0), (CX, 54.2)):     # lantern bumpers in the hatch drop
    m.bumper(bx, by, d=1.8, color='lantern', tag='bumper')
m.windmill(CX - 10.5, 56.0, 2.4, beats=8, arms=3, color='pinwheel', tag='S1')
m.windmill(CX + 10.5, 56.0, 2.4, beats=8, arms=3, color='pinwheel', tag='S1')
sign(CX, C1_Y, 'left', size=2.4)
sign(6.5, C1_Y, 'down-left', size=2.2)

# ══ S2 · BOUNCE-CLOUD SHELVES ↓ (zigzag L2 → L3 ← L4 →; bounce clouds pop you up, paddles knock you back) ═══════
m.section = 'S2'
L2, L3, L4 = 33.0, 21.5, 10.0
SH_R = 36.0
wall(SH_R, SH_R + 2, L3 - 0.5, C1_Y - SLAB)                        # right cliff of the shelves (no skipping to the catwalk)
cloud(0, 32.0, L2, tag='S2')                                       # L2 → (drop at its right end 32..36)
pad(12.0, L2); pad(25.0, L2)
m.windmill(19.0, L2 + 3.4, 3.0, beats=8, arms=3, color='pinwheel', tag='S2')
cloud(4.0, SH_R, L3, tag='S2')                                     # L3 ← (hole 0..4 at its left end)
pad(26.0, L3); pad(13.0, L3)
m.windmill(19.5, L3 + 3.4, 3.0, beats=8, arms=3, color='pinwheel', tag='S2')
sign(3.5, L2, 'right', size=2.2); sign(29.0, L2, 'down-right', size=2.2)
sign(32.5, L3, 'left', size=2.2); sign(7.0, L3, 'down-left', size=2.2)

# ══ S3 · WIND TUNNEL → (fork A): bounce cloud ↗ catwalk with chimes (risky) / lower cloud lane, headwind (safe) ═
m.section = 'S3'
ground(0, 24.0, L4, 0.0, tag='L4')                                 # L4 → (solid under it)
m.cp(8, L4)
m.windmill(16.0, L4 + 3.4, 3.0, beats=8, arms=3, color='pinwheel', tag='L4')
cloud(24.0, 28.0, L4, tag='L4')
HOLE_A = (28.0, 31.0)                                              # safe: drop through here to the lower lane
cloud(31.0, SH_R, L4, tag='A_risky')
pad(34.0, L4, tag='A_risky_pad')                                   # risky: bounce cloud → catwalk
LOW_Y, CAT_Y = 2.0, 16.5
ground(24.0, 92.0, LOW_Y, 0.0, tag='A_safe')                       # lower cloud lane
m.windmill(44.0, LOW_Y + 3.4, 3.0, beats=8, arms=3, color='pinwheel', tag='A_safe')
fan(52.0, 62.0, LOW_Y, -6.0, phase_beats=0, tag='A_safe'); fan(70.0, 80.0, LOW_Y, -6.0, phase_beats=2, tag='A_safe')
crate(66.0, LOW_Y, tag='A_safe')
m.windmill(86.0, LOW_Y + 3.4, 3.0, beats=8, arms=3, color='pinwheel', tag='A_safe')
m.windmill(35.0, LOW_Y + 3.4, 3.0, beats=8, arms=3, color='pinwheel', tag='A_safe')
for k, (a, b_) in enumerate(((92.0, 94.5), (94.5, 97.0), (97.0, 99.5))):   # touching steps 2 u
    ground(a, b_, LOW_Y + 2.0 * (k + 1), 0.0, tag='A_safe')
CAT_X1 = 101.0
cloud(38.0, CAT_X1, CAT_Y, tag='A_risky')                          # catwalk (falls land on the lower lane, R11)
for cx in (56.0, 70.0, 84.0): chime(cx, CAT_Y + 2.3, 1.5, tag='A_risky')
C2_Y, C2_X0, C2_X1 = 10.0, 99.5, 118.0
ground(C2_X0, C2_X1, C2_Y, 0.0, tag='C2')                          # C2 lift foot
m.cp(106, C2_Y)
sign(5.0, L4, 'right', size=2.2)
sign(20.5, L4, 'up-right', 'risky', size=2.2); sign(26.0, L4, 'down', 'safe', size=2.0)
sign(30.0, LOW_Y, 'right', size=2.4); sign(90.0, LOW_Y, 'up-right', size=2.2)
sign(41.0, CAT_Y, 'right', size=2.2)

# ══ S4 · LIFT COLUMN ↑ (fork B): staggered lift tiles + big bell bar (risky) / 15-ledge ladder (safe) ═══════════
m.section = 'S4'
TOP_LEDGE = 50.0
LADC = ((110.0, 113.5), (114.5, 118.0))                            # 1 u gap between the columns (T61)
RISE = (TOP_LEDGE - C2_Y) / 15.0                                   # 2.667 u
for k in range(1, 16):
    a, b_ = LADC[(k + 1) % 2]
    plat(a, b_, C2_Y + RISE * k, tag='ladder_top' if k == 15 else 'B_safe')
wall(118.0, 120.0, C2_Y, 52.0 - SLAB)                              # column frame (right), carries the deck
LIFT_S = 2 * math.pi / (8 * BL)                                    # 8 beats per bob
tiles = []
for k in range(6):
    cy = 14.0 + 6.4 * k
    x0, x1 = ((101.5, 104.5), (105.5, 108.5))[k % 2]
    B(MOVV, x0, x1, cy - 0.25, cy + 0.25, speed=LIFT_S, distance=1.5, color='tile', tag='B_lift')
    tiles.append(((x0 + x1) / 2, cy + 0.25))
m.windmill(104.5, 30.0, 5.0, beats=16, arms=2, color='bell', tag='B_lift')   # big rotating bell bar (Ø10)
lp = [(103.0, C2_Y + 0.7)] + [(x, y + 0.7) for (x, y) in tiles] + [(111.5, TOP_LEDGE + 0.7)]
m.special('lift', (103.0, C2_Y), (111.5, TOP_LEDGE), 1.0 + 6 * 0.75, lp, tag='B_lift')
sign(102.5, C2_Y, 'up', 'risky', size=2.0); sign(116.0, C2_Y, 'up', 'safe', size=1.8)

# ══ S5 · KITE SWINGS → (fork C): 7 kite ropes (risky) / cloud bridge with touching steps (safe) → C3 ═════════════
m.section = 'S5'
DECK_Y = 52.0
ground(118.0, 128.0, DECK_Y, tag='deck')
m.cp(122, DECK_Y)
ANCH, ROPE_L = 61.0, 8.0
ROPES = [132.0 + 5.5 * k for k in range(7)]
for rx in ROPES: B(ROPE, rx - 0.15, rx + 0.15, ANCH - ROPE_L, ANCH, color='kite', tag='C_kites')
C3_X0, C3_X1 = 169.0, 196.0
rp = [(127.0, DECK_Y + 0.7)] + [(rx, ANCH - ROPE_L - 0.6) for rx in ROPES] + [(C3_X0 + 1.5, DECK_Y + 0.7)]
m.special('ropes', (127.0, DECK_Y), (C3_X0 + 1.5, DECK_Y), (C3_X0 + 1.5 - 127.0) / 10.0 + 0.9, rp, tag='C_kites')
BR_Y = DECK_Y - 2.1 * 6
for k, a in enumerate((128.0, 130.5, 133.0, 135.5, 138.0)):        # touching steps down (2.1 u)
    ground(a, a + 2.5, DECK_Y - 2.1 * (k + 1), tag='C_safe')
ground(140.5, 156.5, BR_Y, tag='C_safe')                           # cloud bridge
for k, a in enumerate((156.5, 159.0, 161.5, 164.0, 166.5)):        # touching steps up
    ground(a, a + 2.5, BR_Y + 2.1 * (k + 1), tag='C_safe')
m.windmill(144.5, BR_Y + 3.4, 3.0, beats=8, arms=3, color='pinwheel', tag='C_safe')
m.windmill(152.5, BR_Y + 3.4, 3.0, beats=8, arms=3, color='pinwheel', tag='C_safe')
ground(C3_X0, C3_X1, DECK_Y, tag='C3')
m.cp(182, DECK_Y)
prayer(176.0, DECK_Y + 3.4, tag='C3')
sign(121.0, DECK_Y, 'right', 'risky', size=2.2); sign(126.5, DECK_Y, 'down-right', 'safe', size=1.8)
sign(192.5, DECK_Y, 'down-right', size=2.4)

# ══ S6 · PRAYER-WHEEL CORKSCREW ↓ (fork D on T1/T2): drop shaft (risky) / tiers in full (safe) ═════════════════
m.section = 'S6'
T1, T2, T3, T4 = 41.5, 30.5, 20.0, 8.0
# T1 ← : landing part with a spin block, shaft hole 186..189, then the safe part to the left end
cloud(189.0, 200.6, T1, tag='tier'); m.spin(201.8, T1, side=2.4, dirn=1, tag='tier'); cloud(203.0, W, T1, tag='tier')
cloud(175.0, 186.0, T1, tag='D_safe')
prayer(180.5, T1 + 3.4, tag='D_safe'); prayer(196.0, T1 + 3.4, tag='tier')
wall(184.0, 186.0, 33.0, T1 - 0.5)                                 # shaft wall: the drop always lands on the spin block
cloud(186.0, 190.0, 36.0, tag='D_risky')                           # shaft ledge: every fall through the hole lands here
m.spin(191.2, 36.0, side=2.4, dirn=-1, tag='D_risky')             # prayer block at the ledge exit
# T2 → : wall at the left end (no dropping past T3), safe part, landing part, drop at the right end 206..210
wall(167.0, 169.0, T4 + 3.0, BR_Y + 2.1 * 5 - SLAB)                 # corkscrew outer wall (T4 runs under it; top = last bridge step)
cloud(169.0, 174.0, T2, tag='D_safe'); m.spin(175.2, T2, side=2.4, dirn=1, tag='D_safe'); cloud(176.4, 186.0, T2, tag='D_safe')
cloud(186.0, 206.0, T2, tag='tier')
prayer(193.0, T2 + 3.4, tag='tier'); prayer(180.5, T2 + 3.4, tag='D_safe')
# T3 ← : two spin blocks, drop at the left end onto the floor
cloud(172.0, 182.0, T3, tag='S6'); m.spin(183.2, T3, side=2.4, dirn=-1, tag='S6'); cloud(184.4, 194.0, T3, tag='S6')
m.spin(195.2, T3, side=2.4, dirn=1, tag='S6'); cloud(196.4, W, T3, tag='S6')
prayer(189.0, T3 + 3.4, tag='S6'); prayer(177.0, T3 + 3.4, tag='S6'); prayer(203.5, T3 + 3.4, tag='S6')
sign(206.0, T1, 'left', size=2.2); sign(191.0, T1, 'down', 'risky', size=2.0); sign(183.0, T1, 'left', 'safe', size=2.0)
sign(171.0, T2, 'right', size=2.0); sign(203.0, T2, 'down-right', size=2.2)
sign(206.0, T3, 'left', size=2.2); sign(174.5, T3, 'down-left', size=2.2)

# ══ S7 · FLOOR C4 ← stairs ↑ → FLOATING PAGODA FINISH (centre-right, mid) ═════════════════════════════════════
m.section = 'S7'
ground(160.0, W, T4, 0.0, tag='C4')
m.cp(185, T4)
prayer(196.0, T4 + 3.4, tag='C4'); prayer(178.0, T4 + 3.4, tag='C4')
for k, a in enumerate((157.5, 155.0, 152.5, 150.0, 147.5)):        # touching steps up-left (2.25 u)
    ground(a, a + 2.5, T4 + 2.25 * (k + 1), 0.0, tag='S7')
ISL_Y = T4 + 2.25 * 6                                              # 21.5
ground(124.0, 147.5, ISL_Y, ISL_Y - 5.0, tag='C5')                 # floating pagoda island
cloudsea(120.0, 147.5)
FINX = 133.0
B(FIN, FINX - 0.25, FINX + 0.25, ISL_Y, ISL_Y + 4.4)
m.windmill(141.0, ISL_Y + 3.4, 3.0, beats=8, arms=3, color='prayer', tag='C5')
sign(165.0, T4, 'up-left', size=2.4)

# ── look ──
for (t_, x0, y0, x1, y1) in (("skyship", -2, 44, 42, 70), ("cloudshelf", -2, 8, 40, 44), ("windtunnel", 20, -3, 100, 30),
                             ("liftcolumn", 96, -3, 122, 70), ("kites", 122, 40, 200, 70), ("corkscrew", 160, -3, 212, 50),
                             ("pagoda", 118, -3, 160, 40)):
    m.zone(t_, x0, y0, x1, y1)
m.D('sky_ship', CX, TRAP_Y, 1.2, .1); m.D('tengu_fan', 38.5, CAT_Y + 2, .7, .1); m.D('tengu_fan', 81.0, LOW_Y + 2, .6, .1)
m.D('bell_tower', 104.5, 52, .9, .2); m.D('pagoda', FINX, ISL_Y, 1.0, .1); m.D('floating_island', 70, 40, .9, .6)
m.D('floating_island', 60, 58, .7, .7); m.D('kite', 150, 64, .6, .4); m.D('cloud', 80, 30, 1.0, .5); m.D('sakura', 128, ISL_Y, .6, .2)

# ── checker metadata (sky_check.py) ──
m.start_probe = [(CX - 1.0, TRAP_Y, -1, 'late'), (CX, TRAP_Y, -1, 'full')]
m.forks = [
    ('A wind tunnel', (14.0, L4), (108.0, C2_Y), ('A_safe',), ('A_risky',)),
    ('B lift column', (108.0, C2_Y), (123.0, DECK_Y), ('B_safe',), ('B_lift',)),
    ('C kite swings', (122.0, DECK_Y), (180.0, DECK_Y), ('C_safe',), ('C_kites',)),
    ('D corkscrew shaft', (206.0, T1), (199.0, T2), ('D_safe',), ('D_risky',)),
]
m.cpts = [('C1', 14, C1_Y + 1.5), ('C2', 108, C2_Y + 1.5), ('C3', 182, DECK_Y + 1.5), ('C4', 185, T4 + 1.5), ('C5 FINISH', FINX, ISL_Y + 1.5)]
m.secl = [('S1', 'SKY-SHIP HATCH', 7, H - 1.0), ('S2', 'BOUNCE-CLOUD SHELVES', 1, 41.5), ('S3', 'WIND TUNNEL', 44, 27.0),
          ('S4', 'LIFT ↑ BELL', 86, 62.0), ('S5', 'KITE SWINGS · CLOUD BRIDGE', 128, H - 1.0),
          ('S6', 'PRAYER CORKSCREW ↓', 160, 64.0), ('S7', 'PAGODA', 124, 33.0)]
m.forkl = [('fork A', 60, 14.0), ('fork B', 110, 56.0), ('fork C', 140, 50.0), ('fork D', 186, 46.0)]
m.meta = dict(title="SAKURA DASH · map «Sky Temple of Kites» (concept 6)", leader_target=(60, 90),
              concept=os.path.expanduser('~/goober-diag/design/mapgen/6_sky_temple.png'),
              concept_caption="CONCEPT 6 (art, 3:1): the build keeps the zones — sky-ship top-left, bounce-cloud zigzag left, wind tunnel bottom, lift column + bell centre, kites top, corkscrew right, floating pagoda finish centre-right",
              palette=dict(sky_top=(110, 190, 240), sky_bot=(170, 220, 250), ground=(245, 248, 255), wall=(40, 120, 120), plat=(235, 240, 250),
                           windmill=(230, 180, 60), pend=(230, 180, 50), rope=(220, 70, 90)),
              legend=[((240, 240, 250), 'chime saw'), ((90, 100, 120), 'tengu fan'), ((150, 90, 200), 'prayer spin block'),
                      ((232, 60, 60), 'bounce cloud'), ((220, 70, 90), 'kite rope')],
              bot_ban=('A_risky_pad', 'B_lift', 'C_kites'))

LEVEL = m.level(startX=CX, startY=TRAP_Y + 0.8, startSpan=12.0, theme="sky", parSeconds=0)

if __name__ == '__main__':
    m.save(OUT, startX=CX, startY=TRAP_Y + 0.8, startSpan=12.0, theme="sky", parSeconds=0)
    print("sky.json", len(m.blocks), "blocks; box", W, "x", H, "u")
