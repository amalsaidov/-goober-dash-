# CONTENT-v2 · set «Ночь фонарей» · TRIAL A «Тропа тэнгу» (Tengu Trail) — hand-made from the approved scheme
# ~/goober-diag/design/trials/maps/overview_A_tengu.jpg (src/mapA.py: Start 520 → Pendulum 1150 (2 logs, pivots x0+360/+800)
# → Guardian «tengu» 1050 → Bridge 1150 (tiles over a pit, x0+130..x1-130) → Fireworks 1050 → Finish). Scheme px → world u:
# x × 0.034 (same as trials B/C/E). Floor top F = 10.
#
#  START (lantern + torii, CP1)  → 1 МАЯТНИК-БРЁВНА (2 logs swing low under a gantry: jump when the log is down)  → CP2
#  → 2 СПЯЩИЙ ТЭНГУ (the red tengu mask over the temple sleeps → warns → opens its eyes; whoever moves goes back to CP2)
#  → CP3  → 3 РУШАЩИЙСЯ МОСТ (11 tiles over a pit: a tile shakes 0.8 s under you, drops, comes back after 1.0 s)
#  → CP4  → 4 ФЕЙЕРВЕРК-ПЛОЩАДЬ (under a lantern string; a ring on the floor = a shell lands there, the blast throws you)
#  → ФИНИШ (torii). Race: first 16 of 32 across the line go through. Hits/falls only set you back (checkpoint).
#
# Run: python3 Docs/handmaps/cv2_trial_a.py  → Assets/Resources/Maps/trial_a.json
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Maps/trial_a.json')
GROUND, KILL, CRUMBLE, CP, FIN, PENDULUM, ONI, FIREWORKS = 0, 7, 13, 8, 9, 30, 34, 37
F = 10.0
blocks, decor, zones = [], [], []
def B(t, x0, x1, y0, y1, speed=2.0, distance=3.2, beat=""):
    blocks.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex="", beat=beat))
def ground(x0, x1, top=F): B(GROUND, x0, x1, 0, top)
def cp(x): B(CP, x - 0.2, x + 0.2, F, F + 5)
def D(p, x, y, s=1.0, d=0.35): decor.append(dict(piece=p, x=x, y=y, scale=s, depth=d))
px = lambda v: round(v * 0.034, 2)

# room starts (scheme px): Start 0, Pendulum 520, Guardian 1670, Bridge 2720, Fireworks 3870, Finish 4920 (fin +120), end 5420
R_P, R_G, R_B, R_F, R_E = px(520), px(1670), px(2720), px(3870), px(4920)
# ── START x -15..17.7: lantern + torii, 32 line up between them ────────────────────────────────────────────
B(GROUND, -16, -15, 0, F + 30)
ground(-15, px(2720 + 130))
# ── 1 МАЯТНИК-БРЁВНА: two logs (pivots x0+360 / x0+800), opposite phase, one shared gantry period ───────────
L = 8.8; PIV = F + 1.0 + (L - 0.4)                  # log centre 1 u above the floor at the bottom of the swing
for pxv, ph in ((px(520 + 360), 0.0), (px(520 + 800), 0.45)):
    B(PENDULUM, pxv - 1.3, pxv + 1.3, PIV - L, PIV, speed=2.2, distance=ph)
# ── 2 СПЯЩИЙ ТЭНГУ: watched floor from just past CP2 to the room end; mask over the temple ──────────────────
B(ONI, R_G + 1.2, R_B - 1.6, F, F + 6.0, beat="tengu")
# ── 3 РУШАЩИЙСЯ МОСТ: pit x0+130 .. x1-130, 11 tiles 2.5 u (gap 0.2) ───────────────────────────────────────
P0, P1 = px(2720 + 130), px(3870 - 130)
n = int((P1 - P0) // 2.73)
off = (P1 - P0 - (n * 2.73 - 0.23)) / 2
for i in range(n):
    x = P0 + off + i * 2.73
    B(CRUMBLE, x, x + 2.5, F - 0.55, F, beat="cr:0.8:1.0")
B(KILL, P0, P1, F - 9.0, F - 5.0)
# ── 4 ФЕЙЕРВЕРК-ПЛОЩАДЬ + ФИНИШ ─────────────────────────────────────────────────────────────────────────────
ground(P1, px(5420))
B(GROUND, px(5420), px(5420) + 1, 0, F + 30)
B(FIREWORKS, R_F + 0.6, R_E - 0.6, F, F + 8.5, speed=4)
B(FIN, px(4920 + 120), px(4920 + 120) + 0.5, F, F + 6)
for x in (px(440), R_G - 0.2, P0 - 1.6, P1 + 1.6): cp(x)

# ── look: lantern night — town start, shrine gantries, sakura temple under the tengu, festival square ──────
zones.append(dict(theme="town", x0=-17, y0=-5, x1=R_P, y1=45))
zones.append(dict(theme="shrine", x0=R_P, y0=-5, x1=R_G, y1=45))
zones.append(dict(theme="sakura", x0=R_G, y0=-5, x1=R_B, y1=45))
zones.append(dict(theme="shrine", x0=R_B, y0=-5, x1=R_F, y1=45))
zones.append(dict(theme="town", x0=R_F, y0=-5, x1=R_E, y1=45))
zones.append(dict(theme="sakura", x0=R_E, y0=-5, x1=px(5420) + 2, y1=45))
D('props_0', -10, F, .45, .25); D('trees_1', -3, F, .75, .35); D('buildings_4', px(440), F, .9, .2); D('props_1', 8, F, .45, .25)
D('trees_0', 37.5, F, .7, .35); D('trees_2', 52, F, .7, .3)
D('trees_4', 62, F, .75, .3); D('trees_3', 70, F, .7, .35); D('buildings_2', R_G + 1.2 + (R_B - 2.8 - R_G) * 0.66, F, 1.1, .15); D('trees_1', 88, F, .75, .35)
D('trees_0', 94, F, .7, .35); D('trees_2', 112, F, .7, .3); D('trees_4', 130, F, .75, .3)
D('trees_3', 139, F, .7, .35); D('props_0', 147, F, .4, .25); D('trees_1', 160, F, .75, .35)
D('buildings_4', px(5040) + 0.25, F, 1.0, .12); D('trees_0', 178, F, .7, .35)

L_ = dict(version=1, name="Tengu Trail", author="Built-in", startX=6.0, startY=F + 1.0, startSpan=18.0, theme="night",
          parSeconds=55, blocks=blocks, zones=zones, decor=decor)
json.dump(L_, open(OUT, 'w'))
print("trial_a.json", len(blocks), "blocks; world", -16, "..", px(5420) + 1, "tiles", n, "P0/P1", P0, P1, "fin", px(5040))
