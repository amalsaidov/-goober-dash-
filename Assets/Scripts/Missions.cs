using System;
using UnityEngine;

/// U14: local daily missions + weekly chest track (PlayerPrefs only, no backend).
/// Every local day 3 missions are drawn from a pool (date-seeded, never two of the same kind); one free swap a day.
/// A finished mission is claimed for coins + weekly points; the weekly track (resets Monday 00:00 local) has 3 chests
/// at 30 / 60 / 100 points. Progress comes from MatchLog.End (OnMatch) and the hub secret pickup (Bump("secret")).
public static class Missions
{
    public struct Def { public string id, kind, en, ru, icon; public int target, pts, coins; }

    public static readonly Def[] POOL =
    {
        new Def { id = "m2",  kind = "match",  target = 2,  pts = 10, coins = 15, icon = "play",   en = "Play 2 matches",              ru = "Сыграй 2 матча" },
        new Def { id = "r2",  kind = "rounds", target = 2,  pts = 20, coins = 25, icon = "flag",   en = "Clear 2 rounds",              ru = "Пройди 2 раунда" },
        new Def { id = "r4",  kind = "rounds", target = 4,  pts = 25, coins = 35, icon = "flag",   en = "Clear 4 rounds",              ru = "Пройди 4 раунда" },
        new Def { id = "d20", kind = "dash",   target = 20, pts = 15, coins = 20, icon = "bolt",   en = "Dash 20 times",               ru = "Сделай 20 рывков" },
        new Def { id = "d50", kind = "dash",   target = 50, pts = 20, coins = 30, icon = "bolt",   en = "Dash 50 times",               ru = "Сделай 50 рывков" },
        new Def { id = "j60", kind = "jump",   target = 60, pts = 15, coins = 20, icon = "chev",   en = "Jump 60 times",               ru = "Прыгни 60 раз" },
        new Def { id = "t8",  kind = "top8",   target = 1,  pts = 20, coins = 25, icon = "target", en = "Finish a match in the top 8", ru = "Закончи матч в топ-8" },
        new Def { id = "fin", kind = "final",  target = 1,  pts = 25, coins = 40, icon = "crown",  en = "Reach the final",             ru = "Дойди до финала" },
        new Def { id = "win", kind = "win",    target = 1,  pts = 30, coins = 60, icon = "trophy", en = "Win a match",                 ru = "Выиграй матч" },
        new Def { id = "sec", kind = "secret", target = 1,  pts = 10, coins = 15, icon = "search", en = "Find a secret in the lobby",  ru = "Найди секрет в лобби" },
        new Def { id = "c40", kind = "coins",  target = 40, pts = 15, coins = 20, icon = "UI/ic_coin", en = "Earn 40 coins in matches", ru = "Заработай 40 монет в матчах" },
        new Def { id = "nf",  kind = "nofall", target = 1,  pts = 20, coins = 25, icon = "shield", en = "Clear a round with no falls", ru = "Пройди раунд без падений" },
        new Def { id = "hr",  kind = "hero",   target = 1,  pts = 10, coins = 15, icon = "user",   en = "Play a match as {h}",         ru = "Сыграй матч за {h}" },
    };
    public static readonly int[] CHEST_AT = { 30, 60, 100 };
    public static readonly int[] CHEST_COINS = { 40, 80, 150 };

    static string Day => DateTime.Now.ToString("yyyyMMdd");
    static DateTime WeekStart { get { var n = DateTime.Now; int dow = ((int)n.DayOfWeek + 6) % 7; return n.Date.AddDays(-dow); } }
    static string Week => WeekStart.ToString("yyyyMMdd");

    static int[] _ids = new int[3], _prog = new int[3];
    static int _claim, _swaps, _wpts, _chest, _hero;
    static string _day, _week;

    // ── state ────────────────────────────────────────────────────────────────────────────────
    static void Load()
    {
        string d = Day, w = Week;
        if (_day == d && _week == w) return;
        if (PlayerPrefs.GetString("ms_week", "") != w)
        { PlayerPrefs.SetString("ms_week", w); PlayerPrefs.SetInt("ms_wpts", 0); PlayerPrefs.SetInt("ms_chest", 0); }
        if (PlayerPrefs.GetString("ms_day", "") != d) Roll(d);
        _week = w; _day = d;
        var ids = PlayerPrefs.GetString("ms_ids", "0,1,3").Split(',');
        var pr = PlayerPrefs.GetString("ms_prog", "0,0,0").Split(',');
        for (int i = 0; i < 3; i++)
        {
            _ids[i] = i < ids.Length && int.TryParse(ids[i], out var v) ? Mathf.Clamp(v, 0, POOL.Length - 1) : i;
            _prog[i] = i < pr.Length && int.TryParse(pr[i], out var p) ? Mathf.Max(0, p) : 0;
        }
        _claim = PlayerPrefs.GetInt("ms_claim", 0); _swaps = PlayerPrefs.GetInt("ms_swaps", 1);
        _wpts = PlayerPrefs.GetInt("ms_wpts", 0); _chest = PlayerPrefs.GetInt("ms_chest", 0);
        _hero = PlayerPrefs.GetInt("ms_hero", 1);
    }

    static void Roll(string d)
    {
        var rnd = new System.Random(int.Parse(d) * 7 + 3);
        var pick = new int[3]; int n = 0, guard = 0;
        while (n < 3 && guard++ < 200)
        {
            int k = rnd.Next(POOL.Length); bool dup = false;
            for (int j = 0; j < n; j++) if (POOL[pick[j]].kind == POOL[k].kind) dup = true;
            if (!dup) pick[n++] = k;
        }
        PlayerPrefs.SetString("ms_day", d);
        PlayerPrefs.SetString("ms_ids", pick[0] + "," + pick[1] + "," + pick[2]);
        PlayerPrefs.SetString("ms_prog", "0,0,0");
        PlayerPrefs.SetInt("ms_claim", 0); PlayerPrefs.SetInt("ms_swaps", 1);
        PlayerPrefs.SetInt("ms_hero", rnd.Next(CharacterRunner.SETS.Length));
        PlayerPrefs.Save();
    }

    static void Save()
    {
        PlayerPrefs.SetString("ms_ids", _ids[0] + "," + _ids[1] + "," + _ids[2]);
        PlayerPrefs.SetString("ms_prog", _prog[0] + "," + _prog[1] + "," + _prog[2]);
        PlayerPrefs.SetInt("ms_claim", _claim); PlayerPrefs.SetInt("ms_swaps", _swaps);
        PlayerPrefs.SetInt("ms_wpts", _wpts); PlayerPrefs.SetInt("ms_chest", _chest);
        PlayerPrefs.Save();
    }

    // ── read ─────────────────────────────────────────────────────────────────────────────────
    public static Def Get(int slot) { Load(); return POOL[_ids[slot]]; }
    public static string Text(int slot)
    {
        var d = Get(slot); string s = LobbyV2.Ru ? d.ru : d.en;
        return s.Replace("{h}", ProfilePanel.HERO_NAMES[_hero % ProfilePanel.HERO_NAMES.Length]);
    }
    public static int Progress(int slot) { Load(); return Mathf.Min(_prog[slot], POOL[_ids[slot]].target); }
    public static bool Done(int slot) => Progress(slot) >= Get(slot).target;
    public static bool Claimed(int slot) { Load(); return (_claim & (1 << slot)) != 0; }
    public static int Swaps { get { Load(); return _swaps; } }
    public static int WeekPts { get { Load(); return _wpts; } }
    public static bool ChestOpen(int i) { Load(); return (_chest & (1 << i)) != 0; }
    public static bool ChestReady(int i) => !ChestOpen(i) && WeekPts >= CHEST_AT[i];
    public static TimeSpan WeekLeft => WeekStart.AddDays(7) - DateTime.Now;
    public static int Claimable
    {
        get
        {
            int n = 0;
            for (int i = 0; i < 3; i++) if (Done(i) && !Claimed(i)) n++;
            for (int i = 0; i < 3; i++) if (ChestReady(i)) n++;
            return n;
        }
    }

    // ── write ────────────────────────────────────────────────────────────────────────────────
    /// coins + points for a finished mission; returns the coins given (0 = nothing to claim)
    public static int Claim(int slot)
    {
        if (!Done(slot) || Claimed(slot)) return 0;
        var d = Get(slot);
        _claim |= 1 << slot; _wpts = Mathf.Min(CHEST_AT[CHEST_AT.Length - 1], _wpts + d.pts);
        Give(d.coins); Save();
        return d.coins;
    }
    public static int OpenChest(int i)
    {
        if (!ChestReady(i)) return 0;
        _chest |= 1 << i; Give(CHEST_COINS[i]); Save();
        return CHEST_COINS[i];
    }
    static void Give(int c) { CoinHud.Add(c); CoinHud.Flush(); CoinHud.ResetRace(); }

    /// one free swap a day: a fresh mission of another kind than the three on the board, progress from zero
    public static bool Swap(int slot)
    {
        Load();
        if (_swaps <= 0 || Claimed(slot) || Done(slot)) return false;
        var rnd = new System.Random(Environment.TickCount);
        for (int g = 0; g < 200; g++)
        {
            int k = rnd.Next(POOL.Length); bool clash = false;
            for (int j = 0; j < 3; j++) if (POOL[_ids[j]].kind == POOL[k].kind) clash = true;
            if (clash) continue;
            _ids[slot] = k; _prog[slot] = 0; _swaps--; Save();
            return true;
        }
        return false;
    }

    static void Add(string kind, int n, Func<Def, bool> ok = null)
    {
        if (n <= 0) return;
        Load(); bool ch = false;
        for (int i = 0; i < 3; i++)
        {
            var d = POOL[_ids[i]];
            if (d.kind != kind || Claimed(i) || (ok != null && !ok(d))) continue;
            _prog[i] = Mathf.Min(d.target, _prog[i] + n); ch = true;
        }
        if (ch) Save();
    }

    public static void Bump(string kind) { try { Add(kind, 1); } catch (Exception e) { Debug.LogWarning("[Missions] " + e.Message); } }

    public static void OnMatch(MatchLog.Entry e)
    {
        try
        {
            if (e == null || e.left) return;
            int cleared = e.reached == "WIN" ? 4 : e.reached == "FINAL" ? 3 : e.reached == "R3" ? 2 : e.reached == "R2" ? 1 : 0;
            Add("match", 1);
            Add("rounds", cleared);
            Add("dash", e.dashes);
            Add("jump", e.jumps);
            Add("coins", e.coins);
            if (e.place <= 8) Add("top8", 1);
            if (cleared >= 3) Add("final", 1);
            if (e.won) Add("win", 1);
            if (e.falls == 0 && cleared >= 1) Add("nofall", 1);
            Load(); if (e.hero % CharacterRunner.SETS.Length == _hero % CharacterRunner.SETS.Length) Add("hero", 1);
            Debug.Log($"[Missions] after match: {Progress(0)}/{Get(0).target} {Progress(1)}/{Get(1).target} {Progress(2)}/{Get(2).target} claimable {Claimable}");
        }
        catch (Exception ex) { Debug.LogWarning("[Missions] " + ex.Message); }
    }

    /// ?screen=quests&msdemo=1: one finished, one half-way, chest 1 ready (in memory; saved only if you claim)
    public static void Demo()
    {
        Load();
        _prog[0] = POOL[_ids[0]].target; _prog[1] = Mathf.Max(1, POOL[_ids[1]].target / 2); _prog[2] = 0;
        _claim = 0; _wpts = Mathf.Max(_wpts, 45);   // memory only
    }
}
