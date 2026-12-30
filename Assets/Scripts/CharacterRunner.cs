using System.Collections.Generic;
using UnityEngine;

/// Pixel-art character visual for a player/bot (replaces the procedural PlayerVisual).
/// Loads 4 run frames from Resources/Characters/&lt;set&gt;_0..3 (pre-chroma-keyed PNGs,
/// feet-aligned, pivot bottom-center), shows them on a child SpriteRenderer that is
/// counter-scaled to undo the player root's non-uniform scale (0.88 x 1.38), animates
/// the run cycle while moving, and flips to face travel direction. Hides the plain root box.
///
/// Pose sprites (optional, per set): Resources/Characters/&lt;set&gt;_&lt;pose&gt; for
/// idle / jump / fall / double_jump / dash / wall_slide / land / hurt / victory.
/// They are baked at the SAME pixel density as the run frames (run frame = 220 px tall),
/// so one ppu keeps every pose at its natural relative size. A set without a pose
/// falls back to the run frames, so the other characters keep working unchanged.
/// State is derived from PlayerController / AIPlayer / RacePlayer, so bots animate too.
public class CharacterRunner : MonoBehaviour
{
    public static readonly string[] SETS =
        { "hoodie", "flowers", "mechanic", "athlete", "courier" };

    // Per-hero motion personality (same art pipeline, different body language):
    //   fps multiplier · run bob (units) · forward lean (deg) · idle breathe amp · idle sway (deg) · victory hop (units)
    struct Style { public float fps, bob, lean, breathe, sway, hop; }
    static readonly Style[] STYLES =
    {
        new Style { fps = 1.00f, bob = 0.040f, lean = 3f, breathe = 0.015f, sway = 0f,   hop = 0.20f }, // REN   — balanced all-rounder
        new Style { fps = 0.92f, bob = 0.075f, lean = 1f, breathe = 0.020f, sway = 2.5f, hop = 0.32f }, // HANA  — light, bouncy, sways
        new Style { fps = 0.82f, bob = 0.025f, lean = 1f, breathe = 0.028f, sway = 0f,   hop = 0.08f }, // GORO  — heavy, slow, big breaths
        new Style { fps = 1.22f, bob = 0.050f, lean = 7f, breathe = 0.012f, sway = 0f,   hop = 0.28f }, // YUKI  — sprinter, leans hard
        new Style { fps = 1.12f, bob = 0.035f, lean = 5f, breathe = 0.010f, sway = 1f,   hop = 0.15f }, // KENJI — hurried courier
    };
    Style _style = STYLES[0];
    const float LAND_DUR = 0.2f;
    bool _running, _idle, _victory;

    static readonly string[] POSES =
        { "idle", "jump", "fall", "double_jump", "dash", "wall_slide", "land", "hurt", "victory" };

    public int   setIndex    = 0;
    public float worldHeight = 1.9f;   // on-screen height of a run frame, world units
    public float fps         = 11f;
    [Range(0f, 1f)] public float squashKeep = 0.3f;   // share of the root's squash/stretch kept on the art

    // Character the human player picked in the menu (-1 = use the slot default).
    static int _choice = -2;
    /// The player's hero (remembered between visits). Menu, lobby hero and in-game runner all read this,
    /// so what you see on the menu is what you play — before, "no choice yet" showed Ren on the menu
    /// but kept the scene's default (Goro) in the race.
    public static int PlayerChoice
    {
        get { if (_choice == -2) _choice = PlayerPrefs.GetInt("hero_choice", 0); return _choice; }
        set { _choice = value; PlayerPrefs.SetInt("hero_choice", value); PlayerPrefs.Save(); }
    }
    /// pick a hero for this session without saving it (?hero=N review links)
    public static void SessionChoice(int idx) { _choice = Mathf.Abs(idx) % SETS.Length; }

    int _skin;
    /// outfit colour skin of this racer (0 = original) — weapon look resolution (KRIS 10:3x)
    public int Skin => _skin;
    SpriteRenderer _root, _sr;
    Rigidbody2D    _rb;
    Transform      _t;
    Sprite[]       _frames;
    // 2026-12-23: smooth air sequences (<set>_jump_NN / _fall_NN / _land_NN, cut from a painted jump clip).
    // Empty for heroes without them -> the single jump/fall poses are used as before.
    Sprite[]       _jumpSeq = new Sprite[0], _fallSeq = new Sprite[0], _landSeq = new Sprite[0];
    float          _vy0 = 12f;      // take-off speed of the current jump (sets the rise phase -> frame mapping)
    int            _jumpIdx, _fallIdx;
    float          _landSeqT = -1f;  // start time of the landing sequence
    // DASHANIM (Kris 24.12 03:28): wind-up -> dash (4 flutter frames, cloth/hair ripple) -> brake on the exit
    Sprite[]       _dashSeq = new Sprite[0];
    const float    DASH_WIND = 0.06f, DASH_EXIT = 0.13f, DASH_FPS = 15f;
    bool           _wasDashing, _dashGround, _exitGround;
    float          _dashT0 = -9f, _dashEndT = -9f, _streakT;
    // DASH1 (Kris 24.12 04:09 picked variant 1 «Snap Lean»): 8 baked frames 480x300 (feet pivot 300/8), played by
    // their own timings from dash start; the last 2 are the exit (in place of the brake). No runtime squash/lean.
    bool           _dashBaked;
    static readonly float[] DASH_MS = { 40, 40, 90, 90, 70, 60, 70, 70 };
    // KRIS 12-29 00:0x + 01:4x: new idle-scale move clips per hero (Resources/moves.txt): DASH = BURST (push-off, loop) ->
    // BRAKE (last 0.15 s of the dash on the ground + 0.15 s after it: skid leaning back, dust); air kick has its own frames.
    MoveClip _mvDash, _mvBrake, _mvAir, _mvComet;
    const float BRAKE_IN = 0.15f, BRAKE_OUT = 0.15f;
    float _brakeT0 = -10f;
    readonly Dictionary<string, Sprite> _poses = new Dictionary<string, Sprite>();
    float          _anim;
    // KRIS 12-29 16:3x CARRY: body frames drawn WITH an item in the hand (Resources/carry.txt, tools/carry_import.py).
    // While a stick / hammer class item is held (WeaponHeld stamps HeldStamp every LateUpdate) and no attack / dash / hurt /
    // wall clip plays, idle / run / jump / fall / land come from this set; the gripping fist is a third layer over the item
    // (body -> item -> fist). Heroes without the set keep the empty-hand frames + the stopgap pose. ?carry=0 = off.
    // Grip classes (KRIS 16:4x-c): long (stick, hammer) / short (fan, throwable) = one CarrySet each; rows keyed set#SKIN
    // override the base hero's rows state by state (KRIS 16:5x-b) - no per-hero / per-skin `if` here. Docs/ANIM_TABLES.md
    CarrySet       _carry, _carryLong, _carryShort, _carryHammer, _carryBall;
    SpriteRenderer _fist;
    Sprite         _fistPick;
    float          _carryAnim, _carryIdleT0, _carryFallT0;
    bool           _wasCarryIdle;
    // ORCH 12-30 01:1x (task 140) drawn HAMMER air set + the idle <-> run turn. _hamFront = the last pick had the hammer on the
    // ground IN FRONT (idle, land frames 2+), _hamBack = it trailed behind (drag run); a change of side plays the 3 swing frames
    // (forward into the run, reversed into the idle) instead of a one-frame flip. ?hamswing=0 = off.
    bool           _hamFront, _hamBack, _airPoseSeen;
    float          _swingT0 = -9f; int _swingDir;
    static int     _hamSwing = -1;
    public static int SwingPicks, HamAirPicks, HamLandPicks;   // review counters (?hamlog=1)
    /// stamped by WeaponHeld every LateUpdate: the frame it was alive in + the grip class of the item (1 long, 2 short)
    [System.NonSerialized] public int HeldStamp = -99, HeldGrip;
    public static int CarryPicks;   // review counter
    bool CarryOn { get { if (Time.frameCount - HeldStamp > 2) return false; _carry = HeldGrip == 1 ? _carryLong : HeldGrip == 2 ? _carryShort : HeldGrip == 3 ? (WeaponHeld.HamDrag ? _carryHammer : _carryHammer ?? _carryLong) : HeldGrip == 4 ? (_carryBall ?? _carryShort) : null; return _carry != null; } }   // KRIS 18:5x-b: four item types. Hammer without its own set = empty-hand frames + the code drag (the shoulder set cannot reach the floor; ?hamdrag=0 = long set); ball falls back to short
    // ANIM1 (Kris 24.12 «full animations for everyone»): frame sequences from ~/goober-diag/design/anim (timings.json),
    // all at run-frame density (220 px = worldHeight), point art except the painted Ren/Hana sets.
    // Double jump: Kris's pick. 1 = Flip, 2 = Tuck pop, 3 = Spin. SIZE1: only v1 ships (<set>_double_jump_v1_NN); v2/v3 frames are in
    // ~/goober-diag/size1_backup/Characters — copy them back before switching DJ_VARIANT.
    // DJ0 (Kris 24.12 17:10 «двойной прыжок как в самом начале, где дымок»): 0 = the original single double_jump pose for 0.35 s
    // (+ yellow flash in PlayerController) with a smoke puff under the feet; the v1 Flip frames stay on disk, not loaded.
    const int DJ_VARIANT = 0;
    static readonly float[][] DJ_MS = { null, new float[] { 50, 50, 50, 50, 50, 50, 50, 60 },
                                        new float[] { 50, 50, 70, 70, 60, 60 }, new float[] { 45, 45, 45, 45, 45, 45, 45, 45 } };
    static readonly float[] IDLE_MS = { 420, 160, 520, 160, 420, 160, 520, 160 };
    static readonly float[] HURT_MS = { 50, 60, 70, 70, 60, 90 };
    static readonly float[] VICT_MS = { 100, 60, 70, 100, 70, 60, 80, 260 };
    static readonly float[] PUSH_MS = { 110, 110, 130, 130 };
    Sprite[]       _idleSeq = new Sprite[0], _hurtSeq = new Sprite[0], _djSeq = new Sprite[0], _victSeq = new Sprite[0], _pushSeq = new Sprite[0];
    float          _hurtT0 = -9f, _airJumpT0 = -9f, _idleT0 = -9f, _victT0 = -9f, _pushT0 = -9f, _lastPushSeen = -9f;
    bool           _wasIdleSeq, _wasVictSeq;
    RacerBody      _body;

    PlayerController _pc;
    AIPlayer         _ai;
    RacePlayer       _race;
    Vector3          _baseScale;
    int              _face = 1;
    float            _cycleK = 1f;   // anim-rate multiplier for the run frames
    bool             _smoothCycle;   // painted 16-24 frame cycle (vs old 4-frame pixel art)
    // M23 (Kris 13:47 "legs too fast, body slow"): the run cycle advances with DISTANCE, not time —
    // frames per world unit travelled, so the planted foot never skates at any speed (accel, pens, boosts).
    float            _framesPerUnit = 4f;
    float            _speedNow;      // |vx| this frame (speed lean)

    // transient poses
    bool    _wasGrounded = true;
    float   _prevVy, _minAirVy;
    float   _landT, _airJumpT, _hurtT, _airT;

    void Awake()
    {
        _root = GetComponent<SpriteRenderer>();
        _rb   = GetComponent<Rigidbody2D>();
        _pc   = GetComponent<PlayerController>();
        _ai   = GetComponent<AIPlayer>();
        _race = GetComponent<RacePlayer>();
        _body = GetComponent<RacerBody>();
        _baseScale = transform.localScale;

        // The human player uses the menu-selected character if one was chosen.
        if (_race != null && _race.isHuman) setIndex = Mathf.Max(0, PlayerChoice);

        LoadFrames();
        if (_frames == null || _frames.Length == 0) return;

        // Hide the plain root box (keep the component so color/theme scripts don't break).
        if (_root != null) { var c = _root.color; c.a = 0f; _root.color = c; }

        var go = new GameObject("CharSprite");
        _t = go.transform;
        _t.SetParent(transform, false);
        _t.localPosition = new Vector3(0f, -0.5f, 0f);   // feet at collider bottom
        ApplyScale();

        _sr = go.AddComponent<SpriteRenderer>();
        _sr.sprite = _frames[0];
        _sr.sortingOrder = (_root != null ? _root.sortingOrder : 2) + 1;
        if (_root != null) _sr.sortingLayerID = _root.sortingLayerID;
    }

    /// KRIS 12-30 01:20 / 02:14 (Ren first): the normalised Ren set has a 1-px anti-aliased contour ring -> every hoodie_*
    /// frame is sampled Bilinear (one hero must not mix two filters). The other heroes keep Point until their sets are re-shot.
    public static FilterMode Filt(string name)
    {
        if (_oldFilt < 0) _oldFilt = (Application.absoluteURL ?? "").Contains("renfilt=point") ? 1 : 0;
        return name != null && name.StartsWith("hoodie") && _oldFilt == 0 ? FilterMode.Bilinear : FilterMode.Point;
    }
    static int _oldFilt = -1;

    void LoadFrames()
    {
        string set = SETS[Mathf.Abs(setIndex) % SETS.Length];
        bool me = (_race != null && _race.isHuman) || (_race == null && _pc != null && _pc.isActiveAndEnabled);
        _skin = me ? Skins.Selected : 0;
        // a bot wearing YOUR hero gets another outfit colour, so you can always tell yourself apart
        if (!me && _race != null && Mathf.Abs(setIndex) % SETS.Length == Mathf.Max(0, PlayerChoice) % SETS.Length)
        {
            _skin = 1 + (Mathf.Abs(gameObject.name.GetHashCode()) % (Skins.NAMES.Length - 1));
            if (_skin == Skins.Selected) _skin = _skin % (Skins.NAMES.Length - 1) + 1;
        }
        _style = STYLES[Mathf.Abs(setIndex) % STYLES.Length];
        _landSeqT = -1f;   // a landing started on the previous hero must not index this hero's (maybe empty) sequence
        var list = new List<Sprite>();
        // ANIM1: ppu is a constant — every asset is baked at 220 px = worldHeight; canvases with headroom (new 270x250 run,
        // 320x300 air frames) must not shrink the hero (tex.height / worldHeight did)
        float ppu = 220f / worldHeight;
        bool painted = set == "hoodie" || set == "flowers";   // Ren/Hana run+air frames are painted (bilinear); the rest is point art
        var filt = painted ? FilterMode.Bilinear : FilterMode.Point;
        // GEN3 (ORCH 12-28 13:0x): Goro/Yuki/Kenji idle/run/jump/fall/land are hard-edged pixel frames (one canvas per hero,
        // feet on the bottom row, idle scale) -> Point like the rest of their art. The gen2 bilinear flag + Yuki x0.922 are gone.
        var moveFilt = painted ? FilterMode.Bilinear : FilterMode.Point;
        // GEN3 run frames are baked at the idle scale (head 230-239 px avg) -> shrink the RUN only so the running head sits
        // within 3 % of Ren's run (213 px avg): 219.7 / measured avg top. Jump/fall/land/idle keep scale 1.
        float runK = set == "mechanic" ? 0.942f : set == "athlete" ? 0.919f : set == "courier" ? 0.956f : 1f;
        // 2026-12-22: smooth hand-cleaned run cycles (<set>_run_00..NN, 16-24 frames) replace the 4-frame run when present
        var names = new List<string>();
        for (int i = 0; i < 40; i++) { string n = set + "_run_" + i.ToString("00"); if (Resources.Load<Texture2D>("Characters/" + n) == null) break; names.Add(n); }
        if (names.Count < 8) { names.Clear(); for (int i = 0; i < 4; i++) names.Add(set + "_" + i); }
        _smoothCycle = names.Count >= 8;
        // old art: 4 frames = 2 steps. Painted cycles: Ren's 24 frames hold 3 steps, Hana's 18 hold 2 → normalise to steps,
        // then 0.82 for a calmer stride (Kris: legs "much too fast") → Ren ≈4.5 steps/s, Hana ≈4.1
        if (_smoothCycle) { int steps = 2;   /* Ren re-shot 12-30: 16 frames = 2 steps (was 24 = 3) */ _cycleK = names.Count / 4f * (2f / steps) * 0.82f; }
        else _cycleK = names.Count / 4f;
        // M23: measured planted-foot travel in the painted cycles (bottom row of the 270x220 frames, contact frames only):
        // Ren 32.4 px/frame, Hana 25.1 px/frame at 220 px = worldHeight -> frames per unit = 220 / (px * worldHeight).
        // Old 4-frame art: keep its tuned look at the base run speed (8 u/s).
        // ANIM1: the generated 14-frame cycles (2 steps) for athlete/mechanic/courier: 4.6 / 3.8 / 4.4 steps/s at 8 u/s
        // GEN3: 16 / 16 / 17 frames = 2 steps, same step rate as before (0.53 s per 2 steps at 8 u/s, IMPORT_GEN3.md)
        if (_smoothCycle) _framesPerUnit = set == "athlete" ? 3.77f : set == "mechanic" ? 3.79f : set == "courier" ? 4.02f
                                         : 220f / ((set == "hoodie" ? 34f : 25.1f) * worldHeight);
        else _framesPerUnit = fps * _style.fps * _cycleK / 8f;
        foreach (var name in names)
        {
            var tex = Skins.Load(name, _skin);
            if (tex == null) continue;
            tex.filterMode = _smoothCycle ? moveFilt : FilterMode.Point;   // painted cycle frames: smooth; pixel art: crisp
            list.Add(Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                                   new Vector2(0.5f, 0f), _smoothCycle ? ppu / runK : ppu));
        }
        _frames = list.ToArray();

        _poses.Clear();
        if (list.Count == 0) return;
        foreach (var pose in POSES)
        {
            var tex = Skins.Load(set + "_" + pose, _skin);
            if (tex == null) continue;
            tex.filterMode = Filt(set);
            _poses[pose] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                                         new Vector2(0.5f, 0f), ppu);
        }
        _jumpSeq = LoadSeq(set + "_jump_", ppu, moveFilt);
        _fallSeq = LoadSeq(set + "_fall_", ppu, moveFilt);
        _landSeq = LoadSeq(set + "_land_", ppu, moveFilt);
        _idleSeq = LoadSeq(set + "_idle_", ppu, filt, IDLE_MS.Length);
        _hurtSeq = LoadSeq(set + "_hurt_", ppu, filt, HURT_MS.Length);
        _victSeq = LoadSeq(set + "_victory_", ppu, filt, VICT_MS.Length);
        _pushSeq = LoadSeq(set + "_push_", ppu, filt, PUSH_MS.Length);
        // double-jump frames leave 30 px under the feet for the air puff -> pivot (0.5, 0.1)
        _djSeq = DJ_VARIANT > 0 ? LoadSeq(set + "_double_jump_v" + DJ_VARIANT + "_", ppu, filt, DJ_MS[DJ_VARIANT].Length, 0.1f) : new Sprite[0];
        // KRIS 12-29 00:0x: the old big 480x300 baked dash (magenta rim) is gone; move clips at idle scale instead
        var ds = new List<Sprite>();
        _dashBaked = false;
        _mvDash = MoveTable.Get(set, "dash", _skin, ppu); _mvBrake = MoveTable.Get(set, "brake", _skin, ppu);
        _mvAir = MoveTable.Get(set, "air", _skin, ppu);   _mvComet = MoveTable.Get(set, "comet", _skin, ppu);
        // KRIS 19:5x / ORCH 20:1x combo strings: per-step frame clips (cropped, own pivot per frame, idle scale, Point)
        _combo.Clear(); _comboFist.Clear();
        foreach (var cls in COMBO_CLS)
            foreach (var st in ComboTable.Get(set, cls))
            {
                if (!st.Art || _combo.ContainsKey(st.clip)) continue;
                var cl = new List<Sprite>();
                for (int i = 0; i < st.ms.Length; i++)
                {
                    string n = st.clip + i.ToString("00");
                    var tex = Skins.Load(n, _skin); if (tex == null) break;
                    tex.filterMode = Filt(set);
                    cl.Add(Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), ComboTable.Pivot(n), ppu));
                }
                if (cl.Count == st.ms.Length) _combo[st.clip] = cl.ToArray();
                int us = st.clip.Length > 2 ? st.clip.LastIndexOf('_', st.clip.Length - 2) : -1;
                if (cl.Count == st.ms.Length && us > 0 && st.clip.Contains("_carry"))
                {
                    // <prefix>_<state>_NN -> fist layer <prefix>fist_<state>_NN (pivots: the O rows of carry.txt)
                    var fl = new Sprite[cl.Count];
                    for (int i = 0; i < fl.Length; i++) fl[i] = CarrySet.Fist(st.clip.Substring(0, us) + "fist" + st.clip.Substring(us) + i.ToString("00"), ppu);
                    _comboFist[st.clip] = fl;
                }
            }
        _dashSeq = ds.Count >= 2 ? ds.ToArray() : new Sprite[0];
        string skinId = _skin > 0 && _skin < Skins.NAMES.Length ? Skins.NAMES[_skin] : null;
        _carryLong = CarrySet.Load(set, skinId, "long", _skin, ppu); _carryShort = CarrySet.Load(set, skinId, "short", _skin, ppu); _carry = null;
        _carryHammer = CarrySet.Load(set, skinId, "hammer", _skin, ppu); _carryBall = CarrySet.Load(set, skinId, "ball", _skin, ppu);
    }

    // frames baked at the run-frame pixel density (taller canvas where the pose needs it), pivot bottom-centre
    // need = exact frame count the timing table expects (0 = any >= 3); a partial set is ignored (falls back to the single pose)
    Sprite[] LoadSeq(string prefix, float ppu, FilterMode filt, int need = 0, float pivY = 0f)
    {
        var l = new List<Sprite>();
        for (int i = 0; i < 40; i++)
        {
            var tex = Skins.Load(prefix + i.ToString("00"), _skin);
            if (tex == null) break;
            tex.filterMode = filt;
            l.Add(Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, pivY), ppu));
        }
        bool ok = need > 0 ? l.Count == need : l.Count >= 3;
        return ok ? l.ToArray() : new Sprite[0];
    }

    // frame index for a time in ms through a timing table; loop wraps, otherwise holds the last frame
    static int MsFrame(float[] ms, float t, bool loop)
    {
        float total = 0f; foreach (var m in ms) total += m;
        if (loop) { t %= total; if (t < 0f) t += total; }
        int i = 0;
        while (i < ms.Length - 1 && t >= ms[i]) { t -= ms[i]; i++; }
        return i;
    }
    static float MsTotal(float[] ms) { float s = 0f; foreach (var m in ms) s += m; return s / 1000f; }

    /// Switch character at runtime (called when the player picks one in the menu).
    /// show the hurt pose for a moment (dash hit)
    public void Hurt(float seconds)
    {
        if (Time.time >= _hurtT) _hurtT0 = Time.time;   // a new hit restarts the hurt frames; extending one in progress doesn't
        _hurtT = Mathf.Max(_hurtT, Time.time + seconds);
    }

    /// KRIS 12-28 03:5x: hit flash — the body blinks red for a moment when shoved / hit
    float _flashUntil; Color _flashBase = Color.white; const float FLASH = 0.16f;
    public void Flash()
    {
        if (_sr == null) return;
        if (_flashUntil <= 0f) _flashBase = _sr.color;
        _flashUntil = Time.time + FLASH;
    }
    void FlashTick()
    {
        if (_flashUntil <= 0f || _sr == null) return;
        float k = (_flashUntil - Time.time) / FLASH;
        if (k <= 0f) { _sr.color = _flashBase; _flashUntil = 0f; return; }
        _sr.color = Color.Lerp(_flashBase, new Color(1f, 0.38f, 0.38f, _flashBase.a), Mathf.Clamp01(k * 1.4f));
    }

    /// Round start / respawn on the start line: face the course (right), drop any half-played air/land/hurt
    /// sequence so everyone lines up in the idle pose (Kris: racers faced left/right at random, odd poses).
    public void ResetPose()
    {
        _face = 1;
        _jumpIdx = _fallIdx = 0; _landSeqT = -1f;
        _hurtT = _airJumpT = _landT = 0f; _airT = 0f;
        _hurtT0 = _airJumpT0 = _pushT0 = -9f; _wasIdleSeq = _wasVictSeq = false;
        _wasDashing = false; _dashT0 = _dashEndT = -9f; _brakeT0 = -10f; _atkUntil = -9f;
        _wasGrounded = true; _minAirVy = 0f; _prevVy = 0f; _anim = 0f;
        if (_t != null) ApplyScale();
    }

    public void SetCharacter(int idx)
    {
        setIndex = Mathf.Abs(idx) % SETS.Length;
        _style = STYLES[setIndex % STYLES.Length];
        LoadFrames();
        if (_sr != null && _frames != null && _frames.Length > 0)
        {
            _anim = 0f;
            _sr.sprite = _frames[0];
        }
    }

    bool Grounded()
    {
        if (Puppet != null) return Puppet.G;
        if (GravFlip.All.Count > 0 && GravFlip.IsFlipped(_rb)) return GravFlip.OnCeiling(_rb);   // CV2: running on the ceiling
        if (_pc != null) return _pc.IsGrounded;
        if (_ai != null) return _ai.IsGrounded;
        return _rb == null || Mathf.Abs(_rb.linearVelocity.y) < 0.05f;
    }

    Sprite Pose(string key) => _poses.TryGetValue(key, out var s) ? s : null;

    /// A5: eliminated racers float off as a ghost — GhostFx owns the art then (pose frozen, no body language).
    [System.NonSerialized] public bool Ghost;
    /// KRIS 00:31: a network-driven racer (friend / host's bot on a guest) — poses come from its received state
    [System.NonSerialized] public NetPuppet Puppet;
    public SpriteRenderer BodyRenderer => _sr;
    public int Face => _face;
    // combat slice 1: attack pose (push frames: crouched fist-forward 2/3 = wind-up, extended 0/1 = the hit)
    int _atkK = -1, _atkDir = 1; float _atkT0 = -9f, _atkA0, _atkA1, _atkUntil = -9f, _atkOff;
    static readonly string[] COMBO_CLS = { "fist", "stick", "fan", "hammer", "thrown" };   // KRIS 23:5x: every class has a string
    readonly Dictionary<string, Sprite[]> _combo = new Dictionary<string, Sprite[]>();
    Sprite[] _atkSeq; ComboStep _atkStep; RacerAttack _ra;
    // ORCH 12-29 21:2x: attack clips drawn WITH the item in the hands (clip name has "_carry": the hammer slam) bring their fist layer
    readonly Dictionary<string, Sprite[]> _comboFist = new Dictionary<string, Sprite[]>();
    Sprite[] _atkFist;
    /// this hero has frames for the step (else the old push poses are used)
    public bool HasComboArt(ComboStep st) => st != null && st.Art && _combo.ContainsKey(st.clip);
    public void Attack(int kind, int dir, float startup, float active, float recovery, ComboStep step = null, float skipSec = 0f)
    {
        _atkK = kind; _atkDir = dir; _atkT0 = Time.time; _atkA0 = startup; _atkA1 = startup + active;
        _atkUntil = Time.time + startup + active + recovery; _face = dir;
        _atkStep = step; _atkOff = skipSec; _atkHold = -1;
        _atkSeq = step != null && step.Art && _combo.TryGetValue(step.clip, out var seq) ? seq : null;
        _atkFist = _atkSeq != null && _comboFist.TryGetValue(step.clip, out var fs) ? fs : null;
    }
    /// hammer air drop: the step's frame i stays (wound up) for up to sec, until the next Attack() call
    public void AttackHold(int i, float sec) { if (_atkSeq == null) return; _atkHold = Mathf.Clamp(i, 0, _atkSeq.Length - 1); _atkUntil = Time.time + sec; }
    int _atkHold = -1;
    public bool ComboPosing => _atkSeq != null && AttackPosing(Time.time);
    public void AttackEnd() { _atkUntil = -9f; }
    /// the attack logic is still inside this step (its phases run a frame or two longer than the clip): keep the last frame up, no idle flash
    public void AttackKeep(float sec) { if (_atkSeq != null && _atkUntil > 0f) _atkUntil = Mathf.Max(_atkUntil, Time.time + sec); }
    /// a string step ended with nothing queued: its hold frame stays a moment (a late press chains from the pose, not from idle)
    public void AttackLinger(float sec) { if (_atkSeq != null) _atkUntil = Time.time + sec; }
    /// KRIS 12-29 00:1x: the string turns mid-step (startup frames) — the pose faces the new way, the step plays on
    public void AttackTurn(int dir) { _atkDir = dir; _face = dir; }
    bool AttackPosing(float now) => now < _atkUntil && ((_atkK >= 0 && _atkK <= 3) || _atkK == 5);   // 3 = dive kick (KRIS 19:0x), 5 = COMET (KRIS 12-29 00:0x)
    /// KRIS 12-29 00:0x COMET: landed during the strike -> hold the landing-skid frame for `lag` s
    float _cometLandT = -9f, _ghostT;
    public void CometLand(float lag) { _cometLandT = Time.time; _atkUntil = Time.time + lag; }
    public bool CometFlying => _atkK == 5 && AttackPosing(Time.time) && _cometLandT < _atkT0 && Time.time - _atkT0 < _atkA1;
    /// comet frames: the coil (frames before the hit frame) over the first <= 0.16 s, then hit .. loop start once, then the
    /// loop range while it flies; a landing shows the last frame (skid)
    Sprite CometSprite(float now)
    {
        var m = _mvComet; int n = m.fr.Length;
        if (_cometLandT >= _atkT0) return m.fr[n - 1];
        float t = now - _atkT0;
        int hit = Mathf.Clamp(m.hit < 0 ? m.loopA : m.hit, 0, n - 1);
        float preMs = 0f; for (int k = 0; k < hit; k++) preMs += m.ms[k];
        float P = Mathf.Min(0.16f, preMs / 1000f);
        if (t < P && hit > 0) return m.fr[Mathf.Clamp((int)(t / P * hit), 0, hit - 1)];
        float u = (t - P) * 1000f;
        int a = Mathf.Clamp(m.loopA, hit, n - 1), b = Mathf.Clamp(m.loopB, a, n - 1);
        int i = hit;
        while (i < a && u >= m.ms[i]) { u -= m.ms[i]; i++; }
        if (i < a) return m.fr[i];
        float lp = 0f; for (int k = a; k <= b; k++) lp += m.ms[k];
        u = lp > 0f ? u % lp : 0f; i = a;
        while (i < b && u >= m.ms[i]) { u -= m.ms[i]; i++; }
        return m.fr[i];
    }
    bool AttackHitFrame(float now) => AttackPosing(now) && now - _atkT0 >= _atkA0 && now - _atkT0 < _atkA1 + 0.04f;
    Sprite AttackSprite(float now)
    {
        bool hit = AttackHitFrame(now);
        if (_atkSeq != null && _atkK != 3)   // combo step frames
        {
            int fi = _atkHold >= 0 ? _atkHold : MsFrame(_atkStep.ms, (now - _atkT0 + _atkOff) * 1000f, false);
            if (_atkFist != null && fi < _atkFist.Length && _atkFist[fi] != null) { _fistPick = _atkFist[fi]; _fistOrCarry = true; }
            return _atkSeq[fi];
        }
        if (_atkK == 5 && _mvComet != null) return CometSprite(now);    // COMET: own frames (spin / flying strike drawn in)
        if (_atkK == 5) return Pose("dash") ?? Pose("jump");
        if (_atkK == 3 && _mvAir != null) return _mvAir.At(now - _atkT0);   // own air-kick frames (tilt drawn in)
        if (_atkK == 3) return Pose("dash") ?? (_pushSeq.Length >= 4 ? _pushSeq[0] : Pose("jump"));   // dive kick: the lunge pose, tilted nose-down below
        if (_pushSeq.Length >= 4) return _atkK == 2 ? _pushSeq[hit ? 0 : 3] : _pushSeq[hit ? 1 : 2];
        return hit ? Pose("dash") : Pose("land") ?? Pose("idle");
    }
    public string SetName => SETS[Mathf.Abs(setIndex) % SETS.Length];
    /// E2 podium: this racer's (skinned) victory / idle pose, or the first run frame.
    public Sprite PodiumSprite(bool win)
    {
        if (_poses.TryGetValue(win ? "victory" : "idle", out var sp) && sp != null) return sp;
        if (_poses.TryGetValue("idle", out sp) && sp != null) return sp;
        return _frames != null && _frames.Length > 0 ? _frames[0] : null;
    }
    /// Ghosts freeze in the upright idle pose (a frozen leaning run frame put the halo on the face — review 6).
    public void GhostPose()
    {
        if (_sr == null || _t == null) return;
        var s = Pose("idle");
        if (s != null) _sr.sprite = s;
        _t.localPosition = new Vector3(0f, -0.5f, 0f);
        _t.localRotation = Quaternion.identity;
        ApplyScale();
    }

    void Update()
    {
        if (_sr == null || _frames.Length == 0 || Ghost) return;

        Vector2 v = Puppet != null ? Puppet.V : _rb != null ? _rb.linearVelocity : Vector2.zero;
        bool grounded  = Grounded();
        // B4 lobby: bots that already joined stand idle on the line like before GO; the human runs freely
        bool hubBot    = RaceManager.InHub && _ai != null;   // B4 hub: bots wander the plaza (their controller is idle)
        bool preStart  = RaceManager.PreStart || (RaceManager.Gathering && _ai != null && !hubBot);
        if (hubBot) grounded = Mathf.Abs(v.y) < 0.05f;
        // before GO the bots' controllers are idle (their ground flag is stale) → standing still on the line = grounded
        if (preStart && !grounded && Mathf.Abs(v.y) < 0.05f) grounded = true;
        bool dashing   = Puppet != null ? Puppet.D : (_pc != null && _pc.IsDashing) || (_ai != null && _ai.IsDashing);
        bool wall      = Puppet != null ? Puppet.Wl : _pc != null && _pc.IsWallSliding;
        bool finished  = _race != null && _race.hasFinished && !GhostFly.IsPhys(this);   // M1: the running ghost animates normally
        float now      = Time.time;

        // ── transient events ─────────────────────────────────────────────
        if (_race != null && now - _race.lastRespawnTime < 0.05f) { if (now >= _hurtT) _hurtT0 = now; _hurtT = now + 0.45f; } // fell / hit -> respawned
        // Kris 2026-12-19 "walks as if falling": tiny ground-check gaps on bumpy tiles/slopes flashed the fall
        // pose mid-run. Air poses now need a real jump (rising) or 0.12 s airborne / a clear drop.
        _airT = grounded ? 0f : _airT + Time.deltaTime;
        bool airPose = !grounded && (v.y > 2f || _airT > 0.12f || v.y < -4f);
        if (!grounded) _minAirVy = Mathf.Min(_minAirVy, v.y);
        if (!_wasGrounded && grounded && _minAirVy < -7f) _landT = now + 0.12f;      // hard landing
        if (!_wasGrounded && grounded && _minAirVy < -7f && _landSeq.Length > 0) _landSeqT = now;
        // hammer set: the fall pose holds the hammer over the head, so EVERY landing out of an air pose brings it down (land clip), not only hard ones
        if (!_wasGrounded && grounded && _airPoseSeen && CarryOn && _carry == _carryHammer && _carry.land != null) _landSeqT = now;
        if (grounded) _airPoseSeen = false; else if (airPose) _airPoseSeen = true;
        if (_wasGrounded && !grounded) { _vy0 = Mathf.Max(v.y, 6f); _jumpIdx = 0; _fallIdx = 0; }   // take-off / walked off
        if (!grounded && v.y > _vy0) _vy0 = v.y;                                                    // wall / pad boost
        if (!grounded && !wall && v.y - _prevVy > 5f) { _vy0 = Mathf.Max(v.y, 6f); _jumpIdx = 0; } // any new impulse restarts the rise
        if (grounded) _minAirVy = 0f;
        if (!grounded && !wall && v.y - _prevVy > 5f && _prevVy < 6f)                                 // mid-air jump
        {
            _airJumpT = now + 0.35f; _airJumpT0 = now;
            DashFx.DjPuff((Vector2)transform.position + Vector2.down * 0.5f, _sr.sortingOrder);
        }
        bool djSeq = _djSeq.Length > 0 && !grounded && now - _airJumpT0 < MsTotal(DJ_MS[DJ_VARIANT]);
        _wasGrounded = grounded; _prevVy = v.y;

        // ── DASHANIM phases ──────────────────────────────────────────────
        if (dashing && !_wasDashing)
        {
            _dashT0 = now; _dashGround = grounded;
            int dir = Mathf.Abs(v.x) > 0.5f ? (v.x > 0 ? 1 : -1) : _face;
            DashFx.Start((Vector2)transform.position + Vector2.down * 0.5f, dir, grounded, _sr.sortingOrder);
        }
        // BRAKE phase starts 0.15 s before the dash ends (human: PlayerController.DashLeft) or at its end (bots), on the ground only
        float dashLeft = _pc != null ? _pc.DashLeft : 99f;
        if (dashing && grounded && _brakeT0 < _dashT0 && now - _dashT0 > 0.12f && dashLeft < BRAKE_IN)
        {
            _brakeT0 = now;
            DashFx.Brake((Vector2)transform.position + Vector2.down * 0.5f, _face, _sr.sortingOrder);
        }
        if (!dashing && _wasDashing)
        {
            _dashEndT = now; _exitGround = grounded;
            if (grounded && _brakeT0 < _dashT0) { _brakeT0 = now; DashFx.Brake((Vector2)transform.position + Vector2.down * 0.5f, _face, _sr.sortingOrder); }
        }
        if (dashing && !grounded) _brakeT0 = -10f;   // jumped out of the skid
        _wasDashing = dashing;
        if (dashing && !_dashBaked && Mathf.Abs(v.x) > 11f && now >= _streakT)   // baked frames carry their own smear
        {
            _streakT = now + 0.05f;
            DashFx.Streak((Vector2)transform.position, v.x > 0 ? 1 : -1, _sr.sortingOrder);
        }
        float dT = now - _dashT0, eT = now - _dashEndT;
        bool windup = dashing && dT < DASH_WIND && _dashGround && !_dashBaked;
        float exitDur = _mvDash != null ? BRAKE_OUT : DASH_EXIT;
        bool exitBrake = !dashing && grounded && _exitGround && eT < exitDur && now >= _hurtT && !finished;
        bool inBrake = _mvDash != null && grounded && _brakeT0 >= _dashT0 && (dashing || exitBrake);

        // ── facing ───────────────────────────────────────────────────────
        if (preStart) _face = 1;                                              // lined up for the start: everyone faces the course
        else if (now < _atkUntil) _face = _atkDir;                            // combat: face the swing until it's over
        else if (wall && _pc != null && _pc.WallDir != 0) _face = -_pc.WallDir;   // back to the wall
        else if (wall && Puppet != null && Puppet.WallDir != 0) _face = -Puppet.WallDir;
        else if (_body != null && _body.Sliding && Mathf.Abs(_body.ExtVx) > 4f && grounded && !dashing) { }   // KRIS 12-28: a shove slide keeps my facing (no spin)
        else if (now >= _hurtT && Mathf.Abs(v.x) > (_pc != null ? 0.1f : 1f)) _face = v.x >= 0 ? 1 : -1;   // bots: a small shove doesn't spin them; nobody turns while hurt

        // ── pick a sprite ────────────────────────────────────────────────
        Sprite pick = null; _fistPick = null; _fistOrCarry = false;
        bool hamFrontNow = false, hamBackNow = false;
        // ANIM1 push: I'm pressing into another racer on the ground (RacerBody.PushT, refreshed every contact step)
        bool pushing = _body != null && grounded && !dashing && now - _body.PushT < 0.1f;
        if (pushing && now - _lastPushSeen > 0.1f) _pushT0 = now;
        if (pushing) _lastPushSeen = now;
        bool victSeq = finished && grounded && _victSeq.Length > 0;
        if (victSeq && !_wasVictSeq) _victT0 = now;
        _wasVictSeq = victSeq;
        bool idleNow = grounded && Mathf.Abs(v.x) <= 0.3f;
        if (now < _hurtT)                              pick = _hurtSeq.Length > 0 ? _hurtSeq[MsFrame(HURT_MS, (now - _hurtT0) * 1000f, false)] : Pose("hurt");
        else if (_body != null && _body.Sliding && Mathf.Abs(_body.ExtVx) > 4f && grounded && !dashing && !finished && !AttackPosing(now)) pick = SkidSprite();   // KRIS 12-28: shoved on the ground = braced skid, not a hop
        else if (victSeq)                              pick = _victSeq[MsFrame(VICT_MS, (now - _victT0) * 1000f, true)];
        else if (finished && grounded)                 pick = Pose("victory");
        else if (AttackPosing(now) && !dashing)        pick = AttackSprite(now);
        else if (inBrake)                              pick = MoveBrake(now - _brakeT0, dashing ? dashLeft + BRAKE_OUT : BRAKE_OUT - eT);
        else if (dashing)                              pick = DashSprite(windup, dT);
        else if (exitBrake)                            pick = BrakeSprite(eT);
        else if (wall)                                 pick = Pose("wall_slide");
        else if (airPose)
        {
            if (djSeq)                                 { pick = _djSeq[MsFrame(DJ_MS[DJ_VARIANT], (now - _airJumpT0) * 1000f, false)]; _fallIdx = 0; }
            else if (_djSeq.Length == 0 && now < _airJumpT) pick = Pose("double_jump");
            else if (CarryOn && v.y > 0.5f && _carry.jump != null)
            {
                int n = _carry.jump.Length, i = Mathf.Clamp((int)((1f - v.y / _vy0) * n), 0, n - 1);
                _jumpIdx = Mathf.Max(_jumpIdx, i); _fallIdx = 0; _carryFallT0 = now;
                pick = CarryPick(_carry.jump, _carry.jumpF, Mathf.Min(_jumpIdx, n - 1));
                if (_carry == _carryHammer) HamAirPicks++;
            }
            else if (CarryOn && v.y <= 0.5f && _carry.fall != null)
            {
                pick = CarryPick(_carry.fall, _carry.fallF, MsFrame(_carry.fallMs, (now - _carryFallT0) * 1000f, true));
                if (_carry == _carryHammer) HamAirPicks++;
            }
            else if (v.y > 0.5f)
            {
                // rise: crouch -> take-off -> tuck at the apex. Under constant gravity v.y falls linearly in
                // time, so 1 - v/v0 is the share of the rise done; never step backwards.
                if (_jumpSeq.Length > 0)
                {
                    int i = Mathf.Clamp((int)((1f - v.y / _vy0) * _jumpSeq.Length), 0, _jumpSeq.Length - 1);
                    _jumpIdx = Mathf.Max(_jumpIdx, i); _fallIdx = 0;
                    pick = _jumpSeq[_jumpIdx];
                }
                else pick = Pose("jump");
            }
            else
            {
                // fall: apex -> legs reaching for the ground, paced by the fall speed (holds the last frame)
                if (_fallSeq.Length > 0)
                {
                    int i = Mathf.Clamp((int)(-v.y / Mathf.Max(_vy0, 8f) * _fallSeq.Length), 0, _fallSeq.Length - 1);
                    _fallIdx = Mathf.Max(_fallIdx, i);
                    pick = _fallSeq[_fallIdx];
                }
                else pick = Pose("fall");
            }
        }
        else if (CarryOn && _carry.land != null && _landSeqT >= 0f && grounded && now - _landSeqT < _carry.landDur && !(Mathf.Abs(v.x) > 0.3f && now - _landSeqT > CarryLandCut()))
        {
            int li = MsFrame(_carry.landMs, (now - _landSeqT) * 1000f, false);
            pick = CarryPick(_carry.land, _carry.landF, li);
            if (_carry == _carryHammer) { HamLandPicks++; hamFrontNow = li >= 2; }
        }
        // short absorb on hard landings only, ~0.2 s, cut short as soon as the hero runs off (no "jolt")
        else if (!CarryOn && _landSeqT >= 0f && _landSeq.Length > 0 && grounded && now - _landSeqT < LAND_DUR && !(Mathf.Abs(v.x) > 0.3f && now - _landSeqT > LAND_DUR * 0.5f))
            pick = _landSeq[Mathf.Min(_landSeq.Length - 1, (int)((now - _landSeqT) / LAND_DUR * _landSeq.Length))];
        // (no 0.12 s "land" pose: the sprite swap on every landing read as a jolt)
        else if (pushing && _pushSeq.Length > 0)       pick = _pushSeq[MsFrame(PUSH_MS, (now - _pushT0) * 1000f, true)];
        else if (idleNow && CarryOn && _carry.idle != null)
        {
            if (!_wasCarryIdle) _carryIdleT0 = now;
            bool ham = _carry == _carryHammer && _carry.swing != null && HamSwingOn;
            if (ham && _hamBack) { _swingT0 = now; _swingDir = -1; }                        // stopped out of the drag run: swing it back to the front
            if (ham && _swingDir < 0 && now - _swingT0 < _carry.swingDur)
            {
                pick = CarryPick(_carry.swing, _carry.swingF, _carry.swing.Length - 1 - MsFrame(_carry.swingMs, (now - _swingT0) * 1000f, false));
                SwingPicks++; _carryIdleT0 = now;
            }
            else pick = CarryPick(_carry.idle, _carry.idleF, MsFrame(_carry.idleMs, (now - _carryIdleT0) * 1000f, true));
            hamFrontNow = _carry == _carryHammer;
        }
        else if (idleNow && _idleSeq.Length > 0)
        {
            // breathing loop; racers start it at different points so a lined-up start doesn't breathe in unison
            if (!_wasIdleSeq) _idleT0 = now - (Mathf.Abs(GetInstanceID()) % 8) * 0.29f;
            pick = _idleSeq[MsFrame(IDLE_MS, (now - _idleT0) * 1000f, true)];
        }
        else if (idleNow)                              pick = Pose("idle");
        _wasIdleSeq = idleNow && _idleSeq.Length > 0 && pick != null && System.Array.IndexOf(_idleSeq, pick) >= 0;

        _wasCarryIdle = idleNow && _fistOrCarry && pick != null;
        bool carryRun = false;
        if (pick == null && CarryOn && _carry.run != null && Mathf.Abs(v.x) > 0.3f)
        {
            bool ham = _carry == _carryHammer && _carry.swing != null && HamSwingOn;
            if (ham && _hamFront && grounded) { _swingT0 = now; _swingDir = 1; }            // set off with the hammer in front: swing it round behind
            if (ham && _swingDir > 0 && grounded && now - _swingT0 < _carry.swingDur)
            {
                pick = CarryPick(_carry.swing, _carry.swingF, MsFrame(_carry.swingMs, (now - _swingT0) * 1000f, false));
                SwingPicks++; _carryAnim = 0f;
            }
            else
            {
                _carryAnim += Time.deltaTime * Mathf.Abs(v.x) * _carry.runFpu;
                pick = CarryPick(_carry.run, _carry.runF, ((int)_carryAnim) % _carry.run.Length);
            }
            hamBackNow = _carry == _carryHammer && grounded;
            carryRun = true;
        }
        _hamFront = hamFrontNow; _hamBack = hamBackNow;
        if (pick == null)
        {
            int frame;
            if (Mathf.Abs(v.x) > 0.3f)                 // animate while running
            {
                _anim += Time.deltaTime * Mathf.Abs(v.x) * _framesPerUnit;   // M23: cadence ∝ speed, no foot slide
                frame = ((int)_anim) % _frames.Length;
            }
            else frame = 0;
            pick = _frames[frame];
        }
        _sr.sprite = pick;
        ShowFist(_fistPick);
        _speedNow = Mathf.Abs(v.x);
        _running = carryRun || (pick != null && System.Array.IndexOf(_frames, pick) >= 0 && Mathf.Abs(v.x) > 0.3f);
        _idle    = grounded && Mathf.Abs(v.x) <= 0.3f && !finished && now >= _hurtT && now >= _landT;
        _victory = finished && grounded;
    }

    static bool HamSwingOn { get { if (_hamSwing < 0) _hamSwing = (Application.absoluteURL ?? "").Contains("hamswing=0") ? 0 : 1; return _hamSwing == 1; } }
    bool _fistOrCarry;   // this frame's pick came from a carry set
    /// a landing is cut short once the hero runs off: half the clip; the hammer clip after its first two frames (hammer still up and
    /// behind -> straight into the drag run; frames 2+ bring it down in FRONT and are only for a standing landing)
    float CarryLandCut() => _carry == _carryHammer && _carry.landMs.Length > 2 ? (_carry.landMs[0] + _carry.landMs[1]) / 1000f - 0.002f : _carry.landDur * 0.5f;
    Sprite CarryPick(Sprite[] body, Sprite[] fist, int i)
    {
        _fistOrCarry = true;
        i = Mathf.Clamp(i, 0, body.Length - 1);
        _fistPick = fist != null && i < fist.Length ? fist[i] : null; CarryPicks++;
        return body[i];
    }
    /// the gripping fist drawn over the held item (same transform / flip / tint as the body)
    void ShowFist(Sprite s)
    {
        if (s == null) { if (_fist != null && _fist.enabled) _fist.enabled = false; return; }
        if (_fist == null)
        {
            var go = new GameObject("CarryFist"); go.transform.SetParent(_t, false);
            _fist = go.AddComponent<SpriteRenderer>(); _fist.sortingLayerID = _sr.sortingLayerID; _fist.sharedMaterial = _sr.sharedMaterial;
        }
        _fist.sprite = s; _fist.sortingOrder = _sr.sortingOrder + 2; _fist.color = _sr.color; _fist.enabled = _sr.enabled;
    }

    // DASHANIM: crouch on the push-off (ground), then the flutter frames; air dashes start straight in the stretch
    Sprite DashSprite(bool windup, float dT)
    {
        if (_mvDash != null)   // push-off frame on ground dashes only, then the sprint loop while the dash lasts
            return _mvDash.At(dT + (_dashGround ? 0f : _mvDash.ms[0] / 1000f));
        if (_dashBaked)
        {
            // frames 0..n-3 = push-off + dash (hold the last one if the dash runs longer); air dashes skip the push-off frame
            float ms = dT * 1000f + (_dashGround ? 0f : DASH_MS[0]);
            int n = DASH_MS.Length - 2, i = 0;
            while (i < n - 1 && ms >= DASH_MS[i]) { ms -= DASH_MS[i]; i++; }
            return _dashSeq[i];
        }
        if (windup)
        {
            if (_landSeq.Length > 0) return _landSeq[Mathf.Min(_landSeq.Length - 1, _landSeq.Length / 2)];
            var l = Pose("land"); if (l != null) return l;
        }
        if (_dashSeq.Length > 0)
        {
            float t = Mathf.Max(0f, dT - (_dashGround ? DASH_WIND : 0f));
            return _dashSeq[((int)(t * DASH_FPS)) % _dashSeq.Length];
        }
        return Pose("dash");
    }
    // exit: the feet catch the ground (second half of the landing absorb), then the run cycle takes over
    Sprite SkidSprite()
    {
        if (_landSeq.Length > 0) return _landSeq[Mathf.Clamp(_landSeq.Length / 2, 0, _landSeq.Length - 1)];
        return Pose("land") ?? (_frames.Length > 0 ? _frames[0] : null);
    }
    /// BRAKE: the hero's skid clip squeezed into the phase (t = time in it, left = time still to go); Ren has no brake art
    /// yet -> his dash exit frame
    Sprite MoveBrake(float t, float left)
    {
        if (_mvBrake == null) return _mvDash.fr[_mvDash.fr.Length - 1];
        float len = Mathf.Max(0.12f, t + Mathf.Max(0f, left));
        return _mvBrake.AtShare(t / len);
    }
    Sprite BrakeSprite(float eT)
    {
        if (_dashBaked) { int n = DASH_MS.Length; return _dashSeq[eT * 1000f < DASH_MS[n - 2] ? n - 2 : n - 1]; }
        if (_landSeq.Length > 0)
        {
            int n = _landSeq.Length, i0 = n / 2;
            return _landSeq[Mathf.Clamp(i0 + (int)(eT / DASH_EXIT * (n - i0)), i0, n - 1)];
        }
        return Pose("land") ?? (_frames.Length > 0 ? _frames[0] : null);
    }

    // Root scale is squashed/stretched by PlayerController each frame; undo it on the art
    // (keeping a little for juice) so the drawn poses are never distorted.
    void LateUpdate()
    {
        if (_t == null) return;
        ApplyScale();
        if (!Ghost) ApplyStyle();
        DeathBeatVisual();
        FlashTick();
        if (_fist != null && _fist.enabled) { _fist.color = _sr.color; _fist.enabled = _sr.enabled; }
        // COMET: afterimages + speed lines while it flies (after the pose is final this frame)
        if (CometFlying && Time.time - _atkT0 > 0.05f && !Opts.ReduceMotion && _sr != null && _sr.enabled && Time.time >= _ghostT)
        {
            _ghostT = Time.time + 0.045f;
            DashFx.Ghost(_sr, new Color(0.82f, 0.9f, 1f, 0.42f), 0.18f);   // cool pale copies (never the old magenta rim)
            DashFx.Streak((Vector2)transform.position, _face, _sr.sortingOrder);
            DashFx.Streak((Vector2)transform.position + Vector2.up * 0.3f, _face, _sr.sortingOrder);
        }
        // PlayerController re-tints the root box every frame (BaseColor, wall/jump flashes),
        // which restores its alpha -> a coloured square behind the art. Keep it hidden.
        if (_root != null && _root.color.a > 0f) { var c = _root.color; c.a = 0f; _root.color = c; }
    }

    // task 49 (G9): human respawn beat — hidden under the poof, pop in (0.6 → 1.1 → 1), then a short blink = grace
    bool _beatOn;
    void DeathBeatVisual()
    {
        if (_race == null || !_race.isHuman || _sr == null) return;
        float dt = Time.time - _race.beatT;
        const float H = RacePlayer.BEAT_HOLD, P = RacePlayer.BEAT_POP, G = RacePlayer.BEAT_GRACE;
        if (dt < 0f || dt >= H + P + G) { if (_beatOn) { _beatOn = false; _sr.enabled = true; } return; }
        _beatOn = true;
        if (dt < H) { _sr.enabled = false; return; }
        float k = dt - H;
        if (k < P)
        {
            _sr.enabled = true;
            float u = k / P, s = Opts.ReduceMotion ? 1f : (u < 0.6f ? Mathf.Lerp(0.6f, 1.1f, u / 0.6f) : Mathf.Lerp(1.1f, 1f, (u - 0.6f) / 0.4f));
            _t.localScale = Vector3.Scale(_t.localScale, new Vector3(s, s, 1f));
        }
        else _sr.enabled = Opts.ReduceMotion || Mathf.Repeat(k * 10f, 1f) < 0.65f;
    }

    // Body language on top of the sprite: run bob + lean, idle breathing/sway, victory hop.
    void ApplyStyle()
    {
        float t = Time.time + setIndex * 0.37f;
        float y = -0.5f, rot = 0f, sy = 1f;
        if (_running)
        {
            // review: an 11-13 Hz bob read as shaking/falling → one bob per stride, half the lean
            if (!_smoothCycle)   // the smooth cycles already carry their own bob + lean
            {
                y += Mathf.Abs(Mathf.Sin(_anim * Mathf.PI * 0.5f)) * _style.bob;
                rot = -_style.lean * 0.5f * _face;
            }
            // M23: extra forward lean above the base run speed (speed pads / boost orbs), up to ~5 deg at 13.5 u/s
            float over = Mathf.Clamp01((_speedNow - 8.2f) / 5.3f);
            if (over > 0f && !Opts.ReduceMotion) rot -= over * 5f * _face;
        }
        else if (_victory && _victSeq.Length == 0)   // ANIM1: the victory frames carry their own (per-hero) hop
        {
            y += Mathf.Abs(Mathf.Sin(t * 5.5f)) * _style.hop;
        }
        else if (_idle && _idleSeq.Length == 0)      // ANIM1: the idle loop breathes in the art; no Y-scale / rotation on pixels
        {
            sy = 1f + Mathf.Sin(t * 2.2f) * _style.breathe;
            rot = Mathf.Sin(t * 1.3f) * _style.sway;
        }
        if (GravFlip.All.Count > 0 && GravFlip.IsFlipped(_rb)) { y = -y; rot = -rot; }   // CV2: upside down on the ceiling (feet up)
        if (_atkK == 3 && AttackPosing(Time.time) && _mvAir == null) rot = -24f * _face;   // KRIS 19:0x dive kick: the body leans along the diagonal
        if (_atkK == 5 && AttackPosing(Time.time) && _mvComet == null) rot = -10f * _face;
        float ax = _atkK != 3 && _atkK != 5 && _atkSeq == null && AttackHitFrame(Time.time) && !Opts.ReduceMotion ? 0.16f * _face : 0f;   // combat: the body snaps into the hit
        // KRIS 12-29 15:1x six-hit strings: the root travels during a lunging step; the art is drawn from the root at the step's start
        if (_atkSeq != null && _atkK != 3 && _atkK != 5 && AttackPosing(Time.time))
        {
            if (_ra == null) _ra = GetComponent<RacerAttack>();
            if (_ra != null) { float rx = transform.lossyScale.x; ax += _ra.RootBack / (rx != 0f ? Mathf.Abs(rx) : 1f); }
        }
        _t.localPosition = new Vector3(ax, y, 0f);
        _t.localRotation = Quaternion.Euler(0f, 0f, rot);
        if (sy != 1f) { var ls = _t.localScale; _t.localScale = new Vector3(ls.x, ls.y * sy, ls.z); }
    }

    public static Transform WidthFor; public static float WidthMul = 1f; public const float RenWidth = 1.17f;
    void ApplyScale()
    {
        Vector3 rs = transform.localScale;
        float rx = rs.x != 0 ? rs.x : 1f, ry = rs.y != 0 ? rs.y : 1f;
        float dx = _baseScale.x != 0 ? rx / _baseScale.x : 1f;
        float dy = _baseScale.y != 0 ? ry / _baseScale.y : 1f;
        float kx = Mathf.Lerp(1f, dx, squashKeep), ky = Mathf.Lerp(1f, dy, squashKeep);
        if (WidthFor != null && WidthFor == transform) kx *= WidthMul;   // KRIS 12-30 03:5x: &bw= body-width preview (showcase)
        else if (Mathf.Abs(setIndex) % SETS.Length == 0) kx *= RenWidth;          // KRIS 12-30 08:5x «Исп крупный»: Ren drawn 17 % wider (visual only, hitbox unchanged)
        _t.localScale = new Vector3(_face * kx / rx, ky / ry * (GravFlip.All.Count > 0 && GravFlip.IsFlipped(_rb) ? -1f : 1f), 1f);
    }
}

/// KRIS 12-29 16:3x: a hero's CARRY clips (body frames drawn with an item in the hand + the fist layer), Resources/carry.txt
public class CarrySet
{
    public Sprite[] idle, run, jump, fall, land, swing, idleF, runF, jumpF, fallF, landF, swingF;
    public float[] idleMs, fallMs, landMs, swingMs; public float landDur, swingDur, runFpu = 3.3f;
    static string[] _lines; static int _off = -1;
    static readonly Dictionary<string, Vector2> _fp = new Dictionary<string, Vector2>();
    static float N(string s) => float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0f;
    /// rows of `set` with this grip; a `set#skinId` row replaces the base row of the same state (skinId null = base only)
    public static CarrySet Load(string set, string skinId, string grip, int skin, float ppu)
    {
        if (_off < 0) _off = (Application.absoluteURL ?? "").Contains("carry=0") ? 1 : 0;
        if (_off == 1) return null;
        Lines();
        var cs = Read(set, grip, skin, ppu, null);
        if (skinId != null) cs = Read(set + "#" + skinId, grip, skin, ppu, cs);
        return cs != null && cs.idle != null ? cs : null;
    }
    static void Lines()
    {
        if (_lines != null) return;
        var ta = Resources.Load<TextAsset>("carry");
        _lines = ta != null ? ta.text.Split('\n') : new string[0];
        foreach (var raw in _lines) { var f = raw.Trim().Split('\t'); if (f.Length >= 4 && f[0] == "O") _fp[f[1]] = new Vector2(N(f[2]), N(f[3])); }
    }
    /// the fist layer sprite of a frame drawn with an item (null = none); also used by attack clips (the hammer slam)
    public static Sprite Fist(string fn, float ppu)
    {
        if (_off < 0) _off = (Application.absoluteURL ?? "").Contains("carry=0") ? 1 : 0;
        Lines();
        if (!_fp.TryGetValue(fn, out var fpv)) return null;
        var ft = Skins.Load(fn, 0); if (ft == null) return null;
        ft.filterMode = CharacterRunner.Filt(fn);
        return Sprite.Create(ft, new Rect(0, 0, ft.width, ft.height), fpv, ppu);
    }
    static CarrySet Read(string key, string grip, int skin, float ppu, CarrySet cs)
    {
        foreach (var raw in _lines)
        {
            var f = raw.Trim().Split('\t');
            if (f.Length < 9 || f[0] != "C" || f[1] != key || f[2] != grip) continue;
            string state = f[3], pre = f[8];
            var msS = f[5].Split(','); var ms = new float[msS.Length]; for (int i = 0; i < ms.Length; i++) ms[i] = N(msS[i]);
            var piv = new Vector2(N(f[6]), N(f[7]));
            var body = new Sprite[ms.Length]; var fist = new Sprite[ms.Length]; bool ok = true;
            for (int i = 0; i < ms.Length && ok; i++)
            {
                string n = pre + "_" + state + "_" + i.ToString("00");
                var tex = Skins.Load(n, skin); if (tex == null) { ok = false; break; }
                tex.filterMode = CharacterRunner.Filt(n);
                body[i] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), piv, ppu);
                string fn = pre + "fist_" + state + "_" + i.ToString("00");
                var ft = Skins.Load(fn, 0);
                if (ft != null && _fp.TryGetValue(fn, out var fpv)) { ft.filterMode = CharacterRunner.Filt(fn); fist[i] = Sprite.Create(ft, new Rect(0, 0, ft.width, ft.height), fpv, ppu); }
            }
            if (!ok) continue;
            if (cs == null) cs = new CarrySet();
            float tot = 0f; foreach (var m in ms) tot += m;
            switch (state)
            {
                case "idle": cs.idle = body; cs.idleF = fist; cs.idleMs = ms; break;
                case "run":  cs.run = body;  cs.runF = fist; break;
                case "jump": cs.jump = body; cs.jumpF = fist; break;
                case "fall": cs.fall = body; cs.fallF = fist; cs.fallMs = ms; break;
                case "land": cs.land = body; cs.landF = fist; cs.landMs = ms; cs.landDur = tot / 1000f; break;
                case "swing": cs.swing = body; cs.swingF = fist; cs.swingMs = ms; cs.swingDur = tot / 1000f; break;   // hammer: idle -> run turn
            }
        }
        return cs;
    }
}
