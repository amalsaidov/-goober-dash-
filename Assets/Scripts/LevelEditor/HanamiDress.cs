using System.Collections.Generic;
using UnityEngine;

/// KRIS 09:27 — Hanami Shrine dressed like concept 1 (zone theme "hanami" → family "vermilion"):
/// lacquered red beam caps with a gold edge instead of grass, red railings along open walkways,
/// thick rock reads as a red frame around cream shoji panels (instead of dark stone depth).
/// Visual only: no colliders, the bots' NavGraph never sees any of it.
public static class HanamiDress
{
    public static bool Active;   // set by ZoneDressing.Dress when a zone uses the vermilion family

    static Color32 C(int r, int g, int b, int a = 255) => new Color32((byte)r, (byte)g, (byte)b, (byte)a);

    static Texture2D Tex(int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var clear = new Color32[w * h];
        t.SetPixels32(clear);
        return t;
    }

    public static void AddSprites(Dictionary<string, Sprite> spr, float ppu)
    {
        // beam caps: 16 x 5 px (1 u wide), 1 px gold lip above the surface, 4 px lacquer below
        Color32 gold = C(247, 196, 84), hi = C(236, 82, 58), red = C(210, 52, 42), red2 = C(194, 46, 40), dark = C(118, 24, 28);
        for (int v = 0; v < 3; v++)
        {
            var t = Tex(16, 5);
            for (int x = 0; x < 16; x++)
            {
                t.SetPixel(x, 4, gold); t.SetPixel(x, 3, hi); t.SetPixel(x, 2, red); t.SetPixel(x, 1, red2); t.SetPixel(x, 0, dark);
            }
            if (v == 1) { t.SetPixel(7, 2, gold); t.SetPixel(8, 2, C(214, 160, 60)); t.SetPixel(7, 1, C(196, 140, 50)); t.SetPixel(8, 1, C(160, 104, 36)); }
            if (v == 2) { t.SetPixel(0, 3, red2); t.SetPixel(0, 2, dark); t.SetPixel(0, 1, dark); }
            t.Apply();
            spr["cap_vermilion_" + v] = Sprite.Create(t, new Rect(0, 0, 16, 5), new Vector2(0.5f, 4f / 5f), ppu, 0, SpriteMeshType.FullRect);
        }
        // railing tile: 24 x 20 px (1.5 x 1.25 u): post on the left with a gold cap, top rail + mid rail
        {
            var t = Tex(24, 20);
            for (int y = 0; y < 18; y++) { t.SetPixel(0, y, hi); t.SetPixel(1, y, red); t.SetPixel(2, y, dark); }
            for (int x = 0; x < 3; x++) { t.SetPixel(x, 18, gold); t.SetPixel(x, 19, C(255, 222, 130)); }
            for (int x = 3; x < 24; x++)
            {
                t.SetPixel(x, 16, hi); t.SetPixel(x, 15, red); t.SetPixel(x, 14, dark);
                t.SetPixel(x, 8, red); t.SetPixel(x, 7, dark);
            }
            t.Apply();
            spr["rail_vermilion"] = Sprite.Create(t, new Rect(0, 0, 24, 20), new Vector2(0f, 0f), ppu, 0, SpriteMeshType.FullRect);
        }
    }

    static Sprite _rail;
    public static void Railing(Transform parent, float x0, float x1, float y)
    {
        if (!ZoneDressingSprites.TryGet("rail_vermilion", out _rail) || _rail == null) return;
        float post = 3f / 16f, len = x1 - x0;
        int n = Mathf.FloorToInt((len - post) / 1.5f); if (n < 1) return;
        float w = n * 1.5f + post;
        float sx = x0 + (len - w) * 0.5f;
        var go = new GameObject("rail");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(sx, y - 0.02f, 0.06f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _rail; sr.drawMode = SpriteDrawMode.Tiled; sr.tileMode = SpriteTileMode.Continuous;
        sr.size = new Vector2(w, 1.25f);
        sr.sortingOrder = -3; sr.color = new Color(0.86f, 0.84f, 0.84f, 1f);
    }

    /// Rock fill for the vermilion family: dark maroon rim on sides/undersides, red lacquer band
    /// (the floor texture shows through), a gold + shadow frame line, cream shoji panels inside.
    public static void Shade(Color32[] px, int[] dist, bool[] solid, int W, int H, int gx0, int gy0, int ppu)
    {
        Color32 rim = C(84, 14, 22, 230), rim2 = C(84, 14, 22, 105), frameG = C(226, 172, 72), frameD = C(112, 24, 28),
                cream = C(251, 234, 214), cream2 = C(241, 214, 196), lat = C(222, 176, 152);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                if (!solid[i]) { px[i] = new Color32(0, 0, 0, 0); continue; }
                int d = dist[i];
                bool airAbove = y + 1 < H && !solid[i + W];
                bool airAbove2 = y + 2 < H && !solid[i + 2 * W];
                if (d <= 1 && !airAbove && !airAbove2) { px[i] = rim; continue; }
                if (d == 2 && !airAbove2 && (y + 3 >= H || solid[i + 3 * W])) { px[i] = rim2; continue; }
                if (d < 6) { px[i] = new Color32(0, 0, 0, 0); continue; }
                if (d == 6) { px[i] = frameG; continue; }
                if (d == 7) { px[i] = frameD; continue; }
                int wx = x + gx0 * ppu, wy = y + gy0 * ppu;
                bool line = (wx & 7) == 0 || (wy & 15) == 0;
                px[i] = line ? lat : (d > 30 && ((wx + wy) & 1) == 0 ? cream2 : cream);
            }
    }
}

/// Small accessor so HanamiDress can read sprites ZoneDressing loaded (keeps ZoneDressing's dictionary private).
public static class ZoneDressingSprites
{
    public static Dictionary<string, Sprite> Map;
    public static bool TryGet(string n, out Sprite s) { s = null; return Map != null && Map.TryGetValue(n, out s); }
}
