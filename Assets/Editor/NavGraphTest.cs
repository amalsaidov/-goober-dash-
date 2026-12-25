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
            foreach (var su in g.surfaces) sb.Append($"\n    {(su.cost < float.MaxValue ? "ok" : "XX")} {su.x0:F1}..{su.x1:F1}@{su.y:F2}{(su.goal ? " GOAL" : "")}{(su.best != null ? $" -> k{su.best.kind} {su.best.to.x0:F0}..{su.best.to.x1:F0}@{su.best.to.y:F1}" : "")}");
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
}
