# Match 2.0 M7 — START ZONE (hand-designed block template, Kris 23.12 00:39).
#   wide spawn DECK (holds 32) → step down into the PEN → GATE (BlockType 19) under a tall GATEHOUSE pillar.
#   Everyone spawns on the deck, jogs right, drops into the pen; the gate holds during GET READY 3-2-1 and lifts on GO.
#
#        deck (top F+3, 26 u)          pen (top F, 12.6 u)  |gatehouse (F+3.8 .. F+22)
#   #|=============================|                       |#|
#   #|                             |_______________________[G]______ map's own start floor ...
#
# Reads the untouched map from Docs/handmaps/base/<map>.json (blocks), keeps the live JSON's decor, writes Resources.
# Run: python3 Docs/handmaps/startzone.py
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
RES = os.path.join(HERE, '../../Assets/Resources')
GROUND, WALL, GATE = 0, 6, 19
DECK_W, PEN_W, DECK_UP, GATE_H, HOUSE_TOP = 26.0, 12.6, 3.0, 3.8, 22.0

def blk(t, x0, x1, y0, y1, **k):
    return dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0,
                speed=k.get('speed', 2.0), distance=k.get('distance', 3.2), colorHex="")

def start_zone(blocks, G, F, drop_walls_left_of):
    """One-exit start zone, gate at x=G facing right, pen/map floor top = F."""
    out = [b for b in blocks if not (b['type'] == WALL and b['x'] + b['w'] / 2 <= drop_walls_left_of and b['h'] > 20)]
    penL = G - PEN_W
    # pen floor: merge into the map's first floor block if it starts right where the pen ends (one NavGraph surface)
    merged = False
    for b in out:
        if b['type'] == GROUND and abs(b['y'] + b['h'] / 2 - F) < 0.01 and b['x'] - b['w'] / 2 <= G + 0.7 and b['x'] + b['w'] / 2 > G:
            x1 = b['x'] + b['w'] / 2; y0 = b['y'] - b['h'] / 2
            b.update(blk(GROUND, penL, x1, y0, F)); merged = True; break
    if not merged: out.append(blk(GROUND, penL, G + 1.0, F - 10, F))
    out.append(blk(GROUND, penL - DECK_W, penL, F - 10, F + DECK_UP))            # spawn deck
    out.append(blk(GROUND, penL - DECK_W - 1, penL - DECK_W, F - 10, F + 40))    # back wall (plain rock: not wall-jumpable)
    out.append(blk(GROUND, G - 0.7, G + 0.7, F + GATE_H, F + HOUSE_TOP))         # gatehouse pillar
    out.append(blk(GATE, G - 0.5, G + 0.5, F, F + GATE_H))                     # the gate
    return out, (penL - 1.0, F + DECK_UP + 1.0), penL - DECK_W - 2

MAPS = {
    # map file: gate x, floor top, drop boundary walls left of x
    'Maps/pilgrimage.json': dict(G=1.6, F=10.0, wall=0.5, decor=[
        ('buildings_4', -5.5, 10, .9, .2),   # torii over the pen
        ('props_0', -15, 13, .45, .25), ('trees_0', -21, 13, .8, .35), ('buildings_1', -28, 13, .85, .35), ('props_1', -34, 13, .45, .25)]),
}

for f, c in MAPS.items():
    base = json.load(open(os.path.join(HERE, 'base', os.path.basename(f))))
    live_p = os.path.join(RES, f); live = json.load(open(live_p))
    blocks, (sx, sy), left = start_zone(base['blocks'], c['G'], c['F'], c['wall'])
    live['blocks'] = blocks; live['startX'] = sx; live['startY'] = sy
    live['zones'] = [dict(z) for z in base['zones']]
    for z in live['zones']:   # the zone that held the old start now reaches back over the start zone
        if z['x0'] <= base['startX'] <= z['x1'] and z['y0'] <= base['startY'] <= z['y1']: z['x0'] = left - 2; break
    for (pc, x, y, sc, d) in c.get('decor', []):
        if not any(e['piece'] == pc and e['x'] == x and e['y'] == y for e in live['decor']):
            live['decor'].append(dict(piece=pc, x=x, y=y, scale=sc, depth=d))
    json.dump(live, open(live_p, 'w'))
    print(f, 'blocks', len(base['blocks']), '->', len(blocks), 'start', (sx, sy))
