# Match 2.0 M13–M14 — THREE-LANE FORK with a PISTON ALLEY, hand-placed on Oni Castle (run AFTER startzone.py).
#   Reads Docs/handmaps/base/castle_sz.json (= castle with its twin-gate start zone, saved on the first run), splices a
#   36-u section in at x=4 (right after the start staircase; everything from x 4 on moves right by 36), writes Resources.
#
#   x:   4   7 11.5 13.5                                          32 34  35.5 38  40
#                     TOP  (risky, fastest): roof run, 2 spike strips, a piston on the roof punching LEFT
#                    ____ooo______^^^^_____o___^^^___<<<<[P]#____
#              [st]  |  MID (medium): PISTON ALLEY — 3 ceiling stompers on a beat   |  \
#   ====(hole)=[ep]==|   v        v        v                                           |   \__ exit floor (10)
#        |  |########|################################################################|_
#        |  |  BOTTOM (safe, slow): drop into the cellar tunnel, two bumps, climb 3 steps back up  _|
#        |__|________________________________________________________________________|
#   Choice 1: fall into the hole (bottom) or hop it onto the step;  choice 2: from the step double-jump to the roof (top)
#   or walk into the tunnel (mid). Bots split between lanes (NavGraph alt edges).
import json, os, shutil
HERE = os.path.dirname(os.path.abspath(__file__))
LIVE = os.path.join(HERE, '../../Assets/Resources/Maps/castle.json')
BASE = os.path.join(HERE, 'base/castle_sz.json')
GROUND, KILL, COIN, PUSHER = 0, 7, 14, 23
A, L, F = 4.0, 36.0, 10.0          # splice point, section length, floor top

def blk(t, x0, x1, y0, y1, speed=2.0, distance=3.2):
    return dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0, speed=speed, distance=distance, colorHex="")
def coin(x, y): return blk(COIN, x - 0.4, x + 0.4, y - 0.4, y + 0.4)
def G(u0, u1, y0, y1): return blk(GROUND, A + u0, A + u1, y0, y1)

if not os.path.exists(BASE):
    shutil.copy(LIVE, BASE)
base = json.load(open(BASE))
out = dict(base)
blocks = []
for b in base['blocks']:
    x0, x1 = b['x'] - b['w'] / 2, b['x'] + b['w'] / 2
    if x1 <= A + 1e-6: blocks.append(b); continue
    if x0 >= A - 1e-6: nb = dict(b); nb['x'] += L; blocks.append(nb); continue
    if b['type'] == KILL: nb = dict(b); nb['w'] += L; nb['x'] += L / 2; blocks.append(nb); continue
    if b['type'] == GROUND:     # the floor 0..22 under the splice: keep the part left of A, shift the rest
        y0, y1 = b['y'] - b['h'] / 2, b['y'] + b['h'] / 2
        blocks.append(blk(GROUND, x0, A, y0, y1)); blocks.append(blk(GROUND, A + L, x1 + L, y0, y1)); continue
    raise SystemExit('unexpected block across the splice: %r' % b)

# NB: NavGraph drops any surface with a block stacked on it → floors are cut into side-by-side columns, never stacked.
sec = [
    G(0, 3, 0, F),                  # approach
    # bottom lane (cellar tunnel y 2.5..7: a full jump under the slab must not bonk): floor with two bumps, then climb back up
    G(3, 13, 0, 2.5), G(13, 14, 0, 3.3), G(14, 21, 0, 2.5), G(21, 22.2, 0, 3.3), G(22.2, 30.5, 0, 2.5),
    G(30.5, 32.5, 0, 4.9), G(32.5, 34.5, 0, 7.4),     # steps start past the slab end (29): a hop under the slab hits its ceiling
    G(7.5, 9.5, 7, 12),             # step after the 4.5-u hole (hop 2; wide enough that a bot running off the edge falls in) — the slab's first column
    G(9.5, 29, 7, F),                 # slab: bottom-lane ceiling / mid-lane floor
    # mid-lane ceiling / top-lane roof (top 15: a double jump from the step), with the roof piston's post
    G(11, 26.8, 13.6, 15), G(26.8, 28.0, 13.6, 16.5), G(28.0, 30, 13.6, 15),
    G(34.5, 36, 0, F),              # exit floor (joins the shifted map floor at 40)
    blk(KILL, A + 14.0, A + 16.5, 15.0, 15.6), blk(KILL, A + 20.5, A + 22.5, 15.0, 15.6),
    coin(A + 12.0, 16.6), coin(A + 18.3, 16.8), coin(A + 24.5, 17.2),
]
# mid lane: piston alley — 3 stompers hanging from the ceiling, period 2.2 s, each 0.6 s after the previous
# (a racer who runs right behind the first one rides the beat through all three)
for i, u in enumerate((13.5, 18.5, 23.5)):
    sec.append(blk(PUSHER, A + u - 0.6, A + u + 0.6, F + 0.3, 13.6, speed=-2.2, distance=round(2.2 - 0.6 * i, 2)))
# top lane: roof piston punching LEFT from the post, stroke reaches the far edge of the second spike strip
sec.append(blk(PUSHER, A + 22.4, A + 27.6, 15.05, 16.25, speed=-2.4, distance=0.3))
blocks += sec
out['blocks'] = blocks
out['decor'] = [dict(d, x=d['x'] + L) if d['x'] >= A else d for d in base['decor']]
zs = []
for z in base['zones']:
    z = dict(z)
    if z['x0'] >= A: z['x0'] += L
    if z['x1'] > A: z['x1'] += L
    zs.append(z)
out['zones'] = zs
out['parSeconds'] = base['parSeconds'] + 5
json.dump(out, open(LIVE, 'w'))
print('castle: blocks', len(blocks), 'zones', [(z['theme'], z['x0'], z['x1']) for z in zs])
