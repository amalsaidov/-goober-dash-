using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Wires the maps system into the project so it works at runtime:
///  • creates the LevelEditor and CommunityMaps scenes (each holds one controller
///    that builds its screen at runtime),
///  • registers SampleScene + LevelEditor + CommunityMaps in Build Settings so the
///    in-game buttons can SceneManager.LoadScene them by name.
/// Runs automatically on editor load (idempotent, never touches the open scene)
/// and is also available via Game ▸ Setup Maps System.
/// </summary>
[InitializeOnLoad]
public static class MapsSystemSetup
{
    const string GAME   = "Assets/Scenes/SampleScene.unity";
    const string EDITOR = "Assets/Scenes/LevelEditor.unity";
    const string COMM   = "Assets/Scenes/CommunityMaps.unity";

    static MapsSystemSetup()
    {
        EditorApplication.delayCall += EnsureSetup;
    }

    [MenuItem("Game/Setup Maps System")]
    public static void EnsureSetupMenu() => EnsureSetup();

    /// <summary>Opens the main game scene — used via -executeMethod so a relaunch
    /// lands on SampleScene instead of whatever tool scene was last open.</summary>
    [MenuItem("Game/Open Game Scene")]
    public static void OpenGameScene()
    {
        if (EditorApplication.isPlaying) return;
        if (System.IO.File.Exists(GAME))
            EditorSceneManager.OpenScene(GAME, OpenSceneMode.Single);
    }

    static void EnsureSetup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (ParrelSync.ClonesManager.IsClone()) return;

        Directory.CreateDirectory("Assets/Scenes");
        bool created = false;
        created |= EnsureControllerScene(EDITOR, "LevelEditor",   typeof(LevelEditorController));
        created |= EnsureControllerScene(COMM,   "CommunityMaps", typeof(CommunityMapsController));
        if (created) AssetDatabase.Refresh();
        EnsureBuildSettings();
    }

    // Creates a minimal scene holding a single controller GameObject, without
    // disturbing the scene the user currently has open (built additively, saved,
    // then closed).
    static bool EnsureControllerScene(string path, string goName, System.Type controller)
    {
        if (File.Exists(path)) return false;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var go = new GameObject(goName);
        go.AddComponent(controller);
        EditorSceneManager.MoveGameObjectToScene(go, scene);
        bool saved = EditorSceneManager.SaveScene(scene, path);
        EditorSceneManager.CloseScene(scene, true);
        if (saved) Debug.Log("[MapsSystem] Created " + path);
        else       Debug.LogError("[MapsSystem] Failed to save " + path);
        return saved;
    }

    static void EnsureBuildSettings()
    {
        var wanted = new[] { GAME, EDITOR, COMM };
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        bool changed = false;

        foreach (var p in wanted)
        {
            if (!File.Exists(p)) continue;
            if (!list.Exists(s => s.path == p))
            {
                list.Add(new EditorBuildSettingsScene(p, true));
                changed = true;
            }
        }

        // SampleScene must be index 0 so a player build boots into the game.
        int gi = list.FindIndex(s => s.path == GAME);
        if (gi > 0)
        {
            var g = list[gi];
            list.RemoveAt(gi);
            list.Insert(0, g);
            changed = true;
        }

        if (changed)
        {
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("[MapsSystem] Build Settings updated (" + list.Count + " scenes).");
        }
    }
}
