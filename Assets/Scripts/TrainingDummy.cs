using System.Collections.Generic;
using UnityEngine;

/// KRIS 12-28 14:3x + 15:4x (part 2) — the RING (first piece of the dojo): three training dummies that take the SAME hits as
/// racers (RacerAttack calls TrainingDummy.HitBox / HitRing / HitPoint with the real knockback of the move):
///   ROLY-POLY (0): a daruma on a round base — rocks back from every hit and rights itself, never leaves its spot;
///   LIGHT (1): straw dummy — slides away like a racer does (the same momentum slide: |v| = kb, capped 15 / 28 with a weapon,
///              τ 0.58 s decay, under 7 u/s a short skid), a floor ruler shows how far; walks back to its mark after 2 s;
///   HEAVY (2): straw-wrapped post — kb × 0.25.
/// Every dummy shows the last hit's move name + knockback above it. No collider (you run through them), no bots needed.
public class TrainingDummy : MonoBehaviour
{
    public const int Roly = 0, Light = 1, Heavy = 2;
    public static readonly List<TrainingDummy> All = new List<TrainingDummy>();
    public int variant;
    public float ruler = 16f;   // LIGHT: ruler length to the right of the mark (u)

    float _mark, _floor, _x, _v, _hop, _vy, _ang, _w, _rest = -9f, _hitT = -9f, _walkPh;
    bool _slide;
    float _wHalf, _h;
    Transform _body; SpriteRenderer _sr; TextMesh _t1, _t1s, _t2, _t2s; Transform _flag; TextMesh _flagT;
    public static int HitCount;   // tests / log
    /// RING panel read-outs (KRIS 12-29 00:3x b): the last hit on any dummy
    public static float LastKb = -1f, LastT = -9f; public static string LastMove = "";
    /// RING panel: every dummy back on its mark, labels reset
    public static void ResetAll()
    {
        foreach (var d in All) if (d != null) d.ResetMe();
        LastKb = -1f; LastMove = "";
    }
    void ResetMe()
    {
        _x = _mark; _v = 0f; _vy = 0f; _hop = 0f; _ang = 0f; _w = 0f; _rest = -9f; _slide = false; _flash = 0f; _hitT = -9f;
        transform.position = new Vector3(_x, _floor, 0f);
        if (_body != null) { _body.localRotation = Quaternion.identity; _body.localPosition = Vector3.zero; _body.localScale = Vector3.one; }
        if (_flag != null) _flag.gameObject.SetActive(false);
        SetText(Name(), Hint());
        DashFx.DjPuff(new Vector2(_x, _floor + 0.5f), 9);
    }

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    /// block = the dummy standing on the floor: x = its mark, y0 = floor top
    public void Init(int kind, float x, float floorY, float rulerLen)
    {
        variant = Mathf.Clamp(kind, 0, 2); _mark = _x = x; _floor = floorY; ruler = rulerLen > 1f ? rulerLen : 16f;
        transform.position = new Vector3(x, floorY, 0f);
        var b = new GameObject("body"); b.transform.SetParent(transform, false); _body = b.transform;
        _sr = b.AddComponent<SpriteRenderer>(); _sr.sortingOrder = 2;
        _sr.sprite = variant == Roly ? RolySprite : variant == Light ? StrawSprite : PostSprite;
        _wHalf = _sr.sprite.bounds.extents.x; _h = _sr.sprite.bounds.size.y;
        if (variant == Heavy)
        {
            var bs = Contraption.Part(transform, "base", StoneBase, new Vector3(0f, 0f, 0.01f), Vector3.one, 1);
            bs.transform.localPosition = Vector3.zero;
        }
        var shadow = Contraption.Part(transform, "shadow", Shadow, new Vector3(0f, 0.02f, 0.02f), new Vector3(_wHalf * 2.4f, 0.35f, 1f), 1);
        shadow.color = new Color(0f, 0f, 0f, 0.35f);
        if (variant == Light) BuildRuler();
        _t1 = Label(new Vector3(0f, _h + 1.0f, 0f), 0.075f, out _t1s);
        _t2 = Label(new Vector3(0f, _h + 0.42f, 0f), 0.06f, out _t2s);
        SetText(Name(), Hint());
    }

    string Name() => variant == Roly ? L("ROLY-POLY", "НЕВАЛЯШКА") : variant == Light ? L("LIGHT", "ЛЁГКИЙ") : L("HEAVY", "ТЯЖЁЛЫЙ");
    string Hint() => L("hit me", "ударь меня");
    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    static string L(string en, string ru) => Ru ? ru : en;

    TextMesh Label(Vector3 at, float size, out TextMesh shadow)
    {
        var f = UIKit.Font();
        TextMesh Mk(string n, Vector3 p, int o)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false); go.transform.localPosition = p;
            var tm = go.AddComponent<TextMesh>(); tm.font = f; go.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            tm.fontSize = 48; tm.characterSize = size; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontStyle = FontStyle.Bold;
            go.GetComponent<MeshRenderer>().sortingOrder = o; return tm;
        }
        shadow = Mk("sh", at + new Vector3(0.035f, -0.035f, 0f), 7); shadow.color = new Color(0f, 0f, 0f, 0.8f);
        return Mk("t", at, 8);
    }
    void SetText(string a, string b)
    {
        _t1.text = _t1s.text = a; _t2.text = _t2s.text = b;
        _t1.color = new Color(1f, 0.85f, 0.3f); _t2.color = Color.white;
    }

    /// cycle 46: the two floating labels (name / last hit) as one box — the human's «ТЫ» tag steps over it instead of
    /// printing on top of "BODY · 3.6" when the hero stands at a dummy
    public bool LabelBox(out Bounds b)
    {
        b = default;
        if (_t1 == null || _t2 == null) return false;
        var r1 = _t1.GetComponent<MeshRenderer>(); var r2 = _t2.GetComponent<MeshRenderer>();
        if (r1 == null || r2 == null) return false;
        b = r1.bounds; b.Encapsulate(r2.bounds);
        return b.size.x > 0.01f;
    }

    // ── hits (called from RacerAttack with the real numbers) ─────────────────────────────────────
    public Bounds Body => new Bounds(new Vector3(_x, _floor + _h * 0.5f, 0f), new Vector3(_wHalf * 2f, _h, 1f));

    /// one hit: dir = push direction (±1), kb = the move's knockback, weapon = cap 28 instead of 15
    public void Hit(int dir, float kb, bool weapon, string move) => Hit(dir, kb, weapon, move, true);
    /// KRIS 15:5x: running into a dummy = body contact push (no star, a soft thud), per-dummy cooldown 0.35 s
    [System.NonSerialized] public float CpUntil = -9f;
    public void BodyPush(int dir, float v)
    {
        if (Time.time < CpUntil) return; CpUntil = Time.time + RacerBody.CP_PAIR_CD;
        Hit(dir, v, false, L("BODY", "ТЕЛОМ"), true);
    }
    public void Hit(int dir, float kb, bool weapon, string move, bool canSlide)
    {
        HitCount++; _hitT = Time.time;
        LastKb = kb; LastT = Time.time; LastMove = move;
        dir = dir < 0 ? -1 : 1;
        float shown = kb;
        if (variant == Roly)
        {
            _w += dir * -kb * 14f;   // a push to the right tips the top to the right (negative z angle)
            SetText(move + " · " + kb.ToString("0.#"), L("rocks back", "качается и встаёт"));
        }
        else
        {
            float k = variant == Heavy ? 0.25f : 1f;
            float cap = weapon ? 28f : RacerBody.SLIDE_MAX;
            float add = dir * kb * k;
            _v = Mathf.Clamp(_v + add, -cap, cap);
            _slide = canSlide && Mathf.Abs(add) >= 7f;   // the racer rule: ≥ 7 = momentum slide, else a short skid
            _start = _x; _rest = -9f;
            if (variant == Light) { _vy = Mathf.Min(6f, Mathf.Abs(_v) * 0.3f); }
            shown = kb * k;
            SetText(move + " · " + kb.ToString("0.#"), variant == Heavy ? L("moved by ", "сдвинут на ") + "…" : L("flying…", "летит…"));
        }
        // a red flash + a little squash
        _flash = 0.12f;
        if (Audible) Sfx.PlayPitched("bonk", 0.7f, variant == Heavy ? 0.75f : 1.1f, 0.03f, 0.06f);
        if (TrainingDummy.Log) Debug.Log($"[Dummy] HIT {Name()} move={move} kb={kb:F1} applied={shown:F1} dir={dir} x={_x:F2}");
    }
    float _start, _flash;
    bool Audible => RacerAttack.OnCamera(new Vector2(_x, _floor + 1f));
    static bool _logRead, _log;
    public static bool Log { get { if (!_logRead) { _logRead = true; var u = Application.absoluteURL ?? ""; _log = u.Contains("dummylog=1") || u.Contains("atklog=1") || u.Contains("wpnlog=1"); } return _log; } }

    /// box sweep (fist / shove / lunge / stick / fan): every dummy overlapping the box (once per swing via `done`)
    public static int HitBox(Bounds box, int dir, float kb, bool weapon, string move, List<TrainingDummy> done, System.Func<Bounds, bool> extra = null, bool canSlide = true)
    {
        int n = 0;
        foreach (var d in All)
        {
            if (d == null || !d.isActiveAndEnabled || done.Contains(d)) continue;
            var b = d.Body; if (!box.Intersects(b)) continue;
            if (extra != null && !extra(b)) continue;
            done.Add(d); d.Hit(dir, kb, weapon, move, canSlide); n++;
            RacerAttack.Fx.Star(b.center - Vector3.right * dir * 0.3f, weapon ? 2.6f : 1.4f, 9);
        }
        return n;
    }
    /// ground ring (hammer / down-slam): every dummy whose feet are near `at.y` within r, pushed away from at.x
    public static int HitRing(Vector2 at, float r, float kb, bool weapon, string move, List<TrainingDummy> done, bool edgeFalloff)
    {
        int n = 0;
        foreach (var d in All)
        {
            if (d == null || !d.isActiveAndEnabled || done.Contains(d)) continue;
            var b = d.Body;
            float dx = b.center.x - at.x; if (Mathf.Abs(dx) > r + b.extents.x) continue;
            if (b.min.y > at.y + 1.0f || b.max.y < at.y - 0.3f) continue;
            done.Add(d);
            float near = edgeFalloff ? 1f - 0.25f * Mathf.Clamp01((Mathf.Abs(dx) - 1f) / Mathf.Max(0.1f, r - 1f)) : 1f;
            d.Hit(dx >= 0f ? 1 : -1, kb * near, weapon, move); n++;
            RacerAttack.Fx.Star(b.center, weapon ? 2.6f : 1.4f, 9);
        }
        return n;
    }
    /// thrown item at p (radius r): the first dummy it touches
    public static bool HitPoint(Vector2 p, float r, int dir, float kb, string move)
    {
        foreach (var d in All)
        {
            if (d == null || !d.isActiveAndEnabled) continue;
            var b = d.Body;
            float dx = Mathf.Max(b.min.x - p.x, 0f, p.x - b.max.x), dy = Mathf.Max(b.min.y - p.y, 0f, p.y - b.max.y);
            if (dx * dx + dy * dy > r * r) continue;
            d.Hit(dir, kb, true, move);
            RacerAttack.Fx.Star(p, 2.0f, 9);
            return true;
        }
        return false;
    }

    // ── motion ──────────────────────────────────────────────────────────────────────────────────
    float _posLogT;
    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        // review aid ?dummylog=1: the human's position 10×/s (the ring mechtest walks by it)
        if (Log && variant == Roly && Time.time - _posLogT > 0.1f)
        {
            _posLogT = Time.time;
            foreach (var o in RacerBody.All) if (o != null && o.IsHuman) { Debug.Log($"[DashLog] traj sa=0 x={o.transform.position.x:F2} y={o.transform.position.y:F2} vx=0"); break; }
        }
        if (variant == Roly)
        {
            // damped spring around the base (a daruma always rights itself)
            float acc = -70f * _ang - 4.2f * _w;
            _w += acc * dt; _ang += _w * dt; _ang = Mathf.Clamp(_ang, -65f, 65f);
            _body.localRotation = Quaternion.Euler(0f, 0f, _ang);
        }
        else
        {
            bool moving = Mathf.Abs(_v) > 0f;
            if (moving)
            {
                if (_slide) { _v *= Mathf.Exp(-dt / RacerBody.SLIDE_TAU); if (Mathf.Abs(_v) < 0.3f) _v = 0f; }
                else _v = Mathf.MoveTowards(_v, 0f, 14f * dt);
                _x += _v * dt;
                float lo = variant == Light ? _mark - 2.5f : _mark - 1.5f, hi = variant == Light ? _mark + ruler + 0.5f : _mark + 1.5f;
                if (_x > hi) { _x = hi; _v = 0f; Bump(); }
                if (_x < lo) { _x = lo; _v = 0f; Bump(); }
                if (_v == 0f) Stopped();
            }
            else if (_rest > 0f && Time.time - _rest > (variant == Light ? 2f : 1f) && Mathf.Abs(_x - _mark) > 0.02f)
            {
                // walk back to the mark with a little waddle
                _walkPh += dt * 11f;
                _x = Mathf.MoveTowards(_x, _mark, (variant == Light ? 3.5f : 1.5f) * dt);
            }
            // LIGHT: a visual hop while it flies
            if (_vy > 0f || _hop > 0f) { _hop += _vy * dt; _vy -= 30f * dt; if (_hop <= 0f) { _hop = 0f; _vy = 0f; } }
            transform.position = new Vector3(_x, _floor, 0f);
            float tilt = moving ? -Mathf.Sign(_v) * Mathf.Min(22f, Mathf.Abs(_v) * 1.6f) : (Mathf.Abs(_x - _mark) > 0.02f && _rest > 0f ? Mathf.Sin(_walkPh) * 6f : 0f);
            _body.localRotation = Quaternion.Slerp(_body.localRotation, Quaternion.Euler(0f, 0f, tilt), 1f - Mathf.Exp(-dt * 18f));
            _body.localPosition = new Vector3(0f, _hop + (Mathf.Abs(_x - _mark) > 0.02f && !moving && _rest > 0f ? Mathf.Abs(Mathf.Sin(_walkPh)) * 0.08f : 0f), 0f);
        }
        if (_flash > 0f) { _flash -= dt; _sr.color = Color.Lerp(Color.white, new Color(1f, 0.55f, 0.55f), Mathf.Clamp01(_flash / 0.12f)); }
        else _sr.color = Color.white;
        float sq = Mathf.Clamp01((Time.time - _hitT) / 0.18f);
        float s = 1f + Mathf.Sin(sq * Mathf.PI) * 0.08f * (1f - sq);
        _body.localScale = new Vector3(s, 2f - s, 1f);
        // labels fade a little once the hit is old
        float a = Time.time - _hitT < 5f ? 1f : 0.7f;
        if (_t1 != null) { var c = _t1.color; c.a = a; _t1.color = c; var c2 = _t2.color; c2.a = a; _t2.color = c2; }
    }

    void Bump()
    {
        if (Audible) Sfx.PlayPitched("land", 0.6f, 0.8f, 0.02f, 0.04f);
        DashFx.DjPuff(new Vector2(_x + (_x > _mark ? _wHalf : -_wHalf), _floor + 0.6f), 9);
    }
    void Stopped()
    {
        _rest = Time.time;
        float moved = _x - _start, fromMark = _x - _mark;
        string mv = Mathf.Abs(moved).ToString("0.0") + L(" u", " кл.");
        if (variant == Light)
        {
            bool wall = _x >= _mark + ruler + 0.49f;
            _t2.text = _t2s.text = L("flew ", "улетел на ") + mv + (wall ? L(" (wall)", " (в стену)") : "");
            if (_flag != null && fromMark > 0.05f) { _flag.gameObject.SetActive(true); _flag.position = new Vector3(_x, _floor + 0.02f, 0f); _flagT.text = fromMark.ToString("0.0"); }
        }
        else _t2.text = _t2s.text = L("moved ", "сдвинут на ") + mv;
        if (Log) Debug.Log($"[Dummy] STOP {Name()} moved={moved:F2} fromMark={fromMark:F2}");
    }

    // ── LIGHT: the floor ruler (0..ruler u from the mark) + the last-landing flag ───────────────
    void BuildRuler()
    {
        var root = new GameObject("ruler").transform; root.SetParent(transform.parent, false);
        root.position = new Vector3(_mark, _floor, 0.03f);
        var strip = Contraption.Part(root, "strip", White, new Vector3(ruler * 0.5f, 0.16f, 0f), new Vector3(ruler, 0.14f, 1f), 5);
        strip.color = new Color(0.98f, 0.86f, 0.55f, 0.85f);
        var f = UIKit.Font();
        for (int i = 0; i <= Mathf.FloorToInt(ruler); i++)
        {
            bool big = i % 2 == 0;
            var tk = Contraption.Part(root, "tick", White, new Vector3(i, big ? 0.3f : 0.24f, 0f), new Vector3(0.07f, big ? 0.36f : 0.22f, 1f), 5);
            tk.color = new Color(0.25f, 0.15f, 0.1f, 0.9f);
            if (!big) continue;
            var go = new GameObject("n" + i); go.transform.SetParent(root, false); go.transform.localPosition = new Vector3(i, 0.78f, 0f);
            var tm = go.AddComponent<TextMesh>(); tm.font = f; go.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            tm.fontSize = 48; tm.characterSize = 0.06f; tm.anchor = TextAnchor.MiddleCenter; tm.fontStyle = FontStyle.Bold; tm.text = i.ToString();
            tm.color = new Color(1f, 0.93f, 0.75f, 1f); go.GetComponent<MeshRenderer>().sortingOrder = 5;
        }
        // the last landing spot: a small yellow pennant on the ruler
        var fl = new GameObject("flag").transform; fl.SetParent(transform.parent, false); _flag = fl;
        var pole = Contraption.Part(fl, "pole", White, new Vector3(0f, 0.55f, 0f), new Vector3(0.05f, 1.1f, 1f), 3); pole.color = new Color(0.3f, 0.2f, 0.12f);
        var pen = Contraption.Part(fl, "pen", Pennant, new Vector3(0.02f, 1.1f, 0f), new Vector3(0.5f, 0.35f, 1f), 3); pen.color = new Color(1f, 0.85f, 0.2f);
        var go2 = new GameObject("val"); go2.transform.SetParent(fl, false); go2.transform.localPosition = new Vector3(0.35f, 1.55f, 0f);
        _flagT = go2.AddComponent<TextMesh>(); _flagT.font = f; go2.GetComponent<MeshRenderer>().sharedMaterial = f.material;
        _flagT.fontSize = 48; _flagT.characterSize = 0.06f; _flagT.anchor = TextAnchor.MiddleCenter; _flagT.fontStyle = FontStyle.Bold; _flagT.color = new Color(1f, 0.9f, 0.4f);
        go2.GetComponent<MeshRenderer>().sortingOrder = 3;
        fl.gameObject.SetActive(false);
    }

    // ── code-drawn art (placeholder until the dojo art arrives): straw + rope + a painted face ──
    static Sprite _white, _shadow, _roly, _straw, _post, _stone, _pennant;
    static Sprite White => _white ??= Contraption.Tex(1, 1, (x, y) => Color.white, new Vector2(0.5f, 0.5f), 1f);
    static Sprite Shadow => _shadow ??= Contraption.Tex(16, 8, (x, y) =>
    {
        float dx = (x + 0.5f - 8f) / 8f, dy = (y + 0.5f - 4f) / 4f; float d = dx * dx + dy * dy;
        return d < 1f ? new Color(1f, 1f, 1f, 1f - d) : Contraption.C;
    }, new Vector2(0.5f, 0.5f), 16f);
    static Sprite Pennant => _pennant ??= Contraption.Tex(8, 6, (x, y) => (Mathf.Abs(y - 2.5f) <= 3f - x * 0.375f) ? Color.white : Contraption.C, new Vector2(0f, 0.5f), 8f);

    static readonly Color Straw = new Color(0.90f, 0.76f, 0.44f), StrawD = new Color(0.72f, 0.55f, 0.28f), StrawL = new Color(0.98f, 0.88f, 0.60f),
                          Rope = new Color(0.45f, 0.28f, 0.16f), Ink = new Color(0.12f, 0.08f, 0.08f), Cloth = new Color(0.97f, 0.93f, 0.84f),
                          Red = new Color(0.82f, 0.18f, 0.16f), RedD = new Color(0.52f, 0.08f, 0.08f), Gold = new Color(0.98f, 0.78f, 0.30f);

    /// daruma: 26×28 px, pivot bottom-centre, 16 px/u (1.6 × 1.75 u)
    static Sprite RolySprite => _roly ??= Contraption.Tex(26, 28, (x, y) =>
    {
        float cx = x + 0.5f - 13f, cy = y + 0.5f - 12.5f;
        float rx = 12.5f, ry = cy < 0 ? 12.5f : 15f;            // bottom round, slightly taller top
        float d = (cx * cx) / (rx * rx) + (cy * cy) / (ry * ry);
        if (d > 1f) return Contraption.C;
        if (d > 0.84f) return RedD;                              // rim
        // face window (white oval) in the upper middle
        float fx = cx / 7.5f, fy = (cy - 3.5f) / 6.2f;
        if (fx * fx + fy * fy < 1f)
        {
            // eyes: two black dots with white rims; brows; a small mouth
            float e1 = (cx + 3f) * (cx + 3f) + (cy - 5f) * (cy - 5f), e2 = (cx - 3f) * (cx - 3f) + (cy - 5f) * (cy - 5f);
            if (e1 < 3.2f || e2 < 3.2f) return Ink;
            if ((cy > 7.5f && cy < 8.6f) && (Mathf.Abs(cx + 3f) < 2.2f || Mathf.Abs(cx - 3f) < 2.2f)) return Ink;
            if (cy > -0.5f && cy < 0.6f && Mathf.Abs(cx) < 1.6f) return Red;
            return Cloth;
        }
        // gold belly mark + lacquer shading
        if (cy < -4f && cy > -7.5f && Mathf.Abs(cx) < 4.5f) return Gold;
        return cx > 6f ? RedD : Red;
    }, new Vector2(0.5f, 0f), 16f);

    /// light straw dummy: 18×32 px (1.1 × 2 u): straw sheaf with rope bands, cloth face, straw arms, two short legs
    static Sprite StrawSprite => _straw ??= Contraption.Tex(22, 32, (x, y) =>
    {
        float cx = x + 0.5f - 11f;
        // legs
        if (y < 5) return (Mathf.Abs(cx + 2.5f) < 1.3f || Mathf.Abs(cx - 2.5f) < 1.3f) ? (y < 1 ? Rope : StrawD) : Contraption.C;
        // arms: a straight straw bundle across at y 18..19
        if (y >= 18 && y <= 19 && Mathf.Abs(cx) < 10.5f && Mathf.Abs(cx) > 5f) return (x % 3 == 0) ? StrawD : Straw;
        // body: rounded sheaf, wider at the bottom
        float half = y < 22 ? 5.5f - (y - 5) * 0.03f : Mathf.Sqrt(Mathf.Max(0f, 36f - (y - 22) * (y - 22) * 0.36f));
        if (Mathf.Abs(cx) > half) return Contraption.C;
        if (Mathf.Abs(cx) > half - 1f) return StrawD;
        // head: cloth patch with a painted face
        if (y >= 23)
        {
            float fx = cx / 4.2f, fy = (y - 26.5f) / 3.6f;
            if (fx * fx + fy * fy < 1f)
            {
                if (y == 27 && (Mathf.Abs(cx + 1.8f) < 0.8f || Mathf.Abs(cx - 1.8f) < 0.8f)) return Ink;   // eyes
                if (y == 25 && Mathf.Abs(cx) < 1.6f) return Red;                                             // mouth
                return Cloth;
            }
        }
        if (y == 21 || y == 22 || y == 11 || y == 12) return Rope;   // neck + waist rope
        return (x + y / 3) % 3 == 0 ? StrawD : ((x + y) % 5 == 0 ? StrawL : Straw);
    }, new Vector2(0.5f, 0f), 16f);

    /// heavy post: 20×40 px (1.25 × 2.5 u) — a thick wooden post wrapped in straw and rope with a painted target
    static Sprite PostSprite => _post ??= Contraption.Tex(20, 40, (x, y) =>
    {
        float cx = x + 0.5f - 10f;
        if (y < 5) return Contraption.C;   // the stone base is its own part
        float half = y > 36 ? 7f - (y - 36) * 0.9f : 8.5f;
        if (Mathf.Abs(cx) > half) return Contraption.C;
        if (Mathf.Abs(cx) > half - 1.2f) return Contraption.WoodDark;
        if (y > 33 || y < 9) return (y % 4 == 0) ? Contraption.WoodDark : Contraption.Wood;   // bare wood top + foot
        if (y == 14 || y == 15 || y == 28 || y == 29) return Rope;
        // painted target in the middle of the straw wrap
        float ty = y - 21.5f, r = Mathf.Sqrt(cx * cx + ty * ty);
        if (r < 1.6f) return Red;
        if (r > 3.2f && r < 4.4f) return Red;
        return (x + y / 2) % 3 == 0 ? StrawD : Straw;
    }, new Vector2(0.5f, 0f), 16f);

    static Sprite StoneBase => _stone ??= Contraption.Tex(28, 6, (x, y) =>
    {
        if (y == 5 && (x < 2 || x > 25)) return Contraption.C;
        return y == 5 ? new Color(0.62f, 0.60f, 0.66f) : (x + y) % 7 == 0 ? Contraption.StoneDark : Contraption.Stone;
    }, new Vector2(0.5f, 0f), 16f);
}

/// KRIS 12-28 14:3x (4): exhibit plate — a small world-space board with a title and one or two lines (RU/EN), no collider.
/// Level block (BlockType.Plate): x, y = board centre, w × h = board size, beat = "EN title|EN text|RU title|RU text".
public class ExhibitPlate : MonoBehaviour
{
    static Sprite _px;
    static Sprite Px => _px ??= Contraption.Tex(1, 1, (x, y) => Color.white, new Vector2(0.5f, 0.5f), 1f);

    public static GameObject Create(Transform parent, Vector2 centre, float w, float h, string spec)
    {
        var p = (spec ?? "").Split('|');
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        string title = Pick(p, ru ? 2 : 0, 0), text = Pick(p, ru ? 3 : 1, 1);
        w = Mathf.Max(2f, w); h = Mathf.Max(1f, h);
        var root = new GameObject("Plate"); root.transform.SetParent(parent, false); root.transform.position = new Vector3(centre.x, centre.y, 0.05f);
        root.AddComponent<ExhibitPlate>();
        var rim = Contraption.Part(root.transform, "rim", Px, Vector3.zero, new Vector3(w, h, 1f), -3); rim.color = new Color(0.98f, 0.78f, 0.30f, 0.95f);
        var bd = Contraption.Part(root.transform, "board", Px, Vector3.zero, new Vector3(w - 0.12f, h - 0.12f, 1f), -2); bd.color = new Color(0.09f, 0.06f, 0.11f, 1f);
        var f = UIKit.Font();
        int maxChars = Mathf.Max(10, Mathf.FloorToInt((w - 0.5f) / 0.165f));   // c52: 0.14 let long lines run past the board
        TextMesh Mk(string n, string s, Vector3 at, float size, Color c)
        {
            var go = new GameObject(n); go.transform.SetParent(root.transform, false); go.transform.localPosition = at;
            var tm = go.AddComponent<TextMesh>(); tm.font = f; go.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            tm.fontSize = 48; tm.characterSize = size; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontStyle = FontStyle.Bold;
            tm.text = s; tm.color = c; go.GetComponent<MeshRenderer>().sortingOrder = -1; return tm;
        }
        bool two = !string.IsNullOrEmpty(text);
        Mk("title", title, new Vector3(0f, two ? h * 0.22f : 0f, 0f), 0.08f, new Color(1f, 0.85f, 0.3f));
        if (two) Mk("text", Wrap(text, maxChars), new Vector3(0f, -h * 0.2f, 0f), 0.064f, new Color(1f, 0.97f, 0.9f));
        return root;
    }
    static string Pick(string[] p, int i, int fallback) => i < p.Length && p[i].Length > 0 ? p[i] : fallback < p.Length ? p[fallback] : "";
    static string Wrap(string s, int max)
    {
        var words = s.Split(' '); var sb = new System.Text.StringBuilder(); int line = 0;
        foreach (var wd in words)
        {
            if (line > 0 && line + 1 + wd.Length > max) { sb.Append('\n'); line = 0; }
            else if (line > 0) { sb.Append(' '); line++; }
            sb.Append(wd); line += wd.Length;
        }
        return sb.ToString();
    }
}
