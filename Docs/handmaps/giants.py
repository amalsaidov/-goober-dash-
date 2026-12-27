"""Task 6: GIANTS 3-6x the hero on the show maps (preview, content-v2). Idempotent: removes the map's old giants
(types 51/52) and the small pendulum logs listed in REPLACE, then adds the giants below.
python3 Docs/handmaps/giants.py [map ...]   (re-run after regenerating a map from cv2_trial_*.py, like signs.py)
bell:   ('bell', x, pivotY, reach, bellW, phase)   -> pivot at the top, bell bottom at pivotY - reach (just above the floor)
mallet: ('mallet', x, floorY, beamY, headW, phaseBeats)"""
import json, os, sys
MAPS = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Resources', 'Maps')
GIANTS = {
    'trial_a': [('bell', 30.0, 19.2, 9.0, 3.6, 0.0),        # Tengu Trail: the two small logs -> a bell and a mallet on the open run
                ('mallet', 45.0, 10.0, 18.5, 5.5, 0.0)],
    'trial_h': [('bell', 92.25, 29.7, 6.6, 2.8, 0.0),       # Hanami Shrine: the log pair under row 30 -> one bell (ORCH 22:4x: +0.9 off the floor)
                ('mallet', 36.0, 22.0, 28.8, 4.2, 2.0)],    # row 22 between the windmills
    'trial_f': [('bell', 38.25, 45.2, 8.0, 3.0, 0.25)],     # Oni Forge: the log pair under the conveyor -> one bell
    'trial_e': [('mallet', 72.0, 4.0, 12.5, 5.0, 0.0)],     # Flip Courtyard: slams next to crown 3
}
REPLACE = {'trial_a': [(29.92, 15.0), (44.88, 15.0)], 'trial_h': [(88.5, 25.9), (96.0, 25.9)], 'trial_f': [(43.0, 41.8), (33.5, 41.8)]}
def apply(name, gs):
    p = os.path.join(MAPS, name + '.json'); d = json.load(open(p))
    rm = REPLACE.get(name, [])
    d['blocks'] = [b for b in d['blocks'] if b['type'] not in (51, 52)
                   and not (b['type'] == 30 and any(abs(b['x'] - x) < 0.05 and abs(b['y'] - y) < 0.05 for x, y in rm))]
    for g in gs:
        if g[0] == 'bell':
            _, x, py, reach, w, ph = g
            d['blocks'].append({'type': 51, 'x': x, 'y': py - reach / 2, 'w': w, 'h': reach, 'speed': 4.8, 'distance': ph, 'colorHex': '', 'beat': ''})
        else:
            _, x, fy, by, w, ph = g
            d['blocks'].append({'type': 52, 'x': x, 'y': (fy + by) / 2, 'w': w, 'h': by - fy, 'speed': 4.0, 'distance': ph, 'colorHex': '', 'beat': ''})
    json.dump(d, open(p, 'w'))
    print(name, len(gs), 'giants')
if __name__ == '__main__':
    for n in (sys.argv[1:] or GIANTS.keys()):
        if os.path.exists(os.path.join(MAPS, n + '.json')): apply(n, GIANTS[n])
