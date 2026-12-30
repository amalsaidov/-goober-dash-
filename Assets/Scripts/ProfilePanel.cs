using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// UI 2.0 U1/U2/U4/U10: the PROFILE screen behind the lobby avatar (replaces RECORDS).
/// Tabs: OVERVIEW (front-idle hero on a plinth, nickname with edit, level + XP, title, 4 career tiles, top-3 heroes)
/// and HISTORY (last matches from MatchLog). Career totals read the old ST_* records (GameStats) → nothing resets (U10).
/// Built at runtime on GameCanvas; content is rebuilt on every open / tab switch / language change.
public partial class ProfilePanel : MonoBehaviour
{
    static ProfilePanel _inst;
    public static bool IsOpen => _inst != null && _inst.gameObject.activeSelf;
    public static readonly string[] HERO_NAMES = { "REN", "HANA", "GORO", "YUKI", "KENJI" };

    RectTransform _content; CanvasGroup _cg; int _tab; float _anim = 1f;

    // ── nickname (shared with the lobby pill) ──────────────────────────────
    public static string Nick
    {
        get { var n = PlayerPrefs.GetString("PlayerNickname", ""); return string.IsNullOrWhiteSpace(n) ? AutoNick : n; }
        set { if (string.IsNullOrWhiteSpace(value)) return; PlayerPrefs.SetString("PlayerNickname", value.Trim()); PlayerPrefs.Save(); }
    }

    /// Task 45 (G5): a fresh player gets a random festival name (e.g. «LuckyKoi42»), generated once and kept under its own key,
    /// so "PlayerNickname" stays empty until the player picks a name (Onboarding's veteran check relies on that).
    public static string AutoNick
    {
        get
        {
            var a = PlayerPrefs.GetString("AutoNick", "");
            if (string.IsNullOrWhiteSpace(a)) { a = Onboarding.RandomNick(); PlayerPrefs.SetString("AutoNick", a); PlayerPrefs.Save(); }
            return a;
        }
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
        if (Has("achdemo")) AchDemo();
        if (Has("achtoast")) AchToast.Show(Achievements.ALL[8], 2);   // U8 review: toast look
        Achievements.Check();   // U7: saves counters, toasts anything newly reached
        { var all = MatchLog.All(); if (all.Count > 0) { PlayerPrefs.SetString("u16_prof_seen", all[0].t.ToString()); PlayerPrefs.Save(); } }   // U16: clears the lobby dot
        _inst._tab = tab; _inst._sheetE = null; _inst._styleOpen = Has("screen=style");
        _inst.gameObject.SetActive(true);
        _inst.transform.SetAsLastSibling();
        _inst.Rebuild();
        _inst._anim = 0f; _inst._cg.alpha = 0f;
        UIManager.Instance?.HideMainMenu();
    }

    /// U5: Esc / phone Back — closes the match sheet first, then the panel.
    public static void Back()
    {
        if (_inst != null && _inst._sheet != null) { Sfx.Play("click"); _inst.CloseSheet(); return; }
        Sfx.Play("click"); Close();
    }
    /// ?screen=match review link: history with the newest match's details open.
    public static void ShowMatchDemo()
    {
        MatchLog.DemoIfEmpty();
        Show(1);
        var all = MatchLog.All(); if (_inst != null && all.Count > 0) _inst.Details(all[0]);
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
        if (_safe != null && SafeArea.Rect != _lastSafe) { _lastSafe = SafeArea.Rect; LobbyV2.FitSafe(_safe); _fitW = -1f; }
        FitBody();
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !_editing) Back();
        SheetTick();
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
        int achN = Achievements.Claimable;
        string[] tabs = { L("prof.tab.overview"), L("prof.tab.history"), L("prof.tab.stats"), RU ? "ДОСТИЖЕНИЯ" : "ACHIEVEMENTS" };
        string[] icons = { "UI2/ic_list", "UI2/ic_clock", "UI2/ic_target", "UI2/ic_trophy" };
        for (int i = 0; i < tabs.Length; i++)
        {
            int k = i;
            var st = LobbyV2.SideTab(root, i, icons[i], tabs[i], i == _tab, () => { if (_tab != k) { _tab = k; Rebuild(); } });
            if (i == 3 && achN > 0) AchBadge(st.transform, achN);   // U8: claimable rewards
        }
        var body = UI("Body", root); var br = RT(body); br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one;
        br.offsetMin = new Vector2(LobbyV2.SideX + LobbyV2.SideW + 20f, 0f); br.offsetMax = new Vector2(-48f, 0f);
        var fit = UI("Fit", body.transform); _fit = RT(fit); _fit.anchorMin = _fit.anchorMax = _fit.pivot = new Vector2(0.5f, 0.5f);
        _fit.sizeDelta = new Vector2(1440f, 1080f); _fitW = -1f;
        _sheet = null; _sheetCard = null;
        if (_tab == 0) Overview(_fit); else if (_tab == 1) History(_fit); else if (_tab == 2) Stats(_fit); else Ach(_fit);
        if (_sheetE != null) { var keep = _sheetE; Details(keep, true); }   // language change keeps the sheet open
        else if (_styleOpen) StyleSheet(true);   // U9: picking an item rebuilds behind the open style sheet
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
        // U9: framed avatar (tap → style sheet); name / level / XP / title move right of it
        const float X1 = X0 + 200f;
        {
            var av = Customize.Avatar(root, 172f, Customize.Portrait, Customize.FrameId, "CzAvatar");
            av.anchorMin = av.anchorMax = new Vector2(0.5f, 0.5f); av.anchoredPosition = new Vector2(X0 + 86f, 206f);
            av.GetComponent<Image>().raycastTarget = true;
            var ab = av.gameObject.AddComponent<Button>(); ab.transition = Selectable.Transition.None; ab.onClick.AddListener(() => { Sfx.Play("click"); OpenStyle(); });
            av.gameObject.AddComponent<ButtonHover>();
            var chip = Card(av, "StyleChip", new Vector2(0, -14), new Vector2(150, 40), LobbyV2.Yel, new Vector2(0.5f, 0f));
            var ct = Label(chip.transform, RU ? "ОФОРМИТЬ" : "STYLE", 22, LobbyV2.Ink, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(150, 40)); ct.font = LobbyV2.HeavyI;
        }
        _nameT = Label(root, Nick, 60, Color.white, TextAnchor.MiddleLeft, new Vector2(X1 + 280, 270), new Vector2(560, 76));
        _nameT.font = LobbyV2.Heavy;
        float nameW = Mathf.Min(_nameT.preferredWidth, 420f);
        var edit = Btn(root, L("prof.edit"), false, new Vector2(X1 + nameW + 40 + 80, 270), new Vector2(160, 60), BeginEdit, null, 22);
        edit.name = "Btn_EditName";

        // level badge + XP bar
        int lv = CoinHud.Level, xp = CoinHud.Xp, need = CoinHud.XpToNext(lv);
        var circTex = Resources.Load<Texture2D>("UI/circle_mask");
        var badge = UI("LvBadge", root, typeof(Image)); Place(badge, new Vector2(0.5f, 0.5f), new Vector2(X1 + 36, 186), new Vector2(72, 72));
        var bim = badge.GetComponent<Image>(); bim.color = new Color(1f, 0.82f, 0.25f); bim.raycastTarget = false;
        if (circTex != null) bim.sprite = Sprite.Create(circTex, new Rect(0, 0, circTex.width, circTex.height), new Vector2(0.5f, 0.5f));
        var lt = Label(badge.transform, lv.ToString(), 36, new Color(0.12f, 0.06f, 0f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(72, 72)); lt.fontStyle = FontStyle.Bold;
        Label(root, L("prof.level") + " " + lv, 26, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(X1 + 90 + 150, 206), new Vector2(300, 34));
        var track = Card(root, "XpTrack", new Vector2(X1 + 90 + 230, 174), new Vector2(460, 20), new Color(1, 1, 1, 0.16f));
        var fill = UI("XpFill", track.transform, typeof(Image)); var frt = RT(fill); frt.anchorMin = new Vector2(0, 0); frt.anchorMax = new Vector2(Mathf.Clamp01(xp / (float)need), 1); frt.offsetMin = frt.offsetMax = Vector2.zero;
        var fim = fill.GetComponent<Image>(); fim.color = LobbyV2.Yel; fim.raycastTarget = false;
        Label(root, xp + " / " + need + " XP", 26, Color.white, TextAnchor.MiddleRight, new Vector2(X1 + 90 + 310, 206), new Vector2(300, 34));
        Label(root, Customize.Title, 28, new Color(1f, 0.82f, 0.25f), TextAnchor.MiddleLeft, new Vector2(X1 + 90 + 230, 128), new Vector2(460, 36));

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

    static void Badge(MatchLog.Entry e, out string text, out Color col, out string icon)
    {
        if (e.one && !e.left)   // #148: a one-round race shows its place, not «out in round 1»
        {
            text = (RU ? "Забег #" : "Race #") + e.place;
            col = e.won ? new Color(0.85f, 0.62f, 0.10f) : new Color(0.22f, 0.36f, 0.42f);
            icon = e.won ? "UI/ic_records" : "UI/ic_play";
            return;
        }
        Badge(e.reached, e.left, out text, out col, out icon);
    }
    static void Badge(string reached, bool left, out string text, out Color col, out string icon)
    {
        icon = "UI/ic_play";
        if (left) { text = L("prof.res.left"); col = new Color(0.35f, 0.33f, 0.40f); return; }
        switch (reached)
        {
            case "WIN":   text = L("prof.res.win");   col = new Color(0.85f, 0.62f, 0.10f); icon = "UI/ic_records"; return;
            case "FINAL": text = L("prof.res.final"); col = new Color(1f, 0.58f, 0.22f); icon = "UI/ic_records"; return;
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
        {   // U5: tap a row → match details sheet (a drag hands the press to the ScrollRect, so scrolling never opens it)
            var rb = row.AddComponent<Button>(); rb.targetGraphic = im;
            var cb = rb.colors; cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f); cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f); cb.fadeDuration = 0.06f; rb.colors = cb;
            rb.onClick.AddListener(() => { Sfx.Play("click"); _inst?.Details(e); });
            var chev = UI("Chev", row.transform, typeof(RawImage)); Place(chev, new Vector2(1, 0.5f), new Vector2(-6, 0), new Vector2(26, 26), new Vector2(1, 0.5f));
            var cr = chev.GetComponent<RawImage>(); cr.texture = Resources.Load<Texture2D>("UI2/ic_chev"); cr.color = new Color(1, 1, 1, 0.35f); cr.raycastTarget = false;
        }
        Badge(e, out var btxt, out var bcol, out var bic);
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
            sb.Append(r.field <= 4 ? L("prof.round.final") : (RU ? "Р" : "R") + r.r).Append(r.assist ? (RU ? " новичок" : " rookie") : " #" + r.place);   // review2 #104: assisted pass, not a fake place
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

    // ── MATCH DETAILS SHEET (U5) ───────────────────────────────────────────
    GameObject _sheet; RectTransform _sheetCard, _sheetFit; CanvasGroup _sheetCg; MatchLog.Entry _sheetE; float _sheetA = 1f, _sheetW = -1f;
    const float SheetW = 1640f, SheetH = 700f;

    void CloseSheet()
    {
        _sheetE = null; _styleOpen = false;
        if (_sheet != null) Destroy(_sheet);
        _sheet = null; _sheetCard = null; _sheetFit = null;
    }

    void SheetTick()
    {
        if (_sheet == null || _sheetFit == null) return;
        float w = _content.rect.width, h = _content.rect.height;
        if (Mathf.Abs(w - _sheetW) > 0.5f)
        {
            _sheetW = w;
            float k = Mathf.Min(1f, (w - 40f) / SheetW, (h - 120f) / SheetH); _sheetFit.localScale = new Vector3(k, k, 1f);
        }
        if (_sheetA < 1f)   // slides up ≤ 220 ms
        {
            _sheetA = Opts.ReduceMotion ? 1f : Mathf.Min(1f, _sheetA + Time.unscaledDeltaTime / 0.2f);
            float e = 1f - Mathf.Pow(1f - _sheetA, 3f);
            _sheetCg.alpha = e; _sheetCard.anchoredPosition = new Vector2(0f, (1f - e) * -SheetH);
        }
    }

    static string RoundName(MatchLog.RoundRec r) => r.field <= 4 ? L("prof.round.final") : (RU ? "Р" : "R") + r.r;
    static string Clock(float t) { int s = Mathf.RoundToInt(Mathf.Max(0f, t)); return (s / 60) + ":" + (s % 60).ToString("00"); }

    /// "R2: from #14 to #5" — the biggest climb between two rounds; otherwise the best relative finish.
    public static string BestMoment(MatchLog.Entry e)
    {
        var rs = new List<MatchLog.RoundRec>(e.rounds); rs.RemoveAll(r => r.assist); rs.Sort((a, b) => a.r.CompareTo(b.r));   // review2 #104: no «best moment» from an assisted pass
        if (rs.Count == 0) return "";
        if (e.won) return string.Format(L("prof.bm.win"), rs[rs.Count - 1].field > 0 ? rs[rs.Count - 1].field : 4);
        int bi = -1, gain = 0;
        for (int i = 1; i < rs.Count; i++) { int g = rs[i - 1].place - rs[i].place; if (g > gain) { gain = g; bi = i; } }
        if (bi > 0 && gain >= 2) return RoundName(rs[bi]) + ": " + string.Format(L("prof.bm.climb"), rs[bi - 1].place, rs[bi].place);
        MatchLog.RoundRec best = rs[0];
        foreach (var r in rs) if (r.field > 0 && best.field > 0 && r.place / (float)r.field < best.place / (float)best.field) best = r;
        return RoundName(best) + ": " + string.Format(L("prof.bm.place"), best.place, Mathf.Max(best.field, best.place));
    }

    void Details(MatchLog.Entry e, bool instant = false)
    {
        if (e == null) return;
        if (_sheet != null) Destroy(_sheet);
        _sheetE = e; _sheetW = -1f;
        _sheet = UI("MatchSheet", _content); Fill(RT(_sheet));
        _sheetCg = _sheet.AddComponent<CanvasGroup>();
        // dim: tap outside closes (the card is a sibling, so its taps never reach the dim's button)
        var dim = UI("Dim", _sheet.transform, typeof(Image), typeof(Button)); Fill(RT(dim));
        dim.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.72f);
        var db = dim.GetComponent<Button>(); db.transition = Selectable.Transition.None; db.onClick.AddListener(() => { Sfx.Play("click"); CloseSheet(); });
        var fitGo = UI("SheetFit", _sheet.transform); _sheetFit = RT(fitGo);
        _sheetFit.anchorMin = _sheetFit.anchorMax = _sheetFit.pivot = new Vector2(0.5f, 0f); _sheetFit.anchoredPosition = Vector2.zero; _sheetFit.sizeDelta = new Vector2(SheetW, SheetH);
        var card = Card(fitGo.transform, "Card", Vector2.zero, new Vector2(SheetW, SheetH + 24f), LobbyV2.Pan2, new Vector2(0.5f, 0f));
        card.rectTransform.pivot = new Vector2(0.5f, 0f); card.rectTransform.anchoredPosition = new Vector2(0, -24f); card.raycastTarget = true;
        _sheetCard = _sheetFit;
        var ct = card.transform;
        var edge = UI("TopEdge", ct, typeof(Image)); var er = Place(edge, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(SheetW - 24f, 6f), new Vector2(0.5f, 1f));
        edge.GetComponent<Image>().color = LobbyV2.Yel; edge.GetComponent<Image>().raycastTarget = false;
        var handle = Card(ct, "Handle", new Vector2(0, -26), new Vector2(120, 10), new Color(1, 1, 1, 0.25f), new Vector2(0.5f, 1f));

        // header: badge · portrait · hero + place · when / time / close
        Badge(e, out var btxt, out var bcol, out var bic);
        var b = Card(ct, "Badge", new Vector2(160, -96), new Vector2(240, 84), bcol, new Vector2(0, 1f));
        var ic = UI("Ic", b.transform, typeof(RawImage)); Place(ic, new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(40, 40));
        ic.GetComponent<RawImage>().texture = Resources.Load<Texture2D>(bic); ic.GetComponent<RawImage>().raycastTarget = false;
        var bt = Label(b.transform, btxt, 28, Color.white, TextAnchor.MiddleCenter, new Vector2(22, 0), new Vector2(176, 60));
        bt.resizeTextForBestFit = true; bt.resizeTextMinSize = 18; bt.resizeTextMaxSize = 28; bt.horizontalOverflow = HorizontalWrapMode.Wrap;
        var disc = Card(ct, "Disc", new Vector2(350, -96), new Vector2(100, 100), LobbyV2.In2, new Vector2(0, 1f));
        PortraitImg(disc.transform, e.hero, new Vector2(0, 2), 88);
        var h1 = Label(ct, HeroName(e.hero) + "  ·  " + string.Format(L("prof.place.fmt"), e.place, e.field), 40, Color.white, TextAnchor.MiddleLeft, new Vector2(420, -78), new Vector2(760, 50), new Vector2(0, 1f));
        h1.rectTransform.pivot = new Vector2(0, 0.5f); h1.font = LobbyV2.HeavyI;
        string when = DateTimeOffset.FromUnixTimeSeconds(e.t).ToLocalTime().ToString("dd.MM  HH:mm");
        var h2 = Label(ct, Ago(e.t, DateTimeOffset.UtcNow.ToUnixTimeSeconds()) + "  ·  " + when + "  ·  " + L("res.s.time") + " " + Clock(e.time), 24, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(420, -122), new Vector2(760, 34), new Vector2(0, 1f));
        h2.rectTransform.pivot = new Vector2(0, 0.5f);
        var x = UI("Close", ct, typeof(Image), typeof(Button)); Place(x, new Vector2(1f, 1f), new Vector2(-70, -90), new Vector2(92, 92));
        { var xi = x.GetComponent<Image>(); xi.sprite = LobbyV2.Cut(10); xi.type = Image.Type.Sliced; xi.pixelsPerUnitMultiplier = 2f; xi.color = LobbyV2.In2;
          x.GetComponent<Button>().targetGraphic = xi; x.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); CloseSheet(); }); x.AddComponent<ButtonHover>();
          ResultsPanel.Mark(x.transform, false, Vector2.zero, 40, Color.white); }

        // round timeline 32→16→8→4→1 (same widget as the results screen) + the map of each round under its node
        ResultsPanel.Timeline(ct, e, new Vector2(0, 30), 1300, 99f);
        var fields = ResultsPanel.Fields(e); int n = fields.Count; float step = 1300f / (n - 1);
        for (int i = 0; i < n; i++)
        {
            MatchLog.RoundRec rr = null;
            foreach (var r in e.rounds) if (r.field == fields[i] || (fields[i] > 4 && r.r == i + 1 && r.field > 4)) { rr = r; break; }
            if (rr == null || string.IsNullOrEmpty(rr.map) || fields[i] == 1) continue;
            var m = Label(ct, rr.map, 20, UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(-650f + step * i, 30 - 122), new Vector2(step - 12, 28));
            m.horizontalOverflow = HorizontalWrapMode.Wrap; m.resizeTextForBestFit = true; m.resizeTextMinSize = 14; m.resizeTextMaxSize = 20;
        }

        // best moment + match stats
        var strip = Card(ct, "Strip", new Vector2(-190, 114), new Vector2(1180, 120), LobbyV2.In2, new Vector2(0.5f, 0f));
        var star = UI("Star", strip.transform, typeof(RawImage)); Place(star, new Vector2(0, 0.5f), new Vector2(54, 18), new Vector2(40, 40));
        star.GetComponent<RawImage>().texture = Resources.Load<Texture2D>("UI2/ic_star"); star.GetComponent<RawImage>().color = LobbyV2.Yel; star.GetComponent<RawImage>().raycastTarget = false;
        var bm = Label(strip.transform, L("prof.bm") + "   " + BestMoment(e), 30, LobbyV2.Yel, TextAnchor.MiddleLeft, new Vector2(90, 18), new Vector2(1100, 44), new Vector2(0, 0.5f));
        bm.rectTransform.pivot = new Vector2(0, 0.5f); bm.font = LobbyV2.Bold;
        string stats = L("res.s.jumps") + " " + e.jumps + "   ·   " + L("res.s.dashes") + " " + e.dashes + "   ·   " + L("res.s.falls") + " " + e.falls
            + "   ·   +" + e.coins + " " + L("prof.coins") + "   ·   +" + e.xp + " XP";
        var st = Label(strip.transform, stats, 24, LobbyV2.Txt, TextAnchor.MiddleLeft, new Vector2(90, -24), new Vector2(1100, 34), new Vector2(0, 0.5f));
        st.rectTransform.pivot = new Vector2(0, 0.5f);
        // rematch: same hero, straight into a match (what PLAY does)
        var rem = Btn(ct, L("prof.rematch"), true, new Vector2(-220, 114), new Vector2(340, 120), () =>
        {
            CharacterRunner.PlayerChoice = Mathf.Abs(e.hero) % CharacterRunner.SETS.Length;
            CloseSheet(); Close(); LobbyV2.HomeFromPanel(); MainMenuManager.QuickRace();
        }, new Vector2(1f, 0f), 40);

        _sheet.transform.SetAsLastSibling();
        _sheetA = instant ? 1f : 0f; SheetTick();
        if (instant) { _sheetCg.alpha = 1f; _sheetCard.anchoredPosition = Vector2.zero; }
    }

    // ── STATS (U6) ─────────────────────────────────────────────────────────
    void Stats(RectTransform root)
    {
        var all = MatchLog.All();
        // totals (career records → nothing resets)
        float bt = GameStats.BestTime;
        string[] vals = { GameStats.Games.ToString(), GameStats.Wins.ToString(), GameStats.Podiums.ToString(), GameStats.Rounds.ToString(), bt > 0 ? Clock(bt) : "-" };
        string[] labs = { L("prof.matches"), L("prof.wins"), L("prof.st.top3"), L("prof.st.rounds"), L("prof.st.besttime") };
        for (int i = 0; i < 5; i++)
        {
            var tile = Card(root, "Total" + i, new Vector2(-576 + i * 288, 262), new Vector2(268, 140), i == 1 ? LobbyV2.Hex(0x2d3548, 0.97f) : UIKit.Glass);
            var v = Label(tile.transform, vals[i], 54, i == 1 ? UIKit.Pink : UIKit.Cream, TextAnchor.MiddleCenter, new Vector2(0, 16), new Vector2(256, 72)); v.font = LobbyV2.Heavy;
            var l = Label(tile.transform, labs[i], 22, UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(0, -42), new Vector2(256, 30));
            l.horizontalOverflow = HorizontalWrapMode.Wrap; l.resizeTextForBestFit = true; l.resizeTextMinSize = 14; l.resizeTextMaxSize = 22;
        }
        if (all.Count == 0)
        {
            var box = Card(root, "Empty", new Vector2(0, -150), new Vector2(1420, 520), UIKit.Glass);
            Label(box.transform, L("prof.hist.empty"), 40, UIKit.Cream, TextAnchor.MiddleCenter, new Vector2(0, 90), new Vector2(1300, 60));
            Label(box.transform, L("prof.st.empty"), 26, UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(0, 30), new Vector2(1300, 40));
            Btn(box.transform, L("prof.play"), true, new Vector2(0, -90), new Vector2(340, 96), () => { Close(); MainMenuManager.QuickRace(); }, null, 40);
            return;
        }

        // per-hero table (from the match log: last ≤ 50 matches)
        var tab = Card(root, "HeroTable", new Vector2(-365, -140), new Vector2(690, 580), UIKit.Glass);
        var tt = tab.transform;
        Label(tt, string.Format(L("prof.st.heroes"), all.Count), 24, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(30, -36), new Vector2(630, 32), new Vector2(0, 1f)).rectTransform.pivot = new Vector2(0, 0.5f);
        float[] cx = { 300, 440, 580 };
        string[] hd = { L("prof.matches"), L("prof.wins"), L("prof.best") };
        for (int c = 0; c < 3; c++)
        {
            var hl = Label(tt, hd[c], 18, UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(cx[c], -80), new Vector2(136, 26), new Vector2(0, 1f));
            hl.resizeTextForBestFit = true; hl.resizeTextMinSize = 12; hl.resizeTextMaxSize = 18; hl.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
        int H = CharacterRunner.SETS.Length;
        int[] hm = new int[H], hw = new int[H], hb = new int[H];
        foreach (var e in all) { int h = Mathf.Abs(e.hero) % H; hm[h]++; if (e.won) hw[h]++; if (!e.left && (hb[h] == 0 || e.place < hb[h])) hb[h] = e.place; }
        var order = new List<int>(); for (int i = 0; i < H; i++) order.Add(i);
        order.Sort((a, c2) => hm[c2] != hm[a] ? hm[c2].CompareTo(hm[a]) : a.CompareTo(c2));
        for (int k = 0; k < Mathf.Min(5, H); k++)
        {
            int h = order[k]; float y = -142 - k * 86;
            var row = Card(tt, "HRow" + k, new Vector2(345, y), new Vector2(650, 78), k % 2 == 0 ? LobbyV2.In2 : new Color(1, 1, 1, 0.03f), new Vector2(0, 1f));
            var d = Card(row.transform, "Disc", new Vector2(44, 0), new Vector2(64, 64), LobbyV2.Pan2, new Vector2(0, 0.5f));
            PortraitImg(d.transform, h, new Vector2(0, 2), 58);
            var hn = Label(row.transform, HeroName(h), 28, hm[h] > 0 ? Color.white : UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(90, 0), new Vector2(170, 40), new Vector2(0, 0.5f));
            hn.rectTransform.pivot = new Vector2(0, 0.5f); hn.font = LobbyV2.HeavyI;
            string[] cv = { hm[h].ToString(), hw[h].ToString(), hb[h] > 0 ? "#" + hb[h] : "-" };
            for (int c = 0; c < 3; c++)
            {
                var v = Label(row.transform, cv[c], 30, c == 2 && hb[h] == 1 ? LobbyV2.Yel : (hm[h] > 0 ? Color.white : UIKit.Muted), TextAnchor.MiddleCenter, new Vector2(cx[c] - 25, 0), new Vector2(130, 40), new Vector2(0, 0.5f));
                v.font = LobbyV2.Bold;
            }
        }

        // sparkline: place in the last 10 matches (oldest → newest, #1 at the top)
        var sp = Card(root, "Spark", new Vector2(365, 20), new Vector2(690, 260), UIKit.Glass);
        var spt = sp.transform;
        int cnt = Mathf.Min(10, all.Count);
        Label(spt, string.Format(L("prof.st.spark"), cnt), 24, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(30, -32), new Vector2(630, 32), new Vector2(0, 1f)).rectTransform.pivot = new Vector2(0, 0.5f);
        int maxF = 4; for (int i = 0; i < cnt; i++) maxF = Mathf.Max(maxF, all[i].field);
        var plot = UI("Plot", spt); var pr = Place(plot, new Vector2(0.5f, 0.5f), new Vector2(20, -18), new Vector2(560, 150));
        Label(spt, "#1", 18, UIKit.Muted, TextAnchor.MiddleRight, new Vector2(-306, 57), new Vector2(60, 24));
        Label(spt, "#" + maxF, 18, UIKit.Muted, TextAnchor.MiddleRight, new Vector2(-306, -93), new Vector2(60, 24));
        for (int gl = 0; gl < 2; gl++) { var g2 = Card(plot.transform, "Grid", new Vector2(0, gl == 0 ? 75 : -75), new Vector2(560, 2), new Color(1, 1, 1, 0.10f)); }
        var pts = new Vector2[cnt];
        for (int i = 0; i < cnt; i++)
        {
            var e = all[cnt - 1 - i];
            float t = maxF > 1 ? (Mathf.Clamp(e.place, 1, maxF) - 1f) / (maxF - 1f) : 0f;
            float px = cnt > 1 ? -260f + 520f * i / (cnt - 1) : 0f;
            pts[i] = new Vector2(px, 75f - 150f * Mathf.Sqrt(t));   // sqrt: the top places get more room
        }
        for (int i = 1; i < cnt; i++)
        {
            Vector2 a = pts[i - 1], c2 = pts[i], mid = (a + c2) * 0.5f, dv = c2 - a;
            var seg = UI("Seg", plot.transform, typeof(Image)); Place(seg, new Vector2(0.5f, 0.5f), mid, new Vector2(dv.magnitude, 5f));
            seg.GetComponent<Image>().color = new Color(1f, 0.82f, 0.23f, 0.7f); seg.GetComponent<Image>().raycastTarget = false;
            seg.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dv.y, dv.x) * Mathf.Rad2Deg);
        }
        var circ = Resources.Load<Texture2D>("UI/circle_mask");
        Sprite cs = circ != null ? Sprite.Create(circ, new Rect(0, 0, circ.width, circ.height), new Vector2(0.5f, 0.5f)) : null;
        for (int i = 0; i < cnt; i++)
        {
            var e = all[cnt - 1 - i];
            var dot = UI("Dot", plot.transform, typeof(Image)); Place(dot, new Vector2(0.5f, 0.5f), pts[i], new Vector2(20, 20));
            var di = dot.GetComponent<Image>(); di.sprite = cs; di.raycastTarget = false;
            di.color = e.won ? LobbyV2.Yel : e.left ? UIKit.Muted : Color.white;
            var pl = Label(plot.transform, e.won ? "1" : e.place.ToString(), 18, e.won ? LobbyV2.Yel : LobbyV2.Txt, TextAnchor.MiddleCenter, pts[i] + new Vector2(0, pts[i].y > 40 ? -24 : 24), new Vector2(50, 24));
        }

        // 5 skill bars (0–100)
        int rp = 0, rq = 0, fin = 0, nn = 0; float pos = 0f, tm = 0f; int dsh = 0, fl = 0, posN = 0;
        foreach (var e in all)
        {
            nn++; if (e.won || e.reached == "FINAL") fin++;
            int c = e.rounds.Count; bool through = e.won || e.left;
            rp += e.left ? c + 1 : c; rq += through ? c : Mathf.Max(0, c - 1);
            foreach (var r in e.rounds) if (r.field > 1) { pos += 1f - (Mathf.Clamp(r.place, 1, r.field) - 1f) / (r.field - 1f); posN++; }
            tm += e.time; dsh += e.dashes; fl += e.falls;
        }
        float mins = Mathf.Max(0.5f, tm / 60f);
        float[] val = {
            posN > 0 ? pos / posN : 0f,
            rp > 0 ? rq / (float)rp : 0f,
            Mathf.Clamp01(dsh / mins / 12f),
            Mathf.Clamp01(1f - fl / mins / 3f),
            nn > 0 ? fin / (float)nn : 0f };
        string[] bl = { L("prof.st.speed"), L("prof.st.survive"), L("prof.st.dash"), L("prof.st.nofall"), L("prof.st.finals") };
        var bars = Card(root, "Bars", new Vector2(365, -280), new Vector2(690, 300), UIKit.Glass);
        for (int i = 0; i < 5; i++)
        {
            float y = 112 - i * 56;
            var l = Label(bars.transform, bl[i], 24, LobbyV2.Txt, TextAnchor.MiddleLeft, new Vector2(-325, y), new Vector2(220, 34));
            l.rectTransform.pivot = new Vector2(0, 0.5f); l.resizeTextForBestFit = true; l.resizeTextMinSize = 14; l.resizeTextMaxSize = 24;
            var tr = Card(bars.transform, "Track" + i, new Vector2(70, y), new Vector2(330, 18), new Color(1, 1, 1, 0.12f));
            var f = UI("Fill", tr.transform, typeof(Image)); var frt = RT(f); frt.anchorMin = Vector2.zero; frt.anchorMax = new Vector2(Mathf.Max(0.02f, val[i]), 1); frt.offsetMin = frt.offsetMax = Vector2.zero;
            f.GetComponent<Image>().color = i == 0 ? LobbyV2.Yel : i == 4 ? UIKit.Pink : LobbyV2.Gem; f.GetComponent<Image>().raycastTarget = false;
            var pv = Label(bars.transform, Mathf.RoundToInt(val[i] * 100f) + "%", 26, Color.white, TextAnchor.MiddleRight, new Vector2(300, y), new Vector2(110, 34));
            pv.font = LobbyV2.Bold;
        }
    }

    // ── ACHIEVEMENTS (U7 + U8) ─────────────────────────────────────────────
    static void AchBadge(Transform p, int n)
    {
        var b = UI("Badge", p, typeof(Image)); Place(b, new Vector2(1f, 1f), new Vector2(-6, -6), new Vector2(40, 40));
        var bi = b.GetComponent<Image>(); bi.sprite = LobbyV2.Cut(6); bi.type = Image.Type.Sliced; bi.pixelsPerUnitMultiplier = 2f;
        bi.color = LobbyV2.Hex(0xff4d5e); bi.raycastTarget = false;
        var t = Label(b.transform, n.ToString(), 24, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(40, 40)); t.font = LobbyV2.Heavy;
    }

    internal static void AchDemo()
    {
        if (PlayerPrefs.GetInt("ach_c_dash", 0) > 0) return;
        Achievements.Bump("dash", 1240); Achievements.Bump("jump", 860); Achievements.Bump("hop", 120); Achievements.Bump("wall", 34);
        Achievements.Bump("super", 12); Achievements.Bump("secret", 4); Achievements.Bump("coin", 230); Achievements.Bump("round1", 2);
        Achievements.Bump("final", 1); Achievements.Bump("days", 3); Achievements.Bump("fall", 41); Achievements.Bump("sec", 1500);
        Achievements.Save();
        PlayerPrefs.SetInt("ach_t_dash", 1); PlayerPrefs.SetInt("ach_t_jump", 1); PlayerPrefs.SetInt("ach_t_wall", 1);
        PlayerPrefs.SetInt("ach_t_secret", 1); PlayerPrefs.SetInt("ach_t_fall", 1); PlayerPrefs.SetInt("ach_t_minutes", 2);
        PlayerPrefs.SetInt("ach_init", 1);
        foreach (var d in Achievements.ALL) PlayerPrefs.SetInt("ach_seen_" + d.id, Achievements.Reached(d));
        PlayerPrefs.Save();
    }

    void Ach(RectTransform root)
    {
        bool ru = RU;
        // point track with 4 milestone rewards
        int pts = Achievements.Points, ms = Achievements.MilestonesClaimed, top = Achievements.MS_PTS[Achievements.MS_PTS.Length - 1];
        var tr = Card(root, "Track", new Vector2(0, 296), new Vector2(1420, 126), UIKit.Glass);
        var tt = tr.transform;
        var cap = Label(tt, ru ? "ОЧКИ ДОСТИЖЕНИЙ" : "ACHIEVEMENT POINTS", 22, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(34, 32), new Vector2(300, 30), new Vector2(0, 0.5f));
        cap.rectTransform.pivot = new Vector2(0, 0.5f);
        var pv = Label(tt, pts.ToString(), 56, Color.white, TextAnchor.MiddleLeft, new Vector2(34, -16), new Vector2(200, 66), new Vector2(0, 0.5f));
        pv.rectTransform.pivot = new Vector2(0, 0.5f); pv.font = LobbyV2.Heavy;
        var pm = Label(tt, "/ " + top, 28, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(40 + pv.preferredWidth, -22), new Vector2(120, 40), new Vector2(0, 0.5f));
        pm.rectTransform.pivot = new Vector2(0, 0.5f);
        const float BX = -330f, BW = 700f;
        var track = Card(tt, "Bar", new Vector2(BX + BW * 0.5f, 12), new Vector2(BW, 16), new Color(1, 1, 1, 0.12f));
        var fill = UI("Fill", track.transform, typeof(Image)); var fr = RT(fill); fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(Mathf.Clamp01(pts / (float)top), 1); fr.offsetMin = fr.offsetMax = Vector2.zero;
        fill.GetComponent<Image>().color = LobbyV2.Yel; fill.GetComponent<Image>().raycastTarget = false;
        for (int m = 0; m < Achievements.MS_PTS.Length; m++)
        {
            float x = BX + BW * Achievements.MS_PTS[m] / (float)top;
            bool got = m < ms, ready = !got && pts >= Achievements.MS_PTS[m];
            var node = Card(tt, "Ms" + m, new Vector2(x, 12), new Vector2(38, 38), got ? LobbyV2.Yel : ready ? Color.white : LobbyV2.In2);
            var ni = LobbyV2.Icon(node.transform, got ? "star" : ready ? "bag" : "lock", 24, got || ready ? LobbyV2.Ink : LobbyV2.Mut);
            var nl = Label(tt, Achievements.MS_PTS[m].ToString(), 18, got ? LobbyV2.Yel : UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(x, 46), new Vector2(80, 24));
            var rl = Label(tt, Achievements.MilestoneLabel(m, ru), 17, ready ? Color.white : UIKit.Muted, TextAnchor.UpperCenter, new Vector2(x, -38), new Vector2(200, 30));
            rl.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
        if (ms < Achievements.MS_PTS.Length && pts >= Achievements.MS_PTS[ms])
            Btn(tt, ru ? "ЗАБРАТЬ" : "CLAIM", true, new Vector2(-130, 0), new Vector2(210, 80), () =>
            {
                int c0 = CoinHud.Coins; Achievements.ClaimMilestone(); Sfx.Play("coin", 1f, 0f, 0f); Rebuild(); CountUp(c0);
            }, new Vector2(1f, 0.5f), 32);
        else
        {
            var nx = Label(tt, ms >= Achievements.MS_PTS.Length ? (ru ? "ВСЁ СОБРАНО" : "ALL CLAIMED") : (ru ? "СЛЕДУЮЩАЯ НАГРАДА: " : "NEXT REWARD: ") + (ms < Achievements.MS_PTS.Length ? Achievements.MS_PTS[ms].ToString() : ""),
                20, UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(-130, 0), new Vector2(230, 80), new Vector2(1f, 0.5f));
            nx.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        // grid 4 × 6
        var defs = Achievements.ALL;
        for (int i = 0; i < defs.Length; i++)
        {
            var d = defs[i]; int col = i % 4, row = i / 4;
            int reached = Achievements.Reached(d), claimed = Achievements.Claimed(d), val = Achievements.Value(d);
            bool claim = reached > claimed, locked = reached == 0;
            var pos = new Vector2(-534 + col * 356, 160 - row * 118);
            var card = Card(root, "Ach_" + d.id, pos, new Vector2(346, 110), claim ? LobbyV2.Hex(0x2d3548, 0.97f) : UIKit.Glass);
            var ct = card.transform;
            var cg = card.gameObject.AddComponent<CanvasGroup>(); cg.alpha = locked && !claim ? 0.62f : 1f;
            var medal = Card(ct, "Medal", new Vector2(46, 0), new Vector2(70, 70), Achievements.TIER_COL[reached], new Vector2(0, 0.5f));
            var mi = LobbyV2.Icon(medal.transform, locked ? "lock" : d.icon, 42, locked ? LobbyV2.Txt : LobbyV2.Ink);
            // tier pips
            for (int k = 0; k < 3; k++)
            {
                var pip = Card(ct, "Pip" + k, new Vector2(-16 - (2 - k) * 20, -16), new Vector2(14, 14), k < reached ? Achievements.TIER_COL[k + 1] : new Color(1, 1, 1, 0.14f), new Vector2(1f, 1f));
            }
            var title = Label(ct, ru ? d.ru : d.en, 26, Color.white, TextAnchor.MiddleLeft, new Vector2(98, 30), new Vector2(178, 32), new Vector2(0, 0.5f));
            title.rectTransform.pivot = new Vector2(0, 0.5f); title.font = LobbyV2.HeavyI;
            title.horizontalOverflow = HorizontalWrapMode.Wrap; title.resizeTextForBestFit = true; title.resizeTextMinSize = 16; title.resizeTextMaxSize = 26;
            int next = reached >= 3 ? d.t[2] : d.t[reached];
            var desc = Label(ct, string.Format(ru ? d.dru : d.den, next), 18, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(98, 0), new Vector2(236, 26), new Vector2(0, 0.5f));
            desc.rectTransform.pivot = new Vector2(0, 0.5f); desc.font = LobbyV2.Semi;
            desc.horizontalOverflow = HorizontalWrapMode.Wrap; desc.resizeTextForBestFit = true; desc.resizeTextMinSize = 12; desc.resizeTextMaxSize = 18;
            if (claim)
            {
                int coins = 0; for (int k = claimed; k < reached; k++) coins += Achievements.TIER_COINS[k];
                var dd = d;
                Btn(ct, (ru ? "ЗАБРАТЬ  +" : "CLAIM  +") + coins, true, new Vector2(98 + 118, -30), new Vector2(236, 40), () =>
                {
                    int c0 = CoinHud.Coins; Achievements.Claim(dd); Sfx.Play("coin", 1f, 0f, 0f); Rebuild(); CountUp(c0);
                }, new Vector2(0, 0.5f), 22);
            }
            else
            {
                float f = reached >= 3 ? 1f : Mathf.Clamp01(val / (float)next);
                var bar = Card(ct, "Bar", new Vector2(98 + 76, -30), new Vector2(152, 12), new Color(1, 1, 1, 0.12f), new Vector2(0, 0.5f));
                var bf = UI("Fill", bar.transform, typeof(Image)); var bfr = RT(bf); bfr.anchorMin = Vector2.zero; bfr.anchorMax = new Vector2(Mathf.Max(0.03f, f), 1); bfr.offsetMin = bfr.offsetMax = Vector2.zero;
                bf.GetComponent<Image>().color = reached >= 3 ? LobbyV2.Yel : reached > 0 ? Achievements.TIER_COL[reached] : LobbyV2.Gem; bf.GetComponent<Image>().raycastTarget = false;
                string vs = reached >= 3 ? Achievements.TierName(3, ru) : Mathf.Min(val, next) + "/" + next;
                var vl = Label(ct, vs, 18, reached >= 3 ? LobbyV2.Yel : LobbyV2.Txt, TextAnchor.MiddleRight, new Vector2(-14, -30), new Vector2(86, 24), new Vector2(1f, 0.5f));
                vl.rectTransform.pivot = new Vector2(1f, 0.5f); vl.font = LobbyV2.Bold;
                vl.resizeTextForBestFit = true; vl.resizeTextMinSize = 11; vl.resizeTextMaxSize = 18; vl.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
        }
    }

    /// U8: header coins count up from c0 to the new balance (0.6 s) after a claim.
    void CountUp(int c0)
    {
        if (_head == null || _head.coins == null || !gameObject.activeInHierarchy) return;
        StartCoroutine(CountUpCo(c0, CoinHud.Coins));
    }
    System.Collections.IEnumerator CountUpCo(int a, int b)
    {
        var t = _head != null ? _head.coins : null; float s = 0f;
        while (t != null && s < 0.6f)
        {
            s += Time.unscaledDeltaTime; float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(s / 0.6f), 3f);
            int v = Mathf.RoundToInt(Mathf.Lerp(a, b, k));
            t.text = v >= 1000 ? (v / 1000) + " " + (v % 1000).ToString("000") : v.ToString();
            t.transform.localScale = Vector3.one * (1f + 0.15f * (1f - k));
            yield return null;
        }
        if (t != null) t.transform.localScale = Vector3.one;
    }
}
