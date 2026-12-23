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
        }
        return k.ToUpperInvariant();
    }

    // ── open / close ────────────────────────────────────────────────────────────────────────────
    public void OpenStub(string key)
    {
        if (!_built) return;
        LoadStubs();
        if (!_stubData.ContainsKey(key)) { Soon(StubTitle(key)); return; }
        if (key == "mail" && PlayerPrefs.GetInt("mail_welcome_read", 0) == 0) { PlayerPrefs.SetInt("mail_welcome_read", 1); PlayerPrefs.Save(); }
        if (key == "pass") { PlayerPrefs.SetInt("pass_seen_lv", CoinHud.Level); PlayerPrefs.Save(); }
        if (_stub != null) Destroy(_stub.gameObject);
        _stub = null; _stubKey = key;
        BuildStub(key);
        Refresh();
    }
    /// home = also leave the mode select (⌂); plain Back returns to whatever was under the stub.
    public void CloseStub(bool home = false)
    {
        if (_stub != null) Destroy(_stub.gameObject);
        _stub = null; _stubKey = null;
        if (home) CloseModes();
        _lastW = -1f; Refresh();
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
        var cap = T(_stubSafe, L("PREVIEW · COMING SOON", "МАКЕТ · СКОРО"), 22, Yel, Bold); Place(cap.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(160, -62), new Vector2(500, 28));
        var ttl = T(_stubSafe, StubTitle(key), 64, Txt, Heavy); Place(ttl.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(156, -110), new Vector2(900, 76));

        var home = Panel(_stubSafe, "Home", Btn, 12, true); Place(home.gameObject, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-48, -96), new Vector2(88, 88));
        Click(home.GetComponent<Button>(), () => CloseStub(true));
        Icon(home.transform, "home", 44, Txt);
        float x = -48 - 88 - 16;
        var gem = StubChip("Gems", "gem", Gem, out _stubGems, () => Soon(L("Gem shop", "Магазин самоцветов")));
        var coin = StubChip("Coins", "UI/ic_coin", Color.white, out _stubCoins, () => { if (_stubKey != "shop") OpenStub("shop"); });
        _stubGems.text = Num(PlayerPrefs.GetInt("gems", 0)); _stubCoins.text = Num(CoinHud.Coins);
        float gw = 82 + _stubGems.preferredWidth + 16 + 56 + 10, cw = 82 + _stubCoins.preferredWidth + 16 + 56 + 10;
        gem.sizeDelta = new Vector2(gw, 88); gem.anchoredPosition = new Vector2(x, -96); x -= gw + 16;
        coin.sizeDelta = new Vector2(cw, 88); coin.anchoredPosition = new Vector2(x, -96);

        // body: the wireframe's boxes, wf space x 20..1900, y 130..1070 → the area under the header
        var body = (RectTransform)Go("Body", _stubSafe).transform; Stretch(body, 48, 40, 48, 168);
        _stubTabs.Clear();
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
            if (key == "heroes")
            {   // live preview of the player's hero, front idle art, never mirrored
                var set = CharacterRunner.SETS[Mathf.Max(0, CharacterRunner.PlayerChoice) % CharacterRunner.SETS.Length];
                var tex = Resources.Load<Texture2D>("Characters/" + set + "_idle");
                if (tex != null)
                {
                    xr.color = new Color(1, 1, 1, 0.04f);
                    var hi = Go("hero", r, typeof(RawImage)).GetComponent<RawImage>(); hi.texture = tex; hi.raycastTarget = false;
                    var hr = hi.rectTransform; hr.anchorMin = new Vector2(0.5f, 0); hr.anchorMax = new Vector2(0.5f, 0); hr.pivot = new Vector2(0.5f, 0);
                    hr.anchoredPosition = new Vector2(0, 70); hr.sizeDelta = new Vector2(270 * 1.45f, 220 * 1.45f);
                    label = ProfilePanel.HERO_NAMES[Mathf.Max(0, CharacterRunner.PlayerChoice) % ProfilePanel.HERO_NAMES.Length];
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
            if (it.kind == "img") anchor = TextAnchor.LowerCenter;
            bool tall = it.kind == "panel" && it.h > 400;   // big panels (letter body, chat): text from the top, not under the attachments
            if (tall) anchor = TextAnchor.UpperCenter;
            var t = T(r, label, Mathf.RoundToInt(it.sz * 1.08f), fg, f, anchor);
            Stretch(t.rectTransform, it.align == "l" ? 26 : 14, it.kind == "img" ? 18 : 6, 14, tall ? 30 : 6);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMaxSize = t.fontSize; t.resizeTextMinSize = 16; t.lineSpacing = 1.05f;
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
        if (act.StartsWith("go:")) { OpenStub(act.Substring(3)); return; }
        if (act.StartsWith("mode")) { int m = act[4] - '0'; CloseStub(); OpenModes(m); return; }
        switch (act)
        {
            case "heroes": CloseStub(true); UIManager.Instance?.ShowCharSelect(); return;
            case "friends": CloseStub(true); FriendsPanel.Show(); return;
            case "lock": Soon(first); return;
        }
        if (heroIdx >= 0)
        {   // pick a hero right here (same as onboarding), then redraw the cards
            CharacterRunner.PlayerChoice = heroIdx;
            var pl = GameObject.Find("Player");
            if (pl != null && pl.TryGetComponent<CharacterRunner>(out var cr)) cr.SetCharacter(heroIdx);
            OpenStub(_stubKey); return;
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
        if (_stub == null) return;
        _stubSafe.anchorMin = _safe.anchorMin; _stubSafe.anchorMax = _safe.anchorMax;
        _stubCg.alpha = Mathf.Clamp01((Time.unscaledTime - _stubT0) / 0.16f);
        if (_stubCoins != null) { var s = Num(CoinHud.Coins); if (_stubCoins.text != s) _stubCoins.text = s; }
    }
}
