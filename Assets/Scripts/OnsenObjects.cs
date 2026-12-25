using UnityEngine;

/// Task 61 / KRIS 09:27 (3) — «Snowy Onsen Mountain» (preview trial O, maps2 data).
///   IceSlide (BlockType 45): solid ice luge slab; speed = constant downhill push in u/s (+ right / - left) while standing on it.
///   SnowFan  (BlockType 46): snow blower wind zone (block = zone, y0 = floor); speed = sideways push u/s (ground and air),
///            distance = phase beat-s, beat = on/off pattern per beat ("xx.." = 2 beats on, 2 off). Never kills.
/// The onsen Geyser launcher (BlockType 44 with colorHex "steam") lives in ForgeObjects.cs.
public class IceSlide : MonoBehaviour
{
    public float speed = 4f;
    BoxCollider2D _col; SpriteRenderer _ice; readonly Collider2D[] _hits = new Collider2D[16];
    Vector2 _c; float _w; int _f = -1;

    public void Init(float w, float h)
    {
        _col = GetComponent<BoxCollider2D>();
        var sr = GetComponent<SpriteRenderer>(); if (sr != null) sr.enabled = false;
        var b = new GameObject("ice"); b.transform.SetParent(transform.parent, false);
        b.transform.position = new Vector3(transform.position.x, transform.position.y, -0.02f);
        _ice = b.AddComponent<SpriteRenderer>(); _ice.sprite = Frame(0, speed < 0f); _ice.drawMode = SpriteDrawMode.Tiled;
        _ice.size = new Vector2(w, h); _ice.sortingOrder = 2;
        _c = transform.position; _w = w;
    }

    void Update()
    {
        if (_ice == null || !BeatCull.Visible(_c, _w * 0.5f + 1f)) return;
        int f = Mathf.FloorToInt(Time.time * Mathf.Abs(speed) * 4f);
        if (f != _f) { _f = f; _ice.sprite = Frame(f, speed < 0f); }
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

    // glossy blue ice, snow lip on top, pale chevrons crawling downhill
    static Sprite[] _fr;
    static Sprite Frame(int f, bool left)
    {
        if (_fr == null)
        {
            _fr = new Sprite[16];
            Color snow = new Color(0.96f, 0.98f, 1f), snowD = new Color(0.80f, 0.88f, 0.97f), deep = new Color(0.36f, 0.62f, 0.86f),
                  mid = new Color(0.55f, 0.80f, 0.96f), chev = new Color(0.84f, 0.95f, 1f), gloss = new Color(0.95f, 1f, 1f);
            for (int i = 0; i < 16; i++)
            {
                int sh = (i % 8) * 2; bool lf = i >= 8;
                _fr[i] = Contraption.Tex(16, 16, (x, y) =>
                {
                    if (y > 13) return snow;
                    if (y == 13) return snowD;
                    if (y < 2) return deep;
                    if (y == 12 && (x % 5) < 3) return gloss;
                    int xx = lf ? x : 15 - x;
                    int k = ((xx + sh) - Mathf.Abs(y - 7) + 64) & 15;
                    if (k < 2 && y > 3 && y < 11) return chev;
                    return Color.Lerp(deep, mid, (y - 2) / 10f);
                }, new Vector2(0.5f, 0.5f), 16);
            }
        }
        return _fr[((f % 8) + 8) % 8 + (left ? 8 : 0)];
    }
}

public class SnowFan : MonoBehaviour
{
    public float x0, x1, y0, y1, speed = -6f, phase;
    public string pattern = "xx..";
    const int FLAKES = 26;
    readonly Transform[] _fl = new Transform[FLAKES]; readonly SpriteRenderer[] _fs = new SpriteRenderer[FLAKES];
    readonly float[] _ph = new float[FLAKES];
    Transform _rotor; SpriteRenderer _body;
    float _on;   // 0..1 visual blend

    public void Init(bool interactive)
    {
        transform.position = Vector3.zero;
        float ux = speed < 0f ? x1 : x0;   // the machine sits at the upwind end
        float dir = speed < 0f ? -1f : 1f;
        _body = Contraption.Part(transform, "blower", Body, new Vector3(ux - dir * 0.2f, y0 + 1.1f, 0.05f), new Vector3(-dir, 1f, 1f), 4);
        var rs = Contraption.Part(transform, "rotor", Rotor, new Vector3(ux + dir * 0.35f, y0 + 1.2f, 0.04f), Vector3.one, 5);
        _rotor = rs.transform;
        for (int i = 0; i < FLAKES; i++)
        {
            _fs[i] = Contraption.Part(transform, "flake", Flake, Vector3.zero, Vector3.one * (0.6f + 0.5f * ((i * 7) % 5) / 4f), 6);
            _fl[i] = _fs[i].transform; _ph[i] = Mathf.Repeat(i * 0.618f, 1f);
        }
        if (!interactive) { enabled = false; foreach (var s in _fs) s.enabled = false; }
    }

    bool OnAt(float t)
    {
        if (string.IsNullOrEmpty(pattern)) return true;
        int k = Mathf.FloorToInt((t - phase) / Beat.LEN);
        return pattern[((k % pattern.Length) + pattern.Length) % pattern.Length] == 'x';
    }
    /// wind-up: the last half beat before an off→on switch
    bool Winding(float t) => !OnAt(t) && OnAt(t + Beat.LEN * 0.5f);
    public bool On => OnAt(Beat.T);

    void Update()
    {
        var mid = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
        if (!BeatCull.Visible(mid, (x1 - x0) * 0.5f + 2f)) return;
        float t = Beat.T; bool on = OnAt(t), wind = Winding(t);
        _on = Mathf.MoveTowards(_on, on ? 1f : (wind ? 0.35f : 0f), Time.deltaTime * 6f);
        _rotor.Rotate(0f, 0f, -Mathf.Sign(speed) * (120f + 1500f * _on) * Time.deltaTime);
        float jitter = wind ? 0.06f * Mathf.Sin(Time.time * 70f) : 0f;
        _body.transform.localScale = new Vector3(_body.transform.localScale.x, 1f + jitter, 1f);
        float span = x1 - x0, h = y1 - y0, dir = Mathf.Sign(speed);
        for (int i = 0; i < FLAKES; i++)
        {
            _ph[i] = Mathf.Repeat(_ph[i] + Time.deltaTime * (0.05f + _on * Mathf.Abs(speed) / span * (0.8f + 0.4f * ((i * 3) % 5) / 4f)), 1f);
            float p = dir > 0f ? _ph[i] : 1f - _ph[i];
            float yy = y0 + 0.3f + Mathf.Repeat(i * 0.377f, 1f) * (h - 0.6f) + 0.25f * Mathf.Sin(Time.time * 3f + i);
            _fl[i].localPosition = new Vector3(x0 + p * span, yy, 0f);
            _fl[i].localScale = new Vector3((0.6f + 1.6f * _on), 0.6f, 1f) * (0.7f + 0.4f * ((i * 7) % 5) / 4f);
            _fs[i].color = new Color(1f, 1f, 1f, 0.15f + 0.7f * _on);
        }
    }

    void FixedUpdate()
    {
        if (!OnAt(Beat.T)) return;
        var col = RacerBody.All;
        for (int i = col.Count - 1; i >= 0; i--)
        {
            var r = col[i];
            if (r == null || GhostFly.IsPhys(r)) continue;
            Vector2 p = r.transform.position;
            if (p.x < x0 || p.x > x1 || p.y - Contraption.HALF_H > y1 || p.y + Contraption.HALF_H < y0) continue;
            var rb = r.Rb; if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) continue;
            rb.position += new Vector2(speed * Time.fixedDeltaTime, 0f);
        }
    }

    // ── procedural sprites ─────────
    static Sprite _bodyS, _rot, _flake;
    // snow blower box (faces +x before the flip): red housing, dark intake grille
    static Sprite Body => _bodyS ??= Contraption.Tex(24, 32, (px, py) =>
    {
        if (px < 2 || py < 1 || py > 30) return Contraption.C;
        Color red = new Color(0.86f, 0.24f, 0.2f), redD = new Color(0.55f, 0.12f, 0.12f), metal = new Color(0.32f, 0.34f, 0.4f);
        if (py < 5) return metal;                                     // skid
        if (px > 17) return (py % 3 == 0) ? new Color(0.15f, 0.15f, 0.2f) : metal;   // grille toward the wind
        if (px < 4 || py > 27) return redD;
        if (py == 26 && px > 5) return new Color(1f, 0.85f, 0.5f);
        return red;
    }, new Vector2(0.5f, 0.5f), 16);
    static Sprite Rotor => _rot ??= Contraption.Tex(16, 16, (px, py) =>
    {
        float dx = px - 7.5f, dy = py - 7.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
        if (r > 7.5f) return Contraption.C;
        if (r < 1.8f) return new Color(0.9f, 0.9f, 0.95f);
        float a = Mathf.Atan2(dy, dx); bool blade = Mathf.Repeat(a * 3f / Mathf.PI, 2f) < 0.8f;
        return blade ? new Color(0.85f, 0.88f, 0.95f) : new Color(0.2f, 0.22f, 0.28f, 0.9f);
    }, new Vector2(0.5f, 0.5f), 16);
    static Sprite Flake => _flake ??= Contraption.Tex(8, 4, (px, py) =>
    {
        float u = Mathf.Abs(px - 3.5f) / 4f, v = Mathf.Abs(py - 1.5f) / 2f;
        float a = Mathf.Clamp01(1f - u * u - v * v);
        return new Color(1f, 1f, 1f, a);
    }, new Vector2(0.5f, 0.5f), 16);
}
