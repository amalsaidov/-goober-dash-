# F1 backdrop decor — hand-placed per map (piece, x, y = bottom-centre on the floor behind the track, scale, depth).
# Pieces: Resources/Backgrounds/Kit/bgkit_atlas (from ~/goober-diag/bgkit/pieces):
#   buildings_0 pagoda · buildings_1 two-storey house · buildings_2 shop · buildings_3 temple hall · buildings_4 torii
#   props_0/1 stone lanterns · props_2 stone wall · props_3 red bridge · props_4 fence · props_5 cliff · props_6/7 rocks
#   trees_0/1/2 sakura · trees_3/5 bamboo · trees_4 pine
# Run: python3 Docs/handmaps/decor_maps.py  → writes the "decor" list into each map JSON (blocks untouched).
import json, os
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources')
D = lambda p, x, y, s=1.0, d=0.35: {'piece': p, 'x': x, 'y': y, 'scale': s, 'depth': d}

MAPS = {
 'Maps/pilgrimage.json': [
  # town (floor y 10)
  D('trees_4', -4, 10, .8, .4), D('buildings_1', 6, 10, .9, .35), D('trees_1', 12, 10, .8, .3), D('props_0', 16, 10, .45, .25),
  D('buildings_2', 22, 10, 1.0, .3), D('buildings_0', 30, 10, .8, .5), D('trees_0', 35, 10, .75, .35),
  D('buildings_1', 41, 10, .85, .3), D('props_1', 45, 10, .45, .25),
  # roofs (floor ~16.5) / cellar below (rocks, dark)
  D('trees_2', 50, 16.5, .8, .3), D('buildings_3', 58, 16.5, .8, .45), D('props_0', 66, 17, .45, .25),
  D('trees_1', 72, 16.5, .8, .35), D('buildings_2', 78, 16.5, .9, .3),
  D('props_6', 55, 4, .6, .3), D('props_7', 68, 4, .7, .25),
  # town again (floor 10)
  D('buildings_1', 86, 10, .85, .3), D('props_1', 92, 10, .45, .25),
  # bamboo heights (floor ~40)
  D('trees_3', 100, 40, .9, .3), D('trees_5', 106, 40, 1.0, .25), D('props_6', 112, 40, .6, .3), D('trees_3', 120, 40, .9, .35),
  D('trees_5', 127, 42, .9, .3), D('props_7', 134, 40, .6, .25), D('trees_3', 140, 40, .8, .3),
  D('trees_4', 150, 52, .8, .3), D('props_0', 158, 52, .45, .25),
  # cave tunnels (rocks / cliffs, darkened by the zone)
  D('props_5', 104, 14, .7, .3), D('props_6', 118, 14, .7, .25), D('props_5', 135, 14, .6, .3), D('props_7', 150, 14, .7, .25),
  D('props_6', 112, 26, .6, .3), D('props_5', 128, 26, .6, .35),
  # shrine (floor 14 → 20)
  D('buildings_4', 168, 14, .9, .25), D('trees_0', 174, 14, .7, .35), D('props_1', 179, 14, .45, .25),
  D('buildings_3', 185, 18, .9, .45), D('trees_2', 192, 20, .8, .3), D('buildings_0', 197, 20, .8, .5),
 ],
 'Maps/castle.json': [
  D('trees_4', -3, 10, .8, .35), D('buildings_1', 4, 10, .9, .3), D('props_0', 10, 10, .45, .25), D('buildings_0', 14, 10, .8, .5),
  # cellar tunnels (y 10 / 16 / 24)
  D('props_7', 22, 10.5, .7, .25), D('props_6', 40, 10, .6, .3), D('props_5', 58, 10, .6, .3), D('props_7', 75, 10, .7, .25),
  D('props_6', 34, 16, .5, .25), D('props_7', 52, 16, .6, .3),
  D('props_6', 30, 24, .6, .3), D('props_5', 55, 24, .55, .3), D('props_7', 72, 24, .6, .25),
  # cave (y 41)
  D('props_6', 34, 41, .6, .3), D('props_7', 50, 41, .6, .25), D('props_5', 66, 41, .55, .3), D('props_6', 80, 43, .6, .3),
  # roofs (floor 46)
  D('buildings_2', 92, 46, .8, .3), D('props_1', 98, 46, .45, .25), D('trees_1', 104, 46, .7, .3),
  D('buildings_0', 112, 46, .7, .5), D('props_0', 117, 46, .45, .25),
 ],
 'Maps/caverns.json': [
  # sakura surface (floor 64 / 68)
  D('trees_0', 6, 64, .7, .35), D('buildings_1', 14, 64, .85, .3), D('props_0', 22, 64, .45, .25), D('trees_2', 30, 64, .8, .3),
  D('buildings_4', 40, 64, .8, .3), D('trees_2', 72, 66, .7, .3), D('buildings_3', 92, 68, .85, .45), D('trees_0', 104, 68, .7, .35),
  D('props_1', 112, 68, .45, .25), D('buildings_1', 122, 68, .85, .3), D('trees_1', 136, 68, .8, .35),
  # ice hall (floors 33 / 45.5)
  D('trees_4', 14, 33, .8, .35), D('props_6', 26, 33, .6, .3), D('trees_4', 38, 33, .7, .3), D('props_5', 50, 33, .6, .3),
  D('props_7', 20, 45.5, .5, .25), D('trees_4', 44, 45.5, .6, .3),
  # crimson shaft
  D('props_1', 66, 34, .4, .2), D('props_0', 72, 45, .4, .2),
  # grotto (floor 31)
  D('trees_5', 88, 31, .9, .3), D('props_6', 98, 31, .6, .25), D('trees_3', 110, 31, .9, .35), D('props_5', 122, 31, .6, .3),
  D('trees_5', 132, 31, .9, .3),
  # mine tunnel
  D('props_5', 12, 6, .55, .3), D('props_7', 26, 6, .6, .25), D('props_6', 44, 5, .6, .3), D('props_7', 60, 9, .6, .25),
  D('props_5', 76, 7, .55, .3), D('props_6', 92, 9, .6, .3), D('props_7', 108, 12, .6, .25), D('props_5', 124, 12, .5, .3),
  D('props_6', 134, 17, .5, .3),
 ],
 'Levels/hub.json': [
  D('trees_4', -4, 0, .8, .4), D('buildings_1', 6, 0, .9, .35), D('trees_0', 14, 0, .8, .35), D('props_0', 20, 0, .45, .25),
  D('buildings_0', 27, 0, 1.0, .5), D('trees_1', 33, 0, .8, .3), D('buildings_2', 39, 0, .9, .3),
  D('buildings_4', 48, 0, .9, .3), D('props_1', 54, 0, .45, .25), D('trees_2', 60, 0, .8, .35),
  # P4: upper levels of the hub (climb shows something besides sky)
  D('trees_4', 2, 9, .9, .5), D('buildings_3', 17, 8, 1.0, .55), D('trees_2', 28, 16.75, .55, .25),
  D('buildings_0', 52, 8, 1.1, .55), D('props_1', 43, 22.5, .4, .2), D('trees_1', 48, 22.5, .55, .25),
 ],
 # P4 Lantern Tower (theme dawn): shrine town at sunrise
 'Levels/round2_tower.json': [
  # start yard (floor 0) + tall pagoda landmark beside the first shaft
  D('props_0', -3, 0, .45, .25), D('buildings_4', 2, 0, .9, .3), D('buildings_0', 7, 0, 1.4, .55), D('trees_0', 10, 0, .8, .35),
  D('props_1', 12.5, 0, .45, .25),
  # roof run (tops 28 / 30)
  D('trees_2', 30, 28, .7, .3), D('props_0', 38, 28, .45, .25), D('buildings_3', 48, 30, .8, .45), D('trees_1', 58, 30, .7, .3),
  D('props_1', 70, 30, .45, .25),
  # zipline drop: distant valley
  D('trees_4', 78, 9, .9, .45), D('buildings_0', 86, 9, 1.2, .55), D('props_5', 95, 8, .8, .4),
  # landing (top 14)
  D('props_0', 99, 14, .45, .25), D('trees_0', 106, 14, .75, .35),
  # rope swings over spikes: red bridge + bamboo below
  D('trees_3', 114, 3.6, .9, .3), D('props_3', 123, 3.6, 1.0, .3), D('trees_5', 131, 3.6, .9, .3), D('props_1', 141, 13.5, .45, .25),
  # crumble bridge: cliffs and pines in the gorge
  D('props_5', 152, 3, .7, .35), D('trees_4', 160, 4, .8, .4), D('props_6', 167, 3.5, .6, .3), D('trees_2', 172, 4, .7, .35),
  # finish terrace (top 38)
  D('props_1', 188, 38, .45, .25), D('buildings_3', 192, 38, .9, .45), D('buildings_4', 199, 38, .8, .3), D('trees_0', 203, 38, .7, .35),
 ],
 # P4 final crater arena (theme oni)
 'Levels/final_arena.json': [
  D('props_5', 3, 0, .8, .3), D('props_7', 10, 0, .6, .25), D('props_6', 21, 0, .6, .25), D('props_5', 27, 0, .8, .3),
  D('trees_4', 4, 11, .8, .45), D('trees_4', 26, 11, .8, .45), D('buildings_3', 15, 12, 1.0, .55),
  D('props_0', 7, 15, .4, .25), D('props_1', 23, 15, .4, .25), D('buildings_4', 15, 21, .7, .3),
 ],
}
for f, dec in MAPS.items():
    p = os.path.join(R, f); d = json.load(open(p)); d['decor'] = dec
    json.dump(d, open(p, 'w')); print(f, len(dec))
