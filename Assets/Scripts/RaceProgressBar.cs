using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Top-of-screen race track: start → finish flag, one dot per racer, the human as a big pink marker.
/// Built by SceneSetup under HudRoot; positions come from world X between the start line and FinishLine.
public class RaceProgressBar : MonoBehaviour
{
    public RectTransform track;          // the bar; dots are children positioned along its width
    public Color botColor  = new Color(0.96f, 0.92f, 0.79f, 0.85f);
    public Color youColor  = new Color(1f, 0.824f, 0.227f, 1f);

    readonly List<RawImage> _dots = new List<RawImage>();
    RawImage _you;
    Image _cut;                          // U25: where the qualification cut is right now
    readonly List<float> _xs = new List<float>();
    Transform _finish;
    float _startX = float.NaN;
    Texture2D _circle;

    void OnEnable() { _startX = float.NaN; _route.Clear(); }

    // CV2 serpentine (trial C v2 goes right, back left, up and down): world X says nothing about progress there, so the bar
    // reads the bots' route instead — "x" = -(seconds to the finish) × run speed, finish = 0. Updated only with the feet on
    // a surface (mid-air Remaining snaps to whatever is nearest, see BoulderChase BAG2).
    readonly Dictionary<RacePlayer, float> _route = new Dictionary<RacePlayer, float>();
    static bool RouteMode => NavGraph.Current != null && !NavGraph.Building && CustomMapRace.Current != null && (CustomMapRace.Current.name == "Boulder Mountain" || CustomMapRace.Current.name == "Hanami Shrine" || CustomMapRace.Current.name == "Oni Forge Volcano" || CustomMapRace.Current.name == "Hanami Matsuri");
    float X(RacePlayer p)
    {
        if (!RouteMode) return p.transform.position.x;
        if (p.hasFinished) return 0f;
        var g = NavGraph.Current; Vector2 feet = (Vector2)p.transform.position + Vector2.down * 0.5f;
        if (g.SurfaceAt(feet) != null) { float r = g.Remaining(feet); if (r < float.MaxValue) _route[p] = -r * Mathf.Max(1f, g.runSpeed); }
        return _route.TryGetValue(p, out var v) ? v : -9999f;
    }
    float FinishX => RouteMode ? 0f : _finish.position.x;

    RawImage Dot(float size, Color c)
    {
        if (_circle == null) _circle = Resources.Load<Texture2D>("UI/circle_mask");
        var go = new GameObject("dot", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(track, false);
        var r = go.GetComponent<RawImage>(); r.texture = _circle; r.color = c; r.raycastTarget = false;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        return r;
    }

    float _findT;
    void Update()
    {
        var rm = RaceManager.Instance;
        if (rm == null || track == null) return;
        if (_finish == null && (_findT -= Time.unscaledDeltaTime) <= 0f)
        {   // OPT24: hub/arenas have no finish line — search once a second, not every frame
            _findT = 1f; var f = FindAnyObjectByType<FinishLine>(); if (f != null) _finish = f.transform;
        }
        if (_finish == null) return;
        var ps = rm.GetActivePlayers();
        if (ps == null || ps.Count == 0) return;

        if (float.IsNaN(_startX) || !rm.IsRacing && _startX > MinX(ps)) _startX = MinX(ps);
        float span = Mathf.Max(1f, FinishX - _startX);
        float w = track.rect.width;

        int bi = 0;
        RacePlayer human = null;
        foreach (var p in ps)
        {
            if (p == null || !p.gameObject.activeInHierarchy) continue;
            if (p.isHuman) { human = p; continue; }
            while (_dots.Count <= bi) _dots.Add(Dot(16f, botColor));
            var d = _dots[bi++]; d.gameObject.SetActive(true);
            d.rectTransform.anchoredPosition = new Vector2(w * Mathf.Clamp01((X(p) - _startX) / span), 0f);
        }
        for (int i = bi; i < _dots.Count; i++) _dots[i].gameObject.SetActive(false);

        // U25 cut line: midway between the last qualifying racer and the first one out
        int keep = rm.KeepNow;
        _xs.Clear();
        foreach (var p in ps) if (p != null && p.gameObject.activeInHierarchy) _xs.Add(p.hasFinished ? FinishX : X(p));
        _xs.Sort();                        // U75: default comparer, ascending (a Comparison lambda allocated a comparer every frame)
        int nx = _xs.Count;                // leader = _xs[nx - 1]
        bool showCut = keep > 0 && keep < nx;
        if (_cut == null && showCut)
        {
            var cg = new GameObject("cut", typeof(RectTransform), typeof(Image)); cg.transform.SetParent(track, false);
            _cut = cg.GetComponent<Image>(); _cut.color = new Color(1f, 0.36f, 0.36f, 0.95f); _cut.raycastTarget = false;
            var crt = (RectTransform)cg.transform; crt.anchorMin = crt.anchorMax = new Vector2(0f, 0.5f); crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(5f, 34f);
            var ol = cg.AddComponent<Outline>(); ol.effectColor = new Color(0.07f, 0.04f, 0.14f, 0.9f); ol.effectDistance = new Vector2(1.5f, -1.5f);
            // U46: the cut is colour + ✕ shape, not a red line alone
            ResultsPanel.Mark(cg.transform, false, new Vector2(0f, 30f), 18f, new Color(1f, 0.38f, 0.38f));
        }
        if (_cut != null)
        {
            _cut.gameObject.SetActive(showCut);
            if (showCut)
            {
                float cx = (_xs[nx - keep] + _xs[nx - keep - 1]) * 0.5f;
                _cut.rectTransform.anchoredPosition = new Vector2(w * Mathf.Clamp01((cx - _startX) / span), 0f);
                _cut.transform.SetAsLastSibling();
            }
        }

        if (_you == null) { _you = Dot(30f, youColor); var ol = _you.gameObject.AddComponent<Outline>(); ol.effectColor = Color.white; ol.effectDistance = new Vector2(2, -2); }
        _you.gameObject.SetActive(human != null);
        if (human != null)
        {
            _you.rectTransform.anchoredPosition = new Vector2(w * Mathf.Clamp01((X(human) - _startX) / span), 0f);
            _you.transform.SetAsLastSibling();
        }
    }

    float MinX(IReadOnlyList<RacePlayer> ps)
    {
        float m = float.MaxValue;
        foreach (var p in ps) if (p != null) { float x = X(p); if (x > -9000f) m = Mathf.Min(m, x); }
        if (m == float.MaxValue) m = RouteMode ? -100f : 0f;
        return m;
    }
}
