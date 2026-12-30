using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Own file (KRIS 12-30 iOS crash): a MonoBehaviour that SceneSetup puts in the scene MUST live in <ClassName>.cs,
// otherwise the player maps its data to the wrong script and reads past the end (level0 corrupted -> crash on iOS).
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
