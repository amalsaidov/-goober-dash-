using UnityEngine;
using UnityEngine.UI;

/// Outfit-colour shop row on the hero screen. Tap an owned colour to wear it; tap a locked one to buy it
/// with coins (a second tap confirms). Builds its own UI under this RectTransform.
public class SkinShop : MonoBehaviour
{
    Image[] _rim; Text[] _price; Text _hint;
    int _armed = -1; float _armedT;

    void Start()
    {
        int n = Skins.NAMES.Length;
        _rim = new Image[n]; _price = new Text[n];
        float w = 118f, gap = 12f, total = n * w + (n - 1) * gap;
        var title = Label(transform, "OUTFIT", 24, new Vector2(-total / 2f - 80f, 8f), new Vector2(150, 40));
        title.color = UIKit.Cream;
        for (int i = 0; i < n; i++)
        {
            int k = i;
            var go = new GameObject("Skin" + i, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>(); rt.sizeDelta = new Vector2(w, 96);
            rt.anchoredPosition = new Vector2(-total / 2f + w / 2f + i * (w + gap), 0);
            var rim = go.GetComponent<Image>(); UIKit.Rounded(rim, UIKit.Raised); _rim[i] = rim;
            var fill = UIKit.Inset(go.transform, "Fill", UIKit.Glass, 4f); fill.raycastTarget = false;
            var sw = UIKit.Inset(go.transform, "Swatch", Skins.SWATCH[i], 0f); sw.raycastTarget = false;
            var srt = sw.rectTransform; srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 1f); srt.pivot = new Vector2(0.5f, 1f);
            srt.sizeDelta = new Vector2(w - 24, 34); srt.anchoredPosition = new Vector2(0, -10);
            var nm = Label(go.transform, Skins.NAMES[i], 17, new Vector2(0, -6), new Vector2(w, 24)); nm.color = UIKit.Cream;
            _price[i] = Label(go.transform, "", 17, new Vector2(0, -32), new Vector2(w, 24));
            go.GetComponent<Button>().onClick.AddListener(() => Tap(k));
        }
        _hint = Label(transform, "", 20, new Vector2(0, -70), new Vector2(total, 30)); _hint.color = UIKit.Muted;
        Refresh();
    }

    static Text Label(Transform p, string s, int size, Vector2 pos, Vector2 sz)
    {
        var go = new GameObject("t", typeof(RectTransform), typeof(Text)); go.transform.SetParent(p, false);
        var rt = go.GetComponent<RectTransform>(); rt.anchoredPosition = pos; rt.sizeDelta = sz;
        var t = go.GetComponent<Text>(); t.font = UIKit.Font(); t.fontSize = size; t.text = s;
        t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }

    void Tap(int k)
    {
        if (Skins.Owned(k)) { Skins.Selected = k; Sfx.Play("click", 0.7f); _armed = -1; _hint.text = ""; Refresh(); return; }
        int price = Skins.PRICES[k];
        if (CoinHud.Coins < price)
        {
            _hint.text = "Need " + price + " coins (you have " + CoinHud.Coins + "). Collect coins on the maps!";
            Sfx.Play("beep", 0.6f); _armed = -1; Refresh(); return;
        }
        if (_armed != k) { _armed = k; _armedT = 3f; _hint.text = "Tap again to buy " + Skins.NAMES[k] + " for " + price + " coins"; Refresh(); return; }
        if (Skins.Buy(k)) { Skins.Selected = k; Sfx.Play("coin"); Sfx.Play("checkpoint", 0.7f); _hint.text = Skins.NAMES[k] + " unlocked!"; }
        _armed = -1; Refresh();
    }

    void Update()
    {
        if (_armed >= 0 && (_armedT -= Time.unscaledDeltaTime) <= 0f) { _armed = -1; if (_hint) _hint.text = ""; Refresh(); }
    }

    void OnEnable() { if (_rim != null) Refresh(); }

    void Refresh()
    {
        int sel = Skins.Selected;
        for (int i = 0; i < _rim.Length; i++)
        {
            bool own = Skins.Owned(i);
            _rim[i].color = i == sel ? UIKit.Pink : (i == _armed ? new Color(1f, 0.8f, 0.25f) : UIKit.Raised);
            _price[i].text = i == sel ? "WEARING" : own ? "OWNED" : (i == _armed ? "BUY?" : Skins.PRICES[i] + " c");
            _price[i].color = own ? UIKit.Muted : new Color(1f, 0.82f, 0.3f);
        }
        // the in-scene player (menu hero / race) picks the skin up on its next frame load
        var pl = GameObject.Find("Player");
        if (pl != null && pl.TryGetComponent<CharacterRunner>(out var cr)) cr.SetCharacter(CharacterRunner.PlayerChoice);
    }
}
