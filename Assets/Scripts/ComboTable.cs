using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// KRIS 12-28 19:5x / 20:0x: attack strings as DATA (Resources/combos.txt, written by ~/goober-diag/loop/tools/combo_import.py).
/// A string = up to 6 steps keyed by (hero, weapon class, skin); lookup falls back skin -> class default -> the generic fist string.
/// Each step: frame clip (or "-" = the old push frames), per-frame ms, the hit frame (startup = frames before it, active = it,
/// recovery = the rest), a hitbox in u from the feet pivot, knockback (fist: absolute; weapons: x the weapon's kb), pop, hurt, names.
public class ComboStep
{
    public string clip; public float[] ms; public int hit;
    public float su, ac, rc, hx, hy, hw, hh, kb, vy, hurt;
    public string en, ru; public int index; public bool fin;
    /// KRIS 12-28 23:5x weapon strings: the held item's angle per body frame (0 = forward, 90 = up, unwrapped so spins read; null = old swing)
    /// and a tag (throw kind toss/lob/skim/fast, slam = hammer ground ring, gust = fan pop-up, "-")
    public float[] ang; public string tag = "-";
    public bool Art => clip != "-";
    public bool LegacyBox => hw < 0f;
    /// the first frame (guard) is skipped when the step is chained from the previous one (snappier string)
    public float Skip0 => hit > 0 && !noSkip ? ms[0] / 1000f : 0f;
    /// KRIS 12-29 15:1x six-hit strings (Resources/combo6.txt, last column): adv = the root travels this far (u) over the step —
    /// the lunge is drawn inside the art from the root at the step's START; hit2 = a second hit frame (-1 none), kb1 = knock of the
    /// first of the two; noSkip = the step has no guard frame (starts from its own wind-up)
    public float adv, kb1; public int hit2 = -1; public bool noSkip;
    /// ORCH 12-29 21:2x: the frame held while a hammer air drop falls (ext hold=N; -1 = the frame before the hit)
    public int hold = -1;
    /// ORCH 12-29 21:2x BALL: the ball centre on the drawn release frame (ext rx / ry, u from the feet, facing right; ry 0 = none)
    public float rx, ry;
    public float Total { get { float t = 0f; foreach (var m in ms) t += m; return t / 1000f; } }
    /// start / length (s) of frame i
    public float FrameT0(int i) { float t = 0f; for (int k = 0; k < i && k < ms.Length; k++) t += ms[k]; return t / 1000f; }
}

public static class ComboTable
{
    static Dictionary<string, List<ComboStep>> _t;
    static readonly Dictionary<string, Vector2> _piv = new Dictionary<string, Vector2>();

    static void Load()
    {
        if (_t != null) return;
        _t = new Dictionary<string, List<ComboStep>>();
        Parse(Resources.Load<TextAsset>("combos"), false);
        Parse(Resources.Load<TextAsset>("weapon_strings"), true);   // KRIS 23:5x: its keys replace the same keys of combos.txt
        if (!Old5) Parse(Resources.Load<TextAsset>("combo6"), true);   // KRIS 12-29 15:1x: six-hit fist strings replace the 5-step ones (?combo=5 = old)
        foreach (var l in _t.Values) for (int i = 0; i < l.Count; i++) l[i].fin = i == l.Count - 1;
    }
    public const int MAX_STEPS = 6;
    static bool? _old5;
    static bool Old5 { get { if (_old5 == null) _old5 = (Application.absoluteURL ?? "").Contains("combo=5"); return _old5.Value; } }
    static void Parse(TextAsset ta, bool replace)
    {
        if (ta == null) return;
        var ci = CultureInfo.InvariantCulture;
        var fresh = new HashSet<string>();
        foreach (var raw in ta.text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Length < 3 || line[0] == '#') continue;
            var f = line.Split('\t');
            try
            {
                if (f[0] == "P" && f.Length >= 4) { _piv[f[1]] = new Vector2(float.Parse(f[2], ci), float.Parse(f[3], ci)); continue; }
                if (f[0] != "S" || f.Length < 14) continue;
                var s = new ComboStep { clip = f[2], hit = int.Parse(f[4], ci), en = f[12], ru = f[13] };
                var ms = f[3].Split(','); s.ms = new float[ms.Length];
                for (int i = 0; i < ms.Length; i++) s.ms[i] = float.Parse(ms[i], ci);
                s.hit = Mathf.Clamp(s.hit, 0, s.ms.Length - 1);
                for (int i = 0; i < s.ms.Length; i++) { float sec = s.ms[i] / 1000f; if (i < s.hit) s.su += sec; else if (i == s.hit) s.ac += sec; else s.rc += sec; }
                s.hx = float.Parse(f[5], ci); s.hy = float.Parse(f[6], ci); s.hw = float.Parse(f[7], ci); s.hh = float.Parse(f[8], ci);
                s.kb = float.Parse(f[9], ci); s.vy = float.Parse(f[10], ci); s.hurt = float.Parse(f[11], ci);
                if (f.Length >= 15 && f[14] != "-" && f[14].Length > 0)
                {
                    var a = f[14].Split(','); s.ang = new float[a.Length];
                    for (int i = 0; i < a.Length; i++) s.ang[i] = float.Parse(a[i], ci);
                }
                if (f.Length >= 16 && f[15].Length > 0) s.tag = f[15];
                if (f.Length >= 17)
                    foreach (var kv in f[16].Split(';'))
                    {
                        int e = kv.IndexOf('='); if (e <= 0) continue;
                        string k = kv.Substring(0, e); float v = float.Parse(kv.Substring(e + 1), ci);
                        if (k == "adv") s.adv = v; else if (k == "hit2") s.hit2 = Mathf.Clamp((int)v, 0, s.ms.Length - 1); else if (k == "kb1") s.kb1 = v; else if (k == "nog") s.noSkip = v > 0f; else if (k == "hold") s.hold = Mathf.Clamp((int)v, 0, s.ms.Length - 1); else if (k == "rx") s.rx = v; else if (k == "ry") s.ry = v;
                    }
                if (replace && fresh.Add(f[1])) _t.Remove(f[1]);
                if (!_t.TryGetValue(f[1], out var l)) _t[f[1]] = l = new List<ComboStep>();
                if (l.Count < MAX_STEPS) { s.index = l.Count; l.Add(s); }
            }
            catch { }
        }
    }

    static readonly List<ComboStep> _none = new List<ComboStep>();
    /// the string for a hero + class ("fist" / "stick" / ...) + optional skin id; null/empty = none for this class
    public static List<ComboStep> Get(string hero, string cls, string skin = null)
    {
        Load();
        if (!string.IsNullOrEmpty(skin) && _t.TryGetValue($"{hero}/{cls}/{skin}", out var l)) return l;
        if (_t.TryGetValue($"{hero}/{cls}/*", out l)) return l;
        if (_t.TryGetValue($"*/{cls}/*", out l)) return l;
        return cls == "fist" ? Fallback() : _none;
    }
    static List<ComboStep> _fb;
    static List<ComboStep> Fallback()
    {
        if (_fb != null) return _fb;
        // no data file: the pre-combo jab, jab, shove
        _fb = new List<ComboStep>
        {
            new ComboStep { clip = "-", ms = new[] { 80f, 80f, 140f }, hit = 1, su = .08f, ac = .08f, rc = .14f, hw = -1f, kb = 10f,   hurt = .15f, en = "JAB",   ru = "КУЛАК",  index = 0 },
            new ComboStep { clip = "-", ms = new[] { 80f, 80f, 140f }, hit = 1, su = .08f, ac = .08f, rc = .14f, hw = -1f, kb = 10.5f, hurt = .15f, en = "JAB",   ru = "КУЛАК",  index = 1 },
            new ComboStep { clip = "-", ms = new[] { 100f, 100f, 200f }, hit = 1, su = .1f, ac = .1f, rc = .2f,   hw = -1f, kb = 13.5f, hurt = .30f, en = "SHOVE", ru = "ТОЛЧОК", index = 2, fin = true },
        };
        return _fb;
    }
    /// per-frame pivot of a cropped combo frame (default: bottom centre)
    public static Vector2 Pivot(string sprite) { Load(); return _piv.TryGetValue(sprite, out var p) ? p : new Vector2(0.5f, 0f); }
}
