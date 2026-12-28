using System.Collections.Generic;
using UnityEngine;

/// KRIS 12-28 18:5x (b) COMPOSABLE HAZARDS (BlockType 56 KillBlock): one generic part instead of fixed-size sprites.
///   Block  = any w x h (tiled stone, 9-slice border), optional spike strips on any of its four faces (spk=LRTB).
///   Mover  = optional path rest -> rest + mv (u) on beat time: period (block.speed, beat-s) + phase (block.distance),
///            strikes inside the period (at=0,0.6 = two strokes), each: tell (shake + growing floor shadow) -> go (dn s,
///            ease slam = accelerating / smooth) -> hold at the end (hd) -> return (up, smooth). tw=t = a false twitch
///            (tell + a small dip, no stroke). Everything is level data, so the same part makes presses, side crushers,
///            closing jaws, sweeping walls or rising floors in any size / tempo / phase.
///   Kill rule: while the block travels toward its end every face kills (a press mid-stroke kills from any side);
///            otherwise spiked faces kill and plain faces are walls (the racer is pushed back out).
///   beat string: "spk=B;mv=0,-3.6;at=0,0.6;dn=0.14;hd=0.5;up=0.8;tl=0.35;tw=1.8;ease=smooth;rods=1"
/// No colliders that block (NavGraph never sees it); bots ask MovingHazard.AnyCoarseDanger / Inside like for the Crusher.
public class KillBlock : MovingHazard
{
    public Vector2 size = new Vector2(2.5f, 3f);
    public bool spkL, spkR, spkT, spkB; public float spikeLen = 0.5f;
    public Vector2 move;
    public float period = 2.4f, phase;
    public float[] strikes = { 0f };
    public float down = 0.14f, hold = 0.5f, up = 0.8f, tell = 0.35f, twitchAt = -1f, twitchDip = 0.35f;
    public bool smooth, rods = true;
    public string label = "";

    Vector2 _rest; Transform _body, _shadow; SpriteRenderer _bodySr, _shadowSr, _warnSr; readonly List<Transform> _rodT = new List<Transform>();
    int _slamId = -1; float _logT = -9f;
    const float TW_LEN = 0.28f;

    public static KillBlock Build(Transform parent, BlockData b, bool interactive)
    {
        var go = new GameObject("KillBlock"); go.transform.SetParent(parent, false);
        var kb = go.AddComponent<KillBlock>();
        kb.size = new Vector2(Mathf.Max(0.4f, b.w), Mathf.Max(0.4f, b.h));
        kb.period = Mathf.Max(0.6f, Mathf.Abs(b.speed) >= 0.6f ? Mathf.Abs(b.speed) : 2.4f);
        kb.phase = b.distance >= 0f && b.distance < 60f ? b.distance : 0f;
        kb.Parse(b.beat ?? "");
        kb.Init(b.Pos, interactive);
        if (!interactive) kb.enabled = false; else AccessFx.Hazard(go);
        return kb;
    }

    void Parse(string s)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var part in s.Split(';'))
        {
            int eq = part.IndexOf('='); if (eq <= 0) continue;
            string k = part.Substring(0, eq).Trim(), v = part.Substring(eq + 1).Trim();
            float F(string x) => float.TryParse(x, System.Globalization.NumberStyles.Float, inv, out float f) ? f : 0f;
            switch (k)
            {
                case "spk": spkL = v.Contains("L"); spkR = v.Contains("R"); spkT = v.Contains("T"); spkB = v.Contains("B"); break;
                case "sl": spikeLen = Mathf.Clamp(F(v), 0.2f, 1.2f); break;
                case "mv": { var xy = v.Split(','); if (xy.Length == 2) move = new Vector2(F(xy[0]), F(xy[1])); break; }
                case "at": { var a = v.Split(','); strikes = new float[a.Length]; for (int i = 0; i < a.Length; i++) strikes[i] = F(a[i]); break; }
                case "dn": down = Mathf.Max(0.05f, F(v)); break;
                case "hd": hold = Mathf.Max(0f, F(v)); break;
                case "up": up = Mathf.Max(0.05f, F(v)); break;
                case "tl": tell = Mathf.Max(0f, F(v)); break;
                case "tw": twitchAt = F(v); break;
                case "twd": twitchDip = F(v); break;
                case "ease": smooth = v == "smooth"; break;
                case "rods": rods = v != "0"; break;
                case "name": label = v; break;
            }
        }
    }

    // ── kinematics (beat time) ──
    float Env(float local)
    {
        if (local < down) { float k = local / down; return smooth ? k * k * (3f - 2f * k) : k * k; }
        if (local < down + hold) return 1f;
        if (local < down + hold + up) { float k = (local - down - hold) / up; return 1f - k * k * (3f - 2f * k); }
        return 0f;
    }
    float Local(float t, float s) => Mathf.Repeat(t + phase - s, period);
    /// travel 0..1 toward the end at beat time t
    public float Ext(float t)
    {
        float e = 0f;
        for (int i = 0; i < strikes.Length; i++) e = Mathf.Max(e, Env(Local(t, strikes[i])));
        return e;
    }
    float TwitchDip(float t)
    {
        if (twitchAt < 0f || move.sqrMagnitude < 0.01f) return 0f;
        float l = Local(t, twitchAt); if (l >= TW_LEN) return 0f;
        return Mathf.Sin(l / TW_LEN * Mathf.PI) * twitchDip;
    }
    bool Going(float t) { for (int i = 0; i < strikes.Length; i++) if (Local(t, strikes[i]) < down) return true; return false; }
    bool Holding(float t) { for (int i = 0; i < strikes.Length; i++) { float l = Local(t, strikes[i]); if (l >= down && l < down + hold) return true; } return false; }
    /// seconds (beat) until the next stroke starts, over all strikes
    float Until(float t) { float u = 99f; for (int i = 0; i < strikes.Length; i++) u = Mathf.Min(u, period - Local(t, strikes[i])); return u; }
    bool Telling(float t) => Until(t) < tell && Ext(t) < 0.05f;
    bool TwitchTell(float t) => twitchAt >= 0f && period - Local(t, twitchAt) < tell;

    Vector2 Offset(float t)
    {
        float m = move.magnitude; if (m < 0.01f) return Vector2.zero;
        Vector2 d = move / m;
        return move * Ext(t) + d * TwitchDip(t);
    }
    /// world rect (spikes included) with the block at offset o
    void Rect(Vector2 o, out Vector2 lo, out Vector2 hi)
    {
        Vector2 c = _rest + o, h = size * 0.5f;
        lo = c - h - new Vector2(spkL ? spikeLen : 0f, spkB ? spikeLen : 0f);
        hi = c + h + new Vector2(spkR ? spikeLen : 0f, spkT ? spikeLen : 0f);
    }
    void Column(out Vector2 lo, out Vector2 hi)
    {
        Rect(Vector2.zero, out var a, out var b); Rect(move, out var c, out var d);
        lo = Vector2.Min(a, c); hi = Vector2.Max(b, d);
    }

    // ── visuals ──
    public void Init(Vector2 rest, bool interactive)
    {
        _rest = rest; transform.position = rest;
        Color tint = Color.white;
        _body = new GameObject("block").transform; _body.SetParent(transform, false);
        _bodySr = _body.gameObject.AddComponent<SpriteRenderer>(); _bodySr.sprite = BlockSprite; _bodySr.sortingOrder = 7;   // ORCH 23:5x (4): above the map's roof spike strips (5)
        _bodySr.drawMode = SpriteDrawMode.Tiled; _bodySr.tileMode = SpriteTileMode.Continuous; _bodySr.size = size; _bodySr.color = tint;
        // spike strips: teeth point out of the face (SpikeSprite points +x, pivot at its base)
        void Strip(Vector2 faceC, Vector2 outN, float len)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.5f)); float w = len / n;
            Vector2 along = new Vector2(-outN.y, outN.x); float ang = Mathf.Atan2(outN.y, outN.x) * Mathf.Rad2Deg;
            for (int k = 0; k < n; k++)
            {
                var sr = Contraption.Part(_body, "tooth", SpikeSprite, faceC + along * (-len * 0.5f + w * (k + 0.5f)), new Vector3(spikeLen, w, 1f), 6);
                sr.transform.localRotation = Quaternion.Euler(0, 0, ang);
            }
        }
        Vector2 h = size * 0.5f;
        if (spkB) Strip(new Vector2(0, -h.y), Vector2.down, size.x);
        if (spkT) Strip(new Vector2(0, h.y), Vector2.up, size.x);
        if (spkL) Strip(new Vector2(-h.x, 0), Vector2.left, size.y);
        if (spkR) Strip(new Vector2(h.x, 0), Vector2.right, size.y);
        float m = move.magnitude;
        if (m > 0.01f)
        {
            Vector2 d = move / m, across = new Vector2(Mathf.Abs(d.y), Mathf.Abs(d.x));
            float acrossLen = Vector2.Dot(size, across);
            // the anchor: a dark housing plate on the back face at rest + two rods that stretch to the block's back face
            Vector2 back = -d * Vector2.Dot(h, new Vector2(Mathf.Abs(d.x), Mathf.Abs(d.y)));
            if (rods)
            {
                float ang = Mathf.Atan2(-d.y, -d.x) * Mathf.Rad2Deg;
                for (int s = -1; s <= 1; s += 2)
                {
                    var r = Contraption.Part(transform, "rod", RodSprite, back + across * (s * acrossLen * 0.28f), new Vector3(0.01f, 0.22f, 1f), 3).transform;
                    r.localRotation = Quaternion.Euler(0, 0, ang); _rodT.Add(r);
                }
                var hs = Contraption.Part(transform, "housing", HousingSprite, back - d * 0.2f, Vector3.one, 8);
                hs.drawMode = SpriteDrawMode.Sliced; hs.size = across * (acrossLen + 0.3f) + new Vector2(Mathf.Abs(d.x), Mathf.Abs(d.y)) * 0.45f;
            }
            // floor shadow where the leading face lands (grows during the tell and the stroke)
            Rect(move, out var lo, out var hi);
            Vector2 lead = (lo + hi) * 0.5f + d * Vector2.Dot((hi - lo) * 0.5f, new Vector2(Mathf.Abs(d.x), Mathf.Abs(d.y)));
            // ORCH 23:5x (1): a clear dark stripe lying ON the floor (it was a 0.11-u ellipse half inside the ground = -3 %)
            _shadowSr = Contraption.Part(transform, "shadow", ShadowSprite, lead - rest + d * 0.05f, Vector3.one, 2);   // over the grass cap band (≈ ±0.25 u around the surface)
            _shadow = _shadowSr.transform;
            _shadow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg);   // flat side across the stroke
            _shadow.localScale = new Vector3(acrossLen + 0.4f, 2f, 1f);
            _shadowSr.color = new Color(0, 0, 0, 0f);
            // warm warning glow on the striking face during the tell (inside the block, just behind the teeth)
            float hd = Vector2.Dot(h, new Vector2(Mathf.Abs(d.x), Mathf.Abs(d.y)));
            _warnSr = Contraption.Part(_body, "warn", WarnSprite, d * (hd - 0.2f), Vector3.one, 8);
            _warnSr.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg);
            _warnSr.transform.localScale = new Vector3(acrossLen - 0.1f, 0.8f, 1f);
            _warnSr.color = new Color(1f, 0.5f, 0.12f, 0f);
        }
        Pose(interactive ? Beat.T : 0f, 0f);
    }

    void Pose(float t, float jit)
    {
        Vector2 o = Offset(t);
        float m = move.magnitude; Vector2 d = m > 0.01f ? move / m : Vector2.zero;
        Vector2 j = new Vector2(Mathf.Abs(d.y), Mathf.Abs(d.x)) * jit + d * Mathf.Abs(jit) * 0.6f;
        _body.localPosition = o + j;
        float travel = Vector2.Dot(o, d);
        foreach (var r in _rodT) r.localScale = new Vector3(Mathf.Max(0.01f, travel + Mathf.Abs(jit)), 0.22f, 1f);
        if (_rodT.Count == 2)
        {
            // rods start at the housing (rest back face) and point along the stroke toward the block
            // (their sprite pivots at the left end; rotation is -d, so place their origin at the block's current back face)
            Vector2 h = size * 0.5f, back = -d * Vector2.Dot(h, new Vector2(Mathf.Abs(d.x), Mathf.Abs(d.y)));
            Vector2 across = new Vector2(Mathf.Abs(d.y), Mathf.Abs(d.x)); float acrossLen = Vector2.Dot(size, across);
            _rodT[0].localPosition = back + o + j - across * (acrossLen * 0.28f);
            _rodT[1].localPosition = back + o + j + across * (acrossLen * 0.28f);
        }
    }

    void Update()
    {
        if (_body == null) return;
        Column(out var clo, out var chi);
        if (!BeatCull.Visible((clo + chi) * 0.5f, Mathf.Max(chi.x - clo.x, chi.y - clo.y) * 0.5f + 1f)) return;
        float t = Beat.T, e = Ext(t);
        bool telling = Telling(t), tw = TwitchTell(t);
        float jit = (telling || tw) ? Mathf.Sin(t * 95f) * 0.07f : 0f;
        Pose(t, jit);
        if (_shadowSr != null)
        {
            float u = Until(t), k = telling ? 1f - u / Mathf.Max(0.01f, tell) : 0f;
            float a = Mathf.Max(telling ? 0.4f + 0.45f * k : 0f, e * 0.75f, tw ? 0.3f : 0f);
            _shadowSr.color = new Color(0.04f, 0.01f, 0.05f, a);
            float m = move.magnitude; Vector2 d = move / m; Vector2 across = new Vector2(Mathf.Abs(d.y), Mathf.Abs(d.x));
            float acrossLen = Vector2.Dot(size, across) + 0.4f;
            float g = Mathf.Max(0.7f + 0.3f * k, e);
            _shadow.localScale = new Vector3(acrossLen * g, 2f, 1f);
            if (_warnSr != null)
            {
                float wa = telling ? (0.35f + 0.4f * k) * (0.8f + 0.2f * Mathf.Sin(t * 40f)) : tw ? 0.3f : 0f;
                _warnSr.color = new Color(1f, 0.5f, 0.12f, wa);
            }
        }
        // the thud: once per stroke when it arrives
        if (move.sqrMagnitude > 0.01f)
            for (int i = 0; i < strikes.Length; i++)
            {
                float l = Local(t, strikes[i]);
                if (l >= down && l < down + 0.12f)
                {
                    int id = Mathf.FloorToInt((t + phase - strikes[i]) / period) * 8 + i;
                    if (id == _slamId) continue;
                    _slamId = id;
                    Rect(move, out var lo, out var hi); Vector2 d = move.normalized;
                    Vector2 lead = (lo + hi) * 0.5f + d * Vector2.Dot((hi - lo) * 0.5f, new Vector2(Mathf.Abs(d.x), Mathf.Abs(d.y)));
                    if (Mathf.Abs(d.y) > 0.5f) DashFx.SlamDust(lead, hi.x - lo.x, 6);
                    var cam = Camera.main;
                    if (cam != null)
                    {
                        float dist = ((Vector2)cam.transform.position - lead).magnitude;
                        if (dist < 9f) { Sfx.Play("bonk", 0.35f * (1f - dist / 9f) + 0.1f); CameraFollow.Instance?.Shake(0.05f * (1f - dist / 9f) + 0.02f, 0.08f); }
                    }
                }
            }
    }

    void FixedUpdate()
    {
        if (_body == null) return;
        float t = Beat.T;
        bool going = Going(t);
        Rect(Offset(t), out var lo, out var hi);
        var col = RacerBody.All;
        for (int i = col.Count - 1; i >= 0; i--)
        {
            var r = col[i];
            if (r == null || GhostFly.IsPhys(r)) continue;
            Vector2 p = r.transform.position;
            const float mercy = 0.12f;
            float pl = p.x + Contraption.HALF_W - mercy - lo.x, pr = hi.x - (p.x - Contraption.HALF_W + mercy);
            float pb = p.y + Contraption.HALF_H - mercy - lo.y, pt = hi.y - (p.y - Contraption.HALF_H + mercy);
            if (pl <= 0f || pr <= 0f || pb <= 0f || pt <= 0f) continue;
            var rp = r.GetComponent<RacePlayer>(); if (rp == null || rp.hasFinished) continue;
            // contacted face = the smallest penetration
            float min = Mathf.Min(Mathf.Min(pl, pr), Mathf.Min(pb, pt));
            bool spiked = (min == pl && spkL) || (min == pr && spkR) || (min == pb && spkB) || (min == pt && spkT);
            if (going || spiked)
            {
                if (r.IsHuman || (Application.absoluteURL ?? "").Contains("botlog=1"))
                    Debug.Log($"[KillBlock] {label} {r.name} {(going ? "crushed" : "spiked")} at ({p.x:F1},{p.y:F1}) act={(r.GetComponent<AIPlayer>() is AIPlayer ai ? ai.Act : "-")}");
                rp.Why = "crusher"; rp.Respawn();
                continue;
            }
            // plain face, not travelling: a wall — push the racer back out of that face
            var rb = r.Rb; Vector2 np = rb.position;
            if (min == pl) { np.x = lo.x - Contraption.HALF_W + mercy - 0.01f; if (rb.linearVelocity.x > 0f) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y); if (r.ExtVx > 0f) r.ExtVx = 0f; }
            else if (min == pr) { np.x = hi.x + Contraption.HALF_W - mercy + 0.01f; if (rb.linearVelocity.x < 0f) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y); if (r.ExtVx < 0f) r.ExtVx = 0f; }
            else if (min == pb) { np.y = lo.y - Contraption.HALF_H + mercy - 0.01f; if (rb.linearVelocity.y > 0f) rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f); }
            else { np.y = hi.y + Contraption.HALF_H - mercy + 0.01f; if (rb.linearVelocity.y < 0f) rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f); }
            rb.position = np;
            if (r.IsHuman && Time.time - _logT > 1f) { _logT = Time.time; Debug.Log($"[KillBlock] {label} wall {r.name} at ({p.x:F1},{p.y:F1})"); }
        }
    }

    // ── bots ──
    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        Column(out var lo, out var hi);
        if (p.x + rad < lo.x || p.x - rad > hi.x || p.y + rad < lo.y || p.y - rad > hi.y) return false;
        for (float s = 0f; s <= horizon; s += 0.05f)
        {
            float tt = Beat.Ahead(s);
            if (Telling(tt) || Going(tt) || Holding(tt)) return true;
            if (Ext(tt) > 0.2f) { Rect(Offset(tt), out var l2, out var h2); if (!(p.x + rad < l2.x || p.x - rad > h2.x || p.y + rad < l2.y || p.y - rad > h2.y)) return true; }
        }
        return false;
    }
    public override bool HitAt(Vector2 p, float rad, float t)
    {
        float tt = Beat.Ahead(t);
        Rect(Offset(tt), out var lo, out var hi);
        if (Going(tt) || Holding(tt)) { Rect(move, out var l2, out var h2); lo = Vector2.Min(lo, l2); hi = Vector2.Max(hi, h2); }
        return !(p.x + rad < lo.x || p.x - rad > hi.x || p.y + rad < lo.y || p.y - rad > hi.y);
    }
    public override bool Inside(Vector2 p)
    {
        Column(out var lo, out var hi);
        return p.x > lo.x - 0.2f && p.x < hi.x + 0.2f && p.y > lo.y - 0.2f && p.y < hi.y + 0.2f;
    }

    // ── bots in a press corridor (KRIS 18:5x: «bots time presses, wait in pockets») ──
    public static readonly List<KillBlock> Live = new List<KillBlock>();
    protected override void OnEnable() { base.OnEnable(); Live.Add(this); }
    protected override void OnDisable() { base.OnDisable(); Live.Remove(this); }
    bool Vertical => Mathf.Abs(move.y) > Mathf.Abs(move.x) && move.sqrMagnitude > 0.01f;
    /// does the block stay above a body standing on feetY for the next `secs` real seconds (beat look-ahead)?
    bool ClearFor(float feetY, float secs)
    {
        float top = feetY + Contraption.HALF_H * 2f + 0.06f;
        for (float s = 0f; s <= secs; s += 0.04f)
        {
            float tt = Beat.Ahead(s);
            if (Going(tt) || Holding(tt)) return false;
            Rect(Offset(tt), out var lo, out _);
            if (lo.y < top) return false;
        }
        return true;
    }
    /// any press column within `range` u of p on its row (bots: no dash here)
    public static bool Near(Vector2 p, float range)
    {
        foreach (var k in Live)
        {
            if (k == null || !k.isActiveAndEnabled) continue;
            k.Column(out var lo, out var hi);
            if (p.y > lo.y - 1.5f && p.y < hi.y + 0.5f && p.x > lo.x - range && p.x < hi.x + range) return true;
        }
        return false;
    }
    /// ORCH 23:5x (2): a racer (body centre c) standing in a press pocket or within 2 u of a vertical press column on its own
    /// floor — body-contact pushes and the bots' blob separation must not move him there (the crowd shoved people into presses)
    public static bool Sheltered(Vector2 c)
    {
        if (Live.Count == 0) return false;
        float fy = c.y - Contraption.HALF_H;
        foreach (var k in Live)
        {
            if (k == null || !k.isActiveAndEnabled || !k.Vertical) continue;
            k.Column(out var lo, out var hi);
            if (lo.y > fy + 1.0f || hi.y < fy + 0.3f) continue;
            if (c.x > lo.x - 2f - Contraption.HALF_W && c.x < hi.x + 2f + Contraption.HALF_W) return true;   // 2 u: a contact slide carries ~1-2 u
        }
        return false;
    }
    static float _humStillT = -1f; static int _humStillF = -1;
    /// a racer stands in the pocket [a0, a1] (forward coordinate x*dir) on this floor? An idle human stops counting after 3 s
    /// (otherwise a player parked in a pocket would hold the whole field behind him)
    static bool PocketTaken(float a0, float a1, int dir, float feetY)
    {
        foreach (var r in RacerBody.All)
        {
            if (r == null || !r.isActiveAndEnabled || GhostFly.IsPhys(r)) continue;
            Vector2 p = r.transform.position;
            if (Mathf.Abs(p.y - Contraption.HALF_H - feetY) > 0.5f) continue;
            float a = p.x * dir; if (a <= a0 + 0.05f || a >= a1 - 0.05f) continue;
            if (r.IsHuman)
            {
                if (Time.frameCount != _humStillF)
                {
                    _humStillF = Time.frameCount;
                    bool still = r.Rb != null && r.Rb.linearVelocity.sqrMagnitude < 0.25f;
                    _humStillT = still ? (_humStillT < 0f ? Time.time : _humStillT) : -1f;
                }
                if (_humStillT >= 0f && Time.time - _humStillT > 3f) continue;
            }
            return true;
        }
        return false;
    }
    static readonly List<KillBlock> _row = new List<KillBlock>();
    /// A bot walking along a floor through vertical presses: returns true when it is in / at a corridor and sets the walk
    /// direction: dir = cross now, 0 = wait (centred in the pocket), -dir = step back out of a press.
    public static bool Plan(Vector2 feet, int dir, float speed, out int move)
    {
        move = dir; if (Live.Count == 0 || dir == 0) return false;
        _row.Clear();
        foreach (var k in Live)
        {
            if (k == null || !k.isActiveAndEnabled || !k.Vertical) continue;
            k.Column(out var lo, out var hi);
            if (lo.y > feet.y + 1.0f || hi.y < feet.y + 0.3f) continue;          // its stroke does not reach this floor
            if (hi.x < feet.x - 6f || lo.x > feet.x + 6f) continue;
            _row.Add(k);
        }
        if (_row.Count == 0) return false;
        const float HW = Contraption.HALF_W - 0.12f;                         // body half width minus the mercy
        float v = Mathf.Max(2.5f, speed * 0.8f);
        // forward coordinate: a = x * dir; each column = [a0, a1] in that frame
        float x = feet.x * dir;
        KillBlock cur = null, nxt = null, prev = null; float c0 = 0, c1 = 0, n0 = 1e9f, n1 = 0, p1 = -1e9f, nn0 = 1e9f;
        foreach (var k in _row)
        {
            k.Column(out var lo, out var hi);
            float a0 = Mathf.Min(lo.x * dir, hi.x * dir), a1 = Mathf.Max(lo.x * dir, hi.x * dir);
            if (x + HW > a0 && x - HW < a1) { cur = k; c0 = a0; c1 = a1; }
            else if (a0 >= x && a0 < n0) { nxt = k; n0 = a0; n1 = a1; }
            else if (a1 <= x && a1 > p1) { prev = k; p1 = a1; }
        }
        if (cur != null)
        {   // inside a press column: leave it the way that stays clear long enough
            float tf = (c1 - (x - HW)) / v + 0.12f, tb = ((x + HW) - c0) / v + 0.12f;
            if (cur.ClearFor(feet.y, tf + 0.1f)) { move = dir; return true; }
            if (cur.ClearFor(feet.y, tb + 0.1f)) { move = -dir; return true; }
            move = tf <= tb ? dir : -dir; return true;
        }
        if (nxt == null || n0 - (x + HW) > 2.2f) return false;                // nothing close ahead: normal nav
        foreach (var k in _row)
        {   // the column after the next one: [n1, nn0] is the pocket the crossing ends in
            if (k == nxt) continue;
            k.Column(out var lo, out var hi);
            float a0 = Mathf.Min(lo.x * dir, hi.x * dir);
            if (a0 >= n1 - 0.01f && a0 < nn0) nn0 = a0;
        }
        // ORCH 23:5x (2): never step into a pocket someone already stands in — wait in this one
        bool taken = nn0 - n1 < 3.2f && PocketTaken(n1, nn0, dir, feet.y);
        float tc = (n1 - (x - HW)) / v + 0.18f;                               // cross the whole next column
        if (!taken && nxt.ClearFor(feet.y, tc + 0.12f)) { move = dir; return true; }
        // wait: centred in the pocket (or 1 u before the first press)
        float want = prev != null && n0 - p1 < 3.2f ? (p1 + n0) * 0.5f : n0 - HW - 1.0f;
        float dx = want - x;
        move = Mathf.Abs(dx) < 0.12f ? 0 : (dx > 0 ? dir : -dir);
        return true;
    }

    // ── art (generated, Point) ──
    static Sprite _blockS, _spikeS, _rodS, _houseS, _shadowS;
    // stone block with a dark outline and a lacquer-and-black hazard band, 9-slice border 3 px (centre tiles)
    static Sprite BlockSprite
    {
        get
        {
            if (_blockS != null) return _blockS;
            const int N = 16;
            var t = new Texture2D(N, N) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                Color c;
                if (x == 0 || y == 0 || x == N - 1 || y == N - 1) c = new Color(0.12f, 0.1f, 0.14f);
                else if (x < 3 || y < 3 || x > N - 4 || y > N - 4) c = (((x + y) / 2) % 2 == 0) ? Contraption.Lacquer : new Color(0.14f, 0.1f, 0.12f);
                else c = (x == 8 || y == 9 || (y == 5 && x < 8) || (y == 13 && x > 8)) ? Contraption.StoneDark : Contraption.Stone;
                t.SetPixel(x, y, c);
            }
            t.Apply();
            _blockS = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 16, 0, SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
            return _blockS;
        }
    }
    static Sprite SpikeSprite => _spikeS ??= Contraption.Tex(10, 10, (x, y) =>
    {
        float half = 4.5f * (1f - x / 10f), dy = Mathf.Abs(y - 4.5f);
        if (dy > half + 0.5f) return new Color(0, 0, 0, 0);
        if (dy > half - 0.6f) return new Color(0.12f, 0.1f, 0.14f);
        if (x >= 7) return new Color(0.85f, 0.2f, 0.18f);
        return y > 4.5f ? new Color(0.9f, 0.92f, 0.96f) : new Color(0.6f, 0.63f, 0.7f);
    }, new Vector2(0f, 0.5f), 10);
    static Sprite RodSprite => _rodS ??= Contraption.Tex(8, 8, (x, y) =>
        y == 0 || y == 7 ? Contraption.StoneDark : ((x / 2) % 2 == 0 ? new Color(0.55f, 0.55f, 0.6f) : new Color(0.75f, 0.75f, 0.8f)), new Vector2(0f, 0.5f), 8);
    static Sprite HousingSprite
    {
        get
        {
            if (_houseS != null) return _houseS;
            var t = new Texture2D(12, 12) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 12; y++) for (int x = 0; x < 12; x++)
                t.SetPixel(x, y, (x == 0 || y == 0 || x == 11 || y == 11) ? new Color(0.1f, 0.08f, 0.12f)
                    : ((x == 2 || x == 9) && (y == 2 || y == 9)) ? Contraption.Gold : new Color(0.24f, 0.2f, 0.26f));
            t.Apply();
            _houseS = Sprite.Create(t, new Rect(0, 0, 12, 12), new Vector2(0.5f, 0.5f), 24, 0, SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
            return _houseS;
        }
    }
    static Sprite ShadowSprite => _shadowS ??= Contraption.Tex(32, 8, (x, y) =>
    {
        float ex = Mathf.Clamp01(Mathf.Min(x + 0.5f, 31.5f - x) / 4f);          // soft 4-px ends
        float ey = y <= 5 ? 1f : 1f - (y - 5) / 3.5f;                          // solid on the floor, soft top
        return new Color(1f, 1f, 1f, ex * ey);
    }, new Vector2(0.5f, 0.5f), 32);
    static Sprite _warnS;
    // the striking face's glow: brightest at the face (y 0), fading into the block
    static Sprite WarnSprite => _warnS ??= Contraption.Tex(16, 8, (x, y) =>
    {
        float ex = Mathf.Clamp01(Mathf.Min(x + 0.5f, 15.5f - x) / 2f);
        return new Color(1f, 1f, 1f, ex * (1f - y / 8f));
    }, new Vector2(0.5f, 0.5f), 16);
}
