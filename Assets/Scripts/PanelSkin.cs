using UnityEngine;
using UnityEngine.UI;

/// Brings the remaining screens (settings, records, difficulty, multiplayer, end, pause, friends) into the
/// lobby's racing-HUD language without rebuilding them: italic labels + slanted BACK chip.
public static class PanelSkin
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Application.isBatchMode) return;
        var ui = UIManager.Instance; if (ui == null) return;
        foreach (var p in new[] { ui.settingsPanel, ui.recordsPanel, ui.difficultyPanel, ui.lobbyPanel, ui.endPanel, ui.pausePanel })
            Apply(p);
        SkinHud(ui.hudRoot);
    }

    /// Race HUD chips (round / timer / players / place): rounded pills → the slanted lobby chip.
    static void SkinHud(GameObject hud)
    {
        if (hud == null) return;
        var sp = RaceChip(); if (sp == null) sp = Chip(); if (sp == null) return;
        foreach (var im in hud.GetComponentsInChildren<Image>(true))
        {
            var n = im.gameObject.name;
            if (n.EndsWith("_HBg")) { im.sprite = sp; im.type = Image.Type.Simple; im.color = Color.white; }
            else if (n.EndsWith("_HFill")) im.color = new Color(1, 1, 1, 0);
        }
        foreach (var tx in hud.GetComponentsInChildren<Text>(true))
        {   // D055: keep the label clear of the gold stripe on the chip's left edge
            if (tx.transform.parent != null && tx.transform.parent.name.EndsWith("_HBg") && tx.rectTransform.anchorMin.x < 0.01f && tx.rectTransform.anchorMax.x > 0.99f)
                tx.rectTransform.offsetMin = new Vector2(tx.rectTransform.offsetMin.x + 8f, tx.rectTransform.offsetMin.y);
            tx.fontStyle = tx.fontStyle == FontStyle.Bold || tx.fontStyle == FontStyle.BoldAndItalic ? FontStyle.BoldAndItalic : FontStyle.Italic;
        }
    }

    static Sprite _chip;
    static Sprite Chip()
    {
        if (_chip != null) return _chip;
        var t = Resources.Load<Texture2D>("UI/hud_chip");
        return _chip = t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f) : null;
    }

    static Sprite _raceChip;
    /// design audit D055: the race chips (round, qualified, place, timer) read as empty outlines over the night sky —
    /// same slanted plate with a lighter plum fill and a gold stripe along its left edge.
    static Sprite RaceChip()
    {
        if (_raceChip != null) return _raceChip;
        var t = Resources.Load<Texture2D>("UI/hud_chip_race");
        return _raceChip = t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f) : null;
    }

    static Sprite _card;
    /// Chamfered card shape as a 9-slice, so the cut corners keep their size on any panel width.
    static Sprite Card()
    {
        if (_card != null) return _card;
        var t = Resources.Load<Texture2D>("UI/hud_herocard");
        return _card = t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(48, 48, 48, 48)) : null;
    }

    static void Chamfer(Image im)
    {
        var sp = Card(); if (im == null || sp == null) return;
        im.sprite = sp; im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 1.4f;
        var fill = im.transform.Find("Fill")?.GetComponent<Image>();
        if (fill != null) { fill.sprite = sp; fill.type = Image.Type.Sliced; fill.pixelsPerUnitMultiplier = 1.4f; }
    }

    static bool InKit(Transform t) { for (; t != null; t = t.parent) if (t.name == "KitHead") return true; return false; }

    public static void Apply(GameObject panel)
    {
        if (panel == null) return;
        // cards → chamfered (records stats, end-screen card, settings content, friends cards)
        foreach (var im in panel.GetComponentsInChildren<Image>(true))
        {
            var n = im.gameObject.name;
            if (n.StartsWith("RS_Card") || n == "EP_Card" || n == "ST_Content" || n == "MyCard" || n == "ListCard") Chamfer(im);
        }
        foreach (var tx in panel.GetComponentsInChildren<Text>(true))
            if (tx.text.Length > 1 && !InKit(tx.transform)) tx.fontStyle = tx.fontStyle == FontStyle.Bold || tx.fontStyle == FontStyle.BoldAndItalic ? FontStyle.BoldAndItalic : FontStyle.Italic;
        foreach (var b in panel.GetComponentsInChildren<Button>(true))
        {
            var n = b.gameObject.name;
            if (InKit(b.transform)) continue;   // D073: the shared kit header keeps its own look
            bool isBack = n.EndsWith("_Back") || n == "Back";
            if (!isBack) { var t = b.GetComponentInChildren<Text>(true); isBack = t != null && t.text.Trim().ToUpperInvariant().EndsWith("BACK"); }
            if (!isBack) continue;
            foreach (var o in b.GetComponents<Shadow>()) Object.Destroy(o);
            var img = b.GetComponent<Image>(); var sp = Chip();
            if (img != null && sp != null) { img.sprite = sp; img.type = Image.Type.Simple; img.color = Color.white; }
            var fill = b.transform.Find("Fill")?.GetComponent<Image>(); if (fill != null) fill.color = new Color(1, 1, 1, 0.001f);
        }
    }
}
