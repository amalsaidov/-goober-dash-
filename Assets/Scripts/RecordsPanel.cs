using UnityEngine;
using UnityEngine.UI;

/// Fills the RECORDS screen from GameStats every time it opens.
public class RecordsPanel : MonoBehaviour
{
    public Text games, wins, winRate, podiums, bestPlace, bestTime, streak, favorite;
    static readonly string[] NAMES = { "REN", "HANA", "GORO", "YUKI", "KENJI" };

    void OnEnable()
    {
        int g = GameStats.Games, w = GameStats.Wins;
        Set(games, g.ToString());
        Set(wins, w.ToString());
        Set(winRate, g > 0 ? Mathf.RoundToInt(100f * w / g) + "%" : "-");
        Set(podiums, GameStats.Podiums.ToString());
        Set(bestPlace, GameStats.BestPlace > 0 ? "#" + GameStats.BestPlace : "-");
        float t = GameStats.BestTime;
        Set(bestTime, t > 0f ? string.Format("{0}:{1:00}.{2}", (int)(t / 60), (int)(t % 60), (int)((t * 10) % 10)) : "-");
        Set(streak, GameStats.BestStreak.ToString());
        int f = GameStats.FavoriteHero();
        Set(favorite, f >= 0 ? NAMES[f % NAMES.Length] : "-");
    }
    static void Set(Text t, string s) { if (t != null) t.text = s; }
}
