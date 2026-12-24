using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// S1 Settings 2.0 (Kris 09:58) — store for the new options (PlayerPrefs "O_<key>" = option index).
/// Each key has a default and a count; Set() saves and applies at once. Graphics + Sound live here; the older
/// options stay in GameSettings (quality level, petals, colour blind …) and are driven from here where they overlap.
public static class Opts
{
    struct Def { public int def, n; public Def(int d, int c) { def = d; n = c; } }
    static readonly Dictionary<string, Def> D = new Dictionary<string, Def>
    {
        // ── graphics ──
        { "g_preset", new Def(3, 5) },   // Auto / Low / Medium / High / Ultra
        { "g_fps",    new Def(2, 3) },   // 30 / 60 / no limit
        { "g_res",    new Def(5, 6) },   // 50..100 % step 10
        { "g_style",  new Def(0, 4) },   // Classic / Vivid / Soft / Cinema
        { "g_bright", new Def(5, 11) },  // 50..150 %
        { "g_sat",    new Def(10, 16) }, // 0..150 %
        { "g_con",    new Def(5, 11) },  // 50..150 %
        { "g_shadow", new Def(1, 2) },
        { "g_aa",     new Def(0, 2) },
        { "g_par",    new Def(2, 3) },   // Off / Simple / Full
        { "g_bloom",  new Def(0, 2) },
        { "g_shake",  new Def(4, 5) },   // 0..100 % step 25
        { "g_fpsshow",new Def(0, 2) },
        // ── sound (0..100 % step 10) ──
        { "s_master", new Def(10, 11) },
        { "s_music",  new Def(7, 11) },
        { "s_sfx",    new Def(10, 11) },
        { "s_ui",     new Def(10, 11) },
        { "s_voice",  new Def(10, 11) },
        { "s_bg",     new Def(0, 2) },
        { "s_count",  new Def(1, 2) },
        { "s_mute",   new Def(0, 2) },
        { "s_pulse",  new Def(1, 2) },   // U73: pulse lanterns / HUD on the beat
        { "s_metro",  new Def(0, 2) },   // U73: metronome click in races (for muted play)
        // ── game (S1 part 2) ──
        { "g_tags",   new Def(0, 3) },   // name tags: All / Top 3 / Off
        { "g_bar",    new Def(0, 2) },   // race progress strip (off by default — Kris removed the old bar)
        { "g_feed",   new Def(1, 2) },   // finish feed
        { "g_timer",  new Def(1, 2) },   // round timer chip
        { "g_hints",  new Def(1, 2) },   // first-time trap hints
        { "g_cam",    new Def(1, 3) },   // camera: Closer / Normal / Farther
        { "g_after",  new Def(0, 2) },   // after the finish: Watch / Ghost (shares "spec_ghost" with the spectate tabs)
        { "g_confirm",new Def(1, 2) },   // confirm leaving a match
        // ── accessibility (S1 part 2) ──
        { "a_dim",    new Def(6, 7) },   // background brightness 40..100 % step 10
        { "a_motion", new Def(0, 2) },   // reduce motion
        { "a_ui",     new Def(1, 5) },   // interface scale 90..130 % step 10
        { "a_font",   new Def(0, 2) },   // large font
        { "a_subs",   new Def(0, 2) },   // sound captions
        // ── controls (S1 part 3) ──
        { "c_size",   new Def(3, 8) },   // touch button size 70..140 % step 10
        { "c_alpha",  new Def(6, 9) },   // touch button opacity 20..100 % step 10
        { "c_move",   new Def(0, 2) },   // movement: Arrows / Joystick
        { "c_dead",   new Def(2, 7) },   // joystick dead zone 0..30 % step 5
        { "c_left",   new Def(0, 2) },   // left-handed: mirror the button layout (never the hero)
        { "c_vib",    new Def(1, 3) },   // vibration: Off / Light / Strong
        { "c_buf",    new Def(1, 3) },   // jump buffer: Short / Normal / Long
        { "c_pips",   new Def(1, 2) },   // dash charge pips over the dash button
        { "c_auto",   new Def(0, 2) },   // auto-run in the lobby hub
    };

    static readonly Dictionary<string, int> _cache = new Dictionary<string, int>();

    public static int Count(string k) => D.TryGetValue(k, out var d) ? d.n : 2;

    public static int Get(string k)
    {
        if (k == "g_after") return PlayerPrefs.GetInt("spec_ghost", 0) == 1 ? 1 : 0;   // the spectate tabs also write it
        if (_cache.TryGetValue(k, out var v)) return v;
        if (!D.TryGetValue(k, out var d)) return 0;
        int def = d.def;
        // migrate the old settings the first time
        if (k == "g_preset") def = Mathf.Clamp(PlayerPrefs.GetInt("GS_quality", 2), 0, 3) + 1;
        if (k == "g_shake")  def = PlayerPrefs.GetInt("GS_camShake", 1) == 1 ? 4 : 0;
        if (k == "s_music" && PlayerPrefs.HasKey("music_vol")) def = new[] { 0, 4, 7, 10 }[Mathf.Clamp(PlayerPrefs.GetInt("music_vol"), 0, 3)];
        if (k == "c_alpha" && PlayerPrefs.HasKey("GS_btnOpacity")) def = new[] { 2, 6, 8 }[Mathf.Clamp(PlayerPrefs.GetInt("GS_btnOpacity"), 0, 2)];
        if (k == "s_sfx"   && PlayerPrefs.HasKey("sfx_vol"))   def = new[] { 0, 4, 7, 10 }[Mathf.Clamp(PlayerPrefs.GetInt("sfx_vol"), 0, 3)];
        v = Mathf.Clamp(PlayerPrefs.GetInt("O_" + k, def), 0, d.n - 1);
        _cache[k] = v;
        return v;
    }

    public static bool On(string k) => Get(k) == 1;
    /// 0..1 for the 0..100 % sliders
    public static float Pct(string k) => Get(k) / (float)Mathf.Max(1, Count(k) - 1);

    public static void Set(string k, int v, bool save = true)
    {
        v = Mathf.Clamp(v, 0, Count(k) - 1);
        _cache[k] = v;
        PlayerPrefs.SetInt("O_" + k, v);
        if (k == "g_after") PlayerPrefs.SetInt("spec_ghost", v);
        if (k == "g_preset") ApplyPreset(v);
        if (k == "g_shake" && GameSettings.Instance != null) { GameSettings.Instance.cameraShake = v > 0; GameSettings.Instance.Apply(); GameSettings.Instance.Save(); }
        if (save) PlayerPrefs.Save();
        Apply(k);
    }

    public static void ResetAll()
    {
        foreach (var kv in D) { PlayerPrefs.DeleteKey("O_" + kv.Key); _cache.Remove(kv.Key); }
        PlayerPrefs.DeleteKey("spec_ghost");
        PlayerPrefs.DeleteKey(LAT_KEY);
        PlayerPrefs.Save();
        ApplyAll();
    }

    /// U52: the current value of every option (for «Undo» after a reset)
    public static Dictionary<string, int> Snapshot()
    {
        var d = new Dictionary<string, int>();
        foreach (var kv in D) d[kv.Key] = Get(kv.Key);
        return d;
    }
    public static void Restore(Dictionary<string, int> snap)
    {
        if (snap == null) return;
        foreach (var kv in snap) { if (kv.Key == "g_after") PlayerPrefs.SetInt("spec_ghost", kv.Value); else SetRaw(kv.Key, kv.Value); }
        _cache.Remove("g_after");
        PlayerPrefs.Save();
        ApplyAll();
    }

    // ── presets: what Low … Ultra set (like the big mobile games: the preset fills the detailed options) ──
    //                         quality res(idx) shadow aa petals par bloom
    // Q1 (Kris: soapy picture): render scale no longer drops below 80 % — Low 80 %, Medium native
    static readonly int[,] PRE = { { 0, 3, 0, 0, 0, 1, 0 },     // Low:    80 %
                                   { 1, 5, 1, 0, 1, 2, 0 },     // Medium: 100 %
                                   { 2, 5, 1, 0, 1, 2, 0 },     // High:  100 %
                                   { 3, 5, 1, 1, 2, 2, 1 } };   // Ultra: 100 % + AA + bloom

    static void ApplyPreset(int p)
    {
        if (p == 0) { _autoT = 0f; _autoN = 0; _autoDone = false; EnsureRunner(); return; }   // Auto: measure first
        Fill(p - 1);
    }

    static void Fill(int row)
    {
        row = Mathf.Clamp(row, 0, 3);
        var gs = GameSettings.Instance;
        if (gs != null) { gs.qualityLevel = PRE[row, 0]; gs.petals = PRE[row, 4]; gs.Apply(); gs.Save(); }
        SetRaw("g_res", PRE[row, 1]); SetRaw("g_shadow", PRE[row, 2]); SetRaw("g_aa", PRE[row, 3]);
        SetRaw("g_par", PRE[row, 5]); SetRaw("g_bloom", PRE[row, 6]);
        PlayerPrefs.Save();
        ApplyAll();
    }
    static void SetRaw(string k, int v) { _cache[k] = v; PlayerPrefs.SetInt("O_" + k, v); }

    // ── apply ────────────────────────────────────────────────
    public static void ApplyAll()
    {
        foreach (var kv in D) Apply(kv.Key);
        EnsureRunner();   // also runs the UI scale / large font / progress strip passes
    }

    // read by the systems every frame / on spawn
    public static float ShakeMul => ReduceMotion ? 0f : Get("g_shake") * 0.25f;
    public static bool Shadows => On("g_shadow");
    public static int Parallax => ReduceMotion ? Mathf.Min(1, Get("g_par")) : Get("g_par");
    public static bool ReduceMotion => On("a_motion");
    /// camera size multiplier: Closer / Normal / Farther
    public static float CamMul => new[] { 0.86f, 1f, 1.15f }[Get("g_cam")];
    /// background brightness 0.4..1
    public static float DimMul => 0.4f + 0.1f * Get("a_dim");
    public static float UiScale { get { if (_urlUi < 0f) _urlUi = UrlUi(); return _urlUi > 0f ? _urlUi : 0.9f + 0.1f * Get("a_ui"); } }
    // ?uiscale=90|100|115|130 review aid for the U79 overflow screenshots (session only, not saved)
    static float _urlUi = -1f;
    static float UrlUi()
    {
        var u = Application.absoluteURL ?? ""; int i = u.IndexOf("uiscale=");
        if (i < 0) return 0f; int j = i + 8, v = 0;
        while (j < u.Length && char.IsDigit(u[j])) { v = v * 10 + (u[j] - '0'); j++; }
        return v >= 80 && v <= 140 ? v / 100f : 0f;
    }
    // controls
    public static float CtlSize => 0.7f + 0.1f * Get("c_size");
    public static float CtlAlpha => 0.2f + 0.1f * Get("c_alpha");
    public static bool Joystick => On("c_move");
    public static float DeadZone => 0.05f * Get("c_dead");
    public static bool LeftHanded => On("c_left");
    public static float JumpBufMul => new[] { 0.6f, 1f, 1.7f }[Get("c_buf")];
    public static bool AutoRun => On("c_auto");
    // U73: audio latency from the tap calibration (ms, + = sound reaches the ears later than the game clock)
    const string LAT_KEY = "beat_lat_ms";
    public static int LatencyMs { get => Mathf.Clamp(PlayerPrefs.GetInt(LAT_KEY, 0), -150, 400); set { PlayerPrefs.SetInt(LAT_KEY, Mathf.Clamp(value, -150, 400)); PlayerPrefs.Save(); } }
    public static bool BeatPulse => On("s_pulse");

    static readonly Dictionary<UniversalRenderPipelineAsset, float> _baseScale = new Dictionary<UniversalRenderPipelineAsset, float>();

    static void Apply(string k)
    {
        switch (k)
        {
            case "g_fps":
                Application.targetFrameRate = new[] { 30, 60, -1 }[Get("g_fps")];
                break;
            case "g_res":
            case "g_aa":
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a)
                {
                    if (!_baseScale.ContainsKey(a)) _baseScale[a] = a.renderScale;
                    a.renderScale = Mathf.Clamp(0.5f + 0.1f * Get("g_res"), 0.5f, 1f);
                    a.msaaSampleCount = On("g_aa") ? 4 : 1;
                }
                break;
            case "g_style": case "g_bright": case "g_sat": case "g_con": case "g_bloom":
                AccessFx.Grade(Get("g_style"), 0.5f + 0.1f * Get("g_bright"), 0.1f * Get("g_sat"), 0.5f + 0.1f * Get("g_con"), On("g_bloom"));
                break;
            case "g_fpsshow":
                FpsCounter.Show(On("g_fpsshow"));
                break;
            case "s_master": case "s_mute":
                AudioListener.volume = On("s_mute") ? 0f : Pct("s_master");
                break;
            case "s_music":
                Sfx.RefreshMusic();
                break;
            case "a_motion":
                var pet = Object.FindAnyObjectByType<SakuraPetals>();
                if (pet != null && GameSettings.Instance != null) pet.SetLevel(GameSettings.Instance.petals);
                break;
            case "c_size": case "c_alpha": case "c_move": case "c_left": case "c_pips":
                TouchControlsOverlay.Instance?.ApplyOptions();
                break;
            case "c_vib":
                Haptics.Buzz(1);   // feel the new strength right away
                break;
            case "a_ui": case "a_font": case "a_subs": case "g_bar":
                EnsureRunner();
                if (_run != null) _run.Kick();
                break;
        }
    }

    // ── picture style → colour adjustments (also used by the settings preview) ──
    /// returns (saturation mul, contrast mul, brightness mul, tint)
    public static void StyleParams(int style, out float sat, out float con, out float bri, out Color tint)
    {
        sat = 1f; con = 1f; bri = 1f; tint = Color.white;
        switch (style)
        {
            case 1: sat = 1.28f; con = 1.10f; bri = 1.03f; break;                                   // Vivid
            case 2: sat = 0.86f; con = 0.86f; bri = 1.05f; tint = new Color(1f, 0.97f, 0.95f); break; // Soft
            case 3: sat = 0.88f; con = 1.16f; bri = 0.95f; tint = new Color(1.04f, 0.98f, 0.90f); break; // Cinema (warm)
        }
    }

    // ── Auto quality: average FPS over 3 s of play, then fill Low / Medium / High ──
    static float _autoT; static int _autoN; static bool _autoDone;
    static OptsRunner _run;
    static void EnsureRunner()
    {
        if (_run != null) return;
        var go = new GameObject("OptsRunner"); Object.DontDestroyOnLoad(go);
        _run = go.AddComponent<OptsRunner>();
    }
    internal static void Tick()
    {
        if (_autoDone || Get("g_preset") != 0) return;
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f || dt > 0.5f) return;      // skip hitches while loading
        _autoT += dt; _autoN++;
        if (_autoT < 3f) return;
        float fps = _autoN / _autoT;
        _autoDone = true;
        int row = fps < 40f ? 0 : (fps < 54f ? 1 : 2);
        Debug.Log($"[Opts] auto quality: {fps:0} fps -> {(row == 0 ? "Low" : row == 1 ? "Medium" : "High")}");
        Fill(row);
        SettingButton.RefreshAll();
    }
}

public class OptsRunner : MonoBehaviour
{
    float _scan;
    public void Kick() => _scan = 0f;
    void Update()
    {
        Opts.Tick();
        TrapHints.Tick();
        if ((_scan -= Time.unscaledDeltaTime) > 0f) return;
        _scan = BigFont.Active ? 0.2f : 1f;   // U49: newly opened panels pick up the menu text size quickly
        UiScaler.Pass();
        BigFont.Pass();
        OptProgress.Pass();
    }
}

/// "Show FPS" — a small counter in the top-right corner (own overlay canvas, updated twice a second).
/// OPT4: it is now a perf HUD (Settings › Show FPS or ?perf=1): fps · frame ms p50/p95/max over the last 2 s ·
/// draw calls / SetPass · GC alloc per frame (n/a where the player doesn't report it) · WASM heap · DPR · canvas ·
/// renderScale · textures astc/dxt · preset. With ?perf=1 the line is also logged as [Perf] every 10 s (copy it from the ?debug=1 panel).
public class FpsCounter : MonoBehaviour
{
    static FpsCounter _i;
    UnityEngine.UI.Text _t; float _acc; int _n; float _logT;
    const int N = 240; readonly float[] _ms = new float[N]; readonly float[] _sorted = new float[N]; int _w, _cnt;
    Unity.Profiling.ProfilerRecorder _dc, _sp, _gc;
    string _line = "";
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern string SD_PerfJs();
#endif
    static int _url = -1;
    public static bool UrlPerf { get { if (_url < 0) _url = (Application.absoluteURL ?? "").Contains("perf=1") ? 1 : 0; return _url == 1; } }

    public static void Show(bool on)
    {
        on |= UrlPerf;
        if (!on) { if (_i != null) _i.gameObject.SetActive(false); return; }
        if (_i == null)
        {
            var go = new GameObject("FpsCounter", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            Object.DontDestroyOnLoad(go);
            var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 990;
            var cs = go.GetComponent<UnityEngine.UI.CanvasScaler>(); cs.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 1f;
            _i = go.AddComponent<FpsCounter>();
            var tg = new GameObject("T", typeof(RectTransform)); tg.transform.SetParent(go.transform, false);
            var t = tg.AddComponent<UnityEngine.UI.Text>(); t.font = UIKit.Font(); t.fontSize = 26; t.color = new Color(0.65f, 1f, 0.55f, 0.95f);
            t.alignment = TextAnchor.UpperRight; t.raycastTarget = false;   // never block the pause button under it
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var sh = tg.AddComponent<UnityEngine.UI.Outline>(); sh.effectColor = new Color(0, 0, 0, 0.8f);
            var rt = (RectTransform)tg.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(900, 68);
            _i._t = t;
        }
        _i.gameObject.SetActive(true);
    }

    void OnEnable()
    {
        _dc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
        _sp = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
        _gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
    }
    void OnDisable() { _dc.Dispose(); _sp.Dispose(); _gc.Dispose(); }

    static string Rec(Unity.Profiling.ProfilerRecorder r, bool bytes)
    {
        if (!r.Valid) return "n/a";
        long v = r.LastValue;
        if (!bytes) return v.ToString();
        return v < 1024 ? v + "B" : (v / 1024f).ToString("0.#") + "K";
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        _ms[_w] = dt * 1000f; _w = (_w + 1) % N; if (_cnt < N) _cnt++;
        _acc += dt; _n++;
        if (_acc < 0.5f) return;
        int fps = Mathf.RoundToInt(_n / _acc);
        _acc = 0f; _n = 0;
        // window = the last ~2 s of frames
        int win = Mathf.Clamp(fps * 2, 8, _cnt);
        for (int k = 0; k < win; k++) _sorted[k] = _ms[(_w - 1 - k + N) % N];
        System.Array.Sort(_sorted, 0, win);
        float p50 = _sorted[win / 2], p95 = _sorted[Mathf.Min(win - 1, (int)(win * 0.95f))], mx = _sorted[win - 1];
        string js = "";
#if UNITY_WEBGL && !UNITY_EDITOR
        try { js = SD_PerfJs(); } catch { js = ""; }
#endif
        string heap = "n/a", dpr = "-", tex = "-", cvs = Screen.width + "x" + Screen.height;
        var parts = js.Split('|');
        if (parts.Length >= 5) { heap = parts[0] + "MB"; dpr = parts[1]; tex = parts[2]; cvs = parts[3] + "x" + parts[4]; }
        float rs = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a ? a.renderScale : 1f;
        string[] pn = { "Auto", "Low", "Med", "High", "Ultra" };
        string preset = pn[Mathf.Clamp(Opts.Get("g_preset"), 0, 4)] + (Opts.Get("g_preset") == 0 ? "/" + QualitySettings.names[QualitySettings.GetQualityLevel()] : "");
        _line = $"{fps} FPS  {p50:0.0}/{p95:0.0}/{mx:0} ms  dc {Rec(_dc, false)} sp {Rec(_sp, false)} gc {Rec(_gc, true)}\n" +
                $"heap {heap}  dpr {dpr} {cvs}  rs {rs:0.##}  {tex}  {preset}";
        _t.text = _line;
        if ((_logT -= 0.5f) <= 0f) { _logT = 10f; if (UrlPerf) Debug.Log("[Perf] " + _line.Replace("\n", " | ")); }
        // keep out of the notch: right edge of the safe area, just under the top
        var sa = SafeArea.Rect; float k2 = 1080f / Mathf.Max(1, Screen.height);
        ((RectTransform)_t.transform).anchoredPosition = new Vector2(-(Screen.width - sa.xMax) * k2 - 14f, -(Screen.height - sa.yMax) * k2 - 6f);
    }
}
