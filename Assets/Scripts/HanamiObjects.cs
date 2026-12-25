using System.Collections.Generic;
using UnityEngine;

/// Task 60 (Kris 25.12 01:41, flagship «Hanami Shrine»): new map-kit objects (MAP_LANGUAGE N1/N2/N3/N9 + conveyor).
///   NavSkip        marker: NavGraph never treats this collider as a standable surface (moving / vanishing things)
///   TrapdoorStart  (BlockType 38) the start balcony floor: solid through GET READY 3-2-1, drops away on GO (0.25 s fade)
///   TaikoBumper    (BlockType 39) a floating taiko drum: touch it and you are flung ~6 u away from its centre
///   FerrisWheel    (BlockType 40) a lantern Ferris wheel: level cabins you ride (one-way, they carry you), w = diameter,
///                                 speed = seconds per turn (default 14, + = counter-clockwise), distance = cabins (default 6)
///   SpinBlock      (BlockType 41) a solid lacquer box that snaps +90° on every beat (square → the top is always flat)
///   Conveyor       (BlockType 42) a belt floor: speed = u/s carried (+ right / - left)
public class NavSkip : MonoBehaviour { }

static class HanamiArt
{
    public static readonly Color Lac = new Color(0.86f, 0.20f, 0.20f), LacD = new Color(0.52f, 0.09f, 0.12f), Gold = new Color(1f, 0.80f, 0.32f),
        GoldD = new Color(0.72f, 0.48f, 0.14f), Ivory = new Color(0.99f, 0.95f, 0.86f), Ink = new Color(0.16f, 0.06f, 0.10f),
        Pink = new Color(1f, 0.70f, 0.80f), PinkD = new Color(0.90f, 0.45f, 0.60f), Teal = new Color(0.22f, 0.66f, 0.66f);
    static readonly Color C = new Color(0, 0, 0, 0);
    public static Color Clear => C;

    static Sprite _water;
    /// koi-pond water, 0.5 u wide x 8 u tall (pivot top, like LavaSprite): bright rim, teal body getting deeper, lily specks
    public static Sprite Water => _water ??= Contraption.Tex(8, 128, (x, y) =>
    {
        int d = 127 - y;
        if (d < 2) return new Color(0.85f, 1f, 1f, 0.95f);
        if (d < 4) return new Color(0.45f, 0.88f, 0.95f, 0.9f);
        float k = Mathf.Clamp01(d / 60f);
        var c = Color.Lerp(new Color(0.25f, 0.72f, 0.82f, 0.9f), new Color(0.08f, 0.35f, 0.5f, 0.95f), k);
        if ((d % 9 == 5) && ((x + d / 9) % 4 == 0)) c = Color.Lerp(c, Color.white, 0.25f);
        return c;
    }, new Vector2(0.5f, 1f), 16);
    static Sprite _drum, _ring, _cabin, _box, _belt, _trap, _spoke, _hub;
    /// taiko drum face: ivory skin, red tomoe ring, gold studs, dark rim (1 u across)
    public static Sprite Drum => _drum ??= Contraption.Tex(32, 32, (x, y) =>
    {
        float dx = x - 15.5f, dy = y - 15.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
        if (r > 15.6f) return C;
        if (r > 13.6f) { float a = Mathf.Atan2(dy, dx); return Mathf.Repeat(a / (Mathf.PI * 2f) * 12f, 1f) < 0.25f ? Gold : LacD; }
        if (r > 12.4f) return Ink;
        float ang = Mathf.Atan2(dy, dx);
        // three comma swirls (mitsudomoe-ish): a spiral band
        float sw = Mathf.Repeat(ang / (Mathf.PI * 2f) * 3f + r / 11f, 1f);
        if (r < 10.5f && r > 2.5f && sw < 0.32f) return Lac;
        if (r <= 2.5f) return Lac;
        return Ivory;
    }, new Vector2(0.5f, 0.5f), 32);
    /// thin circle outline 1 u across (scaled to the wheel)
    public static Sprite Ring => _ring ??= Contraption.Tex(256, 256, (x, y) =>
    {
        float dx = x - 127.5f, dy = y - 127.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
        if (r > 127f || r < 119f) return C;
        return r > 125f || r < 121f ? LacD : Lac;
    }, new Vector2(0.5f, 0.5f), 256);
    /// spoke: 1 u long from the hub (pivot left), red lacquer with a gold line
    public static Sprite Spoke => _spoke ??= Contraption.Tex(64, 6, (x, y) => y == 0 || y == 5 ? LacD : (y == 2 || y == 3) && x % 8 < 5 ? Gold : Lac,
        new Vector2(0f, 0.5f), 64);
    public static Sprite Hub => _hub ??= Contraption.Tex(24, 24, (x, y) =>
    {
        float dx = x - 11.5f, dy = y - 11.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
        if (d > 11.8f) return C;
        if (d > 9.5f) return GoldD;
        float a = Mathf.Atan2(dy, dx);
        if (d > 3f && Mathf.Repeat(a / (Mathf.PI * 2f) * 5f, 1f) < 0.5f && d < 8.5f) return Pink;
        return d < 3f ? Gold : Ivory;
    }, new Vector2(0.5f, 0.5f), 12);
    /// cabin 3.2 x 1.6 u: floor plank on the bottom (pivot = floor top), red walls, gold roof, paper window
    public static Sprite Cabin => _cabin ??= Contraption.Tex(64, 40, (x, y) =>
    {
        if (y < 8) return y < 2 ? LacD : (y < 4 ? GoldD : new Color(0.55f, 0.34f, 0.2f));   // the floor you stand on (0.4 u)
        if (y >= 34) return (x > 6 && x < 58) || y < 37 ? (y == 39 || y == 34 ? GoldD : Gold) : C;
        if (y >= 30) return x < 4 || x > 59 ? C : Lac;
        if (x < 4 || x > 59) return C;
        bool post = x < 8 || x > 55;
        if (post) return Lac;
        return C;   // open sides: you can see (and stand) inside
    }, new Vector2(0.5f, 8f / 40f), 20);
    /// sakura crate (1 u): red lacquer frame, gold corners, pink blossom in the middle
    public static Sprite Box => _box ??= Contraption.Tex(24, 24, (x, y) =>
    {
        bool edge = x < 2 || y < 2 || x > 21 || y > 21;
        bool corner = (x < 5 || x > 18) && (y < 5 || y > 18);
        if (corner) return Gold;
        if (edge) return LacD;
        float dx = x - 11.5f, dy = y - 11.5f, d = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
        float petal = 5.5f + 2.2f * Mathf.Cos(a * 5f);
        if (d < 2f) return Gold;
        if (d < petal) return d < petal - 1.2f ? Pink : PinkD;
        return x == 2 || y == 2 || x == 21 || y == 21 ? Lac : new Color(0.78f, 0.16f, 0.18f);
    }, new Vector2(0.5f, 0.5f), 24);
    /// belt tile 1 x 1 u: dark rubber with gold chevrons pointing right; 8 frames shifted 2 px each (the belt crawls)
    static Sprite[] _beltF;
    /// left = chevrons point left and crawl left (a tiled SpriteRenderer ignores flipX)
    public static Sprite BeltFrame(int f, bool left = false)
    {
        if (_beltF == null)
        {
            _beltF = new Sprite[16];
            for (int i = 0; i < 16; i++)
            {
                int sh = (i % 8) * 2; bool lf = i >= 8;
                _beltF[i] = Contraption.Tex(16, 16, (x, y) =>
                {
                    if (y > 13) return GoldD;
                    if (y < 2) return Ink;
                    int xx = lf ? x : 15 - x;                       // apex of the chevron toward the travel direction
                    int k = ((xx + sh) - Mathf.Abs(y - 8) + 64) & 15;   // and the pattern crawls that way as sh grows
                    return k < 4 ? Gold : new Color(0.24f, 0.16f, 0.2f);
                }, new Vector2(0.5f, 0.5f), 16);
            }
        }
        return _beltF[((f % 8) + 8) % 8 + (left ? 8 : 0)];
    }
    /// trapdoor pad tile 1 x 1: dark wood pad with a gold hinge line
    public static Sprite Trap => _trap ??= Contraption.Tex(16, 16, (x, y) =>
    {
        if (y > 13) return Gold;
        if (x == 0 || x == 15) return Ink;
        return y < 3 ? LacD : ((x + y) % 7 == 0 ? new Color(0.45f, 0.26f, 0.16f) : new Color(0.55f, 0.33f, 0.2f));
    }, new Vector2(0.5f, 0.5f), 16);
}

// ───────────────────────────── N1 TRAPDOOR START ─────────────────────────────
public class TrapdoorStart : MonoBehaviour
{
    BoxCollider2D _col; readonly List<SpriteRenderer> _art = new List<SpriteRenderer>(); float _fade = 1f; bool _open;

    public void Init(float w, float h)
    {
        _col = GetComponent<BoxCollider2D>();
        gameObject.AddComponent<NavSkip>();
        var sr = GetComponent<SpriteRenderer>(); if (sr != null) sr.enabled = false;
        int n = Mathf.Max(1, Mathf.RoundToInt(w / 1.5f)); float pw = w / n;
        for (int i = 0; i < n; i++)
        {
            var p = new GameObject("pad"); p.transform.SetParent(transform.parent, false);
            p.transform.position = new Vector3(transform.position.x - w * 0.5f + pw * (i + 0.5f), transform.position.y, -0.02f);
            p.transform.localScale = new Vector3(pw - 0.08f, h, 1f);
            var r = p.AddComponent<SpriteRenderer>(); r.sprite = HanamiArt.Trap; r.sortingOrder = 3;
            _art.Add(r);
        }
    }

    bool ShouldBeOpen()
    {
        var rm = RaceManager.Instance;
        if (rm == null) return true;
        return rm.IsRacing && !RaceManager.GateClosed;
    }

    void Update()
    {
        bool open = ShouldBeOpen();
        if (open != _open)
        {
            _open = open;
            if (_col != null) _col.enabled = !open;
            if (open && Camera.main != null && Mathf.Abs(Camera.main.transform.position.x - transform.position.x) < 30f) Sfx.Play("whoosh", 0.7f);
        }
        float target = open ? 0f : 1f;
        if (Mathf.Abs(_fade - target) < 0.001f) return;
        _fade = Mathf.MoveTowards(_fade, target, Time.deltaTime / 0.25f);
        for (int i = 0; i < _art.Count; i++)
        {
            var r = _art[i]; if (r == null) continue;
            r.color = new Color(1f, 1f, 1f, _fade);
            // pads swing down like doors (alternate hinges)
            r.transform.localRotation = Quaternion.Euler(0, 0, (1f - _fade) * 80f * (i % 2 == 0 ? -1f : 1f));
        }
    }
}

// ───────────────────────────── N9 TAIKO BUMPER ─────────────────────────────
public class TaikoBumper : MonoBehaviour
{
    public float radius = 0.8f, power = 12f;
    Vector2 _c; Transform _face; float _hitT = -9f;
    readonly Dictionary<RacerBody, float> _cd = new Dictionary<RacerBody, float>();

    public void Init(float diameter)
    {
        radius = Mathf.Max(0.5f, diameter * 0.5f); _c = transform.position;
        var f = Contraption.Part(transform, "drum", HanamiArt.Drum, Vector3.zero, Vector3.one * radius * 2f, 5);
        _face = f.transform;
        // side rim (the drum body peeking out below)
        var body = Contraption.Part(transform, "body", Contraption.Tex(4, 4, (x, y) => y == 3 ? HanamiArt.Gold : HanamiArt.LacD, new Vector2(0.5f, 1f), 4),
            new Vector3(0f, -radius * 0.25f, 0.01f), new Vector3(radius * 1.7f, radius * 0.95f, 1f), 4);
        body.transform.SetSiblingIndex(0);
    }

    void Update()
    {
        if (_face == null) return;
        float k = Mathf.Clamp01((Time.time - _hitT) / 0.25f);
        float s = 1f + Mathf.Sin(k * Mathf.PI) * 0.22f * (1f - k) + Mathf.Sin(Beat.T / Beat.LEN * Mathf.PI * 2f) * 0.025f;
        _face.localScale = Vector3.one * radius * 2f * s;
    }

    void FixedUpdate()
    {
        float reach = radius + 0.55f;
        foreach (var r in RacerBody.All)
        {
            if (r == null) continue;
            Vector2 p = (Vector2)r.transform.position - _c;
            if (p.sqrMagnitude > reach * reach) continue;
            if (_cd.TryGetValue(r, out var until) && Time.time < until) continue;
            Vector2 d = p.sqrMagnitude > 0.0004f ? p.normalized : Vector2.up;
            if (Mathf.Abs(d.y) < 0.25f) d.y = 0.25f;      // never a flat sideways shove: always a little hop
            if (d.y > 0.85f) d.x = (Mathf.Abs(p.x) > 0.02f ? Mathf.Sign(p.x) : (r.GetInstanceID() & 1) == 0 ? 1f : -1f) * 0.55f;   // T61: landed on top → off to a side (bots bounced on the onsen snowmen forever)
            d.Normalize();
            Contraption.Fling(r, d.x * power, Mathf.Max(d.y * power, d.y > 0f ? 7f : d.y * power), false);
            _cd[r] = Time.time + 0.35f; _hitT = Time.time;
            if (Camera.main != null && Vector2.Distance(Camera.main.transform.position, _c) < 16f) Sfx.Play("bounce", 0.55f, 0.06f, 0.15f);
        }
    }
}

// ───────────────────────────── N2 FERRIS WHEEL ─────────────────────────────
public class FerrisWheel : MonoBehaviour
{
    public float radius = 12f, period = 14f; public int cabins = 6;
    Vector2 _c; Transform _rotor;
    readonly List<Rigidbody2D> _cab = new List<Rigidbody2D>();
    readonly List<BoxCollider2D> _cabCol = new List<BoxCollider2D>();
    readonly Collider2D[] _hits = new Collider2D[12];
    const float CAB_W = 3.2f;

    public void Init(bool interactive)
    {
        _c = transform.position;
        var ring = Contraption.Part(transform, "rim", HanamiArt.Ring, new Vector3(0, 0, 0.05f), Vector3.one * radius * 2f, -2);
        var ring2 = Contraption.Part(transform, "rim2", HanamiArt.Ring, new Vector3(0, 0, 0.05f), Vector3.one * radius * 1.84f, -2);
        ring2.color = new Color(1f, 0.85f, 0.5f);
        _rotor = new GameObject("spokes").transform; _rotor.SetParent(transform, false); _rotor.localPosition = new Vector3(0, 0, 0.06f);
        int sp = Mathf.Max(cabins, 8);
        for (int i = 0; i < sp; i++)
        {
            var s = Contraption.Part(_rotor, "spoke", HanamiArt.Spoke, Vector3.zero, new Vector3(radius, 1.4f, 1f), -3);
            s.transform.localRotation = Quaternion.Euler(0, 0, 360f / sp * i);
        }
        // the A-frame legs down to the ground (visual)
        float legLen = Contraption.GroundBelow(_c + Vector2.down * 0.5f, radius * 3f) + 0.5f;
        if (legLen > 1f)
            for (int s = -1; s <= 1; s += 2)
            {
                var leg = Contraption.Part(transform, "leg", Contraption.Tex(4, 4, (x, y) => x == 0 || x == 3 ? HanamiArt.LacD : HanamiArt.Lac, new Vector2(0.5f, 1f), 4),
                    new Vector3(0, 0, 0.07f), new Vector3(0.7f, legLen / Mathf.Cos(18f * Mathf.Deg2Rad), 1f), -4);
                leg.transform.localRotation = Quaternion.Euler(0, 0, 18f * s);
            }
        Contraption.Part(transform, "hub", HanamiArt.Hub, new Vector3(0, 0, 0.04f), Vector3.one * 2.4f, -1);
        for (int i = 0; i < cabins; i++)
        {
            var go = new GameObject("cabin"); go.transform.SetParent(transform.parent, false);
            go.layer = LayerMask.NameToLayer("Ground") < 0 ? 0 : LayerMask.NameToLayer("Ground");
            go.transform.position = CabinPos(i, 0f);
            var art = go.AddComponent<SpriteRenderer>(); art.sprite = HanamiArt.Cabin; art.sortingOrder = 2;
            if (!interactive) continue;
            var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(CAB_W / 3.2f * 3.2f, 0.4f); bc.offset = new Vector2(0f, -0.2f);
            bc.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>(); eff.useOneWay = true; eff.surfaceArc = 160f;
            var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.interpolation = RigidbodyInterpolation2D.Interpolate; rb.useFullKinematicContacts = true;
            go.AddComponent<NavSkip>();
            _cab.Add(rb); _cabCol.Add(bc);
        }
    }

    float Angle(float t) => t / Mathf.Max(2f, Mathf.Abs(period)) * Mathf.PI * 2f * Mathf.Sign(period == 0 ? 1 : period);
    /// cabin floor top position
    Vector3 CabinPos(int i, float t)
    {
        float a = Angle(t) + Mathf.PI * 2f / cabins * i - Mathf.PI * 0.5f;
        return new Vector3(_c.x + Mathf.Cos(a) * radius, _c.y + Mathf.Sin(a) * radius, 0f);
    }

    void Update()
    {
        if (_rotor != null) _rotor.localRotation = Quaternion.Euler(0, 0, Angle(Beat.T) * Mathf.Rad2Deg);
    }

    void FixedUpdate()
    {
        float t = Beat.T;
        for (int i = 0; i < _cab.Count; i++)
        {
            var rb = _cab[i]; if (rb == null) continue;
            Vector2 target = CabinPos(i, t);
            Vector2 delta = target - rb.position;
            rb.MovePosition(target);
            if (delta.sqrMagnitude < 1e-8f || delta.sqrMagnitude > 4f) continue;
            // carry riders standing on the floor
            var center = new Vector2(rb.position.x, rb.position.y + 0.12f);
            int n = Physics2D.OverlapBoxNonAlloc(center, new Vector2(CAB_W * 0.96f, 0.24f), 0f, _hits);
            for (int k = 0; k < n; k++)
            {
                var h = _hits[k];
                if (h == null || h.isTrigger || h == _cabCol[i]) continue;
                var rr = h.attachedRigidbody;
                if (rr == null || rr == rb || rr.bodyType != RigidbodyType2D.Dynamic) continue;
                if (rr.linearVelocity.y - delta.y / Time.fixedDeltaTime > 1.5f) continue;   // jumping off
                if (h.bounds.min.y < rb.position.y - 0.25f) continue;
                rr.position += new Vector2(delta.x, Mathf.Max(delta.y, 0f) + Mathf.Min(delta.y, 0f));
            }
        }
    }
}

// ───────────────────────────── N3 SPIN BLOCK ─────────────────────────────
public class SpinBlock : MonoBehaviour
{
    Transform _art; Vector2 _c; float _size; int _dir = 1;
    public void Init(float size, int dir)
    {
        _size = size; _dir = dir >= 0 ? 1 : -1; _c = transform.position;
        var sr = GetComponent<SpriteRenderer>(); if (sr != null) sr.enabled = false;
        var a = new GameObject("box"); a.transform.SetParent(transform.parent, false);
        a.transform.position = new Vector3(_c.x, _c.y, -0.02f); a.transform.localScale = new Vector3(size, size, 1f);
        var r = a.AddComponent<SpriteRenderer>(); r.sprite = HanamiArt.Box; r.sortingOrder = 3;
        _art = a.transform;
    }
    void Update()
    {
        if (_art == null || !BeatCull.Visible(_c, _size + 1f)) return;
        float ph = Beat.Phase; int idx = Beat.Index;
        float k = Mathf.Clamp01(ph / 0.22f); k = 1f - (1f - k) * (1f - k) * (1f - k);   // ease-out snap at the start of every beat
        float ang = (idx - 1 + k) * 90f * _dir;
        _art.localRotation = Quaternion.Euler(0, 0, -ang);
        // corners poke out mid-snap: a little squash so it reads as a hop
        float pop = Mathf.Sin(k * Mathf.PI) * 0.08f;
        _art.localScale = new Vector3(_size * (1f - pop), _size * (1f - pop), 1f);
    }
}

// ───────────────────────────── CONVEYOR ─────────────────────────────
public class Conveyor : MonoBehaviour
{
    public float speed = 2.5f;
    BoxCollider2D _col; SpriteRenderer _belt; readonly Collider2D[] _hits = new Collider2D[16];
    public void Init(float w, float h)
    {
        _col = GetComponent<BoxCollider2D>();
        var sr = GetComponent<SpriteRenderer>(); if (sr != null) sr.enabled = false;
        var b = new GameObject("belt"); b.transform.SetParent(transform.parent, false);
        b.transform.position = new Vector3(transform.position.x, transform.position.y, -0.02f);
        _belt = b.AddComponent<SpriteRenderer>(); _belt.sprite = HanamiArt.BeltFrame(0, speed < 0f); _belt.drawMode = SpriteDrawMode.Tiled;
        _belt.size = new Vector2(w, h); _belt.sortingOrder = 2;
        _c = transform.position; _w = w;
    }
    Vector2 _c; float _w; int _f = -1;
    void Update()
    {
        if (_belt == null || !BeatCull.Visible(_c, _w * 0.5f + 1f)) return;
        int f = Mathf.FloorToInt(Time.time * Mathf.Abs(speed) * 8f);   // 8 frames per 1 u of belt travel
        if (f != _f) { _f = f; _belt.sprite = HanamiArt.BeltFrame(f, speed < 0f); }
    }
    void FixedUpdate()
    {
        if (_col == null) return;
        var b = _col.bounds;
        int n = Physics2D.OverlapBoxNonAlloc(new Vector2(b.center.x, b.max.y + 0.12f), new Vector2(b.size.x * 0.98f, 0.2f), 0f, _hits);
        for (int i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (h == null || h == _col || h.isTrigger) continue;
            var rr = h.attachedRigidbody;
            if (rr == null || rr.bodyType != RigidbodyType2D.Dynamic || rr.linearVelocity.y > 0.5f) continue;
            if (h.bounds.min.y < b.max.y - 0.15f) continue;
            rr.position += new Vector2(speed * Time.fixedDeltaTime, 0f);
        }
    }
}
