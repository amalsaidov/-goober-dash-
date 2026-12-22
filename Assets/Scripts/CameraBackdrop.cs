using UnityEngine;

/// World-space night-town backdrop for gameplay. Follows the camera and scales to
/// cover the viewport (any aspect, incl. phone portrait), sitting far behind the
/// track so platforms/characters render in front. Gives the race the same pixel-art
/// night-town look as the menu, while still scrolling gameplay on top.
[DisallowMultipleComponent]
public class CameraBackdrop : MonoBehaviour
{
    Camera _cam;
    SpriteRenderer _sr;
    Vector3 _origin; bool _hasOrigin;
    public float parallaxX = 0.03f, parallaxY = 0.10f;

    static CameraBackdrop _inst;
    void Awake()
    {
        if (_inst != null && _inst != this) { Destroy(gameObject); return; }   // exactly one full-screen backdrop
        _inst = this;
        _cam = Camera.main;
        _sr = GetComponent<SpriteRenderer>();
        // Build the sprite at runtime from a power-of-two copy (2048x1024, mirrored padding) and
        // show only the original 1536x1024 region with a FullRect mesh. The NPOT original showed a
        // stretched/smeared band on the right ~1/8 of the screen on WebGL (Kris, 2026-12-17).
        // Gameplay uses the NIGHT town; the menu keeps the sunset town (Kris: they must differ).
        var tex = Resources.Load<Texture2D>("Backgrounds/night_town_pot");
        if (_sr != null && tex != null)
        {
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            _sr.sprite = Sprite.Create(tex, new Rect(0, 0, 1774, 887), new Vector2(0.5f, 0.5f), 100f,
                                       0, SpriteMeshType.FullRect);
        }
    }

    // ── per-zone backdrops (hand maps): two overlay children cross-fade over the map's base backdrop ──
    SpriteRenderer[] _ov; int _ovActive = -1; string _zoneTheme, _pendingTheme = "\u0000"; float _zoneCheckT, _pendingT;
    static readonly System.Collections.Generic.Dictionary<string, Sprite> _zoneSprites = new System.Collections.Generic.Dictionary<string, Sprite>();
    static string BgFor(string theme)
    {
        switch (theme)
        {
            case "ice": return "zone_ice";
            case "crimson": return "zone_crimson";
            case "grotto": case "bamboo": return "zone_grotto";
            case "mine": case "cellar": case "cave": return "zone_mine";
            case "sakura": return "zone_sakura";
        }
        return null;
    }
    Sprite ZoneSprite(string file)
    {
        if (_zoneSprites.TryGetValue(file, out var sp) && sp != null) return sp;
        var tex = Resources.Load<Texture2D>("Backgrounds/" + file);
        if (tex == null || _sr == null || _sr.sprite == null) return null;
        tex.filterMode = FilterMode.Point; tex.wrapMode = TextureWrapMode.Clamp;
        float ppu = tex.width / Mathf.Max(0.01f, _sr.sprite.bounds.size.x);   // same world size as the base backdrop
        sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        _zoneSprites[file] = sp;
        return sp;
    }
    // Kris 2026-12-19: zone backdrops switched abruptly and looked off-theme. Now the blend is SPATIAL: every zone
    // within BLEND units of the camera contributes by distance, so walking from the town into a cave fades the
    // cave in over ~9 u of track (no timers, no flicker at borders). Outside every zone we keep the last mix
    // (no night sky flashing in tunnels). The procedural panels are darkened so they sit under the painted town.
    const float BLEND = 9f;
    readonly System.Collections.Generic.Dictionary<string, float> _w = new System.Collections.Generic.Dictionary<string, float>();
    float[] _ovTarget = new float[2];
    static float Tint(string file) => file == "zone_mine" || file == "zone_crimson" || file == "zone_ice" ? 0.55f : 0.66f;

    void UpdateZone(Vector3 camPos, bool instant = false)
    {
        var zones = RuntimeLevelBuilder.CurrentZones;
        EnsureOverlays();
        _w.Clear();
        float total = 0f;
        if (zones != null)
            foreach (var z in zones)
            {
                float dx = camPos.x < z.x0 ? z.x0 - camPos.x : camPos.x > z.x1 ? camPos.x - z.x1 : 0f;
                float dy = camPos.y < z.y0 ? z.y0 - camPos.y : camPos.y > z.y1 ? camPos.y - z.y1 : 0f;
                float k = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / BLEND);
                if (k <= 0f) continue;
                k = k * k * (3f - 2f * k);                       // smoothstep
                string key = BgFor(z.theme) ?? "";
                _w.TryGetValue(key, out var old);
                if (k > old) { total += k - old; _w[key] = k; }
            }
        if (total > 0.001f)
        {
            // two strongest panels (the town = base sprite, key "")
            string a = null, b = null; float wa = 0f, wb = 0f;
            foreach (var kv in _w)
            {
                if (kv.Key.Length == 0) continue;
                if (kv.Value > wa) { b = a; wb = wa; a = kv.Key; wa = kv.Value; }
                else if (kv.Value > wb) { b = kv.Key; wb = kv.Value; }
            }
            // each panel's opacity = its own proximity (inside its zone = fully opaque); the town is the base
            // underneath, so it never 'leaks' into a cave just because a town zone is nearby too.
            if (wa > 0f && wb > 0f && wa + wb > 1f) wb = Mathf.Max(0f, 1f - wa) + wb * 0.25f;
            SetSlotTargets(a, wa, b, wb);
        }
        else if (zones == null || zones.Count == 0) SetSlotTargets(null, 0f, null, 0f);
        // else: between zones → keep the current mix

        float rate = instant ? 99f : 1.5f;
        for (int i = 0; i < 2; i++)
        {
            var c = _ov[i].color;
            c.a = Mathf.MoveTowards(c.a, _ovTarget[i], Time.deltaTime * rate);
            if (instant) c.a = _ovTarget[i];
            _ov[i].color = c;
            _ov[i].enabled = c.a > 0.003f;   // perf: a transparent full-screen quad still costs fill-rate on phones
        }
        // perf: an opaque zone panel hides everything beneath it — don't draw the town / lower panel under it
        int topI = _ov[0].sortingOrder >= _ov[1].sortingOrder ? 0 : 1;
        bool covered = _ov[topI].enabled && _ov[topI].color.a >= 0.995f;
        if (_sr != null) _sr.enabled = !covered;
        if (covered) _ov[1 - topI].enabled = false;
        UpdateFloorFade();
    }

    void EnsureOverlays()
    {
        if (_ov != null) return;
        _ov = new SpriteRenderer[2];
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject("ZoneBackdrop" + i);
            go.transform.SetParent(transform, false);
            _ov[i] = go.AddComponent<SpriteRenderer>();
            _ov[i].sortingOrder = (_sr != null ? _sr.sortingOrder : -50) + 1 + i;
            _ov[i].color = new Color(0.7f, 0.7f, 0.75f, 0f);
        }
    }

    string[] _slotFile = new string[2];
    void SetSlotTargets(string a, float wa, string b, float wb)
    {
        _ovTarget[0] = _ovTarget[1] = 0f;
        Slot(a, wa, a, b); Slot(b, wb, a, b);   // no per-frame tuple array (GC on WebGL)
        // the stronger panel draws on top
        int top = _ovTarget[0] >= _ovTarget[1] ? 0 : 1;
        int baseOrder = _sr != null ? _sr.sortingOrder : -50;
        _ov[top].sortingOrder = baseOrder + 2; _ov[1 - top].sortingOrder = baseOrder + 1;
    }
    void Slot(string file, float w, string a, string b)
    {
        {
            if (file == null || w <= 0f) return;
            int slot = _slotFile[0] == file ? 0 : _slotFile[1] == file ? 1 : -1;
            if (slot < 0)
            {
                // reuse the fainter slot that isn't wanted this frame
                int s0 = (_slotFile[0] == a || _slotFile[0] == b) ? 1 : (_slotFile[1] == a || _slotFile[1] == b) ? 0 : (_ov[0].color.a <= _ov[1].color.a ? 0 : 1);
                var spr = ZoneSprite(file); if (spr == null) return;
                slot = s0; _slotFile[slot] = file; _ov[slot].sprite = spr;
                float t = Tint(file); var c = _ov[slot].color; _ov[slot].color = new Color(t, t, t * 1.08f, c.a);
            }
            _ovTarget[slot] = Mathf.Clamp01(w);
        }
    }

    // The painted town has a walkway along its bottom: under a pit it read as solid floor. A dark gradient over the
    // lower part of the BACKDROP (still behind every world object) makes pits read as drops.
    SpriteRenderer _fade; static Sprite _fadeSpr;
    void UpdateFloorFade()
    {
        if (_cam == null) return;
        if (_fade == null)
        {
            if (_fadeSpr == null)
            {
                var t = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < 64; y++) { float k = 1f - y / 63f; t.SetPixel(0, y, new Color(0.02f, 0.02f, 0.06f, Mathf.SmoothStep(0f, 0.88f, k))); }
                t.Apply();
                _fadeSpr = Sprite.Create(t, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0f), 64f, 0, SpriteMeshType.FullRect);
            }
            var go = new GameObject("FloorFade");
            _fade = go.AddComponent<SpriteRenderer>(); _fade.sprite = _fadeSpr;
            _fade.sortingOrder = (_sr != null ? _sr.sortingOrder : -50) + 4;
        }
        float h = _cam.orthographicSize * 2f, w = h * _cam.aspect;
        var p = _cam.transform.position;
        _fade.transform.position = new Vector3(p.x, p.y - _cam.orthographicSize - 0.05f, 8.9f);
        _fade.transform.localScale = new Vector3(w + 1f, h * 0.42f, 1f);   // sprite is 1 x 1 unit (64 px @ 64 ppu)
    }

    /// Edit-mode screenshots (ShotTest): set up and apply the zone mix instantly for this camera.
    public void RenderFor(Camera cam)
    {
        _cam = cam; if (_sr == null) Awake(); _cam = cam;
        _hasOrigin = false;
        UpdateZone(cam.transform.position, true);
        LateUpdate();
    }

    void LateUpdate()
    {
        if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
        var p = _cam.transform.position;
        UpdateZone(p);
        if (!_hasOrigin) { _origin = p; _hasOrigin = true; }

        transform.position = new Vector3(p.x, p.y, 9f);   // far layer; sortingOrder gives depth
        if (_sr != null && _sr.sprite != null)
        {
            float h = _cam.orthographicSize * 2f;
            float w = h * _cam.aspect;
            Vector2 b = _sr.sprite.bounds.size;
            if (b.x > 0 && b.y > 0)
            {
                float s = Mathf.Max(w / b.x, h / b.y) * 1.22f;   // margin = room for parallax
                transform.localScale = new Vector3(s, s, 1f);
                // Parallax: the far town drifts slowly against camera motion (it used to be glued to the
                // camera, so falling/jumping felt like only the platforms moved). Clamped to the margin.
                float slackX = (b.x * s - w) * 0.5f - 0.05f, slackY = (b.y * s - h) * 0.5f - 0.05f;
                float ox = Mathf.Clamp(-(p.x - _origin.x) * parallaxX, -slackX, slackX);
                float oy = Mathf.Clamp(-(p.y - _origin.y) * parallaxY, -slackY, slackY);
                // wrap X smoothly so a long course doesn't pin the image at the edge
                if (slackX > 0.01f) ox = Mathf.PingPong(-(p.x - _origin.x) * parallaxX + slackX, slackX * 2f) - slackX;
                transform.position = new Vector3(p.x + ox, p.y + oy, 9f);
                return;
            }
        }
    }
}
