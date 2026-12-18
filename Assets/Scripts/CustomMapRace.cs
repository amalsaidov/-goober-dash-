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
        ApplyTheme(level != null ? level.theme : "");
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
        // the human stands a body-width behind the bot pack (they're solid to each other now)
        int bi = 0;
        for (int i = 0; i < racers.Length; i++)
            racers[i].SetSpawn(racers[i].isHuman ? s + new Vector3(-1.2f, 0.4f, 0f) : s + new Vector3(0.3f * bi++, 0.4f, 0f));
        var cam = Camera.main;
        if (cam != null) cam.transform.position = new Vector3(s.x, s.y + 2f, cam.transform.position.z);
    }

    // ── per-map mood: swap / tint the world backdrop ─────────────────────
    static Sprite _origBg; static Color _origCol;
    static void ApplyTheme(string theme)
    {
        var bd = FindAnyObjectByType<CameraBackdrop>();
        var sr = bd != null ? bd.GetComponent<SpriteRenderer>() : null;
        if (sr == null) return;
        if (_origBg == null) { _origBg = sr.sprite; _origCol = sr.color; }
        Sprite spr = _origBg; Color col = _origCol;
        switch (theme)
        {
            case "sunset":
                var t = Resources.Load<Texture2D>("Backgrounds/sunset_town");
                if (t != null)
                {
                    t.filterMode = FilterMode.Point;
                    spr = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), _origBg.pixelsPerUnit * t.height / Mathf.Max(1f, _origBg.rect.height));
                }
                break;
            case "dawn": col = new Color(1.0f, 0.80f, 0.92f); break;
            case "mist": col = new Color(0.62f, 0.86f, 0.84f); break;
            case "oni":  col = new Color(1.0f, 0.50f, 0.50f); break;
        }
        sr.sprite = spr; sr.color = col;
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
