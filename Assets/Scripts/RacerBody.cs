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

    Rigidbody2D _rb; bool _human; float _stompCd;
    static bool _matrixSet;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        var rp = GetComponent<RacePlayer>(); _human = rp != null && rp.isHuman;
        int pl = LayerMask.NameToLayer("Player");
        if (!_human) gameObject.layer = BotLayer;
        if (!_matrixSet && pl >= 0)
        {
            _matrixSet = true;
            Physics2D.IgnoreLayerCollision(BotLayer, BotLayer, true);
            Physics2D.IgnoreLayerCollision(pl, BotLayer, false);
            Physics2D.IgnoreLayerCollision(BotLayer, LayerMask.NameToLayer("Ground"), false);
        }
    }

    void FixedUpdate()
    {
        _stompCd -= Time.fixedDeltaTime;
        ExtVx = Mathf.MoveTowards(ExtVx, 0f, 25f * Time.fixedDeltaTime);
    }

    void OnCollisionStay2D(Collision2D c) => Touch(c);
    void OnCollisionEnter2D(Collision2D c) => Touch(c);

    void Touch(Collision2D c)
    {
        var other = c.rigidbody != null ? c.rigidbody.GetComponent<RacerBody>() : null;
        if (other == null) return;
        Vector2 d = (Vector2)transform.position - (Vector2)other.transform.position;
        // standing on someone's head: no bounce, it's just a body
        if (Mathf.Abs(d.y) > 0.9f) return;
        float dir = Mathf.Sign(d.x);              // +1: I'm to the right of them
        bool dash = Mathf.Abs(other.IntentVx) > 12f;
        // they press into me → I get shoved along (by inertia: a walk pushes, a dash throws)
        if (Mathf.Sign(other.IntentVx) == dir && Mathf.Abs(other.IntentVx) > 0.5f)
        {
            float push = dash ? other.IntentVx * 1.25f : other.IntentVx * 0.6f;
            if (Mathf.Abs(push) > Mathf.Abs(ExtVx) || Mathf.Sign(push) != Mathf.Sign(ExtVx)) ExtVx = push;
            if (dash) _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, Mathf.Max(_rb.linearVelocity.y, 5f));  // knocked up and away
        }
        // I press into them → they're heavy: I slow down while pushing (not while dashing)
        if (Mathf.Sign(IntentVx) == -dir && Mathf.Abs(IntentVx) > 0.5f && Mathf.Abs(IntentVx) <= 12f)
        {
            float drag = -IntentVx * 0.45f;
            if (Mathf.Abs(drag) > Mathf.Abs(ExtVx) || Mathf.Sign(drag) != Mathf.Sign(ExtVx)) ExtVx = drag;
        }
    }

    public static float Ext(Component c) { var b = c.GetComponent<RacerBody>(); return b != null ? b.ExtVx : 0f; }
    public static void Intent(Component c, float vx) { var b = c.GetComponent<RacerBody>(); if (b != null) b.IntentVx = vx; }
}
