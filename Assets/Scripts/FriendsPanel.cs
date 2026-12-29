using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// KRIS 00:31 «поиграть с друзьями… непродуманное»: the FRIENDS screen is now a real online room (NetRoom).
/// CREATE ROOM → 6-char code + COPY LINK (live URL ?room=CODE, opening it joins) · or JOIN BY CODE.
/// In the room: who is in (hero + name, host badge), the host picks the map and presses START; empty places = bots.
/// (The old local-only friend codes did nothing over the network — removed.)
public class FriendsPanel : MonoBehaviour
{
    static FriendsPanel _inst;
    GameObject _root; RectTransform _left, _right; InputField _input; Text _hint, _busy; string _hintS = "";
    float _hintUntil;

    /// kept for the lobby badge (counts remembered friend codes of the old screen; none are added any more)
    public static List<string> Friends()
    {
        var s = PlayerPrefs.GetString("friends_v1", "");
        var l = new List<string>();
        foreach (var p in s.Split('|')) if (p.Length > 0) l.Add(p);
        return l;
    }

    public static void Show()
    {
        if (_inst == null)
        {
            var canvas = GameObject.Find("GameCanvas");
            if (canvas == null) return;
            _inst = new GameObject("FriendsPanel", typeof(RectTransform)).AddComponent<FriendsPanel>();
            _inst.transform.SetParent(canvas.transform, false);
            _inst.Build();
        }
        _inst.Refresh();
        PanelSkin.Apply(_inst.gameObject);
        if (MenuAnimator.Instance != null) MenuAnimator.Instance.PanelIn(_inst._root); else _inst._root.SetActive(true);   // U62 same transition
        _inst.transform.SetAsLastSibling();
        UIManager.Instance?.HideMainMenu();
    }
    public static void Hide()
    {
        if (_inst == null || !_inst._root.activeSelf) return;
        _inst._root.SetActive(false);
    }
    public static bool IsOpen => _inst != null && _inst._root.activeInHierarchy;

    void OnDestroy() { NetRoom.Changed -= OnNet; if (_inst == this) _inst = null; }
    void OnNet() { if (this != null && _root != null && _root.activeInHierarchy) Refresh(); }

    static bool Ru => LobbyV2.Ru;
    static string L(string en, string ru) => Ru ? ru : en;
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
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }
    static void Place(GameObject g, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        var r = RT(g); r.anchorMin = r.anchorMax = anchor; r.pivot = pivot ?? new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = size;
    }
    static void Fill(Text t) { var r = RT(t.gameObject); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static GameObject Btn(Transform p, string label, bool primary, Vector2 size, Action onClick, int maxFs = 34)
    {
        var b = UI("Btn_" + label, p, typeof(Image), typeof(Button));
        RT(b).sizeDelta = size;
        UIKit.StyleButton(b, primary);
        int fs = Mathf.Clamp(Mathf.FloorToInt((size.x - 28f) / (0.74f * Mathf.Max(1, label.Length))), 16, maxFs);
        Fill(Label(b.transform, label, fs, UIKit.Cream, TextAnchor.MiddleCenter));
        b.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); onClick(); });
        return b;
    }
    static Text Wrap(Transform p, string s, int size, Color c, Vector2 pos, Vector2 box)
    {
        var t = Label(p, s, size, c, TextAnchor.MiddleCenter);
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        Place(t.gameObject, new Vector2(0.5f, 1f), pos, box);
        return t;
    }

    Text _title;
    void Build()
    {
        var rt = RT(gameObject); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        _root = gameObject;
        gameObject.AddComponent<Image>().color = new Color(0.051f, 0.067f, 0.098f, 0.97f);   // the lobby must not show through

        _title = Label(transform, "", 64, UIKit.Cream, TextAnchor.MiddleCenter); UIKit.Title(_title);
        Place(_title.gameObject, new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(1300, 100));

        var back = Btn(transform, "BACK", false, new Vector2(200, 80), Close);
        Place(back, new Vector2(0, 1), new Vector2(40, -40), new Vector2(200, 80), new Vector2(0, 1));
        _backLbl = back.GetComponentInChildren<Text>();
        if (!(Application.absoluteURL ?? "").Contains("lobby=old"))
        {   // design audit D073: shared kit header (← leaves the room when in one)
            _title.gameObject.SetActive(false); back.SetActive(false);
            _head = LobbyV2.AttachHead(transform,
                () => NetRoom.State == NetRoom.St.Room ? L("IN A ROOM · ← LEAVES IT", "ТЫ В КОМНАТЕ · ← ВЫЙТИ") : L("ONLINE ROOM · BOTS FILL EMPTY PLACES", "ОНЛАЙН-КОМНАТА · ПУСТЫЕ МЕСТА — БОТЫ"),
                () => L("PLAY WITH FRIENDS", "ИГРАТЬ С ДРУЗЬЯМИ"), Close);
        }

        var card = UI("RoomCard", transform, typeof(Image));
        Place(card, new Vector2(0.5f, 0.5f), new Vector2(-420, -40), new Vector2(660, 660));
        UIKit.Rounded(card.GetComponent<Image>(), UIKit.Glass);
        _left = RT(card);

        var list = UI("PlayersCard", transform, typeof(Image));
        Place(list, new Vector2(0.5f, 0.5f), new Vector2(345, -40), new Vector2(760, 660));
        UIKit.Rounded(list.GetComponent<Image>(), UIKit.Glass);
        _right = RT(list);
        NetRoom.Changed += OnNet;
    }
    Text _backLbl; LobbyV2.KitHeadHost _head;

    void Close()
    {
        if (NetRoom.State != NetRoom.St.Off) NetRoom.Leave();
        if (MenuAnimator.Instance != null) MenuAnimator.Instance.PanelOut(_root); else _root.SetActive(false);
        UIManager.Instance?.ShowMainMenu();
    }

    void Hint(string s) { _hintS = s; _hintUntil = Time.unscaledTime + 4f; if (_hint) _hint.text = s; }

    void Update()
    {
        // the lobby builds/reveals pieces late (link opened right after loading) — the room screen stays on top
        if (transform.parent != null && transform.GetSiblingIndex() != transform.parent.childCount - 1 && !ResultsPanel.IsOpen) transform.SetAsLastSibling();
        if (_busy != null) _busy.text = L("Connecting", "Подключаемся") + new string('.', 1 + (int)(Time.unscaledTime * 2.5f) % 3);
        if (_hint != null && _hintS.Length > 0 && Time.unscaledTime > _hintUntil) { _hintS = ""; _hint.text = ""; }
    }

    static void Clear(RectTransform r) { for (int i = r.childCount - 1; i >= 0; i--) Destroy(r.GetChild(i).gameObject); }

    void Refresh()
    {
        if (_left == null) return;
        Clear(_left); Clear(_right); _busy = null; _hint = null; _input = null;
        var st = NetRoom.State;
        _title.text = L("PLAY WITH FRIENDS", "ИГРАТЬ С ДРУЗЬЯМИ");
        if (_backLbl != null) _backLbl.text = st == NetRoom.St.Room ? L("LEAVE", "ВЫЙТИ") : L("BACK", "НАЗАД");
        if (_head != null) _head.Relabel();
        if (st == NetRoom.St.Room) BuildRoom(); else if (st == NetRoom.St.Busy) BuildBusy(); else BuildEntry(st == NetRoom.St.Failed ? NetRoom.Error : "");
        BuildPlayers();
        PanelSkin.Apply(gameObject);
    }

    void BuildEntry(string err)
    {
        var tr = _left.transform;
        Wrap(tr, L("Make a room and send the link to your friends. Empty places are taken by bots.",
                   "Создай комнату и отправь ссылку друзьям. Свободные места займут боты."), 28, UIKit.Muted, new Vector2(0, -85), new Vector2(560, 110));
        var mk = Btn(tr, L("CREATE ROOM", "СОЗДАТЬ КОМНАТУ"), true, new Vector2(520, 116), () => { NetRoom.Create(); }, 40);
        Place(mk, new Vector2(0.5f, 1f), new Vector2(0, -230), new Vector2(520, 116));

        var or = Label(tr, L("OR JOIN BY CODE", "ИЛИ ВОЙДИ ПО КОДУ"), 28, UIKit.Muted, TextAnchor.MiddleCenter);
        Place(or.gameObject, new Vector2(0.5f, 1f), new Vector2(0, -360), new Vector2(560, 40));
        var inGo = UI("CodeInput", tr, typeof(Image), typeof(InputField));
        Place(inGo, new Vector2(0.5f, 1f), new Vector2(-95, -440), new Vector2(340, 88));
        UIKit.Rounded(inGo.GetComponent<Image>(), UIKit.Raised);
        var it = Label(inGo.transform, "", 46, Color.white, TextAnchor.MiddleCenter); Fill(it);
        var ph = Label(inGo.transform, "ABC123", 46, new Color(1, 1, 1, 0.22f), TextAnchor.MiddleCenter); Fill(ph);
        _input = inGo.GetComponent<InputField>(); _input.textComponent = it; _input.placeholder = ph; _input.characterLimit = 8;
        _input.characterValidation = InputField.CharacterValidation.Alphanumeric;
        _input.onValueChanged.AddListener(v => { var u = v.ToUpperInvariant(); if (u != v) _input.text = u; });
        var go = Btn(tr, L("JOIN", "ВОЙТИ"), false, new Vector2(190, 88), JoinTyped, 34);
        Place(go, new Vector2(0.5f, 1f), new Vector2(185, -440), new Vector2(190, 88));
        _hint = Wrap(tr, err, 26, new Color(1f, 0.55f, 0.5f), new Vector2(0, -555), new Vector2(580, 80));
        if (err.Length > 0) { _hintS = err; _hintUntil = Time.unscaledTime + 8f; }
    }

    void JoinTyped()
    {
        var c = (_input != null ? _input.text : "").Trim().ToUpperInvariant();
        if (c.Length < 6) { Hint(L("The room code has 6 letters/digits", "В коде комнаты 6 букв/цифр")); return; }
        NetRoom.Join(c);
    }

    void BuildBusy()
    {
        _busy = Label(_left.transform, "", 44, UIKit.Cream, TextAnchor.MiddleCenter);
        Place(_busy.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(560, 80));
        Wrap(_left.transform, L("Opening a room on the server", "Открываем комнату на сервере"), 26, UIKit.Muted, new Vector2(0, -400), new Vector2(560, 60));
    }

    void BuildRoom()
    {
        var tr = _left.transform;
        var l1 = Label(tr, L("ROOM CODE", "КОД КОМНАТЫ"), 28, UIKit.Muted, TextAnchor.MiddleCenter);
        Place(l1.gameObject, new Vector2(0.5f, 1f), new Vector2(0, -52), new Vector2(560, 40));
        var code = Label(tr, NetRoom.Code, 104, UIKit.Pink, TextAnchor.MiddleCenter); UIKit.Title(code); code.verticalOverflow = VerticalWrapMode.Overflow;
        Place(code.gameObject, new Vector2(0.5f, 1f), new Vector2(0, -132), new Vector2(600, 120));
        var cp = Btn(tr, L("COPY LINK", "СКОПИРОВАТЬ ССЫЛКУ"), false, new Vector2(460, 84), () =>
        {
            NetRoom.CopyText(NetRoom.Link);
            Hint(L("Link copied — send it to your friends", "Ссылка скопирована — отправь друзьям"));
        }, 30);
        Place(cp, new Vector2(0.5f, 1f), new Vector2(0, -240), new Vector2(460, 84));

        // map
        var ml = Label(tr, L("MAP", "КАРТА"), 26, UIKit.Muted, TextAnchor.MiddleCenter);
        Place(ml.gameObject, new Vector2(0.5f, 1f), new Vector2(0, -322), new Vector2(560, 36));
        var mt = Label(tr, MapName(NetRoom.MapTrial), 38, UIKit.Cream, TextAnchor.MiddleCenter);
        Place(mt.gameObject, new Vector2(0.5f, 1f), new Vector2(0, -372), new Vector2(400, 56));
        mt.horizontalOverflow = HorizontalWrapMode.Wrap; mt.resizeTextForBestFit = true; mt.resizeTextMinSize = 20; mt.resizeTextMaxSize = 38;
        if (NetRoom.IsHost)
        {
            var pv = Btn(tr, "<", false, new Vector2(84, 72), () => StepMap(-1), 40);
            Place(pv, new Vector2(0.5f, 1f), new Vector2(-250, -372), new Vector2(84, 72));
            var nx = Btn(tr, ">", false, new Vector2(84, 72), () => StepMap(1), 40);
            Place(nx, new Vector2(0.5f, 1f), new Vector2(250, -372), new Vector2(84, 72));
            var go = Btn(tr, L("START", "СТАРТ"), true, new Vector2(460, 116), StartPressed, 46);
            Place(go, new Vector2(0.5f, 1f), new Vector2(0, -490), new Vector2(460, 116));
        }
        else
            Wrap(tr, L("Waiting for the host to press START", "Ждём, пока хост нажмёт СТАРТ"), 30, UIKit.Cream, new Vector2(0, -490), new Vector2(580, 90));
        _hint = Wrap(tr, _hintS, 24, UIKit.Cream, new Vector2(0, -605), new Vector2(600, 50));
    }

    static string MapName(string id)
    {
        var lv = DefaultLevels.Trial(id);
        if (lv == null) return id;
        return Ru ? RoundPath.MapTitle(lv.name) : lv.name;
    }
    void StepMap(int d)
    {
        int i = Array.IndexOf(NetRoom.MAPS, NetRoom.MapTrial); if (i < 0) i = 0;
        NetRoom.SetMap(NetRoom.MAPS[((i + d) % NetRoom.MAPS.Length + NetRoom.MAPS.Length) % NetRoom.MAPS.Length]);
    }
    void StartPressed()
    {
        if (NetRoom.Members.Count < 2) { Hint(L("Nobody joined yet — send the link first", "Пока никто не зашёл — сначала отправь ссылку")); return; }
        NetRoom.StartRace();
    }

    static readonly Dictionary<int, Sprite> _faces = new Dictionary<int, Sprite>();
    static Sprite Face(int hero)
    {
        hero = Mathf.Abs(hero) % CharacterRunner.SETS.Length;
        if (_faces.TryGetValue(hero, out var s)) return s;
        var tex = Resources.Load<Texture2D>("Characters/" + CharacterRunner.SETS[hero] + "_idle");
        s = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f)) : null;
        _faces[hero] = s;
        return s;
    }

    void BuildPlayers()
    {
        var tr = _right.transform;
        bool room = NetRoom.State == NetRoom.St.Room;
        int n = room ? NetRoom.Members.Count : 0;
        var head = Label(tr, room ? L($"IN THE ROOM  {n} / {NetRoom.MAX}", $"В КОМНАТЕ  {n} / {NetRoom.MAX}") : L("FRIENDS IN THE ROOM", "ДРУЗЬЯ В КОМНАТЕ"), 30, UIKit.Muted, TextAnchor.MiddleLeft);
        Place(head.gameObject, new Vector2(0, 1), new Vector2(36, -50), new Vector2(640, 40), new Vector2(0, 0.5f));
        if (!room)
        {
            Wrap(tr, L("Create a room or enter a friend's code —\nthen everyone shows up here.", "Создай комнату или введи код друга —\nвсе, кто зашёл, появятся здесь."), 28, UIKit.Muted, new Vector2(0, -300), new Vector2(680, 120));
            return;
        }
        float y = -100f;
        foreach (var m in NetRoom.Members)
        {
            var row = UI("Row", tr, typeof(Image));
            Place(row, new Vector2(0.5f, 1f), new Vector2(0, y - 28), new Vector2(700, 54));
            UIKit.Rounded(row.GetComponent<Image>(), m.id == NetRoom.MyId ? new Color(0.22f, 0.20f, 0.12f, 1f) : UIKit.Raised);
            var f = UI("Face", row.transform, typeof(Image)); var fi = f.GetComponent<Image>();
            fi.sprite = Face(m.hero); fi.preserveAspect = true; fi.raycastTarget = false; if (fi.sprite == null) fi.color = new Color(0, 0, 0, 0);
            Place(f, new Vector2(0, 0), new Vector2(46, 2), new Vector2(62, 50), new Vector2(0.5f, 0f));
            var nm = Label(row.transform, m.name, 30, UIKit.Cream, TextAnchor.MiddleLeft);
            Place(nm.gameObject, new Vector2(0, 0.5f), new Vector2(96, 0), new Vector2(380, 50), new Vector2(0, 0.5f));
            string tag = (m.id == 0 ? L("HOST", "ХОСТ") : "") + (m.id == NetRoom.MyId ? (m.id == 0 ? " · " : "") + L("YOU", "ТЫ") : "");
            if (tag.Length > 0)
            {
                var tg = Label(row.transform, tag, 24, UIKit.Pink, TextAnchor.MiddleRight);
                Place(tg.gameObject, new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(220, 40), new Vector2(1, 0.5f));
            }
            y -= 60f;
        }
        if (n <= 3)
        {   // KRIS 12-29 20:5x: how to play together, right in the room
            var card = UI("HowTo", tr, typeof(Image));
            Place(card, new Vector2(0.5f, 1f), new Vector2(0, -425), new Vector2(700, 300));
            UIKit.Rounded(card.GetComponent<Image>(), new Color(1f, 1f, 1f, 0.05f)); card.GetComponent<Image>().raycastTarget = false;
            var ht = Label(card.transform, L("HOW TO PLAY TOGETHER", "КАК ИГРАТЬ ВДВОЁМ"), 30, UIKit.Pink, TextAnchor.MiddleLeft);
            Place(ht.gameObject, new Vector2(0, 1), new Vector2(28, -38), new Vector2(640, 44), new Vector2(0, 0.5f));
            var hb = Label(card.transform, L(
                "1. COPY LINK and send it to a friend\n2. The friend opens it and shows up here\n3. The host picks a map and presses START\nHits, shoves and items work on each other.\nThe host keeps the game open.",
                "1. СКОПИРОВАТЬ ССЫЛКУ и отправить другу\n2. Друг открывает её и появляется здесь\n3. Хост выбирает карту и жмёт СТАРТ\nУдары, толчки и предметы действуют друг на друга.\nХост не сворачивает игру."), 28, UIKit.Cream, TextAnchor.UpperLeft);
            hb.horizontalOverflow = HorizontalWrapMode.Wrap; hb.verticalOverflow = VerticalWrapMode.Overflow; hb.lineSpacing = 1.1f;
            Place(hb.gameObject, new Vector2(0, 1), new Vector2(28, -70), new Vector2(650, 220), new Vector2(0, 1f));
        }
        int bots = 32 - n;
        bool sandbox = NetRoom.MapTrial == "G" || NetRoom.MapTrial == "T";
        Wrap(tr, sandbox ? L("Only the players - no bots, no timer", "Только игроки - без ботов и таймера") : L($"+ {bots} bots fill the race (32 runners)", $"+ {bots} ботов дополнят забег (всего 32)"), 26, UIKit.Muted, new Vector2(0, -610), new Vector2(680, 50));
    }
}
