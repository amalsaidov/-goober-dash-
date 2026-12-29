using UnityEngine;

/// Real bodies between the human and the bots: they collide (you can't run through anyone),
/// and whoever presses into someone transfers that push — run into a bot to shove it,
/// dash into it to knock it away (off a ledge, if you're mean). Landing on a head bounces you.
/// Bots don't collide with each other (they'd jam the same takeoff spots).
[RequireComponent(typeof(Rigidbody2D))]
public class RacerBody : MonoBehaviour
{
    public const int BotLayer = 10;           // "Bots" in TagManager
    /// What this racer's own controller wants to move at this tick (set by PlayerController / AIPlayer).
    [System.NonSerialized] public float IntentVx;
    /// Shove received from others; controllers add it to their velocity. Decays fast.
    [System.NonSerialized] public float ExtVx;
    /// T9 «Сбрось!»: launched by a hit until this time — the launch decays slowly and can't be fought off
    [System.NonSerialized] public float KnockUntil = -9f;
    /// combat slice 1: hit from behind → own input ×0.5 until this time (RacerAttack)
    [System.NonSerialized] public float StumbleUntil = -9f;
    /// KRIS 18:4x heads variant B: stomped — ducks, input ×0.7 until this time
    [System.NonSerialized] public float DuckUntil = -9f;
    /// plan #14 REN «Second Wind»: my dash shoves are ×1.25 until this time
    [System.NonSerialized] public float ShoveBoostUntil = -9f;
    Collider2D _col;
    public Collider2D Col => _col != null ? _col : (_col = GetComponent<Collider2D>());
    /// KRIS 12-29 20:5x ONLINE: the body box for hit tests. A network puppet has its physics off (collider bounds are not kept
    /// up to date) — its box is rebuilt from the transform and the collider's own size
    Vector3 _hbOff, _hbSize; bool _hbHave;
    public Bounds HB
    {
        get
        {
            var c = Col;
            if (c != null && c.enabled && Rb.simulated) { var b = c.bounds; if (b.size.x > 0.01f) { _hbOff = b.center - transform.position; _hbSize = b.size; _hbHave = true; return b; } }
            if (!_hbHave)
            {
                Vector2 sz = new Vector2(0.6f, 1.38f), off = Vector2.zero;
                if (c is CapsuleCollider2D cc) { sz = cc.size; off = cc.offset; } else if (c is BoxCollider2D bc) { sz = bc.size; off = bc.offset; }
                var ls = transform.lossyScale;
                _hbSize = new Vector3(Mathf.Abs(sz.x * ls.x), Mathf.Abs(sz.y * ls.y), 0f); _hbOff = new Vector3(off.x * ls.x, off.y * ls.y, 0f); _hbHave = true;
            }
            return new Bounds(transform.position + _hbOff, _hbSize);
        }
    }
    /// ONLINE: this body is another PLAYER's runner on my screen (a friend), not a bot
    [System.NonSerialized] public bool NetHuman;

    Rigidbody2D _rb; bool _human; float _stompCd, _bumpCd, _bonkCd;
    PlayerController _pc; AIPlayer _ai; CharacterRunner _cr; RacerBuffs _buffs;
    public static readonly System.Collections.Generic.List<RacerBody> All = new System.Collections.Generic.List<RacerBody>();
    /// race stats for the results screen: the human's dash hits given / taken
    public static int Bonks, Bonked;
    public bool IsHuman => _human;
    public Rigidbody2D Rb => _rb != null ? _rb : (_rb = GetComponent<Rigidbody2D>());
    public bool Dashing => (_pc != null && _pc.isActiveAndEnabled && _pc.IsDashing) || (_ai != null && _ai.isActiveAndEnabled && _ai.IsDashing);
    public float BonkedAt = -9f;   // when I was last bonked (bots: revenge window)
    /// ANIM1: last time I pressed into another racer on the ground (CharacterRunner plays the push frames for 0.1 s after)
    [System.NonSerialized] public float PushT = -9f;
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }
    static bool _matrixSet;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        if (!_logInit) { _logInit = true; var u = Application.absoluteURL ?? ""; _log = u.Contains("dashlog=1") || u.Contains("atklog=1"); _hopFix = !u.Contains("hopfix=0"); }
        _pc = GetComponent<PlayerController>(); _ai = GetComponent<AIPlayer>(); _cr = GetComponent<CharacterRunner>(); _buffs = GetComponent<RacerBuffs>();
        var rp = GetComponent<RacePlayer>(); _human = rp != null && rp.isHuman;
        if (GetComponent<RacerAttack>() == null) gameObject.AddComponent<RacerAttack>();   // combat slice 1 (KRIS 16:5x)
        if (GetComponent<RacerSkill>() == null) gameObject.AddComponent<RacerSkill>();     // plan #14 hero superpowers
        int pl = LayerMask.NameToLayer("Player");
        if (!_human) gameObject.layer = BotLayer;
        if (!_matrixSet && pl >= 0)
        {
            _matrixSet = true;
            Physics2D.IgnoreLayerCollision(BotLayer, BotLayer, true);
            // review aid ?solo=1: the human passes through bots (clean trajectory logs without shoves)
            // KRIS 18:4x heads variant C (?heads=c): no standing on racers at all — the human and the bots don't collide,
            // bodies interact only through the contact push (ContactPass), attacks and dash shoves (DashOverlapPass)
            Physics2D.IgnoreLayerCollision(pl, BotLayer, (Application.absoluteURL ?? "").Contains("solo=1") || Heads == 'c');
            Physics2D.IgnoreLayerCollision(BotLayer, LayerMask.NameToLayer("Ground"), false);
        }
    }

    RacerBody _passOf; float _passUntil;
    /// P5: ignore the body contact with this (idle human) for ≥ 0.4 s, restored in FixedUpdate when we no longer overlap
    public void PassThrough(RacerBody human)
    {
        if (Col == null || human.Col == null) return;
        if (_passOf != null && _passOf != human) Physics2D.IgnoreCollision(Col, _passOf.Col, false);
        Physics2D.IgnoreCollision(Col, human.Col, true); _passOf = human; _passUntil = Time.time + 0.4f;
    }
    void PassTick()
    {
        if (_passOf == null || Time.time < _passUntil) return;
        if (_passOf.Col == null || Col == null) { _passOf = null; return; }
        if (Col.Distance(_passOf.Col).isOverlapped) { _passUntil = Time.time + 0.1f; return; }   // re-enabling while overlapped = solver pop
        Physics2D.IgnoreCollision(Col, _passOf.Col, false); _passOf = null;
    }

    bool _dashShove;
    float _vyPre, _slideMaxVy; static bool _hopFix = true; public static int PopFixes, SlideHops;
    void FixedUpdate()
    {
        float vyNow = _rb.linearVelocity.y;
        if (_slide && _log && vyNow > 0.6f && _vyPre < 0.6f && Time.time - _slideT0 < 0.6f) { SlideHops++; Debug.Log($"[ShoveLog] HOP {name} vy={vyNow:F1} pre={_vyPre:F1} act={(_ai != null ? _ai.Act : "human")}"); }
        _vyPre = vyNow; PassTick();
        // ORCH 23:5x (2): next to a press a bot never collides with the human (the box solve nudged a player standing in a
        // pocket ~0.5 u into the press column); they pass through each other there
        if (!_human && _passOf == null && KillBlock.Live.Count > 0 && InPocket)
            foreach (var o in All)
                if (o != null && o._human && o.isActiveAndEnabled && Mathf.Abs(o._rb.position.x - _rb.position.x) < 1.6f && Mathf.Abs(o._rb.position.y - _rb.position.y) < 1.4f) { PassThrough(o); break; }
        int step = Mathf.RoundToInt(Time.fixedTime / Mathf.Max(0.001f, Time.fixedDeltaTime));
        if (step != _cpStep) { _cpStep = step; ContactPass(); if (Heads == 'c') DashOverlapPass(); if (NetRace.Live) NetContactPass(); }   // once per physics step for all racers
        _stompCd -= Time.fixedDeltaTime; _bumpCd -= Time.fixedDeltaTime; _bonkCd -= Time.fixedDeltaTime;
        // review-2 #5: a dash hit is a short sharp shove (capped 12, exp decay tau 0.18 s ≈ gone in 0.4 s), not 2 s of forced sliding
        if (Time.time < KnockUntil) { ExtVx = Mathf.MoveTowards(ExtVx, 0f, 5f * Time.fixedDeltaTime); _dashShove = false; _slide = false; }
        // KRIS 12-27 21:1x: a dash shove / attack shove TRANSFERS MOMENTUM — the victim slides by inertia (low friction,
        // smooth exponential decay τ 0.42 s ≈ 0.9 s of drift, 5–6 u), no hop / no knock-up; in the air he keeps his vy
        else if (_slide && _tau == CP_TAU && InPocket) { ExtVx = 0f; _slide = false; _tau = SLIDE_TAU; }   // ORCH 23:5x (2): a crowd nudge never carries anyone into a press
        else if (_slide) { ExtVx *= Mathf.Exp(-Time.fixedDeltaTime / _tau); _slideDx += ExtVx * Time.fixedDeltaTime; if (Mathf.Abs(ExtVx) < 0.3f) { ExtVx = 0f; _slide = false; _tau = SLIDE_TAU; if (_log) Debug.Log($"[ShoveLog] {name} slide end extDx={_slideDx:F2} t={Time.time - _slideT0:F2} vy={_rb.linearVelocity.y:F1}"); } else if (_human || OnCamera()) SlideDust(); }
        else if (_dashShove) { ExtVx *= Mathf.Exp(-Time.fixedDeltaTime / 0.18f); if (Mathf.Abs(ExtVx) < 0.3f) { ExtVx = 0f; _dashShove = false; } }
        else ExtVx = Mathf.MoveTowards(ExtVx, 0f, 14f * Time.fixedDeltaTime);   // slower decay = the shoved one keeps sliding (Kris: more push inertia)
        // Bots don't physically collide with each other, so they used to run as one blob and take off from the
        // same pixel → a pile of overlapping bodies in the air (Kris 2026-12-22 screenshot). While on the ground,
        // overlapping bots ease apart a little so they jump at different moments. Small + ground-only: routes stay valid.
        // playtest 12-28 P2: not while I'm sliding from a shove (the pack's separation nudges ate 1-3 u of the flight)
        if (!_human && !_slide && Mathf.Abs(_rb.linearVelocity.y) < 0.05f)
        {
            Vector2 me = _rb.position; float lim = Mathf.Max(SLIDE_MAX, Mathf.Abs(ExtVx));   // a weapon slide (up to 24) is not cut back to 15
            int pocket = -1;
            foreach (var o in All)
            {
                if (o == this || o._human) continue;
                Vector2 d = me - o._rb.position;
                if (Mathf.Abs(d.y) > 0.8f || Mathf.Abs(d.x) > 0.7f) continue;
                if (pocket < 0) pocket = InPocket ? 1 : 0;
                if (pocket == 1) break;   // ORCH 23:5x (2): no blob separation in a press pocket
                float side = Mathf.Abs(d.x) > 0.02f ? Mathf.Sign(d.x) : (GetInstanceID() > o.GetInstanceID() ? 1f : -1f);
                ExtVx += side * 1.4f * (1f - Mathf.Abs(d.x) / 0.7f) * Time.fixedDeltaTime * 10f;
            }
            ExtVx = Mathf.Clamp(ExtVx, -lim, lim);
        }
    }

    void OnCollisionStay2D(Collision2D c) => Touch(c);
    void OnCollisionEnter2D(Collision2D c) => Touch(c);

    // ── KRIS 12-28 18:4x HEADS: what happens when a racer lands on another one (?heads=a|b|c; default = the old slide-off) ──
    //   A soft floor: the human runs across a crowd's heads like ground (no snag, normal jump), slides off after 0.4 s idle
    //   B stomp-bounce: landing on a head bounces you up-forward (60 % jump, full if jump held, speed +10 %), the stomped one ducks
    //   C pass-through: the human and the bots never collide (see Awake); contact push / attacks / dash shoves only
    static char _heads;
    public static char Heads
    {
        get
        {
            if (_heads == 0) { var u = Application.absoluteURL ?? ""; int i = u.IndexOf("heads="); _heads = i >= 0 && i + 6 < u.Length && "0abc".IndexOf(u[i + 6]) >= 0 ? u[i + 6] : u.Contains("stomp=walk") ? 'a' : 'b'; StompOld = u.Contains("stomp=old"); }   // KRIS 21:0x: B (stomp-bounce) is the default; ?heads=0 = old slide-off
            return _heads;
        }
    }
    public static int Stomps;
    /// KRIS 12-30 01:55 «когда прыгаешь по головам, ты станишь персонажа ниже — это хуйня»: landing on a head no longer ducks /
    /// slows / hurt-poses the lower racer. The upper one gets a soft automatic hop (45 % of a jump; a held jump = a full one) and
    /// keeps his horizontal speed; the lower one only a dust puff. ?stomp=old = the 12-28 rule (60 % bounce, +10 % speed, lower
    /// one ducks, input x0.7 for 0.25 s, hurt pose), ?stomp=walk = no bounce at all, you can run across heads (heads variant A).
    public static bool StompOld;
    /// A: the racer whose head my feet stand on (null = none)
    public RacerBody HeadUnder()
    {
        if (Col == null) return null;
        Bounds me = Col.bounds;
        RacerBody best = null; float bo = 0.12f;
        foreach (var o in All)
        {
            if (o == null || o == this || !o.isActiveAndEnabled || o.Col == null || !o.Col.enabled || GhostFly.IsPhys(o)) continue;
            Bounds b = o.Col.bounds;
            float gap = me.min.y - b.max.y;
            if (gap < -0.12f || gap > 0.1f) continue;
            float ov = Mathf.Min(me.max.x, b.max.x) - Mathf.Max(me.min.x, b.min.x);
            if (ov > bo) { bo = ov; best = o; }
        }
        return best;
    }
    float _headIdle; int _headSlide;
    /// A: the end of the head row nearer to me (-1 left / +1 right) — a row = racers whose heads touch at about my height
    int NearerRowEnd(RacerBody under)
    {
        float top = under.Col.bounds.max.y, l = under.Col.bounds.min.x, r = under.Col.bounds.max.x;
        for (int pass = 0; pass < 3; pass++)
            foreach (var o in All)
            {
                if (o == null || o == this || o.Col == null) continue;
                Bounds b = o.Col.bounds; if (Mathf.Abs(b.max.y - top) > 0.3f) continue;
                if (b.max.x >= l - 0.15f && b.min.x < l) l = b.min.x;
                if (b.min.x <= r + 0.15f && b.max.x > r) r = b.max.x;
            }
        float x = _rb.position.x;
        return x - l <= r - x ? -1 : 1;
    }
    /// A: called by PlayerController every physics step while the human is on heads — step-up assist + the 0.4 s idle slide
    public void HeadsAFixed(RacerBody under, float moveInput)
    {
        Bounds me = Col.bounds;
        float vx = _rb.linearVelocity.x;
        if (Mathf.Abs(vx) > 1f)
        {
            // a smooth surface: a head a little higher just ahead lifts me onto it instead of catching my box's corner
            int dir = vx > 0 ? 1 : -1; float lift = 0f;
            foreach (var o in All)
            {
                if (o == null || o == this || o.Col == null || !o.Col.enabled) continue;
                Bounds b = o.Col.bounds;
                float edge = dir > 0 ? b.min.x - me.max.x : me.min.x - b.max.x;
                if (edge < -0.3f || edge > 0.2f) continue;
                float up = b.max.y - me.min.y;
                if (up > 0.02f && up < 0.6f) lift = Mathf.Max(lift, up);
            }
            if (lift > 0f) { _rb.position += new Vector2(0f, lift + 0.01f); if (_rb.linearVelocity.y < 0f) _rb.linearVelocity = new Vector2(vx, 0f); }
        }
        // never stuck on top: idle on heads for 0.4 s → slide off toward the nearer end of the row
        if (Mathf.Abs(moveInput) > 0.1f) { _headIdle = 0f; _headSlide = 0; return; }
        _headIdle += Time.fixedDeltaTime;
        if (_headIdle < 0.4f) return;
        if (_headSlide == 0) _headSlide = NearerRowEnd(under);
        ExtVx = _headSlide * 6f;
    }
    public void HeadsAOff() { _headIdle = 0f; _headSlide = 0; }

    /// B: I landed on `under`'s head
    void Stomp(RacerBody under)
    {
        if (_stompCd > 0f) return;
        _stompCd = 0.3f;
        float jf = _pc != null ? _pc.jumpForce : 16f;
        bool full = _pc != null && _pc.JumpHeldOrBuffered;
        float vx = _rb.linearVelocity.x;
        _rb.linearVelocity = new Vector2(vx, jf * (full ? 1f : StompOld ? 0.6f : 0.45f));
        if (StompOld)
        {
            if (Mathf.Abs(vx) > 0.5f) { if (_pc != null) _pc.BoostCarry(vx * 1.1f); else ExtVx = vx * 0.1f; }
            under.DuckUntil = Time.time + 0.25f;
            var ucr = under.GetComponent<CharacterRunner>(); if (ucr != null) ucr.Hurt(0.2f);
        }
        else if (Mathf.Abs(vx) > 0.5f && _pc != null) _pc.BoostCarry(vx);   // keep the speed I came with, no bonus
        Stomps++;
        if (_human || under._human || (under.NetHuman && OnCamera()))
        {
            Sfx.PlayPitched("bonk", 0.4f, 1.6f, 0.03f, 0.06f);
            DashFx.DjPuff(new Vector2(_rb.position.x, under.HB.max.y), 6);
        }
        if (_log || _cpLog) Debug.Log($"[Heads] STOMP {name} on {under.name} vy={_rb.linearVelocity.y:F1} full={full}");
    }

    /// C: no collisions between the human and the bots → dash shoves are resolved from overlaps here
    static void DashOverlapPass()
    {
        foreach (var h in All)
        {
            if (h == null || !h._human || h.Col == null) continue;
            Bounds hb = h.Col.bounds;
            foreach (var o in All)
            {
                if (o == null || o == h || o._human || o.Col == null || !o.isActiveAndEnabled) continue;
                if (!h.Dashing && !o.Dashing) continue;
                Bounds ob = o.Col.bounds;
                if (!hb.Intersects(ob) || Mathf.Abs(hb.center.y - ob.center.y) > 0.45f) continue;
                o.TouchWith(h); h.TouchWith(o);
            }
        }
    }

    void Touch(Collision2D c)
    {
        var other = c.rigidbody != null ? c.rigidbody.GetComponent<RacerBody>() : null;
        if (other == null) return;
        TouchWith(other);
    }
    void TouchWith(RacerBody other)
    {
        if (Time.time < KnockUntil) return;   // T9: mid-launch nobody's walk cancels the flight
        Vector2 d = (Vector2)transform.position - (Vector2)other.transform.position;
        // KRIS 12-28 03:5x: a body hit must not HOP me. The box-vs-box contact solve of a 26 u/s dasher (or of a shove
        // slide into a racer) could hand a grounded victim a small upward velocity → I was on the ground before this step
        // and now rise slower than any real jump (≥ 13.8) → that's the collision's pop: cancel it.
        if (_hopFix && Mathf.Abs(d.y) <= 0.45f && Mathf.Abs(_vyPre) < 0.6f && (other.Dashing || Dashing || _slide || other._slide))
        {
            float vy = _rb.linearVelocity.y;
            if (vy > 0.6f && vy < 9f) { if (_log) Debug.Log($"[ShoveLog] POPFIX {name} vy={vy:F1}"); _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, 0f); PopFixes++; }
        }
        // Kris 2026-12-19: racers stuck to each other in the air / rode on heads. Now whoever is on top
        // slides off sideways and keeps falling; the one below is untouched.
        if (d.y > 0.45f)
        {
            if (Heads == 'a' && _human) { if (_rb.linearVelocity.y > 0f && _rb.linearVelocity.y < 2f) _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, 0f); return; }   // soft floor: no side push
            if (Heads == 'b' && _vyPre <= 0.5f && Time.time - RacerAttack.RaceStartT > 1.2f && !RaceManager.PreStart && !RaceManager.FeetLocked && !RaceManager.InHub) { Stomp(other); return; }   // no bouncing on the start line / in the hub
            float side = Mathf.Abs(d.x) > 0.05f ? Mathf.Sign(d.x) : (GetInstanceID() & 1) == 0 ? 1f : -1f;
            ExtVx = side * 6f;
            if (_rb.linearVelocity.y > 0f && _rb.linearVelocity.y < 2f) _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, 0f);
            return;
        }
        if (d.y < -0.45f) return;
        float dir = Mathf.Sign(d.x);              // +1: I'm to the right of them
        bool dash = other.Dashing && !KnockOff.Active;   // T9: in «Сбрось!» KnockOff owns dash hits (bots never touch each other)   // explicit dash flag (a boosted run at >12 u/s used to count as a dash hit)
        // they press into me → I get shoved along (by inertia: a walk pushes, a dash throws)
        if (Mathf.Sign(other.IntentVx) == dir && Mathf.Abs(other.IntentVx) > 0.5f)
        {
            if (dash && _bonkCd <= 0f && TryShieldBounce(other)) return;
            if (dash && Dashing && Mathf.Sign(IntentVx) == -dir)
            {
                // KRIS 19:0x P1 exception: both dash INTO each other → neutral, both bounce back ≈2 u and the dashes end
                if (_bonkCd <= 0f) { _tau = other._tau = SLIDE_TAU; ExtVx = dir * MUTUAL_V; _slide = true; _dashShove = false; other.ExtVx = -dir * MUTUAL_V; other._slide = true; other._dashShove = false; other._bonkCd = 0.5f; EndMyDash(); other.EndMyDash(); Bonk(other); _slideDx = other._slideDx = 0f; _slideT0 = other._slideT0 = Time.time; if (_log) Debug.Log($"[ShoveLog] MUTUAL {other.name} <-> {name}"); }
                return;
            }
            if (dash)
            {
                // KRIS 19:0x P1 + 21:1x: the dash speed goes INTO the victim — he slides away 4.5–6 u, no pop
                float wm = Time.time < other.ShoveBoostUntil ? 1.25f : 1f;   // #14 REN second wind
                var msk = GetComponent<RacerSkill>(); if (msk != null && msk.Anchored) wm *= 0.3f;   // #14 GORO anchored
                if (msk != null) wm *= msk.FragileMul;                                          // #14 YUKI fragile mid-sprint
                float imp = Mathf.Clamp(Mathf.Abs(other.IntentVx) * 0.62f * wm, Mathf.Min(SLIDE_MIN, SLIDE_MIN * wm), SLIDE_MAX * Mathf.Max(1f, wm));
                // KRIS 12-28 03:5x: the shove ADDS momentum — my own run along the push direction combines with the impulse
                // (running away from the dasher → I fly much further; running at him → they mostly cancel; standing → medium slide)
                float along = IntentVx * dir;
                float pm = along > 0f ? imp + along * 0.85f : imp + along;
                float push = dir * Mathf.Clamp(pm, 2f, SLIDE_MAX * 1.45f * Mathf.Max(1f, wm));
                // the human gets 1.2 s of guard after a bot's dash shove (a 32-bot start pack must not juggle him)
                if (_bonkCd <= 0f || (!_human && (Mathf.Abs(push) > Mathf.Abs(ExtVx) || Mathf.Sign(push) != Mathf.Sign(ExtVx))))
                {
                    bool fresh = _bonkCd <= 0f;
                    ExtVx = push; _slide = true; _tau = SLIDE_TAU; _dashShove = false; if (fresh) { _slideDx = 0f; _slideT0 = Time.time; _slideMaxVy = 0f; if (_log) Debug.Log($"[ShoveLog] DASH {other.name} -> {name} push={push:F1} along={along:F1} vy={_rb.linearVelocity.y:F1} vyPre={_vyPre:F1}"); }
                    if (fresh) { Bonk(other); if (_human && !other._human) _bonkCd = 1.2f; other.EndMyDash(); SlideDust(true); HitFx(dir); }   // the attacker spends its speed on me
                }
            }
            else if (_human && !other._human && Mathf.Abs(IntentVx) < 0.5f && Mathf.Abs(_vyPre) < 0.6f && !Dashing)
            {
                // playtest 12-28 P5: a bot pack walking into a STANDING human carried him ~27 u off a ledge (walk push + box solve).
                // Now a walking bot slips through a grounded idle human (dash shoves / attacks still hit); collision returns once apart.
                other.PassThrough(this);
            }
            else
            {
                float push = other.IntentVx * 0.95f;
                if (InPocket) push = 0f;   // ORCH 23:5x (2): a walk never pushes anyone into a press
                if (push != 0f && Mathf.Abs(push) > Mathf.Abs(ExtVx) || Mathf.Sign(push) != Mathf.Sign(ExtVx)) { ExtVx = push; _dashShove = false; }
            }
        }
        // I press into them → they're heavy: I slow down while pushing (not while dashing)
        if (Mathf.Sign(IntentVx) == -dir && Mathf.Abs(IntentVx) > 0.5f && Mathf.Abs(IntentVx) <= 12f)
        {
            PushT = Time.time;
            float drag = -IntentVx * 0.45f;
            if (Mathf.Abs(drag) > Mathf.Abs(ExtVx) || Mathf.Sign(drag) != Mathf.Sign(ExtVx)) ExtVx = drag;
        }
    }

    public const float SLIDE_TAU = 0.58f, SLIDE_MIN = 12f, SLIDE_MAX = 15f, MUTUAL_V = 5.5f;
    bool _slide; float _dustT, _slideDx, _slideT0, _tau = SLIDE_TAU; static bool _log; static bool _logInit;

    // ── KRIS 12-28 15:5x BODY CONTACT INERTIA ──────────────────────────────────────────────────────────────────────
    // Plain running contact transfers momentum (no hit-stun, no attack anim, no damage): two racers in the same height
    // band touching / overlapping whose x-velocities close faster than 2 u/s → the slower one gets ~45 % of the closing
    // speed in the pusher's direction (short low-friction slide, τ 0.3 s, ≤ 6 u/s), the pusher loses ~25 %; head-on = both
    // are pushed back. Scaled by hero mass. Per-pair cooldown 0.35 s, per-receiver 0.5 s (a pack can't juggle anyone),
    // off for the first 3 s of a round, in the hub, online and during dashes / launches (those have their own shoves).
    public const float CP_MIN = 2f, CP_GAIN = 0.45f, CP_LOSE = 0.25f, CP_HEAD = 0.35f, CP_CAP = 6f, CP_TAU = 0.3f, CP_PAIR_CD = 0.35f, CP_RECV_CD = 0.5f;
    public static int ContactPushes;
    static int _cpStep = -1; static bool _cpOff, _cpLog, _cpUrl;
    static readonly System.Collections.Generic.Dictionary<long, float> _cpPair = new System.Collections.Generic.Dictionary<long, float>();
    float _cpRecvUntil = -9f, _mass = -1f; string _massSet; RacePlayer _rpc;
    float Mass
    {
        get
        {
            string s = _cr != null ? _cr.SetName : "hoodie";
            if (_mass > 0f && s == _massSet) return _mass;
            _massSet = s;
            _mass = s == "mechanic" ? 1.35f : s == "flowers" || s == "athlete" ? 0.8f : 1f;   // GORO heaviest, HANA / YUKI lightest
            return _mass;
        }
    }
    bool CpEligible(float now)
    {
        if (!isActiveAndEnabled || Col == null || !Col.enabled) return false;
        if (now < KnockUntil || Dashing) return false;
        if (_rpc == null) _rpc = GetComponent<RacePlayer>();
        if (_rpc != null && (_rpc.hasFinished || _rpc.InGrace)) return false;
        if (GhostFly.IsPhys(this)) return false;
        return true;
    }
    static bool ContactOn
    {
        get
        {
            if (!_cpUrl) { _cpUrl = true; var u = Application.absoluteURL ?? ""; _cpOff = u.Contains("contact=0"); _cpLog = u.Contains("cplog=1") || u.Contains("dashlog=1"); }
            var rm = RaceManager.Instance;
            return !_cpOff && rm != null && rm.IsRacing && !RaceManager.InHub && !RaceManager.PreStart && !RaceManager.FeetLocked
                && !NetRace.Live && !NetRoom.InRace && !KnockOff.Active && Time.time - RacerAttack.RaceStartT >= 3f;
        }
    }
    static void ContactPass()
    {
        if (!ContactOn) return;
        float now = Time.time;
        for (int i = 0; i < All.Count; i++)
        {
            var a = All[i]; if (a == null || !a.CpEligible(now)) continue;
            Bounds ba = a.Col.bounds;
            for (int j = i + 1; j < All.Count; j++)
            {
                var b = All[j]; if (b == null) continue;
                if (!a._human && !b._human && (Mathf.Abs(a._rb.linearVelocity.y) > 0.6f || Mathf.Abs(b._rb.linearVelocity.y) > 0.6f)) continue;   // bot↔bot only on the ground (jump arcs stay valid)
                Bounds bb = b.Col.bounds;
                float dx = bb.center.x - ba.center.x, dy = bb.center.y - ba.center.y;
                if (Mathf.Abs(dy) >= 1.2f || Mathf.Abs(dx) > ba.extents.x + bb.extents.x + 0.08f) continue;
                if (!b.CpEligible(now)) continue;
                float va = a.IntentVx + a.ExtVx, vb = b.IntentVx + b.ExtVx;
                float s = Mathf.Abs(dx) > 0.02f ? Mathf.Sign(dx) : Mathf.Sign(va - vb);   // +1: b is to the right of a
                if (s == 0f) continue;
                float ua = va * s, ub = vb * s, close = ua - ub;   // speeds along a→b
                if (close <= CP_MIN) continue;
                long key = a.GetInstanceID() < b.GetInstanceID() ? ((long)a.GetInstanceID() << 32) ^ (uint)b.GetInstanceID() : ((long)b.GetInstanceID() << 32) ^ (uint)a.GetInstanceID();
                if (_cpPair.TryGetValue(key, out float until) && now < until) continue;
                float ma = a.Mass, mb = b.Mass;
                if (ua > 0.5f && ub < -0.5f)
                {
                    // head-on: both lose speed and are pushed apart
                    if (now < a._cpRecvUntil && now < b._cpRecvUntil) continue;
                    _cpPair[key] = now + CP_PAIR_CD;
                    if (now >= b._cpRecvUntil && !b.InPocket) b.CpGive(s * Mathf.Min(CP_CAP, CP_HEAD * close * Mathf.Clamp(ma / mb, 0.6f, 1.6f)), now);
                    if (now >= a._cpRecvUntil && !a.InPocket) a.CpGive(-s * Mathf.Min(CP_CAP, CP_HEAD * close * Mathf.Clamp(mb / ma, 0.6f, 1.6f)), now);
                    if (_cpLog) Debug.Log($"[Contact] HEAD {a.name} <-> {b.name} close={close:F1} ext {a.ExtVx:F1}/{b.ExtVx:F1}");
                }
                else
                {
                    // one side closes faster (the other stands / is slower / runs the same way ahead): the faster one is the
                    // pusher P, the other R gains speed in P's direction (a nudge forward when both run the same way)
                    bool aP = ua >= -ub;
                    var P = aP ? a : b; var R = aP ? b : a; float dir = aP ? s : -s, mp = aP ? ma : mb, mr = aP ? mb : ma;
                    if (now < R._cpRecvUntil || R.InPocket) continue;   // ORCH 23:5x (2): no contact push next to a press
                    _cpPair[key] = now + CP_PAIR_CD;
                    R.CpGive(dir * Mathf.Min(CP_CAP, CP_GAIN * close * Mathf.Clamp(mp / mr, 0.6f, 1.6f)), now);
                    float lose = CP_LOSE * close * Mathf.Clamp(mr / mp, 0.6f, 1.6f);
                    if (P._slide) P.ExtVx -= dir * lose; else { float e = P.ExtVx - dir * lose; if (Mathf.Abs(e) > Mathf.Abs(P.ExtVx) || Mathf.Sign(e) != Mathf.Sign(P.ExtVx)) P.ExtVx = e; }
                    if (P._human) P.PushT = now;
                    ContactPushes++;
                    if (_cpLog) Debug.Log($"[Contact] {P.name} -> {R.name} close={close:F1} gain={R.ExtVx:F1} lose={lose:F1} m={mp:F2}/{mr:F2} t={now - RacerAttack.RaceStartT:F1}");
                }
            }
        }
        // the RING: running into a training dummy pushes it the same way (it has no collider: the racer runs through)
        if (TrainingDummy.All.Count > 0)
            foreach (var h in All)
            {
                if (h == null || !h._human || !h.CpEligible(now)) continue;
                Bounds hb = h.Col.bounds; float hv = h.IntentVx + h.ExtVx;
                foreach (var d in TrainingDummy.All)
                {
                    if (d == null || !d.isActiveAndEnabled) continue;
                    Bounds db = d.Body; float dx = db.center.x - hb.center.x;
                    if (Mathf.Abs(dx) > db.extents.x + hb.extents.x + 0.08f || hb.min.y > db.max.y || hb.max.y < db.min.y) continue;
                    float s = Mathf.Sign(dx), close = hv * s;
                    if (close <= CP_MIN) continue;
                    if (Time.time >= d.CpUntil) { d.BodyPush((int)s, Mathf.Min(CP_CAP, CP_GAIN * close * h.Mass)); ContactPushes++; if (_cpLog) Debug.Log($"[Contact] {h.name} -> dummy{d.variant} close={close:F1}"); }
                }
            }
        if (_cpPair.Count > 512) { var dead = new System.Collections.Generic.List<long>(); foreach (var kv in _cpPair) if (kv.Value < now) dead.Add(kv.Key); foreach (var k in dead) _cpPair.Remove(k); }
    }

    // ── ORCH 12-29 21:5x / KRIS 20:58 ONLINE BODY CONTACT ─────────────────────────────────────────────────────────────
    // A network puppet has its physics off, so two PLAYERS of a room (and a guest and the host's bots) never touched.
    // Same ownership rule as the attacks: every screen resolves contact only for the racers it OWNS, against the puppets.
    //   dash shove  — the dasher's screen decides (my dash runs into a puppet) → HIT kind 8 → the victim's owner slides him
    //   head stomp  — the faller's screen decides (I land on a puppet's head): I bounce here → HIT kind 9 → he ducks there
    //   walk push   — the pusher slows to 55 % at the touch and STOPS a third of a unit in (no running through a player); his state carries a
    //                 "pushing" bit; the pushed one's own screen sees that bit on the touching puppet and moves himself away
    //   run-in bump — the 45 % / 25 % momentum transfer of ContactPass, each side applying its own half from the puppet's speed
    // walk push / bump are player ↔ player only (bots keep their routes; walking bots pass through, as offline P5)
    public const int K_DASH = 8, K_STOMP = 9;
    public const float NET_PUSH_V = 5f, NET_BLOCK_IN = 0.3f;
    /// set while this body is played back from the network (NetPuppet)
    [System.NonSerialized] public NetPuppet Pup;
    /// last time I pressed into another PLAYER's puppet (goes out as the "pushing" state bit)
    [System.NonSerialized] public float NetPushT = -9f;
    public static int NetShoves, NetShoved, NetStomps, NetStomped, NetPushed, NetBumps, NetMutual;
    static bool _ncOff, _ncUrl;
    float _ncDashCd = -9f, _ncPairUntil = -9f, _ncPushLogT = -9f, _ncPushUntil = -9f, _ncPushDir;
    static bool NetContactOn
    {
        get
        {
            if (!_ncUrl) { _ncUrl = true; _ncOff = (Application.absoluteURL ?? "").Contains("netbody=0"); }
            var rm = RaceManager.Instance;
            return !_ncOff && rm != null && rm.IsRacing && !RaceManager.InHub && !RaceManager.PreStart && !RaceManager.FeetLocked
                && !KnockOff.Active && Time.time - RacerAttack.RaceStartT >= 1.2f;
        }
    }
    bool NcAlive(float now)
    {
        if (!isActiveAndEnabled) return false;
        if (_rpc == null) _rpc = GetComponent<RacePlayer>();
        return _rpc == null || (!_rpc.hasFinished && !_rpc.InGrace);
    }
    static void NetContactPass()
    {
        if (!NetContactOn) return;
        float now = Time.time;
        for (int i = 0; i < All.Count; i++)
        {
            var l = All[i];
            if (l == null || l.Pup != null || !l.NcAlive(now) || now < l.KnockUntil || GhostFly.IsPhys(l)) continue;
            Bounds lb = l.HB;
            if (now < l._ncPushUntil && !l.InPocket)
            {   // up to the walk-push speed, minus what I already run that way (a pusher behind a runner is no speed boost)
                float push = l._ncPushDir * Mathf.Max(0f, NET_PUSH_V - Mathf.Max(0f, l.IntentVx * l._ncPushDir));
                if (Mathf.Abs(push) > 0.5f && !(l._slide && Mathf.Abs(l.ExtVx) > Mathf.Abs(push)) && (Mathf.Abs(push) > Mathf.Abs(l.ExtVx) || Mathf.Sign(push) != Mathf.Sign(l.ExtVx))) { l.ExtVx = push; l._dashShove = false; }
            }
            for (int j = 0; j < All.Count; j++)
            {
                var p = All[j];
                if (p == null || p.Pup == null || !p.Pup.HasRaw || (!l._human && !p.NetHuman) || !p.NcAlive(now)) continue;
                Bounds pb = p.HB;
                float dx = lb.center.x - pb.center.x, touch = lb.extents.x + pb.extents.x;
                if (Mathf.Abs(dx) > touch + 0.08f || lb.min.y > pb.max.y + 0.12f || lb.max.y < pb.min.y) continue;
                l.NetPair(p, dx, lb.center.y - pb.center.y, touch, lb, pb, now);
            }
        }
    }
    /// me (owned by this screen) against the puppet p; dx / dy = my box centre relative to his
    void NetPair(RacerBody p, float dx, float dy, float touch, Bounds lb, Bounds pb, float now)
    {
        Vector2 pv = p.Pup.V; float vy = _rb.linearVelocity.y;
        if (dy > 0.45f)
        {
            // HEAD STOMP: I fall onto his head (there is no collider to land on — the feet are caught in a 0.6 u band)
            float gap = lb.min.y - pb.max.y;
            if (Heads == 'b' && vy < -1.5f && gap > -0.6f && gap < 0.12f && _stompCd <= 0f
                && Mathf.Min(lb.max.x, pb.max.x) - Mathf.Max(lb.min.x, pb.min.x) > 0.12f)
            {
                if (gap < 0f) _rb.position += new Vector2(0f, -gap);   // back on top of the head, not inside it
                Stomp(p); NetStomps++;
                NetRace.SendHit(this, p, 0f, 0f, false, 0f, K_STOMP, 0.2f, false, false);
                if (_log) Debug.Log($"[Net] STOMP-SEND {name} on {p.name}");
            }
            return;
        }
        if (dy < -0.45f || lb.min.y > pb.max.y || lb.max.y < pb.min.y) return;
        float dir = dx >= 0f ? 1f : -1f;   // +1: I'm to the right of him
        bool toward = Mathf.Abs(IntentVx) > 0.5f && Mathf.Sign(IntentVx) == -dir;   // I press at him
        bool pToward = Mathf.Abs(pv.x) > 0.5f && Mathf.Sign(pv.x) == dir;           // he moves at me
        if (Dashing)
        {
            if (!toward || now < _ncDashCd) return;
            _ncDashCd = now + 0.5f;
            if (p.Pup.D && pToward)
            {   // both dash into each other: neutral, each screen bounces its own racer back (no message)
                _tau = SLIDE_TAU; ExtVx = dir * MUTUAL_V; _slide = true; _dashShove = false; _slideDx = 0f; _slideT0 = now; _bonkCd = 0.5f;
                EndMyDash(); NetMutual++;
                if (_cr != null) _cr.Hurt(0.12f);
                if (_human) { Sfx.Play("bonk", 0.9f, 0.08f, 0.08f); CameraFollow.Instance?.Shake(0.12f, 0.12f); }
                if (_log) Debug.Log($"[Net] MUTUAL {name} <-> {p.name}");
                return;
            }
            // DASH SHOVE (same numbers as TouchWith): my dash speed goes into him, his own run along the push adds to it
            float imp = Mathf.Clamp(Mathf.Abs(IntentVx) * 0.62f, SLIDE_MIN, SLIDE_MAX);
            float along = pv.x * -dir;
            float pm = along > 0f ? imp + along * 0.85f : imp + along;
            float push = -dir * Mathf.Clamp(pm, 2f, SLIDE_MAX * 1.45f);
            NetRace.SendHit(this, p, push, 0f, true, SLIDE_MAX * 1.45f, K_DASH, 0.12f, false, false);
            EndMyDash(); NetShoves++;
            if (p._cr != null) { p._cr.Flash(); p._cr.Hurt(0.12f); }
            p.HitFx(-dir);
            if (_human) { Bonks++; Sfx.Play("bonk", 0.9f, 0.08f, 0.08f); CameraFollow.Instance?.Shake(0.12f, 0.12f); Haptics.Buzz(1); }
            if (_log) Debug.Log($"[Net] SHOVE-SEND {name} -> {p.name} push={push:F1} along={along:F1}");
            return;
        }
        if (!_human || !p.NetHuman) return;   // the rest is player ↔ player only
        // RUN-IN BUMP: my half of the momentum transfer (he computes his half from my puppet on his screen)
        if (now - RacerAttack.RaceStartT >= 3f && !p.Pup.D && now >= _ncPairUntil && CpEligible(now))
        {
            float s = -dir;   // along me → him
            float ua = (IntentVx + ExtVx) * s, ub = pv.x * s, close = ua - ub;
            if (close > CP_MIN)
            {
                float ma = Mass, mb = p.Mass;
                if (ua > 0.5f && ub < -0.5f)
                {
                    if (now >= _cpRecvUntil && !InPocket) { CpGive(-s * Mathf.Min(CP_CAP, CP_HEAD * close * Mathf.Clamp(mb / ma, 0.6f, 1.6f)), now); _ncPairUntil = now + CP_PAIR_CD; NetBumps++; if (_log) Debug.Log($"[Net] BUMP head-on {name} <-> {p.name} close={close:F1} ext={ExtVx:F1}"); }
                }
                else if (ua >= -ub)
                {   // I'm the faster one: I lose a quarter of the closing speed
                    float lose = CP_LOSE * close * Mathf.Clamp(mb / ma, 0.6f, 1.6f);
                    if (_slide) ExtVx -= s * lose; else { float e = ExtVx - s * lose; if (Mathf.Abs(e) > Mathf.Abs(ExtVx) || Mathf.Sign(e) != Mathf.Sign(ExtVx)) ExtVx = e; }
                    PushT = now; _ncPairUntil = now + CP_PAIR_CD; NetBumps++;
                    if (_log) Debug.Log($"[Net] BUMP {name} -> {p.name} close={close:F1} lose={lose:F1}");
                }
                else if (now >= _cpRecvUntil && !InPocket)
                {   // he ran into me: I get ~45 % of the closing speed his way
                    CpGive(-s * Mathf.Min(CP_CAP, CP_GAIN * close * Mathf.Clamp(mb / ma, 0.6f, 1.6f)), now);
                    _ncPairUntil = now + CP_PAIR_CD; NetBumps++;
                    if (_log) Debug.Log($"[Net] BUMP {p.name} -> {name} close={close:F1} gain={ExtVx:F1}");
                }
            }
        }
        // WALK PUSH taken: he presses into me (his owner says so; read from the NEWEST state, not the delayed one) → I'm moved
        // along, away from him. Held 0.25 s past the last report: one steady walk instead of bursts (the loop pusher → me →
        // his screen is ~0.3 s long)
        if ((p.Pup.RawF & 128) != 0 && !p.Pup.D && Mathf.Abs(pv.x) < 9f && !(Mathf.Abs(pv.x) > 0.5f && !pToward))
        {
            if (now - _ncPushLogT > 0.6f) { NetPushed++; if (_log) Debug.Log($"[Net] PUSHED {name} by {p.name} dx={dx:F2}"); }
            _ncPushLogT = now; _ncPushDir = dir; _ncPushUntil = now + 0.25f;
        }
        // WALK PUSH given: he is heavy — I slow down, and a third of a unit in I am stopped (nobody runs through a player)
        if (toward && Mathf.Abs(IntentVx) <= 12f && !_slide)
        {
            PushT = now; NetPushT = now;
            float depth = Mathf.Abs(dx) < 0.15f ? 0f : Mathf.Clamp01((touch - Mathf.Abs(dx)) / NET_BLOCK_IN);   // standing inside each other (spawn / respawn): never locked
            // not through ExtVx: the controller lets held input fight an opposite ExtVx down to 40 % — the block must hold
            // a full stop a third of a unit in: his answer comes ~0.3-0.5 s late (network) - any creep walks through him before it arrives
            _nbK = Mathf.Lerp(0.45f, 1f, depth); _nbDir = Mathf.Sign(IntentVx); _nbT = now;
        }
    }
    float _nbK, _nbDir, _nbT = -9f;
    /// PlayerController: my run speed after the block of a player's body in front of me (ONLINE only; 1 physics step of memory)
    public float NetBlocked(float ivx) => Time.time - _nbT > 0.05f || ivx * _nbDir <= 0f ? ivx : ivx * (1f - _nbK);
    /// the owner's screen of a stomped racer: he ducks (input ×0.7 for a moment)
    public void NetStompedBy(RacerBody by)
    {
        NetStomped++;
        if (StompOld) { DuckUntil = Time.time + 0.25f; if (_cr != null) _cr.Hurt(0.2f); }
        if (_human) { Sfx.PlayPitched("bonk", 0.4f, 1.6f, 0.03f, 0.06f); DashFx.DjPuff(new Vector2(_rb.position.x, HB.max.y), 6); }
        if (_log) Debug.Log($"[Net] STOMP-TAKEN {name} by {(by != null ? by.name : "?")}");
    }
    /// the owner's screen of a dash-shoved racer: the same slide as a local dash hit
    public void NetDashShoved(RacerBody by, float push)
    {
        if (_bonkCd > 0f || Time.time < KnockUntil) { if (_log) Debug.Log($"[Net] SHOVE-GUARD {name}"); return; }
        ExtVx = push; _slide = true; _tau = SLIDE_TAU; _dashShove = false; _slideDx = 0f; _slideT0 = Time.time; _slideMaxVy = 0f; NetShoved++;
        if (by != null) Bonk(by); else { _bonkCd = 0.5f; BonkedAt = Time.time; }
        if (_human && by != null && !by.NetHuman) _bonkCd = 1.2f;   // a bot pack must not juggle a player (as offline)
        SlideDust(true); HitFx(Mathf.Sign(push));
        if (_log) Debug.Log($"[Net] SHOVE-TAKEN {name} from {(by != null ? by.name : "?")} push={push:F1}");
    }
    /// add a contact push (vx with sign); never shortens a stronger shove already carrying me
    void CpGive(float vx, float now)
    {
        _cpRecvUntil = now + CP_RECV_CD;
        float sg = Mathf.Sign(vx), cur = ExtVx * sg;
        if (_slide && cur >= CP_CAP) return;   // a weapon / dash slide is already throwing me this way
        float nv = Mathf.Max(cur, Mathf.Min(Mathf.Max(cur, 0f) + Mathf.Abs(vx), CP_CAP));
        ExtVx = nv * sg;
        if (!(_slide && _tau > CP_TAU)) { _slide = true; _tau = CP_TAU; _dashShove = false; _slideDx = 0f; _slideT0 = now; }
    }
    /// true while a shove's momentum is carrying me (controllers let it fight input less)
    public bool Sliding => _slide;
    /// ORCH 23:5x (2): in a press pocket / within 1 u of a press column (cached per physics step)
    bool InPocket { get { if (_pocketStep != _cpStep) { _pocketStep = _cpStep; _pocket = KillBlock.Sheltered(_rb != null ? _rb.position : (Vector2)transform.position); } return _pocket; } }
    int _pocketStep = -2; bool _pocket;
    /// playtest 12-28 P2: grounded and still carried by a shove → bots hold every jump until the slide fades
    public bool SlideLock => _slide && Mathf.Abs(ExtVx) > 3f && Mathf.Abs(Rb.linearVelocity.y) < 0.6f;
    bool OnCamera() { var c = Camera.main; if (c == null) return false; var v = c.WorldToViewportPoint(transform.position); return v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f; }
    void SlideDust(bool now = false)
    {
        if (!now) { if (_tau <= CP_TAU) return; /* body-contact nudges: no dust trail (a pack would paint the floor) */ _dustT -= Time.fixedDeltaTime; if (_dustT > 0f) return; if (Mathf.Abs(ExtVx) < 4f) return; }
        _dustT = _human ? 0.1f : 0.17f;   // c24: longer weapon slides — lighter dust trail so a brawl doesn't paint the floor pink
        if (Mathf.Abs(_rb.linearVelocity.y) > 0.5f && !now) return;   // dust only while sliding on the ground
        var b = HB; int so = _cr != null && _cr.BodyRenderer != null ? _cr.BodyRenderer.sortingOrder + 1 : 50;
        JoinPuff.Burst(new Vector3(b.center.x, b.min.y, 0f), so, -Mathf.Sign(ExtVx));
    }
    void EndMyDash()
    {
        if (_pc != null && _pc.isActiveAndEnabled) _pc.CancelDash();
        if (_ai != null && _ai.isActiveAndEnabled) _ai.CancelDash();
    }

    /// A dash hit: the victim (me) shows the hurt pose; if the human is involved → bonk sound, shake, 50 ms hit-stop.
    void Bonk(RacerBody attacker)
    {
        if (_bonkCd > 0f) return;
        _bonkCd = 0.5f; BonkedAt = Time.time;
        if (_buffs == null) _buffs = GetComponent<RacerBuffs>();
        if (_cr != null) _cr.Hurt(Mathf.Abs(_vyPre) < 0.6f ? 0.12f : 0.3f);   // grounded: a short flinch, then the skid pose (the long hurt pose read as a hop)
        if (_human || attacker._human)
        {
            if (attacker._human) Bonks++; else Bonked++;
            if (attacker._human || !HitFeedback.On) Sfx.Play("bonk", 0.9f, 0.08f, 0.08f);
            else HitFeedback.Hurt(transform.position.x >= attacker.transform.position.x ? 1f : -1f, true);   // #14: dash-shoved human = low thud + edge glow
            CameraFollow.Instance?.Shake(0.12f, 0.12f);
            HitStop.Do(0.05f);
        }
    }

    /// combat slice 1: an ATTACK hit (RacerAttack) — knockback ADDED to ExtVx (never a velocity overwrite), optional pop;
    /// marks me bonked so the dash-contact bonk can't fire on top of it in the same moment
    public void AttackHit(float vx, float vy, bool sharp) => AttackHit(vx, vy, sharp, SLIDE_MAX);
    /// plan #13: pickup weapons slide the victim further (cap 24 instead of 15)
    public void AttackHit(float vx, float vy, bool sharp, float max) => AttackHit(vx, vy, sharp, max, true);
    /// KRIS 15:5x: canSlide=false (fist jabs) = a sharp skid that decays at 14 u/s² instead of the long momentum slide
    public void AttackHit(float vx, float vy, bool sharp, float max, bool canSlide)
    {
        var fsk = GetComponent<RacerSkill>(); if (fsk != null && fsk.Sprinting) { vx *= fsk.FragileMul; max *= fsk.FragileMul; }   // #14 YUKI fragile mid-sprint
        ExtVx = Mathf.Clamp(ExtVx + vx, -max, max); _slide = sharp || (canSlide && Mathf.Abs(vx) >= 7f); _tau = SLIDE_TAU; _dashShove = false; if (_slide) { _slideDx = 0f; _slideT0 = Time.time; }   // KRIS 21:1x: shove/lunge = momentum slide
        if (vy > 0f) _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, Mathf.Max(_rb.linearVelocity.y, vy));
        _bonkCd = 0.5f; BonkedAt = Time.time;
        if (Mathf.Abs(vx) > 0.5f) HitFx(Mathf.Sign(vx));
    }

    /// KRIS 12-28 03:5x: clear hit feedback on the victim — a red flash + three streaks flying along the push
    void HitFx(float dir)
    {
        if (_cr != null) _cr.Flash();
        if (!_human && !OnCamera()) return;
        var b = HB; int so = _cr != null && _cr.BodyRenderer != null ? _cr.BodyRenderer.sortingOrder + 1 : 50;
        int sl = _cr != null && _cr.BodyRenderer != null ? _cr.BodyRenderer.sortingLayerID : 0;
        for (int i = 0; i < 3; i++)
            RacerSkill.SkillFx.HitLine(new Vector3(b.center.x - dir * 0.35f, b.center.y + (i - 1) * 0.32f, 0f), dir, so, sl);
    }

    /// Shield up → the attacker bounces off me instead, and my shield pops.
    public bool TryShieldBounce(RacerBody attacker)
    {
        if (_buffs == null) _buffs = GetComponent<RacerBuffs>();
        if (_buffs == null || !_buffs.Shielded) return false;
        _buffs.PopShield();
        _bonkCd = 0.5f;
        attacker.ExtVx = -attacker.IntentVx * 0.9f;
        attacker._rb.linearVelocity = new Vector2(attacker._rb.linearVelocity.x, Mathf.Max(attacker._rb.linearVelocity.y, 6f));
        if (attacker._cr != null) attacker._cr.Hurt(0.3f);
        if (_human || attacker._human) { Sfx.Play("shield_pop"); CameraFollow.Instance?.Shake(0.12f, 0.12f); HitStop.Do(0.05f); }
        return true;
    }

    public static float Ext(Component c) { var b = c.GetComponent<RacerBody>(); return b != null ? b.ExtVx : 0f; }
    public static void Intent(Component c, float vx) { var b = c.GetComponent<RacerBody>(); if (b != null) b.IntentVx = vx; }
}
