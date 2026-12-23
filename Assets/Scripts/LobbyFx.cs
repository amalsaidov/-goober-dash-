using System;
using System.Collections.Generic;
using UnityEngine;

/// D6: one set of screen transitions for the kit screens (mode select, stub screens). Same timings as MenuAnimator (U62):
/// in = 180 ms ease-out (fade + short slide from the side you are going to), out = 130 ms ease-in (fade + slide back).
/// Forward (open / push) slides in from the right, Back (pop) from the left, windows (purchase / reward) pop from 0.94.
/// Everything runs on unscaled time in LateUpdate (no coroutines → safe while paused); «Reduce motion» = instant.
/// A new tween on the same CanvasGroup replaces the old one without running its callback, so fast taps never leave a
/// half-faded screen behind; leaving the lobby (OnDisable) or a language rebuild finishes every tween at once.
public partial class LobbyV2
{
    internal const float FxIn = 0.18f, FxOut = 0.13f, FxSlide = 56f;

    class Tw
    {
        public CanvasGroup cg; public RectTransform rt; public Vector2 basePos, off0, off1;
        public float a0, a1, s0, s1, t0, dur; public bool easeIn; public Action done;
    }
    readonly List<Tw> _tw = new List<Tw>();

    /// Fade cg a0→a1 and move rt by off0→off1 (relative to its position now) and scale s0→s1 over dur.
    internal void Fx(CanvasGroup cg, RectTransform rt, float a0, float a1, Vector2 off0, Vector2 off1, float dur,
                     Action done = null, float s0 = 1f, float s1 = 1f, bool easeIn = false)
    {
        if (cg == null) { done?.Invoke(); return; }
        Vector2 basePos = rt != null ? rt.anchoredPosition : Vector2.zero;
        for (int i = _tw.Count - 1; i >= 0; i--)
            if (_tw[i].cg == cg) { if (_tw[i].rt != null) basePos = _tw[i].basePos; _tw.RemoveAt(i); }   // replace, keep the true rest position
        var t = new Tw { cg = cg, rt = rt, basePos = basePos, off0 = off0, off1 = off1, a0 = a0, a1 = a1, s0 = s0, s1 = s1, t0 = Time.unscaledTime, dur = dur, easeIn = easeIn, done = done };
        if (Opts.ReduceMotion || !isActiveAndEnabled || dur <= 0f) { Apply(t, 1f); done?.Invoke(); return; }
        _tw.Add(t); Apply(t, 0f);
    }

    static void Apply(Tw t, float a)
    {
        float e = t.easeIn ? a * a : 1f - (1f - a) * (1f - a) * (1f - a);
        if (t.cg != null) t.cg.alpha = Mathf.LerpUnclamped(t.a0, t.a1, e);
        if (t.rt != null)
        {
            t.rt.anchoredPosition = t.basePos + Vector2.LerpUnclamped(t.off0, t.off1, e);
            float s = Mathf.LerpUnclamped(t.s0, t.s1, e); t.rt.localScale = new Vector3(s, s, 1f);
        }
    }

    void FxTick()
    {
        if (_tw.Count == 0) return;
        float now = Time.unscaledTime;
        for (int i = _tw.Count - 1; i >= 0; i--)
        {
            if (i >= _tw.Count) continue;   // a callback may have removed others
            var t = _tw[i];
            if (t.cg == null) { _tw.RemoveAt(i); continue; }
            float a = Mathf.Clamp01((now - t.t0) / t.dur);
            Apply(t, a);
            if (a >= 1f) { _tw.Remove(t); t.done?.Invoke(); }
        }
    }

    /// finish every running transition right now (callbacks included)
    void FxFlush()
    {
        while (_tw.Count > 0)
        {
            var t = _tw[_tw.Count - 1]; _tw.RemoveAt(_tw.Count - 1);
            if (t.cg != null) Apply(t, 1f);
            t.done?.Invoke();
        }
    }

    internal static CanvasGroup Cg(GameObject g) { var c = g.GetComponent<CanvasGroup>(); return c != null ? c : g.AddComponent<CanvasGroup>(); }
}
