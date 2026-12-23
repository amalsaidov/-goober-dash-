using UnityEngine;

/// U59: one source for the safe area. WebGL browsers report the whole screen, so `?notch=1` simulates an iPhone
/// 19.5:9 cut-out for review screenshots (landscape: 59 pt left/right + 21 pt home bar; portrait: 59 pt top + 34 pt bottom).
public static class SafeArea
{
    static int _sim = -1;
    static bool Sim { get { if (_sim < 0) _sim = (Application.absoluteURL ?? "").Contains("notch=1") ? 1 : 0; return _sim == 1; } }

    public static Rect Rect
    {
        get
        {
            var s = Screen.safeArea;
            if (!Sim) return s;
            float w = Screen.width, h = Screen.height;
            if (w >= h) { float x = w * (59f / 852f), b = h * (21f / 393f); return new Rect(x, b, w - 2f * x, h - b); }
            float t = h * (59f / 852f), bb = h * (34f / 852f); return new Rect(0f, bb, w, h - t - bb);
        }
    }
}
