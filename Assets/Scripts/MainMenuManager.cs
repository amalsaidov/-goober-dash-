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
        if (nm == null || !nm.IsListening) { MapSelectPanel.Show(); return; }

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
        UIManager.Instance?.ShowRecords();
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
}
