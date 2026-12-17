using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// Plays a hero's AI-animated clips (StreamingAssets/HeroAnim/<set>_<clip>.mp4, stacked alpha) on a RawImage.
/// "idle" loops; every 5–10 s one of the acting clips plays once, then back to idle. Clips begin and end in
/// the same pose, and the next clip is PREPARED on a second player before the swap → no flash, no jump.
public class HeroVideo : MonoBehaviour
{
    public static readonly string[] ACTS = { "look", "laugh", "act3", "act4" };

    RawImage _img, _glow;
    VideoPlayer[] _vp = new VideoPlayer[2];
    RenderTexture[] _rt = new RenderTexture[2];
    int _cur = -1, _pending = -1;
    string _set; float _nextAct; int _lastAct = -1;
    System.Collections.Generic.List<string> _acts = new System.Collections.Generic.List<string>();
    static Material _mat;
    public bool Active { get; private set; }

    public static Material Mat()
    {
        if (_mat == null) { var sh = Resources.Load<Shader>("Shaders/StackedAlphaUI"); if (sh != null) _mat = new Material(sh); }
        return _mat;
    }

    public void Setup(RawImage img, RawImage glow) { _img = img; _glow = glow; }

    static string Url(string set, string clip) => Application.streamingAssetsPath + "/HeroAnim/" + set + "_" + clip + ".mp4";

    /// Start (or switch to) a hero. Returns false if this build has no idle clip registry entry for it.
    public bool Play(string set, string[] availableActs, bool hasIdle)
    {
        Stop();
        if (!hasIdle || Mat() == null) return false;
        _set = set; _acts.Clear(); _acts.AddRange(availableActs);
        for (int i = 0; i < 2; i++)
        {
            if (_vp[i] == null)
            {
                var go = new GameObject("HeroVP" + i); go.transform.SetParent(transform, false);
                var vp = go.AddComponent<VideoPlayer>();
                vp.playOnAwake = false; vp.audioOutputMode = VideoAudioOutputMode.None; vp.skipOnDrop = true;
                vp.renderMode = VideoRenderMode.RenderTexture; vp.source = VideoSource.Url; vp.waitForFirstFrame = true;
                int k = i;
                vp.prepareCompleted += p => OnPrepared(k);
                vp.loopPointReached += p => OnEnded(k);
                vp.errorReceived += (p, m) => { Debug.LogWarning("[HeroVideo] " + m); };
                _vp[i] = vp;
            }
        }
        Active = true;
        _nextAct = Time.unscaledTime + Random.Range(4f, 7f);
        Load(0, "idle", true);
        return true;
    }

    void Load(int slot, string clip, bool loop)
    {
        var vp = _vp[slot];
        vp.Stop(); vp.isLooping = loop; vp.url = Url(_set, clip);
        _pending = slot; vp.Prepare();
    }

    void OnPrepared(int k)
    {
        var vp = _vp[k];
        int w = (int)vp.width, h = (int)vp.height;
        if (_rt[k] == null || _rt[k].width != w || _rt[k].height != h)
        {
            if (_rt[k] != null) _rt[k].Release();
            _rt[k] = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32); _rt[k].Create();
        }
        vp.targetTexture = _rt[k];
        vp.Play();
        StartCoroutine(SwapWhenRunning(k));
    }

    System.Collections.IEnumerator SwapWhenRunning(int k)
    {
        var vp = _vp[k];
        while (vp.isPlaying && vp.frame < 1) yield return null;   // first frame is in the RT
        if (_pending != k) yield break;
        int prev = _cur; _cur = k; _pending = -1;
        Show(_rt[k], (int)vp.width, (int)vp.height);
        if (prev >= 0 && prev != k) _vp[prev].Stop();
    }

    void Show(Texture t, int w, int h)
    {
        var m = Mat();
        _img.texture = t; _img.material = m; _img.uvRect = new Rect(0, 0, 1, 1);
        if (_glow != null) { _glow.texture = t; _glow.material = m; }
        var hp = _img as HeroPuppet;
        if (hp != null) { hp.breath = hp.sway = hp.tilt = hp.yaw = hp.nod = hp.hair = 0f; hp.SetVerticesDirty(); }
        // size: half the video width (colour half) at the configured height
        var mh = GetComponent<MenuHero>();
        float H = mh != null && mh.targetHeight > 0 ? mh.targetHeight : _img.rectTransform.sizeDelta.y;
        var size = new Vector2(H * (w * 0.5f) / h, H);
        _img.rectTransform.sizeDelta = size;
        if (_glow != null) _glow.rectTransform.sizeDelta = size * 1.06f;
    }

    void OnEnded(int k)
    {
        if (k != _cur || _vp[k].isLooping) return;
        Load(1 - k, "idle", true);     // acting clip finished → back to idle (same pose, seamless)
    }

    void Update()
    {
        if (!Active || _pending >= 0 || _cur < 0 || _acts.Count == 0) return;
        if (Time.unscaledTime < _nextAct || !_vp[_cur].isLooping) return;
        // wait for the idle loop to come round to its start pose before cutting to an act
        var vp = _vp[_cur];
        if (vp.frameCount > 0 && vp.frame > 2 && vp.frame < (long)vp.frameCount - 3) return;
        int a; do { a = Random.Range(0, _acts.Count); } while (_acts.Count > 1 && a == _lastAct);
        _lastAct = a; _nextAct = Time.unscaledTime + 5.1f + Random.Range(4f, 8f);   // act (~5 s) + 4–8 s idle (+ loop-boundary wait)
        Load(1 - _cur, _acts[a], false);
    }

    public void Stop()
    {
        Active = false; _pending = -1; _cur = -1; StopAllCoroutines();
        foreach (var vp in _vp) if (vp != null) vp.Stop();
        if (_img != null && _img.material == _mat) _img.material = null;
        if (_glow != null && _glow.material == _mat) _glow.material = null;
    }

    void OnDisable() { Stop(); }
}
