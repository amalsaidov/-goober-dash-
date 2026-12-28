using UnityEngine;
using UnityEngine.UI;

/// SAKURA UI KIT (runtime side) — the same visual language as the main menu, for screens that
/// build their UI at runtime (Community Maps, Level Editor). SceneSetup has the editor-side twin
/// (K_* colours + Kit* helpers); keep the two palettes identical.
///   surfaces: neutral dark glass · primary button: yellow fill, dark label · secondary: glass + quiet rim
///   titles: cream, ink outline, dark drop · font: RussoOne (Latin + Cyrillic)
public static class UIKit
{
    // Q2 (Kris 24.12): pink is only the logo's accent now — the kit is neutral dark + C3e yellow #ffd23a.
    // "Pink"/"PinkD" keep their names (30+ call sites) but ARE the yellow accent / its dark amber rim.
    public static readonly Color Pink   = new Color(1f, 0.824f, 0.227f, 1f);
    public static readonly Color PinkD  = new Color(0.60f, 0.44f, 0.07f, 1f);
    public static readonly Color Glass  = new Color(0.090f, 0.110f, 0.157f, 0.95f);   // C3e #171c28
    public static readonly Color Raised = new Color(0.141f, 0.169f, 0.235f, 1f);     // C3e #242b3c
    public static readonly Color Cream  = new Color(0.953f, 0.961f, 0.976f, 1f);     // C3e #f3f5f9
    public static readonly Color Ink    = new Color(0.063f, 0.075f, 0.102f, 1f);     // C3e #10131a
    public static readonly Color Muted  = new Color(0.639f, 0.671f, 0.741f, 1f);     // C3e #a3abbd
    public static readonly Color Scrim  = new Color(0.051f, 0.067f, 0.098f, 0.80f);  // C3e #0d1119
    public static readonly Color Rim    = new Color(1f, 1f, 1f, 0.16f);   // secondary rims: quiet, not accent
    public static readonly Color Drop   = new Color(0f, 0f, 0f, 0.75f);   // title drop shadow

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

    /// KRIS 12-28 16:3x: size a hero picture to fit inside maxW x maxH keeping the texture's aspect (never stretched).
    /// Hero frames have different canvases (270x220 strips, tight-cropped idle/victory), so a fixed box distorts them.
    public static void FitTex(RectTransform rt, Texture t, float maxW, float maxH)
    {
        if (rt == null || t == null || t.width <= 0 || t.height <= 0) return;
        float s = Mathf.Min(maxW / t.width, maxH / t.height);
        rt.sizeDelta = new Vector2(t.width * s, t.height * s);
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
        var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = Drop; sh.effectDistance = new Vector2(0, -6);
        var ol = t.gameObject.AddComponent<Outline>(); ol.effectColor = Ink; ol.effectDistance = new Vector2(3, -3);
    }

    /// Turn a plain Image+Button+Text into a kit button. primary = yellow fill + dark label, else glass with a quiet rim.
    public static void StyleButton(GameObject go, bool primary)
    {
        var img = go.GetComponent<Image>();
        if (img != null) Rounded(img, primary ? PinkD : Rim);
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
            cb.colorMultiplier = primary ? 1f : 1.2f; cb.fadeDuration = 0.06f;   // primary: true #ffd23a, not lemon
            btn.colors = cb;
        }
        foreach (var t in go.GetComponentsInChildren<Text>(true))
        {
            t.font = Font(); t.fontStyle = FontStyle.Normal;
            t.color = primary ? Ink : Cream;
            if (primary) continue;   // dark label on yellow: no outline
            var ol = t.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(Ink.r, Ink.g, Ink.b, 0.85f); ol.effectDistance = new Vector2(2, -2);
        }
    }
}
