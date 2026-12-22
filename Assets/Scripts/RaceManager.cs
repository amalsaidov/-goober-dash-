using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class RaceManager : MonoBehaviour
{
    public static RaceManager Instance;

    public float roundDuration    = 60f;
    public int   eliminatePerRound = 2;

    private List<RacePlayer> players  = new List<RacePlayer>();
    private List<RacePlayer> finished = new List<RacePlayer>();
    private bool  racing = false;
    public  bool  IsRacing     => racing;
    public  int   CurrentRound => round;
    public  float TimeRemaining => timer;
    public  IReadOnlyList<RacePlayer> GetActivePlayers() => players;
    private float timer;
    private int   round = 1;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        Invoke(nameof(FindPlayers), 0.1f);
    }

    void FindPlayers()
    {
        players.Clear();
        foreach (var p in FindObjectsByType<RacePlayer>(FindObjectsSortMode.None))
            players.Add(p);

#if UNITY_EDITOR
        // ParrelSync clone: skip splash + main menu, go straight to multiplayer lobby.
        // The user only needs to click JOIN — no navigation required.
        if (ParrelSync.ClonesManager.IsClone())
        {
            StartCoroutine(AutoLobbyInClone());
            return;
        }
#endif

        // Show main menu — race starts only after the player clicks PLAY
        UIManager.Instance?.ShowMainMenu();
    }

#if UNITY_EDITOR
    IEnumerator AutoLobbyInClone()
    {
        // Let singletons and LAN discovery initialize
        yield return new WaitForSeconds(0.8f);

        // Dismiss splash — no tap needed in clone
        var splash = Object.FindAnyObjectByType<SplashController>();
        if (splash != null) splash.gameObject.SetActive(false);

        // Open lobby directly — clone never needs to visit main menu
        UIManager.Instance?.HideMainMenu();
        UIManager.Instance?.ShowLobbyPanel();
        Debug.Log("[CLONE] Lobby opened. Scanning for host...");

        // Poll every 0.5 s for up to 12 s, then auto-join the first server found
        float timeout = 12f;
        while (timeout > 0f)
        {
            yield return new WaitForSeconds(0.5f);
            timeout -= 0.5f;

            var servers = LanDiscovery.Instance?.GetServers();
            if (servers == null || servers.Count == 0) continue;

            string ip = servers[0].ip;
            Debug.Log($"[CLONE] Auto-joining host at {ip}");
            LanDiscovery.Instance?.StopListening();
            NetworkLobbyManager.Instance?.JoinGame(ip);
            LobbyPanelController.Instance?.ShowRoomView(false);
            yield break;
        }
        Debug.LogWarning("[CLONE] Auto-join timed out — no host found. In main editor: MULTIPLAYER → HOST, then re-enter Play Mode in clone.");
    }
#endif

    // ── Called by MainMenuManager when PLAY is pressed ─────────────────────
    public void OnPlayPressed()
    {
        UIManager.Instance?.ShowDifficultyPanel();
    }

    // ── Called by DifficultyManager after difficulty is selected ───────────
    public void BeginRace()
    {
        StartCoroutine(BeginRaceRoutine());
    }

    // Loading screen separates the menu from the game: the game world + HUD only
    // appear once play actually begins.
    IEnumerator BeginRaceRoutine()
    {
        UIManager.Instance?.HideDifficultyPanel();
        UIManager.Instance?.ShowLoading();
        yield return new WaitForSecondsRealtime(1.3f);
        UIManager.Instance?.HideLoading();
        UIManager.Instance?.ShowHUD();
        yield return StartCoroutine(Countdown());
    }

    IEnumerator Countdown()
    {
        UIManager.Instance?.ShowRoundText(
            (LocalizationManager.Instance?.Get("hud.round") ?? "Round ") + round);
        UIManager.Instance?.UpdatePlayerCount(players.Count);

        foreach (var p in players) p.ResetForRound();
        UIManager.Instance?.ResetPosition();
        SakuraCoin.ResetAll();
        CoinHud.ResetRace();

        // Build the bots' route map during the countdown, a few ms per frame (no freeze on phones).
        var anyBot = FindAnyObjectByType<AIPlayer>();
        if (anyBot != null)
        {
            var brb = anyBot.GetComponent<Rigidbody2D>();
            StartCoroutine(NavGraph.BuildAsync(Mathf.Min(anyBot.speed, 7f), Mathf.Abs(Physics2D.gravity.y) * (brb != null ? brb.gravityScale : 3.6f)));
        }

        yield return new WaitForSeconds(0.5f);

        for (int i = 3; i >= 1; i--)
        {
            UIManager.Instance?.ShowCountdown(i.ToString()); Sfx.Play("beep");
            yield return new WaitForSeconds(1f);
        }
        UIManager.Instance?.ShowCountdown("GO!"); Sfx.Play("go");
        yield return new WaitForSeconds(0.6f);
        UIManager.Instance?.HideCountdown();

        StartRace();
    }

    float _raceStart;
    bool _firstFinishCut;
    readonly Dictionary<RacePlayer, float> _best = new Dictionary<RacePlayer, float>();
    /// Higher = further along. Route-aware via NavGraph (min seconds-to-finish reached so far, so a fall
    /// doesn't flicker the ranking); falls back to world X on maps without a graph.
    float Progress(RacePlayer p)
    {
        if (p == null) return float.MinValue;
        var g = NavGraph.Current;
        if (g == null) return p.transform.position.x;
        float r = g.Remaining((Vector2)p.transform.position + Vector2.down * 0.5f);
        if (!_best.TryGetValue(p, out var b)) b = float.MaxValue;
        if (r < b) { b = r; _best[p] = b; }
        return b == float.MaxValue ? float.MinValue : -b;
    }
    void StartRace()
    {
        racing = true; _raceStart = Time.time;
        timer  = roundDuration;
        var lvl = CustomMapRace.Current ?? LevelSession.LevelToPlay;
        // Review 2026-12-19: hand maps showed ~20:00 on 1-minute courses (EstimateSeconds sums blocks in list
        // order). Use the measured par time when the map has one.
        if (lvl != null && lvl.parSeconds > 0f && !BotSim.Active)
            timer = Mathf.Clamp(Mathf.Ceil(lvl.parSeconds * 2.2f / 5f) * 5f, 90f, 480f);
        else if (lvl != null)
            timer = Mathf.Max(roundDuration, Mathf.Ceil((MapGen.EstimateSeconds(lvl) * 1.6f + 30f) / 15f) * 15f);
        _best.Clear(); _firstFinishCut = false;
        finished.Clear(); if (round <= 1) RacerBody.Bonks = RacerBody.Bonked = 0;
        foreach (var p in players) p.OnRaceStart();
    }

    void Update()
    {
        if (!racing) return;

        timer -= Time.deltaTime;
        UIManager.Instance?.UpdateTimer(timer);

        // Position tracker
        RacePlayer human = players.Find(p => p.isHuman);
        if (human != null)
        {
            int pos = 1;
            float hp = Progress(human);
            if (human.hasFinished) pos = finished.IndexOf(human) + 1;   // finished → your real finishing place
            else
            foreach (var p in players)
                if (!p.isHuman && !p.hasFinished && Progress(p) > hp) pos++;
                else if (!p.isHuman && p.hasFinished && !human.hasFinished) pos++;
            UIManager.Instance?.UpdatePosition(pos, players.Count, Mathf.Max(1, players.Count - eliminatePerRound));
        }

        if (timer <= 0) StartCoroutine(EndRound());
    }

    public void PlayerFinished(RacePlayer player)
    {
        if (!racing || player == null || player.hasFinished) return;
        player.hasFinished = true;
        finished.Add(player); Debug.Log($"[Finish] {player.name} t={Time.time - _raceStart:F1}");

        if (player.isHuman) Sfx.Play("finish");
        if (player.isHuman) GameStats.OnFinish(finished.Count, Time.time - _raceStart);
        if (player.isHuman)
            UIManager.Instance?.ShowMessage(
                string.Format(
                    LocalizationManager.Instance?.Get("msg.finished.fmt") ?? "You finished #{0}!",
                    finished.Count),
                Color.yellow, true);

        int toAdvance = Mathf.Max(1, players.Count - eliminatePerRound);
        // first finisher → the rest have at most 25 s (no more waiting minutes for a stuck bot)
        if (!_firstFinishCut && !BotSim.Active)
        {
            _firstFinishCut = true;
            if (timer > 25f) timer = 25f;
            var hum = players.Find(p => p.isHuman);
            if (hum != null && !hum.hasFinished)
                UIManager.Instance?.ShowMessage((LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian) ? "ОСТАЛОСЬ 25 СЕК!" : "25 SECONDS LEFT!", new Color(1f, 0.35f, 0.35f), true);
        }
        if (finished.Count >= toAdvance)
            StartCoroutine(EndRound());
    }

    IEnumerator EndRound()
    {
        if (!racing) yield break;
        racing = false;

        yield return new WaitForSeconds(1f);

        // Rank everyone: finishers in finish order, then non-finishers by how far they got
        // (on a timeout the leader used to be eliminated too — and if nobody finished, EVERYONE was).
        var ranking = new List<RacePlayer>(finished);
        var runners = new List<RacePlayer>();
        foreach (var p in players) if (!p.hasFinished) runners.Add(p);
        runners.Sort((a, b) => Progress(b).CompareTo(Progress(a)));
        ranking.AddRange(runners);

        int toKeep = Mathf.Max(1, players.Count - eliminatePerRound);
        List<RacePlayer> didntFinish = new List<RacePlayer>();
        for (int i = toKeep; i < ranking.Count; i++) didntFinish.Add(ranking[i]);

        foreach (var p in didntFinish)
        {
            players.Remove(p);
            p.Eliminate();
        }

        UIManager.Instance?.UpdatePlayerCount(players.Count);

        // ── Game over ────────────────────────────────────────────────────────
        // Ends as soon as the HUMAN is out too — before, an eliminated player had to sit and
        // watch the bots race every remaining round to the end.
        bool humanOut = didntFinish.Exists(p => p.isHuman);
        if (players.Count <= 1 || humanOut)
        {
            bool playerWon = !humanOut && players.Count == 1 && players[0].isHuman;
            int  place     = playerWon ? 1 : Mathf.Max(2, ranking.FindIndex(p => p.isHuman) + 1);
            GameStats.OnGameOver(playerWon, CharacterRunner.PlayerChoice);
            GameStats.OnPlace(place);
            var  loc       = LocalizationManager.Instance;
            bool ru        = loc != null && loc.Current == LocalizationManager.Lang.Russian;
            string title   = playerWon ? (loc?.Get("msg.youwin")   ?? "YOU WIN!")
                                       : (ru ? "ВЫБЫЛ" : "ELIMINATED");
            string sub     = playerWon ? (loc?.Get("msg.wintext")  ?? "You beat everyone!")
                                       : (ru ? $"Раунд {round}  ·  место #{place}  ·  попробуй ещё!"
                                             : $"Round {round}  ·  place #{place}  ·  try again!");
            if (RacerBody.Bonks + RacerBody.Bonked > 0) sub += ru ? $"\nТолчки: {RacerBody.Bonks} · тебя толкнули: {RacerBody.Bonked}" : $"\nBONKS {RacerBody.Bonks} · BONKED {RacerBody.Bonked}";
            if (LevelSession.LevelToPlay == null && !BotSim.Active)
            {
                string reward = CoinHud.Grant(place, playerWon ? round : round - 1, playerWon);
                if (reward.Length > 0) sub += "\n" + reward;
            }
            Color  col     = playerWon ? new Color(1f, 0.84f, 0.30f) : new Color(0.96f, 0.92f, 0.79f);

            yield return new WaitForSeconds(1.5f);
            UIManager.Instance?.ShowEndScreen(title, sub, col);
            yield break;
        }

        // ── Next round ───────────────────────────────────────────────────────
        round++;
        yield return new WaitForSeconds(2f);
        UIManager.Instance?.HideMessage();

        // keep the survivors list as ranked above: rebuilding it with FindObjectsByType raced against the eliminated
        // racers' 2 s fade-out → eliminated bots could come back for the next round with a wrong player count
        players.RemoveAll(p => p == null);

        StartCoroutine(Countdown());
    }

    // ── Play Again ───────────────────────────────────────────────────────────
    public void PlayAgain()
    {
        UIManager.Instance?.HideEndScreen();
        ReviveAllPlayers();
        round = 1;
        // one-tap rematch: same map, same difficulty (the extra difficulty screen was a dead step)
        UIManager.Instance?.HideHUD();
        if (DifficultyManager.Instance != null)
            DifficultyManager.Instance.Select((DifficultyManager.Diff)PlayerPrefs.GetInt("last_diff", 0));
        else UIManager.Instance?.ShowDifficultyPanel();
    }

    // ── Return to Main Menu ──────────────────────────────────────────────────
    public void ReturnToMainMenu()
    {
        if (LevelSession.LevelToPlay != null)
        {   // racing a community map → back to the maps browser (reloading restores the built-in track)
            LevelSession.LevelToPlay = null;
            UnityEngine.SceneManagement.SceneManager.LoadScene("CommunityMaps");
            return;
        }
        UIManager.Instance?.HideEndScreen();
        ReviveAllPlayers();
        round = 1;
        UIManager.Instance?.HideHUD();     // HUD belongs to the game, not the menu
        UIManager.Instance?.ShowMainMenu();
    }

    void ReviveAllPlayers()
    {
        racing = false;
        StopAllCoroutines();
        players.Clear();
        finished.Clear();

        // Find ALL players including those that were disabled (eliminated)
        foreach (var p in Object.FindObjectsByType<RacePlayer>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            p.Revive();
            players.Add(p);
        }

        UIManager.Instance?.UpdatePlayerCount(players.Count);
        UIManager.Instance?.HideCountdown();
        UIManager.Instance?.HideMessage();
    }
}
