using UnityEngine;
using UnityEngine.UI;

/// Animates the loading screen while it's visible: a filling progress bar and
/// animated "LOADING..." dots. Uses unscaled time so it runs regardless of timeScale.
public class LoadingScreen : MonoBehaviour
{
    public RectTransform fill;
    public Text          label;
    public float         trackWidth = 560f;
    public float         fillSeconds = 1.1f;

    float _t;

    void OnEnable()
    {
        _t = 0f;
        if (fill != null) { var s = fill.sizeDelta; s.x = 0f; fill.sizeDelta = s; }
        if (label != null) label.text = "LOADING";
    }

    void Update()
    {
        _t += Time.unscaledDeltaTime;
        if (fill != null)
        {
            float p = Mathf.Clamp01(_t / fillSeconds);
            var s = fill.sizeDelta; s.x = trackWidth * p; fill.sizeDelta = s;
        }
        if (label != null)
        {
            int dots = ((int)(_t * 3f)) % 4;
            label.text = "LOADING" + new string('.', dots);
        }
    }
}
