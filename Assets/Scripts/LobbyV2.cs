using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// D1 (Kris 23.12 14:53/14:56, mockup C3e): the new lobby chrome, built at runtime on top of MainMenuPanel.
/// Top bar: profile (avatar · name · level · XP → Profile), friends chip, coins+, gems+, mail, settings.
/// Left: event + pass banners. Bottom-right: ONE widget "mode tabs + mode info + PLAY". Bottom: 6-tile nav.
/// Quality: cut-corner panels are procedural 9-slice sprites drawn at 2x (corners never stretch), Fira Sans Condensed
/// dynamic fonts (glyphs rasterised at the real screen size → crisp at any scale, Cyrillic included), 128 px icons with
/// mipmaps, everything anchored inside the safe area (SafeArea.Rect); the canvas scaler (1920x1080, AspectFit) does the rest.
/// The old lobby pieces (MM_*/LH_*) stay alive but hidden, so their logic keeps working. ?lobby=old shows the old one.
public partial class LobbyV2 : MonoBehaviour
{
    internal static readonly Color Yel = Hex(0xffd23a), Ink = Hex(0x10131a), Txt = Hex(0xf3f5f9), Mut = Hex(0xa3abbd),
        Pan = Hex(0x141924, 0.97f), Btn = Hex(0x1b2130, 0.97f), In2 = Hex(0x242b3c), Dark = Hex(0x0b0e15, 0.9f), Gem = Hex(0x7fd8ff);
    internal static Color Hex(int h, float a = 1f) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f, a);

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
    internal static Font Heavy => F("BlackItalic");
    internal static Font HeavyI => F("ExtraBoldItalic");
    internal static Font Bold => F("Bold");
    internal static Font Semi => F("SemiBold");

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

    internal static GameObject Go(string n, Transform p, params Type[] t)
    {
        var l = new List<Type> { typeof(RectTransform) }; l.AddRange(t);
        var g = new GameObject(n, l.ToArray()); g.layer = p.gameObject.layer; g.transform.SetParent(p, false); return g;
    }
    internal static RectTransform Place(GameObject g, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; return r;
    }
    internal static void Stretch(RectTransform r, float l = 0, float b = 0, float rr = 0, float t = 0)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rr, -t);
    }
    internal static Image Panel(Transform p, string n, Color c, int k, bool button = false)
    {
        var g = button ? Go(n, p, typeof(Image), typeof(Button)) : Go(n, p, typeof(Image));
        var img = g.GetComponent<Image>(); img.sprite = Cut(k); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 2f; img.color = c;
        img.raycastTarget = button;
        if (button) { var b = g.GetComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None; }
        return img;
    }
    internal static Text T(Transform p, string s, int size, Color c, Font f, TextAnchor a = TextAnchor.MiddleLeft)
    {
        var t = Go("T", p, typeof(Text)).GetComponent<Text>();
        t.font = f; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = false;
        return t;
    }
    internal static RawImage Icon(Transform p, string n, float size, Color c)
    {
        var g = Go("ic_" + n, p, typeof(RawImage)); var ri = g.GetComponent<RawImage>();
        ri.texture = Resources.Load<Texture2D>(n.Contains("/") ? n : "UI2/ic_" + n); ri.color = c; ri.raycastTarget = false;
        ((RectTransform)g.transform).sizeDelta = new Vector2(size, size); return ri;
    }
    internal static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    internal static string L(string en, string ru) => Ru ? ru : en;
    internal static void Click(Button b, Action a) { b.onClick.AddListener(() => { Sfx.Play("click", 0.7f); a(); }); }

    // ── state ───────────────────────────────────────────────────────────────────────────────────
    RectTransform _root, _safe, _right, _toast; Text _toastT;   // D7: the C3e pieces live in LobbyC3e.cs
    float _toastT0 = -9f, _poll, _lastW = -1f; Rect _lastSafe; bool _built;

    static readonly HashSet<string> Hide = new HashSet<string> {
        "MM_ProfilePill", "MM_Avatar", "MM_AvatarImg", "MM_Ring", "MM_Name", "MM_Xp", "MM_Lvl", "MM_CoinPill", "MM_Settings",
        "MM_Bar", "MM_Ver", "MM_PartySlot0", "MM_PartySlot1", "MM_Records", "MM_Maps", "MM_Heroes", "MM_Multi", "MM_Create", "MM_Community" };

    void Awake() { Instance = this; }
    void OnEnable() { LocalizationManager.OnLanguageChanged += Rebuild; _poll = 0f; CoinsOnEnable(); if (LobbyScene.Instance != null) LobbyScene.Instance.gameObject.SetActive(true); LobbyVideo.Instance?.SetShown(true); }
    void OnDisable() { CloseStub(true); CloseModes(); FxFlush(); CoinsFlush(); LocalizationManager.OnLanguageChanged -= Rebuild; if (LobbyScene.Instance != null) LobbyScene.Instance.gameObject.SetActive(false); LobbyVideo.Instance?.SetShown(false); }
    static bool SceneOn => LobbyScene.Instance != null || LobbyVideo.Instance != null;

    /// D7: the festival street is the mockup's own pre-rendered loop (C3e.mp4 without UI, StreamingAssets/lobby) right above the
    /// static menu backdrop (below the scrim and every panel). ?scene=proc = the D2 procedural street, ?scene=0 = old static hero.
    void EnsureScene()
    {
        var url = Application.absoluteURL ?? "";
        if (SceneOn || url.Contains("scene=0")) return;
        var root = transform.parent; if (root == null) return;
        var bg = root.Find("MenuBackground");
        int at = bg != null ? bg.GetSiblingIndex() + 1 : 0;
        if (url.Contains("scene=proc")) { var sc = LobbyScene.Create(root, at); sc.gameObject.SetActive(gameObject.activeInHierarchy); return; }
        LobbyVideo.Create(root, at).SetShown(gameObject.activeInHierarchy);
    }
    void Start() { Build(); }
    void Rebuild() { FxFlush(); CoinsFlush(); var sk = _stubKey; KillStub(); CloseModes(); FxFlush(); if (_modes != null) Destroy(_modes.gameObject); _modes = null; if (_root != null) Destroy(_root.gameObject); _root = null; _lastW = -1f; Build(); if (sk != null) OpenStubRaw(sk); }

    void LateUpdate()
    {
        if (!_built) return;
        // the old pieces stay hidden even when their own scripts toggle them back on
        for (int i = 0; i < transform.childCount; i++)
        {
            var c = transform.GetChild(i);
            if (c == _root) continue;
            if (c.gameObject.activeSelf && (Hide.Contains(c.name) || c.name.StartsWith("LH_") || (c.name == "MM_Hero" && SceneOn))) c.gameObject.SetActive(false);
        }
        if (_root.GetSiblingIndex() != transform.childCount - 1) _root.SetAsLastSibling();
        if (SafeArea.Rect != _lastSafe) ApplySafe();
        float w = _safe.rect.width;
        if (Mathf.Abs(w - _lastW) > 0.5f) { _lastW = w; Layout(); }
        if ((_poll -= Time.unscaledDeltaTime) <= 0f) { _poll = 0.5f; Refresh(); }
        ModesAnim(); StubAnim(); FxTick(); CoinsTick(); NewsTick(); AliveTick();
        if (_toast != null)
        {
            float a = Time.unscaledTime - _toastT0;
            bool on = a < 1.6f; if (_toast.gameObject.activeSelf != on) _toast.gameObject.SetActive(on);
            if (on) _toast.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(a / 0.12f) * Mathf.Clamp01((1.6f - a) / 0.3f);
        }
    }

    void ApplySafe()
    {
        _lastSafe = SafeArea.Rect;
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
        BuildC3e(); BuildAlive(); BuildNews(); BuildToast();
        // the centre hero stands on the nav otherwise: lift it above the bar (no flip, same art)
        var hero = transform.Find("MM_Hero") as RectTransform;
        if (hero != null && hero.anchoredPosition.y < 170f) { hero.anchoredPosition = new Vector2(hero.anchoredPosition.x, 178f); hero.localScale = Vector3.one * 0.92f; }
        _built = true; Refresh(); Layout();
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
            default: return L("Elimination show", "Шоу на выбывание");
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

}
