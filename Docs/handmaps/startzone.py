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


def start_zone_left(blocks, G, F, deck_top, back_x, house_top=HOUSE_TOP):
    """Mirrored one-exit zone: the gate at x=G faces LEFT, the pen (map floor top F) is to its right and the spawn deck
    is the map's own higher floor (top deck_top) further right, closed by a back wall at back_x."""
    out = list(blocks)
    out.append(blk(GROUND, back_x, back_x + 1, deck_top, deck_top + 30))       # back wall (plain rock)
    out.append(blk(GROUND, G - 0.7, G + 0.7, F + GATE_H, F + house_top))        # gatehouse pillar
    out.append(blk(GATE, G - 0.5, G + 0.5, F, F + GATE_H))                     # the gate
    return out, (G + PEN_W + 2.0, deck_top + 1.0)

# ── M8: TWIN-GATE start zone ──────────────────────────────────────────────────────────────────────────
#   Deck in the middle, a pen + gate on EACH side (gates face outward). Both exits drop into shafts, run
#   back INWARD through an upper tunnel under the pens/deck, plunge down one shared chute in the centre
#   and meet in the lower tunnel, which runs right and climbs a staircase up onto the map's own floor.
#   Mirror-symmetric up to the chute → both exits are equally fast; the two halves of the pack collide at the chute.
#
#   |#|      [G]pen=====DECK (F+3)=====pen[G]      |#|
#   |#|shaft  ¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯ shaft  |#|  steps
#   |#|___upper tunnel (F-4.5) →   ↓   ← upper tunnel_|#|   _|¯ map floor (F) …
#   |#########################|chute|¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯¯     _|
#   |#########################|___lower tunnel (F-9.5) → → → _|
TW_D, TW_P, TW_SH, TW_CH = 11.0, 6.5, 5.5, 2.5   # half deck, pen width, shaft width, half chute (wide: 16 bots pour through)

def twin_zone(blocks, E, F, drop_walls_left_of):
    """Twin-gate zone left of the map; E = left edge of the map's start floor (top F)."""
    out = [b for b in blocks if not (b['type'] == WALL and b['x'] + b['w'] / 2 <= drop_walls_left_of and b['h'] > 20)]
    C = E - (TW_D + TW_P + 0.7 + TW_SH + 11.0)
    U, Lw = F - 4.5, F - 9.5
    LG, RG = C - TW_D - TW_P, C + TW_D + TW_P
    shL0 = LG - 0.7 - TW_SH; shR1 = RG + 0.7 + TW_SH
    out += [
        blk(GROUND, C - TW_D, C + TW_D, F - 1, F + DECK_UP),          # spawn deck (holds 32)
        blk(GROUND, LG - 0.7, C - TW_D, F - 1, F),                    # left pen floor (under the gate too)
        blk(GROUND, C + TW_D, RG + 0.7, F - 1, F),                    # right pen floor
        blk(GROUND, LG - 0.7, LG + 0.7, F + GATE_H, F + HOUSE_TOP),   # gatehouse pillars
        blk(GROUND, RG - 0.7, RG + 0.7, F + GATE_H, F + HOUSE_TOP),
        blk(GATE, LG - 0.5, LG + 0.5, F, F + GATE_H),                 # the two gates
        blk(GATE, RG - 0.5, RG + 0.5, F, F + GATE_H),
        blk(GROUND, shL0 - 1, shL0, Lw - 1, F + 40),                  # left outer wall (plain rock)
        blk(GROUND, shL0, C - TW_CH, Lw - 1, U),                        # rock under the left upper tunnel (= its floor)
        blk(GROUND, C + TW_CH, shR1, U - 1, U),                         # right upper tunnel floor (lower tunnel under it)
        blk(GROUND, shR1, shR1 + 1, U - 1, F + HOUSE_TOP),            # right outer wall (lower tunnel passes beneath)
        blk(GROUND, C - TW_CH, shR1 + 3, Lw - 1, Lw),                   # lower tunnel floor
    ]
    for k in range(4):                                                # staircase up to the map floor (1.9 u steps)
        x0 = shR1 + 3 + 2 * k
        out.append(blk(GROUND, x0, x0 + 2, Lw - 1, Lw + 1.9 * (k + 1)))
    assert abs(shR1 + 3 + 8 - E) < 0.05, (shR1, E)
    return out, (C, F + DECK_UP + 1.0), shL0 - 2, Lw - 2, C

MAPS = {
    # one exit, gate faces right (M7)
    'Maps/pilgrimage.json': dict(kind='one', G=1.6, F=10.0, wall=0.5, decor=[
        ('buildings_4', -5.5, 10, .9, .2),   # torii over the pen
        ('props_0', -15, 13, .45, .25), ('trees_0', -21, 13, .8, .35), ('buildings_1', -28, 13, .85, .35), ('props_1', -34, 13, .45, .25)]),
    # M8 twin gates: Oni Castle (map floor starts at x=0, top 10)
    'Maps/castle.json': dict(kind='twin', E=0.0, F=10.0, wall=0.5, decor_drop_x=0.5, decor=[
        ('buildings_4', -49.0, 10, .8, .2), ('buildings_4', -20.4, 10, .8, .2),   # torii over both pens
        ('props_0', -42, 13, .45, .25), ('trees_4', -34.7, 13, .8, .35), ('props_1', -27, 13, .45, .25)]),
    # M9: Sakura Caverns runs LEFT from its start → gate faces left; the high roof right of the start is the deck
    #   the little 2-u hop pillar at x 70..72 goes (the gatehouse needs flat floor on both sides), its coin moves left
    'Maps/caverns.json': dict(kind='left', G=71.0, F=64.0, deck_top=68.0, back=111.0, house=14.0,
        drop=[(0, 71.0, 63.0)], add=[(70.0, 72.0, 60.0, 64.0)], move=[(14, 71.0, 67.4, 68.0, 65.6)], decor=[
        ('buildings_4', 77.5, 64, .8, .2), ('props_0', 92, 68, .45, .25), ('trees_0', 100, 68, .8, .35)]),
    # M9: Lantern Tower (round 2) — gate in the old left boundary wall
    'Levels/round2_tower.json': dict(kind='one', G=-6.5, F=0.0, wall=-5.9, decor=[
        ('buildings_4', -12.8, 0, .9, .2), ('props_0', -24, 3, .45, .25), ('trees_0', -31, 3, .8, .35), ('props_1', -40, 3, .45, .25)]),
}

for f, c in MAPS.items():
    base = json.load(open(os.path.join(HERE, 'base', os.path.basename(f))))
    live_p = os.path.join(RES, f); live = json.load(open(live_p))
    bot = None
    if c['kind'] == 'one':
        blocks, (sx, sy), left = start_zone(base['blocks'], c['G'], c['F'], c['wall'])
    elif c['kind'] == 'twin':
        blocks, (sx, sy), left, bot, _ = twin_zone(base['blocks'], c['E'], c['F'], c['wall'])
    else:
        bl = [dict(b) for b in base['blocks'] if not any(b['type'] == t and abs(b['x'] - x) < 0.05 and abs(b['y'] - y) < 0.05 for (t, x, y) in c.get('drop', []))]
        for (t, x, y, nx, ny) in c.get('move', []):
            for b in bl:
                if b['type'] == t and abs(b['x'] - x) < 0.05 and abs(b['y'] - y) < 0.05: b['x'], b['y'] = nx, ny
        bl += [blk(GROUND, *a) for a in c.get('add', [])]
        base = dict(base, blocks=bl)
        blocks, (sx, sy) = start_zone_left(base['blocks'], c['G'], c['F'], c['deck_top'], c['back'], c.get('house', HOUSE_TOP))
        left = None
    live['blocks'] = blocks; live['startX'] = sx; live['startY'] = sy
    live['zones'] = [dict(z) for z in base.get('zones', [])]
    if left is not None:
        for z in live['zones']:   # the zone that held the old start now reaches back over the start zone
            if z['x0'] <= base['startX'] <= z['x1'] and z['y0'] <= base['startY'] <= z['y1']:
                z['x0'] = left - 2
                if bot is not None: z['y0'] = min(z['y0'], bot)
                break
    live['decor'] = [e for e in base.get('decor', []) if not ('decor_drop_x' in c and e['x'] < c['decor_drop_x'])]
    for (pc, x, y, sc, d) in c.get('decor', []):
        if not any(e['piece'] == pc and e['x'] == x and e['y'] == y for e in live['decor']):
            live['decor'].append(dict(piece=pc, x=x, y=y, scale=sc, depth=d))
    json.dump(live, open(live_p, 'w'))
    print(f, c['kind'], 'blocks', len(base['blocks']), '->', len(blocks), 'start', (sx, sy))
