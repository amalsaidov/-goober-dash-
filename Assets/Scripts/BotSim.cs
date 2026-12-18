using System.Collections;
using System.Linq;
using UnityEngine;

/// Headless bot test-stand. Run the standalone build with `-botsim` (optionally `-botsimmap N`):
/// for every parkour map it starts an ULTRA race at high time-scale, waits for the bots, logs who
/// finished and where each stuck bot was, then quits. Not active in normal play.
public class BotSim : MonoBehaviour
{
    public static bool Active;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args = System.Environment.GetCommandLineArgs();
        if (!args.Contains("-botsim") || FindAnyObjectByType<RaceManager>() == null) return;
        if (FindAnyObjectByType<BotSim>() != null) return;
        Active = true;
        var go = new GameObject("BotSim"); DontDestroyOnLoad(go); go.AddComponent<BotSim>();
    }

    IEnumerator Start()
    {
        var args = System.Environment.GetCommandLineArgs();
        int only = -1; int diff = 3;
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-botsimmap") only = int.Parse(args[i + 1]);
            if (args[i] == "-botsimdiff") diff = int.Parse(args[i + 1]);
        }
        Application.runInBackground = true;
        yield return new WaitForSecondsRealtime(1f);
        var maps = DefaultLevels.Parkour();
        for (int m = 0; m < maps.Count; m++)
        {
            if (only >= 0 && m != only) continue;
            var lvl = maps[m].level;
            UIManager.Instance?.HideMainMenu();
            CustomMapRace.Apply(lvl);
            yield return null;
            Time.timeScale = 1f;
            DifficultyManager.Instance.Select((DifficultyManager.Diff)diff);
            float limit = MapGen.EstimateSeconds(lvl) * 2.5f + 40f;
            yield return new WaitUntil(() => RaceManager.Instance != null && RaceManager.Instance.IsRacing);
            Time.timeScale = 1f; Time.captureDeltaTime = 1f / 60f;   // exact 60 fps game time, as fast as the CPU allows
            float t0 = Time.time;
            var bots = FindObjectsByType<AIPlayer>(FindObjectsSortMode.None);
            while (Time.time - t0 < limit)
            {
                if (!RaceManager.Instance.IsRacing) break;
                if (bots.All(b => b == null || !b.gameObject.activeInHierarchy || b.GetComponent<RacePlayer>().hasFinished)) break;
                yield return null;
            }
            int fin = bots.Count(b => b != null && b.GetComponent<RacePlayer>().hasFinished);
            Debug.Log($"[BOTSIM] map={lvl.name} finished={fin}/{bots.Length} gameTime={Time.time - t0:F0}s est={MapGen.EstimateSeconds(lvl):F0}s");
            foreach (var b in bots)
                if (b != null && !b.GetComponent<RacePlayer>().hasFinished)
                    Debug.Log($"[BOTSIM]   stuck {b.name} {b.persona} at x={b.transform.position.x:F1} y={b.transform.position.y:F1}");
            Time.timeScale = 1f; Time.captureDeltaTime = 0f;
            RaceManager.Instance.ReturnToMainMenu();
            yield return new WaitForSecondsRealtime(0.5f);
        }
        Debug.Log("[BOTSIM] done");
        Application.Quit();
    }
}
