using System.Collections.Generic;
using UnityEngine;

/// Builds long parkour courses out of "challenge" segments (pits, stairs, double-jump climbs,
/// spikes, narrow pillars, drops, moving platforms, bounce/speed pads). Every jump is kept inside
/// the racer's jump budget so bots (NavGraph) and players can always finish:
///   single jump ≈ 2.7 up / 5 across,  double jump ≈ 4.8 up / 8 across.
/// Deterministic per seed, so a map is the same every time (and could be stored on the backend).
public static class MapGen
{
    public enum Diff { Easy, Normal, Hard, Insane }

    class Ctx
    {
        public LevelData L; public System.Random rng; public Diff d;
        public float x, y;                 // cursor: right edge + top of the last standable surface
        public float segMinY;
        public int sinceCp;
        public float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        public int I(int a, int b) => rng.Next(a, b + 1);
        public bool P(float p) => rng.NextDouble() < p;
        public int D => (int)d;
    }

    public static LevelData Generate(string name, int seed, Diff d, int segments)
    {
        var c = new Ctx { L = new LevelData { name = name, author = "Built-in" }, rng = new System.Random(seed), d = d };
        c.L.startX = -12f; c.L.startY = -2f;
        c.y = -3f + 0.5f;  // top of first ground
        Ground(c, -16f, -2f, c.y); c.x = -2f;
        c.segMinY = c.y;

        int last = -1;
        for (int i = 0; i < segments; i++)
        {
            int kind;
            do kind = c.I(0, 9); while (kind == last || !Allowed(c, kind));
            last = kind;
            float x0 = c.x; c.segMinY = c.y;
            switch (kind)
            {
                case 0: PitRun(c); break;
                case 1: StairsUp(c); break;
                case 2: DoubleClimb(c); break;
                case 3: StairsDown(c); break;
                case 4: SpikeRun(c); break;
                case 5: Pillars(c); break;
                case 6: Drop(c); break;
                case 7: MovingCross(c); break;
                case 8: BounceLedge(c); break;
                case 9: SpeedSprint(c); break;
            }
            // kill floor under this segment
            Add(c, BlockType.Kill, (x0 + c.x) / 2f, c.segMinY - 8f, c.x - x0 + 1f, 4f);
            // breather landing + checkpoint every couple of segments
            float land = c.d >= Diff.Hard ? c.R(3f, 4.5f) : c.R(4f, 6f);
            float gx = c.x + c.R(1.5f, Gap(c) * 0.7f);
            Ground(c, gx, gx + land, c.y);
            if (++c.sinceCp >= (c.d >= Diff.Hard ? 3 : 2)) { Add(c, BlockType.Checkpoint, gx + 1f, c.y + 3f, 0.4f, 6f); c.sinceCp = 0; }
            Add(c, BlockType.Kill, (c.x + gx + land) / 2f, c.y - 8f, gx + land - c.x + 1f, 4f);
            c.x = gx + land;
        }
        // finish
        float fx = c.x + c.R(2f, 3f);
        Ground(c, fx, fx + 12f, c.y);
        Add(c, BlockType.Kill, (c.x + fx + 12f) / 2f, c.y - 8f, 20f, 4f);
        Add(c, BlockType.Finish, fx + 8f, c.y + 3f, 0.5f, 6f);
        return c.L;
    }

    /// Rough "how long does a decent run take" in seconds (used for the round timer).
    public static float EstimateSeconds(LevelData L)
    {
        float x0 = float.MaxValue, x1 = float.MinValue;
        foreach (var b in L.blocks) { x0 = Mathf.Min(x0, b.x); x1 = Mathf.Max(x1, b.x); }
        return Mathf.Max(0f, x1 - x0) / 3.2f;
    }

    // ── difficulty knobs ────────────────────────────────────────────────
    static float Gap(Ctx c) => new[] { 3.0f, 3.6f, 4.1f, 4.5f }[c.D];
    static float PlatW(Ctx c) => new[] { 3.2f, 2.5f, 1.9f, 1.4f }[c.D];

    static bool Allowed(Ctx c, int kind)
    {
        if (kind == 2 && c.d == Diff.Easy) return false;           // double-jump climbs
        if (kind == 7 && c.d < Diff.Hard) return false;            // moving platforms
        if ((kind == 1 || kind == 2 || kind == 8) && c.y > 26f) return false;   // don't fly off to the sky
        if ((kind == 3 || kind == 6) && c.y < 2f) return false;    // don't dig to the bottom
        return true;
    }

    // ── segments ────────────────────────────────────────────────────────
    static void PitRun(Ctx c)
    {
        int n = c.I(3, 4 + c.D);
        for (int i = 0; i < n; i++)
        {
            float gap = c.R(Gap(c) * 0.55f, Gap(c));
            float w = c.R(PlatW(c), PlatW(c) + 3f);
            float ny = Mathf.Clamp(c.y + c.R(-0.8f, 0.8f), -3f, 30f);
            Ground(c, c.x + gap, c.x + gap + w, ny);
            c.x += gap + w; c.y = ny; c.segMinY = Mathf.Min(c.segMinY, ny);
        }
    }

    static void StairsUp(Ctx c)
    {
        int n = c.I(4, 6 + c.D);
        for (int i = 0; i < n; i++)
        {
            float gap = c.R(1.4f, Gap(c) * 0.8f);
            float dy = c.R(1.0f, c.d == Diff.Easy ? 1.8f : 2.2f);
            float w = c.R(PlatW(c), PlatW(c) + 1.5f);
            Platform(c, c.x + gap, c.x + gap + w, c.y + dy);
            c.x += gap + w; c.y += dy;
        }
    }

    static void DoubleClimb(Ctx c)
    {
        int n = c.I(2, 2 + c.D);
        for (int i = 0; i < n; i++)
        {
            float gap = c.R(1.2f, 2.4f);
            float dy = c.R(3.0f, c.d == Diff.Insane ? 4.0f : 3.6f);
            float w = c.R(PlatW(c), PlatW(c) + 1f);
            Platform(c, c.x + gap, c.x + gap + w, c.y + dy);
            c.x += gap + w; c.y += dy;
        }
    }

    static void StairsDown(Ctx c)
    {
        int n = c.I(3, 5 + c.D);
        for (int i = 0; i < n && c.y > -1f; i++)
        {
            float gap = c.R(1.8f, Gap(c));
            float dy = c.R(1.5f, 3.5f);
            float w = c.R(PlatW(c), PlatW(c) + 1.5f);
            Platform(c, c.x + gap, c.x + gap + w, c.y - dy);
            c.x += gap + w; c.y -= dy; c.segMinY = Mathf.Min(c.segMinY, c.y);
        }
    }

    static void SpikeRun(Ctx c)
    {
        float len = c.R(16f, 24f + c.D * 4f);
        float gx = c.x + c.R(1.5f, Gap(c) * 0.6f);
        Ground(c, gx, gx + len, c.y);
        int spikes = Mathf.Max(1, Mathf.Min(c.I(2, 3 + c.D), Mathf.FloorToInt((len - 5f) / 5f)));
        float span = (len - 5f) / spikes;
        for (int i = 0; i < spikes; i++)
        {
            float sw = c.R(1.0f, c.d >= Diff.Hard ? 2.4f : 1.8f);
            float sx = gx + 3f + i * span + c.R(0f, Mathf.Max(0.1f, span - sw - 1.5f)) + sw / 2f;
            Add(c, BlockType.Kill, sx, c.y + 0.3f, sw, 0.6f);
        }
        c.x = gx + len;
    }

    static void Pillars(Ctx c)
    {
        int n = c.I(4, 5 + c.D * 2);
        float w = Mathf.Max(1.1f, PlatW(c) - 0.4f);
        for (int i = 0; i < n; i++)
        {
            float gap = c.R(1.8f, Gap(c) * 0.85f);
            float ny = Mathf.Clamp(c.y + c.R(-1.2f, 1.4f), -2f, 30f);
            Platform(c, c.x + gap, c.x + gap + w, ny);
            c.x += gap + w; c.y = ny; c.segMinY = Mathf.Min(c.segMinY, ny);
        }
    }

    static void Drop(Ctx c)
    {
        float dy = c.R(5f, 9f);
        float gap = c.R(2f, 3.5f);
        float ny = Mathf.Max(-3f, c.y - dy);
        float w = c.R(5f, 8f);
        Ground(c, c.x + gap, c.x + gap + w, ny);
        // spikes waiting at the bottom on harder maps → land carefully
        if (c.d >= Diff.Normal) Add(c, BlockType.Kill, c.x + gap + w - 1.2f, ny + 0.3f, 1.2f, 0.6f);
        c.x += gap + w; c.y = ny; c.segMinY = Mathf.Min(c.segMinY, ny);
    }

    static void MovingCross(Ctx c)
    {
        // A wide gap with a moving platform for style, plus stepping stones so it is always passable.
        int n = c.I(2, 3);
        for (int i = 0; i < n; i++)
        {
            float gap = c.R(2.4f, Gap(c));
            float w = 1.4f;
            Platform(c, c.x + gap, c.x + gap + w, c.y + c.R(-0.5f, 0.8f));
            var b = new BlockData(BlockType.MovingH, c.x + gap / 2f, c.y - 3.2f, 1.8f, 0.4f) { speed = c.R(1.2f, 2f), distance = 1.0f };
            c.L.blocks.Add(b);
            c.x += gap + w; c.y = c.L.blocks[c.L.blocks.Count - 2].y + 0.21f;
        }
    }

    static void BounceLedge(Ctx c)
    {
        float gx = c.x + c.R(1.5f, 2.5f);
        Ground(c, gx, gx + 6f, c.y);
        Add(c, BlockType.Bounce, gx + 3f, c.y + 0.15f, 1.8f, 0.3f);
        float dy = c.R(3.0f, 3.8f);
        Platform(c, gx + 7.5f, gx + 7.5f + c.R(3f, 5f), c.y + dy);
        c.x = c.L.blocks[c.L.blocks.Count - 1].x + c.L.blocks[c.L.blocks.Count - 1].w / 2f; c.y += dy;
    }

    static void SpeedSprint(Ctx c)
    {
        float gx = c.x + c.R(1.5f, 3f);
        float len = c.R(14f, 22f);
        Ground(c, gx, gx + len, c.y);
        Add(c, BlockType.Speed, gx + 3f, c.y + 0.11f, 3.5f, 0.22f);
        if (c.d >= Diff.Normal) Add(c, BlockType.Kill, gx + len * 0.6f, c.y + 0.3f, 1.4f, 0.6f);
        c.x = gx + len;
    }

    // ── primitives (y = TOP surface) ───────────────────────────────────
    static void Ground(Ctx c, float x0, float x1, float top) => Add(c, BlockType.Ground, (x0 + x1) / 2f, top - 0.5f, x1 - x0, 1f);
    static void Platform(Ctx c, float x0, float x1, float top) => Add(c, BlockType.Platform, (x0 + x1) / 2f, top - 0.21f, x1 - x0, 0.42f);
    static void Add(Ctx c, BlockType t, float x, float y, float w, float h) => c.L.blocks.Add(new BlockData(t, x, y, w, h));
}
