using System.Collections.Generic;
using UnityEngine;

/// TASKS40 #8 «Цепь на двоих» (super round, Levels/final_chain «Башня цепи»): the racers are chained in pairs
/// (human + the next bot, then bot pairs). The chain is a rope constraint solved here every physics step (max length only:
/// positions pulled back to LEN, the separating velocity removed; a grounded partner is the heavier anchor = "ДЕРЖУ"), drawn as
/// gold lantern links that sag when slack and brighten when taut. The tide rises from the sea on the beat (a step per beat,
/// growing) — a partner whose feet go under the water drowns the whole duo (RaceManager.ChainDrown). A bot waits (stands)
/// when its partner hangs back on the chain, so the pair moves together; a respawned partner is brought back to its mate.
[DefaultExecutionOrder(1000)]   // after the racers' own FixedUpdate velocity writes
public class ChainDuo : MonoBehaviour
{
    public const float LEN = 6.0f;
    public static ChainDuo Inst;
    public static bool Active => Inst != null;
    public static float TideY => Inst != null ? Inst._tide : -999f;

    class Pair { public RacePlayer a, b; public Rigidbody2D ra, rb; public SpriteRenderer[] links; public bool human; public float hangT, regroupAt; public Rigidbody2D lift; }
    readonly List<Pair> _pairs = new List<Pair>();
    float _tide = -2.6f, _tideShown = -2.6f, _t, _posAt;
    int _beats;
    Transform _water;
    SpriteRenderer _waterSr, _foam;
    static Sprite _link, _px;

    static Sprite Link => _link ??= Contraption.Tex(10, 10, (x, y) =>
    {
        float dx = (x - 4.5f) / 4.6f, dy = (y - 4.5f) / 3.2f, r = Mathf.Sqrt(dx * dx + dy * dy);
        return r > 1f ? new Color(0, 0, 0, 0) : r > 0.55f ? Color.white : new Color(1, 1, 1, 0.15f);
    }, new Vector2(0.5f, 0.5f), 24);

    /// spawn + chain the racers (human first in `players`): duo k on island k, partners 1.6 u apart
    public static void Begin(List<RacePlayer> players)
    {
        End();
        var root = GameObject.Find("CustomTrack");
        var go = new GameObject("ChainDuo");
        if (root != null) go.transform.SetParent(root.transform, false);
        Inst = go.AddComponent<ChainDuo>();
        Inst.Setup(players);
    }

    public static void End()
    {
        if (Inst == null) return;
        Inst.Release();
        Destroy(Inst.gameObject);
        Inst = null;
    }

    public static RacePlayer Mate(RacePlayer p)
    {
        if (Inst == null || p == null) return null;
        foreach (var pr in Inst._pairs) { if (pr.a == p) return pr.b; if (pr.b == p) return pr.a; }
        return null;
    }

    static readonly float[] IslandX = { 10f, 20f, 3f, 27f };
    const float ISLAND_TOP = 1.5f;

    void Setup(List<RacePlayer> players)
    {
        var list = new List<RacePlayer>();
        foreach (var p in players) if (p != null) list.Add(p);
        list.Sort((x, y) => y.isHuman.CompareTo(x.isHuman));
        for (int i = 0; i + 1 < list.Count; i += 2)
        {
            var pr = new Pair { a = list[i], b = list[i + 1], human = list[i].isHuman || list[i + 1].isHuman };
            int k = _pairs.Count;
            float cx = IslandX[k % IslandX.Length], y = ISLAND_TOP + Contraption.HALF_H + 0.15f;
            pr.a.SetSpawn(new Vector3(cx - 0.8f, y, 0f)); pr.b.SetSpawn(new Vector3(cx + 0.8f, y, 0f));
            pr.ra = pr.a.GetComponent<Rigidbody2D>(); pr.rb = pr.b.GetComponent<Rigidbody2D>();
            IgnorePair(pr, true);   // partners pass through each other (no bumping your own mate off a plank)
            pr.links = new SpriteRenderer[11];
            for (int n = 0; n < pr.links.Length; n++)
            {
                var l = new GameObject("link" + n).AddComponent<SpriteRenderer>();
                l.transform.SetParent(transform, false); l.sprite = Link; l.sortingOrder = 21;
                pr.links[n] = l;
            }
            _pairs.Add(pr);
            Debug.Log($"[Chain] duo {k}: {pr.a.name} + {pr.b.name}{(pr.human ? " (human)" : "")} on island x={cx}");
        }
        if (_px == null) _px = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 1f), 4f);
        _water = new GameObject("tide").transform; _water.SetParent(transform, false);
        _waterSr = _water.gameObject.AddComponent<SpriteRenderer>(); _waterSr.sprite = HanamiArt.Water; _waterSr.sortingOrder = 40;
        _waterSr.color = new Color(1f, 1f, 1f, 0.92f);
        var f = new GameObject("foam"); f.transform.SetParent(_water, false);
        _foam = f.AddComponent<SpriteRenderer>(); _foam.sprite = _px; _foam.sortingOrder = 41; _foam.color = new Color(0.9f, 1f, 1f, 0.85f);
        ApplyWater();
    }

    /// race over: drop the rope constraints + links (the podium moves racers), keep the water on screen
    public static void Unchain() { if (Inst != null) Inst.Release(); }

    static void IgnorePair(Pair pr, bool on)
    {
        if (pr.a == null || pr.b == null) return;
        foreach (var ca in pr.a.GetComponentsInChildren<Collider2D>(true))
            foreach (var cb in pr.b.GetComponentsInChildren<Collider2D>(true))
                if (!ca.isTrigger && !cb.isTrigger) Physics2D.IgnoreCollision(ca, cb, on);
    }

    bool _released;
    void Release()
    {
        _released = true;   // pairs stay known (Mate() for the final ranking), no more pulling / holding / links
        foreach (var pr in _pairs)
        {
            if (pr.links != null) foreach (var l in pr.links) if (l != null) l.enabled = false;
            IgnorePair(pr, false);
            foreach (var mp in new[] { pr.a, pr.b }) if (mp != null && mp.TryGetComponent<AIPlayer>(out var ai)) { ai.MateHold = false; ai.MateDir = 0; }
        }
    }

    void OnDestroy() { if (Inst == this) { Release(); Inst = null; } }

    /// tide: 8 s calm after GO, then one step per beat: 0.25 u growing to 0.60 u by ~68 s
    void Update()
    {
        var rm = RaceManager.Instance;
        bool racing = rm != null && rm.IsRacing && !_released;
        if (racing)
        {
            _t += Time.deltaTime;
            if (_t > 8f && BeatClock.OnBeat)
            {
                _beats++;
                _tide += Mathf.Lerp(0.25f, 0.60f, Mathf.Clamp01((_t - 8f) / 60f));   // islands go under at ~16 s, T1 ~35 s, T2 ~50 s, T3 ~62 s
                _tide = Mathf.Min(_tide, 61.0f);
                if (_beats % 8 == 0) Debug.Log($"[Chain] tide {_tide:F1} t={_t:F0}");
            }
        }
        _tideShown = Mathf.MoveTowards(_tideShown, _tide, Time.deltaTime * 4f);
        ApplyWater();
        if (!racing) { DrawLinks(); return; }
        if (PosLog && Time.time >= _posAt)
        {   // review aid ?poslog=1: the human's feet for scripted test runs
            _posAt = Time.time + 0.1f;
            foreach (var pr in _pairs) foreach (var q in new[] { pr.a, pr.b })
                if (q != null && q.isHuman && q.TryGetComponent<Rigidbody2D>(out var qrb))
                    Debug.Log($"[Pos] {q.transform.position.x:F2} {Feet(q):F2} {qrb.linearVelocity.x:F1} {qrb.linearVelocity.y:F1}");
        }

        for (int i = 0; i < _pairs.Count; i++)
        {
            var pr = _pairs[i];
            if (pr.a == null || pr.b == null) continue;
            bool outA = rm.IsCaught(pr.a) || !pr.a.isActiveAndEnabled, outB = rm.IsCaught(pr.b) || !pr.b.isActiveAndEnabled;
            if (outA || outB || pr.a.hasFinished || pr.b.hasFinished) continue;
            Vector2 pa = pr.a.transform.position, pb = pr.b.transform.position;
            float d = Vector2.Distance(pa, pb);
            // a respawn / warp teleported one of them: bring the partner along
            if (d > LEN + 3f && Time.time >= pr.regroupAt)
            {
                var far = Feet(pr.a) < Feet(pr.b) ? pr.a : pr.b; var near = far == pr.a ? pr.b : pr.a;
                Vector2 at = (Vector2)near.transform.position + new Vector2(near.transform.position.x < 15f ? 0.9f : -0.9f, 0.2f);
                if (far.TryGetComponent<Rigidbody2D>(out var frb)) { frb.position = at; frb.linearVelocity = Vector2.zero; }
                Debug.Log($"[Chain] regroup {far.name} -> {near.name} d={d:F1}"); pr.regroupAt = Time.time + 0.6f;
                far.transform.position = at;
            }
            // drown: one partner's feet under the water = the duo is out
            if (Feet(pr.a) < _tideShown - 0.15f || Feet(pr.b) < _tideShown - 0.15f)
            {
                rm.ChainDrown(pr.a, pr.b);
                CameraFollow.Instance?.Shake(0.15f, 0.15f);
                continue;
            }
            Hold(pr.a, pr.b, d); Hold(pr.b, pr.a, d);
        }
        DrawLinks();
    }

    /// a bot stands still while its partner is behind on the route and more than 3 u away (released at 2 u) — "ДЕРЖУ!":
    /// the pair moves at the slower one's pace instead of the leader yanking both off a ledge
    void Hold(RacePlayer me, RacePlayer mate, float d)
    {
        if (me.isHuman || !me.TryGetComponent<AIPlayer>(out var ai)) return;
        var g = NavGraph.Current;
        bool behind;
        if (g != null)
        {
            float rm = g.Remaining((Vector2)me.transform.position + Vector2.down * 0.5f), rt = g.Remaining((Vector2)mate.transform.position + Vector2.down * 0.5f);
            behind = rt > rm + 0.25f;
        }
        else behind = mate.transform.position.y < me.transform.position.y - 0.8f;
        bool hold = ai.MateHold ? behind && d > 2.0f : behind && d > 3.0f;
        if (hold != ai.MateHold && BotLogOn) Debug.Log($"[Chain] {(hold ? "hold" : "go")} {me.name} d={d:F1}");
        ai.MateHold = hold;
        int dir = 0;   // (the anchor stands: the chain reels a dangling partner in — FixedUpdate)
        ai.MateDir = dir;
    }
    static bool PosLog => (Application.absoluteURL ?? "").Contains("poslog=1");
    static bool BotLogOn => (Application.absoluteURL ?? "").Contains("botlog=1");

    /// rope: never longer than LEN. The excess is shared — a racer standing on the ground anchors (takes 10 %), one in the
    /// air swings on the chain (90 %); the velocity that would stretch the chain further is removed the same way.
    void FixedUpdate()
    {
        var rm = RaceManager.Instance;
        if (_released || rm == null || !rm.IsRacing) return;
        foreach (var pr in _pairs)
        {
            if (pr.ra == null || pr.rb == null || !pr.a.isActiveAndEnabled || !pr.b.isActiveAndEnabled) continue;
            if (rm.IsCaught(pr.a) || rm.IsCaught(pr.b) || pr.a.hasFinished || pr.b.hasFinished) continue;
            Vector2 d = pr.rb.position - pr.ra.position; float len = d.magnitude;
            if (len > LEN + 3f) continue;   // a teleport — Update regroups them
            bool ga = Grounded(pr.a), gb = Grounded(pr.b);
            // REEL: one dangles on the taut chain below a partner who stands → after 0.4 s the partner hauls it up ("ДЕРЖУ!" + pull)
            Rigidbody2D hang = null;
            if (ga != gb && len >= LEN - 0.25f)
            {
                var h = ga ? pr.rb : pr.ra; var an = ga ? pr.ra : pr.rb;
                if (h.position.y < an.position.y - 0.5f && h.linearVelocity.y < 2f) hang = h;
            }
            if (pr.lift != null)
            {   // keep hauling until it stands (or 3 s)
                bool lg = pr.lift == pr.ra ? ga : gb;
                pr.hangT += Time.fixedDeltaTime;
                if (lg || pr.hangT > 3.4f) { pr.lift = null; pr.hangT = 0f; }
                else hang = pr.lift;
            }
            else if (hang != null) { pr.hangT += Time.fixedDeltaTime; if (pr.hangT > 0.4f) pr.lift = hang; }
            else pr.hangT = 0f;
            if (pr.lift != null)
            {   // lift: straight up while below the anchor's feet (up a pit wall), then over toward the anchor's ledge
                var an = pr.lift == pr.ra ? pr.rb : pr.ra;
                float dx = an.position.x - pr.lift.position.x, dy = an.position.y - pr.lift.position.y;
                pr.lift.linearVelocity = new Vector2(Mathf.Clamp(dx * 3f, -5f, 5f) * (dy > 0.3f ? 0.25f : 1f), dy > -0.3f ? 7f : pr.lift.linearVelocity.y);
            }
            if (len <= LEN) continue;
            Vector2 n = d / len; float e = len - LEN;
            bool reel = pr.lift != null;
            float wa = reel ? (pr.lift == pr.ra ? 1f : 0f) : ga == gb ? 0.5f : ga ? 0.1f : 0.9f, wb = 1f - wa;   // the one standing is the anchor
            pr.ra.position += n * (e * wa); pr.rb.position -= n * (e * wb);
            float rel = Vector2.Dot(pr.rb.linearVelocity - pr.ra.linearVelocity, n);
            if (rel > 0f) { pr.ra.linearVelocity += n * (rel * wa); pr.rb.linearVelocity -= n * (rel * wb); }
        }
    }

    static readonly Collider2D[] _gHits = new Collider2D[4];
    static ContactFilter2D _gFilter;
    static bool _gInit;
    /// standing on something solid (Ground layer, no triggers) right under the feet — a body dangling still on the chain is NOT grounded
    static bool Grounded(RacePlayer p)
    {
        if (!p.TryGetComponent<Collider2D>(out var c)) return false;
        if (!_gInit) { _gInit = true; _gFilter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = LayerMask.GetMask("Ground") }; }
        var b = c.bounds;
        int n = Physics2D.OverlapBox(new Vector2(b.center.x, b.min.y - 0.06f), new Vector2(b.size.x * 0.8f, 0.1f), 0f, _gFilter, _gHits);
        for (int i = 0; i < n; i++) if (_gHits[i] != null && _gHits[i].attachedRigidbody != c.attachedRigidbody) return true;
        return false;
    }

    static float Feet(RacePlayer p) => p.TryGetComponent<Collider2D>(out var c) ? c.bounds.min.y : p.transform.position.y - Contraption.HALF_H;

    void ApplyWater()
    {
        if (_water == null) return;
        float bottom = -6f, h = Mathf.Max(0.2f, _tideShown - bottom);
        _water.position = new Vector3(15f, _tideShown, 0f);
        _water.localScale = new Vector3(66f, h / 8f, 1f);           // sprite is 0.5 u x 8 u, pivot top
        if (_foam != null)
        {   // child of the scaled water quad: undo the parent's scale (world 33 u x 0.22 u strip on the surface, small bob)
            float sy = Mathf.Max(0.01f, h / 8f);
            _foam.transform.localScale = new Vector3(0.5f, 0.22f / sy, 1f);
            _foam.transform.localPosition = new Vector3(0f, (0.08f + 0.05f * Mathf.Sin(Time.time * 2.4f)) / sy, 0f);
        }
    }

    void DrawLinks()
    {
        if (_released) return;
        foreach (var pr in _pairs)
        {
            bool vis = pr.a != null && pr.b != null && pr.a.isActiveAndEnabled && pr.b.isActiveAndEnabled;
            Vector3 a = vis ? pr.a.transform.position + Vector3.down * 0.15f : Vector3.zero, b = vis ? pr.b.transform.position + Vector3.down * 0.15f : Vector3.zero;
            float d = Vector2.Distance(a, b), slack = Mathf.Max(0f, LEN - d), taut = Mathf.Clamp01(1f - slack / 0.6f), sag = Mathf.Min(slack * 0.3f, 0.8f);
            Color c = pr.human ? new Color(1f, 0.82f, 0.3f) : new Color(1f, 0.45f, 0.5f);
            c = Color.Lerp(c * 0.8f, Color.Lerp(c, Color.white, 0.35f), taut); c.a = 1f;
            int n = pr.links.Length;
            for (int i = 0; i < n; i++)
            {
                var l = pr.links[i]; l.enabled = vis;
                if (!vis) continue;
                float u = (i + 1f) / (n + 1f);
                Vector3 p = Vector3.Lerp(a, b, u) + Vector3.down * (sag * 4f * u * (1f - u));
                l.transform.position = new Vector3(p.x, p.y, -0.1f);
                Vector3 tan = (b - a) + Vector3.down * (sag * 4f * (1f - 2f * u));
                l.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(tan.y, tan.x) * Mathf.Rad2Deg + (i % 2 == 0 ? 0f : 90f));
                l.transform.localScale = Vector3.one * (i % 2 == 0 ? 1f : 0.8f) * (1f + 0.15f * taut);
                l.color = c;
            }
        }
    }
}
