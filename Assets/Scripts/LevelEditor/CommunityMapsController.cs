using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// The "Community / Open-source Maps" browser. Lists every map available to the
/// player — built-in maps plus everything in their local library (and anything
/// imported via a share code) — and lets them Play, Edit, Delete, Create new, or
/// Import. Built entirely at runtime (camera + uGUI), so its scene only needs to
/// hold this one component.
///
/// This is the hub of the map engine: the same place you browse player-made maps
/// is the place you create your own. Storage today is local (LevelIO) + share
/// codes passed between players; a networked repository can slot in behind the
/// same Play/Edit/Import actions later.
/// </summary>
public class CommunityMapsController : MonoBehaviour
{
    Font font;
    RectTransform listContent;
    GameObject modalRoot;

    // ── palette (shared Goober Dash design spec) ────────────────────────
    static readonly Color BG      = new Color(0.03f, 0.02f, 0.08f);     // kit night
    static readonly Color CARD    = new Color(0.07f, 0.05f, 0.15f, 0.92f); // kit glass
    static readonly Color RAISED  = new Color(0.106f, 0.153f, 0.259f);  // #1B2742 elevated
    static readonly Color ACCENT  = new Color(0.231f, 0.510f, 0.965f);  // #3B82F6 primary blue
    static readonly Color CYAN    = new Color(0.133f, 0.827f, 0.933f);  // #22D3EE secondary
    static readonly Color GOLD    = new Color(1.000f, 0.780f, 0.051f);  // #FFC70D brand/title
    static readonly Color GREEN   = new Color(0.133f, 0.773f, 0.369f);  // #22C55E play/go
    static readonly Color ORANGE  = new Color(1.000f, 0.549f, 0.153f);  // #FF8C27 create
    static readonly Color RED     = new Color(0.937f, 0.267f, 0.329f);  // #EF4444 back/delete
    static readonly Color TEXT    = new Color(0.96f, 0.92f, 0.79f);     // kit cream
    static readonly Color TEXT2   = new Color(0.72f, 0.66f, 0.82f);     // kit muted lilac
    static readonly Color DIM     = new Color(0.93f, 0.20f, 0.45f);     // kit pink (dividers)

    void Awake()
    {
        font = UIKit.Font();
        InitCamera();
        InitEventSystem();
        BuildUI();
        Populate();
    }

    void InitCamera()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("MapsCamera");
            cam = go.AddComponent<Camera>();
            go.tag = "MainCamera";
        }
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = BG;
    }

    void InitEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }
    }

    // ────────────────────────────────────────────────────────────── UI
    void BuildUI()
    {
        var canvasGO = new GameObject("MapsCanvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();

        // night-town backdrop (matches the main game) + dark scrim over it
        var bgImgGO = new GameObject("BGImage", typeof(RectTransform), typeof(UnityEngine.UI.RawImage), typeof(UnityEngine.UI.AspectRatioFitter));
        bgImgGO.transform.SetParent(canvas.transform, false);
        var bgRt = bgImgGO.GetComponent<RectTransform>();
        bgRt.anchorMin = bgRt.anchorMax = new Vector2(0.5f, 0.5f); bgRt.pivot = new Vector2(0.5f, 0.5f);
        var bgTex = Resources.Load<Texture2D>("Backgrounds/sunset_town");
        var bgRaw = bgImgGO.GetComponent<UnityEngine.UI.RawImage>();
        bgRaw.texture = bgTex; bgRaw.raycastTarget = false;
        var arf = bgImgGO.GetComponent<UnityEngine.UI.AspectRatioFitter>();
        arf.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
        arf.aspectRatio = (bgTex != null && bgTex.height > 0) ? (float)bgTex.width / bgTex.height : 2f;

        // full-screen scrim (lets the town show through, keeps the UI readable)
        Panel(canvas.transform, "BG", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
              new Color(BG.r, BG.g, BG.b, 0.80f));

        // soft raised header band behind the title/action area for depth
        Panel(canvas.transform, "HeaderBand", new Vector2(0, 1), new Vector2(1, 1),
              new Vector2(0, -300), new Vector2(0, 0), new Color(0, 0, 0, 0));

        // screen title (H1, gold, outlined)
        var title = Text(canvas.transform, "COMMUNITY MAPS", 64, TextAnchor.UpperCenter, TEXT);
        UIKit.Title(title);
        var trt = title.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1);
        trt.offsetMin = new Vector2(0, -116); trt.offsetMax = new Vector2(0, -36);

        // subtitle (secondary text)
        var sub = Text(canvas.transform, "Play maps from other players  ·  or build your own", 24,
                       TextAnchor.UpperCenter, TEXT2);
        var srt = sub.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(0, 1); srt.anchorMax = new Vector2(1, 1); srt.pivot = new Vector2(0.5f, 1);
        srt.offsetMin = new Vector2(0, -156); srt.offsetMax = new Vector2(0, -118);

        // top action bar
        var bar = Panel(canvas.transform, "ActionBar", new Vector2(0, 1), new Vector2(1, 1),
                        new Vector2(48, -284), new Vector2(-48, -196), new Color(0, 0, 0, 0));
        float bx = 0;
        bx = BarButton(bar, "+  CREATE NEW", bx, 268, ORANGE, OnCreateNew);
        bx = BarButton(bar, "IMPORT  CODE", bx, 236, ACCENT, ShowImportModal);
        {
            var back = MakeButton(canvas.transform, "\u2039  BACK", new Vector2(190, 76), RED, 30, OnBack);
            var brt = back.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0, 1);
            brt.anchoredPosition = new Vector2(40, -36);
        }

        // thin divider under the header area
        Panel(canvas.transform, "Divider", new Vector2(0, 1), new Vector2(1, 1),
              new Vector2(48, -302), new Vector2(-48, -300), new Color(DIM.r, DIM.g, DIM.b, 0.35f));

        // scrollable list
        BuildScroll(canvas.transform);
    }

    void BuildScroll(Transform parent)
    {
        var scrollGO = Panel(parent, "Scroll", new Vector2(0, 0), new Vector2(1, 1),
                             new Vector2(48, 36), new Vector2(-48, -316), new Color(0, 0, 0, 0));
        var scroll = scrollGO.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 36f;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        // viewport
        var vpGO = Panel(scrollGO.transform, "Viewport", Vector2.zero, Vector2.one,
                         Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
        vpGO.AddComponent<RectMask2D>();
        scroll.viewport = vpGO.GetComponent<RectTransform>();

        // content
        var contentGO = new GameObject("Content", typeof(RectTransform));
        contentGO.transform.SetParent(vpGO.transform, false);
        listContent = contentGO.GetComponent<RectTransform>();
        listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = new Vector2(1, 1);
        listContent.pivot = new Vector2(0.5f, 1);
        listContent.offsetMin = new Vector2(0, 0); listContent.offsetMax = new Vector2(0, 0);
        var vlg = contentGO.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 16; vlg.padding = new RectOffset(4, 16, 8, 16);
        vlg.childControlWidth = true; vlg.childForceExpandWidth = true;
        // childControlHeight MUST be true: rows use full-stretch anchors, so without the
        // group sizing them to their LayoutElement.preferredHeight they blow up to viewport
        // height and overlap at the top-left (the reported "Sakura Sprint" overlap).
        vlg.childControlHeight = true; vlg.childForceExpandHeight = false;
        var fitter = contentGO.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = listContent;
    }

    // ────────────────────────────────────────────────────── populate list
    void Populate()
    {
        if (listContent == null) return;
        for (int i = listContent.childCount - 1; i >= 0; i--)
            Destroy(listContent.GetChild(i).gameObject);

        // built-in map(s)
        AddSectionHeader("FEATURED");
        AddRow("Sakura Sprint", "Built-in  ·  Easy", GREEN, GREEN, true, () => DefaultLevels.Sprint());
        AddRow("The Gauntlet", "Built-in  ·  Hard", new Color(1f,0.55f,0.15f), new Color(1f,0.55f,0.15f), true, () => DefaultLevels.Gauntlet());
        var BLUE2 = new Color(0.45f, 0.75f, 1f); var PINK2 = new Color(1f, 0.45f, 0.7f); var RED2 = new Color(1f, 0.35f, 0.35f);
        AddRow("Moonlit Bridge",   "Built-in  ·  Easy",   GREEN, GREEN, true, () => DefaultLevels.MoonBridge());
        AddRow("Lantern Rooftops", "Built-in  ·  Normal", BLUE2, BLUE2, true, () => DefaultLevels.Rooftops());
        AddRow("Bamboo Drop",      "Built-in  ·  Normal", PINK2, PINK2, true, () => DefaultLevels.BambooDrop());
        AddRow("Shrine Ascent",    "Built-in  ·  Hard",   RED2, RED2, true, () => DefaultLevels.ShrineAscent());

        // player library
        var names = LevelIO.List();
        if (names.Count > 0)
        {
            AddSectionHeader("YOUR  MAPS");
            foreach (var n in names)
            {
                string captured = n;
                AddRow(captured, "Made by you", UIKit.Pink, UIKit.Pink, false, () => LevelIO.Load(captured));
            }
        }
        else
        {
            AddEmptyState();
        }
    }

    void AddSectionHeader(string label)
    {
        var row = Panel(listContent, "Header_" + label, Vector2.zero, Vector2.one,
                        Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
        var le = row.AddComponent<LayoutElement>();
        le.preferredHeight = 48; le.minHeight = 48;

        var t = Text(row.transform, label, 28, TextAnchor.LowerLeft, TEXT2, FontStyle.Bold);
        var rt = t.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(24, 0); rt.offsetMax = new Vector2(-24, -6);
    }

    void AddRow(string title, string meta, Color metaColor, Color stripColor, bool builtIn, Func<LevelData> loader)
    {
        var row = Panel(listContent, "Row_" + title, Vector2.zero, Vector2.one,
                        Vector2.zero, Vector2.zero, new Color(UIKit.Pink.r, UIKit.Pink.g, UIKit.Pink.b, 0.55f));
        UIKit.Rounded(row.GetComponent<Image>(), new Color(UIKit.Pink.r, UIKit.Pink.g, UIKit.Pink.b, 0.55f));
        UIKit.Inset(row.transform, "Fill", CARD, 3f);
        var le = row.AddComponent<LayoutElement>();
        le.preferredHeight = 96; le.minHeight = 96;

        // left accent strip (gold = built-in, cyan = your map)
        var strip = Panel(row.transform, "Strip", new Vector2(0, 0), new Vector2(0, 1),
                          new Vector2(0, 0), new Vector2(7, 0), stripColor);
        strip.GetComponent<RectTransform>().pivot = new Vector2(0, 0.5f);

        // name (bold, primary)
        var name = Text(row.transform, title, 28, TextAnchor.MiddleLeft, TEXT, FontStyle.Bold);
        var nrt = name.GetComponent<RectTransform>();
        nrt.anchorMin = new Vector2(0, 0.5f); nrt.anchorMax = new Vector2(0, 0.5f); nrt.pivot = new Vector2(0, 0.5f);
        nrt.anchoredPosition = new Vector2(32, 16); nrt.sizeDelta = new Vector2(720, 40);

        // meta (small, colored by source)
        var metaT = Text(row.transform, meta, 20, TextAnchor.MiddleLeft,
                         new Color(metaColor.r, metaColor.g, metaColor.b, 0.85f));
        var mrt = metaT.GetComponent<RectTransform>();
        mrt.anchorMin = new Vector2(0, 0.5f); mrt.anchorMax = new Vector2(0, 0.5f); mrt.pivot = new Vector2(0, 0.5f);
        mrt.anchoredPosition = new Vector2(32, -20); mrt.sizeDelta = new Vector2(720, 28);

        // right-aligned action buttons (Play is the primary/green action)
        float rx = -20;
        if (!builtIn)
            rx = RowButton(row, "DELETE", rx, 130, RED, () => { string nm = title; LevelIO.Delete(nm); Populate(); });
        rx = RowButton(row, "EDIT", rx, 130, ACCENT, () =>
        {
            var lvl = loader(); if (lvl == null) return;
            LevelSession.EditingLevel = lvl;
            LevelSession.PlayImmediately = false;
            LevelSession.ReturnScene = "CommunityMaps";
            LoadScene("LevelEditor");
        });
        rx = RowButton(row, "SOLO", rx, 130, GREEN, () =>
        {
            var lvl = loader(); if (lvl == null) return;
            LevelSession.EditingLevel = lvl;
            LevelSession.PlayImmediately = true;
            LevelSession.ReturnScene = "CommunityMaps";
            LoadScene("LevelEditor");
        });
        // RACE = the real game (8 racers, rounds, eliminations) on this map, bots find their own way
        RowButton(row, "RACE", rx, 150, new Color(233/255f, 30/255f, 99/255f), () =>
        {
            var lvl = loader(); if (lvl == null) return;
            if (!LevelValidator.CanPublish(lvl, out string why)) { Debug.LogWarning("[CommunityMaps] " + why); return; }
            LevelSession.LevelToPlay = lvl;
            LoadScene("SampleScene");
        });
    }

    void AddEmptyState()
    {
        var card = Panel(listContent, "Empty", Vector2.zero, Vector2.one,
                         Vector2.zero, Vector2.zero, new Color(CARD.r, CARD.g, CARD.b, 0.75f));
        UIKit.Rounded(card.GetComponent<Image>(), new Color(CARD.r, CARD.g, CARD.b, 0.75f));
        var le = card.AddComponent<LayoutElement>();
        le.preferredHeight = 320; le.minHeight = 320;

        var glyph = Text(card.transform, "", 72, TextAnchor.UpperCenter, GOLD, FontStyle.Bold);   // (★ is not in the kit font)
        var grt = glyph.GetComponent<RectTransform>();
        grt.anchorMin = new Vector2(0, 1); grt.anchorMax = new Vector2(1, 1); grt.pivot = new Vector2(0.5f, 1);
        grt.offsetMin = new Vector2(0, -116); grt.offsetMax = new Vector2(0, -40);

        var head = Text(card.transform, "Your map library is empty", 32, TextAnchor.UpperCenter, TEXT, FontStyle.Bold);
        var hrt = head.GetComponent<RectTransform>();
        hrt.anchorMin = new Vector2(0, 1); hrt.anchorMax = new Vector2(1, 1); hrt.pivot = new Vector2(0.5f, 1);
        hrt.offsetMin = new Vector2(0, -176); hrt.offsetMax = new Vector2(0, -124);

        var body = Text(card.transform,
                        "Tap  +  CREATE NEW  to build your first map,\nor  IMPORT  CODE  to add a friend's.",
                        22, TextAnchor.UpperCenter, TEXT2);
        var brt = body.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0, 1); brt.anchorMax = new Vector2(1, 1); brt.pivot = new Vector2(0.5f, 1);
        brt.offsetMin = new Vector2(40, -270); brt.offsetMax = new Vector2(-40, -186);
    }

    // ────────────────────────────────────────────────────────── actions
    void OnCreateNew()
    {
        LevelSession.EditingLevel = DefaultLevels.Starter();
        LevelSession.PlayImmediately = false;
        LevelSession.ReturnScene = "CommunityMaps";
        LoadScene("LevelEditor");
    }

    void OnBack() => LoadScene("SampleScene");

    void ShowImportModal()
    {
        CloseModal();
        var canvas = GameObject.Find("MapsCanvas");
        if (canvas == null) return;

        modalRoot = Panel(canvas.transform, "Modal", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                          new Color(0, 0, 0, 0.78f));

        var box = Panel(modalRoot.transform, "Box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        Vector2.zero, Vector2.zero, RAISED);
        var brt = box.GetComponent<RectTransform>();
        brt.sizeDelta = new Vector2(920, 360); brt.anchoredPosition = Vector2.zero;

        // gold accent strip along the top of the modal
        Panel(box.transform, "ModalStrip", new Vector2(0, 1), new Vector2(1, 1),
              new Vector2(0, -5), new Vector2(0, 0), UIKit.Pink);

        var hdr = Text(box.transform, "IMPORT  MAP  CODE", 34, TextAnchor.UpperCenter, GOLD, FontStyle.Bold);
        var hrt = hdr.GetComponent<RectTransform>();
        hrt.anchorMin = new Vector2(0, 1); hrt.anchorMax = new Vector2(1, 1); hrt.pivot = new Vector2(0.5f, 1);
        hrt.offsetMin = new Vector2(0, -86); hrt.offsetMax = new Vector2(0, -28);

        var help = Text(box.transform, "Paste a GOOB1 code shared by another player", 20,
                        TextAnchor.UpperCenter, TEXT2);
        var hprt = help.GetComponent<RectTransform>();
        hprt.anchorMin = new Vector2(0, 1); hprt.anchorMax = new Vector2(1, 1); hprt.pivot = new Vector2(0.5f, 1);
        hprt.offsetMin = new Vector2(0, -120); hprt.offsetMax = new Vector2(0, -88);

        var field = MakeInput(box.transform, "Paste GOOB1:... code here");
        var frt = field.GetComponent<RectTransform>();
        frt.anchorMin = new Vector2(0.5f, 0.5f); frt.anchorMax = new Vector2(0.5f, 0.5f); frt.pivot = new Vector2(0.5f, 0.5f);
        frt.sizeDelta = new Vector2(840, 76); frt.anchoredPosition = new Vector2(0, 18);

        RowButtonAt(box.transform, "IMPORT", new Vector2(-160, -128), 220, GREEN, () =>
        {
            var lvl = LevelIO.FromShareCode(field.text);
            if (lvl == null) { hdr.text = "INVALID CODE — try again"; hdr.color = RED; return; }
            if (string.IsNullOrWhiteSpace(lvl.name)) lvl.name = "Imported Map";
            string baseName = lvl.name;
            int k = 2;
            while (LevelIO.Exists(lvl.name)) lvl.name = baseName + " " + (k++);
            LevelIO.Save(lvl, out _);
            CloseModal();
            Populate();
        });
        RowButtonAt(box.transform, "CANCEL", new Vector2(160, -128), 220, RED, CloseModal);
    }

    void CloseModal() { if (modalRoot) Destroy(modalRoot); modalRoot = null; }

    void LoadScene(string sceneName)
    {
        if (Application.CanStreamedLevelBeLoaded(sceneName))
            UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
        else
            Debug.LogWarning("[CommunityMaps] Scene not in Build Settings: " + sceneName +
                             ". Run 'Game > Setup Maps System'.");
    }

    // ───────────────────────────────────────────────────── UI factory
    GameObject Panel(Transform parent, string name, Vector2 aMin, Vector2 aMax,
                     Vector2 offMin, Vector2 offMax, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
        var img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    Text Text(Transform parent, string content, int size, TextAnchor anchor, Color color,
              FontStyle style = FontStyle.Normal)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font; t.text = content; t.fontSize = size; t.alignment = anchor; t.color = color;
        t.fontStyle = style;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    void AddOutline(Text t, Color color, Vector2 distance)
    {
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = color;
        o.effectDistance = distance;
    }

    GameObject MakeButton(Transform parent, string label, Vector2 size, Color color, int fontSize,
                          UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject("Btn_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.GetComponent<RectTransform>().sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.color = color;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.ColorTint;
        var cb = btn.colors;
        cb.normalColor      = Color.white;
        cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f); // subtle hover brighten
        cb.pressedColor     = new Color(0.85f, 0.85f, 0.85f, 1f);
        cb.selectedColor    = Color.white;
        cb.disabledColor    = new Color(0.6f, 0.6f, 0.6f, 0.5f);
        cb.colorMultiplier  = 1f;
        cb.fadeDuration     = 0.1f;
        btn.colors = cb;
        btn.onClick.AddListener(onClick);
        var t = Text(go.transform, label, fontSize, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
        var rt = t.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        UIKit.StyleButton(go, color == ORANGE || color == GREEN);
        return go;
    }

    // left-anchored bar buttons; returns next x
    float BarButton(GameObject bar, string label, float x, float w, Color c, UnityEngine.Events.UnityAction onClick)
    {
        var b = MakeButton(bar.transform, label, new Vector2(w, 80), c, 26, onClick);
        var rt = b.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 0.5f); rt.anchorMax = new Vector2(0, 0.5f); rt.pivot = new Vector2(0, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0);
        return x + w + 18;
    }

    void BarButtonRight(GameObject bar, string label, float w, Color c, UnityEngine.Events.UnityAction onClick)
    {
        var b = MakeButton(bar.transform, label, new Vector2(w, 80), c, 26, onClick);
        var rt = b.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1, 0.5f); rt.anchorMax = new Vector2(1, 0.5f); rt.pivot = new Vector2(1, 0.5f);
        rt.anchoredPosition = new Vector2(0, 0);
    }

    // right-anchored row buttons; returns next x (more negative)
    float RowButton(GameObject row, string label, float x, float w, Color c, UnityEngine.Events.UnityAction onClick)
    {
        var b = MakeButton(row.transform, label, new Vector2(w, 64), c, 24, onClick);
        var rt = b.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1, 0.5f); rt.anchorMax = new Vector2(1, 0.5f); rt.pivot = new Vector2(1, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0);
        return x - w - 14;
    }

    void RowButtonAt(Transform parent, string label, Vector2 pos, float w, Color c, UnityEngine.Events.UnityAction onClick)
    {
        var b = MakeButton(parent, label, new Vector2(w, 64), c, 24, onClick);
        var rt = b.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0); rt.anchorMax = new Vector2(0.5f, 0); rt.pivot = new Vector2(0.5f, 0);
        rt.anchoredPosition = pos;
    }

    InputField MakeInput(Transform parent, string placeholder)
    {
        var go = new GameObject("Input", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = new Color(0.024f, 0.035f, 0.070f);
        var field = go.AddComponent<InputField>();

        var ph = Text(go.transform, placeholder, 22, TextAnchor.MiddleLeft, DIM);
        var phrt = ph.GetComponent<RectTransform>();
        phrt.anchorMin = Vector2.zero; phrt.anchorMax = Vector2.one;
        phrt.offsetMin = new Vector2(18, 0); phrt.offsetMax = new Vector2(-18, 0);

        var txt = Text(go.transform, "", 22, TextAnchor.MiddleLeft, TEXT);
        var txrt = txt.GetComponent<RectTransform>();
        txrt.anchorMin = Vector2.zero; txrt.anchorMax = Vector2.one;
        txrt.offsetMin = new Vector2(18, 0); txrt.offsetMax = new Vector2(-18, 0);

        field.textComponent = txt;
        field.placeholder = ph;
        field.targetGraphic = img;
        return field;
    }
}
