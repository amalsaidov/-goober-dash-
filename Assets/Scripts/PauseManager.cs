using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// ESC to pause / resume.  Only pauses during an active race.
/// Uses Time.unscaledDeltaTime so the pause UI still animates while paused.
/// </summary>
public class PauseManager : MonoBehaviour
{
    public static PauseManager Instance;

    public bool IsPaused { get; private set; }

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Update()
    {
        // ESC on keyboard (null on iPad — mobile uses the ⏸ touch button)
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !(UIManager.Instance != null && UIManager.Instance.settingsPanel != null && UIManager.Instance.settingsPanel.activeInHierarchy))
            TogglePause();   // U62: with Settings open over the pause card, Esc closes Settings (MenuBack)
        // phone turned to portrait mid-race (the page shows "rotate" over the game) → pause, don't keep racing blind
        if (!IsPaused && Application.isMobilePlatform && Screen.height > Screen.width && Racing) Pause();
        if (_armT > 0f && Time.unscaledTime - _armT > 3f) Disarm();
    }

    // S1 «confirm leaving a match»: the first tap on MAIN MENU turns it into «SURE? TAP AGAIN» for 3 s
    float _armT = -1f; UnityEngine.UI.Text _armLbl; string _armOrig;
    void Arm()
    {
        _armT = Time.unscaledTime;
        var ui = UIManager.Instance;
        if (ui != null && ui.pausePanel != null)
            foreach (var mb in ui.pausePanel.GetComponentsInChildren<MenuButton>(true))
                if (mb.action == MenuButton.Action.MainMenuFromPause) { _armLbl = mb.GetComponentInChildren<UnityEngine.UI.Text>(true); break; }
        if (_armLbl != null)
        {
            _armOrig = _armLbl.text;
            bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
            _armLbl.text = ru ? "ТОЧНО? ЕЩЁ РАЗ" : "SURE? TAP AGAIN";
        }
        Sfx.Play("click");
    }
    void Disarm()
    {
        if (_armLbl != null && _armOrig != null) _armLbl.text = _armOrig;
        _armT = -1f; _armLbl = null; _armOrig = null;
    }

    bool Racing => RaceManager.Instance != null && RaceManager.Instance.IsRacing;
    // tab hidden / app switched / notification centre → pause instead of letting bots run on (no auto-resume)
    void OnApplicationFocus(bool f) { if (!f && !IsPaused && Racing && !NetRoom.InRace) Pause(); }
    void OnApplicationPause(bool p) { if (p && !IsPaused && Racing && !NetRoom.InRace) Pause(); }

    /// <summary>Called by the ⏸ touch button and by keyboard ESC.</summary>
    public void TogglePause()
    {
        if (IsPaused)
            Resume();
        else if (RaceManager.Instance != null && (RaceManager.Instance.IsRacing || RaceManager.Gathering))   // B4: the hub can be left too
            Pause();
    }

    // ── Pause ─────────────────────────────────────────────────────────────

    void Pause()
    {
        IsPaused        = true;
        Time.timeScale  = NetRoom.InRace ? 1f : 0f;   // online race: the menu opens, the race (and the host's bots) go on
        UIManager.Instance?.ShowPauseMenu();
    }

    // ── Public actions (wired via MenuButton) ────────────────────────────

    public void Resume()
    {
        Disarm();
        IsPaused       = false;
        Time.timeScale = 1f;
        UIManager.Instance?.HidePauseMenu();
    }

    /// U28: leaving (or restarting) a match you are still in → the History shows it as «left»
    static void LogLeft()
    {
        if (MatchLog.Live && RaceManager.Instance != null) MatchLog.Abandon(Mathf.Max(1, RaceManager.Instance.CurrentRound));
    }

    public void RestartGame()
    {
        LogLeft();
        IsPaused       = false;
        Time.timeScale = 1f;
        UIManager.Instance?.HidePauseMenu(null);
        RaceManager.Instance?.PlayAgain();
    }

    public void GoToMainMenu()
    {
        bool inMatch = RaceManager.Instance != null && (RaceManager.Instance.IsRacing || RaceManager.Gathering);
        if (inMatch && Opts.On("g_confirm") && _armT < 0f) { Arm(); return; }
        Disarm();
        LogLeft();
        IsPaused       = false;
        Time.timeScale = 1f;
        UIManager.Instance?.HidePauseMenu(null);
        RaceManager.Instance?.ReturnToMainMenu();
    }
}
