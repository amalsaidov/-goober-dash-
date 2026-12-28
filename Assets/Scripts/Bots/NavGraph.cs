using System.Collections.Generic;
using UnityEngine;

/// Route map for bots, built from whatever level geometry is in the scene (built-in track or any
/// community map). Every solid top surface is a node; edges are moves a racer can physically make
/// (walk across, run-off drop, jump, jump + double jump), checked with the real jump arc.
/// Dijkstra from the finish gives every surface its best next move → bots find their way on ANY map.
public class NavGraph
{
    public class Surface { public int id; public float x0, x1, y; public Collider2D col; public bool goal; public bool oneWay; public float cost = float.MaxValue; public Edge best; public Edge alt; public float altCost; }
    public class Edge
    {
        public Surface from, to;
        public float takeoffX;     // where to leave the surface
        public int dir;            // +1 right, -1 left
        public int kind;           // 0 walk/drop, 1 jump, 2 jump + double jump, 3 wall-jump chimney climb
        public float wallL, wallR; // kind 3: inner faces of the chimney walls
        public float landX;        // aim point on the target surface
        public float time;         // flight time
    }

    public readonly List<Surface> surfaces = new List<Surface>();
    public float finishX, finishY0, finishY1;
    public static NavGraph Current;
    public static bool Trace;   // detailed LastWhy strings (BotSim / debugging only: they were thousands of GC strings per build)

    // physics model (matches AIPlayer)
    /// KRIS 12-27 (D): single jump only → no kind-2 (jump + double jump) links
    public static int MaxKind = PlayerController.MAX_JUMPS > 1 ? 2 : 1;
    /// bot jump launch speed (= AIPlayer.jumpForce)
    public static float JumpV = 16f;   // KRIS 19:0x P2 (was 15)
    //   // KRIS 12-27 (D): bots jump like the player (15) now that nobody has a double jump
    public List<Edge> allEdges;   // every link (editor audits)
    public float runSpeed = 7f, jumpV = JumpV, airJumpV = JumpV * 0.88f, gravity = 9.81f * 3.6f, halfH = 0.69f, halfW = 0.44f;

    int _groundMask;
    bool _rising;   // T52: Flight is moving up (one-way planks let you through)
    readonly List<Bounds> _kills = new List<Bounds>();

    // Solid (non-trigger) ground geometry only — triggers (checkpoints, finish, kill floors) share the Ground layer.
    static readonly Collider2D[] _buf = new Collider2D[16];
    bool SolidAt(Vector2 c, Vector2 size, Collider2D ignoreA, Collider2D ignoreB)
    {
        var f = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = _groundMask };
        int n = Physics2D.OverlapBox(c, size, 0f, f, _buf);
        for (int i = 0; i < n; i++)
        {
            var h = _buf[i];
            if (h == null || h == ignoreA || h == ignoreB || h.isTrigger) continue;
            if (h.GetComponentInParent<RacePlayer>() != null) continue;
            if (h.GetComponent<StartGate>() != null || h.GetComponent<NavSkip>() != null) continue;   // M7: closed during the build, open at GO
            if (h.usedByEffector && h.TryGetComponent<PlatformEffector2D>(out var pe) && pe.useOneWay)
            {
                if (_rising) continue;   // T52: jump up through one-way planks
                // jump 16: the head pokes into the plank above at the apex and falls back out of it — a one-way plank only
                // stops you when your feet come down onto its top
                if (c.y - size.y * 0.5f < h.bounds.max.y - 0.3f) continue;
            }
            return true;
        }
        return false;
    }

    bool HitsKill(Vector2 c, Vector2 size)
    {
        var bb = new Bounds(c, size);
        foreach (var k in _kills) if (k.Intersects(bb)) return true;
        return false;
    }

    /// U72: any static kill zone (spikes) within `range` of x?
    public bool KillsNear(float x, float range)
    {
        foreach (var k in _kills) if (k.max.x > x - range && k.min.x < x + range) return true;
        return false;
    }
    /// ORCH 19:3x bot audit #2: a static kill box (spiked ceiling) less than `h` above these feet, within ±1.6 u in x?
    public bool KillAbove(Vector2 feet, float h)
    {
        foreach (var k in _kills)
            if (k.min.y > feet.y + 0.4f && k.min.y < feet.y + h && k.max.x > feet.x - 1.6f && k.min.x < feet.x + 1.6f) return true;
        return false;
    }
    static readonly List<Surface> _landBuf = new List<Surface>();
    /// U72: free-flight landing test for a body whose feet are at `feet` with velocity (vx, vy), steering held constant:
    /// 1 = lands on a surface, -1 = touches spikes first, 0 = unknown (falls past everything nearby).
    public int Landing(Vector2 feet, float vx, float vy, float ext = 0f, float ceilY = 999f)
    {
        _landBuf.Clear();
        foreach (var s in surfaces)
            if (s.y < feet.y + 3.5f && s.y > feet.y - 26f && s.x1 > feet.x - 14f && s.x0 < feet.x + 14f) _landBuf.Add(s);
        const float dt = 1f / 30f;
        float x = feet.x, y = feet.y;
        for (int i = 0; i < 75; i++)
        {
            float py = y;
            ext = Mathf.MoveTowards(ext, 0f, 14f * dt);   // RacerBody's shove decay
            vy = Mathf.Max(vy - gravity * dt, -24f); x += (vx + ext) * dt; y += vy * dt;
            if (y + halfH * 2f > ceilY && vy > 0f) { y = ceilY - halfH * 2f; vy = 0f; }   // head bump
            if (_kills.Count > 0 && HitsKill(new Vector2(x, y + halfH), new Vector2(halfW * 2.2f, halfH * 1.8f))) return -1;
            if (vy <= 0f)
                foreach (var s in _landBuf)
                    if (py >= s.y - 0.05f && y <= s.y + 0.05f && x >= s.x0 - 0.45f && x <= s.x1 + 0.45f) return 1;
            if (y < feet.y - 26f) return 0;
        }
        return 0;
    }

    /// True while a graph is being built in the background (bots wait instead of running blind).
    public static bool Building;

    public static NavGraph Build(float runSpeed, float gravity)
    {
        var g = new NavGraph { runSpeed = runSpeed, gravity = gravity };
        var it = g.DoBuild(null); while (it.MoveNext()) { }
        Current = g;
        return g;
    }

    /// Spread the work over frames (~6 ms each) so phones never freeze — run it during the countdown.
    static object _builtFor; static float _builtRun, _builtGrav;
    public static System.Collections.IEnumerator BuildAsync(float runSpeed, float gravity)
    {
        // rounds 2-4 / Play Again on the same map: the static geometry is identical → reuse the graph (no countdown hitch)
        object key = CustomMapRace.Current != null ? (object)RuntimeLevelBuilder.BuildId : null;   // a re-applied map = new colliders → rebuild
        if (key != null && Current != null && !Building && Equals(key, _builtFor) && runSpeed == _builtRun && gravity == _builtGrav) yield break;
        Building = true; Current = null;
        var g = new NavGraph { runSpeed = runSpeed, gravity = gravity };
        var sw = new System.Diagnostics.Stopwatch(); sw.Start();
        var it = g.DoBuild(sw);
        int frames = 0; float t0 = Time.realtimeSinceStartup;
        while (it.MoveNext()) { frames++; yield return null; sw.Restart(); }
        Current = g; Building = false; _builtFor = key; _builtRun = runSpeed; _builtGrav = gravity;
        Debug.Log($"[NavGraph] built over {frames} frames in {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms");
    }

    System.Collections.IEnumerator DoBuild(System.Diagnostics.Stopwatch sw)
    {
        _groundMask = LayerMask.GetMask("Ground");
        var fin = Object.FindAnyObjectByType<FinishLine>();
        if (fin != null)
        {
            var b = fin.GetComponent<Collider2D>() != null ? fin.GetComponent<Collider2D>().bounds : new Bounds(fin.transform.position, Vector3.one);
            finishX = b.center.x; finishY0 = b.min.y; finishY1 = b.max.y;
        }

        foreach (var kz in Object.FindObjectsByType<KillZone>(FindObjectsSortMode.None))
        {
            if (kz.GetComponent<SawBlade>() != null || kz.GetComponentInParent<MovingHazard>() != null) continue;   // moving: a timing hazard, not a wall in the graph
            var kc = kz.GetComponent<Collider2D>();
            if (kc != null && kz.gameObject.activeInHierarchy) _kills.Add(kc.bounds);
        }

        foreach (var c in Object.FindObjectsByType<BoxCollider2D>(FindObjectsSortMode.None))
        {
            if (c.isTrigger || (!c.enabled && c.GetComponent<BlinkPlatform>() == null) || !c.gameObject.activeInHierarchy) continue;   // U72: blink planks stay in the graph while off
            if (((1 << c.gameObject.layer) & _groundMask) == 0) continue;
            if (c.GetComponentInParent<RacePlayer>() != null) continue;
            if (c.GetComponent<StepPlatform>() != null) continue;   // U70: moves every beat → not a fixed surface
            if (c.GetComponent<StartGate>() != null) continue;
            if (c.GetComponent<NavSkip>() != null) continue;      // T60: cabins / trapdoor — moving or vanishing
            var bb = c.bounds;
            if (bb.size.x < 0.6f) continue;                         // too thin to stand on
            var s = new Surface { id = surfaces.Count, x0 = bb.min.x + halfW * 0.6f, x1 = bb.max.x - halfW * 0.6f, y = bb.max.y, col = c };
            // something solid sitting right on top? (stacked blocks) → not a standable surface
            if (SolidAt(new Vector2(bb.center.x, bb.max.y + halfH), new Vector2(bb.size.x * 0.9f, halfH * 1.6f), c, null)) continue;
            s.goal = fin != null && finishX >= bb.min.x - 1.5f && finishX <= bb.max.x + 1.5f && s.y <= finishY1 + 0.5f && s.y >= finishY0 - 3f;
            // spikes lying on this surface split it into separate standable pieces
            var pieces = new List<Vector2> { new Vector2(s.x0, s.x1) };
            foreach (var k in _kills)
            {
                if (k.min.y > s.y + 1.2f || k.max.y < s.y - 0.1f) continue;
                float c0 = k.min.x - halfW - 0.15f, c1 = k.max.x + halfW + 0.15f;
                var next = new List<Vector2>();
                foreach (var pc in pieces)
                {
                    if (c1 <= pc.x || c0 >= pc.y) { next.Add(pc); continue; }
                    if (c0 > pc.x + 0.2f) next.Add(new Vector2(pc.x, c0));
                    if (c1 < pc.y - 0.2f) next.Add(new Vector2(c1, pc.y));
                }
                pieces = next;
            }
            bool ow = c.usedByEffector && c.TryGetComponent<PlatformEffector2D>(out var cpe) && cpe.useOneWay;
            foreach (var pc in pieces)
            {
                var piece = new Surface { id = surfaces.Count, x0 = pc.x, x1 = pc.y, y = s.y, col = c, oneWay = ow };
                piece.goal = s.goal && finishX >= pc.x - 1.5f && finishX <= pc.y + 1.5f;
                surfaces.Add(piece);
            }
        }

        // T52: rest poses of moving kit pieces (carousel slots, tilt planks) — fixed surfaces between their moves
        foreach (var np in Object.FindObjectsByType<NavProxy>(FindObjectsSortMode.None))
        {
            if (np == null || !np.gameObject.activeInHierarchy) continue;
            float p0 = np.x0 + halfW * 0.6f, p1 = np.x1 - halfW * 0.6f;
            if (p1 - p0 < 0.3f) continue;
            var ps = new Surface { id = surfaces.Count, x0 = p0, x1 = p1, y = np.y, col = null };
            ps.goal = fin != null && finishX >= np.x0 - 1.5f && finishX <= np.x1 + 1.5f && ps.y <= finishY1 + 0.5f && ps.y >= finishY0 - 3f;
            surfaces.Add(ps);
        }

        var edges = new List<Edge>();
        foreach (var a in surfaces)
        {
            foreach (var b in surfaces)
            {
                if (a == b) continue;
                // only nearby surfaces can be linked by one move (keeps this ~linear instead of n²)
                float hd = Mathf.Max(0f, Mathf.Max(b.x0 - a.x1, a.x0 - b.x1));
                if (hd > 11f || b.y - a.y > 5.5f || a.y - b.y > 30f) continue;
                TryLink(a, b, edges);
            }
            if (sw != null && sw.ElapsedMilliseconds > 6) yield return null;
        }

        LinkChimneys(edges);
        LinkWings(edges);
        LinkFlips(edges);
        allEdges = edges;

        // Dijkstra backwards from goal surfaces
        foreach (var s in surfaces) if (s.goal) s.cost = 0f;
        var open = new List<Surface>(surfaces);
        while (open.Count > 0)
        {
            open.Sort((p, q) => p.cost.CompareTo(q.cost));
            var cur = open[0]; open.RemoveAt(0);
            if (cur.cost == float.MaxValue) break;
            foreach (var e in edges)
            {
                if (e.to != cur) continue;
                float run = Mathf.Abs(e.takeoffX - (e.from.x0 + e.from.x1) * 0.5f) / runSpeed;
                float c = cur.cost + e.time + run * 0.5f + (e.kind == 2 ? 0.25f : 0f) + Mathf.Abs(e.landX - (cur.goal ? finishX : (cur.x0 + cur.x1) * 0.5f)) / runSpeed * 0.5f;
                if (c < e.from.cost) { e.from.cost = c; e.from.best = e; }
            }
        }
        // M14: a second route out of a surface (another lane of a fork) that is nearly as fast → some bots take it, so a
        // pack splits over tunnels / roofs instead of one conga line. Same heading as the best move, and the alt target's own
        // best route must not lead back here (AIPlayer also uses each surface's alt at most once per bot per graph).
        foreach (var e in edges)
        {
            var f = e.from; if (f.best == null || e == f.best || e.kind > 2 || e.to == f.best.to || e.dir != f.best.dir || e.to.cost == float.MaxValue) continue;
            float run = Mathf.Abs(e.takeoffX - (f.x0 + f.x1) * 0.5f) / runSpeed;
            float c = e.to.cost + e.time + run * 0.5f + (e.kind == 2 ? 0.25f : 0f) + Mathf.Abs(e.landX - (e.to.goal ? finishX : (e.to.x0 + e.to.x1) * 0.5f)) / runSpeed * 0.5f;
            if (c > f.cost + 3.0f || (f.alt != null && c >= f.altCost)) continue;
            bool loops = false; var w = e.to;
            for (int i = 0; i < 400 && w != null && w.best != null; i++) { if (w == f) { loops = true; break; } w = w.best.to; }
            if (!loops) { f.alt = e; f.altCost = c; }
        }
        int reach = 0; foreach (var s in surfaces) if (s.cost < float.MaxValue) reach++;
        var rp = Object.FindAnyObjectByType<AIPlayer>();
        var st = rp != null ? SurfaceAt(new Vector2(rp.transform.position.x, rp.transform.position.y - halfH)) : null;
        if (BotSim.Active || (Application.absoluteURL ?? "").Contains("botlog=1"))
            foreach (var sf in surfaces) Debug.Log($"[NavSurf] {sf.x0:F1}..{sf.x1:F1}@{sf.y:F2} goal={sf.goal} cost={(sf.cost < float.MaxValue ? sf.cost.ToString("F1") : "INF")} best={(sf.best != null ? $"k{sf.best.kind} d{sf.best.dir} tx={sf.best.takeoffX:F1} -> {sf.best.to.x0:F1}@{sf.best.to.y:F1}" : "-")}{(sf.alt != null ? $" alt=k{sf.alt.kind} -> {sf.alt.to.x0:F1}@{sf.alt.to.y:F1} (+{sf.altCost - sf.cost:F1}s)" : "")}");
        Debug.Log($"[NavGraph] surfaces={surfaces.Count} edges={edges.Count} reachable={reach} startReach={(st != null && st.cost < float.MaxValue)} startCost={(st != null ? st.cost : -1f):F1} startEdge={(st != null && st.best != null ? $"k{st.best.kind} tx={st.best.takeoffX:F1} d{st.best.dir} -> {st.best.to.x0:F1}..{st.best.to.x1:F1}@{st.best.to.y:F2}" : "-")} startSurf={(st != null ? $"{st.x0:F1}..{st.x1:F1}@{st.y:F2}" : "-")}");
    }

    /// Two tall facing "Wall" blocks 2–4.5 apart = a chimney you climb by wall-jumping between them.
    /// Edge from the floor between them to the surface at the top of the lower wall, on its outer side.
    /// Closest reachable surface at about this height (used to recover when a racer isn't on any surface).
    public Surface Nearest(Vector2 feet)
    {
        Surface best = null; float bd = float.MaxValue;
        foreach (var s in surfaces)
        {
            if (s.cost == float.MaxValue || s.y > feet.y + 0.6f || s.y < feet.y - 3f) continue;
            float dx = feet.x < s.x0 ? s.x0 - feet.x : feet.x > s.x1 ? feet.x - s.x1 : 0f;
            float d = dx + Mathf.Abs(feet.y - s.y);
            if (d < bd) { bd = d; best = s; }
        }
        return best;
    }

    /// CV2 wing gates: the take-off floor (ends at the first arch) links to the landing floor past the water — a "walk off"
    /// edge (the bot just runs into the arch; WingGate flies it across). Kind 0 so AIPlayer runs off the edge.
    void LinkWings(List<Edge> edges)
    {
        foreach (var wg in WingGate.All)
        {
            if (wg == null) continue;
            Surface from = null, to = null;
            foreach (var s in surfaces)
            {
                if (Mathf.Abs(s.y - wg.floorY) > 0.6f) continue;
                if (s.x0 < wg.x0 && s.x1 >= wg.x0 - 1.5f && s.x1 <= wg.x0 + 3f && (from == null || s.x1 > from.x1)) from = s;
                if (s.x0 >= wg.x1 - 3f && s.x0 <= wg.x1 + 3f && (to == null || s.x0 < to.x0)) to = s;
            }
            if (from == null || to == null) { Debug.LogWarning($"[NavGraph] wing gate {wg.x0:F1}..{wg.x1:F1}: no floor pair"); continue; }
            edges.Add(new Edge { from = from, to = to, kind = 0, dir = 1, takeoffX = from.x1, landX = to.x0 + 1.2f, time = (to.x0 - from.x1) / runSpeed * 1.1f });
        }
    }

    /// CV2 gravity flip: the floor with the up-pad links to the floor past the abyss (GravFlip carries the bot over the ceiling)
    void LinkFlips(List<Edge> edges)
    {
        // T55: editor batch tests never run OnEnable → fall back to a scene search
        var flips = GravFlip.All.Count > 0 ? new List<GravFlip>(GravFlip.All) : new List<GravFlip>(Object.FindObjectsByType<GravFlip>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        foreach (var gf in flips)
        {
            if (gf == null) continue;
            Surface from = null, to = null;
            if (gf.dir < 0)
            {
                // T55 mirrored flip: up-pad at x1 on the floor, run ← on the ceiling, down-pad at x0
                foreach (var s in surfaces)
                {
                    if (Mathf.Abs(s.y - gf.floorY) > 0.6f) continue;
                    if (s.x0 <= gf.x1 && s.x1 >= gf.x1 && (from == null || s.x0 < from.x0)) from = s;
                    if (s.x1 < gf.x1 - 3f && s.x1 >= gf.x0 - 1f && s.x0 <= gf.x0 + 1f && (to == null || s.x1 > to.x1)) to = s;
                }
                if (from == null || to == null) { Debug.LogWarning($"[NavGraph] gravity flip ← {gf.x0:F1}..{gf.x1:F1}: no floor pair"); continue; }
                edges.Add(new Edge { from = from, to = to, kind = 0, dir = -1, takeoffX = from.x0, landX = gf.x0 - 0.5f, time = (gf.x1 - gf.x0) / runSpeed * 1.3f });
                continue;
            }
            foreach (var s in surfaces)
            {
                if (Mathf.Abs(s.y - gf.floorY) > 0.6f) continue;
                if (s.x0 <= gf.x0 && s.x1 >= gf.x0 && (from == null || s.x1 > from.x1)) from = s;
                if (s.x0 > gf.x0 + 3f && s.x0 <= gf.x1 + 1f && s.x1 >= gf.x1 - 1f && (to == null || s.x0 < to.x0)) to = s;
            }
            if (from == null || to == null) { Debug.LogWarning($"[NavGraph] gravity flip {gf.x0:F1}..{gf.x1:F1}: no floor pair"); continue; }
            edges.Add(new Edge { from = from, to = to, kind = 0, dir = 1, takeoffX = from.x1, landX = gf.x1 + 0.5f, time = (gf.x1 - gf.x0) / runSpeed * 1.3f });
        }
    }

    void LinkChimneys(List<Edge> edges)
    {
        var walls = new List<Bounds>();
        foreach (var c in Object.FindObjectsByType<BoxCollider2D>(FindObjectsSortMode.None))
            if (!c.isTrigger && c.enabled && c.gameObject.activeInHierarchy && c.gameObject.name == "Wall" && c.bounds.size.y > 4f)
                walls.Add(c.bounds);
        foreach (var w1 in walls)
        foreach (var w2 in walls)
        {
            float gap = w2.min.x - w1.max.x;
            if (gap < 2f || gap > 4.5f) continue;
            if (Mathf.Min(w1.max.y, w2.max.y) - Mathf.Max(w1.min.y, w2.min.y) < 4f) continue;
            float L = w1.max.x, R = w2.min.x, mid = (L + R) / 2f;
            bool exitRight = w2.max.y < w1.max.y;           // you leave over the lower wall
            var low = exitRight ? w2 : w1;
            float top = low.max.y;
            Surface floor = null, exit = null;
            foreach (var s in surfaces)
            {
                if (s.x0 <= mid && s.x1 >= mid && s.y < Mathf.Max(w1.min.y, w2.min.y) + 2.5f && s.y < top - 4f && (floor == null || s.y > floor.y)) floor = s;
                if (Mathf.Abs(s.y - top) < 0.4f && (exitRight ? (s.x0 >= low.max.x - 0.8f && s.x0 <= low.max.x + 1.5f) : (s.x1 <= low.min.x + 0.8f && s.x1 >= low.min.x - 1.5f))) exit = s;
            }
            if (floor == null || exit == null) continue;
            edges.Add(new Edge { from = floor, to = exit, kind = 3, dir = exitRight ? 1 : -1, takeoffX = mid, wallL = L, wallR = R,
                                 landX = exitRight ? exit.x0 + 1.2f : exit.x1 - 1.2f, time = (top - floor.y) / 3.5f + 0.5f });
        }
    }

    void TryLink(Surface a, Surface b, List<Edge> edges)
    {
        int dir = (b.x0 + b.x1) * 0.5f > (a.x0 + a.x1) * 0.5f ? 1 : -1;
        // neighbouring blocks at the same height → just walk across
        if (Mathf.Abs(a.y - b.y) < 0.3f)
        {
            float gap = dir > 0 ? b.x0 - a.x1 : a.x0 - b.x1;
            if (gap < 1.2f && gap > -0.5f && a.col != b.col)
            { edges.Add(new Edge { from = a, to = b, takeoffX = dir > 0 ? a.x1 : a.x0, dir = dir, kind = 0, landX = dir > 0 ? b.x0 + 0.3f : b.x1 - 0.3f, time = Mathf.Max(gap, 0f) / runSpeed }); return; }
        }
        // overlapping horizontally & b higher → can jump straight up onto it from under its edge
        if (LinkDir(a, b, dir, edges, false)) return;
        // M8: a lower surface that runs under a (tunnels below pens/floors) can also be reached off the OTHER edge —
        // the centres alone pick the wrong side when the drop is at the far end (twin-gate start zones).
        // Only tried when the usual side has no move at all, so existing maps keep exactly their old links.
        bool under = b.y < a.y - 0.5f && b.x0 < a.x1 && b.x1 > a.x0;
        if (under && LinkDir(a, b, -dir, edges, false)) return;
        // T61: a wide floor (50 u pit) sampled every ~8 u misses the take-off spot just beside a narrow ledge above it.
        // Only when nothing at all was found: retry from points 0.5–2.5 u outside b's ends (old links stay identical).
        if (a.x1 - a.x0 > 6f && b.y > a.y + 0.3f) LinkDir(a, b, dir, edges, true);
    }

    bool LinkDir(Surface a, Surface b, int dir, List<Edge> edges, bool fine)
    {
        for (int kind = 0; kind <= MaxKind; kind++)
        {
            Edge bestE = null; float bestT = float.MaxValue, bestCmp = float.MaxValue;
            // takeoff samples across a, ALWAYS including both edges (a drop must leave from the edge,
            // and the stepped samples didn't always land on it)
            float stp = Mathf.Max(0.6f, (a.x1 - a.x0) / 6f);
            var txs = new List<float>();
            if (fine)
            {
                foreach (float o in new[] { 0.5f, 1f, 1.5f, 2f, 2.5f, -0.5f })
                    foreach (float tx0 in new[] { b.x0 - o, b.x1 + o })
                        if (tx0 > a.x0 + 0.05f && tx0 < a.x1 - 0.05f) txs.Add(tx0);
            }
            else
            {
                for (float t0 = a.x0; t0 < a.x1 - 0.05f; t0 += stp) txs.Add(t0);
                txs.Add(a.x1);
            }
            foreach (float tx in txs)
            {
                float edgeX = dir > 0 ? a.x1 : a.x0;
                if (kind == 0 && Mathf.Abs(tx - edgeX) > 0.01f) continue;   // drops leave from the edge
                // ORCH 19:3x bot audit #1: flight times from every take-off are ~equal (the arc is vertical-bound), so the
                // first sample (the FAR edge) used to win → 5.8 u leaps at a crumble's lip (O x23 → 28.8). Tie-break by the
                // horizontal distance to the landing: take off from the spot nearest the target.
                if (Flight(a, b, tx, dir, kind, out float t, out float lx))
                {
                    float cmp = t + Mathf.Abs(lx - tx) / runSpeed * 0.5f;
                    if (cmp < bestCmp) { bestCmp = cmp; bestT = t; bestE = new Edge { from = a, to = b, takeoffX = tx, dir = dir, kind = kind, landX = lx, time = t }; }
                }
            }
            if (bestE != null) { edges.Add(bestE); return true; }   // simplest working move only
        }
        return false;
    }

    // Simulate the arc (with full air control toward the target) and see if we land on b.
    public string LastWhy;
    /// Debug: why can't a racer get from a to b? (tries every kind/takeoff like TryLink)
    public string Why(Surface a, Surface b)
    {
        var sb = new System.Text.StringBuilder();
        int dir = (b.x0 + b.x1) * 0.5f > (a.x0 + a.x1) * 0.5f ? 1 : -1;
        for (int kind = 0; kind <= MaxKind; kind++)
            for (float tx = a.x0; tx <= a.x1 + 0.01f; tx += Mathf.Max(0.6f, (a.x1 - a.x0) / 6f))
            {
                float edgeX = dir > 0 ? a.x1 : a.x0;
                if (kind == 0 && Mathf.Abs(tx - edgeX) > 0.01f) continue;
                LastWhy = "miss";
                if (Flight(a, b, tx, dir, kind, out _, out _)) { sb.Append($" OK k{kind}@{tx:F1}"); continue; }
                sb.Append($" k{kind}@{tx:F1}:{LastWhy}");
            }
        return sb.ToString();
    }

    /// editor audits: one flight with its reason in LastWhy
    public bool TryFlight(Surface a, Surface b, float tx, int dir, int kind) { LastWhy = "miss"; return Flight(a, b, tx, dir, kind, out _, out _); }
    bool Flight(Surface a, Surface b, float tx, int dir, int kind, out float time, out float landX)
    {
        time = 0; landX = 0;
        float x = tx, y = a.y + halfH, vy = kind == 0 ? 0f : jumpV;
        bool usedAir = kind < 2;
        float targetX = Mathf.Clamp(tx + dir * 3f, b.x0, b.x1);
        const float dt = 1f / 30f;
        Vector2 prev = new Vector2(x, y);
        for (int i = 0; i < 90; i++)
        {
            float tgt = Mathf.Clamp(x, b.x0 + 0.2f, b.x1 - 0.2f);
            // going DOWN to a surface that overlaps a's span: first get past a's edge, don't sink through a
            if (b.y < a.y - 0.5f && y - halfH > b.y + 0.1f)
                tgt = dir > 0 ? Mathf.Max(tgt, a.x1 + halfW + 0.5f) : Mathf.Min(tgt, a.x0 - halfW - 0.5f);
            // while still below the target's top, wait at its lip instead of running under it (you can't jump up through a platform)
            if (y - halfH < b.y + 0.1f && !b.oneWay) { float lip = dir > 0 ? b.x0 - halfW - 0.45f : b.x1 + halfW + 0.45f; tgt = dir > 0 ? Mathf.Min(tgt, lip) : Mathf.Max(tgt, lip); }
            float vx = Mathf.Abs(tgt - x) < 0.05f ? 0f : Mathf.Sign(tgt - x) * runSpeed;
            if (!usedAir && vy < 1.5f) { vy = airJumpV; usedAir = true; }
            vy -= gravity * dt; vy = Mathf.Max(vy, -24f);
            x += vx * dt; y += vy * dt; time += dt;
            // hit something solid on the way (head bump / wall)?
            // the target only counts as "not an obstacle" once we're coming down onto its top —
            // platforms are solid, you can't jump up through them from below
            // the source/target colliders are only ignored while the body is at/above their top —
            // a thick rock block must not be fallen THROUGH (hand-made cave maps)
            float feet = y - halfH;
            _rising = vy > 0f;
            // KRIS 19:0x P2 (jump 16): a head bump on a CEILING is not a failed jump — like the real rigidbody, the rise stops
            // (vy = 0) and the flight goes on; only a hit that is still there at the previous height (a wall) fails
            if (vy > 0f && SolidAt(new Vector2(x, y), new Vector2(halfW * 1.9f, halfH * 1.95f), feet > a.y - 1.2f ? a.col : null, feet > b.y - 1.2f ? b.col : null)
                && !SolidAt(new Vector2(x, prev.y), new Vector2(halfW * 1.9f, halfH * 1.95f), (prev.y - halfH) > a.y - 1.2f ? a.col : null, (prev.y - halfH) > b.y - 1.2f ? b.col : null))
            { y = prev.y; vy = 0f; feet = y - halfH; }
            if (SolidAt(new Vector2(x, y), new Vector2(halfW * 1.9f, halfH * 1.95f), feet > a.y - 1.2f ? a.col : null, feet > b.y - 1.2f ? b.col : null)) { LastWhy = Trace ? $"solid@({x:F1},{y - halfH:F1})" : "solid"; return false; }
            _rising = false;
            if (!b.oneWay && (prev.y - halfH) < b.y - 0.15f && (y - halfH) < b.y - 0.15f && b.col != null && b.col.bounds.Intersects(new Bounds(new Vector3(x, y, b.col.bounds.center.z), new Vector3(halfW * 1.8f, halfH * 1.85f, 10f)))) { LastWhy = Trace ? $"under-b@({x:F1},{y - halfH:F1})" : "under-b"; return false; }
            if (_kills.Count > 0 && HitsKill(new Vector2(x, y), new Vector2(halfW * 1.9f, halfH * 1.9f))) { LastWhy = Trace ? $"kill@({x:F1},{y - halfH:F1})" : "kill"; return false; }
            if (vy <= 0f && y - halfH <= b.y + 0.05f && prev.y - halfH >= b.y - 0.05f)
            {
                if (x >= b.x0 - 0.1f && x <= b.x1 + 0.1f)
                {   // aim into the platform, not at its lip (spikes / gaps sit right next to the edges)
                    float m = Mathf.Min(1.0f, (b.x1 - b.x0) * 0.5f);
                    landX = Mathf.Clamp(x, b.x0 + m, b.x1 - m); return true;
                }
                return false;
            }
            if (y < Mathf.Min(a.y, b.y) - 2f) return false;
            prev = new Vector2(x, y);
        }
        return false;
    }

    /// Estimated seconds left to the finish from these feet (route-aware; MaxValue if unknown, e.g. mid-air
    /// far above any surface). Used for race positions instead of raw X (wrong on maps that run left/down).
    public float Remaining(Vector2 feet)
    {
        var s = SurfaceAt(feet) ?? Nearest(feet);
        if (s == null || s.cost == float.MaxValue) return float.MaxValue;
        float tx = s.best != null ? s.best.takeoffX : (s.goal ? finishX : (s.x0 + s.x1) * 0.5f);
        return s.cost + Mathf.Abs(feet.x - tx) / runSpeed;
    }

    /// task 83 / review2 #105: seconds-to-finish only when the feet are on (or within 0.35 u of) a graph surface —
    /// Nearest() in the air over a fold of the route picked a surface far ahead and the cached best never forgot it.
    public float RemainingOn(Vector2 feet)
    {
        var s = SurfaceAt(feet);
        if (s == null || s.cost == float.MaxValue) return float.MaxValue;
        float tx = s.best != null ? s.best.takeoffX : (s.goal ? finishX : (s.x0 + s.x1) * 0.5f);
        return s.cost + Mathf.Abs(feet.x - tx) / runSpeed;
    }

    public Surface SurfaceAt(Vector2 feet)
    {
        Surface best = null; float bd = 0.35f;
        foreach (var s in surfaces)
        {
            if (feet.x < s.x0 - 0.5f || feet.x > s.x1 + 0.5f) continue;
            float d = Mathf.Abs(feet.y - s.y);
            if (d < bd) { bd = d; best = s; }
        }
        return best;
    }
}
