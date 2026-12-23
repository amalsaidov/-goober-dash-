using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// U65: PLAY → hub transition. A lacquer curtain with a flurry of sakura petals on both edges sweeps in from the left
/// (0.3 s), the menu → hub swap happens behind it while «Ищем игроков...» shows, then the curtain sweeps out to the right
/// (0.3 s) revealing the hub. Never a black frame: the curtain is opaque and the swap only runs once it is fully closed.
/// Reduce motion = a short crossfade, no petals. Own overlay canvas (order 1000), blocks input while up.
public class PlayWipe : MonoBehaviour
{
    public static bool Active => _inst != null;
    static PlayWipe _inst;

    const float InT = 0.30f, OutT = 0.32f, MaxHold = 4f, MinHold = 0.45f;
    static readonly Color Top = new Color(0.141f, 0.169f, 0.235f), Bot = new Color(0.051f, 0.067f, 0.098f);   // Q2: C3e dark, no pink
    static readonly Color PetalA = new Color(1f, 0.824f, 0.227f), PetalB = new Color(1f, 0.94f, 0.75f), PetalC = new Color(0.93f, 0.64f, 0.16f);

    RectTransform _root, _curtain, _center;
    CanvasGroup _cg, _centerCg;
    Text _label;
    string _base;
    bool _release, _reduce;
    readonly List<(RectTransform rt, float baseX, float baseY, float phase, float spin, float drift)> _petals = new List<(RectTransform, float, float, float, float, float)>();
    readonly List<RectTransform> _flower = new List<RectTransform>();

    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;

    /// Starts the wipe; <paramref name="onCovered"/> runs once the screen is fully covered. False if one is already running.
    public static bool Run(Action onCovered)
    {
        if (_inst != null) return false;
        var go = new GameObject("PlayWipe");
        DontDestroyOnLoad(go);
        _inst = go.AddComponent<PlayWipe>();
        _inst.Build();
        _inst.StartCoroutine(_inst.Flow(onCovered));
        return true;
    }

    /// Called when the hub is ready behind the curtain → sweep out.
    public static void Release() { if (_inst != null) _inst._release = true; }

    /// Change the caption (e.g. «Готовим трассу» for solo modes). Dots are animated.
    public static void SetText(string en, string ru) { if (_inst != null) _inst._base = Ru ? ru : en; }

    void Build()
    {
        _reduce = Opts.ReduceMotion;
        _base = Ru ? "Ищем игроков" : "Finding players";
        var cv = gameObject.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 1000;
        var cs = gameObject.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 1f;
        gameObject.AddComponent<GraphicRaycaster>();
        _root = (RectTransform)transform;
        _cg = gameObject.AddComponent<CanvasGroup>(); _cg.blocksRaycasts = true;

        // curtain: a vertical lacquer gradient, wider than the screen; its children (petals) ride its two edges
        _curtain = Rt("Curtain", _root);
        _curtain.anchorMin = new Vector2(0, 0); _curtain.anchorMax = new Vector2(1, 1); _curtain.pivot = new Vector2(0, 0.5f);
        _curtain.sizeDelta = new Vector2(40f, 0);   // always screen width + 40, whatever the aspect
        var img = _curtain.gameObject.AddComponent<RawImage>(); img.texture = Gradient(); img.raycastTarget = true;

        // centre: spinning five-petal flower + caption (fades on its own, does not slide)
        _center = Rt("Center", _root);
        _center.anchorMin = _center.anchorMax = new Vector2(0.5f, 0.5f); _center.sizeDelta = new Vector2(900, 360);
        _centerCg = _center.gameObject.AddComponent<CanvasGroup>(); _centerCg.alpha = 0; _centerCg.blocksRaycasts = false;
        var fl = Rt("Flower", _center); fl.anchoredPosition = new Vector2(0, 70); fl.sizeDelta = new Vector2(150, 150);
        for (int i = 0; i < 5; i++)
        {
            var p = Rt("P" + i, fl); p.sizeDelta = new Vector2(52, 72); p.pivot = new Vector2(0.5f, 0f);
            p.localEulerAngles = new Vector3(0, 0, i * 72f);
            var pi = p.gameObject.AddComponent<Image>(); pi.sprite = PetalSprite(); pi.color = i % 2 == 0 ? PetalA : PetalB; pi.raycastTarget = false;
            _flower.Add(p);
        }
        var core = Rt("Core", fl); core.sizeDelta = new Vector2(30, 30);
        var ci = core.gameObject.AddComponent<Image>(); ci.sprite = Dot(); ci.color = new Color(1f, 0.82f, 0.30f); ci.raycastTarget = false;

        var lt = Rt("Label", _center); lt.anchoredPosition = new Vector2(0, -70); lt.sizeDelta = new Vector2(900, 90);
        _label = lt.gameObject.AddComponent<Text>(); _label.font = UIKit.Font(); _label.fontSize = 60; _label.alignment = TextAnchor.MiddleCenter;
        _label.color = UIKit.Cream; _label.raycastTarget = false; _label.horizontalOverflow = HorizontalWrapMode.Overflow;
        var sh = lt.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.45f); sh.effectDistance = new Vector2(0, -4);
        _label.text = _base;

        if (_reduce) return;
        // petal flurries on both edges of the curtain (positions relative to the curtain's own edge)
        var rnd = new System.Random(7);
        for (int edge = 0; edge < 2; edge++)
            for (int i = 0; i < 56; i++)
            {
                var p = Rt("Petal", _curtain);
                float s = 34f + (float)rnd.NextDouble() * 40f;
                p.sizeDelta = new Vector2(s * 0.72f, s);
                var pi = p.gameObject.AddComponent<Image>(); pi.sprite = PetalSprite(); pi.raycastTarget = false;
                int c = rnd.Next(3); pi.color = c == 0 ? PetalA : c == 1 ? PetalB : PetalC;
                float y = (float)rnd.NextDouble();                      // 0..1 of the height
                float off = (float)(rnd.NextDouble() * rnd.NextDouble()) * 260f;   // clustered near the edge
                p.anchorMin = p.anchorMax = new Vector2(edge, y);      // edge 0 = trailing (left), 1 = leading (right)
                float bx = edge == 1 ? off - 30f : -off + 30f;
                _petals.Add((p, bx, 0, (float)rnd.NextDouble() * 6.28f, ((float)rnd.NextDouble() - 0.5f) * 540f, 10f + (float)rnd.NextDouble() * 26f));
            }
    }

    IEnumerator Flow(Action onCovered)
    {
        float edge = 300f;                       // petal fringe beyond the curtain body
        Canvas.ForceUpdateCanvases();
        float W = WNow();
        if (!_reduce) Sfx.Play("whoosh", 0.55f);
        // cover: curtain's left edge travels from -(W+40+edge) to -20 (screen fully covered, fringe off-screen right)
        float t = 0;
        float x0 = -(W + 40f + edge), x1 = -20f;
        if (_reduce) { _curtain.anchoredPosition = new Vector2(x1, 0); _cg.alpha = 0; }
        while (t < InT)
        {
            t += Time.unscaledDeltaTime; float k = Mathf.Clamp01(t / InT);
            W = WNow(); x0 = -(W + 40f + edge);
            if (_reduce) _cg.alpha = Mathf.Clamp01(t / 0.12f);
            else _curtain.anchoredPosition = new Vector2(Mathf.Lerp(x0, x1, 1f - Mathf.Pow(1f - k, 3f)), 0);
            _centerCg.alpha = Mathf.Clamp01((k - 0.55f) / 0.45f);
            Tick(t);
            yield return null;
        }
        _cg.alpha = 1; _curtain.anchoredPosition = new Vector2(x1, 0); _centerCg.alpha = 1;
        yield return null;                      // one fully-covered frame drawn before the swap
        try { onCovered?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        float hold = 0;
        while ((!_release || hold < MinHold) && hold < MaxHold) { hold += Time.unscaledDeltaTime; t += Time.unscaledDeltaTime; Tick(t); yield return null; }
        Debug.Log($"[PlayWipe] hold {hold:0.00}s released={_release}");
        // reveal: keep travelling right; the trailing petal fringe sweeps across last
        float t2 = 0, x2 = W + edge;
        if (!_reduce) Sfx.Play("whoosh", 0.4f);
        while (t2 < OutT)
        {
            t2 += Time.unscaledDeltaTime; t += Time.unscaledDeltaTime; float k = Mathf.Clamp01(t2 / OutT);
            x2 = WNow() + edge;
            if (_reduce) _cg.alpha = 1f - Mathf.Clamp01(t2 / 0.12f);
            else _curtain.anchoredPosition = new Vector2(Mathf.Lerp(x1, x2, k * k * k), 0);
            _centerCg.alpha = 1f - Mathf.Clamp01(k / 0.35f);
            Tick(t);
            yield return null;
        }
        _inst = null;
        Destroy(gameObject);
    }

    float WNow()
    {
        float w = _root.rect.width;
        if (w < 200f) w = Screen.height > 0 ? 1080f * Screen.width / (float)Screen.height : 1920f;   // canvas not laid out yet (match height)
        return w;
    }

    void Tick(float t)
    {
        int dots = 1 + (int)(t * 3f) % 3;
        _label.text = _base + new string('.', dots) + new string(' ', 3 - dots);
        if (_flower.Count > 0) _flower[0].parent.localEulerAngles = new Vector3(0, 0, -t * 90f);
        if (_flower.Count > 0) { float b = 1f + 0.06f * Mathf.Sin(t * 6f); _flower[0].parent.localScale = new Vector3(b, b, 1); }
        for (int i = 0; i < _petals.Count; i++)
        {
            var p = _petals[i];
            p.rt.anchoredPosition = new Vector2(p.baseX + Mathf.Sin(t * 3.1f + p.phase) * p.drift, Mathf.Cos(t * 2.3f + p.phase) * p.drift * 1.4f);
            p.rt.localEulerAngles = new Vector3(0, 0, p.phase * 57f + t * p.spin);
            float sx = Mathf.Cos(t * 4f + p.phase);              // flutter: squash on X (a turn, not a mirror of a character)
            p.rt.localScale = new Vector3(0.35f + 0.65f * Mathf.Abs(sx), 1f, 1f);
        }
    }

    static RectTransform Rt(string n, Transform parent)
    {
        var go = new GameObject(n, typeof(RectTransform)); go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Texture2D _grad;
    static Texture2D Gradient()
    {
        if (_grad != null) return _grad;
        const int H = 64; _grad = new Texture2D(1, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "wipe_grad" };
        for (int y = 0; y < H; y++) _grad.SetPixel(0, y, Color.Lerp(Bot, Top, y / (H - 1f)));
        _grad.Apply(); return _grad;
    }

    static Sprite _petal, _dot;
    /// Procedural sakura petal: rounded teardrop, base at the bottom, small notch at the tip, soft vein shading.
    static Sprite PetalSprite()
    {
        if (_petal != null) return _petal;
        const int W = 48, H = 64, SS = 3;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "wipe_petal" };
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int hit = 0;
                for (int sy = 0; sy < SS; sy++)
                    for (int sx = 0; sx < SS; sx++)
                    {
                        float u = ((x + (sx + 0.5f) / SS) / W) * 2f - 1f;   // -1..1
                        float v = (y + (sy + 0.5f) / SS) / H;                // 0 base .. 1 tip
                        float half = 0.98f * Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.75f)) * (v < 0.12f ? v / 0.12f * 0.6f + 0.4f : 1f);
                        bool inside = Mathf.Abs(u) < half && v < 0.995f;
                        if (v > 0.80f && Mathf.Abs(u) < (v - 0.80f) * 1.3f) inside = false;   // notch
                        if (inside) hit++;
                    }
                float a = hit / (float)(SS * SS);
                float uu = (x + 0.5f) / W * 2f - 1f, vv = (y + 0.5f) / H;
                float shade = 1f - 0.10f * Mathf.Clamp01(1f - Mathf.Abs(uu) * 6f) * vv - 0.12f * (1f - vv);
                px[y * W + x] = new Color(shade, shade, shade, a);
            }
        tex.SetPixels(px); tex.Apply();
        _petal = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 100f);
        return _petal;
    }

    static Sprite Dot()
    {
        if (_dot != null) return _dot;
        const int N = 32; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "wipe_dot" };
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f));
            tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(N / 2f - d)));
        }
        tex.Apply(); _dot = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        return _dot;
    }
}
