using UnityEngine;
using UnityEngine.UI;

/// SAKURA UI KIT (runtime side) — the same visual language as the main menu, for screens that
/// build their UI at runtime (Community Maps, Level Editor). SceneSetup has the editor-side twin
/// (K_* colours + Kit* helpers); keep the two palettes identical.
///   surfaces: dark night-glass + sakura-pink rim · primary button: pink fill · secondary: glass + pink rim
///   titles: cream, ink outline, pink drop (like the logo) · font: RussoOne (Latin + Cyrillic)
public static class UIKit
{
    public static readonly Color Pink   = new Color(233/255f, 30/255f, 99/255f, 1f);
    public static readonly Color PinkD  = new Color(0.55f, 0.06f, 0.24f, 1f);
    public static readonly Color Glass  = new Color(0.07f, 0.05f, 0.15f, 0.92f);
    public static readonly Color Raised = new Color(0.16f, 0.11f, 0.26f, 1f);
    public static readonly Color Cream  = new Color(0.96f, 0.92f, 0.79f, 1f);
    public static readonly Color Ink    = new Color(0.11f, 0.06f, 0.19f, 1f);
    public static readonly Color Muted  = new Color(0.72f, 0.66f, 0.82f, 1f);
    public static readonly Color Scrim  = new Color(0.03f, 0.02f, 0.08f, 0.80f);

    static Font _font;
    public static Font Font()
    {
        if (_font != null) return _font;
        _font = Resources.Load<Font>("Fonts/RussoOne");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return _font;
    }

    static Sprite _round;
    public static Sprite Round()
    {
        if (_round != null) return _round;
        var tex = Resources.Load<Texture2D>("UI/ui_round");
        if (tex == null) return null;
        _round = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f, 0,
                               SpriteMeshType.FullRect, new Vector4(17, 17, 17, 17));
        return _round;
    }

    public static Image Rounded(Image img, Color c)
    {
        img.sprite = Round(); img.type = Image.Type.Sliced; img.color = c;
        return img;
    }

    /// Child image filling the parent with an inset (used for rim → fill layering).
    public static Image Inset(Transform parent, string name, Color c, float inset)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var im = Rounded(go.GetComponent<Image>(), c); im.raycastTarget = false;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        return im;
    }

    /// Style a Text as a kit screen title.
    public static void Title(Text t)
    {
        t.font = Font(); t.color = Cream; t.fontStyle = FontStyle.Normal;
        var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(Pink.r, Pink.g, Pink.b, 0.95f); sh.effectDistance = new Vector2(0, -6);
        var ol = t.gameObject.AddComponent<Outline>(); ol.effectColor = Ink; ol.effectDistance = new Vector2(3, -3);
    }

    /// Turn a plain Image+Button+Text into a kit button. primary = pink fill, else glass with pink rim.
    public static void StyleButton(GameObject go, bool primary)
    {
        var img = go.GetComponent<Image>();
        if (img != null) Rounded(img, primary ? PinkD : Pink);
        var fill = Inset(go.transform, "Fill", primary ? Pink : Glass, 4f);
        fill.transform.SetAsFirstSibling();
        // keep the fill under the label but above the rim
        var btn = go.GetComponent<Button>();
        if (btn != null)
        {
            btn.targetGraphic = fill;
            var cb = btn.colors;
            cb.normalColor = Color.white; cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f); cb.selectedColor = Color.white;
            cb.colorMultiplier = 1.2f; cb.fadeDuration = 0.06f;
            btn.colors = cb;
        }
        foreach (var t in go.GetComponentsInChildren<Text>(true))
        {
            t.font = Font(); t.fontStyle = FontStyle.Normal;
            t.color = primary ? Color.white : Cream;
            var ol = t.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(Ink.r, Ink.g, Ink.b, 0.85f); ol.effectDistance = new Vector2(2, -2);
        }
    }
}
