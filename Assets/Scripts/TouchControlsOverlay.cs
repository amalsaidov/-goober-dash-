using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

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
    bool _jumpDownBuf, _jumpUpBuf, _dashDownBuf;
    bool _prevJumpHeld;

    GameObject _controls;   // the on-screen buttons — shown only during gameplay

    // ── Lifecycle ─────────────────────────────────────────────────────────

    void Awake()
    {
        Instance = this;
        BuildCanvas();
        SetVisible(false);   // hidden in menus; RaceManager shows it in-game
    }

    /// Show/hide the on-screen control buttons (follows the HUD).
    public void SetVisible(bool v)
    {
        if (_controls != null) _controls.SetActive(v);
    }

    void Update()
    {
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
            size: new Vector2(170, 170),
            pos: new Vector2(130, 130),
            bg: new Color(1f, 1f, 1f, 0.20f),
            onDown: () => _moveLeft = true,
            onUp:   () => _moveLeft = false);

        // ── Right ─────────────────────────────────────────────────────────
        MakeBtn(parentT, "UI/ic_right", "Right",
            anchorMin: new Vector2(0, 0), anchorMax: new Vector2(0, 0),
            size: new Vector2(170, 170),
            pos: new Vector2(320, 130),
            bg: new Color(1f, 1f, 1f, 0.20f),
            onDown: () => _moveRight = true,
            onUp:   () => _moveRight = false);

        // ── Jump ──────────────────────────────────────────────────────────
        MakeBtn(parentT, "UI/ic_jump", "Jump",
            anchorMin: new Vector2(1, 0), anchorMax: new Vector2(1, 0),
            size: new Vector2(200, 200),
            pos: new Vector2(-145, 145),
            bg: new Color(0.25f, 0.75f, 1f, 0.25f),
            onDown: () => { _jumpHeld = true;  _jumpDownBuf = true; },
            onUp:   () =>   _jumpHeld = false);

        // ── Dash ──────────────────────────────────────────────────────────
        MakeBtn(parentT, "UI/ic_dash", "Dash",
            anchorMin: new Vector2(1, 0), anchorMax: new Vector2(1, 0),
            size: new Vector2(150, 150),
            pos: new Vector2(-350, 115),
            bg: new Color(1f, 0.85f, 0.15f, 0.22f),
            onDown: () => _dashDownBuf = true,
            onUp:   () => { });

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
        downE.callback.AddListener(_ => { onDown(); Press(rt, img, true); });
        trigger.triggers.Add(downE);

        var upE = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        upE.callback.AddListener(_ => { onUp(); Press(rt, img, false); });
        trigger.triggers.Add(upE);

        // Safety: finger slides off button → treat as release
        var exitE = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exitE.callback.AddListener(_ => { onUp(); Press(rt, img, false); });
        trigger.triggers.Add(exitE);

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
    static void Press(RectTransform rt, Image img, bool down)
    {
        rt.localScale = down ? new Vector3(0.9f, 0.9f, 1f) : Vector3.one;
        var c = img.color; c.a = down ? 1f : 0.82f; img.color = c;
    }
}
