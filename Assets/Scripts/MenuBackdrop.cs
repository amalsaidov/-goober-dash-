using UnityEngine;
using UnityEngine.UI;

/// Shows the night-town menu backdrop (image + dark scrim) ONLY while a menu panel
/// is visible. During a race all menus are hidden, so the backdrop hides too and the
/// actual game world (sky / track / characters) becomes visible instead of being
/// covered by the full-screen UI image.
public class MenuBackdrop : MonoBehaviour
{
    public Graphic image;
    public Graphic scrim;

    void Awake()
    {
        // Cover the game world from frame 1 (before the menu activates) so the player
        // never sees the gameplay scene flash before the menu.
        if (image != null) image.enabled = true;
        if (scrim != null) scrim.enabled = true;
    }

    void Update()
    {
        // Show the night-town backdrop whenever a race is NOT actively running
        // (menu, settings, loading, startup, countdown-setup). Hide it only once the
        // in-game HUD is up, so the real game world shows during the race.
        bool show = !RaceRunning();
        if (image != null && image.enabled != show) image.enabled = show;
        if (scrim != null && scrim.enabled != show)
        {
            scrim.enabled = show;
            foreach (Transform c in scrim.transform) c.gameObject.SetActive(show);   // readability shades
        }
    }

    static bool A(GameObject g) => g != null && g.activeInHierarchy;

    bool RaceRunning()
    {
        var ui = UIManager.Instance;
        return ui != null && A(ui.hudRoot);
    }
}
