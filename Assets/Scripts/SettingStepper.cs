using UnityEngine;
using UnityEngine.UI;

/// S1: compact slider for 0..100 % style options — [‹] value [›] with a thin fill bar under the value.
/// Tap ‹ / › to step; tapping the bar sets the value where you tap. Drives an Opts key.
public class SettingStepper : MonoBehaviour
{
    public string key = "";
    public int min, step = 10;
    public string suffix = " %";
    public Button minus, plus, bar;
    public Text value;
    public RectTransform fill;

    void Start()
    {
        if (minus) minus.onClick.AddListener(() => Step(-1));
        if (plus)  plus.onClick.AddListener(() => Step(+1));
        if (bar)   bar.onClick.AddListener(TapBar);
        Refresh();
    }
    void OnEnable() => Refresh();

    void Step(int d)
    {
        int n = Opts.Count(key), v = Mathf.Clamp(Opts.Get(key) + d, 0, n - 1);
        if (v == Opts.Get(key)) return;
        Opts.Set(key, v);
        Sfx.Play("click", key.StartsWith("s_") ? 1f : 0.6f);   // sound rows: the click is the test sound at the new volume
        SettingButton.RefreshAll(); SavedTick.Ping();
    }

    void TapBar()
    {
        var rt = (RectTransform)bar.transform;
        var p = UnityEngine.InputSystem.Pointer.current; if (p == null) return;
        var cv = GetComponentInParent<Canvas>();
        Camera cam = cv != null && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, p.position.ReadValue(), cam, out var lp)) return;
        float t = Mathf.InverseLerp(rt.rect.xMin, rt.rect.xMax, lp.x);
        int n = Opts.Count(key);
        Opts.Set(key, Mathf.RoundToInt(t * (n - 1)));
        Sfx.Play("click", 0.6f);
        SettingButton.RefreshAll(); SavedTick.Ping();
    }

    public void Refresh()
    {
        if (string.IsNullOrEmpty(key)) return;
        int v = Opts.Get(key), n = Opts.Count(key);
        if (value) value.text = (min + v * step) + suffix;
        if (fill) fill.anchorMax = new Vector2(n > 1 ? v / (float)(n - 1) : 1f, 1f);
        if (minus) minus.interactable = v > 0;
        if (plus)  plus.interactable = v < n - 1;
    }
}
