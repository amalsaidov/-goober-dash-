using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// KRIS 12-27 17:0x «сделай меню пока отдельное, чтобы я мог поиграть любую игру быстро и сразу с ботами или с друзьями
/// для теста». TEST button in the lobby (left column) / ?screen=test: one grid with EVERY map (trials A..W) and EVERY
/// super-round final. WITH BOTS: one tap = straight into that race (no hub, no roulette). WITH FRIENDS: a room opens at
/// once (code + COPY LINK), the host taps a map card to pick it and presses START. After the test race the game comes
/// back here instead of the lobby. Test launches ride on the same flags as the review links (TestLaunch.Extra mirrors
/// ?finaltest=1&final=… / ?nolobby=1), so nothing about the normal show changes.
public class TestMenu : MonoBehaviour
{
    static TestMenu _inst;
    GameObject _root; RectTransform _grid, _content; Text _hint; float _hintUntil;
    RectTransform _friendsBar; Text _fStatus, _fMap; Image _bTab, _fTab; Text _bTabT, _fTabT; GameObject _fStart, _fCopy;
    static bool _friends;
    /// true when the running race was started from this menu → ReturnToMainMenu opens it again
    public static bool ReturnHere;

    static readonly (string id, string en, string ru)[] MapTags = {
        ("H", "RACE · MAIN", "ЗАБЕГ · ГЛАВНАЯ"), ("F", "RACE", "ЗАБЕГ"), ("O", "RACE", "ЗАБЕГ"), ("L", "RACE", "ЗАБЕГ"),
        ("R", "RACE", "ЗАБЕГ"), ("S", "RACE", "ЗАБЕГ"), ("C", "BOULDER · NEW MAP SOON", "ВАЛУН · СКОРО НОВАЯ КАРТА"), ("M", "RACE · SNAKE", "ЗАБЕГ · ЗМЕЯ"),
        ("E", "CROWN BRAWL", "СХВАТКА ЗА КОРОНЫ"), ("A", "SHOW FINAL", "ФИНАЛ ШОУ"), ("K", "MECHANISMS", "МЕХАНИЗМЫ"),
        ("B", "OLD FORGE", "СТАРАЯ КУЗНИЦА"), ("W", "WALL-JUMP LAB", "ПОЛИГОН СТЕНЫ") };
    static readonly string[] FinalKeys = { "lava", "saw", "climb", "beat", "chain", "knock", "crown" };
    static readonly string[] FinalEn = { "LAVA CRATER", "SAW DODGE", "FIRST TO THE TOP", "BEAT FLOOR", "CHAINED DUOS", "KNOCK-OFF!", "CROWN" };
    static readonly string[] FinalRu = { "ЛАВА В КРАТЕРЕ", "ПИЛОРАМА", "КТО ПЕРВЫЙ НАВЕРХ", "ПОЛ ПО БИТЕ", "ЦЕПЬ НА ДВОИХ", "СБРОСЬ!", "КОРОНА" };
    static readonly Color[] FinalCol = {
        new Color(1f, 0.45f, 0.2f), new Color(0.75f, 0.8f, 0.9f), new Color(0.45f, 0.85f, 0.5f), new Color(0.95f, 0.4f, 0.85f),
        new Color(0.5f, 0.75f, 1f), new Color(1f, 0.35f, 0.35f), new Color(1f, 0.82f, 0.25f) };

    static string L(string en, string ru) => LobbyV2.L(en, ru);

    public static bool IsOpen => _inst != null && _inst._root.activeInHierarchy;

    public static void Show()
    {
        if (_inst == null)
        {
            var canvas = GameObject.Find("GameCanvas");
            if (canvas == null) return;
            _inst = new GameObject("TestMenu", typeof(RectTransform)).AddComponent<TestMenu>();
            _inst.transform.SetParent(canvas.transform, false);
            _inst.Build();
            NetRoom.Changed += _inst.OnNet;
        }
        ReturnHere = false;
        TestLaunch.Clear();
        _inst._root.SetActive(true);
        _inst.transform.SetAsLastSibling();
        _inst.Populate();
        _inst.RefreshFriends();
        UIManager.Instance?.HideMainMenu();
        Debug.Log("[TestMenu] open");
    }
    public static void Hide() { if (_inst != null) _inst._root.SetActive(false); }

    void OnDestroy() { NetRoom.Changed -= OnNet; if (_inst == this) _inst = null; }
    void OnNet() { if (this != null && _root != null && _root.activeInHierarchy) RefreshFriends(); }

    // ── build ───────────────────────────────────────────────────────────────────────────────────
    void Build()
    {
        var rt = (RectTransform)transform; LobbyV2.Stretch(rt);
        _root = gameObject;
        // own sorting layer above the lobby scene/video canvases (they would draw over a plain GameCanvas child)
        var cv = gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 40;
        gameObject.AddComponent<GraphicRaycaster>();
        var bg = gameObject.AddComponent<Image>(); bg.color = new Color(0.043f, 0.055f, 0.082f, 1f);

        // top bar: BACK · title · BOTS | FRIENDS
        var back = LobbyV2.Panel(transform, "Back", LobbyV2.Btn, 10, true);
        LobbyV2.Place(back.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -36), new Vector2(200, 84));
        var bt = LobbyV2.T(back.transform, L("‹  BACK", "‹  НАЗАД"), 32, LobbyV2.Txt, LobbyV2.Heavy, TextAnchor.MiddleCenter); LobbyV2.Stretch(bt.rectTransform);
        LobbyV2.Click(back.GetComponent<Button>(), () => { Hide(); UIManager.Instance?.ShowMainMenu(); });

        // KRIS 12-28 15:4x: this grid is the PRACTICE screen of the normal game (CHOOSE MODE → PRACTICE, lobby chip)
        var title = LobbyV2.T(transform, L("PRACTICE", "ТРЕНИРОВКА"), 60, LobbyV2.Yel, LobbyV2.Heavy, TextAnchor.MiddleLeft);
        float tw = Mathf.Min(title.preferredWidth + 8f, 460f);
        LobbyV2.Place(title.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(284, -30), new Vector2(tw, 96));
        var sub = LobbyV2.T(transform, L("all maps and finals · one tap = play", "все карты и финалы · тап = играть"), 28, LobbyV2.Mut, LobbyV2.Semi, TextAnchor.MiddleLeft);
        LobbyV2.Place(sub.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(284 + tw + 24, -52), new Vector2(520, 50));
        sub.horizontalOverflow = HorizontalWrapMode.Wrap; sub.verticalOverflow = VerticalWrapMode.Truncate; sub.resizeTextForBestFit = true; sub.resizeTextMinSize = 18; sub.resizeTextMaxSize = 28;

        var seg = LobbyV2.Panel(transform, "Seg", LobbyV2.Dark, 10);
        LobbyV2.Place(seg.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-48, -36), new Vector2(620, 84));
        _bTab = Tab(seg.transform, L("WITH BOTS", "С БОТАМИ"), 0, out _bTabT, () => SetFriends(false));
        _fTab = Tab(seg.transform, L("WITH FRIENDS", "С ДРУЗЬЯМИ"), 1, out _fTabT, () => SetFriends(true));

        // friends bar (room code · copy link · picked map · START)
        _friendsBar = (RectTransform)LobbyV2.Panel(transform, "FriendsBar", LobbyV2.Pan, 12).transform;
        LobbyV2.Place(_friendsBar.gameObject, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -140), new Vector2(1824, 96));
        _fStatus = LobbyV2.T(_friendsBar, "", 34, LobbyV2.Txt, LobbyV2.Heavy, TextAnchor.MiddleLeft);
        LobbyV2.Place(_fStatus.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(32, 0), new Vector2(560, 80));
        _fCopy = Button(_friendsBar, L("COPY LINK", "СКОПИРОВАТЬ ССЫЛКУ"), false, new Vector2(600, 0), new Vector2(360, 68), () =>
        {
            NetRoom.CopyText(NetRoom.Link); Hint(L("Link copied — send it to your friends", "Ссылка скопирована — отправь друзьям"));
        });
        _fMap = LobbyV2.T(_friendsBar, "", 30, LobbyV2.Mut, LobbyV2.Semi, TextAnchor.MiddleLeft);
        LobbyV2.Place(_fMap.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(1000, 0), new Vector2(520, 80));
        _fStart = Button(_friendsBar, L("START", "СТАРТ"), true, new Vector2(1824 - 32 - 260, 0), new Vector2(260, 68), StartFriends);

        // scrolling grid
        var view = LobbyV2.Go("View", transform, typeof(Image), typeof(Mask), typeof(ScrollRect));
        var vrt = (RectTransform)view.transform; vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = new Vector2(48, 24); vrt.offsetMax = new Vector2(-48, -140);
        view.GetComponent<Image>().color = new Color(1, 1, 1, 0.003f); view.GetComponent<Mask>().showMaskGraphic = false;
        _grid = vrt;
        var content = LobbyV2.Go("Content", view.transform, typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        _content = (RectTransform)content.transform; _content.anchorMin = new Vector2(0, 1); _content.anchorMax = new Vector2(1, 1); _content.pivot = new Vector2(0.5f, 1); _content.offsetMin = _content.offsetMax = Vector2.zero;
        var vl = content.GetComponent<VerticalLayoutGroup>(); vl.spacing = 14; vl.padding = new RectOffset(0, 0, 8, 24); vl.childForceExpandHeight = false; vl.childForceExpandWidth = true; vl.childControlHeight = true; vl.childControlWidth = true;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = view.GetComponent<ScrollRect>(); sr.content = _content; sr.horizontal = false; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40;

        _hint = LobbyV2.T(transform, "", 30, LobbyV2.Ink, LobbyV2.Heavy, TextAnchor.MiddleCenter);
        var hp = LobbyV2.Panel(_hint.transform.parent, "HintBg", LobbyV2.Yel, 10); hp.transform.SetSiblingIndex(_hint.transform.GetSiblingIndex());
        LobbyV2.Place(hp.gameObject, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(900, 72));
        _hint.transform.SetParent(hp.transform, false); LobbyV2.Stretch(_hint.rectTransform);
        hp.gameObject.SetActive(false);
    }

    Image Tab(Transform p, string s, int i, out Text label, Action a)
    {
        var t = LobbyV2.Panel(p, "Tab" + i, LobbyV2.Yel, 8, true);
        LobbyV2.Place(t.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8 + i * 302, 0), new Vector2(298, 68));
        label = LobbyV2.T(t.transform, s, 30, LobbyV2.Ink, LobbyV2.Heavy, TextAnchor.MiddleCenter); LobbyV2.Stretch(label.rectTransform);
        LobbyV2.Click(t.GetComponent<Button>(), a);
        return t;
    }
    GameObject Button(Transform p, string s, bool primary, Vector2 pos, Vector2 size, Action a)
    {
        var b = LobbyV2.Panel(p, "B_" + s, primary ? LobbyV2.Yel : LobbyV2.In2, 8, true);
        LobbyV2.Place(b.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), pos, size);
        var t = LobbyV2.T(b.transform, s, 30, primary ? LobbyV2.Ink : LobbyV2.Txt, LobbyV2.Heavy, TextAnchor.MiddleCenter); LobbyV2.Stretch(t.rectTransform);
        LobbyV2.Click(b.GetComponent<Button>(), a);
        return b.gameObject;
    }

    void Hint(string s)
    {
        _hint.text = s; _hint.transform.parent.gameObject.SetActive(true); _hintUntil = Time.unscaledTime + 2.6f;
    }
    void Update()
    {
        if (_hint != null && _hint.transform.parent.gameObject.activeSelf && Time.unscaledTime > _hintUntil) _hint.transform.parent.gameObject.SetActive(false);
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && _root.activeInHierarchy) { Hide(); UIManager.Instance?.ShowMainMenu(); }
    }

    // ── content ─────────────────────────────────────────────────────────────────────────────────
    readonly List<(Image frame, string id)> _mapCards = new List<(Image, string)>();
    readonly List<CanvasGroup> _finalCards = new List<CanvasGroup>();
    void Populate()
    {
        for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
        _mapCards.Clear(); _finalCards.Clear();
        // KRIS 15:4x part 2: the RING (first room of the dojo) — you alone, three training dummies, a floor ruler, four weapon pedestals
        Section(L("TRAINING", "ТРЕНИРОВКА"), L("you alone · no timer · hit the dummies", "ты один · без таймера · бей манекены"));
        var row0 = Grid(240);
        var ring = DefaultLevels.Trial(RING);
        if (ring != null)
        {
            var rc = Card(row0, L("RING", "РИНГ"), L("DUMMIES + WEAPONS", "МАНЕКЕНЫ + ОРУЖИЕ"), new Color(1f, 0.45f, 0.35f), out var rpic, out _);
            MapSelectPanel.DrawPreview(rpic, ring, new Vector2(272, 150), new Color(1f, 0.6f, 0.45f));
            LobbyV2.Click(rc, PickRing);
        }
        _mapNote = Section(L("MAPS", "КАРТЫ"), "");
        var row = Grid(240);
        foreach (var (id, en, ru) in MapTags)
        {
            var lv = DefaultLevels.Trial(id); if (lv == null) continue;
            string nm = LobbyV2.Ru ? RoundPath.MapTitle(lv.name) : lv.name;
            var card = Card(row, nm, L(en, ru) + "  ·  " + id, new Color(1f, 0.82f, 0.23f), out var pic, out var frame);
            MapSelectPanel.DrawPreview(pic, lv, new Vector2(272, 150), new Color(0.6f, 0.5f, 0.9f));
            string tid = id;
            LobbyV2.Click(card, () => PickMap(tid));
            _mapCards.Add((frame, id));
        }
        Section(L("SUPER-ROUND FINALS", "СУПЕР-ФИНАЛЫ"), L("you + 3 bots, straight in", "ты + 3 бота, сразу в финал"));
        var row2 = Grid(240);
        for (int i = 0; i < FinalKeys.Length; i++)
        {
            var card = Card(row2, LobbyV2.Ru ? FinalRu[i] : FinalEn[i], L("FINAL", "ФИНАЛ") + "  ·  " + FinalKeys[i], FinalCol[i], out var pic, out _);
            var tex = Resources.Load<Texture2D>("UI/final_" + FinalKeys[i]);
            if (tex != null) { var ri = LobbyV2.Go("Thumb", pic, typeof(RawImage)).GetComponent<RawImage>(); ri.texture = tex; ri.raycastTarget = false; LobbyV2.Stretch((RectTransform)ri.transform); }
            int k = i;
            LobbyV2.Click(card, () => PickFinal(k));
            _finalCards.Add(card.gameObject.AddComponent<CanvasGroup>());
        }
        _content.anchoredPosition = Vector2.zero;
    }

    Text _mapNote;
    Text Section(string title, string note)
    {
        var g = LobbyV2.Go("Sec", _content, typeof(LayoutElement)); g.GetComponent<LayoutElement>().preferredHeight = 56;
        var t = LobbyV2.T(g.transform, title, 36, LobbyV2.Txt, LobbyV2.Heavy, TextAnchor.MiddleLeft);
        LobbyV2.Place(t.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(600, 56));
        var n = LobbyV2.T(g.transform, note, 26, LobbyV2.Mut, LobbyV2.Semi, TextAnchor.MiddleLeft);
        LobbyV2.Place(n.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(t.preferredWidth + 28, -2), new Vector2(800, 56));
        return n;
    }
    /// as many 288-wide cards per row as the screen holds (wide phones get 7–8, 16:9 gets 6)
    int Cols()
    {
        Canvas.ForceUpdateCanvases();
        float w = _grid != null ? _grid.rect.width : 0f;
        return w > 300f ? Mathf.Clamp(Mathf.FloorToInt((w + 16f) / 304f), 3, 9) : 6;
    }
    Transform Grid(float cellH)
    {
        var g = LobbyV2.Go("Grid", _content, typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        var gl = g.GetComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(288, cellH); gl.spacing = new Vector2(16, 16);
        gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = Cols(); gl.childAlignment = TextAnchor.UpperLeft;
        g.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return g.transform;
    }
    Button Card(Transform p, string name, string tag, Color accent, out Transform pic, out Image frame)
    {
        frame = LobbyV2.Panel(p, "Card_" + name, new Color(1, 1, 1, 0.10f), 10, true);
        var fill = LobbyV2.Panel(frame.transform, "Fill", LobbyV2.Pan, 9); LobbyV2.Stretch((RectTransform)fill.transform, 3, 3, 3, 3);
        var pv = LobbyV2.Go("Pic", frame.transform, typeof(Image), typeof(Mask));
        var prt = (RectTransform)pv.transform; prt.anchorMin = new Vector2(0, 1); prt.anchorMax = new Vector2(1, 1); prt.pivot = new Vector2(0.5f, 1); prt.offsetMin = new Vector2(8, -158); prt.offsetMax = new Vector2(-8, -8);
        var pim = pv.GetComponent<Image>(); pim.color = new Color(0.05f, 0.07f, 0.16f, 1f); pim.raycastTarget = false;
        pic = pv.transform;
        var bar = LobbyV2.Go("Acc", frame.transform, typeof(Image)); var bi = bar.GetComponent<Image>(); bi.color = accent; bi.raycastTarget = false;
        var brt = (RectTransform)bar.transform; brt.anchorMin = new Vector2(0, 1); brt.anchorMax = new Vector2(1, 1); brt.pivot = new Vector2(0.5f, 1); brt.offsetMin = new Vector2(8, -162); brt.offsetMax = new Vector2(-8, -158);
        var nm = LobbyV2.T(frame.transform, name.ToUpperInvariant(), 26, LobbyV2.Txt, LobbyV2.Heavy, TextAnchor.MiddleLeft);
        var nrt = nm.rectTransform; nrt.anchorMin = new Vector2(0, 1); nrt.anchorMax = new Vector2(1, 1); nrt.pivot = new Vector2(0, 1); nrt.offsetMin = new Vector2(14, -206); nrt.offsetMax = new Vector2(-10, -168);
        nm.horizontalOverflow = HorizontalWrapMode.Wrap; nm.verticalOverflow = VerticalWrapMode.Truncate; nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 16; nm.resizeTextMaxSize = 26;
        var tg = LobbyV2.T(frame.transform, tag, 20, accent, LobbyV2.Bold, TextAnchor.MiddleLeft);
        var trt = tg.rectTransform; trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0, 1); trt.offsetMin = new Vector2(14, -234); trt.offsetMax = new Vector2(-10, -204);
        tg.horizontalOverflow = HorizontalWrapMode.Wrap; tg.verticalOverflow = VerticalWrapMode.Truncate; tg.resizeTextForBestFit = true; tg.resizeTextMinSize = 12; tg.resizeTextMaxSize = 20;
        return frame.GetComponent<Button>();
    }

    // ── actions ─────────────────────────────────────────────────────────────────────────────────
    public const string RING = "G";
    void PickRing()
    {
        if (_friends) { Hint(L("The ring is solo for now — switch to WITH BOTS", "Ринг пока только один — переключи «С БОТАМИ»")); return; }
        Debug.Log("[TestMenu] ring");
        TestLaunch.Set("nolobby=1");
        ReturnHere = true;
        RaceManager.Mode = RaceManager.MatchMode.Training;   // the human alone, no timer (ReturnToMainMenu resets the mode)
        DefaultLevels.PickedTrial = RING;
        Hide();
        MainMenuManager.QuickRace();
    }
    void PickMap(string id)
    {
        if (_friends)
        {
            if (!NetRoom.IsHost) { Hint(L("Wait for the room to open", "Подожди, комната открывается")); return; }
            NetRoom.SetMap(id); RefreshFriends(); return;
        }
        Debug.Log("[TestMenu] map " + id);
        TestLaunch.Set("nolobby=1");
        ReturnHere = true;
        DefaultLevels.PickedTrial = id;
        Hide();
        MainMenuManager.QuickRace();
    }
    void PickFinal(int k)
    {
        if (_friends) { Hint(L("Finals: with bots for now — switch to WITH BOTS", "Финалы пока только с ботами — переключи «С БОТАМИ»")); return; }
        Debug.Log("[TestMenu] final " + FinalKeys[k]);
        TestLaunch.Set("finaltest=1&final=" + FinalKeys[k]);
        ReturnHere = true;
        DefaultLevels.PickedTrial = null;
        Hide();
        MainMenuManager.QuickRace();
    }
    void StartFriends()
    {
        if (!NetRoom.IsHost) { Hint(L("Wait for the room to open", "Подожди, комната открывается")); return; }
        if (NetRoom.Members.Count < 2) { Hint(L("Nobody joined yet — send the link first", "Пока никто не зашёл — сначала отправь ссылку")); return; }
        ReturnHere = true;
        Hide();
        NetRoom.StartRace();
    }

    void SetFriends(bool on)
    {
        _friends = on;
        if (on && NetRoom.State != NetRoom.St.Busy && NetRoom.State != NetRoom.St.Room) NetRoom.Create();
        RefreshFriends();
    }

    void RefreshFriends()
    {
        if (_bTab == null) return;
        _bTab.color = _friends ? new Color(0, 0, 0, 0) : LobbyV2.Yel; _bTabT.color = _friends ? LobbyV2.Mut : LobbyV2.Ink;
        _fTab.color = _friends ? LobbyV2.Yel : new Color(0, 0, 0, 0); _fTabT.color = _friends ? LobbyV2.Ink : LobbyV2.Mut;
        _friendsBar.gameObject.SetActive(_friends);
        _grid.offsetMax = new Vector2(-48, _friends ? -250 : -140);
        foreach (var cg in _finalCards) if (cg != null) cg.alpha = _friends ? 0.35f : 1f;
        bool room = NetRoom.InRoom;
        foreach (var (frame, id) in _mapCards)
            if (frame != null) frame.color = _friends && room && id == NetRoom.MapTrial ? LobbyV2.Yel : new Color(1, 1, 1, 0.10f);
        if (_mapNote != null) _mapNote.text = _friends ? L("tap = the room's map, then START", "тап = карта комнаты, потом СТАРТ") : L("one tap = race with bots", "тап = забег с ботами");
        if (!_friends) return;
        var st = NetRoom.State;
        _fStatus.text = st == NetRoom.St.Room ? L("ROOM ", "КОМНАТА ") + NetRoom.Code + "   ·   " + NetRoom.Members.Count + "/" + NetRoom.MAX
                      : st == NetRoom.St.Failed ? L("No connection — tap WITH FRIENDS again", "Нет связи — нажми «С ДРУЗЬЯМИ» ещё раз")
                      : L("Opening a room…", "Открываем комнату…");
        _fStatus.color = st == NetRoom.St.Room ? LobbyV2.Yel : LobbyV2.Txt;
        _fCopy.SetActive(room);
        _fStart.SetActive(room && NetRoom.IsHost);
        var lv = room ? DefaultLevels.Trial(NetRoom.MapTrial) : null;
        _fMap.text = !room ? "" : NetRoom.IsHost ? L("Map: ", "Карта: ") + (lv != null ? (LobbyV2.Ru ? RoundPath.MapTitle(lv.name) : lv.name) : NetRoom.MapTrial) + L("  · tap a card", "  · тапни карточку")
                                                 : L("The host picks the map", "Карту выбирает хозяин");
    }
}

/// Test-menu launch flags: the same switches the review links use (?finaltest=1, ?final=…, ?nolobby=1), set from the menu.
public static class TestLaunch
{
    public static string Extra = "";
    public static bool Active => Extra.Length > 0;
    public static void Set(string flags) { Extra = flags ?? ""; }
    public static void Clear() { Extra = ""; }
    /// page URL or the test menu's flags contain s
    public static bool Has(string s) => (Application.absoluteURL ?? "").Contains(s) || Extra.Contains(s);
    /// page URL + the test menu's flags, for parsers that read several switches
    public static string Url => (Application.absoluteURL ?? "") + "&" + Extra;
}
