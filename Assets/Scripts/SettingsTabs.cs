using UnityEngine;
using UnityEngine.UI;

/// Full-screen settings: left category sidebar switches the visible page; RESET DEFAULTS button.
public class SettingsTabs : MonoBehaviour
{
    public Image[] tabBgs;
    public Text[] tabLbls;
    public GameObject[] pages;
    int _cur;

    static readonly Color SEL   = new Color(233/255f, 30/255f, 99/255f, 1f);
    static readonly Color UNSEL = new Color(1f, 1f, 1f, 0f);
    static readonly Color CREAM = new Color(0.96f, 0.92f, 0.79f, 1f);
    static readonly Color MUTED = new Color(0.72f, 0.66f, 0.82f, 1f);

    void Start()
    {
        for (int i = 0; i < tabBgs.Length; i++)
        {
            int k = i;
            var b = tabBgs[i] ? tabBgs[i].GetComponent<Button>() : null;
            if (b) b.onClick.AddListener(() => Select(k));
        }
        var reset = transform.Find("ST_Reset");
        if (reset) reset.GetComponent<Button>().onClick.AddListener(ResetDefaults);
        Select(0);
    }

    void OnEnable() { if (pages != null && pages.Length > 0) Select(_cur); }

    public void Select(int i)
    {
        _cur = i;
        for (int t = 0; t < pages.Length; t++)
        {
            bool on = t == i;
            if (pages[t]) pages[t].SetActive(on);
            if (tabBgs[t]) tabBgs[t].color = on ? SEL : UNSEL;
            if (tabLbls[t]) tabLbls[t].color = on ? Color.white : MUTED;
        }
        SettingButton.RefreshAll();
    }

    void ResetDefaults()
    {
        GameSettings.Instance?.ResetDefaults();
        TouchControlsOverlay.Instance?.ResetLayoutPublic();
        Sfx.SfxLevel = 3; Sfx.MusicLevel = 2;
        SettingButton.RefreshAll();
    }
}
