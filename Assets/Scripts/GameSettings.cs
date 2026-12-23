using UnityEngine;

public class GameSettings : MonoBehaviour
{
    public static GameSettings Instance;

    // ── Display ───────────────────────────────────────────────
    public int  qualityLevel  = 2;   // 0=Low 1=Med 2=High 3=Ultra
    public int  worldTheme    = 0;   // 0=Standard (color)  1=B&W

    // ── Experience ────────────────────────────────────────────
    public bool cameraShake   = true;
    public bool playerTrails  = true;
    public bool debugOverlay  = false;  // off by default — it cluttered the mobile screen

    // ── Gameplay ──────────────────────────────────────────────
    public int  roundTimeIdx  = 2;   // 0=45s  1=60s  2=75s
    public int  elimPerRound  = 1;   // 0=1    1=2    2=3
    public int  buttonOpacity = 1;   // touch buttons: 0=Low 1=Med 2=High
    public int  petals        = 1;   // sakura petals: 0=Off 1=Light 2=Full
    public int  colorBlind    = 0;   // U43: 0=Off 1=Protan 2=Deutan 3=Tritan
    public int  cbStrength    = 3;   // U43: 25/50/75/100 %
    public bool highContrast  = false; // U44

    public static readonly float[] RoundTimes  = { 45f, 60f, 75f };
    public static readonly int[]   ElimCounts  = { 1, 2, 3 };

    // ─────────────────────────────────────────────────────────
    void Awake()
    {
        if (Instance == null) { Instance = this; Load(); }
        else { Destroy(gameObject); return; }

        // Apply quality immediately (doesn't depend on other managers)
        QualitySettings.SetQualityLevel(qualityLevel);
    }

    void Start()
    {
        // All other singletons exist now — safe to apply everything
        Apply();
    }

    void Load()
    {
        qualityLevel  = PlayerPrefs.GetInt  ("GS_quality",  2);
        cameraShake   = PlayerPrefs.GetInt  ("GS_camShake", 1) == 1;
        playerTrails  = PlayerPrefs.GetInt  ("GS_trails",   1) == 1;
        debugOverlay  = PlayerPrefs.GetInt  ("GS_dbgOverlay", 0) == 1;
        roundTimeIdx  = PlayerPrefs.GetInt  ("GS_roundIdx", 2);
        elimPerRound  = PlayerPrefs.GetInt  ("GS_elimIdx",  1);
        worldTheme    = PlayerPrefs.GetInt  ("GS_theme",    0);
        buttonOpacity = Mathf.Clamp(PlayerPrefs.GetInt("GS_btnOpacity", 1), 0, 2);
        petals        = Mathf.Clamp(PlayerPrefs.GetInt("GS_petals", 1), 0, 2);
        colorBlind    = Mathf.Clamp(PlayerPrefs.GetInt("GS_cb", 0), 0, 3);
        cbStrength    = Mathf.Clamp(PlayerPrefs.GetInt("GS_cbStr", 3), 0, 3);
        highContrast  = PlayerPrefs.GetInt("GS_hc", 0) == 1;
    }

    public void Apply()
    {
        QualitySettings.SetQualityLevel(qualityLevel);

        if (CameraFollow.Instance != null)
            CameraFollow.Instance.shakeEnabled = cameraShake;
        Opts.ApplyAll();   // S1 graphics / sound options (render scale, AA, grading, fps cap, volumes …)

        foreach (var t in Object.FindObjectsByType<PlayerTrail>(FindObjectsSortMode.None))
            t.enabled = playerTrails;

        var dbg = Object.FindFirstObjectByType<DebugOverlay>();
        if (dbg != null) dbg.SetEnabledBySettings(debugOverlay && UrlFlagGate.Allowed("debug=1"));   // U41: testers only

        WorldThemeManager.Instance?.Apply(worldTheme);
        AccessFx.Apply(colorBlind, cbStrength, highContrast);

        TouchControlsOverlay.Instance?.SetOpacity(new[] { 0.45f, 0.82f, 1f }[Mathf.Clamp(buttonOpacity, 0, 2)]);
        foreach (var sp in Object.FindObjectsByType<SakuraPetals>(FindObjectsSortMode.None))
            sp.SetLevel(petals);

        if (RaceManager.Instance != null)
        {
            // Clamp PlayerPrefs-sourced indices — a stale/corrupt value would throw
            // IndexOutOfRange in Start() and, under WebGL exception support, black-screen.
            RaceManager.Instance.roundDuration     = RoundTimes[Mathf.Clamp(roundTimeIdx, 0, RoundTimes.Length - 1)];
            RaceManager.Instance.eliminatePerRound = ElimCounts[Mathf.Clamp(elimPerRound, 0, ElimCounts.Length - 1)];
        }
    }

    public void ResetDefaults()
    {
        qualityLevel = 2; worldTheme = 0; cameraShake = true; playerTrails = true; debugOverlay = false;
        roundTimeIdx = 2; elimPerRound = 1; buttonOpacity = 1; petals = 1; colorBlind = 0; cbStrength = 3; highContrast = false;
        Apply(); Save();
    }

    public void Save()
    {
        PlayerPrefs.SetInt("GS_quality",  qualityLevel);
        PlayerPrefs.SetInt("GS_camShake",    cameraShake   ? 1 : 0);
        PlayerPrefs.SetInt("GS_trails",      playerTrails  ? 1 : 0);
        PlayerPrefs.SetInt("GS_dbgOverlay",  debugOverlay  ? 1 : 0);
        PlayerPrefs.SetInt("GS_roundIdx", roundTimeIdx);
        PlayerPrefs.SetInt("GS_elimIdx",  elimPerRound);
        PlayerPrefs.SetInt("GS_theme",    worldTheme);
        PlayerPrefs.SetInt("GS_btnOpacity", buttonOpacity);
        PlayerPrefs.SetInt("GS_petals",     petals);
        PlayerPrefs.SetInt("GS_cb",         colorBlind);
        PlayerPrefs.SetInt("GS_cbStr",      cbStrength);
        PlayerPrefs.SetInt("GS_hc",         highContrast ? 1 : 0);
        PlayerPrefs.Save();
    }
}
