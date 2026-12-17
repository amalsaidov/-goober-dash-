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
        var go = new GameObject("RimGlow", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(transform.parent, false);
        go.transform.SetSiblingIndex(transform.GetSiblingIndex());   // render just BEHIND the hero
        _glow = go.GetComponent<RawImage>();
        _glow.color = glowColor;
        _glow.raycastTarget = false;
    }

    void Update()
    {
        int c = Mathf.Max(0, CharacterRunner.PlayerChoice);
        if (c != _shown) Refresh();
        if (rimGlow && _idleTex != null) Animate();
    }

    void Animate()
    {
        var rt = _img.rectTransform;
        if (float.IsNaN(_baseY)) _baseY = rt.anchoredPosition.y;
        float t = Time.unscaledTime;
        bool cheering = t < _cheerUntil;
        if (!cheering && t >= _nextCheer)
        {
            // Kris: stand & breathe; every 5–10 s do ONE action, a different one each time
            int prev = _action; do { _action = Random.Range(0, 5); } while (_action == prev);
            _cheerUntil = t + ACT; _nextCheer = t + ACT + Random.Range(5f, 10f); cheering = true;
            SetTex(_action == 0 && _cheerTex != null ? _cheerTex : _idleTex);
        }
        else if (!cheering && _img.texture != _idleTex) SetTex(_idleTex);

        float u = cheering ? Mathf.Clamp01((t - (_cheerUntil - ACT)) / ACT) : 0f;   // 0..1 progress
        float env = Mathf.Sin(u * Mathf.PI);                                       // ease in/out
        float y = 0f, sx = 1f, sy = 1f, rot = 0f, flip = 1f;
        if (!cheering)
        {
            float b = Mathf.Sin(t * 2.1f) * 0.014f;            // breathing
            sx = 1f - b * 0.4f; sy = 1f + b; rot = Mathf.Sin(t * 1.2f) * 0.8f;
        }
        else switch (_action)
        {
            case 0: y = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)) * 30f; break;                               // cheer: 2 hops
            case 1: { float h = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)); y = h * 22f; sy = 1f + (h - 0.5f) * 0.06f; sx = 2f - sy; break; } // bouncy triple hop
            case 2: sy = 1f + env * 0.07f; sx = 1f - env * 0.03f; rot = Mathf.Sin(u * Mathf.PI * 2f) * 3f; break;               // big stretch
            case 3: rot = Mathf.Sin(u * Mathf.PI * 2f) * 6f * env; break;                                    // look around
            case 4: y = env * 60f; flip = Mathf.Cos(u * Mathf.PI * 2f); sy = 1f + env * 0.04f; break;                   // jump-turn
        }
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, _baseY + y);
        rt.localScale = new Vector3(sx * (Mathf.Abs(flip) < 0.08f ? 0.08f * Mathf.Sign(flip + 1e-4f) : flip), sy, 1f);
        rt.localRotation = Quaternion.Euler(0f, 0f, rot);
        if (_glow != null)
        {
            var g = _glow.rectTransform;
            g.anchoredPosition = rt.anchoredPosition; g.localScale = rt.localScale; g.localRotation = rt.localRotation;
            var gc = _glow.color; gc.a = glowColor.a * (0.75f + 0.25f * Mathf.Sin(t * 2.6f)); _glow.color = gc;
        }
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
