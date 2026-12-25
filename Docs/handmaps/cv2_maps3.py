#!/usr/bin/env python3
"""ORCH 14:3x MAPS3: three maps2 concepts -> preview trials (remap only, same rules as cv2_trial_o.py):
  L  «Lantern Festival Night»   (concept 2)  src/lantern/lantern.py  -> trial_l.json  (?trial=L)
  R  «Kappa River & Waterfalls» (concept 4)  src/kappa/kappa.py      -> trial_r.json  (?trial=R; K stays the T52 Mechanism Yard)
  S  «Sky Temple of Kites»      (concept 6)  src/sky/sky.py          -> trial_s.json  (?trial=S)
Sources are the maps2 agent scripts copied next to their maplib (fixes there are marked «ORCH 14:3x»).
Remap:
  - ArrowSign (maps2 43) -> our Sign 43 (board centre, post length, risky/safe board colour)
  - Crumble without beat -> "cr:1.0:1.2" (T61 timing)
  - CrossMill placeholder (47, kappa) -> Windmill 22 in snap mode: 4 arms, r 2.6, beat "snap:<beats>:<phase>"
    (holds, creaks 1 beat, snaps +90° in 0.35 s; arms knock you off into the whirlpool; bots time it as a windmill)
  - Geyser without colour -> "steam" launcher; typeName dropped
  - zones -> our visual families; maps2 decor pieces we have no art for are dropped
  - floors under crates / spin blocks / pads are split (NavGraph discards a floor with anything standing on it)
"""
import json, os, sys, subprocess
HERE = os.path.dirname(os.path.abspath(__file__))
MAPS = os.path.join(HERE, '..', '..', 'Assets', 'Resources', 'Maps')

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

def remap(b):
    b = dict(b); tn = b.pop('typeName', None); b.pop('tag', None)
    if b['type'] == 43 and tn == 'ArrowSign':
        w = float(b['w']); bh = round(w * 0.72, 2)
        bottom = b['y'] - b['h'] / 2; top = b['y'] + b['h'] / 2
        cy = top - bh / 2; post = max(0.0, (top - bh) - bottom)
        variant = int(b.get('speed') or 0)
        b.update(y=round(cy, 2), h=bh, speed=float(b['distance']), distance=round(post, 2),
                 colorHex={1: 'risky', 2: 'safe'}.get(variant, ''), beat='')
    elif b['type'] == 47 and tn == 'CrossMill':
        beats = max(1, round(abs(float(b['speed'])) / 0.6))
        ph = (b.get('beat') or 'ph0').replace('ph', '') or '0'
        # r 3.4 -> 2.6: the upright arm must stay under a 6 u single-jump arc between the whirlpool stones
        b.update(type=22, w=5.2, h=0.5, speed=-2.0, distance=4, colorHex='bamboo', beat=f'snap:{beats}:{ph}')
    elif b['type'] == 13 and not b.get('beat'):
        b['beat'] = 'cr:1.0:1.2'
    elif b['type'] == 44 and not b.get('colorHex'):
        b['colorHex'] = 'steam'
    return b

ZONES = {
    'L': {'stage': 'roofs', 'belts': 'town', 'river': 'sakura', 'stalls': 'town', 'street': 'roofs', 'dragon': 'hanami'},
    'R': {'bamboo': 'bamboo', 'river': 'grotto', 'gorge': 'grotto', 'shrine': 'bamboo'},
    'S': {'skyship': 'roofs', 'cloudshelf': 'sakura', 'windtunnel': 'shrine', 'liftcolumn': 'shrine', 'kites': 'sakura',
          'corkscrew': 'hanami', 'pagoda': 'hanami'},
}
DECOR = {'sakura': 'trees_2', 'pagoda': 'buildings_4', 'torii': 'props_1', 'stone_lantern': 'props_0', 'food_stall': 'buildings_2',
         'festival_stage': 'buildings_2', 'bell_tower': 'buildings_4', 'floating_island': 'mountains'}
THEME = {'L': 'night', 'R': 'mist', 'S': 'dawn'}

def build(tid, folder, script):
    src_dir = os.path.join(HERE, 'src', folder)
    subprocess.run([sys.executable, os.path.join(src_dir, script + '.py')], check=True, stdout=subprocess.DEVNULL, cwd=src_dir)
    d = json.load(open(os.path.join(src_dir, script + '.json')))
    blocks = split_pass([remap(b) for b in d['blocks']])
    d['blocks'] = blocks
    zm = ZONES[tid]
    for z in d.get('zones', []): z['theme'] = zm.get(z['theme'], 'town')
    d['decor'] = [dict(x, piece=DECOR[x['piece']]) for x in d.get('decor', []) if x['piece'] in DECOR]
    d['theme'] = THEME[tid]
    out = os.path.join(MAPS, 'trial_%s.json' % tid.lower())
    json.dump(d, open(out, 'w'), indent=None, separators=(',', ':'))
    print('trial_%s.json' % tid.lower(), d['name'], len(blocks), 'blocks,', sum(1 for b in blocks if b['type'] == 43), 'signs,',
          sum(1 for b in blocks if b['type'] == 22 and b.get('beat', '').startswith('snap')), 'snap mills')

if __name__ == '__main__':
    build('L', 'lantern', 'lantern')
    build('R', 'kappa', 'kappa')
    build('S', 'sky', 'sky')
