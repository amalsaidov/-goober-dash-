using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// D1 (Kris 23.12 14:53/14:56, mockup C3e): the new lobby chrome, built at runtime on top of MainMenuPanel.
/// Top bar: profile (avatar · name · level · XP → Profile), friends chip, coins+, gems+, mail, settings.
/// Left: event + pass banners. Bottom-right: ONE widget "mode tabs + mode info + PLAY". Bottom: 6-tile nav.
/// Quality: cut-corner panels are procedural 9-slice sprites drawn at 2x (corners never stretch), Fira Sans Condensed
/// dynamic fonts (glyphs rasterised at the real screen size → crisp at any scale, Cyrillic included), 128 px icons with
/// mipmaps, everything anchored inside Screen.safeArea; the canvas scaler (1920x1080, AspectFit) does the rest.
/// The old lobby pieces (MM_*/LH_*) stay alive but hidden, so their logic keeps working. ?lobby=old shows the old one.
public partial class LobbyV2 : MonoBehaviour
{
    static readonly Color Yel = Hex(0xffd23a), Ink = Hex(0x10131a), Txt = Hex(0xf3f5f9), Mut = Hex(0xa3abbd),
        Pan = Hex(0x141924, 0.97f), Btn = Hex(0x1b2130, 0.97f), In2 = Hex(0x242b3c), Dark = Hex(0x0b0e15, 0.9f), Gem = Hex(0x7fd8ff);
    static Color Hex(int h, float a = 1f) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f, a);

    public static LobbyV2 Instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Application.isBatchMode) return;
        if ((Application.absoluteURL ?? "").Contains("lobby=old")) return;
        var p = UIManager.Instance != null ? UIManager.Instance.mainMenuPanel : null;
        if (p == null) foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>()) if (go.name == "MainMenuPanel" && go.scene.IsValid()) { p = go; break; }
        if (p != null && p.GetComponent<LobbyV2>() == null) p.AddComponent<LobbyV2>();
    }

    // ── kit ─────────────────────────────────────────────────────────────────────────────────────
    static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();
    internal static Font F(string n)
    {
        if (_fonts.TryGetValue(n, out var f) && f != null) return f;
        f = Resources.Load<Font>("Fonts/FiraSansCondensed-" + n); if (f == null) f = UIKit.Font();
        _fonts[n] = f; return f;
    }
    static Font Heavy => F("BlackItalic");
    static Font HeavyI => F("ExtraBoldItalic");
    static Font Bold => F("Bold");
    static Font Semi => F("SemiBold");

    static readonly Dictionary<int, Sprite> _cut = new Dictionary<int, Sprite>();
    /// Panel with the top-left and bottom-right corners cut at 45°, k ref-units deep. Drawn at 2x, 4x4 supersampled.
    internal static Sprite Cut(int k)
    {
        if (_cut.TryGetValue(k, out var s) && s != null) return s;
        int c = Mathf.Max(1, k) * 2, n = c * 2 + 8;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "cut" + k };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int hit = 0;
                for (int j = 0; j < 4; j++)
                    for (int i = 0; i < 4; i++)
                    {
                        float sx = x + (i + 0.5f) / 4f, sy = y + (j + 0.5f) / 4f;
                        if (sx + (n - sy) < c) continue;          // top-left cut
                        if ((n - sx) + sy < c) continue;          // bottom-right cut
                        hit++;
                    }
                px[y * n + x] = new Color32(255, 255, 255, (byte)(hit * 255 / 16));
            }
        tex.SetPixels32(px); tex.Apply(false, true);
        s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(c + 2, c + 2, c + 2, c + 2));
        _cut[k] = s; return s;
    }
    static Texture2D _fade;
    static Texture2D Fade()
    {
        if (_fade != null) return _fade;
        _fade = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var p = new Color32[128];
        for (int i = 0; i < 128; i++) { float t = i / 127f; float a = t < 0.34f ? 1f - 0.06f * (t / 0.34f) : Mathf.Lerp(0.94f, 0.12f, (t - 0.34f) / 0.66f); p[i] = new Color32(255, 255, 255, (byte)(a * 255)); }
        _fade.SetPixels32(p); _fade.Apply(false, true); return _fade;
    }

    static GameObject Go(string n, Transform p, params Type[] t)
    {
        var l = new List<Type> { typeof(RectTransform) }; l.AddRange(t);
        var g = new GameObject(n, l.ToArray()); g.layer = p.gameObject.layer; g.transform.SetParent(p, false); return g;
    }
    static RectTransform Place(GameObject g, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; return r;
    }
    static void Stretch(RectTransform r, float l = 0, float b = 0, float rr = 0, float t = 0)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rr, -t);
    }
    static Image Panel(Transform p, string n, Color c, int k, bool button = false)
    {
        var g = button ? Go(n, p, typeof(Image), typeof(Button)) : Go(n, p, typeof(Image));
        var img = g.GetComponent<Image>(); img.sprite = Cut(k); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 2f; img.color = c;
        img.raycastTarget = button;
        if (button) { var b = g.GetComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None; }
        return img;
    }
    static Text T(Transform p, string s, int size, Color c, Font f, TextAnchor a = TextAnchor.MiddleLeft)
    {
        var t = Go("T", p, typeof(Text)).GetComponent<Text>();
        t.font = f; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = false;
        return t;
    }
    static RawImage Icon(Transform p, string n, float size, Color c)
    {
        var g = Go("ic_" + n, p, typeof(RawImage)); var ri = g.GetComponent<RawImage>();
        ri.texture = Resources.Load<Texture2D>(n.Contains("/") ? n : "UI2/ic_" + n); ri.color = c; ri.raycastTarget = false;
        ((RectTransform)g.transform).sizeDelta = new Vector2(size, size); return ri;
    }
    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    static string L(string en, string ru) => Ru ? ru : en;
    static void Click(Button b, Action a) { b.onClick.AddListener(() => { Sfx.Play("click", 0.7f); a(); }); }

    // ── state ───────────────────────────────────────────────────────────────────────────────────
    RectTransform _root, _safe, _nav, _friends, _right, _toast;
    Text _name, _lvl, _coins, _gems, _frText, _evCap, _evPts, _psTitle, _psPts, _modeTitle, _chPlayers, _chRounds, _chMap, _toastT;
    RectTransform _lvlBox, _xpBox, _xpFill, _evFill, _psFill, _coinChip, _gemChip, _chipRow, _frBtn;
    RawImage _ava, _modeArt; readonly RawImage[] _frAva = new RawImage[3];
    readonly List<RectTransform> _tiles = new List<RectTransform>();
    GameObject _shopBadge, _friendsBadge, _mailBadge, _passBadge, _passNavBadge; Text _shopBadgeT, _friendsBadgeT, _mailBadgeT, _passBadgeT, _passNavBadgeT;
    readonly List<Image> _tabs = new List<Image>(); readonly List<RawImage> _tabIc = new List<RawImage>();
    float _toastT0 = -9f, _poll, _lastW = -1f; Rect _lastSafe; bool _built;

    static readonly HashSet<string> Hide = new HashSet<string> {
        "MM_ProfilePill", "MM_Avatar", "MM_AvatarImg", "MM_Ring", "MM_Name", "MM_Xp", "MM_Lvl", "MM_CoinPill", "MM_Settings",
        "MM_Bar", "MM_Ver", "MM_PartySlot0", "MM_PartySlot1", "MM_Records", "MM_Maps", "MM_Heroes", "MM_Multi", "MM_Create", "MM_Community" };

    void Awake() { Instance = this; }
    void OnEnable() { LocalizationManager.OnLanguageChanged += Rebuild; _poll = 0f; if (LobbyScene.Instance != null) LobbyScene.Instance.gameObject.SetActive(true); }
    void OnDisable() { CloseStub(); CloseModes(); LocalizationManager.OnLanguageChanged -= Rebuild; if (LobbyScene.Instance != null) LobbyScene.Instance.gameObject.SetActive(false); }

    /// D2: the live festival-street scene sits right above the static menu backdrop (below the scrim and every panel).
    /// ?scene=0 keeps the old static hero over the shrine picture.
    void EnsureScene()
    {
        if (LobbyScene.Instance != null || (Application.absoluteURL ?? "").Contains("scene=0")) return;
        var root = transform.parent; if (root == null) return;
        var bg = root.Find("MenuBackground");
        var sc = LobbyScene.Create(root, bg != null ? bg.GetSiblingIndex() + 1 : 0);
        sc.gameObject.SetActive(gameObject.activeInHierarchy);
    }
    void Start() { Build(); }
    void Rebuild() { var sk = _stubKey; CloseStub(); CloseModes(); if (_modes != null) Destroy(_modes.gameObject); _modes = null; if (_root != null) Destroy(_root.gameObject); _root = null; _lastW = -1f; Build(); if (sk != null) OpenStub(sk); }

    void LateUpdate()
    {
        if (!_built) return;
        // the old pieces stay hidden even when their own scripts toggle them back on
        for (int i = 0; i < transform.childCount; i++)
        {
            var c = transform.GetChild(i);
            if (c == _root) continue;
            if (c.gameObject.activeSelf && (Hide.Contains(c.name) || c.name.StartsWith("LH_") || (c.name == "MM_Hero" && LobbyScene.Instance != null))) c.gameObject.SetActive(false);
        }
        if (_root.GetSiblingIndex() != transform.childCount - 1) _root.SetAsLastSibling();
        if (Screen.safeArea != _lastSafe) ApplySafe();
        float w = _safe.rect.width;
        if (Mathf.Abs(w - _lastW) > 0.5f) { _lastW = w; Layout(); }
        if ((_poll -= Time.unscaledDeltaTime) <= 0f) { _poll = 0.5f; Refresh(); }
        ModesAnim(); StubAnim();
        if (_toast != null)
        {
            float a = Time.unscaledTime - _toastT0;
            bool on = a < 1.6f; if (_toast.gameObject.activeSelf != on) _toast.gameObject.SetActive(on);
            if (on) _toast.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(a / 0.12f) * Mathf.Clamp01((1.6f - a) / 0.3f);
        }
    }

    void ApplySafe()
    {
        _lastSafe = Screen.safeArea;
        if (Screen.width <= 0 || Screen.height <= 0) return;
        var s = _lastSafe;
        _safe.anchorMin = new Vector2(s.xMin / Screen.width, s.yMin / Screen.height);
        _safe.anchorMax = new Vector2(s.xMax / Screen.width, s.yMax / Screen.height);
        _safe.offsetMin = _safe.offsetMax = Vector2.zero;
        _lastW = -1f;
    }

    // ── build ───────────────────────────────────────────────────────────────────────────────────
    void Build()
    {
        var rg = Go("L2", transform); _root = (RectTransform)rg.transform; Stretch(_root);
        _safe = (RectTransform)Go("Safe", _root).transform; _lastSafe = new Rect(-1, -1, 0, 0); ApplySafe();
        EnsureScene();
        BuildProfile(); BuildFriends(); BuildRight(); BuildBanners(); BuildMode(); BuildNav(); BuildToast();
        // the centre hero stands on the nav otherwise: lift it above the bar (no flip, same art)
        var hero = transform.Find("MM_Hero") as RectTransform;
        if (hero != null && hero.anchoredPosition.y < 170f) { hero.anchoredPosition = new Vector2(hero.anchoredPosition.x, 178f); hero.localScale = Vector3.one * 0.92f; }
        _built = true; Refresh(); Layout();
    }

    void BuildProfile()
    {
        var p = Panel(_safe, "L2_Profile", Dark, 14, true);
        Place(p.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -40), new Vector2(470, 112));
        Click(p.GetComponent<Button>(), () => ProfilePanel.Show());
        var fr = Go("Ava", p.transform, typeof(Image)); fr.GetComponent<Image>().color = Yel; fr.GetComponent<Image>().raycastTarget = false;
        Place(fr, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(88, 88));
        var bg = Go("bg", fr.transform, typeof(Image)); bg.GetComponent<Image>().color = Hex(0x2b2236); bg.GetComponent<Image>().raycastTarget = false; Stretch((RectTransform)bg.transform, 4, 4, 4, 4);
        _ava = Go("img", fr.transform, typeof(RawImage)).GetComponent<RawImage>(); _ava.raycastTarget = false; Stretch(_ava.rectTransform, 4, 4, 4, 4);
        _name = T(p.transform, "", 36, Txt, Heavy);
        Place(_name.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(120, -10), new Vector2(290, 50));
        _name.horizontalOverflow = HorizontalWrapMode.Wrap; _name.resizeTextForBestFit = true; _name.resizeTextMaxSize = 36; _name.resizeTextMinSize = 20;
        var lb = Panel(p.transform, "Lvl", Yel, 6); _lvlBox = Place(lb.gameObject, new Vector2(0, 0), new Vector2(0, 0), new Vector2(120, 16), new Vector2(80, 34));
        _lvl = T(lb.transform, "", 22, Ink, HeavyI, TextAnchor.MiddleCenter); Stretch(_lvl.rectTransform, 0, 0, 0, 0);
        var xb = Go("Xp", p.transform, typeof(Image)); xb.GetComponent<Image>().color = In2; xb.GetComponent<Image>().raycastTarget = false;
        _xpBox = Place(xb, new Vector2(0, 0), new Vector2(0, 0.5f), new Vector2(212, 33), new Vector2(190, 12));
        var xf = Go("f", xb.transform, typeof(Image)); xf.GetComponent<Image>().color = Yel; xf.GetComponent<Image>().raycastTarget = false;
        _xpFill = (RectTransform)xf.transform; _xpFill.anchorMin = Vector2.zero; _xpFill.anchorMax = new Vector2(0, 1); _xpFill.pivot = new Vector2(0, 0.5f); _xpFill.offsetMin = Vector2.zero; _xpFill.offsetMax = Vector2.zero;
        var ch = Icon(p.transform, "chev", 30, Mut); Place(ch.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(30, 30));
    }

    void BuildFriends()
    {
        var p = Panel(_safe, "L2_Friends", Pan, 12, true);
        _friends = Place(p.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(560, -96), new Vector2(560, 88));
        Click(p.GetComponent<Button>(), () => FriendsPanel.Show());
        for (int i = 0; i < 3; i++)
        {
            var a = Go("A" + i, p.transform, typeof(Image)); a.GetComponent<Image>().color = In2; a.GetComponent<Image>().raycastTarget = false;
            Place(a, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16 + i * 66, 0), new Vector2(54, 54));
            var im = Go("img", a.transform, typeof(RawImage)).GetComponent<RawImage>(); im.raycastTarget = false; Stretch(im.rectTransform, 3, 3, 3, 3);
            _frAva[i] = im;
        }
        _frText = T(p.transform, "", 26, Txt, Semi); Place(_frText.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(240, 40));
        var b = Panel(p.transform, "Invite", In2, 8, true);
        _frBtn = Place(b.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(170, 64));
        Click(b.GetComponent<Button>(), () => FriendsPanel.Show());
        var pi = Icon(b.transform, "plus", 26, Txt); Place(pi.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(26, 26));
        var bt = T(b.transform, L("Invite", "Позвать"), 26, Txt, Bold); Place(bt.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(54, 0), new Vector2(120, 40));
        _frBtn.sizeDelta = new Vector2(54 + bt.preferredWidth + 22, 64);
    }

    void BuildRight()
    {
        _right = (RectTransform)Go("L2_Right", _safe).transform;
        Place(_right.gameObject, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-48, -96), new Vector2(10, 88));
        float x = 0f;
        var gear = Panel(_right, "Settings", Btn, 12, true); Place(gear.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(88, 88));
        Click(gear.GetComponent<Button>(), () => MainMenuManager.Instance?.OnSettings());
        Icon(gear.transform, "gear", 44, Txt); x -= 88 + 16;
        var mail = Panel(_right, "Mail", Btn, 12, true); Place(mail.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(88, 88));
        Click(mail.GetComponent<Button>(), () => OpenStub("mail"));   // D4
        Icon(mail.transform, "mail", 44, Txt); x -= 88 + 16;
        _mailBadge = Badge(mail.transform, out _mailBadgeT); ((RectTransform)_mailBadge.transform).anchoredPosition = new Vector2(8, 10);
        _gemChip = Chip("Gems", "gem", Gem, out _gems, () => Soon(L("Gem shop", "Магазин самоцветов")));
        _coinChip = Chip("Coins", "UI/ic_coin", Color.white, out _coins, () => { LobbyHud.MarkShopSeen(); OpenStub("shop"); });   // D4: coins + → shop
    }
    RectTransform Chip(string n, string icon, Color ic, out Text num, Action plus)
    {
        var c = Panel(_right, n, Btn, 12, true); var r = Place(c.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(240, 88));
        Click(c.GetComponent<Button>(), plus);
        var i = Icon(c.transform, icon, 46, ic); Place(i.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(46, 46));
        num = T(c.transform, "0", 36, Txt, Bold); Place(num.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(82, 1), new Vector2(120, 50));
        var pb = Panel(c.transform, "Plus", In2, 8); Place(pb.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(56, 56));
        Icon(pb.transform, "plus", 28, Txt);
        return r;
    }

    void BuildBanners()
    {
        // event
        var e = Panel(_safe, "L2_Event", Pan, 20, true); e.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        Place(e.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -164), new Vector2(600, 126));
        Click(e.GetComponent<Button>(), () => OpenStub("events"));
        var art = Go("art", e.transform, typeof(RawImage)).GetComponent<RawImage>(); art.raycastTarget = false;
        art.texture = Resources.Load<Texture2D>("Backgrounds/sunset_town"); art.uvRect = new Rect(0.35f, 0.3f, 0.5f, 0.45f); Place(art.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(380, 190));
        var fd = Go("fade", e.transform, typeof(RawImage)).GetComponent<RawImage>(); fd.texture = Fade(); fd.color = Pan; fd.raycastTarget = false; Stretch(fd.rectTransform);
        var ci = Icon(e.transform, "clock", 22, Yel); Place(ci.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(24, -30), new Vector2(22, 22));
        _evCap = T(e.transform, "", 19, Yel, Bold); Place(_evCap.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(54, -30), new Vector2(420, 26));
        var et = T(e.transform, L("HANAMI FESTIVAL", "ХАНАМИ-ФЕСТИВАЛЬ"), 44, Txt, Heavy); Place(et.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(22, -70), new Vector2(540, 50));
        _evFill = Bar(e.transform, out _evPts);
        // pass
        var p = Panel(_safe, "L2_Pass", Pan, 20, true);
        Place(p.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -302), new Vector2(600, 126));
        Click(p.GetComponent<Button>(), () => OpenStub("pass"));
        _passBadge = Badge(p.transform, out _passBadgeT);
        var si = Icon(p.transform, "star", 22, Yel); Place(si.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(24, -30), new Vector2(22, 22));
        var pc = T(p.transform, L("PASS · SEASON 1", "ПРОПУСК · СЕЗОН 1"), 19, Yel, Bold); Place(pc.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(54, -30), new Vector2(360, 26));
        _psTitle = T(p.transform, "", 44, Txt, Heavy); Place(_psTitle.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(22, -70), new Vector2(420, 50));
        _psFill = Bar(p.transform, out _psPts);
        var rw = Panel(p.transform, "Reward", Dark, 10); Place(rw.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(86, 86));
        var rc = Icon(rw.transform, "UI/ic_coin", 42, Color.white); Place(rc.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 7), new Vector2(42, 42));
        var rt = T(rw.transform, "×500", 16, Txt, Bold, TextAnchor.MiddleCenter); Place(rt.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(76, 20));
    }
    RectTransform Bar(Transform p, out Text label)
    {
        var b = Go("bar", p, typeof(Image)); b.GetComponent<Image>().color = In2; b.GetComponent<Image>().raycastTarget = false;
        Place(b, new Vector2(0, 0), new Vector2(0, 0.5f), new Vector2(24, 22), new Vector2(330, 12));
        var f = Go("f", b.transform, typeof(Image)); f.GetComponent<Image>().color = Yel; f.GetComponent<Image>().raycastTarget = false;
        var fr = (RectTransform)f.transform; fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(0, 1); fr.pivot = new Vector2(0, 0.5f); fr.offsetMin = fr.offsetMax = Vector2.zero;
        label = T(p, "", 22, Txt, Bold); Place(label.gameObject, new Vector2(0, 0), new Vector2(0, 0.5f), new Vector2(370, 23), new Vector2(160, 28));
        return fr;
    }

    static readonly string[] ModeIc = { "bolt", "crown", "trophy", "friends", "target" };
    static string ModeName(int i)
    {
        switch (i)
        {
            case 0: return L("Quick race", "Быстрый забег");
            case 2: return L("Ranked", "Рейтинг");
            case 3: return L("With friends", "С друзьями");
            case 4: return L("Training", "Тренировка");
            default: return L("Elimination race", "Гонка на выбывание");
        }
    }

    void BuildMode()
    {
        var w = Panel(_safe, "L2_Mode", Pan, 20); w.gameObject.AddComponent<Mask>().showMaskGraphic = true; w.raycastTarget = true;
        var wr = Place(w.gameObject, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-48, 184), new Vector2(680, 392));
        _modeArt = Go("art", w.transform, typeof(RawImage)).GetComponent<RawImage>(); _modeArt.raycastTarget = false; _modeArt.color = new Color(1, 1, 1, 0.55f); _modeArt.uvRect = new Rect(0.45f, 0.35f, 0.5f, 0.5f);
        Place(_modeArt.gameObject, new Vector2(1, 1), new Vector2(1, 1), Vector2.zero, new Vector2(480, 392));
        var fd = Go("fade", w.transform, typeof(RawImage)).GetComponent<RawImage>(); fd.texture = Fade(); fd.color = Pan; fd.raycastTarget = false; Stretch(fd.rectTransform);
        var edge = Go("edge", w.transform, typeof(Image)); edge.GetComponent<Image>().color = Yel; edge.GetComponent<Image>().raycastTarget = false;
        var er = (RectTransform)edge.transform; er.anchorMin = new Vector2(0, 1); er.anchorMax = Vector2.one; er.pivot = new Vector2(0.5f, 1); er.offsetMin = new Vector2(0, -6); er.offsetMax = Vector2.zero;
        var cap = T(w.transform, L("MODE", "РЕЖИМ"), 19, Yel, Bold); Place(cap.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(26, -40), new Vector2(200, 26));
        for (int i = 0; i < ModeIc.Length; i++)
        {
            int k = i;
            var tb = Panel(w.transform, "Tab" + i, Dark, 6, true);
            Place(tb.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20 - (ModeIc.Length - 1 - i) * 72, -18), new Vector2(64, 54));
            var ic = Icon(tb.transform, ModeIc[i], 30, Mut);
            Click(tb.GetComponent<Button>(), () => OpenModes(k));   // D3: a tab opens mode select on that mode
            _tabs.Add(tb); _tabIc.Add(ic);
        }
        _modeTitle = T(w.transform, ModeName(1).ToUpperInvariant(), 58, Txt, Heavy);
        Place(_modeTitle.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(24, -112), new Vector2(632, 68));
        _modeTitle.horizontalOverflow = HorizontalWrapMode.Wrap; _modeTitle.resizeTextForBestFit = true; _modeTitle.resizeTextMaxSize = 58; _modeTitle.resizeTextMinSize = 30;
        _chipRow = (RectTransform)Go("chips", w.transform).transform; Place(_chipRow.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(26, -178), new Vector2(640, 48));
        _chPlayers = MetaChip("users", false); MetaChip("clock", false).text = L("~10 min", "~10 мин"); _chRounds = MetaChip("flag", false); _chMap = MetaChip("map", true);
        var play = Panel(w.transform, "Play", Yel, 24, true);
        var pr = (RectTransform)play.transform; pr.anchorMin = Vector2.zero; pr.anchorMax = new Vector2(1, 0); pr.pivot = new Vector2(0.5f, 0); pr.offsetMin = new Vector2(14, 14); pr.offsetMax = new Vector2(-14, 168);
        Click(play.GetComponent<Button>(), () => OpenModes());   // D3: PLAY → mode select → FIND MATCH (same spot)
        var pi = Icon(play.transform, "play", 64, Ink); var pt = T(play.transform, L("PLAY", "ИГРАТЬ"), 104, Ink, Heavy);
        float tw = pt.preferredWidth, total = 64 + 24 + tw;
        Place(pi.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(-total / 2f, 0), new Vector2(64, 64));
        Place(pt.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(-total / 2f + 88, 4), new Vector2(tw + 10, 130));
        _ = wr;
    }
    Text MetaChip(string icon, bool button)
    {
        var c = Panel(_chipRow, "c_" + icon, Dark, 6, button); Place(c.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(100, 48));
        if (button) Click(c.GetComponent<Button>(), () => OpenModes());   // D3: the map comes from the rotation (old map pick off the main path)
        var i = Icon(c.transform, icon, 24, Yel); Place(i.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(24, 24));
        var t = T(c.transform, "", 23, Txt, Bold); Place(t.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(42, 1), new Vector2(200, 30));
        return t;
    }

    struct NavDef { public string icon, en, ru; public Action a; }
    void BuildNav()
    {
        _nav = (RectTransform)Go("L2_Nav", _safe).transform;
        _nav.anchorMin = Vector2.zero; _nav.anchorMax = new Vector2(1, 0); _nav.pivot = new Vector2(0.5f, 0); _nav.offsetMin = new Vector2(48, 36); _nav.offsetMax = new Vector2(-48, 160);
        var defs = new[] {
            new NavDef { icon = "bag", en = "SHOP", ru = "МАГАЗИН", a = () => { LobbyHud.MarkShopSeen(); OpenStub("shop"); } },
            new NavDef { icon = "user", en = "HEROES", ru = "ГЕРОИ", a = () => UIManager.Instance?.ShowCharSelect() },
            new NavDef { icon = "list", en = "MISSIONS", ru = "ЗАДАНИЯ", a = () => OpenStub("quests") },
            new NavDef { icon = "star", en = "PASS", ru = "ПРОПУСК", a = () => OpenStub("pass") },
            new NavDef { icon = "friends", en = "FRIENDS", ru = "ДРУЗЬЯ", a = () => FriendsPanel.Show() },
            new NavDef { icon = "shield", en = "CLAN", ru = "КЛАН", a = () => OpenStub("club") },
        };
        foreach (var d in defs)
        {
            var tile = Panel(_nav, "Nav_" + d.icon, Pan, 16, true);
            var r = (RectTransform)tile.transform; r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 0.5f);
            var a = d.a; Click(tile.GetComponent<Button>(), () => a());
            var g = Go("g", tile.transform); Place(g, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 60));
            var ic = Icon(g.transform, d.icon, 46, Yel); var t = T(g.transform, Ru ? d.ru : d.en, 36, Txt, Heavy);
            float tw = t.preferredWidth, tot = 46 + 18 + tw;
            Place(ic.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(-tot / 2f, 0), new Vector2(46, 46));
            Place(t.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(-tot / 2f + 64, 2), new Vector2(tw + 8, 50));
            _tiles.Add(r);
            if (d.icon == "bag") _shopBadge = Badge(tile.transform, out _shopBadgeT);
            if (d.icon == "friends") _friendsBadge = Badge(tile.transform, out _friendsBadgeT);
            if (d.icon == "star") _passNavBadge = Badge(tile.transform, out _passNavBadgeT);
        }
    }
    GameObject Badge(Transform p, out Text t)
    {
        var b = Panel(p, "Badge", Yel, 5); Place(b.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -12), new Vector2(40, 32));
        t = T(b.transform, "", 20, Ink, HeavyI, TextAnchor.MiddleCenter); Stretch(t.rectTransform);
        b.gameObject.SetActive(false); return b.gameObject;
    }

    void BuildToast()
    {
        var p = Panel(_root, "L2_Toast", Hex(0x0b0e15, 0.95f), 10); p.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        _toast = Place(p.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(400, 76));
        var bar = Go("y", p.transform, typeof(Image)); bar.GetComponent<Image>().color = Yel; bar.GetComponent<Image>().raycastTarget = false;
        var br = (RectTransform)bar.transform; br.anchorMin = Vector2.zero; br.anchorMax = new Vector2(0, 1); br.pivot = new Vector2(0, 0.5f); br.offsetMin = new Vector2(0, 12); br.offsetMax = new Vector2(6, -12);
        _toastT = T(p.transform, "", 30, Txt, Bold, TextAnchor.MiddleCenter); Stretch(_toastT.rectTransform, 16, 0, 10, 0);
        p.gameObject.SetActive(false);
    }
    public void Toast(string s)
    {
        if (_toast == null) return;
        _toastT.text = s; _toast.sizeDelta = new Vector2(Mathf.Max(320f, _toastT.preferredWidth + 70f), 76);
        _toastT0 = Time.unscaledTime; _toast.gameObject.SetActive(true);
    }
    void OpenMail()
    {
        if (PlayerPrefs.GetInt("mail_welcome_read", 0) == 0)
        {
            PlayerPrefs.SetInt("mail_welcome_read", 1); PlayerPrefs.Save();
            Toast(L("Welcome to SAKURA DASH! See you on the street", "Добро пожаловать в SAKURA DASH! До встречи на улице"));
        }
        else Toast(L("Mailbox is empty", "Почта пуста"));
        Refresh();
    }
    void PassSeen()
    {
        PlayerPrefs.SetInt("pass_seen_lv", CoinHud.Level); PlayerPrefs.Save();
        Soon(L("Season pass", "Пропуск")); Refresh();
    }
    void Soon(string what) { Toast(what + " · " + L("coming soon", "скоро")); }

    // ── layout (width-dependent) ────────────────────────────────────────────────────────────────
    void Layout()
    {
        if (_safe == null) return;
        float W = _safe.rect.width; if (W <= 0f) return;
        // nav: six equal tiles
        float nw = W - 96f, gap = 12f, tw = (nw - gap * (_tiles.Count - 1)) / _tiles.Count;
        for (int i = 0; i < _tiles.Count; i++) { var r = _tiles[i]; r.anchoredPosition = new Vector2(i * (tw + gap), 0); r.sizeDelta = new Vector2(tw, 0); }
        // right cluster: gear · mail · gems · coins (right to left)
        float x = -(88 + 16) * 2;
        _gemChip.anchoredPosition = new Vector2(x, 0); x -= _gemChip.sizeDelta.x + 16;
        _coinChip.anchoredPosition = new Vector2(x, 0); x -= _coinChip.sizeDelta.x;
        float rightLeft = W - 48f + x;                     // left edge of the cluster, from the safe-area left
        // friends chip: full → without the text → hidden, whatever fits
        FriendsLayout(rightLeft - 24f);
    }

    int _frN = -1;
    void FriendsLayout(float maxRight)
    {
        if (_friends == null) return;
        int n = Mathf.Min(3, _frN < 0 ? 0 : _frN);
        float x = 16f + n * 66f; if (n > 0) x += 6f;
        float full = x + _frText.preferredWidth + 18f + _frBtn.sizeDelta.x + 12f, compact = x + _frBtn.sizeDelta.x + 12f;
        bool showText = 560f + full <= maxRight;
        _frText.gameObject.SetActive(showText);
        ((RectTransform)_frText.transform).anchoredPosition = new Vector2(x, 0);
        float w = showText ? full : compact;
        _friends.sizeDelta = new Vector2(w, 88);
        if (!ModesOpen) _friends.gameObject.SetActive(560f + w <= maxRight);
    }

    // ── data ────────────────────────────────────────────────────────────────────────────────────
    static string Num(int v) => v >= 1000 ? (v / 1000) + " " + (v % 1000).ToString("000") : v.ToString();
    static Texture2D Ava(int set) => Resources.Load<Texture2D>("UI2/ava_" + CharacterRunner.SETS[Mathf.Abs(set) % CharacterRunner.SETS.Length]);
    static string Plural(int n, string one, string few, string many)
    {
        int m10 = n % 10, m100 = n % 100;
        if (m10 == 1 && m100 != 11) return one;
        if (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) return few;
        return many;
    }

    void Refresh()
    {
        if (!_built) return;
        _name.text = (ProfilePanel.Nick ?? "Player").ToUpperInvariant();
        int lv = CoinHud.Level, xp = CoinHud.Xp, need = Mathf.Max(1, CoinHud.XpToNext(lv));
        _lvl.text = L("LV ", "УР ") + lv; _lvlBox.sizeDelta = new Vector2(_lvl.preferredWidth + 22, 34);
        _xpBox.anchoredPosition = new Vector2(120 + _lvlBox.sizeDelta.x + 12, 33);
        _xpBox.sizeDelta = new Vector2(Mathf.Max(120f, 300f - _lvlBox.sizeDelta.x), 12);
        _xpFill.offsetMax = new Vector2(_xpBox.sizeDelta.x * Mathf.Clamp01(xp / (float)need), 0);
        _ava.texture = Ava(Mathf.Max(0, CharacterRunner.PlayerChoice));
        // currencies
        SetChip(_coinChip, _coins, Num(CoinHud.Coins));
        SetChip(_gemChip, _gems, Num(PlayerPrefs.GetInt("gems", 0)));
        // friends
        var fl = FriendsPanel.Friends(); int n = fl.Count;
        for (int i = 0; i < 3; i++)
        {
            bool on = i < n; _frAva[i].transform.parent.gameObject.SetActive(on);
            if (on) _frAva[i].texture = Ava(Mathf.Abs((fl[i] ?? "").GetHashCode()));
        }
        _frText.text = n == 0 ? L("Play with friends", "Играть с друзьями") : n + " " + (Ru ? Plural(n, "друг", "друга", "друзей") + " онлайн" : (n == 1 ? "friend online" : "friends online"));
        if (n != _frN) { _frN = n; _lastW = -1f; }
        _friendsBadge.SetActive(n > 0); _friendsBadgeT.text = n.ToString();
        int shop = 0, coins = CoinHud.Coins;
        for (int k = 1; k < Skins.PRICES.Length; k++) if (!Skins.Owned(k) && Skins.PRICES[k] <= coins && PlayerPrefs.GetInt("u16_shop_seen_" + k, 0) == 0) shop++;
        _shopBadge.SetActive(shop > 0); _shopBadgeT.text = shop > 0 ? L("NEW", "NEW") : "";
        ((RectTransform)_shopBadge.transform).sizeDelta = new Vector2(_shopBadgeT.preferredWidth + 20, 32);
        // D2b badges: unread welcome letter, new pass level not looked at yet
        bool mail = PlayerPrefs.GetInt("mail_welcome_read", 0) == 0;
        _mailBadge.SetActive(mail); _mailBadgeT.text = "1"; ((RectTransform)_mailBadge.transform).sizeDelta = new Vector2(32, 32);
        bool pass = lv > PlayerPrefs.GetInt("pass_seen_lv", 1);
        _passBadge.SetActive(pass); _passNavBadge.SetActive(pass); _passBadgeT.text = _passNavBadgeT.text = "!";
        ((RectTransform)_passBadge.transform).sizeDelta = ((RectTransform)_passNavBadge.transform).sizeDelta = new Vector2(32, 32);
        ((RectTransform)_passBadge.transform).anchoredPosition = new Vector2(-116, -10);
        // event: ends next Monday 00:00 local; points = 100 per match finished this week
        var now = DateTime.Now; int dow = ((int)now.DayOfWeek + 6) % 7; var weekStart = now.Date.AddDays(-dow); var end = weekStart.AddDays(7);
        var left = end - now;
        _evCap.text = (L("EVENT · ENDS IN ", "СОБЫТИЕ · ЕЩЁ ") + left.Days + L(" D ", " Д ") + left.Hours + L(" H", " Ч"));
        long ws = new DateTimeOffset(weekStart).ToUnixTimeSeconds(); int pts = 0;
        foreach (var e in MatchLog.All()) if (e.t >= ws) pts += 100;
        pts = Mathf.Min(1000, pts);
        _evPts.text = pts + " / 1000"; _evFill.offsetMax = new Vector2(330f * pts / 1000f, 0);
        // pass: level and XP of the current level
        _psTitle.text = L("LEVEL ", "УРОВЕНЬ ") + lv; _psPts.text = xp + " / " + need; _psFill.offsetMax = new Vector2(330f * Mathf.Clamp01(xp / (float)need), 0);
        // mode widget
        int field = FindObjectsByType<RacePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length; if (field < 8) field = 32;
        int rounds = 0; for (int f = field; f > 1; f = f > 4 ? f / 2 : 1) rounds++;
        _chPlayers.text = field.ToString(); _chRounds.text = rounds + " " + (Ru ? Plural(rounds, "раунд", "раунда", "раундов") : "rounds");
        var cur = CustomMapRace.Current;
        if (cur == null) foreach (var m in DefaultLevels.Visible()) if (m.level != null) { cur = m.level; break; }
        string mapName = cur != null ? cur.name : "—";
        _chMap.text = mapName.Length > 16 ? mapName.Substring(0, 15) + "…" : mapName;
        var tex = Resources.Load<Texture2D>("Backgrounds/sunset_town");
        _modeArt.texture = tex;
        float cx = 0f;
        foreach (RectTransform c in _chipRow)
        {
            var t = c.GetComponentInChildren<Text>(); c.anchoredPosition = new Vector2(cx, 0); c.sizeDelta = new Vector2(44 + t.preferredWidth + 16, 48); cx += c.sizeDelta.x + 10;
        }
        for (int i = 0; i < _tabs.Count; i++) { bool on = i == 1; _tabs[i].color = on ? Yel : Dark; _tabIc[i].color = on ? Ink : Mut; }
    }
    void SetChip(RectTransform chip, Text num, string s)
    {
        if (num.text == s && chip.sizeDelta.x > 0) return;
        num.text = s; float w = 82 + num.preferredWidth + 16 + 56 + 10;
        if (Mathf.Abs(chip.sizeDelta.x - w) > 0.5f) { chip.sizeDelta = new Vector2(w, 88); _lastW = -1f; }
    }
}
