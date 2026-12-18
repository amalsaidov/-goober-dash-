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

    public static void SeedSearch()
    {
        string plan = "R:spikes,pillars,climb,spikes | W | R:pillars,mover,spikes | T | L:spikes,pillars,climb,pits,spikes | W | L:pillars,spikes,mover | T | R:spikes,pillars,pits,spikes";
        var dd = MapGen.Diff.Insane; string sub = plan;
        for (int seed = 5500; seed < 5516; seed++)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lv = MapGen.Generate("Oni", seed, dd, sub, "oni");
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
