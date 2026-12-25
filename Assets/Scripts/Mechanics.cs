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
        Sfx.Hold("wind", 0.45f);
    }
}

/// Platform that cracks when stood on and falls apart after `delay`, then comes back.
/// T57: the collapse lands ON a beat of the music grid (the beat nearest to `delay`, never sooner than 70 % of it) and it
/// comes back on a beat too — a row of tiles breaks in rhythm under the crowd instead of a ragged clatter.
public class CrumblePlatform : MonoBehaviour
{
    public float delay = 0.55f, downTime = 2.6f;
    Collider2D _col; SpriteRenderer[] _srs; Color[] _base;
    float _t = -1f, _dly = 0.55f; Vector3 _home; bool _down; static int _logN;
    public static readonly System.Collections.Generic.List<CrumblePlatform> All = new System.Collections.Generic.List<CrumblePlatform>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }
    /// CV2 bots: shaking or gone → wait at the edge instead of running onto it
    public bool Unsafe => _down || _t >= 0f;
    /// 0 = whole, 0..1 = shaking (how far along), 1 = gone
    public float Danger => _down ? 1f : _t >= 0f ? Mathf.Clamp01(_t / Mathf.Max(0.05f, _dly)) : 0f;
    public Vector3 Home => _home;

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
        if (c.rigidbody == null || GhostFly.IsPhys(c.rigidbody)) return;   // M1: a ghost's weight breaks nothing
        foreach (var ct in c.contacts) if (ct.normal.y < -0.5f) { _t = 0f; _dly = OnBeatDelay(delay); return; }   // something is standing on top
    }

    void Update()
    {
        if (_down)
        {
            // E3 final: broken tiers come back only after a long while (P1: never-coming-back tiers cut every path up)
            if (RaceManager.SurvivalOn && _home.y < RisingHazard.SurvivalLevel + 0.5f) return;   // drowned: stays gone
            _t += Time.deltaTime;
            float back = RaceManager.SurvivalOn ? 6.5f : downTime;
            if (_t >= back && (BeatClock.OnBeat || _t >= back + Beat.LEN / Beat.K + 0.05f))   // T57: back on a beat
            {
                _down = false; _t = -1f; _col.enabled = true; transform.position = _home;
                for (int i = 0; i < _srs.Length; i++) _srs[i].color = _base[i];
            }
            else if (_t > (RaceManager.SurvivalOn ? 6.5f : downTime) - 0.4f)
            {
                float a = Mathf.Min(1f, (_t - ((RaceManager.SurvivalOn ? 6.5f : downTime) - 0.4f)) / 0.4f);
                for (int i = 0; i < _srs.Length; i++) { var c = _base[i]; c.a *= a * 0.6f; _srs[i].color = c; }
            }
            return;
        }
        if (_t < 0f) return;
        _t += Time.deltaTime;
        float k = Mathf.Min(1f, _t / _dly);
        transform.position = _home + new Vector3(Mathf.Sin(_t * 70f) * 0.05f * k, 0f, 0f);   // shiver harder as it gives
        for (int i = 0; i < _srs.Length; i++) _srs[i].color = Color.Lerp(_base[i], new Color(1f, 0.6f, 0.55f, _base[i].a), k * 0.6f);
        if (_t >= _dly)
        {
            _down = true; _t = 0f; _col.enabled = false; transform.position = _home;
            for (int i = 0; i < _srs.Length; i++) { var c = _base[i]; c.a = 0f; _srs[i].color = c; }
            CrumbleBits(transform.position, transform.lossyScale); Sfx.Play("crumble", 0.8f);
            if (_logN < 6) { _logN++; Debug.Log($"[T57] crumble beat-phase={Beat.Phase:F2} wait={_dly:F2}s"); }
        }
    }

    /// T57: real seconds from now to the beat nearest `d` seconds ahead (at least 0.7 d away)
    static float OnBeatDelay(float d)
    {
        float k = Mathf.Max(0.1f, Beat.K), now = Beat.T, target = now + d * k;
        float snap = Mathf.Round(target / Beat.LEN) * Beat.LEN;
        if (snap < now + 0.7f * d * k) snap += Beat.LEN;
        return (snap - now) / k;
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
    Vector3 _home; float _ph; bool _taken, _gone;
    static readonly List<SakuraCoin> _all = new List<SakuraCoin>();
    void Start() { _home = transform.position; _ph = _home.x * 0.7f; }
    void OnEnable() { if (!_all.Contains(this)) _all.Add(this); }
    void OnDestroy() { _all.Remove(this); }
    public static int Live => _all.Count;
    /// Review 2026-12-19: coins were destroyed for good — rounds 2-4 and Play Again had none. Now every round
    /// (RaceManager countdown) brings them all back.
    public static void ResetAll()
    {
        foreach (var c in _all)
        {
            if (c == null || c._secret != null) continue;   // hub secrets keep their once-a-day state
            c._taken = c._gone = false;
            if (c.TryGetComponent<SpriteRenderer>(out var sr)) sr.enabled = true;
            if (c.TryGetComponent<Collider2D>(out var col)) col.enabled = true;
            if (c._home != Vector3.zero) c.transform.position = c._home;
            c.transform.localScale = Vector3.one * 0.9f;
        }
    }
    void Update()
    {
        if (_gone) return;
        if (_taken)
        {
            transform.position += Vector3.up * 4f * Time.deltaTime;
            transform.localScale *= 1f - 4f * Time.deltaTime;
            if (transform.localScale.x < 0.05f) { _gone = true; if (TryGetComponent<SpriteRenderer>(out var sr)) sr.enabled = false; }
            return;
        }
        transform.position = _home + Vector3.up * Mathf.Sin(Time.time * 3f + _ph) * 0.12f;
        float sx = Mathf.Abs(Mathf.Cos(Time.time * 2.2f + _ph));     // coin "spin"
        transform.localScale = new Vector3(0.4f + 0.6f * sx, 1f, 1f) * (_secret != null ? 1.3f : 0.9f);
    }
    void OnTriggerEnter2D(Collider2D other)
    {
        if (_taken) return;
        var pc = other.GetComponent<PlayerController>();
        if (pc == null || !pc.isActiveAndEnabled) return;   // bots carry a disabled PlayerController
        if (GhostFly.IsPhys(pc)) return;                     // M1: a ghost takes nothing from the race
        _taken = true;
        var c = GetComponent<Collider2D>(); if (c) c.enabled = false;
        if (_secret != null)
        {   // B5: hub secret — big reward once per day per spot
            PlayerPrefs.SetString("HUBSECRET_" + _secret, Today); PlayerPrefs.Save();
            CoinHud.Add(SECRET_COINS); CoinHud.Flush();
            Sfx.Play("coin", 1f, 0f, 0f);
            HubHud.ShowSecret(SECRET_COINS); Achievements.Bump("secret"); Missions.Bump("secret"); Achievements.Check();
            Debug.Log($"[Hub] secret {_secret} +{SECRET_COINS} coins (total {CoinHud.Coins})");
            return;
        }
        CoinHud.Add(1); Achievements.Bump("coin"); Sfx.Play("coin", 0.7f, 0.02f, 0.02f);
    }

    // ── B5 hub secrets ─────────────────────────────────────────────────────
    public const int SECRET_COINS = 25;
    string _secret;
    static string Today => System.DateTime.Now.ToString("yyyy-MM-dd");
    public static bool SecretTakenToday(string id) => PlayerPrefs.GetString("HUBSECRET_" + id, "") == Today;
    /// Turns this coin into a once-a-day hub secret; already found today → a faint ghost you can't pick up.
    public void MakeSecret(string id)
    {
        _secret = id;
        transform.localScale = Vector3.one * 1.3f;
        if (!SecretTakenToday(id)) return;
        _taken = false;
        if (TryGetComponent<Collider2D>(out var col)) col.enabled = false;
        if (TryGetComponent<SpriteRenderer>(out var sr)) sr.color = new Color(1f, 1f, 1f, 0.28f);
        Debug.Log($"[Hub] secret {id} already found today (ghost)");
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

    /// U78: drop the cached profile (progress reset) so nothing stale is written back.
    public static void Forget() { _profile = null; _dirty = false; }

    public static void ResetRace() { _race = 0; if (_label) _label.text = "0"; }

    public static int Coins { get { LoadProfile(); return _profile != null ? _profile.coins : 0; } }
    public static bool TrySpend(int n)
    {
        LoadProfile();
        if (_profile == null || _profile.coins < n) return false;
        _profile.coins -= n; Repos.Profile.Save(_profile, _ => { }); RefreshMenu();
        return true;
    }
    public static void Add(int n)
    {
        _race += n; _pop = 0.25f;
        Ensure(); if (_label) _label.text = _race.ToString();
        LoadProfile();
        if (_profile != null) { _profile.coins += n; _dirty = true; }   // saved once at race end / pause / tab hide (PlayerPrefs.Save = IndexedDB write → hitch on iPhone)
    }
    static bool _dirty;
    public static void Flush() { if (_dirty && _profile != null) { _dirty = false; Repos.Profile.Save(_profile, _ => { }); RefreshMenu(); } }

    public static void RefreshMenu()
    {
        LoadProfile();
        if (_profile == null) return;
        var t = GameObject.Find("MM_Coins");
        if (t != null && t.TryGetComponent<UnityEngine.UI.Text>(out var tx))
            tx.text = _profile.coins.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", " ");
        Normalize();
        // real level badge + XP bar (were hard-coded "8" and a fixed bar)
        var lv = GameObject.Find("MM_Lvl");
        if (lv != null) { var lt = lv.GetComponentInChildren<UnityEngine.UI.Text>(); if (lt != null) lt.text = Mathf.Max(1, _profile.level).ToString(); }
        var xp = GameObject.Find("MM_Xp");
        if (xp != null && xp.transform.childCount > 0)
        {
            var f = xp.transform.GetChild(0) as RectTransform;
            float w = ((RectTransform)xp.transform).sizeDelta.x;
            if (f != null) f.sizeDelta = new Vector2(w * Mathf.Clamp01(_profile.xp / (float)XpToNext(_profile.level)), 0f);
            var cap = xp.transform.Find("Cap");   // "120 / 260 XP" caption added by the lobby skin
            if (cap != null && cap.TryGetComponent<UnityEngine.UI.Text>(out var ct))
                ct.text = _profile.xp + " / <color=#E91E63>" + XpToNext(_profile.level) + " XP</color>";
        }
    }

    public static int XpToNext(int level) => 100 + 40 * Mathf.Max(1, level);

    /// G2: a stored profile can carry level 0 / xp above the threshold (old saves) → the badge showed "0" next to "340 XP".
    /// Roll the surplus XP into levels so badge, bar and caption always agree.
    static void Normalize()
    {
        if (_profile == null) return;
        bool ch = false;
        if (_profile.level < 1) { _profile.level = 1; ch = true; }
        if (_profile.xp < 0) { _profile.xp = 0; ch = true; }
        while (_profile.xp >= XpToNext(_profile.level)) { _profile.xp -= XpToNext(_profile.level); _profile.level++; ch = true; }
        if (ch) Repos.Profile.Save(_profile, _ => { });
    }
    public static int Level { get { LoadProfile(); Normalize(); return _profile != null ? _profile.level : 1; } }
    public static int Xp { get { LoadProfile(); Normalize(); return _profile != null ? _profile.xp : 0; } }

    /// End-of-game rewards (built-in maps only, so editor/community maps can't farm coins).
    /// Returns a short "+60 coins · +80 XP" line, or "" if nothing was granted.
    /// U31: breakdown of the last Grant for the results screen (place coins, round bonus, XP, level before/after).
    public struct GrantInfo { public bool valid; public int place, rounds, placeCoins, roundCoins, firstWin, xp, lv0, xp0, lv1, xp1, coins0; }
    /// U15: the first WIN of each local day doubles the place + round coins.
    static string Day => System.DateTime.Now.ToString("yyyy-MM-dd");
    public static bool FirstWinDoneToday => PlayerPrefs.GetString("u15_firstwin_day", "") == Day;
    public static GrantInfo Last;
    public static string Grant(int place, int roundsSurvived, bool won)
    {
        LoadProfile();
        if (_profile == null) return "";
        Normalize();
        int placeCoins = place == 1 ? 60 : place == 2 ? 35 : place == 3 ? 20 : 10, roundCoins = 5 * Mathf.Max(0, roundsSurvived);
        int coins = placeCoins + roundCoins, firstWin = 0;
        if (won && !FirstWinDoneToday) { firstWin = coins; coins += firstWin; PlayerPrefs.SetString("u15_firstwin_day", Day); PlayerPrefs.Save(); }
        int xpGain = 20 * Mathf.Max(1, roundsSurvived) + (won ? 50 : 0);
        Last = new GrantInfo { valid = true, place = place, rounds = Mathf.Max(0, roundsSurvived), placeCoins = placeCoins, roundCoins = roundCoins, firstWin = firstWin,
                               xp = xpGain, lv0 = _profile.level, xp0 = _profile.xp, coins0 = _profile.coins };
        _profile.coins += coins; _profile.xp += xpGain;
        bool up = false;
        while (_profile.xp >= XpToNext(_profile.level)) { _profile.xp -= XpToNext(_profile.level); _profile.level++; up = true; }
        Last.lv1 = _profile.level; Last.xp1 = _profile.xp;
        Repos.Profile.Save(_profile, _ => { }); RefreshMenu();
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        return ru ? $"+{coins} монет  ·  +{xpGain} XP" + (up ? $"  ·  УРОВЕНЬ {_profile.level}!" : "")
                  : $"+{coins} coins  ·  +{xpGain} XP" + (up ? $"  ·  LEVEL {_profile.level}!" : "");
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
        var chipTex = Resources.Load<Texture2D>("UI/hud_chip_sm");   // slanted lobby chip, like the round/timer pills
        if (chipTex != null) { bg.sprite = Sprite.Create(chipTex, new Rect(0, 0, chipTex.width, chipTex.height), new Vector2(0.5f, 0.5f), 100f); bg.color = Color.white; }
        var ic = new GameObject("ic"); ic.transform.SetParent(_chip.transform, false);
        var irt = ic.AddComponent<RectTransform>(); irt.anchorMin = irt.anchorMax = new Vector2(0, 0.5f); irt.anchoredPosition = new Vector2(38, 0); irt.sizeDelta = new Vector2(48, 48);
        ic.AddComponent<UnityEngine.UI.Image>().sprite = SakuraCoin.CoinSprite;
        var lt = new GameObject("n"); lt.transform.SetParent(_chip.transform, false);
        var lrt = lt.AddComponent<RectTransform>(); lrt.anchorMin = new Vector2(0, 0); lrt.anchorMax = new Vector2(1, 1); lrt.offsetMin = new Vector2(70, 0); lrt.offsetMax = new Vector2(-10, 0);
        _label = lt.AddComponent<UnityEngine.UI.Text>();
        _label.font = Resources.Load<Font>("Fonts/RussoOne") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _label.fontSize = 40; _label.fontStyle = FontStyle.Italic; _label.alignment = TextAnchor.MiddleLeft; _label.color = new Color(1f, 0.92f, 0.6f);
        Object.DontDestroyOnLoad(canvasGo);
    }

    static int _shownRace = -1;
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
                if (hud == null || !hud.activeInHierarchy) { _race = 0; Flush(); }   // back in the menu → save + next race counts from 0
                if (_label && _race != _shownRace) { _shownRace = _race; _label.text = _race.ToString(); }
                _chip.SetActive(on);
                _pop = Mathf.Max(0, _pop - Time.unscaledDeltaTime);
                _chip.transform.localScale = Vector3.one * (1f + _pop * 1.2f);
            }
            _menuT -= Time.unscaledDeltaTime;
            if (_menuT <= 0)
            {
                _menuT = 1f;
                var h = UIManager.Instance != null ? UIManager.Instance.hudRoot : null;
                if (h == null || !h.activeInHierarchy) RefreshMenu();   // no menu work while racing
            }
        }
        void OnApplicationPause(bool p) { if (p) Flush(); }
        void OnApplicationFocus(bool f) { if (!f) Flush(); }
        int _cnt; float _cntT;
        int SakuraCoinCount()
        {
            _cntT -= Time.unscaledDeltaTime;
            if (_cntT <= 0) { _cntT = 0.5f; _cnt = SakuraCoin.Live; }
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
        _s += _v * dt; Sfx.Hold("zip", 0.35f + 0.3f * _v / VMAX);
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

/// Floating power-up orb. kind 0 = SHIELD (absorbs one spike/saw hit), 1 = BOOST (2.5 s of extra speed).
/// Human player only; the orb comes back 8 s after it was taken.
public class PowerUp : MonoBehaviour
{
    public int kind;
    Vector3 _home; float _gone = -1f; SpriteRenderer _sr; Collider2D _col; Transform _glow;
    void Start()
    {
        _home = transform.position; _sr = GetComponent<SpriteRenderer>(); _col = GetComponent<Collider2D>();
        var g = new GameObject("glow"); g.transform.SetParent(transform, false); g.transform.localPosition = new Vector3(0, 0, 0.05f);
        var gs = g.AddComponent<SpriteRenderer>(); gs.sprite = GlowSprite(); gs.sortingOrder = 2;
        gs.color = kind == 0 ? new Color(0.4f, 0.9f, 1f, 0.45f) : new Color(1f, 0.6f, 0.2f, 0.45f);
        g.transform.localScale = Vector3.one * 2.2f; _glow = g.transform;
    }
    void Update()
    {
        if (_gone >= 0f)
        {
            _gone += Time.deltaTime;
            if (_gone > 8f) { _gone = -1f; _sr.enabled = true; _col.enabled = true; _glow.gameObject.SetActive(true); }
            return;
        }
        transform.position = _home + Vector3.up * Mathf.Sin(Time.time * 2.4f + _home.x) * 0.15f;
        _glow.localScale = Vector3.one * (2.1f + Mathf.Sin(Time.time * 5f) * 0.25f);
    }
    void OnTriggerEnter2D(Collider2D other)
    {
        if (_gone >= 0f || RaceManager.Gathering) return;   // B4 lobby: power-ups wait for the race
        var pc = other.GetComponent<PlayerController>();
        if (pc == null || !pc.isActiveAndEnabled) return;
        if (GhostFly.IsPhys(pc)) return;                     // M1: ghosts don't steal power-ups
        if (!pc.TryGetComponent<RacerBuffs>(out var buffs)) buffs = pc.gameObject.AddComponent<RacerBuffs>();
        if (kind == 0) buffs.GiveShield(); else buffs.GiveBoost();
        Sfx.Play(kind == 0 ? "shield" : "boost");
        _gone = 0f; _sr.enabled = false; _col.enabled = false; _glow.gameObject.SetActive(false);
    }

    static Sprite _glowSpr; static Sprite[] _orb = new Sprite[2];
    public static Sprite GlowSprite()
    {
        if (_glowSpr != null) return _glowSpr;
        var t = new Texture2D(32, 32) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            { float r = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 16f; t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Max(0, 1 - r), 2))); }
        t.Apply();
        return _glowSpr = Sprite.Create(t, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 32f);
    }
    public static Sprite OrbSprite(int kind)
    {
        if (_orb[kind] != null) return _orb[kind];
        const int S = 16;
        var t = new Texture2D(S, S) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color rim = kind == 0 ? new Color(0.1f, 0.45f, 0.7f) : new Color(0.7f, 0.25f, 0.05f);
        Color body = kind == 0 ? new Color(0.45f, 0.9f, 1f) : new Color(1f, 0.62f, 0.15f);
        Color mark = Color.white, clear = new Color(0, 0, 0, 0);
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float dx = x - 7.5f, dy = y - 7.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
            Color c = clear;
            if (r < 7.6f) c = rim;
            if (r < 6.5f) c = body;
            if (r < 6.5f && dx < -2 && dy > 2 && r > 3.5f) c = Color.Lerp(body, Color.white, 0.6f);
            if (kind == 0)
            {   // shield emblem: a little crest
                bool crest = Mathf.Abs(dx) < 3f - Mathf.Max(0, -dy - 1) * 0.9f && dy < 3f && dy > -4.5f;
                if (crest && r < 5.5f) c = mark;
                if (crest && Mathf.Abs(dx) < 0.6f && dy > -3 && dy < 2) c = rim;
            }
            else
            {   // boost emblem: double chevron >>
                for (int k = 0; k < 2; k++) { float cx = -2.5f + k * 3.2f; if (Mathf.Abs(dx - cx - (2f - Mathf.Abs(dy)) * 0.9f) < 0.8f && Mathf.Abs(dy) < 3.2f) c = mark; }
            }
            t.SetPixel(x, y, c);
        }
        t.Apply();
        return _orb[kind] = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 16f);
    }
}

/// Buffs on the human racer: a shield bubble that eats one small hazard (spikes / saw), and a speed boost.
public class RacerBuffs : MonoBehaviour
{
    public bool Shielded => _shield;
    bool _shield; float _invuln, _boostT; float _baseSpeed = -1f;
    SpriteRenderer _bubble; PlayerController _pc; Rigidbody2D _rb;

    void Awake() { _pc = GetComponent<PlayerController>(); _rb = GetComponent<Rigidbody2D>(); }

    public void GiveShield()
    {
        _shield = true;
        if (_bubble == null)
        {
            var g = new GameObject("ShieldBubble"); g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0, 0.15f, -0.05f);
            _bubble = g.AddComponent<SpriteRenderer>(); _bubble.sprite = PowerUp.GlowSprite(); _bubble.sortingOrder = 6;
        }
        _bubble.enabled = true;
        UIManager.Instance?.ShowMessage("SHIELD!", new Color(0.5f, 0.9f, 1f));
    }

    public void PopShield()
    {
        if (!_shield) return;
        _shield = false; _invuln = 0.6f; if (_bubble) _bubble.enabled = false;
    }

    public void GiveBoost()
    {
        if (_pc == null) return;
        _pc.orbBonus = 4.5f;
        _boostT = 2.5f;
        UIManager.Instance?.ShowMessage("BOOST!", new Color(1f, 0.7f, 0.25f));
    }

    /// Called by a small KillZone: true = the hit was absorbed (no respawn).
    public bool TryAbsorb()
    {
        if (_invuln > 0f) return true;
        if (!_shield) return false;
        _shield = false; _invuln = 1.0f;
        if (_bubble) _bubble.enabled = false;
        if (_rb) _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, 13f);   // pop up off the spikes
        _pc?.RefillAirJump();
        CameraFollow.Instance?.Shake(0.15f, 0.15f); Sfx.Play("shield_pop");
        return true;
    }

    void Update()
    {
        if (_invuln > 0f) _invuln -= Time.deltaTime;
        if (_bubble != null && _bubble.enabled)
        {
            float s = 2.3f + Mathf.Sin(Time.time * 6f) * 0.08f;
            _bubble.transform.localScale = new Vector3(s / Mathf.Max(0.01f, transform.localScale.x), s / Mathf.Max(0.01f, transform.localScale.y), 1f);
            _bubble.color = new Color(0.45f, 0.9f, 1f, 0.38f + Mathf.Sin(Time.time * 6f) * 0.06f);
        }
        if (_boostT > 0f)
        {
            _boostT -= Time.deltaTime;
            if (_boostT <= 0f && _pc != null) _pc.orbBonus = 0f;
        }
    }

    /// New race / respawn at start: drop everything.
    public void Clear()
    {
        _shield = false; _invuln = 0f; if (_bubble) _bubble.enabled = false;
        if (_pc != null) _pc.orbBonus = 0f;
        _boostT = 0f;
    }
}

/// Ghost of your best run on each built-in/custom map: records the human while racing; on a new best
/// finish it is saved (PlayerPrefs); next race a see-through copy of you runs that line.
public class GhostRun : MonoBehaviour
{
    const float DT = 1f / 15f;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { var go = new GameObject("GhostRun"); DontDestroyOnLoad(go); go.AddComponent<GhostRun>(); }

    bool _wasRacing; float _t0, _acc; string _key; RacePlayer _hp; bool _done;
    readonly List<Vector3> _rec = new List<Vector3>();      // x, y, facing(+-1)
    List<Vector3> _ghost; float _ghostTime; SpriteRenderer _gsr; Sprite[] _run; Sprite _jump, _fall, _idle; float _ghostH = 1.9f;

    void Update()
    {
        var rm = RaceManager.Instance;
        bool racing = rm != null && rm.IsRacing && CustomMapRace.Current != null && (!BotSim.Active || BotSim.Mech);
        if (racing && !_wasRacing) Begin();
        if (!racing && _wasRacing) End();
        _wasRacing = racing;
        if (!racing || _hp == null) return;
        float t = Time.time - _t0;
        if (!_done)
        {
            _acc += Time.deltaTime;
            while (_acc >= DT) { _acc -= DT; var p = _hp.transform.TransformPoint(new Vector3(0f, -0.5f, 0f)); var r = _hp.GetComponent<Rigidbody2D>(); _rec.Add(new Vector3(p.x, p.y, r != null && r.linearVelocity.x < -0.1f ? -1 : 1)); }
            if (_hp.hasFinished) { _done = true; Save(t); }
        }
        DriveGhost(t);
    }

    void Begin()
    {
        _hp = null;
        foreach (var r in FindObjectsByType<RacePlayer>(FindObjectsSortMode.None)) if (r.isHuman) _hp = r;
        _rec.Clear(); _acc = 0; _done = false; _t0 = Time.time;
        _key = "ghost_" + CustomMapRace.Current.name;
        _ghost = Load(_key, out _ghostTime);
        if (_ghost != null) MakeGhostVisual();
        else if (_gsr) _gsr.gameObject.SetActive(false);
    }

    void End() { if (_gsr) _gsr.gameObject.SetActive(false); }

    void Save(float time)
    {
        float best = PlayerPrefs.GetFloat(_key + "_t", 1e9f);
        if (time >= best || _rec.Count < 10) return;
        var sb = new System.Text.StringBuilder();
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var v in _rec) sb.Append(v.x.ToString("F2", ci)).Append(',').Append(v.y.ToString("F2", ci)).Append(',').Append(v.z > 0 ? '1' : '0').Append(';');
        PlayerPrefs.SetString(_key, sb.ToString()); PlayerPrefs.SetFloat(_key + "_t", time);
        PlayerPrefs.SetInt(_key + "_hero", CharacterRunner.PlayerChoice); PlayerPrefs.Save();
        if (best < 1e8f) UIManager.Instance?.ShowMessage($"NEW BEST {time:F1}s  (-{best - time:F1}s)", new Color(1f, 0.85f, 0.3f));
    }

    static List<Vector3> Load(string key, out float time)
    {
        time = PlayerPrefs.GetFloat(key + "_t", 0f);
        var s = PlayerPrefs.GetString(key, "");
        if (string.IsNullOrEmpty(s)) return null;
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        var list = new List<Vector3>();
        foreach (var part in s.Split(';'))
        {
            var f = part.Split(','); if (f.Length < 3) continue;
            list.Add(new Vector3(float.Parse(f[0], ci), float.Parse(f[1], ci), f[2] == "1" ? 1 : -1));
        }
        return list.Count > 1 ? list : null;
    }

    void MakeGhostVisual()
    {
        int hero = Mathf.Clamp(PlayerPrefs.GetInt(_key + "_hero", 0), 0, CharacterRunner.SETS.Length - 1);
        string set = CharacterRunner.SETS[hero];
        _run = new Sprite[4];
        for (int i = 0; i < 4; i++) _run[i] = Spr("Characters/" + set + "_" + i);
        _jump = Spr("Characters/" + set + "_jump") ?? _run[0]; _fall = Spr("Characters/" + set + "_fall") ?? _run[0]; _idle = Spr("Characters/" + set + "_idle") ?? _run[0];
        if (_gsr == null)
        {
            var g = new GameObject("Ghost"); DontDestroyOnLoad(g);
            _gsr = g.AddComponent<SpriteRenderer>(); _gsr.sortingOrder = 1;
        }
        _gsr.gameObject.SetActive(true);
        _gsr.color = new Color(0.75f, 0.88f, 1f, 0.42f);
    }
    static Sprite Spr(string path)
    {
        var tex = Resources.Load<Texture2D>(path); if (tex == null) return null;
        tex.filterMode = FilterMode.Point;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.0f), 100f);
    }

    void DriveGhost(float t)
    {
        if (_ghost == null || _gsr == null) return;
        float f = t / DT; int i = Mathf.FloorToInt(f);
        if (i >= _ghost.Count - 1) { _gsr.gameObject.SetActive(false); return; }   // ghost reached the finish
        Vector3 a = _ghost[i], b = _ghost[i + 1]; float k = f - i;
        Vector2 p = Vector2.Lerp(a, b, k); Vector2 v = ((Vector2)b - (Vector2)a) / DT;
        Sprite s;
        if (v.y > 2f) s = _jump; else if (v.y < -2f) s = _fall;
        else if (Mathf.Abs(v.x) > 1f) s = _run[Mathf.FloorToInt(t * 11f) % 4]; else s = _idle;
        if (s == null) return;
        _gsr.sprite = s; _gsr.flipX = a.z < 0;
        float h = s.bounds.size.y; float sc = h > 0.01f ? _ghostH / h : 1f;
        _gsr.transform.localScale = new Vector3(sc, sc, 1f);
        _gsr.transform.position = new Vector3(p.x, p.y, 0.1f);   // recorded at the feet (same spot the runner art stands on)
    }
}

/// Rising flood (water or lava) in a vertical section: when the human player enters the bottom of the
/// area it starts rising; if it catches your feet you respawn at the checkpoint. Once you get out the top
/// (or respawn) it drains and re-arms. Bots ignore it (it's your personal chase).
public class RisingHazard : MonoBehaviour
{
    public Rect area; public float speed = 1.8f; public bool lava = true;
    /// E3: current lava height in the survival final (bots read it to climb away).
    public static float SurvivalLevel = -999f;
    /// review-2 #3: the lava stops below the highest solid so the final ends as a shove fight, not a same-frame wipe-out
    public static float SurvivalCap = float.PositiveInfinity;
    float _level; bool _rising, _draining; RacePlayer _hp; Transform _body, _surf; SpriteRenderer _bsr, _ssr, _glow;
    static Sprite _px;

    void Start()
    {
        foreach (var r in FindObjectsByType<RacePlayer>(FindObjectsSortMode.None)) if (r.isHuman) _hp = r;
        if (_px == null) _px = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0f), 4f);
        Color body = lava ? new Color(0.95f, 0.32f, 0.08f, 0.88f) : new Color(0.2f, 0.75f, 0.95f, 0.72f);
        Color top = lava ? new Color(1f, 0.85f, 0.3f, 1f) : new Color(0.75f, 0.98f, 1f, 0.95f);
        _body = Quad("flood", body, 5, out _bsr); _surf = Quad("surface", top, 6, out _ssr);
        var g = new GameObject("floodGlow"); g.transform.SetParent(transform, false);
        _glow = g.AddComponent<SpriteRenderer>(); _glow.sprite = PowerUp.GlowSprite(); _glow.sortingOrder = 4;
        _glow.color = lava ? new Color(1f, 0.45f, 0.1f, 0.35f) : new Color(0.4f, 0.85f, 1f, 0.25f);
        _level = area.yMin - 2f; Apply();   // starts 2 below the floor: ~1 s of grace before it shows
    }
    Transform Quad(string n, Color c, int order, out SpriteRenderer sr)
    {
        var go = new GameObject(n); go.transform.SetParent(transform, false);
        sr = go.AddComponent<SpriteRenderer>(); sr.sprite = _px; sr.color = c; sr.sortingOrder = order;
        return go.transform;
    }

    float _survT;
    readonly List<(RacePlayer r, float y)> _survHit = new List<(RacePlayer r, float y)>();
    void Update()
    {
        // E3 survival final: the lava rises for EVERYONE from GO (+3 s grace), speeding up, and knocks out whoever it touches
        if (RaceManager.SurvivalOn)
        {
            var srm = RaceManager.Instance;
            if (srm != null && srm.IsRacing)
            {
                if (_survT == 0f) _level = area.yMin - 0.4f;   // starts just under the floor
                _survT += Time.deltaTime;
                if (_survT > 6f) _level = Mathf.Min(Mathf.Min(area.yMax, SurvivalCap), _level + speed * (1f + (_survT - 6f) / 45f) * Time.deltaTime);   // P1: 6 s grace, gentler ramp
                SurvivalLevel = _level;
                var alive = srm.GetActivePlayers();
                var hit = _survHit; hit.Clear();   // OPT24: reused, no per-frame list
                int n = 0;
                for (int i = 0; i < alive.Count; i++)
                {
                    var r = alive[i]; if (r == null || !r.isActiveAndEnabled) continue;
                    n++;
                    var c = r.GetComponent<Collider2D>();
                    float fy = c != null ? c.bounds.min.y : r.transform.position.y - 0.5f;
                    if (fy < _level - 0.25f) hit.Add((r, fy + Random.Range(0f, 0.01f)));
                }
                // everyone at once → whoever stood longest on solid ground above the lava survives (never instantaneous y: jump-spam exploit)
                hit.Sort((a, b) => srm.SurvivalStand(a.r).CompareTo(srm.SurvivalStand(b.r)));
                if (hit.Count > 0 && hit.Count >= n) hit.RemoveAt(hit.Count - 1);
                foreach (var h in hit) if (srm.SurvivalKill(h.r)) CameraFollow.Instance?.Shake(0.15f, 0.15f);
            }
            else if (srm != null && _survT > 0f) { }   // round over: keep the lava where it ended (podium is shown over it)
            else { _survT = 0f; _level = area.yMin - 2f; SurvivalLevel = _level; }
            Apply();
            return;
        }
        if (_hp == null) return;
        var rm = RaceManager.Instance; bool racing = rm == null || rm.IsRacing;
        Vector2 feet = _hp.transform.TransformPoint(new Vector3(0, -0.5f, 0));
        bool inX = feet.x > area.xMin - 0.3f && feet.x < area.xMax + 0.3f;
        if (!racing) { _rising = false; _draining = true; }
        if (!_rising && !_draining && racing && inX && feet.y > area.yMin - 0.5f && feet.y < area.yMin + 3.5f) _rising = true;
        if (_rising)
        {
            _level = Mathf.Min(area.yMax, _level + speed * Time.deltaTime);
            if (feet.y > area.yMax + 0.5f || !inX && feet.y > area.yMin + 4f) { _rising = false; _draining = true; }   // escaped
            else if (inX && feet.y < _level - 0.25f)
            {
                _hp.Why = "flood"; _hp.Respawn(); _rising = false; _draining = true;
                CameraFollow.Instance?.Shake(0.2f, 0.2f);
            }
        }
        if (_draining)
        {
            _level -= 9f * Time.deltaTime;
            if (_level <= area.yMin - 2f) { _level = area.yMin - 2f; _draining = false; }
        }
        Apply();
    }

    void Apply()
    {
        float h = Mathf.Max(0f, _level - area.yMin);
        bool vis = h > 0.02f;
        _bsr.enabled = _ssr.enabled = _glow.enabled = vis;
        if (!vis) return;
        float w = area.width;
        _body.position = new Vector3(area.center.x, area.yMin, -0.2f);
        _body.localScale = new Vector3(w, h, 1f);
        float wave = Mathf.Sin(Time.time * 5f) * 0.05f;
        _surf.position = new Vector3(area.center.x, _level - 0.12f + wave, -0.21f);
        _surf.localScale = new Vector3(w, 0.22f, 1f);
        _glow.transform.position = new Vector3(area.center.x, _level, -0.1f);
        _glow.transform.localScale = new Vector3(w * 1.2f, 3f, 1f);
    }
}
