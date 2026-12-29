using UnityEngine;

/// <summary>
/// Builds a playable track at RUNTIME from a <see cref="LevelData"/>.
/// This is the runtime twin of the hand-authored helpers in SceneSetup.cs
/// (Gnd/Plt/Mov/Spd/Bnc/Wll/Kz/CP/Fin). Track geometry is NOT networked —
/// every client builds its own copy locally, so this never touches NGO prefab
/// hashes. Everything is parented under one root so a level can be torn down
/// and rebuilt instantly (used by the editor's live preview and play-testing).
/// </summary>
public static class RuntimeLevelBuilder
{
    // Default colours — mirror SceneSetup's palette so built levels look native.
    static readonly Color C_GROUND   = new Color(0.14f, 0.50f, 0.32f);
    static readonly Color C_PLAT     = new Color(0.42f, 0.26f, 0.12f);
    static readonly Color C_PLAT_TOP = new Color(0.60f, 0.40f, 0.20f);
    static readonly Color C_BOUNCE   = new Color(1.00f, 0.45f, 0.08f);
    static readonly Color C_SPEED    = new Color(0.08f, 0.92f, 0.38f);
    static readonly Color C_WALL     = new Color(0.45f, 0.15f, 0.65f);

    static Sprite _white;
    static Sprite White
    {
        get
        {
            if (_white != null) return _white;
            var tex = new Texture2D(4, 4);
            var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = Color.white;
            tex.SetPixels(px); tex.Apply();
            _white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 4);
            _white.name = "RLB_White";
            return _white;
        }
    }

    static Sprite _checker;
    static Sprite Checker
    {
        get
        {
            if (_checker != null) return _checker;
            var tex = new Texture2D(8, 8);
            var px = new Color[64];
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    px[y * 8 + x] = ((x + y) % 2 == 0) ? Color.white : Color.black;
            tex.SetPixels(px); tex.filterMode = FilterMode.Point; tex.Apply();
            _checker = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(.5f, .5f), 8);
            _checker.name = "RLB_Checker";
            return _checker;
        }
    }

    static int GroundLayer
    {
        get
        {
            int l = LayerMask.NameToLayer("Ground");
            return l < 0 ? 0 : l;   // "Ground" is created+saved by SceneSetup
        }
    }

    // Tileable pixel textures so built levels match the main game (stone ground, wood platforms).
    static Sprite _stone, _wood;
    static Sprite LoadTile(string resPath, ref Sprite cache)
    {
        if (cache != null) return cache;
        var tex = Resources.Load<Texture2D>(resPath);
        if (tex == null) return null;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode   = TextureWrapMode.Repeat;
        cache = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                              new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect);   // 64 px = 1 unit; stone.png is an 8×8 pre-tiled sheet → 64× fewer quads on big rock masses (phones choked batching them)
        return cache;
    }

    // Visual-only tiled texture over a block (collider stays on the base sprite).
    static readonly System.Collections.Generic.Dictionary<string, Sprite> _zoneTiles = new System.Collections.Generic.Dictionary<string, Sprite>();
    static GameObject TexOverlay(Transform parent, BlockData b, bool wood, Color tint, string zoneTex = null)
    {
        Sprite tile = null;
        if (zoneTex != null)
        {
            _zoneTiles.TryGetValue(zoneTex, out var zs);
            tile = LoadTile("Textures/" + zoneTex, ref zs);
            if (zs != null) _zoneTiles[zoneTex] = zs;
        }
        if (tile == null)
            tile = wood ? LoadTile("Textures/wood", ref _wood)
                        : LoadTile("Textures/stone", ref _stone);
        if (tile == null) return null;
        var go = new GameObject("tex");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(b.x, b.y, b.Pos.z - 0.03f);
        go.transform.localScale = Vector3.one;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = tile;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.tileMode = SpriteTileMode.Continuous;
        sr.size = new Vector2(b.w, b.h);
        sr.color = tint;
        sr.sortingOrder = 0;
        return go;
    }

    static readonly Color TEX_STONE = new Color(0.72f, 0.75f, 0.82f);

    // Per-zone rock tint (hand maps carry zones; rock rectangles are split at zone borders by the map scripts).
    static System.Collections.Generic.List<ZoneData> _zones;
    /// Zones of the level being played (camera backdrop switches per zone).
    public static System.Collections.Generic.List<ZoneData> CurrentZones;
    public static System.Collections.Generic.List<DecorData> CurrentDecor;   // CameraBackdrop places these (null = none)
    /// Stone overlay for a rock block, cut at zone borders so each piece gets its zone's tint
    /// (the collider stays one piece: seams in colliders snag runners).
    static bool ZonedStone(Transform parent, BlockData b)
    {
        float bx0 = b.x - b.w / 2f, bx1 = b.x + b.w / 2f, by0 = b.y - b.h / 2f, by1 = b.y + b.h / 2f;
        var xs = new System.Collections.Generic.List<float> { bx0, bx1 };
        var ys = new System.Collections.Generic.List<float> { by0, by1 };
        if (_zones != null)
            foreach (var z in _zones)
            {
                if (z.x0 > bx0 && z.x0 < bx1) xs.Add(z.x0); if (z.x1 > bx0 && z.x1 < bx1) xs.Add(z.x1);
                if (z.y0 > by0 && z.y0 < by1) ys.Add(z.y0); if (z.y1 > by0 && z.y1 < by1) ys.Add(z.y1);
            }
        xs.Sort(); ys.Sort();
        bool any = false;
        for (int i = 0; i + 1 < xs.Count; i++)
            for (int j = 0; j + 1 < ys.Count; j++)
            {
                float w = xs[i + 1] - xs[i], h = ys[j + 1] - ys[j];
                if (w < 0.01f || h < 0.01f) continue;
                var cell = new BlockData(BlockType.Ground, (xs[i] + xs[i + 1]) / 2f, (ys[j] + ys[j + 1]) / 2f, w, h);
                string ztex = StoneTex(cell);
                if (TexOverlay(parent, cell, false, ztex != null ? Color.white : StoneTint(cell), ztex) != null) any = true;
            }
        return any;
    }

    /// Zone rock texture (Textures/stone_<family>.png), null = plain stone + tint.
    static string _defaultTex;   // zoneless maps (hub / tower / arena): one floor family from the level theme
    static string StoneTex(BlockData b)
    {
        if (_zones == null || _zones.Count == 0) return _defaultTex;
        var z = ZoneDressing.ZoneAt(_zones, b.x, b.y);
        if (z != null)
            {
                switch (z.theme)   // F3 zone floor art (gpt-image tiles, Textures/floor_*)
                {
                    case "town": case "sakura": return "floor_town";
                    case "bamboo": case "grotto": return "floor_forest";
                    case "shrine": return "floor_shrine";
                    case "hanami": return "floor_vermilion";   // KRIS 09:27 Hanami Shrine dressed like concept 1: lacquered vermilion beams
                    case "cave": case "cellar": return "floor_cave";
                }
                switch (ZoneDressing.Family(z.theme))
                {
                    case "ice": return "stone_ice";
                    case "crimson": return "stone_crimson";
                    case "grotto": case "bamboo": return "stone_moss";
                    case "mine": return "stone_mine";
                    case "cave": return "stone_cave";
                    case "sakura": return "stone_sakura";
                    case "roof": return "stone_roof";
                }
                return null;
            }
        return null;
    }

    static Color StoneTint(BlockData b)
    {
        if (_zones == null) return TEX_STONE;
        foreach (var z in _zones)
            if (b.x >= z.x0 && b.x <= z.x1 && b.y >= z.y0 && b.y <= z.y1)
                switch (z.theme)
                {
                    case "ice":     return new Color(0.62f, 0.80f, 1.00f);
                    case "crimson": return new Color(0.95f, 0.50f, 0.56f);
                    case "grotto":  return new Color(0.55f, 0.86f, 0.66f);
                    case "mine":    return new Color(0.88f, 0.70f, 0.52f);
                    case "sakura":  return new Color(0.86f, 0.74f, 0.88f);
                    case "bamboo":  return new Color(0.66f, 0.84f, 0.66f);
                    case "cave":    return new Color(0.62f, 0.60f, 0.86f);
                    case "shrine":  return new Color(0.95f, 0.72f, 0.62f);
                    case "hanami":  return new Color(0.95f, 0.40f, 0.36f);
                    case "roofs":   return new Color(0.86f, 0.62f, 0.66f);
                }
        return TEX_STONE;
    }
    static readonly Color TEX_WOOD  = new Color(0.96f, 0.90f, 0.82f);

    // Night-town backdrop + ambient petals, matching the main race scene.
    static void AddAmbience(Transform root)
    {
        var tex = Resources.Load<Texture2D>("Backgrounds/sunset_town");
        if (tex != null)
        {
            var bg = new GameObject("WorldBackdrop");
            bg.transform.SetParent(root, false);
            bg.transform.position = new Vector3(0, 0, 9f);
            var sr = bg.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                                      new Vector2(0.5f, 0.5f), 100f);
            sr.sortingOrder = -50;
            bg.AddComponent<CameraBackdrop>();
        }
    }

    /// <summary>
    /// Builds the level and returns the root GameObject that parents every
    /// spawned piece. Destroy that root to remove the level.
    /// </summary>
    /// <param name="interactive">
    /// When true the blocks get their gameplay components (bounce, speed, kill,
    /// checkpoint, finish, moving). When false they are visual-only — used by the
    /// editor so you can place/select blocks without them launching the camera
    /// or respawning anything.
    /// </param>
    public static int BuildId;   // bumps on every playable build (NavGraph cache key)
    public static GameObject Build(LevelData level, bool interactive = true, string rootName = "RuntimeLevel")
    {
        var root = new GameObject(rootName);
        if (level == null) return root;
        if (interactive) BuildId++;

        // night-town + petals only when playing, and only if the scene doesn't already have them
        // (the main race scene does — adding a second set doubled the petals)
        if (interactive && Object.FindAnyObjectByType<CameraBackdrop>() == null) AddAmbience(root.transform);

        _zones = level.zones;
        _defaultTex = level.theme == "oni" ? "floor_cave" : level.theme == "dawn" ? "floor_shrine" : "floor_town";
        _blocks = level.blocks;
        if (interactive) { CurrentZones = level.zones; CurrentDecor = level.decor; }
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (var b in level.blocks)
        {
            BuildBlock(root.transform, b, interactive);
            if (b.Type == BlockType.Ground || b.Type == BlockType.Platform)   // visible solids only (kill/trigger strips extend past the art)
            {
                minX = Mathf.Min(minX, b.x - b.w * 0.5f); maxX = Mathf.Max(maxX, b.x + b.w * 0.5f);
                minY = Mathf.Min(minY, b.y - b.h * 0.5f); maxY = Mathf.Max(maxY, b.y + b.h * 0.5f);
            }
        }
        if (interactive && maxX > minX) { CameraFollow.WorldMinX = minX; CameraFollow.WorldMaxX = maxX; }
        if (interactive && maxX > minX) OverviewMode.OnLevelBuilt(minX, minY, maxX, maxY);   // #76 atlas capture (?overview=1)
        if (interactive) ZoneDressing.Dress(root.transform, level);
        if (interactive) WeaponSpawns.Build(level, root.transform);   // plan #13: pickup weapon spawn points (Resources/Levels/weapon_spawns.json)
        _zones = null; _defaultTex = null;

        return root;
    }

    public static GameObject BuildBlock(Transform parent, BlockData b, bool interactive)
    {
        GameObject go = null;
        switch (b.Type)
        {
            case BlockType.Ground:
                go = Solid(parent, b, Col(b, C_GROUND), true);
                // the stone overlay covers the flat sprite completely → don't draw both (halves overdraw; big rock masses on phones)
                if (interactive && ZonedStone(parent, b)) { var fsr = go.GetComponent<SpriteRenderer>(); if (fsr != null) fsr.enabled = false; }
                break;
            case BlockType.Platform:   go = Solid(parent, b, Col(b, C_PLAT),   true);  if (interactive) TexOverlay(parent, b, true, TEX_WOOD); TopStrip(go, b, C_PLAT_TOP); break;
            case BlockType.MovingH:
            case BlockType.MovingV:
                go = Solid(parent, b, Col(b, C_PLAT), true);
                var movTex = interactive ? TexOverlay(parent, b, true, TEX_WOOD) : null;
                var movTop = TopStrip(go, b, C_PLAT_TOP);
                // attach visuals to the moving plank so they travel with it (were left behind)
                if (movTex != null) movTex.transform.SetParent(go.transform, true);
                if (movTop != null) movTop.transform.SetParent(go.transform, true);
                if (interactive)
                {
                    var mp = go.AddComponent<MovingPlatform>();
                    mp.speed = b.speed;
                    mp.vertical = b.Type == BlockType.MovingV;
                    mp.distance = b.distance > 0 ? b.distance : (mp.vertical ? 2.2f : 3.2f);
                }
                break;
            case BlockType.Bounce:
                go = Solid(parent, b, Col(b, C_BOUNCE), false);  // non-trigger: BouncePad uses OnCollisionEnter2D
                if (interactive) go.AddComponent<BouncePad>();
                break;
            case BlockType.Speed:
                go = Trigger(parent, b, Col(b, C_SPEED));
                if (interactive) go.AddComponent<SpeedPad>();
                break;
            case BlockType.Wall:
                go = Solid(parent, b, Col(b, C_WALL), true);
                if (interactive) { var wt = StoneTex(b); TexOverlay(parent, b, false, wt != null ? Color.white : TEX_STONE, wt); }
                break;
            case BlockType.Kill:
                // Invisible hazard in play; faint red in the editor so it is visible.
                go = Trigger(parent, b, new Color(1f, 0.2f, 0.2f, interactive ? 0f : 0.22f));
                if (interactive) go.AddComponent<KillZone>();
                if (b.h <= 1.2f) Spikes(parent, b);     // small hazards on the course = visible spikes
                break;
            case BlockType.Checkpoint:
                go = Trigger(parent, b, new Color(1f, 1f, 0.3f, interactive ? 0f : 0.20f));   // invisible in play
                if (interactive) go.AddComponent<Checkpoint>();
                break;
            case BlockType.Rope:
                go = new GameObject("Rope");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(b.x, b.y + b.h / 2f, 0f);
                if (interactive) { var rs = go.AddComponent<ClimbRope>(); rs.length = b.h; }   // plan #35: climb rope (tap jump inside it)
                else
                {   // editor preview: a plain line
                    var lr = go.AddComponent<LineRenderer>(); lr.positionCount = 2; lr.useWorldSpace = true;
                    lr.SetPosition(0, go.transform.position); lr.SetPosition(1, go.transform.position + Vector3.down * b.h);
                    lr.startWidth = lr.endWidth = 0.12f; lr.material = new Material(Shader.Find("Sprites/Default"));
                    lr.startColor = lr.endColor = new Color(0.72f, 0.52f, 0.3f);
                }
                break;
            case BlockType.Saw:
                go = new GameObject("Saw");
                go.transform.SetParent(parent, false);
                go.transform.position = b.Pos;
                go.transform.localScale = new Vector3(b.w, b.w, 1f);
                var ssr = go.AddComponent<SpriteRenderer>(); ssr.sprite = SawSprite; ssr.sortingOrder = 4;
                var scc = go.AddComponent<CircleCollider2D>(); scc.isTrigger = true; scc.radius = 0.4f;   // a bit inside the teeth: fair
                if (interactive) { go.AddComponent<KillZone>(); var sb = go.AddComponent<SawBlade>(); sb.distance = b.distance; sb.speed = b.speed > 0 ? b.speed : 2f; AccessFx.Hazard(go); }
                break;
            case BlockType.Wind:
                go = Trigger(parent, b, new Color(0.7f, 1f, 0.92f, interactive ? 0f : 0.25f));   // in-race: no flat box (read as a grey glitch pillar on iPhone) — the rising streaks show the updraft
                go.GetComponent<SpriteRenderer>().sortingOrder = -1;
                if (interactive) { var wc = go.AddComponent<WindColumn>(); if (b.speed >= 5f) wc.strength = b.speed; }
                break;
            case BlockType.Crumble:
                go = Solid(parent, b, new Color(0.55f, 0.4f, 0.3f), true);
                if (interactive)
                {
                    var ct = TexOverlay(parent, b, false, new Color(1f, 0.86f, 0.7f));   // pale sandstone, not wood: reads as "fragile"
                    if (ct != null) ct.transform.SetParent(go.transform, true);
                    var cracks = new GameObject("cracks"); cracks.transform.SetParent(go.transform, false);
                    cracks.transform.localPosition = new Vector3(0, 0, -0.06f);
                    cracks.transform.localScale = new Vector3(1f, 4f, 1f);   // sprite is 1 x 0.25 → fill the plank's height
                    var csr = cracks.AddComponent<SpriteRenderer>(); csr.sprite = CrackSprite; csr.sortingOrder = 1;
                    var crp = go.AddComponent<CrumblePlatform>();
                    // CV2: beat "cr:<delay>:<down>" = own timing (trial E bridge: shakes 1.0 s, back after 1.2 s)
                    if (!string.IsNullOrEmpty(b.beat) && b.beat.StartsWith("cr:"))
                    {
                        var pp = b.beat.Split(':'); var ic = System.Globalization.CultureInfo.InvariantCulture;
                        if (pp.Length > 1 && float.TryParse(pp[1], System.Globalization.NumberStyles.Float, ic, out var dl)) crp.delay = dl;
                        if (pp.Length > 2 && float.TryParse(pp[2], System.Globalization.NumberStyles.Float, ic, out var dn)) crp.downTime = dn;
                    }
                }
                break;
            case BlockType.Coin:
                go = new GameObject("Coin");
                go.transform.SetParent(parent, false);
                go.transform.position = b.Pos;
                var csr2 = go.AddComponent<SpriteRenderer>(); csr2.sprite = SakuraCoin.CoinSprite; csr2.sortingOrder = 3;
                var ccol = go.AddComponent<CircleCollider2D>(); ccol.isTrigger = true; ccol.radius = 0.45f;
                if (interactive) go.AddComponent<SakuraCoin>();
                break;
            case BlockType.Flood:
                go = new GameObject("Flood");
                go.transform.SetParent(parent, false);
                go.transform.position = b.Pos;
                if (interactive)
                {
                    var fh = go.AddComponent<RisingHazard>();
                    fh.area = new Rect(b.x - b.w / 2, b.y - b.h / 2, b.w, b.h);
                    fh.speed = b.speed > 0.2f ? b.speed : 1.8f; fh.lava = b.distance >= 1f;
                }
                else
                {
                    var fsr2 = go.AddComponent<SpriteRenderer>(); fsr2.sprite = White; fsr2.color = new Color(1f, 0.4f, 0.1f, 0.25f);
                    go.transform.localScale = b.Size;
                }
                break;
            case BlockType.Shield:
            case BlockType.Boost:
            {
                go = new GameObject(b.Type.ToString());
                go.transform.SetParent(parent, false);
                go.transform.position = b.Pos;
                int kind = b.Type == BlockType.Shield ? 0 : 1;
                var osr = go.AddComponent<SpriteRenderer>(); osr.sprite = PowerUp.OrbSprite(kind); osr.sortingOrder = 3;
                var ocol = go.AddComponent<CircleCollider2D>(); ocol.isTrigger = true; ocol.radius = 0.55f;
                if (interactive) go.AddComponent<PowerUp>().kind = kind;
                break;
            }
            case BlockType.Zipline:
            {
                go = new GameObject("Zipline");
                go.transform.SetParent(parent, false);
                go.transform.position = b.Pos;
                bool mir = b.speed < 0f;
                Vector2 hi = new Vector2(b.x + (mir ? b.w / 2 : -b.w / 2), b.y + b.h / 2), lo = new Vector2(b.x + (mir ? -b.w / 2 : b.w / 2), b.y - b.h / 2);
                if (interactive) { var z = go.AddComponent<Zipline>(); z.a = hi; z.b = lo; }
                else
                {
                    var lr = go.AddComponent<LineRenderer>(); lr.positionCount = 2; lr.useWorldSpace = true;
                    lr.SetPosition(0, hi); lr.SetPosition(1, lo); lr.startWidth = lr.endWidth = 0.1f;
                    lr.material = new Material(Shader.Find("Sprites/Default")); lr.startColor = lr.endColor = new Color(0.9f, 0.8f, 0.3f);
                }
                break;
            }
            case BlockType.Gate:
            {
                go = Make(parent, b, Color.white, -2);   // behind the gatehouse stone: it lifts up into it on GO
                go.GetComponent<SpriteRenderer>().sprite = StartGate.GateSprite;
                go.transform.localScale = new Vector3(b.w, b.h / 4f, 1f);   // gate sprite is 1 x 4 u
                go.layer = GroundLayer;
                go.AddComponent<BoxCollider2D>();
                if (interactive) go.AddComponent<StartGate>();
                break;
            }
            case BlockType.Barrier:
            {
                go = new GameObject("Barrier"); go.transform.SetParent(parent, false);
                int bd = b.speed < 0f ? -1 : 1;
                float floorY = b.y - b.h / 2f;
                if (interactive)
                {
                    var bb = go.AddComponent<BarrierBoom>();
                    bb.length = b.w; bb.dir = bd; bb.period = Beat.QPeriod(b.distance >= 1.2f ? b.distance : 2.4f); bb.phase = Mathf.Round((Mathf.Abs(b.x * 0.37f) % bb.period) / Beat.LEN) * Beat.LEN; bb.pattern = b.beat;
                    bb.Init(new Vector2(bd > 0 ? b.x - b.w / 2f : b.x + b.w / 2f, floorY + 0.15f), floorY);
                }
                else { go.transform.position = b.Pos; var bsr = go.AddComponent<SpriteRenderer>(); bsr.sprite = White; bsr.color = new Color(0.9f, 0.3f, 0.3f, 0.5f); go.transform.localScale = new Vector3(b.w, 0.3f, 1f); }
                break;
            }
            case BlockType.Seesaw:
                go = Solid(parent, b, Color.white, true);
                Seesaw.Dress(go);
                if (interactive) go.AddComponent<Seesaw>();
                break;
            case BlockType.Windmill:
            {
                go = new GameObject("Windmill"); go.transform.SetParent(parent, false);
                go.transform.position = b.Pos;
                var wm = go.AddComponent<Windmill>();
                wm.radius = b.w / 2f; wm.thick = Mathf.Clamp(b.h, 0.3f, 0.8f);
                wm.omega = Mathf.Abs(b.speed) > 0.2f ? b.speed : 2f;
                wm.arms = b.distance >= 2f && b.distance <= 4.5f ? Mathf.RoundToInt(b.distance) : 2;
                wm.omega = Beat.QOmega(wm.omega, wm.arms);
                if (!string.IsNullOrEmpty(b.beat) && b.beat.StartsWith("snap"))   // MAPS3 CrossMill: "snap:<beats>:<phase>"
                {
                    var sp = b.beat.Split(':');
                    wm.snapBeats = sp.Length > 1 && float.TryParse(sp[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sb) ? Mathf.Max(1f, sb) : 4f;
                    wm.snapPhase = sp.Length > 2 && float.TryParse(sp[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sph) ? sph : 0f;
                }
                wm.Init(interactive);
                if (!interactive) wm.enabled = false;
                break;
            }
            case BlockType.Pusher:
            {
                go = new GameObject("Pusher"); go.transform.SetParent(parent, false);
                bool horiz = b.w >= b.h; float sg = b.speed < 0f ? -1f : 1f;
                var pu = go.AddComponent<Pusher>();
                pu.dir = horiz ? new Vector2(sg, 0f) : new Vector2(0f, sg);
                float len = horiz ? b.w : b.h;
                pu.thick = Mathf.Clamp(horiz ? b.h : b.w, 0.5f, 2.5f);
                pu.stroke = Mathf.Max(0.6f, len - Pusher.HOUSING - 0.35f);
                pu.period = Beat.QPeriod(Mathf.Abs(b.speed) >= 1.2f ? Mathf.Abs(b.speed) : 2.4f);
                pu.phase = Beat.QPhase(b.distance >= 0f && b.distance < 30f ? b.distance : 0f); pu.pattern = b.beat;
                pu.Init(b.Pos - (Vector3)(pu.dir * (len * 0.5f - Pusher.HOUSING * 0.5f)));
                if (!interactive) pu.enabled = false; else AccessFx.Hazard(go);
                break;
            }
            case BlockType.Crusher:
            {
                go = new GameObject("Crusher"); go.transform.SetParent(parent, false);
                bool horiz = b.w > b.h; float sg = b.speed < 0f ? -1f : 1f;
                var cr = go.AddComponent<Crusher>();
                cr.dir = horiz ? new Vector2(sg, 0f) : new Vector2(0f, sg);
                float len = horiz ? b.w : b.h;
                cr.thick = Mathf.Clamp(horiz ? b.h : b.w, 0.8f, 4f);
                cr.stroke = Mathf.Max(0.6f, len - Crusher.HOUSING - Crusher.DEPTH);
                cr.period = Beat.QPeriod(Mathf.Abs(b.speed) >= 1.2f ? Mathf.Abs(b.speed) : 2.4f);
                cr.phase = Beat.QPhase(b.distance >= 0f && b.distance < 30f ? b.distance : 0f); cr.pattern = b.beat;
                cr.Init(b.Pos - (Vector3)(cr.dir * (len * 0.5f - Crusher.HOUSING * 0.5f)));
                if (!interactive) cr.enabled = false; else AccessFx.Hazard(go);
                break;
            }
            case BlockType.SawArm:
            {
                go = new GameObject("SawArm"); go.transform.SetParent(parent, false);
                go.transform.position = b.Pos;
                var sa = go.AddComponent<SawArm>();
                sa.radius = Mathf.Max(0.8f, b.w / 2f);
                sa.omega = Mathf.Abs(b.speed) > 0.2f ? b.speed : 1.6f;
                sa.blades = b.distance >= 1f && b.distance <= 3.5f ? Mathf.RoundToInt(b.distance) : 2;
                sa.omega = Beat.QOmega(sa.omega, sa.blades);
                sa.Init();
                if (!interactive) { sa.enabled = false; foreach (var k in go.GetComponentsInChildren<KillZone>()) k.enabled = false; } else AccessFx.Hazard(go);
                break;
            }
            case BlockType.SawRail:
            {
                go = new GameObject("SawRail"); go.transform.SetParent(parent, false);
                bool horiz = b.w >= b.h;
                var sr2 = go.AddComponent<SawRail>();
                Vector2 c0 = b.Pos; float half = (horiz ? b.w : b.h) * 0.5f;
                sr2.a = horiz ? c0 + Vector2.left * half : c0 + Vector2.down * half;
                sr2.b = horiz ? c0 + Vector2.right * half : c0 + Vector2.up * half;
                if (b.speed < 0f) { var t = sr2.a; sr2.a = sr2.b; sr2.b = t; }
                sr2.period = Beat.QPeriod(Mathf.Abs(b.speed) >= 1.2f ? Mathf.Abs(b.speed) : 2.4f);
                sr2.phase = Beat.QPhase(b.distance >= 0f && b.distance < 30f ? b.distance : 0f);
                if (!string.IsNullOrEmpty(b.beat) && b.beat.StartsWith("step") && int.TryParse(b.beat.Substring(4), out int stp)) sr2.steps = Mathf.Clamp(stp, 1, 32);   // U70
                sr2.Init();
                if (!interactive) { sr2.enabled = false; foreach (var k in go.GetComponentsInChildren<KillZone>()) k.enabled = false; } else AccessFx.Hazard(go);
                break;
            }
            case BlockType.Blink:   // U70: solid on alternating bars
            {
                go = Solid(parent, b, Col(b, new Color(0.50f, 0.20f, 0.18f)), true);
                var vis = new System.Collections.Generic.List<SpriteRenderer> { go.GetComponent<SpriteRenderer>() };
                if (interactive) { var tx = TexOverlay(parent, b, true, new Color(1f, 0.80f, 0.70f)); if (tx != null) vis.Add(tx.GetComponent<SpriteRenderer>()); }
                var top = TopStrip(go, b, Contraption.Gold); if (top != null) vis.Add(top.GetComponent<SpriteRenderer>());
                if (interactive)
                {
                    var bp = go.AddComponent<BlinkPlatform>();
                    bp.group = Mathf.RoundToInt(b.distance) & 1;
                    bp.bars = b.speed >= 1f && b.speed <= 4f ? Mathf.RoundToInt(b.speed) : 1;
                    bp.Init(vis, parent, new Vector2(b.x, b.y + b.h * 0.5f), b.w);
                }
                break;
            }
            case BlockType.StepPlat:   // U70: one tile per beat
            {
                go = Solid(parent, b, Col(b, C_PLAT), true);
                var stTex = interactive ? TexOverlay(parent, b, true, TEX_WOOD) : null;
                var stTop = TopStrip(go, b, Contraption.Gold);
                if (stTex != null) stTex.transform.SetParent(go.transform, true);
                if (stTop != null) stTop.transform.SetParent(go.transform, true);
                bool vert = b.beat == "v";
                Vector2 dir = (vert ? Vector2.up : Vector2.right) * (b.speed < 0f ? -1f : 1f);
                int steps = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(b.speed)), 1, 32);
                float tile = b.distance >= 0.3f && b.distance <= 4f ? b.distance : 1f;
                if (interactive)
                {
                    StepPlatform.Guide(parent, (Vector2)b.Pos, dir, tile, steps, b.y - b.h * 0.5f - 0.25f);
                    var sp = go.AddComponent<StepPlatform>();
                    sp.start = b.Pos; sp.dir = dir; sp.tile = tile; sp.steps = steps;
                    sp.Init();
                }
                break;
            }
            case BlockType.Crate:   // CV2: solid crate; a dash or the boulder smashes it
            {
                go = Solid(parent, b, new Color(0.66f, 0.42f, 0.23f), true);
                if (interactive) { go.GetComponent<SpriteRenderer>().enabled = false; go.AddComponent<TrialCrate>().Init(b.w, b.h); }
                break;
            }
            case BlockType.Pendulum:   // CV2: swinging log; block = pivot (top centre) down to the log
            {
                go = new GameObject("Pendulum"); go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(b.x, b.y + b.h * 0.5f, 0f);
                var pl = go.AddComponent<PendulumLog>();
                pl.L = Mathf.Max(2f, b.h - 0.4f); pl.logW = Mathf.Clamp(b.w, 1.2f, 5f);
                pl.period = Beat.QPeriod(Mathf.Abs(b.speed) >= 1.2f ? Mathf.Abs(b.speed) : 2.4f);
                pl.phase = b.distance >= 0f && b.distance < 1f ? b.distance : 0f;
                pl.Init();
                if (!interactive) pl.enabled = false; else AccessFx.Hazard(go);
                break;
            }
            case BlockType.WingGate:   // CV2: flight zone between two arches
            {
                go = new GameObject("WingGate"); go.transform.SetParent(parent, false);
                go.transform.position = Vector3.zero;   // its parts are placed in world coordinates
                var wg = go.AddComponent<WingGate>();
                wg.x0 = b.x - b.w * 0.5f; wg.x1 = b.x + b.w * 0.5f; wg.floorY = b.y - b.h * 0.5f; wg.ceilY = b.y + b.h * 0.5f;
                if (!interactive) wg.enabled = false;
                break;
            }
            case BlockType.WingPillar:   // CV2: block = the open gap of a lantern pillar (drawn by its WingGate)
            {
                go = new GameObject("WingPillar"); go.transform.SetParent(parent, false);
                go.transform.position = b.Pos;
                go.AddComponent<WingPillar>().gap = new Rect(b.x - b.w * 0.5f, b.y - b.h * 0.5f, b.w, b.h);
                break;
            }
            case BlockType.Lava:   // CV2: lava pool (visual + kill strip under the surface)
            {
                go = new GameObject("Lava"); go.transform.SetParent(parent, false);
                go.transform.position = Vector3.zero;
                var lp = go.AddComponent<LavaPool>();
                lp.x0 = b.x - b.w * 0.5f; lp.x1 = b.x + b.w * 0.5f; lp.y0 = b.y - b.h * 0.5f; lp.top = b.y + b.h * 0.5f;
                lp.water = b.colorHex == "water";
                lp.Init(interactive);
                break;
            }
            case BlockType.Oni:   // CV2: the oni mask watching a stretch of floor
            {
                go = new GameObject("Oni"); go.transform.SetParent(parent, false);
                go.transform.position = Vector3.zero;
                var og = go.AddComponent<OniGuardian>();
                og.x0 = b.x - b.w * 0.5f; og.x1 = b.x + b.w * 0.5f; og.floorY = b.y - b.h * 0.5f; og.maskY = b.y + b.h * 0.5f;
                if (b.beat == "tengu") og.SetTengu();   // CV2 trial A: the red tengu on a quicker cycle
                if (!interactive) og.enabled = false;
                break;
            }
            case BlockType.Crown:   // CV2 trial E: a crown pedestal (TrialCrown runs the round)
            {
                go = new GameObject("Crown"); go.transform.SetParent(parent, false);
                go.transform.position = Vector3.zero;
                var cp = go.AddComponent<CrownPedestal>();
                cp.top = new Vector2(b.x, b.y - b.h * 0.5f); cp.order = Mathf.RoundToInt(b.speed);
                if (interactive) cp.Init(); else cp.enabled = false;
                break;
            }
            case BlockType.Fireworks:   // CV2 trial A: festival shells rain on a square (ring = where it lands, the blast throws you)
            {
                go = new GameObject("Fireworks"); go.transform.SetParent(parent, false);
                go.transform.position = Vector3.zero;
                var fw = go.AddComponent<FireworksSquare>();
                fw.x0 = b.x - b.w * 0.5f; fw.x1 = b.x + b.w * 0.5f; fw.floorY = b.y - b.h * 0.5f; fw.skyY = b.y + b.h * 0.5f;
                fw.seed = Mathf.RoundToInt(b.speed);
                fw.Init(interactive);
                if (!interactive) fw.enabled = false;
                break;
            }
            case BlockType.GravFlip:   // CV2 trial E: gravity flip over an abyss
            {
                go = new GameObject("GravFlip"); go.transform.SetParent(parent, false);
                go.transform.position = Vector3.zero;
                var gf = go.AddComponent<GravFlip>();
                gf.x0 = b.x - b.w * 0.5f; gf.x1 = b.x + b.w * 0.5f; gf.floorY = b.y - b.h * 0.5f; gf.ceilY = b.y + b.h * 0.5f;
                gf.dir = b.speed < 0f ? -1 : 1;   // T55: speed < 0 = mirrored (run ← on the ceiling)
                if (!interactive) gf.enabled = false;
                break;
            }
            case BlockType.Trapdoor:   // T60 N1
                go = Solid(parent, b, new Color(0.55f, 0.33f, 0.2f), true);
                if (interactive) go.AddComponent<TrapdoorStart>().Init(b.w, b.h);
                break;
            case BlockType.Bumper:     // T60 N9
            {
                go = new GameObject("Bumper"); go.transform.SetParent(parent, false); go.transform.position = b.Pos;
                var tb = go.AddComponent<TaikoBumper>(); tb.Init(b.w);
                if (!interactive) tb.enabled = false;
                break;
            }
            case BlockType.Wheel:      // T60 N2
            {
                go = new GameObject("Wheel"); go.transform.SetParent(parent, false); go.transform.position = b.Pos;
                var fw2 = go.AddComponent<FerrisWheel>();
                fw2.radius = Mathf.Max(4f, b.w * 0.5f);
                fw2.period = Mathf.Abs(b.speed) >= 4f ? b.speed : 14f;
                fw2.cabins = b.distance >= 3f && b.distance <= 12f ? Mathf.RoundToInt(b.distance) : 6;
                fw2.Init(interactive);
                if (!interactive) fw2.enabled = false;
                break;
            }
            case BlockType.SpinBlock:  // T60 N3
                go = Solid(parent, b, new Color(0.8f, 0.2f, 0.2f), true);
                if (interactive) go.AddComponent<SpinBlock>().Init(Mathf.Min(b.w, b.h), b.speed >= 0f ? 1 : -1);
                break;
            case BlockType.Conveyor:   // T60
            {
                go = Solid(parent, b, new Color(0.3f, 0.2f, 0.22f), true);
                if (interactive) { var cv = go.AddComponent<Conveyor>(); cv.speed = Mathf.Abs(b.speed) > 0.1f ? b.speed : 2.5f; cv.Init(b.w, b.h); }
                break;
            }
            case BlockType.Sign:   // KRIS 09:26: big way-sign on the map (decor only, no collider)
                go = SignPost.Create(parent, b.Pos, b.w, b.h, b.speed, b.distance, interactive);
                if (b.colorHex == "risky" || b.colorHex == "safe")   // maps2: RISKY red board / SAFE green board at forks
                {
                    var bd = go.transform.Find("board"); var bsr = bd != null ? bd.GetComponent<SpriteRenderer>() : null;
                    if (bsr != null) bsr.color = b.colorHex == "risky" ? new Color(1f, 0.52f, 0.46f) : new Color(0.62f, 1f, 0.6f);
                }
                break;
            case BlockType.Geyser:   // KRIS 09:27 (3) Oni Forge: timed lava jet
            {
                go = new GameObject("Geyser"); go.transform.SetParent(parent, false);
                var gy = go.AddComponent<Geyser>();
                gy.x = b.x; gy.baseY = b.y - b.h * 0.5f; gy.height = Mathf.Max(1f, b.h); gy.halfW = Mathf.Clamp(b.w * 0.375f, 0.4f, 1.5f);
                gy.period = Beat.QPeriod(b.speed >= 1.2f ? b.speed : 2.4f);
                gy.phase = Beat.QPhase(b.distance >= 0f && b.distance < 30f ? b.distance : 0f);
                gy.steam = b.colorHex == "steam";
                gy.Init(interactive);
                if (interactive && !gy.steam) AccessFx.Hazard(go);
                break;
            }
            case BlockType.IceSlide:   // T61 onsen ice luge
            {
                go = Solid(parent, b, new Color(0.55f, 0.8f, 0.96f), true);
                if (interactive) { var ic = go.AddComponent<IceSlide>(); ic.speed = Mathf.Abs(b.speed) > 0.1f ? b.speed : 4f; ic.Init(b.w, b.h); }
                break;
            }
            case BlockType.Fan:   // T61 snow blower wind zone
            {
                go = new GameObject("Fan"); go.transform.SetParent(parent, false);
                var sf = go.AddComponent<SnowFan>();
                sf.x0 = b.x - b.w * 0.5f; sf.x1 = b.x + b.w * 0.5f; sf.y0 = b.y - b.h * 0.5f; sf.y1 = b.y + b.h * 0.5f;
                sf.speed = Mathf.Abs(b.speed) > 0.1f ? b.speed : -6f;
                sf.phase = Beat.QPhase(b.distance >= 0f && b.distance < 30f ? b.distance : 0f);
                sf.pattern = b.beat ?? "";
                sf.Init(interactive);
                break;
            }
            case BlockType.SnapMill:   // T52 N4
            {
                go = new GameObject("SnapMill"); go.transform.SetParent(parent, false); go.transform.position = b.Pos;
                var sm = go.AddComponent<SnapMill>();
                sm.radius = Mathf.Max(3f, b.w * 0.5f);
                sm.beats = Mathf.Abs(b.speed) >= 2f ? Mathf.Abs(b.speed) : 4f; sm.dir = b.speed > 0f ? 1 : -1;
                sm.Init(interactive);
                if (!interactive) sm.enabled = false;
                break;
            }
            case BlockType.RotorBar:   // T52 N5
            case BlockType.TiltBlock:  // T52 N6
            {
                go = new GameObject(b.Type.ToString()); go.transform.SetParent(parent, false); go.transform.position = b.Pos;
                var kr = go.AddComponent<KitRotor>();
                kr.tilt = b.Type == BlockType.TiltBlock;
                kr.len = Mathf.Max(1.5f, b.w); kr.thick = Mathf.Clamp(b.h, 0.3f, 1.5f);
                kr.beats = Mathf.Abs(b.speed) >= 2f ? Mathf.Abs(b.speed) : (kr.tilt ? 8f : 12f); kr.dir = b.speed < 0f ? -1 : 1;
                kr.maxDeg = kr.tilt ? (b.distance >= 5f ? b.distance : 30f) : 360f;
                kr.spikes = !kr.tilt && b.distance >= 0.5f && b.distance < 1.5f;
                kr.Init(interactive);
                if (interactive && kr.spikes) AccessFx.Hazard(go);
                break;
            }
            case BlockType.GiantBell:   // T6 giant bell
            {
                go = new GameObject("GiantBell"); go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(b.x, b.y + b.h * 0.5f, 0f);
                var gb = go.AddComponent<GiantBell>();
                gb.reach = Mathf.Max(4.5f, b.h); gb.bellW = Mathf.Clamp(b.w, 2f, 5f);
                gb.period = Beat.QPeriod(Mathf.Abs(b.speed) >= 2f ? Mathf.Abs(b.speed) : 4.8f);
                gb.phase = b.distance >= 0f && b.distance < 1f ? b.distance : 0f;
                gb.Init(interactive);
                if (interactive) AccessFx.Hazard(go);
                break;
            }
            case BlockType.GiantMallet: // KRIS 12-28 04:3x: the mallet must kill → a wide SPIKED PRESS (Crusher) on the same column + beat
            {                          // (GiantMallet class kept; it never killed by design)
                go = new GameObject("SpikePress"); go.transform.SetParent(parent, false);
                var sp = go.AddComponent<Crusher>();
                sp.dir = Vector2.down; float len = b.h;
                sp.spike = 0.6f; sp.thick = Mathf.Clamp(b.w, 3f, 7f);
                sp.stroke = Mathf.Max(0.6f, len - Crusher.HOUSING - Crusher.DEPTH - sp.spike);
                float beats = Mathf.Abs(b.speed) >= 3f ? Mathf.Round(Mathf.Abs(b.speed)) : 4f;
                float ph = b.distance >= 0f && b.distance < 16f ? b.distance : 0f;
                // mallet impact on beat (t/LEN + phase) ≡ 0 mod beats → the slab touches the floor (c = SLAM) at the same moment
                sp.period = beats * Beat.LEN; sp.phase = ph * Beat.LEN + Crusher.SLAM;
                sp.Init((Vector2)b.Pos - sp.dir * (len * 0.5f - Crusher.HOUSING * 0.5f));
                if (!interactive) sp.enabled = false; else AccessFx.Hazard(go);
                break;
            }
            case BlockType.KillBlock:  // KRIS 18:5x (b) composable hazard (press corridor parts)
                go = KillBlock.Build(parent, b, interactive).gameObject;
                break;
            case BlockType.LaserBeam:  // ORCH 12-29 10:0x (f) composable laser (gate / runner / spinner)
                go = LaserBeam.Build(parent, b, interactive).gameObject;
                break;
            case BlockType.FlowField:  // ORCH 12-29 10:0x (g) stream band along a path
                go = FlowField.Build(parent, b, interactive).gameObject;
                break;
            case BlockType.Dummy:      // KRIS 15:4x RING
            {
                go = new GameObject("Dummy"); go.transform.SetParent(parent, false);
                var td = go.AddComponent<TrainingDummy>(); td.Init(Mathf.RoundToInt(b.speed), b.x, b.y - b.h * 0.5f, b.distance);
                if (!interactive) td.enabled = false;
                break;
            }
            case BlockType.Pedestal:   // KRIS 15:4x RING armory
            {
                go = new GameObject("Pedestal"); go.transform.SetParent(parent, false); go.transform.position = b.Pos;
                if (interactive) { var wp = go.AddComponent<WeaponPickup>(); wp.fixedKind = Mathf.RoundToInt(b.speed); wp.respawn = b.distance > 0.1f && b.distance < 30f ? b.distance : 1f; wp.armory = true; }
                break;
            }
            case BlockType.Plate:      // KRIS 14:3x exhibit plate
                go = ExhibitPlate.Create(parent, b.Pos, b.w, b.h, b.beat);
                break;
            case BlockType.OneWay:     // T52 N7 bamboo plank: jump up through it
            {
                go = Solid(parent, b, new Color(0.62f, 0.78f, 0.36f), true);
                var osr = go.GetComponent<SpriteRenderer>(); if (osr != null) osr.enabled = false;
                var bc1 = go.GetComponent<BoxCollider2D>(); bc1.usedByEffector = true;
                var pe = go.AddComponent<PlatformEffector2D>(); pe.useOneWay = true; pe.surfaceArc = 170f;
                var art = new GameObject("bamboo"); art.transform.SetParent(parent, false);
                art.transform.position = new Vector3(b.x, b.y, -0.02f);
                var asr = art.AddComponent<SpriteRenderer>(); asr.sprite = KitArt.Bamboo; asr.drawMode = SpriteDrawMode.Tiled;
                asr.size = new Vector2(b.w, Mathf.Max(0.3f, b.h)); asr.sortingOrder = 3;
                break;
            }
            case BlockType.Finish:
                go = Trigger(parent, b, Color.white);
                go.GetComponent<SpriteRenderer>().sprite = Checker;
                go.GetComponent<SpriteRenderer>().sortingOrder = 3;
                if (interactive) go.AddComponent<FinishLine>();
                break;
        }
        if (go != null) go.name = b.Type.ToString();
        if (go != null) ForgeSkin(go, b.colorHex);
        return go;
    }

    // ── primitives ──────────────────────────────────────────────
    static GameObject Solid(Transform parent, BlockData b, Color c, bool onGroundLayer)
    {
        var go = Make(parent, b, c, 0);
        if (onGroundLayer) go.layer = GroundLayer;
        go.AddComponent<BoxCollider2D>();
        return go;
    }

    static Sprite _crack;
    /// Dark crack lines drawn over a crumble platform (stretched to the block).
    static Sprite CrackSprite
    {
        get
        {
            if (_crack != null) return _crack;
            var t = new Texture2D(32, 8) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var clear = new Color(0, 0, 0, 0); var dk = new Color(0.18f, 0.1f, 0.06f, 0.9f);
            for (int y = 0; y < 8; y++) for (int x = 0; x < 32; x++) t.SetPixel(x, y, clear);
            int[][] lines = { new[] { 5, 7, 6, 5, 7, 3, 6, 1 }, new[] { 15, 7, 14, 6, 16, 4, 15, 2, 17, 0 }, new[] { 25, 7, 26, 5, 24, 4, 25, 2 } };
            foreach (var l in lines) for (int i = 0; i + 3 < l.Length; i += 2)
                { int x0 = l[i], y0 = l[i + 1], x1 = l[i + 2], y1 = l[i + 3]; for (int k = 0; k <= 4; k++) t.SetPixel(Mathf.RoundToInt(Mathf.Lerp(x0, x1, k / 4f)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, k / 4f)), dk); }
            t.Apply();
            return _crack = Sprite.Create(t, new Rect(0, 0, 32, 8), new Vector2(0.5f, 0.5f), 32f);
        }
    }

    static Sprite _saw;
    /// Procedural pixel saw blade: red disc with 12 teeth and a dark hub. 1 unit across at scale 1.
    public static Sprite SawSprite
    {
        get
        {
            if (_saw != null) return _saw;
            const int S = 48;
            var tex = new Texture2D(S, S) { filterMode = FilterMode.Point };
            var px = new Color[S * S];
            var body = new Color(0.78f, 0.8f, 0.86f); var edge = new Color(0.9f, 0.16f, 0.24f); var hub = new Color(0.25f, 0.08f, 0.12f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = x + 0.5f - S / 2f, dy = y + 0.5f - S / 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / (S / 2f);
                    float a = Mathf.Atan2(dy, dx);
                    float tooth = 0.78f + 0.22f * Mathf.Repeat(a / (Mathf.PI * 2f) * 12f, 1f);   // saw-tooth rim
                    Color c = Color.clear;
                    if (r < tooth) c = edge;
                    if (r < 0.72f) c = body;
                    if (r < 0.62f && r > 0.56f) c = edge;
                    if (r < 0.2f) c = hub;
                    px[y * S + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
            _saw = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(.5f, .5f), S);
            return _saw;
        }
    }

    static Sprite _spike;
    static System.Collections.Generic.List<BlockData> _blocks;
    /// A row of steel needles on a red base covering a small kill block. Review 2026-12-19: the old 1×1 tile was
    /// drawn 0.6 tall → tips and base cropped into pink "gumdrops"; ceiling spikes pointed UP. Now the tile is
    /// 1 × 0.625 (two needles per unit, nothing cropped) and a kill strip hanging under solid rock is flipped.
    /// the spike tile (used by the settings preview too)
    public static Sprite SpikeSprite { get { EnsureSpike(); return _spike; } }
    static void EnsureSpike()
    {
        if (_spike == null)
        {
            const int W = 16, H = 10;
            var tex = new Texture2D(W, H) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var px = new Color[W * H];
            var steel = new Color(0.93f, 0.94f, 0.98f); var shade = new Color(0.62f, 0.66f, 0.76f);
            var ink = new Color(0.10f, 0.05f, 0.14f); var red = new Color(0.86f, 0.12f, 0.22f); var redD = new Color(0.45f, 0.04f, 0.10f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Color c = Color.clear;
                    int lx = x % 8;                                   // two needles per tile
                    float half = (H - 1 - y) * 0.42f;                 // narrow to a sharp tip at the top
                    float dx = Mathf.Abs(lx + 0.5f - 4f);
                    if (y >= 2 && dx <= half + 0.6f) c = ink;          // outline
                    if (y >= 2 && dx <= half - 0.3f) c = lx < 4 ? steel : shade;
                    if (y < 2) c = y == 0 ? redD : red;               // red base strip
                    px[y * W + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
            _spike = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), W, 0, SpriteMeshType.FullRect);
        }
    }
    static void Spikes(Transform parent, BlockData b)
    {
        EnsureSpike();
        // hanging from a ceiling? (a solid block's bottom touches the kill box's top, nothing solid under it)
        bool ceiling = false;
        if (_blocks != null)
        {
            float top = b.y + b.h / 2f, bot = b.y - b.h / 2f;
            bool above = false, below = false;
            foreach (var o in _blocks)
            {
                if (o == b) continue;
                var ot = (BlockType)o.type; if (ot != BlockType.Ground && ot != BlockType.Platform && ot != BlockType.Wall) continue;
                if (o.x + o.w / 2f <= b.x - b.w / 2f + 0.05f || o.x - o.w / 2f >= b.x + b.w / 2f - 0.05f) continue;
                if (Mathf.Abs((o.y - o.h / 2f) - top) < 0.3f) above = true;
                if (Mathf.Abs((o.y + o.h / 2f) - bot) < 0.3f) below = true;
            }
            ceiling = above && !below;
        }
        var go = new GameObject("Spikes");
        go.transform.SetParent(parent, false);
        const float SH = 0.625f;
        go.transform.position = ceiling ? new Vector3(b.x, b.y + b.h / 2f - SH / 2f, 0f)
                                        : new Vector3(b.x, b.y - b.h / 2f + SH / 2f, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _spike; sr.drawMode = SpriteDrawMode.Tiled; sr.size = new Vector2(Mathf.Max(0.5f, Mathf.Round(b.w * 2f) / 2f), SH);
        sr.flipY = ceiling;
        sr.sortingOrder = 5;
        AccessFx.Hazard(go);   // U44 outline
    }

    static GameObject Trigger(Transform parent, BlockData b, Color c)
    {
        var go = Make(parent, b, c, 2);
        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        return go;
    }

    static GameObject Make(Transform parent, BlockData b, Color c, int order)
    {
        var go = new GameObject("Block");
        go.transform.SetParent(parent, false);
        go.transform.position = b.Pos;
        go.transform.localScale = b.Size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = White;
        sr.color = c;
        sr.sortingOrder = order;
        return go;
    }

    static GameObject TopStrip(GameObject go, BlockData b, Color top)
    {
        if (go == null) return null;
        var t = new GameObject("top");
        t.transform.SetParent(go.transform.parent, false);
        t.transform.position = new Vector3(b.x, b.y + b.h * .42f, -0.05f);
        t.transform.localScale = new Vector3(b.w, b.h * .24f, 1f);
        var sr = t.AddComponent<SpriteRenderer>();
        sr.sprite = White;
        sr.color = top;
        sr.sortingOrder = 1;
        return t;
    }

    /// maps2 Oni Forge skins on existing objects (same mechanics): cog = brass gears (Wheel/Windmill), anvil = dark iron
    /// (Bumper/Bounce), iron = forge hammers (Pendulum). A tint over the object's own art.
    static void ForgeSkin(GameObject go, string skin)
    {
        Color k;
        switch (skin)
        {
            case "cog":   k = new Color(1f, 0.80f, 0.42f); break;
            case "anvil": k = new Color(0.62f, 0.62f, 0.70f); break;
            case "iron":  k = new Color(0.66f, 0.66f, 0.74f); break;
            case "gondola":  k = new Color(1f, 0.45f, 0.42f); break;      // T61 onsen skins
            case "paddle":   k = new Color(0.80f, 0.92f, 1f); break;
            case "plough":   k = new Color(1f, 0.72f, 0.35f); break;
            case "icicle":   k = new Color(0.75f, 0.92f, 1f); break;
            case "snowman": case "snowball": k = new Color(1f, 1f, 1.1f); break;
            // MAPS3 skins (lantern L / kappa R / sky S): tints on the existing art
            case "pinwheel": k = new Color(1f, 0.78f, 0.92f); break;
            case "lantern": case "drum": case "taiko": k = new Color(1f, 0.62f, 0.50f); break;
            case "firework": case "prayer": case "bell": k = new Color(1f, 0.86f, 0.45f); break;
            case "dragon":  k = new Color(1f, 0.55f, 0.45f); break;
            case "bamboo": case "vine": case "cucumber": case "lily": k = new Color(0.66f, 1f, 0.55f); break;
            case "kappa":   k = new Color(0.55f, 0.95f, 0.75f); break;
            case "waterwheel": case "log": case "chestnut": k = new Color(0.92f, 0.74f, 0.55f); break;
            case "current": case "updraft": case "tile": case "chime": k = new Color(0.72f, 0.90f, 1f); break;
            case "kite": case "tengu": k = new Color(1f, 0.66f, 0.58f); break;
            default: return;
        }
        foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true)) { var c = sr.color; sr.color = new Color(c.r * k.r, c.g * k.g, c.b * k.b, c.a); }
    }

    static Color Col(BlockData b, Color fallback)
    {
        if (!string.IsNullOrEmpty(b.colorHex) &&
            ColorUtility.TryParseHtmlString("#" + b.colorHex, out var c))
            return c;
        return fallback;
    }

    /// <summary>Default world size for a freshly placed block of the given type.</summary>
    public static Vector2 DefaultSize(BlockType t)
    {
        switch (t)
        {
            case BlockType.Ground:   return new Vector2(6f, 1f);
            case BlockType.Platform: return new Vector2(3.5f, 0.42f);
            case BlockType.MovingH:
            case BlockType.MovingV:  return new Vector2(3f, 0.4f);
            case BlockType.Bounce:   return new Vector2(2.2f, 0.30f);
            case BlockType.Speed:    return new Vector2(3.5f, 0.22f);
            case BlockType.Wall:     return new Vector2(0.6f, 4f);
            case BlockType.Kill:     return new Vector2(6f, 4f);
            case BlockType.Checkpoint: return new Vector2(0.4f, 9f);
            case BlockType.Finish:   return new Vector2(0.5f, 12f);
            case BlockType.Rope:     return new Vector2(0.3f, 4.5f);
            case BlockType.Saw:      return new Vector2(1.3f, 1.3f);
            case BlockType.Wind:     return new Vector2(2.5f, 8f);
            case BlockType.Crumble:  return new Vector2(3f, 0.5f);
            case BlockType.Coin:     return new Vector2(0.8f, 0.8f);
            case BlockType.Zipline:  return new Vector2(12f, 5f);
            case BlockType.Shield:
            case BlockType.Boost:    return new Vector2(1f, 1f);
            case BlockType.Flood:    return new Vector2(8f, 20f);
            case BlockType.Gate:     return new Vector2(0.7f, 3.8f);
            case BlockType.Barrier:  return new Vector2(4.5f, 0.4f);
            case BlockType.Seesaw:   return new Vector2(5f, 0.35f);
            case BlockType.Windmill: return new Vector2(5.2f, 0.45f);
            case BlockType.Pusher:   return new Vector2(4f, 1f);
            case BlockType.Crusher:  return new Vector2(1.6f, 4.5f);
            case BlockType.SawArm:   return new Vector2(4.8f, 1f);
            case BlockType.SawRail:  return new Vector2(6f, 0.3f);
            case BlockType.Sign:     return new Vector2(2.4f, 1.7f);
            case BlockType.Geyser:   return new Vector2(2f, 6f);
            case BlockType.IceSlide: return new Vector2(10f, 1.4f);
            case BlockType.Fan:      return new Vector2(10f, 4f);
            case BlockType.SnapMill: return new Vector2(9f, 9f);
            case BlockType.RotorBar: return new Vector2(10f, 0.6f);
            case BlockType.TiltBlock:return new Vector2(5f, 0.6f);
            case BlockType.OneWay:   return new Vector2(3.5f, 0.35f);
            case BlockType.GiantBell:  return new Vector2(3.2f, 7f);
            case BlockType.GiantMallet:return new Vector2(5f, 8f);
            case BlockType.Dummy:    return new Vector2(1.4f, 2f);
            case BlockType.Pedestal: return new Vector2(1f, 1f);
            case BlockType.Plate:    return new Vector2(6f, 1.6f);
            case BlockType.KillBlock:return new Vector2(2.5f, 3f);
            case BlockType.LaserBeam:return new Vector2(4f, 0.2f);
            case BlockType.FlowField:return new Vector2(1.8f, 1.8f);
        }
        return new Vector2(2f, 1f);
    }
}
