using System.Collections.Generic;
using UnityEngine;

/// CONTENT-v2 (Kris 24.12 15:20 «разнообразие»): objects of the set «Ночь фонарей» (hand maps Docs/handmaps/cv2_*.py).
///   TrialCrate (BlockType 29): a wooden crate standing on the floor. Solid (jump it / stand on it); a dash into it or the
///                             boulder rolling over it smashes it to splinters (gone for the rest of the round).
///   PendulumLog (BlockType 30): a log hanging on two ropes from a gantry, swinging just above the floor. Hit = batted away
///                             along the swing (never a death). Bots treat it as a coarse moving hazard (wait for the gap).
///   WingGate (BlockType 31) + WingPillar (32): fly through the take-off arch → wings; jump = flap (any number of times);
///                             lantern pillars with gaps stand in the water; touching one knocks you out of the flight into the
///                             water (= back to the checkpoint). The landing arch takes the wings away.
public class TrialCrate : MonoBehaviour
{
    public static readonly List<TrialCrate> All = new List<TrialCrate>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }
    BoxCollider2D _bc; SpriteRenderer _art; bool _broken; float _brokeAt;
    readonly List<(Transform t, SpriteRenderer sr, Vector2 v, float spin)> _bits = new List<(Transform, SpriteRenderer, Vector2, float)>();
    public bool Broken => _broken;

    public void Init(float w, float h)
    {
        _bc = GetComponent<BoxCollider2D>();
        var art = new GameObject("crate"); art.transform.SetParent(transform, false);
        art.transform.localPosition = new Vector3(0f, 0f, -0.02f);
        _art = art.AddComponent<SpriteRenderer>(); _art.sprite = CrateSprite; _art.sortingOrder = 2;
        // the block's own transform is scaled to w x h; the 1 x 1 u sprite fills it
    }

    void FixedUpdate()
    {
        if (_broken || _bc == null) return;
        var bb = _bc.bounds; bb.Expand(new Vector3(1.1f, 0.9f, 0f));
        foreach (var r in RacerBody.All)
        {
            if (r == null || !r.Dashing) continue;
            Vector2 p = r.transform.position;
            if (bb.Contains(new Vector3(p.x, p.y, bb.center.z))) { Smash(Mathf.Sign(_bc.bounds.center.x - p.x)); break; }
        }
    }

    public void Smash(float dir)
    {
        if (_broken) return;
        _broken = true; _brokeAt = Time.time;
        if (_bc != null) _bc.enabled = false;
        if (_art != null) _art.enabled = false;
        Vector2 c = _bc != null ? (Vector2)_bc.bounds.center : (Vector2)transform.position;
        for (int i = 0; i < 9; i++)
        {
            var go = new GameObject("splinter"); go.transform.position = new Vector3(c.x + Random.Range(-0.4f, 0.4f), c.y + Random.Range(-0.3f, 0.4f), -0.2f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = SplinterSprite; sr.sortingOrder = 6;
            go.transform.localScale = Vector3.one * Random.Range(0.6f, 1.1f);
            _bits.Add((go.transform, sr, new Vector2(dir * Random.Range(1f, 6f) + Random.Range(-2f, 2f), Random.Range(4f, 9f)), Random.Range(-600f, 600f)));
        }
        var cam = Camera.main;
        if (cam != null && Vector2.Distance(cam.transform.position, c) < 16f) Sfx.Play("bonk", 0.55f, 0.1f, 0.1f);
    }

    void Update()
    {
        if (_bits.Count == 0) return;
        float dt = Time.deltaTime, life = Time.time - _brokeAt;
        for (int i = _bits.Count - 1; i >= 0; i--)
        {
            var b = _bits[i];
            if (b.t == null) { _bits.RemoveAt(i); continue; }
            b.v.y -= 26f * dt;
            b.t.position += (Vector3)(b.v * dt);
            b.t.Rotate(0f, 0f, b.spin * dt);
            b.sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1.4f - life));
            _bits[i] = b;
            if (life > 1.4f) { Destroy(b.t.gameObject); _bits.RemoveAt(i); }
        }
    }

    /// the boulder (centre c, radius r) rolls over crates → splinters
    public static void SmashNear(Vector2 c, float r)
    {
        for (int i = All.Count - 1; i >= 0; i--)
        {
            var k = All[i]; if (k == null || k._broken || k._bc == null) continue;
            Vector2 p = k._bc.bounds.center;
            if (Mathf.Abs(p.x - c.x) < r + 0.6f && Mathf.Abs(p.y - c.y) < r + 1.2f) k.Smash(1f);
        }
    }

    static Sprite _crate, _splinter;
    static readonly Color W0 = new Color(0.66f, 0.42f, 0.23f), W1 = new Color(0.78f, 0.55f, 0.31f), W2 = new Color(0.43f, 0.26f, 0.13f), OL = new Color(0.16f, 0.09f, 0.05f);
    static Sprite CrateSprite => _crate ??= Contraption.Tex(18, 18, (x, y) =>
    {
        if (x == 0 || y == 0 || x == 17 || y == 17) return OL;
        if (x <= 2 || x >= 15 || y <= 2 || y >= 15) return y >= 15 ? W1 : W2;           // frame
        int d1 = x - y, d2 = x + y - 17;
        if (Mathf.Abs(d1) <= 1 || Mathf.Abs(d2) <= 1) return Mathf.Abs(d1) == 0 || Mathf.Abs(d2) == 0 ? W1 : W2;   // the X brace
        return (y % 5 == 0) ? W2 : W0;                                                   // planks
    }, new Vector2(0.5f, 0.5f), 18);
    static Sprite SplinterSprite => _splinter ??= Contraption.Tex(6, 3, (x, y) => (x == 0 || x == 5) && y != 1 ? Contraption.C : (y == 2 ? W1 : W0), new Vector2(0.5f, 0.5f), 18);
}

// ───────────────────────────────── PENDULUM LOG ─────────────────────────────────
public class PendulumLog : MovingHazard
{
    public float L = 8.8f, amp = 0.78f, period = 2.4f, phase = 0f, logW = 2.6f, logH = 0.75f;
    Vector2 _piv; Transform _log; Transform _ropeA, _ropeB;
    readonly Dictionary<RacerBody, float> _cd = new Dictionary<RacerBody, float>();

    float Th(float t) => amp * Mathf.Sin(2f * Mathf.PI * (t / period + phase));
    float DTh(float t) => Mathf.Cos(2f * Mathf.PI * (t / period + phase));
    Vector2 LogAt(float t) { float th = Th(t); return _piv + new Vector2(L * Mathf.Sin(th), -L * Mathf.Cos(th)); }

    public void Init()
    {
        _piv = transform.position;
        float half = L * Mathf.Sin(amp) * 0.5f + 1.2f;
        // gantry: two posts down to the floor + a lacquered cross-beam
        float floor = Contraption.GroundBelow(_piv + Vector2.down * 0.3f, L + 4f) + 0.3f;
        if (floor < 1f) floor = L + 1.2f;
        foreach (float sx in new[] { -half, half })
            Contraption.Part(transform, "post", PostSprite, new Vector3(sx, 0f, 0.05f), new Vector3(0.6f, floor, 1f), -2);
        Contraption.Part(transform, "beam", BeamSprite, new Vector3(0f, 0.25f, 0.04f), new Vector3(half * 2f + 1.2f, 1f, 1f), -1);
        _ropeA = Contraption.Part(transform, "ropeA", RopeSprite, Vector3.zero, Vector3.one, 3).transform;
        _ropeB = Contraption.Part(transform, "ropeB", RopeSprite, Vector3.zero, Vector3.one, 3).transform;
        _log = Contraption.Part(transform, "log", LogSprite, Vector3.zero, new Vector3(logW, logH / 0.3f, 1f), 4).transform;
        Place(Beat.T);
    }

    void Place(float t)
    {
        float th = Th(t); Vector2 p = LogAt(t);
        _log.position = new Vector3(p.x, p.y, -0.05f);
        _log.localRotation = Quaternion.Euler(0f, 0f, th * Mathf.Rad2Deg * 0.35f);
        Rope(_ropeA, _piv + new Vector2(-0.55f, 0f), p + (Vector2)(_log.localRotation * new Vector3(-logW * 0.32f, logH * 0.3f, 0f)));
        Rope(_ropeB, _piv + new Vector2(0.55f, 0f), p + (Vector2)(_log.localRotation * new Vector3(logW * 0.32f, logH * 0.3f, 0f)));
    }
    static void Rope(Transform r, Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        r.position = new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, 0f);
        r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
        r.localScale = new Vector3(1f, d.magnitude, 1f);
    }

    void Update()
    {
        if (_log != null && BeatCull.Visible(_piv + Vector2.down * L * 0.5f, L + 2f)) Place(Beat.T);
    }

    void FixedUpdate()
    {
        if (_log == null) return;
        float t = Beat.T; Vector2 p = LogAt(t);
        float rx = logW * 0.5f + Contraption.HALF_W * 0.7f, ry = logH * 0.5f + Contraption.HALF_H * 0.9f;
        foreach (var r in RacerBody.All)
        {
            if (r == null) continue;
            Vector2 q = r.transform.position;
            if (Mathf.Abs(q.x - p.x) > rx || Mathf.Abs(q.y - p.y) > ry) continue;
            if (_cd.TryGetValue(r, out var until) && Time.time < until) continue;
            float dir = DTh(t) >= 0f ? 1f : -1f;                       // theta growing = the log moves right
            if (Mathf.Abs(DTh(t)) < 0.25f) dir = q.x >= p.x ? 1f : -1f; // at the end of a swing: pushed off whichever side
            Contraption.Fling(r, dir * 9.5f, 7.5f, true);
            _cd[r] = Time.time + 0.8f;
        }
    }

    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        if (Mathf.Abs(p.x - _piv.x) > L * Mathf.Sin(amp) + logW + rad || p.y > _piv.y - L * Mathf.Cos(amp) + 2f) return false;
        for (float t = 0f; t <= horizon; t += 0.05f)
        {
            Vector2 lp = LogAt(Beat.Ahead(t));
            if (Mathf.Abs(p.x - lp.x) < logW * 0.5f + rad && Mathf.Abs(p.y - lp.y) < logH * 0.5f + rad) return true;
        }
        return false;
    }
    /// standing right under the pivot (the log's lowest point) → keep going, don't wait there
    public override bool Inside(Vector2 p) => Mathf.Abs(p.x - _piv.x) < 1.3f && p.y < _piv.y - L + 2.5f && p.y > _piv.y - L - 2f;

    static Sprite _post, _beam, _rope, _logS;
    static Sprite PostSprite => _post ??= Contraption.Tex(8, 8, (x, y) =>
        x < 1 || x > 6 ? Contraption.C : (x == 1 || x == 6 ? Contraption.WoodDark : (y % 4 == 0 ? Contraption.WoodDark : Contraption.Wood)), new Vector2(0.5f, 1f), 8);
    static Sprite BeamSprite => _beam ??= Contraption.Tex(8, 6, (x, y) =>
        y == 0 || y == 5 ? Contraption.LacquerDark : (y == 4 ? Contraption.Gold : Contraption.Lacquer), new Vector2(0.5f, 0.5f), 8);
    static Sprite RopeSprite => _rope ??= Contraption.Tex(1, 8, (x, y) => (y % 2 == 0) ? new Color(0.78f, 0.62f, 0.38f) : new Color(0.52f, 0.38f, 0.22f), new Vector2(0.5f, 0.5f), 8);
    static Sprite LogSprite => _logS ??= Contraption.Tex(40, 12, (x, y) =>
    {
        // bark cylinder with a light end-grain disc on both ends
        if (x <= 4 || x >= 35)
        {
            float cx = x <= 4 ? 4f : 35f, dx = (x - cx) / 4.5f, dy = (y - 5.5f) / 6f;
            if (dx * dx + dy * dy > 1f) return Contraption.C;
            float rr = Mathf.Sqrt(dx * dx + dy * dy);
            return rr > 0.82f ? Contraption.WoodDark : (Mathf.Abs(rr - 0.45f) < 0.12f ? new Color(0.70f, 0.50f, 0.30f) : new Color(0.86f, 0.68f, 0.44f));
        }
        if (y == 0 || y == 11) return new Color(0.20f, 0.11f, 0.06f);
        if (y >= 9) return new Color(0.62f, 0.40f, 0.22f);
        return ((x * 7 + y * 3) % 11 == 0) ? new Color(0.30f, 0.18f, 0.09f) : (y < 3 ? new Color(0.38f, 0.23f, 0.12f) : new Color(0.50f, 0.32f, 0.17f));
    }, new Vector2(0.5f, 0.5f), 40);   // 1 x 0.3 u at scale 1 → scaled to logW x logH by the part's scale (y: 1 u = 40 px / 12 px rows → use h/0.3)
}

// ───────────────────────────────── WING GATE ─────────────────────────────────
public class WingPillar : MonoBehaviour
{
    public Rect gap;   // the open gap between the upper and lower pillar
}

public class WingGate : MonoBehaviour
{
    public static readonly List<WingGate> All = new List<WingGate>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public float x0, x1, floorY, ceilY;
    public const float FLAP = 7.4f, GSCALE = 1.45f, MAX_RISE = 9f, MAX_FALL = -9f;
    readonly List<Rect> _solid = new List<Rect>();       // pillar bodies (hit = knocked out of the flight)
    readonly List<Rect> _gaps = new List<Rect>();        // gaps, left → right (bots aim for them)
    class Flier { public float g0, flapT = -9f, noise, began; public Transform wings; public SpriteRenderer wsr; }
    readonly Dictionary<RacerBody, Flier> _fly = new Dictionary<RacerBody, Flier>();
    readonly Dictionary<RacerBody, float> _noFly = new Dictionary<RacerBody, float>();
    readonly List<RacerBody> _tmp = new List<RacerBody>();
    SpriteRenderer _glowA, _glowB;
    public float WaterTop => floorY - 1.1f;

    public static bool IsFlying(Rigidbody2D rb)
    {
        for (int i = 0; i < All.Count; i++) { var g = All[i]; if (g == null) continue; foreach (var k in g._fly.Keys) if (k != null && k.Rb == rb) return true; }
        return false;
    }
    public static void Flap(Rigidbody2D rb)
    {
        for (int i = 0; i < All.Count; i++)
        {
            var g = All[i]; if (g == null) continue;
            foreach (var kv in g._fly) if (kv.Key != null && kv.Key.Rb == rb) { g.DoFlap(kv.Key, kv.Value); return; }
        }
    }
    /// x where the boulder drops into the water (it can't fly)
    public static bool OverWater(float x)
    {
        foreach (var g in All) if (g != null && x > g.x0 + 1.4f && x < g.x1 - 1f) return true;
        return false;
    }

    void Start()
    {
        foreach (var wp in FindObjectsByType<WingPillar>(FindObjectsSortMode.None))
        {
            var r = wp.gap; if (r.center.x < x0 || r.center.x > x1) continue;
            _gaps.Add(r);
            float top = ceilY + 9f, bot = WaterTop - 4f;
            _solid.Add(new Rect(r.xMin, r.yMax, r.width, top - r.yMax));
            _solid.Add(new Rect(r.xMin, bot, r.width, r.yMin - bot));
            Pillar(r.center.x, r.width, r.yMax, top, true);
            Pillar(r.center.x, r.width, bot, r.yMin, false);
        }
        _gaps.Sort((a, b) => a.center.x.CompareTo(b.center.x));
        // water between the two arches (+ an invisible kill strip under its surface → back to the checkpoint)
        float wx0 = x0 + 1.2f, wx1 = x1 - 0.3f;
        var water = Contraption.Part(transform, "water", WaterSprite, new Vector3((wx0 + wx1) * 0.5f, WaterTop, 0.3f), new Vector3(wx1 - wx0, 1f, 1f), -3);
        water.drawMode = SpriteDrawMode.Simple;
        var kz = new GameObject("waterKill"); kz.transform.SetParent(transform, false);
        kz.transform.position = new Vector3((wx0 + wx1) * 0.5f, WaterTop - 2.2f, 0f);
        kz.layer = LayerMask.NameToLayer("Ground") >= 0 ? LayerMask.NameToLayer("Ground") : 0;
        var bc = kz.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(wx1 - wx0, 3f);
        kz.AddComponent<KillZone>();
        _glowA = Arch(x0); _glowB = Arch(x1);
    }

    void Pillar(float cx, float w, float y0, float y1, bool capBelow)
    {
        float h = y1 - y0; if (h <= 0.05f) return;
        int n = Mathf.Max(1, Mathf.CeilToInt(h / 1.5f)); float seg = h / n;
        for (int i = 0; i < n; i++)
            Contraption.Part(transform, "pillar", PillarSprite, new Vector3(cx, y0 + seg * (i + 0.5f), 0.1f), new Vector3(w, seg, 1f), 1);
        Contraption.Part(transform, "cap", CapSprite, new Vector3(cx, capBelow ? y0 + 0.2f : y1 - 0.2f, 0.05f), new Vector3(w + 0.5f, 1.3f, 1f), 2);
    }

    SpriteRenderer Arch(float x)
    {
        float h = 5.2f;
        foreach (float sx in new[] { -1.25f, 1.25f })
            Contraption.Part(transform, "archPost", ArchPostSprite, new Vector3(x + sx, floorY + h * 0.5f, 0.05f), new Vector3(0.38f, h * 0.5f, 1f), 1);
        Contraption.Part(transform, "arch", ArcSprite, new Vector3(x, floorY + h, 0.04f), new Vector3(3.2f, 1.6f, 1f), 2);
        var g = Contraption.Part(transform, "archGlow", PowerUp.GlowSprite(), new Vector3(x, floorY + h - 0.3f, 0.2f), new Vector3(5.5f, 5.5f, 1f), -1);
        g.color = new Color(1f, 0.93f, 0.6f, 0.35f);
        return g;
    }

    void Update()
    {
        float a = Opts.ReduceMotion ? 0.32f : 0.25f + 0.12f * Mathf.Sin(Time.time * 5f);
        if (_glowA != null) _glowA.color = new Color(1f, 0.93f, 0.6f, a);
        if (_glowB != null) _glowB.color = new Color(1f, 0.93f, 0.6f, a);
        foreach (var kv in _fly)
        {
            var f = kv.Value; if (f.wings == null || kv.Key == null) continue;
            float since = Time.time - f.flapT;
            float s = since < 0.22f ? Mathf.Lerp(-0.6f, 1f, since / 0.22f) : 0.8f + 0.15f * Mathf.Sin(Time.time * 9f);   // a down-stroke after every flap, idle flutter
            f.wings.localScale = new Vector3(1f, s, 1f);
        }
    }

    void FixedUpdate()
    {
        float now = Time.time;
        foreach (var r in RacerBody.All)
        {
            if (r == null || _fly.ContainsKey(r)) continue;
            Vector2 p = r.transform.position;
            if (p.x < x0 - 0.3f || p.x > x0 + 1.0f || p.y < floorY - 0.6f || p.y > ceilY) continue;
            if (_noFly.TryGetValue(r, out var nf) && now < nf) continue;
            Begin(r);
        }
        _tmp.Clear(); foreach (var k in _fly.Keys) _tmp.Add(k);
        foreach (var r in _tmp)
        {
            var f = _fly[r];
            if (r == null || !r.isActiveAndEnabled) { End(r, f); continue; }
            var rb = r.Rb; Vector2 p = r.transform.position;
            if (p.x > x1 || p.x < x0 - 2f || p.y < WaterTop - 1.5f) { End(r, f); continue; }
            Vector2 v = rb.linearVelocity;
            if (p.y > ceilY - 0.8f && v.y > 0f) v.y = 0f;
            v.y = Mathf.Clamp(v.y, MAX_FALL, MAX_RISE);
            rb.linearVelocity = v;
            // a pillar: knocked back and out of the flight → the water
            bool hit = false;
            var body = new Rect(p.x - Contraption.HALF_W * 0.8f, p.y - Contraption.HALF_H * 0.85f, Contraption.HALF_W * 1.6f, Contraption.HALF_H * 1.7f);
            foreach (var s in _solid) if (s.Overlaps(body)) { hit = true; break; }
            if (hit)
            {
                End(r, f); _noFly[r] = now + 3f;
                Contraption.Fling(r, -7f, 2.5f, true);
                if (r.IsHuman) { Haptics.Buzz(1); HitStop.Do(0.05f); }
                continue;
            }
            if (!r.IsHuman) BotFly(r, f, p, rb);
        }
    }

    void Begin(RacerBody r)
    {
        var rb = r.Rb; if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) return;
        var f = new Flier { g0 = rb.gravityScale, noise = Random.Range(-0.55f, 0.55f), began = Time.time };
        rb.gravityScale = GSCALE;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Max(rb.linearVelocity.y, FLAP * 0.9f));
        var cs = r.transform.Find("CharSprite"); var body = cs != null ? cs.GetComponent<SpriteRenderer>() : r.GetComponentInChildren<SpriteRenderer>();
        var w = new GameObject("wings"); w.transform.SetParent(r.transform, false);
        w.transform.localPosition = new Vector3(-0.08f, 0.2f, 0.02f);
        f.wsr = w.AddComponent<SpriteRenderer>(); f.wsr.sprite = WingsSprite;
        if (body != null) { f.wsr.sortingLayerID = body.sortingLayerID; f.wsr.sortingOrder = body.sortingOrder - 1; } else f.wsr.sortingOrder = 9;
        f.wings = w.transform; f.flapT = Time.time;
        _fly[r] = f;
        if (r.IsHuman)
        {
            Sfx.Play("djump", 0.7f); CameraFollow.Instance?.Shake(0.05f, 0.1f);
            bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
            UIManager.Instance?.ShowMessage(ru ? "КРЫЛЬЯ! ЖМИ ПРЫЖОК — ВЗМАХ" : "WINGS! TAP JUMP TO FLAP", new Color(1f, 0.85f, 0.35f), true);
        }
    }

    void End(RacerBody r, Flier f)
    {
        _fly.Remove(r);
        if (f != null && f.wings != null) Destroy(f.wings.gameObject);
        if (r != null && r.Rb != null) r.Rb.gravityScale = f != null ? f.g0 : 3.6f;
    }

    void DoFlap(RacerBody r, Flier f)
    {
        var rb = r.Rb; rb.linearVelocity = new Vector2(rb.linearVelocity.x, FLAP);
        f.flapT = Time.time;
        if (r.IsHuman) Sfx.Play("jump", 0.35f, 0.15f, 0.15f);
    }

    /// bots: aim at the middle of the next gap (with a personal offset), glide down to the landing after the last one
    void BotFly(RacerBody r, Flier f, Vector2 p, Rigidbody2D rb)
    {
        float target = floorY + 2.6f;
        foreach (var g in _gaps)
        {
            if (g.xMax + 0.6f < p.x) continue;
            if (g.xMin - p.x < 9f) target = g.center.y + f.noise * Mathf.Max(0f, g.height * 0.5f - 1.3f);
            break;
        }
        // the flap's arc peaks ~FLAP²/2g higher: flap a bit under the target, never twice in one stroke
        if (p.y < target - 0.35f && rb.linearVelocity.y < 1.0f && Time.time - f.flapT > 0.16f) DoFlap(r, f);
    }

    // ── art (pixel, own style: lacquer red + gold like the other contraptions) ──
    static Sprite _pil, _cap, _apost, _arc, _water, _wings, _icon;
    static Sprite PillarSprite => _pil ??= Contraption.Tex(12, 12, (x, y) =>
    {
        if (x == 0 || x == 11) return new Color(0.18f, 0.05f, 0.07f);
        if (y == 4 || y == 5) return x == 1 || x == 10 ? new Color(0.62f, 0.45f, 0.12f) : Contraption.Gold;
        return x <= 2 ? Contraption.LacquerDark : (x >= 8 ? new Color(0.62f, 0.13f, 0.15f) : Contraption.Lacquer);
    }, new Vector2(0.5f, 0.5f), 12);
    static Sprite CapSprite => _cap ??= Contraption.Tex(14, 5, (x, y) =>
        y == 0 || y == 4 || x == 0 || x == 13 ? new Color(0.14f, 0.06f, 0.06f) : (y == 3 ? new Color(0.42f, 0.22f, 0.2f) : new Color(0.28f, 0.13f, 0.12f)), new Vector2(0.5f, 0.5f), 14);
    static Sprite ArchPostSprite => _apost ??= Contraption.Tex(4, 8, (x, y) =>
        x == 0 || x == 3 ? new Color(0.25f, 0.2f, 0.36f) : Contraption.Ivory, new Vector2(0.5f, 0.5f), 4);
    static Sprite ArcSprite => _arc ??= Contraption.Tex(32, 16, (x, y) =>
    {
        float dx = (x - 15.5f) / 15.5f, dy = y / 15f, d = Mathf.Sqrt(dx * dx + dy * dy);
        if (d > 1f || d < 0.68f) return Contraption.C;
        return d > 0.92f || d < 0.75f ? new Color(0.78f, 0.52f, 0.16f) : Contraption.Gold;
    }, new Vector2(0.5f, 0f), 32);
    static Sprite WaterSprite => _water ??= Contraption.Tex(4, 36, (x, y) =>
    {
        if (y >= 34) return new Color(0.70f, 0.86f, 1f, 0.95f);                  // foam line
        int band = (35 - y) / 4;
        Color deep = new Color(0.05f, 0.07f, 0.20f, 1f), mid = new Color(0.16f, 0.30f, 0.62f, 1f);
        Color c = Color.Lerp(mid, deep, Mathf.Clamp01(band / 6f));
        return (35 - y) % 4 == 0 ? Color.Lerp(c, new Color(0.45f, 0.6f, 0.95f, 1f), 0.35f) : c;
    }, new Vector2(0.5f, 1f), 4);
    static Sprite WingsSprite => _wings ??= Contraption.Tex(22, 14, (x, y) =>
    {
        // two feathered wings spreading up/back from the shoulders (pivot at the shoulders)
        float wx = x < 11 ? (10.5f - x) : (x - 10.5f);
        if (y < 3) return Contraption.C;
        float edge = 13f - wx * 0.9f;
        if (y > edge || wx > 10.5f) return Contraption.C;
        if (y > edge - 1.2f || wx > 9.5f) return new Color(0.55f, 0.48f, 0.72f);
        return ((int)wx % 3 == 0) ? new Color(1f, 0.86f, 0.55f) : new Color(0.98f, 0.97f, 1f);
    }, new Vector2(0.5f, 0.15f), 10);
    static Sprite WingIcon => _icon ??= Contraption.Tex(22, 14, (x, y) =>
    {
        float wx = x < 11 ? (10.5f - x) : (x - 10.5f);
        if (y < 3) return Contraption.C;
        float edge = 13f - wx * 0.9f;
        if (y > edge || wx > 10.5f) return Contraption.C;
        return y > edge - 1.2f ? new Color(0.78f, 0.52f, 0.16f) : Contraption.Gold;
    }, new Vector2(0.5f, 0.5f), 14);
}

/// CV2 review aid ?follow=bot (or follow=lead): once the race runs, the camera follows a mid-pack bot (re-picks when it finishes) —
/// screencasts of a whole trial without a scripted human.
public class CamReview : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        if (!(Application.absoluteURL ?? "").Contains("follow=bot") && !(Application.absoluteURL ?? "").Contains("follow=lead") && !(Application.absoluteURL ?? "").Contains("follow=crown")) return;
        On = true;
        var go = new GameObject("CamReview"); DontDestroyOnLoad(go); go.AddComponent<CamReview>();
    }
    public static bool On;
    RacePlayer _cur; float _next, _crownSwitch; bool _crownCam;
    void Update()
    {
        var rm = RaceManager.Instance; var cam = CameraFollow.Instance;
        if (rm == null || cam == null || !rm.IsRacing || Time.time < _next) return;
        _next = Time.time + 0.5f;
        if (_crownCam && TrialCrown.Active && !TrialCrown.Holds(_cur)) { var hb = TrialCrown.BotHolder(); if (hb != null && Time.time > _crownSwitch) { _cur = hb; _crownSwitch = Time.time + 2.5f; cam.SetTarget(_cur.transform); return; } }
        if (_cur != null && _cur.isActiveAndEnabled && !_cur.hasFinished) { if (cam.target != _cur.transform) cam.SetTarget(_cur.transform); return; }
        var c = rm.SpectateCandidates(); if (c.Count == 0) return;
        // ?follow=lead: start on the 4th-placed bot (goes the whole route without finishing in the first seconds)
        bool lead = (Application.absoluteURL ?? "").Contains("follow=lead");
        // ?follow=crown (trial E): the camera rides with a bot holding a crown
        if ((Application.absoluteURL ?? "").Contains("follow=crown") && TrialCrown.Active)
        {
            var hb = TrialCrown.BotHolder();
            if (hb != null) { _cur = hb; cam.SetTarget(_cur.transform); _crownCam = true; return; }
        }
        _cur = c[_cur == null ? (lead ? Mathf.Min(3, c.Count - 1) : c.Count / 2) : 0];
        cam.SetTarget(_cur.transform);
    }
}
