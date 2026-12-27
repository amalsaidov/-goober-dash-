using UnityEngine;
using UnityEngine.UI;

/// UI 2.0 U57: in the first 2 touch races a ghost thumb taps over JUMP («тап») and over DASH (was a double tap «тап-тап» until the double dash was removed, KRIS 12-27).
/// Each hint fades out after the player has used that button 3 times (saved), and all hints stop after 2 races
/// (a "race" = controls on screen ≥ 8 s). The thumbs are children of the buttons, so they follow the custom layout,
/// size % and left-hand mirror. ?touchhint=1 forces them on again (review), ?touchhint=0 never shows them.
public class TouchHints : MonoBehaviour
{
    const string KRaces = "th_races", KJump = "th_jump", KDash = "th_dash";
    const int Races = 2, Uses = 3;

    class Hint { public RectTransform root; public CanvasGroup cg; public RectTransform thumb, ring; public Image ringImg; public Text label; public bool dbl; public float alpha; }
    Hint _jump, _dash;
    TouchControlsOverlay _tc;
    int _j0, _d0; float _shownFor; bool _session, _counted;
    static Texture2D _thumbTex, _ringTex;
    static int _force = -2;
    static int Force { get { if (_force == -2) { var u = Application.absoluteURL ?? ""; _force = u.Contains("touchhint=1") ? 1 : u.Contains("touchhint=0") ? 0 : -1; } return _force; } }

    void Awake()
    {
        _tc = GetComponent<TouchControlsOverlay>();
        if (Force == 1) { PlayerPrefs.DeleteKey(KRaces); PlayerPrefs.DeleteKey(KJump); PlayerPrefs.DeleteKey(KDash); }
    }

    static bool Ru => OptsText.Ru;


    void Update()
    {
        if (_tc == null) return;
        bool paused = PauseManager.Instance != null && PauseManager.Instance.IsPaused;
        bool on = _tc.ControlsShown && TouchControlsOverlay.TouchMode && !paused;
        if (on && !_session)
        {   // a new stretch of racing
            _session = true; _counted = false; _shownFor = 0f;
            _j0 = TouchControlsOverlay.JumpTaps; _d0 = TouchControlsOverlay.DashTaps;
        }
        else if (!on && _session && !_tc.ControlsShown) { _session = false; Save(); }
        if (on) _shownFor += Time.unscaledDeltaTime;
        if (_session && !_counted && _shownFor >= 8f && Force != 1)
        { _counted = true; PlayerPrefs.SetInt(KRaces, PlayerPrefs.GetInt(KRaces, 0) + 1); }

        int ju = PlayerPrefs.GetInt(KJump, 0) + (_session ? TouchControlsOverlay.JumpTaps - _j0 : 0);
        int du = PlayerPrefs.GetInt(KDash, 0) + (_session ? TouchControlsOverlay.DashTaps - _d0 : 0);
        bool racesLeft = Force == 1 || PlayerPrefs.GetInt(KRaces, 0) < Races || (_session && _counted && PlayerPrefs.GetInt(KRaces, 0) == Races);
        Drive(ref _jump, "Jump", false, on && Force != 0 && racesLeft && ju < Uses);
        Drive(ref _dash, "Dash", false,   /* KRIS 12-27 11:4x: one dash charge → single tap */ on && Force != 0 && racesLeft && du < Uses);
        if (_session && (ju >= Uses || du >= Uses)) Save();
    }

    /// fold this session's taps into the saved counters (capped)
    void Save()
    {
        int jt = TouchControlsOverlay.JumpTaps - _j0, dt = TouchControlsOverlay.DashTaps - _d0;
        if (jt <= 0 && dt <= 0) return;
        PlayerPrefs.SetInt(KJump, Mathf.Min(Uses, PlayerPrefs.GetInt(KJump, 0) + Mathf.Max(0, jt)));
        PlayerPrefs.SetInt(KDash, Mathf.Min(Uses, PlayerPrefs.GetInt(KDash, 0) + Mathf.Max(0, dt)));
        _j0 = TouchControlsOverlay.JumpTaps; _d0 = TouchControlsOverlay.DashTaps;
        PlayerPrefs.Save();
    }

    void Drive(ref Hint h, string btn, bool dbl, bool want)
    {
        var b = _tc.Btn(btn);
        if (b == null || !b.gameObject.activeInHierarchy) want = false;
        if (h == null) { if (!want) return; h = Build(b, dbl); }
        float target = want ? 1f : 0f;
        h.alpha = Mathf.MoveTowards(h.alpha, target, Time.unscaledDeltaTime / (want ? 0.3f : 0.4f));
        h.cg.alpha = h.alpha * 0.9f;
        bool vis = h.alpha > 0.001f;
        if (h.root.gameObject.activeSelf != vis) h.root.gameObject.SetActive(vis);
        if (!vis) return;
        h.label.text = dbl ? (Ru ? "тап-тап" : "tap-tap") : (Ru ? "тап" : "tap");
        Animate(h, b.rect.width);
    }

    static void Animate(Hint h, float size)
    {
        // 1.4 s cycle: thumb hovers, presses (twice for DASH), ring pulses out from each press
        const float Cycle = 1.4f;
        float t = Mathf.Repeat(Time.unscaledTime, Cycle);
        float press = PressCurve(t, 0.35f) + (h.dbl ? PressCurve(t, 0.62f) : 0f);
        if (Opts.ReduceMotion) press = 0.5f;
        Vector2 rest = new Vector2(size * 0.22f, -size * 0.20f), down = new Vector2(size * 0.05f, -size * 0.02f);
        h.thumb.anchoredPosition = Vector2.Lerp(rest, down, press);
        h.thumb.localScale = Vector3.one * Mathf.Lerp(1.0f, 0.9f, press);
        float rt = Mathf.Max(RingT(t, 0.40f), h.dbl ? RingT(t, 0.67f) : -1f);
        bool ringOn = rt >= 0f && rt < 1f && !Opts.ReduceMotion;
        h.ring.gameObject.SetActive(ringOn);
        if (ringOn)
        {
            h.ring.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.15f, rt);
            h.ringImg.color = new Color(1f, 1f, 1f, (1f - rt) * 0.85f);
        }
    }
    static float PressCurve(float t, float at) { float d = Mathf.Abs(t - at); return d > 0.12f ? 0f : 1f - d / 0.12f; }
    static float RingT(float t, float at) { float d = t - at; return d < 0f ? -1f : d / 0.45f; }

    Hint Build(RectTransform b, bool dbl)
    {
        float size = b.rect.width;
        var h = new Hint { dbl = dbl };
        var root = new GameObject("TC_Hint", typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(b, false);
        h.root = (RectTransform)root.transform; h.root.anchorMin = Vector2.zero; h.root.anchorMax = Vector2.one; h.root.offsetMin = h.root.offsetMax = Vector2.zero;
        h.cg = root.GetComponent<CanvasGroup>(); h.cg.blocksRaycasts = false; h.cg.interactable = false; h.cg.alpha = 0f;

        var ring = new GameObject("Ring", typeof(RectTransform), typeof(Image)); ring.transform.SetParent(root.transform, false);
        h.ring = (RectTransform)ring.transform; h.ring.sizeDelta = new Vector2(size, size);
        h.ringImg = ring.GetComponent<Image>(); h.ringImg.sprite = Spr(RingTex()); h.ringImg.raycastTarget = false;

        var th = new GameObject("Thumb", typeof(RectTransform), typeof(Image)); th.transform.SetParent(root.transform, false);
        h.thumb = (RectTransform)th.transform; h.thumb.sizeDelta = new Vector2(size * 0.46f, size * 0.70f);
        h.thumb.pivot = new Vector2(0.5f, 0.82f);   // the pad of the thumb sits on the button centre when pressed
        h.thumb.localRotation = Quaternion.Euler(0, 0, 24f);
        var ti = th.GetComponent<Image>(); ti.sprite = Spr(ThumbTex()); ti.raycastTarget = false; ti.color = new Color(1f, 1f, 1f, 0.78f);

        var lg = new GameObject("Label", typeof(RectTransform), typeof(Text)); lg.transform.SetParent(root.transform, false);
        var lr = (RectTransform)lg.transform; lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 1f); lr.pivot = new Vector2(0.5f, 0f);
        lr.anchoredPosition = new Vector2(0, 12);
        // combat slice 1: the ATTACK button now sits above DASH → the DASH hint goes to its left side
        if (b.name.EndsWith("Dash")) { lr.anchorMin = lr.anchorMax = new Vector2(0f, 0.5f); lr.pivot = new Vector2(1f, 0.5f); lr.anchoredPosition = new Vector2(-10f, 0f); }   // DASH: above its charge pips lr.sizeDelta = new Vector2(220, 44);
        h.label = lg.GetComponent<Text>(); h.label.font = UIKit.Font(); h.label.fontSize = 32; h.label.fontStyle = FontStyle.BoldAndItalic;
        h.label.alignment = TextAnchor.LowerCenter; h.label.color = new Color(1f, 0.96f, 0.86f, 1f); h.label.raycastTarget = false;
        h.label.horizontalOverflow = HorizontalWrapMode.Overflow;
        var ol = lg.AddComponent<Outline>(); ol.effectColor = new Color(0.10f, 0.04f, 0.12f, 0.85f); ol.effectDistance = new Vector2(2, -2);
        root.SetActive(false);
        return h;
    }

    static Sprite Spr(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);

    /// soft white thumb silhouette (rounded capsule, wider pad at the top) with a lighter nail, drawn once
    static Texture2D ThumbTex()
    {
        if (_thumbTex != null) return _thumbTex;
        const int W = 96, H = 144;
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W, v = (y + 0.5f) / H;          // v = 1 at the tip
                float half = Mathf.Lerp(0.36f, 0.44f, Mathf.Clamp01((v - 0.2f) / 0.5f));
                float cy = 0.70f, r = 0.44f;
                float d;                                                // signed distance-ish in u units
                if (v > cy) d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - cy) * (v - cy) * 0.44f) - r;
                else d = Mathf.Abs(u - 0.5f) - half;
                float a = Mathf.Clamp01(0.5f - d * W * 0.9f);
                a *= Mathf.Clamp01(v * 5f);                             // fade out at the base (no hard wrist edge)
                // nail: rounded rect near the tip
                float nu = (u - 0.5f) / 0.22f, nv = (v - 0.80f) / 0.12f;
                bool nail = nu * nu + nv * nv * nv * nv < 1f;
                byte g = (byte)(nail ? 255 : 236);
                byte bb = (byte)(nail ? 255 : 228);
                byte al = (byte)(a * (nail ? 255 : 215));
                px[y * W + x] = new Color32(255, g, bb, al);
            }
        // dark rim so it reads on bright skies
        var outp = (Color32[])px.Clone();
        for (int y = 1; y < H - 1; y++)
            for (int x = 1; x < W - 1; x++)
            {
                int i = y * W + x; if (px[i].a > 40) continue;
                int m = Mathf.Max(Mathf.Max(px[i - 1].a, px[i + 1].a), Mathf.Max(px[i - W].a, px[i + W].a));
                if (m > 60) outp[i] = new Color32(40, 20, 50, (byte)(m * 0.55f));
            }
        t.SetPixels32(outp); t.Apply(false, true);
        return _thumbTex = t;
    }

    static Texture2D RingTex()
    {
        if (_ringTex != null) return _ringTex;
        const int S = 128;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = x + 0.5f - S / 2f, dy = y + 0.5f - S / 2f, r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(r - (S / 2f - 6f)) / 4f);
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        t.SetPixels32(px); t.Apply(false, true);
        return _ringTex = t;
    }
}
