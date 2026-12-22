# Match 2.0 M10–M12 — hand-placed contraptions on Sakura Pilgrimage (run AFTER startzone.py).
#   Reads Docs/handmaps/base/pilgrimage_sz.json (= the map with its start zone, saved on the first run), writes Resources.
#
#   A) BARRIER (20) on the open floor before the spike strip (x 82.3..87.3, floor 10): every 2.6 s the boom snaps up
#      and flings whoever stands on it up + right — over the spikes (risky-fast) — or just walk and hop the spikes.
#                 ___/  fling →
#      ====[post]=========  ^^^^  ====   (floor 10)
#   B) SEESAW (21) over a widened spike pit (pit 169..175, plank 169.2..174.8, top 15.4 = a hop up from floor 14):
#      hop on, it tilts under the pack; landing on one end catapults whoever stands on the other end.
#              ____/\____
#      =====|     |wedge|    |=== (floor 14)       pit floor 12 + spikes
#   C) WINDMILL (22) in the low tunnel (floor 14, ceiling 19) right after the spike strip: hub (162.8, 16.5), 2 arms
#      r 2.2, CLOCKWISE — the rising left arm tosses you up, the low arm swats you back, the top arm carries you on.
#      Bots wait at the edge of the sweep for a gap (Windmill.Danger), then run through.
import json, os, shutil
HERE = os.path.dirname(os.path.abspath(__file__))
LIVE = os.path.join(HERE, '../../Assets/Resources/Maps/pilgrimage.json')
BASE = os.path.join(HERE, 'base/pilgrimage_sz.json')
GROUND, KILL, BARRIER, SEESAW, WINDMILL = 0, 7, 20, 21, 22

def blk(t, x0, x1, y0, y1, speed=2.0, distance=3.2):
    return dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex="")

def span(b): return (round(b['x'] - b['w'] / 2, 2), round(b['x'] + b['w'] / 2, 2), round(b['y'] - b['h'] / 2, 2), round(b['y'] + b['h'] / 2, 2))

if not os.path.exists(BASE):
    shutil.copy(LIVE, BASE)
base = json.load(open(BASE))
live = json.load(open(LIVE))
blocks = []
for b in base['blocks']:
    s = span(b)
    if b['type'] == GROUND and s == (147.0, 170.0, 0.0, 14.0): b = blk(GROUND, 147, 169, 0, 14)      # pit widened left
    elif b['type'] == GROUND and s == (173.0, 177.0, 0.0, 14.0): b = blk(GROUND, 175, 177, 0, 14)    # ... and right
    elif b['type'] == GROUND and s == (170.0, 173.0, 0.0, 12.0): b = blk(GROUND, 169, 175, 0, 12)    # pit floor
    elif b['type'] == KILL and s == (170.1, 172.9, 12.0, 12.6): b = blk(KILL, 169.1, 174.9, 12, 12.6)  # pit spikes
    blocks.append(b)
blocks.append(blk(BARRIER, 82.3, 87.3, 10.0, 10.4, speed=1.0, distance=2.6))
blocks.append(blk(SEESAW, 169.2, 174.8, 15.05, 15.4))
blocks.append(dict(type=WINDMILL, x=162.8, y=16.5, w=4.4, h=0.45, speed=-1.8, distance=2.0, colorHex=""))
live['blocks'] = blocks
json.dump(live, open(LIVE, 'w'))
print('pilgrimage: blocks', len(blocks))
