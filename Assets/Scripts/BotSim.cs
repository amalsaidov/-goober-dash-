using System.Collections;
using System.Linq;
using UnityEngine;

/// Headless bot test-stand. Run the standalone build with `-botsim` (optionally `-botsimmap N`):
/// for every parkour map it starts an ULTRA race at high time-scale, waits for the bots, logs who
/// finished and where each stuck bot was, then quits. Not active in normal play.
public class BotSim : MonoBehaviour
{
    public static bool Active, Mech;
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
        int only = -1; int diff = 3; string res = null;
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-botsimmap") only = int.Parse(args[i + 1]);
            if (args[i] == "-botsimdiff") diff = int.Parse(args[i + 1]);
            if (args[i] == "-botsimres") res = args[i + 1];
        }
        Application.runInBackground = true;
        yield return new WaitForSecondsRealtime(1f);
        if (args.Contains("-mechtest")) { Mech = true; yield return MechTest(); Application.Quit(); yield break; }
        var maps = DefaultLevels.Parkour();
        if (res != null)   // a draft map straight from Resources/Maps (not in the menu yet)
        {
            var ta = Resources.Load<TextAsset>("Maps/" + res);
            maps = new System.Collections.Generic.List<DefaultLevels.ParkourMap> { new DefaultLevels.ParkourMap { level = JsonUtility.FromJson<LevelData>(ta.text), diff = MapGen.Diff.Normal } };
            only = -1;
        }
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

    // ── scripted "human" checks of the human-only mechanics (wind, zipline, crumble, ice, coins) ──
    RacePlayer _hp; Rigidbody2D _hrb; PlayerController _hpc;
    IEnumerator StartMap(string id)
    {
        var lvl = DefaultLevels.Parkour().First(m => m.level.name.ToLower().Contains(id)).level;
        UIManager.Instance?.HideMainMenu();
        CustomMapRace.Apply(lvl);
        yield return null;
        DifficultyManager.Instance.Select((DifficultyManager.Diff)0);
        yield return new WaitUntil(() => RaceManager.Instance != null && RaceManager.Instance.IsRacing);
        Time.captureDeltaTime = 1f / 60f;
        foreach (var r in FindObjectsByType<RacePlayer>(FindObjectsSortMode.None)) if (r.isHuman) _hp = r;
        _hrb = _hp.GetComponent<Rigidbody2D>(); _hpc = _hp.GetComponent<PlayerController>();
        if (TouchControlsOverlay.Instance != null) TouchControlsOverlay.Instance.enabled = false;
        foreach (var ai in FindObjectsByType<AIPlayer>(FindObjectsSortMode.None)) ai.gameObject.SetActive(false);
    }
    void Put(float x, float y) { _hrb.position = new Vector2(x, y); _hp.transform.position = new Vector3(x, y, 0); _hrb.linearVelocity = Vector2.zero; }
    void SetIn(bool r, bool l) { TouchInput.moveRight = r; TouchInput.moveLeft = l; }
    IEnumerator Jump() { TouchInput.jumpDown = true; TouchInput.jumpHeld = true; yield return null; TouchInput.jumpDown = false; yield return new WaitForSeconds(0.25f); TouchInput.jumpHeld = false; }
    IEnumerator Wait(float s, System.Action<Vector2> each = null) { float t = 0; while (t < s) { t += Time.deltaTime; each?.Invoke(_hrb.position); yield return null; } }

    IEnumerator MechTest()
    {
        // 1) PILGRIMAGE: wind → peak → zipline → finish
        yield return StartMap("pilgrimage");
        Put(135.2f, 40.9f); yield return Wait(0.4f);
        float maxY = 0; yield return Jump();
        yield return Wait(1.6f, p => maxY = Mathf.Max(maxY, p.y));
        Debug.Log($"[MECH] wind: maxY={maxY:F1} now={_hrb.position}");
        SetIn(true, false); yield return Wait(0.15f); yield return Jump(); yield return Wait(0.85f); SetIn(false, false); yield return Wait(0.5f);
        Debug.Log($"[MECH] after drift right: {_hrb.position} grounded={_hpc.IsGrounded} (peak top 52, x>140 expected)");
        Put(160f, 52.9f); yield return Wait(0.3f);
        SetIn(true, false); yield return Wait(0.6f);
        yield return Jump();
        float minX = 999, lastY = 0; bool rode = false;
        yield return Wait(4.5f, p => { if (p.x > 170 && p.y > 40) rode = true; lastY = p.y; });
        SetIn(false, false);
        Debug.Log($"[MECH] zipline: rode={rode} pos={_hrb.position} finished={_hp.hasFinished} coinsRace={CoinsRace()}");
        RaceManager.Instance.ReturnToMainMenu(); yield return new WaitForSecondsRealtime(0.5f);

        // 2) CAVERNS: crumble + ice + shaft wind
        yield return StartMap("caverns");
        Put(23f, 46.2f); yield return Wait(0.3f);
        float y0 = _hrb.position.y; yield return Wait(0.4f); float y1 = _hrb.position.y; yield return Wait(0.6f);
        Debug.Log($"[MECH] crumble: y at 0.3s={y0:F2} 0.7s={y1:F2} 1.3s={_hrb.position.y:F2} (should stand, then fall/respawn)");
        Put(26f, 52.9f); yield return Wait(0.3f);
        SetIn(true, false); yield return Wait(1.0f); float xr = _hrb.position.x; float vx = _hrb.linearVelocity.x; SetIn(false, false);
        yield return Wait(1.2f);
        Debug.Log($"[MECH] ice: v at release={vx:F1}, slid {_hrb.position.x - xr:F2} units after release (normal ground: ~0)");
        Put(69f, 37.5f); yield return Wait(0.1f);
        maxY = 0; yield return Wait(2.5f, p => maxY = Mathf.Max(maxY, p.y));
        Debug.Log($"[MECH] shaft wind: maxY={maxY:F1} pos={_hrb.position} coinsRace={CoinsRace()}");
        SetIn(true, false); yield return Wait(0.5f); yield return Jump(); yield return Wait(1.0f); SetIn(false, false);
        Debug.Log($"[MECH] shaft exit: {_hrb.position} (tunnel x 74..82, floor 56)");
        RaceManager.Instance.ReturnToMainMenu(); yield return new WaitForSecondsRealtime(0.5f);

        // 3) PILGRIMAGE: shield eats one spike pit, boost speeds up, ghost saved + shown next race
        PlayerPrefs.DeleteKey("ghost_Sakura Pilgrimage v2"); PlayerPrefs.DeleteKey("ghost_Sakura Pilgrimage v2_t");
        yield return StartMap("pilgrimage");
        Put(5f, 11.0f); yield return Wait(0.3f);
        Debug.Log($"[MECH] shield picked={_hp.TryGetComponent<RacerBuffs>(out var bf) && bf.Shielded}");
        Put(9.5f, 9.6f); yield return Wait(0.6f);
        Debug.Log($"[MECH] after spike #1: {_hrb.position} (absorbed if still near x 9.5, not back at start)");
        yield return Wait(1.2f); Put(20f, 9.6f); yield return Wait(0.6f);
        Debug.Log($"[MECH] after spike #2 (no shield): {_hrb.position} (respawn expected)");
        Put(44.6f, 18.9f); yield return Wait(0.2f);
        SetIn(true, false); float xa = 0; yield return Wait(0.1f); xa = _hrb.position.x; yield return Wait(0.5f);
        Debug.Log($"[MECH] boost: vx={_hrb.linearVelocity.x:F1} (base 8) speed={_hpc.CurrentSpeed:F1}"); SetIn(false, false);
        Put(191.5f, 20.9f); SetIn(true, false); yield return Wait(1.0f); SetIn(false, false);
        Debug.Log($"[MECH] finished={_hp.hasFinished} ghostSaved={PlayerPrefs.HasKey("ghost_Sakura Pilgrimage v2")} t={PlayerPrefs.GetFloat("ghost_Sakura Pilgrimage v2_t", -1):F1}");
        RaceManager.Instance.ReturnToMainMenu(); yield return new WaitForSecondsRealtime(0.5f);
        yield return StartMap("pilgrimage"); yield return Wait(1.0f);
        var gh = GameObject.Find("Ghost");
        Debug.Log($"[MECH] ghost next race: active={gh != null && gh.activeInHierarchy} pos={(gh != null ? gh.transform.position.ToString() : "-")}");
        RaceManager.Instance.ReturnToMainMenu(); yield return new WaitForSecondsRealtime(0.5f);
        // 4) CASTLE lava in tower B: standing still gets you caught; teleporting out the top drains it
        yield return StartMap("castle");
        Put(22f, 24.9f); Vector2 st = _hrb.position; bool caught = false;
        yield return Wait(4f, p => { if (Vector2.Distance(p, st) > 3f) caught = true; });
        Debug.Log($"[MECH] lava stand-still: caught={caught} pos={_hrb.position}");
        var fl = FindAnyObjectByType<RisingHazard>();
        Put(22f, 24.9f); yield return Wait(1.6f); Put(30f, 41.9f); yield return Wait(2.5f);
        var lvl = typeof(RisingHazard).GetField("_level", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Debug.Log($"[MECH] lava after escape: level={(fl != null ? (float)lvl.GetValue(fl) : -1):F1} (drained ~22)");
        RaceManager.Instance.ReturnToMainMenu(); yield return new WaitForSecondsRealtime(0.5f);
        Debug.Log("[MECH] done");
    }
    static int CoinsRace() { var f = typeof(CoinHud).GetField("_race", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static); return f != null ? (int)f.GetValue(null) : -1; }
}
