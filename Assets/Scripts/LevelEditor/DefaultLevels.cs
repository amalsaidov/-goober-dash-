using UnityEngine;

/// <summary>
/// The built-in track ("The Gauntlet"), transcribed from SceneSetup.BuildTrack
/// into data so it (a) proves RuntimeLevelBuilder reproduces the original and
/// (b) gives the level editor a ready-made template to open and remix.
/// Cosmetic-only wind-warning stripes (Wrn) are intentionally omitted — they had
/// no gameplay effect.
/// </summary>
public static class DefaultLevels
{
    /// Starting point for "CREATE NEW" / "New": a short playable run (start → gap → finish),
    /// so a new map is never an empty black void.
    public static LevelData Starter()
    {
        var L = new LevelData { name = "My Level", startX = -12f, startY = -2f };
        L.blocks.Add(new BlockData(BlockType.Ground, -6f, -3f, 16f, 1f));
        L.blocks.Add(new BlockData(BlockType.Kill,    3f, -7f, 4f, 3f));
        L.blocks.Add(new BlockData(BlockType.Ground,  9f, -3f, 8f, 1f));
        L.blocks.Add(new BlockData(BlockType.Finish, 12f, 0f, 0.5f, 6f));
        return L;
    }

    public static LevelData Gauntlet()
    {
        var L = new LevelData { name = "The Gauntlet", author = "Built-in", startX = -12f, startY = -2f };

        void B(BlockType t, float x, float y, float w, float h)
            => L.blocks.Add(new BlockData(t, x, y, w, h));
        void Mov(float x, float y, float w, float h, float spd, bool vert)
        {
            var b = new BlockData(vert ? BlockType.MovingV : BlockType.MovingH, x, y, w, h);
            b.speed = spd; b.distance = vert ? 2.2f : 3.2f;
            L.blocks.Add(b);
        }

        // ── Zone 1 — The Opener ─────────────────────────────────
        B(BlockType.Ground, -9f, -3f, 13f, 1f);
        B(BlockType.Speed,  -6f, -2.65f, 3.5f, 0.22f);
        B(BlockType.Bounce, 0.5f, -2.68f, 2.2f, 0.30f);
        B(BlockType.Kill,   5.5f, -8f, 5f, 5f);
        B(BlockType.Ground, 10f, -3f, 6f, 1f);
        B(BlockType.Kill,   15f, -8f, 6f, 5f);
        B(BlockType.Ground, 20f, -3f, 5f, 1f);
        B(BlockType.Checkpoint, 19f, 0f, 0.4f, 9f);

        // ── Zone 2 — The Staircase Up ───────────────────────────
        Mov(26f, -1.5f, 3.2f, 0.4f, 2.0f, false);
        B(BlockType.Platform, 31f, 0.5f, 3.5f, 0.42f);
        B(BlockType.Platform, 37f, 3.0f, 3.0f, 0.42f);
        B(BlockType.Speed,    37f, 3.46f, 2.5f, 0.22f);
        B(BlockType.Platform, 43f, 5.5f, 3.0f, 0.42f);
        Mov(48.5f, 7.5f, 3.0f, 0.4f, 2.5f, false);
        B(BlockType.Ground, 57f, 8.5f, 12f, 1f);
        B(BlockType.Speed,  54.5f, 8.96f, 3.5f, 0.22f);
        B(BlockType.Checkpoint, 57f, 10f, 0.4f, 9f);
        B(BlockType.Kill, 40f, -8f, 40f, 5f);

        // ── Zone 3 — Elevated Void ──────────────────────────────
        B(BlockType.Ground, 66f, 8.5f, 5f, 1f);
        B(BlockType.Kill,   79f, 3f, 26f, 8f);
        Mov(72f, 9.5f, 2.5f, 0.4f, 2.8f, false);
        Mov(77f, 10.5f, 2.0f, 0.4f, 3.5f, false);
        B(BlockType.Platform, 81f, 9.5f, 2.0f, 0.4f);
        Mov(85f, 10.0f, 2.5f, 0.4f, 2.2f, true);
        B(BlockType.Ground, 93f, 8.5f, 8f, 1f);
        B(BlockType.Bounce, 91f, 8.82f, 2.5f, 0.30f);
        B(BlockType.Checkpoint, 93f, 10f, 0.4f, 9f);

        // ── Zone 4 — Vertical Climb ─────────────────────────────
        B(BlockType.Kill, 107f, 5f, 22f, 8f);
        B(BlockType.Platform, 100.5f, 11.0f, 4f, 0.42f);
        B(BlockType.Platform, 107.0f, 13.5f, 4f, 0.42f);
        B(BlockType.Platform, 101.0f, 16.0f, 4f, 0.42f);
        B(BlockType.Platform, 107.5f, 18.5f, 4f, 0.42f);
        B(BlockType.Ground, 106f, 21.0f, 14f, 1f);
        B(BlockType.Checkpoint, 110f, 22f, 0.4f, 9f);

        // ── Zone 5 — Sky Highway ────────────────────────────────
        B(BlockType.Kill, 137f, 10f, 50f, 10f);
        B(BlockType.Platform, 119.5f, 20.5f, 5.0f, 0.42f);
        Mov(125.0f, 20.5f, 2.5f, 0.4f, 2.0f, false);
        B(BlockType.Platform, 129.5f, 21.0f, 3.0f, 0.42f);
        B(BlockType.Platform, 134.5f, 20.5f, 4.0f, 0.42f);
        B(BlockType.Speed,    134.5f, 20.96f, 3.5f, 0.22f);
        Mov(139.5f, 21.0f, 2.5f, 0.4f, 1.8f, true);
        B(BlockType.Platform, 144.0f, 21.0f, 4.0f, 0.42f);
        B(BlockType.Bounce,   145.0f, 21.32f, 2.5f, 0.30f);
        B(BlockType.Ground,   153.0f, 20.5f, 8f, 1f);
        B(BlockType.Speed,    152.0f, 20.96f, 3.5f, 0.22f);
        B(BlockType.Checkpoint, 155f, 22f, 0.4f, 9f);

        // ── Zone 6 — Final Descent ──────────────────────────────
        B(BlockType.Kill, 175f, -6f, 38f, 5f);
        B(BlockType.Platform, 161.0f, 16.0f, 6f, 0.42f);
        B(BlockType.Speed,    161.0f, 16.46f, 5f, 0.22f);
        B(BlockType.Platform, 169.5f, 11.0f, 5f, 0.42f);
        B(BlockType.Speed,    169.5f, 11.46f, 4f, 0.22f);
        B(BlockType.Platform, 176.5f, 6.0f, 5f, 0.42f);
        B(BlockType.Speed,    176.5f, 6.46f, 4f, 0.22f);
        B(BlockType.Ground,   186.0f, -3.0f, 14f, 1f);
        B(BlockType.Speed,    183.5f, -2.65f, 3.5f, 0.22f);
        B(BlockType.Speed,    187.5f, -2.65f, 3.5f, 0.22f);

        // ── Finish ──────────────────────────────────────────────
        B(BlockType.Finish, 192f, 0f, 0.5f, 12f);

        return L;
    }

    /// Short, beginner-friendly track — reuses the Gauntlet's proven opening two
    /// zones and finishes early, so it's a quick, completable demo run.
    public static LevelData Sprint()
    {
        var L = new LevelData { name = "Sakura Sprint", author = "Built-in", startX = -12f, startY = -2f };
        void B(BlockType t, float x, float y, float w, float h)
            => L.blocks.Add(new BlockData(t, x, y, w, h));
        void Mov(float x, float y, float w, float h, float spd, bool vert)
        {
            var b = new BlockData(vert ? BlockType.MovingV : BlockType.MovingH, x, y, w, h);
            b.speed = spd; b.distance = vert ? 2.2f : 3.2f;
            L.blocks.Add(b);
        }

        // Zone 1 — flat opener with a speed pad and a bounce over a small pit
        B(BlockType.Ground, -9f, -3f, 13f, 1f);
        B(BlockType.Speed,  -6f, -2.65f, 3.5f, 0.22f);
        B(BlockType.Bounce, 0.5f, -2.68f, 2.2f, 0.30f);
        B(BlockType.Kill,   5.5f, -8f, 5f, 5f);
        B(BlockType.Ground, 10f, -3f, 6f, 1f);
        B(BlockType.Kill,   15f, -8f, 6f, 5f);
        B(BlockType.Ground, 20f, -3f, 5f, 1f);
        B(BlockType.Checkpoint, 19f, 0f, 0.4f, 9f);

        // Zone 2 — a gentle staircase up to the finish
        Mov(26f, -1.5f, 3.2f, 0.4f, 2.0f, false);
        B(BlockType.Platform, 31f, 0.5f, 3.5f, 0.42f);
        B(BlockType.Platform, 37f, 3.0f, 3.0f, 0.42f);
        B(BlockType.Speed,    37f, 3.46f, 2.5f, 0.22f);
        B(BlockType.Platform, 43f, 5.5f, 3.0f, 0.42f);
        B(BlockType.Ground,   53f, 8.5f, 14f, 1f);
        B(BlockType.Speed,    50f, 8.96f, 3.5f, 0.22f);
        B(BlockType.Kill,     45f, -2f, 10f, 5f);

        // Finish on the final ground
        B(BlockType.Finish, 58f, 10f, 0.5f, 12f);

        return L;
    }
}
