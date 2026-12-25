using System.Collections.Generic;
using UnityEngine;

/// Task 6 — GIANTS (design/giants/principles.md): huge movers 3–6× the hero that physically shove racers.
/// The push never kills (the pit / lava behind you does); fixed beat-locked period; the whole body is on screen.
///   GiantBell   (BlockType 51): temple bell on a gantry, swings ±45° in 8 beats; the bell bats you along its swing.
///                               block = pivot (top centre) down to the bell's lowest point: h = pivot→bell bottom, w = bell width.
///   GiantMallet (BlockType 52): mochi-mallet press: a 5 u wooden head slams onto the floor every 4 beats (1 beat shake first);
///                               under it = spat out sideways, next to it = the shockwave throws you up and away.
///                               block = the column: x = centre, y0 = floor top, y1 = gantry beam; w = head width.
/// No colliders (NavGraph routes over the floor under them); bots read Danger() and wait for the gap.
static class GiantArt
{
    static Sprite _bell, _head, _post, _pole, _rope;
    static Sprite Load(string n, Vector2 pivot)
    {
        var t = Resources.Load<Texture2D>("Giants/" + n);
        if (t == null) return null;
        t.filterMode = FilterMode.Bilinear; t.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, t.width, 0, SpriteMeshType.FullRect);   // 1 u wide
    }
    /// bell art 1 u wide, pivot = top of the rope loop
    public static Sprite Bell => _bell ??= Load("giant_bell", new Vector2(0.5f, 1f));
    /// mallet head 1 u wide, centre pivot
    public static Sprite Head => _head ??= Load("giant_mallet", new Vector2(0.5f, 0.5f));
    public static float BellAspect { get { var s = Bell; return s != null ? s.rect.height / s.rect.width : 1.55f; } }
    public static float HeadAspect { get { var s = Head; return s != null ? s.rect.height / s.rect.width : 0.5f; } }
    /// lacquered post, 1 u wide tile, pivot top
    public static Sprite Post => _post ??= Contraption.Tex(8, 8, (x, y) =>
        x < 1 || x > 6 ? Contraption.C : (x == 1 ? Contraption.LacquerDark : (x == 6 ? Contraption.LacquerDark : (y == 0 ? Contraption.LacquerDark : Contraption.Lacquer))),
        new Vector2(0.5f, 1f), 8);
    /// mallet handle: light wood pole, pivot bottom
    public static Sprite Pole => _pole ??= Contraption.Tex(8, 8, (x, y) =>
        x < 1 || x > 6 ? Contraption.C : (x == 1 || x == 6 ? Contraption.WoodDark : (y % 4 == 0 ? new Color(0.72f, 0.52f, 0.32f) : new Color(0.82f, 0.62f, 0.40f))),
        new Vector2(0.5f, 0f), 8);
    /// thick straw rope, pivot centre (scaled to length)
    public static Sprite Rope => _rope ??= Contraption.Tex(4, 4, (x, y) =>
        x == 0 || x == 3 ? new Color(0.45f, 0.33f, 0.18f) : ((x + y) % 2 == 0 ? new Color(0.86f, 0.70f, 0.42f) : new Color(0.74f, 0.58f, 0.32f)),
        new Vector2(0.5f, 0.5f), 4);

    /// gantry: two posts from the beam down to the floor + a lacquer beam with a gold lip
    public static void Gantry(Transform parent, float halfSpan, float postLen, float beamY)
    {
        foreach (float sx in new[] { -halfSpan, halfSpan })
            Contraption.Part(parent, "post", Post, new Vector3(sx, beamY, 0.06f), new Vector3(0.7f, postLen, 1f), -3);
        Contraption.Part(parent, "beam", KitArt.Beam, new Vector3(0f, beamY + 0.25f, 0.05f), new Vector3(halfSpan * 2f + 1.4f, 0.9f, 1f), -2);
    }

    public static void Thump(Vector2 at, float shake)
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector2 c = cam.transform.position;
        if (Mathf.Abs(at.x - c.x) > 15f || Mathf.Abs(at.y - c.y) > 9f) return;   // only when it's on screen
        CameraFollow.Instance?.Shake(shake, 0.16f);
        Sfx.Play("land", 0.9f);
    }
}

// ───────────────────────────────── 51 GIANT BELL ─────────────────────────────────
public class GiantBell : MovingHazard
{
    public float reach = 7f, bellW = 3.2f, amp = 0.78f, period = 4.6f, phase = 0f;
    Vector2 _piv; Transform _bell, _rope; float _bellH, _ropeLen;
    readonly Dictionary<RacerBody, float> _cd = new Dictionary<RacerBody, float>();
    public static int Hits;   // [Giant] log

    float Th(float t) => amp * Mathf.Sin(2f * Mathf.PI * (t / period + phase));
    float DTh(float t) => Mathf.Cos(2f * Mathf.PI * (t / period + phase));
    /// centre of the bell body (rope loop excluded) at time t
    Vector2 BodyAt(float t, out float th)
    {
        th = Th(t);
        float d = _ropeLen + _bellH * 0.58f;   // pivot → body centre
        return _piv + new Vector2(d * Mathf.Sin(th), -d * Mathf.Cos(th));
    }

    public void Init(bool live)
    {
        _piv = transform.position;
        _bellH = bellW * GiantArt.BellAspect;
        _ropeLen = Mathf.Max(0.4f, reach - _bellH);
        float floor = Contraption.GroundBelow(_piv + Vector2.down * 0.3f, reach + 6f) + 0.3f;
        if (floor < 1f) floor = reach + 0.4f;
        float half = (_ropeLen + _bellH) * Mathf.Sin(amp) + bellW * 0.5f + 0.8f;
        GiantArt.Gantry(transform, half, floor + 0.3f, 0.3f);
        _rope = Contraption.Part(transform, "rope", GiantArt.Rope, Vector3.zero, Vector3.one, 3).transform;
        _bell = Contraption.Part(transform, "bell", GiantArt.Bell, Vector3.zero, new Vector3(bellW, bellW, 1f), 5).transform;
        Place(Beat.T);
        if (!live) enabled = false;
    }

    void Place(float t)
    {
        float th = Th(t);
        Vector2 top = _piv + new Vector2(_ropeLen * Mathf.Sin(th), -_ropeLen * Mathf.Cos(th));
        _bell.position = new Vector3(top.x, top.y, -0.06f);
        _bell.localRotation = Quaternion.Euler(0f, 0f, th * Mathf.Rad2Deg);
        Vector2 d = top - _piv;
        _rope.position = new Vector3((_piv.x + top.x) * 0.5f, (_piv.y + top.y) * 0.5f, -0.05f);
        _rope.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
        _rope.localScale = new Vector3(0.32f, d.magnitude + 0.3f, 1f);
    }

    void Update()
    {
        if (_bell != null && BeatCull.Visible(_piv + Vector2.down * reach * 0.6f, reach + 4f)) Place(Beat.T);
    }

    bool Touch(Vector2 q, Vector2 c, float th, float pad)
    {
        Vector2 l = Quaternion.Euler(0f, 0f, -th * Mathf.Rad2Deg) * (q - c);
        float hw = bellW * 0.42f + Contraption.HALF_W * 0.8f + pad, hh = _bellH * 0.38f + Contraption.HALF_H * 0.85f + pad;
        if (Mathf.Abs(l.y) > hh) return false;
        float taper = Mathf.Lerp(0.72f, 1f, Mathf.InverseLerp(hh, -hh, l.y));   // the bell is narrower at the top
        return Mathf.Abs(l.x) < hw * taper;
    }

    void FixedUpdate()
    {
        if (_bell == null) return;
        float t = Beat.T; Vector2 c = BodyAt(t, out float th);
        float w = DTh(t);
        foreach (var r in RacerBody.All)
        {
            if (r == null) continue;
            Vector2 q = r.transform.position;
            if (!Touch(q, c, th, 0f)) continue;
            if (_cd.TryGetValue(r, out var until) && Time.time < until) continue;
            float dir = w >= 0f ? 1f : -1f;                         // theta growing = the bell moves right
            if (Mathf.Abs(w) < 0.3f) dir = q.x >= c.x ? 1f : -1f;   // end of a swing: off whichever side
            float pow = Mathf.Lerp(8f, 12f, Mathf.Abs(w));
            Contraption.Fling(r, dir * pow, 8.5f, true);
            _cd[r] = Time.time + 0.7f;
            Hits++;
            if (r.IsHuman) { GiantArt.Thump(c, 0.18f); Debug.Log($"[Giant] bell hit human dir {dir:+0;-0} pow {pow:0.0}"); }
        }
    }

    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        float span = (_ropeLen + _bellH) * Mathf.Sin(amp) + bellW + rad;
        if (Mathf.Abs(p.x - _piv.x) > span || p.y > _piv.y - _ropeLen + 1f || p.y < _piv.y - reach - 2.5f) return false;
        for (float t = 0f; t <= horizon; t += 0.05f)
        {
            float bt = Beat.Ahead(t);
            Vector2 c = BodyAt(bt, out float th);
            if (Touch(p, c, th, rad * 0.5f)) return true;
        }
        return false;
    }
    /// right under the pivot (lowest point) → keep going, don't stand there waiting
    public override bool Inside(Vector2 p) => Mathf.Abs(p.x - _piv.x) < bellW * 0.6f && p.y < _piv.y - _ropeLen && p.y > _piv.y - reach - 2f;
}

// ───────────────────────────────── 52 GIANT MALLET ─────────────────────────────────
public class GiantMallet : MovingHazard
{
    public float headW = 5f, floorY, beamY, beats = 4f, phaseBeats = 0f;
    public const float RISE = 4.5f;      // head bottom above the floor when raised (a full jump stays under it)
    float _cx, _headH; Transform _head, _pole; int _lastCycle = int.MinValue;
    readonly Dictionary<RacerBody, float> _cd = new Dictionary<RacerBody, float>();
    public static int Slams, Hits;

    float U(float t) => Mathf.Repeat(t / Beat.LEN + phaseBeats, beats);   // 0 = impact (on the beat)
    /// head bottom above the floor at beat-phase u
    float Lift(float u)
    {
        if (u < 0.5f) return 0f;                                   // sits on the floor after the slam
        if (u < 2f) { float k = (u - 0.5f) / 1.5f; return RISE * k * k * (3f - 2f * k); }   // rises
        if (u < beats - 1f) return RISE;                           // hangs
        if (u < beats - 0.18f) return RISE + 0.35f * Mathf.InverseLerp(beats - 1f, beats - 0.3f, u);   // wind-up: creeps up 0.35 u
        float s = Mathf.InverseLerp(beats - 0.18f, beats, u);      // slam (accelerating)
        return (RISE + 0.35f) * (1f - s * s);
    }
    bool Shaking(float u) => u >= beats - 1f && u < beats - 0.18f;

    public void Init(bool live)
    {
        _cx = transform.position.x;
        _headH = headW * GiantArt.HeadAspect;
        transform.position = new Vector3(_cx, floorY, 0f);
        float top = Mathf.Max(beamY - floorY, RISE + _headH + 0.3f);
        float half = headW * 0.5f + 0.7f;
        GiantArt.Gantry(transform, half, top + 0.1f, top);
        _pole = Contraption.Part(transform, "pole", GiantArt.Pole, Vector3.zero, new Vector3(0.75f, top + 1f, 1f), 3).transform;
        _head = Contraption.Part(transform, "head", GiantArt.Head, Vector3.zero, new Vector3(headW, headW, 1f), 5).transform;
        Place(Beat.T);
        if (!live) enabled = false;
    }

    void Place(float t)
    {
        float u = U(t), y = Lift(u);
        float jig = Shaking(u) ? Mathf.Sin(t * 70f) * 0.08f : 0f;
        _head.localPosition = new Vector3(jig, y + _headH * 0.5f, -0.06f);
        _pole.localPosition = new Vector3(jig, y + _headH * 0.8f, -0.04f);
    }

    void Update()
    {
        if (_head != null && BeatCull.Visible(new Vector2(_cx, floorY + 3f), headW + 6f)) Place(Beat.T);
    }

    void FixedUpdate()
    {
        if (_head == null) return;
        float t = Beat.T, u = U(t), y = Lift(u);
        int cyc = Mathf.FloorToInt((t / Beat.LEN + phaseBeats) / beats);
        bool impact = cyc != _lastCycle && _lastCycle != int.MinValue && u < 0.5f;
        if (cyc != _lastCycle && (u < 0.5f || _lastCycle == int.MinValue)) _lastCycle = cyc;
        float hx = headW * 0.5f, bottom = floorY + y, topY = bottom + _headH;
        bool falling = u >= beats - 0.18f || u < 0.5f;
        if (impact) { Slams++; GiantArt.Thump(new Vector2(_cx, floorY), 0.22f); }
        foreach (var r in RacerBody.All)
        {
            if (r == null) continue;
            Vector2 q = r.transform.position;
            float dx = q.x - _cx;
            if (_cd.TryGetValue(r, out var until) && Time.time < until) continue;
            bool under = Mathf.Abs(dx) < hx + Contraption.HALF_W * 0.7f && q.y - Contraption.HALF_H < topY && q.y + Contraption.HALF_H > bottom;
            if (under)
            {
                if (falling || y < 1.6f)
                {   // squashed: spat out sideways toward the nearer edge
                    float dir = dx >= 0f ? 1f : -1f;
                    Contraption.Fling(r, dir * 12f, 6.5f, true);
                    _cd[r] = Time.time + 0.6f; Hits++;
                    if (r.IsHuman) Debug.Log($"[Giant] mallet squash human dir {dir:+0;-0}");
                }
                else if (q.y < bottom)
                {   // jumped into the underside of the hanging head: bonk back down
                    var rb = r.Rb; if (rb != null && rb.linearVelocity.y > 0f) rb.linearVelocity = new Vector2(rb.linearVelocity.x, -2f);
                    _cd[r] = Time.time + 0.3f;
                }
                continue;
            }
            if (impact)
            {   // shockwave along the floor next to the head
                float feet = q.y - Contraption.HALF_H;
                if (Mathf.Abs(dx) < hx + 3.2f && feet > floorY - 0.4f && feet < floorY + 0.9f)
                {
                    float dir = dx >= 0f ? 1f : -1f;
                    Contraption.Fling(r, dir * 7f, 9f, false);
                    _cd[r] = Time.time + 0.5f; Hits++;
                    if (r.IsHuman) Debug.Log("[Giant] mallet shockwave human");
                }
            }
        }
    }

    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        if (Mathf.Abs(p.x - _cx) > headW * 0.5f + rad + 0.3f || p.y > floorY + RISE + _headH || p.y < floorY - 1f) return false;
        for (float t = 0f; t <= horizon; t += 0.05f)
            if (floorY + Lift(U(Beat.Ahead(t))) < p.y + Contraption.HALF_H + 0.4f) return true;
        return false;
    }
}
