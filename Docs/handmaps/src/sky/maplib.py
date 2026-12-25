# MAPS2 shared map-building kit (reused from ~/goober-diag/design/flagship/flagship_hanami.py).
# BlockType ids = the REAL enum on branch content-v2 (Assets/Scripts/LevelEditor/LevelData.cs, 0..42).
# Placeholders (not in the game yet) start at 43 and every placeholder block also carries "typeName" so the builder
# can remap them if it assigns other ids (JsonUtility ignores the extra field). Specs: <map>/missing_objects.md.
import json, math

(GROUND, PLAT, MOVH, MOVV, BOUNCE, SPEED, WALL, KILL, CP, FIN, ROPE, SAW, WIND, CRUMBLE, COIN, ZIP, SHIELD, BOOST, FLOOD,
 GATE, BARRIER, SEESAW, WINDMILL, PUSHER, CRUSHER, SAWARM, SAWRAIL, BLINK, STEPPLAT, CRATE, PENDULUM, WINGGATE, WINGPILLAR,
 LAVA, ONI, CROWN, GRAVFLIP, FIREWORKS, TRAPDOOR, BUMPER, WHEEL, SPINBLOCK, CONVEYOR) = range(43)
# ── placeholders (MAPS2) ──
ARROWSIGN, GEYSER, ICESLIDE, FAN = 43, 44, 45, 46
PLACEHOLDER = {ARROWSIGN: 'ArrowSign', GEYSER: 'Geyser', ICESLIDE: 'IceSlide', FAN: 'Fan'}

BEAT = 60.0 / 104.0      # real seconds per beat (time estimates)
BL = 0.6                 # beat-seconds per beat (Beat.LEN: periods/phases in the JSON are in beat-seconds)
SLAB = 1.4
ARROW_DEG = {'right': 0, 'up-right': 45, 'up': 90, 'up-left': 135, 'left': 180, 'down-left': 225, 'down': 270, 'down-right': 315}


class Map:
    def __init__(s, name, W, H):
        s.name, s.W, s.H = name, W, H
        s.blocks, s.decor, s.zones = [], [], []
        s.TAGS = {}              # block index -> (section, tag)   (checker only, not exported)
        s.section = ''
        s.specials = []          # dict(kind, a, b, t, path, tag, sec): special moves (ropes, geysers, rides, wind)
        s.virtual = []           # dict(name, x0, x1, y, sec): jump-off spots on moving things (gondola at the far station…)
        s.forks, s.cpts, s.secl, s.forkl = [], [], [], []
        s.start_probe = []       # [(x, y, dir, mode)] where the leader leaves the trapdoor
        s.meta = {}

    # ── primitives ──
    def B(s, t, x0, x1, y0, y1, speed=2.0, distance=3.2, color="", beat="", tag=""):
        b = dict(type=t, x=round((x0 + x1) / 2, 3), y=round((y0 + y1) / 2, 3), w=round(x1 - x0, 3), h=round(y1 - y0, 3),
                 speed=round(speed, 4), distance=round(distance, 4), colorHex=color, beat=beat)
        if t in PLACEHOLDER: b['typeName'] = PLACEHOLDER[t]
        s.blocks.append(b)
        s.TAGS[len(s.blocks) - 1] = (s.section, tag)
        return len(s.blocks) - 1

    def C(s, t, cx, cy, w, h, speed, distance, color="", beat="", tag=""):
        return s.B(t, cx - w / 2, cx + w / 2, cy - h / 2, cy + h / 2, speed, distance, color, beat, tag)

    def ground(s, x0, x1, top, bot=None, tag=""): return s.B(GROUND, x0, x1, top - SLAB if bot is None else bot, top, tag=tag)
    def plat(s, x0, x1, top, tag=""): return s.B(PLAT, x0, x1, top - 0.5, top, tag=tag)
    def wall(s, x0, x1, y0, y1, tag=""): return s.B(GROUND, x0, x1, y0, y1, tag=tag)
    def cp(s, x, top, h=5.0): s.B(CP, x - 0.2, x + 0.2, top, top + h)
    def crate(s, x, top, tag=""): return s.B(CRATE, x - 0.7, x + 0.7, top, top + 1.3, tag=tag)
    def spikes(s, x0, x1, top): s.B(KILL, x0, x1, top, top + 0.6)
    def crumble(s, x0, x1, top, tag=""): return s.B(CRUMBLE, x0, x1, top - 0.5, top, tag=tag)
    def rope(s, x, anchor, length, tag=""): return s.B(ROPE, x - 0.15, x + 0.15, anchor - length, anchor, tag=tag)
    def windmill(s, x, y, r, beats=8, arms=3, color="", tag=""):
        return s.C(WINDMILL, x, y, 2 * r, 0.45, 2 * math.pi / (beats * BL), arms, color=color, tag=tag)
    def saw_arm(s, x, y, r, beats=4, blades=2, tag=""):
        return s.C(SAWARM, x, y, 2 * r, 1.0, 2 * math.pi / (beats * BL), blades, tag=tag)
    def pendulum(s, px, pivot_y, L, beats=8, phase=0.0, logw=2.6, color="", tag=""):
        return s.B(PENDULUM, px - logw / 2, px + logw / 2, pivot_y - L, pivot_y, speed=beats * BL, distance=phase, color=color, tag=tag)
    def spin(s, cx, top, side=2.4, dirn=1, tag=""):      # SpinBlock: speed sign = turn direction (snaps +90° each beat)
        return s.B(SPINBLOCK, cx - side / 2, cx + side / 2, top - side, top, speed=dirn, distance=0, tag=tag)
    def bumper(s, cx, cy, d=1.8, color="", tag=""): return s.C(BUMPER, cx, cy, d, d, 2.0, 0, color=color, tag=tag)
    def belt(s, x0, x1, top, v, tag=""): return s.B(CONVEYOR, x0, x1, top - 0.6, top, speed=v, distance=0, tag=tag)
    def bounce(s, cx, top, w=2.2, color="", tag=""): return s.B(BOUNCE, cx - w / 2, cx + w / 2, top - 0.3, top, color=color, tag=tag)
    def crusher(s, cx, floor, top, w=2.4, beats=4, phase_beats=0.0, tag=""):
        # vertical column floor..top, housing at the top, slams DOWN (speed < 0) every `beats`; existing BlockType 24
        return s.B(CRUSHER, cx - w / 2, cx + w / 2, floor, top, speed=-beats * BL, distance=phase_beats * BL, tag=tag)
    def wheel(s, cx, cy, r, beats=24, cabins=4, color="", tag=""):   # Ferris wheel (40): speed = beat-seconds per turn
        return s.C(WHEEL, cx, cy, 2 * r, 3.2, beats * BL, cabins, color=color, tag=tag)
    def lava(s, x0, x1, y0, top, water=False, tag='lava'):
        return s.B(LAVA, x0, x1, y0, top, color="water" if water else "", tag=tag)
    def sign(s, x, floor, direction, kind='', size=2.6, tag='sign'):
        # ArrowSign placeholder: board on a post standing on `floor`; block = board area (bottom = floor).
        # distance = arrow angle (deg, 0 = right, 90 = up), beat = direction word, speed = 0 plain / 1 RISKY / 2 SAFE
        k = {'': 0, 'risky': 1, 'safe': 2}[kind]
        return s.B(ARROWSIGN, x - size / 2, x + size / 2, floor, floor + size + 0.9, speed=k, distance=ARROW_DEG[direction],
                   beat=direction, tag=tag)
    def D(s, p, x, y, sc=1.0, d=0.35): s.decor.append(dict(piece=p, x=x, y=y, scale=sc, depth=d))
    def zone(s, theme, x0, y0, x1, y1): s.zones.append(dict(theme=theme, x0=x0, y0=y0, x1=x1, y1=y1))

    # ── checker metadata ──
    def special(s, kind, a, b, t, path=None, tag=None):
        s.specials.append(dict(kind=kind, a=a, b=b, t=t, path=path, tag=tag or kind, sec=s.section))
    def virt(s, name, x0, x1, y):
        s.virtual.append(dict(name=name, x0=x0, x1=x1, y=y, sec=s.section))

    def level(s, **kw):
        L = dict(version=1, name=s.name, author="Built-in")
        L.update(kw)
        L.update(blocks=s.blocks, zones=s.zones, decor=s.decor)
        return L

    def save(s, path, **kw):
        json.dump(s.level(**kw), open(path, 'w'), indent=None)
