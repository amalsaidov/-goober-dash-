using UnityEngine;

/// ORCH 12-28 04:5x (TASKS40 #76): whole-map capture mode for the atlas site.
/// ?trial=<L>&overview=1 → no HUD / touch buttons, racers hidden and frozen at the start (no name tags, no countdown on
/// screen, nobody triggers crumbling floors), hazards keep animating, camera detached from the player.
/// &cx=<x>&cy=<y>&osize=<orthographic half-height> place the camera (default: the whole map).
/// The level bounds (visible Ground/Platform blocks, units) are logged once per build as
/// "[Overview] bounds minX minY maxX maxY" so a puppeteer script can tile the map.
[DefaultExecutionOrder(900)]   // after CameraFollow (disabled anyway), before CameraBackdrop (1000) reads the camera
public class OverviewMode : MonoBehaviour
{
    public static bool On => (Application.absoluteURL ?? "").Contains("overview=1");
    public static Rect Bounds;   // set by RuntimeLevelBuilder.Build for the current playable map

    static OverviewMode _inst;
    float _cx = float.NaN, _cy = float.NaN, _osize = float.NaN, _scanT;

    /// called by RuntimeLevelBuilder after an interactive build
    public static void OnLevelBuilt(float minX, float minY, float maxX, float maxY)
    {
        Bounds = Rect.MinMaxRect(minX, minY, maxX, maxY);
        if (!On) return;
        Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "[Overview] bounds {0:0.##} {1:0.##} {2:0.##} {3:0.##}", minX, minY, maxX, maxY));
        if (_inst == null) { var go = new GameObject("OverviewMode"); DontDestroyOnLoad(go); _inst = go.AddComponent<OverviewMode>(); }
    }

    void Awake()
    {
        var u = Application.absoluteURL ?? "";
        _cx = Num(u, "cx="); _cy = Num(u, "cy="); _osize = Num(u, "osize=");
    }

    static float Num(string u, string key)
    {
        int i = u.IndexOf(key);
        while (i > 0 && char.IsLetterOrDigit(u[i - 1])) i = u.IndexOf(key, i + 1);   // "cx=" must not match "xcx="
        if (i < 0) return float.NaN;
        var s = u.Substring(i + key.Length).Split('&', '#')[0];
        return float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : float.NaN;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var cf = cam.GetComponent<CameraFollow>();
        if (cf != null && cf.enabled) cf.enabled = false;

        var b = Bounds;
        float cx = float.IsNaN(_cx) ? b.center.x : _cx, cy = float.IsNaN(_cy) ? b.center.y : _cy;
        float fit = Mathf.Max(b.height * 0.5f + 1f, (b.width * 0.5f + 1f) / Mathf.Max(0.3f, cam.aspect));
        cam.orthographicSize = float.IsNaN(_osize) ? Mathf.Max(3f, fit) : Mathf.Max(0.5f, _osize);
        cam.transform.position = new Vector3(cx, cy, cam.transform.position.z);

        // racers: invisible (body, name tag, ring, trail, held weapon are all children) and frozen
        foreach (var r in RacerBody.All)
        {
            if (r == null) continue;
            var rb = r.GetComponent<Rigidbody2D>();
            if (rb != null && rb.simulated) { rb.linearVelocity = Vector2.zero; rb.simulated = false; }
            foreach (var rd in r.GetComponentsInChildren<Renderer>()) if (rd.enabled) rd.enabled = false;
        }

        // HUD, touch buttons, countdown, toasts: every screen-space canvas off (rescanned: panels are created lazily)
        if ((_scanT -= Time.unscaledDeltaTime) <= 0f)
        {
            _scanT = 0.25f;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && c.renderMode != RenderMode.WorldSpace) c.enabled = false;
            foreach (var t in FindObjectsByType<PlayerNameTag>(FindObjectsSortMode.None))
                t.gameObject.SetActive(false);   // the tag re-enables its own renderer every frame
        }
    }
}
