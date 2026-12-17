using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Creates / opens the standalone Level Editor scene. The scene holds a single
/// <see cref="LevelEditorController"/>, which builds its own camera, grid and UI
/// at runtime — so pressing Play drops you straight into the editor.
/// (SceneSetup's auto-builder is scoped to SampleScene, so it leaves this alone.)
/// </summary>
public static class LevelEditorSetup
{
    const string SCENE_PATH = "Assets/Scenes/LevelEditor.unity";

    [MenuItem("Game/Open Level Editor")]
    public static void OpenLevelEditor()
    {
        if (System.IO.File.Exists(SCENE_PATH))
        {
            EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
            Debug.Log("[LevelEditor] Opened existing editor scene. Press ▶ Play to edit.");
            return;
        }
        CreateScene();
    }

    [MenuItem("Game/Setup Level Editor Scene")]
    public static void CreateScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[LevelEditor] Stop Play Mode first.");
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var go = new GameObject("LevelEditor");
        go.AddComponent<LevelEditorController>();

        System.IO.Directory.CreateDirectory("Assets/Scenes");
        bool saved = EditorSceneManager.SaveScene(scene, SCENE_PATH);
        if (saved)
            Debug.Log("[LevelEditor] Created " + SCENE_PATH + " ✅  Press ▶ Play to start editing.");
        else
            Debug.LogError("[LevelEditor] Failed to save " + SCENE_PATH);
    }
}
