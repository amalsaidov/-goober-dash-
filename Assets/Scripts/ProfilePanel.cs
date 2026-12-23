using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// UI 2.0 U1/U2/U4/U10: the PROFILE screen behind the lobby avatar (replaces RECORDS).
/// Tabs: OVERVIEW (front-idle hero on a plinth, nickname with edit, level + XP, title, 4 career tiles, top-3 heroes)
/// and HISTORY (last matches from MatchLog). Career totals read the old ST_* records (GameStats) → nothing resets (U10).
/// Built at runtime on GameCanvas; content is rebuilt on every open / tab switch / language change.
public class ProfilePanel : MonoBehaviour
{
    static ProfilePanel _inst;
    public static bool IsOpen => _inst != null && _inst.gameObject.activeSelf;
    public static readonly string[] HERO_NAMES = { "REN", "HANA", "GORO", "YUKI", "KENJI" };

    RectTransform _content; CanvasGroup _cg; int _tab; float _anim = 1f;

    // ── nickname (shared with the lobby pill) ──────────────────────────────
    public static string Nick
    {
        get { var n = PlayerPrefs.GetString("PlayerNickname", ""); return string.IsNullOrWhiteSpace(n) ? "Amal" : n; }
        set { if (string.IsNullOrWhiteSpace(value)) return; PlayerPrefs.SetString("PlayerNickname", value.Trim()); PlayerPrefs.Save(); }
    }

    public static void Show(int tab = 0)
    {
        if (_inst == null)
        {
            var canvas = GameObject.Find("GameCanvas");
            if (canvas == null) return;
            _inst = new GameObject("ProfilePanel", typeof(RectTransform)).AddComponent<ProfilePanel>();
            _inst.transform.SetParent(canvas.transform, false);
            _inst.Frame();
        }
        if (Has("histdemo")) MatchLog.DemoIfEmpty();
        { var all = MatchLog.All(); if (all.Count > 0) { PlayerPrefs.SetString("u16_prof_seen", all[0].t.ToString()); PlayerPrefs.Save(); } }   // U16: clears the lobby dot
        _inst._tab = tab;
        _inst.gameObject.SetActive(true);
        _inst.transform.SetAsLastSibling();
        _inst.Rebuild();
        _inst._anim = 0f; _inst._cg.alpha = 0f;
        UIManager.Instance?.HideMainMenu();
    }

    public static void Close()
    {
        if (_inst == null || !_inst.gameObject.activeSelf) return;
        _inst.gameObject.SetActive(false);
        UIManager.Instance?.ShowMainMenu();
    }

    static bool Has(string k) => (Application.absoluteURL ?? "").Contains(k);
    static bool RU => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    static string L(string k) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(k) : LocalizationManager.Default(k);

    void OnEnable() { LocalizationManager.OnLanguageChanged += Rebuild; }
    void OnDisable() { LocalizationManager.OnLanguageChanged -= Rebuild; }

    void Update()
    {
        if (_anim < 1f)   // slide-in ≤ 250 ms
        {
            _anim = Mathf.Min(1f, _anim + Time.unscaledDeltaTime / 0.22f);
            float e = 1f - Mathf.Pow(1f - _anim, 3f);
            _cg.alpha = e; _content.anchoredPosition = new Vector2((1f - e) * 140f, 0f);
        }
        if (_safe != null && Screen.safeArea != _lastSafe) { _lastSafe = Screen.safeArea; LobbyV2.FitSafe(_safe); _fitW = -1f; }
        FitBody();
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !_editing) { Sfx.Play("click"); Close(); }
    }

    // ── builders ───────────────────────────────────────────────────────────
    static RectTransform RT(GameObject g) => g.GetComponent<RectTransform>();
    static GameObject UI(string n, Transform p, params Type[] t)
    {
        var l = new List<Type> { typeof(RectTransform) }; l.AddRange(t);
        var g = new GameObject(n, l.ToArray()); g.transform.SetParent(p, false); return g;
    }
    static RectTransform Place(GameObject g, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        var r = RT(g); r.anchorMin = r.anchorMax = anchor; r.pivot = pivot ?? new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = size; return r;
    }
    static Text Label(Transform p, string s, int size, Color c, TextAnchor a, Vector2 pos, Vector2 box, Vector2? anchor = null)
    {
        var g = UI("T", p, typeof(Text)); var t = g.GetComponent<Text>();
        t.font = size >= 34 ? LobbyV2.HeavyI : size >= 26 ? LobbyV2.Bold : LobbyV2.Semi; t.text = s; t.fontSize = size; t.color = KitCol(c); t.alignment = a; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.fontStyle = FontStyle.Normal;
        Place(g, anchor ?? new Vector2(0.5f, 0.5f), pos, box); return t;
    }
    static void Fill(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static Image Card(Transform p, string n, Vector2 pos, Vector2 size, Color c, Vector2? anchor = null)
    {
        var g = UI(n, p, typeof(Image)); Place(g, anchor ?? new Vector2(0.5f, 0.5f), pos, size);
        var im = g.GetComponent<Image>(); im.sprite = LobbyV2.Cut(10); im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 2f;
        im.color = c == UIKit.Glass ? LobbyV2.Pan2 : KitCol(c); im.raycastTarget = false; return im;
    }
    /// D5: old sakura-kit colours → C3e kit (cream → white, muted lilac → grey, pink → yellow)
    static Color KitCol(Color c)
    {
        if (c == UIKit.Cream) return LobbyV2.Txt;
        if (c == UIKit.Muted) return LobbyV2.Mut;
        if (c == UIKit.Pink) return LobbyV2.Yel;
        return c;
    }
    static GameObject Btn(Transform p, string label, bool primary, Vector2 pos, Vector2 size, Action onClick, Vector2? anchor = null, int fs = 30)
    {
        var b = UI("Btn_" + label, p, typeof(Image), typeof(Button));
        Place(b, anchor ?? new Vector2(0.5f, 0.5f), pos, size);
        var t = Label(b.transform, label, fs, primary ? LobbyV2.Ink : LobbyV2.Txt, TextAnchor.MiddleCenter, Vector2.zero, size); Fill(RT(t.gameObject));
        t.font = LobbyV2.HeavyI;
        var bi = b.GetComponent<Image>(); bi.sprite = LobbyV2.Cut(primary ? 14 : 10); bi.type = Image.Type.Sliced; bi.pixelsPerUnitMultiplier = 2f;
        bi.color = primary ? LobbyV2.Yel : LobbyV2.In2; b.GetComponent<Button>().targetGraphic = bi;
        b.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); onClick(); });
        b.AddComponent<ButtonHover>();
        return b;
    }
    static Texture2D Portrait(int hero)
    {
        var sets = CharacterRunner.SETS; int i = Mathf.Abs(hero) % sets.Length;
        var tex = Resources.Load<Texture2D>("Characters/" + sets[i] + "_0");
        if (tex != null) tex.filterMode = FilterMode.Point;
        return tex;
    }
    static RawImage PortraitImg(Transform p, int hero, Vector2 pos, float h)
    {
        var g = UI("Portrait", p, typeof(RawImage)); var raw = g.GetComponent<RawImage>(); raw.raycastTarget = false;
        var tex = Portrait(hero); raw.texture = tex;
        float ar = tex != null && tex.height > 0 ? (float)tex.width / tex.height : 1.2f;
        Place(g, new Vector2(0.5f, 0.5f), pos, new Vector2(h * ar, h));
        return raw;
    }
    static string HeroName(int hero) => HERO_NAMES[Mathf.Abs(hero) % HERO_NAMES.Length];

    /// Static frame: scrim, title, back button, tab buttons host, content root.
    GameObject _tabs; Text _title;
    void Frame()
    {
        var rt = RT(gameObject); Fill(rt);
        gameObject.AddComponent<Image>().color = LobbyV2.Bg;   // D5: opaque kit backdrop like the stubs
        _cg = gameObject.AddComponent<CanvasGroup>();
        var sf = UI("Safe", transform); _safe = RT(sf); LobbyV2.FitSafe(_safe);
        var c = UI("Content", sf.transform); _content = RT(c); Fill(_content);
    }
    RectTransform _safe, _fit; LobbyV2.KitHead _head; Rect _lastSafe; float _fitW = -1f;
    static void Home() { Close(); LobbyV2.HomeFromPanel(); }
    /// the body (overview / history) is laid out for 1440x1080 and scales down to the space right of the tab column
    void FitBody()
    {
        if (_fit == null) return;
        var body = (RectTransform)_fit.parent; float w = body.rect.width, h = body.rect.height;
        if (Mathf.Abs(w - _fitW) < 0.5f) return;
        _fitW = w;
        float k = Mathf.Min(1f, w / 1440f, h / 1080f); _fit.localScale = new Vector3(k, k, 1f);
    }

    void Rebuild()
    {
        if (_content == null) return;
        for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
        var root = _content;
        _editing = false;

        // D5: kit header (← | caption + PROFILE | coins+ gems+ | ⌂) and the left tab column, like every stub screen
        int lv0 = CoinHud.Level;
        _head = LobbyV2.BuildHead(root, (RU ? "УР " : "LV ") + lv0 + " · " + Nick.ToUpperInvariant(), L("prof.title"), Close, Home,
            () => { Close(); LobbyV2.StubFromPanel("shop"); }, () => { Close(); LobbyV2.StubFromPanel("topup"); });
        _head.Refresh(!LobbyV2.InRace);
        string[] tabs = { L("prof.tab.overview"), L("prof.tab.history") };
        string[] icons = { "UI2/ic_list", "UI2/ic_clock" };
        for (int i = 0; i < tabs.Length; i++)
        {
            int k = i;
            LobbyV2.SideTab(root, i, icons[i], tabs[i], i == _tab, () => { if (_tab != k) { _tab = k; Rebuild(); } });
        }
        var body = UI("Body", root); var br = RT(body); br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one;
        br.offsetMin = new Vector2(LobbyV2.SideX + LobbyV2.SideW + 20f, 0f); br.offsetMax = new Vector2(-48f, 0f);
        var fit = UI("Fit", body.transform); _fit = RT(fit); _fit.anchorMin = _fit.anchorMax = _fit.pivot = new Vector2(0.5f, 0.5f);
        _fit.sizeDelta = new Vector2(1440f, 1080f); _fitW = -1f;
        if (_tab == 0) Overview(_fit); else History(_fit);
    }
    void PanelSkinSafe() { try { PanelSkin.Apply(gameObject); } catch { } }

    // ── OVERVIEW (U2 + U10) ────────────────────────────────────────────────
    InputField _nameIn; Text _nameT; bool _editing;

    void Overview(RectTransform root)
    {
        int hero = Mathf.Max(0, CharacterRunner.PlayerChoice);
        // left: hero on a lacquer plinth (front idle clip, never mirrored)
        var left = Card(root, "HeroCard", new Vector2(-480, -104), new Vector2(440, 720), UIKit.Glass);
        var plinth = UI("Plinth", left.transform, typeof(Image)); Place(plinth, new Vector2(0.5f, 0f), new Vector2(0, 92), new Vector2(330, 60));
        var pim = plinth.GetComponent<Image>(); pim.sprite = UIKit.Round(); pim.type = Image.Type.Sliced; pim.color = LobbyV2.In2; pim.raycastTarget = false;
        var plTop = UI("PlinthTop", plinth.transform, typeof(Image)); Place(plTop, new Vector2(0.5f, 1f), new Vector2(0, -6), new Vector2(310, 14));
        var ptim = plTop.GetComponent<Image>(); ptim.sprite = UIKit.Round(); ptim.type = Image.Type.Sliced; ptim.color = LobbyV2.Yel; ptim.raycastTarget = false;
        var hgo = new GameObject("Hero", typeof(RectTransform)); hgo.SetActive(false); hgo.transform.SetParent(left.transform, false);
        Place(hgo, new Vector2(0.5f, 0f), new Vector2(0, 112), new Vector2(330, 560), new Vector2(0.5f, 0f));
        hgo.AddComponent<RawImage>().raycastTarget = false;
        var mh = hgo.AddComponent<MenuHero>(); mh.keepAspect = true; mh.targetHeight = 560f; mh.rimGlow = true; mh.heroOverride = hero;
        hgo.SetActive(true);
        hgo.transform.localScale = Vector3.one;   // Kris: never mirrored
        var hn = Label(left.transform, HeroName(hero), 40, UIKit.Cream, TextAnchor.MiddleCenter, new Vector2(0, 38), new Vector2(400, 50), new Vector2(0.5f, 0f));
        var hol = hn.gameObject.AddComponent<Outline>(); hol.effectColor = UIKit.Ink; hol.effectDistance = new Vector2(2, -2);

        // right column (x −220 … +700)
        const float X0 = -220f;
        _nameT = Label(root, Nick, 60, Color.white, TextAnchor.MiddleLeft, new Vector2(X0 + 380, 270), new Vector2(760, 76));
        _nameT.font = LobbyV2.Heavy;
        float nameW = Mathf.Min(_nameT.preferredWidth, 640f);
        var edit = Btn(root, L("prof.edit"), false, new Vector2(X0 + nameW + 40 + 80, 270), new Vector2(160, 60), BeginEdit, null, 22);
        edit.name = "Btn_EditName";

        // level badge + XP bar
        int lv = CoinHud.Level, xp = CoinHud.Xp, need = CoinHud.XpToNext(lv);
        var circTex = Resources.Load<Texture2D>("UI/circle_mask");
        var badge = UI("LvBadge", root, typeof(Image)); Place(badge, new Vector2(0.5f, 0.5f), new Vector2(X0 + 36, 186), new Vector2(72, 72));
        var bim = badge.GetComponent<Image>(); bim.color = new Color(1f, 0.82f, 0.25f); bim.raycastTarget = false;
        if (circTex != null) bim.sprite = Sprite.Create(circTex, new Rect(0, 0, circTex.width, circTex.height), new Vector2(0.5f, 0.5f));
        var lt = Label(badge.transform, lv.ToString(), 36, new Color(0.12f, 0.06f, 0f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(72, 72)); lt.fontStyle = FontStyle.Bold;
        Label(root, L("prof.level") + " " + lv, 26, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(X0 + 90 + 150, 206), new Vector2(300, 34));
        var track = Card(root, "XpTrack", new Vector2(X0 + 90 + 280, 174), new Vector2(560, 20), new Color(1, 1, 1, 0.16f));
        var fill = UI("XpFill", track.transform, typeof(Image)); var frt = RT(fill); frt.anchorMin = new Vector2(0, 0); frt.anchorMax = new Vector2(Mathf.Clamp01(xp / (float)need), 1); frt.offsetMin = frt.offsetMax = Vector2.zero;
        var fim = fill.GetComponent<Image>(); fim.color = LobbyV2.Yel; fim.raycastTarget = false;
        Label(root, xp + " / " + need + " XP", 26, Color.white, TextAnchor.MiddleRight, new Vector2(X0 + 90 + 410, 206), new Vector2(300, 34));
        Label(root, TitleLine(lv), 28, new Color(1f, 0.82f, 0.25f), TextAnchor.MiddleLeft, new Vector2(X0 + 90 + 280, 128), new Vector2(560, 36));

        // 4 career tiles (old ST_* records → nothing resets, U10)
        int g = GameStats.Games, w = GameStats.Wins;
        string[] vals = { g.ToString(), w.ToString(), g > 0 ? Mathf.RoundToInt(100f * w / g) + "%" : "-", GameStats.BestPlace > 0 ? "#" + GameStats.BestPlace : "-" };
        string[] labs = { L("prof.matches"), L("prof.wins"), L("prof.winrate"), L("prof.best") };
        for (int i = 0; i < 4; i++)
        {
            var tile = Card(root, "Tile" + i, new Vector2(X0 + 115 + i * 235, -6), new Vector2(215, 150), i == 1 ? LobbyV2.Hex(0x2d3548, 0.97f) : UIKit.Glass);
            var v = Label(tile.transform, vals[i], 60, i == 1 ? UIKit.Pink : UIKit.Cream, TextAnchor.MiddleCenter, new Vector2(0, 16), new Vector2(205, 80));
            v.font = LobbyV2.Heavy;
            Label(tile.transform, labs[i], 22, UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(0, -46), new Vector2(205, 30));
        }

        // top-3 most played heroes
        Label(root, L("prof.tophero"), 26, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(X0 + 460, -130), new Vector2(920, 34));
        var order = new List<int>(); for (int i = 0; i < CharacterRunner.SETS.Length; i++) if (GameStats.HeroGames(i) > 0) order.Add(i);
        order.Sort((a, b) => GameStats.HeroGames(b).CompareTo(GameStats.HeroGames(a)));
        if (order.Count == 0)
            Label(root, L("prof.tophero.empty"), 26, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleLeft, new Vector2(X0 + 460, -210), new Vector2(920, 34));
        for (int i = 0; i < Mathf.Min(3, order.Count); i++)
        {
            int h = order[i];
            var hc = Card(root, "TopHero" + i, new Vector2(X0 + 150 + i * 310, -248), new Vector2(290, 150), i == 0 ? LobbyV2.Hex(0x2d3548, 0.97f) : UIKit.Glass);
            var disc = Card(hc.transform, "Disc", new Vector2(-72, 0), new Vector2(124, 124), LobbyV2.In2);
            PortraitImg(disc.transform, h, new Vector2(0, 4), 112);
            Label(hc.transform, "#" + (i + 1), 22, i == 0 ? new Color(1f, 0.82f, 0.25f) : UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(70, 46), new Vector2(130, 30));
            Label(hc.transform, HeroName(h), 34, Color.white, TextAnchor.MiddleLeft, new Vector2(70, 6), new Vector2(130, 44));
            Label(hc.transform, string.Format(L("prof.games.fmt"), GameStats.HeroGames(h)), 20, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(70, -36), new Vector2(130, 30));
        }
    }

    static string TitleLine(int lv)
    {
        int w = GameStats.Wins, g = GameStats.Games;
        string k = w >= 10 ? "prof.t.legend" : w >= 1 ? "prof.t.winner" : g >= 10 ? "prof.t.runner" : lv >= 5 ? "prof.t.roof" : "prof.t.rookie";
        return L(k);
    }

    void BeginEdit()
    {
        if (_editing || _nameT == null) return;
        _editing = true;
        var inGo = UI("NameInput", _nameT.transform.parent, typeof(Image), typeof(InputField));
        var r = RT(_nameT.gameObject);
        Place(inGo, new Vector2(0.5f, 0.5f), r.anchoredPosition, new Vector2(700, 84));
        { var ii = inGo.GetComponent<Image>(); ii.sprite = LobbyV2.Cut(10); ii.type = Image.Type.Sliced; ii.pixelsPerUnitMultiplier = 2f; ii.color = LobbyV2.Dark; }
        var it = Label(inGo.transform, "", 52, Color.white, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(660, 80)); Fill(RT(it.gameObject)); RT(it.gameObject).offsetMin = new Vector2(20, 0);
        var ph = Label(inGo.transform, Nick, 52, new Color(1, 1, 1, 0.3f), TextAnchor.MiddleLeft, Vector2.zero, new Vector2(660, 80)); Fill(RT(ph.gameObject)); RT(ph.gameObject).offsetMin = new Vector2(20, 0);
        _nameIn = inGo.GetComponent<InputField>(); _nameIn.textComponent = it; _nameIn.placeholder = ph; _nameIn.characterLimit = 14;
        _nameIn.text = Nick;
        _nameT.enabled = false;
        _nameIn.onEndEdit.AddListener(s =>
        {
            s = (s ?? "").Trim();
            if (s.Length >= 2) Nick = s;
            LobbyHud.RefreshName();
            Rebuild();
        });
        _nameIn.Select(); _nameIn.ActivateInputField();
    }

    // ── HISTORY (U4) ───────────────────────────────────────────────────────
    void History(RectTransform root)
    {
        var all = MatchLog.All();
        if (all.Count == 0)
        {
            var box = Card(root, "Empty", new Vector2(0, -90), new Vector2(900, 420), UIKit.Glass);
            Label(box.transform, L("prof.hist.empty"), 40, UIKit.Cream, TextAnchor.MiddleCenter, new Vector2(0, 90), new Vector2(860, 60));
            Label(box.transform, L("prof.hist.empty2"), 26, UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(0, 30), new Vector2(860, 40));
            Btn(box.transform, L("prof.play"), true, new Vector2(0, -80), new Vector2(340, 96), () => { Close(); MainMenuManager.QuickRace(); }, null, 40);
            return;
        }
        // scroll list
        var view = UI("View", root, typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        Place(view, new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(1420, 760));
        view.GetComponent<Image>().color = new Color(0, 0, 0, 0.001f);
        var list = UI("List", view.transform, typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        var lr = RT(list); lr.anchorMin = new Vector2(0, 1); lr.anchorMax = new Vector2(1, 1); lr.pivot = new Vector2(0.5f, 1); lr.offsetMin = lr.offsetMax = Vector2.zero;
        var vl = list.GetComponent<VerticalLayoutGroup>(); vl.spacing = 14; vl.childControlHeight = false; vl.childControlWidth = true; vl.childForceExpandHeight = false; vl.padding = new RectOffset(10, 10, 4, 20);
        list.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = view.GetComponent<ScrollRect>(); sr.content = lr; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 40f;
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var e in all) Row(lr, e, now);
        Label(root, string.Format(L("prof.hist.count"), all.Count), 22, UIKit.Muted, TextAnchor.MiddleRight, new Vector2(-50, 30), new Vector2(600, 30), new Vector2(1f, 0f)).rectTransform.pivot = new Vector2(1, 0.5f);
    }

    static void Badge(string reached, bool left, out string text, out Color col, out string icon)
    {
        icon = "UI/ic_play";
        if (left) { text = L("prof.res.left"); col = new Color(0.35f, 0.33f, 0.40f); return; }
        switch (reached)
        {
            case "WIN":   text = L("prof.res.win");   col = new Color(0.85f, 0.62f, 0.10f); icon = "UI/ic_records"; return;
            case "FINAL": text = L("prof.res.final"); col = new Color(0.80f, 0.12f, 0.38f); icon = "UI/ic_records"; return;
            case "R3":    text = L("prof.res.r3");    col = new Color(0.45f, 0.20f, 0.62f); return;
            case "R2":    text = L("prof.res.r2");    col = new Color(0.18f, 0.32f, 0.62f); return;
            default:      text = L("prof.res.r1");    col = new Color(0.28f, 0.26f, 0.34f); icon = "UI/ic_left"; return;
        }
    }

    static string Ago(long t, long now)
    {
        long d = Math.Max(0, now - t);
        if (d < 60) return L("prof.ago.now");
        if (d < 3600) return string.Format(L("prof.ago.min"), d / 60);
        if (d < 86400) return string.Format(L("prof.ago.h"), d / 3600);
        if (d < 86400 * 7) return string.Format(L("prof.ago.d"), d / 86400);
        return DateTimeOffset.FromUnixTimeSeconds(t).ToLocalTime().ToString("dd.MM.yyyy");
    }

    static void Row(RectTransform list, MatchLog.Entry e, long now)
    {
        var row = UI("Row", list, typeof(Image)); RT(row).sizeDelta = new Vector2(0, 116);
        var im = row.GetComponent<Image>(); im.sprite = LobbyV2.Cut(10); im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 2f; im.color = LobbyV2.Pan2; im.raycastTarget = true;   // drag-scroll anywhere
        Badge(e.reached, e.left, out var btxt, out var bcol, out var bic);
        // result badge (icon + text, not colour-only)
        var b = Card(row.transform, "Badge", new Vector2(130, 0), new Vector2(230, 84), bcol, new Vector2(0, 0.5f));
        var ic = UI("Ic", b.transform, typeof(RawImage)); Place(ic, new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(40, 40));
        ic.GetComponent<RawImage>().texture = Resources.Load<Texture2D>(bic); ic.GetComponent<RawImage>().raycastTarget = false;
        var bt = Label(b.transform, btxt, 28, Color.white, TextAnchor.MiddleCenter, new Vector2(22, 0), new Vector2(170, 60));
        var bo = bt.gameObject.AddComponent<Outline>(); bo.effectColor = new Color(0, 0, 0, 0.55f); bo.effectDistance = new Vector2(2, -2);
        // hero portrait
        var disc = Card(row.transform, "Disc", new Vector2(320, 0), new Vector2(96, 96), LobbyV2.In2, new Vector2(0, 0.5f));
        PortraitImg(disc.transform, e.hero, new Vector2(0, 2), 84);
        // place + map, round path
        string map = e.rounds.Count > 0 ? e.rounds[e.rounds.Count - 1].map : "";
        var l1 = Label(row.transform, string.Format(L("prof.place.fmt"), e.place, e.field) + (map.Length > 0 ? "  ·  " + map : ""), 30, Color.white, TextAnchor.MiddleLeft, new Vector2(400, 20), new Vector2(620, 40), new Vector2(0, 0.5f));
        l1.rectTransform.pivot = new Vector2(0, 0.5f);
        var sb = new System.Text.StringBuilder();
        foreach (var r in e.rounds)
        {
            if (sb.Length > 0) sb.Append("   ");
            sb.Append(r.field <= 4 ? L("prof.round.final") : (RU ? "Р" : "R") + r.r).Append(" #").Append(r.place);
        }
        var l2 = Label(row.transform, sb.ToString(), 22, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(400, -22), new Vector2(620, 32), new Vector2(0, 0.5f));
        l2.rectTransform.pivot = new Vector2(0, 0.5f);
        // right: when + coins
        var when = Label(row.transform, Ago(e.t, now), 24, UIKit.Muted, TextAnchor.MiddleRight, new Vector2(-40, 22), new Vector2(300, 34), new Vector2(1, 0.5f));
        when.rectTransform.pivot = new Vector2(1, 0.5f);
        var coin = UI("Coin", row.transform, typeof(RawImage)); Place(coin, new Vector2(1, 0.5f), new Vector2(-40, -22), new Vector2(34, 34), new Vector2(1, 0.5f));
        coin.GetComponent<RawImage>().texture = Resources.Load<Texture2D>("UI/ic_coin"); coin.GetComponent<RawImage>().raycastTarget = false;
        var ct = Label(row.transform, "+" + e.coins, 28, new Color(1f, 0.82f, 0.25f), TextAnchor.MiddleRight, new Vector2(-84, -22), new Vector2(200, 36), new Vector2(1, 0.5f));
        ct.rectTransform.pivot = new Vector2(1, 0.5f);
        var xt = Label(row.transform, "+" + e.xp + " XP", 24, new Color(0.55f, 0.85f, 1f), TextAnchor.MiddleRight, new Vector2(-200, -22), new Vector2(200, 36), new Vector2(1, 0.5f));
        xt.rectTransform.pivot = new Vector2(1, 0.5f);
        if (!string.IsNullOrEmpty(e.pb))
        {   // U33: personal best set in this match
            var st = ResultsPanel.Stamp(row.transform, L("prof.pb"), Vector2.zero, 124, 16, -6f).GetComponent<RectTransform>();
            st.anchorMin = st.anchorMax = new Vector2(0, 0.5f); st.anchoredPosition = new Vector2(338, 42);
        }
    }
}
