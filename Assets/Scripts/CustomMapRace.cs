using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Swaps the course in the main game scene: the built-in "Track" or any LevelData (built-in map,
/// player map, later a map from the backend). Bots need no setup — NavGraph builds their routes
/// from whatever geometry is active when the race starts.
public class CustomMapRace : MonoBehaviour
{
    public static LevelData Current;                         // null = classic built-in track
    static readonly Dictionary<RacePlayer, Vector3> _classicSpawn = new Dictionary<RacePlayer, Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded += (s, m) => OnLoaded();
        OnLoaded();
    }

    static void OnLoaded()
    {
        _classicSpawn.Clear(); Current = null;
        // Community Maps → RACE: open the game straight on that map
        if (LevelSession.LevelToPlay != null && FindAnyObjectByType<RaceManager>() != null)
            new GameObject("CustomMapRace").AddComponent<CustomMapRace>();
    }

    IEnumerator Start()
    {
        yield return null;   // let RacePlayer.Start record default spawns first
        Apply(LevelSession.LevelToPlay);
        var ui = UIManager.Instance;
        if (ui != null) { ui.HideMainMenu(); ui.ShowDifficultyPanel(); }
        Destroy(gameObject);
    }

    /// Put this map in the scene (null = restore the classic track) and line racers up at its start.
    public static void Apply(LevelData level)
    {
        var racers = FindObjectsByType<RacePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var r in racers) if (!_classicSpawn.ContainsKey(r)) _classicSpawn[r] = r.transform.position;

        var old = GameObject.Find("CustomTrack"); if (old != null) { old.SetActive(false); Destroy(old); }
        var track = FindTrack();
        Current = level;
        ApplyTheme(level != null ? level.theme : "");
        if (level == null)
        {
            if (track != null) track.SetActive(true);
            RuntimeLevelBuilder.CurrentDecor = null;
            foreach (var r in racers) if (_classicSpawn.TryGetValue(r, out var p)) r.SetSpawn(p);
            NavGraph.Current = null;
            return;
        }
        if (track != null) track.SetActive(false);
        Debug.Log($"[MapSwap] {level.name} classicFound={track != null}");
        RuntimeLevelBuilder.Build(level, true, "CustomTrack");
        System.Array.Sort(racers, (a, b) => a.isHuman.CompareTo(b.isHuman));
        Vector3 s = level.StartPos;
        // review aid ?startat=x,y (T60): start the line-up somewhere else on the map (test a late section without the full run)
        { var u = Application.absoluteURL ?? ""; int ai = u.IndexOf("startat=");
          if (ai >= 0) { var v = u.Substring(ai + 8); int amp = v.IndexOf('&'); if (amp >= 0) v = v.Substring(0, amp); var xy = v.Split(',');
            if (xy.Length == 2 && float.TryParse(xy[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ax)
                && float.TryParse(xy[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ay)) s = new Vector3(ax, ay, 0f); } }
        // M7: a map with a start-zone gate spawns everybody across its wide deck (32 racers need ~26 u)
        _scan = level.startSpan > 0f ? level.startSpan : level.blocks.Exists(b => b.Type == BlockType.Gate) ? 32f : SCAN;
        // M9: a map whose every gate is LEFT of the start runs leftwards → the line faces left (human in front = leftmost)
        _faceLeft = level.blocks.Exists(b => b.Type == BlockType.Gate) && level.blocks.TrueForAll(b => b.Type != BlockType.Gate || b.x < s.x);
        _lastStart = s;
        PlaceStart(racers, s, level.name);
    }

    static Vector3 _lastStart;
    /// KRIS 12-30 02:12 fix: a one-round race of 8 / 16 switches the extra bots off AFTER the map was applied (RaceManager
    /// BeginRaceRoutine), so the start was still the 32-racer 4-row grid with 8 people scattered over it. Called after that
    /// cut: rebuild the start for the racers that are still active (8 / 4 = one wide row, 16 = two rows).
    public static void ReplaceStart()
    {
        if (Current == null || GameObject.Find("CustomTrack") == null) return;
        var racers = FindObjectsByType<RacePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        System.Array.Sort(racers, (a, b) => a.isHuman.CompareTo(b.isHuman));
        Debug.Log($"[StartTower] re-place for the cut field");
        PlaceStart(racers, _lastStart, Current.name);
    }

    static void PlaceStart(RacePlayer[] racers, Vector3 s, string map)
    {
        StartTower.Clear();
        StartSpread.Arm(map);
        if (!TowerUp(racers, s) && !LineUp(racers, s))
        {   // no usable floor found around the start: old pack layout
            int bi = 0;
            for (int i = 0; i < racers.Length; i++)
                racers[i].SetSpawn(racers[i].isHuman ? s + new Vector3(-1.2f, 0.4f, 0f) : s + new Vector3(0.3f * bi++, 0.4f, 0f));
        }
        var cam = Camera.main;
        if (cam != null) cam.transform.position = new Vector3(s.x, s.y + 2f, cam.transform.position.z);
    }

    // ── start line ───────────────────────────────────────────────────
    // Kris 2026-12-22: all 8 racers spawned in one clump 0.3 u apart (names stacked, couldn't find yourself).
    // Each racer gets its own spot on the start floor, ~0.85 u apart: the human in front, bots behind.
    // The usable floor around the start is scanned (ground under the feet, no wall / hazard in the body box);
    // if it's short, the line slides forward and then tightens, so nobody starts over a gap.
    const float SPOT_GAP = 0.85f, SPOT_MIN_GAP = 0.4f, SCAN = 8f;
    static int _groundMask;
    static float _scan = SCAN;
    static bool _faceLeft;
    static float _halfH = 0.7f;

    static bool LineUp(RacePlayer[] racers, Vector3 s)
    {
        if (racers.Length == 0) return false;
        _groundMask = LayerMask.GetMask("Ground");
        if (_groundMask == 0) return false;
        Physics2D.SyncTransforms();
        // body half-height (root centre -> feet) from any active racer
        _halfH = 0.7f;
        foreach (var r in racers)
        {
            var c = r.GetComponent<Collider2D>();
            if (c != null && c.enabled && r.gameObject.activeInHierarchy && c.bounds.extents.y > 0.1f) { _halfH = c.bounds.extents.y; break; }
        }
        if (!Spot(s.x, s.y, out float y0)) return false;
        float L = s.x, R = s.x;
        for (float x = s.x - 0.1f; x >= s.x - _scan; x -= 0.1f) { if (!Spot(x, s.y, out _)) break; L = x; }
        for (float x = s.x + 0.1f; x <= s.x + _scan; x += 0.1f) { if (!Spot(x, s.y, out _)) break; R = x; }
        int n = racers.Length;
        float gap = SPOT_GAP;
        if (n > 1 && (R - L) < gap * (n - 1)) gap = Mathf.Max(SPOT_MIN_GAP, (R - L) / (n - 1));
        float len = gap * (n - 1);
        float front = _faceLeft ? Mathf.Max(Mathf.Min(s.x, R - len), L)    // facing left: line runs back to the right
                                : Mathf.Min(Mathf.Max(s.x, L + len), R);   // keep the start spot if the line fits behind it

        // human first (front spot), bots behind in a stable order
        var order = new List<RacePlayer>(racers);
        order.Sort((a, b) => a.isHuman != b.isHuman ? (a.isHuman ? -1 : 1) : string.CompareOrdinal(a.name, b.name));
        // online: the same spot for the same racer on every screen (every screen's own human would take the front spot)
        if (NetRace.Live) order.Sort((a, b) => { int sa = NetRace.SlotOf(a), sb = NetRace.SlotOf(b); return (sa < 0 ? 999 : sa).CompareTo(sb < 0 ? 999 : sb); });
        for (int i = 0; i < order.Count; i++)
        {
            float x = _faceLeft ? Mathf.Min(R, front + gap * i) : Mathf.Max(L, front - gap * i);
            if (!Spot(x, s.y, out float gy)) gy = y0;
            order[i].SetSpawn(new Vector3(x, gy + _halfH + 0.04f, 0f));
        }
        Debug.Log($"[StartLine] n={n} floor=[{L:F1},{R:F1}] gap={gap:F2} front={front:F1}");
        return true;
    }

    /// KRIS 14:2x fair start: stack the racers on trapdoor decks above the start floor (StartTower) instead of a long line.
    static bool TowerUp(RacePlayer[] racers, Vector3 s)
    {
        if (racers.Length == 0 || TestLaunch.Has("startat=")) return false;
        _groundMask = LayerMask.GetMask("Ground");
        if (_groundMask == 0) return false;
        Physics2D.SyncTransforms();
        _halfH = 0.7f;
        foreach (var r in racers)
        {
            var c = r.GetComponent<Collider2D>();
            if (c != null && c.enabled && r.gameObject.activeInHierarchy && c.bounds.extents.y > 0.1f) { _halfH = c.bounds.extents.y; break; }
        }
        if (!Spot(s.x, s.y, out float y0)) return false;
        float L = s.x, R = s.x;
        for (float x = s.x - 0.1f; x >= s.x - 14f; x -= 0.1f) { if (!Spot(x, s.y, out float gy) || Mathf.Abs(gy - y0) > 0.05f) break; L = x; }
        for (float x = s.x + 0.1f; x <= s.x + 14f; x += 0.1f) { if (!Spot(x, s.y, out float gy) || Mathf.Abs(gy - y0) > 0.05f) break; R = x; }
        bool trap = false;
        var hit = Physics2D.Raycast(new Vector2(s.x, y0 + 0.2f), Vector2.down, 0.5f, _groundMask);
        if (hit.collider != null && hit.collider.GetComponent<TrapdoorStart>() != null) trap = true;
        var parent = GameObject.Find("CustomTrack");
        return StartTower.Build(racers, s, y0, L, R, _halfH, _groundMask, parent != null ? parent.transform : null, trap);
    }

    /// Standing spot at x: solid floor within ~1.5 u of the start height, nothing solid or harmful in the body box.
    static bool Spot(float x, float sy, out float groundY)
    {
        groundY = sy;
        float top = sy + 1.2f;
        RaycastHit2D hit = default; bool found = false;
        foreach (var h in Physics2D.RaycastAll(new Vector2(x, top), Vector2.down, 4f, _groundMask))
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.distance < 0.01f) return false;          // ray starts inside a block (wall / low ceiling)
            hit = h; found = true; break;
        }
        if (!found || Mathf.Abs(hit.point.y - sy) > 1.6f) return false;   // a gap or a different floor level
        // both feet supported (no half-over-the-edge spots)
        for (int k = -1; k <= 1; k += 2)
        {
            var e = Physics2D.Raycast(new Vector2(x + k * 0.3f, hit.point.y + 0.3f), Vector2.down, 0.6f, _groundMask);
            if (e.collider == null || e.collider.isTrigger) return false;
        }
        groundY = hit.point.y;
        var centre = new Vector2(x, groundY + _halfH + 0.06f);
        var size = new Vector2(0.7f, _halfH * 2f - 0.1f);
        foreach (var c in Physics2D.OverlapBoxAll(centre, size, 0f))
        {
            if (c == null) continue;
            if (!c.isTrigger && ((1 << c.gameObject.layer) & _groundMask) != 0) return false;   // wall / block
            if (c.GetComponentInParent<KillZone>() || c.GetComponentInParent<SawBlade>() || c.GetComponentInParent<MovingHazard>() || c.GetComponentInParent<Enemy>()
                || c.GetComponentInParent<CrumblePlatform>() || c.GetComponentInParent<RisingHazard>()) return false;
        }
        if (Physics2D.OverlapBox(new Vector2(x, groundY - 0.3f), new Vector2(0.7f, 0.4f), 0f) is Collider2D d
            && (d.GetComponentInParent<KillZone>() || d.GetComponentInParent<CrumblePlatform>())) return false;
        return true;
    }

    // ── per-map mood: swap / tint the world backdrop ─────────────────────
    static Sprite _origBg; static Color _origCol;
    static void ApplyTheme(string theme)
    {
        CameraBackdrop.Theme = theme ?? "";   // P4: backdrop swaps sky / moon / fog per theme (dawn)
        var bd = FindAnyObjectByType<CameraBackdrop>();
        var sr = bd != null ? bd.GetComponent<SpriteRenderer>() : null;
        if (sr == null) return;
        if (_origBg == null) { _origBg = sr.sprite; _origCol = sr.color; }
        Sprite spr = _origBg; Color col = _origCol;
        switch (theme)
        {
            case "sunset":
                var t = Resources.Load<Texture2D>("Backgrounds/sunset_town");
                if (t != null)
                {
                    t.filterMode = FilterMode.Point;
                    spr = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), _origBg.pixelsPerUnit * t.height / Mathf.Max(1f, _origBg.rect.height));
                }
                break;
            case "dawn": col = new Color(1.0f, 0.80f, 0.92f); break;
            case "mist": col = new Color(0.62f, 0.86f, 0.84f); break;
            case "oni":  col = new Color(1.0f, 0.50f, 0.50f); break;
            case "snow": col = new Color(0.80f, 0.90f, 1.0f); break;
        }
        sr.sprite = spr; sr.color = col;
    }

    /// Toggles every classic-course root (a scene may hold more than one).
    class TrackSet
    {
        public List<GameObject> roots = new List<GameObject>();
        public void SetActive(bool on) { foreach (var r in roots) if (r != null) r.SetActive(on); }
    }
    static TrackSet FindTrack()
    {
        var t = new TrackSet();
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects()) if (go.name == "ClassicTrack") t.roots.Add(go);
        return t.roots.Count > 0 ? t : null;
    }
}
