using System;
using UnityEngine;
using UnityEngine.UI;

/// U36 + U37 (+ U38 / U39 / U40): tabs Featured · Outfits · Dash trails · Ghost halos · Frames · Currency; the daily
/// showcase picks 3 items from 3 different categories; every card is a live try-on (Cosmetics.cs previews).
/// Original header: U38 + U39 + U40 (+ the outfit part of U36): the SHOP stub becomes a real screen for what the game sells today —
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

    // ── U36 item codes: cat * 100 + index (0 outfit · 1 dash trail · 2 ghost halo · 3 frame) ──────────
    static int Cat(int c) => c / 100;
    static int Idx(int c) => c % 100;
    static int FrameIdx(string id) { for (int i = 0; i < Customize.FRAMES.Length; i++) if (Customize.FRAMES[i].id == id) return i; return 0; }
    static Customize.Item Fr(int c) => Customize.FRAMES[Idx(c) % Customize.FRAMES.Length];
    static bool ItOwned(int c)
    {
        switch (Cat(c)) { case 0: return Skins.Owned(Idx(c)); case 3: return Customize.IsOpen(Fr(c)) || (Cosmetics.FramePrice(Fr(c).id) >= 0 && Cosmetics.FrameOwned(Fr(c).id)); default: return Cosmetics.Owned(Cat(c), Idx(c)); }
    }
    static bool ItWorn(int c)
    {
        switch (Cat(c)) { case 0: return Skins.Selected == Idx(c); case 3: return Customize.FrameId == Fr(c).id; default: return Cosmetics.Selected(Cat(c)) == Idx(c); }
    }
    /// coin price, or -1 when the item is earned, not sold (level / achievement frames)
    static int ItPrice(int c)
    {
        switch (Cat(c)) { case 0: return Skins.PRICES[Idx(c)]; case 3: return Cosmetics.FramePrice(Fr(c).id); default: return Cosmetics.Of(Cat(c))[Idx(c)].price; }
    }
    static string ItName(int c)
    {
        switch (Cat(c)) { case 0: return SkinName(Idx(c)); case 3: return Customize.Name(Fr(c)).ToUpperInvariant(); default: return Cosmetics.Name(Cosmetics.Of(Cat(c))[Idx(c)]).ToUpperInvariant(); }
    }
    static string ItKind(int c)
    {
        switch (Cat(c)) { case 0: return L("Outfit · all heroes", "Наряд · все герои"); case 1: return L("Dash trail", "След рывка"); case 2: return L("Ghost halo", "Нимб призрака"); default: return L("Profile frame", "Рамка профиля"); }
    }
    static string ItKindShort(int c)
    {
        switch (Cat(c)) { case 0: return L("Outfit", "Наряд"); case 1: return L("Trail", "След"); case 2: return L("Halo", "Нимб"); default: return L("Frame", "Рамка"); }
    }
    static string ItDesc(int c)
    {
        switch (Cat(c))
        {
            case 0: return L("Recolours your clothes · works on every hero", "Перекрашивает одежду · на всех героях");
            case 3: return L("Around your portrait in the lobby, the feed and on the podium", "Вокруг портрета в лобби, в ленте и на пьедестале");
            case 1: return Cosmetics.Desc(Cosmetics.TRAILS[Idx(c)]) + L(" · behind your dash", " · за твоим рывком");
            default: return Cosmetics.Desc(Cosmetics.HALOS[Idx(c)]) + L(" · after a finish or knock-out", " · после финиша или вылета");
        }
    }
    static Color ItSwatch(int c)
    {
        switch (Cat(c)) { case 0: return Skins.SWATCH[Idx(c)]; case 3: return Yel; default: return Cosmetics.Of(Cat(c))[Idx(c)].a; }
    }
    static void ItWear(int c)
    {
        switch (Cat(c)) { case 0: Skins.Selected = Idx(c); break; case 3: Customize.FrameId = Fr(c).id; Instance?.RefreshProfile(); break; default: Cosmetics.Select(Cat(c), Idx(c)); break; }
    }
    static bool ItBuy(int c)
    {
        switch (Cat(c)) { case 0: return Skins.Buy(Idx(c)); case 3: return Cosmetics.BuyFrame(Fr(c).id); default: return Cosmetics.Buy(Cat(c), Idx(c)); }
    }

    /// the three items on show today: one date-seeded pick from three different categories (outfits, trails, halos, shop frames)
    static int[] Featured()
    {
        var rnd = new System.Random(int.Parse(ToDay));
        var pools = new System.Collections.Generic.List<int[]>();
        { var o = new int[Skins.PRICES.Length - 1]; for (int i = 0; i < o.Length; i++) o[i] = i + 1; pools.Add(o); }
        { var o = new int[Cosmetics.TRAILS.Length - 1]; for (int i = 0; i < o.Length; i++) o[i] = 100 + i + 1; pools.Add(o); }
        { var o = new int[Cosmetics.HALOS.Length - 1]; for (int i = 0; i < o.Length; i++) o[i] = 200 + i + 1; pools.Add(o); }
        { var o = new int[Cosmetics.SHOP_FRAMES.Length]; for (int i = 0; i < o.Length; i++) o[i] = 300 + FrameIdx(Cosmetics.SHOP_FRAMES[i]); pools.Add(o); }
        for (int i = pools.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); var t = pools[i]; pools[i] = pools[j]; pools[j] = t; }
        return new[] { pools[0][rnd.Next(pools[0].Length)], pools[1][rnd.Next(pools[1].Length)], pools[2][rnd.Next(pools[2].Length)] };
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
        string[] tabs = { L("Featured", "Рекомендуем"), L("Outfits", "Наряды"), L("Dash trails", "Следы рывка"), L("Ghost halos", "Нимбы призрака"), L("Frames", "Рамки"), L("Currency", "Валюта") };
        if (!GemsLive) Array.Resize(ref tabs, 5);   // task 50: no gems yet → no currency tab
        for (int i = 0; i < tabs.Length; i++)
        {
            int k = i; bool sel = i == _shopTab;
            var tb = Panel(body, "ShopTab" + i, sel ? Yel : Pan, 10, true);
            Place(tb.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -i * 128f), new Vector2(286, 112));
            var tt = T(tb.transform, tabs[i], 30, sel ? Ink : Txt, HeavyI, TextAnchor.MiddleCenter); Stretch(tt.rectTransform, 12, 0, 12, 0);
            tt.horizontalOverflow = HorizontalWrapMode.Wrap; tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 18; tt.resizeTextMaxSize = 30;
            Click(tb.GetComponent<Button>(), () =>
            {
                if (k == 5) { PushStub("topup"); return; }
                if (k == _shopTab) return;
                _shopTab = k; OpenStubRaw("shop");
            });
        }
        _shopContent = (RectTransform)Go("ShopContent", body).transform; Stretch(_shopContent, 318, 0, 0, 0);
        switch (_shopTab)
        {
            case 1: Grid(_shopContent, Codes(0, Skins.PRICES.Length), 3); break;
            case 2: Grid(_shopContent, Codes(100, Cosmetics.TRAILS.Length), 3); break;
            case 3: Grid(_shopContent, Codes(200, Cosmetics.HALOS.Length), 3); break;
            case 4: Grid(_shopContent, Codes(300, Customize.FRAMES.Length), 5); break;
            default: BuildFeatured(_shopContent); break;
        }
    }
    static int[] Codes(int b, int n) { var a = new int[n]; for (int i = 0; i < n; i++) a[i] = b + i; return a; }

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

    void Grid(RectTransform c, int[] codes, int cols)
    {
        int rows = Mathf.Max(1, (codes.Length + cols - 1) / cols);
        for (int i = 0; i < codes.Length; i++)
        {
            int col = i % cols, rw = i / cols;
            var card = ItemCard(c, codes[i], cols > 3); Frac(card.gameObject, col / (float)cols, rw / (float)rows, (col + 1) / (float)cols, (rw + 1) / (float)rows, 8);
        }
    }

    /// U37: live preview of an item — outfit on the hero's front idle, a looping dash with the trail, the pale ghost with
    /// its halo, or your portrait in the frame. Never mirrored.
    void ItemArt(RectTransform area, int c)
    {
        int cat = Cat(c);
        if (cat == 3)
        {
            var fit = Go("fit", area, typeof(AspectRatioFitter)); Stretch((RectTransform)fit.transform, 6, 6, 6, 6);
            var arf = fit.GetComponent<AspectRatioFitter>(); arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent; arf.aspectRatio = 1f;
            var av = Customize.Avatar(fit.transform, 100f, Customize.Portrait, Fr(c).id, "FrameAva");
            av.anchorMin = new Vector2(0.16f, 0.16f); av.anchorMax = new Vector2(0.84f, 0.84f); av.offsetMin = av.offsetMax = Vector2.zero;
            if (!ItOwned(c) && ItPrice(c) < 0) foreach (var g in av.GetComponentsInChildren<Graphic>()) g.color = new Color(g.color.r * 0.4f, g.color.g * 0.4f, g.color.b * 0.4f, g.color.a);
            return;
        }
        var sw = Go("swatch", area, typeof(Image)).GetComponent<Image>(); var scol = ItSwatch(c); sw.color = new Color(scol.r, scol.g, scol.b, 0.9f); sw.raycastTarget = false;
        var swr = sw.rectTransform; swr.anchorMin = new Vector2(0, 0); swr.anchorMax = new Vector2(1, 0); swr.pivot = new Vector2(0.5f, 0); swr.offsetMin = new Vector2(10, 8); swr.offsetMax = new Vector2(-10, 14);
        var stage = (RectTransform)Go("stage", area).transform; Stretch(stage, 6, 14, 6, 6);
        if (cat == 1)
        {
            var tex = Skins.Load(HeroSet + "_dash", Skins.Selected); if (tex == null) tex = Skins.Load(HeroSet + "_idle", Skins.Selected);
            TrailPreview.Make(stage, Cosmetics.TRAILS[Idx(c)], tex); return;
        }
        if (cat == 2)
        {
            float hx = GhostFx.HEAD_X.TryGetValue(HeroSet, out var v) ? v : 0.5f;
            HaloPreview.Make(stage, Cosmetics.HALOS[Idx(c)], Skins.Load(HeroSet + "_idle", Skins.Selected), hx); return;
        }
        var t2 = Skins.Load(HeroSet + "_idle", Idx(c));
        var fit2 = Go("fit", stage, typeof(AspectRatioFitter)); var fr2 = (RectTransform)fit2.transform; Stretch(fr2, 0, 0, 0, 0);
        var arf2 = fit2.GetComponent<AspectRatioFitter>(); arf2.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        arf2.aspectRatio = t2 != null ? t2.width / (float)t2.height : 270f / 220f;
        var hero = Go("hero", fit2.transform, typeof(RawImage)).GetComponent<RawImage>(); hero.raycastTarget = false; Stretch(hero.rectTransform);
        hero.texture = t2;
    }

    /// one item card: live preview, kind, name, state bar (BUY price / WEAR / WORN ✓ / 🔒 how to earn)
    Image ItemCard(Transform p, int c, bool narrow = false)
    {
        bool own = ItOwned(c), worn = own && ItWorn(c);
        var card = Panel(p, "Item" + c, Pan, 12, true);
        if (worn) { var rim = Panel(card.transform, "rim", Yel, 12); Stretch(rim.rectTransform); var inn = Panel(card.transform, "in", Pan, 12); Stretch(inn.rectTransform, 4, 4, 4, 4); card.color = new Color(0, 0, 0, 0); }
        var art = Panel(card.transform, "Art", Hex(0x1d2333), 10); var ar = art.rectTransform; Stretch(ar, 12, narrow ? 150 : 156, 12, 12);
        var stage = (RectTransform)Go("ArtStage", art.transform).transform; Stretch(stage, 0, 0, 0, 38);
        ItemArt(stage, c);
        // KRIS 11:0x: outfits show their rarity tier (coloured chip label + frame)
        int rar = Cat(c) == 0 ? Skins.RARITY[Idx(c) % Skins.RARITY.Length] : 0;
        if (rar > 0 && !worn) { var rf = Panel(card.transform, "rar", Rarity.COL[rar], 12); Stretch(rf.rectTransform); rf.transform.SetAsFirstSibling(); var ri = Panel(card.transform, "rarIn", Pan, 12); Stretch(ri.rectTransform, 3, 3, 3, 3); ri.transform.SetSiblingIndex(1); card.color = new Color(0, 0, 0, 0); }
        var kd = T(art.transform, rar > 0 ? Rarity.Name(rar) : ItKind(c), 22, rar > 0 ? Rarity.COL[rar] : Mut, rar > 0 ? HeavyI : Semi, TextAnchor.MiddleCenter);
        if (rar == 5) kd.gameObject.AddComponent<RarityGlow>().tier = 5;
        var kr = kd.rectTransform; kr.anchorMin = new Vector2(0, 1); kr.anchorMax = new Vector2(1, 1); kr.pivot = new Vector2(0.5f, 1); kr.offsetMin = new Vector2(8, -40); kr.offsetMax = new Vector2(-8, -6);
        kd.resizeTextForBestFit = true; kd.resizeTextMinSize = 14; kd.resizeTextMaxSize = 22;
        var nm = T(card.transform, ItName(c), 34, Txt, Heavy, TextAnchor.MiddleCenter);
        var nr = nm.rectTransform; nr.anchorMin = new Vector2(0, 0); nr.anchorMax = new Vector2(1, 0); nr.pivot = new Vector2(0.5f, 0); nr.offsetMin = new Vector2(14, 98); nr.offsetMax = new Vector2(-14, 146);
        nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 18; nm.resizeTextMaxSize = narrow ? 28 : 34;
        StateBar(card.transform, c, own, worn, narrow);
        Click(card.GetComponent<Button>(), () => TapItem(c));
        return card;
    }

    /// U39: the same states everywhere — text + icon
    void StateBar(Transform card, int c, bool own, bool worn, bool narrow)
    {
        Image bar; int fs = narrow ? 26 : 32; int price = ItPrice(c);
        if (worn)
        {
            bar = Panel(card, "State", Hex(0x0b0e15, 0.9f), 10);
            var ck = Go("ck", bar.transform, typeof(RawImage)).GetComponent<RawImage>(); ck.texture = Check(); ck.color = Yel; ck.raycastTarget = false;
            var t = T(bar.transform, L("WORN", "НАДЕТО"), fs, Yel, HeavyI, TextAnchor.MiddleCenter); Stretch(t.rectTransform, 0, 0, 40, 0);
            float w = t.preferredWidth; Place(ck.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(w / 2f + 4f, 0), new Vector2(fs + 2, fs + 2));
        }
        else if (own)
        {
            bar = Panel(card, "State", In2, 10);
            var ic = Icon(bar.transform, "user", fs, Txt);
            var t = T(bar.transform, L("WEAR", "НАДЕТЬ"), fs, Txt, HeavyI, TextAnchor.MiddleCenter); Stretch(t.rectTransform, 40, 0, 0, 0);
            float w = t.preferredWidth; Place(ic.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-w / 2f - 4f, 0), new Vector2(fs, fs));
        }
        else if (price < 0)
        {   // earned, not sold: lock + how
            bar = Panel(card, "State", Hex(0x161b26, 0.95f), 10);
            var ic = Icon(bar.transform, "lock", fs - 4, Mut);
            var t = T(bar.transform, Customize.Short(Fr(c)), fs - 2, Mut, Bold, TextAnchor.MiddleCenter); Stretch(t.rectTransform, fs, 0, 0, 0);
            float w = t.preferredWidth; Place(ic.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(fs / 2f - w / 2f - fs * 0.55f, 0), new Vector2(fs - 4, fs - 4));
        }
        else
        {
            bool afford = CoinHud.Coins >= price;
            bar = Panel(card, "State", Yel, 10);
            var t = T(bar.transform, L("BUY", "КУПИТЬ"), fs, Ink, HeavyI); Stretch(t.rectTransform, 18, 0, 0, 0);
            var pr = T(bar.transform, Num(price), fs + 2, afford ? Ink : Hex(0x9a1f1f), Heavy, TextAnchor.MiddleRight); Stretch(pr.rectTransform, 0, 0, 18, 0);
            var ci = Icon(bar.transform, "UI/ic_coin", fs + 4, Color.white);
            Place(ci.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24 - pr.preferredWidth, 0), new Vector2(fs + 4, fs + 4));
        }
        var r = bar.rectTransform; r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(1, 0); r.pivot = new Vector2(0.5f, 0); r.offsetMin = new Vector2(12, 12); r.offsetMax = new Vector2(-12, 88);
    }

    void TapItem(int c)
    {
        LobbyHud.MarkShopSeen();
        if (ItOwned(c))
        {
            if (!ItWorn(c)) { ItWear(c); Sfx.Play("click", 0.7f); Toast(ItName(c) + " · " + L("worn", "надето")); }
            OpenStubRaw("shop"); return;
        }
        if (ItPrice(c) < 0) { Toast(Customize.Name(Fr(c)) + ": " + Customize.Hint(Fr(c))); return; }
        OpenSheet(c);
    }

    // ── U38 purchase sheet (U37 try-on on the left) ─────────────────────────────────────────────
    void OpenSheet(int c)
    {
        CloseSheet();
        int price = Mathf.Max(0, ItPrice(c)), coins = CoinHud.Coins; bool afford = coins >= price;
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
        var stage = (RectTransform)Go("stage", art.transform).transform; Stretch(stage, 10, 8, 10, 60);
        ItemArt(stage, c);
        string who = Cat(c) == 3 ? "" : " · " + ProfilePanel.HERO_NAMES[Mathf.Max(0, CharacterRunner.PlayerChoice) % ProfilePanel.HERO_NAMES.Length].ToUpperInvariant();
        var tryT = T(art.transform, L("TRY-ON", "ПРИМЕРКА") + who, 22, Mut, Bold, TextAnchor.MiddleCenter);
        var tr = tryT.rectTransform; tr.anchorMin = new Vector2(0, 1); tr.anchorMax = new Vector2(1, 1); tr.pivot = new Vector2(0.5f, 1); tr.offsetMin = new Vector2(0, -50); tr.offsetMax = new Vector2(0, -14);

        // right: name · kind · price · balance after / short · BUY · cancel
        float x0 = 36 + aw + 44, rwid = W - x0 - 40;
        Text Line(string s, int size, Color col, Font f, float y, float h)
        {
            var t = T(win.transform, s, size, col, f); Place(t.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x0, -y), new Vector2(rwid, h));
            t.resizeTextForBestFit = true; t.resizeTextMaxSize = size; t.resizeTextMinSize = Mathf.Max(14, size / 2); t.horizontalOverflow = HorizontalWrapMode.Wrap; return t;
        }
        Line(ItKindShort(c) + " «" + ItName(c) + "»", 54, Txt, Heavy, 44, 70);
        Line(ItDesc(c), 26, Mut, Semi, 118, 60);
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
        if (afford) Click(buy.GetComponent<Button>(), () => Purchase(c));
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

    void Purchase(int c)
    {
        int before = CoinHud.Coins;
        if (!ItBuy(c)) { Toast(L("Not enough coins", "Не хватает монет")); return; }
        ItWear(c);
        Sfx.Play("coin"); Sfx.Play("checkpoint", 0.7f);
        CloseSheet();
        OpenStubRaw("shop");
        ShopCoinAnim(before, CoinHud.Coins);
        Toast(ItName(c) + " · " + L("WORN ✓", "НАДЕТО ✓"));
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
