using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

/// <summary>
/// Self-contained, decoupled intro overlay for Goober Dash.
///
/// Contract:
///   - Add this MonoBehaviour to ANY GameObject in the scene. It self-runs.
///   - On Start() it builds its OWN fullscreen ScreenSpaceOverlay Canvas
///     (sortingOrder 1000) plus an EventSystem (only if none exists).
///   - Plays a short (~1.7s) elegant intro: navy BG + vignette, a cute goober
///     blob bounce/squash, the "GOOBER DASH" title fading + scaling in (gold +
///     soft dark outline), and the "RACE · JUMP · WIN" subtitle.
///   - Skippable with any key / mouse click / touch.
///   - On finish or skip it fades the overlay out (~0.3s), Destroys the overlay
///     canvas, then Destroys this component — revealing whatever is behind it.
///
/// It depends on NOTHING else in the scene and never throws if UIManager / menu
/// objects are absent. Hook it with a single line, e.g. in SceneSetup:
///     new GameObject("GooberIntro").AddComponent&lt;SplashController&gt;();
/// </summary>
public class SplashController : MonoBehaviour
{
    // ── Palette (from shared design spec) ───────────────────────────────────
    static readonly Color BG_DEEP   = new Color(0.039f, 0.055f, 0.102f);   // #0A0E1A
    static readonly Color ACCENT    = new Color(0.231f, 0.510f, 0.965f);   // #3B82F6
    static readonly Color GOLD       = new Color(1.000f, 0.780f, 0.051f);   // #FFC70D
    static readonly Color TEXT_SECOND = new Color(0.624f, 0.690f, 0.800f);  // #9FB0CC

    // ── Timeline (unscaled seconds) ─────────────────────────────────────────
    const float BG_START = 0.00f, BG_END = 0.30f;
    const float VIG_START = 0.20f, VIG_END = 0.60f;
    const float BLOB_START = 0.15f, BLOB_END = 0.85f;
    const float TITLE_START = 0.55f, TITLE_END = 1.10f;
    const float SUB_START = 0.95f, SUB_END = 1.40f;
    const float HOLD_UNTIL = 1.75f;
    const float FADE_OUT = 0.30f;

    // ── Built UI references ──────────────────────────────────────────────────
    GameObject _root;
    CanvasGroup _rootCg;
    Image _bg;
    Image _vig;
    RectTransform _blobRt;
    float _blobBaseY;
    Text _title;
    RectTransform _titleRt;
    Text _subtitle;

    bool _finishing;

    // Session guard: the intro plays only ONCE per app/play session, so it does
    // not replay every time the game scene reloads (e.g. returning from editor).
    static bool _shown;
    /// U76: true once the intro is gone and the menu is revealed (deep links open screens only after this)
    public static bool Done { get; private set; }

    void Start()
    {
        if (_shown)
        {
            // Already played this session (e.g. we returned from the map editor / community
            // maps). The onboarding panel is a full-screen raycast blocker that only Finish()
            // ever hides — so dismiss it here, or the main menu stays unclickable.
            UIManager.Instance?.ShowMainMenu();
            var ob = GameObject.Find("OnboardingPanel");
            if (ob != null) ob.SetActive(false);
            Done = true;
            Destroy(this);
            return;
        }
        _shown = true;

        Build();
        StartCoroutine(RunIntro());
    }

    void Update()
    {
        if (_finishing) return;

        bool pressed =
            (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);

        if (pressed)
            StartCoroutine(Finish());
    }

    // ── Build the overlay ────────────────────────────────────────────────────
    void Build()
    {
        // Root canvas (its own, covers everything).
        _root = new GameObject("GooberIntroOverlay");
        _root.transform.SetParent(transform, false);

        var canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        var scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        _root.AddComponent<GraphicRaycaster>();

        _rootCg = _root.AddComponent<CanvasGroup>();
        _rootCg.alpha = 1f;
        _rootCg.blocksRaycasts = true;

        // EventSystem only if none exists (new Input System module).
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        // Background (full stretch) — starts transparent, fades to navy.
        _bg = NewImage("BG", _root.transform);
        Stretch(_bg.rectTransform);
        _bg.sprite = null;
        _bg.color = new Color(BG_DEEP.r, BG_DEEP.g, BG_DEEP.b, 0f);

        // Vignette (full stretch) — dark edges, transparent center.
        _vig = NewImage("Vignette", _root.transform);
        Stretch(_vig.rectTransform);
        _vig.sprite = MakeVignetteSprite(256);
        _vig.color = new Color(1f, 1f, 1f, 0f);

        // Goober blob — rounded white sprite tinted bright accent.
        _blob = NewImage("Goober", _root.transform);
        var blobSprite = MakeRoundedSprite(128, 34f);
        _blob.sprite = blobSprite;
        _blob.color = ACCENT;
        _blobRt = _blob.rectTransform;
        _blobRt.anchorMin = _blobRt.anchorMax = new Vector2(0.5f, 0.5f);
        _blobRt.pivot = new Vector2(0.5f, 0.5f);
        _blobRt.sizeDelta = new Vector2(180f, 180f);
        _blobBaseY = -20f;
        _blobRt.anchoredPosition = new Vector2(0f, _blobBaseY);
        _blobRt.localScale = Vector3.zero;

        // Two little eyes so the blob reads as a cute "goober".
        AddEye(_blobRt, -34f);
        AddEye(_blobRt, 34f);

        // Title.
        _title = NewText("Title", _root.transform, "SAKURA DASH", 120, FontStyle.Bold, GOLD);
        _titleRt = _title.rectTransform;
        _titleRt.anchorMin = _titleRt.anchorMax = new Vector2(0.5f, 0.5f);
        _titleRt.pivot = new Vector2(0.5f, 0.5f);
        _titleRt.sizeDelta = new Vector2(1600f, 220f);
        _titleRt.anchoredPosition = new Vector2(0f, 180f);
        _titleRt.localScale = new Vector3(0.7f, 0.7f, 1f);
        var outline = _title.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.55f);
        outline.effectDistance = new Vector2(3f, -3f);
        SetAlpha(_title, 0f);

        // Subtitle.
        _subtitle = NewText("Subtitle", _root.transform, "RACE  ·  JUMP  ·  WIN", 32, FontStyle.Bold, TEXT_SECOND);
        var sRt = _subtitle.rectTransform;
        sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f, 0.5f);
        sRt.pivot = new Vector2(0.5f, 0.5f);
        sRt.sizeDelta = new Vector2(1200f, 60f);
        sRt.anchoredPosition = new Vector2(0f, -180f);
        SetAlpha(_subtitle, 0f);
    }

    Image _blob;

    void AddEye(RectTransform parent, float x)
    {
        var eye = NewImage("Eye", parent);
        eye.sprite = MakeRoundedSprite(32, 15f); // near-circle
        eye.color = BG_DEEP;
        var rt = eye.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(26f, 26f);
        rt.anchoredPosition = new Vector2(x, 18f);
    }

    // ── Intro timeline ────────────────────────────────────────────────────────
    IEnumerator RunIntro()
    {
        float t = 0f;
        while (t < HOLD_UNTIL)
        {
            if (_finishing) yield break;
            t += Time.unscaledDeltaTime;
            Apply(t);
            yield return null;
        }
        Apply(HOLD_UNTIL);

        if (!_finishing)
            yield return StartCoroutine(Finish());
    }

    void Apply(float t)
    {
        // Background fade.
        float bg = Span(t, BG_START, BG_END);
        _bg.color = new Color(BG_DEEP.r, BG_DEEP.g, BG_DEEP.b, bg);

        // Vignette fade.
        float vg = Span(t, VIG_START, VIG_END);
        _vig.color = new Color(1f, 1f, 1f, vg);

        // Blob: EaseOutBack pop-in, then a gentle decaying bounce/squash.
        float bp = Span(t, BLOB_START, BLOB_END);
        float pop = Mathf.Max(0f, EaseOutBack(bp));
        float t2 = Mathf.Max(0f, t - BLOB_END);
        float decay = Mathf.Exp(-t2 * 2.2f);
        float squash = Mathf.Sin(t2 * 6f) * 0.045f * decay;
        float sx = pop * (1f - squash);
        float sy = pop * (1f + squash);
        _blobRt.localScale = new Vector3(sx, sy, 1f);
        _blobRt.anchoredPosition = new Vector2(0f, _blobBaseY + Mathf.Sin(t2 * 6f) * 10f * decay);

        // Title: fade + EaseOutBack scale from 0.7.
        float tp = Span(t, TITLE_START, TITLE_END);
        SetAlpha(_title, tp);
        float ts = Mathf.LerpUnclamped(0.7f, 1f, EaseOutBack(tp));
        _titleRt.localScale = new Vector3(ts, ts, 1f);

        // Subtitle: simple fade.
        SetAlpha(_subtitle, Span(t, SUB_START, SUB_END));
    }

    // ── Fade out + tear down ───────────────────────────────────────────────────
    IEnumerator Finish()
    {
        if (_finishing) yield break;
        _finishing = true;
        if (_rootCg != null) _rootCg.blocksRaycasts = false;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / FADE_OUT;
            if (_rootCg != null) _rootCg.alpha = Mathf.Clamp01(1f - t);
            yield return null;
        }

        if (_root != null) Destroy(_root);

        // Reveal the game. The onboarding/title panel ("TAP TO START") sits ON TOP of
        // the main menu and nothing else hides it — so do it here. Runs after the intro
        // auto-finishes (HOLD_UNTIL) OR on tap, so the menu is always reachable, in
        // builds too, even if pointer input is flaky. Done by name so it works no matter
        // which SplashController instance (onboarding vs manager) actually ran.
        UIManager.Instance?.ShowMainMenu();
        var ob = GameObject.Find("OnboardingPanel");
        if (ob != null) ob.SetActive(false);
        Done = true;

        Destroy(this);
    }

    // ── UI factory helpers ──────────────────────────────────────────────────────
    static Image NewImage(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    static Text NewText(string name, Transform parent, string content, int size, FontStyle style, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.text = content;
        txt.fontSize = size;
        txt.fontStyle = style;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.color = color;
        txt.raycastTarget = false;
        return txt;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static void SetAlpha(Graphic g, float a)
    {
        var c = g.color;
        g.color = new Color(c.r, c.g, c.b, a);
    }

    // Normalized 0..1 progress of t within [start, end].
    static float Span(float t, float start, float end)
    {
        if (end <= start) return t >= end ? 1f : 0f;
        return Mathf.Clamp01((t - start) / (end - start));
    }

    // Overshoots by ~10% then settles at 1.
    static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    // ── Runtime sprite generation ────────────────────────────────────────────────
    // Rounded square (anti-aliased), white — tint via Image.color.
    static Sprite MakeRoundedSprite(int size, float radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var px = new Color32[size * size];
        float r = Mathf.Clamp(radius, 0f, size * 0.5f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fx = x + 0.5f;
                float fy = y + 0.5f;
                float dx = Mathf.Max(r - fx, fx - (size - r));
                float dy = Mathf.Max(r - fy, fy - (size - r));
                float a;
                if (dx > 0f && dy > 0f)
                {
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    a = Mathf.Clamp01(r - d + 0.5f);
                }
                else
                {
                    a = 1f;
                }
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    // Radial vignette: transparent center, soft black edges (texture is black with alpha).
    static Sprite MakeVignetteSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var px = new Color32[size * size];
        Vector2 c = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxD = c.magnitude;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c) / maxD; // 0 center .. 1 corner
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.45f) / 0.55f)) * 0.55f;
                px[y * size + x] = new Color32(0, 0, 0, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
