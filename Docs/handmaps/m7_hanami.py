# Match 2.0 M16 — ROUND-1 MAP "Hanami Festival" (hand-designed block layout, Kris 23.12): WIDE and roomy for 32,
# twin-gate start zone (approved style), lots of forks, 90–120 s. Everything below is placed by hand; the rock grid
# (0.5-u cells) is only the way the hand layout is written down and merged into rectangles (columns, never stacked).
#
#  START (twin gates) → S1 FESTIVAL STREET (3 stacked lanes: ROOFS fast+coins · STREET windmill+stompers · CELLAR safe)
#  → PLAZA (checkpoint, barrier boom over spikes, seesaw over a pit, stairs = fork)
#  → S2 SAKURA CANAL (3 height lanes over the water: HIGH lantern platforms + rope swings · MID broken bridge w/ windmill
#     · LOW stepping stones) → S3 PAGODA (fast: wall-jump chimney → roof run with floor pistons → stair-roofs
#     down or zipline · safe: door → cellar corridor with 3 stompers → stairs out) → S4 FINALE (seesaw bridge x3 or rope
#     swings over it, barrier fling, floor pistons, stairs up to the finish terrace with the torii).
#
#  y
#  28            ┌──roof (pistons)──┐╲stair-roofs / zipline
#  16 ═lanterns══╗         ═plats═  │  pagoda          │  ╲                             ┌finish terrace F
#  15.5 roofs░░░░║ PLAZA  ═mid═ ═mid═║|chim|  door→cellar │   ╲  windmill  seesaw×3  pistons┘
#  10 street  ↑  ╚stairs  .stones.  ║|ney |▄▄stompers▄▄stairs  ═════════════════════════════
#   3 cellar   ...                  water
# Run: python3 Docs/handmaps/m7_hanami.py   → Assets/Resources/Maps/hanami.json
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Maps/hanami.json')
src = open(os.path.join(HERE, 'startzone.py')).read()
ns = {'__file__': os.path.join(HERE, 'startzone.py')}; exec(src[:src.index('MAPS = {')], ns)           # reuse blk() + twin_zone() from the start-zone template
blk, twin_zone = ns['blk'], ns['twin_zone']

(GROUND, PLAT, MOVH, MOVV, BOUNCE, SPEED, WALL, KILL, CP, FIN, ROPE, SAW, WIND, CRUMBLE, COIN, ZIP, SHIELD, BOOST, FLOOD,
 GATE, BARRIER, SEESAW, WINDMILL, PUSHER, CRUSHER, SAWARM, SAWRAIL) = range(27)
F = 10.0
W, H, R = 426, 46, 2                     # world width/height (u), grid cells per unit
rock = [[False] * (H * R) for _ in range(W * R)]
def c(v): return int(round(v * R))
def fill(x0, x1, y0, y1, v=True):
    for x in range(c(x0), c(x1)):
        for y in range(c(y0), c(y1)): rock[x][y] = v
def carve(x0, x1, y0, y1): fill(x0, x1, y0, y1, False)

ex = []
def B(t, x0, x1, y0, y1, speed=2.0, distance=3.2): ex.append(blk(t, x0, x1, y0, y1, speed=speed, distance=distance))
def coin(x, y): B(COIN, x - 0.4, x + 0.4, y - 0.4, y + 0.4)
def spikes(x0, x1, y): B(KILL, x0 + 0.1, x1 - 0.1, y, y + 0.6)
def plat(x0, x1, top): B(PLAT, x0, x1, top - 0.42, top)
def speed(x0, x1, top): B(SPEED, x0, x1, top, top + 0.22)
def cp(x, floor): B(CP, x - 0.2, x + 0.2, floor, floor + 5)
def rope(x, anchor, length): B(ROPE, x - 0.15, x + 0.15, anchor - length, anchor)
def crumble(x0, x1, top): B(CRUMBLE, x0, x1, top - 0.5, top)
def stomper(x, floor, ceil, period, phase): B(PUSHER, x - 0.6, x + 0.6, floor + 0.3, ceil, speed=-period, distance=phase)
def floor_piston(x, floor, top, period, phase): B(PUSHER, x - 0.6, x + 0.6, floor, top, speed=period, distance=phase)
def windmill(x, y, r, omega, arms): ex.append(dict(type=WINDMILL, x=x, y=y, w=2 * r, h=0.45, speed=omega, distance=arms, colorHex=""))
# M15c deadly movers (all on the 100-BPM beat: 1 beat = 0.6 s, periods/phases are beat multiples)
def crusher(x, floor, top, thick, period, phase): B(CRUSHER, x - thick / 2, x + thick / 2, floor, top, speed=-period, distance=phase)   # slams DOWN
def saw_arm(x, y, r, omega, blades): ex.append(dict(type=SAWARM, x=x, y=y, w=2 * r, h=1.0, speed=omega, distance=blades, colorHex=""))
def saw_rail_v(x, y0, y1, period, phase): B(SAWRAIL, x - 0.15, x + 0.15, y0, y1, speed=period, distance=phase)
def saw_rail_h(x0, x1, y, period, phase): B(SAWRAIL, x0, x1, y - 0.15, y + 0.15, speed=period, distance=phase)
# U70 beat objects: blink plank (solid on alternating bars, group 0/1), step plank (one tile per beat over `tiles`)
BLINK, STEPPLAT = 27, 28
def blink(x0, x1, top, group): B(BLINK, x0, x1, top - 0.42, top, speed=1, distance=group)
def step_plat(x0, x1, top, tiles): B(STEPPLAT, x0, x1, top - 0.42, top, speed=tiles, distance=1.0)
def beat(pattern): ex[-1]['beat'] = pattern            # U68/U70 beat field on the block just placed
zones = []
def zone(theme, x0, x1, y0, y1): zones.append(dict(theme=theme, x0=x0, y0=y0, x1=x1, y1=y1))
decor = []
def D(p, x, y, s=1.0, d=0.35): decor.append(dict(piece=p, x=x, y=y, scale=s, depth=d))

# ════ S1 FESTIVAL STREET x 0..98 — three stacked lanes ═════════════════════════════════════════════════════════
fill(0, 98, 0, F)
carve(4, 90, 3, 8)                      # CELLAR lane: floor 3, ceiling 8 (5 u: jumps never bonk)
carve(4, 8, 8, F)                       # the hole into the cellar (4 u: hop it to stay on the street)
fill(8, 10, F, 12)                      # the step: double-jump from here onto the roofs
fill(11.5, 88, 14.5, 15.5)              # ROOFS lane (top 15.5); the street runs under it (4.5 u)
# roofs: three holes (fall = back to the street), spike strips, a speed strip, coins on the risky line
for a, b in ((28, 31), (50, 53.5), (70, 73)): carve(a, b, 14.5, 15.5)
spikes(38, 40, 15.5); spikes(60, 62, 15.5); spikes(80, 81.5, 15.5)
speed(16, 21, 15.5)
for x in (24, 29.5, 34, 39, 45, 51.7, 57, 61, 66, 71.5, 76, 81): coin(x, 17.4 if x in (29.5, 51.7, 71.5) else 16.9)
# street: lantern stalls to hop, spike strips, a WINDMILL in the alley, a hole down into the cellar, two STOMPERS
fill(18, 19.5, F, 11.5); spikes(24, 26, F)
windmill(36, 12.25, 2.0, -1.6, 2)
carve(44, 47, 8, F)                     # hole → cellar
stomper(58, F, 14.5, 2.2, 2.2); stomper(63.5, F, 14.5, 2.2, 1.6)
crusher(67.6, F, 14.5, 1.6, 2.4, 0.0)        # M15c: stone press in the alley — caught = back to the checkpoint
spikes(76, 78, F); fill(82, 83.5, F, 11.5)
# cellar: safe and slow — little bumps, a couple of coins
fill(20, 21, 3, 4); fill(34, 35, 3, 4); fill(60, 61, 3, 4); coin(27, 4.6); coin(52, 4.6); coin(70, 4.6)
# all three lanes meet: the street slab ends at 90, the cellar climbs out on 4 steps, the roofs drop at 88
carve(90, 98, 3, F)
for k, x in enumerate((90, 92, 94, 96)): fill(x, x + 2, 3, 4.5 + 1.5 * k)
B(SHIELD, 13, 14, 10.6, 11.6)
zone("cellar", 0, 98, -5, 8.5); zone("town", -75, 128, -5, 46)

# ════ PLAZA x 98..128 — checkpoint, barrier boom, seesaw, the stairs that fork the canal ═════════════════════════
fill(98, 128, 0, F)
cp(100, F)
B(BARRIER, 105, 110, F, F + 0.4, speed=1.0, distance=2.6)          # flings riders right over the spikes
spikes(111, 114.5, F)
carve(118, 124, 8, F); spikes(118, 124, 8)                           # seesaw pit
B(SEESAW, 118.2, 123.8, F + 1.05, F + 1.4)
fill(124, 126, F, 12); fill(126, 128, F, 14)                        # stairs: from the top jump UP (lanterns) or drop (bridge)
coin(112.7, 13.6); B(BOOST, 101.5, 102.5, 10.6, 11.6)

# ════ S2 SAKURA CANAL x 128..211 — HIGH / MID / LOW lanes over the water ═════════════════════════════════════════
fill(128, 211, 0, 2.5)                                               # canal bed
stones = [129 + 5.5 * i for i in range(14)]                         # LOW: stepping stones (top 4), 2.5-u water gaps
for i, x in enumerate(stones):
    fill(x, x + 3, 0, 4)
    spikes(x + 3, (stones[i + 1] if i + 1 < len(stones) else 205), 2.5)
spikes(128, 129, 2.5)
for x in (142, 164.5, 186.5): coin(x, 5.6)
saw_rail_h(174.5, 183.5, 5.3, 3.6, 0.0)       # M15c: a saw riding a rail over three stepping stones
beat('step6')                                   # U70c: it steps 1.5 u on every beat (6 stops) instead of gliding
# MID: broken stone bridge (floating 1-u slabs, top 10), 3-u gaps (fall = the stones below), a windmill
mids = [(130, 136), (139, 146), (149, 156), (159, 166)]
for a, b in mids: fill(a, b, 9, F)
fill(169, 177.5, 9, F)
fill(180.7, 192, 9, F); windmill(186.2, 12.45, 2.2, 1.8, 2)        # windmill turning over the bridge
fill(195, 205, 9, F)
cp(152.5, F)
# HIGH: lantern platforms (top 16) — fastest, coins; the middle stretch is a rope swing (humans), bots drop to the bridge
highs = [130, 136.5, 143, 149.5, 165, 171.5, 178, 184.5, 191, 197.5]
BLINKS = {178: 0, 184.5: 1, 191: 0}             # U70a: three blink planks on alternating bars — hop on the beat
for x in highs:
    if x in BLINKS: blink(x, x + 3, 16, BLINKS[x])
    else: plat(x, x + 3, 16)
step_plat(153, 156, 16, 8)                      # U70b: a step plank crossing the rope gap, one tile per beat (153 → 161 → back)
for x in (157, 162): rope(x, 24.5, 6)
saw_rail_v(169.75, 14.2, 20.2, 2.4, 0.6)      # M15c: a saw rising/falling through the lantern gap 168..171.5
for x in (134.7, 141.2, 147.7, 159.5, 169.2, 175.7, 182.2, 188.7, 195.2, 201.7): coin(x, 17.8)
# low lane climbs out past the end of the bridge (steps start at 205, the bridge ends at 205)
for k, x in enumerate((205, 206.5, 208, 209.5)): fill(x, x + 1.5, 0, 5.5 + 1.5 * k)
zone("sakura", 128, 211, -5, 46)

# ════ S3 PAGODA x 211..286 — chimney + roof (fast) or the stomper cellar (safe) ═════════════════════════════════
fill(211, 228, 0, F)
cp(214, F); B(SHIELD, 217, 218, 10.6, 11.6)
fill(228, 262, 0, 28)                                                # the pagoda block, roof 28
# fast: WALL-JUMP CHIMNEY on the left face (far wall above the door, near wall floats 2.1 u over the bank)
B(WALL, 227.45, 228.0, 14.5, 28)
B(WALL, 224.45, 225.0, 12.1, 29.6)
for y in (14, 18, 22, 26): coin(226.2, y)
# roof run: spikes and two floor pistons (launch you), coins
spikes(234, 236, 28)
saw_arm(239.8, 31.4, 2.3, 0.9, 2)              # M15c: two saws on a turning arm skim the roof
floor_piston(243, 28, 31.6, 2.4, 0.0); spikes(248, 250, 28); floor_piston(254, 28, 31.6, 2.4, 1.2)
for x in (232, 238, 246, 251): coin(x, 29.8)
# safe: door in the face → drop into the cellar corridor (floor 4, ceiling 9) → 3 stompers on a beat → stairs out at 262
carve(228, 232, F, 14)
carve(232, 256, 4, 9)
for i, u in enumerate((239, 245, 251)): stomper(u, 4, 9, 2.2, round(2.2 - 0.6 * i, 2))
carve(256, 262, 4, 14)
for k, x in enumerate((256, 258, 260)): fill(x, x + 2, 4, 6 + 2 * k)
coin(236, 5.6); coin(248, 5.6)
# down from the roof: stair-roofs (bots + safe humans) or the zipline (humans, fast)
for x0, top in ((263, 25), (268, 22), (273, 19), (278, 16), (283, 13.2)): plat(x0, x0 + 3, top)
B(ZIP, 261.5, 292, 12.2, 30.5, speed=2.0)
zone("cellar", 228, 262, -5, 14.5); zone("shrine", 211, 290, -5, 46)

# ════ S4 FINALE x 262..426 — windmill, seesaw bridge (or ropes), barrier fling, floor pistons, finish terrace ══════
fill(262, 426, 0, F)
cp(291, F)
windmill(298, 12.7, 2.4, 1.4, 3)
# seesaw bridge: three seesaws over spiked pits between stone piers; ropes overhead for humans
for a in (306, 315, 324):
    carve(a, a + 6, 4, F); spikes(a, a + 6, 4)
    B(SEESAW, a + 0.2, a + 5.8, F + 1.05, F + 1.4)
for x in (309, 318, 327): rope(x, 23, 6)
for x in (313.5, 322.5): coin(x, 18.5)
cp(338, F)
B(BARRIER, 341, 346, F, F + 0.4, speed=1.0, distance=2.4)
spikes(347, 351, F)
for i, u in enumerate((358, 362.5, 367)): floor_piston(u, F, F + 3.4, 2.4, round(2.4 - 0.65 * i, 2))   # a wave: run right behind it
spikes(372, 374, F)
crusher(377.6, F, 17.0, 1.8, 2.4, 0.0); beat('...x')   # M15c gantry press; U70d: it slams on beat 4 of every bar
for k, x in enumerate((382, 385, 388)): fill(x, x + 3, F, 12 + 2 * k)
fill(391, 426, F, 16)                                                # finish terrace (top 16)
B(FIN, 414.75, 415.25, 16, 22)
for x in (352, 360.2, 364.7, 377): coin(x, 12.6)
B(BOOST, 293, 294, 10.6, 11.6)
zone("town", 290, 426, -5, 46)

# frame
B(WALL, W, W + 0.55, 0, 46)
B(KILL, -80, W + 10, -5, -1)

# rock grid → rectangles (top row first, runs extended downward: steps become side-by-side columns)
used = [[False] * (H * R) for _ in range(W * R)]
blocks = []
for y in range(H * R - 1, -1, -1):
    x = 0
    while x < W * R:
        if not rock[x][y] or used[x][y]: x += 1; continue
        e = x
        while e + 1 < W * R and rock[e + 1][y] and not used[e + 1][y]: e += 1
        y0 = y
        while y0 - 1 >= 0 and all(rock[i][y0 - 1] and not used[i][y0 - 1] for i in range(x, e + 1)): y0 -= 1
        for i in range(x, e + 1):
            for j in range(y0, y + 1): used[i][j] = True
        blocks.append(blk(GROUND, x / R, (e + 1) / R, y0 / R, (y + 1) / R))
        x = e + 1

blocks, (sx, sy), left, bot, C = twin_zone(blocks, 0.0, F, 0.5)
# decor (bottom-centre on the floor behind the track)
D('buildings_4', -49.0, 10, .8, .2); D('buildings_4', -20.4, 10, .8, .2)          # torii over both pens
D('props_0', -42, 13, .45, .25); D('trees_0', -34.7, 13, .8, .35); D('props_1', -27, 13, .45, .25)
for x, p, s, d in ((14, 'buildings_2', .9, .3), (26, 'buildings_1', .9, .3), (42, 'buildings_0', .9, .5), (55, 'buildings_2', .9, .3),
                   (68, 'buildings_1', .85, .3), (80, 'buildings_3', .8, .45)):
    D(p, x, 15.5, s, d)
D('props_6', 30, 3, .5, .25); D('props_7', 64, 3, .55, .25)
D('props_0', 102, 10, .45, .25); D('trees_1', 108, 10, .8, .35); D('buildings_4', 116, 10, .9, .25); D('props_1', 127, 14, .45, .25)
for x, p in ((134, 'trees_0'), (147, 'props_3'), (160, 'trees_2'), (174, 'trees_1'), (189, 'props_3'), (201, 'trees_0')):
    D(p, x, 2.5, .9 if p != 'props_3' else 1.0, .3)
D('props_0', 213, 10, .45, .25); D('trees_2', 220, 10, .75, .3); D('buildings_0', 245, 28, 1.1, .55)
D('trees_4', 250, 28, .7, .3); D('props_1', 258, 28, .45, .25)
for x, p, s in ((270, 'trees_4', .9), (282, 'buildings_1', .9), (294, 'props_0', .45), (312, 'trees_3', .9), (321, 'trees_5', .9),
                (333, 'props_1', .45), (344, 'buildings_2', .9), (356, 'trees_1', .8), (370, 'buildings_1', .85), (380, 'props_0', .45)):
    D(p, x, 10, s, .3)
D('props_1', 394, 16, .45, .25); D('buildings_3', 402, 16, .9, .45); D('buildings_4', 415, 16, .95, .25); D('trees_0', 421, 16, .75, .35)
zones[1]['x0'] = left - 2; zones[1]['y0'] = min(zones[1]['y0'], bot)  # the start zone sits in the town zone

L = dict(version=1, name="Hanami Festival", author="Built-in", startX=sx, startY=sy, theme="sunset", parSeconds=100,
         blocks=blocks + ex, zones=zones, decor=decor)
json.dump(L, open(OUT, 'w'))
print('hanami:', len(blocks), 'blocks (rock+start) +', len(ex), 'extras, start', (sx, sy), 'span', left, '..', W)
