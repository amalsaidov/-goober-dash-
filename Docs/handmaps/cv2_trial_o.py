#!/usr/bin/env python3
"""KRIS 09:27 (3) / task 61: «Snowy Onsen Mountain» (concept 3) -> preview trial O (?trial=O).
Source: maps2 agent script (~/goober-diag/design/maps2/onsen/onsen.py) copied to src/onsen/ (fixes there are marked «T61»).
Import = remap only:
  - ArrowSign (maps2 43) -> our Sign 43 (same remap as cv2_trial_f.py)
  - Geyser 44 without colorHex -> colorHex "steam" (launcher mode: lifts you, never kills)
  - IceSlide 45 / Fan 46 kept (same fields), typeName dropped
  - zones snowpeak/luge/lake/onsen/gorge/snowfield -> ice family; decor fuji -> mountains, the rest dropped
  - floors under spin blocks / crates are split (NavGraph discards a floor with anything standing on it)
"""
import json, os, sys, subprocess
HERE = os.path.dirname(os.path.abspath(__file__))
subprocess.run([sys.executable, os.path.join(HERE, 'src', 'onsen', 'onsen.py')], check=True, stdout=subprocess.DEVNULL)
SRC = os.path.join(HERE, 'src', 'onsen', 'onsen.json')
OUT = os.path.join(HERE, '..', '..', 'Assets', 'Resources', 'Maps', 'trial_o.json')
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
    elif b['type'] == 13 and not b.get('beat'):
        b['beat'] = 'cr:1.0:1.2'   # T61: shakes 1 s, back after 1.2 s (32 bots kept the lake/bridge tiles broken → water loop)
    elif b['type'] == 44 and not b.get('colorHex'):
        b['colorHex'] = 'steam'
    blocks.append(b)
SOLID = {0, 1, 4, 6, 13, 20, 21, 27, 29, 41, 42, 45}
def rect(b): return (b['x'] - b['w'] / 2, b['x'] + b['w'] / 2, b['y'] - b['h'] / 2, b['y'] + b['h'] / 2)
def split_pass(blocks):
    out = []
    for b in blocks:
        if b['type'] not in (0, 1, 42, 45):
            out.append(b); continue
        x0, x1, y0, y1 = rect(b)
        cuts = []
        for o in blocks:
            if o is b or o['type'] not in SOLID: continue
            a0, a1, b0, b1 = rect(o)
            if a1 <= x0 + 0.05 or a0 >= x1 - 0.05: continue
            if b0 < y1 + 1.3 and b1 > y1 + 0.02 and b0 >= y1 - 0.05:
                cuts.append((max(a0, x0), min(a1, x1)))
        if not cuts or x1 - x0 < 1.0:
            out.append(b); continue
        xs = sorted(set(round(v, 3) for v in [x0, x1] + [v for c in cuts for v in c]))
        for i in range(len(xs) - 1):
            if xs[i + 1] - xs[i] < 0.05: continue
            nb = dict(b); nb['x'] = (xs[i] + xs[i + 1]) / 2; nb['w'] = xs[i + 1] - xs[i]
            out.append(nb)
    return out
blocks = split_pass(blocks)
d['blocks'] = blocks
for z in d.get('zones', []): z['theme'] = 'ice'
DEC = {'fuji': 'mountains'}
d['decor'] = [dict(x, piece=DEC[x['piece']]) for x in d.get('decor', []) if x['piece'] in DEC]
d['name'] = 'Snowy Onsen Mountain'; d['theme'] = 'snow'
json.dump(d, open(OUT, 'w'), indent=None, separators=(',', ':'))
print('trial_o.json', len(blocks), 'blocks,', sum(1 for b in blocks if b['type'] == 43), 'signs,',
      sum(1 for b in blocks if b['type'] == 45), 'ice,', sum(1 for b in blocks if b['type'] == 46), 'fans')
