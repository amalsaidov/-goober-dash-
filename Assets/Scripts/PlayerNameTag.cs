using UnityEngine;

/// <summary>
/// Floating nickname tag pinned under a player/bot.
/// Lives as a top-level scene object and follows its target in LateUpdate,
/// so it is completely unaffected by the player's squash/stretch scale.
/// Naming convention: "NTag_<targetName>" — Start() resolves the target
/// by name at runtime if the serialized reference was lost.
/// </summary>
public class PlayerNameTag : MonoBehaviour
{
    TextMesh _tm;
    [SerializeField] Transform _target;
    // all live tags: stacked racers get their names fanned out upward instead of printed on top of each other
    static readonly System.Collections.Generic.List<PlayerNameTag> _all = new System.Collections.Generic.List<PlayerNameTag>();
    void OnEnable()  { if (!_all.Contains(this)) _all.Add(this); }
    void OnDisable() { _all.Remove(this); }

    TextMesh _shadow;
    Renderer _targetR;

    void Awake()
    {
        _tm = GetComponent<TextMesh>(); _mr = GetComponent<MeshRenderer>();
        // Game font + smaller, crisp tag with a dark drop-shadow copy (readable over any background)
        var font = Resources.Load<Font>("Fonts/RussoOne");
        if (_tm != null)
        {
            if (font != null) { _tm.font = font; GetComponent<MeshRenderer>().sharedMaterial = font.material; }
            _tm.fontSize = 48; _tm.characterSize = 0.055f;
            _tm.anchor = TextAnchor.LowerCenter;
            var sh = new GameObject("shadow");
            sh.transform.SetParent(transform, false);
            sh.transform.localPosition = new Vector3(0.03f, -0.03f, 0.01f);
            _shadow = sh.AddComponent<TextMesh>();
            _shadow.font = _tm.font; _shadow.fontSize = _tm.fontSize; _shadow.characterSize = _tm.characterSize;
            _shadow.anchor = _tm.anchor; _shadow.alignment = _tm.alignment;
            _shadow.color = new Color(0.07f, 0.04f, 0.12f, 0.9f);
            var mr = sh.GetComponent<MeshRenderer>();
            if (font != null) mr.sharedMaterial = font.material;
            var myR = GetComponent<MeshRenderer>(); mr.sortingOrder = myR.sortingOrder - 1;
        }
    }

    void Start()
    {
        // Runtime fallback: [SerializeField] ref is null when the scene was
        // saved before [SerializeField] was added.  Resolve by name convention:
        //   "NTag_Bot_1"  →  find "Bot_1"
        //   "NTag_Player" →  find "Player"
        if (_target == null && gameObject.name.StartsWith("NTag_"))
        {
            string targetName = gameObject.name.Substring(5); // strip "NTag_"
            var found = GameObject.Find(targetName);
            if (found != null)
                _target = found.transform;
            else
                Debug.LogWarning($"[PlayerNameTag] Could not find target '{targetName}' for '{gameObject.name}'");
        }
    }

    /// <summary>Called by SceneSetup to link this tag to its owner.</summary>
    public void InitFollow(Transform target) => _target = target;

    /// <returns>True if this tag is already following <paramref name="target"/>.</returns>
    public bool IsFollowing(Transform target) => _target == target;

    /// Display name shown over this racer (B4 lobby "X joined"); falls back to the object name.
    public static string NameOf(Transform target)
    {
        foreach (var t in FindObjectsByType<PlayerNameTag>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t._target == target && t.GetComponent<TextMesh>() is TextMesh tm && !string.IsNullOrEmpty(tm.text)) return tm.text;
        return target != null ? target.name : "?";
    }

    GhostFx _ghost;

    void LateUpdate()
    {
        if (_target == null) return;
        // E1: an eliminated racer is disabled after its ghost fades — its tag used to hang in the sky for the next rounds
        bool alive = _target.gameObject.activeInHierarchy;
        bool show = alive && Shown();
        if (_mr != null && _mr.enabled != show)
        {
            _mr.enabled = show;
            if (_shadow != null) _shadow.GetComponent<MeshRenderer>().enabled = show;
        }
        if (!alive) return;
        // S1 large font: bigger nicknames
        // Task 46: bot names quieter (smaller, 55 % alpha) so YOUR gold tag + ring stand out in a crowd of 32
        bool me = _target.name == "Player";
        float cs = (Opts.On("a_font") ? 0.07f : 0.055f) * (me ? 1f : 0.82f);
        if (_tm != null && !me) { var tc = _tm.color; if (tc.a > 0.56f) { tc.a = 0.55f; _tm.color = tc; if (_shadow != null) { var sc = _shadow.color; sc.a = 0.5f; _shadow.color = sc; } } }
        if (_tm != null && !Mathf.Approximately(_tm.characterSize, cs)) { _tm.characterSize = cs; if (_shadow != null) _shadow.characterSize = cs; }
        // Sit ABOVE the head (old tags were under the feet, hidden in the platform)
        // playtest 12-28 P1: the first renderer found was the hidden 1 u root box (alpha 0), so «ТЫ» sat on the face —
        // take the hero art (CharacterRunner.BodyRenderer) and glide the tag between poses (idle canvas is taller than run)
        if (_targetR == null || !_targetR.enabled || !_targetR.gameObject.activeInHierarchy)
        {
            _targetR = null;
            if (_target.TryGetComponent<CharacterRunner>(out var crn) && crn.BodyRenderer != null && crn.BodyRenderer.enabled) _targetR = crn.BodyRenderer;
            else foreach (var r in _target.GetComponentsInChildren<SpriteRenderer>())
                if (r.enabled && r.sprite != null && r.color.a > 0.05f) { _targetR = r; break; }
        }
        float rawOff = (_targetR != null ? _targetR.bounds.max.y : _target.position.y + 1f) - _target.position.y;
        // KRIS 12-28 18:3x (iPad): «ТЫ» sat on the head while the smoothed top lagged a taller pose — rise at once, only sink smoothly
        if (float.IsNaN(_topSm) || rawOff > _topSm || Mathf.Abs(rawOff - _topSm) > 1.5f) _topSm = rawOff;
        else _topSm = Mathf.MoveTowards(_topSm, rawOff, 3f * Time.deltaTime);
        float top = _target.position.y + _topSm;
        if (_layoutFrame != Time.frameCount) Layout();
        if (_ghost == null) _target.TryGetComponent(out _ghost);
        if (_ghost != null && _ghost.Active) top = Mathf.Max(top, _ghost.HaloTop - 0.2f);   // A5/E1: clear the petal halo
        float ty = top + (me ? 0.34f : 0.22f) + _row * 0.42f;
        if (me)
        {   // glide over / back down (6 u/s) instead of snapping a whole label height in one frame
            float lift = ClearDummyLabels(_target.position.x, ty) - ty;
            _lift = lift > _lift ? Mathf.MoveTowards(_lift, lift, 9f * Time.deltaTime) : Mathf.MoveTowards(_lift, lift, 6f * Time.deltaTime);
            ty += _lift;
        }
        transform.position = new Vector3(_target.position.x, ty, -0.1f);
        if (_tm != null && string.IsNullOrEmpty(_tm.text) && _target.name == "Player")
        { _tm.text = (LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian) ? "ТЫ" : "YOU"; _tm.color = new Color(1f, 0.824f, 0.227f); }
        if (_shadow != null && _shadow.text != _tm.text) _shadow.text = _tm.text;
        Plate();
    }

    // cycle 46 (ring): «ТЫ» printed over a dummy's "BODY · 3.6" label when the hero stood at it → hop above that label
    float _lift;
    float ClearDummyLabels(float x, float y)
    {
        if (TrainingDummy.All.Count == 0) return y;
        float hw = _halfW + 0.06f, h = _mr != null && _mr.bounds.size.y > 0.05f ? _mr.bounds.size.y : 0.4f;
        for (int pass = 0; pass < 2; pass++)
            foreach (var d in TrainingDummy.All)
            {
                if (d == null || !d.LabelBox(out var b)) continue;
                if (Mathf.Abs(b.center.x - x) > b.extents.x + hw) continue;
                if (y > b.max.y + 0.04f || y + h < b.min.y - 0.04f) continue;
                y = b.max.y + 0.06f;
            }
        return y;
    }

    // S1 «names over players»: All / Top 3 / Off — your own tag always stays
    bool Shown()
    {
        int m = Opts.Get("g_tags");
        if (m == 0 || _target.name == "Player") return true;
        if (m == 2) return false;
        var rm = RaceManager.Instance;
        return rm != null && rm.IsRacing && rm.IsTop3(_target);
    }

    // U44 high contrast: dark rounded plate under the nickname (readable over any background)
    SpriteRenderer _plate;
    static Sprite _plateSpr;
    void Plate()
    {
        bool on = AccessFx.HighContrast && _mr != null && _mr.enabled && _tm != null && !string.IsNullOrEmpty(_tm.text);
        if (!on) { if (_plate != null && _plate.enabled) _plate.enabled = false; return; }
        if (_plate == null)
        {
            if (_plateSpr == null)
            {
                const int S = 32; var t = new Texture2D(S, S) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {   // rounded box, 8 px corner
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - S / 2f) - (S / 2f - 8f)), dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - S / 2f) - (S / 2f - 8f));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);   // distance from the inner box; the edge is at 8
                    bool rim = d > 4.5f;   // light rim (~1.5 px on screen) so the plate also reads on the night sky
                    var px = rim ? new Color(1f, 0.95f, 0.85f, 0.65f) : new Color(0.04f, 0.02f, 0.08f, 0.88f);
                    px.a *= Mathf.Clamp01(8.5f - d);
                    t.SetPixel(x, y, px);
                }
                t.Apply();
                _plateSpr = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
            }
            var g = new GameObject("hcPlate"); g.transform.SetParent(transform, false);
            _plate = g.AddComponent<SpriteRenderer>(); _plate.sprite = _plateSpr; _plate.drawMode = SpriteDrawMode.Sliced;
            _plate.color = Color.white;
            _plate.sortingLayerID = _mr.sortingLayerID; _plate.sortingOrder = _mr.sortingOrder - 2;
        }
        if (!_plate.enabled) _plate.enabled = true;
        var bd = _mr.bounds;
        Vector3 ls = transform.lossyScale; float sx = Mathf.Max(1e-4f, Mathf.Abs(ls.x)), sy = Mathf.Max(1e-4f, Mathf.Abs(ls.y));
        _plate.transform.localScale = Vector3.one;
        _plate.size = new Vector2((bd.size.x + 0.24f) / sx, (bd.size.y + 0.08f) / sy);
        Vector3 c = transform.InverseTransformPoint(bd.center); c.z = 0.02f;
        _plate.transform.localPosition = c;
    }

    // Rows for all tags at once (owner positions → stable, no jitter). Left to right, each tag takes the lowest row
    // not used by a close tag already placed: a start line 0.85 u apart alternates low/high (both readable),
    // a real pile fans upward as before.
    static int _layoutFrame = -1;
    int _row; float _halfW = 0.5f, _topSm = float.NaN; MeshRenderer _mr;
    static readonly System.Collections.Generic.List<PlayerNameTag> _sorted = new System.Collections.Generic.List<PlayerNameTag>();
    static void Layout()
    {
        _layoutFrame = Time.frameCount;
        _sorted.Clear();
        foreach (var o in _all) if (o != null && o._target != null && o._target.gameObject.activeInHierarchy) _sorted.Add(o);
        _sorted.Sort((a, b) => { int c = a._target.position.x.CompareTo(b._target.position.x); return c != 0 ? c : a.GetInstanceID().CompareTo(b.GetInstanceID()); });
        for (int i = 0; i < _sorted.Count; i++)
        {
            var me = _sorted[i]; Vector3 p = me._target.position;
            me._halfW = me._mr != null && me._tm != null && me._tm.text.Length > 0 ? me._mr.bounds.extents.x : 0.5f;
            int row = 0;
            for (bool clash = true; clash && row < 8; )
            {
                clash = false;
                for (int j = i - 1; j >= 0; j--)
                {
                    var o = _sorted[j]; Vector3 d = o._target.position - p;
                    if (-d.x >= 3f) break;   // sorted by x: everything further left is out of reach
                    // E1: 16 racers 0.5 u apart — clash by the real text widths (+ a small gap), not a fixed 1.45 u
                    if (-d.x < me._halfW + o._halfW + 0.12f && Mathf.Abs(d.y) < 0.9f && o._row == row) { clash = true; row++; break; }
                }
            }
            me._row = row;
        }
    }

    public void SetTag(string nickname, Color col)
    {
        if (_tm == null) return;
        _tm.text  = nickname;
        _tm.color = col;
        if (_shadow != null) _shadow.text = nickname;
    }
}
