using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

[InitializeOnLoad]          // запускается при старте Unity и после компиляции
public class SceneSetup : Editor
{
    const string VERSION = "v0.9 beta";

    // ── Автозапуск при нажатии Play ▶ ─────────────────────────────────────
    static SceneSetup()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.ExitingEditMode) return;
            if (!SceneNeedsSetup()) return;

            // In a ParrelSync clone, ParrelSync blocks asset saves — never run Setup here.
            // If the scene is still empty in the clone, stop and tell the user.
            if (ParrelSync.ClonesManager.IsClone())
            {
                Debug.LogError("[SceneSetup] CLONE: Scene is empty — run 'Game → Setup 2D Runner Scene' in the MAIN editor first, then use 'Game → Reload Scene From Disk' in this clone.");
                EditorApplication.ExitPlaymode();
                return;
            }

            Setup();
        };

        // After compile / editor start: build + save ONLY if scene is empty.
        // Once objects exist their GlobalObjectIdHash is stable across Play runs
        // and iOS builds — do NOT recreate them or hashes will change and
        // clients will get "NetworkPrefab hash was not found! Hash: 0".
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            // ── ParrelSync clone ──────────────────────────────────────────
            // ParrelSync blocks asset saves in the clone, so Setup() can't save
            // the scene — objects would be lost on Play Mode reload from disk.
            // Instead: reload the scene from disk (main editor's Setup saved it).
            if (ParrelSync.ClonesManager.IsClone())
            {
                // Force re-read from disk so we pick up whatever the main editor saved.
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                var scenePath = EditorSceneManager.GetActiveScene().path;
                if (string.IsNullOrEmpty(scenePath))
                    scenePath = "Assets/Scenes/SampleScene.unity";

                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

                if (SceneNeedsSetup())
                    Debug.LogWarning("[SceneSetup] CLONE: Scene still empty. Run 'Game → Setup 2D Runner Scene' in the MAIN editor first, then 'Game → Reload Scene From Disk' here.");
                else
                    Debug.Log("[SceneSetup] CLONE: Scene loaded from disk ✅");
                return;
            }

            // ── Main editor ───────────────────────────────────────────────
            if (!SceneNeedsSetup()) return; // already set up — keep stable GUIDs
            Setup(); // Setup() auto-saves internally
            Debug.Log("[SceneSetup] Auto-built SampleScene (was empty).");
        };
    }

    // Returns true when the scene has no game objects yet (needs Setup).
    // Scoped to the game scene only: SampleScene (its real file) or an unsaved
    // "Untitled" scene (path==""), which Setup() redirects onto SampleScene.
    // This prevents the auto-builder from hijacking other scenes — e.g. the
    // standalone Level Editor scene — when entering Play Mode or after compile.
    static bool SceneNeedsSetup()
    {
        var active = EditorSceneManager.GetActiveScene();
        bool isGameScene = active.name == "SampleScene" || string.IsNullOrEmpty(active.path);
        return isGameScene && Object.FindAnyObjectByType<RaceManager>() == null;
    }

    // ── World Palette — STANDARD (colorful) ────────────────────
    // WorldThemeManager converts to greyscale at runtime for B&W mode.
    static readonly Color SKY_TOP    = new Color(0.10f, 0.35f, 0.75f);
    static readonly Color SKY_MID    = new Color(0.18f, 0.55f, 0.92f);
    static readonly Color MTN_DARK   = new Color(0.08f, 0.22f, 0.50f);
    static readonly Color MTN_MID    = new Color(0.12f, 0.30f, 0.62f);
    static readonly Color CLOUD_COL  = new Color(0.94f, 0.97f, 1.00f);

    // Zone ground colors
    static readonly Color Z1_GND = new Color(0.18f, 0.62f, 0.18f);
    static readonly Color Z2_GND = new Color(0.14f, 0.50f, 0.32f);
    static readonly Color Z3_GND = new Color(0.40f, 0.26f, 0.16f);
    static readonly Color Z4_GND = new Color(0.22f, 0.18f, 0.48f);
    static readonly Color Z5_GND = new Color(0.65f, 0.50f, 0.12f);
    static readonly Color Z6_GND = new Color(0.55f, 0.12f, 0.12f); // crimson — descent zone

    // Platform colors per zone
    static readonly Color PLAT_Z2   = new Color(0.42f, 0.26f, 0.12f);
    static readonly Color PLAT_Z2T  = new Color(0.60f, 0.40f, 0.20f);
    static readonly Color PLAT_Z3   = new Color(0.28f, 0.22f, 0.18f);
    static readonly Color PLAT_Z3T  = new Color(0.44f, 0.36f, 0.28f);
    static readonly Color PLAT_Z4   = new Color(0.20f, 0.28f, 0.62f);
    static readonly Color PLAT_Z4T  = new Color(0.36f, 0.48f, 0.88f);
    static readonly Color PLAT_Z6   = new Color(0.42f, 0.10f, 0.10f);
    static readonly Color PLAT_Z6T  = new Color(0.68f, 0.22f, 0.22f);

    // Interactable colors
    static readonly Color BOUNCE_C  = new Color(1.00f, 0.45f, 0.08f);
    static readonly Color SPEED_C   = new Color(0.08f, 0.92f, 0.38f);
    static readonly Color WARN_C    = new Color(0.90f, 0.20f, 0.10f);
    static readonly Color WALL_C    = new Color(0.45f, 0.15f, 0.65f);

    // ── UI Palette v7 — deep neon dark ────────────────────────────────────
    // Backgrounds
    static readonly Color UI_BG_DEEP  = new Color(0.00f, 0.02f, 0.06f, 0.98f); // near-void
    static readonly Color UI_BG_CARD  = new Color(0.05f, 0.09f, 0.20f, 1.00f); // card surface
    static readonly Color UI_BG_RAISE = new Color(0.08f, 0.14f, 0.30f, 1.00f); // raised / hover
    // Accents
    static readonly Color UI_ACCENT   = new Color(0.20f, 0.58f, 1.00f, 1.00f); // electric blue
    static readonly Color UI_CYAN     = new Color(0.00f, 0.86f, 0.96f, 1.00f); // cyber cyan
    static readonly Color UI_GOLD     = new Color(1.00f, 0.78f, 0.08f, 1.00f); // pure gold
    static readonly Color UI_GREEN    = new Color(0.10f, 0.95f, 0.52f, 1.00f); // neon green
    static readonly Color UI_RED      = new Color(1.00f, 0.22f, 0.34f, 1.00f); // neon red
    static readonly Color UI_ORANGE   = new Color(1.00f, 0.54f, 0.06f, 1.00f); // hot orange
    // Text
    static readonly Color UI_TEXT_PRI = new Color(0.92f, 0.97f, 1.00f, 1.00f); // near-white
    static readonly Color UI_TEXT_SEC = new Color(0.72f, 0.66f, 0.82f, 1.00f); // kit muted lilac
    static readonly Color UI_TEXT_DIM = new Color(0.60f, 0.55f, 0.72f, 1.00f); // dim (kit lilac)

    static int groundLayer, playerLayer;

    // ── Clone helper: reload the scene that the main editor saved ────────
    [MenuItem("Game/Reload Scene From Disk")]
    static void ReloadSceneFromDisk()
    {
        // Force Unity to re-read files from disk — bypasses the AssetDatabase cache.
        // This is essential in the ParrelSync clone where the main editor may have
        // saved the scene after the clone opened it.
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var path = EditorSceneManager.GetActiveScene().path;
        if (string.IsNullOrEmpty(path))
            path = "Assets/Scenes/SampleScene.unity";   // fallback to known location

        Debug.Log($"[SceneSetup] Loading from: {path}");
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        Debug.Log(SceneNeedsSetup()
            ? $"[SceneSetup] Still empty after reload ({path}). Run Setup in MAIN editor first."
            : "[SceneSetup] Reloaded from disk ✅");
    }

    [MenuItem("Game/Setup 2D Runner Scene")]
    public static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[SceneSetup] ❌ Stop Play Mode first, then run Setup!");
            return;
        }

        // ── CRITICAL: open the actual scene file before modifying it ─────────
        // If the active scene is "Untitled" (path=""), SaveScene would try to
        // overwrite SampleScene.unity with a new file → Unity blocks it silently
        // → file never updated → clone gets empty scene → NGO hash mismatch.
        const string SCENE_PATH = "Assets/Scenes/SampleScene.unity";
        if (EditorSceneManager.GetActiveScene().path != SCENE_PATH)
            EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);

        _whiteSprite = null;
        ClearScene();
        groundLayer = CreateLayer("Ground");
        playerLayer = CreateLayer("Player");
        Physics2D.IgnoreLayerCollision(playerLayer, playerLayer, true);

        SetupCamera();
        // Night-town pixel-art backdrop replaces the procedural blue sky/mountains/clouds
        // so gameplay matches the art direction. (Stars/moon live in the image.)
        BuildWorldBackdrop();
        {
            // Group the built-in course under one "Track" root so a community map can replace it at runtime.
            var before = new System.Collections.Generic.HashSet<GameObject>(UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects());
            BuildTrack();
            var trackRoot = new GameObject("ClassicTrack");
            foreach (var r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (r != trackRoot && !before.Contains(r)) r.transform.SetParent(trackRoot.transform, true);
        }
        BuildWaypoints();
        SpawnPlayers();
        CreateManagers();
        CreateUI();

        // Scene is now dirty and has the correct path — save in-place.
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        if (!saved)
            Debug.LogError("[SceneSetup] ❌ SAVE FAILED — check console for errors");
        else
            Debug.Log($"✅ SAKURA DASH {VERSION} — Scene saved. A/D | Space×2 | Shift=dash | Wall slide+jump: press into wall while falling");
    }

    // ── Clear ──────────────────────────────────────────────────
    static void ClearScene()
    {
        foreach (var rp in Object.FindObjectsByType<RacePlayer>(FindObjectsSortMode.None))
            DestroyImmediate(rp.gameObject);
        foreach (var cp in Object.FindObjectsByType<Checkpoint>(FindObjectsSortMode.None))
            DestroyImmediate(cp.gameObject);

        string[] named = { "Main Camera","Sky_Top","Sky_Mid","Waypoints",
                           "GameCanvas","EventSystem","RaceManager","ScoreManager",
                           "DifficultyManager","MainMenuManager","GameSettings",
                           "PauseManager","NetworkManager","NetworkLobbyManager",
                           "LocalizationManager","GlobalLight 2D","TouchControls",
                           "DebugOverlay","OnboardingPanel","WorldThemeManager" };
        foreach (string n in named) { var o = GameObject.Find(n); if (o) DestroyImmediate(o); }
        // old course roots from previous Setup runs (otherwise empty duplicates pile up)
        foreach (var r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (r != null && (r.name == "ClassicTrack" || r.name == "CustomTrack")) DestroyImmediate(r);

        // 2026-12-22 audit: these roots were never cleared → 232 WorldBackdrops (+petals/intro/debug/fade) piled up in
        // the scene; each one a full-screen layer drawn every frame. Remove every copy, inactive ones included.
        string[] dupNames = { "WorldBackdrop", "SakuraPetals", "GooberIntro", "DebugOverlay", "FloorFade" };
        foreach (var r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (r != null && System.Array.IndexOf(dupNames, r.name) >= 0) DestroyImmediate(r);

        // Destroy ALL LanDiscovery instances — GameObject.Find only gets the first,
        // so repeated Setup runs accumulate duplicates without this fix.
        foreach (var ld in Object.FindObjectsByType<LanDiscovery>(FindObjectsSortMode.None))
            if (ld != null) DestroyImmediate(ld.gameObject);

        // Destroy floating name tags (top-level objects, not under canvas)
        foreach (var pnt in Object.FindObjectsByType<PlayerNameTag>(FindObjectsSortMode.None))
            if (pnt != null) DestroyImmediate(pnt.gameObject);

        // Destroy kill zone triggers
        foreach (var kz in Object.FindObjectsByType<KillZone>(FindObjectsSortMode.None))
            if (kz != null) DestroyImmediate(kz.gameObject);

        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if (sr == null) continue;
            string n = sr.gameObject.name;
            if (n.StartsWith("Gnd") || n.StartsWith("Plt") || n.StartsWith("Mov") ||
                n.StartsWith("Bnc") || n.StartsWith("Spd") || n.StartsWith("Fin") ||
                n.StartsWith("Cld") || n.StartsWith("Mtn") || n.StartsWith("CP_") ||
                n.StartsWith("Str") || n.StartsWith("Wrn") || n.StartsWith("Star") ||
                n.StartsWith("Wll"))
                DestroyImmediate(sr.gameObject);
        }
    }

    // ── Camera ─────────────────────────────────────────────────
    static void SetupCamera()
    {
        var camGO = new GameObject("Main Camera");
        camGO.tag = "MainCamera";
        var cam = camGO.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6f;
        cam.backgroundColor = new Color(0.02f, 0.03f, 0.09f); // deep night (fills any backdrop gaps)
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.transform.position = new Vector3(0, 0, -10);
        var cf = camGO.AddComponent<CameraFollow>();
        cf.offset = new Vector3(0f, 0f, -10f);
        cf.smoothSpeed = 5f;
        cf.baseSize = 6f;
    }

    // Night-town pixel-art backdrop (world space, follows camera, covers viewport).
    static void BuildWorldBackdrop()
    {
        var tex = Resources.Load<Texture2D>("Backgrounds/sunset_town");
        if (tex != null) tex.filterMode = FilterMode.Point;   // crisp, not blurry (perf audit #6)
        var go = new GameObject("WorldBackdrop");
        go.transform.position = new Vector3(0, 0, 9f);
        var sr = go.AddComponent<SpriteRenderer>();
        if (tex != null)
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                                      new Vector2(0.5f, 0.5f), 100f);
        sr.sortingOrder = -50;   // behind every gameplay element
        go.AddComponent<CameraBackdrop>();
    }

    // ── Background (legacy procedural sky — unused; night-town backdrop replaces it) ──
    static void BuildSky()
    {
        // Cover full map width (x=-9 to x=192) and full height (y=-3 to y=22)
        MakeBg("Sky_Top", SKY_TOP, new Vector3(95, 12, 9), new Vector3(300, 50, 1), -14, 0.04f);
        MakeBg("Sky_Mid", SKY_MID, new Vector3(95,  8, 8), new Vector3(300, 36, 1), -13, 0.10f);
    }

    static void BuildMountains()
    {
        // Far dark mountains — extended to cover full x=-10 to x=195
        float[] fxs = { 0,14,28,42,56,70,84,98,112,128,142,156,170,185 };
        float[] fhs = { 8,10, 7, 9, 8,11, 7, 9,  8, 10,  7,  9,  8, 10 };
        float[] fws = { 9, 7,10, 8, 9, 7,10, 8,  9,  7, 10,  8,  9,  7 };
        for (int i = 0; i < fxs.Length; i++)
            MakeBg("Mtn_far_"+i, MTN_DARK,
                new Vector3(fxs[i], -3+fhs[i]*0.5f, 7),
                new Vector3(fws[i], fhs[i], 1), -12, 0.15f);

        // Near lighter mountains
        float[] nxs = { 5,18,33,48,62,78,93,108,122,136,150,165,180 };
        float[] nhs = { 5, 7, 6, 8, 5, 7, 6,  8,  5,  7,  6,  8,  5 };
        for (int i = 0; i < nxs.Length; i++)
            MakeBg("Mtn_near_"+i, MTN_MID,
                new Vector3(nxs[i], -3+nhs[i]*0.5f, 6),
                new Vector3(6, nhs[i], 1), -11, 0.22f);
    }

    static void BuildClouds()
    {
        // Low clouds (ground level area)
        float[] xs = { -4, 8, 20, 34, 48, 62, 76, 90, 105 };
        float[] ys = {  6, 8,  5,  7,  6,  8,  5,  7,   6 };
        float[] ws = {  7, 5,  8,  6,  7,  5,  8,  6,   5 };
        for (int i = 0; i < xs.Length; i++)
        {
            float x = xs[i], y = ys[i], w = ws[i];
            float p = 0.18f + i * 0.02f;
            Bg($"Cld{i}b", CLOUD_COL, new Vector3(x, y, 5),          new Vector3(w, 1.2f, 1),    -9, p);
            Bg($"Cld{i}L", CLOUD_COL, new Vector3(x-w*.22f,y+.7f,5), new Vector3(w*.38f,.95f,1), -9, p);
            Bg($"Cld{i}R", CLOUD_COL, new Vector3(x+w*.18f,y+.85f,5),new Vector3(w*.32f,.80f,1), -9, p);
        }

        // High clouds — visible in vertical climb (Z4) and sky highway (Z5) sections
        float[] hxs = { 100, 112, 124, 136, 148, 160, 174 };
        float[] hys = {  14,  18,  15,  20,  16,  19,  14 };
        float[] hws = {   5,   4,   6,   5,   4,   5,   6 };
        for (int i = 0; i < hxs.Length; i++)
        {
            float x = hxs[i], y = hys[i], w = hws[i];
            float p = 0.10f + i * 0.015f;
            Bg($"CldH{i}b", CLOUD_COL, new Vector3(x, y, 5),          new Vector3(w, 1.0f, 1),   -9, p);
            Bg($"CldH{i}L", CLOUD_COL, new Vector3(x-w*.22f,y+.6f,5), new Vector3(w*.35f,.8f,1), -9, p);
            Bg($"CldH{i}R", CLOUD_COL, new Vector3(x+w*.18f,y+.75f,5),new Vector3(w*.28f,.7f,1), -9, p);
        }

        // Stars — scattered across the sky section (x=115-165, y=12-21)
        for (int i = 0; i < 18; i++)
        {
            float sx = 115f + i * 3.0f;
            float sy = 12f + (i % 4) * 2.2f;
            Bg($"Star{i}", new Color(1,1,1,0.7f),
                new Vector3(sx, sy, 4.5f), new Vector3(0.18f, 0.18f, 1), -8, 0.08f);
        }
    }

    // ── TRACK ──────────────────────────────────────────────────
    static void BuildTrack()
    {
        // ════════════════════════════════════════════════════════
        // ZONE 1 — The Opener  (green, flat y=-3, 2 small gaps)
        // ════════════════════════════════════════════════════════
        Gnd("Gnd_Z1a", new Vector3(-9, -3, 0), new Vector3(13, 1, 1), Z1_GND);
        Spd("Spd_Z1",  new Vector3(-6, -2.65f, 0), new Vector3(3.5f, 0.22f, 1));
        Bnc("Bnc_Z1",  new Vector3(0.5f, -2.68f, 0), new Vector3(2.2f, 0.30f, 1));
        // Gap 1: x=4 to x=7
        Kz("KZ_Z1a",   new Vector3(5.5f, -8f, 0), new Vector3(5f, 5f, 1));
        Gnd("Gnd_Z1b", new Vector3(10, -3, 0), new Vector3(6, 1, 1), Z1_GND);
        // Gap 2: x=13 to x=17
        Kz("KZ_Z1b",   new Vector3(15, -8f, 0), new Vector3(6f, 5f, 1));
        Gnd("Gnd_Z1c", new Vector3(20, -3, 0), new Vector3(5, 1, 1), Z1_GND);
        CP("CP_1", new Vector3(19, 0, 0));

        // ════════════════════════════════════════════════════════
        // ZONE 2 — The Staircase UP  (platforms climb y=-3 → y=8.5)
        // ════════════════════════════════════════════════════════
        Mov("Mov_Z2entry", new Vector3(26, -1.5f, 0), new Vector3(3.2f, 0.4f, 1),
            PLAT_Z2, PLAT_Z2T, 2.0f, false);
        Plt("Plt_Z2a", new Vector3(31,   0.5f, 0), new Vector3(3.5f, 0.42f, 1), PLAT_Z2, PLAT_Z2T);
        Plt("Plt_Z2b", new Vector3(37,   3.0f, 0), new Vector3(3.0f, 0.42f, 1), PLAT_Z2, PLAT_Z2T);
        Spd("Spd_Z2b", new Vector3(37,   3.46f,0), new Vector3(2.5f, 0.22f, 1));
        Plt("Plt_Z2c", new Vector3(43,   5.5f, 0), new Vector3(3.0f, 0.42f, 1), PLAT_Z2, PLAT_Z2T);
        Mov("Mov_Z2top",new Vector3(48.5f,7.5f, 0), new Vector3(3.0f, 0.4f, 1),
            PLAT_Z2, PLAT_Z2T, 2.5f, false);
        // Elevated landing — top of staircase
        Gnd("Gnd_Z2top", new Vector3(57, 8.5f, 0), new Vector3(12, 1, 1), Z2_GND);
        Spd("Spd_Z2top", new Vector3(54.5f, 8.96f, 0), new Vector3(3.5f, 0.22f, 1));
        CP("CP_2", new Vector3(57, 10, 0));
        // Kill zone: falls during the Z2 ascent go to ground
        Kz("KZ_Z2", new Vector3(40, -8f, 0), new Vector3(40f, 5f, 1));

        // ════════════════════════════════════════════════════════
        // ZONE 3 — Elevated Void  (at altitude y=8.5, 20-unit gap)
        // ════════════════════════════════════════════════════════
        Gnd("Gnd_Z3a", new Vector3(66, 8.5f, 0), new Vector3(5, 1, 1), Z3_GND);
        Wrn("Wrn_Z3",  new Vector3(68.2f, 8.82f, 0), new Vector3(0.5f, 0.30f, 1));
        // *** BIG GAP: x=69 to x=89 (20 units!) at altitude ***
        Kz("KZ_Z3",    new Vector3(79, 3f, 0), new Vector3(26f, 8f, 1));
        Mov("Mov_Z3a",  new Vector3(72,   9.5f, 0), new Vector3(2.5f, 0.4f, 1),
            PLAT_Z3, PLAT_Z3T, 2.8f, false);
        Mov("Mov_Z3b",  new Vector3(77,  10.5f, 0), new Vector3(2.0f, 0.4f, 1),
            PLAT_Z3, PLAT_Z3T, 3.5f, false);
        Plt("Plt_Z3mid",new Vector3(81,   9.5f, 0), new Vector3(2.0f, 0.4f, 1),
            PLAT_Z3, PLAT_Z3T);
        Mov("Mov_Z3c",  new Vector3(85,  10.0f, 0), new Vector3(2.5f, 0.4f, 1),
            PLAT_Z3, PLAT_Z3T, 2.2f, true);
        Gnd("Gnd_Z3b",  new Vector3(93,   8.5f, 0), new Vector3(8, 1, 1), Z3_GND);
        Bnc("Bnc_Z3",   new Vector3(91,   8.82f,0), new Vector3(2.5f, 0.30f, 1));
        CP("CP_3", new Vector3(93, 10f, 0));

        // ════════════════════════════════════════════════════════
        // ZONE 4 — Vertical Climb  (zigzag UP: y=8.5 → y=21)
        //  Left platforms: Z4v1 (x≈100.5) and Z4v3 (x≈101)
        //  Right platforms: Z4v2 (x≈107) and Z4v4 (x≈107.5)
        //  Each step rises ~2.5 units — safely within single-jump reach
        // ════════════════════════════════════════════════════════
        Kz("KZ_Z4", new Vector3(107, 5f, 0), new Vector3(22f, 8f, 1));
        Plt("Plt_Z4v1", new Vector3(100.5f, 11.0f, 0), new Vector3(4f, 0.42f, 1), PLAT_Z4, PLAT_Z4T);
        Plt("Plt_Z4v2", new Vector3(107.0f, 13.5f, 0), new Vector3(4f, 0.42f, 1), PLAT_Z4, PLAT_Z4T);
        Plt("Plt_Z4v3", new Vector3(101.0f, 16.0f, 0), new Vector3(4f, 0.42f, 1), PLAT_Z4, PLAT_Z4T);
        Plt("Plt_Z4v4", new Vector3(107.5f, 18.5f, 0), new Vector3(4f, 0.42f, 1), PLAT_Z4, PLAT_Z4T);
        Gnd("Gnd_Z4top",new Vector3(106f,  21.0f, 0), new Vector3(14, 1, 1), Z4_GND);
        CP("CP_4", new Vector3(110, 22f, 0));

        // ════════════════════════════════════════════════════════
        // ZONE 5 — Sky Highway  (tight platforms at y=20.5–21)
        // ════════════════════════════════════════════════════════
        Kz("KZ_Z5", new Vector3(137, 10f, 0), new Vector3(50f, 10f, 1));
        Plt("Plt_Z5a",  new Vector3(119.5f, 20.5f, 0), new Vector3(5.0f, 0.42f, 1), PLAT_Z4, PLAT_Z4T);
        Mov("Mov_Z5a",  new Vector3(125.0f, 20.5f, 0), new Vector3(2.5f, 0.4f,  1),
            PLAT_Z4, PLAT_Z4T, 2.0f, false);
        Plt("Plt_Z5b",  new Vector3(129.5f, 21.0f, 0), new Vector3(3.0f, 0.42f, 1), PLAT_Z4, PLAT_Z4T);
        Plt("Plt_Z5c",  new Vector3(134.5f, 20.5f, 0), new Vector3(4.0f, 0.42f, 1), PLAT_Z4, PLAT_Z4T);
        Spd("Spd_Z5a",  new Vector3(134.5f, 20.96f,0), new Vector3(3.5f, 0.22f, 1));
        Mov("Mov_Z5b",  new Vector3(139.5f, 21.0f, 0), new Vector3(2.5f, 0.4f,  1),
            PLAT_Z4, PLAT_Z4T, 1.8f, true);
        Plt("Plt_Z5d",  new Vector3(144.0f, 21.0f, 0), new Vector3(4.0f, 0.42f, 1), PLAT_Z4, PLAT_Z4T);
        Bnc("Bnc_Z5",   new Vector3(145.0f, 21.32f,0), new Vector3(2.5f, 0.30f, 1));
        Gnd("Gnd_Z5end",new Vector3(153.0f, 20.5f, 0), new Vector3(8, 1, 1), Z5_GND);
        Spd("Spd_Z5b",  new Vector3(152.0f, 20.96f,0), new Vector3(3.5f, 0.22f, 1));
        CP("CP_5", new Vector3(155, 22f, 0));

        // ════════════════════════════════════════════════════════
        // ZONE 6 — Final Descent  (y=20.5 → y=-3, crimson staircase)
        //  Three descending platforms then a flat ground sprint to finish
        // ════════════════════════════════════════════════════════
        Kz("KZ_Z6", new Vector3(175f, -6f, 0), new Vector3(38f, 5f, 1));
        Plt("Plt_Z6a",  new Vector3(161.0f, 16.0f, 0), new Vector3(6f, 0.42f, 1), PLAT_Z6, PLAT_Z6T);
        Spd("Spd_Z6a",  new Vector3(161.0f, 16.46f,0), new Vector3(5f, 0.22f, 1));
        Plt("Plt_Z6b",  new Vector3(169.5f, 11.0f, 0), new Vector3(5f, 0.42f, 1), PLAT_Z6, PLAT_Z6T);
        Spd("Spd_Z6b",  new Vector3(169.5f, 11.46f,0), new Vector3(4f, 0.22f, 1));
        Plt("Plt_Z6c",  new Vector3(176.5f,  6.0f, 0), new Vector3(5f, 0.42f, 1), PLAT_Z6, PLAT_Z6T);
        Spd("Spd_Z6c",  new Vector3(176.5f,  6.46f,0), new Vector3(4f, 0.22f, 1));
        Gnd("Gnd_Z6",   new Vector3(186.0f, -3.0f, 0), new Vector3(14, 1, 1), Z6_GND);
        Spd("Spd_Z6d",  new Vector3(183.5f, -2.65f,0), new Vector3(3.5f, 0.22f, 1));
        Spd("Spd_Z6e",  new Vector3(187.5f, -2.65f,0), new Vector3(3.5f, 0.22f, 1));

        // Finish line — tall enough to catch players at all y levels
        var fl = new GameObject("Fin");
        fl.transform.position   = new Vector3(192f, 0, 0);
        fl.transform.localScale = new Vector3(0.5f, 12f, 1f);
        fl.AddComponent<SpriteRenderer>().sprite = MakeChecker();
        fl.GetComponent<SpriteRenderer>().sortingOrder = 3;
        var flc = fl.AddComponent<BoxCollider2D>();
        flc.isTrigger = true;
        fl.AddComponent<FinishLine>();
    }

    // ── Waypoints ──────────────────────────────────────────────
    static void BuildWaypoints()
    {
        var go = new GameObject("Waypoints");
        var wp = go.AddComponent<WaypointPath>();
        wp.points = new Vector3[]
        {
            // Z1 — flat ground y=-3
            new Vector3(-12,    -2,    0),
            new Vector3( -4,    -2,    0),
            new Vector3(  4,     0.5f, 0), // jump over gap 1
            new Vector3(  9,    -2,    0),
            new Vector3( 14,     0.5f, 0), // jump over gap 2
            new Vector3( 20,    -2,    0),

            // Z2 — ascending staircase (y=-3 → y=8.5)
            new Vector3( 26,    -1.1f, 0), // Mov_Z2entry
            new Vector3( 31,     0.9f, 0), // Plt_Z2a
            new Vector3( 37,     3.4f, 0), // Plt_Z2b
            new Vector3( 43,     5.9f, 0), // Plt_Z2c
            new Vector3( 48.5f,  7.9f, 0), // Mov_Z2top
            new Vector3( 56,     9.0f, 0), // Gnd_Z2top (y=8.5)

            // Z3 — elevated void crossing (altitude y=8.5)
            new Vector3( 65,     9.0f, 0), // Z3 ledge approach
            new Vector3( 72,    10.0f, 0), // Mov_Z3a
            new Vector3( 77,    11.0f, 0), // Mov_Z3b
            new Vector3( 81,    10.0f, 0), // Plt_Z3mid
            new Vector3( 85,    10.4f, 0), // Mov_Z3c (vertical)
            new Vector3( 92,     9.0f, 0), // Gnd_Z3b landing

            // Z4 — vertical climb (y=8.5 → y=21), zigzag left/right
            new Vector3(100.5f, 11.4f, 0), // Plt_Z4v1 (left)
            new Vector3(107.0f, 13.9f, 0), // Plt_Z4v2 (right)
            new Vector3(101.0f, 16.4f, 0), // Plt_Z4v3 (left)
            new Vector3(107.5f, 18.9f, 0), // Plt_Z4v4 (right)
            new Vector3(106.0f, 21.4f, 0), // Gnd_Z4top

            // Z5 — sky highway (y=20.5–21)
            new Vector3(119.5f, 21.0f, 0), // Plt_Z5a
            new Vector3(125.0f, 21.0f, 0), // Mov_Z5a
            new Vector3(129.5f, 21.4f, 0), // Plt_Z5b
            new Vector3(134.5f, 21.0f, 0), // Plt_Z5c
            new Vector3(139.5f, 21.4f, 0), // Mov_Z5b
            new Vector3(144.0f, 21.4f, 0), // Plt_Z5d
            new Vector3(153.0f, 21.0f, 0), // Gnd_Z5end

            // Z6 — descent (y=20.5 → y=-3) + final sprint
            new Vector3(161.0f, 16.4f, 0), // Plt_Z6a
            new Vector3(169.5f, 11.4f, 0), // Plt_Z6b
            new Vector3(176.5f,  6.4f, 0), // Plt_Z6c
            new Vector3(184.0f, -2.0f, 0), // Gnd_Z6
            new Vector3(190.0f, -2.0f, 0), // near finish
            new Vector3(192.0f, -2.0f, 0), // finish line
        };
    }

    // ── Players ────────────────────────────────────────────────
    static int _charIdx;   // cycles character sets across player/bot slots

    static void SpawnPlayers()
    {
        _charIdx = 0;
        // M4 (Kris 00:49, Match 2.0): a match is 32 racers — the player + 31 bots (32 → 16 → 8 → 4 → 1)
        const int BOTS = 31;
        var cols = new Color[BOTS];
        for (int i = 0; i < BOTS; i++) cols[i] = Color.HSVToRGB((i * 0.618034f) % 1f, 0.75f, 0.95f);

        var botSlots = new List<GameObject>();

        for (int i = 0; i < BOTS; i++)
        {
            var bot = MakeChar("Bot_"+(i+1), new Vector3(-14f+i*0.4f,-1.5f,0), cols[i], false);

            // Floating name tag (top-level, follows bot in world space)
            // Name = "NTag_" + bot.name so runtime Start() can resolve by convention
            var ntagGO = new GameObject("NTag_" + bot.name);
            ntagGO.transform.position = bot.transform.position + new Vector3(0, -0.9f, -0.1f);
            var ntm = ntagGO.AddComponent<TextMesh>();
            ntm.text = "Bot "+(i+1);
            ntm.fontSize = 32;
            ntm.characterSize = 0.10f;
            ntm.anchor = TextAnchor.MiddleCenter;
            ntm.alignment = TextAlignment.Center;
            ntm.color = cols[i];
            var nmr = ntagGO.GetComponent<MeshRenderer>();
            if (nmr) nmr.sortingOrder = 5;
            var npnt = ntagGO.AddComponent<PlayerNameTag>();
            npnt.InitFollow(bot.transform);

            // AI component
            var ai = bot.AddComponent<AIPlayer>();
            ai.groundLayer = LayerMask.GetMask("Ground");
            ai.canMove = false;
            // (audit 2026-12-22: PlayerTrail copied the invisible root box → 10 invisible quads per racer; removed)

            // Pre-add PlayerController (disabled) so a joining client can take over this slot
            var bpc = bot.AddComponent<PlayerController>();
            var bgc = new GameObject("GroundCheck");
            bgc.transform.SetParent(bot.transform);
            bgc.transform.localPosition = new Vector3(0, -0.55f, 0);
            bpc.groundCheck = bgc.transform;
            bpc.groundLayer = LayerMask.GetMask("Ground");
            bpc.canControl  = false;
            bpc.enabled     = false;  // only enabled when a human takes this slot

            // Network sync
            bot.AddComponent<NetworkObject>();
            bot.AddComponent<NetworkSync>();

            botSlots.Add(bot);
        }

        // Host's own player
        var player = MakeChar("Player", new Vector3(-13.5f,-1.5f,0), new Color(.20f,.55f,1f), true);

        // Floating name tag for host
        var pntagGO = new GameObject("NTag_Player");
        pntagGO.transform.position = player.transform.position + new Vector3(0, -0.9f, -0.1f);
        var ptm = pntagGO.AddComponent<TextMesh>();
        ptm.text = "";  // filled at runtime by NetworkLobbyManager
        ptm.fontSize = 32;
        ptm.characterSize = 0.10f;
        ptm.anchor = TextAnchor.MiddleCenter;
        ptm.alignment = TextAlignment.Center;
        ptm.color = new Color(.20f, .55f, 1f);
        var pmr = pntagGO.GetComponent<MeshRenderer>();
        if (pmr) pmr.sortingOrder = 5;
        var ppnt = pntagGO.AddComponent<PlayerNameTag>();
        ppnt.InitFollow(player.transform);
        var pc = player.AddComponent<PlayerController>();
        var gc = new GameObject("GroundCheck");
        gc.transform.SetParent(player.transform);
        gc.transform.localPosition = new Vector3(0,-0.55f,0);
        pc.groundCheck = gc.transform;
        pc.groundLayer = LayerMask.GetMask("Ground");
        pc.canControl = false;
        // (audit 2026-12-22: PlayerTrail removed — it only ever drew the invisible root box)
        player.AddComponent<NetworkObject>();
        var hostSync = player.AddComponent<NetworkSync>();

        var cf = Camera.main?.GetComponent<CameraFollow>();
        if (cf) cf.target = player.transform;

        // Tell NetworkLobbyManager about the available bot slots
        // (called after NetworkManager is created in CreateManagers)
        // We store them in a static list picked up later
        _pendingBotSlots = botSlots;
        _hostSync = hostSync;
    }

    // Temporary storage so CreateManagers can register slots with NetworkLobbyManager
    static List<GameObject> _pendingBotSlots;
    static NetworkSync      _hostSync;

    static GameObject MakeChar(string name, Vector3 pos, Color color, bool isHuman)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(0.88f, 1.38f, 1f);
        go.layer = playerLayer;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = WhiteSprite();
        sr.color  = color;
        sr.sortingOrder = 2;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.gravityScale = 3.6f;
        var col = go.AddComponent<BoxCollider2D>();
        // Zero friction — prevents player from sticking to walls instead of sliding
        var mat = new PhysicsMaterial2D("PlayerMat");
        mat.friction   = 0f;
        mat.bounciness = 0f;
        col.sharedMaterial = mat;
        var rp = go.AddComponent<RacePlayer>();
        rp.isHuman = isHuman;
        // VISUAL: pixel-art character (run-cycle sprite) from Kris's art. Added AFTER the
        // BoxCollider2D so the collider stays sized to the 1x1 white sprite (gameplay unchanged).
        // Each slot gets one of the 5 character sets, cycling.
        var cr = go.AddComponent<CharacterRunner>();
        cr.setIndex = _charIdx++;
        return go;
    }

    // ── Managers ───────────────────────────────────────────────
    static void CreateManagers()
    {
        new GameObject("LocalizationManager").AddComponent<LocalizationManager>();

        var rm = new GameObject("RaceManager");
        var r = rm.AddComponent<RaceManager>();
        r.roundDuration = 75f;
        r.eliminatePerRound = 2;
        var sm = new GameObject("ScoreManager");
        sm.AddComponent<ScoreManager>();
        var dm = new GameObject("DifficultyManager");
        dm.AddComponent<DifficultyManager>();
        var mm = new GameObject("MainMenuManager");
        mm.AddComponent<MainMenuManager>();
        var gs = new GameObject("GameSettings");
        gs.AddComponent<GameSettings>();
        new GameObject("WorldThemeManager").AddComponent<WorldThemeManager>();
        var pm = new GameObject("PauseManager");
        pm.AddComponent<PauseManager>();

        // Elegant intro overlay — self-contained, plays once per session.
        new GameObject("GooberIntro").AddComponent<SplashController>();

        // ── NetworkManager (Unity NGO) ──────────────────────────────────────
        var nmGO = new GameObject("NetworkManager");
        var nm   = nmGO.AddComponent<NetworkManager>();
        var utp  = nmGO.AddComponent<UnityTransport>();
        nm.NetworkConfig = new Unity.Netcode.NetworkConfig
        {
            NetworkTransport = utp,
            TickRate         = 30,
        };
        // NetworkLobbyManager needs its OWN GameObject + NetworkObject
        // (NetworkBehaviour components must NOT live on the NetworkManager object)
        var discGO = new GameObject("LanDiscovery");
        discGO.AddComponent<LanDiscovery>();

        var lobbyGO = new GameObject("NetworkLobbyManager");
        lobbyGO.AddComponent<NetworkObject>();
        var lobby = lobbyGO.AddComponent<NetworkLobbyManager>();

        // Register bot slots (created by SpawnPlayers before CreateManagers runs)
        if (_pendingBotSlots != null)
        {
            lobby.RegisterBotSlots(_pendingBotSlots);
            _pendingBotSlots = null;
        }
        _hostSync = null;
    }

    // ── UI ─────────────────────────────────────────────────────
    static void CreateUI()
    {
        // EventSystem is required for Button clicks — create it if missing
        if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            // Project uses New Input System — must use InputSystemUIInputModule, not StandaloneInputModule
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        var cgo = new GameObject("GameCanvas");
        var canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var sc = cgo.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        // 0.5 = balance width/height so a portrait phone isn't absurdly stretched
        // (match=0 made the UI a tiny strip in a huge empty vertical canvas).
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        // Game is landscape-only: match HEIGHT (1.0) so the full 1080-tall UI always fits
        // vertically and nothing (bars, buttons, panels) clips off the top/bottom on wide phones.
        sc.matchWidthOrHeight = 1.0f;
        cgo.AddComponent<GraphicRaycaster>();

        // MenuAnimator lives on the canvas so it can run coroutines on panels
        cgo.AddComponent<MenuAnimator>();

        var ui = cgo.AddComponent<UIManager>();

        // HUD lives under one root so it can be hidden in the menu and shown only in-game
        var hudRoot = new GameObject("HudRoot", typeof(RectTransform));
        hudRoot.transform.SetParent(cgo.transform, false);
        var hudRt = hudRoot.GetComponent<RectTransform>();
        hudRt.anchorMin = Vector2.zero; hudRt.anchorMax = Vector2.one;
        hudRt.offsetMin = hudRt.offsetMax = Vector2.zero;
        ui.hudRoot = hudRoot;

        // HUD pills — dark chips floating in corners, accent left stripe
        // (top-left x=110 leaves room for the round pause button of TouchControlsOverlay)
        // Menu-kit HUD: one glass strip top-centre (ROUND · TIMER · PLAYERS), big PLACE badge top-right,
        // and a race track bar under the strip (start → flag, a dot per racer, YOU in pink).
        var SAKURA = new Color(0.93f,0.20f,0.45f,1f);
        var MUTED  = new Color(0.45f,0.32f,0.60f,1f);
        ui.roundText       = HudChip(hudRoot.transform,"Round","Round 1",
            new Vector2(.5f,1), new Vector2(-250,-14), new Vector2(220,58), 28, MUTED);
        ui.timerText       = HudChip(hudRoot.transform,"Timer","1:15",
            new Vector2(.5f,1), new Vector2(0,-10), new Vector2(200,66), 40, SAKURA);
        ui.playerCountText = HudChip(hudRoot.transform,"Players","Players:8",
            new Vector2(.5f,1), new Vector2(250,-14), new Vector2(220,58), 28, MUTED);
        ui.positionText    = HudChip(hudRoot.transform,"Pos","1st",
            new Vector2(1,1), new Vector2(-18,-14), new Vector2(190,92), 50, SAKURA);
        if (false)   // Kris: no progress bar
        {
            var tr = new GameObject("RaceTrack", typeof(RectTransform), typeof(Image));
            tr.transform.SetParent(hudRoot.transform, false);
            var ti = tr.GetComponent<Image>(); ti.sprite = RoundSprite(); ti.type = Image.Type.Sliced;
            ti.color = new Color(0.07f,0.05f,0.15f,0.70f); ti.raycastTarget = false;
            var trt = tr.GetComponent<RectTransform>(); trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(.5f,1);
            trt.anchoredPosition = new Vector2(0,-92); trt.sizeDelta = new Vector2(720,14);
            var flag = T(tr.transform,"Flag","FINISH",new Vector2(1f,.5f),new Vector2(66,0),new Vector2(100,30),20,TextAnchor.MiddleLeft);
            flag.color = UI_GOLD; flag.fontStyle = FontStyle.Normal; flag.raycastTarget = false;
            var start = new GameObject("StartTick", typeof(RectTransform), typeof(Image)); start.transform.SetParent(tr.transform,false);
            start.GetComponent<Image>().color = new Color(1,1,1,0.5f); start.GetComponent<Image>().raycastTarget = false;
            var srt = start.GetComponent<RectTransform>(); srt.anchorMin = srt.anchorMax = new Vector2(0,.5f); srt.sizeDelta = new Vector2(4,26);
            var end = new GameObject("EndTick", typeof(RectTransform), typeof(Image)); end.transform.SetParent(tr.transform,false);
            end.GetComponent<Image>().color = UI_GOLD; end.GetComponent<Image>().raycastTarget = false;
            var ert = end.GetComponent<RectTransform>(); ert.anchorMin = ert.anchorMax = new Vector2(1,.5f); ert.sizeDelta = new Vector2(6,30);
            var rpb = tr.AddComponent<RaceProgressBar>(); rpb.track = trt;
        }
        hudRoot.SetActive(false);   // hidden until a race begins

                // M22 (Kris 13:26/13:37): compact 3-2-1 high up, NO full-screen dim — the racers on their pods stay visible
        var cdp = Pan(cgo.transform,"CDP", new Color(0f,0f,0f,0f), Vector2.zero, Vector2.one);
        cdp.GetComponent<Image>().raycastTarget = false;
        var cdT = T(cdp.transform,"CDT","3", new Vector2(.5f,.76f), Vector2.zero, new Vector2(360,240), 84, TextAnchor.MiddleCenter);
        ui.countdownPanel = cdp;
        cdT.color = UI_TEXT_PRI;
        var cdOl = cdT.gameObject.AddComponent<Outline>();
        cdOl.effectColor = K_INK; cdOl.effectDistance = new Vector2(4,-4);
        var cdSh = cdT.gameObject.AddComponent<Shadow>();
        cdSh.effectColor = K_DROP; cdSh.effectDistance = new Vector2(0,-7);
        ui.countdownText = cdT;
        cdp.SetActive(false);

        // Message banner — floating card at center
        var mp = Pan(cgo.transform,"MsgP", UI_BG_CARD, new Vector2(.5f,.5f), new Vector2(.5f,.5f));
        var mpRt = mp.GetComponent<RectTransform>();
        mpRt.sizeDelta = new Vector2(700,100);
        // Accent stripe at top of message
        var msgLine = Pan(mp.transform,"MsgLine", UI_ACCENT, new Vector2(.5f,1f), new Vector2(1f,1f));
        msgLine.GetComponent<RectTransform>().sizeDelta = new Vector2(700,3);
        msgLine.GetComponent<RectTransform>().anchoredPosition = Vector2.zero;
        // Left glow bar
        var msgBar = Pan(mp.transform,"MsgBar", new Color(UI_ACCENT.r,UI_ACCENT.g,UI_ACCENT.b,0.6f),
                         new Vector2(0,0), new Vector2(0,1));
        var mbRt = msgBar.GetComponent<RectTransform>();
        mbRt.offsetMin = Vector2.zero; mbRt.offsetMax = new Vector2(4,0);
        ui.messagePanel = mp;
        ui.messageText = T(mp.transform,"MsgT","", new Vector2(.5f,.5f), Vector2.zero, new Vector2(660,90), 48, TextAnchor.MiddleCenter);
        ui.messageText.color = UI_TEXT_PRI;
        ui.messageText.GetComponent<RectTransform>().anchoredPosition = Vector2.zero;
        mp.SetActive(false);

        // ── Difficulty selection panel ──────────────────────────
        ui.difficultyPanel = BuildDifficultyPanel(cgo.transform);
        ui.difficultyPanel.SetActive(false);

        // ── Main menu ───────────────────────────────────────────
        ui.mainMenuPanel = BuildMainMenuPanelV2(cgo.transform);
        ui.mainMenuPanel.SetActive(false); // shown by RaceManager.FindPlayers()

        ui.charSelectPanel = BuildCharSelectPanel(cgo.transform);
        ui.charSelectPanel.SetActive(false);
        ui.recordsPanel = BuildRecordsPanel(cgo.transform);
        ui.recordsPanel.SetActive(false);

        // ── Settings panel ──────────────────────────────────────
        ui.settingsPanel = BuildSettingsPanel(cgo.transform);
        ui.settingsPanel.SetActive(false);

        // ── End screen ──────────────────────────────────────────
        var (endPanel, endTitle, endSub) = BuildEndPanel(cgo.transform);
        ui.endPanel     = endPanel;
        ui.endTitleText = endTitle;
        ui.endSubText   = endSub;
        endPanel.SetActive(false);

        // ── Pause menu ──────────────────────────────────────────
        ui.pausePanel = BuildPausePanel(cgo.transform);
        ui.pausePanel.SetActive(false);

        // ── Lobby panel ─────────────────────────────────────────
        ui.lobbyPanel = BuildLobbyPanel(cgo.transform);
        ui.lobbyPanel.SetActive(false);

        // ── Loading screen (covers the menu→game transition) ─────
        ui.loadingPanel = BuildLoadingPanel(cgo.transform);
        ui.loadingPanel.SetActive(false);

        // ── Onboarding / splash screen ───────────────────────────
        BuildOnboardingPanel(cgo.transform);

        // ── Pixel-art night-town background (behind every panel) ──
        BuildMenuBackground(cgo.transform);

        // ── Wire localization keys to all static UI texts ────────
        PostLocalize(cgo.transform);

        // ── Touch controls (on-screen buttons for iOS/iPad) ──────
        var tcGO = new GameObject("TouchControls");
        tcGO.AddComponent<TouchControlsOverlay>();

        // ── Debug overlay — top-left corner HUD (` to toggle) ────
        // Off by default (it cluttered the mobile screen); GameSettings/backtick re-enables.
        var dbgGO = new GameObject("DebugOverlay");
        dbgGO.AddComponent<DebugOverlay>();
        dbgGO.SetActive(false);
    }

    // Full-screen pixel-art night-town background, covering the screen without
    // distortion (EnvelopeParent), with a soft dark scrim for text readability.
    // Pushed behind all panels; the menu/onboarding panels are semi-transparent
    // so it shows through.
    static void BuildMenuBackground(Transform canvasRoot)
    {
        // LOBBY ≠ GAME (Kris): the menu is a rooftop terrace over the city (from his reference);
        // the race keeps the riverside night town.
        var tex = Resources.Load<Texture2D>("Backgrounds/lobby_shrine");   // Kris picked "9 shrine stage" 2026-12-22; old: lobby_terrace

        var bgGO = new GameObject("MenuBackground", typeof(RectTransform), typeof(RawImage));
        bgGO.transform.SetParent(canvasRoot, false);
        var rt = bgGO.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot     = new Vector2(0.5f, 0.5f);
        var raw = bgGO.GetComponent<RawImage>();
        if (tex != null) tex.filterMode = FilterMode.Bilinear;   // painted, upscaled → smooth
        raw.texture = tex;
        raw.raycastTarget = false;
        var arf = bgGO.AddComponent<AspectRatioFitter>();
        arf.aspectMode  = AspectRatioFitter.AspectMode.EnvelopeParent;
        arf.aspectRatio = (tex != null && tex.height > 0) ? (float)tex.width / tex.height : 1.777f;

        // Dark scrim above the image, below the panels.
        var scrim = Pan(canvasRoot, "BgScrim", new Color(0.02f, 0.03f, 0.08f, 0.18f),
                        Vector2.zero, Vector2.one);
        scrim.GetComponent<Image>().raycastTarget = false;

        // Show the backdrop only while a menu is up (hidden during the race so the
        // game world is visible instead of being covered by this full-screen image).
        var backdrop = bgGO.AddComponent<MenuBackdrop>();
        backdrop.image = raw;
        backdrop.scrim = scrim.GetComponent<Image>();

        // Order: background at very back, scrim just above it, panels on top.
        bgGO.transform.SetAsFirstSibling();   // index 0
        scrim.transform.SetSiblingIndex(1);   // index 1
    }

    // SAKURA DASH styled logo (cream + outline, pre-rendered PNG) as a title image.
    static void AddLogo(Transform parent, Vector2 anchor, Vector2 anchoredPos, float width, string res = "UI/sakura_logo2")
    {
        var tex = Resources.Load<Texture2D>(res);
        float aspect = (tex != null && tex.height > 0) ? (float)tex.width / tex.height : 2.076f;
        var go = new GameObject("GameLogo", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(width, width / aspect);
        var raw = go.GetComponent<RawImage>();
        raw.texture = tex; raw.raycastTarget = false;
    }

    // ── Attach LocalizedText to all static UI strings ──────────
    static void PostLocalize(Transform canvasRoot)
    {
        // Map: gameObject name → localization key
        var nameMap = new System.Collections.Generic.Dictionary<string, string>
        {
            // Main menu
            { "MM_Sub",              "menu.subtitle"    },
            { "MM_Play_Lbl",         "menu.play"        },
            { "MM_Multi_Lbl",        "menu.multiplayer" },
            { "ST_TouchLayout_Lbl",  "settings.touchlayout" },
            { "ST_Reset_Lbl",        "settings.reset" },
            { "ST_Tab_GAMEPLAY_Lbl", "settings.gameplay" },
            { "ST_Tab_CONTROLS_Lbl", "settings.controls" },
            { "ST_Tab_GRAPHICS_Lbl", "settings.graphics" },
            { "ST_Tab_PLAYER_Lbl",   "settings.player" },
            { "SR_Your Color",       "settings.color" },
            { "MM_Heroes_Lbl",       "menu.heroes"      },
            { "MM_Maps_Lbl",         "menu.maps"        },
            { "MM_Records_Lbl",      "menu.records"     },
            { "MM_Settings_Lbl",     "menu.settings"    },
            // Settings
            { "ST_Title",            "settings.title"   },
            { "ST_Sub",              "settings.subtitle"},
            { "ST_Back_Lbl",         "settings.back"    },
            { "SR_Quality",          "settings.quality" },
            { "SR_Round Time",       "settings.roundtime"},
            { "SR_Bots Out / Round", "settings.elim"    },
            { "SR_Camera Shake",     "settings.shake"   },
            { "SR_Player Trails",    "settings.trails"  },
            { "SR_Debug Overlay",    "settings.debug"   },
            { "SR_Language",         "settings.language"},
            // Section headers (named "SH_<text>")
            { "SH_D I S P L A Y",         "settings.display"   },
            { "SH_G A M E P L A Y",        "settings.gameplay"  },
            { "SH_E X P E R I E N C E",   "settings.experience"},
            // Difficulty
            { "DiffSub",             "diff.select"      },
            // End screen
            { "EP_Again_Lbl",        "end.playagain"    },
            { "EP_Menu_Lbl",         "end.mainmenu"     },
            // Pause
            { "PAU_Title",           "pause.title"      },
            { "PAU_Resume_Lbl",      "pause.resume"     },
            { "PAU_Restart_Lbl",     "pause.restart"    },
            { "PAU_Menu_Lbl",        "pause.mainmenu"   },
            // Lobby
            { "LP_Title",            "lobby.title"      },
            { "LP_Sub",              "lobby.subtitle"   },
            { "LP_ConnHdr",          "lobby.connecthdr" },
            { "LP_Host_Lbl",         "lobby.host"       },
            { "LP_IpLbl",            "lobby.iplabel"    },
            { "LP_Join_Lbl",         "lobby.join"       },
            { "LP_ConnBack_Lbl",     "lobby.back"       },
            { "LP_RoomHdr",          "lobby.roomhdr"    },
            { "LP_ToggleBots_Lbl",   "lobby.togglebots" },
            { "LP_Start_Lbl",        "lobby.start"      },
            { "LP_RoomBack_Lbl",     "lobby.leave"      },
        };

        // Difficulty button descriptions, keyed by "parentName/childName"
        var parentChildMap = new System.Collections.Generic.Dictionary<string, string>
        {
            { "DiffBtn_EASY/D1",   "diff.easy.d1"   },
            { "DiffBtn_EASY/D2",   "diff.easy.d2"   },
            { "DiffBtn_NORMAL/D1", "diff.normal.d1" },
            { "DiffBtn_NORMAL/D2", "diff.normal.d2" },
            { "DiffBtn_HARD/D1",   "diff.hard.d1"   },
            { "DiffBtn_HARD/D2",   "diff.hard.d2"   },
            { "DiffBtn_ULTRA/D1",  "diff.ultra.d1"  },
            { "DiffBtn_ULTRA/D2",  "diff.ultra.d2"  },
        };

        foreach (var t in canvasRoot.GetComponentsInChildren<Text>(true))
        {
            string n = t.gameObject.name;

            if (nameMap.TryGetValue(n, out var key))
            {
                var lt = t.gameObject.AddComponent<LocalizedText>();
                lt.key = key;
                continue;
            }

            var parent = t.transform.parent;
            if (parent != null)
            {
                string pc = parent.gameObject.name + "/" + n;
                if (parentChildMap.TryGetValue(pc, out var pcKey))
                {
                    var lt = t.gameObject.AddComponent<LocalizedText>();
                    lt.key = pcKey;
                }
            }
        }
    }

    static GameObject BuildDifficultyPanel(Transform canvasRoot)
    {
        var panel = Pan(canvasRoot, "DiffPanel", K_SCRIM, Vector2.zero, Vector2.one);


        KitTitle(panel.transform, "DiffSub", "SELECT DIFFICULTY", -36, 64);   // name kept for PostLocalize
        KitSub(panel.transform, "DiffHint", "How good are the bots?", -122);

        // 4 difficulty cards: AI-generated sakura card frames (Resources/UI/card_<key>, 560x830, 9-sliced)
        // + REN in a pose that matches the difficulty. Object names (DiffBtn_*/D1/D2) are kept for PostLocalize.
        var defs = new (int idx, string name, string key, string pose, Color accent, int pips, string d1, string d2)[]
        {
            (0,"EASY",   "easy",   "idle",        UI_GREEN,  1, "Beginner bots",  "Fall off, get stuck"),
            (1,"NORMAL", "normal", "run_a",       UI_ACCENT, 2, "Balanced race",  "Fair fight, small slips"),
            (2,"HARD",   "hard",   "dash",        UI_ORANGE, 3, "Sharp bots",     "Rarely miss, read gaps"),
            (3,"ULTRA",  "ultra",  "double_jump", UI_RED,    4, "Flawless pros",  "Never fail, every shortcut"),
        };

        const float CW = 380f, CH = 563f, CGAP = 34f;
        float x0 = -(1.5f * CW + 1.5f * CGAP);   // centre x of the leftmost card
        for (int i = 0; i < defs.Length; i++)
        {
            var d = defs[i];
            var pos = new Vector2(x0 + i * (CW + CGAP), -78f);

            var btnGO = new GameObject("DiffBtn_"+d.name);
            btnGO.transform.SetParent(panel.transform,false);
            var img = btnGO.AddComponent<UnityEngine.UI.Image>();
            var cardSp = CardSprite(d.key);
            if (cardSp != null) { img.sprite = cardSp; img.type = UnityEngine.UI.Image.Type.Sliced; img.color = Color.white; }
            else { img.sprite = RoundSprite(); img.type = UnityEngine.UI.Image.Type.Sliced; img.color = UI_BG_CARD; }
            var btn = btnGO.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            var cols = btn.colors;
            cols.normalColor      = new Color(0.90f,0.90f,0.90f,1f);
            cols.highlightedColor = Color.white;
            cols.selectedColor    = Color.white;
            cols.pressedColor     = new Color(0.70f,0.70f,0.70f,1f);
            cols.fadeDuration     = 0.08f;
            btn.colors = cols;
            btnGO.AddComponent<ButtonHover>();
            var brt = btnGO.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f,0.5f);
            brt.anchoredPosition = pos; brt.sizeDelta = new Vector2(CW, CH);

            // Title (below the frame's header strip), accent-coloured outline
            var tn = T(btnGO.transform,"BtnTitle",d.name,
                       new Vector2(0.5f,1f), new Vector2(0,-46), new Vector2(CW-20,72), 56, TextAnchor.MiddleCenter);
            tn.fontStyle = FontStyle.Bold; tn.color = Color.white;
            tn.verticalOverflow = VerticalWrapMode.Overflow; tn.horizontalOverflow = HorizontalWrapMode.Overflow;
            var tOl = tn.gameObject.AddComponent<Outline>();
            tOl.effectColor = new Color(d.accent.r*0.55f,d.accent.g*0.55f,d.accent.b*0.55f,1f); tOl.effectDistance = new Vector2(3,-3);

            // Difficulty pips (filled up to this level)
            for (int p = 0; p < 4; p++)
            {
                var pip = new GameObject("Pip"+p); pip.transform.SetParent(btnGO.transform,false);
                var pipImg = pip.AddComponent<UnityEngine.UI.Image>();
                pipImg.sprite = RoundSprite(); pipImg.type = UnityEngine.UI.Image.Type.Sliced; pipImg.raycastTarget = false;
                pipImg.color = p < d.pips ? d.accent : new Color(1,1,1,0.16f);
                var prt = pip.GetComponent<RectTransform>();
                prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f,1f);
                prt.sizeDelta = new Vector2(48,14);
                prt.anchoredPosition = new Vector2((p-1.5f)*60f, -126f);
            }

            // REN pose (soft accent glow behind it)
            var glow = new GameObject("PoseGlow"); glow.transform.SetParent(btnGO.transform,false);
            var gImg = glow.AddComponent<UnityEngine.UI.Image>(); gImg.sprite = Disc(); gImg.raycastTarget = false;
            gImg.color = new Color(d.accent.r,d.accent.g,d.accent.b,0.35f);
            var glrt = glow.GetComponent<RectTransform>();
            glrt.anchorMin = glrt.anchorMax = glrt.pivot = new Vector2(0.5f,0.5f);
            glrt.anchoredPosition = new Vector2(0,10); glrt.sizeDelta = new Vector2(300,300);

            var poseTex = Resources.Load<Texture2D>("Characters/ren_"+d.pose);
            if (poseTex != null)
            {
                var pose = new GameObject("Pose", typeof(RectTransform), typeof(RawImage));
                pose.transform.SetParent(btnGO.transform,false);
                var pr = pose.GetComponent<RawImage>(); pr.texture = poseTex; pr.raycastTarget = false;
                float box = 230f, s = box / Mathf.Max(poseTex.width, poseTex.height);
                var prt2 = pose.GetComponent<RectTransform>();
                prt2.anchorMin = prt2.anchorMax = prt2.pivot = new Vector2(0.5f,0.5f);
                prt2.anchoredPosition = new Vector2(0,10); prt2.sizeDelta = new Vector2(poseTex.width*s, poseTex.height*s);
            }

            // Description lines (bottom of the card)
            var d1T = T(btnGO.transform,"D1",d.d1,
                        new Vector2(0.5f,0f), new Vector2(0,108), new Vector2(CW-40,44), 32, TextAnchor.MiddleCenter);
            d1T.color = Color.white; d1T.fontStyle = FontStyle.Bold;
            d1T.resizeTextForBestFit = true; d1T.resizeTextMinSize = 20; d1T.resizeTextMaxSize = 32;
            d1T.horizontalOverflow = HorizontalWrapMode.Wrap; d1T.verticalOverflow = VerticalWrapMode.Truncate;

            var d2T = T(btnGO.transform,"D2",d.d2,
                        new Vector2(0.5f,0f), new Vector2(0,56), new Vector2(CW-40,40), 23, TextAnchor.MiddleCenter);
            d2T.color = new Color(d.accent.r*0.5f+0.5f, d.accent.g*0.5f+0.5f, d.accent.b*0.5f+0.5f, 0.9f); d2T.fontStyle = FontStyle.Normal;
            d2T.resizeTextForBestFit = true; d2T.resizeTextMinSize = 16; d2T.resizeTextMaxSize = 23;
            d2T.horizontalOverflow = HorizontalWrapMode.Wrap; d2T.verticalOverflow = VerticalWrapMode.Truncate;

            var db = btnGO.AddComponent<DifficultyButton>();
            db.diffIndex = d.idx;
        }

        KitBack(panel.transform, "DiffBack", MenuButton.Action.DifficultyBack);

        return panel;
    }

    // ── Main Menu Panel ────────────────────────────────────────
    static GameObject BuildMainMenuPanel(Transform root)
    {
        // Semi-transparent so the pixel-art night-town background shows through.
        var panel = Pan(root, "MainMenuPanel", new Color(0.00f, 0.02f, 0.06f, 0.34f), Vector2.zero, Vector2.one);

        // Vignette — radial darkness from edges
        var vig = Pan(panel.transform, "MM_Vig",
                      new Color(0f, 0f, 0.04f, 0.55f), Vector2.zero, Vector2.one);

        // Top edge glow
        var topGlow = Pan(panel.transform, "MM_TopGlow",
                          new Color(UI_ACCENT.r, UI_ACCENT.g, UI_ACCENT.b, 0.07f),
                          new Vector2(0,1), new Vector2(1,1));
        var tgRt = topGlow.GetComponent<RectTransform>();
        tgRt.offsetMin = new Vector2(0,-90); tgRt.offsetMax = Vector2.zero;
        // Top accent stripe
        UIHLine(panel.transform, new Vector2(0.5f,1f), new Vector2(0,-1),
                new Vector2(1920,3), new Color(UI_ACCENT.r, UI_ACCENT.g, UI_ACCENT.b, 0.65f));

        // ── Title area ────────────────────────────────────────────────
        // Outer title glow (wide, very soft gold)
        var glowOuter = Pan(panel.transform,"MM_GlowO",
                            new Color(UI_GOLD.r*0.06f, UI_GOLD.g*0.04f, 0f, 0.9f),
                            new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f));
        SetAP(glowOuter.GetComponent<RectTransform>(), new Vector2(0,195), new Vector2(1200,200));

        // Inner title glow (tighter, more orange)
        var glowInner = Pan(panel.transform,"MM_GlowI",
                            new Color(UI_GOLD.r*0.14f, UI_GOLD.g*0.08f, 0f, 1f),
                            new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f));
        SetAP(glowInner.GetComponent<RectTransform>(), new Vector2(0,195), new Vector2(620,120));

        // Title — SAKURA DASH styled logo image
        AddLogo(panel.transform, new Vector2(0.5f,1f), new Vector2(0,-20), 500f);

        // Gold dividers flanking subtitle
        UIHLine(panel.transform, new Vector2(0.5f,1f), new Vector2(-220,-218),
                new Vector2(160,1), new Color(UI_GOLD.r,UI_GOLD.g,UI_GOLD.b,0.35f));
        UIHLine(panel.transform, new Vector2(0.5f,1f), new Vector2(220,-218),
                new Vector2(160,1), new Color(UI_GOLD.r,UI_GOLD.g,UI_GOLD.b,0.35f));

        // Subtitle
        var subT = T(panel.transform,"MM_Sub","RACE  \u00b7  JUMP  \u00b7  WIN",
                     new Vector2(0.5f,1f), new Vector2(0,-290), new Vector2(700,38), 26, TextAnchor.UpperCenter);
        subT.color = UI_TEXT_SEC;
        subT.fontStyle = FontStyle.Normal;

        // ── Buttons (wider, more space between) ───────────────────────
        MakeAccentBtn(panel.transform,"MM_Play","\u25b6  P L A Y",
                      MenuButton.Action.Play, UI_GREEN,
                      new Vector2(0, 186), new Vector2(560,84));

        MakeAccentBtn(panel.transform,"MM_Multi","\u25c6  M U L T I P L A Y E R",
                      MenuButton.Action.Multiplayer, UI_CYAN,
                      new Vector2(0, 92), new Vector2(560,84));

        MakeAccentBtn(panel.transform,"MM_Create","+  C R E A T E   M A P",
                      MenuButton.Action.Create, UI_ORANGE,
                      new Vector2(0, -2), new Vector2(560,84));

        MakeAccentBtn(panel.transform,"MM_Community","\u2605  C O M M U N I T Y   M A P S",
                      MenuButton.Action.CommunityMaps, UI_GOLD,
                      new Vector2(0, -96), new Vector2(560,84));

        MakeAccentBtn(panel.transform,"MM_Settings","\u2699  S E T T I N G S",
                      MenuButton.Action.Settings, UI_ACCENT,
                      new Vector2(0,-190), new Vector2(560,84));

        // ── Character roster (pick your runner) ───────────────────────
        BuildRosterRow(panel.transform);

        // Bottom accent line
        UIHLine(panel.transform, new Vector2(0.5f,0f), new Vector2(0,1),
                new Vector2(1920,1), new Color(UI_ACCENT.r,UI_ACCENT.g,UI_ACCENT.b,0.12f));

        // Version watermark
        var ver = T(panel.transform,"MM_Ver", VERSION,
                    new Vector2(1f,0f), new Vector2(-24,18), new Vector2(420,24), 16, TextAnchor.LowerRight);
        ver.color = UI_TEXT_DIM;
        ver.fontStyle = FontStyle.Normal;

        return panel;
    }

    // Row of selectable character portraits on the main menu (mockup #2 roster).
    static void BuildRosterRow(Transform panel)
    {
        var lbl = T(panel, "MM_Roster", "CHOOSE YOUR RUNNER",
                    new Vector2(0.5f,0.5f), new Vector2(0,-270), new Vector2(600,30), 20, TextAnchor.MiddleCenter);
        lbl.color = UI_GOLD;

        int n = CharacterRunner.SETS.Length;
        string[] names = { "REN", "HANA", "GORO", "YUKI", "KENJI" };
        float cw = 104f, ch = 118f, gap = 16f;
        float total = n*cw + (n-1)*gap;
        float x0 = -total/2f + cw/2f;
        int cur = CharacterRunner.PlayerChoice >= 0 ? CharacterRunner.PlayerChoice : 0;

        for (int i = 0; i < n; i++)
        {
            float x = x0 + i*(cw+gap);
            var card = new GameObject("MM_Char"+i, typeof(RectTransform), typeof(Image));
            card.transform.SetParent(panel, false);
            var crt = card.GetComponent<RectTransform>();
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f,0.5f);
            crt.pivot = new Vector2(0.5f,0.5f);
            crt.anchoredPosition = new Vector2(x, -348);
            crt.sizeDelta = new Vector2(cw, ch);
            var bg = card.GetComponent<Image>();

            var tex = Resources.Load<Texture2D>("Characters/"+CharacterRunner.SETS[i]+"_0");
            var po = new GameObject("portrait", typeof(RectTransform), typeof(RawImage));
            po.transform.SetParent(card.transform, false);
            var prt = po.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f,0.5f);
            prt.pivot = new Vector2(0.5f,0.5f);
            float ar = (tex != null && tex.width > 0) ? (float)tex.height/tex.width : 0.8f;
            float pw = cw-18f, ph = pw*ar;
            if (ph > ch-14f) { ph = ch-14f; pw = (ar>0?ph/ar:pw); }
            prt.sizeDelta = new Vector2(pw, ph);
            prt.anchoredPosition = Vector2.zero;
            var raw = po.GetComponent<RawImage>();
            raw.texture = tex; raw.raycastTarget = false;

            var nm = T(card.transform, "name", names[i % names.Length],
                       new Vector2(0.5f,0f), new Vector2(0,-14), new Vector2(cw+20,22), 16, TextAnchor.UpperCenter);
            nm.fontStyle = FontStyle.Normal;
            var arrow = T(card.transform, "arrow", "▼",
                          new Vector2(0.5f,1f), new Vector2(0,18), new Vector2(40,24), 20, TextAnchor.LowerCenter);
            arrow.color = UI_GOLD;

            var pick = card.AddComponent<CharacterPick>();
            pick.index = i; pick.bg = bg;
            pick.nameLabel = nm; pick.arrow = arrow.gameObject;
            pick.SetSelected(i == cur);
        }
    }

    static readonly string[] HERO_NAMES = { "REN", "HANA", "GORO", "YUKI", "KENJI" };

    // Small icon button anchored anywhere (used for the settings gear).
    static GameObject IconBtn(Transform parent, string name, string icon, MenuButton.Action action,
                              Color col, Vector2 anchor, Vector2 pos, Vector2 size, bool arialIcon)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(MenuButton));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
        var img = go.GetComponent<Image>(); img.color = col;
        go.GetComponent<Button>().targetGraphic = img;
        go.GetComponent<MenuButton>().action = action;
        go.AddComponent<ButtonHover>();
        var t = T(go.transform, "i", icon, new Vector2(0.5f,0.5f), Vector2.zero, size,
                  Mathf.RoundToInt(size.y*0.52f), TextAnchor.MiddleCenter);
        t.color = Color.white;
        if (arialIcon) t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return go;
    }

    // Landscape main menu (Kris mockup): hero center, profile top-left,
    // coins+settings top-right, bottom action bar (HEROES/MAPS/VERSUS/RECORDS/PLAY).
    static GameObject BuildMainMenuPanelV2(Transform root)
    {
        var PINK = new Color(233/255f, 30/255f, 99/255f, 1f);
        var panel = Pan(root, "MainMenuPanel", new Color(0f, 0.01f, 0.04f, 0.10f), Vector2.zero, Vector2.one);

        // ── Center hero (selected character, standing) ────────────────
        var heroGO = new GameObject("MM_Hero", typeof(RectTransform), typeof(RawImage), typeof(MenuHero));
        heroGO.transform.SetParent(panel.transform, false);
        var heroRt = heroGO.GetComponent<RectTransform>();
        heroRt.anchorMin = heroRt.anchorMax = new Vector2(0.5f,0f); heroRt.pivot = new Vector2(0.5f,0f);
        heroRt.anchoredPosition = new Vector2(18,112); heroRt.sizeDelta = new Vector2(330,930);
        heroGO.GetComponent<RawImage>().raycastTarget = false;
        var hMH = heroGO.GetComponent<MenuHero>(); hMH.keepAspect = true; hMH.targetHeight = 930f; hMH.rimGlow = true;

        // ── Party slots (lobby): empty "+ INVITE" places beside the hero → open MULTI (invite by room code)
        for (int ps = 0; ps < 2; ps++)
        {
            var slot = new GameObject("MM_PartySlot" + ps, typeof(RectTransform), typeof(Image), typeof(Button), typeof(MenuButton));
            slot.transform.SetParent(panel.transform, false);
            var sRt = slot.GetComponent<RectTransform>(); sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f,0f); sRt.pivot = new Vector2(0.5f,0f);
            sRt.anchoredPosition = new Vector2(ps == 0 ? -360 : 400, 236); sRt.sizeDelta = new Vector2(130, 180);   // squad: one slot each side of the hero
            var sImg = slot.GetComponent<Image>(); sImg.sprite = RoundSprite(); sImg.type = Image.Type.Sliced; sImg.color = new Color(0.06f,0.03f,0.12f,0.62f);
            var sOl = slot.AddComponent<Outline>(); sOl.effectColor = new Color(233/255f,30/255f,99/255f,0.95f); sOl.effectDistance = new Vector2(3,-3);
            slot.GetComponent<Button>().targetGraphic = sImg;
            slot.GetComponent<MenuButton>().action = MenuButton.Action.Multiplayer;
            slot.AddComponent<ButtonHover>();
            var plus = T(slot.transform, "MM_PartyPlus" + ps, "+", new Vector2(0.5f,0.5f), new Vector2(0,30), new Vector2(160,140), 120, TextAnchor.MiddleCenter);
            plus.color = new Color(1f,0.45f,0.68f,0.95f); plus.raycastTarget = false;
            var inv = Pan(slot.transform, "MM_PartyTag" + ps, new Color(0.06f,0.04f,0.12f,0.92f), new Vector2(0.5f,0f), new Vector2(0.5f,0f));
            var iRt = inv.GetComponent<RectTransform>(); iRt.pivot = new Vector2(0.5f,1f); iRt.anchoredPosition = new Vector2(0,-10); iRt.sizeDelta = new Vector2(175,46);
            inv.GetComponent<Image>().raycastTarget = false;
            var iT = T(inv.transform, "MM_PartyTagLbl" + ps, "INVITE", new Vector2(0.5f,0.5f), Vector2.zero, new Vector2(170,44), 26, TextAnchor.MiddleCenter);
            iT.color = Color.white; iT.fontStyle = FontStyle.Bold; iT.raycastTarget = false;
        }

        // Logo v2 (reference style), left of the hero
        // (logo removed from the main menu 2026-12-21: Kris — too big, useless, scaled differently per aspect)

        // ── Top-left profile: circular avatar + ring + level + name + XP ──
        var circTex = Resources.Load<Texture2D>("UI/circle_mask");
        Sprite circSpr = circTex != null ? Sprite.Create(circTex, new Rect(0,0,circTex.width,circTex.height), new Vector2(0.5f,0.5f)) : null;

        var profPill = new GameObject("MM_ProfilePill", typeof(RectTransform), typeof(Image));
        profPill.transform.SetParent(panel.transform, false);
        var ppRt = profPill.GetComponent<RectTransform>(); ppRt.anchorMin = ppRt.anchorMax = new Vector2(0,1); ppRt.pivot = new Vector2(0,1);
        ppRt.anchoredPosition = new Vector2(60,-26); ppRt.sizeDelta = new Vector2(370,84);
        var ppImg = profPill.GetComponent<Image>(); ppImg.sprite = RoundSprite(); ppImg.type = Image.Type.Sliced; ppImg.color = new Color(0.06f,0.03f,0.12f,0.80f); ppImg.raycastTarget = false;
        var ppOl = profPill.AddComponent<Outline>(); ppOl.effectColor = new Color(233/255f,30/255f,99/255f,0.9f); ppOl.effectDistance = new Vector2(2,-2);

        var maskGO = new GameObject("MM_Avatar", typeof(RectTransform), typeof(Image), typeof(Mask));
        maskGO.transform.SetParent(panel.transform, false);
        var mRt = maskGO.GetComponent<RectTransform>(); mRt.anchorMin = mRt.anchorMax = new Vector2(0,1); mRt.pivot = new Vector2(0,1); mRt.anchoredPosition = new Vector2(28,-22); mRt.sizeDelta = new Vector2(92,92);
        var mImg = maskGO.GetComponent<Image>(); mImg.sprite = circSpr; mImg.color = new Color(0.06f,0.07f,0.16f,1f);
        maskGO.GetComponent<Mask>().showMaskGraphic = true;
        var avc = new GameObject("MM_AvatarImg", typeof(RectTransform), typeof(RawImage), typeof(MenuHero));
        avc.transform.SetParent(maskGO.transform, false);
        var avcRt = avc.GetComponent<RectTransform>(); avcRt.anchorMin = avcRt.anchorMax = new Vector2(0.5f,0.5f); avcRt.pivot = new Vector2(0.5f,0.5f); avcRt.anchoredPosition = new Vector2(0,-14);
        avc.GetComponent<RawImage>().raycastTarget = false;
        var avMH = avc.GetComponent<MenuHero>(); avMH.keepAspect = true; avMH.targetHeight = 116f;

        var ring = new GameObject("MM_Ring", typeof(RectTransform), typeof(RawImage));
        ring.transform.SetParent(panel.transform, false);
        var rRt = ring.GetComponent<RectTransform>(); rRt.anchorMin = rRt.anchorMax = new Vector2(0,1); rRt.pivot = new Vector2(0,1); rRt.anchoredPosition = new Vector2(22,-16); rRt.sizeDelta = new Vector2(104,104);
        var rRaw = ring.GetComponent<RawImage>(); rRaw.texture = Resources.Load<Texture2D>("UI/avatar_ring"); rRaw.raycastTarget = false;

        var badge = new GameObject("MM_Lvl", typeof(RectTransform), typeof(Image));
        badge.transform.SetParent(panel.transform, false);
        var bRt = badge.GetComponent<RectTransform>(); bRt.anchorMin = bRt.anchorMax = new Vector2(0,1); bRt.pivot = new Vector2(0.5f,0.5f); bRt.anchoredPosition = new Vector2(62,-112); bRt.sizeDelta = new Vector2(40,40);
        var bImg = badge.GetComponent<Image>(); bImg.sprite = circSpr; bImg.color = UI_GOLD;
        var lvlT = T(badge.transform,"lvl","8",new Vector2(0.5f,0.5f),Vector2.zero,new Vector2(40,40),22,TextAnchor.MiddleCenter); lvlT.color = new Color(0.12f,0.06f,0f); lvlT.fontStyle = FontStyle.Bold;

        var nameT = T(panel.transform,"MM_Name","Amal",new Vector2(0,1),new Vector2(140,-34),new Vector2(270,38),30,TextAnchor.UpperLeft); nameT.color = Color.white; nameT.fontStyle = FontStyle.Bold;
        var nSh = nameT.gameObject.AddComponent<Shadow>(); nSh.effectColor = new Color(0,0,0,0.6f); nSh.effectDistance = new Vector2(0,-2);

        var xpTrack = Pan(panel.transform,"MM_Xp",new Color(0,0,0,0.5f),new Vector2(0,1),new Vector2(0,1));
        var xrt = xpTrack.GetComponent<RectTransform>(); xrt.pivot = new Vector2(0,1); xrt.anchoredPosition = new Vector2(140,-78); xrt.sizeDelta = new Vector2(260,14);
        var xpFill = Pan(xpTrack.transform,"f",UI_CYAN,new Vector2(0,0),new Vector2(0,1));
        var xf = xpFill.GetComponent<RectTransform>(); xf.pivot = new Vector2(0,0.5f); xf.anchorMin = new Vector2(0,0); xf.anchorMax = new Vector2(0,1); xf.offsetMin = Vector2.zero; xf.offsetMax = Vector2.zero; xf.sizeDelta = new Vector2(155,0);

        // ── Top-right coins + settings gear ───────────────────────────
        var setGo = new GameObject("MM_Settings", typeof(RectTransform), typeof(Image), typeof(Button), typeof(MenuButton));
        setGo.transform.SetParent(panel.transform, false);
        var sgRt = setGo.GetComponent<RectTransform>(); sgRt.anchorMin = sgRt.anchorMax = new Vector2(1,1); sgRt.pivot = new Vector2(1,1); sgRt.anchoredPosition = new Vector2(-28,-26); sgRt.sizeDelta = new Vector2(84,84);
        var sgImg = setGo.GetComponent<Image>(); sgImg.sprite = RoundSprite(); sgImg.type = Image.Type.Sliced; sgImg.color = new Color(0.06f,0.03f,0.12f,0.80f);
        var sgOl = setGo.AddComponent<Outline>(); sgOl.effectColor = new Color(233/255f,30/255f,99/255f,0.9f); sgOl.effectDistance = new Vector2(2,-2);
        setGo.GetComponent<Button>().targetGraphic = sgImg;
        setGo.GetComponent<MenuButton>().action = MenuButton.Action.Settings;
        setGo.AddComponent<ButtonHover>();
        var gi = new GameObject("gear", typeof(RectTransform), typeof(RawImage)); gi.transform.SetParent(setGo.transform, false);
        var giRt = gi.GetComponent<RectTransform>(); giRt.anchorMin = giRt.anchorMax = new Vector2(0.5f,0.5f); giRt.pivot = new Vector2(0.5f,0.5f); giRt.sizeDelta = new Vector2(54,54); giRt.anchoredPosition = Vector2.zero;
        var giRaw = gi.GetComponent<RawImage>(); giRaw.texture = Resources.Load<Texture2D>("UI/gear"); giRaw.raycastTarget = false;

        // coins capsule, a fixed gap left of the gear — nothing overlaps at any aspect (all anchored top-right)
        var coinPill = new GameObject("MM_CoinPill", typeof(RectTransform), typeof(Image));
        coinPill.transform.SetParent(panel.transform, false);
        var cpRt = coinPill.GetComponent<RectTransform>(); cpRt.anchorMin = cpRt.anchorMax = new Vector2(1,1); cpRt.pivot = new Vector2(1,1);
        cpRt.anchoredPosition = new Vector2(-132,-30); cpRt.sizeDelta = new Vector2(230,76);
        var cpImg = coinPill.GetComponent<Image>(); cpImg.sprite = RoundSprite(); cpImg.type = Image.Type.Sliced; cpImg.color = new Color(0.06f,0.03f,0.12f,0.80f); cpImg.raycastTarget = false;
        var cpOl = coinPill.AddComponent<Outline>(); cpOl.effectColor = new Color(1f,0.82f,0.25f,0.85f); cpOl.effectDistance = new Vector2(2,-2);
        var coinIc = new GameObject("MM_CoinIc", typeof(RectTransform), typeof(RawImage)); coinIc.transform.SetParent(coinPill.transform, false);
        var ciRt = coinIc.GetComponent<RectTransform>(); ciRt.anchorMin = ciRt.anchorMax = new Vector2(0,0.5f); ciRt.pivot = new Vector2(0,0.5f); ciRt.anchoredPosition = new Vector2(14,0); ciRt.sizeDelta = new Vector2(48,48);
        var ciRaw = coinIc.GetComponent<RawImage>(); ciRaw.texture = Resources.Load<Texture2D>("UI/ic_coin"); ciRaw.raycastTarget = false;
        var coinT = T(coinPill.transform,"MM_Coins","1 250",new Vector2(1,0.5f),new Vector2(-18,0),new Vector2(150,48),34,TextAnchor.MiddleRight); coinT.color = Color.white; coinT.fontStyle = FontStyle.Bold; coinT.raycastTarget = false;

        // ── Bottom action bar: one dark bar, icon+label items, pink PLAY ──
        // Compact (Kris 2026-12-22 picked style #4 "racing HUD", smaller buttons): the full-width bar is now an
        // invisible row; a slim dark strip sits behind the nav items only, PLAY is a compact angled panel.
        var bar = Pan(panel.transform,"MM_Bar", new Color(0,0,0,0f), new Vector2(0,0), new Vector2(1,0));
        var barRt = bar.GetComponent<RectTransform>(); barRt.pivot = new Vector2(0.5f,0); barRt.offsetMin = new Vector2(0,18); barRt.offsetMax = new Vector2(0,18+104);
        bar.GetComponent<Image>().raycastTarget = false;
        var strip = Pan(bar.transform,"MM_Strip", new Color(0.04f,0.03f,0.08f,0.82f), new Vector2(0,0.5f), new Vector2(0,0.5f));
        var stRt = strip.GetComponent<RectTransform>(); stRt.pivot = new Vector2(0,0.5f); stRt.anchoredPosition = new Vector2(36,0);
        strip.GetComponent<Image>().raycastTarget = false;
        var sEdge = Pan(strip.transform,"MM_StripEdge", new Color(PINK.r,PINK.g,PINK.b,0.95f), new Vector2(0,0), new Vector2(0,1));
        var seRt = sEdge.GetComponent<RectTransform>(); seRt.pivot = new Vector2(0,0.5f); seRt.sizeDelta = new Vector2(8,0); seRt.anchoredPosition = Vector2.zero;
        var sLine = Pan(strip.transform,"MM_StripLine", new Color(PINK.r,PINK.g,PINK.b,0.55f), new Vector2(0,0), new Vector2(1,0));
        var slRt = sLine.GetComponent<RectTransform>(); slRt.pivot = new Vector2(0.5f,0); slRt.sizeDelta = new Vector2(0,3); slRt.anchoredPosition = Vector2.zero;

        const float IC = 46f, LBLSZ = 30f, GAP = 40f;
        float bx = 104f;   // room for the checkered flag at the strip's left end
        void BarItem(string nm, string tex, string lbl, MenuButton.Action act, float lblW) {
            var go = new GameObject(nm, typeof(RectTransform), typeof(Image), typeof(Button), typeof(MenuButton));
            go.transform.SetParent(bar.transform, false);
            float w = IC + 14 + lblW;
            var rt = go.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(0,0.5f); rt.pivot = new Vector2(0,0.5f); rt.anchoredPosition = new Vector2(bx,0); rt.sizeDelta = new Vector2(w,84);
            var bg = go.GetComponent<Image>(); bg.color = new Color(1,1,1,0f);
            go.GetComponent<Button>().targetGraphic = bg;
            go.GetComponent<MenuButton>().action = act;
            go.AddComponent<ButtonHover>();
            var ic = new GameObject("ic", typeof(RectTransform), typeof(RawImage)); ic.transform.SetParent(go.transform, false);
            var icRt = ic.GetComponent<RectTransform>(); icRt.anchorMin = icRt.anchorMax = new Vector2(0,0.5f); icRt.pivot = new Vector2(0,0.5f); icRt.anchoredPosition = new Vector2(0,0); icRt.sizeDelta = new Vector2(IC,IC);
            var icR = ic.GetComponent<RawImage>(); icR.texture = Resources.Load<Texture2D>(tex); icR.raycastTarget = false;
            var t = T(go.transform, nm+"_Lbl", lbl, new Vector2(0,0.5f), new Vector2(IC+14,0), new Vector2(lblW+40,40), (int)LBLSZ, TextAnchor.MiddleLeft);
            t.color = Color.white; t.fontStyle = FontStyle.Bold; t.raycastTarget = false;
            bx += w + GAP;
            if (nm == "MM_Multi") { stRt.sizeDelta = new Vector2(bx - GAP - 36 + 60, 64); return; }   // strip hugs the items
            var dv = T(bar.transform, nm+"_Div", "/", new Vector2(0,0.5f), new Vector2(bx-GAP/2-6,2), new Vector2(30,50), 36, TextAnchor.MiddleCenter);
            dv.color = new Color(PINK.r,PINK.g,PINK.b,0.9f); dv.raycastTarget = false;
        }
        BarItem("MM_Heroes",  "UI/ic_heroes",  "HEROES",  MenuButton.Action.Heroes,        130);
        // MAPS (community maps + map editor) hidden 2026-12-21 per Kris — code kept, re-add this line to bring it back:
        // BarItem("MM_Maps",    "UI/ic_maps",    "MAPS",    MenuButton.Action.CommunityMaps, 130);
        // RECORDS replaced by the Profile behind the avatar (UI 2.0 U1, ProfilePanel.cs):
        // BarItem("MM_Records", "UI/ic_records", "RECORDS", MenuButton.Action.Records,       150);
        BarItem("MM_Multi",   "UI/ic_multi",   "MULTI",   MenuButton.Action.Multiplayer,   118);

        // PLAY — pink angled panel with racing stripes
        var play = new GameObject("MM_Play", typeof(RectTransform), typeof(RawImage), typeof(Button), typeof(MenuButton));
        play.transform.SetParent(bar.transform, false);
        var plRt = play.GetComponent<RectTransform>(); plRt.anchorMin = plRt.anchorMax = new Vector2(1,0.5f); plRt.pivot = new Vector2(1,0.5f); plRt.anchoredPosition = new Vector2(-28,0); plRt.sizeDelta = new Vector2(380,104);
        var plRaw = play.GetComponent<RawImage>(); plRaw.texture = Resources.Load<Texture2D>("UI/play_panel");
        play.GetComponent<Button>().targetGraphic = plRaw;
        play.GetComponent<MenuButton>().action = MenuButton.Action.Play;
        play.AddComponent<ButtonHover>();
        var pic = new GameObject("MM_PlayIc", typeof(RectTransform), typeof(RawImage)); pic.transform.SetParent(play.transform, false);
        var picRt = pic.GetComponent<RectTransform>(); picRt.anchorMin = picRt.anchorMax = new Vector2(0.5f,0.5f); picRt.pivot = new Vector2(0.5f,0.5f); picRt.anchoredPosition = new Vector2(30,2); picRt.sizeDelta = new Vector2(38,38);
        var picR = pic.GetComponent<RawImage>(); picR.texture = Resources.Load<Texture2D>("UI/ic_play"); picR.raycastTarget = false;
        var plLbl = T(play.transform,"MM_Play_Lbl","PLAY", new Vector2(0.5f,0.5f), new Vector2(70,0), new Vector2(220,50), 40, TextAnchor.MiddleLeft);
        plLbl.color = Color.white; plLbl.fontStyle = FontStyle.Bold; plLbl.raycastTarget = false;

        var ver = T(panel.transform,"MM_Ver", VERSION,
                    new Vector2(0,0), new Vector2(10,6), new Vector2(300,18), 12, TextAnchor.LowerLeft);
        ver.color = new Color(1,1,1,0.25f); ver.fontStyle = FontStyle.Normal; ver.raycastTarget = false;
        return panel;
    }

    // Character-select overlay opened by HEROES.
    static GameObject BuildCharSelectPanel(Transform root)
    {
        var panel = Pan(root, "CharSelectPanel", K_SCRIM, Vector2.zero, Vector2.one);
        KitTitle(panel.transform, "CS_Title", "CHOOSE YOUR HERO", -40, 66);
        KitSub(panel.transform, "CS_Sub", "Tap a runner to race as them", -136);

        int n = CharacterRunner.SETS.Length;
        float cw = 250f, ch = 330f, gap = 24f;
        int cur = CharacterRunner.PlayerChoice >= 0 ? CharacterRunner.PlayerChoice : 0;

        // Big live 3D preview of the selected hero (same real-time stage as the main menu)
        var floorG = new GameObject("CS_PreviewFloor", typeof(RectTransform), typeof(Image)); floorG.transform.SetParent(panel.transform, false);
        var fgi = floorG.GetComponent<Image>(); fgi.sprite = Disc(); fgi.color = new Color(K_PINK.r, K_PINK.g, K_PINK.b, 0.28f); fgi.raycastTarget = false;
        var fgr = floorG.GetComponent<RectTransform>(); fgr.anchorMin = fgr.anchorMax = new Vector2(0.5f, 0f); fgr.pivot = new Vector2(0.5f, 0.5f);
        fgr.anchoredPosition = new Vector2(-480, 70); fgr.sizeDelta = new Vector2(520, 110);
        var prev = new GameObject("CS_Preview", typeof(RectTransform), typeof(RawImage), typeof(MenuHero));
        prev.transform.SetParent(panel.transform, false);
        var prt = prev.GetComponent<RectTransform>(); prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0f); prt.pivot = new Vector2(0.5f, 0f);
        prt.anchoredPosition = new Vector2(-480, 40); prt.sizeDelta = new Vector2(560, 860);
        prev.GetComponent<RawImage>().raycastTarget = false;
        var pmh = prev.GetComponent<MenuHero>(); pmh.keepAspect = true; pmh.targetHeight = 860f; pmh.rimGlow = true;

        for (int i = 0; i < n; i++)
        {
            // 3 + 2 grid on the right half
            int row = i < 3 ? 0 : 1, colN = row == 0 ? 3 : 2, col = row == 0 ? i : i - 3;
            float rowW = colN * cw + (colN - 1) * gap;
            float x = 420f - rowW / 2f + cw / 2f + col * (cw + gap);
            float yRow = row == 0 ? 150f : -215f;
            // Card = pink rim (bg, recoloured by CharacterPick) + glass fill + floor glow + runner
            var card = new GameObject("CS_Char"+i, typeof(RectTransform), typeof(Image));
            card.transform.SetParent(panel.transform, false);
            var ccrt = card.GetComponent<RectTransform>();
            ccrt.anchorMin = ccrt.anchorMax = new Vector2(0.5f,0.5f); ccrt.pivot = new Vector2(0.5f,0.5f);
            ccrt.anchoredPosition = new Vector2(x, yRow); ccrt.sizeDelta = new Vector2(cw, ch);
            var bg = card.GetComponent<Image>(); bg.sprite = RoundSprite(); bg.type = Image.Type.Sliced;
            KitRound(card.transform, "Fill", K_GLASS, new Vector2(5,5));
            var floor = new GameObject("Floor", typeof(RectTransform), typeof(Image)); floor.transform.SetParent(card.transform,false);
            var fImg = floor.GetComponent<Image>(); fImg.sprite = Disc(); fImg.color = new Color(K_PINK.r,K_PINK.g,K_PINK.b,0.30f); fImg.raycastTarget = false;
            var flrt = floor.GetComponent<RectTransform>(); flrt.anchorMin = flrt.anchorMax = new Vector2(0.5f,0.5f);
            flrt.anchoredPosition = new Vector2(0,30); flrt.sizeDelta = new Vector2(210,210);

            var tex = Resources.Load<Texture2D>("Characters/"+CharacterRunner.SETS[i]+"_0");
            if (tex != null) tex.filterMode = FilterMode.Point;
            var po = new GameObject("portrait", typeof(RectTransform), typeof(RawImage));
            po.transform.SetParent(card.transform, false);
            var pprt = po.GetComponent<RectTransform>();
            pprt.anchorMin = pprt.anchorMax = new Vector2(0.5f,0.5f); pprt.pivot = new Vector2(0.5f,0.5f);
            float ar = (tex != null && tex.width > 0) ? (float)tex.height/tex.width : 0.8f;
            float pw = cw-30f, ph = pw*ar;
            if (ph > 210f) { ph = 210f; pw = (ar>0?ph/ar:pw); }
            pprt.sizeDelta = new Vector2(pw, ph); pprt.anchoredPosition = new Vector2(0,35);
            var raw = po.GetComponent<RawImage>(); raw.texture = tex; raw.raycastTarget = false;

            var nm = T(card.transform,"name",HERO_NAMES[i % HERO_NAMES.Length],
                       new Vector2(0.5f,0f), new Vector2(0,32), new Vector2(cw,50), 32, TextAnchor.MiddleCenter);
            nm.fontStyle = FontStyle.Normal;
            var nmOl = nm.gameObject.AddComponent<Outline>(); nmOl.effectColor = K_INK; nmOl.effectDistance = new Vector2(2,-2);

            // "SELECTED" pill above the chosen card (shown/hidden by CharacterPick)
            var tag = new GameObject("arrow", typeof(RectTransform), typeof(Image)); tag.transform.SetParent(card.transform,false);
            var tImg = tag.GetComponent<Image>(); tImg.sprite = RoundSprite(); tImg.type = Image.Type.Sliced; tImg.color = K_PINK; tImg.raycastTarget = false;
            var tgrt = tag.GetComponent<RectTransform>(); tgrt.anchorMin = tgrt.anchorMax = new Vector2(0.5f,1f);
            tgrt.anchoredPosition = new Vector2(0,0); tgrt.sizeDelta = new Vector2(170,40);
            var tTxt = T(tag.transform,"t","SELECTED",new Vector2(0.5f,0.5f),Vector2.zero,new Vector2(170,40),22,TextAnchor.MiddleCenter);
            tTxt.color = K_INK; tTxt.raycastTarget = false;

            var pick = card.AddComponent<CharacterPick>();
            pick.index = i; pick.bg = bg; pick.nameLabel = nm; pick.arrow = tag;
            pick.SetSelected(i == cur);
        }

        // Outfit-colour shop (coins) under the hero cards
        var shop = new GameObject("CS_Shop", typeof(RectTransform), typeof(SkinShop));
        shop.transform.SetParent(panel.transform, false);
        var shrt = shop.GetComponent<RectTransform>(); shrt.anchorMin = shrt.anchorMax = new Vector2(0.5f, 0.5f);
        shrt.sizeDelta = new Vector2(10, 10); shrt.anchoredPosition = new Vector2(450f, -440f);

        KitBack(panel.transform, "CS_Back", MenuButton.Action.CharSelectBack);
        return panel;
    }

    // RECORDS — personal stats, same kit as every other screen (glass cards, pink rims, cream numbers).
    static GameObject BuildRecordsPanel(Transform root)
    {
        var panel = Pan(root, "RecordsPanel", K_SCRIM, Vector2.zero, Vector2.one);
        KitTitle(panel.transform, "RS_Title", "RECORDS", -40, 66);
        KitSub(panel.transform, "RS_Sub", "Your racing career", -136);
        var rp = panel.AddComponent<RecordsPanel>();
        string[] labels = { "RACES", "WINS", "WIN RATE", "PODIUMS", "BEST PLACE", "BEST TIME", "BEST STREAK", "FAVOURITE" };
        string[] icons  = { "UI/ic_play", "UI/ic_records", "UI/ic_records", "UI/ic_records", "UI/ic_records", "UI/ic_play", "UI/ic_records", "UI/ic_heroes" };
        var vals = new Text[labels.Length];
        float cw = 400f, ch = 230f, gx = 30f, gy = 30f;
        for (int i = 0; i < labels.Length; i++)
        {
            int r = i / 4, c = i % 4;
            float x = -(4 * cw + 3 * gx) / 2f + cw / 2f + c * (cw + gx);
            float y = 95f - r * (ch + gy);
            var card = KitPanel(panel.transform, "RS_Card" + i, new Vector2(0.5f, 0.5f), new Vector2(x, y - 40f), new Vector2(cw, ch), i == 1 ? 0.95f : 0.55f);
            var ic = new GameObject("icon", typeof(RectTransform), typeof(RawImage)); ic.transform.SetParent(card.transform, false);
            var icr = ic.GetComponent<RectTransform>(); icr.anchorMin = icr.anchorMax = new Vector2(0f, 1f); icr.pivot = new Vector2(0f, 1f);
            icr.anchoredPosition = new Vector2(26, -24); icr.sizeDelta = new Vector2(40, 40);
            var icRaw = ic.GetComponent<RawImage>(); icRaw.texture = Resources.Load<Texture2D>(icons[i]); icRaw.color = new Color(1f, 1f, 1f, 0.75f); icRaw.raycastTarget = false;
            var lab = T(card.transform, "RS_Lbl" + i, labels[i], new Vector2(0f, 1f), new Vector2(78, -44), new Vector2(cw - 100, 40), 24, TextAnchor.MiddleLeft);
            lab.color = K_MUTED; lab.fontStyle = FontStyle.Normal;
            lab.rectTransform.pivot = new Vector2(0f, 0.5f);
            var v = T(card.transform, "RS_Val" + i, "-", new Vector2(0.5f, 0.5f), new Vector2(0, -28), new Vector2(cw - 40, 110), 84, TextAnchor.MiddleCenter);
            v.color = i == 1 ? K_PINK : K_CREAM; v.fontStyle = FontStyle.Normal;
            var sh = v.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(K_PINK_D.r, K_PINK_D.g, K_PINK_D.b, 0.9f); sh.effectDistance = new Vector2(0, -4);
            vals[i] = v;
        }
        rp.games = vals[0]; rp.wins = vals[1]; rp.winRate = vals[2]; rp.podiums = vals[3];
        rp.bestPlace = vals[4]; rp.bestTime = vals[5]; rp.streak = vals[6]; rp.favorite = vals[7];
        KitBack(panel.transform, "RS_Back", MenuButton.Action.RecordsBack);
        return panel;
    }

    // Opaque loading screen shown between the menu and the game (so the game
    // world only appears once play actually begins — no mixing with the menu).
    static GameObject BuildLoadingPanel(Transform root)
    {
        var panel = Pan(root, "LoadingPanel", new Color(0.02f, 0.03f, 0.08f, 1f), Vector2.zero, Vector2.one);
        AddLogo(panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 210), 460f);

        var lab = T(panel.transform, "LD_Txt", "LOADING",
                    new Vector2(0.5f, 0.5f), new Vector2(0, -120), new Vector2(620, 50), 32, TextAnchor.MiddleCenter);
        lab.color = UI_GOLD; lab.fontStyle = FontStyle.Normal;

        var track = Pan(panel.transform, "LD_Track", new Color(1f, 1f, 1f, 0.10f),
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        var trt = track.GetComponent<RectTransform>();
        trt.sizeDelta = new Vector2(560, 12); trt.anchoredPosition = new Vector2(0, -175);

        var fill = Pan(track.transform, "LD_Fill", UI_GOLD, new Vector2(0, 0), new Vector2(0, 1));
        var frt = fill.GetComponent<RectTransform>();
        frt.anchorMin = new Vector2(0, 0); frt.anchorMax = new Vector2(0, 1); frt.pivot = new Vector2(0, 0.5f);
        frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero; frt.sizeDelta = new Vector2(0, 0);

        var ls = panel.AddComponent<LoadingScreen>();
        ls.fill = frt; ls.label = lab; ls.trackWidth = 560f;
        return panel;
    }

    // ── Settings Panel ─────────────────────────────────────────
    // Full-screen settings (Kris's reference: left category sidebar + clear sectioned rows).
    static GameObject BuildSettingsPanel(Transform root)
    {
        var panel = Pan(root, "SettingsPanel", new Color(0.03f,0.02f,0.08f,0.95f), Vector2.zero, Vector2.one);

        // ── Header: BACK · SETTINGS · RESET DEFAULTS ──
        KitBack(panel.transform, "ST_Back", MenuButton.Action.SettingsBack);
        var title = KitTitle(panel.transform, "ST_Title", "SETTINGS", -30, 60);
        var reset = new GameObject("ST_Reset", typeof(RectTransform), typeof(Image), typeof(Button));
        reset.transform.SetParent(panel.transform, false);
        var rsRt = reset.GetComponent<RectTransform>(); rsRt.anchorMin = rsRt.anchorMax = rsRt.pivot = new Vector2(1,1);
        rsRt.anchoredPosition = new Vector2(-40,-36); rsRt.sizeDelta = new Vector2(300,76);
        UIKitRoundImg(reset.GetComponent<Image>(), K_RIM);
        KitRound(reset.transform, "Fill", K_GLASS, new Vector2(4,4));
        var rsL = T(reset.transform, "ST_Reset_Lbl", "RESET DEFAULTS", new Vector2(0.5f,0.5f), Vector2.zero, new Vector2(300,60), 26, TextAnchor.MiddleCenter);
        rsL.color = K_CREAM; rsL.raycastTarget = false;
        reset.AddComponent<ButtonHover>();

        // ── Left sidebar (category tabs) — U41: Игра / Управление / Графика / Звук / Доступность / Профиль ──
        string[] tabKeys  = { "st.tab.game", "st.tab.controls", "st.tab.graphics", "st.tab.sound", "st.tab.access", "st.tab.profile" };
        string[] tabIcons = { "UI/ic_play", "UI/ic_jump", "UI/ic_maps", "UI/ic_sound", "UI/ic_access", "UI/ic_heroes" };
        var side = new GameObject("ST_Side", typeof(RectTransform), typeof(Image));
        side.transform.SetParent(panel.transform, false);
        var sdRt = side.GetComponent<RectTransform>(); sdRt.anchorMin = new Vector2(0,0); sdRt.anchorMax = new Vector2(0,1);
        sdRt.pivot = new Vector2(0,1); sdRt.offsetMin = new Vector2(40,40); sdRt.offsetMax = new Vector2(380,-140);
        UIKitRoundImg(side.GetComponent<Image>(), new Color(K_GLASS.r,K_GLASS.g,K_GLASS.b,0.85f));

        // ── Content area (its right edge is moved at runtime by SettingsPreview to make room for the live preview) ──
        var content = KitPanel(panel.transform, "ST_Content", new Vector2(0,0), Vector2.zero, Vector2.zero, 0.85f);
        var ctRt = content.GetComponent<RectTransform>(); ctRt.anchorMin = new Vector2(0,0); ctRt.anchorMax = new Vector2(1,1);
        ctRt.pivot = new Vector2(0.5f,0.5f); ctRt.offsetMin = new Vector2(404,40); ctRt.offsetMax = new Vector2(-40,-140);

        var tabs = panel.AddComponent<SettingsTabs>();
        tabs.tabBgs = new Image[tabKeys.Length]; tabs.tabLbls = new Text[tabKeys.Length]; tabs.pages = new GameObject[tabKeys.Length];
        var inner = new Transform[tabKeys.Length];
        for (int i = 0; i < tabKeys.Length; i++)
        {
            var tab = new GameObject("ST_Tab_" + i, typeof(RectTransform), typeof(Image), typeof(Button));
            tab.transform.SetParent(side.transform, false);
            var tRt = tab.GetComponent<RectTransform>(); tRt.anchorMin = new Vector2(0,1); tRt.anchorMax = new Vector2(1,1);
            tRt.pivot = new Vector2(0.5f,1); tRt.offsetMin = new Vector2(12, -20 - (i+1)*100 + 8); tRt.offsetMax = new Vector2(-12, -20 - i*100);
            var tImg = UIKitRoundImg(tab.GetComponent<Image>(), K_PINK);
            var ic = new GameObject("ic", typeof(RectTransform), typeof(RawImage)); ic.transform.SetParent(tab.transform,false);
            var icRt = ic.GetComponent<RectTransform>(); icRt.anchorMin = icRt.anchorMax = new Vector2(0,0.5f); icRt.pivot = new Vector2(0,0.5f);
            icRt.anchoredPosition = new Vector2(20,0); icRt.sizeDelta = new Vector2(42,42);
            var icR = ic.GetComponent<RawImage>(); icR.texture = Resources.Load<Texture2D>(tabIcons[i]); icR.raycastTarget = false;
            var tl = T(tab.transform, "ST_TabL_" + i, LocalizationManager.Default(tabKeys[i]), new Vector2(0,0.5f), new Vector2(76,0), new Vector2(236,60), 28, TextAnchor.MiddleLeft);
            tl.raycastTarget = false; tl.fontStyle = FontStyle.Normal;
            tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 16; tl.resizeTextMaxSize = 28; tl.horizontalOverflow = HorizontalWrapMode.Wrap;
            Loc(tl, tabKeys[i]);
            tabs.tabBgs[i] = tImg; tabs.tabLbls[i] = tl;

            // S1: every page scrolls (Graphics has 14 rows) — view (mask + ScrollRect) → inner page sized to its rows
            var view = new GameObject("ST_View_" + i, typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            view.transform.SetParent(content.transform, false);
            var vRt = view.GetComponent<RectTransform>(); vRt.anchorMin = Vector2.zero; vRt.anchorMax = Vector2.one;
            vRt.offsetMin = new Vector2(32, 20); vRt.offsetMax = new Vector2(-32, -20);
            view.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            var page = new GameObject("ST_Page_" + i, typeof(RectTransform));
            page.transform.SetParent(view.transform, false);
            var pRt = page.GetComponent<RectTransform>(); pRt.anchorMin = new Vector2(0, 1); pRt.anchorMax = new Vector2(1, 1);
            pRt.pivot = new Vector2(0.5f, 1); pRt.offsetMin = new Vector2(0, -800); pRt.offsetMax = new Vector2(-18, 0);
            var sr = view.GetComponent<ScrollRect>(); sr.content = pRt; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic; sr.elasticity = 0.08f; sr.inertia = true; sr.decelerationRate = 0.12f; sr.scrollSensitivity = 36f;
            // slim pink scrollbar on the right (auto-hides when the page fits)
            var sbGo = new GameObject("ST_Scroll_" + i, typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            sbGo.transform.SetParent(view.transform, false);
            var sbRt = sbGo.GetComponent<RectTransform>(); sbRt.anchorMin = new Vector2(1, 0); sbRt.anchorMax = new Vector2(1, 1); sbRt.pivot = new Vector2(1, 0.5f);
            sbRt.sizeDelta = new Vector2(8, -8); sbRt.anchoredPosition = Vector2.zero;
            UIKitRoundImg(sbGo.GetComponent<Image>(), new Color(1, 1, 1, 0.06f));
            var hd = new GameObject("Handle", typeof(RectTransform), typeof(Image)); hd.transform.SetParent(sbGo.transform, false);
            var hdRt = hd.GetComponent<RectTransform>(); hdRt.offsetMin = hdRt.offsetMax = Vector2.zero;
            UIKitRoundImg(hd.GetComponent<Image>(), new Color(K_PINK.r, K_PINK.g, K_PINK.b, 0.7f));
            var sb = sbGo.GetComponent<Scrollbar>(); sb.handleRect = hdRt; sb.targetGraphic = hd.GetComponent<Image>(); sb.direction = Scrollbar.Direction.BottomToTop;
            sr.verticalScrollbar = sb; sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            tabs.pages[i] = view;
            inner[i] = page.transform;
        }

        string[] onOff = { "opt.on", "opt.off" };
        string[] hml   = { "opt.high", "opt.mid", "opt.low", "opt.off" };
        // ── Pages ──
        float y;
        // 0 · GAME (S1 part 2: 10 options)
        var pg = inner[0]; y = 0;
        KitSectionK(pg, "st.sec.lang", ref y);
        KitRowK(pg, "st.r.lang", "st.d.lang", new[]{"EN","RU"}, SettingButton.SettingId.Language, ref y);
        KitSectionK(pg, "st.sec.hud", ref y);
        KitRowO(pg, "st.r.tags", "st.d.tags", new[]{"opt.all","opt.top3","opt.off"}, "g_tags", false, ref y);
        KitRowO(pg, "st.r.timer", "st.d.timer", onOff, "g_timer", true, ref y);
        KitRowO(pg, "st.r.feed", "st.d.feed", onOff, "g_feed", true, ref y);
        KitRowO(pg, "st.r.bar", "st.d.bar", onOff, "g_bar", true, ref y);
        KitSectionK(pg, "st.sec.play", ref y);
        KitRowO(pg, "st.r.cam", "st.d.cam", new[]{"opt.closer","opt.normal","opt.farther"}, "g_cam", false, ref y);
        KitRowO(pg, "st.r.after", "st.d.after", new[]{"opt.watch","opt.ghost"}, "g_after", false, ref y);
        KitRowO(pg, "st.r.confirm", "st.d.confirm", onOff, "g_confirm", true, ref y);
        KitRowO(pg, "st.r.hints", "st.d.hints", onOff, "g_hints", true, ref y);
        KitRowK(pg, "st.r.trails", "st.d.trails", onOff, SettingButton.SettingId.PlayerTrails, ref y);
        KitSectionK(pg, "st.sec.help", ref y);
        KitActionK(pg, "st.r.tut", "st.d.tut", "st.b.tut", SettingAction.Kind.ShowTutorial, ref y);
        // U41: "Round Time" / "Bots Out / Round" are gone — the 32→16→8→4→1 quotas decide every round now

        FitPage(pg, y);
        // 1 · CONTROLS (S1 part 3: 12 options)
        pg = inner[1]; y = 0;
        KitSectionK(pg, "st.sec.touch", ref y);
        KitActionK(pg, "st.r.layout", "st.d.layout", "st.b.layout", SettingAction.Kind.EditLayout, ref y);
        KitStepO(pg, "st.r.btnsize", "st.d.btnsize", "c_size", 70, 10, ref y);
        KitStepO(pg, "st.r.btnalpha", "st.d.btnalpha", "c_alpha", 20, 10, ref y);
        KitRowO(pg, "st.r.move", "st.d.move", new[]{"opt.arrows","opt.joystick"}, "c_move", false, ref y);
        KitStepO(pg, "st.r.dead", "st.d.dead", "c_dead", 0, 5, ref y);
        KitRowO(pg, "st.r.lefty", "st.d.lefty", onOff, "c_left", true, ref y);
        KitRowO(pg, "st.r.pips", "st.d.pips", onOff, "c_pips", true, ref y);
        KitActionK(pg, "st.r.try", "st.d.try", "st.b.try", SettingAction.Kind.TryControls, ref y);
        KitSectionK(pg, "st.sec.feel", ref y);
        KitRowO(pg, "st.r.vib", "st.d.vib", new[]{"opt.off","opt.weak","opt.strong"}, "c_vib", false, ref y);
        KitRowO(pg, "st.r.buf", "st.d.buf", new[]{"opt.short","opt.normal","opt.long"}, "c_buf", false, ref y);
        KitRowO(pg, "st.r.autorun", "st.d.autorun", onOff, "c_auto", true, ref y);
        KitSectionK(pg, "st.sec.keys", ref y);
        KitKeyBind(pg, "st.r.kleft", "left", ref y);
        KitKeyBind(pg, "st.r.kright", "right", ref y);
        KitKeyBind(pg, "st.r.kjump", "jump", ref y);
        KitKeyBind(pg, "st.r.kdash", "dash", ref y);

        FitPage(inner[1], y);
        // 2 · GRAPHICS (S1: 14 options; picture ones are graded live in the static preview)
        pg = inner[2]; y = 0;
        KitSectionK(pg, "st.sec.display", ref y);
        KitRowO(pg, "st.r.preset", "st.d.preset", new[]{"opt.auto","opt.low","opt.med","opt.high","opt.ultra"}, "g_preset", false, ref y);
        KitRowO(pg, "st.r.fps", "st.d.fps", new[]{"30","60","opt.max"}, "g_fps", false, ref y);
        KitStepO(pg, "st.r.res", "st.d.res", "g_res", 50, 10, ref y);
        KitSectionK(pg, "st.sec.picture", ref y);
        KitRowO(pg, "st.r.style", "st.d.style", new[]{"opt.classic","opt.vivid","opt.soft","opt.cinema"}, "g_style", false, ref y);
        KitStepO(pg, "st.r.bright", "st.d.bright", "g_bright", 50, 10, ref y);
        KitStepO(pg, "st.r.sat", "st.d.sat", "g_sat", 0, 10, ref y);
        KitStepO(pg, "st.r.con", "st.d.con", "g_con", 50, 10, ref y);
        KitSectionK(pg, "st.sec.effects", ref y);
        KitRowO(pg, "st.r.shadow", "st.d.shadow", onOff, "g_shadow", true, ref y);
        KitRowO(pg, "st.r.aa", "st.d.aa", onOff, "g_aa", true, ref y);
        KitRowK(pg, "st.r.petals", "st.d.petals", new[]{"opt.off","opt.light","opt.full"}, SettingButton.SettingId.Petals, ref y);
        KitRowO(pg, "st.r.par", "st.d.par", new[]{"opt.off","opt.simple","opt.full"}, "g_par", false, ref y);
        KitRowO(pg, "st.r.bloom", "st.d.bloom", onOff, "g_bloom", true, ref y);
        KitStepO(pg, "st.r.shake", "st.d.shake", "g_shake", 0, 25, ref y);
        KitSectionK(pg, "st.sec.info", ref y);
        KitRowO(pg, "st.r.fpsshow", "st.d.fpsshow", onOff, "g_fpsshow", true, ref y);
        FitPage(pg, y);
        {
            // Debug Overlay only exists with ?debug=1 (U41) — players never see it
            var gate = new GameObject("ST_DebugGate", typeof(RectTransform));
            gate.transform.SetParent(pg, false);
            var gRt = gate.GetComponent<RectTransform>(); gRt.anchorMin = Vector2.zero; gRt.anchorMax = Vector2.one; gRt.offsetMin = gRt.offsetMax = Vector2.zero;
            gate.AddComponent<UrlFlagGate>().flag = "debug=1";
            float gy = y;
            KitSectionK(gate.transform, "st.sec.debug", ref gy);
            KitRowK(gate.transform, "st.r.debug", "st.d.debug", onOff, SettingButton.SettingId.DebugOverlay, ref gy);
        }

        // 3 · SOUND (S1: 8 options, 0..100 % sliders; the click you hear is the test sound)
        pg = inner[3]; y = 0;
        KitSectionK(pg, "st.sec.volume", ref y);
        KitStepO(pg, "st.r.master", "st.d.master", "s_master", 0, 10, ref y);
        KitStepO(pg, "st.r.music", "st.d.music", "s_music", 0, 10, ref y);
        KitStepO(pg, "st.r.sfx", "st.d.sfx", "s_sfx", 0, 10, ref y);
        KitStepO(pg, "st.r.uivol", "st.d.uivol", "s_ui", 0, 10, ref y);
        KitStepO(pg, "st.r.voice", "st.d.voice", "s_voice", 0, 10, ref y);
        KitSectionK(pg, "st.sec.behav", ref y);
        KitRowO(pg, "st.r.count", "st.d.count", onOff, "s_count", true, ref y);
        KitRowO(pg, "st.r.bgsnd", "st.d.bgsnd", onOff, "s_bg", true, ref y);
        KitRowO(pg, "st.r.mute", "st.d.mute", onOff, "s_mute", true, ref y);
        KitSectionK(pg, "st.sec.rhythm", ref y);   // U73
        KitRowO(pg, "st.r.pulse", "st.d.pulse", onOff, "s_pulse", true, ref y);
        KitRowO(pg, "st.r.metro", "st.d.metro", onOff, "s_metro", true, ref y);
        KitActionK(pg, "st.r.calib", "st.d.calib", "st.b.calib", SettingAction.Kind.Calibrate, ref y);
        FitPage(pg, y);

        // 4 · ACCESSIBILITY
        pg = inner[4]; y = 0;
        KitSectionK(pg, "st.sec.vision", ref y);
        KitRowK(pg, "st.r.theme", "st.d.theme", new[]{"opt.standard","opt.bw"}, SettingButton.SettingId.Theme, ref y);
        KitRowK(pg, "st.r.cb", "st.d.cb", new[]{"opt.off","opt.protan","opt.deutan","opt.tritan"}, SettingButton.SettingId.ColorBlind, ref y);
        KitRowK(pg, "st.r.cbstr", "st.d.cbstr", new[]{"25%","50%","75%","100%"}, SettingButton.SettingId.ColorBlindStrength, ref y);
        KitRowK(pg, "st.r.hc", "st.d.hc", onOff, SettingButton.SettingId.HighContrast, ref y);
        KitStepO(pg, "st.r.dim", "st.d.dim", "a_dim", 40, 10, ref y);
        KitSectionK(pg, "st.sec.comfort", ref y);
        KitRowO(pg, "st.r.motion", "st.d.motion", onOff, "a_motion", true, ref y);
        KitStepO(pg, "st.r.uiscale", "st.d.uiscale", "a_ui", 90, 10, ref y);
        KitRowO(pg, "st.r.bigfont", "st.d.bigfont", onOff, "a_font", true, ref y);
        KitRowO(pg, "st.r.subs", "st.d.subs", onOff, "a_subs", true, ref y);
        FitPage(pg, y);

        // 5 · PROFILE
        pg = inner[5]; y = 0;
        KitSectionK(pg, "st.sec.you", ref y);
        {
            KitRowTextK(pg, "st.r.nick", "st.d.nick", 500, y);
            var nick = T(pg, "ST_NickVal", "PLAYER", new Vector2(1,1), new Vector2(-480, y - 54), new Vector2(360, 56), 30, TextAnchor.MiddleRight);
            nick.color = K_PINK; nick.fontStyle = FontStyle.Normal; nick.GetComponent<RectTransform>().pivot = new Vector2(1,0.5f);
            var ob = new GameObject("ST_OpenProfile", typeof(RectTransform), typeof(Image), typeof(Button));
            ob.transform.SetParent(pg, false);
            var obRt = ob.GetComponent<RectTransform>(); obRt.anchorMin = obRt.anchorMax = new Vector2(1,1); obRt.pivot = new Vector2(1,0.5f);
            obRt.anchoredPosition = new Vector2(-12, y - 54); obRt.sizeDelta = new Vector2(440, 66);
            UIKitRoundImg(ob.GetComponent<Image>(), K_RIM);
            KitRound(ob.transform, "Fill", K_GLASS, new Vector2(4,4));
            var obL = T(ob.transform, "ST_OpenProfile_Lbl", LocalizationManager.Default("st.b.profile"), new Vector2(0.5f,0.5f), Vector2.zero, new Vector2(440,60), 26, TextAnchor.MiddleCenter);
            obL.color = K_CREAM; obL.raycastTarget = false; obL.fontStyle = FontStyle.Normal; Loc(obL, "st.b.profile");
            ob.AddComponent<ButtonHover>();
            y -= 108;
        }
        {
            KitRowTextK(pg, "st.r.color", "st.d.color", 620, y);
            Color[] swatchColors = {
                new Color(.20f,.55f,1f), new Color(.95f,.22f,.22f), new Color(.22f,.85f,.22f), new Color(1.0f,.60f,.10f),
                new Color(.72f,.18f,.88f), new Color(.15f,.85f,.85f), new Color(1.0f,.35f,.70f), new Color(1.0f,.90f,.18f),
                new Color(.00f,.75f,.65f), new Color(.65f,.95f,.10f) };
            for (int i = 0; i < swatchColors.Length; i++)
            {
                var sw = new GameObject("ColorSwatch_" + i);
                sw.transform.SetParent(pg, false);
                var swImg = sw.AddComponent<Image>(); swImg.sprite = RoundSprite(); swImg.type = Image.Type.Sliced; swImg.color = swatchColors[i];
                var swBtn = sw.AddComponent<Button>(); swBtn.targetGraphic = swImg;
                var swBc = swBtn.colors; swBc.normalColor = swatchColors[i];
                swBc.highlightedColor = Color.Lerp(swatchColors[i], Color.white, 0.2f);
                swBc.pressedColor = Color.Lerp(swatchColors[i], Color.black, 0.3f); swBc.fadeDuration = 0.06f; swBtn.colors = swBc;
                var swRt = sw.GetComponent<RectTransform>(); swRt.anchorMin = swRt.anchorMax = new Vector2(1,1); swRt.pivot = new Vector2(0.5f,0.5f);
                swRt.anchoredPosition = new Vector2(-40 - (swatchColors.Length - 1 - i) * 58, y - 54); swRt.sizeDelta = new Vector2(48,48);
                var swOl = sw.AddComponent<Outline>(); swOl.effectColor = new Color(1,1,1,0.12f); swOl.effectDistance = new Vector2(1,-1);
                sw.AddComponent<ColorSwatchButton>().colorIndex = i;
            }
            y -= 108;
        }

        // S1 «account / other»
        KitSectionK(pg, "st.sec.other", ref y);
        KitActionK(pg, "st.r.reset", "st.d.reset", "st.b.reset", SettingAction.Kind.ResetSettings, ref y);
        {
            KitRowTextK(pg, "st.r.ver", "st.d.ver", 500, y);
            var vt = T(pg, "ST_Version", "SAKURA DASH", new Vector2(1,1), new Vector2(-12, y - 54), new Vector2(460, 56), 26, TextAnchor.MiddleRight);
            vt.color = K_CREAM; vt.fontStyle = FontStyle.Normal; vt.GetComponent<RectTransform>().pivot = new Vector2(1,0.5f);
            vt.gameObject.AddComponent<SettingVersion>();
            y -= 108;
        }
        KitActionK(pg, "st.r.credits", "st.d.credits", "st.b.credits", SettingAction.Kind.Credits, ref y);   // KRIS 12-29 19:5x: library credits
        KitActionK(pg, "st.r.prog", "st.d.prog", "st.b.prog", SettingAction.Kind.ResetProgress, ref y);   // U78
        KitActionK(pg, "st.r.wipe", "st.d.wipe", "st.b.wipe", SettingAction.Kind.DeleteData, ref y);
        FitPage(inner[5], y);
        panel.AddComponent<SettingsPreview>();   // U42: live preview pane + responsive layout
        return panel;
    }

    static void Loc(Text t, string key)
    {
        var lt = t.gameObject.AddComponent<LocalizedText>(); lt.key = key;
    }

    static void KitSectionK(Transform page, string key, ref float y)
    {
        float y0 = y;
        KitSection(page, LocalizationManager.Default(key), ref y);
        var t = page.Find("SH_" + LocalizationManager.Default(key));
        if (t) Loc(t.GetComponent<Text>(), key);
    }

    // label (top line) + one-line description (U41: every row says what it does). rightReserve = px kept free for the controls.
    static void KitRowTextK(Transform page, string labelKey, string descKey, float rightReserve, float y)
    {
        var band = new GameObject("RowBand_" + labelKey, typeof(RectTransform), typeof(Image)); band.transform.SetParent(page, false);
        UIKitRoundImg(band.GetComponent<Image>(), new Color(1,1,1,0.035f)).raycastTarget = false;
        var bRt = band.GetComponent<RectTransform>(); bRt.anchorMin = new Vector2(0,1); bRt.anchorMax = new Vector2(1,1);
        bRt.offsetMin = new Vector2(0, y - 100); bRt.offsetMax = new Vector2(0, y - 8);
        var t = T(page, "SR_k_" + labelKey, LocalizationManager.Default(labelKey), new Vector2(0,1), new Vector2(24, y - 36), new Vector2(560, 44), 30, TextAnchor.MiddleLeft);
        t.color = K_CREAM; t.fontStyle = FontStyle.Normal; t.GetComponent<RectTransform>().pivot = new Vector2(0,0.5f);
        Loc(t, labelKey);
        var d = T(page, "SD_k_" + descKey, LocalizationManager.Default(descKey), new Vector2(0,1), Vector2.zero, Vector2.zero, 21, TextAnchor.UpperLeft);
        d.color = K_MUTED; d.fontStyle = FontStyle.Normal; d.horizontalOverflow = HorizontalWrapMode.Wrap; d.raycastTarget = false;
        var dRt = d.GetComponent<RectTransform>(); dRt.anchorMin = new Vector2(0,1); dRt.anchorMax = new Vector2(1,1); dRt.pivot = new Vector2(0,1);
        dRt.offsetMin = new Vector2(24, y - 98); dRt.offsetMax = new Vector2(-rightReserve, y - 60);
        Loc(d, descKey);
    }

    // S1: inner page height = its rows (so the ScrollRect knows how far to scroll)
    static void FitPage(Transform page, float y)
    {
        var rt = (RectTransform)page; rt.sizeDelta = new Vector2(rt.sizeDelta.x, -y + 24f);
    }

    // S1: segmented row driving an Opts key (onOff: options are ON | OFF → stored 1 / 0)
    static void KitRowO(Transform page, string labelKey, string descKey, string[] opts, string key, bool onOff, ref float y)
    {
        float btnH = 60f, gap = 10f;
        float btnW = opts.Length >= 5 ? 112f : (opts.Length == 4 ? 132f : (opts.Length == 3 ? 156f : 180f));
        KitRowTextK(page, labelKey, descKey, opts.Length * (btnW + gap) + 30, y);
        for (int i = 0; i < opts.Length; i++)
        {
            var go = new GameObject($"SB_{labelKey}_{i}");
            go.transform.SetParent(page, false);
            var imgC = go.AddComponent<Image>(); imgC.sprite = RoundSprite(); imgC.type = Image.Type.Sliced;
            var btnC = go.AddComponent<Button>(); btnC.targetGraphic = imgC;
            var rt = go.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(1,1); rt.pivot = new Vector2(1,0.5f);
            rt.anchoredPosition = new Vector2(-12 - (opts.Length - 1 - i) * (btnW + gap), y - 54); rt.sizeDelta = new Vector2(btnW, btnH);
            var sb = go.AddComponent<SettingButton>(); sb.key = key; sb.onOff = onOff; sb.valueIndex = i;
            bool isKey = opts[i].StartsWith("opt.");
            var lT = T(go.transform, "L", isKey ? LocalizationManager.Default(opts[i]) : opts[i], new Vector2(0.5f,0.5f), Vector2.zero, new Vector2(btnW - 10, btnH), 24, TextAnchor.MiddleCenter);
            lT.fontStyle = FontStyle.Normal; lT.color = K_MUTED;
            lT.resizeTextForBestFit = true; lT.resizeTextMinSize = 15; lT.resizeTextMaxSize = 24;
            if (isKey) Loc(lT, opts[i]);
            imgC.color = new Color(0.16f, 0.11f, 0.26f);
        }
        y -= 108;
    }

    // S1: row with one action button on the right (show tutorial again / reset / delete data)
    static void KitActionK(Transform page, string labelKey, string descKey, string btnKey, SettingAction.Kind kind, ref float y)
    {
        KitRowTextK(page, labelKey, descKey, 480, y);
        var ob = new GameObject("ST_Act_" + kind, typeof(RectTransform), typeof(Image), typeof(Button));
        ob.transform.SetParent(page, false);
        var obRt = ob.GetComponent<RectTransform>(); obRt.anchorMin = obRt.anchorMax = new Vector2(1,1); obRt.pivot = new Vector2(1,0.5f);
        obRt.anchoredPosition = new Vector2(-12, y - 54); obRt.sizeDelta = new Vector2(440, 66);
        UIKitRoundImg(ob.GetComponent<Image>(), (kind == SettingAction.Kind.DeleteData || kind == SettingAction.Kind.ResetProgress) ? new Color(0.85f, 0.22f, 0.25f) : K_RIM);
        KitRound(ob.transform, "Fill", K_GLASS, new Vector2(4,4));
        var obL = T(ob.transform, "ST_Act_Lbl", LocalizationManager.Default(btnKey), new Vector2(0.5f,0.5f), Vector2.zero, new Vector2(420,60), 24, TextAnchor.MiddleCenter);
        obL.color = K_CREAM; obL.raycastTarget = false; obL.fontStyle = FontStyle.Normal;
        obL.resizeTextForBestFit = true; obL.resizeTextMinSize = 15; obL.resizeTextMaxSize = 24;
        Loc(obL, btnKey);
        ob.AddComponent<ButtonHover>();
        var sa = ob.AddComponent<SettingAction>(); sa.kind = kind; sa.labelKey = btnKey;
        y -= 108;
    }

    // S1 part 3: keyboard row — label + "tap then press a key", key button on the right
    static void KitKeyBind(Transform page, string labelKey, string action, ref float y)
    {
        KitRowTextK(page, labelKey, "st.d.key", 480, y);
        var ob = new GameObject("ST_Key_" + action, typeof(RectTransform), typeof(Image), typeof(Button));
        ob.transform.SetParent(page, false);
        var obRt = ob.GetComponent<RectTransform>(); obRt.anchorMin = obRt.anchorMax = new Vector2(1,1); obRt.pivot = new Vector2(1,0.5f);
        obRt.anchoredPosition = new Vector2(-12, y - 54); obRt.sizeDelta = new Vector2(440, 66);
        UIKitRoundImg(ob.GetComponent<Image>(), new Color(0.16f, 0.11f, 0.26f));
        var obL = T(ob.transform, "ST_Key_Lbl", Keybinds.DefaultName(action), new Vector2(0.5f,0.5f), Vector2.zero, new Vector2(420,60), 24, TextAnchor.MiddleCenter);
        obL.color = K_CREAM; obL.raycastTarget = false; obL.fontStyle = FontStyle.Normal;
        obL.resizeTextForBestFit = true; obL.resizeTextMinSize = 15; obL.resizeTextMaxSize = 24;
        ob.AddComponent<ButtonHover>();
        ob.AddComponent<KeyBindButton>().action = action;
        y -= 108;
    }

    // S1: slider row — [-] value [+] with a fill bar under the value (tap the value box to jump there)
    static void KitStepO(Transform page, string labelKey, string descKey, string key, int min, int step, ref float y)
    {
        const float BW = 112f, VW = 176f, H = 84f, G = 8f;   // design audit D090: -/+ were 64x60 u (~23 pt) → 112x84 (~40x30 pt)
        KitRowTextK(page, labelKey, descKey, BW * 2 + VW + G * 2 + 30, y);
        var root = new GameObject("SS_" + key, typeof(RectTransform)); root.transform.SetParent(page, false);
        var rRt = root.GetComponent<RectTransform>(); rRt.anchorMin = rRt.anchorMax = new Vector2(1,1); rRt.pivot = new Vector2(1,0.5f);
        rRt.anchoredPosition = new Vector2(-12, y - 54); rRt.sizeDelta = new Vector2(BW * 2 + VW + G * 2, H);
        Button Btn(string n, string lbl, float x, float w)
        {
            var g = new GameObject(n, typeof(RectTransform), typeof(Image), typeof(Button)); g.transform.SetParent(root.transform, false);
            var r = g.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(0, 0.5f); r.pivot = new Vector2(0, 0.5f);
            r.anchoredPosition = new Vector2(x, 0); r.sizeDelta = new Vector2(w, H);
            var im = UIKitRoundImg(g.GetComponent<Image>(), new Color(0.16f, 0.11f, 0.26f));
            var b = g.GetComponent<Button>(); b.targetGraphic = im;
            var bc = b.colors; bc.normalColor = Color.white; bc.highlightedColor = new Color(1.1f,1.1f,1.1f,1f); bc.pressedColor = new Color(0.75f,0.75f,0.75f,1f);
            bc.disabledColor = new Color(1f,1f,1f,0.35f); bc.fadeDuration = 0.06f; b.colors = bc;
            if (lbl != null) { var t = T(g.transform, "L", lbl, new Vector2(0.5f,0.5f), new Vector2(0, 2), new Vector2(w, H), 44, TextAnchor.MiddleCenter); t.color = K_CREAM; t.raycastTarget = false; }
            return b;
        }
        var st = root.AddComponent<SettingStepper>(); st.key = key; st.min = min; st.step = step;
        st.minus = Btn("Minus", "-", 0, BW);
        st.bar = Btn("Value", null, BW + G, VW);
        st.plus = Btn("Plus", "+", BW + G + VW + G, BW);
        var vt = T(st.bar.transform, "V", "100 %", new Vector2(0.5f,0.5f), new Vector2(0, 5), new Vector2(VW, 40), 26, TextAnchor.MiddleCenter);
        vt.color = Color.white; vt.fontStyle = FontStyle.Normal; vt.raycastTarget = false; st.value = vt;
        var track = new GameObject("Track", typeof(RectTransform), typeof(Image)); track.transform.SetParent(st.bar.transform, false);
        var tRt = track.GetComponent<RectTransform>(); tRt.anchorMin = new Vector2(0, 0); tRt.anchorMax = new Vector2(1, 0); tRt.pivot = new Vector2(0.5f, 0);
        tRt.offsetMin = new Vector2(16, 9); tRt.offsetMax = new Vector2(-16, 15);
        var tIm = UIKitRoundImg(track.GetComponent<Image>(), new Color(1, 1, 1, 0.12f)); tIm.raycastTarget = false;
        var fl = new GameObject("Fill", typeof(RectTransform), typeof(Image)); fl.transform.SetParent(track.transform, false);
        var fRt = fl.GetComponent<RectTransform>(); fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one; fRt.offsetMin = fRt.offsetMax = Vector2.zero;
        var fIm = UIKitRoundImg(fl.GetComponent<Image>(), K_PINK); fIm.raycastTarget = false; st.fill = fRt;
        y -= 108;
    }

    // One settings row with keys: label + description left, segmented options right-aligned.
    static void KitRowK(Transform page, string labelKey, string descKey, string[] opts, SettingButton.SettingId type, ref float y)
    {
        float btnH = 60f, gap = 10f;
        float btnW = opts.Length >= 4 ? 132f : (opts.Length == 3 ? 156f : 180f);
        KitRowTextK(page, labelKey, descKey, opts.Length * (btnW + gap) + 30, y);
        for (int i = 0; i < opts.Length; i++)
        {
            var go = new GameObject($"SB_{labelKey}_{i}");
            go.transform.SetParent(page, false);
            var imgC = go.AddComponent<Image>(); imgC.sprite = RoundSprite(); imgC.type = Image.Type.Sliced;
            var btnC = go.AddComponent<Button>(); btnC.targetGraphic = imgC;
            var rt = go.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(1,1); rt.pivot = new Vector2(1,0.5f);
            rt.anchoredPosition = new Vector2(-12 - (opts.Length - 1 - i) * (btnW + gap), y - 54); rt.sizeDelta = new Vector2(btnW, btnH);
            var sb = go.AddComponent<SettingButton>(); sb.setting = type; sb.valueIndex = i;
            bool isKey = opts[i].StartsWith("opt.");
            var lT = T(go.transform, "L", isKey ? LocalizationManager.Default(opts[i]) : opts[i], new Vector2(0.5f,0.5f), Vector2.zero, new Vector2(btnW, btnH), 24, TextAnchor.MiddleCenter);
            lT.fontStyle = FontStyle.Normal; lT.color = K_MUTED;
            if (isKey) Loc(lT, opts[i]);
            imgC.color = new Color(0.16f, 0.11f, 0.26f);
        }
        y -= 108;
    }

    // Section header inside a settings page: pink bar + cream caps (like the reference's red-bar headers)
    static void KitSection(Transform page, string text, ref float y)
    {
        y -= (y < 0 ? 18 : 0);
        var bar = new GameObject("SH_Bar"); bar.transform.SetParent(page, false);
        bar.AddComponent<Image>().color = K_PINK;
        var bRt = bar.GetComponent<RectTransform>(); bRt.anchorMin = bRt.anchorMax = new Vector2(0,1); bRt.pivot = new Vector2(0,0.5f);
        bRt.anchoredPosition = new Vector2(0, y - 26); bRt.sizeDelta = new Vector2(6, 30);
        var t = T(page, "SH_" + text, text, new Vector2(0,1), new Vector2(20, y - 26), new Vector2(600, 40), 28, TextAnchor.MiddleLeft);
        t.color = K_PINK; t.fontStyle = FontStyle.Normal; t.GetComponent<RectTransform>().pivot = new Vector2(0,0.5f);
        var line = new GameObject("SH_Line"); line.transform.SetParent(page, false);
        line.AddComponent<Image>().color = new Color(K_PINK.r,K_PINK.g,K_PINK.b,0.25f);
        var lRt = line.GetComponent<RectTransform>(); lRt.anchorMin = new Vector2(0,1); lRt.anchorMax = new Vector2(1,1);
        lRt.pivot = new Vector2(0.5f,0.5f); lRt.offsetMin = new Vector2(0, y - 54); lRt.offsetMax = new Vector2(0, y - 52);
        y -= 62;
    }

    static Text KitRowLabel(Transform page, string label, float y)
    {
        // zebra band so each row reads as one line (like the reference)
        var band = new GameObject("RowBand_" + label, typeof(RectTransform), typeof(Image)); band.transform.SetParent(page, false);
        UIKitRoundImg(band.GetComponent<Image>(), new Color(1,1,1,0.035f)).raycastTarget = false;
        var bRt = band.GetComponent<RectTransform>(); bRt.anchorMin = new Vector2(0,1); bRt.anchorMax = new Vector2(1,1);
        bRt.offsetMin = new Vector2(0, y - 84); bRt.offsetMax = new Vector2(0, y - 8);
        var t = T(page, "SR_" + label, label, new Vector2(0,1), new Vector2(24, y - 46), new Vector2(560, 56), 30, TextAnchor.MiddleLeft);
        t.color = K_CREAM; t.fontStyle = FontStyle.Normal; t.GetComponent<RectTransform>().pivot = new Vector2(0,0.5f);
        return t;
    }

    // One settings row: label left, segmented options right-aligned.
    static void KitRow(Transform page, string label, string[] opts, SettingButton.SettingId type, ref float y)
    {
        KitRowLabel(page, label, y);
        float btnH = 60f, gap = 10f;
        float btnW = opts.Length >= 4 ? 140f : (opts.Length == 3 ? 160f : 190f);
        for (int i = 0; i < opts.Length; i++)
        {
            var go = new GameObject($"SB_{label}_{i}");
            go.transform.SetParent(page, false);
            var imgC = go.AddComponent<Image>(); imgC.sprite = RoundSprite(); imgC.type = Image.Type.Sliced;
            var btnC = go.AddComponent<Button>(); btnC.targetGraphic = imgC;
            var rt = go.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(1,1); rt.pivot = new Vector2(1,0.5f);
            rt.anchoredPosition = new Vector2(-16 - (opts.Length - 1 - i) * (btnW + gap), y - 46); rt.sizeDelta = new Vector2(btnW, btnH);
            var sb = go.AddComponent<SettingButton>(); sb.setting = type; sb.valueIndex = i;
            var lT = T(go.transform, "L", opts[i], new Vector2(0.5f,0.5f), Vector2.zero, new Vector2(btnW, btnH), 26, TextAnchor.MiddleCenter);
            lT.fontStyle = FontStyle.Normal; lT.color = K_MUTED;
            imgC.color = new Color(0.16f, 0.11f, 0.26f);
        }
        y -= 92;
    }

    // ── End Screen Panel ───────────────────────────────────────
    static (GameObject panel, Text title, Text sub) BuildEndPanel(Transform root)
    {
        var panel = Pan(root, "EndPanel", K_SCRIM, Vector2.zero, Vector2.one);
        KitPanel(panel.transform, "EP_Card", new Vector2(0.5f,0.5f), new Vector2(0, 20), new Vector2(1100, 560));

        // Result title (text + color set at runtime by UIManager)
        var titleT = T(panel.transform, "EP_Title", "GAME OVER",
                       new Vector2(0.5f, 0.5f), new Vector2(0, 122), new Vector2(1000, 148),
                       104, TextAnchor.MiddleCenter);
        titleT.fontStyle = FontStyle.Normal;
        var shE = titleT.gameObject.AddComponent<Shadow>();
        shE.effectColor = K_DROP; shE.effectDistance = new Vector2(0, -7);
        var olE = titleT.gameObject.AddComponent<Outline>();
        olE.effectColor = K_INK; olE.effectDistance = new Vector2(3, -3);

        // Thin divider
        UIHLine(panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 42),
                new Vector2(420, 1), new Color(1, 1, 1, 0.10f));

        // Sub message (set at runtime)
        var subT = T(panel.transform, "EP_Sub", "",
                     new Vector2(0.5f, 0.5f), new Vector2(0, 16), new Vector2(800, 60),
                     38, TextAnchor.MiddleCenter);
        subT.color = K_CREAM;

        // Separator above buttons
        UIHLine(panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -74),
                new Vector2(540, 1), new Color(1, 1, 1, 0.08f));

        // ▶ PLAY AGAIN
        MakeAccentBtn(panel.transform, "EP_Again", "PLAY AGAIN",
                      MenuButton.Action.PlayAgain, UI_GREEN,
                      new Vector2(-185, -136), new Vector2(344, 86));

        // ⌂ MAIN MENU
        MakeAccentBtn(panel.transform, "EP_Menu", "MAIN MENU",
                      MenuButton.Action.GoToMainMenu, UI_ACCENT,
                      new Vector2(185, -136), new Vector2(344, 86));

        return (panel, titleT, subT);
    }

    // ── Pause Menu Panel ───────────────────────────────────────
    static GameObject BuildPausePanel(Transform root)
    {
        // Full-screen dim with a subtle blue tint (more immersive than pure black)
        var panel = Pan(root, "PausePanel", K_SCRIM, Vector2.zero, Vector2.one);

        // Centered card
        var card = MakeCard(panel.transform, "PAU_Card",
                            new Vector2(0, 0), new Vector2(600, 680));   // U28: taller — quick settings rows
        CardTopLine(card.transform);

        // Pause icon ring
        var ring = new GameObject("PAU_Ring", typeof(RectTransform), typeof(Image)); ring.transform.SetParent(card.transform,false);
        var rImg = ring.GetComponent<Image>(); rImg.sprite = RoundSprite(); rImg.type = Image.Type.Sliced; rImg.color = K_PINK; rImg.raycastTarget = false;
        var rrt = ring.GetComponent<RectTransform>(); rrt.anchorMin = rrt.anchorMax = rrt.pivot = new Vector2(0.5f,1f);
        rrt.anchoredPosition = new Vector2(0,-26); rrt.sizeDelta = new Vector2(78,78);
        var pIc = new GameObject("PAU_Icon", typeof(RectTransform), typeof(RawImage)); pIc.transform.SetParent(ring.transform,false);
        pIc.GetComponent<RawImage>().texture = Resources.Load<Texture2D>("UI/ic_pause"); pIc.GetComponent<RawImage>().raycastTarget = false;
        var pirt = pIc.GetComponent<RectTransform>(); pirt.anchorMin = new Vector2(0.2f,0.2f); pirt.anchorMax = new Vector2(0.8f,0.8f); pirt.offsetMin = pirt.offsetMax = Vector2.zero;

        // Title
        var titleT = T(card.transform,"PAU_Title","PAUSED",
                       new Vector2(0.5f,1f), new Vector2(0,-106), new Vector2(420,72), 58, TextAnchor.UpperCenter);
        titleT.color = K_CREAM; titleT.fontStyle = FontStyle.Normal;
        var pSh = titleT.gameObject.AddComponent<Shadow>(); pSh.effectColor = K_DROP; pSh.effectDistance = new Vector2(0,-5);
        var ol = titleT.gameObject.AddComponent<Outline>();
        ol.effectColor = K_INK; ol.effectDistance = new Vector2(3,-3);

        // Thin divider
        if (false) UIHLine(card.transform, new Vector2(0.5f,1f), new Vector2(0,-182),
                new Vector2(380,1), new Color(1,1,1,0.07f));

        MakeAccentBtn(card.transform,"PAU_Resume","\u25b6  R E S U M E",
                      MenuButton.Action.Resume, UI_GREEN,
                      new Vector2(0, 112), new Vector2(500,80));

        // U28 quick settings: master volume + touch button opacity (same -/+ stepper as Settings, same saved option)
        PauseStep(card.transform, "st.r.master", "s_master", 0, 22);
        PauseStep(card.transform, "st.r.btnalpha", "c_alpha", 20, -52);

        MakeAccentBtn(card.transform,"PAU_Restart","\u21ba  R E S T A R T",
                      MenuButton.Action.RestartFromPause, UI_ACCENT,
                      new Vector2(0,-148), new Vector2(500,76));

        MakeAccentBtn(card.transform,"PAU_Menu","\u2302  M A I N   M E N U",
                      MenuButton.Action.MainMenuFromPause, UI_RED,
                      new Vector2(0,-240), new Vector2(500,76));

        return panel;
    }

    // U28: one compact quick-setting row inside the pause card: label left, - [bar] + right (card-centre coordinates)
    static void PauseStep(Transform card, string labelKey, string key, int min, float y)
    {
        const float BW = 86f, VW = 112f, H = 64f, G = 6f, W = 500f;   // design audit D090: bigger -/+ in the pause card too
        var lbl = T(card, "PAU_L_" + key, LocalizationManager.Default(labelKey), new Vector2(0.5f,0.5f), new Vector2(-W / 2f + 105f, y), new Vector2(210, H), 24, TextAnchor.MiddleLeft);
        lbl.color = K_CREAM; lbl.fontStyle = FontStyle.Normal; lbl.resizeTextForBestFit = true; lbl.resizeTextMinSize = 16; lbl.resizeTextMaxSize = 24; lbl.raycastTarget = false;
        Loc(lbl, labelKey);
        var root = new GameObject("SS_" + key, typeof(RectTransform)); root.transform.SetParent(card, false);
        var rRt = root.GetComponent<RectTransform>(); rRt.anchorMin = rRt.anchorMax = new Vector2(0.5f,0.5f); rRt.pivot = new Vector2(1,0.5f);
        rRt.anchoredPosition = new Vector2(W / 2f, y); rRt.sizeDelta = new Vector2(BW * 2 + VW + G * 2, H);
        Button Btn(string n, string l, float x, float w)
        {
            var g = new GameObject(n, typeof(RectTransform), typeof(Image), typeof(Button)); g.transform.SetParent(root.transform, false);
            var r = g.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(0, 0.5f); r.pivot = new Vector2(0, 0.5f);
            r.anchoredPosition = new Vector2(x, 0); r.sizeDelta = new Vector2(w, H);
            var im = UIKitRoundImg(g.GetComponent<Image>(), new Color(0.16f, 0.11f, 0.26f));
            var b = g.GetComponent<Button>(); b.targetGraphic = im;
            var bc = b.colors; bc.normalColor = Color.white; bc.highlightedColor = new Color(1.1f,1.1f,1.1f,1f); bc.pressedColor = new Color(0.75f,0.75f,0.75f,1f);
            bc.fadeDuration = 0.06f; b.colors = bc;
            if (l != null) { var t = T(g.transform, "L", l, new Vector2(0.5f,0.5f), new Vector2(0, 2), new Vector2(w, H), 34, TextAnchor.MiddleCenter); t.color = K_CREAM; t.raycastTarget = false; }
            return b;
        }
        var st = root.AddComponent<SettingStepper>(); st.key = key; st.min = min; st.step = 10;
        st.minus = Btn("Minus", "-", 0, BW);
        st.bar = Btn("Value", null, BW + G, VW);
        st.plus = Btn("Plus", "+", BW + G + VW + G, BW);
        var vt = T(st.bar.transform, "V", "100 %", new Vector2(0.5f,0.5f), new Vector2(0, 5), new Vector2(VW, 40), 24, TextAnchor.MiddleCenter);
        vt.color = Color.white; vt.fontStyle = FontStyle.Normal; vt.raycastTarget = false; st.value = vt;
        var track = new GameObject("Track", typeof(RectTransform), typeof(Image)); track.transform.SetParent(st.bar.transform, false);
        var tRt = track.GetComponent<RectTransform>(); tRt.anchorMin = new Vector2(0, 0); tRt.anchorMax = new Vector2(1, 0); tRt.pivot = new Vector2(0.5f, 0);
        tRt.offsetMin = new Vector2(14, 8); tRt.offsetMax = new Vector2(-14, 14);
        var tIm = UIKitRoundImg(track.GetComponent<Image>(), new Color(1, 1, 1, 0.12f)); tIm.raycastTarget = false;
        var fl = new GameObject("Fill", typeof(RectTransform), typeof(Image)); fl.transform.SetParent(track.transform, false);
        var fRt = fl.GetComponent<RectTransform>(); fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one; fRt.offsetMin = fRt.offsetMax = Vector2.zero;
        var fIm = UIKitRoundImg(fl.GetComponent<Image>(), K_PINK); fIm.raycastTarget = false; st.fill = fRt;
    }

    // ── Lobby Panel ────────────────────────────────────────────
    static GameObject BuildLobbyPanel(Transform canvasRoot)
    {
        var panel = Pan(canvasRoot, "LobbyPanel", new Color(0.03f,0.02f,0.08f,0.86f), Vector2.zero, Vector2.one);

        KitTitle(panel.transform, "LP_Title", "MULTIPLAYER", -36, 64);
        KitSub(panel.transform, "LP_Sub", "LAN  \u00b7  LOCAL NETWORK", -122);

        // ── CONNECT VIEW ──────────────────────────────────────────────────────
        var connectView = new GameObject("LP_ConnectView");
        connectView.transform.SetParent(panel.transform, false);
        var cvRt = connectView.AddComponent<RectTransform>();
        cvRt.anchorMin = Vector2.zero; cvRt.anchorMax = Vector2.one;
        cvRt.offsetMin = cvRt.offsetMax = Vector2.zero;

        // Connect card — taller to fit server browser
        var connCard = MakeCard(connectView.transform, "LP_ConnCard", new Vector2(0, 0), new Vector2(640, 660));
        CardTopLine(connCard.transform);

        // Connect card title
        var connHdr = T(connCard.transform, "LP_ConnHdr", "M U L T I P L A Y E R",
                        new Vector2(0.5f, 0.5f), new Vector2(0, 298), new Vector2(580, 34),
                        22, TextAnchor.MiddleCenter);
        connHdr.color = K_CREAM;

        // ── Nickname ─────────────────────────────────────────────────────────
        var nickLbl = T(connCard.transform, "LP_NickLbl", "Y O U R   N A M E",
                        new Vector2(0.5f, 0.5f), new Vector2(0, 262), new Vector2(580, 28),
                        20, TextAnchor.MiddleCenter);
        nickLbl.color = UI_TEXT_DIM;

        var nickInput = MakeInputField(connCard.transform, "LP_NickInput", "Player123",
                                       new Vector2(0, 218), new Vector2(480, 46));

        // ⌂ HOST GAME
        MakeAccentBtn(connCard.transform, "LP_Host", "\u2302   H O S T   G A M E",
                      MenuButton.Action.LobbyHost, UI_GREEN,
                      new Vector2(0, 154), new Vector2(540, 72));

        // ── LAN SERVERS section ───────────────────────────────────────────────
        UIHLine(connCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 106),
                new Vector2(560, 1), new Color(1, 1, 1, 0.06f));

        var lanHdr = T(connCard.transform, "LP_LanHdr", "L A N   S E R V E R S",
                       new Vector2(0.5f, 0.5f), new Vector2(0, 86), new Vector2(560, 28),
                       20, TextAnchor.MiddleCenter);
        lanHdr.color = UI_TEXT_DIM;

        // Server list container (dark background, holds dynamic rows)
        var svrListGO = new GameObject("LP_ServerList");
        svrListGO.transform.SetParent(connCard.transform, false);
        var slRt = svrListGO.AddComponent<RectTransform>();
        slRt.anchorMin = slRt.anchorMax = slRt.pivot = new Vector2(0.5f, 0.5f);
        slRt.sizeDelta        = new Vector2(580, 214);
        slRt.anchoredPosition = new Vector2(0, -24);
        UIKitRoundImg(svrListGO.AddComponent<Image>(), new Color(0f, 0f, 0f, 0.28f));

        // "Searching..." shown when no servers discovered
        var searchTxt = T(connCard.transform, "LP_Searching",
                          "\u25cf  \u25cf  \u25cf   Searching for local games\u2026",
                          new Vector2(0.5f, 0.5f), new Vector2(0, -24), new Vector2(560, 214),
                          22, TextAnchor.MiddleCenter);
        searchTxt.color = K_MUTED;

        // ── Direct-IP fallback ────────────────────────────────────────────────
        UIHLine(connCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -140),
                new Vector2(560, 1), new Color(1, 1, 1, 0.06f));

        var ipHdr = T(connCard.transform, "LP_IpHdr", "D I R E C T   I P",
                      new Vector2(0.5f, 0.5f), new Vector2(0, -160), new Vector2(560, 28),
                      20, TextAnchor.MiddleCenter);
        ipHdr.color = UI_TEXT_DIM;

        // IP InputField (compact, sits left of JOIN)
        var ipInput = MakeInputField(connCard.transform, "LP_IpInput", "192.168.1.x",
                                     new Vector2(-96, -206), new Vector2(340, 54));

        // ▶ JOIN (inline with IP input)
        MakeAccentBtn(connCard.transform, "LP_Join", "\u25b6  J O I N",
                      MenuButton.Action.LobbyJoin, UI_ACCENT,
                      new Vector2(186, -206), new Vector2(190, 58));

        // ← BACK (below card)
        KitBack(connectView.transform, "LP_ConnBack", MenuButton.Action.LobbyBack);

        // ── ROOM VIEW ─────────────────────────────────────────────────────────
        var roomView = new GameObject("LP_RoomView");
        roomView.transform.SetParent(panel.transform, false);
        var rvRt = roomView.AddComponent<RectTransform>();
        rvRt.anchorMin = Vector2.zero; rvRt.anchorMax = Vector2.one;
        rvRt.offsetMin = rvRt.offsetMax = Vector2.zero;

        // Room card (taller to fit player list)
        var roomCard = MakeCard(roomView.transform, "LP_RoomCard", new Vector2(0, 10), new Vector2(640, 620));
        CardTopLine(roomCard.transform);

        // Room header
        var roomHdr = T(roomCard.transform, "LP_RoomHdr", "W A I T I N G   F O R   P L A Y E R S",
                        new Vector2(0.5f, 0.5f), new Vector2(0, 278), new Vector2(580, 34),
                        20, TextAnchor.MiddleCenter);
        roomHdr.color = K_CREAM;

        // IP display
        var ipDisplayText = T(roomCard.transform, "LP_IpDisplay", "Your IP:  ...",
                              new Vector2(0.5f, 0.5f), new Vector2(0, 228), new Vector2(560, 42),
                              26, TextAnchor.MiddleCenter);
        ipDisplayText.color = UI_TEXT_SEC;

        UIHLine(roomCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 196),
                new Vector2(480, 1), new Color(1, 1, 1, 0.06f));

        // Player count — compact label above list
        var playerCountText = T(roomCard.transform, "LP_PlayerCount", "Players:  1 / 8",
                                new Vector2(0.5f, 0.5f), new Vector2(0, 168), new Vector2(560, 32),
                                20, TextAnchor.MiddleCenter);
        playerCountText.color = UI_TEXT_SEC;

        // ── Player list container ─────────────────────────────────────────
        var plGO = new GameObject("LP_PlayerList");
        plGO.transform.SetParent(roomCard.transform, false);
        var plRt = plGO.AddComponent<RectTransform>();
        plRt.anchorMin = plRt.anchorMax = plRt.pivot = new Vector2(0.5f, 0.5f);
        plRt.sizeDelta        = new Vector2(580, 250);
        plRt.anchoredPosition = new Vector2(0, 38);
        plGO.AddComponent<UnityEngine.UI.Image>().color = new Color(0, 0, 0, 0.15f);

        UIHLine(roomCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -88),
                new Vector2(480, 1), new Color(1, 1, 1, 0.06f));

        // Bots status
        var botsStatusText = T(roomCard.transform, "LP_BotsStatus", "Bots: ON",
                               new Vector2(0.5f, 0.5f), new Vector2(0, -116), new Vector2(480, 40),
                               26, TextAnchor.MiddleCenter);
        botsStatusText.color = UI_GREEN;

        UIHLine(roomCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -148),
                new Vector2(480, 1), new Color(1, 1, 1, 0.06f));

        // ⇄ TOGGLE BOTS (host only — hidden for clients at runtime)
        MakeAccentBtn(roomCard.transform, "LP_ToggleBots", "\u21c4   T O G G L E   B O T S",
                      MenuButton.Action.LobbyToggleBots, UI_ACCENT,
                      new Vector2(0, -198), new Vector2(500, 66));
        var toggleBotsButton = roomCard.transform.Find("LP_ToggleBots")?.GetComponent<Button>();

        // CLIENT ONLY — replaces bots controls; hidden for host at runtime
        var clientWaitT = T(roomCard.transform, "LP_ClientWait", "Waiting for host to start\u2026",
                            new Vector2(0.5f, 0.5f), new Vector2(0, -220), new Vector2(500, 66),
                            22, TextAnchor.MiddleCenter);
        clientWaitT.color = UI_TEXT_SEC;

        // ▶ START GAME (host only)
        MakeAccentBtn(roomCard.transform, "LP_Start", "\u25b6   S T A R T   G A M E",
                      MenuButton.Action.LobbyStart, UI_GREEN,
                      new Vector2(0, -278), new Vector2(500, 78));
        var startButton = roomCard.transform.Find("LP_Start")?.GetComponent<Button>();

        // ← LEAVE (below card)
        KitBack(roomView.transform, "LP_RoomBack", MenuButton.Action.LobbyBack);

        // ── Wire LobbyPanelController ─────────────────────────────────────────
        var lpc                 = panel.AddComponent<LobbyPanelController>();
        lpc.connectView         = connectView;
        lpc.roomView            = roomView;
        lpc.ipInput             = ipInput;
        lpc.nicknameInput       = nickInput;
        lpc.ipDisplayText       = ipDisplayText;
        lpc.playerCountText     = playerCountText;
        lpc.botsStatusText      = botsStatusText;
        lpc.toggleBotsButton    = toggleBotsButton;
        lpc.clientWaitText      = clientWaitT;
        lpc.startButton         = startButton;
        lpc.playerListContainer = plGO.transform;
        lpc.serverListContainer = svrListGO.transform;
        lpc.serverSearchText    = searchTxt;

        return panel;
    }

    // ── Onboarding / splash screen ─────────────────────────────
    // Shown once on first launch (or always until tapped). SplashController
    // hides it and shows MainMenu on first touch / tap.
    static void BuildOnboardingPanel(Transform canvasRoot)
    {
        // Semi-transparent so the pixel-art night-town background shows through on first launch.
        var panel = Pan(canvasRoot, "OnboardingPanel", new Color(0.00f, 0.02f, 0.06f, 0.24f), Vector2.zero, Vector2.one);

        // ── Layer 1: deep space gradient illusion ──────────────────────────────
        // Bottom-fade: darker at the very bottom (ground)
        var groundFade = Pan(panel.transform,"OB_GroundFade",
                             new Color(0f, 0.01f, 0.03f, 0.80f),
                             new Vector2(0,0), new Vector2(1,0));
        var gfRt = groundFade.GetComponent<RectTransform>();
        gfRt.offsetMin = Vector2.zero; gfRt.offsetMax = new Vector2(0, 260);

        // Mid horizon glow (cyan)
        var horizGlow = Pan(panel.transform,"OB_HorizGlow",
                            new Color(UI_CYAN.r*0.04f, UI_CYAN.g*0.06f, UI_CYAN.b*0.08f, 1f),
                            new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f));
        var hgRt = horizGlow.GetComponent<RectTransform>();
        hgRt.anchoredPosition = new Vector2(0,-120); hgRt.sizeDelta = new Vector2(2200,320);

        // ── Layer 2: grid lines (simulated race track perspective) ─────────────
        // Horizontal grid lines (5 lines perspective)
        float[] hLineYs = {-240f, -310f, -360f, -398f, -424f};
        float[] hLineWs = {1920f, 1200f, 700f, 380f, 160f};
        for (int i = 0; i < hLineYs.Length; i++)
        {
            var hLine = Pan(panel.transform, "OB_HLine"+i,
                            new Color(UI_CYAN.r, UI_CYAN.g, UI_CYAN.b, 0.06f + i*0.018f),
                            new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f));
            var hlRt = hLine.GetComponent<RectTransform>();
            hlRt.anchoredPosition = new Vector2(0, hLineYs[i]);
            hlRt.sizeDelta = new Vector2(hLineWs[i], 1.5f);
        }
        // Vertical grid lines (vanishing point)
        float[] vLineXs = {-360f,-220f,-90f,0f,90f,220f,360f};
        float[] vLineT  = { 0.05f, 0.07f, 0.09f, 0.12f, 0.09f, 0.07f, 0.05f};
        for (int i = 0; i < vLineXs.Length; i++)
        {
            var vLine = Pan(panel.transform,"OB_VLine"+i,
                            new Color(UI_CYAN.r, UI_CYAN.g, UI_CYAN.b, vLineT[i]),
                            new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f));
            var vlRt = vLine.GetComponent<RectTransform>();
            // Taper from wide at bottom to narrow at vanish point
            vlRt.anchoredPosition = new Vector2(vLineXs[i], -330f);
            vlRt.sizeDelta = new Vector2(1.5f, 260f);
        }

        // ── Layer 3: decorative "speed lines" coming from center ───────────────
        float[] angles  = { -30f, -18f, -8f, 0f, 8f, 18f, 30f };
        float[] lengths = {  340f, 280f, 200f, 160f, 200f, 280f, 340f };
        for (int i = 0; i < angles.Length; i++)
        {
            var sl = Pan(panel.transform, "OB_Spd"+i,
                         new Color(UI_ACCENT.r, UI_ACCENT.g, UI_ACCENT.b, 0.08f),
                         new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f));
            var slRt = sl.GetComponent<RectTransform>();
            slRt.anchoredPosition = new Vector2(0, 80f);
            slRt.sizeDelta = new Vector2(2f, lengths[i]);
            slRt.localRotation = UnityEngine.Quaternion.Euler(0, 0, angles[i]);
        }

        // ── Layer 4: accent glow rings (decorative) ────────────────────────────
        // Large outer ring
        var ringOuter = Pan(panel.transform,"OB_RingO",
                            new Color(UI_ACCENT.r, UI_ACCENT.g, UI_ACCENT.b, 0.04f),
                            new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f));
        var roRt = ringOuter.GetComponent<RectTransform>();
        roRt.anchoredPosition = new Vector2(0, 100f); roRt.sizeDelta = new Vector2(900, 900);

        // Inner ring (tighter)
        var ringInner = Pan(panel.transform,"OB_RingI",
                            new Color(UI_CYAN.r, UI_CYAN.g, UI_CYAN.b, 0.06f),
                            new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f));
        var riRt = ringInner.GetComponent<RectTransform>();
        riRt.anchoredPosition = new Vector2(0, 100f); riRt.sizeDelta = new Vector2(520, 520);

        // ── Layer 5: top accent stripe ──────────────────────────────────────────
        UIHLine(panel.transform, new Vector2(0.5f,1f), new Vector2(0,-1),
                new Vector2(1920,3), new Color(UI_ACCENT.r, UI_ACCENT.g, UI_ACCENT.b, 0.70f));

        // ── Layer 6: Title block ────────────────────────────────────────────────
        // Outer gold glow behind title
        var glowOuter = Pan(panel.transform,"OB_TitleGlowO",
                            new Color(UI_GOLD.r*0.08f, UI_GOLD.g*0.05f, 0f, 1f),
                            new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f));
        SetAP(glowOuter.GetComponent<RectTransform>(), new Vector2(0,170), new Vector2(1400,200));

        // Inner gold glow
        var glowInner = Pan(panel.transform,"OB_TitleGlowI",
                            new Color(UI_GOLD.r*0.18f, UI_GOLD.g*0.10f, 0f, 1f),
                            new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f));
        SetAP(glowInner.GetComponent<RectTransform>(), new Vector2(0,170), new Vector2(640,130));

        // Game title — SAKURA DASH styled logo image
        AddLogo(panel.transform, new Vector2(0.5f,0.5f), new Vector2(0,250), 560f);

        // Gold dividers flanking tagline
        UIHLine(panel.transform, new Vector2(0.5f,0.5f), new Vector2(-235,68),
                new Vector2(180,1), new Color(UI_GOLD.r,UI_GOLD.g,UI_GOLD.b,0.38f));
        UIHLine(panel.transform, new Vector2(0.5f,0.5f), new Vector2(235,68),
                new Vector2(180,1), new Color(UI_GOLD.r,UI_GOLD.g,UI_GOLD.b,0.38f));

        // Tagline
        var tag = T(panel.transform,"OB_Tag","RACE  ·  JUMP  ·  WIN",
                    new Vector2(0.5f,0.5f), new Vector2(0,64),
                    new Vector2(560,36), 24, TextAnchor.MiddleCenter);
        tag.color = UI_TEXT_SEC;
        tag.fontStyle = FontStyle.Normal;

        // ── Layer 7: Feature chips (3 game feature pills) ──────────────────────
        var featureData = new (string icon, string label, Color accent)[]
        {
            ("⚡", "FAST-PACED", UI_ORANGE),
            ("◆", "MULTIPLAYER", UI_CYAN),
            ("★", "RANKED BOTS",  UI_GREEN),
        };
        for (int i = 0; i < featureData.Length; i++)
        {
            float cx = -280f + i * 280f;
            var chip = Pan(panel.transform, "OB_Chip"+i,
                           new Color(0.03f, 0.06f, 0.14f, 0.78f),
                           new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f));
            var crt = chip.GetComponent<RectTransform>();
            crt.anchoredPosition = new Vector2(cx, -22f); crt.sizeDelta = new Vector2(236,60);

            // Left accent bar
            var cBar = Pan(chip.transform,"CBar",
                           new Color(featureData[i].accent.r, featureData[i].accent.g,
                                     featureData[i].accent.b, 1f),
                           new Vector2(0,0), new Vector2(0,1));
            cBar.GetComponent<RectTransform>().offsetMax = new Vector2(4,0);

            // Icon
            var ico = T(chip.transform,"Icon",featureData[i].icon,
                        new Vector2(0f,0.5f), new Vector2(16,0), new Vector2(36,44),
                        24, TextAnchor.MiddleLeft);
            ico.color = featureData[i].accent;

            // Label
            var lbl = T(chip.transform,"Lbl",featureData[i].label,
                        new Vector2(0f,0.5f), new Vector2(50,0), new Vector2(174,44),
                        19, TextAnchor.MiddleLeft);
            lbl.color = UI_TEXT_PRI; lbl.fontStyle = FontStyle.Bold;
        }

        // ── Layer 8: "TAP TO START" pulse prompt ────────────────────────────────
        // Subtle glow behind prompt
        var promptGlow = Pan(panel.transform,"OB_PromptGlow",
                             new Color(UI_ACCENT.r*0.06f, UI_ACCENT.g*0.06f, UI_ACCENT.b*0.10f, 1f),
                             new Vector2(0.5f,0f), new Vector2(0.5f,0f));
        var pgRt = promptGlow.GetComponent<RectTransform>();
        pgRt.anchoredPosition = new Vector2(0,80f); pgRt.sizeDelta = new Vector2(700,80);

        var tapT = T(panel.transform,"OB_Tap","TAP  TO  START",
                     new Vector2(0.5f,0f), new Vector2(0,62),
                     new Vector2(520,44), 30, TextAnchor.MiddleCenter);
        tapT.color = new Color(UI_TEXT_SEC.r, UI_TEXT_SEC.g, UI_TEXT_SEC.b, 0.75f);
        tapT.fontStyle = FontStyle.Normal;

        // Bottom accent line
        UIHLine(panel.transform, new Vector2(0.5f,0f), new Vector2(0,1),
                new Vector2(1920,1), new Color(UI_ACCENT.r, UI_ACCENT.g, UI_ACCENT.b, 0.12f));

        // Version watermark
        var ver = T(panel.transform,"OB_Ver", VERSION,
                    new Vector2(1f,0f), new Vector2(-20,18),
                    new Vector2(400,24), 15, TextAnchor.LowerRight);
        ver.color = UI_TEXT_DIM;
        ver.fontStyle = FontStyle.Normal;

        // ── SplashController drives the "tap to continue" → show MainMenu ──────
        panel.AddComponent<SplashController>();
    }

    // ── InputField ─────────────────────────────────────────────
    static InputField MakeInputField(Transform parent, string name, string placeholder,
                                      Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);

        var bg = go.AddComponent<Image>();
        bg.color = new Color(0.16f, 0.11f, 0.26f, 1f); bg.sprite = RoundSprite(); bg.type = Image.Type.Sliced;
        var ol = go.AddComponent<Outline>();
        ol.effectColor    = new Color(K_PINK.r, K_PINK.g, K_PINK.b, 0.55f);
        ol.effectDistance = new Vector2(1, -1);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;

        // Placeholder
        var phGO = new GameObject("Placeholder"); phGO.transform.SetParent(go.transform, false);
        var phT  = phGO.AddComponent<Text>();
        phT.text = placeholder;
        phT.font = UIFont();
        phT.fontSize = 22; phT.alignment = TextAnchor.MiddleCenter;
        phT.color = new Color(K_MUTED.r, K_MUTED.g, K_MUTED.b, 0.6f); phT.fontStyle = FontStyle.Normal;
        var phRt = phGO.GetComponent<RectTransform>();
        phRt.anchorMin = Vector2.zero; phRt.anchorMax = Vector2.one;
        phRt.offsetMin = new Vector2(8, 0); phRt.offsetMax = new Vector2(-8, 0);

        // Text
        var tGO = new GameObject("Text"); tGO.transform.SetParent(go.transform, false);
        var tT  = tGO.AddComponent<Text>();
        tT.font = UIFont();
        tT.fontSize = 22; tT.alignment = TextAnchor.MiddleCenter; tT.color = Color.white;
        var tRt = tGO.GetComponent<RectTransform>();
        tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
        tRt.offsetMin = new Vector2(8, 0); tRt.offsetMax = new Vector2(-8, 0);

        var input = go.AddComponent<InputField>();
        input.textComponent = tT;
        input.placeholder   = phT;

        return input;
    }

    // ── Accent button: glow-bar design ──────────────────────────
    // ── Goober Dash–style button: full accent fill, centered bold text,
    //    bright top highlight + dark bottom edge for chunky 3-D depth.
    // ══════════ SAKURA UI KIT — one visual language derived from the main menu ══════════
    // dark night-glass surfaces + sakura-pink rim/fill (same pink as the PLAY panel / bar edge),
    // cream titles with ink outline + pink drop (like the logo). Every screen uses these.
    // Q2 (Kris 24.12): neutral dark + C3e yellow; K_PINK keeps its name but IS the yellow accent (twin of UIKit).
    static readonly Color K_PINK   = new Color(1f, 0.824f, 0.227f, 1f);
    static readonly Color K_PINK_D = new Color(0.60f, 0.44f, 0.07f, 1f);
    static readonly Color K_GLASS  = new Color(0.090f, 0.110f, 0.157f, 0.95f);
    static readonly Color K_CREAM  = new Color(0.953f, 0.961f, 0.976f, 1f);
    static readonly Color K_INK    = new Color(0.063f, 0.075f, 0.102f, 1f);
    static readonly Color K_MUTED  = new Color(0.639f, 0.671f, 0.741f, 1f);
    static readonly Color K_SCRIM  = new Color(0.051f, 0.067f, 0.098f, 0.78f);
    static readonly Color K_RIM    = new Color(1f, 1f, 1f, 0.16f);
    static readonly Color K_DROP   = new Color(0f, 0f, 0f, 0.75f);

    static Image UIKitRoundImg(Image im, Color c) { im.sprite = RoundSprite(); im.type = Image.Type.Sliced; im.color = c; return im; }

    static Image KitRound(Transform parent, string name, Color c, Vector2 inset)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
        var im = go.GetComponent<Image>(); im.sprite = RoundSprite(); im.type = Image.Type.Sliced; im.color = c; im.raycastTarget = false;
        var rt = go.GetComponent<RectTransform>(); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = inset; rt.offsetMax = -inset;
        return im;
    }

    // Screen title: cream, ink outline, pink drop — matches the SAKURA DASH logo.
    static Text KitTitle(Transform parent, string name, string text, float y, int size = 64)
    {
        var t = T(parent, name, text, new Vector2(0.5f,1f), new Vector2(0,y), new Vector2(1400,size+30), size, TextAnchor.UpperCenter);
        t.color = K_CREAM; t.fontStyle = FontStyle.Normal;
        var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = K_DROP; sh.effectDistance = new Vector2(0,-6);
        var ol = t.gameObject.AddComponent<Outline>(); ol.effectColor = K_INK; ol.effectDistance = new Vector2(3,-3);
        return t;
    }

    static Text KitSub(Transform parent, string name, string text, float y)
    {
        var t = T(parent, name, text, new Vector2(0.5f,1f), new Vector2(0,y), new Vector2(1200,44), 28, TextAnchor.UpperCenter);
        t.color = K_MUTED; t.fontStyle = FontStyle.Normal;
        return t;
    }

    // Glass panel with a quiet rim (rounded). Returns the panel transform (content goes inside).
    static GameObject KitPanel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, float rimAlpha = 0.9f)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
        var rim = go.GetComponent<Image>(); rim.sprite = RoundSprite(); rim.type = Image.Type.Sliced;
        rim.color = new Color(1f, 1f, 1f, 0.18f * rimAlpha);
        var rt = go.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        KitRound(go.transform, "Fill", K_GLASS, new Vector2(3,3));
        return go;
    }

    // BACK pill, top-left — identical on every screen.
    static GameObject KitBack(Transform parent, string name, MenuButton.Action action)
    {
        var backGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(MenuButton));
        backGO.transform.SetParent(parent,false);
        var rt = backGO.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0,1);
        rt.anchoredPosition = new Vector2(40,-36); rt.sizeDelta = new Vector2(190,76);
        var img = backGO.GetComponent<Image>(); img.color = K_RIM; img.sprite = RoundSprite(); img.type = Image.Type.Sliced;
        backGO.GetComponent<Button>().targetGraphic = img;
        backGO.GetComponent<MenuButton>().action = action;
        backGO.AddComponent<ButtonHover>();
        KitRound(backGO.transform, "Fill", K_GLASS, new Vector2(4,4));
        var lbl = T(backGO.transform, name+"_Lbl", "\u2039  BACK", new Vector2(0.5f,0.5f), Vector2.zero, new Vector2(190,60), 30, TextAnchor.MiddleCenter);
        lbl.color = K_CREAM; lbl.fontStyle = FontStyle.Normal; lbl.raycastTarget = false;
        return backGO;
    }

    static void MakeAccentBtn(Transform parent, string name, string label,
                               MenuButton.Action action, Color accent, Vector2 pos, Vector2 size)
    {
        // Kit button. "Positive" accents (green/gold, e.g. PLAY AGAIN, RESUME, START, HOST) become the
        // pink primary; everything else is the glass secondary with a pink rim. 3D: dark drop + ink rim.
        bool primary = accent == UI_GREEN || accent == UI_GOLD;
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;

        var drop = KitRound(go.transform, name + "_Shadow", new Color(0,0,0,0.45f), Vector2.zero);
        drop.rectTransform.offsetMin = new Vector2(0,-7); drop.rectTransform.offsetMax = new Vector2(0,-7);

        var img = go.AddComponent<Image>();   // rim / raycast target
        img.sprite = RoundSprite(); img.type = Image.Type.Sliced;
        img.color = primary ? K_PINK_D : K_RIM;
        var fill = KitRound(go.transform, name + "_Fill", primary ? K_PINK : K_GLASS, new Vector2(4,4));

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = fill;
        var bc = btn.colors;
        bc.normalColor = Color.white; bc.highlightedColor = new Color(1.12f,1.12f,1.12f,1f);
        bc.pressedColor = new Color(0.75f,0.75f,0.75f,1f); bc.selectedColor = Color.white;
        bc.colorMultiplier = primary ? 1f : 1.2f; bc.fadeDuration = 0.06f;
        btn.colors = bc;

        var lblGO = new GameObject(name + "_Lbl"); lblGO.transform.SetParent(go.transform, false);
        var lbl = lblGO.AddComponent<Text>();
        lbl.text = label.TrimStart('\u25b6','\u25c6','\u2699','\u2190','\u2302','\u21ba','\u21c4',' ').Replace("   ", " ");
        lbl.font = UIFont();
        lbl.fontSize  = Mathf.Clamp(Mathf.RoundToInt(size.y * 0.42f), 22, 46);
        lbl.fontStyle = FontStyle.Normal;
        lbl.alignment = TextAnchor.MiddleCenter;
        lbl.color = primary ? K_INK : K_CREAM;
        lbl.horizontalOverflow = HorizontalWrapMode.Overflow;   // never truncate-cull the label
        lbl.verticalOverflow   = VerticalWrapMode.Overflow;
        lbl.raycastTarget = false;
        var ol = lblGO.AddComponent<Outline>(); ol.effectColor = new Color(K_INK.r,K_INK.g,K_INK.b,0.85f); ol.effectDistance = new Vector2(2,-2);
        var lRt = lbl.GetComponent<RectTransform>();
        lRt.anchorMin = Vector2.zero; lRt.anchorMax = Vector2.one;
        lRt.offsetMin = new Vector2(8, 2); lRt.offsetMax = new Vector2(-8, -2);

        go.AddComponent<MenuButton>().action = action;
        go.AddComponent<ButtonHover>();
    }

    // ── Card container — surface + glow border ─────────────────
    static GameObject MakeCard(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        // Kit glass card with a quiet rim (content children go on the returned object).
        var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
        var rim = go.GetComponent<Image>(); rim.sprite = RoundSprite(); rim.type = Image.Type.Sliced;
        rim.color = K_RIM;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        KitRound(go.transform, "Fill", K_GLASS, new Vector2(3,3));
        return go;
    }

    // (old accent stripe — the kit card already has its rim)
    static void CardTopLine(Transform card) { }

    // ── Section header inside card ─────────────────────────────
    static void MakeSectionHeader(Transform card, string text, float y)
    {
        var bar = new GameObject("SH_Bar"); bar.transform.SetParent(card, false);
        bar.AddComponent<Image>().color = K_PINK;
        var bRt = bar.GetComponent<RectTransform>();
        bRt.anchorMin = bRt.anchorMax = bRt.pivot = new Vector2(0.5f, 0.5f);
        bRt.anchoredPosition = new Vector2(-380, y); bRt.sizeDelta = new Vector2(5, 24);

        var t = T(card, "SH_" + text, text,
                  new Vector2(0.5f, 0.5f), new Vector2(-232, y), new Vector2(260, 30),
                  16, TextAnchor.MiddleLeft);
        t.color = K_CREAM; t.fontStyle = FontStyle.Normal; t.fontSize = 20;
    }

    // ── Setting row: label + segmented option buttons ──────────
    static void MakeSettingRow(Transform card, string label, string[] opts,
                                SettingButton.SettingId type, float y, float btnW, float btnH)
    {
        var lbl = T(card, "SR_" + label, label,
                    new Vector2(0.5f, 0.5f), new Vector2(-130, y), new Vector2(240, btnH),
                    24, TextAnchor.MiddleRight);
        lbl.color = K_CREAM;

        const float gap = 8f;
        float totalW = opts.Length * btnW + (opts.Length - 1) * gap;
        float groupCX = 210f;
        for (int i = 0; i < opts.Length; i++)
        {
            float x = groupCX - totalW * 0.5f + i * (btnW + gap) + btnW * 0.5f;
            var go = new GameObject($"SB_{label}_{i}");
            go.transform.SetParent(card, false);
            var imgC = go.AddComponent<Image>();
            imgC.sprite = RoundSprite(); imgC.type = Image.Type.Sliced;
            var btnC = go.AddComponent<Button>();
            btnC.targetGraphic = imgC;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(btnW, btnH);
            var sb = go.AddComponent<SettingButton>();
            sb.setting = type; sb.valueIndex = i;
            var lT = T(go.transform, "L", opts[i],
                       new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(btnW, btnH),
                       22, TextAnchor.MiddleCenter);
            lT.fontStyle = FontStyle.Normal;
            imgC.color = new Color(0.16f, 0.11f, 0.26f);
            lT.color   = K_MUTED;
        }
    }

    // ── HUD pill chip: dark bg + accent left stripe + label ────
    // Returns the Text so UIManager can update it at runtime.
    static Text HudChip(Transform parent, string name, string text,
                        Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, Color accent)
    {
        // Rounded chip: accent rim (outer) + dark night-glass fill (inner) — same kit as BACK / cards
        var bg = new GameObject(name + "_HBg"); bg.transform.SetParent(parent, false);
        var rim = bg.AddComponent<Image>(); rim.raycastTarget = false;
        rim.sprite = RoundSprite(); rim.type = Image.Type.Sliced;
        rim.color = new Color(accent.r, accent.g, accent.b, 0.95f);
        var brt = bg.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = brt.pivot = anchor;
        brt.anchoredPosition = pos; brt.sizeDelta = size;

        var fill = new GameObject(name + "_HFill"); fill.transform.SetParent(bg.transform, false);
        var fImg = fill.AddComponent<Image>(); fImg.raycastTarget = false;
        fImg.sprite = RoundSprite(); fImg.type = Image.Type.Sliced;
        fImg.color = new Color(0.07f, 0.05f, 0.15f, 0.88f);
        var frt = fill.GetComponent<RectTransform>();
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
        frt.offsetMin = new Vector2(3,3); frt.offsetMax = new Vector2(-3,-3);

        // Text label (centred, cream, dark outline)
        var lgo = new GameObject(name); lgo.transform.SetParent(bg.transform, false);
        var lbl = lgo.AddComponent<Text>(); lbl.raycastTarget = false;
        lbl.text = text; lbl.fontSize = fontSize; lbl.color = new Color(0.96f,0.92f,0.79f,1f);
        lbl.fontStyle = FontStyle.Normal; lbl.alignment = TextAnchor.MiddleCenter;
        lbl.horizontalOverflow = HorizontalWrapMode.Overflow; lbl.verticalOverflow = VerticalWrapMode.Overflow;
        lbl.font = UIFont();
        var ol = lgo.AddComponent<Outline>();
        ol.effectColor = new Color(0.11f,0.06f,0.19f,0.9f); ol.effectDistance = new Vector2(2,-2);
        var lrt = lgo.GetComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(8,0); lrt.offsetMax = new Vector2(-8,0);
        return lbl;
    }

    // ── Horizontal line helper ──────────────────────────────────
    static void UIHLine(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color col)
    {
        var go = new GameObject("HLine"); go.transform.SetParent(parent, false);
        go.AddComponent<Image>().color = col;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    // ── RectTransform anchor+size helper ───────────────────────
    static void SetAP(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    // ── Track helpers ──────────────────────────────────────────
    static void Gnd(string n, Vector3 p, Vector3 s, Color c)
    {
        var go = GO(n, p, s); go.layer = groundLayer;
        Sr(go, c, 0); go.AddComponent<BoxCollider2D>();
        // Stone texture (visual only, over the base color) — natural stone tint, not the zone green
        TileOverlay(n+"_tex", p, s, new Color(0.72f, 0.75f, 0.82f), false, 0);
        // Top light strip — light stone cap
        var top = GO(n+"_t", new Vector3(p.x, p.y+s.y*.42f, p.z-.05f), new Vector3(s.x, s.y*.18f,1));
        Sr(top, new Color(0.88f, 0.90f, 0.96f), 1);
    }

    static void Plt(string n, Vector3 p, Vector3 s, Color body, Color top)
    {
        var go = GO(n, p, s); go.layer = groundLayer;
        Sr(go, body, 0); go.AddComponent<BoxCollider2D>();
        // Wood texture (visual only, over the base color) — natural wood tint
        TileOverlay(n+"_tex", p, s, new Color(0.96f, 0.90f, 0.82f), true, 0);
        var t = GO(n+"_t", new Vector3(p.x, p.y+s.y*.42f, p.z-.05f), new Vector3(s.x, s.y*.24f,1));
        Sr(t, top, 1);
    }

    static void Mov(string n, Vector3 p, Vector3 s, Color body, Color top, float spd, bool vert)
    {
        Plt(n, p, s, body, top);
        var go = GameObject.Find(n);
        go.layer = groundLayer;
        // visuals were separate roots → the plank moved but its wood texture/top strip stayed behind
        foreach (var child in new[] { n + "_tex", n + "_t" })
        {
            var c = GameObject.Find(child);
            if (c != null) c.transform.SetParent(go.transform, true);
        }
        var mp = go.AddComponent<MovingPlatform>();
        mp.speed = spd; mp.distance = vert ? 2.2f : 3.2f; mp.vertical = vert;
    }

    static void Bnc(string n, Vector3 p, Vector3 s)
    {
        var go = GO(n, p, s); go.layer = groundLayer;
        Sr(go, BOUNCE_C, 2); go.AddComponent<BoxCollider2D>(); go.AddComponent<BouncePad>();
        // White stripe on bounce pad
        var st = GO(n+"_st", new Vector3(p.x, p.y, p.z-.02f), new Vector3(s.x*.9f, s.y*.3f,1));
        Sr(st, new Color(1,1,1,.6f), 3);
    }

    static void Spd(string n, Vector3 p, Vector3 s)
    {
        var go = GO(n, p, s);
        Sr(go, SPEED_C, 2);
        var c = go.AddComponent<BoxCollider2D>(); c.isTrigger = true;
        go.AddComponent<SpeedPad>();
    }

    static void Wrn(string n, Vector3 p, Vector3 s)
    {
        // Red/yellow warning stripes before void
        for (int i = 0; i < 4; i++)
        {
            var st = GO(n+"_"+i, new Vector3(p.x+i*.15f, p.y, p.z), new Vector3(s.x, s.y,1));
            Sr(st, i%2==0 ? WARN_C : new Color(1f,.85f,.0f), 2);
        }
    }

    static void CP(string n, Vector3 p)
    {
        var go = GO(n, p, new Vector3(0.4f, 9f, 1));
        Sr(go, new Color(1f,1f,.3f,0f), -1);   // invisible trigger (was a tall yellow/green bar)
        var c = go.AddComponent<BoxCollider2D>(); c.isTrigger = true;
        go.AddComponent<Checkpoint>();
    }

    // Purple wall-jump surface with horizontal grip stripes
    static void Wll(string n, Vector3 p, Vector3 s)
    {
        var go = GO(n, p, s); go.layer = groundLayer;
        Sr(go, WALL_C, 1); go.AddComponent<BoxCollider2D>();
        // Horizontal grip lines — visual cue: "wall jump here"
        for (int i = 0; i < 5; i++)
        {
            float yOff = -s.y * 0.35f + i * (s.y * 0.175f);
            var stripe = GO(n + "_g" + i,
                new Vector3(p.x, p.y + yOff, p.z - 0.05f),
                new Vector3(s.x * 1.4f, s.y * 0.04f, 1));
            Sr(stripe, new Color(0.80f, 0.55f, 1f, 0.65f), 2);
        }
    }

    // Kill zone — invisible trigger that calls RacePlayer.Respawn()
    static void Kz(string n, Vector3 p, Vector3 s)
    {
        var go = GO(n, p, s);
        var c = go.AddComponent<BoxCollider2D>();
        c.isTrigger = true;
        go.AddComponent<KillZone>();
    }

    // ── Generic helpers ────────────────────────────────────────
    static GameObject GO(string n, Vector3 p, Vector3 s)
    {
        var go = new GameObject(n);
        go.transform.position = p;
        go.transform.localScale = s;
        return go;
    }

    static void Sr(GameObject go, Color c, int order)
    {
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = WhiteSprite();
        sr.color  = c;
        sr.sortingOrder = order;
    }

    static void MakeBg(string n, Color c, Vector3 p, Vector3 s, int order, float parallax)
        => Bg(n, c, p, s, order, parallax);

    static void Bg(string n, Color c, Vector3 p, Vector3 s, int order, float par)
    {
        var go = GO(n, p, s);
        Sr(go, c, order);
        var pb = go.AddComponent<ParallaxBackground>();
        pb.parallaxFactor = par;
    }

    static Color Lighter(Color c, float amt)
        => new Color(Mathf.Min(c.r+amt,1), Mathf.Min(c.g+amt,1), Mathf.Min(c.b+amt*.5f,1));

    static Text T(Transform parent, string n, string content, Vector2 anchor,
        Vector2 pos, Vector2 size, int fs, TextAnchor align)
    {
        var go = new GameObject(n); go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.text = content; t.fontSize = fs; t.color = Color.white;
        t.fontStyle = FontStyle.Bold; t.alignment = align;
        // Never let a line get culled when it's a hair taller than its box (uGUI Truncate
        // hides the whole line) — overflow downward instead. Caused missing titles (2026-12-17).
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.font = UIFont();
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0,0,0,.9f); sh.effectDistance = new Vector2(2,-2);
        var rt = t.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return t;
    }

    static GameObject Pan(Transform parent, string n, Color c, Vector2 aMin, Vector2 aMax)
    {
        var go = new GameObject(n); go.transform.SetParent(parent, false);
        go.AddComponent<Image>().color = c;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return go;
    }

    static Sprite S(Color c)
    {
        var tex = new Texture2D(4,4);
        var px = new Color[16]; for (int i=0;i<16;i++) px[i]=c;
        tex.SetPixels(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0,0,4,4), new Vector2(.5f,.5f), 4);
    }

    // AI-generated difficulty card frame (Resources/UI/card_<key>.png, 560x830) as a 9-slice sprite:
    // borders keep the glowing frame + header strip crisp; ppu 140 renders them at ~0.7x on a 380x563 card.
    static Sprite CardSprite(string key)
    {
        var tex = Resources.Load<Texture2D>("UI/card_" + key);
        if (tex == null) return null;
        return Sprite.Create(tex, new Rect(0,0,tex.width,tex.height), new Vector2(.5f,.5f), 140f, 0,
                             SpriteMeshType.FullRect, new Vector4(70,70,70,120));
    }

    // Shared rounded-rect 9-slice sprite (white, tint per use) for the unified UI kit.
    static Sprite _roundSp;
    static Sprite RoundSprite()
    {
        if (_roundSp != null) return _roundSp;
        var tex = Resources.Load<Texture2D>("UI/ui_round");
        if (tex == null) return null;
        _roundSp = Sprite.Create(tex, new Rect(0,0,tex.width,tex.height),
                                 new Vector2(.5f,.5f), 100f, 0,
                                 SpriteMeshType.FullRect, new Vector4(17,17,17,17));
        return _roundSp;
    }

    // Tileable pixel textures (stone for ground, wood for platforms). Visual-only
    // overlay children so the base collider sprite is untouched (gameplay unchanged).
    static Sprite _stoneSprite, _woodSprite;
    static Sprite LoadTile(string resPath, ref Sprite cache)
    {
        if (cache != null) return cache;
        var tex = Resources.Load<Texture2D>(resPath);
        if (tex == null) return null;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode   = TextureWrapMode.Repeat;
        cache = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                              new Vector2(0.5f, 0.5f), tex.width, 0, SpriteMeshType.FullRect);
        return cache;
    }
    static void TileOverlay(string n, Vector3 p, Vector3 s, Color tint, bool wood, int order)
    {
        var tile = wood ? LoadTile("Textures/wood", ref _woodSprite)
                        : LoadTile("Textures/stone", ref _stoneSprite);
        if (tile == null) return;
        var go = new GameObject(n);
        go.transform.position   = new Vector3(p.x, p.y, p.z - 0.03f);
        go.transform.localScale = Vector3.one;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite    = tile;
        sr.drawMode  = SpriteDrawMode.Tiled;
        sr.tileMode  = SpriteTileMode.Continuous;
        sr.size      = new Vector2(s.x, s.y);
        sr.color     = tint;
        sr.sortingOrder = order;
    }

    // UI font — proper game font (TitanOne) instead of Arial; falls back if missing.
    static Font _uiFont;
    static Font UIFont()
    {
        if (_uiFont != null) return _uiFont;
        // RussoOne: bold, sporty, matches Kris's reference better than rounded TitanOne,
        // and has Latin+Cyrillic (ready for Russian). English labels for now (Kris 2026-12-17).
        _uiFont = Resources.Load<Font>("Fonts/RussoOne");
        if (_uiFont == null) _uiFont = Resources.Load<Font>("Fonts/TitanOne");
        if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return _uiFont;
    }

    // Soft radial disc (for glows behind UI like the countdown number).
    static Sprite _disc;
    static Sprite Disc()
    {
        if (_disc != null) return _disc;
        int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color[n * n];
        float c = (n - 1) / 2f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01(1f - d); a *= a;
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px); tex.Apply();
        _disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return _disc;
    }

    static void Glow(Transform parent, float size, Color col)
    {
        var go = new GameObject("Glow", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        var img = go.GetComponent<Image>();
        img.sprite = Disc(); img.color = col; img.raycastTarget = false;
    }

    // Shared white sprite — color is stored in SpriteRenderer.color so
    // WorldThemeManager can convert it to grayscale for B&W mode.
    static Sprite _whiteSprite;
    static Sprite WhiteSprite()
    {
        if (_whiteSprite != null) return _whiteSprite;
        var tex = new Texture2D(4,4);
        var px = new Color[16]; for (int i = 0; i < 16; i++) px[i] = Color.white;
        tex.SetPixels(px); tex.Apply();
        _whiteSprite = Sprite.Create(tex, new Rect(0,0,4,4), new Vector2(.5f,.5f), 4);
        return _whiteSprite;
    }

    static Sprite MakeChecker()
    {
        var tex = new Texture2D(8,8);
        var px = new Color[64];
        for (int y=0;y<8;y++) for (int x=0;x<8;x++)
            px[y*8+x] = ((x+y)%2==0) ? Color.white : Color.black;
        tex.SetPixels(px); tex.filterMode = FilterMode.Point; tex.Apply();
        return Sprite.Create(tex, new Rect(0,0,8,8), new Vector2(.5f,.5f), 8);
    }

    static int CreateLayer(string name)
    {
        int e = LayerMask.NameToLayer(name);
        if (e != -1) return e;
        var tm = new SerializedObject(
            AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        for (int i=8;i<layers.arraySize;i++)
        {
            var sp = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(sp.stringValue))
            { sp.stringValue = name; tm.ApplyModifiedProperties(); return i; }
        }
        return 0;
    }
}

// ── Build-time scene populator ───────────────────────────────────────────────
// IProcessSceneWithReport fires for each scene DURING build packaging —
// modifications here are guaranteed to end up in the final binary.
class SceneBuildPopulator : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null) return;
        if (scene.name != "SampleScene") return;

        // NEVER call Setup() here.
        // Setup() creates new GameObjects at build-time with temporary instance IDs.
        // NGO's GlobalObjectIdHash is derived from each object's Unity GlobalObjectId:
        //   • Saved scene objects  → fileID-based hash   (stable across Editor + build)
        //   • Build-time new objs  → instance-ID-based hash (different every build)
        // Calling Setup() here would give the iPad different hashes than the Editor
        // → "NetworkPrefab hash was not found!" on every client connection.
        //
        // Correct workflow: Game → Setup 2D Runner Scene (auto-saves) → Build And Run.
        if (Object.FindAnyObjectByType<RaceManager>() == null)
            Debug.LogWarning("[SceneSetup] ⚠️  Building with an empty scene! Run Game → Setup 2D Runner Scene first, then Build And Run.");
        else
            Debug.Log($"[SceneSetup] Scene '{scene.name}' already set up — using saved objects (stable hashes).");
    }
}
