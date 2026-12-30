using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// D7 (Kris 23.12 16:52 "I want C3e!!!!"): the lobby chrome one-to-one with the approved mockup C3e.png.
/// Every panel is the mockup itself: the C3e overlay HTML (design/hybrid4/src/C.py) sliced by headless Chrome at 2x into
/// pieces (Resources/UI3/<ru|en>/*.png) with the changing values left out; layout.txt holds each piece's and each value's
/// rectangle in mockup px at 1920x1080. Here the pieces are placed at exactly those rectangles (top-left group, top-right
/// group, bottom-right widget, bottom nav whose tile background is a 9-slice of the mockup tile), and the live values
/// (name, avatar, level/XP, coins, gems, friends, event countdown/points, pass level, badges) are drawn on top in the same
/// Fira Sans Condensed faces. Buttons = the pieces themselves (ButtonFeel squeezes them) or invisible hit boxes.
public partial class LobbyV2
{
    const float RW = 1920f, RH = 1080f;
    readonly Dictionary<string, Rect> _P = new Dictionary<string, Rect>(), _R = new Dictionary<string, Rect>(), _T = new Dictionary<string, Rect>();
    string _lang = "ru";

    RawImage _ava, _avaFrame; readonly RawImage[] _frAva = new RawImage[3];
    Text _name, _lvl, _coins, _gems, _frText, _evCap, _evPts, _psTitle, _psPts, _frBadgeT;
    RectTransform _lvlBox, _xpBox, _xpFill, _evFill, _psFill, _friends, _nav;
    RectTransform _test; const float TEST_W = 190f;
    readonly List<RectTransform> _tiles = new List<RectTransform>();
    GameObject _mailBadge, _shopBadge, _passNavBadge, _friendsBadge, _questBadge; Text _questBadgeT;
    static Font XBold => F("ExtraBold");
    static readonly string[] FrDefault = { "athlete", "courier", "flowers" };   // the mockup's three faces

    Texture2D Tx(string n) => Resources.Load<Texture2D>("UI3/" + _lang + "/" + n);

    void LoadLayout()
    {
        _lang = Ru ? "ru" : "en";
        _P.Clear(); _R.Clear(); _T.Clear();
        var ta = Resources.Load<TextAsset>("UI3/" + _lang + "/layout");
        if (ta == null) { Debug.LogError("[LobbyC3e] layout missing"); return; }
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var line in ta.text.Split('\n'))
        {
            var p = line.Trim().Split(' '); if (p.Length < 6) continue;
            var r = new Rect(float.Parse(p[2], inv), float.Parse(p[3], inv), float.Parse(p[4], inv), float.Parse(p[5], inv));
            (p[0] == "P" ? _P : p[0] == "R" ? _R : _T)[p[1]] = r;
        }
    }

    /// A mockup piece at its mockup rectangle, anchored to one corner of the safe area (anchor in 0..1).
    RawImage Piece(Transform parent, string n, Vector2 anchor, bool button = false, Action click = null)
    {
        var r = _P[n];
        var g = button ? Go("C3_" + n, parent, typeof(RawImage), typeof(Button)) : Go("C3_" + n, parent, typeof(RawImage));
        var ri = g.GetComponent<RawImage>(); ri.texture = Tx(n); ri.raycastTarget = button;
        var rt = (RectTransform)g.transform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0, 1); rt.sizeDelta = r.size;
        rt.anchoredPosition = new Vector2(r.x - anchor.x * RW, -(r.y - (1f - anchor.y) * RH));
        if (button) { var b = g.GetComponent<Button>(); b.targetGraphic = ri; b.transition = Selectable.Transition.None; if (click != null) Click(b, click); }
        return ri;
    }
    /// child rectangle r (mockup px) inside piece pn
    static RectTransform Sub(GameObject g, RectTransform piece, Rect pr, Rect r)
    {
        var rt = (RectTransform)g.transform; rt.SetParent(piece, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(r.x - pr.x, -(r.y - pr.y)); rt.sizeDelta = r.size; return rt;
    }
    Text Val(RawImage piece, string pn, string key, Font f, int size, Color c, float maxW, float spacing = 0f, TextAnchor a = TextAnchor.MiddleLeft)
    {
        var t = T(piece.transform, "", size, c, f, a);
        var r = _T[key]; if (a == TextAnchor.MiddleLeft) r.width = maxW; else { float cx = r.center.x; r.width = maxW; r.x = cx - maxW / 2f; }
        Sub(t.gameObject, (RectTransform)piece.transform, _P[pn], r);
        _fit[t] = size;
        if (spacing != 0f) t.gameObject.AddComponent<UILetterSpacing>().spacing = spacing;
        return t;
    }
    readonly Dictionary<Text, int> _fit = new Dictionary<Text, int>();
    /// set a value; shrink the font (never wrap) until it fits the width it has in the mockup
    void Set(Text t, string s)
    {
        if (t.text == s) return;
        t.text = s; int max = _fit.TryGetValue(t, out var m) ? m : t.fontSize; t.fontSize = max;
        float w = t.rectTransform.rect.width;
        while (t.fontSize > max * 0.6f && t.preferredWidth > w) t.fontSize--;
    }
    Image Box(RawImage piece, string pn, Rect r, Color c, string n)
    {
        var g = Go(n, piece.transform, typeof(Image)); var im = g.GetComponent<Image>(); im.color = c; im.raycastTarget = false;
        Sub(g, (RectTransform)piece.transform, _P[pn], r); return im;
    }
    RectTransform Fill(Image track, Color c)
    {
        var f = Go("f", track.transform, typeof(Image)); f.GetComponent<Image>().color = c; f.GetComponent<Image>().raycastTarget = false;
        var fr = (RectTransform)f.transform; fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(0, 1); fr.pivot = new Vector2(0, 0.5f); fr.offsetMin = fr.offsetMax = Vector2.zero;
        return fr;
    }
    RectTransform Hit(RawImage piece, string pn, Rect r, string n, Action a)
    {
        var g = Go(n, piece.transform, typeof(Image), typeof(Button)); var im = g.GetComponent<Image>(); im.color = new Color(0, 0, 0, 0);
        var b = g.GetComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None; Click(b, a);
        return Sub(g, (RectTransform)piece.transform, _P[pn], r);
    }

    RawImage _mw; RectTransform _mwInfo; string _mwSig;
    /// KRIS 12-30 01:03 (+ lobby screenshot): the MODE widget follows the map categories. Entries the arrows step through:
    /// 0 SHOW 32→1 · 1..4 RACE 32 / 16 / 8 / 4 (one race of that size on the next map of that size, MapCatalog) ·
    /// 5 MINI-GAMES / FINALS · 6 TRAINING. Title and chips are live text over a blank cut of the mockup widget (mw_blank):
    /// real player count / minutes / rounds / map of what PLAY starts. Saved as lobby_cat.
    public const int CatShow = 0, CatMini = 5, CatTraining = 6, CatCount = 7;
    static int _catUrl = -1;
    static int LobbyCat
    {
        get
        {
            if (_catUrl == -1)
            {   // review aids ?lcat=0..6 and the older ?lmode=0|1|4
                _catUrl = -2; var u = Application.absoluteURL ?? "";
                int ci = u.IndexOf("lcat="); if (ci >= 0 && ci + 5 < u.Length && int.TryParse(u.Substring(ci + 5, 1), out var lc)) PlayerPrefs.SetInt("lobby_cat", Mathf.Clamp(lc, 0, CatCount - 1));
                int mi = u.IndexOf("lmode="); if (mi >= 0 && mi + 6 < u.Length && int.TryParse(u.Substring(mi + 6, 1), out var lm)) PlayerPrefs.SetInt("lobby_cat", lm == 0 ? 3 : lm == 4 ? CatTraining : CatShow);
            }
            if (!PlayerPrefs.HasKey("lobby_cat"))
            {   // carry the old saved mode over once: quick race (8) → RACE 8, training → TRAINING, else the show
                int m = PlayerPrefs.GetInt("lobby_mode", 1); return m == 0 ? 3 : m == 4 ? CatTraining : CatShow;
            }
            return Mathf.Clamp(PlayerPrefs.GetInt("lobby_cat", 0), 0, CatCount - 1);
        }
    }
    static void SaveCat(int c) { PlayerPrefs.SetInt("lobby_cat", Mathf.Clamp(c, 0, CatCount - 1)); PlayerPrefs.Save(); }
    /// the old three-mode id of the entry (quick 0, elimination 1, training 4) for CHOOSE MODE
    static int LobbyMode { get { int c = LobbyCat; return c == CatShow ? 1 : c == CatTraining ? 4 : 0; } }
    static string CatTitle(int c) => c == CatShow ? L("ELIMINATION SHOW", "ШОУ НА ВЫБЫВАНИЕ") : c == CatMini ? L("MINI-GAMES", "МИНИ-ИГРЫ")
        : c == CatTraining ? L("TRAINING", "ТРЕНИРОВКА") : L("RACE · ", "ЗАБЕГ · ") + MapCatalog.Sizes[c - 1];

    /// design audit D071: one row of three big cells over the baked icon tabs: ‹ previous · ALL MODES (opens CHOOSE MODE) · next ›
    void BuildModeSwitch(RawImage mw)
    {
        var a = _R["tab0"]; var b = _R["tab4"];
        float x0 = a.x - 96f, x1 = b.xMax + 4f, y0 = a.y - 8f, h = a.height + 16f;   // 1442..1856 × 570..634 mockup px
        var row = Go("ModeSwitch", mw.transform);
        Sub(row, mw.rectTransform, _P["mw"], new Rect(x0, y0, x1 - x0, h));
        const float aw = 84f, gap = 6f;
        ModeCell((RectTransform)row.transform, "Prev", 0f, aw, Hex(0x0e1018), () => StepMode(-1), "‹", Txt, 54);
        ModeCell((RectTransform)row.transform, "All", aw + gap, x1 - x0 - 2f * (aw + gap), Yel, () => OpenModes(LobbyMode), L("ALL MODES", "ВСЕ РЕЖИМЫ"), Ink, 30);
        ModeCell((RectTransform)row.transform, "Next", x1 - x0 - aw, aw, Hex(0x0e1018), () => StepMode(1), "›", Txt, 54);
    }
    void ModeCell(RectTransform row, string n, float x, float w, Color c, Action a, string label, Color lc, int fs)
    {
        var p = Panel(row, "MS_" + n, c, 8, true);
        var r = (RectTransform)p.transform; r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 0.5f);
        r.offsetMin = new Vector2(x, 0); r.offsetMax = new Vector2(x + w, 0);
        Click(p.GetComponent<Button>(), a);
        var t = T(p.transform, label, fs, lc, Heavy, TextAnchor.MiddleCenter); Stretch(t.rectTransform, 4, fs > 40 ? 6 : 0, 4, 0);
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = fs;
    }
    void StepMode(int d)
    {
        int c = (LobbyCat + d + CatCount) % CatCount;
        SaveCat(c); ApplyModeWidget();
        Debug.Log("[ModeSwitch] cat=" + c + " " + CatTitle(c));
    }
    void RefreshMapName() { ApplyModeWidget(); }
    /// the row of the catalog the entry's next PLAY starts (null for the show / training)
    static MapCatalog.Row CatNext(int c, bool advance) => c >= 1 && c <= 4 ? MapCatalog.Next(c - 1, advance) : c == CatMini ? MapCatalog.Next(MapCatalog.TabMini, advance) : null;
    /// title + four chips of the saved entry, rebuilt on every change (language, arrows, coming back from a race)
    void ApplyModeWidget()
    {
        if (_mw == null) return;
        int c = LobbyCat;
        { var n0 = CatNext(c, false); string sig = c + "|" + (n0 != null ? n0.id : c == CatShow ? DefaultLevels.NextPlayTrial(false) : "") + "|" + _lang;
          if (sig == _mwSig && _mwInfo != null) return; _mwSig = sig; }   // Refresh polls twice a second: rebuild only on a change
        var blank = Tx("mw_blank"); _mw.texture = blank != null ? blank : Tx("mw");
        if (_mwInfo != null) Destroy(_mwInfo.gameObject);
        _mwInfo = (RectTransform)Go("Info", _mw.transform).transform; Stretch(_mwInfo); _mwInfo.SetSiblingIndex(0);
        var ttl = T(_mwInfo, CatTitle(c), 54, Txt, Heavy, TextAnchor.MiddleLeft); ttl.raycastTarget = false;
        Place(ttl.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(17, -68), new Vector2(566, 68));
        ttl.resizeTextForBestFit = true; ttl.resizeTextMinSize = 30; ttl.resizeTextMaxSize = 54; ttl.horizontalOverflow = HorizontalWrapMode.Wrap; ttl.verticalOverflow = VerticalWrapMode.Truncate;

        var nx = CatNext(c, false);
        string[] ic = { "users", "clock", "flag", "map" }; string[] tx;
        if (c == CatShow)
        {
            var lv = DefaultLevels.Trial(DefaultLevels.NextPlayTrial(false));
            tx = new[] { "32", L("4-6 min", "4-6 мин"), L("4 trials", "4 испытания"), lv != null ? (Ru ? RoundPath.MapTitle(lv.name) : lv.name) : "" };
        }
        else if (c == CatTraining) tx = new[] { L("solo", "соло"), L("no timer", "без таймера"), L("no rewards", "без наград"), L("Ring", "Ринг") };
        else
        {
            int n = c == CatMini ? (nx != null ? nx.def : 4) : MapCatalog.Sizes[c - 1];
            tx = new[] { n.ToString(), nx != null ? MapCatalog.Time(nx.secs) : "", L("1 round", "1 раунд"), nx != null ? Title(MapCatalog.Name(nx)) : L("no maps yet", "карт пока нет") };
        }
        var chips = Go("chips", _mwInfo); Place(chips, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -142), new Vector2(564, 44));
        float cx = 0f; const float maxW = 564f;
        for (int i = 0; i < 4; i++)
        {
            bool map = i == 3;
            var cp = Panel(chips.transform, "c" + i, Hex(0x12111a, 0.96f), 6, map);
            var icn = Icon(cp.transform, ic[i], 22, Yel); Place(icn.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(22, 22));
            var t = T(cp.transform, tx[i], 22, Txt, Bold); t.raycastTarget = false;
            float tw = t.preferredWidth, w = 40 + tw + 12;
            if (map)
            {   // the map chip takes what is left of the row; a long name shrinks, never wraps
                float left = maxW - cx; if (w > left) { w = left; t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = 22; }
                tw = w - 52;
                int cc = c; Click(cp.GetComponent<Button>(), () => { if (cc == CatShow) MapSelectPanel.Show(); else TestMenu.Show(cc == CatTraining ? MapCatalog.TabTraining : cc == CatMini ? MapCatalog.TabMini : cc - 1); });
            }
            Place(t.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(40, 1), new Vector2(tw + 4, 36));
            Place(cp.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(cx, 0), new Vector2(w, 44)); cx += w + 8;
        }
    }
    /// "KAPPA RIVER & WATERFALLS" → "Kappa River & Waterfalls" (final names in the table are caps)
    static string Title(string s)
    {
        if (string.IsNullOrEmpty(s) || s != s.ToUpperInvariant()) return s;
        var ti = System.Globalization.CultureInfo.InvariantCulture.TextInfo; return ti.ToTitleCase(s.ToLowerInvariant());
    }

    void BuildC3e()
    {
        LoadLayout();
        _tiles.Clear();
        var TL = new Vector2(0, 1); var TR = new Vector2(1, 1); var BR = new Vector2(1, 0);

        // ── profile: avatar · name · level badge · XP
        var prof = Piece(_safe, "prof", TL, true, () => ProfilePanel.Show());
        _ava = Go("ava", prof.transform, typeof(RawImage)).GetComponent<RawImage>(); _ava.raycastTarget = false;
        Sub(_ava.gameObject, prof.rectTransform, _P["prof"], _R["av"]);
        _avaFrame = Customize.AddFrame(_ava.transform, "basic"); _avaFrame.gameObject.SetActive(false);   // U9: chosen frame over the mockup's yellow square
        _name = Val(prof, "prof", "nm", Heavy, 36, Txt, 290f);
        var lb = Panel(prof.transform, "Lvl", Yel, 6); _lvlBox = Sub(lb.gameObject, prof.rectTransform, _P["prof"], _R["lvbox"]);
        _lvl = T(lb.transform, "", 22, Ink, XBold, TextAnchor.MiddleCenter);
        var lr = _R["lvbox"]; var tr = _T["lv"]; Stretch(_lvl.rectTransform, 0, (lr.yMax - tr.yMax), 0, (tr.y - lr.y));
        var xp = Box(prof, "prof", _R["xp"], In2, "Xp"); _xpBox = xp.rectTransform; _xpFill = Fill(xp, Yel);

        // ── friends chip
        var frc = Piece(_safe, "frc", TL, true, () => FriendsPanel.Show()); _friends = frc.rectTransform;
        for (int i = 0; i < 3; i++)
        {
            _frAva[i] = Go("fa" + i, frc.transform, typeof(RawImage)).GetComponent<RawImage>(); _frAva[i].raycastTarget = false;
            Sub(_frAva[i].gameObject, frc.rectTransform, _P["frc"], _R["fra" + i]);
        }
        _frText = Val(frc, "frc", "frt", Semi, 26, Txt, _R["frbtn"].x - _T["frt"].x - 8f);
        {   // KRIS 12-27 17:0x: TEST chip right of the friends chip → the test menu (every map + final, bots or friends)
            var tb = Panel(_safe, "C3_test", Btn, 10, true); _test = (RectTransform)tb.transform;
            var fr = _P["frc"]; _test.anchorMin = _test.anchorMax = TL; _test.pivot = new Vector2(0, 1); _test.sizeDelta = new Vector2(TEST_W, fr.height);
            _test.anchoredPosition = new Vector2(fr.xMax + 16f, -fr.y);
            var acc = Go("acc", tb.transform, typeof(Image)).GetComponent<Image>(); acc.color = Yel; acc.raycastTarget = false;
            Place(acc.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(8, 40));
            var tt = T(tb.transform, L("ALL MAPS", "ВСЕ КАРТЫ"), 30, Txt, Heavy, TextAnchor.MiddleLeft); Stretch(tt.rectTransform, 42, 0, 10, 0);   // KRIS 15:4x
            tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 18; tt.resizeTextMaxSize = 30;
            Click(tb.GetComponent<Button>(), () => TestMenu.Show());
        }

        // ── top-right: coins · gems · mail · settings (stay visible over mode select → one group)
        _right = (RectTransform)Go("L2_Right", _safe).transform; Stretch(_right);
        var coin = Piece(_right, "coin", TR, true, () => { LobbyHud.MarkShopSeen(); OpenStub("shop"); });
        _coins = Val(coin, "coin", "coin", XBold, 36, Txt, _R["coinplus"].x - _T["coin"].x - 6f);
        _coinPill = coin.rectTransform; _coinPill.pivot = new Vector2(0.5f, 0.5f);   // U20: bump around the centre
        _coinPill.anchoredPosition += new Vector2(_coinPill.sizeDelta.x * 0.5f, -_coinPill.sizeDelta.y * 0.5f);
        var gem = Piece(_right, "gem", TR, true, () => Soon(L("Gem shop", "Магазин самоцветов")));
        _gems = Val(gem, "gem", "gem", XBold, 36, Txt, _R["gemplus"].x - _T["gem"].x - 6f);
        if (!GemsLive)
        {   // task 50: no gems in the game yet → the gem pill goes, coins take its place next to the mail
            gem.gameObject.SetActive(false);
            _coinPill.anchoredPosition += new Vector2(_P["gem"].xMax - _P["coin"].xMax, 0f);
        }
        Piece(_right, "mail", TR, true, () => OpenStub("mail"));
        _mailBadge = Piece(_right, "mailbadge", TR).gameObject;
        Piece(_right, "gear", TR, true, () => MainMenuManager.Instance?.OnSettings());
        {   // KRIS 12-30 01:03 (his phone showed the lobby in English): RU | EN right in the lobby, under the gear
            var g = _P["gear"]; var lang = Panel(_safe, "C3_lang", Hex(0x12111a, 0.92f), 10);
            var lr2 = (RectTransform)lang.transform; lr2.anchorMin = lr2.anchorMax = TR; lr2.pivot = new Vector2(1, 1); lr2.sizeDelta = new Vector2(172, 60);
            lr2.anchoredPosition = new Vector2(g.xMax - RW, -(g.yMax + 12f));
            for (int li = 0; li < 2; li++)
            {
                bool ru = li == 0, on = ru == Ru;
                var seg = Panel(lang.transform, ru ? "RU" : "EN", on ? Yel : Hex(0x252b3a, 0.98f), 8, true); Place(seg.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6 + li * 82, 0), new Vector2(78, 48));
                var st = T(seg.transform, ru ? "RU" : "EN", 28, on ? Ink : Txt, Heavy, TextAnchor.MiddleCenter); Stretch(st.rectTransform);
                var want = ru ? LocalizationManager.Lang.Russian : LocalizationManager.Lang.English;
                Click(seg.GetComponent<Button>(), () => { var lm = LocalizationManager.Instance; if (lm != null && lm.Current != want) { Debug.Log("[Lobby] language → " + want); lm.SetLanguage(want); } });
            }
        }

        // ── banners
        var ev = Piece(_safe, "ev", TL, true, () => OpenStub("events"));
        _evCap = Val(ev, "ev", "evcap", Bold, 18, Yel, 400f, 2f);
        var eb = Box(ev, "ev", _R["evbar"], Color.clear, "bar"); _evFill = Fill(eb, Yel);
        _evPts = Val(ev, "ev", "evbarl", XBold, 20, Txt, 150f);
        var ps = Piece(_safe, "ps", TL, true, () => { PassMark(); OpenStub("pass"); });
        _psTitle = Val(ps, "ps", "pst", Heavy, 36, Txt, 400f, 0.5f);
        var pb = Box(ps, "ps", _R["psbar"], Color.clear, "bar"); _psFill = Fill(pb, Yel);
        _psPts = Val(ps, "ps", "psbarl", XBold, 20, Txt, 100f);

        // ── one widget: mode tabs + mode info + PLAY
        var mw = Piece(_safe, "mw", BR); mw.raycastTarget = true; _mw = mw;
        BuildModeSwitch(mw);   // design audit D071: three big labelled cells instead of five 58-px icon tabs
        var play = Go("C3_play", mw.transform, typeof(RawImage), typeof(Button)); var pri = play.GetComponent<RawImage>(); pri.texture = Tx("play");
        var pbtn = play.GetComponent<Button>(); pbtn.targetGraphic = pri; pbtn.transition = Selectable.Transition.None; Click(pbtn, () => QuickPlay());   // task 43: 1 tap = match
        Sub(play, mw.rectTransform, _P["mw"], _P["play"]);
        ApplyModeWidget();

        // ── bottom nav: six tiles (9-slice mockup tile + mockup icon/label + badges)
        _nav = (RectTransform)Go("L2_Nav", _safe).transform;
        _nav.anchorMin = Vector2.zero; _nav.anchorMax = new Vector2(1, 0); _nav.pivot = new Vector2(0.5f, 0); _nav.offsetMin = new Vector2(48, 36); _nav.offsetMax = new Vector2(-48, 160);
        var bgTex = Tx("nibg");
        var bgSpr = Sprite.Create(bgTex, new Rect(0, 0, bgTex.width, bgTex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(40, 40, 40, 40));
        Action[] acts = {
            () => { LobbyHud.MarkShopSeen(); OpenStub("shop"); }, () => UIManager.Instance?.ShowCharSelect(), () => OpenStub("quests"),
            () => { PassMark(); OpenStub("pass"); }, () => FriendsPanel.Show(), () => OpenStub("club") };
        for (int k = 0; k < 6; k++)
        {
            if (k == 5) continue;   // task 50: CLAN is not real yet → hidden (5 tiles)
            var tile = Go("Nav_" + k, _nav, typeof(Image), typeof(Button)); var im = tile.GetComponent<Image>();
            im.sprite = bgSpr; im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 2f;
            var b = tile.GetComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None; var a = acts[k]; Click(b, () => a());
            var r = (RectTransform)tile.transform; r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 0.5f);
            var c = Go("content", tile.transform, typeof(RawImage)); var cri = c.GetComponent<RawImage>(); cri.texture = Tx("ni" + k); cri.raycastTarget = false;
            Place(c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, _P["ni" + k].size);
            _tiles.Add(r);
            string bn = "nb" + k; if (!_P.ContainsKey(bn)) continue;
            var bp = _P[bn]; var tp = _P["ni" + k];
            var bg = Go("Badge", tile.transform, typeof(RawImage)); var bri = bg.GetComponent<RawImage>(); bri.texture = Tx(bn); bri.raycastTarget = false;
            Place(bg, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-(tp.xMax - bp.xMax), -(bp.y - tp.y)), bp.size);
            if (k == 0) _shopBadge = bg; if (k == 3) _passNavBadge = bg;
            if (k == 2)
            {   // U14: the mockup's baked "2/5" becomes a live count of claimable missions + ready chests
                bg.SetActive(false);
                var qb = Panel(tile.transform, "QBadge", Yel, 5); Place(qb.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-(tp.xMax - bp.xMax), -(bp.y - tp.y)), new Vector2(40, bp.height));
                _questBadgeT = T(qb.transform, "", 22, Ink, XBold, TextAnchor.MiddleCenter); Stretch(_questBadgeT.rectTransform);
                _questBadge = qb.gameObject;
            }
            if (k == 4)
            {
                _friendsBadge = bg;
                _frBadgeT = T(bg.transform, "", 20, Ink, XBold, TextAnchor.MiddleCenter);
                var tt = _T["nb4"]; Stretch(_frBadgeT.rectTransform, -6, bp.yMax - tt.yMax, -6, tt.y - bp.y);
            }
        }
    }

    internal void RefreshProfile() => Refresh();
    void PassMark() { PlayerPrefs.SetInt("pass_seen_lv", CoinHud.Level); PlayerPrefs.Save(); Refresh(); }

    // ── layout (width-dependent) ────────────────────────────────────────────────────────────────
    void Layout()
    {
        if (_safe == null || _nav == null) return;
        float W = _safe.rect.width; if (W <= 0f) return;
        int nt = Mathf.Max(1, _tiles.Count); float tw = (W - 96f - 12f * (nt - 1)) / nt;
        for (int i = 0; i < _tiles.Count; i++) { var r = _tiles[i]; r.anchoredPosition = new Vector2(i * (tw + 12f), 0); r.sizeDelta = new Vector2(tw, 0); }
        // friends chip keeps its mockup spot; on narrower canvases (16:10) it shrinks to fit before the coins, else hides
        float coinsLeft = W - (RW - (GemsLive ? _P["coin"].x : _P["coin"].x + _P["gem"].xMax - _P["coin"].xMax)), room = coinsLeft - 16f - _P["frc"].x;
        float s = Mathf.Min(1f, room / _P["frc"].width);
        _friends.localScale = Vector3.one * Mathf.Max(0.01f, s);
        if (!ModesOpen) _friends.gameObject.SetActive(s >= 0.62f);
        if (_test != null)
        {   // the TEST chip follows the (maybe shrunk) friends chip and hides when it no longer fits before the coins
            float fx = _friends.gameObject.activeSelf ? _P["frc"].x + _P["frc"].width * s + 16f : _P["frc"].x;
            _test.anchoredPosition = new Vector2(fx, _test.anchoredPosition.y);
            if (!ModesOpen) _test.gameObject.SetActive(fx + TEST_W <= coinsLeft - 16f);
        }
    }

    /// KRIS 12-28 11:0x: a small pip in the worn outfit's rarity colour right after the nickname
    Image _rarPip;
    void RarityPip()
    {
        if (_name == null) return;
        int tier = Skins.RARITY[Mathf.Clamp(Skins.Selected, 0, Skins.RARITY.Length - 1)];
        if (_rarPip == null)
        {
            _rarPip = Panel(_name.transform, "RarPip", Rarity.COL[tier], 8);
            var r = _rarPip.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f); r.pivot = new Vector2(0f, 0.5f); r.sizeDelta = new Vector2(16, 16);
            _rarPip.raycastTarget = false;
        }
        _rarPip.color = Rarity.COL[tier];
        var g = _rarPip.GetComponent<RarityGlow>(); if (tier == 5 && g == null) _rarPip.gameObject.AddComponent<RarityGlow>(); else if (tier != 5 && g != null) Destroy(g);
        float w = Mathf.Min(_name.preferredWidth, _name.rectTransform.rect.width > 0 ? _name.rectTransform.rect.width : 290f);
        _rarPip.rectTransform.anchoredPosition = new Vector2(w + 10f, 0f);
    }

    // ── data ────────────────────────────────────────────────────────────────────────────────────
    void Refresh()
    {
        if (!_built || _name == null) return;
        RefreshMapName();
        Set(_name, (ProfilePanel.Nick ?? "Player").ToUpperInvariant());
        RarityPip();
        _ava.texture = Customize.AvaTex();   // U9: chosen portrait (default = the hero you play)
        { string fr = Customize.FrameId; _avaFrame.gameObject.SetActive(fr != "basic"); if (fr != "basic") _avaFrame.texture = Customize.FrameTex(fr); }
        int lv = CoinHud.Level, xp = CoinHud.Xp, need = Mathf.Max(1, CoinHud.XpToNext(lv));
        _lvl.text = L("LV ", "УР ") + lv;
        float bw = _lvl.preferredWidth + 20f; var lp = _lvlBox.anchoredPosition;
        _lvlBox.sizeDelta = new Vector2(bw, _lvlBox.sizeDelta.y);
        _xpBox.anchoredPosition = new Vector2(lp.x + bw + 14f, _xpBox.anchoredPosition.y);
        _xpFill.offsetMax = new Vector2(_xpBox.sizeDelta.x * Mathf.Clamp01(xp / (float)need), 0);
        if (!Demo) CoinTarget(CoinHud.Coins);
        Set(_gems, Num(PlayerPrefs.GetInt("gems", 0)));
        // friends: real friends' faces when there are some, the mockup's three heroes otherwise
        var fl = FriendsPanel.Friends(); int n = fl.Count;
        for (int i = 0; i < 3; i++)
            _frAva[i].texture = i < n ? Ava(Mathf.Abs((fl[i] ?? "").GetHashCode())) : Resources.Load<Texture2D>("UI2/ava_" + FrDefault[i]);
        Set(_frText, n == 0 ? L("Play with friends", "Играй с друзьями") : n + " " + (Ru ? Plural(n, "друг", "друга", "друзей") : (n == 1 ? "friend" : "friends")));   // task 50: no presence yet → no "online"
        _friendsBadge.SetActive(n > 0); Set(_frBadgeT, n.ToString());
        // NEW = a skin in the shop not looked at yet
        bool shopNew = false;
        for (int k = 1; k < Skins.PRICES.Length; k++) if (!Skins.Owned(k) && PlayerPrefs.GetInt("u16_shop_seen_" + k, 0) == 0) { shopNew = true; break; }
        _shopBadge.SetActive(shopNew || ShopGiftReady);   // U40: the free gift waits
        _mailBadge.SetActive(PlayerPrefs.GetInt("mail_welcome_read", 0) == 0);
        if (_questBadge != null) { int qn = Missions.Claimable; _questBadge.SetActive(qn > 0); Set(_questBadgeT, qn.ToString()); }
        _passNavBadge.SetActive(lv > PlayerPrefs.GetInt("pass_seen_lv", 1));
        // event: ends next Monday 00:00 local; 100 points per match finished this week
        var now = DateTime.Now; int dow = ((int)now.DayOfWeek + 6) % 7; var weekStart = now.Date.AddDays(-dow); var left = weekStart.AddDays(7) - now;
        Set(_evCap, Ru ? ("СОБЫТИЕ · ЕЩЁ " + left.Days + " Д " + left.Hours + " Ч") : ("EVENT · " + left.Days + " D " + left.Hours + " H LEFT"));
        long ws = new DateTimeOffset(weekStart).ToUnixTimeSeconds(); int pts = 0;
        foreach (var e in MatchLog.All()) if (e.t >= ws) pts += 100;
        pts = Mathf.Min(1000, pts);
        Set(_evPts, pts + " / 1000"); _evFill.offsetMax = new Vector2(_R["evbar"].width * pts / 1000f, 0);
        // season pass: level of 50
        int pl = Mathf.Clamp(lv, 1, 50);
        Set(_psTitle, L("LEVEL ", "УРОВЕНЬ ") + pl); Set(_psPts, pl + " / 50"); _psFill.offsetMax = new Vector2(_R["psbar"].width * pl / 50f, 0);
        if (Demo) DemoValues();
    }

    /// ?demo=c3e: the mockup's sample values (for the 1:1 overlay check against C3e.png); never saved.
    static bool? _Demo_u; static bool Demo => _Demo_u ??= (Application.absoluteURL ?? "").Contains("demo=c3e");   // lazy: a static initializer reading absoluteURL throws inside the editor serializer (broke level0 on iOS)
    void DemoValues()
    {
        Set(_name, "AMAL"); _lvl.text = L("LV 14", "УР 14");
        float bw = _lvl.preferredWidth + 20f; var lp = _lvlBox.anchoredPosition; _lvlBox.sizeDelta = new Vector2(bw, _lvlBox.sizeDelta.y);
        _xpBox.anchoredPosition = new Vector2(lp.x + bw + 14f, _xpBox.anchoredPosition.y); _xpFill.offsetMax = new Vector2(_xpBox.sizeDelta.x * 0.62f, 0);
        _ava.texture = Resources.Load<Texture2D>("UI2/ava_hoodie");
        Set(_coins, "2 450"); Set(_gems, "180");
        for (int i = 0; i < 3; i++) _frAva[i].texture = Resources.Load<Texture2D>("UI2/ava_" + FrDefault[i]);
        Set(_frText, L("3 friends online", "3 друга онлайн")); _friendsBadge.SetActive(true); Set(_frBadgeT, "3");
        _shopBadge.SetActive(true); _mailBadge.SetActive(true); _passNavBadge.SetActive(true);
        Set(_evCap, L("EVENT · 2 D 14 H LEFT", "СОБЫТИЕ · ЕЩЁ 2 Д 14 Ч")); Set(_evPts, "640 / 1000"); _evFill.offsetMax = new Vector2(_R["evbar"].width * 0.64f, 0);
        Set(_psTitle, L("LEVEL 23", "УРОВЕНЬ 23")); Set(_psPts, "23 / 50"); _psFill.offsetMax = new Vector2(_R["psbar"].width * 0.46f, 0);
    }
}

/// Letter spacing for legacy single-line Text (CSS letter-spacing): shifts glyph quad i by i·spacing.
public class UILetterSpacing : BaseMeshEffect
{
    public float spacing;
    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || spacing == 0f) return;
        var v = new UIVertex();
        for (int i = 0; i < vh.currentVertCount; i++) { vh.PopulateUIVertex(ref v, i); v.position.x += (i / 4) * spacing; vh.SetUIVertex(v, i); }
    }
}
