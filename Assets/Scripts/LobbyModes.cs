using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// D3 (Kris 23.12 14:53, mockup M1 / wireframe 06): the mode-select screen after PLAY. It lives on the lobby itself, so the
/// live festival scene keeps running behind it: the lobby chrome (profile, banners, mode widget, nav) slides away, the
/// currencies/mail/settings stay. Left: six modes as rows, the selected one expands into a card (art, rules, chips).
/// Right: party slots, the rotation card (the map is given by the rotation, not picked) and FIND MATCH in the same spot as
/// PLAY (two taps = quick start). Only Elimination is playable today; the rest show a lock ("soon" / level).
/// Esc / phone Back closes it (MenuBack), Enter = FIND MATCH. ?screen=modes opens it.
public partial class LobbyV2
{
    public static bool ModesOpen => Instance != null && Instance._modes != null && Instance._modes.gameObject.activeInHierarchy && !Instance._modesClosing;

    RectTransform _modes, _modeList, _findBtn; Text _findT, _partyT; Image _findImg; RawImage _findIc;
    readonly List<RectTransform> _rows = new List<RectTransform>();
    readonly List<GameObject> _hiddenForModes = new List<GameObject>();
    int _modeSel = 1; float _modesT0; bool _modesClosing;

    // order on screen: quick, elimination, ranked, friends, training, event
    static readonly string[] MIc = { "bolt", "crown", "trophy", "friends", "target", "party" };
    static readonly string[] MArt = { "zone_sakura", "sunset_town", "night_town", "lobby_terrace", "zone_grotto", "zone_crimson" };
    const int RankedLevel = 10;
    /// CHOOSE MODE picks one of the old three modes → the lobby entry (LobbyC3e.LobbyCat): show, the saved RACE size, training
    void SaveMode(int m)
    {
        if (m != 0 && m != 1 && m != 4) return;
        int c = LobbyCat;
        SaveCat(m == 1 ? CatShow : m == 4 ? CatTraining : (c >= 1 && c <= 4 ? c : 1));
        ApplyModeWidget();
    }

    static string MName(int i) => i == 0 ? L("Race · one round", "Забег · один раунд") : i == 5 ? L("Event: King of the hill", "Событие: Царь горы") : i == 4 ? L("Practice · all maps", "Тренировка · все карты") : ModeName(i);
    /// KRIS 12-28 15:4x: rows on screen top→bottom (PRACTICE second from the top); indices stay the MatchMode ids
    /// t27 (cycle 48): WITH FRIENDS is playable (online room) → above the two locked rows, which go last and compact
    static readonly int[] MOrder = { 0, 4, 1, 3, 2, 5 };
    /// KRIS 12-28 15:4x: PRACTICE opens the all-maps grid (every map + final, one tap = play it) instead of a solo Hanami run
    void OpenPractice()
    {
        Debug.Log("[Modes] practice → all maps");
        if (ModesOpen) CloseModes();
        TestMenu.Show(MapCatalog.TabTraining);
    }
    /// KRIS 12-30 01:03: the RACE row = the map list split by size (RACE 32 / 16 / 8 / 4 tabs), on the saved size
    void OpenRaces()
    {
        Debug.Log("[Modes] race → maps by size");
        if (ModesOpen) CloseModes();
        int c = LobbyCat; TestMenu.Show(c >= 1 && c <= 4 ? c - 1 : 0);
    }
    static string MMeta(int i)
    {
        switch (i)
        {
            case 0: return L("32 / 16 / 8 / 4 players · maps by size", "32 / 16 / 8 / 4 игрока · карты по размеру");
            case 2: return L("League points · from level " + RankedLevel, "Очки лиги · с " + RankedLevel + " уровня");
            case 3: return L("Room by code or link · bots fill it up", "Комната по коду или ссылке · места займут боты");
            case 4: return L("Every map and final · one tap = play", "Все карты и финалы · тап = играть");
            case 5: return EventLeft();
            default: return L("Show · 32 → 16 → 8 → 4 → 1", "Шоу · 32 → 16 → 8 → 4 → 1");
        }
    }
    static string MDesc(int i)
    {
        switch (i)
        {
            case 0: return L("One race, no knockouts: pick the size — 32, 16, 8 or 4 —\nand a map built for it. Top 3 on the podium.", "Один забег без вылетов: выбери размер — 32, 16, 8 или 4 —\nи карту под него. Топ-3 на пьедестал.");
            case 2: return L("Same rounds, but every place counts\nfor your league. Unlocks at level " + RankedLevel + ".", "Те же раунды, но каждое место —\nочки лиги. Откроется на " + RankedLevel + " уровне.");
            case 3: return L("Make a room, share the code,\nrace only with your friends.", "Создай комнату, дай код друзьям\nи гоняй только своей компанией.");
            case 4: return L("Pick any map or super-round final and play it\nright away — learn the routes, try the finals.", "Выбери любую карту или супер-финал и сразу\nиграй — учи маршруты, пробуй финалы.");
            case 5: return L("Stay on top of the hill the longest.\nA weekend event.", "Продержись на вершине дольше всех.\nСобытие выходных.");
            default: return L("4 trials in a row — race, two more, the final.\nHalf the field drops out after each. One wins.", "4 испытания подряд — забег, ещё два и финал.\nПосле каждого вылетает половина. Победит один.");
        }
    }
    static string EventLeft()
    {
        var now = DateTime.Now; int dow = ((int)now.DayOfWeek + 6) % 7; var end = now.Date.AddDays(7 - dow); var left = end - now;
        return L("Starts in ", "Начнётся через ") + left.Days + L(" d ", " д ") + left.Hours + L(" h", " ч");
    }
    /// null = playable; otherwise the lock text
    static string MLock(int i)
    {
        if (i == 1 || i == 0 || i == 4 || i == 3) return null;   // D3b: quick race and training are playable too; t27: friends = online room (task 66)
        if (i == 2 && CoinHud.Level < RankedLevel) return L("LV ", "УР ") + RankedLevel;
        return L("SOON", "СКОРО");
    }

    // ── open / close ────────────────────────────────────────────────────────────────────────────
    /// PLAY in the lobby widget, Enter on the lobby, a mode tab or the map chip: open mode select (sel = mode to show).
    public void OpenModes(int sel = -1)
    {
        if (!_built) return;
        if (sel == 3) { FriendsPanel.Show(); return; }   // t27: the friends tab = the online room screen (task 66), no stub card
        if (sel >= 0 && MLock(sel) != null) { Toast(LockMsg(sel)); sel = -1; }   // t27: a locked mode never opens as a big card
        _modeSel = sel >= 0 ? sel : LobbyMode;
        if (_modes == null) BuildModes();
        if (!_modes.gameObject.activeSelf || _modesClosing)
        {
            // D6: the lobby chrome fades away (130 ms) while the list fades/slides in (180 ms)
            if (_modesClosing) { _modesClosing = false; foreach (var g in _hiddenForModes) if (g != null) g.SetActive(true); }
            _hiddenForModes.Clear();
            for (int i = 0; i < _safe.childCount; i++)
            {
                var c = _safe.GetChild(i).gameObject;
                if (c == _modes.gameObject || c == _right.gameObject || !c.activeSelf) continue;
                _hiddenForModes.Add(c);
                var cg = Cg(c); cg.blocksRaycasts = false; var go = c;
                Fx(cg, null, cg.alpha, 0f, Vector2.zero, Vector2.zero, FxOut, () => { go.SetActive(false); var k = go.GetComponent<CanvasGroup>(); k.alpha = 1f; k.blocksRaycasts = true; }, 1f, 1f, true);
            }
            var mcg = Cg(_modes.gameObject); Fx(mcg, null, mcg.alpha, mcg.alpha, Vector2.zero, Vector2.zero, 0f);   // drop a running fade-out
            mcg.blocksRaycasts = true;
            _modes.gameObject.SetActive(true); _modesT0 = Time.unscaledTime;
        }
        SelectMode(_modeSel, false);
    }
    public void CloseModes()
    {
        if (_modes == null || !_modes.gameObject.activeSelf || _modesClosing) return;
        // D6: list fades out sliding back left (130 ms), the lobby chrome fades back in (180 ms)
        _modesClosing = true;
        var mcg = Cg(_modes.gameObject); mcg.blocksRaycasts = false;
        Fx(mcg, _modeList, mcg.alpha, 0f, Vector2.zero, new Vector2(-FxSlide, 0), FxOut, () =>
        {
            _modesClosing = false; _modes.gameObject.SetActive(false); mcg.alpha = 1f; mcg.blocksRaycasts = true;
        }, 1f, 1f, true);
        foreach (var g in _hiddenForModes)
        {
            if (g == null) continue;
            var cg = Cg(g); bool wasOn = g.activeSelf; g.SetActive(true);
            cg.blocksRaycasts = true; Fx(cg, null, wasOn ? cg.alpha : 0f, 1f, Vector2.zero, Vector2.zero, FxIn);
        }
        _hiddenForModes.Clear(); _lastW = -1f;
    }
    /// Enter on the lobby / PLAY: task 43 (GAPS G3) — starts the mode the widget shows right away (1 tap); with the mode
    /// screen open it is FIND MATCH. The mode tabs and the map chip still open CHOOSE MODE.
    public void PlayPressed() { QuickPlay(); }
    public void QuickPlay()
    {
        if (!_built) return;
        if (ModesOpen) { FindMatch(); return; }
        int c = LobbyCat;
        if (c == CatTraining) { OpenPractice(); return; }
        if (c != CatShow)
        {   // RACE 32 / 16 / 8 / 4 or a mini-game: exactly what the chips show — that map, that many racers, one round
            var r = CatNext(c, true);
            if (r == null) { TestMenu.Show(c == CatMini ? MapCatalog.TabMini : c - 1); return; }
            Debug.Log("[Modes] quick play: cat " + c + " " + r.id);
            TestMenu.ReturnHere = false;
            MapCatalog.Launch(r, c == CatMini ? r.def : MapCatalog.Sizes[c - 1]);
            return;
        }
        RaceManager.Mode = RaceManager.MatchMode.Elimination; RaceManager.FieldOverride = 0;
        Debug.Log("[Modes] quick play: " + RaceManager.Mode);
        MainMenuManager.Instance?.OnPlay();
    }

    void FindMatch()
    {
        var lk = MLock(_modeSel);
        // task 50: locked Ranked no longer opens a wireframe mockup — the toast below says from which level
        if (lk != null && _modeSel == 5) { OpenStub("events"); return; }
        if (lk != null) { Toast(LockMsg(_modeSel)); return; }
        if (_modeSel == 4) { OpenPractice(); return; }
        if (_modeSel == 0) { OpenRaces(); return; }
        if (_modeSel == 3) { FriendsPanel.Show(); return; }
        SaveMode(_modeSel);
        RaceManager.Mode = (RaceManager.MatchMode)_modeSel;
        Debug.Log("[Modes] find match: " + RaceManager.Mode);
        CloseModes();
        MainMenuManager.Instance?.OnPlay();
    }

    static string LockMsg(int i) => MName(i) + " · " + (i == 2 && CoinHud.Level < RankedLevel ? L("from level " + RankedLevel, "с " + RankedLevel + " уровня") : L("coming soon", "скоро"));

    // ── build ───────────────────────────────────────────────────────────────────────────────────
    void BuildModes()
    {
        _modes = (RectTransform)Go("L2_Modes", _safe).transform; Stretch(_modes);
        _modes.gameObject.AddComponent<CanvasGroup>();
        // soft shade behind the list so the rows read over the street
        var sh = Go("shade", _modes, typeof(RawImage)).GetComponent<RawImage>(); sh.texture = Fade(); sh.color = Hex(0x0b0e15, 0.78f); sh.raycastTarget = false;
        var shr = sh.rectTransform; shr.anchorMin = Vector2.zero; shr.anchorMax = new Vector2(0, 1); shr.pivot = new Vector2(0, 0.5f); shr.offsetMin = new Vector2(-200, -200); shr.offsetMax = new Vector2(1180, 200);

        // header: back · caption · title
        var back = Panel(_modes, "ModesBack", Btn, 12, true); Place(back.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(48, -96), new Vector2(88, 88));
        Click(back.GetComponent<Button>(), CloseModes);
        Icon(back.transform, "back", 44, Txt);
        var cap = T(_modes, L("PLAY", "ИГРАТЬ"), 22, Yel, Bold); Place(cap.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(160, -62), new Vector2(400, 28));
        var ttl = T(_modes, L("CHOOSE MODE", "ВЫБОР РЕЖИМА"), 64, Txt, Heavy); Place(ttl.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(156, -110), new Vector2(700, 76));
        // t27 (cycle 48, owner 28.12 "экран выбора режима целиком на английском"): RU / EN switch right on this screen
        var lang = Panel(_modes, "Lang", In2, 10); Place(lang.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(156 + ttl.preferredWidth + 34, -110), new Vector2(184, 64));
        for (int li = 0; li < 2; li++)
        {
            bool ru = li == 0, on = ru == Ru;
            var seg = Panel(lang.transform, ru ? "RU" : "EN", on ? Yel : Hex(0x252b3a, 0.98f), 8, true); Place(seg.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6 + li * 88, 0), new Vector2(84, 52));
            var st = T(seg.transform, ru ? "RU" : "EN", 30, on ? Ink : Txt, Heavy, TextAnchor.MiddleCenter); Stretch(st.rectTransform);
            var want = ru ? LocalizationManager.Lang.Russian : LocalizationManager.Lang.English;
            Click(seg.GetComponent<Button>(), () => SwitchLang(want));
        }

        // party: you + 3 open slots
        var pty = Panel(_modes, "Party", Pan, 12, true); Place(pty.gameObject, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-48, -206), new Vector2(470, 84));
        Click(pty.GetComponent<Button>(), () => FriendsPanel.Show());
        for (int i = 0; i < 4; i++)
        {
            var s = Panel(pty.transform, "S" + i, i == 0 ? Yel : In2, 6); Place(s.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14 + i * 66, 0), new Vector2(58, 58));
            if (i == 0)
            {
                var bg = Go("bg", s.transform, typeof(Image)); bg.GetComponent<Image>().color = Hex(0x2b2236); bg.GetComponent<Image>().raycastTarget = false; Stretch((RectTransform)bg.transform, 3, 3, 3, 3);
                var a = Go("img", s.transform, typeof(RawImage)).GetComponent<RawImage>(); a.raycastTarget = false; Stretch(a.rectTransform, 3, 3, 3, 3);
                a.texture = Ava(Mathf.Max(0, CharacterRunner.PlayerChoice)); a.name = "you";
            }
            else Icon(s.transform, "plus", 26, Mut);
        }
        _partyT = T(pty.transform, L("PARTY 1/4", "ГРУППА 1/4"), 32, Txt, Heavy, TextAnchor.MiddleRight);
        Place(_partyT.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(170, 50));

        // mode list
        _modeList = (RectTransform)Go("List", _modes).transform; Place(_modeList.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -176), new Vector2(RowW, 860));
        _rows.Clear();
        for (int i = 0; i < MIc.Length; i++) _rows.Add(BuildRow(i));

        // rotation card + FIND MATCH (same corner as PLAY)
        _findImg = Panel(_modes, "Find", Yel, 24, true);
        _findBtn = Place(_findImg.gameObject, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-48, 48), new Vector2(560, 140));
        Click(_findImg.GetComponent<Button>(), FindMatch);
        _findIc = Icon(_findImg.transform, "search", 56, Ink);
        _findT = T(_findImg.transform, "", 74, Ink, Heavy);

        var mc = Panel(_modes, "Rotation", Pan, 14, true); Place(mc.gameObject, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-48 - 560 - 16, 48), new Vector2(520, 140));
        Click(mc.GetComponent<Button>(), () => Toast(L("Trials: Hanami → Lantern Tower → Oni Castle → final", "Испытания: Ханами → Фонарная башня → Замок Они → финал")));
        var thb = Go("thumb", mc.transform, typeof(Image)); thb.GetComponent<Image>().color = In2; thb.GetComponent<Image>().raycastTarget = false;
        Place(thb, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(170, 112));
        var th = Go("img", thb.transform, typeof(RawImage)).GetComponent<RawImage>(); th.raycastTarget = false; Stretch(th.rectTransform, 3, 3, 3, 3);
        th.texture = Resources.Load<Texture2D>("Backgrounds/zone_sakura"); th.uvRect = new Rect(0.15f, 0.1f, 0.7f, 0.8f);
        var mcap = T(mc.transform, L("MAP · ROTATION", "КАРТА · РОТАЦИЯ"), 19, Mut, Bold); Place(mcap.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(202, -34), new Vector2(300, 24));
        var mn = T(mc.transform, L("HANAMI FESTIVAL", "ХАНАМИ-ФЕСТИВАЛЬ"), 36, Txt, Heavy); Place(mn.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(200, -72), new Vector2(262, 44));
        mn.horizontalOverflow = HorizontalWrapMode.Wrap; mn.verticalOverflow = VerticalWrapMode.Truncate; mn.resizeTextForBestFit = true; mn.resizeTextMaxSize = 36; mn.resizeTextMinSize = 22;
        var more = T(mc.transform, L("+ 2 more in rotation", "+ ещё 2 в ротации"), 22, Mut, Semi); Place(more.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(202, -108), new Vector2(300, 28));
        var sw = Icon(mc.transform, "swap", 30, Mut); Place(sw.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(30, 30));

        _modes.gameObject.SetActive(false);
    }

    /// t27: the language chip — the whole lobby rebuilds on the change (LobbyV2.Rebuild closes this screen), so reopen it
    void SwitchLang(LocalizationManager.Lang want)
    {
        var lm = LocalizationManager.Instance; if (lm == null || lm.Current == want) return;
        int sel = _modeSel; lm.SetLanguage(want);
        Debug.Log("[Modes] language → " + want);
        if (_built) OpenModes(sel);
    }

    RectTransform BuildRow(int i)
    {
        int k = i;
        var row = Panel(_modeList, "Mode" + i, Pan, 14, true); row.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var r = (RectTransform)row.transform; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.sizeDelta = new Vector2(RowW, RowH);
        Click(row.GetComponent<Button>(), () => SelectMode(k, true));
        // expanded-only: art + fade + yellow edge + caption + title + desc + chips
        var ex = Go("ex", row.transform); Stretch((RectTransform)ex.transform);
        var art = Go("art", ex.transform, typeof(RawImage)).GetComponent<RawImage>(); art.raycastTarget = false; art.color = new Color(1, 1, 1, 0.75f);
        art.texture = Resources.Load<Texture2D>("Backgrounds/" + MArt[i]); art.uvRect = new Rect(0.3f, 0.25f, 0.6f, 0.5f);
        Place(art.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(560, 360));
        var fd = Go("fade", ex.transform, typeof(RawImage)).GetComponent<RawImage>(); fd.texture = Fade(); fd.color = Pan; fd.raycastTarget = false; Stretch(fd.rectTransform);
        var edge = Go("edge", ex.transform, typeof(Image)); edge.GetComponent<Image>().color = Yel; edge.GetComponent<Image>().raycastTarget = false;
        var er = (RectTransform)edge.transform; er.anchorMin = Vector2.zero; er.anchorMax = new Vector2(0, 1); er.pivot = new Vector2(0, 0.5f); er.offsetMin = new Vector2(0, 14); er.offsetMax = new Vector2(8, -14);
        var lk = MLock(i);
        var ec = T(ex.transform, lk == null ? L("SELECTED · SEASON 1", "ВЫБРАНО · СЕЗОН 1") : L("PREVIEW · ", "ПРЕВЬЮ · ") + lk, 20, Yel, Bold);
        Place(ec.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(36, -38), new Vector2(500, 26));
        if (i == 1)
        {
            var hit = Panel(ex.transform, "Hit", Yel, 5); Place(hit.gameObject, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-20, -38), new Vector2(76, 34));
            var ht = T(hit.transform, L("HOT", "ХИТ"), 22, Ink, HeavyI, TextAnchor.MiddleCenter); Stretch(ht.rectTransform);
        }
        var et = T(ex.transform, MName(i).ToUpperInvariant(), 58, Txt, Heavy); Place(et.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(34, -94), new Vector2(RowW - 60, 66));
        et.horizontalOverflow = HorizontalWrapMode.Wrap; et.verticalOverflow = VerticalWrapMode.Truncate; et.resizeTextForBestFit = true; et.resizeTextMaxSize = 58; et.resizeTextMinSize = 32;
        var ed = T(ex.transform, MDesc(i), 29, Txt, Semi, TextAnchor.UpperLeft); Place(ed.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -134), new Vector2(RowW - 60, 80));
        ed.lineSpacing = 1.0f;
        var chips = Go("chips", ex.transform); Place(chips, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(36, -252), new Vector2(RowW - 70, 50));
        string[] ci, ct;
        switch (i)
        {
            case 0: ci = new[] { "users", "clock", "flag", "star" }; ct = new[] { L("32 / 16 / 8 / 4", "32 / 16 / 8 / 4"), L("1-2 min", "1-2 мин"), L("1 race", "1 забег"), L("up to 60 coins", "до 60 монет") }; break;
            case 2: ci = new[] { "users", "trophy", "flag", "star" }; ct = new[] { L("32 players", "32 игрока"), L("league", "лига"), L("4 rounds", "4 раунда"), L("league points", "очки лиги") }; break;
            case 3: ci = new[] { "friends", "users", "star" }; ct = new[] { L("room code", "код комнаты"), L("2–32 players", "2–32 игрока"), L("no rewards", "без наград") }; break;
            case 4: ci = new[] { "map", "crown", "users", "star" }; ct = new[] { L("all maps", "все карты"), L("all finals", "все финалы"), L("bots or friends", "боты или друзья"), L("no rewards", "без наград") }; break;
            case 5: ci = new[] { "clock", "star" }; ct = new[] { EventLeft(), L("special prize", "особый приз") }; break;
            default: ci = new[] { "users", "clock", "flag", "star" }; ct = new[] { L("32 players", "32 игрока"), L("4-6 min", "4-6 мин"), L("4 trials", "4 испытания"), L("up to 80 coins", "до 80 монет") }; break;
        }
        float cx = 0f;
        for (int c = 0; c < ci.Length; c++)
        {
            var cp = Panel(chips.transform, "c" + c, Dark, 6); var t = T(cp.transform, ct[c], 27, Txt, Bold);
            var ic = Icon(cp.transform, ci[c], 27, Yel); Place(ic.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(27, 27));
            Place(t.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(52, 1), new Vector2(t.preferredWidth + 6, 36));
            float w = 52 + t.preferredWidth + 16; Place(cp.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(cx, 0), new Vector2(w, 50)); cx += w + 10;
        }
        float cmax = RowW - 70f;
        if (cx - 10f > cmax) chips.transform.localScale = Vector3.one * (cmax / (cx - 10f));   // 4 long RU chips: shrink the row, never wrap
        // collapsed-only: icon · name · meta · lock · chevron
        var co = Go("co", row.transform); Stretch((RectTransform)co.transform);
        // t27 (cycle 48, owner 28.12 "строки режимов мелкие"): playable rows 92 → 118 tall (name 34 → 46, meta 21 → 28);
        // locked rows (Ranked, Event) compact 74 and dimmed at the bottom — they never expand into a big card any more
        bool small = lk != null;
        var ri = Icon(co.transform, MIc[i], small ? 36 : 50, Mut); Place(ri.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(small ? 36 : 50, small ? 36 : 50));
        var rn = T(co.transform, MName(i).ToUpperInvariant(), small ? 30 : 46, small ? Mut : Txt, HeavyI); Place(rn.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(104, small ? -24 : -40), new Vector2(RowW - 360, small ? 36 : 56));
        rn.horizontalOverflow = HorizontalWrapMode.Wrap; rn.verticalOverflow = VerticalWrapMode.Truncate; rn.resizeTextForBestFit = true; rn.resizeTextMaxSize = small ? 30 : 46; rn.resizeTextMinSize = 22;
        var rm = T(co.transform, MMeta(i), small ? 20 : 28, Mut, Semi); Place(rm.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(106, small ? -54 : -86), new Vector2(RowW - 300, small ? 24 : 34));
        var ch = Icon(co.transform, "chev", small ? 26 : 36, Mut); Place(ch.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-26, 0), new Vector2(small ? 26 : 36, small ? 26 : 36));
        if (i == 4)
        {   // KRIS 15:4x: PRACTICE must be easy to find → yellow edge, icon, chevron and name
            ri.color = Yel; ch.color = Yel; rn.color = Yel;
            var ce = Go("edge", co.transform, typeof(Image)); ce.GetComponent<Image>().color = Yel; ce.GetComponent<Image>().raycastTarget = false;
            var cer = (RectTransform)ce.transform; cer.anchorMin = Vector2.zero; cer.anchorMax = new Vector2(0, 1); cer.pivot = new Vector2(0, 0.5f); cer.offsetMin = new Vector2(0, 14); cer.offsetMax = new Vector2(6, -14);
        }
        if (lk != null)
        {
            var lp = Panel(co.transform, "Lock", In2, 6); var lt = T(lp.transform, lk, 24, Mut, Bold);
            var li = Icon(lp.transform, "lock", 22, Mut); Place(li.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(22, 22));
            Place(lt.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(42, 1), new Vector2(lt.preferredWidth + 4, 30));
            Place(lp.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-66, 0), new Vector2(42 + lt.preferredWidth + 14, 44));
        }
        return r;
    }

    const float RowW = 900f, RowH = 118f, LockH = 74f, CardH = 304f, RowGap = 10f;
    void SelectMode(int k, bool tap)
    {
        if (_modes == null) return;
        if (tap && k == 4) { OpenPractice(); return; }
        if (tap && k == 0) { OpenRaces(); return; }   // KRIS 12-30 01:03: one tap on RACE = maps by size   // KRIS 15:4x: one tap on PRACTICE = the all-maps grid
        if (tap && k == 3) { FriendsPanel.Show(); return; }   // t27: one tap on WITH FRIENDS = the online room screen
        if (tap && MLock(k) != null) { if (k == 5) OpenStub("events"); else Toast(LockMsg(k)); return; }   // t27: locked rows stay compact
        if (MLock(k) != null || k == 3) k = LobbyMode;
        if (tap && k == _modeSel) { FindMatch(); return; }   // second tap on the open card = go
        _modeSel = k;
        if (tap && MLock(k) == null) SaveMode(k);
        float y = 0f;
        foreach (int i in MOrder)
        {
            if (i >= _rows.Count) continue;
            bool on = i == k; var r = _rows[i];
            float h = on ? CardH : MLock(i) != null ? LockH : RowH;
            r.anchoredPosition = new Vector2(0, -y); r.sizeDelta = new Vector2(RowW, h);
            r.Find("ex").gameObject.SetActive(on); r.Find("co").gameObject.SetActive(!on);
            r.GetComponent<Image>().color = on ? Hex(0x1a2030, 0.98f) : MLock(i) != null ? Hex(0x141821, 0.82f) : Pan;
            y += h + RowGap;
        }
        var lk = MLock(k); bool ok = lk == null;
        _findImg.color = ok ? Yel : Hex(0x3a4152, 0.97f);
        _findIc.texture = Resources.Load<Texture2D>(ok ? "UI2/ic_search" : "UI2/ic_lock"); _findIc.color = ok ? Ink : Mut;
        _findT.text = !ok ? lk : k == 4 || k == 0 ? L("ALL MAPS", "ВСЕ КАРТЫ") : L("FIND MATCH", "НАЙТИ МАТЧ"); _findT.color = ok ? Ink : Mut;
        float tw = _findT.preferredWidth, total = 56 + 20 + tw;
        if (total > 520f) { _findT.fontSize = Mathf.Max(48, Mathf.FloorToInt(74 * (520f - 76f) / tw)); tw = _findT.preferredWidth; total = 76 + tw; }
        Place(_findIc.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(-total / 2f, 0), new Vector2(56, 56));
        Place(_findT.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(-total / 2f + 76, 4), new Vector2(tw + 10, 120));
    }

    /// small slide-in of the list (D6 will unify transitions)
    void ModesAnim()
    {
        if (_modes == null || !_modes.gameObject.activeSelf || _modesClosing) return;
        float a = Mathf.Clamp01((Time.unscaledTime - _modesT0) / 0.18f), e = 1f - (1f - a) * (1f - a);
        _modes.GetComponent<CanvasGroup>().alpha = e;
        _modeList.anchoredPosition = new Vector2(48 - 40f * (1f - e), -176);
        if (_partyT != null) { var you = _modes.Find("Party/S0/you") as RectTransform; if (you != null) you.GetComponent<RawImage>().texture = Ava(Mathf.Max(0, CharacterRunner.PlayerChoice)); }
    }
}
