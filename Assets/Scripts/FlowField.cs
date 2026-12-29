using System.Collections.Generic;
using UnityEngine;

/// ORCH 12-29 10:0x (g) / atlas t21 — FLOW FIELD (BlockType 58): a stream band that follows a path (any shape, loops allowed)
/// and carries every racer inside it along the chevrons without input.
///   Block  = x,y = the path origin, w = band width (default 1.8), speed = carry speed u/s (default 9).
///   beat string (';'-separated):  p=x,y x,y ...   path points relative to (x,y) — a smooth curve is laid through them
///                                 name=...        label for the logs
/// Rules: a racer whose centre enters the band rides it: carried along the path, pulled to the centre line by a SOFT spring
/// (~0.35 s, part of gravity and the held direction still push it across), at the end of the path it leaves along the last
/// direction with the carry speed and its air jump back.
/// KRIS 12-29 13:5x — the stream is soft and escapable (human):
///   DASH while riding        = out at once in the dash direction (the dash keeps its own speed), no re-grab for 0.6 s;
///   JUMP, no direction / along the flow = BURST (16 u/s easing back);  JUMP holding against / across = out (current velocity
///                              + a jump impulse);
///   hold against / across > 0.2 s = out (a direction that was already held when entering only counts after it was let go /
///                              changed, so holding → through a loop does not drop you out of it);
///   drift past the band edge = fall out.   Bots keep riding (stiff spring, never fall out).  ?flowsoft=0 = the old hard ride.
/// Each racer keeps its own position along the path, so the crossing point of a loop never makes anyone skip the loop.
[DefaultExecutionOrder(1000)]   // after the racers' own FixedUpdate velocity writes (same as ChainDuo)
public class FlowField : MonoBehaviour
{
    public float width = 1.8f, speed = 9f;
    public string label = "";
    public static readonly List<FlowField> All = new List<FlowField>();

    const float STEP = 0.1f, BURST_V = 16f, BRAKE_V = 2.5f, BURST_T = 0.7f, BRAKE_T = 0.5f, LOST = 2.5f, COOL = 0.45f, OUT_COOL = 0.6f;
    const float SPR_W = 10f, BOT_W = 16f, GRAV_K = 0.3f, IN_A = 45f, STEER_T = 0.2f, EDGE = 0.12f;   // soft ride (13:5x)
    static int _soft = -1; static bool Soft { get { if (_soft < 0) _soft = (Application.absoluteURL ?? "").Contains("flowsoft=0") ? 0 : 1; return _soft == 1; } }
    readonly List<Vector2> _pts = new List<Vector2>();   // samples every STEP u along the curve (world)
    readonly List<Vector2> _tan = new List<Vector2>();
    float _len; Vector2 _lo, _hi;
    class Ride { public float s, v, burstT, brakeT, logT, off, pv, steerT; public Vector2 offV; public int grabDir; public bool armed, dash0; }
    readonly Dictionary<RacerBody, Ride> _rides = new Dictionary<RacerBody, Ride>();
    readonly Dictionary<RacerBody, float> _cool = new Dictionary<RacerBody, float>();
    readonly List<RacerBody> _drop = new List<RacerBody>();
    LineRenderer _band, _chev, _edge;
    float _scroll; bool _jumpQueued;
    public static int Grabs, Exits, Bursts, Brakes, JumpOuts, DashOuts, SteerOuts, FallOuts;   // counters for the review scripts

    public static FlowField Build(Transform parent, BlockData b, bool interactive)
    {
        var go = new GameObject("FlowField"); go.transform.SetParent(parent, false);
        var ff = go.AddComponent<FlowField>();
        ff.width = b.w >= 0.6f && b.w <= 6f ? b.w : 1.8f;
        ff.speed = b.speed >= 2f && b.speed <= 30f ? b.speed : 9f;
        Vector2 o = b.Pos;
        var raw = ff.Parse(b.beat ?? "", o);
        if (raw.Count < 2) { raw.Clear(); raw.Add(o); raw.Add(o + new Vector2(6f, 0f)); }
        ff.Lay(raw);
        ff.Visuals();
        if (!interactive) ff.enabled = false;
        return ff;
    }

    List<Vector2> Parse(string s, Vector2 origin)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var pts = new List<Vector2>();
        foreach (var part in s.Split(';'))
        {
            int eq = part.IndexOf('='); if (eq <= 0) continue;
            string k = part.Substring(0, eq).Trim(), v = part.Substring(eq + 1).Trim();
            if (k == "name") label = v;
            else if (k == "p")
                foreach (var pair in v.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    var xy = pair.Split(',');
                    if (xy.Length == 2 && float.TryParse(xy[0], System.Globalization.NumberStyles.Float, inv, out float x)
                        && float.TryParse(xy[1], System.Globalization.NumberStyles.Float, inv, out float y)) pts.Add(origin + new Vector2(x, y));
                }
        }
        return pts;
    }

    // centripetal-free (uniform) Catmull-Rom through the points, resampled every STEP u of arc length
    void Lay(List<Vector2> p)
    {
        var dense = new List<Vector2>();
        for (int i = 0; i < p.Count - 1; i++)
        {
            Vector2 p0 = p[Mathf.Max(0, i - 1)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(p.Count - 1, i + 2)];
            int n = Mathf.Max(4, Mathf.CeilToInt((p2 - p1).magnitude / 0.04f));
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                dense.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
            }
        }
        dense.Add(p[p.Count - 1]);
        _pts.Clear(); _pts.Add(dense[0]);
        float acc = 0f;
        for (int i = 1; i < dense.Count; i++)
        {
            float d = (dense[i] - dense[i - 1]).magnitude; acc += d;
            while (acc >= STEP) { acc -= STEP; float k = d > 1e-5f ? 1f - acc / d : 1f; _pts.Add(Vector2.Lerp(dense[i - 1], dense[i], k)); }
        }
        if ((_pts[_pts.Count - 1] - dense[dense.Count - 1]).magnitude > 0.02f) _pts.Add(dense[dense.Count - 1]);
        _len = (_pts.Count - 1) * STEP;
        _tan.Clear();
        _lo = _hi = _pts[0];
        for (int i = 0; i < _pts.Count; i++)
        {
            Vector2 a = _pts[Mathf.Max(0, i - 1)], b = _pts[Mathf.Min(_pts.Count - 1, i + 1)];
            _tan.Add((b - a).sqrMagnitude > 1e-8f ? (b - a).normalized : Vector2.right);
            _lo = Vector2.Min(_lo, _pts[i]); _hi = Vector2.Max(_hi, _pts[i]);
        }
        transform.position = _pts[0];
    }

    Vector2 At(float s) { float f = Mathf.Clamp(s / STEP, 0f, _pts.Count - 1); int i = Mathf.Min((int)f, _pts.Count - 2); return Vector2.Lerp(_pts[i], _pts[i + 1], f - i); }
    Vector2 TanAt(float s) { int i = Mathf.Clamp(Mathf.RoundToInt(s / STEP), 0, _tan.Count - 1); return _tan[i]; }

    /// nearest sample to p (first one wins at a crossing); returns the distance
    float Nearest(Vector2 p, out float s)
    {
        float best = float.MaxValue; int bi = 0;
        for (int i = 0; i < _pts.Count; i++) { float d = (p - _pts[i]).sqrMagnitude; if (d < best - 1e-4f) { best = d; bi = i; } }
        s = bi * STEP; return Mathf.Sqrt(best);
    }

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable()
    {
        All.Remove(this);
        foreach (var kv in _rides) if (kv.Key != null) Release(kv.Key, kv.Value, false);
        _rides.Clear();
    }

    public bool Carrying(RacerBody r) => r != null && _rides.ContainsKey(r);
    public static bool Carried(RacerBody r) { for (int i = 0; i < All.Count; i++) if (All[i].Carrying(r)) return true; return false; }

    void Update()
    {
        // chevrons scroll along the band at the carry speed (Tile mode: 1 texture tile = 1 / TILE u)
        _scroll += Time.deltaTime * speed / CHEV_TILE;
        if (_chev != null && BeatCull.Visible((_lo + _hi) * 0.5f, (_hi - _lo).magnitude * 0.5f + 2f))
            _chev.material.mainTextureOffset = new Vector2(-Mathf.Repeat(_scroll, 1f), 0f);
        // the human's jump press (read here, used in the next physics step)
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if ((kb != null && kb.spaceKey.wasPressedThisFrame) || TouchInput.jumpDown) _jumpQueued = true;
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime, now = Time.time;
        bool jump = _jumpQueued; _jumpQueued = false;
        bool soft = Soft;
        var all = RacerBody.All;
        Vector2 lo = _lo - Vector2.one * (width * 0.5f + 0.2f), hi = _hi + Vector2.one * (width * 0.5f + 0.2f);
        for (int i = all.Count - 1; i >= 0; i--)
        {
            var r = all[i];
            if (r == null || !r.isActiveAndEnabled || GhostFly.IsPhys(r) || _rides.ContainsKey(r)) continue;
            Vector2 p = r.Rb.position;
            if (p.x < lo.x || p.x > hi.x || p.y < lo.y || p.y > hi.y) continue;
            if (_cool.TryGetValue(r, out float until) && now < until) continue;
            if (Nearest(p, out float s) > width * 0.5f || s > _len - 0.3f) continue;
            var rp = r.GetComponent<RacePlayer>(); if (rp != null && rp.hasFinished) continue;
            var pc0 = r.IsHuman ? r.GetComponent<PlayerController>() : null;
            if (soft && pc0 != null && pc0.isActiveAndEnabled && pc0.IsDashing) continue;   // a dash punches straight through the band
            Vector2 t = TanAt(s), n = new Vector2(-t.y, t.x);
            if (Vector2.Dot(r.Rb.linearVelocity, t) < -2f) continue;   // walking / jumping against the stream passes through (the way back)
            Vector2 d = p - At(s);
            var ride = new Ride { s = s, offV = Vector2.ClampMagnitude(d, width * 0.5f), v = Mathf.Clamp(Vector2.Dot(r.Rb.linearVelocity, t), speed, BURST_V) };
            ride.off = Mathf.Clamp(Vector2.Dot(d, n), -width * 0.5f, width * 0.5f);
            ride.pv = Mathf.Clamp(Vector2.Dot(r.Rb.linearVelocity, n), -4f, 4f);
            if (pc0 != null) { ride.grabDir = DirOf(pc0.MoveX); ride.dash0 = pc0.IsDashing; }
            _rides[r] = ride; Grabs++;
            if (r.IsHuman) { Sfx.PlayPitched("wind", 0.4f, 1.25f, 0.1f, 0.05f); Debug.Log($"[Flow] {label} grab {r.name} s={s:F1}/{_len:F1} off={ride.off:F2}"); }
        }

        _drop.Clear(); _dropOut.Clear();
        Vector2 g = Physics2D.gravity;
        foreach (var kv in _rides)
        {
            var r = kv.Key; var ride = kv.Value;
            if (r == null || !r.isActiveAndEnabled) { _drop.Add(r); continue; }
            var rb = r.Rb;
            Vector2 tw = TanAt(ride.s), nw = new Vector2(-tw.y, tw.x);
            Vector2 want = At(ride.s) + (soft ? nw * ride.off : ride.offV);
            if ((rb.position - want).magnitude > LOST) { _drop.Add(r); continue; }   // respawned / thrown away
            var rp = r.GetComponent<RacePlayer>(); if (rp != null && rp.hasFinished) { _drop.Add(r); continue; }
            var pc = r.IsHuman ? r.GetComponent<PlayerController>() : null;
            if (pc != null && !pc.isActiveAndEnabled) pc = null;
            float mx = pc != null ? pc.MoveX : 0f;
            int dir = DirOf(mx);
            // along = the held direction points the same way as the stream's horizontal part; across = the stream is
            // (nearly) vertical, any held direction crosses it
            bool along = dir != 0 && Mathf.Abs(tw.x) > 0.25f && dir == (int)Mathf.Sign(tw.x);
            bool off = dir != 0 && !along;   // against or across

            if (soft && pc != null)
            {
                // (1) DASH = out at once in the dash direction (PlayerController already wrote the dash velocity this step)
                if (pc.IsDashing && !ride.dash0)
                {
                    rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * 0.3f);
                    DashOuts++; Out(r, ride, "DASH-OUT"); _dropOut.Add(r); continue;
                }
                if (!pc.IsDashing) ride.dash0 = false;
                // (2) JUMP holding against / across = out with the current velocity + a jump
                if (jump && off)
                {
                    Vector2 v0 = tw * ride.v + nw * ride.pv;
                    rb.linearVelocity = new Vector2(v0.x + dir * 2f, Mathf.Min(20f, Mathf.Max(v0.y, 0f) * 0.5f + pc.jumpForce * 0.9f));
                    JumpOuts++; Sfx.PlayPitched("jump", 0.5f, 1.1f, 0.1f, 0.05f); Out(r, ride, "JUMP-OUT"); _dropOut.Add(r); continue;
                }
                // (3) a deliberate hold against / across for > 0.2 s = out
                if (dir != ride.grabDir) ride.armed = true;
                if (off && ride.armed) ride.steerT += dt; else ride.steerT = 0f;
                if (ride.steerT > STEER_T)
                {
                    Vector2 v0 = tw * ride.v * 0.7f + nw * ride.pv;
                    rb.linearVelocity = new Vector2(v0.x + dir * 3f, v0.y);
                    SteerOuts++; Out(r, ride, "STEER-OUT"); _dropOut.Add(r); continue;
                }
            }

            if (r.IsHuman && jump && (!soft || !off))
            {
                Vector2 t = tw;
                bool against = !soft && Mathf.Abs(mx) > 0.1f && Mathf.Abs(t.x) > 0.25f && Mathf.Sign(mx) != Mathf.Sign(t.x);
                if (against) { ride.brakeT = BRAKE_T; ride.burstT = 0f; Brakes++; Sfx.PlayPitched("land", 0.5f, 0.8f, 0.1f, 0.05f); }
                else { ride.burstT = BURST_T; ride.brakeT = 0f; ride.v = BURST_V; Bursts++; Sfx.PlayPitched("dash", 0.55f, 1.15f, 0.1f, 0.05f); }
                Debug.Log($"[Flow] {label} {(against ? "BRAKE" : "BURST")} s={ride.s:F1}");
            }
            float target = speed;
            if (ride.brakeT > 0f) { ride.brakeT -= dt; target = BRAKE_V; ride.v = Mathf.MoveTowards(ride.v, BRAKE_V, 60f * dt); }
            else if (ride.burstT > 0f) { ride.burstT -= dt; ride.v = Mathf.MoveTowards(ride.v, speed, (BURST_V - speed) / BURST_T * dt); }
            else ride.v = Mathf.MoveTowards(ride.v, target, 18f * dt);

            ride.s += ride.v * dt;
            if (ride.s >= _len) { Release(r, ride, true); _drop.Add(r); continue; }
            Vector2 tn = TanAt(ride.s), nn = new Vector2(-tn.y, tn.x);
            Vector2 next;
            if (soft)
            {
                // (4) soft spring to the centre line; part of gravity and the held direction still push across the band
                float w = r.IsHuman ? SPR_W : BOT_W;
                float a = -w * w * ride.off - 2f * w * ride.pv;
                if (r.IsHuman) a += Vector2.Dot(g * rb.gravityScale * GRAV_K, nn) + Vector2.Dot(new Vector2(mx * IN_A, 0f), nn);
                ride.pv += a * dt; ride.off += ride.pv * dt;
                float half = width * 0.5f;
                if (!r.IsHuman) { if (Mathf.Abs(ride.off) > half) { ride.off = Mathf.Clamp(ride.off, -half, half); ride.pv = 0f; } }
                else if (Mathf.Abs(ride.off) > half + EDGE)
                {
                    rb.linearVelocity = tn * ride.v + nn * ride.pv;   // (fell out over the edge: keep the stream's push)
                    FallOuts++; Out(r, ride, "FALL-OUT"); _dropOut.Add(r); continue;
                }
                next = At(ride.s) + nn * ride.off;
            }
            else { ride.offV *= Mathf.Exp(-dt / 0.1f); next = At(ride.s) + ride.offV; }
            rb.linearVelocity = (next - rb.position) / dt;
            if (soft) rb.linearVelocity -= g * rb.gravityScale * dt;   // the physics step adds gravity after this — cancel it (our own share is in the spring)
            r.IntentVx = rb.linearVelocity.x;
            if (r.IsHuman) Sfx.Hold("wind", 0.32f + 0.25f * Mathf.Clamp01((ride.v - speed) / (BURST_V - speed)));
        }
        foreach (var r in _drop) { _rides.Remove(r); if (r != null) _cool[r] = now + COOL; }
        foreach (var r in _dropOut) { _rides.Remove(r); if (r != null) _cool[r] = now + OUT_COOL; }
    }

    readonly List<RacerBody> _dropOut = new List<RacerBody>();
    static int DirOf(float mx) => mx > 0.1f ? 1 : mx < -0.1f ? -1 : 0;

    /// left the stream early (dash / jump / steer / edge): the racer keeps the velocity just set, gets its air jump back
    void Out(RacerBody r, Ride ride, string how)
    {
        var pc = r.GetComponent<PlayerController>();
        if (pc != null && pc.isActiveAndEnabled) pc.RefillAirJump();
        r.IntentVx = r.Rb.linearVelocity.x;
        Debug.Log($"[Flow] {label} {how} {r.name} s={ride.s:F1} v=({r.Rb.linearVelocity.x:F1},{r.Rb.linearVelocity.y:F1}) off={ride.off:F2}");
    }

    void Release(RacerBody r, Ride ride, bool atEnd)
    {
        if (r == null) return;
        if (atEnd)
        {
            Vector2 t = _tan[_tan.Count - 1];
            r.Rb.linearVelocity = t * ride.v;
            Exits++;
            if (r.IsHuman) Debug.Log($"[Flow] {label} exit {r.name} v={ride.v:F1} at ({r.Rb.position.x:F1},{r.Rb.position.y:F1})");
        }
        var pc = r.GetComponent<PlayerController>();
        if (pc != null && pc.isActiveAndEnabled) pc.RefillAirJump();
    }

    // ── look: a soft stream band, two thin edge lines, chevrons that scroll at the carry speed ──
    const float CHEV_TILE = 0.9f;
    static Material _mat; static Texture2D _chevTex, _bandTex;

    void Visuals()
    {
        var pos = new Vector3[_pts.Count];
        for (int i = 0; i < _pts.Count; i++) pos[i] = new Vector3(_pts[i].x, _pts[i].y, 0f);
        LineRenderer Mk(string n, Texture2D tex, float w, Color c, int order, bool tile)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true; lr.positionCount = pos.Length; lr.SetPositions(pos);
            lr.startWidth = lr.endWidth = w; lr.numCapVertices = 0; lr.numCornerVertices = 0;   // the path is sampled every 0.1 u; corner fans drew seams across the loop
            lr.alignment = LineAlignment.TransformZ;
            if (_mat == null) _mat = new Material(Shader.Find("Sprites/Default"));
            lr.material = new Material(_mat) { mainTexture = tex };
            lr.textureMode = tile ? LineTextureMode.Tile : LineTextureMode.Stretch;
            if (tile) lr.textureScale = new Vector2(1f / CHEV_TILE, 1f);
            lr.startColor = lr.endColor = c; lr.sortingOrder = order;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
            return lr;
        }
        _band = Mk("band", BandTex, width, new Color(0.35f, 0.95f, 0.9f, 0.32f), 1, false);
        // fade the band in at the mouth and out at the end so it reads as a stream, not a pipe
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(0.35f, 0.95f, 0.9f), 0f), new GradientColorKey(new Color(0.55f, 0.85f, 1f), 1f) },
                  new[] { new GradientAlphaKey(0.05f, 0f), new GradientAlphaKey(0.34f, 0.06f), new GradientAlphaKey(0.34f, 0.92f), new GradientAlphaKey(0.0f, 1f) });
        _band.colorGradient = g;
        _chev = Mk("chevrons", ChevTex, width * 0.62f, new Color(0.85f, 1f, 0.98f, 0.9f), 2, true);
        var g2 = new Gradient();
        g2.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.05f), new GradientAlphaKey(0.9f, 0.93f), new GradientAlphaKey(0f, 1f) });
        _chev.colorGradient = g2;
        // inlet ring: a small gold torii-like mouth so the start reads as "get in here"
        var mouth = Contraption.Part(transform, "mouth", MouthSprite, Vector3.zero, new Vector3(0.5f, width + 0.4f, 1f), 3);
        mouth.transform.position = _pts[0] - _tan[0] * 0.15f;
        mouth.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(_tan[0].y, _tan[0].x) * Mathf.Rad2Deg);
    }

    static Texture2D BandTex
    {
        get
        {
            if (_bandTex != null) return _bandTex;
            var t = new Texture2D(4, 32) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                float d = Mathf.Abs(y - 15.5f) / 16f;                       // 0 centre .. 1 edge
                float a = d > 0.9f ? 1f : d > 0.82f ? 0.35f : 0.55f + 0.45f * (1f - d) * 0.4f;   // bright rims, soft body
                for (int x = 0; x < 4; x++) t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            t.Apply(); return _bandTex = t;
        }
    }

    // one ">" per tile, pointing along +u (= the flow direction)
    static Texture2D ChevTex
    {
        get
        {
            if (_chevTex != null) return _chevTex;
            const int W = 32, H = 32;
            var t = new Texture2D(W, H) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float v = (y + 0.5f) / H - 0.5f;               // -0.5..0.5 across
                    float tip = 0.62f - Mathf.Abs(v) * 0.7f;        // the chevron's centre line in u
                    float u = (x + 0.5f) / W;
                    float d = Mathf.Abs(u - tip);
                    float a = Mathf.Abs(v) > 0.46f ? 0f : Mathf.Clamp01((0.075f - d) / 0.03f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply(); return _chevTex = t;
        }
    }

    static Sprite _mouthS;
    static Sprite MouthSprite => _mouthS ??= Contraption.Tex(4, 16, (x, y) =>
        y == 0 || y == 15 ? new Color(0.1f, 0.07f, 0.1f) : (x == 0 || x == 3 ? new Color(0.1f, 0.07f, 0.1f) : (y < 3 || y > 12 ? Contraption.Gold : new Color(0.85f, 0.25f, 0.2f))),
        new Vector2(0.5f, 0.5f), 16);
}
