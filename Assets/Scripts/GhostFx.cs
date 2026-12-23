using UnityEngine;

/// A5 (Kris): an eliminated racer doesn't just vanish — it turns into a pale translucent ghost with a
/// sakura-petal halo, floats up with a gentle sway and fades out. RacePlayer starts it (Begin) and
/// undoes it on Revive (End). The pose is frozen and the facing kept (never mirrored).
public class GhostFx : MonoBehaviour
{
    public const float DURATION = 2.8f;            // rise 2.5 s, then fade out 0.3 s
    const float RISE = 1.6f, RISE_T = 2.5f, TINT_T = 0.3f;
    const int   HALO = 7, LOOSE = 4;
    static readonly Color GHOST = new Color(0.85f, 0.92f, 1f, 0.55f);
    static readonly Color GHOST_FREE = new Color(0.9f, 0.96f, 1f, 0.8f);
    static readonly Color PETAL = new Color(1f, 0.62f, 0.78f, 1f);
    static Sprite _petal;

    CharacterRunner _cr; SpriteRenderer _sr; Rigidbody2D _rb;
    Collider2D[] _cols; bool[] _colOn; bool _simulated = true;
    Color _srColor = Color.white, _from;
    Vector3 _base; float _t0; bool _on;
    Vector3 _headLocal; bool _hasHead;   // head-top point in the body sprite's local space (follows tilt + facing)

    // head column of each hero's idle sprite (fraction of the sprite width, measured from the PNGs; the
    // idle frames are cropped tight, so the sprite's top edge is the top of the hair)
    public static readonly System.Collections.Generic.Dictionary<string, float> HEAD_X = new System.Collections.Generic.Dictionary<string, float>
    { { "hoodie", 0.50f }, { "flowers", 0.44f }, { "mechanic", 0.54f }, { "athlete", 0.49f }, { "courier", 0.57f } };
    const float PETAL_SIZE = 0.16f;

    SpriteRenderer _aura;   // soft pale copy behind the body so the ghost reads on busy backdrops
    Transform _halo; SpriteRenderer[] _ring; Transform[] _loose; Vector2[] _looseV; float[] _looseT;

    public bool Active => _on;
    /// D4: free-flying ghost (the finished human chose ПРИЗРАК) — GhostFly moves the root; no rise, no fade-out.
    public bool Free { get; private set; }
    public void BeginFree() { if (_on) End(); Free = true; Begin(); }
    /// M1: physical ghost — same look as the free ghost, but body/colliders stay on and the art keeps animating
    public bool Physical { get; private set; }
    bool _physWas;
    public void BeginPhysical() { if (_on) End(); Free = true; Physical = true; Begin(); }
    /// world y just above the petal ring (name tags sit over it)
    public float HaloTop => _halo != null ? _halo.position.y + 0.18f : transform.position.y + 1.5f;

    public void Begin()
    {
        if (_on) return;
        _cr = GetComponent<CharacterRunner>();
        _sr = _cr != null ? _cr.BodyRenderer : null;
        if (_sr == null)    // no painted art: fall back to any child renderer
            foreach (var r in GetComponentsInChildren<SpriteRenderer>()) if (r.gameObject != gameObject) { _sr = r; break; }
        if (_sr == null) return;

        _on = true; _t0 = Time.time; _base = transform.position;
        if (_cr != null && !Physical) { _cr.Ghost = true; _cr.GhostPose(); }
        _srColor = _sr.color; _from = _sr.color;

        // nobody bonks / lands on a ghost, gravity no longer pulls it
        _rb = GetComponent<Rigidbody2D>();
        if (_rb != null && !Physical) { _rb.linearVelocity = Vector2.zero; _simulated = _rb.simulated; _rb.simulated = false; }
        _cols = GetComponents<Collider2D>(); _colOn = new bool[_cols.Length];
        // halo anchored to the frozen sprite's head: top edge of the (upright idle) sprite + 0.12 u, x on the head
        // column — so it sits above the hair for every hero and follows the facing (TransformPoint includes the flip)
        _sr.transform.localRotation = Quaternion.identity;
        var spr = _sr.sprite;
        if (spr != null)
        {
            float hx = 0.5f;
            if (_cr != null && HEAD_X.TryGetValue(_cr.SetName, out var v)) hx = v;
            var b = spr.bounds;
            _headLocal = new Vector3(b.min.x + b.size.x * hx, b.max.y, 0f);
            _hasHead = true;
        }
        else _hasHead = false;
        for (int i = 0; i < _cols.Length; i++) { _colOn[i] = _cols[i].enabled; if (!Physical) _cols[i].enabled = false; }

        BuildHalo();
        ApplyHaloStyle();
        _halo.gameObject.SetActive(true);
        if (_aura == null)
        {
            var ag = new GameObject("GhostAura"); ag.transform.SetParent(_sr.transform, false);
            ag.transform.localScale = Vector3.one * 1.07f;
            _aura = ag.AddComponent<SpriteRenderer>();
            _aura.sortingLayerID = _sr.sortingLayerID; _aura.sortingOrder = _sr.sortingOrder - 1;
        }
        _aura.gameObject.SetActive(true);
        for (int i = 0; i < LOOSE; i++) { _looseT[i] = -1f; _loose[i].gameObject.SetActive(false); }
    }

    public void End()
    {
        Free = false; _physWas = Physical;
        if (Physical) { Physical = false; GhostFly.OnPhysEnded(gameObject); }
        if (!_on) { if (_halo != null) _halo.gameObject.SetActive(false); return; }
        _on = false;
        if (_cr != null) _cr.Ghost = false;
        if (_sr != null) { _sr.color = new Color(_srColor.r, _srColor.g, _srColor.b, 1f); _sr.transform.localRotation = Quaternion.identity; }
        if (_rb != null && !_physWas) _rb.simulated = _simulated;
        if (_cols != null) for (int i = 0; i < _cols.Length; i++) if (_cols[i] != null) _cols[i].enabled = _colOn[i];
        if (_halo != null) _halo.gameObject.SetActive(false);
        if (_aura != null) _aura.gameObject.SetActive(false);
        if (_loose != null) foreach (var l in _loose) if (l != null) l.gameObject.SetActive(false);
    }

    /// U36: the human's ghost wears the halo chosen in the shop (colour + petals / glowing dots); bots keep sakura
    Color _petalC = PETAL; bool _dots;
    void ApplyHaloStyle()
    {
        var rp = GetComponent<RacePlayer>();
        var d = rp != null && rp.isHuman ? Cosmetics.Halo : Cosmetics.HALOS[0];
        _petalC = new Color(d.a.r, d.a.g, d.a.b, 1f); _dots = d.style == 1;
        var spr = _dots ? Cosmetics.Dot() : _petal;
        foreach (var r in _ring) r.sprite = spr;
        foreach (var l in _loose) l.GetComponent<SpriteRenderer>().sprite = spr;
    }

    void BuildHalo()
    {
        if (_halo != null) return;
        if (_petal == null) _petal = SakuraPetals.MakePetal();
        // not parented to the racer: the root is squashed/stretched by PlayerController and gets disabled at the end
        _halo = new GameObject(name + "_GhostHalo").transform;
        _ring = new SpriteRenderer[HALO];
        for (int i = 0; i < HALO; i++) _ring[i] = Petal(_halo, "p" + i);
        _loose = new Transform[LOOSE]; _looseV = new Vector2[LOOSE]; _looseT = new float[LOOSE];
        for (int i = 0; i < LOOSE; i++) _loose[i] = Petal(_halo, "loose" + i).transform;
    }

    SpriteRenderer Petal(Transform parent, string n)
    {
        var go = new GameObject(n);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * PETAL_SIZE;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = _petal; r.color = PETAL;
        r.sortingLayerID = _sr.sortingLayerID; r.sortingOrder = _sr.sortingOrder + 1;
        return r;
    }

    void LateUpdate()
    {
        if (!_on || _sr == null) return;
        float t = Time.time - _t0;

        // pale blue-white over 0.3 s, then hold at 45 %, fade to 0 over the last 0.3 s
        // P2: the free-flying ghost is stronger (more opaque + a wider pulsing glow) so it reads on busy backdrops
        Color G = Free ? GHOST_FREE : GHOST;
        float a = G.a;
        if (t > RISE_T && !Free) a *= Mathf.Clamp01(1f - (t - RISE_T) / (DURATION - RISE_T));
        Color c = t < TINT_T ? Color.Lerp(_from, G, t / TINT_T) : G;
        if (t >= TINT_T) c.a = a;
        _sr.color = c;
        _aura.sprite = _sr.sprite;   // frozen pose, but keep in step
        float auraA = Free ? 0.46f + 0.12f * Mathf.Sin(t * 3.1f) : 0.28f;
        _aura.transform.localScale = Vector3.one * (Free ? 1.13f + 0.02f * Mathf.Sin(t * 3.1f) : 1.07f);
        _aura.color = Free ? new Color(0.62f, 0.9f, 1f, auraA * Mathf.Clamp01(t / TINT_T))
                           : new Color(0.8f, 0.92f, 1f, auraA * Mathf.Clamp01(t / TINT_T) * (c.a / G.a));
        float k = c.a / G.a;   // 0..~2 (starts opaque) → petals follow the ghost
        k = Mathf.Clamp01(k);

        // float up with an ease-out, gentle sine sway and a slight tilt
        float up = RISE * (1f - Mathf.Pow(1f - Mathf.Clamp01(t / RISE_T), 2f)) + Mathf.Max(0f, t - RISE_T) * 0.4f;
        float sway = Mathf.Sin(t * 2.6f) * 0.12f;
        if (Physical) { }   // CharacterRunner keeps animating the art (run/jump poses, lean)
        else if (Free) _sr.transform.localPosition = new Vector3(sway * 0.5f, -0.5f + Mathf.Sin(t * 1.9f) * 0.08f, 0f);
        else
        {
            transform.position = _base + new Vector3(sway, up, 0f);
            _sr.transform.localPosition = new Vector3(0f, -0.5f, 0f);
        }
        if (!Physical) _sr.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2.6f + 0.6f) * 4f);

        // halo: petals on a flat ellipse above the head, orbiting ~90°/s; the near half draws over the head
        Vector3 hc = _hasHead ? _sr.transform.TransformPoint(_headLocal) + new Vector3(0f, 0.18f, 0f)
                              : transform.position + new Vector3(0f, 1.3f, 0f);
        _halo.position = hc;
        float spin = t * 90f * Mathf.Deg2Rad;
        for (int i = 0; i < HALO; i++)
        {
            float ang = spin + i * Mathf.PI * 2f / HALO;
            float s = Mathf.Sin(ang);
            bool front = s < 0f;   // lower half of the ellipse = nearer to the viewer
            var pt = _ring[i].transform;
            pt.localPosition = new Vector3(Mathf.Cos(ang) * 0.30f, s * 0.09f, 0f);
            pt.localRotation = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg + 90f);
            float pk = _dots ? 0.8f + 0.25f * Mathf.Sin(t * 5f + i * 1.7f) : 1f;
            pt.localScale = Vector3.one * (PETAL_SIZE * (front ? 1.05f : 0.85f) * pk);
            if (_dots) pt.localRotation = Quaternion.identity;
            _ring[i].sortingOrder = _sr.sortingOrder + (front ? 1 : -1);
            var pc = _petalC; pc.a *= k * (front ? 1f : 0.8f); _ring[i].color = pc;
        }

        // a few loose petals drift off as it rises
        for (int i = 0; i < LOOSE; i++)
        {
            float due = 0.45f + i * 0.55f;
            var l = _loose[i];
            if (_looseT[i] < 0f && t >= due)
            {
                _looseT[i] = t; l.gameObject.SetActive(true);
                l.position = hc + new Vector3((i % 2 == 0 ? -0.3f : 0.3f), 0f, 0f);
                _looseV[i] = new Vector2((i % 2 == 0 ? -0.35f : 0.35f), -0.25f);
            }
            if (_looseT[i] < 0f) continue;
            float lt = t - _looseT[i];
            if (lt > 1.2f) { l.gameObject.SetActive(false); continue; }
            l.position += new Vector3(_looseV[i].x + Mathf.Sin(lt * 5f + i) * 0.3f, _looseV[i].y - lt * 0.6f, 0f) * Time.deltaTime;
            l.Rotate(0f, 0f, (i % 2 == 0 ? 180f : -160f) * Time.deltaTime);
            var lr = l.GetComponent<SpriteRenderer>();
            var lc = _petalC; lc.a *= Mathf.Clamp01(1f - lt / 1.2f) * Mathf.Max(k, 0.3f); lr.color = lc;
        }
    }

    void OnDisable() { if (_halo != null) _halo.gameObject.SetActive(false); }
    void OnDestroy() { if (_halo != null) Destroy(_halo.gameObject); }
}
