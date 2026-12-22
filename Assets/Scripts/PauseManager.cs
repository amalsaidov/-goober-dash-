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
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
            TogglePause();
        // phone turned to portrait mid-race (the page shows "rotate" over the game) → pause, don't keep racing blind
        if (!IsPaused && Application.isMobilePlatform && Screen.height > Screen.width && Racing) Pause();
    }

    bool Racing => RaceManager.Instance != null && RaceManager.Instance.IsRacing;
    // tab hidden / app switched / notification centre → pause instead of letting bots run on (no auto-resume)
    void OnApplicationFocus(bool f) { if (!f && !IsPaused && Racing) Pause(); }
    void OnApplicationPause(bool p) { if (p && !IsPaused && Racing) Pause(); }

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
        Time.timeScale  = 0f;
        UIManager.Instance?.ShowPauseMenu();
    }

    // ── Public actions (wired via MenuButton) ────────────────────────────

    public void Resume()
    {
        IsPaused       = false;
        Time.timeScale = 1f;
        UIManager.Instance?.HidePauseMenu();
    }

    public void RestartGame()
    {
        IsPaused       = false;
        Time.timeScale = 1f;
        UIManager.Instance?.HidePauseMenu(null);
        RaceManager.Instance?.PlayAgain();
    }

    public void GoToMainMenu()
    {
        IsPaused       = false;
        Time.timeScale = 1f;
        UIManager.Instance?.HidePauseMenu(null);
        RaceManager.Instance?.ReturnToMainMenu();
    }
}
