using System.Collections.Generic;
using UnityEngine;

/// Task 52 (MAP_LANGUAGE N4–N7): new map-kit pieces with real physics.
///   SnapMill  (BlockType 47, N4) a lantern carousel: hub on a post, 4 arms, a level tray at every arm tip (w = diameter).
///                                Every `speed` beats (default 4, sign = turn direction) it SNAPS +90° in 0.35 s and carries
///                                whoever stands on a tray one slot round (left → top → right…); at rest a tray is always in
///                                each of the 4 slots, so the slots are fixed surfaces for the bots (NavProxy).
///   KitRotor  (BlockType 48, N5) RotorBar: one solid beam turning around its centre all the time, `speed` beats per turn
///                                (default 12, sign = direction). You ride it (it carries you round, you slide as it tilts) and
///                                jump off; distance 1 = spikes on one face (that face sends you back to the checkpoint).
///             (BlockType 49, N6) TiltBlock: a solid plank rocking ±distance° (default 30; >= 180 = full turns) over `speed`
///                                beats (sign = which way it starts); riders slide downhill. Rest pose = a surface for bots.
///   OneWay    (BlockType 50, N7) a thin bamboo plank you jump up through from below and stand on (built in RuntimeLevelBuilder).
/// Rotating colliders are NavSkip (the graph never treats a moving collider as a fixed floor); NavProxy adds rest poses.
public class NavProxy : MonoBehaviour
{
    public static readonly List<NavProxy> All = new List<NavProxy>();
    public float x0, x1, y;
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }
    public static NavProxy Add(GameObject host, float x0, float x1, float y)
    {
        var p = new GameObject("navproxy"); p.transform.SetParent(host.transform, true);
        var np = p.AddComponent<NavProxy>(); np.x0 = x0; np.x1 = x1; np.y = y; return np;
    }
}

static class KitArt
{
    public static readonly Color Lac = new Color(0.86f, 0.20f, 0.20f), LacD = new Color(0.50f, 0.09f, 0.12f), Gold = new Color(1f, 0.80f, 0.32f),
        GoldD = new Color(0.70f, 0.47f, 0.14f), Ivory = new Color(0.99f, 0.95f, 0.86f), Ink = new Color(0.16f, 0.06f, 0.10f),
        Wood = new Color(0.62f, 0.40f, 0.24f), WoodD = new Color(0.40f, 0.24f, 0.14f), Bam = new Color(0.62f, 0.78f, 0.36f),
        BamD = new Color(0.36f, 0.52f, 0.20f), BamL = new Color(0.86f, 0.94f, 0.62f);
    static Sprite _beam, _tray, _bamboo, _tilt;
    /// beam tile 1 x 1 u (stretched to the beam thickness): gold top lip, lacquer body, dark underside, a gold stud every tile
    public static Sprite Beam => _beam ??= Contraption.Tex(16, 16, (x, y) =>
    {
        if (y >= 14) return y == 15 ? GoldD : Gold;
        if (y < 2) return Ink;
        if (y < 4) return LacD;
        if ((x == 7 || x == 8) && (y == 8 || y == 9)) return Gold;
        return x == 0 ? LacD : Lac;
    }, new Vector2(0.5f, 0.5f), 16);
    /// tilt plank tile: warm wood boards with a gold top edge
    public static Sprite Tilt => _tilt ??= Contraption.Tex(16, 16, (x, y) =>
    {
        if (y >= 14) return y == 15 ? GoldD : Gold;
        if (y < 2) return Ink;
        if (x == 0 || x == 8) return WoodD;
        return (y % 5 == 2) ? new Color(0.55f, 0.35f, 0.2f) : Wood;
    }, new Vector2(0.5f, 0.5f), 16);
    /// carousel tray 1 x 1 u (scaled to the tray): dark wood floor with a gold rim, lacquer fringe below
    public static Sprite Tray => _tray ??= Contraption.Tex(16, 8, (x, y) =>
    {
        if (y >= 6) return y == 7 ? GoldD : Gold;
        if (y >= 3) return (x + y) % 6 == 0 ? WoodD : Wood;
        return (x % 4 < 2) ? Lac : LacD;
    }, new Vector2(0.5f, 1f), 16);
    /// bamboo plank tile 1 x 1 u: green culms with knots; light top line; little up-chevrons = "jump through me"
    public static Sprite Bamboo => _bamboo ??= Contraption.Tex(16, 16, (x, y) =>
    {
        if (y >= 14) return BamL;
        if (y < 2) return BamD;
        if (x == 0 || x == 15) return BamD;      // knot
        if (y >= 5 && y <= 9 && Mathf.Abs(x - 7.5f) <= (y - 4) * 0.6f && Mathf.Abs(x - 7.5f) >= (y - 4) * 0.6f - 1.2f) return BamL;   // ^ chevron
        return y > 10 ? new Color(0.70f, 0.85f, 0.42f) : Bam;
    }, new Vector2(0.5f, 0.5f), 16);
}

// ───────────────────────────── N4 SNAP MILL (lantern carousel) ─────────────────────────────
public class SnapMill : MonoBehaviour
{
    public float radius = 4.5f, beats = 4f; public int dir = -1;
    const float TRAY_W = 2.6f, TRAY_H = 0.4f, SNAP = 0.35f;
    Vector2 _c; Transform _rotor;
    readonly List<Rigidbody2D> _tray = new List<Rigidbody2D>();
    readonly List<BoxCollider2D> _trayCol = new List<BoxCollider2D>();
    readonly List<Transform> _trayArt = new List<Transform>();
    readonly Collider2D[] _hits = new Collider2D[12];
    float _lastSnap = -1f, _logT;

    public void Init(bool interactive)
    {
        _c = transform.position;
        _rotor = new GameObject("arms").transform; _rotor.SetParent(transform, false); _rotor.localPosition = new Vector3(0, 0, 0.06f);
        for (int i = 0; i < 4; i++)
        {
            var s = Contraption.Part(_rotor, "arm", HanamiArt.Spoke, Vector3.zero, new Vector3(radius, 2.2f, 1f), -2);
            s.transform.localRotation = Quaternion.Euler(0, 0, 90f * i);
        }
        Contraption.Part(transform, "hub", HanamiArt.Hub, new Vector3(0, 0, 0.04f), Vector3.one * 0.75f, -1);   // Hub sprite = 2 u → 1.5 u
        int ground = LayerMask.NameToLayer("Ground");
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject("tray"); go.transform.SetParent(transform.parent, false);
            go.layer = ground < 0 ? 0 : ground;
            go.transform.position = TrayPos(i, 0f);
            var art = Contraption.Part(go.transform, "art", KitArt.Tray, Vector3.zero, new Vector3(TRAY_W, TRAY_H * 2f, 1f), 3);
            // a paper lantern hanging under every tray (reads as a carousel, not a floating plank)
            Contraption.Part(go.transform, "lantern", Contraption.Tex(6, 8, (x, y) => y == 7 || y == 0 ? KitArt.Ink : (x == 0 || x == 5 ? KitArt.LacD : (y == 4 ? KitArt.Gold : KitArt.Lac)),
                new Vector2(0.5f, 1f), 10), new Vector3(0f, -TRAY_H * 2f, 0.01f), Vector3.one, 2);
            _trayArt.Add(art.transform);
            if (!interactive) continue;
            var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(TRAY_W, TRAY_H); bc.offset = new Vector2(0f, -TRAY_H * 0.5f);
            var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.interpolation = RigidbodyInterpolation2D.Interpolate; rb.useFullKinematicContacts = true;
            go.AddComponent<NavSkip>();
            _tray.Add(rb); _trayCol.Add(bc);
        }
        if (interactive)   // the 4 rest slots are always occupied between snaps → fixed surfaces for the graph
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = SlotPos(i);
                NavProxy.Add(gameObject, p.x - TRAY_W * 0.5f, p.x + TRAY_W * 0.5f, p.y);
            }
    }

    void Start()
    {   // a lacquer post from the hub down to the ground below (visual)
        float len = Contraption.GroundBelow(_c + Vector2.down * (radius + 1.2f), 30f) + radius + 1.2f;
        if (len > radius + 1.5f)
            Contraption.Part(transform, "post", Contraption.Tex(4, 4, (x, y) => x == 0 || x == 3 ? KitArt.LacD : KitArt.Lac, new Vector2(0.5f, 1f), 4),
                new Vector3(0, 0, 0.08f), new Vector3(0.6f, len, 1f), -4);
    }

    Vector2 SlotPos(int i) { float a = Mathf.PI * 0.5f * i; return new Vector2(_c.x + Mathf.Cos(a) * radius, _c.y + Mathf.Sin(a) * radius); }
    /// rotor angle in degrees: rests, then snaps +90° (eased) at the start of every `beats` beats
    float Angle(float t)
    {
        float p = Mathf.Max(1f, Mathf.Abs(beats)) * Beat.LEN;
        int n = Mathf.FloorToInt(t / p); float ph = t - n * p;
        float k = Mathf.Clamp01(ph / (SNAP * Beat.BASE_K)); k = 1f - (1f - k) * (1f - k) * (1f - k);
        return (n - 1 + k) * 90f * (dir >= 0 ? 1f : -1f);
    }
    Vector3 TrayPos(int i, float t)
    {
        float a = (Angle(t) + 90f * i) * Mathf.Deg2Rad;
        return new Vector3(_c.x + Mathf.Cos(a) * radius, _c.y + Mathf.Sin(a) * radius, 0f);
    }

    void Update()
    {
        if (!BeatCull.Visible(_c, radius + 3f)) return;
        float t = Beat.T;
        if (_rotor != null) _rotor.localRotation = Quaternion.Euler(0, 0, Angle(t));
        if (_tray.Count == 0) for (int i = 0; i < _trayArt.Count; i++) if (_trayArt[i] != null) _trayArt[i].parent.position = TrayPos(i, t);
        // a soft clack on the snap when it's on screen
        float p = Mathf.Max(1f, Mathf.Abs(beats)) * Beat.LEN; float n = Mathf.Floor(t / p);
        if (n != _lastSnap) { if (_lastSnap >= 0f) Sfx.Play("whoosh", 0.35f, 0.05f, 0.1f); _lastSnap = n; }
    }

    void FixedUpdate()
    {
        float t = Beat.T;
        for (int i = 0; i < _tray.Count; i++)
        {
            var rb = _tray[i]; if (rb == null) continue;
            Vector2 target = TrayPos(i, t);
            Vector2 delta = target - rb.position;
            rb.MovePosition(target);
            if (delta.sqrMagnitude < 1e-8f || delta.sqrMagnitude > 4f) continue;
            var center = new Vector2(rb.position.x, rb.position.y + 0.12f);
            int n = Physics2D.OverlapBoxNonAlloc(center, new Vector2(TRAY_W * 0.96f, 0.26f), 0f, _hits);
            for (int k = 0; k < n; k++)
            {
                var h = _hits[k];
                if (h == null || h.isTrigger || h == _trayCol[i]) continue;
                var rr = h.attachedRigidbody;
                if (rr == null || rr == rb || rr.bodyType != RigidbodyType2D.Dynamic) continue;
                if (rr.linearVelocity.y - delta.y / Time.fixedDeltaTime > 2.5f) continue;   // jumping off
                if (h.bounds.min.y < rb.position.y - 0.3f) continue;
                rr.position += delta;
                if (Time.time > _logT && h.TryGetComponent<RacerBody>(out var hb) && hb.IsHuman) { _logT = Time.time + 1f; Debug.Log($"[Kit] mill carry tray{i} at ({rb.position.x:F1},{rb.position.y:F1})"); }
                if (delta.y < -0.01f && rr.linearVelocity.y > -1f) rr.linearVelocity = new Vector2(rr.linearVelocity.x, Mathf.Min(rr.linearVelocity.y, 0f));
            }
        }
    }
}

// ───────────────────────────── N5 ROTOR BAR / N6 TILT BLOCK ─────────────────────────────
public class KitRotor : MovingHazard
{
    public bool tilt;                 // false = RotorBar (continuous), true = TiltBlock (rocks ±maxDeg)
    public float len = 10f, thick = 0.6f, beats = 12f, maxDeg = 30f; public int dir = 1; public bool spikes;
    Vector2 _c; Rigidbody2D _rb; Transform _art; float _prevAng, _logT; bool _live;
    const float SPIKE_H = 0.55f;
    static readonly Collider2D[] _hit = new Collider2D[1];

    public void Init(bool interactive)
    {
        _c = transform.position;
        var sr = GetComponent<SpriteRenderer>(); if (sr != null) sr.enabled = false;
        int ground = LayerMask.NameToLayer("Ground");
        gameObject.layer = ground < 0 ? 0 : ground;
        var arm = new GameObject("beam"); arm.transform.SetParent(transform, false); arm.layer = gameObject.layer;
        var art = arm.AddComponent<SpriteRenderer>(); art.sprite = tilt ? KitArt.Tilt : KitArt.Beam; art.drawMode = SpriteDrawMode.Tiled;
        art.size = new Vector2(len, thick); art.sortingOrder = 3;
        if (spikes)
        {
            var sp = new GameObject("spikes"); sp.transform.SetParent(arm.transform, false);
            sp.transform.localPosition = new Vector3(0f, thick * 0.5f + SPIKE_H * 0.5f - 0.02f, 0.01f);
            var ssr = sp.AddComponent<SpriteRenderer>(); ssr.sprite = RuntimeLevelBuilder.SpikeSprite; ssr.drawMode = SpriteDrawMode.Tiled;
            ssr.size = new Vector2(Mathf.Max(0.5f, Mathf.Round(len * 2f) / 2f), SPIKE_H); ssr.sortingOrder = 3;
        }
        Contraption.Part(transform, "pivot", HanamiArt.Hub, new Vector3(0, 0, -0.03f), Vector3.one * Mathf.Clamp(thick * 0.8f, 0.4f, 0.6f), 4);   // Hub sprite = 2 u → ~1 u
        _art = transform;
        _live = interactive;
        if (!interactive) return;
        var bc = arm.AddComponent<BoxCollider2D>(); bc.size = new Vector2(len, thick);
        arm.AddComponent<NavSkip>();
        _rb = gameObject.AddComponent<Rigidbody2D>(); _rb.bodyType = RigidbodyType2D.Kinematic; _rb.useFullKinematicContacts = true;
        _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        if (tilt && maxDeg < 180f) NavProxy.Add(gameObject, _c.x - len * 0.5f, _c.x + len * 0.5f, _c.y + thick * 0.5f);
        _prevAng = Angle(Beat.T);
        _rb.rotation = _prevAng; transform.rotation = Quaternion.Euler(0, 0, _prevAng);
    }

    void Start()
    {   // TiltBlock: a short lacquer stand under the pivot down to the ground, if it is close (visual)
        if (!tilt) return;
        float d = Contraption.GroundBelow(_c + Vector2.down * 0.4f, 12f);
        if (d > 0.3f && d < 11f)
        {
            var post = new GameObject("stand"); post.transform.SetParent(transform.parent, false);
            post.transform.position = new Vector3(_c.x, _c.y, 0.05f); post.transform.localScale = new Vector3(0.45f, d + 0.4f, 1f);
            var r = post.AddComponent<SpriteRenderer>(); r.sortingOrder = 1;
            r.sprite = Contraption.Tex(4, 4, (x, y) => x == 0 || x == 3 ? KitArt.LacD : KitArt.Lac, new Vector2(0.5f, 1f), 4);
        }
    }

    float Period => Mathf.Max(2f, Mathf.Abs(beats)) * Beat.LEN;
    float Angle(float t)
    {
        float s = dir >= 0 ? 1f : -1f;
        if (!tilt || maxDeg >= 180f) return t / Period * 360f * s;
        return Mathf.Sin(t / Period * Mathf.PI * 2f) * maxDeg * s;
    }

    void Update()
    {
        if (_live || !BeatCull.Visible(_c, len * 0.5f + 1f)) return;
        _art.rotation = Quaternion.Euler(0, 0, Angle(Beat.T));   // editor preview only (in play the rigidbody turns it)
    }

    void FixedUpdate()
    {
        if (_rb == null) return;
        float ang = Angle(Beat.T), dA = Mathf.DeltaAngle(_prevAng, ang);
        _rb.MoveRotation(ang);
        float r0 = _prevAng * Mathf.Deg2Rad, dr = dA * Mathf.Deg2Rad;
        _prevAng = ang;
        Vector2 u = new Vector2(Mathf.Cos(r0), Mathf.Sin(r0));
        Vector2 nUp = new Vector2(-u.y, u.x);                 // the beam's local +y (the spiked face)
        float reach = len * 0.5f + 1.6f;
        foreach (var r in RacerBody.All)
        {
            if (r == null) continue;
            var rr = r.Rb; if (rr == null || rr.bodyType != RigidbodyType2D.Dynamic) continue;
            Vector2 pos = rr.position;
            if ((pos - _c).sqrMagnitude > reach * reach) continue;
            if (!r.TryGetComponent<Collider2D>(out var col)) continue;
            var bb = col.bounds;
            Vector2 mid = bb.center, feet = new Vector2(bb.center.x, bb.min.y);
            // spikes: the body overlaps the band over the spiked face
            if (spikes)
            {
                Vector2 q = mid - _c; float along = Vector2.Dot(q, u), py = Vector2.Dot(q, nUp);
                if (Mathf.Abs(along) <= len * 0.5f + 0.2f && py > thick * 0.5f - 0.2f && py < thick * 0.5f + SPIKE_H + 0.45f)
                {
                    var rp = r.GetComponent<RacePlayer>();
                    if (rp != null)
                    {
                        var buffs = r.GetComponent<RacerBuffs>();
                        if (buffs == null || !buffs.TryAbsorb()) { rp.Why = "rotor spikes"; if (r.IsHuman) Debug.Log("[Kit] rotor spikes hit"); rp.Respawn(); }
                        continue;
                    }
                }
            }
            // riding: feet on whichever face looks up
            Vector2 n = nUp.y >= 0f ? nUp : -nUp;
            if (n.y < 0.3f) continue;                          // too steep to stand: you just fall/slide off
            Vector2 qf = feet - _c;
            float al = Vector2.Dot(qf, u), pf = Vector2.Dot(qf, n);
            if (Mathf.Abs(al) > len * 0.5f + 0.25f || pf < thick * 0.5f - 0.3f || pf > thick * 0.5f + 0.32f) continue;
            if (spikes && Vector2.Dot(n, nUp) > 0f) continue;   // standing on the spikes is handled above
            // carry with the turn
            Vector2 rot = new Vector2(qf.x * Mathf.Cos(dr) - qf.y * Mathf.Sin(dr), qf.x * Mathf.Sin(dr) + qf.y * Mathf.Cos(dr));
            Vector2 delta = rot - qf;
            if (rr.linearVelocity.y - delta.y / Time.fixedDeltaTime > 3f) continue;   // jumping off
            // slide downhill on the slope
            float slope = Mathf.Abs(u.y);
            if (slope > 0.08f)
            {
                Vector2 down = u.y > 0f ? -u : u;               // along the surface, pointing down
                delta += down * (9f * slope * Time.fixedDeltaTime);
            }
            rr.position += delta;
            if (r.IsHuman && Time.time > _logT) { _logT = Time.time + 1f; Debug.Log($"[Kit] {(tilt ? "tilt" : "rotor")} ride ang={_prevAng:F0} feet=({feet.x:F1},{feet.y:F1}) slope={slope:F2}"); }
        }
    }

    // bots: only the spiked face is a hazard (exact: is the band there at time t?)
    public override bool ExactHit => spikes;
    public override bool HitAt(Vector2 p, float rad, float t)
    {
        if (!spikes) return false;
        float a = Angle(Beat.Ahead(t)) * Mathf.Deg2Rad;
        Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), nUp = new Vector2(-u.y, u.x), q = p - _c;
        float along = Vector2.Dot(q, u), py = Vector2.Dot(q, nUp);
        return Mathf.Abs(along) <= len * 0.5f + rad && py > thick * 0.5f - rad && py < thick * 0.5f + SPIKE_H + rad;
    }
    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        if (!spikes || (p - _c).sqrMagnitude > (len * 0.5f + 3f) * (len * 0.5f + 3f)) return false;
        for (float t = 0f; t <= horizon + 0.001f; t += 0.12f) if (HitAt(p, rad, t)) return true;
        return false;
    }
}
