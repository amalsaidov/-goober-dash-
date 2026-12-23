using System;
using UnityEngine;

/// UI 2.0 U78: one versioned local save (PlayerPrefs). Profile (coins / level / XP), match log, records, friends and
/// skins are separate keys, but they share one save version: on boot Migrate() walks the steps from the stored version
/// to VERSION, checks every JSON blob (an unreadable one is moved to "<key>_bad" instead of crashing the game) and
/// stamps the new version. ResetProgress() wipes progress only (settings, controls, language, nickname, hero stay).
public static class SaveData
{
    public const int VERSION = 2;
    const string VER_KEY = "save_ver";
    static readonly string[] JSON_KEYS = { "PROFILE_JSON", "matchlog_v1", "friends_v1" };
    static readonly string[] STAT_KEYS = { "games", "wins", "rounds", "podiums", "best", "btime", "streak", "bstreak" };

    public static int Loaded { get; private set; } = -1;   // version found on disk this session (review / log)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot() { try { Migrate(); } catch (Exception e) { Debug.LogWarning("[Save] migrate failed: " + e.Message); } }

    public static void Migrate()
    {
        int v = PlayerPrefs.GetInt(VER_KEY, 0);
        Loaded = v;
        if (v >= VERSION) return;
        // v0 → v1: pre-UI-2.0 saves (ST_* records, PROFILE_JSON, matchlog_v1) — check every JSON blob
        if (v < 1)
            foreach (var k in JSON_KEYS) Check(k);
        // v1 → v2: profile level/XP normalised (old saves had level 0 with XP over the threshold), first-seen date
        if (v < 2)
        {
            var j = PlayerPrefs.GetString("PROFILE_JSON", "");
            if (j.Length > 0)
            {
                var p = JsonUtility.FromJson<PlayerProfile>(j);
                if (p != null)
                {
                    if (p.level < 1) p.level = 1;
                    while (p.xp >= CoinHud.XpToNext(p.level) && p.level < 999) { p.xp -= CoinHud.XpToNext(p.level); p.level++; }
                    if (p.coins < 0) p.coins = 0;
                    PlayerPrefs.SetString("PROFILE_JSON", JsonUtility.ToJson(p));
                }
            }
            if (!PlayerPrefs.HasKey("save_since")) PlayerPrefs.SetString("save_since", DateTime.Now.ToString("yyyy-MM-dd"));
        }
        PlayerPrefs.SetInt(VER_KEY, VERSION);
        PlayerPrefs.Save();
        Debug.Log($"[Save] migrated v{v} -> v{VERSION}");
    }

    /// An unreadable JSON value is parked under key_bad (kept for support) and removed, so the game starts clean.
    static void Check(string key)
    {
        var j = PlayerPrefs.GetString(key, "");
        if (j.Length == 0) return;
        bool ok;
        try { ok = JsonUtility.FromJson<Probe>(j) != null; } catch { ok = false; }
        if (ok) return;
        PlayerPrefs.SetString(key + "_bad", j);
        PlayerPrefs.DeleteKey(key);
        Debug.LogWarning("[Save] unreadable " + key + " moved to " + key + "_bad");
    }
    [Serializable] class Probe { }

    /// U78 «Reset progress»: level, coins, XP, match history, records, outfits, daily flags. Keeps the nickname.
    public static void ResetProgress()
    {
        string nick = "Player";
        try
        {
            var j = PlayerPrefs.GetString("PROFILE_JSON", "");
            var p = j.Length > 0 ? JsonUtility.FromJson<PlayerProfile>(j) : null;
            if (p != null && !string.IsNullOrEmpty(p.nickname)) nick = p.nickname;
        }
        catch { }
        CoinHud.Forget();
        PlayerPrefs.SetString("PROFILE_JSON", JsonUtility.ToJson(new PlayerProfile { nickname = nick }));
        PlayerPrefs.DeleteKey("matchlog_v1");
        foreach (var k in STAT_KEYS) PlayerPrefs.DeleteKey("ST_" + k);
        for (int i = 0; i < 16; i++) PlayerPrefs.DeleteKey("ST_hero" + i);
        for (int i = 1; i < Skins.NAMES.Length; i++) PlayerPrefs.DeleteKey("skin_own_" + i);
        PlayerPrefs.DeleteKey("skin_sel");
        for (int i = 0; i < 8; i++) PlayerPrefs.DeleteKey("HUBSECRET_hub" + i);
        PlayerPrefs.DeleteKey("u15_firstwin_day"); PlayerPrefs.DeleteKey("u16_prof_seen");
        PlayerPrefs.SetInt(VER_KEY, VERSION);
        PlayerPrefs.Save();
        MatchLog.Forget();
        Achievements.Reset();
        Debug.Log("[Save] progress reset (settings kept)");
    }
}
