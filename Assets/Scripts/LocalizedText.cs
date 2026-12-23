using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attach to any UI Text to auto-update its content when the language changes.
/// Set <see cref="key"/> to one of the keys defined in <see cref="LocalizationManager"/>.
/// </summary>
[RequireComponent(typeof(Text))]
public class LocalizedText : MonoBehaviour
{
    public string key;
    /// U53: inline pair mode (no table key) — used by code-built panels so a language switch updates them live
    public string en, ru;

    public static Text Pair(Text t, string en, string ru)
    {
        if (t == null) return t;
        var lt = t.GetComponent<LocalizedText>() ?? t.gameObject.AddComponent<LocalizedText>();
        lt.key = null; lt.en = en; lt.ru = ru; lt._text = t; lt.Refresh();
        return t;
    }

    Text _text;

    void Awake() => _text = GetComponent<Text>();

    void OnEnable()
    {
        LocalizationManager.OnLanguageChanged += Refresh;
        Refresh();
    }

    void OnDisable() => LocalizationManager.OnLanguageChanged -= Refresh;

    void Refresh()
    {
        if (_text == null) _text = GetComponent<Text>();
        if (_text == null) return;
        var lm = LocalizationManager.Instance;
        if (string.IsNullOrEmpty(key)) { if (en != null) _text.text = lm != null && lm.Current == LocalizationManager.Lang.Russian && ru != null ? ru : en; return; }
        if (lm == null) return;
        _text.text = lm.Get(key);
    }
}
