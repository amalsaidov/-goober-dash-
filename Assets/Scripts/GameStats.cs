using UnityEngine;

/// Persistent player records (PlayerPrefs). Fed by RaceManager, shown by RecordsPanel.
public static class GameStats
{
    const string P = "ST_";
    public static int Games    { get => PlayerPrefs.GetInt(P + "games", 0);    private set => PlayerPrefs.SetInt(P + "games", value); }
    public static int Wins     { get => PlayerPrefs.GetInt(P + "wins", 0);     private set => PlayerPrefs.SetInt(P + "wins", value); }
    public static int Rounds   { get => PlayerPrefs.GetInt(P + "rounds", 0);   private set => PlayerPrefs.SetInt(P + "rounds", value); }   // rounds qualified
    public static int Podiums  { get => PlayerPrefs.GetInt(P + "podiums", 0);  private set => PlayerPrefs.SetInt(P + "podiums", value); } // top-3 finishes
    public static int BestPlace{ get => PlayerPrefs.GetInt(P + "best", 0);     private set => PlayerPrefs.SetInt(P + "best", value); }    // 0 = none yet
    public static float BestTime { get => PlayerPrefs.GetFloat(P + "btime", 0f); private set => PlayerPrefs.SetFloat(P + "btime", value); } // seconds, 0 = none
    public static int Streak   { get => PlayerPrefs.GetInt(P + "streak", 0);   private set => PlayerPrefs.SetInt(P + "streak", value); }
    public static int BestStreak { get => PlayerPrefs.GetInt(P + "bstreak", 0); private set => PlayerPrefs.SetInt(P + "bstreak", value); }
    public static int HeroGames(int hero) => PlayerPrefs.GetInt(P + "hero" + hero, 0);

    public static void OnFinish(int place, float seconds)
    {
        Rounds++;
        if (place <= 3) Podiums++;
        if (BestPlace == 0 || place < BestPlace) BestPlace = place;
        if (seconds > 1f && (BestTime <= 0f || seconds < BestTime)) BestTime = seconds;
        PlayerPrefs.Save();
    }

    public static void OnGameOver(bool won, int hero)
    {
        Games++;
        if (won) { Wins++; Streak++; if (Streak > BestStreak) BestStreak = Streak; }
        else Streak = 0;
        if (hero >= 0) PlayerPrefs.SetInt(P + "hero" + hero, HeroGames(hero) + 1);
        PlayerPrefs.Save();
    }

    /// Final placing of a whole game (1 = champion) — feeds BEST PLACE even when you never crossed the line.
    public static void OnPlace(int place)
    {
        if (place > 0 && (BestPlace == 0 || place < BestPlace)) { BestPlace = place; PlayerPrefs.Save(); }
    }

    public static int FavoriteHero()
    {
        int best = -1, bestN = 0;
        for (int i = 0; i < CharacterRunner.SETS.Length; i++) { int n = HeroGames(i); if (n > bestN) { bestN = n; best = i; } }
        return best;
    }
}
