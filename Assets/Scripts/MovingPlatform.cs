using UnityEngine;

/// Oscillating platform. Kinematic Rigidbody2D moved in FixedUpdate so physics sees the motion,
/// and anything standing on top is carried along (riders used to slide off / get tunneled).
[RequireComponent(typeof(Collider2D))]
public class MovingPlatform : MonoBehaviour
{
    public float distance = 3f;
    public float speed = 2f;
    public bool vertical = false;

    Vector3 startPos;
    Rigidbody2D _rb;
    Collider2D _col;
    Vector2 _lastPos;
    readonly Collider2D[] _hits = new Collider2D[8];

    void Start()
    {
        startPos = transform.position;
        _col = GetComponent<Collider2D>();
        _rb = GetComponent<Rigidbody2D>();
        if (_rb == null) _rb = gameObject.AddComponent<Rigidbody2D>();
        _rb.bodyType = RigidbodyType2D.Kinematic;
        _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        _rb.useFullKinematicContacts = true;
        _lastPos = _rb.position;
    }

    void FixedUpdate()
    {
        float offset = Mathf.Sin(Time.time * speed) * distance;
        Vector2 target = (Vector2)startPos + (vertical ? new Vector2(0, offset) : new Vector2(offset, 0));
        Vector2 delta = target - _rb.position;
        _rb.MovePosition(target);

        // carry riders: bodies whose feet are on our top surface
        if (delta.sqrMagnitude < 1e-8f || _col == null) { _lastPos = target; return; }
        var b = _col.bounds;
        var center = new Vector2(b.center.x, b.max.y + 0.12f);
        var size = new Vector2(b.size.x * 0.98f, 0.2f);
        int n = Physics2D.OverlapBoxNonAlloc(center, size, 0f, _hits);
        for (int i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (h == null || h == _col || h.isTrigger) continue;
            var rrb = h.attachedRigidbody;
            if (rrb == null || rrb == _rb || rrb.bodyType != RigidbodyType2D.Dynamic) continue;
            if (rrb.linearVelocity.y > 0.5f) continue;                  // jumping off — don't glue
            if (h.bounds.min.y < b.max.y - 0.15f) continue;              // beside, not on top
            rrb.position += vertical ? new Vector2(0, Mathf.Max(0f, delta.y)) + new Vector2(0, Mathf.Min(0f, delta.y)) : new Vector2(delta.x, 0);
        }
        _lastPos = target;
    }
}
