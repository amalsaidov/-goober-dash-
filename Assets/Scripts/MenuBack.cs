using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// U62: one Back for every menu panel. Esc and the phone's / browser's Back close the TOPMOST open panel by pressing
/// that panel's own BACK button (exactly the tap path → no dead ends, no duplicated close logic). In a race / the hub
/// Esc stays the pause key (PauseManager); the phone's Back there pauses, and on the pause card resumes.
/// U60: Enter on the bare lobby = PLAY.
/// Runs early so panels with their own Esc (Profile, Results, key capture, layout editor, TRY IT) are seen as busy first.
[DefaultExecutionOrder(-500)]
public class MenuBack : MonoBehaviour
{
    static MenuBack _inst;
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void SB_Arm();
#else
    static void SB_Arm() { }
#endif
    bool _armed;
    float _nextArmCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (_inst != null) return;
        var go = new GameObject("MenuBack");   // SendMessage target name — keep
        DontDestroyOnLoad(go);
        _inst = go.AddComponent<MenuBack>();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && !Onboarding.Open && !MapRating.IsOpen)   // U54: first-launch card owns the keys
        {
            if (kb.escapeKey.wasPressedThisFrame) TryBack();
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) TryPlay();
        }
        // keep one extra history entry while the Back button has something to do (checked 4×/s)
        if (!_armed && Time.unscaledTime >= _nextArmCheck)
        {
            _nextArmCheck = Time.unscaledTime + 0.25f;
            if (BrowserBackUseful()) { _armed = true; SB_Arm(); }
        }
    }

    // ── state ───────────────────────────────────────────────────────────────
    static bool Live
    {
        get { var rm = RaceManager.Instance; return rm != null && (rm.IsRacing || RaceManager.Gathering); }
    }
    static bool Paused => PauseManager.Instance != null && PauseManager.Instance.IsPaused;
    static bool SettingsOpen { get { var ui = UIManager.Instance; return ui != null && ui.settingsPanel != null && ui.settingsPanel.activeInHierarchy; } }

    /// panels that handle Esc themselves this frame
    static bool Busy =>
        ProfilePanel.IsOpen || ResultsPanel.IsOpen || KeyBindButton.Listening ||
        (TouchControlsOverlay.Instance != null && TouchControlsOverlay.Instance.Busy) ||
        GameObject.Find("GooberIntroOverlay") != null;

    static bool IsBack(Button b)
    {
        var n = b.gameObject.name;
        if (n == "Back" || n.EndsWith("Back") || n.EndsWith("_BACK")) return true;
        var t = b.GetComponentInChildren<Text>(false);
        if (t == null) return false;
        var s = t.text.Trim().ToUpperInvariant();
        return s.EndsWith("BACK") || s.EndsWith("НАЗАД");
    }

    /// The BACK button of the topmost open panel (siblings drawn last are on top). The lobby itself, the race HUD and the
    /// pause card are not panels to go back from. A panel mid-transition (raycasts blocked, not fully visible) is skipped.
    public static Button TopBack()
    {
        var canvas = GameObject.Find("GameCanvas"); if (canvas == null) return null;
        var ui = UIManager.Instance; var t = canvas.transform;
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            var c = t.GetChild(i).gameObject;
            if (!c.activeInHierarchy) continue;
            if (ui != null && (c == ui.mainMenuPanel || c == ui.hudRoot || c == ui.pausePanel)) continue;
            var cg = c.GetComponent<CanvasGroup>();
            if (cg != null && (cg.alpha < 0.05f || (!cg.blocksRaycasts && cg.alpha < 0.99f))) continue;
            foreach (var b in c.GetComponentsInChildren<Button>(false))
                if (b.interactable && IsBack(b)) return b;
        }
        return null;
    }

    static bool TypingInField()
    {
        var es = EventSystem.current; var g = es != null ? es.currentSelectedGameObject : null;
        var f = g != null ? g.GetComponent<InputField>() : null;
        return f != null && f.isFocused;
    }

    // ── actions ─────────────────────────────────────────────────────────────
    static bool TryBack()
    {
        if (Busy) return false;
        if ((Live || Paused) && !SettingsOpen) return false;   // race: Esc = pause (PauseManager)
        var b = TopBack();
        if (b == null) { if (LobbyV2.StubOpen) { Sfx.Play("click"); LobbyV2.Instance.CloseStub(); return true; } if (LobbyV2.ModesOpen) { Sfx.Play("click"); LobbyV2.Instance.CloseModes(); return true; } return false; }   // D3
        b.onClick.Invoke();
        return true;
    }

    static void TryPlay()
    {
        var ui = UIManager.Instance;
        if (ui == null || ui.mainMenuPanel == null || !ui.mainMenuPanel.activeInHierarchy) return;
        if (Busy || Live || Paused || TypingInField() || TopBack() != null || LobbyV2.StubOpen) return;
        var ob = GameObject.Find("OnboardingPanel"); if (ob != null && ob.activeInHierarchy) return;
        Sfx.Play("click");
        if (LobbyV2.Instance != null && LobbyV2.Instance.isActiveAndEnabled) LobbyV2.Instance.PlayPressed();   // D3: Enter = PLAY → modes, again = FIND MATCH
        else MainMenuManager.Instance?.OnPlay();
    }

    bool BrowserBackUseful()
    {
        if (Live || Paused || ProfilePanel.IsOpen || ResultsPanel.IsOpen) return true;
        return TopBack() != null || LobbyV2.ModesOpen || LobbyV2.StubOpen;
    }

    /// Called from SakuraBack.jslib when the extra history entry is popped (phone Back / browser Back).
    public void OnBrowserBack(string _)
    {
        _armed = false; _nextArmCheck = 0f;
        if (KeyBindButton.Listening || (TouchControlsOverlay.Instance != null && TouchControlsOverlay.Instance.Busy)) return;
        if (ProfilePanel.IsOpen) { ProfilePanel.Back(); return; }
        if (ResultsPanel.IsOpen) { ResultsPanel.Hide(); RaceManager.Instance?.ReturnToMainMenu(); return; }
        if (SettingsOpen || !(Live || Paused)) { TryBack(); return; }
        PauseManager.Instance?.TogglePause();   // race / hub: Back pauses, Back on the pause card resumes
    }
}
