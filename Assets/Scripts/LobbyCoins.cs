using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// U20: the coins pill counts up (0.6 s) whenever the balance grows; when you come back to the lobby with more coins than
/// you left with (match rewards, claimed achievements) a handful of coins first fly from the middle of the screen into the
/// pill, then it counts up and bumps. Spending (shop) sets the new value at once. Tapping the pill opens the shop (C3e).
/// U19: a small rotating news card above the mode widget (local list Resources/UI2/news.txt, 6 s per item, crossfade, dots);
/// tap opens the screen the item talks about. It fades away with the rest of the chrome while mode select is open.
public partial class LobbyV2
{
    // ── U20 coins ──────────────────────────────────────────────────────────────────────────────
    const float CoinCount = 0.6f, CoinFlyDur = 0.55f;
    int _cFrom = -1, _cTo = -1; float _cT0 = -9f, _cBump = -9f; bool _flyNext;
    readonly List<(RectTransform rt, Vector2 a, Vector2 mid, float t0)> _fly = new List<(RectTransform, Vector2, Vector2, float)>();
    RectTransform _coinPill;
    static Texture2D _coinTex;

    int CoinShown()
    {
        if (_cT0 < 0f || Time.unscaledTime < _cT0) return _cT0 < 0f ? _cTo : _cFrom;
        float a = Mathf.Clamp01((Time.unscaledTime - _cT0) / CoinCount);
        a = 1f - (1f - a) * (1f - a);
        return Mathf.RoundToInt(Mathf.Lerp(_cFrom, _cTo, a));
    }

    /// called from Refresh with the real balance
    void CoinTarget(int v)
    {
        bool fly = _flyNext; _flyNext = false;
        if (_cTo < 0 || v < _cTo || Opts.ReduceMotion)
        { _cFrom = _cTo = v; _cT0 = -9f; Set(_coins, Num(v)); return; }
        if (v == _cTo) { if (_cT0 < 0f) Set(_coins, Num(v)); return; }
        _cFrom = CoinShown(); _cTo = v;
        float delay = 0f;
        if (fly && isActiveAndEnabled) delay = SpawnCoinFly(Mathf.Clamp((v - _cFrom) / 8, 5, 10));
        _cT0 = Time.unscaledTime + delay;
    }

    void CoinsTick()
    {
        if (_coins == null || _cTo < 0) return;
        if (_cT0 >= 0f)
        {
            Set(_coins, Num(CoinShown()));
            if (Time.unscaledTime >= _cT0 + CoinCount) { _cT0 = -9f; Set(_coins, Num(_cTo)); _cBump = Time.unscaledTime; }
        }
        if (_coinPill != null)
        {
            float b = Time.unscaledTime - _cBump;
            float s = b >= 0f && b < 0.24f ? 1f + 0.08f * Mathf.Sin(b / 0.24f * Mathf.PI) : 1f;
            _coinPill.localScale = Vector3.one * s;
        }
        for (int i = _fly.Count - 1; i >= 0; i--)
        {
            var (rt, a, mid, t0) = _fly[i];
            if (rt == null) { _fly.RemoveAt(i); continue; }
            float t = Time.unscaledTime - t0;
            if (t < 0f) { rt.gameObject.SetActive(false); continue; }
            rt.gameObject.SetActive(true);
            Vector2 target = CoinTargetPos();
            if (t < 0.16f)
            {   // burst out of the centre
                float e = 1f - (1f - t / 0.16f) * (1f - t / 0.16f);
                rt.anchoredPosition = Vector2.Lerp(a, mid, e); rt.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, e);
            }
            else
            {   // curve up into the pill, accelerating
                float u = Mathf.Clamp01((t - 0.16f) / CoinFlyDur), e = u * u;
                Vector2 ctl = new Vector2(mid.x, target.y);
                Vector2 p = Vector2.Lerp(Vector2.Lerp(mid, ctl, e), Vector2.Lerp(ctl, target, e), e);
                rt.anchoredPosition = p; rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.7f, e);
                if (u >= 1f) { Destroy(rt.gameObject); _fly.RemoveAt(i); Sfx.Play("coin", 0.45f, 0.05f, 0.12f); _cBump = Time.unscaledTime; }
            }
        }
    }

    /// the coin icon inside the pill, in _root coordinates
    Vector2 CoinTargetPos()
    {
        if (_coinPill == null || _root == null) return Vector2.zero;
        var pr = _P["coin"];
        Vector3 w = _coinPill.TransformPoint(new Vector3(-pr.width * 0.5f + pr.height * 0.47f, 0f, 0f));   // pill pivot = centre
        Vector3 l = _root.InverseTransformPoint(w);
        return new Vector2(l.x, l.y);
    }

    /// returns the delay until the first coin lands
    float SpawnCoinFly(int n)
    {
        if (_root == null || _coinPill == null) return 0f;
        if (_coinTex == null) _coinTex = Resources.Load<Texture2D>("UI/ic_coin");
        if (_coinTex == null) return 0f;
        var rng = new System.Random(Environment.TickCount);
        Vector2 c = new Vector2(0f, -40f);
        for (int i = 0; i < n; i++)
        {
            var g = Go("FlyCoin", _root, typeof(RawImage)); var ri = g.GetComponent<RawImage>(); ri.texture = _coinTex; ri.raycastTarget = false;
            var rt = Place(g, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), c, new Vector2(64, 64));
            float ang = (float)(rng.NextDouble() * Math.PI * 2.0), r = 90f + (float)rng.NextDouble() * 110f;
            Vector2 mid = c + new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r * 0.7f);
            g.SetActive(false);
            _fly.Add((rt, c, mid, Time.unscaledTime + 0.15f + i * 0.06f));
        }
        Sfx.Play("coin", 0.8f, 0f, 0f);
        return 0.15f + 0.16f + CoinFlyDur;
    }

    /// ?screen=coinfly: replay the return-from-match fly-in for +120 (display only, nothing is saved)
    public void DemoCoinFly() { if (_cTo < 0) return; _cTo = Mathf.Max(0, _cTo - 120); _cT0 = -9f; Set(_coins, Num(_cTo)); _flyNext = true; _poll = 0f; }

    void CoinsOnEnable() { if (_cTo >= 0) _flyNext = true; }
    void CoinsFlush()
    {
        foreach (var f in _fly) if (f.rt != null) Destroy(f.rt.gameObject);
        _fly.Clear();
        if (_cTo >= 0) { _cT0 = -9f; if (_coins != null) Set(_coins, Num(_cTo)); }
        if (_coinPill != null) _coinPill.localScale = Vector3.one;
    }

    // ── U19 news card ──────────────────────────────────────────────────────────────────────────
    struct News { public string capRu, capEn, ru, en, go; }
    readonly List<News> _news = new List<News>();
    RectTransform _newsCard; CanvasGroup _newsTextCg; Text _newsCap, _newsLine; readonly List<Image> _newsDots = new List<Image>();
    int _newsI; float _newsT0;
    const float NewsHold = 6f;

    void LoadNews()
    {
        _news.Clear();
        var ta = Resources.Load<TextAsset>("UI2/news");
        if (ta == null) return;
        foreach (var raw in ta.text.Split('\n'))
        {
            var line = raw.Trim(); if (line.Length == 0 || line.StartsWith("#")) continue;
            var p = line.Split('|'); if (p.Length < 5) continue;
            _news.Add(new News { capRu = p[0], capEn = p[1], ru = p[2], en = p[3], go = p[4] });
        }
    }

    void BuildNews()
    {
        LoadNews();
        _newsDots.Clear(); _newsCard = null;
        if (_news.Count == 0 || !_P.ContainsKey("mw")) return;
        var mw = _P["mw"];
        const float H = 92f, Wd = 470f;
        var card = Panel(_safe, "L2_News", Hex(0x0b0e15, 0.86f), 10, true);
        _newsCard = Place(card.gameObject, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-(RW - mw.xMax), RH - mw.y + 16f), new Vector2(Wd, H));
        Click(card.GetComponent<Button>(), NewsGo);
        var bar = Go("y", card.transform, typeof(Image)).GetComponent<Image>(); bar.color = Yel; bar.raycastTarget = false;
        var br = bar.rectTransform; br.anchorMin = Vector2.zero; br.anchorMax = new Vector2(0, 1); br.pivot = new Vector2(0, 0.5f); br.offsetMin = new Vector2(0, 16); br.offsetMax = new Vector2(6, -16);
        var txt = Go("txt", card.transform, typeof(CanvasGroup)); _newsTextCg = txt.GetComponent<CanvasGroup>(); _newsTextCg.blocksRaycasts = false;
        Stretch((RectTransform)txt.transform, 26, 0, 54, 0);
        _newsCap = T(txt.transform, "", 19, Yel, XBold); Place(_newsCap.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -14), new Vector2(Wd - 80f, 26));
        _newsCap.gameObject.AddComponent<UILetterSpacing>().spacing = 1.5f;
        _newsLine = T(txt.transform, "", 29, Txt, Bold); Place(_newsLine.gameObject, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 14), new Vector2(Wd - 80f, 40));
        var chev = Icon(card.transform, "chev", 30, Mut); Place(chev.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 6), new Vector2(30, 30));
        if (_news.Count > 1)
            for (int i = 0; i < _news.Count; i++)
            {
                var d = Go("dot" + i, card.transform, typeof(Image)).GetComponent<Image>(); d.raycastTarget = false;
                Place(d.gameObject, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-18 - (_news.Count - 1 - i) * 14f, 14), new Vector2(8, 8));
                _newsDots.Add(d);
            }
        _newsI = Mathf.Abs(DateTime.Now.DayOfYear) % _news.Count; _newsT0 = Time.unscaledTime;
        NewsShow();
    }

    void NewsShow()
    {
        if (_newsCard == null || _news.Count == 0) return;
        var n = _news[_newsI % _news.Count];
        _newsCap.text = (Ru ? n.capRu : n.capEn).ToUpperInvariant();
        _newsLine.text = Ru ? n.ru : n.en;
        _newsLine.fontSize = 29; float w = _newsLine.rectTransform.rect.width;
        while (_newsLine.fontSize > 20 && _newsLine.preferredWidth > w) _newsLine.fontSize--;
        for (int i = 0; i < _newsDots.Count; i++) _newsDots[i].color = i == _newsI % _news.Count ? Yel : Hex(0xffffff, 0.28f);
    }

    void NewsTick()
    {
        if (_newsCard == null || _news.Count < 2) return;
        float t = Time.unscaledTime - _newsT0;
        if (t >= NewsHold) { _newsT0 = Time.unscaledTime; _newsI = (_newsI + 1) % _news.Count; NewsShow(); t = 0f; }
        if (Opts.ReduceMotion) { _newsTextCg.alpha = 1f; return; }
        // fade in over 0.25 s after a change, out over the last 0.25 s
        _newsTextCg.alpha = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((NewsHold - t) / 0.25f);
    }

    void NewsGo()
    {
        if (_news.Count == 0) return;
        var g = _news[_newsI % _news.Count].go;
        switch (g)
        {
            case "modes": OpenModes(1); break;
            case "quick": OpenModes(0); break;
            case "ach": ProfilePanel.Show(3); break;
            case "stats": ProfilePanel.Show(2); break;
            case "history": ProfilePanel.Show(1); break;
            case "shop": LobbyHud.MarkShopSeen(); OpenStub("shop"); break;
            case "settings": MainMenuManager.Instance?.OnSettings(); break;
            default: if (g.StartsWith("stub:")) OpenStub(g.Substring(5)); break;
        }
    }
}
