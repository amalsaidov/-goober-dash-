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
        StartCoroutine(LoadStill());
        if (!Opts.ReduceMotion) StartVideo();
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
        _vp.Prepare();
        _vid.texture = _rt;
    }

    /// LobbyV2 toggles with the main menu: pause the loop while the lobby is hidden.
    public void SetShown(bool on)
    {
        _shown = on;
        if (_cg != null) _cg.alpha = on ? 1f : 0f;
        gameObject.SetActive(on);
        if (on && _vp != null && _prepared && !_failed && !_vp.isPlaying) _vp.Play();
    }

    float _retry;
    void Update()
    {
        if (_vp == null || _failed) return;
        if (Opts.ReduceMotion) { if (_vp.isPlaying) _vp.Pause(); _vid.enabled = false; return; }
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
