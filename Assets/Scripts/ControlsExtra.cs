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

/// A settings button that captures the next key press for one action. Esc cancels, Backspace / Delete clears.
public class KeyBindButton : MonoBehaviour
{
    public string action = "jump";
    Text _lbl; bool _listen; float _t;
    static KeyBindButton _active;
    public static bool Listening => _active != null;   // U62: Esc cancels the key capture, not the whole Settings panel

    void Awake()
    {
        // the action comes from the object name (ST_Key_<action>) — the serialized string came through empty for some rows
        if (name.StartsWith("ST_Key_")) action = name.Substring(7);
    }

    void Start()
    {
        _lbl = GetComponentInChildren<Text>(true);
        GetComponent<Button>().onClick.AddListener(() =>
        {
            Sfx.Play("click");
            if (_active != null && _active != this) _active.Stop();
            _active = this; _listen = true; _t = 6f;
            if (_lbl) _lbl.text = OptsText.L("PRESS A KEY...", "НАЖМИ КЛАВИШУ...");
        });
        Refresh();
    }
    void OnEnable() => Refresh();
    void OnDisable() => Stop();

    void Stop() { _listen = false; if (_active == this) _active = null; Refresh(); }
    public void Refresh()
    {
        if (!_lbl) return;
        _lbl.text = Keybinds.Label(action);
    }

    void Update()
    {
        if (!_listen) { if (Time.frameCount % 30 == 0) Refresh(); return; }   // language switch / reset
        if ((_t -= Time.unscaledDeltaTime) <= 0f) { Stop(); return; }
        var kb = Keyboard.current; if (kb == null) return;
        if (kb.escapeKey.wasPressedThisFrame) { Stop(); return; }
        if (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) { Keybinds.Set(action, Key.None); Stop(); return; }
        foreach (var k in kb.allKeys)
        {
            if (k == null || !k.wasPressedThisFrame) continue;
            if (k.keyCode == Key.None || k.keyCode == Key.Escape) continue;
            // a key already used by another action moves here
            foreach (var a in Keybinds.Actions) if (a != action && Keybinds.Get(a) == k.keyCode) Keybinds.Set(a, Key.None);
            Keybinds.Set(action, k.keyCode); SavedTick.Ping();
            Sfx.Play("click", 0.6f);
            Stop();
            foreach (var b in FindObjectsByType<KeyBindButton>(FindObjectsSortMode.None)) b.Refresh();
            return;
        }
    }
}
