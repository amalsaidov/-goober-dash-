using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// U43 colour-blind filter + U44 high contrast (Accessibility tab).
///
/// Colour blind: Off / Protan / Deutan / Tritan with a strength 25–100 %. A daltonisation matrix
///   M = I + k · Shift · (I − Sim)   (Sim = Machado 2009 dichromat simulation, Shift moves the lost contrast into the
/// channels the player still sees) is fed into a URP Channel Mixer on a global Volume, so the whole world — race and the
/// settings preview camera — is corrected in the colour-grading LUT. Post-processing is switched on for the cameras only
/// while a filter is active (zero cost when Off). Screen-space UI is not post-processed, so HUD colours that carry
/// meaning (place chip red / green, qualify chip) go through Ui().
///
/// High contrast: hazards get a light silhouette outline drawn behind them (HcOutline, Hidden/SakuraSilhouette),
/// background layers dim to 60 % (CameraBackdrop reads BgMul), racer name tags get a dark plate (PlayerNameTag).
public class AccessFx : MonoBehaviour
{
    public static int Mode;                 // 0 off, 1 protan, 2 deutan, 3 tritan
    public static float Strength = 1f;      // 0..1
    public static bool HighContrast;
    public static float BgMul => (HighContrast ? 0.6f : 1f) * Opts.DimMul;   // S1: «dim background» 40..100 %
    public static readonly float[] Strengths = { 0.25f, 0.5f, 0.75f, 1f };
    public const float OUTLINE = 0.075f;    // world units ≈ 2 px at 1080p
    public static readonly Color OutlineCol = new Color(1f, 0.97f, 0.88f, 0.95f);

    static AccessFx _i;
    static Volume _vol; static ChannelMixer _mix;
    static ColorAdjustments _adj; static Bloom _bloom; static bool _gradeOn;
    static bool PostOn => Mode != 0 || _gradeOn;

    /// S1: picture style / brightness / saturation / contrast / bloom (Graphics tab) — same global volume.
    public static void Grade(int style, float bright, float sat, float con, bool bloom)
    {
        Ensure();
        Opts.StyleParams(style, out float ss, out float sc, out float sb, out Color tint);
        float b = bright * sb, s = sat * ss, c = con * sc;
        _adj.postExposure.value = Mathf.Log(Mathf.Max(0.05f, b), 2f);
        _adj.saturation.value = Mathf.Clamp((s - 1f) * 100f, -100f, 100f);
        _adj.contrast.value = Mathf.Clamp((c - 1f) * 100f, -100f, 100f);
        _adj.colorFilter.value = tint;
        _adj.active = Mathf.Abs(b - 1f) > 0.001f || Mathf.Abs(s - 1f) > 0.001f || Mathf.Abs(c - 1f) > 0.001f || tint != Color.white;
        _bloom.active = bloom;
        _gradeOn = _adj.active || bloom;
        _vol.enabled = PostOn;
        SyncCameras();
    }
    static Matrix4x4 _m = Matrix4x4.identity;
    /// Current colour-correction matrix (identity when Off) — the settings preview grades its still frame with it.
    public static Matrix4x4 Matrix => _m;
    static readonly List<GameObject> _haz = new List<GameObject>();
    static Material _sil;
    float _camT;

    // Machado et al. 2009, severity 1.0 (linear RGB)
    static readonly float[][] SIM = {
        null,
        new[] { 0.152286f, 1.052583f, -0.204868f,  0.114503f, 0.786281f, 0.099216f,  -0.003882f, -0.048116f, 1.051998f },
        new[] { 0.367322f, 0.860646f, -0.227968f,  0.280085f, 0.672501f, 0.047413f,  -0.011820f, 0.042940f, 0.968881f },
        new[] { 1.255528f, -0.076749f, -0.178779f, -0.078411f, 0.930809f, 0.147602f,  0.004733f, 0.691367f, 0.303900f },
    };
    static readonly float[] SHIFT_RG = { 0, 0, 0,  0.7f, 1, 0,  0.7f, 0, 1 };
    static readonly float[] SHIFT_BY = { 1, 0, 0.7f,  0, 1, 0.7f,  0, 0, 0 };

    /// Called by GameSettings.Apply (and SettingsPreview reads the statics).
    public static void Apply(int mode, int strengthIdx, bool hc)
    {
        // review aid: ?cb=1..3 / ?hc=1 force the modes without touching saved settings
        string url = Application.absoluteURL ?? "";
        int ui = url.IndexOf("cb=");
        if (ui >= 0 && ui + 3 < url.Length && char.IsDigit(url[ui + 3])) mode = url[ui + 3] - '0';
        if (url.Contains("hc=1")) hc = true;

        Mode = Mathf.Clamp(mode, 0, 3);
        Strength = Strengths[Mathf.Clamp(strengthIdx, 0, Strengths.Length - 1)];
        Ensure();
        BuildMatrix();
        if (_mix != null)
        {
            _mix.redOutRedIn.value = _m.m00 * 100f; _mix.redOutGreenIn.value = _m.m01 * 100f; _mix.redOutBlueIn.value = _m.m02 * 100f;
            _mix.greenOutRedIn.value = _m.m10 * 100f; _mix.greenOutGreenIn.value = _m.m11 * 100f; _mix.greenOutBlueIn.value = _m.m12 * 100f;
            _mix.blueOutRedIn.value = _m.m20 * 100f; _mix.blueOutGreenIn.value = _m.m21 * 100f; _mix.blueOutBlueIn.value = _m.m22 * 100f;
            _mix.active = Mode != 0;
            _vol.enabled = PostOn;
        }
        SyncCameras();

        bool hcChanged = hc != HighContrast;
        HighContrast = hc;
        if (hcChanged || hc) RefreshOutlines();
    }

    static void Ensure()
    {
        if (_i != null) return;
        var go = new GameObject("AccessFx");
        DontDestroyOnLoad(go);
        _i = go.AddComponent<AccessFx>();
        _vol = go.AddComponent<Volume>();
        _vol.isGlobal = true; _vol.priority = 100f; _vol.weight = 1f;
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        _mix = prof.Add<ChannelMixer>(true);
        _adj = prof.Add<ColorAdjustments>(true); _adj.active = false;
        _bloom = prof.Add<Bloom>(true); _bloom.active = false;
        _bloom.threshold.value = 0.82f; _bloom.intensity.value = 0.7f; _bloom.scatter.value = 0.6f;
        _vol.sharedProfile = prof;
        _vol.enabled = false;
    }

    static void BuildMatrix()
    {
        _m = Matrix4x4.identity;
        if (Mode == 0) return;
        var s = SIM[Mode]; var sh = Mode == 3 ? SHIFT_BY : SHIFT_RG;
        // E = I − Sim ; M = I + k · Shift · E
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
            {
                float v = 0f;
                for (int j = 0; j < 3; j++) v += sh[r * 3 + j] * ((j == c ? 1f : 0f) - s[j * 3 + c]);
                _m[r, c] = (r == c ? 1f : 0f) + Strength * v;
            }
    }

    /// Same correction for meaningful UI colours (screen-space canvases skip post-processing).
    public static Color Ui(Color c)
    {
        if (Mode == 0) return c;
        Vector3 v = new Vector3(c.r, c.g, c.b);
        return new Color(Mathf.Clamp01(_m.m00 * v.x + _m.m01 * v.y + _m.m02 * v.z),
                         Mathf.Clamp01(_m.m10 * v.x + _m.m11 * v.y + _m.m12 * v.z),
                         Mathf.Clamp01(_m.m20 * v.x + _m.m21 * v.y + _m.m22 * v.z), c.a);
    }

    static void SyncCameras()
    {
        bool on = PostOn;
        foreach (var cam in Camera.allCameras)
        {
            if (cam == null) continue;
            var d = cam.GetUniversalAdditionalCameraData();
            if (d != null && d.renderPostProcessing != on) d.renderPostProcessing = on;
        }
    }

    void LateUpdate()
    {
        // cameras come and go (settings preview, capture cams) — re-check twice a second, only while a filter is on
        if (!PostOn && !_wasOn) return;
        _wasOn = PostOn;
        if (Time.unscaledTime - _camT < 0.5f) return;
        _camT = Time.unscaledTime;
        SyncCameras();
    }
    bool _wasOn;

    // ── high contrast outlines ─────────────────────────────────────────────
    /// Register a hazard root (spikes, saws, presses, pistons, saw arms / rails). Outlined whenever high contrast is on.
    public static void Hazard(GameObject go)
    {
        if (go == null) return;
        if (_haz.Count > 400) _haz.RemoveAll(g => g == null);
        _haz.Add(go);
        if (HighContrast) Outline(go, true);
    }

    static void RefreshOutlines()
    {
        _haz.RemoveAll(g => g == null);
        foreach (var g in _haz) Outline(g, HighContrast);
    }

    static readonly List<SpriteRenderer> _tmp = new List<SpriteRenderer>();
    static void Outline(GameObject root, bool on)
    {
        root.GetComponentsInChildren(true, _tmp);
        foreach (var sr in _tmp)
        {
            if (sr == null || sr.GetComponent<HcOutline>() != null) continue;   // that one IS an outline
            var ex = sr.transform.Find("hcOutline");
            if (ex != null) { ex.gameObject.SetActive(on); continue; }
            if (!on || sr.sprite == null || sr.color.a < 0.05f) continue;
            if (_sil == null)
            {
                var sh = Shader.Find("Hidden/SakuraSilhouette");
                if (sh == null) return;
                _sil = new Material(sh) { name = "HcOutline" };
            }
            var go = new GameObject("hcOutline");
            go.transform.SetParent(sr.transform, false);
            var o = go.AddComponent<SpriteRenderer>();
            o.sharedMaterial = _sil; o.color = OutlineCol;
            o.sortingLayerID = sr.sortingLayerID; o.sortingOrder = sr.sortingOrder - 1;
            go.AddComponent<HcOutline>().Init(sr, o);
        }
        _tmp.Clear();
    }

    /// Follows its source sprite each frame (sprite swaps, flips, tiled size, enable state), grown by OUTLINE on every side.
    public class HcOutline : MonoBehaviour
    {
        SpriteRenderer _src, _me;
        public void Init(SpriteRenderer src, SpriteRenderer me) { _src = src; _me = me; LateUpdate(); }
        void LateUpdate()
        {
            if (_src == null) { Destroy(gameObject); return; }
            bool on = _src.enabled && _src.sprite != null && _src.color.a > 0.05f;
            if (_me.enabled != on) _me.enabled = on;
            if (!on) return;
            if (_me.sprite != _src.sprite) _me.sprite = _src.sprite;
            _me.flipX = _src.flipX; _me.flipY = _src.flipY;
            Vector3 ls = _src.transform.lossyScale;
            float sx = Mathf.Max(1e-4f, Mathf.Abs(ls.x)), sy = Mathf.Max(1e-4f, Mathf.Abs(ls.y));
            if (_src.drawMode != SpriteDrawMode.Simple)
            {
                if (_me.drawMode != _src.drawMode) { _me.drawMode = _src.drawMode; _me.tileMode = _src.tileMode; }
                _me.size = _src.size + new Vector2(2f * OUTLINE / sx, 2f * OUTLINE / sy);
                transform.localScale = Vector3.one; transform.localPosition = new Vector3(0f, 0f, 0.001f);
            }
            else
            {
                var b = _src.sprite.bounds;   // local, unflipped
                float kx = 1f + 2f * OUTLINE / Mathf.Max(1e-3f, b.size.x * sx), ky = 1f + 2f * OUTLINE / Mathf.Max(1e-3f, b.size.y * sy);
                Vector3 c = b.center; if (_src.flipX) c.x = -c.x; if (_src.flipY) c.y = -c.y;
                transform.localScale = new Vector3(kx, ky, 1f);
                transform.localPosition = new Vector3(c.x * (1f - kx), c.y * (1f - ky), 0.001f);
            }
        }
    }
}
