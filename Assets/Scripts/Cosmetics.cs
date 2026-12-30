using UnityEngine;
using UnityEngine.UI;

/// U36 + U37: the cosmetics the shop sells besides outfit colours — dash trails (afterimages behind YOUR dash) and ghost
/// halos (the ring over your head as a ghost: after a finish / elimination). Frames for coins live in Customize.FRAMES
/// (ids "moon" / "wave", owned flag frame_own_<id>). Local only: cos_own_<cat>_<id>, cos_trail, cos_halo.
/// Item code used by the shop: cat * 100 + index (0 outfits, 1 trails, 2 halos, 3 frames).
public static class Cosmetics
{
    public class Def { public string id, en, ru, descEn, descRu; public int price; public Color a, b; public int style; }
    static Color H(int h, float al = 1f) => LobbyV2.Hex(h, al);

    // style: 0 afterimages · 1 + petals · 2 + embers · 3 long silk · 4 ink drops
    public static readonly Def[] TRAILS =
    {
        new Def { id = "none",   en = "Classic",        ru = "Классика",          price = 0,   a = H(0x9fdcff), b = H(0x9fdcff), style = -1, descEn = "Just the dash flash", descRu = "Только вспышка рывка" },
        new Def { id = "sakura", en = "Sakura drift",   ru = "Сакура",            price = 200, a = H(0xff8fb8), b = H(0xffd6e6), style = 1,  descEn = "Pink afterimages and falling petals", descRu = "Розовые силуэты и лепестки" },
        new Def { id = "jade",   en = "Jade wind",      ru = "Нефритовый ветер",  price = 250, a = H(0x3fd39a), b = H(0xa8f5d4), style = 0,  descEn = "Green afterimages", descRu = "Зелёные силуэты" },
        new Def { id = "ember",  en = "Lantern embers", ru = "Угли фонаря",       price = 400, a = H(0xff8a2a), b = H(0xffd23a), style = 2,  descEn = "Orange afterimages and sparks", descRu = "Оранжевые силуэты и искры" },
        new Def { id = "moon",   en = "Moon silk",      ru = "Лунный шёлк",       price = 600, a = H(0xc4dcff), b = H(0xffffff), style = 3,  descEn = "Long silver ribbon of afterimages", descRu = "Длинная серебряная лента" },
        new Def { id = "ink",    en = "Ink brush",      ru = "Тушь",              price = 900, a = H(0x1c2030), b = H(0x5a6480), style = 4,  descEn = "Black brush strokes and ink drops", descRu = "Мазки туши и капли" },
    };
    // style: 0 petals · 1 glowing dots
    public static readonly Def[] HALOS =
    {
        new Def { id = "sakura",  en = "Sakura halo",  ru = "Нимб сакуры",  price = 0,   a = H(0xff9ec6), style = 0, descEn = "Pink petals over your ghost", descRu = "Розовые лепестки над призраком" },
        new Def { id = "gold",    en = "Golden halo",  ru = "Золотой нимб", price = 300, a = H(0xffd23a), style = 0, descEn = "Gold petals", descRu = "Золотые лепестки" },
        new Def { id = "frost",   en = "Frost halo",   ru = "Иней",         price = 300, a = H(0x9fe6ff), style = 0, descEn = "Ice-blue petals", descRu = "Ледяные лепестки" },
        new Def { id = "firefly", en = "Fireflies",    ru = "Светлячки",    price = 500, a = H(0xd8ff6a), style = 1, descEn = "Glowing fireflies circle your head", descRu = "Светлячки кружат над головой" },
        new Def { id = "lantern", en = "Lantern ring", ru = "Фонарики",     price = 700, a = H(0xff7a3a), style = 1, descEn = "Tiny warm lanterns", descRu = "Крошечные тёплые фонарики" },
    };
    public static readonly string[] SHOP_FRAMES = { "moon", "wave" };
    public static readonly int[] SHOP_FRAME_PRICES = { 500, 800 };

    static bool? _Demo_u; static bool Demo => _Demo_u ??= (Application.absoluteURL ?? "").Contains("czdemo=1");   // lazy: a static initializer reading absoluteURL throws inside the editor serializer (broke level0 on iOS)
    public static Def[] Of(int cat) => cat == 1 ? TRAILS : HALOS;
    static string Key(int cat) => cat == 1 ? "trail" : "halo";
    public static string Name(Def d) => LobbyV2.Ru ? d.ru : d.en;
    public static string Desc(Def d) => LobbyV2.Ru ? d.descRu : d.descEn;

    public static bool Owned(int cat, int i) { var a = Of(cat); return i <= 0 || a[i].price <= 0 || PlayerPrefs.GetInt("cos_own_" + Key(cat) + "_" + a[i].id, 0) == 1; }
    public static int Selected(int cat)
    {
        var a = Of(cat); string id = PlayerPrefs.GetString("cos_" + Key(cat), a[0].id);
        for (int i = 0; i < a.Length; i++) if (a[i].id == id && Owned(cat, i)) return i;
        return 0;
    }
    public static void Select(int cat, int i) { PlayerPrefs.SetString("cos_" + Key(cat), Of(cat)[i].id); PlayerPrefs.Save(); }
    public static bool Buy(int cat, int i)
    {
        if (Owned(cat, i)) return true;
        if (!CoinHud.TrySpend(Of(cat)[i].price)) return false;
        PlayerPrefs.SetInt("cos_own_" + Key(cat) + "_" + Of(cat)[i].id, 1); PlayerPrefs.Save(); return true;
    }
    /// ?trail=<id> / ?halo=<id> review aid: wear any item this session (nothing saved)
    static Def UrlPick(Def[] a, string key)
    {
        var u = Application.absoluteURL ?? ""; int k = u.IndexOf(key + "="); if (k < 0) return null;
        var id = u.Substring(k + key.Length + 1).Split('&')[0];
        foreach (var d in a) if (d.id == id) return d; return null;
    }
    static Def _urlTrail, _urlHalo; static bool _urlRead;
    static void ReadUrl() { if (_urlRead) return; _urlRead = true; _urlTrail = UrlPick(TRAILS, "trail"); _urlHalo = UrlPick(HALOS, "halo"); }
    public static Def Trail { get { ReadUrl(); return _urlTrail ?? TRAILS[Selected(1)]; } }
    public static Def Halo { get { ReadUrl(); return _urlHalo ?? HALOS[Selected(2)]; } }

    // shop frames
    public static int FramePrice(string id) { for (int i = 0; i < SHOP_FRAMES.Length; i++) if (SHOP_FRAMES[i] == id) return SHOP_FRAME_PRICES[i]; return -1; }
    public static bool FrameOwned(string id) => Demo || PlayerPrefs.GetInt("frame_own_" + id, 0) == 1;
    public static bool BuyFrame(string id)
    {
        int p = FramePrice(id); if (p < 0) return false; if (FrameOwned(id)) return true;
        if (!CoinHud.TrySpend(p)) return false;
        PlayerPrefs.SetInt("frame_own_" + id, 1); PlayerPrefs.Save(); return true;
    }

    static Sprite _dot;
    /// soft round glow dot (fireflies, embers)
    public static Sprite Dot()
    {
        if (_dot != null) return _dot;
        const int N = 32; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float d = new Vector2(x + 0.5f - N / 2f, y + 0.5f - N / 2f).magnitude / (N / 2f);
                float a = Mathf.Clamp01(1f - d); a = a * a * (0.6f + 0.4f * (d < 0.35f ? 1f : 0f)) + (d < 0.32f ? 0.5f : 0f);
                px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
            }
        t.SetPixels32(px); t.Apply(false, true);
        _dot = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f); return _dot;
    }
}

/// U36: afterimages behind the HUMAN's dash in the chosen trail. Pooled, no per-frame allocations.
public class DashTrail : MonoBehaviour
{
    const int POOL = 14, PARTS = 16;
    SpriteRenderer[] _img; float[] _life; float[] _a0;
    SpriteRenderer[] _pr; Vector2[] _pv; float[] _pl; float[] _ps;
    PlayerController _pc; CharacterRunner _cr; float _timer, _hold; int _next, _nextP;
    static Sprite _petal;

    public static void Fire(GameObject who)
    {
        var d = Cosmetics.Trail; if (d.style < 0) return;
        if (GameSettings.Instance != null && !GameSettings.Instance.playerTrails) return;
        if (!who.TryGetComponent<DashTrail>(out var t)) t = who.AddComponent<DashTrail>();
        t._hold = 0.12f; t.enabled = true;
    }

    void Init()
    {
        _pc = GetComponent<PlayerController>(); _cr = GetComponent<CharacterRunner>();
        if (_petal == null) _petal = SakuraPetals.MakePetal();
        _img = new SpriteRenderer[POOL]; _life = new float[POOL]; _a0 = new float[POOL];
        for (int i = 0; i < POOL; i++)
        {
            var g = new GameObject("DashTrail"); g.hideFlags = HideFlags.HideInHierarchy; g.SetActive(false);
            _img[i] = g.AddComponent<SpriteRenderer>();
        }
        _pr = new SpriteRenderer[PARTS]; _pv = new Vector2[PARTS]; _pl = new float[PARTS]; _ps = new float[PARTS];
        for (int i = 0; i < PARTS; i++)
        {
            var g = new GameObject("DashBit"); g.hideFlags = HideFlags.HideInHierarchy; g.SetActive(false);
            _pr[i] = g.AddComponent<SpriteRenderer>();
        }
    }

    void OnDestroy()
    {
        if (_img != null) foreach (var s in _img) if (s != null) Destroy(s.gameObject);
        if (_pr != null) foreach (var s in _pr) if (s != null) Destroy(s.gameObject);
    }

    void LateUpdate()
    {
        if (_img == null) Init();
        var d = Cosmetics.Trail; float dt = Time.deltaTime;
        bool dashing = _pc != null && _pc.IsDashing;
        if (dashing) _hold = 0.12f; else _hold -= dt;
        var body = _cr != null ? _cr.BodyRenderer : null;
        if (_hold > 0f && body != null && body.sprite != null && d.style >= 0)
        {
            _timer -= dt;
            if (_timer <= 0f)
            {
                _timer = d.style == 3 ? 0.022f : 0.035f;
                Spawn(body, d);
            }
        }
        float fade = d.style == 3 ? 0.42f : 0.26f;
        bool any = _hold > 0f;
        for (int i = 0; i < POOL; i++)
        {
            if (_life[i] <= 0f) continue;
            any = true;
            _life[i] -= dt;
            if (_life[i] <= 0f) { _img[i].gameObject.SetActive(false); continue; }
            var c = _img[i].color; c.a = _a0[i] * (_life[i] / fade); _img[i].color = c;
        }
        for (int i = 0; i < PARTS; i++)
        {
            if (_pl[i] <= 0f) continue;
            any = true;
            _pl[i] -= dt;
            var tr = _pr[i].transform;
            if (_pl[i] <= 0f) { tr.gameObject.SetActive(false); continue; }
            _pv[i] *= 1f - 2.5f * dt; _pv[i].y -= (d.style == 2 ? -0.6f : 1.8f) * dt;
            tr.position += (Vector3)(_pv[i] * dt);
            tr.Rotate(0f, 0f, _ps[i] * dt);
            var c = _pr[i].color; c.a = Mathf.Clamp01(_pl[i] / 0.5f); _pr[i].color = c;
        }
        if (!any) enabled = false;
    }

    void Spawn(SpriteRenderer body, Cosmetics.Def d)
    {
        float fade = d.style == 3 ? 0.42f : 0.26f;
        int s = _next; _next = (_next + 1) % POOL;
        var im = _img[s]; var t = im.transform;
        t.position = body.transform.position; t.rotation = body.transform.rotation; t.localScale = body.transform.lossyScale;
        im.sprite = body.sprite; im.flipX = body.flipX; im.flipY = body.flipY;   // copies the in-game facing exactly
        im.sortingLayerID = body.sortingLayerID; im.sortingOrder = body.sortingOrder - 1;
        float a = d.style == 4 ? 0.62f : d.style == 3 ? 0.42f : 0.5f;
        Color c = (_next & 1) == 0 ? d.a : Color.Lerp(d.a, d.b, 0.5f);
        im.color = new Color(c.r, c.g, c.b, a); _a0[s] = a; _life[s] = fade;
        im.gameObject.SetActive(true);
        // bits: petals / embers / ink drops, one every other ghost
        if (d.style == 1 || d.style == 2 || d.style == 4)
        {
            int p = _nextP; _nextP = (_nextP + 1) % PARTS;
            var pr = _pr[p]; var pt = pr.transform;
            pr.sprite = d.style == 1 ? _petal : Cosmetics.Dot();
            pr.sortingLayerID = body.sortingLayerID; pr.sortingOrder = body.sortingOrder + 1;
            var b = body.bounds;
            pt.position = new Vector3(b.center.x + Random.Range(-0.25f, 0.25f), b.min.y + b.size.y * Random.Range(0.2f, 0.8f), 0f);
            pt.localScale = Vector3.one * (d.style == 1 ? Random.Range(0.18f, 0.28f) : d.style == 2 ? Random.Range(0.10f, 0.18f) : Random.Range(0.14f, 0.22f));
            float back = body.flipX ? 1f : -1f;
            _pv[p] = new Vector2(back * Random.Range(0.6f, 1.8f), Random.Range(-0.4f, 0.9f));
            _ps[p] = Random.Range(-300f, 300f); _pl[p] = d.style == 2 ? 0.45f : 0.6f;
            var pc = d.style == 2 ? Color.Lerp(d.a, d.b, Random.value) : d.style == 4 ? d.a : Color.Lerp(d.a, d.b, Random.value * 0.6f);
            pr.color = new Color(pc.r, pc.g, pc.b, 1f);
            pt.gameObject.SetActive(true);
        }
    }
}

/// U37: looping mini-preview of a dash trail in a shop card / sheet — the hero's own dash pose sweeps across with
/// tinted afterimages (the sprite as drawn, never mirrored). UI only, unscaled time.
public class TrailPreview : MonoBehaviour
{
    public Cosmetics.Def def; public Texture tex;
    RawImage _hero; RawImage[] _ghost; Image[] _bits; Vector2[] _bitV; float[] _bitT;
    RectTransform _rt; const int G = 6, B = 6; const float CYCLE = 1.7f;

    public static TrailPreview Make(RectTransform area, Cosmetics.Def d, Texture tex)
    {
        var go = LobbyV2.Go("TrailPreview", area); var r = (RectTransform)go.transform; LobbyV2.Stretch(r);
        var p = go.AddComponent<TrailPreview>(); p.def = d; p.tex = tex; p._rt = r; p.Build(); return p;
    }

    void Build()
    {
        _ghost = new RawImage[G];
        for (int i = G - 1; i >= 0; i--)
        {
            var g = LobbyV2.Go("g" + i, transform, typeof(RawImage)).GetComponent<RawImage>(); g.texture = tex; g.raycastTarget = false;
            g.rectTransform.anchorMin = g.rectTransform.anchorMax = new Vector2(0.5f, 0f); g.rectTransform.pivot = new Vector2(0.5f, 0f);
            _ghost[i] = g; if (def.style < 0) g.gameObject.SetActive(false);
        }
        _bits = new Image[B]; _bitV = new Vector2[B]; _bitT = new float[B];
        for (int i = 0; i < B; i++)
        {
            var b = LobbyV2.Go("b" + i, transform, typeof(Image)).GetComponent<Image>(); b.raycastTarget = false;
            b.sprite = def.style == 1 ? SakuraPetals.MakePetal() : Cosmetics.Dot(); b.rectTransform.sizeDelta = Vector2.one * (def.style == 1 ? 26 : 18);
            _bits[i] = b; b.gameObject.SetActive(false); _bitT[i] = -1f;
        }
        _hero = LobbyV2.Go("hero", transform, typeof(RawImage)).GetComponent<RawImage>(); _hero.texture = tex; _hero.raycastTarget = false;
        _hero.rectTransform.anchorMin = _hero.rectTransform.anchorMax = new Vector2(0.5f, 0f); _hero.rectTransform.pivot = new Vector2(0.5f, 0f);
    }

    float X(float t, float w)
    {
        float p = Mathf.Repeat(t, CYCLE) / CYCLE;
        float k = Mathf.Clamp01(p / 0.62f); k = 1f - (1f - k) * (1f - k) * (1f - k);
        return Mathf.Lerp(-0.30f, 0.24f, k) * w;
    }

    void Update()
    {
        if (_rt == null || tex == null) return;
        float w = _rt.rect.width, h = _rt.rect.height; if (w <= 0f || h <= 0f) return;
        float ht = h * 0.62f, wd = ht * tex.width / Mathf.Max(1f, tex.height);
        if (wd > w * 0.5f) { wd = w * 0.5f; ht = wd * tex.height / tex.width; }
        float t = Time.unscaledTime, p = Mathf.Repeat(t, CYCLE) / CYCLE;
        float alpha = Mathf.Clamp01(p / 0.06f) * Mathf.Clamp01((1f - p) / 0.12f);
        float y = Mathf.Max(h * 0.1f, (h - ht) * 0.45f);
        _hero.rectTransform.sizeDelta = new Vector2(wd, ht); _hero.rectTransform.anchoredPosition = new Vector2(X(t, w), y);
        _hero.color = new Color(1, 1, 1, alpha);
        bool moving = p < 0.62f;
        float gap = def.style == 3 ? 0.035f : 0.055f;
        for (int i = 0; i < G; i++)
        {
            var g = _ghost[i]; if (!g.gameObject.activeSelf) continue;
            float tt = t - (i + 1) * gap, pp = Mathf.Repeat(tt, CYCLE) / CYCLE;
            bool vis = pp < 0.7f && pp <= p + 0.001f;
            float a = vis ? (def.style == 4 ? 0.7f : 0.55f) * (1f - i / (float)G) * alpha : 0f;
            if (!moving) a *= Mathf.Clamp01(1f - (p - 0.62f) / 0.12f);
            var c = (i & 1) == 0 ? def.a : Color.Lerp(def.a, def.b, 0.5f);
            g.color = new Color(c.r, c.g, c.b, a);
            g.rectTransform.sizeDelta = new Vector2(wd, ht); g.rectTransform.anchoredPosition = new Vector2(X(tt, w), y);
        }
        if (def.style == 1 || def.style == 2 || def.style == 4)
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < B; i++)
            {
                var b = _bits[i]; var br = b.rectTransform;
                float due = 0.08f + i * 0.08f;
                if (_bitT[i] < 0f && moving && p >= due / CYCLE && p < due / CYCLE + 0.05f)
                {
                    _bitT[i] = 0f; b.gameObject.SetActive(true);
                    br.anchorMin = br.anchorMax = new Vector2(0.5f, 0f);
                    br.anchoredPosition = new Vector2(X(t, w) - wd * 0.2f, y + ht * Random.Range(0.25f, 0.8f));
                    _bitV[i] = new Vector2(-Random.Range(40f, 120f), Random.Range(-20f, 60f));
                    var pc = Color.Lerp(def.a, def.b, Random.value * 0.7f); b.color = new Color(pc.r, pc.g, pc.b, 1f);
                }
                if (_bitT[i] < 0f) continue;
                _bitT[i] += dt;
                if (_bitT[i] > 0.7f || p < 0.02f) { _bitT[i] = -1f; b.gameObject.SetActive(false); continue; }
                _bitV[i].y -= (def.style == 2 ? -30f : 120f) * dt;
                br.anchoredPosition += _bitV[i] * dt; br.Rotate(0, 0, 200f * dt);
                var c = b.color; c.a = 1f - _bitT[i] / 0.7f; b.color = c;
            }
        }
    }
}

/// U37: looping mini-preview of a ghost halo: the hero's front idle as a pale ghost, gently floating, with the ring
/// orbiting above the head (front half over the hair). Never mirrored.
public class HaloPreview : MonoBehaviour
{
    public Cosmetics.Def def; public Texture tex; public float headX = 0.5f;
    RawImage _hero, _aura; Image[] _ring; RectTransform _rt; const int N = 7;

    public static HaloPreview Make(RectTransform area, Cosmetics.Def d, Texture tex, float headX)
    {
        var go = LobbyV2.Go("HaloPreview", area); var r = (RectTransform)go.transform; LobbyV2.Stretch(r);
        var p = go.AddComponent<HaloPreview>(); p.def = d; p.tex = tex; p.headX = headX; p._rt = r; p.Build(); return p;
    }

    void Build()
    {
        _ring = new Image[N];
        var back = LobbyV2.Go("back", transform); LobbyV2.Stretch((RectTransform)back.transform);
        _aura = LobbyV2.Go("aura", transform, typeof(RawImage)).GetComponent<RawImage>(); _aura.texture = tex; _aura.raycastTarget = false;
        _hero = LobbyV2.Go("hero", transform, typeof(RawImage)).GetComponent<RawImage>(); _hero.texture = tex; _hero.raycastTarget = false;
        var front = LobbyV2.Go("front", transform); LobbyV2.Stretch((RectTransform)front.transform);
        foreach (var r in new[] { _aura.rectTransform, _hero.rectTransform }) { r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f); r.pivot = new Vector2(0.5f, 0f); }
        var spr = def.style == 1 ? Cosmetics.Dot() : SakuraPetals.MakePetal();
        for (int i = 0; i < N; i++)
        {
            var im = LobbyV2.Go("p" + i, back.transform, typeof(Image)).GetComponent<Image>(); im.sprite = spr; im.raycastTarget = false;
            im.rectTransform.anchorMin = im.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _ring[i] = im;
        }
        _back = back.transform; _front = front.transform;
    }
    Transform _back, _front;

    void Update()
    {
        if (_rt == null || tex == null) return;
        float w = _rt.rect.width, h = _rt.rect.height; if (w <= 0f || h <= 0f) return;
        float t = Time.unscaledTime;
        float ht = h * 0.66f, wd = ht * tex.width / Mathf.Max(1f, tex.height);
        float bob = Mathf.Sin(t * 1.9f) * h * 0.025f, y = h * 0.08f + bob;
        _hero.rectTransform.sizeDelta = new Vector2(wd, ht); _hero.rectTransform.anchoredPosition = new Vector2(0, y);
        _hero.color = new Color(0.82f, 0.9f, 1f, 0.68f);
        _aura.rectTransform.sizeDelta = new Vector2(wd, ht) * 1.08f; _aura.rectTransform.anchoredPosition = new Vector2(0, y - ht * 0.04f);
        _aura.color = new Color(0.62f, 0.9f, 1f, 0.42f + 0.12f * Mathf.Sin(t * 3.1f));
        Vector2 c = new Vector2((headX - 0.5f) * wd, y + ht + h * 0.015f);
        float rx = Mathf.Max(wd * 0.5f, h * 0.11f), ry = rx * 0.32f, sz = h * (def.style == 1 ? 0.095f : 0.11f);
        float spin = t * 90f * Mathf.Deg2Rad;
        for (int i = 0; i < N; i++)
        {
            float ang = spin + i * Mathf.PI * 2f / N, s = Mathf.Sin(ang); bool front = s < 0f;
            var im = _ring[i]; var r = im.rectTransform;
            if (r.parent != (front ? _front : _back)) r.SetParent(front ? _front : _back, false);
            r.anchoredPosition = c + new Vector2(Mathf.Cos(ang) * rx, s * ry);
            float k = front ? 1.05f : 0.85f;
            if (def.style == 1) k *= 0.85f + 0.25f * Mathf.Sin(t * 5f + i * 1.7f);
            r.sizeDelta = new Vector2(sz, sz * (def.style == 1 ? 1f : 0.62f)) * k;
            r.localRotation = def.style == 1 ? Quaternion.identity : Quaternion.Euler(0, 0, ang * Mathf.Rad2Deg + 90f);
            var col = def.a; col.a = front ? 1f : 0.75f; im.color = col;
        }
    }
}
