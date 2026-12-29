using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.Video;

/// D7 (Kris 23.12 16:52 "I want C3e!"): the lobby background IS the approved mockup's festival run — the C3e.mp4 scene
/// re-rendered from design/hybrid4/src/fest.py without any UI (6 s seamless loop, 1920x1080, 30 fps, top/bottom shade baked),
/// streamed from StreamingAssets/lobby/c3e.mp4 by a muted VideoPlayer into a RenderTexture and shown "cover" behind the
/// lobby chrome. Fallback: the still frame c3e_still.jpg (the C3e.png moment) until the first video frame arrives, when
/// the video fails / autoplay is blocked, and always with Reduce motion. Browsers that block autoplay get a retry on the
/// first tap. Sits where LobbyScene sat (right above MenuBackground, below scrim and panels).
public class LobbyVideo : MonoBehaviour
{
    public static LobbyVideo Instance;
    RawImage _still, _vid; VideoPlayer _vp; RenderTexture _rt; CanvasGroup _cg;
    bool _shown = true, _failed, _prepared;

    // KRIS 12-30 01:49 (1) «меню перестало быть анимационным»: see Plugins/WebGL/SakuraVideo.jslib. The page restarts a
    // paused loop from real gestures / when the page is shown again; here a watchdog checks that the video clock really
    // moves (Unity's isPlaying stays true when the BROWSER pauses the element) and kicks it; while the loop is dead the
    // still frame drifts slowly so the menu is never a frozen picture. ?vidlog=1 logs, ?vidtest=1 pauses the element
    // from the page every 12 s (review aid for the recovery).
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void SD_VideoHookJs();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void SD_VideoWantJs(int on);
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void SD_VideoKickJs();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int SD_VideoStateJs();
#else
    static void SD_VideoHookJs() { } static void SD_VideoWantJs(int on) { } static void SD_VideoKickJs() { } static int SD_VideoStateJs() => 0;
#endif
    static void Js(System.Action a) { try { a(); } catch { } }
    double _lastClock = -1; float _stall, _kickT, _dead01, _startT; int _kicks, _recovered; bool _want = true, _vlog;
    public static int Kicks, Recovered; public static bool Dead;
    void Want(bool on) { if (on == _want) return; _want = on; Js(() => SD_VideoWantJs(on ? 1 : 0)); }
    /// true while the loop should be running but its clock does not move
    void Watchdog()
    {
        float dt = Time.unscaledDeltaTime;
        double c = _vp != null && _prepared ? _vp.time : -1;
        bool moving = c >= 0 && System.Math.Abs(c - _lastClock) > 0.0005;
        _lastClock = c;
        if (moving)
        {
            if (_stall > 1.2f) { _recovered++; Recovered = _recovered; Debug.Log($"[LobbyVideo] running again after {_stall:F1} s (kicks {_kicks})"); }
            _stall = 0f;
        }
        else _stall += Mathf.Min(dt, 0.25f);
        Dead = _stall > 2.5f;
        if (_stall > 1.2f && (_kickT -= dt) <= 0f)
        {
            _kickT = 1.5f; _kicks++; Kicks = _kicks;
            Js(SD_VideoKickJs);
            if (_vp != null && _prepared && !_failed) _vp.Play();
            else if (_vp != null && !_prepared && !_failed && Time.unscaledTime - _startT > 10f) { _startT = Time.unscaledTime; _vp.Prepare(); }   // the first load hung: ask again
            if (_vlog || _kicks <= 3) Debug.Log($"[LobbyVideo] stalled {_stall:F1} s -> kick #{_kicks} (prepared {_prepared}, failed {_failed}, page state {SD_VideoStateJs()})");
        }
    }

    static string SA(string f)
    {
        var p = Application.streamingAssetsPath + "/lobby/" + f;
        return p.Contains("://") ? p : "file://" + p;
    }

    public static LobbyVideo Create(Transform canvasRoot, int sibling)
    {
        if (Instance != null) return Instance;
        var go = new GameObject("LobbyVideo", typeof(RectTransform));
        go.layer = canvasRoot.gameObject.layer;
        go.transform.SetParent(canvasRoot, false);
        go.transform.SetSiblingIndex(Mathf.Clamp(sibling, 0, canvasRoot.childCount - 1));
        var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        return go.AddComponent<LobbyVideo>();
    }

    void Awake()
    {
        Instance = this;
        _cg = gameObject.AddComponent<CanvasGroup>(); _cg.blocksRaycasts = false; _cg.interactable = false;
        var bg = new GameObject("bg", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(transform, false);
        var bi = bg.GetComponent<Image>(); bi.color = new Color32(11, 14, 21, 255); bi.raycastTarget = false; Full((RectTransform)bg.transform);
        // 16:9 frame that always covers the screen (crops the sides on 4:3, top/bottom on 19.5:9)
        var fit = new GameObject("fit", typeof(RectTransform), typeof(AspectRatioFitter)); fit.transform.SetParent(transform, false);
        var arf = fit.GetComponent<AspectRatioFitter>(); arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; arf.aspectRatio = 16f / 9f;
        _still = Img("still", fit.transform); _still.color = new Color(1, 1, 1, 0);
        _vid = Img("video", fit.transform); _vid.enabled = false;
        // U18 tilt parallax on phones. B12: only on touch devices — desktops have no sensor ("NotReadableError" in the console)
        if (UnityEngine.InputSystem.Touchscreen.current != null || Application.isMobilePlatform)
        { var acc = UnityEngine.InputSystem.Accelerometer.current; if (acc != null && !acc.enabled) UnityEngine.InputSystem.InputSystem.EnableDevice(acc); }
        _vlog = (Application.absoluteURL ?? "").Contains("vidlog=1");
        Js(SD_VideoHookJs);   // before the VideoPlayer makes its <video>
        StartCoroutine(LoadStill());
        if (!Opts.ReduceMotion) StartVideo();
    }
    /// U18: ±8 px parallax on mouse / tilt (frame scaled 1.016 so no edge shows) + a faint warm lantern-light flicker.
    /// Reduce motion or Settings › Parallax Off = still.
    void Ambient()
    {
        Vector2 want = Vector2.zero;
        if (!Opts.ReduceMotion && Opts.Parallax > 0)
        {
            var acc = UnityEngine.InputSystem.Accelerometer.current;
            var m = UnityEngine.InputSystem.Mouse.current;
            if (acc != null && acc.enabled) { var a = acc.acceleration.ReadValue(); want = new Vector2(Mathf.Clamp(a.x * 2f, -1f, 1f), Mathf.Clamp(a.y * 2f + 1f, -1f, 1f)); }
            else if (m != null && Screen.width > 0)
            {
                var p = m.position.ReadValue();
                want = new Vector2(Mathf.Clamp(p.x / Screen.width * 2f - 1f, -1f, 1f), Mathf.Clamp(p.y / Screen.height * 2f - 1f, -1f, 1f));
            }
            want *= -5f;   // background ±5, foreground petals ±8 (opposite)
        }
        _par = Vector2.Lerp(_par, want, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
        Parallax = _par;
        float s = Opts.ReduceMotion ? 1f : 1.016f;
        // the loop is dead (refused / failed / stalled): the picture drifts and breathes slowly instead of standing still
        _dead01 = Mathf.MoveTowards(_dead01, !Opts.ReduceMotion && (Dead || _failed) ? 1f : 0f, Time.unscaledDeltaTime * 0.6f);
        Vector2 drift = Vector2.zero;
        if (_dead01 > 0f)
        {
            float t = Time.unscaledTime;
            s += _dead01 * (0.045f + 0.012f * Mathf.Sin(t * 0.31f));
            drift = _dead01 * new Vector2(Mathf.Sin(t * 0.23f) * 26f, Mathf.Sin(t * 0.17f + 1.3f) * 7f);
        }
        for (int i = 0; i < 2; i++)
        {
            var r = (i == 0 ? _still : _vid).rectTransform;
            r.anchoredPosition = _par + drift; r.localScale = new Vector3(s, s, 1f);
        }
        if (_vid != null)
        {
            float t = Time.unscaledTime, f = 1f;
            if (!Opts.ReduceMotion) f = 0.975f + 0.025f * Mathf.PerlinNoise(t * 2.3f, 0.37f) - 0.012f * Mathf.Max(0f, Mathf.Sin(t * 7.1f) * Mathf.Sin(t * 2.9f));
            _vid.color = new Color(f, f * 0.992f, f * 0.975f, 1f);
        }
    }
    void OnDestroy() { if (Instance == this) Instance = null; if (_rt != null) _rt.Release(); }

    static void Full(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static RawImage Img(string n, Transform p)
    {
        var g = new GameObject(n, typeof(RectTransform), typeof(RawImage)); g.transform.SetParent(p, false);
        var ri = g.GetComponent<RawImage>(); ri.raycastTarget = false; Full((RectTransform)g.transform); return ri;
    }

    IEnumerator LoadStill()
    {
        using (var rq = UnityWebRequestTexture.GetTexture(SA("c3e_still.jpg"), true))
        {
            yield return rq.SendWebRequest();
            if (rq.result != UnityWebRequest.Result.Success) { Debug.LogWarning("[LobbyVideo] still: " + rq.error); yield break; }
            var t = DownloadHandlerTexture.GetContent(rq); t.wrapMode = TextureWrapMode.Clamp;
            _still.texture = t; _still.color = Color.white;
        }
    }

    void StartVideo()
    {
        _rt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32) { name = "LobbyVideoRT" }; _rt.Create();
        _vp = gameObject.AddComponent<VideoPlayer>();
        _vp.playOnAwake = false; _vp.source = VideoSource.Url; _vp.url = SA("c3e.mp4");
        _vp.isLooping = true; _vp.audioOutputMode = VideoAudioOutputMode.None; _vp.skipOnDrop = true; _vp.waitForFirstFrame = true;
        _vp.renderMode = VideoRenderMode.RenderTexture; _vp.targetTexture = _rt;
        _vp.errorReceived += (v, m) => { _failed = true; _vid.enabled = false; Debug.LogWarning("[LobbyVideo] video error: " + m); };
        _vp.prepareCompleted += v => { _prepared = true; Debug.Log("[LobbyVideo] prepared"); if (_shown) v.Play(); };
        _vp.Prepare(); _startT = Time.unscaledTime; _stall = -4f;   // grace for the first load
        _vid.texture = _rt;
    }

    /// LobbyV2 toggles with the main menu: pause the loop while the lobby is hidden.
    public void SetShown(bool on)
    {
        _shown = on;
        if (_cg != null) _cg.alpha = on ? 1f : 0f;
        gameObject.SetActive(on);
        if (!on) { Want(false); _stall = 0f; Dead = false; }
        if (on && _vp != null && _prepared && !_failed && !_vp.isPlaying) _vp.Play();
    }

    float _retry, _coverT;
    bool _covered, _wasCovered;
    static readonly Vector3[] _cs = new Vector3[4];
    /// A sibling drawn above the video whose own (or direct child's) opaque Image covers the whole canvas.
    bool Covered()
    {
        var parent = transform.parent; if (parent == null) return false;
        var canvasRt = parent as RectTransform; if (canvasRt == null) return false;
        canvasRt.GetWorldCorners(_cs); Vector2 cmin = _cs[0], cmax = _cs[2];
        for (int i = transform.GetSiblingIndex() + 1; i < parent.childCount; i++)
        {
            var c = parent.GetChild(i); if (!c.gameObject.activeInHierarchy) continue;
            var cg = c.GetComponent<CanvasGroup>(); if (cg != null && cg.alpha < 0.99f) continue;
            if (Opaque(c, cmin, cmax)) return true;
            for (int k = 0; k < c.childCount; k++) if (Opaque(c.GetChild(k), cmin, cmax)) return true;
        }
        return false;
    }
    static bool Opaque(Transform t, Vector2 cmin, Vector2 cmax)
    {
        if (!t.gameObject.activeInHierarchy) return false;
        var g = t.GetComponent<Graphic>(); if (g == null || !g.enabled || g.color.a < 0.98f) return false;
        if (g is Image im && im.sprite != null && im.type != Image.Type.Simple && im.type != Image.Type.Sliced) return false;
        var rt = t as RectTransform; if (rt == null) return false;
        rt.GetWorldCorners(_cs);
        float tol = (cmax.x - cmin.x) * 0.01f;
        return _cs[0].x <= cmin.x + tol && _cs[0].y <= cmin.y + tol && _cs[2].x >= cmax.x - tol && _cs[2].y >= cmax.y - tol;
    }
    /// U18: current background parallax offset (canvas units, ≤ 8) — the lobby's foreground petals move against it.
    public static Vector2 Parallax;
    Vector2 _par;
    void Update()
    {
        Ambient();
        if (_vp == null || _failed) { Want(false); return; }
        if (Opts.ReduceMotion) { Want(false); if (_vp.isPlaying) _vp.Pause(); _vid.enabled = false; return; }
        // OPT11: a full-screen opaque panel (Settings, Shop, Heroes…) hides the video → stop decoding it; resume on close
        if ((_coverT -= Time.unscaledDeltaTime) <= 0f) { _coverT = 0.25f; _covered = Covered(); }
        if (_covered) { Want(false); _stall = 0f; Dead = false; _wasCovered = true; if (_vp.isPlaying) { _vp.Pause(); Debug.Log("[LobbyVideo] paused (covered)"); } return; }
        if (_wasCovered) { _wasCovered = false; if (_prepared && _shown && !_vp.isPlaying) { _vp.Play(); Debug.Log("[LobbyVideo] resumed"); } }
        Want(_shown);
        if (_shown) Watchdog();
        bool live = _vp.isPlaying && _vp.frame > 0;
        if (live && !_vid.enabled) { _vid.enabled = true; Debug.Log("[LobbyVideo] playing"); }
        // autoplay refused (some mobile browsers until the first gesture): retry on a tap
        if (_prepared && !_vp.isPlaying && _shown && (_retry -= Time.unscaledDeltaTime) <= 0f)
        {
            var p = UnityEngine.InputSystem.Pointer.current;
            if (p != null && p.press.wasPressedThisFrame) { _vp.Play(); _retry = 0.5f; }
        }
    }
}
