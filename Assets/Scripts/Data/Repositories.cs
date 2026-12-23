using System;
using System.Collections.Generic;
using UnityEngine;

// ─────────────────────────────────────────────────────────────────────────────
// DATA LAYER — every piece of game data goes through a repository interface.
// Today the implementations are LOCAL (PlayerPrefs / files / Resources JSON) but they are
// ASYNC (callback) and shaped like a REST API, so a future backend + admin panel only needs
// new implementations (RemoteMapRepository etc.) registered in Repos.Init — no gameplay changes.
// The intended HTTP contract lives in Docs/BACKEND_CONTRACT.md.
// ─────────────────────────────────────────────────────────────────────────────

[Serializable] public class MapSummary { public string id; public string name; public string author; public int blocks; public long updatedAt; }
[Serializable] public class PlayerProfile { public string id = "local"; public string nickname = "Player"; public int coins = 100; public int level = 1; public int xp = 0; public int heroIndex; }
[Serializable] public class BotConfig
{
    public string[] nicknames;                    // pool of human-looking names for bots
    public float[] personaWeightsEasy, personaWeightsNormal, personaWeightsHard, personaWeightsUltra; // AFK,Noob,Normal,Pro,Speedy
}

public interface IMapRepository
{
    void List(Action<List<MapSummary>> done);
    void Get(string id, Action<LevelData> done);
    void Save(LevelData level, Action<bool, string> done);
    void Delete(string id, Action<bool> done);
}

public interface IProfileRepository
{
    void Get(Action<PlayerProfile> done);
    void Save(PlayerProfile p, Action<bool> done);
}

public interface IConfigRepository
{
    void GetBotConfig(Action<BotConfig> done);   // later: GET /config/bots (editable in admin panel)
}

public static class Repos
{
    public static IMapRepository     Maps    { get; private set; }
    public static IProfileRepository Profile { get; private set; }
    public static IConfigRepository  Config  { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        // Swap these for Remote* implementations when the backend exists.
        Maps    = new LocalMapRepository();
        Profile = new LocalProfileRepository();
        Config  = new LocalConfigRepository();
    }
}

// ── Local implementations ───────────────────────────────────────────────────
public class LocalMapRepository : IMapRepository
{
    public void List(Action<List<MapSummary>> done)
    {
        var res = new List<MapSummary>();
        foreach (var n in LevelIO.List())
        {
            var l = LevelIO.Load(n);
            res.Add(new MapSummary { id = n, name = l != null ? l.name : n, author = l != null ? l.author : "", blocks = l != null && l.blocks != null ? l.blocks.Count : 0 });
        }
        done?.Invoke(res);
    }
    public void Get(string id, Action<LevelData> done) => done?.Invoke(LevelIO.Load(id));
    public void Save(LevelData level, Action<bool, string> done) { bool ok = LevelIO.Save(level, out string err); done?.Invoke(ok, err); }
    public void Delete(string id, Action<bool> done) { LevelIO.Delete(id); done?.Invoke(true); }
}

public class LocalProfileRepository : IProfileRepository
{
    const string KEY = "PROFILE_JSON";
    public void Get(Action<PlayerProfile> done)
    {
        var j = PlayerPrefs.GetString(KEY, "");
        PlayerProfile p = null;
        try { p = string.IsNullOrEmpty(j) ? new PlayerProfile() : JsonUtility.FromJson<PlayerProfile>(j); } catch { p = null; }   // U78: corrupt save never crashes
        done?.Invoke(p ?? new PlayerProfile());
    }
    public void Save(PlayerProfile p, Action<bool> done) { PlayerPrefs.SetString(KEY, JsonUtility.ToJson(p)); PlayerPrefs.Save(); done?.Invoke(true); }
}

public class LocalConfigRepository : IConfigRepository
{
    BotConfig _bots;
    public void GetBotConfig(Action<BotConfig> done)
    {
        if (_bots == null)
        {
            var ta = Resources.Load<TextAsset>("Config/bots");      // stands in for GET /config/bots
            _bots = ta != null ? JsonUtility.FromJson<BotConfig>(ta.text) : new BotConfig();
            if (_bots.nicknames == null || _bots.nicknames.Length == 0) _bots.nicknames = new[] { "Player" };
        }
        done?.Invoke(_bots);
    }
}
