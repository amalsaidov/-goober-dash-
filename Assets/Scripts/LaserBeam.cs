using System.Collections.Generic;
using UnityEngine;

/// ORCH 12-29 10:0x (f) / atlas t25 — LASERS from composable parts (BlockType 57 LaserBeam). One generic beam instead of
/// fixed-size laser sprites (KRIS 18:5x (b) rule): any length, any orientation, three motion parts that combine freely.
///   Block  = the beam: x,y = centre (spinner: the hub), long side of w x h = the beam (spinner: w = diameter);
///            speed = period in beat-s (default 2.4 = 4 beats; sign < 0 = spinner turns clockwise), distance = phase beat-s.
///   beat string (all optional, ';'-separated):
///     pat=xx..     GATE: on / off per beat ('x' = on). The emitters pulse one beat before every switch-on.
///     mv=dx,dy     RUNNER: the beam travels rest -> rest + mv and back (smooth) once per period.
///     rot=1        SPINNER: the beam turns round the hub once per period; arms=N beams (1 = a single arm of radius w/2,
///                  2+ = evenly spaced arms; default 2 = one beam through the hub).
///     warn=0.6     look-ahead of the thin warning line in beat-s (runner / spinner: where the beam will be; gate: blink time)
///     emit=0       no emitter boxes at the beam ends (gate / runner); rail=0 no rails for a runner's emitters
///     col=RRGGBB   beam colour (default hot pink-red)
///     name=...     label for the logs
/// Touch = back to the last checkpoint (a shield absorbs one hit). Nothing blocks: no colliders, the NavGraph never sees it;
/// bots read Danger / HitAt like for saws (exact segment test at the look-ahead time).
public class LaserBeam : MovingHazard
{
    public float length = 4f, period = 2.4f, phase;
    public bool vertical, spinner, cw, emitters = true, rails = true;
    public int arms = 2;
    public string pattern = "";
    public Vector2 move;
    public float warn = Beat.LEN;
    public Color colour = new Color(1f, 0.18f, 0.36f);
    public string label = "";

    const float KILL_R = 0.1f, MERCY = 0.1f;
    Vector2 _rest;
    readonly List<SpriteRenderer> _beams = new List<SpriteRenderer>(), _warns = new List<SpriteRenderer>(), _glows = new List<SpriteRenderer>();
    Transform _emA, _emB, _hub;
    bool _wasOn; float _logT = -9f;

    public static LaserBeam Build(Transform parent, BlockData b, bool interactive)
    {
        var go = new GameObject("LaserBeam"); go.transform.SetParent(parent, false);
        var lb = go.AddComponent<LaserBeam>();
        lb.vertical = b.h > b.w;
        lb.length = Mathf.Max(0.6f, Mathf.Max(b.w, b.h));
        lb.period = Mathf.Abs(b.speed) >= 0.6f ? Mathf.Abs(b.speed) : 2.4f;
        lb.cw = b.speed < 0f;
        lb.phase = b.distance >= 0f && b.distance < 60f ? b.distance : 0f;
        lb.Parse(b.beat ?? "");
        lb.Init(b.Pos, interactive);
        if (!interactive) lb.enabled = false; else AccessFx.Hazard(go);
        return lb;
    }

    void Parse(string s)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        float F(string x) => float.TryParse(x, System.Globalization.NumberStyles.Float, inv, out float f) ? f : 0f;
        foreach (var part in s.Split(';'))
        {
            int eq = part.IndexOf('='); if (eq <= 0) continue;
            string k = part.Substring(0, eq).Trim(), v = part.Substring(eq + 1).Trim();
            switch (k)
            {
                case "pat": pattern = v; break;
                case "mv": { var xy = v.Split(','); if (xy.Length == 2) move = new Vector2(F(xy[0]), F(xy[1])); break; }
                case "rot": spinner = v != "0"; break;
                case "arms": arms = Mathf.Clamp(Mathf.RoundToInt(F(v)), 1, 4); break;
                case "warn": warn = Mathf.Clamp(F(v), 0.15f, 2.4f); break;
                case "emit": emitters = v != "0"; break;
                case "rail": rails = v != "0"; break;
                case "col": if (ColorUtility.TryParseHtmlString("#" + v, out var c)) colour = c; break;
                case "name": label = v; break;
            }
        }
        // a gate pattern sets the period (1 char = 1 beat) unless the beam also runs / spins on its own period
        if (pattern.Length > 0 && !spinner && move.sqrMagnitude < 0.0001f) period = pattern.Length * Beat.LEN;
    }

    // ── beat-time kinematics ──
    float Local(float t) => Mathf.Repeat(t + phase, period);
    bool On(float t)
    {
        if (pattern.Length == 0) return true;
        int i = Mathf.FloorToInt(Mathf.Repeat(t + phase, pattern.Length * Beat.LEN) / Beat.LEN);
        return pattern[Mathf.Clamp(i, 0, pattern.Length - 1)] == 'x';
    }
    /// the beam is off now and switches on within `warn` beat-s
    bool Arming(float t) => !On(t) && On(t + warn);
    Vector2 Offset(float t)
    {
        if (move.sqrMagnitude < 0.0001f) return Vector2.zero;
        float k = 0.5f - 0.5f * Mathf.Cos(Local(t) / period * Mathf.PI * 2f);
        return move * k;
    }
    float Angle(float t, int arm)
    {
        float base0 = vertical ? 90f : 0f;
        if (!spinner) return base0;
        float turn = Local(t) / period * 360f * (cw ? -1f : 1f);
        return base0 + turn + arm * (arms <= 1 ? 0f : 360f / arms);
    }
    /// world segment of beam `arm` at beat time t
    void Seg(float t, int arm, out Vector2 a, out Vector2 b)
    {
        Vector2 c = _rest + Offset(t);
        float r = Angle(t, arm) * Mathf.Deg2Rad; Vector2 d = new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        if (spinner) { float rad = length * 0.5f; a = c; b = c + d * rad; if (arms == 2) { a = c - d * rad; } }
        else { a = c - d * length * 0.5f; b = c + d * length * 0.5f; }
    }
    int Beams => spinner ? (arms == 2 ? 1 : arms) : 1;

    // ── visuals ──
    public void Init(Vector2 rest, bool interactive)
    {
        _rest = rest; transform.position = rest;
        for (int i = 0; i < Beams; i++)
        {
            var glow = Contraption.Part(transform, "glow", BeamSprite, Vector3.zero, Vector3.one, 9); glow.color = new Color(colour.r, colour.g, colour.b, 0.38f); _glows.Add(glow);
            var core = Contraption.Part(transform, "beam", CoreSprite, Vector3.zero, Vector3.one, 10); core.color = Color.Lerp(colour, Color.white, 0.75f); _beams.Add(core);
            var w = Contraption.Part(transform, "warn", CoreSprite, Vector3.zero, Vector3.one, 8); w.color = new Color(colour.r, colour.g, colour.b, 0f); _warns.Add(w);
        }
        if (spinner)
        {
            var hub = Contraption.Part(transform, "hub", HubSprite, Vector3.zero, new Vector3(0.7f, 0.7f, 1f), 11); _hub = hub.transform;
        }
        else if (emitters)
        {
            _emA = Contraption.Part(transform, "emitterA", EmitterSprite, Vector3.zero, new Vector3(0.5f, 0.5f, 1f), 11).transform;
            _emB = Contraption.Part(transform, "emitterB", EmitterSprite, Vector3.zero, new Vector3(0.5f, 0.5f, 1f), 11).transform;
            if (rails && move.sqrMagnitude > 0.0001f)
            {   // the emitters ride two thin rails along the run
                float r0 = Angle(0f, 0) * Mathf.Deg2Rad; Vector2 d = new Vector2(Mathf.Cos(r0), Mathf.Sin(r0));
                float ml = move.magnitude, ang = Mathf.Atan2(move.y, move.x) * Mathf.Rad2Deg;
                for (int s = -1; s <= 1; s += 2)
                {
                    // KRIS 12-30 01:51: a real dark metal rail (was a hair-thin line) with an end stop at both ends of the run
                    Vector3 mid = (Vector3)(d * (length * 0.5f + 0.02f) * s + move * 0.5f);
                    var rail = Contraption.Part(transform, "rail", RailSprite, mid, new Vector3(ml + 0.7f, 0.4f, 1f), 3);
                    rail.transform.localRotation = Quaternion.Euler(0, 0, ang);
                    for (int e = -1; e <= 1; e += 2)
                    {
                        var stop = Contraption.Part(transform, "stop", StopSprite, mid + (Vector3)(move.normalized * (ml * 0.5f + 0.42f) * e), new Vector3(0.34f, 0.34f, 1f), 4);
                        stop.transform.localRotation = Quaternion.Euler(0, 0, ang);
                    }
                }
            }
        }
        Pose(interactive ? Beat.T : 0f);
    }

    static void Lay(SpriteRenderer sr, Vector2 a, Vector2 b, Vector2 origin, float thick)
    {
        Vector2 d = b - a; float len = d.magnitude;
        sr.transform.localPosition = (a + b) * 0.5f - origin;
        sr.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        sr.transform.localScale = new Vector3(Mathf.Max(0.01f, len), thick, 1f);
    }

    void Pose(float t)
    {
        bool on = On(t), arming = Arming(t);
        float flick = 0.88f + 0.12f * Mathf.Sin(Time.time * 53f) * Mathf.Sin(Time.time * 31f);
        for (int i = 0; i < _beams.Count; i++)
        {
            Seg(t, i == 0 ? 0 : i, out var a, out var b);
            Lay(_beams[i], a, b, _rest, 0.1f * flick);
            Lay(_glows[i], a, b, _rest, 0.3f + 0.05f * flick);
            _beams[i].enabled = _glows[i].enabled = on;
            // the warning line: a gate blinks it where the beam will switch on; a moving beam shows where it will be next
            bool moving = spinner || move.sqrMagnitude > 0.0001f;
            float wa = 0f;
            // KRIS 12-30 01:51 «зачем ему фоновый лазер»: the thin preview line (where a moving beam will be / where a gate will
            // switch on) read as a second laser. Gone: ONE beam only. A gate now warns with its hardware — the emitters (rotor:
            // the hub) pulse before the switch-on; a sweep shows its travel by the rails and end stops. ?laserguide=1 = old lines.
            if (Guides)
            {
                if (arming) { float u = Mathf.Repeat(t, Beat.LEN * 0.5f) / (Beat.LEN * 0.5f); wa = u < 0.55f ? 0.9f : 0.15f; Seg(t + warn, i, out a, out b); }
                else if (moving && on && On(t + warn)) { wa = 0.6f; Seg(t + warn, i, out a, out b); }
                if (wa > 0f) Lay(_warns[i], a, b, _rest, 0.055f);
            }
            var wc = Color.Lerp(colour, Color.white, 0.45f); _warns[i].color = new Color(wc.r, wc.g, wc.b, wa);
        }
        Seg(t, 0, out var e0, out var e1);
        if (_emA != null)
        {
            float r = Angle(t, 0);
            _emA.localPosition = e0 - _rest; _emA.localRotation = Quaternion.Euler(0, 0, r + 180f);
            _emB.localPosition = e1 - _rest; _emB.localRotation = Quaternion.Euler(0, 0, r);
        }
        if (_hub != null) _hub.localPosition = Offset(t);
        if (!Guides)
        {   // switch-on warning = the hardware pulses (two blinks per beat while arming)
            float k = 1f;
            if (arming) { float u = Mathf.Repeat(t, Beat.LEN * 0.5f) / (Beat.LEN * 0.5f); k = u < 0.55f ? 1.45f : 1f; }
            if (_emA != null) { _emA.localScale = _emB.localScale = new Vector3(0.5f * k, 0.5f * k, 1f); }
            if (_hub != null) _hub.localScale = new Vector3(0.7f * k, 0.7f * k, 1f);
        }
    }
    static int _guides = -1;
    static bool Guides { get { if (_guides < 0) _guides = (Application.absoluteURL ?? "").Contains("laserguide=1") ? 1 : 0; return _guides == 1; } }
    static Sprite _stopS;
    // end stop of a sweep rail: a dark metal block with a gold bolt
    static Sprite StopSprite => _stopS ??= Contraption.Tex(8, 8, (x, y) =>
    {
        if (x == 0 || y == 0 || x == 7 || y == 7) return new Color(0.08f, 0.06f, 0.1f);
        if (x >= 3 && x <= 4 && y >= 3 && y <= 4) return Contraption.Gold;
        return y > 3 ? new Color(0.4f, 0.37f, 0.44f) : new Color(0.26f, 0.23f, 0.3f);
    }, new Vector2(0.5f, 0.5f), 8);

    void Update()
    {
        if (_beams.Count == 0) return;
        float reach = spinner ? length * 0.5f : length * 0.5f + move.magnitude;
        if (!BeatCull.Visible(_rest + move * 0.5f, reach + 1f)) return;
        float t = Beat.T; bool on = On(t);
        Pose(t);
        if (on && !_wasOn && pattern.Length > 0)
        {   // switch-on zap, only when the camera is close
            var cam = Camera.main;
            if (cam != null)
            {
                float dist = ((Vector2)cam.transform.position - _rest).magnitude;
                if (dist < 10f) Sfx.PlayPitched("zip", 0.18f + 0.22f * (1f - dist / 10f), 1.9f, 0.05f, 0.04f);
            }
        }
        _wasOn = on;
    }

    // segment vs the racer's box grown by the beam radius (Liang–Barsky clip)
    static bool SegHitsBox(Vector2 a, Vector2 b, Vector2 lo, Vector2 hi)
    {
        float t0 = 0f, t1 = 1f; Vector2 d = b - a;
        bool Clip(float p, float q)
        {
            if (Mathf.Abs(p) < 1e-6f) return q >= 0f;
            float r = q / p;
            if (p < 0f) { if (r > t1) return false; if (r > t0) t0 = r; }
            else { if (r < t0) return false; if (r < t1) t1 = r; }
            return true;
        }
        return Clip(-d.x, a.x - lo.x) && Clip(d.x, hi.x - a.x) && Clip(-d.y, a.y - lo.y) && Clip(d.y, hi.y - a.y);
    }
    bool Hits(float t, Vector2 c, float hw, float hh)
    {
        if (!On(t)) return false;
        Vector2 lo = c - new Vector2(hw + KILL_R, hh + KILL_R), hi = c + new Vector2(hw + KILL_R, hh + KILL_R);
        for (int i = 0; i < Beams; i++) { Seg(t, i, out var a, out var b); if (SegHitsBox(a, b, lo, hi)) return true; }
        return false;
    }

    void FixedUpdate()
    {
        if (_beams.Count == 0) return;
        float t = Beat.T;
        if (!On(t)) return;
        var col = RacerBody.All;
        for (int i = col.Count - 1; i >= 0; i--)
        {
            var r = col[i];
            if (r == null || GhostFly.IsPhys(r)) continue;
            Vector2 p = r.transform.position;
            if (!Hits(t, p, Contraption.HALF_W - MERCY, Contraption.HALF_H - MERCY)) continue;
            var rp = r.GetComponent<RacePlayer>(); if (rp == null || rp.hasFinished) continue;
            var buffs = r.GetComponent<RacerBuffs>();
            if (buffs != null && buffs.TryAbsorb()) continue;
            if (r.IsHuman || (Application.absoluteURL ?? "").Contains("botlog=1"))
                if (Time.time - _logT > 0.3f) { _logT = Time.time; Debug.Log($"[Laser] {label} {r.name} cut at ({p.x:F1},{p.y:F1}) t={t:F2}"); }
            rp.Why = "laser " + label; rp.Respawn();
        }
    }

    // ── bots ──
    public override bool ExactHit => true;
    public override bool HitAt(Vector2 p, float rad, float t) => Hits(Beat.Ahead(t), p, rad, rad);
    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        float reach = spinner ? length * 0.5f : length * 0.5f + move.magnitude;
        if ((p - (_rest + move * 0.5f)).sqrMagnitude > (reach + rad + 1f) * (reach + rad + 1f)) return false;
        for (float s = 0f; s <= horizon; s += 0.05f) if (Hits(Beat.Ahead(s), p, rad, rad)) return true;
        return false;
    }
    public override bool Inside(Vector2 p)
    {
        float reach = spinner ? length * 0.5f : length * 0.5f + move.magnitude;
        return (p - (_rest + move * 0.5f)).sqrMagnitude < reach * reach;
    }

    // ── art (generated) ──
    static Sprite _beamS, _coreS, _emS, _hubS, _railS;
    // soft glow across the thickness (sprite 1 x 1 u: scale x = length, y = thickness)
    static Sprite BeamSprite => _beamS ??= MkBeam(16, (y) => { float d = Mathf.Abs(y - 7.5f) / 8f; return Mathf.Pow(1f - d, 2.2f); });
    // hard bright core with a 1-px soft edge
    static Sprite CoreSprite => _coreS ??= MkBeam(8, (y) => y == 0 || y == 7 ? 0.45f : 1f);
    static Sprite MkBeam(int H, System.Func<int, float> a)
    {
        var t = new Texture2D(4, H) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < H; y++) for (int x = 0; x < 4; x++) t.SetPixel(x, y, new Color(1f, 1f, 1f, a(y)));
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 4, H), new Vector2(0.5f, 0.5f), 4f, 0, SpriteMeshType.FullRect);
    }
    // emitter box: dark metal housing, gold bolts, the red lens on the +x face (the beam leaves through +x)
    static Sprite EmitterSprite => _emS ??= Contraption.Tex(12, 12, (x, y) =>
    {
        if (x == 0 || y == 0 || y == 11 || x == 11) return new Color(0.08f, 0.06f, 0.1f);
        if (x >= 8 && y >= 3 && y <= 8) return x >= 10 ? new Color(1f, 0.55f, 0.65f) : new Color(0.95f, 0.2f, 0.35f);
        if ((x == 2 || x == 6) && (y == 2 || y == 9)) return Contraption.Gold;
        return y > 6 ? new Color(0.36f, 0.33f, 0.4f) : new Color(0.24f, 0.21f, 0.28f);
    }, new Vector2(0.5f, 0.5f), 12);
    // spinner hub: round dark metal disc with a gold ring and a steel axle bolt (KRIS 12-30 01:51: no pink / glowing centre -
    // it is hardware, the only glowing thing is the beam)
    static Sprite HubSprite => _hubS ??= Contraption.Tex(16, 16, (x, y) =>
    {
        float dx = x - 7.5f, dy = y - 7.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
        if (r > 7.6f) return Contraption.C;
        if (r > 6.6f) return new Color(0.08f, 0.06f, 0.1f);
        if (r > 5.4f) return Contraption.Gold;
        if (r > 2.6f) return dy > 0 ? new Color(0.36f, 0.33f, 0.4f) : new Color(0.24f, 0.21f, 0.28f);
        return r > 1.4f ? new Color(0.12f, 0.1f, 0.15f) : new Color(0.62f, 0.6f, 0.68f);
    }, new Vector2(0.5f, 0.5f), 16);
    static Sprite RailSprite => _railS ??= Contraption.Tex(8, 4, (x, y) =>
        y == 0 || y == 3 ? new Color(0.1f, 0.08f, 0.12f) : ((x / 2) % 2 == 0 ? new Color(0.42f, 0.4f, 0.46f) : new Color(0.56f, 0.54f, 0.6f)), new Vector2(0.5f, 0.5f), 8);
}
