using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// KRIS 12-29 00:0x / 01:4x: per-hero MOVE clips (dash burst, brake, air kick, comet) as data —
/// Resources/moves.txt, written by ~/goober-diag/loop/tools/moves_import.py. Frames: Characters/<set>_mv<move>_NN (cropped, own pivot).
public class MoveClip
{
    public float[] ms; public int loopA, loopB, hit;
    public Sprite[] fr;
    public float Total { get { float s = 0f; foreach (var m in ms) s += m; return s / 1000f; } }
    /// frame at t seconds: play through, then loop loopA..loopB while the move lasts
    public Sprite At(float t)
    {
        float u = Mathf.Max(0f, t) * 1000f, pre = 0f, lp = 0f;
        int a = Mathf.Clamp(loopA, 0, ms.Length - 1), b = Mathf.Clamp(loopB, a, ms.Length - 1);
        for (int k = 0; k < a; k++) pre += ms[k];
        for (int k = a; k <= b; k++) lp += ms[k];
        int i = 0;
        if (u < pre) { while (i < a && u >= ms[i]) { u -= ms[i]; i++; } }
        else { u = lp > 0f ? (u - pre) % lp : 0f; i = a; while (i < b && u >= ms[i]) { u -= ms[i]; i++; } }
        return fr[i];
    }
    /// frame at a share 0..1 of the whole clip (no loop)
    public Sprite AtShare(float k)
    {
        float t = Mathf.Clamp01(k) * Total * 1000f; int i = 0;
        while (i < ms.Length - 1 && t >= ms[i]) { t -= ms[i]; i++; }
        return fr[i];
    }
}

public static class MoveTable
{
    static Dictionary<string, (float[] ms, int a, int b, int hit)> _m;
    static readonly Dictionary<string, Vector2> _piv = new Dictionary<string, Vector2>();

    static void Load()
    {
        if (_m != null) return;
        _m = new Dictionary<string, (float[], int, int, int)>();
        var ta = Resources.Load<TextAsset>("moves");
        if (ta == null) return;
        var ci = CultureInfo.InvariantCulture;
        foreach (var raw in ta.text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Length < 3 || line[0] == '#') continue;
            var f = line.Split('\t');
            try
            {
                if (f[0] == "P" && f.Length >= 4) { _piv[f[1]] = new Vector2(float.Parse(f[2], ci), float.Parse(f[3], ci)); continue; }
                if (f[0] != "M" || f.Length < 7) continue;
                var s = f[3].Split(','); var ms = new float[s.Length];
                for (int i = 0; i < s.Length; i++) ms[i] = float.Parse(s[i], ci);
                _m[f[1] + "/" + f[2]] = (ms, int.Parse(f[4], ci), int.Parse(f[5], ci), int.Parse(f[6], ci));
            }
            catch { }
        }
    }

    /// the clip for a hero set + move with its frames loaded (skinned); null when the hero has none
    public static MoveClip Get(string set, string move, int skin, float ppu)
    {
        Load();
        if (!_m.TryGetValue(set + "/" + move, out var e)) return null;
        var fr = new Sprite[e.ms.Length];
        for (int i = 0; i < fr.Length; i++)
        {
            string n = set + "_mv" + move + "_" + i.ToString("00");
            var tex = Skins.Load(n, skin); if (tex == null) return null;
            tex.filterMode = CharacterRunner.Filt(n);
            fr[i] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                                  _piv.TryGetValue(n, out var p) ? p : new Vector2(0.5f, 0f), ppu);
        }
        return new MoveClip { ms = e.ms, loopA = e.a, loopB = e.b, hit = e.hit, fr = fr };
    }
}
