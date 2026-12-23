using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// U14: the MISSIONS stub becomes a real screen (data in Missions.cs, local only).
/// Top: weekly track — points bar 0..100 with three lacquer chests at 30 / 60 / 100 (locked · ready = glowing, tap to
/// open · opened ✓) and the time to the Monday reset. Below: today's three missions — icon, task, progress bar N / M,
/// rewards (+coins, +points), one free SWAP a day, and one state button IN PROGRESS / CLAIM / CLAIMED ✓.
/// Claiming counts the header coins up (shop's ShopCoinAnim). ?screen=quests&msdemo=1 = one done, one half-way.
public partial class LobbyV2
{
    Text _qTimer, _wTimer;
    readonly List<RectTransform> _qReady = new List<RectTransform>();
    static readonly Color Lacq = Hex(0xb8322b), LacqHi = Hex(0xd6463a), Gold = Hex(0xe9b949);

    void BuildQuests(RectTransform body)
    {
        _qReady.Clear();
        if ((Application.absoluteURL ?? "").Contains("msdemo=1")) Missions.Demo();

        // ── weekly track ──
        var wk = Panel(body, "Week", Pan, 14);
        var wr = wk.rectTransform; wr.anchorMin = new Vector2(0, 1); wr.anchorMax = new Vector2(1, 1); wr.pivot = new Vector2(0.5f, 1);
        wr.offsetMin = new Vector2(0, -250); wr.offsetMax = Vector2.zero;
        var wt = T(wk.transform, L("WEEKLY TRACK", "НЕДЕЛЬНЫЙ ТРЕК"), 34, Txt, Heavy); Place(wt.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(32, -42), new Vector2(560, 46));
        int pts = Missions.WeekPts, max = Missions.CHEST_AT[2];
        var wp = T(wk.transform, pts + " / " + max + L(" pts", " оч."), 30, Yel, Heavy); Place(wp.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(32, -86), new Vector2(400, 40));
        var wc = Icon(wk.transform, "clock", 26, Mut); Place(wc.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(32, -128), new Vector2(26, 26));
        _wTimer = T(wk.transform, "", 24, Mut, Semi); Place(_wTimer.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(68, -128), new Vector2(380, 32));
        var wh = T(wk.transform, L("Claim missions to earn points", "Очки — за выполненные задания"), 22, Mut, Semi);
        Place(wh.gameObject, new Vector2(0, 0), new Vector2(0, 0.5f), new Vector2(32, 44), new Vector2(420, 30));
        wh.horizontalOverflow = HorizontalWrapMode.Wrap; wh.resizeTextForBestFit = true; wh.resizeTextMinSize = 14; wh.resizeTextMaxSize = 22;

        // bar from x=500 to right-90, chests sit on it
        var track = (RectTransform)Go("Track", wk.transform).transform; track.anchorMin = new Vector2(0, 0); track.anchorMax = new Vector2(1, 1);
        track.offsetMin = new Vector2(500, 0); track.offsetMax = new Vector2(-90, 0);
        var bar = Panel(track, "Bar", Dark, 6); var br = bar.rectTransform; br.anchorMin = new Vector2(0, 0.5f); br.anchorMax = new Vector2(1, 0.5f);
        br.offsetMin = new Vector2(0, -6 - 14); br.offsetMax = new Vector2(0, 14 - 14);
        var fill = Panel(bar.transform, "Fill", Yel, 6); var fr = fill.rectTransform; fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(Mathf.Clamp01(pts / (float)max), 1);
        fr.offsetMin = new Vector2(3, 3); fr.offsetMax = new Vector2(-3, -3); fill.gameObject.SetActive(pts > 0);
        for (int i = 0; i < 3; i++)
        {
            int k = i; float x = Missions.CHEST_AT[i] / (float)max;
            bool open = Missions.ChestOpen(i), ready = Missions.ChestReady(i);
            var holder = Go("Chest" + i, track, typeof(Image), typeof(Button)); var hi = holder.GetComponent<Image>(); hi.color = new Color(0, 0, 0, 0); hi.raycastTarget = true;
            var hb = holder.GetComponent<Button>(); hb.transition = Selectable.Transition.None;
            var hr = (RectTransform)holder.transform; hr.anchorMin = hr.anchorMax = new Vector2(x, 0.5f); hr.pivot = new Vector2(0.5f, 0.5f);
            hr.anchoredPosition = new Vector2(0, 28); hr.sizeDelta = new Vector2(132, 116);
            Chest(hr, open, ready);
            if (ready) _qReady.Add(hr);
            Click(hb, () => TapChest(k));
            var cap = T(track, Missions.CHEST_AT[i] + L(" pts", " оч.") + "  ·  +" + Missions.CHEST_COINS[i], 22, ready ? Yel : open ? Mut : Txt, Bold, TextAnchor.MiddleCenter);
            var cr = cap.rectTransform; cr.anchorMin = cr.anchorMax = new Vector2(x, 0.5f); cr.pivot = new Vector2(0.5f, 0.5f); cr.anchoredPosition = new Vector2(0, -60); cr.sizeDelta = new Vector2(220, 30);
        }

        // ── today's missions ──
        var hd = T(body, L("TODAY'S MISSIONS", "ЗАДАНИЯ ДНЯ"), 34, Txt, Heavy); var hdr = hd.rectTransform;
        hdr.anchorMin = new Vector2(0, 1); hdr.anchorMax = new Vector2(1, 1); hdr.pivot = new Vector2(0.5f, 1); hdr.offsetMin = new Vector2(6, -326); hdr.offsetMax = new Vector2(0, -272);
        var qc = Icon(body, "clock", 28, Mut); Place(qc.gameObject, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-372, -299), new Vector2(28, 28));
        _qTimer = T(body, "", 26, Mut, Semi); Place(_qTimer.gameObject, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(0, -299), new Vector2(360, 36));
        _qTimer.horizontalOverflow = HorizontalWrapMode.Wrap; _qTimer.resizeTextForBestFit = true; _qTimer.resizeTextMinSize = 16; _qTimer.resizeTextMaxSize = 26;

        var rows = (RectTransform)Go("Rows", body).transform; Stretch(rows, 0, 0, 0, 342);
        for (int i = 0; i < 3; i++) { var row = MissionRow(rows, i); Frac(row.gameObject, 0, i / 3f, 1, (i + 1) / 3f, 0).offsetMin += new Vector2(0, 7); row.rectTransform.offsetMax -= new Vector2(0, 7); }
        QuestTimers();
    }

    Image MissionRow(Transform p, int s)
    {
        var d = Missions.Get(s); int pr = Missions.Progress(s); bool done = Missions.Done(s), got = Missions.Claimed(s);
        var row = Panel(p, "Mission" + s, done && !got ? Hex(0x221d12, 0.98f) : Pan, 12);
        if (done && !got) { var rim = Panel(row.transform, "rim", Yel, 12); Stretch(rim.rectTransform); var inn = Panel(row.transform, "in", Hex(0x221d12, 1f), 12); Stretch(inn.rectTransform, 3, 3, 3, 3); row.color = new Color(0, 0, 0, 0); }
        // icon tile
        var tile = Panel(row.transform, "Ico", got ? In2 : Hex(0x2a3144), 10); var tr = tile.rectTransform;
        tr.anchorMin = new Vector2(0, 0); tr.anchorMax = new Vector2(0, 1); tr.pivot = new Vector2(0, 0.5f); tr.offsetMin = new Vector2(16, 16); tr.offsetMax = new Vector2(16 + 112, -16);
        var ic = Icon(tile.transform, d.icon, 64, d.icon.Contains("/") ? Color.white : (got ? Mut : Yel)); ic.rectTransform.anchoredPosition = Vector2.zero;
        if (got) ic.color = new Color(ic.color.r, ic.color.g, ic.color.b, 0.5f);
        // task + progress
        var tx = T(row.transform, Missions.Text(s), 36, got ? Mut : Txt, Heavy); var txr = tx.rectTransform; txr.anchorMin = new Vector2(0, 0.5f); txr.anchorMax = new Vector2(1, 0.5f); txr.pivot = new Vector2(0, 0); txr.offsetMin = new Vector2(156, 6); txr.offsetMax = new Vector2(-790, 56);
        tx.horizontalOverflow = HorizontalWrapMode.Wrap; tx.resizeTextForBestFit = true; tx.resizeTextMinSize = 20; tx.resizeTextMaxSize = 36;
        var pb = Panel(row.transform, "Prog", Dark, 6); var pbr = pb.rectTransform; pbr.anchorMin = new Vector2(0, 0.5f); pbr.anchorMax = new Vector2(1, 0.5f); pbr.pivot = new Vector2(0, 1); pbr.offsetMin = new Vector2(158, -36); pbr.offsetMax = new Vector2(-960, -14);
        var pf = Panel(pb.transform, "Fill", done ? Yel : Hex(0x7fd88a), 6); var pfr = pf.rectTransform; pfr.anchorMin = Vector2.zero; pfr.anchorMax = new Vector2(pr / (float)d.target, 1);
        pfr.offsetMin = new Vector2(3, 3); pfr.offsetMax = new Vector2(-3, -3); pf.gameObject.SetActive(pr > 0);
        var pt = T(row.transform, pr + " / " + d.target, 26, done ? Yel : Txt, Bold, TextAnchor.MiddleLeft); Place(pt.gameObject, new Vector2(1, 0.5f), new Vector2(0, 1), new Vector2(-944, -7), new Vector2(150, 36));

        // rewards (right of the text block)
        var rw = (RectTransform)Go("Rew", row.transform).transform; rw.anchorMin = new Vector2(1, 0); rw.anchorMax = new Vector2(1, 1); rw.pivot = new Vector2(1, 0.5f);
        rw.offsetMin = new Vector2(-760, 0); rw.offsetMax = new Vector2(-520, 0);
        var ci = Icon(rw, "UI/ic_coin", 38, got ? new Color(1, 1, 1, 0.5f) : Color.white); Place(ci.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 24), new Vector2(38, 38));
        var ct = T(rw, "+" + d.coins, 30, got ? Mut : Txt, Heavy); Place(ct.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(58, 24), new Vector2(170, 40));
        var si = Icon(rw, "star", 34, got ? Mut : Yel); Place(si.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, -24), new Vector2(34, 34));
        var st = T(rw, "+" + d.pts + L(" pts", " оч."), 28, got ? Mut : Yel, Bold); Place(st.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(58, -24), new Vector2(170, 40));

        // swap
        bool canSwap = !done && !got && Missions.Swaps > 0;
        var sw = Panel(row.transform, "Swap", canSwap ? Btn : Hex(0x161b26, 0.9f), 10, canSwap); var swr = sw.rectTransform;
        swr.anchorMin = new Vector2(1, 0); swr.anchorMax = new Vector2(1, 1); swr.pivot = new Vector2(1, 0.5f); swr.offsetMin = new Vector2(-486, 18); swr.offsetMax = new Vector2(-346, -18);
        var swi = Icon(sw.transform, "swap", 40, canSwap ? Txt : new Color(Mut.r, Mut.g, Mut.b, 0.35f)); Place(swi.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(40, 40));
        var swt = T(sw.transform, L("Swap", "Замена"), 22, canSwap ? Txt : new Color(Mut.r, Mut.g, Mut.b, 0.35f), Bold, TextAnchor.MiddleCenter); Place(swt.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -26), new Vector2(136, 30));
        if (canSwap) Click(sw.GetComponent<Button>(), () => SwapMission(s));

        // state button
        Image btn;
        if (got)
        {
            btn = Panel(row.transform, "State", Hex(0x0b0e15, 0.9f), 12);
            var ck = Go("ck", btn.transform, typeof(RawImage)).GetComponent<RawImage>(); ck.texture = Check(); ck.color = Yel; ck.raycastTarget = false;
            var t = T(btn.transform, L("CLAIMED", "ПОЛУЧЕНО"), 30, Yel, HeavyI, TextAnchor.MiddleCenter); Stretch(t.rectTransform, 0, 0, 40, 0);
            Place(ck.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(t.preferredWidth / 2f + 2f, 0), new Vector2(34, 34));
        }
        else if (done)
        {
            btn = Panel(row.transform, "State", Yel, 12, true);
            var t = T(btn.transform, L("CLAIM", "ЗАБРАТЬ"), 40, Ink, Heavy, TextAnchor.MiddleCenter); Stretch(t.rectTransform);
            Click(btn.GetComponent<Button>(), () => ClaimMission(s));
        }
        else
        {
            btn = Panel(row.transform, "State", In2, 12);
            var t = T(btn.transform, L("IN PROGRESS", "В ПРОЦЕССЕ"), 26, Mut, HeavyI, TextAnchor.MiddleCenter); Stretch(t.rectTransform, 8, 0, 8, 0);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = 26;
        }
        var bt = btn.rectTransform; bt.anchorMin = new Vector2(1, 0); bt.anchorMax = new Vector2(1, 1); bt.pivot = new Vector2(1, 0.5f); bt.offsetMin = new Vector2(-322, 18); bt.offsetMax = new Vector2(-18, -18);
        return row;
    }

    /// a small lacquer chest drawn from kit panels: red body, lid, gold band + lock; ready = glow, open = lid up + tick
    void Chest(RectTransform h, bool open, bool ready)
    {
        if (ready)
        {
            var g = Go("glow", h, typeof(RawImage)).GetComponent<RawImage>(); g.texture = Glow(); g.color = new Color(1f, 0.82f, 0.23f, 0.75f); g.raycastTarget = false;
            Stretch(g.rectTransform, -30, -30, -30, -30);
        }
        var c = (RectTransform)Go("c", h).transform; Place(c.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -4), new Vector2(104, 88));
        var cg = c.gameObject.AddComponent<CanvasGroup>(); cg.alpha = open || ready ? 1f : 0.55f; cg.blocksRaycasts = false;
        Color body = open ? Hex(0x6e2622) : Lacq, lid = open ? Hex(0x8a302a) : LacqHi, gold = open ? Hex(0x9c7d3a) : Gold;
        if (!open && !ready) { body = Hex(0x5b4a52); lid = Hex(0x6d5a63); gold = Hex(0x8f8577); }
        var sh = Panel(c, "sh", new Color(0, 0, 0, 0.35f), 8); Place(sh.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, -6), new Vector2(108, 14));
        var b = Panel(c, "body", body, 8); Place(b.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(100, 54));
        var l = Panel(c, "lid", lid, 10); var lr = Place(l.gameObject, new Vector2(0.5f, 0), new Vector2(0f, 0), new Vector2(-54, 50), new Vector2(108, 34));
        if (open) { lr.localEulerAngles = new Vector3(0, 0, 22f); lr.anchoredPosition = new Vector2(-50, 54); }
        var band = Panel(c, "band", gold, 4); Place(band.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(16, 54));
        var trim = Panel(c, "trim", gold, 4); Place(trim.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 50), new Vector2(100, 8));
        if (!open)
        {
            var lk = Panel(c, "lock", Hex(0xffe08a), 6); Place(lk.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 46), new Vector2(26, 26));
            var kh = Panel(lk.transform, "hole", Hex(0x5a3a12), 3); Place(kh.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(6, 12));
        }
        else
        {
            var ck = Go("ck", c, typeof(RawImage)).GetComponent<RawImage>(); ck.texture = Check(); ck.color = Yel; ck.raycastTarget = false;
            Place(ck.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 28), new Vector2(44, 44));
        }
    }

    static Texture2D _glow;
    static Texture2D Glow()
    {
        if (_glow != null) return _glow;
        const int N = 64; _glow = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                float a = Mathf.Clamp01(1f - d); a *= a;
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        _glow.SetPixels32(px); _glow.Apply(false, true); return _glow;
    }

    void TapChest(int i)
    {
        if (Missions.ChestOpen(i)) { Toast(L("Already opened", "Уже открыт")); return; }
        if (!Missions.ChestReady(i)) { Toast(L("Need ", "Нужно ") + Missions.CHEST_AT[i] + L(" weekly points", " недельных очков")); return; }
        int before = CoinHud.Coins, got = Missions.OpenChest(i);
        if (got <= 0) return;
        Sfx.Play("coin"); Sfx.Play("checkpoint", 0.7f);
        OpenStubRaw("quests"); ShopCoinAnim(before, CoinHud.Coins);
        Toast(L("Chest: +", "Сундук: +") + got + " " + L("coins", "монет"));
    }
    void ClaimMission(int s)
    {
        int before = CoinHud.Coins, pts = Missions.Get(s).pts, got = Missions.Claim(s);
        if (got <= 0) return;
        Sfx.Play("coin"); Sfx.Play("checkpoint", 0.6f);
        OpenStubRaw("quests"); ShopCoinAnim(before, CoinHud.Coins);
        Toast("+" + got + " " + L("coins", "монет") + " · +" + pts + L(" pts", " оч."));
    }
    void SwapMission(int s)
    {
        if (!Missions.Swap(s)) { Toast(L("No swaps left today", "Замен на сегодня больше нет")); return; }
        OpenStubRaw("quests"); Toast(L("New mission · no more swaps today", "Новое задание · замен больше нет"));
    }

    void QuestTimers()
    {
        if (_qTimer != null) _qTimer.text = L("New in ", "Новые через ") + UntilMidnight();
        if (_wTimer != null)
        {
            var w = Missions.WeekLeft;
            _wTimer.text = Ru ? ("Сброс через " + w.Days + " д " + w.Hours + " ч") : ("Resets in " + w.Days + " d " + w.Hours + " h");
        }
    }
    /// ready chests breathe (off with Reduce motion)
    void QuestTick()
    {
        if (_stubKey != "quests") return;
        float s = Opts.ReduceMotion ? 1f : 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 4f);
        foreach (var r in _qReady) if (r != null) r.localScale = new Vector3(s, s, 1f);
    }
}
