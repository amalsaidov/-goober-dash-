using System.Collections.Generic;
using UnityEngine;

/// Game audio: one-shot SFX by name (Resources/Audio/<name>) + a looping music track.
/// Volumes: Opts s_* keys (Settings > Sound).
public class Sfx : MonoBehaviour
{
    static Sfx _i;
    AudioSource _one, _ui, _music, _loop;
    // countdown / fanfare / UI: own source, never pitch-jittered (a shared pitch re-tuned the fanfare)
    static readonly HashSet<string> UI = new HashSet<string> { "beep", "go", "finish", "click", "checkpoint" };
    readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, float> _last = new Dictionary<string, float>();

    // S1: volumes come from Opts (0..100 % in 10 % steps): s_music, s_sfx (gameplay), s_ui (buttons), s_voice
    // (countdown / GO / finish / checkpoint), master + mute via AudioListener.volume. Old "sfx_vol"/"music_vol" migrate in Opts.
    static readonly HashSet<string> UiSnd = new HashSet<string> { "click", "beep" };
    static readonly HashSet<string> Voice = new HashSet<string> { "go", "finish", "checkpoint" };
    public static bool SfxOn => Opts.Get("s_sfx") > 0 || Opts.Get("s_ui") > 0 || Opts.Get("s_voice") > 0;
    public static bool MusicOn => Opts.Get("s_music") > 0;
    static float GainFor(string n) => Opts.Pct(UiSnd.Contains(n) ? "s_ui" : (Voice.Contains(n) ? "s_voice" : "s_sfx"));
    const float MusicBase = 0.6f;   // 100 % = 0.6 (old HIGH)
    static float MusicVol => MusicBase * Opts.Pct("s_music");
    public static void RefreshMusic() => I?.ApplyMusic();
    /// U67: the music source (BeatClock locks the hazard beat grid onto it); null in headless runs
    public static AudioSource Music => _i != null ? _i._music : null;

    /// Countdown beeps + GO: announcement volume, can be switched off on its own (Settings > Sound).
    public static void Countdown(string name)
    {
        if (!Opts.On("s_count")) return;
        if (_i == null || !_i._gestured) return;
        var c = _i.Clip(name); if (c == null) return;
        _i._ui.PlayOneShot(c, 0.8f * Opts.Pct("s_voice"));
    }

    // ── U73 metronome / calibration click: short procedural wood-block tick (accent = higher, on the downbeat) ──
    static AudioClip _tickHi, _tickLo;
    static AudioClip MakeTick(string n, float hz)
    {
        int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100, len = rate * 45 / 1000;
        var d = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)rate, env = Mathf.Exp(-t * 90f) * Mathf.Min(1f, t * 4000f);
            d[i] = env * (0.75f * Mathf.Sin(2f * Mathf.PI * hz * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * hz * 2.01f * t));
        }
        var c = AudioClip.Create(n, len, 1, rate, false); c.SetData(d, 0); return c;
    }
    /// metronome tick on the UI source (UI volume), accent = bar downbeat
    public static void Tick(bool accent, float vol = 1f)
    {
        if (_i == null) return;
        if (_tickHi == null) { _tickHi = MakeTick("tick_hi", 1760f); _tickLo = MakeTick("tick_lo", 1180f); }
        _i._ui.PlayOneShot(accent ? _tickHi : _tickLo, 0.7f * vol * Mathf.Max(0.35f, Opts.Pct("s_ui")));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-batchmode") >= 0) return;   // headless tests: silent
        var go = new GameObject("Sfx"); DontDestroyOnLoad(go); _i = go.AddComponent<Sfx>();
    }
    static Sfx I => _i;

    void Awake()
    {
        _one = gameObject.AddComponent<AudioSource>(); _one.playOnAwake = false;
        _loop = gameObject.AddComponent<AudioSource>(); _loop.playOnAwake = false; _loop.loop = true; _loop.volume = 0f;
        _ui = gameObject.AddComponent<AudioSource>(); _ui.playOnAwake = false;
        _music = gameObject.AddComponent<AudioSource>(); _music.playOnAwake = false; _music.loop = true; _music.volume = MusicVol;
        _music.clip = Resources.Load<AudioClip>("Audio/music");
        // audit 2026-12-22: the scene had NO AudioListener → browsers/Unity may drop sound entirely
        if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
        // preload every effect now (first jump / countdown beep used to load on demand → late or silent)
        foreach (var c in Resources.LoadAll<AudioClip>("Audio"))
        {
            if (c == null || c == _music.clip) continue;
            _clips[c.name] = c; if (c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
        }
        ApplyMusic();
    }
    // app switched / phone locked: silence; on return the next tap re-unlocks audio (iOS suspends the AudioContext)
    // S1 "sound in background": when on, a desktop tab keeps playing while unfocused (phones still suspend audio)
    void OnApplicationFocus(bool f) { AudioListener.pause = !f && !Opts.On("s_bg"); if (f) _unlocked = false; }
    void OnApplicationPause(bool p) { AudioListener.pause = p && !Opts.On("s_bg"); if (!p) _unlocked = false; }

    void ApplyMusic()
    {
        if (_music == null || _music.clip == null) return;
        _music.volume = MusicVol;
        if (MusicOn && !_music.isPlaying && _gestured) _music.Play();   // B11: never before the first gesture (browser refuses → console spam)
        if (!MusicOn && _music.isPlaying) _music.Stop();
    }

    AudioClip Clip(string n)
    {
        if (!_clips.TryGetValue(n, out var c)) { c = Resources.Load<AudioClip>("Audio/" + n); _clips[n] = c; }
        return c;
    }

    /// Play a one-shot. minGap stops machine-gun repeats of the same sound.
    public static void Play(string name, float vol = 1f, float minGap = 0.04f, float pitchJitter = 0.05f)
        => PlayPitched(name, vol, 1f, minGap, pitchJitter);

    /// Same as Play, with a base pitch (A6 super-jump whoosh = the dash clip played higher).
    public static void PlayPitched(string name, float vol, float pitch, float minGap = 0.04f, float pitchJitter = 0.05f)
    {
        if (_i == null) return;
        Captions.Sound(name);   // S1 sound captions (also when muted)
        if (!_i._gestured) return;   // B11: the AudioContext is locked until the first tap/key — playing only spams warnings
        float g = GainFor(name); if (g <= 0f) return;
        float now = Time.unscaledTime;
        if (name == "click") minGap = Mathf.Max(minGap, 0.35f);   // U63: the press tick (ButtonFeel) covers the onClick click
        if (_i._last.TryGetValue(name, out var l) && now - l < minGap) return;
        _i._last[name] = now;
        var c = _i.Clip(name); if (c == null) return;
        if (UI.Contains(name)) { _i._ui.PlayOneShot(c, vol * 0.8f * g); return; }
        _i._one.pitch = pitch + Random.Range(-pitchJitter, pitchJitter);
        _i._one.PlayOneShot(c, vol * 0.8f * g);
    }

    /// Hold a looping ambience (wind, zipline) while `on` is true this frame; fades out by itself.
    public static void Hold(string name, float vol = 0.5f)
    {
        if (_i == null || Opts.Get("s_sfx") == 0 || !_i._gestured) return;
        var c = _i.Clip(name); if (c == null) return;
        if (_i._loop.clip != c) { _i._loop.clip = c; _i._loop.Play(); }
        if (!_i._loop.isPlaying) _i._loop.Play();
        _i._holdVol = vol * Opts.Pct("s_sfx"); _i._holdT = 0.12f;
    }
    float _holdVol, _holdT;
    bool _unlocked;
#if UNITY_WEBGL && !UNITY_EDITOR
    bool _gestured;   // B11: first user gesture ever seen (browsers unlock audio only then)
#else
    bool _gestured = true;
#endif
    void Update()
    {
        // browsers keep audio locked until the first tap/click/key: restart the music on that gesture
        if (!_unlocked)
        {
            bool g = (UnityEngine.InputSystem.Pointer.current != null && UnityEngine.InputSystem.Pointer.current.press.wasPressedThisFrame)
                  || (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.anyKey.wasPressedThisFrame)
                  || (UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
            if (g) { _unlocked = true; _gestured = true; if (MusicOn && _music != null && _music.clip != null) { _music.Stop(); _music.Play(); } }
        }
        _holdT -= Time.unscaledDeltaTime;
        float target = _holdT > 0 ? _holdVol : 0f;
        _loop.volume = Mathf.MoveTowards(_loop.volume, target, Time.unscaledDeltaTime * 3f);
        if (_loop.volume <= 0.001f && _loop.isPlaying && _holdT <= 0) _loop.Stop();
        // duck the music a bit during the race countdown/finish fanfares would go here
    }
}
