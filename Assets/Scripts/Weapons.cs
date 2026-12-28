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
    public const int Bamboo = 0, Fan = 1, Mallet = 2, COUNT = 3;
    public struct Def
    {
        public string file, en, ru; public int hits, victims; public float kb, vy, w, h, su, ac, rc, lockAfter, hurt, len;
        public Vector2 grip; public float axis; public Color glow;
    }
    public static readonly Def[] D =
    {
        new Def { file = "weapon_bamboo", en = "BAMBOO STAFF", ru = "БАМБУК", hits = 3, victims = 6, kb = 21f, vy = 0f, w = 3.0f, h = 1.8f,
                  su = 0.10f, ac = 0.10f, rc = 0.18f, lockAfter = 0.30f, hurt = 0.35f, len = 1.45f, grip = new Vector2(0.10f, 0.06f), axis = 50f, glow = new Color(0.55f, 1f, 0.45f, 0.5f) },
        new Def { file = "weapon_fan",    en = "PAPER FAN",    ru = "ВЕЕР",   hits = 3, victims = 8, kb = 17f, vy = 0f, w = 5.0f, h = 3.6f,
                  su = 0.08f, ac = 0.12f, rc = 0.18f, lockAfter = 0.30f, hurt = 0.30f, len = 1.0f, grip = new Vector2(0.22f, 0.12f), axis = 62f, glow = new Color(1f, 0.6f, 0.85f, 0.5f) },
        new Def { file = "weapon_mallet", en = "MOCHI MALLET", ru = "МОЛОТ",  hits = 2, victims = 6, kb = 26f, vy = 0f, w = 3.0f, h = 1.6f,
                  su = 0.18f, ac = 0.10f, rc = 0.25f, lockAfter = 0.45f, hurt = 0.45f, len = 1.4f, grip = new Vector2(0.06f, 0.05f), axis = 47f, glow = new Color(1f, 0.8f, 0.4f, 0.5f) },
    };
    static readonly Sprite[] _spr = new Sprite[COUNT];
    /// the item sprite, pivot on the grip, `len` world units across its longest side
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
    /// HUD: the item centred (for the ATTACK button icon)
    static readonly Sprite[] _icon = new Sprite[COUNT];
    public static Sprite Icon(int k)
    {
        if (k < 0 || k >= COUNT) return null;
        if (_icon[k] != null) return _icon[k];
        var tex = Resources.Load<Texture2D>("Weapons/" + D[k].file);
        if (tex == null) return null;
        return _icon[k] = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
    public static string Name(int k)
    {
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        return k < 0 || k >= COUNT ? "" : ru ? D[k].ru : D[k].en;
    }
    public static int RandomKind() { float r = Random.value; return r < 0.4f ? Bamboo : r < 0.75f ? Fan : Mallet; }

    static bool _logRead, _log;
    public static bool Log { get { if (!_logRead) { _logRead = true; var u = Application.absoluteURL ?? ""; _log = u.Contains("wpnlog=1") || u.Contains("atklog=1"); } return _log; } }
    /// race stats (log / results): pickups, landed weapon swings, breaks
    public static int Picks, HitsLanded, Breaks;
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
    public static readonly List<WeaponPickup> All = new List<WeaponPickup>();
    const float R = 0.75f, RESPAWN = 9f;
    int _kind; float _gone = -1f, _popT = -9f; Vector3 _home;
    SpriteRenderer _sr, _glow; Transform _item;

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
        Roll();
    }

    void Roll()
    {
        _kind = fixedKind >= 0 && fixedKind < WeaponDefs.COUNT ? fixedKind : WeaponDefs.RandomKind();
        var tex = WeaponDefs.Icon(_kind);
        _sr.sprite = tex;
        // icon sprites are 100 ppu (~2.5 u) → show at ~1.15 u
        if (tex != null) { float s = 1.15f / Mathf.Max(tex.bounds.size.x, tex.bounds.size.y); _item.localScale = new Vector3(s, s, 1f); }
        _glow.color = WeaponDefs.D[_kind].glow;
        _popT = Time.time;
    }

    void Update()
    {
        bool on = RacerAttack.ModeOn;
        if (_sr == null) return;
        if (!on) { _sr.enabled = _glow.enabled = false; return; }
        if (_gone >= 0f)
        {
            _gone += Time.deltaTime;
            if (_gone < RESPAWN) { _sr.enabled = _glow.enabled = false; return; }
            _gone = -1f; Roll();
        }
        _sr.enabled = _glow.enabled = true;
        float t = Time.time;
        float pop = Mathf.Clamp01((t - _popT) / 0.35f); pop = 1f + Mathf.Sin(pop * Mathf.PI) * 0.35f * (1f - pop) + (pop < 1f ? (pop - 1f) * 0.6f : 0f);
        transform.position = _home + Vector3.up * Mathf.Sin(t * 2.2f + _home.x) * 0.14f;
        transform.localScale = Vector3.one * Mathf.Max(0.05f, pop);
        _item.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.7f + _home.x * 0.3f) * 9f);
        _glow.transform.localScale = Vector3.one * (2.3f + Mathf.Sin(t * 4.5f) * 0.25f);
        if (!RacerAttack.Allowed) return;   // visible from the start, takeable once attacks are live (GO + 3 s)
        Vector2 c = transform.position;
        foreach (var o in RacerBody.All)
        {
            if (o == null || !o.isActiveAndEnabled || o.Col == null) continue;
            var b = o.Col.bounds;
            float dx = Mathf.Max(b.min.x - c.x, 0f, c.x - b.max.x), dy = Mathf.Max(b.min.y - c.y, 0f, c.y - b.max.y);
            if (dx * dx + dy * dy > R * R) continue;
            if (GhostFly.IsPhys(o)) continue;
            var rp = o.GetComponent<RacePlayer>(); if (rp != null && rp.hasFinished) continue;
            var atk = o.GetComponent<RacerAttack>(); if (atk == null || !atk.GiveWeapon(_kind)) continue;
            _gone = 0f; _sr.enabled = _glow.enabled = false;
            if (o.IsHuman || RacerAttack.OnCamera(c)) PickFx(c);
            break;
        }
    }

    void PickFx(Vector2 at) => DashFx.DjPuff(at, 6);
}

/// the item in a racer's hand: follows the hand, rests over the shoulder, winds up and swings with the attack
public class WeaponHeld : MonoBehaviour
{
    public Transform owner; public int kind; public CharacterRunner cr;
    SpriteRenderer _sr; float _ang = 105f, _from, _to, _t0 = -9f, _dur; int _face = 1;
    public void Init()
    {
        _sr = gameObject.AddComponent<SpriteRenderer>(); _sr.sprite = WeaponDefs.Sprite(kind);
        Order();
    }
    void Order()
    {
        var b = cr != null ? cr.BodyRenderer : null;
        if (b != null) { _sr.sortingLayerID = b.sortingLayerID; _sr.sortingOrder = b.sortingOrder + 1; } else _sr.sortingOrder = 30;
    }
    /// animate the pointing angle (deg, for a racer facing right: 0 = forward, 90 = up) from → to over dur
    public void Swing(float from, float to, float dur) { _from = from; _to = to; _t0 = Time.time; _dur = Mathf.Max(0.01f, dur); }
    public void Rest() { Swing(_ang, 105f, 0.15f); }
    void LateUpdate()
    {
        if (owner == null || !owner.gameObject.activeInHierarchy) { Destroy(gameObject); return; }
        if (_t0 > 0f) { float u = Mathf.Clamp01((Time.time - _t0) / _dur); u = 1f - (1f - u) * (1f - u); _ang = Mathf.LerpAngle(_from, _to, u); }
        else _ang = 105f + Mathf.Sin(Time.time * 6f) * 4f;
        if (_t0 > 0f && Time.time - _t0 > _dur + 0.5f) _t0 = -9f;
        if (cr != null) _face = cr.Face < 0 ? -1 : 1;
        var def = WeaponDefs.D[kind];
        transform.position = owner.position + new Vector3(_face * 0.22f, -0.12f, 0f);
        transform.localScale = new Vector3(_face, 1f, 1f);
        transform.rotation = Quaternion.Euler(0f, 0f, _face * (_ang - def.axis));
        if (cr != null && cr.BodyRenderer != null) { _sr.enabled = cr.BodyRenderer.enabled; Order(); }
    }

    /// broken: a few splinters fly off + a puff
    public static void BreakFx(Vector3 at, int kind, int order)
    {
        if (!RacerAttack.OnCamera(at)) return;
        DashFx.DjPuff(at, order);
        var spr = WeaponDefs.Sprite(kind); if (spr == null) return;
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
