using System.Collections.Generic;
using UnityEngine;

/// CONTENT-v2 trial A «Тропа тэнгу» (Docs/handmaps/cv2_trial_a.py), room 4 «Фейерверк-площадь»:
///   FireworksSquare (BlockType 37): a festival square under a string of red lanterns. Shells rain down on it: a glowing ring
///   on the floor shows where the next one lands (TEL s ahead), the shell drops in during the last FALL s, then БАХ — whoever
///   stands inside the blast is thrown away from it (no death: you lose time, maybe land back where you came from).
///   Shells are aimed at the racers in the square (a little ahead of the runner), a few per second; nobody is safe standing still.
///   Bots treat a ring that is about to land just ahead as a hazard and wait; standing inside a ring they run on.
///   T57: shells live on the music's beat grid — a new ring appears on a beat (every beat in a busy square, every 2nd when
///   quiet) and its БАХ lands exactly on the beat ≥ TEL later (≈ 2 beats of warning), so the square booms in rhythm.
public class FireworksSquare : MovingHazard
{
    public float x0, x1, floorY, skyY;
    public int seed = 4;
    const float TEL = 1.0f, FALL = 0.36f, BR = 2.0f;

    class Shell { public float x, land; public int col; public SpriteRenderer ring, ring2, ball, tail, beam; }
    class Boom { public float x, t0; public int col; public SpriteRenderer star, flash; public List<(SpriteRenderer sr, Vector2 v)> sparks; public SpriteRenderer sky; public Vector2 skyAt; }
    readonly List<Shell> _shells = new List<Shell>();
    readonly List<Boom> _booms = new List<Boom>();
    readonly Dictionary<RacerBody, float> _cd = new Dictionary<RacerBody, float>();
    System.Random _rnd; float _next; bool _live; static int _logN;
    static readonly Color[] COLS = { new Color(0.92f, 0.24f, 0.36f), new Color(0.36f, 0.68f, 1f), new Color(1f, 0.64f, 0.16f), new Color(0.62f, 0.45f, 1f) };

    public void Init(bool interactive)
    {
        _live = interactive;
        _rnd = new System.Random(seed);
        // a sagging string of paper lanterns across the square
        float a = x0 + 0.8f, b = x1 - 0.8f; int segs = Mathf.Max(8, Mathf.RoundToInt((b - a) / 1.2f));
        Vector2 Prev(int i) { float k = i / (float)segs; return new Vector2(Mathf.Lerp(a, b, k), skyY - 1.6f * Mathf.Sin(Mathf.PI * k)); }
        for (int i = 0; i < segs; i++) Seg(Prev(i), Prev(i + 1));
        int n = Mathf.Max(4, Mathf.RoundToInt((b - a) / 3.4f));
        for (int i = 1; i < n; i++)
        {
            float k = i / (float)n; var p = new Vector2(Mathf.Lerp(a, b, k), skyY - 1.6f * Mathf.Sin(Mathf.PI * k));
            var g = Contraption.Part(transform, "lglow", PowerUp.GlowSprite(), new Vector3(p.x, p.y - 0.75f, 0.3f), new Vector3(2.2f, 2.2f, 1f), -7);
            g.color = new Color(1f, 0.35f, 0.25f, 0.28f);
            Contraption.Part(transform, "lantern", LanternSprite, new Vector3(p.x, p.y, 0.25f), Vector3.one, -6);
        }
        // two tall poles holding the string
        foreach (float px in new[] { a, b })
            Contraption.Part(transform, "pole", PoleSprite, new Vector3(px, floorY, 0.28f), new Vector3(0.45f, skyY + 0.4f - floorY, 1f), -6);
    }

    void Seg(Vector2 p, Vector2 q)
    {
        Vector2 d = q - p;
        var r = Contraption.Part(transform, "string", PixSprite, new Vector3((p.x + q.x) * 0.5f, (p.y + q.y) * 0.5f, 0.27f), new Vector3(d.magnitude, 0.09f, 1f), -6);
        r.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        r.color = new Color(0.20f, 0.10f, 0.12f);
    }

    bool InSquare(Vector2 p) => p.x > x0 + 0.6f && p.x < x1 - 0.6f && p.y < floorY + 5f && p.y > floorY - 2f;

    void FixedUpdate()
    {
        if (!_live) return;
        var rm = RaceManager.Instance;
        float now = Beat.T;   // T57: beat-seconds
        // detonate
        for (int i = _shells.Count - 1; i >= 0; i--)
        {
            var s = _shells[i];
            if (now < s.land) continue;
            Detonate(s); _shells.RemoveAt(i);
        }
        if (rm != null && !rm.IsRacing) return;
        if (now < _next) return;
        // aim: a racer in the square (the human a bit more often), a little ahead of where they run
        RacerBody tg = null; int cnt = 0; RacerBody human = null;
        for (int i = 0; i < RacerBody.All.Count; i++)
        {
            var r = RacerBody.All[i]; if (r == null || !InSquare(r.transform.position)) continue;
            var rp = r.GetComponent<RacePlayer>(); if (rp != null && rp.hasFinished) continue;
            cnt++; if (_rnd.Next(cnt) == 0) tg = r;
            if (r.IsHuman) human = r;
        }
        if (tg == null) { _next = NextBeat(now, 1); return; }
        if (human != null && _rnd.NextDouble() < 0.3) tg = human;
        float vx = tg.Rb != null ? tg.Rb.linearVelocity.x : 0f;
        float x = Mathf.Clamp(tg.transform.position.x + vx * TEL * 0.6f + (float)(_rnd.NextDouble() * 3.0 - 1.5), x0 + 1.4f, x1 - 1.4f);
        Spawn(x, Mathf.Ceil((now + TEL * Beat.K) / Beat.LEN - 0.02f) * Beat.LEN);   // T57: БАХ on the beat ≥ TEL ahead
        _next = NextBeat(now, cnt >= 12 ? 0.5f : cnt >= 6 ? 1f : 2f);             // a busier square → a shell every (half) beat
    }

    static float NextBeat(float now, float beats) => (Mathf.Floor(now / (Beat.LEN * 0.5f) + 0.02f) + Mathf.Round(beats * 2f)) * Beat.LEN * 0.5f;

    void Spawn(float x, float land)
    {
        int col = _rnd.Next(COLS.Length);
        var s = new Shell { x = x, land = land, col = col };
        s.ring = Contraption.Part(transform, "ring", RingSprite, new Vector3(x, floorY + 0.18f, -0.2f), Vector3.one, 15);
        s.ring2 = Contraption.Part(transform, "ringFill", DiscSprite, new Vector3(x, floorY + 0.18f, -0.19f), Vector3.one, 14);
        s.beam = Contraption.Part(transform, "beam", BeamSprite, new Vector3(x, floorY, -0.18f), new Vector3(BR * 1.3f, (skyY + 4f - floorY) * 0.75f, 1f), 13);
        s.ball = Contraption.Part(transform, "shell", PowerUp.GlowSprite(), new Vector3(x, skyY + 6f, -0.25f), Vector3.one * 0.9f, 16);
        s.tail = Contraption.Part(transform, "tail", TailSprite, new Vector3(x, skyY + 7f, -0.24f), new Vector3(0.35f, 2.4f, 1f), 15);
        s.ball.enabled = s.tail.enabled = false;
        _shells.Add(s);
    }

    void Detonate(Shell s)
    {
        if (_logN < 6) { _logN++; Debug.Log($"[T57] boom beat-phase={Beat.Phase:F2} k={Beat.K:F3}"); }
        Destroy(s.ring.gameObject); Destroy(s.ring2.gameObject); Destroy(s.beam.gameObject); Destroy(s.ball.gameObject); Destroy(s.tail.gameObject);
        var cam = Camera.main;
        bool near = cam == null || Mathf.Abs(cam.transform.position.x - s.x) < 22f;
        if (near)
        {
            var b = new Boom { x = s.x, t0 = Time.time, col = s.col, sparks = new List<(SpriteRenderer, Vector2)>() };
            b.flash = Contraption.Part(transform, "flash", PowerUp.GlowSprite(), new Vector3(s.x, floorY + 0.9f, -0.3f), Vector3.one * 3f, 17);
            b.star = Contraption.Part(transform, "bang", StarSprite, new Vector3(s.x, floorY + 1.1f, -0.31f), Vector3.one, 18);
            if (!Opts.ReduceMotion)
            {
                for (int k = 0; k < 10; k++)
                {
                    float ang = (k / 10f) * Mathf.PI + 0.15f;                       // upper half fan (the floor eats the rest)
                    var v = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (5.5f + 2.5f * (k % 3) / 2f);
                    var sp = Contraption.Part(transform, "spark", PixSprite, new Vector3(s.x, floorY + 0.8f, -0.3f), Vector3.one * 0.22f, 17);
                    sp.color = COLS[(s.col + k) % COLS.Length];
                    b.sparks.Add((sp, v));
                }
                // its echo: a coloured burst high above the square
                b.skyAt = new Vector2(s.x + (float)(_rnd.NextDouble() * 6 - 3), skyY + 3.5f + (float)_rnd.NextDouble() * 3f);
                b.sky = Contraption.Part(transform, "skyburst", BurstSprite, new Vector3(b.skyAt.x, b.skyAt.y, 0.6f), Vector3.one, -9);
                b.sky.color = COLS[s.col];
            }
            _booms.Add(b);
            Sfx.Play("shield_pop", 0.55f);
        }
        // the blast throws everyone inside it away from the centre
        for (int i = 0; i < RacerBody.All.Count; i++)
        {
            var r = RacerBody.All[i]; if (r == null) continue;
            Vector2 p = r.transform.position;
            float dx = p.x - s.x;
            if (Mathf.Abs(dx) > BR + Contraption.HALF_W * 0.5f || p.y > floorY + 2.6f || p.y < floorY - 1f) continue;
            if (_cd.TryGetValue(r, out var until) && Time.time < until) continue;
            var rp = r.GetComponent<RacePlayer>(); if (rp != null && rp.hasFinished) continue;
            float k = 1f - Mathf.Clamp01(Mathf.Abs(dx) / BR);
            float dir = Mathf.Abs(dx) < 0.15f ? (_rnd.Next(2) == 0 ? -1f : 1f) : Mathf.Sign(dx);
            Contraption.Fling(r, dir * (7f + 5f * k), 9f + 4f * k, true);
            _cd[r] = Time.time + 0.7f;
            if (r.IsHuman)
            {
                CameraFollow.Instance?.Shake(0.2f, 0.2f);
                bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
                UIManager.Instance?.ShowMessage(ru ? "БАХ!" : "BOOM!", new Color(1f, 0.75f, 0.3f));
            }
        }
    }

    void Update()
    {
        if (!_live) return;
        float now = Time.time, bt = Beat.T, ik = 1f / Mathf.Max(0.1f, Beat.K); bool rm = Opts.ReduceMotion;
        for (int i = 0; i < _shells.Count; i++)
        {
            var s = _shells[i];
            float rem = (s.land - bt) * ik, k = 1f - Mathf.Clamp01(rem / TEL);          // 0 when it appears → 1 at impact
            Color c = COLS[s.col];
            float blink = rm ? 1f : (0.65f + 0.35f * Mathf.Sin(now * Mathf.Lerp(10f, 34f, k)));
            float w = BR * 2f * Mathf.Lerp(1.35f, 1f, k);
            s.ring.transform.localScale = new Vector3(w / 3f, Mathf.Lerp(1.2f, 1f, k), 1f);
            s.ring.color = new Color(Mathf.Lerp(c.r, 1f, 0.35f), Mathf.Lerp(c.g, 1f, 0.35f), Mathf.Lerp(c.b, 1f, 0.35f), 0.95f * blink);
            s.ring2.transform.localScale = new Vector3(BR * 2f * k / 3f, 1f, 1f);
            s.ring2.color = new Color(c.r, c.g, c.b, 0.45f * k);
            s.beam.color = new Color(c.r, c.g, c.b, (0.10f + 0.22f * k) * (rm ? 1f : 0.8f + 0.2f * blink));
            bool falling = rem < FALL;
            s.ball.enabled = s.tail.enabled = falling;
            if (falling)
            {
                float f = 1f - rem / FALL;
                float y = Mathf.Lerp(skyY + 5f, floorY + 0.5f, f * f);
                s.ball.transform.position = new Vector3(s.x, y, -0.25f);
                s.ball.color = new Color(1f, Mathf.Lerp(0.95f, c.g, 0.4f), Mathf.Lerp(0.7f, c.b, 0.5f), 1f);
                s.tail.transform.position = new Vector3(s.x, y + 1.3f, -0.24f);
                s.tail.color = new Color(c.r, c.g, c.b, 0.85f);
            }
        }
        for (int i = _booms.Count - 1; i >= 0; i--)
        {
            var b = _booms[i]; float e = now - b.t0;
            if (e > 0.9f)
            {
                Destroy(b.star.gameObject); Destroy(b.flash.gameObject);
                foreach (var sp in b.sparks) if (sp.sr != null) Destroy(sp.sr.gameObject);
                if (b.sky != null) Destroy(b.sky.gameObject);
                _booms.RemoveAt(i); continue;
            }
            float ks = e < 0.08f ? e / 0.08f : 1f;
            b.star.transform.localScale = Vector3.one * (rm ? 1f : Mathf.Lerp(0.4f, 1.1f, ks)) * (e < 0.35f ? 1f : Mathf.Lerp(1f, 0.2f, (e - 0.35f) / 0.25f));
            b.star.enabled = e < 0.6f;
            b.star.transform.localRotation = Quaternion.Euler(0f, 0f, rm ? 0f : e * 40f);
            Color c = COLS[b.col];
            b.flash.color = new Color(1f, Mathf.Lerp(1f, c.g, 0.5f), Mathf.Lerp(0.8f, c.b, 0.5f), 0.75f * (1f - Mathf.Clamp01(e / 0.4f)));
            b.flash.transform.localScale = Vector3.one * Mathf.Lerp(2.4f, 4.2f, Mathf.Clamp01(e / 0.4f));
            foreach (var sp in b.sparks)
            {
                if (sp.sr == null) continue;
                Vector2 p = new Vector2(b.x, floorY + 0.8f) + sp.v * e + Vector2.down * 6f * e * e;
                sp.sr.transform.position = new Vector3(p.x, p.y, -0.3f);
                var cc = sp.sr.color; cc.a = 1f - Mathf.Clamp01(e / 0.85f); sp.sr.color = cc;
            }
            if (b.sky != null)
            {
                float ke = Mathf.Clamp01(e / 0.9f);
                b.sky.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 2.4f, Mathf.Sqrt(ke));
                var cc = COLS[b.col]; cc.a = 0.9f * (1f - ke); b.sky.color = cc;
            }
        }
    }

    // ── bots: a ring about to land on the spot ahead = wait; inside a ring = run on ──
    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        if (p.x < x0 - 3f || p.x > x1 + 3f || p.y > floorY + 4f) return false;
        float now = Beat.T, ik = 1f / Mathf.Max(0.1f, Beat.K);
        for (int i = 0; i < _shells.Count; i++)
        {
            var s = _shells[i]; float rem = (s.land - now) * ik;   // real seconds
            if (rem < 0f || rem > horizon) continue;
            if (Mathf.Abs(p.x - s.x) < BR + rad) return true;
        }
        return false;
    }
    public override bool Inside(Vector2 p)
    {
        if (p.x < x0 || p.x > x1 || p.y > floorY + 3f) return false;
        for (int i = 0; i < _shells.Count; i++) if (Mathf.Abs(p.x - _shells[i].x) < BR) return true;
        return false;
    }

    // ── art (own pixel style) ──
    static Sprite _ring, _disc, _star, _tail, _pix, _lant, _pole, _burst;
    static Sprite PixSprite => _pix ??= Contraption.Tex(1, 1, (x, y) => Color.white, new Vector2(0.5f, 0.5f), 1);
    static Sprite RingSprite => _ring ??= Contraption.Tex(30, 10, (x, y) =>
    {
        float dx = (x - 14.5f) / 14.5f, dy = (y - 4.5f) / 4.5f, r = dx * dx + dy * dy;
        return r <= 1f && r > 0.42f ? Color.white : Contraption.C;
    }, new Vector2(0.5f, 0.5f), 10);
    static Sprite _beamS;
    static Sprite BeamSprite => _beamS ??= Contraption.Tex(12, 16, (x, y) =>
    {
        float e = 1f - Mathf.Abs(x - 5.5f) / 6f;                                      // a soft column of light from the sky to the ring
        return new Color(1f, 1f, 1f, e * e * (0.35f + 0.65f * (1f - y / 15f)));
    }, new Vector2(0.5f, 0f), 12);
    static Sprite DiscSprite => _disc ??= Contraption.Tex(30, 8, (x, y) =>
    {
        float dx = (x - 14.5f) / 14.5f, dy = (y - 3.5f) / 3.5f;
        return dx * dx + dy * dy <= 0.6f ? Color.white : Contraption.C;
    }, new Vector2(0.5f, 0.5f), 10);
    static Sprite StarSprite => _star ??= Contraption.Tex(28, 28, (x, y) =>
    {
        float dx = x - 13.5f, dy = y - 13.5f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
        float spike = 6.5f + 7f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4f)), 6f);      // an 8-point burst
        if (r > spike) return Contraption.C;
        if (r > spike - 1.2f) return new Color(0.98f, 0.55f, 0.15f);
        return r < 4.5f ? Color.white : new Color(1f, 0.92f, 0.35f);
    }, new Vector2(0.5f, 0.5f), 10);
    static Sprite BurstSprite => _burst ??= Contraption.Tex(32, 32, (x, y) =>
    {
        float dx = x - 15.5f, dy = y - 15.5f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
        int ray = Mathf.RoundToInt((a + Mathf.PI) / (2f * Mathf.PI) * 16f) % 16;
        float ca = ray * (2f * Mathf.PI / 16f) - Mathf.PI, da = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, ca * Mathf.Rad2Deg));
        if (r < 4f || r > 15f) return Contraption.C;
        if (da * r * Mathf.Deg2Rad > 0.8f) return Contraption.C;
        return new Color(1f, 1f, 1f, r > 12f ? 1f : 0.6f);                           // dotted rays, brighter at the tips
    }, new Vector2(0.5f, 0.5f), 10);
    static Sprite TailSprite => _tail ??= Contraption.Tex(3, 16, (x, y) =>
        x == 1 ? new Color(1f, 1f, 1f, y / 15f) : new Color(1f, 1f, 1f, 0.4f * y / 15f), new Vector2(0.5f, 0.5f), 16);
    static Sprite LanternSprite => _lant ??= Contraption.Tex(8, 11, (x, y) =>
    {
        if (y == 10) return x == 3 || x == 4 ? new Color(0.2f, 0.1f, 0.1f) : Contraption.C;               // the cord
        if (y == 9 || y == 1) return x >= 2 && x <= 5 ? Contraption.Gold : Contraption.C;                 // caps
        if (y == 0) return x == 3 || x == 4 ? Contraption.Gold : Contraption.C;                           // tassel
        float dx = Mathf.Abs(x - 3.5f), hw = y >= 3 && y <= 7 ? 3.6f : 2.6f;
        if (dx > hw) return Contraption.C;
        if (dx > hw - 1f) return Contraption.LacquerDark;
        return y == 5 ? new Color(1f, 0.55f, 0.35f) : (x < 4 ? new Color(0.98f, 0.32f, 0.26f) : Contraption.Lacquer);
    }, new Vector2(0.5f, 1f), 8);
    static Sprite PoleSprite => _pole ??= Contraption.Tex(4, 8, (x, y) =>
        x == 0 || x == 3 ? Contraption.WoodDark : (y % 4 == 0 ? Contraption.WoodDark : Contraption.Wood), new Vector2(0.5f, 0f), 8);
}
