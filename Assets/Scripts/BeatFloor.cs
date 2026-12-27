using System.Collections.Generic;
using UnityEngine;

/// TASKS40 #7 — SUPER ROUND «Пол по бите» (Beat Floor), the 4 → 1 final in Resources/Levels/final_beat.json
/// (frame: Docs/handmaps/final_beat.py). Three tiers of 12 glowing dance-floor tiles (2 u each) over a spike pit.
/// The floor moves to the music (Beat grid, 104 BPM, locked to the track by BeatClock):
///   Waves — on a bar line a pattern of tiles is marked (odd / halves / thirds / outer / middle / a chase sweep …):
///           they flash with 3 → 2 → 1 pips on the beats (+ a tick when it's your tier) and drop ON the next beat,
///           coming back a bar or two later (a ghost outline shows one beat before). Tier below = the pattern mirrored,
///           so the column you fall through lands you on solid floor.
///   Camping — standing on one tile for 5 beats marks it too (2-beat warning): keep moving.
///   Late — after 40 s some dropped tiles stay gone; the pit under the bottom tier = out. Last one standing wins;
///           at the timeout the highest tier (then most time standing) wins.
/// Bots (DriveBot): see a mark after a skill-based reaction time (sometimes far too late), walk / jump (gaps up to 2 tiles)
/// to the best free tile of their tier, leave a tile before it gets camped, avoid crowding.
public class BeatFloor : MonoBehaviour
{
    public static BeatFloor Instance;
    public const float W = 24f, TW = 2f, TH = 0.625f;
    public const int N = 12, TIERS = 3;
    public static readonly float[] TOP = { 12f, 6f, 0f };   // tile top surface per tier (0 = upper)
    static readonly Color[] TierCol = { new Color(1f, 0.52f, 0.74f), new Color(1f, 0.78f, 0.32f), new Color(0.36f, 0.86f, 0.86f) };
    const int CAMP_BEATS = 5;

    class Tile
    {
        public int tier, i, state;          // 0 solid, 1 marked, 2 gone
        public int dropBeat, backBeat, markId; public float markT, stand, popT = -1f, fallT = -1f;
        public GameObject go; public BoxCollider2D col; public SpriteRenderer sr, rim; public SpriteRenderer[] pips;
        public Vector3 home; public bool perm, chase;
    }
    readonly Tile[,] _t = new Tile[TIERS, N];
    float _t0 = -1f, _pulse; int _lastBeat = int.MinValue, _wave, _nextWaveBeat, _markSeq; bool _ran;
    static int _dropLog;

    void OnEnable() { Instance = this; }
    void OnDisable() { if (Instance == this) Instance = null; _bots.Clear(); }

    void Start()
    {
        for (int k = 0; k < TIERS; k++)
            for (int i = 0; i < N; i++) _t[k, i] = MakeTile(k, i);
        // side walls off the Ground layer: still solid (Default collides with all), but no wall-slide climb back up a tier
        var root = GameObject.Find("CustomTrack");
        if (root != null)
            foreach (var bc in root.GetComponentsInChildren<BoxCollider2D>(true))
                if (!bc.isTrigger && bc.bounds.size.y > 10f && bc.GetComponentInParent<BeatFloor>() == null) bc.gameObject.layer = 0;
        Debug.Log($"[BeatFinal] floor built: {TIERS}x{N} tiles");
    }

    Tile MakeTile(int k, int i)
    {
        var t = new Tile { tier = k, i = i };
        var go = new GameObject("BeatTile"); go.transform.SetParent(transform, false);
        int gl = LayerMask.NameToLayer("Ground"); go.layer = gl < 0 ? 0 : gl;
        t.home = new Vector3(i * TW + TW * 0.5f, TOP[k] - TH * 0.5f, 0f);
        go.transform.position = t.home;
        t.sr = go.AddComponent<SpriteRenderer>(); t.sr.sprite = TileSprite; t.sr.sortingOrder = 2; t.sr.color = TierCol[k];
        var c = go.AddComponent<BoxCollider2D>();
        c.edgeRadius = 0.04f; c.size = new Vector2(TW - 0.08f, TH - 0.08f);   // rounded corners: no snag on the seams
        t.col = c;
        t.rim = Contraption.Part(go.transform, "rim", RimSprite, new Vector3(0f, TH * 0.5f - 0.06f, -0.01f), Vector3.one, 3);
        t.rim.color = new Color(1f, 1f, 1f, 0f);
        t.pips = new SpriteRenderer[3];
        for (int p = 0; p < 3; p++)
        {
            t.pips[p] = Contraption.Part(go.transform, "pip", PipSprite, new Vector3((p - 1) * 0.42f, -0.04f, -0.02f), Vector3.one, 4);
            t.pips[p].enabled = false;
        }
        t.go = go; t.col = c;
        return t;
    }

    float Elapsed => _t0 < 0f ? 0f : Time.time - _t0;
    static float BeatSec => Beat.LEN / Mathf.Max(0.01f, Beat.K);

    void Update()
    {
        var rm = RaceManager.Instance;
        bool live = rm != null && rm.IsRacing && RaceManager.SurvivalOn;
        int bi = Beat.Index;
        if (!live)
        {
            if (_ran) { _ran = false; RestoreAll(); }   // round over: the floor stays whole for the podium
            _lastBeat = bi; Visuals(bi); return;
        }
        if (!_ran) { _ran = true; _t0 = Time.time; _wave = 0; _nextWaveBeat = (bi / 4 + 2) * 4; Debug.Log("[BeatFinal] waves start"); }
        if (_lastBeat == int.MinValue || bi < _lastBeat) _lastBeat = bi;
        for (int b = Mathf.Max(_lastBeat + 1, bi - 3); b <= bi; b++) OnBeat(b);
        _lastBeat = bi;
        Camping();
        Visuals(bi);
    }

    // ───────────────────────────── the beat ─────────────────────────────
    void OnBeat(int b)
    {
        _pulse = 1f;
        bool dropped = false;
        foreach (var t in _t)
        {
            if (t.state == 1 && b >= t.dropBeat) { Drop(t, b); dropped = true; }
            else if (t.state == 2 && !t.perm && b >= t.backBeat) Back(t, b);
        }
        if (dropped && HumanNear()) Sfx.Play("crumble", 0.55f, 0.1f);
        if (b >= _nextWaveBeat) { Wave(b); }
        // countdown tick when tiles on the human's tier are marked
        var h = Human();
        if (h != null)
        {
            int k = TierOf(h.transform.position.y - Contraption.HALF_H);
            bool any = false;
            if (k >= 0) for (int i = 0; i < N; i++) if (_t[k, i].state == 1 && _t[k, i].dropBeat > b) any = true;
            if (any) Sfx.Tick((b & 3) == 3, 0.8f);
        }
    }

    // patterns over 12 tiles (true = drops). Every one leaves at least 4 tiles.
    static bool Pat(string p, int i, int b)
    {
        switch (p)
        {
            case "odd": return (i & 1) == 1;
            case "even": return (i & 1) == 0;
            case "L": return i < 6;
            case "R": return i >= 6;
            case "out": return i < 3 || i >= 9;
            case "mid": return i >= 3 && i < 9;
            case "3a": return i % 3 == 0;
            case "3b": return i % 3 == 1;
            case "pair": return (i / 2) % 2 == 0;
            case "pair2": return (i / 2) % 2 == 1;
            case "4x": return i % 4 != 1;   // late: 3 of 4 go
            default: return false;
        }
    }
    static string Mirror(string p) => p == "mid" ? "out" : p == "out" ? "mid" : p;   // the rest mirror by index

    static readonly string[] EARLY = { "3a", "L", "odd", "chase>", "R", "3b", "mid", "even", "chase<", "out", "pair" };
    static readonly string[] LATE = { "odd", "chase>", "pair2", "L", "4x", "even", "chase<", "R", "pair", "4x", "mid", "3b" };

    void Wave(int b)
    {
        float e = Elapsed;
        bool late = e > 35f;
        string p = late ? LATE[_wave % LATE.Length] : EARLY[_wave % EARLY.Length];
        int warn = e < 22f ? 3 : 2;                       // beats of warning
        int down = e < 30f ? 4 : 6;                       // beats gone
        float perm = e > 40f ? Mathf.Clamp01((e - 40f) / 50f) : 0f;   // chance a dropped tile stays gone
        int n = 0;
        for (int k = 0; k < TIERS; k++)
        {
            string pk = k == 1 ? Mirror(p) : p;
            for (int i = 0; i < N; i++)
            {
                int ii = k == 1 ? N - 1 - i : i;
                bool hit; int extra = 0;
                if (pk.StartsWith("chase"))
                {   // a 2-tile hole sweeping across the tier, one pair further every beat, each pair gone for 1 beat
                    // (was 3 tiles per beat gone for 3 beats = a 9-tile hole that swallowed the whole bottom tier: certain death)
                    bool right = pk[5] == '>' ^ k == 1;
                    int pos = right ? i : N - 1 - i;
                    hit = true; extra = pos / 2;
                }
                else hit = Pat(pk, ii, b);
                if (!hit) continue;
                var t = _t[k, i];
                if (t.state != 0) continue;
                Mark(t, b, warn + extra, pk.StartsWith("chase") ? 1 : down, pk.StartsWith("chase"));
                n++;
            }
        }
        _permChance = perm;
        _wave++;
        int gap = e < 25f ? 8 : 4;                          // a wave every 2 bars, then every bar
        _nextWaveBeat = b + gap;
        if (BotLog || _wave <= 3) Debug.Log($"[BeatFinal] wave {_wave} '{p}' marked {n} warn={warn} down={down} perm={perm:F2} t={e:F1} beat={b}");
    }
    float _permChance;

    void Mark(Tile t, int b, int warn, int down, bool chase = false)
    {
        t.state = 1; t.chase = chase; t.dropBeat = b + warn; t.backBeat = b + warn + down; t.markT = Time.time; t.markId = ++_markSeq;
    }

    void Drop(Tile t, int b)
    {
        t.state = 2; t.col.enabled = false; t.stand = 0f; t.fallT = 0f;
        t.perm = Random.value < _permChance;
        foreach (var pp in t.pips) pp.enabled = false;
        if (_dropLog < 6) { _dropLog++; Debug.Log($"[BeatFinal] drop tier {t.tier} tile {t.i} beat-phase={Beat.Phase:F2} perm={t.perm}"); }
    }

    void Back(Tile t, int b)
    {
        // somebody inside its box (falling through) → next beat
        var hit = Physics2D.OverlapBox(t.home, new Vector2(TW - 0.1f, TH), 0f);
        if (hit != null && hit.GetComponent<RacePlayer>() != null) { t.backBeat = b + 1; return; }
        t.state = 0; t.col.enabled = true; t.go.transform.position = t.home; t.popT = 0f; t.fallT = -1f;
    }

    void RestoreAll()
    {
        foreach (var t in _t) if (t != null) { t.state = 0; t.perm = false; t.col.enabled = true; t.go.transform.position = t.home; t.fallT = -1f; t.stand = 0f; foreach (var pp in t.pips) pp.enabled = false; }
    }

    // anti-camping: a tile carrying a racer for CAMP_BEATS gets marked (2-beat warning)
    readonly HashSet<Tile> _occ = new HashSet<Tile>();
    void Camping()
    {
        var rm = RaceManager.Instance; if (rm == null) return;
        _occ.Clear();
        foreach (var p in rm.GetActivePlayers())
        {
            if (p == null || !p.isActiveAndEnabled || !p.TryGetComponent<Rigidbody2D>(out var rb) || Mathf.Abs(rb.linearVelocity.y) > 0.6f) continue;
            var t = TileUnder(rb.position + Vector2.down * Contraption.HALF_H);
            if (t != null && t.state == 0) _occ.Add(t);
        }
        float lim = CAMP_BEATS * BeatSec;
        foreach (var t in _t)
        {
            if (t.state != 0) continue;
            if (_occ.Contains(t)) t.stand += Time.deltaTime; else t.stand = Mathf.Max(0f, t.stand - Time.deltaTime * 2f);
            if (t.stand >= lim) { Mark(t, Beat.Index, 2, Elapsed < 30f ? 4 : 6); t.stand = 0f; }
        }
    }

    // ───────────────────────────── visuals ─────────────────────────────
    void Visuals(int bi)
    {
        _pulse = Mathf.Max(0f, _pulse - Time.deltaTime * 4f);
        float flash = Beat.Phase < 0.35f ? 1f : 0f;
        foreach (var t in _t)
        {
            if (t == null) continue;
            var baseC = TierCol[t.tier];
            if (t.state == 0)
            {
                // dance floor: every 4th tile lights up, the lit set walks one tile per beat
                bool lit = ((t.i + bi) & 3) == 0;
                float glow = (lit ? 0.35f : 0.08f) * _pulse;
                t.sr.color = Color.Lerp(baseC, Color.white, glow);
                t.rim.color = new Color(1f, 1f, 1f, 0.15f + (lit ? 0.6f : 0.12f) * _pulse);
                if (t.popT >= 0f)
                {
                    t.popT += Time.deltaTime;
                    float s = t.popT < 0.15f ? Mathf.Lerp(0.6f, 1.08f, t.popT / 0.15f) : Mathf.Lerp(1.08f, 1f, (t.popT - 0.15f) / 0.1f);
                    t.go.transform.localScale = new Vector3(1f, s, 1f);
                    if (t.popT > 0.25f) { t.popT = -1f; t.go.transform.localScale = Vector3.one; }
                }
                foreach (var pp in t.pips) pp.enabled = false;
                // camping warning: the tile starts to blush in the last 2 beats
                float lim = CAMP_BEATS * BeatSec;
                if (t.stand > lim - 2f * BeatSec) t.sr.color = Color.Lerp(t.sr.color, new Color(1f, 0.35f, 0.3f), 0.35f);
            }
            else if (t.state == 1 && t.chase && t.dropBeat - bi > 2)
            {   // sweeping hole still far away: a soft red wash only, the blink starts 2 beats before this pair drops
                t.sr.color = Color.Lerp(baseC, new Color(1f, 0.3f, 0.3f), 0.22f + 0.1f * flash);
                t.rim.color = new Color(1f, 0.6f, 0.6f, 0.25f);
                foreach (var pp in t.pips) pp.enabled = false;
                t.go.transform.position = t.home;
            }
            else if (t.state == 1)
            {
                int left = Mathf.Clamp(t.dropBeat - bi, 0, 3);
                t.sr.color = flash > 0f ? Color.Lerp(baseC, Color.white, 0.75f) : Color.Lerp(baseC, new Color(1f, 0.18f, 0.2f), 0.7f);
                t.rim.color = new Color(1f, 0.95f, 0.8f, flash > 0f ? 0.95f : 0.3f);
                for (int p = 0; p < 3; p++)
                {
                    bool on = left == 3 ? true : left == 2 ? p != 1 : left == 1 ? p == 1 : false;   // 3 pips → 2 → 1
                    t.pips[p].enabled = on;
                }
                t.go.transform.position = t.home + new Vector3(left <= 1 ? Mathf.Sin(Time.time * 70f) * 0.04f : 0f, 0f, 0f);
            }
            else
            {
                if (t.fallT >= 0f)
                {   // drops away and fades
                    t.fallT += Time.deltaTime;
                    float f = t.fallT;
                    t.go.transform.position = t.home + new Vector3(0f, -0.5f * 30f * f * f, 0f);
                    var c = baseC; c.a = Mathf.Clamp01(1f - f / 0.35f); t.sr.color = c; t.rim.color = new Color(1, 1, 1, 0);
                    if (f > 0.35f) { t.fallT = -1f; t.go.transform.position = t.home; }
                }
                else
                {   // gone; one beat before it comes back a faint outline shows where
                    bool soon = !t.perm && t.backBeat - bi <= 1;
                    var c = baseC; c.a = soon ? 0.28f + 0.15f * flash : 0f; t.sr.color = c;
                    t.rim.color = new Color(1, 1, 1, soon ? 0.3f : 0f);
                }
            }
        }
    }

    static Sprite _tile, _rim, _pip;
    // lacquer dance-floor tile, grey so the tier colour tints it (32×10 px, 16 px/u → 2 × 0.625 u)
    static Sprite TileSprite => _tile ??= Contraption.Tex(32, 10, (x, y) =>
    {
        bool edge = x == 0 || x == 31 || y == 0 || y == 9;
        if (edge) return new Color(0.22f, 0.16f, 0.2f);
        if (y == 8) return new Color(1f, 1f, 1f);
        if (y == 7) return new Color(0.93f, 0.93f, 0.93f);
        if (y <= 2) return new Color(0.5f, 0.5f, 0.52f);
        bool inset = (x == 3 || x == 28) && y >= 3 && y <= 6 || (y == 3 || y == 6) && x >= 3 && x <= 28;
        if (inset) return new Color(0.66f, 0.66f, 0.68f);
        if ((x == 2 || x == 29) && (y == 7)) return new Color(1f, 0.95f, 0.75f);
        return new Color(0.8f, 0.8f, 0.82f);
    }, new Vector2(0.5f, 0.5f), 16);
    static Sprite RimSprite => _rim ??= Contraption.Tex(32, 2, (x, y) => x == 0 || x == 31 ? new Color(1, 1, 1, 0) : new Color(1f, 1f, 1f, y == 1 ? 1f : 0.5f), new Vector2(0.5f, 0.5f), 16);
    static Sprite PipSprite => _pip ??= Contraption.Tex(6, 6, (x, y) => { float dx = x - 2.5f, dy = y - 2.5f, r = dx * dx + dy * dy; return r > 7.5f ? new Color(0, 0, 0, 0) : r > 3.5f ? new Color(0.25f, 0.05f, 0.08f) : Color.white; }, new Vector2(0.5f, 0.5f), 20);

    // ───────────────────────────── queries ─────────────────────────────
    static bool BotLog => (Application.absoluteURL ?? "").Contains("botlog=1");
    static RacePlayer Human()
    {
        var rm = RaceManager.Instance; if (rm == null) return null;
        foreach (var p in rm.GetActivePlayers()) if (p != null && p.isHuman) return p;
        return null;
    }
    bool HumanNear()
    {
        var cam = Camera.main; return cam != null;
    }

    public static int TierOf(float feetY)
    {
        for (int k = 0; k < TIERS; k++) if (Mathf.Abs(feetY - TOP[k]) < 0.35f) return k;
        return -1;
    }
    /// the tier a body at this height would land on (the first tier top at or below it)
    public static int TierBelow(float feetY)
    {
        for (int k = 0; k < TIERS; k++) if (feetY > TOP[k] - 0.35f) return k;
        return TIERS;
    }
    Tile TileUnder(Vector2 feet)
    {
        int k = TierOf(feet.y); if (k < 0) return null;
        int i = Mathf.FloorToInt(feet.x / TW); if (i < 0 || i >= N) return null;
        return _t[k, i];
    }
    /// standing tile state for a body: 0 solid, 1 marked, 2 gone, -1 no tile
    public int StateAt(int k, int i) => k < 0 || k >= TIERS || i < 0 || i >= N ? 2 : _t[k, i].state;
    public int Alive(int k) { int n = 0; for (int i = 0; i < N; i++) if (_t[k, i].state != 2) n++; return n; }

    // ───────────────────────────── bots ─────────────────────────────
    class Bot { public float skill, react, retarget, jumpOk, off; public int tier = 0, tgt = -1, id; }
    static readonly Dictionary<RacePlayer, Bot> _bots = new Dictionary<RacePlayer, Bot>();
    const float RUN = 6.6f, V0 = 15f;

    static float Hash(int a, int b) => Mathf.Repeat(Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f, 1f);

    /// what this bot believes about tile (k,i): bad = gone, or a mark it has noticed (after its reaction time)
    bool Bad(Bot s, int k, int i)
    {
        if (k < 0 || k >= TIERS || i < 0 || i >= N) return true;
        var t = _t[k, i];
        if (t.state == 2) return true;
        if (t.state == 1)
        {
            float e = Elapsed;
            float miss = (1f - s.skill) * 0.22f + Mathf.Clamp01((e - 25f) / 60f) * 0.12f;
            float late = Hash(s.id, t.markId) < miss ? 1.3f : 0f;   // a mark noticed far too late (panic)
            bool seen = Time.time > t.markT + s.react + late;
            // the sweeping hole: a tile is only bad in the beat before its pair drops (otherwise the whole tier looks bad)
            return seen && (!t.chase || t.dropBeat - Beat.Index <= 1);
        }
        return t.stand > CAMP_BEATS * BeatSec * 0.55f && s.tgt != i;   // somebody's been standing there a while
    }

    public static void DriveBot(RacePlayer p, Rigidbody2D rb)
    {
        var f = Instance; if (f == null) return;
        if (!_bots.TryGetValue(p, out var s))
        {
            s = new Bot { skill = Random.Range(0.45f, 0.95f), id = _bots.Count + 1, off = Random.Range(-0.4f, 0.4f) };
            s.react = Mathf.Lerp(0.75f, 0.3f, s.skill);
            _bots[p] = s;
        }
        float now = Time.time;
        Vector2 pos = rb.position, feet = pos + Vector2.down * Contraption.HALF_H;
        float vy = rb.linearVelocity.y, vx = 0f;
        int k = TierOf(feet.y);
        int ci = Mathf.Clamp(Mathf.FloorToInt(pos.x / TW), 0, N - 1);
        bool grounded = k >= 0 && Mathf.Abs(vy) < 0.6f && f.StateAt(k, ci) != 2;
        if (grounded) s.tier = k;
        else if (feet.y < TOP[Mathf.Clamp(s.tier, 0, TIERS - 1)] - 0.6f) s.tier = Mathf.Min(TIERS - 1, TierBelow(feet.y));
        int tier = s.tier;

        bool tgtBad = s.tgt < 0 || f.Bad(s, tier, s.tgt);
        bool curBad = grounded && (f.Bad(s, tier, ci) || f._t[tier, ci].stand > CAMP_BEATS * BeatSec * 0.5f);
        if (now > s.retarget || tgtBad || (curBad && s.tgt == ci))
        {
            int best = -1; float bs = float.MinValue;
            for (int j = 0; j < N; j++)
            {
                if (f.Bad(s, tier, j)) continue;
                if (j == ci && curBad) continue;
                // reachable along the tier: no run of more than 2 bad tiles between us
                int run = 0, maxRun = 0, d = j > ci ? 1 : -1;
                // j == ci: no tiles between (the old loop ran q down to int overflow = a 40 s freeze)
                if (j != ci) for (int q = ci + d; q != j; q += d) { if (f.Bad(s, tier, q)) { run++; maxRun = Mathf.Max(maxRun, run); } else run = 0; }
                if (maxRun > 2) continue;
                float sc = -Mathf.Abs(j - ci) * 0.45f - maxRun * 0.8f + Random.Range(0f, 1.4f) * (1.2f - s.skill);
                // crowding
                foreach (var o in RaceManager.Instance.GetActivePlayers())
                    if (o != null && o != p && Mathf.Abs(o.transform.position.x - (j * TW + 1f)) < 1.6f && Mathf.Abs(o.transform.position.y - pos.y) < 1.5f) sc -= 1.2f;
                // the tile below this one is solid → a fall here isn't the end (skilled bots care)
                if (tier < TIERS - 1 && f.StateAt(tier + 1, j) != 0) sc -= 0.6f * s.skill;
                if (sc > bs) { bs = sc; best = j; }
            }
            s.tgt = best;
            s.retarget = now + Random.Range(1.4f, 3.2f);
        }

        if (s.tgt >= 0)
        {
            float tx = s.tgt * TW + TW * 0.5f + s.off;
            float dx = tx - pos.x;
            if (Mathf.Abs(dx) > 0.2f)
            {
                float dir = Mathf.Sign(dx);
                vx = dir * (Mathf.Abs(dx) < 0.8f ? RUN * 0.5f : RUN);
                if (grounded && now > s.jumpOk)
                {   // the next tile ahead is gone / about to go → jump the gap from our tile's edge
                    int ni = Mathf.FloorToInt((pos.x + dir * (Contraption.HALF_W + 0.3f)) / TW);
                    if (ni != ci && ni >= 0 && ni < N && f.Bad(s, tier, ni)) { vy = V0; s.jumpOk = now + 0.45f; vx = dir * RUN; }
                }
            }
        }
        else if (grounded && tier < TIERS - 1)
        {   // nowhere safe up here: step into a gap above solid floor
            int bestGap = -1; float bd = 99f;
            for (int j = 0; j < N; j++)
                if (f.StateAt(tier, j) == 2 && f.StateAt(tier + 1, j) == 0 && Mathf.Abs(j - ci) < bd) { bd = Mathf.Abs(j - ci); bestGap = j; }
            if (bestGap >= 0) vx = Mathf.Sign(bestGap * TW + 1f - pos.x) * RUN * 0.8f;
        }
        if (!grounded && s.tgt >= 0 && feet.y > TOP[tier] - 0.3f)
        {   // in the air over our tier: steer onto the target tile
            float tx = s.tgt * TW + TW * 0.5f;
            vx = Mathf.Abs(tx - pos.x) < 0.2f ? 0f : Mathf.Sign(tx - pos.x) * RUN;
        }
        vx = Mathf.Clamp(vx, pos.x < 0.8f ? 0f : -RUN, pos.x > W - 0.8f ? 0f : RUN);
        rb.linearVelocity = new Vector2(vx, vy);
        if (p.TryGetComponent<RacerBody>(out var body)) { body.ExtVx = 0f; body.IntentVx = vx; }
        if (BotLog && Mathf.FloorToInt(now) != Mathf.FloorToInt(now - Time.fixedDeltaTime))
            Debug.Log($"[BeatBot] {p.name} at {pos.x:F1},{pos.y:F1} tier={tier} gr={grounded} tile={ci} tgt={s.tgt}");
    }
}
