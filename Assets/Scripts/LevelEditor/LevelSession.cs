using UnityEngine;

/// <summary>
/// Tiny cross-scene carrier for the maps system. Static fields survive scene
/// loads within a play session, so this routes data between the main menu, the
/// Community Maps browser, the Level Editor and the play/test run.
/// </summary>
public static class LevelSession
{
    /// <summary>Level to load into a race/play run, or null for the default track.</summary>
    public static LevelData LevelToPlay;

    /// <summary>Level to open in the editor (edit or create). Null = start blank.</summary>
    public static LevelData EditingLevel;

    /// <summary>When true the editor jumps straight into a play-test on load
    /// (used when the player picks "Play" on a community map).</summary>
    public static bool PlayImmediately;

    /// <summary>Scene to return to when leaving the editor/play run
    /// (e.g. "CommunityMaps" or "SampleScene"). Defaults to the main game scene.</summary>
    public static string ReturnScene = "SampleScene";

    /// <summary>Legacy flag kept for compatibility.</summary>
    public static bool ReturnToEditor;

    public static bool HasCustomLevel => LevelToPlay != null;

    public static void Clear()
    {
        LevelToPlay = null;
        EditingLevel = null;
        PlayImmediately = false;
        ReturnToEditor = false;
        ReturnScene = "SampleScene";
    }
}
