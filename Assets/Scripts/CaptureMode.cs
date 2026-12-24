using UnityEngine;

/// Review-video helper: open the build with ?capture=30 and game time advances exactly 1/30 s per
/// rendered frame, so a slow headless browser still records smooth, real-speed animation.
public static class CaptureMode
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        string url = Application.absoluteURL ?? "";
        // ?hero=N plays hero N for this visit only (not saved) — review shots of every hero's animations
        int hi = url.IndexOf("hero=");
        if (hi >= 0 && hi + 5 < url.Length && char.IsDigit(url[hi + 5])) CharacterRunner.SessionChoice(url[hi + 5] - '0');
        // ?elimtest=1: review aid for the A5 ghosts — rounds end ~6 s after GO and 3 racers are cut
        ElimTest = url.Contains("elimtest=1");
        // ?matchmode=0 (quick: you + 7 bots) / 4 (training: alone) — close-up animation review without the 32-racer trial
        int mm = url.IndexOf("matchmode=");
        if (mm >= 0 && mm + 10 < url.Length && (url[mm + 10] == '0' || url[mm + 10] == '4'))
            RaceManager.Mode = url[mm + 10] == '0' ? RaceManager.MatchMode.Quick : RaceManager.MatchMode.Training;
        int i = url.IndexOf("capture=");
        if (i < 0) return;
        int end = i + 8; while (end < url.Length && char.IsDigit(url[end])) end++;
        if (int.TryParse(url.Substring(i + 8, end - i - 8), out int fps) && fps > 0) Time.captureFramerate = fps;
    }
    public static bool ElimTest;
    public static float Now => Time.captureFramerate > 0 ? Time.time : Time.unscaledTime;
}
