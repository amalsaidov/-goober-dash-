using UnityEngine;
using UnityEngine.UI;

/// Shows the currently selected character's standing sprite on a RawImage
/// (used for the big center hero and the profile avatar on the main menu).
/// Refreshes automatically when the player picks a different character.
public class MenuHero : MonoBehaviour
{
    public bool keepAspect = true;   // center hero: resize to texture aspect
    public float targetHeight = 0f;  // if > 0, set height and derive width from aspect
    public bool rimGlow = false;     // neon pink rim-light behind the hero (center hero only)
    public Color glowColor = new Color(233/255f, 30/255f, 99/255f, 0.75f);

    // Center hero is "alive": hi-res idle pose that breathes and sways, and every few seconds
    // cheers (victory pose + hop). Kris: the selected hero should STAND like in the reference, animated.
    Texture2D _idleTex, _cheerTex;
    float _cheerUntil = -1f, _nextCheer = 4f, _baseY = float.NaN;
    int _action;          // 0 cheer+hop, 1 double hop, 2 big stretch, 3 look-around sway, 4 spin-flip
    const float ACT = 1.3f;
    Vector2 _baseSize;

    // Real frame animation (image→video clips cut into frames): Resources/Characters/anim/<set>/f_XXX.png.
    // When present it replaces the mesh puppet entirely.
    Texture2D[] _frames; float _fps = 12f;

    HeroVideo _video;
    bool _is3D;
    // Low-res render + point filtering = chunky pixels matching the game's 2D pixel-art sprites.
    const int RT_W = 200, RT_H = 311;

    bool _holding;   // this view currently holds a render ref on the 3D stage
    void OnDisable() { if (_holding) { HeroStage3D.Get().SetRendering(false); _holding = false; } }

    // Returns true if the selected hero has a rigged 3D model; then the RawImage shows the live render.
    bool Try3D(string set)
    {
        _is3D = false;
        if (!rimGlow || !HeroStage3D.Has(set)) return false;
        var st = HeroStage3D.Get();
        if (!st.Show(set, RT_W, RT_H)) return false;
        if (!_holding) { st.SetRendering(true); _holding = true; }
        if (_video != null) _video.Stop();
        EnsureGlow();
        _img.material = null; _img.texture = st.Texture; _img.uvRect = new Rect(0, 0, 1, 1);
        var hp = _img as HeroPuppet; if (hp != null) { hp.breath = hp.sway = hp.tilt = hp.yaw = hp.nod = hp.hair = 0f; hp.SetVerticesDirty(); }
        var size = new Vector2(targetHeight * RT_W / RT_H, targetHeight);
        _img.rectTransform.sizeDelta = size;
        if (_glow != null) _glow.enabled = false;            // 3D toon shader has its own pink rim
        if (false)
        {
            _glow.material = null; _glow.texture = st.Texture;
            var gr = _glow.rectTransform; var hr = _img.rectTransform;
            gr.anchorMin = hr.anchorMin; gr.anchorMax = hr.anchorMax; gr.pivot = hr.pivot;
            gr.anchoredPosition = hr.anchoredPosition; gr.sizeDelta = size * 1.05f;
        }
        _is3D = true;
        return true;
    }
    static System.Collections.Generic.Dictionary<string, string[]> _clips;
    static string[] ClipsFor(string set)
    {
        if (_clips == null)
        {
            _clips = new System.Collections.Generic.Dictionary<string, string[]>();
            var ta = Resources.Load<TextAsset>("HeroAnim/clips");
            if (ta != null)
                foreach (var line in ta.text.Split('\n'))
                {
                    var kv = line.Trim().Split(':'); if (kv.Length == 2) _clips[kv[0]] = kv[1].Split(',');
                }
        }
        return _clips.TryGetValue(set, out var v) ? v : null;
    }

    RawImage _img;
    RawImage _glow;
    int _shown = -999;

    void Awake() { _img = GetComponent<RawImage>(); }
    void OnEnable() { Refresh(); }

    void EnsureGlow()
    {
        if (_glow != null || !rimGlow || transform.parent == null) return;
        var go = new GameObject("RimGlow", typeof(RectTransform), typeof(HeroPuppet));
        go.transform.SetParent(transform.parent, false);
        go.transform.SetSiblingIndex(transform.GetSiblingIndex());   // render just BEHIND the hero
        _glow = go.GetComponent<HeroPuppet>();
        _glow.color = glowColor;
        _glow.raycastTarget = false;
    }

    void Update()
    {
        int c = Mathf.Max(0, CharacterRunner.PlayerChoice);
        if (c != _shown) Refresh();
        if (_is3D) return;                                            // real-time 3D hero animates itself
        if (_video != null && _video.Active) return;                 // AI-animated clips play themselves
        if (rimGlow && _frames != null && _frames.Length > 1) PlayFrames();
        else if (rimGlow && _idleTex != null) Animate();
    }

    // ── Living idle (Kris: no jumps/zooms; breathe, look around, emotions, like a film) ──
    // Smooth targets with critically-damped springs; one "acting beat" every 5–10 s.
    float _br, _sw, _tl, _yw, _nd, _hr;                  // current
    float _swV, _tlV, _ywV, _ndV, _hrV;                   // spring velocities
    float _tSw, _tTl, _tYw, _tNd;                         // targets
    float _beatEnd = -1f, _breathRate = 1f, _breathAmp = 1f; int _beat = -1;

    void Animate()
    {
        var p = _img as HeroPuppet; if (p == null) return;
        float t = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        if (t >= _nextCheer)                       // start a new acting beat
        {
            int prev = _beat; do { _beat = Random.Range(0, 6); } while (_beat == prev);
            _beatEnd = t + Random.Range(2.4f, 3.4f);
            _nextCheer = _beatEnd + Random.Range(5f, 10f);
        }
        bool acting = t < _beatEnd;
        float bu = acting ? 1f - (_beatEnd - t) / 2.9f : 0f;
        _tSw = Mathf.Sin(t * 0.37f) * 0.45f;
        _tTl = Mathf.Sin(t * 0.53f + 1f) * 2.0f; _tYw = 0f; _tNd = 0f;
        _breathRate = 1f; _breathAmp = 1f;
        if (acting) switch (_beat)
        {
            case 0: _tYw = -1.0f; _tTl = -5f; break;                                    // looks out at the city
            case 1: _tYw = 0.9f; _tTl = 4f; _tSw = 0.9f; break;                         // glances right, shifts weight
            case 2: _tTl = 10f; _tYw = 0.3f; break;                                     // curious head tilt
            case 3: _tNd = Mathf.Sin(bu * Mathf.PI * 6f) > 0f ? 0.9f : -0.15f; _breathRate = 1.8f; break; // laughs / nods
            case 4: _breathAmp = 2.0f; _breathRate = 0.55f; _tNd = 0.5f; _tTl = -3f; break;  // deep sigh
            case 5: _tYw = Mathf.Sin(bu * Mathf.PI * 2f) * 0.85f; _tNd = -0.35f; break; // scans the skyline
        }
        Spring(ref _sw, ref _swV, _tSw, 2.0f, dt);
        Spring(ref _tl, ref _tlV, _tTl, 2.8f, dt);
        Spring(ref _yw, ref _ywV, _tYw, 3.2f, dt);
        Spring(ref _nd, ref _ndV, _tNd, _beat == 3 && acting ? 9f : 3.0f, dt);
        Spring(ref _hr, ref _hrV, -(_ywV * 0.45f + _tlV * 0.06f + _swV * 0.25f), 4f, dt);

        _phase += dt * _breathRate * 1.55f;                       // ~4 s breathing cycle at rest
        _br = (0.5f + 0.5f * Mathf.Sin(_phase)) * _breathAmp;

        p.breath = _br; p.sway = _sw; p.tilt = _tl; p.yaw = _yw; p.nod = _nd; p.hair = Mathf.Clamp(_hr, -1f, 1f);
        p.SetVerticesDirty();
        var gp = _glow as HeroPuppet;
        if (gp != null)
        {
            gp.breath = p.breath; gp.sway = p.sway; gp.tilt = p.tilt; gp.yaw = p.yaw; gp.nod = p.nod; gp.hair = p.hair;
            gp.neckV = p.neckV; gp.neckU = p.neckU; gp.SetVerticesDirty();
            var gc = _glow.color; gc.a = glowColor.a * (0.70f + 0.30f * Mathf.Sin(_phase)); _glow.color = gc;
        }
    }
    float _phase;

    static void Spring(ref float x, ref float v, float target, float freq, float dt)
    {
        float w = freq * 2f * Mathf.PI * 0.25f;          // critically damped
        float f = 1f + 2f * dt * w, w2 = w * w, dtw2 = dt * w2;
        float det = 1f / (f + dt * dtw2);
        float nx = (f * x + dt * v + dt * dtw2 * target) * det;
        v = (v + dtw2 * (target - x)) * det;
        x = nx;
    }

    void PlayFrames()
    {
        int i = (int)(Time.unscaledTime * _fps) % _frames.Length;
        if (_img.texture != _frames[i]) { _img.texture = _frames[i]; if (_glow != null) _glow.texture = _frames[i]; }
        if (_glow != null) { var gc = _glow.color; gc.a = glowColor.a * (0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 1.6f)); _glow.color = gc; }
    }

    void SetTex(Texture2D tex)
    {
        _img.texture = tex;
        if (_glow != null) _glow.texture = tex;
        // keep the idle's scale (640px = targetHeight) so the cheer pose isn't resized
        float k = targetHeight / 640f;
        var size = new Vector2(tex.width * k, tex.height * k);
        _img.rectTransform.sizeDelta = size;
        if (_glow != null) _glow.rectTransform.sizeDelta = size * 1.06f;
    }

    void Refresh()
    {
        int c = Mathf.Max(0, CharacterRunner.PlayerChoice);
        _shown = c;
        var set = CharacterRunner.SETS[c % CharacterRunner.SETS.Length];
        if (Try3D(set)) return;
        if (_glow != null) _glow.enabled = true;
        var tex = Resources.Load<Texture2D>("Characters/" + set + "_0");
        if (rimGlow)
        {
            _idleTex  = Resources.Load<Texture2D>("Characters/menu_" + set + "_idle");
            _cheerTex = Resources.Load<Texture2D>("Characters/menu_" + set + "_cheer");
            _frames = Resources.LoadAll<Texture2D>("Characters/anim/" + set);
            if (_frames != null && _frames.Length > 1)
            {
                System.Array.Sort(_frames, (x, y) => string.CompareOrdinal(x.name, y.name));
                foreach (var f in _frames) f.filterMode = FilterMode.Bilinear;
                _idleTex = _frames[0];
            }
            if (_idleTex != null) { tex = _idleTex; _nextCheer = Time.unscaledTime + 3.5f; _cheerUntil = -1f; }
            var clips = ClipsFor(set);
            if (clips != null && System.Array.IndexOf(clips, "idle") >= 0)
            {
                EnsureGlow();
                if (_video == null) _video = gameObject.AddComponent<HeroVideo>();
                _video.Setup(_img, _glow);
                var acts = System.Array.FindAll(clips, x => x != "idle");
                if (_video.Play(set, acts, true)) { _img.texture = _idleTex; }
            }
            else if (_video != null) _video.Stop();
            if (_img is HeroPuppet hp && HeroPuppet.AutoRig(_idleTex, out var nV, out var nU)) { hp.neckV = nV; hp.neckU = nU; }
        }
        if (_img == null || tex == null) return;
        tex.filterMode = (rimGlow && tex == _idleTex) ? FilterMode.Bilinear : FilterMode.Point;   // crisp pixel-art
        if (_cheerTex != null) _cheerTex.filterMode = FilterMode.Bilinear;
        _img.texture = tex;

        if (keepAspect && targetHeight > 0f)
        {
            float ar = tex.height > 0 ? (float)tex.width / tex.height : 1f;
            var rt = _img.rectTransform;
            rt.sizeDelta = new Vector2(targetHeight * ar, targetHeight);
            if (rimGlow && tex == _idleTex) rt.sizeDelta = new Vector2(tex.width * targetHeight / 640f, tex.height * targetHeight / 640f);
        }

        if (rimGlow)
        {
            EnsureGlow();
            if (_glow != null)
            {
                _glow.texture = tex;
                var hr = _img.rectTransform;
                var gr = _glow.rectTransform;
                gr.anchorMin = hr.anchorMin; gr.anchorMax = hr.anchorMax; gr.pivot = hr.pivot;
                gr.anchoredPosition = hr.anchoredPosition;
                gr.sizeDelta = hr.sizeDelta * 1.06f;   // slightly larger silhouette → pink halo
            }
        }
    }
}
