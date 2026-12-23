using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// D2 (Kris 23.12 14:53, mockups C3e / hybrid4 fest.py): the live lobby scene behind the new lobby chrome.
/// A night festival street built from the game's own background kit (moon, mountains, far pagodas, houses + sakura,
/// stalls / torii / lantern posts with paper-lantern strings, shrine floor), scrolling with parallax while four heroes
/// run left → right with their real run cycles. The cadence follows the ground speed (M23: frames per distance, no foot
/// slide). The camera keeps the group framed while they drift and overtake. Gags: a crate on the street (everybody hops
/// over it, one trips «Ой!», the crate tumbles away, someone overtakes «Хи-хи!»), short dialogue bubbles, a hop.
/// Fireworks, petals (Settings → petals), lantern flicker, speed lines, vignette.
/// UI-only (RawImages in its own nested canvas, so the chrome never rebuilds), ~140 graphics, no allocations per frame.
/// Reduce motion: the street stops, heroes stand idle, no petals / fireworks / lines. Heroes are never mirrored.
public class LobbyScene : MonoBehaviour
{
    public static LobbyScene Instance;
    public static bool Showing => Instance != null && Instance.gameObject.activeInHierarchy;

    const float GY = 214f;          // ground line (ref px from the bottom of the canvas)
    const float SPEED = 820f;       // camera speed, ref px / s (k = 1 layer)
    const float HS = 1.72f;         // hero scale (frames are 270 x 220) — D2b: bigger, like C3e

    static Texture2D _white, _radial, _petal, _vig, _sky;
    Texture2D _kit, _decor, _moon, _floor;
    readonly Dictionary<string, Rect> _kitR = new Dictionary<string, Rect>(), _decR = new Dictionary<string, Rect>();

    RectTransform _rt;
    float _w = -1f, _h = -1f, _camX, _t;
    RawImage _skyImg, _ground;

    // ── parallax layers ────────────────────────────────────────────────────────────────────────
    class Item { public RectTransform rt; public float frac, w, y; public Graphic g; public float flick; }
    class Layer { public RectTransform root; public float k, design, period; public readonly List<Item> items = new List<Item>(); }
    readonly List<Layer> _layers = new List<Layer>();
    Layer _street;

    // ── heroes ─────────────────────────────────────────────────────────────────────────────────
    class Hero
    {
        public string set; public RawImage img; public RectTransform rt;
        public Texture2D[] run; public Texture2D idle, jump, fall, land, hurt, victory;
        public float pxPerFrame, frac, amp, om, ph, scale, y0, anim, off, lastX, x;
        public float jumpT = -9f, jumpDur, jumpH, tripT = -9f, landT = -9f, dustT; public bool cheer;
        public bool handled;
    }
    readonly List<Hero> _heroes = new List<Hero>();

    // ── gags / fx ──────────────────────────────────────────────────────────────────────────────
    RawImage _crate; float _crateX = -1e6f, _crateVX, _crateY, _crateVY, _crateRot, _crateSpin; Hero _victim; bool _crateActive, _passSaid;
    float _gagT = 2.2f; int _gagN;
    class Bubble { public RectTransform rt; public Text t; public Hero h; public float t0, dur, dy; }
    readonly List<Bubble> _bubbles = new List<Bubble>();
    class Puff { public RectTransform rt; public RawImage img; public float t0 = -9f, x, y, s; }
    readonly List<Puff> _puffs = new List<Puff>();
    class Spark { public RectTransform rt; public Image img, head; public float ang, sp; }
    class Burst { public float t0 = -9f, x, y; public Color c; public RectTransform rocket; public RawImage flash; public readonly List<Spark> s = new List<Spark>(); }
    readonly List<Burst> _bursts = new List<Burst>();
    float _fwT = 1.2f; int _fwN;
    class Petal { public RectTransform rt; public RawImage img; public float x, y, vx, vy, ph, spin, rot; }
    readonly List<Petal> _petals = new List<Petal>();
    readonly List<RectTransform> _lines = new List<RectTransform>();
    readonly float[] _lineY = new float[8], _lineL = new float[8], _lineP = new float[8];
    readonly List<RectTransform> _stars = new List<RectTransform>(); readonly List<Image> _starImg = new List<Image>(); readonly List<float> _starPh = new List<float>();
    RectTransform _moonRt, _moonGlow, _fx, _actors;

    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    static string L(string en, string ru) => Ru ? ru : en;

    public static LobbyScene Create(Transform canvasRoot, int sibling)
    {
        if (Instance != null) return Instance;
        var go = new GameObject("LobbyScene", typeof(RectTransform), typeof(Canvas));
        go.layer = canvasRoot.gameObject.layer;
        go.transform.SetParent(canvasRoot, false);
        go.transform.SetSiblingIndex(Mathf.Clamp(sibling, 0, canvasRoot.childCount - 1));
        var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var s = go.AddComponent<LobbyScene>();
        return s;
    }

    void Awake() { Instance = this; _rt = (RectTransform)transform; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    // ── textures ───────────────────────────────────────────────────────────────────────────────
    static Texture2D Tex(int w, int h, System.Func<float, float, Color> f, bool point = false)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = point ? FilterMode.Point : FilterMode.Bilinear };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
        t.SetPixels(px); t.Apply(false, true); return t;
    }
    static void MakeStatic()
    {
        if (_white == null) _white = Tex(4, 4, (x, y) => Color.white);
        if (_radial == null) _radial = Tex(64, 64, (x, y) => { float d = Mathf.Clamp01(Mathf.Sqrt((x - .5f) * (x - .5f) + (y - .5f) * (y - .5f)) * 2f); float a = (1f - d); return new Color(1, 1, 1, a * a); });
        if (_petal == null) _petal = Tex(24, 14, (x, y) =>
        {
            float dx = (x - .5f) * 2f, dy = (y - .5f) * 2f; float e = dx * dx + dy * dy * (1f - .35f * dx);
            float a = Mathf.Clamp01((1f - e) * 4f);
            return Color.Lerp(new Color(1f, .78f, .86f), new Color(1f, .62f, .76f), x) * new Color(1, 1, 1, a);
        });
        if (_vig == null) _vig = Tex(64, 64, (x, y) =>
        {
            float dx = (x - .5f) * 2f, dy = (y - .42f) * 1.7f; float d = Mathf.Sqrt(dx * dx + dy * dy);
            return new Color(.024f, .024f, .055f, Mathf.Clamp01((d - .55f) / .7f) * .55f);
        });
    }
    static Color C(int r, int g, int b, float a = 1f) => new Color(r / 255f, g / 255f, b / 255f, a);

    void LoadAtlas(string path, Dictionary<string, Rect> into, out Texture2D tex)
    {
        tex = Resources.Load<Texture2D>(path);
        var js = Resources.Load<TextAsset>(path);
        if (tex == null || js == null) return;
        foreach (var e in JsonUtility.FromJson<Manifest>(js.text).sprites)
            into[e.name] = new Rect(e.x / (float)tex.width, e.y / (float)tex.height, e.w / (float)tex.width, e.h / (float)tex.height);
    }
    [System.Serializable] class Manifest { public Entry[] sprites; }
    [System.Serializable] class Entry { public string name; public int x, y, w, h; }

    // ── build ──────────────────────────────────────────────────────────────────────────────────
    static GameObject Go(string n, Transform p, params System.Type[] t)
    {
        var l = new List<System.Type> { typeof(RectTransform) }; l.AddRange(t);
        var g = new GameObject(n, l.ToArray()); g.layer = p.gameObject.layer; g.transform.SetParent(p, false); return g;
    }
    static RectTransform BL(GameObject g, Vector2 pivot)
    {
        var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = pivot; return r;
    }
    RawImage Raw(Transform p, string n, Texture tex, Rect uv, Vector2 size, Color c, Vector2 pivot)
    {
        var ri = Go(n, p, typeof(RawImage)).GetComponent<RawImage>(); ri.texture = tex; ri.uvRect = uv; ri.color = c; ri.raycastTarget = false;
        var r = BL(ri.gameObject, pivot); r.sizeDelta = size; return ri;
    }
    RectTransform Box(Transform p, string n, Vector2 size, Color c, Vector2 pivot)
    {
        var im = Go(n, p, typeof(Image)).GetComponent<Image>(); im.color = c; im.raycastTarget = false;
        var r = BL(im.gameObject, pivot); r.sizeDelta = size; return r;
    }

    void Start()
    {
        MakeStatic();
        LoadAtlas("Backgrounds/Kit/bgkit_atlas", _kitR, out _kit);
        LoadAtlas("Decor/decor_atlas", _decR, out _decor);
        _moon = Resources.Load<Texture2D>("Backgrounds/Kit/bg_moon");
        var cv = GetComponent<Canvas>(); cv.overrideSorting = false;
        Build();
    }

    Layer NewLayer(string n, float k, float design)
    {
        var l = new Layer { k = k, design = design };
        l.root = (RectTransform)Go(n, transform).transform; l.root.anchorMin = Vector2.zero; l.root.anchorMax = Vector2.one; l.root.offsetMin = l.root.offsetMax = Vector2.zero;
        _layers.Add(l); return l;
    }
    Item KitItem(Layer l, string name, float scale, float x, float y, Color tint, bool decor = false)
    {
        var map = decor ? _decR : _kitR; var tex = decor ? _decor : _kit;
        if (tex == null || !map.TryGetValue(name, out var uv)) return null;
        float pw = uv.width * tex.width * scale, ph = uv.height * tex.height * scale;
        var ri = Raw(l.root, name, tex, uv, new Vector2(pw, ph), tint, new Vector2(.5f, 0f));
        var it = new Item { rt = ri.rectTransform, frac = x / l.design, w = pw, y = y, g = ri };
        l.items.Add(it); return it;
    }

    void Build()
    {
        var hz1 = C(150, 120, 200); var hz2 = C(185, 160, 220); var night = C(255, 255, 255);
        // sky + moon
        _skyImg = Raw(transform, "Sky", null, new Rect(0, 0, 1, 1), Vector2.zero, Color.white, Vector2.zero);
        var sr = _skyImg.rectTransform; sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one; sr.offsetMin = sr.offsetMax = Vector2.zero;
        BuildStars();
        _moonGlow = Raw(transform, "MoonGlow", _radial, new Rect(0, 0, 1, 1), new Vector2(760, 760), C(255, 230, 190, .22f), new Vector2(.5f, .5f)).rectTransform;
        if (_moon != null) _moonRt = Raw(transform, "Moon", _moon, new Rect(0, 0, 1, 1), new Vector2(270, 270), Color.white, new Vector2(.5f, .5f)).rectTransform;
        _fx = (RectTransform)Go("Fireworks", transform).transform; _fx.anchorMin = Vector2.zero; _fx.anchorMax = Vector2.one; _fx.offsetMin = _fx.offsetMax = Vector2.zero;
        BuildFireworks();

        // mountains (continuous strip), far halls, back houses + sakura
        var mt = NewLayer("Mountains", .05f, 1286f * 4f);
        for (int i = 0; i < 4; i++) KitItem(mt, "mountains", 1.25f, 643f + i * 1286f, GY + 150f, C(120, 98, 170));
        var l1 = NewLayer("FarHalls", .22f, 1530f);
        KitItem(l1, "buildings_0", 1.38f, 190, GY + 150, hz1); KitItem(l1, "buildings_3", 1.44f, 670, GY + 150, hz1);
        KitItem(l1, "trees_1", 1.32f, 1080, GY + 150, hz1); KitItem(l1, "buildings_1", 1.32f, 1356, GY + 150, hz1);
        var l2 = NewLayer("Houses", .42f, 2300f);
        KitItem(l2, "buildings_1", 1.8f, 215, GY + 96, hz2); KitItem(l2, "buildings_0", 1.5f, 670, GY + 96, hz2);
        KitItem(l2, "trees_1", 1.68f, 985, GY + 96, hz2); KitItem(l2, "buildings_3", 1.8f, 1415, GY + 96, hz2);
        KitItem(l2, "trees_4", 1.44f, 1870, GY + 96, hz2); KitItem(l2, "buildings_1", 1.56f, 2135, GY + 96, hz2);

        // festival street: sakura, stalls, torii, lantern posts + paper-lantern strings
        _street = NewLayer("Street", .72f, 3456f);
        float sy = GY + 40f;
        KitItem(_street, "trees_0", 1.5f, 168, sy, night); KitItem(_street, "buildings_2", 2.76f, 624, sy, night);
        KitItem(_street, "buildings_4", 2.88f, 1380, sy, night); KitItem(_street, "props_1", 1.56f, 1872, sy, night);
        KitItem(_street, "buildings_2", 2.76f, 2352, sy, night); KitItem(_street, "trees_2", 1.92f, 2928, sy, night);
        KitItem(_street, "props_1", 1.56f, 3288, sy, night);
        LanternString(-144, 1032, sy + 420, 60); LanternString(1680, 2760, sy + 436, 60); LanternString(2760, 3600, sy + 412, 50);

        // ground: shrine floor tiles, scrolling 1:1, darker towards the bottom
        _ground = Raw(transform, "Ground", Cobble(), new Rect(0, 0, 1, 1), new Vector2(10, GY + 6), Color.white, Vector2.zero);
        var gs = Raw(transform, "GroundShade", Tex(1, 32, (x, y) => new Color(.03f, .025f, .06f, Mathf.Lerp(.7f, .05f, y))), new Rect(0, 0, 1, 1), new Vector2(10, GY + 6), Color.white, Vector2.zero);
        gs.rectTransform.anchorMax = new Vector2(1, 0); gs.rectTransform.offsetMax = new Vector2(0, GY + 6);
        _ground.rectTransform.anchorMax = new Vector2(1, 0); _ground.rectTransform.offsetMax = new Vector2(0, GY + 6);
        Box(transform, "Kerb", new Vector2(10, 4), C(20, 14, 30, .7f), Vector2.zero).anchorMax = new Vector2(1, 0);
        var kerb = (RectTransform)transform.Find("Kerb"); kerb.offsetMin = new Vector2(0, GY + 2); kerb.offsetMax = new Vector2(0, GY + 6);

        // petals (mid) + actors + speed lines + vignette
        BuildPetals();
        _actors = (RectTransform)Go("Actors", transform).transform; _actors.anchorMin = Vector2.zero; _actors.anchorMax = Vector2.one; _actors.offsetMin = _actors.offsetMax = Vector2.zero;
        BuildHeroes();
        if (_decor != null && _decR.TryGetValue("crate", out var cuv))
        {
            _crate = Raw(_actors, "Crate", _decor, cuv, new Vector2(98, 98), C(225, 205, 190), new Vector2(.5f, .5f));
            _crate.gameObject.SetActive(false);
        }
        for (int i = 0; i < 28; i++)
        {
            var p = new Puff(); p.img = Raw(_actors, "Puff", _radial, new Rect(0, 0, 1, 1), new Vector2(60, 40), C(235, 225, 235, 0f), new Vector2(.5f, .5f)); p.rt = p.img.rectTransform;
            p.img.gameObject.SetActive(false); _puffs.Add(p);
        }
        for (int i = 0; i < 8; i++)
        {
            // D2b: bold white speed lines through the runners (C3e)
            var r = Box(transform, "Line", new Vector2(200, 4), new Color(1, 1, 1, i % 3 == 0 ? .62f : .38f), new Vector2(0, .5f)); _lines.Add(r);
            _lineY[i] = GY + 20f + i * 58f + Random.Range(-14f, 14f); _lineL[i] = Random.Range(150f, 360f); _lineP[i] = Random.value;
        }
        var vg = Raw(transform, "Vignette", _vig, new Rect(0, 0, 1, 1), Vector2.zero, Color.white, Vector2.zero).rectTransform;
        vg.anchorMin = Vector2.zero; vg.anchorMax = Vector2.one; vg.offsetMin = vg.offsetMax = Vector2.zero;
        for (int i = 0; i < 3; i++) BuildBubble();
    }

    void LanternString(float x0, float x1, float y0, float sag)
    {
        // a sagging cord (6 straight pieces) with 7 paper lanterns + warm glows, all riding the street layer
        int seg = 6;
        for (int i = 0; i < seg; i++)
        {
            float q0 = i / (float)seg, q1 = (i + 1) / (float)seg;
            float ax = Mathf.Lerp(x0, x1, q0), ay = y0 - sag * 4f * q0 * (1 - q0), bx = Mathf.Lerp(x0, x1, q1), by = y0 - sag * 4f * q1 * (1 - q1);
            float len = Mathf.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            var r = Box(_street.root, "Cord", new Vector2(len + 2, 3), C(28, 18, 26), new Vector2(.5f, .5f));
            r.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(by - ay, bx - ax) * Mathf.Rad2Deg);
            _street.items.Add(new Item { rt = r, frac = (ax + bx) * .5f / _street.design, w = len, y = (ay + by) * .5f });
        }
        Rect puv = default; bool hasPaper = _decor != null && _decR.TryGetValue("hang_paper_0", out puv);
        for (int i = 1; i < 8; i++)
        {
            float q = i / 8f, x = Mathf.Lerp(x0, x1, q), y = y0 - sag * 4f * q * (1 - q);
            var g = Raw(_street.root, "Glow", _radial, new Rect(0, 0, 1, 1), new Vector2(130, 130), C(255, 170, 90, .34f), new Vector2(.5f, .5f));
            _street.items.Add(new Item { rt = g.rectTransform, frac = x / _street.design, w = 130, y = y - 34, g = g, flick = Random.Range(0f, 6.28f) });
            if (!hasPaper) continue;
            var p = Raw(_street.root, "Paper", _decor, puv, new Vector2(40, 64), Color.white, new Vector2(.5f, 1f));
            _street.items.Add(new Item { rt = p.rectTransform, frac = x / _street.design, w = 40, y = y + 4 });
        }
    }

    void BuildHeroes()
    {
        // the player's hero leads the group in the front row; three friends around it (never mirrored)
        var sets = new List<string>();
        int pc = Mathf.Clamp(CharacterRunner.PlayerChoice, 0, CharacterRunner.SETS.Length - 1);
        string me = CharacterRunner.SETS[pc];
        foreach (var s in new[] { "hoodie", "flowers", "athlete", "courier", "mechanic" }) if (s != me && sets.Count < 4) sets.Add(s);
        // D2b: five runners (Goro joins). Order back → front: two back-row runners, then the front row (left → right)
        var order = new[] { sets[3], sets[2], sets[0], me, sets[1] };
        var fr = new[] { .06f, .60f, .18f, .47f, .76f };
        var dep = new[] { 1, 1, 0, 0, 0 };
        for (int i = 0; i < order.Length; i++)
        {
            var h = new Hero { set = order[i] };
            var names = new List<Texture2D>();
            for (int f = 0; f < 40; f++) { var t = Resources.Load<Texture2D>("Characters/" + h.set + "_run_" + f.ToString("00")); if (t == null) break; names.Add(t); }
            if (names.Count < 8) { names.Clear(); for (int f = 0; f < 4; f++) { var t = Resources.Load<Texture2D>("Characters/" + h.set + "_" + f); if (t != null) names.Add(t); } }
            h.run = names.ToArray();
            h.pxPerFrame = h.run.Length >= 8 ? (h.set == "hoodie" ? 32.4f : 25.1f) : 118f;
            h.idle = Resources.Load<Texture2D>("Characters/" + h.set + "_idle");
            h.jump = Resources.Load<Texture2D>("Characters/" + h.set + "_jump");
            h.fall = Resources.Load<Texture2D>("Characters/" + h.set + "_fall");
            h.land = Resources.Load<Texture2D>("Characters/" + h.set + "_land");
            h.hurt = Resources.Load<Texture2D>("Characters/" + h.set + "_hurt");
            h.victory = Resources.Load<Texture2D>("Characters/" + h.set + "_victory");
            h.frac = fr[i]; h.amp = Random.Range(38f, 70f); h.om = Random.Range(.55f, .95f); h.ph = Random.Range(0f, 6.28f);
            h.scale = dep[i] == 1 ? HS * .86f : HS; h.y0 = dep[i] == 1 ? GY + 18f : GY - 12f;
            h.anim = Random.Range(0f, 30f);
            h.img = Raw(_actors, "Hero_" + h.set, h.run.Length > 0 ? h.run[0] : h.idle, new Rect(0, 0, 1, 1), new Vector2(270 * h.scale, 220 * h.scale),
                dep[i] == 1 ? C(190, 178, 212) : Color.white, new Vector2(.5f, 0f));
            h.rt = h.img.rectTransform;
            _heroes.Add(h);
        }
    }

    void BuildBubble()
    {
        var b = new Bubble();
        var im = Go("Bubble", _actors, typeof(Image)).GetComponent<Image>(); im.sprite = LobbyV2.Cut(8); im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 2f; im.color = C(250, 246, 238); im.raycastTarget = false;
        b.rt = BL(im.gameObject, new Vector2(.5f, 0f)); b.rt.sizeDelta = new Vector2(160, 62);
        var ol = Go("Edge", im.transform, typeof(Image)).GetComponent<Image>(); ol.sprite = LobbyV2.Cut(8); ol.type = Image.Type.Sliced; ol.pixelsPerUnitMultiplier = 2f; ol.color = C(16, 19, 26); ol.raycastTarget = false;
        var orr = (RectTransform)ol.transform; orr.anchorMin = Vector2.zero; orr.anchorMax = Vector2.one; orr.offsetMin = new Vector2(-4, -4); orr.offsetMax = new Vector2(4, 4); ol.transform.SetAsFirstSibling();
        // keep the dark edge behind the white body
        var body = Go("Body", im.transform, typeof(Image)).GetComponent<Image>(); body.sprite = LobbyV2.Cut(8); body.type = Image.Type.Sliced; body.pixelsPerUnitMultiplier = 2f; body.color = im.color; body.raycastTarget = false;
        var brr = (RectTransform)body.transform; brr.anchorMin = Vector2.zero; brr.anchorMax = Vector2.one; brr.offsetMin = brr.offsetMax = Vector2.zero;
        im.color = new Color(0, 0, 0, 0);
        var tail = Box(im.transform, "Tail", new Vector2(18, 18), C(250, 246, 238), new Vector2(.5f, .5f)); tail.anchorMin = tail.anchorMax = new Vector2(.32f, 0f); tail.anchoredPosition = new Vector2(0, 2); tail.localEulerAngles = new Vector3(0, 0, 45);
        tail.SetSiblingIndex(1);
        b.t = Go("T", im.transform, typeof(Text)).GetComponent<Text>();
        b.t.font = LobbyV2.F("BlackItalic"); b.t.fontSize = 34; b.t.color = C(16, 19, 26); b.t.alignment = TextAnchor.MiddleCenter; b.t.raycastTarget = false;
        b.t.horizontalOverflow = HorizontalWrapMode.Overflow; b.t.verticalOverflow = VerticalWrapMode.Overflow;
        var tr = b.t.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
        im.gameObject.SetActive(false);
        _bubbles.Add(b);
    }

    void BuildFireworks()
    {
        // D2b: bold pixel bursts like C3e — chunky yellow dashes with white-hot heads, two rings, a centre flash
        for (int b = 0; b < 3; b++)
        {
            var bu = new Burst();
            bu.rocket = Box(_fx, "Rocket", new Vector2(6, 46), Color.white, new Vector2(.5f, 0f)); bu.rocket.gameObject.SetActive(false);
            bu.flash = Raw(_fx, "Flash", _radial, new Rect(0, 0, 1, 1), new Vector2(200, 200), new Color(1f, .95f, .8f, 0f), new Vector2(.5f, .5f));
            bu.flash.gameObject.SetActive(false);
            for (int i = 0; i < 34; i++)
            {
                bool inner = i >= 22; int n = inner ? 12 : 22, k = inner ? i - 22 : i;
                var r = Box(_fx, "Spark", new Vector2(30, 6), Color.white, new Vector2(1f, .5f));
                var head = Box(r, "Head", new Vector2(8, 8), Color.white, new Vector2(1f, .5f));
                head.anchorMin = head.anchorMax = new Vector2(1f, .5f); head.anchoredPosition = new Vector2(2, 0);
                r.gameObject.SetActive(false);
                bu.s.Add(new Spark { rt = r, img = r.GetComponent<Image>(), head = head.GetComponent<Image>(), ang = (k + (inner ? .5f : 0f)) / n * 6.283f + Random.Range(-.05f, .05f), sp = inner ? Random.Range(.48f, .58f) : Random.Range(.86f, 1f) });
            }
            _bursts.Add(bu);
        }
    }

    void BuildStars()
    {
        // D2b: the sky is not empty — a few pixel stars that twinkle (placed in Relayout for the current size)
        var root = (RectTransform)Go("Stars", transform).transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
        for (int i = 0; i < 40; i++)
        {
            float sz = i % 7 == 0 ? 6f : (i % 3 == 0 ? 4f : 3f);
            var r = Box(root, "Star", new Vector2(sz, sz), new Color(1f, .96f, .88f, .7f), new Vector2(.5f, .5f));
            _stars.Add(r); _starImg.Add(r.GetComponent<Image>()); _starPh.Add(Random.Range(0f, 6.28f));
        }
    }

    static Texture2D _cobble;
    static Texture2D Cobble()
    {
        // D2b: textured cobblestone street (pixel art, point-filtered, tiles horizontally)
        if (_cobble != null) return _cobble;
        const int W = 256, H = 128, RH = 32;
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, name = "cobble" };
        var px = new Color32[W * H];
        var mortar = new Color32(22, 18, 30, 255);
        for (int i = 0; i < px.Length; i++) px[i] = mortar;
        var rnd = new System.Random(7);
        for (int row = 0; row < H / RH; row++)
        {
            int x = row % 2 == 0 ? 0 : -24;
            while (x < W)
            {
                int w = 38 + rnd.Next(22); if (x + w > W - 6 && x + w < W + 30) w = W - x;   // last stone closes the tile seamlessly
                int sh = rnd.Next(18) - 9;
                var baseC = new Color32((byte)(62 + sh), (byte)(54 + sh), (byte)(76 + sh), 255);
                for (int yy = 2; yy < RH - 2; yy++)
                    for (int xx = 2; xx < w - 2; xx++)
                    {
                        // rounded corners
                        int cx = Mathf.Min(xx - 2, w - 3 - xx), cy = Mathf.Min(yy - 2, RH - 3 - yy); if (cx + cy < 2) continue;
                        int gx = ((x + xx) % W + W) % W, gy = row * RH + yy;
                        var c = baseC;
                        if (yy >= RH - 5) c = new Color32((byte)(c.r + 26), (byte)(c.g + 22), (byte)(c.b + 30), 255);        // lit top edge
                        else if (yy <= 4) c = new Color32((byte)(c.r - 16), (byte)(c.g - 14), (byte)(c.b - 16), 255);       // shaded bottom
                        if (rnd.Next(14) == 0) c = new Color32((byte)(c.r - 10), (byte)(c.g - 10), (byte)(c.b - 8), 255);    // grain
                        px[gy * W + gx] = c;
                    }
                x += w;
            }
        }
        t.SetPixels32(px); t.Apply(false, true); _cobble = t; return t;
    }

    void BuildPetals()
    {
        for (int i = 0; i < 16; i++)
        {
            var p = new Petal();
            float s = Random.Range(.7f, 1.35f);
            p.img = Raw(transform, "Petal", _petal, new Rect(0, 0, 1, 1), new Vector2(22 * s, 13 * s), new Color(1, 1, 1, Random.Range(.6f, .95f)), new Vector2(.5f, .5f));
            p.rt = p.img.rectTransform; p.x = Random.Range(0f, 2400f); p.y = Random.Range(GY, 1100f);
            p.vx = -Random.Range(160f, 320f); p.vy = -Random.Range(40f, 90f); p.ph = Random.Range(0f, 6.28f); p.spin = Random.Range(-140f, 140f);
            _petals.Add(p);
        }
    }

    // ── layout on size change ──────────────────────────────────────────────────────────────────
    void Relayout()
    {
        _w = _rt.rect.width; _h = _rt.rect.height;
        // sky gradient by height above the ground line (built for this exact height → no stretching of the bands)
        if (_sky != null) Destroy(_sky);
        float H = Mathf.Max(400f, _h);
        _sky = Tex(1, 256, (x, y) =>
        {
            float hy = y * H - GY;
            if (hy < 0) return C(14, 12, 26);
            if (hy < 140) return Color.Lerp(C(52, 32, 84), C(108, 50, 108), hy / 140f);
            if (hy < 380) return Color.Lerp(C(108, 50, 108), C(46, 27, 82), (hy - 140) / 240f);
            return Color.Lerp(C(46, 27, 82), C(13, 12, 36), Mathf.Clamp01((hy - 380) / Mathf.Max(1f, H - GY - 380)));
        });
        _skyImg.texture = _sky;
        foreach (var l in _layers)
        {
            float maxW = 0f; foreach (var it in l.items) maxW = Mathf.Max(maxW, it.w);
            l.period = Mathf.Max(l.design, _w + maxW + 40f);
            if (l.k <= .06f && l.period > l.design) l.period = l.design;  // the continuous mountain strip keeps its own width
        }
        var rs = new System.Random(11);
        for (int i = 0; i < _stars.Count; i++)
            _stars[i].anchoredPosition = new Vector2((float)rs.NextDouble() * _w, GY + 470f + (float)rs.NextDouble() * Mathf.Max(60f, _h - GY - 470f - 150f));
        float my = Mathf.Min(GY + 560f, _h - 290f);
        if (_moonRt != null) _moonRt.anchoredPosition = new Vector2(_w * .79f, my);
        _moonGlow.anchoredPosition = new Vector2(_w * .79f, my);
    }

    // ── tick ───────────────────────────────────────────────────────────────────────────────────
    void Update()
    {
        if (_skyImg == null) return;
        // squarer screens (4:3 iPad) give the canvas more height than 1080: scale the whole stage up so the street
        // fills the frame instead of leaving a tall empty sky
        var pr = transform.parent as RectTransform;
        if (pr != null)
        {
            float k = Mathf.Max(1f, pr.rect.height / 1080f);
            if (_rt.anchorMax != Vector2.zero || Mathf.Abs(_rt.localScale.x - k) > .001f || Mathf.Abs(_rt.sizeDelta.x * k - pr.rect.width) > .5f)
            {
                _rt.anchorMin = _rt.anchorMax = Vector2.zero; _rt.pivot = Vector2.zero; _rt.anchoredPosition = Vector2.zero;
                _rt.sizeDelta = pr.rect.size / k; _rt.localScale = new Vector3(k, k, 1f);
            }
        }
        if (Mathf.Abs(_rt.rect.width - _w) > .5f || Mathf.Abs(_rt.rect.height - _h) > .5f) Relayout();
        bool calm = Opts.ReduceMotion;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
        _t += dt;
        float v = calm ? 0f : SPEED;
        _camX += v * dt;

        foreach (var l in _layers)
        {
            float off = _camX * l.k;
            foreach (var it in l.items)
            {
                float m = it.w * .5f + 20f;
                float x = Mathf.Repeat(it.frac * l.design - off + m, l.period) - m;
                it.rt.anchoredPosition = new Vector2(x, it.y);
                if (it.flick != 0f && it.g != null) { var c = it.g.color; c.a = .30f + .07f * Mathf.Sin(_t * 3.1f + it.flick) + .04f * Mathf.Sin(_t * 7.7f + it.flick * 2f); it.g.color = c; }
            }
        }
        if (_ground != null)
        {
            const float tw = 256f, th = 128f;     // 1 texel = 1 ref px
            _ground.uvRect = new Rect(_camX / tw, 0f, _w / tw, (GY + 6) / th);
        }
        for (int i = 0; i < _stars.Count; i++)
        {
            var c = _starImg[i].color; c.a = calm ? .6f : .45f + .4f * Mathf.Sin(_t * (1.3f + (i % 5) * .35f) + _starPh[i]); _starImg[i].color = c;
        }
        TickHeroes(dt, calm);
        TickCrate(dt, calm);
        TickGags(dt, calm);
        TickBubbles();
        TickPuffs();
        TickFireworks(dt, calm);
        TickPetals(dt, calm);
        for (int i = 0; i < _lines.Count; i++)
        {
            bool on = !calm;
            if (_lines[i].gameObject.activeSelf != on) _lines[i].gameObject.SetActive(on);
            if (!on) continue;
            float q = Mathf.Repeat(_lineP[i] - _t * .75f, 1f);
            _lines[i].anchoredPosition = new Vector2(q * (_w * .7f + 700f) - 400f, _lineY[i]);   // through the runners, not under the PLAY widget
            _lines[i].sizeDelta = new Vector2(_lineL[i], 4);
        }
    }

    void TickHeroes(float dt, bool calm)
    {
        foreach (var h in _heroes)
        {
            float k = Mathf.Max(1f, _rt.localScale.x), avail = Mathf.Max(600f, _w - 680f / k), ak = avail / 1272f;
            float target = h.frac * avail + (calm ? 0f : h.amp * ak * Mathf.Sin(_t * h.om + h.ph));
            // after a trip the hero has fallen behind: catch up smoothly (runs faster → the cadence rises by itself)
            h.off = Mathf.MoveTowards(h.off, 0f, (_t - h.tripT < .55f ? 0f : 150f) * dt);
            h.x = Mathf.Max(target, 140f) + h.off;
            float gv = calm ? 0f : SPEED + (h.x - h.lastX) / Mathf.Max(dt, 1e-4f);
            if (h.lastX == 0f) gv = SPEED;
            h.lastX = h.x;
            float y = h.y0, rot = 0f; Texture2D tex;
            float je = _t - h.jumpT, te = _t - h.tripT, le = _t - h.landT;
            if (calm) tex = h.idle != null ? h.idle : (h.run.Length > 0 ? h.run[0] : null);
            else if (te < .9f)
            {
                // trip: pitch forward, hop, skid, stand back up
                tex = h.hurt != null ? h.hurt : h.run[0];
                float p = te / .9f;
                y += 60f * Mathf.Max(0f, Mathf.Sin(Mathf.Min(1f, te / .45f) * Mathf.PI));
                rot = -22f * Mathf.Sin(Mathf.Min(1f, p * 1.4f) * Mathf.PI);
                if (te < .55f) h.off -= 380f * dt;
            }
            else if (je < h.jumpDur)
            {
                float p = je / h.jumpDur;
                y += h.jumpH * 4f * p * (1f - p);
                tex = p < .45f ? (h.jump != null ? h.jump : h.run[0]) : (h.fall != null ? h.fall : h.run[0]);
                if (h.cheer && h.victory != null && p < .8f) tex = h.victory;      // D2b: Hana throws her arms up mid-air
                if (p > .97f && h.landT < h.jumpT) { h.landT = _t; h.cheer = false; Dust(h.x - 20f, h.y0, 1.1f); Dust(h.x + 30f, h.y0, .9f); }
            }
            else if (le < .12f) { tex = h.land != null ? h.land : h.run[0]; }
            else
            {
                h.anim += Mathf.Max(0f, gv) * dt / (h.pxPerFrame * h.scale);
                // D2b: little dust kicks behind the feet (front row only, so the back row stays calm)
                if (h.y0 < GY && (h.dustT -= dt) <= 0f) { h.dustT = Random.Range(.16f, .26f); Dust(h.x - 50f * h.scale / HS, h.y0 + 4f, .55f); }
                tex = h.run.Length > 0 ? h.run[(int)h.anim % h.run.Length] : h.idle;
            }
            if (h.img.texture != tex) h.img.texture = tex;
            h.rt.anchoredPosition = new Vector2(h.x, y);
            h.rt.localEulerAngles = new Vector3(0, 0, rot);
        }
    }

    void Dust(float x, float y, float s)
    {
        foreach (var p in _puffs)
        {
            if (_t - p.t0 < .5f) continue;
            p.t0 = _t; p.x = x; p.y = y; p.s = s; p.img.gameObject.SetActive(true); return;
        }
    }
    void TickPuffs()
    {
        foreach (var p in _puffs)
        {
            float e = _t - p.t0;
            if (e > .5f) { if (p.img.gameObject.activeSelf) p.img.gameObject.SetActive(false); continue; }
            float q = e / .5f;
            p.x -= SPEED * Time.unscaledDeltaTime * .9f;       // dust stays on the ground (scrolls with the street)
            p.rt.anchoredPosition = new Vector2(p.x, p.y + 10f + 26f * q);
            p.rt.sizeDelta = new Vector2(84f, 52f) * p.s * (0.6f + q);
            var c = p.img.color; c.a = .75f * (1f - q * q); p.img.color = c;
        }
    }

    // ── gags ───────────────────────────────────────────────────────────────────────────────────
    Hero Find(string set) { foreach (var h in _heroes) if (h.set == set) return h; return null; }
    Hero Leader() { Hero b = null; foreach (var h in _heroes) if (b == null || h.x > b.x) b = h; return b; }

    void TickGags(float dt, bool calm)
    {
        if (calm) return;
        if ((_gagT -= dt) > 0f) return;
        _gagT = Random.Range(3.6f, 5.2f);
        int kind = _gagN++ % 5;
        var ren = Find("hoodie"); var hana = Find("flowers"); var kenji = Find("courier");
        if (kind == 0 || kind == 3) { StartCrate(); return; }
        if (kind == 2 && kenji != null)
        {
            // somebody behind Kenji (he carries his coffee and never slows down)
            Hero caller = null; foreach (var h in _heroes) if (h != kenji && h.y0 < GY && h.x < kenji.x && (caller == null || h.x < caller.x)) caller = h;
            if (caller != null) { Say(caller, L("Kenji, wait!", "Кэндзи, подожди!"), 1.2f); Say(kenji, L("No way!", "Ни за что!"), .9f, .75f); return; }
        }
        if (kind == 1 && ren != null && hana != null)
        {
            if (hana.x < ren.x) { Say(hana, L("Ren, wait up!", "Рен, подожди!"), 1.1f); Say(ren, L("Catch me!", "Догоняй!"), .9f, .7f); }
            else { Say(ren, L("Hana, wait!", "Хана, стой!"), 1.1f); Say(hana, L("Too slow!", "Не догонишь!"), .9f, .7f); }
            return;
        }
        // a happy hop from the leader
        var l = Leader();
        var hop = hana != null && hana.y0 < GY && Random.value < .6f ? hana : l;
        if (hop != null && _t - hop.jumpT > 1.2f) { hop.jumpT = _t; hop.jumpDur = .7f; hop.jumpH = 240f; hop.cheer = hop.set == "flowers"; Say(hop, L("Woo-hoo!", "Йу-ху!"), .8f); }
    }

    void StartCrate()
    {
        if (_crate == null || _crateActive) return;
        _crateActive = true; _passSaid = false;
        _crateX = _camX + _w + 120f; _crateY = GY - 10f; _crateVX = 0f; _crateVY = 0f; _crateRot = 0f; _crateSpin = 0f;
        // the victim: anyone but the current leader
        var l = Leader(); var pool = new List<Hero>();
        foreach (var h in _heroes) { h.handled = false; if (h != l && h.y0 < GY) pool.Add(h); }
        _victim = pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : null;
        _crate.gameObject.SetActive(true);
    }

    void TickCrate(float dt, bool calm)
    {
        if (!_crateActive) return;
        if (calm) { _crateActive = false; _crate.gameObject.SetActive(false); return; }
        // world physics after the kick: slide forward, hop, spin, settle
        if (_crateVX > 0f || _crateY > GY - 10f || _crateVY != 0f)
        {
            _crateX += _crateVX * dt; _crateVX = Mathf.MoveTowards(_crateVX, 0f, 520f * dt);
            _crateVY -= 2600f * dt; _crateY += _crateVY * dt;
            if (_crateY <= GY - 10f) { _crateY = GY - 10f; _crateVY = _crateVY < -300f ? -_crateVY * .35f : 0f; if (_crateVY == 0f) _crateSpin = 0f; }
            _crateRot += _crateSpin * dt;
            if (_crateVY == 0f && _crateY <= GY - 10f) _crateRot = Mathf.Round(_crateRot / 90f) * 90f;
        }
        float sx = _crateX - _camX;
        _crate.rectTransform.anchoredPosition = new Vector2(sx, _crateY + 49f);
        _crate.rectTransform.localEulerAngles = new Vector3(0, 0, _crateRot);
        foreach (var h in _heroes)
        {
            if (h.handled || h.y0 > GY) continue;     // the back-row runner passes behind the crate
            float d = sx - h.x;
            if (h == _victim)
            {
                if (d < 46f && d > -40f)
                {
                    h.handled = true; h.tripT = _t; Say(h, L("Oops!", "Ой!"), .85f, 0f, 250f); Dust(h.x + 30f, GY - 10f, 1.2f);
                    _crateVX = 620f; _crateVY = 760f; _crateSpin = -540f;
                }
            }
            else if (d < 175f && d > 40f && _t - h.jumpT > .8f)
            {
                h.handled = true; h.jumpT = _t; h.jumpDur = .6f; h.jumpH = 190f; h.cheer = h.set == "flowers";
                if (_victim != null && h.x > _victim.x && Random.value < .4f) Say(h, L("Hop!", "Хоп!"), .6f);
            }
        }
        // somebody overtakes the tripped runner and giggles
        if (!_passSaid && _victim != null && _t - _victim.tripT > .35f && _t - _victim.tripT < 2.5f)
        {
            foreach (var h in _heroes)
                if (h != _victim && h.y0 < GY && h.x > _victim.x && h.lastX - SPEED * 0f > _victim.x && h.x - _victim.x < 120f && _t - _victim.tripT < 1.6f)
                {
                    _passSaid = true; Say(h, h.set == "flowers" ? L("Hee-hee!", "Хи-хи!") : L("Ha-ha!", "Ха-ха!"), .9f, .2f); break;
                }
        }
        if (sx < -200f) { _crateActive = false; _crate.gameObject.SetActive(false); }
    }

    void Say(Hero h, string s, float dur, float delay = 0f, float dy = 330f)
    {
        if (h == null) return;
        Bubble pick = null;
        foreach (var b in _bubbles) if (b.h == h && _t - b.t0 < b.dur) { pick = b; break; }
        if (pick == null) foreach (var b in _bubbles) if (_t - b.t0 >= b.dur) { pick = b; break; }
        if (pick == null) return;
        pick.h = h; pick.t0 = _t + delay; pick.dur = dur + delay; pick.dy = dy * h.scale / HS; pick.t.text = s;
        pick.rt.sizeDelta = new Vector2(Mathf.Max(96f, pick.t.preferredWidth + 44f), 62f);
    }

    void TickBubbles()
    {
        foreach (var b in _bubbles)
        {
            float e = _t - b.t0;
            bool on = b.h != null && e >= 0f && e < b.dur - Mathf.Max(0f, 0f);
            if (b.h != null && _t - (b.t0) > b.dur) on = false;
            if (b.rt.gameObject.activeSelf != on) b.rt.gameObject.SetActive(on);
            if (!on) continue;
            float s = e < .14f ? Mathf.Lerp(.4f, 1.08f, e / .14f) : (e < .22f ? Mathf.Lerp(1.08f, 1f, (e - .14f) / .08f) : 1f);
            float left = b.t0 + b.dur - _t - (b.t0 - _t > 0 ? 0 : 0);
            if (left < .12f) s *= Mathf.Clamp01(left / .12f);
            b.rt.localScale = new Vector3(s, s, 1f);
            b.rt.anchoredPosition = new Vector2(b.h.x + 40f, b.h.rt.anchoredPosition.y + b.dy);
        }
    }

    // ── fireworks / petals ─────────────────────────────────────────────────────────────────────
    void TickFireworks(float dt, bool calm)
    {
        if (!calm && (_fwT -= dt) <= 0f)
        {
            _fwT = Random.Range(1.9f, 3.0f);
            var b = _bursts[_fwN++ % _bursts.Count];
            // keep bursts in the free sky: centre-right, above the street, away from the moon and the top bar
            float top = Mathf.Min(_h - 260f, GY + 740f), bot = GY + 470f;
            b.x = _w * Random.Range(.38f, .64f); b.y = Random.Range(bot, Mathf.Max(bot + 10f, top)); b.t0 = _t;
            var cols = new[] { C(255, 210, 58), C(255, 210, 58), C(255, 236, 150), C(255, 140, 180) };
            b.c = cols[Random.Range(0, cols.Length)];
        }
        foreach (var b in _bursts)
        {
            float e = _t - b.t0;
            bool rocket = !calm && e >= 0f && e < .35f;
            if (b.rocket.gameObject.activeSelf != rocket) b.rocket.gameObject.SetActive(rocket);
            if (rocket) { b.rocket.anchoredPosition = new Vector2(b.x, b.y - 260f * (1f - e / .35f) - 46f); b.rocket.GetComponent<Image>().color = new Color(1f, .95f, .75f, .9f); }
            float be = e - .35f;
            bool on = !calm && be >= 0f && be < 1.4f;
            float q = be / 1.4f, R = 230f * (1f - Mathf.Pow(1f - Mathf.Min(1f, be / .5f), 3f));
            float a = on ? Mathf.Clamp01(1.25f * Mathf.Pow(1f - q, 1.2f)) : 0f;
            bool fl = on && be < .25f;
            if (b.flash.gameObject.activeSelf != fl) b.flash.gameObject.SetActive(fl);
            if (fl) { b.flash.rectTransform.anchoredPosition = new Vector2(b.x, b.y); b.flash.color = new Color(1f, .95f, .8f, .55f * (1f - be / .25f)); }
            foreach (var s in b.s)
            {
                if (s.rt.gameObject.activeSelf != on) s.rt.gameObject.SetActive(on);
                if (!on) continue;
                float r = R * s.sp;
                float px = b.x + Mathf.Cos(s.ang) * r, py = b.y + Mathf.Sin(s.ang) * r - 90f * q * q;
                // snap to a 2 px grid → pixel-art look
                s.rt.anchoredPosition = new Vector2(Mathf.Round(px * .5f) * 2f, Mathf.Round(py * .5f) * 2f);
                s.rt.localEulerAngles = new Vector3(0, 0, s.ang * Mathf.Rad2Deg);
                s.rt.sizeDelta = new Vector2(Mathf.Round((12f + 30f * (1f - q)) * s.sp * .5f) * 2f, 6f);
                s.img.color = new Color(b.c.r, b.c.g, b.c.b, a);
                s.head.color = new Color(1f, 1f, .94f, a);
            }
        }
    }

    void TickPetals(float dt, bool calm)
    {
        int lvl = GameSettings.Instance != null ? GameSettings.Instance.petals : 1;
        int n = calm ? 0 : (lvl <= 0 ? 0 : lvl == 1 ? 9 : _petals.Count);
        for (int i = 0; i < _petals.Count; i++)
        {
            var p = _petals[i];
            bool on = i < n;
            if (p.img.gameObject.activeSelf != on) p.img.gameObject.SetActive(on);
            if (!on) continue;
            p.x += p.vx * dt; p.y += p.vy * dt; p.rot += p.spin * dt;
            if (p.x < -40f || p.y < GY - 40f) { p.x = _w + Random.Range(20f, 400f); p.y = Random.Range(GY + 200f, _h + 40f); }
            p.rt.anchoredPosition = new Vector2(p.x + Mathf.Sin(_t * 1.7f + p.ph) * 18f, p.y);
            p.rt.localEulerAngles = new Vector3(0, 0, p.rot);
        }
    }
}
