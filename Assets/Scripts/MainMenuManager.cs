using UnityEngine;

public class MainMenuManager : MonoBehaviour
{
    public static MainMenuManager Instance;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // ── PLAY button ───────────────────────────────────────────────────────
    public void OnPlay()
    {
        var ui = UIManager.Instance;
        if (ui == null) return;

        // Offline: pick a map first (multiplayer lobbies keep the classic track for now)
        var nm = Unity.Netcode.NetworkManager.Singleton;
        if (nm == null || !nm.IsListening) { QuickRace(); return; }

        if (MenuAnimator.Instance != null)
            MenuAnimator.Instance.Transition(ui.mainMenuPanel, ui.difficultyPanel);
        else
        {
            ui.HideMainMenu();
            ui.ShowDifficultyPanel();
        }
    }

    // ── BACK from difficulty select → main menu ────────────────────────────
    public void OnDifficultyBack()
    {
        var ui = UIManager.Instance;
        if (ui == null) return;
        if (MenuAnimator.Instance != null)
            MenuAnimator.Instance.Transition(ui.difficultyPanel, ui.mainMenuPanel);
        else
        {
            ui.HideDifficultyPanel();
            ui.ShowMainMenu();
        }
    }

    // ── CREATE button → Level Editor (blank canvas) ────────────────────────
    public void OnCreate()
    {
        LevelSession.EditingLevel    = new LevelData { name = "My Level" };
        LevelSession.PlayImmediately = false;
        LevelSession.ReturnScene     = "SampleScene";
        LoadSceneSafe("LevelEditor");
    }

    // ── COMMUNITY MAPS button → map browser ────────────────────────────────
    public void OnCommunityMaps()
    {
        LoadSceneSafe("CommunityMaps");
    }

    static void LoadSceneSafe(string sceneName)
    {
        if (Application.CanStreamedLevelBeLoaded(sceneName))
            UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
        else
            Debug.LogWarning("[Menu] Scene not in Build Settings yet: " + sceneName +
                             ". Run 'Game > Setup Maps System'.");
    }

    // ── RECORDS button (placeholder for now) ───────────────────────────────
    public void OnRecords()
    {
        ProfilePanel.Show();   // U1: RECORDS → Profile
    }

    // ── SETTINGS button ───────────────────────────────────────────────────
    public void OnSettings()
    {
        // Settings slides in on top; main menu stays visible behind
        UIManager.Instance?.ShowSettings();
    }

    // ── BACK button inside settings ───────────────────────────────────────
    public void OnSettingsBack()
    {
        UIManager.Instance?.HideSettings();
    }

    // ── PLAY AGAIN on end screen ──────────────────────────────────────────
    public void OnPlayAgain()
    {
        RaceManager.Instance?.PlayAgain();
    }

    // ── MAIN MENU on end screen ───────────────────────────────────────────
    public void OnGoToMainMenu()
    {
        RaceManager.Instance?.ReturnToMainMenu();
    }

    // Kris/review 2026-12-22: PLAY = race in ONE tap (was PLAY → map → difficulty → race).
    // Map is the last one raced (or the first built-in); map/difficulty change via the lobby mode card.
    public static void QuickRace()
    {
        if (UIManager.Instance == null) return;
        // U65: petal wipe covers the menu first, the swap to the hub happens behind it (no black frames)
        if (!BotSim.Active && !PlayWipe.Active && PlayWipe.Run(QuickRaceNow)) return;
        if (PlayWipe.Active) return;   // a wipe is already carrying a PLAY press
        QuickRaceNow();
    }

    static void QuickRaceNow()
    {
        var ui = UIManager.Instance; if (ui == null) return;
        // M16: once, point PLAY at the new wide round-1 map (it heads the built-in list)
        if (PlayerPrefs.GetInt("m16_r1map", 0) == 0) { PlayerPrefs.SetInt("m16_r1map", 1); PlayerPrefs.SetString("last_map", RaceManager.R1MapName); }
        LevelData pick = null; string last = PlayerPrefs.GetString("last_map", "");
        foreach (var m in DefaultLevels.Visible()) { if (pick == null) pick = m.level; if (m.level.name == last) { pick = m.level; break; } }
        if (CustomMapRace.Current != null && (!DefaultLevels.OneMap || CustomMapRace.Current.name == RaceManager.R1MapName || !DefaultLevels.Parkour().Exists(m => m.level == CustomMapRace.Current))) pick = CustomMapRace.Current;   // a map picked on the map screen wins (M16b: hidden built-ins don't)
        // review aid: ?map=castle / caverns / pilgrimage picks that built-in map for this visit
        var u = Application.absoluteURL ?? ""; int mi = u.IndexOf("map=");
        if (mi >= 0)
        {
            string id = u.Substring(mi + 4); int amp = id.IndexOf('&'); if (amp >= 0) id = id.Substring(0, amp); id = id.ToLower();
            foreach (var m in DefaultLevels.Parkour()) if (id.Length > 2 && m.level.name.ToLower().Contains(id)) { pick = m.level; break; }
        }
        // CONTENT-v2 preview: ?trial=X (or by default the set's first trial) unless a ?map= review link asked for a built-in
        { int uf = MapCatalog.UrlField(); if (uf > 0 && !TestLaunch.Active && DefaultLevels.UrlTrial() != null) { RaceManager.Mode = RaceManager.MatchMode.Quick; RaceManager.FieldOverride = uf; } }   // review aid ?trial=X&field=16
        bool trial = false;
        DefaultLevels.SetShow = false;
        if (mi < 0) { DefaultLevels.BeginSet(!string.IsNullOrEmpty(DefaultLevels.PickedTrial) ? DefaultLevels.NextPlayTrial(true) : DefaultLevels.UrlTrial() ?? DefaultLevels.NextPlayTrial(true)); var tl = DefaultLevels.SetTrial(1); if (tl != null) { pick = tl; trial = true; } else DefaultLevels.SetShow = false; if (TestMenu.Solo(DefaultLevels.SetId(1)) && DefaultLevels.SetShow) RaceManager.Mode = RaceManager.MatchMode.Training; }   // KRIS 15:4x: the ring (also ?trial=G) is always solo, no timer
        if (pick != null) { CustomMapRace.Apply(pick); if (!trial) PlayerPrefs.SetString("last_map", pick.name); }
        ui.HideMainMenu();
        DifficultyManager.Instance?.Select(SkillRating.Pick());   // task 47
    }
}
