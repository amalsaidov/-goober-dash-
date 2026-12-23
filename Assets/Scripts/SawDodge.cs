using System.Collections.Generic;
using UnityEngine;

/// Match 2.0 M19 — SUPER ROUND «Пилорама» (saw dodge), the 4 → 1 final in Resources/Levels/final_saws.json
/// (hand layout: Docs/handmaps/m19_sawmill.py). No lava: saws come in hand-written waves and everything speeds up
/// (Beat.Rate 1 → 2.4, the deck rail saws and the stage saw arm too). Touch a blade = out, last one standing wins.
///   Roller  — rolls along the floor from a wall (blinking chevron at that wall first): jump it or stand on a deck.
///   Drop    — falls from the roof through a red-marked column (cuts decks too), then rolls off to the nearest wall.
///   Hopper  — bounces across the floor in low arcs: jump it at the bottom or run under it at the top.
/// Bots (DriveBot): look ahead with MovingHazard.AnyHitAt and pick the escape (jump / jump-run / run) whose first hit
/// comes latest; between threats they walk to the least-threatened spot (floor, decks, stage). Each threat a bot
/// "misses" with a skill-based chance that grows with the speed, so the round always thins out.
public class SawDodge : MonoBehaviour
{
    public static SawDodge Instance;
    public const float W = 30f, ROOF = 19.2f;
    float _t, _next; int _wave; bool _ran;

    void OnEnable() { Instance = this; Beat.Warp(true); Beat.Rate = 1f; }
    void OnDisable()
    {
        if (Instance == this) Instance = null;
        Beat.Warp(false);
        FlyingSaw.ClearAll();
        _bots.Clear(); _solids.Clear();
    }

    void Update()
    {
        Beat.Tick(Time.deltaTime);
        var rm = RaceManager.Instance;
        bool live = rm != null && rm.IsRacing && RaceManager.SurvivalOn;
        if (!live)
        {
            if (_ran) { FlyingSaw.ClearAll(); Beat.Rate = 1f; _ran = false; }   // round over: blades away, no podium cuts
            return;
        }
        if (!_ran) { _ran = true; _t = 0f; _next = 3.5f; _wave = 0; Debug.Log("[SawFinal] waves start"); }
        _t += Time.deltaTime;
        Beat.Rate = Mathf.Min(2.4f, 1f + Mathf.Max(0f, _t - 4f) / 30f);
        if (_t >= _next)
        {
            Wave(_wave++);
            _next = _t + 2.6f / Mathf.Pow(Beat.Rate, 0.7f);
        }
    }

    // ── hand-written wave order (loops; the speed-up does the rest) ──
    static readonly string[] WAVES = { "R<", "R>", "D1", "H<", "RR", "D2", "R>", "H>", "D1R", "R<", "D3", "HH", "RR", "D2R" };

    void Wave(int i)
    {
        string w = WAVES[i % WAVES.Length];
        bool left = w.Contains("<") || (!w.Contains(">") && Random.value < 0.5f);
        float tell = Mathf.Max(0.45f, 0.95f / Mathf.Sqrt(Beat.Rate));
        switch (w)
        {
            case "R<": case "R>": FlyingSaw.Roller(left, tell); break;
            case "RR": FlyingSaw.Roller(true, tell); FlyingSaw.Roller(false, tell); break;
            case "H<": case "H>": FlyingSaw.Hopper(left, tell); break;
            case "HH": FlyingSaw.Hopper(true, tell); FlyingSaw.Hopper(false, tell + 0.9f); break;
            case "D1": case "D2": case "D3":
            {
                int n = w[1] - '0';
                for (int k = 0; k < n; k++) FlyingSaw.Drop(DropX(k), tell + k * 0.35f);
                break;
            }
            case "D1R": FlyingSaw.Drop(DropX(0), tell); FlyingSaw.Roller(left, tell + 0.4f); break;
            case "D2R": FlyingSaw.Drop(DropX(0), tell); FlyingSaw.Drop(DropX(1), tell + 0.3f); FlyingSaw.Roller(left, tell + 0.8f); break;
        }
        if (BotLog) Debug.Log($"[SawFinal] wave {i} {w} rate={Beat.Rate:F2} t={_t:F1}");
    }

    /// first drop aims at a racer (the human 40 %), the rest land at random columns
    float DropX(int k)
    {
        var rm = RaceManager.Instance;
        if (k == 0 && rm != null)
        {
            var alive = rm.GetActivePlayers();
            RacePlayer pick = null;
            foreach (var p in alive) if (p != null && p.isHuman && p.isActiveAndEnabled && Random.value < 0.4f) pick = p;
            if (pick == null && alive.Count > 0) pick = alive[Random.Range(0, alive.Count)];
            if (pick != null) return Mathf.Clamp(pick.transform.position.x + Random.Range(-0.6f, 0.6f), 1.2f, W - 1.2f);
        }
        return Random.Range(1.5f, W - 1.5f);
    }

    static bool BotLog => (Application.absoluteURL ?? "").Contains("botlog=1");

    // ───────────────────────────── bots ─────────────────────────────
    class Bot { public float skill, tx, retarget, jumpOk; public BoxCollider2D tgt, climb; public bool decided, ignore; }
    static readonly Dictionary<RacePlayer, Bot> _bots = new Dictionary<RacePlayer, Bot>();
    static readonly List<BoxCollider2D> _solids = new List<BoxCollider2D>();
    const float RAD = 0.72f, V0 = 15f, RUN = 7f;

    static void Solids()
    {
        _solids.RemoveAll(c => c == null);
        if (_solids.Count > 0) return;
        var root = GameObject.Find("CustomTrack"); if (root == null) return;
        foreach (var bc in root.GetComponentsInChildren<BoxCollider2D>(true))
            if (!bc.isTrigger && (bc.name == "Ground" || bc.name == "Platform") && bc.bounds.max.y < 15f && bc.bounds.size.x >= 3f) _solids.Add(bc);
    }

    static BoxCollider2D Support(Vector2 feet)
    {
        foreach (var c in _solids)
        {
            var b = c.bounds;
            if (Mathf.Abs(feet.y - b.max.y) < 0.2f && feet.x > b.min.x - 0.3f && feet.x < b.max.x + 0.3f) return c;
        }
        return null;
    }

    /// solid ceiling / floor heights (body-centre limits) over x, from the arena's solids
    static void Limits(float x, float y, out float lo, out float hi)
    {
        lo = Contraption.HALF_H; hi = 99f;
        foreach (var c in _solids)
        {
            var b = c.bounds;
            if (x < b.min.x - Contraption.HALF_W || x > b.max.x + Contraption.HALF_W) continue;
            if (b.min.y >= y + 0.2f) hi = Mathf.Min(hi, b.min.y - Contraption.HALF_H);
            else if (b.max.y <= y - Contraption.HALF_H + 0.25f) lo = Mathf.Max(lo, b.max.y + Contraption.HALF_H);
        }
    }

    /// first time (s) a ballistic path (start vy0, steer vx) gets cut; 99 = clean. Lands on the floor under it,
    /// bonks the deck above it (solid decks: a hop under one goes nowhere).
    static float FirstHit(Vector2 pos, float vx, float vy0, float g)
    {
        float x = pos.x, y = pos.y, vy = vy0;
        const float dt = 0.05f;
        for (float t = dt; t <= 1.4f; t += dt)
        {
            x = Mathf.Clamp(x + vx * dt, 0.6f, W - 0.6f);
            vy -= g * dt; y += vy * dt;
            Limits(x, y, out float lo, out float hi);
            if (y > hi) { y = hi; vy = Mathf.Min(0f, vy); }
            if (y < lo && vy <= 0f) { y = lo; vy = 0f; }
            if (MovingHazard.AnyHitAt(new Vector2(x, y), RAD, t)) return t;
        }
        return 99f;
    }

    /// how threatened a standing spot is over the next ~2.5 s (0 = calm)
    static int SpotThreat(Vector2 p)
    {
        int n = 0;
        for (float t = 0.3f; t <= 2.6f; t += 0.45f) if (MovingHazard.AnyHitAt(p, RAD + 0.3f, t)) n++;
        return n;
    }

    public static void DriveBot(RacePlayer p, Rigidbody2D rb)
    {
        Solids();
        if (!_bots.TryGetValue(p, out var s))
        {
            s = new Bot { skill = Random.Range(0.5f, 0.95f), tx = p.transform.position.x, retarget = 0f };
            _bots[p] = s;
        }
        float now = Time.time, g = Mathf.Abs(Physics2D.gravity.y) * Mathf.Max(0.1f, rb.gravityScale);
        Vector2 pos = rb.position, feet = pos + Vector2.down * Contraption.HALF_H;
        var sup = Mathf.Abs(rb.linearVelocity.y) < 0.6f ? Support(feet) : null;
        bool grounded = sup != null && Mathf.Abs(rb.linearVelocity.y) < 0.6f;
        if (BotLog && Mathf.FloorToInt(now) != Mathf.FloorToInt(now - Time.fixedDeltaTime)) Debug.Log($"[SawBot] {p.name} at {pos.x:F1},{pos.y:F1} v={rb.linearVelocity.x:F1},{rb.linearVelocity.y:F1} gr={grounded} sup={(sup != null ? sup.bounds.max.y.ToString("F1") : "-")} tx={s.tx:F1}");
        float vx = rb.linearVelocity.x, vy = rb.linearVelocity.y;

        // 1) threat: dodge (once decided per threat — a missed read stays missed)
        const float horizon = 0.7f;
        bool threat = MovingHazard.AnyDanger(pos, RAD, horizon);
        if (grounded && !threat && Mathf.Abs(vx) > 0.5f)
            for (float t = 0.1f; t <= 0.3f && !threat; t += 0.1f) threat = MovingHazard.AnyHitAt(pos + new Vector2(vx * t, 0f), RAD, t);
        if (!threat) s.decided = false;
        else if (!s.decided)
        {
            s.decided = true;
            float miss = (1f - s.skill) * 0.1f * Beat.Rate + 0.05f * (Beat.Rate - 1f);
            s.ignore = Random.value < miss;
            if (BotLog) Debug.Log($"[SawBot] {p.name} threat at {pos.x:F1},{pos.y:F1} ignore={s.ignore} rate={Beat.Rate:F2}");
        }
        bool dodging = false;
        // a "missed" read still reacts, just far too late (looks like a human panic, sometimes even works)
        float stay = threat && grounded ? FirstHit(pos + new Vector2(s.ignore ? vx * 0.05f : 0f, 0f), 0f, 0f, g) : 99f;
        float act = Mathf.Lerp(0.24f, 0.34f, s.skill);   // react this long before the blade would arrive
        if (threat && !s.ignore && grounded && stay > act) { vx = 0f; dodging = true; }   // seen it: hold still, wait for the moment
        else if (threat && grounded && (!s.ignore || stay < 0.1f))
        {
            float toT = Mathf.Sign(s.tx - pos.x); if (toT == 0f) toT = 1f;
            float[] vxs = { 0f, toT * RUN, -toT * RUN };
            float best = -1f; float bvx = 0f; bool bj = false;
            foreach (bool j in new[] { false, true })
                foreach (var cvx in vxs)
                {
                    if (!j && cvx == 0f) continue;
                    if (j && now <= s.jumpOk) continue;
                    float h = FirstHit(pos, cvx, j ? V0 : 0f, g) + (j ? 0.04f : 0f) + (cvx == 0f ? 0.02f : 0f);   // ties: hop in place (running from a roller only ends at the wall)
                    if (h > best) { best = h; bvx = cvx; bj = j; }
                }
            vx = bvx; dodging = true;
            if (BotLog) Debug.Log($"[SawBot] {p.name} dodge x={pos.x:F1} jump={bj} vx={bvx:F1} firstHit={best:F2} stayHit={FirstHit(pos, 0f, 0f, g):F2}");
            if (bj) { vy = V0; s.jumpOk = now + 0.35f; s.climb = null; }
        }

        if (threat && !s.ignore && !grounded)
        {   // in the air: steer to the side whose fall stays clear
            float best = -1f, bvx = vx;
            foreach (var cvx in new[] { vx, 0f, RUN, -RUN })
            {
                float h = FirstHit(pos, cvx, vy, g) + (cvx == vx ? 0.03f : 0f);
                if (h > best) { best = h; bvx = cvx; }
            }
            vx = bvx; dodging = true; s.climb = null;
        }

        // 2) calm: walk / climb to the quietest spot
        if (!dodging)
        {
            if (now > s.retarget || s.tgt == null)
            {
                float bestScore = float.MinValue;
                foreach (var c in _solids)
                {
                    var b = c.bounds; float top = b.max.y;
                    if (top > feet.y + 2.9f) continue;                              // stage only from a deck
                    for (float x = Mathf.Max(b.min.x + 0.6f, 1f); x <= Mathf.Min(b.max.x - 0.6f, W - 1f); x += 1f)
                    {
                        Limits(x, top + Contraption.HALF_H, out _, out float ceil);
                        float sc = -SpotThreat(new Vector2(x, top + Contraption.HALF_H)) * 2f - (ceil < top + 4f ? 1.6f : 0f) - Mathf.Abs(x - pos.x) * 0.08f
                                   - (top > feet.y + 0.5f ? 0.6f + (1f - s.skill) * 2f : 0f) + Random.Range(0f, 1.2f);
                        foreach (var o in RaceManager.Instance.GetActivePlayers())
                            if (o != null && o != p && Mathf.Abs(o.transform.position.x - x) < 1.4f && Mathf.Abs(o.transform.position.y - (top + 0.7f)) < 1f) sc -= 0.6f;
                        if (sc > bestScore) { bestScore = sc; s.tgt = c; s.tx = x; }
                    }
                }
                s.retarget = now + Random.Range(2.2f, 4.2f);
            }
            if (grounded && s.tgt != null)
            {
                var b = s.tgt.bounds; float top = b.max.y;
                if (top > feet.y + 0.5f && sup != s.tgt)
                {   // higher: stand beside it (or on our tier's nearest end), jump straight up, steer on once above
                    float hw = Contraption.HALF_W;
                    float eL = b.min.x - hw - 0.25f, eR = b.max.x + hw + 0.25f;
                    var sb = sup.bounds;
                    bool okL = eL > sb.min.x && eL < sb.max.x && eL > 0.7f, okR = eR > sb.min.x && eR < sb.max.x && eR < W - 0.7f;
                    float ex;
                    if (okL || okR) ex = (!okR || (okL && Mathf.Abs(pos.x - eL) < Mathf.Abs(pos.x - eR))) ? eL : eR;
                    else ex = b.center.x < sb.center.x ? sb.min.x + 0.25f : sb.max.x - 0.25f;
                    if (Mathf.Abs(pos.x - ex) > 0.25f) vx = Mathf.Sign(ex - pos.x) * RUN;
                    else if (now > s.jumpOk && FirstHit(pos, 0f, V0, g) > 90f)
                    { vx = 0f; vy = V0; s.jumpOk = now + 0.4f; s.climb = s.tgt; }
                    else vx = 0f;
                }
                else vx = Mathf.Abs(s.tx - pos.x) < 0.3f ? 0f : Mathf.Sign(s.tx - pos.x) * RUN * 0.85f;
            }
            else if (!grounded && s.climb != null)
            {
                var b = s.climb.bounds;
                if (feet.y > b.max.y + 0.1f) vx = Mathf.Sign(Mathf.Clamp(s.tx, b.min.x + 0.5f, b.max.x - 0.5f) - pos.x) * RUN;
                else vx = 0f;
                if (vy < 0f && feet.y < b.max.y - 0.3f) s.climb = null;   // missed: fall, retry
            }
        }
        if (grounded && sup == s.climb) s.climb = null;
        rb.linearVelocity = new Vector2(vx, vy);
        if (p.TryGetComponent<RacerBody>(out var body)) { body.ExtVx = 0f; body.IntentVx = vx; }
    }
}

/// A free saw of the final: telegraphed, then rolls / falls / bounces on hazard time (× Beat.Rate).
public class FlyingSaw : MovingHazard
{
    static readonly List<FlyingSaw> _all = new List<FlyingSaw>();
    Vector2 _p, _v; float _g, _bounce, _floorY, _roll, _arm, _size; bool _drop; Transform _blade; SpriteRenderer _bsr, _tell; Collider2D _col;
    const float KILL = 0.4f;   // collider radius at scale 1 (MovingHazard.AddBlade)

    public static void ClearAll()
    {
        for (int i = _all.Count - 1; i >= 0; i--) if (_all[i] != null) Destroy(_all[i].gameObject);
        _all.Clear();
    }

    static FlyingSaw Make(string n, Vector2 p, Vector2 v, float g, float bounce, float size, float arm)
    {
        var root = GameObject.Find("CustomTrack");
        var go = new GameObject(n); if (root != null) go.transform.SetParent(root.transform, false);
        var s = go.AddComponent<FlyingSaw>();
        s._p = p; s._v = v; s._g = g; s._bounce = bounce; s._size = size; s._floorY = size * 0.5f; s._arm = arm;
        go.transform.position = p;
        var b = new GameObject("blade").transform; b.SetParent(go.transform, false);
        var rb = b.gameObject.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic;
        AddBlade(b, size);
        s._blade = b; s._bsr = b.GetComponent<SpriteRenderer>(); s._col = b.GetComponent<Collider2D>();
        s._bsr.enabled = false; s._col.enabled = false;
        AccessFx.Hazard(go);   // U44 outline
        _all.Add(s);
        return s;
    }

    public static void Roller(bool fromLeft, float tell)
    {
        float sz = 1.2f;
        var s = Make("Roller", new Vector2(fromLeft ? 0.7f : SawDodge.W - 0.7f, sz * 0.5f), new Vector2(fromLeft ? 6.5f : -6.5f, 0f), 0f, 0f, sz, tell);
        s.Tell(Chevron, new Vector3(fromLeft ? 0.55f : SawDodge.W - 0.55f, 0.75f, 0f), new Vector3(fromLeft ? 1f : -1f, 1f, 1f));
    }

    public static void Hopper(bool fromLeft, float tell)
    {
        float sz = 1.0f;
        var s = Make("Hopper", new Vector2(fromLeft ? 0.7f : SawDodge.W - 0.7f, sz * 0.5f), new Vector2(fromLeft ? 4.6f : -4.6f, 10f), 30f, 10f, sz, tell);
        s.Tell(Chevron, new Vector3(fromLeft ? 0.55f : SawDodge.W - 0.55f, 2.0f, 0f), new Vector3(fromLeft ? 1f : -1f, 1f, 1f));
    }

    public static void Drop(float x, float tell)
    {
        float sz = 1.3f;
        var s = Make("Drop", new Vector2(x, SawDodge.ROOF), new Vector2(0f, -5f), 30f, 0f, sz, tell);
        s._drop = true; s._roll = x < SawDodge.W * 0.5f ? -6f : 6f;   // after landing: off to the nearest wall
        s.Tell(Column, new Vector3(x, SawDodge.ROOF * 0.5f, 0f), new Vector3(sz * 0.9f, SawDodge.ROOF, 1f));
    }

    void Tell(Sprite sp, Vector3 at, Vector3 scale)
    {
        var t = new GameObject("tell").transform; t.SetParent(transform, false);
        t.position = at; t.localScale = scale;
        _tell = t.gameObject.AddComponent<SpriteRenderer>(); _tell.sprite = sp; _tell.sortingOrder = 2;
    }

    /// advance a saw state by dt of hazard time
    void Step(ref Vector2 p, ref Vector2 v, ref float roll, float dt)
    {
        v.y -= _g * dt;
        p += v * dt;
        if (p.y < _floorY && v.y < 0f)
        {
            p.y = _floorY;
            if (_bounce > 0f) v.y = _bounce;
            else { v.y = 0f; if (_drop && roll != 0f) { v.x = roll; roll = 0f; } }
        }
    }

    Vector2 PosIn(float t)
    {   // position t real seconds from now (waits out the telegraph first)
        Vector2 p = _p, v = _v; float roll = _roll;
        float left = t - Mathf.Max(0f, _arm);
        if (left <= 0f) return p;
        float h = left * Beat.Rate;
        while (h > 0f) { float d = Mathf.Min(0.04f, h); Step(ref p, ref v, ref roll, d); h -= d; }
        return p;
    }

    void Update()
    {
        if (_arm > 0f)
        {
            _arm -= Time.deltaTime;
            if (_tell != null) _tell.color = new Color(1f, 1f, 1f, Mathf.Repeat(Time.time * 8f, 1f) < 0.55f ? 0.95f : 0.35f);
            if (_arm <= 0f)
            {
                if (_tell != null) Destroy(_tell.gameObject);
                _bsr.enabled = true; _col.enabled = true;
                if (Camera.main != null && Mathf.Abs(Camera.main.transform.position.x - _p.x) < 14f) Sfx.Play(_drop ? "whoosh" : "dash", 0.5f);
            }
            return;
        }
        float dt = Time.deltaTime * Beat.Rate;
        Step(ref _p, ref _v, ref _roll, dt);
        transform.position = _p;
        _blade.Rotate(0, 0, (_v.x >= 0f ? -1f : 1f) * 900f * Time.deltaTime * Beat.Rate);
        if (_p.x < -0.8f || _p.x > SawDodge.W + 0.8f || _p.y < -2f) { _all.Remove(this); Destroy(gameObject); }
    }

    float Reach(float rad) => KILL * _size + rad;

    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        float r = Reach(rad);
        for (float t = 0f; t <= horizon; t += 0.05f) if ((PosIn(t) - p).sqrMagnitude < r * r) return true;
        return false;
    }

    public override bool ExactHit => true;
    public override bool HitAt(Vector2 p, float rad, float t)
    {
        float r = Reach(rad);
        return (PosIn(t) - p).sqrMagnitude < r * r;
    }

    protected override void OnDisable() { base.OnDisable(); _all.Remove(this); }

    static Sprite _chev, _colS;
    // blinking red/gold chevron at the wall a roller / hopper comes from (points into the arena)
    static Sprite Chevron => _chev ??= Contraption.Tex(12, 16, (x, y) =>
    {
        int d = Mathf.Abs(y * 2 - 15) / 2;   // 0 at the middle row
        bool a = x >= d && x < d + 4, b = x >= d + 6 && x < d + 9;
        return a || b ? (x < d + 2 || (x >= d + 6 && x < d + 7) ? Contraption.Gold : new Color(1f, 0.2f, 0.15f)) : Contraption.C;
    }, new Vector2(0f, 0.5f), 12);
    // falling-saw column: translucent red strip with a bright floor mark
    static Sprite Column => _colS ??= Contraption.Tex(8, 32, (x, y) =>
    {
        if (y < 2) return (x / 2) % 2 == 0 ? new Color(1f, 0.2f, 0.15f) : new Color(1f, 0.85f, 0.3f);
        float a = (x == 0 || x == 7) ? 0.55f : 0.18f;
        return (y / 3) % 2 == 0 ? new Color(1f, 0.25f, 0.2f, a) : new Color(1f, 0.25f, 0.2f, a * 0.6f);
    }, new Vector2(0.5f, 0.5f), 32);
}
