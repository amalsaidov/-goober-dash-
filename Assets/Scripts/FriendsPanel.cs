using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// FRIENDS overlay (Brawl Stars-style social tab). Your own friend code, add a friend by code, friend list with INVITE.
/// Local-only for now (PlayerPrefs): presence/online invites need the online server (pending Kris's choice of backend).
/// Shape matches a future REST contract: GET /friends, POST /friends {code}, POST /party/invite {code}.
public class FriendsPanel : MonoBehaviour
{
    static FriendsPanel _inst;
    GameObject _root; RectTransform _list; InputField _input; Text _hint;
    const string KEY = "friends_v1", MYCODE = "friend_code";

    public static string MyCode
    {
        get
        {
            var c = PlayerPrefs.GetString(MYCODE, "");
            if (c.Length == 0)
            {
                const string A = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
                var r = new System.Random(Environment.TickCount ^ SystemInfo.deviceUniqueIdentifier.GetHashCode());
                for (int i = 0; i < 6; i++) c += A[r.Next(A.Length)];
                PlayerPrefs.SetString(MYCODE, c); PlayerPrefs.Save();
            }
            return c;
        }
    }
    public static List<string> Friends()
    {
        var s = PlayerPrefs.GetString(KEY, "");
        var l = new List<string>();
        foreach (var p in s.Split('|')) if (p.Length > 0) l.Add(p);
        return l;
    }
    static void SaveFriends(List<string> l) { PlayerPrefs.SetString(KEY, string.Join("|", l)); PlayerPrefs.Save(); }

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
        _inst.Populate();
        PanelSkin.Apply(_inst.gameObject);
        if (MenuAnimator.Instance != null) MenuAnimator.Instance.PanelIn(_inst._root); else _inst._root.SetActive(true);   // U62 same transition
        _inst.transform.SetAsLastSibling();
        UIManager.Instance?.HideMainMenu();
    }

    static RectTransform RT(GameObject g) => g.GetComponent<RectTransform>();
    static GameObject UI(string n, Transform p, params Type[] t)
    {
        var l = new List<Type> { typeof(RectTransform) }; l.AddRange(t);
        var g = new GameObject(n, l.ToArray()); g.transform.SetParent(p, false); return g;
    }
    // U53: RU for the static labels (live switch via LocalizedText pair mode)
    static readonly System.Collections.Generic.Dictionary<string, string> RU = new System.Collections.Generic.Dictionary<string, string> {
        { "FRIENDS", "ДРУЗЬЯ" },
        { "BACK", "НАЗАД" },
        { "YOUR FRIEND CODE", "ТВОЙ КОД ДРУГА" },
        { "COPY", "КОПИРОВАТЬ" },
        { "ADD A FRIEND BY CODE", "ДОБАВИТЬ ДРУГА ПО КОДУ" },
        { "ADD", "ДОБАВИТЬ" },
        { "MY FRIENDS", "МОИ ДРУЗЬЯ" },
        { "No friends yet. Share your code or add theirs.", "Пока никого. Поделись кодом\nили добавь код друга." },
        { "offline", "не в сети" },
        { "INVITE", "ПОЗВАТЬ" } };
    static string L(string en, string ru) => LobbyV2.Ru ? ru : en;
    static Text Label(Transform p, string s, int size, Color c, TextAnchor a)
    {
        var t = UI("T", p, typeof(Text)).GetComponent<Text>();
        t.font = UIKit.Font(); t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false; if (s != null && RU.TryGetValue(s, out var ru)) LocalizedText.Pair(t, s, ru);   // U53
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }
    static void Fill(Text t) { var r = RT(t.gameObject); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static GameObject Btn(Transform p, string label, bool primary, Vector2 size, Action onClick)
    {
        var b = UI("Btn_" + label, p, typeof(Image), typeof(Button));
        RT(b).sizeDelta = size;
        UIKit.StyleButton(b, primary);
        // U53: one font size that fits the longer of EN/RU (caps italic ≈ 0.78 em per glyph), so a live switch never overflows
        int chars = Mathf.Max(label.Length, RU.TryGetValue(label, out var rl) ? rl.Length : 0);
        int fs = Mathf.Clamp(Mathf.FloorToInt((size.x - 24f) / (0.78f * Mathf.Max(1, chars))), 16, 30);
        Fill(Label(b.transform, label, fs, UIKit.Cream, TextAnchor.MiddleCenter));
        b.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); onClick(); });
        return b;
    }

    void Build()
    {
        var rt = RT(gameObject); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        _root = gameObject;
        gameObject.AddComponent<Image>().color = UIKit.Scrim;

        var title = Label(transform, "FRIENDS", 72, UIKit.Cream, TextAnchor.MiddleCenter); UIKit.Title(title);
        var trt = RT(title.gameObject); trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f); trt.anchoredPosition = new Vector2(0, -95); trt.sizeDelta = new Vector2(1200, 100);

        var back = Btn(transform, "BACK", false, new Vector2(200, 80), () => { if (MenuAnimator.Instance != null) MenuAnimator.Instance.PanelOut(_root); else _root.SetActive(false); UIManager.Instance?.ShowMainMenu(); });
        var brt = RT(back); brt.anchorMin = brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 1); brt.anchoredPosition = new Vector2(40, -40);

        // left card: my code + add friend
        var card = UI("MyCard", transform, typeof(Image));
        var crt = RT(card); crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f); crt.anchoredPosition = new Vector2(-430, -40); crt.sizeDelta = new Vector2(640, 640);
        UIKit.Rounded(card.GetComponent<Image>(), UIKit.Glass);
        var l1 = Label(card.transform, "YOUR FRIEND CODE", 30, UIKit.Muted, TextAnchor.MiddleCenter); var l1r = RT(l1.gameObject); l1r.anchorMin = l1r.anchorMax = new Vector2(0.5f, 1); l1r.anchoredPosition = new Vector2(0, -60); l1r.sizeDelta = new Vector2(600, 40);
        var code = Label(card.transform, MyCode, 96, UIKit.Pink, TextAnchor.MiddleCenter); UIKit.Title(code); code.verticalOverflow = VerticalWrapMode.Overflow; code.horizontalOverflow = HorizontalWrapMode.Overflow; if (string.IsNullOrEmpty(code.text)) code.text = MyCode; var cr = RT(code.gameObject); cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 1); cr.anchoredPosition = new Vector2(0, -145); cr.sizeDelta = new Vector2(600, 110);
        var copy = Btn(card.transform, "COPY", false, new Vector2(240, 70), () => { GUIUtility.systemCopyBuffer = MyCode; Hint(L("Code copied: send it to a friend", "Код скопирован — отправь другу")); });
        var cpr = RT(copy); cpr.anchorMin = cpr.anchorMax = new Vector2(0.5f, 1); cpr.anchoredPosition = new Vector2(0, -250);

        var l2 = Label(card.transform, "ADD A FRIEND BY CODE", 30, UIKit.Muted, TextAnchor.MiddleCenter); var l2r = RT(l2.gameObject); l2r.anchorMin = l2r.anchorMax = new Vector2(0.5f, 1); l2r.anchoredPosition = new Vector2(0, -350); l2r.sizeDelta = new Vector2(600, 40);
        var inGo = UI("CodeInput", card.transform, typeof(Image), typeof(InputField));
        var irt = RT(inGo); irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 1); irt.anchoredPosition = new Vector2(-90, -430); irt.sizeDelta = new Vector2(360, 80);
        UIKit.Rounded(inGo.GetComponent<Image>(), UIKit.Raised);
        var it = Label(inGo.transform, "", 40, Color.white, TextAnchor.MiddleCenter); Fill(it);
        var ph = Label(inGo.transform, "ABC123", 40, new Color(1, 1, 1, 0.25f), TextAnchor.MiddleCenter); Fill(ph);
        _input = inGo.GetComponent<InputField>(); _input.textComponent = it; _input.placeholder = ph; _input.characterLimit = 6;
        _input.characterValidation = InputField.CharacterValidation.Alphanumeric;
        var add = Btn(card.transform, "ADD", true, new Vector2(180, 80), AddFriend);
        var art = RT(add); art.anchorMin = art.anchorMax = new Vector2(0.5f, 1); art.anchoredPosition = new Vector2(190, -430);
        _hint = Label(card.transform, "", 26, UIKit.Cream, TextAnchor.MiddleCenter); var hr = RT(_hint.gameObject); hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 1); hr.anchoredPosition = new Vector2(0, -520); hr.sizeDelta = new Vector2(600, 60);
        _hint.horizontalOverflow = HorizontalWrapMode.Wrap;

        // right: friend list
        var listBg = UI("ListCard", transform, typeof(Image));
        var lrt = RT(listBg); lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f); lrt.anchoredPosition = new Vector2(330, -40); lrt.sizeDelta = new Vector2(780, 640);
        UIKit.Rounded(listBg.GetComponent<Image>(), UIKit.Glass);
        var lt = Label(listBg.transform, "MY FRIENDS", 30, UIKit.Muted, TextAnchor.MiddleLeft); var ltr = RT(lt.gameObject); ltr.anchorMin = ltr.anchorMax = new Vector2(0, 1); ltr.pivot = new Vector2(0, 0.5f); ltr.anchoredPosition = new Vector2(36, -50); ltr.sizeDelta = new Vector2(600, 40);
        var lg = UI("List", listBg.transform, typeof(VerticalLayoutGroup));
        _list = RT(lg); _list.anchorMin = new Vector2(0, 0); _list.anchorMax = new Vector2(1, 1); _list.offsetMin = new Vector2(24, 24); _list.offsetMax = new Vector2(-24, -90);
        var vl = lg.GetComponent<VerticalLayoutGroup>(); vl.spacing = 14; vl.childAlignment = TextAnchor.UpperCenter; vl.childForceExpandHeight = false; vl.childControlHeight = false; vl.childControlWidth = true;
    }

    void Hint(string s) { if (_hint) _hint.text = s; }

    void AddFriend()
    {
        var c = (_input.text ?? "").Trim().ToUpperInvariant();
        if (c.Length != 6) { Hint(L("A friend code has 6 letters/digits", "В коде друга 6 букв/цифр")); return; }
        if (c == MyCode) { Hint(L("That's your own code :)", "Это твой собственный код :)")); return; }
        var l = Friends();
        if (l.Contains(c)) { Hint(L("Already in your friends", "Уже в друзьях")); return; }
        l.Add(c); SaveFriends(l); _input.text = ""; Hint(L("Added ", "Добавлен ") + c); Populate();
    }

    void Populate()
    {
        for (int i = _list.childCount - 1; i >= 0; i--) Destroy(_list.GetChild(i).gameObject);
        var l = Friends();
        if (l.Count == 0)
        {
            var e = Label(_list, "No friends yet. Share your code or add theirs.", 28, UIKit.Muted, TextAnchor.MiddleCenter);
            RT(e.gameObject).sizeDelta = new Vector2(700, 80); e.horizontalOverflow = HorizontalWrapMode.Wrap; e.resizeTextForBestFit = true; e.resizeTextMinSize = 16; e.resizeTextMaxSize = 28;   // U53: RU is longer
            return;
        }
        foreach (var f in l)
        {
            string code = f;
            var row = UI("Row_" + code, _list, typeof(Image));
            RT(row).sizeDelta = new Vector2(700, 96);
            UIKit.Rounded(row.GetComponent<Image>(), UIKit.Raised);
            var dot = UI("Dot", row.transform, typeof(Image)); var dr = RT(dot); dr.anchorMin = dr.anchorMax = new Vector2(0, 0.5f); dr.anchoredPosition = new Vector2(36, 0); dr.sizeDelta = new Vector2(18, 18);
            dot.GetComponent<Image>().sprite = UIKit.Round(); dot.GetComponent<Image>().color = new Color(0.55f, 0.55f, 0.6f);
            var n = Label(row.transform, code, 38, UIKit.Cream, TextAnchor.MiddleLeft); var nr = RT(n.gameObject); nr.anchorMin = nr.anchorMax = new Vector2(0, 0.5f); nr.pivot = new Vector2(0, 0.5f); nr.anchoredPosition = new Vector2(62, 10); nr.sizeDelta = new Vector2(300, 50);
            var st = Label(row.transform, "offline", 22, UIKit.Muted, TextAnchor.MiddleLeft); var sr = RT(st.gameObject); sr.anchorMin = sr.anchorMax = new Vector2(0, 0.5f); sr.pivot = new Vector2(0, 0.5f); sr.anchoredPosition = new Vector2(62, -22); sr.sizeDelta = new Vector2(300, 30);
            var inv = Btn(row.transform, "INVITE", true, new Vector2(170, 64), () => { _root.SetActive(false); UIManager.Instance?.ShowLobbyPanel(); });
            var ir = RT(inv); ir.anchorMin = ir.anchorMax = new Vector2(1, 0.5f); ir.pivot = new Vector2(1, 0.5f); ir.anchoredPosition = new Vector2(-110, 0);
            var del = Btn(row.transform, "X", false, new Vector2(76, 64), () => { var ll = Friends(); ll.Remove(code); SaveFriends(ll); Populate(); });
            var xr = RT(del); xr.anchorMin = xr.anchorMax = new Vector2(1, 0.5f); xr.pivot = new Vector2(1, 0.5f); xr.anchoredPosition = new Vector2(-20, 0);
        }
    }
}
