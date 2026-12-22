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
        int i = url.IndexOf("capture=");
        if (i < 0) return;
        int end = i + 8; while (end < url.Length && char.IsDigit(url[end])) end++;
        if (int.TryParse(url.Substring(i + 8, end - i - 8), out int fps) && fps > 0) Time.captureFramerate = fps;
    }
    public static float Now => Time.captureFramerate > 0 ? Time.time : Time.unscaledTime;
}
