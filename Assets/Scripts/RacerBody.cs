using UnityEngine;

/// Racers "feel" each other without hard collisions (hard player-vs-player colliders make
/// pile-ups and let one runner block the track). Overlapping bodies are pushed apart sideways,
/// and landing on someone's head gives a little hop. Runs on everyone (player + bots).
[RequireComponent(typeof(Rigidbody2D))]
public class RacerBody : MonoBehaviour
{
    static readonly Collider2D[] _buf = new Collider2D[8];
    Rigidbody2D _rb; Collider2D _col; int _mask;
    float _stompCd, _raceT; bool _human;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>(); _col = GetComponent<Collider2D>();
        _mask = 1 << gameObject.layer;
        var rp = GetComponent<RacePlayer>(); _human = rp != null && rp.isHuman;
    }

    void FixedUpdate()
    {
        if (_col == null || !_col.enabled) return;
        // only while racing, and not in the starting pile-up (racers spawn overlapping on purpose;
        // pushing there shoved the outer ones off the start ledge in a loop)
        var rm = RaceManager.Instance;
        if (rm == null || !rm.IsRacing) { _raceT = 0f; return; }
        _raceT += Time.fixedDeltaTime;
        if (_raceT < 2.5f) return;
        _stompCd -= Time.fixedDeltaTime;
        var b = _col.bounds;
        int n = Physics2D.OverlapBoxNonAlloc(b.center, b.size * 0.95f, 0f, _buf, _mask);
        for (int i = 0; i < n; i++)
        {
            var o = _buf[i];
            if (o == null || o == _col || o.isTrigger) continue;
            var orb = o.attachedRigidbody; if (orb == null || orb == _rb) continue;
            // bots don't shove/stomp each other (they'd pile up at the same takeoff spot and bounce forever);
            // anything involving the human player does push
            if (!_human && !(o.GetComponent<RacePlayer>() is RacePlayer orp && orp.isHuman)) continue;
            var ob = o.bounds;
            Vector2 d = b.center - ob.center;
            // head stomp: I'm coming down onto them
            if (d.y > b.extents.y * 0.9f && _rb.linearVelocity.y < 0f && _stompCd <= 0f)
            {
                _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, 9f);
                orb.linearVelocity = new Vector2(orb.linearVelocity.x, Mathf.Min(orb.linearVelocity.y, -2f));
                _stompCd = 0.3f;
                continue;
            }
            // side shove: separate by overlap depth, gently
            float overlap = (b.extents.x + ob.extents.x) - Mathf.Abs(d.x);
            if (overlap <= 0.15f || Mathf.Abs(d.y) > b.extents.y) continue;
            float dir = Mathf.Abs(d.x) < 0.01f ? (GetInstanceID() > o.GetInstanceID() ? 1f : -1f) : Mathf.Sign(d.x);
            // a nudge, not a launch: runners' own controllers set vx every frame, this just biases it
            _rb.linearVelocity += new Vector2(dir * Mathf.Min(0.8f, overlap * 2f), 0f);
        }
    }
}
