using System.Collections.Generic;
using UnityEngine;

/// Visual-only dressing for hand maps with zones: depth shading inside rock + dark rims,
/// grass/snow/moss caps on top surfaces, icicles/vines/stalactites under ceilings,
/// and zone props (cherry trees, lanterns, crystals, ferns, bamboo, mine carts/beams) with glows.
/// No colliders, nothing here touches gameplay or the bots' NavGraph.
public static class ZoneDressing
{
    const int PX = 8;                      // shade texture pixels per world unit
    const float PPU = 16f;                 // decor pixel art: 16 px = 1 unit
    static Dictionary<string, Sprite> _spr;

    static void LoadAtlas()
    {
        // runtime-made sprites die with a scene change (asset unload) → rebuild if the cache went stale
        if (_spr != null && _spr.TryGetValue("glow", out var probe) && probe != null) return;
        _spr = new Dictionary<string, Sprite>();
        var tex = Resources.Load<Texture2D>("Decor/decor_atlas");
        var js = Resources.Load<TextAsset>("Decor/decor_atlas");
        if (tex == null || js == null) return;
        tex.filterMode = FilterMode.Point; tex.wrapMode = TextureWrapMode.Clamp;
        var man = JsonUtility.FromJson<Manifest>(js.text);
        foreach (var e in man.sprites)
        {
            Vector2 pivot = new Vector2(0.5f, 0f);
            if (e.name.StartsWith("hang_")) pivot = new Vector2(0.5f, 1f);
            else if (e.name == "glow") pivot = new Vector2(0.5f, 0.5f);
            else if (e.name.StartsWith("cap_")) pivot = new Vector2(0.5f, CapBody(e.name) / (float)e.h);
            else if (e.name == "beam_h") pivot = new Vector2(0.5f, 1f);
            _spr[e.name] = Sprite.Create(tex, new Rect(e.x, e.y, e.w, e.h), pivot, PPU, 0, SpriteMeshType.FullRect);
        }
        HanamiDress.AddSprites(_spr, PPU);
        ZoneDressingSprites.Map = _spr;
    }
    [System.Serializable] class Entry { public string name; public int x, y, w, h; }
    [System.Serializable] class Manifest { public Entry[] sprites; }

    static int CapBody(string n)
    {
        if (n.StartsWith("cap_sakura") || n.StartsWith("cap_snow") || n.StartsWith("cap_moss")) return 5;
        if (n.StartsWith("cap_crimson") || n.StartsWith("cap_roof") || n.StartsWith("cap_vermilion")) return 4;
        return 3;
    }

    /// zone theme -> visual family
    public static string Family(string theme)
    {
        switch (theme)
        {
            case "ice": return "ice";
            case "crimson": return "crimson";
            case "grotto": return "grotto";
            case "bamboo": return "bamboo";
            case "mine": case "cellar": return "mine";
            case "cave": return "cave";
            case "roofs": return "roof";
            case "sakura": case "town": case "shrine": return "sakura";
            case "hanami": return "vermilion";
        }
        return null;
    }

    static string ThemeAt(List<ZoneData> zones, float x, float y) => ZoneAt(zones, x, y)?.theme;

    /// Zone containing the point, else the nearest zone within maxDist (rock walls between two zones
    /// belong to neither rectangle but should still look like their neighbours).
    public static ZoneData ZoneAt(List<ZoneData> zones, float x, float y, float maxDist = 8f)
    {
        if (zones == null) return null;
        ZoneData best = null; float bd = maxDist;
        foreach (var z in zones)
        {
            if (x >= z.x0 && x <= z.x1 && y >= z.y0 && y <= z.y1) return z;
            float dx = Mathf.Max(z.x0 - x, 0f, x - z.x1), dy = Mathf.Max(z.y0 - y, 0f, y - z.y1);
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            if (d < bd) { bd = d; best = z; }
        }
        return best;
    }

    // deterministic hash noise
    static float H(int a, int b, int s = 0)
    {
        unchecked { uint h = (uint)(a * 374761393 + b * 668265263 + s * 1442695041); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xFFFFFF) / 16777216f; }
    }

    // ── grid ──
    static int _gx0, _gy0, _gw, _gh; static bool[] _solid;
    static bool Solid(int px, int py)
    {
        if (px < 0 || py < 0 || px >= _gw || py >= _gh) return true;
        return _solid[py * _gw + px];
    }
    static bool SolidW(float x, float y) => Solid(Mathf.FloorToInt((x - _gx0) * PX), Mathf.FloorToInt((y - _gy0) * PX));

    static List<Rect> _blockers;   // gameplay objects props must keep clear of
    static bool Blocked(Rect r) { foreach (var b in _blockers) if (b.Overlaps(r)) return true; return false; }
    static bool AirBox(float x0, float y0, float x1, float y1)
    {
        for (float x = x0; x <= x1; x += 0.25f) for (float y = y0; y <= y1; y += 0.25f) if (SolidW(x, y)) return false;
        return true;
    }

    public static void Dress(Transform root, LevelData level)
    {
        if (level == null) return;
        LoadAtlas(); if (_spr == null || _spr.Count == 0) return;
        var zones = level.zones;
        // P6: zoneless maps (hub / tower / arena) still get rock shading + a top lip on the floor
        // from one virtual zone picked by the level theme (no auto props / hangers there: those maps are hand-dressed)
        bool lipOnly = zones == null || zones.Count == 0;
        if (lipOnly)
            zones = new List<ZoneData> { new ZoneData { theme = level.theme == "oni" ? "cave" : level.theme == "dawn" ? "shrine" : "town",
                                                         x0 = -1e5f, y0 = -1e5f, x1 = 1e5f, y1 = 1e5f } };

        // ── rasterise solid rock ──
        float minX = 1e9f, minY = 1e9f, maxX = -1e9f, maxY = -1e9f;
        foreach (var b in level.blocks)
        {
            if (b.Type != BlockType.Ground) continue;
            minX = Mathf.Min(minX, b.x - b.w / 2); maxX = Mathf.Max(maxX, b.x + b.w / 2);
            minY = Mathf.Min(minY, b.y - b.h / 2); maxY = Mathf.Max(maxY, b.y + b.h / 2);
        }
        if (minX > maxX) return;
        _gx0 = Mathf.FloorToInt(minX) - 1; _gy0 = Mathf.FloorToInt(minY) - 1;
        _gw = (Mathf.CeilToInt(maxX) + 1 - _gx0) * PX; _gh = (Mathf.CeilToInt(maxY) + 1 - _gy0) * PX;
        _solid = new bool[_gw * _gh];
        foreach (var b in level.blocks)
        {
            if (b.Type != BlockType.Ground) continue;
            int x0 = Mathf.RoundToInt((b.x - b.w / 2 - _gx0) * PX), x1 = Mathf.RoundToInt((b.x + b.w / 2 - _gx0) * PX);
            int y0 = Mathf.RoundToInt((b.y - b.h / 2 - _gy0) * PX), y1 = Mathf.RoundToInt((b.y + b.h / 2 - _gy0) * PX);
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(_gh, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(_gw, x1); x++) _solid[y * _gw + x] = true;
        }
        // the outer frame (outside the rock bounding box) counts as air for the map's border rows
        _blockers = new List<Rect>();
        foreach (var b in level.blocks)
        {
            if (b.Type == BlockType.Ground) continue;
            var r = new Rect(b.x - b.w / 2, b.y - b.h / 2, b.w, b.h);
            if (b.Type == BlockType.Saw) r = new Rect(b.x - b.distance - 1, b.y - 1, b.distance * 2 + 2, 2);
            if (b.Type == BlockType.MovingH) r = new Rect(r.x - b.distance, r.y, r.width + b.distance * 2, r.height);
            if (b.Type == BlockType.MovingV) r = new Rect(r.x, r.y - b.distance, r.width, r.height + b.distance * 2);
            if (b.Type == BlockType.Rope) r = new Rect(b.x - b.h, b.y - b.h, b.h * 2, b.h * 2);
            _blockers.Add(r);
        }

        var holder = new GameObject("ZoneDressing").transform;
        holder.SetParent(root, false);

        HanamiDress.Active = false;
        foreach (var z in zones) if (Family(z.theme) == "vermilion") HanamiDress.Active = true;
        BuildShade(holder);
        // platforms get caps too (thin wood planks in the grotto/ice read better with moss/snow)
        var plats = new List<BlockData>();
        if (!lipOnly) foreach (var b in level.blocks) if (b.Type == BlockType.Platform) plats.Add(b);

        var rng = 0;
        // ── scan surfaces column by column (unit steps) ──
        int unitsW = _gw / PX, unitsH = _gh / PX;
        var tops = new List<(float x0, float x1, float y)>();      // runs of top surface
        var bottoms = new List<(float x0, float x1, float y)>();
        for (int py = 1; py < _gh; py++)
        {
            // top surface: solid at py-1, air at py ; bottom: air at py-1, solid at py
            int runT = -1, runB = -1;
            for (int px = 0; px <= _gw; px++)
            {
                bool t = px < _gw && Solid(px, py - 1) && !Solid(px, py) && py < _gh - 1;
                bool bt = px < _gw && !Solid(px, py - 1) && Solid(px, py) && py > 1;
                if (t && runT < 0) runT = px;
                if (!t && runT >= 0) { tops.Add((_gx0 + runT / (float)PX, _gx0 + px / (float)PX, _gy0 + py / (float)PX)); runT = -1; }
                if (bt && runB < 0) runB = px;
                if (!bt && runB >= 0) { bottoms.Add((_gx0 + runB / (float)PX, _gx0 + px / (float)PX, _gy0 + py / (float)PX)); runB = -1; }
            }
        }
        foreach (var p in plats) tops.Add((p.x - p.w / 2, p.x + p.w / 2, p.y + p.h / 2));

        // caps
        foreach (var t in tops)
        {
            float len = t.x1 - t.x0; if (len < 0.4f) continue;
            string fam = Family(ThemeAt(zones, (t.x0 + t.x1) / 2, t.y - 0.1f)); if (fam == null) continue;
            string cap = fam == "ice" ? "snow" : fam == "grotto" || fam == "bamboo" ? "moss" : fam;
            int n = Mathf.Max(1, Mathf.RoundToInt(len)); float sx = len / n;
            for (int i = 0; i < n; i++)
            {
                float cx = t.x0 + sx * (i + 0.5f);
                int v = (int)(H(Mathf.RoundToInt(cx * 4), Mathf.RoundToInt(t.y * 4)) * 3) % 3;
                var sr = Put(holder, "cap_" + cap + "_" + v, new Vector3(cx, t.y, -0.07f), 1);
                if (sr != null) sr.transform.localScale = new Vector3(sx, 1f, 1f);
            }
        }

        if (lipOnly) return;

        // hangers under ceilings
        foreach (var bt in bottoms)
        {
            string fam = Family(ThemeAt(zones, (bt.x0 + bt.x1) / 2, bt.y - 0.5f)); if (fam == null) continue;
            for (float x = Mathf.Ceil(bt.x0) + 0.5f; x < bt.x1 - 0.3f; x += 1f)
            {
                float h = H(Mathf.RoundToInt(x * 2), Mathf.RoundToInt(bt.y * 2), 3);
                if (h > (fam == "grotto" || fam == "bamboo" ? 0.45f : 0.32f)) continue;
                // clear air below?
                float clear = 0; while (clear < 6f && !SolidW(x, bt.y - clear - 0.1f)) clear += 0.5f;
                if (clear < 2.5f) continue;
                int size = clear > 5f ? 2 : clear > 3.5f ? 1 : 0;
                size = Mathf.Min(size, (int)(H(Mathf.RoundToInt(x), Mathf.RoundToInt(bt.y), 5) * 3));
                string name;
                switch (fam)
                {
                    case "ice": name = "hang_icicle_" + size; break;
                    case "crimson": name = "hang_stal_" + size; break;   // not red crystals: those read as the real ceiling spikes
                    case "grotto": case "bamboo": name = "hang_vine_" + size; break;
                    case "cave": name = "hang_stalp_" + size; break;
                    case "mine": name = H(Mathf.RoundToInt(x), 7, 9) < 0.18f && clear > 3f ? "hang_lantern_0" : "hang_stal_" + size; break;
                    case "sakura": case "roof": if (H(Mathf.RoundToInt(x), 9, 9) > 0.35f || clear < 3.5f) continue; name = "hang_paper_0"; break;
                    case "vermilion": if (H(Mathf.RoundToInt(x), 9, 9) > 0.55f || clear < 3f) continue; name = "hang_paper_0"; break;
                    default: continue;
                }
                if (Blocked(new Rect(x - 0.4f, bt.y - 1.5f, 0.8f, 1.5f))) continue;
                var hs = Put(holder, name, new Vector3(x, bt.y + 0.06f, 0.02f), -1, 0.92f);
                if (hs != null && fam == "crimson") hs.color = new Color(0.75f, 0.42f, 0.5f);
                if (name == "hang_lantern_0") Glow(holder, new Vector3(x, bt.y - 1.1f, 0.03f), new Color(1f, 0.75f, 0.35f, 0.45f), 3.2f);
                if (name == "hang_paper_0") Glow(holder, new Vector3(x, bt.y - 0.6f, 0.03f), new Color(1f, 0.45f, 0.4f, 0.4f), 2.4f);
            }
        }

        // props on tops
        foreach (var t in tops)
        {
            string theme = ThemeAt(zones, (t.x0 + t.x1) / 2, t.y - 0.1f);
            string fam = Family(theme); if (fam == null) continue;
            float last = -99;
            for (float x = Mathf.Ceil(t.x0 * 2) / 2f + 0.5f; x < t.x1 - 0.5f; x += 0.5f)
            {
                float h = H(Mathf.RoundToInt(x * 2), Mathf.RoundToInt(t.y * 2), 11);
                string name = PickProp(fam, theme, H(Mathf.RoundToInt(x * 2), Mathf.RoundToInt(t.y * 2), 13), out float need, out float halfW, out Color glow);
                if (name == null) continue;
                if (x - last < halfW + 1.6f) continue;
                if (h > PropDensity(fam)) continue;
                if (x - halfW < t.x0 + 0.1f || x + halfW > t.x1 - 0.1f) continue;
                if (!AirBox(x - halfW, t.y + 0.2f, x + halfW, t.y + need)) continue;
                if (Blocked(new Rect(x - halfW - 0.6f, t.y - 0.2f, halfW * 2 + 1.2f, need + 0.6f))) continue;
                last = x;
                bool flip = H(Mathf.RoundToInt(x * 3), 1, 17) < 0.5f;
                var sr = Put(holder, name, new Vector3(x, t.y - 0.12f, 0.05f), -2, 0.9f);
                if (sr != null && flip && !name.StartsWith("torii")) sr.flipX = true;
                if (glow.a > 0) Glow(holder, new Vector3(x, t.y + need * 0.45f, 0.06f), glow, need * 1.4f + 1.2f);
            }
        }

        // vermilion shrine: red railings along open walkways (behind props and runners)
        foreach (var t in tops)
        {
            if (Family(ThemeAt(zones, (t.x0 + t.x1) / 2, t.y - 0.1f)) != "vermilion") continue;
            float s0 = -1f;
            for (float x = Mathf.Ceil(t.x0 * 2f) / 2f; x <= t.x1; x += 0.5f)
            {
                bool ok = x + 0.5f <= t.x1 - 0.15f && AirBox(x, t.y + 0.2f, x + 0.5f, t.y + 2.3f) && !Blocked(new Rect(x - 0.2f, t.y - 0.1f, 0.9f, 1.6f));
                if (ok && s0 < 0f) s0 = x;
                if (!ok && s0 >= 0f) { if (x - s0 >= 2f) HanamiDress.Railing(holder, s0 + 0.15f, x - 0.15f, t.y); s0 = -1f; }
            }
        }

        // mine beams: posts + crossbar in low tunnels
        foreach (var t in tops)
        {
            string fam = Family(ThemeAt(zones, (t.x0 + t.x1) / 2, t.y - 0.1f)); if (fam != "mine") continue;
            for (float x = Mathf.Ceil(t.x0) + 1f; x < t.x1 - 1f; x += 1f)
            {
                if (H(Mathf.RoundToInt(x), Mathf.RoundToInt(t.y), 21) > 0.22f) continue;
                float hgt = 0; while (hgt < 9f && !SolidW(x, t.y + hgt + 0.1f)) hgt += 0.25f;
                if (hgt < 3f || hgt > 8f) continue;
                // ceiling must also be solid 2 units to the right
                if (!AirBox(x, t.y + 0.2f, x + 2.2f, t.y + hgt - 0.3f) || !SolidW(x + 2.2f, t.y + hgt + 0.1f)) continue;
                if (Blocked(new Rect(x - 0.3f, t.y, 2.8f, hgt))) continue;
                for (int s = 0; s < 2; s++)
                {
                    var post = Put(holder, "beam_v", new Vector3(x + s * 2.2f, t.y - 0.05f, 0.07f), -3, 0.75f);
                    if (post != null) post.transform.localScale = new Vector3(1f, (hgt + 0.1f), 1f);
                }
                var bar = Put(holder, "beam_h", new Vector3(x + 1.1f, t.y + hgt + 0.02f, 0.07f), -3, 0.75f);
                if (bar != null) bar.transform.localScale = new Vector3(2.6f, 1.2f, 1f);
                x += 4f;
            }
        }
        _blockers = null; _solid = null;
    }

    static float PropDensity(string fam)
    {
        switch (fam) { case "sakura": return 0.42f; case "vermilion": return 0.5f; case "bamboo": return 0.6f; case "grotto": return 0.55f; case "roof": return 0.15f; case "mine": return 0.32f; default: return 0.4f; }
    }

    static string PickProp(string fam, string theme, float r, out float need, out float halfW, out Color glow)
    {
        glow = new Color(0, 0, 0, 0); need = 1f; halfW = 0.6f;
        switch (fam)
        {
            case "sakura":
                if (theme == "shrine" && r < 0.12f) { need = 2.4f; halfW = 1.4f; return "torii"; }
                if (r < 0.40f) { need = 3.1f; halfW = 1.5f; return "tree_sakura_" + (r < 0.2f ? 0 : 1); }
                if (r < 0.65f) { need = 1.7f; halfW = 0.5f; glow = new Color(1f, 0.8f, 0.45f, 0.35f); return "lantern_stone"; }
                need = 0.7f; halfW = 0.65f; return "bush_" + (r < 0.82f ? 0 : 1);
            case "vermilion":
                if (r < 0.16f) { need = 2.4f; halfW = 1.4f; return "torii"; }
                if (r < 0.50f) { need = 3.1f; halfW = 1.5f; return "tree_sakura_" + (r < 0.33f ? 0 : 1); }
                if (r < 0.78f) { need = 1.7f; halfW = 0.5f; glow = new Color(1f, 0.8f, 0.45f, 0.35f); return "lantern_stone"; }
                need = 0.7f; halfW = 0.65f; return "bush_" + (r < 0.9f ? 0 : 1);
            case "roof":
                need = 1.7f; halfW = 0.5f; glow = new Color(1f, 0.8f, 0.45f, 0.35f); return "lantern_stone";
            case "ice":
                if (r < 0.6f) { need = 1.4f; halfW = 0.75f; glow = new Color(0.6f, 0.85f, 1f, 0.28f); return "crystal_ice_" + (r < 0.3f ? 0 : 1); }
                need = 0.5f; halfW = 0.65f; return "snowpile";
            case "crimson":
                need = 1.4f; halfW = 0.75f; glow = new Color(1f, 0.72f, 0.3f, 0.3f); return "crystal_red_" + (r < 0.5f ? 0 : 1);
            case "cave":
                if (r < 0.45f) { need = 1.4f; halfW = 0.75f; glow = new Color(0.75f, 0.5f, 1f, 0.3f); return "crystal_cave_" + (r < 0.22f ? 0 : 1); }
                if (r < 0.75f) { need = 0.7f; halfW = 0.4f; glow = new Color(0.6f, 0.9f, 1f, 0.18f); return "mushroom_" + (int)(r * 10 % 3); }
                need = 0.5f; halfW = 0.5f; return "rocks_" + (r < 0.88f ? 0 : 1);
            case "grotto":
                if (r < 0.4f) { need = 1f; halfW = 0.55f; return "fern_" + (r < 0.2f ? 0 : 1); }
                if (r < 0.65f) { need = 1.2f; halfW = 0.4f; glow = new Color(0.5f, 1f, 0.9f, 0.3f); return "glowplant"; }
                need = 0.7f; halfW = 0.4f; glow = new Color(1f, 0.6f, 0.9f, 0.18f); return "mushroom_" + (int)(r * 10 % 3);
            case "bamboo":
                if (r < 0.65f) { need = 4.1f; halfW = 0.3f; return "bamboo_" + (r < 0.32f ? 0 : 1); }
                need = 1f; halfW = 0.55f; return "fern_" + (r < 0.82f ? 0 : 1);
            case "mine":
                if (r < 0.25f) { need = 0.9f; halfW = 0.45f; return "crate"; }
                if (r < 0.42f) { need = 0.9f; halfW = 0.4f; return "barrel"; }
                if (r < 0.62f) { need = 1.9f; halfW = 0.35f; glow = new Color(1f, 0.72f, 0.35f, 0.4f); return "lantern_post"; }
                if (r < 0.78f) { need = 1.2f; halfW = 0.95f; return "cart"; }
                need = 0.5f; halfW = 0.5f; return "rocks_" + (r < 0.9f ? 0 : 1);
        }
        return null;
    }

    static SpriteRenderer Put(Transform parent, string name, Vector3 pos, int order, float bright = 1f)
    {
        if (!_spr.TryGetValue(name, out var sp)) return null;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp; sr.sortingOrder = order; sr.color = new Color(bright, bright, bright, 1f);
        return sr;
    }

    static void Glow(Transform parent, Vector3 pos, Color c, float size)
    {
        var sr = Put(parent, "glow", pos, -4);
        if (sr == null) return;
        sr.color = c; sr.transform.localScale = Vector3.one * (size / 2f);   // glow sprite is 2 units wide
        BeatClock.PulseGlow(sr);   // U69 downbeat pulse
    }

    /// One texture over the whole map: rock darkens with depth (dithered steps) and gets a dark rim
    /// on sides/undersides, so caves read as hollow spaces cut into solid mountain.
    static Texture2D _shadeTex;
    static void BuildShade(Transform parent)
    {
        int W = _gw, Hh = _gh;
        var dist = new int[W * Hh];
        var q = new Queue<int>();
        for (int i = 0; i < dist.Length; i++)
        {
            if (!_solid[i]) { dist[i] = 0; q.Enqueue(i); } else dist[i] = int.MaxValue;
        }
        // map frame is not air: if there is no air at all nothing gets shaded
        while (q.Count > 0)
        {
            int i = q.Dequeue(); int x = i % W, y = i / W, d = dist[i] + 1;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= W || ny >= Hh) continue;
                    int j = ny * W + nx; if (dist[j] > d) { dist[j] = d; q.Enqueue(j); }
                }
        }
        if (_shadeTex != null) { if (Application.isPlaying) Object.Destroy(_shadeTex); else Object.DestroyImmediate(_shadeTex); }   // one shade texture per map, not one leaked per race
        var tex = _shadeTex = new Texture2D(W, Hh, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point; tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[W * Hh];
        int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        if (HanamiDress.Active) { HanamiDress.Shade(px, dist, _solid, W, Hh, _gx0, _gy0, PX); goto apply; }
        for (int y = 0; y < Hh; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                if (!_solid[i]) { px[i] = new Color32(0, 0, 0, 0); continue; }
                int d = dist[i];
                bool airAbove = y + 1 < Hh && !_solid[i + W];
                bool airAbove2 = y + 2 < Hh && !_solid[i + 2 * W];
                if (d <= 1 && !airAbove && !airAbove2) { px[i] = new Color32(14, 8, 22, 215); continue; }   // rim on sides / undersides
                if (d == 2 && !airAbove2 && (y + 3 >= Hh || _solid[i + 3 * W])) { px[i] = new Color32(14, 8, 22, 90); continue; }
                float a = Mathf.Clamp01((d - 5f) / 36f) * 0.62f;
                float th = (bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
                float step = 0.09f; float lo = Mathf.Floor(a / step) * step; float frac = (a - lo) / step;
                a = lo + (frac > th ? step : 0f);
                px[i] = new Color32(10, 6, 20, (byte)(a * 255));
            }
        apply:
        tex.SetPixels32(px); tex.Apply(false, true);
        var go = new GameObject("RockShade");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(_gx0, _gy0, -0.05f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, W, Hh), Vector2.zero, PX, 0, SpriteMeshType.FullRect);
        sr.sortingOrder = 1;
        if (Application.isBatchMode) { int ns = 0, na = 0; foreach (var c in px) { if (c.a > 0) na++; } foreach (var v in _solid) if (v) ns++; Debug.Log($"[SHADE] {W}x{Hh} solid={ns} shaded={na} pos={go.transform.position}"); }
    }
}
