using UnityEditor;
using UnityEngine;

public static class BotSimBuild
{
    public static void Build()
    {
        SceneSetup.Setup();
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/SampleScene.unity" },
            locationPathName = "/Users/mac/Library/GooberBuilds/botsim/BotSim.app",
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.Development
        };
        var r = BuildPipeline.BuildPlayer(opts);
        Debug.Log("[BotSimBuild] result=" + r.summary.result);
    }
}
