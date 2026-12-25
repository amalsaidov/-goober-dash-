"""KRIS 25.12 09:26: big way-signs ON the maps (BlockType 43 = Sign) at forks, turns and non-obvious spots.
Idempotent: removes the map's old signs, then adds the list below.  python3 Docs/handmaps/signs.py [map ...]
Sign: (x, y, angle, post) -> board centre x,y (board 2.4 x 1.7), arrow angle deg (0 right, 90 up, 180 left, 270 down),
post length under the board (0 = hung). Board centre on a floor at top Y with post P: y = Y + P + 0.85."""
import json, os, sys
MAPS = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Resources', 'Maps')
SIGNS = {
    'hanami': [
        (-50.0, 7.30, 0, 0.95),     # left gate drop: turn back right along the low floor
        (-14.5, 7.30, 180, 0.95),   # right gate: the ledge is a dead end at the wall -> go back left (newcomers stuck here 80 s)
        (-30.6, 7.30, 270, 0.95),   # ... and drop off its left end to the floor below
        (221.4, 11.80, 90, 0.95),   # wall-jump chimney up
        (258.3, 29.80, 315, 0.95),  # top tier ends: drop down-right
    ],
    # preview (content-v2) maps
    'trial_h': [
        (92.0, 39.80, 180, 0.95),   # trapdoor landing: the conveyors run left
        (16.5, 31.80, 0, 0.95),     # off the conveyor: row 30 runs right
        (55.0, 31.80, 270, 0.95),   # row 30 ends: drop
        (55.5, 23.80, 180, 0.95),   # row 22 runs back left
        (11.0, 15.80, 0, 0.95),     # row 14 runs right (crumbles)
        (57.0, 15.80, 315, 0.95),   # drop into the koi pond
        (181.5, 5.80, 90, 0.95),    # climb the ledge column (or ride the wheel)
        (186.0, 52.60, 180, 0.95),  # top: back left over the ropes
        (131.5, 52.30, 270, 0.95),  # zigzag down behind the hall
        (130.0, 31.80, 180, 0.95),  # row 30 runs left
        (121.0, 17.80, 180, 0.95),  # the finish is inside, to the left
    ],
    'trial_c': [                    # v3 snake (task 53)
        (13.5, 48.30, 315, 0.95),   # start shelf: drop into the shaft
        (25.5, 9.80, 0, 0.95),      # shaft bottom: right, under the wall
        (40.3, 9.80, 90, 0.95),     # wind lift up (or the bamboo ladder)
        (40.3, 43.40, 315, 0.95),   # ladder top: over the wall, down
        (77.0, 9.80, 90, 0.95),     # climb the ledge column (or ride the wheel)
        (88.5, 48.30, 0, 0.95),     # top tier runs right
        (110.0, 35.80, 0, 0.95),    # middle tier: right, then the steps up
        (160.8, 48.30, 270, 0.95),  # top tier ends: drop
        (163.0, 22.80, 180, 0.95),  # lower tier runs back left
        (101.8, 22.80, 270, 0.95),  # drop to the finish row
        (95.0, 9.80, 0, 0.95),      # finish to the right, over the pond
    ],

    'trial_m': [                    # task 56 Hanami Matsuri
        (12.5, 43.80, 0, 0.95),     # funnel exit: run right
        (22.0, 43.80, 270, 0.95),   # shelf ends: drop through the roofs
        (27.5, 7.80, 0, 0.95),      # roofs bottom: right, under the wall
        (39.5, 7.80, 90, 0.95),     # chimney / ladder up
        (49.5, 27.80, 315, 0.95),   # deck: drop (or swing the ropes)
        (55.0, 7.80, 0, 0.95),      # log shaft bottom: right
        (91.5, 7.80, 90, 0.95),     # climb the column (or ride the wheel)
        (103.5, 43.80, 0, 0.95),    # top street runs right
        (174.0, 43.80, 270, 0.95),  # top ends: drop
        (187.0, 21.80, 180, 0.95),  # lower tier runs back left
        (116.5, 21.80, 270, 0.95),  # drop to the finish row
        (110.5, 7.80, 0, 0.95),     # finish to the right
    ],
    'trial_e': [                    # v2 (task 55)
        (12.5, 47.80, 0, 0.95),     # funnel exit: the top tier runs right
        (24.5, 47.80, 90, 0.95),    # gravity flip ahead: you fall UP (the slot drops to the ropes)
        (82.5, 47.80, 0, 0.95),     # T2 runs right
        (139.5, 47.80, 270, 0.95),  # top tier ends: drop down the shaft
        (151.5, 25.80, 180, 0.95),  # middle tier runs back left
        (126.5, 25.80, 90, 0.95),   # flip B: you fall UP, run left on the ceiling
        (60.5, 25.80, 270, 0.95),   # drop into the courtyard
    ],
}
def apply(name, signs):
    p = os.path.join(MAPS, name + '.json'); d = json.load(open(p))
    d['blocks'] = [b for b in d['blocks'] if b['type'] != 43]
    for x, y, a, post in signs:
        d['blocks'].append({'type': 43, 'x': x, 'y': y, 'w': 2.4, 'h': 1.7, 'speed': float(a), 'distance': post, 'colorHex': '', 'beat': ''})
    json.dump(d, open(p, 'w'))
    print(name, len(signs), 'signs')
if __name__ == '__main__':
    for n in (sys.argv[1:] or SIGNS.keys()):
        if os.path.exists(os.path.join(MAPS, n + '.json')): apply(n, SIGNS[n])
