using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Swaps the course in the main game scene: the built-in "Track" or any LevelData (built-in map,
/// player map, later a map from the backend). Bots need no setup — NavGraph builds their routes
/// from whatever geometry is active when the race starts.
public class CustomMapRace : MonoBehaviour
{
    public static LevelData Current;                         // null = classic built-in track
    static readonly Dictionary<RacePlayer, Vector3> _classicSpawn = new Dictionary<RacePlayer, Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded += (s, m) => OnLoaded();
        OnLoaded();
    }

    static void OnLoaded()
    {
        _classicSpawn.Clear(); Current = null;
        // Community Maps → RACE: open the game straight on that map
        if (LevelSession.LevelToPlay != null && FindAnyObjectByType<RaceManager>() != null)
            new GameObject("CustomMapRace").AddComponent<CustomMapRace>();
    }

    IEnumerator Start()
    {
        yield return null;   // let RacePlayer.Start record default spawns first
        Apply(LevelSession.LevelToPlay);
        var ui = UIManager.Instance;
        if (ui != null) { ui.HideMainMenu(); ui.ShowDifficultyPanel(); }
        Destroy(gameObject);
    }

    /// Put this map in the scene (null = restore the classic track) and line racers up at its start.
    public static void Apply(LevelData level)
    {
        var racers = FindObjectsByType<RacePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var r in racers) if (!_classicSpawn.ContainsKey(r)) _classicSpawn[r] = r.transform.position;

        var old = GameObject.Find("CustomTrack"); if (old != null) { old.SetActive(false); Destroy(old); }
        var track = FindTrack();
        Current = level;
        if (level == null)
        {
            if (track != null) track.SetActive(true);
            foreach (var r in racers) if (_classicSpawn.TryGetValue(r, out var p)) r.SetSpawn(p);
            NavGraph.Current = null;
            return;
        }
        if (track != null) track.SetActive(false);
        Debug.Log($"[MapSwap] {level.name} classicFound={track != null}");
        RuntimeLevelBuilder.Build(level, true, "CustomTrack");
        System.Array.Sort(racers, (a, b) => a.isHuman.CompareTo(b.isHuman));
        Vector3 s = level.StartPos;
        for (int i = 0; i < racers.Length; i++) racers[i].SetSpawn(s + new Vector3(0.3f * i, 0.4f, 0f));
        var cam = Camera.main;
        if (cam != null) cam.transform.position = new Vector3(s.x, s.y + 2f, cam.transform.position.z);
    }

    /// Toggles every classic-course root (a scene may hold more than one).
    class TrackSet
    {
        public List<GameObject> roots = new List<GameObject>();
        public void SetActive(bool on) { foreach (var r in roots) if (r != null) r.SetActive(on); }
    }
    static TrackSet FindTrack()
    {
        var t = new TrackSet();
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects()) if (go.name == "ClassicTrack") t.roots.Add(go);
        return t.roots.Count > 0 ? t : null;
    }
}
