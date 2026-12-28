using System.Collections.Generic;
using UnityEngine;

/// CONTENT-v2 trial B «Кузница они» (Docs/handmaps/cv2_trial_b.py):
///   LavaPool (BlockType 33): a lava pit / river. Touching the lava = back to the last checkpoint (KillZone strip).
///   OniGuardian (BlockType 34): KRIS 12-28 10:0x/10:1x a giant kokeshi JUDGE (1.8x, KRIS 11:3x) stands in the CENTRE of a floor stretch. Back turned (5 beats) → turns (1 beat:
///                             3 turn frames, drum thumps, 3 pips going out) → faces the runners (2 beats: glowing eyes, the WHOLE stretch washed red).
///                             Whoever moves (runs or jumps) while it watches is sent back to the checkpoint. Being shoved
///                             does not count — only your own movement. Bots freeze too (each with its own reaction time).
public class LavaPool : MonoBehaviour
{
    public float x0, x1, y0, top;
    public bool water;   // T60: koi pond (same kill strip, teal water art)
    readonly List<(Transform t, SpriteRenderer sr, float x, float t0, float dur)> _bub = new List<(Transform, SpriteRenderer, float, float, float)>();
    SpriteRenderer _glow; bool _live;

    public void Init(bool interactive)
    {
        _live = interactive;
        float w = x1 - x0, h = Mathf.Max(1f, top - y0);
        var body = Contraption.Part(transform, "lava", water ? HanamiArt.Water : LavaSprite, new Vector3((x0 + x1) * 0.5f, top, 0.3f), new Vector3(w * 2f, h / 8f, 1f), -3);   // sprite = 0.5 u wide, 8 u tall
        body.drawMode = SpriteDrawMode.Simple;
        _glow = Contraption.Part(transform, "lavaGlow", PowerUp.GlowSprite(), new Vector3((x0 + x1) * 0.5f, top + 0.2f, 0.35f), new Vector3(w + 2.5f, 3.2f, 1f), -4);
        _glow.color = water ? new Color(0.5f, 0.95f, 1f, 0.22f) : new Color(1f, 0.45f, 0.1f, 0.30f);
        if (!interactive) return;
        var kz = new GameObject("lavaKill"); kz.transform.SetParent(transform, false);
        kz.transform.position = new Vector3((x0 + x1) * 0.5f, top - 0.35f - 1.5f, 0f);
        kz.layer = LayerMask.NameToLayer("Ground") >= 0 ? LayerMask.NameToLayer("Ground") : 0;
        var bc = kz.AddComponent<BoxCollider2D>(); bc.isTrigger = true; bc.size = new Vector2(w, 3f);
        kz.AddComponent<KillZone>();
        int n = Mathf.Clamp(Mathf.RoundToInt(w / 1.6f), 2, 18);
        for (int i = 0; i < n; i++)
        {
            var sr = Contraption.Part(transform, "bubble", BubbleSprite, new Vector3(x0 + w * (i + 0.5f) / n, top - 0.1f, 0.25f), Vector3.one * 0.5f, -2);
            sr.enabled = false;
            _bub.Add((sr.transform, sr, x0 + w * (i + 0.5f) / n + Random.Range(-0.5f, 0.5f), Random.Range(0f, 3f), Random.Range(0.7f, 1.3f)));
        }
    }

    void Update()
    {
        if (!_live) return;
        var cam = Camera.main;
        bool vis = cam == null || (cam.transform.position.x > x0 - 22f && cam.transform.position.x < x1 + 22f);
        if (_glow != null && vis && !Opts.ReduceMotion && !water) _glow.color = new Color(1f, 0.45f, 0.1f, 0.26f + 0.08f * Mathf.Sin(Time.time * 2.3f));
        for (int i = 0; i < _bub.Count; i++)
        {
            var b = _bub[i]; if (b.t == null) continue;
            if (!vis) { b.sr.enabled = false; continue; }
            float k = Mathf.Repeat(Time.time + b.t0, 2.6f) / b.dur;          // a bubble swells, pops, then rests
            if (k > 1f) { b.sr.enabled = false; continue; }
            b.sr.enabled = true;
            b.t.position = new Vector3(b.x, top - 0.12f + 0.25f * k, 0.25f);
            float s = k < 0.8f ? Mathf.Lerp(0.15f, 0.55f, k / 0.8f) : Mathf.Lerp(0.7f, 0.0f, (k - 0.8f) / 0.2f);
            b.t.localScale = Vector3.one * s;
        }
    }

    static Sprite _lava, _bubble;
    static Sprite LavaSprite => _lava ??= Contraption.Tex(4, 64, (x, y) =>
    {
        int d = 63 - y;                                                            // px below the surface (8 px = 1 u)
        if (d == 0) return new Color(1f, 0.93f, 0.55f, 1f);                       // thin hot crust
        if (d <= 2) return new Color(1f, 0.62f, 0.16f, 1f);
        Color hot = new Color(0.95f, 0.38f, 0.08f), deep = new Color(0.22f, 0.04f, 0.04f);
        Color c = Color.Lerp(hot, deep, Mathf.Clamp01((d - 2) / 22f));
        return d % 6 == 5 ? Color.Lerp(c, new Color(0.12f, 0.02f, 0.02f), 0.55f) : c;   // dark bands like the scheme
    }, new Vector2(0.5f, 1f), 8);
    static Sprite BubbleSprite => _bubble ??= Contraption.Tex(6, 6, (x, y) =>
    {
        float dx = x - 2.5f, dy = y - 2.5f, r = dx * dx + dy * dy;
        if (r > 7.5f) return Contraption.C;
        return r > 4f ? new Color(1f, 0.85f, 0.35f) : new Color(1f, 0.6f, 0.15f);
    }, new Vector2(0.5f, 0f), 6);
}

public class OniGuardian : MonoBehaviour
{
    public static readonly List<OniGuardian> All = new List<OniGuardian>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); if (JudgeHud.Owner == this) JudgeHud.Hide(); }

    public float x0, x1, floorY, maskY;
    /// CV2 trial A «Тропа тэнгу»: quicker cycle (sleep 3 → warn 1 → watch 2 beats). Trial B: sleep 5 → warn 1 → watch 2.
    /// (The look is the same kokeshi judge on both since KRIS 12-28 10:1x; the flag only sets the tempo.)
    public bool tengu;
    public int PERIOD = 8, SLEEP = 5, WARN = 1;
    public void SetTengu() { tengu = true; PERIOD = 6; SLEEP = 3; WARN = 1; }
    public enum State { Sleep, Warn, Watch }
    const float GRACE = 0.15f;                                 // beat-s after the eyes open before moving counts
    public const float FIG_H = 5.47f;                          // judge sprite height in units (208 px at 38 ppu)
    /// KRIS 12-28 11:3x: the doll is ~2x bigger and stands in the CENTRE of her stretch (1.8x keeps the head on a 16:9 screen)
    public const float S = 1.8f;
    const float EYE_Y = 3.79f;                                 // eye height above the pivot at scale 1 (144 px / 38)

    SpriteRenderer _fig, _glow, _wash, _strip, _postL, _postR, _cone;
    readonly List<SpriteRenderer> _pips = new List<SpriteRenderer>();
    readonly Dictionary<RacerBody, float> _zapT = new Dictionary<RacerBody, float>();
    readonly List<(SpriteRenderer sr, float t0)> _fx = new List<(SpriteRenderer, float)>();
    State _last = State.Sleep; int _lastPips = 3; float _caughtT = -9f, _humanCaughtT = -9f; State _hudState = (State)(-1);
    float FigX => (x0 + x1) * 0.5f;
    float EyeY => floorY - 0.06f + EYE_Y * S;
    float WashTop => floorY + Mathf.Max(FIG_H + 1.2f, maskY - floorY + 0.4f);

    /// state + beat-seconds since it began
    public State StateAt(float beatT, out float el)
    {
        float L = Beat.LEN, q = Mathf.Repeat(beatT, PERIOD * L);
        if (q < SLEEP * L) { el = q; return State.Sleep; }
        if (q < (SLEEP + WARN) * L) { el = q - SLEEP * L; return State.Warn; }
        el = q - (SLEEP + WARN) * L; return State.Watch;
    }
    public State Now(out float el) => StateAt(Beat.T, out el);
    /// beat-seconds until the judge faces the runners (0 while it watches)
    float UntilWatch()
    {
        float L = Beat.LEN, q = Mathf.Repeat(Beat.T, PERIOD * L), w = (SLEEP + WARN) * L;
        return q < w ? w - q : 0f;
    }

    /// bots: should a racer standing at x hold still right now? (react = its reaction time in beat-s into the warning)
    public static bool Freeze(float x, float react)
    {
        for (int i = 0; i < All.Count; i++)
        {
            var g = All[i]; if (g == null || !g.isActiveAndEnabled) continue;
            if (x < g.x0 - 1.4f || x > g.x1 - 0.2f) continue;
            var s = g.Now(out float el);
            if (s == State.Watch) return true;
            if (s == State.Warn && el >= react) return true;
            // about to wake and the bot would only reach the floor's start mid-gaze: wait at the edge
            if (s == State.Sleep && x < g.x0 && el > (g.SLEEP - 0.6f) * Beat.LEN) return true;
        }
        return false;
    }

    void Start()
    {
        float w = x1 - x0, top = WashTop, cx = (x0 + x1) * 0.5f;
        // the whole watched stretch: one hard-edged colour block floor → above the judge's head (green safe / amber / red)
        _wash = Contraption.Part(transform, "zone", Px, new Vector3(cx, (floorY + top) * 0.5f, 0.4f), new Vector3(w, top - floorY, 1f), 1);
        // a bright band on the floor surface + a post at each end so the limits read at a glance
        _strip = Contraption.Part(transform, "zoneFloor", Px, new Vector3(cx, floorY + 0.06f, -0.05f), new Vector3(w, 0.14f, 1f), 14);
        _postL = Contraption.Part(transform, "postL", Px, new Vector3(x0 + 0.09f, (floorY + top) * 0.5f, 0.38f), new Vector3(0.18f, top - floorY, 1f), 2);
        _postR = Contraption.Part(transform, "postR", Px, new Vector3(x1 - 0.09f, (floorY + top) * 0.5f, 0.38f), new Vector3(0.18f, top - floorY, 1f), 2);
        // the judge: big, in the middle of her stretch, behind the ground tiles' lip and the racers (never blocks the path)
        _glow = Contraption.Part(transform, "judgeGlow", PowerUp.GlowSprite(), new Vector3(FigX, floorY + FIG_H * S * 0.72f, 0.46f), new Vector3(6.5f * S, 6.5f * S, 1f), -7);
        _fig = Contraption.Part(transform, "judge", Frame("back"), new Vector3(FigX, floorY - 0.06f, 0.44f), new Vector3(S, S, 1f), -6);
        // her gaze: a cone fanning from the eyes over the whole stretch (x0..x1 at the floor), only while she looks
        _cone = Contraption.Part(transform, "gaze", Cone, new Vector3(FigX, floorY, 0.39f), new Vector3(w / (256f / 96f), EyeY - floorY, 1f), 2);
        _cone.color = new Color(1f, 0.2f, 0.16f, 0f);
        for (int i = 0; i < 3; i++)
        {
            var p = Contraption.Part(transform, "pip", Dot, new Vector3(FigX + (i - 1) * 1.0f, floorY + 2.85f * S, 0.3f), Vector3.one * 0.8f, 15);   // on her chest (over her head they ran into the top HUD)
            _pips.Add(p);
        }
    }

    static readonly Color GREEN = new Color(0.35f, 0.95f, 0.45f), AMBER = new Color(1f, 0.72f, 0.2f), RED = new Color(1f, 0.16f, 0.14f);

    void Update()
    {
        var s = Now(out float el);
        var cam = Camera.main;
        bool near = cam == null || (cam.transform.position.x > x0 - 20f && cam.transform.position.x < x1 + 20f);
        float L = Beat.LEN, t = Time.time; bool rm = Opts.ReduceMotion;
        int pips = s == State.Watch ? 0 : Mathf.Clamp(Mathf.CeilToInt(UntilWatch() / L - 0.001f), 0, 3);
        if (s != _last || pips != _lastPips)
        {
            if (near && pips < _lastPips && s != State.Watch) Sfx.PlayPitched("bonk", 0.55f, 0.55f, 0.02f, 0f);   // taiko-ish thump per pip
            if (near && s == State.Watch && _last != State.Watch) Sfx.Play("beep", 0.8f);
            _last = s; _lastPips = pips;
        }
        HudFor(s, near);
        if (!near) return;

        // figure frame
        string f;
        if (t - _caughtT < 0.45f && s == State.Watch) f = "caught";
        else if (s == State.Warn) { int k = Mathf.Clamp((int)(el / (WARN * L) * 3f), 0, 2); f = "turn_" + (k + 1); }
        else if (s == State.Watch) f = el < 0.1f ? "front" : "front_glow";
        else if (el < 0.36f * L) { int k = Mathf.Clamp((int)(el / (0.36f * L) * 3f), 0, 2); f = k == 0 ? "turn_3" : k == 1 ? "turn_2" : "turn_1"; }   // turning back
        else f = "back";
        _fig.sprite = Frame(f);
        float shake = s == State.Warn && !rm ? 0.05f * Mathf.Sin(t * 60f) : 0f;
        _fig.transform.position = new Vector3(FigX + shake, floorY - 0.06f, 0.44f);
        _cone.color = new Color(1f, 0.22f, 0.16f, s == State.Watch ? Mathf.Clamp01(el / 0.08f) * (0.55f + (rm ? 0f : 0.08f * Mathf.Sin(t * 14f))) : 0f);
        _glow.color = s == State.Watch ? new Color(1f, 0.2f, 0.18f, 0.55f) : s == State.Warn ? new Color(1f, 0.7f, 0.3f, 0.35f) : new Color(1f, 0.95f, 0.85f, 0.22f);

        // zone colour (no red at all while safe)
        Color c = s == State.Watch ? RED : s == State.Warn ? AMBER : GREEN;
        float wa = s == State.Watch ? Mathf.Clamp01(el / 0.08f) * (0.30f + (rm ? 0f : 0.04f * Mathf.Sin(t * 14f))) : s == State.Warn ? 0.15f : 0.065f;
        _wash.color = new Color(c.r, c.g, c.b, wa);
        _strip.color = new Color(c.r, c.g, c.b, s == State.Sleep ? 0.7f : 0.95f);
        var pc = new Color(c.r, c.g, c.b, 0.9f);
        _postL.color = pc; _postR.color = pc;
        for (int i = 0; i < _pips.Count; i++)
        {
            bool on = i < pips;
            _pips[i].enabled = s != State.Watch;
            _pips[i].color = on ? (pips == 1 ? AMBER : Color.white) : new Color(0.15f, 0.12f, 0.16f, 0.75f);
        }
        for (int i = _fx.Count - 1; i >= 0; i--)
        {
            var fx = _fx[i]; float k = (t - fx.t0) / 0.6f;
            if (fx.sr == null || k >= 1f) { if (fx.sr != null) Destroy(fx.sr.gameObject); _fx.RemoveAt(i); continue; }
            fx.sr.transform.localScale = Vector3.one * Mathf.Lerp(1.5f, 4.5f, k);
            fx.sr.color = new Color(1f, 0.2f, 0.15f, 0.8f * (1f - k));
        }
    }

    // the big state word for the human inside (or right before) the stretch
    void HudFor(State s, bool near)
    {
        RacerBody h = null;
        for (int i = 0; i < RacerBody.All.Count; i++) { var r = RacerBody.All[i]; if (r != null && r.IsHuman) { h = r; break; } }
        var rm = RaceManager.Instance;
        bool inside = false;
        if (h != null && near && (rm == null || rm.IsRacing) && !SpectateHud.Out)
        {
            Vector2 p = h.transform.position;
            var rp = h.GetComponent<RacePlayer>();
            inside = p.x > x0 - 2.5f && p.x < x1 && p.y < WashTop + 1f && p.y > floorY - 3f && (rp == null || !rp.hasFinished);
        }
        if (inside && s != _hudState) { _hudState = s; Debug.Log("[Judge] zone " + s); }   // test scripts follow the judge
        if (Time.time - _humanCaughtT < 1.3f)                          // «ДВИГАЛСЯ!» holds over the respawn
        { JudgeHud.Show(this, Ru ? "ДВИГАЛСЯ!" : "YOU MOVED!", Ru ? "назад к флажку" : "back to the flag", RED); return; }
        if (!inside) { if (JudgeHud.Owner == this) JudgeHud.Hide(); return; }
        if (!PlayerPrefs.HasKey("judge_hint1"))
        {
            PlayerPrefs.SetInt("judge_hint1", 1);
            UIManager.Instance?.ShowMessage(Ru ? "Не двигайся, пока кукла смотрит" : "Don't move while the doll is looking", new Color(1f, 0.85f, 0.55f), true);
        }
        // KRIS 11:3x (2): her head + pips pinned top-centre while the world doll is off screen
        bool off = false;
        var cam = Camera.main;
        if (cam != null && _fig != null)
        {
            var vp = cam.WorldToViewportPoint(new Vector3(FigX, EyeY, 0f));
            off = vp.x < 0.04f || vp.x > 0.96f || vp.y > 0.97f || vp.y < 0f;
        }
        int pp = s == State.Watch ? 0 : Mathf.Clamp(Mathf.CeilToInt(UntilWatch() / Beat.LEN - 0.001f), 0, 3);
        JudgeHud.Doll(off && _fig != null ? _fig.sprite : null, pp, s == State.Watch);
        if (s == State.Watch) JudgeHud.Show(this, Ru ? "ЗАМРИ!" : "FREEZE!", Ru ? "кукла смотрит" : "the doll is looking", RED);
        else if (s == State.Warn) JudgeHud.Show(this, Ru ? "ГОТОВЬСЯ…" : "GET READY…", Ru ? "сейчас повернётся" : "she's turning", AMBER);
        else JudgeHud.Show(this, Ru ? "БЕГИ!" : "RUN!", Ru ? "кукла отвернулась" : "she's turned away", GREEN);
    }
    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;

    void FixedUpdate()
    {
        var s = Now(out float el);
        if (s != State.Watch || el < GRACE) return;
        var rm = RaceManager.Instance;
        if (rm != null && !rm.IsRacing) return;
        for (int i = RacerBody.All.Count - 1; i >= 0; i--)
        {
            var r = RacerBody.All[i]; if (r == null) continue;
            Vector2 p = r.transform.position;
            if (p.x < x0 + 0.3f || p.x > x1 || p.y > WashTop) continue;
            if (_zapT.TryGetValue(r, out float zt) && Time.time - zt < 1.2f) continue;
            var rb = r.Rb;
            bool moving = Mathf.Abs(r.IntentVx) > 0.5f || r.Dashing || (rb != null && rb.linearVelocity.y > 2.5f);
            if (!moving) continue;
            var rp = r.GetComponent<RacePlayer>(); if (rp == null || rp.hasFinished) continue;
            _zapT[r] = Time.time;
            _caughtT = Time.time;
            Zap(p);
            rp.Why = tengu ? "tengu" : "oni";
            if (rp.isHuman)
            {
                _humanCaughtT = Time.time;
                JudgeHud.Show(this, Ru ? "ДВИГАЛСЯ!" : "YOU MOVED!", Ru ? "назад к флажку" : "back to the flag", RED, true);
                CameraFollow.Instance?.Shake(0.18f, 0.18f);
                Debug.Log($"[Judge] caught human at ({p.x:F1},{p.y:F1})");
            }
            rp.Respawn();
            if (r.TryGetComponent<AIPlayer>(out var ai)) ai.ResetWaypoint();
        }
    }

    void Zap(Vector2 p)
    {
        var sr = Contraption.Part(transform, "zap", PowerUp.GlowSprite(), new Vector3(p.x, p.y, -0.3f), Vector3.one * 1.5f, 8);
        sr.color = new Color(1f, 0.2f, 0.15f, 0.8f);
        _fx.Add((sr, Time.time));
    }

    // ── art: kokeshi judge frames (Resources/Judge, 176×256, 38 ppu, pivot = base centre) ──
    static readonly Dictionary<string, Sprite> _frames = new Dictionary<string, Sprite>();
    static Sprite Frame(string n)
    {
        if (!_frames.TryGetValue(n, out var s)) { s = Resources.Load<Sprite>("Judge/judge_" + n); _frames[n] = s; }
        return s;
    }
    static Sprite _px, _dot, _coneSp;
    /// apex at the top centre (eyes), base = full width at the bottom (floor); brighter rims = the two eye beams
    static Sprite Cone
    {
        get
        {
            if (_coneSp != null) return _coneSp;
            const int W = 256, H = 96;
            var t = new Texture2D(W, H) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float v = (y + 0.5f) / H, u = (x + 0.5f) / W;               // v 0 = floor, 1 = eyes
                float half = 0.5f * (1f - v) + 0.004f, d = Mathf.Abs(u - 0.5f);
                float a = 0f;
                if (d <= half)
                {
                    float rim = Mathf.Clamp01(1f - (half - d) * W / 5f);      // ~5 px bright rim at each edge
                    a = 0.35f + 0.35f * v + 0.6f * rim;
                }
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
            t.Apply();
            return _coneSp = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), H);   // 2.67 x 1 u, scaled to the stretch
        }
    }
    static Sprite Px => _px ??= Contraption.Tex(1, 1, (x, y) => Color.white, new Vector2(0.5f, 0.5f), 1);
    static Sprite Dot => _dot ??= Contraption.Tex(9, 9, (x, y) =>
    {
        float dx = x - 4f, dy = y - 4f, r = dx * dx + dy * dy;
        if (r > 17f) return Contraption.C;
        return r > 10f ? new Color(0.08f, 0.05f, 0.08f) : Color.white;
    }, new Vector2(0.5f, 0.5f), 9);
}

/// KRIS 12-28 10:0x: the judge's big state word (ЗАМРИ! / ГОТОВЬСЯ… / БЕГИ! / ДВИГАЛСЯ!) on its own overlay canvas
public static class JudgeHud
{
    public static OniGuardian Owner { get; private set; }
    static GameObject _root; static UnityEngine.UI.Text _word, _sub; static string _lastWord; static float _popT;

    public static void Show(OniGuardian owner, string word, string sub, Color c, bool punch = false)
    {
        Ensure(); if (_root == null) return;
        Owner = owner;
        if (!_root.activeSelf) _root.SetActive(true);
        if (_lastWord != word || punch) { _popT = Time.unscaledTime; _lastWord = word; }
        _word.text = word; _word.color = c;
        _sub.text = sub;
        float k = Mathf.Clamp01((Time.unscaledTime - _popT) / 0.18f);
        float sc = Opts.ReduceMotion ? 1f : Mathf.Lerp(1.35f, 1f, 1f - (1f - k) * (1f - k));
        _word.transform.localScale = new Vector3(sc, sc, 1f);
    }

    static UnityEngine.UI.Image _head; static readonly UnityEngine.UI.Image[] _hp = new UnityEngine.UI.Image[3];
    static readonly Dictionary<Sprite, Sprite> _heads = new Dictionary<Sprite, Sprite>();
    static Sprite _dotUi;
    /// KRIS 11:3x: the doll's head (current frame cropped) + 3 pips, top-centre; null = hidden
    public static void Doll(Sprite frame, int pips, bool watch)
    {
        Ensure(); if (_root == null || _head == null) return;
        bool on = frame != null;
        if (_head.gameObject.activeSelf != on) _head.gameObject.SetActive(on);
        for (int i = 0; i < 3; i++) if (_hp[i].gameObject.activeSelf != (on && !watch)) _hp[i].gameObject.SetActive(on && !watch);
        if (!on) return;
        if (!_heads.TryGetValue(frame, out var hs))
        {
            var r = frame.rect;   // 176x256 frame: the head is about px 22..154 x 112..236 (bottom-origin)
            hs = Sprite.Create(frame.texture, new Rect(r.x + 22f, r.y + 112f, 132f, 124f), new Vector2(0.5f, 0.5f), 100f);
            _heads[frame] = hs;
        }
        _head.sprite = hs;
        for (int i = 0; i < 3; i++)
            _hp[i].color = i < pips ? (pips == 1 ? new Color(1f, 0.72f, 0.2f) : Color.white) : new Color(0.15f, 0.12f, 0.16f, 0.8f);
    }

    public static void Hide()
    {
        if (_head != null && _head.gameObject.activeSelf) _head.gameObject.SetActive(false);
        for (int i = 0; i < 3; i++) if (_hp[i] != null && _hp[i].gameObject.activeSelf) _hp[i].gameObject.SetActive(false);
        Owner = null; _lastWord = null;
        if (_root != null && _root.activeSelf) _root.SetActive(false);
    }

    static void Ensure()
    {
        if (_root != null) return;
        var font = UIManager.Instance != null && UIManager.Instance.messageText != null ? UIManager.Instance.messageText.font : null;
        if (font == null) return;
        _root = new GameObject("JudgeHud");
        var cv = _root.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 40;
        var cs = _root.AddComponent<UnityEngine.UI.CanvasScaler>();
        cs.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 1f;
        _word = MakeText(font, "word", 128, -265f, 170f);
        _sub = MakeText(font, "sub", 44, -370f, 60f);
        _sub.color = new Color(1f, 0.97f, 0.9f, 0.95f);
        _dotUi = Contraption.Tex(15, 15, (x, y) =>
        {
            float dx = x - 7f, dy = y - 7f, r = dx * dx + dy * dy;
            if (r > 50f) return Contraption.C;
            return r > 30f ? new Color(0.08f, 0.05f, 0.08f) : Color.white;
        }, new Vector2(0.5f, 0.5f), 15);
        _head = MakeImg("dollHead", new Vector2(-560f, -265f), new Vector2(200f, 188f));
        _head.preserveAspect = true;
        for (int i = 0; i < 3; i++) { _hp[i] = MakeImg("dollPip", new Vector2(-560f + (i - 1) * 46f, -385f), new Vector2(36f, 36f)); _hp[i].sprite = _dotUi; }
        _head.gameObject.SetActive(false); for (int i = 0; i < 3; i++) _hp[i].gameObject.SetActive(false);
        _root.SetActive(false);
    }

    static UnityEngine.UI.Image MakeImg(string n, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(n); go.transform.SetParent(_root.transform, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        var im = go.AddComponent<UnityEngine.UI.Image>(); im.raycastTarget = false;
        return im;
    }

    static UnityEngine.UI.Text MakeText(Font font, string n, int size, float y, float h)
    {
        var go = new GameObject(n); go.transform.SetParent(_root.transform, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, y); rt.sizeDelta = new Vector2(1400f, h);
        var t = go.AddComponent<UnityEngine.UI.Text>();
        t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
        var ol = go.AddComponent<UnityEngine.UI.Outline>(); ol.effectColor = new Color(0.05f, 0.02f, 0.06f, 0.95f); ol.effectDistance = new Vector2(size * 0.04f, -size * 0.04f);
        var sh = go.AddComponent<UnityEngine.UI.Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.6f); sh.effectDistance = new Vector2(0f, -size * 0.07f);
        return t;
    }
}
