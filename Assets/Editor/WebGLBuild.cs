using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Headless WebGL build for remote phone testing (GitHub Pages hosting).
public static class WebGLBuild
{
    const string OutDir = "/Users/mac/Library/GooberBuilds/webgl";

    [MenuItem("Game/Build WebGL")]
    public static void Build()
    {
        // Regenerate SampleScene from code so the latest UI / night-town background /
        // layout changes are baked in before building. SceneSetup only auto-runs when
        // the scene is empty, so an existing (already-built) scene would otherwise ship stale.
        try { SceneSetup.Setup(); }
        catch (System.Exception e) { Debug.LogWarning("[WebGLBuild] scene regen: " + e.Message); }

        // Q1: hero/UI/tile art uncompressed + no mipmaps (sharp, same on every device)
        try { SharpImport.Ensure(); }
        catch (System.Exception e) { Debug.LogWarning("[WebGLBuild] sharp import: " + e.Message); }

        // Explicit scene list so CREATE MAP (LevelEditor) and COMMUNITY MAPS load in the build.
        // SampleScene MUST stay index 0 (startup scene).
        string[] scenes = new[]
        {
            "Assets/Scenes/SampleScene.unity",
            "Assets/Scenes/LevelEditor.unity",
            "Assets/Scenes/CommunityMaps.unity",
        }.Where(p => System.IO.File.Exists(p)).ToArray();
        if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/SampleScene.unity" };

        try
        {
            // Gzip + JS decompression fallback: GitHub Pages can't send Content-Encoding for our files,
            // so the loader inflates them itself. ~100 MB → ~30 MB download on phones.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            // NOTE: do NOT use .None — it turns normally-caught internal throws (URP/NGO
            // control flow) into a fatal "Uncaught exception from main loop → Halting" → black screen.
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.runInBackground = true;
        }
        catch (System.Exception e) { Debug.LogWarning("[WebGLBuild] settings: " + e.Message); }

        // Fix "URP asset not at last version" (side effect of the 6000.3->6000.0 project move):
        // reserialize the render-pipeline assets at this editor's version so the build preprocessor passes.
        try
        {
            var paths = new System.Collections.Generic.List<string> { "Assets/UniversalRenderPipelineGlobalSettings.asset" };
            foreach (var g in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Settings" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith(".asset") && !paths.Contains(p)) paths.Add(p);
            }
            AssetDatabase.ForceReserializeAssets(paths);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WebGLBuild] reserialized render-pipeline assets: " + paths.Count);
        }
        catch (System.Exception e) { Debug.LogWarning("[WebGLBuild] reserialize: " + e.Message); }

        try { EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL); }
        catch (System.Exception e) { Debug.LogWarning("[WebGLBuild] switch: " + e.Message); }

        var opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutDir,
            target = BuildTarget.WebGL,
            targetGroup = BuildTargetGroup.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("[WebGLBuild] result=" + report.summary.result + " totalSize=" + report.summary.totalSize + " out=" + OutDir);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 7);
    }
}
