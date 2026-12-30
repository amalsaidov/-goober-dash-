using System.Collections.Generic;
using UnityEngine;

/// KRIS 12-28 14:2x — FAIR START. The 32 racers used to stand in one row ~25 u long, so the front of the line always won
/// the start. Now they stand on up to 4 stacked decks of 8 directly above the start zone (deck spacing 2.6 u, each deck
/// ~6 u wide): every racer is within ~5 u of the same x. Decks are trapdoors (solid through GET READY 3-2-1, all open on
/// GO), side posts keep everyone in the tower until GO. The human gets a random deck and slot each time.
/// Where the sky above the start is blocked, fewer decks are used and each deck gets tighter (never a wider line).
/// On a map whose start floor is itself a trapdoor balcony, that balcony is the lowest deck.
/// ?tower=0 = the old horizontal line (for before/after measurements). StartSpread logs the start fairness either way.
public class StartTower : MonoBehaviour
{
    public const float DECK_GAP = 2.6f, SLOT_GAP = 0.68f, SLOT_MIN = 0.42f, DECK_T = 0.3f, HEAD = 2.3f;
    /// KRIS 12-30 02:12 — START GRID BY RACER COUNT («for 8 there must be 8 ... wider, in a checkerboard»): the pack no longer
    /// stands shoulder to shoulder in one narrow cage. 32 = 4 rows, 16 = 2 rows, 8 and 4 = ONE wide row; neighbours stand about one
    /// hero width apart (WIDE_GAP centre to centre), every second row is shifted half a gap (checkerboard), the human stands in
    /// the FRONT row (the start floor itself) near the centre. Rows above the floor are full-width trapdoor decks that all open
    /// on GO, so the grid falls in formation. Where the start floor is short the gap shrinks (never below SLOT_GAP) before a row
    /// is dropped. ?grid=old = the 12-28 tight tower (4 x 8, 0.68 u).
    public const float WIDE_GAP = 1.5f, ROW_MAX_GAP = 2.2f;
    static bool OldGrid => (Application.absoluteURL ?? "").Contains("grid=old");
    public static int Rows(int n) => n >= 24 ? 4 : n >= 12 ? 2 : 1;
    public static StartTower Inst;
    public static Rect Frame;          // tower box (floor .. top deck + head room), for the countdown camera
    public Vector2 Centre;             // x = tower centre, y = floor top
    readonly List<Transform> _posts = new List<Transform>();
    readonly List<SpriteRenderer> _postArt = new List<SpriteRenderer>();
    bool _open, _framed; float _fade = 1f;

    public static bool ZeroDelay => _zd ??= (Application.absoluteURL ?? "").Contains("startdelay=0"); static bool? _zd;
    static bool Disabled => (Application.absoluteURL ?? "").Contains("tower=0");

    /// Places the active racers on the tower. Returns false when no tower can be built (the caller uses the old line).
    public static bool Build(RacePlayer[] racers, Vector3 s, float floorY, float L, float R, float halfH, int groundMask, Transform parent, bool floorIsTrap)
    {
        Clear();
        if (Disabled || RaceManager.Training || RaceManager.SurvivalOn || RaceManager.ClimbFinal || RaceManager.ChainFinal || NetRoom.InRace) return false;
        var act = new List<RacePlayer>(); var idle = new List<RacePlayer>();
        foreach (var r in racers) if (r != null) (r.gameObject.activeInHierarchy ? act : idle).Add(r);
        int n = act.Count;
        if (!OldGrid && n >= 2 && BuildGrid(act, idle, s, floorY, L, R, halfH, groundMask, parent, floorIsTrap)) return true;
        if (n < 6) return false;
        int want = Mathf.Clamp(Mathf.CeilToInt(n / 8f), 2, 4);
        // try the most decks first, the tower centred on the start spot, then nudged sideways over the start floor
        for (int k = want; k >= 2; k--)
        {
            int per = Mathf.CeilToInt(n / (float)k);
            float gap = SLOT_GAP;
            float span = gap * (per - 1);
            float maxSpan = R - L - 1.0f;
            if (span > maxSpan) { gap = Mathf.Max(SLOT_MIN, maxSpan / Mathf.Max(1, per - 1)); span = gap * (per - 1); }
            float half = span * 0.5f + 0.6f;
            for (int t = 0; t <= 24; t++)
            {
                float cx = s.x + (t == 0 ? 0f : (t % 2 == 1 ? 1f : -1f) * 0.5f * ((t + 1) / 2));
                if (cx - half < L - 0.3f || cx + half > R + 0.3f) continue;
                float base0 = floorIsTrap ? 0f : DECK_GAP;   // a trapdoor balcony is deck 0 itself
                float top = floorY + base0 + DECK_GAP * (k - 1);
                if (!Clear(cx, half, floorY, top + HEAD, groundMask)) continue;
                Make(act, idle, cx, floorY, base0, k, per, gap, half, halfH, parent, floorIsTrap);
                Debug.Log($"[StartTower] n={n} decks={k} per={per} gap={gap:F2} cx={cx:F1} floor={floorY:F1} top={top:F1} trapFloor={floorIsTrap}");
                return true;
            }
        }
        Debug.Log($"[StartTower] no room above the start (n={n}, floor [{L:F1},{R:F1}] y {floorY:F1}) → line");
        return false;
    }

    /// KRIS 12-30 02:12 grid: rows by racer count, row 0 = the start floor, wide gaps, checkerboard.
    static bool BuildGrid(List<RacePlayer> act, List<RacePlayer> idle, Vector3 s, float floorY, float L, float R, float halfH, int groundMask,
                          Transform parent, bool floorIsTrap)
    {
        int n = act.Count;
        float room = R - L - 0.4f;
        for (int k = Rows(n); k >= 1; k--)
        {
            int per = Mathf.CeilToInt(n / (float)k);
            // one row = across the whole platform (up to ROW_MAX_GAP); several rows = one hero width between neighbours
            float wish = k == 1 ? Mathf.Clamp(room / Mathf.Max(1, per - 1), WIDE_GAP, ROW_MAX_GAP) : WIDE_GAP;
            foreach (float g0 in new[] { wish, 1.25f, 1.0f, 0.85f, SLOT_GAP })
            {
                if (g0 > wish + 0.001f) continue;
                float gap = g0, shift = k > 1 ? gap * 0.5f : 0f;
                float span = gap * (per - 1) + shift;
                if (span > room && (k > 1 || g0 > SLOT_GAP)) continue;      // too wide for this floor: tighter gap, then fewer rows... one row may squeeze
                if (span > room) { gap = Mathf.Max(SLOT_MIN, room / Mathf.Max(1, per - 1)); span = gap * (per - 1); }
                float half = span * 0.5f + 0.6f;
                for (int t = 0; t <= 40; t++)
                {
                    float cx = s.x + (t == 0 ? 0f : (t % 2 == 1 ? 1f : -1f) * 0.5f * ((t + 1) / 2));
                    if (cx - half < L - 0.3f || cx + half > R + 0.3f) continue;
                    float top = floorY + DECK_GAP * (k - 1);
                    if (!Clear(cx, half, floorY, top + HEAD, groundMask)) continue;
                    Make(act, idle, cx, floorY, 0f, k, per, gap, half, halfH, parent, true, shift, floorIsTrap);
                    Debug.Log($"[StartTower] GRID n={n} rows={k} per={per} gap={gap:F2} shift={shift:F2} width={span:F1} cx={cx:F1} floor={floorY:F1} [{L:F1},{R:F1}] trapFloor={floorIsTrap}");
                    return true;
                }
            }
        }
        Debug.Log($"[StartTower] GRID no room (n={n}, floor [{L:F1},{R:F1}] y {floorY:F1})");
        return false;
    }

    /// Nothing solid or harmful inside the tower box (floor surface excluded).
    static bool Clear(float cx, float half, float floorY, float topY, int groundMask)
    {
        var c = new Vector2(cx, (floorY + 0.15f + topY) * 0.5f);
        var size = new Vector2(half * 2f + 0.6f, topY - floorY - 0.15f);
        foreach (var col in Physics2D.OverlapBoxAll(c, size, 0f))
        {
            if (col == null) continue;
            if (col.GetComponentInParent<RacePlayer>() != null) continue;
            if (!col.isTrigger && ((1 << col.gameObject.layer) & groundMask) != 0)
            {
                if (col.bounds.max.y <= floorY + 0.12f) continue;   // the floor itself
                return false;
            }
            if (col.GetComponentInParent<KillZone>() || col.GetComponentInParent<SawBlade>() || col.GetComponentInParent<MovingHazard>()
                || col.GetComponentInParent<Enemy>() || col.GetComponentInParent<KillBlock>()) return false;
        }
        return true;
    }

    static void Make(List<RacePlayer> act, List<RacePlayer> idle, float cx, float floorY, float base0, int k, int per, float gap, float half,
                     float halfH, Transform parent, bool floorIsTrap, float shift = -1f, bool realTrap = false)
    {
        bool grid = shift >= 0f; if (!grid) shift = 0f;
        var go = new GameObject("StartTower"); go.transform.SetParent(parent, false);
        var st = go.AddComponent<StartTower>(); Inst = st; st.Centre = new Vector2(cx, floorY);
        int ground = LayerMask.NameToLayer("Ground"); if (ground < 0) ground = 0;
        float w = half * 2f;
        // decks (deck 0 on a trapdoor floor is the map's own balcony)
        for (int d = 0; d < k; d++)
        {
            float top = floorY + base0 + DECK_GAP * d;
            if (floorIsTrap && d == 0) continue;
            var deck = new GameObject("TowerDeck" + d); deck.transform.SetParent(go.transform, false);
            deck.layer = ground;
            deck.transform.position = new Vector3(cx, top - DECK_T * 0.5f, 0f);
            deck.transform.localScale = new Vector3(w, DECK_T, 1f);
            deck.AddComponent<BoxCollider2D>();
            deck.AddComponent<TrapdoorStart>().Init(w, DECK_T);
        }
        // side posts (solid until GO) + a lintel beam across the top
        float topY = floorY + base0 + DECK_GAP * (k - 1) + HEAD;
        for (int sgn = -1; sgn <= 1 && (k > 1 || !grid); sgn += 2)
        {
            var p = new GameObject("TowerPost"); p.transform.SetParent(go.transform, false); p.layer = ground;
            p.AddComponent<NavSkip>();
            float px = cx + sgn * (half + 0.2f), y0 = floorY + 1.6f;   // the posts start above head height: the floor under them stays open
            p.transform.position = new Vector3(px, (y0 + topY) * 0.5f, -0.03f);
            p.transform.localScale = new Vector3(0.3f, topY - y0, 1f);
            p.AddComponent<BoxCollider2D>();
            var sr = p.AddComponent<SpriteRenderer>(); sr.sprite = PostSprite; sr.drawMode = SpriteDrawMode.Simple; sr.sortingOrder = 3;
            st._posts.Add(p.transform); st._postArt.Add(sr);
        }
        if (k > 1 || !grid)
        {
            var b = new GameObject("TowerBeam"); b.transform.SetParent(go.transform, false);
            b.transform.position = new Vector3(cx, topY + 0.12f, -0.03f);
            b.transform.localScale = new Vector3(w + 1.0f, 0.24f, 1f);
            var sr = b.AddComponent<SpriteRenderer>(); sr.sprite = BeamSprite; sr.sortingOrder = 3;
            st._posts.Add(b.transform); st._postArt.Add(sr);
        }
        Frame = new Rect(cx - half - 0.6f, floorY - 0.8f, w + 1.2f, topY - floorY + 3.4f);   // + name tags and the HUD strip above the top deck

        // slots: deck d, slot i; the human takes a random one, bots fill the rest in a stable order
        var slots = new List<Vector3>();
        for (int d = 0; d < k; d++)
        {
            float top = floorY + base0 + DECK_GAP * d;
            int cnt = Mathf.Min(per, act.Count - d * per); if (cnt <= 0) break;
            // tight tower: all decks share the same x range; grid: every second row is shifted half a gap (checkerboard)
            // (no stomps in the first 1.2 s after GO, RacerBody)
            float sp = gap * (cnt - 1) + shift, off = (d % 2 == 1) ? shift : 0f;
            for (int i = 0; i < cnt; i++)
            {
                float x = cx - sp * 0.5f + gap * i + off;
                x = Mathf.Clamp(x, cx - half + 0.35f, cx + half - 0.35f);
                slots.Add(new Vector3(x, top + halfH + 0.04f, 0f));
            }
        }
        var order = new List<RacePlayer>(act);
        order.Sort((a, b) => a.isHuman != b.isHuman ? (a.isHuman ? -1 : 1) : string.CompareOrdinal(a.name, b.name));
        int hs = Random.Range(0, slots.Count);
        if (grid) hs = Mathf.Clamp(Mathf.Min(per, act.Count) / 2, 0, slots.Count - 1);   // front row (the floor), nearest the centre
        int si = 0;
        for (int i = 0; i < order.Count; i++)
        {
            int slot;
            if (order[i].isHuman) slot = hs;
            else { if (si == hs) si++; slot = Mathf.Min(si, slots.Count - 1); si++; }
            order[i].SetSpawn(slots[slot]);
            if (order[i].isHuman) Debug.Log($"[StartTower] human deck {Mathf.FloorToInt((slots[slot].y - floorY - base0) / DECK_GAP + 0.01f)} slot x={slots[slot].x:F2}");
        }
        foreach (var r in idle) r.SetSpawn(slots[0]);   // eliminated racers: anywhere safe
    }

    public static void Clear()
    {
        if (Inst != null) { if (Inst._framed) Inst.Release(); Inst.gameObject.SetActive(false); Destroy(Inst.gameObject); }   // off at once: a re-place in the same frame must not see the old decks
        Inst = null;
    }

    void OnDestroy() { if (Inst == this) { if (_framed) Release(); Inst = null; } }

    static Rect TowerRect() => Frame;

    void Release()
    {
        _framed = false;
        if (CameraFollow.ArenaFrame == (System.Func<Rect>)TowerRect) CameraFollow.ArenaFrame = null;
        var cf = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (cf != null) cf.EaseFromHere();
    }

    void Update()
    {
        var rm = RaceManager.Instance;
        bool pre = RaceManager.PreStart && rm != null && !rm.IsRacing;
        // countdown camera frames the whole tower (find your YOU tag), then follows as usual
        if (pre && !_framed && CameraFollow.ArenaFrame == null) { CameraFollow.ArenaFrame = TowerRect; _framed = true; }
        if (!pre && _framed) Release();
        bool open = rm == null || (rm.IsRacing && !RaceManager.GateClosed);
        if (open != _open)
        {
            _open = open;
            foreach (var p in _posts) if (p != null && p.TryGetComponent<Collider2D>(out var c)) c.enabled = !open;
        }
        float target = open ? 0f : 1f;
        if (Mathf.Abs(_fade - target) < 0.001f) return;
        _fade = Mathf.MoveTowards(_fade, target, Time.deltaTime / 0.3f);
        foreach (var r in _postArt) if (r != null) r.color = new Color(1f, 1f, 1f, _fade);
    }

    static Sprite _post, _beam;
    static Sprite PostSprite => _post ??= Contraption.Tex(4, 4, (x, y) =>
        (x == 0 || x == 3) ? HanamiArt.LacD : HanamiArt.Lac, new Vector2(0.5f, 0.5f), 4);      // 1 x 1 u, scaled to the post
    static Sprite BeamSprite => _beam ??= Contraption.Tex(4, 4, (x, y) =>
        y == 3 ? HanamiArt.Gold : y == 0 ? HanamiArt.LacD : HanamiArt.Lac, new Vector2(0.5f, 0.5f), 4);   // 1 x 1 u, scaled to the beam
}

/// Start fairness log: for every active racer, the time from GO until it is 8 u from where it stood (leaving the start
/// zone) and until its first checkpoint. "[StartSpread] …" once all are in (or after 30 s).
public class StartSpread : MonoBehaviour
{
    public static void Arm(string map)
    {
        var old = FindAnyObjectByType<StartSpread>(); if (old != null) Destroy(old.gameObject);
        var go = new GameObject("StartSpread"); go.AddComponent<StartSpread>()._map = map;
    }
    string _map; bool _go, _done; float _t0;
    readonly Dictionary<RacePlayer, Vector2> _from = new Dictionary<RacePlayer, Vector2>();
    readonly Dictionary<RacePlayer, float> _leave = new Dictionary<RacePlayer, float>(), _cp = new Dictionary<RacePlayer, float>(), _rem0 = new Dictionary<RacePlayer, float>();
    float _target = float.NaN;   // route point 3 route-seconds past the most advanced racer at GO (NavGraph seconds-to-finish)

    void Update()
    {
        var rm = RaceManager.Instance; if (rm == null || _done) return;
        if (!_go)
        {
            if (!rm.IsRacing) return;
            _go = true; _t0 = Time.time;
            foreach (var p in FindObjectsByType<RacePlayer>(FindObjectsSortMode.None))
                if (p != null && p.isActiveAndEnabled) _from[p] = p.transform.position;
            float xmin = float.MaxValue, xmax = float.MinValue;
            foreach (var kv in _from) { xmin = Mathf.Min(xmin, kv.Value.x); xmax = Mathf.Max(xmax, kv.Value.x); }
            Debug.Log($"[StartSpread] {_map} GO n={_from.Count} x-spread {xmax - xmin:F1} u tower={(StartTower.Inst != null)}");
            return;
        }
        float t = Time.time - _t0;
        if (float.IsNaN(_target) && t >= 2.0f && NavGraph.Current != null)
        {   // everybody has dropped off the tower: how far apart is the pack along the route (NavGraph seconds-to-finish)?
            var g = NavGraph.Current; var rs = new List<float>();
            foreach (var kv in _from)
            {
                var p = kv.Key; if (p == null || p.isHuman) continue;
                Vector2 f = (Vector2)p.transform.position + Vector2.down * 0.5f;
                float r = g.RemainingOn(f); if (r == float.MaxValue) r = g.Remaining(f); if (r == float.MaxValue) continue;
                rs.Add(r);
            }
            if (rs.Count > 0)
            {
                rs.Sort(); _target = rs[0] - 3f;
                Debug.Log($"[StartSpread] {_map} at GO+2s bots n={rs.Count} route-seconds behind the front: p10 {rs[(int)(rs.Count * 0.1f)] - rs[0]:F2} p50 {rs[rs.Count / 2] - rs[0]:F2} p90 {rs[(int)(rs.Count * 0.9f)] - rs[0]:F2} max {rs[rs.Count - 1] - rs[0]:F2} s tower={(StartTower.Inst != null)}");
            }
        }
        foreach (var kv in _from)
        {
            var p = kv.Key; if (p == null) continue;
            if (!_leave.ContainsKey(p) && ((Vector2)p.transform.position - kv.Value).magnitude >= 8f) _leave[p] = t;
            if (!_cp.ContainsKey(p) && !float.IsNaN(_target) && NavGraph.Current != null && !p.isHuman)
            {
                float r = NavGraph.Current.RemainingOn((Vector2)p.transform.position + Vector2.down * 0.5f);
                if (r <= _target) _cp[p] = t;
            }
        }
        if ((_leave.Count >= _from.Count && _cp.Count >= _from.Count - 1) || t > 20f)
        {
            _done = true;
            Debug.Log($"[StartSpread] {_map} leave8u {Stat(_leave)} | bots to common point (3 route-s past the front at GO+2s) {Stat(_cp)} | tower={(StartTower.Inst != null)}");
            Destroy(gameObject);
        }
    }

    string Stat(Dictionary<RacePlayer, float> d)
    {
        if (d.Count == 0) return "n=0";
        var v = new List<float>(d.Values); v.Sort();
        float hum = -1f; foreach (var kv in d) if (kv.Key != null && kv.Key.isHuman) hum = kv.Value;
        return $"n={v.Count}/{_from.Count} min {v[0]:F2} p50 {v[v.Count / 2]:F2} p90 {v[(int)(v.Count * 0.9f)]:F2} max {v[v.Count - 1]:F2} spread {v[v.Count - 1] - v[0]:F2}s (10-90 {v[(int)(v.Count * 0.9f)] - v[(int)(v.Count * 0.1f)]:F2}) human {hum:F2}";
    }
}
