using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class RaceManager : MonoBehaviour
{
    public static RaceManager Instance;

    public float roundDuration    = 60f;
    public int   eliminatePerRound = 2;   // E1: unused now — rounds halve the field instead (kept for old settings/prefs)

    /// E1 (Kris 14:32) / M4 (Match 2.0): each round half the field qualifies — 32→16, 16→8, 8→4 — then the final of 4.
    public static int QualifyCount(int n) => n > 4 ? n / 2 : 1;
    bool IsFinal => round > 1 && players.Count <= 4;
    public bool IsFinalRound => IsFinal;   // plan #14: hero skills are live in finals
    /// U25: how many of the current field qualify this round (0 in the final — no cut line)
    public int KeepNow => IsFinal || SurvivalOn || OneRound ? 0 : ToKeep(players.Count);
    /// D3b (Kris 17:43): the mode picked on the mode-select screen. Elimination = the full 32→1 match; Quick = one race
    /// of 8 on the rotation map (no hub, places + coins); Training = the human alone on the map (no timer, no score).
    public enum MatchMode { Elimination = 1, Quick = 0, Training = 4 }
    public static MatchMode Mode = MatchMode.Elimination;
    public static bool OneRound => Mode != MatchMode.Elimination && !BotSim.Active && LevelSession.LevelToPlay == null;
    public static bool Training => Mode == MatchMode.Training && !BotSim.Active;
    public const int QuickField = 8;
    /// KRIS 12-30 01:03 map categories: a size tab / lobby RACE N entry starts one race with exactly this many racers (0 = QuickField)
    public static int FieldOverride;
    float _humanFinishT = -1f;
    /// review aid ?outme=1 (with elimtest): the human always ranks last → shows the «ещё N мест» helper and the U30 near-miss card
    static bool OutMe => CaptureMode.ElimTest && (Application.absoluteURL ?? "").Contains("outme=1");
    int ToKeep(int n) => OneRound ? n : CaptureMode.ElimTest && !OutMe ? Mathf.Max(1, Mathf.Min(QualifyCount(n), n - 3)) : QualifyCount(n);

    private List<RacePlayer> players  = new List<RacePlayer>();
    private List<RacePlayer> finished = new List<RacePlayer>();
    private bool  racing = false;
    public  bool  IsRacing     => racing;
    public  float RaceTime     => racing ? Time.time - _raceStart : 0f;   // review2 #101 finish guard
    public  int   CurrentRound => round;
    public  float TimeRemaining => timer;
    public  IReadOnlyList<RacePlayer> GetActivePlayers() => players;
    private float timer;
    private int   round = 1;

    void Awake()
    {
        Gathering = false; PreStart = false; SurvivalOn = false; ClimbFinal = false; ChainFinal = false; SetFinal = null;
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
        PageDpr.Race(true);
        UIManager.Instance?.HideDifficultyPanel();
        bool wiped = PlayWipe.Active;   // U65: the petal wipe stands in for the loading screen
        if (!wiped) UIManager.Instance?.ShowLoading();
        // B4 (Kris 17:33 «лобби не на старте, ОТДЕЛЬНО»): round 1 of a fresh match opens in the separate parkour hub
        // (Resources/Levels/hub.json) while the other 15 join one by one; then the race map is loaded.
        // Not on rematch / later rounds / BotSim / ?elimtest; ?nolobby=1 skips it.
        // M2 (Kris 00:37): EVERY play goes through the hub — PLAY AGAIN too
        bool gather = round <= 1 && !BotSim.Active && !CaptureMode.ElimTest
                      && !TestLaunch.Has("nolobby=1") && !FinalTest && !R2Test && !OneRound;
        if (OneRound && round <= 1)
        {   // D3b: quick race = human + 7 bots, training = the human alone (the rest sit the match out, revived on return)
            players.RemoveAll(p => p == null);
            players.Sort((a, b) => b.isHuman.CompareTo(a.isHuman));
            int keep = Training ? 1 : NetRoom.InRace ? players.Count : FieldOverride > 0 ? Mathf.Min(FieldOverride, players.Count) : QuickField;   // KRIS 00:31: a friends room races the full field
            if (Training && NetRoom.InRace)
            {   // KRIS 12-29 20:5x: the ring / polygon with friends = the room's players only, no bots
                for (int i = players.Count - 1; i >= 0; i--) if (!NetRace.IsHumanRacer(players[i])) { players[i].gameObject.SetActive(false); players.RemoveAt(i); }
            }
            else
            for (int i = players.Count - 1; i >= keep; i--) { players[i].gameObject.SetActive(false); players.RemoveAt(i); }
            UIManager.Instance?.UpdatePlayerCount(players.Count);
            Debug.Log($"[Mode] {Mode}: {players.Count} racer(s)");
            if (!NetRoom.InRace && !Training) CustomMapRace.ReplaceStart();   // KRIS 02:12: start grid for the cut field (8 = one row)
        }
        if (R2Test && round <= 1)
        {   // review aid ?r2test=1: straight into round 2 on the vertical map (human + 7 bots)
            players.RemoveAll(p => p == null);
            players.Sort((a, b) => b.isHuman.CompareTo(a.isHuman));
            for (int i = players.Count - 1; i >= 16; i--) { players[i].gameObject.SetActive(false); players.RemoveAt(i); }
            round = 2;
        }
        if (FinalTest && round <= 1)
        {   // review aid ?finaltest=1: straight into the 4-player survival final (human + 3 bots)
            players.RemoveAll(p => p == null);
            players.Sort((a, b) => b.isHuman.CompareTo(a.isHuman));
            for (int i = players.Count - 1; i >= 4; i--) { players[i].gameObject.SetActive(false); players.RemoveAt(i); }
            round = 2;
        }
        _rematch = false;
        if (gather) EnterHub();   // built behind the loading screen
        if (wiped && !gather) PlayWipe.SetText("Preparing the track", "Готовим трассу");
        yield return new WaitForSecondsRealtime(wiped ? 0.5f : 1.3f);
        UIManager.Instance?.HideLoading();
        UIManager.Instance?.ShowHUD();
        if (wiped) { yield return null; PlayWipe.Release(); }
        if (gather) yield return StartCoroutine(GatherRoutine());
        yield return StartCoroutine(Countdown());
    }

    /// True while racers gather in the pre-race lobby (the human runs free, bots wander the hub).
    public static bool Gathering;
    /// True while the parkour hub level is the loaded map (B4).
    public static bool InHub;
    LevelData _hubRaceMap;     // race map chosen before the hub (null = classic track)
    bool _hubOn;
    static LevelData _hubLevel;
    static bool HubTest => (Application.absoluteURL ?? "").Contains("hubtest=1");
    readonly Dictionary<RacePlayer, Vector4> _wander = new Dictionary<RacePlayer, Vector4>();   // x target, retarget at, jump at, speed
    readonly List<Vector3> _secretPos = new List<Vector3>();

    static LevelData HubLevel()
    {
        if (_hubLevel != null) return _hubLevel;
        var ta = Resources.Load<TextAsset>("Levels/hub");
        if (ta == null) { Debug.LogWarning("[Hub] Levels/hub missing"); return null; }
        _hubLevel = JsonUtility.FromJson<LevelData>(ta.text);
        _hubLevel.startX = 26f; _hubLevel.startY = 0.5f;   // plaza (hub.json has no start: the schematic's spawn dots)
        return _hubLevel;
    }

    void EnterHub()
    {
        var hub = HubLevel(); if (hub == null) return;
        _hubRaceMap = CustomMapRace.Current;
        CustomMapRace.Apply(hub);
        _hubOn = true; InHub = true;
        HubTutorial.Ensure();   // U55
        _wander.Clear();
        // spread the racers over the plaza (bots pop in at their own spot, the human in the middle)
        players.RemoveAll(p => p == null);
        foreach (var p in players)
        {
            float x = p.isHuman ? 26f : Random.Range(11f, 38f);
            if (!p.isHuman && x > 18.8f && x < 23.2f) x += 4.6f;   // not on the trampoline
            p.SetSpawn(new Vector3(x, 1.0f, 0f));
        }
        // B5: the hub's three coins are secrets (+coins once a day each, «КРАСАВЧИК!»)
        _secretPos.Clear();
        var root = GameObject.Find("CustomTrack");
        if (root != null)
        {
            var coins = new List<SakuraCoin>(root.GetComponentsInChildren<SakuraCoin>(true));
            coins.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            for (int i = 0; i < coins.Count; i++) { coins[i].MakeSecret("hub" + i); _secretPos.Add(coins[i].transform.position); }
        }
        Debug.Log($"[Hub] enter, race map={(_hubRaceMap != null ? _hubRaceMap.name : "classic")}, secrets={_secretPos.Count}");
    }

    void LeaveHub()
    {
        if (!_hubOn) return;
        _hubOn = false; InHub = false;
        CustomMapRace.Apply(_hubRaceMap);   // null = classic track + classic spawns
        _wander.Clear();
        Debug.Log($"[Hub] exit -> {(_hubRaceMap != null ? _hubRaceMap.name : "classic")}");
        _hubRaceMap = null;
    }
    bool _rematch;
    float _gMinX, _gMaxX, _gatherT0;

    IEnumerator GatherRoutine()
    {
        var ui = UIManager.Instance;
        var L  = LocalizationManager.Instance;
        PreStart = false;
        players.RemoveAll(p => p == null);
        foreach (var p in players) p.ResetForRound();
        int total = players.Count;
        var human = players.Find(p => p.isHuman);
        var bots  = players.FindAll(p => !p.isHuman);
        _gatherT0 = Time.time;

        // (no hub level available) the human may roam the start floor only: span of the start spots + a little margin
        _gMinX = float.MaxValue; _gMaxX = float.MinValue;
        foreach (var p in players) { float x = p.SpawnPoint.x; _gMinX = Mathf.Min(_gMinX, x); _gMaxX = Mathf.Max(_gMaxX, x); }
        float pad = CustomMapRace.Current != null ? 0.3f : 0.8f;
        _gMinX -= pad; _gMaxX += pad;
        if (_gMaxX - _gMinX < 4f) { float c = (_gMinX + _gMaxX) * 0.5f; _gMinX = c - 2f; _gMaxX = c + 2f; }

        foreach (var b in bots) b.gameObject.SetActive(false);
        Gathering = true;
        if (human != null && human.TryGetComponent<PlayerController>(out var hpc)) hpc.canControl = true;

        ui?.SetRaceChips(false);
        ui?.ShowRoundText(L != null ? L.Get("lobby.hud") : "Lobby");
        int n = human != null ? 1 : 0;
        ui?.UpdatePlayerCount(n);
        ui?.ShowLobbyCount(n, total, false);
        Debug.Log($"[Lobby] gathering {total} racers, floor x=[{_gMinX:F1},{_gMaxX:F1}]");
        _forceStart = false;
        if (_hubOn && SkillRating.ShowsPlayed > 0) HubHud.ShowForceStart(ForceStart);   // review2 #106: not in a new profile's first show (the hub tutorial needs the time)   // TEMP (Kris 00:37): FORCE START button
        float gap = bots.Count > 20 ? 0.22f : 0.3f;
        float stay = HubTest ? 60f : 10f;
        if (_hubOn)
        {   // U22 matchmaking header: ETA + avatars + LEAVE
            HubHud.HeaderBegin(() => { Debug.Log("[Lobby] left the hub"); ReturnToMainMenu(); });
            if (human != null && human.TryGetComponent<CharacterRunner>(out var hcr)) HubHud.HeaderJoined(hcr.setIndex);
        }
        int left = bots.Count;
        System.Func<float> eta = () => Mathf.Max(stay - (Time.time - _gatherT0), left * gap * 0.95f + 0.4f) + 3f;
        if (_hubOn) HubHud.HeaderEta(eta());
        { float w0 = Time.time; while (Time.time - w0 < 0.6f) { if (_hubOn) HubHud.HeaderEta(eta()); yield return null; } }

        // random join order
        for (int i = bots.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (bots[i], bots[j]) = (bots[j], bots[i]); }
        // M2: tighter wait (Kris: feel the hub, ~15-20 s total): joins every 0.12-0.32 s, then a short stay + 3-2-1
        foreach (var b in bots)
        {
            if (!_forceStart) { float w = Random.Range(gap * 0.5f, gap * 1.4f); float t0 = Time.time; while (Time.time - t0 < w && !_forceStart) { if (_hubOn) HubHud.HeaderEta(eta()); yield return null; } }
            left--;
            if (b == null) continue;
            b.gameObject.SetActive(true);
            b.ResetForRound();
            int order = 10;
            if (b.TryGetComponent<CharacterRunner>(out _))
                foreach (var sr in b.GetComponentsInChildren<SpriteRenderer>()) order = Mathf.Max(order, sr.sortingOrder + 1);
            JoinPuff.At(b.transform.position, order);
            Sfx.Play("coin", 0.25f);
            n++;
            ui?.LobbyJoined(PlayerNameTag.NameOf(b.transform));
            if (_hubOn && b.TryGetComponent<CharacterRunner>(out var bcr)) HubHud.HeaderJoined(bcr.setIndex);
            ui?.ShowLobbyCount(n, total, true);
            ui?.UpdatePlayerCount(n);
        }
        Debug.Log($"[Lobby] full {n}/{total}{(_forceStart ? " (forced)" : "")}");
        if (!_forceStart) yield return new WaitForSeconds(0.4f);
        // the hub is a place to play, not only a queue: M2 stay ~10 s before the 3-2-1 (?hubtest=1: ~60 s for reviews)
        if (_hubOn)
            while (Time.time - _gatherT0 < stay && !_forceStart) { HubHud.HeaderEta(eta()); yield return null; }
        HubHud.HideForceStart(); HubHud.HeaderHide();
        for (int i = 3; i >= 1; i--)
        {
            ui?.ShowCountdown(string.Format(L != null ? L.Get("lobby.startin.fmt") : "STARTING IN {0}", i));
            Sfx.Play("beep", 0.4f);
            yield return new WaitForSeconds(1f);
        }
        EndGathering();
        if (_hubOn)
        {   // hub → race map behind a short loading screen
            UIManager.Instance?.ShowLoading();
            yield return null;
            LeaveHub();
            yield return new WaitForSecondsRealtime(0.5f);
            UIManager.Instance?.HideLoading();
        }
    }

    // TEMP (Kris 00:37, remove once the lobby timing is settled): FORCE START fills the hub with the remaining bots at once
    // and jumps straight to the 3-2-1.
    bool _forceStart;
    void ForceStart()
    {
        if (!Gathering || _forceStart) return;
        _forceStart = true;
        Debug.Log("[Lobby] TEMP force start");
    }

    void EndGathering()
    {
        Gathering = false;
        HubHud.HideForceStart(); HubHud.HeaderHide();
        foreach (var p in players) if (p != null && p.isHuman && p.TryGetComponent<PlayerController>(out var pc)) pc.canControl = false;
        UIManager.Instance?.HideCountdown();
        UIManager.Instance?.HideLobby();
        UIManager.Instance?.SetRaceChips(true);
    }

    /// True from the round reset until GO: racers stand on their start spots, facing right, frozen.
    public static bool PreStart;
    /// M22: on the start pods during 3-2-1 — the human may only turn (PlayerController).
    public static bool FeetLocked;
    /// M22: the start gate is shut during 3-2-1 and for GATE_HOLD seconds after GO (the race clock already runs).
    public static bool GateClosed => PreStart || _gateHoldS;
    static bool _gateHoldS;
    object _flownMap;   // map the start flyover was last shown for (rematch / later rounds skip it)

    void FixedUpdate()
    {
        if (Gathering)
        {
            foreach (var p in players)
            {
                if (p == null || !p.isActiveAndEnabled || !p.TryGetComponent<Rigidbody2D>(out var rb)) continue;
                if (p.isHuman)
                {   // free run (in the hub its own walls hold you; on the start floor: clamp)
                    if (_hubOn) continue;
                    float x = rb.position.x;
                    if (x < _gMinX || x > _gMaxX)
                    {
                        rb.position = new Vector2(Mathf.Clamp(x, _gMinX, _gMaxX), rb.position.y);
                        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                        if (p.TryGetComponent<RacerBody>(out var hb)) hb.ExtVx = 0f;
                    }
                }
                else if (_hubOn) Wander(p, rb);
                else
                {   // joined bots stand idle where they appeared
                    rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, rb.linearVelocity.y));
                    if (p.TryGetComponent<RacerBody>(out var b)) { b.ExtVx = 0f; b.IntentVx = 0f; }
                }
            }
            return;
        }
        if (SurvivalOn && racing)
        {
            foreach (var p in players)
                if (p != null && !p.isHuman && p.isActiveAndEnabled && p.TryGetComponent<Rigidbody2D>(out var srb))
                { if (KnockFinal) KnockOff.DriveBot(p, srb); else if (SawFinal) SawDodge.DriveBot(p, srb); else if (BeatFinal) BeatFloor.DriveBot(p, srb); else SurvivalBot(p, srb); }
            return;
        }
        if (_gateHold)
        {
            if (!racing || Time.time >= _gateOpenAt) EndGateHold();
            else
            {
                foreach (var p in players)
                    if (p != null && !p.isHuman && p.isActiveAndEnabled && p.TryGetComponent<Rigidbody2D>(out var hrb)) GateRun(p, hrb);
                return;
            }
        }
        if (!PreStart) return;
        // frozen until GO: no sliding, no shove carried over, no hitch (gravity still settles them on the floor)
        foreach (var p in players)
        {
            if (p == null || !p.isActiveAndEnabled) continue;
            if (_gateRun)
            {   // M7 start zone: the human runs free, bots line up behind the gate; M15b: everyone floats down from the air
                if (p.TryGetComponent<Rigidbody2D>(out var grb)) { if (!p.isHuman) GateRun(p, grb); DropFloat(p, grb); }
                continue;
            }
            if (p.TryGetComponent<Rigidbody2D>(out var rb)) rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, rb.linearVelocity.y));
            if (p.TryGetComponent<RacerBody>(out var b)) { b.ExtVx = 0f; b.IntentVx = 0f; }
        }
    }

    // ── M7 start zone: deck → pen → gate ─────────────────────────────
    bool _gateRun;
    readonly Dictionary<RacePlayer, Vector2> _gateGo = new Dictionary<RacePlayer, Vector2>();   // x target in the pen, jog speed

    /// After the flyover on a map with a StartGate: the human gets control, every bot gets a spot in the pen
    /// (front bots nearest the gate), so the whole pack gathers during GET READY 3-2-1 and bursts out on GO.
    void BeginGateRun()
    {
        _gateRun = false; _gateGo.Clear();
        if (SurvivalOn || BotSim.Active || !StartGate.Any) return;
        if (_pods)
        {   // M22: stand on the pods, feet fixed until GO (turning only); nobody walks during 3-2-1
            var hh = players.Find(p => p != null && p.isHuman && p.isActiveAndEnabled);
            if (hh != null && hh.TryGetComponent<PlayerController>(out var hpc)) { hpc.ResetMotion(); hpc.canControl = true; }
            FeetLocked = true;
            return;
        }
        // M8/M9: any number of gates (twin-gate zones have one each side, some maps run left). Each bot takes the
        // nearest gate; its pen is on the deck's side of that gate; bots line up nearest-first from the gate.
        var gates = StartGate.All.FindAll(g => g != null);
        var bots = players.FindAll(p => p != null && p.isActiveAndEnabled && !p.isHuman);
        float deckX = 0f; foreach (var b in bots) deckX += b.transform.position.x; deckX = bots.Count > 0 ? deckX / bots.Count : 0f;
        var queue = new Dictionary<StartGate, List<RacePlayer>>();
        foreach (var g in gates) queue[g] = new List<RacePlayer>();
        foreach (var b in bots)
        {
            StartGate best = gates[0]; float bd = float.MaxValue;
            foreach (var g in gates) { float d = Mathf.Abs(g.transform.position.x - b.transform.position.x); if (d < bd) { bd = d; best = g; } }
            queue[best].Add(b);
        }
        foreach (var g in gates)
        {
            var q = queue[g]; float gxc = g.MinX * 0.5f + g.MaxX * 0.5f;
            int side = deckX >= gxc ? 1 : -1;   // the pen lies toward the deck
            float edge = side > 0 ? g.MaxX : g.MinX;
            q.Sort((a, b) => Mathf.Abs(a.transform.position.x - gxc).CompareTo(Mathf.Abs(b.transform.position.x - gxc)));
            for (int i = 0; i < q.Count; i++)
            {
                float px = edge + side * (0.55f + 0.34f * i + Random.Range(0f, 0.08f));
                _gateGo[q[i]] = new Vector2(px, Random.Range(5.4f, 7.2f));
                DropIn(q[i], px, g.FloorY, Random.Range(5.5f, 9.5f));   // M15b: appear in the air above the pen
            }
        }
        var h = players.Find(p => p != null && p.isHuman && p.isActiveAndEnabled);
        if (h != null)
        {   // M15b: the human drops in too (front of the pen at the gate nearest to where they stood) and plays at once
            StartGate hg = gates[0]; float hd = float.MaxValue;
            foreach (var g in gates) { float d = Mathf.Abs(g.transform.position.x - h.transform.position.x); if (d < hd) { hd = d; hg = g; } }
            float hgc = hg.MinX * 0.5f + hg.MaxX * 0.5f; int hs = deckX >= hgc ? 1 : -1;
            DropIn(h, (hs > 0 ? hg.MaxX : hg.MinX) + hs * 1.6f, hg.FloorY, 8f);
            if (h.TryGetComponent<PlayerController>(out var pc)) { pc.ResetMotion(); pc.canControl = true; }
        }
        // M15b bug (Kris 05:04 "at the doors I can't move"): the pen packed with bots (velocity pinned every step) walled
        // the human in. Until GO the human passes through bots; collisions come back on GO (SetPenPassThrough(false)).
        SetPenPassThrough(true);
        _gateRun = true;
        Debug.Log($"[StartZone] {gates.Count} gate(s): {bots.Count} bots + human drop into the pens (deck x={deckX:F1}), human free");
    }

    // ── M15b: drop-in from the air ──
    const float DROP_VY = -3.6f;   // slow float down (≈2 s from 8 u: lands during 3-2-1)
    readonly Dictionary<RacePlayer, float> _dropping = new Dictionary<RacePlayer, float>();

    void DropIn(RacePlayer p, float x, float floorY, float h)
    {
        if (p == null || !p.TryGetComponent<Rigidbody2D>(out var rb)) return;
        // never spawn inside a roof: cap the height under the first ceiling above the pen floor
        int gm = LayerMask.GetMask("Ground");
        var hit = Physics2D.Raycast(new Vector2(x, floorY + 0.4f), Vector2.up, h + 2f, gm);
        if (hit.collider != null) h = Mathf.Max(1.2f, hit.distance + 0.4f - 1.6f);
        var pos = new Vector2(x, floorY + h);
        rb.position = pos; p.transform.position = new Vector3(pos.x, pos.y, p.transform.position.z);
        rb.linearVelocity = new Vector2(0f, DROP_VY);
        if (p.TryGetComponent<RacerBody>(out var b)) { b.ExtVx = 0f; b.IntentVx = 0f; }
        if (p.TryGetComponent<PlayerController>(out var pc)) pc.UpdateSpawnPoint(new Vector2(x, floorY + 1.2f));
        _dropping[p] = Time.time;
    }

    /// Slow descent until the racer touches down (after that: normal gravity / free play in the pen).
    void DropFloat(RacePlayer p, Rigidbody2D rb)
    {
        if (!_dropping.TryGetValue(p, out var t0)) return;
        float vy = rb.linearVelocity.y;
        if (Time.time - t0 > 0.25f && vy > -0.3f) { _dropping.Remove(p); return; }   // landed (or jumped)
        if (vy < DROP_VY) rb.linearVelocity = new Vector2(rb.linearVelocity.x, DROP_VY);
    }

    static void SetPenPassThrough(bool on)
    {
        int pl = LayerMask.NameToLayer("Player"); if (pl < 0) return;
        if (!on && GhostFly.PhysHost != null) return;   // a ghost keeps its own pass-through
        bool solo = (Application.absoluteURL ?? "").Contains("solo=1");
        Physics2D.IgnoreLayerCollision(pl, RacerBody.BotLayer, on || solo);
    }

    // ── M22: pods → GO → jump down into the pen → gate holds GATE_HOLD s (the crush) → opens ──
    const float GATE_HOLD = 5.5f;
    bool _pods, _gateHold; float _gateOpenAt, _podCx;
    readonly Dictionary<RacePlayer, Vector2> _gateFall = new Dictionary<RacePlayer, Vector2>();   // pen floor y, gate dir
    readonly Dictionary<RacePlayer, float> _stepOff = new Dictionary<RacePlayer, float>();

    void BeginGateHold()
    {
        _gateGo.Clear(); _gateFall.Clear(); _stepOff.Clear();
        var gates = StartGate.All.FindAll(g => g != null);
        if (gates.Count == 0) return;
        var bots = players.FindAll(p => p != null && p.isActiveAndEnabled && !p.isHuman);
        var human = players.Find(p => p != null && p.isHuman && p.isActiveAndEnabled);
        float deckX = 0f; int n = 0;
        foreach (var p in players) if (p != null && p.isActiveAndEnabled) { deckX += p.transform.position.x; n++; }
        deckX = n > 0 ? deckX / n : 0f; _podCx = deckX;
        var queue = new Dictionary<StartGate, List<RacePlayer>>();
        foreach (var g in gates) queue[g] = new List<RacePlayer>();
        foreach (var b in bots)
        {
            StartGate best = gates[0]; float bd = float.MaxValue;
            foreach (var g in gates) { float d = Mathf.Abs(g.transform.position.x - b.transform.position.x); if (d < bd) { bd = d; best = g; } }
            queue[best].Add(b);
        }
        foreach (var g in gates)
        {
            var q = queue[g]; float gxc = g.MinX * 0.5f + g.MaxX * 0.5f;
            int side = deckX >= gxc ? 1 : -1;
            float edge = side > 0 ? g.MaxX : g.MinX;
            q.Sort((a, b) => Mathf.Abs(a.transform.position.x - gxc).CompareTo(Mathf.Abs(b.transform.position.x - gxc)));
            for (int i = 0; i < q.Count; i++)
            {
                float px = edge + side * (0.55f + 0.36f * i + Random.Range(0f, 0.1f));
                _gateGo[q[i]] = new Vector2(px, Random.Range(5.6f, 7.4f));
                _gateFall[q[i]] = new Vector2(g.FloorY, -side);
                if (q[i].TryGetComponent<AIPlayer>(out var ai)) ai.canMove = false;   // driven to the gate until it opens
            }
            if (human != null)
            {
                StartGate hg = gates[0]; float hd = float.MaxValue;
                foreach (var gg in gates) { float d = Mathf.Abs(gg.transform.position.x - human.transform.position.x); if (d < hd) { hd = d; hg = gg; } }
                if (hg == g && human.TryGetComponent<PlayerController>(out var hpc)) hpc.UpdateSpawnPoint(new Vector2(edge + side * 1.2f, g.FloorY + 1.2f));
            }
        }
        _gateHold = true; _gateHoldS = true; _gateOpenAt = Time.time + GATE_HOLD;
        Debug.Log($"[StartZone] M22 pods: GO, {bots.Count} bots head for {gates.Count} gate(s), gate opens in {GATE_HOLD}s");
    }

    void EndGateHold()
    {
        _gateHold = false; _gateHoldS = false;
        if (!racing) return;
        foreach (var p in players)
            if (p != null && !p.isHuman && p.isActiveAndEnabled && !p.hasFinished && p.TryGetComponent<AIPlayer>(out var ai)) ai.canMove = true;
        int high = 0, tot = 0;
        foreach (var kv in _gateFall) if (kv.Key != null && kv.Key.isActiveAndEnabled) { tot++; if (kv.Key.transform.position.y > kv.Value.x + 2.4f) high++; }
        Debug.Log($"[StartZone] M22 gate open: {tot - high}/{tot} bots down in the pens");
    }

    void GateRun(RacePlayer p, Rigidbody2D rb)
    {
        float vx = 0f;
        if (_gateGo.TryGetValue(p, out var g))
        {
            float dx = g.x - rb.position.x;
            if (Mathf.Abs(dx) > 0.12f) vx = Mathf.Sign(dx) * Mathf.Min(g.y, Mathf.Abs(dx) * 6f + 0.5f);
            // M22: still up on a pod right above the spot → step off toward the gate
            // (hysteresis: once stepping off, keep walking inward until it has dropped a level; the inner edge is always open)
            if (_gateHold && _gateFall.TryGetValue(p, out var f))
            {
                float y = rb.position.y;
                if (!_stepOff.TryGetValue(p, out var sy) && Mathf.Abs(dx) <= 0.9f && y > f.x + 2.4f) { _stepOff[p] = y; sy = y; }
                if (_stepOff.TryGetValue(p, out sy))
                {
                    if (y < sy - 1.2f || y <= f.x + 2.4f) _stepOff.Remove(p);
                    else vx = (rb.position.x < _podCx ? 1f : -1f) * g.y * 0.7f;
                }
            }
        }
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        if (p.TryGetComponent<RacerBody>(out var b)) { b.ExtVx = 0f; b.IntentVx = vx; }
    }

    /// Hub bots: stroll to a random spot on the plaza, pause, hop now and then (no NavGraph needed).
    void Wander(RacePlayer p, Rigidbody2D rb)
    {
        float now = Time.time;
        if (!_wander.TryGetValue(p, out var w)) w = new Vector4(Random.Range(2f, 38f), now + Random.Range(0.5f, 2f), now + Random.Range(0.8f, 3f), Random.Range(3.2f, 5.2f));
        float dx = w.x - rb.position.x;
        if (now > w.y || Mathf.Abs(dx) < 0.3f)
        {   // new goal; sometimes just stand for a moment
            w.x = Random.value < 0.25f ? rb.position.x : Random.Range(2f, 38f);
            w.y = now + Random.Range(1.5f, 4.5f);
            dx = w.x - rb.position.x;
        }
        float vx = Mathf.Abs(dx) < 0.3f ? 0f : Mathf.Sign(dx) * w.w;
        float vy = rb.linearVelocity.y;
        if (now > w.z && Mathf.Abs(vy) < 0.05f)
        {
            vy = p.TryGetComponent<AIPlayer>(out var ai) ? ai.jumpForce * Random.Range(0.8f, 1.05f) : 13f;
            w.z = now + Random.Range(1.2f, 4f);
        }
        rb.linearVelocity = new Vector2(vx, vy);
        if (p.TryGetComponent<RacerBody>(out var b)) { b.ExtVx = 0f; b.IntentVx = vx; }
        _wander[p] = w;
    }

    /// U27: a click / tap that lands on a real button (WATCH / GHOST / HOME / PAUSE …) goes to that button and does NOT
    /// skip the flyover; only taps on empty space (or any key) skip.
    static bool SkipPressed()
    {
        var kb = Keyboard.current; var ms = Mouse.current; var ts = Touchscreen.current;
        if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
        if (ms != null && ms.leftButton.wasPressedThisFrame && !OverButton(ms.position.ReadValue())) return true;
        if (ts != null)
            foreach (var tc in ts.touches)
                if (tc.press.wasPressedThisFrame && !OverButton(tc.position.ReadValue())) return true;
        return false;
    }
    static readonly List<UnityEngine.EventSystems.RaycastResult> _uiHits = new List<UnityEngine.EventSystems.RaycastResult>();
    static bool OverButton(Vector2 screen)
    {
        var es = UnityEngine.EventSystems.EventSystem.current; if (es == null) return false;
        var ped = new UnityEngine.EventSystems.PointerEventData(es) { position = screen };
        _uiHits.Clear(); es.RaycastAll(ped, _uiHits);
        foreach (var h in _uiHits)
        {
            if (h.gameObject == null) continue;
            var sel = h.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>();
            if (sel != null && sel.interactable && sel.isActiveAndEnabled) return true;
        }
        return false;
    }

    /// Kris #3: a short camera pass finish → start before the first countdown, so you see where you're going.
    /// Any key / click / tap skips it.
    IEnumerator Flyover()
    {
        var cf = CameraFollow.Instance; var cam = Camera.main;
        var fin = FindAnyObjectByType<FinishLine>();
        var human = players.Find(p => p != null && p.isHuman);
        if (cf == null || cam == null || fin == null || human == null || cf.target == null) yield break;
        UIManager.Instance?.HideCountdown();
        cf.Snap();
        Vector3 to = cam.transform.position;
        // frame the finish like the follow camera frames a runner standing there (flag pivot / trigger centre sits high)
        var fc = fin.GetComponent<Collider2D>();
        float finFloor = fc != null ? fc.bounds.min.y : fin.transform.position.y - 1f;
        Vector3 from = new Vector3(fin.transform.position.x, finFloor + 0.7f + cf.offset.y, to.z);
        to.x = ClampCamX(cam, to.x); from.x = ClampCamX(cam, from.x);
        if ((from - to).sqrMagnitude < 4f) yield break;   // finish already on screen
        cf.enabled = false;
        const float HOLD = 0.4f, PAN = 1.8f;
        float t = 0f;
        yield return null;                                 // the tap that started the race doesn't count
        while (t < HOLD + PAN)
        {
            if (SkipPressed()) break;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - HOLD) / PAN));
            cam.transform.position = Vector3.Lerp(from, to, k);
            t += Time.deltaTime;
            yield return null;
        }
        cf.enabled = true; cf.Snap();
    }

    static float ClampCamX(Camera cam, float x)
    {
        if (CameraFollow.WorldMaxX <= CameraFollow.WorldMinX) return x;
        float half = cam.orthographicSize * cam.aspect;
        float lo = CameraFollow.WorldMinX + half - 0.5f, hi = CameraFollow.WorldMaxX - half + 0.5f;
        return lo <= hi ? Mathf.Clamp(x, lo, hi) : (CameraFollow.WorldMinX + CameraFollow.WorldMaxX) * 0.5f;
    }

    IEnumerator Countdown()
    {
        PreStart = true; _gateRun = false;
        SpectateHud.End();
        players.RemoveAll(p => p == null);
        // M6: every round of a match has its own map (R1 = the player's pick, R2 = vertical pool, R3 = a race map not yet
        // raced in this match, final = arena). MatchMap() picks once per round from the pool, no repeats within a match.
        if (round >= 2 && !IsFinal && !_arenaOn && !BotSim.Active && LevelSession.LevelToPlay == null)
        {
            var want = MatchMap(round);
            if (want != null && !ReferenceEquals(want, CustomMapRace.Current))
            {
                UIManager.Instance?.ShowLoading();
                yield return null;
                EnterRoundMap(want);
                yield return new WaitForSecondsRealtime(0.6f);
                UIManager.Instance?.HideLoading();
            }
        }
        // E3: the final of 4 is a survival match in the hand-made crater arena (Resources/Levels/final_arena.json)
        if (IsFinal && !_arenaOn && !ClimbFinal && !BotSim.Active && DefaultLevels.SetShow && DefaultLevels.SetTrial(4) != null && !TestLaunch.Has("final="))   // T7: ?final=… forces a super mode
        {
            UIManager.Instance?.ShowLoading();
            yield return null;
            SetFinal = DefaultLevels.SetTrial(4);
            ClimbFinal = true;
            EnterRoundMap(SetFinal);
            Debug.Log($"[SetShow] final in: trial {DefaultLevels.SetId(4)} {SetFinal.name}, {players.Count} racers");
            yield return new WaitForSecondsRealtime(0.6f);
            UIManager.Instance?.HideLoading();
        }
        if (IsFinal && !_arenaOn && !ClimbFinal && !BotSim.Active)
        {
            int mode = PickFinalMode();
            if (mode == 2 && ClimbLevel() == null) mode = 0;
            if (mode == 4 && (ChainLevel() == null || players.Count < 4)) mode = 2;
            // M21: title splash — roulette over the three super modes, lands on the picked one (tap skips)
            if (!TestLaunch.Active) yield return StartCoroutine(SuperSplash.Play(mode));   // test menu: no roulette
            UIManager.Instance?.ShowLoading();
            yield return null;
            if (mode == 4) EnterChain();   // T8: chained duos up the tower, tide below
            else if (mode == 2 && ClimbLevel() != null) EnterClimb();   // M20: first to the top = a vertical race, first finisher wins
            else EnterArena(mode);
            yield return new WaitForSecondsRealtime(0.6f);
            UIManager.Instance?.HideLoading();
        }
        UIManager.Instance?.SetRaceChips(true);
        bool ruR = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        UIManager.Instance?.ShowRoundText(SurvivalOn ? (CrownFinal ? (ruR ? "Финал · корона" : "Final · crown") : KnockFinal ? (ruR ? "Финал · сбрось!" : "Final · knock-off") : SawFinal ? (ruR ? "Финал · пилорама" : "Final · saw dodge") : BeatFinal ? (ruR ? "Финал · пол по бите" : "Final · beat floor") : (ruR ? "Финал · выживание" : "Final · survival"))
            : SetFinal != null ? (ruR ? $"Финал · {RoundPath.MapTitle(SetFinal.name)}" : $"Final · {SetFinal.name}")
            : ChainFinal ? (ruR ? "Финал · цепь на двоих" : "Final · chained duos")
            : ClimbFinal ? (ruR ? "Финал · кто первый наверх" : "Final · first to the top")
            : round > 1 && players.Count <= 4 ? (ruR ? "Финал" : "Final")
            : Training ? (ruR ? "Тренировка" : "Training") : OneRound ? (FieldOverride > 0 ? (ruR ? $"Забег · {FieldOverride}" : $"Race · {FieldOverride}") : (ruR ? "Быстрый забег" : "Quick race"))
            : TrialCrown.Inst != null ? (ruR ? $"Испытание {RoundPath.TrialNo(round, players.Count)} · схватка" : $"Trial {RoundPath.TrialNo(round, players.Count)} · crown brawl")
            : (ruR ? $"Испытание {RoundPath.TrialNo(round, players.Count)} · {RoundPath.TrialType(RoundPath.TrialNo(round, players.Count)).ToLowerInvariant()}" : $"Trial {RoundPath.TrialNo(round, players.Count)} · {RoundPath.TrialType(RoundPath.TrialNo(round, players.Count)).ToLowerInvariant()}"));
        UIManager.Instance?.UpdatePlayerCount(players.Count);

        FinishFeed.Clear(); ElimFeed.Clear();
        foreach (var p in players) p.ResetForRound();
        if (ChainFinal) ChainDuo.Begin(players);   // T8: duo spawns on the islands + chains
        if (players.Count > 0 && players[0] != null) SpectateHud.OnRoundReset(players[0].transform.position);
        UIManager.Instance?.ResetPosition(players.Count);
        UIManager.Instance?.ShowQualified(0, ToKeep(players.Count), IsFinal);
        _firstFinishCut = false;   // task 48: the new round's clock starts hidden (last round's cut must not show it red)
        UIManager.Instance?.UpdateTimer(RoundTime());   // GET READY shows this round's real time (was last round's 1:15 / 0:00)
        SakuraCoin.ResetAll();
        CoinHud.ResetRace();
        // M22 (Kris 13:26): everybody on their own checkered pod over the start deck (maps with a start gate)
        _pods = false;
        if (!SurvivalOn && !ClimbFinal && !BotSim.Active && StartGate.Any)
        {
            var act = players.FindAll(q => q != null && q.gameObject.activeInHierarchy);
            var hp = act.Find(q => q.isHuman);
            Vector2 st = hp != null ? (Vector2)hp.transform.position : act.Count > 0 ? (Vector2)act[0].transform.position : Vector2.zero;
            _pods = StartPods.Place(act, st);
        }
        else StartPods.Clear();

        // Build the bots' route map during the countdown, a few ms per frame (no freeze on phones).
        var anyBot = SurvivalOn ? null : FindAnyObjectByType<AIPlayer>();
        if (anyBot != null)
        {
            var brb = anyBot.GetComponent<Rigidbody2D>();
            StartCoroutine(NavGraph.BuildAsync(Mathf.Min(anyBot.speed, 7f), Mathf.Abs(Physics2D.gravity.y) * (brb != null ? brb.gravityScale : 3.6f)));
        }

        // flyover only on the first round of a new map (not every round / rematch); skippable
        object mapKey = (object)(CustomMapRace.Current ?? LevelSession.LevelToPlay) ?? "classic";
        // SH1 show: every race trial of the full match opens with its trial card (N of 4, map, type, funnel), after the path too
        bool showCard = !OneRound && !BotSim.Active && !SurvivalOn && !ClimbFinal && !IsFinal;
        if (showCard) yield return StartCoroutine(RoundPath.Trial(round, players.Count, ToKeep(players.Count), NextMapName(), round <= 1 ? 2.1f : 1.7f));
        // task 48 (GAPS G8b): the flyover only opens the show (round 1); later rounds already get the trial card with the map
        if (round <= 1 && !BotSim.Active && !NetRoom.InRace && !ReferenceEquals(mapKey, _flownMap))
        {
            _flownMap = mapKey;
            // U23: round intro card (round + map + rule) right before the flyover; not after the U21 path overlay
            if (!showCard && !_pathShown && !SurvivalOn && !ClimbFinal)
                yield return StartCoroutine(RoundPath.Intro(round, players.Count, ToKeep(players.Count), NextMapName()));
            yield return StartCoroutine(Flyover());
        }
        else yield return new WaitForSeconds(round <= 1 ? 0.5f : 0.15f);
        _pathShown = false;

        BeginGateRun();   // M7: gather in the pen while GET READY 3-2-1 runs (a bit longer GET READY so the back of the pack arrives)
        UIManager.Instance?.ShowCountdown(LocalizationManager.Instance?.Get("hud.getready") ?? "GET READY!");
        yield return new WaitForSeconds(_gateRun && round <= 1 ? 1.5f : 0.8f);   // task 48: later rounds are 16/8/4 racers — no long gather
        if (_pods && round <= 1) yield return new WaitForSeconds(0.2f);
        if (NetRoom.InRace) yield return StartCoroutine(NetRoom.SyncGo());   // KRIS 00:31: every screen counts 3-2-1 from the host's GO

        for (int i = 3; i >= 1; i--)
        {
            UIManager.Instance?.ShowCountdown(i.ToString()); Sfx.Countdown("beep");
            yield return new WaitForSeconds(1f);
        }
        UIManager.Instance?.ShowCountdown("GO!"); Sfx.Countdown("go");
        if (_cutAt > 0f) { Debug.Log($"[Pace] cut->GO {Time.time - _cutAt:F1}s round={round}"); _cutAt = -1f; }
        PreStart = false; FeetLocked = false; if (_gateRun) SetPenPassThrough(false); _gateRun = false; _dropping.Clear();
        StartRace();                                   // move on GO, not 0.6 s after it
        if (_pods) BeginGateHold();                    // M22: jump down to the gate; it opens GATE_HOLD s later
        yield return new WaitForSeconds(0.6f);
        UIManager.Instance?.HideCountdown();
    }

    float _raceStart;
    bool _firstFinishCut;
    public bool FirstFinishCut => _firstFinishCut;
    float _cutAt = -1f;
    float _botXAt;
    // SH2 boulder trial: racers it caught stay in `players` (so this trial's quota ToKeep(n) doesn't move) but are out
    readonly List<RacePlayer> _caught = new List<RacePlayer>();
    public bool IsCaught(RacePlayer p) => p != null && _caught.Contains(p);
    /// the human got caught: the boulder hurries; at most 9 s more of this trial, then it is cut by progress
    public bool BoulderCatch(RacePlayer p)
    {
        // FIX1 (Kris 01:28): the boulder knocks you back to your checkpoint + a shove — never out. Out only by the quota.
        if (!racing || p == null || p.hasFinished || !players.Contains(p)) return false;
        p.KnockToCheckpoint();
        Debug.Log($"[Boulder] knocked {p.name} t={Time.time - _raceStart:F1} -> checkpoint");
        if (p.isHuman && !CamReview.On)
            UIManager.Instance?.ShowMessage(LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian
                ? "ВАЛУН СБИЛ! НА ЧЕКПОИНТ" : "BOULDER HIT! BACK TO CHECKPOINT", new Color(1f, 0.82f, 0.25f), true);
        return true;
    }
    readonly Dictionary<RacePlayer, float> _best = new Dictionary<RacePlayer, float>();
    static bool ProgAir => (Application.absoluteURL ?? "").Contains("progair=1");   // review aid: the old air-sampled progress
    float _hProg = float.MinValue, _hProgAt; int _hProgRound = -1;   // review2 #105: when the human last moved forward on the route
    int _racedCount;   // review2 #104: racers in the round that just ended, counted before the cut (IsFinal after the cut lied)
    /// Higher = further along. Route-aware via NavGraph (min seconds-to-finish reached so far, so a fall
    /// doesn't flicker the ranking); falls back to world X on maps without a graph.
    float Progress(RacePlayer p)
    {
        if (p == null) return float.MinValue;
        var g = NavGraph.Current;
        if (g == null) return p.transform.position.x;
        Vector2 feet = (Vector2)p.transform.position + Vector2.down * 0.5f;
        if (!_best.TryGetValue(p, out var b)) b = float.MaxValue;
        float r = ProgAir ? g.Remaining(feet) : g.RemainingOn(feet);   // task 83: airborne samples (Nearest over a fold) never set the best
        if (r < b) { b = r; _best[p] = b; }
        if (b == float.MaxValue) { float n = g.Remaining(feet); return n == float.MaxValue ? float.MinValue : -n; }   // nothing stood on yet: live estimate, not cached
        return -b;
    }
    /// S1 name tags «Top 3»: is this racer among the first three right now (finished first, then by route progress)
    readonly List<RacePlayer> _top3Tmp = new List<RacePlayer>();
    readonly HashSet<Transform> _top3 = new HashSet<Transform>();
    float _top3T = -1f;
    public bool IsTop3(Transform t)
    {
        if (Time.unscaledTime - _top3T > 0.3f)
        {
            _top3T = Time.unscaledTime; _top3.Clear(); _top3Tmp.Clear();
            foreach (var p in players) if (p != null && p.isActiveAndEnabled && !_caught.Contains(p)) _top3Tmp.Add(p);
            _top3Tmp.Sort((a, b) => a.hasFinished != b.hasFinished ? (a.hasFinished ? -1 : 1) : Progress(b).CompareTo(Progress(a)));
            for (int i = 0; i < _top3Tmp.Count && i < 3; i++) _top3.Add(_top3Tmp[i].transform);
        }
        return _top3.Contains(t);
    }
    /// D1 spectate: bots still running this round, leader first.
    public List<RacePlayer> SpectateCandidates()
    {
        var c = new List<RacePlayer>();
        foreach (var p in players) if (p != null && p.isActiveAndEnabled && !p.isHuman && !p.hasFinished && !_caught.Contains(p)) c.Add(p);
        c.Sort((a, b) => Progress(b).CompareTo(Progress(a)));
        return c;
    }
    float RoundTime()
    {
        float t = roundDuration;
        var lvl = CustomMapRace.Current ?? LevelSession.LevelToPlay;
        // Review 2026-12-19: hand maps showed ~20:00 on 1-minute courses (EstimateSeconds sums blocks in list
        // order). Use the measured par time when the map has one.
        if (lvl != null && lvl.parSeconds > 0f && !BotSim.Active)
            t = Mathf.Clamp(Mathf.Ceil(lvl.parSeconds * 2.2f / 5f) * 5f, 90f, 480f);
        else if (lvl != null)
            t = Mathf.Max(roundDuration, Mathf.Ceil((MapGen.EstimateSeconds(lvl) * 1.6f + 30f) / 15f) * 15f);
        if (lvl != null && lvl.blocks != null && lvl.blocks.Exists(b => b.Type == BlockType.Crown) && !BotSim.Active) t = TrialCrown.ROUND_TIME;   // CV2 trial E
        if (CaptureMode.ElimTest) t = 6f;
        return t;
    }

    /// review aid ?fintest=1: 3 s after GO the human is put just before the finish line (tests the after-finish flow)
    IEnumerator FinTestWarp()
    {
        yield return new WaitForSeconds(3f);
        var fl = FindFirstObjectByType<FinishLine>(); var h = players.Find(p => p != null && p.isHuman);
        if (fl == null || h == null || !racing) yield break;
        var c = fl.GetComponent<Collider2D>();
        Vector3 at = c != null ? new Vector3(c.bounds.min.x - 1.2f, c.bounds.min.y + 0.6f, 0f) : fl.transform.position - new Vector3(1.5f, 0f, 0f);
        if (h.TryGetComponent<Rigidbody2D>(out var rb)) { rb.position = at; rb.linearVelocity = new Vector2(6f, 0f); }
        h.transform.position = at;
        CameraFollow.Instance?.Snap();
        Debug.Log($"[FinTest] warp {at.x:F1},{at.y:F1}");
    }

    void StartRace()
    {
        racing = true; _raceStart = Time.time; RacerAttack.RaceStartT = Time.time; Debug.Log("[Race] GO");
        timer  = RoundTime(); if (Training) timer = 999f; _humanFinishT = -1f;
        _best.Clear(); _firstFinishCut = false; _caught.Clear();
        if (BoulderChase.WillRun(round)) BoulderChase.Begin(); else BoulderChase.Stop();   // SH2
        finished.Clear(); FinishFeed.Clear(); if (round <= 1) { RacerBody.Bonks = RacerBody.Bonked = 0; _resultGranted = false; ResetMatchMaps(); _outTitle = _outSub = ""; }
        foreach (var p in players) p.OnRaceStart();
        if (round <= 1 && !BotSim.Active && !Training && players.Exists(q => q != null && q.isHuman)) MatchLog.Begin(CharacterRunner.PlayerChoice, players.Count, OneRound);   // U3 (+ #148 one-round flag)
        if (round <= 1)
        {   // task 41: new-player assist for this show (decided before MatchLog counts this show)
            bool real = Mode == MatchMode.Elimination && !BotSim.Active && !Training && !CaptureMode.ElimTest && LevelSession.LevelToPlay == null && players.Exists(q => q != null && q.isHuman);
            _assist = real ? SkillRating.Assist : 0;
            Debug.Log(_assist > 0 ? $"[NewPlayer] assist on level {_assist} (shows {SkillRating.ShowsPlayed})" : "[NewPlayer] assist off");
        }
        _assistHoldOn = false; _assistAt = 0f;
        MatchLog.RoundStart();
        if (round <= 1 && (Application.absoluteURL ?? "").Contains("fintest=1")) StartCoroutine(FinTestWarp());
        if (SurvivalOn)
        {
            timer = CrownFinal ? 60f : KnockFinal ? 90f : SawFinal ? 90f : BeatFinal ? 80f : SURVIVAL_TIME;
            _survOut.Clear(); _sb.Clear(); _survHumanOut = false;
            foreach (var p in players) if (p != null && p.TryGetComponent<AIPlayer>(out var ai)) ai.canMove = false;   // driven by SurvivalBot
            bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
            if (CrownFinal)
                UIManager.Instance?.ShowMessage(ru ? "ДЕРЖИ КОРОНУ!\nРЫВОК В НОСИТЕЛЯ — КОРОНА ТВОЯ" : "HOLD THE CROWN!\nDASH INTO THE HOLDER TO TAKE IT", new Color(1f, 0.82f, 0.3f), true);
            else if (KnockFinal)
                UIManager.Instance?.ShowMessage(ru ? "СБРОСЬ ИХ!\nРЫВОК = УДАР · 3 ЖИЗНИ · ПОСЛЕДНИЙ ПОБЕЖДАЕТ" : "KNOCK THEM OFF!\nDASH = HIT · 3 LIVES · LAST ONE WINS", new Color(1f, 0.5f, 0.4f), true);
            else if (BeatFinal)
                UIManager.Instance?.ShowMessage(ru ? "ПОЛ ТАНЦУЕТ ПОД БИТ!\nМИГАЕТ — УХОДИ · ПОСЛЕДНИЙ НА ПОЛУ ПОБЕЖДАЕТ" : "THE FLOOR DANCES TO THE BEAT!\nBLINKING = MOVE · LAST ONE STANDING WINS", new Color(1f, 0.55f, 0.8f), true);
            else if (SawFinal)
                UIManager.Instance?.ShowMessage(ru ? "ПИЛЫ УСКОРЯЮТСЯ!\nУВЕРНИСЬ — ПОСЛЕДНИЙ ЖИВОЙ ПОБЕЖДАЕТ" : "THE SAWS SPEED UP!\nDODGE — LAST ONE STANDING WINS", new Color(1f, 0.45f, 0.4f), true);
            else
            UIManager.Instance?.ShowMessage(ru ? "ЛАВА ПОДНИМАЕТСЯ!\nПОСЛЕДНИЙ ВЫЖИВШИЙ ПОБЕЖДАЕТ" : "THE LAVA IS RISING!\nLAST ONE STANDING WINS", new Color(1f, 0.55f, 0.25f), true);
            if (PodiumTest) StartCoroutine(PodiumTestRoutine());
            Debug.Log($"[Survival] start, {players.Count} in the arena");
        }
        if (ClimbFinal)
        {
            bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
            if (ChainFinal) UIManager.Instance?.ShowMessage(ru ? "ВЫ СКОВАНЫ ЦЕПЬЮ!\nПЕРВЫЙ ДУЭТ У ВОРОТ — ПОБЕДА" : "CHAINED IN PAIRS!\nFIRST DUO TO THE GATE WINS", new Color(1f, 0.8f, 0.3f), true);
            else if (SetFinal != null) UIManager.Instance?.ShowMessage(ru ? "ФИНАЛ!\nПЕРВЫЙ НА ФИНИШЕ ПОБЕЖДАЕТ" : "FINAL!\nFIRST TO THE FINISH WINS", new Color(1f, 0.78f, 0.35f), true);
            else
            UIManager.Instance?.ShowMessage(ru ? "ВВЕРХ!\nПЕРВЫЙ НА ВЕРШИНЕ ПОБЕЖДАЕТ" : "CLIMB!\nFIRST TO THE TOP WINS", new Color(1f, 0.78f, 0.35f), true);
            Debug.Log($"[Climb] start, {players.Count} racers");
            if ((Application.absoluteURL ?? "").Contains("finishtest=1")) StartCoroutine(FinishTest());
        }
        if (!IsFinal && (Application.absoluteURL ?? "").Contains("finishtest=1")) StartCoroutine(FinishTest());
        if (round <= 1 && (Application.absoluteURL ?? "").Contains("warp=")) StartCoroutine(WarpTest());
    }

    /// Review aid ?warp=X,Y: 2 s after GO the human is dropped at world X,Y (look at a map section / contraption).
    IEnumerator WarpTest()
    {
        yield return new WaitForSeconds(2f);
        var url = Application.absoluteURL ?? ""; int i = url.IndexOf("warp=") + 5, j = url.IndexOf('&', i);
        var parts = (j < 0 ? url.Substring(i) : url.Substring(i, j - i)).Split(',');
        if (parts.Length < 2 || !float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
            || !float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y)) yield break;
        var h = players.Find(p => p != null && p.isHuman);
        if (h == null) yield break;
        if (h.TryGetComponent<Rigidbody2D>(out var rb)) { rb.position = new Vector2(x, y); rb.linearVelocity = Vector2.zero; }
        h.transform.position = new Vector3(x, y, 0f);
        Debug.Log($"[WarpTest] human -> {x:F1},{y:F1}");
        yield return new WaitForSeconds(1.5f);
        Debug.Log($"[WarpTest] human now {h.transform.position.x:F1},{h.transform.position.y:F1} map={(CustomMapRace.Current != null ? CustomMapRace.Current.name : "-")} blinks={BlinkPlatform.All.Count}");
    }

    /// Review aid ?finishtest=1: 3 s after GO the human is dropped onto the finish line (tests D1 spectating).
    IEnumerator FinishTest()
    {
        yield return new WaitForSeconds(3f);
        var h = players.Find(p => p != null && p.isHuman);
        var fin = FindAnyObjectByType<FinishLine>();
        if (!racing || h == null || fin == null || h.hasFinished) yield break;
        var fc = fin.GetComponent<Collider2D>();
        Vector2 at = fc != null ? new Vector2(fc.bounds.center.x, fc.bounds.min.y + 0.8f) : (Vector2)fin.transform.position;
        if (h.TryGetComponent<Rigidbody2D>(out var rb)) { rb.position = at; rb.linearVelocity = Vector2.zero; }
        h.transform.position = at;
        Debug.Log($"[FinishTest] human -> finish x={at.x:F1}");
    }

    // ── tasks 41: new-player assist ────────────────────────────────────────
    int _assist;              // 2 = first show, 1 = shows 2–3, 0 = off (SkillRating.Assist at round 1)
    bool _assistHoldOn; float _assistAt;
    bool AssistRound => _assist >= 2 ? round == 1 : _assist == 1 && round <= 2;

    /// While only the last qualifying slot is left, bots close to the finish dawdle (stop, look around, hop) until the
    /// human finishes — level 2 always, level 1 only while the human is itself near the finish.
    void TickAssist(RacePlayer human)
    {
        if (Time.time < _assistAt) return;
        _assistAt = Time.time + 0.2f;
        var g = NavGraph.Current;
        bool on = AssistRound && !IsFinal && g != null && human != null && !human.hasFinished && !_caught.Contains(human)
                  && finished.Count >= ToKeep(players.Count) - 1;
        float hr = on ? g.Remaining((Vector2)human.transform.position + Vector2.down * 0.5f) : 0f;
        if (on && _assist == 1 && hr > 6f) on = false;
        if (on != _assistHoldOn) Debug.Log($"[NewPlayer] hold {(on ? "on" : "off")} fin={finished.Count} human rem={hr:F1}s");
        _assistHoldOn = on;
        foreach (var p in players)
        {
            if (p == null || p.isHuman || p.hasFinished || !p.TryGetComponent<AIPlayer>(out var ai)) continue;
            ai.AssistHold = on && g.Remaining((Vector2)p.transform.position + Vector2.down * 0.5f) < 2.6f;
        }
    }

    void AssistHoldAll(bool v)
    {
        _assistHoldOn = v;
        foreach (var p in players) if (p != null && p.TryGetComponent<AIPlayer>(out var ai)) ai.AssistHold = v;
    }

    void Update()
    {
        if (racing && BotLog && Time.time >= _botXAt)
        {   // review aid: where the field is every 10 s (U72 bottlenecks)
            _botXAt = Time.time + 10f; var xs = new List<string>();
            foreach (var p in players) if (p != null && !p.hasFinished) xs.Add($"{p.transform.position.x:F0}/{p.transform.position.y:F0}");
            Debug.Log($"[BotX] t={Time.time - _raceStart:F0} fin={finished.Count} " + string.Join(" ", xs));
        }
        // ?hubtest=1 review aid: keys 1/2/3 drop the human next to secret 1/2/3
        if (_hubOn && HubTest && Keyboard.current != null)
            for (int i = 0; i < _secretPos.Count && i < 3; i++)
                if (Keyboard.current[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame)
                {
                    var h = players.Find(q => q != null && q.isHuman);
                    if (h == null || !h.TryGetComponent<Rigidbody2D>(out var hrb)) break;
                    Vector2 at = (Vector2)_secretPos[i] + new Vector2(-0.9f, 0.2f);
                    hrb.position = at; hrb.linearVelocity = Vector2.zero; h.transform.position = at;
                    Debug.Log($"[Hub] hubtest teleport -> secret {i + 1}");
                }
        if (!racing) return;

        timer -= Time.deltaTime;
        UIManager.Instance?.UpdateTimer(timer);
        if (SurvivalOn)
        {
            UIManager.Instance?.UpdatePlayerCount(players.Count);
            TickSurvivalStand();
            if (timer <= 0) SurvivalTimeout();
            return;
        }

        // Position tracker
        RacePlayer human = players.Find(p => p.isHuman);
        if (human != null && !_caught.Contains(human))
        {
            int pos = 1;
            float hp = Progress(human);
            if (_hProgRound != round) { _hProgRound = round; _hProg = hp; _hProgAt = Time.time; }
            if (hp > _hProg + 0.3f) { _hProg = hp; _hProgAt = Time.time; }
            bool hasCp = human.cpSeen.Count > 0, cpMap = Checkpoint.All.Count > 0;
            if (human.hasFinished) pos = finished.IndexOf(human) + 1;   // finished → your real finishing place
            else if (TrialCrown.Active) pos = TrialCrown.Rank(human, players);
            else
            foreach (var p in players)
                if (_caught.Contains(p)) continue;
                else if (!p.isHuman && p.hasFinished && !human.hasFinished) pos++;
                else if (p.isHuman || p.hasFinished) continue;
                // review2 #105: a racer who has not reached checkpoint 1 is never ranked above one who has (and vice versa)
                else if (cpMap && (p.cpSeen.Count > 0) != hasCp) { if (!hasCp) pos++; }
                else if (Progress(p) > hp) pos++;
            if (OutMe && CaptureMode.ElimTest) pos = players.Count - 2;
            // ✓ only while you actually move on: no forward progress for 5 s (races) = no green tick, amber place
            bool stalled = !human.hasFinished && !TrialCrown.Active && Time.time - _hProgAt > 5f && Time.time - _raceStart > 5f;
            UIManager.Instance?.UpdatePosition(pos, players.Count, ToKeep(players.Count), stalled);
        }
        if (_assist > 0) TickAssist(human);

        if (timer <= 0) StartCoroutine(EndRound());
    }

    public void PlayerFinished(RacePlayer player)
    {
        if (!racing || player == null || player.hasFinished || _caught.Contains(player)) return;
        if (TrialCrown.Active) return;   // CV2 trial E: a crown round has no finish — the timer ends it
        if (ChainFinal)
        {   // T8: the duo goes through the gate together — the human's bot partner reaching it wins for the human
            var mate = ChainDuo.Mate(player);
            if (mate != null && mate.isHuman && !player.isHuman && !mate.hasFinished && !_caught.Contains(mate)) player = mate;
        }
        player.hasFinished = true;
        finished.Add(player); Debug.Log($"[Finish] {player.name} t={Time.time - _raceStart:F1}");
        NetRoom.OnFinished(player);   // KRIS 00:31: host tells every screen; a guest tells the host about its own finish
        FinishFeed.OnFinish(player, finished.Count);   // C3 feed + C4 "+10" popup

        if (player.isHuman) { Sfx.Play("finish"); _humanFinishT = Time.time - _raceStart; }
        if (player.isHuman) GameStats.OnFinish(finished.Count, Time.time - _raceStart);
        if (player.isHuman && !Training && !BotSim.Active) Achievements.OnRoundFinish(finished.Count);   // U7
        if (player.isHuman)
            UIManager.Instance?.ShowMessage(
                string.Format(
                    LocalizationManager.Instance?.Get("msg.finished.fmt") ?? "You finished #{0}!",
                    finished.Count),
                Color.yellow, true);

        int toAdvance = ToKeep(players.Count);
        // first finisher → the rest have at most 25 s (no more waiting minutes for a stuck bot)
        if (!_firstFinishCut && !BotSim.Active && !Training)
        {
            _firstFinishCut = true;
            // T60: long maps (the 100-s flagship) spread the field wider → the rest get 40 % of par, at least 25 s
            var cutLvl = CustomMapRace.Current ?? LevelSession.LevelToPlay;
            float cut = Mathf.Round(Mathf.Max(25f, cutLvl != null && cutLvl.parSeconds > 0f ? cutLvl.parSeconds * 0.4f : 25f) / 5f) * 5f;
            if (timer > cut) timer = cut;
            var hum = players.Find(p => p.isHuman);
            if (hum != null && !hum.hasFinished && finished.Count < toAdvance)   // (T8: not when this finish already ends the round)
                UIManager.Instance?.ShowMessage((LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian) ? $"ОСТАЛОСЬ {cut:0} СЕК!" : $"{cut:0} SECONDS LEFT!", new Color(1f, 0.35f, 0.35f), true);
        }
        UIManager.Instance?.ShowQualified(finished.Count, toAdvance, IsFinal);
        if (finished.Count >= toAdvance)
            StartCoroutine(EndRound());
        else if (player.isHuman && !IsFinal && !BotSim.Active)
            StartCoroutine(SpectateSoon(player));
    }

    /// D1: after the finish toast, watch the racers still running ("YOU QUALIFIED!" + < name >).
    IEnumerator SpectateSoon(RacePlayer human)
    {
        yield return new WaitForSeconds(1.2f);
        if (!racing || human == null || !human.hasFinished || SpectateCandidates().Count == 0) yield break;
        SpectateHud.Begin(human);
    }

    string _outTitle = "", _outSub = "";

    IEnumerator EndRound()
    {
        if (!racing) yield break;
        racing = false; _cutAt = Time.time;
        BoulderChase.Halt();
        if (ChainFinal) ChainDuo.Unchain();
        SpectateHud.End();
        // review-8 nit 1: the round is over → no stale "13th / 16" / "0 / 8 QUALIFIED" through the ghost phase + banner
        UIManager.Instance?.SetRaceChips(false);

        yield return new WaitForSeconds(0.7f);   // task 48: was 1 s

        // Rank everyone: finishers in finish order, then non-finishers by how far they got
        // (on a timeout the leader used to be eliminated too — and if nobody finished, EVERYONE was).
        var ranking = new List<RacePlayer>(finished);
        var runners = new List<RacePlayer>();
        foreach (var p in players) if (!p.hasFinished && !_caught.Contains(p)) runners.Add(p);
        bool cpMapEnd = Checkpoint.All.Count > 0;   // review2 #105: the same «checkpoint 1 first» rule as the place badge
        runners.Sort((a, b) => { if (cpMapEnd && (a.cpSeen.Count > 0) != (b.cpSeen.Count > 0)) return a.cpSeen.Count > 0 ? -1 : 1; return Progress(b).CompareTo(Progress(a)); });
        // CV2 trial E: crown round → by crown seconds (the one who got further wins a tie)
        if (TrialCrown.Active) runners.Sort((a, b) => { int c = TrialCrown.Score(b).CompareTo(TrialCrown.Score(a)); return c != 0 ? c : Progress(b).CompareTo(Progress(a)); });
        if (TrialCrown.Active) { string top = ""; for (int k = 0; k < runners.Count && k < 6; k++) top += $" {runners[k].name}={TrialCrown.Score(runners[k]):F1}"; Debug.Log($"[Crown] end:{top}"); }
        ranking.AddRange(runners);
        if (ChainFinal && ranking.Count > 1) { var cm = ChainDuo.Mate(ranking[0]); if (cm != null && ranking.Remove(cm)) ranking.Insert(1, cm); }   // T8: the winning duo = places 1 and 2
        for (int ci = _caught.Count - 1; ci >= 0; ci--) if (_caught[ci] != null && players.Contains(_caught[ci])) ranking.Add(_caught[ci]);   // SH2: caught last first
        if (OutMe && CaptureMode.ElimTest) { int h = ranking.FindIndex(q => q != null && q.isHuman); if (h >= 0) { var hp = ranking[h]; ranking.RemoveAt(h); ranking.Insert(Mathf.Min(ranking.Count, ToKeep(players.Count) + 1), hp); } }

        AssistHoldAll(false);
        bool assistSaved = false;
        if (_assist >= 2 && round == 1 && !OneRound)
        {   // task 41: the very first show always clears round 1 (a stuck newcomer goes through in the last slot)
            int keep = ToKeep(players.Count), hi = ranking.FindIndex(q => q != null && q.isHuman);
            if (hi >= keep && keep > 0) { var hp = ranking[hi]; ranking.RemoveAt(hi); ranking.Insert(keep - 1, hp); assistSaved = true; Debug.Log($"[NewPlayer] saved: {hi + 1} -> {keep}"); }
        }
        { int hi = ranking.FindIndex(q => q != null && q.isHuman); if (hi >= 0) MatchLog.Round(round, CustomMapRace.Current != null ? CustomMapRace.Current.name : "", hi + 1, ranking.Count, assistSaved); }   // U3 (review2 #104: an assisted pass is shown as «rookie pass», not a fake place)
        if (OneRound) { yield return StartCoroutine(OneRoundEnd(ranking)); yield break; }   // D3b
        int toKeep = ToKeep(players.Count);
        Debug.Log($"[Round] {round}: {players.Count} raced, {Mathf.Min(toKeep, players.Count)} qualify");
        List<RacePlayer> didntFinish = new List<RacePlayer>();
        for (int i = toKeep; i < ranking.Count; i++) didntFinish.Add(ranking[i]);
        // U30 near miss: how many places / seconds the human was short of the cut (seconds from the route graph)
        _nearPlaces = 0; _nearSec = -1f;
        {
            int hi = ranking.FindIndex(q => q != null && q.isHuman);
            if (hi >= toKeep && toKeep > 0 && toKeep <= ranking.Count)
            {
                _nearPlaces = hi - toKeep + 1;
                var last = ranking[toKeep - 1];
                if (NavGraph.Current != null)
                {
                    float hRem = -Progress(ranking[hi]);
                    float lRem = last.hasFinished ? 0f : -Progress(last);
                    float gap = hRem - lRem;
                    if (gap > 0.05f && gap < 60f && !float.IsInfinity(gap)) _nearSec = gap;
                }
            }
        }

        _racedCount = players.Count;
        var newlyOut = new List<RacePlayer>();
        foreach (var p in didntFinish)
        {
            players.Remove(p);
            if (_caught.Contains(p)) continue;   // SH2: already out (ghost) — fed one by one
            p.Eliminate(); newlyOut.Add(p);
        }
        _caught.Clear();
        ElimFeed.Batch(newlyOut, players.Count);   // SH1 kill feed

        UIManager.Instance?.UpdatePlayerCount(players.Count);

        // ── Game over ────────────────────────────────────────────────────────
        // Ends as soon as the HUMAN is out too — before, an eliminated player had to sit and
        // watch the bots race every remaining round to the end.
        bool humanOut = didntFinish.Exists(p => p.isHuman);
        // D2: the eliminated human watched the rest of the match → match over now: show their stored result + the winner
        if (SpectateHud.Out && players.Count <= 1)
        {
            bool ruW = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
            string win = players.Count == 1 && players[0] != null ? PlayerNameTag.NameOf(players[0].transform) : "";
            SpectateHud.End(true);
            yield return new WaitForSeconds(1.5f);
            yield return StartCoroutine(PodiumHud.Run(ranking));   // E2
            UIManager.Instance?.ShowEndScreen(_outTitle, _outSub + (win.Length > 0 ? (ruW ? $"\nПобедитель: {win}" : $"\nWinner: {win}") : ""),
                                             new Color(0.96f, 0.92f, 0.79f));
            yield break;
        }
        if (players.Count <= 1 || humanOut)
        {
            bool playerWon = !humanOut && players.Count == 1 && players[0].isHuman;
            int  place     = playerWon ? 1 : Mathf.Max(2, ranking.FindIndex(p => p.isHuman) + 1);
            MatchResult(playerWon, place, out string title, out string sub, out Color col);

            yield return new WaitForSeconds(humanOut ? 2.6f : 1.5f);   // A5: let the player watch their own ghost float off
            // D2: out but the match goes on → «ТЫ ВЫБЫЛ!» + watch the others (< name >) + big ДОМОЙ; bots race the remaining rounds
            var hOut = didntFinish.Find(p => p.isHuman);
            if (humanOut && players.Count > 1 && !BotSim.Active && hOut != null)
            {
                _outTitle = title; _outSub = sub;
                UIManager.Instance?.HideMessage();
                SpectateHud.BeginOut(hOut, sub);
                if (SpectateHud.Out) goto NextRound;
            }
            if (players.Count <= 1 && !BotSim.Active) yield return StartCoroutine(PodiumHud.Run(ranking));   // E2: match over → podium
            UIManager.Instance?.ShowEndScreen(title, sub, col);
            yield break;
        }
        NextRound:

        // ── Next round ───────────────────────────────────────────────────────
        round++;
        _racedCount = 0;
        // U21: «Путь к победе» overlay for a human still in the match (spectators / bot sim keep the plain message)
        if (!SpectateHud.Out && !BotSim.Active && MatchLog.Current != null && players.Exists(p => p != null && p.isHuman))
        {
            int hi = ranking.FindIndex(q => q != null && q.isHuman);
            int n = players.Count;
            string nextMap = n <= 4 ? "" : NextMapName();
            yield return StartCoroutine(RoundPath.Path(MatchLog.Current, round, n, ToKeep(n), nextMap, hi + 1, ranking.Count, 1.8f));   // task 48: 3 → 1.8 s
            _pathShown = true;
            players.RemoveAll(p => p == null);
            StartCoroutine(Countdown());
            yield break;
        }
        {
            bool ru2 = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
            int n = players.Count;
            string q = ru2 ? $"{n} ПРОШЛИ ДАЛЬШЕ!" : $"{n} QUALIFIED!";
            if (n <= 4) q += ru2 ? "\nФИНАЛ!" : "\nFINAL!";
            UIManager.Instance?.ShowMessage(q, new Color(1f, 0.84f, 0.30f), true);
        }
        yield return new WaitForSeconds(1.5f);
        UIManager.Instance?.HideMessage();

        // keep the survivors list as ranked above: rebuilding it with FindObjectsByType raced against the eliminated
        // racers' 2 s fade-out → eliminated bots could come back for the next round with a wrong player count
        players.RemoveAll(p => p == null);

        StartCoroutine(Countdown());
    }

    /// D3b: end of a one-round mode. Quick race: place of 8 + podium + coins (place only, no round bonus).
    /// Training: no score — the run time (or "time's up") and the way back.
    IEnumerator OneRoundEnd(List<RacePlayer> ranking)
    {
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        int hi = ranking.FindIndex(q => q != null && q.isHuman);
        int place = hi + 1, field = ranking.Count;
        string map = CustomMapRace.Current != null ? CustomMapRace.Current.name : "";
        yield return new WaitForSeconds(1.2f);
        if (Training)
        {
            bool done = _humanFinishT > 0f;
            if (done) Achievements.OnTraining(_humanFinishT);   // U7
            string t = done ? (_humanFinishT.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)) : "";
            if (ru) t = t.Replace('.', ',');
            UIManager.Instance?.ShowEndScreen(ru ? "ТРЕНИРОВКА" : "TRAINING",
                done ? (ru ? $"Трасса пройдена за {t} с\nБез очков и монет — просто практика" : $"Course cleared in {t} s\nNo score, no coins — just practice")
                     : (ru ? "Время вышло — попробуй ещё" : "Time's up — try again"),
                new Color(0.96f, 0.92f, 0.79f));
            yield break;
        }
        bool won = place == 1;
        if (!_resultGranted)
        {
            _resultGranted = true;
            GameStats.OnGameOver(won, CharacterRunner.PlayerChoice); GameStats.OnPlace(place);
        }
        string title = won ? (LocalizationManager.Instance?.Get("msg.youwin") ?? "YOU WIN!") : (ru ? $"МЕСТО #{place}" : $"PLACE #{place}");
        string sub = FieldOverride > 0 ? (ru ? $"Забег на {FieldOverride}  ·  {place} из {field}" : $"{FieldOverride}-racer race  ·  {place} of {field}")
                                       : (ru ? $"Быстрый забег  ·  {place} из {field}" : $"Quick race  ·  {place} of {field}");
        if (LevelSession.LevelToPlay == null && place > 0) { string rw = CoinHud.Grant(place, 0, won); if (rw.Length > 0) sub += "\n" + rw; }
        MatchLog.End(won, place, 1, false, map);
        yield return StartCoroutine(PodiumHud.Run(ranking));
        UIManager.Instance?.ShowEndScreen(title, sub, won ? new Color(1f, 0.84f, 0.30f) : new Color(0.96f, 0.92f, 0.79f));
    }

    int _nearPlaces; float _nearSec = -1f;
    static readonly string[] HINTS_RU = { "Совет: рывок + прыжок перелетает ямы", "Совет: рывок, а сразу за ним прыжок — суперпрыжок",
        "Совет: от стены можно прыгнуть ещё раз", "Совет: рискованный маршрут с монетами быстрее", "Совет: в воздухе только один рывок — заряд вернётся на земле" };
    static readonly string[] HINTS_EN = { "Tip: dash + jump clears gaps", "Tip: dash, then jump right after = super jump",
        "Tip: jump again off a wall", "Tip: the risky route with coins is faster", "Tip: one dash per jump - it refills when you land" };
    static string NearHint(bool ru)
    {
        int i = PlayerPrefs.GetInt("u30_hint", 0);
        PlayerPrefs.SetInt("u30_hint", i + 1);
        var a = ru ? HINTS_RU : HINTS_EN;
        return a[i % a.Length];
    }

    /// Title / subtitle / colour of the final result card + stats and coin reward (shared by races and the survival final).
    bool _resultGranted;   // review-2 R7: one result (stats + coins) per match, even if the out human reaches the final's end
    void MatchResult(bool playerWon, int place, out string title, out string sub, out Color col)
    {
        bool first = !_resultGranted; _resultGranted = true;
        if (first) { GameStats.OnGameOver(playerWon, CharacterRunner.PlayerChoice); GameStats.OnPlace(place); }
        var  loc = LocalizationManager.Instance;
        bool ru  = loc != null && loc.Current == LocalizationManager.Lang.Russian;
        title = playerWon ? (loc?.Get("msg.youwin") ?? "YOU WIN!") : (ru ? "ВЫБЫЛ" : "ELIMINATED");
        sub   = playerWon ? (loc?.Get("msg.wintext") ?? "You beat everyone!")
                          : (SurvivalOn || ClimbFinal ? (ru ? $"Финал  ·  место #{place}  ·  попробуй ещё!" : $"Final  ·  place #{place}  ·  try again!")
                                        : (ru ? $"Испытание {round}  ·  место #{place}  ·  попробуй ещё!" : $"Trial {round}  ·  place #{place}  ·  try again!"));
        if (!playerWon && _nearPlaces > 0 && !(SurvivalOn || ClimbFinal))   // U30
        {
            int n = _nearPlaces;
            string w = ru ? (n % 10 == 1 && n % 100 != 11 ? "места" : "мест") : (n == 1 ? "place" : "places");
            string sec = _nearSec > 0f ? (ru ? $"  ·  {_nearSec.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',')} с"
                                               : $"  ·  {_nearSec.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} s") : "";
            sub += ru ? $"\nНе хватило {n} {w}{sec}" : $"\nShort by {n} {w}{sec}";
            sub += "\n<color=#FF9FC0>" + NearHint(ru) + "</color>";
            _nearPlaces = 0;
        }
        if (RacerBody.Bonks + RacerBody.Bonked > 0) sub += ru ? $"\nТолчки: {RacerBody.Bonks} · тебя толкнули: {RacerBody.Bonked}" : $"\nBONKS {RacerBody.Bonks} · BONKED {RacerBody.Bonked}";
        if (first && LevelSession.LevelToPlay == null && !BotSim.Active)
        {
            string reward = CoinHud.Grant(place, playerWon ? round : round - 1, playerWon);
            if (reward.Length > 0) sub += "\n" + reward;
        }
        if (first && !BotSim.Active)   // U3 match history
            MatchLog.End(playerWon, place, round, SurvivalOn || ClimbFinal || (round > 1 && (_racedCount > 0 ? _racedCount : players.Count) <= 4),   // review2 #104: cut in round 3 ≠ «reached the final»
                SurvivalOn ? (CrownFinal ? "Crown Temple" : KnockFinal ? "Knock-Off Temple" : SawFinal ? "Pilorama" : BeatFinal ? "Beat Floor" : "Lava Crater") : SetFinal != null ? SetFinal.name : ChainFinal ? "Chain Tower" : ClimbFinal ? "Sakura Spire" : (CustomMapRace.Current != null ? CustomMapRace.Current.name : ""));
        col = playerWon ? new Color(1f, 0.84f, 0.30f) : new Color(0.96f, 0.92f, 0.79f);
    }

    // ── E3: survival final ───────────────────────────────────────────────────
    /// True while the 4-player final runs in the survival arena: deaths knock racers out, last one standing wins.
    public static bool SurvivalOn;
    const float SURVIVAL_TIME = 75f;
    static bool FinalTest => TestLaunch.Has("finaltest=1");
    static bool BotLog => (Application.absoluteURL ?? "").Contains("botlog=1");
    static bool R2Test => (Application.absoluteURL ?? "").Contains("r2test=1");
    static LevelData _r2Level;
    LevelData _r2RaceMap;      // the player's own (round-1) map while a rotated round map is in the scene
    bool _r2On;                // a rotated round map (R2/R3) is in the scene
    readonly Dictionary<int, LevelData> _matchMaps = new Dictionary<int, LevelData>();   // M6: round → map, this match
    readonly List<LevelData> _matchUsed = new List<LevelData>();

    static LevelData Round2Level()
    {
        if (_r2Level != null) return _r2Level;
        var ta = Resources.Load<TextAsset>("Levels/round2_tower");
        if (ta == null) { Debug.LogWarning("[Round2] Levels/round2_tower missing"); return null; }
        _r2Level = JsonUtility.FromJson<LevelData>(ta.text);
        return _r2Level;
    }

    /// M6 map pools by round size. R2 (16) = vertical maps, R3 (8) = race maps; new hand maps (M16–M18) join here.
    static List<LevelData> RoundPool(int r)
    {
        var pool = new List<LevelData>();
        if (r == 2) { var t = Round2Level(); if (t != null) pool.Add(t); }
        foreach (var m in DefaultLevels.Parkour())
            if (m.level != null && !(r >= 2 && m.level.name == R1MapName)) pool.Add(m.level);   // R2 falls back to these too; the wide R1 map stays in round 1
        if (pool.Count == 0) foreach (var m in DefaultLevels.Parkour()) if (m.level != null) pool.Add(m.level);
        return pool;
    }

    /// M16: the wide round-1 map (32 → 16), built for the full pack — not reused for the smaller rounds.
    public const string R1MapName = "Hanami Festival";
    /// M16c (Kris 09:53): every round on its OWN map — R1 Hanami, R2 Lantern Tower, R3 Oni Castle, then the super round.
    public const string R3MapName = "Oni Castle";

    static string MapKey(LevelData l) => l == null ? "classic" : l.name;

    /// M6: this match's map for round r (picked once, never a map already raced in this match).
    LevelData MatchMap(int r)
    {
        if (_matchMaps.TryGetValue(r, out var have)) return have;
        if (DefaultLevels.SetShow && r >= 2 && r <= 3 && DefaultLevels.SetTrial(r) != null)
        {
            var st = DefaultLevels.SetTrial(r); _matchMaps[r] = st; _matchUsed.Add(st);
            Debug.Log($"[Rotation] set show: round {r} -> trial {DefaultLevels.SetId(r)} {st.name}");
            return st;
        }
        if (_matchUsed.Count == 0) _matchUsed.Add(_r2On ? _r2RaceMap : CustomMapRace.Current);   // round 1 = the player's map
        var pool = RoundPool(r);
        var fresh = pool.FindAll(l => !_matchUsed.Exists(u => MapKey(u) == MapKey(l)));
        LevelData pick = null;
        if (fresh.Count > 0)
            pick = r == 2 && ReferenceEquals(fresh[0], Round2Level()) ? fresh[0]   // the vertical map heads the R2 pool
                 : r == 3 && fresh.Exists(l => l.name == R3MapName) ? fresh.Find(l => l.name == R3MapName)   // M16c: R3 = Oni Castle (start zone, 3 tiers)
                 : fresh[Random.Range(0, fresh.Count)];
        else if (pool.Count > 0) pick = pool[Random.Range(0, pool.Count)];
        _matchMaps[r] = pick; if (pick != null) _matchUsed.Add(pick);
        Debug.Log($"[Rotation] round {r} -> {(pick != null ? pick.name : "none")} (pool {pool.Count}, fresh {fresh.Count}, used {_matchUsed.Count})");
        return pick;
    }

    void ResetMatchMaps() { _matchMaps.Clear(); _matchUsed.Clear(); }

    bool _pathShown;   // U21 overlay just ran → no U23 intro card on top of it
    /// U21/U23: name of the map the coming round is raced on (same rule as Countdown's rotation).
    string NextMapName()
    {
        LevelData l = null;
        if (round >= 2 && !_arenaOn && LevelSession.LevelToPlay == null) l = MatchMap(round);
        if (l == null) l = CustomMapRace.Current ?? LevelSession.LevelToPlay;
        return l != null ? l.name : "";
    }

    void EnterRoundMap(LevelData lvl)
    {
        if (lvl == null) return;
        if (!_r2On) _r2RaceMap = CustomMapRace.Current;
        CustomMapRace.Apply(lvl);
        _r2On = true;
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        if (!DefaultLevels.SetShow && (ClimbFinal || OneRound || SetFinal != null))   // task 48 + set show: the trial card / final banner already name the map (the toast overlapped the card)
        UIManager.Instance?.ShowMessage(SetFinal != null ? (ru ? $"Финал · «{RoundPath.MapTitle(lvl.name)}»" : $"Final · {lvl.name}")
            : ChainFinal ? (ru ? "Финал · «Башня цепи»" : "Final · Chain Tower")
            : ClimbFinal ? (ru ? "Финал · «Сакура-шпиль»" : "Final · Sakura Spire")
            : (ru ? $"Испытание {round} · карта «{lvl.name}»" : $"Trial {round} · {lvl.name}"), new Color(1f, 0.86f, 0.45f), false);
        Debug.Log($"[Round2] map in: {lvl.name}, round {round}, {players.Count} racers, home map={(_r2RaceMap != null ? _r2RaceMap.name : "classic")}");
    }

    void LeaveRound2()
    {
        if (!_r2On) return;
        _r2On = false;
        CustomMapRace.Apply(_r2RaceMap);
        _r2RaceMap = null;
        Debug.Log("[Round2] map out");
    }
    static bool PodiumTest => (Application.absoluteURL ?? "").Contains("podiumtest=1");
    static LevelData _arenaLevel;
    LevelData _arenaRaceMap;
    bool _arenaOn, _survHumanOut, _survEnding;
    readonly List<RacePlayer> _survOut = new List<RacePlayer>();
    readonly Dictionary<RacePlayer, Vector4> _sb = new Dictionary<RacePlayer, Vector4>();   // target index, retarget at, jump ready at, skill
    readonly List<BoxCollider2D> _arenaSolids = new List<BoxCollider2D>();
    readonly List<Collider2D> _arenaHazards = new List<Collider2D>();
    readonly Dictionary<RacePlayer, Vector2> _sbx = new Dictionary<RacePlayer, Vector2>();   // last x, since (blocked check)
    readonly Dictionary<RacePlayer, Vector2> _hop = new Dictionary<RacePlayer, Vector2>();   // hazard hop: vx, min until
    readonly Dictionary<RacePlayer, Vector3> _sbf = new Dictionary<RacePlayer, Vector3>();   // missed-jump memory

    static LevelData _sawLevel;
    /// M19: true while the final is the saw-dodge super round («Пилорама», Levels/final_saws) instead of the lava crater.
    public static bool SawFinal;
    /// T7: true while the final is «Пол по бите» (Levels/final_beat + BeatFloor tiles)
    public static bool BeatFinal;
    /// T9: «Сбрось!» (mode 5) / «Корона» (mode 6) on the floating temple (Levels/final_knock + KnockOff)
    public static bool KnockFinal, CrownFinal;
    static LevelData _knockLevel;
    static LevelData KnockLevel()
    {
        if (_knockLevel != null) return _knockLevel;
        var ta = Resources.Load<TextAsset>("Levels/final_knock");
        if (ta == null) { Debug.LogWarning("[Knock] Levels/final_knock missing"); return null; }
        return _knockLevel = JsonUtility.FromJson<LevelData>(ta.text);
    }
    static LevelData _beatLevel;
    static LevelData ArenaLevel(bool saw = false, bool beat = false)
    {
        if (beat)
        {
            if (_beatLevel != null) return _beatLevel;
            var bt = Resources.Load<TextAsset>("Levels/final_beat");
            if (bt == null) { Debug.LogWarning("[BeatFinal] Levels/final_beat missing"); return ArenaLevel(false); }
            return _beatLevel = JsonUtility.FromJson<LevelData>(bt.text);
        }
        if (saw)
        {
            if (_sawLevel != null) return _sawLevel;
            var st = Resources.Load<TextAsset>("Levels/final_saws");
            if (st == null) { Debug.LogWarning("[SawFinal] Levels/final_saws missing"); return ArenaLevel(false); }
            return _sawLevel = JsonUtility.FromJson<LevelData>(st.text);
        }
        if (_arenaLevel != null) return _arenaLevel;
        var ta = Resources.Load<TextAsset>("Levels/final_arena");
        if (ta == null) { Debug.LogWarning("[Survival] Levels/final_arena missing"); return null; }
        _arenaLevel = JsonUtility.FromJson<LevelData>(ta.text);
        return _arenaLevel;
    }
    /// Super-mode pick: 0 lava crater, 1 saw dodge (M19), 2 first to the top (M20). ?final=lava|saw|climb review aid,
    /// else one of the three at random, never the same as last match (M21; SuperSplash shows the pick).
    static readonly int[] SHOW_FINALS = { 0, 1, 2, 3, 5, 4 };
    static int PickFinalMode()
    {
        var url = TestLaunch.Url;
        if (url.Contains("final=saw")) return 1;
        if (url.Contains("final=lava")) return 0;
        if (url.Contains("final=climb")) return 2;
        if (url.Contains("final=beat")) return 3;
        if (url.Contains("final=chain")) return 4;
        if (url.Contains("final=knock")) return 5;
        if (url.Contains("final=crown")) return 6;
        // KRIS 12-30 01:44 / ORCH 02:1x: the SHOW's final walks through the six arena finals in turn (was always the race map A):
        // crater, saw dodge, sakura spire, beat floor, knock-off, chain tower
        if (DefaultLevels.SetShow && !BotSim.Active)
        {
            int k = PlayerPrefs.GetInt("show_final", 0);
            PlayerPrefs.SetInt("show_final", k + 1); PlayerPrefs.SetInt("m21_lastFinal", SHOW_FINALS[k % SHOW_FINALS.Length]); PlayerPrefs.Save();
            Debug.Log($"[Rotation] show final #{k}: mode {SHOW_FINALS[k % SHOW_FINALS.Length]}");
            return SHOW_FINALS[k % SHOW_FINALS.Length];
        }
        // M21: random, but never the same super mode twice in a row (T7: four modes, T8: five, T9: seven)
        const int NM = 7;
        int last = PlayerPrefs.GetInt("m21_lastFinal", -1);
        int m = Random.Range(0, last >= 0 && last < NM ? NM - 1 : NM);
        if (last >= 0 && last < NM && m >= last) m++;
        PlayerPrefs.SetInt("m21_lastFinal", m); PlayerPrefs.Save();
        return m;
    }

    // ── M20: «Кто первый наверх» — the final of 4 as a vertical race on Levels/final_climb («Сакура-шпиль»):
    // a normal race (NavGraph bots, checkpoints, start gates); ToKeep(4) = 1 → the first one on the summit ends it.
    public static bool ClimbFinal;
    /// CV2 step 5: the set show's final map (trial 4) while it runs, else null
    public static LevelData SetFinal;
    static LevelData _climbLevel;
    static LevelData ClimbLevel()
    {
        if (_climbLevel != null) return _climbLevel;
        var ta = Resources.Load<TextAsset>("Levels/final_climb");
        if (ta == null) { Debug.LogWarning("[Climb] Levels/final_climb missing"); return null; }
        return _climbLevel = JsonUtility.FromJson<LevelData>(ta.text);
    }
    // ── T8: «Цепь на двоих» — duos chained (ChainDuo), Levels/final_chain «Башня цепи», tide from below; first duo at the gate wins
    public static bool ChainFinal;
    static LevelData _chainLevel;
    static LevelData ChainLevel()
    {
        if (_chainLevel != null) return _chainLevel;
        var ta = Resources.Load<TextAsset>("Levels/final_chain");
        if (ta == null) { Debug.LogWarning("[Chain] Levels/final_chain missing"); return null; }
        return _chainLevel = JsonUtility.FromJson<LevelData>(ta.text);
    }
    void EnterChain()
    {
        ClimbFinal = true; ChainFinal = true;
        EnterRoundMap(ChainLevel());
        Debug.Log($"[Chain] final in: {players.Count} racers");
    }
    /// the tide caught a duo: both out (ghosts); one duo left alive → it wins at once
    public void ChainDrown(RacePlayer a, RacePlayer b)
    {
        if (!racing) return;
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        foreach (var p in new[] { a, b }) if (p != null) Debug.Log($"[Chain] drown {p.name} y={p.transform.position.y:F2} fin={p.hasFinished} caught={_caught.Contains(p)} in={players.Contains(p)} tide={ChainDuo.TideY:F2}");
        foreach (var p in new[] { a, b })
        {
            if (p == null || p.hasFinished || _caught.Contains(p) || !players.Contains(p)) continue;
            _caught.Add(p);
            p.Eliminate();
            Debug.Log($"[Chain] drowned {p.name} tide={ChainDuo.TideY:F1} t={Time.time - _raceStart:F1}");
        }
        var alive = new List<RacePlayer>();
        foreach (var p in players) if (p != null && !p.hasFinished && !_caught.Contains(p)) alive.Add(p);
        if (a != null && b != null && !a.isHuman && !b.isHuman) ElimFeed.Out(a, alive.Count);
        if ((a != null && a.isHuman) || (b != null && b.isHuman))
        {
            UIManager.Instance?.ShowOut();
            UIManager.Instance?.ShowMessage(ru ? "ПРИЛИВ НАКРЫЛ ВАШ ДУЭТ!" : "THE TIDE GOT YOUR DUO!", new Color(0.55f, 0.85f, 1f), true);
            var hum = a != null && a.isHuman ? a : b;
            StartCoroutine(ChainHumanOut(hum));
        }
        UIManager.Instance?.UpdatePlayerCount(alive.Count);
        bool oneDuo = alive.Count == 1 || (alive.Count == 2 && ChainDuo.Mate(alive[0]) == alive[1]);
        if (alive.Count == 0 && finished.Count == 0) StartCoroutine(EndRound());
        else if (oneDuo && finished.Count == 0 && !(Application.absoluteURL ?? "").Contains("chainfull=1"))   // ?chainfull=1 review aid: the last duo still has to climb
        {
            var w = alive.Find(p => p.isHuman) ?? alive[0];
            Debug.Log($"[Chain] last duo standing: {w.name}");
            PlayerFinished(w);
        }
    }
    IEnumerator ChainHumanOut(RacePlayer h)
    {
        int left = 0; foreach (var p in players) if (p != null && !p.hasFinished && !_caught.Contains(p)) left++;
        MatchResult(false, left + 1, out _outTitle, out _outSub, out _);
        yield return new WaitForSeconds(2.2f);
        if (!racing || BotSim.Active) yield break;
        UIManager.Instance?.HideMessage();
        SpectateHud.BeginOut(h, _outSub);
    }
    void EnterClimb()
    {
        ClimbFinal = true;
        EnterRoundMap(ClimbLevel());
        Debug.Log($"[Climb] final in: {players.Count} racers");
    }

    void EnterArena(int mode)
    {
        bool saw = mode == 1;
        bool knock = mode == 5 || mode == 6;
        var lvl = knock ? KnockLevel() : ArenaLevel(saw, mode == 3); if (lvl == null) return;
        KnockFinal = knock; CrownFinal = mode == 6;
        SawFinal = saw && ReferenceEquals(lvl, _sawLevel);
        BeatFinal = mode == 3 && ReferenceEquals(lvl, _beatLevel);
        _arenaRaceMap = _r2On ? _r2RaceMap : CustomMapRace.Current;   // after the final: the player's own map, not round 2's
        _r2On = false; _r2RaceMap = null;
        CustomMapRace.Apply(lvl);
        NavGraph.Current = null;
        _arenaOn = true; SurvivalOn = true; _survEnding = false;
        RisingHazard.SurvivalLevel = -999f; _survStand.Clear();
        // four start spots spread over the crater floor (clear of the corner pads and the centre spikes)
        float[] xs = KnockFinal ? new[] { 34f, 46f, 29f, 51f } : BeatFinal ? new[] { 9f, 15f, 5f, 19f } : new[] { 10.5f, 19.5f, 6.0f, 24.0f };
        int k = 0;
        players.Sort((a, b) => b.isHuman.CompareTo(a.isHuman));
        foreach (var p in players) if (p != null) p.SetSpawn(new Vector3(xs[k++ % xs.Length], KnockFinal ? KnockOff.MAIN_TOP + 1.0f : BeatFinal ? BeatFloor.TOP[0] + 1.0f : 1.0f, 0f));
        _arenaSolids.Clear();
        var root = GameObject.Find("CustomTrack");
        if (root != null)
            foreach (var bc in root.GetComponentsInChildren<BoxCollider2D>(true))
                if (!bc.isTrigger && (bc.name == "Ground" || bc.name == "Platform" || bc.name == "MovingH" || bc.name == "Crumble")) _arenaSolids.Add(bc);
        _arenaHazards.Clear();
        if (root != null)
            foreach (var kz in root.GetComponentsInChildren<KillZone>(true))
                if (kz.TryGetComponent<Collider2D>(out var kc) && kc.bounds.size.x < 10f) _arenaHazards.Add(kc);
        float topY = float.NegativeInfinity;
        foreach (var bc in _arenaSolids) if (bc != null && (bc.name == "Ground" || bc.name == "Platform")) topY = Mathf.Max(topY, bc.bounds.max.y);
        RisingHazard.SurvivalCap = float.IsInfinity(topY) ? float.PositiveInfinity : topY - 1.2f;
        Debug.Log($"[Survival] lava cap={RisingHazard.SurvivalCap:F2} (top solid {topY:F2})");
        if (BeatFinal && root != null) new GameObject("BeatFloor").AddComponent<BeatFloor>().transform.SetParent(root.transform, false);
        if (KnockFinal && root != null) { var ko = new GameObject("KnockOff"); ko.transform.SetParent(root.transform, false); ko.AddComponent<KnockOff>().crown = CrownFinal; }
        if (SawFinal && root != null) new GameObject("SawDodge").AddComponent<SawDodge>().transform.SetParent(root.transform, false);
        Debug.Log($"[Survival] arena in ({(KnockFinal ? (CrownFinal ? "crown" : "knock-off") : SawFinal ? "saw dodge" : BeatFinal ? "beat floor" : "lava")}), {players.Count} racers, {_arenaSolids.Count} solids, race map={(_arenaRaceMap != null ? _arenaRaceMap.name : "classic")}");
    }

    void LeaveArena()
    {
        if (!_arenaOn) return;
        _arenaOn = false; SurvivalOn = false; SawFinal = false; BeatFinal = false; KnockFinal = false; CrownFinal = false; RisingHazard.SurvivalCap = float.PositiveInfinity; _survStand.Clear();
        CustomMapRace.Apply(_arenaRaceMap);
        _arenaRaceMap = null;
        _sb.Clear(); _sbx.Clear(); _hop.Clear(); _sbf.Clear(); _arenaSolids.Clear(); _arenaHazards.Clear();
        Debug.Log("[Survival] arena out");
    }

    /// Called by RacePlayer.Respawn (and the lava): in the survival final a death = out. False = normal respawn.
    public bool SurvivalKill(RacePlayer p)
    {
        if (!SurvivalOn || p == null) return false;
        if (!racing) return PreStart ? false : true;   // after the end nobody respawns into the arena
        if (!players.Contains(p)) return true;
        if (KnockFinal && KnockOff.Instance != null && KnockOff.Instance.Survive(p)) return true;   // T9: a life lost / crown respawn
        players.Remove(p); _survOut.Add(p);
        if (p.TryGetComponent<Rigidbody2D>(out var rb)) rb.linearVelocity = Vector2.zero;
        p.Eliminate();
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        Debug.Log($"[Survival] out {p.name} at y={p.transform.position.y:F1} lava={RisingHazard.SurvivalLevel:F1} t={Time.timeSinceLevelLoad:F1}, {players.Count} left");
        if (!p.isHuman && players.Count > 1) ElimFeed.Out(p, players.Count);   // SH1 kill feed (was a centre message)
        UIManager.Instance?.UpdatePlayerCount(players.Count);
        if (players.Count <= 1) StartCoroutine(SurvivalEnd());
        else if (p.isHuman) StartCoroutine(SurvivalHumanOut(p));
        return true;
    }

    IEnumerator SurvivalHumanOut(RacePlayer h)
    {
        _survHumanOut = true;
        UIManager.Instance?.ShowOut();   // task 30: OUT at once, not the old place for 2 s
        int place = players.Count + 1;
        MatchResult(false, place, out _outTitle, out _outSub, out _);
        yield return new WaitForSeconds(2.2f);
        if (!racing || _survEnding || BotSim.Active) yield break;
        UIManager.Instance?.HideMessage();
        SpectateHud.BeginOut(h, _outSub);
    }

    // review-2 #3: per-racer seconds spent standing (vy≈0, on a solid) above the lava — the survival tie-break
    readonly Dictionary<RacePlayer, float> _survStand = new Dictionary<RacePlayer, float>();
    public float SurvivalStand(RacePlayer p) => p != null && _survStand.TryGetValue(p, out var t) ? t : 0f;
    void TickSurvivalStand()
    {
        foreach (var p in players)
        {
            if (p == null || !p.TryGetComponent<Rigidbody2D>(out var rb) || !p.TryGetComponent<Collider2D>(out var c)) continue;
            if (Mathf.Abs(rb.linearVelocity.y) > 0.15f || c.bounds.min.y < RisingHazard.SurvivalLevel) continue;
            var hit = Physics2D.OverlapBox(new Vector2(c.bounds.center.x, c.bounds.min.y - 0.06f), new Vector2(c.bounds.size.x * 0.8f, 0.08f), 0f, LayerMask.GetMask("Ground"));
            if (hit == null) continue;
            _survStand[p] = SurvivalStand(p) + Time.deltaTime;
        }
    }

    void SurvivalTimeout()
    {
        if (!racing || _survEnding) return;
        // time's up: the highest racer wins, the others go out lowest first
        var alive = new List<RacePlayer>(players);
        alive.Sort((a, b) => SurvKey(a).CompareTo(SurvKey(b)));   // review-2 #3: rank by time stood above the lava, not mid-jump y
        for (int i = 0; i < alive.Count - 1; i++) { players.Remove(alive[i]); _survOut.Add(alive[i]); }
        StartCoroutine(SurvivalEnd());
    }

    /// timeout rank: beat floor = higher tier first, then time stood; else time stood above the lava
    float SurvKey(RacePlayer p) => KnockFinal && KnockOff.Instance != null ? KnockOff.Instance.Key(p) : (BeatFinal && p != null ? (BeatFloor.TIERS - BeatFloor.TierBelow(p.transform.position.y - Contraption.HALF_H + 0.2f)) * 1000f : 0f) + SurvivalStand(p);

    IEnumerator SurvivalEnd()
    {
        if (_survEnding) yield break;
        _survEnding = true;
        racing = false;
        UIManager.Instance?.SetRaceChips(false);
        var ranking = new List<RacePlayer>();
        if (players.Count > 0 && players[0] != null) ranking.Add(players[0]);
        for (int i = _survOut.Count - 1; i >= 0; i--) if (_survOut[i] != null && !ranking.Contains(_survOut[i])) ranking.Add(_survOut[i]);
        var winner = ranking.Count > 0 ? ranking[0] : null;
        if (winner != null)
        {
            if (winner.TryGetComponent<PlayerController>(out var wpc)) wpc.canControl = false;
            if (winner.TryGetComponent<Rigidbody2D>(out var wrb)) wrb.linearVelocity = new Vector2(0f, wrb.linearVelocity.y);
            if (winner.TryGetComponent<RacerBody>(out var wb)) { wb.IntentVx = 0f; wb.ExtVx = 0f; }
        }
        Debug.Log($"[Survival] winner {(winner != null ? winner.name : "-")}");
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        string win = winner != null ? (winner.isHuman ? (ru ? "ТЫ" : "YOU") : PlayerNameTag.NameOf(winner.transform)) : "";
        string title, sub; Color col;
        bool outEarlier = _survHumanOut || (_resultGranted && _outTitle.Length > 0);   // R7: out in round 1/2 → keep that result
        if (outEarlier || winner == null || !winner.isHuman)
        {
            if (!outEarlier) MatchResult(false, Mathf.Max(2, ranking.FindIndex(p => p.isHuman) + 1), out _outTitle, out _outSub, out _);
            title = _outTitle; sub = _outSub + (win.Length > 0 ? (ru ? $"\nПобедитель: {win}" : $"\nWinner: {win}") : "");
            col = new Color(0.96f, 0.92f, 0.79f);
        }
        else MatchResult(true, 1, out title, out sub, out col);
        UIManager.Instance?.HideMessage();
        yield return new WaitForSeconds(1.6f);
        SpectateHud.End(true);
        if (!BotSim.Active) yield return StartCoroutine(PodiumHud.Run(ranking));   // E2
        UIManager.Instance?.ShowEndScreen(title, sub, col);
    }

    /// ?podiumtest=1 (with finaltest): the bots drop out one by one → the human wins → podium.
    IEnumerator PodiumTestRoutine()
    {
        yield return new WaitForSeconds(2.5f);
        while (racing && players.Count > 1)
        {
            var b = players.Find(q => q != null && !q.isHuman);
            if (b == null) break;
            SurvivalKill(b);
            yield return new WaitForSeconds(0.8f);
        }
    }

    bool Guarded(BoxCollider2D c)
    {
        var cb = c.bounds;
        foreach (var hz in _arenaHazards)
        {
            if (hz == null || !hz.enabled) continue;
            var hb = hz.bounds;
            if (hb.min.y < cb.max.y + 2f && hb.max.y > cb.max.y - 0.2f && hb.max.x > cb.min.x - 2.7f && hb.min.x < cb.max.x + 2.7f) return true;
        }
        return false;
    }

    bool HazardNear(float x, float y)
    {
        foreach (var hz in _arenaHazards)
        {
            if (hz == null || !hz.enabled) continue;
            var hb = hz.bounds;
            if (x > hb.min.x - 0.7f && x < hb.max.x + 0.7f && hb.max.y > y - 0.5f && hb.min.y < y + 2.5f) return true;
        }
        return false;
    }

    /// Survival bots (P1): climb away from the lava tier to tier. Jump from beside a ledge (never from under it),
    /// hop straight off crumbling tiers before they drop, take a dash-jump (≈6 u) when the tier between is gone,
    /// climb ahead of the lava instead of waiting for it, and hop over spikes / dodge the saw.
    void SurvivalBot(RacePlayer p, Rigidbody2D rb)
    {
        float now = Time.time;
        var col = p.GetComponent<Collider2D>();
        Vector2 feet = col != null ? new Vector2(col.bounds.center.x, col.bounds.min.y) : rb.position;
        float lava = RisingHazard.SurvivalLevel;
        float g = Mathf.Abs(Physics2D.gravity.y) * Mathf.Max(0.1f, rb.gravityScale);
        if (!_sb.TryGetValue(p, out var s)) s = new Vector4(-1, 0, 0, Random.Range(0.6f, 1f));
        // what are we standing on?
        BoxCollider2D sup = null;
        if (Mathf.Abs(rb.linearVelocity.y) < 0.6f)
            foreach (var c in _arenaSolids)
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                var cb = c.bounds;
                if (Mathf.Abs(feet.y - cb.max.y) < 0.2f && feet.x > cb.min.x - 0.25f && feet.x < cb.max.x + 0.25f) { sup = c; break; }
            }
        bool grounded = (sup != null && Mathf.Abs(rb.linearVelocity.y) < 0.3f) || Mathf.Abs(rb.linearVelocity.y) < 0.05f;
        bool onCrumble = grounded && sup != null && sup.name == "Crumble";
        float maxUp = Mathf.Lerp(5.0f, 6.2f, s.w);   // dash-jump reach (a human gets ≈6-6.8 u)
        _sbf.TryGetValue(p, out var fail);              // x = target index of the last missed jump, y = penalty until, z = jump time
        if (fail.z > 0f && grounded && now > fail.z + 0.5f)
        {   // landed after a jump: missed the ledge we aimed at → avoid it for a while
            var jt = (int)fail.x >= 0 && (int)fail.x < _arenaSolids.Count ? _arenaSolids[(int)fail.x] : null;
            fail.z = 0f;
            if (jt != null && sup != jt) { fail.y = now + 4f; s.y = now; }
            _sbf[p] = fail;
        }
        int ti = (int)s.x;
        BoxCollider2D tgt = ti >= 0 && ti < _arenaSolids.Count ? _arenaSolids[ti] : null;
        bool danger = lava > feet.y - 3.4f;   // the lava is about one tier below → move up
        bool bad = tgt == null || !tgt.enabled || !tgt.gameObject.activeInHierarchy || tgt.bounds.max.y < lava + 0.8f
                   || (grounded && tgt.bounds.max.y - feet.y > maxUp + 0.2f);   // fell below it: out of reach now
        bool reached = tgt != null && grounded && sup == tgt;
        if (bad || now > s.y || (reached && (danger || onCrumble || now > s.y - 0.6f)))
        {   // new target: a ledge above the lava we can reach; climb ahead of the lava, never step down unless forced
            int best = -1; float bestScore = float.MinValue;
            for (int pass = 0; pass < 2 && best < 0; pass++)
                for (int i = 0; i < _arenaSolids.Count; i++)
                {
                    var c = _arenaSolids[i]; if (c == null || !c.enabled || !c.gameObject.activeInHierarchy || c == sup) continue;
                    float top = c.bounds.max.y, dy = top - feet.y;
                    if (top < lava + 1.0f || dy > maxUp) continue;
                    if (c.name != "Ground" && Guarded(c)) continue;   // the saw sweeps over that tier
                    if (pass == 0 && (dy < 0.5f || c.name == "MovingH")) continue;   // first try: only up, no moving plank over the spikes
                    // calm: wait on solid ground — crumbling tiers are only stepping stones when the lava comes
                    if (!danger && !onCrumble && (c.name == "Crumble" || c.name == "MovingH" || dy > 4.4f || dy < 0.5f)) continue;
                    if (c.name == "MovingH" && !(danger && pass == 1)) continue;   // moving plank: last resort only
                    float cx = Mathf.Clamp(feet.x, c.bounds.min.x, c.bounds.max.x);
                    float score = Mathf.Min(dy, 3.5f) * (danger ? 2.4f : 1.1f) - Mathf.Max(0f, dy - 4.2f) * 1.4f   // dash-jumps only when needed
                                  - Mathf.Abs(cx - feet.x) * 0.22f + Random.Range(0f, 1.6f) * s.w
                                  + (c.name == "Crumble" ? -0.8f : 0f) + (c.name == "MovingH" ? -0.4f : 0f)
                                  + ((int)fail.x == i && now < fail.y ? -6f : 0f);
                    if (score > bestScore) { bestScore = score; best = i; }
                }
            if (best < 0 && !danger && sup != null && !onCrumble) best = _arenaSolids.IndexOf(sup);   // stay here
            if (best >= 0) { ti = best; tgt = _arenaSolids[best]; }
            s.x = ti; s.y = now + Random.Range(1.6f, 3.0f);
            if (onCrumble) s.z = Mathf.Min(s.z, now);   // the tier is about to drop: go now
        }
        float vx = 0f, vy = rb.linearVelocity.y, spd = (danger || onCrumble) ? 6.6f : 5.4f;
        if (tgt != null)
        {
            var b = tgt.bounds;
            float top = b.max.y;
            float spot = Mathf.Clamp(Mathf.Lerp(b.min.x, b.max.x, 0.5f + 0.25f * Mathf.Sin(now * 0.7f + s.w * 9f)), b.min.x + 0.6f, b.max.x - 0.6f);
            if (top > feet.y + 0.5f)
            {   // higher: go beside the ledge, jump, steer onto it once above it
                float hw = col != null ? col.bounds.extents.x : 0.4f;   // our half width: the head must clear the ledge's corner
                bool under = feet.x > b.min.x - hw - 0.12f && feet.x < b.max.x + hw + 0.12f;
                float edgeL = b.min.x - hw - 0.4f, edgeR = b.max.x + hw + 0.4f;
                // the take-off point must be on our own tier (or the floor) — otherwise jump from our tier's nearest end
                bool leftOk = edgeL > 0.7f && !HazardNear(edgeL, feet.y), rightOk = edgeR < 29.3f && !HazardNear(edgeR, feet.y);
                if (sup != null && sup.name != "Ground")
                {
                    var sb = sup.bounds;
                    leftOk &= edgeL > sb.min.x - 0.2f && edgeL < sb.max.x + 0.2f;
                    rightOk &= edgeR > sb.min.x - 0.2f && edgeR < sb.max.x + 0.2f;
                }
                float ex;
                if (leftOk || rightOk) ex = (!rightOk || (leftOk && Mathf.Abs(feet.x - edgeL) < Mathf.Abs(feet.x - edgeR))) ? edgeL : edgeR;
                else ex = sup != null ? Mathf.Clamp(spot < sup.bounds.center.x ? sup.bounds.min.x + 0.3f : sup.bounds.max.x - 0.3f, sup.bounds.min.x + 0.3f, sup.bounds.max.x - 0.3f)
                                      : (Mathf.Abs(feet.x - edgeL) < Mathf.Abs(feet.x - edgeR) ? edgeL : edgeR);
                bool offSide = !under;
                if (grounded)
                {
                    // blocked (a bounce pad's side, a wall, another racer) → jump from where we are
                    if (!_sbx.TryGetValue(p, out var bx) || Mathf.Abs(feet.x - bx.x) > 0.04f) { bx = new Vector2(feet.x, now); _sbx[p] = bx; }
                    bool blocked = now - bx.y > 0.3f;
                    bool atSpot = (Mathf.Abs(feet.x - ex) < (onCrumble ? 1.6f : 0.3f) && offSide) || blocked || (onCrumble && offSide)
                                  || (!(leftOk || rightOk) && Mathf.Abs(feet.x - ex) < 0.6f);
                    if (!atSpot) vx = Mathf.Sign(ex - feet.x) * spd;
                    else if (now > s.z)
                    {
                        float dyj = top - feet.y;
                        float h = Mathf.Min(dyj + (dyj > 4.5f ? 0.8f : 1.2f), maxUp + 0.8f);
                        if (s.w < 0.7f && Random.value < 0.08f) h *= 0.85f;   // weaker bots sometimes come up short
                        vy = Mathf.Sqrt(2f * g * h);
                        s.z = now + 0.35f;
                        vx = under ? Mathf.Sign(ex - feet.x) * spd : 0f;   // straight up beside the ledge (no corner clip)
                        _sbx[p] = new Vector2(feet.x, now + 0.5f);
                        _sbf[p] = new Vector3(ti, (int)fail.x == ti ? fail.y : 0f, now);
                    }
                }
                else if (feet.y > top - 0.05f) vx = Mathf.Sign(spot - feet.x) * spd;     // above the ledge: steer onto it
                else vx = under ? Mathf.Sign(ex - feet.x) * spd : 0f;                    // rising: get out from under, else straight up
            }
            else
            {
                vx = Mathf.Abs(spot - feet.x) < 0.25f ? 0f : Mathf.Sign(spot - feet.x) * spd * (danger ? 1f : 0.7f);
                // same level (or lower) across a gap: run-up and leap from our tier's end instead of walking off it
                if (grounded && sup != null && sup != tgt && sup.name != "Ground" && Mathf.Abs(vx) > 0.1f && !_hop.ContainsKey(p))
                {
                    var sb2 = sup.bounds;
                    float edge = vx > 0f ? sb2.max.x - feet.x : feet.x - sb2.min.x;
                    bool tgtAhead = vx > 0f ? b.min.x > sb2.max.x - 0.1f : b.max.x < sb2.min.x + 0.1f;
                    if (tgtAhead && edge < 0.55f)
                    {
                        vy = Mathf.Sqrt(2f * g * Mathf.Max(1.8f, top - feet.y + 1.2f));
                        vx = Mathf.Sign(vx) * 6.6f; _hop[p] = new Vector2(vx, now + 0.15f); s.z = now + 0.3f;
                    }
                    else if (tgtAhead) vx = Mathf.Sign(vx) * 6.6f;
                }
            }
        }
        // hazards (centre spikes, saw): hop over at full speed (kept until we land) / back off
        if (_hop.TryGetValue(p, out var hop))
        {
            if (now < hop.y || !grounded) vx = hop.x;
            if (grounded && now > hop.y) _hop.Remove(p);
        }
        else if (Mathf.Abs(vx) > 0.1f)
            foreach (var hz in _arenaHazards)
            {
                if (hz == null || !hz.enabled) continue;
                var hb = hz.bounds;
                float ahead = vx > 0f ? hb.min.x - feet.x : feet.x - hb.max.x;
                bool level = hb.max.y > feet.y - 0.2f && hb.min.y < feet.y + 1.6f;
                if (!level || ahead < -0.1f || ahead > 1.5f) continue;
                if (grounded && hb.max.y < feet.y + 1.2f && hb.size.x < 4f)
                {
                    vy = Mathf.Max(vy, Mathf.Sqrt(2f * g * 2.4f)); s.z = now + 0.3f;
                    vx = Mathf.Sign(vx) * 6.6f; _hop[p] = new Vector2(vx, now + 0.15f);
                    break;
                }
                else if (hz.name == "Saw") vx = -vx * 0.5f;
            }
        rb.linearVelocity = new Vector2(vx, vy);
        if (p.TryGetComponent<RacerBody>(out var body)) { body.ExtVx = 0f; body.IntentVx = vx; }
        _sb[p] = s;
        if (BotLog && Mathf.FloorToInt(now * 2f) != Mathf.FloorToInt((now - Time.deltaTime) * 2f))
            Debug.Log($"[SurvBot] {p.name} feet={feet.x:F1},{feet.y:F1} sup={(sup != null ? sup.name + "@" + sup.bounds.max.y.ToString("F1") : "-")} gr={grounded} tgt={(tgt != null ? tgt.name + "@" + tgt.bounds.center.x.ToString("F1") + "," + tgt.bounds.max.y.ToString("F1") : "-")} v={vx:F1},{vy:F1} lava={lava:F1}");
    }

    // ── Play Again ───────────────────────────────────────────────────────────
    public void PlayAgain()
    {
        if (NetRoom.InRace) { ReturnToMainMenu(); return; }   // friends room: back to the room, the host starts the next one
        UIManager.Instance?.HideEndScreen();
        ReviveAllPlayers();
        round = 1; _racedCount = 0;
        _rematch = true;   // same map + difficulty; M2: still through the hub (the waiting moment is part of the match)
        // one-tap rematch: same map, same difficulty (the extra difficulty screen was a dead step)
        UIManager.Instance?.HideHUD();
        if (DifficultyManager.Instance != null)
            DifficultyManager.Instance.Select(SkillRating.Pick());   // task 47: preset from the hidden skill rating
        else UIManager.Instance?.ShowDifficultyPanel();
    }

    // ── Return to Main Menu ──────────────────────────────────────────────────
    public void ReturnToMainMenu()
    {
        PageDpr.Race(false);
        FieldOverride = 0;
        Mode = MatchMode.Elimination;   // D3b: the lobby's FIND MATCH sets the mode again; other entry points stay on the full match
        if (LevelSession.LevelToPlay != null)
        {   // racing a community map → back to the maps browser (reloading restores the built-in track)
            LevelSession.LevelToPlay = null;
            UnityEngine.SceneManagement.SceneManager.LoadScene("CommunityMaps");
            return;
        }
        UIManager.Instance?.HideEndScreen();
        ReviveAllPlayers();
        round = 1; _racedCount = 0;
        UIManager.Instance?.HideHUD();     // HUD belongs to the game, not the menu
        UIManager.Instance?.ShowMainMenu();
        _rematch = false;
        _flownMap = null;   // a race started from the menu again shows the course once more
        bool test = TestMenu.ReturnHere;   // KRIS 17:0x test menu: back to the test grid, not the lobby
        if (NetRoom.InRace) { NetRoom.EndRace(); if (!test) FriendsPanel.Show(); }
        if (test) TestMenu.Show(); else TestLaunch.Clear();
    }

    void ReviveAllPlayers()
    {
        BoulderChase.Stop(); _caught.Clear();
        SpectateHud.End(true);
        racing = false;
        FinishFeed.Clear();
        StopAllCoroutines();
        FeetLocked = false; _gateHold = false; _gateHoldS = false; _pods = false;
        PreStart = false; if (_gateRun) SetPenPassThrough(false); _gateRun = false; _dropping.Clear();
        if (Gathering) EndGathering();
        if (_hubOn) LeaveHub();   // quit / restart mid-hub: race map + theme back
        if (_arenaOn) LeaveArena();   // E3: survival arena → race map back
        if (_r2On) LeaveRound2();     // F2: round-2 tower → race map back
        ClimbFinal = false; ChainFinal = false; SetFinal = null; ChainDuo.End();
        PodiumHud.Close();
        UIManager.Instance?.HideLoading();
        SpectateHud.End();
        if (CameraFollow.Instance != null) CameraFollow.Instance.enabled = true;   // a flyover cut short by the menu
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
