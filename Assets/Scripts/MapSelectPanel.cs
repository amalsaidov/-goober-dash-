using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// "CHOOSE A MAP" screen between PLAY and difficulty. Cards show a mini preview drawn from the map's
/// own blocks. Map list = classic track + built-in maps + the player's maps (via Repos.Maps, so it
/// will list backend maps once that repository is remote).
public class MapSelectPanel : MonoBehaviour
{
    static MapSelectPanel _inst;
    GameObject _root;
    RectTransform _content;

    public static void Show()
    {
        if (_inst == null)
        {
            var canvas = GameObject.Find("GameCanvas");
            if (canvas == null) { Fallback(); return; }
            _inst = new GameObject("MapSelectPanel", typeof(RectTransform)).AddComponent<MapSelectPanel>();
            _inst.transform.SetParent(canvas.transform, false);
            _inst.Build();
        }
        _inst.Populate();
        if (MenuAnimator.Instance != null) MenuAnimator.Instance.PanelIn(_inst._root); else _inst._root.SetActive(true);   // U62 same transition
        _inst.transform.SetAsLastSibling();
        UIManager.Instance?.HideMainMenu();
    }

    static void Fallback() { UIManager.Instance?.HideMainMenu(); UIManager.Instance?.ShowDifficultyPanel(); }

    static RectTransform RT(GameObject g) => g.GetComponent<RectTransform>();
    static GameObject UI(string n, Transform p, params Type[] t)
    {
        var l = new List<Type> { typeof(RectTransform) }; l.AddRange(t);
        var g = new GameObject(n, l.ToArray()); g.transform.SetParent(p, false); return g;
    }
    // U53: RU for the static labels (live switch via LocalizedText pair mode)
    static readonly System.Collections.Generic.Dictionary<string, string> RU = new System.Collections.Generic.Dictionary<string, string> {
        { "CHOOSE A MAP", "ВЫБЕРИ КАРТУ" },
        { "Bots learn every map on their own", "Боты сами учат каждую карту" },
        { "BACK", "НАЗАД" },
        { "SELECTED", "ВЫБРАНА" },
        { "PLAY", "ИГРАТЬ" },
        { "THE ORIGINAL\nNIGHT TOWN RUN", "ТОТ САМЫЙ\nНОЧНОЙ ГОРОД" },
        { "YOUR MAP", "ТВОЯ КАРТА" } };
    static string L(string en, string ru) => LobbyV2.Ru ? ru : en;
    static Text Label(Transform p, string s, int size, Color c, TextAnchor a)
    {
        var t = UI("T", p, typeof(Text)).GetComponent<Text>();
        t.font = UIKit.Font(); t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false; t.fontStyle = FontStyle.Italic; if (s != null && RU.TryGetValue(s, out var ru)) LocalizedText.Pair(t, s, ru);   // U53
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }

    void Build()
    {
        var rt = RT(gameObject); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        _root = gameObject;
        var scrim = gameObject.AddComponent<Image>(); scrim.color = UIKit.Scrim;

        var title = Label(transform, "CHOOSE A MAP", 72, UIKit.Cream, TextAnchor.MiddleCenter); UIKit.Title(title);
        var trt = RT(title.gameObject); trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f); trt.anchoredPosition = new Vector2(0, -95); trt.sizeDelta = new Vector2(1200, 100);
        var sub = Label(transform, "Bots learn every map on their own", 28, UIKit.Muted, TextAnchor.MiddleCenter);
        var srt = RT(sub.gameObject); srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 1f); srt.anchoredPosition = new Vector2(0, -160); srt.sizeDelta = new Vector2(1200, 40);

        // back
        var back = UI("Back", transform, typeof(Image), typeof(Button));
        var brt = RT(back); brt.anchorMin = brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 1); brt.anchoredPosition = new Vector2(40, -40); brt.sizeDelta = new Vector2(200, 80);
        var bl = Label(back.transform, "BACK", 32, UIKit.Cream, TextAnchor.MiddleCenter); var blr = RT(bl.gameObject); blr.anchorMin = Vector2.zero; blr.anchorMax = Vector2.one; blr.offsetMin = blr.offsetMax = Vector2.zero;
        UIKit.StyleButton(back, false);
        foreach (var o in back.GetComponents<Shadow>()) Destroy(o);
        var bimg = back.GetComponent<Image>(); var bsp = Spr("hud_chip"); if (bsp) { bimg.sprite = bsp; bimg.type = Image.Type.Simple; bimg.color = Color.white; }
        var bfill = back.transform.Find("Fill")?.GetComponent<Image>(); if (bfill) bfill.color = new Color(1, 1, 1, 0.001f);   // keep as tap target, invisible
        back.GetComponent<Button>().onClick.AddListener(() => { if (MenuAnimator.Instance != null) MenuAnimator.Instance.PanelOut(_root); else _root.SetActive(false); UIManager.Instance?.ShowMainMenu(); });

        // task 58: BUILD YOUR OWN → the map editor (top-right, mirrors BACK)
        var build = UI("Build", transform, typeof(Image), typeof(Button));
        var bdr = RT(build); bdr.anchorMin = bdr.anchorMax = new Vector2(1, 1); bdr.pivot = new Vector2(1, 1); bdr.anchoredPosition = new Vector2(-40, -40); bdr.sizeDelta = new Vector2(300, 80);
        var bdl = Label(build.transform, L("BUILD A MAP", "СВОЯ КАРТА"), 30, UIKit.Ink, TextAnchor.MiddleCenter); var bdlr = RT(bdl.gameObject); bdlr.anchorMin = Vector2.zero; bdlr.anchorMax = Vector2.one; bdlr.offsetMin = bdlr.offsetMax = Vector2.zero;
        UIKit.StyleButton(build, true);
        build.GetComponent<Button>().onClick.AddListener(EditorDeepLink.Open);

        // horizontal scroller
        var view = UI("View", transform, typeof(Image), typeof(Mask), typeof(ScrollRect));
        var vrt = RT(view); vrt.anchorMin = new Vector2(0, 0); vrt.anchorMax = new Vector2(1, 1); vrt.offsetMin = new Vector2(40, 60); vrt.offsetMax = new Vector2(-40, -210);
        view.GetComponent<Image>().color = new Color(1, 1, 1, 0.003f); view.GetComponent<Mask>().showMaskGraphic = false;
        var content = UI("Content", view.transform, typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        _content = RT(content); _content.anchorMin = new Vector2(0, 0); _content.anchorMax = new Vector2(0, 1); _content.pivot = new Vector2(0, 0.5f); _content.offsetMin = _content.offsetMax = Vector2.zero;
        var hl = content.GetComponent<HorizontalLayoutGroup>(); hl.spacing = 34; hl.padding = new RectOffset(20, 20, 20, 20); hl.childAlignment = TextAnchor.MiddleLeft; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
        content.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = view.GetComponent<ScrollRect>(); sr.content = _content; sr.horizontal = true; sr.vertical = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40;
    }

    /// Center the cards when they all fit; otherwise start at the left so the row scrolls.
    System.Collections.IEnumerator CenterRow()
    {
        yield return null;
        var hl = _content.GetComponent<HorizontalLayoutGroup>(); if (hl == null) yield break;
        hl.padding.left = 20; LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
        float vw = ((RectTransform)_content.parent).rect.width, cw = LayoutUtility.GetPreferredWidth(_content);
        hl.padding.left = (int)Mathf.Max(20f, 20f + (vw - cw) / 2f);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
    }

    void Populate()
    {
        StartCoroutine(CenterRow());
        for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
        var green = new Color(0.30f, 0.85f, 0.45f); var blue = new Color(0.45f, 0.75f, 1f); var orange = new Color(1f, 0.6f, 0.2f); var red = new Color(1f, 0.35f, 0.35f); var pink = new Color(1f, 0.45f, 0.7f);

        var purple = new Color(0.75f, 0.4f, 1f);
        // KRIS 21:28: every new map in one place — tap a card = play it now with bots (PLAY keeps rotating them)
        string next = DefaultLevels.NextPlayTrial(false);
        foreach (var id in DefaultLevels.PICKER)
        {
            var lv = DefaultLevels.Trial(id); if (lv == null) continue;
            var col = id == "E" ? purple : id == "H" || id == "M" ? pink : id == "F" ? orange : id == "O" || id == "S" ? blue : id == "C" ? red : green;
            Card(RoundPath.MapTitle(lv.name), id == "E" ? L("CROWN BRAWL", "СХВАТКА ЗА КОРОНЫ") : id == "H" ? L("MAIN MAP  ·  RACE", "ГЛАВНАЯ  ·  ЗАБЕГ") : L("RACE  ·  BOTS", "ЗАБЕГ  ·  БОТЫ"), col, lv, null, id, id == next);
        }

        Repos.Maps.List(list =>
        {
            foreach (var m in list)
            {
                string id = m.id;
                Repos.Maps.Get(id, lvl => { if (lvl != null && LevelValidator.CanPublish(lvl, out _)) Card(m.name, "YOUR MAP", UIKit.Cream, lvl, null); });
            }
        });
        _content.anchoredPosition = Vector2.zero;
    }

    static string Clock(float s) => $"{(int)(s / 60f)}:{(s % 60f):00.0}";
    /// "NORMAL · PAR 1:02 · BEST 0:58.3 GOLD" — par from BotSim, best from your saved ghost run.
    static string CardTag(DefaultLevels.ParkourMap m)
    {
        string tag = LobbyV2.Ru ? new[] { "ЛЕГКО", "СРЕДНЕ", "СЛОЖНО", "БЕЗУМИЕ" }[(int)m.diff] : m.diff.ToString().ToUpperInvariant();
        float par = m.level.parSeconds;
        if (par <= 0f) return tag + "  ~" + Mathf.RoundToInt(MapGen.EstimateSeconds(m.level) / 60f + 0.4f) + L(" MIN", " МИН");
        tag += L("  ·  PAR ", "  ·  ЦЕЛЬ ") + Clock(par).Replace(".0", "");
        float best = PlayerPrefs.GetFloat("ghost_" + m.level.name + "_t", 0f);
        if (best > 0f && best < 1e8f)
        {
            string medal = best <= par ? L("GOLD", "ЗОЛОТО") : best <= par * 1.15f ? L("SILVER", "СЕРЕБРО") : best <= par * 1.4f ? L("BRONZE", "БРОНЗА") : "";
            tag += L("\nBEST ", "\nЛУЧШЕЕ ") + Clock(best) + (medal.Length > 0 ? "  " + medal : "");
        }
        return tag;
    }

    static Sprite _sCard, _sPara, _sSel, _sChip;
    static Sprite Spr(string n)
    {
        var t = Resources.Load<Texture2D>("UI/" + n);
        return t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f) : null;
    }
    static void Use(Image im, Sprite sp) { if (im != null && sp != null) { im.sprite = sp; im.type = Image.Type.Simple; } }

    void Card(string name, string tag, Color accent, LevelData level, Action extra, string trialId = null, bool isNext = false)
    {
        if (_sCard == null) { _sCard = Spr("hud_herocard"); _sPara = Spr("hud_swatch"); _sSel = Spr("hud_sel"); _sChip = Spr("hud_chip"); }
        bool current = trialId != null ? isNext : CustomMapRace.Current == null ? level == null : (level != null && CustomMapRace.Current.name == level.name);
        var card = UI("Card_" + name, _content, typeof(Image), typeof(Button), typeof(LayoutElement));
        var le = card.GetComponent<LayoutElement>(); le.preferredWidth = 420; le.preferredHeight = 560;
        UIKit.Rounded(card.GetComponent<Image>(), current ? UIKit.Pink : new Color(accent.r, accent.g, accent.b, 0.55f));
        var fill = UIKit.Inset(card.transform, "Fill", UIKit.Glass, current ? 6f : 3f);
        card.GetComponent<Button>().targetGraphic = fill;
        // racing-HUD look (matches lobby/HEROES): chamfered card, dark fill
        Use(card.GetComponent<Image>(), _sCard); Use(fill, _sCard); fill.color = new Color(0.06f, 0.04f, 0.10f, 0.92f);
        if (!current) card.GetComponent<Image>().color = new Color(0.55f, 0.5f, 0.65f, 0.45f);

        // preview window
        var prev = UI("Preview", card.transform, typeof(Image), typeof(Mask));
        var prt = RT(prev); prt.anchorMin = new Vector2(0, 1); prt.anchorMax = new Vector2(1, 1); prt.pivot = new Vector2(0.5f, 1); prt.offsetMin = new Vector2(22, -300); prt.offsetMax = new Vector2(-22, -22);
        UIKit.Rounded(prev.GetComponent<Image>(), new Color(0.05f, 0.07f, 0.20f, 1f));
        DrawPreview(prev.transform, level, new Vector2(376, 278), accent);

        var nm = Label(card.transform, name.ToUpperInvariant(), 34, UIKit.Cream, TextAnchor.MiddleLeft);
        var nrt = RT(nm.gameObject); nrt.anchorMin = nrt.anchorMax = new Vector2(0, 1); nrt.pivot = new Vector2(0, 1); nrt.anchoredPosition = new Vector2(28, -320); nrt.sizeDelta = new Vector2(370, 48);
        nm.horizontalOverflow = HorizontalWrapMode.Wrap; nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 20; nm.resizeTextMaxSize = 34;

        var chip = UI("Tag", card.transform, typeof(Image));
        var crt = RT(chip); crt.anchorMin = crt.anchorMax = new Vector2(0, 1); crt.pivot = new Vector2(0, 1); crt.anchoredPosition = new Vector2(28, -378); crt.sizeDelta = new Vector2(tag.Contains("\n") ? 360 : (tag.Length > 16 ? 330 : 230), tag.Contains("\n") ? 70 : 44);
        UIKit.Rounded(chip.GetComponent<Image>(), new Color(accent.r, accent.g, accent.b, 0.25f));
        if (!tag.Contains("\n")) Use(chip.GetComponent<Image>(), _sPara);
        var ct = Label(chip.transform, tag, 22, accent, TextAnchor.MiddleCenter); ct.resizeTextForBestFit = true; ct.resizeTextMinSize = 14; ct.resizeTextMaxSize = 22; var ctr = RT(ct.gameObject); ctr.anchorMin = Vector2.zero; ctr.anchorMax = Vector2.one; ctr.offsetMin = ctr.offsetMax = Vector2.zero;

        // slanted pink "PLAY" chip at the bottom (like the lobby's PLAY)
        var pl = UI("PlayChip", card.transform, typeof(Image)); pl.GetComponent<Image>().raycastTarget = false;
        var plr = RT(pl); plr.anchorMin = plr.anchorMax = new Vector2(0.5f, 0); plr.pivot = new Vector2(0.5f, 0); plr.anchoredPosition = new Vector2(0, 16); plr.sizeDelta = new Vector2(250, 56);
        Use(pl.GetComponent<Image>(), _sSel); pl.GetComponent<Image>().color = current ? Color.white : new Color(1, 1, 1, 0.85f);
        var go = Label(pl.transform, trialId != null ? "PLAY" : current ? "SELECTED" : "PLAY", 28, Color.white, TextAnchor.MiddleCenter);
        var grt = RT(go.gameObject); grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.offsetMin = grt.offsetMax = Vector2.zero;

        // KRIS 21:36: your stars for this map + tap to rate (own button, the card itself still plays)
        if (level != null && !string.IsNullOrEmpty(level.name)) MapRating.CardRow(card.transform, level.name, new Vector2(28, -430), 364);

        if (trialId != null)
        {
            card.GetComponent<Button>().onClick.AddListener(() =>
            {
                Debug.Log("[MapPick] " + trialId + " " + level.name);
                DefaultLevels.PickedTrial = trialId;
                _root.SetActive(false);
                MainMenuManager.QuickRace();
            });
            return;
        }
        card.GetComponent<Button>().onClick.AddListener(() =>
        {
            DefaultLevels.SetShow = false;
            CustomMapRace.Apply(level);
            if (level != null) PlayerPrefs.SetString("last_map", level.name);
            _root.SetActive(false);
            UIManager.Instance?.ShowDifficultyPanel();
        });
    }

    static Color BlockCol(BlockType t, Color accent)
    {
        switch (t)
        {
            case BlockType.Kill: return new Color(0.9f, 0.2f, 0.25f, 0.35f);
            case BlockType.Bounce: return new Color(1f, 0.85f, 0.2f);
            case BlockType.Speed: return new Color(0.3f, 0.95f, 0.5f);
            case BlockType.Finish: return new Color(1f, 0.85f, 0.3f);
            case BlockType.Checkpoint: return new Color(0.5f, 0.8f, 1f, 0.6f);
            case BlockType.MovingH: case BlockType.MovingV: return new Color(1f, 0.55f, 0.75f);
            default: return Color.Lerp(new Color(0.42f, 0.36f, 0.58f), accent, 0.25f);   // soft stone, not glaring white
        }
    }

    public static void DrawPreview(Transform parent, LevelData level, Vector2 size, Color accent)
    {
        if (level == null || level.blocks == null || level.blocks.Count == 0)
        {
            var t = Label(parent, "THE ORIGINAL\nNIGHT TOWN RUN", 30, UIKit.Cream, TextAnchor.MiddleCenter);
            var r = RT(t.gameObject); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var bg = Resources.Load<Texture2D>("Backgrounds/night_town");
            if (bg != null) { var ri = UI("Bg", parent, typeof(RawImage)).GetComponent<RawImage>(); ri.texture = bg; ri.raycastTarget = false; var br = RT(ri.gameObject); br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero; ri.transform.SetAsFirstSibling(); }
            return;
        }
        // built-in maps have a real rendered thumbnail (ShotTest frame) — far nicer than the block silhouette
        var thumb = Resources.Load<Texture2D>("UI/mapthumb_" + (level.name ?? "").ToLowerInvariant().Replace(" ", ""));
        if (thumb != null)
        {
            var ti = UI("Thumb", parent, typeof(RawImage)).GetComponent<RawImage>(); ti.texture = thumb; ti.raycastTarget = false;
            var tr = RT(ti.gameObject); tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            return;
        }
        {
            var ri = UI("Thumb", parent, typeof(RawImage)).GetComponent<RawImage>(); ri.texture = RenderThumb(level, accent); ri.raycastTarget = false;
            var rr = RT(ri.gameObject); rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            return;
        }
    }

    static readonly Dictionary<string, Texture2D> _thumbs = new Dictionary<string, Texture2D>();
    static Color ThemeSky(string theme, bool top)
    {
        switch (theme)
        {
            case "dawn": return top ? new Color(0.98f, 0.72f, 0.55f) : new Color(1f, 0.88f, 0.70f);
            case "sunset": return top ? new Color(0.55f, 0.25f, 0.45f) : new Color(0.98f, 0.55f, 0.35f);
            case "oni": return top ? new Color(0.20f, 0.05f, 0.06f) : new Color(0.55f, 0.15f, 0.08f);
            case "mist": return top ? new Color(0.35f, 0.45f, 0.55f) : new Color(0.62f, 0.72f, 0.78f);
            default: return top ? new Color(0.05f, 0.06f, 0.18f) : new Color(0.22f, 0.15f, 0.38f);
        }
    }
    /// the whole map drawn into one small texture (sky gradient by theme + blocks by type)
    static Texture2D RenderThumb(LevelData level, Color accent)
    {
        string key = level.name ?? "";
        if (_thumbs.TryGetValue(key, out var have) && have != null) return have;
        const int W = 384, H = 280;
        var px = new Color32[W * H];
        Color top = ThemeSky(level.theme, true), bot = ThemeSky(level.theme, false);
        for (int y = 0; y < H; y++) { Color32 c = Color.Lerp(bot, top, y / (float)(H - 1)); for (int x = 0; x < W; x++) px[y * W + x] = c; }
        float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
        foreach (var b in level.blocks)
        {
            if (b.Type == BlockType.Kill || b.Type == BlockType.Checkpoint || (int)b.Type == 43) continue;
            x0 = Mathf.Min(x0, b.x - b.w / 2); x1 = Mathf.Max(x1, b.x + b.w / 2);
            y0 = Mathf.Min(y0, b.y - b.h / 2); y1 = Mathf.Max(y1, b.y + b.h / 2);
        }
        if (x1 <= x0) { x0 = 0; x1 = 1; y0 = 0; y1 = 1; }
        float sc = Mathf.Min((W - 16) / Mathf.Max(1, x1 - x0), (H - 16) / Mathf.Max(1, y1 - y0));
        float ox = W / 2f - (x0 + x1) / 2f * sc, oy = H / 2f - (y0 + y1) / 2f * sc;
        bool light = level.theme == "dawn" || level.theme == "mist";
        Color stone = light ? new Color(0.36f, 0.22f, 0.22f) : Color.Lerp(new Color(0.55f, 0.50f, 0.70f), accent, 0.25f);
        void Rect(float cx, float cy, float w, float h, Color32 c)
        {
            int ax = Mathf.Clamp(Mathf.FloorToInt(ox + (cx - w / 2) * sc), 0, W - 1), bx = Mathf.Clamp(Mathf.CeilToInt(ox + (cx + w / 2) * sc), ax + 1, W);
            int ay = Mathf.Clamp(Mathf.FloorToInt(oy + (cy - h / 2) * sc), 0, H - 1), by = Mathf.Clamp(Mathf.CeilToInt(oy + (cy + h / 2) * sc), ay + 1, H);
            for (int y = ay; y < by; y++) for (int x = ax; x < bx; x++) px[y * W + x] = c;
        }
        foreach (var b in level.blocks)
        {
            if (b.Type == BlockType.Checkpoint || (int)b.Type == 43) continue;
            Color c = b.Type == BlockType.Kill ? new Color(0.9f, 0.2f, 0.25f) : BlockCol(b.Type, accent);
            if (b.Type == BlockType.Ground || b.Type == BlockType.Platform) c = stone;
            c.a = 1f;
            if (b.Type == BlockType.Kill && b.w * b.h > 60f) continue;   // big kill floors would paint the whole sky red
            Rect(b.x, b.y, b.w, b.h, c);
        }
        Rect(level.startX, level.startY, 1.2f / sc * 6f, 1.6f / sc * 6f, (Color32)UIKit.Pink);
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px); tex.Apply(false, true);
        _thumbs[key] = tex;
        return tex;
    }
}
