using System.Collections.Generic;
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

    // ── Shared helpers for the new built-in maps ────────────────────────────
    // Jump budget (bots + player): single jump ≈ 2.7 up / 5 across, double ≈ 4.8 up.
    static LevelData Make(string name, float sx, float sy) => new LevelData { name = name, author = "Built-in", startX = sx, startY = sy };
    static void Add(LevelData L, BlockType t, float x, float y, float w, float h) => L.blocks.Add(new BlockData(t, x, y, w, h));
    static void AddMov(LevelData L, float x, float y, float w, bool vert, float spd, float dist)
    { var b = new BlockData(vert ? BlockType.MovingV : BlockType.MovingH, x, y, w, 0.4f); b.speed = spd; b.distance = dist; L.blocks.Add(b); }

    /// Easy-ish: long flat runs, pads and short pits along the river bridge.
    public static LevelData MoonBridge()
    {
        var L = Make("Moonlit Bridge", -12f, -2f);
        Add(L, BlockType.Ground, -6f, -3f, 16f, 1f);
        Add(L, BlockType.Speed,  -3f, -2.65f, 4f, 0.22f);
        Add(L, BlockType.Ground, 7.5f, -3f, 7f, 1f);           // pit 2→4
        Add(L, BlockType.Ground, 17.5f, -2f, 8f, 1f);          // small step up
        Add(L, BlockType.Bounce, 20f, -1.35f, 2f, 0.3f);
        Add(L, BlockType.Platform, 25f, 1.2f, 3f, 0.42f);
        Add(L, BlockType.Ground, 31f, -2f, 6f, 1f);
        Add(L, BlockType.Checkpoint, 30f, 1f, 0.4f, 7f);
        Add(L, BlockType.Ground, 39.5f, -1f, 6f, 1f);
        Add(L, BlockType.Ground, 47.5f, -2f, 6f, 1f);
        Add(L, BlockType.Speed,  47.5f, -1.65f, 3f, 0.22f);
        Add(L, BlockType.Ground, 58f, -2f, 10f, 1f);
        Add(L, BlockType.Kill,   26f, -9f, 90f, 4f);
        Add(L, BlockType.Finish, 61f, 1f, 0.5f, 6f);
        return L;
    }

    /// Normal: hop across lantern-lit rooftops of different heights.
    public static LevelData Rooftops()
    {
        var L = Make("Lantern Rooftops", -12f, -2f);
        Add(L, BlockType.Ground, -9f, -3f, 10f, 1f);
        Add(L, BlockType.Platform, -0.5f, -1f, 3f, 0.42f);
        Add(L, BlockType.Platform, 4.5f, 1f, 3f, 0.42f);
        Add(L, BlockType.Ground,  11f, 0f, 5f, 1f);
        Add(L, BlockType.Platform, 17f, 2f, 2.5f, 0.42f);
        Add(L, BlockType.Ground,  23f, 1f, 6f, 1f);
        Add(L, BlockType.Checkpoint, 22f, 4f, 0.4f, 7f);
        AddMov(L, 30f, 1.5f, 3f, false, 1.6f, 2.5f);
        Add(L, BlockType.Ground,  37f, 2f, 6f, 1f);
        Add(L, BlockType.Platform, 43f, 4f, 2.5f, 0.42f);
        Add(L, BlockType.Platform, 48f, 5.5f, 2.5f, 0.42f);
        Add(L, BlockType.Ground,  55f, 4f, 7f, 1f);
        Add(L, BlockType.Speed,   55f, 4.65f, 3f, 0.22f);
        Add(L, BlockType.Ground,  65f, 3f, 8f, 1f);
        Add(L, BlockType.Kill,    28f, -9f, 100f, 4f);
        Add(L, BlockType.Finish,  67f, 6f, 0.5f, 6f);
        return L;
    }

    /// Hard: zig-zag climb to the shrine, then a fast descent to the gate.
    public static LevelData ShrineAscent()
    {
        var L = Make("Shrine Ascent", -12f, -2f);
        Add(L, BlockType.Ground, -8f, -3f, 12f, 1f);
        Add(L, BlockType.Platform, 0.5f, -0.8f, 3f, 0.42f);
        Add(L, BlockType.Platform, 5f, 1.4f, 2.5f, 0.42f);
        Add(L, BlockType.Platform, 9.5f, 3.6f, 2.5f, 0.42f);
        Add(L, BlockType.Platform, 14f, 5.8f, 2.5f, 0.42f);
        Add(L, BlockType.Ground,  20f, 7f, 6f, 1f);
        Add(L, BlockType.Checkpoint, 19f, 10f, 0.4f, 6f);
        Add(L, BlockType.Platform, 26f, 9.5f, 2.2f, 0.42f);     // big double-jump step
        Add(L, BlockType.Ground,  32f, 11f, 6f, 1f);
        Add(L, BlockType.Speed,   32f, 11.65f, 3f, 0.22f);
        Add(L, BlockType.Platform, 39f, 9f, 2.5f, 0.42f);
        Add(L, BlockType.Platform, 44f, 7f, 2.5f, 0.42f);
        Add(L, BlockType.Ground,  50f, 5f, 6f, 1f);
        Add(L, BlockType.Checkpoint, 49f, 8f, 0.4f, 6f);
        Add(L, BlockType.Platform, 56f, 3f, 2.5f, 0.42f);
        Add(L, BlockType.Ground,  63f, 1f, 8f, 1f);
        Add(L, BlockType.Kill,    28f, -9f, 100f, 4f);
        Add(L, BlockType.Finish,  66f, 4f, 0.5f, 6f);
        return L;
    }

    /// Normal-hard: start high on the cliff and drop through the bamboo ledges.
    public static LevelData BambooDrop()
    {
        var L = Make("Bamboo Drop", -12f, 8f);
        Add(L, BlockType.Ground, -9f, 7f, 10f, 1f);
        Add(L, BlockType.Speed,  -7f, 7.65f, 3f, 0.22f);
        Add(L, BlockType.Platform, 0f, 5f, 3f, 0.42f);
        Add(L, BlockType.Platform, 5f, 3f, 3f, 0.42f);
        Add(L, BlockType.Ground,  11f, 1f, 5f, 1f);
        Add(L, BlockType.Bounce,  12.5f, 1.65f, 1.6f, 0.3f);
        Add(L, BlockType.Platform, 17f, 3f, 2.5f, 0.42f);
        Add(L, BlockType.Ground,  23f, 0f, 6f, 1f);
        Add(L, BlockType.Checkpoint, 22f, 3f, 0.4f, 6f);
        AddMov(L, 29.5f, -0.5f, 3f, true, 1.4f, 1.5f);
        Add(L, BlockType.Ground,  35f, -2f, 5f, 1f);
        Add(L, BlockType.Platform, 40.5f, -0.5f, 2.5f, 0.42f);
        Add(L, BlockType.Ground,  47f, -3f, 8f, 1f);
        Add(L, BlockType.Speed,   47f, -2.65f, 4f, 0.22f);
        Add(L, BlockType.Ground,  57f, -3f, 8f, 1f);
        Add(L, BlockType.Kill,    25f, -10f, 100f, 4f);
        Add(L, BlockType.Finish,  60f, 0f, 0.5f, 6f);
        return L;
    }

    // ── CONTENT-v2 (test build /preview/): the hand-made set «Ночь фонарей» (Docs/handmaps/cv2_*.py → Resources/Maps/trial_*.json).
    // ?trial=C opens that trial straight away; on this branch PLAY runs the set's first ready trial.
    public const string PREVIEW_TRIAL = "B";
    /// trials built so far, newest first: PLAY on the preview walks through them (newest first, then the next one each PLAY)
    public static readonly string[] READY_TRIALS = { "M", "O", "F", "H", "A", "E", "B", "C" };
    public static string PreviewTrial()
    {
        int k = PlayerPrefs.GetInt("cv2_play", 0);
        PlayerPrefs.SetInt("cv2_play", k + 1);
        return READY_TRIALS[((k % READY_TRIALS.Length) + READY_TRIALS.Length) % READY_TRIALS.Length];
    }
    /// CV2 step 5: the set «Ночь фонарей» as ONE show — PLAY = trial 1 (32→16) → 2 (16→8) → 3 (8→4) → final (4→1).
    /// Order from set_noch_fonarey: C boulder race, B oni forge, E crown brawl, final A tengu trail (first at the finish wins;
    /// stand-in until «Вершина фестиваля» D lands). ?trial=X starts the show at X and walks the set from there.
    /// Task 60 (Kris 01:41): the flagship «Hanami Shrine» (H) opens the show; C (boulder v2) stays reachable via ?trial=C
    public static readonly string[] SET = { "H", "F", "E", "A" };   // KRIS 09:27 (3): new Oni Forge Volcano (F) replaces the old forge B in the show
    /// KRIS 21:28: all new maps live in the main game. PLAY rotates round 1 through the race maps (Hanami Shrine first);
    /// round 2 = the next one in the rotation, round 3 = the crown brawl (E), final = Tengu Trail (A).
    /// review2 #102 / task 81: round 1 = the three keepers M / C / R only (H «hang under a wall 2.5 min» and F (6 s exploit) are
    /// out until their fixes land; L S B K W out of every rotation — files, picker and TEST cards stay). A new profile's first
    /// 3 shows open on the short Tengu Trail strip (A). Round 2 alternates Snowy Onsen (O) with the next keeper.
    public static readonly string[] ROTATION = { "M", "C", "R" };
    public const string ROOKIE_R1 = "A";
    public static bool RookieShow => SkillRating.ShowsPlayed < 3 && !(Application.absoluteURL ?? "").Contains("rookie=0");
    /// map picker cards (menu): every new map, flagship first
    public static readonly string[] PICKER = { "H", "F", "O", "L", "R", "S", "C", "E", "M" };
    /// map picker choice for the next PLAY (one shot)
    public static string PickedTrial;
    /// the round-1 map of the next PLAY (advance = consume it)
    public static string NextPlayTrial(bool advance)
    {
        if (!string.IsNullOrEmpty(PickedTrial)) { string p = PickedTrial; if (advance) PickedTrial = null; return p; }
        if (RookieShow) return ROOKIE_R1;   // review2 #102: first 3 shows = the 27 s strip
        int k = PlayerPrefs.GetInt("rot_play", 0);
        if (advance) PlayerPrefs.SetInt("rot_play", k + 1);
        return ROTATION[((k % ROTATION.Length) + ROTATION.Length) % ROTATION.Length];
    }
    public static bool SetShow;
    static string[] _run = { "H", "F", "E", "A" };
    public static void BeginSet(string first)
    {
        SetShow = true;
        string f = string.IsNullOrEmpty(first) ? ROTATION[0] : first.Trim().ToUpperInvariant();
        if (Trial(f) == null) f = ROTATION[0];
        // KRIS 12-30 01:44 «32, потом 16 — карта почти не отличается … должны быть абсолютно разные карты»: round 2 used to be the
        // next map of the round-1 trio M / C / R (or O), round 3 always E, the final always A. Now (ORCH 02:1x, map audit
        // maps_audit/REPORT_RU.md): round 2 is never a round-1 map, no two maps of one show are "twins" (same skeleton, twin
        // index >= 55: M-C, R-O, R-M, M-O, M-E), no map twice, and the final is one of the six arena finals in turn (FINAL =
        // no map id -> RaceManager.PickFinalMode), so a rookie show (round 1 = A) never plays A twice.
        //   M > B > A   C > O > E   R > B > E   rookie: A > M > B
        string r2 = Pick(f == ROOKIE_R1 ? new[] { "M", "O", "B" } : new[] { "O", "B", "A" }, f, null, f == ROOKIE_R1);   // rookies: the easiest keeper
        string r3 = Pick(new[] { "E", "A", "B", "O" }, f, r2, false);
        _run = new[] { f, r2, r3, FINAL };
        Debug.Log($"[Rotation] show: {string.Join(" > ", _run)}");
    }
    /// the show's final is an arena final picked by RaceManager (not a race map)
    public const string FINAL = "*";
    static readonly string[] TWINS = { "MC", "RO", "RM", "MO", "ME", "OF", "RL", "HF", "RH", "RF", "RS" };
    public static bool Twins(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        if (a == b) return true;
        foreach (var t in TWINS) if ((t[0] == a[0] && t[1] == b[0]) || (t[0] == b[0] && t[1] == a[0])) return true;
        return false;
    }
    /// first candidate that exists, is none of the maps already in the show and is no twin of them
    static string Pick(string[] cand, string a, string b, bool poolOk)
    {
        foreach (var c in cand) if (!Twins(c, a) && !Twins(c, b) && (poolOk || System.Array.IndexOf(ROTATION, c) < 0) && Trial(c) != null) return c;
        foreach (var c in cand) if (!Twins(c, a) && !Twins(c, b) && Trial(c) != null) return c;
        foreach (var c in cand) if (c != a && c != b && Trial(c) != null) return c;
        return cand[0];
    }
    /// trial id of show trial no (1..4)
    public static string SetId(int no) => _run[Mathf.Clamp(no, 1, _run.Length) - 1];
    public static LevelData SetTrial(int no) => SetShow && SetId(no) != FINAL ? Trial(SetId(no)) : null;
    static readonly Dictionary<string, LevelData> _trials = new Dictionary<string, LevelData>();
    public static LevelData Trial(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        id = id.Trim().ToUpperInvariant();
        if (_trials.TryGetValue(id, out var have)) return have;
        var ta = Resources.Load<TextAsset>("Maps/trial_" + id.ToLowerInvariant());
        LevelData lv = ta != null ? JsonUtility.FromJson<LevelData>(ta.text) : null;
        _trials[id] = lv;
        return lv;
    }
    /// ?trial=X from the page URL (null when absent)
    public static string UrlTrial()
    {
        var u = Application.absoluteURL ?? ""; int i = u.IndexOf("trial=");
        if (i < 0) return null;
        string v = u.Substring(i + 6); int amp = v.IndexOfAny(new[] { '&', '#' }); if (amp >= 0) v = v.Substring(0, amp);
        return v.Length > 0 ? v : null;
    }

    public struct ParkourMap { public LevelData level; public MapGen.Diff diff; }
    /// M16b: the menus list only the round-1 map. M16c (Kris 09:53): rounds still rotate — R2/R3 use their own maps (RaceManager.MatchMap).
    /// The other hand maps stay in Parkour() (files kept; review aids ?map=… / ?allmaps=1 still reach them).
    public static bool OneMap => !(Application.absoluteURL ?? "").Contains("allmaps=1");
    public static List<ParkourMap> Visible()
    {
        var all = Parkour();
        if (!OneMap) return all;
        var one = all.FindAll(m => m.level != null && m.level.name == RaceManager.R1MapName);
        return one.Count > 0 ? one : all;
    }
    static List<ParkourMap> _parkour;
    /// Long built-in parkour courses (2–4 min), one ladder of difficulty.
    public static List<ParkourMap> Parkour()
    {
        if (_parkour != null) return _parkour;
        _parkour = new List<ParkourMap>();
        void M(string n, int seed, MapGen.Diff d, string theme, string plan) => _parkour.Add(new ParkourMap { level = MapGen.Generate(n, seed, d, plan, theme), diff = d });
        // Five different shapes: switchbacks, spiral, wells, a climb to a rooftop finish, a long gauntlet.
        // Hand-designed maps (Docs/handmaps/*.py → Resources/Maps/*.json). Kris 2026-12-18: maps are made by hand now.
        foreach (var (file, title) in new[] { ("hanami", "Hanami Festival"), ("pilgrimage", "Sakura Pilgrimage"), ("castle", "Oni Castle"), ("caverns", "Sakura Caverns") })
        {
            var hand = Resources.Load<TextAsset>("Maps/" + file);
            if (hand == null) continue;
            var lv = JsonUtility.FromJson<LevelData>(hand.text);
            lv.name = title;
            if (file == "castle") lv.theme = "oni";
            _parkour.Add(new ParkourMap { level = lv, diff = MapGen.Diff.Normal });
        }
        if (_parkour.Count == 0)
            M("Moonlit Bridge",  1101, MapGen.Diff.Easy,   "night",
              "R:rope,ninja,pits,stairs,spikes,pits | T | L:pits,sprint,pillars,pits,stairs,pits | W | L:pits,spikes,stairs");
        // (Kris 2026-12-18: keep ONE map until we design better ones together)
        // M("Sunset Rooftops", 2202, MapGen.Diff.Normal, "sunset",
        //   "R:rope,ninja,stairs,pillars,pits,bounce | T | L:spikes,pits,pillars,sprint,pits | T | R:pillars,climb,pits,spikes,stairs,pits,pillars");
        // (Kris 2026-12-18: keep ONE map until we design better ones together)
        // M("Bamboo Well",     3303, MapGen.Diff.Normal, "mist",
        //   "R:rope,ninja,climb,stairs,pillars | T | L:pits,spikes | W | L:pillars,spikes,pits | T | R:sprint,pits,pillars,spikes,pits,pits | W | R:pits,climb");
        // (Kris 2026-12-18: keep ONE map until we design better ones together)
        // M("Shrine Spiral",   4407, MapGen.Diff.Hard,   "dawn",
        //   "R:rope,ninja,pits,pillars,spikes,pits | T | L:spikes,pillars,pits,climb,pits | T | R:pillars,spikes,mover,pits,pillars,pits | T | L:spikes,pits,pillars,pits,spikes,pits,pillars");
        // (Kris 2026-12-18: keep ONE map until we design better ones together)
        // M("Oni Gauntlet",    5501, MapGen.Diff.Insane, "oni",
        //   "R:spikes,pillars,climb,spikes | W | R:pillars,mover,spikes | T | L:spikes,pillars,climb,pits,spikes | W | L:pillars,spikes,mover | T | R:spikes,pillars,pits,spikes");
        return _parkour;
    }
}
