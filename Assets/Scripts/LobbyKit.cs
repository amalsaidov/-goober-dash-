using System;
using UnityEngine;
using UnityEngine.UI;

/// D5 (Kris 23.12, «профиль и настройки в новом стиле кита»): the shared kit header + left tab column that the D4 stubs use,
/// reused by Settings and Profile so every screen reads the same: "← | caption + TITLE ··· coins+ · gems+ · ⌂", tabs on the left
/// (yellow = selected), navy cut-corner panels, Fira Sans Condensed. Settings keeps all 56 S1 options — only the skin changes.
public partial class LobbyV2
{
    internal const float HeadH = 168f, SideX = 48f, SideW = 300f, TabH = 92f, TabStep = 100f;
    internal static readonly Color Pan2 = Hex(0x171c28, 0.97f), Bg = Hex(0x0d1119);

    internal static bool InRace => UIManager.Instance != null && UIManager.Instance.hudRoot != null && UIManager.Instance.hudRoot.activeInHierarchy;

    internal static void FitSafe(RectTransform r)
    {
        if (Screen.width <= 0 || Screen.height <= 0) return;
        var s = SafeArea.Rect;
        r.anchorMin = new Vector2(s.xMin / Screen.width, s.yMin / Screen.height);
        r.anchorMax = new Vector2(s.xMax / Screen.width, s.yMax / Screen.height);
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    /// The header every kit screen shares. Wallet + home can be hidden (settings opened from the race pause).
    internal class KitHead
    {
        public RectTransform root, coin, gem, home; public Text coins, gems, cap, ttl;
        public void Refresh(bool wallet)
        {
            if (coins != null) coins.text = Num(CoinHud.Coins);
            if (gems != null) gems.text = Num(PlayerPrefs.GetInt("gems", 0));
            home.gameObject.SetActive(wallet); coin.gameObject.SetActive(wallet); gem.gameObject.SetActive(wallet && LobbyV2.GemsLive);
            float x = -48 - 88 - 16;
            float gw = 82 + gems.preferredWidth + 16 + 56 + 10, cw = 82 + coins.preferredWidth + 16 + 56 + 10;
            if (LobbyV2.GemsLive) { gem.sizeDelta = new Vector2(gw, 88); gem.anchoredPosition = new Vector2(x, -96); x -= gw + 16; }
            coin.sizeDelta = new Vector2(cw, 88); coin.anchoredPosition = new Vector2(x, -96); x -= cw + 16;
            Left = wallet ? x : -48;
        }
        /// x (from the right edge) where the next header item may end
        public float Left;
    }

    internal static KitHead BuildHead(RectTransform safe, string caption, string title, Action back, Action home, Action coins, Action gems)
    {
        var h = new KitHead();
        h.root = (RectTransform)Go("KitHead", safe).transform; Stretch(h.root);
        var b = Panel(h.root, "Back", Btn, 12, true); Place(b.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(48, -96), new Vector2(88, 88));
        Click(b.GetComponent<Button>(), back); Icon(b.transform, "back", 44, Txt);
        var cap = T(h.root, caption, 22, Yel, Bold); Place(cap.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(160, -62), new Vector2(700, 28));
        var ttl = T(h.root, title, 64, Txt, Heavy); Place(ttl.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(156, -110), new Vector2(900, 76));
        h.cap = cap; h.ttl = ttl;
        var hm = Panel(h.root, "Home", Btn, 12, true); h.home = Place(hm.gameObject, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-48, -96), new Vector2(88, 88));
        Click(hm.GetComponent<Button>(), home); Icon(hm.transform, "home", 44, Txt);
        h.gem = HeadChip(h.root, "Gems", "gem", Gem, out h.gems, gems);
        h.coin = HeadChip(h.root, "Coins", "UI/ic_coin", Color.white, out h.coins, coins);
        h.Refresh(true);
        return h;
    }

    static RectTransform HeadChip(RectTransform p, string n, string icon, Color ic, out Text num, Action a)
    {
        var c = Panel(p, n, Btn, 12, true); var r = Place(c.gameObject, new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(240, 88));
        Click(c.GetComponent<Button>(), a);
        var i = Icon(c.transform, icon, 46, ic); Place(i.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(46, 46));
        num = T(c.transform, "0", 36, Txt, Bold); Place(num.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(82, 1), new Vector2(160, 50));
        var pb = Panel(c.transform, "Plus", In2, 8); Place(pb.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(56, 56));
        Icon(pb.transform, "plus", 28, Txt);
        return r;
    }

    /// Design audit D073: HEROES, FRIENDS and PRACTICE had a slanted BACK chip, their own title font and no wallet — now
    /// they carry the same header as shop / quests / settings (← · caption + TITLE ··· coins · ⌂). The host keeps it inside
    /// the safe area, re-reads the texts (language) and the wallet whenever the screen opens.
    internal static KitHeadHost AttachHead(Transform panel, Func<string> caption, Func<string> title, Action back)
    {
        var safe = (RectTransform)Go("KitSafe", panel).transform; FitSafe(safe);
        var head = BuildHead(safe, caption(), title(), back, () => { back(); HomeFromPanel(); }, () => { back(); StubFromPanel("shop"); }, () => { back(); StubFromPanel("topup"); });
        var host = safe.gameObject.AddComponent<KitHeadHost>(); host.Head = head; host.Caption = caption; host.Title = title;
        return host;
    }

    public class KitHeadHost : MonoBehaviour
    {
        internal KitHead Head; internal Func<string> Caption, Title; Rect _lastSafe;
        public float Left => Head != null ? Head.Left : -48f;
        public void Relabel()
        {
            if (Head == null) return;
            Head.cap.text = Caption(); Head.ttl.text = Title();
            Head.ttl.rectTransform.sizeDelta = new Vector2(Mathf.Min(Head.ttl.preferredWidth + 12f, 1100f), 76f);
            Head.Refresh(true);
        }
        void OnEnable() { _lastSafe = new Rect(-1, -1, 0, 0); Relabel(); }
        /// a kit page is full-screen: while it is open (not fading out) the lobby must stay hidden — a deep link opened right
        /// at the splash reveal could leave the lobby chrome drawn over the page (its own canvas sorts above GameCanvas)
        void KeepMenuHidden()
        {
            var ui = UIManager.Instance; if (ui == null || ui.mainMenuPanel == null || !ui.mainMenuPanel.activeSelf) return;
            var page = transform.parent; if (page == null) return;
            var cg = page.GetComponent<CanvasGroup>(); if (cg != null && !cg.blocksRaycasts) return;   // fading in/out
            var mcg = ui.mainMenuPanel.GetComponent<CanvasGroup>(); if (mcg != null && !mcg.blocksRaycasts) return;   // menu animating
            Debug.Log("[KitHead] lobby was visible under " + page.name + " — hidden");
            ui.HideMainMenu();
        }
        void LateUpdate()
        {
            KeepMenuHidden();
            if (SafeArea.Rect == _lastSafe) return;
            _lastSafe = SafeArea.Rect; FitSafe((RectTransform)transform); if (Head != null) Head.Refresh(true);
        }
    }

    /// One tab of the left column (same look as the stub tabs): yellow + ink when selected.
    internal static Image SideTab(RectTransform p, int i, string icon, string label, bool sel, Action a)
    {
        var t = Panel(p, "KitTab" + i, sel ? Yel : Pan, 10, true);
        Place(t.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(SideX, -(HeadH + 12 + i * TabStep)), new Vector2(SideW, TabH));
        Click(t.GetComponent<Button>(), a);
        var ic = Icon(t.transform, icon, 40, sel ? Ink : Txt); Place(ic.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(40, 40));
        var l = T(t.transform, label, 30, sel ? Ink : Txt, HeavyI); Place(l.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(80, 0), new Vector2(SideW - 96, 60));
        l.horizontalOverflow = HorizontalWrapMode.Wrap; l.resizeTextForBestFit = true; l.resizeTextMinSize = 18; l.resizeTextMaxSize = 30;
        return t;
    }

    /// Back to the lobby from a full-screen panel: also leave stubs / mode select (⌂).
    internal static void HomeFromPanel() { if (Instance != null && Instance._built) Instance.CloseStub(true); }
    internal static void StubFromPanel(string key) { if (Instance != null && Instance._built) Instance.OpenStub(key); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void BootKit()
    {
        if (Application.isBatchMode) return;
        var ui = UIManager.Instance; if (ui != null) DressSettings(ui.settingsPanel);
    }

    // ── Settings: re-skin the scene-built panel at runtime (all S1 logic untouched) ──────────────
    internal static void DressSettings(GameObject panel)
    {
        if (panel == null || panel.GetComponent<KitSettings>() != null) return;
        if ((Application.absoluteURL ?? "").Contains("lobby=old")) return;
        panel.AddComponent<KitSettings>();
    }

    public class KitSettings : MonoBehaviour
    {
        RectTransform _panel, _safe, _side, _content, _reset; KitHead _head; Rect _lastSafe; float _lastW = -1f, _lastH = -1f; bool _race;

        static bool Near(Color a, float r, float g, float b) => Mathf.Abs(a.r - r) < 0.03f && Mathf.Abs(a.g - g) < 0.03f && Mathf.Abs(a.b - b) < 0.03f;
        static Color Map(Color c, bool text)
        {
            if (Near(c, 233 / 255f, 30 / 255f, 99 / 255f) || Near(c, 1f, 0.32f, 0.58f)) return new Color(Yel.r, Yel.g, Yel.b, c.a);
            if (Near(c, 0.96f, 0.92f, 0.79f)) return new Color(Txt.r, Txt.g, Txt.b, c.a);
            if (Near(c, 0.72f, 0.66f, 0.82f)) return new Color(Mut.r, Mut.g, Mut.b, c.a);
            if (!text && Near(c, 0.16f, 0.11f, 0.26f)) return new Color(In2.r, In2.g, In2.b, c.a);
            if (!text && Near(c, 0.07f, 0.05f, 0.15f)) return new Color(Pan2.r, Pan2.g, Pan2.b, c.a);
            return c;
        }

        void Awake()
        {
            _panel = (RectTransform)transform;
            var bg = GetComponent<Image>(); if (bg != null) bg.color = Bg;
            foreach (var n in new[] { "ST_Back", "ST_Title", "ST_Sub" }) { var t = transform.Find(n); if (t != null) t.gameObject.SetActive(false); }
            _side = transform.Find("ST_Side") as RectTransform;
            _content = transform.Find("ST_Content") as RectTransform;
            _reset = transform.Find("ST_Reset") as RectTransform;

            // palettes of the self-colouring widgets
            SettingButton.SelBg = Yel; SettingButton.UnselBg = In2; SettingButton.SelFg = Ink; SettingButton.UnselFg = Mut;
            SettingsTabs.Kit = true; SettingsTabs.SelBg = Yel; SettingsTabs.UnselBg = Pan; SettingsTabs.SelFg = Ink; SettingsTabs.UnselFg = Txt;

            if (_side != null)
            {
                var si = _side.GetComponent<Image>(); if (si != null) si.color = Color.clear;
                foreach (Transform tab in _side)
                {
                    var im = tab.GetComponent<Image>(); if (im == null) continue;
                    im.sprite = Cut(10); im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 2f;
                    var r = (RectTransform)tab; int i = tab.GetSiblingIndex();
                    r.offsetMin = new Vector2(0, -(12 + i * TabStep) - TabH); r.offsetMax = new Vector2(0, -(12 + i * TabStep));
                    var ic = tab.Find("ic") as RectTransform; if (ic != null) { ic.anchoredPosition = new Vector2(24, 0); ic.sizeDelta = new Vector2(40, 40); }
                    foreach (var tx in tab.GetComponentsInChildren<Text>(true))
                    {
                        tx.font = HeavyI; tx.fontStyle = FontStyle.Normal; tx.resizeTextMaxSize = 30; tx.fontSize = 30;
                        var tr = tx.rectTransform; tr.anchoredPosition = new Vector2(80, 0); tr.sizeDelta = new Vector2(SideW - 96, 60);
                    }
                }
            }
            if (_content != null)
            {
                var ci = _content.GetComponent<Image>(); if (ci != null) { ci.sprite = Cut(14); ci.type = Image.Type.Sliced; ci.pixelsPerUnitMultiplier = 2f; ci.color = Pan2; }
                var fill = _content.Find("Fill"); if (fill != null) fill.gameObject.SetActive(false);
                Restyle(_content);
            }
            if (_reset != null)
            {
                var ri = _reset.GetComponent<Image>(); if (ri != null) { ri.sprite = Cut(12); ri.type = Image.Type.Sliced; ri.pixelsPerUnitMultiplier = 2f; ri.color = Btn; }
                var fill = _reset.Find("Fill"); if (fill != null) fill.gameObject.SetActive(false);
                foreach (var sh in _reset.GetComponents<Shadow>()) Destroy(sh);
                foreach (var tx in _reset.GetComponentsInChildren<Text>(true))
                {
                    tx.font = Bold; tx.fontStyle = FontStyle.Normal; tx.color = Txt; tx.resizeTextForBestFit = true; tx.resizeTextMinSize = 16; tx.resizeTextMaxSize = 28;
                    tx.rectTransform.sizeDelta = new Vector2(240, 60);
                }
                _reset.anchorMin = _reset.anchorMax = new Vector2(1, 1); _reset.pivot = new Vector2(1, 0.5f); _reset.sizeDelta = new Vector2(260, 88);
            }

            _safe = (RectTransform)Go("KitSafe", transform).transform; FitSafe(_safe);
            _head = BuildHead(_safe, L("SAVED AUTOMATICALLY", "СОХРАНЯЕТСЯ АВТОМАТИЧЕСКИ"), L("SETTINGS", "НАСТРОЙКИ"),
                Back, () => { Back(); HomeFromPanel(); }, () => { Back(); StubFromPanel("shop"); }, () => { Back(); StubFromPanel("topup"); });
            LocalizationManager.OnLanguageChanged += Relabel;
        }
        void OnDestroy() { LocalizationManager.OnLanguageChanged -= Relabel; }

        void Relabel()
        {
            if (_head == null) return;
            var ts = _head.root.GetComponentsInChildren<Text>(true);
            foreach (var t in ts)
            {
                if (t.fontSize == 22) t.text = L("SAVED AUTOMATICALLY", "СОХРАНЯЕТСЯ АВТОМАТИЧЕСКИ");
                else if (t.fontSize == 64) t.text = L("SETTINGS", "НАСТРОЙКИ");
            }
        }

        static void Back() { MainMenuManager.Instance?.OnSettingsBack(); }

        /// Old kit colours/fonts → C3e kit (pink → yellow, cream → white, purple glass → navy), rounded → cut corners.
        static void Restyle(Transform root)
        {
            foreach (var im in root.GetComponentsInChildren<Image>(true))
            {
                im.color = Map(im.color, false);
                var n = im.gameObject.name;
                bool bar = n.Contains("Scroll") || n == "Handle" || n.StartsWith("SH_") || n.StartsWith("RowBand");
                if (!bar && im.sprite != null && im.type == Image.Type.Sliced && im.GetComponent<Button>() != null)
                { im.sprite = Cut(8); im.pixelsPerUnitMultiplier = 2f; }
                foreach (var sh in im.GetComponents<Shadow>()) Destroy(sh);
            }
            foreach (var tx in root.GetComponentsInChildren<Text>(true))
            {
                tx.color = Map(tx.color, true);
                bool head = tx.gameObject.name.StartsWith("SH_");
                tx.font = head ? HeavyI : (tx.fontSize >= 26 ? Bold : Semi);
                tx.fontStyle = FontStyle.Normal;
                if (head) tx.text = tx.text.ToUpperInvariant();
            }
        }

        void OnEnable()
        {
            _race = InRace;
            _lastW = -1f;
            if (_head != null) _head.Refresh(!_race);
            SettingButton.RefreshAll();
        }

        bool _paneDone, _again;
        void LateUpdate()
        {
            if (_head == null) return;
            if (!_again) { _again = true; if (_content != null) { Restyle(_content); var ci = _content.GetComponent<Image>(); if (ci != null) { ci.sprite = Cut(14); ci.type = Image.Type.Sliced; ci.color = Pan2; } } }
            if (!_paneDone)
            {   // live preview pane (built by SettingsPreview): navy cut-corner card instead of the pink rim
                var pane = transform.Find("ST_Preview");
                if (pane != null)
                {
                    _paneDone = true;
                    var pi = pane.GetComponent<Image>(); if (pi != null) { pi.sprite = Cut(12); pi.type = Image.Type.Sliced; pi.pixelsPerUnitMultiplier = 2f; pi.color = Pan2; }
                    var pf = pane.Find("Fill"); if (pf != null) pf.gameObject.SetActive(false);
                    foreach (var tx in pane.GetComponentsInChildren<Text>(true)) { tx.font = tx.fontSize >= 26 ? HeavyI : Semi; tx.fontStyle = FontStyle.Normal; tx.color = Map(tx.color, true); }
                }
            }
            float W = _panel.rect.width, H = _panel.rect.height;
            if (SafeArea.Rect == _lastSafe && Mathf.Abs(W - _lastW) < 0.5f && Mathf.Abs(H - _lastH) < 0.5f) return;
            _lastSafe = SafeArea.Rect; _lastW = W; _lastH = H;
            FitSafe(_safe);
            float l = 0, r = 0, t = 0, b = 0;
            if (Screen.width > 0 && Screen.height > 0)
            {
                var s = SafeArea.Rect;
                l = s.xMin / Screen.width * W; r = (Screen.width - s.xMax) / Screen.width * W;
                b = s.yMin / Screen.height * H; t = (Screen.height - s.yMax) / Screen.height * H;
            }
            if (_side != null) { _side.offsetMin = new Vector2(SideX + l, 40 + b); _side.offsetMax = new Vector2(SideX + l + SideW, -(HeadH + t)); }
            float cl = SideX + l + SideW + 20f;
            if (_content != null) { _content.offsetMin = new Vector2(cl, 40 + b); _content.offsetMax = new Vector2(-(48 + r), -(HeadH + t)); }
            SettingsPreview.Left = cl; SettingsPreview.Top = HeadH + t; SettingsPreview.Right = 48 + r; SettingsPreview.ThumbX = SideX + l + (SideW - 236f) * 0.5f; SettingsPreview.ThumbY = -(HeadH + t + 12 + 6 * TabStep + 16); SettingsPreview.Ver++;
            _head.Refresh(!_race);
            if (_reset != null)
            {   // ButtonHover keeps its own rest position — move that, or it snaps the button back
                var pos = new Vector2(_head.Left - r, -(96 + t));
                var bh = _reset.GetComponent<ButtonHover>(); if (bh != null) bh.SetRest(pos); else _reset.anchoredPosition = pos;
            }
        }
    }
}
