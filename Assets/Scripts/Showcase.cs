using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// KRIS 12-29 16:4x … 17:0x — HERO SHOWCASE, a standing animation test (re-record after every animation change):
///   ?trial=T&showcase=all&hero=N   [&skin=<outfit name|index>] [&item=<weapon set id>] [&items=stick,fan,hammer,thrown]
///   showcase=1 = the move cycle only (empty hands, then every item class), 2 = the LIVE RUN only (KRIS 16:4x-b: heavy and
///   light dummy with fists and a stick, three bots of other heroes walk in — he hits them, they hit him, dash through,
///   jump strike, comet — then power-ups and parkour), all = both back to back.
/// On the test map «Полигон» (trial T, tools/polygon_map.py; the ring G works for part 1 too) a script drives the HUMAN
/// hero through TouchInput (the same path as a finger: nothing is faked, every move is the real mechanic) through a fixed
/// scenario, with a big Russian / English caption of the current action and the camera zoomed 2x on the hero:
///   spawn → idle → run → jumps → air attack both ways → dash + brake → comet → hits x1 x2 x3 → the full string →
///   hit, turn, hit → then for EVERY item class in WeaponDefs (picked from its armory pedestal): the same cycle with the
///   item in the hand, strikes until it breaks → power-ups (every PowerUp / coin on the map) → parkour (steps, gap,
///   trampoline, wall kicks, laser gate, flow loop) → the «КОНЕЦ» card.
/// Console: "[Showcase] CAP <s> | <text>" on every caption (tools/showcase_rec.js turns them into the chapters file),
/// "[Showcase] DONE" at the end. Waits are position- or state-based where it matters, so a slow frame does not derail it.
/// Items are iterated from the tables (WeaponDefs.CLS + the pedestals found on the map), never a hard-coded list.
[DefaultExecutionOrder(-40)]   // after TouchControlsOverlay (-50) publishes its input, before PlayerController reads it
public class Showcase : MonoBehaviour
{
    public static bool Running;
    static string _part = "", _items = "";

    /// value of URL parameter `key` (null when absent) — matched on a ?/& boundary, so "item" never matches "items"
    public static string Arg(string url, string key)
    {
        if (string.IsNullOrEmpty(url)) return null;
        int from = 0;
        while (true)
        {
            int i = url.IndexOf(key + "=", from, System.StringComparison.Ordinal);
            if (i < 0) return null;
            if (i > 0 && (url[i - 1] == '?' || url[i - 1] == '&'))
            {
                int s = i + key.Length + 1, e = url.IndexOfAny(new[] { '&', '#' }, s);
                return url.Substring(s, (e < 0 ? url.Length : e) - s);
            }
            from = i + 1;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Pre()
    {
        string u = Application.absoluteURL ?? "";
        Skins.SessionFromUrl(Arg(u, "skin"));   // &skin= works on any review link
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        string u = Application.absoluteURL ?? "";
        string p = Arg(u, "showcase");
        if (string.IsNullOrEmpty(p)) return;
        _part = p; _items = Arg(u, "items") ?? "";
        var go = new GameObject("Showcase"); DontDestroyOnLoad(go); go.AddComponent<Showcase>();
    }

    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    static string L(string en, string ru) => Ru ? ru : en;
    static readonly string[] HERO_RU = { "РЭН", "ХАНА", "ГОРО", "ЮКИ", "КЭНДЗИ" };

    float _doneFor = -999f, _t0; IEnumerator _seq;
    RacerBody _h; PlayerController _pc; Rigidbody2D _rb; RacerAttack _ra; CharacterRunner _cr;
    bool _L, _R, _held, _jd, _ju, _dd, _ad;
    // stage marks (from the map objects)
    float _SL, _SR, _hitX; TrainingDummy _roly;
    bool _polygon;

    void Update()
    {
        float t0 = RacerAttack.RaceStartT;
        if (_seq == null && t0 > 0f && t0 != _doneFor && Time.time - t0 >= 0.4f && RaceManager.Instance != null && RaceManager.Instance.IsRacing)
        {
            _doneFor = t0; _h = null;
            foreach (var o in RacerBody.All) if (o != null && o.IsHuman) _h = o;
            if (_h != null && Bind()) { _seq = Run(); Running = true; _t0 = Time.time; }
        }
        if (_seq == null) return;
        if (_h == null || _rb == null) { Stop(); return; }
        if (_brawl) foreach (var q in _bots) if (q.ai != null) q.ai.ShowPoke = _rb.position.x < SPAR_HOME + 1.6f;   // knocked off the floor: they let him walk back
        _jd = _ju = _dd = _ad = false;
        if (!Step()) { _seq = null; _stack.Clear(); _L = _R = _held = false; }
        TouchInput.moveLeft = _L; TouchInput.moveRight = _R; TouchInput.jumpHeld = _held;
        TouchInput.jumpDown = _jd; TouchInput.jumpUp = _ju; TouchInput.dashDown = _dd; TouchInput.dashHeld = false;
        TouchInput.attackDown = _ad; TouchInput.attackHeld = false; TouchInput.skillDown = false;
    }
    void Stop()
    {
        _seq = null; _stack.Clear(); Running = false; BotsOff(false);
        TouchInput.moveLeft = TouchInput.moveRight = TouchInput.jumpHeld = TouchInput.jumpDown = TouchInput.attackDown = TouchInput.dashDown = false;
        CamOff();
    }
    void OnDestroy() { Running = false; BotsOff(false); CamOff(); }

    bool Bind()
    {
        { string u = Application.absoluteURL ?? ""; float bw;   // KRIS 12-30 03:5x: &bw=1.09 widens the human hero only; &zoom=game keeps the normal race camera
          if (float.TryParse(Arg(u, "bw") ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out bw) && bw > 0.5f && bw < 2f) { CharacterRunner.WidthFor = _h.transform; CharacterRunner.WidthMul = bw; Debug.Log("[Showcase] WIDTH " + bw); }
          _gameZoom = Arg(u, "zoom") == "game"; }
        _pc = _h.GetComponent<PlayerController>(); _rb = _h.Rb; _ra = _h.GetComponent<RacerAttack>(); _cr = _h.GetComponent<CharacterRunner>();
        if (_pc == null || _rb == null || _ra == null) { Debug.Log("[Showcase] no human controller"); return false; }
        _roly = null; TrainingDummy any = null;
        foreach (var d in TrainingDummy.All) { if (d == null) continue; if (any == null || d.Body.center.x < any.Body.center.x) any = d; if (d.variant == TrainingDummy.Roly) _roly = d; }
        if (_roly == null) _roly = any;
        if (_roly == null) { Debug.Log("[Showcase] this map has no training dummy - use ?trial=T"); return false; }
        float pedMax = float.NegativeInfinity;
        foreach (var w in WeaponPickup.All) if (w != null && w.armory && w.transform.position.x < _roly.Body.center.x) pedMax = Mathf.Max(pedMax, w.transform.position.x);
        _SR = _roly.Body.center.x - 2.6f;
        _SL = float.IsNegativeInfinity(pedMax) ? _SR - 8.5f : Mathf.Max(pedMax + 2.6f, _SR - 9f);
        _hitX = _roly.Body.center.x - 1.5f;
        _polygon = CustomMapRace.Current != null && CustomMapRace.Current.name == "Proving Ground";
        return true;
    }

    // nested IEnumerators run inline, one frame per plain yield (same manual stepper as JumpLab)
    readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
    bool Step()
    {
        if (_stack.Count == 0) _stack.Push(_seq);
        while (_stack.Count > 0)
        {
            var top = _stack.Peek();
            if (!top.MoveNext()) { _stack.Pop(); continue; }
            if (top.Current is IEnumerator sub) { _stack.Push(sub); continue; }
            return true;
        }
        return false;
    }

    // ── camera: 2x zoom on the hero, no bob on ordinary jumps ─────────────────────────────────────
    float _camSaved = -1f, _gy, _camSize = 3.7f, _camDx, _camDxT; bool _camOn;
    bool _gameZoom;
    void CamOn()
    {
        if (_camOn || _gameZoom) return;
        _camOn = true; _camSaved = CameraFollow.ArenaMinSize; _gy = _rb.position.y;
        CameraFollow.ArenaFrame = CamRect;
    }
    void CamOff()
    {
        if (!_camOn) return;
        _camOn = false;
        if (CameraFollow.ArenaFrame == (System.Func<Rect>)CamRect) CameraFollow.ArenaFrame = null;
        if (_camSaved > 0f) CameraFollow.ArenaMinSize = _camSaved;
    }
    Rect CamRect()
    {
        CameraFollow.ArenaMinSize = _camSize;
        if (_rb == null) return new Rect(0, 0, 1, 1);
        Vector2 p = _rb.position;
        if (_pc != null && _pc.IsGrounded) _gy = Mathf.Lerp(_gy, p.y, 1f - Mathf.Exp(-6f * Time.deltaTime));
        float cy = _gy + _camSize * 0.27f + Mathf.Max(0f, p.y - _gy - _camSize * 0.95f) + Mathf.Min(0f, p.y - _gy);
        _camDx = Mathf.Lerp(_camDx, _camDxT, 1f - Mathf.Exp(-3f * Time.deltaTime));   // sparring: the frame sits between the hero and the bots
        return new Rect(p.x + _camDx - 0.5f, cy - 0.5f, 1f, 1f);
    }

    // ── caption ───────────────────────────────────────────────────────────────────────────────────
    Canvas _cv; Text _cap, _sec, _endT; Image _capBg, _end; string _section = "";
    void BuildUi()
    {
        var cgo = new GameObject("ShowcaseCanvas", typeof(RectTransform)); cgo.transform.SetParent(transform, false);
        _cv = cgo.AddComponent<Canvas>(); _cv.renderMode = RenderMode.ScreenSpaceOverlay; _cv.sortingOrder = 230;
        var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
        var bar = Rt("Bar", cgo.transform); bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f); bar.pivot = new Vector2(0.5f, 0f);
        bar.sizeDelta = new Vector2(1240, 150); bar.anchoredPosition = new Vector2(0, 26);
        _capBg = bar.gameObject.AddComponent<Image>(); _capBg.color = new Color(0.043f, 0.055f, 0.082f, 0.9f); _capBg.raycastTarget = false;
        var stripe = Rt("Stripe", bar); stripe.anchorMin = new Vector2(0, 0); stripe.anchorMax = new Vector2(0, 1); stripe.pivot = new Vector2(0, 0.5f);
        stripe.offsetMin = new Vector2(0, 0); stripe.offsetMax = new Vector2(10, 0);
        stripe.gameObject.AddComponent<Image>().color = new Color(1f, 0.82f, 0.23f, 1f);
        _sec = Txt(bar, 30, new Color(1f, 0.82f, 0.23f), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -52), new Vector2(0, -8));
        _cap = Txt(bar, 62, Color.white, new Vector2(0, 0), new Vector2(1, 1), new Vector2(20, 6), new Vector2(-20, -46));
        
        var end = Rt("End", cgo.transform); end.anchorMin = Vector2.zero; end.anchorMax = Vector2.one; end.offsetMin = end.offsetMax = Vector2.zero;
        _end = end.gameObject.AddComponent<Image>(); _end.color = new Color(0.043f, 0.055f, 0.082f, 0f); _end.raycastTarget = false;
        _endT = Txt(end, 150, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        _end.gameObject.SetActive(false);
    }
    static RectTransform Rt(string n, Transform parent)
    {
        var go = new GameObject(n, typeof(RectTransform)); go.transform.SetParent(parent, false); return (RectTransform)go.transform;
    }
    static Text Txt(RectTransform parent, int size, Color c, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
    {
        var r = Rt("T", parent); r.anchorMin = amin; r.anchorMax = amax; r.offsetMin = omin; r.offsetMax = omax;
        var t = r.gameObject.AddComponent<Text>(); t.font = UIKit.Font(); t.fontSize = size; t.fontStyle = FontStyle.Bold; t.color = c;
        t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
    void Section(string s) { _section = s; if (_sec != null) _sec.text = s; }
    void Cap(string en, string ru)
    {
        string s = L(en, ru);
        if (_cap != null) _cap.text = s;
        Debug.Log($"[Showcase] CAP {Time.time - _t0:F2} | {(_section.Length > 0 ? _section + " — " : "")}{s}");
    }

    // ── input helpers ─────────────────────────────────────────────────────────────────────────────
    float X => _rb.position.x; float Y => _rb.position.y;
    IEnumerator Wait(float s) { float t = Time.time; while (Time.time - t < s) yield return null; }
    IEnumerator Ground(float max = 3f)
    {
        float t = Time.time; yield return null; yield return null;
        while (!_pc.IsGrounded && Time.time - t < max) yield return null;
    }
    IEnumerator RunTo(float x, float max = 7f)
    {
        float t = Time.time; int d = x > X ? 1 : -1;
        while ((x - X) * d > 0.1f && Time.time - t < max) { _R = d > 0; _L = d < 0; yield return null; }
        _L = _R = false;
        float t2 = Time.time; while (Mathf.Abs(_rb.linearVelocity.x) > 0.4f && Time.time - t2 < 0.6f) yield return null;
    }
    /// arrive at x while moving in direction d (so the hero ends up FACING d)
    IEnumerator Approach(float x, int d)
    {
        if ((x - X) * d < 0.9f) yield return RunTo(x - d * 1.5f);
        yield return RunTo(x);
    }
    IEnumerator Face(int d)
    {
        if (Mathf.Sign(_pc.Facing) == d) yield break;
        _R = d > 0; _L = d < 0; yield return null; yield return null; _L = _R = false; yield return null;
    }
    IEnumerator Jump(float hold)
    {
        _jd = true; _held = true; yield return null;
        float t = Time.time; while (Time.time - t < hold) yield return null;
        _held = false; _ju = true; yield return null;
    }
    IEnumerator JumpLand(float hold) { yield return Jump(hold); yield return Ground(); }
    IEnumerator Presses(int n, float gap)
    {
        for (int i = 0; i < n; i++) { _ad = true; yield return null; yield return Wait(gap); }
    }
    /// until the attack machine is idle again
    IEnumerator Idle(float max = 3.5f)
    {
        float t = Time.time; yield return Wait(0.12f);
        while (_ra.Busy && Time.time - t < max) yield return null;
    }
    /// standing jump facing d, the attack at the apex (dive kick / air swing / air throw)
    IEnumerator AirAttack(int d)
    {
        yield return Face(d);
        _jd = true; _held = true; yield return null;
        float t = Time.time;
        while (Time.time - t < 0.9f && (Time.time - t < 0.12f || _rb.linearVelocity.y > 2.5f)) yield return null;
        _held = false; _ju = true; _ad = true; _R = d > 0; _L = d < 0; yield return null;   // forward held through the dive
        yield return Ground(); _L = _R = false; yield return Idle();
    }
    void Fallback(string what, float x, float y)
    {
        Debug.Log($"[Showcase] FALLBACK {what} at ({X:F1},{Y:F1}) -> ({x:F1},{y:F1})");
        _rb.position = new Vector2(x, y); _rb.linearVelocity = Vector2.zero; _h.transform.position = new Vector3(x, y, 0f);
    }

    // ── the scenario ──────────────────────────────────────────────────────────────────────────────
    IEnumerator Run()
    {
        BuildUi();
        int hero = _cr != null ? Mathf.Abs(_cr.setIndex) % CharacterRunner.SETS.Length : 0;
        string hname = Ru ? HERO_RU[hero] : ProfilePanel.HERO_NAMES[hero];
        string title = L("HERO SHOWCASE", "ПОКАЗ ГЕРОЯ") + " · " + hname + (Skins.Session > 0 ? " · " + Skins.NAMES[Skins.Session] : "");
        Debug.Log($"[Showcase] START hero={hero} set={(_cr != null ? _cr.SetName : "?")} skin={(_cr != null ? _cr.Skin : 0)} part={_part} stage=[{_SL:F1},{_SR:F1}] hit={_hitX:F1} polygon={_polygon}");
        bool p1 = _part != "2", p2 = _part != "1" && _polygon;

        // SPAWN: the hero appears in a puff
        Section(title);
        var rs = new List<Renderer>();
        foreach (var r in _h.GetComponentsInChildren<Renderer>()) if (r.enabled) { rs.Add(r); r.enabled = false; }
        CamOn();
        Cap("SPAWN", "ПОЯВЛЕНИЕ");
        yield return Wait(0.7f);
        DashFx.DjPuff(new Vector2(X, Y - 0.5f), 12); DashFx.DeathPoof(new Vector2(X, Y + 0.3f), 12);
        Sfx.PlayPitched("shield", 0.7f, 1.1f, 0.05f, 0.03f);
        yield return Wait(0.12f);
        foreach (var r in rs) if (r != null) r.enabled = true;
        yield return Wait(0.9f);
        while ((!RacerAttack.Allowed || Time.time - RacerAttack.RaceStartT < 3f) && Time.time - _t0 < 6f) yield return null;   // attacks go live at GO + 3 s

        if (p1)
        {
            Section(title + " · " + L("EMPTY HANDS", "БЕЗ ПРЕДМЕТА"));
            yield return Cycle(-1);
            for (int k = 0; k < WeaponDefs.COUNT; k++)
            {
                if (_items.Length > 0 && _items.IndexOf(WeaponDefs.CLS[k], System.StringComparison.OrdinalIgnoreCase) < 0
                    && !(k == WeaponDefs.Thrown && _items.Contains("throw"))) continue;
                WeaponPickup ped = null;
                foreach (var w in WeaponPickup.All) if (w != null && w.armory && w.Kind == k && (ped == null || w.transform.position.x < ped.transform.position.x)) ped = w;
                string nm = WeaponDefs.Name(k);
                Section(title + " · " + nm);
                Cap("PICKS UP: " + nm, "БЕРЁТ: " + nm);
                if (_ra.HasWeapon) _ra.Unequip();
                if (ped != null)
                {
                    yield return RunTo(ped.transform.position.x);
                    float tw = Time.time; while (!ped.Available && Time.time - tw < 2.5f) yield return null;
                    for (int a = 0; a < 2 && !_ra.HasWeapon; a++) { yield return JumpLand(0.3f); yield return Wait(0.2f); }
                }
                if (!_ra.HasWeapon) { Debug.Log($"[Showcase] FALLBACK give k={k} (no pedestal reached)"); _ra.GiveWeapon(k); }
                yield return Wait(0.5f);
                yield return Cycle(k);
                if (_ra.HasWeapon)
                {
                    Cap("PUTS AWAY: " + nm, "УБИРАЕТ: " + nm);
                    yield return Idle(); _ra.Unequip(); yield return Wait(0.6f);
                }
            }
        }
        if (p2)
        {
            Section(title + " · " + L("DUMMIES", "МАНЕКЕНЫ"));
            yield return Dummies();
            Section(title + " · " + L("SPARRING", "СПАРРИНГ"));
            yield return Sparring(hero);
            Section(title + " · " + L("POWER-UPS", "БОНУСЫ"));
            yield return Bonuses();
            Section(title + " · " + L("PARKOUR", "ПОЛОСА"));
            yield return Parkour();
        }

        Cap("END", "КОНЕЦ");
        _L = _R = _held = false;
        if (_end != null)
        {
            _end.gameObject.SetActive(true); _endT.text = L("END", "КОНЕЦ") + "\n<size=54>" + title + "</size>";
            for (float a = 0f; a < 1f; a += Time.deltaTime / 0.4f) { _end.color = new Color(0.043f, 0.055f, 0.082f, 0.86f * a); yield return null; }
        }
        yield return Wait(1.6f);
        Debug.Log($"[Showcase] DONE t={Time.time - _t0:F1}s");
        Running = false;
    }

    /// one full move cycle: k = -1 empty hands, else the held item class
    IEnumerator Cycle(int k)
    {
        bool item = k >= 0, thrown = k == WeaponDefs.Thrown;
        float a = _SL + 0.6f, b = _SR - 0.6f, mid = (_SL + _SR) * 0.5f;

        Cap("IDLE", "СТОЙКА"); yield return RunTo(mid); yield return Wait(1.3f);
        Cap("RUN RIGHT", "БЕГ ВПРАВО"); yield return RunTo(b); yield return Wait(0.25f);
        Cap("RUN LEFT", "БЕГ ВЛЕВО"); yield return RunTo(a); yield return Wait(0.35f);

        Cap("JUMP", "ПРЫЖОК"); yield return JumpLand(0.32f); yield return Wait(0.3f);
        if (!item) { Cap("SHORT HOP", "КОРОТКИЙ ПРЫЖОК"); yield return JumpLand(0.02f); yield return Wait(0.3f); }
        Cap("RUNNING JUMP", "ПРЫЖОК С РАЗБЕГА");
        _R = true; { float t = Time.time; while (X < a + 1.2f && Time.time - t < 2f) yield return null; }
        yield return Jump(0.3f);
        { float t = Time.time; while (X < a + 5.2f && Time.time - t < 2f) yield return null; }
        _R = false; yield return Ground(); yield return Wait(0.4f);

        string air = thrown ? L("THROW IN THE AIR", "БРОСОК В ПРЫЖКЕ") : item && k == WeaponDefs.Hammer ? L("JUMP + GROUND SLAM", "ПРЫЖОК + УДАР ОБ ЗЕМЛЮ") : item ? L("JUMP + STRIKE", "ПРЫЖОК + УДАР") : L("JUMP + KICK", "ПРЫЖОК + УДАР НОГОЙ");
        Cap(air + L(" (left)", " (влево)"), air + L(" (left)", " (влево)")); yield return RunTo(b - 1.2f); yield return AirAttack(-1); yield return Wait(0.35f);
        if (!item || thrown) { Cap(air + L(" (right)", " (вправо)"), air + L(" (right)", " (вправо)")); yield return RunTo(a + 1.5f); yield return AirAttack(1); yield return Wait(0.35f); }

        Cap("DASH + BRAKE", "РЫВОК И ТОРМОЖЕНИЕ"); yield return RunTo(a); yield return Face(1); yield return Wait(0.15f);
        _dd = true; yield return null; yield return Wait(1.1f);
        Cap("DASH LEFT", "РЫВОК ВЛЕВО"); yield return Face(-1); yield return Wait(0.1f);
        _dd = true; yield return null; yield return Wait(1.1f);

        Cap("COMET: air dash + strike", "КОМЕТА: рывок в воздухе + удар"); yield return RunTo(a); yield return Face(1); yield return Wait(0.15f);
        _R = true;   // forward stays held, like a thumb on the stick: with no direction the flight is cut short
        _jd = true; _held = true; yield return null; yield return Wait(0.14f);
        _dd = true; yield return null; yield return Wait(0.1f);
        _held = false; _ju = true; _ad = true; yield return null;
        yield return Ground(); _R = false; yield return Idle(); yield return Wait(0.6f);

        // strikes on the dummy; with an item: until it breaks (melee: a string that lands = one charge, thrown: one per throw)
        int full = 6;
        var steps = ComboTable.Get(_cr != null ? _cr.SetName : "hoodie", item ? WeaponDefs.CLS[k] : "fist", null);
        if (steps != null && steps.Count > 0) full = steps.Count;
        var counts = new List<int>();
        if (thrown) { counts.Add(1); counts.Add(2); }
        else if (item && k == WeaponDefs.Hammer) { counts.Add(1); counts.Add(full); }   // KRIS 18:5x: every landed slam spends a charge (4): one slam, then the string of three
        else if (item) { counts.Add(1); counts.Add(2); counts.Add(full); }
        else { counts.Add(1); counts.Add(2); counts.Add(3); counts.Add(full); }
        string one = thrown ? L("THROW", "БРОСОК") : item ? L("STRIKE", "УДАР") : L("PUNCH", "УДАР");
        for (int i = 0; i < counts.Count; i++)
        {
            int n = counts[i];
            if (item && !_ra.HasWeapon) break;
            bool whole = n == full && !thrown && (n > 3 || (item && k == WeaponDefs.Hammer));
            Cap(whole ? $"FULL STRING ×{n}" : $"{one} ×{n}", whole ? $"СЕРИЯ ИЗ {n} УДАРОВ" : $"{one} ×{n}");
            yield return Approach(_hitX, 1); yield return Wait(0.2f);
            yield return Presses(n, 0.2f); yield return Idle(5f); yield return Wait(0.55f);
            if (item && !_ra.HasWeapon) { Cap("THE ITEM BROKE", "ПРЕДМЕТ СЛОМАЛСЯ"); yield return Wait(0.9f); }
        }
        if (!item)
        {
            Cap("HIT, TURN, HIT", "УДАР, РАЗВОРОТ, УДАР");
            yield return Approach(_hitX, 1); yield return Wait(0.2f);
            _ad = true; yield return null; yield return Wait(0.22f);
            _L = true; _ad = true; yield return null; yield return Wait(0.24f); _L = false;
            _R = true; _ad = true; yield return null; yield return Wait(0.24f); _R = false;
            _ad = true; yield return null;
            yield return Idle(5f); yield return Wait(0.5f);
        }
        yield return RunTo(mid);
    }

    // ── LIVE RUN (part 2): dummies, then sparring with three bots ─────────────────────────────────
    int FullOf(string cls)
    {
        var st = ComboTable.Get(_cr != null ? _cr.SetName : "hoodie", cls, null);
        return st != null && st.Count > 0 ? st.Count : 4;
    }
    TrainingDummy DummyOf(int variant) { foreach (var d in TrainingDummy.All) if (d != null && d.variant == variant) return d; return null; }
    IEnumerator StringOn(float x, int d, int n)
    {
        yield return Approach(x - d * 1.5f, d); yield return Wait(0.2f);
        yield return Presses(n, 0.2f); yield return Idle(5f); yield return Wait(0.7f);
    }
    IEnumerator Dummies()
    {
        var heavy = DummyOf(TrainingDummy.Heavy); var light = DummyOf(TrainingDummy.Light);
        if (heavy == null || light == null) yield break;
        if (_ra.HasWeapon) { yield return Idle(); _ra.Unequip(); }
        TrainingDummy.ResetAll();
        int fist = FullOf("fist");
        Cap("HEAVY DUMMY: fist string", "ТЯЖЁЛЫЙ МАНЕКЕН: серия кулаками");
        yield return StringOn(heavy.Body.center.x, 1, fist);
        Cap("LIGHT DUMMY: fist string, it flies", "ЛЁГКИЙ МАНЕКЕН: серия кулаками, улетает");
        yield return StringOn(light.Body.center.x, 1, fist); yield return Wait(0.9f);

        // the stick from the pedestal between the dummies
        WeaponPickup ped = null;
        foreach (var w in WeaponPickup.All) if (w != null && w.armory && w.Kind == WeaponDefs.Stick && w.transform.position.x > _roly.Body.center.x) ped = w;
        string nm = WeaponDefs.Name(WeaponDefs.Stick);
        Cap("PICKS UP: " + nm, "БЕРЁТ: " + nm);
        if (ped != null)
        {
            yield return RunTo(ped.transform.position.x);
            float tw = Time.time; while (!ped.Available && Time.time - tw < 2.5f) yield return null;
            for (int a = 0; a < 2 && !_ra.HasWeapon; a++) { yield return JumpLand(0.3f); yield return Wait(0.2f); }
        }
        if (!_ra.HasWeapon) { Debug.Log("[Showcase] FALLBACK give stick (part 2)"); _ra.GiveWeapon(WeaponDefs.Stick); }
        TrainingDummy.ResetAll(); yield return Wait(0.6f);
        int stick = FullOf(WeaponDefs.CLS[WeaponDefs.Stick]);
        Cap("LIGHT DUMMY: " + nm, "ЛЁГКИЙ МАНЕКЕН: " + nm);
        yield return StringOn(light.Body.center.x, 1, stick); yield return Wait(0.9f);
        if (_ra.HasWeapon)
        {
            Cap("HEAVY DUMMY: " + nm + ", from the right", "ТЯЖЁЛЫЙ МАНЕКЕН: " + nm + ", справа");
            yield return StringOn(heavy.Body.center.x, -1, stick);
        }
        TrainingDummy.ResetAll(); yield return Wait(0.5f);
    }

    // sparring marks of «Полигон» (flat floor between the light dummy and the shield) — keep in sync with tools/polygon_map.py
    const float SPAR_HOME = 40.5f, SPAR_IN = 30.6f, SPAR_B0 = 36.9f, SPAR_GAP = 1.6f;
    class Bot { public RacerBody b; public AIPlayer ai; public RacePlayer rp; public Vector3 spawn; public float mark; }
    readonly List<Bot> _bots = new List<Bot>(); bool _brawl;
    void BotsOff(bool puff)
    {
        _camDxT = 0f; _brawl = false;
        foreach (var q in _bots)
        {
            if (q.ai == null) continue;
            q.ai.Show = q.ai.ShowPoke = false; q.ai.canMove = false;
            if (puff) JoinPuff.At(q.ai.transform.position, 40);
            if (q.rp != null) q.rp.SetSpawn(q.spawn);
            q.ai.gameObject.SetActive(false);
        }
        _bots.Clear();
    }
    /// the bot closest to the hero on his left (the one a strike to the left reaches first)
    Bot Front()
    {
        Bot best = null;
        foreach (var q in _bots) if (q.b != null && q.b.Rb.position.x < X - 0.3f && (best == null || q.b.Rb.position.x > best.b.Rb.position.x)) best = q;
        if (best == null) foreach (var q in _bots) if (q.b != null && (best == null || q.b.Rb.position.x > best.b.Rb.position.x)) best = q;
        return best;
    }
    IEnumerator Settle(float max = 4f)
    {
        float t = Time.time;
        while (Time.time - t < max)
        {
            bool ok = true;
            foreach (var q in _bots) if (q.b != null && (Mathf.Abs(q.b.Rb.position.x - q.ai.ShowX) > 0.25f || Mathf.Abs(q.b.Rb.linearVelocity.x) > 0.5f)) ok = false;
            if (ok) break;
            yield return null;
        }
        yield return Wait(0.25f);
    }
    IEnumerator Home() { yield return RunTo(SPAR_HOME); yield return Face(-1); yield return Wait(0.2f); }
    IEnumerator Sparring(int hero)
    {
        _camSize = 4.0f; _camDxT = -2.9f;
        Cap("THREE BOTS WALK IN", "ВЫХОДЯТ ТРИ БОТА");
        yield return Home();
        var all = FindObjectsByType<AIPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
        foreach (var ai in all)
        {
            if (_bots.Count >= 3) break;
            if (ai == null || ai.gameObject.activeSelf) continue;
            var rp = ai.GetComponent<RacePlayer>(); var body = ai.GetComponent<RacerBody>();
            if (rp == null || body == null) continue;
            var q = new Bot { b = body, ai = ai, rp = rp, spawn = rp.SpawnPoint, mark = SPAR_B0 - SPAR_GAP * _bots.Count };
            rp.SetSpawn(new Vector3(SPAR_IN, Y + 0.05f, 0f));
            rp.Revive();
            if (ai.TryGetComponent<CharacterRunner>(out var cr)) cr.SetCharacter((hero + 1 + _bots.Count) % CharacterRunner.SETS.Length);
            if (ai.TryGetComponent<RacerAttack>(out var ra)) { if (ra.HasWeapon) ra.Unequip(); ra.RefreshHeroLook(); }
            ai.ShowX = q.mark; ai.ShowPoke = false; ai.Show = true; ai.canMove = true;
            _bots.Add(q);
            JoinPuff.At(ai.transform.position, 40); Sfx.Play("coin", 0.25f);
            yield return Wait(0.75f);
        }
        Debug.Log($"[Showcase] BOTS {_bots.Count}");
        if (_bots.Count == 0) { _camSize = 3.7f; _camDxT = 0f; yield break; }
        yield return Settle(5f); yield return Wait(0.4f);

        if (_ra.HasWeapon)
        {
            string nm = WeaponDefs.Name(_ra.WeaponKind);
            Cap("HITS A BOT: " + nm, "БЬЁТ БОТА: " + nm);
            yield return StringOn(Front().b.Rb.position.x, -1, FullOf(WeaponDefs.CLS[_ra.WeaponKind]));
            if (_ra.HasWeapon) { yield return Idle(); _ra.Unequip(); }
            else { Cap("THE ITEM BROKE", "ПРЕДМЕТ СЛОМАЛСЯ"); yield return Wait(0.7f); }
            yield return Home(); yield return Settle();
        }
        Cap("PUNCH ×2 ON A BOT", "УДАР ×2 ПО БОТУ");
        yield return StringOn(Front().b.Rb.position.x, -1, 2);
        yield return Home(); yield return Settle();
        int fist = FullOf("fist");
        Cap($"FULL STRING ×{fist} ON A BOT", $"СЕРИЯ ИЗ {fist} УДАРОВ ПО БОТУ");
        yield return StringOn(Front().b.Rb.position.x, -1, fist);
        yield return Home(); yield return Settle();

        // a bot walks up and hits him: knocked back, recovers
        Cap("A BOT HITS BACK", "БОТ БЬЁТ В ОТВЕТ");
        {
            var q = Front(); int before = RacerAttack.HitsTaken;
            q.ai.ShowPoke = true;
            float t = Time.time;
            while (Time.time - t < 5f && RacerAttack.HitsTaken < before + 2) { q.ai.ShowX = Mathf.Min(X - 1.05f, SPAR_HOME + 0.6f); yield return null; }
            q.ai.ShowPoke = false; q.ai.ShowX = q.mark;
            Debug.Log($"[Showcase] TAKEN {RacerAttack.HitsTaken - before}");
            yield return Wait(0.9f);
        }
        yield return Home(); yield return Settle();

        Cap("BRAWL: all three attack", "ДРАКА: нападают все трое");
        {
            int before = RacerAttack.HitsTaken, hb = RacerAttack.Hits;
            for (int i = 0; i < _bots.Count; i++) { _bots[i].ai.ShowX = SPAR_HOME - 1.05f - 0.3f * i; _bots[i].ai.ShowPoke = true; }
            _brawl = true;
            yield return Wait(0.9f);
            for (int r = 0; r < 3; r++) { yield return RunTo(SPAR_HOME + 0.2f); yield return Face(-1); yield return Presses(fist, 0.2f); yield return Idle(5f); yield return Wait(0.3f); }
            _brawl = false;
            foreach (var q in _bots) { q.ai.ShowPoke = false; q.ai.ShowX = q.mark; }
            Debug.Log($"[Showcase] BRAWL taken={RacerAttack.HitsTaken - before} landed={RacerAttack.Hits - hb}");
            yield return Wait(0.6f);
        }
        yield return Home(); yield return Settle();

        Cap("DASH THROUGH THE BOTS", "РЫВОК СКВОЗЬ БОТОВ");
        yield return Wait(0.3f); _dd = true; yield return null; yield return Wait(1.3f);
        yield return Home(); yield return Settle();

        Cap("JUMP + KICK ON A BOT", "УДАР НОГОЙ В ПРЫЖКЕ ПО БОТУ");
        {   // a short hop and the kick on the way down, so the dive ends ON the bot (a full jump flies over all three)
            float bx = Front().b.Rb.position.x;
            yield return Approach(bx + 3.2f, -1); yield return Wait(0.15f);
            _jd = true; _held = true; yield return null; yield return Wait(0.1f); _held = false; _ju = true;
            float t = Time.time; while (Time.time - t < 0.8f && _rb.linearVelocity.y > 1.5f) yield return null;
            _ad = true; _L = true; yield return null;
            t = Time.time; yield return null;
            while (!_pc.IsGrounded && Time.time - t < 2f) { if (X < bx - 0.4f) _L = false; yield return null; }
            _L = false; yield return Idle(); yield return Wait(0.5f);
        }
        yield return Home(); yield return Settle();

        Cap("COMET ON A BOT", "КОМЕТА ПО БОТУ");
        {   // a LOW comet (dash right after take-off): the flight is at body height and goes through the bots
            float bx = Front().b.Rb.position.x;
            yield return Approach(Mathf.Min(bx + 4.2f, SPAR_HOME + 1.6f), -1); yield return Wait(0.15f);
            _L = true;
            _jd = true; _held = true; yield return null; yield return Wait(0.07f);
            _dd = true; _held = false; _ju = true; yield return null; yield return Wait(0.06f);
            _ad = true; yield return null;
            float t = Time.time; yield return null;
            while (!_pc.IsGrounded && Time.time - t < 2.5f) { if (X < bx - 2.5f) _L = false; yield return null; }
            _L = false; yield return Idle(); yield return Wait(0.7f);
        }
        yield return Home();

        Cap("THE BOTS LEAVE", "БОТЫ УХОДЯТ");
        foreach (var q in _bots) q.ai.ShowX = SPAR_IN - 0.4f;
        {
            float t = Time.time; bool gone = false;
            while (Time.time - t < 5f && !gone) { gone = true; foreach (var q in _bots) if (q.b != null && q.b.Rb.position.x > SPAR_IN + 1.2f) gone = false; yield return null; }
        }
        BotsOff(true);
        yield return Wait(0.5f);
        _camSize = 3.7f; _camDxT = 0f;
    }

    /// every power-up orb and coin on the map, left to right
    IEnumerator Bonuses()
    {
        var marks = new List<KeyValuePair<float, string>>();
        foreach (var p in FindObjectsByType<PowerUp>(FindObjectsSortMode.None)) marks.Add(new KeyValuePair<float, string>(p.transform.position.x, p.kind == 0 ? "S" : "B"));
        float c0 = float.PositiveInfinity, c1 = float.NegativeInfinity;
        foreach (var c in FindObjectsByType<SakuraCoin>(FindObjectsSortMode.None)) { c0 = Mathf.Min(c0, c.transform.position.x); c1 = Mathf.Max(c1, c.transform.position.x); }
        marks.Sort((p, q) => p.Key.CompareTo(q.Key));
        foreach (var m in marks)
        {
            if (m.Key < X) continue;
            yield return RunTo(m.Key - 2.2f);
            if (m.Value == "S") Cap("SHIELD: takes one hit", "ЩИТ: держит один удар"); else Cap("BOOST: 2.5 s faster", "УСКОРЕНИЕ на 2,5 с");
            yield return Wait(0.5f); yield return RunTo(m.Key + 0.4f); yield return Wait(m.Value == "S" ? 1.0f : 0.1f);
            if (m.Value == "B") { yield return RunTo(m.Key + 1.6f); yield return Wait(0.4f); }
        }
        if (c1 > X)
        {
            Cap("COINS", "МОНЕТЫ"); yield return RunTo(c1 + 0.3f); yield return Wait(0.5f);
        }
    }

    // parkour marks of «Полигон» — keep in sync with tools/polygon_map.py
    const float STEP0 = 57f, STEP_W = 4f, PIL0 = 72.5f, PIL1 = 77f, PAD = 80.3f, WALL0 = 86f, WALL1 = 90f, WALL_TOP = 5.4f, LASER = 95f, FLOW0 = 99.5f, FLOW_LEN = 11.2f;
    IEnumerator HopUp()
    {
        // walk into the step until blocked, then jump holding forward for a moment
        _R = true; float t = Time.time, lastX = X, still = 0f;
        while (Time.time - t < 3f) { yield return null; if (Mathf.Abs(X - lastX) < 0.01f) still += Time.deltaTime; else still = 0f; lastX = X; if (still > 0.07f) break; }
        _jd = true; _held = true; yield return null;
        yield return Wait(0.26f); _held = false; _ju = true;
        yield return Wait(0.16f); _R = false;
        yield return Ground(); yield return Wait(0.12f);
    }
    IEnumerator Parkour()
    {
        _camSize = 5.0f;
        Cap("STEPS", "СТУПЕНИ"); if (X < STEP0 - 2.5f) yield return RunTo(STEP0 - 2.5f);
        for (int i = 0; i < 3; i++) yield return HopUp();
        if (Y < 3.2f) Fallback("steps", STEP0 + STEP_W * 2f + 2f, 3.6f);

        Cap("GAP JUMP", "ПРЫЖОК ЧЕРЕЗ ЯМУ");
        _R = true; { float t = Time.time; while (X < STEP0 + STEP_W * 3f - 0.75f && Time.time - t < 3f) yield return null; }
        yield return Jump(0.3f);
        { float t = Time.time; while (X < PIL0 + 0.9f && Time.time - t < 2f) yield return null; }
        _R = false; yield return Ground(); yield return Wait(0.35f);
        if (Y < 3.2f || X < PIL0 - 0.2f) Fallback("gap", (PIL0 + PIL1) * 0.5f, 3.6f);

        Cap("TRAMPOLINE", "БАТУТ");
        _R = true; { float t = Time.time; while (X < PAD - 0.5f && Time.time - t < 3f) yield return null; }
        _R = false;
        { float t = Time.time; while (_rb.linearVelocity.y < 6f && Time.time - t < 2.5f) yield return null; }   // the pad fires
        yield return Wait(0.25f); _R = true; yield return Wait(0.34f); _R = false;
        yield return Ground(4f); yield return Wait(0.3f);
        if (X < PAD + 1.2f || X > WALL0 - 0.4f || Y > 2f) Fallback("trampoline", WALL0 - 2.5f, 0.7f);

        Cap("WALL KICKS", "ОТСКОКИ ОТ СТЕНЫ");
        _R = true; yield return Wait(0.25f);
        _jd = true; _held = true; yield return null; yield return Wait(0.3f); _held = false; _ju = true;
        {
            float t = Time.time, last = Time.time;
            while (Time.time - t < 6f)
            {
                yield return null;
                if (_pc.IsGrounded && Y > WALL_TOP + 0.3f) break;
                if (X > WALL0 + 0.3f) break;
                if (_pc.IsGrounded && Time.time - last > 0.5f) { _jd = true; _held = true; last = Time.time; }
                else if (!_pc.IsGrounded && _rb.linearVelocity.y < 1f && Time.time - last > 0.16f) { _jd = true; _held = true; last = Time.time; }
                else if (Time.time - last > 0.12f && _held) { _held = false; _ju = true; }
            }
            _held = false;
        }
        if (!(Y > WALL_TOP + 0.2f)) { Fallback("wall", WALL0 + 0.8f, WALL_TOP + 0.7f); yield return Ground(); }
        yield return RunTo(WALL1 - 0.8f); yield return Wait(0.3f);

        Cap("LASER: waits for the gap", "ЛАЗЕР: ждёт, пока погаснет");
        yield return RunTo(LASER - 1.7f); yield return Ground();
        LaserBeam gate = null; float best = 99f;
        foreach (var lb in FindObjectsByType<LaserBeam>(FindObjectsSortMode.None)) { float d = Mathf.Abs(lb.transform.position.x - LASER); if (d < best) { best = d; gate = lb; } }
        if (gate != null && best < 3f)
        {
            var at = new Vector2(LASER, 0.8f); float t = Time.time; bool seenOn = false;
            while (Time.time - t < 6f)
            {   // go right after it switches OFF and stays off for the crossing
                bool danger = gate.Danger(at, 0.6f, 0.55f);
                if (danger) seenOn = true;
                if (!danger && (seenOn || Time.time - t > 3f)) break;
                yield return null;
            }
        }
        yield return RunTo(LASER + 2.2f); yield return Wait(0.2f);

        Cap("FLOW FIELD LOOP", "ПЕТЛЯ В ПОЛЕ СО СТРЕЛКАМИ");
        _R = true; { float t = Time.time; while (X < FLOW0 + FLOW_LEN - 0.4f && Time.time - t < 9f) yield return null; }
        _R = false; yield return Ground(4f); yield return Wait(0.8f);
        _camSize = 3.7f;
    }
}
