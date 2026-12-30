using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// UI 2.0 U31: match results screen (after a win or an elimination), replaces the plain end card for real matches.
/// Big place + round reached, the 32→16→8→4→1 round timeline (shared widget, U5 reuses it), rewards counting up
/// line by line, an XP bar that fills (level-up stamp), match stats; PLAY AGAIN (pink) / PROFILE / HOME.
/// Tap anywhere on empty space skips the animation. ?screen=results shows a sample (nothing saved).
/// U64: coins fly from each reward row into a coins pill (top-right) that counts up and bumps; XP motes fly from your
/// node on the timeline into the level disc before the bar fills. U59: the layout sits inside the safe area (scaled to fit).
public class ResultsPanel : MonoBehaviour
{
    static ResultsPanel _inst;
    public static bool IsOpen => _inst != null && _inst.gameObject.activeSelf;

    RectTransform _content; CanvasGroup _cg;
    MatchLog.Entry _e; CoinHud.GrantInfo _g; string _title, _winner; Color _col;
    float _t; bool _done;
    // U64 pill + fly-ins, U59 safe fit
    RectTransform _pill, _lvDisc; Text _pillT; int _pillEnd, _pillStart; float _pillBump = -9f, _lvBump = -9f;
    readonly List<(RectTransform rt, Vector2 a, Vector2 b, float t0, float dur, bool coin)> _fly = new List<(RectTransform, Vector2, Vector2, float, float, bool)>();
    readonly HashSet<int> _rowFlown = new HashSet<int>(); bool _xpFlown; Vector2 _xpFrom;
    Rect _lastSafe = new Rect(-1, -1, 0, 0); Vector2 _lastCanvas;
    const float FlyDur = 0.5f;

    static bool RU => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    static string L(string k) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(k) : LocalizationManager.Default(k);

    /// Called by UIManager.ShowEndScreen. Returns false when there is no fresh match entry (bot sim, community maps)
    /// → the old end card is used.
    public static bool TryShow(string title, string sub, Color col)
    {
        var e = MatchLog.Pending;
        if (e == null) return false;
        MatchLog.Pending = null;
        string win = "";
        foreach (var line in (sub ?? "").Split('\n'))
            if (line.StartsWith("Winner:") || line.StartsWith("Победитель:")) win = line.Substring(line.IndexOf(':') + 1).Trim();
        return Open(e, CoinHud.Last, title, win, col);
    }

    public static void ShowDemo()
    {
        if ((Application.absoluteURL ?? "").Contains("achdemo=1")) ProfilePanel.AchDemo();   // U35: claimable rows in the demo
        var e = new MatchLog.Entry { hero = Mathf.Max(0, CharacterRunner.PlayerChoice), reached = "R3", place = 6, field = 32, time = 214f, jumps = 71, dashes = 23, falls = 2, coins = 46, xp = 60, pb = "pd", t = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
        e.rounds.Add(new MatchLog.RoundRec { r = 1, map = "Hanami Festival", place = 9, field = 32 });
        e.rounds.Add(new MatchLog.RoundRec { r = 2, map = "Hanami Festival", place = 5, field = 16 });
        e.rounds.Add(new MatchLog.RoundRec { r = 3, map = "Hanami Festival", place = 6, field = 8 });
        int lv = CoinHud.Level, xp = CoinHud.Xp;
        var g = new CoinHud.GrantInfo { valid = true, place = 6, rounds = 2, placeCoins = 10, roundCoins = 10, xp = 60, lv0 = lv, xp0 = Mathf.Max(0, xp - 60), lv1 = lv, xp1 = xp, coins0 = CoinHud.Coins };
        if ((Application.absoluteURL ?? "").Contains("lvdemo=1"))   // U32 review: the bar rolls over into the next level (display only)
        { g.lv1 = lv + 1; g.xp0 = Mathf.Max(0, CoinHud.XpToNext(lv) - 30); g.xp1 = 30; g.xp = 60; }
        Open(e, g, RU ? "ВЫБЫЛ" : "ELIMINATED", "Sakura", UIKit.Cream);
    }

    static bool Open(MatchLog.Entry e, CoinHud.GrantInfo g, string title, string winner, Color col)
    {
        if (_inst == null)
        {
            var canvas = GameObject.Find("GameCanvas");
            if (canvas == null) return false;
            _inst = new GameObject("ResultsPanel", typeof(RectTransform)).AddComponent<ResultsPanel>();
            _inst.transform.SetParent(canvas.transform, false);
            _inst.Frame();
        }
        _inst._e = e; _inst._g = g; _inst._title = title; _inst._winner = winner; _inst._col = col;
        _inst.gameObject.SetActive(true);
        _inst.transform.SetAsLastSibling();
        _inst.Rebuild();
        return true;
    }

    public static void Hide() { if (_inst != null) _inst.gameObject.SetActive(false); }

    void OnEnable() { LocalizationManager.OnLanguageChanged += OnLang; }
    void OnDisable() { LocalizationManager.OnLanguageChanged -= OnLang; }
    void OnLang() { if (_e != null) { float t = _t; Rebuild(); _t = Mathf.Max(t, 99f); _done = false; } }

    // ── builders (same look as ProfilePanel) ───────────────────────────────
    static RectTransform RT(GameObject g) => g.GetComponent<RectTransform>();
    static GameObject UI(string n, Transform p, params Type[] t)
    {
        var l = new List<Type> { typeof(RectTransform) }; l.AddRange(t);
        var g = new GameObject(n, l.ToArray()); g.transform.SetParent(p, false); return g;
    }
    static RectTransform Place(GameObject g, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        var r = RT(g); r.anchorMin = r.anchorMax = anchor; r.pivot = pivot ?? new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = size; return r;
    }
    static Text Label(Transform p, string s, int size, Color c, TextAnchor a, Vector2 pos, Vector2 box)
    {
        var g = UI("T", p, typeof(Text)); var t = g.GetComponent<Text>();
        t.font = UIKit.Font(); t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.fontStyle = FontStyle.Italic;
        Place(g, new Vector2(0.5f, 0.5f), pos, box); return t;
    }
    static void Fill(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static Image Card(Transform p, string n, Vector2 pos, Vector2 size, Color c)
    {
        var g = UI(n, p, typeof(Image)); Place(g, new Vector2(0.5f, 0.5f), pos, size);
        var im = UIKit.Rounded(g.GetComponent<Image>(), c); im.raycastTarget = false; return im;
    }
    static Image Disc(Transform p, string n, Vector2 pos, float d, Color c)
    {
        var g = UI(n, p, typeof(Image)); Place(g, new Vector2(0.5f, 0.5f), pos, new Vector2(d, d));
        var im = g.GetComponent<Image>(); im.color = c; im.raycastTarget = false;
        var tex = Resources.Load<Texture2D>("UI/circle_mask");
        if (tex != null) im.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        return im;
    }
    static GameObject Btn(Transform p, string label, bool primary, Vector2 pos, Vector2 size, Action onClick, int fs)
    {
        var b = UI("Btn_" + label, p, typeof(Image), typeof(Button));
        Place(b, new Vector2(0.5f, 0.5f), pos, size);
        var t = Label(b.transform, label, fs, UIKit.Cream, TextAnchor.MiddleCenter, Vector2.zero, size); Fill(RT(t.gameObject));
        UIKit.StyleButton(b, primary);
        b.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); onClick(); });
        b.AddComponent<ButtonHover>();
        return b;
    }
    /// Shape-drawn ✓ / ✕ (the title font has no such glyphs) — results never rely on colour alone (U61).
    public static void Mark(Transform p, bool tick, Vector2 pos, float s, Color c)
    {
        var root = UI(tick ? "Tick" : "Cross", p); Place(root, new Vector2(0.5f, 0.5f), pos, new Vector2(s, s));
        if (tick)
        {
            // short leg ↘ (-0.32,0)→(-0.08,-0.24), long leg ↗ (-0.08,-0.24)→(0.36,0.26); was both ↗ = a squiggle
            Bar(root.transform, new Vector2(-s * 0.2f, -s * 0.12f), new Vector2(s * 0.4f, s * 0.17f), -45f, c);
            Bar(root.transform, new Vector2(s * 0.14f, s * 0.01f), new Vector2(s * 0.72f, s * 0.17f), 48.7f, c);
        }
        else
        {
            Bar(root.transform, Vector2.zero, new Vector2(s * 0.86f, s * 0.15f), 45f, c);
            Bar(root.transform, Vector2.zero, new Vector2(s * 0.86f, s * 0.15f), -45f, c);
        }
    }
    static void Bar(Transform p, Vector2 pos, Vector2 size, float rot, Color c)
    {
        var g = UI("b", p, typeof(Image)); Place(g, new Vector2(0.5f, 0.5f), pos, size);
        g.GetComponent<Image>().color = c; g.GetComponent<Image>().raycastTarget = false; g.transform.localRotation = Quaternion.Euler(0, 0, rot);
    }

    // ── shared round timeline (U31 + U5) ───────────────────────────────────
    public static int ReachedIndex(MatchLog.Entry e, int nodes)
    {
        if (e.won) return nodes - 1;
        if (e.reached == "FINAL") return Mathf.Max(0, nodes - 2);
        int r = e.reached != null && e.reached.Length == 2 ? e.reached[1] - '0' : 1;
        return Mathf.Clamp(r - 1, 0, nodes - 2);
    }
    public static List<int> Fields(MatchLog.Entry e)
    {
        if (e.one) return new List<int> { Mathf.Max(1, e.field), 1 };   // #148: one race = start field -> winner, no rounds / final
        var f = new List<int>(); int n = Mathf.Max(4, e.field);
        while (n > 4) { f.Add(n); n /= 2; }
        f.Add(4); f.Add(1);
        return f;
    }
    /// Lights up to `lit` nodes (animation: pass a growing value; ≥ nodes = all done). Returns the node centres.
    public static void Timeline(Transform parent, MatchLog.Entry e, Vector2 pos, float width, float lit, bool live = false)
    {
        var fields = Fields(e); int n = fields.Count, reach = ReachedIndex(e, n);
        var root = UI("Timeline", parent); Place(root, new Vector2(0.5f, 0.5f), pos, new Vector2(width, 200));
        float step = width / (n - 1), x0 = -width / 2f;
        var gold = new Color(1f, 0.82f, 0.25f); var dim = new Color(1, 1, 1, 0.16f);
        for (int i = 0; i < n - 1; i++)   // connectors
        {
            bool on = i < reach && lit > i + 1;
            var c = Card(root.transform, "Link" + i, new Vector2(x0 + step * (i + 0.5f), 0), new Vector2(step - 70, 10), on ? UIKit.Pink : dim);
            c.raycastTarget = false;
        }
        for (int i = 0; i < n; i++)
        {
            float x = x0 + step * i;
            bool passed = i <= reach, shown = lit > i, me = i == reach, lost = !live && !e.won && i == reach + 1;
            bool on = passed && shown;
            if (me && shown) Disc(root.transform, "Ring", new Vector2(x, 0), 104, UIKit.Cream);
            var d = Disc(root.transform, "Node" + i, new Vector2(x, 0), me && shown ? 88 : 74, on ? (i == n - 1 ? gold : UIKit.Pink) : new Color(0.18f, 0.19f, 0.22f, 1f));
            var num = Label(d.transform, fields[i].ToString(), me ? 34 : 28, on ? UIKit.Ink : Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(90, 50));
            num.fontStyle = FontStyle.Bold;
            if (lost && lit > reach + 0.5f && !e.one) Mark(root.transform, false, new Vector2(x + 30, 30), 34, new Color(1f, 0.35f, 0.35f));
            // stage name + your place in that round
            string stage = e.one ? (fields[i] == 1 && i > 0 ? (RU ? "Первое место" : "1st place") : (RU ? "Забег" : "Race")) : fields[i] == 1 ? L("res.stage.win") : fields[i] <= 4 ? L("prof.round.final") : (RU ? "Раунд " : "Round ") + (i + 1);
            Label(root.transform, stage, 22, on ? UIKit.Cream : UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(x, -62), new Vector2(step, 30));
            MatchLog.RoundRec rr = null;
            foreach (var r in e.rounds) if (r.field == fields[i] || (fields[i] > 4 && r.r == i + 1 && r.field > 4)) { rr = r; break; }
            if (fields[i] == 1 && e.won) rr = null;
            string pl = rr != null ? (rr.assist ? (RU ? "проход новичка" : "rookie pass") : "#" + rr.place + (rr.field > 0 ? " / " + rr.field : "")) : "";
            if (pl.Length > 0 && shown) Label(root.transform, pl, rr != null && rr.assist ? 18 : 24, me ? gold : Color.white, TextAnchor.MiddleCenter, new Vector2(x, -92), new Vector2(step, 30));
            if (me && shown) Label(root.transform, L("res.you"), 22, gold, TextAnchor.MiddleCenter, new Vector2(x, 70), new Vector2(step, 30)).fontStyle = FontStyle.Bold;
        }
    }

    // ── frame + content ────────────────────────────────────────────────────
    void Frame()
    {
        Fill(RT(gameObject));
        var bg = gameObject.AddComponent<Image>(); bg.color = new Color(0.02f, 0.02f, 0.03f, 0.9f);
        gameObject.AddComponent<Button>().onClick.AddListener(Skip);   // tap empty space = skip the animation
        var b = GetComponent<Button>(); b.transition = Selectable.Transition.None;
        _cg = gameObject.AddComponent<CanvasGroup>();
        var c = UI("Content", transform); _content = RT(c); Fill(_content);
    }

    void Skip() { if (_t < 99f) { _t = 99f; _done = false; } }

    // animated parts
    Transform _tlHost; float _tlLit = -1f;
    readonly List<(Text val, int amount, string suffix, float t0, RectTransform row)> _rows = new List<(Text, int, string, float, RectTransform)>();
    Text _totalT; int _total; float _rowsEnd;
    RectTransform _xpFill; Text _xpCap, _lvT; GameObject _lvUp; float _xpT0;

    void Rebuild()
    {
        for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
        _rows.Clear(); _t = 0f; _done = false; _tlLit = -1f;
        _prog.Clear(); _progT0 = -1f; _tabUser = false;
        foreach (var fl in _fly) if (fl.rt != null) Destroy(fl.rt.gameObject);
        _fly.Clear(); _rowFlown.Clear(); _xpFlown = false; _pillBump = _lvBump = -9f;
        var root = _content; var e = _e; var gold = new Color(1f, 0.82f, 0.25f);
        int nodes = Fields(e).Count;

        // ── header: medallion with the place + title + what you reached ──
        var med = Disc(root, "Medal", new Vector2(-560, 392), 156, e.won ? gold : new Color(0.30f, 0.31f, 0.35f));
        Disc(med.transform, "In", Vector2.zero, 132, e.won ? new Color(0.95f, 0.70f, 0.15f) : new Color(0.12f, 0.13f, 0.16f));
        var pt = Label(med.transform, "#" + e.place, e.place >= 10 ? 50 : 60, e.won ? UIKit.Ink : Color.white, TextAnchor.MiddleCenter, new Vector2(0, 4), new Vector2(150, 80)); pt.fontStyle = FontStyle.Bold;
        string pb = e.pb ?? "";
        if (pb.IndexOf('p') >= 0) Stamp(root, L("res.pb"), new Vector2(-560, 306), 230, 22);
        var title = Label(root, _title, 96, _col, TextAnchor.MiddleLeft, new Vector2(-460 + 420, 418), new Vector2(840, 120));
        UIKit.Title(title); title.fontStyle = FontStyle.Italic; title.color = _col;
        string reach = e.one ? (e.won ? (RU ? "забег выигран!" : "race won!") : (RU ? $"забег на {e.field}" : $"{e.field}-racer race"))
                     : e.won ? L("res.reached.win") : e.reached == "FINAL" ? L("res.reached.final") : string.Format(L("res.reached.r"), ReachedIndex(e, nodes) + 1);
        Label(root, string.Format(L("prof.place.fmt"), e.place, e.field) + "  ·  " + reach, 34, UIKit.Cream, TextAnchor.MiddleLeft, new Vector2(-460 + 420, 338), new Vector2(840, 44));

        // ── timeline ──
        _tlHost = UI("TlHost", root).transform; Place(_tlHost.gameObject, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));

        // ── rewards (left card) ──
        var rc = Card(root, "Rewards", new Vector2(-330, -128), new Vector2(660, 330), UIKit.Glass);
        Label(rc.transform, L("res.rewards"), 26, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(-10, 136), new Vector2(600, 34));
        var list = new List<(string, int, string)>();
        if (_g.valid)
        {
            list.Add((string.Format(L("res.r.place"), _g.place), _g.placeCoins, ""));
            if (_g.roundCoins > 0) list.Add((string.Format(L("res.r.rounds"), _g.rounds), _g.roundCoins, ""));
            if (_g.firstWin > 0) list.Add((L("res.r.firstwin"), _g.firstWin, ""));
            int onTrack = e.coins - _g.placeCoins - _g.roundCoins - _g.firstWin; if (onTrack > 0) list.Add((L("res.r.track"), onTrack, ""));
        }
        else if (e.coins > 0) list.Add((L("res.r.track"), e.coins, ""));
        _total = 0; foreach (var x in list) _total += x.Item2;
        // U64 coins pill (top-right): from the balance before these rewards up to the balance now
        _pillEnd = CoinHud.Coins; _pillStart = Mathf.Max(0, _pillEnd - _total);
        var pill = Card(root, "CoinsPill", new Vector2(790, 466), new Vector2(260, 78), new Color(0.075f, 0.08f, 0.10f, 1f)); _pill = pill.rectTransform;
        var pol = pill.gameObject.AddComponent<Outline>(); pol.effectColor = new Color(1f, 0.82f, 0.25f, 0.55f); pol.effectDistance = new Vector2(2, -2);
        var pc = UI("Coin", pill.transform, typeof(RawImage)); Place(pc, new Vector2(0.5f, 0.5f), new Vector2(-88, 0), new Vector2(50, 50));
        pc.GetComponent<RawImage>().texture = Resources.Load<Texture2D>("UI/ic_coin"); pc.GetComponent<RawImage>().raycastTarget = false;
        _pillT = Label(pill.transform, _pillStart.ToString(), 38, Color.white, TextAnchor.MiddleLeft, new Vector2(30, 0), new Vector2(150, 56)); _pillT.fontStyle = FontStyle.Bold;
        float y = 84f, t0 = 0.9f;
        foreach (var x in list)
        {
            var row = UI("Row", rc.transform); var rr = Place(row, new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(600, 54));
            Label(row.transform, x.Item1, 30, Color.white, TextAnchor.MiddleLeft, new Vector2(-40, 0), new Vector2(520, 50));
            var coin = UI("Coin", row.transform, typeof(RawImage)); Place(coin, new Vector2(0.5f, 0.5f), new Vector2(272, 0), new Vector2(38, 38));
            coin.GetComponent<RawImage>().texture = Resources.Load<Texture2D>("UI/ic_coin"); coin.GetComponent<RawImage>().raycastTarget = false;
            var v = Label(row.transform, "+0", 34, gold, TextAnchor.MiddleRight, new Vector2(150, 0), new Vector2(200, 50));
            _rows.Add((v, x.Item2, "", t0, rr)); t0 += 0.45f; y -= 62f;
        }
        UIHLine(rc.transform, new Vector2(0, -88), 600);
        Label(rc.transform, L("res.total"), 32, UIKit.Cream, TextAnchor.MiddleLeft, new Vector2(-40, -124), new Vector2(520, 50));
        var tc = UI("Coin", rc.transform, typeof(RawImage)); Place(tc, new Vector2(0.5f, 0.5f), new Vector2(272, -124), new Vector2(44, 44));
        tc.GetComponent<RawImage>().texture = Resources.Load<Texture2D>("UI/ic_coin"); tc.GetComponent<RawImage>().raycastTarget = false;
        _totalT = Label(rc.transform, "0", 44, gold, TextAnchor.MiddleRight, new Vector2(150, -124), new Vector2(200, 56)); _totalT.fontStyle = FontStyle.Bold;
        _rowsEnd = t0;

        // ── match stats (right card) ──
        var sc = Card(root, "Stats", new Vector2(360, -128), new Vector2(620, 330), UIKit.Glass);
        // U35: two tabs in the card header — МАТЧ (stats) / ПРОГРЕСС (achievements this match advanced, «Забрать»)
        var sBody = UI("StatsBody", sc.transform); Fill(RT(sBody)); _statsBody = sBody;
        _progBody = UI("ProgBody", sc.transform); Fill(RT(_progBody));
        _tabM = TabChip(sc.transform, L("res.stats"), new Vector2(-200, 136), () => { _tabUser = true; ShowTab(false); });
        _tabP = TabChip(sc.transform, RU ? "ПРОГРЕСС" : "PROGRESS", new Vector2(-20, 136), () => { _tabUser = true; ShowTab(true); });
        BuildProgress();
        ShowTab(false);
        int mm = Mathf.FloorToInt(e.time / 60f), ss = Mathf.FloorToInt(e.time % 60f);
        string[] sv = { mm + ":" + ss.ToString("00"), e.jumps.ToString(), e.dashes.ToString(), e.falls.ToString() };
        string[] sl = { L("res.s.time"), L("res.s.jumps"), L("res.s.dashes"), L("res.s.falls") };
        string[] si = { "UI/ic_play", "UI/ic_jump", "UI/ic_dash", "UI/ic_left" };
        for (int i = 0; i < 4; i++)
        {
            var tile = Card(sBody.transform, "S" + i, new Vector2(-148 + (i % 2) * 296, 50 - (i / 2) * 116), new Vector2(280, 104), new Color(1, 1, 1, 0.06f));
            var ic = UI("Ic", tile.transform, typeof(RawImage)); Place(ic, new Vector2(0.5f, 0.5f), new Vector2(-100, 0), new Vector2(44, 44));
            ic.GetComponent<RawImage>().texture = Resources.Load<Texture2D>(si[i]); ic.GetComponent<RawImage>().raycastTarget = false;
            Label(tile.transform, sv[i], 40, Color.white, TextAnchor.MiddleLeft, new Vector2(40, 14), new Vector2(180, 50)).fontStyle = FontStyle.Bold;
            bool rec = (i == 0 && pb.IndexOf('t') >= 0) || (i == 2 && pb.IndexOf('d') >= 0);   // U33 personal best on this tile
            Label(tile.transform, rec ? sl[i] + "  ·  " + L("prof.pb") : sl[i], 20, rec ? gold : UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(40, -28), new Vector2(180, 28));
            if (rec) { var tol = tile.gameObject.AddComponent<Outline>(); tol.effectColor = gold; tol.effectDistance = new Vector2(2, -2); }
        }
        if (pb.IndexOf('s') >= 0)
            Stamp(sBody.transform, string.Format(L("res.pb.streak"), MatchLog.StreakWith(e)), new Vector2(0, -142), 470, 20, 0f);
        else if (!string.IsNullOrEmpty(_winner))
            Label(sBody.transform, string.Format(L("res.winner"), _winner), 26, gold, TextAnchor.MiddleCenter, new Vector2(0, -142), new Vector2(580, 34));

        // ── XP bar ──
        var xb = UI("Xp", root); Place(xb, new Vector2(0.5f, 0.5f), new Vector2(15, -340), new Vector2(1300, 60));
        var lvd = Disc(xb.transform, "Lv", new Vector2(-610, 0), 64, gold); _lvDisc = lvd.rectTransform;
        _lvT = Label(lvd.transform, "", 30, UIKit.Ink, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(64, 64)); _lvT.fontStyle = FontStyle.Bold;
        var track = Card(xb.transform, "Track", new Vector2(-40, 0), new Vector2(1040, 22), new Color(1, 1, 1, 0.16f));
        var f = UI("Fill", track.transform, typeof(Image)); _xpFill = RT(f); _xpFill.anchorMin = Vector2.zero; _xpFill.anchorMax = new Vector2(0, 1); _xpFill.offsetMin = _xpFill.offsetMax = Vector2.zero;
        UIKit.Rounded(f.GetComponent<Image>(), UIKit.Pink).raycastTarget = false;
        _xpCap = Label(xb.transform, "", 26, Color.white, TextAnchor.MiddleRight, new Vector2(530, 0), new Vector2(300, 40));
        _lvUp = Label(xb.transform, L("res.levelup"), 40, gold, TextAnchor.MiddleCenter, new Vector2(-40, 46), new Vector2(600, 50)).gameObject;
        UIKit.Title(_lvUp.GetComponent<Text>()); _lvUp.GetComponent<Text>().color = gold; _lvUp.SetActive(false);
        _xpT0 = _rowsEnd + (Opts.ReduceMotion ? 0.2f : 0.2f + FlyDur + 0.1f);
        { int nn = Fields(e).Count; float st = 1200f / (nn - 1); _xpFrom = new Vector2(-600f + st * ReachedIndex(e, nn), 186f); }
        SetXp(0f);

        // ── buttons ──
        Btn(root, L("res.profile"), false, new Vector2(-470, -452), new Vector2(300, 96), () => { Hide(); RaceManager.Instance?.ReturnToMainMenu(); ProfilePanel.Show(1); }, 30);
        Btn(root, L("res.home"), false, new Vector2(-140, -452), new Vector2(300, 96), () => { Hide(); RaceManager.Instance?.ReturnToMainMenu(); }, 30);
        Btn(root, L("res.again"), true, new Vector2(400, -452), new Vector2(520, 110), () => { Hide(); RaceManager.Instance?.PlayAgain(); }, 40);

        // KRIS 21:36: rate the maps of this show (stars + comment), top-right under the coin pill
        var rmaps = new List<string>();
        foreach (var rr in e.rounds) if (rr != null && !string.IsNullOrEmpty(rr.map)) { rmaps.Remove(rr.map); rmaps.Add(rr.map); }
        MapRating.Chip(root, new Vector2(600, 345), rmaps);

        Tick(0f);
    }

    /// U33 «NEW RECORD» stamp: tilted gold plate with dark text (text, not colour-only).
    public static GameObject Stamp(Transform p, string text, Vector2 pos, float w, int fs, float rot = -7f)
    {
        var g = UI("PB", p, typeof(Image)); Place(g, new Vector2(0.5f, 0.5f), pos, new Vector2(w, fs + 18));
        var im = UIKit.Rounded(g.GetComponent<Image>(), new Color(1f, 0.82f, 0.25f)); im.raycastTarget = false;
        var ol = g.AddComponent<Outline>(); ol.effectColor = UIKit.PinkD; ol.effectDistance = new Vector2(3, -3);
        var t = Label(g.transform, text, fs, UIKit.Ink, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(w, fs + 18)); Fill(RT(t.gameObject));
        t.fontStyle = FontStyle.Bold;
        g.transform.localRotation = Quaternion.Euler(0, 0, rot);
        return g;
    }

    static void UIHLine(Transform p, Vector2 pos, float w)
    {
        var g = UI("Line", p, typeof(Image)); Place(g, new Vector2(0.5f, 0.5f), pos, new Vector2(w, 2));
        g.GetComponent<Image>().color = new Color(1, 1, 1, 0.12f); g.GetComponent<Image>().raycastTarget = false;
    }

    void SetXp(float k)
    {
        if (!_g.valid)
        {
            int lv = CoinHud.Level, xp = CoinHud.Xp, need = CoinHud.XpToNext(lv);
            _lvT.text = lv.ToString(); _xpFill.anchorMax = new Vector2(Mathf.Clamp01(xp / (float)need), 1);
            _xpCap.text = xp + " / " + need + " XP"; return;
        }
        // from (lv0, xp0) to (lv1, xp1) through any level-ups, as one 0..1 progress
        int gained = Mathf.RoundToInt(_g.xp * Mathf.Clamp01(k));
        int l = Mathf.Max(1, _g.lv0), x = _g.xp0 + gained;
        while (x >= CoinHud.XpToNext(l) && l < _g.lv1) { x -= CoinHud.XpToNext(l); l++; }
        if (k >= 1f) { l = _g.lv1; x = _g.xp1; }
        int nd = CoinHud.XpToNext(l);
        _lvT.text = l.ToString();
        _xpFill.anchorMax = new Vector2(Mathf.Clamp01(x / (float)nd), 1);
        _xpCap.text = "+" + gained + " XP   " + x + " / " + nd;
        bool up = l > _g.lv0;
        if (up && !_lvUp.activeSelf) { _lvUp.SetActive(true); _lvUp.GetComponent<Text>().text = string.Format(L("res.levelup"), l); Sfx.Play("finish"); }
    }

    /// U59: content anchored to the safe area and scaled down when the safe area is smaller than 1920x1080
    void FitSafe()
    {
        var cr = transform.parent as RectTransform; if (cr == null || Screen.width <= 0 || Screen.height <= 0) return;
        var s = SafeArea.Rect; var cs = cr.rect.size;
        if (s == _lastSafe && cs == _lastCanvas) return;
        _lastSafe = s; _lastCanvas = cs;
        _content.anchorMin = new Vector2(s.xMin / Screen.width, s.yMin / Screen.height);
        _content.anchorMax = new Vector2(s.xMax / Screen.width, s.yMax / Screen.height);
        _content.offsetMin = _content.offsetMax = Vector2.zero;
        float w = cs.x * s.width / Screen.width, h = cs.y * s.height / Screen.height;
        _content.localScale = Vector3.one * Mathf.Min(1f, w / 1920f, h / 1080f);
    }

    void Update()
    {
        FitSafe();
        FlyTick();
        ProgTick();
        LevelUpCheck();
        if (_e == null || _done) { EscCheck(); return; }
        _t += Time.unscaledDeltaTime;
        Tick(_t);
        EscCheck();
    }

    // U32: once the XP bar has rolled over a level → full-screen level-up moment (once per match entry)
    static long _lvShownFor = -1; float _lvDoneT = -1f;
    void LevelUpCheck()
    {
        if (_e == null || !_done || !_g.valid || _g.lv1 <= _g.lv0) { _lvDoneT = -1f; return; }
        long key = _e.t * 1000 + _g.lv1;
        if (_lvShownFor == key) return;
        if (_lvDoneT < 0f) { _lvDoneT = Time.unscaledTime; return; }
        if (Time.unscaledTime - _lvDoneT < 0.6f) return;
        _lvShownFor = key; LevelUpMoment.Show(_g.lv0, _g.lv1);
    }

    void EscCheck()
    {
        var kb = Keyboard.current;
        if (kb == null || LevelUpMoment.IsOpen || MapRating.IsOpen) return;
        if (kb.enterKey.wasPressedThisFrame) { Hide(); RaceManager.Instance?.PlayAgain(); }
        else if (kb.escapeKey.wasPressedThisFrame) { Hide(); RaceManager.Instance?.ReturnToMainMenu(); }
    }

    void Tick(float t)
    {
        // fade/slide in
        float a = Mathf.Clamp01(t / 0.25f), ea = 1f - Mathf.Pow(1f - a, 3f);
        _cg.alpha = ea; _content.anchoredPosition = new Vector2(0, (1f - ea) * -40f);
        // timeline nodes light one by one
        int nodes = Fields(_e).Count;
        float lit = Mathf.Clamp((t - 0.2f) / 0.14f, 0f, nodes + 1f);
        if (t >= 99f) lit = nodes + 1f;
        if (Mathf.Floor(lit) != Mathf.Floor(_tlLit) || (t >= 99f && _tlLit < nodes + 1f))
        {
            for (int i = _tlHost.childCount - 1; i >= 0; i--) Destroy(_tlHost.GetChild(i).gameObject);
            Timeline(_tlHost, _e, new Vector2(0, 186), 1200, Mathf.Floor(lit) + 0.6f);
            if (_tlLit >= 0f && Mathf.Floor(lit) <= ReachedIndex(_e, nodes) + 1 && t < 99f) Sfx.Play("beep", 0.5f);
            _tlLit = lit;
        }
        // reward rows count up one after another
        int shown = 0;
        foreach (var r in _rows)
        {
            float k = Mathf.Clamp01((t - r.t0) / 0.4f);
            r.row.gameObject.SetActive(t >= r.t0 - 0.05f);
            r.row.anchoredPosition = new Vector2((1f - Mathf.Min(1f, (t - r.t0 + 0.05f) / 0.15f)) * -30f, r.row.anchoredPosition.y);
            int v = Mathf.RoundToInt(r.amount * k);
            r.val.text = "+" + v; shown += v;
            if (k > 0f && k < 1f && Mathf.FloorToInt((t - r.t0) * 20f) != Mathf.FloorToInt((t - Time.unscaledDeltaTime - r.t0) * 20f)) Sfx.Play("coin", 0.35f, 0.04f);
        }
        _totalT.text = shown.ToString();
        // U64: coins leave each row as it starts counting, the pill follows them FlyDur later
        bool motion = !Opts.ReduceMotion && t < 99f;
        float lag = Opts.ReduceMotion ? 0f : FlyDur;
        int toPill = 0;
        for (int i = 0; i < _rows.Count; i++)
        {
            var r = _rows[i];
            toPill += Mathf.RoundToInt(r.amount * Mathf.Clamp01((t - r.t0 - lag) / 0.4f));
            if (motion && t >= r.t0 && !_rowFlown.Contains(i) && r.amount > 0)
            {
                _rowFlown.Add(i);
                Vector2 from = new Vector2(-330f + 272f, -128f + r.row.anchoredPosition.y);
                int n = Mathf.Clamp(r.amount / 5, 3, 6);
                for (int k = 0; k < n; k++) SpawnFly(true, from, PillCoinPos(), Time.unscaledTime + k * 0.07f);
            }
        }
        if (_pillT != null) _pillT.text = (_pillStart + Mathf.Min(toPill, _total)).ToString();
        if (motion && !_xpFlown && t >= _rowsEnd + 0.1f && _g.valid && _g.xp > 0)
        {
            _xpFlown = true;
            Vector2 b = new Vector2(15f - 610f, -340f);
            for (int k = 0; k < 6; k++) SpawnFly(false, _xpFrom, b, Time.unscaledTime + k * 0.05f);
        }
        SetXp(Mathf.Clamp01((t - _xpT0) / 0.9f));
        // U35: after the rewards counted, the right card flips to ПРОГРЕСС (unless the player picked a tab) and the bars fill
        if (_prog.Count > 0 && !_tabUser && _progT0 < 0f && (t >= _rowsEnd + 0.3f || t >= 99f)) { ShowTab(true); _progT0 = t >= 99f ? -99f : Time.unscaledTime; }
        if (t >= 99f || t > _xpT0 + 1.0f) { _done = true; foreach (var r in _rows) { r.row.gameObject.SetActive(true); r.val.text = "+" + r.amount; } _totalT.text = _total.ToString(); SetXp(1f); if (_pillT != null) _pillT.text = _pillEnd.ToString(); }
    }

    // ── U35 achievement progress ───────────────────────────────────────────
    GameObject _statsBody, _progBody; (Image bg, Text t) _tabM, _tabP; GameObject _tabDot; bool _tabUser, _onProg; float _progT0 = -1f;
    class ProgRow { public Achievements.Def d; public float from, to; public RectTransform fill; public Text val; public GameObject btn; public Image medal; public RectTransform host; }
    readonly List<ProgRow> _prog = new List<ProgRow>();

    (Image, Text) TabChip(Transform p, string label, Vector2 pos, Action click)
    {
        var g = UI("Tab_" + label, p, typeof(Image), typeof(Button)); Place(g, new Vector2(0.5f, 0.5f), pos, new Vector2(170, 42));
        var im = UIKit.Rounded(g.GetComponent<Image>(), new Color(1, 1, 1, 0.06f));
        var t = Label(g.transform, label, 24, UIKit.Muted, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(170, 42)); Fill(RT(t.gameObject));
        t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = 24; t.horizontalOverflow = HorizontalWrapMode.Wrap;
        var b = g.GetComponent<Button>(); b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { Sfx.Play("click"); click(); });
        return (im, t);
    }

    void ShowTab(bool prog)
    {
        _onProg = prog && _prog.Count > 0;
        if (_statsBody != null) _statsBody.SetActive(!_onProg);
        if (_progBody != null) _progBody.SetActive(_onProg);
        void Style((Image bg, Text t) tab, bool on)
        {
            if (tab.bg == null) return;
            tab.bg.color = on ? UIKit.Pink : new Color(1, 1, 1, 0.06f);
            tab.t.color = on ? UIKit.Ink : UIKit.Muted;
        }
        Style(_tabM, !_onProg); Style(_tabP, _onProg);
        if (_tabP.bg != null) _tabP.bg.gameObject.SetActive(_prog.Count > 0);
        if (_onProg && _progT0 < 0f && _progT0 > -50f) _progT0 = Time.unscaledTime;
        if (_tabDot != null) _tabDot.SetActive(ClaimableShown() > 0);
    }

    int ClaimableShown() { int n = 0; foreach (var r in _prog) if (r.btn != null && r.btn.activeSelf) n++; return n; }

    static float Frac(Achievements.Def d, int v, int floor, int goal) => goal <= floor ? 1f : Mathf.Clamp01((v - floor) / (float)(goal - floor));

    void BuildProgress()
    {
        // which achievements this match moved (or that wait to be claimed); demo / no snapshot = the 3 closest to their next tier
        var cand = new List<(Achievements.Def d, int from, int to, bool claim, float score)>();
        foreach (var d in Achievements.ALL)
        {
            int v = Achievements.Value(d), s0 = Achievements.StartValue(d);
            bool claim = Achievements.Reached(d) > Achievements.Claimed(d);
            int fl = Achievements.Floor(d, v), go = Achievements.Goal(d, v);
            float fr = v >= d.t[2] ? 1f : Frac(d, v, fl, go);
            if (s0 < 0)
            {
                if (!claim && v >= d.t[2]) continue;
                int from = Mathf.Max(fl, v - Mathf.Max(1, (go - fl) / 6));
                cand.Add((d, from, v, claim, (claim ? 10f : 0f) + fr));
            }
            else if (claim || v > s0) cand.Add((d, s0, v, claim, (claim ? 10f : 0f) + fr + (v > s0 ? 1f : 0f)));
        }
        cand.Sort((a, b) => b.score.CompareTo(a.score));
        var host = _progBody.transform;
        for (int i = 0; i < cand.Count && i < 3; i++)
        {
            var c = cand[i]; var d = c.d;
            int fl = Achievements.Floor(d, c.to), go = Achievements.Goal(d, c.to);
            var r = new ProgRow { d = d, from = c.to >= d.t[2] && c.from >= d.t[2] ? 1f : Frac(d, c.from, fl, go), to = c.to >= d.t[2] ? 1f : Frac(d, c.to, fl, go) };
            if (c.claim) r.to = 1f;   // the tier is reached: full gold bar until claimed
            var row = UI("P" + i, host); r.host = Place(row, new Vector2(0.5f, 0.5f), new Vector2(0, 64 - i * 92), new Vector2(570, 84));
            var rb = UI("Bg", row.transform, typeof(Image)); Fill(RT(rb)); UIKit.Rounded(rb.GetComponent<Image>(), new Color(1, 1, 1, 0.06f)).raycastTarget = false;
            int tierNow = Mathf.Max(Achievements.Claimed(d), 0);
            r.medal = Disc(row.transform, "Medal", new Vector2(-240, 0), 60, Achievements.TIER_COL[tierNow]);
            var ic = LobbyV2.Icon(r.medal.transform, d.icon, 34, UIKit.Ink); ic.raycastTarget = false;
            var nm = Label(row.transform, RU ? d.ru : d.en, 26, Color.white, TextAnchor.MiddleLeft, new Vector2(-30, 18), new Vector2(360, 34));
            nm.horizontalOverflow = HorizontalWrapMode.Wrap; nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 16; nm.resizeTextMaxSize = 26;
            var track = Card(row.transform, "Track", new Vector2(-30, -18), new Vector2(360, 14), new Color(1, 1, 1, 0.14f));
            var f = UI("Fill", track.transform, typeof(Image)); r.fill = RT(f); r.fill.anchorMin = Vector2.zero; r.fill.anchorMax = new Vector2(r.from, 1); r.fill.offsetMin = r.fill.offsetMax = Vector2.zero;
            UIKit.Rounded(f.GetComponent<Image>(), c.claim ? new Color(1f, 0.82f, 0.25f) : UIKit.Pink).raycastTarget = false;
            r.val = Label(row.transform, Mathf.Min(c.to, go) + " / " + go, 24, UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(210, 0), new Vector2(140, 40));
            if (c.claim)
            {
                int coins = 0; for (int k = Achievements.Claimed(d); k < Achievements.Reached(d); k++) coins += Achievements.TIER_COINS[k];
                var pr = r;
                r.btn = Btn(row.transform, (RU ? "ЗАБРАТЬ +" : "CLAIM +") + coins, true, new Vector2(210, 0), new Vector2(150, 58), () => ClaimRow(pr), 22);
                var bl = r.btn.GetComponentInChildren<Text>(); bl.resizeTextForBestFit = true; bl.resizeTextMinSize = 14; bl.resizeTextMaxSize = 22; bl.horizontalOverflow = HorizontalWrapMode.Wrap;
                r.val.gameObject.SetActive(false);
            }
            _prog.Add(r);
        }
        if (_tabP.bg != null)
        {
            var dot = Disc(_tabP.bg.transform, "Dot", new Vector2(80, 16), 18, new Color(0.95f, 0.22f, 0.25f)); _tabDot = dot.gameObject;
        }
    }

    void ClaimRow(ProgRow r)
    {
        if (r.btn == null) return;
        int coins = Achievements.Claim(r.d);
        Vector2 from = new Vector2(360f, -128f) + r.host.anchoredPosition + new Vector2(210f, 0f);
        r.btn.SetActive(false);
        r.val.gameObject.SetActive(true); r.val.text = RU ? "ПОЛУЧЕНО" : "CLAIMED"; r.val.color = new Color(0.55f, 0.95f, 0.55f);
        r.medal.color = Achievements.TIER_COL[Achievements.Claimed(r.d)];
        r.to = 1f; r.fill.anchorMax = new Vector2(1f, 1f);
        _pillStart += coins; _pillEnd += coins;
        if (!Opts.ReduceMotion && _t < 99f)
        {
            for (int k = 0; k < Mathf.Clamp(coins / 10, 3, 6); k++) SpawnFly(true, from, PillCoinPos(), Time.unscaledTime + k * 0.07f);
            if (_done && _pillT != null) StartCoroutine(PillLater(FlyDur + 0.35f));
        }
        else { if (_pillT != null) _pillT.text = _pillEnd.ToString(); _pillBump = Time.unscaledTime; Sfx.Play("coin", 0.5f); }
        if (_tabDot != null) _tabDot.SetActive(ClaimableShown() > 0);
    }
    System.Collections.IEnumerator PillLater(float s) { yield return new WaitForSecondsRealtime(s); if (_pillT != null) _pillT.text = _pillEnd.ToString(); }

    void ProgTick()
    {
        if (!_onProg || _prog.Count == 0) return;
        float k = _progT0 <= -50f || Opts.ReduceMotion ? 1f : Mathf.Clamp01((Time.unscaledTime - _progT0 - 0.15f) / 0.7f);
        k = 1f - Mathf.Pow(1f - k, 3f);
        foreach (var r in _prog) if (r.fill != null) r.fill.anchorMax = new Vector2(Mathf.Lerp(r.from, r.to, k), 1f);
    }

    // ── U64 fly-ins ────────────────────────────────────────────────────────
    Vector2 PillCoinPos() => _pill != null ? _pill.anchoredPosition + new Vector2(-88f, 0f) : new Vector2(702f, 466f);

    void SpawnFly(bool coin, Vector2 a, Vector2 b, float t0)
    {
        RectTransform rt;
        if (coin)
        {
            var g = UI("FlyCoin", _content, typeof(RawImage)); var ri = g.GetComponent<RawImage>();
            ri.texture = Resources.Load<Texture2D>("UI/ic_coin"); ri.raycastTarget = false;
            rt = Place(g, new Vector2(0.5f, 0.5f), a, new Vector2(46, 46));
        }
        else
        {
            var d = Disc(_content, "XpMote", a, 26, new Color(1f, 0.93f, 0.70f));
            var o = d.gameObject.AddComponent<Outline>(); o.effectColor = new Color(1f, 0.85f, 0.35f, 0.9f); o.effectDistance = new Vector2(2, -2);
            rt = d.rectTransform;
        }
        rt.gameObject.SetActive(false);
        _fly.Add((rt, a, b, t0, FlyDur, coin));
    }

    void FlyTick()
    {
        float now = Time.unscaledTime;
        for (int i = _fly.Count - 1; i >= 0; i--)
        {
            var f = _fly[i];
            if (f.rt == null) { _fly.RemoveAt(i); continue; }
            if (_t >= 99f) { Destroy(f.rt.gameObject); _fly.RemoveAt(i); continue; }   // skipped
            float u = (now - f.t0) / f.dur;
            if (u < 0f) continue;
            f.rt.gameObject.SetActive(true);
            if (u >= 1f)
            {
                Destroy(f.rt.gameObject); _fly.RemoveAt(i);
                if (f.coin) { _pillBump = now; Sfx.Play("coin", 0.3f, 0.05f); } else _lvBump = now;
                continue;
            }
            // arc: rises first, then curves into the target, accelerating
            float e = u * u * (3f - 2f * u);
            Vector2 ctl = new Vector2(Mathf.Lerp(f.a.x, f.b.x, 0.25f), Mathf.Max(f.a.y, f.b.y) + (f.coin ? 140f : 90f));
            Vector2 p = Vector2.Lerp(Vector2.Lerp(f.a, ctl, e), Vector2.Lerp(ctl, f.b, e), e);
            f.rt.anchoredPosition = p;
            f.rt.localScale = Vector3.one * (u < 0.15f ? Mathf.Lerp(0.5f, 1.1f, u / 0.15f) : Mathf.Lerp(1.1f, 0.75f, (u - 0.15f) / 0.85f));
        }
        Bump(_pill, now - _pillBump, 0.10f);
        Bump(_lvDisc, now - _lvBump, 0.16f);
    }

    static void Bump(RectTransform r, float b, float amp)
    {
        if (r == null) return;
        r.localScale = Vector3.one * (b >= 0f && b < 0.22f ? 1f + amp * Mathf.Sin(b / 0.22f * Mathf.PI) : 1f);
    }
}
