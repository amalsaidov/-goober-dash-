using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

/// KRIS 12-29 19:5x — the game's music comes from the free asset library (~/goober-diag/assets_lib/music, licences in
/// Docs/ASSET_LICENSES.md, credits in Resources/credits.txt). The tracks are NOT in the first download: they sit in
/// StreamingAssets/music/<file>.mp3 (mono, 96 kbit) and are fetched when first wanted, decoded by the browser.
///   menus / lobby / hub / results  = 01 Hot Springs Town
///   races, ring, training          = 04 8-Bit Ninja
///   final round / super finals     = 08 Samurai Nights
///   podium                         = 10 Win Fanfare (jingle, the music ducks under it)
/// Two sources: a change of track fades 0.6 s out / in; the loop is ours (the next pass starts a moment before the end and the
/// two are crossfaded — 0.08 s on tracks cut as loops, 0.5 s on tracks with an ending), so encoder padding never clicks.
/// At most two decoded tracks are kept (a 2.5-min track is ~30 MB decoded).
/// ?music=NN (01..11) = that library track in every race and final (audition); ?music=0 = silence.
/// The new tracks have their own tempo, so the hazard beat grid is NOT locked to the music any more (BeatClock free-runs,
/// the procedural groove layer of MusicSections stays off) — Sfx.MusicGrid says so.
public class MusicBox : MonoBehaviour
{
    public static readonly string[] FILES =
    {
        null,
        "01_menu_hot_springs_town", "02_menu_shinrin_yoku", "03_menu_ishikari_lore", "04_race_8bit_ninja",
        "05_race_retro_samurai", "06_race_chipnese", "07_race_japanese_fight_loop", "08_final_samurai_nights",
        "09_final_boss_koto", "10_victory_win_fanfare", "11_victory_fanfare_short",
    };
    // loop crossfade per track, seconds (short = the file is cut as a loop)
    static readonly float[] XF = { 0f, 0.08f, 0.5f, 0.5f, 0.08f, 0.08f, 0.5f, 0.08f, 0.5f, 0.5f, 0f, 0f };
    public const int MENU = 1, RACE = 4, FINAL = 8, WIN = 10;
    const float FADE = 0.6f, BASE = 0.45f;   // 100 % music sits a notch under the effects (0.8)

    public static MusicBox I { get; private set; }
    /// the source that carries the current track (settings calibration mutes it; null before the first track)
    public static AudioSource Active => I != null ? I._s[I._a] : null;
    public static int Playing => I != null ? I._cur : 0;
    public static int Wanted => I != null ? I._want : 0;

    readonly AudioSource[] _s = new AudioSource[2];
    readonly float[] _k = new float[2];      // fade factor per source 0..1
    readonly int[] _id = new int[2];         // track on each source
    int _a;                                  // active source
    int _cur, _want; bool _gestured, _loopArm;
    AudioSource _jingle; float _duck = 1f, _duckUntil;
    readonly Dictionary<int, AudioClip> _clips = new Dictionary<int, AudioClip>();
    readonly HashSet<int> _loading = new HashSet<int>();
    readonly HashSet<int> _failed = new HashSet<int>();
    int _audition = -1; float _gameT = -99f, _pollT; bool _log;

    public static MusicBox Ensure(GameObject host)
    {
        if (I != null) return I;
        I = host.AddComponent<MusicBox>();
        return I;
    }

    void Awake()
    {
        for (int i = 0; i < 2; i++) { _s[i] = gameObject.AddComponent<AudioSource>(); _s[i].playOnAwake = false; _s[i].loop = false; _s[i].volume = 0f; }
        _jingle = gameObject.AddComponent<AudioSource>(); _jingle.playOnAwake = false; _jingle.loop = false;
        string url = Application.absoluteURL ?? "";
        int q = url.IndexOf("music=");
        if (q >= 0)
        {
            int j = q + 6, n = 0, d = 0;
            while (j < url.Length && char.IsDigit(url[j]) && d < 2) { n = n * 10 + (url[j] - '0'); j++; d++; }
            if (d > 0 && n < FILES.Length) _audition = n;
        }
        _log = url.Contains("musiclog=1") || _audition >= 0;
#if !UNITY_WEBGL || UNITY_EDITOR
        _gestured = true;
#endif
        Load(MENU);
    }

    static float Vol => BASE * Opts.Pct("s_music");
    public static void Refresh() { }   // volume is applied every frame

    /// the first tap / key (and every return to the tab): browsers only then let sound out
    public void Gesture()
    {
        _gestured = true;
        var s = _s[_a];
        if (_cur != 0 && s.clip != null && !s.isPlaying && Sfx.MusicOn && Time.unscaledTime - _playT > 1f) { s.Play(); _playT = Time.unscaledTime; }
    }

    /// podium: the win fanfare over a ducked track
    public static void Jingle(int id = WIN)
    {
        if (I == null || !Sfx.MusicOn || !I._gestured) return;
        I.StartCoroutine(I.JingleCo(id));
    }
    IEnumerator JingleCo(int id)
    {
        Load(id);
        float t = 0f;
        while (!Ready(id) && t < 3f && !_failed.Contains(id)) { t += Time.unscaledDeltaTime; yield return null; }
        if (!_clips.TryGetValue(id, out var c) || c == null) { Sfx.Play("finish"); yield break; }   // not there in time: the old fanfare
        _jingle.clip = c; _jingle.volume = Mathf.Min(1f, Vol * 1.5f); _jingle.Play();
        _duckUntil = Time.unscaledTime + Mathf.Min(c.length, 9f);
        if (_log) Debug.Log($"[Music] jingle {FILES[id]}");
    }

    int Pick()
    {
        if (!Sfx.MusicOn) return 0;
        var rm = RaceManager.Instance;
        bool game = rm != null && !RaceManager.InHub && !RaceManager.Gathering && (rm.IsRacing || RaceManager.PreStart) && !ResultsPanel.IsOpen;
        if (game) _gameT = Time.unscaledTime;
        // between two rounds of a show the race music stays (the cut screen is ~10 s); results / lobby → menu at once
        bool hold = rm != null && !ResultsPanel.IsOpen && !RaceManager.InHub && !RaceManager.Gathering && Time.unscaledTime - _gameT < 14f;
        if (!game && !hold) return _audition == 0 ? 0 : MENU;
        if (_audition >= 0) return _audition;
        bool final = rm.IsFinalRound || RaceManager.SurvivalOn || RaceManager.SawFinal || RaceManager.BeatFinal || RaceManager.KnockFinal
                  || RaceManager.CrownFinal || RaceManager.ClimbFinal || RaceManager.ChainFinal;
        return final && !RaceManager.Training ? FINAL : RACE;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if ((_pollT -= dt) <= 0f)
        {
            _pollT = 0.2f;
            int w = Pick();
            if (w != _want) { _want = w; if (_log) Debug.Log($"[Music] want {(w == 0 ? "none" : FILES[w])}"); if (w != 0) Load(w); }
        }
        // change of track: only once the new one is decoded (the old one keeps playing meanwhile)
        if (_log && (_diagT -= dt) <= 0f)
        {
            _diagT = 4f; var d = _s[_a];
            Debug.Log($"[Music] diag cur={(_cur == 0 ? "none" : FILES[_cur])} playing={d.isPlaying} t={(d.clip != null ? d.time : 0f):F1} len={(d.clip != null ? d.clip.length : -1f):F1} vol={d.volume:F2} clips={_clips.Count}");
        }
        if (_want != _cur && (_want == 0 || Ready(_want) || _failed.Contains(_want)))
        {
            if (_want != 0 && _clips.TryGetValue(_want, out var c) && c != null) Start(_want, c, 0f);
            else if (_want == 0) { _cur = 0; _id[_a] = 0; }
            else _cur = _want;   // failed to load: stop asking, keep what plays
            Evict();
        }
        // our own loop
        var s = _s[_a];
        if (_cur != 0 && _id[_a] == _cur && s.clip != null && s.isPlaying)
        {
            float xf = Mathf.Max(0.05f, XF[_cur]);
            if (!_loopArm && s.time < s.clip.length - xf - 0.2f) _loopArm = true;
            if (_loopArm && s.time >= s.clip.length - xf) Start(_cur, s.clip, xf);
        }
        else if (_cur != 0 && _id[_a] == _cur && s.clip != null && !s.isPlaying && _gestured && Sfx.MusicOn && !AudioListener.pause && _k[_a] > 0.99f
                 && Time.unscaledTime - _playT > 1f)
        { s.Play(); _playT = Time.unscaledTime; }   // ran off the end while the tab slept
        // fades + volume
        _duck = Mathf.MoveTowards(_duck, Time.unscaledTime < _duckUntil ? 0.25f : 1f, dt * 2.5f);
        for (int i = 0; i < 2; i++)
        {
            bool on = i == _a && _id[i] == _cur && _cur != 0;
            float rate = _fadeT[i] > 0f ? 1f / _fadeT[i] : 1f / FADE;
            _k[i] = Mathf.MoveTowards(_k[i], on ? 1f : 0f, dt * rate);
            // equal-power on the short loop joins, plain on the 0.6-s track change
            float g = _fadeT[i] > 0f && _fadeT[i] < 0.3f ? Mathf.Sin(_k[i] * Mathf.PI * 0.5f) : _k[i];
            _s[i].volume = Vol * g * _duck * _mute;
            if (!on && _k[i] <= 0f && _s[i].isPlaying) { _s[i].Stop(); _s[i].clip = null; _id[i] = 0; }
        }
    }
    readonly float[] _fadeT = new float[2];
    float _diagT, _playT = -9f;
    /// decoded and with a real length (the browser decodes asynchronously: the clip exists before its data does)
    bool Ready(int id) => _clips.TryGetValue(id, out var c) && c != null && c.loadState == AudioDataLoadState.Loaded && c.length > 0.5f;
    float _mute = 1f;
    /// settings latency calibration: silence the track while the click plays
    public static void Mute(bool on) { if (I != null) I._mute = on ? 0f : 1f; }

    void Start(int id, AudioClip c, float xf)
    {
        int b = 1 - _a;
        _fadeT[_a] = xf > 0f ? xf : FADE; _fadeT[b] = xf > 0f ? xf : FADE;
        _s[b].Stop(); _s[b].clip = c; _s[b].time = 0f; _id[b] = id; _k[b] = 0f;
        if (_cur == 0 || _id[_a] == 0) { _k[b] = 0f; _fadeT[b] = 0.25f; }
        if (_gestured && Sfx.MusicOn) { _s[b].Play(); _playT = Time.unscaledTime; }
        _a = b; _cur = id; _loopArm = false;
        if (_log && xf <= 0f) Debug.Log($"[Music] play {FILES[id]} len={c.length:F1}s");
        else if (_log) Debug.Log($"[Music] loop {FILES[id]}");
    }

    void Load(int id)
    {
        if (id <= 0 || id >= FILES.Length || _clips.ContainsKey(id) || _loading.Contains(id) || _failed.Contains(id)) return;
        _loading.Add(id); StartCoroutine(LoadCo(id));
    }
    IEnumerator LoadCo(int id)
    {
        string url = Application.streamingAssetsPath + "/music/" + FILES[id] + ".mp3";
#if !UNITY_WEBGL || UNITY_EDITOR
        if (!url.Contains("://")) url = "file://" + url;
#endif
        using (var req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG))
        {
            yield return req.SendWebRequest();
            AudioClip c = null;
            if (req.result == UnityWebRequest.Result.Success) { try { c = DownloadHandlerAudioClip.GetContent(req); } catch (System.Exception) { c = null; } }
            if (c == null) { _loading.Remove(id); _failed.Add(id); Debug.Log($"[Music] load failed {FILES[id]}"); yield break; }
            c.name = FILES[id];
            float w = 0f;
            while ((c.loadState != AudioDataLoadState.Loaded || c.length <= 0.5f) && w < 8f && c.loadState != AudioDataLoadState.Failed) { w += Time.unscaledDeltaTime; yield return null; }
            _loading.Remove(id);
            if (c.loadState != AudioDataLoadState.Loaded || c.length <= 0.5f) { _failed.Add(id); Debug.Log($"[Music] decode failed {FILES[id]} state={c.loadState}"); yield break; }
            _clips[id] = c;
            if (_log) Debug.Log($"[Music] loaded {FILES[id]}");
        }
    }

    /// keep the playing track, the wanted one and the one still fading out; drop the rest (decoded audio is big)
    void Evict()
    {
        if (_clips.Count <= 2) return;
        List<int> drop = null;
        foreach (var kv in _clips)
        {
            int id = kv.Key;
            if (id == _cur || id == _want || id == _id[0] || id == _id[1] || id == WIN || (_jingle.clip == kv.Value && _jingle.isPlaying)) continue;
            (drop ??= new List<int>()).Add(id);
        }
        if (drop == null) return;
        foreach (int id in drop) { var c = _clips[id]; _clips.Remove(id); if (c != null) Destroy(c); }
    }
}
