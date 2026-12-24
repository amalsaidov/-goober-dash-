# CONTENT-v2 · set «Ночь фонарей» · TRIAL B «Кузница они» (Oni Forge) — hand-made from the approved scheme
# ~/goober-diag/design/trials/maps/overview_B_oni.jpg (src/mapB.py: Start 520 → Crushers 1250 → Rafts 1150 (lava, 4)
# → Guardian «oni» 1050 → Finish). Scheme px → world u: x × 0.034 (same as trial C). Floor top F = 10.
#
#  START (lantern + torii, CP1 at the torii)  → 1 МОЛОТЫ НА БИТЕ (3 stone presses slam on the beat, 2 lava gaps right
#  behind presses 1 and 2)  → CP2  → 2 ЛАВОВЫЕ ПЛОТЫ (4 bobbing rafts over a lava river)  → CP3  → 3 СПЯЩИЙ ОНИ (the mask
#  over the forge sleeps → warns → opens its eyes: whoever moves is sent back to CP3)  → ВЫХОД (finish torii)
# Lava / press = back to the last checkpoint (CV2 rule: no deaths-outs inside a trial; the cut comes at the trial end).
#
# Run: python3 Docs/handmaps/cv2_trial_b.py  → Assets/Resources/Maps/trial_b.json
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Maps/trial_b.json')
GROUND, MOVV, CP, FIN, CRUSHER, LAVA, ONI = 0, 3, 8, 9, 24, 33, 34
F = 10.0
LAVA_TOP = F - 1.1
blocks, decor, zones = [], [], []
def B(t, x0, x1, y0, y1, speed=2.0, distance=3.2, beat=""):
    blocks.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex="", beat=beat))
def ground(x0, x1, top=F): B(GROUND, x0, x1, 0, top)
def cp(x): B(CP, x - 0.2, x + 0.2, F, F + 5)
def lava(x0, x1): B(LAVA, x0, x1, -3, LAVA_TOP)
def press(x, period, phase): B(CRUSHER, x - 0.9, x + 0.9, F, F + 12.5, speed=-period, distance=phase)   # slams DOWN
def D(p, x, y, s=1.0, d=0.35): decor.append(dict(piece=p, x=x, y=y, scale=s, depth=d))

# ── START x -14..17.7: lantern + torii, 32 line up between them; stone wall behind ─────────────────────────
B(GROUND, -15, -14, 0, F + 30)
ground(-14, 28.9)
# ── 1 МОЛОТЫ НА БИТЕ x 17.7..60.2: presses 24.5 / 39.8 / 55.4 (one bar each, alternating), lava gaps behind 1 and 2 ──
lava(28.9, 32.0)
ground(32.0, 45.6)
lava(45.6, 48.6)
ground(48.6, 63.9)
for x, ph in ((24.5, 0.0), (39.8, 1.2), (55.4, 0.0)): press(x, 2.4, ph)
# ── 2 ЛАВОВЫЕ ПЛОТЫ x 60.2..99.3: lava river 63.9..95.5, 4 rafts (5.1 u) bobbing on it ──────────────────────
lava(63.9, 95.5)
for i, cx in enumerate((67.9, 75.8, 83.7, 91.6)):
    B(MOVV, cx - 2.55, cx + 2.55, F - 0.75, F - 0.25, speed=2.3 + 0.25 * i, distance=0.28)
# ── 3 СПЯЩИЙ ОНИ x 99.3..135: open floor, the mask hangs over the forge at 122 ─────────────────────────────
ground(95.5, 151)
B(GROUND, 151, 152, 0, F + 30)
B(ONI, 100.6, 133.0, F, F + 5.6)
# ── ВЫХОД x 135..: finish torii ───────────────────────────────────────────────────────────────────────────
B(FIN, 139.0, 139.5, F, F + 6)
for x in (17.6, 58.6, 99.6): cp(x)

# ── look: lantern night; forge stone in the hammer room, sakura + shrine under the oni ─────────────────────
zones.append(dict(theme="town", x0=-16, y0=-5, x1=17.7, y1=45))
zones.append(dict(theme="shrine", x0=17.7, y0=-5, x1=99.3, y1=45))
zones.append(dict(theme="sakura", x0=99.3, y0=-5, x1=155, y1=45))
D('props_0', -10, F, .45, .25); D('trees_1', -2, F, .75, .35); D('buildings_4', 16.5, F, .9, .2); D('props_1', 9, F, .45, .25)
D('trees_0', 36, F, .7, .35); D('props_0', 43, F, .4, .25); D('trees_2', 52, F, .7, .3)
D('trees_4', 104, F, .75, .3); D('trees_3', 113, F, .7, .35); D('buildings_2', 122, F, 1.1, .15); D('trees_1', 130, F, .75, .35)
D('buildings_4', 139.25, F, 1.0, .12); D('trees_0', 145, F, .7, .35)

L_ = dict(version=1, name="Oni Forge", author="Built-in", startX=7.0, startY=F + 1.0, startSpan=18.0, theme="night",
          parSeconds=50, blocks=blocks, zones=zones, decor=decor)
json.dump(L_, open(OUT, 'w'))
print("trial_b.json", len(blocks), "blocks; world", -15, "..", 152)
