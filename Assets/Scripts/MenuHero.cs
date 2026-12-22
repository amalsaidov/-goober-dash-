using UnityEngine;
using UnityEngine.UI;

/// Selected hero on the main menu / HEROES screen, drawn with the SAME 2D pixel-art sprites
/// the game uses (Resources/Characters/<set>_idle|_victory|_jump|_land|_0.._3), point-filtered (crisp).
/// Alive, not stretched: stepped pixel breathing, blinks of motion every 5–10 s
/// (cheer, real hop with an arc, jog in place, look back), feet stay planted on a soft shadow.
/// The small avatar (rimGlow == false) just shows the run frame.
public class MenuHero : MonoBehaviour
{
    public bool keepAspect = true;
    public float targetHeight = 0f;
    public bool rimGlow = false;          // true = big animated hero
    public Color glowColor = new Color(233/255f, 30/255f, 99/255f, 0.75f);   // kept for scene compatibility
    /// Squad teammates in the lobby show THEIR hero/skin, not the local player's (>= 0 = override).
    public int heroOverride = -1, skinOverride = -1;
    int HeroIdx => heroOverride >= 0 ? heroOverride : Mathf.Max(0, CharacterRunner.PlayerChoice);
    int SkinIdx => skinOverride >= 0 ? skinOverride : Skins.Selected;

    // ── "alive" layer (Kris 2026-12-22): shins flutter in gusts, weight shifts with a dust puff, glances aside ──
    RawImage _shin, _feet; RectTransform _dustRoot;
    const float CUT_FEET = 0.07f, CUT_SHIN = 0.36f;   // fractions of sprite height: feet | shins | body
    float _shiftX, _flutter, _gustAt, _gustEnd = -1f, _shiftAt, _lookAt, _lookEnd = -1f;
    readonly System.Collections.Generic.List<(RawImage img, Vector2 v, float t0)> _dust = new System.Collections.Generic.List<(RawImage, Vector2, float)>();

    RawImage _img;        // the component on this object (avatar) / invisible container (hero)
    RawImage _spr, _shadow;
    int _shown = -999, _shownSkin = -1;

    Texture2D _idle, _victory, _jump, _land, _breathT, _blinkT, _breathBlinkT;
    float _blinkAt = 2f, _blinkEnd = -1f; bool _double;

    // Small idle "acting beats" every 5–10 s (Kris: look around, fix the hoodie, nod — no jumping).
    // Each beat = sequence of (frame name, seconds); frames are menu_<set>_<name>.png.
    static readonly (string f, float d)[][] BEATS =
    {
        new[] { ("lookl", 1.1f), ("idle", 0.35f), ("lookr", 1.1f), ("idle", 0.2f) },   // looks around
        new[] { ("tug", 0.16f), ("idle", 0.12f), ("tug", 0.16f), ("idle", 0.1f) },     // tugs hoodie strings
        new[] { ("nod", 0.18f), ("idle", 0.14f), ("nod", 0.18f) },                     // nods
        new[] { ("lookr", 1.6f), ("blink", 0.13f), ("lookr", 0.6f) },                  // glances away, blinks
        // 2026-12-22 Kris: more actions (generated key poses, same art; REN + HANA first)
        new[] { ("scratch", 1.4f), ("idle", 0.2f) },                                    // sheepish head scratch
        new[] { ("stretch", 1.5f), ("idle", 0.25f) },                                   // big stretch / yawn
        new[] { ("thumb", 1.3f), ("idle", 0.2f) },                                      // thumbs-up + wink
        new[] { ("hair", 0.9f), ("idle", 0.15f), ("hair", 0.6f) },                      // gust in the hair
        new[] { ("smell", 1.8f), ("idle", 0.3f) },                                      // smells the bouquet
        new[] { ("tuck", 1.3f), ("idle", 0.2f) },                                       // tucks hair behind ear
        new[] { ("wave", 0.32f), ("idle", 0.14f), ("wave", 0.32f), ("idle", 0.14f), ("wave", 0.4f) },   // waves
        new[] { ("face", 1.5f), ("blink", 0.13f), ("face", 0.7f) },                    // turns to the viewer, blinks
        new[] { ("wind", 1.3f), ("idle", 0.2f) },                                       // breeze, petals fly
    };
    readonly System.Collections.Generic.Dictionary<string, Texture2D> _beatTex = new System.Collections.Generic.Dictionary<string, Texture2D>();
    int _beat = -1, _lastBeat = -1; float _beatT, _beatNext = 4f;
    Texture2D[] _run;
    // 2026-12-22 Kris: real frame-by-frame animation (image→video clips, ~15 fps) instead of pose-swaps.
    // StreamingAssets/anim/<set>/<clip>/{c.jpg colour sheet, a.jpg alpha sheet, info.txt "scale count fps cols w h"}.
    // Streamed AFTER the menu is up (not in the build data → fast iPhone start); until a clip arrives the static pose shows.
    static readonly string[] CLIP_ACTIONS = { "smell", "wave", "scratch", "thumb", "look", "stretch" };
    class Clip { public float scale; public int n; public float fps; public Texture2D[] f; }
    Clip _idleClip, _actClip; readonly System.Collections.Generic.List<Clip> _clips = new System.Collections.Generic.List<Clip>();
    float _clipT, _clipNext; int _lastClip = -1; float _texK = 1f;
    static readonly System.Collections.Generic.Dictionary<string, Clip> _clipCache = new System.Collections.Generic.Dictionary<string, Clip>();
    int _clipGen;
    void StartClips(string set)
    {
        _clipGen++; _idleClip = null; _actClip = null; _clips.Clear();
        if (!isActiveAndEnabled) return;
        StartCoroutine(StreamClips(set, SkinIdx, _clipGen));
    }
    System.Collections.IEnumerator StreamClips(string set, int skin, int gen)
    {
        var names = new System.Collections.Generic.List<string> { "idle" }; names.AddRange(CLIP_ACTIONS);
        foreach (var name in names)
        {
            string key = set + "/" + name + "#" + skin;
            if (!_clipCache.TryGetValue(key, out var c))
            {
                string url = Application.streamingAssetsPath + "/anim/" + set + "/" + name + "/";
                string info = null; byte[] cb = null, ab = null;
                using (var r = UnityEngine.Networking.UnityWebRequest.Get(url + "info.txt")) { yield return r.SendWebRequest(); if (r.result == UnityEngine.Networking.UnityWebRequest.Result.Success) info = r.downloadHandler.text; }
                if (gen != _clipGen) yield break;
                if (string.IsNullOrEmpty(info)) continue;   // this hero has no such clip
                using (var r = UnityEngine.Networking.UnityWebRequest.Get(url + "c.jpg")) { yield return r.SendWebRequest(); if (r.result == UnityEngine.Networking.UnityWebRequest.Result.Success) cb = r.downloadHandler.data; }
                using (var r = UnityEngine.Networking.UnityWebRequest.Get(url + "a.jpg")) { yield return r.SendWebRequest(); if (r.result == UnityEngine.Networking.UnityWebRequest.Result.Success) ab = r.downloadHandler.data; }
                if (gen != _clipGen) yield break;
                if (cb == null || ab == null) continue;
                var p = info.Trim().Split(' '); var ci = System.Globalization.CultureInfo.InvariantCulture;
                c = new Clip { scale = float.Parse(p[0], ci), n = int.Parse(p[1]), fps = float.Parse(p[2], ci) };
                int cols = int.Parse(p[3]), w = int.Parse(p[4]), h = int.Parse(p[5]);
                var ct = new Texture2D(2, 2, TextureFormat.RGB24, false); ct.LoadImage(cb);
                var at = new Texture2D(2, 2, TextureFormat.RGB24, false); at.LoadImage(ab);
                var cpx = ct.GetPixels32(); var apx = at.GetPixels32(); int SW = ct.width, SH = ct.height;
                Destroy(ct); Destroy(at);
                c.f = new Texture2D[c.n]; var buf = new Color32[w * h];
                for (int i = 0; i < c.n; i++)
                {
                    int x0 = (i % cols) * w, yTop = (i / cols) * h;          // sheet row 0 is the TOP; textures are bottom-up
                    for (int y = 0; y < h; y++)
                    {
                        int sy = SH - 1 - (yTop + (h - 1 - y)), so = sy * SW + x0, d = y * w;
                        for (int x = 0; x < w; x++) { var q = cpx[so + x]; q.a = apx[so + x].r; buf[d + x] = q; }
                    }
                    var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                    t.SetPixels32(buf); t.Apply(false, true);
                    if (skin > 0) { var rc = Skins.RecolorTex(t, skin); if (rc != null && rc != t) { Destroy(t); t = rc; } }
                    c.f[i] = t;
                    if ((i & 7) == 7) { yield return null; if (gen != _clipGen) yield break; }   // spread the work: no menu hitch
                }
                _clipCache[key] = c;
            }
            if (gen != _clipGen) yield break;
            if (name == "idle") { _idleClip = c; _clipNext = CaptureMode.Now + Random.Range(3f, 5f); } else _clips.Add(c);
        }
    }
    Texture2D Frame(Clip c, int i) => c.f[Mathf.Clamp(i, 0, c.n - 1)];
    float _ppu;           // screen units per sprite pixel (from the idle pose → every pose has the same pixel size)

    enum Act { Idle, Cheer, Hop, Jog, Look }
    Act _act = Act.Idle; int _lastAct = -1;
    float _actT, _next;

    void Awake() { _img = GetComponent<RawImage>(); }
    void OnEnable() { Refresh(); }

    Texture2D Load(string n)
    {
        var t = Skins.Load(n, SkinIdx);
        if (t != null) { t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp; }
        return t;
    }

    void Build()
    {
        if (_spr != null) return;
        _img.texture = null; _img.color = new Color(1, 1, 1, 0); _img.raycastTarget = false;
        var sh = new GameObject("Shadow", typeof(RectTransform), typeof(RawImage));
        sh.transform.SetParent(transform, false);
        _shadow = sh.GetComponent<RawImage>(); _shadow.raycastTarget = false;
        _shadow.texture = Resources.Load<Texture2D>("UI/circle_mask"); _shadow.color = new Color(0.05f, 0.02f, 0.10f, 0.45f);
        var srt = _shadow.rectTransform; srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0f); srt.pivot = new Vector2(0.5f, 0.5f);
        var go = new GameObject("Sprite", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(transform, false);
        _spr = go.GetComponent<RawImage>(); _spr.raycastTarget = false;
        var rt = _spr.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        _shin = Slice("Shins"); _feet = Slice("Feet");
        var dr = new GameObject("Dust", typeof(RectTransform)); dr.transform.SetParent(transform, false);
        _dustRoot = (RectTransform)dr.transform; _dustRoot.anchorMin = _dustRoot.anchorMax = new Vector2(0.5f, 0f); _dustRoot.sizeDelta = Vector2.zero;
        float n0 = CaptureMode.Now + Random.Range(0f, 2f);          // each hero on its own rhythm
        _gustAt = n0 + Random.Range(2f, 5f); _shiftAt = n0 + Random.Range(3f, 6f); _lookAt = n0 + Random.Range(5f, 9f);
    }

    RawImage Slice(string n)
    {
        var go = new GameObject(n, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(transform, false);
        var r = go.GetComponent<RawImage>(); r.raycastTarget = false;
        var rt = r.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        return r;
    }

    void Place(RawImage r, Texture2D t, float y0, float y1, float x, float lift, bool flip)
    {
        if (r.texture != t) r.texture = t;
        float W = t.width * _ppu * _texK, H = t.height * _ppu * _texK;
        r.rectTransform.sizeDelta = new Vector2(W, H * (y1 - y0));
        r.rectTransform.anchoredPosition = new Vector2(x, lift + H * y0);
        r.uvRect = flip ? new Rect(1, y0, -1, y1 - y0) : new Rect(0, y0, 1, y1 - y0);
    }

    void Puff()
    {
        if (_dustRoot == null || _idle == null) return;
        float w = _idle.width * _ppu;
        for (int i = 0; i < 5; i++)
        {
            var go = new GameObject("p", typeof(RectTransform), typeof(RawImage)); go.transform.SetParent(_dustRoot, false);
            var img = go.GetComponent<RawImage>(); img.raycastTarget = false; img.color = new Color(0.98f, 0.86f, 0.78f, 0.75f);
            float px = Mathf.Max(2f, _ppu * Random.Range(1f, 2f));
            img.rectTransform.sizeDelta = new Vector2(px, px);
            float side = Random.value < 0.5f ? -1f : 1f;
            img.rectTransform.anchoredPosition = new Vector2(side * w * Random.Range(0.12f, 0.3f) + _shiftX, Random.Range(0f, 6f));
            _dust.Add((img, new Vector2(side * Random.Range(14f, 34f), Random.Range(16f, 36f)), CaptureMode.Now));
        }
    }

    void TickLife(float now)
    {
        if (_idleClip != null) { _flutter = 0f; _shiftX = 0f; return; }   // real animation clip → no code-driven fake motion
        // jeans/clothes flutter: shins step ±1 sprite pixel at ~12 Hz during a short gust
        if (now >= _gustAt) { _gustEnd = now + Random.Range(0.45f, 0.8f); _gustAt = now + Random.Range(3f, 6.5f); }
        _flutter = (_gustEnd > 0f && now < _gustEnd) ? (((int)(now * 12f) & 1) == 0 ? _ppu : 0f) : 0f;
        // weight shift: one pixel left/right, with a tiny dust puff at the feet
        if (now >= _shiftAt) { _shiftX = _shiftX != 0f ? 0f : (Random.value < 0.5f ? -_ppu : _ppu); _shiftAt = now + Random.Range(4f, 8f); Puff(); }
        // glance aside for a moment
        if (now >= _lookAt) { _lookEnd = now + Random.Range(1.3f, 2.3f); _lookAt = now + Random.Range(7f, 13f); }
        for (int i = _dust.Count - 1; i >= 0; i--)
        {
            var d = _dust[i]; float a = (now - d.t0) / 0.7f;
            if (a >= 1f || d.img == null) { if (d.img) Destroy(d.img.gameObject); _dust.RemoveAt(i); continue; }
            var rt = d.img.rectTransform; rt.anchoredPosition += d.v * Time.unscaledDeltaTime;
            var c = d.img.color; c.a = 0.75f * (1f - a); d.img.color = c;
        }
    }
    // Kris 2026-12-22: never mirror the character ("поворот инверс нельзя") — looks come from real drawn frames only
    bool Looking(float now) => false;

    void Refresh()
    {
        int c = HeroIdx;
        _shown = c; _shownSkin = SkinIdx;
        var set = CharacterRunner.SETS[c % CharacterRunner.SETS.Length];
        if (_img == null) return;

        if (!rimGlow)
        {
            // avatar = a face portrait cropped from the front-facing menu idle (was a cut-off run frame)
            var face = Load("menu_" + set + "_idle");
            if (face != null)
            {
                _img.texture = face;
                float fw = 0.56f, fh = fw * face.width / face.height;           // square crop in pixels
                _img.uvRect = new Rect(0.5f - fw / 2f, 1f - fh - 0.015f, fw, fh);
                var rt0 = _img.rectTransform; float sz = targetHeight > 0f ? targetHeight * 0.86f : 100f;
                rt0.sizeDelta = new Vector2(sz, sz); rt0.anchoredPosition = Vector2.zero;
                return;
            }
            var tex = Load(set + "_0");
            if (tex == null) return;
            _img.texture = tex;
            if (keepAspect && targetHeight > 0f)
                _img.rectTransform.sizeDelta = new Vector2(targetHeight * tex.width / tex.height, targetHeight);
            return;
        }

        Build();
        _run = new Texture2D[4];
        for (int i = 0; i < 4; i++) _run[i] = Load(set + "_" + i);
        // Kris: stand still, FACING THE PLAYER, just breathe — front portrait + its 1-step breath frame.
        _idle    = Load("menu_" + set + "_idle") ?? Load(set + "_idle") ?? _run[0];
        _breathT = Load("menu_" + set + "_breath");
        _blinkT = Load("menu_" + set + "_blink");
        _breathBlinkT = Load("menu_" + set + "_breathblink");
        _beatTex.Clear();
        foreach (var n in new[] { "lookl", "lookr", "tug", "nod", "blink", "scratch", "stretch", "thumb", "hair", "smell", "tuck", "wave", "face", "wind" })
        { var bt = Load("menu_" + set + "_" + n); if (bt != null) _beatTex[n] = bt; }
        _beat = -1; _beatNext = CaptureMode.Now + Random.Range(3f, 5f);
        StartClips(set);
        _victory = Load(set + "_victory");
        _jump    = Load(set + "_jump");
        _land    = Load(set + "_land");
        float h = targetHeight > 0f ? targetHeight : _img.rectTransform.rect.height;
        _ppu = _idle != null ? h * 0.78f / _idle.height : 1f;
        _act = Act.Idle; _next = CaptureMode.Now + Random.Range(2.5f, 4f);
        Show(_idle, 0f, false);
    }

    void Show(Texture2D t, float lift, bool flip)
    {
        if (t == null) t = _idle;
        if (t == null || _spr == null) return;
        if (_spr.texture != t) _spr.texture = t;
        // snap to the sprite's pixel grid so motion reads as pixel art, never sub-pixel smear
        lift = Mathf.Round(lift / _ppu) * _ppu;
        if (_shin != null)
        {   // three slices: planted feet | fluttering shins | body (weight shift moves all, flutter only the shins)
            Place(_spr, t, CUT_SHIN, 1f, _shiftX, lift, flip);
            Place(_shin, t, CUT_FEET, CUT_SHIN, _shiftX + (flip ? -_flutter : _flutter), lift, flip);
            Place(_feet, t, 0f, CUT_FEET, _shiftX, lift, flip);
        }
        else
        {
            var rt = _spr.rectTransform;
            rt.sizeDelta = new Vector2(t.width * _ppu, t.height * _ppu);
            rt.anchoredPosition = new Vector2(0f, lift);
            _spr.uvRect = flip ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1);
        }
        float w = (_idle != null ? _idle.width : t.width) * _ppu * 1.5f;
        float k = Mathf.Clamp01(1f - lift / (180f));
        _shadow.rectTransform.sizeDelta = new Vector2(w * (0.6f + 0.4f * k), w * 0.22f * (0.6f + 0.4f * k));
        _shadow.rectTransform.anchoredPosition = new Vector2(_shiftX, 6f);
        _shadow.color = new Color(0.05f, 0.02f, 0.10f, 0.45f * (0.5f + 0.5f * k));
    }

    void Update()
    {
        if (HeroIdx != _shown || SkinIdx != _shownSkin) Refresh();
        if (!rimGlow || _spr == null || _idle == null) return;

        float now = CaptureMode.Now;
        TickLife(now);
        // no jumps / actions in the lobby any more (Kris 2026-12-17) — idle breathing only
        float t = now - _actT;

        switch (_act)
        {
            case Act.Cheer:   // little hop into the victory pose, hold, settle
                if (_victory == null) { EndAct(now); break; }
                if (t < 1.8f) Show(_victory, t < 0.36f ? Mathf.Sin(t / 0.36f * Mathf.PI) * 46f : 0f, false);
                else EndAct(now);
                break;
            case Act.Hop:     // crouch → jump arc → land → idle (real jump, using the game's poses)
                if (t < 0.14f) Show(_land ?? _idle, 0f, false);
                else if (t < 0.84f) { float u = (t - 0.14f) / 0.70f; Show(_jump ?? _victory ?? _idle, 4f * u * (1f - u) * 150f, false); }
                else if (t < 1.02f) Show(_land ?? _idle, 0f, false);
                else EndAct(now);
                break;
            case Act.Jog:     // jog in place with the race run-cycle
                if (t < 1.6f && _run[0] != null) Show(_run[(int)(t * 10f) % 4] ?? _idle, ((int)(t * 10f) % 2) * _ppu, false);
                else EndAct(now);
                break;
            case Act.Look:    // turn round, glance, turn back
                if (t < 2.2f) Show(_idle, Breath(now), t > 0.15f && t < 2.0f);
                else EndAct(now);
                break;
            default:
                if (_idleClip != null)
                {   // real animation: idle loop, with an action clip every few seconds (all clips start/end on the idle pose)
                    _flutter = 0f; _shiftX = 0f;
                    if (_actClip == null && _clips.Count > 0 && now >= _clipNext)
                    {
                        int k = Random.Range(0, _clips.Count); if (_clips.Count > 1 && k == _lastClip) k = (k + 1) % _clips.Count;
                        _lastClip = k; _actClip = _clips[k]; _clipT = now;
                    }
                    Clip c = _actClip ?? _idleClip;
                    int fi = (int)((now - (_actClip != null ? _clipT : 0f)) * c.fps);
                    if (_actClip != null && fi >= c.n) { _actClip = null; _clipNext = now + Random.Range(3f, 6f); c = _idleClip; fi = (int)(now * c.fps); }
                    if (c == _idleClip) fi %= c.n;
                    _texK = c.scale; Show(Frame(c, fi), 0f, false); _texK = 1f;
                    break;
                }
                if (_beat < 0 && now >= _beatNext) StartBeat(now);
                if (_beat >= 0 && PlayBeat(now)) break;
                // inhale (shoulders/head up one step) ~1.2 s, exhale ~1.6 s — stepped like pixel-art idles
                bool inhale = (now % 2.8f) < 1.2f;
                // blink every 3–6 s for ~0.13 s (sometimes a double blink)
                if (now >= _blinkAt && _blinkEnd < 0f) _blinkEnd = now + 0.13f;
                bool closed = _blinkEnd > 0f && now < _blinkEnd;
                if (_blinkEnd > 0f && now >= _blinkEnd)
                {
                    _blinkEnd = -1f;
                    if (!_double && Random.value < 0.25f) { _double = true; _blinkAt = now + 0.18f; }
                    else { _double = false; _blinkAt = now + Random.Range(3f, 6f); }
                }
                Texture2D f = inhale ? (closed ? _breathBlinkT : _breathT) : (closed ? _blinkT : _idle);
                Show(f != null ? f : (inhale && _breathT != null ? _breathT : _idle), 0f, Looking(now));
                break;
        }
    }

    // classic pixel-art idle: body rises one pixel on the in-breath, holds, falls (stepped, not scaled)
    float Breath(float now) { return (Mathf.Sin(now * 2.4f) > 0.15f ? 1f : 0f) * _ppu; }

    void StartBeat(float now)
    {
        var ok = new System.Collections.Generic.List<int>();
        for (int i = 0; i < BEATS.Length; i++)
        {
            bool all = true;
            foreach (var st in BEATS[i]) if (st.f != "idle" && !_beatTex.ContainsKey(st.f)) { all = false; break; }
            if (all && i != _lastBeat) ok.Add(i);
        }
        if (ok.Count == 0) { _beatNext = now + 8f; return; }
        _beat = ok[Random.Range(0, ok.Count)]; _lastBeat = _beat; _beatT = now;
    }

    // returns true while the beat is still showing a frame
    bool PlayBeat(float now)
    {
        float t = now - _beatT;
        foreach (var st in BEATS[_beat])
        {
            if (t < st.d) { Show(st.f == "idle" ? _idle : _beatTex[st.f], 0f, Looking(now)); return true; }
            t -= st.d;
        }
        _beat = -1; _beatNext = now + Random.Range(3f, 6f);   // Kris: more going on
        _blinkAt = Mathf.Max(_blinkAt, now + 1.2f);
        return false;
    }

    void StartAct(float now)
    {
        int n;
        do { n = Random.Range(0, 4); } while (n == _lastAct);
        _lastAct = n;
        _act = n == 0 ? Act.Cheer : n == 1 ? Act.Hop : n == 2 ? Act.Jog : Act.Look;
        _actT = now;
    }

    void EndAct(float now)
    {
        _act = Act.Idle;
        _next = now + Random.Range(5f, 10f);
        Show(_idle, 0f, false);
    }
}
