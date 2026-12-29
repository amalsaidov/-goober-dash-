using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// CONTENT-v2 trial E «Двор-перевёртыш» (Docs/handmaps/cv2_trial_e.py):
///   GravFlip (BlockType 36): block = x0..x1 over an abyss, y0 = floor top, y1 = the ceiling's underside. A blue arrow pad on
///             the floor at x0 flips your gravity: you fall UP and run on the ceiling slabs; a hole in the ceiling = jump
///             «down» (away from the ceiling) across it, or you fall into the sky (= back to the checkpoint). The pad under
///             the ceiling at x1 flips you back down onto the floor.
///   CrownPedestal (BlockType 35): a crown waits on a pedestal. Whoever holds a crown collects seconds; a dash into the
///             holder steals it. The round is a timer, not a finish: the top half by crown seconds goes through
///             (ties by how far you got). One crown per 8 racers (32 → 4 crowns on the first 4 pedestals).
public class GravFlip : MonoBehaviour
{
    public float x0, x1, floorY, ceilY;
    /// T55: +1 = up-pad at x0, run → on the ceiling, down-pad at x1; -1 = mirrored (up-pad at x1, run ←, down-pad at x0)
    public int dir = 1;
    float UpX => dir > 0 ? x0 : x1 - PAD;      // left edge of the up-pad
    float DownX => dir > 0 ? x1 - PAD : x0;    // left edge of the down-pad
    public static int DirOf(Rigidbody2D rb)
    {
        if (rb == null) return 1;
        for (int i = 0; i < All.Count; i++) if (All[i] != null && All[i]._flip.ContainsKey(rb)) return All[i].dir;
        return 1;
    }
    public static readonly List<GravFlip> All = new List<GravFlip>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    const float PAD = 2.6f, JUMP = 13.5f;
    class Flip { public float g0; public int jumps; public float holeT = -9f; }
    readonly Dictionary<Rigidbody2D, Flip> _flip = new Dictionary<Rigidbody2D, Flip>();
    readonly Dictionary<Rigidbody2D, float> _noFlip = new Dictionary<Rigidbody2D, float>();
    readonly List<Rigidbody2D> _tmp = new List<Rigidbody2D>();
    readonly List<(Transform t, SpriteRenderer sr, float k)> _streaks = new List<(Transform, SpriteRenderer, float)>();
    SpriteRenderer _padGlowA, _padGlowB;

    public static bool IsFlipped(Rigidbody2D rb)
    {
        if (rb == null) return false;
        for (int i = 0; i < All.Count; i++) if (All[i] != null && All[i]._flip.ContainsKey(rb)) return true;
        return false;
    }
    /// standing on the ceiling (feet up) — CharacterRunner shows the run, not the fall
    public static bool OnCeiling(Rigidbody2D rb)
    {
        if (rb == null) return false;
        for (int i = 0; i < All.Count; i++) if (All[i] != null && All[i]._flip.ContainsKey(rb)) return Touching(rb);
        return false;
    }
    static bool Touching(Rigidbody2D rb)
    {
        var hit = Physics2D.OverlapBox(rb.position + Vector2.up * 0.8f, new Vector2(0.8f, 0.3f), 0f, LayerMask.GetMask("Ground"));
        return hit != null && !hit.isTrigger;
    }
    /// a jump press while flipped: off the ceiling «down» (+ one air jump)
    public static void Jump(Rigidbody2D rb)
    {
        for (int i = 0; i < All.Count; i++)
        {
            var g = All[i]; if (g == null || !g._flip.TryGetValue(rb, out var f)) continue;
            bool onC = Touching(rb);
            if (onC) f.jumps = 2;
            if (f.jumps <= 0) return;
            f.jumps--;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, onC ? -JUMP : -JUMP * 0.85f);
            bool human = rb.TryGetComponent<RacePlayer>(out var rp) && rp.isHuman;
            if (human) Sfx.Play(onC ? "jump" : "djump", 0.45f);
            return;
        }
    }
    /// a respawn (fell into the sky / spikes) ends the flip
    public static void Clear(Rigidbody2D rb)
    {
        foreach (var g in All) if (g != null && g._flip.TryGetValue(rb, out var f)) g.End(rb, f, false);
    }

    void Start()
    {
        // pads: up-pad on the floor at x0, down-pad under the ceiling at x1
        _padGlowA = Pad(UpX + PAD * 0.5f, floorY, true);
        _padGlowB = Pad(DownX + PAD * 0.5f, ceilY, false);
        for (int i = 0; i < 7; i++)
        {
            var sr = Contraption.Part(transform, "streak", StreakSprite, new Vector3(UpX + 0.35f + i * 0.33f, floorY, 0.2f), new Vector3(1f, 1f, 1f), 0);
            _streaks.Add((sr.transform, sr, i / 7f));
        }
    }

    SpriteRenderer Pad(float cx, float y, bool up)
    {
        var plate = Contraption.Part(transform, up ? "padUp" : "padDown", PlateSprite, new Vector3(cx, up ? y + 0.08f : y - 0.08f, 0.1f), new Vector3(PAD, up ? 1f : -1f, 1f), 2);
        for (int k = 0; k < 3; k++)
        {
            var a = Contraption.Part(transform, "arrow", ArrowSprite, new Vector3(cx, up ? y + 0.9f + k * 0.85f : y - 0.9f - k * 0.85f, 0.1f), new Vector3(1f, up ? 1f : -1f, 1f), 1);
            a.color = new Color(1f, 1f, 1f, 0.85f - k * 0.25f);
        }
        var g = Contraption.Part(transform, "padGlow", PowerUp.GlowSprite(), new Vector3(cx, up ? y + 1.2f : y - 1.2f, 0.2f), new Vector3(4.2f, 4.2f, 1f), -1);
        g.color = new Color(0.45f, 0.9f, 1f, 0.3f);
        return g;
    }

    void Update()
    {
        float a = Opts.ReduceMotion ? 0.3f : 0.24f + 0.1f * Mathf.Sin(Time.time * 4f);
        if (_padGlowA != null) _padGlowA.color = new Color(0.45f, 0.9f, 1f, a);
        if (_padGlowB != null) _padGlowB.color = new Color(0.45f, 0.9f, 1f, a);
        var cam = Camera.main;
        bool vis = cam == null || Mathf.Abs(cam.transform.position.x - UpX) < 25f;
        float h = ceilY - floorY;
        foreach (var s in _streaks)
        {
            if (s.t == null) continue;
            s.sr.enabled = vis && !Opts.ReduceMotion;
            if (!s.sr.enabled) continue;
            float k = Mathf.Repeat(Time.time * 0.55f + s.k * 1.7f, 1f);
            s.t.position = new Vector3(s.t.position.x, floorY + 0.3f + k * (h - 0.6f), 0.2f);
            s.sr.color = new Color(0.55f, 0.92f, 1f, 0.55f * Mathf.Sin(k * Mathf.PI));
        }
    }

    void FixedUpdate()
    {
        float now = Time.time;
        foreach (var r in RacerBody.All)
        {
            if (r == null) continue;
            var rb = r.Rb; if (rb == null || _flip.ContainsKey(rb) || rb.bodyType != RigidbodyType2D.Dynamic) continue;
            Vector2 p = rb.position;
            float ux = UpX;
            if (p.x < ux - (dir > 0 ? 0f : 0.3f) || p.x > ux + PAD + (dir > 0 ? 0.3f : 0f) || p.y < floorY - 0.2f || p.y > floorY + 3.5f) continue;
            if (_noFlip.TryGetValue(rb, out var nf) && now < nf) continue;
            Begin(r, rb);
        }
        _tmp.Clear(); _tmp.AddRange(_flip.Keys);
        foreach (var rb in _tmp)
        {
            var f = _flip[rb];
            if (rb == null || !rb.gameObject.activeInHierarchy) { _flip.Remove(rb); continue; }
            Vector2 p = rb.position;
            // the down-pad (or left the zone sideways) → gravity back
            if (dir > 0 ? (p.x > x1 - PAD || p.x < x0 - 6f) : (p.x < x0 + PAD || p.x > x1 + 6f)) { End(rb, f, true); continue; }
            if (p.y > ceilY + 6f) { End(rb, f, false); continue; }   // c54 bounds audit E-3: flew out above the ceiling (gap / chimney) → normal gravity, never 'falls into the sky'
            bool onC = Touching(rb);
            if (onC) f.jumps = 2;
            var rp = rb.GetComponent<RacePlayer>();
            if (rp != null && !rp.isHuman) BotFlip(rb, f, p, onC);
        }
    }

    void Begin(RacerBody r, Rigidbody2D rb)
    {
        var f = new Flip { g0 = rb.gravityScale > 0f ? rb.gravityScale : 3.6f, jumps = 1 };
        rb.gravityScale = -f.g0;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Max(rb.linearVelocity.y, 4f));
        _flip[rb] = f;
        if (r.IsHuman)
        {
            Sfx.Play("bounce", 0.8f); CameraFollow.Instance?.Shake(0.06f, 0.1f); Haptics.Buzz(1);
            bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
            UIManager.Instance?.ShowMessage(ru ? "ПЕРЕВЁРТЫШ! БЕГИ ПО ПОТОЛКУ\nДЫРА — ПРЫЖОК «ВНИЗ»" : "GRAVITY FLIP! RUN ON THE CEILING\nHOLE — JUMP «DOWN»", new Color(0.55f, 0.92f, 1f), true);
        }
    }

    void End(Rigidbody2D rb, Flip f, bool pad)
    {
        _flip.Remove(rb);
        _noFlip[rb] = Time.time + 1.2f;
        if (rb == null) return;
        rb.gravityScale = f != null ? f.g0 : 3.6f;
        if (pad) rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Min(rb.linearVelocity.y, -1f));
        if (pad && rb.TryGetComponent<RacePlayer>(out var rp) && rp.isHuman) Sfx.Play("bounce", 0.6f);
    }


    /// bots: on the ceiling, a hole just ahead → jump «down» across it (each with a little timing noise)
    void BotFlip(Rigidbody2D rb, Flip f, Vector2 p, bool onC)
    {
        if (!onC || Time.time - f.holeT < 0.5f) return;
        float look = 0.9f + (rb.GetInstanceID() & 7) * 0.06f;
        var m = LayerMask.GetMask("Ground");
        var c = Physics2D.OverlapPoint(new Vector2(p.x + look * dir, ceilY + 0.3f), m);
        if (c != null && !c.isTrigger) return;
        if (dir > 0 ? p.x + look > x1 - PAD : p.x - look < x0 + PAD) return;   // past the last slab: the down-pad catches you
        f.holeT = Time.time;
        Jump(rb);
    }

    void OnDestroy()
    {
        foreach (var kv in _flip) if (kv.Key != null) kv.Key.gravityScale = kv.Value.g0;
        _flip.Clear();
    }

    static Sprite _plate, _arrow, _streak;
    static Sprite PlateSprite => _plate ??= Contraption.Tex(16, 3, (x, y) =>
        y == 0 ? new Color(0.08f, 0.18f, 0.28f) : (y == 2 ? new Color(0.75f, 0.97f, 1f) : new Color(0.35f, 0.82f, 1f)), new Vector2(0.5f, 0f), 16);
    static Sprite ArrowSprite => _arrow ??= Contraption.Tex(9, 7, (x, y) =>
    {
        float dx = Mathf.Abs(x - 4f);
        if (y > 6 - dx * 1.5f || dx > 4f) return Contraption.C;
        return y < 2 ? new Color(0.3f, 0.75f, 1f, 0.9f) : new Color(0.62f, 0.94f, 1f, 0.95f);
    }, new Vector2(0.5f, 0.5f), 10);
    static Sprite StreakSprite => _streak ??= Contraption.Tex(1, 6, (x, y) => Color.white, new Vector2(0.5f, 0.5f), 10);
}

/// a crown waits here (BlockType 35); TrialCrown runs the hold-the-crown rules for the whole map
public class CrownPedestal : MonoBehaviour
{
    public static readonly List<CrownPedestal> All = new List<CrownPedestal>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }
    public int order;
    public Vector2 top;
    public void Init()
    {
        var p = Contraption.Part(transform, "pedestal", PedSprite, new Vector3(top.x, top.y, 0.15f), Vector3.one, 1);
        p.transform.position = new Vector3(top.x, top.y, 0.15f);
        if (TrialCrown.Inst == null) { var go = new GameObject("TrialCrown"); go.transform.SetParent(transform.parent, false); go.AddComponent<TrialCrown>(); }
    }
    static Sprite _ped;
    static Sprite PedSprite => _ped ??= Contraption.Tex(10, 9, (x, y) =>
    {
        if (y >= 7) return x == 0 || x == 9 ? new Color(0.25f, 0.18f, 0.12f) : Contraption.Gold;      // gold rim
        if (x < 2 || x > 7) return Contraption.C;
        return x == 2 || x == 7 ? Contraption.StoneDark : Contraption.Stone;
    }, new Vector2(0.5f, 0f), 10);
}

public class TrialCrown : MonoBehaviour
{
    public static TrialCrown Inst;
    /// a crown map is loaded and its round runs (RaceManager: no finish, rank by crown seconds)
    public static bool Active => Inst != null && Inst.isActiveAndEnabled;
    public const float ROUND_TIME = 80f;
    /// after a crown changes hands it can't be stolen again for a moment (32 racers in one pile passed it every 0.8 s)
    public const float STEAL_GUARD = 2.2f;

    class Crown { public bool held; public float spanA, spanB, spanAt = -9f, progX, progT; public Transform t; public SpriteRenderer sr, glow; public RacePlayer holder; public Vector2 free; public float changedT = -9f; public RacePlayer lastHolder; public float lastHolderUntil; }
    readonly List<Crown> _crowns = new List<Crown>();
    readonly Dictionary<RacePlayer, float> _hold = new Dictionary<RacePlayer, float>();
    bool _racing, _started; float _hudAt;
    bool _ended => _started && !_racing;
    RectTransform _panel; Text _txt;

    void Awake() { Inst = this; RacePlayer.Respawned += OnRespawn; }
    void OnDestroy() { if (Inst == this) Inst = null; RacePlayer.Respawned -= OnRespawn; if (_panel != null) Destroy(_panel.gameObject); }

    public static float Score(RacePlayer p) => Inst != null && p != null && Inst._hold.TryGetValue(p, out var s) ? s : 0f;
    public static bool Holds(RacePlayer p)
    {
        if (Inst == null || p == null) return false;
        foreach (var c in Inst._crowns) if (c.holder == p) return true;
        return false;
    }
    /// 1-based place by crown seconds (ties: the one who got further wins — RaceManager sorts the same way at the end)
    public static int Rank(RacePlayer p, IReadOnlyList<RacePlayer> field)
    {
        float s = Score(p); int r = 1;
        // review2 #105: ties put the human behind (the board lists him after equal scores too) — no green «3 / 8» at 0 s
        foreach (var q in field) if (q != null && q != p && (Score(q) > s + 0.001f || (p.isHuman && Score(q) > s - 0.001f))) r++;
        return r;
    }

    float _goT, _yardChk; bool _yardLogged;
    void BeginRound() { Spawn(true); _goT = Time.time; _yardLogged = false; }

    /// the crowns wait on their pedestals already during GET READY; at GO the count is fixed by the field
    void Spawn(bool atGo)
    {
        foreach (var c in _crowns) if (c.t != null) Destroy(c.t.gameObject);
        _crowns.Clear(); _hold.Clear();
        var rm = RaceManager.Instance;
        int field = rm != null ? rm.GetActivePlayers().Count : 8;
        if (!atGo && field <= 0) return;
        int n = Mathf.Clamp(Mathf.CeilToInt(field / 8f), 1, 4);
        var peds = new List<CrownPedestal>(CrownPedestal.All);
        peds.Sort((a, b) => a.order.CompareTo(b.order));
        for (int i = 0; i < n && i < peds.Count; i++)
        {
            var c = new Crown { free = peds[i].top + new Vector2(0f, 1.0f) };
            var go = new GameObject("crown"); go.transform.SetParent(transform, false);
            c.t = go.transform; c.t.position = c.free;
            c.sr = go.AddComponent<SpriteRenderer>(); c.sr.sprite = CrownSprite; c.sr.sortingOrder = 30;
            c.glow = Contraption.Part(go.transform, "glow", PowerUp.GlowSprite(), Vector3.zero, new Vector3(2.4f, 2.4f, 1f), 29);
            c.glow.color = new Color(1f, 0.85f, 0.3f, 0.35f);
            _crowns.Add(c);
        }
        // the finish only steers the bots to the inner courtyard — no checker pole on a crown map
        foreach (var fl in FindObjectsByType<FinishLine>(FindObjectsSortMode.None)) { var fsr = fl.GetComponent<SpriteRenderer>(); if (fsr != null) fsr.enabled = false; }
        if (atGo) Debug.Log($"[Crown] round start: {field} racers, {_crowns.Count} crowns");
    }

    void FixedUpdate()
    {
        var rm = RaceManager.Instance; if (rm == null) return;
        if (rm.IsRacing && !_racing) BeginRound();
        _racing = rm.IsRacing;
        if (!_racing)
        {
            if (_crowns.Count == 0 && !_ended && rm.GetActivePlayers().Count > 0) Spawn(false);
            if (_crowns.Count > 0 && !_ended) { bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian; UIManager.Instance?.SetQualText(ru ? "КОРОНА · РЫВОК / УДАР = ОТОБРАТЬ" : "CROWN · DASH / HIT = STEAL"); }
            return;
        }
        _started = true;
        float now = Time.time, dt = Time.fixedDeltaTime;
        var field = rm.GetActivePlayers();
        if (!_yardLogged && now >= _yardChk)
        {
            _yardChk = now + 0.5f; int inY = 0;
            foreach (var p in field) if (p != null && p.isActiveAndEnabled && InYard(p)) inY++;
            if (inY > 0) { _yardLogged = true; Debug.Log($"[Crown] first racer in the courtyard {now - _goT:F1} s after GO"); }
        }
        foreach (var c in _crowns)
        {
            if (c.holder != null && (!c.holder.isActiveAndEnabled || !In(field, c.holder))) Drop(c, c.holder.transform.position);
            if (c.holder == null)
            {
                // free: first one to touch it takes it
                foreach (var p in field)
                {
                    if (p == null || !p.isActiveAndEnabled || Holds(p)) continue;
                    if (p == c.lastHolder && now < c.lastHolderUntil) continue;
                    Vector2 d = (Vector2)p.transform.position - c.free;
                    if (Mathf.Abs(d.x) < 0.9f && Mathf.Abs(d.y) < 1.4f) { Give(c, p, null); break; }
                }
                continue;
            }
            _hold[c.holder] = Score(c.holder) + dt;
            // no camping behind the field: a crown not carried forward for 10 s (outside the inner courtyard) flies there
            float hx = c.holder.transform.position.x, hpg = Prog(c.holder);
            if (hpg > c.progX + 3f) { c.progX = hpg; c.progT = now; }
            if (now - c.progT > 10f && !InYard(c.holder))
            {
                var camper = c.holder; Drop(c, CourtyardSpot(c)); c.lastHolderUntil = now + 4f;
                if (camper.isHuman) { bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian; UIManager.Instance?.ShowMessage(ru ? "КОРОНА УЛЕТЕЛА ВО ДВОР — НЕСИ ЕЁ ВПЕРЁД!" : "THE CROWN FLEW AHEAD — CARRY IT FORWARD!", new Color(1f, 0.6f, 0.35f), true); }
                Debug.Log($"[Crown] {PlayerNameTag.NameOf(camper.transform)} camped at x={hx:F0} -> crown to the courtyard");
                continue;
            }
            if (now - c.changedT < STEAL_GUARD) continue;
            // a dash into the holder steals it (bots don't collide with each other → a proximity test, not physics)
            Vector2 hp = c.holder.transform.position;
            foreach (var p in field)
            {
                if (p == null || p == c.holder || !p.isActiveAndEnabled || Holds(p)) continue;
                var body = p.GetComponent<RacerBody>(); if (body == null || !body.Dashing) continue;
                Vector2 d = (Vector2)p.transform.position - hp;
                if (Mathf.Abs(d.x) < 1.25f && Mathf.Abs(d.y) < 1.0f) { Give(c, p, c.holder); break; }
            }
        }
    }

    static bool In(IReadOnlyList<RacePlayer> l, RacePlayer p) { for (int i = 0; i < l.Count; i++) if (l[i] == p) return true; return false; }

    void LateUpdate()
    {
        float now = Time.time;
        foreach (var c in _crowns)
        {
            if (c.t == null) continue;
            Vector3 at; bool flip = false;
            if (c.holder != null)
            {
                var rb = c.holder.GetComponent<Rigidbody2D>(); flip = GravFlip.IsFlipped(rb);
                at = c.holder.transform.position + new Vector3(0f, flip ? -1.75f : 1.75f, 0f);
                at.y += Opts.ReduceMotion ? 0f : Mathf.Sin(now * 5f) * 0.06f;
            }
            else at = (Vector3)c.free + new Vector3(0f, Opts.ReduceMotion ? 0f : Mathf.Sin(now * 2.5f) * 0.15f, 0f);
            c.t.position = new Vector3(at.x, at.y, -0.1f);
            c.t.localScale = new Vector3(1f, flip ? -1f : 1f, 1f);
            c.glow.enabled = c.holder == null || c.holder.isHuman;
        }
        if (_racing && Time.unscaledTime >= _hudAt) { _hudAt = Time.unscaledTime + 0.2f; Hud(); }
        if (!_racing && _panel != null) _panel.gameObject.SetActive(false);
    }

    /// T55: «carried forward» = along the route (the folded map runs ← too): NavGraph remaining time × run speed, else x
    static float Prog(RacePlayer p)
    {
        var g = NavGraph.Current; Vector2 pos = p.transform.position;
        if (g == null) return pos.x;
        float r = g.Remaining(pos + Vector2.down * 0.5f);
        return r == float.MaxValue ? pos.x : -r * g.runSpeed;
    }
    bool InYard(RacePlayer p)
    {
        var g = NavGraph.Current; Vector2 pos = p.transform.position;
        if (g == null) return pos.x >= YardX;
        // anywhere over the courtyard floor (the finish's surface), standing or jumping. Not «route time left < x»: a racer on
        // the ceiling has no surface under the feet and Nearest() picked the flip landing next to the courtyard drop
        foreach (var su in g.surfaces)
            if (su.goal && pos.x >= su.x0 - 0.5f && pos.x <= su.x1 + 0.5f && pos.y >= su.y - 0.5f && pos.y <= su.y + 7f) return true;
        return false;
    }
    /// the inner courtyard starts 20 u before the (hidden) finish that steers the bots
    float YardX { get { if (_yardX == null) { var f = FindAnyObjectByType<FinishLine>(); _yardX = f != null ? f.transform.position.x - 20f : float.MaxValue; } return _yardX.Value; } }
    float? _yardX;
    Vector2 CourtyardSpot(Crown c)
    {
        CrownPedestal best = null;
        foreach (var p in CrownPedestal.All) if (p != null && (best == null || p.top.x > best.top.x)) best = p;
        return best != null ? best.top + new Vector2(-2f * _crowns.IndexOf(c), 0.4f) : (Vector2)c.t.position;
    }

    void Give(Crown c, RacePlayer to, RacePlayer from)
    {
        c.holder = to; c.changedT = Time.time;
        // T55: the camping clock belongs to the CROWN, not the holder: a crown juggled in one spot for 10 s (31 bots stealing it
        // back and forth at a dead end all round) flies on to the courtyard too
        if (!c.held) { c.held = true; c.progX = Prog(to); c.progT = Time.time; }
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        if (from != null)
        {
            var fb = from.GetComponent<RacerBody>(); var tb = to.GetComponent<RacerBody>();
            if (fb != null) Contraption.Fling(fb, Mathf.Sign(from.transform.position.x - to.transform.position.x) * 8f, 6f, true);
            c.lastHolder = from; c.lastHolderUntil = Time.time + 1.2f;
            if (from.isHuman) { UIManager.Instance?.ShowMessage(ru ? "КОРОНУ ОТОБРАЛИ! ДОГОНИ — РЫВОК" : "CROWN STOLEN! CATCH THEM — DASH", new Color(1f, 0.45f, 0.4f), true); Haptics.Buzz(2); }
        }
        if (to.isHuman)
        {
            Sfx.Play("coin", 0.9f); HitStop.Do(0.04f); CameraFollow.Instance?.Shake(0.06f, 0.1f);
            UIManager.Instance?.ShowMessage(ru ? "КОРОНА ТВОЯ! УБЕГАЙ — КОПИ СЕКУНДЫ" : "THE CROWN IS YOURS! RUN — KEEP IT", new Color(1f, 0.85f, 0.3f), true);
        }
        else if (from != null && from.isHuman == false && IsNearHuman(to)) Sfx.Play("bonk", 0.5f, 0.1f, 0.1f);
        Debug.Log($"[Crown] {(from != null ? PlayerNameTag.NameOf(from.transform) + " -> " : "picked by ")}{PlayerNameTag.NameOf(to.transform)} t={Time.time:F1} #{_crowns.IndexOf(c) + 1} at {to.transform.position.x:F0},{to.transform.position.y:F0}");
    }

    static bool IsNearHuman(RacePlayer p)
    {
        var cam = Camera.main; if (cam == null) return false;
        return Mathf.Abs(cam.transform.position.x - p.transform.position.x) < 12f;
    }

    void Drop(Crown c, Vector2 at)
    {
        c.lastHolder = c.holder; c.lastHolderUntil = Time.time + 1.5f;
        c.holder = null; c.free = at + new Vector2(0f, 0.6f); c.changedT = Time.time;
    }

    /// the holder fell (sky / spikes / pit) → the crown waits at the checkpoint they come back to (they can't re-take it for 1.5 s)
    void OnRespawn(RacePlayer p)
    {
        foreach (var c in _crowns)
            if (c.holder == p)
            {
                Drop(c, (Vector2)p.transform.position + new Vector2(1.6f, 0.4f));
                if (p.isHuman)
                {
                    bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
                    UIManager.Instance?.ShowMessage(ru ? "КОРОНА УПАЛА!" : "YOU DROPPED THE CROWN!", new Color(1f, 0.55f, 0.35f), true);
                }
            }
    }

    /// bots holding a crown: a chaser within 3.5 u on the same floor → run the other way (unless a wall / pit edge is right there)
    public static int BotFleeDir(RacePlayer me)
    {
        if (Inst == null || me == null) return 0;
        Crown mine = null; foreach (var c in Inst._crowns) if (c.holder == me) mine = c;
        if (mine == null) return 0;
        Vector2 p = me.transform.position; float best = 3.5f; int dir = 0;
        foreach (var r in RacerBody.All)
        {
            if (r == null || r.gameObject == me.gameObject) continue;
            Vector2 d = (Vector2)r.transform.position - p;
            if (Mathf.Abs(d.y) > 0.9f || Mathf.Abs(d.x) >= best) continue;
            best = Mathf.Abs(d.x); dir = d.x > 0 ? -1 : 1;
        }
        if (dir == 0) return 0;
        if (Time.time - mine.spanAt > 0.25f) Inst.Span(mine, p);
        if (dir > 0 && p.x > mine.spanB - 1.5f) return 0;
        if (dir < 0 && p.x < mine.spanA + 1.5f) return 0;
        return dir;
    }
    /// review camera: a bot holding a crown (the one furthest ahead)
    public static RacePlayer BotHolder()
    {
        if (Inst == null) return null; RacePlayer best = null;
        foreach (var c in Inst._crowns) if (c.holder != null && !c.holder.isHuman && (best == null || c.holder.transform.position.x > best.transform.position.x)) best = c.holder;
        return best;
    }
    /// KRIS 15:5x: a landed fist / weapon hit on the holder takes the crown (same STEAL_GUARD as a dash steal)
    public static void OnHit(RacePlayer attacker, RacePlayer victim)
    {
        if (Inst == null || attacker == null || victim == null || attacker == victim || Holds(attacker)) return;
        foreach (var c in Inst._crowns)
        {
            if (c.holder != victim) continue;
            if (Time.time - c.changedT < STEAL_GUARD) { Debug.Log($"[Crown] hit-steal blocked (guard) {PlayerNameTag.NameOf(attacker.transform)}"); return; }
            Debug.Log($"[Crown] HIT-STEAL {PlayerNameTag.NameOf(attacker.transform)} punched {PlayerNameTag.NameOf(victim.transform)}");
            Inst.Give(c, attacker, victim);
            return;
        }
    }
    /// bots: a holder within fist reach on the same floor (guard over) → punch toward it (+1 / -1), 0 = nothing to do
    public static int BotPunchDir(RacePlayer me)
    {
        if (Inst == null || me == null || Holds(me)) return 0;
        Vector2 p = me.transform.position;
        foreach (var c in Inst._crowns)
        {
            if (c.holder == null || c.holder == me || Time.time - c.changedT < STEAL_GUARD) continue;
            if (!c.holder.isHuman && !RacerAttack.OnCamera(p)) continue;   // bot↔bot fists only land on camera (RacerAttack.Victim) → off screen they dash
            Vector2 d = (Vector2)c.holder.transform.position - p;
            if (Mathf.Abs(d.y) < 0.9f && Mathf.Abs(d.x) < 1.5f) return d.x >= 0 ? 1 : -1;
        }
        return 0;
    }
    /// bots: a crown holder close by on the same floor → dash at it (+1 / -1), 0 = nothing to do
    public static int BotDashDir(RacePlayer me)
    {
        if (Inst == null || me == null || Holds(me)) return 0;
        Vector2 p = me.transform.position;
        foreach (var c in Inst._crowns)
        {
            if (c.holder == null || c.holder == me || Time.time - c.changedT < STEAL_GUARD - 0.2f) continue;
            Vector2 d = (Vector2)c.holder.transform.position - p;
            if (Mathf.Abs(d.y) < 0.9f && Mathf.Abs(d.x) > 0.4f && Mathf.Abs(d.x) < 3.0f) return d.x > 0 ? 1 : -1;
        }
        return 0;
    }
    /// bots: walk toward a holder standing on the same unbroken floor (no pit between, up to 24 u) — 0 = no target
    public static int BotChaseDir(RacePlayer me)
    {
        if (Inst == null || me == null || Holds(me)) return 0;
        Vector2 p = me.transform.position;
        // T55: a FREE crown on this floor first (3 crowns waited untouched while all 31 bots chased one holder in the yard)
        float bestFree = 30f; int freeDir = 0;
        foreach (var c in Inst._crowns)
        {
            if (c.holder != null || (c.lastHolder == me && Time.time < c.lastHolderUntil)) continue;
            Vector2 d = c.free - p;
            if (d.y < -0.6f || d.y > 2.2f || Mathf.Abs(d.x) >= bestFree || Mathf.Abs(d.x) < 0.3f) continue;
            bestFree = Mathf.Abs(d.x); freeDir = d.x > 0 ? 1 : -1;
        }
        if (freeDir != 0) return freeDir;
        foreach (var c in Inst._crowns)
        {
            if (c.holder == null || c.holder == me) continue;
            Vector2 hp = c.holder.transform.position;
            Vector2 d = hp - p;
            if (Mathf.Abs(d.y) > 0.9f || Mathf.Abs(d.x) > 24f || Mathf.Abs(d.x) < 0.5f) continue;
            if (Time.time - c.spanAt > 0.25f) Inst.Span(c, hp);
            if (p.x >= c.spanA && p.x <= c.spanB) return d.x > 0 ? 1 : -1;
        }
        return 0;
    }
    /// the unbroken solid floor under the holder (stepping 1 u each way until a gap)
    void Span(Crown c, Vector2 hp)
    {
        c.spanAt = Time.time;
        int m = LayerMask.GetMask("Ground");
        bool Solid(float x) { foreach (var h in Physics2D.RaycastAll(new Vector2(x, hp.y), Vector2.down, 1.6f, m)) if (h.collider != null && !h.collider.isTrigger) return true; return false; }
        if (!Solid(hp.x)) { c.spanA = c.spanB = hp.x; return; }
        float a = hp.x, b = hp.x;
        for (int i = 0; i < 26 && Solid(a - 1f); i++) a -= 1f;
        for (int i = 0; i < 26 && Solid(b + 1f); i++) b += 1f;
        c.spanA = a; c.spanB = b;
    }

    // ── HUD: crown seconds of the top 3 + yours, under the timer ──
    void Hud()
    {
        if (BotSim.Active) return;
        var ui = UIManager.Instance; if (ui == null || ui.hudRoot == null) return;
        if (_panel == null)
        {
            var go = new GameObject("CrownBoard", typeof(RectTransform), typeof(Image));
            _panel = (RectTransform)go.transform; _panel.SetParent(ui.hudRoot.transform, false);
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0f, 1f);
            _panel.anchoredPosition = new Vector2(28f, -150f); _panel.sizeDelta = new Vector2(300f, 168f);
            UIKit.Rounded(go.GetComponent<Image>(), new Color(0.09f, 0.11f, 0.16f, 0.82f));
            var tg = new GameObject("t", typeof(RectTransform), typeof(Text));
            var trt = (RectTransform)tg.transform; trt.SetParent(_panel, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(16f, 8f); trt.offsetMax = new Vector2(-12f, -8f);
            _txt = tg.GetComponent<Text>(); _txt.font = ui.timerText != null ? ui.timerText.font : UIKit.Font();
            _txt.fontSize = 24; _txt.supportRichText = true; _txt.alignment = TextAnchor.UpperLeft; _txt.color = UIKit.Cream;
            _txt.horizontalOverflow = HorizontalWrapMode.Overflow; _txt.verticalOverflow = VerticalWrapMode.Overflow;
        }
        _panel.gameObject.SetActive(true);
        var rm = RaceManager.Instance; var field = rm.GetActivePlayers();
        int keep = rm.KeepNow > 0 ? rm.KeepNow : 1;
        var rows = new List<RacePlayer>(); foreach (var p in field) if (p != null) rows.Add(p);
        rows.Sort((a, b) => { int c = Score(b).CompareTo(Score(a)); return c != 0 ? c : a.isHuman == b.isHuman ? 0 : a.isHuman ? 1 : -1; });   // ties: human last (= the badge)
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        var sb = new System.Text.StringBuilder();
        sb.Append("<color=#FFD24A><b>").Append(ru ? $"КОРОНА · ТОП-{keep}" : $"CROWN · TOP {keep}").Append("</b></color>\n");
        RacePlayer human = null;
        for (int i = 0; i < rows.Count; i++)
        {
            var p = rows[i]; if (p.isHuman) human = p;
            if (i >= 3) continue;
            string nm = p.isHuman ? (ru ? "ТЫ" : "YOU") : PlayerNameTag.NameOf(p.transform);
            if (nm.Length > 10) nm = nm.Substring(0, 10);
            string col = Holds(p) ? "#FFD24A" : (p.isHuman ? "#FFFFFF" : "#C9CEDB");
            sb.Append($"<color={col}>{i + 1}. {nm}  {Score(p):0}{(ru ? "с" : "s")}</color>\n");
        }
        if (human != null)
        {
            int r = rows.IndexOf(human) + 1;
            if (r > 3)
            {
                string col = r <= keep ? "#7CE38B" : "#FF6B6B";
                sb.Append($"<color={col}>{r}. {(ru ? "ТЫ" : "YOU")}  {Score(human):0}{(ru ? "с" : "s")}</color>");
            }
        }
        _txt.text = sb.ToString().TrimEnd('\n');
        ui.SetQualText(ru ? "КОРОНА · РЫВОК / УДАР = ОТОБРАТЬ" : "CROWN · DASH / HIT = STEAL");
    }

    static Sprite _crown;
    public static Sprite CrownSprite => _crown ??= Contraption.Tex(12, 9, (x, y) =>
    {
        // three-spike crown with a band and jewels (own pixel art)
        Color o = new Color(0.35f, 0.2f, 0.05f), g = Contraption.Gold, l = new Color(1f, 0.93f, 0.55f);
        if (y <= 3) { if (x == 0 || x == 11 || y == 0) return o; if (y == 2 && (x == 3 || x == 8)) return new Color(0.9f, 0.2f, 0.3f); if (y == 2 && (x == 5 || x == 6)) return new Color(0.3f, 0.75f, 1f); return y == 3 ? l : g; }
        bool spike = (x <= 2 && y <= 3 + (x + 1) * 2 && y <= 8) || (x >= 9 && y <= 3 + (12 - x) * 2) || (x >= 4 && x <= 7 && y <= 3 + (x <= 5 ? (x - 3) * 2 : (8 - x) * 2) + 1);
        if (!spike) return Contraption.C;
        bool edge = x == 0 || x == 11 || y == 8;
        return edge ? o : g;
    }, new Vector2(0.5f, 0.5f), 12);
}
