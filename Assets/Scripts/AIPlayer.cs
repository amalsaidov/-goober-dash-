using System.Collections;
using UnityEngine;

public class AIPlayer : MonoBehaviour
{
    // M15c hazard waits: never stand still for more than 3 s in a row (a sweep pattern the check can't find a gap in)
    float _hzWaitSince = -1f, _hzIgnoreUntil = -1f, _hzLast = -9f;
    bool HazardWaitOk(float now) => now >= _hzIgnoreUntil;
    /// U72: beat-predicted path tests against the saws — where will I be at time t, and will a blade be there at that beat time?
    bool ArcHit(NavGraph.Edge e, Vector2 feet)
    {
        var ng = NavGraph.Current;
        float G = ng != null ? ng.gravity : 35f, v2 = ng != null ? ng.airJumpV : 12.3f;
        float T = Mathf.Max(0.25f, e.time), y1 = e.to.y + 0.75f, dt = T / 14f, vx = (e.landX - feet.x) / T;
        float x = feet.x, y = feet.y + 0.75f, vy = jumpForce; bool dj = e.kind == 2;
        for (int i = 1; i <= 14; i++)
        {   // the same ballistic flight the graph planned (jump, planned double jump at the apex)
            vy -= G * dt; if (dj && vy < 1.5f) { vy = v2; dj = false; }
            y += vy * dt; x += vx * dt;
            if (i > 7) y = Mathf.Max(y, y1);
            if (MovingHazard.AnyExactHitAt(new Vector2(x, y), 0.7f, i * dt)) return true;
        }
        for (float t = 0.08f; t <= 0.5f; t += 0.07f)   // and the first steps after landing
            if (MovingHazard.AnyExactHitAt(new Vector2(e.landX + e.dir * speed * t, y1), 0.55f, T + t)) return true;
        return false;
    }
    bool HopHitsSaw()
    {
        var ng = NavGraph.Current; float G = ng != null ? ng.gravity : 35f;
        Vector2 p0 = transform.position; float vx = rb.linearVelocity.x;
        for (float t = 0.08f; t <= 0.8f; t += 0.08f)
            if (MovingHazard.AnyExactHitAt(new Vector2(p0.x + vx * t, p0.y + jumpForce * t - 0.5f * G * t * t), 0.7f, t)) return true;
        return false;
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
    bool StayHit(Vector2 feet)
    {
        for (float t = 0f; t <= 0.6f; t += 0.06f)
            if (MovingHazard.AnyExactHitAt(new Vector2(feet.x, feet.y + 0.75f), 0.5f, t)) return true;
        return false;
    }
    bool PathHit(int dir, Vector2 feet)
    {
        for (float t = 0.05f; t <= 0.85f; t += 0.05f)
            if (MovingHazard.AnyExactHitAt(new Vector2(feet.x + dir * speed * t, feet.y + 0.75f), 0.5f, t)) return true;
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

    public float jumpForce = 14f;
    public LayerMask groundLayer;
    [HideInInspector] public bool  canMove  = false;
    [HideInInspector] public float speed    = 6f;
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
    private int    jumpsRemaining = 2;
    private float  reactionDelay  = 0.12f;
    private float  dashCooldownTimer;
    private bool   isDashing;
    public  bool   IsDashing  => isDashing;   // read by CharacterRunner (pose sprites)
    public  bool   IsGrounded => isGrounded;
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
        if (_raceT < _startDelay) { _navDir = 0; return; }
        if (persona == Persona.AFK && now > _nextIdleCheck)
        {
            _nextIdleCheck = now + 6f;
            if (isGrounded && Random.value < 0.25f) _idleUntil = now + Random.Range(1f, 2.5f);
        }
        if (now < _idleUntil) { _navDir = 0; return; }
        if (now < _hesitateUntil) { _navDir = 0; return; }

        // wall-jump chimney in progress
        if (_climb != null) { ClimbUpdate(feet, now); return; }

        // right after takeoff the ground check still overlaps for a frame or two — don't drop the plan
        bool justJumped = _flight != null && (jumpQueued || rb.linearVelocity.y > 1f);
        if (isGrounded && !justJumped)
        {
            if (BotSim.Active && _flight != null && feet.y < _flight.to.y - 1.5f)
                Debug.Log($"[Miss] {name} {persona} k{_flight.kind} from {_flight.from.x0:F1}..{_flight.from.x1:F1}@{_flight.from.y:F2} tx={_flight.takeoffX:F1} to {_flight.to.x0:F1}..{_flight.to.x1:F1}@{_flight.to.y:F2} landed ({feet.x:F1},{feet.y:F2}) skipAir={_skipAirJump} jit={_takeoffJitter:F2}");
            _flight = null; _airJumpUsed = false;
            var s = g.SurfaceAt(feet);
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
                MaybeFunJump(now);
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
                _climb = e; _climbDir = -e.dir; _climbT = now; _climbWallT = 0f;
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);   // hop in, head for the far side first
                return;
            }
            // noobs sometimes run the wrong way for a moment and turn back
            if (persona == Persona.Noob && now > _wrongWayUntil + 8f && Random.value < 0.002f) _wrongWayUntil = now + Random.Range(0.6f, 1.2f);
            if (now < _wrongWayUntil) { _navDir = -e.dir; return; }

            if (now < _lookBackUntil) { _navDir = -e.dir; return; }
            // people hop on flat ground for no reason
            if (e.kind == 0 || Mathf.Abs(e.takeoffX - feet.x) > 3f) MaybeFunJump(now);
            float tx = e.takeoffX + _takeoffJitter;
            // never aim the takeoff past the ledge: a jump queued in mid-air is a fall
            if (e.kind != 0) tx = Mathf.Clamp(tx, e.from.x0 + 0.3f, e.from.x1 - 0.3f);
            float d = tx - feet.x;
            // U72: never park inside a saw's sweep (e.g. waiting for a piston right under a saw arm): a blade comes by
            // within 0.6 s of beat time → move on, or step back if forward runs into it
            if (!jumpQueued && MovingHazard.All.Count > 0 && StayHit(feet))
            { _navDir = PathHit(e.dir, feet) && !PathHit(-e.dir, feet) ? -e.dir : e.dir; return; }
            // U72: a blink plank as the target → only go when it will be solid at the landing (and a bit after)
            if (!jumpQueued && Mathf.Abs(d) < 0.9f && HazardWaitOk(now) && BlinkPlatform.All.Count > 0 && e.to != null)
            {
                var bl = BlinkPlatform.Of(e.to.col);
                if (bl != null && !bl.SafeLanding(e.kind == 0 ? 0.35f : Mathf.Max(0.2f, e.time))) { HazardWait(now); _navDir = 0; return; }
            }
            if (e.kind == 0)
            {
                _navDir = e.dir;            // walk / run off the edge
                if (Mathf.Abs(d) < 0.6f) { _flight = e; }
            }
            else if (Mathf.Abs(d) > 0.25f) _navDir = d > 0 ? 1 : -1;   // run to the takeoff spot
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
                    { _navDir = 0; return; }
                }
                // M12: windmill arms sweeping through the jump path → wait for the gap
                if (!jumpQueued && Windmill.All.Count > 0 && !Windmill.Inside(feet + Vector2.up * 0.7f))
                {
                    float topY = Mathf.Max(e.from.y, e.to.y);
                    var mid = new Vector2((feet.x + e.landX) * 0.5f, topY + 1.2f);
                    if (Windmill.Danger(mid, 1.1f, 0.45f) || Windmill.Danger(new Vector2(feet.x + e.dir * 0.8f, feet.y + 0.9f), 0.9f, 0.3f))
                    { _navDir = 0; return; }
                }
                // M13: a piston about to punch through the jump path / the landing → wait for the beat
                if (!jumpQueued && Pusher.All.Count > 0 && !Pusher.Inside(feet + Vector2.up * 0.7f))
                {
                    float topY = Mathf.Max(e.from.y, e.to.y);
                    var mid = new Vector2((feet.x + e.landX) * 0.5f, topY + 1.0f);
                    if (Pusher.Danger(mid, 0.8f, 0.45f) || Pusher.Danger(new Vector2(e.landX, e.to.y + 0.7f), 0.7f, 0.6f))
                    { _navDir = 0; return; }
                }
                // M15c: a crusher / saw arm / saw rail about to sweep the jump path or the landing → wait for the gap
                if (!jumpQueued && MovingHazard.All.Count > 0 && !MovingHazard.AnyInside(feet + Vector2.up * 0.7f) && HazardWaitOk(now))
                {
                    float topY = Mathf.Max(e.from.y, e.to.y);
                    var mid = new Vector2((feet.x + e.landX) * 0.5f, topY + 1.0f);
                    if (MovingHazard.AnyCoarseDanger(mid, 0.9f, 0.55f) || MovingHazard.AnyCoarseDanger(new Vector2(e.landX, e.to.y + 0.7f), 0.8f, 0.75f)
                        || ArcHit(e, feet))   // U72: saws checked along the real flight, at the beat time I'd be at each point
                    { HazardWait(now); _navDir = 0; return; }
                }
                if (!jumpQueued && jumpCooldown <= 0f)
                {
                    bool botch = mistakeChance > 0f && Random.value < mistakeChance * 0.5f;
                    float j = persona == Persona.Pro ? 0.12f : 0.35f;   // nobody jumps from the exact same pixel
                    _takeoffJitter = botch ? Random.Range(-0.9f, 0.6f) * e.dir : Random.Range(-j, j * 0.5f) * e.dir;
                    _skipAirJump = Random.value < mistakeChance * 0.4f;
                    jumpQueued = true; jumpQueueTimer = persona == Persona.Noob ? 0.05f : 0f;   // jump ON the spot, not after running past it
                    _flight = e;
                }
                _navDir = e.dir;
            }
            // M12: don't run into a windmill arm that's about to sweep the path ahead
            if (!jumpQueued && _navDir != 0 && Windmill.All.Count > 0 && !Windmill.Inside(feet + Vector2.up * 0.7f) && Windmill.Danger(new Vector2(feet.x + _navDir * 1.0f, feet.y + 0.7f), 0.8f, 0.3f))
            { _navDir = 0; return; }
            // M13: don't run into a piston's stroke right before it punches (the head needs ~0.45 s of clear passage)
            if (!jumpQueued && _navDir != 0 && Pusher.All.Count > 0 && !Pusher.Inside(feet + Vector2.up * 0.7f)
                && Pusher.Danger(new Vector2(feet.x + _navDir * 1.1f, feet.y + 0.7f), 0.6f, 0.5f))
            { _navDir = 0; return; }
            // U72: don't step onto a barrier boom that will snap while I'm on it (it flings riders onto the spikes)
            if (!jumpQueued && _navDir != 0 && BarrierBoom.All.Count > 0 && HazardWaitOk(now) && BarrierBoom.WillSnapOn(feet, _navDir, speed))
            { HazardWait(now); _navDir = 0; return; }
            // M15c: don't walk under a crusher / into a saw that's about to come through
            if (!jumpQueued && _navDir != 0 && MovingHazard.All.Count > 0 && !MovingHazard.AnyInside(feet + Vector2.up * 0.7f) && HazardWaitOk(now)
                && (MovingHazard.AnyCoarseDanger(new Vector2(feet.x + _navDir * 1.2f, feet.y + 0.7f), 0.7f, 0.6f) || WalkHit(_navDir, feet)))
            { HazardWait(now); _navDir = 0; return; }
            if (!jumpQueued) { MaybeDash(e); MaybeJostle(e); }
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
                bool need = _flight.kind == 2 || (feet.y < _flight.to.y + 0.2f && rb.linearVelocity.y < 0f);
                if (need && !_airJumpUsed && !_skipAirJump && jumpsRemaining > 0 && rb.linearVelocity.y < 1.5f && !jumpQueued && !isGrounded)
                {   // planned double jump fires exactly when the model said (same rule as NavGraph.Flight)
                    rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce * 0.88f);
                    jumpsRemaining--; _airJumpUsed = true; jumpCooldown = 0.2f;
                }
            }
            else _navDir = g.finishX >= feet.x ? 1 : -1;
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
    float _jostleCd;
    void MaybeJostle(NavGraph.Edge e)
    {
        if (BotSim.Active || persona == Persona.AFK) return;
        _jostleCd -= Time.deltaTime;
        if (isDashing || dashCooldownTimer > 0 || !isGrounded || jumpCooldown > 0 || _jostleCd > 0f) return;
        if (_body == null) _body = GetComponent<RacerBody>();
        RacerBody target = null;
        foreach (var rb in RacerBody.All)
            if (rb != null && rb.IsHuman) { target = rb; break; }
        if (target == null) return;
        Vector2 d = target.transform.position - transform.position;
        int dir = _navDir != 0 ? _navDir : (d.x >= 0 ? 1 : -1);
        if (Mathf.Abs(d.y) > 0.5f || d.x * dir < 1.0f || d.x * dir > 2.4f) return;
        bool revenge = _body != null && Time.time - _body.BonkedAt < 1.2f;
        bool ledge = e != null && Mathf.Abs(e.takeoffX - target.transform.position.x) < 3f;
        float chance = persona == Persona.Pro || persona == Persona.Speedy ? 0.35f : persona == Persona.Normal ? 0.15f : 0.08f;
        if (ledge) chance = Mathf.Max(chance, 0.6f);
        if (revenge) chance = Mathf.Max(chance, 0.4f);
        _jostleCd = Random.value < chance ? 6f : 1.5f;   // decide again in a bit either way
        if (_jostleCd >= 6f) StartCoroutine(DoDash());
    }

    void MaybeDash(NavGraph.Edge e)
    {
        if (persona == Persona.AFK || persona == Persona.Noob) return;
        if (!isDashing && dashCooldownTimer <= 0 && isGrounded && jumpCooldown <= 0 && _navDir != 0)
        {
            float room = Mathf.Abs(e.takeoffX - transform.position.x);
            if (room > 9f) StartCoroutine(DoDash());   // never dash into a takeoff spot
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
        jumpForce      = 14f;     // same jump as player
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

    void Update()
    {
        if (!canMove) return;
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
        if (!wasGrounded && isGrounded) jumpsRemaining = 2;

        jumpCooldown      -= Time.deltaTime;
        dashCooldownTimer -= Time.deltaTime;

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
            if (safeAhead) StartCoroutine(DoDash());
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
        if (!jumpQueued && jumpCooldown <= 0 && !isGrounded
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

    void ExecuteQueuedJump()
    {
        if (jumpQueued)
        {
            jumpQueueTimer -= Time.deltaTime;
            if (jumpQueueTimer <= 0)
            {
                jumpQueued = false;
                if (_flight == null && isGrounded && MovingHazard.All.Count > 0 && HopHitsSaw()) return;   // U72: no fun/rage hop into a saw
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
    void StuckCheck()
    {
        // diagnostics: report a bot that hasn't progressed in 3 s
        if ((BotSim.Active || UrlBotLog) && NavActive && Time.time > _dbgT)
        {
            if (_dbgT > 0f && Vector3.Distance(transform.position, _dbgPos) < 1f && _raceT > _startDelay + 3f && Time.time > _idleUntil + 3f)
            {
                var g = NavGraph.Current; var col = GetComponent<Collider2D>();
                Vector2 feet = col != null ? new Vector2(col.bounds.center.x, col.bounds.min.y) : (Vector2)transform.position;
                var s = g.SurfaceAt(feet);
                Debug.Log($"[BotStuck] {name} {persona} pos=({feet.x:F1},{feet.y:F2}) grounded={isGrounded} surf={(s != null ? $"{s.x0:F1}..{s.x1:F1}@{s.y:F2} cost={s.cost:F0}" : "none")} edge={(s != null && s.best != null ? $"k{s.best.kind} tx={s.best.takeoffX:F1} d{s.best.dir} -> {s.best.to.x0:F1}..{s.best.to.x1:F1}@{s.best.to.y:F2}" : "-")} navDir={_navDir} vy={rb.linearVelocity.y:F1}");
            }
            _dbgT = Time.time + 3f; _dbgPos = transform.position;
        }

        // hard reset: no real progress for 8 s (wedged, looping a jump, lost) → go back to the
        // last checkpoint like a player hitting "respawn". Not for AFK zone-outs.
        if (NavActive && _climb == null && _raceT > _startDelay + 4f && Time.time > _idleUntil + 2f)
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
                if (moved < 0.4f && canMove) // barely moved — stuck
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
        float dashVel = Mathf.Min(speed * 2.2f, maxVelocity) * (NavActive && _navDir < 0 ? -1f : 1f);
        rb.linearVelocity = new Vector2(dashVel, rb.linearVelocity.y);
        if (_body == null) _body = GetComponent<RacerBody>();
        if (_body != null) _body.IntentVx = dashVel;

        sr.color = new Color(
            Mathf.Min(baseColor.r + 0.4f, 1f),
            Mathf.Min(baseColor.g + 0.4f, 1f),
            Mathf.Min(baseColor.b + 0.4f, 1f));

        yield return new WaitForSeconds(0.18f);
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
            if (_body == null) _body = GetComponent<RacerBody>();
            if (_body != null) _body.IntentVx = runVx;
            rb.linearVelocity = new Vector2(runVx + (_body != null ? _body.ExtVx : 0f), rb.linearVelocity.y);
        }

        float vx = Mathf.Clamp(rb.linearVelocity.x, -maxVelocity, maxVelocity);
        float vy = Mathf.Clamp(rb.linearVelocity.y, MAX_FALL, MAX_RISE);
        rb.linearVelocity = new Vector2(vx, vy);
    }
}
