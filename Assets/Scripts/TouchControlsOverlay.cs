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
    bool _jumpDownBuf, _jumpUpBuf, _dashDownBuf, _dashHeld, _dashHeldPtr;
    bool _prevJumpHeld;

    GameObject _controls;   // the on-screen buttons — shown only during gameplay

    // ── Layout customization (Settings ▸ CONTROLS LAYOUT): drag to move, -/+ to resize, saved ──
    readonly Dictionary<string, RectTransform> _btns = new Dictionary<string, RectTransform>();
    readonly Dictionary<string, Vector2> _defPos = new Dictionary<string, Vector2>();
    readonly Dictionary<string, Vector2> _defSize = new Dictionary<string, Vector2>();
    bool _editing, _wasVisible;
    RectTransform _sel;
    GameObject _editDim, _editBar;
    Canvas _canvas;
    public bool IsEditing => _editing;

    // ── Lifecycle ─────────────────────────────────────────────────────────

    void Awake()
    {
        Instance = this;
        BuildCanvas();
        SetVisible(false);   // hidden in menus; RaceManager shows it in-game
    }

    /// Hide the pause button where there is no PauseManager (map-editor test mode).
    public void SetPauseVisible(bool v)
    {
        var t = _controls != null ? _controls.transform.Find("TC_Pause") : null;
        if (t != null) t.gameObject.SetActive(v);
    }

    /// D1 spectating: hide the move/jump/dash buttons but keep the pause button.
    public void SetMoveButtonsVisible(bool v)
    {
        if (!v) ResetState();
        foreach (var k in new[] { "Left", "Right", "Jump", "Dash" })
            if (_btns.TryGetValue(k, out var rt) && rt != null) rt.gameObject.SetActive(v);
    }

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
        if (_editing) { _wasVisible = v; return; }
        if (!v) ResetState();   // never carry a held button into the menu / next countdown
        if (_controls != null) _controls.SetActive(v);
    }

    /// Release everything (hidden, paused, app switched, notification centre pulled down …).
    public void ResetState()
    {
        _moveLeft = _moveRight = _jumpHeld = _prevJumpHeld = false;
        _jumpDownBuf = _jumpUpBuf = _dashDownBuf = false; _touchOn.Clear();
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
    static int Which(RectTransform J, RectTransform D, Vector2 p)
    {
        bool hj = Hit(J, p, 30f, out _), hd = Hit(D, p, 30f, out _);
        if (hj && hd) return EdgeDist(J, p) <= EdgeDist(D, p) ? 1 : 2;
        return hj ? 1 : hd ? 2 : 0;
    }
    void PollTouches()
    {
        var ts = UnityEngine.InputSystem.Touchscreen.current;
        if (ts == null || _controls == null || !_controls.activeInHierarchy || _editing) return;
        if (PauseManager.Instance != null && PauseManager.Instance.IsPaused) { if (_moveLeft || _moveRight || _jumpHeld) ResetState(); return; }
        _btns.TryGetValue("Left", out var L); _btns.TryGetValue("Right", out var R);
        _btns.TryGetValue("Jump", out var J); _btns.TryGetValue("Dash", out var D);
        bool l = false, r = false, j = false, d = false;
        _seen.Clear();
        foreach (var t in ts.touches)
        {
            if (!t.press.isPressed) continue;
            Vector2 p = t.position.ReadValue();
            // P0 (Kris 21:51): a finger SLIDING onto Jump/Dash (held, not lifted) presses it, like a fresh tap
            int id = t.touchId.ReadValue(); _seen.Add(id);
            _touchOn.TryGetValue(id, out int was);
            int now = Which(J, D, p);
            _touchOn[id] = now;
            bool down = t.press.wasPressedThisFrame || (now != 0 && now != was);
            bool inL = Hit(L, p, 40f, out float lx), inR = Hit(R, p, 40f, out float rx);
            if (inL || inR)
            {
                float mid = (lx + rx) * 0.5f, band = 8f * (L != null ? L.lossyScale.x : 1f);
                if (p.x < mid - band) l = true; else if (p.x > mid + band) r = true;
            }
            if (now == 1) { j = true; if (down) _jumpDownBuf = true; }
            else if (now == 2) { d = true; if (down) _dashDownBuf = true; }
        }
        if (_touchOn.Count > _seen.Count) { _gone.Clear(); foreach (var k in _touchOn.Keys) if (!_seen.Contains(k)) _gone.Add(k); foreach (var k in _gone) _touchOn.Remove(k); }
        _moveLeft = l; _moveRight = r; _jumpHeld = j; _dashHeld = d;
        Visual("Left", L, l); Visual("Right", R, r); Visual("Jump", J, j);
    }
    readonly Dictionary<int, int> _touchOn = new Dictionary<int, int>();
    readonly HashSet<int> _seen = new HashSet<int>(); readonly List<int> _gone = new List<int>();
    void Visual(string key, RectTransform rt, bool down)
    {
        if (rt == null || _shown.Contains(key) == down) return;
        if (down) _shown.Add(key); else _shown.Remove(key);
        var img = rt.GetComponent<Image>(); if (img != null) Press(rt, img, down);
    }

    static bool Polled(RectTransform rt) => rt != null && (rt.name.EndsWith("Left") || rt.name.EndsWith("Right") || rt.name.EndsWith("Jump"));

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
    void DashPips(RectTransform d, float charges)
    {
        if (_pipFill == null || _pipFill[0] == null)
        {
            if (_dot == null)
            {
                const int N = 48; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float dd = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(N / 2f - 1f - dd)));
                }
                tex.Apply(); _dot = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100f);
            }
            _pipFill = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                var bg = new GameObject("PipBg" + i, typeof(RectTransform), typeof(Image));
                var brt = (RectTransform)bg.transform; brt.SetParent(d, false);
                brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f); brt.sizeDelta = new Vector2(26, 26);
                brt.anchoredPosition = new Vector2(i == 0 ? -17f : 17f, 6f);
                var bi = bg.GetComponent<Image>(); bi.sprite = _dot; bi.color = new Color(0.12f, 0.06f, 0.12f, 0.75f); bi.raycastTarget = false;
                var fg = new GameObject("PipFill" + i, typeof(RectTransform), typeof(Image));
                var frt = (RectTransform)fg.transform; frt.SetParent(brt, false);
                frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0.5f); frt.sizeDelta = new Vector2(19, 19); frt.anchoredPosition = Vector2.zero;
                var fi = fg.GetComponent<Image>(); fi.sprite = _dot; fi.raycastTarget = false;
                fi.type = Image.Type.Filled; fi.fillMethod = Image.FillMethod.Radial360; fi.fillOrigin = (int)Image.Origin360.Top; fi.fillClockwise = true;
                _pipFill[i] = fi; bg.name = "PipBg" + i;
            }
        }
        for (int i = 0; i < 2; i++)
        {
            float f = Mathf.Clamp01(charges - i);
            _pipFill[i].fillAmount = f;
            _pipFill[i].color = f >= 1f ? new Color(1f, 0.55f, 0.78f, 1f) : new Color(1f, 1f, 1f, 0.55f);
        }
    }
    System.Collections.IEnumerator PopDash(RectTransform d)
    {
        float t = 0f;
        while (t < 0.2f) { t += Time.unscaledDeltaTime; float k = 1f + 0.18f * Mathf.Sin(t / 0.2f * Mathf.PI); d.localScale = new Vector3(k, k, 1f); yield return null; }
        d.localScale = Vector3.one;
    }

    void Update()
    {
        PollTouches();
        DashCooldownVisual();
        // Detect jump-release transition for short-hop support
        if (_prevJumpHeld && !_jumpHeld)
            _jumpUpBuf = true;
        _prevJumpHeld = _jumpHeld;

        // Publish to static state so PlayerController can read it
        TouchInput.moveLeft  = _moveLeft;
        TouchInput.moveRight = _moveRight;
        TouchInput.jumpHeld  = _jumpHeld;
        TouchInput.jumpDown  = _jumpDownBuf;
        TouchInput.jumpUp    = _jumpUpBuf;
        TouchInput.dashDown  = _dashDownBuf;
        TouchInput.dashHeld  = TouchPoll ? _dashHeld : _dashHeldPtr;

        // Clear one-frame signals (PlayerController already read them above)
        _jumpDownBuf = false;
        _jumpUpBuf   = false;
        _dashDownBuf = false;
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
            onDown: () => { if (TouchPoll) return; _jumpHeld = true;  _jumpDownBuf = true; },
            onUp:   () => { if (!TouchPoll) _jumpHeld = false; });

        // ── Dash ──────────────────────────────────────────────────────────
        MakeBtn(parentT, "UI/ic_dash", "Dash",
            anchorMin: new Vector2(1, 0), anchorMax: new Vector2(1, 0),
            size: new Vector2(125, 125),
            pos: new Vector2(-320, 95),
            bg: new Color(1f, 0.85f, 0.15f, 0.22f),
            onDown: () => { if (!TouchPoll) { _dashDownBuf = true; _dashHeldPtr = true; } },
            onUp:   () => { _dashHeldPtr = false; });

        // ── Pause / Menu  (top-right, always visible) ─────────────────────
        MakeBtn(parentT, "UI/ic_pause", "Pause",
            anchorMin: new Vector2(0, 1), anchorMax: new Vector2(0, 1),
            size: new Vector2(84, 84),
            pos: new Vector2(58, -56),
            bg: new Color(0f, 0f, 0f, 0.35f),
            onDown: () => PauseManager.Instance?.TogglePause(),
            onUp:   () => { });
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
        _btns[objName] = rt; _defPos[objName] = pos; _defSize[objName] = size;
        LoadLayout(objName, rt);

        // Round sakura-rim button (Resources/UI/tc_btn) — falls back to a tinted box if missing.
        var img = go.AddComponent<Image>();
        var btnTex = Resources.Load<Texture2D>("UI/tc_btn");
        if (btnTex != null)
        {
            img.sprite = Sprite.Create(btnTex, new Rect(0, 0, btnTex.width, btnTex.height), new Vector2(.5f, .5f), 100f);
            img.color  = new Color(1f, 1f, 1f, 0.82f);
        }
        else img.color = bg;
        img.raycastTarget = true;

        var trigger = go.AddComponent<EventTrigger>();

        var downE = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        downE.callback.AddListener(_ => { if (_editing) { Select(rt); return; } onDown(); if (!(TouchPoll && Polled(rt))) Press(rt, img, true); });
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
            irt.anchorMin = new Vector2(0.25f, 0.25f); irt.anchorMax = new Vector2(0.75f, 0.75f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;
        }
    }

    // Pressed feedback: shrink + brighten while held.
    // ── Layout editor ────────────────────────────────────────────────────
    static string Key(string n) => "tc_layout_" + n;

    void LoadLayout(string n, RectTransform rt)
    {
        if (!PlayerPrefs.HasKey(Key(n) + "_x")) return;
        rt.anchoredPosition = new Vector2(PlayerPrefs.GetFloat(Key(n) + "_x"), PlayerPrefs.GetFloat(Key(n) + "_y"));
        float sc = Mathf.Clamp(PlayerPrefs.GetFloat(Key(n) + "_s", 1f), 0.6f, 1.8f);
        rt.sizeDelta = _defSize[n] * sc;
    }

    void SaveLayout()
    {
        foreach (var kv in _btns)
        {
            var rt = kv.Value;
            PlayerPrefs.SetFloat(Key(kv.Key) + "_x", rt.anchoredPosition.x);
            PlayerPrefs.SetFloat(Key(kv.Key) + "_y", rt.anchoredPosition.y);
            PlayerPrefs.SetFloat(Key(kv.Key) + "_s", rt.sizeDelta.x / Mathf.Max(1f, _defSize[kv.Key].x));
        }
        PlayerPrefs.Save();
    }

    void ClampOnScreen(RectTransform rt)
    {
        var parent = rt.parent as RectTransform;
        if (parent == null) return;
        Vector2 ps = parent.rect.size, a = rt.anchorMin, half = rt.sizeDelta * 0.5f;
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
            if (im) im.color = b == rt ? new Color(1f, 0.55f, 0.75f, 1f) : new Color(1f, 1f, 1f, 0.82f);
        }
    }

    void Resize(float f)
    {
        if (_sel == null) return;
        string n = _sel.name.StartsWith("TC_") ? _sel.name.Substring(3) : _sel.name;
        if (!_defSize.TryGetValue(n, out var d)) return;
        float cur = _sel.sizeDelta.x / d.x;
        float next = Mathf.Clamp(cur * f, 0.6f, 1.8f);
        _sel.sizeDelta = d * next;
        ClampOnScreen(_sel);
        SaveLayout();
    }

    void ResetLayout()
    {
        foreach (var kv in _btns) { kv.Value.anchoredPosition = _defPos[kv.Key]; kv.Value.sizeDelta = _defSize[kv.Key]; }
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
    }

    public void ResetLayoutPublic() => ResetLayout();

    /// Opens the layout editor over everything (called from Settings).
    public void BeginEdit()
    {
        if (_editing) return;
        _editing = true;
        _wasVisible = _controls != null && _controls.activeSelf;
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
        if (_controls) _controls.SetActive(_wasVisible);
    }

    void BuildEditUI()
    {
        var root = _controls.transform.parent;
        // dim the game/menu behind; blocks taps from reaching it
        _editDim = new GameObject("TC_EditDim", typeof(RectTransform), typeof(Image));
        _editDim.transform.SetParent(root, false);
        _editDim.transform.SetSiblingIndex(0);
        var dim = _editDim.GetComponent<Image>(); dim.color = new Color(0.04f, 0.03f, 0.10f, 0.985f);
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
