using System.Collections.Generic;
using UnityEngine;

/// Updraft column (bamboo-gorge tornado): a racer inside is pushed up toward `strength` u/s and gets
/// its air jump back. Affects human players only — bots' route planner doesn't know about wind, so
/// maps put wind on optional shortcuts.
public class WindColumn : MonoBehaviour
{
    public float strength = 13f, accel = 70f;
    readonly List<Transform> _streaks = new List<Transform>();
    readonly List<float> _phase = new List<float>();
    Vector2 _size;

    void Start()
    {
        _size = transform.lossyScale;
        // streak particles live in world space (children of an unscaled holder)
        var holder = new GameObject("WindFx").transform;
        holder.SetParent(transform.parent, false);
        holder.position = transform.position;
        int n = Mathf.Clamp(Mathf.RoundToInt(_size.x * _size.y * 0.9f), 6, 60);
        var spr = Streak();
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("w");
            go.transform.SetParent(holder, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr; sr.sortingOrder = 1;
            sr.color = new Color(0.85f, 1f, 0.95f, 0.55f);
            _streaks.Add(go.transform); _phase.Add(Random.value);
        }
    }

    static Sprite _streak;
    static Sprite Streak()
    {
        if (_streak != null) return _streak;
        var t = new Texture2D(2, 10) { filterMode = FilterMode.Point };
        for (int y = 0; y < 10; y++) for (int x = 0; x < 2; x++) t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Sin(y / 9f * Mathf.PI)));
        t.Apply();
        return _streak = Sprite.Create(t, new Rect(0, 0, 2, 10), new Vector2(0.5f, 0.5f), 16f);
    }

    void Update()
    {
        Vector3 c = transform.position;
        for (int i = 0; i < _streaks.Count; i++)
        {
            float p = (_phase[i] + Time.time * 0.55f * (0.7f + (i % 5) * 0.12f)) % 1f;
            float y = c.y - _size.y / 2f + p * _size.y;
            float sway = Mathf.Sin(Time.time * 4f + i * 1.7f + p * 6f) * _size.x * 0.33f;
            float x = c.x + ((i * 0.618f) % 1f - 0.5f) * _size.x * 0.5f + sway;
            _streaks[i].position = new Vector3(x, y, -0.1f);
            var sr = _streaks[i].GetComponent<SpriteRenderer>();
            var col = sr.color; col.a = 0.55f * Mathf.Sin(p * Mathf.PI); sr.color = col;
        }
    }

    void OnTriggerStay2D(Collider2D other)
    {
        var pc = other.GetComponent<PlayerController>();
        if (pc == null || !pc.isActiveAndEnabled) return;   // bots carry a DISABLED PlayerController (for network takeover)
        var rb = other.attachedRigidbody; if (rb == null) return;
        var v = rb.linearVelocity;
        v.y = Mathf.MoveTowards(v.y, strength, accel * Time.fixedDeltaTime);
        rb.linearVelocity = v;
        pc.RefillAirJump();
    }
}

/// Platform that cracks when stood on and falls apart after `delay`, then comes back.
public class CrumblePlatform : MonoBehaviour
{
    public float delay = 0.55f, downTime = 2.6f;
    Collider2D _col; SpriteRenderer[] _srs; Color[] _base;
    float _t = -1f; Vector3 _home; bool _down;

    void Awake()
    {
        _col = GetComponent<Collider2D>(); _home = transform.position;
    }
    void Start()
    {
        _srs = GetComponentsInChildren<SpriteRenderer>(true);
        _base = new Color[_srs.Length];
        for (int i = 0; i < _srs.Length; i++) _base[i] = _srs[i].color;
    }

    void OnCollisionStay2D(Collision2D c)
    {
        if (_t >= 0f || _down) return;
        if (c.rigidbody == null) return;
        foreach (var ct in c.contacts) if (ct.normal.y < -0.5f) { _t = 0f; return; }   // something is standing on top
    }

    void Update()
    {
        if (_down)
        {
            _t += Time.deltaTime;
            if (_t >= downTime)
            {
                _down = false; _t = -1f; _col.enabled = true; transform.position = _home;
                for (int i = 0; i < _srs.Length; i++) _srs[i].color = _base[i];
            }
            else if (_t > downTime - 0.4f)
            {
                float a = (_t - (downTime - 0.4f)) / 0.4f;
                for (int i = 0; i < _srs.Length; i++) { var c = _base[i]; c.a *= a * 0.6f; _srs[i].color = c; }
            }
            return;
        }
        if (_t < 0f) return;
        _t += Time.deltaTime;
        float k = _t / delay;
        transform.position = _home + new Vector3(Mathf.Sin(_t * 70f) * 0.05f * k, 0f, 0f);   // shiver harder as it gives
        for (int i = 0; i < _srs.Length; i++) _srs[i].color = Color.Lerp(_base[i], new Color(1f, 0.6f, 0.55f, _base[i].a), k * 0.6f);
        if (_t >= delay)
        {
            _down = true; _t = 0f; _col.enabled = false; transform.position = _home;
            for (int i = 0; i < _srs.Length; i++) { var c = _base[i]; c.a = 0f; _srs[i].color = c; }
            CrumbleBits(transform.position, transform.lossyScale);
        }
    }

    static void CrumbleBits(Vector3 p, Vector3 size)
    {
        int n = Mathf.Clamp(Mathf.RoundToInt(size.x * 3), 4, 14);
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("bit");
            go.transform.position = p + new Vector3((i / (float)(n - 1) - 0.5f) * size.x, 0, -0.1f);
            go.transform.localScale = Vector3.one * Random.Range(0.18f, 0.32f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            sr.color = new Color(0.82f, 0.72f, 0.6f); sr.sortingOrder = 3;
            go.AddComponent<FallingBit>().v = new Vector2(Random.Range(-2f, 2f), Random.Range(1f, 3.5f));
        }
    }
}

public class FallingBit : MonoBehaviour
{
    public Vector2 v; float _life = 1.2f;
    void Update()
    {
        v.y -= 30f * Time.deltaTime;
        transform.position += (Vector3)(v * Time.deltaTime);
        transform.Rotate(0, 0, 400f * Time.deltaTime);
        _life -= Time.deltaTime;
        if (_life <= 0) Destroy(gameObject);
    }
}

/// Sakura coin: the local player picks it up → +1 coin saved to the profile, shown on the HUD and in the menu.
public class SakuraCoin : MonoBehaviour
{
    Vector3 _home; float _ph; bool _taken;
    void Start() { _home = transform.position; _ph = _home.x * 0.7f; }
    void Update()
    {
        if (_taken)
        {
            transform.position += Vector3.up * 4f * Time.deltaTime;
            transform.localScale *= 1f - 4f * Time.deltaTime;
            if (transform.localScale.x < 0.05f) Destroy(gameObject);
            return;
        }
        transform.position = _home + Vector3.up * Mathf.Sin(Time.time * 3f + _ph) * 0.12f;
        float sx = Mathf.Abs(Mathf.Cos(Time.time * 2.2f + _ph));     // coin "spin"
        transform.localScale = new Vector3(0.4f + 0.6f * sx, 1f, 1f) * 0.9f;
    }
    void OnTriggerEnter2D(Collider2D other)
    {
        if (_taken) return;
        var pc = other.GetComponent<PlayerController>();
        if (pc == null || !pc.isActiveAndEnabled) return;   // bots carry a disabled PlayerController
        _taken = true;
        var c = GetComponent<Collider2D>(); if (c) c.enabled = false;
        CoinHud.Add(1);
    }

    static Sprite _spr;
    public static Sprite CoinSprite
    {
        get
        {
            if (_spr != null) return _spr;
            const int S = 16;
            var t = new Texture2D(S, S) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var clear = new Color(0, 0, 0, 0);
            Color rim = new Color(0.55f, 0.32f, 0.08f), gold = new Color(1f, 0.8f, 0.25f), hi = new Color(1f, 0.95f, 0.65f), pink = new Color(1f, 0.55f, 0.75f), pinkD = new Color(0.85f, 0.3f, 0.5f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = x - 7.5f, dy = y - 7.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = clear;
                    if (r < 7.6f) c = rim;
                    if (r < 6.4f) c = (dx + dy < -2f) ? hi : gold;
                    // five-petal sakura in the middle
                    float a = Mathf.Atan2(dy, dx), pr = 2.2f + 1.6f * Mathf.Abs(Mathf.Cos(a * 2.5f));
                    if (r < pr && r < 5.2f) c = r < 1.3f ? pinkD : pink;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return _spr = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 20f);
        }
    }
}

/// Coin counter: race HUD chip ("+N" this race) and profile persistence; also keeps the menu's MM_Coins label real.
public static class CoinHud
{
    static int _race; static UnityEngine.UI.Text _label; static GameObject _chip; static float _pop;
    static PlayerProfile _profile;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        LoadProfile();
        var go = new GameObject("CoinHudDriver"); Object.DontDestroyOnLoad(go); go.AddComponent<CoinHudDriver>();
    }

    static void LoadProfile()
    {
        if (_profile != null) return;
        try { Repos.Profile?.Get(p => { _profile = p; RefreshMenu(); }); } catch (System.Exception e) { Debug.LogWarning("[Coins] " + e.Message); }
    }

    public static void ResetRace() { _race = 0; if (_label) _label.text = "0"; }

    public static void Add(int n)
    {
        _race += n; _pop = 0.25f;
        Ensure(); if (_label) _label.text = _race.ToString();
        LoadProfile();
        if (_profile != null) { _profile.coins += n; Repos.Profile.Save(_profile, _ => { }); RefreshMenu(); }
    }

    static void RefreshMenu()
    {
        LoadProfile();
        if (_profile == null) return;
        var t = GameObject.Find("MM_Coins");
        if (t != null && t.TryGetComponent<UnityEngine.UI.Text>(out var tx))
            tx.text = _profile.coins.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", " ");
    }

    static void Ensure()
    {
        if (_chip != null) return;
        var canvasGo = new GameObject("CoinHud");
        var cv = canvasGo.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 500;
        var sc = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
        sc.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
        _chip = new GameObject("chip");
        _chip.transform.SetParent(canvasGo.transform, false);
        var rt = _chip.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0, -96); rt.sizeDelta = new Vector2(170, 64);
        var bg = _chip.AddComponent<UnityEngine.UI.Image>(); bg.color = new Color(0.08f, 0.06f, 0.16f, 0.7f);
        var ic = new GameObject("ic"); ic.transform.SetParent(_chip.transform, false);
        var irt = ic.AddComponent<RectTransform>(); irt.anchorMin = irt.anchorMax = new Vector2(0, 0.5f); irt.anchoredPosition = new Vector2(38, 0); irt.sizeDelta = new Vector2(48, 48);
        ic.AddComponent<UnityEngine.UI.Image>().sprite = SakuraCoin.CoinSprite;
        var lt = new GameObject("n"); lt.transform.SetParent(_chip.transform, false);
        var lrt = lt.AddComponent<RectTransform>(); lrt.anchorMin = new Vector2(0, 0); lrt.anchorMax = new Vector2(1, 1); lrt.offsetMin = new Vector2(70, 0); lrt.offsetMax = new Vector2(-10, 0);
        _label = lt.AddComponent<UnityEngine.UI.Text>();
        _label.font = Resources.Load<Font>("Fonts/RussoOne") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _label.fontSize = 40; _label.alignment = TextAnchor.MiddleLeft; _label.color = new Color(1f, 0.92f, 0.6f);
        Object.DontDestroyOnLoad(canvasGo);
    }

    class CoinHudDriver : MonoBehaviour
    {
        float _menuT;
        void Update()
        {
            var hudRoot = UIManager.Instance != null ? UIManager.Instance.hudRoot : null;
            if (_chip == null && hudRoot != null && hudRoot.activeInHierarchy && SakuraCoinCount() > 0) Ensure();
            if (_chip != null)
            {
                // visible only while the race HUD is up on a map that has coins
                var hud = UIManager.Instance != null ? UIManager.Instance.hudRoot : null;
                bool on = hud != null && hud.activeInHierarchy && (SakuraCoinCount() > 0 || _race > 0);
                if (hud == null || !hud.activeInHierarchy) _race = 0;   // back in the menu → next race counts from 0
                if (_label) _label.text = _race.ToString();
                _chip.SetActive(on);
                _pop = Mathf.Max(0, _pop - Time.unscaledDeltaTime);
                _chip.transform.localScale = Vector3.one * (1f + _pop * 1.2f);
            }
            _menuT -= Time.unscaledDeltaTime;
            if (_menuT <= 0) { _menuT = 1f; RefreshMenu(); }
        }
        int _cnt; float _cntT;
        int SakuraCoinCount()
        {
            _cntT -= Time.unscaledDeltaTime;
            if (_cntT <= 0) { _cntT = 0.5f; _cnt = FindObjectsByType<SakuraCoin>(FindObjectsSortMode.None).Length; }
            return _cnt;
        }
    }
}

/// Zipline: a cable from a high anchor A to a low anchor B. Touch it mid-air → you hang under it and
/// ride down, speeding up; JUMP lets go early (with a hop), at the end you fly off with the ride's speed.
/// Human player only (like ropes).
public class Zipline : MonoBehaviour
{
    public Vector2 a, b;                       // a = high end, b = low end (world)
    const float GRAB_R = 0.8f, HANG = 1.05f, V0 = 6f, ACC = 9f, VMAX = 17f;
    PlayerController _pc; Rigidbody2D _rb;
    bool _held; float _s, _v, _cool, _prevG; Transform _handle;

    void Start()
    {
        var lr = gameObject.AddComponent<LineRenderer>();
        lr.positionCount = 2; lr.useWorldSpace = true; lr.SetPosition(0, a); lr.SetPosition(1, b);
        lr.startWidth = lr.endWidth = 0.09f;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = lr.endColor = new Color(0.2f, 0.18f, 0.24f); lr.sortingOrder = 4;
        Post(a); Post(b);
        var h = new GameObject("Handle"); h.transform.SetParent(transform, false);
        var sr = h.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 1f), 4f);
        sr.color = new Color(0.95f, 0.75f, 0.2f); sr.sortingOrder = 5;
        h.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
        _handle = h.transform; _handle.position = a + (b - a).normalized * 0.6f;
        foreach (var r in FindObjectsByType<RacePlayer>(FindObjectsSortMode.None))
            if (r.isHuman) { _pc = r.GetComponent<PlayerController>(); _rb = r.GetComponent<Rigidbody2D>(); }
    }

    void Post(Vector2 p)
    {
        var go = new GameObject("Post"); go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(p.x, p.y - 0.9f, 0.05f);
        go.transform.localScale = new Vector3(0.28f, 2.1f, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        sr.color = new Color(0.45f, 0.28f, 0.16f); sr.sortingOrder = -1;
    }

    void Update()
    {
        if (!_held || _pc == null) return;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if ((kb != null && kb.spaceKey.wasPressedThisFrame) || TouchInput.jumpDown) Release(true);
    }

    void FixedUpdate()
    {
        _cool -= Time.fixedDeltaTime;
        if (_pc == null || _rb == null || !_pc.isActiveAndEnabled) return;
        var rm = RaceManager.Instance; bool racing = rm == null || rm.IsRacing;
        Vector2 ab = b - a; float len = ab.magnitude; Vector2 dir = ab / len;
        if (!_held)
        {
            if (!racing || _cool > 0f || _pc.IsGrounded || !_pc.canControl) return;
            Vector2 grab = _rb.position + Vector2.up * HANG;                 // hands above the head
            float t = Mathf.Clamp01(Vector2.Dot(grab - a, ab) / ab.sqrMagnitude);
            if (t < 0.97f && Vector2.Distance(grab, a + ab * t) < GRAB_R)
            {
                _held = true; _s = t * len; _v = Mathf.Max(V0, Vector2.Dot(_rb.linearVelocity, dir));
                _pc.canControl = false; _prevG = _rb.gravityScale; _rb.gravityScale = 0f;
            }
            return;
        }
        if (!racing || !_pc.gameObject.activeInHierarchy) { Release(false); return; }
        Vector2 want = a + dir * _s + Vector2.down * HANG;
        if (Vector2.Distance(_rb.position, want) > 2.5f) { Release(false); return; }   // respawned away
        float dt = Time.fixedDeltaTime;
        _v = Mathf.Min(VMAX, _v + ACC * Mathf.Max(0.3f, -dir.y) * dt);
        _s += _v * dt;
        _handle.position = a + dir * Mathf.Min(_s, len);
        if (_s >= len) { _s = len; Release(false); return; }
        Vector2 next = a + dir * _s + Vector2.down * HANG;
        _rb.linearVelocity = (next - _rb.position) / dt;
    }

    void Release(bool jump)
    {
        if (!_held) return;
        _held = false; _cool = 0.6f;
        _rb.gravityScale = _prevG;
        Vector2 dir = (b - a).normalized;
        Vector2 v = dir * _v; if (jump) v.y += 8f; else v.y = Mathf.Max(v.y, -4f);
        _rb.linearVelocity = new Vector2(Mathf.Clamp(v.x, -16f, 16f), Mathf.Clamp(v.y, -10f, 18f));
        _pc.canControl = RaceManager.Instance == null || RaceManager.Instance.IsRacing;
        _pc.RefillAirJump();
        _handle.position = a + dir * 0.6f;
    }

    void OnDisable() { if (_held) Release(false); }
}
