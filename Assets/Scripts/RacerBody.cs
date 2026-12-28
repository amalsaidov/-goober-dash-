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
    /// plan #14 REN «Second Wind»: my dash shoves are ×1.25 until this time
    [System.NonSerialized] public float ShoveBoostUntil = -9f;
    Collider2D _col;
    public Collider2D Col => _col != null ? _col : (_col = GetComponent<Collider2D>());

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
            Physics2D.IgnoreLayerCollision(pl, BotLayer, (Application.absoluteURL ?? "").Contains("solo=1"));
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
        _stompCd -= Time.fixedDeltaTime; _bumpCd -= Time.fixedDeltaTime; _bonkCd -= Time.fixedDeltaTime;
        // review-2 #5: a dash hit is a short sharp shove (capped 12, exp decay tau 0.18 s ≈ gone in 0.4 s), not 2 s of forced sliding
        if (Time.time < KnockUntil) { ExtVx = Mathf.MoveTowards(ExtVx, 0f, 5f * Time.fixedDeltaTime); _dashShove = false; _slide = false; }
        // KRIS 12-27 21:1x: a dash shove / attack shove TRANSFERS MOMENTUM — the victim slides by inertia (low friction,
        // smooth exponential decay τ 0.42 s ≈ 0.9 s of drift, 5–6 u), no hop / no knock-up; in the air he keeps his vy
        else if (_slide) { ExtVx *= Mathf.Exp(-Time.fixedDeltaTime / SLIDE_TAU); _slideDx += ExtVx * Time.fixedDeltaTime; if (Mathf.Abs(ExtVx) < 0.3f) { ExtVx = 0f; _slide = false; if (_log) Debug.Log($"[ShoveLog] {name} slide end extDx={_slideDx:F2} t={Time.time - _slideT0:F2} vy={_rb.linearVelocity.y:F1}"); } else if (_human || OnCamera()) SlideDust(); }
        else if (_dashShove) { ExtVx *= Mathf.Exp(-Time.fixedDeltaTime / 0.18f); if (Mathf.Abs(ExtVx) < 0.3f) { ExtVx = 0f; _dashShove = false; } }
        else ExtVx = Mathf.MoveTowards(ExtVx, 0f, 14f * Time.fixedDeltaTime);   // slower decay = the shoved one keeps sliding (Kris: more push inertia)
        // Bots don't physically collide with each other, so they used to run as one blob and take off from the
        // same pixel → a pile of overlapping bodies in the air (Kris 2026-12-22 screenshot). While on the ground,
        // overlapping bots ease apart a little so they jump at different moments. Small + ground-only: routes stay valid.
        // playtest 12-28 P2: not while I'm sliding from a shove (the pack's separation nudges ate 1-3 u of the flight)
        if (!_human && !_slide && Mathf.Abs(_rb.linearVelocity.y) < 0.05f)
        {
            Vector2 me = _rb.position; float lim = Mathf.Max(SLIDE_MAX, Mathf.Abs(ExtVx));   // a weapon slide (up to 24) is not cut back to 15
            foreach (var o in All)
            {
                if (o == this || o._human) continue;
                Vector2 d = me - o._rb.position;
                if (Mathf.Abs(d.y) > 0.8f || Mathf.Abs(d.x) > 0.7f) continue;
                float side = Mathf.Abs(d.x) > 0.02f ? Mathf.Sign(d.x) : (GetInstanceID() > o.GetInstanceID() ? 1f : -1f);
                ExtVx += side * 1.4f * (1f - Mathf.Abs(d.x) / 0.7f) * Time.fixedDeltaTime * 10f;
            }
            ExtVx = Mathf.Clamp(ExtVx, -lim, lim);
        }
    }

    void OnCollisionStay2D(Collision2D c) => Touch(c);
    void OnCollisionEnter2D(Collision2D c) => Touch(c);

    void Touch(Collision2D c)
    {
        var other = c.rigidbody != null ? c.rigidbody.GetComponent<RacerBody>() : null;
        if (other == null) return;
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
                if (_bonkCd <= 0f) { ExtVx = dir * MUTUAL_V; _slide = true; _dashShove = false; other.ExtVx = -dir * MUTUAL_V; other._slide = true; other._dashShove = false; other._bonkCd = 0.5f; EndMyDash(); other.EndMyDash(); Bonk(other); _slideDx = other._slideDx = 0f; _slideT0 = other._slideT0 = Time.time; if (_log) Debug.Log($"[ShoveLog] MUTUAL {other.name} <-> {name}"); }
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
                    ExtVx = push; _slide = true; _dashShove = false; if (fresh) { _slideDx = 0f; _slideT0 = Time.time; _slideMaxVy = 0f; if (_log) Debug.Log($"[ShoveLog] DASH {other.name} -> {name} push={push:F1} along={along:F1} vy={_rb.linearVelocity.y:F1} vyPre={_vyPre:F1}"); }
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
                if (Mathf.Abs(push) > Mathf.Abs(ExtVx) || Mathf.Sign(push) != Mathf.Sign(ExtVx)) { ExtVx = push; _dashShove = false; }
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
    bool _slide; float _dustT, _slideDx, _slideT0; static bool _log; static bool _logInit;
    /// true while a shove's momentum is carrying me (controllers let it fight input less)
    public bool Sliding => _slide;
    /// playtest 12-28 P2: grounded and still carried by a shove → bots hold every jump until the slide fades
    public bool SlideLock => _slide && Mathf.Abs(ExtVx) > 3f && Mathf.Abs(Rb.linearVelocity.y) < 0.6f;
    bool OnCamera() { var c = Camera.main; if (c == null) return false; var v = c.WorldToViewportPoint(transform.position); return v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f; }
    void SlideDust(bool now = false)
    {
        if (!now) { _dustT -= Time.fixedDeltaTime; if (_dustT > 0f) return; if (Mathf.Abs(ExtVx) < 4f) return; }
        _dustT = _human ? 0.1f : 0.17f;   // c24: longer weapon slides — lighter dust trail so a brawl doesn't paint the floor pink
        if (Mathf.Abs(_rb.linearVelocity.y) > 0.5f && !now) return;   // dust only while sliding on the ground
        var b = Col.bounds; int so = _cr != null && _cr.BodyRenderer != null ? _cr.BodyRenderer.sortingOrder + 1 : 50;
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
            Sfx.Play("bonk", 0.9f, 0.08f, 0.08f);
            CameraFollow.Instance?.Shake(0.12f, 0.12f);
            HitStop.Do(0.05f);
        }
    }

    /// combat slice 1: an ATTACK hit (RacerAttack) — knockback ADDED to ExtVx (never a velocity overwrite), optional pop;
    /// marks me bonked so the dash-contact bonk can't fire on top of it in the same moment
    public void AttackHit(float vx, float vy, bool sharp) => AttackHit(vx, vy, sharp, SLIDE_MAX);
    /// plan #13: pickup weapons slide the victim further (cap 24 instead of 15)
    public void AttackHit(float vx, float vy, bool sharp, float max)
    {
        var fsk = GetComponent<RacerSkill>(); if (fsk != null && fsk.Sprinting) { vx *= fsk.FragileMul; max *= fsk.FragileMul; }   // #14 YUKI fragile mid-sprint
        ExtVx = Mathf.Clamp(ExtVx + vx, -max, max); _slide = sharp || Mathf.Abs(vx) >= 7f; _dashShove = false; if (_slide) { _slideDx = 0f; _slideT0 = Time.time; }   // KRIS 21:1x: shove/lunge = momentum slide
        if (vy > 0f) _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, Mathf.Max(_rb.linearVelocity.y, vy));
        _bonkCd = 0.5f; BonkedAt = Time.time;
        if (Mathf.Abs(vx) > 0.5f) HitFx(Mathf.Sign(vx));
    }

    /// KRIS 12-28 03:5x: clear hit feedback on the victim — a red flash + three streaks flying along the push
    void HitFx(float dir)
    {
        if (_cr != null) _cr.Flash();
        if (!_human && !OnCamera()) return;
        var b = Col.bounds; int so = _cr != null && _cr.BodyRenderer != null ? _cr.BodyRenderer.sortingOrder + 1 : 50;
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
