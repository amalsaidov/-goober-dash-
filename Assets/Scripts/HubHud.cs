using UnityEngine;
using UnityEngine.UI;

/// B5: big gold «КРАСАВЧИК!» / "AWESOME!" banner when a hub secret coin is found (same style as YOU QUALIFIED!).
public class HubHud : MonoBehaviour
{
    static HubHud _inst;
    GameObject _root;
    Text _banner, _sub;
    float _t = -1f;
    const float LIFE = 2.6f;

    public static void ShowSecret(int coins)
    {
        var ui = UIManager.Instance; if (ui == null) return;
        if (_inst == null) _inst = ui.gameObject.AddComponent<HubHud>();
        if (!_inst.Build()) return;
        var L = LocalizationManager.Instance;
        _inst._banner.text = L != null ? L.Get("hub.secret") : "AWESOME!";
        _inst._sub.text = string.Format(L != null ? L.Get("hub.secret.sub.fmt") : "SECRET FOUND  +{0} COINS", coins);
        _inst._root.SetActive(true);
        _inst._t = 0f;
    }

    void Update()
    {
        if (_t < 0f || _root == null) return;
        _t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(_t / 0.35f);
        float sc = k < 0.6f ? Mathf.Lerp(0.4f, 1.15f, k / 0.6f) : Mathf.Lerp(1.15f, 1f, (k - 0.6f) / 0.4f);
        _banner.transform.localScale = new Vector3(sc, sc, 1f);
        float a = _t > LIFE - 0.4f ? Mathf.Clamp01((LIFE - _t) / 0.4f) : 1f;
        SetAlpha(_banner, a); SetAlpha(_sub, a);
        if (_t >= LIFE) { _t = -1f; _root.SetActive(false); }
    }

    static void SetAlpha(Text t, float a) { var c = t.color; c.a = a; t.color = c; }

    bool Build()
    {
        if (_root != null) return true;
        var ui = UIManager.Instance;
        if (ui == null || ui.hudRoot == null) return false;
        Font font = ui.timerText != null ? ui.timerText.font : (ui.positionText != null ? ui.positionText.font : null);
        _root = new GameObject("HubSecret", typeof(RectTransform));
        var rrt = (RectTransform)_root.transform;
        rrt.SetParent(ui.hudRoot.transform, false);
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
        _banner = MakeText("SecretBanner", font, 96, new Color(1f, 0.84f, 0.30f), new Vector2(0f, -245f), new Vector2(1200, 120), 5, -9);
        _sub = MakeText("SecretSub", font, 36, new Color(0.96f, 0.92f, 0.79f), new Vector2(0f, -350f), new Vector2(1200, 50), 3, -4);
        _root.SetActive(false);
        return true;
    }

    Text MakeText(string name, Font font, int size, Color col, Vector2 pos, Vector2 box, float outline, float shadow)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(_root.transform, false);
        var t = go.AddComponent<Text>(); t.raycastTarget = false; t.font = font;
        t.fontSize = size; t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.color = col;
        var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0.11f, 0.06f, 0.19f, 1f); ol.effectDistance = new Vector2(outline, -outline);
        var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0.91f, 0.12f, 0.39f, 1f); sh.effectDistance = new Vector2(0, shadow);
        var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos; rt.sizeDelta = box;
        return t;
    }
}
