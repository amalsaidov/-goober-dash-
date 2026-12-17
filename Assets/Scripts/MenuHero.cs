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
        if (rimGlow && _idleTex != null) Animate();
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
            _beatEnd = t + Random.Range(2.2f, 3.2f);
            _nextCheer = _beatEnd + Random.Range(5f, 10f);
        }
        bool acting = t < _beatEnd;
        float bu = acting ? 1f - (_beatEnd - t) / 2.6f : 0f;     // rough beat progress
        _tSw = Mathf.Sin(t * 0.37f) * 0.35f;                     // slow weight shift
        _tTl = Mathf.Sin(t * 0.53f + 1f) * 1.2f; _tYw = 0f; _tNd = 0f;
        _breathRate = 1f; _breathAmp = 1f;
        if (acting) switch (_beat)
        {
            case 0: _tYw = -0.9f; _tTl = -3f; break;                                   // looks to the left (toward the city)
            case 1: _tYw = 0.8f; _tTl = 2.5f; _tSw = 0.6f; break;                      // glances right, shifts weight
            case 2: _tTl = 7f; _tYw = 0.25f; break;                                    // curious head tilt
            case 3: _tNd = (Mathf.Sin(bu * Mathf.PI * 6f) > 0f ? 0.8f : -0.1f); _breathRate = 1.8f; break; // laughs / nods
            case 4: _breathAmp = 2.2f; _breathRate = 0.55f; _tNd = 0.35f; _tTl = -2f; break; // deep sigh, head down
            case 5: _tYw = Mathf.Sin(bu * Mathf.PI * 2f) * 0.7f; _tNd = -0.3f; break;  // scans the skyline, chin up
        }
        Spring(ref _sw, ref _swV, _tSw, 2.2f, dt);
        Spring(ref _tl, ref _tlV, _tTl, 3.0f, dt);
        Spring(ref _yw, ref _ywV, _tYw, 3.4f, dt);
        Spring(ref _nd, ref _ndV, _tNd, _beat == 3 && acting ? 9f : 3.2f, dt);
        // hair lags behind head motion
        Spring(ref _hr, ref _hrV, -(_ywV * 0.35f + _tlV * 0.05f + _swV * 0.2f), 4f, dt);

        _phase += dt * _breathRate * 1.55f;                       // ~4 s breathing cycle at rest
        _br = (0.5f + 0.5f * Mathf.Sin(_phase)) * _breathAmp;

        p.breath = _br; p.sway = _sw; p.tilt = _tl; p.yaw = _yw; p.nod = _nd; p.hair = Mathf.Clamp(_hr, -1f, 1f);
        p.SetVerticesDirty();
        var gp = _glow as HeroPuppet;
        if (gp != null)
        {
            gp.breath = p.breath; gp.sway = p.sway; gp.tilt = p.tilt; gp.yaw = p.yaw; gp.nod = p.nod; gp.hair = p.hair;
            gp.neckV = p.neckV; gp.SetVerticesDirty();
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
        var tex = Resources.Load<Texture2D>("Characters/" + set + "_0");
        if (rimGlow)
        {
            _idleTex  = Resources.Load<Texture2D>("Characters/menu_" + set + "_idle");
            _cheerTex = Resources.Load<Texture2D>("Characters/menu_" + set + "_cheer");
            if (_idleTex != null) { tex = _idleTex; _nextCheer = Time.unscaledTime + 3.5f; _cheerUntil = -1f; }
            if (_img is HeroPuppet hp) hp.neckV = set == "hoodie" ? 0.71f : 0.77f;   // chin height per art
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
