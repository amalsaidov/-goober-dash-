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
    };

    static readonly Dictionary<string, int> _cache = new Dictionary<string, int>();

    public static int Count(string k) => D.TryGetValue(k, out var d) ? d.n : 2;

    public static int Get(string k)
    {
        if (_cache.TryGetValue(k, out var v)) return v;
        if (!D.TryGetValue(k, out var d)) return 0;
        int def = d.def;
        // migrate the old settings the first time
        if (k == "g_preset") def = Mathf.Clamp(PlayerPrefs.GetInt("GS_quality", 2), 0, 3) + 1;
        if (k == "g_shake")  def = PlayerPrefs.GetInt("GS_camShake", 1) == 1 ? 4 : 0;
        if (k == "s_music" && PlayerPrefs.HasKey("music_vol")) def = new[] { 0, 4, 7, 10 }[Mathf.Clamp(PlayerPrefs.GetInt("music_vol"), 0, 3)];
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
        if (k == "g_preset") ApplyPreset(v);
        if (k == "g_shake" && GameSettings.Instance != null) { GameSettings.Instance.cameraShake = v > 0; GameSettings.Instance.Apply(); GameSettings.Instance.Save(); }
        if (save) PlayerPrefs.Save();
        Apply(k);
    }

    public static void ResetAll()
    {
        foreach (var kv in D) { PlayerPrefs.DeleteKey("O_" + kv.Key); _cache.Remove(kv.Key); }
        PlayerPrefs.Save();
        ApplyAll();
    }

    // ── presets: what Low … Ultra set (like the big mobile games: the preset fills the detailed options) ──
    //                         quality res(idx) shadow aa petals par bloom
    static readonly int[,] PRE = { { 0, 2, 0, 0, 0, 1, 0 },     // Low:    70 %
                                   { 1, 3, 1, 0, 1, 2, 0 },     // Medium: 80 %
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
        if (Get("g_preset") == 0 && !_autoDone) EnsureRunner();
    }

    // read by the systems every frame / on spawn
    public static float ShakeMul => Get("g_shake") * 0.25f;
    public static bool Shadows => On("g_shadow");
    public static int Parallax => Get("g_par");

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

public class OptsRunner : MonoBehaviour { void Update() => Opts.Tick(); }

/// "Show FPS" — a small counter in the top-right corner (own overlay canvas, updated twice a second).
public class FpsCounter : MonoBehaviour
{
    static FpsCounter _i;
    UnityEngine.UI.Text _t; float _acc; int _n;

    public static void Show(bool on)
    {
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
            var t = tg.AddComponent<UnityEngine.UI.Text>(); t.font = UIKit.Font(); t.fontSize = 26; t.color = new Color(0.65f, 1f, 0.55f, 0.9f);
            t.alignment = TextAnchor.UpperRight; t.raycastTarget = false;
            var sh = tg.AddComponent<UnityEngine.UI.Outline>(); sh.effectColor = new Color(0, 0, 0, 0.7f);
            var rt = (RectTransform)tg.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(200, 36);
            _i._t = t;
        }
        _i.gameObject.SetActive(true);
    }

    void Update()
    {
        _acc += Time.unscaledDeltaTime; _n++;
        if (_acc < 0.5f) return;
        _t.text = Mathf.RoundToInt(_n / _acc) + " FPS";
        _acc = 0f; _n = 0;
        // keep out of the notch: right edge of the safe area, just under the top
        var sa = Screen.safeArea; float k = 1080f / Mathf.Max(1, Screen.height);
        ((RectTransform)_t.transform).anchoredPosition = new Vector2(-(Screen.width - sa.xMax) * k - 14f, -(Screen.height - sa.yMax) * k - 6f);
    }
}
