using UnityEngine;

/// KRIS 09:27 (3) — «Oni Forge Volcano» (preview trial F, maps2 data). Lava geyser (BlockType 44):
/// block = jet column (x = centre ± w/2, y0 = base on the lava surface, y1 = top of the jet), speed = cycle in
/// beat-seconds (default 4 beats = 2.4), distance = phase in beat-seconds. Every cycle: 1 beat of bubbling at the base
/// (glow + pops = the warning), then the jet erupts for 1.5 beats over the whole column; inside the jet = back to the
/// checkpoint. A MovingHazard, so bots wait on the previous stone until it is off (coarse Danger window).
public class Geyser : MovingHazard
{
    public float x, baseY, height = 6f, halfW = 0.75f, period = 2.4f, phase;
    /// T61 onsen launcher mode (colorHex "steam"): the eruption lifts racers to the top of the column instead of killing
    public bool steam;
    const float ERUPT = Beat.LEN * 1.5f, WIND = Beat.LEN, RISE = 0.12f, FALL = 0.18f;
    Transform _jet, _cap; SpriteRenderer _jetSr, _capSr, _glow, _spark;
    readonly SpriteRenderer[] _pops = new SpriteRenderer[4];
    int _lastCycle = -1;

    public void Init(bool interactive)
    {
        transform.position = new Vector3(x, baseY, 0f);
        _glow = Contraption.Part(transform, "glow", GlowDot, new Vector3(0f, 0.1f, 0.2f), new Vector3(halfW * 4.2f, 1.6f, 1f), -2);
        _glow.color = new Color(1f, 0.45f, 0.1f, 0.25f);
        _jetSr = Contraption.Part(transform, "jet", steam ? SteamJet : JetSprite, new Vector3(0f, -0.2f, 0.1f), new Vector3(halfW * 2f, 0.01f, 1f), 6);
        _jet = _jetSr.transform;
        _capSr = Contraption.Part(transform, "cap", steam ? SteamCap : CapSprite, Vector3.zero, Vector3.one * (halfW * 2.6f), 7);
        _cap = _capSr.transform; _capSr.enabled = false;
        _spark = Contraption.Part(transform, "spark", GlowDot, Vector3.zero, Vector3.one * (halfW * 5f), 5);
        _spark.color = new Color(1f, 0.6f, 0.15f, 0f);
        for (int i = 0; i < _pops.Length; i++)
        {
            _pops[i] = Contraption.Part(transform, "pop", steam ? SteamCap : CapSprite, new Vector3((i - 1.5f) * halfW * 0.5f, 0f, 0.05f), Vector3.one * 0.35f, 6);
            _pops[i].enabled = false;
        }
        if (!interactive) { enabled = false; Pose(0f, false, 0f); }
    }

    float Cyc(float t) => Mathf.Repeat(t - phase, period);
    /// jet height 0..1 at beat-time t
    public float Ext(float t)
    {
        float c = Cyc(t);
        if (c < RISE) { float k = c / RISE; return 1f - (1f - k) * (1f - k); }
        if (c < ERUPT) return 1f;
        if (c < ERUPT + FALL) { float k = (c - ERUPT) / FALL; return 1f - k * k; }
        return 0f;
    }
    bool Winding(float t) => Cyc(t) > period - WIND;

    void Pose(float e, bool wind, float t)
    {
        float h = height * e;
        float wob = e > 0.01f ? 1f + 0.08f * Mathf.Sin(t * 40f) : 1f;
        _jet.localScale = new Vector3(halfW * 2f * wob, Mathf.Max(0.01f, (h + 0.2f) / 4f), 1f);   // jet sprite = 1 × 4 u
        _jetSr.enabled = e > 0.01f;
        _capSr.enabled = e > 0.05f;
        _cap.localPosition = new Vector3(0f, h, 0f);
        _cap.localScale = Vector3.one * (halfW * (2.3f + 0.4f * Mathf.Sin(t * 31f)));
        _spark.transform.localPosition = new Vector3(0f, h, 0.1f);
        float wk = wind ? Mathf.Clamp01((Cyc(t) - (period - WIND)) / WIND) : 0f;
        if (steam)
        {
            _spark.color = new Color(1f, 1f, 1f, 0.35f * e);
            _glow.color = new Color(0.85f, 0.95f, 1f, 0.18f + 0.45f * Mathf.Max(wk, e));
        }
        else
        {
            _spark.color = new Color(1f, 0.6f, 0.15f, 0.45f * e);
            _glow.color = new Color(1f, 0.45f + 0.3f * wk, 0.1f, 0.22f + 0.5f * Mathf.Max(wk, e));
        }
        _glow.transform.localScale = new Vector3(halfW * (4.2f + 1.5f * wk), 1.6f + 1.2f * wk, 1f);
        for (int i = 0; i < _pops.Length; i++)
        {
            var p = _pops[i];
            if (!wind) { p.enabled = false; continue; }
            float k = Mathf.Repeat(t * 3.3f + i * 0.37f, 1f);
            p.enabled = true;
            p.transform.localPosition = new Vector3((i - 1.5f) * halfW * 0.55f, 0.05f + k * (0.5f + 0.4f * wk), 0.05f);
            p.transform.localScale = Vector3.one * (0.22f + 0.25f * wk) * (1f - k * 0.6f);
        }
    }

    void Update()
    {
        if (_jet == null || !BeatCull.Visible(transform.position + Vector3.up * height * 0.5f, height)) return;
        float t = Beat.T, e = Ext(t);
        Pose(e, Winding(t) && e <= 0f, t);
        int cyc = Mathf.FloorToInt((t - phase) / period);
        if (e > 0.5f && cyc != _lastCycle)
        {
            _lastCycle = cyc;
            var cam = Camera.main;
            if (cam != null && ((Vector2)cam.transform.position - (Vector2)transform.position).sqrMagnitude < 13f * 13f) Sfx.Play("whoosh", 0.35f);
        }
    }

    void FixedUpdate()
    {
        if (_jet == null) return;
        float t = Beat.T, e = Ext(t);
        if (e < 0.25f) return;
        float top = baseY + height * e, lo = x - halfW * 0.8f, hi = x + halfW * 0.8f;
        var col = RacerBody.All;
        for (int i = col.Count - 1; i >= 0; i--)
        {
            var r = col[i];
            if (r == null || GhostFly.IsPhys(r)) continue;
            Vector2 p = r.transform.position;
            if (p.x + Contraption.HALF_W < lo || p.x - Contraption.HALF_W > hi) continue;
            if (p.y - Contraption.HALF_H > top || p.y + Contraption.HALF_H < baseY - 0.5f) continue;
            var rp = r.GetComponent<RacePlayer>(); if (rp == null || rp.hasFinished) continue;
            if (steam)
            {
                var rb = r.Rb; if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) continue;
                float g = -Physics2D.gravity.y * Mathf.Max(0.1f, rb.gravityScale);
                float need = Mathf.Sqrt(2f * g * Mathf.Max(0.5f, baseY + height + 0.6f - (p.y - Contraption.HALF_H)));
                if (rb.linearVelocity.y < need - 0.5f)
                {
                    if (rb.linearVelocity.y < need * 0.5f && (r.IsHuman || (Application.absoluteURL ?? "").Contains("botlog=1"))) Debug.Log($"[Geyser] {r.name} launched at ({p.x:F1},{p.y:F1}) vy={need:F1}");
                    rb.linearVelocity = new Vector2(rb.linearVelocity.x, need);
                }
                continue;
            }
            if (r.IsHuman || (Application.absoluteURL ?? "").Contains("botlog=1")) Debug.Log($"[Geyser] {r.name} burnt at ({p.x:F1},{p.y:F1})");
            rp.Why = "geyser"; rp.Respawn();
        }
    }

    bool Box(Vector2 p, float rad) => !(p.x + rad < x - halfW || p.x - rad > x + halfW || p.y + rad < baseY - 0.5f || p.y - rad > baseY + height);
    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        if (steam || !Box(p, rad)) return false;
        for (float t = 0f; t <= horizon; t += 0.05f)
        {
            float tt = Beat.Ahead(t);
            if (Ext(tt) > 0f || Winding(tt)) return true;
        }
        return false;
    }
    public override bool HitAt(Vector2 p, float rad, float t)
    {
        if (steam || !Box(p, rad)) return false;
        float tt = Beat.Ahead(t);
        if (Winding(tt)) return true;   // about to blow: count it
        float e = Ext(tt); return e > 0f && p.y - rad < baseY + height * e;
    }

    // ── procedural sprites ─────────
    static Sprite _jetS, _capS, _dot;
    static Sprite JetSprite => _jetS ??= Contraption.Tex(16, 64, (px, py) =>
    {
        float u = Mathf.Abs(px - 7.5f) / 8f;                          // 0 centre … 1 edge
        if (u > 0.98f) return Contraption.C;
        Color core = new Color(1f, 0.95f, 0.62f), mid = new Color(1f, 0.58f, 0.12f), rim = new Color(0.78f, 0.16f, 0.05f);
        Color c = u < 0.3f ? Color.Lerp(core, mid, u / 0.3f) : Color.Lerp(mid, rim, (u - 0.3f) / 0.68f);
        if (((py + px / 3) % 9) == 0 && u > 0.25f) c = Color.Lerp(c, new Color(1f, 0.85f, 0.4f), 0.6f);   // streaks
        c.a = u > 0.85f ? Mathf.Lerp(1f, 0f, (u - 0.85f) / 0.13f) : 1f;
        return c;
    }, new Vector2(0.5f, 0f), 16);
    static Sprite _sjet, _scap;
    static Sprite SteamJet => _sjet ??= Contraption.Tex(16, 64, (px, py) =>
    {
        float u = Mathf.Abs(px - 7.5f) / 8f;
        if (u > 0.98f) return Contraption.C;
        Color core = new Color(1f, 1f, 1f), rim = new Color(0.72f, 0.86f, 0.98f);
        Color c = Color.Lerp(core, rim, u);
        if (((py + px / 3) % 7) == 0 && u > 0.2f) c = Color.Lerp(c, Color.white, 0.7f);
        c.a = (u > 0.6f ? Mathf.Lerp(0.85f, 0f, (u - 0.6f) / 0.38f) : 0.85f) * (0.75f + 0.25f * Mathf.Sin(py * 0.7f + px));
        return c;
    }, new Vector2(0.5f, 0f), 16);
    static Sprite SteamCap => _scap ??= Contraption.Tex(16, 16, (px, py) =>
    {
        float dx = px - 7.5f, dy = py - 7.5f, r = Mathf.Sqrt(dx * dx + dy * dy) / 8f;
        if (r > 1f) return Contraption.C;
        Color c = Color.Lerp(Color.white, new Color(0.78f, 0.9f, 1f), r);
        c.a = r > 0.7f ? (1f - r) / 0.3f * 0.9f : 0.9f; return c;
    }, new Vector2(0.5f, 0.5f), 16);
    static Sprite CapSprite => _capS ??= Contraption.Tex(16, 16, (px, py) =>
    {
        float dx = px - 7.5f, dy = py - 7.5f, r = Mathf.Sqrt(dx * dx + dy * dy) / 8f;
        if (r > 1f) return Contraption.C;
        Color c = r < 0.45f ? new Color(1f, 0.93f, 0.6f) : Color.Lerp(new Color(1f, 0.6f, 0.15f), new Color(0.85f, 0.2f, 0.05f), (r - 0.45f) / 0.55f);
        c.a = r > 0.88f ? (1f - r) / 0.12f : 1f; return c;
    }, new Vector2(0.5f, 0.5f), 16);
    static Sprite GlowDot => _dot ??= Contraption.Tex(32, 32, (px, py) =>
    {
        float dx = px - 15.5f, dy = py - 15.5f, r = Mathf.Sqrt(dx * dx + dy * dy) / 16f;
        return new Color(1f, 1f, 1f, Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r));
    }, new Vector2(0.5f, 0.5f), 32);
}
