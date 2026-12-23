# Match 2.0 M20 — SUPER ROUND "Кто первый наверх" («Сакура-шпиль», Sakura Spire). HAND-DESIGNED block layout
# (type, x0, x1, y0, y1 in world units). 4 → 1: a vertical race, the first one to touch the summit flag wins.
# Four tiers, each with ONE signature mechanic; both sides mirror where it matters so nobody gets a free lane:
#
#   y 49.3              [====== SUMMIT · flag ======]          T4 SUMMIT: zigzag steps, a vertical rail saw in each
#   y 47 / 45 / 43   [P3]crusher  [P2] (saw arm) [P2]  [P3]crusher   jump gap, a press slamming the last step
#   y 40.5  bay ░[============== tier 3 ================]|W|wind|
#   y 29..38  crumble zigzag (left)                      chimney (right)    T3: crumbling stones OR wall-jump chimney
#   y 26.7  [==== tier 2 L ====]  [E]  (D·saw)  [E]  [==== tier 2 R ====]
#   y 15..24              zigzag in the centre column: rail saws sweep the shared middle steps B and D   T2: SAW DANCE
#   y 13.5  |W|[============ tier 1 hall ===============]|W|
#   y 0..13  wind chimney | gate  pen [ DECK ] pen  gate | wind chimney          T1: twin-gate start, chimneys up
#
# Bot rules this layout follows (NavGraph): a surface with ANY solid within 1.24 u above it is dropped → walls start
# ≥1.5 u above the floor they stand over (walk-in gap), steps sit 2.2–2.3 u apart; chimney = two Wall blocks 3 u apart,
# exit over the lower one onto a surface that starts right at it; platforms are solid from below → every step up
# leaves sideways from under the next tier. Movers (rail saws, saw arm, presses) are timing hazards bots wait out.
# Run: python3 Docs/handmaps/m20_climb.py  → Assets/Resources/Levels/final_climb.json
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Levels/final_climb.json')
(GROUND, PLAT, MOVH, MOVV, BOUNCE, SPEED, WALL, KILL, CP, FIN, ROPE, SAW, WIND, CRUMBLE, COIN, ZIP, SHIELD, BOOST, FLOOD,
 GATE, BARRIER, SEESAW, WINDMILL, PUSHER, CRUSHER, SAWARM, SAWRAIL) = range(27)
B = []
def blk(t, x0, x1, y0, y1, speed=2.0, distance=3.2):
    B.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex=""))
def rock(x0, x1, y0, y1): blk(GROUND, x0, x1, y0, y1)
def plat(x0, x1, top): blk(PLAT, x0, x1, top - 0.42, top)
def crumble(x0, x1, top): blk(CRUMBLE, x0, x1, top - 0.5, top)
def coin(x, y): blk(COIN, x - 0.4, x + 0.4, y - 0.4, y + 0.4)
def cp(x, floor): blk(CP, x - 0.2, x + 0.2, floor, floor + 5)
def wind(x0, x1, y0, y1): blk(WIND, x0, x1, y0, y1, speed=13)
def saw_rail_h(x0, x1, y, period, phase): blk(SAWRAIL, x0, x1, y - 0.15, y + 0.15, speed=period, distance=phase)
def saw_rail_v(x, y0, y1, period, phase): blk(SAWRAIL, x - 0.15, x + 0.15, y0, y1, speed=period, distance=phase)
def crusher(x, floor, top, thick, period, phase): blk(CRUSHER, x - thick / 2, x + thick / 2, floor, top, speed=-period, distance=phase)
def saw_arm(x, y, r, omega, blades): B.append(dict(type=SAWARM, x=x, y=y, w=2 * r, h=1.0, speed=omega, distance=blades, colorHex=""))

W, TOP = 32.0, 62.0
T1, T2, T3, T4 = 13.5, 26.7, 40.5, 49.3

# frame: the tower's outer walls are wall-jumpable (humans can kick up the bays)
blk(WALL, -1, 0, -3, TOP); blk(WALL, W, W + 1, -3, TOP)

# ════ T1 START: twin gates face OUT, a wind chimney up each side (beat 1 of the round: who gets out first) ═══════════
rock(0, 12, -3, 0); rock(12, 20, -3, 1.5); rock(20, W, -3, 0)          # floor columns + raised spawn deck 12..20
blk(GATE, 7.5, 8.5, 0, 3.8); blk(GATE, 23.5, 24.5, 0, 3.8)              # the two gates (pens 8.5..12 / 20..23.5)
rock(7.4, 8.6, 3.8, T1 - 1); rock(23.4, 24.6, 3.8, T1 - 1)             # gatehouse pillars up to the hall floor
blk(WALL, 3, 4, 2.5, T1); blk(WALL, 28, 29, 2.5, T1)                    # chimney inner walls (walk in underneath)
wind(0, 3, 0.6, 11.5); wind(29, W, 0.6, 11.5)                           # updraft for the humans (bots kick up the walls)
for y in (4.5, 8.0): coin(1.5, y); coin(30.5, y)

# ════ T2 HALL (top 13.5) → SAW DANCE up the centre column to tier 2 ════════════════════════════════════════════════
rock(4, 28, T1 - 1, T1)
cp(6, T1); cp(26, T1)
for (l, r, top) in ((10.5, 12.5, 15.7), (10.5, 12.5, 20.1), (10.5, 12.5, 24.5)):
    plat(l, r, top); plat(W - r, W - l, top)                            # side steps, mirrored
plat(14, 18, 17.9); plat(14, 18, 22.3)                                  # shared middle steps B and D
saw_rail_v(13.25, 15.6, 24.6, 3.6, 0.0)                                 # saws ride up/down both 1.5-u jump gaps, half a cycle apart:
saw_rail_v(W - 13.25, 15.6, 24.6, 3.6, 1.8)                             # time every hop across the column
coin(16, 19.6); coin(16, 24.0)                                          # risky coins on the saw steps

# ════ T3 TIER 2 (top 26.7) → left: CRUMBLING zigzag · right: WALL-JUMP chimney with wind ══════════════════════════
rock(0, 10, T2 - 1, T2); rock(22, W, T2 - 1, T2)
cp(5, T2); cp(27, T2)
for k, top in enumerate((29.0, 31.3, 33.6, 35.9, 38.2)):               # crumble stones: 0.55 s after you land they go
    if k % 2 == 0: crumble(2.6, 4.8, top)
    else: crumble(0.2, 2.4, top)
blk(WALL, 28, 29, 28.2, T3)                                             # right chimney inner wall (3 u from the tower wall)
wind(29, W, 27.3, 38.5)
for y in (31, 35): coin(1.3, y + 1.2)
coin(30.5, 33)

# ════ T4 TIER 3 (top 40.5) → SUMMIT: zigzag with a vertical rail saw in each gap, a press on the last step ═════════
rock(5, 28, T3 - 1, T3)
cp(10, T3); cp(22, T3)
for (l, r, top) in ((5, 7.7, 42.7), (9.3, 11.5, 44.9), (6.5, 9.5, 47.1)):
    plat(l, r, top); plat(W - r, W - l, top)
saw_rail_v(8.5, 43.0, 46.0, 2.4, 0.0); saw_rail_v(W - 8.5, 43.0, 46.0, 2.4, 1.2)   # saws ride up/down the P1→P2 gaps
crusher(8.0, 47.1, 52.6, 2.4, 3.6, 1.8); crusher(W - 8.0, 47.1, 52.6, 2.4, 3.6, 0.0)   # presses on the last steps (off-beat)
saw_arm(16, 45.2, 2.3, 0.8, 2)                                          # turning saws under the summit (show-piece, out of the lane)
rock(12, 20, T4 - 1, T4)                                                # the summit
blk(FIN, 15.75, 16.25, T4, T4 + 6)
coin(16, T4 + 1.0)

decor = [dict(piece='buildings_4', x=16, y=1.5, scale=0.75, depth=0.2),                 # torii over the deck
         dict(piece='props_0', x=5.5, y=0, scale=0.4, depth=0.25), dict(piece='props_1', x=26.5, y=0, scale=0.4, depth=0.25),
         dict(piece='trees_4', x=16, y=T1, scale=0.7, depth=0.45),
         dict(piece='props_5', x=5, y=T2, scale=0.6, depth=0.3), dict(piece='props_5', x=27, y=T2, scale=0.6, depth=0.3),
         dict(piece='trees_0', x=16, y=T3, scale=0.65, depth=0.5),
         dict(piece='buildings_3', x=16, y=T4, scale=0.55, depth=0.55)]
zones = [dict(theme='shrine', x0=-2, y0=-4, x1=W + 2, y1=TOP)]
L = dict(version=1, name="Финал: Сакура-шпиль", author="Built-in", startX=16.0, startY=2.5, theme="dawn", parSeconds=38,
         blocks=B, zones=zones, decor=decor)
json.dump(L, open(sys.argv[1] if len(sys.argv) > 1 else OUT, 'w'), ensure_ascii=False, indent=1)
print(len(B), 'blocks')
