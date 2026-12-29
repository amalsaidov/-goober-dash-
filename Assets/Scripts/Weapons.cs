using System.Collections.Generic;
using UnityEngine;

/// Plan 1227 #13 / TASKS_NEXT 73 (KRIS 12-27 16:5x (2)): PICKUP WEAPONS on the track.
/// Three sakura-themed items float at hand-placed spawn points (Resources/Levels/weapon_spawns.json, keyed by map name)
/// on the kept race maps (M C R O F + the Wall Lab W): touch = pick up (one at a time), ATTACK = a big swing instead of
/// the jab string, 2–3 landed swings, then it breaks (splinters + puff). Knockback ≥ 2× the bare-hand shove, delivered
/// as the KRIS 21:1x momentum slide (the mallet adds a small launch). A spawn point brings a new random item 9 s after
/// it was taken. Bots pick them up by running through and swing at racers in reach. Same mode gate as ATTACK.
/// KRIS 12-28 10:2x buff: every item is OBVIOUSLY stronger than the fist (shove kb 12) and shows its effect —
///   BAMBOO reach ~3.5 u, splash (up to 6 in the arc), kb 21, long green trail arc + thwack;
///   FAN a wind wave cone ~5 u (up to 8), kb 17, travelling wave + streaks;
///   MALLET a ground slam: shockwave ring r 3 around the hitter (both sides, up to 6 grounded), kb 26.
/// w = reach in front (mallet: the ring radius), h = box height (fan: the cone's far height).
public static class WeaponDefs
{
    /// KRIS 12-28 10:3x: weapon CLASSES (map pickups are generic class icons; in the hand each hero holds his own look,
    /// Resources/weapon_skins.json). Gameplay numbers are per class only — a look never changes stats.
    public const int Stick = 0, Fan = 1, Hammer = 2, Thrown = 3, COUNT = 4;
    public const int Bamboo = Stick, Mallet = Hammer;   // pre-10:3x names
    public static readonly string[] CLS = { "stick", "fan", "hammer", "thrown" };
    public struct Def
    {
        public string file, en, ru; public int hits, victims; public float kb, vy, w, h, su, ac, rc, lockAfter, hurt, len;
        public Vector2 grip; public float axis; public Color glow;
    }
    public static readonly Def[] D =
    {
        new Def { file = "weapon_bamboo", en = "STICK",  ru = "ПАЛКА",  hits = 3, victims = 6, kb = 21f, vy = 0f, w = 3.0f, h = 1.8f,
                  su = 0.10f, ac = 0.10f, rc = 0.18f, lockAfter = 0.30f, hurt = 0.35f, len = 1.45f, grip = new Vector2(0.10f, 0.06f), axis = 50f, glow = new Color(0.55f, 1f, 0.45f, 0.5f) },
        new Def { file = "weapon_fan",    en = "FAN",    ru = "ВЕЕР",   hits = 3, victims = 8, kb = 17f, vy = 0f, w = 5.0f, h = 3.6f,
                  su = 0.08f, ac = 0.12f, rc = 0.18f, lockAfter = 0.30f, hurt = 0.30f, len = 1.0f, grip = new Vector2(0.22f, 0.12f), axis = 62f, glow = new Color(1f, 0.6f, 0.85f, 0.5f) },
        // KRIS 12-29 18:5x: the hammer hits THE GROUND - every strike is a slam with a circular splash (w = ring radius); 4 landed slams
        new Def { file = "weapon_mallet", en = "HAMMER", ru = "МОЛОТ",  hits = 4, victims = 6, kb = 26f, vy = 5f, w = 2.2f, h = 1.6f,
                  su = 0.34f, ac = 0.08f, rc = 0.28f, lockAfter = 0.45f, hurt = 0.45f, len = 1.4f, grip = new Vector2(0.06f, 0.05f), axis = 47f, glow = new Color(1f, 0.8f, 0.4f, 0.5f) },
        // THROWN (new): 3 throws; the projectile flies ~8 u in a flat arc, the FIRST racer it touches gets a medium shove
        new Def { file = "weapon_ren_thrown", en = "THROW", ru = "БРОСОК", hits = 4, victims = 1, kb = 15f, vy = 0f, w = 8.0f, h = 1.0f,
                  su = 0.07f, ac = 0.06f, rc = 0.14f, lockAfter = 0.35f, hurt = 0.30f, len = 0.466f, grip = new Vector2(0.5f, 0.5f), axis = 90f, glow = new Color(0.37f, 0.85f, 1f, 0.5f) },
    };
    static readonly Sprite[] _spr = new Sprite[COUNT];
    /// the generic item sprite (fallback when a set has no art), pivot on the grip, `len` world units across its longest side
    public static Sprite Sprite(int k)
    {
        if (k < 0 || k >= COUNT) return null;
        if (_spr[k] != null) return _spr[k];
        var tex = Resources.Load<Texture2D>("Weapons/" + D[k].file);
        if (tex == null) return null;
        tex.wrapMode = TextureWrapMode.Clamp;
        float ppu = Mathf.Max(tex.width, tex.height) / D[k].len;
        return _spr[k] = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), D[k].grip, ppu);
    }
    /// HUD + map pickup: the generic CLASS pictogram (icon_<class>, 256 px, centred)
    static readonly Sprite[] _icon = new Sprite[COUNT];
    public static Sprite Icon(int k)
    {
        if (k < 0 || k >= COUNT) return null;
        if (_icon[k] != null) return _icon[k];
        var tex = Resources.Load<Texture2D>("Weapons/icon_" + CLS[k]);
        if (tex == null) tex = Resources.Load<Texture2D>("Weapons/" + D[k].file);
        if (tex == null) return null;
        return _icon[k] = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    public static string Name(int k) => k < 0 || k >= COUNT ? "" : Ru ? D[k].ru : D[k].en;
    public static int RandomKind() { float r = Random.value; return r < 0.3f ? Stick : r < 0.55f ? Fan : r < 0.75f ? Hammer : Thrown; }

    static bool _logRead, _log;
    public static bool Log { get { if (!_logRead) { _logRead = true; var u = Application.absoluteURL ?? ""; _log = u.Contains("wpnlog=1") || u.Contains("atklog=1"); } return _log; } }
    /// race stats (log / results): pickups, landed weapon swings, breaks
    public static int Picks, HitsLanded, Breaks;
}

/// KRIS 12-28 10:3x / 11:0x: per-hero and per-skin weapon LOOKS + rarity (cosmetic only).
/// Resources/weapon_skins.json: { ppu, heldScale, sets: [ { id, trail, owner, rarity, stick|fan|hammer|thrown: { sprite, grip, axis, len, proj[], spin, fps } } ] }
/// Resolution for a racer: equipped weapon set (future store item, human only) > the outfit skin's set > the hero's own set > generic.
[System.Serializable] public class WeaponArt { public string sprite; public float[] grip; public float axis, len; public string[] proj; public bool spin; public float fps;
    /// KRIS 12-29 16:5x: grip class of the item ("long" = on the shoulder, "short" = low hand; empty = the class default) and its own held scale (0 = table default)
    public string hold; public float scale; }
[System.Serializable] public class WeaponSet
{
    public string id, trail, owner; public int rarity = 1; public WeaponArt stick, fan, hammer, thrown;
    public WeaponArt Get(int k) => k == 0 ? stick : k == 1 ? fan : k == 2 ? hammer : k == 3 ? thrown : null;
}
[System.Serializable] public class WeaponSetTable { public float ppu = 116f, heldScale = 1f, longScale = 1f; public List<WeaponSet> sets = new List<WeaponSet>(); }

public static class WeaponSkins
{
    static WeaponSetTable _t;
    static WeaponSetTable T
    {
        get
        {
            if (_t != null) return _t;
            var ta = Resources.Load<TextAsset>("weapon_skins");
            try { _t = ta != null ? JsonUtility.FromJson<WeaponSetTable>(ta.text) : null; } catch { _t = null; }
            if (_t == null) _t = new WeaponSetTable();
            if (_t.sets == null) _t.sets = new List<WeaponSet>();
            return _t;
        }
    }
    public static WeaponSet Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var s in T.sets) if (s != null && s.id == id) return s;
        return null;
    }
    /// hero set name (CharacterRunner.SETS) → its default weapon set id
    public static string HeroDefault(string hero) => hero == "hoodie" ? "ren" : hero == "flowers" ? "hana" : hero;
    static string _url; static bool _urlRead;
    /// the equipped weapon set (a store purchase will just set this id; review aid ?wset=<id>)
    public static string Equipped
    {
        get
        {
            if (!_urlRead) { _urlRead = true; var u = Application.absoluteURL ?? ""; int i = u.IndexOf("wset="); if (i >= 0) { int e = u.IndexOf('&', i); _url = u.Substring(i + 5, (e < 0 ? u.Length : e) - i - 5); } else { string it = Showcase.Arg(u, "item"); if (it != null) _url = it; } }   // showcase &item=<set id> = the same switch
            return !string.IsNullOrEmpty(_url) ? _url : PlayerPrefs.GetString("weapon_set", "");
        }
        set { PlayerPrefs.SetString("weapon_set", value ?? ""); PlayerPrefs.Save(); }
    }
    public static string Resolve(string hero, bool human, int skin)
    {
        if (human && Find(Equipped) != null) return Equipped;
        string sk = skin > 0 && skin < Skins.WEAPON_SET.Length ? Skins.WEAPON_SET[skin] : null;
        if (Find(sk) != null) return sk;
        string d = HeroDefault(hero);
        return Find(d) != null ? d : null;
    }
    public static int Rarity(string id) { var s = Find(id); return s != null ? Mathf.Clamp(s.rarity, 1, 5) : 1; }
    public static Color Trail(string id, Color fallback)
    {
        var s = Find(id);
        return s != null && ColorUtility.TryParseHtmlString(s.trail, out var c) ? c : fallback;
    }
    static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();
    static Sprite Make(string file, Vector2 pivot, float ppu)
    {
        string key = file + "@" + pivot.x.ToString("F3") + "," + pivot.y.ToString("F3") + "/" + ppu.ToString("F1");
        if (_cache.TryGetValue(key, out var hit) && hit != null) return hit;
        var tex = Resources.Load<Texture2D>("Weapons/" + file);
        if (tex == null) return null;
        tex.wrapMode = TextureWrapMode.Clamp;
        return _cache[key] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);
    }
    /// held sprite of class k in set id (grip pivot; ORCH 11:0x: every held set scaled by one factor so a stick is ~1.5 u)
    public static Sprite Held(string id, int k, out float axis)
    {
        axis = k >= 0 && k < WeaponDefs.COUNT ? WeaponDefs.D[k].axis : 50f;
        var a = Find(id)?.Get(k);
        if (a == null || string.IsNullOrEmpty(a.sprite)) return null;
        var g = a.grip != null && a.grip.Length >= 2 ? new Vector2(a.grip[0], a.grip[1]) : new Vector2(0.1f, 0.1f);
        var s = Make(a.sprite, g, T.ppu / Mathf.Max(0.3f, T.heldScale));
        if (s != null) axis = a.axis;
        return s;
    }
    /// projectile frames (THROWN), centred, at hero density
    public static Sprite[] Proj(string id, out float fps)
    {
        fps = 12f;
        var a = Find(id)?.thrown;
        if (a == null || a.proj == null || a.proj.Length == 0)
        {
            if (id != "ren") return Proj("ren", out fps);
            return null;
        }
        fps = a.fps > 0f ? a.fps : 12f;
        var list = new List<Sprite>();
        foreach (var f in a.proj) { var s = Make(f, new Vector2(0.5f, 0.5f), T.ppu); if (s != null) list.Add(s); }
        return list.Count > 0 ? list.ToArray() : null;
    }
    /// KRIS 12-29 18:5x-b: FOUR item TYPES, common to all heroes in how they are used - picks the hero's carry frame set:
    /// 1 long = STICK (on the shoulder), 2 short = FAN (low hand at the hip), 3 hammer = HAMMER (heavy: head dragged low behind),
    /// 4 ball = BALL (throwable: dribbled). Default by class; an item may say "hold": "long" | "short" | "hammer" | "ball".
    public const int GripLong = 1, GripShort = 2, GripHammer = 3, GripBall = 4;
    public static readonly string[] GRIP = { "", "long", "short", "hammer", "ball" };
    public static int Hold(string id, int k)
    {
        var a = Find(id)?.Get(k);
        if (a != null && !string.IsNullOrEmpty(a.hold)) { int g = System.Array.IndexOf(GRIP, a.hold); return g > 0 ? g : 0; }
        return k == WeaponDefs.Stick ? GripLong : k == WeaponDefs.Hammer ? GripHammer : k == WeaponDefs.Fan ? GripShort : GripBall;
    }
    /// extra held scale: the item's own `scale`, else the table's longScale for long-grip items (KRIS 16:3x: club / hammer 0.75)
    public static float HeldK(string id, int k)
    {
        var a = Find(id)?.Get(k);
        if (a != null && a.scale > 0f) return a.scale;
        int g = Hold(id, k); return g == GripLong || g == GripHammer ? Mathf.Max(0.3f, T.longScale) : 1f;
    }
    public static bool Spins(string id) { var a = Find(id)?.thrown; return a == null || a.spin; }
}

/// KRIS 12-28 11:0x: rarity tiers for hero outfits and weapon sets (cosmetic only)
public static class Rarity
{
    public static readonly string[] EN = { "", "COMMON", "RARE", "EPIC", "LEGENDARY", "EXCLUSIVE" };
    public static readonly string[] RU = { "", "ОБЫЧНЫЙ", "РЕДКИЙ", "ЭПИЧЕСКИЙ", "ЛЕГЕНДАРНЫЙ", "ЭКСКЛЮЗИВ" };
    public static readonly Color[] COL =
    {
        Color.white, new Color(0.92f, 0.92f, 0.95f), new Color(0.35f, 0.88f, 0.42f), new Color(0.32f, 0.62f, 1f),
        new Color(0.72f, 0.42f, 1f), new Color(1f, 0.80f, 0.22f),
    };
    public static string Name(int r) { r = Mathf.Clamp(r, 1, 5); bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian; return ru ? RU[r] : EN[r]; }
    /// tier colour; EXCLUSIVE (5) shimmers (animated glow)
    public static Color Col(int r)
    {
        r = Mathf.Clamp(r, 1, 5); var c = COL[r];
        if (r == 5) { float u = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f); c = Color.Lerp(c, new Color(1f, 0.97f, 0.75f), u * 0.6f); }
        return c;
    }
    /// hero defaults are COMMON (Kris 11:0x)
    public static int Hero(int heroIndex) => 1;
}

/// spawn table: Resources/Levels/weapon_spawns.json  { "maps": [ { "name": "Hanami Matsuri", "p": [x, y, kind, …] } ] }  (kind −1 = random)
[System.Serializable] public class WeaponSpawnMap { public string name; public float[] p; }
[System.Serializable] public class WeaponSpawnTable { public List<WeaponSpawnMap> maps = new List<WeaponSpawnMap>(); }

public static class WeaponSpawns
{
    static WeaponSpawnTable _t;
    /// RuntimeLevelBuilder.Build (interactive) → place this map's spawn points under the level root
    public static void Build(LevelData level, Transform root)
    {
        if (level == null || root == null) return;
        if (_t == null)
        {
            var ta = Resources.Load<TextAsset>("Levels/weapon_spawns");
            _t = ta != null ? JsonUtility.FromJson<WeaponSpawnTable>(ta.text) : new WeaponSpawnTable();
        }
        if (_t.maps == null) return;
        int n = 0;
        foreach (var m in _t.maps)
        {
            if (m == null || m.p == null || m.name != level.name) continue;
            for (int i = 0; i + 2 < m.p.Length; i += 3)
            {
                var go = new GameObject("WeaponSpawn");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(m.p[i], m.p[i + 1], 0f);
                go.AddComponent<WeaponPickup>().fixedKind = Mathf.RoundToInt(m.p[i + 2]);
                n++;
            }
        }
        if (n > 0 && WeaponDefs.Log) Debug.Log($"[Wpn] spawns {level.name} n={n}");
    }
}

/// one spawn point: a floating item with a soft glow; any racer touching it (with empty hands) takes it
public class WeaponPickup : MonoBehaviour
{
    public int fixedKind = -1;
    /// KRIS 15:4x RING armory: an infinite pedestal brings its item back after `respawn` s (race spawns 9 s), lets you swap the
    /// held item for this one, and stands on a wooden post down to the floor
    public float respawn = RESPAWN; public bool armory;
    public static readonly List<WeaponPickup> All = new List<WeaponPickup>();
    const float R = 0.75f, RESPAWN = 9f;
    float _itemS = 1f; static Sprite _white;
    int _kind; float _gone = -1f, _popT = -9f; Vector3 _home;
    SpriteRenderer _sr, _glow, _ped, _pedTop; Transform _item; TextMesh _cap, _capSh;

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }
    public bool Available => _gone < 0f && _sr != null && _sr.enabled;
    public int Kind => _kind;

    void Start()
    {
        _home = transform.position;
        var g = new GameObject("glow"); g.transform.SetParent(transform, false);
        _glow = g.AddComponent<SpriteRenderer>(); _glow.sprite = PowerUp.GlowSprite(); _glow.sortingOrder = 2;
        var it = new GameObject("item"); it.transform.SetParent(transform, false); _item = it.transform;
        _sr = it.AddComponent<SpriteRenderer>(); _sr.sortingOrder = 4;
        // KRIS 10:3x: a generic class icon on a small glowing pedestal + a short caption (ПАЛКА / ВЕЕР / МОЛОТ / БРОСОК)
        var white = _white ??= Contraption.Tex(1, 1, (x, y) => Color.white, new Vector2(0.5f, 0.5f), 1f);
        _ped = Contraption.Part(transform, "pedestal", white, new Vector3(0f, -0.74f, 0f), new Vector3(0.95f, 0.22f, 1f), 3);
        _ped.color = new Color(0.20f, 0.13f, 0.17f, 0.95f);
        _pedTop = Contraption.Part(transform, "pedTop", white, new Vector3(0f, -0.61f, 0f), new Vector3(1.1f, 0.07f, 1f), 3);
        _cap = Caption(new Vector3(0f, 0.86f, 0f), 6, out _capSh);
        if (armory)
        {
            float down = Contraption.GroundBelow((Vector2)_home + Vector2.down * 0.8f, 8f);
            if (down > 0.05f)
            {
                var post = Contraption.Part(transform, "post", white, new Vector3(0f, -0.8f - down * 0.5f, 0.01f), new Vector3(0.32f, down, 1f), 2);
                post.color = new Color(0.45f, 0.29f, 0.17f, 1f);
                var foot = Contraption.Part(transform, "foot", white, new Vector3(0f, -0.8f - down + 0.08f, 0.01f), new Vector3(0.8f, 0.16f, 1f), 2);
                foot.color = new Color(0.30f, 0.19f, 0.11f, 1f);
            }
        }
        Roll();
    }

    /// ONLINE: every screen must show the same item on the same pedestal — the kind comes from the place and the roll number
    int _rolls;
    int NetKind()
    {
        int h = Mathf.RoundToInt(_home.x * 10f) * 73856093 ^ Mathf.RoundToInt(_home.y * 10f) * 19349663 ^ (_rolls++ * 83492791);
        float r = ((h & 0x7fffffff) % 1000) / 1000f;
        return r < 0.3f ? WeaponDefs.Stick : r < 0.55f ? WeaponDefs.Fan : r < 0.75f ? WeaponDefs.Hammer : WeaponDefs.Thrown;
    }
    /// ONLINE: a racer simulated on another screen took an item of this kind near `at` — the pedestal here empties too
    public static void NetTaken(Vector2 at, int kind)
    {
        WeaponPickup best = null; float bd = 3.5f * 3.5f;
        foreach (var w in All)
        {
            if (w == null || !w.Available || w._kind != kind) continue;
            float d = ((Vector2)w._home - at).sqrMagnitude; if (d < bd) { bd = d; best = w; }
        }
        if (best == null) return;
        best._gone = 0f; best.Show(false);
        if (RacerAttack.OnCamera(best._home)) best.PickFx(best._home);
    }
    void Roll()
    {
        _kind = fixedKind >= 0 && fixedKind < WeaponDefs.COUNT ? fixedKind : NetRace.Live ? NetKind() : WeaponDefs.RandomKind();
        var tex = armory ? HumanLook(_kind) : null;   // KRIS 23:5x (b): the ring armory shows the item as MY hero holds it
        if (tex == null) tex = WeaponDefs.Icon(_kind);
        _sr.sprite = tex;
        // icon sprites are 100 ppu (~2.5 u) → show at ~1.15 u
        if (tex != null) { _itemS = 1.05f / Mathf.Max(tex.bounds.size.x, tex.bounds.size.y); _item.localScale = new Vector3(_itemS, _itemS, 1f); }
        _glow.color = WeaponDefs.D[_kind].glow;
        var gc = WeaponDefs.D[_kind].glow; _pedTop.color = new Color(gc.r, gc.g, gc.b, 0.95f);
        _cap.text = _capSh.text = WeaponDefs.Name(_kind); _cap.color = Color.Lerp(Color.white, new Color(gc.r, gc.g, gc.b, 1f), 0.35f);
        _popT = Time.time;
    }
    TextMesh Caption(Vector3 at, int order, out TextMesh shadow)
    {
        var f = UIKit.Font();
        TextMesh Mk(string n, Vector3 p, int o)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false); go.transform.localPosition = p;
            var tm = go.AddComponent<TextMesh>(); tm.font = f; go.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            tm.fontSize = 48; tm.characterSize = 0.055f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontStyle = FontStyle.Bold;
            go.GetComponent<MeshRenderer>().sortingOrder = o; return tm;
        }
        shadow = Mk("capSh", at + new Vector3(0.035f, -0.035f, 0f), order); shadow.color = new Color(0f, 0f, 0f, 0.75f);
        return Mk("cap", at, order + 1);
    }
    void Show(bool on)
    {
        _sr.enabled = _glow.enabled = on;
        if (_cap != null) { _cap.gameObject.SetActive(on); _capSh.gameObject.SetActive(on); }
    }

    string _lookSet; float _lookT;
    Sprite HumanLook(int k)
    {
        _lookSet = HumanSet();
        var h = _lookSet != null ? WeaponSkins.Held(_lookSet, k, out _) : null;
        if (h == null) return null;
        string key = _lookSet + "/" + k;
        if (!_centred.TryGetValue(key, out var c) || c == null)
            _centred[key] = c = Sprite.Create(h.texture, h.rect, new Vector2(0.5f, 0.5f), h.pixelsPerUnit);   // centred on the pedestal (held pivot = grip)
        return c;
    }
    static readonly Dictionary<string, Sprite> _centred = new Dictionary<string, Sprite>();
    static string HumanSet()
    {
        foreach (var o in RacerBody.All)
            if (o != null && o.IsHuman) { var cr = o.GetComponent<CharacterRunner>(); if (cr != null) return WeaponSkins.Resolve(cr.SetName, true, cr.Skin); }
        return null;
    }
    void Update()
    {
        bool on = RacerAttack.ModeOn;
        if (_sr == null) return;
        if (armory && Time.time - _lookT > 0.5f && _gone < 0f) { _lookT = Time.time; if (HumanSet() != _lookSet) { var hl = HumanLook(_kind); if (hl != null) { _sr.sprite = hl; _itemS = 1.05f / Mathf.Max(hl.bounds.size.x, hl.bounds.size.y); _item.localScale = new Vector3(_itemS, _itemS, 1f); } } }   // hero swapped in the ring
        if (_ped != null) _ped.enabled = _pedTop.enabled = on;
        if (!on) { Show(false); return; }
        if (_gone >= 0f)
        {
            _gone += Time.deltaTime;
            if (_gone < respawn) { Show(false); return; }
            _gone = -1f; Roll();
        }
        Show(true);
        float t = Time.time;
        float pop = Mathf.Clamp01((t - _popT) / 0.35f); pop = 1f + Mathf.Sin(pop * Mathf.PI) * 0.35f * (1f - pop) + (pop < 1f ? (pop - 1f) * 0.6f : 0f);
        // the item bobs over a still pedestal + caption
        _item.localPosition = Vector3.up * Mathf.Sin(t * 2.2f + _home.x) * 0.14f;
        _item.localScale = Vector3.one * (_itemS * Mathf.Max(0.05f, pop));
        _item.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.7f + _home.x * 0.3f) * 9f);
        _glow.transform.localScale = Vector3.one * (2.3f + Mathf.Sin(t * 4.5f) * 0.25f);
        _glow.transform.localPosition = _item.localPosition;
        if (!RacerAttack.Allowed) return;   // visible from the start, takeable from GO (KRIS 12-30 01:49: no 3 s wait)
        Vector2 c = _item.position;
        foreach (var o in RacerBody.All)
        {
            if (o == null || !o.isActiveAndEnabled || o.Col == null) continue;
            var b = o.HB;
            float dx = Mathf.Max(b.min.x - c.x, 0f, c.x - b.max.x), dy = Mathf.Max(b.min.y - c.y, 0f, c.y - b.max.y);
            if (dx * dx + dy * dy > R * R) continue;
            if (GhostFly.IsPhys(o)) continue;
            if (NetRace.Live && NetRace.IsPuppet(o)) continue;   // online: the owner's screen decides what its racer takes
            var rp = o.GetComponent<RacePlayer>(); if (rp != null && rp.hasFinished) continue;
            var atk = o.GetComponent<RacerAttack>(); if (atk == null || !(armory ? atk.GiveWeapon(_kind, true) : atk.GiveWeapon(_kind))) continue;
            _gone = 0f; Show(false);
            if (o.IsHuman || RacerAttack.OnCamera(c)) PickFx(c);
            break;
        }
    }

    void PickFx(Vector2 at) => DashFx.DjPuff(at, 6);
}

/// the item in a racer's hand: follows the hand, rests over the shoulder, winds up and swings with the attack
[DefaultExecutionOrder(200)]   // after CharacterRunner.LateUpdate has posed the body (sprite, flip, lean)
public class WeaponHeld : MonoBehaviour
{
    public Transform owner; public int kind; public CharacterRunner cr; public string set;
    SpriteRenderer _sr; float _ang = 105f, _from, _to, _t0 = -9f, _dur, _axis; int _face = 1;
    float _carry = 105f; bool _carryInit; Vector2 _lastLocal = new Vector2(-0.25f, 0.75f); bool _behind;
    public Sprite Spr => _sr != null ? _sr.sprite : null;
    public static int Anchored, Fallback;   // review counters: frames placed by a hand anchor vs the fallback
    public void Init()
    {
        // the sprite sits on a child turned by -axis, so this transform's x = the item's own pointing direction
        // (a carried fan is folded by squashing across that direction)
        var cg = new GameObject("Spr"); cg.transform.SetParent(transform, false);
        _sr = cg.AddComponent<SpriteRenderer>();
        // KRIS 10:3x: the hero's own look of this class (weapon_skins.json), else the generic sprite
        var s = WeaponSkins.Held(set, kind, out _axis);
        if (s == null) { s = WeaponDefs.Sprite(kind); _axis = WeaponDefs.D[kind].axis; }
        _sr.sprite = s;
        cg.transform.localRotation = Quaternion.Euler(0f, 0f, kind == WeaponDefs.Thrown ? 0f : -_axis);
        // KRIS 12-29 16:3x: club / hammer in the hand at 0.75 (was almost body height); reach and hitboxes are per class, unchanged
        _grip = WeaponSkins.Hold(set, kind); float hk = HeldK > 0f ? (_grip == WeaponSkins.GripLong || _grip == WeaponSkins.GripHammer ? HeldK : 1f) : WeaponSkins.HeldK(set, kind);
        cg.transform.localScale = new Vector3(hk, hk, 1f);
        if (s != null) { var sr0 = s.rect; _headL = Mathf.Max(sr0.width, sr0.height) / s.pixelsPerUnit * hk * 0.8f; }
        HullInit(s, hk);
        _orb = owner != null ? owner.GetComponent<Rigidbody2D>() : null;
        Order();
    }
    static float _heldK = -1f;
    int _grip;
    /// review aid ?clubk=0.9 overrides the long-grip held scale (0 = use the tables)
    static float HeldK { get { if (_heldK < 0f) { _heldK = 0f; var u = Application.absoluteURL ?? ""; int i = u.IndexOf("clubk="); if (i >= 0) { int e = u.IndexOf('&', i); float v = Num(u.Substring(i + 6, (e < 0 ? u.Length : e) - i - 6)); if (v > 0.3f && v < 1.5f) _heldK = v; } } return _heldK; } }
    public static int DrawnFrames;   // review counter: frames placed on a CARRY body frame (item drawn into the grip)
    public static int BallFrames;    // review counter: frames with the ball placed on a drawn BALL frame (ORCH 12-29 21:2x)
    float _ballRot; const float BALL_SPIN = 420f;
    // ORCH 12-29 21:2x DRAWN HAMMER FRAMES (frame name has "_carryham": idle, drag run, slam of the heroes that have them). The item
    // is placed from the frame alone: grip on the anchor, the frame's own angle and behind flag, no easing, no code drag, no path.
    // Frames flagged ground_contact (9th anchor column: every idle / run frame, the slam's impact frames) had their angle solved
    // for ONE skin; here it is solved again for the skin in the hand: turn around the grip until the sprite's lowest point
    // (convex hull, Resources/weapon_hulls.txt) is on the floor under the feet. Root nearest to the frame's angle, +-40 deg.
    static int _hamLog = -1; static float _hamLogT;
    public static int ExactFrames, GroundSolved, GroundMiss; public static float GroundErr;   // review counters (GroundErr = worst |lowest point - floor| after a solve, u)
    static Dictionary<string, Vector2[]> _hulls;
    Vector2[] _hull;   // hull points around the grip, turned by -axis, in world units (item pointing along +x, hero facing right)
    void HullInit(Sprite s, float hk)
    {
        _hull = null; if (s == null || s.texture == null || kind != WeaponDefs.Hammer) return;
        if (_hulls == null)
        {
            _hulls = new Dictionary<string, Vector2[]>();
            var ta = Resources.Load<TextAsset>("weapon_hulls");
            if (ta != null)
                foreach (var raw in ta.text.Split('\n'))
                {
                    if (raw.Length == 0 || raw[0] == '#') continue;
                    var f = raw.Trim().Split('\t'); if (f.Length < 2) continue;
                    var ps = f[1].Split(' '); var l = new List<Vector2>();
                    foreach (var q in ps) { var xy = q.Split(','); if (xy.Length == 2) l.Add(new Vector2(Num(xy[0]), Num(xy[1]))); }
                    if (l.Count >= 3) _hulls[f[0]] = l.ToArray();
                }
        }
        if (!_hulls.TryGetValue(s.texture.name, out var src)) return;
        float k = hk / s.pixelsPerUnit, ar = -_axis * Mathf.Deg2Rad, c = Mathf.Cos(ar), sn = Mathf.Sin(ar);
        _hull = new Vector2[src.Length];
        for (int i = 0; i < src.Length; i++) { float x = (src[i].x - s.pivot.x) * k, y = (src[i].y - s.pivot.y) * k; _hull[i] = new Vector2(x * c - y * sn, x * sn + y * c); }
    }
    /// lowest point of the item (u below the grip, negative) at pointing angle ang; the transform is Rot(bodyZ + face * ang) * Scale(face, 1)
    float Low(float ang, float bodyZ)
    {
        float r = (bodyZ + _face * ang) * Mathf.Deg2Rad, sn = Mathf.Sin(r), c = Mathf.Cos(r), m = 9f;
        for (int i = 0; i < _hull.Length; i++) { float y = sn * _face * _hull[i].x + c * _hull[i].y; if (y < m) m = y; }
        return m;
    }
    /// the angle near a0 at which the item's lowest point is `need` (u, negative) under the grip; a0 if there is none within 40 deg
    float GroundAngle(float a0, float need, float bodyZ)
    {
        if (_hull == null) return a0;
        float g0 = Low(a0, bodyZ) - need;
        if (Mathf.Abs(g0) < 0.004f) { GroundSolved++; return a0; }
        for (int d = 0; d < 40; d++)
            for (int sg = 1; sg >= -1; sg -= 2)
            {
                float lo = a0 + sg * d, hi = lo + sg, gl = Low(lo, bodyZ) - need, gh = Low(hi, bodyZ) - need;
                if (gl * gh > 0f) continue;
                for (int it = 0; it < 12; it++) { float mid = (lo + hi) * 0.5f, gm = Low(mid, bodyZ) - need; if (gl * gm <= 0f) { hi = mid; } else { lo = mid; gl = gm; } }
                float a = (lo + hi) * 0.5f; GroundSolved++; GroundErr = Mathf.Max(GroundErr, Mathf.Abs(Low(a, bodyZ) - need));
                return a;
            }
        GroundMiss++; return a0;
    }
    /// THROWN: the item left the hand (hidden until the throw recovers)
    public void Hide(float secs) { _hideUntil = Time.time + secs; }
    float _hideUntil = -9f;
    void Order()
    {
        var b = cr != null ? cr.BodyRenderer : null;
        if (b != null) { _sr.sortingLayerID = b.sortingLayerID; _sr.sortingOrder = b.sortingOrder + (_behind ? -1 : 1); } else _sr.sortingOrder = 30;
    }
    /// animate the pointing angle (deg, for a racer facing right: 0 = forward, 90 = up) from → to over dur
    public void Swing(float from, float to, float dur) { _from = from; _to = to; _t0 = Time.time; _dur = Mathf.Max(0.01f, dur); _rest = false; }
    public void Rest() { _pMs = null; Swing(_ang, _carry, Heavy ? 0.26f : 0.15f); _rest = true; }
    /// air drop with the hammer: the item stays wound up at this angle until the landing
    public void HoldAngle(float a) { _pMs = null; Swing(Up(_ang), a, 0.08f); _rest = false; }
    // KRIS 12-29 18:5x-b HAMMER WEIGHT (until hammer frames are drawn): the head is carried LOW, dragged along the floor behind
    // the hero (angle solved so the head rests on the ground under any hand height; hangs down-back in the air), dust while it
    // drags; it always travels over the top between "behind" and "in front" (never through the floor). ?hamdrag=0 = on the shoulder.
    static int _drag = -1; public static bool HamDrag { get { if (_drag < 0) _drag = (Application.absoluteURL ?? "").Contains("hamdrag=0") ? 0 : 1; return _drag == 1; } }
    bool Heavy => kind == WeaponDefs.Hammer && HamDrag;
    bool _wasCarry; float _headL = 0.9f, _dustT; Rigidbody2D _orb; const float HEAD_R = 0.17f, AIR_ANG = 238f;
    public static int DragFrames, DragDust;   // review counters
    /// an angle on the upper arc: [-90, 270), so a plain Lerp between "in front" and "behind" passes over the head
    static float Up(float a) { a %= 360f; if (a < -90f) a += 360f; else if (a >= 270f) a -= 360f; return a; }
    bool _rest;   // a return-to-carry swing: it follows the LIVE carry angle and ends there (no 0.5 s hold on a stale angle)
    /// KRIS 12-28 23:5x weapon strings: the item follows a per-body-frame angle path (unwrapped degrees, spins read) while the
    /// step's frames play (ms per frame, skip = seconds already skipped by a chained step); the hand comes from the frame anchors
    float[] _pMs, _pAng; float _pT0, _pSkip, _pFrom; const float P_BLEND = 0.09f;
    public static int PathSteps;
    public void Path(float[] ms, float[] ang, float skip)
    {
        if (ms == null || ang == null || ang.Length == 0) { Swing(105f, 150f, 0.1f); return; }
        _pMs = ms; _pAng = ang; _pT0 = Time.time; _pSkip = skip; _t0 = -9f; _pFrom = Up(_ang); PathSteps++;
    }
    /// angle on the path now; false = the path is over (hand back to the carry pose)
    bool PathAngle(out float a)
    {
        a = _ang;
        if (_pMs == null) return false;
        float u = (Time.time - _pT0 + _pSkip) * 1000f;
        int n = Mathf.Min(_pMs.Length, _pAng.Length);
        for (int i = 0; i < n; i++)
        {
            if (u < _pMs[i] || i == n - 1)
            {
                if (i == n - 1 && u >= _pMs[i]) { a = _pAng[i]; _ang = a; Rest(); return false; }
                // hold the frame's angle for the first 35 % of the frame, then ease toward the next frame's angle
                float f = Mathf.Clamp01((u / Mathf.Max(1f, _pMs[i]) - 0.35f) / 0.65f); f = f * f * (3f - 2f * f);
                a = i + 1 < n ? Mathf.Lerp(_pAng[i], _pAng[i + 1], f) : _pAng[i];
                // the hammer is heavy: it travels from where it lies (in front after a slam / dragged behind) into the wind-up over the top
                float el = Time.time - _pT0; if (Heavy && _pSkip <= 0f && el < P_BLEND) a = Mathf.Lerp(_pFrom, a, el / P_BLEND);
                return true;
            }
            u -= _pMs[i];
        }
        return false;
    }

    // KRIS 12-29 04:0x: the item sits IN THE HAND. Per-frame hand anchors (Resources/hand_anchors.txt, from the
    // hand_anchors pass: pixel of the near fist in every frame PNG + a carry angle and draw order per item class).
    static Dictionary<string, float[]> _hand;
    static float[] Hand(string frame)
    {
        if (_hand == null)
        {
            _hand = new Dictionary<string, float[]>();
            var ta = Resources.Load<TextAsset>("hand_anchors");
            if (ta != null)
                foreach (var raw in ta.text.Split('\n'))
                {
                    if (raw.Length == 0 || raw[0] == '#') continue;
                    var f = raw.Trim().Split('\t');
                    if (f.Length < 8) continue;
                    var v = new float[13];
                    v[0] = Num(f[1]); v[1] = Num(f[2]);
                    for (int k = 0; k < 4; k++) { var ab = f[3 + k].Split(' '); v[2 + k * 2] = Num(ab[0]); v[3 + k * 2] = ab.Length > 1 ? Num(ab[1]) : 0f; }
                    v[10] = Num(f[7]); v[11] = f.Length > 8 ? Num(f[8]) : 0f; v[12] = f.Length > 9 ? Num(f[9]) : 1f;
                    _hand[f[0]] = v;
                    int us = f[0].LastIndexOf('_');
                    if (us > 0 && int.TryParse(f[0].Substring(us + 1), out int fi)) { string clip = f[0].Substring(0, us); if (!_clipN.TryGetValue(clip, out int cn) || fi + 1 > cn) _clipN[clip] = fi + 1; }
                }
        }
        return frame != null && _hand.TryGetValue(frame, out var a) ? a : null;
    }
    // KRIS 12-29 15:2x STOPGAP (until carry animations drawn WITH the item arrive): outside attacks the item does not rotate
    // or jitter frame to frame. One fixed carry pose per class (stick / hammer rest on the shoulder pointing up-back, behind
    // the body; fan low at the hip pointing down-forward; a throwable sits in the fist), the grip follows a LOW-PASSED hand
    // (body-local, so it keeps the body's own motion but not every per-frame anchor jump), +-4 deg sway on the run cycle.
    // ?held=old = the per-frame anchors and angles as before.
    static readonly Dictionary<string, int> _clipN = new Dictionary<string, int>();
    static int _stop = -1; static bool Stopgap { get { if (_stop < 0) _stop = (Application.absoluteURL ?? "").Contains("held=old") ? 0 : 1; return _stop == 1; } }
    static readonly float[] CARRY_ANG = { 118f, -58f, 116f, 90f };     // stick, fan, hammer, thrown
    static readonly float[] CARRY_TAU = { 0.22f, 0.16f, 0.22f, 0.05f };
    public static int CarryFrames;   // review counter
    Vector2 _carryLocal; bool _clInit; string _swName; float _sway, _fold = 1f;
    const float FAN_FOLD = 0.34f, FAN_HIP_Y = 0.85f;
    float Sway(string frame)
    {
        if (frame == _swName) return _sway;
        _swName = frame; _sway = 0f;
        int i = frame != null ? frame.IndexOf("_run_") : -1; int us = frame != null ? frame.LastIndexOf('_') : -1;
        if (i > 0 && us > 0 && int.TryParse(frame.Substring(us + 1), out int fi) && _clipN.TryGetValue(frame.Substring(0, us), out int n) && n > 1)
            _sway = 4f * Mathf.Sin(fi * 2f * Mathf.PI / n);
        return _sway;
    }
    static float Num(string s) => float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0f;

    void LateUpdate()
    {
        if (owner == null || !owner.gameObject.activeInHierarchy) { Destroy(gameObject); return; }
        if (cr != null) { _face = cr.Face < 0 ? -1 : 1; cr.HeldStamp = Time.frameCount; cr.HeldGrip = _grip; }
        var b = cr != null ? cr.BodyRenderer : null;
        var sp = b != null ? b.sprite : null;
        string fname = sp != null && sp.texture != null ? sp.texture.name : null;
        float[] a = Hand(fname);
        Vector3 hand; float bodyZ = 0f; bool hide = false;
        float dt = Time.deltaTime; int kc = Mathf.Clamp(kind, 0, 3);
        bool path = PathAngle(out float pa);
        bool carry = Stopgap && !path && !(_t0 > 0f && !_rest) && !(cr != null && cr.ComboPosing);
        // CARRY body frame (KRIS 16:3x): the arm is drawn gripping -> exact per-frame anchor and angle, no low-pass, no easing
        // (a swing still "held" after a dash lunge / air kick is stale once the body is back in a carry frame)
        // drawn HAMMER frames (idle / drag run / slam) are exact even inside an attack: anchor, angle and order from the frame
        bool exact = a != null && kind == WeaponDefs.Hammer && fname.Contains("_carryham");
        // drawn BALL frames (dribble idle / run, tucked jump / fall, throw): the anchor is the ball's CENTRE in that frame - exact too
        bool ball = a != null && kind == WeaponDefs.Thrown && fname.Contains("_carryball");
        if (ball) { exact = true; BallFrames++; }
        bool drawn = a != null && fname.Contains("_carry") && (!path || exact);
        if (drawn) { carry = false; DrawnFrames++; if (_t0 > 0f && (!_rest || exact)) _t0 = -9f; }
        if (exact) ExactFrames++;
        if (b != null && sp != null)
        {
            if (a != null)
            {
                float ppu = sp.pixelsPerUnit;
                _lastLocal = new Vector2((a[0] + 0.5f - sp.pivot.x) / ppu, (sp.rect.height - (a[1] + 0.5f) - sp.pivot.y) / ppu);
                _behind = (kind != WeaponDefs.Thrown || ball) && a[3 + Mathf.Clamp(kind, 0, 3) * 2] > 0.5f;
                hide = a[10] > 0.5f; Anchored++;
            }
            else Fallback++;   // a pose without an anchor (victory, hurt...): keep the last hand position in body space
            if (carry)
            {
                if (!_clInit || !_wasCarry) { _carryLocal = _lastLocal; _clInit = true; }   // back from a strike: no lag from the strike's far hand (the item hung in the air for a moment)
                else _carryLocal = Vector2.Lerp(_carryLocal, _lastLocal, 1f - Mathf.Exp(-dt / CARRY_TAU[kc]));
                _behind = kind == WeaponDefs.Stick || kind == WeaponDefs.Hammer;
                if (kind == WeaponDefs.Fan && _carryLocal.y > FAN_HIP_Y) _carryLocal.y = FAN_HIP_Y;   // a raised arm (jump) does not lift the fan to the face
                CarryFrames++;
            }
            else _carryLocal = _lastLocal;
            if (drawn && !exact) _behind = false;
            hand = b.transform.TransformPoint(carry ? _carryLocal : _lastLocal);
            bodyZ = b.transform.eulerAngles.z;
        }
        else hand = owner.position + new Vector3(_face * 0.22f, -0.12f, 0f);
        _wasCarry = carry;
        float target = carry ? CARRY_ANG[kc] + Sway(fname) : a != null ? a[2 + kc * 2] : _carry;
        if (exact && !ball && a[11] > 0.5f && b != null) target = GroundAngle(target, b.transform.position.y - hand.y, bodyZ);
        bool dragOn = Heavy && !exact && (carry || drawn || (_t0 > 0f && _rest)) && b != null;
        bool air = false;
        if (dragOn)
        {
            air = _orb != null && Mathf.Abs(_orb.linearVelocity.y) > 1.5f;
            float sn = Mathf.Clamp((hand.y - b.transform.position.y - HEAD_R) / Mathf.Max(0.3f, _headL), 0.12f, 1f);
            // never steeper than the cap: it always trails BACK (a hand too high to reach the floor carries the head just above it).
            // On drawn carry frames the fist is at the shoulder: the hammer hangs head-down behind the back, behind the body.
            target = air ? AIR_ANG : Mathf.Min(180f + Mathf.Asin(sn) * Mathf.Rad2Deg, drawn ? 248f : 225f);
            _behind = true;
            if (carry || drawn) DragFrames++;
        }
        if (!_carryInit) { _carry = target; _carryInit = true; }
        else if (dragOn) _carry = Mathf.Lerp(Up(_carry), target, 1f - Mathf.Exp(-dt * (air ? 9f : 18f)));
        else if (drawn) _carry = target;
        else _carry = Mathf.LerpAngle(_carry, target, 1f - Mathf.Exp(-dt * 22f));
        if (exact) _ang = _carry;
        else if (path) _ang = pa;
        else if (_t0 > 0f && Heavy) { float u = Mathf.Clamp01((Time.time - _t0) / _dur); float e = u * u * (3f - 2f * u); _ang = Mathf.Lerp(Up(_from), _rest ? Up(_carry) : _to, e); if (_rest && u >= 1f) _t0 = -9f; }
        else if (_t0 > 0f) { float u = Mathf.Clamp01((Time.time - _t0) / _dur); float e = 1f - (1f - u) * (1f - u); _ang = Mathf.LerpAngle(_from, _rest ? _carry : _to, e); if (_rest && u >= 1f) _t0 = -9f; }
        else _ang = _carry;
        if (!path && _t0 > 0f && Time.time - _t0 > _dur + 0.5f) { _t0 = -9f; _ang = _carry; }
        if (path && !exact && kind != WeaponDefs.Thrown && b != null && _sr.sprite != null)
        {
            // the tip never goes under the feet (hammer / stick smash from a low hand): lift the angle just enough
            var r = _sr.sprite.rect; float len = Mathf.Max(r.width, r.height) / _sr.sprite.pixelsPerUnit * 0.8f;
            float smin = Mathf.Clamp((b.transform.position.y + 0.05f - hand.y) / Mathf.Max(0.2f, len), -1f, 1f);
            float rad = _ang * Mathf.Deg2Rad, sn = Mathf.Sin(rad);
            if (sn < smin) { float base0 = Mathf.Asin(smin) * Mathf.Rad2Deg; float k = Mathf.Round((_ang - (Mathf.Cos(rad) >= 0f ? base0 : 180f - base0)) / 360f); _ang = (Mathf.Cos(rad) >= 0f ? base0 : 180f - base0) + k * 360f; }
        }
        _fold = Mathf.MoveTowards(_fold, carry && kind == WeaponDefs.Fan ? FAN_FOLD : 1f, dt * (carry ? 5f : 14f));
        float bs = ball ? Mathf.Max(0.5f, a[12]) : 1f;
        transform.localScale = new Vector3(_face * bs, _fold * bs, 1f);
        transform.position = new Vector3(hand.x, hand.y, owner.position.z);
        if (ball)
        {
            // out of the palm (dribble flight) the ball turns; in the hand it keeps the turn it came back with
            if (a[11] < 0.5f) _ballRot = (_ballRot + dt * BALL_SPIN) % 360f;
            transform.rotation = Quaternion.Euler(0f, 0f, bodyZ - _face * _ballRot);
        }
        else if (kind == WeaponDefs.Thrown)
        {
            // a small item kept upright in the palm, tilted back a little on the wind-up (not rotated with the swing)
            float lift = _t0 > 0f || path ? Mathf.Clamp01((_ang - 90f) / 60f) : 0f;
            transform.rotation = Quaternion.Euler(0f, 0f, bodyZ + _face * lift * 12f);
        }
        else transform.rotation = Quaternion.Euler(0f, 0f, bodyZ + _face * _ang);
        if (b != null) { _sr.enabled = b.enabled && !hide && Time.time >= _hideUntil; Order(); }
        // dust under the dragged head while the hero runs
        // review aid ?hamlog=1: counters of the drawn hammer frames every 2 s
        if (_hamLog < 0) _hamLog = (Application.absoluteURL ?? "").Contains("hamlog=1") ? 1 : 0;
        if (_hamLog == 1 && Time.unscaledTime >= _hamLogT) { _hamLogT = Time.unscaledTime + 2f; Debug.Log($"[Ham] exact={ExactFrames} ball={BallFrames} solved={GroundSolved} miss={GroundMiss} err={GroundErr:F3} air={CharacterRunner.HamAirPicks} land={CharacterRunner.HamLandPicks} swing={CharacterRunner.SwingPicks} drawn={DrawnFrames} stopgap={CarryFrames} drag={DragFrames} dust={DragDust} fallback={Fallback}"); }
        bool exDust = exact && !ball && fname.Contains("_run_") && _orb != null && Mathf.Abs(_orb.linearVelocity.y) < 1.5f;
        if (((dragOn && !air && (carry || drawn)) || exDust) && _orb != null && Mathf.Abs(_orb.linearVelocity.x) > 2.5f && Time.time >= _dustT && _sr.enabled
            && (exDust || hand.y + Mathf.Sin(_ang * Mathf.Deg2Rad) * _headL - b.transform.position.y < HEAD_R + 0.14f))
        {
            _dustT = Time.time + 0.1f; float rad = _ang * Mathf.Deg2Rad;
            DashFx.DragDust(new Vector2(hand.x + _face * Mathf.Cos(rad) * _headL, b.transform.position.y + 0.04f), -_face, _sr.sortingOrder); DragDust++;
        }
    }

    /// broken: a few splinters fly off + a puff
    public static void BreakFx(Vector3 at, Sprite spr, int order)
    {
        if (!RacerAttack.OnCamera(at)) return;
        DashFx.DjPuff(at, order);
        if (spr == null) return;
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject("WpnShard"); var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = spr; sr.sortingOrder = order;
            go.transform.position = at; go.transform.localScale = Vector3.one * 0.35f;
            var s = go.AddComponent<Shard>(); s.v = new Vector2(Random.Range(-4f, 4f), Random.Range(4f, 8f)); s.w = Random.Range(-720f, 720f);
        }
    }
    class Shard : MonoBehaviour
    {
        public Vector2 v; public float w; float _t; SpriteRenderer _sr;
        void Update()
        {
            _t += Time.deltaTime; if (_t > 0.6f) { Destroy(gameObject); return; }
            v.y -= 25f * Time.deltaTime;
            transform.position += (Vector3)(v * Time.deltaTime);
            transform.Rotate(0f, 0f, w * Time.deltaTime);
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            var c = _sr.color; c.a = 1f - _t / 0.6f; _sr.color = c;
        }
    }
}

/// KRIS 12-28 10:3x THROWN class: a spinning projectile in the thrower's set look.
/// KRIS 12-29 20:2x: the ball flies FAR on a flat fast line — no gravity for the first `flat` seconds, then it sinks; it goes
/// on until it meets a racer or a wall / floor (or its life runs out, ~24 u). The first racer it touches is knocked back,
/// then the ball bounces off once (up and back) and is gone. ?ballrange=old = the previous short arc (~8 u).
public class WeaponProjectile : MonoBehaviour
{
    public const float VX = 22f, VY0 = 0.4f, G = 14f, LIFE = 1.15f, FLAT = 0.62f, R = 0.32f;
    public RacerAttack owner; public int dir = 1; public int order = 30, layer;
    /// KRIS 23:5x throw string: quick toss / lob (high arc) / skimmer (low, bounces off the floor) / fastball (flat, hard)
    public float vx = VX, vy0 = VY0, g = G, life = LIFE, flat = FLAT, kbMul = 1f; public int bounces;
    static int _old = -1;
    public static bool Old { get { if (_old < 0) _old = (Application.absoluteURL ?? "").Contains("ballrange=old") ? 1 : 0; return _old == 1; } }
    /// how far a plain throw reaches on flat ground before it sinks to the floor (bots aim inside this)
    public static float Reach => Old ? 7f : 15f;
    public void Kind(string tag)
    {
        if (Old)
        {
            vx = 16f; vy0 = 3f; g = 12f; life = 0.75f; flat = 0f;
            switch (tag)
            {
                case "lob":  vx = 10f; vy0 = 8.5f; g = 17f; life = 1.15f; break;
                case "skim": vx = 15f; vy0 = -1.5f; g = 9f; life = 1.0f; bounces = 2; break;
                case "fast": vx = 25f; vy0 = 1f; g = 3f; life = 0.6f; kbMul = 1.35f; break;
            }
            return;
        }
        switch (tag)
        {
            case "lob":  vx = 15f; vy0 = 8.5f; g = 17f; life = 1.6f; flat = 0f; break;                 // over the heads, lands ~15 u out
            case "skim": vx = 19f; vy0 = -1.5f; g = 9f; life = 1.4f; flat = 0f; bounces = 3; break;    // skips along the floor
            case "fast": vx = 30f; vy0 = 0.2f; g = 10f; life = 0.9f; flat = 0.7f; kbMul = 1.35f; break; // a straight line, ~27 u
        }
    }
    Sprite[] _fr; float _fps = 12f, _t; bool _spin, _dead; Vector2 _v; SpriteRenderer _sr; Color _trail; float _ghostT; Vector2 _p0;
    /// ORCH 12-29 21:2x: picture-only offset at the throw (the drawn release point minus the flight start), gone in VIS_T s
    public Vector2 vis; const float VIS_T = 0.16f; Transform _pic;
    Vector3 VisNow { get { if (_t >= VIS_T) return Vector3.zero; float u = 1f - _t / VIS_T; return (Vector3)(vis * (u * u)); } }
    public static int Thrown, Hits; public static float LastRange;
    public void Init(string set)
    {
        if (Old && flat == FLAT && vx == VX) Kind("old");
        _fr = WeaponSkins.Proj(set, out _fps); _spin = WeaponSkins.Spins(set);
        _trail = WeaponSkins.Trail(set, WeaponDefs.D[WeaponDefs.Thrown].glow);
        var pic = new GameObject("Pic"); _pic = pic.transform; _pic.SetParent(transform, false);
        _sr = pic.AddComponent<SpriteRenderer>(); _sr.sortingOrder = order + 1; _sr.sortingLayerID = layer;
        if (_fr != null) _sr.sprite = _fr[0];
        _pic.position = transform.position + (Vector3)vis;
        if (vis.x != 0f || vis.y != 0f) _pic.localScale = new Vector3(1f / 1.35f, 1f / 1.35f, 1f);
        transform.localScale = new Vector3(dir * 1.35f, 1.35f, 1f);
        _v = new Vector2(dir * vx, vy0); _p0 = transform.position; Thrown++;
    }
    void Update()
    {
        float dt = Time.deltaTime; _t += dt;
        if (_fr != null && _fr.Length > 1) _sr.sprite = _fr[(int)(_t * _fps * (_spin ? 1.6f : 1f)) % _fr.Length];
        if (_dead)
        {   // the one bounce after it has hit: up and back, fading, touches nobody
            _v.y -= 30f * dt; transform.position += (Vector3)(_v * dt); transform.Rotate(0f, 0f, 540f * dt * dir);
            var c = _sr.color; c.a = Mathf.Clamp01((_deadT - _t) / 0.2f); _sr.color = c;
            if (_t > _deadT) Destroy(gameObject);
            return;
        }
        if (_t > life || owner == null) { End(false, false); return; }
        if (!_spin) transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(_v.y, Mathf.Abs(_v.x)) * Mathf.Rad2Deg * dir);
        Vector2 p = transform.position, step = _v * dt;
        if (_t > flat) _v.y -= g * dt;
        // walls / floors stop it (Ground layer)
        var hit = Physics2D.CircleCast(p, R * 0.6f, step.normalized, step.magnitude, LayerMask.GetMask("Ground"));
        if (hit.collider != null && !hit.collider.isTrigger)
        {
            // skimmer: skips off a floor (not a wall) up to `bounces` times
            if (bounces > 0 && hit.normal.y > 0.6f && _v.y < 0f) { bounces--; transform.position = hit.centroid + hit.normal * 0.02f; _v.y = Mathf.Max(3.5f, -_v.y * 0.55f); _v.x *= 0.94f; if (RacerAttack.OnCamera(hit.point)) DashFx.DjPuff(hit.point, order); return; }
            transform.position = hit.centroid; End(false, true); return;
        }
        p += step; transform.position = p;
        if (vis.x != 0f || vis.y != 0f) { _pic.position = transform.position + VisNow; float gk = Mathf.Lerp(1f / 1.35f, 1f, Mathf.Clamp01(_t / VIS_T)); _pic.localScale = new Vector3(gk, gk, 1f); }   // leaves the hand at the held ball's size
        if (owner.ProjectileHit(p, R, dir, kbMul)) { End(true, true); return; }
        // a faint after-image in the set's trail colour
        if ((_ghostT += dt) > 0.035f && _sr.sprite != null && RacerAttack.OnCamera(p))
        {
            _ghostT = 0f;
            var g = new GameObject("WpnGhost"); var gs = g.AddComponent<SpriteRenderer>(); gs.sprite = _sr.sprite; gs.sortingOrder = order; gs.sortingLayerID = layer;
            g.transform.position = _pic.position; g.transform.rotation = transform.rotation; g.transform.localScale = transform.localScale;
            g.AddComponent<Ghost>().c = new Color(_trail.r, _trail.g, _trail.b, 0.55f);
        }
    }
    float _deadT;
    void End(bool hit, bool bounce)
    {
        if (hit) Hits++;
        LastRange = Mathf.Abs(transform.position.x - _p0.x);
        if (WeaponDefs.Log) Debug.Log($"[Wpn] THROW-END range={LastRange:F1} t={_t:F2} {(hit ? "racer" : bounce ? "wall" : "spent")} x={transform.position.x:F1} y={transform.position.y:F1}");
        if (RacerAttack.OnCamera(transform.position)) DashFx.DjPuff(transform.position, order);
        if (_pic != null) { _pic.localPosition = Vector3.zero; _pic.localScale = Vector3.one; }
        if (bounce && !Old && _sr != null) { _dead = true; _deadT = _t + 0.45f; _v = new Vector2(-dir * 4.5f, 7.5f); return; }
        Destroy(gameObject);
    }
    class Ghost : MonoBehaviour
    {
        public Color c; float _t; SpriteRenderer _sr;
        void Update()
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            _t += Time.deltaTime; if (_t > 0.18f) { Destroy(gameObject); return; }
            var k = c; k.a *= 1f - _t / 0.18f; _sr.color = k;
            transform.localScale *= 1f - Time.deltaTime * 2f;
        }
    }
}

/// KRIS 11:0x: EXCLUSIVE (tier 5) labels shimmer gold
public class RarityGlow : MonoBehaviour
{
    public int tier = 5; UnityEngine.UI.Graphic _g;
    void Update() { if (_g == null) _g = GetComponent<UnityEngine.UI.Graphic>(); if (_g != null) _g.color = Rarity.Col(tier); }
}
