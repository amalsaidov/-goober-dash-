using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Brawl Stars-style lobby extras on the main menu (Kris 2026-12-22): a left column of round social buttons
/// (FRIENDS with a count badge, SHOP), a mode/map card above PLAY, and party slots on BOTH sides of the hero.
/// Built at runtime onto the existing MainMenuPanel so SceneSetup's layout stays the single source of the base menu.
public class LobbyHud : MonoBehaviour
{
    Text _friendsBadge, _modeMap, _modeTitle, _chg; GameObject _badgeGo; RawImage _thumb; Transform _pipe;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Application.isBatchMode) return;
        // the menu panel is usually inactive at this point (splash first) → GameObject.Find can't see it
        var p = UIManager.Instance != null ? UIManager.Instance.mainMenuPanel : null;
        if (p == null) foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>()) if (go.name == "MainMenuPanel" && go.scene.IsValid()) { p = go; break; }
        if (p != null && p.GetComponent<LobbyHud>() == null) p.AddComponent<LobbyHud>();
    }

    static RectTransform RT(GameObject g) => g.GetComponent<RectTransform>();
    static GameObject UI(string n, Transform p, params Type[] t)
    {
        var l = new List<Type> { typeof(RectTransform) }; l.AddRange(t);
        var g = new GameObject(n, l.ToArray()); g.transform.SetParent(p, false); return g;
    }
    static Text Label(Transform p, string s, int size, Color c, TextAnchor a)
    {
        var t = UI("T", p, typeof(Text)).GetComponent<Text>();
        t.font = UIKit.Font(); t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; return t;
    }

    void Start()
    {
        // U12: left rail = Profile / Shop / Friends (Missions joins it with U14); top = currencies + gear; bottom = HEROES + MULTI
        Round("LH_Profile", "lh.profile", "UI/ic_records", new Vector2(40, -262), () => ProfilePanel.Show(), out _profDot);
        Round("LH_Shop", "lh.shop", "UI/ic_shop", new Vector2(40, -382), () => { MarkShopSeen(); UIManager.Instance?.ShowCharSelect(); }, out _shopDot);
        Round("LH_Friends", "lh.friends", "UI/ic_multi", new Vector2(40, -502), () => FriendsPanel.Show(), out var fb);
        _badgeGo = fb;
        FirstWinChip();

        // mode / map card above PLAY
        var card = UI("LH_Mode", transform, typeof(Image), typeof(Button));
        var crt = RT(card); crt.anchorMin = crt.anchorMax = new Vector2(1, 0); crt.pivot = new Vector2(1, 0); crt.anchoredPosition = new Vector2(-40, 138); crt.sizeDelta = new Vector2(440, 118);
        card.GetComponent<Image>().color = new Color(1, 1, 1, 0);
        Skin(card.transform, "hud_card", new Vector2(500, 124));
        // U13: R1 map thumbnail on the left of the card
        var th = UI("LH_Thumb", card.transform, typeof(Image), typeof(Mask));
        var thr = RT(th); thr.anchorMin = thr.anchorMax = new Vector2(0, 0.5f); thr.pivot = new Vector2(0, 0.5f); thr.anchoredPosition = new Vector2(34, 0); thr.sizeDelta = new Vector2(132, 84);
        UIKit.Rounded(th.GetComponent<Image>(), Color.white); th.GetComponent<Mask>().showMaskGraphic = false;
        var thi = UI("img", th.transform, typeof(RawImage)); var thir = RT(thi); thir.anchorMin = Vector2.zero; thir.anchorMax = Vector2.one; thir.offsetMin = thir.offsetMax = Vector2.zero;
        _thumb = thi.GetComponent<RawImage>(); _thumb.raycastTarget = false;
        var m1 = _modeTitle = Label(card.transform, ModeTitle(), 20, new Color(1f, 0.82f, 0.25f), TextAnchor.MiddleLeft);
        var m1r = RT(m1.gameObject); m1r.anchorMin = m1r.anchorMax = new Vector2(0, 0.5f); m1r.pivot = new Vector2(0, 0.5f); m1r.anchoredPosition = new Vector2(182, 32); m1r.sizeDelta = new Vector2(250, 28);
        _modeMap = Label(card.transform, "", 24, UIKit.Cream, TextAnchor.MiddleLeft);
        var m2r = RT(_modeMap.gameObject); m2r.anchorMin = m2r.anchorMax = new Vector2(0, 0.5f); m2r.pivot = new Vector2(0, 0.5f); m2r.anchoredPosition = new Vector2(180, 2); m2r.sizeDelta = new Vector2(250, 32);
        // U13: mini pipeline 32 > 16 > 8 > 4 > 1 (dots + numbers)
        _pipe = UI("LH_Pipe", card.transform).transform;
        var ppr = RT(_pipe.gameObject); ppr.anchorMin = ppr.anchorMax = new Vector2(0, 0.5f); ppr.pivot = new Vector2(0, 0.5f); ppr.anchoredPosition = new Vector2(180, -32); ppr.sizeDelta = new Vector2(250, 30);
        _chg = Label(card.transform, "", 18, new Color(1f, 0.824f, 0.227f), TextAnchor.MiddleRight);
        var chr = RT(_chg.gameObject); chr.anchorMin = chr.anchorMax = new Vector2(1, 0.5f); chr.pivot = new Vector2(1, 0.5f); chr.anchoredPosition = new Vector2(-30, 32); chr.sizeDelta = new Vector2(140, 30);
        card.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); MapSelectPanel.Show(); });
        card.AddComponent<ButtonHover>(); Italic(card.transform);
        SkinMenu();
        ProfileHit();
        SoonSlots();
        StartCoroutine(OpenScreenFromUrl());
        if (Demo()) { Party[0] = new Member { name = "Rin", hero = 1, skin = 2, ready = true }; Party[1] = new Member { name = "senpai", hero = 3, skin = 0, ready = false }; }
        Refresh();
    }

    void OnEnable() { if (_modeMap != null) Refresh(); LocalizationManager.OnLanguageChanged += OnLang; }
    void OnDisable() { LocalizationManager.OnLanguageChanged -= OnLang; }
    void OnLang()
    {
        if (_modeMap != null) Refresh();
        foreach (var kv in _railLbl) if (kv.Key != null) kv.Key.text = L(kv.Value);
    }
    static string L(string k) => LocalizationManager.Instance?.Get(k) ?? LocalizationManager.Default(k);
    readonly Dictionary<Text, string> _railLbl = new Dictionary<Text, string>();
    readonly Dictionary<GameObject, Text> _dotTxt = new Dictionary<GameObject, Text>();
    GameObject _profDot, _shopDot;

    // ── U15: "first win of the day x2 coins" chip under the profile pill (bonus is paid in CoinHud.Grant) ──
    Text _fwText; GameObject _fwTick; RawImage _fwCoin;
    void FirstWinChip()
    {
        var c = UI("LH_FirstWin", transform, typeof(Image));
        var r = RT(c); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(26, -148); r.sizeDelta = new Vector2(400, 44);
        UIKit.Rounded(c.GetComponent<Image>(), new Color(0.07f, 0.04f, 0.13f, 0.78f)); c.GetComponent<Image>().raycastTarget = false;
        var edge = UI("Edge", c.transform, typeof(Image)); var er = RT(edge); er.anchorMin = new Vector2(0, 0); er.anchorMax = new Vector2(0, 1); er.pivot = new Vector2(0, 0.5f); er.sizeDelta = new Vector2(5, -10); er.anchoredPosition = new Vector2(6, 0);
        edge.GetComponent<Image>().color = new Color(1f, 0.82f, 0.25f); edge.GetComponent<Image>().raycastTarget = false;
        var ic = UI("Coin", c.transform, typeof(RawImage)); var ir = RT(ic); ir.anchorMin = ir.anchorMax = new Vector2(0, 0.5f); ir.anchoredPosition = new Vector2(36, 0); ir.sizeDelta = new Vector2(30, 30);
        _fwCoin = ic.GetComponent<RawImage>(); _fwCoin.texture = Resources.Load<Texture2D>("UI/ic_coin"); _fwCoin.raycastTarget = false;
        // tick = two bars (no glyph dependency on the font)
        _fwTick = UI("Tick", c.transform); var tr = RT(_fwTick); tr.anchorMin = tr.anchorMax = new Vector2(0, 0.5f); tr.anchoredPosition = new Vector2(36, 0); tr.sizeDelta = new Vector2(30, 30);
        var green = new Color(0.45f, 1f, 0.55f);
        var a = UI("a", _fwTick.transform, typeof(Image)); var ar = RT(a); ar.sizeDelta = new Vector2(6, 13); ar.anchoredPosition = new Vector2(-6, -3); ar.localRotation = Quaternion.Euler(0, 0, 45); a.GetComponent<Image>().color = green;
        var b = UI("b", _fwTick.transform, typeof(Image)); var br = RT(b); br.sizeDelta = new Vector2(6, 24); br.anchoredPosition = new Vector2(4, 1); br.localRotation = Quaternion.Euler(0, 0, -40); b.GetComponent<Image>().color = green;
        _fwText = Label(c.transform, "", 19, Color.white, TextAnchor.MiddleLeft); _fwText.fontStyle = FontStyle.Italic;
        var tt = RT(_fwText.gameObject); tt.anchorMin = tt.anchorMax = new Vector2(0, 0.5f); tt.pivot = new Vector2(0, 0.5f); tt.anchoredPosition = new Vector2(60, 0); tt.sizeDelta = new Vector2(330, 30);
    }
    void RefreshFirstWin()
    {
        if (_fwText == null) return;
        bool done = CoinHud.FirstWinDoneToday;
        _fwText.text = L(done ? "lh.firstwin.done" : "lh.firstwin");
        _fwText.color = done ? new Color(1, 1, 1, 0.6f) : Color.white;
        _fwCoin.gameObject.SetActive(!done); _fwTick.SetActive(done);
        var r = RT(_fwText.transform.parent.gameObject); r.sizeDelta = new Vector2(Mathf.Min(520f, 80f + _fwText.preferredWidth), 44);
    }

    // ── U16: red dots with a count — Profile (new matches in History), Shop (outfits you can now afford, unseen) ──
    static string ShopSeenKey(int k) => "u16_shop_seen_" + k;
    public static void MarkShopSeen()
    {
        int coins = CoinHud.Coins;
        for (int k = 1; k < Skins.PRICES.Length; k++) if (!Skins.Owned(k) && Skins.PRICES[k] <= coins) PlayerPrefs.SetInt(ShopSeenKey(k), 1);
        PlayerPrefs.Save();
    }
    void RefreshDots()
    {
        int prof = 0; long seen = 0; long.TryParse(PlayerPrefs.GetString("u16_prof_seen", "0"), out seen);
        foreach (var e in MatchLog.All()) if (e.t > seen) prof++;
        SetDot(_profDot, prof);
        int shop = 0, coins = CoinHud.Coins;
        for (int k = 1; k < Skins.PRICES.Length; k++) if (!Skins.Owned(k) && Skins.PRICES[k] <= coins && PlayerPrefs.GetInt(ShopSeenKey(k), 0) == 0) shop++;
        SetDot(_shopDot, shop);
    }
    void SetDot(GameObject d, int n)
    {
        if (d == null) return;
        d.SetActive(n > 0);
        if (n > 0 && _dotTxt.TryGetValue(d, out var t)) t.text = n > 9 ? "9+" : n.ToString();
    }

    // ── U12: nothing overlaps at 19.5:9 / 16:9 / 4:3 — squad slots tuck in next to the hero; on narrow screens the
    // mode card rises above the right slot instead of covering it ──
    float _lastW = -1f;
    void Layout()
    {
        float w = ((RectTransform)transform).rect.width;
        if (w <= 0f || Mathf.Abs(w - _lastW) < 1f) return;
        _lastW = w;
        var s0 = transform.Find("MM_PartySlot0") as RectTransform; var s1 = transform.Find("MM_PartySlot1") as RectTransform;
        var card = transform.Find("LH_Mode") as RectTransform;
        float cardLeft = w * 0.5f - 40f - (card ? card.sizeDelta.x : 500f);   // relative to the centre
        float x = Mathf.Min(400f, cardLeft - 65f - 24f);
        bool narrow = x < 262f;
        if (narrow) x = 300f;
        if (s1) Move(s1, new Vector2(x, s1.anchoredPosition.y));
        if (s0) Move(s0, new Vector2(-(x - 40f), s0.anchoredPosition.y));
        if (card) Move(card, new Vector2(-40f, narrow ? 452f : 138f));
    }
    static void Move(RectTransform r, Vector2 p)
    {
        var h = r.GetComponent<ButtonHover>();
        if (h) h.SetRest(p); else r.anchoredPosition = p;
    }


    /// "RACE · 16 PLAYERS" from the racers that actually exist in the scene (eliminated ones are only disabled).
    static string ModeTitle()
    {
        int n = FindObjectsByType<RacePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        if (n < 2) n = 32;
        var fmt = LocalizationManager.Instance?.Get("lobby.mode.fmt") ?? LocalizationManager.Default("lobby.mode.fmt");
        return string.Format(fmt, n);
    }

    /// ?screen=settings|heroes|friends|maps|records|multi opens that screen on load (UI review screenshots).
    static System.Collections.IEnumerator RaceLink(UIManager ui)
    {
        MapSelectPanel.Show();                                   // same path as a player: pick a map card…
        Button card = null;
        for (int tries = 0; tries < 40 && card == null; tries++)
        {
            yield return new WaitForSeconds(0.25f);
            foreach (var b in Resources.FindObjectsOfTypeAll<Button>())
                if (b.name.StartsWith("Card_") && b.gameObject.activeInHierarchy) { card = b; break; }
        }
        card?.onClick.Invoke();
        yield return new WaitForSeconds(0.5f);                   // …then Normal
        var nb = ui.difficultyPanel != null ? ui.difficultyPanel.transform.Find("DiffBtn_NORMAL")?.GetComponent<Button>() : null;
        nb?.onClick.Invoke();
    }

    System.Collections.IEnumerator OpenScreenFromUrl()
    {
        var u = Application.absoluteURL ?? "";
        int k = u.IndexOf("screen=");
        if (k < 0 && !u.Contains("trial=")) yield break;
        var sc = k >= 0 ? u.Substring(k + 7).Split('&')[0] : "race";   // CV2: ?trial=X alone = straight into that trial
        // U76: after the splash has really finished (a fixed 2.5 s lost the race on a loaded machine → the menu reveal hid the screen)
        float t0 = Time.unscaledTime;
        while (!SplashController.Done && Time.unscaledTime - t0 < 20f) yield return null;
        yield return new WaitForSecondsRealtime(0.4f);
        var ui = UIManager.Instance;
        switch (sc)
        {
            case "settings": ui?.ShowSettings(); break;
            case "heroes": ui?.ShowCharSelect(); break;
            case "friends": FriendsPanel.Show(); break;
            case "maps": MapSelectPanel.Show(); break;
            case "test": TestMenu.Show(); break;                                       // KRIS 17:0x test menu
            case "modes": LobbyV2.Instance?.OpenModes(1); break;                       // D3 review shot
            case "shop": case "quests": case "pass": case "club": case "mail": case "events": case "ranked":   // D4 stub screens
                LobbyV2.Instance?.OpenStub(sc); break;
            case "outfits": LobbyV2.Instance?.OpenShop(1); break;                     // U39 review shot
            case "buy": LobbyV2.Instance?.OpenShop(1, 5); break;                      // U38 review shot
            case "trails": LobbyV2.Instance?.OpenShop(2); break;                      // U36 review shots
            case "halos": LobbyV2.Instance?.OpenShop(3); break;
            case "frames": LobbyV2.Instance?.OpenShop(4); break;
            case "buytrail": LobbyV2.Instance?.OpenShop(2, 103); break;               // U37 try-on sheet
            case "buyhalo": LobbyV2.Instance?.OpenShop(3, 203); break;
            case "stub_heroes": LobbyV2.Instance?.OpenStub("heroes"); break;
            case "stub_friends": LobbyV2.Instance?.OpenStub("friends"); break;
            case "hero_detail": case "purchase": case "topup": case "leaderboards": case "custom": case "reward":   // D4b
                LobbyV2.Instance?.OpenStub(sc); break;
            case "stub_results": LobbyV2.Instance?.OpenStub("match_results"); break;
            case "records": case "profile": ProfilePanel.Show(); break;
            case "history": ProfilePanel.Show(1); break;
            case "stats": ProfilePanel.Show(2); break;                                 // U6
            case "ach": ProfilePanel.Show(3); break;                                   // U8
            case "style": ProfilePanel.Show(); break;                                  // U9 review shot (sheet opens)
            case "match": ProfilePanel.ShowMatchDemo(); break;                         // U5 review shot
            case "results": ui?.HideMainMenu(); ResultsPanel.ShowDemo(); break;
            case "levelup":   // U32 review shot (display only): &lv=N
            {
                int lvN = 3; var lvUrl = Application.absoluteURL ?? ""; int lvI = lvUrl.IndexOf("lv=");
                if (lvI >= 0) { int lvJ = lvI + 3, lvV = 0; while (lvJ < lvUrl.Length && char.IsDigit(lvUrl[lvJ])) lvV = lvV * 10 + (lvUrl[lvJ++] - '0'); if (lvV > 0) lvN = lvV; }
                LevelUpMoment.Show(Mathf.Max(1, lvN - 1), Mathf.Max(2, lvN)); break;
            }
            case "path": ui?.HideMainMenu(); RoundPath.DemoStart(false); break;        // U21
            case "roundcard": ui?.HideMainMenu(); RoundPath.DemoStart(true); break;    // U23
            case "multi": ui?.HideMainMenu(); ui?.ShowLobbyPanel(); break;
            case "loading": ui?.ShowLoading(); break;                                  // U66 review shot
            case "racercard": RacerCard.Show("KitsuneRun", 1, false); break;           // U11 review shot
            case "coinfly": yield return new WaitForSecondsRealtime(7f); LobbyV2.Instance?.DemoCoinFly(); break;                    // U20 review shot (display only)
            case "podium":   // U34 review shot: a race starts, after 8 s the podium of the current field is shown and held
                yield return new WaitForSecondsRealtime(1.5f);   // let the splash's menu fade-in finish first (else it can win over PLAY)
                MainMenuManager.QuickRace();
                if (RaceManager.Instance != null) RaceManager.Instance.StartCoroutine(PodiumHud.Demo(8f));
                break;
            case "race":   // straight into a Normal race on the first map (HUD review screenshots)
                yield return new WaitForSecondsRealtime(1.5f);   // same: menu reveal must be done before PLAY
                MainMenuManager.QuickRace();                       // exactly what the PLAY button does
                break;
        }
        Debug.Log("[UIShot] open " + sc);   // uishots.js waits for this line
    }


    // ── Racing-HUD skin (Kris pick: lobby mockup #9) ─────────────────────────────────────────────
    // Sprites drawn by Docs/mkhud.py: slanted plates, thin light outline, pink end-cap, checkered flags.
    static Texture2D Tex(string n) => Resources.Load<Texture2D>("UI/" + n);

    /// Hide the element's own plate and put a stretched sprite underneath its content.
    static void Skin(Transform t, string tex, Vector2? size = null)
    {
        if (t == null) return;
        foreach (var o in t.GetComponents<Shadow>()) Destroy(o);          // Outline derives from Shadow
        var img = t.GetComponent<Image>(); if (img) img.color = new Color(1, 1, 1, 0);
        var raw0 = t.GetComponent<RawImage>(); if (raw0) { raw0.texture = Tex(tex); raw0.color = Color.white; if (size.HasValue) ((RectTransform)t).sizeDelta = size.Value; return; }
        if (t.Find("Skin") == null)
        {
            var go = UI("Skin", t, typeof(RawImage)); go.transform.SetAsFirstSibling();
            var r = RT(go); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var raw = go.GetComponent<RawImage>(); raw.texture = Tex(tex); raw.raycastTarget = false;
        }
        if (size.HasValue) ((RectTransform)t).sizeDelta = size.Value;
    }

    static void Italic(Transform root)
    {
        if (root == null) return;
        foreach (var tx in root.GetComponentsInChildren<Text>(true))
            if (tx.text != "/") tx.fontStyle = FontStyle.Italic;
    }

    Text _xpCap;

    void SkinMenu()
    {
        var t = transform;
        // top-left profile plate (behind name + XP)
        var prof = t.Find("MM_ProfilePill") as RectTransform;
        if (prof) { Skin(prof, "hud_profile", new Vector2(430, 72)); prof.anchoredPosition = new Vector2(78, -30); }
        var xp = t.Find("MM_Xp/f"); if (xp) xp.GetComponent<Image>().color = new Color(1f, 0.824f, 0.227f);
        var xpt = t.Find("MM_Xp");
        if (xpt && xpt.Find("Cap") == null)
        {
            var cap = Label(xpt, "", 18, new Color(1, 1, 1, 0.85f), TextAnchor.MiddleRight); cap.name = "Cap"; cap.fontStyle = FontStyle.Italic;
            var cr = RT(cap.gameObject); cr.anchorMin = cr.anchorMax = new Vector2(1, 0.5f); cr.pivot = new Vector2(1, 0f); cr.anchoredPosition = new Vector2(0, 6); cr.sizeDelta = new Vector2(220, 24);
            _xpCap = cap;
        }
        if (xpt) { xpt.GetComponent<Image>().color = new Color(1, 1, 1, 0.18f); ((RectTransform)xpt).sizeDelta = new Vector2(240, 8); ((RectTransform)xpt).anchoredPosition = new Vector2(150, -74); }
        // top-right coins + gear
        var gear = t.Find("MM_Settings") as RectTransform;
        if (gear) { Skin(gear, "hud_chip_sm", new Vector2(104, 62)); gear.anchoredPosition = new Vector2(-24, -28); var g = gear.Find("gear") as RectTransform; if (g) g.sizeDelta = new Vector2(38, 38); }
        var coin = t.Find("MM_CoinPill") as RectTransform;
        if (coin) { Skin(coin, "hud_chip", new Vector2(210, 62)); coin.anchoredPosition = new Vector2(-130, -28); var ci = coin.Find("MM_CoinIc") as RectTransform; if (ci) { ci.sizeDelta = new Vector2(44, 44); ci.anchoredPosition = new Vector2(30, 0); } var ct = coin.Find("MM_Coins") as RectTransform; if (ct) ct.anchoredPosition = new Vector2(-40, 0); }
        // bottom nav strip + PLAY
        Skin(t.Find("MM_Bar/MM_Strip"), "hud_strip");
        foreach (var n in new[] { "MM_Bar/MM_Strip/MM_StripEdge", "MM_Bar/MM_Strip/MM_StripLine" }) { var e = t.Find(n); if (e) e.gameObject.SetActive(false); }
        var play = t.Find("MM_Bar/MM_Play") as RectTransform;
        if (play)
        {
            Skin(play, "hud_play", new Vector2(400, 100)); play.anchoredPosition = new Vector2(-24, 0);
            var ic = play.Find("MM_PlayIc"); if (ic) ic.gameObject.SetActive(false);
            var l = play.Find("MM_Play_Lbl") as RectTransform; if (l) { l.anchoredPosition = new Vector2(-22, 0); var lt = l.GetComponent<Text>(); lt.fontSize = 46; lt.alignment = TextAnchor.MiddleLeft; }
        }
        Italic(t.Find("MM_Bar")); Italic(prof); Italic(coin);
        var nm = t.Find("MM_Name"); if (nm) nm.GetComponent<Text>().fontStyle = FontStyle.Italic;
    }

    // ── U1: the avatar / profile pill is one big tap target → Profile ─────────────────────────────
    static LobbyHud _me;
    void ProfileHit()
    {
        _me = this;
        var hit = UI("LH_ProfileHit", transform, typeof(Image), typeof(Button));
        var r = RT(hit); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(14, -10); r.sizeDelta = new Vector2(520, 130);
        var img = hit.GetComponent<Image>(); img.color = new Color(1, 1, 1, 0.001f);
        var b = hit.GetComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { Sfx.Play("click"); ProfilePanel.Show(); });
        RefreshName();
    }
    public static void RefreshName()
    {
        if (_me == null) return;
        var nm = _me.transform.Find("MM_Name"); if (nm) nm.GetComponent<Text>().text = ProfilePanel.Nick;
    }

    // ── Party (squad) members standing in the slots ─────────────────────────────────────────────
    public struct Member { public string name; public int hero; public int skin; public bool ready; }
    /// Who is in each squad slot (null = empty "+ INVITE"). Filled by the online lobby later; ?partydemo=1 previews it.
    public static Member?[] Party = new Member?[2];
    readonly GameObject[] _mem = new GameObject[2];

    static bool Demo() => Application.absoluteURL != null && Application.absoluteURL.Contains("partydemo");

    float _lvT;
    void Update()
    {
        Layout();
        for (int i = 0; i < 2; i++) ShowMember(i);
        if ((_lvT -= Time.unscaledDeltaTime) <= 0f) { _lvT = 0.5f; RefreshLevel(); RefreshFirstWin(); RefreshDots(); }
        if (_shake > 0f) Shake();
    }

    // ── G2: level badge reads the profile directly (GameObject.Find in CoinHud misses it while the menu is hidden) ──
    Text _lvlText;
    void RefreshLevel()
    {
        if (_lvlText == null)
        {
            var b = transform.Find("MM_Lvl") as RectTransform; if (b == null) return;
            b.sizeDelta = new Vector2(48, 48); b.anchoredPosition = new Vector2(62, -110);
            _lvlText = b.GetComponentInChildren<Text>(true); if (_lvlText == null) return;
            var tr = (RectTransform)_lvlText.transform; tr.sizeDelta = new Vector2(48, 48);
            _lvlText.fontSize = 26; _lvlText.fontStyle = FontStyle.Bold; _lvlText.horizontalOverflow = HorizontalWrapMode.Overflow;
        }
        int lv = CoinHud.Level, xp = CoinHud.Xp, need = CoinHud.XpToNext(lv);
        _lvlText.text = lv.ToString();
        var xpt = transform.Find("MM_Xp") as RectTransform;
        if (xpt != null)
        {
            var f = xpt.Find("f") as RectTransform; if (f) f.sizeDelta = new Vector2(xpt.sizeDelta.x * Mathf.Clamp01(xp / (float)need), 0f);
            if (_xpCap != null) _xpCap.text = LobbyV2.L("LV ", "УР ") + lv + "  ·  " + xp + " / <color=#E91E63>" + need + " XP</color>";
        }
    }

    // ── G4: the web build has no online squad yet → the "+ INVITE" places say SOON instead of opening a dead lobby ──
    static bool WebSoon() => Application.platform == RuntimePlatform.WebGLPlayer || (Application.absoluteURL ?? "").Contains("soon=1");
    float _shake; RectTransform _shakeRt; Vector2 _shakeBase;
    void SoonSlots()
    {
        if (!WebSoon()) return;
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        for (int i = 0; i < 2; i++)
        {
            var slot = transform.Find("MM_PartySlot" + i) as RectTransform; if (slot == null) continue;
            var mb = slot.GetComponent<MenuButton>(); if (mb) DestroyImmediate(mb);
            var btn = slot.GetComponent<Button>(); btn.onClick.RemoveAllListeners();
            var rt = slot; var basePos = slot.anchoredPosition;
            btn.onClick.AddListener(() => { Sfx.Play("click"); if (_shake <= 0f) { _shakeRt = rt; _shakeBase = rt.anchoredPosition; } _shake = 0.4f; });
            // sweep: Outline draws offset COPIES of the fill → a see-through fill looked like a flat yellow box; near-opaque
            // dark card + thin gold edge reads as a locked slot (project is in LINEAR colour space: low-alpha tints blend much brighter)
            var img = slot.GetComponent<Image>(); if (img) img.color = new Color(1f, 0.78f, 0.25f, 0.85f);   // gold rim (the inset child is the dark fill)
            var ol = slot.GetComponent<Outline>(); if (ol) DestroyImmediate(ol);
            var edge = new GameObject("SoonEdge", typeof(RectTransform), typeof(Image)); edge.transform.SetParent(slot, false); edge.transform.SetAsFirstSibling();
            var ert = (RectTransform)edge.transform; ert.anchorMin = Vector2.zero; ert.anchorMax = Vector2.one; ert.offsetMin = new Vector2(3, 3); ert.offsetMax = new Vector2(-3, -3);
            var eimg = edge.GetComponent<Image>(); eimg.sprite = img ? img.sprite : null; eimg.type = Image.Type.Sliced; eimg.color = new Color(0.08f, 0.05f, 0.15f, 1f); eimg.raycastTarget = false;
            var plus = slot.Find("MM_PartyPlus" + i)?.GetComponent<Text>();
            if (plus) { plus.text = "?"; plus.fontSize = 96; plus.color = new Color(1f, 0.82f, 0.25f, 0.55f); }
            var lbl = slot.Find("MM_PartyTag" + i + "/MM_PartyTagLbl" + i)?.GetComponent<Text>();
            if (lbl) { lbl.text = ru ? "СКОРО" : "SOON"; lbl.color = new Color(1f, 0.82f, 0.25f); lbl.fontStyle = FontStyle.BoldAndItalic; }
            var sub = Label(slot, ru ? "онлайн-отряд" : "online squad", 17, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleCenter);
            var sr = RT(sub.gameObject); sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0f); sr.anchoredPosition = new Vector2(0, -70); sr.sizeDelta = new Vector2(200, 24);
            sub.fontStyle = FontStyle.Italic; sub.name = "Soon";
        }
    }
    void Shake()
    {
        _shake -= Time.unscaledDeltaTime;
        if (_shakeRt == null) return;
        float k = Mathf.Max(0f, _shake) / 0.4f;
        _shakeRt.anchoredPosition = _shakeBase + new Vector2(Mathf.Sin(_shake * 70f) * 10f * k, 0f);
        if (_shake <= 0f) _shakeRt.anchoredPosition = _shakeBase;
    }

    void ShowMember(int i)
    {
        var slot = transform.Find("MM_PartySlot" + i);
        if (slot == null) return;
        var m = Party[i];
        bool has = m.HasValue;
        // card ("+ INVITE") only when the place is free
        var img = slot.GetComponent<Image>(); if (img) img.enabled = !has;
        foreach (Transform c in slot) c.gameObject.SetActive(!has);
        if (!has) { if (_mem[i]) _mem[i].SetActive(false); return; }
        if (_mem[i] == null)
        {
            var go = UI("LH_Member" + i, transform);
            go.transform.SetSiblingIndex(slot.GetSiblingIndex());
            // the teammate is a full MenuHero (breathing, flutter, weight shift + dust, glances) with THEIR hero/skin
            var hgo = new GameObject("Hero", typeof(RectTransform)); hgo.SetActive(false);
            hgo.transform.SetParent(go.transform, false);
            var hr = (RectTransform)hgo.transform; hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 0f); hr.pivot = new Vector2(0.5f, 0f); hr.sizeDelta = new Vector2(300, 770); hr.anchoredPosition = Vector2.zero;
            hgo.AddComponent<RawImage>().raycastTarget = false;
            var mh = hgo.AddComponent<MenuHero>(); mh.keepAspect = true; mh.targetHeight = 770f; mh.rimGlow = true;
            mh.heroOverride = Mathf.Abs(m.Value.hero) % CharacterRunner.SETS.Length; mh.skinOverride = m.Value.skin;
            hgo.SetActive(true);
            var tag = UI("Tag", go.transform, typeof(Image)); var tr = RT(tag); tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 1f); tr.pivot = new Vector2(0.5f, 0f); tr.anchoredPosition = new Vector2(0, 14); tr.sizeDelta = new Vector2(240, 96);
            tag.GetComponent<Image>().color = new Color(1, 1, 1, 0); Skin(tag.transform, "hud_tag", new Vector2(220, 80));
            var nm = Label(tag.transform, "", 28, Color.white, TextAnchor.MiddleCenter); nm.name = "Name"; var nr = RT(nm.gameObject); nr.anchorMin = nr.anchorMax = new Vector2(0.5f, 1f); nr.anchoredPosition = new Vector2(-16, -26); nr.sizeDelta = new Vector2(150, 36);
            var st = Label(tag.transform, "", 16, Color.white, TextAnchor.MiddleCenter); st.name = "State"; var str = RT(st.gameObject); str.anchorMin = str.anchorMax = new Vector2(0.5f, 0f); str.anchoredPosition = new Vector2(-20, 20); str.sizeDelta = new Vector2(150, 24);
            Italic(tag.transform);
            _mem[i] = go;
        }
        var mg = _mem[i]; mg.SetActive(true);
        var srt = (RectTransform)slot;
        var r = RT(mg); r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f); r.pivot = new Vector2(0.5f, 0f);
        var hmh = mg.transform.Find("Hero")?.GetComponent<MenuHero>();
        if (hmh) { hmh.heroOverride = Mathf.Abs(m.Value.hero) % CharacterRunner.SETS.Length; hmh.skinOverride = m.Value.skin; }
        r.sizeDelta = new Vector2(300, 600);
        r.anchoredPosition = new Vector2(srt.anchoredPosition.x, 112);
        var nmT = mg.transform.Find("Tag/Name").GetComponent<Text>(); nmT.text = m.Value.name;
        var stT = mg.transform.Find("Tag/State").GetComponent<Text>();
        stT.text = m.Value.ready ? LobbyV2.L("READY", "ГОТОВ") : LobbyV2.L("PICKING", "ВЫБИРАЕТ");
        stT.color = m.Value.ready ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.82f, 0.25f);
        r.localScale = Vector3.one;   // Kris: no mirrored characters, ever
        var tagT = mg.transform.Find("Tag"); tagT.localScale = r.localScale;                        // keep the text readable
    }

    void Refresh()
    {
        try { CoinHud.RefreshMenu(); } catch { }
        if (_modeTitle != null) _modeTitle.text = ModeTitle();
        var cur = CustomMapRace.Current;
        if (cur == null && DefaultLevels.OneMap) foreach (var m in DefaultLevels.Visible()) if (m.level != null) { cur = m.level; break; }   // M16b: the one R1 map
        _modeMap.text = (cur != null ? cur.name : (LocalizationManager.Instance?.Get("lobby.choose") ?? LocalizationManager.Default("lobby.choose"))).ToUpperInvariant();
        if (_chg != null) { _chg.text = LocalizationManager.Instance?.Get("lobby.change") ?? LocalizationManager.Default("lobby.change"); _chg.gameObject.SetActive(!DefaultLevels.OneMap); }
        if (_thumb != null)
        {
            var tex = cur != null ? Resources.Load<Texture2D>("UI/mapthumb_" + (cur.name ?? "").ToLowerInvariant().Replace(" ", "")) : null;
            _thumb.texture = tex; _thumb.color = tex != null ? Color.white : new Color(0.3f, 0.2f, 0.4f, 1f);
        }
        Pipeline();
        int n = FriendsPanel.Friends().Count;
        if (_badgeGo != null) _badgeGo.SetActive(n > 0);
        if (_friendsBadge != null) _friendsBadge.text = n.ToString();
    }

    /// U13: "32 > 16 > 8 > 4 > 1" — the match funnel, numbers with small pink dots between them.
    void Pipeline()
    {
        if (_pipe == null) return;
        for (int i = _pipe.childCount - 1; i >= 0; i--) Destroy(_pipe.GetChild(i).gameObject);
        int n = FindObjectsByType<RacePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length; if (n < 8) n = 32;
        var f = new List<int>(); while (n > 4) { f.Add(n); n /= 2; } f.Add(4); f.Add(1);
        float x = 0f;
        for (int i = 0; i < f.Count; i++)
        {
            var t = Label(_pipe, f[i].ToString(), 22, i == f.Count - 1 ? new Color(1f, 0.82f, 0.25f) : Color.white, TextAnchor.MiddleLeft);
            t.fontStyle = FontStyle.BoldAndItalic;
            var r = RT(t.gameObject); r.anchorMin = r.anchorMax = new Vector2(0, 0.5f); r.pivot = new Vector2(0, 0.5f); r.anchoredPosition = new Vector2(x, 0); r.sizeDelta = new Vector2(40, 28);
            x += t.preferredWidth + 8f;
            if (i == f.Count - 1) break;
            for (int d = 0; d < 2; d++)
            {
                var dot = UI("d", _pipe, typeof(Image)); var dr = RT(dot); dr.anchorMin = dr.anchorMax = new Vector2(0, 0.5f); dr.anchoredPosition = new Vector2(x + 3 + d * 9, 0); dr.sizeDelta = new Vector2(5, 5);
                dot.GetComponent<Image>().color = new Color(1f, 0.824f, 0.227f, 0.6f + 0.4f * d); dot.GetComponent<Image>().raycastTarget = false;
            }
            x += 26f;
        }
    }

    void Round(string name, string label, string icon, Vector2 pos, Action onClick, out GameObject badge)
    {
        var b = UI(name, transform, typeof(Image), typeof(Button));
        var r = RT(b); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(pos.x + 60, pos.y); r.sizeDelta = new Vector2(84, 84);
        var img = b.GetComponent<Image>(); img.sprite = UIKit.Round(); img.color = new Color(1, 1, 1, 0);
        Skin(b.transform, "hud_round");
        var ic = UI("ic", b.transform, typeof(RawImage)); var ir = RT(ic); ir.sizeDelta = new Vector2(44, 44); ir.anchoredPosition = new Vector2(0, 2);
        ic.GetComponent<RawImage>().texture = Resources.Load<Texture2D>(icon); ic.GetComponent<RawImage>().raycastTarget = false;
        var t = Label(b.transform, L(label), 19, Color.white, TextAnchor.MiddleCenter); _railLbl[t] = label;
        var tr = RT(t.gameObject); tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0); tr.anchoredPosition = new Vector2(0, -16); tr.sizeDelta = new Vector2(200, 34);
        var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(0, -2);
        b.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); onClick(); });
        b.AddComponent<ButtonHover>(); Italic(b.transform);
        // count badge (top-right)
        badge = UI("Badge", b.transform, typeof(Image)); var br = RT(badge); br.anchorMin = br.anchorMax = new Vector2(1, 1); br.anchoredPosition = new Vector2(-8, -8); br.sizeDelta = new Vector2(30, 30);
        badge.GetComponent<Image>().sprite = UIKit.Round(); badge.GetComponent<Image>().color = new Color(0.92f, 0.24f, 0.24f);
        var bt = Label(badge.transform, "0", 22, Color.white, TextAnchor.MiddleCenter); var btr = RT(bt.gameObject); btr.anchorMin = Vector2.zero; btr.anchorMax = Vector2.one; btr.offsetMin = btr.offsetMax = Vector2.zero;
        if (name == "LH_Friends") _friendsBadge = bt; else { _dotTxt[badge] = bt; badge.SetActive(false); }
    }
}
