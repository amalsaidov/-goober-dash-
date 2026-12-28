using System.Collections.Generic;
using UnityEngine;

/// KRIS 12-28 18:4x review aid ?headtest=1 (with ?botstand=1): the SAME scene for the three ?heads= variants —
/// 4 s after GO the 12 bots nearest to the human are packed shoulder to shoulder on the floor ahead of him, the human
/// is dropped onto the second head, runs right across the crowd (autopilot through TouchInput) and jumps off the far end.
[DefaultExecutionOrder(-40)]   // after TouchControlsOverlay (-50) publishes its input, before PlayerController reads it
public class HeadsLab : MonoBehaviour
{
    const int N = 12; const float GAP = 0.72f;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (!(Application.absoluteURL ?? "").Contains("headtest=1")) return;
        var go = new GameObject("HeadsLab"); DontDestroyOnLoad(go); go.AddComponent<HeadsLab>();
    }
    float _jumpT, _doneFor = -999f, _dropT = -1f, _endX; bool _jumped; int _jumpFrames; RacerBody _h;

    void Update()
    {
        float t0 = RacerAttack.RaceStartT;
        if (t0 > 0f && t0 != _doneFor && Time.time - t0 >= 4f && RaceManager.Instance != null && RaceManager.Instance.IsRacing) { _doneFor = t0; Setup(); }
        if (_dropT < 0f || _h == null) return;
        float t = Time.time - _dropT;
        TouchInput.moveRight = t > 0.35f && t < 3.4f && (!_jumped || Time.time - _jumpT < 0.15f);   // jump off the end, land on the same floor
        if (!_jumped && t > 0.35f && _h.Rb.position.x > _endX - 0.35f) { _jumped = true; _jumpT = Time.time; _jumpFrames = 8; Debug.Log($"[HeadsLab] jump at x={_h.Rb.position.x:F2} y={_h.Rb.position.y:F2} t={t:F2}"); }
        TouchInput.jumpDown = _jumpFrames == 8; TouchInput.jumpHeld = _jumpFrames > 0;
        if (_jumpFrames > 0) _jumpFrames--;
        if (t > 4.5f) { TouchInput.moveRight = TouchInput.jumpHeld = TouchInput.jumpDown = false; Debug.Log($"[HeadsLab] end x={_h.Rb.position.x:F2} y={_h.Rb.position.y:F2} stomps={RacerBody.Stomps}"); _dropT = -1f; }
    }

    float _top, _x0;
    void Setup()
    {
        _h = null; foreach (var o in RacerBody.All) if (o != null && o.IsHuman) _h = o;
        if (_h == null) return;
        Vector2 hp = _h.Rb.position;
        // a flat solid floor ≥ 12 u long, nearest to the human (the start area is often stairs / pods)
        var ng = NavGraph.Current; NavGraph.Surface pick = null; float bd = 1e9f;
        if (ng != null)
            foreach (var sf in ng.surfaces)
            {
                if (sf == null || sf.oneWay || sf.goal || sf.x1 - sf.x0 < 12.5f) continue;
                float d = Mathf.Abs(sf.x0 - hp.x) + Mathf.Abs(sf.y - hp.y) * 2f;
                if (d < bd) { bd = d; pick = sf; }
            }
        float fy = pick != null ? pick.y : hp.y - 0.69f, fx = pick != null ? pick.x0 + 0.6f : hp.x;
        var bots = new List<RacerBody>();
        foreach (var o in RacerBody.All) if (o != null && !o.IsHuman && o.isActiveAndEnabled) bots.Add(o);
        bots.Sort((a, b) => Mathf.Abs(a.Rb.position.x - hp.x).CompareTo(Mathf.Abs(b.Rb.position.x - hp.x)));
        _x0 = fx + 2.4f; _top = fy; int n = Mathf.Min(N, bots.Count);
        for (int i = 0; i < n; i++)
        {
            var o = bots[i]; float x = _x0 + i * GAP;
            float off = o.Col.bounds.center.y - o.Rb.position.y, ext = o.Col.bounds.extents.y;
            o.Rb.position = new Vector2(x, fy + ext - off + 0.01f); o.transform.position = o.Rb.position;
            o.Rb.linearVelocity = Vector2.zero; o.ExtVx = 0f;
            _top = Mathf.Max(_top, fy + 2f * ext);
        }
        _endX = _x0 + (n - 1) * GAP;
        { float off = _h.Col.bounds.center.y - _h.Rb.position.y, ext = _h.Col.bounds.extents.y;
          _h.Rb.position = new Vector2(fx, fy + ext - off + 0.01f); _h.transform.position = _h.Rb.position; _h.Rb.linearVelocity = Vector2.zero; _h.ExtVx = 0f; }
        _armT = Time.time; _dropT = -1f; _jumped = false; _jumpFrames = 0;
        Debug.Log($"[HeadsLab] setup heads={RacerBody.Heads} bots={n} floor={(pick != null ? $"{pick.x0:F1}..{pick.x1:F1}@{pick.y:F2}" : "none")} x0={_x0:F2} end={_endX:F2} top={_top:F2}");
    }
    float _armT = -1f;
    void LateUpdate()
    {
        if (_armT < 0f || _h == null || Time.time - _armT < 1.3f) return;
        _armT = -1f;
        _h.Rb.position = new Vector2(_x0 + GAP, _top + 2.2f); _h.transform.position = _h.Rb.position; _h.Rb.linearVelocity = Vector2.zero; _h.ExtVx = 0f;
        _dropT = Time.time;
        Debug.Log($"[HeadsLab] drop x={_h.Rb.position.x:F2} y={_h.Rb.position.y:F2}");
    }
}
