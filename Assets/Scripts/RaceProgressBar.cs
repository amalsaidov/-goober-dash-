using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Top-of-screen race track: start → finish flag, one dot per racer, the human as a big pink marker.
/// Built by SceneSetup under HudRoot; positions come from world X between the start line and FinishLine.
public class RaceProgressBar : MonoBehaviour
{
    public RectTransform track;          // the bar; dots are children positioned along its width
    public Color botColor  = new Color(0.96f, 0.92f, 0.79f, 0.85f);
    public Color youColor  = new Color(233/255f, 30/255f, 99/255f, 1f);

    readonly List<RawImage> _dots = new List<RawImage>();
    RawImage _you;
    Transform _finish;
    float _startX = float.NaN;
    Texture2D _circle;

    void OnEnable() { _startX = float.NaN; }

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

    void Update()
    {
        var rm = RaceManager.Instance;
        if (rm == null || track == null) return;
        if (_finish == null) { var f = FindAnyObjectByType<FinishLine>(); if (f != null) _finish = f.transform; }
        if (_finish == null) return;
        var ps = rm.GetActivePlayers();
        if (ps == null || ps.Count == 0) return;

        if (float.IsNaN(_startX) || !rm.IsRacing && _startX > MinX(ps)) _startX = MinX(ps);
        float span = Mathf.Max(1f, _finish.position.x - _startX);
        float w = track.rect.width;

        int bi = 0;
        RacePlayer human = null;
        foreach (var p in ps)
        {
            if (p == null || !p.gameObject.activeInHierarchy) continue;
            if (p.isHuman) { human = p; continue; }
            while (_dots.Count <= bi) _dots.Add(Dot(16f, botColor));
            var d = _dots[bi++]; d.gameObject.SetActive(true);
            d.rectTransform.anchoredPosition = new Vector2(w * Mathf.Clamp01((p.transform.position.x - _startX) / span), 0f);
        }
        for (int i = bi; i < _dots.Count; i++) _dots[i].gameObject.SetActive(false);

        if (_you == null) { _you = Dot(30f, youColor); var ol = _you.gameObject.AddComponent<Outline>(); ol.effectColor = Color.white; ol.effectDistance = new Vector2(2, -2); }
        _you.gameObject.SetActive(human != null);
        if (human != null)
        {
            _you.rectTransform.anchoredPosition = new Vector2(w * Mathf.Clamp01((human.transform.position.x - _startX) / span), 0f);
            _you.transform.SetAsLastSibling();
        }
    }

    static float MinX(IReadOnlyList<RacePlayer> ps)
    {
        float m = float.MaxValue;
        foreach (var p in ps) if (p != null) m = Mathf.Min(m, p.transform.position.x);
        return m;
    }
}
