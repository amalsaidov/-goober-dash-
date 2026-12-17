using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Persistence + sharing for custom levels. Levels are stored as individual
/// JSON files under <c>Application.persistentDataPath/GooberLevels</c>, and can
/// be shared as a single self-contained base64 "level code" string.
/// </summary>
public static class LevelIO
{
    public static string Dir
    {
        get
        {
            string d = Path.Combine(Application.persistentDataPath, "GooberLevels");
            if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            return d;
        }
    }

    static string PathFor(string name) => Path.Combine(Dir, Sanitize(name) + ".json");

    static string Sanitize(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Untitled";
        var sb = new StringBuilder();
        foreach (char ch in name.Trim())
            sb.Append(Array.IndexOf(Path.GetInvalidFileNameChars(), ch) >= 0 ? '_' : ch);
        return sb.ToString();
    }

    // ── disk ────────────────────────────────────────────────────
    public static bool Save(LevelData level, out string error)
    {
        error = "";
        try
        {
            level.version = LevelData.CURRENT_VERSION;
            File.WriteAllText(PathFor(level.name), JsonUtility.ToJson(level, true));
            return true;
        }
        catch (Exception e) { error = e.Message; return false; }
    }

    public static LevelData Load(string name)
    {
        try
        {
            string p = PathFor(name);
            if (!File.Exists(p)) return null;
            var lvl = JsonUtility.FromJson<LevelData>(File.ReadAllText(p));
            if (lvl != null && lvl.blocks == null) lvl.blocks = new System.Collections.Generic.List<BlockData>();
            return lvl;
        }
        catch (Exception e) { Debug.LogError($"[LevelIO] Load '{name}' failed: {e.Message}"); return null; }
    }

    public static bool Delete(string name)
    {
        try
        {
            string p = PathFor(name);
            if (File.Exists(p)) { File.Delete(p); return true; }
            return false;
        }
        catch (Exception e) { Debug.LogError($"[LevelIO] Delete '{name}' failed: {e.Message}"); return false; }
    }

    public static bool Exists(string name) => File.Exists(PathFor(name));

    /// <summary>Names of all saved custom levels, newest first.</summary>
    public static List<string> List()
    {
        var result = new List<string>();
        try
        {
            var files = new List<FileInfo>();
            foreach (var f in Directory.GetFiles(Dir, "*.json"))
                files.Add(new FileInfo(f));
            files.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            foreach (var f in files)
                result.Add(Path.GetFileNameWithoutExtension(f.Name));
        }
        catch (Exception e) { Debug.LogError($"[LevelIO] List failed: {e.Message}"); }
        return result;
    }

    // ── sharing (self-contained level code) ─────────────────────
    const string PREFIX = "GOOB1:";

    /// <summary>Encodes a level as a portable string you can paste to a friend.</summary>
    public static string ToShareCode(LevelData level)
    {
        string json = JsonUtility.ToJson(level);
        return PREFIX + Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
    }

    /// <summary>Decodes a share code back to a level. Returns null if malformed.</summary>
    public static LevelData FromShareCode(string code)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            code = code.Trim();
            if (code.StartsWith(PREFIX)) code = code.Substring(PREFIX.Length);
            string json = Encoding.UTF8.GetString(Convert.FromBase64String(code));
            var lvl = JsonUtility.FromJson<LevelData>(json);
            return (lvl != null && lvl.blocks != null) ? lvl : null;
        }
        catch (Exception e) { Debug.LogError($"[LevelIO] Bad share code: {e.Message}"); return null; }
    }
}
