using UnityEngine;
using UnityEngine.SceneManagement;

/// Task 58: ?editor=1 (or ?screen=editor) opens the map editor straight away (resumes the autosaved map).
public static class EditorDeepLink
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        var u = Application.absoluteURL ?? "";
        if (!(u.Contains("editor=1") || u.Contains("screen=editor"))) return;
        if (SceneManager.GetActiveScene().name == "LevelEditor") return;
        Open();
    }

    /// From the lobby / maps screen: resume the autosave (or a fresh starter map).
    public static void Open()
    {
        LevelSession.EditingLevel = null;
        LevelSession.PlayImmediately = false;
        LevelSession.ReturnScene = "SampleScene";
        SceneManager.LoadScene("LevelEditor");
    }
}
