using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class NavGraphTest
{
    public static void ListStray()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        int gm = LayerMask.GetMask("Ground");
        foreach (var c in Object.FindObjectsByType<BoxCollider2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (((1 << c.gameObject.layer) & gm) == 0 || c.isTrigger) continue;
            var t = c.transform; string path = t.name; while (t.parent != null) { t = t.parent; path = t.name + "/" + path; }
            if (path.StartsWith("ClassicTrack/")) continue;
            Debug.Log($"[STRAY] {path} active={c.gameObject.activeInHierarchy} b={c.bounds}");
        }
    }

    /// 5 candidate maps for Kris to review: build each, check it's finishable, dump JSON for the preview renderer.
    public static void Variants()
    {
        var v = new (string name, int seed, MapGen.Diff d, string theme, string plan)[] {
            ("A Lantern Climb", 7101, MapGen.Diff.Normal, "night",  "R:rope,stairs,ninja,pits | T | L:pillars,spikes,pits,rope,pits"),
            ("B Koi Pond Run",  7202, MapGen.Diff.Normal, "mist",   "R:pits,bounce,pits,mover,pits,rope,sprint,pits,spikes,pits,mover,pits"),
            ("C Temple Tower",  7303, MapGen.Diff.Hard,   "dawn",   "R:stairs,pits | T | L:climb,pits | T | R:ninja,pillars | T | L:pits,spikes"),
            ("D Cliff Descent", 7404, MapGen.Diff.Normal, "sunset", "R:stairs,climb,stairs,pits | W | R:spikes,pits,rope | W | R:pits,pillars,pits"),
            ("E Rooftop Chase", 7505, MapGen.Diff.Hard,   "oni",    "R:sprint,pits,pillars,rope,pits,spikes,ninja,stairs,pits,bounce,pits,pillars"),
        };
        string dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "goober-diag/variants");
        System.IO.Directory.CreateDirectory(dir);
        foreach (var m in v)
        {
            for (int k = 0; k < 12; k++)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var lv = MapGen.Generate(m.name, m.seed + k, m.d, m.plan, m.theme);
                RuntimeLevelBuilder.Build(lv, true, "CustomTrack");
                Physics2D.SyncTransforms();
                NavGraph.Trace = true; var g = NavGraph.Build(7f, 9.81f * 3.6f);
                var st = g.SurfaceAt(new Vector2(lv.startX, -2.5f));
                bool ok = st != null && st.cost < float.MaxValue;
                if (!ok && k < 11) continue;
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, m.name.Replace(' ', '_') + ".json"), JsonUtility.ToJson(lv));
                Debug.Log($"[VARIANT] {m.name} seed={m.seed + k} ok={ok} est={MapGen.EstimateSeconds(lv):F0}s");
                break;
            }
        }
    }

    /// Corridor-style candidates (CaveGen) for Kris's review: check finishable, dump JSON for previews.
    /// Hand-made maps: ~/goober-diag/handmaps/*.json → reachability + path.
    public static void HandMaps()
    {
        string dir = System.Environment.GetEnvironmentVariable("HANDDIR");
        if (string.IsNullOrEmpty(dir)) dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "goober-diag/handmaps");
        foreach (var f in System.IO.Directory.GetFiles(dir, "*.json"))
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lv = JsonUtility.FromJson<LevelData>(System.IO.File.ReadAllText(f));
            RuntimeLevelBuilder.Build(lv, true, "CustomTrack");
            Physics2D.SyncTransforms();
            var g = NavGraph.Build(7f, 9.81f * 3.6f);
            var st = g.SurfaceAt(new Vector2(lv.startX, lv.startY - 1f));
            var sb = new System.Text.StringBuilder();
            foreach (var su in g.surfaces) sb.Append($"\n    {(su.cost < float.MaxValue ? "ok" : "XX")} {su.x0:F1}..{su.x1:F1}@{su.y:F2}{(su.goal ? " GOAL" : "")} c={(su.cost < float.MaxValue ? su.cost : -1):F1}{(su.best != null ? $" -> k{su.best.kind} {su.best.to.x0:F0}..{su.best.to.x1:F0}@{su.best.to.y:F1}" : "")}");
            var whyPairs = System.Environment.GetEnvironmentVariable("WHY");
            if (!string.IsNullOrEmpty(whyPairs))
                foreach (var pr in whyPairs.Split(';'))
                {
                    var v = System.Array.ConvertAll(pr.Split(','), float.Parse);
                    NavGraph.Surface s1 = null, s2 = null;
                    foreach (var su in g.surfaces)
                    {
                        if (su.x0 <= v[0] && v[0] <= su.x1 && Mathf.Abs(su.y - v[1]) < 0.2f) s1 = su;
                        if (su.x0 <= v[2] && v[2] <= su.x1 && Mathf.Abs(su.y - v[3]) < 0.2f) s2 = su;
                    }
                    Debug.Log($"[WHY] {pr}: " + (s1 != null && s2 != null ? g.Why(s1, s2) : "no surface"));
                }
            Debug.Log($"[HAND] {lv.name} surf={g.surfaces.Count} start={(st != null ? $"{st.x0:F1}..{st.x1:F1}@{st.y:F1} cost={st.cost:F0}" : "none")}{sb}");
            // task 73 (weapon spawns): the bots' optimal route from the start (highest reachable surface under the start point)
            NavGraph.Surface s0 = null;
            foreach (var su in g.surfaces)
                if (su.cost < float.MaxValue && su.x0 - 1f <= lv.startX && lv.startX <= su.x1 + 1f && su.y <= lv.startY + 0.5f && (s0 == null || su.y > s0.y)) s0 = su;
            var path = new System.Text.StringBuilder(); var cur = s0; int n = 0;
            while (cur != null && n++ < 400) { path.Append($"\n    P {cur.x0:F1}..{cur.x1:F1}@{cur.y:F2} c={cur.cost:F1}{(cur.best != null ? $" k{cur.best.kind} tx={cur.best.takeoffX:F1}" : "")}"); if (cur.goal) break; cur = cur.best != null ? cur.best.to : null; }
            Debug.Log($"[PATH] {lv.name}{path}");
        }
    }

    public static void CaveVariants()
    {
        string dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "goober-diag/variants");
        System.IO.Directory.CreateDirectory(dir);
        foreach (var spec in CaveGen.Candidates())
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lv = CaveGen.Generate(spec);
            RuntimeLevelBuilder.Build(lv, true, "CustomTrack");
            Physics2D.SyncTransforms();
            var g = NavGraph.Build(7f, 9.81f * 3.6f);
            var st = g.SurfaceAt(new Vector2(lv.startX, 0f));
            int reach = 0; foreach (var s in g.surfaces) if (s.cost < float.MaxValue) reach++;
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, spec.name.Replace(' ', '_') + ".json"), JsonUtility.ToJson(lv));
            var sb = new System.Text.StringBuilder();
            var cur = st; int n = 0;
            while (cur != null && cur.best != null && n++ < 300) { sb.Append($" ({cur.x0:F0}..{cur.x1:F0}@{cur.y:F1} k{cur.best.kind})"); cur = cur.best.to; }
            var sl = new System.Text.StringBuilder();
            foreach (var su in g.surfaces) sl.Append($"\n    {(su.cost < float.MaxValue ? "ok" : "XX")} {su.x0:F1}..{su.x1:F1}@{su.y:F2}{(su.goal ? " GOAL" : "")}");
            Debug.Log("[CAVESURF] " + spec.name + sl);
            if (spec.name.StartsWith("C"))
            {
                NavGraph.Surface sa = null, sbb = null;
                foreach (var su in g.surfaces) { if (su.y == 0f && su.x0 < 1f) sa = su; if (Mathf.Abs(su.y - 1.67f) < 0.1f) sbb = su; }
                if (sa != null && sbb != null) Debug.Log("[WHY] " + g.Why(sa, sbb));
                NavGraph.Surface sc = null; foreach (var su in g.surfaces) if (su.y == 0f && su.x0 > 11f && su.x0 < 12f) sc = su;
                if (sbb != null && sc != null) Debug.Log("[WHY2] " + g.Why(sbb, sc));
                Debug.Log($"[EDGES] step best={(sbb?.best != null ? "y" : "n")} ");
            }
            Debug.Log($"[CAVE] {spec.name} surf={g.surfaces.Count} reach={reach} start={(st != null ? $"{st.x0:F1}..{st.x1:F1}@{st.y:F1} cost={st.cost:F0}" : "none")}\n  PATH:{sb}");
        }
    }

    public static void SeedSearch()
    {
        string plan = "R:rope,ninja,pits,pillars,spikes,pits | T | L:spikes,pillars,pits,climb,pits | T | R:pillars,spikes,mover,pits,pillars,pits | T | L:spikes,pits,pillars,pits,spikes,pits,pillars";
        var dd = MapGen.Diff.Hard; string sub = plan;
        for (int seed = 4400; seed < 4416; seed++)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lv = MapGen.Generate("Shrine", seed, dd, sub, "dawn");
            RuntimeLevelBuilder.Build(lv, true, "CustomTrack");
            Physics2D.SyncTransforms();
            var g = NavGraph.Build(7f, 9.81f * 3.6f);
            var st = g.SurfaceAt(new Vector2(lv.startX, -2.5f));
            Debug.Log($"[SEED] {seed} ok={(st != null && st.cost < float.MaxValue)} est={MapGen.EstimateSeconds(lv):F0}");
        }
    }

    [MenuItem("Game/Test NavGraph on parkour maps")]
    public static void Run()
    {
        foreach (var pm in DefaultLevels.Parkour())
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RuntimeLevelBuilder.Build(pm.level, true, "CustomTrack");
            Physics2D.SyncTransforms();
            var g = NavGraph.Build(7f, 9.81f * 3.6f);
            var st = g.SurfaceAt(new Vector2(pm.level.startX, -2.5f));
            int reach = 0; foreach (var s in g.surfaces) if (s.cost < float.MaxValue) reach++;
            var sb = new System.Text.StringBuilder();
            sb.Append($"[NGTEST] {pm.level.name} surf={g.surfaces.Count} reach={reach} start={(st != null && st.cost < float.MaxValue)} startCost={(st != null ? st.cost : -1):F0} est={MapGen.EstimateSeconds(pm.level):F0}s");
            { var cur = st; int n = 0; sb.Append("\n   PATH:");
              while (cur != null && cur.best != null && n++ < 200) { sb.Append($" ({cur.x0:F0}..{cur.x1:F0}@{cur.y:F1} k{cur.best.kind})"); cur = cur.best.to; } }
            // list surfaces in x order showing reachability, to find the broken link
            var list = new System.Collections.Generic.List<NavGraph.Surface>(g.surfaces);
            list.Sort((a, b) => a.x0.CompareTo(b.x0));
            foreach (var s in list) sb.Append($"\n   {(s.cost < float.MaxValue ? "ok " : "XX ")} x={s.x0:F1}..{s.x1:F1} y={s.y:F2} {s.col.name}{(s.goal ? " GOAL" : "")}");
            Debug.Log(sb.ToString());
            System.IO.File.WriteAllText("/Users/mac/goober-diag/maps/" + pm.level.name.Replace(" ", "_") + ".json", JsonUtility.ToJson(pm.level));
        }
    }

    /// KRIS 12-27 (D) single jump only: for every trial map, the double-jump graph's best route from the start; every
    /// kind-2 link on it = a step a single jump can't do (rise / gap printed). TRIALS env = letters.
    public static void SingleJumpAudit()
    {
        string ids = System.Environment.GetEnvironmentVariable("TRIALS");
        if (string.IsNullOrEmpty(ids)) ids = "HFOLRSCMEABK";
        var sb = new System.Text.StringBuilder();
        System.Collections.Generic.List<(string a, string b, int dir, float tx, float lx, float time)> k2list = null;
        string jvs = System.Environment.GetEnvironmentVariable("JV");
        if (!string.IsNullOrEmpty(jvs)) NavGraph.JumpV = float.Parse(jvs, System.Globalization.CultureInfo.InvariantCulture);
        sb.Append($"JV={NavGraph.JumpV}");
        foreach (char ch in ids)
        {
            string id = ch.ToString();
            var ta = id == "Z" ? Resources.Load<TextAsset>("Levels/final_chain") : Resources.Load<TextAsset>("Maps/trial_" + id.ToLowerInvariant());   // Z = T8 chain tower
            if (ta == null) continue;
            foreach (int mk in new[] { 2, 1 })
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var lv = JsonUtility.FromJson<LevelData>(ta.text);
                RuntimeLevelBuilder.Build(lv, true, "CustomTrack");
                // movers are somewhere else when the race builds its graph → not a fixed surface (match the game)
                if (System.Environment.GetEnvironmentVariable("NOMOVERS") == "1") foreach (var mp in Object.FindObjectsByType<MovingPlatform>(FindObjectsSortMode.None)) mp.gameObject.SetActive(false);
                Physics2D.SyncTransforms();
                NavGraph.MaxKind = mk;
                var g = NavGraph.Build(7f, 9.81f * 3.6f);
                NavGraph.Surface st = null;
                foreach (var su in g.surfaces)
                    if (su.x0 - 0.5f <= lv.startX && lv.startX <= su.x1 + 0.5f && su.y <= lv.startY + 0.6f && (st == null || su.y > st.y)) st = su;
                int reach = 0; foreach (var su in g.surfaces) if (su.cost < float.MaxValue) reach++;
                sb.Append($"\n[SJ] {id} {lv.name} mk={mk} start=({lv.startX:F1},{lv.startY:F1}) surf={g.surfaces.Count} reach={reach} startOK={(st != null && st.cost < float.MaxValue)} cost={(st != null && st.cost < float.MaxValue ? st.cost : -1f):F1}");
                if (mk == 1 && st != null && st.cost == float.MaxValue)
                {   // forward set from the start vs the goal-connected set → nearest bridges
                    var fw = new System.Collections.Generic.HashSet<NavGraph.Surface> { st }; var q = new System.Collections.Generic.Queue<NavGraph.Surface>(); q.Enqueue(st);
                    while (q.Count > 0) { var u = q.Dequeue(); foreach (var e in g.allEdges) if (e.from == u && fw.Add(e.to)) q.Enqueue(e.to); }
                    sb.Append($"\n   fwd={fw.Count}");
                    var cands = new System.Collections.Generic.List<(float d, NavGraph.Surface a, NavGraph.Surface b)>();
                    foreach (var a in fw) foreach (var b in g.surfaces)
                    {
                        if (b.cost == float.MaxValue) continue;
                        float dx = Mathf.Max(0f, Mathf.Max(b.x0 - a.x1, a.x0 - b.x1)), dy = b.y - a.y;
                        cands.Add((dx + Mathf.Max(0f, dy) * 1.5f + Mathf.Max(0f, -dy) * 0.2f, a, b));
                    }
                    cands.Sort((x, y) => x.d.CompareTo(y.d));
                    for (int i = 0; i < Mathf.Min(6, cands.Count); i++)
                    { var c = cands[i]; sb.Append($"\n   BRIDGE? {c.a.x0:F1}..{c.a.x1:F1}@{c.a.y:F2} -> {c.b.x0:F1}..{c.b.x1:F1}@{c.b.y:F2} rise={c.b.y - c.a.y:F2} | {g.Why(c.a, c.b)}"); }
                    // furthest-forward surfaces (by the mk=2 cost) as a progress hint
                }
                string shw = System.Environment.GetEnvironmentVariable("SHOWX");
                if (mk == 1 && !string.IsNullOrEmpty(shw))
                {
                    var w = System.Array.ConvertAll(shw.Split(','), v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
                    foreach (var su in g.surfaces)
                    {
                        if (su.x1 < w[0] || su.x0 > w[1] || su.y < w[2] || su.y > w[3]) continue;
                        sb.Append($"\n   SURF {su.x0:F1}..{su.x1:F1}@{su.y:F2} cost={(su.cost < float.MaxValue ? su.cost.ToString("F1") : "INF")} col={su.col.name}");
                        foreach (var e in g.allEdges) if (e.from == su) sb.Append($"\n      -> k{e.kind} {e.to.x0:F1}..{e.to.x1:F1}@{e.to.y:F2}");
                    }
                }
                string whp = System.Environment.GetEnvironmentVariable("WHYP");
                if (mk == 1 && !string.IsNullOrEmpty(whp))
                {
                    var w = System.Array.ConvertAll(whp.Split(','), v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
                    NavGraph.Surface sa = null, sb2 = null;
                    foreach (var su in g.surfaces)
                    {
                        if (su.x0 - 0.3f <= w[0] && w[0] <= su.x1 + 0.3f && Mathf.Abs(su.y - w[1]) < 0.3f) sa = su;
                        if (su.x0 - 0.3f <= w[2] && w[2] <= su.x1 + 0.3f && Mathf.Abs(su.y - w[3]) < 0.3f) sb2 = su;
                    }
                    if (sa == null || sb2 == null) sb.Append("\n   WHYP no surface " + (sa == null ? "a" : "b"));
                    else
                    {
                        NavGraph.Trace = true;
                        foreach (int dr in new[] { 1, -1 })
                            for (float tx = Mathf.Max(sa.x0, Mathf.Min(sb2.x0, sb2.x1) - 6f); tx <= Mathf.Min(sa.x1, sb2.x1 + 6f); tx += 0.3f)
                            { bool ok = g.TryFlight(sa, sb2, tx, dr, 1); sb.Append($"\n   WHYP d{dr} tx={tx:F1} {(ok ? "OK" : g.LastWhy)}"); }
                        NavGraph.Trace = false;
                    }
                }
                string Key(NavGraph.Surface q) => $"{q.x0:F1}..{q.x1:F1}@{q.y:F2}";
                if (mk == 2)
                {
                    k2list = new System.Collections.Generic.List<(string a, string b, int dir, float tx, float lx, float time)>();
                    foreach (var e in g.allEdges) if (e.kind == 2) k2list.Add((Key(e.from), Key(e.to), e.dir, e.takeoffX, e.landX, e.time));
                    continue;
                }
                {   // fewest double-jump links: Dijkstra over the single-jump graph + the double-jump-only links (+1000 each)
                    var byKey = new System.Collections.Generic.Dictionary<string, NavGraph.Surface>();
                    foreach (var su in g.surfaces) byKey[Key(su)] = su;
                    var all = new System.Collections.Generic.List<NavGraph.Edge>(g.allEdges);
                    foreach (var k in k2list)
                        if (byKey.TryGetValue(k.a, out var fa) && byKey.TryGetValue(k.b, out var fb))
                            all.Add(new NavGraph.Edge { from = fa, to = fb, kind = 2, dir = k.dir, takeoffX = k.tx, landX = k.lx, time = k.time });
                    var dist = new System.Collections.Generic.Dictionary<NavGraph.Surface, float>(); var prevE = new System.Collections.Generic.Dictionary<NavGraph.Surface, NavGraph.Edge>();
                    var open = new System.Collections.Generic.List<NavGraph.Surface>();
                    if (st != null) { dist[st] = 0f; open.Add(st); }
                    NavGraph.Surface goal = null;
                    while (open.Count > 0)
                    {
                        open.Sort((x, y) => dist[x].CompareTo(dist[y])); var u = open[0]; open.RemoveAt(0);
                        if (u.goal) { goal = u; break; }
                        foreach (var e in all)
                        {
                            if (e.from != u) continue;
                            float nd = dist[u] + e.time + (e.kind == 2 ? 1000f : 0f);
                            if (!dist.TryGetValue(e.to, out var od) || nd < od) { dist[e.to] = nd; prevE[e.to] = e; if (!open.Contains(e.to)) open.Add(e.to); }
                        }
                    }
                    var path = new System.Collections.Generic.List<NavGraph.Edge>();
                    for (var v = goal; v != null && prevE.TryGetValue(v, out var pe); v = pe.from) path.Insert(0, pe);
                    int k2n = 0; foreach (var e in path) if (e.kind == 2) k2n++;
                    sb.Append($"\n   MINPATH links={path.Count} needDouble={k2n}");
                    foreach (var e in path) if (e.kind == 2)
                    {
                        var c0 = e.from; float gap = e.dir > 0 ? e.to.x0 - c0.x1 : c0.x0 - e.to.x1;
                        sb.Append($"\n   FIX {c0.x0:F1}..{c0.x1:F1}@{c0.y:F2} -> {e.to.x0:F1}..{e.to.x1:F1}@{e.to.y:F2} rise={e.to.y - c0.y:F2} gap={gap:F1} d{e.dir} tx={e.takeoffX:F1} land={e.landX:F1} | {g.Why(c0, e.to)}");
                    }
                }
                continue;
                var cur = st; int n = 0;
                while (cur != null && cur.best != null && n++ < 400)
                {
                    var e = cur.best;
                    if (e.kind == 2)
                    {
                        float gap = e.dir > 0 ? e.to.x0 - cur.x1 : cur.x0 - e.to.x1;
                        sb.Append($"\n   K2 {cur.x0:F1}..{cur.x1:F1}@{cur.y:F2} -> {e.to.x0:F1}..{e.to.x1:F1}@{e.to.y:F2} rise={e.to.y - cur.y:F2} gap={gap:F1} d{e.dir} tx={e.takeoffX:F1} | single: {g.Why(cur, e.to)}");
                    }
                    cur = e.to;
                }
            }
        }
        NavGraph.MaxKind = 1;
        Debug.Log(sb.ToString());
        System.IO.File.WriteAllText("/private/tmp/claude-502/s/474948488686/scratchpad/sj_audit.txt", sb.ToString());
    }

    public static void MillGateTest()
    {
        string dir = System.Environment.GetEnvironmentVariable("HANDDIR");
        foreach (var f in System.IO.Directory.GetFiles(dir, "*.json"))
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lv = JsonUtility.FromJson<LevelData>(System.IO.File.ReadAllText(f));
            RuntimeLevelBuilder.Build(lv, true, "CustomTrack");
            Physics2D.SyncTransforms();
            var st = typeof(Windmill).GetMethod("Start", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int n = 0, g = 0;
            foreach (var w in Object.FindObjectsByType<Windmill>(FindObjectsSortMode.None))
            {
                st.Invoke(w, null); n++; if (w.Gate) g++;
                Debug.Log($"[GATE] {lv.name} {w.transform.position.x:F1},{w.transform.position.y:F1} arms={w.arms} r={w.radius:F2} gate={w.Gate} snap={w.snapBeats}");
            }
            Debug.Log($"[GATE] {lv.name} mills={n} gates={g}");
        }
    }

    public static void ProbeAt()
    {
        string f = System.Environment.GetEnvironmentVariable("PROBEMAP");
        var v = System.Array.ConvertAll(System.Environment.GetEnvironmentVariable("PROBE").Split(','), float.Parse);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var lv = JsonUtility.FromJson<LevelData>(System.IO.File.ReadAllText(f));
        RuntimeLevelBuilder.Build(lv, true, "CustomTrack");
        Physics2D.SyncTransforms();
        foreach (var c in Physics2D.OverlapBoxAll(new Vector2(v[0], v[1]), new Vector2(v[2], v[3]), 0f))
            Debug.Log($"[PROBE] {c.name} parent={(c.transform.parent ? c.transform.parent.name : "-")} type={c.GetType().Name} trig={c.isTrigger} layer={LayerMask.LayerToName(c.gameObject.layer)} bounds={c.bounds.min.x:F2},{c.bounds.min.y:F2}..{c.bounds.max.x:F2},{c.bounds.max.y:F2}");
    }
}
