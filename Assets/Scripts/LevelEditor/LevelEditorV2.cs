using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// Task 58 / EDITOR_SPEC M1: the touch-first editor shell — point-based UI (44-pt targets), category rail +
/// parts strip with every BlockType (EditorCatalog), tap = place, drag on empty = draw the part's size,
/// two fingers = pan/pinch, 2-finger tap = undo, 3-finger tap = redo, floating selection bar
/// (SET / FLIP / COPY / DEL), settings sheet with human labels, PLAY = play from the screen centre,
/// hold PLAY = from the start, autosave, open any built-in map as a copy.
public partial class LevelEditorController
{
    // ── point canvas ──────────────────────────────────────────────
    Canvas ui; CanvasScaler uiScaler; float uiScale = 1f;
    GameObject topBar, rail, strip, selBar, sheet, testBar, menuSheet;
    RectTransform stripContent, selBarRT;
    Text titleText, snapText, testTimeText;
    readonly List<(EditorCatalog.Cat? cat, Image img, Text lbl)> railBtns = new List<(EditorCatalog.Cat?, Image, Text)>();
    EditorCatalog.Cat? openCat; bool recentOpen;
    readonly List<BlockType> recent = new List<BlockType>();
    float snapV = 0.5f;
    const float GAME_ORTHO = 7.2f;
    float editOrtho = GAME_ORTHO;
    float testStart;
    Vector3 testSpawn;

    static bool RuLang
    {
        get
        {
            var L = LocalizationManager.Instance;
            if (L != null) return L.Current == LocalizationManager.Lang.Russian;
            return Application.systemLanguage == SystemLanguage.Russian;
        }
    }
    static string T(string en, string ru) => RuLang ? ru : en;
    static string PartName(BlockType t) { var e = EditorCatalog.Get(t); return e == null ? t.ToString() : (RuLang ? e.ru : e.en); }

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern float SE_Dpr();
#endif
    float ComputeScale()
    {
        float d = 1f;
#if UNITY_WEBGL && !UNITY_EDITOR
        try { d = SE_Dpr(); } catch { d = 1f; }
#else
        d = Screen.dpi > 0 ? Screen.dpi / 96f : 1f;
#endif
        if (d <= 0.1f) d = 1f;
        d = Mathf.Min(d, Screen.width / 640f, Screen.height / 340f);   // the canvas is never narrower than 640 pt / lower than 340 pt
        return Mathf.Max(0.5f, d);
    }
    bool Compact => Screen.height / uiScale < 600f;   // phone: the parts strip closes after a pick
    float WorldPerPt => 2f * cam.orthographicSize / Screen.height * uiScale;

    // ══════════════════════════════════════════════════════════════
    //  UI construction
    // ══════════════════════════════════════════════════════════════
    void BuildUIV2()
    {
        var cgo = new GameObject("EditorUI");
        ui = cgo.AddComponent<Canvas>(); ui.renderMode = RenderMode.ScreenSpaceOverlay; ui.sortingOrder = 5;
        uiScaler = cgo.AddComponent<CanvasScaler>(); uiScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        uiScale = ComputeScale(); uiScaler.scaleFactor = uiScale;
        cgo.AddComponent<GraphicRaycaster>();
        if (canvas != null) canvas.sortingOrder = 20;   // legacy modals (save / load / share) above

        string rs = PlayerPrefs.GetString("ed2_recent", "");
        foreach (var s in rs.Split(',')) if (int.TryParse(s, out int v) && EditorCatalog.Get((BlockType)v) != null) recent.Add((BlockType)v);

        // top bar
        topBar = PPanel(ui.transform, "Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -48), Vector2.zero, new Color(0.06f, 0.07f, 0.11f, 0.94f));
        PBtn(topBar.transform, T("BACK", "НАЗАД"), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(72, 40), () => GuardUnsaved(T("Leave the editor?", "Выйти из редактора?"), ExitEditor), UIKit.Raised);
        titleText = PText(topBar.transform, "", 15, UIKit.Cream, TextAnchor.MiddleLeft);
        var trt = titleText.rectTransform; trt.anchorMin = new Vector2(0, 0); trt.anchorMax = new Vector2(1, 1); trt.offsetMin = new Vector2(86, 0); trt.offsetMax = new Vector2(-430, 0);
        titleText.horizontalOverflow = HorizontalWrapMode.Wrap; titleText.resizeTextForBestFit = true; titleText.resizeTextMinSize = 10; titleText.resizeTextMaxSize = 15;
        float x = -6;
        var play = PBtn(topBar.transform, T("PLAY", "ИГРАТЬ"), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(112, 40), null, UIKit.Pink);
        play.GetComponentInChildren<Text>().color = UIKit.Ink;
        var hold = play.gameObject.AddComponent<EditorHoldButton>();
        hold.onTap = () => PlayFromHere(); hold.onHold = () => PlayFromStart();
        x -= 118;
        PBtn(topBar.transform, T("MENU", "МЕНЮ"), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(70, 40), ShowMenuSheet, UIKit.Raised); x -= 76;
        var sb = PBtn(topBar.transform, "", new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(76, 40), CycleSnap, UIKit.Raised); snapText = sb.GetComponentInChildren<Text>(); x -= 82;
        PBtn(topBar.transform, T("REDO", "ПОВТОР"), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(76, 40), Redo, UIKit.Raised); x -= 82;
        PBtn(topBar.transform, T("UNDO", "ОТМЕНА"), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(76, 40), Undo, UIKit.Raised);
        UpdateSnapLabel();

        // left rail: RECENT + 5 categories
        rail = PPanel(ui.transform, "Rail", new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(68, -48), new Color(0.06f, 0.07f, 0.11f, 0.90f));
        var vl = rail.AddComponent<VerticalLayoutGroup>(); vl.padding = new RectOffset(5, 5, 6, 6); vl.spacing = 4; vl.childControlHeight = true; vl.childControlWidth = true; vl.childForceExpandHeight = false; vl.childForceExpandWidth = true;
        AddRailBtn(null, T("RECENT", "НЕДАВН."));
        foreach (EditorCatalog.Cat c in System.Enum.GetValues(typeof(EditorCatalog.Cat))) AddRailBtn(c, EditorCatalog.CatName(c, RuLang));

        // parts strip (bottom)
        strip = PPanel(ui.transform, "Strip", new Vector2(0, 0), new Vector2(1, 0), new Vector2(68, 0), new Vector2(0, 84), new Color(0.06f, 0.07f, 0.11f, 0.94f));
        var view = new GameObject("View", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
        view.transform.SetParent(strip.transform, false);
        var vrt = view.GetComponent<RectTransform>(); vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = new Vector2(4, 4); vrt.offsetMax = new Vector2(-4, -4);
        view.GetComponent<Image>().color = new Color(1, 1, 1, 0.004f); view.GetComponent<Mask>().showMaskGraphic = false;
        var content = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(view.transform, false);
        stripContent = content.GetComponent<RectTransform>(); stripContent.anchorMin = new Vector2(0, 0); stripContent.anchorMax = new Vector2(0, 1); stripContent.pivot = new Vector2(0, 0.5f);
        stripContent.offsetMin = stripContent.offsetMax = Vector2.zero;
        var hl = content.GetComponent<HorizontalLayoutGroup>(); hl.spacing = 6; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false; hl.childAlignment = TextAnchor.MiddleLeft;
        content.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = view.GetComponent<ScrollRect>(); sr.content = stripContent; sr.horizontal = true; sr.vertical = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30;
        OpenCategory(Compact ? (EditorCatalog.Cat?)null : EditorCatalog.Cat.Terrain, !Compact && false);
        if (Compact) strip.SetActive(false);

        // floating selection bar
        selBar = PPanel(ui.transform, "SelBar", new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, Vector2.zero, new Color(0.06f, 0.07f, 0.11f, 0.92f));
        selBarRT = selBar.GetComponent<RectTransform>(); selBarRT.pivot = new Vector2(0.5f, 0f);
        UIKit.Rounded(selBar.GetComponent<Image>(), new Color(0.06f, 0.07f, 0.11f, 0.92f));
        selBar.SetActive(false);

        // test bar (shown only while playing)
        testBar = new GameObject("TestBar", typeof(RectTransform)); testBar.transform.SetParent(ui.transform, false);
        var tbr = testBar.GetComponent<RectTransform>(); tbr.anchorMin = Vector2.zero; tbr.anchorMax = Vector2.one; tbr.offsetMin = tbr.offsetMax = Vector2.zero;
        var stop = PBtn(testBar.transform, T("EDIT", "РЕДАКТ."), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(112, 44), StopTest, UIKit.Pink);
        stop.GetComponentInChildren<Text>().color = UIKit.Ink;
        PBtn(testBar.transform, T("RETRY", "ЗАНОВО"), new Vector2(1, 1), new Vector2(-126, -8), new Vector2(96, 44), RestartTest, UIKit.Raised);
        testTimeText = PText(testBar.transform, "", 18, UIKit.Cream, TextAnchor.MiddleLeft);
        var ttr = testTimeText.rectTransform; ttr.anchorMin = ttr.anchorMax = ttr.pivot = new Vector2(0, 1); ttr.anchoredPosition = new Vector2(12, -10); ttr.sizeDelta = new Vector2(200, 40);
        testBar.SetActive(false);
        RefreshTitle();
    }

    void AddRailBtn(EditorCatalog.Cat? c, string label)
    {
        var go = new GameObject("Rail_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(rail.transform, false);
        var img = UIKit.Rounded(go.GetComponent<Image>(), UIKit.Raised);
        var le = go.GetComponent<LayoutElement>(); le.minHeight = 44; le.preferredHeight = 60;   // phone: shrinks to fit, iPad: stays a 60-pt button
        var t = PText(go.transform, label, 11, UIKit.Cream, TextAnchor.MiddleCenter);
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = new Vector2(2, 0); t.rectTransform.offsetMax = new Vector2(-2, 0);
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 8; t.resizeTextMaxSize = 11;
        // swatch strip of the category colour
        if (c.HasValue)
        {
            var list = EditorCatalog.InCat(c.Value);
            var dot = new GameObject("Dot", typeof(RectTransform), typeof(Image)); dot.transform.SetParent(go.transform, false);
            dot.GetComponent<Image>().color = list.Count > 0 ? list[0].color : Color.white; dot.GetComponent<Image>().raycastTarget = false;
            var dr = dot.GetComponent<RectTransform>(); dr.anchorMin = new Vector2(0.25f, 0); dr.anchorMax = new Vector2(0.75f, 0); dr.offsetMin = new Vector2(0, 4); dr.offsetMax = new Vector2(0, 7);
        }
        go.GetComponent<Button>().onClick.AddListener(() =>
        {
            bool same = c.HasValue ? (openCat == c && !recentOpen) : recentOpen;
            if (same && strip.activeSelf) { strip.SetActive(false); openCat = null; recentOpen = false; HighlightRail(); return; }
            OpenCategory(c, !c.HasValue);
        });
        railBtns.Add((c, img, t));
    }

    void HighlightRail()
    {
        foreach (var r in railBtns)
        {
            bool on = strip != null && strip.activeSelf && (r.cat.HasValue ? (!recentOpen && openCat == r.cat) : recentOpen);
            r.img.color = on ? UIKit.Pink : UIKit.Raised;
            r.lbl.color = on ? UIKit.Ink : UIKit.Cream;
        }
    }

    void OpenCategory(EditorCatalog.Cat? c, bool rec)
    {
        recentOpen = rec; openCat = rec ? null : c;
        for (int i = stripContent.childCount - 1; i >= 0; i--) Destroy(stripContent.GetChild(i).gameObject);
        List<EditorCatalog.Entry> list = new List<EditorCatalog.Entry>();
        if (rec) { foreach (var t in recent) { var e = EditorCatalog.Get(t); if (e != null) list.Add(e); } }
        else if (c.HasValue) list = EditorCatalog.InCat(c.Value);
        if (rec)
        {   // START marker is a pseudo-part, always first in RECENT
            AddStartTile();
        }
        foreach (var e in list) AddTile(e);
        if (rec && list.Count == 0)
        {
            var t = PText(stripContent, T("Parts you use show up here", "Здесь будут последние детали"), 13, UIKit.Muted, TextAnchor.MiddleLeft);
            t.rectTransform.sizeDelta = new Vector2(320, 70);
        }
        stripContent.anchoredPosition = Vector2.zero;
        if (!(c.HasValue || rec)) { strip.SetActive(false); HighlightRail(); return; }
        strip.SetActive(true);
        HighlightRail();
    }

    void AddStartTile()
    {
        var go = TileBase(T("START", "СТАРТ"), tool == Tool.SetStart);
        var ic = new GameObject("Icon", typeof(RectTransform), typeof(Image)); ic.transform.SetParent(go.transform, false);
        ic.GetComponent<Image>().color = new Color(0.2f, 0.9f, 0.4f); ic.GetComponent<Image>().raycastTarget = false;
        var r = ic.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f); r.pivot = new Vector2(0.5f, 1f); r.anchoredPosition = new Vector2(0, -8); r.sizeDelta = new Vector2(16, 26);
        go.GetComponent<Button>().onClick.AddListener(() => { tool = Tool.SetStart; Toast(T("Tap where racers start", "Тапни, где стартуют гонщики")); AfterPick(); });
    }

    GameObject TileBase(string label, bool on)
    {
        var go = new GameObject("Tile_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(stripContent, false);
        go.GetComponent<RectTransform>().sizeDelta = new Vector2(70, 72);
        UIKit.Rounded(go.GetComponent<Image>(), on ? UIKit.Pink : UIKit.Raised);
        var t = PText(go.transform, label, 10, on ? UIKit.Ink : UIKit.Cream, TextAnchor.LowerCenter);
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = new Vector2(2, 3); t.rectTransform.offsetMax = new Vector2(-2, 0);
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 7; t.resizeTextMaxSize = 10;
        return go;
    }

    void AddTile(EditorCatalog.Entry e)
    {
        bool on = tool == Tool.Place && placeType == e.type;
        var go = TileBase(RuLang ? e.ru : e.en, on);
        var ic = new GameObject("Icon", typeof(RectTransform), typeof(Image)); ic.transform.SetParent(go.transform, false);
        var img = ic.GetComponent<Image>(); img.raycastTarget = false;
        var r = ic.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(0, -24);
        Sprite spr = null;
        try
        {
            switch (e.type)
            {
                case BlockType.Saw: case BlockType.SawArm: spr = RuntimeLevelBuilder.SawSprite; break;
                case BlockType.Coin: spr = SakuraCoin.CoinSprite; break;
                case BlockType.Shield: spr = PowerUp.OrbSprite(0); break;
                case BlockType.Boost: spr = PowerUp.OrbSprite(1); break;
            }
        }
        catch { spr = null; }
        if (spr != null) { img.sprite = spr; img.preserveAspect = true; img.color = Color.white; r.sizeDelta = new Vector2(34, 34); }
        else
        {   // proportional swatch of the part's default size
            float k = Mathf.Min(48f / Mathf.Max(0.1f, e.size.x), 32f / Mathf.Max(0.1f, e.size.y));
            r.sizeDelta = new Vector2(Mathf.Clamp(e.size.x * k, 6f, 48f), Mathf.Clamp(e.size.y * k, 5f, 32f));
            img.color = e.color;
        }
        var t = e.type;
        go.GetComponent<Button>().onClick.AddListener(() => { tool = Tool.Place; placeType = t; Toast(T("Tap or drag on the map: ", "Тапни или протяни по карте: ") + PartName(t)); AfterPick(); });
    }

    void AfterPick()
    {
        RefreshTitle();
        if (Compact) { strip.SetActive(false); HighlightRail(); }
        else OpenCategory(openCat, recentOpen);
    }

    void PushRecent(BlockType t)
    {
        recent.Remove(t); recent.Insert(0, t);
        while (recent.Count > 8) recent.RemoveAt(recent.Count - 1);
        var parts = new List<string>(); foreach (var r in recent) parts.Add(((int)r).ToString());
        PlayerPrefs.SetString("ed2_recent", string.Join(",", parts));
    }

    void RefreshTitle()
    {
        if (titleText == null || level == null) return;
        string part = tool == Tool.SetStart ? T("START", "СТАРТ") : PartName(placeType);
        titleText.text = level.name + "  ·  <color=#FFD23A>" + part + "</color>  ·  " + level.blocks.Count;
    }

    void CycleSnap()
    {
        snapV = snapV >= 1f ? 0.25f : snapV >= 0.5f ? 1f : 0.5f;
        grid.snap = snapV; UpdateSnapLabel();
        Toast(T("Snap ", "Шаг ") + snapV.ToString("0.##"));
    }
    void UpdateSnapLabel() { if (snapText) snapText.text = T("GRID ", "ШАГ ") + snapV.ToString("0.##"); }

    // ── selection bar + settings sheet ─────────────────────────────
    int _selBarFor = -2;
    void UpdateSelBar()
    {
        if (selBar == null) return;
        bool valid = _barArmed && !testMode && selected >= 0 && selected < level.blocks.Count && !_moving && op != Op.Resize && op != Op.Draw && menuSheet == null;
        if (!valid) { selBar.SetActive(false); _selBarFor = -2; return; }
        var b = level.blocks[selected];
        if (_selBarFor != selected || selBar.transform.childCount == 0) RebuildSelBar(b);
        // above the object (below it when near the top)
        Vector3 top = cam.WorldToScreenPoint(new Vector3(b.x, b.y + b.h * 0.5f, 0));
        Vector3 bot = cam.WorldToScreenPoint(new Vector3(b.x, b.y - b.h * 0.5f, 0));
        float W = Screen.width / uiScale, H = Screen.height / uiScale;
        Vector2 sz = selBarRT.sizeDelta;
        float px = top.x / uiScale, py = top.y / uiScale + 14f;
        if (py + sz.y > H - 54f) py = bot.y / uiScale - 14f - sz.y;
        float minX = 72f + sz.x * 0.5f, maxX = W - 6f - sz.x * 0.5f;
        px = Mathf.Clamp(px, minX, Mathf.Max(minX, maxX));
        float minY = (strip.activeSelf ? 90f : 6f);
        py = Mathf.Clamp(py, minY, H - 54f - sz.y);
        selBarRT.anchoredPosition = new Vector2(px, py);
        selBar.SetActive(true);
    }

    void RebuildSelBar(BlockData b)
    {
        _selBarFor = selected;
        for (int i = selBar.transform.childCount - 1; i >= 0; i--) Destroy(selBar.transform.GetChild(i).gameObject);
        var e = EditorCatalog.Get(b.Type);
        var items = new List<(string, UnityEngine.Events.UnityAction, Color)>();
        items.Add((T("SET", "НАСТР."), ShowSheet, UIKit.Raised));
        if (e != null && e.flip) items.Add((T("FLIP", "ЗЕРК."), FlipSelected, UIKit.Raised));
        items.Add((T("COPY", "КОПИЯ"), DuplicateSelected, UIKit.Raised));
        items.Add((T("DEL", "УДАЛ."), DeleteSelected, new Color(0.75f, 0.2f, 0.25f)));
        float x = 4;
        foreach (var it in items)
        {
            var btn = PBtn(selBar.transform, it.Item1, new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(60, 44), it.Item2, it.Item3);
            x += 64;
        }
        selBarRT.sizeDelta = new Vector2(x, 52);
    }

    void FlipSelected()
    {
        if (selected < 0 || selected >= level.blocks.Count) return;
        RecordHistory();
        var b = level.blocks[selected];
        b.speed = -(Mathf.Abs(b.speed) < 0.01f ? 1f : b.speed);
        BuildPreview();
        Toast(T("Flipped", "Отзеркалено"));
    }

    void CloseSheet() { if (sheet) Destroy(sheet); sheet = null; }

    void ShowSheet()
    {
        if (selected < 0 || selected >= level.blocks.Count) return;
        CloseSheet();
        var b = level.blocks[selected];
        var e = EditorCatalog.Get(b.Type);
        float W = Screen.width / uiScale;
        float sw = Mathf.Min(320f, W * 0.42f);
        sheet = PPanel(ui.transform, "Sheet", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-sw, 0), new Vector2(0, -48), new Color(0.07f, 0.08f, 0.12f, 0.97f));
        var hdr = PText(sheet.transform, PartName(b.Type), 18, UIKit.Cream, TextAnchor.MiddleLeft);
        hdr.rectTransform.anchorMin = new Vector2(0, 1); hdr.rectTransform.anchorMax = new Vector2(1, 1); hdr.rectTransform.pivot = new Vector2(0, 1);
        hdr.rectTransform.offsetMin = new Vector2(14, -50); hdr.rectTransform.offsetMax = new Vector2(-80, -6);
        PBtn(sheet.transform, "OK", new Vector2(1, 1), new Vector2(-8, -6), new Vector2(64, 44), CloseSheet, UIKit.Pink).GetComponentInChildren<Text>().color = UIKit.Ink;
        float y = -60;
        var rz = e != null ? e.resize : EditorCatalog.Resize.Both;
        int idx = selected;
        if (rz == EditorCatalog.Resize.Both || rz == EditorCatalog.Resize.Width)
            y = SheetRow(y, T("Width", "Ширина"), () => level.blocks[idx].w, v => level.blocks[idx].w = Mathf.Max(snapV, v), snapV, 0.25f, 400f, false);
        if (rz == EditorCatalog.Resize.Both || rz == EditorCatalog.Resize.Height)
            y = SheetRow(y, T("Height", "Высота"), () => level.blocks[idx].h, v => level.blocks[idx].h = Mathf.Max(0.1f, v), snapV, 0.1f, 200f, false);
        if (e != null)
            foreach (var f in e.fields)
            {
                var ff = f;
                y = SheetRow(y, RuLang ? f.ru : f.en,
                    () => ff.prop == 0 ? level.blocks[idx].speed : level.blocks[idx].distance,
                    v => { if (ff.prop == 0) level.blocks[idx].speed = v; else level.blocks[idx].distance = v; },
                    f.step, f.min, f.max, f.keepSign);
            }
        if (e != null && e.flip)
        {
            var fb = PBtn(sheet.transform, T("FLIP DIRECTION", "ЗЕРКАЛО"), new Vector2(0, 1), new Vector2(14, y - 4), new Vector2(sw - 28, 44), FlipSelected, UIKit.Raised);
            fb.GetComponent<RectTransform>().pivot = new Vector2(0, 1);
            y -= 54;
        }
        var pos = PText(sheet.transform, $"x {b.x:0.##}   y {b.y:0.##}", 13, UIKit.Muted, TextAnchor.MiddleLeft);
        pos.rectTransform.anchorMin = pos.rectTransform.anchorMax = pos.rectTransform.pivot = new Vector2(0, 1);
        pos.rectTransform.anchoredPosition = new Vector2(14, y - 4); pos.rectTransform.sizeDelta = new Vector2(sw - 28, 30);
    }

    float SheetRow(float y, string label, System.Func<float> get, System.Action<float> set, float step, float min, float max, bool keepSign)
    {
        float sw = sheet.GetComponent<RectTransform>().rect.width; if (sw < 10) sw = 300;
        var lbl = PText(sheet.transform, label, 13, UIKit.Muted, TextAnchor.MiddleLeft);
        lbl.rectTransform.anchorMin = lbl.rectTransform.anchorMax = lbl.rectTransform.pivot = new Vector2(0, 1);
        lbl.rectTransform.anchoredPosition = new Vector2(14, y); lbl.rectTransform.sizeDelta = new Vector2(sw - 28, 18);
        y -= 20;
        Text val = null;
        System.Action refresh = () => { float v = get(); val.text = (keepSign ? Mathf.Abs(v) : v).ToString("0.##"); };
        System.Action<float> bump = d =>
        {
            RecordHistory();
            float v = get(); float sg = keepSign && v < 0 ? -1f : 1f; float a = keepSign ? Mathf.Abs(v) : v;
            a = Mathf.Clamp(Mathf.Round((a + d) / step) * step, min, max);
            set(sg * a); refresh(); BuildPreview();
        };
        PBtn(sheet.transform, "-", new Vector2(0, 1), new Vector2(14, y), new Vector2(56, 44), () => bump(-step), UIKit.Raised).GetComponent<RectTransform>().pivot = new Vector2(0, 1);
        PBtn(sheet.transform, "+", new Vector2(0, 1), new Vector2(sw - 70, y), new Vector2(56, 44), () => bump(step), UIKit.Raised).GetComponent<RectTransform>().pivot = new Vector2(0, 1);
        val = PText(sheet.transform, "", 20, UIKit.Cream, TextAnchor.MiddleCenter);
        val.rectTransform.anchorMin = val.rectTransform.anchorMax = val.rectTransform.pivot = new Vector2(0, 1);
        val.rectTransform.anchoredPosition = new Vector2(76, y); val.rectTransform.sizeDelta = new Vector2(sw - 152, 44);
        refresh();
        return y - 52;
    }

    // ── MENU sheet: new / open built-in / my maps / save / share / from start ──
    static readonly (string file, string en, string ru)[] BuiltIns =
    {
        ("hanami", "Hanami Festival", "Ханами"), ("pilgrimage", "Sakura Pilgrimage", "Паломничество"), ("castle", "Oni Castle", "Замок они"),
        ("caverns", "Sakura Caverns", "Пещеры"), ("harbor", "Harbor", "Гавань"), ("trial_h", "Hanami Shrine", "Храм ханами"), ("trial_f", "Oni Forge Volcano", "Вулкан-кузница"), ("trial_o", "Snowy Onsen Mountain", "Снежный онсэн"), ("trial_c", "Boulder Mountain", "Валун горы"), ("trial_k", "Mechanism Yard", "Двор механизмов"), ("trial_m", "Hanami Matsuri", "Ханами-мацури"),
        ("trial_b", "Oni Forge", "Кузница они"), ("trial_e", "Flip Courtyard", "Двор-перевёртыш"), ("trial_a", "Tengu Trail", "Тропа тэнгу"),
    };

    void CloseMenuSheet() { if (menuSheet) Destroy(menuSheet); menuSheet = null; }

    void ShowMenuSheet()
    {
        if (menuSheet != null) { CloseMenuSheet(); return; }
        CloseSheet();
        menuSheet = PPanel(ui.transform, "MenuScrim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.55f));
        menuSheet.AddComponent<Button>().onClick.AddListener(CloseMenuSheet);
        float W = Screen.width / uiScale, H = Screen.height / uiScale;
        float cw = Mathf.Min(560f, W - 40f), ch = Mathf.Min(H - 64f, 470f);
        var card = PPanel(menuSheet.transform, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-cw / 2, -ch / 2), new Vector2(cw / 2, ch / 2), new Color(0.07f, 0.08f, 0.12f, 0.98f));
        UIKit.Rounded(card.GetComponent<Image>(), new Color(0.07f, 0.08f, 0.12f, 0.98f));
        card.AddComponent<Button>();   // swallow taps on the card

        var view = new GameObject("View", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
        view.transform.SetParent(card.transform, false);
        var vrt = view.GetComponent<RectTransform>(); vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = new Vector2(10, 10); vrt.offsetMax = new Vector2(-10, -10);
        view.GetComponent<Image>().color = new Color(1, 1, 1, 0.004f); view.GetComponent<Mask>().showMaskGraphic = false;
        var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(view.transform, false);
        var crt = content.GetComponent<RectTransform>(); crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1); crt.offsetMin = crt.offsetMax = Vector2.zero;
        var vl = content.GetComponent<VerticalLayoutGroup>(); vl.spacing = 6; vl.childControlHeight = false; vl.childControlWidth = true; vl.childForceExpandHeight = false; vl.childForceExpandWidth = true;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = view.GetComponent<ScrollRect>(); sr.content = crt; sr.horizontal = false; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30;

        void Hdr(string s) { var t = PText(content.transform, s, 12, UIKit.Muted, TextAnchor.LowerLeft); t.rectTransform.sizeDelta = new Vector2(10, 26); }
        void Row(string s, UnityEngine.Events.UnityAction a, Color c)
        {
            var b = PBtn(content.transform, s, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 46), () => { CloseMenuSheet(); a(); }, c);
            b.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
            var lr = b.GetComponentInChildren<Text>().rectTransform; lr.offsetMin = new Vector2(14, 0);
        }
        Hdr(T("TEST", "ТЕСТ"));
        Row(T("Play from the start", "Играть со старта"), PlayFromStart, UIKit.Raised);
        Hdr(T("MAP", "КАРТА"));
        Row(T("New empty map", "Новая карта"), () => GuardUnsaved(T("Start a new map?", "Начать новую карту?"), () =>
        { level = DefaultLevels.Starter(); level.name = NewName(); selected = -1; history.Clear(); BuildPreview(); FocusCameraOnLevel(); MarkClean(); }), UIKit.Raised);
        Row(T("My saved maps…", "Мои карты…"), ShowLoadModal, UIKit.Raised);
        Row(T("Save as…", "Сохранить как…"), ShowSaveModal, UIKit.Raised);
        Row(T("Share code / import…", "Код карты / импорт…"), ShowShareModal, UIKit.Raised);
        Hdr(T("OPEN A GAME MAP AS A COPY", "ОТКРЫТЬ КАРТУ ИГРЫ КАК КОПИЮ"));
        foreach (var m in BuiltIns)
        {
            var mm = m;
            Row(RuLang ? m.ru : m.en, () => GuardUnsaved(T("Open this map?", "Открыть эту карту?"), () => OpenBuiltIn(mm.file, RuLang ? mm.ru : mm.en)), UIKit.Raised);
        }
        Hdr(" ");
        Row(T("Exit the editor", "Выйти из редактора"), () => GuardUnsaved(T("Leave the editor?", "Выйти из редактора?"), ExitEditor), new Color(0.45f, 0.15f, 0.2f));
    }

    static string NewName() => (RuLang ? "Карта " : "Map ") + System.DateTime.Now.ToString("dd.MM HH:mm");

    void OpenBuiltIn(string file, string title)
    {
        var ta = Resources.Load<TextAsset>("Maps/" + file);
        if (ta == null) { Toast(T("Map not found", "Карта не найдена")); return; }
        var lv = JsonUtility.FromJson<LevelData>(ta.text);
        if (lv == null || lv.blocks == null) return;
        lv.name = title + T(" (copy)", " (копия)");
        level = lv; selected = -1; history.Clear(); BuildPreview(); FocusCameraOnLevel(); MarkClean();
        Toast(T("Opened ", "Открыта ") + title + " · " + lv.blocks.Count);
    }

    // ══════════════════════════════════════════════════════════════
    //  Input
    // ══════════════════════════════════════════════════════════════
    enum Op { None, Empty, Move, Resize, Draw, Pan }
    Op op = Op.None;
    bool _barArmed;   // the floating bar shows only for objects you tapped (not right after placing: it would cover the next tap spot)
    int _prevSelected = -1;
    bool _moving, _wasSelected, _prevOne, _isTouch, _multi, _multiMoved;
    int _multiMax; float _multiStart; Vector2 _multiStartMid; float _multiStartDist;
    Vector2 _p, _downScreen; Vector3 _downWorld;
    GameObject ghost; Text ghostLbl;

    void InputV2()
    {
        if (modalRoot != null || menuSheet != null) return;
        uiScale = uiScaler.scaleFactor;

        var ts = Touchscreen.current;
        int n = 0; Vector2 a = Vector2.zero, b = Vector2.zero;
        if (ts != null)
            foreach (var t in ts.touches)
                if (t.press.isPressed) { if (n == 0) a = t.position.ReadValue(); else if (n == 1) b = t.position.ReadValue(); n++; }

        // ── two or more fingers: pan + pinch; a quick still tap = undo (2) / redo (3)
        if (n >= 2)
        {
            Vector2 mid = (a + b) * 0.5f; float dist = Vector2.Distance(a, b);
            if (!_multi)
            {
                _multi = true; _multiStart = Time.unscaledTime; _multiMax = n; _multiMoved = false; _multiStartMid = mid; _multiStartDist = dist;
                CancelOp(); _prevOne = false; lastPinchDist = -1f;
            }
            _multiMax = Mathf.Max(_multiMax, n);
            if ((mid - _multiStartMid).magnitude > 12f * uiScale || Mathf.Abs(dist - _multiStartDist) > 12f * uiScale) _multiMoved = true;
            if (_multiMoved && lastPinchDist > 0)
            {
                float ratio = lastPinchDist / Mathf.Max(dist, 1f);
                Vector3 wPrev = cam.ScreenToWorldPoint(new Vector3(lastPinchMid.x, lastPinchMid.y, 10f));
                cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * ratio, 3f, 60f);
                Vector3 wNow = cam.ScreenToWorldPoint(new Vector3(mid.x, mid.y, 10f));
                Vector3 d = wPrev - wNow; d.z = 0; cam.transform.position += d;
            }
            lastPinchDist = dist; lastPinchMid = mid;
            return;
        }
        if (_multi)
        {
            if (n == 0)
            {
                if (!_multiMoved && Time.unscaledTime - _multiStart < 0.4f) { if (_multiMax >= 3) Redo(); else Undo(); }
                _multi = false; lastPinchDist = -1f;
            }
            return;   // wait until every finger is up
        }

        // ── one finger or the mouse
        bool down, held, up;
        if (ts != null && (n == 1 || _prevOne))
        {
            _isTouch = true; lastTouchTime = Time.unscaledTime;
            if (n == 1) _p = a;
            held = n == 1; down = held && !_prevOne; up = !held && _prevOne; _prevOne = held;
        }
        else
        {
            if (Mouse.current == null || Time.unscaledTime - lastTouchTime < 0.6f) return;
            _isTouch = false;
            _p = Mouse.current.position.ReadValue();
            down = Mouse.current.leftButton.wasPressedThisFrame; held = Mouse.current.leftButton.isPressed; up = Mouse.current.leftButton.wasReleasedThisFrame;
            MouseView();
        }
        ptrPos = _p;

        if (down)
        {
            if (PointerOverUI(_p)) { op = Op.None; return; }
            CloseSheet();
            _prevSelected = selected;
            _downScreen = _p; _downWorld = ScreenWorld(_p); _moving = false;
            if (tool == Tool.SetStart) { op = Op.None; SetStartAt(_downWorld); return; }
            int h = HandleUnderPointer(_downWorld);
            if (h >= 0) { op = Op.Resize; resizeHandle = h; pendingSnapshot = level.Clone(); pendingDirty = false; return; }
            int hit = HitBlock(_downWorld);
            if (hit >= 0)
            {
                _wasSelected = hit == selected;
                selected = hit; op = Op.Move;
                var bb = level.blocks[hit];
                dragOffset = new Vector3(_downWorld.x - bb.x, _downWorld.y - bb.y, 0);
                pendingSnapshot = level.Clone(); pendingDirty = false;
                UpdateHighlight();
                return;
            }
            op = Op.Empty;
            return;
        }

        if (held && op != Op.None)
        {
            float movedPt = (_p - _downScreen).magnitude / uiScale;
            Vector3 w = ScreenWorld(_p);
            switch (op)
            {
                case Op.Empty:
                    if (movedPt > 9f)
                    {
                        var e = EditorCatalog.Get(placeType);
                        op = (e != null && e.resize == EditorCatalog.Resize.None) ? Op.Pan : Op.Draw;
                    }
                    break;
                case Op.Move:
                    if (!_moving && movedPt > 7f) _moving = true;
                    if (_moving && selected >= 0 && selected < level.blocks.Count)
                    {
                        var bb = level.blocks[selected];
                        float nx = Snap(w.x - dragOffset.x), ny = Snap(w.y - dragOffset.y);
                        if (nx != bb.x || ny != bb.y) pendingDirty = true;
                        bb.x = nx; bb.y = ny;
                        if (selected < blockGOs.Count && blockGOs[selected] != null) MoveGO(selected);
                        highlight.transform.position = new Vector3(bb.x, bb.y, -0.1f);
                        ShowGhostLabel($"x {bb.x:0.##}  y {bb.y:0.##}", _p);
                    }
                    break;
                case Op.Resize:
                    ApplyResizeDrag(resizeHandle, w);
                    if (selected >= 0) { var bb = level.blocks[selected]; ShowGhostLabel($"{bb.w:0.##} × {bb.h:0.##}", _p); }
                    break;
                case Op.Draw:
                    DrawGhost(_downWorld, w);
                    break;
                case Op.Pan:
                {
                    Vector3 prev = ScreenWorld(_panPrev == Vector2.zero ? _downScreen : _panPrev);
                    Vector3 d = prev - w; d.z = 0; cam.transform.position += d;
                    break;
                }
            }
            _panPrev = op == Op.Pan ? _p : Vector2.zero;
        }

        if (up)
        {
            var o = op; op = Op.None; _panPrev = Vector2.zero;
            HideGhost();
            switch (o)
            {
                case Op.Empty: PlaceAt(_downWorld, null); break;
                case Op.Draw: PlaceAt(_downWorld, ScreenWorld(_p)); break;
                case Op.Move:
                    if (!_moving)
                    {
                        if (_wasSelected && _barArmed) { selected = -1; _barArmed = false; UpdateHighlight(); }
                        else _barArmed = true;
                        pendingSnapshot = null; break;
                    }
                    _barArmed = true;
                    CommitDrag();
                    break;
                case Op.Resize: CommitDrag(); break;
            }
            _moving = false;
        }
    }
    Vector2 _panPrev;

    void CommitDrag()
    {
        _dragBaseFor = -1;
        if (pendingDirty && pendingSnapshot != null) history.PushSnapshot(pendingSnapshot);
        pendingSnapshot = null; pendingDirty = false;
        BuildPreview();
    }

    void CancelOp()
    {
        if ((op == Op.Move && _moving) || op == Op.Resize)
        {
            if (pendingSnapshot != null && pendingDirty) { level = pendingSnapshot; BuildPreview(); }
        }
        if (op == Op.Move && !_moving && selected != _prevSelected) { selected = _prevSelected; UpdateHighlight(); }   // a second finger landed: keep the old selection
        pendingSnapshot = null; pendingDirty = false; op = Op.None; _moving = false; HideGhost(); _dragBaseFor = -1;
    }

    void MoveGO(int i)
    {   // live drag preview: shift the block's root (composite parts follow on release)
        var b = level.blocks[i]; var go = blockGOs[i];
        var src = pendingSnapshot != null && i < pendingSnapshot.blocks.Count ? pendingSnapshot.blocks[i] : null;
        if (src == null) { go.transform.position = new Vector3(b.x, b.y, 0); return; }
        if (_dragBase == null || _dragBaseFor != i) { _dragBase = go.transform.position; _dragBaseFor = i; }
        go.transform.position = (Vector3)_dragBase + new Vector3(b.x - src.x, b.y - src.y, 0);
    }
    Vector3? _dragBase; int _dragBaseFor = -1;

    void MouseView()
    {
        var m = Mouse.current; if (m == null) return;
        float sc = m.scroll.ReadValue().y;
        if (Mathf.Abs(sc) > 0.01f && !PointerOverUI(_p))
        {
            Vector3 before = ScreenWorld(_p);
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * (sc > 0 ? 0.9f : 1.1f), 3f, 60f);
            Vector3 after = ScreenWorld(_p);
            cam.transform.position += before - after;
        }
        bool pan = m.rightButton.isPressed || m.middleButton.isPressed;
        if (pan)
        {
            if (panning) { Vector3 d = ScreenWorld(_mousePanLast) - ScreenWorld(_p); d.z = 0; cam.transform.position += d; }
            panning = true; _mousePanLast = _p;
        }
        else panning = false;
    }
    Vector2 _mousePanLast;

    int HitBlock(Vector3 w)
    {
        float pad = 14f * WorldPerPt;
        bool In(BlockData b) => Mathf.Abs(w.x - b.x) <= b.w * 0.5f + pad && Mathf.Abs(w.y - b.y) <= b.h * 0.5f + pad;   // a thin plank is still a 20-pt+ target
        if (selected >= 0 && selected < level.blocks.Count && In(level.blocks[selected])) return selected;
        int best = -1; float ba = float.MaxValue;
        for (int i = 0; i < level.blocks.Count; i++)
        {
            var b = level.blocks[i];
            if (!In(b)) continue;
            float area = Mathf.Max(b.w, 0.3f) * Mathf.Max(b.h, 0.3f);
            if (area < ba) { ba = area; best = i; }
        }
        return best;
    }

    void SetStartAt(Vector3 w)
    {
        RecordHistory();
        level.startX = Snap(w.x); level.startY = Snap(w.y) + 0.7f;
        UpdateStartMarker();
        tool = Tool.Place; RefreshTitle();
        Toast(T("Start moved", "Старт перенесён"));
        ScheduleAutosave();
    }

    void PlaceAt(Vector3 a, Vector3? b)
    {
        if (level.blocks.Count >= LevelValidator.OBJECT_CAP) { Toast(T("Object cap reached", "Лимит объектов")); return; }
        var e = EditorCatalog.Get(placeType);
        Vector2 size = e != null ? e.size : RuntimeLevelBuilder.DefaultSize(placeType);
        float cx = Snap(a.x), cy = Snap(a.y);
        if (b.HasValue && e != null)
        {
            float x0 = Snap(Mathf.Min(a.x, b.Value.x)), x1 = Snap(Mathf.Max(a.x, b.Value.x));
            float y0 = Snap(Mathf.Min(a.y, b.Value.y)), y1 = Snap(Mathf.Max(a.y, b.Value.y));
            bool rw = e.resize == EditorCatalog.Resize.Both || e.resize == EditorCatalog.Resize.Width;
            bool rh = e.resize == EditorCatalog.Resize.Both || e.resize == EditorCatalog.Resize.Height;
            if (rw && x1 - x0 >= snapV) { size.x = x1 - x0; cx = (x0 + x1) * 0.5f; }
            if (rh && y1 - y0 >= snapV) { size.y = y1 - y0; cy = (y0 + y1) * 0.5f; }
            if (!rh) cy = Snap(a.y);
            if (!rw) cx = Snap(a.x);
        }
        RecordHistory();
        var nb = new BlockData(placeType, cx, cy, size.x, size.y);
        if (e != null) { nb.speed = e.speed; nb.distance = e.distance; }
        level.blocks.Add(nb);
        selected = level.blocks.Count - 1; _barArmed = false;
        PushRecent(placeType);
        BuildPreview();
        Toast(PartName(placeType) + $"  {size.x:0.##} × {size.y:0.##}");
    }

    void DrawGhost(Vector3 a, Vector3 b)
    {
        var e = EditorCatalog.Get(placeType);
        if (ghost == null)
        {
            ghost = new GameObject("DrawGhost"); var sr = ghost.AddComponent<SpriteRenderer>(); sr.sprite = MakeQuad(); sr.sortingOrder = 12;
        }
        float x0 = Snap(Mathf.Min(a.x, b.x)), x1 = Snap(Mathf.Max(a.x, b.x)), y0 = Snap(Mathf.Min(a.y, b.y)), y1 = Snap(Mathf.Max(a.y, b.y));
        Vector2 size = e != null ? e.size : new Vector2(2, 1); float cx = Snap(a.x), cy = Snap(a.y);
        bool rw = e == null || e.resize == EditorCatalog.Resize.Both || e.resize == EditorCatalog.Resize.Width;
        bool rh = e == null || e.resize == EditorCatalog.Resize.Both || e.resize == EditorCatalog.Resize.Height;
        if (rw && x1 - x0 >= snapV) { size.x = x1 - x0; cx = (x0 + x1) * 0.5f; }
        if (rh && y1 - y0 >= snapV) { size.y = y1 - y0; cy = (y0 + y1) * 0.5f; }
        var c = e != null ? e.color : Color.white; c.a = 0.55f;
        var gsr = ghost.GetComponent<SpriteRenderer>(); gsr.color = c;
        ghost.transform.position = new Vector3(cx, cy, -0.3f); ghost.transform.localScale = new Vector3(size.x, size.y, 1);
        ghost.SetActive(true);
        ShowGhostLabel($"{size.x:0.##} × {size.y:0.##}", _p);
    }

    void ShowGhostLabel(string s, Vector2 screen)
    {
        if (ghostLbl == null)
        {
            var bg = PPanel(ui.transform, "GhostLbl", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.75f));
            bg.GetComponent<Image>().raycastTarget = false;
            var rt = bg.GetComponent<RectTransform>(); rt.pivot = new Vector2(0.5f, 0); rt.sizeDelta = new Vector2(130, 26);
            ghostLbl = PText(bg.transform, "", 14, UIKit.Pink, TextAnchor.MiddleCenter);
            ghostLbl.rectTransform.anchorMin = Vector2.zero; ghostLbl.rectTransform.anchorMax = Vector2.one; ghostLbl.rectTransform.offsetMin = ghostLbl.rectTransform.offsetMax = Vector2.zero;
        }
        ghostLbl.text = s;
        var prt = ghostLbl.transform.parent.GetComponent<RectTransform>();
        prt.anchoredPosition = new Vector2(screen.x / uiScale, screen.y / uiScale + (_isTouch ? 70f : 24f));   // above the finger
        prt.gameObject.SetActive(true);
    }

    void HideGhost()
    {
        if (ghost) ghost.SetActive(false);
        if (ghostLbl) ghostLbl.transform.parent.gameObject.SetActive(false);
    }

    // ══════════════════════════════════════════════════════════════
    //  Play test
    // ══════════════════════════════════════════════════════════════
    void PlayFromHere()
    {
        if (testMode) return;
        Vector3 c = cam.transform.position;
        BeginTest(null, new Vector2(c.x, c.y));
    }

    void PlayFromStart()
    {
        if (testMode) return;
        BeginTest(level.StartPos, Vector2.zero);
    }

    void BeginTest(Vector3? at, Vector2 here)
    {
        if (level.blocks.Count == 0) { Toast(T("Place something first", "Сначала поставь что-нибудь")); return; }
        bool hasFinish = level.blocks.Exists(bb => bb.Type == BlockType.Finish);
        if (!hasFinish) Toast(T("No finish yet - free play", "Финиша пока нет - свободная игра"));
        editOrtho = cam.orthographicSize;
        _editCamPos = cam.transform.position;
        testMode = true;
        CloseSheet(); CloseMenuSheet(); HideGhost();
        SetEditUI(false);
        if (highlight) highlight.SetActive(false);
        if (startMarker) startMarker.SetActive(false);
        HideHandles();
        grid.show = false;
        Destroy(previewRoot);
        previewRoot = RuntimeLevelBuilder.Build(level, true, "TestLevel");
        Physics2D.SyncTransforms();
        Vector3 spawn = at ?? DropToSurface(here);
        testSpawn = spawn;
        testPlayer = SpawnTestPlayer(spawn);
        cam.orthographicSize = GAME_ORTHO;
        cam.transform.position = new Vector3(spawn.x + 3f, spawn.y + 2f, cam.transform.position.z);
        if (Touchscreen.current != null) { var tc = TouchControlsOverlay.Ensure(); tc.SetVisible(true); tc.SetPauseVisible(false); }
        testStart = Time.time;
        Debug.Log($"[Editor2] play from ({spawn.x:F1},{spawn.y:F1}) blocks={level.blocks.Count}");
    }
    Vector3 _editCamPos;

    Vector3 DropToSurface(Vector2 p)
    {
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(LayerMask.GetMask("Ground"));
        var hits = new RaycastHit2D[4];
        var cols = new Collider2D[4];
        Vector2 o = p;
        for (int i = 0; i < 60 && Physics2D.OverlapPoint(o, filter, cols) > 0; i++) o.y += 0.5f;   // centre inside a solid → climb out
        int n = Physics2D.Raycast(o, Vector2.down, filter, hits, 80f);
        if (n > 0) return new Vector3(hits[0].point.x, hits[0].point.y + 0.75f, 0);
        return level.StartPos;
    }

    void RestartTest()
    {
        if (!testMode || testPlayer == null) return;
        Destroy(testPlayer);
        Destroy(previewRoot);
        previewRoot = RuntimeLevelBuilder.Build(level, true, "TestLevel");
        Physics2D.SyncTransforms();
        testPlayer = SpawnTestPlayer(testSpawn);
        testStart = Time.time;
    }

    void SetEditUI(bool on)
    {
        if (topBar) topBar.SetActive(on);
        if (rail) rail.SetActive(on);
        if (strip) { if (!on) strip.SetActive(false); else if (!Compact) OpenCategory(openCat ?? EditorCatalog.Cat.Terrain, recentOpen); }
        if (selBar && !on) selBar.SetActive(false);
        if (testBar) testBar.SetActive(!on);
        if (!on) HighlightRail();
    }

    void StopTest()
    {
        if (!testMode) return;
        testMode = false;
        TouchControlsOverlay.Instance?.SetVisible(false);
        Vector3 stopAt = testPlayer != null ? testPlayer.transform.position : _editCamPos;
        if (testPlayer) Destroy(testPlayer);
        grid.show = true;
        if (startMarker) startMarker.SetActive(true);
        BuildPreview();
        SetEditUI(true);
        cam.orthographicSize = editOrtho;
        cam.transform.position = new Vector3(stopAt.x, stopAt.y, cam.transform.position.z);   // back to the editor where you stopped
        RefreshTitle();
    }

    void TestTick()
    {
        if (testTimeText) { float t = Time.time - testStart; testTimeText.text = $"{(int)(t / 60)}:{t % 60f:00.0}"; }
    }

    // ══════════════════════════════════════════════════════════════
    //  Autosave + per-frame upkeep
    // ══════════════════════════════════════════════════════════════
    const string AUTOSAVE = "ed2_autosave";
    float _autosaveAt = -1f;
    void ScheduleAutosave() { _autosaveAt = Time.unscaledTime + 1.5f; }

    public static bool HasAutosave => PlayerPrefs.HasKey(AUTOSAVE);
    static LevelData LoadAutosave()
    {
        var s = PlayerPrefs.GetString(AUTOSAVE, "");
        if (string.IsNullOrEmpty(s)) return null;
        try { var l = JsonUtility.FromJson<LevelData>(s); return l != null && l.blocks != null ? l : null; } catch { return null; }
    }

    void UpkeepV2()
    {
        float s = ComputeScale();
        if (uiScaler != null && Mathf.Abs(uiScaler.scaleFactor - s) > 0.01f) { uiScaler.scaleFactor = s; uiScale = s; }
        if (_autosaveAt > 0 && Time.unscaledTime >= _autosaveAt)
        {
            _autosaveAt = -1f;
            try { PlayerPrefs.SetString(AUTOSAVE, JsonUtility.ToJson(level)); PlayerPrefs.Save(); } catch { }
        }
        if (testMode) { TestTick(); return; }
        UpdateSelBar();
    }

    // ── toast (point canvas) ──────────────────────────────────────
    GameObject _toast2; Text _toast2Text; float _toast2Until;
    void Toast(string msg)
    {
        if (ui == null) return;
        if (_toast2 == null)
        {
            _toast2 = PPanel(ui.transform, "Toast2", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.06f, 0.9f));
            UIKit.Rounded(_toast2.GetComponent<Image>(), new Color(0.02f, 0.03f, 0.06f, 0.9f));
            _toast2.GetComponent<Image>().raycastTarget = false;
            var rt = _toast2.GetComponent<RectTransform>(); rt.pivot = new Vector2(0.5f, 1); rt.anchoredPosition = new Vector2(34, -56); rt.sizeDelta = new Vector2(420, 34);
            _toast2Text = PText(_toast2.transform, "", 14, UIKit.Cream, TextAnchor.MiddleCenter);
            _toast2Text.rectTransform.anchorMin = Vector2.zero; _toast2Text.rectTransform.anchorMax = Vector2.one; _toast2Text.rectTransform.offsetMin = new Vector2(10, 0); _toast2Text.rectTransform.offsetMax = new Vector2(-10, 0);
        }
        _toast2Text.text = msg;
        _toast2.transform.SetAsLastSibling();
        _toast2.SetActive(true);
        _toast2Until = Time.unscaledTime + 2.2f;
    }
    void ToastTick() { if (_toast2 && _toast2.activeSelf && Time.unscaledTime > _toast2Until) _toast2.SetActive(false); }

    // ── point-canvas factories ────────────────────────────────────
    GameObject PPanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color col)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = col;
        var rt = go.GetComponent<RectTransform>(); rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
        return go;
    }

    Text PText(Transform parent, string s, int size, Color c, TextAnchor a)
    {
        var go = new GameObject("T", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>(); t.font = font; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = true;
        return t;
    }

    Button PBtn(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, Color col)
    {
        var go = new GameObject("PB_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var img = UIKit.Rounded(go.GetComponent<Image>(), col);
        var btn = go.GetComponent<Button>(); btn.targetGraphic = img;
        if (onClick != null) btn.onClick.AddListener(onClick);
        var rt = go.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
        var t = PText(go.transform, label, 14, UIKit.Cream, TextAnchor.MiddleCenter);
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = new Vector2(3, 0); t.rectTransform.offsetMax = new Vector2(-3, 0);
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 9; t.resizeTextMaxSize = 14;
        return btn;
    }
}

/// PLAY: tap = play from the screen centre, hold 0.6 s = play from the start.
public class EditorHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public System.Action onTap, onHold;
    float _downAt = -1f; bool _fired;
    public void OnPointerDown(PointerEventData e) { _downAt = Time.unscaledTime; _fired = false; }
    public void OnPointerUp(PointerEventData e) { if (_downAt > 0 && !_fired) onTap?.Invoke(); _downAt = -1f; }
    public void OnPointerExit(PointerEventData e) { _downAt = -1f; }
    void Update() { if (_downAt > 0 && !_fired && Time.unscaledTime - _downAt > 0.6f) { _fired = true; _downAt = -1f; onHold?.Invoke(); } }
}
