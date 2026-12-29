using UnityEngine;

/// KRIS 12-30 01:04 «интерфейс низкокачественный … размытость»: the page (index.html adaptDpr) used to lower the canvas
/// devicePixelRatio after two slow fps samples ANYWHERE and keep it in localStorage for good, so a phone that once lagged
/// drew every menu at 1.5x forever. Now the game tells the page when a race runs: the adaptive drop works only inside a
/// race, the menus always get the full ratio back, nothing is saved across sessions.
public static class PageDpr
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void SD_RaceJs(int on);
#endif
    static int _last = -1;
    public static void Race(bool on)
    {
        int v = on ? 1 : 0; if (v == _last) return; _last = v;
#if UNITY_WEBGL && !UNITY_EDITOR
        try { SD_RaceJs(v); } catch { }
#endif
    }
}
