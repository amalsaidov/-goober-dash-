using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// U63 button feedback for EVERY Button / Toggle without per-button wiring: on pointer down the button under the
/// finger squeezes to 0.94, on release it springs past 1 (overshoot) and settles; a UI tick plays on the press
/// (Sfx dedupes the button's own onClick "click" right after) and phones get a short buzz (Settings ▸ Vibration).
/// Buttons that carry ButtonHover keep its own (same-feel) animation; on-screen race controls are not Selectables.
public class ButtonFeel : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindAnyObjectByType<ButtonFeel>() != null) return;
        var go = new GameObject("ButtonFeel"); DontDestroyOnLoad(go); go.AddComponent<ButtonFeel>();
    }

    public const float PRESS = 0.94f, OVER = 1.045f;
    const float DOWN_T = 0.06f, UP_T = 0.2f;

    RectTransform _rt; Vector3 _base; float _t0; bool _held, _anim;
    readonly List<RaycastResult> _hits = new List<RaycastResult>();
    PointerEventData _ped; EventSystem _pedEs;

    // ── U58 touch targets: every Button / Toggle hit area >= 88x88 reference px (1080p, ≈44 pt) ──
    // Small graphics get a NEGATIVE raycastPadding (bigger hit box, same look), at most 18 px per side so
    // tightly packed neighbours (steppers, swatches) don't steal each other's taps. Logged once as [TouchAudit].
    public const float MIN_PX = 88f, MAX_GROW = 18f;
    readonly HashSet<int> _seen = new HashSet<int>();
    float _sweepT;
    static bool _auditLog;

    void Sweep()
    {
        foreach (var sel in FindObjectsByType<Selectable>(FindObjectsSortMode.None))
        {
            if (!(sel is Button || sel is Toggle)) continue;
            var g = sel.targetGraphic != null ? sel.targetGraphic : sel.GetComponent<Graphic>();
            if (g == null || !g.raycastTarget || !_seen.Add(g.GetInstanceID())) continue;
            var cv = g.canvas != null ? g.canvas.rootCanvas : null; if (cv == null) continue;
            var rt = g.rectTransform; float k = cv.transform.lossyScale.x; if (k <= 0f) continue;
            float w = rt.rect.width * rt.lossyScale.x / k, h = rt.rect.height * rt.lossyScale.y / k;
            if (w <= 1f || h <= 1f) { _seen.Remove(g.GetInstanceID()); continue; }   // not laid out yet
            if (w >= MIN_PX && h >= MIN_PX) continue;
            float gx = Mathf.Min(MAX_GROW, Mathf.Max(0f, (MIN_PX - w) * 0.5f)), gy = Mathf.Min(MAX_GROW, Mathf.Max(0f, (MIN_PX - h) * 0.5f));
            float sx = rt.lossyScale.x / k, sy = rt.lossyScale.y / k;   // padding is in the graphic's local units
            var p = g.raycastPadding;
            g.raycastPadding = new Vector4(Mathf.Min(p.x, -gx / sx), Mathf.Min(p.y, -gy / sy), Mathf.Min(p.z, -gx / sx), Mathf.Min(p.w, -gy / sy));
            if (_auditLog) Debug.Log($"[TouchAudit] {sel.name} {w:0}x{h:0} -> {w + 2 * gx:0}x{h + 2 * gy:0}");
        }
    }

    void Start() { _auditLog = Application.isEditor || (Application.absoluteURL ?? "").Contains("touchaudit"); }

    void Update()
    {
        if ((_sweepT -= Time.unscaledDeltaTime) <= 0f) { _sweepT = 0.75f; Sweep(); }
        bool down = false, held = false; Vector2 pos = default;
        var ts = UnityEngine.InputSystem.Touchscreen.current;
        var m  = UnityEngine.InputSystem.Mouse.current;
        if (ts != null && ts.primaryTouch.press.isPressed)
        { held = true; down = ts.primaryTouch.press.wasPressedThisFrame; pos = ts.primaryTouch.position.ReadValue(); }
        else if (m != null && m.leftButton.isPressed)
        { held = true; down = m.leftButton.wasPressedThisFrame; pos = m.position.ReadValue(); }

        if (down) Press(pos);
        if (_held && !held) { _held = false; _t0 = Time.unscaledTime; }   // release -> overshoot phase
    }

    void Press(Vector2 pos)
    {
        var es = EventSystem.current; if (es == null) return;
        if (_ped == null || _pedEs != es) { _ped = new PointerEventData(es); _pedEs = es; }
        _ped.position = pos; _hits.Clear();
        es.RaycastAll(_ped, _hits);
        if (_hits.Count == 0) return;
        var sel = _hits[0].gameObject.GetComponentInParent<Selectable>();
        if (sel == null || !sel.IsInteractable() || !(sel is Button || sel is Toggle)) return;
        Sfx.Play("click", 0.7f);
        Haptics.Buzz(0);
        if (sel.GetComponent<ButtonHover>() != null) return;   // animates itself
        var rt = sel.transform as RectTransform; if (rt == null) return;
        if (_anim && _rt != null && _rt != rt) _rt.localScale = _base;   // finish the previous one cleanly
        if (!_anim || _rt != rt) _base = rt.localScale;
        _rt = rt; _held = true; _anim = true; _t0 = Time.unscaledTime;
    }

    void LateUpdate()
    {
        if (!_anim) return;
        if (_rt == null || !_rt.gameObject.activeInHierarchy) { if (_rt != null) _rt.localScale = _base; _anim = false; _held = false; return; }
        float k, t = Time.unscaledTime - _t0;
        if (Opts.ReduceMotion) k = _held ? PRESS : 1f;
        else if (_held) k = Mathf.Lerp(1f, PRESS, Mathf.Clamp01(t / DOWN_T));
        else k = Spring(t / UP_T);
        if (!_held && t >= UP_T) { _rt.localScale = _base; _anim = false; return; }
        _rt.localScale = new Vector3(_base.x * k, _base.y * k, _base.z);
    }

    /// release curve 0.94 -> 1.045 (35 %) -> 1.0 (100 %)
    public static float Spring(float u)
    {
        u = Mathf.Clamp01(u);
        if (u < 0.35f) { float a = u / 0.35f; return Mathf.Lerp(PRESS, OVER, 1f - (1f - a) * (1f - a)); }
        float b = (u - 0.35f) / 0.65f; return Mathf.Lerp(OVER, 1f, b * b * (3f - 2f * b));
    }
}
