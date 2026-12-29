using System.Collections;
using UnityEngine;

public class AIPlayer : MonoBehaviour
{
    // M15c hazard waits: never stand still for more than 3 s in a row (a sweep pattern the check can't find a gap in)
    float _hzWaitSince = -1f, _hzIgnoreUntil = -1f, _hzLast = -9f;
    bool HazardWaitOk(float now) => now >= _hzIgnoreUntil;
    /// U72 review aid (?botlog=1): the last thing this bot decided, appended to its [Death] line
    [System.NonSerialized] public string Act = ""; [System.NonSerialized] public float ActAt;
    void SetAct(string a) { Act = a; ActAt = Time.time; }
    /// U72: a dash (≈2.2× speed for 0.18 s, then carry) along the ground would run into a saw blade
    bool DashHitsSaw(int dir, Vector2 feet)
    {
        if (MovingHazard.All.Count == 0) return false;
        float dv = Mathf.Min(speed * 2.2f, maxVelocity);
        for (float t = 0.04f; t <= 0.7f; t += 0.04f)
        {
            float x = feet.x + dir * (t < 0.18f ? dv * t : dv * 0.18f + speed * (t - 0.18f));
            if (BodyHit(x, feet.y, t)) return true;
        }
        return false;
    }
    /// U72: beat-predicted path tests against the saws — where will I be at time t, and will a blade be there at that beat time?
    bool ArcHit(NavGraph.Edge e, Vector2 feet)
    {
        var ng = NavGraph.Current;
        float G = ng != null ? ng.gravity : 35f, v2 = ng != null ? ng.airJumpV : 12.3f;
        float T = Mathf.Max(0.25f, e.time), y1 = e.to.y + 0.75f, dt = T / 14f, run = speed * Mathf.Max(1f, _speedMul);
        float x = feet.x, y = feet.y + 0.75f, vy = jumpForce; bool dj = e.kind == 2;
        for (int i = 1; i <= 14; i++)
        {   // the same ballistic flight the graph planned (jump, planned double jump at the apex); x as the bot really
            // steers it: full speed toward the landing point, then hold there (it gets there early, not at a steady pace)
            vy -= G * dt; if (dj && vy < 1.5f) { vy = v2; dj = false; }
            y += vy * dt; x = Mathf.MoveTowards(x, e.landX, run * dt);
            if (i > 7) y = Mathf.Max(y, y1);
            if (MovingHazard.AnyExactHitAt(new Vector2(x, y - 0.25f), 0.65f, i * dt) || MovingHazard.AnyExactHitAt(new Vector2(x, y + 0.35f), 0.65f, i * dt)) return true;
        }
        for (float t = 0.08f; t <= 0.5f; t += 0.07f)   // and the first steps after landing
            if (BodyHit(e.landX + e.dir * speed * t, e.to.y, T + t)) return true;
        // somebody waiting on the landing spot → I land on their head, ~1.4 u higher (pile-ups under a saw arm)
        if (RacerAt(new Vector2(e.landX, e.to.y + 0.7f), new Vector2(1.5f, 1.0f)))
            for (float t = -0.15f; t <= 0.7f; t += 0.07f)
                if (MovingHazard.AnyExactHitAt(new Vector2(e.landX, y1 + 1.4f), 0.7f, Mathf.Max(0f, T + t))) return true;
        return false;
    }
    float _millWait = -1f;
    bool MillArcHit(NavGraph.Edge e, Vector2 feet)
    {
        var ng = NavGraph.Current;
        float G = ng != null ? ng.gravity : 35f, v2 = ng != null ? ng.airJumpV : 12.3f;
        float T = Mathf.Max(0.25f, e.time), y1 = e.to.y + 0.75f, dt = T / 14f, run = speed * Mathf.Max(1f, _speedMul);
        float x = feet.x, y = feet.y + 0.75f, vy = jumpForce; bool dj = e.kind == 2;
        for (int i = 1; i <= 14; i++)
        {
            vy -= G * dt; if (dj && vy < 1.5f) { vy = v2; dj = false; }
            y += vy * dt; x = Mathf.MoveTowards(x, e.landX, run * dt);
            if (i > 7) y = Mathf.Max(y, y1);
            if (Windmill.HitAt(new Vector2(x, y), 0.5f, i * dt + 0.05f)) return true;
        }
        return false;
    }
    bool RacerAt(Vector2 c, Vector2 size)
    {
        int n = Physics2D.OverlapBoxNonAlloc(c, size, 0f, _onBuf);
        for (int i = 0; i < n; i++)
        {
            var h = _onBuf[i]; if (h == null || h == _col || h.isTrigger) continue;
            if (h.attachedRigidbody != null && h.attachedRigidbody != rb && h.attachedRigidbody.GetComponent<RacerBody>() != null) return true;
        }
        return false;
    }
    /// U72: first time (s) a blade would cut me walking `dir` (0 = standing still) over the next `hor` s; 99 = never
    float FirstHit(int dir, Vector2 feet, float hor)
    {
        float v = speed * _speedMul;
        for (float t = 0f; t <= hor; t += 0.05f)
            if (BodyHit(feet.x + dir * v * t, feet.y, t)) return t;
        return 99f;
    }
    // U72: free flight (launched by a piston, a hop, a shove): steer so the landing is not on spikes
    float _airAt = -1f; int _airDir;
    /// T54: airborne without a plan (start drop through a trapdoor, a bumper toss): head for the takeoff of the surface
    /// we will land on, not toward the finish's x — on snake maps (Oni Forge Volcano) the finish lies right of the start
    /// while the route goes left, and 31 bots piled up against the right chute wall.
    NavGraph.Surface _lastSurf;   // the surface the feet were last on (ORCH 22:4x (2): lip memory for walk-off drops)
    int AirPref(NavGraph g, Vector2 feet)
    {
        // just hopped / slid off the lip of a planned walk-off (k0) drop and hanging over the gap → keep going off it.
        // (Over the gap the highest surface below was some far-down floor whose route runs back → the bot steered back
        // onto the corner, hopped again, forever: Kappa x80, Lantern roof end x146.)
        var ls = _lastSurf;
        if (ls != null && ls.best != null && ls.best.kind == 0 && feet.y > ls.y - 1.5f && g.surfaces.Contains(ls))
        {
            int d = ls.best.dir;
            if (d < 0 && feet.x < ls.x0 + 0.6f && feet.x > ls.x0 - 2.5f) return -1;
            if (d > 0 && feet.x > ls.x1 - 0.6f && feet.x < ls.x1 + 2.5f) return 1;
        }
        NavGraph.Surface below = null;
        var all = g.surfaces;
        for (int i = 0; i < all.Count; i++)
        {
            var su = all[i];
            if (su.y > feet.y + 0.1f || feet.x < su.x0 - 0.6f || feet.x > su.x1 + 0.6f) continue;
            if (below == null || su.y > below.y) below = su;
        }
        // ORCH 22:4x (2): a walk-off (k0) "takeoff" is the lip itself → aim 1.2 u PAST it. Aiming at the lip made a bot that
        // hopped near a drop hover over the edge, land back on the corner, hop again… (Kappa x80: the whole front parked
        // there 100+ s; vx flipped sign every frame)
        if (below != null && !below.goal && below.best != null && below.cost < float.MaxValue)
        {
            float tx = below.best.takeoffX + (below.best.kind == 0 ? below.best.dir * 1.2f : 0f);
            if (Mathf.Abs(tx - feet.x) > 0.3f) return tx > feet.x ? 1 : -1;
            if (below.best.kind == 0) return below.best.dir;
        }
        return g.finishX >= feet.x ? 1 : -1;
    }

    int AirSteer(NavGraph g, Vector2 feet)
    {
        int pref = AirPref(g, feet);
        // KRIS 12-28 04:3x: a drop that flies straight into a slamming (now deadly) spiked press → hold / steer back in the air
        if (MovingHazard.All.Count > 0 && Time.time >= _airHzAt)
        {
            _airHzAt = Time.time + 0.06f;
            float rs = speed * _speedMul;
            if (FlightHit(g, feet, pref * rs)) { _airHzDir = !FlightHit(g, feet, 0f) ? 0 : !FlightHit(g, feet, -pref * rs) ? -pref : pref; if (_airHzDir != pref) SetAct("air-press"); }
            else _airHzDir = pref;
        }
        if (MovingHazard.All.Count > 0 && _airHzDir != pref && Time.time < _airHzAt + 0.1f) return _airHzDir;
        if (!g.KillsNear(feet.x, 12f)) return pref;
        if (Time.time < _airAt) return _airDir;
        _airAt = Time.time + 0.08f;
        float vy = rb.linearVelocity.y, run = speed * _speedMul;
        if (_body == null) _body = GetComponent<RacerBody>();
        float ext = _body != null ? _body.ExtVx : 0f;   // a piston / shove keeps pushing for a while
        float ceil = CeilingY(feet);
        int a = g.Landing(feet, pref * run, vy, ext, ceil);
        if (a >= 0) _airDir = pref;
        else if (g.Landing(feet, 0f, vy, ext, ceil) > 0) _airDir = 0;
        else if (g.Landing(feet, -pref * run, vy, ext, ceil) > 0) _airDir = -pref;
        else _airDir = pref;
        if (_airDir != pref) SetAct("air-dodge");
        return _airDir;
    }
    float _airHzAt; int _airHzDir;
    /// the next 0.7 s of this fall at horizontal speed vx (+ shove) runs the body through an exact moving hazard (press / saw)?
    bool FlightHit(NavGraph g, Vector2 feet, float vx)
    {
        float G = g != null ? g.gravity : 35f, vy = rb.linearVelocity.y, ext = _body != null ? _body.ExtVx : 0f;
        for (float t = 0.05f; t <= 0.7f; t += 0.05f)
        {
            float x = feet.x + (vx + ext) * t, y = feet.y + vy * t - 0.5f * G * t * t;
            if (BodyHit(x, y, t)) return true;
        }
        return false;
    }
    static readonly RaycastHit2D[] _ceilBuf = new RaycastHit2D[6];
    float CeilingY(Vector2 feet)
    {
        int n = Physics2D.RaycastNonAlloc(feet + Vector2.up * 1.45f, Vector2.up, _ceilBuf, 6f, groundLayer.value != 0 ? groundLayer.value : LayerMask.GetMask("Ground"));
        float best = 999f;
        for (int i = 0; i < n; i++)
        {
            var c = _ceilBuf[i].collider; if (c == null || c.isTrigger || c == _col) continue;
            if (c.attachedRigidbody != null && c.attachedRigidbody.GetComponent<RacerBody>() != null) continue;
            best = Mathf.Min(best, _ceilBuf[i].point.y);
        }
        return best;
    }
    /// planned to skip the double jump (a human slip) — but not when that drops me onto spikes
    float _skipChkAt = -1f; bool _skipFatal;
    bool SkipIsFatal(NavGraph g, Vector2 feet)
    {
        if (!g.KillsNear(feet.x, 10f)) return false;
        if (Time.time < _skipChkAt) return _skipFatal;
        _skipChkAt = Time.time + 0.08f;
        _skipFatal = g.Landing(feet, _navDir * speed * Mathf.Max(1f, _speedMul), rb.linearVelocity.y, _body != null ? _body.ExtVx : 0f) < 0;
        return _skipFatal;
    }
    /// waiting = stop, but never on the overhang past the surface's end (the spikes start right there)
    static int LipNudge(NavGraph.Surface s, Vector2 feet) => s == null ? 0 : feet.x < s.x0 - 0.05f ? 1 : feet.x > s.x1 + 0.05f ? -1 : 0;
    bool UnderMill()
    {
        Vector2 p = transform.position;
        foreach (var w in Windmill.All)
        {
            if (w == null) continue;
            Vector2 h = w.transform.position; float r = w.radius + 1.2f;
            if (Mathf.Abs(p.x - h.x) < r && p.y < h.y + 0.5f && p.y > h.y - r - 3.6f) return true;
        }
        return false;
    }
    bool HopHitsSaw()
    {
        var ng = NavGraph.Current; float G = ng != null ? ng.gravity : 35f;
        Vector2 p0 = transform.position; float vx = rb.linearVelocity.x;
        for (float t = 0.08f; t <= 0.8f; t += 0.08f)
            if (MovingHazard.AnyExactHitAt(new Vector2(p0.x + vx * t, p0.y + jumpForce * t - 0.5f * G * t * t), 0.7f, t)) return true;
        // KRIS 22:18 cycle check: a coarse hazard (Hanami Shrine saw arm over the x47 checkpoint) right above → no fun/rage hop
        // (bots respawned under it and rage-hopped into it every 4 s: 290 deaths in one race)
        return MovingHazard.AnyCoarseDanger(p0 + Vector2.up * 1.6f, 0.9f, 0.6f) || MovingHazard.AnyCoarseDanger(p0 + new Vector2(vx * 0.3f, 2.6f), 0.9f, 0.6f);
    }
    static readonly Collider2D[] _onBuf = new Collider2D[6];
    bool OnRacer(Vector2 feet)
    {
        int n = Physics2D.OverlapBoxNonAlloc(feet + Vector2.down * 0.1f, new Vector2(0.6f, 0.14f), 0f, _onBuf);
        for (int i = 0; i < n; i++)
        {
            var c = _onBuf[i]; if (c == null || c == _col || c.isTrigger) continue;
            if (c.attachedRigidbody != null && c.attachedRigidbody != rb && c.attachedRigidbody.GetComponent<RacerBody>() != null) return true;
        }
        return false;
    }
    /// U72: is any part of a standing body (feet at x, fy) under a blade at time t? Hip + head probes — the body is 1.4 tall,
    /// a single centre probe missed blades grazing the head (the saw arm's low arc over the pagoda roof)
    static bool BodyHit(float x, float fy, float t)
        => MovingHazard.AnyExactHitAt(new Vector2(x, fy + 0.45f), 0.55f, t) || MovingHazard.AnyExactHitAt(new Vector2(x, fy + 1.1f), 0.55f, t);
    bool StayHit(Vector2 feet)
    {
        for (float t = 0f; t <= 0.6f; t += 0.06f)
            if (BodyHit(feet.x, feet.y, t)) return true;
        return false;
    }
    bool PathHit(int dir, Vector2 feet)
    {
        float v = speed * _speedMul;
        for (float t = 0.05f; t <= 0.9f; t += 0.05f)
            if (BodyHit(feet.x + dir * v * t, feet.y, t)) return true;
        return false;
    }
    /// walking on gets cut, and standing here is safe → wait
    bool WalkHit(int dir, Vector2 feet) => PathHit(dir, feet) && !StayHit(feet);
    void HazardWait(float now)
    {
        if (now - _hzLast > 0.3f) _hzWaitSince = now;
        _hzLast = now;
        if (now - _hzWaitSince > 4.5f) { _hzIgnoreUntil = now + 1.2f; _hzWaitSince = now; }
    }

    public float jumpForce = 16f;   // (D) = PlayerController.jumpForce (KRIS 19:0x P2: 16)
    public LayerMask groundLayer;
    [HideInInspector] public bool  canMove  = false;
    [HideInInspector] public float speed    = 6f;
    [HideInInspector] public bool AssistHold;   // task 41 (RaceManager.TickAssist)
    [HideInInspector] public bool MateHold;     // T8 chain duo: partner hangs back on the chain → stand and wait (ChainDuo)
    [HideInInspector] public int MateDir;       // T8: while holding, step this way (toward a partner dangling on a taut chain)
    RacerBody _body;
    float _resetT; Vector3 _resetPos;
    [HideInInspector] public bool  isBoosted = false;

    // ── Difficulty-set intelligence parameters ────────────────────────────
    private float mistakeChance     = 0.08f; // 0 = perfect, 0.4 = falls off a lot
    private float stuckRecoveryTime = 1.5f;  // seconds until stuck-detection kicks in
    private bool  useWallJump       = false; // Ultra: uses Zone-5 wall shaft shortcut
    private float lookahead         = 1.1f;  // obstacle detection distance
    private float dashCooldownMin   = 4f;
    private float dashCooldownMax   = 9f;
    private float catchUpBoost1     = 1.12f;
    private float catchUpBoost2     = 1.00f;
    private float leadBoost         = 1.00f;

    // ── Physics limits ────────────────────────────────────────────────────
    private const float MAX_FALL = -24f;
    private const float MAX_RISE = 20f;
    private float maxVelocity = 18f;

    // ── Internal state ────────────────────────────────────────────────────
    private Rigidbody2D   rb;
    private SpriteRenderer sr;
    private Color  baseColor;
    private bool   isGrounded;
    private float  jumpCooldown;
    private int    currentWaypoint = 0;
    private Vector3[] waypoints;
    private int    jumpsRemaining = PlayerController.MAX_JUMPS;   // KRIS 12-27 (D): single jump only, like the player
    float _groundT = -9f;   // last grounded time (coyote window for a queued jump)
    private float  reactionDelay  = 0.12f;
    private float  dashCooldownTimer;
    private bool   isDashing;
    public  bool   IsDashing  => isDashing || ForceDash;
    /// T9 «Сбрось!»: KnockOff drives the bot and flags its virtual dash attack (dash pose)
    [System.NonSerialized] public bool ForceDash;
    /// plan #14 REN «Second Wind»: the next dash before this time is longer + faster; SkillDash aims it at a target
    [System.NonSerialized] public float SkillDashUntil = -9f; int _skillDir;
    [System.NonSerialized] public float SkillSpeed;   // #14 YUKI tailwind: + run speed
    public void SkillDash(int dir) { if (isDashing || dir == 0) return; _skillDir = dir; StartCoroutine(DoDash()); }   // read by CharacterRunner (pose sprites)
    public  bool   IsGrounded => isGrounded;
    bool _crownChase;
    private bool   jumpQueued;
    private float  jumpQueueTimer;

    // ── Personality (so bots don't all look like bots) ────────────────────
    public enum Persona { AFK, Noob, Normal, Pro, Speedy }
    public Persona persona = Persona.Normal;
    float _perchT;
    float _speedMul = 1f, _startDelay, _idleUntil, _nextIdleCheck, _funJumpAt, _wrongWayUntil, _takeoffJitter, _hesitateUntil;
    bool  _skipAirJump;

    public void AssignPersona(Persona p)
    {
        persona = p;
        switch (p)
        {
            case Persona.AFK:    _speedMul = 1.00f; _startDelay = Random.Range(2.5f, 8f); mistakeChance = Mathf.Max(mistakeChance, 0.15f); reactionDelay = Random.Range(0.18f, 0.3f); break;
            case Persona.Noob:   _speedMul = 1.00f; _startDelay = Random.Range(0.3f, 1.2f); mistakeChance = Mathf.Max(mistakeChance, 0.28f); reactionDelay = Random.Range(0.22f, 0.38f); break;
            case Persona.Normal: _speedMul = 1.00f; _startDelay = Random.Range(0.1f, 0.5f); reactionDelay = Random.Range(0.12f, 0.2f); break;
            case Persona.Pro:    _speedMul = 1.00f; _startDelay = Random.Range(0.0f, 0.2f); mistakeChance = Mathf.Min(mistakeChance, 0.03f); reactionDelay = Random.Range(0.06f, 0.1f); dashCooldownMin = 2.5f; dashCooldownMax = 5f; break;
            case Persona.Speedy: _speedMul = 1.00f; _startDelay = Random.Range(0.0f, 0.3f); mistakeChance = Mathf.Max(mistakeChance, 0.12f); reactionDelay = Random.Range(0.08f, 0.14f); dashCooldownMin = 2f; dashCooldownMax = 4f; break;
        }
    }

    /// Random persona weighted by difficulty (easy lobbies get more AFK/noobs, hard more pros).
    public static Persona RandomPersona(float[] weights, int diff)
    {
        if (weights == null || weights.Length < 5) return RandomPersona(diff);
        float sum = 0f; foreach (var x in weights) sum += x;
        float r = Random.value * sum, acc = 0f;
        for (int i = 0; i < 5; i++) { acc += weights[i]; if (r <= acc) return (Persona)i; }
        return Persona.Normal;
    }

    public static Persona RandomPersona(int diff)
    {
        float[][] w = {
            new[] { 0.20f, 0.40f, 0.30f, 0.05f, 0.05f },   // Easy
            new[] { 0.10f, 0.25f, 0.40f, 0.15f, 0.10f },   // Normal
            new[] { 0.05f, 0.10f, 0.35f, 0.30f, 0.20f },   // Hard
            new[] { 0.00f, 0.05f, 0.25f, 0.45f, 0.25f },   // Ultra
        };
        var ww = w[Mathf.Clamp(diff, 0, 3)];
        float r = Random.value, acc = 0f;
        for (int i = 0; i < ww.Length; i++) { acc += ww[i]; if (r <= acc) return (Persona)i; }
        return Persona.Normal;
    }

    // ── Route-following (NavGraph) ────────────────────────────────────────
    float _oniReact = -1f;      // CV2: reaction time (beat-s into the oni's warning) before this bot freezes
    int   _navDir = 1;           // desired horizontal direction this frame (-1, 0, 1)
    NavGraph.Edge _flight;       // edge we're currently flying along
    bool  _airJumpUsed;
    float _raceT;
    Collider2D _col;

    bool NavActive => NavGraph.Current != null && NavGraph.Current.surfaces.Count > 0;

    // ── Human-like noise ──────────────────────────────────────────────────
    float _noiseSeed = -1f, _lookBackUntil, _nextLookBack, _rageUntil, _rageNext, _lastSeenRespawn = -99f;
    RacePlayer _rp;

    /// Speed that drifts like a person's thumb on the stick (0.86–1.06 of base), different per bot.
    float HumanSpeed()
    {
        if (_noiseSeed < 0f) _noiseSeed = Random.value * 100f;
        float n = Mathf.PerlinNoise(_noiseSeed, Time.time * 0.35f);
        return Mathf.Lerp(0.97f, 1.0f, n);   // never faster than the player — skill, not speed, separates bots
    }

    void HumanQuirks(float now)
    {
        if (_rp == null) _rp = GetComponent<RacePlayer>();
        // just fell → frustrated jump-spam for a moment
        if (_rp != null && _rp.lastRespawnTime > _lastSeenRespawn)
        {
            _lastSeenRespawn = _rp.lastRespawnTime;
            if (persona != Persona.Pro && Random.value < 0.6f) _rageUntil = now + Random.Range(0.8f, 1.6f);
        }
        if (now < _rageUntil && isGrounded && now > _rageNext && !jumpQueued)
        { _rageNext = now + Random.Range(0.25f, 0.45f); jumpQueued = true; jumpQueueTimer = 0f; }
        // glance back at the others now and then
        if (now > _nextLookBack)
        {
            _nextLookBack = now + Random.Range(7f, 16f);
            if (isGrounded && (persona == Persona.Noob || persona == Persona.Normal || persona == Persona.AFK) && Random.value < 0.35f)
                _lookBackUntil = now + Random.Range(0.18f, 0.35f);
        }
    }

    NavGraph _altGraph; readonly System.Collections.Generic.HashSet<int> _altUsed = new System.Collections.Generic.HashSet<int>(); int _altOn = -1;   // M14 fork lanes

    void NavUpdate()
    {
        var g = NavGraph.Current;
        float now = Time.time;
        _raceT += Time.deltaTime;
        HumanQuirks(now);
        if (_col == null) _col = GetComponent<Collider2D>();
        Vector2 feet = _col != null ? new Vector2(_col.bounds.center.x, _col.bounds.min.y) : (Vector2)transform.position;

        // AFK at the start / random mid-race zone-outs
        if (_raceT < _startDelay && !StartTower.ZeroDelay) { _navDir = 0; return; }   // ?startdelay=0: fairness measurement (KRIS 14:2x)
        if (persona == Persona.AFK && now > _nextIdleCheck)
        {
            _nextIdleCheck = now + 6f;
            if (isGrounded && Random.value < 0.25f) _idleUntil = now + Random.Range(1f, 2.5f);
        }
        if (now < _idleUntil) { _navDir = 0; return; }
        if (now < _hesitateUntil) { _navDir = 0; return; }
        if (MateHold && isGrounded) { _navDir = MateDir; return; }   // T8: wait for the chained partner (or give it slack)
        if (AssistHold)
        {   // task 41: waiting near the finish for a newcomer's last slot — stand, glance back, hop now and then
            _navDir = 0;
            if (isGrounded && !jumpQueued && Random.value < 0.5f * Time.deltaTime) { jumpQueued = true; jumpQueueTimer = 0f; }
            return;
        }

        // wall-jump chimney in progress
        if (_climb != null) { ClimbUpdate(feet, now); return; }

        // right after takeoff the ground check still overlaps for a frame or two — don't drop the plan
        bool justJumped = _flight != null && (jumpQueued || rb.linearVelocity.y > 1f);
        if (!isGrounded) MaybeComet();
        if (!isGrounded) MaybeDive(feet);
        if (isGrounded && !justJumped)
        {
            if (BotSim.Active && _flight != null && feet.y < _flight.to.y - 1.5f)
                Debug.Log($"[Miss] {name} {persona} k{_flight.kind} from {_flight.from.x0:F1}..{_flight.from.x1:F1}@{_flight.from.y:F2} tx={_flight.takeoffX:F1} to {_flight.to.x0:F1}..{_flight.to.x1:F1}@{_flight.to.y:F2} landed ({feet.x:F1},{feet.y:F2}) skipAir={_skipAirJump} jit={_takeoffJitter:F2}");
            _flight = null; _airJumpUsed = false;
            var s = g.SurfaceAt(feet);
            if (s != null) _lastSurf = s;
            if (s == null)
            {
                // off the graph (e.g. pushed into a corner): head back toward the nearest known surface, not blindly toward the finish
                // U72: standing on another racer's head (a pile at a step) → hop off it, or the pile deadlocks
                if (!jumpQueued && jumpCooldown <= 0f && OnRacer(feet)) { jumpQueued = true; jumpQueueTimer = 0f; }
                var near = g.Nearest(feet);
                _navDir = near != null ? (feet.x < near.x0 ? 1 : feet.x > near.x1 ? -1
                                          : (g.finishX >= feet.x ? 1 : -1)) : (g.finishX >= feet.x ? 1 : -1);
                // M8: still on the lip just past the edge of a planned drop (box collider holds it, SurfaceAt doesn't) → keep going off
                //      (M16: the edge this bot is actually on — its fork alt — or it flip-flops on the lip of a floating platform)
                var ne = near != null ? (_altOn == near.id && near.alt != null ? near.alt : near.best) : null;
                if (ne != null && ne.kind == 0
                    && ((ne.dir < 0 && feet.x < near.x0 && feet.x > near.x0 - 1.3f) || (ne.dir > 0 && feet.x > near.x1 && feet.x < near.x1 + 1.3f)))
                    _navDir = ne.dir;
                if (BotSim.Active && now > _climbDbg) { _climbDbg = now + 2f; Debug.Log($"[OffGraph] {name} feet=({feet.x:F2},{feet.y:F2}) near={(near != null ? $"{near.x0:F1}..{near.x1:F1}@{near.y:F2}" : "-")}"); }
                return;
            }
            if (s.goal || s.best == null)
            {
                _navDir = Mathf.Abs(g.finishX - feet.x) < 0.2f ? 1 : (g.finishX > feet.x ? 1 : -1);
                if (!jumpQueued && KillBlock.Live.Count > 0 && Mathf.Abs(g.finishX - feet.x) > 0.6f && KillBlock.Plan(feet, _navDir, speed, out int kg))
                { int fd = _navDir; _navDir = kg; SetAct(kg == 0 ? "press-wait" : kg == fd ? "press-go" : "press-back"); return; }
                MaybeFunJump(now);
                MaybeDodgeSlam();
                if (!jumpQueued) MaybeJostle(null);   // combat: the run-in to the finish is the classic brawl spot
                return;
            }
            var e = s.best;
            // M14: forks — each bot has its own taste for the other lane (stable per bot and surface, no flip-flopping)
            if (_altGraph != g) { _altGraph = g; _altUsed.Clear(); _altOn = -1; }
            if (s.id != _altOn) _altOn = -1;
            if (_altOn < 0 && s.alt != null && ((GetInstanceID() * 7919 + s.id * 104729) & 1023) < 420 && _altUsed.Add(s.id)) _altOn = s.id;
            if (_altOn == s.id) e = s.alt;
            if (e.kind == 3)
            {
                float dc = e.takeoffX - feet.x;
                if (Mathf.Abs(dc) > 0.3f) { _navDir = dc > 0 ? 1 : -1; return; }
                _climb = e; _climbDir = -e.dir; _climbT = now; _climbWallT = 0f; SetAct("climb");
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);   // hop in, head for the far side first
                return;
            }
            // noobs sometimes run the wrong way for a moment and turn back
            if (persona == Persona.Noob && now > _wrongWayUntil + 8f && Random.value < 0.002f) _wrongWayUntil = now + Random.Range(0.6f, 1.2f);
            if (now < _wrongWayUntil) { _navDir = -e.dir; return; }

            if (now < _lookBackUntil) { _navDir = -e.dir; return; }
            // people hop on flat ground for no reason
            if (Mathf.Abs(e.takeoffX - feet.x) > (e.kind == 0 ? 2.5f : 3f)) MaybeFunJump(now);   // no fun hop on the lip of a drop
            float tx = e.takeoffX + _takeoffJitter;
            // never aim the takeoff past the ledge: a jump queued in mid-air is a fall
            if (e.kind != 0) tx = Mathf.Clamp(tx, e.from.x0 + 0.3f, e.from.x1 - 0.3f);
            float d = tx - feet.x;
            // KRIS 18:5x press corridor: cross a press only when it stays up long enough, else wait centred in the pocket
            if (!jumpQueued && KillBlock.Live.Count > 0 && Mathf.Abs(d) > 0.6f && KillBlock.Plan(feet, d > 0 ? 1 : -1, speed, out int kd))
            { _navDir = kd; SetAct(kd == 0 ? "press-wait" : kd == (d > 0 ? 1 : -1) ? "press-go" : "press-back"); return; }
            // U72: never park inside a saw's sweep (e.g. waiting for a piston right under a saw arm): a blade comes by
            // within 0.6 s of beat time → move on, or step back if forward runs into it
            if (!jumpQueued && MovingHazard.All.Count > 0 && StayHit(feet))
            {   // forward / back / stay: whichever gets cut latest (never off the surface's end = the spikes next to it)
                int f = 0; float best = FirstHit(0, feet, 1.2f);
                foreach (int c in new[] { e.dir, -e.dir })
                {
                    if ((c > 0 ? s.x1 - feet.x : feet.x - s.x0) < 0.35f) continue;
                    float h = FirstHit(c, feet, 1.2f); if (h > best + 0.05f) { best = h; f = c; }
                }
                _navDir = f; SetAct("flee-sweep"); return;
            }
            // U72: a blink plank as the target → only go when it will be solid at the landing (and a bit after)
            if (!jumpQueued && Mathf.Abs(d) < 0.9f && HazardWaitOk(now) && BlinkPlatform.All.Count > 0 && e.to != null)
            {
                var bl = BlinkPlatform.Of(e.to.col);
                if (bl != null && !bl.SafeLanding(e.kind == 0 ? 0.35f : Mathf.Max(0.2f, e.time))) { HazardWait(now); _navDir = 0; return; }
            }
            // ORCH 19:3x bot audit #1/#6: the landing is a crumble plate that is shaking or gone (the bot ahead just broke it) →
            // wait at the take-off (the old rule only saw plates within 0.8 u of the feet's height: O lava rows 158 deaths / 4 runs).
            // Jumps only: a flush walk-on (kind 0) keeps the old CrumbleAheadUnsafe rule — a crowd waiting right at a flush plate
            // kept re-cracking it with their toes (37 stuck-resets in one O run)
            if (!jumpQueued && e.kind != 0 && Mathf.Abs(d) < 0.9f && HazardWaitOk(now) && CrumblePlatform.All.Count > 0 && e.to != null && e.to.col != null
                && e.to.col.TryGetComponent<CrumblePlatform>(out var crp) && crp.Unsafe
                && (e.from.col == null || !e.from.col.TryGetComponent<CrumblePlatform>(out _)))   // already on a crumble: never stop on it
            { HazardWait(now); _navDir = LipNudge(s, feet); SetAct("wait-crumble"); return; }
            if (e.kind == 0)
            {
                _navDir = e.dir;            // walk / run off the edge
                if (Mathf.Abs(d) < 0.6f) { _flight = e; SetAct($"drop {feet.x:F0}"); }
            }
            else if (Mathf.Abs(d) > 0.25f) { _navDir = d > 0 ? 1 : -1; if (Act != "run") SetAct("run"); }   // run to the takeoff spot
            else
            {
                // at the takeoff spot: (sometimes hesitate before a big double-jump), then jump
                if (e.kind == 2 && (persona == Persona.Noob || persona == Persona.Normal) && Random.value < 0.25f && _hesitateUntil < now - 2f)
                { _hesitateUntil = now + Random.Range(0.3f, 0.8f); _navDir = 0; return; }
                // a saw sweeping through the jump path: wait for it to pass
                if (!jumpQueued && SawBlade.All.Count > 0)
                {
                    float topY = Mathf.Max(e.from.y, e.to.y);
                    var mid = new Vector2((feet.x + e.landX) * 0.5f, topY + 0.8f);
                    if (SawBlade.Danger(mid, 2.0f, 0.7f) || SawBlade.Danger(new Vector2(e.landX, e.to.y + 0.6f), 1.6f, 0.9f))
                    { _navDir = LipNudge(s, feet); SetAct("wait-blade"); return; }
                }
                // M12: windmill arms sweeping through the jump path → wait for the gap
                // KRIS 22:18 (B): the arms are solid now → check the real flight against the arms at the time I'd be at each
                // point (bonking a beam mid-jump drops you, e.g. into the Hanami Shrine lava row); give up waiting after 3 s
                if (!jumpQueued && Windmill.All.Count > 0)
                {
                    if (MillArcHit(e, feet))
                    {
                        if (_millWait < 0f) _millWait = now;
                        if (now - _millWait < 3f) { _navDir = LipNudge(s, feet); SetAct("wait-mill"); return; }
                    }
                    else _millWait = -1f;
                }
                // M13: a piston about to punch through the jump path / the landing → wait for the beat
                if (!jumpQueued && Pusher.All.Count > 0 && !Pusher.Inside(feet + Vector2.up * 0.7f))
                {
                    float topY = Mathf.Max(e.from.y, e.to.y);
                    var mid = new Vector2((feet.x + e.landX) * 0.5f, topY + 1.0f);
                    if (Pusher.Danger(mid, 0.8f, 0.45f) || Pusher.Danger(new Vector2(e.landX, e.to.y + 0.7f), 0.7f, 0.6f))
                    { _navDir = LipNudge(s, feet); SetAct("wait-push"); return; }
                }
                // M15c: a crusher / saw arm / saw rail about to sweep the jump path or the landing → wait for the gap
                if (!jumpQueued && MovingHazard.All.Count > 0)
                {
                    float topY = Mathf.Max(e.from.y, e.to.y);
                    var mid = new Vector2((feet.x + e.landX) * 0.5f, topY + 1.0f);
                    bool coarse = !MovingHazard.AnyInside(feet + Vector2.up * 0.7f) && HazardWaitOk(now)
                        && (MovingHazard.AnyCoarseDanger(mid, 0.9f, 0.55f) || MovingHazard.AnyCoarseDanger(new Vector2(e.landX, e.to.y + 0.7f), 0.8f, 0.75f));
                    // U72: saws checked along the real flight, at the beat time I'd be at each point — exact, so never "ignored"
                    if (coarse || ArcHit(e, feet))
                    { HazardWait(now); _navDir = LipNudge(s, feet); SetAct("wait-jump"); return; }
                }
                if (!jumpQueued && jumpCooldown <= 0f && (_body == null || !_body.SlideLock))
                {
                    bool botch = mistakeChance > 0f && Random.value < mistakeChance * 0.5f;
                    float j = persona == Persona.Pro ? 0.12f : 0.35f;   // nobody jumps from the exact same pixel
                    _takeoffJitter = botch ? Random.Range(-0.9f, 0.6f) * e.dir : Random.Range(-j, j * 0.5f) * e.dir;
                    _skipAirJump = Random.value < mistakeChance * 0.4f;
                    jumpQueued = true; jumpQueueTimer = persona == Persona.Noob ? 0.05f : 0f;   // jump ON the spot, not after running past it
                    _flight = e; SetAct($"jump k{e.kind} {feet.x:F0}>{e.landX:F0}{(botch ? " botch" : "")}{(_skipAirJump ? " skipdj" : "")}");
                }
                _navDir = e.dir;
            }
            // M12: don't run into a windmill arm that's about to sweep the path ahead
            // KRIS 22:18 (B): the arms are solid beams that shove, not knock → walk on into them (no wait on the ground run)
            // M13: don't run into a piston's stroke right before it punches (the head needs ~0.45 s of clear passage)
            if (!jumpQueued && _navDir != 0 && Pusher.All.Count > 0 && !Pusher.Inside(feet + Vector2.up * 0.7f)
                && Pusher.Danger(new Vector2(feet.x + _navDir * 1.1f, feet.y + 0.7f), 0.6f, 0.5f))
            { _navDir = LipNudge(s, feet); SetAct("wait-push2"); return; }
            // U72: don't step onto a barrier boom that will snap while I'm on it (it flings riders onto the spikes)
            if (!jumpQueued && _navDir != 0 && BarrierBoom.All.Count > 0 && HazardWaitOk(now) && BarrierBoom.WillSnapOn(feet, _navDir, speed))
            { HazardWait(now); _navDir = 0; return; }
            // KRIS 12-28 04:3x: right at the edge of a (wide, deadly) spiked press that's about to slam, standing still is no
            // longer safe either (WalkHit then said «walk on» → 50 deaths / 110 s on E) → step BACK out of its reach
            if (!jumpQueued && _navDir != 0 && MovingHazard.All.Count > 0 && PathHit(_navDir, feet) && StayHit(feet) && !PathHit(-_navDir, feet))
            { HazardWait(now); _navDir = -_navDir; SetAct("back-walk"); return; }
            // M15c: don't walk under a crusher / into a saw that's about to come through
            if (!jumpQueued && _navDir != 0 && MovingHazard.All.Count > 0
                && ((!MovingHazard.AnyInside(feet + Vector2.up * 0.7f) && HazardWaitOk(now) && MovingHazard.AnyCoarseDanger(new Vector2(feet.x + _navDir * 1.2f, feet.y + 0.7f), 0.7f, 0.6f))
                    || WalkHit(_navDir, feet)))   // U72: exact saw check, never ignored
            { HazardWait(now); _navDir = LipNudge(s, feet); SetAct("wait-walk"); return; }
            MaybeDodgeSlam();
            if (!jumpQueued) { MaybeCometSetup(e); MaybeDash(e); MaybeJostle(e); }
        }
        else
        {
            // airborne: steer toward the landing point; double-jump when the plan says so
            if (_flight != null)
            {
                float lx = _flight.landX;
                // same rule as NavGraph.Flight: below the target's top → hold at its lip, don't go under it
                if (feet.y < _flight.to.y + 0.1f)
                {
                    float hw = GetComponent<Collider2D>() is Collider2D cc ? cc.bounds.extents.x : 0.44f;
                    float lip = _flight.dir > 0 ? _flight.to.x0 - hw - 0.45f : _flight.to.x1 + hw + 0.45f;   // same margin as NavGraph.Flight
                    lx = _flight.dir > 0 ? Mathf.Min(lx, lip) : Mathf.Max(lx, lip);
                }
                _navDir = Mathf.Abs(lx - feet.x) < 0.25f ? 0 : (lx > feet.x ? 1 : -1);
                // rescue double jump only when NOT already over the target (else it fires a frame before touchdown → a 2nd hop)
                bool need = _flight.kind == 2 || (feet.y < _flight.to.y + 0.2f && rb.linearVelocity.y < 0f
                                                  && (feet.x < _flight.to.x0 - 0.3f || feet.x > _flight.to.x1 + 0.3f));
                if (PlayerController.MAX_JUMPS > 1 && need && !_airJumpUsed && (!_skipAirJump || (rb.linearVelocity.y < 0f && SkipIsFatal(g, feet))) && jumpsRemaining > 0 && rb.linearVelocity.y < 1.5f && !jumpQueued && !isGrounded)
                {   // planned double jump fires exactly when the model said (same rule as NavGraph.Flight)
                    rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce * 0.88f);
                    jumpsRemaining--; _airJumpUsed = true; jumpCooldown = 0.2f;
                }
            }
            else _navDir = AirSteer(g, feet);
            // plan #35: falling inside a climb rope below where it wants to be (planned landing / the surface it fell from)
            // → tap up the rope like the player (each press = a jump while inside)
            if (ClimbRope.All.Count > 0 && rb.linearVelocity.y < -0.5f && now > _ropeT && !isGrounded)
            {
                float want = _flight != null ? _flight.to.y : _lastSurf != null ? _lastSurf.y : float.NegativeInfinity;
                if (feet.y < want + 0.3f && _col != null)
                {
                    var rope = ClimbRope.At(_col.bounds);
                    if (rope != null) { rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce * ClimbRope.JUMP_K); _ropeT = now + 0.22f; rope.Wiggle(_navDir != 0 ? _navDir : 1); SetAct("rope"); }
                }
            }
        }
    }
    float _ropeT;

    // KRIS 12-29 18:5x: a hammer slam is telegraphed (wind-up + a mark on the floor) - a bot standing in the splash hops over the
    // wave just before the head lands (one roll per slam; pros mostly do, noobs mostly do not). The hop goes through the normal
    // queued jump, so every "no free hop here" guard (spikes above, saws, mills, mid-slide) still applies.
    int _slamSeen; public static int SlamDodges;
    void MaybeDodgeSlam()
    {
        if (RacerAttack.Slammers.Count == 0 || !isGrounded || jumpQueued || isDashing || BotSim.Active) return;
        if (_atk == null) _atk = GetComponent<RacerAttack>();
        Vector2 feet = (Vector2)transform.position + Vector2.down * 0.69f;
        for (int i = 0; i < RacerAttack.Slammers.Count; i++)
        {
            var s = RacerAttack.Slammers[i];
            if (s == null || s == _atk || !s.SlamThreat(out var at, out float r, out float eta)) continue;
            if (eta > 0.2f || eta < 0.07f) continue;
            if (Mathf.Abs(feet.x - at.x) > r + 0.3f || Mathf.Abs(feet.y - at.y) > 0.8f) continue;
            int key = s.GetInstanceID() * 31 + s.SlamSerial; if (key == _slamSeen) continue; _slamSeen = key;
            float ch = persona == Persona.Pro ? 0.75f : persona == Persona.Noob ? 0.2f : 0.45f;
            if (_atk != null && _atk.Busy) ch = 0f;
            bool hop = Random.value < ch;
            if (hop) { jumpQueued = true; jumpQueueTimer = 0f; SetAct("dodge"); SlamDodges++; }
            if (WeaponDefs.Log) Debug.Log($"[Bot] SLAM-SEEN {name} by={s.name} hop={hop} eta={eta:F2} dx={feet.x - at.x:F1}");
            return;
        }
    }

    void MaybeFunJump(float now)
    {
        if (persona == Persona.Pro) return;
        if (_funJumpAt == 0f) { _funJumpAt = now + Random.Range(1f, 6f); return; }
        if (now > _funJumpAt)
        {
            float chance = persona == Persona.Noob ? 0.55f : persona == Persona.Speedy ? 0.45f : 0.3f;
            _funJumpAt = now + Random.Range(3f, 9f);
            if (Random.value < chance && isGrounded && !jumpQueued) { jumpQueued = true; jumpQueueTimer = 0f; }
        }
    }

    // Kris wants chaos + laughs from pushing: bots shove the human on purpose sometimes — more often near a
    // ledge, and as revenge right after being bonked. (Bots don't collide with each other, so only the human.)
    float _jostleCd; RacerAttack _atk;
    // combat slice 1 (KRIS 16:5x): with ATTACK on, the jostle becomes a real attack — a jab string on a racer right in
    // front, a LUNGE (dash → attack) from a bit further. The human is the favourite target; bots brawl with each other
    // only on camera (they never touch, the hit is an overlap query) and half as often.
    void MaybeJostle(NavGraph.Edge e)
    {
        if (BotSim.Active || persona == Persona.AFK) return;
        _jostleCd -= Time.deltaTime;
        if (isDashing || !isGrounded || jumpCooldown > 0 || _jostleCd > 0f) return;
        if (KillBlock.Live.Count > 0 && KillBlock.Sheltered(transform.position)) return;   // ORCH 23:5x (2): no shoves / hits next to a press
        if (_body == null) _body = GetComponent<RacerBody>();
        if (_atk == null) _atk = GetComponent<RacerAttack>();
        bool atkOn = _atk != null && RacerAttack.BotAllowed && !_atk.Busy && !_atk.Locked;
        if (!atkOn && dashCooldownTimer > 0) return;
        bool onCam = atkOn && RacerAttack.OnCamera(transform.position);
        if (atkOn && _atk.HasWeapon) { WeaponJostle(onCam); return; }   // plan #13: a weapon in hand = swing at whoever is in reach
        RacerBody target = null; float ahead = 99f; int dir = 1;
        foreach (var o in RacerBody.All)
        {
            if (o == null || o == _body || !o.isActiveAndEnabled) continue;
            if (!o.IsHuman && !onCam) continue;
            if (!atkOn && !o.IsHuman) continue;
            Vector2 d = o.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 0.5f) continue;
            int dd = _navDir != 0 ? _navDir : (d.x >= 0 ? 1 : -1);
            float a = d.x * dd;
            if (a < (atkOn ? 0.5f : 1.0f) || a > 2.4f) continue;
            if (o.IsHuman) { target = o; ahead = a; dir = dd; break; }
            if (a < ahead) { target = o; ahead = a; dir = dd; }
        }
        if (target == null) return;
        bool revenge = _body != null && Time.time - _body.BonkedAt < 1.2f;
        bool ledge = e != null && Mathf.Abs(e.takeoffX - target.transform.position.x) < 3f;
        float chance = persona == Persona.Pro || persona == Persona.Speedy ? 0.35f : persona == Persona.Normal ? 0.15f : 0.08f;
        if (ledge) chance = Mathf.Max(chance, 0.6f);
        if (revenge) chance = Mathf.Max(chance, 0.4f);
        if (!target.IsHuman) chance *= 0.5f;
        else if (HitFeedback.HurtTest) chance = 1f;   // review aid ?hurttest=1 (#14): every bot in reach goes for the human
        _jostleCd = Random.value < chance ? 6f : 1.5f;   // decide again in a bit either way
        if (_jostleCd < 6f) return;
        Vector2 feet = (Vector2)transform.position + Vector2.down * 0.69f;
        if (!atkOn)
        {
            if (!KillBlock.Near(feet, 8f) && !DashHitsSaw(dir, feet)) { SetAct("jostle"); StartCoroutine(DoDash()); }
            return;
        }
        if (ahead > 1.3f && dashCooldownTimer <= 0f && !DashHitsSaw(dir, feet)) { SetAct("lunge"); StartCoroutine(LungeCo(dir)); }
        else if (ahead <= 1.6f) { SetAct("jab"); StartCoroutine(StringCo(dir, Random.value < 0.5f ? 3 : Random.Range(1, 3))); }
        else _jostleCd = 1.5f;
    }
    /// KRIS 12-28 19:0x: in the air above-behind a rival → DIVE KICK (forward-down 37 deg, ~4.5 u ahead / 3.4 u down).
    /// Only on camera, only onto a racer standing on the ground, never when the bounce-back would land over a pit.
    /// KRIS 12-29 00:0x COMET: rarely, on camera — airborne with the dash boost live and a rival level ahead (1.2..5.5 u);
    /// rolled once per dash; never when the 10 u strike line has no floor under it (a comet must not carry a bot into a pit)
    float _cometRollT = -9f; public static int BotComets;
    void MaybeComet()
    {
        if (BotSim.Active || persona == Persona.AFK || persona == Persona.Noob || BotStand) return;
        if (_atk == null) _atk = GetComponent<RacerAttack>();
        if (_atk == null || !RacerAttack.BotAllowed || !_atk.CometReady || _atk.Busy || _atk.HasWeapon) return;
        if (_cometPlan)   // the hop-comet set up on the ground: strike as soon as the hop clears the floor
        {
            if (Time.time - _cometPlanT > 0.6f) { _cometPlan = false; return; }
            int dir0 = _navDir != 0 ? _navDir : (rb.linearVelocity.x >= 0f ? 1 : -1);
            if (_atk.BotComet(dir0)) { _cometPlan = false; SetAct("comet"); BotComets++; _diveCd = 2f; }
            return;
        }
        if (_atk.DashStartT == _cometRollT) return;
        if (!CometBots && !RacerAttack.OnCamera(transform.position)) return;
        if (_body == null) _body = GetComponent<RacerBody>();
        int fwd = rb.linearVelocity.x > 0.5f ? 1 : rb.linearVelocity.x < -0.5f ? -1 : (_navDir != 0 ? _navDir : 1);
        RacerBody target = null;
        foreach (var o in RacerBody.All)
        {
            if (o == null || o == _body || !o.isActiveAndEnabled) continue;
            var rp = o.GetComponent<RacePlayer>(); if (rp != null && (rp.hasFinished || rp.InGrace)) continue;
            Vector2 d = (Vector2)o.transform.position - (Vector2)transform.position;
            float ax = d.x * fwd;
            if (ax < 1.2f || ax > 5.5f || d.y > 0.6f || d.y < -1.4f) continue;
            target = o; if (o.IsHuman) break;
        }
        if (target == null) return;
        _cometRollT = _atk.DashStartT;
        float chance = persona == Persona.Pro || persona == Persona.Speedy ? 0.3f : 0.15f;
        if (!target.IsHuman) chance *= 0.5f;
        else if (HitFeedback.HurtTest) chance = 1f;   // review aid ?hurttest=1 (#14): every bot in reach goes for the human
        if (Random.value > chance) return;
        int gm = groundLayer.value != 0 ? groundLayer.value : LayerMask.GetMask("Ground");
        for (int i = 1; i <= 3; i++)
        {
            float x = transform.position.x + fwd * 3.2f * i, y = transform.position.y - 0.45f * i;
            if (!Physics2D.Raycast(new Vector2(x, y), Vector2.down, 4f, gm)) return;
        }
        if (_atk.BotComet(fwd)) { SetAct("comet"); BotComets++; _diveCd = 2f; }
    }
    /// bots never dash into a takeoff, so the air-dash comet above almost never comes up for them: on a long flat run with a
    /// rival level 3.5..8 u ahead (on camera), rarely, a bot dashes + hops and strikes (floor checked under the whole line)
    float _cometSetupCd, _cometPlanT; bool _cometPlan, _cometInit;
    static int _urlCometBots = -1; static bool CometBots { get { if (_urlCometBots < 0) _urlCometBots = (Application.absoluteURL ?? "").Contains("cometbots=1") ? 1 : 0; return _urlCometBots == 1; } }   // review aid: bots always take the comet chance
    float _clT; void CLog(string why) { if (!CometBots || Time.time < _clT) return; _clT = Time.time + 2f; Debug.Log($"[CometGate] {name} {why} x={transform.position.x:F1}"); }
    void MaybeCometSetup(NavGraph.Edge e)
    {
        if (BotSim.Active || persona == Persona.AFK || persona == Persona.Noob || BotStand || _cometPlan) return;
        if (!_cometInit) { _cometInit = true; _cometSetupCd = Random.Range(2f, 6f); }
        _cometSetupCd -= Time.deltaTime;
        if (_cometSetupCd > 0f) return;
        if (isDashing || !isGrounded || jumpCooldown > 0f || _navDir == 0) return;
        if (_atk == null) _atk = GetComponent<RacerAttack>();
        if (_atk == null || !RacerAttack.BotAllowed || _atk.Busy || _atk.Locked || _atk.HasWeapon) return;
        if (!CometBots && !RacerAttack.OnCamera(transform.position)) return;
        _cometSetupCd = 1f;
        if (KillBlock.Near(transform.position, 10f)) { CLog("kill"); return; }
        if (_body == null) _body = GetComponent<RacerBody>();
        RacerBody target = null;
        foreach (var o in RacerBody.All)
        {
            if (o == null || o == _body || !o.isActiveAndEnabled) continue;
            var rp = o.GetComponent<RacePlayer>(); if (rp != null && (rp.hasFinished || rp.InGrace)) continue;
            Vector2 d = (Vector2)o.transform.position - (Vector2)transform.position;
            float ax = d.x * _navDir;
            if (ax < 3.5f || ax > 8f || Mathf.Abs(d.y) > 0.8f) continue;
            target = o; if (o.IsHuman) break;
        }
        if (target == null) { CLog("notarget"); return; }
        float chance = persona == Persona.Pro || persona == Persona.Speedy ? 0.12f : 0.06f;
        if (!target.IsHuman) chance *= 0.5f;
        else if (HitFeedback.HurtTest) chance = 1f;   // review aid ?hurttest=1 (#14): every bot in reach goes for the human
        if (CometBots) chance = 1f;
        if (Random.value > chance) return;
        Vector2 feet = (Vector2)transform.position + Vector2.down * 0.69f;
        if (DashHitsSaw(_navDir, feet)) { CLog("saw"); return; }
        int gm = groundLayer.value != 0 ? groundLayer.value : LayerMask.GetMask("Ground");
        for (int i = 1; i <= 4; i++)
            if (!Physics2D.Raycast(new Vector2(transform.position.x + _navDir * 3f * i, transform.position.y + 0.5f), Vector2.down, 3.5f, gm)) { CLog("nofloor" + i); return; }
        StartCoroutine(DoDash());
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce * 0.6f);
        _cometPlan = true; _cometPlanT = Time.time; _cometSetupCd = CometBots ? 3f : 7f; SetAct("comet-hop");
        if (CometBots) Debug.Log($"[Atk] comet-hop {name} x={transform.position.x:F1} target={target.name}");
    }
    float _diveCd;
    void MaybeDive(Vector2 feet)
    {
        if (BotSim.Active || persona == Persona.AFK || BotStand) return;
        _diveCd -= Time.deltaTime;
        if (_diveCd > 0f || isDashing || rb.linearVelocity.y > 3f) return;
        if (_atk == null) _atk = GetComponent<RacerAttack>();
        if (_atk == null || !RacerAttack.BotAllowed || _atk.Busy || _atk.Locked || _atk.HasWeapon) return;
        if (!RacerAttack.OnCamera(transform.position)) return;
        if (_body == null) _body = GetComponent<RacerBody>();
        int fwd = rb.linearVelocity.x > 0.5f ? 1 : rb.linearVelocity.x < -0.5f ? -1 : (_navDir != 0 ? _navDir : 1);
        RacerBody target = null;
        foreach (var o in RacerBody.All)
        {
            if (o == null || o == _body || !o.isActiveAndEnabled) continue;
            var rp = o.GetComponent<RacePlayer>(); if (rp != null && (rp.hasFinished || rp.InGrace)) continue;
            if (Mathf.Abs(o.Rb.linearVelocity.y) > 0.6f) continue;   // a standing / running racer
            Vector2 d = (Vector2)o.transform.position - (Vector2)transform.position;
            float ax = d.x * fwd, down = -d.y;
            if (ax < 0.6f || ax > 4.2f || down < 0.4f || down > 3.2f) continue;
            if (Mathf.Abs(down - ax * 0.75f) > 1.3f) continue;   // roughly on the 37 deg line
            target = o; if (o.IsHuman) break;
        }
        _diveCd = 0.4f;
        if (target == null) return;
        float chance = persona == Persona.Pro || persona == Persona.Speedy ? 0.5f : persona == Persona.Normal ? 0.3f : 0.12f;
        if (!target.IsHuman) chance *= 0.5f;
        else if (HitFeedback.HurtTest) chance = 1f;   // review aid ?hurttest=1 (#14): every bot in reach goes for the human
        if (Random.value > chance) { _diveCd = 1.5f; return; }
        // the bounce goes up-back: there must be a floor under where it comes down
        Vector2 back = new Vector2(target.transform.position.x - fwd * 1.6f, target.transform.position.y + 0.5f);
        if (!Physics2D.Raycast(back, Vector2.down, 3f, groundLayer.value != 0 ? groundLayer.value : LayerMask.GetMask("Ground"))) { _diveCd = 1f; return; }
        if (_atk.BotAirPress(fwd, false)) { SetAct("dive"); _diveCd = 3f; }
    }
    /// plan #13: holding a pickup weapon — swing at the nearest racer in reach (front first, a quick turn for one right behind);
    /// the human is the favourite, other bots only where the camera sees it (same rule as the bare-hand attack)
    void WeaponJostle(bool onCam)
    {
        bool thrown = _atk.WeaponKind == WeaponDefs.Thrown;   // KRIS 10:3x: a throw reaches ~8 u, forward targets only
        float reach = thrown ? WeaponProjectile.Reach - 1f : WeaponDefs.D[_atk.WeaponKind].w + 0.35f;
        RacerBody target = null; float best = 99f; int dir = 1;
        foreach (var o in RacerBody.All)
        {
            if (o == null || o == _body || !o.isActiveAndEnabled) continue;
            var rp = o.GetComponent<RacePlayer>(); if (rp != null && (rp.hasFinished || rp.InGrace)) continue;
            Vector2 d = o.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 0.9f || Mathf.Abs(d.x) > reach) continue;
            int fwd = _navDir != 0 ? _navDir : (d.x >= 0 ? 1 : -1);
            if (thrown)
            {
                // KRIS 12-29 20:2x: LEAD the throw — where will the target be when the ball gets there (closing speed on x,
                // its own rise / fall on y); the flat line only hits what is at hand height by then
                var orb = o.GetComponent<Rigidbody2D>(); Vector2 ov = orb != null ? orb.linearVelocity : Vector2.zero;
                float sgn = d.x >= 0f ? 1f : -1f, close = WeaponProjectile.VX - ov.x * sgn;
                if (close < 6f) continue;
                float tt = Mathf.Abs(d.x) / close;
                float yAt = d.y + Mathf.Clamp(ov.y, -8f, 8f) * tt, xAt = Mathf.Abs(d.x) + ov.x * sgn * tt;
                if (Mathf.Abs(d.x) < 0.6f || Mathf.Abs(yAt) > 0.7f || xAt > reach) continue;
                if (!WeaponProjectile.Old && Mathf.Abs(d.x) > 7f && Random.value > 0.5f) continue;   // long shots: not every time
            }
            float score = Mathf.Abs(d.x) + (d.x * fwd < 0f ? 0.8f : 0f) - (o.IsHuman ? 0.6f : 0f);
            if (score < best) { best = score; target = o; dir = d.x >= 0 ? 1 : -1; }
        }
        if (target == null) { _jostleCd = 0.15f; return; }
        float chance = target.IsHuman ? 0.75f : 0.55f;
        if (persona == Persona.Noob) chance *= 0.6f;
        if (Random.value > chance) { _jostleCd = 0.5f; return; }
        _jostleCd = 1.1f;
        SetAct("weapon");
        _atk.BotPress(dir);
    }
    IEnumerator LungeCo(int dir)
    {
        _navDir = dir; StartCoroutine(DoDash());
        yield return new WaitForSeconds(Random.Range(0.04f, 0.1f));
        if (_atk != null) _atk.BotPress(dir);
    }
    IEnumerator StringCo(int dir, int n)
    {
        for (int k = 0; k < n; k++)
        {
            if (_atk == null || !_atk.BotPress(dir)) yield break;
            yield return new WaitForSeconds(Random.Range(0.2f, 0.3f));
        }
    }
    /// combat slice 1: my LUNGE connected → the dash ends, I bounce off at run speed
    public void CancelDash()
    {
        if (!isDashing) return;
        isDashing = false; sr.color = baseColor;
        rb.linearVelocity = new Vector2(Mathf.Sign(rb.linearVelocity.x) * speed, rb.linearVelocity.y);
    }

    void MaybeDash(NavGraph.Edge e)
    {
        if (persona == Persona.AFK || persona == Persona.Noob) return;
        if (!isDashing && dashCooldownTimer <= 0 && isGrounded && jumpCooldown <= 0 && _navDir != 0)
        {
            float room = Mathf.Abs(e.takeoffX - transform.position.x);
            if (room > 9f && !KillBlock.Near(transform.position, 8f) && !DashHitsSaw(_navDir, (Vector2)transform.position + Vector2.down * 0.69f)) { SetAct("dash"); StartCoroutine(DoDash()); }   // never dash into a takeoff spot / a saw
        }
    }

    // ── Stuck detection ───────────────────────────────────────────────────
    private float   stuckTimer;
    private Vector3 lastStuckPos;

    // ── Wall-jump shaft mode (Ultra only) ─────────────────────────────────
    // The Zone-5 shaft: left wall inner face x≈109.5, right wall inner face x≈113.5
    // Walls hover at y=0; bot passes under at ground level, then jumps in and climbs.
    private bool  inShaftMode  = false;
    private int   shaftDir     = 1;    // 1=moving right toward right wall, -1=left
    private const float SHAFT_X_MIN  = 108.5f;
    private const float SHAFT_X_MAX  = 114.5f;
    private const float SHAFT_ENTRY_X = 110.5f; // where bot jumps up to enter
    private const float SHAFT_TOP_Y   = 8.5f;   // once above this, exit shaft mode

    // ── Init ──────────────────────────────────────────────────────────────

    void Awake()
    {
        rb        = GetComponent<Rigidbody2D>();
        sr        = GetComponent<SpriteRenderer>();
        baseColor = sr.color;

        // Default speed = player speed; overridden by ApplyPreset before race starts
        speed            = 8.0f;
        reactionDelay    = Random.Range(0.09f, 0.18f);
        dashCooldownTimer = Random.Range(3f, 8f);
        stuckTimer       = stuckRecoveryTime;
        lastStuckPos     = transform.position;
    }

    void Start()
    {
        if (WaypointPath.Instance != null)
            waypoints = WaypointPath.Instance.points;
    }

    // Called by DifficultyManager.Select() before the race starts
    public void ApplyPreset(DifficultyManager.Preset p)
    {
        speed          = Random.Range(p.speedMin, p.speedMax);
        reactionDelay  = Random.Range(p.reactMin, p.reactMax);
        mistakeChance  = p.mistakeChance;
        stuckRecoveryTime = p.stuckRecoveryTime;
        useWallJump    = p.useWallJump;
        lookahead      = p.lookahead;
        dashCooldownMin = p.dashCDMin;
        dashCooldownMax = p.dashCDMax;
        dashCooldownTimer = Random.Range(p.dashCDMin * 0.5f, p.dashCDMax); // staggered
        catchUpBoost1  = 1.00f;   // no rubber-banding — all equal
        catchUpBoost2  = 1.00f;
        leadBoost      = 1.00f;
        jumpForce      = 16f;     // KRIS 19:0x P2: 16 = player; same jump as player (PlayerController 15; was 14 = 2.78 u, now 3.0 u)
        maxVelocity    = 18f;     // same cap for everyone

        stuckTimer   = stuckRecoveryTime > 0 ? stuckRecoveryTime : float.MaxValue;
        lastStuckPos = transform.position;
    }

    public void ResetWaypoint()
    {
        _climb = null;
        _raceT = 0f; _flight = null; _idleUntil = 0f; _hesitateUntil = 0f; _takeoffJitter = 0f; _funJumpAt = 0f; _rageUntil = 0f; _lookBackUntil = 0f;
        currentWaypoint = 0;
        isDashing       = false;
        jumpQueued      = false;
        inShaftMode     = false;
        shaftDir        = 1;
    }

    // ── Update ────────────────────────────────────────────────────────────

    /// HERO SHOWCASE part 2 (Showcase.cs): the bot is a scripted sparring partner (no nav, no AI decisions)
    [System.NonSerialized] public bool Show, ShowPoke; [System.NonSerialized] public float ShowX;
    static int _botStand = -1;
    /// review aid ?botstand=1&hurttest=1 (#14): a standing bot punches the human when he is in reach (feedback captures)
    float _pokeT = -9f;
    void HurtTestPoke()
    {
        if (Time.time - _pokeT < 1.2f) return;
        if (_atk == null) _atk = GetComponent<RacerAttack>();
        if (_atk == null || _atk.Busy) return;
        foreach (var o in RacerBody.All)
        {
            if (o == null || !o.IsHuman) continue;
            Vector2 d = o.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 0.5f || Mathf.Abs(d.x) < 0.3f || Mathf.Abs(d.x) > 1.4f) return;
            if (_atk.BotPress(d.x > 0f ? 1 : -1)) _pokeT = Time.time;
            return;
        }
    }
    static bool BotStand { get { if (_botStand < 0) _botStand = (Application.absoluteURL ?? "").Contains("botstand=1") ? 1 : 0; return _botStand == 1; } }
    void Update()
    {
        if (!canMove) return;
        // c54 bounds audit: bots get the human's out-of-world rule (y < -12 → last checkpoint); before, a bot that left the map just kept falling
        if (transform.position.y < -12f && TryGetComponent<RacePlayer>(out var fellRp) && !fellRp.hasFinished)
        { fellRp.Why = "fell below y-12"; fellRp.Respawn(); ResetWaypoint(); return; }
        if (BotStand) { _navDir = 0; if (HitFeedback.HurtTest) HurtTestPoke(); return; }   // review aid ?botstand=1: bots stand still (body-contact mechtest)
        if (Show)
        {   // HERO SHOWCASE part 2: scripted sparring partner — walks to ShowX and stands there, punches the human in reach when told
            float sdx = ShowX - transform.position.x;
            _navDir = Mathf.Abs(sdx) < 0.12f ? 0 : sdx > 0f ? 1 : -1;
            if (_footW <= 0f) { var c3 = GetComponent<Collider2D>(); _footW = c3 != null ? c3.bounds.size.x * 0.9f : 0.5f; }
            isGrounded = Physics2D.OverlapBox(transform.position + Vector3.down * 0.8f, new Vector2(_footW, 0.3f), 0f, groundLayer);
            if (ShowPoke && _navDir == 0) HurtTestPoke();
            return;
        }
        if (WingGate.IsFlying(rb)) { _navDir = 1; return; }
        if (GravFlip.All.Count > 0 && GravFlip.IsFlipped(rb)) { _navDir = GravFlip.DirOf(rb); return; }   // CV2: on the ceiling GravFlip jumps the holes, the bot runs on   // CV2: the wing gate flies the bot (flaps), it just keeps heading on
        if (NavGraph.Building) { return; }   // route map still being computed (first moments of a race)
        if (!NavActive && (waypoints == null || waypoints.Length == 0)) return;

        bool wasGrounded = isGrounded;
        // feet BOX as wide as the body: a circle at the centre missed ledge corners,
        // leaving the bot balanced on an edge, "airborne" and unable to jump (hand-made maps)
        if (_footW <= 0f) { var c2 = GetComponent<Collider2D>(); _footW = c2 != null ? c2.bounds.size.x * 0.9f : 0.5f; }
        isGrounded = Physics2D.OverlapBox(
            transform.position + Vector3.down * 0.8f, new Vector2(_footW, 0.3f), 0f, groundLayer);
        // perched on a ledge corner (rounded collider hangs on the edge, vy = 0, no ground under the box): count as standing
        if (!isGrounded && Mathf.Abs(rb.linearVelocity.y) < 0.05f) { _perchT += Time.deltaTime; if (_perchT > 0.15f) isGrounded = true; }
        else _perchT = 0f;

        // Reset jumps only on the landing edge (not every grounded frame) — otherwise a bot
        // regains its double-jump for a frame or two right after launch.
        if (!wasGrounded && isGrounded) jumpsRemaining = PlayerController.MAX_JUMPS;
        if (isGrounded) _groundT = Time.time;
        else if (PlayerController.MAX_JUMPS == 1 && Time.time - _groundT > 0.1f) jumpsRemaining = 0;   // (D) no air jump

        // CV2 trial B: the oni mask is waking / watching → a grounded bot holds still (own reaction time; airborne bots land first)
        if (OniGuardian.All.Count > 0 && isGrounded && !isDashing)
        {
            if (_oniReact < 0f) _oniReact = Random.value < 0.12f ? Random.Range(0.45f, 0.62f) : Random.Range(0.04f, 0.36f);
            if (OniGuardian.Freeze(transform.position.x, _oniReact)) { _navDir = 0; _idleUntil = Mathf.Max(_idleUntil, Time.time + 0.05f); return; }
        }

        jumpCooldown      -= Time.deltaTime;
        dashCooldownTimer -= Time.deltaTime;

        // CV2 trial E bridge: standing on solid ground before crumble tiles that shake / are gone → wait for them to come back
        if (CrumblePlatform.All.Count > 0 && isGrounded && !isDashing && RaceManager.Instance != null && RaceManager.Instance.IsRacing && CrumbleAheadUnsafe()) { _navDir = 0; return; }

        // CV2 trial E: a crown holder close by → dash into it (steal); within 8 u on the same floor → go after it
        // ORCH 23:5x (6): no crown chase / flee / punch in or next to a press corridor — the chase flipped direction inside the
        // pockets and walked bots into presses 6 and 8 (E: 46 press deaths); there the normal nav times the presses
        if (TrialCrown.Active && isGrounded && !isDashing && RaceManager.Instance != null && RaceManager.Instance.IsRacing
            && !(KillBlock.Live.Count > 0 && KillBlock.Near(transform.position, 1.5f)))
        {
            if (_rp == null) _rp = GetComponent<RacePlayer>();
            if (_atk == null) _atk = GetComponent<RacerAttack>();
            int pd = TrialCrown.BotPunchDir(_rp);   // KRIS 15:5x: adjacent to the holder → punch it (a landed hit steals)
            if (pd != 0 && _atk != null && !_atk.Busy && _atk.BotPress(pd)) { _navDir = pd; return; }
            int dd = TrialCrown.BotDashDir(_rp);
            if (dd != 0 && dashCooldownTimer <= 0f && !CrownStepUnsafe(dd, true)) { _navDir = dd; StartCoroutine(DoDash()); return; }
            int fd = TrialCrown.BotFleeDir(_rp);
            if (fd != 0) { _navDir = CrownSafeDir(fd); ExecuteQueuedJump(); return; }
            int cd = TrialCrown.BotChaseDir(_rp);
            if (cd != 0) { _crownChase = true; _navDir = CrownSafeDir(cd); ExecuteQueuedJump(); return; }
            _crownChase = false;
        }

        if (NavActive)
        {
            NavUpdate();
            ExecuteQueuedJump();
            StuckCheck();
            return;
        }

        // ── Ultra: wall-shaft shortcut logic ────────────────────────────
        if (useWallJump) UpdateShaftBehavior();

        // Skip normal navigation while in shaft mode
        if (inShaftMode) return;

        // ── Normal waypoint navigation ───────────────────────────────────
        Vector3 target = waypoints[Mathf.Min(currentWaypoint, waypoints.Length - 1)];
        float dx = target.x - transform.position.x;
        float dy = target.y - transform.position.y;

        if (Mathf.Abs(dx) < 2f && Mathf.Abs(dy) < 2.5f)
            currentWaypoint = Mathf.Min(currentWaypoint + 1, waypoints.Length - 1);

        // ── Dash: only on safe flat ground ──────────────────────────────
        if (!isDashing && dashCooldownTimer <= 0 && isGrounded && jumpCooldown <= 0)
        {
            bool safeAhead = Physics2D.Raycast(
                transform.position + Vector3.right * 1.8f, Vector2.down, 2f, groundLayer);
            if (safeAhead && !KillBlock.Near(transform.position, 8f) && !DashHitsSaw(_navDir != 0 ? _navDir : 1, (Vector2)transform.position + Vector2.down * 0.69f)) StartCoroutine(DoDash());
        }

        // ── Jump decision ────────────────────────────────────────────────
        if (!jumpQueued && jumpCooldown <= 0 && isGrounded && jumpsRemaining > 0)
        {
            bool wallAhead = Physics2D.Raycast(
                transform.position, Vector2.right, lookahead * 1.3f, groundLayer);
            bool gapAhead  = !Physics2D.Raycast(
                transform.position + Vector3.right * lookahead, Vector2.down, 2f, groundLayer);
            bool needHeight = dy > 1.5f;

            if (wallAhead || gapAhead || needHeight)
            {
                // Mistake system: Easy bots randomly botch jumps
                if (mistakeChance > 0f && Random.value < mistakeChance)
                {
                    // Botched! Don't jump — bot will run into wall or fall off edge.
                    // Add a small cooldown so it doesn't retry on the next frame.
                    jumpCooldown = Random.Range(0.1f, 0.3f);
                }
                else
                {
                    jumpQueued     = true;
                    jumpQueueTimer = reactionDelay;
                }
            }
        }

        // ── Double jump in air ───────────────────────────────────────────
        // Mirrors the player: if still airborne with a jump left and a reason to
        // use it (gap ahead or need more height), queue a second jump.
        // Subject to the same mistake system as the ground jump.
        if (PlayerController.MAX_JUMPS > 1 && !jumpQueued && jumpCooldown <= 0 && !isGrounded
            && jumpsRemaining > 0 && rb.linearVelocity.y < 1.5f)
        {
            bool gapStillAhead = !Physics2D.Raycast(
                transform.position + Vector3.right * lookahead, Vector2.down, 2.5f, groundLayer);
            bool needMoreHeight = dy > 1.0f;

            if (gapStillAhead || needMoreHeight)
            {
                if (mistakeChance <= 0f || Random.value > mistakeChance)
                {
                    jumpQueued     = true;
                    jumpQueueTimer = reactionDelay * 0.5f;
                }
                else
                    jumpCooldown = Random.Range(0.05f, 0.15f);
            }
        }

        ExecuteQueuedJump();
        StuckCheck();
    }

    bool CrumbleAheadUnsafe()
    {
        Vector2 p = transform.position; float fy = p.y - 0.69f;
        foreach (var c in CrumblePlatform.All)
        {
            if (c == null) continue;
            var h = c.Home; if (Mathf.Abs(h.y - fy) > 0.8f) continue;
            if (Mathf.Abs(h.x - p.x) < 1.4f) return false;   // already on the bridge: keep running
        }
        foreach (var c in CrumblePlatform.All)
        {
            if (c == null || c.Danger < 0.45f) continue;
            var h = c.Home; if (Mathf.Abs(h.y - fy) > 0.8f) continue;
            float dx = h.x - p.x;
            if (dx > 0.8f && dx < 3.6f + (GetInstanceID() & 3) * 0.4f) return true;
        }
        return false;
    }

    /// KRIS 12-28 04:3x: crown chases / flees ran blindly into the (now deadly) spiked press → wait while the step ahead is dangerous
    int CrownSafeDir(int dir)
    {
        // KRIS 18:5x press corridor: chasing / fleeing through presses = same pocket timing as the race nav
        if (KillBlock.Live.Count > 0 && KillBlock.Plan((Vector2)transform.position + Vector2.down * Contraption.HALF_H, dir, speed, out int km)) return km;
        if (!CrownStepUnsafe(dir, false)) return dir;
        Vector2 p = transform.position;
        return MovingHazard.AnyDanger(p, 0.8f, 0.8f) ? -dir : 0;   // too close to its edge → step back, else wait here
    }
    bool CrownStepUnsafe(int dir, bool dash)
    {
        if (MovingHazard.All.Count == 0) return false;
        Vector2 p = transform.position;
        if (dash && KillBlock.Near(p, 8f)) return true;   // KRIS 18:5x: never dash through a press corridor
        if (MovingHazard.AnyInside(p)) return false;   // already under it: keep going, get out
        if (MovingHazard.AnyDanger(p + new Vector2(dir * 1.1f, 0f), 0.5f, 0.8f) || MovingHazard.AnyDanger(p + new Vector2(dir * 1.9f, 0f), 0.5f, 0.8f)) return true;
        return dash && (MovingHazard.AnyDanger(p + new Vector2(dir * 3f, 0f), 0.45f, 0.5f) || MovingHazard.AnyDanger(p + new Vector2(dir * 5.5f, 0f), 0.45f, 0.6f));
    }

    void ExecuteQueuedJump()
    {
        if (jumpQueued)
        {
            jumpQueueTimer -= Time.deltaTime;
            if (jumpQueueTimer <= 0)
            {
                jumpQueued = false;
                // KRIS 12-28 03:5x: a shoved bot must not hop (fun / rage / pile hops read as «the shove made him jump»)
                if (_body == null) _body = GetComponent<RacerBody>();
                if (_flight == null && _body != null && _body.Sliding) return;
                // playtest 12-28 P2: no ROUTE jump mid-slide either (a shoved bot taking off at 16 read as the pop) — drop the plan, re-plan after
                if (_flight != null && _body != null && _body.SlideLock) { _flight = null; return; }
                if (_flight == null && isGrounded && MovingHazard.All.Count > 0 && HopHitsSaw()) return;   // U72: no fun/rage hop into a saw
                // ORCH 19:3x bot audit #2 (O spiked ceiling corridor: 76 deaths / 4 runs from fun / rage hops): no free hop under spikes
                if (_flight == null && isGrounded && NavGraph.Current != null && NavGraph.Current.KillAbove(transform.position + Vector3.down * 0.69f, 5f)) return;
                // … nor into a windmill's sweep (O last bridge: fun hops under the arms batted bots into the lava)
                if (_flight == null && isGrounded && Windmill.All.Count > 0 && UnderMill()) return;
                if (_flight == null) SetAct("hop");
                if (jumpsRemaining > 0)
                {
                    rb.linearVelocity = new Vector2(rb.linearVelocity.x,
                        jumpForce * (isGrounded ? 1f : 0.88f));
                    jumpCooldown = 0.35f;
                    jumpsRemaining--;
                }
            }
        }
    }

    float _dbgT; Vector3 _dbgPos;
    static int _urlBotLog = -1; static bool UrlBotLog { get { if (_urlBotLog < 0) _urlBotLog = (Application.absoluteURL ?? "").Contains("botlog=1") ? 1 : 0; return _urlBotLog == 1; } }   // review aid: [BotStuck] in the browser
    float _footW;
    /// ORCH 19:3x bot audit #7: two flush floor blocks at the same height — the box body's bottom corner catches the next
    /// block's top corner (navDir set, grounded, vx 0 for 9-17 s until the 8-s reset: O 30.5,46 · 159.7,36.5 · C 92.7,46.4 · 57.2,8).
    /// Pressing on for 0.25 s with no wall face above the feet and floor continuing ahead → lift 0.05 u over the seam.
    float _seamT; static readonly RaycastHit2D[] _seamBuf = new RaycastHit2D[6];
    bool SolidRay(Vector2 o, Vector2 d, float len, int mask)
    {
        int n = Physics2D.RaycastNonAlloc(o, d, _seamBuf, len, mask);
        for (int i = 0; i < n; i++)
        {
            var c = _seamBuf[i].collider; if (c == null || c.isTrigger || c == _col) continue;
            if (c.attachedRigidbody != null && c.attachedRigidbody.GetComponent<RacerBody>() != null) continue;
            return true;
        }
        return false;
    }
    static readonly Collider2D[] _ptBuf = new Collider2D[6];
    Collider2D SolidAt(Vector2 pt, int mask)
    {
        int n = Physics2D.OverlapPointNonAlloc(pt, _ptBuf, mask);
        for (int i = 0; i < n; i++)
        {
            var c = _ptBuf[i]; if (c == null || c.isTrigger || c == _col) continue;
            if (c.attachedRigidbody != null && c.attachedRigidbody.GetComponent<RacerBody>() != null) continue;
            return c;
        }
        return null;
    }
    void SeamUnstick()
    {
        if (_col == null || !isGrounded || _navDir == 0 || isDashing || jumpQueued || _climb != null || Mathf.Abs(rb.linearVelocity.x) > 0.4f
            || (_body != null && _body.Sliding)) { _seamT = 0f; return; }
        _seamT += Time.deltaTime; if (_seamT < 0.25f) return;
        _seamT = 0f;
        if (_rp == null) _rp = GetComponent<RacePlayer>();
        if (_rp != null && _rp.hasFinished) return;
        var b = _col.bounds; int mask = groundLayer.value != 0 ? groundLayer.value : LayerMask.GetMask("Ground");
        Vector2 feet = new Vector2(b.center.x, b.min.y);
        float hw = b.extents.x;
        // a real seam = the floor under me and the floor just past my leading edge are two different colliders, flush on top
        var under = SolidAt(new Vector2(feet.x, feet.y - 0.06f), mask); var ahead = SolidAt(new Vector2(feet.x + _navDir * (hw + 0.12f), feet.y - 0.06f), mask);
        if (under == null || ahead == null || under == ahead || Mathf.Abs(under.bounds.max.y - ahead.bounds.max.y) > 0.08f) return;
        if (SolidRay(new Vector2(feet.x, feet.y + 0.12f), Vector2.right * _navDir, hw + 0.3f, mask)) return;   // a real wall / step
        if (!SolidRay(new Vector2(feet.x + _navDir * (hw + 0.2f), feet.y + 0.1f), Vector2.down, 0.25f, mask)) return;   // a ledge: no floor ahead
        rb.position += new Vector2(_navDir * 0.06f, 0.05f);
        if (BotSim.Active || UrlBotLog) Debug.Log($"[BotSeam] {name} lifted over a seam at ({feet.x:F1},{feet.y:F2}) dir={_navDir}");
    }

    void StuckCheck()
    {
        if (NavActive) SeamUnstick();
        // diagnostics: report a bot that hasn't progressed in 3 s
        if ((BotSim.Active || UrlBotLog) && NavActive && Time.time > _dbgT)
        {
            if (_dbgT > 0f && Vector3.Distance(transform.position, _dbgPos) < 1f && _raceT > _startDelay + 3f && Time.time > _idleUntil + 3f)
            {
                var g = NavGraph.Current; var col = GetComponent<Collider2D>();
                Vector2 feet = col != null ? new Vector2(col.bounds.center.x, col.bounds.min.y) : (Vector2)transform.position;
                var s = g.SurfaceAt(feet);
                Debug.Log($"[BotStuck] {name} {persona} pos=({feet.x:F1},{feet.y:F2}) grounded={isGrounded} surf={(s != null ? $"{s.x0:F1}..{s.x1:F1}@{s.y:F2} cost={s.cost:F0}" : "none")} edge={(s != null && s.best != null ? $"k{s.best.kind} tx={s.best.takeoffX:F1} d{s.best.dir} -> {s.best.to.x0:F1}..{s.best.to.x1:F1}@{s.best.to.y:F2}" : "-")} navDir={_navDir} vy={rb.linearVelocity.y:F1} vx={rb.linearVelocity.x:F1} ext={(_body != null ? _body.ExtVx : 0f):F1} act={Act}");
            }
            _dbgT = Time.time + 3f; _dbgPos = transform.position;
        }

        // hard reset: no real progress for 8 s (wedged, looping a jump, lost) → go back to the
        // last checkpoint like a player hitting "respawn". Not for AFK zone-outs.
        if (NavActive && _climb == null && !AssistHold && !MateHold && _raceT > _startDelay + 4f && Time.time > _idleUntil + 2f
            && !(KillBlock.Live.Count > 0 && Act != null && Act.StartsWith("press-") && Time.time - ActAt < 1.5f))   // c35: a bot holding a newcomer's slot by the finish is waiting on purpose (R: 14 resets / run)
        {
            if (Time.time > _resetT)
            {
                if (_resetT > 0f && Vector3.Distance(transform.position, _resetPos) < 2f)
                {
                    var rp = GetComponent<RacePlayer>();
                    if (rp != null && !rp.hasFinished) { if (BotSim.Active) Debug.Log($"[BotReset] {name} at ({transform.position.x:F1},{transform.position.y:F1})"); rp.Respawn(); ResetWaypoint(); }
                }
                _resetT = Time.time + 8f; _resetPos = transform.position;
            }
        }

        if (stuckRecoveryTime > 0)
        {
            stuckTimer -= Time.deltaTime;
            if (stuckTimer <= 0)
            {
                stuckTimer = stuckRecoveryTime;
                float moved = Vector3.Distance(transform.position, lastStuckPos);
                bool pressQueue = KillBlock.Live.Count > 0 && Act != null && Act.StartsWith("press-") && Time.time - ActAt < 1.5f;   // ORCH 23:5x: waiting for a press on purpose — a recovery hop there jumped whole queues into the strokes
                if (moved < 0.4f && canMove && !pressQueue) // barely moved — stuck
                {
                    // Recovery: jump if grounded, or try reversing briefly
                    if (isGrounded && jumpsRemaining > 0)
                    {
                        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
                        jumpsRemaining--;
                    }
                }
                lastStuckPos = transform.position;
            }
        }
    }

    // ── Wall-shaft logic (Ultra only) ────────────────────────────────────
    // How it works:
    //   1. Bot runs under the shaft walls at ground level (walls start at y=0)
    //   2. At the entry X zone it jumps up into the shaft gap
    //   3. Once above y=0, it alternates left-right to wall-jump up
    //   4. Reaches top platform (y≈9.5), grabs speed pad, rockets to finish

    void UpdateShaftBehavior()
    {
        float px = transform.position.x;
        float py = transform.position.y;

        // Exit shaft mode once we've cleared the top
        if (inShaftMode && py >= SHAFT_TOP_Y)
        {
            inShaftMode = false;
            return;
        }

        // Inside the shaft (above ground level) — wall jump
        if (inShaftMode)
        {
            const float hw = 0.4f;
            bool wallR = Physics2D.Raycast(
                (Vector2)transform.position + Vector2.right * hw, Vector2.right, 0.25f, groundLayer);
            bool wallL = Physics2D.Raycast(
                (Vector2)transform.position - Vector2.right * hw, Vector2.left,  0.25f, groundLayer);

            if (wallR && shaftDir == 1)
            {
                rb.linearVelocity = new Vector2(-9f, jumpForce * 0.95f);
                shaftDir = -1;
            }
            else if (wallL && shaftDir == -1)
            {
                rb.linearVelocity = new Vector2(9f, jumpForce * 0.95f);
                shaftDir = 1;
            }
            return;
        }

        // Approaching shaft entry: jump up to enter it
        bool nearEntry = px > SHAFT_X_MIN && px < SHAFT_ENTRY_X && isGrounded;
        if (nearEntry && jumpCooldown <= 0)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            jumpCooldown = 0.3f;
            inShaftMode  = true;
            shaftDir     = 1;
        }
    }

    IEnumerator DoDash()
    {
        isDashing = true;
        dashCooldownTimer = Random.Range(dashCooldownMin, dashCooldownMax);
        bool wind = Time.time < SkillDashUntil; if (wind) SkillDashUntil = -9f;
        float dashVel = Mathf.Min(speed * 2.2f, maxVelocity) * (wind ? 1.15f : 1f) * (_skillDir != 0 ? _skillDir : NavActive && _navDir < 0 ? -1f : 1f);
        _skillDir = 0;
        rb.linearVelocity = new Vector2(dashVel, rb.linearVelocity.y);
        if (_body == null) _body = GetComponent<RacerBody>();
        if (_body != null) _body.IntentVx = dashVel;

        sr.color = new Color(
            Mathf.Min(baseColor.r + 0.4f, 1f),
            Mathf.Min(baseColor.g + 0.4f, 1f),
            Mathf.Min(baseColor.b + 0.4f, 1f));

        yield return new WaitForSeconds(wind ? 0.26f : 0.18f);
        sr.color  = baseColor;
        isDashing = false;
    }

    float CatchUpBoost()
    {
        if (waypoints == null) return leadBoost;
        float progress = (float)currentWaypoint / waypoints.Length;
        if (progress < 0.15f) return catchUpBoost1;
        if (progress < 0.35f) return catchUpBoost2;
        return leadBoost; // Easy: 0.94 (eases off), Ultra: 1.10 (pushes harder)
    }

    // ── Wall-jump chimney ────────────────────────────────────────────────
    NavGraph.Edge _climb; int _climbDir; float _climbT, _climbWallT, _climbDbg;

    void ClimbUpdate(Vector2 feet, float now)
    {
        var e = _climb;
        float hw = _col != null ? _col.bounds.extents.x : 0.44f;
        if (BotSim.Active && now > _climbDbg) { _climbDbg = now + 0.25f; Debug.Log($"[Climb] {name} feet=({feet.x:F2},{feet.y:F2}) vy={rb.linearVelocity.y:F1} dir={_climbDir} gr={isGrounded} L={e.wallL:F2} R={e.wallR:F2} exitY={e.to.y:F2} hw={hw:F2}"); }
        // out over the top → hand back to normal navigation once we're standing on the exit
        bool pastWall = e.dir > 0 ? feet.x - hw > e.wallR + 0.05f : feet.x + hw < e.wallL - 0.05f;   // already over the exit side
        if (feet.y > e.to.y + 0.25f || pastWall)
        {
            // steer onto the exit ledge and stop there (don't sail off its far end)
            float dl = e.landX - feet.x;
            _navDir = Mathf.Abs(dl) < 0.3f ? 0 : (dl > 0 ? 1 : -1);
            // only hand over once we're clear of the chimney (touching the wall top counts as "grounded")
            bool clear = e.dir > 0 ? feet.x - hw > e.wallR + 0.7f : feet.x + hw < e.wallL - 0.7f;
            if (isGrounded && clear) { _climb = null; }
            return;
        }
        if (now - _climbT > 12f) { _climb = null; return; }   // give up, normal nav / reset takes over
        // fell back to the floor → start again
        if (isGrounded && rb.linearVelocity.y <= 0.1f && now - _climbWallT > 0.25f)
        {
            if (feet.y < e.from.y + 0.3f && Mathf.Abs(feet.x - e.takeoffX) > 0.3f) { _navDir = feet.x < e.takeoffX ? 1 : -1; return; }
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce); _climbWallT = now;
        }
        _navDir = _climbDir;
        // touching the wall we're heading to → kick off it
        bool touch = _climbDir > 0 ? feet.x + hw >= e.wallR - 0.08f : feet.x - hw <= e.wallL + 0.08f;
        if (touch && now - _climbWallT > 0.12f)
        {
            _climbDir = -_climbDir; _climbWallT = now;
            rb.linearVelocity = new Vector2(_climbDir * speed * 0.7f, jumpForce * 0.95f);
        }
    }

    void FixedUpdate()
    {
        if (!canMove) return;
        if (_climb != null)
        {
            float cvx = _navDir * speed * 0.7f;
            rb.linearVelocity = new Vector2(cvx, Mathf.Clamp(rb.linearVelocity.y, MAX_FALL, MAX_RISE));
            if (_body == null) _body = GetComponent<RacerBody>();
            if (_body != null) _body.IntentVx = cvx;
            return;
        }

        if (inShaftMode)
        {
            // Inside shaft: move toward the target wall
            rb.linearVelocity = new Vector2(shaftDir * speed * 0.65f, rb.linearVelocity.y);
        }
        else if (!isDashing)
        {
            float navSpeed = _flight != null ? speed * Mathf.Max(1f, _speedMul) : speed * _speedMul * HumanSpeed();   // full speed while executing a jump
            float runVx = NavGraph.Building ? 0f : NavActive ? _navDir * navSpeed : speed * CatchUpBoost();
            if (BotStand) runVx = 0f;
            if (Show) runVx = _navDir * speed * 0.62f;
            if (_body == null) _body = GetComponent<RacerBody>();
            if (_atk == null) _atk = GetComponent<RacerAttack>();
            if (SkillSpeed > 0f && Mathf.Abs(runVx) > 0.5f) runVx = Mathf.Sign(runVx) * Mathf.Min(Mathf.Abs(runVx) + SkillSpeed, 13.5f);   // #14 YUKI tailwind
            if (_atk != null) runVx *= _atk.MoveMul;                                   // combat slice 1: swing slows, slam lag stops
            if (_body != null && Time.time < _body.StumbleUntil) runVx *= 0.5f;        // hit from behind = stumble
            if (_body != null && Time.time < _body.DuckUntil) runVx *= 0.7f;           // heads B: stomped
            if (_body != null) _body.IntentVx = runVx;
            rb.linearVelocity = new Vector2(runVx + (_body != null ? _body.ExtVx : 0f), rb.linearVelocity.y);
        }

        float vx = Mathf.Clamp(rb.linearVelocity.x, -maxVelocity, maxVelocity);
        float vy = Mathf.Clamp(rb.linearVelocity.y, MAX_FALL, MAX_RISE);
        rb.linearVelocity = new Vector2(vx, vy);
    }
}
