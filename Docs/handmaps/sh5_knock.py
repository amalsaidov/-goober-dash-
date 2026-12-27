# TASKS40 #9 — SUPER ROUND «Сбрось!» (knock-off) and «Корона» (crown keep-away): the floating temple
# (Resources/Levels/final_knock.json), after the SH5 scheme (~/goober-diag/maps/show/sh5_final.png) re-measured for the
# single jump (apex ~3.0 u): side planks 2.5 u over the temple, the beat plank 2.5 u over the side planks.
# No kill blocks: KnockOff.cs owns the blast box (x 8..72, y 4..48) — leave it = −1 life (crown: respawn from a lantern).
#
#              [====] beat plank (moves ±4 u, y 25)
#     [-----]                [-----]   one-way side planks (y 22.5)
#   [============ TEMPLE 28 u ============]  y 20, x 26..54, open edges
#        [========================]
#             [==============]
#                 [======]
import json, sys
G, P, MH = 0, 1, 2
ONEWAY = 50
B = []
def blk(t, x0, y0, x1, y1, **k):
    B.append(dict(type=t, x=(x0 + x1) / 2, y=(y0 + y1) / 2, w=x1 - x0, h=y1 - y0,
                  speed=k.get('speed', 2.0), distance=k.get('distance', 3.2), colorHex=k.get('c', '')))
blk(G, 26, 17, 54, 20)      # temple deck
blk(G, 29, 15, 51, 17)
blk(G, 33, 13, 47, 15)
blk(G, 37, 11, 43, 13)
blk(ONEWAY, 27, 22.1, 34, 22.5)   # side planks: jump up through them
blk(ONEWAY, 46, 22.1, 53, 22.5)
blk(MH, 37, 24.6, 43, 25.0, speed=1.309, distance=4.0)   # beat plank over the middle
decor = [dict(piece='props_1', x=40.0, y=20.0, scale=1.1, depth=0.3),
         dict(piece='trees_2', x=28.5, y=20.0, scale=0.8, depth=0.3),
         dict(piece='trees_2', x=51.5, y=20.0, scale=0.8, depth=0.3),
         dict(piece='buildings_3', x=40.0, y=6.0, scale=1.2, depth=0.7)]
lvl = {'version': 1, 'name': 'Финал: Сбрось!', 'author': 'Built-in', 'theme': 'night', 'startX': 40.0, 'startY': 21.0,
       'parSeconds': 0, 'blocks': B, 'zones': [dict(theme='shrine', x0=0, y0=0, x1=80, y1=50)], 'decor': decor}
json.dump(lvl, open(sys.argv[1], 'w'), ensure_ascii=False, indent=1)
print(len(B), 'blocks')
