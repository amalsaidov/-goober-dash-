using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// D4 (Kris 23.12 14:53): placeholder screens from the UX skeleton (~/goober-diag/design/ux/wf/*.png) so the whole
/// navigation can be "lived through" before each screen gets real content. One shared header
/// "← Back | caption + title | coins + | gems + | ⌂ lobby"; the body is the wireframe's own box layout
/// (Resources/UI2/stubs.txt, exported from design/ux/src/screens.py, RU+EN), drawn as dark-grey kit blocks.
/// Tabs switch, a few boxes already lead somewhere real (heroes → hero select, PLAY RANKED → modes, …), the rest toast "soon".
/// Back returns to where it was opened from (lobby or mode select), ⌂ always to the lobby. Esc / phone Back = Back.
/// ?screen=shop|quests|pass|club|mail|events|ranked|stub_heroes|stub_friends opens one directly.
public partial class LobbyV2
{
    public static bool StubOpen => Instance != null && Instance._stub != null && Instance._stub.gameObject.activeInHierarchy;

    RectTransform _stub, _stubSafe; string _stubKey; float _stubT0; CanvasGroup _stubCg;
    Text _stubCoins, _stubGems;
    readonly List<KeyValuePair<string, Image>> _stubTabs = new List<KeyValuePair<string, Image>>();

    struct StubItem { public int x, y, w, h, sz; public string kind, align, act, ru, en; public bool sel, dot; }
    static Dictionary<string, List<StubItem>> _stubData;

    static void LoadStubs()
    {
        if (_stubData != null) return;
        _stubData = new Dictionary<string, List<StubItem>>();
        var ta = Resources.Load<TextAsset>("UI2/stubs");
        if (ta == null) return;
        foreach (var line in ta.text.Split('\n'))
        {
            var p = line.TrimEnd('\r').Split('|');
            if (p.Length < 13) continue;
            var it = new StubItem
            {
                x = int.Parse(p[1]), y = int.Parse(p[2]), w = int.Parse(p[3]), h = int.Parse(p[4]), kind = p[5], sel = p[6] == "1",
                align = p[7], sz = int.Parse(p[8]), dot = p[9] == "1", act = p[10], ru = p[11].Replace("\\n", "\n"), en = p[12].Replace("\\n", "\n")
            };
            if (!_stubData.TryGetValue(p[0], out var l)) _stubData[p[0]] = l = new List<StubItem>();
            l.Add(it);
        }
    }

    static string StubTitle(string k)
    {
        switch (k)
        {
            case "shop": return L("SHOP", "МАГАЗИН");
            case "heroes": return L("HEROES · 5 / 8", "ГЕРОИ · 5 / 8");
            case "quests": return L("MISSIONS", "ЗАДАНИЯ");
            case "pass": return L("PASS · SEASON 1", "ПРОПУСК · СЕЗОН 1");
            case "friends": return L("FRIENDS", "ДРУЗЬЯ");
            case "club": return L("CLAN", "КЛАН");
            case "mail": return L("MAIL", "ПОЧТА");
            case "events": return L("EVENTS", "СОБЫТИЯ");
            case "ranked": return L("RANKED", "РЕЙТИНГ");
            case "hero_detail": return ProfilePanel.HERO_NAMES[Mathf.Max(0, CharacterRunner.PlayerChoice) % ProfilePanel.HERO_NAMES.Length].ToUpperInvariant();
            case "purchase": return L("PURCHASE", "ПОКУПКА");
            case "topup": return L("GEMS", "САМОЦВЕТЫ");
            case "leaderboards": return L("LEADERBOARD", "ТАБЛИЦА ЛИДЕРОВ");
            case "custom": return L("CUSTOM MATCH", "СВОЙ МАТЧ");
            case "reward": return L("REWARD", "НАГРАДА");
            case "match_results": return L("MATCH RESULTS", "ИТОГИ МАТЧА");
        }
        return k.ToUpperInvariant();
    }

    // ── open / close ────────────────────────────────────────────────────────────────────────────
    /// D4b: screens opened from inside a stub (shop → purchase → top-up) stack up; Back walks back down, ⌂ clears it.
    readonly Stack<string> _stubStack = new Stack<string>();
    public void OpenStub(string key) { _stubStack.Clear(); if (key == "shop") _shopTab = 0; OpenStubRaw(key, 1); }
    public void OpenShop(int tab, int sheet = -1) { OpenStub("shop"); if (tab != 0) { _shopTab = tab; OpenStubRaw("shop"); } if (sheet >= 0) OpenSheet(sheet); }
    void PushStub(string key) { if (_stubKey != null && _stubKey != key) _stubStack.Push(_stubKey); OpenStubRaw(key, 1); }
    /// dir: 1 = forward (slides in from the right), -1 = back (from the left), 0 = same screen redrawn (no transition)
    void OpenStubRaw(string key, int dir = 0)
    {
        if (!_built) return;
        LoadStubs();
        if (!_stubData.ContainsKey(key)) { Soon(StubTitle(key)); return; }
        if (key == "mail" && PlayerPrefs.GetInt("mail_welcome_read", 0) == 0) { PlayerPrefs.SetInt("mail_welcome_read", 1); PlayerPrefs.Save(); }
        if (key == "pass") { PlayerPrefs.SetInt("pass_seen_lv", CoinHud.Level); PlayerPrefs.Save(); }
        bool swap = _stub != null;
        if (_stub != null) Destroy(_stub.gameObject);
        _stub = null; _stubKey = key;
        BuildStub(key);
        StubIn(key, swap, dir);
        Refresh();
    }
    /// D6: from the lobby the whole screen fades in with the content sliding from the right; between stubs the backdrop
    /// stays opaque (no lobby flash) and only the content slides from the side you go to; windows pop from 0.94.
    void StubIn(string key, bool swap, int dir)
    {
        _stubCg.alpha = 1f;
        if (dir == 0) return;
        bool window = key == "purchase" || key == "reward";
        if (!swap) Fx(_stubCg, null, 0f, 1f, Vector2.zero, Vector2.zero, FxIn);
        var target = window ? _stubSafe.Find("Body") as RectTransform : _stubSafe;
        if (target == null) return;
        var cg = Cg(target.gameObject);
        if (window) Fx(cg, target, 0f, 1f, Vector2.zero, Vector2.zero, FxIn, null, 0.94f, 1f);
        else Fx(cg, target, swap ? 0f : 1f, 1f, new Vector2(FxSlide * dir, 0), Vector2.zero, FxIn);
    }
    /// home = also leave the mode select (⌂); plain Back returns to whatever was under the stub.
    public void CloseStub(bool home = false)
    {
        if (!home && SheetBack()) return;
        if (home) CloseSheet();
        if (!home && _stubStack.Count > 0) { OpenStubRaw(_stubStack.Pop(), -1); return; }
        _stubStack.Clear();
        if (_stub != null && isActiveAndEnabled && !Opts.ReduceMotion)
        {   // D6: fade out (130 ms) sliding a little to the right, then destroy; the screen under it is live at once
            var old = _stub; var cg = _stubCg; cg.blocksRaycasts = false; old.name = "L2_StubOut";
            Fx(cg, _stubSafe, cg.alpha, 0f, Vector2.zero, new Vector2(FxSlide * 0.6f, 0), FxOut, () => { if (old != null) Destroy(old.gameObject); }, 1f, 1f, true);
            _stub = null; _stubKey = null;
        }
        else KillStub();
        if (home) CloseModes();
        _lastW = -1f; Refresh();
    }
    /// destroy the stub without touching the back stack (language rebuild keeps where you were)
    void KillStub()
    {
        if (_stub != null) Destroy(_stub.gameObject);
        _stub = null; _stubKey = null;
    }
    // ── build ───────────────────────────────────────────────────────────────────────────────────
    void BuildStub(string key)
    {
        _stub = (RectTransform)Go("L2_Stub", _root).transform; Stretch(_stub);
        _stubCg = _stub.gameObject.AddComponent<CanvasGroup>(); _stubT0 = Time.unscaledTime;
        var bd = Go("backdrop", _stub, typeof(Image)).GetComponent<Image>(); bd.color = Hex(0x0d1119); bd.raycastTarget = true;
        Stretch(bd.rectTransform, -400, -400, -400, -400);
        _stubSafe = (RectTransform)Go("Safe", _stub).transform;
        _stubSafe.anchorMin = _safe.anchorMin; _stubSafe.anchorMax = _safe.anchorMax; _stubSafe.offsetMin = _stubSafe.offsetMax = Vector2.zero;

        // header: back · caption/title ··· coins+ · gems+ · home
        var back = Panel(_stubSafe, "StubBack", Btn, 12, true); Place(back.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(48, -96), new Vector2(88, 88));
        Click(back.GetComponent<Button>(), () => CloseStub());
        Icon(back.transform, "back", 44, Txt);
        var cap = T(_stubSafe, IsInfoPage(key) ? InfoCaption(key) : key == "shop" ? L("COSMETICS · FOR COINS", "КОСМЕТИКА · ЗА МОНЕТЫ") : key == "quests" ? L("DAILY · WEEKLY CHESTS", "ДЕНЬ · НЕДЕЛЬНЫЕ СУНДУКИ") : L("PREVIEW · COMING SOON", "МАКЕТ · СКОРО"), 22, Yel, Bold); Place(cap.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(160, -62), new Vector2(500, 28));
        var ttl = T(_stubSafe, IsInfoPage(key) ? InfoTitle(key) : StubTitle(key), 64, Txt, Heavy); Place(ttl.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(156, -110), new Vector2(900, 76));

        var home = Panel(_stubSafe, "Home", Btn, 12, true); Place(home.gameObject, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-48, -96), new Vector2(88, 88));
        Click(home.GetComponent<Button>(), () => CloseStub(true));
        Icon(home.transform, "home", 44, Txt);
        float x = -48 - 88 - 16;
        var gem = StubChip("Gems", "gem", Gem, out _stubGems, () => { if (_stubKey != "topup") PushStub("topup"); });
        var coin = StubChip("Coins", "UI/ic_coin", Color.white, out _stubCoins, () => { if (_stubKey != "shop") PushStub("shop"); });
        _stubGems.text = Num(PlayerPrefs.GetInt("gems", 0)); _stubCoins.text = Num(CoinHud.Coins);
        float gw = 82 + _stubGems.preferredWidth + 16 + 56 + 10, cw = 82 + _stubCoins.preferredWidth + 16 + 56 + 10;
        if (GemsLive) { gem.sizeDelta = new Vector2(gw, 88); gem.anchoredPosition = new Vector2(x, -96); x -= gw + 16; }
        else gem.gameObject.SetActive(false);   // task 50: no gems in the game yet
        coin.sizeDelta = new Vector2(cw, 88); coin.anchoredPosition = new Vector2(x, -96);

        // body: the wireframe's boxes, wf space x 20..1900, y 130..1070 → the area under the header
        var body = (RectTransform)Go("Body", _stubSafe).transform; Stretch(body, 48, 40, 48, 168);
        if (key == "purchase" || key == "reward")
        {   // window over a dimmed screen: dim the header too, the card sits on top
            var dim = Go("dim", _stubSafe, typeof(Image)).GetComponent<Image>(); dim.color = new Color(0, 0, 0, 0.55f); dim.raycastTarget = false;
            Stretch(dim.rectTransform, -400, -400, -400, -400); body.SetAsLastSibling();
        }
        _stubTabs.Clear();
        if (key == "shop") { BuildShop(body); _toast.SetAsLastSibling(); return; }   // U38–U40: the real shop
        if (key == "quests") { BuildQuests(body); _toast.SetAsLastSibling(); return; }   // U14: real missions
        if (IsInfoPage(key)) { BuildInfo(body, key); _toast.SetAsLastSibling(); return; }   // task 50: real pass / mail / event pages
        var items = _stubData[key];
        foreach (var it in items) StubBox(body, key, it, items);
        _toast.SetAsLastSibling();
    }

    RectTransform StubChip(string n, string icon, Color ic, out Text num, Action a)
    {
        var c = Panel(_stubSafe, n, Btn, 12, true); var r = Place(c.gameObject, new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(240, 88));
        Click(c.GetComponent<Button>(), a);
        var i = Icon(c.transform, icon, 46, ic); Place(i.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(46, 46));
        num = T(c.transform, "0", 36, Txt, Bold); Place(num.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(82, 1), new Vector2(160, 50));
        var pb = Panel(c.transform, "Plus", In2, 8); Place(pb.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(56, 56));
        Icon(pb.transform, "plus", 28, Txt);
        return r;
    }

    static string TabGroup(StubItem it, List<StubItem> all)
    {
        int sameY = 0; foreach (var o in all) if (o.kind == "tab" && o.y == it.y) sameY++;
        return sameY > 1 ? "y" + it.y : "x" + it.x;
    }

    void StubBox(RectTransform body, string key, StubItem it, List<StubItem> all)
    {
        const float WX = 1880f, WY = 940f, gap = 4f;
        string label = (Ru ? it.ru : it.en).Replace("{nick}", ProfilePanel.Nick ?? L("You", "Ты"));
        string first = label.Split('\n')[0].Trim();
        bool hero = it.act.StartsWith("hero") && it.act.Length == 5, locked = it.act == "lock";
        int heroIdx = hero ? it.act[4] - '0' : -1;
        bool sel = it.sel;
        if (key == "heroes" && (hero || locked)) sel = hero && heroIdx == Mathf.Max(0, CharacterRunner.PlayerChoice) % CharacterRunner.SETS.Length;

        bool interactive = it.kind == "tab" || it.kind == "btn" || it.kind == "primary" || it.kind == "input" || it.act != "";
        Color bg; Color fg = Txt; Font f = Bold;
        switch (it.kind)
        {
            case "tab": bg = sel ? Yel : Pan; fg = sel ? Ink : Txt; f = HeavyI; break;
            case "primary": bg = Yel; fg = Ink; f = Heavy; break;
            case "row": bg = Pan; f = Semi; break;
            case "panel": bg = Hex(0x171c28, 0.97f); f = Semi; break;
            case "img": bg = Hex(0x1f2534, 0.97f); fg = Mut; f = Heavy; break;
            case "input": bg = Dark; fg = Mut; f = Semi; break;
            case "text": bg = Color.clear; fg = Mut; f = Semi; break;
            default: bg = sel ? Hex(0x2d3548) : In2; break;
        }
        if (hero || locked) { bg = sel ? Hex(0x2d3548) : Pan; fg = Txt; }
        bool anchorTop = false;
        RectTransform r;
        Image img = null;
        if (it.kind == "text") r = (RectTransform)Go("txt", body).transform;
        else { img = Panel(body, "box", bg, it.kind == "primary" ? 18 : 10, interactive); r = (RectTransform)img.transform; }
        r.anchorMin = new Vector2((it.x - 20) / WX, 1f - (it.y + it.h - 130) / WY);
        r.anchorMax = new Vector2((it.x + it.w - 20) / WX, 1f - (it.y - 130) / WY);
        r.offsetMin = new Vector2(gap, gap); r.offsetMax = new Vector2(-gap, -gap);

        if (it.kind == "img")
        {
            // placeholder picture: a faint X across the box (the wireframe's "image goes here")
            var xr = Go("x", r, typeof(RawImage)).GetComponent<RawImage>(); xr.texture = Cross(); xr.color = new Color(1, 1, 1, 0.07f); xr.raycastTarget = false; Stretch(xr.rectTransform, 6, 6, 6, 6);
            if (key == "heroes" || key == "hero_detail" || key == "purchase" || key == "match_results")
            {   // live preview of the player's hero, front art, never mirrored
                var set = CharacterRunner.SETS[Mathf.Max(0, CharacterRunner.PlayerChoice) % CharacterRunner.SETS.Length];
                var tex = key == "match_results" ? Resources.Load<Texture2D>("Characters/" + set + "_victory") : null;
                if (tex == null) tex = Resources.Load<Texture2D>("Characters/" + set + "_idle");
                if (tex != null)
                {
                    xr.color = new Color(1, 1, 1, 0.04f);
                    var hi = Go("hero", r, typeof(RawImage)).GetComponent<RawImage>(); hi.texture = tex; hi.raycastTarget = false;
                    var hr = hi.rectTransform; hr.anchorMin = new Vector2(0.5f, 0); hr.anchorMax = new Vector2(0.5f, 0); hr.pivot = new Vector2(0.5f, 0);
                    float hs = key == "match_results" ? 0.72f : key == "hero_detail" ? 1.8f : key == "purchase" ? 1.25f : 1.45f;
                    float hy = key == "match_results" ? 8f : key == "purchase" ? 14f : 70f;
                    hr.anchoredPosition = new Vector2(0, hy); hr.sizeDelta = new Vector2(270 * hs, 220 * hs); UIKit.FitTex(hr, tex, 270 * hs, 220 * hs);   // KRIS 16:3x: no stretch
                    if (key == "heroes") label = ProfilePanel.HERO_NAMES[Mathf.Max(0, CharacterRunner.PlayerChoice) % ProfilePanel.HERO_NAMES.Length];
                    else if (key == "match_results" || key == "purchase") anchorTop = true;   // caption above the art, never across it
                }
            }
        }

        if (hero || locked)
        {
            var parts = label.Split('\n');
            var frame = Go("ava", r, typeof(Image)); frame.GetComponent<Image>().color = sel ? Yel : In2; frame.GetComponent<Image>().raycastTarget = false;
            var fr = Place(frame, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(150, 150));
            if (hero)
            {
                var ab = Go("bg", fr, typeof(Image)); ab.GetComponent<Image>().color = Hex(0x2b2236); ab.GetComponent<Image>().raycastTarget = false; Stretch((RectTransform)ab.transform, 4, 4, 4, 4);
                var av = Go("img", fr, typeof(RawImage)).GetComponent<RawImage>(); av.texture = Ava(heroIdx); av.raycastTarget = false; Stretch(av.rectTransform, 4, 4, 4, 4);
            }
            else { var li = Icon(fr, "lock", 56, Mut); li.rectTransform.anchoredPosition = Vector2.zero; }
            var nm = T(r, parts[0], 40, Txt, Heavy, TextAnchor.MiddleCenter); Place(nm.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 62), new Vector2(260, 50));
            string st = hero ? (sel ? L("SELECTED", "ВЫБРАН") : L("tap to pick", "нажми — выбрать")) : parts[parts.Length - 1].Trim();
            var stt = T(r, st, 24, sel ? Yel : Mut, Bold, TextAnchor.MiddleCenter); Place(stt.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(260, 32));
        }
        else if (label.Length > 0)
        {
            var anchor = it.align == "l" ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            if (it.kind == "img") anchor = anchorTop ? TextAnchor.UpperCenter : TextAnchor.LowerCenter;
            bool tall = it.kind == "panel" && it.h > 400;   // big panels (letter body, chat): text from the top, not under the attachments
            if (tall) anchor = TextAnchor.UpperCenter;
            var t = T(r, label, Mathf.RoundToInt(it.sz * 1.08f), fg, f, anchor);
            Stretch(t.rectTransform, it.align == "l" ? 26 : 14, it.kind == "img" ? 18 : 6, 14, tall ? 30 : 6);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMaxSize = t.fontSize; t.resizeTextMinSize = 16; t.lineSpacing = 1.05f;
        }
        if (it.kind == "bar" && img != null)
        {   // XP bar placeholder: a 62 % yellow fill
            var fill = Panel(r, "fill", Yel, 8); var fr2 = (RectTransform)fill.transform;
            fr2.anchorMin = Vector2.zero; fr2.anchorMax = new Vector2(0.62f, 1); fr2.offsetMin = new Vector2(6, 6); fr2.offsetMax = new Vector2(0, -6);
        }
        if (it.dot && img != null)
        {
            var b = Badge(r, out var bt); bt.text = "1"; ((RectTransform)b.transform).sizeDelta = new Vector2(32, 32); b.SetActive(true);
        }
        if (!interactive || img == null) return;

        string grp = it.kind == "tab" ? TabGroup(it, all) : null;
        if (grp != null) _stubTabs.Add(new KeyValuePair<string, Image>(grp, img));
        var me = img; string act = it.act;
        Click(img.GetComponent<Button>(), () => StubAct(act, grp, me, first, heroIdx));
    }

    void StubAct(string act, string grp, Image me, string first, int heroIdx)
    {
        if (act.StartsWith("go:")) { PushStub(act.Substring(3)); return; }
        if (act.StartsWith("mode")) { int m = act[4] - '0'; _stubStack.Clear(); CloseStub(); OpenModes(m); return; }
        switch (act)
        {
            case "heroes": CloseStub(true); UIManager.Instance?.ShowCharSelect(); return;
            case "friends": CloseStub(true); FriendsPanel.Show(); return;
            case "lock": Soon(first); return;
            case "back": CloseStub(); return;
            case "home": CloseStub(true); return;
            case "profile": CloseStub(true); ProfilePanel.Show(); return;
        }
        if (heroIdx >= 0)
        {   // pick a hero right here (same as onboarding), then redraw the cards
            CharacterRunner.PlayerChoice = heroIdx;
            var pl = GameObject.Find("Player");
            if (pl != null && pl.TryGetComponent<CharacterRunner>(out var cr)) cr.SetCharacter(heroIdx);
            OpenStubRaw(_stubKey); return;
        }
        if (grp != null)
        {
            foreach (var kv in _stubTabs)
            {
                if (kv.Key != grp) continue;
                bool on = kv.Value == me; kv.Value.color = on ? Yel : Pan;
                var tx = kv.Value.GetComponentInChildren<Text>(); if (tx != null) tx.color = on ? Ink : Txt;
            }
            return;
        }
        Soon(first);
    }

    static Texture2D _cross;
    static Texture2D Cross()
    {
        if (_cross != null) return _cross;
        const int W = 256, H = 144;
        _cross = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[W * H];
        float len = Mathf.Sqrt(W * W + H * H);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float d1 = Mathf.Abs(H * x - W * y) / len, d2 = Mathf.Abs(H * x + W * y - W * H) / len;
                float a = Mathf.Clamp01(1.2f - Mathf.Min(d1, d2));
                px[y * W + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        _cross.SetPixels32(px); _cross.Apply(false, true); return _cross;
    }

    /// fade-in of the stub, keeps its safe rect in step with the lobby's
    void StubAnim()
    {
        if (_stub == null || _stubSafe == null) return;
        _stubSafe.anchorMin = _safe.anchorMin; _stubSafe.anchorMax = _safe.anchorMax;
        QuestTick();
        if (!ShopTick() && _stubCoins != null) { var s = Num(CoinHud.Coins); if (_stubCoins.text != s) _stubCoins.text = s; }
    }
}
