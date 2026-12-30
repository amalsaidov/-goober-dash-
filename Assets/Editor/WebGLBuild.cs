using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Headless WebGL build for remote phone testing (GitHub Pages hosting).
public static class WebGLBuild
{
    static string OutDir => string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SD_WEBGL_OUT")) ? "/Users/mac/Library/GooberBuilds/webgl" : System.Environment.GetEnvironmentVariable("SD_WEBGL_OUT");   // parallel workers build into their own dir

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
            // OPT2: Brotli (measured -19 % download vs gzip on our files). SD_GZIP=1 builds gzip for A/B.
            PlayerSettings.WebGL.compressionFormat = System.Environment.GetEnvironmentVariable("SD_GZIP") == "1"
                ? WebGLCompressionFormat.Gzip : WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            // NOTE: do NOT use .None — it turns normally-caught internal throws (URP/NGO
            // control flow) into a fatal "Uncaught exception from main loop → Halting" → black screen.
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.runInBackground = true;
            // OPT7: Log/Warning without a managed stack walk (each Debug.Log on WebGL walked the stack + crossed into JS);
            // Error/Exception keep ScriptOnly so real problems still carry their trace.
            PlayerSettings.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            PlayerSettings.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            PlayerSettings.SetStackTraceLogType(LogType.Assert, StackTraceLogType.None);
            PlayerSettings.SetStackTraceLogType(LogType.Error, StackTraceLogType.ScriptOnly);
            PlayerSettings.SetStackTraceLogType(LogType.Exception, StackTraceLogType.ScriptOnly);
        }
        catch (System.Exception e) { Debug.LogWarning("[WebGLBuild] settings: " + e.Message); }

        // OPT1: wasm code optimization (was "Shorter Build Time" = no -Os/-O3, no LTO). SD_CODEOPT overrides for A/B.
        try
        {
            string co = System.Environment.GetEnvironmentVariable("SD_CODEOPT");
            if (string.IsNullOrEmpty(co)) co = "RuntimeSpeedLTO";   // measured: DiskSizeLTO -5 % fps, RuntimeSpeedLTO +19 % fps vs BuildTimes
            EditorUserBuildSettings.SetPlatformSettings("WebGL", "CodeOptimization", co);
            var t = System.Type.GetType("UnityEditor.WebGL.UserBuildSettings, UnityEditor.WebGL.Extensions");
            var pr = t?.GetProperty("codeOptimization", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (pr != null && pr.CanWrite) pr.SetValue(null, System.Enum.Parse(pr.PropertyType, co));
            Debug.Log("[WebGLBuild] codeOptimization=" + (pr != null ? pr.GetValue(null) : "(no UserBuildSettings) " + co));
        }
        catch (System.Exception e) { Debug.LogWarning("[WebGLBuild] codeOptimization: " + e.Message); }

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

        // U80: main build = DXT textures (desktop GPUs). A second pass with ASTC (phones/tablets: iOS Safari and most
        // Android Chrome have no DXT, so the loader unpacked those blocks to RGBA32 on the CPU = 4-8x the GPU memory)
        // only differs in the .data file -> copied in as webgl.astc.data.unityweb; index.html picks it by GL extension.
        AstcOverrides(false);   // undo a crashed earlier ASTC pass, if any

        BuildReport report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("[WebGLBuild] dxt result=" + report.summary.result + " totalSize=" + report.summary.totalSize);
        bool ok = report.summary.result == BuildResult.Succeeded;
        string sumLine = "[WebGLBuild] result=" + report.summary.result + " totalSize=" + report.summary.totalSize + " out=" + OutDir;   // the report object dies with the next BuildPlayer

        if (ok && System.Environment.GetEnvironmentVariable("SD_NO_ASTC") != "1")
        {
            string astcDir = OutDir + "_astc";
            try
            {
                // (EditorUserBuildSettings.webGLBuildSubtarget is ignored by the Unity 6 build profile -> per-texture overrides)
                AstcOverrides(true);
                var o2 = opts; o2.locationPathName = astcDir;
                BuildReport r2 = BuildPipeline.BuildPlayer(o2);
                Debug.Log("[WebGLBuild] astc result=" + r2.summary.result + " totalSize=" + r2.summary.totalSize);
                string src = astcDir + "/Build/webgl_astc.data.unityweb";
                if (!System.IO.File.Exists(src)) src = astcDir + "/Build/" + System.IO.Path.GetFileName(astcDir) + ".data.unityweb";
                string dst = OutDir + "/Build/webgl.astc.data.unityweb";
                if (r2.summary.result == BuildResult.Succeeded && System.IO.File.Exists(src))
                {
                    System.IO.File.Copy(src, dst, true);
                    string Md5(string f) { using (var m = System.Security.Cryptography.MD5.Create()) using (var st = System.IO.File.OpenRead(f)) return System.BitConverter.ToString(m.ComputeHash(st)); }
                    bool same = Md5(OutDir + "/Build/webgl.wasm.unityweb") == Md5(astcDir + "/Build/" + System.IO.Path.GetFileName(astcDir) + ".wasm.unityweb");
                    Debug.Log("[WebGLBuild] astc data copied: " + new System.IO.FileInfo(dst).Length + " bytes (dxt " +
                              new System.IO.FileInfo(OutDir + "/Build/webgl.data.unityweb").Length + "), wasm identical=" + same);
                    if (!same) { System.IO.File.Delete(dst); Debug.LogWarning("[WebGLBuild] wasm differs -> astc data dropped"); }
                }
                else Debug.LogWarning("[WebGLBuild] astc data missing: " + src);
            }
            catch (System.Exception e) { Debug.LogWarning("[WebGLBuild] astc pass: " + e.Message); }
            finally
            {
                try { AstcOverrides(false); } catch (System.Exception e) { Debug.LogWarning("[WebGLBuild] astc revert: " + e.Message); }
                try { System.IO.Directory.Delete(astcDir, true); } catch { }
            }
        }

        Debug.Log(sumLine);
        EditorApplication.Exit(ok ? 0 : 7);
    }

    const string AstcList = "Library/sd_astc_overrides.txt";

    /// on: every block-compressed texture without its own WebGL override gets a temporary WebGL override to ASTC
    /// (6x6 opaque / 4x4 with alpha; ASTC also packs the NPOT backgrounds DXT had to leave raw). Uncompressed folders
    /// (SharpImport: heroes, UI, tiles) stay uncompressed. off: removes exactly the overrides listed in AstcList.
    static void AstcOverrides(bool on)
    {
        var done = new System.Collections.Generic.List<string>();
        AssetDatabase.StartAssetEditing();
        try
        {
            if (on)
            {
                foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (p.StartsWith("Assets/EditorArt/")) continue;   // SIZE1: editor-only art, never in the build
                    if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                    if (ti.textureCompression == TextureImporterCompression.Uncompressed) continue;
                    var web = ti.GetPlatformTextureSettings("WebGL");
                    if (web.overridden) continue;
                    web.overridden = true;
                    web.maxTextureSize = ti.maxTextureSize;
                    web.textureCompression = ti.textureCompression;
                    web.format = ti.DoesSourceTextureHaveAlpha() ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
                    ti.SetPlatformTextureSettings(web);
                    ti.SaveAndReimport();
                    done.Add(p);
                }
                System.IO.File.WriteAllLines(AstcList, done);
                Debug.Log("[WebGLBuild] astc overrides on: " + done.Count + " -> " + string.Join(", ", done));
            }
            else
            {
                if (!System.IO.File.Exists(AstcList)) return;
                foreach (var p in System.IO.File.ReadAllLines(AstcList))
                {
                    if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                    var web = ti.GetPlatformTextureSettings("WebGL");
                    if (!web.overridden) continue;
                    web.overridden = false;
                    web.format = TextureImporterFormat.Automatic;
                    ti.SetPlatformTextureSettings(web);
                    ti.SaveAndReimport();
                    done.Add(p);
                }
                System.IO.File.Delete(AstcList);
                Debug.Log("[WebGLBuild] astc overrides off: " + done.Count);
            }
        }
        finally { AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }
    }
}
