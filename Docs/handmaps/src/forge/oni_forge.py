# MAPS2 · map «Oni Forge Volcano» (concept 5: ~/goober-diag/design/mapgen/5_oni_forge.png, spec mapgen/concepts.md §5)
# Rules: ~/goober-diag/design/maplang/MAP_LANGUAGE.md + Kris 25.12: snake route, every loop a different feature, risky/safe
# forks that merge (risky saves 2–5 s), ≥4 convergence points, rotating ≥1.5 per route screen, 104 BPM, leader 60–90 s,
# big ARROW SIGNS at turns / forks / non-obvious spots (placeholder BlockType ArrowSign).
# Template: ~/goober-diag/design/flagship/flagship_hanami.py. Shared kit: ../common/maplib.py.
# R1 exception: leader 60–90 s (Kris asked for long maps for these two concepts).
#
# Box 210 × 68 u = 8.2 × 4.7 screens. y up. Snake: ↓ (cauldron) ← (forge line) ↓ (anvil shaft) → (lava river)
# → (obsidian stones, up and over a ridge) ↑ (gear maze, zigzag → ← →) ← (geyser ridge) → FINISH at the oni mask.
#
#  y68 ┌──────────────────────[ S1 CAULDRON trapdoor ]─────────── crater rim · oni mask ───────────────────────┐
#      │ S2 FORGE LINE ← belt + 3 crushers (risky)    │ 2 cogs+anvils │ C5 FINISH ← S8 GEYSER RIDGE ← catwalk (safe)  │
#  y40 │ C2 ← catwalk + hammers (safe) ←── C1 floor ──┘  bumpers      │ plaza   stones + lava jets (risky)  C4 ◄─┐     │
#      │▼                                                             │                         S7 F3 → cog ride │ (E) │
#      │S3 ANVIL SHAFT (big drop, gear at the bottom)                 │                         S7 F2 ← chimney  │ (D) │
#      │▼ take-off ─ 4 chains → zipline (risky) ───────┐              │                         S6 F1 → spring   │ (C) │
#  y8  │► S4 LAVA RIVER: islands, crumble bridges, flippers (safe) ─ C3 ► S5 OBSIDIAN RIDGE ↑↓ ► S6 maze base       │
#  y0  └────────────────────────────────────────── lava = back to checkpoint ─────────────────────────────────────┘
#
# Forks (risky / safe) → merge:
#   A forge line : conveyor belt under 3 crushers (from the left funnel wing) / floor lane + catwalk with swinging hammers → C2
#   B lava river : 4 chain hooks (Rope) → cable (Zipline) to C3   / islands + crumbling obsidian bridges + 2 flippers   → C3
#   C maze F1→F2 : anvil spring (Bounce) through a hole, saw arm  / ladder ledges at the right wall                     → F2
#   D maze F2→F3 : wall-jump chimney (Wall ×2) with a saw inside  / ladder ledges at the left wall                      → F3
#   E maze F3→F4 : ride the brass cog (Wheel, 8 beats/turn) + saw / ladder ledges at the right wall                     → F4
#   F geyser ridge: stepping stones over a lava trough, lava geysers + iron bars / high catwalk (crates, gear, bar)      → C5
# Convergence: C1 funnel floor · C2 forge-line end · C3 river plaza · C4 maze top · C5 finish plaza. Checkpoints at every
# C-point + shaft bottom + maze base + maze F2 (R15 ≈ every 10 s).
# Bots (NavGraph) use only static surfaces: every fork's safe lane is static (no springs / ropes needed).
# New types: ArrowSign (43), Geyser (44) — see missing_objects.md. Cogs = existing Wheel (40) / Windmill (22) with colorHex "cog".
#
# Run: python3 oni_forge.py → oni_forge.json (same folder). Import as Assets/Resources/Maps/trial_f.json (?trial=F).
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from maplib import *

OUT = os.path.join(HERE, 'oni_forge.json')
W, H = 210.0, 68.0
m = Map("Oni Forge Volcano", W, H)
B, ground, plat, wall, cp, crate, crumble = m.B, m.ground, m.plat, m.wall, m.cp, m.crate, m.crumble
sign = m.sign

# ── frame ──
m.section = 'frame'
wall(-2, 0, -2, H + 2); wall(W, W + 2, -2, H + 2); wall(-2, W + 2, -3, 0)

# ══ S1 · CAULDRON START + GEAR CHUTE (top centre ↓) ═══════════════════════════════════════════════════════════
m.section = 'S1'
CX = 84.0                                   # chute centre = funnel exit centre
CH_L, CH_R = 66.0, 102.0                    # chute inner walls (x of the inner faces)
TRAP_Y = 63.5
B(TRAPDOOR, CH_L + 2, CH_R - 2, TRAP_Y - 0.5, TRAP_Y, speed=0.25, distance=0, tag='pad')
wall(CH_L, CH_L + 2, 55.0, H + 0.6)          # cauldron rim walls (the belt door is under the left one: 46..55)
wall(CH_R - 2, CH_R, 40.0, H + 0.6)          # right chute wall, closed down to the C1 floor
C1_Y = 40.0
WING_N, WING_RISE, WING_BOT = 7, 0.4, 43.0
# T54: the 7 × 0.4 u wing stairs jammed the bots (31 of 32 piled on the right wing against the chute wall) → flat funnel
# floors either side of the exit; the left wing keeps 2 real steps (1.2 u, a hop each) up to the belt = fork A risky.
ground(CX - 10, CX - 2, 43.6, WING_BOT, tag='funnel')
ground(CX - 14, CX - 10, 44.8, WING_BOT, tag='A_risky'); ground(CX - 16, CX - 14, 46.0, WING_BOT, tag='A_risky')
ground(CX + 2, CH_R - 2, 43.6, WING_BOT, tag='funnel')
wall(CX + 2, CH_R - 2, C1_Y - SLAB, WING_BOT)                       # fill under the right wing (no dead pocket)
C1 = ground(52, CX + 2, C1_Y, tag='C1')                            # C1 funnel floor; runs ← under the left wing (3 u)
m.cp(60, C1_Y)
# gear chute: 2 rideable brass cogs flank the drop, anvil bumpers in the middle (chaos, never a kill)
m.wheel(CX - 11.5, 55.5, 4.0, beats=16, cabins=4, color='cog', tag='cog')   # T54: 3 u higher — the cabins scooped the bots off the wing floor
m.wheel(CX + 11.5, 55.5, 4.0, beats=-16, cabins=4, color='cog', tag='cog')
for bx, by in ((CX - 4.0, 56.5), (CX + 4.0, 56.5), (CX, 53.5)):
    m.bumper(bx, by, d=1.8, color='anvil', tag='bumper')
sign(CX - 5.0, 43.6, 'up-left', 'risky', size=2.0)  # on the left wing: up to the belt door ← RISKY
sign(CX, C1_Y, 'left', 'safe')                               # under the exit: floor lane ← SAFE
sign(CX + 6.0, 43.6, 'left')                  # right wing: slide to the exit

# ══ S2 · FORGE LINE ← (fork A): belt under 3 crushers (risky) / floor lane + catwalk with hammers (safe) ═══════
m.section = 'S2'
BELT_Y = 43.6 + WING_RISE * (WING_N - 1)                           # 46.0 = outer wing step
ROOF_Y = 54.0
m.belt(22, CH_L + 2, BELT_Y, -6.0, tag='A_risky')                  # moves WITH you (←)
for k, cx in enumerate((58.0, 46.5, 35.0)):   # T54: 8-beat cycle (was 4: nobody can stop on a belt → 160 crusher deaths in 150 s)
    m.crusher(cx, BELT_Y, ROOF_Y, w=2.4, beats=8, phase_beats=(0, 4, 0)[k], tag='A_risky')
wall(10, CH_L + 2, ROOF_Y, ROOF_Y + 2.0)                           # forge roof (crusher housings hang from it)
CAT_Y = 37.0
ground(14, 34, CAT_Y, tag='C2'); CAT = ground(34, 52, CAT_Y, tag='A_safe')   # catwalk ← (C2 = its left end x 14..34)
crate(46.5, CAT_Y, tag='A_safe')
crate(56.0, C1_Y, tag='A_safe')
B(BARRIER, 62.0, 66.5, C1_Y, C1_Y + 0.4, speed=-1, distance=4 * BL, tag='A_safe')   # bellows flipper on the C1 floor
B(SEESAW, 72.0, 77.0, C1_Y, C1_Y + 0.35, tag='C1')                 # tilting anvil plank under the left wing
m.pendulum(43.0, BELT_Y - 0.6, 7.2, beats=8, phase=0.0, tag='A_safe')   # forge hammers swinging from under the belt
m.pendulum(33.5, BELT_Y - 0.6, 7.2, beats=8, phase=0.5, tag='A_safe')
m.cp(26, CAT_Y)                                                    # C2
sign(50.0, CAT_Y, 'left'); sign(17.5, CAT_Y, 'down-left')          # catwalk on / shaft ahead
wall(14, 80, 19.6, CAT_Y - SLAB)                                   # rock mass under the forge line (rope beam = its underside)
wall(52, 80, CAT_Y - SLAB, C1_Y - SLAB)

# ══ S3 · ANVIL SHAFT ↓ (big drop 29 u): bumpers + spin blocks to bounce off ═════════════════════════════════════
m.section = 'S3'
SH_FLOOR = 8.0
ground(0, 22, SH_FLOOR, 0.0, tag='S3floor')
m.spin(4.0, 31.0, side=2.6, dirn=1, tag='S3'); m.spin(10.0, 24.5, side=2.6, dirn=-1, tag='S3'); m.spin(4.0, 18.0, side=2.6, dirn=1, tag='S3')
m.bumper(11.0, 30.0, d=1.8, color='anvil', tag='S3'); m.bumper(3.5, 24.0, d=1.8, color='anvil', tag='S3')
m.cp(6, SH_FLOOR)
m.windmill(7.0, SH_FLOOR + 3.6, 3.4, beats=8, arms=2, color='cog', tag='S3')     # gear at the shaft bottom: land, dodge, go →
sign(8.5, SH_FLOOR, 'right')

# ══ S4 · LAVA RIVER → (fork B): 6 chain hooks (risky) / islands + crumbling obsidian bridges (safe) → C3 ══════════
m.section = 'S4'
m.lava(22, 142, -1.0, 5.0)
ISL = [(22, 32), (38, 48), (54, 60)]
for (a, b_) in ISL: ground(a, b_, SH_FLOOR, 0.0, tag='B_safe')
for a in (32, 48, 60):
    crumble(a, a + 3, SH_FLOOR, tag='B_safe'); crumble(a + 3, a + 6, SH_FLOOR, tag='B_safe')
TK = plat(23.0, 29.0, 10.6, tag='B_risky')                         # take-off ledge on island 1 (risky: chains → cable)
ROPE_ANCHOR, ROPE_L = 19.6, 7.5
ROPES = [31.0, 36.5, 42.0, 47.5]                                   # 4 chain hooks (Rope) under the rock beam
for rx in ROPES: m.rope(rx, ROPE_ANCHOR, ROPE_L, tag='B_risky')
ZP = plat(49.5, 53.5, 13.9, tag='B_risky')                         # cable platform: grab the zipline's high end
ZX0, ZX1, ZY0, ZY1 = 53.0, 94.0, 10.2, 15.0
B(ZIP, ZX0, ZX1, ZY0, ZY1, speed=1, distance=0, tag='B_risky')    # existing Zipline (15): high end top-left → low end over C3
for bx in (40.5, 55.0):                                            # anvil bellows flippers on the islands toss you back ←
    B(BARRIER, bx, bx + 4.5, SH_FLOOR, SH_FLOOR + 0.4, speed=-1, distance=4 * BL, tag='B_safe')
rope_path = [(28.5, 11.3)] + [(rx, ROPE_ANCHOR - ROPE_L - 0.6) for rx in ROPES] + [(51.0, 14.6)]
m.special('ropes', (28.5, 10.6), (51.0, 13.9), (51.0 - 28.5) / 10.0 + 0.9, rope_path, tag='B_risky_ropes')
ZL = ((ZX1 - ZX0) ** 2 + (ZY1 - ZY0) ** 2) ** 0.5
ZT = 1.22 + max(0.0, ZL - 13.9) / 17.0                              # Zipline: V0 6, ACC 9, VMAX 17 (Mechanics.cs)
m.special('zipline', (52.5, 13.9), (94.5, SH_FLOOR), ZT + 0.3, [(52.5, 14.6), (ZX0, ZY1 - 1.05), (ZX1, ZY0 - 1.05), (94.5, SH_FLOOR + 0.7)], tag='B_risky_zip')
C3_X0, C3_X1 = 66.0, 100.0
ground(C3_X0, C3_X1, SH_FLOOR, 0.0, tag='C3')
m.cp(82, SH_FLOOR)
m.windmill(90.0, SH_FLOOR + 3.3, 3.4, beats=8, arms=4, color='cog', tag='C3')     # big gear sweeping the river plaza
sign(26.0, 10.6, 'right', 'risky'); sign(30.6, SH_FLOOR, 'right', 'safe', size=2.4); sign(97.0, SH_FLOOR, 'right')

# ══ S5 · OBSIDIAN STONES → over the lava: spinning obsidian blocks + saw arms + a crusher ══════════════════════
m.section = 'S5'
# up over the obsidian ridge and down again (↑ ↓ inside the → run)
ground(103, 106, 10.5, 0.0, tag='S5'); m.spin(110.0, 13.5, side=2.6, dirn=1, tag='S5')
ground(114, 117, 16.5, 0.0, tag='S5'); ground(119.7, 122.3, 18.8, 0.0, tag='S5')   # T54: plain obsidian pillar, 2.3 u step = single jump (bots waited forever before the spin block under the saw)
ground(125, 129, 22.5, 0.0, tag='S5'); m.spin(133.0, 18.5, side=2.6, dirn=1, tag='S5')
ground(136.5, 139.5, 15.0, 0.0, tag='S5')
m.saw_arm(110.0, 17.9, 1.6, beats=4, blades=2, tag='S5')   # T54: the 2nd saw (121) removed: bots waited forever under it
m.crusher(127.0, 22.5, 29.5, w=2.4, beats=4, phase_beats=2, tag='S5')
m.D('obsidian_ridge', 127, 20.5, .8, .3)

# ══ S6 + S7 · GEAR MAZE ↑ zigzag (forks C, D, E): every climb its own trick — anvil spring / wall-jump chimney / brass cog ride
#    (risky) vs ladder ledges (safe); S6 = base → F2, S7 = F2 → F4 ═══════════════════════════════════════════
m.section = 'S6'
BASE = 12.0
ground(142, 160, BASE, 0.0, tag='maze'); ground(160, W, BASE, 0.0, tag='maze')   # maze base (T54: split for dense take-off samples)
wall(142, 144, 17.5, 44.0)   # maze left wall (T54: door 5.5 u — at 3.5 the drop from the last obsidian stone hit its underside)
m.cp(150, BASE)
FS = 8.25                                                          # floor spacing = 3 single jumps of 2.75
F1, F2, F3, F4 = BASE + FS, BASE + 2 * FS, BASE + 3 * FS, BASE + 4 * FS   # 20.25 28.5 36.75 45.0
LADDER = 2.75
# base → F1 (shared): ladder at the left wall
plat(144, 148, BASE + LADDER, tag='maze'); plat(149, 153, BASE + 2 * LADDER, tag='maze')
ground(154, 196, F1, tag='maze'); ground(196, W, F1, tag='maze')   # F1 → (T54: split so NavGraph samples take-offs densely under the C_safe ladder)
sign(150.0, BASE, 'up'); sign(158.0, F1, 'right')
m.windmill(166.0, F1 + 3.2, 3.4, beats=8, arms=4, color='cog', tag='maze'); m.windmill(180.0, F1 + 3.2, 3.2, beats=8, arms=3, color='cog', tag='maze')
# F1 → F2 (fork C): spring at x 190 through a hole in F2 / ladder at the right wall
SPR_C = 190.0
m.bounce(SPR_C, F1 + 0.3, w=2.2, color='anvil', tag='C_risky_spring')   # anvil spring (Bounce 4)
m.saw_arm(SPR_C, F1 + 4.1, 1.3, beats=4, blades=2, tag='C_risky')
plat(W - 4, W, F1 + LADDER, tag='C_safe'); plat(W - 9, W - 5, F1 + 2 * LADDER, tag='C_safe')
ground(144, SPR_C - 2.0, F2, tag='maze'); ground(SPR_C + 2.0, W - 10, F2, tag='C_safe')   # F2 ← (hole over the spring)
sign(SPR_C - 4.0, F1, 'up', 'risky'); sign(W - 6.0, F1, 'up', 'safe'); sign(SPR_C - 5.0, F2, 'left')
m.cp(176, F2)
# T54: F2 gear at 164 removed (under the new D_safe walkway it swept the whole floor height: no gap to pass)
m.section = 'S7'
# F2 → F3 (fork D): wall-jump CHIMNEY with a saw inside (risky; NavGraph kind 3, bots can climb it) / ladder at the left wall
CH_X = 179.0   # T54: was 158 = under the geyser trough floor (F3 there is a 1.85 u tunnel: no jump over the chimney hole) → moved right into the open
B(WALL, CH_X - 1.5, CH_X, F2 + 2.1, F3, tag='maze')               # both walls float 2.1 u over F2: you walk in under them
B(WALL, CH_X + 3.5, CH_X + 5.0, F2 + 2.1, F3, tag='maze')         # their tops are part of F3 (exit either side)
m.saw_arm(CH_X + 1.75, F2 + 5.4, 1.0, beats=4, blades=1, tag='D_risky')
m.special('chimney', (CH_X + 1.75, F2), (CH_X + 6.0, F3), FS / 7.0 + 0.5,
          [(CH_X + 1.75, F2 + 0.7), (CH_X + 0.5, F2 + 3.5), (CH_X + 3.0, F2 + 6.0), (CH_X + 1.75, F3 + 1.2), (CH_X + 6.0, F3 + 0.7)], tag='D_risky_chim')
# T54: F3 left of x 176 lies under the geyser trough floor (ceiling 38.6) → a 1.85 u tunnel where nobody can jump up onto it.
# D_safe now = ladder step + a long low walkway at F2 + 2 ladders (34.0, 4.6 u headroom) to x 176, then one hop onto the chimney's left wall top.
plat(144, 148, F2 + LADDER, tag='D_safe'); plat(149, 176, F2 + 2 * LADDER, tag='D_safe')
ground(CH_X + 5.0, W, F3, tag='maze')       # F3 → (hole over the chimney)
sign(CH_X + 7.0, F2, 'up-left', 'risky'); sign(150.5, F2, 'up', 'safe')   # T54: no sign in the F3 tunnel (the trough floor is its ceiling)
# T54: F3 windmill at 176 removed (it sat in the new chimney exit)
# F3 → F4 (fork E): ride the big brass COG up through a hole in F4 (risky: saw at the top) / ladder at the right wall
COG_X, COG_R = 192.0, 4.0
COG_Y = F3 + COG_R - 0.25 + 0.4                                    # bottom cabin floor 0.4 u over F3, top cabin 0.15 u over F4
m.wheel(COG_X, COG_Y, COG_R, beats=8, cabins=4, color='cog', tag='E_risky')   # 8 beats per turn: rim 5.4 u/s (R9 ≤ 5.5)
# T54: cog-exit saw removed (it sat on the drop from the E_safe bridge to C4)
COG_T = (8 * BEAT / 4) / 2 + 4 * BEAT + 0.3                        # wait half a cabin gap + half a turn + step off
m.special('cog', (COG_X, F3), (COG_X - 5.0, F4), COG_T, [(COG_X, F3 + 1.1)] +
          [(COG_X + COG_R * __import__('math').cos(a / 10.0), COG_Y + COG_R * __import__('math').sin(a / 10.0) + 0.9) for a in range(-16, 17, 4)][::-1] +
          [(COG_X - 5.0, F4 + 0.7)], tag='E_risky_cog')
plat(W - 4, W, F3 + LADDER, tag='E_safe'); plat(W - 9, W - 5, F3 + 2 * LADDER, tag='E_safe')
C4 = ground(176, COG_X - COG_R - 0.5, F4, tag='C4'); ground(COG_X + COG_R + 0.5, W - 10, F4, tag='E_safe')   # F4 = C4 (maze top)
sign(W - 11.5, F4, 'up-left', 'safe', size=2.4)   # T54: hop onto the bridge
plat(COG_X - 3.5, COG_X + 3.5, F4 + 3.6, tag='E_safe')   # T54: bridge over the cog (the E_safe ledge had no way back to C4)
sign(COG_X - 6.0, F3, 'up', 'risky'); sign(W - 6.0, F3, 'up', 'safe')
m.cp(182, F4)

# ══ S8 · GEYSER RIDGE ← (fork F): stones over a lava trough with lava geysers (risky) / high catwalk (safe) ══════
m.section = 'S8'
TR_X0, TR_X1 = 132.0, 172.0
TR_BOT, LAVA_TOP, STONE = F4 - 5.4, F4 - 2.0, F4 - 0.5            # trough base 39.6 · lava 43.0 · stone tops 44.5
wall(TR_X0, 176, TR_BOT - 1.0, TR_BOT)                             # trough floor (over F3: clearance 1.85+)
m.lava(TR_X0, TR_X1, TR_BOT, LAVA_TOP, tag='lava')
STONES = [169.5, 164.5, 159.5, 154.5, 149.5, 144.5, 139.5, 134.5]
for sx in STONES:
    if sx in (159.5, 139.5): m.spin(sx, STONE, side=2.4, dirn=1 if sx > 150 else -1, tag='F_risky')   # spinning obsidian stones
    else: ground(sx - 1.2, sx + 1.2, STONE, TR_BOT, tag='F_risky')
ground(172, 176, STONE, TR_BOT, tag='F_risky')                     # trough lip next to C4
for k, gx in enumerate((162.0, 147.0)):              # lava geysers erupt in the gaps on a 4-beat cycle
    B(GEYSER, gx - 1.0, gx + 1.0, LAVA_TOP, LAVA_TOP + 6.0, speed=4 * BL, distance=(k % 2) * 2 * BL, color='lava', tag='F_risky')
CW_Y = F4 + 4 * LADDER                                             # safe catwalk 56.0 (4 hops up from C4, over the crater wall)
ground(132, 176, CW_Y, tag='F_safe')
plat(177.5, 181.5, F4 + LADDER, tag='F_safe'); plat(172, 176, F4 + 2 * LADDER, tag='F_safe'); plat(177.5, 181.5, F4 + 3 * LADDER, tag='F_safe')
m.windmill(146.0, CW_Y + 3.4, 3.4, beats=8, arms=4, color='cog', tag='F_safe')
m.crusher(158.0, CW_Y, CW_Y + 7.0, w=2.4, beats=4, phase_beats=1, tag='F_safe')   # forge stamp on the catwalk
crate(165.0, CW_Y, tag='F_safe')
wall(134, 142, 63.0, 65.0)                                         # rock overhang over the catwalk
m.pendulum(138.0, 63.0, 6.2, beats=8, phase=0.25, color='iron', tag='F_safe')   # iron bar swinging over the catwalk
m.windmill(167.0, CW_Y + 3.4, 3.4, beats=8, arms=3, color='cog', tag='F_safe')
sign(174.5, STONE, 'left', 'risky'); sign(184.0, F4, 'up', 'safe'); sign(173.5, CW_Y, 'left')
# C5 · crater-rim plaza + FINISH at the oni mask
PLAZA_Y = F4 + 1.5
ground(CH_R, 132, PLAZA_Y, TR_BOT - 1.0, tag='C5')
FINX = 112.0
B(FIN, FINX - 0.25, FINX + 0.25, PLAZA_Y, PLAZA_Y + 4.4)
sign(128.0, PLAZA_Y, 'left')

# ── look ──
for (t_, x0, y0, x1, y1) in (("forge", -2, 36, 70, 70), ("cauldron", 66, 40, 102, 70), ("crater", 102, 44, 212, 70),
                             ("lavariver", -2, -3, 142, 36), ("gears", 142, -3, 212, 44)):
    m.zone(t_, x0, y0, x1, y1)
m.D('oni_mask', FINX, PLAZA_Y + 4.6, 1.0, 0.1); m.D('banner', 104, PLAZA_Y, .6, .2); m.D('banner', 130, PLAZA_Y, .6, .2)
m.D('anvil_oni', 20, SH_FLOOR, .7, .25); m.D('anvil_oni', 190, BASE, .7, .25); m.D('lantern', 30, CAT_Y, .4, .25)
m.D('lantern', 62, C1_Y, .4, .25); m.D('volcano', 84, 62, 1.2, .6)

LEVEL = m.level(startX=CX, startY=TRAP_Y + 0.8, startSpan=14.0, theme="oni", parSeconds=0)

# ── checker metadata (oni_forge_check.py) ──
m.start_probe = [(CX - 1.0, TRAP_Y, 1, 'late'), (CX, TRAP_Y, -1, 'full')]
m.forks = [
    ('A forge line', (CX - 7.0, 43.6 + WING_RISE * 2), (16.0, CAT_Y), ('A_safe',), ('A_risky',)),
    ('B lava river', (8.0, SH_FLOOR), (98.0, SH_FLOOR), ('B_safe',), ('B_risky',)),
    ('C maze F1→F2', (180.0, F1), (180.0, F2), ('C_safe',), ('C_risky',)),
    ('D maze F2→F3', (168.0, F2), (168.0, F3), ('D_safe',), ('D_risky',)),
    ('E maze F3→F4', (184.0, F3), (180.0, F4), ('E_safe',), ('E_risky',)),
    ('F geyser ridge', (180.0, F4), (124.0, PLAZA_Y), ('F_safe',), ('F_risky',)),
]
m.cpts = [('C1', 60, C1_Y + 1.5), ('C2', 24, CAT_Y + 1.5), ('C3', 84, SH_FLOOR + 1.5), ('C4', 182, F4 + 1.5), ('C5 FINISH', FINX, PLAZA_Y + 1.5)]
m.secl = [('S1', 'CAULDRON + GEAR CHUTE', 68, H - 1.0), ('S2', 'FORGE LINE ← CRUSHERS', 14, ROOF_Y + 6.5), ('S3', 'ANVIL SHAFT ↓', 0.5, 36.0),
          ('S4', 'LAVA RIVER · CHAINS / BRIDGES', 24, 31.0), ('S5', 'OBSIDIAN STONES', 100, 27.0), ('S6', 'GEAR MAZE · SPRING', 156, 18.6),
          ('S7', 'GEAR MAZE · CHIMNEY + COG', 163, 35.2), ('S8', 'GEYSER RIDGE ←', 136, H - 4.0)]
m.forkl = [('fork A', 50, 50.5), ('fork B', 30, 16.4), ('fork C', 194, 26.5), ('fork D', 150, 34.5), ('fork E', 196, 42.8), ('fork F', 160, 47.6)]
m.meta = dict(title="SAKURA DASH · map «Oni Forge Volcano» (concept 5)", leader_target=(60, 90),
              concept=os.path.expanduser('~/goober-diag/design/mapgen/5_oni_forge.png'),
              concept_caption="CONCEPT 5 (art, 3:1): the build keeps the zones — cauldron start top-centre, crusher line upper-left, lava river with chains bottom, gear maze right, geyser ridge top-right, finish at the oni mask",
              palette=dict(sky_top=(70, 34, 30), sky_bot=(40, 24, 28), ground=(62, 52, 58), wall=(80, 60, 60), plat=(150, 60, 40),
                           windmill=(205, 160, 60), pend=(120, 120, 130), rope=(170, 170, 180), crumble_dark=True),
              legend=[((255, 110, 30), 'lava = back to checkpoint'), ((232, 60, 60), 'anvil spring'), ((150, 90, 200), 'spin block'),
                      ((205, 160, 60), 'cog (gear)'), ((255, 150, 40), 'lava geyser (new)')],
              bot_ban=('B_risky_ropes', 'B_risky_zip', 'C_risky_spring', 'E_risky_cog'))

if __name__ == '__main__':
    m.save(OUT, startX=CX, startY=TRAP_Y + 0.8, startSpan=14.0, theme="oni", parSeconds=0)
    print("oni_forge.json", len(m.blocks), "blocks; box", W, "x", H, "u")
