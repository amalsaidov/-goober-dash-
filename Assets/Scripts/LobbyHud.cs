using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Brawl Stars-style lobby extras on the main menu (Kris 2026-12-22): a left column of round social buttons
/// (FRIENDS with a count badge, SHOP), a mode/map card above PLAY, and party slots on BOTH sides of the hero.
/// Built at runtime onto the existing MainMenuPanel so SceneSetup's layout stays the single source of the base menu.
public class LobbyHud : MonoBehaviour
{
    Text _friendsBadge, _modeMap; GameObject _badgeGo;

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
        // left column
        Round("LH_Friends", "FRIENDS", "UI/ic_multi", new Vector2(70, -250), () => FriendsPanel.Show(), out var fb);
        Round("LH_Shop", "SHOP", "UI/ic_heroes", new Vector2(70, -430), () => UIManager.Instance?.ShowCharSelect(), out _);
        _badgeGo = fb;

        // mode / map card above PLAY
        var card = UI("LH_Mode", transform, typeof(Image), typeof(Button));
        var crt = RT(card); crt.anchorMin = crt.anchorMax = new Vector2(1, 0); crt.pivot = new Vector2(1, 0); crt.anchoredPosition = new Vector2(-30, 168); crt.sizeDelta = new Vector2(460, 118);
        UIKit.Rounded(card.GetComponent<Image>(), new Color(0.06f, 0.03f, 0.12f, 0.86f));
        var ol = card.AddComponent<Outline>(); ol.effectColor = new Color(1f, 0.82f, 0.25f, 0.9f); ol.effectDistance = new Vector2(2, -2);
        var m1 = Label(card.transform, "RACE  ·  8 PLAYERS", 26, new Color(1f, 0.82f, 0.25f), TextAnchor.MiddleLeft);
        var m1r = RT(m1.gameObject); m1r.anchorMin = m1r.anchorMax = new Vector2(0, 0.5f); m1r.pivot = new Vector2(0, 0.5f); m1r.anchoredPosition = new Vector2(26, 24); m1r.sizeDelta = new Vector2(420, 36);
        _modeMap = Label(card.transform, "", 34, UIKit.Cream, TextAnchor.MiddleLeft);
        var m2r = RT(_modeMap.gameObject); m2r.anchorMin = m2r.anchorMax = new Vector2(0, 0.5f); m2r.pivot = new Vector2(0, 0.5f); m2r.anchoredPosition = new Vector2(26, -20); m2r.sizeDelta = new Vector2(420, 44);
        var chg = Label(card.transform, "CHANGE", 22, UIKit.Muted, TextAnchor.MiddleRight);
        var chr = RT(chg.gameObject); chr.anchorMin = chr.anchorMax = new Vector2(1, 0.5f); chr.pivot = new Vector2(1, 0.5f); chr.anchoredPosition = new Vector2(-22, -20); chr.sizeDelta = new Vector2(140, 30);
        card.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); MapSelectPanel.Show(); });
        card.AddComponent<ButtonHover>();
        Refresh();
    }

    void OnEnable() { if (_modeMap != null) Refresh(); }

    void Refresh()
    {
        var cur = CustomMapRace.Current;
        _modeMap.text = (cur != null ? cur.name : "Choose a map").ToUpperInvariant();
        int n = FriendsPanel.Friends().Count;
        if (_badgeGo != null) _badgeGo.SetActive(n > 0);
        if (_friendsBadge != null) _friendsBadge.text = n.ToString();
    }

    void Round(string name, string label, string icon, Vector2 pos, Action onClick, out GameObject badge)
    {
        var b = UI(name, transform, typeof(Image), typeof(Button));
        var r = RT(b); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(pos.x + 60, pos.y); r.sizeDelta = new Vector2(124, 124);
        var img = b.GetComponent<Image>(); img.sprite = UIKit.Round(); img.color = new Color(0.06f, 0.03f, 0.12f, 0.86f);
        var ol = b.AddComponent<Outline>(); ol.effectColor = new Color(233 / 255f, 30 / 255f, 99 / 255f, 0.95f); ol.effectDistance = new Vector2(3, -3);
        var ic = UI("ic", b.transform, typeof(RawImage)); var ir = RT(ic); ir.sizeDelta = new Vector2(66, 66); ir.anchoredPosition = new Vector2(0, 6);
        ic.GetComponent<RawImage>().texture = Resources.Load<Texture2D>(icon); ic.GetComponent<RawImage>().raycastTarget = false;
        var t = Label(b.transform, label, 24, Color.white, TextAnchor.MiddleCenter);
        var tr = RT(t.gameObject); tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0); tr.anchoredPosition = new Vector2(0, -22); tr.sizeDelta = new Vector2(200, 34);
        var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(0, -2);
        b.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); onClick(); });
        b.AddComponent<ButtonHover>();
        // count badge (top-right)
        badge = UI("Badge", b.transform, typeof(Image)); var br = RT(badge); br.anchorMin = br.anchorMax = new Vector2(1, 1); br.anchoredPosition = new Vector2(-14, -14); br.sizeDelta = new Vector2(40, 40);
        badge.GetComponent<Image>().sprite = UIKit.Round(); badge.GetComponent<Image>().color = new Color(233 / 255f, 30 / 255f, 99 / 255f);
        var bt = Label(badge.transform, "0", 22, Color.white, TextAnchor.MiddleCenter); var btr = RT(bt.gameObject); btr.anchorMin = Vector2.zero; btr.anchorMax = Vector2.one; btr.offsetMin = btr.offsetMax = Vector2.zero;
        if (name == "LH_Friends") _friendsBadge = bt; else badge.SetActive(false);
    }
}
