using UnityEngine;
using UnityEngine.UI;

/// U9: Profile › Overview › tap the avatar → bottom sheet «Оформление»: portrait (any hero, never mirrored),
/// frame (7, unlocked by level / win / achievement points) and title (7). Locked items are dimmed; tapping one shows
/// how to get it. The preview on the left and the overview behind update at once.
public partial class ProfilePanel
{
    bool _styleOpen; string _styleHint = "";

    void OpenStyle() { _styleHint = ""; _styleOpen = true; StyleSheet(false); }

    void StyleSheet(bool instant)
    {
        if (_sheet != null) Destroy(_sheet);
        _sheetE = null; _styleOpen = true; _sheetW = -1f;
        _sheet = UI("StyleSheet", _content); Fill(RT(_sheet));
        _sheetCg = _sheet.AddComponent<CanvasGroup>();
        var dim = UI("Dim", _sheet.transform, typeof(Image), typeof(Button)); Fill(RT(dim));
        dim.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.72f);
        var db = dim.GetComponent<Button>(); db.transition = Selectable.Transition.None; db.onClick.AddListener(() => { Sfx.Play("click"); CloseSheet(); });
        var fitGo = UI("SheetFit", _sheet.transform); _sheetFit = RT(fitGo);
        _sheetFit.anchorMin = _sheetFit.anchorMax = _sheetFit.pivot = new Vector2(0.5f, 0f); _sheetFit.anchoredPosition = Vector2.zero; _sheetFit.sizeDelta = new Vector2(SheetW, SheetH);
        var card = Card(fitGo.transform, "Card", Vector2.zero, new Vector2(SheetW, SheetH + 24f), LobbyV2.Pan2, new Vector2(0.5f, 0f));
        card.rectTransform.pivot = new Vector2(0.5f, 0f); card.rectTransform.anchoredPosition = new Vector2(0, -24f); card.raycastTarget = true;
        _sheetCard = _sheetFit;
        var ct = card.transform;
        var edge = UI("TopEdge", ct, typeof(Image)); Place(edge, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(SheetW - 24f, 6f), new Vector2(0.5f, 1f));
        edge.GetComponent<Image>().color = LobbyV2.Yel; edge.GetComponent<Image>().raycastTarget = false;
        Card(ct, "Handle", new Vector2(0, -26), new Vector2(120, 10), new Color(1, 1, 1, 0.25f), new Vector2(0.5f, 1f));
        var TL = new Vector2(0, 1);

        // header
        var title = Label(ct, RU ? "ОФОРМЛЕНИЕ" : "PROFILE STYLE", 44, Color.white, TextAnchor.MiddleLeft, new Vector2(60 + 300, -78), new Vector2(600, 60), TL);
        title.font = LobbyV2.Heavy;
        Btn(ct, RU ? "ГОТОВО" : "DONE", true, new Vector2(-170, -78), new Vector2(240, 72), () => CloseSheet(), new Vector2(1, 1), 30);

        // left: live preview
        var prev = Card(ct, "Preview", new Vector2(250, -400), new Vector2(380, 520), LobbyV2.In2, TL);
        var av = Customize.Avatar(prev.transform, 220f, Customize.Portrait, Customize.FrameId, "PrevAva");
        av.anchorMin = av.anchorMax = new Vector2(0.5f, 1f); av.anchoredPosition = new Vector2(0, -170);
        var nm = Label(prev.transform, Nick.ToUpperInvariant(), 40, Color.white, TextAnchor.MiddleCenter, new Vector2(0, -340), new Vector2(360, 50), new Vector2(0.5f, 1f));
        nm.font = LobbyV2.Heavy; while (nm.fontSize > 24 && nm.preferredWidth > 350f) nm.fontSize--;
        var tl = Label(prev.transform, Customize.Title, 26, LobbyV2.Yel, TextAnchor.MiddleCenter, new Vector2(0, -390), new Vector2(360, 36), new Vector2(0.5f, 1f));
        while (tl.fontSize > 18 && tl.preferredWidth > 350f) tl.fontSize--;
        var hint = Label(prev.transform, _styleHint, 22, LobbyV2.Mut, TextAnchor.MiddleCenter, new Vector2(0, -462), new Vector2(340, 70), new Vector2(0.5f, 1f));
        hint.horizontalOverflow = HorizontalWrapMode.Wrap;
        if (_styleHint.Length > 0) hint.color = UIKit.Pink;

        const float RX = 500f;   // right column left edge
        // portraits
        Section(ct, RU ? "ПОРТРЕТ" : "PORTRAIT", new Vector2(RX, -150));
        int cur = Customize.Portrait;
        for (int i = 0; i < CharacterRunner.SETS.Length; i++)
        {
            int k = i; bool sel = i == cur;
            var tile = Tile(ct, new Vector2(RX + 56 + i * 132, -240), 112, sel, true, () => { Customize.Portrait = k; _styleHint = ""; Rebuild(); LobbyV2.Instance?.RefreshProfile(); });
            var a = UI("ava", tile, typeof(RawImage)); var ri = a.GetComponent<RawImage>(); ri.texture = Customize.AvaTex(i); ri.raycastTarget = false;
            Fill(RT(a)); RT(a).offsetMin = new Vector2(6, 6); RT(a).offsetMax = new Vector2(-6, -6);
        }

        // frames
        Section(ct, RU ? "РАМКА" : "FRAME", new Vector2(RX, -330));
        string fcur = Customize.FrameId;
        float FS = Customize.FRAMES.Length > 7 ? 124f : 152f, FT = FS > 130f ? 116f : 104f;   // 9 frames since U36 (shop Moon / Wave)
        for (int i = 0; i < Customize.FRAMES.Length; i++)
        {
            var it = Customize.FRAMES[i]; bool open = Customize.IsOpen(it), sel = it.id == fcur;
            var tile = Tile(ct, new Vector2(RX + 62 + i * FS, -428), FT, sel, open, () =>
            {
                if (open) { Customize.FrameId = it.id; _styleHint = ""; LobbyV2.Instance?.RefreshProfile(); }
                else _styleHint = Customize.Name(it) + ": " + Customize.Hint(it);
                Rebuild();
            });
            var face = Customize.Avatar(tile, FT - 28f, cur, it.id, "Face");
            face.anchorMin = face.anchorMax = new Vector2(0.5f, 0.5f); face.anchoredPosition = Vector2.zero;
            if (!open) foreach (var g in face.GetComponentsInChildren<Graphic>()) g.color = new Color(g.color.r * 0.4f, g.color.g * 0.4f, g.color.b * 0.4f, g.color.a);
            var cap = Label(ct, open ? Customize.Name(it) : Customize.Short(it), 19, open ? (sel ? LobbyV2.Yel : LobbyV2.Txt) : LobbyV2.Mut,
                TextAnchor.MiddleCenter, new Vector2(RX + 62 + i * FS, -510), new Vector2(FS - 6f, 28), TL);
            while (cap.fontSize > 13 && cap.preferredWidth > FS - 8f) cap.fontSize--;
        }

        // titles
        Section(ct, RU ? "ТИТУЛ" : "TITLE", new Vector2(RX, -548));
        string tcur = Customize.TitleId;
        for (int i = 0; i < Customize.TITLES.Length; i++)
        {
            var it = Customize.TITLES[i]; bool open = Customize.IsOpen(it), sel = it.id == tcur;
            float x = RX + (i % 4) * 264f, y = -598 - (i / 4) * 58f;
            var chip = UI("Title_" + it.id, ct, typeof(Image), typeof(Button));
            Place(chip, TL, new Vector2(x + 125, y), new Vector2(250, 50));
            var im = chip.GetComponent<Image>(); im.sprite = LobbyV2.Cut(8); im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 2f;
            im.color = sel ? LobbyV2.Yel : open ? LobbyV2.Btn : LobbyV2.Hex(0x161b26, 0.9f);
            var b = chip.GetComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() =>
            {
                Sfx.Play("click");
                if (open) { Customize.TitleId = it.id; _styleHint = ""; } else _styleHint = "«" + Customize.Name(it) + "»: " + Customize.Hint(it);
                Rebuild();
            });
            var t = Label(chip.transform, Customize.Name(it), 22, sel ? LobbyV2.Ink : open ? LobbyV2.Txt : LobbyV2.Hex(0x5d6578), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(236, 48));
            t.font = sel ? LobbyV2.HeavyI : LobbyV2.Bold;
            while (t.fontSize > 14 && t.preferredWidth > 232f) t.fontSize--;
        }

        if (instant) { _sheetA = 1f; _sheetCg.alpha = 1f; _sheetCard.anchoredPosition = Vector2.zero; }
        else { _sheetA = 0f; _sheetCg.alpha = 0f; }
        SheetTick();
    }

    void Section(Transform p, string s, Vector2 pos)
    {
        var t = Label(p, s, 24, LobbyV2.Mut, TextAnchor.MiddleLeft, new Vector2(pos.x + 300, pos.y), new Vector2(600, 32), new Vector2(0, 1));
        t.font = LobbyV2.HeavyI;
    }

    /// square pick tile (selected = yellow frame); returns its transform for the content
    RectTransform Tile(Transform p, Vector2 centre, float size, bool sel, bool open, System.Action onPick)
    {
        var g = UI("Tile", p, typeof(Image), typeof(Button));
        var r = Place(g, new Vector2(0, 1), centre, new Vector2(size, size));
        var im = g.GetComponent<Image>(); im.sprite = LobbyV2.Cut(8); im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 2f;
        im.color = sel ? LobbyV2.Yel : open ? LobbyV2.Btn : LobbyV2.Hex(0x161b26, 0.9f);
        var b = g.GetComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { Sfx.Play("click"); onPick(); });
        g.AddComponent<ButtonHover>();
        if (sel)
        {   // inner dark plate so the yellow reads as a border
            var inner = UI("In", g.transform, typeof(Image)); Fill(RT(inner)); RT(inner).offsetMin = new Vector2(5, 5); RT(inner).offsetMax = new Vector2(-5, -5);
            var ii = inner.GetComponent<Image>(); ii.sprite = LobbyV2.Cut(6); ii.type = Image.Type.Sliced; ii.pixelsPerUnitMultiplier = 2f; ii.color = LobbyV2.Btn; ii.raycastTarget = false;
        }
        return r;
    }
}
