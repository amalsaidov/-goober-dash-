using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The kinds of block the level editor can place. Each maps 1:1 to a spawn
/// routine in <see cref="RuntimeLevelBuilder"/> (which mirrors the hand-authored
/// helpers in SceneSetup.cs — Gnd/Plt/Mov/Spd/Bnc/Wll/Kz/CP/Fin).
/// New values must be ADDED AT THE END so old saved levels keep their indices.
/// </summary>
public enum BlockType
{
    Ground = 0,       // solid ground (Gnd)
    Platform = 1,     // solid floating platform (Plt)
    MovingH = 2,      // horizontally moving platform (Mov, vertical=false)
    MovingV = 3,      // vertically moving platform (Mov, vertical=true)
    Bounce = 4,       // bounce pad, launches player up (Bnc)
    Speed = 5,        // speed boost pad (Spd)
    Wall = 6,         // wall-jump surface (Wll)
    Kill = 7,         // kill zone / hazard, respawns player (Kz)
    Checkpoint = 8,   // checkpoint (CP)
    Finish = 9,       // finish line (Fin)
    Rope = 10,        // swing rope: anchor at top centre, h = rope length (Rop)
    Saw = 11,         // spinning saw blade, sweeps horizontally +-distance at speed (kills)
    Wind = 12,        // updraft column (w x h): lifts the player, refills the air jump; speed = lift (>=5, else 13)
    Crumble = 13,     // platform that cracks ~0.55 s after being stood on, comes back after ~2.6 s
    Coin = 14,        // sakura coin pickup (+1 profile coin)
    Zipline = 15,     // cable over the block's diagonal: high end top-left → low end bottom-right (speed < 0: mirrored)
    Shield = 16,      // power-up orb: absorbs one spike/saw hit
    Boost = 17,       // power-up orb: 2.5 s of extra run speed
    Flood = 18,       // rising water/lava over the block area (speed = rise u/s; distance >= 1: lava, else water)
    Gate = 19,        // M7 start-zone gate: holds the pen during GET READY 3-2-1, lifts on GO (StartGate)
    Barrier = 20,     // M10 boom on the floor (block = boom: x0..x1 at floor y0); snaps up every `distance` s, flings riders toward the free end (speed < 0: pivot on the right)
    Seesaw = 21,      // M11 tilting plank on a fulcrum (block = plank); a hard landing on one end catapults the other end
    Windmill = 22,    // M12 turning arms (centre = hub, w = diameter, h = arm thickness, speed = rad/s (+ CCW), distance = arm count 2..4)
    Pusher = 23,      // M13 piston (block = stroke envelope, long side = axis; speed sign = direction (+ right/up), |speed| = period s, distance = phase s)
    Crusher = 24,     // M15c stone press slamming through the block column (long side = axis; speed sign = direction (+ right/up), |speed| = period s, distance = phase s); caught = respawn
    SawArm = 25,      // M15c saw blades on a rotating arm (centre = hub, w = diameter, speed = rad/s (+ CCW), distance = blades 1..3)
    SawRail = 26,     // M15c saw riding a rail (block = rail, long side = axis, |speed| = period s, distance = phase s); beat "stepN" = U70 steps N tiles, one per beat
    Blink = 27,       // U70 blink platform: solid on alternating bars (distance = group 0/1, speed = bars per state, default 1), 1-beat flicker warning
    StepPlat = 28,    // U70 step platform: moves one tile per beat (block = platform at its start; speed = tiles, sign = direction (+ right/up); distance = tile length (default 1); beat "v" = vertical)
    Crate = 29,       // CV2 wooden crate on the floor: solid, jump it; a dash or the boulder smashes it
    Pendulum = 30,    // CV2 swinging log (block = pivot at top-centre down to the log: h = rope length, w = log length; speed = period s, distance = phase 0..1); a hit bats you away (no death)
    WingGate = 31,    // CV2 wing gate: block = flight zone x0..x1 (take-off arch at x0, landing arch at x1), y0 = floor top, y1 = ceiling; inside you fly, jump = flap
    WingPillar = 32,  // CV2 lantern pillar inside a wing gate: block = the OPEN gap (pillar above and below it); touching it knocks you out of the flight
    Lava = 33,        // CV2 lava pool: block = pit area, its top = the lava surface; touching it = back to the checkpoint
    Oni = 34,         // CV2 oni guardian «freeze while it looks»: block = watched floor x0..x1 (y0 = floor), mask hangs at y1; moving while the eyes are open = back to the checkpoint
    Crown = 35,       // CV2 crown pedestal: block = pedestal (top centre = where the crown waits); speed = order (1 = first crown); any crown on a map = hold-the-crown round (timer, top half by crown seconds)
    GravFlip = 36,    // CV2 gravity flip: block = x0..x1 over an abyss, y0 = floor top (up-pad at x0), y1 = the ceiling's underside (down-pad at x1)
    Fireworks = 37,   // CV2 fireworks square: block = x0..x1 floor stretch (y0 = floor top), y1 = the lantern string; a ring marks where a shell lands, the blast throws you; speed = seed
    Trapdoor = 38,    // T60 N1 start balcony floor: solid through GET READY 3-2-1, drops away on GO
    Bumper = 39,      // T60 N9 taiko bumper: w = diameter; touch = flung ~6 u away from its centre
    Wheel = 40,       // T60 N2 lantern Ferris wheel: centre = hub, w = diameter, speed = s per turn (+ CCW), distance = cabins
    SpinBlock = 41,   // T60 N3 solid box that snaps +90 deg every beat (speed sign = turn direction)
    Conveyor = 42,    // T60 belt floor: speed = u/s carried (+ right / - left)
    Sign = 43,        // KRIS 09:26 way-sign (decor): x,y = board centre, w×h = board, speed = arrow angle deg (0 → 90 ↑ 180 ← 270 ↓), distance = post length (0 = none)
    Geyser = 44,      // KRIS 09:27 (3) Oni Forge lava geyser: block = jet column (x ± w/2, y0 = base on the lava, y1 = jet top), speed = cycle beat-s (2.4 = 4 beats), distance = phase beat-s; colorHex "steam" = T61 onsen launcher (lifts, never kills)
    IceSlide = 45,    // T61 onsen ice luge slab (solid): speed = constant downhill push u/s while standing on it (+ right / - left)
    Fan = 46,         // T61 snow blower wind zone (block = zone, y0 = floor): speed = sideways push u/s, distance = phase beat-s, beat = on/off per beat ("xx..")
    SnapMill = 47,    // T52 N4 lantern carousel: centre = hub, w = diameter (tray slots at the 4 arm tips), speed = beats per +90° snap (sign = turn direction, - = clockwise)
    RotorBar = 48,    // T52 N5 solid beam turning round its centre: w x h = beam, speed = beats per turn (sign = direction), distance 1 = spikes on one face
    TiltBlock = 49,   // T52 N6 solid plank rocking ±distance deg (default 30, >= 180 = full turns): speed = beats per cycle (sign = start side)
    OneWay = 50,      // T52 N7 thin plank you jump up through from below and stand on
    GiantBell = 51,   // T6 giant temple bell on a gantry: block = pivot (top centre) down to the bell bottom (h), w = bell width; speed = s per swing (default 8 beats), distance = phase 0..1; bats you along its swing (no death)
    GiantMallet = 52, // T6 giant mochi-mallet press: block = column (x = centre, y0 = floor top, y1 = gantry beam), w = head width; speed = beats per slam (default 4), distance = phase beats; squash = spat sideways, slam shockwave throws neighbours (no death)
    Dummy = 53,       // KRIS 15:4x RING training dummy: x = its mark, y0 = floor top; speed = 0 roly-poly / 1 light (slides, floor ruler `distance` u) / 2 heavy (kb x0.25)
    Pedestal = 54,    // KRIS 15:4x RING armory pedestal: x, y = the floating item; speed = weapon class 0 stick / 1 fan / 2 hammer / 3 throw (-1 random); distance = respawn s (default 1)
    Plate = 55,       // KRIS 14:3x exhibit plate (decor): x, y = board centre, w x h = board; beat = "EN title|EN text|RU title|RU text"
    KillBlock = 56,   // KRIS 18:5x (b) composable hazard part: block w x h at rest (x,y), speed = period beat-s, distance = phase beat-s; beat = "spk=LRTB;mv=dx,dy;at=0,0.6;dn;hd;up;tl;tw;ease=smooth" (KillBlock.cs)
    LaserBeam = 57,   // ORCH 12-29 10:0x (f) composable laser: long side of w x h = beam (spinner: centre = hub, w = diameter), speed = period beat-s (- = clockwise), distance = phase; beat = "pat=xx..;mv=dx,dy;rot=1;arms=N;warn;emit=0;col=RRGGBB" (LaserBeam.cs)
    FlowField = 58    // ORCH 12-29 10:0x (g) flow field: x,y = path origin, w = band width, speed = carry u/s; beat = "p=x,y x,y ...;name=" (FlowField.cs)
}

/// <summary>
/// One placed block. Plain serializable struct-like class so Unity's
/// <c>JsonUtility</c> can round-trip it. w/h are the block's world size; for
/// point-like blocks (checkpoint, finish) h is the height and w the width.
/// </summary>
[Serializable]
public class BlockData
{
    public int type;        // (BlockType) stored as int for forward-compat
    public float x, y;      // world centre
    public float w = 2f;    // width  (world units)
    public float h = 1f;    // height (world units)
    public float speed = 2f;      // moving platforms: oscillation speed
    public float distance = 3.2f; // moving platforms: travel distance
    public string colorHex = "";  // optional override "RRGGBB"; empty = default per type
    public string beat = "";      // U68: beat pattern for barrier/pusher/crusher ("x...x.x.", 1 char = 1 beat); empty = speed/period

    public BlockType Type
    {
        get => (BlockType)type;
        set => type = (int)value;
    }

    public BlockData() { }

    public BlockData(BlockType t, float x, float y, float w, float h)
    {
        type = (int)t; this.x = x; this.y = y; this.w = w; this.h = h;
    }

    public Vector3 Pos => new Vector3(x, y, 0f);
    public Vector3 Size => new Vector3(w, h, 1f);
}

/// <summary>
/// A complete, serializable custom level. Saved as JSON to
/// <c>Application.persistentDataPath/GooberLevels/*.json</c> and shareable as a
/// single base64 string via <see cref="LevelIO"/>.
/// </summary>
[Serializable]
public class LevelData
{
    public const int CURRENT_VERSION = 1;

    public int version = CURRENT_VERSION;
    public string name = "Untitled";
    public string author = "";
    public float startX = -12f;   // where players spawn
    public float startY = -2f;
    public float parSeconds = 0f;  // hand maps: fastest-bot time ×1.15 (BotSim); 0 = unknown → estimate
    public float startSpan = 0f;   // CV2: how far (u) around the start the line-up may spread (0 = default 8, gate maps 32)
    public string theme = "";      // backdrop mood: night / sunset / dawn / mist / oni (empty = night)
    public List<BlockData> blocks = new List<BlockData>();
    public List<ZoneData> zones = new List<ZoneData>();   // locations along the route (backdrop / tileset per zone)
    public List<DecorData> decor = new List<DecorData>(); // hand-placed backdrop pieces (Backgrounds/Kit atlas), behind the track

    public Vector3 StartPos => new Vector3(startX, startY, 0f);

    public LevelData Clone()
    {
        // JSON round-trip = deep copy, no shared references.
        return JsonUtility.FromJson<LevelData>(JsonUtility.ToJson(this));
    }

    /// <summary>True if the level has at least a start and a finish — the
    /// minimum to be playable.</summary>
    public bool IsPlayable(out string reason)
    {
        bool hasFinish = false;
        foreach (var b in blocks)
            if (b.Type == BlockType.Finish) { hasFinish = true; break; }

        if (blocks.Count == 0) { reason = "Level is empty"; return false; }
        if (!hasFinish) { reason = "No finish line placed"; return false; }
        reason = "";
        return true;
    }
}


/// One hand-placed backdrop piece. x/y = world spot of its bottom-centre (stand it on the floor behind the track),
/// scale = size, depth 0..1 = parallax (0 = moves with the track, 0.5 = half speed, further away + dimmer).
[Serializable]
public class DecorData
{
    public string piece = "";
    public float x, y, scale = 1f, depth = 0.35f;
}

/// One location of a level: the area it covers and its look ("town", "bamboo", "cave", "roofs", "shrine", …).
[Serializable]
public class ZoneData
{
    public string theme = "town";
    public float x0, y0, x1, y1;
}
