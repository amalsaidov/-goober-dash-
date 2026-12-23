using System;
using UnityEngine;
using UnityEngine.UI;

/// U38 + U39 + U40 (+ the outfit part of U36): the SHOP stub becomes a real screen for what the game sells today —
/// outfit colours (Skins, coins, local PlayerPrefs). Left tabs: Featured (3 outfits rotating daily by the local date,
/// countdown to midnight, free daily gift) · Outfits (all 6) · Currency (→ gem stub). Every card shows the outfit live on
/// the player's own hero (front idle recoloured, never mirrored) and one state bar, the same on every tab:
/// BUY (coin + price) · WEAR · WORN ✓. Tapping a card you don't own opens the purchase sheet: price, balance after or
/// "N coins short" with a button to Missions, a big BUY; buying counts the header coins down and wears the outfit.
/// The daily gift (+30 coins once per local day) lights the shop badge in the lobby nav while it waits.
public partial class LobbyV2
{
    const int GIFT_COINS = 30;
    static string ToDay => DateTime.Now.ToString("yyyyMMdd");
    public static bool ShopGiftReady => PlayerPrefs.GetString("shop_gift_day", "") != ToDay;

    int _shopTab;
    RectTransform _shopBody, _shopContent, _sheet;
    Text _shopTimer, _giftTimer;
    int _shopCoinFrom = -1, _shopCoinTo; float _shopCoinT0;

    static string SkinName(int k)
    {
        string[] ru = { "ОРИГИНАЛ", "САКУРА", "ИНЕЙ", "ЗОЛОТО", "НЕОН", "ТЕНЬ" };
        return Ru ? ru[k % ru.Length] : Skins.NAMES[k % Skins.NAMES.Length];
    }
    static string HeroSet => CharacterRunner.SETS[Mathf.Max(0, CharacterRunner.PlayerChoice) % CharacterRunner.SETS.Length];

    /// the three outfits on show today: a date-seeded shuffle of the paid ones
    static int[] Featured()
    {
        int n = Skins.PRICES.Length - 1; var a = new int[n];
        for (int i = 0; i < n; i++) a[i] = i + 1;
        var rnd = new System.Random(int.Parse(ToDay));
        for (int i = n - 1; i > 0; i--) { int j = rnd.Next(i + 1); int t = a[i]; a[i] = a[j]; a[j] = t; }
        return new[] { a[0], a[1], a[2] };
    }
    static string UntilMidnight()
    {
        var left = DateTime.Today.AddDays(1) - DateTime.Now;
        return Ru ? (left.Hours + " ч " + left.Minutes.ToString("00") + " мин") : (left.Hours + " h " + left.Minutes.ToString("00") + " m");
    }

    // ── build ───────────────────────────────────────────────────────────────────────────────────
    void BuildShop(RectTransform body)
    {
        _shopBody = body; _sheet = null;
        string[] tabs = { L("Featured", "Рекомендуем"), L("Outfits", "Наряды"), L("Currency", "Валюта") };
        for (int i = 0; i < tabs.Length; i++)
        {
            int k = i; bool sel = i == _shopTab;
            var tb = Panel(body, "ShopTab" + i, sel ? Yel : Pan, 10, true);
            Place(tb.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -i * 132f), new Vector2(286, 118));
            var tt = T(tb.transform, tabs[i], 32, sel ? Ink : Txt, HeavyI, TextAnchor.MiddleCenter); Stretch(tt.rectTransform, 10, 0, 10, 0);
            Click(tb.GetComponent<Button>(), () =>
            {
                if (k == 2) { PushStub("topup"); return; }
                if (k == _shopTab) return;
                _shopTab = k; OpenStubRaw("shop");
            });
        }
        _shopContent = (RectTransform)Go("ShopContent", body).transform; Stretch(_shopContent, 318, 0, 0, 0);
        if (_shopTab == 1) BuildOutfits(_shopContent); else BuildFeatured(_shopContent);
    }

    /// child rectangle in fractions of the parent (y measured from the top), inset by pad
    static RectTransform Frac(GameObject g, float x0, float y0, float x1, float y1, float pad = 0f)
    {
        var r = (RectTransform)g.transform; r.anchorMin = new Vector2(x0, 1f - y1); r.anchorMax = new Vector2(x1, 1f - y0);
        r.offsetMin = new Vector2(pad, pad); r.offsetMax = new Vector2(-pad, -pad); return r;
    }

    void BuildFeatured(RectTransform c)
    {
        // header strip: title · refresh countdown
        var h = T(c, L("TODAY'S SHOWCASE", "ВИТРИНА ДНЯ"), 34, Txt, Heavy); var hr = h.rectTransform;
        hr.anchorMin = new Vector2(0, 1); hr.anchorMax = new Vector2(1, 1); hr.pivot = new Vector2(0.5f, 1); hr.offsetMin = new Vector2(6, -52); hr.offsetMax = new Vector2(0, 0);
        var clk = Icon(c, "clock", 28, Mut); Place(clk.gameObject, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-340, -27), new Vector2(28, 28));
        _shopTimer = T(c, "", 26, Mut, Semi, TextAnchor.MiddleLeft); Place(_shopTimer.gameObject, new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(-300, -27), new Vector2(300, 36));
        _shopTimer.resizeTextForBestFit = true; _shopTimer.resizeTextMinSize = 16; _shopTimer.resizeTextMaxSize = 26;
        _shopTimer.horizontalOverflow = HorizontalWrapMode.Wrap;

        var row = (RectTransform)Go("Row", c).transform; Stretch(row, 0, 0, 0, 62); row.anchorMin = new Vector2(0, 0.33f);
        var f = Featured();
        for (int i = 0; i < 3; i++) { var card = ItemCard(row, f[i]); Frac(card.gameObject, i / 3f, 0, (i + 1) / 3f, 1, 8); }

        // free gift of the day
        bool ready = ShopGiftReady;
        var gift = Panel(c, "Gift", ready ? Hex(0x2a2213, 0.98f) : Pan, 12, ready);
        var gr = (RectTransform)gift.transform; gr.anchorMin = Vector2.zero; gr.anchorMax = new Vector2(1, 0.33f); gr.offsetMin = new Vector2(8, 0); gr.offsetMax = new Vector2(-8, -16);
        if (ready)
        {
            var rim = Panel(gift.transform, "rim", Yel, 12); Stretch(rim.rectTransform); rim.transform.SetAsFirstSibling();
            var inner = Panel(gift.transform, "in", Hex(0x2a2213, 1f), 12); Stretch(inner.rectTransform, 4, 4, 4, 4); inner.transform.SetSiblingIndex(1);
            gift.color = new Color(0, 0, 0, 0); gift.raycastTarget = true;
            Click(gift.GetComponent<Button>(), ClaimGift);
        }
        var bag = Panel(gift.transform, "BagTile", ready ? Hex(0x3a2f14) : In2, 10); var br = (RectTransform)bag.transform;
        br.anchorMin = new Vector2(0, 0); br.anchorMax = new Vector2(0, 1); br.pivot = new Vector2(0, 0.5f); br.offsetMin = new Vector2(18, 18); br.offsetMax = new Vector2(18 + 150, -18);
        var bi = Icon(bag.transform, "bag", 84, ready ? Yel : Mut); bi.rectTransform.anchoredPosition = new Vector2(-8, 6);
        var ci = Icon(bag.transform, "UI/ic_coin", 52, ready ? Color.white : new Color(1, 1, 1, 0.45f)); ci.rectTransform.anchoredPosition = new Vector2(34, -30);
        var gt = T(gift.transform, L("FREE GIFT OF THE DAY", "ПОДАРОК ДНЯ"), 40, Txt, Heavy); Place(gt.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(196, 4), new Vector2(700, 52));
        var gs = T(gift.transform, ready ? L("+" + GIFT_COINS + " coins · once a day", "+" + GIFT_COINS + " монет · раз в день") : L("Claimed today — come back tomorrow", "Получен — приходи завтра"), 28, ready ? Yel : Mut, Semi);
        Place(gs.gameObject, new Vector2(0, 0.5f), new Vector2(0, 1), new Vector2(198, -4), new Vector2(700, 40));
        var gb = Panel(gift.transform, "GiftBtn", ready ? Yel : In2, 12, ready); Place(gb.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(300, 96));
        if (ready) { Click(gb.GetComponent<Button>(), ClaimGift); var t = T(gb.transform, L("CLAIM", "ЗАБРАТЬ"), 40, Ink, Heavy, TextAnchor.MiddleCenter); Stretch(t.rectTransform); }
        else
        {
            var cl2 = Icon(gb.transform, "clock", 30, Mut); Place(cl2.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(30, 30));
            _giftTimer = T(gb.transform, "", 28, Mut, Bold, TextAnchor.MiddleLeft); Stretch(_giftTimer.rectTransform, 68, 0, 10, 0);
        }
        ShopTimers();
    }

    void BuildOutfits(RectTransform c)
    {
        int n = Skins.PRICES.Length;
        for (int k = 0; k < n; k++)
        {
            int col = k % 3, rw = k / 3;
            var card = ItemCard(c, k); Frac(card.gameObject, col / 3f, rw / 2f, (col + 1) / 3f, (rw + 1) / 2f, 8);
        }
    }

    /// one outfit card: the player's hero wearing it, name, kind, state bar (BUY price / WEAR / WORN ✓)
    Image ItemCard(Transform p, int k)
    {
        bool own = Skins.Owned(k), worn = own && Skins.Selected == k;
        var card = Panel(p, "Item" + k, Pan, 12, true);
        if (worn) { var rim = Panel(card.transform, "rim", Yel, 12); Stretch(rim.rectTransform); var inn = Panel(card.transform, "in", Pan, 12); Stretch(inn.rectTransform, 4, 4, 4, 4); card.color = new Color(0, 0, 0, 0); }
        // art: hero front idle in this outfit, standing on a soft floor, never mirrored
        var art = Panel(card.transform, "Art", Hex(0x1d2333), 10); var ar = art.rectTransform; Stretch(ar, 12, 156, 12, 12);
        var sw = Go("swatch", art.transform, typeof(Image)).GetComponent<Image>(); sw.color = new Color(Skins.SWATCH[k].r, Skins.SWATCH[k].g, Skins.SWATCH[k].b, 0.9f); sw.raycastTarget = false;
        var swr = sw.rectTransform; swr.anchorMin = new Vector2(0, 0); swr.anchorMax = new Vector2(1, 0); swr.pivot = new Vector2(0.5f, 0); swr.offsetMin = new Vector2(10, 8); swr.offsetMax = new Vector2(-10, 14);
        var fit = Go("fit", art.transform, typeof(AspectRatioFitter)); var fr = (RectTransform)fit.transform; Stretch(fr, 6, 14, 6, 6);
        var arf = fit.GetComponent<AspectRatioFitter>(); arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent; arf.aspectRatio = 270f / 220f;
        var hero = Go("hero", fit.transform, typeof(RawImage)).GetComponent<RawImage>(); hero.raycastTarget = false; Stretch(hero.rectTransform);
        hero.texture = Skins.Load(HeroSet + "_idle", k);
        // name + kind
        var nm = T(card.transform, SkinName(k), 34, Txt, Heavy); Place(nm.gameObject, new Vector2(0, 0), new Vector2(0, 0), new Vector2(22, 100), new Vector2(300, 46));
        var kd = T(card.transform, L("Outfit · all heroes", "Наряд · все герои"), 22, Mut, Semi, TextAnchor.MiddleRight);
        var kr = kd.rectTransform; kr.anchorMin = new Vector2(0, 0); kr.anchorMax = new Vector2(1, 0); kr.pivot = new Vector2(1, 0); kr.offsetMin = new Vector2(150, 104); kr.offsetMax = new Vector2(-22, 140);
        kd.horizontalOverflow = HorizontalWrapMode.Wrap; kd.resizeTextForBestFit = true; kd.resizeTextMinSize = 14; kd.resizeTextMaxSize = 22;
        StateBar(card.transform, k, own, worn);
        Click(card.GetComponent<Button>(), () => TapItem(k));
        return card;
    }

    /// U39: the same three states everywhere — text + icon
    void StateBar(Transform card, int k, bool own, bool worn)
    {
        Image bar;
        if (worn)
        {
            bar = Panel(card, "State", Hex(0x0b0e15, 0.9f), 10);
            var ck = Go("ck", bar.transform, typeof(RawImage)).GetComponent<RawImage>(); ck.texture = Check(); ck.color = Yel; ck.raycastTarget = false;
            var t = T(bar.transform, L("WORN", "НАДЕТО"), 32, Yel, HeavyI, TextAnchor.MiddleCenter); Stretch(t.rectTransform, 0, 0, 40, 0);
            float w = t.preferredWidth; Place(ck.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(w / 2f + 4f, 0), new Vector2(34, 34));
        }
        else if (own)
        {
            bar = Panel(card, "State", In2, 10);
            var ic = Icon(bar.transform, "user", 32, Txt);
            var t = T(bar.transform, L("WEAR", "НАДЕТЬ"), 32, Txt, HeavyI, TextAnchor.MiddleCenter); Stretch(t.rectTransform, 40, 0, 0, 0);
            float w = t.preferredWidth; Place(ic.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-w / 2f - 4f, 0), new Vector2(32, 32));
        }
        else
        {
            bool afford = CoinHud.Coins >= Skins.PRICES[k];
            bar = Panel(card, "State", Yel, 10);
            var t = T(bar.transform, L("BUY", "КУПИТЬ"), 32, Ink, HeavyI); Stretch(t.rectTransform, 20, 0, 0, 0);
            var pr = T(bar.transform, Num(Skins.PRICES[k]), 34, afford ? Ink : Hex(0x9a1f1f), Heavy, TextAnchor.MiddleRight); Stretch(pr.rectTransform, 0, 0, 20, 0);
            var ci = Icon(bar.transform, "UI/ic_coin", 36, Color.white);
            Place(ci.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-28 - pr.preferredWidth, 0), new Vector2(36, 36));
        }
        var r = bar.rectTransform; r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(1, 0); r.pivot = new Vector2(0.5f, 0); r.offsetMin = new Vector2(12, 12); r.offsetMax = new Vector2(-12, 88);
    }

    void TapItem(int k)
    {
        LobbyHud.MarkShopSeen();
        if (Skins.Owned(k))
        {
            if (Skins.Selected != k) { Skins.Selected = k; Toast(SkinName(k) + " · " + L("worn", "надето")); }
            OpenStubRaw("shop"); return;
        }
        OpenSheet(k);
    }

    // ── U38 purchase sheet ──────────────────────────────────────────────────────────────────────
    void OpenSheet(int k)
    {
        CloseSheet();
        int price = Skins.PRICES[k], coins = CoinHud.Coins; bool afford = coins >= price;
        _sheet = (RectTransform)Go("ShopSheet", _stubSafe).transform; Stretch(_sheet);
        var dim = Go("dim", _sheet, typeof(Image), typeof(Button)).GetComponent<Image>(); dim.color = new Color(0.02f, 0.03f, 0.06f, 0.78f);
        Stretch(dim.rectTransform, -400, -400, -400, -400);
        var db = dim.GetComponent<Button>(); db.transition = Selectable.Transition.None; db.onClick.AddListener(CloseSheet);
        float W = Mathf.Min(1240f, _stubSafe.rect.width - 80f);
        var win = Panel(_sheet, "Win", Hex(0x151a26, 0.99f), 18); var wr = Place(win.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(W, 780));
        win.raycastTarget = true;
        var cg = Cg(win.gameObject); Fx(cg, wr, 0f, 1f, Vector2.zero, Vector2.zero, FxIn, null, 0.94f, 1f);

        // left: try-on
        float aw = Mathf.Min(500f, W * 0.42f);
        var art = Panel(win.transform, "Art", Hex(0x1d2333), 14); var ar = art.rectTransform;
        ar.anchorMin = new Vector2(0, 0); ar.anchorMax = new Vector2(0, 1); ar.pivot = new Vector2(0, 0.5f); ar.offsetMin = new Vector2(36, 36); ar.offsetMax = new Vector2(36 + aw, -36);
        var sw = Go("swatch", art.transform, typeof(Image)).GetComponent<Image>(); sw.color = Skins.SWATCH[k]; sw.raycastTarget = false;
        var swr = sw.rectTransform; swr.anchorMin = new Vector2(0, 0); swr.anchorMax = new Vector2(1, 0); swr.pivot = new Vector2(0.5f, 0); swr.offsetMin = new Vector2(16, 14); swr.offsetMax = new Vector2(-16, 22);
        var fit = Go("fit", art.transform, typeof(AspectRatioFitter)); Stretch((RectTransform)fit.transform, 10, 22, 10, 60);
        var arf = fit.GetComponent<AspectRatioFitter>(); arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent; arf.aspectRatio = 270f / 220f;
        var hero = Go("hero", fit.transform, typeof(RawImage)).GetComponent<RawImage>(); hero.raycastTarget = false; Stretch(hero.rectTransform);
        hero.texture = Skins.Load(HeroSet + "_idle", k);
        var tryT = T(art.transform, L("TRY-ON · ", "ПРИМЕРКА · ") + ProfilePanel.HERO_NAMES[Mathf.Max(0, CharacterRunner.PlayerChoice) % ProfilePanel.HERO_NAMES.Length].ToUpperInvariant(), 22, Mut, Bold, TextAnchor.MiddleCenter);
        var tr = tryT.rectTransform; tr.anchorMin = new Vector2(0, 1); tr.anchorMax = new Vector2(1, 1); tr.pivot = new Vector2(0.5f, 1); tr.offsetMin = new Vector2(0, -50); tr.offsetMax = new Vector2(0, -14);

        // right: name · kind · price · balance after / short · BUY · cancel
        float x0 = 36 + aw + 44, rwid = W - x0 - 40;
        Text Line(string s, int size, Color c, Font f, float y, float h)
        {
            var t = T(win.transform, s, size, c, f); Place(t.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x0, -y), new Vector2(rwid, h));
            t.resizeTextForBestFit = true; t.resizeTextMaxSize = size; t.resizeTextMinSize = Mathf.Max(14, size / 2); t.horizontalOverflow = HorizontalWrapMode.Wrap; return t;
        }
        Line(L("Outfit «", "Наряд «") + SkinName(k) + "»", 54, Txt, Heavy, 44, 70);
        Line(L("Recolours your clothes · works on every hero", "Перекрашивает одежду · на всех героях"), 26, Mut, Semi, 118, 40);
        var row = Panel(win.transform, "Price", Pan, 10); Place(row.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x0, -190), new Vector2(rwid, 96));
        var pl = T(row.transform, L("Price", "Цена"), 32, Mut, Bold); Stretch(pl.rectTransform, 26, 0, 0, 0);
        var pv = T(row.transform, Num(price), 46, Txt, Heavy, TextAnchor.MiddleRight); Stretch(pv.rectTransform, 0, 0, 26, 0);
        var pci = Icon(row.transform, "UI/ic_coin", 46, Color.white); Place(pci.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-38 - pv.preferredWidth, 0), new Vector2(46, 46));
        if (afford)
            Line(L("Balance after: ", "Баланс после: ") + Num(coins - price) + L(" coins", " монет"), 30, Txt, Semi, 310, 46);
        else
        {
            int s = price - coins;
            Line(L(s + " coins short", "Не хватает " + s + " " + Plural(s, "монеты", "монет", "монет")), 32, Hex(0xff6b6b), Bold, 304, 48);
            var mb = Panel(win.transform, "ToQuests", Btn, 12, true); Place(mb.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x0, -370), new Vector2(rwid, 96));
            var ml = T(mb.transform, L("EARN IN MISSIONS  ›", "ЗАРАБОТАТЬ В ЗАДАНИЯХ  ›"), 32, Txt, HeavyI, TextAnchor.MiddleCenter); Stretch(ml.rectTransform, 12, 0, 12, 0);
            ml.resizeTextForBestFit = true; ml.resizeTextMaxSize = 32; ml.resizeTextMinSize = 18; ml.horizontalOverflow = HorizontalWrapMode.Wrap;
            Click(mb.GetComponent<Button>(), () => { CloseSheet(); PushStub("quests"); });
        }
        var buy = Panel(win.transform, "Buy", afford ? Yel : In2, 18, afford); Place(buy.gameObject, new Vector2(0, 0), new Vector2(0, 0), new Vector2(x0, 150), new Vector2(rwid, 136));
        var bt = T(buy.transform, L("BUY", "КУПИТЬ"), 56, afford ? Ink : Mut, Heavy, TextAnchor.MiddleCenter); Stretch(bt.rectTransform);
        if (afford) Click(buy.GetComponent<Button>(), () => Purchase(k));
        var cn = Panel(win.transform, "Cancel", Btn, 12, true); Place(cn.gameObject, new Vector2(0, 0), new Vector2(0, 0), new Vector2(x0, 36), new Vector2(rwid, 92));
        var ct = T(cn.transform, L("Cancel", "Отмена"), 32, Txt, Bold, TextAnchor.MiddleCenter); Stretch(ct.rectTransform);
        Click(cn.GetComponent<Button>(), CloseSheet);
        _toast.SetAsLastSibling();
    }

    void CloseSheet()
    {
        if (_sheet == null) return;
        Destroy(_sheet.gameObject); _sheet = null;
    }
    bool SheetBack() { if (_sheet == null) return false; Sfx.Play("click", 0.7f); CloseSheet(); return true; }

    void Purchase(int k)
    {
        int before = CoinHud.Coins;
        if (!Skins.Buy(k)) { Toast(L("Not enough coins", "Не хватает монет")); return; }
        Skins.Selected = k;
        Sfx.Play("coin"); Sfx.Play("checkpoint", 0.7f);
        CloseSheet();
        OpenStubRaw("shop");
        ShopCoinAnim(before, CoinHud.Coins);
        Toast(SkinName(k) + " · " + L("WORN ✓", "НАДЕТО ✓"));
    }

    // ── U40 daily gift ──────────────────────────────────────────────────────────────────────────
    void ClaimGift()
    {
        if (!ShopGiftReady) return;
        int before = CoinHud.Coins;
        PlayerPrefs.SetString("shop_gift_day", ToDay);
        CoinHud.Add(GIFT_COINS); CoinHud.Flush(); CoinHud.ResetRace(); PlayerPrefs.Save();
        Sfx.Play("coin"); Sfx.Play("checkpoint", 0.6f);
        OpenStubRaw("shop");
        ShopCoinAnim(before, CoinHud.Coins);
        Toast("+" + GIFT_COINS + " " + L("coins", "монет"));
    }

    // ── header coins count + live timers ────────────────────────────────────────────────────────
    void ShopCoinAnim(int from, int to) { _shopCoinFrom = from; _shopCoinTo = to; _shopCoinT0 = Time.unscaledTime; if (_stubCoins != null) _stubCoins.text = Num(from); }

    float _shopPoll;
    /// called from StubAnim; true while it drives the header coin label itself
    bool ShopTick()
    {
        if ((_stubKey == "shop" || _stubKey == "quests") && (_shopPoll -= Time.unscaledDeltaTime) <= 0f) { _shopPoll = 1f; ShopTimers(); QuestTimers(); }
        if (_shopCoinFrom < 0 || _stubCoins == null) return false;
        float a = Mathf.Clamp01((Time.unscaledTime - _shopCoinT0) / 0.6f);
        if (Opts.ReduceMotion) a = 1f;
        float e = 1f - (1f - a) * (1f - a);
        _stubCoins.text = Num(Mathf.RoundToInt(Mathf.Lerp(_shopCoinFrom, _shopCoinTo, e)));
        if (a >= 1f) _shopCoinFrom = -1;
        return true;
    }
    void ShopTimers()
    {
        if (_shopTimer != null) _shopTimer.text = L("Refreshes in ", "Обновится через ") + UntilMidnight();
        if (_giftTimer != null) _giftTimer.text = UntilMidnight();
    }

    static Texture2D _check;
    /// a thick anti-aliased tick (no glyph needed)
    static Texture2D Check()
    {
        if (_check != null) return _check;
        const int N = 64; _check = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Vector2 a = new Vector2(10, 33), b = new Vector2(26, 17), c = new Vector2(54, 47);
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Mathf.Min(Seg(p, a, b), Seg(p, b, c));
                px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(5.5f - d) * 255));
            }
        _check.SetPixels32(px); _check.Apply(false, true); return _check;
    }
    static float Seg(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude); return Vector2.Distance(p, a + ab * t);
    }
}
