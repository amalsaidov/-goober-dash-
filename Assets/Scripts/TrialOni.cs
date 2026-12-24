using System.Collections.Generic;
using UnityEngine;

/// CONTENT-v2 trial B «Кузница они» (Docs/handmaps/cv2_trial_b.py):
///   LavaPool (BlockType 33): a lava pit / river. Touching the lava = back to the last checkpoint (KillZone strip).
///   OniGuardian (BlockType 34): an oni mask hangs over a stretch of floor. On the beat it sleeps (5 beats) → wakes (1 beat:
///                             eyes glow, it shakes, a drum) → watches (2 beats: eyes open, a red gaze sweeps the floor).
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
    void OnDisable() { All.Remove(this); }

    public float x0, x1, floorY, maskY;
    /// CV2 trial A «Тропа тэнгу»: the same judge as a red tengu mask (long nose, white brows, little black cap) on a quicker
    /// cycle (sleep 3 → warn 1 → watch 2 beats). Oni (trial B): sleep 5 → warn 1 → watch 2.
    public bool tengu;
    public int PERIOD = 8, SLEEP = 5, WARN = 1;
    public void SetTengu() { tengu = true; PERIOD = 6; SLEEP = 3; WARN = 1; }
    public enum State { Sleep, Warn, Watch }
    const float GRACE = 0.15f;                                 // beat-s after the eyes open before moving counts

    Transform _mask, _cone; SpriteRenderer _msr, _csr, _halo, _bang;
    readonly List<SpriteRenderer> _marks = new List<SpriteRenderer>();
    readonly Dictionary<RacerBody, float> _zapT = new Dictionary<RacerBody, float>();
    readonly List<(SpriteRenderer sr, float t0)> _fx = new List<(SpriteRenderer, float)>();
    State _last = State.Sleep;
    float MaskX => x0 + (x1 - x0) * 0.66f;

    /// state + beat-seconds since it began
    public State StateAt(float beatT, out float el)
    {
        float L = Beat.LEN, q = Mathf.Repeat(beatT, PERIOD * L);
        if (q < SLEEP * L) { el = q; return State.Sleep; }
        if (q < (SLEEP + WARN) * L) { el = q - SLEEP * L; return State.Warn; }
        el = q - (SLEEP + WARN) * L; return State.Watch;
    }
    public State Now(out float el) => StateAt(Beat.T, out el);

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
        float mx = MaskX;
        // rope up into the dark + a dim red moon-halo behind the mask (the scheme's look)
        Contraption.Part(transform, "rope", RopeSprite, new Vector3(mx, maskY + 1.6f + 6f, 0.2f), new Vector3(0.16f, 12f, 1f), -6);
        _halo = Contraption.Part(transform, "halo", PowerUp.GlowSprite(), new Vector3(mx, maskY, 0.5f), new Vector3(11f, 11f, 1f), -8);
        _halo.color = new Color(0.85f, 0.25f, 0.35f, 0.28f);
        _cone = Contraption.Part(transform, "gaze", ConeSprite, new Vector3(mx, maskY - 0.6f, 0.45f), new Vector3(16f, (maskY - 0.6f - floorY) / 8f, 1f), -5).transform;
        _csr = _cone.GetComponent<SpriteRenderer>(); _csr.color = new Color(1f, 0.25f, 0.2f, 0f);
        _msr = Contraption.Part(transform, "mask", tengu ? TSleepSprite : SleepSprite, new Vector3(mx, maskY, 0.1f), Vector3.one, 3);
        _mask = _msr.transform;
        _bang = Contraption.Part(transform, "warn", BangSprite, new Vector3(mx + 2.6f, maskY + 1.6f, 0.05f), Vector3.one, 4);
        _bang.enabled = false;
        // the watched floor: red marks along it (brighten while it watches)
        for (float x = x0 + 0.6f; x < x1 - 0.4f; x += 1.8f)
        {
            var m = Contraption.Part(transform, "mark", MarkSprite, new Vector3(x, floorY + 0.1f, -0.05f), new Vector3(1.0f, 0.16f, 1f), 14);
            m.color = new Color(1f, 0.35f, 0.3f, 0.45f); _marks.Add(m);
        }
    }

    void Update()
    {
        var s = Now(out float el);
        var cam = Camera.main;
        bool near = cam == null || (cam.transform.position.x > x0 - 20f && cam.transform.position.x < x1 + 20f);
        if (s != _last)
        {
            if (s == State.Warn && near) { Sfx.Play("beep", 0.8f); HumanHint(); }
            _last = s;
        }
        if (!near) return;
        float t = Time.time; bool rm = Opts.ReduceMotion;
        _msr.sprite = tengu ? (s == State.Sleep ? TSleepSprite : s == State.Warn ? TWarnSprite : TWatchSprite)
                            : (s == State.Sleep ? SleepSprite : s == State.Warn ? WarnSprite : WatchSprite);
        float bob = s == State.Sleep && !rm ? 0.18f * Mathf.Sin(t * 2.2f) : 0f;
        float shake = s == State.Warn && !rm ? 0.09f * Mathf.Sin(t * 70f) : 0f;
        _mask.position = new Vector3(MaskX + shake, maskY + bob, 0.1f);
        _bang.enabled = s == State.Warn && (rm || Mathf.Repeat(t * 6f, 1f) < 0.65f);
        float ha = s == State.Watch ? 0.45f : s == State.Warn ? 0.36f : 0.24f;
        _halo.color = new Color(s == State.Sleep ? 0.75f : 1f, 0.22f, 0.3f, ha);
        float ca = s == State.Watch ? Mathf.Clamp01(el / 0.12f) * (0.30f + (rm ? 0f : 0.06f * Mathf.Sin(t * 16f))) : 0f;
        _csr.color = new Color(1f, 0.22f, 0.18f, ca);
        if (s == State.Watch) _cone.rotation = Quaternion.Euler(0f, 0f, rm ? 0f : 16f * Mathf.Sin(el * 2.6f));
        Color mc = s == State.Watch ? new Color(1f, 0.25f, 0.2f, 0.95f) : s == State.Warn ? new Color(1f, 0.6f, 0.3f, 0.75f) : new Color(1f, 0.35f, 0.3f, 0.45f);
        for (int i = 0; i < _marks.Count; i++) _marks[i].color = mc;
        for (int i = _fx.Count - 1; i >= 0; i--)
        {
            var f = _fx[i]; float k = (t - f.t0) / 0.6f;
            if (f.sr == null || k >= 1f) { if (f.sr != null) Destroy(f.sr.gameObject); _fx.RemoveAt(i); continue; }
            f.sr.transform.localScale = Vector3.one * Mathf.Lerp(1.5f, 4.5f, k);
            f.sr.color = new Color(1f, 0.2f, 0.15f, 0.8f * (1f - k));
        }
    }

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
            if (p.x < x0 + 0.3f || p.x > x1 || p.y > maskY + 2f) continue;
            if (_zapT.TryGetValue(r, out float zt) && Time.time - zt < 1.2f) continue;
            var rb = r.Rb;
            bool moving = Mathf.Abs(r.IntentVx) > 0.5f || r.Dashing || (rb != null && rb.linearVelocity.y > 2.5f);
            if (!moving) continue;
            var rp = r.GetComponent<RacePlayer>(); if (rp == null || rp.hasFinished) continue;
            _zapT[r] = Time.time;
            Zap(p);
            rp.Why = tengu ? "tengu" : "oni";
            rp.Respawn();
            if (r.TryGetComponent<AIPlayer>(out var ai)) ai.ResetWaypoint();
            if (rp.isHuman)
            {
                bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
                UIManager.Instance?.ShowMessage(tengu ? (ru ? "ТЭНГУ УВИДЕЛ! НАЗАД" : "THE TENGU SAW YOU! BACK") : (ru ? "ОНИ УВИДЕЛ! НАЗАД" : "THE ONI SAW YOU! BACK"), new Color(1f, 0.4f, 0.35f), true);
                CameraFollow.Instance?.Shake(0.18f, 0.18f);
            }
        }
    }

    void Zap(Vector2 p)
    {
        var sr = Contraption.Part(transform, "zap", PowerUp.GlowSprite(), new Vector3(p.x, p.y, -0.3f), Vector3.one * 1.5f, 8);
        sr.color = new Color(1f, 0.2f, 0.15f, 0.8f);
        _fx.Add((sr, Time.time));
    }

    void HumanHint()
    {
        foreach (var r in RacerBody.All)
        {
            if (r == null || !r.IsHuman) continue;
            float x = r.transform.position.x;
            if (x < x0 - 3f || x > x1) return;
            bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
            UIManager.Instance?.ShowMessage(ru ? "ЗАМРИ!" : "FREEZE!", new Color(1f, 0.55f, 0.3f));
            return;
        }
    }

    // ── art: own pixel oni (purple lacquer mask, ivory horns, gold brows) ──
    static Sprite _sleep, _warn, _watch, _coneS, _rope, _mark, _bangS;
    static Sprite SleepSprite => _sleep ??= Mask(0);
    static Sprite WarnSprite => _warn ??= Mask(1);
    static Sprite WatchSprite => _watch ??= Mask(2);
    const int MW = 30, MH = 32;
    static Sprite Mask(int eyes) => Contraption.Tex(MW, MH, (x, y) => MaskPx(x, y, eyes), new Vector2(0.5f, 0.5f), 6.5f);
    static Color MaskPx(int x, int y, int eyes)
    {
        Color OL = new Color(0.10f, 0.04f, 0.12f), P0 = new Color(0.50f, 0.22f, 0.62f), P1 = new Color(0.64f, 0.32f, 0.76f), P2 = new Color(0.36f, 0.13f, 0.46f);
        Color HORN = Contraption.Ivory, HORN2 = new Color(0.80f, 0.70f, 0.55f), GOLD = Contraption.Gold;
        float cx = 14.5f;
        float dx = x - cx;
        // horns: two curved spikes from the temples
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            float hx = cx + sgn * 8.5f;
            if (y >= 23 && y <= 31)
            {
                float k = (y - 23) / 8f;                                      // 0 at the base → 1 at the tip
                float c = hx + sgn * (2.2f * k);
                float half = 2.0f * (1f - k) + 0.3f;
                if (Mathf.Abs(x - c) <= half + 0.6f) return Mathf.Abs(x - c) > half - 0.4f ? OL : (x - c) * sgn > 0 ? HORN2 : HORN;
            }
        }
        // face: a rounded shield (wider at the cheeks, narrower at the chin)
        float fy = (y - 13f) / 12f;                                           // -1 chin … +1 forehead
        float hw = y > 13 ? 12.5f - Mathf.Max(0f, fy - 0.55f) * 9f : 12.5f - (-fy) * (-fy) * 6.5f;
        if (y < 1 || y > 25 || Mathf.Abs(dx) > hw + 0.01f) return Contraption.C;
        if (Mathf.Abs(dx) > hw - 1f || y == 1 || y == 25) return OL;
        Color face = dx < -6f ? P1 : dx > 7f ? P2 : P0;
        // brows: angry gold slants
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            float bx = sgn * dx;                                              // 1.5 … 10 from the centre
            if (bx > 1.5f && bx < 10.5f)
            {
                float by = 18f + (bx - 1.5f) * 0.45f;
                if (y >= by - 0.5f && y <= by + 1.5f) return y >= by + 1f ? OL : GOLD;
            }
        }
        // eyes
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            float ex = cx + sgn * 5.5f, ey = 14.5f;
            float ax = Mathf.Abs(x - ex), ay = y - ey;
            if (eyes == 0) { if (ax <= 3f && Mathf.Abs(ay - (-0.5f + ax * ax * 0.08f)) < 0.6f) return OL; }    // closed: a sleepy arc
            else if (eyes == 1)
            {
                if (ax <= 3f && ay >= -0.5f && ay <= 1.2f) return ay > 0.7f || ax > 2.4f ? OL : new Color(1f, 0.85f, 0.3f);
            }
            else
            {
                float r = (ax * ax) / 9f + (ay * ay) / 5.5f;
                if (r <= 1f) return r > 0.7f ? OL : (ax < 1.2f && Mathf.Abs(ay) < 1.4f ? new Color(0.75f, 0.02f, 0.05f) : new Color(1f, 0.92f, 0.45f));
            }
        }
        // nose + snarling mouth with two fangs
        if (y >= 10 && y <= 11 && Mathf.Abs(dx) <= 1.6f) return P2;
        if (y >= 4 && y <= 7 && Mathf.Abs(dx) <= 6.5f)
        {
            if (y == 7 || y == 4 || Mathf.Abs(dx) > 5.6f) return OL;
            bool fang = (Mathf.Abs(dx + 3.5f) < 1f || Mathf.Abs(dx - 3.5f) < 1f) && y >= 5;
            if (fang) return HORN;
            return new Color(0.45f, 0.05f, 0.08f);
        }
        return face;
    }
    // ── art: own pixel tengu (red lacquer face, a long nose pointing at the runners, bushy white brows, a small black cap) ──
    static Sprite _tsleep, _twarn, _twatch;
    static Sprite TSleepSprite => _tsleep ??= TMask(0);
    static Sprite TWarnSprite => _twarn ??= TMask(1);
    static Sprite TWatchSprite => _twatch ??= TMask(2);
    const int TW = 40, TH = 34;
    static Sprite TMask(int eyes) => Contraption.Tex(TW, TH, (x, y) => TenguPx(x, y, eyes), new Vector2(0.55f, 0.47f), 7.6f);
    static Color TenguPx(int x, int y, int eyes)
    {
        Color OL = new Color(0.12f, 0.03f, 0.05f), R0 = new Color(0.84f, 0.16f, 0.17f), R1 = new Color(0.96f, 0.34f, 0.30f), R2 = new Color(0.58f, 0.08f, 0.11f);
        Color BROW = new Color(0.98f, 0.97f, 0.94f), BROW2 = new Color(0.78f, 0.78f, 0.82f), CAP = new Color(0.10f, 0.09f, 0.13f), CAP2 = new Color(0.26f, 0.24f, 0.32f);
        const float cx = 23.5f, cy = 15f, R = 11.5f;
        float dx = x - cx, dy = y - cy;
        // the nose: a long tapered cone from the middle of the face out to the left, tilting slightly up
        if (x >= 2 && x <= 22)
        {
            float k = (x - 2f) / 20f;                                         // 0 at the tip → 1 at the root
            float ny = 13.2f + (1f - k) * 2.6f, half = 0.55f + k * 2.0f;
            float d = Mathf.Abs(y - ny);
            if (d <= half + 0.55f)
            {
                if (x == 2 || d > half - 0.35f) return OL;
                return y > ny + half * 0.25f ? R1 : (y < ny - half * 0.5f ? R2 : R0);
            }
        }
        // the small black cap (tokin) on the forehead
        if (y >= 25 && y <= 31 && Mathf.Abs(x - 25f) <= 4.5f - (y - 25) * 0.35f)
        {
            float hw = 4.5f - (y - 25) * 0.35f;
            return (Mathf.Abs(x - 25f) > hw - 1f || y == 31) ? OL : (x < 25 ? CAP2 : CAP);
        }
        float rr = Mathf.Sqrt(dx * dx + (dy * 1.05f) * (dy * 1.05f));
        if (rr > R + 0.5f) return Contraption.C;
        if (rr > R - 0.6f) return OL;
        Color face = dx < -5f ? R1 : dx > 6f ? R2 : R0;
        // bushy white brows: thick slants rising outward
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            float bx = sgn * dx;
            if (bx > 1.0f && bx < 10.5f)
            {
                float by = 18.5f + (bx - 1f) * 0.5f;
                if (y >= by - 1f && y <= by + 1.5f) return y < by - 0.2f ? BROW2 : BROW;
            }
        }
        // eyes
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            float ex = cx + sgn * 5f, ey = 15.5f;
            float ax = Mathf.Abs(x - ex), ay = y - ey;
            if (eyes == 0) { if (ax <= 2.6f && Mathf.Abs(ay - (-0.5f + ax * ax * 0.1f)) < 0.6f) return OL; }
            else if (eyes == 1) { if (ax <= 2.6f && ay >= -0.5f && ay <= 1.1f) return ay > 0.6f || ax > 2.0f ? OL : new Color(1f, 0.85f, 0.3f); }
            else
            {
                float r = (ax * ax) / 7.5f + (ay * ay) / 5f;
                if (r <= 1f) return r > 0.65f ? OL : (ax < 1.1f && Mathf.Abs(ay) < 1.3f ? new Color(0.08f, 0.02f, 0.04f) : new Color(1f, 0.86f, 0.28f));
            }
        }
        // a stern mouth under the nose
        if (y == 7 && Mathf.Abs(dx - 1f) <= 4f) return OL;
        if (y == 8 && (Mathf.Abs(dx - 5f) < 0.6f || Mathf.Abs(dx + 3f) < 0.6f)) return OL;
        return face;
    }
    static Sprite ConeSprite => _coneS ??= Contraption.Tex(48, 32, (x, y) =>
    {
        float k = 1f - y / 31f;                                               // 0 at the eyes (top) → 1 at the floor
        float half = 1.5f + k * 22.5f, dx = Mathf.Abs(x - 23.5f);
        if (dx > half) return Contraption.C;
        float edge = Mathf.Clamp01((half - dx) / 3f);
        return new Color(1f, 1f, 1f, edge * (0.55f + 0.45f * k));
    }, new Vector2(0.5f, 1f), 3f);
    static Sprite RopeSprite => _rope ??= Contraption.Tex(1, 8, (x, y) => (y % 2 == 0) ? new Color(0.30f, 0.16f, 0.12f) : new Color(0.18f, 0.08f, 0.07f), new Vector2(0.5f, 0.5f), 8);
    static Sprite MarkSprite => _mark ??= Contraption.Tex(4, 1, (x, y) => Color.white, new Vector2(0.5f, 0.5f), 4);
    static Sprite BangSprite => _bangS ??= Contraption.Tex(5, 11, (x, y) =>
    {
        bool bar = y >= 4 && x >= 1 && x <= 3, dot = y <= 2 && x >= 1 && x <= 3;
        if (!(bar || dot)) return Contraption.C;
        return new Color(1f, 0.85f, 0.3f);
    }, new Vector2(0.5f, 0.5f), 6f);
}
