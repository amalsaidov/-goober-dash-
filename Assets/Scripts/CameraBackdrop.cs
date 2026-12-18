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

    void Awake()
    {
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
    void UpdateZone(Vector3 camPos)
    {
        var zones = RuntimeLevelBuilder.CurrentZones;
        _zoneCheckT -= Time.deltaTime;
        if (_zoneCheckT <= 0f)
        {
            _zoneCheckT = 0.25f;
            // Kris 2026-12-19: the backdrop flipped abruptly and showed the open night sky in tunnels between zones.
            // Now: the zone under the camera, else the nearest one within 10 u; outside all of them keep what we
            // have (never snap back to the town sky mid-cave), and only switch after the new zone held for 0.75 s.
            string file = _zoneTheme;
            var zd = ZoneDressing.ZoneAt(zones, camPos.x, camPos.y, 10f);
            if (zd != null) file = BgFor(zd.theme);
            else if (zones == null || zones.Count == 0) file = null;
            if (file != _zoneTheme && file != _pendingTheme) { _pendingTheme = file; _pendingT = 0f; }
            if (file == _zoneTheme) _pendingTheme = "\u0000";
            else if ((_pendingT += 0.25f) < 0.75f) file = _zoneTheme;
            if (file != _zoneTheme)
            {
                _zoneTheme = file;
                if (_ov == null)
                {
                    _ov = new SpriteRenderer[2];
                    for (int i = 0; i < 2; i++)
                    {
                        var go = new GameObject("ZoneBackdrop" + i);
                        go.transform.SetParent(transform, false);
                        _ov[i] = go.AddComponent<SpriteRenderer>();
                        _ov[i].sortingOrder = (_sr != null ? _sr.sortingOrder : -50) + 1 + i;
                        _ov[i].color = new Color(0.72f, 0.72f, 0.78f, 0f);   // a bit darker than the track so the foreground pops
                    }
                }
                int next = _ovActive == 0 ? 1 : 0;
                var spr = file != null ? ZoneSprite(file) : null;
                if (spr != null) { _ov[next].sprite = spr; _ovActive = next; _ov[next].sortingOrder = (_sr != null ? _sr.sortingOrder : -50) + 2; _ov[1 - next].sortingOrder = (_sr != null ? _sr.sortingOrder : -50) + 1; }
                else _ovActive = -1;
            }
        }
        if (_ov == null) return;
        for (int i = 0; i < 2; i++)
        {
            var c = _ov[i].color;
            float target = i == _ovActive ? 1f : (_ovActive >= 0 ? c.a : 0f);   // the old one stays under the new until covered
            if (_ovActive >= 0 && i != _ovActive && _ov[_ovActive].color.a >= 0.99f) target = 0f;
            c.a = Mathf.MoveTowards(c.a, target, Time.deltaTime * 0.7f);       // ~1.4 s soft cross-fade
            _ov[i].color = c;
            _ov[i].enabled = c.a > 0.003f;   // perf: a transparent full-screen quad still costs fill-rate on phones
        }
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
