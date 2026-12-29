using System;
using System.Collections.Generic;
using UnityEngine;

/// KRIS 12-30 01:03 «почему ты не разбил карты по категориям … 32, 16, 8, забег … разные карты на разные размеры».
/// The table Resources/map_catalog.txt says, per map: category (race / mini / final / training), the field sizes it
/// really works at, the default size, launch / archive, seconds for a leader. Every screen that lists maps (ALL MAPS grid
/// with its friends-room picker, the lobby MODE widget, CHOOSE MODE) reads it. Tabs: RACE 32 · RACE 16 · RACE 8 · RACE 4 ·
/// MINI-GAMES / FINALS · TRAINING. A tile of a size tab starts ONE race with exactly that many racers (bots fill).
public static class MapCatalog
{
    public class Row
    {
        public string id, cat, tagEn, tagRu, why; public int[] sizes; public int def, secs; public bool archive;
        public bool IsFinal => cat == "final";
        public string FinalKey => IsFinal ? id.Substring(6) : null;
        public bool Has(int size) => Array.IndexOf(sizes, size) >= 0;
    }
    /// tabs in screen order; 0..3 = race sizes
    public static readonly int[] Sizes = { 32, 16, 8, 4 };
    public const int TabMini = 4, TabTraining = 5, TabCount = 6;

    static List<Row> _rows;
    public static List<Row> Rows
    {
        get
        {
            if (_rows != null) return _rows;
            _rows = new List<Row>();
            var ta = Resources.Load<TextAsset>("map_catalog");
            if (ta == null) { Debug.LogError("[MapCatalog] map_catalog.txt missing"); return _rows; }
            foreach (var raw in ta.text.Split('\n'))
            {
                var line = raw.Trim(); if (line.Length == 0 || line[0] == '#') continue;
                var p = line.Split('|'); if (p.Length < 8) continue;
                for (int i = 0; i < p.Length; i++) p[i] = p[i].Trim();
                var r = new Row { id = p[0].StartsWith("final:") ? p[0] : p[0].ToUpperInvariant(), cat = p[1], archive = p[4] == "archive", tagEn = p[6], tagRu = p[7], why = p.Length > 8 ? p[8] : "" };
                var ss = new List<int>(); foreach (var s in p[2].Split(',')) if (int.TryParse(s.Trim(), out var v)) ss.Add(v);
                r.sizes = ss.ToArray(); int.TryParse(p[3], out r.def); int.TryParse(p[5], out r.secs);
                if (r.def <= 0 && r.sizes.Length > 0) r.def = r.sizes[0];
                _rows.Add(r);
            }
            Debug.Log("[MapCatalog] " + _rows.Count + " rows");
            return _rows;
        }
    }
    public static Row Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var r in Rows) if (string.Equals(r.id, id, StringComparison.OrdinalIgnoreCase)) return r;
        return null;
    }
    /// rows of a tab: launch maps first, the archive after them
    public static List<Row> Tab(int tab)
    {
        var o = new List<Row>();
        for (int pass = 0; pass < 2; pass++)
            foreach (var r in Rows)
            {
                if (r.archive != (pass == 1)) continue;
                bool inTab = tab < 4 ? r.cat == "race" && r.Has(Sizes[tab])
                           : tab == TabMini ? r.cat == "mini" || r.cat == "final"
                           : r.cat == "training";
                if (inTab) o.Add(r);
            }
        return o;
    }
    /// launch (not archived) race maps of a size, in table order: the rotation of the lobby's RACE N entries
    public static List<Row> Rotation(int size)
    {
        var o = new List<Row>();
        foreach (var r in Rows) if (r.cat == "race" && !r.archive && r.Has(size)) o.Add(r);
        return o;
    }
    public static List<Row> Minis()
    {
        var o = new List<Row>();
        foreach (var r in Rows) if (!r.archive && (r.cat == "mini" || r.cat == "final")) o.Add(r);
        return o;
    }
    static string RotKey(int tab) => "cat_rot_" + tab;
    /// the map the next PLAY of that lobby entry runs (advance = consume it)
    public static Row Next(int tab, bool advance)
    {
        var list = tab < 4 ? Rotation(Sizes[tab]) : tab == TabMini ? Minis() : Tab(tab);
        if (list.Count == 0) return null;
        int k = PlayerPrefs.GetInt(RotKey(tab), 0);
        if (advance) { PlayerPrefs.SetInt(RotKey(tab), k + 1); PlayerPrefs.Save(); }
        return list[((k % list.Count) + list.Count) % list.Count];
    }

    public static string Name(Row r)
    {
        if (r == null) return "";
        if (r.IsFinal) { int i = Array.IndexOf(FinalKeys, r.FinalKey); return i < 0 ? r.id : LobbyV2.Ru ? FinalRu[i] : FinalEn[i]; }
        var lv = DefaultLevels.Trial(r.id); if (lv == null) return r.id;
        return LobbyV2.Ru ? RoundPath.MapTitle(lv.name) : lv.name;
    }
    public static readonly string[] FinalKeys = { "lava", "saw", "climb", "beat", "chain", "knock", "crown" };
    public static readonly string[] FinalEn = { "LAVA CRATER", "SAW DODGE", "FIRST TO THE TOP", "BEAT FLOOR", "CHAINED DUOS", "KNOCK-OFF!", "CROWN" };
    public static readonly string[] FinalRu = { "ЛАВА В КРАТЕРЕ", "ПИЛОРАМА", "КТО ПЕРВЫЙ НАВЕРХ", "ПОЛ ПО БИТЕ", "ЦЕПЬ НА ДВОИХ", "СБРОСЬ!", "КОРОНА" };

    public static string Players(int n) => n <= 1 ? LobbyV2.L("SOLO", "СОЛО")
        : n + " " + (LobbyV2.Ru ? (n % 10 >= 2 && n % 10 <= 4 && (n < 10 || n > 20) ? "ИГРОКА" : "ИГРОКОВ") : "PLAYERS");
    /// "~1 min" / "~1.5 min" from the leader's seconds (0 = no timer)
    public static string Time(int secs)
    {
        if (secs <= 0) return LobbyV2.L("no timer", "без таймера");
        float m = Mathf.Max(0.5f, Mathf.Round(secs / 30f) * 0.5f);
        string s = m == Mathf.Floor(m) ? ((int)m).ToString() : m.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        return "~" + s + LobbyV2.L(" min", " мин");
    }

    /// Start row r as ONE round with `size` racers (bots fill): race / mini = quick-race rules on that map with that field;
    /// final = the 4-player super-round; training = solo (ring, polygon) or the lab with bots. No hub, no roulette.
    public static void Launch(Row r, int size)
    {
        if (r == null) return;
        Debug.Log("[MapCatalog] launch " + r.id + " size " + size + " cat " + r.cat);
        RaceManager.FieldOverride = 0;
        if (r.IsFinal)
        {
            TestLaunch.Set("finaltest=1&final=" + r.FinalKey);
            DefaultLevels.PickedTrial = null;
        }
        else
        {
            TestLaunch.Set("nolobby=1");
            DefaultLevels.PickedTrial = r.id;
            if (TestMenu.Solo(r.id)) RaceManager.Mode = RaceManager.MatchMode.Training;
            else { RaceManager.Mode = RaceManager.MatchMode.Quick; RaceManager.FieldOverride = Mathf.Clamp(size, 2, 32); }
        }
        MainMenuManager.QuickRace();
    }

    /// review aid ?field=32|16|8|4 with ?trial=X: that map as one race of that size (the size tabs' launch, by link)
    public static int UrlField()
    {
        var u = Application.absoluteURL ?? ""; int i = u.IndexOf("field=");
        if (i < 0) return 0;
        string v = u.Substring(i + 6); int amp = v.IndexOfAny(new[] { '&', '#' }); if (amp >= 0) v = v.Substring(0, amp);
        return int.TryParse(v, out var n) ? Mathf.Clamp(n, 2, 32) : 0;
    }
}
