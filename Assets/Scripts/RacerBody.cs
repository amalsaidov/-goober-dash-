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
        ExtVx = Mathf.MoveTowards(ExtVx, 0f, 40f * Time.fixedDeltaTime);
    }

    void OnCollisionStay2D(Collision2D c) => Touch(c);
    void OnCollisionEnter2D(Collision2D c) => Touch(c);

    void Touch(Collision2D c)
    {
        var other = c.rigidbody != null ? c.rigidbody.GetComponent<RacerBody>() : null;
        if (other == null) return;
        Vector2 d = (Vector2)transform.position - (Vector2)other.transform.position;
        // landed on their head → bounce off it, squash them a bit
        if (d.y > 0.9f && Mathf.Abs(d.x) < 0.8f)
        {
            if (_stompCd <= 0f && _rb.linearVelocity.y <= 0.5f)
            {
                _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, 10f);
                _stompCd = 0.35f;
            }
            return;
        }
        // side contact: they're pressing toward me → I get pushed with (most of) their intent
        float dir = Mathf.Sign(d.x);
        if (Mathf.Sign(other.IntentVx) == dir && Mathf.Abs(other.IntentVx) > 0.5f)
        {
            float push = other.IntentVx * (Mathf.Abs(other.IntentVx) > 12f ? 1.1f : 0.85f);   // a dash hits hard
            if (Mathf.Abs(push) > Mathf.Abs(ExtVx)) ExtVx = push;
            if (Mathf.Abs(other.IntentVx) > 12f) _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, Mathf.Max(_rb.linearVelocity.y, 4f));  // knocked up a little
        }
    }

    public static float Ext(Component c) { var b = c.GetComponent<RacerBody>(); return b != null ? b.ExtVx : 0f; }
    public static void Intent(Component c, float vx) { var b = c.GetComponent<RacerBody>(); if (b != null) b.IntentVx = vx; }
}
