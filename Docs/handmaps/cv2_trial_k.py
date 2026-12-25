# Task 52 · «Двор механизмов» (Mechanism Yard) — preview test course for the new map-kit pieces (MAP_LANGUAGE N4–N7):
#   1 СКВОЗНЫЕ ДОСКИ (N7 OneWay 50): jump up through 4 bamboo planks to the top of the rock
#   2 КАРУСЕЛЬ-РЫВОК (N4 SnapMill 47) over the koi water: hop on a tray, ride the +90° snaps or double-jump tray → tray
#   3 КАЧАЛКИ (N6 TiltBlock 49) x3 over spikes, rocking against each other
#   4 БАЛКА-ВЕРТУШКА (N5 RotorBar 48): ride the turning beam across (shortcut) OR the safe low stepping stones;
#      a spiked beam turns over the last floor (don't jump into it)
# Run: python3 Docs/handmaps/cv2_trial_k.py → Assets/Resources/Maps/trial_k.json   (preview: ?trial=K)
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Maps/trial_k.json')
GROUND, PLAT, KILL, CP, FIN, LAVA, SIGN, MILL, ROTOR, TILT, ONEWAY = 0, 1, 7, 8, 9, 33, 43, 47, 48, 49, 50
F = 10.0
blocks, decor, zones = [], [], []
def B(t, x0, x1, y0, y1, speed=2.0, distance=3.2, color="", beat=""):
    blocks.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex=color, beat=beat))
def C(t, cx, cy, w, h, speed=2.0, distance=0.0):
    blocks.append(dict(type=t, x=cx, y=cy, w=w, h=h, speed=speed, distance=distance, colorHex="", beat=""))
def cp(x, top): B(CP, x - 0.2, x + 0.2, top, top + 5)
def D(p, x, y, s=1.0, d=0.35): decor.append(dict(piece=p, x=x, y=y, scale=s, depth=d))

# start yard
B(GROUND, -17, -16, 0, F + 30)
B(GROUND, -16, 19, 0, F)
# 1 one-way bamboo planks up the rock face (2.3 u apart = one jump each)
for top in (12.3, 14.6, 16.9, 19.2):
    B(ONEWAY, 13.0, 18.6, top - 0.35, top)
B(GROUND, 19, 33, 0, 20)
cp(22, 20)
C(SIGN, 11.0, F + 2.2, 2.2, 1.5, speed=90, distance=1.2)
# 2 snap carousel over koi water (slots: left 36 / top 40.5,24.5 / right 45 / bottom 40.5,15.5 @ y 20)
B(GROUND, 33, 48, 0, 3)
B(LAVA, 33, 48, 3, 13, color="water")
C(MILL, 40.5, 20.0, 9.0, 9.0, speed=-4)
B(GROUND, 48, 60, 0, 20)
cp(50, 20)
# 3 three tilt planks over spikes, rocking against each other
B(GROUND, 60, 80, 0, 12)
B(KILL, 60, 80, 12, 12.6)
for i, cx in enumerate((63.2, 69.8, 76.4)):
    C(TILT, cx, 19.7, 4.4, 0.6, speed=8 if i % 2 == 0 else -8, distance=25)
B(GROUND, 80, 95, 0, 20)
cp(82, 20)
# 4 rotor beam ride (shortcut) vs low stepping stones (safe)
B(KILL, 95, 117, 2, 6)
C(ROTOR, 106.0, 21.5, 10.0, 0.6, speed=16, distance=0)
for x0 in (97.5, 104.8, 112.0):
    B(PLAT, x0, x0 + 2.5, 13.58, 14.0)
B(GROUND, 117, 135, 0, 16)
B(GROUND, 135, 136, 0, 46)
cp(119, 16)
C(ROTOR, 126.0, 21.6, 6.0, 0.5, speed=-10, distance=1)
B(FIN, 131.0, 131.5, 16, 22)

zones.append(dict(theme="sakura", x0=-18, y0=-5, x1=33, y1=45))
zones.append(dict(theme="shrine", x0=33, y0=-5, x1=95, y1=45))
zones.append(dict(theme="sakura", x0=95, y0=-5, x1=137, y1=45))
D('trees_1', -10, F, .75, .35); D('props_0', 2, F, .45, .25); D('trees_0', 6, F, .7, .35)
D('props_1', 26, 20, .45, .25); D('trees_2', 55, 20, .7, .3); D('props_0', 88, 20, .45, .25); D('trees_3', 128, 16, .7, .35)

L_ = dict(version=1, name="Mechanism Yard", author="Built-in", startX=-3.0, startY=F + 1.0, startSpan=20.0, theme="night",
          parSeconds=35, blocks=blocks, zones=zones, decor=decor)
json.dump(L_, open(OUT, 'w'))
print("trial_k.json", len(blocks), "blocks")
