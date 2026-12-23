using UnityEngine;
using UnityEngine.UI;

/// Full-screen settings: left category sidebar switches the visible page; RESET DEFAULTS button.
public class SettingsTabs : MonoBehaviour
{
    public Image[] tabBgs;
    public Text[] tabLbls;
    public GameObject[] pages;
    int _cur;
    public int Current => _cur;

    static readonly Color SEL   = new Color(233/255f, 30/255f, 99/255f, 1f);
    static readonly Color UNSEL = new Color(1f, 1f, 1f, 0f);
    static readonly Color CREAM = new Color(0.96f, 0.92f, 0.79f, 1f);
    static readonly Color MUTED = new Color(0.72f, 0.66f, 0.82f, 1f);
    // D5: C3e kit palette (set by LobbyV2.KitSettings)
    public static bool Kit; public static Color SelBg = SEL, UnselBg = UNSEL, SelFg = Color.white, UnselFg = MUTED;

    void Start()
    {
        for (int i = 0; i < tabBgs.Length; i++)
        {
            int k = i;
            var b = tabBgs[i] ? tabBgs[i].GetComponent<Button>() : null;
            if (b) b.onClick.AddListener(() => Select(k));
        }
        var reset = transform.Find("ST_Reset");
        // U52: the header RESET DEFAULTS asks first and then offers UNDO for 5 s (same logic as Profile ▸ Reset settings)
        if (reset && reset.GetComponent<SettingAction>() == null)
        {
            var sa = reset.gameObject.AddComponent<SettingAction>();
            sa.kind = SettingAction.Kind.ResetSettings; sa.labelKey = "settings.reset";
        }
        int start = 0;
        var u = Application.absoluteURL ?? ""; int ti = u.IndexOf("sttab=");   // review deep link ?screen=settings&sttab=N
        if (ti >= 0 && ti + 6 < u.Length && char.IsDigit(u[ti + 6])) start = Mathf.Clamp(u[ti + 6] - '0', 0, pages.Length - 1);
        Select(start);
    }

    void OnEnable() { if (pages != null && pages.Length > 0) Select(_cur); }

    public void Select(int i)
    {
        _cur = i;
        for (int t = 0; t < pages.Length; t++)
        {
            bool on = t == i;
            if (pages[t]) pages[t].SetActive(on);
            if (tabBgs[t]) tabBgs[t].color = on ? SelBg : UnselBg;
            if (tabLbls[t]) tabLbls[t].color = on ? SelFg : UnselFg;
            if (Kit && tabBgs[t]) { var ic = tabBgs[t].transform.Find("ic")?.GetComponent<RawImage>(); if (ic) ic.color = on ? SelFg : UnselFg; }
        }
        SettingButton.RefreshAll();
    }

}
