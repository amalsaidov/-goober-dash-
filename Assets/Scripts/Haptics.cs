using UnityEngine;

/// S1 Settings ▸ Controls ▸ Vibration (Off / Light / Strong). Phones only (navigator.vibrate — Android browsers;
/// iOS Safari ignores it). level: 0 = button tap, 1 = dash / light event, 2 = death.
public static class Haptics
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void SD_Vibrate(int ms);
#endif
    static readonly int[,] MS = { { 0, 0, 0 }, { 8, 14, 40 }, { 18, 30, 90 } };

    public static void Buzz(int level)
    {
        int s = Opts.Get("c_vib"); if (s <= 0) return;
        if (UnityEngine.InputSystem.Touchscreen.current == null) return;   // desktop: nothing to shake
        int ms = MS[Mathf.Clamp(s, 0, 2), Mathf.Clamp(level, 0, 2)];
#if UNITY_WEBGL && !UNITY_EDITOR
        SD_Vibrate(ms);
#else
        if (ms > 0 && level > 0) Handheld.Vibrate();
#endif
    }
}
