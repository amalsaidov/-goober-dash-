using System.Collections.Generic;
using UnityEngine;

/// Match 2.0 M10–M13 — physics contraptions (hand-placed in map scripts, Docs/handmaps/contraptions.py).
///   Barrier  (BlockType 20): a striped boom lying on the floor; every `distance` s it SNAPS UP and flings whoever stands
///                            on it up + toward its free end (pivot on the left when speed >= 0). Telegraphs with a lamp.
///   Seesaw   (BlockType 21): a solid plank on a fulcrum; tilts under the riders' weight, springs back level; a hard
///                            landing on one end catapults the riders on the other end.
///   Windmill (BlockType 22): 2–4 lacquered arms turning around a hub (speed = rad/s, + = counter-clockwise);
///                            an arm that hits you bats you along its swing (carries / knocks back, never kills).
///   Pusher   (BlockType 23): a piston in a housing that punches out on a rhythm (period + phase) and shoves whoever its
///                            head meets along the stroke; a row of them with stepped phases = a "ride the beat" alley.
/// Barrier and Windmill have NO colliders (NavGraph routes over the floor under them, bots just get flung and re-plan);
/// the seesaw is a normal Ground-layer box that is level while the graph is built, so it's a plain surface for bots.
/// Bot helper: Windmill.Danger (like SawBlade.Danger) — bots wait for a gap before jumping / walking into the arms.
public static class Contraption
{
    public const float HALF_H = 0.69f, HALF_W = 0.44f;   // racer body (matches NavGraph)

    /// Fling a racer: vertical speed + a horizontal shove the controllers add to their run speed.
    public static void Fling(RacerBody r, float vx, float vy, bool hurt = false)
    {
        var rb = r.Rb; if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) return;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, vy);
        r.ExtVx = Mathf.Clamp(vx, -12f, 12f);
        if (hurt && r.TryGetComponent<CharacterRunner>(out var cr)) cr.Hurt(0.25f);
        if (r.IsHuman) { Sfx.Play(hurt ? "bonk" : "bounce", 0.8f); CameraFollow.Instance?.Shake(0.1f, 0.12f); }
    }

    /// Distance down to the first SOLID Ground-layer collider (spike/checkpoint triggers share the layer), or 0.
    public static float GroundBelow(Vector2 from, float max, Collider2D ignore = null)
    {
        foreach (var h in Physics2D.RaycastAll(from, Vector2.down, max, LayerMask.GetMask("Ground")))
            if (h.collider != null && !h.collider.isTrigger && h.collider != ignore) return h.distance;
        return 0f;
    }

    public static Sprite Tex(int W, int H, System.Func<int, int, Color> px, Vector2 pivot, float ppu)
    {
        var t = new Texture2D(W, H) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) t.SetPixel(x, y, px(x, y));
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, W, H), pivot, ppu);
    }

    public static SpriteRenderer Part(Transform parent, string name, Sprite s, Vector3 localPos, Vector3 scale, int order)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos; go.transform.localScale = scale;
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sortingOrder = order;
        return sr;
    }

    static readonly Color Clear = new Color(0, 0, 0, 0);
    public static readonly Color Lacquer = new Color(0.80f, 0.17f, 0.18f), LacquerDark = new Color(0.45f, 0.08f, 0.10f),
                                 Gold = new Color(0.98f, 0.78f, 0.30f), Wood = new Color(0.62f, 0.42f, 0.25f),
                                 WoodDark = new Color(0.38f, 0.24f, 0.14f), Stone = new Color(0.50f, 0.48f, 0.55f),
                                 StoneDark = new Color(0.30f, 0.28f, 0.34f), Ivory = new Color(0.97f, 0.93f, 0.85f);
    public static Color C => Clear;
}

// ───────────────────────────────── M10 BARRIER ─────────────────────────────────
public class BarrierBoom : MonoBehaviour
{
    public float length = 4.5f, period = 2.4f, phase;
    public string pattern = "";          // U68 beat pattern ("x...x.x."), empty = every `period`
    public int dir = 1;                  // +1: pivot on the left, flings to the right
    public static readonly List<BarrierBoom> All = new List<BarrierBoom>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }
    const float SNAP = 0.2f, HOLD = 0.55f, LOWER = 0.8f, TELL = Beat.LEN, UP_DEG = 72f;   // U69: tells exactly one beat ahead
    Transform _boom; SpriteRenderer _lamp; Vector2 _pivot; float _floorY;
    readonly HashSet<RacerBody> _flung = new HashSet<RacerBody>();
    int _cycle = -1;

    public void Init(Vector2 pivot, float floorY)
    {
        _pivot = pivot; _floorY = floorY;
        transform.position = pivot;
        _boom = Contraption.Part(transform, "boom", BoomSprite, Vector3.zero, new Vector3(length * dir, 1f, 1f), 3).transform;
        Contraption.Part(transform, "post", PostSprite, new Vector3(-0.15f * dir, 0f, 0f), Vector3.one, 4);
        _lamp = Contraption.Part(transform, "lamp", LampSprite, new Vector3(-0.15f * dir, 0.55f, 0f), Vector3.one, 5);
    }

    float Angle(float c)   // degrees above the floor at cycle time c
    {
        if (c < SNAP) { float k = c / SNAP; return UP_DEG * (1f - (1f - k) * (1f - k)); }
        if (c < SNAP + HOLD) return UP_DEG;
        if (c < SNAP + HOLD + LOWER) { float k = (c - SNAP - HOLD) / LOWER; return UP_DEG * (1f - k * k * (3f - 2f * k)); }
        return 0f;
    }

    void FixedUpdate()
    {
        if (_boom == null) return;
        Beat.Cycle(pattern, period, phase, Beat.T, out float c, out float until, out int cyc);
        if (cyc != _cycle) { _cycle = cyc; _flung.Clear(); }
        float a = Angle(c);
        _boom.localRotation = Quaternion.Euler(0, 0, a * dir);
        bool tell = until < TELL && c > SNAP + HOLD;
        _lamp.color = tell ? (Mathf.Repeat(until * 10f, 1f) < 0.5f ? new Color(1f, 0.25f, 0.2f) : Color.white) : (a > 1f ? new Color(1f, 0.85f, 0.3f) : new Color(0.5f, 0.5f, 0.5f));
        if (tell) _boom.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(c * 70f) * 1.2f * dir);   // rattles before it fires
        if (c >= SNAP + 0.04f) return;
        // snapping up: everyone on / over the swept sector gets flung (stronger near the free end)
        float swept = a + 12f;
        foreach (var r in RacerBody.All)
        {
            if (r == null || _flung.Contains(r)) continue;
            Vector2 feet = (Vector2)r.transform.position + Vector2.down * Contraption.HALF_H;
            Vector2 d = feet - _pivot; d.x *= dir;
            if (d.x < -0.3f || d.x > length + 0.3f || d.y < -0.35f || d.y > 1.4f) continue;
            float ang = Mathf.Atan2(Mathf.Max(0f, d.y - 0.3f), Mathf.Max(0.01f, d.x)) * Mathf.Rad2Deg;
            if (ang > swept) continue;
            _flung.Add(r);
            // U72: a catapult that always lands ~6 u past the free end (clears the spike strip after it on every map),
            // instead of a fixed push that dropped riders from the middle of the boom right onto the spikes
            float range = Mathf.Max(0f, length - d.x) + 6f;
            Contraption.Fling(r, dir * Mathf.Clamp(range / 0.8f, 7f, 15f), 14f);
        }
    }

    /// U72 bots: walking `moveDir` at `speed` from feet, would I still be on this boom when it next snaps? (only asked
    /// from the approach, so nobody freezes on the boom itself)
    public static bool WillSnapOn(Vector2 feet, int moveDir, float speed)
    {
        foreach (var b in All)
        {
            if (b == null || b._boom == null || moveDir != b.dir) continue;
            if (feet.y < b._floorY - 0.3f || feet.y > b._floorY + 1.6f) continue;
            float rel = (feet.x - b._pivot.x) * b.dir;
            if (rel < -1.6f || rel > -0.2f) continue;                       // only on the approach
            Beat.Cycle(b.pattern, b.period, b.phase, Beat.T, out _, out float until, out _);
            float cross = (b.length + 0.6f - rel) / Mathf.Max(3f, speed) + 0.15f;   // real seconds on the boom
            if (until / Beat.K < cross) return true;
        }
        return false;
    }

    static Sprite _boomS, _postS, _lampS;
    // boom: 1 u long (scaled to length), 0.3 u thick, pivot at the left end; red/ivory stripes + gold cap
    static Sprite BoomSprite => _boomS ??= Contraption.Tex(32, 10, (x, y) =>
    {
        if (y == 0 || y == 9) return Contraption.LacquerDark;
        if (x >= 30) return Contraption.Gold;
        return ((x / 4) % 2 == 0) ? Contraption.Lacquer : Contraption.Ivory;
    }, new Vector2(0f, 0.15f), 32);
    static Sprite PostSprite => _postS ??= Contraption.Tex(10, 22, (x, y) =>
    {
        if (y < 3) return x > 0 && x < 9 ? Contraption.StoneDark : Contraption.C;
        if (x < 2 || x > 7) return Contraption.C;
        return y > 18 ? Contraption.Gold : (x == 2 ? Contraption.WoodDark : Contraption.Wood);
    }, new Vector2(0.5f, 0.12f), 20);
    static Sprite LampSprite => _lampS ??= Contraption.Tex(6, 6, (x, y) =>
    {
        float dx = x - 2.5f, dy = y - 2.5f; return dx * dx + dy * dy < 7.5f ? Color.white : Contraption.C;
    }, new Vector2(0.5f, 0.5f), 24);
}

// ───────────────────────────────── M11 SEESAW ─────────────────────────────────
[RequireComponent(typeof(BoxCollider2D))]
public class Seesaw : MonoBehaviour
{
    public float maxTilt = 10f;
    Rigidbody2D _rb; float _ang, _w, _half, _thick; Vector2 _c;
    readonly Dictionary<RacerBody, float> _lastVy = new Dictionary<RacerBody, float>();
    readonly List<RacerBody> _riders = new List<RacerBody>();
    readonly List<float> _offs = new List<float>();

    void Start()
    {
        _c = transform.position; _w = transform.localScale.x; _half = _w * 0.5f; _thick = transform.localScale.y;
        _rb = gameObject.AddComponent<Rigidbody2D>();
        _rb.bodyType = RigidbodyType2D.Kinematic; _rb.interpolation = RigidbodyInterpolation2D.Interpolate; _rb.useFullKinematicContacts = true;
        // fulcrum: a stone wedge from under the plank's centre down to the ground below it
        Vector2 bot = _c + Vector2.down * (_thick * 0.5f);
        float d = Contraption.GroundBelow(bot, 12f, GetComponent<Collider2D>());
        float hgt = d > 0.3f ? d : 1.125f;
        var f = new GameObject("fulcrum"); f.transform.SetParent(transform.parent, false);
        f.transform.position = bot; f.transform.localScale = new Vector3(Mathf.Clamp(hgt / 1.125f, 1f, 1.6f), hgt / 1.125f, 1f);
        var fsr = f.AddComponent<SpriteRenderer>(); fsr.sprite = FulcrumSprite; fsr.sortingOrder = 2;
    }
    float _omega;   // deg/s

    void FixedUpdate()
    {
        if (_rb == null) return;
        float dt = Time.fixedDeltaTime;
        _riders.Clear(); _offs.Clear();
        float torque = 0f, rad = _ang * Mathf.Deg2Rad, cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
        foreach (var r in RacerBody.All)
        {
            if (r == null || r.Rb == null) continue;
            Vector2 p = (Vector2)r.transform.position - _c;
            if (Mathf.Abs(p.x) > _half + 1.5f || Mathf.Abs(p.y) > 3f) { _lastVy.Remove(r); continue; }
            float vy = r.Rb.linearVelocity.y;
            Vector2 feet = p + Vector2.down * Contraption.HALF_H;
            float lx = feet.x * cs + feet.y * sn, ly = -feet.x * sn + feet.y * cs;     // into the plank's frame
            bool on = Mathf.Abs(lx) <= _half + 0.15f && ly > _thick * 0.5f - 0.2f && ly < _thick * 0.5f + 0.3f && vy < 0.6f;
            if (on)
            {
                _riders.Add(r); _offs.Add(lx);
                torque -= lx;                                   // weight on the right end → clockwise (negative z)
                float prev = _lastVy.TryGetValue(r, out var pv) ? pv : 0f;
                if (prev < -9f && Mathf.Abs(lx) > _half * 0.35f)
                {   // hard landing on an end: the plank slams down there and the other end catapults its riders
                    _omega = -Mathf.Sign(lx) * Mathf.Min(260f, -prev * 14f);
                    float launch = Mathf.Clamp(9f + -prev * 0.45f, 11f, 18f);
                    _pendingLaunch = launch; _pendingSide = -Mathf.Sign(lx);
                    if (r.IsHuman) Sfx.Play("land", 0.9f);
                }
            }
            _lastVy[r] = vy;
        }
        if (_pendingLaunch > 0f)
        {   // catapult everyone standing on the rising end (outer 65 %)
            for (int i = 0; i < _riders.Count; i++)
                if (Mathf.Sign(_offs[i]) == _pendingSide && Mathf.Abs(_offs[i]) > _half * 0.35f)
                    Contraption.Fling(_riders[i], _pendingSide * 3.5f, _pendingLaunch);
            _pendingLaunch = 0f;
        }
        // tilt: weight torque, a spring back to level, damping; hard stops at ±maxTilt
        float acc = torque * 55f - _ang * 9f - _omega * 3.2f;
        _omega += acc * dt;
        _ang += _omega * dt;
        if (Mathf.Abs(_ang) > maxTilt) { _ang = Mathf.Sign(_ang) * maxTilt; _omega *= -0.15f; }
        _rb.MoveRotation(_ang);
    }
    float _pendingLaunch, _pendingSide;

    public static void Dress(GameObject plank)
    {   // fulcrum (a stone wedge under the centre) + wooden plank art with gold end bands
        var sr = plank.GetComponent<SpriteRenderer>();
        if (sr != null) { sr.sprite = PlankSprite; sr.color = Color.white; sr.sortingOrder = 3; }
    }
    static Sprite _plankS, _fulS;
    static Sprite PlankSprite => _plankS ??= Contraption.Tex(48, 48, (x, yy) =>
    {
        int y = yy / 8;   // 48 x 6 pixel art stored as a square 1 x 1 u sprite (the block scale stretches it to w x h)
        if (x < 3 || x > 44) return Contraption.Gold;
        if (y == 0) return Contraption.WoodDark;
        if (y == 5) return new Color(0.80f, 0.58f, 0.36f);
        return (x % 12 == 0) ? Contraption.WoodDark : Contraption.Wood;
    }, new Vector2(0.5f, 0.5f), 48);
    static Sprite FulcrumSprite => _fulS ??= Contraption.Tex(20, 18, (x, y) =>
    {
        float half = (18 - y) * 0.55f;           // wedge: wide base, point on top
        if (Mathf.Abs(x - 9.5f) > half) return Contraption.C;
        if (y >= 15) return Contraption.Gold;
        return Mathf.Abs(x - 9.5f) > half - 1.2f ? Contraption.StoneDark : Contraption.Stone;
    }, new Vector2(0.5f, 1f), 16);
}

// ───────────────────────────────── M12 WINDMILL ─────────────────────────────────
public class Windmill : MonoBehaviour
{
    public float radius = 2.6f, thick = 0.45f, omega = 2f;   // rad/s, + = counter-clockwise (the bottom moves right)
    public int arms = 2;
    /// MAPS3 CrossMill (kappa whirlpool): snapBeats > 0 = hold, creak for the last beat, then snap +90° in 0.35 s every
    /// snapBeats beats (snapPhase = offset in beats). Rest pose is always "+"; the swing during the snap knocks you off.
    public float snapBeats, snapPhase;
    public static readonly List<Windmill> All = new List<Windmill>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }
    Transform _rotor; Vector2 _c;
    readonly Dictionary<RacerBody, float> _cd = new Dictionary<RacerBody, float>();

    public void Init()
    {
        _c = transform.position;
        _rotor = new GameObject("rotor").transform; _rotor.SetParent(transform, false);
        for (int i = 0; i < arms; i++)
        {
            var arm = Contraption.Part(_rotor, "arm", ArmSprite, Vector3.zero, new Vector3(radius, thick / 0.4f, 1f), 4);
            arm.transform.localRotation = Quaternion.Euler(0, 0, 360f / arms * i);
        }
        Contraption.Part(transform, "hub", HubSprite, new Vector3(0, 0, -0.01f), Vector3.one, 5);
    }

    void Start()
    {   // a wooden mast from the hub down to whatever ground is below (visual only; built after every block exists)
        float len = Contraption.GroundBelow(_c + Vector2.down * 0.3f, 14f) + 0.3f;
        if (len > 0.5f) Contraption.Part(transform, "mast", MastSprite, Vector3.zero, new Vector3(1f, len, 1f), 1);
    }
    static Sprite _mastS;
    static Sprite MastSprite => _mastS ??= Contraption.Tex(8, 8, (x, y) =>
        x < 2 || x > 5 ? Contraption.C : (x == 2 ? Contraption.WoodDark : (y % 4 == 0 ? Contraption.WoodDark : Contraption.Wood)),
        new Vector2(0.5f, 1f), 8);   // 1 x 1 u (0.5 u wide wood), pivot top → scaled down to the ground

    float AngleAt(float t)
    {
        if (snapBeats <= 0f) return MusicSections.Spin(t) * omega * Mathf.Rad2Deg;   // U71: 1.5× in the drop
        float p = snapBeats * Beat.LEN, tt = t + snapPhase * Beat.LEN;
        float n = Mathf.Floor(tt / p), ph = tt - n * p;
        float k = Mathf.Clamp01(ph / (0.35f * Beat.BASE_K)); k = 1f - (1f - k) * (1f - k) * (1f - k);
        float a = (n + k) * 90f * Mathf.Sign(omega);
        if (ph > p - Beat.LEN) a += Mathf.Sin((ph - (p - Beat.LEN)) * 40f) * 4f;   // 1-beat creak wind-up
        return a;
    }

    // U74: off-screen = no transform work (hits are computed from the angle maths in FixedUpdate, not the sprites)
    void Update() { if (_rotor != null && BeatCull.Visible(_c, radius + 1f)) _rotor.localRotation = Quaternion.Euler(0, 0, AngleAt(Beat.T)); }

    void FixedUpdate()
    {
        if (_rotor == null) return;
        float a0 = AngleAt(Beat.T), reach = thick * 0.5f + 0.45f;
        foreach (var r in RacerBody.All)
        {
            if (r == null) continue;
            Vector2 p = (Vector2)r.transform.position - _c;
            if (p.sqrMagnitude > (radius + 1.2f) * (radius + 1.2f)) continue;
            if (_cd.TryGetValue(r, out var until) && Time.time < until) continue;
            for (int i = 0; i < arms; i++)
            {
                float a = (a0 + 360f / arms * i) * Mathf.Deg2Rad;
                Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float along = Vector2.Dot(p, u), perp = u.x * p.y - u.y * p.x;
                if (along < 0.2f || along > radius + 0.25f || Mathf.Abs(perp) > reach + 0.25f) continue;
                // swing direction at the contact point (tangent of the turning arm)
                Vector2 tan = new Vector2(-u.y, u.x) * Mathf.Sign(omega);
                float spd = Mathf.Clamp(4f + Mathf.Abs(omega) * along * 1.4f, 6f, 10f);
                Vector2 v = tan * spd;
                float vy = v.y > -2f ? Mathf.Max(v.y, 6f) : v.y;
                Contraption.Fling(r, v.x * 0.85f, vy, true);
                _cd[r] = Time.time + 0.45f;
                break;
            }
        }
    }

    /// Is p inside some windmill's sweep circle? (a bot already under the rotor keeps going instead of waiting in it)
    public static bool Inside(Vector2 p)
    {
        foreach (var w in All) if (w != null && (p - w._c).sqrMagnitude < (w.radius + 0.4f) * (w.radius + 0.4f)) return true;
        return false;
    }

    /// Bots: will an arm pass within `rad` of `p` during the next `horizon` seconds?
    public static bool Danger(Vector2 p, float rad, float horizon)
    {
        foreach (var w in All)
        {
            if (w == null || w._rotor == null) continue;
            Vector2 d = p - w._c; float dist = d.magnitude;
            if (dist > w.radius + rad || dist < 0.01f) continue;
            float pa = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            float win = Mathf.Rad2Deg * Mathf.Asin(Mathf.Clamp01((rad + w.thick * 0.5f) / Mathf.Max(dist, rad + 0.01f)));
            for (float t = 0f; t <= horizon; t += 0.05f)
            {
                float a0 = w.AngleAt(Beat.Ahead(t));
                for (int i = 0; i < w.arms; i++)
                    if (Mathf.Abs(Mathf.DeltaAngle(a0 + 360f / w.arms * i, pa)) < win) return true;
            }
        }
        return false;
    }

    static Sprite _armS, _hubS;
    // arm: 1 u long from the hub, 0.4 u thick; wooden spar + red lacquer paddle on the outer half with a gold rim
    static Sprite ArmSprite => _armS ??= Contraption.Tex(40, 16, (x, y) =>
    {
        bool spar = y >= 6 && y <= 9;
        if (x >= 18)
        {
            if (x >= 38 || y == 0 || y == 15) return Contraption.Gold;
            return y < 2 || y > 13 ? Contraption.LacquerDark : Contraption.Lacquer;
        }
        return spar ? (y == 6 ? Contraption.WoodDark : Contraption.Wood) : Contraption.C;
    }, new Vector2(0f, 0.5f), 40);
    static Sprite HubSprite => _hubS ??= Contraption.Tex(16, 16, (x, y) =>
    {
        float dx = x - 7.5f, dy = y - 7.5f, d2 = dx * dx + dy * dy;
        if (d2 > 56f) return Contraption.C;
        if (d2 < 6f) return Contraption.Gold;
        return d2 > 40f ? Contraption.StoneDark : Contraption.Stone;
    }, new Vector2(0.5f, 0.5f), 18);
}

// ───────────────────────────────── M13 PUSHER ─────────────────────────────────
/// Block = the whole stroke envelope (housing + fully extended head). Long side = stroke axis.
///   horizontal (w >= h): speed > 0 punches RIGHT (housing at the left end), < 0 punches LEFT
///   vertical   (h >  w): speed > 0 punches UP (housing at the bottom), < 0 punches DOWN (housing at the top)
///   |speed| = period in s (default 2.4), distance = phase offset in s (stagger a row for a rhythm).
public class Pusher : MonoBehaviour
{
    public Vector2 dir = Vector2.right;   // punch direction (unit axis)
    public float stroke = 3f, thick = 1f, period = 2.4f, phase;
    public string pattern = "";          // U68 beat pattern, empty = every `period`
    public static readonly List<Pusher> All = new List<Pusher>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }
    public const float HOUSING = 0.8f, TELL = Beat.LEN, OUT = 0.13f, HOLD = 0.45f, BACK = 0.5f;
    Transform _head, _rod; SpriteRenderer _lamp; Vector2 _base;   // _base = the housing's face (rod root)
    readonly Dictionary<RacerBody, float> _cd = new Dictionary<RacerBody, float>();

    public void Init(Vector2 housingCentre)
    {
        transform.position = housingCentre;
        _base = housingCentre + dir * (HOUSING * 0.5f);
        float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        var body = new GameObject("piston").transform; body.SetParent(transform, false);
        body.localRotation = Quaternion.Euler(0, 0, ang);
        _rod = Contraption.Part(body, "rod", RodSprite, new Vector3(HOUSING * 0.5f, 0, 0), new Vector3(0.01f, thick * 0.35f, 1f), 3).transform;
        _head = Contraption.Part(body, "head", HeadSprite, new Vector3(HOUSING * 0.5f, 0, 0), new Vector3(1f, thick, 1f), 4).transform;
        Contraption.Part(body, "housing", HousingSprite, Vector3.zero, new Vector3(HOUSING, thick + 0.3f, 1f), 5);
        _lamp = Contraption.Part(transform, "lamp", LampSprite, Vector3.zero, Vector3.one, 6);
    }

    /// head extension 0..1 at absolute time t
    public float Ext(float t)
    {
        Beat.Cycle(pattern, period, phase, t, out float c, out _, out _);
        if (c < OUT) { float k = c / OUT; return 1f - (1f - k) * (1f - k); }
        if (c < OUT + HOLD) return 1f;
        if (c < OUT + HOLD + BACK) { float k = (c - OUT - HOLD) / BACK; return 1f - k * k * (3f - 2f * k); }
        return 0f;
    }
    bool Telling(float t) { Beat.Cycle(pattern, period, phase, t, out float c, out float until, out _); return until < TELL && c > OUT + HOLD; }

    /// world rectangle covered by rod + head at extension e (min/max corners)
    void Rect(float e, out Vector2 lo, out Vector2 hi)
    {
        Vector2 a = _base, b = _base + dir * (stroke * e + 0.35f);   // the head is 0.35 u deep even when retracted
        Vector2 side = new Vector2(Mathf.Abs(dir.y), Mathf.Abs(dir.x)) * (thick * 0.5f);
        lo = Vector2.Min(a, b) - side; hi = Vector2.Max(a, b) + side;
    }

    void Update()
    {
        if (_head == null || !BeatCull.Visible(transform.position, stroke + 1.5f)) return;   // U74: visuals only on screen
        float t = Beat.T, e = Ext(t);
        bool tell = Telling(t);
        float jit = tell ? Mathf.Sin(t * 80f) * (0.04f + 0.04f * MusicSections.DropK) : 0f;   // U71: harder tell in the drop
        _head.localPosition = new Vector3(HOUSING * 0.5f + stroke * e + jit, 0, 0);
        _rod.localScale = new Vector3(Mathf.Max(0.01f, stroke * e + jit), _rod.localScale.y, 1f);
        _lamp.color = tell ? (Mathf.Repeat(t * (10f + 6f * MusicSections.DropK), 1f) < 0.5f ? new Color(1f, 0.25f, 0.2f) : Color.white) : (e > 0.02f ? new Color(1f, 0.85f, 0.3f) : new Color(0.45f, 0.45f, 0.5f));
    }

    void FixedUpdate()
    {
        if (_head == null) return;
        float t = Beat.T, e = Ext(t), e0 = Ext(t - Time.fixedDeltaTime * Beat.K);
        if (e < 0.02f && e0 < 0.02f) return;
        bool punching = e > e0 + 0.001f;
        Rect(Mathf.Max(e, e0), out var lo, out var hi);
        foreach (var r in RacerBody.All)
        {
            if (r == null) continue;
            Vector2 p = r.transform.position;
            if (p.x + Contraption.HALF_W < lo.x || p.x - Contraption.HALF_W > hi.x || p.y + Contraption.HALF_H < lo.y || p.y - Contraption.HALF_H > hi.y) continue;
            if (_cd.TryGetValue(r, out var until) && Time.time < until) continue;
            _cd[r] = Time.time + 0.35f;
            if (dir.y == 0f)
            {   // sideways punch: shoved hard along the stroke, a little hop so the floor doesn't eat it
                Contraption.Fling(r, dir.x * (punching ? 12f : 7f), punching ? 7f : 4f, punching);
            }
            else if (dir.y > 0f) Contraption.Fling(r, r.Rb != null ? r.Rb.linearVelocity.x * 0.5f : 0f, punching ? 17f : 9f, false);   // floor piston: a launch
            else
            {   // ceiling stomper: knocked out of the column (whichever side you're on), never squashed
                float sx = Mathf.Sign(p.x - transform.position.x + 0.001f);
                Contraption.Fling(r, sx * (punching ? 9f : 6f), 3f, punching);
            }
        }
    }

    /// Bots: is p (with radius rad) inside the head's sweep at any moment of the next `horizon` seconds?
    public static bool Danger(Vector2 p, float rad, float horizon)
    {
        foreach (var w in All)
        {
            if (w == null || w._head == null) continue;
            w.Rect(1f, out var lo, out var hi);
            if (p.x + rad < lo.x || p.x - rad > hi.x || p.y + rad < lo.y || p.y - rad > hi.y) continue;   // outside the full stroke
            for (float t = 0f; t <= horizon; t += 0.05f)
            {
                float e = w.Ext(Beat.Ahead(t));
                if (w.Telling(Beat.Ahead(t))) e = Mathf.Max(e, 0.15f);
                if (e < 0.05f) continue;   // M16: a resting head hurts nobody (a floor piston's head sits right in the walking lane)
                w.Rect(e, out lo, out hi);
                if (!(p.x + rad < lo.x || p.x - rad > hi.x || p.y + rad < lo.y || p.y - rad > hi.y)) return true;
            }
        }
        return false;
    }

    /// Already inside some stroke envelope → keep going rather than freeze under the piston.
    public static bool Inside(Vector2 p)
    {
        foreach (var w in All)
        {
            if (w == null || w._head == null) continue;
            w.Rect(1f, out var lo, out var hi);
            if (p.x > lo.x && p.x < hi.x && p.y > lo.y - 0.2f && p.y < hi.y + 0.2f) return true;
        }
        return false;
    }

    static Sprite _rodS, _headS, _houseS, _lampS;
    // rod: 1 x 1 u steel bar (scaled along x), pivot at the root
    static Sprite RodSprite => _rodS ??= Contraption.Tex(8, 8, (x, y) =>
        y == 0 || y == 7 ? Contraption.StoneDark : (y == 2 ? Contraption.Ivory : new Color(0.66f, 0.66f, 0.72f)), new Vector2(0f, 0.5f), 8);
    // head: 0.35 u deep striped ram plate with a gold face (pivot at its back), 1 u tall (scaled to thick)
    static Sprite HeadSprite => _headS ??= Contraption.Tex(12, 32, (x, y) =>
    {
        if (x >= 9) return Contraption.Gold;
        if (y < 2 || y > 29 || x < 1) return Contraption.LacquerDark;
        return ((y / 5) % 2 == 0) ? Contraption.Lacquer : Contraption.Ivory;
    }, new Vector2(0f, 0.5f), 32);
    // housing: dark lacquered wood box with gold bolts, 1 x 1 u (scaled), centred
    static Sprite HousingSprite => _houseS ??= Contraption.Tex(16, 16, (x, y) =>
    {
        if (x == 0 || y == 0 || x == 15 || y == 15) return Contraption.StoneDark;
        if ((x == 3 || x == 12) && (y == 3 || y == 12)) return Contraption.Gold;
        return y % 5 == 0 ? Contraption.WoodDark : Contraption.LacquerDark;
    }, new Vector2(0.5f, 0.5f), 16);
    static Sprite LampSprite => _lampS ??= Contraption.Tex(6, 6, (x, y) =>
    {
        float dx = x - 2.5f, dy = y - 2.5f; return dx * dx + dy * dy < 7.5f ? Color.white : Contraption.C;
    }, new Vector2(0.5f, 0.5f), 24);
}
