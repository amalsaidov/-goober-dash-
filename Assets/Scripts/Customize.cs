using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// U9: profile look — avatar portrait (any hero), a square frame (unlocked by level / wins / achievements) and a title.
/// Local only (PlayerPrefs cz_ava / cz_frame / cz_title). Shown in the lobby profile pill, the finish feed (your row),
/// the podium (title under your name), the racer card and Profile › Overview (tap the avatar → style sheet).
/// Frames are drawn in code (square kit border + small sakura / lantern / crown ornaments); portraits are never mirrored.
public static class Customize
{
    public class Item { public string id, en, ru; public string HintEn, HintRu, ShortEn, ShortRu; public System.Func<bool> Open; }

    static int Lv => CoinHud.Level;
    static bool Reached(string r) { foreach (var e in MatchLog.All()) if (e.reached == r || e.won || e.reached == "WIN") return true; return false; }
    static readonly Vector2[] Corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };

    public static readonly Item[] FRAMES =
    {
        new Item { id = "basic",   en = "Classic", ru = "Классика", HintEn = "", HintRu = "", Open = () => true },
        new Item { id = "sakura", ShortEn = "LV 3", ShortRu = "УР 3",  en = "Sakura",  ru = "Сакура",   HintEn = "Reach level 3",  HintRu = "Достигни 3 уровня",  Open = () => Lv >= 3 },
        new Item { id = "jade", ShortEn = "LV 8", ShortRu = "УР 8",    en = "Jade",    ru = "Нефрит",   HintEn = "Reach level 8",  HintRu = "Достигни 8 уровня",  Open = () => Lv >= 8 },
        new Item { id = "gold", ShortEn = "LV 15", ShortRu = "УР 15",    en = "Gold",    ru = "Золото",   HintEn = "Reach level 15", HintRu = "Достигни 15 уровня", Open = () => Lv >= 15 },
        new Item { id = "crown", ShortEn = "1 win", ShortRu = "1 победа",   en = "Crown",   ru = "Корона",   HintEn = "Win a match",    HintRu = "Выиграй матч",       Open = () => GameStats.Wins >= 1 },
        new Item { id = "petal", ShortEn = "50 pts", ShortRu = "50 очков",   en = "Petal",   ru = "Лепесток", HintEn = "Achievements: 50 points",  HintRu = "Достижения: 50 очков",  Open = () => PlayerPrefs.GetInt("frame_own_petal", 0) == 1 },
        new Item { id = "lantern", ShortEn = "500 pts", ShortRu = "500 очков", en = "Lantern", ru = "Фонарь",   HintEn = "Achievements: 500 points", HintRu = "Достижения: 500 очков", Open = () => PlayerPrefs.GetInt("frame_own_lantern", 0) == 1 },
        new Item { id = "moon", ShortEn = "500 coins", ShortRu = "500 монет", en = "Moon", ru = "Луна", HintEn = "Shop: 500 coins", HintRu = "Магазин: 500 монет", Open = () => PlayerPrefs.GetInt("frame_own_moon", 0) == 1 },
        new Item { id = "wave", ShortEn = "800 coins", ShortRu = "800 монет", en = "Wave", ru = "Волна", HintEn = "Shop: 800 coins", HintRu = "Магазин: 800 монет", Open = () => PlayerPrefs.GetInt("frame_own_wave", 0) == 1 },
    };

    public static readonly Item[] TITLES =
    {
        new Item { id = "rookie",   en = "Sakura rookie",        ru = "Сакура-новичок",        Open = () => true },
        new Item { id = "roof",     en = "Rooftop runner",       ru = "Бегун по крышам",       HintEn = "Reach level 5",   HintRu = "Достигни 5 уровня",   Open = () => Lv >= 5 },
        new Item { id = "runner",   en = "Festival regular",     ru = "Завсегдатай фестиваля", HintEn = "Play 10 matches", HintRu = "Сыграй 10 матчей",    Open = () => GameStats.Games >= 10 },
        new Item { id = "finalist", en = "Finalist",             ru = "Финалист",              HintEn = "Reach a final",   HintRu = "Дойди до финала",     Open = () => GameStats.Wins >= 1 || Reached("FINAL") },
        new Item { id = "winner",   en = "Champion of the night", ru = "Чемпион ночи",         HintEn = "Win a match",     HintRu = "Выиграй матч",        Open = () => GameStats.Wins >= 1 },
        new Item { id = "ace",      en = "Sakura ace",           ru = "Сакура-ас",             HintEn = "Achievements: 150 points", HintRu = "Достижения: 150 очков", Open = () => PlayerPrefs.GetInt("title_own_ace", 0) == 1 },
        new Item { id = "legend",   en = "Lantern legend",       ru = "Легенда фонарей",       HintEn = "Win 10 matches",  HintRu = "Выиграй 10 матчей",   Open = () => GameStats.Wins >= 10 },
    };

    /// ?czdemo=1 review aid: everything open (session only, nothing saved)
    static bool? _Demo_u; static bool Demo => _Demo_u ??= (Application.absoluteURL ?? "").Contains("czdemo=1");   // lazy: a static initializer reading absoluteURL throws inside the editor serializer (broke level0 on iOS)
    public static bool IsOpen(Item it) => Demo || it.Open();
    public static string Name(Item it) => LobbyV2.Ru ? it.ru : it.en;
    public static string Hint(Item it) => LobbyV2.Ru ? it.HintRu : it.HintEn;
    public static string Short(Item it) => (LobbyV2.Ru ? it.ShortRu : it.ShortEn) ?? Hint(it);
    static Item Find(Item[] a, string id) { foreach (var i in a) if (i.id == id) return i; return null; }

    // ── selection ────────────────────────────────────────────────────────────────────────────
    /// portrait hero index; -1 (default) = follow the hero you play
    public static int Portrait
    {
        get { int p = PlayerPrefs.GetInt("cz_ava", -1); return p < 0 ? Mathf.Max(0, CharacterRunner.PlayerChoice) : p % CharacterRunner.SETS.Length; }
        set { PlayerPrefs.SetInt("cz_ava", value); PlayerPrefs.Save(); }
    }
    public static bool PortraitFollows => PlayerPrefs.GetInt("cz_ava", -1) < 0;
    public static string FrameId
    {
        get { var f = Find(FRAMES, PlayerPrefs.GetString("cz_frame", "basic")); return f != null && IsOpen(f) ? f.id : "basic"; }
        set { PlayerPrefs.SetString("cz_frame", value); PlayerPrefs.Save(); }
    }
    /// chosen title if still unlocked, else the best one earned (the old automatic line)
    public static string TitleId
    {
        get
        {
            var t = Find(TITLES, PlayerPrefs.GetString("cz_title", ""));
            if (t != null && IsOpen(t)) return t.id;
            int w = GameStats.Wins, g = GameStats.Games;
            return w >= 10 ? "legend" : w >= 1 ? "winner" : g >= 10 ? "runner" : Lv >= 5 ? "roof" : "rookie";
        }
        set { PlayerPrefs.SetString("cz_title", value); PlayerPrefs.Save(); }
    }
    public static string Title => Name(Find(TITLES, TitleId));

    public static Texture2D AvaTex(int hero) => Resources.Load<Texture2D>("UI2/ava_" + CharacterRunner.SETS[Mathf.Abs(hero) % CharacterRunner.SETS.Length]);
    public static Texture2D AvaTex() => AvaTex(Portrait);

    // ── widgets ──────────────────────────────────────────────────────────────────────────────
    /// FRAME texture is S px with the avatar window W px in the middle → a frame image is the avatar rect × S/W.
    public const int S = 216, W = 160;
    public const float Pad = (S - W) / 2f / W;   // per side, as a fraction of the avatar size

    /// avatar (square) + frame over it; returns the avatar rect (size = avatar window)
    public static RectTransform Avatar(Transform parent, float size, int hero, string frame, string name = "CzAva")
    {
        var bg = LobbyV2.Go(name, parent, typeof(Image)); var bim = bg.GetComponent<Image>(); bim.color = LobbyV2.Hex(0x2c2033); bim.raycastTarget = false;
        var r = (RectTransform)bg.transform; r.sizeDelta = new Vector2(size, size);
        var av = LobbyV2.Go("ava", bg.transform, typeof(RawImage)).GetComponent<RawImage>(); av.texture = AvaTex(hero); av.raycastTarget = false;
        LobbyV2.Stretch(av.rectTransform);
        AddFrame(bg.transform, frame);
        return r;
    }
    /// frame image stretched over the given avatar rect (outset by Pad); returns it so callers can swap the texture
    public static RawImage AddFrame(Transform avatar, string frame)
    {
        var f = LobbyV2.Go("frame", avatar, typeof(RawImage)).GetComponent<RawImage>(); f.raycastTarget = false;
        f.rectTransform.anchorMin = new Vector2(-Pad, -Pad); f.rectTransform.anchorMax = new Vector2(1 + Pad, 1 + Pad);
        f.rectTransform.offsetMin = f.rectTransform.offsetMax = Vector2.zero;
        f.texture = FrameTex(frame);
        return f;
    }

    // ── procedural frames ─────────────────────────────────────────────────────────────────────
    static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();
    static readonly Color Gold = LobbyV2.Hex(0xffd23a), Pink = LobbyV2.Hex(0xff6fa3), PinkDk = LobbyV2.Hex(0xd81b60),
        JadeC = LobbyV2.Hex(0x3fd39a), JadeDk = LobbyV2.Hex(0x1d7f5c), Red = LobbyV2.Hex(0xe8452c), Amber = LobbyV2.Hex(0xffb03a), White = LobbyV2.Hex(0xfff3f7);

    public static Texture2D FrameTex(string id)
    {
        if (_tex.TryGetValue(id, out var t) && t != null) return t;
        t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "frame_" + id };
        var px = new Color[S * S];
        const int SS = 3;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                Color acc = Color.clear;
                for (int j = 0; j < SS; j++)
                    for (int i = 0; i < SS; i++)
                    {
                        float fx = x + (i + 0.5f) / SS - S * 0.5f, fy = y + (j + 0.5f) / SS - S * 0.5f;
                        acc += Shade(id, fx, fy);
                    }
                acc /= SS * SS;
                px[y * S + x] = acc.a > 0.001f ? new Color(acc.r / acc.a, acc.g / acc.a, acc.b / acc.a, acc.a) : Color.clear;
            }
        t.SetPixels(px); t.Apply(false, true);
        _tex[id] = t; return t;
    }

    // signed distance to an axis-aligned box of half size h (centre 0)
    static float Box(float x, float y, float h) { float dx = Mathf.Abs(x) - h, dy = Mathf.Abs(y) - h; return Mathf.Min(Mathf.Max(dx, dy), 0f) + new Vector2(Mathf.Max(dx, 0), Mathf.Max(dy, 0)).magnitude; }
    static float Circle(float x, float y, float cx, float cy, float r) => new Vector2(x - cx, y - cy).magnitude - r;
    static float Ellipse(float x, float y, float cx, float cy, float ang, float a, float b)
    {
        float c = Mathf.Cos(ang), s = Mathf.Sin(ang), dx = x - cx, dy = y - cy;
        float u = dx * c + dy * s, v = -dx * s + dy * c;
        return (Mathf.Sqrt(u * u / (a * a) + v * v / (b * b)) - 1f) * Mathf.Min(a, b);
    }
    // premultiplied "over"
    static Color Over(Color dst, Color c, bool inside) { if (!inside) return dst; return new Color(c.r, c.g, c.b, 1f) * c.a + dst * (1f - c.a); }
    static Color P(Color c) => new Color(c.r, c.g, c.b, 1f);

    /// premultiplied sample at (x, y) from the centre, in texture px. Avatar window = |x|,|y| ≤ W/2.
    static Color Shade(string id, float x, float y)
    {
        const float E = W * 0.5f;           // window edge
        float d = Box(x, y, E);            // >0 outside the window
        Color o = Color.clear;
        void Band(float a0, float a1, Color c) { if (d >= a0 && d <= a1) o = Over(o, P(c), true); }
        void Dot(float cx, float cy, float r, Color c) { if (Circle(x, y, cx, cy, r) <= 0f) o = Over(o, P(c), true); }
        void Flower(float cx, float cy, float r, Color petal, Color core)
        {
            if (Circle(x, y, cx, cy, r * 1.12f) <= 0f) o = Over(o, P(LobbyV2.Hex(0x2a1420)), true);   // dark rim for contrast
            for (int k = 0; k < 5; k++)
            {
                float a = k * Mathf.PI * 2f / 5f + Mathf.PI / 2f;
                if (Ellipse(x, y, cx + Mathf.Cos(a) * r * 0.5f, cy + Mathf.Sin(a) * r * 0.5f, a, r * 0.55f, r * 0.36f) <= 0f) o = Over(o, P(petal), true);
            }
            Dot(cx, cy, r * 0.2f, core);
        }
        switch (id)
        {
            case "sakura":
                Band(-1f, 9f, PinkDk); Band(1f, 7f, Pink);
                Flower(-E + 4, E - 4, 24f, Pink, Gold); Flower(E - 4, -E + 4, 24f, Pink, Gold);
                Flower(-E + 34, E + 6, 11f, Pink, Gold);
                break;
            case "jade":
                Band(-1f, 12f, JadeDk); Band(1f, 5f, JadeC); Band(7.5f, 11f, JadeC);
                foreach (var s in Corners)
                {
                    float bx = x - s.x * (E + 6), byy = y - s.y * (E + 6);
                    if (Box(bx, byy, 12f) <= 0f) o = Over(o, P(JadeDk), true);
                    if (Box(bx, byy, 9.5f) <= 0f && Box(bx, byy, 4.5f) > 0f) o = Over(o, P(JadeC), true);
                }
                break;
            case "gold":
                Band(-1f, 13f, LobbyV2.Hex(0x8a5a10)); Band(1f, 6f, Gold); Band(8f, 12f, Gold);
                foreach (var s in Corners)
                {
                    float cx = s.x * (E + 6), cy = s.y * (E + 6), ax = Mathf.Abs(x - cx), ay = Mathf.Abs(y - cy);
                    if (ax + ay <= 19f) o = Over(o, P(LobbyV2.Hex(0x8a5a10)), true);
                    if (ax + ay <= 15f) o = Over(o, P(Gold), true);
                    if (ax + ay <= 7f) o = Over(o, P(LobbyV2.Hex(0xfff0b0)), true);
                }
                break;
            case "crown":
                Band(-1f, 10f, LobbyV2.Hex(0x8a5a10)); Band(1f, 7f, Gold);
                {   // crown sitting on the top edge, centred
                    float by = E - 2f;   // base line (y up)
                    float cw = 40f, sp = 27f;
                    bool rim = Mathf.Abs(x) < cw + 4f && y > by - 5f && y < by + 17f;
                    bool body = Mathf.Abs(x) < cw && y > by - 1f && y < by + 13f;
                    bool outl = false, spikes = false;
                    for (int k = -1; k <= 1; k++)
                    {
                        float cx = k * sp, dx = Mathf.Abs(x - cx);
                        if (y >= by + 8f && y <= by + 38f - dx * 1.5f && dx < 15f) outl = true;
                        if (y >= by + 10f && y <= by + 34f - dx * 1.5f && dx < 12f) spikes = true;
                    }
                    if (outl || rim) o = Over(o, P(LobbyV2.Hex(0x5a3a08)), true);
                    if (body || spikes) o = Over(o, P(Gold), true);
                    for (int k = -1; k <= 1; k++) { Dot(k * sp, by + 36f, 6f, LobbyV2.Hex(0x5a3a08)); Dot(k * sp, by + 36f, 4.5f, Red); }
                    Dot(0f, by + 6f, 3.5f, Red);
                }
                break;
            case "petal":
                Band(-1f, 8f, LobbyV2.Hex(0x7a3354)); Band(1f, 6f, White);
                Flower(-E + 6, E - 6, 30f, White, Pink); Flower(E - 22, E + 8, 14f, Pink, Gold); Flower(-E - 6, E - 44, 12f, Pink, Gold);
                Flower(E - 2, -E + 2, 16f, White, Pink);
                break;
            case "lantern":
                Band(-1f, 10f, LobbyV2.Hex(0x5a1408)); Band(1f, 7f, Red);
                for (int q = 2; q < 4; q++)
                {   // two paper lanterns hanging at the top corners, with a soft glow
                    var s = Corners[q];
                    float cx = s.x * (E + 2), cy = E - 2;
                    float g = Circle(x, y, cx, cy, 2f);
                    if (g < 30f) o = Over(o, new Color(1f, 0.69f, 0.23f, 1f) * (0.4f * (1f - g / 30f)), true);
                    if (Ellipse(x, y, cx, cy, 0f, 17f, 21f) <= 0f) o = Over(o, P(LobbyV2.Hex(0x5a1408)), true);
                    if (Ellipse(x, y, cx, cy, 0f, 14.5f, 18.5f) <= 0f) o = Over(o, P(Red), true);
                    if (Ellipse(x, y, cx, cy, 0f, 7f, 15.5f) <= 0f) o = Over(o, P(Amber), true);
                    if (Mathf.Abs(x - cx) < 9f && Mathf.Abs(y - (cy + 19f)) < 3.5f) o = Over(o, P(LobbyV2.Hex(0x2a0a04)), true);
                    if (Mathf.Abs(x - cx) < 9f && Mathf.Abs(y - (cy - 19f)) < 3.5f) o = Over(o, P(LobbyV2.Hex(0x2a0a04)), true);
                }
                break;
            case "moon":   // silver band, crescent moon top-right, small stars
                Band(-1f, 9f, LobbyV2.Hex(0x2b3550)); Band(1f, 6f, LobbyV2.Hex(0xc9d6ee));
                {
                    float mx = E - 2f, my = E - 2f;
                    if (Circle(x, y, mx, my, 29f) <= 0f) o = Over(o, P(LobbyV2.Hex(0x1b2238)), true);
                    if (Circle(x, y, mx, my, 25f) <= 0f && Circle(x, y, mx + 11f, my + 8f, 21f) > 0f) o = Over(o, P(LobbyV2.Hex(0xfff3c4)), true);
                    Dot(-E + 18f, E + 4f, 4.5f, LobbyV2.Hex(0xfff3c4)); Dot(-E - 2f, -E + 30f, 3.5f, LobbyV2.Hex(0xc9d6ee));
                    Dot(E + 3f, -E + 16f, 4f, LobbyV2.Hex(0xfff3c4)); Dot(-E + 46f, -E - 3f, 3f, LobbyV2.Hex(0xc9d6ee));
                }
                break;
            case "wave":   // indigo band with a row of seigaiha-style arcs along the bottom edge + white foam dots
                Band(-1f, 12f, LobbyV2.Hex(0x10224a)); Band(1f, 9f, LobbyV2.Hex(0x2f6fd0));
                if (d > 1f && d < 9f)
                {
                    float u = (Mathf.Abs(y) > Mathf.Abs(x) ? x : y) + 300f;
                    float ph = Mathf.Repeat(u, 16f) - 8f;
                    float r = Mathf.Sqrt(ph * ph + (d - 1f) * (d - 1f));
                    if (Mathf.Abs(r - 6.5f) < 1.1f) o = Over(o, P(LobbyV2.Hex(0xbfe0ff)), true);
                }
                foreach (var s in Corners)
                {
                    float cx = s.x * (E + 5f), cy = s.y * (E + 5f);
                    if (Circle(x, y, cx, cy, 15f) <= 0f) o = Over(o, P(LobbyV2.Hex(0x10224a)), true);
                    if (Circle(x, y, cx, cy, 12f) <= 0f) o = Over(o, P(LobbyV2.Hex(0x2f6fd0)), true);
                    if (Mathf.Abs(Circle(x, y, cx, cy, 7f)) < 1.6f) o = Over(o, P(LobbyV2.Hex(0xffffff)), true);
                    Dot(cx, cy, 2.5f, LobbyV2.Hex(0xffffff));
                }
                break;
            default:   // basic — the mockup's yellow square border
                Band(-1f, 5f, Gold);
                break;
        }
        return o;
    }
}
