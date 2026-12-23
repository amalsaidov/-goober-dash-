using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// SH1 show kill feed (top-right of the race HUD): "✕  Kenta   выбыл(а)" rows slide in from the right, live ~3.5 s,
/// at most 5 on screen. A race trial knocks out half the field at once → up to 4 names + a "+N · осталось M" row.
/// Survival trials feed one row per knock-out. Follows the S1 «event feed» option like the finish feed.
public class ElimFeed : MonoBehaviour
{
    static ElimFeed _inst;
    RectTransform _root; Font _font;
    readonly List<Row> _rows = new List<Row>();
    readonly Queue<(string name, bool human, string tail)> _pending = new Queue<(string, bool, string)>();
    float _nextAt;
    const float LIFE = 3.6f, GAP = 0.14f, ROW_H = 44f, STEP = 50f, W = 380f;
    const int MAX = 5;
    class Row { public RectTransform rt; public CanvasGroup g; public float t; }

    static bool RU => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    static readonly Color Red = new Color(0.86f, 0.18f, 0.28f), Pink = new Color(1f, 0.824f, 0.227f);

    static ElimFeed Get()
    {
        if (BotSim.Active || !Opts.On("g_feed")) return null;
        var ui = UIManager.Instance; if (ui == null || ui.hudRoot == null) return null;
        if (_inst == null) _inst = ui.gameObject.AddComponent<ElimFeed>();
        return _inst.Build() ? _inst : null;
    }

    /// one racer out (survival trials); left = racers still in
    public static void Out(RacePlayer p, int left)
    {
        if (p == null) return;
        var f = Get(); if (f == null) return;
        f._pending.Enqueue((p.isHuman ? (RU ? "ТЫ" : "YOU") : PlayerNameTag.NameOf(p.transform), p.isHuman, null));
        if (left > 1) f._pending.Enqueue((null, false, RU ? $"осталось {left}" : $"{left} left"));
    }

    /// a race trial ended: everybody below the cut is out at once
    public static void Batch(List<RacePlayer> outs, int left)
    {
        if (outs == null || outs.Count == 0) return;
        var f = Get(); if (f == null) return;
        int shown = 0;
        var h = outs.Find(q => q != null && q.isHuman);
        if (h != null) { f._pending.Enqueue((RU ? "ТЫ" : "YOU", true, null)); shown++; }
        foreach (var p in outs)
        {
            if (shown >= 4) break;
            if (p == null || p.isHuman) continue;
            f._pending.Enqueue((PlayerNameTag.NameOf(p.transform), false, null)); shown++;
        }
        int more = outs.Count - shown;
        string tail = RU ? $"осталось {left}" : $"{left} left";
        if (more > 0) tail = (RU ? $"ещё +{more} вылетели  ·  " : $"+{more} more out  ·  ") + tail;
        f._pending.Enqueue((null, false, tail));
    }

    public static void Clear()
    {
        if (_inst == null) return;
        foreach (var r in _inst._rows) if (r.rt) Destroy(r.rt.gameObject);
        _inst._rows.Clear(); _inst._pending.Clear();
    }

    bool Build()
    {
        if (_root != null) return true;
        var ui = UIManager.Instance;
        _font = ui.timerText != null ? ui.timerText.font : UIKit.Font();
        var go = new GameObject("ElimFeed", typeof(RectTransform));
        _root = (RectTransform)go.transform; _root.SetParent(ui.hudRoot.transform, false);
        _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(1, 1);
        _root.anchoredPosition = new Vector2(-28, -190); _root.sizeDelta = new Vector2(W, 300);
        return true;
    }

    void Spawn(string name, bool human, string tail)
    {
        var go = new GameObject(name == null ? "Sum" : "Out", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        var rt = (RectTransform)go.transform; rt.SetParent(_root, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
        var img = go.GetComponent<Image>(); img.sprite = UIKit.Round(); img.type = Image.Type.Sliced; img.raycastTarget = false;
        if (name == null)
        {
            // summary row: no cross, cream text on a thin dark pill
            img.color = new Color(0.051f, 0.067f, 0.098f, 0.6f);
            var t = Txt(rt, tail, 24, new Color(0.96f, 0.92f, 0.82f), TextAnchor.MiddleRight);
            var tr = (RectTransform)t.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(12, 0); tr.offsetMax = new Vector2(-14, 0);
            float w = Mathf.Clamp(t.preferredWidth + 30f, 160f, W);
            rt.sizeDelta = new Vector2(w, ROW_H - 8);
        }
        else
        {
            img.color = human ? new Color(0.141f, 0.169f, 0.235f, 0.92f) : new Color(0.051f, 0.067f, 0.098f, 0.78f);
            if (human) { var hol = rt.gameObject.AddComponent<Outline>(); hol.effectColor = Pink; hol.effectDistance = new Vector2(2, -2); }
            rt.sizeDelta = new Vector2(W, ROW_H);
            var chip = new GameObject("X", typeof(RectTransform), typeof(Image));
            var cr = (RectTransform)chip.transform; cr.SetParent(rt, false);
            cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(0, 0.5f); cr.anchoredPosition = new Vector2(4, 0); cr.sizeDelta = new Vector2(40, 36);
            var ci = chip.GetComponent<Image>(); ci.sprite = UIKit.Round(); ci.type = Image.Type.Sliced; ci.raycastTarget = false;
            ci.color = human ? Color.white : Red;
            for (int k = 0; k < 2; k++)   // the cross as two bars (RussoOne has no ✕ glyph)
            {
                var bar = new GameObject("bar", typeof(RectTransform), typeof(Image));
                var br = (RectTransform)bar.transform; br.SetParent(cr, false); br.sizeDelta = new Vector2(22, 5);
                br.localRotation = Quaternion.Euler(0, 0, k == 0 ? 45 : -45);
                var bi = bar.GetComponent<Image>(); bi.color = human ? new Color(0.063f, 0.075f, 0.102f) : Color.white; bi.raycastTarget = false;
            }
            var nt = Txt(rt, name, 26, Color.white, TextAnchor.MiddleLeft);
            var nr = (RectTransform)nt.transform; nr.anchorMin = nr.anchorMax = nr.pivot = new Vector2(0, 0.5f); nr.anchoredPosition = new Vector2(54, 0); nr.sizeDelta = new Vector2(190, 36);
            nt.horizontalOverflow = HorizontalWrapMode.Wrap; nt.resizeTextForBestFit = true; nt.resizeTextMinSize = 16; nt.resizeTextMaxSize = 26;
            var ot = Txt(rt, RU ? "выбыл(а)" : "is out", 22, human ? Color.white : new Color(1f, 0.62f, 0.62f), TextAnchor.MiddleRight);
            var or = (RectTransform)ot.transform; or.anchorMin = or.anchorMax = or.pivot = new Vector2(1, 0.5f); or.anchoredPosition = new Vector2(-14, 0); or.sizeDelta = new Vector2(120, 32);
        }
        rt.anchoredPosition = new Vector2(W + 40f, -_rows.Count * STEP);   // newest at the bottom, oldest drops off the top
        _rows.Add(new Row { rt = rt, g = go.GetComponent<CanvasGroup>(), t = 0f });
        while (_rows.Count > MAX) { var old = _rows[0]; if (old.rt) Destroy(old.rt.gameObject); _rows.RemoveAt(0); }
    }

    Text Txt(RectTransform p, string s, int size, Color c, TextAnchor a)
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
        float now = Time.unscaledTime;
        if (_pending.Count > 0 && now >= _nextAt && _root != null)
        {
            var (n, h, tail) = _pending.Dequeue(); Spawn(n, h, tail); _nextAt = now + GAP;
        }
        for (int i = _rows.Count - 1; i >= 0; i--)
        {
            var r = _rows[i];
            if (r.rt == null) { _rows.RemoveAt(i); continue; }
            r.t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(r.t / 0.22f); float e = 1f - (1f - k) * (1f - k);
            float y = -i * STEP;
            r.rt.anchoredPosition = new Vector2(Mathf.Lerp(W + 40f, 0f, e), Mathf.Lerp(r.rt.anchoredPosition.y, y, Mathf.Clamp01(Time.unscaledDeltaTime * 14f)));
            r.g.alpha = r.t > LIFE ? Mathf.Clamp01(1f - (r.t - LIFE) / 0.35f) : 1f;
            if (r.t > LIFE + 0.35f) { Destroy(r.rt.gameObject); _rows.RemoveAt(i); }
        }
    }
}
