#!/usr/bin/env python3
"""KRIS 09:27 (3): «Oni Forge Volcano» (concept 5) -> preview trial F (?trial=F).
Source: maps2 agent script (~/goober-diag/design/maps2/oni_forge/oni_forge.py) copied to src/forge/ and tuned there for our
NavGraph (geometry fixes are marked «T54» in src/forge/oni_forge.py).
Import = remap only (geometry untouched):
  - ArrowSign (maps2 43: block = board+post area, distance = angle, speed = 0 plain / 1 risky / 2 safe)
    -> our Sign 43 (x,y = board centre, w x h = board, speed = angle, distance = post length, colorHex risky/safe)
  - Geyser 44 kept (same fields), typeName dropped
  - zone themes forge/cauldron/lavariver -> crimson, crater -> cave, gears -> mine (existing families)
  - decor pieces the backdrop kit lacks are dropped (volcano/ridge -> mountains)
"""
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
import subprocess
subprocess.run([sys.executable, os.path.join(HERE, 'src', 'forge', 'oni_forge.py')], check=True, stdout=subprocess.DEVNULL)
SRC = os.path.join(HERE, 'src', 'forge', 'oni_forge.json')
OUT = os.path.join(HERE, '..', '..', 'Assets', 'Resources', 'Maps', 'trial_f.json')
d = json.load(open(SRC))
blocks = []
for b in d['blocks']:
    b = dict(b); tn = b.pop('typeName', None)
    if b['type'] == 43 and tn == 'ArrowSign':
        w = float(b['w']); bh = round(w * 0.72, 2)
        bottom = b['y'] - b['h'] / 2; top = b['y'] + b['h'] / 2
        cy = top - bh / 2; post = max(0.0, (top - bh) - bottom)
        variant = int(b.get('speed') or 0)
        b.update(y=round(cy, 2), h=bh, speed=float(b['distance']), distance=round(post, 2),
                 colorHex={1: 'risky', 2: 'safe'}.get(variant, ''), beat='')
    blocks.append(b)
# T54: NavGraph discards a floor that has anything standing on it (crate, flipper, seesaw, spin block…) → cut floors around them
SOLID = {0, 1, 4, 6, 13, 20, 21, 27, 29, 41, 42}   # 4 = the anvil spring: its 0.3 u lip stopped bots walking over it
def rect(b): return (b['x'] - b['w'] / 2, b['x'] + b['w'] / 2, b['y'] - b['h'] / 2, b['y'] + b['h'] / 2)
def split_pass(blocks):
    out = []
    for b in blocks:
        if b['type'] not in (0, 1, 42):
            out.append(b); continue
        x0, x1, y0, y1 = rect(b)
        cuts = []
        for o in blocks:
            if o is b or o['type'] not in SOLID: continue
            a0, a1, b0, b1 = rect(o)
            if a1 <= x0 + 0.05 or a0 >= x1 - 0.05: continue
            if b0 < y1 + 1.3 and b1 > y1 + 0.02 and b0 >= y1 - 0.05:   # resting on / just above the top
                cuts.append((max(a0, x0), min(a1, x1)))
        if not cuts or x1 - x0 < 1.0:
            out.append(b); continue
        xs = [x0, x1] + [v for c in cuts for v in c]
        xs = sorted(set(round(v, 3) for v in xs))
        for i in range(len(xs) - 1):
            if xs[i + 1] - xs[i] < 0.05: continue
            nb = dict(b); nb['x'] = (xs[i] + xs[i + 1]) / 2; nb['w'] = xs[i + 1] - xs[i]
            mid = nb['x']
            if any(o['type'] == 4 and rect(o)[0] - 0.05 <= mid <= rect(o)[1] + 0.05 and abs(rect(o)[2] - y1) < 0.1 for o in blocks):
                continue   # the floor under the spring goes: bots see a 2.2 u gap and hop it; the spring floats in the gap
            out.append(nb)
    return out
blocks = split_pass(blocks)
d['blocks'] = blocks
ZT = {'forge': 'crimson', 'cauldron': 'crimson', 'lavariver': 'crimson', 'crater': 'cave', 'gears': 'mine'}
for z in d.get('zones', []): z['theme'] = ZT.get(z['theme'], z['theme'])
DEC = {'volcano': 'mountains', 'obsidian_ridge': 'mountains'}
d['decor'] = [dict(x, piece=DEC[x['piece']]) for x in d.get('decor', []) if x['piece'] in DEC]
d['name'] = 'Oni Forge Volcano'; d['theme'] = 'oni'
json.dump(d, open(OUT, 'w'), indent=None, separators=(',', ':'))
print('trial_f.json', len(blocks), 'blocks,', sum(1 for b in blocks if b['type'] == 43), 'signs,', sum(1 for b in blocks if b['type'] == 44), 'geysers')
