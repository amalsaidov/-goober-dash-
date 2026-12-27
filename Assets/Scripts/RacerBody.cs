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
        _pc = GetComponent<PlayerController>(); _ai = GetComponent<AIPlayer>(); _cr = GetComponent<CharacterRunner>(); _buffs = GetComponent<RacerBuffs>();
        var rp = GetComponent<RacePlayer>(); _human = rp != null && rp.isHuman;
        if (GetComponent<RacerAttack>() == null) gameObject.AddComponent<RacerAttack>();   // combat slice 1 (KRIS 16:5x)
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

    bool _dashShove;
    void FixedUpdate()
    {
        _stompCd -= Time.fixedDeltaTime; _bumpCd -= Time.fixedDeltaTime; _bonkCd -= Time.fixedDeltaTime;
        // review-2 #5: a dash hit is a short sharp shove (capped 12, exp decay tau 0.18 s ≈ gone in 0.4 s), not 2 s of forced sliding
        if (Time.time < KnockUntil) { ExtVx = Mathf.MoveTowards(ExtVx, 0f, 5f * Time.fixedDeltaTime); _dashShove = false; }
        else if (_dashShove) { ExtVx *= Mathf.Exp(-Time.fixedDeltaTime / 0.18f); if (Mathf.Abs(ExtVx) < 0.3f) { ExtVx = 0f; _dashShove = false; } }
        else ExtVx = Mathf.MoveTowards(ExtVx, 0f, 14f * Time.fixedDeltaTime);   // slower decay = the shoved one keeps sliding (Kris: more push inertia)
        // Bots don't physically collide with each other, so they used to run as one blob and take off from the
        // same pixel → a pile of overlapping bodies in the air (Kris 2026-12-22 screenshot). While on the ground,
        // overlapping bots ease apart a little so they jump at different moments. Small + ground-only: routes stay valid.
        if (!_human && Mathf.Abs(_rb.linearVelocity.y) < 0.05f)
        {
            Vector2 me = _rb.position;
            foreach (var o in All)
            {
                if (o == this || o._human) continue;
                Vector2 d = me - o._rb.position;
                if (Mathf.Abs(d.y) > 0.8f || Mathf.Abs(d.x) > 0.7f) continue;
                float side = Mathf.Abs(d.x) > 0.02f ? Mathf.Sign(d.x) : (GetInstanceID() > o.GetInstanceID() ? 1f : -1f);
                ExtVx += side * 1.4f * (1f - Mathf.Abs(d.x) / 0.7f) * Time.fixedDeltaTime * 10f;
            }
            ExtVx = Mathf.Clamp(ExtVx, -12f, 12f);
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
            float push = dash ? Mathf.Clamp(other.IntentVx * 1.6f, -12f, 12f) : other.IntentVx * 0.95f;
            if (Mathf.Abs(push) > Mathf.Abs(ExtVx) || Mathf.Sign(push) != Mathf.Sign(ExtVx)) { ExtVx = push; _dashShove = dash; }
            if (dash && _bonkCd <= 0f && TryShieldBounce(other)) return;
            if (dash) { _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, Mathf.Max(_rb.linearVelocity.y, 6.5f)); Bonk(other); }  // knocked up and away
            else if (Mathf.Abs(_rb.linearVelocity.y) < 0.1f && Mathf.Abs(ExtVx) > 5f && _bumpCd <= 0f)
            { _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, 3.2f); _bumpCd = 0.6f; }   // a little stumble-hop: funnier shoves
        }
        // I press into them → they're heavy: I slow down while pushing (not while dashing)
        if (Mathf.Sign(IntentVx) == -dir && Mathf.Abs(IntentVx) > 0.5f && Mathf.Abs(IntentVx) <= 12f)
        {
            PushT = Time.time;
            float drag = -IntentVx * 0.45f;
            if (Mathf.Abs(drag) > Mathf.Abs(ExtVx) || Mathf.Sign(drag) != Mathf.Sign(ExtVx)) ExtVx = drag;
        }
    }

    /// A dash hit: the victim (me) shows the hurt pose; if the human is involved → bonk sound, shake, 50 ms hit-stop.
    void Bonk(RacerBody attacker)
    {
        if (_bonkCd > 0f) return;
        _bonkCd = 0.5f; BonkedAt = Time.time;
        if (_buffs == null) _buffs = GetComponent<RacerBuffs>();
        if (_cr != null) _cr.Hurt(0.3f);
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
    public void AttackHit(float vx, float vy, bool sharp)
    {
        ExtVx = Mathf.Clamp(ExtVx + vx, -12f, 12f); _dashShove = sharp;
        if (vy > 0f) _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, Mathf.Max(_rb.linearVelocity.y, vy));
        _bonkCd = 0.5f; BonkedAt = Time.time;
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
