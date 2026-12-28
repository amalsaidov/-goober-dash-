using UnityEngine;

public class FinishLine : MonoBehaviour
{
    static float _warnT = -99f;

    void OnTriggerEnter2D(Collider2D other)
    {
        RacePlayer rp = other.GetComponent<RacePlayer>();
        // only RaceManager marks a finish (a crossing in the 1 s after the round closed used to set the flag without
        // ranking the racer → it vanished from the results and was never eliminated)
        if (rp != null && !rp.hasFinished)
        {
            if (RaceManager.Instance != null)
            {
                if (!Allowed(rp)) return;
                RaceManager.Instance.PlayerFinished(rp);
            }
            else rp.hasFinished = true;   // map-editor test play
        }
    }

    /// review2 #101: Oni Forge could be finished ~6 s after GO by jumping from the start pillar into the finish cave.
    /// A human finish (maps with >= 3 checkpoints) counts when it touched at least half of them; with fewer it needs at least
    /// one AND a plausible time (>= 35 % of the route graph's seconds from the spawn, 15..40 s). Bot data 12-28 (idle runs,
    /// cp touched per finisher): M 2/6, C 3-4/6, F 4/7, R 6/7, O/L/S 5/6, A 4/4 — bots never finish with 0, so 0 = a skip.
    /// Bots are never checked.
    static bool Allowed(RacePlayer rp)
    {
        var rm = RaceManager.Instance;
        var (k, n) = Checkpoint.Count(rp);
        if (!rp.isHuman) { if (rm.IsRacing) Debug.Log($"[Finish] cp={k}/{n} {rp.name}"); return true; }
        float t = rm.RaceTime, minT = 20f;
        var g = NavGraph.Current;
        if (g != null) { float r0 = g.Remaining((Vector2)rp.SpawnPoint + Vector2.down * 0.5f); if (r0 < float.MaxValue) minT = Mathf.Clamp(r0 * 0.35f, 15f, 40f); }
        if (n < 3 || k >= (n + 1) / 2 || (k > 0 && t >= minT) || !rm.IsRacing) { Debug.Log($"[Finish] cp={k}/{n} human t={t:F1}"); return true; }
        Debug.Log($"[Finish] rejected cp={k}/{n} t={t:F1} minT={minT:F1}");
        if (Time.time - _warnT > 3f)
        {
            _warnT = Time.time;
            bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
            UIManager.Instance?.ShowMessage(ru ? "СНАЧАЛА ПРОЙДИ ТРАССУ!" : "RUN THE COURSE FIRST!", new Color(1f, 0.55f, 0.35f), true);
            Sfx.Play("beep", 0.5f);
        }
        return false;
    }
}
