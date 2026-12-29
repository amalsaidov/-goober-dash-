using System.Collections.Generic;
using UnityEngine;

/// DASHANIM (Kris 24.12 03:28): push-off dust at the dash start, speed streaks while dashing, brake puffs on the exit.
/// One shared pool (≤48 sprites) for all racers; off-screen racers spawn nothing.
public class DashFx : MonoBehaviour
{
    struct P { public SpriteRenderer sr; public float t, life, s0x, s1x, s0y, s1y, a; public Vector2 v; public bool streak; }
    static DashFx _inst;
    readonly List<P> _ps = new List<P>();
    const int MAX = 48;

    static DashFx Inst
    {
        get
        {
            if (_inst == null) { var go = new GameObject("DashFx"); _inst = go.AddComponent<DashFx>(); }
            return _inst;
        }
    }

    static bool OnScreen(Vector2 at)
    {
        var cam = Camera.main; if (cam == null) return true;
        var vp = cam.WorldToViewportPoint(at);
        return vp.x > -0.1f && vp.x < 1.1f && vp.y > -0.1f && vp.y < 1.1f;
    }

    static readonly Color DUST = new Color(0.93f, 0.89f, 0.82f, 0.75f);

    /// feet = bottom-centre of the racer, dir = dash direction (+1 right)
    public static void Start(Vector2 feet, int dir, bool grounded, int sortOrder)
    {
        if (Opts.ReduceMotion || !OnScreen(feet)) return;
        var fx = Inst;
        if (grounded)
            for (int i = 0; i < 6; i++)
                fx.Spawn(feet + new Vector2(-dir * Random.Range(0.05f, 0.45f), Random.Range(0.02f, 0.18f)),
                         new Vector2(-dir * Random.Range(2.2f, 5f), Random.Range(0.4f, 1.8f)), DUST,
                         Random.Range(0.28f, 0.42f), Random.Range(0.8f, 1.2f), 0.38f, sortOrder - 1);
        else   // air burst: a soft ring of puffs behind the body
            for (int i = 0; i < 5; i++)
            {
                float a = (Random.Range(-70f, 70f) + (dir > 0 ? 180f : 0f)) * Mathf.Deg2Rad;
                fx.Spawn(feet + new Vector2(-dir * 0.3f, 0.8f), new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(2f, 3.5f),
                         new Color(1f, 1f, 1f, 0.55f), 0.25f, 0.75f, 0.3f, sortOrder - 1);
            }
    }

    /// KRIS 12-28 18:5x press corridor: a slab hits the floor = a dust line puffing out along the impact face
    public static void SlamDust(Vector2 at, float width, int sortOrder)
    {
        if (Opts.ReduceMotion || !OnScreen(at)) return;
        var fx = Inst; int n = Mathf.Clamp(Mathf.RoundToInt(width * 2.4f), 4, 10);
        for (int i = 0; i < n; i++)
        {
            float k = (i + Random.Range(0.1f, 0.9f)) / n, sx = Mathf.Lerp(-1f, 1f, k);
            fx.Spawn(at + new Vector2(sx * width * 0.5f, Random.Range(0f, 0.12f)),
                     new Vector2(Mathf.Sign(sx) * Random.Range(1.6f, 3.2f), Random.Range(0.2f, 1.2f)),
                     DUST, Random.Range(0.28f, 0.4f), Random.Range(0.8f, 1.15f), 0.4f, sortOrder - 1);
        }
    }

    /// KRIS 12-29 18:5x-b: a heavy hammer head dragged along the floor = a small dust wisp kicked back-up (dir = where it trails)
    public static void DragDust(Vector2 at, int dir, int sortOrder)
    {
        if (Opts.ReduceMotion || !OnScreen(at)) return;
        Inst.Spawn(at + new Vector2(Random.Range(-0.08f, 0.08f), Random.Range(0f, 0.06f)),
                   new Vector2(dir * Random.Range(0.6f, 1.6f), Random.Range(0.5f, 1.3f)),
                   DUST, Random.Range(0.14f, 0.2f), Random.Range(0.4f, 0.55f), Random.Range(0.28f, 0.38f), sortOrder - 1);
    }

    /// DJ0: double jump = a small smoke cloud kicked off under the feet (puffs spread sideways and sink, grey-white)
    public static void DjPuff(Vector2 feet, int sortOrder)
    {
        if (Opts.ReduceMotion || !OnScreen(feet)) return;
        var fx = Inst;
        for (int i = 0; i < 7; i++)
        {
            float k = (i + Random.Range(0.1f, 0.9f)) / 7f;                // -1..1 across the cloud
            float sx = Mathf.Lerp(-1f, 1f, k);
            fx.Spawn(feet + new Vector2(sx * 0.28f, Random.Range(-0.08f, 0.08f)),
                     new Vector2(sx * Random.Range(2.2f, 3.4f), Random.Range(-1.6f, -0.5f)),
                     new Color(0.95f, 0.95f, 0.97f, 0.8f), Random.Range(0.3f, 0.42f), Random.Range(0.85f, 1.15f), 0.42f, sortOrder - 1);
        }
    }

    /// task 49 (G9): the human's death = a puff of smoke + sakura petals at the spot (death has a beat, not a teleport)
    public static void DeathPoof(Vector2 center, int sortOrder)
    {
        if (!OnScreen(center)) return;
        var fx = Inst; bool calm = Opts.ReduceMotion;
        for (int i = 0; i < 8; i++)   // smoke ring
        {
            float a = (i + Random.Range(0f, 0.6f)) / 8f * Mathf.PI * 2f;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            fx.Spawn(center + d * 0.25f, d * (calm ? 1.2f : Random.Range(3f, 4.6f)), new Color(0.96f, 0.95f, 0.97f, 0.85f),
                     Random.Range(0.42f, 0.55f), Random.Range(1.1f, 1.45f), 0.5f, sortOrder + 1);
        }
        if (calm) return;
        for (int i = 0; i < 6; i++)   // petals
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            fx.Spawn(center, new Vector2(Mathf.Cos(a), Mathf.Sin(a) + 0.6f) * Random.Range(3.5f, 6f), new Color(1f, 0.62f, 0.78f, 0.95f),
                     Random.Range(0.16f, 0.22f), 0.08f, Random.Range(0.55f, 0.75f), sortOrder + 2);
        }
    }

    /// thin streaks left behind the body while the dash is fast
    public static void Streak(Vector2 center, int dir, int sortOrder)
    {
        if (Opts.ReduceMotion || !OnScreen(center)) return;
        var fx = Inst;
        var at = center + new Vector2(-dir * Random.Range(0.5f, 1.0f), Random.Range(-0.55f, 0.55f));
        fx.Spawn(at, new Vector2(-dir * 3f, 0f), new Color(1f, 1f, 1f, 0.6f), 0f, 0f, 0.18f, sortOrder - 1, true);
    }

    /// feet catch the ground after a dash: two small puffs forward
    public static void Brake(Vector2 feet, int dir, int sortOrder)
    {
        if (Opts.ReduceMotion || !OnScreen(feet)) return;
        var fx = Inst;
        for (int i = 0; i < 3; i++)
            fx.Spawn(feet + new Vector2(dir * Random.Range(0.1f, 0.35f), 0.06f),
                     new Vector2(dir * Random.Range(0.8f, 2.2f), Random.Range(0.3f, 1.0f)), DUST,
                     0.22f, 0.6f, 0.3f, sortOrder - 1);
    }

    /// KRIS 12-29 00:0x COMET afterimage: a tinted copy of the body sprite that fades out where it was (own small pool)
    struct G { public SpriteRenderer sr; public float t, life, a; }
    readonly List<G> _gs = new List<G>();
    public static void Ghost(SpriteRenderer src, Color tint, float life)
    {
        if (src == null || src.sprite == null || !OnScreen(src.transform.position)) return;
        var fx = Inst; int idx = -1;
        for (int i = 0; i < fx._gs.Count; i++) if (!fx._gs[i].sr.enabled) { idx = i; break; }
        if (idx < 0)
        {
            if (fx._gs.Count >= 24) return;
            var go = new GameObject("ghost"); go.transform.SetParent(fx.transform, false);
            fx._gs.Add(new G { sr = go.AddComponent<SpriteRenderer>() }); idx = fx._gs.Count - 1;
        }
        var g = fx._gs[idx]; var t = g.sr.transform;
        g.sr.enabled = true; g.sr.sprite = src.sprite; g.sr.flipX = src.flipX; g.sr.color = tint;
        g.sr.sortingLayerID = src.sortingLayerID; g.sr.sortingOrder = src.sortingOrder - 1;
        t.position = src.transform.position + new Vector3(0f, 0f, 0.05f); t.rotation = src.transform.rotation; t.localScale = src.transform.lossyScale;
        g.t = 0f; g.life = life; g.a = tint.a; fx._gs[idx] = g;
    }

    void Spawn(Vector2 at, Vector2 v, Color col, float s0, float s1, float life, int order, bool streak = false)
    {
        int idx = -1;
        for (int i = 0; i < _ps.Count; i++) if (!_ps[i].sr.enabled) { idx = i; break; }
        if (idx < 0)
        {
            if (_ps.Count >= MAX) return;
            var go = new GameObject("dfx"); go.transform.SetParent(transform, false);
            var sr0 = go.AddComponent<SpriteRenderer>(); sr0.sprite = PowerUp.GlowSprite();
            _ps.Add(new P { sr = sr0 }); idx = _ps.Count - 1;
        }
        var p = _ps[idx];
        p.sr.enabled = true; p.sr.color = col; p.sr.sortingOrder = order;
        p.sr.transform.position = new Vector3(at.x, at.y, -0.3f);
        p.t = 0f; p.life = life; p.v = v; p.a = col.a; p.streak = streak;
        if (streak) { p.s0x = 1.1f; p.s1x = 0.3f; p.s0y = p.s1y = 0.07f; }
        else { p.s0x = p.s0y = s0; p.s1x = p.s1y = s1; }
        p.sr.transform.localScale = new Vector3(p.s0x, p.s0y, 1f);
        _ps[idx] = p;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < _ps.Count; i++)
        {
            var p = _ps[i]; if (!p.sr.enabled) continue;
            p.t += dt;
            if (p.t >= p.life) { p.sr.enabled = false; _ps[i] = p; continue; }
            p.v *= 1f - 4f * dt;
            p.sr.transform.position += (Vector3)(p.v * dt);
            float k = p.t / p.life;
            p.sr.transform.localScale = new Vector3(Mathf.Lerp(p.s0x, p.s1x, k), Mathf.Lerp(p.s0y, p.s1y, k), 1f);
            var c = p.sr.color; c.a = p.a * (1f - k * k); p.sr.color = c;
            _ps[i] = p;
        }
        for (int i = 0; i < _gs.Count; i++)
        {
            var g = _gs[i]; if (!g.sr.enabled) continue;
            g.t += dt;
            if (g.t >= g.life) { g.sr.enabled = false; _gs[i] = g; continue; }
            var c = g.sr.color; c.a = g.a * (1f - g.t / g.life); g.sr.color = c;
            _gs[i] = g;
        }
    }
}
