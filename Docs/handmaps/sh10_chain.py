# TASKS40 #8 «Цепь на двоих» — map «Башня цепи» (Chain Tower), single-jump version of the SH10 plan
# (~/goober-diag/maps/chain/chain_tower.png: start islands → pit → bell → chimney → crumble stairs → torii gate).
# Duos are chained (ChainDuo.cs, 4.5 u), the tide rises on the beat from y 0; one partner in the water = the duo is out.
# First duo through the torii (finish flag) wins. Hand-made block layout (type, x0, x1, y0, y1), single jump only:
# steps rise 2.2 u, every step up leaves sideways from under the next one, surfaces keep >= 1.7 u clear above them
# (NavGraph drops a surface with a solid within 1.24 u above it).
#
#   y 61.5            [===== T5 GATE · torii · finish =====]
#   y 49.5  stairs ◄── T4 hall (crumbling floor in the middle) ◄──┐
#   y 37.5            T3 hall (mochi mallet) ──► stairs ──────────┘
#   y 25.5  stairs ◄── ledge  PIT + giant bell  bridge ◄──┐
#   y 13.5            T1 hall (crumbling floor) ──► stairs┘
#   y  1.5  4 islands over the water, centre stairs ▲
# Every stair = ZIG5 of bamboo one-way planks (jump up through them — friendly for a chained pair): 4 steps of 2.4 u that zig-zag in a 7.5-u column; the upper step on each side is 0.5 u narrower on the
# inner edge so the head (racer 1.38 u tall, jump apex 3.19 u) never hits the step two above at take-off.
# Run: python3 Docs/handmaps/sh10_chain.py → Assets/Resources/Levels/final_chain.json
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Levels/final_chain.json')
GROUND, PLAT, WALL, FIN, CRUMBLE, COIN, SIGN, BELL, MALLET, ONEWAY = 0, 1, 6, 9, 13, 14, 43, 51, 52, 50
B = []
def blk(t, x0, x1, y0, y1, speed=2.0, distance=3.2, color=""):
    B.append(dict(type=t, x=round((x0 + x1) / 2, 3), y=round((y0 + y1) / 2, 3), w=round(x1 - x0, 3), h=round(y1 - y0, 3),
                  speed=speed, distance=distance, colorHex=color))
def rock(x0, x1, y0, y1): blk(GROUND, x0, x1, y0, y1)
def plat(x0, x1, top): blk(PLAT, x0, x1, top - 0.42, top)
def oneway(x0, x1, top): blk(ONEWAY, x0, x1, top - 0.35, top)       # bamboo plank: jump up through it from below
def crumble(x0, x1, top): blk(CRUMBLE, x0, x1, top - 0.5, top)
def coin(x, y): blk(COIN, x - 0.4, x + 0.4, y - 0.4, y + 0.4)
def sign(x, y, ang, post=1.2): B.append(dict(type=SIGN, x=x, y=y, w=1.6, h=1.0, speed=ang, distance=post, colorHex=""))

W, TOP = 30.0, 72.0
T0, T1, T2, T3, T4, T5 = 1.5, 13.5, 25.5, 37.5, 49.5, 61.5

def zig5(a, F, mirror=False):
    """4 steps from floor F (arrival from the column's open side), exit floor at F+12 starts 4.5 u in."""
    steps = [(a + 3.0, a + 7.0, F + 2.4), (a + 0.0, a + 2.5, F + 4.8), (a + 3.5, a + 7.0, F + 7.2), (a + 0.0, a + 2.0, F + 9.6)]
    for x0, x1, top in steps:
        if mirror: x0, x1 = 2 * MX - x1, 2 * MX - x0
        oneway(x0, x1, top)
MX = W / 2

# shell: tower walls (wall-jumpable faces for humans) + roof + sea bed
blk(WALL, -1.0, 0.0, -0.5, TOP); blk(WALL, W, W + 1.0, -0.5, TOP)
rock(-1.0, W + 1.0, TOP, TOP + 1.0)
rock(-1.0, W + 1.0, -5.0, -0.5)                                  # shallow sea bed: a fall between the islands is safe until the tide comes (top -0.5, climb back = 2 u)

# ── T0 START: 4 islands (duo k on island k), stairs out of the middle ─────────────────────────────────────────────
for x0, x1 in ((1.0, 5.0), (8.0, 12.0), (18.0, 22.0), (25.0, 29.0)): rock(x0, x1, -0.5, T0)
zig5(8.5, T0)                                                    # exit = T1 floor from x 13
coin(9.2, 12.3)

# ── T1 HALL → right: a cracked stone over the drop back to the water ──────────────────────────────────────────────
rock(13.0, 18.0, T1 - 1.0, T1); crumble(18.0, 20.0, T1); rock(20.0, W, T1 - 1.0, T1)   # one cracked stone: run over it or hop it
sign(16.0, T1 + 2.2, 0)
zig5(0.5, T1, mirror=True)                                       # right wall stairs, exit = T2 floor up to x 25

# ── T2 BRIDGE → left: 4-u pit under a giant swinging bell ─────────────────────────────────────────────────────────
rock(0.0, 14.0, T2 - 1.0, T2); rock(18.0, 25.0, T2 - 1.0, T2)
PIV_X, PIV_Y, REACH = 16.0, T2 + 0.9 + 8.0, 8.0                  # bell bottom 0.9 u over the floor, hangs from the T3 slab
B.append(dict(type=BELL, x=PIV_X, y=round(PIV_Y - REACH / 2, 3), w=3.4, h=REACH, speed=4.8, distance=0.0, colorHex=""))
sign(21.5, T2 + 2.2, 180)
coin(16.0, T2 + 1.0)
zig5(0.5, T2)                                                    # left wall stairs, exit = T3 floor from x 5

# ── T3 HALL → right: mochi mallet slams the walk ──────────────────────────────────────────────────────────────────
rock(5.0, W, T3 - 1.0, T3)
B.append(dict(type=MALLET, x=15.0, y=round((T3 + T4 - 1.0) / 2, 3), w=3.0, h=round(T4 - 1.0 - T3, 3), speed=4.0, distance=0.0, colorHex=""))
sign(9.0, T3 + 2.2, 0)
zig5(0.5, T3, mirror=True)

# ── T4 HALL → left: a cracked stone in the middle ─────────────────────────────────────────────────────────────────
rock(0.0, 11.0, T4 - 1.0, T4); crumble(11.0, 13.0, T4); rock(13.0, 25.0, T4 - 1.0, T4)
sign(21.0, T4 + 2.2, 180)
coin(12.0, T4 + 1.0)
zig5(0.5, T4)

# ── T5 GATE: torii + finish ───────────────────────────────────────────────────────────────────────────────────────
rock(5.0, W, T5 - 1.0, T5)
rock(21.5, 29.5, T5 + 5.0, T5 + 5.7)                             # torii beam (decor; posts would block the run)
blk(FIN, 25.25, 25.75, T5, T5 + 5.0)
sign(10.0, T5 + 2.2, 0)

lvl = dict(version=1, name="Финал: Башня цепи", author="Built-in", startX=10.0, startY=2.5, theme="dawn", parSeconds=45,
           zones=[dict(theme="shrine", x0=-2, y0=-6, x1=W + 2, y1=TOP + 2)],
           decor=[dict(piece="buildings_4", x=25.5, y=T5, scale=0.55, depth=0.5), dict(piece="trees_4", x=7, y=T2, scale=0.6, depth=0.45),
                  dict(piece="props_5", x=26, y=T3, scale=0.5, depth=0.3), dict(piece="trees_0", x=5, y=T4, scale=0.55, depth=0.5)],
           blocks=B)
json.dump(lvl, open(OUT, 'w'), ensure_ascii=False, indent=1)
print('blocks', len(B), '->', os.path.normpath(OUT))
