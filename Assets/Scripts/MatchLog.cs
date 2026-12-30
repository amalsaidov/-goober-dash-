using System;
using System.Collections.Generic;
using UnityEngine;

/// U3: per-match history for the Profile (local only, PlayerPrefs). Versioned store, newest first, last 50 matches.
/// Each entry is kept as its own JSON string so one corrupt entry is skipped instead of breaking the whole log.
/// Fed by RaceManager (Begin / Round / End) and the human PlayerController / RacePlayer (jump, dash, fall counters).
public static class MatchLog
{
    [Serializable] public class RoundRec { public int r; public string map = ""; public int place; public int field; public bool assist; }
    [Serializable] public class Entry
    {
        public long t;                 // unix seconds (local clock) when the match ended
        public int hero;
        public List<RoundRec> rounds = new List<RoundRec>();
        public string reached = "R1";  // R1 / R2 / R3 / FINAL / WIN
        public int place;              // final placing in the whole match (1 = champion)
        public int field = 32;         // racers at the start of the match
        public bool won, left;
        public float time;             // seconds raced (sum of rounds)
        public int coins, xp;
        public int dashes, jumps, falls;
        public string pb = "";       // U33 personal bests set in this match: p place, t win time, s win streak, d dashes
        public bool one;               // #148: a one-round race (quick race / size tile), not the 4-round show
    }
    [Serializable] class Store { public int v = 1; public List<string> items = new List<string>(); }

    const string KEY = "matchlog_v1";
    const int MAX = 50;
    static List<Entry> _cache;

    // ── live match ─────────────────────────────────────────────────────────
    static Entry _cur;
    static float _t0, _roundT0;
    static int _coins0, _xp0;
    public static bool Live => _cur != null;
    /// U21: the match in progress (read-only use: the between-rounds path overlay).
    public static Entry Current => _cur;
    /// U31: the match that just ended, waiting for the results screen (cleared when shown or when a new match begins).
    public static Entry Pending;

    public static void Jump()  { if (_cur != null) _cur.jumps++; }
    public static void Dash()  { if (_cur != null) _cur.dashes++; }
    public static void Fall()  { if (_cur != null) _cur.falls++; }

    static int TotalXp() { int lv = CoinHud.Level, s = CoinHud.Xp; for (int i = 1; i < lv; i++) s += CoinHud.XpToNext(i); return s; }

    public static void Begin(int hero, int field, bool one = false)
    {
        try
        {
            _cur = new Entry { hero = Mathf.Max(0, hero), field = Mathf.Max(1, field), one = one };
            Pending = null; CoinHud.Last = default;
            _t0 = _roundT0 = Time.time; _coins0 = CoinHud.Coins; _xp0 = TotalXp();
            Achievements.MatchStart();   // U35
        }
        catch (Exception e) { Debug.LogWarning("[MatchLog] begin " + e.Message); _cur = null; }
    }

    public static void RoundStart() { _roundT0 = Time.time; }

    public static void Round(int round, string map, int place, int field, bool assist = false)
    {
        if (_cur == null) return;
        _cur.rounds.RemoveAll(x => x.r == round);
        _cur.rounds.Add(new RoundRec { r = round, map = map ?? "", place = place, field = field, assist = assist });
        _cur.time += Mathf.Max(0f, Time.time - _roundT0);
    }

    /// Match over for the human. final = the 4-player super round was reached.
    public static void End(bool won, int place, int round, bool final, string finalMap)
    {
        if (_cur == null) return;
        try
        {
            var e = _cur; _cur = null;
            if (final && !e.rounds.Exists(x => x.r == round))
            {
                e.rounds.Add(new RoundRec { r = round, map = finalMap ?? "", place = place, field = Mathf.Min(4, Mathf.Max(place, 2)) });
                e.time += Mathf.Max(0f, Time.time - _roundT0);
            }
            e.won = won; e.place = Mathf.Max(1, place);
            e.reached = won ? "WIN" : final ? "FINAL" : "R" + Mathf.Clamp(round, 1, 3);
            e.coins = Mathf.Max(0, CoinHud.Coins - _coins0);
            e.xp = Mathf.Max(0, TotalXp() - _xp0);
            e.t = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            e.pb = Bests(e);
            Add(e);
            Pending = e;
            Achievements.OnMatch(e);   // U7
            Missions.OnMatch(e);       // U14
            Debug.Log($"[MatchLog] {e.reached} place {e.place} rounds {e.rounds.Count} +{e.coins}c +{e.xp}xp j{e.jumps} d{e.dashes} f{e.falls}");
        }
        catch (Exception ex) { Debug.LogWarning("[MatchLog] end " + ex.Message); }
    }

    /// U33: which personal bests this match beats (needs at least one earlier finished match; "left" entries don't count).
    public static string Bests(Entry e)
    {
        int n = 0, bestPlace = int.MaxValue, maxDash = 0, maxStreak = 0, run = 0; float bestWin = float.MaxValue;
        var l = All();
        for (int i = l.Count - 1; i >= 0; i--)   // oldest → newest for streaks
        {
            var x = l[i]; if (x == null || x.left) continue;
            n++;
            bestPlace = Mathf.Min(bestPlace, x.place); maxDash = Mathf.Max(maxDash, x.dashes);
            if (x.won) { run++; if (x.time > 1f) bestWin = Mathf.Min(bestWin, x.time); } else run = 0;
            maxStreak = Mathf.Max(maxStreak, run);
        }
        if (n == 0) return "";
        var sb = new System.Text.StringBuilder();
        if (e.place < bestPlace) sb.Append('p');
        if (e.won && e.time > 1f && e.time < bestWin) sb.Append('t');
        if (e.won && run + 1 > maxStreak && run + 1 >= 2) sb.Append('s');
        if (e.dashes > maxDash && e.dashes > 0) sb.Append('d');
        return sb.ToString();
    }
    /// Current win streak including e (for the stamp text).
    public static int StreakWith(Entry e)
    {
        if (e == null || !e.won) return 0;
        int run = 1; foreach (var x in All()) { if (x == e) continue; if (x == null || x.left) continue; if (x.won) run++; else break; }
        return run;
    }

    /// Leaving mid-match (pause → exit) logs a "left" entry.
    public static void Abandon(int round)
    {
        if (_cur == null) return;
        var e = _cur; _cur = null;
        e.left = true; e.reached = "R" + Mathf.Clamp(round, 1, 3); e.place = e.rounds.Count > 0 ? e.rounds[e.rounds.Count - 1].place : e.field;
        e.time += Mathf.Max(0f, Time.time - _roundT0);
        e.t = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Add(e);
        Debug.Log($"[MatchLog] LEFT at {e.reached} place {e.place}");
    }

    /// U78: forget the cache after a progress reset.
    public static void Forget() { _cache = null; _cur = null; Pending = null; }

    // ── storage ────────────────────────────────────────────────────────────
    public static List<Entry> All()
    {
        if (_cache != null) return _cache;
        _cache = new List<Entry>();
        Store s = null;
        try { var j = PlayerPrefs.GetString(KEY, ""); if (j.Length > 0) s = JsonUtility.FromJson<Store>(j); }
        catch (Exception e) { Debug.LogWarning("[MatchLog] store unreadable: " + e.Message); }
        if (s?.items != null)
            foreach (var it in s.items)
            {
                try { var e = JsonUtility.FromJson<Entry>(it); if (e != null && e.t > 0) { if (e.rounds == null) e.rounds = new List<RoundRec>(); _cache.Add(e); } }
                catch { /* corrupt entry → skipped */ }
            }
        return _cache;
    }

    static void Add(Entry e)
    {
        var l = All();
        l.Insert(0, e);
        while (l.Count > MAX) l.RemoveAt(l.Count - 1);
        var s = new Store();
        foreach (var x in l) s.items.Add(JsonUtility.ToJson(x));
        PlayerPrefs.SetString(KEY, JsonUtility.ToJson(s));
        PlayerPrefs.Save();
    }

    /// ?histdemo=1 review aid: fills an empty log with a few sample matches so the History tab can be screenshotted.
    public static void DemoIfEmpty()
    {
        if (All().Count > 0) return;
        var rnd = new System.Random(7);
        string[] maps = { "Hanami Festival" };
        string[] reach = { "WIN", "R1", "FINAL", "R2", "R3", "R1", "R2" };
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        for (int i = reach.Length - 1; i >= 0; i--)
        {
            var e = new Entry { hero = i % 5, reached = reach[i], won = reach[i] == "WIN", t = now - (i * 5400 + 600) - (i > 3 ? 86400 * (i - 2) : 0) };
            int rr = e.won || e.reached == "FINAL" ? 4 : e.reached[1] - '0';
            int[] field = { 32, 16, 8, 4 };
            for (int r = 1; r <= rr; r++)
            {
                bool last = r == rr && !e.won;
                int pl = last ? field[r - 1] / 2 + 1 + rnd.Next(field[r - 1] / 2) : 1 + rnd.Next(field[r - 1] / 2);
                if (e.won && r == rr) pl = 1;
                e.rounds.Add(new RoundRec { r = r, map = r == 4 ? "Sakura Spire" : maps[0], place = Mathf.Min(pl, field[r - 1]), field = field[r - 1] });
            }
            e.place = e.won ? 1 : e.rounds[e.rounds.Count - 1].place;
            e.pb = e.won ? "pt" : i == 4 ? "d" : "";   // U33 review: some rows flagged
            e.coins = 20 + rnd.Next(80); e.xp = 40 + rnd.Next(120); e.time = 70 + rnd.Next(200);
            e.jumps = 40 + rnd.Next(60); e.dashes = 10 + rnd.Next(30); e.falls = rnd.Next(6);
            l_add(e);
        }
        void l_add(Entry e) => Add(e);
    }
}
