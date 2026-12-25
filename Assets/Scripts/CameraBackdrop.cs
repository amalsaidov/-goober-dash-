using System.Collections.Generic;
using UnityEngine;

/// Gameplay backdrop built from the modular kit (Resources/Backgrounds/Kit, F1 — Kris 17:52):
///   sky gradient + stars (camera-fixed) → one moon with a soft halo → slow drifting clouds →
///   tileable mountains (parallax) → fog band → hand-placed mid-row decor from the level data
///   (houses / trees / lanterns / torii / rocks; world-anchored, parallax by depth, dimmed).
/// Everything sits behind the track (sorting orders -80…-66). Cave / mine zones darken the whole stack.
/// The old screen-fixed painted town + cross-faded zone panels are gone. No per-frame allocations.
[DisallowMultipleComponent]
[DefaultExecutionOrder(1000)]   // after CameraFollow moved the camera → no jitter
public class CameraBackdrop : MonoBehaviour
{
    Camera _cam;
    SpriteRenderer _sr;          // legacy renderer (hidden); its colour is the map mood tint (CustomMapRace.ApplyTheme)
    Vector3 _origin; bool _hasOrigin;
    public float parallaxX = 0.03f, parallaxY = 0.10f;   // kept for old scenes (unused)

    const float PPU = 40f;                  // atlas pieces (half-res kit) → world units
    const float LIFT = 3f;                  // camera centre sits ~3 u above the runner's floor
    const float BLEND = 6f;                 // zone darkness fades in over this distance
    const int O_SKY = -80, O_MOON = -79, O_CLOUD = -78, O_MOUNT = -77, O_FOG = -76, O_DECOR = -75;

    static Dictionary<string, Sprite> _spr;
    static Sprite _sky, _moon, _fogSpr, _skirtSpr, _dawnSky, _dawnFog, _dawnHills, _sun;
    /// Level theme (set by CustomMapRace.ApplyTheme). "dawn" = warm sunrise sky, low pink sun, rose fog.
    public static string Theme = "";
    string _appliedTheme;
    bool Dawn => _appliedTheme == "dawn";

    SpriteRenderer _skyR, _moonR, _fogR;
    SpriteRenderer[] _clouds, _mount;
    static readonly string[] CLOUDS = { "clouds_0", "clouds_2", "clouds_3", "clouds_1", "clouds_4" };
    static readonly float[] CLOUD_U = { 0.05f, 0.32f, 0.55f, 0.78f, 0.95f };      // spread along the wrap band
    static readonly float[] CLOUD_Y = { 0.36f, 0.24f, 0.40f, 0.18f, 0.30f };      // fraction of half-height above centre
    static readonly float[] CLOUD_S = { 0.75f, 0.70f, 0.60f, 0.65f, 0.55f };
    static readonly float[] CLOUD_V = { 0.10f, 0.16f, 0.12f, 0.20f, 0.14f };      // drift u/s

    static CameraBackdrop _inst;
    void Awake()
    {
        if (_inst != null && _inst != this) { Destroy(gameObject); return; }
        _inst = this;
        _cam = Camera.main;
        _sr = GetComponent<SpriteRenderer>();
        if (_sr != null) _sr.enabled = false;
        transform.position = Vector3.zero; transform.localScale = Vector3.one;
        LoadKit();
        BuildLayers();
    }

    // ── assets ──────────────────────────────────────────────────────────
    static void LoadKit()
    {
        if (_spr != null && _spr.TryGetValue("mountains", out var probe) && probe != null && _sky != null) return;   // runtime sprites die on scene change
        _spr = new Dictionary<string, Sprite>();
        var tex = Resources.Load<Texture2D>("Backgrounds/Kit/bgkit_atlas");
        var js = Resources.Load<TextAsset>("Backgrounds/Kit/bgkit_atlas");
        if (tex != null && js != null)
        {
            tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp;
            foreach (var e in JsonUtility.FromJson<Manifest>(js.text).sprites)
            {
                // mountains: shave 1 px each side so bilinear doesn't bleed at the tile seam
                var r = e.name == "mountains" ? new Rect(e.x + 1, e.y, e.w - 2, e.h) : new Rect(e.x, e.y, e.w, e.h);
                _spr[e.name] = Sprite.Create(tex, r, new Vector2(0.5f, 0f), PPU, 0, SpriteMeshType.FullRect);
            }
        }
        var st = Resources.Load<Texture2D>("Backgrounds/Kit/bg_sky");
        if (st != null) { st.filterMode = FilterMode.Point; st.wrapMode = TextureWrapMode.Clamp; _sky = Sprite.Create(st, new Rect(0, 0, st.width, st.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); }
        var mt = Resources.Load<Texture2D>("Backgrounds/Kit/bg_moon");
        if (mt != null) { mt.filterMode = FilterMode.Bilinear; mt.wrapMode = TextureWrapMode.Clamp; _moon = Sprite.Create(mt, new Rect(0, 0, mt.width, mt.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); }
        // fog band: transparent top → misty violet → opaque night ground (covers below the mountains)
        var ft = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 64; y++)
        {
            float k = 1f - y / 63f;   // 0 top … 1 bottom
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.45f));
            var c = Color.Lerp(new Color(0.16f, 0.13f, 0.27f), new Color(0.05f, 0.045f, 0.10f), Mathf.Clamp01((k - 0.3f) / 0.7f));
            c.a = a; ft.SetPixel(0, y, c);
        }
        ft.Apply();
        _fogSpr = Sprite.Create(ft, new Rect(0, 0, 1, 64), new Vector2(0.5f, 1f), 64f, 0, SpriteMeshType.FullRect);   // 1 x 1 u, pivot top
        // decor skirt: mist pooling around each piece's base (hides floating bases under parallax)
        var kt = new Texture2D(8, 32) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 8; x++)
            {
                float v = y / 31f;                                  // 0 bottom … 1 top
                float a = v > 0.55f ? Mathf.SmoothStep(0.75f, 0f, (v - 0.55f) / 0.45f) : Mathf.Lerp(0.15f, 0.75f, v / 0.55f);
                float ex = Mathf.Abs(x - 3.5f) / 3.5f; a *= 1f - ex * ex * 0.85f;
                kt.SetPixel(x, y, new Color(0.10f, 0.085f, 0.19f, a));
            }
        kt.Apply();
        // P4 dawn: no stars, deep violet top → rose → warm peach horizon (screen-fixed like the night sky)
        var dt = new Texture2D(1, 128) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        // KRIS 09:27 concept 1: bright peach-gold morning (was violet dusk)
        Color dTop = new Color(0.97f, 0.66f, 0.68f), dMid = new Color(0.99f, 0.76f, 0.70f), dLow = new Color(1f, 0.85f, 0.66f), dHor = new Color(1f, 0.91f, 0.72f);
        for (int y = 0; y < 128; y++)
        {
            float v = y / 127f;   // 0 bottom … 1 top
            Color c = v > 0.55f ? Color.Lerp(dMid, dTop, (v - 0.55f) / 0.45f)
                    : v > 0.25f ? Color.Lerp(dLow, dMid, (v - 0.25f) / 0.30f)
                    : Color.Lerp(dHor, dLow, v / 0.25f);
            dt.SetPixel(0, y, c);
        }
        dt.Apply();
        _dawnSky = Sprite.Create(dt, new Rect(0, 0, 1, 128), new Vector2(0.5f, 0.5f), 128f, 0, SpriteMeshType.FullRect);   // 1 x 1 u
        // dawn fog: pinkish haze → dusky plum ground
        var df = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 64; y++)
        {
            float k = 1f - y / 63f;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.45f));
            var c = Color.Lerp(new Color(0.99f, 0.80f, 0.82f), new Color(0.93f, 0.63f, 0.72f), Mathf.Clamp01((k - 0.3f) / 0.7f));
            c.a = a * 0.92f; df.SetPixel(0, y, c);
        }
        df.Apply();
        _dawnFog = Sprite.Create(df, new Rect(0, 0, 1, 64), new Vector2(0.5f, 1f), 64f, 0, SpriteMeshType.FullRect);
        // dawn hills: pastel mountains + pagoda + sakura groves (gpt-image, chroma-keyed, mirrored → seamless tile)
        var ht = Resources.Load<Texture2D>("Backgrounds/Kit/bg_dawn_hills");
        if (ht != null) { ht.filterMode = FilterMode.Point; ht.wrapMode = TextureWrapMode.Clamp; _dawnHills = Sprite.Create(ht, new Rect(0, 0, ht.width, ht.height), new Vector2(0.5f, 0f), PPU, 0, SpriteMeshType.FullRect); }
        // dawn sun: plain pale-gold disc + soft round glow fading to 0 at the edge (the moon's craters / square halo read as night)
        var su = new Texture2D(128, 128) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                float r = Mathf.Sqrt((x - 63.5f) * (x - 63.5f) + (y - 63.5f) * (y - 63.5f));
                Color c;
                if (r < 26f) c = Color.Lerp(new Color(1f, 0.98f, 0.82f), new Color(1f, 0.93f, 0.66f), r / 26f);
                else if (r < 27.5f) c = new Color(1f, 0.95f, 0.75f, 1f - (r - 26f) / 1.5f * 0.6f);
                else { float k = Mathf.Clamp01(1f - (r - 27.5f) / 36f); c = new Color(1f, 0.92f, 0.70f, 0.35f * k * k); }
                su.SetPixel(x, y, c);
            }
        su.Apply();
        _sun = Sprite.Create(su, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        _skirtSpr = Sprite.Create(kt, new Rect(0, 0, 8, 32), new Vector2(0.5f, 0.5f), 8f, 0, SpriteMeshType.FullRect);   // 1 x 4 u
    }
    [System.Serializable] class Entry { public string name; public int x, y, w, h; }
    [System.Serializable] class Manifest { public Entry[] sprites; }

    SpriteRenderer MakeR(string name, Sprite s, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>(); r.sprite = s; r.sortingOrder = order;
        return r;
    }

    void BuildLayers()
    {
        if (_skyR != null) return;
        _skyR = MakeR("Sky", _sky, O_SKY);
        _moonR = MakeR("Moon", _moon, O_MOON);
        _clouds = new SpriteRenderer[CLOUDS.Length];
        for (int i = 0; i < CLOUDS.Length; i++) { _spr.TryGetValue(CLOUDS[i], out var s); _clouds[i] = MakeR("Cloud" + i, s, O_CLOUD); }
        _mount = new SpriteRenderer[4];
        _spr.TryGetValue("mountains", out var ms);
        for (int i = 0; i < _mount.Length; i++) _mount[i] = MakeR("Mountains" + i, ms, O_MOUNT);
        _fogR = MakeR("FogBand", _fogSpr, O_FOG);
        _lastDark = -1f; _appliedTheme = null;
    }

    // ── zones: caves / mines darken everything ──────────────────────────
    static float DarkOf(string theme)
    {
        switch (theme)
        {
            case "cave": case "mine": case "cellar": return 0.40f;
            case "grotto": return 0.55f;
            case "crimson": return 0.65f;
            case "ice": return 0.80f;
        }
        return 1f;
    }
    static float ZoneDarkAt(float px, float py)
    {
        var zones = RuntimeLevelBuilder.CurrentZones;
        float dark = 1f;
        if (zones == null) return dark;
        for (int i = 0; i < zones.Count; i++)
        {
            var z = zones[i];
            float zd = DarkOf(z.theme); if (zd >= 1f) continue;
            float dx = px < z.x0 ? z.x0 - px : px > z.x1 ? px - z.x1 : 0f;
            float dy = py < z.y0 ? z.y0 - py : py > z.y1 ? py - z.y1 : 0f;
            float k = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / BLEND);
            if (k <= 0f) continue;
            k = k * k * (3f - 2f * k);
            dark = Mathf.Min(dark, Mathf.Lerp(1f, zd, k));
        }
        return dark;
    }

    // ── decor (hand-placed per level) ───────────────────────────────────
    struct Deco { public Transform t, skirt; public float x, y, d; }
    readonly List<Deco> _decor = new List<Deco>();
    readonly List<GameObject> _pool = new List<GameObject>();
    List<DecorData> _decorSrc; bool _decorBuilt, _decorDawn; Color _tint = Color.white; float _decorBg = 1f;

    void SyncDecor()
    {
        var src = RuntimeLevelBuilder.CurrentDecor;
        Color tint = _sr != null ? _sr.color : Color.white;
        if (_decorBuilt && src == _decorSrc && tint == _tint && _decorBg == AccessFx.BgMul && _decorDawn == Dawn) return;
        _decorBuilt = true; _decorSrc = src; _tint = tint; _decorBg = AccessFx.BgMul; _decorDawn = Dawn;
        if (Dawn) src = null;   // night-painted kit pieces read as dark blots on the bright dawn sky (the dawn hills carry pagoda / torii)
        _decor.Clear();
        int used = 0;
        if (src != null)
            foreach (var dd in src)
            {
                if (dd == null || string.IsNullOrEmpty(dd.piece) || !_spr.TryGetValue(dd.piece, out var s) || s == null) continue;
                GameObject go;
                if (used < _pool.Count) go = _pool[used];
                else
                {
                    go = new GameObject("Decor");
                    go.transform.SetParent(transform, false);
                    go.AddComponent<SpriteRenderer>();
                    var sk = new GameObject("Skirt"); sk.transform.SetParent(go.transform, false);
                    sk.AddComponent<SpriteRenderer>().sprite = _skirtSpr;
                    _pool.Add(go);
                }
                used++;
                go.SetActive(true);
                float d = Mathf.Clamp(dd.depth, 0f, 0.95f), sc = dd.scale > 0f ? dd.scale : 1f;
                int bucket = Mathf.Clamp(Mathf.RoundToInt((1f - d) * 4f), 0, 4);   // deeper = drawn first
                var r = go.GetComponent<SpriteRenderer>();
                r.sprite = s; r.sortingOrder = O_DECOR + bucket * 2;
                float dim = Mathf.Clamp(0.9f - 0.4f * d, 0.45f, 0.85f) * ZoneDarkAt(dd.x, dd.y + 1f) * AccessFx.BgMul;
                r.color = new Color(dim * 0.96f * tint.r, dim * 0.96f * tint.g, dim * 1.04f * tint.b, 1f);
                go.transform.localScale = new Vector3(sc, sc, 1f);
                var skirt = go.transform.GetChild(0);
                var sr = skirt.GetComponent<SpriteRenderer>();
                sr.sortingOrder = O_DECOR + bucket * 2 + 1;
                float wU = s.bounds.size.x;   // at scale 1 (local)
                skirt.localScale = new Vector3(wU * 1.15f, 0.5f / sc + 0.35f, 1f);    // ≈ 2 u of mist whatever the scale
                skirt.localPosition = new Vector3(0f, 0.1f / sc, -0.01f);
                _decor.Add(new Deco { t = go.transform, skirt = skirt, x = dd.x, y = dd.y, d = d });
            }
        for (int i = used; i < _pool.Count; i++) _pool[i].SetActive(false);
    }

    /// Edit-mode screenshots (ShotTest): set up for this camera and place everything once.
    public void RenderFor(Camera cam)
    {
        if (_sr == null) Awake();
        _cam = cam; _hasOrigin = false;
        LateUpdate();
    }

    float _lastDark = -1f, _lastBg = 1f;
    void LateUpdate()
    {
        if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
        if (_skyR == null) { LoadKit(); BuildLayers(); }
        if (_appliedTheme != Theme)
        {
            _appliedTheme = Theme;
            _skyR.sprite = Dawn && _dawnSky != null ? _dawnSky : _sky;
            _fogR.sprite = Dawn && _dawnFog != null ? _dawnFog : _fogSpr;
            _spr.TryGetValue("mountains", out var nightM);
            var ms0 = Dawn && _dawnHills != null ? _dawnHills : nightM;
            for (int i = 0; i < _mount.Length; i++) _mount[i].sprite = ms0;
            _moonR.sprite = Dawn && _sun != null ? _sun : _moon;
            _lastDark = -1f;   // re-tint (the map tint changed with the theme)
        }
        SyncDecor();
        var p = _cam.transform.position;
        if (!_hasOrigin) { _origin = p; _hasOrigin = true; }
        float h = _cam.orthographicSize * 2f, w = h * _cam.aspect, hh = h * 0.5f;
        const float Z = 9f;

        // sky: covers the view
        if (_skyR.sprite != null)
        {
            Vector2 b = _skyR.sprite.bounds.size;
            float s = Mathf.Max(w / b.x, h / b.y) * 1.02f;
            _skyR.transform.position = new Vector3(p.x, p.y, Z + 0.5f);
            _skyR.transform.localScale = Dawn ? new Vector3(w / b.x * 1.02f, h / b.y * 1.02f, 1f) : new Vector3(s, s, 1f);   // dawn gradient: stretch to the view
        }
        // gentle vertical parallax for the far layers (climbing = mountains sink a little)
        int par = Opts.Parallax;   // S1: 0 off (static backdrop), 1 simple (no vertical sway / cloud drift), 2 full
        float oy = par < 2 ? 0f : Mathf.Clamp(-(p.y - _origin.y) * 0.06f, -hh * 0.28f, hh * 0.18f);

        // moon: one, upper right, barely moves
        if (_moon != null)
        {
            float ms = h * (Dawn ? 0.42f : 0.36f) / _moonR.sprite.bounds.size.y;
            _moonR.transform.localScale = new Vector3(ms, ms, 1f);
            float mx = Mathf.Clamp(-(p.x - _origin.x) * 0.004f, -w * 0.08f, w * 0.08f);
            float my = Dawn ? hh * 0.40f : hh * 0.52f;   // dawn: the morning sun over the hills
            _moonR.transform.position = new Vector3(p.x + w * 0.27f + mx, p.y + my + oy * 0.3f, Z + 0.4f);
        }
        // clouds: wrap band 1.8 screens wide, drift + slight parallax
        float band = w * 1.8f, t = Time.time;
        for (int i = 0; i < _clouds.Length; i++)
        {
            var c = _clouds[i]; if (c.sprite == null) continue;
            float sc = CLOUD_S[i] * h / 13f;
            c.transform.localScale = new Vector3(sc, sc, 1f);
            float u = CLOUD_U[i] * band - (par > 0 ? p.x * 0.04f : 0f) + (par > 1 ? t * CLOUD_V[i] : 0f);
            u = Mathf.Repeat(u, band) - band * 0.5f;
            c.transform.position = new Vector3(p.x + u, p.y + hh * CLOUD_Y[i] + oy * 0.5f, Z + 0.3f);
        }
        // mountains: tiled strip, bottom at ~30 % of the screen
        float mTop = 0f;
        if (_mount[0].sprite != null)
        {
            Vector2 mb = _mount[0].sprite.bounds.size;
            bool hills = Dawn && _dawnHills != null;
            float ms = Mathf.Max(h * (hills ? 0.52f : 0.46f) / mb.y, 0.01f), tw = mb.x * ms;
            float baseY = p.y - hh + h * (hills ? 0.12f : 0.26f) + oy;
            float off = Mathf.Repeat(par > 0 ? -(p.x - _origin.x) * 0.08f : 0f, tw);
            float x0 = p.x - w * 0.5f - tw + off + tw * 0.5f;
            int need = Mathf.Min(_mount.Length, Mathf.CeilToInt(w / tw) + 2);
            for (int i = 0; i < _mount.Length; i++)
            {
                var m = _mount[i];
                m.enabled = i < need;
                if (!m.enabled) continue;
                m.transform.localScale = new Vector3(ms * 1.003f, ms, 1f);
                m.transform.position = new Vector3(x0 + i * tw, baseY, Z + 0.2f);
            }
            mTop = baseY + mb.y * ms * (hills ? 0.16f : 0.42f);   // fog starts over the forest line (dawn: only a haze at the blossom canopy's foot)
            // fog band: from the forest line down past the screen bottom
            float fogH = mTop - (p.y - hh) + 2f;
            _fogR.transform.position = new Vector3(p.x, mTop, Z + 0.1f);
            var fb = _fogR.sprite != null ? (Vector2)_fogR.sprite.bounds.size : Vector2.one;   // 1 px wide texture → 1/64 u: scale by bounds
            _fogR.transform.localScale = new Vector3((w + 2f) / Mathf.Max(fb.x, 1e-4f), Mathf.Max(1f, fogH) / Mathf.Max(fb.y, 1e-4f), 1f);
        }

        // decor: world-anchored, parallax by depth (pos + (cam - lift - pos) * depth)
        for (int i = 0; i < _decor.Count; i++)
        {
            var d = _decor[i];
            float dd = par > 0 ? d.d : 0f;
            d.t.position = new Vector3(d.x + (p.x - d.x) * dd, d.y + (p.y - LIFT - d.y) * dd, Z - 0.5f + d.d);
        }

        // zone mood (cave / mine darker) × map tint, only when it changes
        float dark = ZoneDarkAt(p.x, p.y - LIFT * 0.5f);
        if (AccessFx.BgMul != _lastBg) { _lastBg = AccessFx.BgMul; _lastDark = -1f; }
        if (Mathf.Abs(dark - _lastDark) > 0.004f) { _lastDark = dark; ApplyDark(dark); }
    }

    void ApplyDark(float k)
    {
        Color tint = _sr != null ? _sr.color : Color.white;
        if (Dawn) tint = Color.white;   // dawn colours come from its own sky / fog, not the map tint
        float bg = AccessFx.BgMul; tint = new Color(tint.r * bg, tint.g * bg, tint.b * bg, tint.a);   // U44 high contrast: background -40 %
        Color C(float v, float a = 1f) => new Color(v * tint.r, v * tint.g, v * tint.b, a);
        Color W(Color c, float v, float a = 1f) => new Color(v * c.r, v * c.g, v * c.b, a);
        _skyR.color = C(k);
        if (Dawn)
        {
            _moonR.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.15f, 1f, (k - 0.4f) / 0.6f));   // the sun texture carries its colour
            for (int i = 0; i < _clouds.Length; i++) _clouds[i].color = new Color(1f, 1f, 1f, 0f);   // night cloud art can't be tinted light → clear morning sky
            for (int i = 0; i < _mount.Length; i++) _mount[i].color = _dawnHills != null ? W(Color.white, k) : W(new Color(0.95f, 0.70f, 0.82f), 0.85f * k);
        }
        else
        {
            _moonR.color = C(1f, Mathf.Lerp(0.15f, 1f, (k - 0.4f) / 0.6f));       // hidden in caves
            for (int i = 0; i < _clouds.Length; i++) _clouds[i].color = C(0.62f * k, 0.9f);
            for (int i = 0; i < _mount.Length; i++) _mount[i].color = C(0.80f * k);
        }
        _fogR.color = C(Mathf.Lerp(0.6f, 1f, k));
    }
}
