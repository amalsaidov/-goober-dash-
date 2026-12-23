using System.Collections.Generic;
using UnityEngine;

/// UI 2.0 U70 — new beat objects (all pure functions of Beat.T, so they sit on the music grid like the U68 contraptions).
///   BlinkPlatform (BlockType 27): solid on alternating bars (group 0 = even bars, group 1 = odd bars); the last beat before it
///                  vanishes it flickers on 8th notes, the last beat before it returns a pale ghost fades in. 4 pips on the
///                  plank count the beats left in its solid bar. Gone = no collider (whoever stands on it drops).
///   StepPlatform  (BlockType 28): a plank that moves exactly one tile on every beat (snappy 0.2-beat ease, then holds),
///                  ping-pong over N tiles; carries riders like MovingPlatform. A dotted guide shows its track.
/// The saw-on-a-rail stepping per beat lives in SawRail.steps, the crusher on beat 4 is a Crusher beat pattern ("...x").
/// Bots (U72): NavGraph keeps blink planks in the graph even while they are off; AIPlayer only jumps / walks onto one when it
/// will be solid at the landing and still ~0.45 s after (BlinkPlatform.SafeLanding). Step planks are not in the graph.
public class BlinkPlatform : MonoBehaviour
{
    public int group, bars = 1;
    public static readonly List<BlinkPlatform> All = new List<BlinkPlatform>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    BoxCollider2D _col;
    readonly List<SpriteRenderer> _srs = new List<SpriteRenderer>();
    readonly List<Color> _base = new List<Color>();
    SpriteRenderer[] _pips;

    float Span => Beat.LEN * 4f * Mathf.Max(1, bars);
    public bool SolidAt(float t) => ((Mathf.FloorToInt(t / Span) + group) & 1) == 0;
    /// beat-seconds until the current state flips
    public float Left(float t) => Span - Mathf.Repeat(t, Span);

    public void Init(IEnumerable<SpriteRenderer> visuals, Transform parent, Vector2 topCentre, float width)
    {
        _col = GetComponent<BoxCollider2D>();
        foreach (var sr in visuals) if (sr != null) { _srs.Add(sr); _base.Add(sr.color); }
        // 4 beat pips in a row on the plank face
        _pips = new SpriteRenderer[4];
        float gap = Mathf.Min(0.42f, width / 6f);
        for (int i = 0; i < 4; i++)
        {
            var p = Contraption.Part(parent, "pip", PipSprite, new Vector3(topCentre.x + (i - 1.5f) * gap, topCentre.y - 0.2f, -0.08f), Vector3.one, 4);
            _pips[i] = p;
        }
    }

    public static BlinkPlatform Of(Collider2D c)
    {
        if (c == null) return null;
        for (int i = 0; i < All.Count; i++) if (All[i] != null && All[i]._col == c) return All[i];
        return null;
    }

    /// Bots: landing `flight` real seconds from now — solid then and still solid a little later?
    public bool SafeLanding(float flight) => SolidAt(Beat.Ahead(flight + 0.04f)) && SolidAt(Beat.Ahead(flight + 0.45f));

    void Update()
    {
        if (_col == null) return;
        float t = Beat.T;
        bool solid = SolidAt(t);
        if (_col.enabled != solid) _col.enabled = solid;
        if (!BeatCull.Visible(transform.position, 3f)) return;   // U74: visuals only on screen
        float left = Left(t);
        float a;
        if (solid) a = left < Beat.LEN ? (Mathf.Repeat(left / (Beat.LEN * 0.5f), 1f) < 0.5f ? 0.35f : 1f) : 1f;   // flicker on 8ths
        else a = left < Beat.LEN ? Mathf.Lerp(0.55f, 0.16f, left / Beat.LEN) : 0.16f;                          // ghost fades in
        for (int i = 0; i < _srs.Count; i++)
        {
            if (_srs[i] == null) continue;
            var c = _base[i]; c.a *= a; _srs[i].color = c;
        }
        int lit = solid ? Mathf.Clamp(Mathf.CeilToInt(left / Beat.LEN - 0.001f), 0, 4) : 0;
        for (int i = 0; i < 4; i++)
        {
            if (_pips[i] == null) continue;
            bool on = i < lit;
            _pips[i].color = on ? (lit == 1 ? new Color(1f, 0.35f, 0.25f) : Contraption.Gold) : new Color(0.2f, 0.22f, 0.28f, solid ? 0.8f : 0.3f);
        }
    }

    static Sprite _pipS;
    static Sprite PipSprite => _pipS ??= Contraption.Tex(6, 6, (x, y) =>
    {
        float dx = x - 2.5f, dy = y - 2.5f; return dx * dx + dy * dy < 7.5f ? Color.white : Contraption.C;
    }, new Vector2(0.5f, 0.5f), 26);
}

public class StepPlatform : MonoBehaviour
{
    public Vector2 start, dir = Vector2.right;
    public float tile = 1f, phase;
    public int steps = 8;
    const float MOVE = 0.22f;   // share of a beat spent moving

    Rigidbody2D _rb; BoxCollider2D _col;
    readonly Collider2D[] _hits = new Collider2D[8];

    float Slot(int bi) { int n = Mathf.Max(1, steps), cyc = 2 * n, p = ((bi % cyc) + cyc) % cyc; return p <= n ? p : cyc - p; }
    /// tiles from the start at beat-time t
    public float U(float t)
    {
        float b = (t + phase) / Beat.LEN; int bi = Mathf.FloorToInt(b); float f = b - bi;
        float k = f < MOVE ? f / MOVE : 1f; k = k * k * (3f - 2f * k);
        return Mathf.Lerp(Slot(bi - 1), Slot(bi), k);   // the step taken ON beat bi
    }
    Vector2 At(float t) => start + dir * (tile * U(t));

    public void Init()
    {
        _col = GetComponent<BoxCollider2D>();
        _rb = GetComponent<Rigidbody2D>(); if (_rb == null) _rb = gameObject.AddComponent<Rigidbody2D>();
        _rb.bodyType = RigidbodyType2D.Kinematic; _rb.interpolation = RigidbodyInterpolation2D.Interpolate; _rb.useFullKinematicContacts = true;
        transform.position = (Vector3)At(Beat.T) + Vector3.forward * transform.position.z;
    }

    void FixedUpdate()
    {
        if (_rb == null) return;
        Vector2 target = At(Beat.T), delta = target - _rb.position;
        _rb.MovePosition(target);
        if (delta.sqrMagnitude < 1e-8f || _col == null) return;
        var b = _col.bounds;
        int n = Physics2D.OverlapBoxNonAlloc(new Vector2(b.center.x, b.max.y + 0.12f), new Vector2(b.size.x * 0.98f, 0.2f), 0f, _hits);
        for (int i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (h == null || h == _col || h.isTrigger) continue;
            var rrb = h.attachedRigidbody;
            if (rrb == null || rrb == _rb || rrb.bodyType != RigidbodyType2D.Dynamic) continue;
            if (rrb.linearVelocity.y > 0.5f) continue;            // jumping off — don't glue
            if (h.bounds.min.y < b.max.y - 0.15f) continue;        // beside, not on top
            rrb.position += dir.y != 0f ? new Vector2(0f, delta.y) : new Vector2(delta.x, 0f);
        }
    }

    /// dotted guide along the track: one tick per tile stop
    public static void Guide(Transform parent, Vector2 from, Vector2 dir, float tile, int steps, float y)
    {
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = from + dir * (tile * i);
            Contraption.Part(parent, "stepTick", TickSprite, new Vector3(p.x, dir.y != 0f ? p.y : y, 0.2f), Vector3.one, -1)
                .color = new Color(1f, 0.82f, 0.25f, i == 0 || i == steps ? 0.75f : 0.4f);
        }
    }

    static Sprite _tickS;
    static Sprite TickSprite => _tickS ??= Contraption.Tex(6, 6, (x, y) =>
    {
        float dx = x - 2.5f, dy = y - 2.5f; return dx * dx + dy * dy < 7.5f ? Color.white : Contraption.C;
    }, new Vector2(0.5f, 0.5f), 32);
}
