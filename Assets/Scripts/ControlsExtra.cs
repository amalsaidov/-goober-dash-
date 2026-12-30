using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// S1 part 3 — Settings ▸ Controls ▸ Keyboard: one extra key per action (the default keys keep working:
/// A/D + arrows, Space, Shift). Read by TouchControlsOverlay and merged into TouchInput, so every system that
/// reads TouchInput (player, ropes, catapults …) gets the new key for free.
public static class Keybinds
{
    public static readonly string[] Actions = { "left", "right", "jump", "dash", "attack" };
    static readonly int[] _cache = { -2, -2, -2, -2, -2 };

    static int Idx(string a) => System.Array.IndexOf(Actions, a);

    public static Key Get(string a)
    {
        int i = Idx(a); if (i < 0) return Key.None;
        if (_cache[i] == -2) _cache[i] = PlayerPrefs.GetInt("kb_" + a, 0);
        return (Key)_cache[i];
    }

    public static void Set(string a, Key k)
    {
        int i = Idx(a); if (i < 0) return;
        _cache[i] = (int)k;
        if (k == Key.None) PlayerPrefs.DeleteKey("kb_" + a); else PlayerPrefs.SetInt("kb_" + a, (int)k);
        PlayerPrefs.Save();
    }

    public static void ResetAll() { foreach (var a in Actions) Set(a, Key.None); }

    static KeyControl Ctl(string a)
    {
        var kb = Keyboard.current; var k = Get(a);
        if (kb == null || k == Key.None) return null;
        try { return kb[k]; } catch { return null; }
    }
    public static bool Held(string a) { var c = Ctl(a); return c != null && c.isPressed; }
    public static bool Down(string a) { var c = Ctl(a); return c != null && c.wasPressedThisFrame; }

    public static string DefaultName(string a)
    {
        switch (a)
        {
            case "left":  return "A / " + OptsText.L("Left arrow", "Стрелка влево");
            case "right": return "D / " + OptsText.L("Right arrow", "Стрелка вправо");
            case "jump":  return OptsText.L("Space", "Пробел");
            case "attack": return "J";
            default:      return "Shift";
        }
    }

    public static string Label(string a)
    {
        var k = Get(a);
        if (k == Key.None) return DefaultName(a);
        string n = k.ToString();
        var kb = Keyboard.current;
        if (kb != null) { try { var c = kb[k]; if (c != null && !string.IsNullOrEmpty(c.displayName)) n = c.displayName; } catch { } }
        return (a == "jump" ? OptsText.L("Space", "Пробел") : a == "dash" ? "Shift" : a == "attack" ? "J" : a == "left" ? "A" : "D") + " + " + n.ToUpperInvariant();
    }
}


