using System.Collections.Generic;
using UnityEngine;

/// Game audio: one-shot SFX by name (Resources/Audio/<name>) + a looping music track.
/// Settings in PlayerPrefs: "sfx_on", "music_on" (1 by default).
public class Sfx : MonoBehaviour
{
    static Sfx _i;
    AudioSource _one, _ui, _music, _loop;
    // countdown / fanfare / UI: own source, never pitch-jittered (a shared pitch re-tuned the fanfare)
    static readonly HashSet<string> UI = new HashSet<string> { "beep", "go", "finish", "click", "checkpoint" };
    readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, float> _last = new Dictionary<string, float>();

    public static bool SfxOn { get => PlayerPrefs.GetInt("sfx_on", 1) == 1; set { PlayerPrefs.SetInt("sfx_on", value ? 1 : 0); PlayerPrefs.Save(); } }
    public static bool MusicOn { get => PlayerPrefs.GetInt("music_on", 1) == 1; set { PlayerPrefs.SetInt("music_on", value ? 1 : 0); PlayerPrefs.Save(); I?.ApplyMusic(); } }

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
        _music = gameObject.AddComponent<AudioSource>(); _music.playOnAwake = false; _music.loop = true; _music.volume = 0.45f;
        _music.clip = Resources.Load<AudioClip>("Audio/music");
        ApplyMusic();
    }

    void ApplyMusic()
    {
        if (_music == null || _music.clip == null) return;
        if (MusicOn && !_music.isPlaying) _music.Play();
        if (!MusicOn && _music.isPlaying) _music.Stop();
    }

    AudioClip Clip(string n)
    {
        if (!_clips.TryGetValue(n, out var c)) { c = Resources.Load<AudioClip>("Audio/" + n); _clips[n] = c; }
        return c;
    }

    /// Play a one-shot. minGap stops machine-gun repeats of the same sound.
    public static void Play(string name, float vol = 1f, float minGap = 0.04f, float pitchJitter = 0.05f)
    {
        if (_i == null || !SfxOn) return;
        float now = Time.unscaledTime;
        if (_i._last.TryGetValue(name, out var l) && now - l < minGap) return;
        _i._last[name] = now;
        var c = _i.Clip(name); if (c == null) return;
        if (UI.Contains(name)) { _i._ui.PlayOneShot(c, vol * 0.8f); return; }
        _i._one.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        _i._one.PlayOneShot(c, vol * 0.8f);
    }

    /// Hold a looping ambience (wind, zipline) while `on` is true this frame; fades out by itself.
    public static void Hold(string name, float vol = 0.5f)
    {
        if (_i == null || !SfxOn) return;
        var c = _i.Clip(name); if (c == null) return;
        if (_i._loop.clip != c) { _i._loop.clip = c; _i._loop.Play(); }
        if (!_i._loop.isPlaying) _i._loop.Play();
        _i._holdVol = vol; _i._holdT = 0.12f;
    }
    float _holdVol, _holdT;
    bool _unlocked;
    void Update()
    {
        // browsers keep audio locked until the first tap/click/key: restart the music on that gesture
        if (!_unlocked)
        {
            bool g = (UnityEngine.InputSystem.Pointer.current != null && UnityEngine.InputSystem.Pointer.current.press.wasPressedThisFrame)
                  || (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.anyKey.wasPressedThisFrame)
                  || (UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
            if (g) { _unlocked = true; if (MusicOn && _music != null && _music.clip != null) { _music.Stop(); _music.Play(); } }
        }
        _holdT -= Time.unscaledDeltaTime;
        float target = _holdT > 0 ? _holdVol : 0f;
        _loop.volume = Mathf.MoveTowards(_loop.volume, target, Time.unscaledDeltaTime * 3f);
        if (_loop.volume <= 0.001f && _loop.isPlaying && _holdT <= 0) _loop.Stop();
        // duck the music a bit during the race countdown/finish fanfares would go here
    }
}
