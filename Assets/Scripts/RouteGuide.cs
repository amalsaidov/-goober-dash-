using System.Collections.Generic;
using UnityEngine;

/// Task 42 (GAPS G2): way-finding for stuck players. When YOUR route progress (NavGraph seconds-to-finish) has not
/// improved for 4 s, a dotted gold trail appears from your feet along the next step of the bots' best route — run to
/// the take-off, then the arc of the move — with an arrowhead and the move name over your head (JUMP / DOUBLE JUMP /
/// WALL JUMP / THIS WAY). It fades away as soon as you make progress again. On for the first 10 shows (or ?guide=1,
/// off with ?guide=0). Log: [Guide] stall at x,y.
public class RouteGuide : MonoBehaviour
{
    const float STALL = 4f;          // seconds without progress before the hint
    const float GAIN = 0.15f;        // route seconds (~1 u of running) that count as progress
    const float STEP = 0.7f;         // dot spacing (world units)
    const int MAXDOTS = 40;
    static readonly Color Gold = new Color(1f, 0.83f, 0.25f);

    static RouteGuide _inst;
    static Sprite _dot, _head;
    static int _urlFlag = -2;

    readonly List<SpriteRenderer> _dots = new List<SpriteRenderer>();
    readonly List<Vector2> _pts = new List<Vector2>();
    SpriteRenderer _arrow;
    TextMesh _tm, _sh;
    RacePlayer _human;
    float _best = float.MaxValue, _lastGain, _lastTick, _alpha, _shownAt;
    bool _show;
    string _label = "";

    public static bool Enabled
    {
        get
        {
            if (_urlFlag == -2)
            {
                var u = Application.absoluteURL ?? "";
                _urlFlag = u.Contains("guide=1") ? 1 : u.Contains("guide=0") ? 0 : -1;
            }
            if (_urlFlag >= 0) return _urlFlag == 1;
            return SkillRating.ShowsPlayed < 10;
        }
    }

    /// Called every race frame by RaceManager (normal races only). `start` = the round just began.
    public static void Tick(RacePlayer human, bool start)
    {
        if (human == null || !Enabled) { if (_inst != null) _inst._show = false; return; }
        if (_inst == null) _inst = new GameObject("RouteGuide").AddComponent<RouteGuide>().Init();
        _inst.DoTick(human, start);
    }

    RouteGuide Init()
    {
        if (_dot == null) _dot = MakeDot();
        if (_head == null) _head = MakeHead();
        for (int i = 0; i < MAXDOTS; i++)
        {
            var g = new GameObject("d"); g.transform.SetParent(transform, false);
            var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = _dot; sr.sortingOrder = 440; sr.enabled = false;
            _dots.Add(sr);
        }
        var a = new GameObject("arrow"); a.transform.SetParent(transform, false);
        _arrow = a.AddComponent<SpriteRenderer>(); _arrow.sprite = _head; _arrow.sortingOrder = 441; _arrow.enabled = false;
        var font = Resources.Load<Font>("Fonts/RussoOne");
        _sh = MakeTM(font, new Color(0.07f, 0.04f, 0.12f, 0.9f), 442);
        _tm = MakeTM(font, Gold, 443);
        return this;
    }

    TextMesh MakeTM(Font f, Color c, int order)
    {
        var g = new GameObject("t"); g.transform.SetParent(transform, false);
        var tm = g.AddComponent<TextMesh>();
        if (f != null) { tm.font = f; g.GetComponent<MeshRenderer>().sharedMaterial = f.material; }
        tm.fontSize = 64; tm.characterSize = 0.085f; tm.anchor = TextAnchor.LowerCenter; tm.color = c;
        g.GetComponent<MeshRenderer>().sortingOrder = order;
        g.SetActive(false);
        return tm;
    }

    void DoTick(RacePlayer human, bool start)
    {
        _lastTick = Time.time;
        if (start || human != _human) { _human = human; _best = float.MaxValue; _lastGain = Time.time; _show = false; }
        var g = NavGraph.Current;
        var rb = human.GetComponent<Rigidbody2D>();
        bool ok = g != null && !human.hasFinished && human.gameObject.activeInHierarchy && (rb == null || rb.gravityScale >= 0f);
        if (!ok) { _show = false; _lastGain = Time.time; return; }
        Vector2 feet = (Vector2)human.transform.position + Vector2.down * 0.5f;
        float r = g.Remaining(feet);
        if (r != float.MaxValue && r < _best - GAIN)
        {
            _best = r; _lastGain = Time.time;
            if (_show) { _show = false; Debug.Log($"[Guide] progress after {Time.time - _shownAt:F1}s"); }
        }
        else if (r != float.MaxValue && _best == float.MaxValue) _best = r;
        if (!_show && Time.time - _lastGain > STALL && BuildPath(g, feet))
        {
            _show = true; _shownAt = Time.time;
            Debug.Log($"[Guide] stall at {feet.x:F1},{feet.y:F1} -> {_label}");
        }
        if (_show && Time.frameCount % 6 == 0) BuildPath(g, feet);   // follow the player while the hint is up
    }

    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;

    /// Polyline for the next step of the best route from these feet. False = nothing sensible to show.
    bool BuildPath(NavGraph g, Vector2 feet)
    {
        _pts.Clear();
        var s = g.SurfaceAt(feet) ?? g.Nearest(feet);
        if (s == null || s.cost == float.MaxValue) return false;
        const float LIFT = 0.55f;   // draw at waist height, not on the floor
        Vector2 me = new Vector2(feet.x, s.y + LIFT);
        var e = s.best;
        if (e == null)
        {
            if (!s.goal) return false;
            _label = Ru ? "ФИНИШ" : "FINISH";
            _pts.Add(me); _pts.Add(new Vector2(Mathf.Clamp(g.finishX, s.x0, s.x1), s.y + LIFT));
            return Vector2.Distance(_pts[0], _pts[1]) > 0.8f;
        }
        Vector2 take = new Vector2(e.takeoffX, s.y + LIFT);
        float run = Mathf.Abs(take.x - me.x);
        if (run > 1.2f)
        {   // first get to the take-off: dots along the floor (capped so the trail stays short and readable)
            _pts.Add(me);
            float len = Mathf.Min(run, 9f);
            _pts.Add(new Vector2(me.x + Mathf.Sign(take.x - me.x) * len, take.y));
            if (run > 9f) { _label = Ru ? "СЮДА" : "THIS WAY"; return true; }
        }
        else _pts.Add(me);
        Vector2 land = new Vector2(e.landX, e.to.y + LIFT);
        Vector2 from = _pts[_pts.Count - 1];
        switch (e.kind)
        {
            case 3:   // chimney: zigzag up between the two walls, then over the lower one
            {
                _label = Ru ? "ОТ СТЕНЫ" : "WALL JUMP";
                float l = e.wallL + 0.45f, rr = e.wallR - 0.45f, y = from.y; bool left = from.x > (l + rr) * 0.5f;
                while (y < land.y - 0.5f && _pts.Count < 14) { y += 1.6f; _pts.Add(new Vector2(left ? l : rr, Mathf.Min(y, land.y + 0.6f))); left = !left; }
                _pts.Add(new Vector2((l + rr) * 0.5f + e.dir * 0.4f, land.y + 1.2f));
                _pts.Add(land);
                break;
            }
            default:
            {
                float apex;
                if (e.kind == 2) { _label = Ru ? "ДВОЙНОЙ ПРЫЖОК" : "DOUBLE JUMP"; apex = Mathf.Max(from.y, land.y) + 1.4f; }
                else if (e.kind == 1) { _label = Ru ? "ПРЫЖОК" : "JUMP"; apex = Mathf.Max(from.y, land.y) + 1.2f; }
                else { _label = land.y < from.y - 0.5f ? (Ru ? "ВНИЗ" : "DROP") : (Ru ? "СЮДА" : "THIS WAY"); apex = Mathf.Max(from.y, land.y) + 0.3f; }
                // quadratic arc through the apex
                Vector2 c = new Vector2((from.x + land.x) * 0.5f, 2f * apex - 0.5f * (from.y + land.y));
                for (int i = 1; i <= 12; i++)
                {
                    float t = i / 12f, u = 1f - t;
                    _pts.Add(u * u * from + 2f * u * t * c + t * t * land);
                }
                break;
            }
        }
        return true;
    }

    void LateUpdate()
    {
        if (Time.time - _lastTick > 0.3f) _show = false;   // round over / menu / spectate: RaceManager stopped ticking
        _alpha = Mathf.MoveTowards(_alpha, _show ? 1f : 0f, Time.deltaTime * (_show ? 3f : 5f));
        int used = 0;
        if (_alpha > 0.01f && _pts.Count >= 2)
        {
            float total = 0f;
            for (int i = 1; i < _pts.Count; i++) total += Vector2.Distance(_pts[i - 1], _pts[i]);
            float march = Opts.ReduceMotion ? 0f : (Time.time * 1.6f) % STEP;   // dots crawl toward the goal
            float d = march + 0.7f, acc = 0f; int seg = 1;
            while (d < total - 0.5f && used < MAXDOTS)
            {
                while (seg < _pts.Count - 1 && acc + Vector2.Distance(_pts[seg - 1], _pts[seg]) < d) { acc += Vector2.Distance(_pts[seg - 1], _pts[seg]); seg++; }
                float sl = Vector2.Distance(_pts[seg - 1], _pts[seg]);
                Vector2 p = sl > 0f ? Vector2.Lerp(_pts[seg - 1], _pts[seg], (d - acc) / sl) : _pts[seg];
                var sr = _dots[used++];
                sr.enabled = true;
                sr.transform.position = new Vector3(p.x, p.y, -0.3f);
                float k = d / total;   // fade in near the hero, full toward the goal
                sr.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 0.44f, k);
                var c = Gold; c.a = _alpha * Mathf.Lerp(0.45f, 1f, k); sr.color = c;
                d += STEP;
            }
            Vector2 end = _pts[_pts.Count - 1], prev = _pts[_pts.Count - 2];
            Vector2 dir = (end - prev).sqrMagnitude > 1e-4f ? (end - prev).normalized : Vector2.right;
            _arrow.enabled = true;
            float bob = Opts.ReduceMotion ? 0f : 0.12f * Mathf.Sin(Time.time * 6f);
            _arrow.transform.position = new Vector3(end.x + dir.x * bob, end.y + dir.y * bob, -0.3f);
            _arrow.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            _arrow.transform.localScale = Vector3.one * 1.15f;
            var ac = Gold; ac.a = _alpha; _arrow.color = ac;
            if (_human != null)
            {
                var hp = _human.transform.position + Vector3.up * 2.45f;
                foreach (var t in new[] { _sh, _tm })
                {
                    if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                    t.text = _label;
                }
                _tm.transform.position = new Vector3(hp.x, hp.y, -0.3f);
                _sh.transform.position = new Vector3(hp.x + 0.05f, hp.y - 0.05f, -0.29f);
                var tc = Gold; tc.a = _alpha; _tm.color = tc;
                var sc = new Color(0.07f, 0.04f, 0.12f, 0.9f * _alpha); _sh.color = sc;
            }
        }
        else
        {
            if (_arrow != null) _arrow.enabled = false;
            if (_tm != null && _tm.gameObject.activeSelf) { _tm.gameObject.SetActive(false); _sh.gameObject.SetActive(false); }
        }
        for (int i = used; i < _dots.Count; i++) if (_dots[i].enabled) _dots[i].enabled = false;
    }

    // Soft gold dot with a dark rim (reads on sky, stone and grass).
    static Sprite MakeDot()
    {
        const int S = 32;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((1f - r) / 0.12f);
                float lum = r < 0.68f ? 1f : 0.2f;
                byte v = (byte)(lum * 255);
                px[y * S + x] = new Color32(v, v, v, (byte)(a * 255));
            }
        t.SetPixels32(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
    }

    // Arrowhead pointing +X: white triangle with a dark outline.
    static Sprite MakeHead()
    {
        const int S = 64;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S, v = (y + 0.5f) / S - 0.5f;          // u 0..1 along the arrow, v -0.5..0.5
                float half = 0.46f * (1f - u);                                 // triangle half-width at u
                float inside = half - Mathf.Abs(v);                            // > 0 inside
                float tip = 0.96f - u;                                         // tip cap
                float dist = Mathf.Min(inside, Mathf.Min(tip, u - 0.08f));
                float a = Mathf.Clamp01(dist / 0.03f + 1f);
                byte l = (byte)(dist > 0.06f ? 255 : 50);
                px[y * S + x] = new Color32(l, l, l, (byte)(a * 255));
            }
        t.SetPixels32(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.35f, 0.5f), S);
    }
}
