using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// Isolated, real-time animated 3D hero for the main menu.
/// A tiny off-world stage (camera + light + rigged model) renders into a transparent RenderTexture
/// that MenuHero shows on its RawImage. Clips (Humanoid) come from Resources/Hero3D/<set>/:
///   idle.fbx loops; every 5–10 s one acting clip (look/wave/cheer/...) plays once, cross-faded.
public class HeroStage3D : MonoBehaviour
{
    public static readonly string[] ACTS = { "look", "wave", "cheer", "laugh", "stretch" };   // whichever exist
    public RenderTexture Texture { get; private set; }

    Camera _cam; GameObject _model; string _set;
    PlayableGraph _graph; AnimationMixerPlayable _mixer;
    AnimationClip _idle; System.Collections.Generic.List<AnimationClip> _acts = new System.Collections.Generic.List<AnimationClip>();
    int _active; float _fadeT = 1f, _actEnd = -1f, _nextAct; int _lastAct = -1;
    const float FADE = 0.35f;

    static AnimationClip Clip(string path)
    {
        foreach (var c in Resources.LoadAll<AnimationClip>(path))
            if (!c.name.StartsWith("__preview")) return c;
        return null;
    }

    public static bool Has(string set) => Resources.Load<GameObject>("Hero3D/" + set + "/rigged") != null;

    public bool Show(string set, int texW, int texH)
    {
        if (_set == set && _model != null) return true;
        Clear();
        var prefab = Resources.Load<GameObject>("Hero3D/" + set + "/rigged");
        _idle = Clip("Hero3D/" + set + "/idle");
        if (prefab == null || _idle == null) return false;
        _set = set;
        _acts.Clear();
        foreach (var a in ACTS) { var c = Clip("Hero3D/" + set + "/" + a); if (c != null) _acts.Add(c); }

        if (_cam == null) BuildStage(texW, texH);
        _model = Instantiate(prefab, transform);
        _model.transform.localPosition = Vector3.zero;
        _model.transform.localRotation = Quaternion.identity;
        // Own toon material (imported FBX materials don't survive the URP/WebGL path reliably)
        var sh = Resources.Load<Shader>("Shaders/HeroToon");
        var tex = Resources.Load<Texture2D>("Hero3D/" + set + "/base");
        if (sh != null)
        {
            var m = new Material(sh); if (tex != null) m.mainTexture = tex;
            foreach (var r in _model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials; for (int i = 0; i < mats.Length; i++) mats[i] = m; r.sharedMaterials = mats;
            }
        }
        var anim = _model.GetComponentInChildren<Animator>();
        if (anim == null) anim = _model.AddComponent<Animator>();
        anim.applyRootMotion = false; _anim = anim; _lf = _rf = null; _hasGround = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        _graph = PlayableGraph.Create("Hero3D");
        _graph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
        _mixer = AnimationMixerPlayable.Create(_graph, 2);
        AnimationPlayableOutput.Create(_graph, "out", anim).SetSourcePlayable(_mixer);
        SetSlot(0, _idle); _mixer.SetInputWeight(0, 1f); _active = 0;
        _graph.Play();
        _nextAct = Time.unscaledTime + Random.Range(4f, 7f);
        Frame();
        return true;
    }

    void BuildStage(int w, int h)
    {
        Texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1, name = "Hero3D_RT", filterMode = FilterMode.Point };
        Texture.Create();
        var camGo = new GameObject("Hero3D_Cam"); camGo.transform.SetParent(transform, false);
        _cam = camGo.AddComponent<Camera>();
        _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0, 0, 0, 0);
        _cam.allowHDR = false; _cam.allowMSAA = false; _cam.fieldOfView = 20f; _cam.nearClipPlane = 0.1f; _cam.farClipPlane = 30f;
        _cam.targetTexture = Texture; _cam.depth = -50;
        var key = new GameObject("Hero3D_Key").AddComponent<Light>(); key.transform.SetParent(transform, false);
        key.type = LightType.Directional; key.intensity = 1.25f; key.color = new Color(1f, 0.93f, 0.86f);
        key.transform.localRotation = Quaternion.Euler(28f, 150f, 0f);       // warm key from front-left-top
        var rim = new GameObject("Hero3D_Rim").AddComponent<Light>(); rim.transform.SetParent(transform, false);
        rim.type = LightType.Directional; rim.intensity = 1.1f; rim.color = new Color(1f, 0.35f, 0.65f);
        rim.transform.localRotation = Quaternion.Euler(15f, -20f, 0f);         // pink sakura rim from behind
    }

    void Frame()
    {
        var rs = _model.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        float hgt = b.size.y * 1.22f;                 // headroom for raised arms / cheers
        float dist = hgt * 0.5f / Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        var c = b.center; c.y = b.min.y - b.size.y * 0.03f + hgt * 0.5f;   // feet near the bottom edge
        // character faces +Z → camera in front on +Z, looking back
        _cam.transform.position = c + new Vector3(0f, 0f, dist + b.extents.z);
        _cam.transform.rotation = Quaternion.LookRotation(Vector3.back);
    }

    void SetSlot(int slot, AnimationClip clip)
    {
        var old = _mixer.GetInput(slot);
        if (old.IsValid()) { _graph.Disconnect(_mixer, slot); old.Destroy(); }
        var p = AnimationClipPlayable.Create(_graph, clip);
        p.SetApplyFootIK(true);
        _graph.Connect(p, 0, _mixer, slot);
    }

    void CrossTo(AnimationClip clip)
    {
        int next = 1 - _active;
        SetSlot(next, clip);
        _active = next; _fadeT = 0f;
    }

    // Pin the feet to the stage floor after the pose is evaluated (some library clips carry a different
    // hip height / root offset, which pushed the hero out of frame).
    Transform _lf, _rf; Animator _anim; float _groundY; bool _hasGround;
    void LateUpdate()
    {
        if (_model == null || _anim == null || !_anim.isHuman) return;
        if (_lf == null) { _lf = _anim.GetBoneTransform(HumanBodyBones.LeftFoot); _rf = _anim.GetBoneTransform(HumanBodyBones.RightFoot); }
        if (_lf == null || _rf == null) return;
        float foot = Mathf.Min(_lf.position.y, _rf.position.y);
        if (!_hasGround) { _groundY = foot; _hasGround = true; return; }
        float err = foot - _groundY;
        var p = _model.transform.position; p.y -= err; _model.transform.position = p;
        // keep him centred horizontally too (wave/cheer clips can drift)
        var hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
        if (hips != null) { float dx = hips.position.x - transform.position.x; p = _model.transform.position; p.x -= dx * 0.15f; _model.transform.position = p; }
    }

    void Update()
    {
        if (!_graph.IsValid()) return;
        float t = Time.unscaledTime;
        if (_fadeT < 1f)
        {
            _fadeT = Mathf.Min(1f, _fadeT + Time.unscaledDeltaTime / FADE);
            float w = Mathf.SmoothStep(0f, 1f, _fadeT);
            _mixer.SetInputWeight(_active, w); _mixer.SetInputWeight(1 - _active, 1f - w);
        }
        if (_actEnd > 0f && t >= _actEnd) { _actEnd = -1f; CrossTo(_idle); _nextAct = t + Random.Range(5f, 10f); }
        else if (_actEnd < 0f && _acts.Count > 0 && t >= _nextAct)
        {
            int a; do { a = Random.Range(0, _acts.Count); } while (_acts.Count > 1 && a == _lastAct);
            _lastAct = a; CrossTo(_acts[a]); _actEnd = t + Mathf.Max(1.5f, _acts[a].length - FADE);
        }
    }

    void Clear()
    {
        if (_graph.IsValid()) _graph.Destroy();
        if (_model != null) Destroy(_model);
        _model = null; _set = null; _actEnd = -1f;
    }

    void OnDestroy() { Clear(); if (Texture != null) Texture.Release(); }

    static HeroStage3D _inst;
    public static HeroStage3D Get()
    {
        if (_inst == null)
        {
            var go = new GameObject("Hero3D_Stage");
            go.transform.position = new Vector3(0f, -1000f, 0f);   // far below the course → isolated
            DontDestroyOnLoad(go);
            _inst = go.AddComponent<HeroStage3D>();
        }
        return _inst;
    }
    // Ref-counted: several MenuHero views (main menu, HEROES screen) can show the stage; the camera
    // renders while at least one of them is visible.
    int _users;
    public void SetRendering(bool on)
    {
        _users = Mathf.Max(0, _users + (on ? 1 : -1));
        if (_cam != null) _cam.enabled = _users > 0;
    }
}
