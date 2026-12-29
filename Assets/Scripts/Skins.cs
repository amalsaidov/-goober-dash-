using System.Collections.Generic;
using UnityEngine;

/// Outfit colour skins, bought with coins. A skin recolours the hero's clothes (saturated, non-skin pixels)
/// at runtime, so it works on every hero and every pose without extra art. Buy once → usable on all heroes.
public static class Skins
{
    public static readonly string[] NAMES  = { "ORIGINAL", "SAKURA", "FROST", "GOLD", "NEON", "SHADOW" };
    public static readonly int[]    PRICES = { 0, 150, 150, 400, 700, 1000 };
    /// KRIS 12-28 11:0x: rarity tier per outfit (1 COMMON … 5 EXCLUSIVE; cosmetic only, follows the price)
    public static readonly int[]    RARITY = { 1, 2, 2, 3, 4, 5 };
    /// KRIS 12-28 10:3x: the weapon set an outfit brings (weapon_skins.json id; "" = the hero's own set)
    public static readonly string[] WEAPON_SET = { "", "", "", "", "", "" };
    public static readonly Color[]  SWATCH =
    {
        new Color(0.85f, 0.25f, 0.30f), new Color(1f, 0.55f, 0.80f), new Color(0.45f, 0.85f, 1f),
        new Color(1f, 0.80f, 0.25f),    new Color(0.35f, 1f, 0.55f), new Color(0.22f, 0.20f, 0.28f),
    };

    public static int Selected
    {
        get { if (Session >= 0) return Session; int s = PlayerPrefs.GetInt("skin_sel", 0); return Owned(s) ? s : 0; }
        set { PlayerPrefs.SetInt("skin_sel", value); PlayerPrefs.Save(); Changed?.Invoke(); }
    }
    public static System.Action Changed;
    /// KRIS 12-29 16:5x-b: outfit for this visit only (showcase / review link &skin=<name or index>), never saved; -1 = the saved pick
    public static int Session = -1;
    public static void SessionFromUrl(string v)
    {
        if (string.IsNullOrEmpty(v)) return;
        if (int.TryParse(v, out int k)) { Session = Mathf.Clamp(k, 0, NAMES.Length - 1); return; }
        for (int i = 0; i < NAMES.Length; i++) if (string.Equals(NAMES[i], v, System.StringComparison.OrdinalIgnoreCase)) Session = i;
    }
    public static bool Owned(int k) => k <= 0 || PlayerPrefs.GetInt("skin_own_" + k, 0) == 1;

    /// Try to buy skin k; true on success (coins are taken from the profile).
    public static bool Buy(int k)
    {
        if (Owned(k)) return true;
        if (!CoinHud.TrySpend(PRICES[k])) return false;
        PlayerPrefs.SetInt("skin_own_" + k, 1); PlayerPrefs.Save();
        return true;
    }

    static readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>();

    // SIZE1: animation frames that were pixel-identical to another frame of the same hero were deleted (smaller build);
    // Resources/Characters/frame_alias.txt maps "deleted=kept" (e.g. athlete_idle_04=athlete_idle_00).
    static Dictionary<string, string> _alias;
    static Dictionary<string, string> Alias
    {
        get
        {
            if (_alias != null) return _alias;
            _alias = new Dictionary<string, string>();
            var ta = Resources.Load<TextAsset>("Characters/frame_alias");
            if (ta != null)
                foreach (var line in ta.text.Split('\n'))
                {
                    var l = line.Trim(); int eq = l.IndexOf('=');
                    if (l.Length == 0 || l[0] == '#' || eq <= 0) continue;
                    _alias[l.Substring(0, eq)] = l.Substring(eq + 1);
                }
            return _alias;
        }
    }

    /// Resources.Load("Characters/"+name) recoloured with skin k (k=0 → the original texture).
    public static Texture2D Load(string name, int k)
    {
        var src = Resources.Load<Texture2D>("Characters/" + name);
        if (src == null && Alias.TryGetValue(name, out var same)) { src = Resources.Load<Texture2D>("Characters/" + same); name = same; }
        if (src == null || k <= 0 || Application.isBatchMode) return src;
        string key = name + "#" + k;
        if (_cache.TryGetValue(key, out var hit) && hit != null) return hit;
        var tex = Recolor(src, k);
        tex.name = name;   // WeaponHeld finds the frame's hand anchor by the texture name
        _cache[key] = tex;
        return tex;
    }

    // GPU read-back: works without Read/Write enabled on the import.
    public static Texture2D RecolorTex(Texture2D src, int k) => (src == null || k <= 0 || Application.isBatchMode) ? src : Recolor(src, k);
    static Texture2D Recolor(Texture2D src, int k)
    {
        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var prev = RenderTexture.active;
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;
        var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { name = src.name };
        t.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        var px = t.GetPixels32();
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i]; if (c.a < 10) continue;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            bool skin = h >= 0.02f && h <= 0.12f && s >= 0.18f && s <= 0.62f && v >= 0.45f;
            if (skin) continue;
            if (s < 0.28f) { if (k == 5) v *= 0.55f; else continue; }
            else switch (k)
            {
                case 1: h = 0.92f; s *= 0.75f; v = Mathf.Min(1, v * 1.2f); break;           // sakura pink
                case 2: h = 0.53f; s *= 0.80f; v = Mathf.Min(1, v * 1.2f); break;           // frost blue
                case 3: h = 0.12f; s = Mathf.Min(1, s * 1.1f); v = Mathf.Min(1, v * 1.15f); break; // gold
                case 4: h = (h + 0.45f) % 1f; s = 1f; v = Mathf.Min(1, v * 1.25f); break;  // neon
                case 5: s *= 0.35f; v *= 0.45f; break;                                       // shadow
            }
            var o = Color.HSVToRGB(h, s, v); o.a = c.a / 255f;
            px[i] = o;
        }
        t.SetPixels32(px); t.Apply(false, true);
        t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }
}
