using System.Collections.Generic;
using UnityEngine;

/// Match 2.0 M15c (Kris 05:04) — deadly moving hazards, hand-placed in the map scripts (Docs/handmaps/m7_hanami.py).
///   Crusher (BlockType 24): a heavy stone press in a housing. Block = the whole column it slams through (long side =
///                           axis; speed sign = direction (+ right/up), |speed| = period s, distance = phase s).
///                           Telegraph: shaking slab + blinking lamp + red marks where it lands. Caught under it = crushed
///                           (respawn at the checkpoint). Sideways = a wall that slams shut across a corridor.
///   SawArm  (BlockType 25): saw blades on a rotating arm (centre = hub, w = diameter, speed = rad/s (+ CCW),
///                           distance = blade count 1..3).
///   SawRail (BlockType 26): a saw riding a rail back and forth (block = rail, long side = axis, |speed| = period s,
///                           distance = phase s); eased at the ends so the timing is readable.
/// All run on Beat time (U67 BeatClock: hazard time locked to the music's beat grid; periods in the maps are beat multiples of Beat.LEN).
/// No colliders that block (NavGraph never sees them); bots ask MovingHazard.AnyDanger / AnyInside before going.
///
/// U67 — Beat time ("beat-seconds"): 1 beat = LEN = 0.6 beat-seconds whatever the real tempo, so map periods stay in the old
/// 100-BPM units. Beat-time = game time (Time.time: pauses, hit-stop) × k, k = BPM/100 (× Rate in the saw final), plus a
/// gentle phase lock (≤ ±5 % tempo) that pulls the beat grid onto the music track (BeatClock reads the AudioSource clock).
/// No music / muted / locked audio → the fixed BPM free-runs (same feel, no lock).
public static class Beat
{
    public const float LEN = 0.6f;            // 1 beat in beat-seconds (a bar = 4 beats = 2.4)
    public const float BPM = 104f;            // Audio/music.wav (measured onset comb: 103.96 BPM, first beat at 0.453 s)
    public const float MUSIC_OFFSET = 0.453f; // s into the track of a downbeat
    public const float BASE_K = BPM / 100f;   // beat-seconds per real second
    /// M19: the saw final speeds every mover up. While warped, hazard time runs at Rate × the normal speed.
    public static float Rate = 1f;
    static bool _warp;
    static double _aReal, _aT; static float _k = BASE_K, _lock = 1f;   // T = _aT + (Time.time - _aReal) × _k
    public static float T => (float)(_aT + (Time.time - _aReal) * _k);
    /// hazard time `t` real seconds from now (bots' look-ahead)
    public static float Ahead(float t) => T + t * _k;
    public static float K => _k;
    public static void Warp(bool on) { _warp = on; if (!on) Rate = 1f; Retune(); }
    public static void Tick(float dt) { Retune(); }   // SawDodge: Rate changed this frame
    /// BeatClock: lock factor (1 ± 0.05) from the music phase error
    public static void SetLock(float l) { _lock = l; Retune(); }
    /// BeatClock: jump the grid by d beat-seconds (only while nothing on the map moves)
    public static void Shift(float d) { _aT += d; }
    static void Retune()
    {
        float k = BASE_K * _lock * (_warp ? Rate : 1f);
        if (Mathf.Abs(k - _k) < 1e-6f) return;
        _aT = T; _aReal = Time.time; _k = k;   // re-anchor: T is continuous, only its speed changes
    }
    /// whole beats since the clock started / bar (4 beats) / 0..1 phase inside the beat
    public static int Index => Mathf.FloorToInt(T / LEN);
    public static int Bar => Mathf.FloorToInt(T / (LEN * 4f));
    public static float Phase => Mathf.Repeat(T / LEN, 1f);
    /// U68: a map period snapped to whole beats (≥ 2) and a phase to half beats, so every action starts on the grid
    public static float QPeriod(float p) => Mathf.Max(2, Mathf.Round(p / LEN)) * LEN;
    public static float QPhase(float p) => Mathf.Round(p / (LEN * 0.5f)) * LEN * 0.5f;
    /// U68: a turning speed (rad per beat-second) snapped so the next arm reaches the same angle every whole number of beats
    public static float QOmega(float w, int arms)
    {
        arms = Mathf.Max(1, arms); float beats = Mathf.Max(1f, Mathf.Round(2f * Mathf.PI / (arms * Mathf.Abs(w)) / LEN));
        return Mathf.Sign(w) * 2f * Mathf.PI / (arms * beats * LEN);
    }
    /// U68 beat pattern ("x..x...." = fire on beats 1 and 4 of 8; '.' = rest), or a plain period when empty.
    /// Returns the time since the last onset `c` (beat-seconds), the time until the next one `until`, and an onset id.
    public static void Cycle(string pat, float period, float phase, float t, out float c, out float until, out int id)
    {
        if (string.IsNullOrEmpty(pat) || pat.IndexOf('x') < 0)
        {
            float tt = t + phase; id = Mathf.FloorToInt(tt / period); c = tt - id * period; until = period - c; return;
        }
        int n = pat.Length; float b = (t + phase) / LEN;
        int bi = Mathf.FloorToInt(b), loop = Mathf.FloorToInt((float)bi / n), pos = bi - loop * n;
        int back = 0; while (back < n && pat[(pos - back + n) % n] != 'x') back++;
        int fwd = 1; while (fwd <= n && pat[(pos + fwd) % n] != 'x') fwd++;
        c = (b - (bi - back)) * LEN; until = ((bi + fwd) - b) * LEN; id = bi - back;
    }
}

public abstract class MovingHazard : MonoBehaviour
{
    public static readonly List<MovingHazard> All = new List<MovingHazard>();
    protected virtual void OnEnable() { All.Add(this); }
    protected virtual void OnDisable() { All.Remove(this); }
    public abstract bool Danger(Vector2 p, float rad, float horizon);
    public virtual bool Inside(Vector2 p) => false;
    /// M19: would a body of radius `rad` at p be cut exactly `t` real seconds from now? (default: conservative window)
    public virtual bool HitAt(Vector2 p, float rad, float t) => Danger(p, rad, t);
    public static bool AnyHitAt(Vector2 p, float rad, float t)
    {
        for (int i = 0; i < All.Count; i++) if (All[i] != null && All[i].isActiveAndEnabled && All[i].HitAt(p, rad, t)) return true;
        return false;
    }

    /// U72: true when HitAt is an exact "is a blade there at time t" test (saws); false = HitAt is only a coarse window (crushers)
    public virtual bool ExactHit => false;
    public static bool AnyExactHitAt(Vector2 p, float rad, float t)
    {
        for (int i = 0; i < All.Count; i++) { var h = All[i]; if (h != null && h.ExactHit && h.isActiveAndEnabled && h.HitAt(p, rad, t)) return true; }
        return false;
    }
    public static bool AnyCoarseDanger(Vector2 p, float rad, float horizon)
    {
        for (int i = 0; i < All.Count; i++) { var h = All[i]; if (h != null && !h.ExactHit && h.isActiveAndEnabled && h.Danger(p, rad, horizon)) return true; }
        return false;
    }

    public static bool AnyDanger(Vector2 p, float rad, float horizon)
    {
        for (int i = 0; i < All.Count; i++) if (All[i] != null && All[i].isActiveAndEnabled && All[i].Danger(p, rad, horizon)) return true;
        return false;
    }
    public static bool AnyInside(Vector2 p)
    {
        for (int i = 0; i < All.Count; i++) if (All[i] != null && All[i].isActiveAndEnabled && All[i].Inside(p)) return true;
        return false;
    }

    protected static void AddBlade(Transform parent, float size)
    {
        var sr = parent.gameObject.AddComponent<SpriteRenderer>(); sr.sprite = RuntimeLevelBuilder.SawSprite; sr.sortingOrder = 5;
        parent.localScale = new Vector3(size, size, 1f);
        var cc = parent.gameObject.AddComponent<CircleCollider2D>(); cc.isTrigger = true; cc.radius = 0.4f;   // inside the teeth: fair
        parent.gameObject.AddComponent<KillZone>();
    }
}

// ───────────────────────────────── CRUSHER ─────────────────────────────────
public class Crusher : MovingHazard
{
    public Vector2 dir = Vector2.down;        // slam direction
    public float stroke = 4f, thick = 1.6f, period = 2.4f, phase;
    public string pattern = "";               // U68 beat pattern, empty = every `period`
    /// KRIS 12-28 04:3x: steel spikes on the slab face (the wide spiked press that replaced the giant mallet), u long
    public float spike = 0f;
    float D => DEPTH + spike;
    Transform _spikes;
    public const float HOUSING = 0.8f, DEPTH = 0.9f, TELL = Beat.LEN, SLAM = 0.14f, HOLD = 0.5f, RISE = 0.8f;
    Transform _slab, _rodA, _rodB; SpriteRenderer _lamp, _mark; Vector2 _base;
    int _slamCycle = -1; float _wallLogT = -9f;

    public void Init(Vector2 housingCentre)
    {
        transform.position = housingCentre;
        _base = housingCentre + dir * (HOUSING * 0.5f);
        float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        var body = new GameObject("press").transform; body.SetParent(transform, false);
        body.localRotation = Quaternion.Euler(0, 0, ang);
        _rodA = Contraption.Part(body, "rodA", RodSprite, new Vector3(HOUSING * 0.5f, thick * 0.28f, 0), new Vector3(0.01f, 0.22f, 1f), 3).transform;
        _rodB = Contraption.Part(body, "rodB", RodSprite, new Vector3(HOUSING * 0.5f, -thick * 0.28f, 0), new Vector3(0.01f, 0.22f, 1f), 3).transform;
        _slab = Contraption.Part(body, "slab", SlabSprite, new Vector3(HOUSING * 0.5f, 0, 0), new Vector3(DEPTH, thick * 18f / 32f, 1f), 4).transform;
        Contraption.Part(body, "housing", HousingSprite, Vector3.zero, new Vector3(HOUSING, thick + 0.4f, 1f), 5);
        // red hazard marks where the slab lands (glow during the tell)
        _mark = Contraption.Part(body, "mark", MarkSprite, new Vector3(HOUSING * 0.5f + stroke + D - 0.08f, 0, 0), new Vector3(spike > 0f ? 1f : 0.64f, thick, 1f), 2);
        if (spike > 0f)
        {
            _spikes = new GameObject("spikes").transform; _spikes.SetParent(body, false);
            int n = Mathf.Max(2, Mathf.RoundToInt(thick / 0.5f)); float w = thick / n;
            for (int k = 0; k < n; k++)
                Contraption.Part(_spikes, "tooth", SpikeSprite, new Vector3(0f, -thick * 0.5f + w * (k + 0.5f), 0f), new Vector3(spike, w, 1f), 4);
            _spikes.localPosition = new Vector3(HOUSING * 0.5f + DEPTH, 0, 0);
        }
        _lamp = Contraption.Part(transform, "lamp", LampSprite, Vector3.zero, Vector3.one, 6);
    }

    float Cyc(float t) { Beat.Cycle(pattern, period, phase, t, out float c, out _, out _); return c; }
    float Until(float t) { Beat.Cycle(pattern, period, phase, t, out _, out float u, out _); return u; }
    /// slab travel 0..1 at time t
    public float Ext(float t)
    {
        float c = Cyc(t);
        if (c < SLAM) { float k = c / SLAM; return k * k; }   // accelerates into the floor
        if (c < SLAM + HOLD) return 1f;
        if (c < SLAM + HOLD + RISE) { float k = (c - SLAM - HOLD) / RISE; return 1f - k * k * (3f - 2f * k); }
        return 0f;
    }
    bool Deadly(float t) => Cyc(t) < SLAM + HOLD;
    bool Telling(float t) => Until(t) < TELL && Cyc(t) > SLAM + HOLD;

    void Rect(float e, out Vector2 lo, out Vector2 hi)
    {
        Vector2 a = _base + dir * (stroke * e), b = a + dir * D;
        Vector2 side = new Vector2(Mathf.Abs(dir.y), Mathf.Abs(dir.x)) * (thick * 0.5f);
        lo = Vector2.Min(a, b) - side; hi = Vector2.Max(a, b) + side;
    }
    void Column(out Vector2 lo, out Vector2 hi)
    {
        Vector2 a = _base, b = _base + dir * (stroke + D);
        Vector2 side = new Vector2(Mathf.Abs(dir.y), Mathf.Abs(dir.x)) * (thick * 0.5f);
        lo = Vector2.Min(a, b) - side; hi = Vector2.Max(a, b) + side;
    }

    void Update()
    {
        if (_slab == null || !BeatCull.Visible(transform.position, stroke + 2f)) return;   // U74: visuals only on screen
        float t = Beat.T, e = Ext(t);
        bool tell = Telling(t);
        float jit = tell ? Mathf.Sin(t * 90f) * (0.05f + 0.05f * MusicSections.DropK) : 0f;   // U71: harder tell in the drop
        float x = HOUSING * 0.5f + stroke * e + jit;
        _slab.localPosition = new Vector3(x, 0, 0);
        if (_spikes != null) _spikes.localPosition = new Vector3(x + DEPTH, 0, 0);
        _rodA.localScale = new Vector3(Mathf.Max(0.01f, stroke * e + jit), 0.22f, 1f);
        _rodB.localScale = _rodA.localScale;
        _lamp.color = tell ? (Mathf.Repeat(t * (10f + 6f * MusicSections.DropK), 1f) < 0.5f ? new Color(1f, 0.2f, 0.15f) : Color.white) : (e > 0.02f ? new Color(1f, 0.55f, 0.2f) : new Color(0.45f, 0.45f, 0.5f));
        float ma = tell ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 18f)) : (e > 0.5f ? 0.9f : 0.28f);
        _mark.color = new Color(1f, 1f, 1f, ma);
        Beat.Cycle(pattern, period, phase, t, out _, out _, out int cyc);
        if (Cyc(t) < SLAM + 0.1f && Cyc(t) >= SLAM && cyc != _slamCycle)
        {   // the thud
            _slamCycle = cyc;
            var cam = Camera.main;
            if (cam != null && ((Vector2)cam.transform.position - (Vector2)transform.position).sqrMagnitude < 12f * 12f)
            { Sfx.Play("bonk", 0.45f); CameraFollow.Instance?.Shake(0.08f, 0.1f); }
        }
    }

    void FixedUpdate()
    {
        if (_slab == null) return;
        float t = Beat.T;
        if (!Deadly(t)) return;
        bool holding = Cyc(t) >= SLAM + Time.fixedDeltaTime;
        Rect(Ext(t), out var lo, out var hi);
        var col = RacerBody.All;
        for (int i = col.Count - 1; i >= 0; i--)
        {
            var r = col[i];
            if (r == null || GhostFly.IsPhys(r)) continue;
            Vector2 p = r.transform.position;
            const float m = 0.12f;   // a hair of mercy at the edges
            if (p.x + Contraption.HALF_W - m < lo.x || p.x - Contraption.HALF_W + m > hi.x || p.y + Contraption.HALF_H - m < lo.y || p.y - Contraption.HALF_H + m > hi.y) continue;
            var rp = r.GetComponent<RacePlayer>(); if (rp == null || rp.hasFinished) continue;
            // playtest 12-28 P8: once the slab rests on the floor (HOLD) its flat sides are a WALL — only the face kills
            // (whoever was under it died during the stroke); a racer touching the side is pushed back out, not crushed
            if (holding)
            {
                Vector2 L = new Vector2(Mathf.Abs(dir.y), Mathf.Abs(dir.x)), cen = (lo + hi) * 0.5f;
                float sOff = Vector2.Dot(p - cen, L), halfL = thick * 0.5f, bodyL = L.x > 0.5f ? Contraption.HALF_W : Contraption.HALF_H;
                if (Mathf.Abs(sOff) > halfL - bodyL * 0.5f)
                {
                    float sg = Mathf.Sign(sOff);
                    Vector2 np = p + L * ((cen.x * L.x + cen.y * L.y) + sg * (halfL + bodyL + 0.01f) - Vector2.Dot(p, L));
                    var rb = r.Rb; rb.position = np;
                    float vIn = Vector2.Dot(rb.linearVelocity, L) * sg;
                    if (vIn < 0f) rb.linearVelocity -= L * (vIn * sg);
                    if (Vector2.Dot(new Vector2(r.ExtVx, 0f), L) * sg < 0f) r.ExtVx = 0f;
                    if (r.IsHuman && Time.time - _wallLogT > 1f) { _wallLogT = Time.time; Debug.Log($"[Crusher] wall {r.name} at ({p.x:F1},{p.y:F1}) -> {np.x:F1}"); }
                    continue;
                }
            }
            if (r.IsHuman || (Application.absoluteURL ?? "").Contains("botlog=1")) Debug.Log($"[Crusher] {r.name} crushed at ({p.x:F1},{p.y:F1}) act={(r.GetComponent<AIPlayer>() is AIPlayer ai ? ai.Act : "-")} vx={r.Rb.linearVelocity.x:F1}");
            rp.Why = "crusher"; rp.Respawn();
        }
    }

    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        Column(out var lo, out var hi);
        if (p.x + rad < lo.x || p.x - rad > hi.x || p.y + rad < lo.y || p.y - rad > hi.y) return false;
        for (float t = 0f; t <= horizon; t += 0.05f)
        {
            float tt = Beat.Ahead(t);
            if (Telling(tt) || Deadly(tt)) return true;
            // rising but still low enough to be in the way
            if (Ext(tt) > 0.25f) { Rect(Ext(tt), out var l2, out var h2); if (!(p.x + rad < l2.x || p.x - rad > h2.x || p.y + rad < l2.y || p.y - rad > h2.y)) return true; }
        }
        return false;
    }

    /// U72: exact — is the slab (anywhere below its housing, telegraph shake included) over p at time t?
    public override bool ExactHit => true;
    public override bool HitAt(Vector2 p, float rad, float t)
    {
        Column(out var lo, out var hi);
        if (p.x + rad < lo.x || p.x - rad > hi.x || p.y + rad < lo.y || p.y - rad > hi.y) return false;
        float tt = Beat.Ahead(t), e = Ext(tt);
        if (Deadly(tt)) e = Mathf.Max(e, 0.6f);         // slamming / holding: the whole lower column counts
        if (e < 0.08f) return false;
        // the column from the housing down to the slab's face
        Vector2 a = _base, b = _base + dir * (stroke * e + D);
        Vector2 side = new Vector2(Mathf.Abs(dir.y), Mathf.Abs(dir.x)) * (thick * 0.5f);
        lo = Vector2.Min(a, b) - side; hi = Vector2.Max(a, b) + side;
        return !(p.x + rad < lo.x || p.x - rad > hi.x || p.y + rad < lo.y || p.y - rad > hi.y);
    }

    public override bool Inside(Vector2 p)
    {
        Column(out var lo, out var hi);
        return p.x > lo.x - 0.2f && p.x < hi.x + 0.2f && p.y > lo.y - 0.2f && p.y < hi.y + 0.2f;
    }

    static Sprite _slabS, _rodS, _houseS, _lampS, _markS, _spikeS;
    // one steel tooth pointing +x (pivot at its base): dark outline, light edge, blood-red tip
    static Sprite SpikeSprite => _spikeS ??= Contraption.Tex(10, 10, (x, y) =>
    {
        float half = 4.5f * (1f - x / 10f), dy = Mathf.Abs(y - 4.5f);
        if (dy > half + 0.5f) return new Color(0, 0, 0, 0);
        if (dy > half - 0.6f) return new Color(0.12f, 0.1f, 0.14f);
        if (x >= 7) return new Color(0.85f, 0.2f, 0.18f);
        return y > 4.5f ? new Color(0.9f, 0.92f, 0.96f) : new Color(0.6f, 0.63f, 0.7f);
    }, new Vector2(0f, 0.5f), 10);
    // slab: stone block, pivot at its back; face (+x) = gold teeth row, lacquer warning chevrons on the sides
    static Sprite SlabSprite => _slabS ??= Contraption.Tex(18, 32, (x, y) =>
    {
        if (x >= 15) return (y % 4 < 2) ? Contraption.Gold : new Color(0.75f, 0.55f, 0.2f);
        if (x == 0 || y == 0 || y == 31) return Contraption.StoneDark;
        if (y < 4 || y > 27) return (((x + y) / 3) % 2 == 0) ? Contraption.Lacquer : new Color(0.1f, 0.08f, 0.1f);
        return (x % 6 == 0 || y % 9 == 0) ? Contraption.StoneDark : Contraption.Stone;
    }, new Vector2(0f, 0.5f), 18);
    static Sprite RodSprite => _rodS ??= Contraption.Tex(8, 8, (x, y) =>
        y == 0 || y == 7 ? Contraption.StoneDark : ((x / 2) % 2 == 0 ? new Color(0.55f, 0.55f, 0.6f) : new Color(0.75f, 0.75f, 0.8f)), new Vector2(0f, 0.5f), 8);
    static Sprite HousingSprite => _houseS ??= Contraption.Tex(16, 16, (x, y) =>
    {
        if (x == 0 || y == 0 || x == 15 || y == 15) return Contraption.StoneDark;
        if ((x == 3 || x == 12) && (y == 3 || y == 12)) return Contraption.Gold;
        return y % 5 == 0 ? Contraption.StoneDark : new Color(0.24f, 0.2f, 0.26f);
    }, new Vector2(0.5f, 0.5f), 16);
    static Sprite LampSprite => _lampS ??= Contraption.Tex(6, 6, (x, y) =>
    {
        float dx = x - 2.5f, dy = y - 2.5f; return dx * dx + dy * dy < 7.5f ? Color.white : Contraption.C;
    }, new Vector2(0.5f, 0.5f), 20);
    static Sprite MarkSprite => _markS ??= Contraption.Tex(4, 16, (x, y) =>
        (y / 2) % 2 == 0 ? new Color(1f, 0.2f, 0.15f) : new Color(1f, 0.85f, 0.3f), new Vector2(0f, 0.5f), 16);
}

// ───────────────────────────────── SAW ARM ─────────────────────────────────
public class SawArm : MovingHazard
{
    public float radius = 2.4f, omega = 1.6f, blade = 1.3f;
    public int blades = 2;
    Transform _rotor; readonly List<Transform> _blades = new List<Transform>(); Vector2 _c;

    public void Init()
    {
        _c = transform.position;
        var rb = gameObject.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.useFullKinematicContacts = false;
        _rotor = new GameObject("rotor").transform; _rotor.SetParent(transform, false);
        for (int i = 0; i < blades; i++)
        {
            var arm = new GameObject("arm").transform; arm.SetParent(_rotor, false);
            arm.localRotation = Quaternion.Euler(0, 0, 360f / blades * i);
            Contraption.Part(arm, "chain", ChainSprite, Vector3.zero, new Vector3(radius, 1f, 1f), 3);
            var b = new GameObject("blade").transform; b.SetParent(arm, false); b.localPosition = new Vector3(radius, 0, 0);
            AddBlade(b, blade); _blades.Add(b);
        }
        Contraption.Part(transform, "hub", HubSprite, new Vector3(0, 0, -0.01f), Vector3.one, 6);
    }

    float AngleAt(float t) => MusicSections.Spin(t) * omega * Mathf.Rad2Deg;   // U71: 1.5× in the drop
    Vector2 BladeAt(int i, float t)
    {
        float a = (AngleAt(t) + 360f / blades * i) * Mathf.Deg2Rad;
        return _c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
    }

    void Update()
    {
        if (_rotor == null) return;
        _rotor.localRotation = Quaternion.Euler(0, 0, AngleAt(Beat.T));   // blades carry the kill colliders → always placed
        if (!BeatCull.Visible(_c, radius + blade)) return;                 // U74: cosmetic blade spin only on screen
        float spin = -720f * Time.deltaTime; var sc = Vector3.one * (blade * BeatClock.Punch);   // T57: blades pump on the downbeat
        for (int i = 0; i < _blades.Count; i++) { _blades[i].Rotate(0, 0, spin); _blades[i].localScale = sc; }
    }

    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        float reach = blade * 0.5f + rad;
        if ((p - _c).sqrMagnitude > (radius + reach) * (radius + reach)) return false;
        for (float t = 0f; t <= horizon; t += 0.05f)
            for (int i = 0; i < blades; i++) if ((BladeAt(i, Beat.Ahead(t)) - p).sqrMagnitude < reach * reach) return true;
        return false;
    }

    public override bool ExactHit => true;
    public override bool HitAt(Vector2 p, float rad, float t)
    {
        float reach = blade * 0.5f + rad;
        if ((p - _c).sqrMagnitude > (radius + reach) * (radius + reach)) return false;   // outside the whole sweep (cheap reject)
        for (int i = 0; i < blades; i++) if ((BladeAt(i, Beat.Ahead(t)) - p).sqrMagnitude < reach * reach) return true;
        return false;
    }

    static Sprite _chainS, _hubS;
    static Sprite ChainSprite => _chainS ??= Contraption.Tex(16, 6, (x, y) =>
        y < 1 || y > 4 ? Contraption.C : ((x / 2) % 2 == 0 ? (y == 1 || y == 4 ? Contraption.StoneDark : new Color(0.6f, 0.6f, 0.66f)) : (y == 2 || y == 3 ? Contraption.StoneDark : Contraption.C)),
        new Vector2(0f, 0.5f), 16);   // 1 u long chain, scaled to the radius
    static Sprite HubSprite => _hubS ??= Contraption.Tex(14, 14, (x, y) =>
    {
        float dx = x - 6.5f, dy = y - 6.5f, d = dx * dx + dy * dy;
        return d < 6f ? Contraption.Gold : d < 30f ? Contraption.LacquerDark : d < 44f ? Contraption.StoneDark : Contraption.C;
    }, new Vector2(0.5f, 0.5f), 18);
}

// ───────────────────────────────── SAW RAIL ─────────────────────────────────
public class SawRail : MovingHazard
{
    public Vector2 a, b;                       // rail ends (world)
    public float period = 2.4f, phase, blade = 1.3f;
    public int steps;                          // U70: > 0 = steps one tile per beat instead of gliding
    Transform _saw;
    float Slot(int bi) { int n = steps, cyc = 2 * n, p = ((bi % cyc) + cyc) % cyc; return p <= n ? p : cyc - p; }

    public void Init()
    {
        transform.position = (a + b) * 0.5f;
        Vector2 d = b - a; float len = d.magnitude;
        var rail = Contraption.Part(transform, "rail", RailSprite, Vector3.zero, new Vector3(len + 0.6f, 1f, 1f), 2).transform;
        rail.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        foreach (var end in new[] { a, b }) Contraption.Part(transform, "cap", CapSprite, (Vector3)(end - (Vector2)transform.position), Vector3.one, 3);
        for (int i = 1; i < steps; i++)   // U70: a stud at every stop
            Contraption.Part(transform, "stop", CapSprite, (Vector3)(Vector2.Lerp(a, b, i / (float)steps) - (Vector2)transform.position), Vector3.one * 0.55f, 3);
        _saw = new GameObject("saw").transform; _saw.SetParent(transform, false);
        var rb = _saw.gameObject.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic;
        AddBlade(_saw, blade);
    }

    /// 0..1 along the rail at t: travel half the period, eased, then back
    float U(float t)
    {
        if (steps > 0)
        {   // U70: one tile per beat, snappy ease on the beat, then it holds (ping-pong over `steps` tiles)
            float bb = (t + phase) / Beat.LEN; int bi = Mathf.FloorToInt(bb); float f = bb - bi;
            float kk = f < 0.25f ? f / 0.25f : 1f; kk = kk * kk * (3f - 2f * kk);
            return Mathf.Lerp(Slot(bi - 1), Slot(bi), kk) / steps;
        }
        float c = Mathf.Repeat(t + phase, period) / period;
        float k = c < 0.5f ? c * 2f : 2f - c * 2f;
        return k * k * (3f - 2f * k);
    }
    Vector2 At(float t) => Vector2.Lerp(a, b, U(t));

    void Update()
    {
        if (_saw == null) return;
        _saw.position = At(Beat.T);                                        // kill collider → always placed
        if (BeatCull.Visible(_saw.position, blade)) { _saw.Rotate(0, 0, -720f * Time.deltaTime); _saw.localScale = Vector3.one * (blade * BeatClock.Punch); }   // U74: spin only on screen; T57 downbeat pump
    }

    public override bool Danger(Vector2 p, float rad, float horizon)
    {
        float reach = blade * 0.5f + rad;
        Vector2 lo = Vector2.Min(a, b) - Vector2.one * reach, hi = Vector2.Max(a, b) + Vector2.one * reach;
        if (p.x < lo.x || p.x > hi.x || p.y < lo.y || p.y > hi.y) return false;
        for (float t = 0f; t <= horizon; t += 0.05f) if ((At(Beat.Ahead(t)) - p).sqrMagnitude < reach * reach) return true;
        return false;
    }

    public override bool ExactHit => true;
    public override bool HitAt(Vector2 p, float rad, float t)
    {
        float reach = blade * 0.5f + rad;
        return (At(Beat.Ahead(t)) - p).sqrMagnitude < reach * reach;
    }

    static Sprite _railS, _capS;
    static Sprite RailSprite => _railS ??= Contraption.Tex(16, 6, (x, y) =>
        y < 1 || y > 4 ? Contraption.C : (y == 1 || y == 4 ? Contraption.StoneDark : (x % 8 == 0 ? Contraption.Gold : new Color(0.32f, 0.3f, 0.36f))),
        new Vector2(0.5f, 0.5f), 16);
    static Sprite CapSprite => _capS ??= Contraption.Tex(8, 8, (x, y) =>
    {
        float dx = x - 3.5f, dy = y - 3.5f, d = dx * dx + dy * dy;
        return d < 4f ? Contraption.Gold : d < 13f ? Contraption.LacquerDark : Contraption.C;
    }, new Vector2(0.5f, 0.5f), 16);
}

/// U74: one camera-rect test per frame for beat objects — off-screen ones skip their cosmetic transform work (their phase is
/// a pure function of Beat.T, so nothing is lost; hit tests never read the sprites except saw blades, which keep moving).
public static class BeatCull
{
    static int _frame = -1; static Vector2 _lo, _hi; static bool _ok;
    public static bool Visible(Vector2 c, float rad)
    {
        if (_frame != Time.frameCount)
        {
            _frame = Time.frameCount; var cam = Camera.main; _ok = cam != null && cam.orthographic;
            if (_ok)
            {
                float h = cam.orthographicSize + 2f, w = cam.orthographicSize * cam.aspect + 2f; Vector2 p = cam.transform.position;
                _lo = new Vector2(p.x - w, p.y - h); _hi = new Vector2(p.x + w, p.y + h);
            }
        }
        if (!_ok) return true;
        return c.x + rad >= _lo.x && c.x - rad <= _hi.x && c.y + rad >= _lo.y && c.y - rad <= _hi.y;
    }
}
