using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// SH2 show trial 1 «Убегай от валуна»: a huge pixel-art boulder rolls along the race route behind the crowd and
/// speeds up; whoever it passes (route-wise) or crushes is knocked back to their last checkpoint (FIX1: never out).
/// Elimination is only the trial's quota at the end (16 finished / timer), like every race. The boulder lives in "route seconds" (NavGraph.Remaining):
/// T = seconds-to-finish at the boulder; a racer whose own remaining time is bigger than T has been overtaken.
/// It never runs far behind the last runner (it rolls faster to catch up), so the tail always feels it.
public class BoulderChase : MonoBehaviour
{
    public static BoulderChase Inst { get; private set; }
    static bool RU => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;

    /// is trial 1 of this match the boulder trial (full show only, built-in maps, not the bot sim / review cuts)
    public static bool WillRun(int round)
    {
        if (round != 1 || RaceManager.Mode != RaceManager.MatchMode.Elimination) return false;
        if (BotSim.Active || LevelSession.LevelToPlay != null || CaptureMode.ElimTest) return false;
        if (RaceManager.SurvivalOn || RaceManager.ClimbFinal) return false;
        if (CustomMapRace.Current != null && (CustomMapRace.Current.name == "Oni Forge" || CustomMapRace.Current.name == "Flip Courtyard" || CustomMapRace.Current.name == "Tengu Trail" || CustomMapRace.Current.name == "Hanami Shrine" || CustomMapRace.Current.name == "Oni Forge Volcano" || CustomMapRace.Current.name == "Hanami Matsuri")) return false;   // CV2 trials A / B / E have no boulder (their own rooms)
        if ((Application.absoluteURL ?? "").Contains("boulder=0")) return false;
        if ((Application.absoluteURL ?? "").Contains("boulder=1")) return true;
        // KRIS 12-28 18:3x «шар почему идёт вверх?»: the boulder trial is OUT of the show rotation until its own descent map
        // (CAVE) exists — it rolls only on Boulder Mountain started from PRACTICE (or the ?trial=C review link)
        bool boulderMap = CustomMapRace.Current != null && CustomMapRace.Current.name == "Boulder Mountain";
        return boulderMap && (TestMenu.ReturnHere || string.Equals(DefaultLevels.UrlTrial(), "C", System.StringComparison.OrdinalIgnoreCase));
    }

    public static void Begin()
    {
        Stop();
        Inst = new GameObject("Boulder").AddComponent<BoulderChase>();
    }
    public static void Stop()
    {
        if (Inst != null) { Inst.Teardown(); Destroy(Inst.gameObject); }
        Inst = null;
    }
    /// round ended with the boulder still on screen: it stops rolling and fades out (no more catches)
    public static void Halt() { if (Inst != null) Inst._halted = true; }

    bool _splashed, _splashFx; float _sinkV, _splashY;
    void Splash()
    {
        Vector2 p = _body.position;
        for (int k = 0; k < 18; k++)
            Puff(new Vector2(p.x + Random.Range(-R, R), _splashY + 0.3f), new Vector2(Random.Range(-3f, 3f), Random.Range(5f, 11f)),
                 new Color(0.65f, 0.85f, 1f, 0.9f), 0.35f, 0.9f, 0.9f, true);
        var cam = Camera.main;
        if (cam != null && OnScreen(cam, p) && Vector2.Distance(cam.transform.position, p) < 14f) { CameraFollow.Instance?.Shake(0.25f * Near(cam, p), 0.25f); Sfx.Play("bonk", 0.8f); }
    }
    /// 1 within 6 u of the camera centre, fading to 0 at 14 u
    static float Near(Camera cam, Vector2 p) => Mathf.Clamp01((14f - Vector2.Distance(cam.transform.position, p)) / 8f);
    /// any part of the stone inside the camera view
    static bool OnScreen(Camera cam, Vector2 p)
    {
        float h = cam.orthographicSize, w = h * cam.aspect; Vector2 c = cam.transform.position;
        return Mathf.Abs(p.x - c.x) < w + R && Mathf.Abs(p.y - c.y) < h + R;
    }
    const float R = 2.7f;           // world radius (racer ≈ 1.4 tall)
    const float GRACE = 2.2f;       // s after GO before it starts rolling
    const float START_BEHIND = 3.6f;// route-seconds behind the start
    const float TAIL_LEASH = 2.4f;  // never more than this behind the last runner

    readonly List<Vector2> _pts = new List<Vector2>();
    readonly List<float> _rem = new List<float>();
    float _scale = 1f;
    float _T, _t, _rate, _slow, _roll, _shakeT, _dustT, _fade = 1f, _lastX;
    bool _ready, _halted, _hurry;
    readonly Dictionary<RacePlayer, float> _behind = new Dictionary<RacePlayer, float>();
    /// FIX1 (Kris 01:28): a hit knocks the racer back to their checkpoint — not out. Until they are clearly ahead of the
    /// stone again (and at least KNOCK_SAFE s passed) it can't hit them a second time (no knock loops behind it).
    readonly Dictionary<RacePlayer, float> _knocked = new Dictionary<RacePlayer, float>();
    const float KNOCK_SAFE = 2f;
    Transform _body, _shadow; SpriteRenderer _sr, _ssr;
    AudioSource _au;
    readonly List<(SpriteRenderer sr, float t, float life, Vector2 v, float s0, float s1)> _fx = new List<(SpriteRenderer, float, float, Vector2, float, float)>();
    RectTransform _warn; Text _warnT; CanvasGroup _warnG;

    void Start()
    {
        _sr = MakeSr("stone", BoulderSprite(), 7, out _body);
        _ssr = MakeSr("shadow", PowerUp.GlowSprite(), 2, out _shadow);
        _ssr.color = new Color(0.1f, 0.05f, 0.12f, 0.45f);
        _sr.enabled = _ssr.enabled = false;
        var clip = Resources.Load<AudioClip>("Audio/rumble");
        if (clip != null)
        {
            _au = gameObject.AddComponent<AudioSource>();
            _au.clip = clip; _au.loop = true; _au.playOnAwake = false; _au.volume = 0f; _au.spatialBlend = 0f;
        }
        Debug.Log("[Boulder] trial on");
    }

    SpriteRenderer MakeSr(string n, Sprite s, int order, out Transform tr)
    {
        var go = new GameObject(n); go.transform.SetParent(transform, false); tr = go.transform;
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sortingOrder = order;
        return sr;
    }

    /// route polyline (feet level) from the start along the bots' best edges to the finish, with seconds-to-finish
    bool BuildRoute()
    {
        var g = NavGraph.Current; var rm = RaceManager.Instance;
        if (g == null || NavGraph.Building || rm == null) return false;
        Vector2 st = Vector2.zero; int n = 0;
        foreach (var p in rm.GetActivePlayers()) if (p != null && p.isActiveAndEnabled) { st += (Vector2)p.transform.position + Vector2.down * 0.5f; n++; }
        if (n == 0) return false;
        st /= n;
        // the boulder rolls on the start ground, not over the start pods: lowest reachable surface under the field
        NavGraph.Surface s = null;
        foreach (var sf in g.surfaces)
            if (sf.cost < float.MaxValue && st.x >= sf.x0 - 0.5f && st.x <= sf.x1 + 0.5f && sf.y <= st.y + 0.5f && (s == null || sf.y < s.y)) s = sf;
        if (s == null) s = g.SurfaceAt(st) ?? g.Nearest(st);
        if (s == null || s.cost == float.MaxValue) return false;
        float rs = Mathf.Max(1f, g.runSpeed);
        float x = st.x;
        // lead-in: off-screen to the left of the start
        float tx0 = s.best != null ? s.best.takeoffX : g.finishX;
        int dir0 = tx0 >= x ? 1 : -1;
        // CV2: lead-in behind the REARMOST racer too (an open start field spreads the line ~26 u: 9 u behind the average
        // put the stone on top of the back row)
        float rear = x;
        foreach (var p in rm.GetActivePlayers()) if (p != null && p.isActiveAndEnabled) rear = dir0 > 0 ? Mathf.Min(rear, p.transform.position.x) : Mathf.Max(rear, p.transform.position.x);
        float lead = dir0 > 0 ? Mathf.Min(x - 9f, rear - 7f) : Mathf.Max(x + 9f, rear + 7f);
        Add(new Vector2(lead, s.y), s.cost + Mathf.Abs(x - tx0) / rs + Mathf.Abs(x - lead) / rs);
        var seen = new HashSet<NavGraph.Surface>();
        while (s != null && seen.Add(s))
        {
            float tx = s.best != null ? s.best.takeoffX : (s.goal ? g.finishX : (s.x0 + s.x1) * 0.5f);
            Add(new Vector2(x, s.y), s.cost + Mathf.Abs(x - tx) / rs);
            Add(new Vector2(tx, s.y), s.cost);
            if (s.best == null || s.goal) break;
            x = s.best.landX; s = s.best.to;
        }
        if (_pts.Count < 3) return false;
        // start behind the LAST racer (pods / pen spread the field out), never further back than the lead-in
        float worst = _rem[0] - 9f / rs;
        foreach (var p in rm.GetActivePlayers())
        {
            if (p == null || !p.isActiveAndEnabled) continue;
            float r = g.Remaining((Vector2)p.transform.position + Vector2.down * 0.5f);
            if (r < float.MaxValue && r > worst) worst = r;
        }
        if (worst + START_BEHIND > _rem[0]) { _rem[0] = worst + START_BEHIND + 0.5f; }
        _T = worst + START_BEHIND;
        // T53: route-seconds (graph estimate) run faster than real bots on climbs (plank ladders, columns): on the v3 snake the
        // stone caught the leaders 20 s before the finish. Scale by graph time / par (bot time) — Boulder Mountain only.
        _scale = 1f;
        var lvNow = CustomMapRace.Current;
        if (lvNow != null && lvNow.name == "Boulder Mountain" && lvNow.parSeconds > 1f) _scale = Mathf.Clamp(_T / lvNow.parSeconds, 0.55f, 1f);
        // ORCH 22:4x (2) map length: on the other rotation maps (Lantern, Kappa, Onsen, Sky) the unscaled stone reached the
        // finish at ~65 s while the bot leaders need ~90 s → it then knocked the whole front back to its checkpoint again and
        // again (leaders parked at x 64-93 on Lantern / 80-112 on Kappa for 70+ s, nobody finished). Same graph→bot scale
        // for every map: par from the map, else ~1.6× the graph time (measured on C/L/R/H: real bots 1.45-1.9× slower).
        else if (lvNow != null) _scale = Mathf.Clamp(_T / (lvNow.parSeconds > 1f ? lvNow.parSeconds : _T * 1.6f), 0.55f, 1f);
        Debug.Log($"[Boulder] scale={_scale:F2} route {_pts.Count} pts, start T={_T:F1} worst={worst:F1} lead={_rem[0]:F1}, finish at {_pts[_pts.Count - 1].x:F1},{_pts[_pts.Count - 1].y:F1}");
        return true;
    }
    void Add(Vector2 p, float r)
    {
        if (_rem.Count > 0) r = Mathf.Min(r, _rem[_rem.Count - 1]);   // keep it monotone (the boulder never rolls back)
        _pts.Add(p); _rem.Add(r);
    }
    Vector2 PointAt(float T)
    {
        if (T >= _rem[0]) return _pts[0];
        for (int i = 1; i < _pts.Count; i++)
            if (T >= _rem[i])
            {
                float span = _rem[i - 1] - _rem[i];
                float k = span > 1e-4f ? (_rem[i - 1] - T) / span : 1f;
                Vector2 a = _pts[i - 1], b = _pts[i];
                float dy = b.y - a.y;
                // drops fall (accelerating), climbs hop up then glide — a straight diagonal looked like floating
                float ky = dy < -0.3f ? k * k : dy > 0.3f ? Mathf.Sqrt(k) : k;
                return new Vector2(Mathf.Lerp(a.x, b.x, k), a.y + dy * ky);
            }
        return _pts[_pts.Count - 1];
    }

    void Update()
    {
        var rm = RaceManager.Instance; var g = NavGraph.Current;
        if (!_ready) { if (RaceManager.GateClosed || RaceManager.FeetLocked || !(_ready = BuildRoute())) return; _sr.enabled = _ssr.enabled = true; _lastX = PointAt(_T).x; if (_au != null) _au.Play(); }
        float dt = Time.deltaTime;
        if (!RaceManager.GateClosed && !RaceManager.FeetLocked) _t += dt;   // the clock starts when the start gate opens
        if (_halted || rm == null || !rm.IsRacing)
        {
            if (_splashed)
            {   // CV2: it rolled off the wing-gate ledge → falls into the water, sinks
                _sinkV += 30f * dt;
                _body.position += new Vector3(2.5f * dt, -_sinkV * dt, 0f);
                _body.localRotation = Quaternion.Euler(0, 0, _roll -= 120f * dt);
                if (_ssr != null) _ssr.enabled = false;
                if (!_splashFx && _body.position.y < _splashY) { _splashFx = true; Splash(); }
            }
            _fade = Mathf.MoveTowards(_fade, 0f, dt * 1.2f);
            _sr.color = new Color(1, 1, 1, _fade); _ssr.color = new Color(0.1f, 0.05f, 0.12f, 0.45f * _fade);
            if (_au != null) _au.volume = Mathf.MoveTowards(_au.volume, 0f, dt);
            if (_warnG != null) _warnG.alpha = 0f;
            TickFx(dt);
            return;
        }

        // ── speed: slow start, ramps up; rolls faster when it fell behind the tail; short "crunch" pause after a catch
        var alive = rm.GetActivePlayers();
        float tail = float.MinValue; RacePlayer human = null; float humRem = float.MaxValue;
        foreach (var p in alive)
        {
            if (p == null || !p.isActiveAndEnabled || p.hasFinished || rm.IsCaught(p)) continue;
            float r = Rem(p, g);
            if (p.isHuman) { human = p; humRem = r; }
            if (r < float.MaxValue && r > tail) tail = r;
        }
        if (_t > GRACE)
        {
            float k = Mathf.Clamp01((_t - GRACE) / 50f);
            _rate = Mathf.Lerp(0.62f, 1.05f, k);
            if (tail > float.MinValue && _T > tail + TAIL_LEASH) _rate *= Mathf.Lerp(1.3f, 1.9f, Mathf.Clamp01((_T - tail - TAIL_LEASH) / 6f));
            if (_hurry) _rate *= 1.6f;
            if (_slow > 0f) { _slow -= dt; _rate *= 0.35f; }
            _T = Mathf.Max(0f, _T - _rate * _scale * dt);
            // ORCH 22:4x (2): the stone rolled into the finish → it stops there (it used to sit on the line and knock
            // everybody still running back to the checkpoint for the rest of the round)
            if (_T <= 0f) { _halted = true; Debug.Log($"[Boulder] reached the finish t={_t:F1} — stops"); }
        }

        // ── catches: overtaken on the route for 0.2 s, or crushed by the stone itself
        Vector2 at = PointAt(_T), c = at + Vector2.up * R;
        // CV2: crates in its way burst into splinters; a wing gate's water stops it (it can't fly) — «ПЛЮХ!»
        if (TrialCrate.All.Count > 0) TrialCrate.SmashNear(c, R);
        if (WingGate.All.Count > 0 && WingGate.OverWater(at.x))
        {
            _splashed = true; _halted = true; _sinkV = 0f; _splashY = at.y - 1.6f;
            Debug.Log($"[Boulder] fell into the water at x={at.x:F1}");
            return;
        }
        for (int i = alive.Count - 1; i >= 0 && _t > GRACE + 0.8f; i--)
        {
            var p = alive[i];
            if (p == null || !p.isActiveAndEnabled || p.hasFinished || rm.IsCaught(p)) continue;
            Vector2 pp = p.transform.position;
            float r = Rem(p, g);
            bool crushed = (pp - c).sqrMagnitude < (R + 0.15f) * (R + 0.15f);
            // overtaken on the route: only when the stone is right there, or long past you (no catches from off-screen)
            bool over = r < float.MaxValue && r > _T + 0.15f && ((pp - c).sqrMagnitude < (R + 5f) * (R + 5f) || (r > _T + 2.5f && !Airborne(p)));   // ropes/ziplines/wind: only when it's right there
            if (_knocked.TryGetValue(p, out var kt))
            {   // behind the stone after a knock: free until ahead of it by 1 route-second
                bool clear = (pp - c).sqrMagnitude > (R + 2.5f) * (R + 2.5f);
                if (_t - kt > KNOCK_SAFE && r < _T - 1f && clear) _knocked.Remove(p);
                else { _behind[p] = 0f; continue; }
            }
            float b = _behind.TryGetValue(p, out var bb) ? bb : 0f;
            b = over || crushed ? b + dt : 0f; _behind[p] = b;
            if (crushed || b > 0.2f)
            {
                if (p.isHuman || _log) Debug.Log($"[BoulderHit] {p.name} {(crushed ? "crushed" : "overtaken")} dist={Vector2.Distance(pp, c) - R:F1} rem={r:F1} T={_T:F1} air={_air.Contains(p)}");
                _behind[p] = 0f; _knocked[p] = _t; Catch(p, pp);
            }
            if (!isActiveAndEnabled) return;
        }

        // ── visuals
        float dx = at.x - _lastX; _lastX = at.x;
        _roll -= dx / R * Mathf.Rad2Deg;
        _body.position = new Vector3(c.x, c.y, -0.3f);
        _body.localRotation = Quaternion.Euler(0, 0, _roll);
        float bob = Mathf.Abs(Mathf.Sin(_t * 9f)) * 0.04f;
        _body.position += Vector3.up * bob;
        float sc = R * 2f / (_sr.sprite.rect.width / _sr.sprite.pixelsPerUnit);
        _body.localScale = new Vector3(sc, sc, 1f);
        _shadow.position = new Vector3(at.x, at.y + 0.05f, -0.1f);
        _shadow.localScale = new Vector3(R * 1.9f, 0.55f, 1f);
        _dustT -= dt;
        if (_dustT <= 0f && Mathf.Abs(dx) > 0.004f && !Opts.ReduceMotion)
        {
            _dustT = 0.05f;
            float back = dx > 0 ? -1f : 1f;
            Puff(new Vector2(at.x + back * R * 0.55f + Random.Range(-0.3f, 0.3f), at.y + 0.15f),
                 new Vector2(back * Random.Range(0.6f, 1.6f), Random.Range(0.5f, 1.3f)), new Color(0.86f, 0.78f, 0.68f, 0.7f), 0.5f, 1.5f, 0.75f);
        }
        TickFx(dt);

        var cam = Camera.main;
        float near = 0f;
        if (cam != null)
        {
            float d = Vector2.Distance(cam.transform.position, c);
            near = Mathf.Clamp01(1f - d / 18f);   // rumble volume only
            // KRIS 12-28 18:3x «из-за него шатается всё бесконечно, даже если я далеко»: shake only by proximity (full within 6 u,
            // zero by 14 u), only while the stone is on screen, and as short thumps (one per roll beat) — never a continuous tremor
            _shakeT -= dt;
            float sh = OnScreen(cam, c) ? Near(cam, c) : 0f;
            if (sh > 0f && _shakeT <= 0f && Mathf.Abs(dx) > 0.004f) { _shakeT = 0.85f; CameraFollow.Instance?.Shake(0.05f + 0.10f * sh * sh, 0.14f); }
        }
        if (_au != null) _au.volume = Opts.Get("s_sfx") == 0 ? 0f : Opts.Pct("s_sfx") * (0.12f + 0.75f * near);
        Warn(cam, c, human, humRem);
    }

    /// BAG2 (Kris 01:34 «прыгаю и умираю в воздухе»): NavGraph.Remaining of an AIRBORNE point snaps to whatever surface
    /// is nearest at that height (Nearest looks only 3 u down) — a high jump/double jump read as «far behind on the route»
    /// and the «overtaken» rule hit you in mid-air from anywhere. Route progress now only updates while the feet are on a
    /// surface; in the air the last grounded value is kept.
    readonly Dictionary<RacePlayer, float> _remOf = new Dictionary<RacePlayer, float>();
    readonly HashSet<RacePlayer> _air = new HashSet<RacePlayer>(), _spikeLogged = new HashSet<RacePlayer>();
    readonly Dictionary<RacePlayer, float> _airT = new Dictionary<RacePlayer, float>();
    /// long airtime (wall cling, rope, zipline, wind shaft) stops shielding from the «long past you» rule after this
    bool Airborne(RacePlayer p) => _air.Contains(p) && _airT.TryGetValue(p, out var t0) && Time.time - t0 < 3f;
    static bool? __log_u; static bool _log => __log_u ??= (Application.absoluteURL ?? "").Contains("deathlog=1");   // lazy: a static initializer reading absoluteURL throws inside the editor serializer (broke level0 on iOS)
    float Rem(RacePlayer p, NavGraph g)
    {
        if (g == null) return float.MaxValue;
        Vector2 feet = (Vector2)p.transform.position + Vector2.down * 0.5f;
        if (g.SurfaceAt(feet) != null)
        {
            _air.Remove(p);
            float r = g.Remaining(feet);
            if (r < float.MaxValue) _remOf[p] = r;
            return r;
        }
        if (_air.Add(p)) _airT[p] = Time.time;
        float keep = _remOf.TryGetValue(p, out var last) ? last : float.MaxValue;
        if (_log && _ready && !_spikeLogged.Contains(p))
        {   // review aid: how the old code would have read this mid-air point
            float raw = g.Remaining(feet);
            if (raw < float.MaxValue && raw > _T + 2.5f && keep <= _T + 2.5f) { _spikeLogged.Add(p); Debug.Log($"[BAG2] {p.name} mid-air spike raw={raw:F1} kept={keep:F1} T={_T:F1} (old code = hit)"); }
        }
        return keep;
    }

    void Catch(RacePlayer p, Vector2 pp)
    {
        var rm = RaceManager.Instance;
        // (no crunch pause any more: knocked racers respawn on their checkpoint and the stone must roll on past it)
        for (int k = 0; k < 10; k++)   // stone chips + a dust burst
            Puff(pp + Random.insideUnitCircle * 0.4f, new Vector2(Random.Range(-2.5f, 3.5f), Random.Range(2f, 6f)),
                 k < 6 ? new Color(0.42f, 0.36f, 0.45f, 1f) : new Color(0.9f, 0.82f, 0.72f, 0.8f), k < 6 ? 0.18f : 0.6f, k < 6 ? 0.12f : 1.6f, 0.7f, k < 6);
        var cam = Camera.main;
        if (cam != null && OnScreen(cam, pp) && Vector2.Distance(cam.transform.position, pp) < 14f) { CameraFollow.Instance?.Shake(0.28f * Near(cam, pp), 0.22f); Sfx.Play("bonk", 0.9f); }
        if (p.isHuman) Haptics.Buzz(2);
        rm?.BoulderCatch(p);
    }

    // ── off-screen warning on the left/right edge: «ВАЛУН · 2.4 с» (route seconds to you), pulses faster when close
    void Warn(Camera cam, Vector2 c, RacePlayer human, float humRem)
    {
        if (cam == null || human == null || humRem == float.MaxValue) { if (_warnG != null) _warnG.alpha = 0f; return; }
        Vector3 vp = cam.WorldToViewportPoint(c);
        bool off = vp.x < -0.02f || vp.x > 1.02f;
        float gap = _T - humRem;
        if (!off || gap > 9f || gap < 0f || _knocked.ContainsKey(human)) { if (_warnG != null) _warnG.alpha = Mathf.MoveTowards(_warnG.alpha, 0f, Time.deltaTime * 4f); return; }
        if (_warn == null && !BuildWarn()) return;
        bool left = vp.x < 0.5f;
        _warn.anchorMin = _warn.anchorMax = _warn.pivot = new Vector2(left ? 0f : 1f, 0.5f);
        _warn.anchoredPosition = new Vector2(left ? 24f : -24f, Mathf.Clamp((vp.y - 0.5f) * 600f, -160f, 160f));
        _warnT.text = (RU ? "ВАЛУН  " : "BOULDER  ") + Mathf.Max(0f, gap).ToString("0.0") + (RU ? " с" : " s");
        float urg = Mathf.Clamp01(1f - gap / 6f);
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * Mathf.Lerp(4f, 16f, urg));
        _warnG.alpha = Opts.ReduceMotion ? 1f : pulse;
    }
    bool BuildWarn()
    {
        var ui = UIManager.Instance; if (ui == null || ui.hudRoot == null) return false;
        var go = new GameObject("BoulderWarn", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        _warn = (RectTransform)go.transform; _warn.SetParent(ui.hudRoot.transform, false);
        _warn.sizeDelta = new Vector2(250, 56);
        var img = go.GetComponent<Image>(); img.sprite = UIKit.Round(); img.type = Image.Type.Sliced; img.raycastTarget = false;
        img.color = new Color(0.78f, 0.12f, 0.22f, 0.92f);
        _warnG = go.GetComponent<CanvasGroup>(); _warnG.alpha = 0f; _warnG.blocksRaycasts = false;
        var ico = new GameObject("ico", typeof(RectTransform), typeof(Image));
        var ir = (RectTransform)ico.transform; ir.SetParent(_warn, false);
        ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0, 0.5f); ir.anchoredPosition = new Vector2(8, 0); ir.sizeDelta = new Vector2(44, 44);
        var ii = ico.GetComponent<Image>(); ii.sprite = BoulderSprite(); ii.preserveAspect = true; ii.raycastTarget = false;
        var tg = new GameObject("T", typeof(RectTransform), typeof(Text));
        var tr = (RectTransform)tg.transform; tr.SetParent(_warn, false);
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(58, 0); tr.offsetMax = new Vector2(-10, 0);
        _warnT = tg.GetComponent<Text>();
        _warnT.font = ui.timerText != null ? ui.timerText.font : UIKit.Font();
        _warnT.fontSize = 28; _warnT.fontStyle = FontStyle.Italic; _warnT.color = Color.white; _warnT.alignment = TextAnchor.MiddleLeft;
        _warnT.raycastTarget = false; _warnT.horizontalOverflow = HorizontalWrapMode.Overflow;
        var sh = tg.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.55f); sh.effectDistance = new Vector2(0, -2);
        return true;
    }

    // ── tiny particle pool (dust puffs, stone chips)
    void Puff(Vector2 at, Vector2 v, Color col, float s0, float s1, float life, bool chip = false)
    {
        SpriteRenderer sr = null;
        for (int i = 0; i < _fx.Count; i++) if (!_fx[i].sr.enabled) { sr = _fx[i].sr; _fx.RemoveAt(i); break; }
        if (sr == null)
        {
            if (_fx.Count > 60) return;
            var go = new GameObject("fx"); go.transform.SetParent(transform, false);
            sr = go.AddComponent<SpriteRenderer>();
        }
        sr.sprite = chip ? Chip() : PowerUp.GlowSprite();
        sr.sortingOrder = chip ? 9 : 8; sr.color = col; sr.enabled = true;
        sr.transform.position = new Vector3(at.x, at.y, -0.35f);
        sr.transform.localScale = Vector3.one * s0;
        sr.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        _fx.Add((sr, 0f, life, v, s0, s1));
    }
    void TickFx(float dt)
    {
        for (int i = 0; i < _fx.Count; i++)
        {
            var f = _fx[i]; if (!f.sr.enabled) continue;
            f.t += dt;
            if (f.t >= f.life) { f.sr.enabled = false; _fx[i] = f; continue; }
            bool chip = f.s1 < f.s0;
            if (chip) f.v.y -= 22f * dt; else f.v *= 1f - 2.5f * dt;
            f.sr.transform.position += (Vector3)(f.v * dt);
            float k = f.t / f.life;
            f.sr.transform.localScale = Vector3.one * Mathf.Lerp(f.s0, chip ? f.s0 : f.s1, k);
            var col = f.sr.color; col.a = (chip ? 1f : 0.7f) * (1f - k * k); f.sr.color = col;
            _fx[i] = f;
        }
    }

    void Teardown()
    {
        if (_warn != null) Destroy(_warn.gameObject);
    }
    void OnDestroy() { Teardown(); if (Inst == this) Inst = null; }

    // ── art: original pixel-art boulder (96 px, point filtered): faceted plum-grey stone, cracks, a red lacquer rope
    //    band with two white paper tags. Generated once; it rotates as it rolls so the band shows the spin.
    static Sprite _spr, _chip;
    public static Sprite BoulderSprite()
    {
        if (_spr != null) return _spr;
        const int N = 96; float rad = 45.5f, cx = 47.5f, cy = 47.5f;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        var rnd = new System.Random(7);
        Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
        Color32[] stone = { C(44, 34, 52), C(70, 58, 80), C(98, 86, 106), C(132, 120, 138), C(170, 160, 172) };
        Color32[] red = { C(92, 16, 30), C(150, 26, 44), C(200, 40, 60), C(236, 92, 104) };
        Color32 outline = C(28, 18, 34), paper = C(246, 238, 226), paperS = C(206, 194, 186), crack = C(36, 26, 44);
        // facet field: Voronoi cells give a chiselled look
        var seeds = new Vector2[22]; var seedV = new float[22];
        for (int i = 0; i < seeds.Length; i++) { seeds[i] = new Vector2((float)rnd.NextDouble() * N, (float)rnd.NextDouble() * N); seedV[i] = (float)rnd.NextDouble() * 0.9f - 0.45f; }
        Vector3 L = new Vector3(-0.55f, 0.6f, 0.58f).normalized;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x - cx) / rad, dy = (y - cy) / rad, d2 = dx * dx + dy * dy;
                int idx = y * N + x;
                if (d2 > 1f) { px[idx] = new Color32(0, 0, 0, 0); continue; }
                if (d2 > 0.93f) { px[idx] = outline; continue; }
                float nz = Mathf.Sqrt(1f - d2);
                float lit = Vector3.Dot(new Vector3(dx, dy, nz), L);
                int best = 0; float bd = float.MaxValue, bd2 = float.MaxValue;
                for (int i = 0; i < seeds.Length; i++)
                {
                    float sd = (seeds[i] - new Vector2(x, y)).sqrMagnitude;
                    if (sd < bd) { bd2 = bd; bd = sd; best = i; } else if (sd < bd2) bd2 = sd;
                }
                float v = lit * 0.75f + seedV[best] * 0.55f + 0.25f;
                bool edge = Mathf.Sqrt(bd2) - Mathf.Sqrt(bd) < 1.1f;
                int band = Mathf.Clamp(Mathf.FloorToInt(v * 4.2f), 0, 4);
                if (edge) band = Mathf.Max(0, band - 2);
                Color32 col = stone[band];
                // rope band across the middle, twisted stripes
                float by = y - cy;
                if (Mathf.Abs(by) < 6.5f)
                {
                    int rb = Mathf.Clamp(Mathf.FloorToInt((lit * 0.8f + 0.35f) * 3.6f), 0, 3);
                    if (((x + (int)by * 2) & 7) < 2) rb = Mathf.Max(0, rb - 1);
                    if (Mathf.Abs(by) > 5f) rb = 0;
                    col = red[rb];
                }
                px[idx] = col;
            }
        // cracks: short random walks
        for (int k = 0; k < 6; k++)
        {
            float x = 20 + rnd.Next(56), y = 20 + rnd.Next(56); float a = (float)rnd.NextDouble() * 6.28f;
            for (int s = 0; s < 14; s++)
            {
                a += ((float)rnd.NextDouble() - 0.5f) * 1.2f; x += Mathf.Cos(a); y += Mathf.Sin(a);
                int ix = Mathf.RoundToInt(x), iy = Mathf.RoundToInt(y);
                if (ix < 0 || iy < 0 || ix >= N || iy >= N) break;
                float ddx = (ix - cx) / rad, ddy = (iy - cy) / rad; if (ddx * ddx + ddy * ddy > 0.85f) break;
                if (Mathf.Abs(iy - cy) < 7f) continue;
                px[iy * N + ix] = crack;
            }
        }
        // two paper zigzag tags hanging from the band (below it in texture space = y < cy)
        foreach (int tx in new[] { 64 })
            for (int s = 0; s < 18; s++)
            {
                int iy = (int)cy - 7 - s; int seg = s / 4; int off = (seg & 1) == 0 ? 0 : 3;
                for (int w = 0; w < 5; w++)
                {
                    int ix = tx + off + w - 2; if (ix < 0 || ix >= N || iy < 0) continue;
                    float ddx = (ix - cx) / rad, ddy = (iy - cy) / rad; if (ddx * ddx + ddy * ddy > 0.9f) continue;
                    px[iy * N + ix] = w == 4 ? paperS : paper;
                }
            }
        tex.SetPixels32(px); tex.Apply(false, true);
        _spr = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 24f);
        return _spr;
    }
    static Sprite Chip()
    {
        if (_chip != null) return _chip;
        var t = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var c = new Color32[16]; for (int i = 0; i < 16; i++) c[i] = new Color32(255, 255, 255, (byte)(i == 0 || i == 15 ? 0 : 255));
        t.SetPixels32(c); t.Apply(false, true);
        _chip = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        return _chip;
    }
}
