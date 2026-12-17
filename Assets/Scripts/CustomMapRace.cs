using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// When LevelSession.LevelToPlay is set (Community Maps → RACE), swap the built-in "Track" for that map
/// in the main game scene, line all racers up at its start and go straight to difficulty select.
/// Bots need no setup: NavGraph builds their routes from the new geometry when the race starts.
public class CustomMapRace : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded += (s, m) => { if (LevelSession.LevelToPlay != null && FindAnyObjectByType<RaceManager>() != null) new GameObject("CustomMapRace").AddComponent<CustomMapRace>(); };
        if (LevelSession.LevelToPlay != null && FindAnyObjectByType<RaceManager>() != null) new GameObject("CustomMapRace").AddComponent<CustomMapRace>();
    }

    IEnumerator Start()
    {
        var level = LevelSession.LevelToPlay;
        if (level == null) yield break;
        var track = GameObject.Find("Track");
        if (track != null) track.SetActive(false);
        foreach (var wp in FindObjectsByType<WaypointPath>(FindObjectsSortMode.None)) wp.gameObject.SetActive(false);
        RuntimeLevelBuilder.Build(level, true, "CustomTrack");

        yield return null;   // let RacePlayer.Start record its default spawn first, then override it
        var racers = FindObjectsByType<RacePlayer>(FindObjectsSortMode.None);
        System.Array.Sort(racers, (a, b) => a.isHuman.CompareTo(b.isHuman));
        Vector3 s = level.StartPos;
        for (int i = 0; i < racers.Length; i++)
            racers[i].SetSpawn(s + new Vector3(0.3f * i, 0.4f, 0f));

        var ui = UIManager.Instance;
        if (ui != null) { ui.HideMainMenu(); ui.ShowDifficultyPanel(); }
        var cam = Camera.main;
        if (cam != null) cam.transform.position = new Vector3(s.x, s.y + 2f, cam.transform.position.z);
    }
}
