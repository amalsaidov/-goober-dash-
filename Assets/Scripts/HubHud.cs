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
        var L = LocalizationManager.Instance;
        ShowBanner(L != null ? L.Get("hub.secret") : "AWESOME!",
                   string.Format(L != null ? L.Get("hub.secret.sub.fmt") : "SECRET FOUND  +{0} COINS", coins));
    }

    /// same gold banner with any text (U55 tutorial reward)
    public static void ShowBanner(string big, string sub)
    {
        var ui = UIManager.Instance; if (ui == null) return;
        if (_inst == null) _inst = ui.gameObject.AddComponent<HubHud>();
        if (!_inst.Build()) return;
        _inst._banner.text = big; _inst._sub.text = sub;
        _inst._root.SetActive(true); _inst._root.transform.SetAsLastSibling();
        _inst._t = 0f;
    }

    // ── TEMP (Kris 00:37): «FORCE START (временно)» in the hub — remove together with RaceManager.ForceStart ──
    GameObject _force;
    public static void ShowForceStart(System.Action onClick)
    {
        var ui = UIManager.Instance; if (ui == null || ui.hudRoot == null) return;
        if (_inst == null) _inst = ui.gameObject.AddComponent<HubHud>();
        var h = _inst;
        if (h._force == null)
        {
            Font font = ui.timerText != null ? ui.timerText.font : (ui.positionText != null ? ui.positionText.font : null);
            h._force = new GameObject("TempForceStart", typeof(RectTransform));
            var rt = (RectTransform)h._force.transform;
            rt.SetParent(ui.hudRoot.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-30f, 120f); rt.sizeDelta = new Vector2(330, 84);
            var img = h._force.AddComponent<Image>(); img.color = new Color(0.090f, 0.110f, 0.157f, 0.90f);   // review2 #106: secondary style like LEAVE
            var ol = h._force.AddComponent<Outline>(); ol.effectColor = new Color(1f, 1f, 1f, 0.22f); ol.effectDistance = new Vector2(3, -3);
            var tgo = new GameObject("Label", typeof(RectTransform));
            tgo.transform.SetParent(h._force.transform, false);
            var trt = (RectTransform)tgo.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            var t = tgo.AddComponent<Text>(); t.font = font; t.raycastTarget = false;
            t.fontSize = 30; t.alignment = TextAnchor.MiddleCenter; t.lineSpacing = 0.9f;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.color = new Color(0.96f, 0.92f, 0.79f);
            h._force.AddComponent<Button>().targetGraphic = img;
        }
        {   // review2 #106: «СТАРТ СЕЙЧАС» / «START NOW» (no debug wording), language re-read every show
            var lbl = h._force.GetComponentInChildren<Text>();
            bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
            if (lbl != null) lbl.text = ru ? "СТАРТ СЕЙЧАС" : "START NOW";
        }
        var btn = h._force.GetComponent<Button>();
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() => { Sfx.Play("beep", 0.4f); HideForceStart(); onClick?.Invoke(); });
        h._force.transform.SetAsLastSibling();
        h._force.SetActive(true);
    }

    public static void HideForceStart() { if (_inst != null && _inst._force != null) _inst._force.SetActive(false); }

    // ── U22 hub matchmaking header: ETA line + avatars popping in under the PLAYERS chip, LEAVE button ──
    GameObject _hdr, _leave; Text _eta; RectTransform _avRow; int _avCount; Text _more;
    readonly System.Collections.Generic.List<(RectTransform rt, float t0)> _pops = new System.Collections.Generic.List<(RectTransform, float)>();
    const int AV_MAX = 10; const float AV = 46f;

    static HubHud Inst() { var ui = UIManager.Instance; if (ui == null || ui.hudRoot == null) return null; if (_inst == null) _inst = ui.gameObject.AddComponent<HubHud>(); return _inst; }

    public static void HeaderBegin(System.Action onLeave)
    {
        var h = Inst(); if (h == null) return;
        h.BuildHeader();
        for (int i = h._avRow.childCount - 1; i >= 0; i--) Destroy(h._avRow.GetChild(i).gameObject);
        h._pops.Clear(); h._avCount = 0; h._more = null;
        h._eta.text = "";
        h._hdr.SetActive(true);
        var btn = h._leave.GetComponent<Button>();
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() => { Sfx.Play("click"); onLeave?.Invoke(); });
        h._leave.SetActive(true);
        h._leave.transform.SetAsLastSibling();
    }

    /// seconds = estimated time until the race starts (≤0 = hide the line).
    public static void HeaderEta(float seconds)
    {
        if (_inst == null || _inst._eta == null) return;
        var L = LocalizationManager.Instance;
        _inst._eta.text = seconds > 0.5f ? string.Format(L != null ? L.Get("hub.eta.fmt") : "start in ~{0} s", Mathf.CeilToInt(seconds)) : "";
    }

    public static void HeaderJoined(int hero)
    {
        var h = _inst; if (h == null || h._avRow == null) return;
        h._avCount++;
        if (h._avCount > AV_MAX)
        {   // the row is full: a "+N" counter after the last avatar
            if (h._more == null) { h._more = h.Txt(h._avRow, "More", 26, new Color(0.96f, 0.92f, 0.79f), new Vector2(AV_MAX * (AV + 6f) + 26f, 0f), new Vector2(80, AV)); h._more.alignment = TextAnchor.MiddleLeft; }
            h._more.text = "+" + (h._avCount - AV_MAX);
            h.LayoutRow(); return;
        }
        var d = new GameObject("Av", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)d.transform; rt.SetParent(h._avRow, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2((h._avCount - 1) * (AV + 6f), 0f); rt.sizeDelta = new Vector2(AV, AV);
        var im = d.GetComponent<Image>(); im.raycastTarget = false; im.color = new Color(0.141f, 0.169f, 0.235f, 0.95f);
        var tex = Resources.Load<Texture2D>("UI/circle_mask");
        if (tex != null) im.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        var ol = d.AddComponent<Outline>(); ol.effectColor = new Color(1f, 0.824f, 0.227f, 0.9f); ol.effectDistance = new Vector2(2, -2);
        var pg = new GameObject("P", typeof(RectTransform), typeof(RawImage));
        var prt = (RectTransform)pg.transform; prt.SetParent(rt, false);
        var sets = CharacterRunner.SETS; var ptex = Resources.Load<Texture2D>("Characters/" + sets[Mathf.Abs(hero) % sets.Length] + "_0");
        var raw = pg.GetComponent<RawImage>(); raw.raycastTarget = false; raw.texture = ptex;
        if (ptex != null) { ptex.filterMode = FilterMode.Point; float ar = (float)ptex.width / Mathf.Max(1, ptex.height); prt.sizeDelta = new Vector2(AV * 0.95f * ar, AV * 0.95f); }
        prt.anchoredPosition = new Vector2(0f, 1f);
        rt.localScale = Vector3.zero;
        h._pops.Add((rt, Time.unscaledTime));
        h.LayoutRow();
    }

    public static void HeaderHide()
    {
        if (_inst == null) return;
        if (_inst._hdr != null) _inst._hdr.SetActive(false);
        if (_inst._leave != null) _inst._leave.SetActive(false);
    }

    void LayoutRow()
    {   // keep the row centred under the chip
        int n = Mathf.Min(_avCount, AV_MAX);
        float w = n * (AV + 6f) - 6f + (_more != null ? 70f : 0f);
        _avRow.anchoredPosition = new Vector2(-w * 0.5f, _avRow.anchoredPosition.y);
    }

    Text Txt(Transform parent, string name, int size, Color col, Vector2 pos, Vector2 box)
    {
        var ui = UIManager.Instance;
        Font font = ui.timerText != null ? ui.timerText.font : (ui.positionText != null ? ui.positionText.font : null);
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>(); t.raycastTarget = false; t.font = font; t.fontSize = size; t.color = col;
        t.alignment = TextAnchor.MiddleCenter; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0.063f, 0.075f, 0.102f, 0.95f); ol.effectDistance = new Vector2(2, -2);
        var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = box;
        return t;
    }

    void BuildHeader()
    {
        if (_hdr != null) return;
        var ui = UIManager.Instance;
        Font font = ui.timerText != null ? ui.timerText.font : (ui.positionText != null ? ui.positionText.font : null);
        _hdr = new GameObject("HubHeader", typeof(RectTransform));
        var hrt = (RectTransform)_hdr.transform; hrt.SetParent(ui.hudRoot.transform, false);
        hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 1f); hrt.anchoredPosition = new Vector2(0f, -252f); hrt.sizeDelta = new Vector2(900, 110);
        var eg = new GameObject("Eta", typeof(RectTransform)); eg.transform.SetParent(hrt, false);
        _eta = eg.AddComponent<Text>(); _eta.raycastTarget = false; _eta.font = font; _eta.fontSize = 28; _eta.color = new Color(1f, 0.84f, 0.30f);
        _eta.alignment = TextAnchor.MiddleCenter; _eta.horizontalOverflow = HorizontalWrapMode.Overflow; _eta.verticalOverflow = VerticalWrapMode.Overflow;
        var eol = eg.AddComponent<Outline>(); eol.effectColor = new Color(0.063f, 0.075f, 0.102f, 0.95f); eol.effectDistance = new Vector2(2, -2);
        var ert = (RectTransform)eg.transform; ert.anchorMin = ert.anchorMax = ert.pivot = new Vector2(0.5f, 1f); ert.anchoredPosition = Vector2.zero; ert.sizeDelta = new Vector2(900, 36);
        var rg = new GameObject("Avatars", typeof(RectTransform)); rg.transform.SetParent(hrt, false);
        _avRow = (RectTransform)rg.transform; _avRow.anchorMin = _avRow.anchorMax = new Vector2(0.5f, 1f); _avRow.pivot = new Vector2(0f, 0.5f);
        _avRow.anchoredPosition = new Vector2(0f, -70f); _avRow.sizeDelta = new Vector2(10, AV);

        // LEAVE: under the FORCE START button on the right
        _leave = new GameObject("HubLeave", typeof(RectTransform));
        var lrt = (RectTransform)_leave.transform; lrt.SetParent(ui.hudRoot.transform, false);
        lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(1f, 0.5f);
        lrt.anchoredPosition = new Vector2(-30f, 20f); lrt.sizeDelta = new Vector2(330, 84);
        var img = _leave.AddComponent<Image>(); img.color = new Color(0.090f, 0.110f, 0.157f, 0.90f);
        var ol = _leave.AddComponent<Outline>(); ol.effectColor = new Color(1f, 1f, 1f, 0.22f); ol.effectDistance = new Vector2(3, -3);
        var lt = Txt(_leave.transform, "Label", 30, new Color(0.96f, 0.92f, 0.79f), Vector2.zero, Vector2.zero);
        var ltr = lt.rectTransform; ltr.anchorMin = Vector2.zero; ltr.anchorMax = Vector2.one; ltr.offsetMin = ltr.offsetMax = Vector2.zero;
        lt.gameObject.SetActive(false); var loc = lt.gameObject.AddComponent<LocalizedText>(); loc.key = "hub.leave"; lt.gameObject.SetActive(true);
        lt.text = LocalizationManager.Instance != null ? LocalizationManager.Instance.Get("hub.leave") : "LEAVE";
        _leave.AddComponent<Button>().targetGraphic = img;
        _hdr.SetActive(false); _leave.SetActive(false);
    }

    void LateUpdate()
    {
        for (int i = _pops.Count - 1; i >= 0; i--)
        {
            var (rt, t0) = _pops[i];
            if (rt == null) { _pops.RemoveAt(i); continue; }
            float k = Mathf.Clamp01((Time.unscaledTime - t0) / 0.25f);
            float sc = k < 0.7f ? Mathf.Lerp(0f, 1.18f, k / 0.7f) : Mathf.Lerp(1.18f, 1f, (k - 0.7f) / 0.3f);
            rt.localScale = new Vector3(sc, sc, 1f);
            if (k >= 1f) { rt.localScale = Vector3.one; _pops.RemoveAt(i); }
        }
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
        var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0.063f, 0.075f, 0.102f, 1f); ol.effectDistance = new Vector2(outline, -outline);
        var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.75f); sh.effectDistance = new Vector2(0, shadow);
        var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos; rt.sizeDelta = box;
        return t;
    }
}
