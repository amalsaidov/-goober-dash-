using UnityEngine;

/// Tasks 41 + 47 (GAPS G1/G7): help for brand-new players and a hidden skill rating that picks the bot preset per show.
/// Assist 2 = the very first show: no boulder in trial 1, bots near the finish wait while the last qualifying slot is
///            free, and round 1 is guaranteed (a stuck newcomer still goes through, last).
/// Assist 1 = shows 2–3: bots near the finish wait for the last slot in rounds 1–2 only while you are close to it.
/// Rating   = mean show result over the last 8 shows (0 = out in R1, 1 = R2, 2 = R3, 3 = final, 4 = win)
///            → Easy below 1.2, Normal from 1.2, Hard from 2.6 (after 5+ shows). Review aids: ?assist=0|1|2, ?skill=0..3.
public static class SkillRating
{
    static int UrlInt(string key, int def)
    {
        var u = Application.absoluteURL ?? ""; int i = u.IndexOf(key);
        if (i < 0) return def;
        i += key.Length; int j = i; while (j < u.Length && char.IsDigit(u[j])) j++;
        return j > i && int.TryParse(u.Substring(i, j - i), out var v) ? v : def;
    }

    public static int ShowsPlayed => MatchLog.All().Count;

    public static int Assist
    {
        get
        {
            int u = UrlInt("assist=", -1); if (u >= 0) return Mathf.Clamp(u, 0, 2);
            int n = ShowsPlayed;
            return n == 0 ? 2 : n < 3 ? 1 : 0;
        }
    }

    static int Score(MatchLog.Entry e) => e == null ? 0 : e.won ? 4 : e.reached == "FINAL" ? 3 : e.reached == "R3" ? 2 : e.reached == "R2" ? 1 : 0;

    public static float Rating
    {
        get
        {
            var l = MatchLog.All(); int n = Mathf.Min(8, l.Count); if (n == 0) return 0f;
            float s = 0f; for (int i = 0; i < n; i++) s += Score(l[i]);   // newest first
            return s / n;
        }
    }

    /// The bot preset for the next show.
    public static DifficultyManager.Diff Pick()
    {
        int forced = UrlInt("skill=", -1);
        int a = Assist; float r = Rating; int n = ShowsPlayed;
        var d = forced >= 0 ? (DifficultyManager.Diff)Mathf.Clamp(forced, 0, 3)
              : a > 0 ? DifficultyManager.Diff.Easy
              : r >= 2.6f && n >= 5 ? DifficultyManager.Diff.Hard
              : r >= 1.2f ? DifficultyManager.Diff.Normal
              : DifficultyManager.Diff.Easy;
        Debug.Log($"[Skill] shows={n} r={r:F2} assist={a} -> {d}");
        return d;
    }
}
