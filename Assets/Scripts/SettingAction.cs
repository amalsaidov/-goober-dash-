using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Own file (KRIS 12-30 iOS crash): a MonoBehaviour that SceneSetup puts in the scene MUST live in <ClassName>.cs,
// otherwise the player maps its data to the wrong script and reads past the end (level0 corrupted -> crash on iOS).
/// Buttons inside the settings list. Risky ones ask first: the label turns into «SURE?» for 3 s
/// (delete local data asks twice).
public class SettingAction : MonoBehaviour
{
    public enum Kind { ShowTutorial, ResetSettings, DeleteData, TryControls, EditLayout, ResetProgress, Calibrate, Credits }
    public Kind kind;
    public string labelKey;
    Text _lbl; int _armed; float _armT;

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void SD_Reload();
#endif

    void Awake()
    {
        // kind from the object name (ST_Act_<Kind>) — newer rows came through the scene with the serialized enum reset
        if (name.StartsWith("ST_Act_") && System.Enum.TryParse(name.Substring(7), out Kind k)) kind = k;
        if (kind == Kind.TryControls) labelKey = "st.b.try";
        else if (kind == Kind.EditLayout) labelKey = "st.b.layout";
        else if (kind == Kind.Calibrate) labelKey = "st.b.calib";
    }

    void Start()
    {
        _lbl = GetComponentInChildren<Text>(true);
        GetComponent<Button>().onClick.AddListener(Click);
        if (kind == Kind.Calibrate) Disarm();   // show the saved delay
    }
    void OnDisable() { CalStop(); _snapOpts = null; _snapGs = null; _snapLayout = null; _snapKeys = null; _undoLeft = 0f; Disarm(); }

    void Click()
    {
        if (kind == Kind.Calibrate && _calOn) return;   // taps during the calibration are read in Update
        Sfx.Play("click");
        switch (kind)
        {
            case Kind.Calibrate:
                CalStart();
                break;
            case Kind.Credits:
                CreditsPanel.Open();
                break;
            case Kind.TryControls:
                TouchControlsOverlay.Ensure().BeginTry();
                break;
            case Kind.EditLayout:
                TouchControlsOverlay.Ensure().BeginEdit();
                break;
            case Kind.ShowTutorial:
                TrapHints.ResetSeen();
                PlayerPrefs.DeleteKey("u54_onboarded"); PlayerPrefs.DeleteKey("u55_tutorial"); PlayerPrefs.DeleteKey("u57_touchhints");
                PlayerPrefs.Save();
                Say(OptsText.L("DONE ✓", "ГОТОВО ✓"), 2f);
                break;
            case Kind.ResetSettings:
                if (_armed == 3) { Undo(); return; }
                if (_armed == 0) { Say(OptsText.L("SURE? TAP AGAIN", "ТОЧНО? ЕЩЁ РАЗ"), 3f); _armed = 1; return; }
                // U52: remember everything first, so the next 5 s can bring it back
                _snapOpts = Opts.Snapshot();
                _snapGs = GameSettings.Instance != null ? JsonUtility.ToJson(GameSettings.Instance) : null;
                _snapLayout = TouchControlsOverlay.Instance != null ? TouchControlsOverlay.Instance.LayoutSnapshot() : null;
                _snapKeys = new UnityEngine.InputSystem.Key[Keybinds.Actions.Length];
                for (int i = 0; i < _snapKeys.Length; i++) _snapKeys[i] = Keybinds.Get(Keybinds.Actions[i]);
                GameSettings.Instance?.ResetDefaults();
                TouchControlsOverlay.Instance?.ResetLayoutPublic();
                Opts.ResetAll(); Keybinds.ResetAll();
                SettingButton.RefreshAll();
                _armed = 3; _undoLeft = 5f; _undoShown = -1; SavedTick.Ping();
                break;
            case Kind.ResetProgress:   // U78: progress only (settings stay), double confirm
                if (_armed == 0) { Say(OptsText.L("SURE? TAP AGAIN", "ТОЧНО? ЕЩЁ РАЗ"), 3f); _armed = 1; return; }
                if (_armed == 1) { Say(OptsText.L("LEVEL, COINS, HISTORY GO. TAP", "УРОВЕНЬ, МОНЕТЫ, ИСТОРИЯ — ВСЁ. ЖМИ"), 3f); _armed = 2; return; }
                SaveData.ResetProgress();
#if UNITY_WEBGL && !UNITY_EDITOR
                SD_Reload();
#else
                UnityEngine.SceneManagement.SceneManager.LoadScene(0);
#endif
                break;
            case Kind.DeleteData:
                if (_armed == 0) { Say(OptsText.L("SURE? TAP AGAIN", "ТОЧНО? ЕЩЁ РАЗ"), 3f); _armed = 1; return; }
                if (_armed == 1) { Say(OptsText.L("ALL PROGRESS GOES. TAP", "ВЕСЬ ПРОГРЕСС УДАЛИТСЯ. ЖМИ"), 3f); _armed = 2; return; }
                PlayerPrefs.DeleteAll(); PlayerPrefs.Save();
#if UNITY_WEBGL && !UNITY_EDITOR
                SD_Reload();
#else
                UnityEngine.SceneManagement.SceneManager.LoadScene(0);
#endif
                break;
        }
    }

    // ── U52 undo ──
    System.Collections.Generic.Dictionary<string, int> _snapOpts; string _snapGs; object _snapLayout; UnityEngine.InputSystem.Key[] _snapKeys;
    float _undoLeft; int _undoShown = -1;
    void Undo()
    {
        var gs = GameSettings.Instance;
        if (gs != null && _snapGs != null) { JsonUtility.FromJsonOverwrite(_snapGs, gs); gs.Apply(); gs.Save(); }
        if (_snapOpts != null) Opts.Restore(_snapOpts);
        if (_snapLayout != null) TouchControlsOverlay.Instance?.LayoutRestore(_snapLayout);
        if (_snapKeys != null) for (int i = 0; i < _snapKeys.Length; i++) Keybinds.Set(Keybinds.Actions[i], _snapKeys[i]);
        SettingButton.RefreshAll();
        _snapOpts = null; _snapGs = null; _snapLayout = null; _snapKeys = null;
        _armed = 0; _undoLeft = 0f; Say(OptsText.L("RESTORED", "ВЕРНУЛИ"), 2f); SavedTick.Ping();
    }

    void Say(string s, float t) { if (_lbl) _lbl.text = s; _armT = t; }
    void Disarm()
    {
        _armed = 0; _armT = 0f;
        if (!_lbl) return;
        _lbl.text = LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(labelKey) : LocalizationManager.Default(labelKey);
        if (kind == Kind.Calibrate && Opts.LatencyMs != 0) _lbl.text += "  ·  " + (Opts.LatencyMs > 0 ? "+" : "") + Opts.LatencyMs + OptsText.L(" ms", " мс");
    }

    // ── U73 latency calibration: 4 count-in clicks, then 8 clicks to tap along; median tap offset = sound delay ──
    bool _calOn; float _calT0, _calMusic = -1f; int _calNext; readonly System.Collections.Generic.List<float> _calOff = new System.Collections.Generic.List<float>();
    const int CAL_IN = 4, CAL_N = 8;
    static float CalBeat => 60f / Beat.BPM;
    void CalStart()
    {
        _calOn = true; _calT0 = Time.unscaledTime + 0.5f; _calNext = 0; _calOff.Clear(); _armT = 0f;
        MusicBox.Mute(true);
        Say(OptsText.L("LISTEN…", "СЛУШАЙ…"), 0f);
    }
    void CalStop()
    {
        if (!_calOn) return;
        _calOn = false;
        MusicBox.Mute(false);
        _calMusic = -1f;
    }
    static bool AnyPress()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current; var ms = UnityEngine.InputSystem.Mouse.current; var ts = UnityEngine.InputSystem.Touchscreen.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) return true;
        if (ms != null && ms.leftButton.wasPressedThisFrame) return true;
        if (ts != null) foreach (var t in ts.touches) if (t.press.wasPressedThisFrame) return true;
        return false;
    }
    void CalTick()
    {
        float now = Time.unscaledTime, b = CalBeat;
        while (_calNext < CAL_IN + CAL_N && now >= _calT0 + _calNext * b)
        {
            Sfx.Tick(_calNext % 4 == 0, 1.2f);
            _calNext++;
            if (_lbl) _lbl.text = _calNext <= CAL_IN ? OptsText.L("LISTEN · ", "СЛУШАЙ · ") + (CAL_IN + 1 - _calNext)
                                                     : OptsText.L("TAP · ", "ТАПАЙ · ") + (_calNext - CAL_IN) + "/" + CAL_N;
        }
        if (AnyPress() && _calNext > CAL_IN - 1)
        {
            // nearest measured click (the count-in only teaches the tempo)
            float best = 9f;
            for (int i = CAL_IN; i < CAL_IN + CAL_N; i++) { float d = now - (_calT0 + i * b); if (Mathf.Abs(d) < Mathf.Abs(best)) best = d; }
            if (best > -0.25f && best < 0.45f) _calOff.Add(best);
        }
        if (now < _calT0 + (CAL_IN + CAL_N - 1) * b + 0.6f) return;
        CalStop();
        if (_calOff.Count < 5) { Say(OptsText.L("TOO FEW TAPS · AGAIN", "МАЛО ТАПОВ · ЕЩЁ РАЗ"), 2.5f); return; }
        _calOff.Sort();
        float med = _calOff.Count % 2 == 1 ? _calOff[_calOff.Count / 2] : 0.5f * (_calOff[_calOff.Count / 2 - 1] + _calOff[_calOff.Count / 2]);
        Opts.LatencyMs = Mathf.RoundToInt(med * 1000f);
        Debug.Log($"[Calib] taps={_calOff.Count} median={med * 1000f:0}ms");
        Say(OptsText.L("DELAY ", "ЗАДЕРЖКА ") + (Opts.LatencyMs > 0 ? "+" : "") + Opts.LatencyMs + OptsText.L(" ms ✓", " мс ✓"), 2.5f);
        SavedTick.Ping();
    }

    void Update()
    {
        if (_calOn) { CalTick(); return; }
        if (_armed == 3)
        {
            _undoLeft -= Time.unscaledDeltaTime;
            int sec = Mathf.CeilToInt(_undoLeft);
            if (_undoLeft <= 0f) { _snapOpts = null; _snapGs = null; _snapLayout = null; _snapKeys = null; _armed = 0; Say(OptsText.L("RESET ✓", "СБРОШЕНО ✓"), 1.5f); return; }
            if (sec != _undoShown && _lbl) { _undoShown = sec; _lbl.text = OptsText.L("UNDO · ", "ОТМЕНИТЬ · ") + sec; }
            return;
        }
        if (_armT <= 0f) return;
        _armT -= Time.unscaledDeltaTime;
        if (_armT <= 0f) Disarm();
    }
}
