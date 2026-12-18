using System.Collections.Generic;
using UnityEngine;

/// Builds long parkour courses from a PLAN of moves, e.g. "R:pits,stairs,spikes | T | L:pillars | W | R:sprint".
///   R / L  = run right / left through challenge segments
///   T      = zig-zag tower UP (switchback: the next run goes back over everything below)
///   W      = zig-zag well DOWN (only into fresh space past the course edge)
///   F:top / end = finish placement
/// Every jump stays inside the racer's jump budget (single ≈ 2.7 up / 5 across, double ≈ 4.8 up)
/// and NavGraph + the BotSim test-stand verify the whole route. Deterministic per seed.
public static class MapGen
{
    public enum Diff { Easy, Normal, Hard, Insane }

    class Ctx
    {
        public LevelData L; public System.Random rng; public Diff d;
        public float x, y; public int dir = 1;      // cursor = front edge (in dir) + top of last surface
        public float minX = 1e9f, maxX = -1e9f, minY = 1e9f, maxY = -1e9f;
        public int sinceCp;
        public float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        public int I(int a, int b) => rng.Next(a, b + 1);
        public int D => (int)d;
    }

    public static LevelData Generate(string name, int seed, Diff d, string plan, string theme)
    {
        var c = new Ctx { L = new LevelData { name = name, author = "Built-in", theme = theme }, rng = new System.Random(seed), d = d };
        c.L.startX = -12f; c.L.startY = -2f;
        c.y = -2.5f;
        Ground(c, -16f, -2f, c.y); c.x = -2f; c.dir = 1;

        foreach (var raw in plan.Split('|'))
        {
            var step = raw.Trim(); if (step.Length == 0) continue;
            var head = step.Split(':')[0].Trim();
            var body = step.Contains(":") ? step.Substring(step.IndexOf(':') + 1) : "";
            switch (head)
            {
                case "R": case "L":
                {
                    int nd = head == "R" ? 1 : -1;
                    if (nd != c.dir) c.dir = nd;
                    foreach (var segName in body.Split(','))
                    {
                        var sn = segName.Trim(); if (sn.Length == 0) continue;
                        Segment(c, sn);
                        Breather(c);
                    }
                    break;
                }
                case "T": Tower(c, body.Trim() == "" ? 0f : float.Parse(body, System.Globalization.CultureInfo.InvariantCulture)); break;
                case "W": Well(c, body.Trim() == "" ? 0f : float.Parse(body, System.Globalization.CultureInfo.InvariantCulture)); break;
            }
        }
        // finish pad
        float fx0 = c.x + c.dir * c.R(2f, 3f);
        Ground(c, Mathf.Min(fx0, fx0 + c.dir * 12f), Mathf.Max(fx0, fx0 + c.dir * 12f), c.y);
        Add(c, BlockType.Finish, fx0 + c.dir * 8f, c.y + 3f, 0.5f, 6f);
        // one kill floor under the whole course: falls from upper layers land on lower ones (setback, not death)
        Add(c, BlockType.Kill, (c.minX + c.maxX) / 2f, c.minY - 9f, c.maxX - c.minX + 40f, 4f);
        return c.L;
    }

    /// Rough "decent run" time in seconds (used for the round timer), from path length.
    public static float EstimateSeconds(LevelData L)
    {
        float len = 0f; BlockData prev = null;
        foreach (var b in L.blocks)
        {
            if ((b.Type != BlockType.Ground && b.Type != BlockType.Platform) || b.w < 0.6f) continue;
            if (prev != null) len += Mathf.Abs(b.x - prev.x) + Mathf.Abs(b.y - prev.y) * 1.5f;
            prev = b;
        }
        return len / 3.2f;
    }

    static float Gap(Ctx c) => new[] { 3.0f, 3.6f, 4.1f, 4.3f }[c.D];
    static float PlatW(Ctx c) => new[] { 3.2f, 2.5f, 1.9f, 1.6f }[c.D];

    // ── horizontal segments (all respect c.dir) ─────────────────────────
    static void Segment(Ctx c, string sn)
    {
        switch (sn)
        {
            case "pits":    PitRun(c); break;
            case "stairs":  StairsUp(c); break;
            case "climb":   DoubleClimb(c); break;
            case "down":    StairsDown(c); break;
            case "spikes":  SpikeRun(c); break;
            case "pillars": Pillars(c); break;
            case "sprint":  SpeedSprint(c); break;
            case "bounce":  BounceLedge(c); break;
            case "mover":   MovingCross(c); break;
            case "rope":    RopeGaps(c); break;
            case "ninja":   Chimney(c); break;
            case "diag":    DiagUp(c); break;
            case "diagdown":DiagDown(c); break;
            case "roofs":   Roofs(c); break;
        }
    }

    // place a surface of width w after a gap, in the run direction; returns its centre x
    static float Next(Ctx c, float gap, float w, float top, bool platform)
    {
        float a = c.x + c.dir * gap, b = a + c.dir * w;
        float x0 = Mathf.Min(a, b), x1 = Mathf.Max(a, b);
        if (platform) Platform(c, x0, x1, top); else Ground(c, x0, x1, top);
        c.x = b; c.y = top;
        return (x0 + x1) / 2f;
    }

    static void Breather(Ctx c)
    {
        float land = c.d >= Diff.Hard ? c.R(3f, 4.5f) : c.R(4f, 6f);
        float cx = Next(c, c.R(1.5f, Gap(c) * 0.7f), land, c.y, false);
        if (++c.sinceCp >= (c.d >= Diff.Hard ? 3 : 2)) { Add(c, BlockType.Checkpoint, cx, c.y + 3f, 0.4f, 6f); c.sinceCp = 0; }
    }

    static void PitRun(Ctx c)
    {
        int n = c.I(3, 4 + c.D);
        for (int i = 0; i < n; i++)
            Next(c, c.R(Gap(c) * 0.55f, Gap(c)), c.R(PlatW(c), PlatW(c) + 3f), c.y + c.R(-0.8f, 0.8f), false);
    }

    /// Wide gaps with a swing rope over each. A strong double-jump still clears them (bots do that),
    /// but grabbing the rope and letting go at the top of the swing is faster and higher.
    static void RopeGaps(Ctx c)
    {
        int n = c.I(2, 3 + (c.D >= 2 ? 1 : 0));
        for (int i = 0; i < n; i++)
        {
            float gap = c.R(5.0f, 5.6f), mid = c.x + c.dir * gap / 2f;
            Add(c, BlockType.Rope, mid, c.y + 6.2f - 2.25f, 0.3f, 4.5f);   // anchor 6.2 above, tip 1.7 above the ledge
            Next(c, gap, c.R(2.6f, 3.6f), c.y + c.R(-0.4f, 0.6f), false);
        }
    }

    /// "Ninja well": walk in under the near wall, then wall-jump between two tall walls and leave
    /// over the lower (far) one onto a ledge at its top. No other way up.
    static void Chimney(Ctx c)
    {
        float H = 8.5f + c.D * 1.3f, G = 3.0f, ww = 0.55f;
        float a = c.x + c.dir * 1.2f;
        float far0 = a + c.dir * (1.6f + ww + G);                    // inner face of the far wall
        Ground(c, Mathf.Min(a, far0), Mathf.Max(a, far0), c.y);   // chimney floor (up to the far wall's inner face)
        float nearC = a + c.dir * (1.6f + ww / 2f), farC = far0 + c.dir * ww / 2f;
        float y0 = c.y;
        Add(c, BlockType.Wall, nearC, y0 + 2.1f + (H + 5f - 2.1f) / 2f, ww, H + 5f - 2.1f);   // near wall: open at the bottom to walk in, well above the exit so nobody lands on it
        Add(c, BlockType.Wall, farC,  y0 + (H - 1f) / 2f, ww, H + 1f);                          // far wall: from below the floor up
        float e0 = far0 + c.dir * ww, e1 = e0 + c.dir * c.R(3.5f, 5f);
        Ground(c, Mathf.Min(e0, e1), Mathf.Max(e0, e1), y0 + H);   // exit ledge flush with the far wall top
        c.x = e1; c.y = y0 + H;
    }

    /// Long diagonal staircase up (the route climbs at ~40°).
    static void DiagUp(Ctx c)
    {
        int n = c.I(7, 9 + c.D);
        for (int i = 0; i < n; i++)
            Next(c, c.R(1.4f, Gap(c) * 0.75f), c.R(Mathf.Max(1.8f, PlatW(c)), PlatW(c) + 1.2f), c.y + c.R(1.4f, 2.0f), true);
    }

    /// Diagonal staircase down — falls are short, the run is fast.
    static void DiagDown(Ctx c)
    {
        int n = c.I(6, 8);
        for (int i = 0; i < n; i++)
            Next(c, c.R(1.8f, Gap(c)), c.R(2.2f, 3.4f), c.y - c.R(1.2f, 2.2f), false);
    }

    /// Rooftops: chunky buildings of different heights with gaps between them.
    static void Roofs(Ctx c)
    {
        int n = c.I(4, 6);
        for (int i = 0; i < n; i++)
        {
            float top = c.y + c.R(-1.6f, 1.8f);
            float gap = c.R(2.0f, Gap(c));
            float w = c.R(3.5f, 6.5f);
            float a = c.x + c.dir * gap, b = a + c.dir * w;
            float x0 = Mathf.Min(a, b), x1 = Mathf.Max(a, b);
            Add(c, BlockType.Ground, (x0 + x1) / 2f, top - 3.5f, x1 - x0, 7f);   // a whole building, not a slab
            c.x = b; c.y = top;
        }
    }

    /// Several locations in a row. Each zone = (theme, plan); the zone's area is recorded for its backdrop/tiles.
    public static LevelData GenerateZones(string name, int seed, Diff d, (string theme, string plan)[] zones)
    {
        var c = new Ctx { L = new LevelData { name = name, author = "Built-in", theme = zones[0].theme }, rng = new System.Random(seed), d = d };
        c.L.startX = -12f; c.L.startY = -2f;
        c.y = -2.5f;
        Ground(c, -16f, -2f, c.y); c.x = -2f; c.dir = 1;
        foreach (var z in zones)
        {
            int first = c.L.blocks.Count;
            RunPlan(c, z.plan);
            float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
            for (int i = first; i < c.L.blocks.Count; i++)
            {
                var b = c.L.blocks[i];
                if (b.Type != BlockType.Ground && b.Type != BlockType.Platform && b.Type != BlockType.Wall) continue;
                x0 = Mathf.Min(x0, b.x - b.w / 2f); x1 = Mathf.Max(x1, b.x + b.w / 2f);
                y0 = Mathf.Min(y0, b.y - b.h / 2f); y1 = Mathf.Max(y1, b.y + b.h / 2f);
            }
            if (x1 > x0) c.L.zones.Add(new ZoneData { theme = z.theme, x0 = x0 - 2f, y0 = y0 - 2f, x1 = x1 + 2f, y1 = y1 + 6f });
        }
        float fx0 = c.x + c.dir * c.R(2f, 3f);
        Ground(c, Mathf.Min(fx0, fx0 + c.dir * 12f), Mathf.Max(fx0, fx0 + c.dir * 12f), c.y);
        Add(c, BlockType.Finish, fx0 + c.dir * 8f, c.y + 3f, 0.5f, 6f);
        Add(c, BlockType.Kill, (c.minX + c.maxX) / 2f, c.minY - 9f, c.maxX - c.minX + 40f, 4f);
        return c.L;
    }

    static void RunPlan(Ctx c, string plan)
    {
        foreach (var raw in plan.Split('|'))
        {
            var step = raw.Trim(); if (step.Length == 0) continue;
            var head = step.Split(':')[0].Trim();
            var body = step.Contains(":") ? step.Substring(step.IndexOf(':') + 1) : "";
            switch (head)
            {
                case "R": case "L":
                    c.dir = head == "R" ? 1 : -1;
                    foreach (var segName in body.Split(','))
                    {
                        var sn = segName.Trim(); if (sn.Length == 0) continue;
                        Segment(c, sn); Breather(c);
                    }
                    break;
                case "T": Tower(c, body.Trim() == "" ? 0f : float.Parse(body, System.Globalization.CultureInfo.InvariantCulture)); break;
                case "W": Well(c, body.Trim() == "" ? 0f : float.Parse(body, System.Globalization.CultureInfo.InvariantCulture)); break;
            }
        }
    }

    public static List<(string name, int seed, Diff d, (string theme, string plan)[] zones)> ZoneCandidates() => new List<(string, int, Diff, (string, string)[])>
    {
        ("A Night Market to Shrine", 8101, Diff.Normal, new[] {
            ("town",   "R:pits,spikes,rope"), ("bamboo", "R:diag,pillars"), ("cave", "R:ninja,spikes,pits"), ("roofs", "L:roofs,rope,roofs"), ("shrine", "L:diag,spikes") }),
        ("B Bamboo Ascent",          8202, Diff.Normal, new[] {
            ("bamboo", "R:diag,pits"), ("bamboo", "T"), ("cave", "L:spikes,ninja,pits"), ("shrine", "L:diag,pillars,rope") }),
        ("C Rooftop Chase",          8303, Diff.Hard, new[] {
            ("town",   "R:sprint,pits"), ("roofs", "R:roofs,rope,roofs,roofs"), ("roofs", "R:diag"), ("cave", "W"), ("town", "R:pits,spikes,roofs") }),
        ("D Mountain Pilgrimage",    8404, Diff.Hard, new[] {
            ("town",   "R:pits,rope"), ("bamboo", "R:diag,spikes"), ("cave", "T"), ("shrine", "L:diag,pillars"), ("shrine", "T"), ("roofs", "R:roofs,diagdown") }),
        ("E Lantern Caves",          8505, Diff.Normal, new[] {
            ("town",   "R:pits,stairs"), ("cave", "W"), ("cave", "R:spikes,ninja,pits,rope"), ("bamboo", "R:diag,pits"), ("shrine", "R:roofs,spikes") }),
    };

    static void StairsUp(Ctx c)
    {
        int n = c.I(4, 5 + c.D);
        for (int i = 0; i < n; i++)
            Next(c, c.R(1.4f, Gap(c) * 0.8f), c.R(PlatW(c), PlatW(c) + 1.5f), c.y + c.R(1.0f, c.d == Diff.Easy ? 1.8f : 2.2f), true);
    }

    static void DoubleClimb(Ctx c)
    {
        int n = c.I(2, 2 + c.D);
        for (int i = 0; i < n; i++)
            Next(c, c.R(1.2f, 2.4f), c.R(Mathf.Max(1.9f, PlatW(c)), Mathf.Max(1.9f, PlatW(c)) + 1f), c.y + c.R(3.0f, 3.6f), true);
    }

    static void StairsDown(Ctx c)
    {
        int n = c.I(3, 4 + c.D);
        for (int i = 0; i < n; i++)
            Next(c, c.R(1.8f, Gap(c)), c.R(PlatW(c), PlatW(c) + 1.5f), c.y - c.R(1.5f, 3.0f), true);
    }

    static void SpikeRun(Ctx c)
    {
        float len = c.R(16f, 24f + c.D * 4f);
        float mid = Next(c, c.R(1.5f, Gap(c) * 0.6f), len, c.y, false);
        float x0 = mid - len / 2f;
        int spikes = Mathf.Max(1, Mathf.Min(c.I(2, 3 + c.D), Mathf.FloorToInt((len - 5f) / 5f)));
        float span = (len - 5f) / spikes;
        for (int i = 0; i < spikes; i++)
        {
            float sw = c.R(1.0f, c.d >= Diff.Hard ? 2.2f : 1.6f);
            float sx = x0 + 3f + i * span + c.R(0f, Mathf.Max(0.1f, span - sw - 2f)) + sw / 2f;
            Add(c, BlockType.Kill, sx, c.y + 0.3f, sw, 0.6f);
        }
    }

    static void Pillars(Ctx c)
    {
        int n = c.I(4, 5 + c.D * 2);
        float w = Mathf.Max(1.5f, PlatW(c) - 0.3f);
        for (int i = 0; i < n; i++)
            Next(c, c.R(1.8f, Gap(c) * 0.85f), w, c.y + c.R(-1.2f, 1.4f), true);
    }

    static void SpeedSprint(Ctx c)
    {
        float len = c.R(14f, 22f);
        float mid = Next(c, c.R(1.5f, 3f), len, c.y, false);
        Add(c, BlockType.Speed, mid - c.dir * (len / 2f - 3f), c.y + 0.11f, 3.5f, 0.22f);
        if (c.d >= Diff.Normal) Add(c, BlockType.Kill, mid + c.dir * len * 0.15f, c.y + 0.3f, 1.4f, 0.6f);
    }

    static void BounceLedge(Ctx c)
    {
        float mid = Next(c, c.R(1.5f, 2.5f), 6f, c.y, false);
        Add(c, BlockType.Bounce, mid, c.y + 0.15f, 1.8f, 0.3f);
        Next(c, 1.5f, c.R(3f, 5f), c.y + c.R(3.0f, 3.6f), true);
    }

    static void MovingCross(Ctx c)
    {
        int n = c.I(2, 3);
        for (int i = 0; i < n; i++)
        {
            float gap = c.R(2.4f, Gap(c));
            var mv = new BlockData(BlockType.MovingH, c.x + c.dir * gap / 2f, c.y - 3.2f, 1.8f, 0.4f) { speed = c.R(1.2f, 2f), distance = 1.0f };
            Next(c, gap, 1.4f, c.y + c.R(-0.5f, 0.8f), true);
            c.L.blocks.Add(mv);
        }
    }

    // ── vertical structures ─────────────────────────────────────────────
    /// Zig-zag tower going up beside the current edge, high enough to run back over the whole course.
    /// Afterwards the run direction is reversed.
    static void Tower(Ctx c, float extra)
    {
        float target = Mathf.Max(c.y + 6f, c.maxY + 5.5f) + extra;
        float ax = c.x + c.dir * 3.2f, bx = c.x + c.dir * 7.0f;   // column centres (gap 2.0 between 1.8-wide platforms)
        float wallX = bx + c.dir * ((c.d >= Diff.Hard ? 1.6f : 2.0f) / 2f + 0.25f);   // flush with the far column: no slot to fall into
        float w = c.d >= Diff.Hard ? 1.6f : 2.0f;
        float y = c.y; int k = 0;
        // short approach floor at the tower foot
        while (y < target)
        {
            y += c.d == Diff.Easy ? 1.8f : 2.0f;
            float cx = (k % 2 == 0) ? ax : bx;
            Platform(c, cx - w / 2f, cx + w / 2f, y);
            if (k % 4 == 3 && c.d <= Diff.Normal) Add(c, BlockType.Checkpoint, cx, y + 3f, 0.4f, 6f);
            k++;
        }
        // seal the tower from whatever gets built later beyond it (no drop-off shortcuts)
        Divider(c, wallX, y + 2.5f);
        // finish on the NEAR column so the way back doesn't pass over the far column
        if (k % 2 == 0) { y += c.d == Diff.Easy ? 1.8f : 2.0f; Platform(c, ax - w / 2f, ax + w / 2f, y); k++; }
        c.dir = -c.dir;
        c.x = ax + c.dir * w / 2f; c.y = y;
        Next(c, 1.4f, c.R(4f, 6f), y + 1.2f, false);
        Add(c, BlockType.Checkpoint, c.x - c.dir * 2f, c.y + 3f, 0.4f, 6f);
    }

    /// Zig-zag well going down into fresh space beyond the course edge, then continue the same way.
    static void Well(Ctx c, float depth)
    {
        float edge = c.dir > 0 ? c.maxX : c.minX;
        float start = c.dir > 0 ? Mathf.Max(c.x, edge) : Mathf.Min(c.x, edge);
        // bridge to fresh space if we're not at the edge yet
        if (Mathf.Abs(start - c.x) > 0.5f) { while ((c.dir > 0 ? c.x < edge : c.x > edge)) Next(c, c.R(2f, Gap(c) * 0.8f), c.R(PlatW(c), PlatW(c) + 2f), c.y, true); }
        float bottom = depth > 0f ? c.y - depth : Mathf.Max(c.minY, c.y - 30f);
        Divider(c, c.x + c.dir * 0.6f, c.y - 2.8f);   // inner wall of the shaft, up to just under the entry
        float ax = c.x + c.dir * 3.0f, bx = c.x + c.dir * 7.0f;
        float w = 2.2f; int k = 0; float y = c.y;
        while (y - 2.6f > bottom)
        {
            y -= c.R(2.2f, 3.2f);
            float cx = (k % 2 == 0) ? ax : bx;
            Platform(c, cx - w / 2f, cx + w / 2f, y);
            k++;
        }
        // end on the FAR column so the exit run doesn't pass under the other column
        if (k % 2 == 1) { y -= 2.4f; Platform(c, bx - w / 2f, bx + w / 2f, y); k++; }
        c.x = bx + c.dir * w / 2f;
        c.y = y;
        Next(c, 2.0f, c.R(5f, 7f), y, false);
        Add(c, BlockType.Checkpoint, c.x - c.dir * 2f, c.y + 3f, 0.4f, 6f);
    }

    /// Thin solid wall from below the kill floor up to `top` — blocks walking between regions.
    static void Divider(Ctx c, float x, float top)
    {
        float bot = Mathf.Min(c.minY, top - 4f) - 14f;
        c.L.blocks.Add(new BlockData(BlockType.Ground, x, (top + bot) / 2f, 0.5f, top - bot));
    }

    // ── primitives (top = surface y) ────────────────────────────────────
    static void Ground(Ctx c, float x0, float x1, float top) => Add(c, BlockType.Ground, (x0 + x1) / 2f, top - 0.5f, x1 - x0, 1f);
    static void Platform(Ctx c, float x0, float x1, float top) => Add(c, BlockType.Platform, (x0 + x1) / 2f, top - 0.21f, x1 - x0, 0.42f);
    static void Add(Ctx c, BlockType t, float x, float y, float w, float h)
    {
        c.L.blocks.Add(new BlockData(t, x, y, w, h));
        if (t == BlockType.Ground || t == BlockType.Platform)
        {
            c.minX = Mathf.Min(c.minX, x - w / 2f); c.maxX = Mathf.Max(c.maxX, x + w / 2f);
            c.minY = Mathf.Min(c.minY, y - h / 2f); c.maxY = Mathf.Max(c.maxY, y + h / 2f);
        }
    }
}
