using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button), typeof(Image))]
public class SettingButton : MonoBehaviour
{
    public enum SettingId
    {
        Quality, CameraShake, PlayerTrails, RoundTime, ElimPerRound, Language, Theme, DebugOverlay,
        ButtonOpacity, Petals,  // appended (serialized as ints)
        Sound, Music,
        ColorBlind, ColorBlindStrength, HighContrast   // U43 / U44
    }

    public SettingId setting;
    public int       valueIndex;
    /// S1: when set, this button drives an Opts key instead of the enum (onOff rows show ON first → value = 1 - index)
    public string    key = "";
    public bool      onOff;
    int OptValue => onOff ? 1 - valueIndex : valueIndex;

    // ── Colors ──────────────────────────────────────────────────
    static readonly Color SEL_BG    = new Color(233/255f, 30/255f, 99/255f, 1f);  // kit sakura pink
    // D5: the C3e kit swaps these (yellow selected / navy unselected) when it dresses the settings panel
    public static Color SelBg = SEL_BG, UnselBg = new Color(0.16f, 0.11f, 0.26f, 1f), SelFg = Color.white, UnselFg = new Color(0.72f, 0.66f, 0.82f);
    static readonly Color SEL_HI    = new Color(1.00f, 0.32f, 0.58f, 1f);
    static readonly Color UNSEL_BG  = new Color(0.16f, 0.11f, 0.26f, 1f);  // kit glass
    static readonly Color UNSEL_HI  = new Color(0.24f, 0.17f, 0.36f, 1f);

    void Start()
    {
        GetComponent<Button>().onClick.AddListener(OnClick);
        Refresh();
    }

    void OnEnable() => Refresh();

    void OnClick()
    {
        if (!string.IsNullOrEmpty(key)) { Opts.Set(key, OptValue); Sfx.Play("click"); RefreshAll(); SavedTick.Ping(); return; }
        if (setting == SettingId.Language)
        {
            LocalizationManager.Instance?.SetLanguage((LocalizationManager.Lang)valueIndex);
            RefreshAll(); SavedTick.Ping();
            return;
        }


        var gs = GameSettings.Instance;
        if (gs == null) return;

        switch (setting)
        {
            case SettingId.Quality:       gs.qualityLevel  = valueIndex;          break;
            case SettingId.CameraShake:   gs.cameraShake   = valueIndex == 0;     break;
            case SettingId.PlayerTrails:  gs.playerTrails  = valueIndex == 0;     break;
            case SettingId.RoundTime:     gs.roundTimeIdx  = valueIndex;          break;
            case SettingId.ElimPerRound:  gs.elimPerRound  = valueIndex;          break;
            case SettingId.Theme:         gs.worldTheme    = valueIndex;          break;
            case SettingId.DebugOverlay:  gs.debugOverlay  = valueIndex == 0;     break;
            case SettingId.ButtonOpacity: gs.buttonOpacity = valueIndex;          break;
            case SettingId.Petals:        gs.petals        = valueIndex;          break;
            case SettingId.ColorBlind:    gs.colorBlind    = valueIndex;          break;
            case SettingId.ColorBlindStrength: gs.cbStrength = valueIndex;        break;
            case SettingId.HighContrast:  gs.highContrast  = valueIndex == 0;     break;
        }

        gs.Apply();
        gs.Save();
        RefreshAll(); SavedTick.Ping();
    }

    public void Refresh()
    {
        if (!string.IsNullOrEmpty(key)) { ApplyVisual(Opts.Get(key) == OptValue); return; }
        // Language buttons work even without GameSettings
        if (setting == SettingId.Language)
        {
            bool langSel = LocalizationManager.Instance != null &&
                           (int)LocalizationManager.Instance.Current == valueIndex;
            ApplyVisual(langSel);
            return;
        }

        var gs = GameSettings.Instance;
        if (gs == null) return;

        bool sel = false;
        switch (setting)
        {
            case SettingId.Quality:       sel = gs.qualityLevel == valueIndex;               break;
            case SettingId.CameraShake:   sel = (valueIndex == 0) == gs.cameraShake;        break;
            case SettingId.PlayerTrails:  sel = (valueIndex == 0) == gs.playerTrails;       break;
            case SettingId.RoundTime:     sel = gs.roundTimeIdx == valueIndex;               break;
            case SettingId.ElimPerRound:  sel = gs.elimPerRound == valueIndex;               break;
            case SettingId.Theme:         sel = gs.worldTheme == valueIndex;                 break;
            case SettingId.DebugOverlay:  sel = (valueIndex == 0) == gs.debugOverlay;       break;
            case SettingId.ButtonOpacity: sel = gs.buttonOpacity == valueIndex;              break;
            case SettingId.Petals:        sel = gs.petals == valueIndex;                     break;
            case SettingId.ColorBlind:    sel = gs.colorBlind == valueIndex;                 break;
            case SettingId.ColorBlindStrength: sel = gs.cbStrength == valueIndex;            break;
            case SettingId.HighContrast:  sel = (valueIndex == 0) == gs.highContrast;       break;
        }

        ApplyVisual(sel);
    }

    void ApplyVisual(bool sel)
    {
        Color bg = sel ? SelBg : UnselBg;
        Color hi = sel ? SEL_HI : UNSEL_HI;

        var img = GetComponent<Image>();
        if (img) img.color = bg;

        var btn = GetComponent<Button>();
        if (btn != null)
        {
            var bc = btn.colors;
            // tint multiplies the Image colour — keep it neutral, or the pink gets squared into red
            bc.normalColor      = Color.white;
            bc.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            bc.selectedColor    = Color.white;
            bc.pressedColor     = new Color(0.78f, 0.78f, 0.78f, 1f);
            bc.colorMultiplier  = 1f;
            btn.colors = bc;
        }

        var lbl = GetComponentInChildren<Text>();
        if (lbl) lbl.color = sel ? SelFg : UnselFg;
    }

    public static void RefreshAll()
    {
        foreach (var sb in Object.FindObjectsByType<SettingButton>(FindObjectsSortMode.None))
            sb.Refresh();
        foreach (var st in Object.FindObjectsByType<SettingStepper>(FindObjectsSortMode.None))
            st.Refresh();
    }
}
