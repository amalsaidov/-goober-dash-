using UnityEngine;
using UnityEngine.UI;

/// Outfit-colour shop row on the hero screen. Tap an owned colour to wear it; tap a locked one to buy it
/// with coins (a second tap confirms). Builds its own UI under this RectTransform.
public class SkinShop : MonoBehaviour
{
    Image[] _rim; Text[] _price; Text _hint;
    static Sprite Spr(string n)
    {
        var t = Resources.Load<Texture2D>("UI/" + n);
        return t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f) : null;
    }
    int _armed = -1; float _armedT;

    // design audit D074: tiles were ~118x96 u (35x25 pt on a phone) with a slanted colour swatch and a 17-px "150 c".
    // Now 140x150 u kit tiles (cut corners, yellow rim = wearing): the hero you have selected in that outfit, the outfit
    // name, and the price with a coin icon (or WEARING / OWNED). The preview follows hero changes on this screen.
    const float TW = 140f, TH = 150f, GAP = 10f;
    RawImage[] _prev; RectTransform[] _coin; Image[] _fill; int _prevHero = -1;
    static readonly Color RimOff = LobbyV2.Hex(0x3a4256), RimArm = new Color(1f, 0.62f, 0.2f), Gold = LobbyV2.Hex(0xffd23a);

    void Start()
    {
        int n = Skins.NAMES.Length;
        _rim = new Image[n]; _price = new Text[n]; _prev = new RawImage[n]; _coin = new RectTransform[n]; _fill = new Image[n];
        float total = n * TW + (n - 1) * GAP;
        var title = LocalizedText.Pair(Label(transform, "OUTFIT", 26, new Vector2(-total / 2f - 72f, 0f), new Vector2(130, 40)), "OUTFIT", "НАРЯД");
        title.color = LobbyV2.Txt; title.font = LobbyV2.HeavyI; title.fontStyle = FontStyle.Normal; title.alignment = TextAnchor.MiddleRight;
        title.rectTransform.sizeDelta = new Vector2(130, 40); title.rectTransform.anchoredPosition = new Vector2(-total / 2f - 12f - 65f, 0f);
        for (int i = 0; i < n; i++)
        {
            int k = i;
            var rim = LobbyV2.Panel(transform, "Skin" + i, RimOff, 12, true); _rim[i] = rim;
            var rt = (RectTransform)rim.transform; rt.sizeDelta = new Vector2(TW, TH);
            rt.anchoredPosition = new Vector2(-total / 2f + TW / 2f + i * (TW + GAP), 0);
            var fill = LobbyV2.Panel(rim.transform, "Fill", LobbyV2.Hex(0x121722, 0.97f), 10); _fill[i] = fill;
            LobbyV2.Stretch((RectTransform)fill.transform, 4, 4, 4, 4);
            var sw = LobbyV2.Go("Swatch", rim.transform, typeof(Image)).GetComponent<Image>(); sw.color = Skins.SWATCH[i]; sw.raycastTarget = false;
            LobbyV2.Place(sw.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -10), new Vector2(TW - 36, 6));
            var pv = LobbyV2.Go("Preview", rim.transform, typeof(RawImage)).GetComponent<RawImage>(); pv.raycastTarget = false; _prev[i] = pv;
            LobbyV2.Place(pv.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0, -98), new Vector2(100, 80));
            var nm = LobbyV2.T(rim.transform, Skins.NAMES[i], 20, LobbyV2.Txt, LobbyV2.HeavyI, TextAnchor.MiddleCenter);
            LobbyV2.Place(nm.gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(TW - 12, 24));
            var price = LobbyV2.T(rim.transform, "", 22, Gold, LobbyV2.Bold, TextAnchor.MiddleCenter); _price[i] = price;
            LobbyV2.Place(price.gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 18), new Vector2(TW - 12, 26));
            var ci = LobbyV2.Icon(rim.transform, "UI/ic_coin", 22, Color.white); _coin[i] = ci.rectTransform;
            ci.rectTransform.anchorMin = ci.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            rim.GetComponent<Button>().onClick.AddListener(() => Tap(k));
        }
        _hint = Label(transform, "", 22, new Vector2(0, -TH / 2f - 26f), new Vector2(total, 30)); _hint.color = LobbyV2.Mut; _hint.fontStyle = FontStyle.Normal; _hint.font = LobbyV2.Semi;
        Refresh();
    }

    /// the selected hero's idle frame in every outfit (recoloured once per hero+outfit, Skins caches them)
    void RefreshPreviews()
    {
        int hero = Mathf.Max(0, CharacterRunner.PlayerChoice);
        if (hero == _prevHero || _prev == null) return;
        _prevHero = hero;
        string set = CharacterRunner.SETS[hero % CharacterRunner.SETS.Length];
        for (int i = 0; i < _prev.Length; i++)
        {
            var tx = Skins.Load(set + "_idle_00", i); if (tx == null) tx = Skins.Load(set + "_idle", i);
            _prev[i].texture = tx;
            if (tx != null && tx.height > 0)
            {   // aspect-fit into 124x80, feet on the bottom of the box
                float ar = (float)tx.width / tx.height, h = 80f, w = h * ar; if (w > 124f) { w = 124f; h = w / ar; }
                _prev[i].rectTransform.sizeDelta = new Vector2(w, h);
            }
        }
    }

    static Text Label(Transform p, string s, int size, Vector2 pos, Vector2 sz)
    {
        var go = new GameObject("t", typeof(RectTransform), typeof(Text)); go.transform.SetParent(p, false);
        var rt = go.GetComponent<RectTransform>(); rt.anchoredPosition = pos; rt.sizeDelta = sz;
        var t = go.GetComponent<Text>(); t.font = UIKit.Font(); t.fontSize = size; t.text = s;
        t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.fontStyle = FontStyle.Italic;
        return t;
    }

    void Tap(int k)
    {
        if (Skins.Owned(k)) { Skins.Selected = k; Sfx.Play("click", 0.7f); _armed = -1; _hint.text = ""; Refresh(); return; }
        int price = Skins.PRICES[k];
        if (CoinHud.Coins < price)
        {
            _hint.text = LobbyV2.L("Need " + price + " coins (you have " + CoinHud.Coins + "). Collect coins on the maps!", "Нужно " + price + " монет (у тебя " + CoinHud.Coins + "). Собирай монеты на картах!");
            Sfx.Play("beep", 0.6f); _armed = -1; Refresh(); return;
        }
        if (_armed != k) { _armed = k; _armedT = 3f; _hint.text = LobbyV2.L("Tap again to buy " + Skins.NAMES[k] + " for " + price + " coins", "Нажми ещё раз — купить " + Skins.NAMES[k] + " за " + price + " монет"); Refresh(); return; }
        if (Skins.Buy(k)) { Skins.Selected = k; Sfx.Play("coin"); Sfx.Play("checkpoint", 0.7f); _hint.text = Skins.NAMES[k] + LobbyV2.L(" unlocked!", " открыт!"); }
        _armed = -1; Refresh();
    }

    void Update()
    {
        if (_prev != null && Mathf.Max(0, CharacterRunner.PlayerChoice) != _prevHero) RefreshPreviews();
        if (_armed >= 0 && (_armedT -= Time.unscaledDeltaTime) <= 0f) { _armed = -1; if (_hint) _hint.text = ""; Refresh(); }
    }

    void OnEnable() { if (_rim != null) Refresh(); }

    void Refresh()
    {
        int sel = Skins.Selected;
        RefreshPreviews();
        for (int i = 0; i < _rim.Length; i++)
        {
            bool own = Skins.Owned(i);
            _rim[i].color = i == sel ? Gold : (i == _armed ? RimArm : RimOff);
            _fill[i].color = i == sel ? LobbyV2.Hex(0x2a2614, 0.97f) : LobbyV2.Hex(0x121722, 0.97f);
            bool priced = !own && i != _armed;
            _price[i].text = i == sel ? LobbyV2.L("WEARING", "НАДЕТ") : own ? LobbyV2.L("OWNED", "ЕСТЬ") : i == _armed ? LobbyV2.L("BUY?", "КУПИТЬ?") : Skins.PRICES[i].ToString();
            _price[i].color = i == sel ? Gold : own ? LobbyV2.Mut : Gold;
            _price[i].fontSize = priced ? 24 : 18;
            _coin[i].gameObject.SetActive(priced);
            if (priced)
            {   // coin + number centred together
                float tw = _price[i].preferredWidth, cw = 22f + 6f, x0 = -(tw + cw) / 2f;
                _coin[i].anchoredPosition = new Vector2(x0 + 11f, 18f);
                _price[i].rectTransform.anchoredPosition = new Vector2(x0 + cw + tw / 2f, 18f);
            }
            else _price[i].rectTransform.anchoredPosition = new Vector2(0, 18f);
        }
        // the in-scene player (menu hero / race) picks the skin up on its next frame load
        var pl = GameObject.Find("Player");
        if (pl != null && pl.TryGetComponent<CharacterRunner>(out var cr)) cr.SetCharacter(CharacterRunner.PlayerChoice);
    }
}
