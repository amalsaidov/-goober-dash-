using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// C3: live finish feed in the top-left of the race HUD ("1  senpai", "2  YOU", …) as racers cross the line.
/// C4: a "+10" coin popup rises above every racer that finishes (the human really gets the 10 coins).
public class FinishFeed : MonoBehaviour
{
    public const int FINISH_COINS = 10;
    static FinishFeed _inst;
    RectTransform _root;
    Font _font;
    readonly List<(RectTransform rt, float t)> _rows = new List<(RectTransform, float)>();

    public static void OnFinish(RacePlayer p, int place)
    {
        if (p == null || BotSim.Active) return;
        var ui = UIManager.Instance; if (ui == null) return;
        if (_inst == null) _inst = ui.gameObject.AddComponent<FinishFeed>();
        if (!_inst.Build()) return;
        string nm = p.isHuman ? ((LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian) ? "ТЫ" : "YOU") : PlayerNameTag.NameOf(p.transform);
        if (Opts.On("g_feed")) _inst.AddRow(place, nm, p.isHuman, p);   // S1: event feed can be switched off
        CoinPopup.Spawn(p.transform, FINISH_COINS, p.isHuman);
        if (p.isHuman) CoinHud.Add(FINISH_COINS);
    }

    public static void Clear()
    {
        if (_inst == null) return;
        foreach (var r in _inst._rows) if (r.rt) Destroy(r.rt.gameObject);
        _inst._rows.Clear();
        RacerCard.Close();
    }

    bool Build()
    {
        if (_root != null) return true;
        var ui = UIManager.Instance;
        if (ui == null || ui.hudRoot == null) return false;
        _font = ui.timerText != null ? ui.timerText.font : UIKit.Font();
        var go = new GameObject("FinishFeed", typeof(RectTransform));
        _root = (RectTransform)go.transform; _root.SetParent(ui.hudRoot.transform, false);
        _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(0, 1);
        _root.anchoredPosition = new Vector2(28, -112); _root.sizeDelta = new Vector2(340, 400);
        return true;
    }

    static readonly Color Gold = new Color(1f, 0.82f, 0.25f), Silver = new Color(0.85f, 0.88f, 0.95f), Bronze = new Color(0.86f, 0.55f, 0.32f);
    static readonly Color Pink = new Color(1f, 0.824f, 0.227f);   // Q2: your accent = C3e yellow

    void AddRow(int place, string name, bool human, RacePlayer who = null)
    {
        var row = new GameObject("Row" + place, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)row.transform; rt.SetParent(_root, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
        rt.sizeDelta = new Vector2(340, 46);
        rt.anchoredPosition = new Vector2(0, -(_rows.Count) * 52);
        var img = row.GetComponent<Image>(); img.sprite = UIKit.Round(); img.type = Image.Type.Sliced; img.raycastTarget = false;
        if (who != null)
        {   // U11: once you are no longer racing (finished / out) a row opens that racer's mini card
            img.raycastTarget = true;
            var b = row.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = img;
            b.onClick.AddListener(() => { if (who != null && !HumanRacing()) RacerCard.Show(who); });
        }
        img.color = human ? new Color(0.141f, 0.169f, 0.235f, 0.92f) : new Color(0.051f, 0.067f, 0.098f, 0.72f);
        if (human) { var hol = row.AddComponent<Outline>(); hol.effectColor = Pink; hol.effectDistance = new Vector2(2, -2); }
        // place chip
        var chip = new GameObject("Place", typeof(RectTransform), typeof(Image));
        var cr = (RectTransform)chip.transform; cr.SetParent(rt, false);
        cr.anchorMin = cr.anchorMax = new Vector2(0, 0.5f); cr.pivot = new Vector2(0, 0.5f); cr.anchoredPosition = new Vector2(4, 0); cr.sizeDelta = new Vector2(58, 38);
        var ci = chip.GetComponent<Image>(); ci.sprite = UIKit.Round(); ci.type = Image.Type.Sliced; ci.raycastTarget = false;
        ci.color = place == 1 ? Gold : place == 2 ? Silver : place == 3 ? Bronze : new Color(1, 1, 1, 0.18f);
        var pt = MakeText(cr, place + Suffix(place), 26, place <= 3 ? new Color(0.12f, 0.06f, 0.02f) : Color.white, TextAnchor.MiddleCenter);
        ((RectTransform)pt.transform).sizeDelta = new Vector2(52, 32);
        float nx = 68f;
        if (human)
        {   // U9: your framed avatar in your row
            var av = Customize.Avatar(rt, 34f, Customize.Portrait, Customize.FrameId, "Ava");
            av.anchorMin = av.anchorMax = new Vector2(0, 0.5f); av.pivot = new Vector2(0, 0.5f); av.anchoredPosition = new Vector2(70, 0);
            nx = 114f;
        }
        var nt = MakeText(rt, name, 28, Color.white, TextAnchor.MiddleLeft);
        var nr = (RectTransform)nt.transform; nr.anchorMin = nr.anchorMax = new Vector2(0, 0.5f); nr.pivot = new Vector2(0, 0.5f); nr.anchoredPosition = new Vector2(nx, 0); nr.sizeDelta = new Vector2(248 - nx, 36);
        var coin = MakeText(rt, "+" + FINISH_COINS, 24, Gold, TextAnchor.MiddleRight);
        var kr = (RectTransform)coin.transform; kr.anchorMin = kr.anchorMax = new Vector2(1, 0.5f); kr.pivot = new Vector2(1, 0.5f); kr.anchoredPosition = new Vector2(-12, 0); kr.sizeDelta = new Vector2(70, 32);
        _rows.Add((rt, 0f));
    }

    static bool HumanRacing()
    {
        foreach (var r in FindObjectsByType<RacePlayer>(FindObjectsSortMode.None))
            if (r.isHuman) return !r.hasFinished && r.gameObject.activeInHierarchy && r.enabled;
        return false;
    }

    static string Suffix(int n)
    {
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        if (ru) return "";
        int m = n % 100; if (m >= 11 && m <= 13) return "th";
        return (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
    }

    Text MakeText(RectTransform p, string s, int size, Color c, TextAnchor a)
    {
        var go = new GameObject("T", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(p, false);
        var t = go.GetComponent<Text>(); t.font = _font; t.text = s; t.fontSize = size; t.color = c; t.alignment = a;
        t.fontStyle = FontStyle.Italic; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.6f); sh.effectDistance = new Vector2(0, -2);
        return t;
    }

    void Update()
    {
        // slide-in from the left + small pop
        for (int i = 0; i < _rows.Count; i++)
        {
            var (rt, t) = _rows[i]; if (rt == null) continue;
            t += Time.unscaledDeltaTime; _rows[i] = (rt, t);
            float k = Mathf.Clamp01(t / 0.25f); float e = 1f - (1f - k) * (1f - k);
            rt.anchoredPosition = new Vector2(Mathf.Lerp(-320f, 0f, e), -i * 52);
        }
    }
}

/// World-space "+10 (coin)" that rises above a finishing racer and fades out.
public class CoinPopup : MonoBehaviour
{
    static Sprite _coin;
    TextMesh _tm, _sh; SpriteRenderer _sr; float _t; Transform _follow; Vector3 _off, _base; bool _hasBase;
    const float LIFE = 1.6f;

    public static void Spawn(Transform target, int coins, bool human)
    {
        if (target == null) return;
        var go = new GameObject("CoinPopup");
        var cp = go.AddComponent<CoinPopup>();
        cp._follow = target;
        float top = target.position.y + 1.6f;
        foreach (var r in target.GetComponentsInChildren<SpriteRenderer>()) if (r.enabled && r.sprite != null) { top = r.bounds.max.y; break; }
        cp._off = new Vector3(0f, top - target.position.y + 0.95f, -0.2f);
        var font = Resources.Load<Font>("Fonts/RussoOne");
        cp._sh = MakeTM(go.transform, font, "+" + coins, new Color(0.07f, 0.04f, 0.12f, 0.9f), new Vector3(0.04f, -0.04f, 0.01f), 499);
        cp._tm = MakeTM(go.transform, font, "+" + coins, human ? new Color(1f, 0.86f, 0.3f) : new Color(1f, 0.9f, 0.55f), Vector3.zero, 500);
        if (_coin == null)
        {
            var tex = Resources.Load<Texture2D>("UI/ic_coin");
            if (tex != null) _coin = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width / 0.5f);
        }
        if (_coin != null)
        {
            var c = new GameObject("coin"); c.transform.SetParent(go.transform, false); c.transform.localPosition = new Vector3(0.62f, 0.22f, 0f);
            cp._sr = c.AddComponent<SpriteRenderer>(); cp._sr.sprite = _coin; cp._sr.sortingOrder = 500;
        }
        go.transform.localScale = Vector3.one * (human ? 1.7f : 1.15f);
        go.transform.position = target.position + cp._off;
    }

    static TextMesh MakeTM(Transform p, Font f, string s, Color c, Vector3 lp, int order)
    {
        var g = new GameObject("t"); g.transform.SetParent(p, false); g.transform.localPosition = lp;
        var tm = g.AddComponent<TextMesh>();
        if (f != null) { tm.font = f; g.GetComponent<MeshRenderer>().sharedMaterial = f.material; }
        tm.text = s; tm.fontSize = 64; tm.characterSize = 0.07f; tm.anchor = TextAnchor.MiddleCenter; tm.color = c;
        g.GetComponent<MeshRenderer>().sortingOrder = order;
        return tm;
    }

    void Update()
    {
        _t += Time.deltaTime;
        float k = Mathf.Clamp01(_t / LIFE);
        float pop = _t < 0.18f ? Mathf.Lerp(0.3f, 1.2f, _t / 0.18f) : Mathf.Lerp(1.2f, 1f, Mathf.Clamp01((_t - 0.18f) / 0.15f));
        if (_follow != null && _follow.gameObject.activeInHierarchy) _base = _follow.position; else if (!_hasBase) _base = transform.position - _off;
        _hasBase = true;
        transform.position = _base + _off + Vector3.up * (1.2f * (1f - (1f - k) * (1f - k)));
        transform.GetChild(0).localScale = transform.GetChild(1).localScale = Vector3.one * pop;
        if (_sr) _sr.transform.localScale = Vector3.one * pop;
        float a = k > 0.65f ? Mathf.Clamp01((1f - k) / 0.35f) : 1f;
        SetA(_tm, a); SetA(_sh, a * 0.9f); if (_sr) { var c = _sr.color; c.a = a; _sr.color = c; }
        if (_t >= LIFE) Destroy(gameObject);
    }
    static void SetA(TextMesh t, float a) { if (t == null) return; var c = t.color; c.a = a; t.color = c; }
}
