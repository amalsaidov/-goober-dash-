# CONTENT-v2 · set «Ночь фонарей» · TRIAL C «Валун горы» (Boulder Mountain) — hand-made from the approved scheme
# ~/goober-diag/design/trials/maps/overview_C_boulder.jpg (src/mapC.py: Start → Gaps → Crates → Pendulum → Wings → Finish).
# Scheme px → world u: x × 0.034 (same seconds per room at run speed), heights by jump height. Floor top F = 10.
#
#  START (open field, no pens: the boulder is already rolling behind)  → 1 ЯМЫ (2 pits)  → 2 ЯЩИКИ (4 crates: jump or
#  dash through; the boulder smashes them)  → 3 МАЯТНИК-БРЁВНА (2 swinging logs, jump when the log is low)
#  → 4 КРЫЛЬЯ-ВОРОТА (take-off arch → fly over the water between 4 lantern pillars, the boulder falls in) → ВОРОТА (finish torii)
#
# Run: python3 Docs/handmaps/cv2_trial_c.py  → Assets/Resources/Maps/trial_c.json
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Maps/trial_c.json')
GROUND, KILL, CP, FIN, CRATE, PENDULUM, WINGGATE, WINGPILLAR = 0, 7, 8, 9, 29, 30, 31, 32
F = 10.0
blocks, decor, zones = [], [], []
def B(t, x0, x1, y0, y1, speed=2.0, distance=3.2):
    blocks.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex=""))
def ground(x0, x1, top=F): B(GROUND, x0, x1, 0, top)
def cp(x): B(CP, x - 0.2, x + 0.2, F, F + 5)
def pit_kill(x0, x1): B(KILL, x0, x1, -3, 1.5)
def D(p, x, y, s=1.0, d=0.35): decor.append(dict(piece=p, x=x, y=y, scale=s, depth=d))

# ── START x -9..36: open field, 32 line up on it; a tall rock behind the start ───────────────────────────
B(GROUND, -10, -9, 0, F + 30)
# ── 1 ЯМЫ x 36..73.4: two pits ─────────────────────────────────────────────────────────────────────────
ground(-9, 44.8)
pit_kill(44.8, 50.3)
ground(50.3, 58.1)
pit_kill(58.1, 63.2)
# ── 2 ЯЩИКИ x 73.4..107.4: four crates standing on the floor (floor split at each crate so the open floor stays one surface)
CW, CH = 1.4, 1.3
crates = [81.9, 91.1, 93.8, 101.3]
x = 63.2
for c in crates:
    ground(x, c - CW / 2)
    ground(c - CW / 2, c + CW / 2)                 # the floor under the crate
    B(CRATE, c - CW / 2, c + CW / 2, F, F + CH)
    x = c + CW / 2
# ── 3 МАЯТНИК-БРЁВНА x 107.4..146.5: two logs swinging just above the floor (period 4 beats, phases .2/.65) ──
ground(x, 153.7)                                  # one floor from the last crate to the take-off arch
L = 9.2; PIV = F + 1.0 + (L - 0.4)                # log centre 1 u above the floor at the bottom of the swing
for px, ph in ((119.6, 0.2), (134.6, 0.65)):
    B(PENDULUM, px - 1.3, px + 1.3, PIV - L, PIV, speed=2.4, distance=ph)
# ── 4 КРЫЛЬЯ-ВОРОТА x 146.5..204.3: take-off arch 152.3, water 153.7..195.2, landing arch 195.5 ─────────────
B(WINGGATE, 152.3, 195.5, F, F + 10.5)
GAP = 4.6
for px, gc in ((162.5, 5.0), (172.3, 7.4), (181.9, 4.1), (190.7, 6.5)):     # gap centre above the floor
    B(WINGPILLAR, px - 0.75, px + 0.75, F + gc - GAP / 2, F + gc + GAP / 2)
# ── ВОРОТА x 195.2..: landing → finish torii ───────────────────────────────────────────────────────────
ground(195.2, 237)
B(GROUND, 237, 238, 0, F + 30)
B(FIN, 208.15, 208.65, F, F + 6)
for x in (38, 75, 109, 148): cp(x)

# ── look: lantern night (night town backdrop), sakura + lanterns + torii ─────────────────────────────────
zones.append(dict(theme="town", x0=-12, y0=-5, x1=107.4, y1=45))
zones.append(dict(theme="sakura", x0=107.4, y0=-5, x1=240, y1=45))
D('props_0', -4, F, .45, .25); D('buildings_4', 20, F, .85, .2); D('trees_0', 28, F, .8, .35); D('props_1', 33, F, .45, .25)
D('trees_1', 54, F, .7, .35); D('props_0', 66, F, .45, .25); D('trees_2', 86, F, .75, .3); D('props_1', 97, F, .45, .25)
D('trees_4', 112, F, .7, .3); D('props_0', 127, F, .45, .25); D('trees_3', 142, F, .75, .35)
D('trees_0', 200, F, .75, .35); D('buildings_4', 208.4, F, 1.0, .12); D('props_1', 216, F, .45, .25); D('trees_1', 226, F, .8, .35)

L_ = dict(version=1, name="Boulder Mountain", author="Built-in", startX=32.0, startY=F + 1.0, startSpan=22.0, theme="night",
          parSeconds=45, blocks=blocks, zones=zones, decor=decor)
json.dump(L_, open(OUT, 'w'))
print("trial_c.json", len(blocks), "blocks; world", -10, "..", 238)
