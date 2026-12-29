using UnityEngine;

/// UI 2.0 U67 — the global beat source. Runs first every frame and nudges Beat's tempo (±5 % max) so the hazard beat grid
/// (Beat.T / Beat.LEN) sits on the music track's beats: phase error = music beat position − hazard beat position, wrapped to
/// ±2 beats (bar-aligned), fed through a slow P-controller. The music clock is the AudioSource's own play head (WebAudio
/// time in WebGL), which only counts while the track really plays — a frozen head (audio still locked before the first tap,
/// music off, tab paused) = no lock, the fixed BPM free-runs. When nothing on the map is moving yet (menus, map loading)
/// the grid snaps straight onto the music instead of easing.
/// The music loops on whole bars (see Update), so its beat grid is continuous.
/// Also: Beat.OnBeat / OnDownbeat flags for this frame (U69 pulses), and a drift line in the log every 30 s.
[DefaultExecutionOrder(-900)]
public class BeatClock : MonoBehaviour
{
    public static BeatClock I { get; private set; }
    /// true during the frame in which a new beat / a new bar started
    public static bool OnBeat, OnDownbeat;
    /// last measured phase error in ms (+ = hazards behind the music); NaN when not locked
    public static float ErrMs = float.NaN;
    public static bool Locked { get; private set; }

    const float GAIN = 0.12f, MAXCORR = 0.05f;
    float _lastHead = -1f, _headStill, _nextLog = 30f, _maxAbs;
    int _lastBeat = int.MinValue, _metro = int.MinValue;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (I != null) return;
        var go = new GameObject("BeatClock"); DontDestroyOnLoad(go); I = go.AddComponent<BeatClock>();
    }

    void Update()
    {
        var src = Sfx.Music;
        bool playing = Sfx.MusicGrid && src != null && src.clip != null && src.isPlaying && src.clip.loadState == AudioDataLoadState.Loaded;   // OPT19: no length query before the data is in
        float head = playing ? src.time : -1f;
        if (playing && Mathf.Approximately(head, _lastHead)) _headStill += Time.unscaledDeltaTime; else _headStill = 0f;
        _lastHead = head;
        bool live = playing && _headStill < 0.3f && Time.timeScale > 0f;

        if (live)
        {
            // the track's own loop (27.39 s = 47.46 beats) lands half a beat off the grid → loop it on a whole number of bars
            // instead (downbeat → downbeat), so the music never skips a beat and the hazard grid never has to re-chase it
            float bl = 60f / Beat.BPM; int bars = Mathf.FloorToInt((src.clip.length - 0.05f - Beat.MUSIC_OFFSET) / (4f * bl));
            if (bars >= 2 && head >= Beat.MUSIC_OFFSET + bars * 4f * bl)
            { head -= bars * 4f * bl; src.time = head; _lastHead = head; }
            float musicBeats = (head - Opts.LatencyMs * 0.001f - Beat.MUSIC_OFFSET) * Beat.BPM / 60f;   // U73: what the ears hear now
            float hazBeats = Beat.T / Beat.LEN;
            float err = Mathf.Repeat(musicBeats - hazBeats + 2f, 4f) - 2f;   // beats, bar-aligned
            if (!AnythingMoving() && Mathf.Abs(err) > 0.05f)
            {   // nothing ticking on screen → jump the grid onto the music at once
                Beat.SetLock(1f); Beat.Shift(err * Beat.LEN);
                err = 0f;
            }
            Beat.SetLock(1f + Mathf.Clamp(err * GAIN, -MAXCORR, MAXCORR));
            ErrMs = err * 60000f / Beat.BPM;
            Locked = true;
            if (Time.unscaledTime > 5f && Mathf.Abs(ErrMs) > _maxAbs && AnythingMoving()) _maxAbs = Mathf.Abs(ErrMs);
        }
        else { Beat.SetLock(1f); ErrMs = float.NaN; Locked = false; }

        int bi = Beat.Index;
        OnBeat = bi != _lastBeat && _lastBeat != int.MinValue;
        OnDownbeat = OnBeat && (bi & 3) == 0;
        _lastBeat = bi;

        // U73 metronome: ticks on the hazard beat grid during a match, fired early by the calibrated latency so it lands on time
        if (Opts.On("s_metro") && Time.timeScale > 0f && (MatchLog.Live || AnythingMoving()) && !ResultsPanel.IsOpen)
        {
            int mi = Mathf.FloorToInt((Beat.T + Mathf.Max(0, Opts.LatencyMs) * 0.001f * Beat.K) / Beat.LEN);
            if (mi != _metro && _metro != int.MinValue) Sfx.Tick((mi & 3) == 0);
            _metro = mi;
        }
        else _metro = int.MinValue;

        if (Time.unscaledTime >= _nextLog)
        {
            _nextLog = Time.unscaledTime + 30f;
            Debug.Log(Locked ? $"[BeatClock] bpm={Beat.BPM} locked err={ErrMs:+0.0;-0.0}ms maxAbs={_maxAbs:F1}ms k={Beat.K:F4} t={Time.unscaledTime:F0}s"
                             : $"[BeatClock] bpm={Beat.BPM} free-run (no live music) k={Beat.K:F4} t={Time.unscaledTime:F0}s");
            _maxAbs = 0f;
        }
    }

    // ── U69: a soft pulse on every downbeat: map lantern glows brighten, the HUD place chip breathes (off with Reduce motion) ──
    struct G { public SpriteRenderer sr; public float a; }
    static readonly System.Collections.Generic.List<G> _glows = new System.Collections.Generic.List<G>();
    /// ZoneDressing: register a lantern glow sprite
    public static void PulseGlow(SpriteRenderer sr) { if (sr != null) _glows.Add(new G { sr = sr, a = sr.color.a }); }
    float _pulse;
    /// T57: scale factor for beat-locked hazards (saw blades) — 1.09 right on the downbeat (every beat in the drop), easing back
    /// to 1 within a quarter second; exactly 1 with Reduce motion / «Пульс в такт» off
    public static float Punch => I == null ? 1f : 1f + 0.09f * I._pulse * I._pulse;

    void LateUpdate()
    {
        bool calm = Opts.ReduceMotion || !Opts.BeatPulse;   // U73 «Пульс в такт» off
        if ((OnDownbeat || (OnBeat && MusicSections.Drop)) && !calm) _pulse = OnDownbeat ? 1f : 0.7f;   // U71: every beat in the drop
        else _pulse = Mathf.Max(0f, _pulse - Time.deltaTime * 4f);   // T57: this else had slipped into the comment → the pulse never decayed
        if (calm) _pulse = 0f;
        float k = _pulse * _pulse;
        for (int i = _glows.Count - 1; i >= 0; i--)
        {
            var g = _glows[i];
            if (g.sr == null) { _glows.RemoveAt(i); continue; }
            var c = g.sr.color; c.a = g.a * (1f + 0.6f * k); g.sr.color = c;
        }
        var ui = UIManager.Instance;
        if (ui != null && ui.positionText != null && !SpectateHud.Out)
        {
            var chip = ui.positionText.transform.parent;
            if (chip != null && chip.localScale.x > 0.5f) chip.localScale = Vector3.one * (1f + 0.05f * k);
        }
    }

    static bool AnythingMoving() =>
        MovingHazard.All.Count > 0 || Pusher.All.Count > 0 || Windmill.All.Count > 0 || BarrierBoom.All.Count > 0;
}
