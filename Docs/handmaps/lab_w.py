# Wall Lab (?trial=W) — review/mechtest strip, NOT in any rotation: flat floor, one tall single wall (24 u) to climb by
# repeated wall kicks (KRIS 12-27 15:5x) behind the start; flat floor to the finish for the bots.
# Run: python3 Docs/handmaps/lab_w.py → Assets/Resources/Maps/trial_w.json
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/Resources/Maps/trial_w.json')
GROUND, PLAT, CP, FIN = 0, 1, 8, 9
F = 10.0
blocks = []
def B(t, x0, x1, y0, y1):
    blocks.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=2.0, distance=3.2, colorHex="", beat=""))
B(GROUND, -70, -40, 0, F + 24)       # 1 tall single wall BEHIND the start (face x=-40, top y=34): bots run right, the human goes left to climb
B(GROUND, -40, 640, 0, F)            # long flat floor → finish (bots need ~75 s: the round must outlast a climb test)
B(CP, 30, 30.4, F, F + 5)
# plan #35 rope lab (cycle 13): one tall CLIMB ROPE up to a ledge, then 3 ropes in a row to traverse by tapping jump
ROPE = 10
def R(x, top, length):
    blocks.append(dict(type=ROPE, x=x, y=top - length / 2, w=0.3, h=length, speed=2.0, distance=3.2, colorHex="", beat=""))
B(PLAT, 15.6, 24, F + 8.4, F + 9)    # ledge 9 u up (top y 19), reached only by the rope
R(14.6, F + 10.2, 8.6)               # tall rope: peg 1.2 u above the ledge, tip 1.6 u above the floor
for x in (30.5, 36.0, 41.5): R(x, F + 12.5, 8.0)   # traverse: pegs y 22.5, tips y 14.5
B(PLAT, 45, 53, F + 8.0, F + 8.6)    # landing ledge after the traverse (top y 18.6)
B(FIN, 620, 620.5, F, F + 6)
L_ = dict(version=1, name="Wall Lab", author="Built-in", startX=0.0, startY=F + 1.0, startSpan=14.0, theme="night",
          parSeconds=120, blocks=blocks, zones=[dict(theme="sakura", x0=-72, y0=-5, x1=642, y1=50)], decor=[])
json.dump(L_, open(OUT, 'w'))
print("trial_w.json", len(blocks), "blocks")
