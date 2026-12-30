using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;

/// <summary>
/// Builds an on-screen virtual gamepad (Left / Right / Jump / Dash) and writes
/// the pressed state into the TouchInput static class each frame.
///
/// Placed in the scene by SceneSetup.CreateUI().
/// Runs at execution order -50 so TouchInput is populated before
/// PlayerController.Update() (default order 0) reads it.
/// </summary>
[DefaultExecutionOrder(-50)]
public class TouchControlsOverlay : MonoBehaviour
{
    public static TouchControlsOverlay Instance;

    // ── Raw button state (set by EventTrigger callbacks) ──────────────────
    bool _moveLeft, _moveRight;
    bool _jumpHeld;
    bool _atkDownBuf, _skDownBuf, _atkHeld; bool _jumpDownBuf, _jumpUpBuf, _dashDownBuf, _dashHeld, _dashHeldPtr, _jumpUpNext;
    bool _prevJumpHeld;

    GameObject _controls;   // the on-screen buttons — shown only during gameplay

    // ── Layout customization (Settings ▸ CONTROLS LAYOUT): drag to move, -/+ to resize, saved ──
    readonly Dictionary<string, RectTransform> _btns = new Dictionary<string, RectTransform>();
    readonly Dictionary<string, Vector2> _defPos = new Dictionary<string, Vector2>();
    readonly Dictionary<string, Vector2> _defSize = new Dictionary<string, Vector2>();
    readonly Dictionary<string, Vector2> _defAnchor = new Dictionary<string, Vector2>();
    // S1 part 3: the saved layout is kept right-handed at 100 % size; size %, left-hand mirror are applied on top
    readonly Dictionary<string, Vector2> _basePos = new Dictionary<string, Vector2>();
    readonly Dictionary<string, float> _baseScale = new Dictionary<string, float>();
    bool _moveVisible = true, _trying;
    RectTransform _stick, _knob; int _stickId = -1;
    GameObject _tryDim; Text[] _tryChips; float[] _tryLit = new float[4];
    bool _editing, _wasVisible;
    RectTransform _sel;
    GameObject _editDim, _editBar;
    Canvas _canvas;
    public bool IsEditing => _editing;
    public bool Busy => _editing || _trying;   // U62: layout editor / TRY IT own Esc
    // U57: real touch presses on JUMP / DASH (the ghost-thumb hints count them) + access to the live buttons
    public static int JumpTaps, DashTaps;
    public RectTransform Btn(string n) => _btns.TryGetValue(n, out var r) ? r : null;
    public bool ControlsShown => _controls != null && _controls.activeInHierarchy && !_editing && !_trying;

    // ── Lifecycle ─────────────────────────────────────────────────────────

    void Awake()
    {
        Instance = this;
        BuildCanvas();
        gameObject.AddComponent<TouchHints>();
        SetVisible(false);   // hidden in menus; RaceManager shows it in-game
    }

    /// Hide the pause button where there is no PauseManager (map-editor test mode).
    public void SetPauseVisible(bool v)
    {
        _pauseWant = v;
        var t = _controls != null ? _controls.transform.Find("TC_Pause") : null;
        if (t != null) t.gameObject.SetActive(v && !_desk);
    }

    /// D1 spectating: hide the move/jump/dash buttons but keep the pause button.
    public void SetMoveButtonsVisible(bool v)
    {
        if (!v) ResetState();
        _moveVisible = v;
        ApplyMoveScheme();
    }

    // ── S1 part 3: Settings ▸ Controls ──────────────────────────────────────
    /// size %, opacity, arrows/joystick, left-hand mirror, dash pips — called whenever one of them changes
    public void ApplyOptions()
    {
        ApplyLayout();
        SetOpacity(Opts.CtlAlpha);
        ApplyMoveScheme();
        if (_pipFill != null) for (int i = 0; i < _pipFill.Length; i++) if (_pipFill[i] != null) _pipFill[i].transform.parent.gameObject.SetActive(Opts.On("c_pips"));
    }

    void ApplyMoveScheme()
    {
        bool joy = Opts.Joystick && !_editing;
        foreach (var k in new[] { "Left", "Right", "Jump", "Dash" })
            if (_btns.TryGetValue(k, out var rt) && rt != null) rt.gameObject.SetActive(_moveVisible && !_desk && !(joy && (k == "Left" || k == "Right")));
        _atkModeShown = null; _skShown = null;   // AttackVisual / SkillVisual re-apply the combat button visibility
        if (_stick != null) _stick.gameObject.SetActive(_moveVisible && joy && !_desk);
        if (!joy) { _stickId = -1; if (_knob) _knob.anchoredPosition = Vector2.zero; }
    }

    float SizeMul(string n) => n == "Pause" ? 1f : Opts.CtlSize;
    bool Mirrored(string n) => n != "Pause" && Opts.LeftHanded;
    /// mirrored: ◀ takes ▶'s mirrored spot and vice versa, so the arrows keep their order (◀ left of ▶)
    string Src(string n) => !Opts.LeftHanded ? n : n == "Left" ? "Right" : n == "Right" ? "Left" : n;

    void ApplyLayout()
    {
        foreach (var kv in _btns)
        {
            string n = kv.Key; var rt = kv.Value; if (rt == null) continue;
            var a = _defAnchor[n]; bool m = Mirrored(n);
            rt.anchorMin = rt.anchorMax = new Vector2(m ? 1f - a.x : a.x, a.y);
            string sn = Src(n);
            var p = _basePos[sn]; if (m) p.x = -p.x;
            rt.anchoredPosition = p;
            rt.sizeDelta = _defSize[n] * _baseScale[sn] * SizeMul(n);
            ClampOnScreen(rt);
            rt.localScale = Vector3.one;
        }
        PlaceStick();
        if (_desk) DeskPlace();
    }

    /// the joystick sits where the ◀ ▶ pair is (same anchors, centred between them)
    void PlaceStick()
    {
        if (_stick == null || !_btns.TryGetValue("Left", out var L) || !_btns.TryGetValue("Right", out var R)) return;
        _stick.anchorMin = _stick.anchorMax = L.anchorMin;
        _stick.anchoredPosition = (L.anchoredPosition + R.anchoredPosition) * 0.5f;
        float d = Mathf.Max(L.sizeDelta.x * 1.9f, Mathf.Abs(R.anchoredPosition.x - L.anchoredPosition.x) + L.sizeDelta.x * 0.9f);
        _stick.sizeDelta = new Vector2(d, d);
        if (_knob) _knob.sizeDelta = new Vector2(d * 0.42f, d * 0.42f);
    }

    void BuildStick()
    {
        var go = new GameObject("TC_Stick", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(_controls.transform, false);
        _stick = (RectTransform)go.transform; _stick.pivot = new Vector2(0.5f, 0.5f);
        var img = go.GetComponent<Image>(); img.raycastTarget = false;
        var btnTex = Resources.Load<Texture2D>("UI/tc_btn");
        if (btnTex != null) img.sprite = Sprite.Create(btnTex, new Rect(0, 0, btnTex.width, btnTex.height), new Vector2(.5f, .5f), 100f);
        img.color = new Color(1f, 1f, 1f, 0.6f);
        // ◀ ▶ hints inside the ring
        foreach (var (res, x) in new[] { ("UI/ic_left", 0.17f), ("UI/ic_right", 0.83f) })
        {
            var t = Resources.Load<Texture2D>(res); if (t == null) continue;
            var ic = new GameObject("Hint", typeof(RectTransform), typeof(RawImage)); ic.transform.SetParent(_stick, false);
            var r = (RectTransform)ic.transform; r.anchorMin = new Vector2(x - 0.09f, 0.41f); r.anchorMax = new Vector2(x + 0.09f, 0.59f); r.offsetMin = r.offsetMax = Vector2.zero;
            var raw = ic.GetComponent<RawImage>(); raw.texture = t; raw.color = new Color(1f, 1f, 1f, 0.55f); raw.raycastTarget = false;
        }
        var k = new GameObject("Knob", typeof(RectTransform), typeof(Image)); k.transform.SetParent(_stick, false);
        _knob = (RectTransform)k.transform; _knob.anchorMin = _knob.anchorMax = _knob.pivot = new Vector2(0.5f, 0.5f);
        var ki = k.GetComponent<Image>(); ki.sprite = Dot(); ki.color = new Color(1f, 0.82f, 0.9f, 0.85f); ki.raycastTarget = false;
        var ol = k.AddComponent<Outline>(); ol.effectColor = new Color(0.35f, 0.08f, 0.22f, 0.6f); ol.effectDistance = new Vector2(3, -3);
    }

    /// joystick: a touch that starts on the ring owns it until lifted; x beyond the dead zone = run
    void StickInput(int id, Vector2 p, bool began, ref bool l, ref bool r)
    {
        if (_stick == null || !_stick.gameObject.activeInHierarchy) return;
        var c = new Vector3[4]; _stick.GetWorldCorners(c);
        Vector2 ctr = (c[0] + c[2]) * 0.5f; float rad = (c[2].x - c[0].x) * 0.5f;
        if (_stickId != id)
        {
            if (!(began || _stickId < 0) || Vector2.Distance(p, ctr) > rad * 1.25f) return;
            _stickId = id;
        }
        Vector2 d = (p - ctr) / Mathf.Max(1f, rad * 0.62f);
        if (d.magnitude > 1f) d.Normalize();
        float dz = Mathf.Max(0.06f, Opts.DeadZone);
        if (d.x < -dz) l = true; else if (d.x > dz) r = true;
        if (_knob) _knob.anchoredPosition = d * (_stick.sizeDelta.x * 0.29f);
    }
    void StickRelease() { _stickId = -1; if (_knob) _knob.anchoredPosition = Vector2.zero; }

    /// Make sure an overlay exists (scenes other than SampleScene, e.g. the map editor).
    public static TouchControlsOverlay Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("TouchControls");
        return go.AddComponent<TouchControlsOverlay>();
    }

    /// Show/hide the on-screen control buttons (follows the HUD).
    public void SetVisible(bool v)
    {
        _want = v;
        if (_editing || _trying) { _wasVisible = v; return; }
        if (!v) ResetState();   // never carry a held button into the menu / next countdown
        bool show = v && TouchMode;   // U60: keyboard/mouse devices get key hints instead of on-screen buttons
        // playtest P3: desktop keeps a compact combat HUD (ATTACK / weapon / SKILL with J / K key caps), nothing else
        SetDesk(v && !show);
        if (_controls != null) _controls.SetActive(show || _desk);
        KeyHints(v && !show);
    }

    // ── playtest 12-28 P3: desktop combat HUD ──────────────────────────────
    bool _desk, _pauseWant = true;
    const float DESK_SCALE = 0.76f;
    void SetDesk(bool on)
    {
        if (_desk == on) return;
        _desk = on;
        if (_controls != null) { var p = _controls.transform.Find("TC_Pause"); if (p != null) p.gameObject.SetActive(_pauseWant && !on); }
        ApplyMoveScheme();
        ApplyLayout();   // restores the touch spots + scale, or places the desk pair (DeskPlace)
        foreach (var n in new[] { "Attack", "Skill" }) { var k = KeyCap(n); if (k != null) k.SetActive(on); }
    }
    /// bottom-right, side by side, smaller than on a phone: ATTACK [J] then SKILL [K] at the edge
    void DeskPlace()
    {
        if (_atkRt != null) { _atkRt.anchorMin = _atkRt.anchorMax = new Vector2(1f, 0f); _atkRt.sizeDelta = _defSize["Attack"]; _atkRt.anchoredPosition = new Vector2(-262f, 104f); _atkRt.localScale = Vector3.one * DESK_SCALE; }
        if (_skRt != null) { _skRt.anchorMin = _skRt.anchorMax = new Vector2(1f, 0f); _skRt.sizeDelta = _defSize["Attack"]; _skRt.anchoredPosition = new Vector2(-100f, 104f); _skRt.localScale = Vector3.one * DESK_SCALE; }
    }
    /// a keyboard key cap on the button's upper-left rim (desk only)
    GameObject KeyCap(string n)
    {
        if (!_btns.TryGetValue(n, out var b) || b == null) return null;
        var tr = b.Find("KeyCap"); if (tr != null) return tr.gameObject;
        var go = new GameObject("KeyCap", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform; rt.SetParent(b, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.12f, 0.88f); rt.sizeDelta = new Vector2(62, 62);
        var im = go.GetComponent<Image>(); im.sprite = UIKit.Round(); im.type = Image.Type.Sliced; im.color = new Color(0.98f, 0.95f, 0.88f, 1f); im.raycastTarget = false;
        var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0.25f, 0.1f, 0.2f, 0.9f); sh.effectDistance = new Vector2(0, -5);
        var tg = new GameObject("T", typeof(RectTransform), typeof(Text));
        var trt = (RectTransform)tg.transform; trt.SetParent(rt, false); trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        var t = tg.GetComponent<Text>(); t.font = Resources.Load<Font>("Fonts/RussoOne") ?? UIKit.Font(); t.fontSize = 40; t.alignment = TextAnchor.MiddleCenter;
        t.color = new Color(0.22f, 0.1f, 0.18f, 1f); t.raycastTarget = false; t.text = n == "Attack" ? "J" : "K";
        go.SetActive(false);
        return go;
    }
    /// J / K held on the keyboard flash the desk buttons like a thumb press
    void DeskKeys()
    {
        if (!_desk) return;
        var kb = UnityEngine.InputSystem.Keyboard.current; if (kb == null) return;
        Visual("Attack", _atkRt, kb.jKey.isPressed || Keybinds.Held("attack"));
        Visual("Skill", _skRt, kb.kKey.isPressed);
    }

    // ── U60 desktop vs touch ───────────────────────────────────────────────
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int SB_TouchPoints();
#else
    static int SB_TouchPoints() { return 0; }
#endif
    static int _touchKnown = -1;   // -1 unknown, 0 no touch seen yet, 1 touch device
    bool _want;
    public static bool TouchMode
    {
        get
        {
            if (_touchKnown < 0)
            {
                var u = Application.absoluteURL ?? "";
                bool force = u.Contains("touch=1"), noTouch = u.Contains("touch=0");
                _touchKnown = !noTouch && (force || Application.isMobilePlatform || SB_TouchPoints() > 0) ? 1 : 0;
            }
            return _touchKnown == 1;
        }
    }
    /// first real touch on a "desktop" (touch laptop, iPad in desktop mode the UA missed) → buttons come back
    void WatchFirstTouch()
    {
        if (_touchKnown == 1) return;
        var ts = UnityEngine.InputSystem.Touchscreen.current;
        if (ts == null || !ts.primaryTouch.press.wasPressedThisFrame) return;
        _touchKnown = 1;
        if (_want && !_editing && !_trying) { SetDesk(false); if (_controls != null) _controls.SetActive(true); KeyHints(false); }
    }

    GameObject _hints; CanvasGroup _hintsCg; float _hintsT;
    void KeyHints(bool on)
    {
        if (!on) { if (_hints != null) _hints.SetActive(false); return; }
        if (_controls == null) return;
        if (_hints == null)
        {
            _hints = new GameObject("TC_KeyHints", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            _hints.transform.SetParent(_controls.transform.parent, false);
            var r = _hints.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0f); r.anchoredPosition = new Vector2(0, 26); r.sizeDelta = new Vector2(1180, 58);
            var bg = _hints.GetComponent<Image>(); bg.color = new Color(0.08f, 0.05f, 0.12f, 0.62f); bg.raycastTarget = false;
            _hintsCg = _hints.GetComponent<CanvasGroup>(); _hintsCg.blocksRaycasts = false; _hintsCg.interactable = false;
            var t = new GameObject("T", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(_hints.transform, false);
            var tr = t.GetComponent<RectTransform>(); tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            t.font = UIKit.Font(); t.fontSize = 26; t.alignment = TextAnchor.MiddleCenter; t.color = new Color(0.96f, 0.92f, 0.82f, 0.95f);
            t.raycastTarget = false; t.fontStyle = FontStyle.Italic; t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }
        bool atk = RacerAttack.ModeOn;   // P3: the combat keys join the strip where ATTACK exists
        _hints.GetComponentInChildren<Text>(true).text = OptsText.Ru
            ? (atk ? "A / D  бег     ПРОБЕЛ  прыжок     SHIFT  рывок     J  удар     ESC  пауза" : "A / D  бег      ПРОБЕЛ  прыжок      SHIFT  рывок      ESC  пауза")
            : (atk ? "A / D  run     SPACE  jump     SHIFT  dash     J  hit     ESC  pause" : "A / D  run      SPACE  jump      SHIFT  dash      ESC  pause");
        _hints.transform.SetAsLastSibling();
        _hintsCg.alpha = 1f; _hintsT = 0f; _hints.SetActive(true);
    }
    void TickHints()
    {
        if (_hints == null || !_hints.activeSelf) return;
        _hintsT += Time.unscaledDeltaTime;   // 7 s readable, then a 1 s fade
        _hintsCg.alpha = Mathf.Clamp01(8f - _hintsT);
        if (_hintsT > 8f) _hints.SetActive(false);
    }

    /// Release everything (hidden, paused, app switched, notification centre pulled down …).
    public void ResetState()
    {
        _moveLeft = _moveRight = _jumpHeld = _prevJumpHeld = false;
        _jumpDownBuf = _jumpUpBuf = _dashDownBuf = _atkDownBuf = _skDownBuf = _atkHeld = false; _touchOn.Clear(); _own.Clear(); TouchInput.attackDown = false; TouchInput.attackHeld = false; TouchInput.skillDown = false;
        TouchInput.moveLeft = TouchInput.moveRight = TouchInput.jumpHeld = TouchInput.jumpDown = TouchInput.jumpUp = TouchInput.dashDown = TouchInput.dashHeld = false; _dashHeld = _dashHeldPtr = false;
        foreach (var kv in _btns) { var img = kv.Value != null ? kv.Value.GetComponent<Image>() : null; if (img != null) Press(kv.Value, img, false); }
        _shown.Clear();
    }
    void OnDisable() { ResetState(); }
    void OnApplicationFocus(bool f) { if (!f) ResetState(); }
    void OnApplicationPause(bool p) { if (p) ResetState(); }

    // ── Touch polling (audit 2026-12-22) ───────────────────────────────────
    // Buttons used EventTrigger enter/exit: a thumb rolling from ◀ to ▶ stopped the hero, a thumb drifting off the
    // button released it, and presses arrived a frame late. Now every frame the state is rebuilt from the touches
    // that are down: ◀/▶ are ONE zone split at their midpoint, every button has a forgiving padded hit area.
    static bool TouchPoll => UnityEngine.InputSystem.Touchscreen.current != null;
    readonly HashSet<string> _shown = new HashSet<string>();
    static bool Hit(RectTransform rt, Vector2 p, float pad, out float cx)
    {
        cx = 0f; if (rt == null || !rt.gameObject.activeInHierarchy) return false;
        var c = new Vector3[4]; rt.GetWorldCorners(c);   // overlay canvas → screen pixels
        float k = rt.lossyScale.x; pad *= k; cx = (c[0].x + c[2].x) * 0.5f;
        return p.x >= c[0].x - pad && p.x <= c[2].x + pad && p.y >= c[0].y - pad && p.y <= c[2].y + pad;
    }
    // review-2 #4: padded Jump/Dash zones overlap — a touch inside both goes to the button whose EDGE is nearer (not Jump by order)
    static float EdgeDist(RectTransform rt, Vector2 p)
    {
        var c = new Vector3[4]; rt.GetWorldCorners(c);
        Vector2 ctr = (c[0] + c[2]) * 0.5f; float rad = (c[2].x - c[0].x) * 0.5f;
        return Vector2.Distance(p, ctr) - rad;
    }
    RectTransform _atkRt, _skRt;
    // TASKS40 #12 (touch audit): padded hit areas in canvas units (× lossyScale = screen px). Before: Jump/Dash 30, Attack 20,
    // Skill 16, arrows 40 → 17-u dead strip between JUMP and DASH, 42 u between JUMP and SKILL, and a thumb landing 15 pt above
    // the arrows did nothing. Overlaps are settled by the nearest-edge rule, so wider pads never steal a press from a neighbour.
    static bool? _OldPads_u; static bool OldPads => _OldPads_u ??= (Application.absoluteURL ?? "").Contains("grip=0");   // lazy: a static initializer reading absoluteURL throws inside the editor serializer (broke level0 on iOS)
    static float PadJD => OldPads ? 30f : 48f;
    static float PadAtk => OldPads ? 20f : 28f;
    static float PadSk => OldPads ? 16f : 26f;
    static float PadMove => OldPads ? 40f : 60f;
    int Which(RectTransform J, RectTransform D, Vector2 p)
    {
        // plan #14: SKILL sits above JUMP — a touch on it (and nearer to its edge than to JUMP's) is the skill
        float pj = PadJD;
        if (_skRt != null && Hit(_skRt, p, PadSk, out _) && (!Hit(J, p, pj, out _) || EdgeDist(_skRt, p) < EdgeDist(J, p))) return 4;
        bool hj = Hit(J, p, pj, out _), hd = Hit(D, p, pj, out _);
        // combat slice 1: the ATTACK button joins the same nearest-edge rule (smaller pad: it sits between the two)
        bool ha = _atkRt != null && Hit(_atkRt, p, PadAtk, out _);
        if (ha && (hj || hd))
        {
            float ea = EdgeDist(_atkRt, p);
            if ((!hj || ea < EdgeDist(J, p)) && (!hd || ea < EdgeDist(D, p))) return 3;
        }
        else if (ha) return 3;
        if (hj && hd) return EdgeDist(J, p) <= EdgeDist(D, p) ? 1 : 2;
        return hj ? 1 : hd ? 2 : 0;
    }
    RectTransform BtnOf(int q, RectTransform J, RectTransform D) => q == 1 ? J : q == 2 ? D : q == 3 ? _atkRt : q == 4 ? _skRt : null;
    /// ◀ ▶ zone: −1 left, +1 right, 0 none / centre band. grip = this touch already steers (it began on the arrows): the zone then
    /// reaches the screen's left edge, one button width right of ▶ and two button heights above them, so a drifting thumb keeps running.
    static int MoveSide(RectTransform L, RectTransform R, Vector2 p, bool grip)
    {
        if (L == null || R == null || !L.gameObject.activeInHierarchy || !R.gameObject.activeInHierarchy) return 0;
        var a = new Vector3[4]; var b = new Vector3[4]; L.GetWorldCorners(a); R.GetWorldCorners(b);
        float k = L.lossyScale.x, pad = PadMove * k;
        float x0 = Mathf.Min(a[0].x, b[0].x), x1 = Mathf.Max(a[2].x, b[2].x), y0 = Mathf.Min(a[0].y, b[0].y), y1 = Mathf.Max(a[2].y, b[2].y);
        float bw = a[2].x - a[0].x, bh = a[2].y - a[0].y;
        bool rightSide = (x0 + x1) * 0.5f > Screen.width * 0.5f;   // left-hand mirror: the arrows sit bottom-right
        float gx0 = rightSide ? x0 - Mathf.Max(pad, bw) : Mathf.Min(0f, x0 - pad), gx1 = rightSide ? Mathf.Max(Screen.width, x1 + pad) : x1 + Mathf.Max(pad, bw);
        bool inside = grip
            ? p.x >= gx0 && p.x <= gx1 && p.y >= y0 - pad - bh && p.y <= y1 + Mathf.Max(pad, 2f * bh)
            : p.x >= x0 - pad && p.x <= x1 + pad && p.y >= y0 - pad && p.y <= y1 + pad;
        if (!inside) return 0;
        float mid = ((a[0].x + a[2].x) * 0.5f + (b[0].x + b[2].x) * 0.5f) * 0.5f, band = 8f * k;
        bool leftOfRight = a[0].x <= b[0].x;   // left-hand mirror keeps ◀ left of ▶ (Src swap), but stay safe
        if (p.x < mid - band) return leftOfRight ? -1 : 1;
        if (p.x > mid + band) return leftOfRight ? 1 : -1;
        return 0;
    }
    /// a finger that pressed JUMP / DASH / ATTACK and drifts off it keeps the hold (full jump height, big dash, fist repeat)
    /// while it stays within 1.5 radii of that button's edge and is not on another button
    static bool StillNear(RectTransform rt, Vector2 p)
    {
        if (rt == null || !rt.gameObject.activeInHierarchy) return false;
        var c = new Vector3[4]; rt.GetWorldCorners(c); float rad = (c[2].x - c[0].x) * 0.5f;
        return EdgeDist(rt, p) <= rad * 1.5f;
    }
    readonly Dictionary<int, int> _own = new Dictionary<int, int>();   // touchId → 1..4 button it pressed, 5 = steering
    public static int GripHolds, GripMoves;   // counters for the touch lab
    void PollTouches()
    {
        var ts = UnityEngine.InputSystem.Touchscreen.current;
        if (ts == null || _controls == null || !_controls.activeInHierarchy || _editing) return;
        if (!_trying && PauseManager.Instance != null && PauseManager.Instance.IsPaused) { if (_moveLeft || _moveRight || _jumpHeld) ResetState(); return; }
        _btns.TryGetValue("Left", out var L); _btns.TryGetValue("Right", out var R);
        _btns.TryGetValue("Jump", out var J); _btns.TryGetValue("Dash", out var D);
        bool l = false, r = false, j = false, d = false, a = false, sk = false;
        _seen.Clear();
        bool stickHeld = false;
        foreach (var t in ts.touches)
        {
            // task 44 (G4c): query wasPressedThisFrame for EVERY slot first — Input System 1.17 then tracks presses per
            // state event, so a quick thumb tap that went down AND up between two frames (30-80 ms taps at 30 fps) still counts
            bool tapNow = t.press.wasPressedThisFrame;
            if (!t.press.isPressed)
            {
                if (tapNow)
                {
                    int q = Which(J, D, t.position.ReadValue());
                    if (q == 1) { _jumpDownBuf = true; _jumpUpNext = true; Haptics.Buzz(0); JumpTaps++; }   // release lands next frame → short hop still applies
                    else if (q == 2) { _dashDownBuf = true; Haptics.Buzz(1); DashTaps++; }
                    else if (q == 3) { _atkDownBuf = true; Haptics.Buzz(1); }
                    else if (q == 4) { _skDownBuf = true; Haptics.Buzz(1); }
                }
                continue;
            }
            Vector2 p = t.position.ReadValue();
            // P0 (Kris 21:51): a finger SLIDING onto Jump/Dash (held, not lifted) presses it, like a fresh tap
            int id = t.touchId.ReadValue(); _seen.Add(id);
            _touchOn.TryGetValue(id, out int was);
            int now = Which(J, D, p);
            _touchOn[id] = now;
            _own.TryGetValue(id, out int own);
            // #12: a thumb wobbling back onto the button it is still holding (grip) is NOT a fresh press
            bool back = !OldPads && was == 0 && now != 0 && now == own;
            bool down = t.press.wasPressedThisFrame || (now != 0 && now != was && !back);
            if (now == 0) { StickInput(id, p, t.press.wasPressedThisFrame, ref l, ref r); if (_stickId == id) stickHeld = true; }
            int side = MoveSide(L, R, p, false);
            if (side == 0 && now == 0 && own == 5 && !OldPads) { side = MoveSide(L, R, p, true); if (side != 0) GripMoves++; }
            if (side < 0) l = true; else if (side > 0) r = true;
            if (now != 0) own = now; else if (side != 0 || MoveSide(L, R, p, false) != 0 || (own == 5 && MoveSide(L, R, p, true) != 0)) own = 5;
            else if (own >= 1 && own <= 4 && (OldPads || !StillNear(BtnOf(own, J, D), p))) own = 0;
            _own[id] = own;
            if (now == 0 && !OldPads && own >= 1 && own <= 3)
            {   // drifted off the button it pressed: keep holding it (no new press)
                GripHolds++;
                if (own == 1) j = true; else if (own == 2) d = true; else a = true;
            }
            if (Lab) LabTouch(id, p, now, own, t.press.wasPressedThisFrame);
            if (now == 1) { j = true; if (down) { _jumpDownBuf = true; Haptics.Buzz(0); JumpTaps++; } }
            else if (now == 2) { d = true; if (down) { _dashDownBuf = true; Haptics.Buzz(1); DashTaps++; } }
            else if (now == 3) { a = true; if (down) { _atkDownBuf = true; Haptics.Buzz(1); } }
            else if (now == 4) { sk = true; if (down) { _skDownBuf = true; Haptics.Buzz(1); } }
        }
        if (!stickHeld && _stickId >= 0) StickRelease();
        if (_touchOn.Count > _seen.Count) { _gone.Clear(); foreach (var k in _touchOn.Keys) if (!_seen.Contains(k)) _gone.Add(k); foreach (var k in _gone) { _touchOn.Remove(k); _own.Remove(k); } }
        _moveLeft = l; _moveRight = r; _jumpHeld = j; _dashHeld = d; _atkHeld = a;
        Visual("Left", L, l); Visual("Right", R, r); Visual("Jump", J, j); Visual("Attack", _atkRt, a); Visual("Skill", _skRt, sk);
    }
    // ── TASKS40 #12 touch lab (?touchlab=1): latency log + hit-zone map overlay ─────────────────────────────
    static bool? _Lab_u; static bool Lab => _Lab_u ??= (Application.absoluteURL ?? "").Contains("touchlab=1");   // lazy: a static initializer reading absoluteURL throws inside the editor serializer (broke level0 on iOS)
    int _labF = -1, _labVelF, _labMoveF; float _labT, _labY0, _labPosT, _labPk = -1f; int _labOwn = -1;
    void LabTouch(int id, Vector2 p, int now, int own, bool began)
    {
        if (own != _labOwn) { Debug.Log($"[TouchLab] touch {id} at {p.x:F0},{p.y:F0} on={now} owner={own}"); _labOwn = own; }
        if (began && now == 1 && _hpc != null) { _labF = Time.frameCount; _labT = Time.realtimeSinceStartup; _labY0 = _hpc.transform.position.y; _labVelF = _labMoveF = -1; _labPk = 0f; }
    }
    void LateUpdate()
    {
        if (!Lab) return;
        LabMap();
        if (_hpc == null) return;
        var rb = _hpc.GetComponent<Rigidbody2D>();
        _labPosT -= Time.unscaledDeltaTime;
        if (_labPosT <= 0f) { _labPosT = 0.25f; var hp = _hpc.transform.position; Debug.Log($"[TouchLab] pos {hp.x:F2},{hp.y:F2} L={(TouchInput.moveLeft ? 1 : 0)} R={(TouchInput.moveRight ? 1 : 0)} J={(TouchInput.jumpHeld ? 1 : 0)} grips={GripHolds}/{GripMoves} taps={JumpTaps}/{DashTaps}"); }
        if (_labPk >= 0f) { float dy = _hpc.transform.position.y - _labY0; if (dy > _labPk) _labPk = dy; if (rb != null && rb.linearVelocity.y < -0.5f && _labPk > 0.2f) { Debug.Log($"[TouchLab] peak +{_labPk:F2} u"); _labPk = -1f; } }
        if (_labF < 0) return;
        if (_labVelF < 0 && rb != null && rb.linearVelocity.y > 3f) _labVelF = Time.frameCount;
        if (_labMoveF < 0 && _hpc.transform.position.y - _labY0 > 0.03f) _labMoveF = Time.frameCount;
        if (_labMoveF >= 0 || Time.frameCount - _labF > 30)
        {
            Debug.Log($"[TouchLab] JUMP press f={_labF} → velocity +{_labVelF - _labF} fr, visible rise +{_labMoveF - _labF} fr = {(Time.realtimeSinceStartup - _labT) * 1000f:F0} ms (dt {Time.unscaledDeltaTime * 1000f:F0} ms)");
            _labF = -1;
        }
    }
    RawImage _map; float _mapT; Vector2Int _mapScr;
    void LabMap()
    {
        if (_controls == null || !_controls.activeInHierarchy || _editing) { if (_map != null) _map.enabled = false; return; }
        _mapT -= Time.unscaledDeltaTime;
        if (_map != null && _mapT > 0f && _mapScr == new Vector2Int(Screen.width, Screen.height)) { _map.enabled = true; return; }
        _mapT = 5f; _mapScr = new Vector2Int(Screen.width, Screen.height);
        _btns.TryGetValue("Left", out var L); _btns.TryGetValue("Right", out var R); _btns.TryGetValue("Jump", out var J); _btns.TryGetValue("Dash", out var D);
        const int S = 4; int w = Mathf.Max(1, Screen.width / S), h = Mathf.Max(1, Screen.height / S);
        var tex = _map != null ? (Texture2D)_map.texture : null;
        if (tex == null || tex.width != w || tex.height != h) { tex = new Texture2D(w, h, TextureFormat.RGBA32, false); tex.filterMode = FilterMode.Point; tex.wrapMode = TextureWrapMode.Clamp; }
        var px = new Color32[w * h];
        var col = new[] { new Color32(0, 0, 0, 0), new Color32(255, 199, 13, 150), new Color32(233, 30, 99, 150), new Color32(255, 110, 40, 150), new Color32(160, 90, 255, 150) };
        Color32 cl = new Color32(40, 140, 255, 150), cr = new Color32(0, 230, 210, 150), dead = new Color32(255, 40, 40, 60);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            var p = new Vector2(x * S + S * 0.5f, y * S + S * 0.5f);
            int q = Which(J, D, p); Color32 c = col[q];
            if (q == 0) { int sd = MoveSide(L, R, p, false); if (sd != 0) c = sd < 0 ? cl : cr; }
            if (c.a == 0)
            {   // grip-only area (lighter, striped): a held thumb keeps working here, a fresh touch does not
                bool stripe = ((x + y) / 3) % 2 == 0;
                int sg = OldPads ? 0 : MoveSide(L, R, p, true);
                if (sg != 0 && stripe) c = sg < 0 ? new Color32(40, 140, 255, 70) : new Color32(0, 230, 210, 70);
                else if (!OldPads && stripe && (StillNear(J, p) || StillNear(D, p))) c = StillNear(J, p) ? new Color32(255, 199, 13, 60) : new Color32(233, 30, 99, 60);
            }
            px[y * w + x] = c;
        }
        tex.SetPixels32(px); tex.Apply();
        if (_map == null)
        {
            var go = new GameObject("TouchLabMap", typeof(RectTransform)); go.transform.SetParent(_controls.transform, false); go.transform.SetAsFirstSibling();
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            _map = go.AddComponent<RawImage>(); _map.raycastTarget = false;
            // the overlay canvas may be inset (HudLayout safe-area fit) — stretch to the whole screen
            var cv = _canvas != null ? (RectTransform)_canvas.transform : null;
            if (cv != null) { go.transform.SetParent(cv, false); go.transform.SetAsFirstSibling(); }
        }
        _map.texture = tex; _map.enabled = true;
        var sz = new System.Text.StringBuilder($"[TouchLab] screen {Screen.width}x{Screen.height} grip={(OldPads ? 0 : 1)}");
        foreach (var kv in _btns) if (kv.Value != null && kv.Value.gameObject.activeInHierarchy)
        { var c4 = new Vector3[4]; kv.Value.GetWorldCorners(c4); sz.Append($" | {kv.Key} d={c4[2].x - c4[0].x:F0}px c={(c4[0].x + c4[2].x) * 0.5f:F0},{(c4[0].y + c4[2].y) * 0.5f:F0}"); }
        Debug.Log(sz.ToString());
    }
    readonly Dictionary<int, int> _touchOn = new Dictionary<int, int>();
    readonly HashSet<int> _seen = new HashSet<int>(); readonly List<int> _gone = new List<int>();
    void Visual(string key, RectTransform rt, bool down)
    {
        if (rt == null || _shown.Contains(key) == down) return;
        if (down) _shown.Add(key); else _shown.Remove(key);
        var img = rt.GetComponent<Image>(); if (img != null) Press(rt, img, down);
    }

    static bool Polled(RectTransform rt) => rt != null && (rt.name.EndsWith("Left") || rt.name.EndsWith("Right") || rt.name.EndsWith("Jump") || rt.name.EndsWith("Attack") || rt.name.EndsWith("Skill"));

    PlayerController _hpc; float _hpcT; float _lastReady = 1f;
    void DashCooldownVisual()
    {
        if (_controls == null || !_controls.activeInHierarchy || !_btns.TryGetValue("Dash", out var d) || d == null) return;
        if (_hpc == null || !_hpc.isActiveAndEnabled)
        {
            _hpcT -= Time.unscaledDeltaTime; if (_hpcT > 0f) return; _hpcT = 1f;
            foreach (var pc in FindObjectsByType<PlayerController>(FindObjectsSortMode.None)) if (pc.isActiveAndEnabled) { _hpc = pc; break; }
            if (_hpc == null) return;
        }
        float r = _hpc.DashReady01;
        DashPips(d, _hpc.DashCharges);
        // dim the icon while cooling down; pop when ready again
        for (int i = 0; i < d.childCount; i++)
        {
            if (d.GetChild(i).name.StartsWith("Pip")) continue;
            var g = d.GetChild(i).GetComponent<Graphic>(); if (g == null) continue;
            var c = g.color; c.a = r >= 1f ? 1f : 0.3f + 0.4f * r; g.color = c;
        }
        if (_lastReady < 1f && r >= 1f) StartCoroutine(PopDash(d));
        _lastReady = r;
    }
    // dash v3: two charge pips above the dash icon (full = bright pink, refilling = radial fill)
    Image[] _pipFill; static Sprite _dot;
    static Sprite Dot()
    {
        if (_dot != null) return _dot;
        const int N = 48; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float dd = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f));
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(N / 2f - 1f - dd)));
        }
        tex.Apply(); _dot = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100f);
        return _dot;
    }
    void DashPips(RectTransform d, float charges)
    {
        if (_pipFill == null || _pipFill[0] == null)
        {
            Dot();
            _pipFill = new Image[1];   // KRIS 12-27 11:4x: one dash charge → one pip
            for (int i = 0; i < 1; i++)
            {
                var bg = new GameObject("PipBg" + i, typeof(RectTransform), typeof(Image));
                var brt = (RectTransform)bg.transform; brt.SetParent(d, false);
                brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f); brt.sizeDelta = new Vector2(26, 26);
                brt.anchoredPosition = new Vector2(0f, 6f);
                var bi = bg.GetComponent<Image>(); bi.sprite = _dot; bi.color = new Color(0.12f, 0.06f, 0.12f, 0.75f); bi.raycastTarget = false;
                var fg = new GameObject("PipFill" + i, typeof(RectTransform), typeof(Image));
                var frt = (RectTransform)fg.transform; frt.SetParent(brt, false);
                frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0.5f); frt.sizeDelta = new Vector2(19, 19); frt.anchoredPosition = Vector2.zero;
                var fi = fg.GetComponent<Image>(); fi.sprite = _dot; fi.raycastTarget = false;
                fi.type = Image.Type.Filled; fi.fillMethod = Image.FillMethod.Radial360; fi.fillOrigin = (int)Image.Origin360.Top; fi.fillClockwise = true;
                _pipFill[i] = fi; bg.name = "PipBg" + i;
                bg.SetActive(Opts.On("c_pips"));
            }
        }
        for (int i = 0; i < _pipFill.Length; i++)
        {
            float f = Mathf.Clamp01(charges - i);
            _pipFill[i].fillAmount = f;
            _pipFill[i].color = f >= 1f ? new Color(1f, 0.824f, 0.227f, 1f) : new Color(1f, 1f, 1f, 0.55f);
        }
    }
    System.Collections.IEnumerator PopDash(RectTransform d)
    {
        float t = 0f;
        while (t < 0.2f) { t += Time.unscaledDeltaTime; float k = 1f + 0.18f * Mathf.Sin(t / 0.2f * Mathf.PI); d.localScale = new Vector3(k, k, 1f); yield return null; }
        d.localScale = Vector3.one;
    }

    // combat slice 1: ATTACK shown only where the mode allows it; dim while locked out; 3 string pips above it
    /// KRIS 12-28 03:5x: a short caption under ATTACK / SKILL (УДАР · БАМБУК ×3 · СИЛА)
    Text Caption(RectTransform btn)
    {
        var tr = btn.Find("Cap"); if (tr != null) return tr.GetComponent<Text>();
        var go = new GameObject("Cap", typeof(RectTransform), typeof(Text));
        var rt = (RectTransform)go.transform; rt.SetParent(btn, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(260, 38); rt.anchoredPosition = new Vector2(0f, -2f);
        var t = go.GetComponent<Text>(); t.font = Resources.Load<Font>("Fonts/RussoOne") ?? UIKit.Font(); t.fontSize = 27;
        t.alignment = TextAnchor.UpperCenter; t.color = Color.white; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.85f); ol.effectDistance = new Vector2(2, -2);
        return t;
    }
    bool? _atkModeShown; RacerAttack _hatk; Image[] _atkPips; Image _atkIcon; Sprite _atkIconSpr; int _atkIconKind = -2;   // -2: the first frame applies (a fresh icon with no sprite showed as a white square)
    void AttackVisual()
    {
        if (_atkRt == null || _controls == null) return;
        bool show = _editing || (_moveVisible && RacerAttack.ModeOn);
        if (_atkModeShown != show) { _atkModeShown = show; _atkRt.gameObject.SetActive(show); }
        if (!show || _editing) return;
        if (_hatk == null || !_hatk.isActiveAndEnabled) { _hatk = _hpc != null ? _hpc.GetComponent<RacerAttack>() : null; if (_hatk == null) return; }
        // KRIS 12-28 18:3x: the bare fist is unlimited — never dim it between punches (only weapons / lunge / slam show a cooldown)
        float r = !RacerAttack.Allowed ? 0.35f : _hatk.WeaponKind < 0 && _hatk.FistBusy ? 1f : _hatk.Ready01;
        for (int i = 0; i < _atkRt.childCount; i++)
        {
            var ch = _atkRt.GetChild(i); if (ch.name.StartsWith("APip") || ch.name == "Cap" || ch.name == "KeyCap") continue;
            var g = ch.GetComponent<Graphic>(); if (g == null) continue;
            var c = g.color; c.a = r >= 1f ? 1f : 0.3f + 0.4f * r; g.color = c;
        }
        if (_atkPips == null)
        {
            Dot(); _atkPips = new Image[ComboTable.MAX_STEPS];
            for (int i = 0; i < _atkPips.Length; i++)
            {
                var go = new GameObject("APip" + i, typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform; rt.SetParent(_atkRt, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.sizeDelta = new Vector2(18, 18);
                rt.anchoredPosition = new Vector2((i - 2) * 24f, 10f);
                var im = go.GetComponent<Image>(); im.sprite = _dot; im.raycastTarget = false; _atkPips[i] = im;
            }
        }
        // plan #13: a pickup weapon in hand → its icon on the button, the pips = swings left (orange)
        int wk = _hatk.WeaponKind;
        if (_atkIcon == null)
        {
            var go = new GameObject("AWpnIcon", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform; rt.SetParent(_atkRt, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(108, 108); rt.anchoredPosition = Vector2.zero;
            _atkIcon = go.GetComponent<Image>(); _atkIcon.raycastTarget = false; _atkIcon.preserveAspect = true;
        }
        // KRIS 12-28 23:5x (b): the button shows the item exactly as the hero holds it (his look / skin), not the class pictogram
        var wantSpr = wk >= 0 ? (_hatk.HeldSprite ?? WeaponDefs.Icon(wk)) : null;
        if (wk != _atkIconKind || wantSpr != _atkIconSpr)
        {
            _atkIconKind = wk; _atkIconSpr = wantSpr;
            _atkIcon.gameObject.SetActive(wk >= 0);
            if (wk >= 0) { _atkIcon.sprite = wantSpr; _atkIcon.transform.SetAsLastSibling(); }
            var fist = _atkRt.Find("Icon"); if (fist != null) fist.gameObject.SetActive(wk < 0);
        }
        var cap = Caption(_atkRt);
        if (wk >= 0)
        {
            int left = _hatk.WeaponHits;
            cap.text = WeaponDefs.Name(wk) + " ×" + left; cap.color = new Color(1f, 0.78f, 0.4f, 1f);
            int maxH = Mathf.Min(5, WeaponDefs.D[wk].hits);
            for (int i = 0; i < _atkPips.Length; i++) { _atkPips[i].color = i < maxH ? (i < left ? new Color(1f, 0.55f, 0.15f, 1f) : new Color(1f, 1f, 1f, 0.2f)) : Color.clear; PipX(i, maxH); }
            return;
        }
        cap.text = OptsText.Ru ? "УДАР" : "HIT"; cap.color = Color.white;
        // KRIS 12-28 18:3x «удары до сих пор ограничены тремя разами»: the 3 string pips read as 3 charges — the bare fist shows none
        // KRIS 12-29 00:0x: a live string shows its step counter (1..5 pips: done = pink, still to go = faint); nothing between strings
        int len = _hatk.StringLen, done = _hatk.StringHits;
        for (int i = 0; i < _atkPips.Length; i++) { _atkPips[i].color = i < len ? (i < done ? new Color(1f, 0.42f, 0.66f, 1f) : new Color(1f, 1f, 1f, 0.28f)) : Color.clear; PipX(i, len); }
    }
    void PipX(int i, int n) { if (n > 0) ((RectTransform)_atkPips[i].transform).anchoredPosition = new Vector2((i - (n - 1) * 0.5f) * 24f, 10f); }

    // plan #14: SKILL button — only in skill rounds and for heroes whose power exists; radial cooldown ring in the hero colour
    bool? _skShown; RacerSkill _hsk; Image _skRing; Text _skSec; int _skHero = -1; float _skPulse;
    void SkillVisual()
    {
        if (_skRt == null || _controls == null) return;
        if (_hsk == null || !_hsk.isActiveAndEnabled) _hsk = _hpc != null ? _hpc.GetComponent<RacerSkill>() : null;
        bool show = _editing || (_moveVisible && RacerSkill.ModeOn && _hsk != null && _hsk.HasSkill);
        if (_skShown != show) { _skShown = show; _skRt.gameObject.SetActive(show); }
        if (!show || _hsk == null) return;
        if (_skRing == null)
        {
            Dot();
            var go = new GameObject("SkRing", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform; rt.SetParent(_skRt, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(-7, -7); rt.offsetMax = new Vector2(7, 7);
            _skRing = go.GetComponent<Image>(); _skRing.raycastTarget = false;
            var tex = Resources.Load<Texture2D>("UI/tc_btn");
            _skRing.sprite = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f) : _dot;
            _skRing.type = Image.Type.Filled; _skRing.fillMethod = Image.FillMethod.Radial360; _skRing.fillOrigin = (int)Image.Origin360.Top; _skRing.fillClockwise = true;
            go.transform.SetAsFirstSibling();
            var tg = new GameObject("SkSec", typeof(RectTransform), typeof(Text));
            var trt = (RectTransform)tg.transform; trt.SetParent(_skRt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            _skSec = tg.GetComponent<Text>(); _skSec.alignment = TextAnchor.MiddleCenter; _skSec.fontSize = 46; _skSec.raycastTarget = false;
            _skSec.font = Resources.Load<Font>("Fonts/RussoOne"); _skSec.color = Color.white;
            var ol = tg.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.7f); ol.effectDistance = new Vector2(2, -2);
        }
        int hero = (int)_hsk.Me;
        var col = RacerSkill.COL[hero];
        if (hero != _skHero)
        {   // KRIS 12-28 03:5x: each hero's own power glyph (wind / lotus / quake / shoe / parcel)
            var tex = Resources.Load<Texture2D>("UI/ic_skill_" + RacerSkill.IconName((RacerSkill.Hero)hero));
            var ic = _skRt.Find("Icon"); if (ic != null && tex != null) ic.GetComponent<RawImage>().texture = tex;
            var sc = Caption(_skRt); sc.text = OptsText.Ru ? "СИЛА" : "POWER";
        }
        { var sc = Caption(_skRt); sc.color = Color.Lerp(col, Color.white, 0.35f); }
        float r = RacerSkill.Allowed ? _hsk.Ready01 : 0f;
        bool ready = RacerSkill.Allowed && _hsk.Ready;
        if (ready && _skPulse <= 0f && _lastSkReady < 1f) _skPulse = 0.45f;
        _lastSkReady = ready ? 1f : 0f;
        _skPulse -= Time.unscaledDeltaTime;
        _skRing.fillAmount = ready ? 1f : r;
        _skRing.color = ready ? new Color(col.r, col.g, col.b, 0.95f) : new Color(col.r, col.g, col.b, 0.55f);
        float pulse = _skPulse > 0f ? 1f + 0.18f * Mathf.Sin((0.45f - _skPulse) / 0.45f * Mathf.PI) : 1f;
        float bs = _desk ? DESK_SCALE : 1f;
        _skRt.localScale = new Vector3(pulse * bs, pulse * bs, 1f);
        float rf = Time.unscaledTime - RacerSkill.RefusedAt;   // P4: refused press → a short 'no' wiggle
        _skRt.localRotation = rf < 0.35f ? Quaternion.Euler(0f, 0f, Mathf.Sin(rf * 55f) * 12f * (1f - rf / 0.35f)) : Quaternion.identity;
        int sec = Mathf.CeilToInt(_hsk.SecondsLeft);
        bool showSec = RacerSkill.Allowed && !ready && sec > 0;
        _skSec.text = showSec ? sec.ToString() : "";
        for (int i = 0; i < _skRt.childCount; i++) { var ch = _skRt.GetChild(i); if (ch.name == "Icon") { var im = ch.GetComponent<RawImage>(); if (im != null) im.color = new Color(1f, 1f, 1f, showSec ? 0.25f : ready ? 1f : 0.5f); } }
        _skHero = hero;
    }
    float _lastSkReady = 1f;

    void Update()
    {
        WatchFirstTouch(); TickHints();
        PollTouches();
        MouseStick();
        DashCooldownVisual(); AttackVisual(); SkillVisual(); DeskKeys();
        // S1 part 3: extra keyboard keys from Settings ▸ Controls ▸ Keyboard (the default keys keep working too)
        bool kL = Keybinds.Held("left"), kR = Keybinds.Held("right"), kJ = Keybinds.Held("jump"), kD = Keybinds.Held("dash");
        bool jumpHeld = _jumpHeld || kJ;
        // Detect jump-release transition for short-hop support
        if (_prevJumpHeld && !jumpHeld)
            _jumpUpBuf = true;
        _prevJumpHeld = jumpHeld;

        // Publish to static state so PlayerController can read it
        TouchInput.moveLeft  = _moveLeft || kL;
        TouchInput.moveRight = _moveRight || kR;
        TouchInput.jumpHeld  = jumpHeld;
        TouchInput.jumpDown  = _jumpDownBuf || Keybinds.Down("jump");
        TouchInput.jumpUp    = _jumpUpBuf;
        TouchInput.dashDown  = _dashDownBuf || Keybinds.Down("dash");
        TouchInput.attackDown = _atkDownBuf;
        TouchInput.attackHeld = _atkHeld;   // KRIS 15:5x: holding ATTACK keeps punching
        TouchInput.skillDown = _skDownBuf;
        TouchInput.dashHeld  = (TouchPoll ? _dashHeld : _dashHeldPtr) || kD;
        if (_trying) TryTick();

        // Clear one-frame signals (PlayerController already read them above)
        _jumpDownBuf = false;
        _jumpUpBuf   = false;
        _dashDownBuf = false; _atkDownBuf = false; _skDownBuf = false;
        if (_jumpUpNext) { _jumpUpNext = false; _jumpUpBuf = true; }   // task 44: same-frame tap → its release next frame
    }

    // ── Canvas + button construction ──────────────────────────────────────

    void BuildCanvas()
    {
        var cgo = new GameObject("TouchCanvas");
        cgo.transform.SetParent(transform, false);

        var canvas = cgo.AddComponent<Canvas>();
        _canvas = canvas;
        canvas.renderMode  = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200; // above all game UI

        var scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode       = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight  = 1.0f;   // same as GameCanvas (landscape-only) -> no scale drift

        cgo.AddComponent<GraphicRaycaster>();

        // Container so all buttons can be hidden together outside gameplay
        _controls = new GameObject("Controls", typeof(RectTransform));
        _controls.transform.SetParent(cgo.transform, false);
        var crt = _controls.GetComponent<RectTransform>();
        crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one;
        crt.offsetMin = crt.offsetMax = Vector2.zero;
        var parentT = _controls.transform;

        // ── Left ──────────────────────────────────────────────────────────
        MakeBtn(parentT, "UI/ic_left", "Left",
            anchorMin: new Vector2(0, 0), anchorMax: new Vector2(0, 0),
            size: new Vector2(140, 140),
            pos: new Vector2(105, 100),
            bg: new Color(1f, 1f, 1f, 0.20f),
            onDown: () => { if (!TouchPoll) _moveLeft = true; },
            onUp:   () => { if (!TouchPoll) _moveLeft = false; });

        // ── Right ─────────────────────────────────────────────────────────
        MakeBtn(parentT, "UI/ic_right", "Right",
            anchorMin: new Vector2(0, 0), anchorMax: new Vector2(0, 0),
            size: new Vector2(140, 140),
            pos: new Vector2(265, 100),
            bg: new Color(1f, 1f, 1f, 0.20f),
            onDown: () => { if (!TouchPoll) _moveRight = true; },
            onUp:   () => { if (!TouchPoll) _moveRight = false; });

        // ── Jump ──────────────────────────────────────────────────────────
        MakeBtn(parentT, "UI/ic_jump", "Jump",
            anchorMin: new Vector2(1, 0), anchorMax: new Vector2(1, 0),
            size: new Vector2(165, 165),
            pos: new Vector2(-115, 115),
            bg: new Color(0.25f, 0.75f, 1f, 0.25f),
            onDown: () => { if (TouchPoll) return; _jumpHeld = true;  _jumpDownBuf = true; JumpTaps++; },
            onUp:   () => { if (!TouchPoll) _jumpHeld = false; });

        // ── Dash ──────────────────────────────────────────────────────────
        MakeBtn(parentT, "UI/ic_dash", "Dash",
            anchorMin: new Vector2(1, 0), anchorMax: new Vector2(1, 0),
            size: new Vector2(150, 150),          // design audit D053: was 125, right next to JUMP
            pos: new Vector2(-350, 100),
            bg: new Color(1f, 0.85f, 0.15f, 0.22f),
            onDown: () => { if (!TouchPoll) { _dashDownBuf = true; _dashHeldPtr = true; DashTaps++; } },
            onUp:   () => { _dashHeldPtr = false; });

        // ── Attack (combat slice 1, mockup: up-left of JUMP, above DASH) ─────
        MakeBtn(parentT, "UI/ic_attack", "Attack",
            anchorMin: new Vector2(1, 0), anchorMax: new Vector2(1, 0),
            size: new Vector2(140, 140),
            pos: new Vector2(-345, 300),
            bg: new Color(1f, 0.5f, 0.6f, 0.22f),
            onDown: () => { if (!TouchPoll) _atkDownBuf = true; },
            onUp:   () => { });
        _atkRt = _btns["Attack"];

        // ── Skill (plan #14 hero superpower, mockup: above JUMP; cooldown ring + seconds) ─────
        MakeBtn(parentT, "UI/ic_skill", "Skill",
            anchorMin: new Vector2(1, 0), anchorMax: new Vector2(1, 0),
            size: new Vector2(128, 128),
            pos: new Vector2(-118, 350),
            bg: new Color(1f, 0.9f, 0.5f, 0.22f),
            onDown: () => { if (!TouchPoll) _skDownBuf = true; },
            onUp:   () => { });
        _skRt = _btns["Skill"];

        // ── Pause / Menu  (top-right, always visible) ─────────────────────
        MakeBtn(parentT, "UI/ic_pause", "Pause",
            anchorMin: new Vector2(0, 1), anchorMax: new Vector2(0, 1),
            size: new Vector2(124, 124),          // design audit D052: 84 u = ~30 pt on a phone, a finger needs 44 pt
            pos: new Vector2(78, -78),
            bg: new Color(0f, 0f, 0f, 0.35f),
            onDown: () => PauseManager.Instance?.TogglePause(),
            onUp:   () => { });

        BuildStick();
        ApplyOptions();
    }

    void MakeBtn(Transform parent, string iconRes, string objName,
                 Vector2 anchorMin, Vector2 anchorMax,
                 Vector2 size, Vector2 pos,
                 Color bg,
                 System.Action onDown, System.Action onUp)
    {
        var go = new GameObject("TC_" + objName);
        go.transform.SetParent(parent, false);

        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot     = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        _btns[objName] = rt; _defPos[objName] = pos; _defSize[objName] = size; _defAnchor[objName] = anchorMin;
        LoadLayout(objName, rt);

        // Round sakura-rim button (Resources/UI/tc_btn) — falls back to a tinted box if missing.
        var img = go.AddComponent<Image>();
        // design audit D051: each action has its own fill colour (jump blue, dash yellow, hit red, skill purple); arrows + pause stay dark
        string tint = objName == "Jump" ? "_jump" : objName == "Dash" ? "_dash" : objName == "Attack" ? "_atk" : objName == "Skill" ? "_skill" : "";
        if ((Application.absoluteURL ?? "").Contains("btn=grey")) tint = "";   // ORCH 10:0x: one-switch revert to the old grey discs
        var btnTex = tint.Length > 0 ? Resources.Load<Texture2D>("UI/tc_btn" + tint) : null;
        if (btnTex == null) btnTex = Resources.Load<Texture2D>("UI/tc_btn");
        if (btnTex != null)
        {
            img.sprite = Sprite.Create(btnTex, new Rect(0, 0, btnTex.width, btnTex.height), new Vector2(.5f, .5f), 100f);
            img.color  = new Color(1f, 1f, 1f, 0.82f);
        }
        else img.color = bg;
        img.raycastTarget = true;

        var trigger = go.AddComponent<EventTrigger>();

        var downE = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        downE.callback.AddListener(_ => { if (_editing) { Select(rt); return; } onDown(); if (!TouchPoll && objName != "Pause") Haptics.Buzz(0); if (!(TouchPoll && Polled(rt))) Press(rt, img, true); });
        trigger.triggers.Add(downE);

        var upE = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        upE.callback.AddListener(_ => { if (_editing) { SaveLayout(); return; } onUp(); if (!(TouchPoll && Polled(rt))) Press(rt, img, false); });
        trigger.triggers.Add(upE);

        // P0: pointer slides ONTO the button while pressed (finger dragged from DASH to JUMP) → press it
        if (objName != "Pause")
        {
            var enterE = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enterE.callback.AddListener(e =>
            {
                if (_editing || TouchPoll) return;
                var pe = e as PointerEventData;
                bool held = pe != null && (pe.pointerPress != null || pe.dragging || (pe.pointerId >= 0) || (UnityEngine.InputSystem.Pointer.current != null && UnityEngine.InputSystem.Pointer.current.press.isPressed));
                if (pe != null && pe.pointerId < 0) held = UnityEngine.InputSystem.Pointer.current != null && UnityEngine.InputSystem.Pointer.current.press.isPressed;
                if (!held) return;
                onDown(); Press(rt, img, true);
            });
            trigger.triggers.Add(enterE);
        }
        // Safety: finger slides off button → treat as release
        var exitE = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exitE.callback.AddListener(_ => { if (_editing) return; onUp(); if (!(TouchPoll && Polled(rt))) Press(rt, img, false); });
        trigger.triggers.Add(exitE);

        // Layout editing: drag the button around
        var dragE = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
        dragE.callback.AddListener(e =>
        {
            if (!_editing) return;
            var pe = (PointerEventData)e;
            float k = _canvas != null && _canvas.scaleFactor > 0 ? _canvas.scaleFactor : 1f;
            rt.anchoredPosition += pe.delta / k;
            ClampOnScreen(rt);
        });
        trigger.triggers.Add(dragE);

        // Icon (white PNG glyph — the old unicode glyphs didn't exist in the WebGL font)
        var icTex = Resources.Load<Texture2D>(iconRes);
        if (icTex != null)
        {
            var ic = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            ic.transform.SetParent(go.transform, false);
            var raw = ic.GetComponent<RawImage>(); raw.texture = icTex; raw.raycastTarget = false;
            raw.color = new Color(1f, 1f, 1f, 0.95f);
            var irt = ic.GetComponent<RectTransform>();
            bool big = objName == "Attack" || objName == "Skill";   // KRIS 12-28: clearer, larger glyphs on the combat buttons
            irt.anchorMin = Vector2.one * (big ? 0.17f : 0.25f); irt.anchorMax = Vector2.one * (big ? 0.83f : 0.75f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;
        }
    }

    // Pressed feedback: shrink + brighten while held.
    // ── Layout editor ────────────────────────────────────────────────────
    static string Key(string n) => "tc_layout_" + n;

    void LoadLayout(string n, RectTransform rt)
    {
        _basePos[n] = _defPos[n]; _baseScale[n] = 1f;
        if (!PlayerPrefs.HasKey(Key(n) + "_x")) return;
        _basePos[n] = new Vector2(PlayerPrefs.GetFloat(Key(n) + "_x"), PlayerPrefs.GetFloat(Key(n) + "_y"));
        _baseScale[n] = Mathf.Clamp(PlayerPrefs.GetFloat(Key(n) + "_s", 1f), 0.6f, 1.8f);
    }

    /// stores the layout right-handed at 100 % (the size option and the left-hand mirror are applied on top)
    void SaveLayout()
    {
        foreach (var kv in _btns)
        {
            var rt = kv.Value; string n = kv.Key, sn = Src(n);
            var p = rt.anchoredPosition; if (Mirrored(n)) p.x = -p.x;
            _basePos[sn] = p;
            _baseScale[sn] = Mathf.Clamp(rt.sizeDelta.x / Mathf.Max(1f, _defSize[n].x * SizeMul(n)), 0.6f, 1.8f);
            PlayerPrefs.SetFloat(Key(sn) + "_x", p.x);
            PlayerPrefs.SetFloat(Key(sn) + "_y", p.y);
            PlayerPrefs.SetFloat(Key(sn) + "_s", _baseScale[sn]);
        }
        PlayerPrefs.Save();
        PlaceStick();
    }

    void ClampOnScreen(RectTransform rt)
    {
        var parent = rt.parent as RectTransform;
        if (parent == null) return;
        Vector2 ps = parent.rect.size, a = rt.anchorMin, half = rt.sizeDelta * 0.5f;
        if (ps.x < 10f || ps.y < 10f) return;   // not laid out yet
        // anchoredPosition is relative to the anchor point; convert to parent-local bounds
        float minX = -a.x * ps.x + half.x, maxX = (1 - a.x) * ps.x - half.x;
        float minY = -a.y * ps.y + half.y, maxY = (1 - a.y) * ps.y - half.y;
        var p = rt.anchoredPosition;
        rt.anchoredPosition = new Vector2(Mathf.Clamp(p.x, minX, maxX), Mathf.Clamp(p.y, minY, maxY));
    }

    void Select(RectTransform rt)
    {
        _sel = rt;
        foreach (var b in _btns.Values)
        {
            var im = b.GetComponent<Image>();
            if (im) im.color = b == rt ? new Color(1f, 0.824f, 0.227f, 1f) : new Color(1f, 1f, 1f, Mathf.Max(0.82f, _opacity));
        }
    }

    void Resize(float f)
    {
        if (_sel == null) return;
        string n = _sel.name.StartsWith("TC_") ? _sel.name.Substring(3) : _sel.name;
        if (!_defSize.TryGetValue(n, out var d)) return;
        float g = SizeMul(n), cur = _sel.sizeDelta.x / (d.x * g);
        float next = Mathf.Clamp(cur * f, 0.6f, 1.8f);
        _sel.sizeDelta = d * next * g;
        ClampOnScreen(_sel);
        SaveLayout();
    }

    void ResetLayout()
    {
        foreach (var kv in _btns) { _basePos[kv.Key] = _defPos[kv.Key]; _baseScale[kv.Key] = 1f; }
        ApplyLayout();
        SaveLayout();
    }

    float _opacity = 0.82f;
    /// Button alpha from Settings ▸ Controls ▸ Button Opacity.
    public void SetOpacity(float a)
    {
        _opacity = a;
        foreach (var b in _btns.Values)
        {
            var im = b.GetComponent<Image>();
            if (im && !(_editing && b == _sel)) { var c = im.color; c.a = a; im.color = c; }
            var ic = b.GetComponentInChildren<RawImage>();
            if (ic) { var c = ic.color; c.a = Mathf.Min(1f, a + 0.13f); ic.color = c; }
        }
        if (_stick != null) { var im = _stick.GetComponent<Image>(); var c = im.color; c.a = Mathf.Clamp01(a * 0.75f); im.color = c; }
    }

    public void ResetLayoutPublic() => ResetLayout();
    /// U52: copy of the saved layout so a settings reset can be undone
    public object LayoutSnapshot() => new object[] { new Dictionary<string, Vector2>(_basePos), new Dictionary<string, float>(_baseScale) };
    public void LayoutRestore(object snap)
    {
        if (!(snap is object[] a) || a.Length != 2) return;
        foreach (var kv in (Dictionary<string, Vector2>)a[0]) _basePos[kv.Key] = kv.Value;
        foreach (var kv in (Dictionary<string, float>)a[1]) _baseScale[kv.Key] = kv.Value;
        ApplyLayout();
        SaveLayout();
    }

    // ── S1 part 3: «Try it» — the real buttons over a dark sheet, chips light up for each input ──
    public bool IsTrying => _trying;
    public void BeginTry()
    {
        if (_trying || _editing) return;
        _wasVisible = _want;   // P3: desk mode keeps _controls on; the touch-or-not decision is SetVisible's
        SetDesk(false);
        _trying = true;
        ResetState();
        if (_tryDim != null) Destroy(_tryDim);   // rebuilt each time so the language is current
        BuildTryUI();
        _tryDim.SetActive(true);
        if (_controls) _controls.SetActive(true);
        _moveVisible = true; ApplyMoveScheme();
        for (int i = 0; i < 4; i++) _tryLit[i] = 0f;
    }

    public void EndTry()
    {
        if (!_trying) return;
        _trying = false;
        ResetState();
        if (_tryDim) _tryDim.SetActive(false);
        SetVisible(_wasVisible);
    }

    void MouseStick()
    {
        if (TouchPoll || _stick == null || !_stick.gameObject.activeInHierarchy) return;
        var m = UnityEngine.InputSystem.Mouse.current; if (m == null) return;
        if (m.leftButton.isPressed)
        {
            bool l = false, r = false;
            StickInput(0, m.position.ReadValue(), m.leftButton.wasPressedThisFrame, ref l, ref r);
            if (_stickId == 0) { _moveLeft = l; _moveRight = r; }
        }
        else if (_stickId == 0) { StickRelease(); _moveLeft = _moveRight = false; }
    }

    void TryTick()
    {
        bool[] on = { TouchInput.moveLeft, TouchInput.moveRight, TouchInput.jumpHeld || TouchInput.jumpDown, TouchInput.dashHeld || TouchInput.dashDown };
        for (int i = 0; i < 4; i++)
        {
            if (on[i]) _tryLit[i] = 0.3f; else _tryLit[i] -= Time.unscaledDeltaTime;
            bool lit = _tryLit[i] > 0f;
            var bg = _tryChips[i].transform.parent.GetComponent<Image>();
            bg.color = lit ? new Color(1f, 0.824f, 0.227f, 1f) : new Color(1f, 1f, 1f, 0.08f);
            _tryChips[i].color = lit ? new Color(0.16f, 0.05f, 0.12f) : UIKit.Cream;
        }
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) EndTry();
    }

    void BuildTryUI()
    {
        var root = _controls.transform.parent;
        bool ru = OptsText.Ru;
        _tryDim = new GameObject("TC_TryDim", typeof(RectTransform), typeof(Image));
        _tryDim.transform.SetParent(root, false);
        _tryDim.transform.SetSiblingIndex(0);
        _tryDim.GetComponent<Image>().color = new Color(0.04f, 0.03f, 0.10f, 1f);
        var drt = (RectTransform)_tryDim.transform; drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one; drt.offsetMin = drt.offsetMax = Vector2.zero;
        UIKit.Title(MakeLabel(_tryDim.transform, ru ? "ПОПРОБУЙ УПРАВЛЕНИЕ" : "TRY THE CONTROLS", 60, new Vector2(0, -40), new Vector2(1400, 90)));
        var hint = MakeLabel(_tryDim.transform, ru ? "Жми кнопки — плашки загораются. Размер и прозрачность — в настройках" : "Press the buttons — the chips light up. Size and opacity are in Settings", 28, new Vector2(0, -132), new Vector2(1600, 44));
        hint.color = UIKit.Muted;
        string[] names = ru ? new[] { "ВЛЕВО", "ВПРАВО", "ПРЫЖОК", "РЫВОК" } : new[] { "LEFT", "RIGHT", "JUMP", "DASH" };
        _tryChips = new Text[4];
        for (int i = 0; i < 4; i++)
        {
            var c = new GameObject("Chip" + i, typeof(RectTransform), typeof(Image)); c.transform.SetParent(_tryDim.transform, false);
            var crt = (RectTransform)c.transform; crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(250, 84); crt.anchoredPosition = new Vector2((i - 1.5f) * 275f, 40f);
            var im = c.GetComponent<Image>(); im.sprite = UIKit.Round(); im.type = Image.Type.Sliced; im.raycastTarget = false;
            var t = MakeLabel(c.transform, names[i], 32, Vector2.zero, new Vector2(250, 84));
            var trt = (RectTransform)t.transform; trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0.5f); trt.anchoredPosition = Vector2.zero;
            t.alignment = TextAnchor.MiddleCenter;
            _tryChips[i] = t;
        }
        var bar = new GameObject("TC_TryBar", typeof(RectTransform)); bar.transform.SetParent(_tryDim.transform, false);
        var brt = (RectTransform)bar.transform; brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f); brt.pivot = new Vector2(0.5f, 1f);
        brt.anchoredPosition = new Vector2(0, -200); brt.sizeDelta = new Vector2(900, 90);
        var prev = _editBar; _editBar = bar;
        MakeBarBtn(ru ? "ГОТОВО" : "DONE", Vector2.zero, new Vector2(300, 84), true, EndTry);
        _editBar = prev;
    }

    /// Opens the layout editor over everything (called from Settings).
    public void BeginEdit()
    {
        if (_editing) return;
        if (_trying) EndTry();
        _wasVisible = _want;
        SetDesk(false);
        _editing = true;
        ApplyMoveScheme();   // the editor always shows ◀ ▶ (the joystick takes their place)
        if (_controls) _controls.SetActive(true);
        if (_editDim == null) BuildEditUI();
        _editDim.SetActive(true); _editBar.SetActive(true);
        Select(null);
    }

    public void EndEdit()
    {
        if (!_editing) return;
        SaveLayout();
        _editing = false;
        Select(null);
        foreach (var b in _btns.Values) { var im = b.GetComponent<Image>(); if (im) im.color = new Color(1f, 1f, 1f, 0.82f); }
        if (_editDim) _editDim.SetActive(false);
        if (_editBar) _editBar.SetActive(false);
        SetOpacity(_opacity);
        ApplyMoveScheme();
        SetVisible(_wasVisible);
    }

    void BuildEditUI()
    {
        var root = _controls.transform.parent;
        // dim the game/menu behind; blocks taps from reaching it
        _editDim = new GameObject("TC_EditDim", typeof(RectTransform), typeof(Image));
        _editDim.transform.SetParent(root, false);
        _editDim.transform.SetSiblingIndex(0);
        var dim = _editDim.GetComponent<Image>(); dim.color = new Color(0.04f, 0.03f, 0.10f, 1f);
        var drt = _editDim.GetComponent<RectTransform>(); drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one; drt.offsetMin = drt.offsetMax = Vector2.zero;

        var title = MakeLabel(_editDim.transform, "CONTROLS LAYOUT", 60, new Vector2(0, -40), new Vector2(1400, 90));
        UIKit.Title(title);
        var hint = MakeLabel(_editDim.transform, "Drag a button to move it  ·  tap it, then  - / +  to resize", 28, new Vector2(0, -132), new Vector2(1600, 44));
        hint.color = UIKit.Muted;

        // action bar (top center, below the hint — the controls live at the bottom corners)
        _editBar = new GameObject("TC_EditBar", typeof(RectTransform));
        _editBar.transform.SetParent(root, false);
        var brt = _editBar.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f); brt.pivot = new Vector2(0.5f, 1f);
        brt.anchoredPosition = new Vector2(0, -200); brt.sizeDelta = new Vector2(900, 90);
        MakeBarBtn("-", new Vector2(-330, 0), new Vector2(110, 84), false, () => Resize(1f / 1.12f));
        MakeBarBtn("+",      new Vector2(-200, 0), new Vector2(110, 84), false, () => Resize(1.12f));
        MakeBarBtn("RESET",  new Vector2(0, 0),    new Vector2(230, 84), false, ResetLayout);
        MakeBarBtn("DONE",   new Vector2(270, 0),  new Vector2(260, 84), true,  EndEdit);
    }

    Text MakeLabel(Transform parent, string text, int size, Vector2 pos, Vector2 box)
    {
        var go = new GameObject("Lbl", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>(); t.font = UIKit.Font(); t.text = text; t.fontSize = size;
        t.alignment = TextAnchor.UpperCenter; t.color = UIKit.Cream; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var rt = go.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos; rt.sizeDelta = box;
        return t;
    }

    void MakeBarBtn(string label, Vector2 pos, Vector2 size, bool primary, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject("TC_Edit_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(_editBar.transform, false);
        var rt = go.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        go.GetComponent<Button>().onClick.AddListener(onClick);
        var lg = new GameObject("Text", typeof(RectTransform), typeof(Text));
        lg.transform.SetParent(go.transform, false);
        var t = lg.GetComponent<Text>(); t.text = label; t.fontSize = label.Length == 1 ? 46 : 32; t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var lrt = lg.GetComponent<RectTransform>(); lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = lrt.offsetMax = Vector2.zero;
        UIKit.StyleButton(go, primary);
    }

    static void Press(RectTransform rt, Image img, bool down)
    {
        // scale only the icon/label, not the button: shrinking the hit rect fired PointerExit → false releases
        for (int i = 0; i < rt.childCount; i++) rt.GetChild(i).localScale = down ? new Vector3(0.88f, 0.88f, 1f) : Vector3.one;
        var c = img.color; c.a = down ? 1f : (Instance ? Instance._opacity : 0.82f); img.color = c;
    }
}
