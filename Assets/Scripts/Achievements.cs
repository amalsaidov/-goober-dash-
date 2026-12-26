using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// UI 2.0 U7: 24 local achievements, bronze / silver / gold. Progress = PlayerPrefs only.
/// Metrics come from the career records (GameStats), the level, and cumulative counters fed by the human
/// PlayerController (jumps, double jumps, wall kicks, super jumps, dashes), coins, hub secrets and MatchLog.End.
/// Counters are kept in memory and written at match end / round finish / hub secret / when the profile opens
/// (no PlayerPrefs write per jump — that is an IndexedDB write on WebGL).
/// U8: reaching a tier queues a small top-centre toast (AchToast, never over the countdown); the tier's coins and
/// points are given only on «Забрать» in Profile → Achievements; points fill a track with 4 milestone rewards.
public static class Achievements
{
    public struct Def
    {
        public string id, icon, en, ru, den, dru; public int[] t;
        public Def(string id, string icon, string en, string ru, string den, string dru, int b, int s, int g)
        { this.id = id; this.icon = icon; this.en = en; this.ru = ru; this.den = den; this.dru = dru; t = new[] { b, s, g }; }
    }

    // {0} = the next goal
    public static readonly Def[] ALL =
    {
        new Def("games",   "flag",    "First Steps",      "Первые шаги",      "Play {0} matches",                 "Сыграй матчей: {0}",              1, 10, 50),
        new Def("wins",    "crown",   "Champion",         "Чемпион",          "Win {0} matches",                  "Выиграй матчей: {0}",             1, 5, 25),
        new Def("podium",  "trophy",  "On the Podium",    "На пьедестале",    "Finish a round top-3 {0} times",   "Финишируй в топ-3 раунда: {0}",   3, 15, 60),
        new Def("rounds",  "shield",  "Survivor",         "Выживший",         "Qualify from {0} rounds",          "Пройди раундов: {0}",             5, 30, 120),
        new Def("final",   "star",    "Finalist",         "Финалист",         "Reach the final {0} times",        "Дойди до финала: {0}",            1, 10, 40),
        new Def("streak",  "crown",   "Hot Streak",       "Серия побед",      "Win {0} matches in a row",         "Выиграй подряд: {0}",             2, 3, 5),
        new Def("round1",  "flag",    "First Across",     "Первым на финише", "Finish a round 1st {0} times",     "Приди первым в раунде: {0}",      1, 10, 40),
        new Def("perfect", "star",    "Flawless",         "Безупречно",       "Win without a fall {0} times",     "Победи без падений: {0}",         1, 3, 10),
        new Def("dash",    "bolt",    "Dash After Dash",  "Рывок за рывком",  "Dash {0} times",                   "Сделай рывков: {0}",              100, 1000, 5000),
        new Def("jump",    "chev",    "Bouncy",           "Попрыгун",         "Jump {0} times",                   "Прыгни раз: {0}",                 200, 2000, 10000),
        new Def("hop",     "chev",    "Light Feet",       "Лёгкие ноги",      "Short hop {0} times",              "Низких прыжков: {0}",             50, 500, 2500),
        new Def("wall",    "swap",    "Wall Kicker",      "От стены",         "Kick off a wall {0} times",        "Прыжков от стены: {0}",           20, 200, 1000),
        new Def("super",   "bolt",    "Super Jump",       "Супер-прыжок",     "Dash + jump {0} times",            "Рывок + прыжок: {0}",             10, 100, 500),
        new Def("secret",  "search",  "Secret Seeker",    "Искатель тайн",    "Find {0} hub secrets",             "Найди тайников в хабе: {0}",      3, 15, 60),
        new Def("coin",    "target",  "Coin Collector",   "Сборщик монет",    "Pick up {0} coins on maps",        "Собери монет на картах: {0}",     50, 500, 3000),
        new Def("level",   "star",    "Experienced",      "Опытный",          "Reach level {0}",                  "Достигни уровня {0}",             3, 10, 25),
        new Def("heroes",  "users",   "Whole Team",       "Вся команда",      "Top-3 in a match with {0} heroes", "Топ-3 в матче разными героями: {0}", 1, 3, 5),
        new Def("loyal",   "user",    "Loyal Hero",       "Верный герой",     "{0} matches with one hero",        "Матчей одним героем: {0}",        10, 50, 200),
        new Def("clean",   "shield",  "Clean Run",        "Чистый забег",     "{0} matches without a fall",       "Матчей без падений: {0}",         1, 5, 20),
        new Def("quick",   "play",    "Quick Start",      "Быстрый старт",    "Play {0} quick races",             "Сыграй быстрых забегов: {0}",     1, 10, 50),
        new Def("train",   "clock",   "Practice",         "Тренировка",       "Clear {0} training runs",          "Пройди тренировок: {0}",          1, 5, 20),
        new Def("minutes", "clock",   "Marathon",         "Марафон",          "Race for {0} minutes",             "Пробеги минут: {0}",              10, 60, 300),
        new Def("days",    "list",    "Every Day",        "Каждый день",      "Play on {0} different days",       "Играй в разные дни: {0}",         2, 7, 30),
        new Def("fall",    "target",  "Tumbler",          "Неваляшка",        "Fall {0} times (and get back up)", "Упади раз: {0} (и встань)",       10, 100, 500),
    };

    public static readonly int[] TIER_COINS = { 20, 50, 120 }, TIER_PTS = { 5, 10, 20 };
    public static readonly int[] MS_PTS = { 50, 150, 300, 500 };
    public static readonly int[] MS_COINS = { 100, 0, 0, 500 };   // 1: frame «Лепесток», 2: title «Сакура-ас», 3: +500 and frame «Золотой фонарь»
    public static int MaxPoints { get { int s = 0; foreach (var p in TIER_PTS) s += p; return s * ALL.Length; } }

    static readonly Dictionary<string, int> _mem = new Dictionary<string, int>();
    static bool _dirty;
    static string K(string c) => "ach_c_" + c;

    // ── counters ────────────────────────────────────────────────────────────
    public static void Bump(string c, int n = 1)
    {
        if (!_mem.TryGetValue(c, out var v)) v = PlayerPrefs.GetInt(K(c), 0);
        _mem[c] = v + n; _dirty = true;
        if (n == 1) HubTutorial.On(c);   // U55 hub tutorial ticks
    }
    static int Count(string c) => _mem.TryGetValue(c, out var v) ? v : PlayerPrefs.GetInt(K(c), 0);
    public static void Save()
    {
        if (!_dirty) return; _dirty = false;
        foreach (var kv in _mem) PlayerPrefs.SetInt(K(kv.Key), kv.Value);
        PlayerPrefs.Save();
    }
    /// U78 progress reset
    public static void Reset()
    {
        _mem.Clear(); _dirty = false;
        foreach (var d in ALL) { PlayerPrefs.DeleteKey(K(d.id)); PlayerPrefs.DeleteKey("ach_t_" + d.id); PlayerPrefs.DeleteKey("ach_seen_" + d.id); }
        foreach (var c in new[] { "dash", "jump", "hop", "djump", "wall", "super", "secret", "coin", "final", "round1", "perfect", "clean", "quick", "train", "sec", "days", "fall" }) PlayerPrefs.DeleteKey(K(c));
        for (int h = 0; h < 16; h++) PlayerPrefs.DeleteKey("ach_top3_" + h);
        PlayerPrefs.DeleteKey("ach_ms"); PlayerPrefs.DeleteKey("ach_day"); PlayerPrefs.DeleteKey("ach_init");
    }

    public static int Value(Def d)
    {
        switch (d.id)
        {
            case "games": return GameStats.Games;
            case "wins": return GameStats.Wins;
            case "podium": return GameStats.Podiums;
            case "rounds": return GameStats.Rounds;
            case "streak": return GameStats.BestStreak;
            case "level": return CoinHud.Level;
            case "minutes": return Count("sec") / 60;
            case "heroes": { int n = 0; for (int h = 0; h < CharacterRunner.SETS.Length; h++) if (PlayerPrefs.GetInt("ach_top3_" + h, 0) > 0) n++; return n; }
            case "loyal": { int m = 0; for (int h = 0; h < CharacterRunner.SETS.Length; h++) m = Mathf.Max(m, GameStats.HeroGames(h)); return m; }
            default: return Count(d.id);
        }
    }
    /// 0 = none, 1 bronze, 2 silver, 3 gold
    public static int Reached(Def d) { int v = Value(d), r = 0; for (int i = 0; i < 3; i++) if (v >= d.t[i]) r = i + 1; return r; }
    public static int Claimed(Def d) => Mathf.Clamp(PlayerPrefs.GetInt("ach_t_" + d.id, 0), 0, 3);
    public static int Points { get { int s = 0; foreach (var d in ALL) for (int i = 0; i < Claimed(d); i++) s += TIER_PTS[i]; return s; } }
    public static int MilestonesClaimed => Mathf.Clamp(PlayerPrefs.GetInt("ach_ms", 0), 0, MS_PTS.Length);
    public static int Claimable { get { int n = 0; foreach (var d in ALL) if (Reached(d) > Claimed(d)) n++; int p = Points, m = MilestonesClaimed; if (m < MS_PTS.Length && p >= MS_PTS[m]) n++; return n; } }

    /// «Забрать»: gives every reached-but-unclaimed tier of d. Returns the coins given.
    public static int Claim(Def d)
    {
        int r = Reached(d), c = Claimed(d), coins = 0;
        if (r <= c) return 0;
        for (int i = c; i < r; i++) coins += TIER_COINS[i];
        PlayerPrefs.SetInt("ach_t_" + d.id, r);
        PlayerPrefs.SetInt("ach_seen_" + d.id, Mathf.Max(r, PlayerPrefs.GetInt("ach_seen_" + d.id, 0)));
        CoinHud.Add(coins); CoinHud.Flush(); PlayerPrefs.Save();
        Debug.Log($"[Ach] claim {d.id} tier {r} +{coins}c");
        return coins;
    }
    public static int ClaimMilestone()
    {
        int m = MilestonesClaimed; if (m >= MS_PTS.Length || Points < MS_PTS[m]) return -1;
        PlayerPrefs.SetInt("ach_ms", m + 1);
        if (m == 1) PlayerPrefs.SetInt("frame_own_petal", 1);
        if (m == 2) PlayerPrefs.SetInt("title_own_ace", 1);
        if (m == 3) PlayerPrefs.SetInt("frame_own_lantern", 1);
        if (MS_COINS[m] > 0) { CoinHud.Add(MS_COINS[m]); CoinHud.Flush(); }
        PlayerPrefs.Save();
        Debug.Log($"[Ach] milestone {m + 1} claimed");
        return MS_COINS[m];
    }
    public static string MilestoneLabel(int m, bool ru)
    {
        switch (m)
        {
            case 0: return "+100";
            case 1: return ru ? "Рамка «Лепесток»" : "Petal frame";
            case 2: return ru ? "Титул «Сакура-ас»" : "Sakura Ace title";
            default: return ru ? "+500 · рамка «Фонарь»" : "+500 · Lantern frame";
        }
    }

    // ── U35: values at match start, so the results screen can show what this match advanced ──
    static Dictionary<string, int> _start;
    public static void MatchStart()
    {
        try { _start = new Dictionary<string, int>(); foreach (var d in ALL) _start[d.id] = Value(d); }
        catch (Exception ex) { _start = null; Debug.LogWarning("[Ach] start " + ex.Message); }
    }
    /// value at match start, or -1 when unknown (demo / no snapshot)
    public static int StartValue(Def d) => _start != null && _start.TryGetValue(d.id, out var v) ? v : -1;
    /// next goal for a value (the gold goal once everything is reached)
    public static int Goal(Def d, int v) { for (int i = 0; i < 3; i++) if (v < d.t[i]) return d.t[i]; return d.t[2]; }
    /// lower bound of the current tier (0, bronze or silver goal)
    public static int Floor(Def d, int v) { int f = 0; for (int i = 0; i < 3; i++) if (v >= d.t[i]) f = d.t[i]; return Mathf.Min(f, d.t[2]); }

    // ── hooks ───────────────────────────────────────────────────────────────
    /// MatchLog.End: the finished match (quick or elimination).
    public static void OnMatch(MatchLog.Entry e)
    {
        if (e == null) return;
        try
        {
            if (e.won || e.reached == "FINAL") Bump("final");
            if (e.won && e.falls == 0) Bump("perfect");
            if (!e.left && e.falls == 0 && (e.won || e.rounds.Count >= 2)) Bump("clean");
            if (RaceManager.Mode == RaceManager.MatchMode.Quick) Bump("quick");
            if (!e.left && e.place <= 3) PlayerPrefs.SetInt("ach_top3_" + Mathf.Abs(e.hero) % 16, 1);
            Bump("sec", Mathf.RoundToInt(e.time));
            Bump("fall", e.falls);
            Day();
        }
        catch (Exception ex) { Debug.LogWarning("[Ach] " + ex.Message); }
        Check();
    }
    public static void OnRoundFinish(int place) { if (place == 1) Bump("round1"); Day(); Check(); }
    public static void OnTraining(float seconds) { Bump("train"); Bump("sec", Mathf.RoundToInt(seconds)); Day(); Check(); }
    static void Day()
    {
        string d = DateTime.Now.ToString("yyyy-MM-dd");
        if (PlayerPrefs.GetString("ach_day", "") == d) return;
        PlayerPrefs.SetString("ach_day", d); Bump("days");
    }

    /// Saves counters and queues a toast for every newly reached tier. The first call on an old save marks the
    /// current progress as seen silently (no flood of toasts) — the rewards still wait in the tab.
    public static void Check()
    {
        Save();
        bool init = PlayerPrefs.GetInt("ach_init", 0) == 1;
        foreach (var d in ALL)
        {
            int r = Reached(d), s = PlayerPrefs.GetInt("ach_seen_" + d.id, 0);
            if (r > s)
            {
                PlayerPrefs.SetInt("ach_seen_" + d.id, r);
                if (init) AchToast.Show(d, r);
            }
        }
        if (!init) PlayerPrefs.SetInt("ach_init", 1);
        PlayerPrefs.Save();
    }

    public static readonly Color[] TIER_COL = { new Color(0.42f, 0.45f, 0.53f), new Color(0.80f, 0.52f, 0.30f), new Color(0.80f, 0.85f, 0.92f), new Color(1f, 0.82f, 0.23f) };
    public static string TierName(int t, bool ru) => t <= 0 ? "" : ru ? new[] { "БРОНЗА", "СЕРЕБРО", "ЗОЛОТО" }[t - 1] : new[] { "BRONZE", "SILVER", "GOLD" }[t - 1];
}

/// U8: unlock toast — top-centre, 2 s, one at a time, waits while the 3-2-1 countdown is on screen.
public class AchToast : MonoBehaviour
{
    static AchToast _inst;
    readonly Queue<KeyValuePair<Achievements.Def, int>> _q = new Queue<KeyValuePair<Achievements.Def, int>>();
    RectTransform _card; CanvasGroup _cg; Text _title, _sub; Image _medal; RawImage _icon; float _t = -1f;
    const float DUR = 2.2f;

    public static void Show(Achievements.Def d, int tier)
    {
        if (_inst == null)
        {
            var go = new GameObject("AchToast"); DontDestroyOnLoad(go);
            _inst = go.AddComponent<AchToast>(); _inst.Build();
        }
        _inst._q.Enqueue(new KeyValuePair<Achievements.Def, int>(d, tier));
    }

    void Build()
    {
        var cv = gameObject.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 950;
        var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
        var card = LobbyV2.Panel(transform, "Card", LobbyV2.Hex(0x141924, 0.96f), 12);
        _card = LobbyV2.Place(card.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(620, 112));
        _cg = card.gameObject.AddComponent<CanvasGroup>(); _cg.alpha = 0f; _cg.blocksRaycasts = false; _cg.interactable = false;
        var edge = LobbyV2.Panel(card.transform, "Edge", LobbyV2.Yel, 4); LobbyV2.Place(edge.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(10, 112));
        _medal = LobbyV2.Panel(card.transform, "Medal", Color.white, 12);
        LobbyV2.Place(_medal.gameObject, new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(72, 0), new Vector2(80, 80));
        _icon = LobbyV2.Icon(_medal.transform, "star", 46, LobbyV2.Ink);
        _title = LobbyV2.T(card.transform, "", 22, LobbyV2.Yel, LobbyV2.Bold);
        LobbyV2.Place(_title.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(132, 22), new Vector2(470, 30));
        _sub = LobbyV2.T(card.transform, "", 34, LobbyV2.Txt, LobbyV2.HeavyI);
        LobbyV2.Place(_sub.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(132, -16), new Vector2(470, 44));
        _sub.horizontalOverflow = HorizontalWrapMode.Wrap; _sub.resizeTextForBestFit = true; _sub.resizeTextMinSize = 20; _sub.resizeTextMaxSize = 34;
    }

    static bool CountdownOn()
    {
        var ui = UIManager.Instance;
        return ui != null && ui.countdownPanel != null && ui.countdownPanel.activeInHierarchy;
    }

    void Update()
    {
        if (_t < 0f)
        {
            if (_q.Count == 0 || CountdownOn()) return;
            var it = _q.Dequeue(); bool ru = LobbyV2.Ru;
            _title.text = (ru ? "ДОСТИЖЕНИЕ · " : "ACHIEVEMENT · ") + Achievements.TierName(it.Value, ru);
            _sub.text = ru ? it.Key.ru : it.Key.en;
            _medal.color = Achievements.TIER_COL[Mathf.Clamp(it.Value, 0, 3)];
            _icon.texture = Resources.Load<Texture2D>("UI2/ic_" + it.Key.icon);
            _t = 0f; Sfx.Play("coin", 0.8f, 0f, 0f);
        }
        if (CountdownOn() && _t < 0.3f) { _cg.alpha = 0f; _t = -1f; return; }   // never over the countdown
        _t += Time.unscaledDeltaTime;
        float a = _t < 0.2f ? _t / 0.2f : _t > DUR - 0.3f ? Mathf.Max(0f, (DUR - _t) / 0.3f) : 1f;
        _cg.alpha = a;
        _card.anchoredPosition = new Vector2(0, -150 + (1f - Mathf.Min(1f, _t / 0.2f)) * 40f);
        if (_t >= DUR) { _cg.alpha = 0f; _t = -1f; }
    }
}
