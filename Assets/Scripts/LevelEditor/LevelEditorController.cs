using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// In-game level editor for Goober Dash. Self-contained: it builds its own
/// orthographic camera, snap grid and uGUI toolbar at runtime, so it can live in
/// a bare scene (see LevelEditorSetup → "Game/Setup Level Editor Scene").
///
/// Workflow: pick a block in the left palette, click empty space to place it,
/// click a block to select it, drag to move, use the bottom bar to resize /
/// delete. Save / Load / Share to disk via <see cref="LevelIO"/>. ▶ Test spawns
/// a real goober (the game's actual PlayerController physics) so you can play the
/// level immediately, then Stop to return to editing.
///
/// All input uses the NEW Input System (the project's activeInputHandler = 1).
/// </summary>
public class LevelEditorController : MonoBehaviour
{
    // ── state ───────────────────────────────────────────────────
    LevelData level;
    Camera cam;
    EditorGrid grid;
    const float SNAP = 0.5f;

    GameObject previewRoot;
    readonly List<GameObject> blockGOs = new List<GameObject>();
    readonly Dictionary<GameObject, int> goToIndex = new Dictionary<GameObject, int>();

    int selected = -1;          // index into level.blocks, -1 = none
    GameObject highlight;
    GameObject startMarker;

    // undo / redo (snapshot based — see LevelEditHistory)
    readonly LevelEditHistory history = new LevelEditHistory();
    LevelData pendingSnapshot;   // pre-drag/resize state, committed on release if it changed
    bool pendingDirty;

    enum Tool { Place, SetStart }
    Tool tool = Tool.Place;
    BlockType placeType = BlockType.Platform;

    // drag (move)
    bool dragging;
    Vector3 dragOffset;

    // drag (resize via on-object handles)
    bool resizing;
    int resizeHandle = -1;       // 0..7, see UpdateHandles() layout
    GameObject[] resizeHandles;

    // camera pan
    bool panning;
    Vector3 panLast;

    // touch pinch
    float lastPinchDist = -1f;
    Vector2 lastPinchMid;

    // test mode
    bool testMode;
    GameObject testPlayer;

    // ── UI refs ─────────────────────────────────────────────────
    Canvas canvas;
    Font font;
    Text statusText;
    Text counterText;
    GameObject inspectorBar;
    GameObject palRoot;
    Text inspectorLabel;
    GameObject modalRoot;
    Text testBtnLabel;
    GameObject toastGO;
    Text toastText;
    float toastHideAt;
    readonly List<Button> paletteButtons = new List<Button>();
    readonly List<BlockType> paletteOrder = new List<BlockType>();
    Button startToolButton;

    // ── design palette (shared Goober Dash spec) ────────────────
    static readonly Color C_BgDeep   = new Color(0.05f, 0.035f, 0.11f);          // kit night
    static readonly Color C_BgCard   = new Color(0.090f, 0.110f, 0.157f, 0.94f);    // kit glass
    static readonly Color C_BgRaised = new Color(0.141f, 0.169f, 0.235f);          // kit raised
    static readonly Color C_Accent   = new Color(233/255f, 30/255f, 99/255f);    // kit sakura pink
    static readonly Color C_Cyan     = new Color(0.133f, 0.827f, 0.933f);        // #22D3EE
    static readonly Color C_Gold     = new Color(1.000f, 0.780f, 0.051f);        // #FFC70D
    static readonly Color C_Green    = new Color(0.133f, 0.773f, 0.369f);        // #22C55E
    static readonly Color C_Orange   = new Color(1.000f, 0.549f, 0.153f);        // #FF8C27
    static readonly Color C_Red      = new Color(0.937f, 0.267f, 0.329f);        // #EF4444
    static readonly Color C_TextPri  = new Color(0.96f, 0.92f, 0.79f);          // kit cream
    static readonly Color C_TextSec  = new Color(0.72f, 0.66f, 0.82f);          // kit lilac
    static readonly Color C_TextDim  = new Color(0.55f, 0.48f, 0.66f);          // kit dim

    // Representative swatch colour for each block type (palette chips).
    static Color BlockSwatch(BlockType t)
    {
        switch (t)
        {
            case BlockType.Ground:     return new Color(0.49f, 0.35f, 0.24f);   // earth brown
            case BlockType.Platform:   return C_Accent;                         // neutral blue
            case BlockType.MovingH:    return C_Cyan;                           // cyan
            case BlockType.MovingV:    return new Color(0.18f, 0.70f, 0.70f);   // teal
            case BlockType.Bounce:     return new Color(0.65f, 0.38f, 0.95f);   // purple
            case BlockType.Speed:      return C_Orange;                         // orange
            case BlockType.Wall:       return new Color(0.46f, 0.52f, 0.60f);   // grey stone
            case BlockType.Kill:       return C_Red;                            // danger red
            case BlockType.Checkpoint: return C_Gold;                          // gold
            case BlockType.Finish:     return C_Green;                          // finish green
            case BlockType.Rope:       return new Color(0.72f, 0.52f, 0.30f);   // rope tan
            case BlockType.Saw:        return new Color(0.85f, 0.15f, 0.25f);   // saw red
            case BlockType.Wind:       return new Color(0.65f, 0.95f, 0.88f);   // wind mint
            case BlockType.Crumble:    return new Color(0.80f, 0.62f, 0.45f);   // cracked sand
            case BlockType.Coin:       return new Color(1f, 0.80f, 0.25f);      // gold
            case BlockType.Zipline:    return new Color(0.95f, 0.75f, 0.20f);   // cable handle
            case BlockType.Shield:     return new Color(0.45f, 0.90f, 1.00f);   // shield cyan
            case BlockType.Boost:      return new Color(1.00f, 0.55f, 0.15f);   // boost orange
            case BlockType.Flood:      return new Color(0.95f, 0.35f, 0.10f);   // lava
            default:                   return C_BgRaised;
        }
    }

    // ════════════════════════════════════════════════════════════
    void Awake()
    {
        font = UIKit.Font();
        InitCamera();
        BuildUI();

        level = LevelSession.EditingLevel != null
            ? LevelSession.EditingLevel.Clone()
            : DefaultLevels.Gauntlet();

        BuildPreview();
        FocusCameraOnLevel();
        SetStatus("Loaded \"" + level.name + "\" - pick a block, click to place.");
        MarkClean();
        _loadedName = LevelIO.Exists(level.name) ? level.name : null;

        // Launched with "Play" from the Community Maps browser: jump straight
        // into a play-test instead of showing the editing tools.
        if (LevelSession.PlayImmediately)
        {
            LevelSession.PlayImmediately = false;
            StartTest();
        }
    }

    void InitCamera()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("EditorCamera");
            cam = go.AddComponent<Camera>();
            go.tag = "MainCamera";
        }
        cam.orthographic = true;
        cam.orthographicSize = 12f;
        cam.transform.position = new Vector3(0, 4, -10);
        cam.backgroundColor = new Color(0.04f, 0.05f, 0.11f);   // deep night-blue, on-brand
        cam.clearFlags = CameraClearFlags.SolidColor;

        grid = cam.GetComponent<EditorGrid>();
        if (grid == null) grid = cam.gameObject.AddComponent<EditorGrid>();
        grid.snap = SNAP;
    }

    // ════════════════════════════════════════════════════════════
    //  Preview building
    // ════════════════════════════════════════════════════════════
    void BuildPreview()
    {
        if (previewRoot != null) Destroy(previewRoot);
        blockGOs.Clear();
        goToIndex.Clear();

        previewRoot = new GameObject("EditorPreview");
        for (int i = 0; i < level.blocks.Count; i++)
        {
            var go = RuntimeLevelBuilder.BuildBlock(previewRoot.transform, level.blocks[i], false);
            blockGOs.Add(go);
            if (go != null) goToIndex[go] = i;
        }
        UpdateStartMarker();
        UpdateHighlight();
        UpdateCounter();
    }

    void UpdateStartMarker()
    {
        if (startMarker == null)
        {
            startMarker = new GameObject("StartMarker");
            var sr = startMarker.AddComponent<SpriteRenderer>();
            sr.sprite = MakeQuad();
            sr.color = new Color(0.2f, 0.9f, 0.4f, 0.7f);
            sr.sortingOrder = 8;
            startMarker.transform.localScale = new Vector3(0.88f, 1.38f, 1f);
        }
        startMarker.transform.position = level.StartPos;
    }

    void UpdateHighlight()
    {
        if (highlight == null)
        {
            highlight = new GameObject("Selection");
            var sr = highlight.AddComponent<SpriteRenderer>();
            sr.sprite = MakeQuad();
            sr.color = new Color(1f, 0.95f, 0.2f, 0.35f);
            sr.sortingOrder = 9;
        }
        bool valid = selected >= 0 && selected < level.blocks.Count;
        highlight.SetActive(valid);
        if (valid)
        {
            var b = level.blocks[selected];
            highlight.transform.position = new Vector3(b.x, b.y, -0.1f);
            highlight.transform.localScale = new Vector3(b.w + 0.5f, b.h + 0.5f, 1f);
        }
        RefreshInspector();
        UpdateHandles();
    }

    // ── on-object resize handles ─────────────────────────────────
    // 8 small square handles at the selected block's 4 corners + 4 edge mids.
    // Layout index:  0=TL 1=T 2=TR  3=L 4=R  5=BL 6=B 7=BR
    void EnsureHandles()
    {
        if (resizeHandles != null) return;
        resizeHandles = new GameObject[8];
        for (int i = 0; i < 8; i++)
        {
            var go = new GameObject("ResizeHandle" + i);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = MakeQuad();
            sr.color = C_Cyan;
            sr.sortingOrder = 11;   // above highlight(9) / start(8)
            go.SetActive(false);
            resizeHandles[i] = go;
        }
    }

    // World-space size of a handle at the current zoom (stays grabbable far out).
    float HandleSize() => Mathf.Max(0.18f, cam.orthographicSize * 0.035f);

    // Fills pts[0..7] with the handle world centres for the selected block.
    void HandlePoints(BlockData b, Vector2[] pts)
    {
        float hw = b.w * 0.5f, hh = b.h * 0.5f;
        pts[0] = new Vector2(b.x - hw, b.y + hh);
        pts[1] = new Vector2(b.x,      b.y + hh);
        pts[2] = new Vector2(b.x + hw, b.y + hh);
        pts[3] = new Vector2(b.x - hw, b.y);
        pts[4] = new Vector2(b.x + hw, b.y);
        pts[5] = new Vector2(b.x - hw, b.y - hh);
        pts[6] = new Vector2(b.x,      b.y - hh);
        pts[7] = new Vector2(b.x + hw, b.y - hh);
    }

    readonly Vector2[] _pts = new Vector2[8];

    void UpdateHandles()
    {
        EnsureHandles();
        bool valid = selected >= 0 && selected < level.blocks.Count && !testMode;
        if (!valid)
        {
            for (int i = 0; i < 8; i++) if (resizeHandles[i]) resizeHandles[i].SetActive(false);
            return;
        }
        var b = level.blocks[selected];
        HandlePoints(b, _pts);
        float s = HandleSize();
        for (int i = 0; i < 8; i++)
        {
            var t = resizeHandles[i].transform;
            t.position = new Vector3(_pts[i].x, _pts[i].y, -0.2f);
            t.localScale = new Vector3(s, s, 1f);
            resizeHandles[i].SetActive(true);
        }
    }

    void HideHandles()
    {
        if (resizeHandles == null) return;
        for (int i = 0; i < 8; i++) if (resizeHandles[i]) resizeHandles[i].SetActive(false);
    }

    // Returns 0..7 if the pointer is over a handle of the selected block, else -1.
    int HandleUnderPointer(Vector3 w)
    {
        if (selected < 0 || selected >= level.blocks.Count) return -1;
        HandlePoints(level.blocks[selected], _pts);
        float r = HandleSize();   // generous square grab radius
        for (int i = 0; i < 8; i++)
            if (Mathf.Abs(w.x - _pts[i].x) <= r && Mathf.Abs(w.y - _pts[i].y) <= r) return i;
        return -1;
    }

    // Live resize: move the edge(s) owned by the grabbed handle to the snapped
    // pointer, keep the opposite edge fixed (grow-from-edge), enforce min size.
    void ApplyResizeDrag(int handle, Vector3 w)
    {
        if (selected < 0 || selected >= level.blocks.Count) return;
        var b = level.blocks[selected];
        float left = b.x - b.w * 0.5f, right = b.x + b.w * 0.5f;
        float bottom = b.y - b.h * 0.5f, top = b.y + b.h * 0.5f;

        bool mL = handle == 0 || handle == 3 || handle == 5;
        bool mR = handle == 2 || handle == 4 || handle == 7;
        bool mT = handle == 0 || handle == 1 || handle == 2;
        bool mB = handle == 5 || handle == 6 || handle == 7;

        float sx = Snap(w.x), sy = Snap(w.y);
        const float MINW = 0.2f, MINH = 0.1f;
        if (mL) left   = Mathf.Min(sx, right - MINW);
        if (mR) right  = Mathf.Max(sx, left + MINW);
        if (mB) bottom = Mathf.Min(sy, top - MINH);
        if (mT) top    = Mathf.Max(sy, bottom + MINH);

        float nw = right - left, nh = top - bottom;
        float nx = (left + right) * 0.5f, ny = (bottom + top) * 0.5f;
        if (nw != b.w || nh != b.h || nx != b.x || ny != b.y) pendingDirty = true;
        b.w = nw; b.h = nh; b.x = nx; b.y = ny;

        // live preview without a full rebuild (top-strip etc. follow on release)
        if (selected < blockGOs.Count && blockGOs[selected] != null)
        {
            blockGOs[selected].transform.position = new Vector3(b.x, b.y, 0);
            blockGOs[selected].transform.localScale = new Vector3(b.w, b.h, 1f);
        }
        UpdateHighlight();   // repositions highlight + inspector label + handles
    }

    void UpdateCounter()
    {
        if (counterText == null) return;
        int n = level != null && level.blocks != null ? level.blocks.Count : 0;
        counterText.text = n + " / " + LevelValidator.OBJECT_CAP;
        counterText.color = n >= LevelValidator.OBJECT_CAP ? C_Red : C_TextSec;
    }

    // ════════════════════════════════════════════════════════════
    //  Update loop
    // ════════════════════════════════════════════════════════════
    void Update()
    {
        UpdateToast();
        if (testMode) { TestUpdate(); return; }
        EditUpdate();
    }

    void EditUpdate()
    {
        ReadPointer();
        HandleZoom();
        HandlePan();
        HandleTouch();
        HandlePointer();
        HandleKeys();
        UpdateHandles();   // keep handle size/position correct across zoom & pan
    }

    // ── Unified pointer: mouse OR one-finger touch ─────────────────────────
    // Touch rules (phone): finger on a block/handle = move/resize it; finger on empty canvas =
    // TAP places a block, DRAG pans the camera; a second finger cancels and becomes pinch-zoom.
    bool ptrDown, ptrHeld, ptrUp, ptrIsTouch, prevTouchHeld, touchMulti;
    Vector2 ptrPos;
    float lastTouchTime = -10f;
    bool touchGesture, touchMoved;
    Vector2 touchStartPos, touchPanLast;
    readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    void ReadPointer()
    {
        ptrDown = ptrHeld = ptrUp = false;
        var ts = Touchscreen.current;
        int active = 0; bool anyReleased = false; Vector2 first = ptrPos;
        if (ts != null)
            foreach (var t in ts.touches)
            {
                if (t.press.isPressed) { if (active == 0) first = t.position.ReadValue(); active++; }
                if (t.press.wasReleasedThisFrame) anyReleased = true;
            }
        if (active > 0 || anyReleased || prevTouchHeld)
        {
            ptrIsTouch = true; lastTouchTime = Time.unscaledTime;
            if (active >= 2) touchMulti = true;
            bool held = active == 1 && !touchMulti;
            if (active == 0) touchMulti = false;
            ptrPos = first;
            ptrDown = held && !prevTouchHeld;
            ptrUp   = !held && prevTouchHeld;
            ptrHeld = held;
            prevTouchHeld = held;
            return;
        }
        // mouse (ignored right after touches: browsers synthesize mouse clicks from taps)
        if (Mouse.current == null || Time.unscaledTime - lastTouchTime < 0.6f) return;
        ptrIsTouch = false;
        ptrPos  = Mouse.current.position.ReadValue();
        ptrDown = Mouse.current.leftButton.wasPressedThisFrame;
        ptrHeld = Mouse.current.leftButton.isPressed;
        ptrUp   = Mouse.current.leftButton.wasReleasedThisFrame;
    }

    bool PointerOverUI() => PointerOverUI(ptrPos);

    bool PointerOverUI(Vector2 screen)
    {
        var es = EventSystem.current;
        if (es == null) return false;
        uiHits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = screen }, uiHits);
        return uiHits.Count > 0;
    }

    Vector3 ScreenWorld(Vector2 p)
    {
        Vector3 w = cam.ScreenToWorldPoint(new Vector3(p.x, p.y, 10f));
        w.z = 0;
        return w;
    }

    Vector3 PointerWorld() => ScreenWorld(ptrPos);

    static float Snap(float v) => Mathf.Round(v / SNAP) * SNAP;

    void HandleZoom()
    {
        if (Mouse.current == null) return;
        float sc = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(sc) > 0.01f)
        {
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize - sc * 0.01f * cam.orthographicSize, 3f, 70f);
        }
    }

    void HandlePan()
    {
        if (Mouse.current == null || ptrIsTouch) return;
        bool panBtn = Mouse.current.rightButton.isPressed || Mouse.current.middleButton.isPressed;
        if (panBtn && !panning)
        {
            panning = true;
            panLast = PointerWorld();
        }
        else if (panBtn && panning)
        {
            Vector3 now = cam.ScreenToWorldPoint(new Vector3(
                Mouse.current.position.ReadValue().x, Mouse.current.position.ReadValue().y, 10f));
            now.z = 0;
            // pan by the difference BEFORE camera moved this frame
            Vector3 delta = panLast - now;
            cam.transform.position += new Vector3(delta.x, delta.y, 0);
        }
        if (!panBtn) panning = false;
    }

    void HandleTouch()
    {
        if (Touchscreen.current == null) return;
        var touches = Touchscreen.current.touches;
        int active = 0;
        Vector2 a = Vector2.zero, b = Vector2.zero;
        foreach (var t in touches)
        {
            if (t.press.isPressed)
            {
                if (active == 0) a = t.position.ReadValue();
                else if (active == 1) b = t.position.ReadValue();
                active++;
            }
        }
        if (active >= 2)
        {
            float dist = Vector2.Distance(a, b);
            Vector2 mid = (a + b) * 0.5f;
            if (lastPinchDist > 0)
            {
                float ratio = lastPinchDist / Mathf.Max(dist, 1f);
                cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * ratio, 3f, 70f);
                Vector3 wPrev = cam.ScreenToWorldPoint(new Vector3(lastPinchMid.x, lastPinchMid.y, 10f));
                Vector3 wNow  = cam.ScreenToWorldPoint(new Vector3(mid.x, mid.y, 10f));
                Vector3 d = wPrev - wNow; d.z = 0;
                cam.transform.position += d;
            }
            lastPinchDist = dist;
            lastPinchMid = mid;
        }
        else lastPinchDist = -1f;
    }

    void HandlePointer()
    {
        // touch on empty canvas: drag = pan, tap (on release) = place
        if (touchGesture)
        {
            if (ptrHeld)
            {
                if ((ptrPos - touchStartPos).magnitude > Screen.height * 0.025f) touchMoved = true;
                if (touchMoved)
                {
                    Vector3 d = ScreenWorld(touchPanLast) - ScreenWorld(ptrPos);
                    cam.transform.position += new Vector3(d.x, d.y, 0);
                }
                touchPanLast = ptrPos;
                return;
            }
            if (ptrUp)
            {
                touchGesture = false;
                if (!touchMoved && !touchMulti) PlaceBlock(ScreenWorld(touchStartPos));
                return;
            }
        }

        if (ptrDown && !PointerOverUI())
        {
            Vector3 w = PointerWorld();

            if (tool == Tool.SetStart)
            {
                RecordHistory();
                level.startX = Snap(w.x);
                level.startY = Snap(w.y);
                UpdateStartMarker();
                SetStatus($"Start set to ({level.startX}, {level.startY}).");
                return;
            }

            // 1) grab a resize handle on the already-selected block
            int handle = HandleUnderPointer(w);
            if (handle >= 0)
            {
                resizing = true;
                resizeHandle = handle;
                pendingSnapshot = level.Clone();   // committed on release if it changed
                pendingDirty = false;
                return;
            }

            // 2) hit an existing block -> select + begin move drag
            var hit = Physics2D.OverlapPoint(w);
            if (hit != null && goToIndex.TryGetValue(hit.gameObject, out int idx))
            {
                selected = idx;
                dragging = true;
                var b = level.blocks[idx];
                dragOffset = new Vector3(w.x - b.x, w.y - b.y, 0);
                pendingSnapshot = level.Clone();
                pendingDirty = false;
                UpdateHighlight();
            }
            else if (ptrIsTouch)
            {
                touchGesture = true; touchMoved = false;
                touchStartPos = touchPanLast = ptrPos;
            }
            else
            {
                PlaceBlock(w);
            }
        }

        // resize drag
        if (ptrHeld && resizing && selected >= 0)
        {
            ApplyResizeDrag(resizeHandle, PointerWorld());
        }
        // move drag
        else if (ptrHeld && dragging && selected >= 0)
        {
            Vector3 w = PointerWorld();
            var b = level.blocks[selected];
            float nx = Snap(w.x - dragOffset.x);
            float ny = Snap(w.y - dragOffset.y);
            if (nx != b.x || ny != b.y) pendingDirty = true;
            b.x = nx; b.y = ny;
            if (selected < blockGOs.Count && blockGOs[selected] != null)
                blockGOs[selected].transform.position = new Vector3(b.x, b.y, 0);
            highlight.transform.position = new Vector3(b.x, b.y, -0.1f);
        }

        if (ptrUp && (dragging || resizing))
        {
            // commit one undo step only if the drag actually changed something
            if (pendingDirty && pendingSnapshot != null) history.PushSnapshot(pendingSnapshot);
            pendingSnapshot = null;
            pendingDirty = false;
            dragging = false;
            resizing = false;
            resizeHandle = -1;
            BuildPreview();   // commit: rebuild so top-strips etc. follow
        }
    }

    void HandleKeys()
    {
        if (modalRoot != null) return;   // don't steal keys while typing in a modal
        var k = Keyboard.current;
        if (k == null) return;

        bool ctrl = k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed
                 || k.leftCommandKey.isPressed || k.rightCommandKey.isPressed;
        bool shift = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;

        if (ctrl)
        {
            // Ctrl/Cmd+Z = undo, Ctrl/Cmd+Shift+Z or Ctrl/Cmd+Y = redo, Ctrl/Cmd+D = duplicate
            if (k.zKey.wasPressedThisFrame) { if (shift) Redo(); else Undo(); return; }
            if (k.yKey.wasPressedThisFrame) { Redo(); return; }
            if (k.dKey.wasPressedThisFrame) { DuplicateSelected(); return; }
            return;   // swallow other keys while a modifier is held
        }

        if (k.deleteKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame)
            DeleteSelected();
    }

    // ── undo / redo ──────────────────────────────────────────────
    void RecordHistory() => history.Record(level);

    void Undo()
    {
        var s = history.Undo(level);
        if (s == null) { ShowToast("Nothing to undo.", C_TextSec); return; }
        level = s;
        if (selected >= level.blocks.Count) selected = -1;
        BuildPreview();   // keeps the current camera view (no re-focus)
        SetStatus("Undo.");
    }

    void Redo()
    {
        var s = history.Redo(level);
        if (s == null) { ShowToast("Nothing to redo.", C_TextSec); return; }
        level = s;
        if (selected >= level.blocks.Count) selected = -1;
        BuildPreview();
        SetStatus("Redo.");
    }

    void DuplicateSelected()
    {
        if (selected < 0 || selected >= level.blocks.Count)
        {
            ShowToast("Select a block to duplicate.", C_TextSec);
            return;
        }
        if (level.blocks.Count >= LevelValidator.OBJECT_CAP)
        {
            ShowToast($"Object cap reached - {LevelValidator.OBJECT_CAP} max.", C_Red);
            return;
        }
        RecordHistory();
        var src = level.blocks[selected];
        var copy = new BlockData(src.Type, Snap(src.x + 1f), Snap(src.y - 1f), src.w, src.h)
        {
            speed = src.speed,
            distance = src.distance,
            colorHex = src.colorHex
        };
        level.blocks.Add(copy);
        selected = level.blocks.Count - 1;
        BuildPreview();
        SetStatus($"Duplicated {src.Type}. ({level.blocks.Count} blocks)");
    }

    void PlaceBlock(Vector3 w)
    {
        if (level.blocks.Count >= LevelValidator.OBJECT_CAP)
        {
            ShowToast($"Object cap reached - {LevelValidator.OBJECT_CAP} max.", C_Red);
            SetStatus($"Cap reached ({LevelValidator.OBJECT_CAP} objects). Delete some to add more.");
            return;
        }
        RecordHistory();
        var size = RuntimeLevelBuilder.DefaultSize(placeType);
        var b = new BlockData(placeType, Snap(w.x), Snap(w.y), size.x, size.y);
        level.blocks.Add(b);
        selected = level.blocks.Count - 1;
        BuildPreview();
        SetStatus($"Placed {placeType}. ({level.blocks.Count} blocks)");
    }

    void DeleteSelected()
    {
        if (selected < 0 || selected >= level.blocks.Count) return;
        RecordHistory();
        level.blocks.RemoveAt(selected);
        selected = -1;
        BuildPreview();
        SetStatus("Deleted block.");
    }

    void ResizeSelected(float dw, float dh)
    {
        if (selected < 0 || selected >= level.blocks.Count) return;
        RecordHistory();
        var b = level.blocks[selected];
        b.w = Mathf.Max(0.2f, b.w + dw);
        b.h = Mathf.Max(0.1f, b.h + dh);
        BuildPreview();
    }

    void ChangeSpeed(float ds)
    {
        if (selected < 0 || selected >= level.blocks.Count) return;
        var b = level.blocks[selected];
        if (b.Type != BlockType.MovingH && b.Type != BlockType.MovingV) return;
        RecordHistory();
        b.speed = Mathf.Clamp(b.speed + ds, 0.2f, 10f);
        SetStatus($"Platform speed: {b.speed:0.0}");
    }

    void FocusCameraOnLevel()
    {
        if (level.blocks.Count == 0) { cam.transform.position = new Vector3(0, 4, -10); return; }
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (var b in level.blocks)
        {
            minX = Mathf.Min(minX, b.x); maxX = Mathf.Max(maxX, b.x);
            minY = Mathf.Min(minY, b.y); maxY = Mathf.Max(maxY, b.y);
        }
        cam.transform.position = new Vector3(level.startX + 8f, (minY + maxY) * 0.5f, -10);
        cam.orthographicSize = 12f;
    }

    // ════════════════════════════════════════════════════════════
    //  Test drive (real game physics, no netcode)
    // ════════════════════════════════════════════════════════════
    void StartTest()
    {
        if (!LevelValidator.CanPublish(level, out string reason))
        {
            SetStatus("Can't test: " + reason);
            ShowToast("Can't test: " + reason, C_Red);
            return;
        }
        var warns = LevelValidator.Warnings(level);
        if (warns.Count > 0) ShowToast("Warning: " + warns[0], C_Gold);

        testMode = true;
        if (testBtnLabel) testBtnLabel.text = "STOP";
        if (inspectorBar) inspectorBar.SetActive(false);
        if (palRoot) palRoot.SetActive(false);          // full-screen play test (palette overlapped the D-pad)
        if (highlight) highlight.SetActive(false);
        if (startMarker) startMarker.SetActive(false);
        HideHandles();
        grid.show = false;

        Destroy(previewRoot);
        previewRoot = RuntimeLevelBuilder.Build(level, true, "TestLevel");
        testPlayer = SpawnTestPlayer(level.StartPos);
        if (Touchscreen.current != null)
        {   // phone: on-screen D-pad/jump/dash so the test goober can actually move
            var tc = TouchControlsOverlay.Ensure();
            tc.SetVisible(true); tc.SetPauseVisible(false);
        }
        SetStatus("TEST - A/D move, Space jump (x2), Shift dash. Stop to edit.");
    }

    void StopTest()
    {
        testMode = false;
        if (testBtnLabel) testBtnLabel.text = "TEST";
        if (palRoot) palRoot.SetActive(true);
        TouchControlsOverlay.Instance?.SetVisible(false);
        if (testPlayer) Destroy(testPlayer);
        grid.show = true;
        if (startMarker) startMarker.SetActive(true);
        BuildPreview();
        FocusCameraOnLevel();
        SetStatus("Back to editing.");
    }

    GameObject SpawnTestPlayer(Vector3 pos)
    {
        var go = new GameObject("TestGoober");
        go.transform.position = pos;
        go.transform.localScale = new Vector3(0.88f, 1.38f, 1f);
        int pl = LayerMask.NameToLayer("Player");
        if (pl >= 0) go.layer = pl;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = MakeQuad();
        sr.color = new Color(0.20f, 0.55f, 1f);
        sr.sortingOrder = 4;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.gravityScale = 3.6f;

        var col = go.AddComponent<BoxCollider2D>();
        var mat = new PhysicsMaterial2D("TestMat") { friction = 0f, bounciness = 0f };
        col.sharedMaterial = mat;

        go.AddComponent<RacePlayer>().isHuman = true;

        var pc = go.AddComponent<PlayerController>();
        var gc = new GameObject("GroundCheck");
        gc.transform.SetParent(go.transform);
        gc.transform.localPosition = new Vector3(0, -0.55f, 0);
        pc.groundCheck = gc.transform;
        pc.groundLayer = LayerMask.GetMask("Ground");
        pc.canControl = true;
        // the real pixel-art hero (menu choice) instead of a blue box
        var cr = go.AddComponent<CharacterRunner>();
        cr.setIndex = Mathf.Max(0, CharacterRunner.PlayerChoice);
        pc.enabled = true;

        return go;
    }

    void TestUpdate()
    {
        // camera follows the test goober
        if (testPlayer != null)
        {
            Vector3 t = testPlayer.transform.position;
            Vector3 c = cam.transform.position;
            c.x = Mathf.Lerp(c.x, t.x + 3f, Time.deltaTime * 5f);
            c.y = Mathf.Lerp(c.y, t.y + 2f, Time.deltaTime * 5f);
            cam.transform.position = c;
        }
        var k = Keyboard.current;
        if (k != null && k.escapeKey.wasPressedThisFrame) StopTest();
    }

    // ════════════════════════════════════════════════════════════
    //  UI
    // ════════════════════════════════════════════════════════════
    void BuildUI()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        var cgo = new GameObject("EditorCanvas");
        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var sc = cgo.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();

        const float BAR_H = 88f;    // top toolbar height
        const float PAL_W = 196f;   // left palette width
        const float INS_H = 92f;    // bottom inspector height

        // ── top toolbar ──────────────────────────────────────────
        var top = Panel(canvas.transform, "TopBar", new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(0, -BAR_H), new Vector2(0, 0), C_BgCard);
        EdgeLine(top, Edge.Bottom, C_Accent, 2f);   // accent underline

        // Brand mark (gold ◆ + wordmark)
        var brand = MakeText(top.transform, "LEVEL EDITOR", new Vector2(24, 0), new Vector2(360, BAR_H), TextAnchor.MiddleLeft);
        var brt0 = brand.GetComponent<RectTransform>();
        brt0.anchorMin = new Vector2(0, 0.5f); brt0.anchorMax = new Vector2(0, 0.5f); brt0.pivot = new Vector2(0, 0.5f);
        brt0.anchoredPosition = new Vector2(24, 0);
        brand.fontSize = 26; brand.color = C_TextPri; brand.fontStyle = FontStyle.Normal;

        float x = 300;
        x = AddBar(top, "New",    x, () => GuardUnsaved("Start a new map?", () => { level = DefaultLevels.Starter(); selected = -1; history.Clear(); BuildPreview(); FocusCameraOnLevel(); MarkClean(); SetStatus("New blank level."); }));
        x = AddBar(top, "Save",   x, ShowSaveModal);
        x = AddBar(top, "Load",   x, ShowLoadModal);
        x = AddBar(top, "Share",  x, ShowShareModal);
        x += 10;   // group gap before edit-history controls
        x = AddBar(top, "Undo", x, Undo);
        x = AddBar(top, "Redo",   x, Redo);
        x += 10;   // group gap before the primary action
        var testBtn = MakeButton(top.transform, "TEST", new Vector2(x, -14), new Vector2(150, 60), () => { if (testMode) StopTest(); else StartTest(); }, C_Accent);
        testBtnLabel = testBtn.GetComponentInChildren<Text>();
        x += 162;
        MakeButton(top.transform, "EXIT", new Vector2(x, -14), new Vector2(120, 60), () => GuardUnsaved("Leave the editor?", ExitEditor), C_BgRaised);

        // Live object counter "N / 300" pinned to the far right of the toolbar.
        counterText = MakeText(top.transform, "", new Vector2(-24, 0), new Vector2(160, 40), TextAnchor.MiddleRight);
        var crt = counterText.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(1, 0.5f); crt.anchorMax = new Vector2(1, 0.5f); crt.pivot = new Vector2(1, 0.5f);
        crt.anchoredPosition = new Vector2(-24, 0);
        counterText.fontSize = 22; counterText.fontStyle = FontStyle.Bold; counterText.color = C_TextSec;

        // Status text sits just left of the counter.
        statusText = MakeText(top.transform, "", new Vector2(-196, 0), new Vector2(620, 54), TextAnchor.MiddleRight);
        var srt = statusText.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(1, 0.5f); srt.anchorMax = new Vector2(1, 0.5f); srt.pivot = new Vector2(1, 0.5f);
        srt.anchoredPosition = new Vector2(-196, 0);
        statusText.fontSize = 20; statusText.fontStyle = FontStyle.Normal; statusText.color = C_TextSec;

        // ── left palette ─────────────────────────────────────────
        // Left strip below the toolbar: x 0..PAL_W, y bottom..(top-BAR_H).
        var pal = palRoot = Panel(canvas.transform, "Palette", new Vector2(0, 0), new Vector2(0, 1),
            new Vector2(0, 0), new Vector2(PAL_W, -BAR_H), C_BgCard);
        EdgeLine(pal, Edge.Right, C_Accent, 2f);   // accent edge

        var palHdr = MakeText(pal.transform, "B L O C K S", new Vector2(16, -14), new Vector2(PAL_W - 32, 28), TextAnchor.MiddleLeft);
        var phrt = palHdr.GetComponent<RectTransform>();
        phrt.anchorMin = new Vector2(0, 1); phrt.anchorMax = new Vector2(0, 1); phrt.pivot = new Vector2(0, 1);
        phrt.anchoredPosition = new Vector2(16, -14);
        palHdr.fontSize = 18; palHdr.color = C_TextSec; palHdr.fontStyle = FontStyle.Bold;

        string[] names = { "Ground", "Platform", "Move H", "Move V", "Bounce", "Speed", "Wall", "Kill", "Checkpt", "Finish", "Rope", "Saw", "Wind", "Crumble", "Coin", "Zipline", "Shield", "Boost", "Flood" };
        BlockType[] types = { BlockType.Ground, BlockType.Platform, BlockType.MovingH, BlockType.MovingV, BlockType.Bounce, BlockType.Speed, BlockType.Wall, BlockType.Kill, BlockType.Checkpoint, BlockType.Finish,
                              BlockType.Rope, BlockType.Saw, BlockType.Wind, BlockType.Crumble, BlockType.Coin, BlockType.Zipline, BlockType.Shield, BlockType.Boost, BlockType.Flood };
        float py = -50;
        for (int i = 0; i < names.Length; i++)
        {
            var t = types[i];
            var btn = MakeButton(pal.transform, names[i], new Vector2(14, py), new Vector2(PAL_W - 28, 34),
                () => { tool = Tool.Place; placeType = t; HighlightPalette(); SetStatus("Place: " + names[System.Array.IndexOf(types, t)]); },
                C_BgRaised);
            var brt = btn.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0, 1); brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 1);
            brt.anchoredPosition = new Vector2(14, py);
            PaletteChip(btn, BlockSwatch(t));   // left colour swatch + left-aligned label
            paletteButtons.Add(btn);
            paletteOrder.Add(t);
            py -= 38;
        }

        py -= 10;   // divider gap before the player-start tool
        var palHdr2 = MakeText(pal.transform, "P L A Y E R", new Vector2(16, py), new Vector2(PAL_W - 32, 24), TextAnchor.MiddleLeft);
        var ph2rt = palHdr2.GetComponent<RectTransform>();
        ph2rt.anchorMin = new Vector2(0, 1); ph2rt.anchorMax = new Vector2(0, 1); ph2rt.pivot = new Vector2(0, 1);
        ph2rt.anchoredPosition = new Vector2(16, py);
        palHdr2.fontSize = 18; palHdr2.color = C_TextSec; palHdr2.fontStyle = FontStyle.Bold;
        py -= 34;

        startToolButton = MakeButton(pal.transform, "START", new Vector2(14, py), new Vector2(PAL_W - 28, 52),
            () => { tool = Tool.SetStart; HighlightPalette(); SetStatus("Click to set player start."); },
            C_Green);
        var srt2 = startToolButton.GetComponent<RectTransform>();
        srt2.anchorMin = new Vector2(0, 1); srt2.anchorMax = new Vector2(0, 1); srt2.pivot = new Vector2(0, 1);
        srt2.anchoredPosition = new Vector2(14, py);

        // ── bottom inspector ─────────────────────────────────────
        // Bottom strip: full width.
        inspectorBar = Panel(canvas.transform, "Inspector", new Vector2(0, 0), new Vector2(1, 0),
            new Vector2(0, 0), new Vector2(0, INS_H), C_BgCard);
        EdgeLine(inspectorBar, Edge.Top, C_Accent, 2f);   // accent top edge

        inspectorLabel = MakeText(inspectorBar.transform, "No selection", new Vector2(24, 0), new Vector2(330, 56), TextAnchor.MiddleLeft);
        var ilrt = inspectorLabel.GetComponent<RectTransform>();
        ilrt.anchorMin = new Vector2(0, 0.5f); ilrt.anchorMax = new Vector2(0, 0.5f); ilrt.pivot = new Vector2(0, 0.5f);
        ilrt.anchoredPosition = new Vector2(24, 0);
        inspectorLabel.fontSize = 24; inspectorLabel.color = C_TextPri;

        // group headers above each cluster
        InspectorHeader("SIZE",  360);
        InspectorHeader("SPEED", 760);

        float ix = 360;
        ix = AddInspectorBtn("W-", ix, () => ResizeSelected(-0.5f, 0));
        ix = AddInspectorBtn("W+", ix, () => ResizeSelected(0.5f, 0));
        ix = AddInspectorBtn("H-", ix, () => ResizeSelected(0, -0.25f));
        ix = AddInspectorBtn("H+", ix, () => ResizeSelected(0, 0.25f));
        ix = 760;
        var spdMinus = AddInspectorBtnGO("Spd-", ix, () => ChangeSpeed(-0.3f)); ix += 90;
        var spdPlus  = AddInspectorBtnGO("Spd+", ix, () => ChangeSpeed(0.3f));
        _spdMinus = spdMinus; _spdPlus = spdPlus;

        // Delete pinned to the right edge (destructive = edge, red).
        var delBtn = MakeButton(inspectorBar.transform, "Delete", new Vector2(-24, 0), new Vector2(150, 56), DeleteSelected, C_Red);
        var delrt = delBtn.GetComponent<RectTransform>();
        delrt.anchorMin = new Vector2(1, 0.5f); delrt.anchorMax = new Vector2(1, 0.5f); delrt.pivot = new Vector2(1, 0.5f);
        delrt.anchoredPosition = new Vector2(-24, 0);

        // Duplicate sits just left of Delete (non-destructive = accent blue).
        var dupBtn = MakeButton(inspectorBar.transform, "Duplicate", new Vector2(-190, 0), new Vector2(150, 56), DuplicateSelected, C_Accent);
        var duprt = dupBtn.GetComponent<RectTransform>();
        duprt.anchorMin = new Vector2(1, 0.5f); duprt.anchorMax = new Vector2(1, 0.5f); duprt.pivot = new Vector2(1, 0.5f);
        duprt.anchoredPosition = new Vector2(-190, 0);

        inspectorBar.SetActive(false);
        HighlightPalette();
    }

    GameObject _spdMinus, _spdPlus;

    float AddBar(GameObject parent, string label, float x, UnityEngine.Events.UnityAction onClick)
    {
        var b = MakeButton(parent.transform, label.ToUpperInvariant(), new Vector2(x, -14), new Vector2(118, 60), onClick, C_BgRaised);
        return x + 128;
    }

    float AddInspectorBtn(string label, float x, UnityEngine.Events.UnityAction onClick)
    {
        AddInspectorBtnGO(label, x, onClick);
        return x + 90;
    }

    GameObject AddInspectorBtnGO(string label, float x, UnityEngine.Events.UnityAction onClick)
        => AddInspectorBtnCol(label, x, onClick, C_BgRaised);

    GameObject AddInspectorBtnCol(string label, float x, UnityEngine.Events.UnityAction onClick, Color col)
    {
        var b = MakeButton(inspectorBar.transform, label, new Vector2(x, 0), new Vector2(80, 56), onClick, col);
        var rt = b.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 0.5f); rt.anchorMax = new Vector2(0, 0.5f); rt.pivot = new Vector2(0, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0);
        return b.gameObject;
    }

    // Small UPPERCASE section header sitting above an inspector button cluster.
    void InspectorHeader(string label, float x)
    {
        var t = MakeText(inspectorBar.transform, label, new Vector2(x, 37), new Vector2(200, 16), TextAnchor.MiddleLeft);
        var rt = t.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 0.5f); rt.anchorMax = new Vector2(0, 0.5f); rt.pivot = new Vector2(0, 0.5f);
        rt.anchoredPosition = new Vector2(x, 37);
        t.fontSize = 14; t.color = C_TextDim; t.fontStyle = FontStyle.Bold;
    }

    // Decorative coloured chip on the left of a palette button, label re-flowed right.
    void PaletteChip(Button btn, Color swatch)
    {
        var chip = new GameObject("Chip");
        chip.transform.SetParent(btn.transform, false);
        var img = chip.AddComponent<Image>();
        img.color = swatch;
        var rt = chip.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 0.5f); rt.anchorMax = new Vector2(0, 0.5f); rt.pivot = new Vector2(0, 0.5f);
        rt.anchoredPosition = new Vector2(14, 0); rt.sizeDelta = new Vector2(22, 22);

        var lbl = btn.GetComponentInChildren<Text>();
        if (lbl != null)
        {
            lbl.alignment = TextAnchor.MiddleLeft;
            lbl.fontSize = 22;
            var lrt = lbl.GetComponent<RectTransform>();
            lrt.offsetMin = new Vector2(44, 0);
            lrt.offsetMax = new Vector2(-6, 0);
        }
    }

    enum Edge { Top, Bottom, Left, Right }

    // Thin coloured accent line along one edge of a panel (cheap depth / grouping).
    void EdgeLine(GameObject parent, Edge edge, Color col, float thick)
    {
        var go = new GameObject("Edge");
        go.transform.SetParent(parent.transform, false);
        go.AddComponent<Image>().color = col;
        var rt = go.GetComponent<RectTransform>();
        switch (edge)
        {
            case Edge.Bottom:
                rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 0);
                rt.offsetMin = new Vector2(0, 0); rt.offsetMax = new Vector2(0, thick);
                break;
            case Edge.Top:
                rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1);
                rt.offsetMin = new Vector2(0, -thick); rt.offsetMax = new Vector2(0, 0);
                break;
            case Edge.Left:
                rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(0, 1);
                rt.offsetMin = new Vector2(0, 0); rt.offsetMax = new Vector2(thick, 0);
                break;
            case Edge.Right:
                rt.anchorMin = new Vector2(1, 0); rt.anchorMax = new Vector2(1, 1);
                rt.offsetMin = new Vector2(-thick, 0); rt.offsetMax = new Vector2(0, 0);
                break;
        }
    }

    void HighlightPalette()
    {
        for (int i = 0; i < paletteButtons.Count; i++)
        {
            var img = paletteButtons[i].GetComponent<Image>();
            bool on = tool == Tool.Place && paletteOrder[i] == placeType;
            img.color = on ? C_Accent : C_BgRaised;
            var lbl = paletteButtons[i].GetComponentInChildren<Text>();
            if (lbl) lbl.color = on ? C_TextPri : C_TextSec;
        }
        if (startToolButton != null)
        {
            var simg = startToolButton.GetComponent<Image>();
            bool son = tool == Tool.SetStart;
            simg.color = son ? C_Green : new Color(C_Green.r * 0.42f, C_Green.g * 0.42f, C_Green.b * 0.42f, 1f);
            var slbl = startToolButton.GetComponentInChildren<Text>();
            if (slbl) slbl.color = son ? C_TextPri : C_TextSec;
        }
    }

    void RefreshInspector()
    {
        bool valid = selected >= 0 && selected < level.blocks.Count;
        if (inspectorBar != null && !testMode) inspectorBar.SetActive(valid);
        if (valid)
        {
            var b = level.blocks[selected];
            inspectorLabel.text = $"{b.Type}   {b.w:0.0} x {b.h:0.0}";
            bool moving = b.Type == BlockType.MovingH || b.Type == BlockType.MovingV;
            if (_spdMinus) _spdMinus.SetActive(moving);
            if (_spdPlus) _spdPlus.SetActive(moving);
        }
    }

    void SetStatus(string s) { if (statusText) statusText.text = s; }

    // ── transient toast (non-blocking notices / warnings) ────────
    void ShowToast(string msg, Color col)
    {
        if (canvas == null) return;
        if (toastGO == null)
        {
            toastGO = Panel(canvas.transform, "Toast", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.06f, 0.94f));
            var rt = toastGO.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(860, 56);
            rt.anchoredPosition = new Vector2(0, -104);   // just below the 88px top bar
            EdgeLine(toastGO, Edge.Left, C_Gold, 4f);
            toastText = MakeText(toastGO.transform, "", Vector2.zero, new Vector2(820, 56), TextAnchor.MiddleCenter);
            var trt = toastText.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(18, 0); trt.offsetMax = new Vector2(-18, 0);
            toastText.fontSize = 22; toastText.fontStyle = FontStyle.Bold;
        }
        toastText.text = msg;
        toastText.color = col;
        toastGO.transform.SetAsLastSibling();   // render above any open modal
        toastGO.SetActive(true);
        toastHideAt = Time.unscaledTime + 3.2f;
    }

    void UpdateToast()
    {
        if (toastGO != null && toastGO.activeSelf && Time.unscaledTime >= toastHideAt)
            toastGO.SetActive(false);
    }

    void ExitEditor()
    {
        // Return to wherever we came from (Community Maps browser or main menu).
        string ret = string.IsNullOrEmpty(LevelSession.ReturnScene) ? "SampleScene" : LevelSession.ReturnScene;
        if (Application.CanStreamedLevelBeLoaded(ret))
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(ret);
            return;
        }
#if UNITY_EDITOR
        if (Application.isEditor) { UnityEditor.EditorApplication.isPlaying = false; return; }
#endif
        Application.Quit();
    }

    // ── modals ───────────────────────────────────────────────────
    void CloseModal() { if (modalRoot) Destroy(modalRoot); modalRoot = null; }

    GameObject MakeModal(string title, out Transform card)
    {
        CloseModal();
        modalRoot = Panel(canvas.transform, "Modal", new Vector2(0, 0), new Vector2(1, 1),
            Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.06f, 0.72f));
        var cardGO = Panel(modalRoot.transform, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, C_BgCard);
        var crt = cardGO.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(760, 560);
        crt.anchoredPosition = Vector2.zero;
        EdgeLine(cardGO, Edge.Top, C_Accent, 3f);   // accent header rule

        var tt = MakeText(cardGO.transform, title, Vector2.zero, new Vector2(700, 60), TextAnchor.MiddleCenter);
        var ttrt = tt.GetComponent<RectTransform>();
        ttrt.anchorMin = new Vector2(0.5f, 1); ttrt.anchorMax = new Vector2(0.5f, 1); ttrt.pivot = new Vector2(0.5f, 1);
        ttrt.anchoredPosition = new Vector2(0, -28);
        tt.fontSize = 44; tt.color = C_TextPri; tt.fontStyle = FontStyle.Normal; UIKit.Title(tt);
        card = cardGO.transform;
        return modalRoot;
    }

    void ShowSaveModal()
    {
        MakeModal("Save Level", out var card);
        var input = MakeInput(card, level.name, new Vector2(0, 150));
        MakeButton(card, "Save", new Vector2(-110, -220), new Vector2(180, 56), () =>
        {
            if (!LevelValidator.CanPublish(level, out string why))
            {
                ShowToast("Can't save: " + why, C_Red);
                return;   // keep the modal open so they can fix or cancel
            }
            var warns = LevelValidator.Warnings(level);
            string newName = string.IsNullOrWhiteSpace(input.text) ? "Untitled" : input.text.Trim();
            System.Action doSave = () =>
            {
                level.name = newName;
                if (LevelIO.Save(level, out string err))
                {
                    MarkClean(); _loadedName = newName;
                    SetStatus("Saved \"" + level.name + "\".");
                    ShowToast(warns.Count > 0 ? "Saved (warning: " + warns[0] + ")" : "Saved \"" + newName + "\"", warns.Count > 0 ? C_Gold : C_Green);
                }
                else SetStatus("Save failed: " + err);
                CloseModal();
            };
            // Saving under the name of ANOTHER existing map would silently clobber it — ask first.
            if (LevelIO.Exists(newName) && newName != _loadedName)
                ShowConfirm("Overwrite map?", "A map called \"" + newName + "\" already exists. Replace it?", "Overwrite", C_Red, doSave);
            else doSave();
        }, C_Green, new Vector2(0.5f, 0.5f));
        MakeButton(card, "Cancel", new Vector2(110, -220), new Vector2(180, 56), CloseModal, C_BgRaised, new Vector2(0.5f, 0.5f));
    }

    const int LOAD_PAGE = 6;
    int _loadPage;

    void ShowLoadModal() { ShowLoadModal(_loadPage); }

    void ShowLoadModal(int page)
    {
        MakeModal("Load Level", out var card);
        var names = LevelIO.List();
        if (names.Count == 0)
        {
            var empty = MakeText(card, "No saved levels yet.", Vector2.zero, new Vector2(600, 40), TextAnchor.MiddleCenter);
            empty.color = C_TextDim; empty.fontStyle = FontStyle.Normal;
        }
        int pages = Mathf.Max(1, (names.Count + LOAD_PAGE - 1) / LOAD_PAGE);
        _loadPage = page = Mathf.Clamp(page, 0, pages - 1);
        float y = 150;
        for (int i = page * LOAD_PAGE; i < Mathf.Min(names.Count, (page + 1) * LOAD_PAGE); i++)
        {
            string nm = names[i];
            MakeButton(card, nm, new Vector2(-45, y), new Vector2(560, 54), () => GuardUnsaved("Load \"" + nm + "\"?", () =>
            {
                var l = LevelIO.Load(nm);
                if (l != null) { level = l; selected = -1; history.Clear(); BuildPreview(); FocusCameraOnLevel(); MarkClean(); _loadedName = nm; SetStatus("Loaded \"" + nm + "\"."); }
                CloseModal();
            }), C_BgRaised, new Vector2(0.5f, 0.5f));
            MakeButton(card, "X", new Vector2(285, y), new Vector2(54, 54), () =>
                ShowConfirm("Delete map?", "\"" + nm + "\" will be deleted forever.", "Delete", C_Red, () =>
                {
                    LevelIO.Delete(nm); if (_loadedName == nm) _loadedName = null;
                    ShowToast("Deleted \"" + nm + "\"", C_Red); ShowLoadModal(_loadPage);
                }, ShowLoadModal), C_Red, new Vector2(0.5f, 0.5f));
            y -= 62;
        }
        if (pages > 1)
        {
            int p = page;
            var pg = MakeText(card, (page + 1) + " / " + pages, new Vector2(0, -232), new Vector2(160, 54), TextAnchor.MiddleCenter);
            pg.color = C_TextDim; pg.fontStyle = FontStyle.Normal;
            pg.rectTransform.anchorMin = pg.rectTransform.anchorMax = pg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            pg.rectTransform.anchoredPosition = new Vector2(0, -232);
            if (p > 0)         MakeButton(card, "PREV", new Vector2(-265, -232), new Vector2(150, 54), () => ShowLoadModal(p - 1), C_BgRaised, new Vector2(0.5f, 0.5f));
            if (p < pages - 1) MakeButton(card, "NEXT", new Vector2(-105, -232), new Vector2(150, 54), () => ShowLoadModal(p + 1), C_BgRaised, new Vector2(0.5f, 0.5f));
            MakeButton(card, "Close", new Vector2(240, -232), new Vector2(170, 54), CloseModal, C_BgRaised, new Vector2(0.5f, 0.5f));
            pg.rectTransform.anchoredPosition = new Vector2(70, -232);
        }
        else MakeButton(card, "Close", new Vector2(0, -232), new Vector2(180, 54), CloseModal, C_BgRaised, new Vector2(0.5f, 0.5f));
    }

    // ── unsaved-changes guard + generic confirm ──────────────────
    string _cleanJson, _loadedName;
    void MarkClean() { _cleanJson = level != null ? JsonUtility.ToJson(level) : null; }
    bool IsDirty => level != null && level.blocks != null && level.blocks.Count > 0
                    && JsonUtility.ToJson(level) != _cleanJson;

    void GuardUnsaved(string question, System.Action proceed)
    {
        if (!IsDirty) { proceed(); return; }
        ShowConfirm(question, "You have unsaved changes on this map. They will be lost.", "Discard", C_Red, proceed);
    }

    void ShowConfirm(string title, string msg, string yes, Color yesCol, System.Action onYes, System.Action onNo = null)
    {
        MakeModal(title, out var card);
        var crt = card.GetComponent<RectTransform>(); crt.sizeDelta = new Vector2(700, 340);
        var t = MakeText(card, msg, Vector2.zero, new Vector2(620, 110), TextAnchor.MiddleCenter);
        t.color = C_TextPri; t.fontStyle = FontStyle.Normal; t.fontSize = 28; t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        t.rectTransform.anchoredPosition = new Vector2(0, 15);
        MakeButton(card, yes, new Vector2(-120, -110), new Vector2(210, 60), () => { CloseModal(); onYes?.Invoke(); }, yesCol, new Vector2(0.5f, 0.5f));
        MakeButton(card, "Cancel", new Vector2(120, -110), new Vector2(210, 60), () => { CloseModal(); onNo?.Invoke(); }, C_BgRaised, new Vector2(0.5f, 0.5f));
    }

    void ShowShareModal()
    {
        if (!LevelValidator.CanPublish(level, out string why))
        {
            SetStatus("Can't share: " + why);
            ShowToast("Can't share: " + why, C_Red);
            return;
        }
        var shareWarns = LevelValidator.Warnings(level);
        if (shareWarns.Count > 0) ShowToast("Warning: " + shareWarns[0], C_Gold);

        MakeModal("Share Code", out var card);
        string code = LevelIO.ToShareCode(level);
        var input = MakeInput(card, code, new Vector2(0, 150));
        var hint = MakeText(card, "Copy this code, or paste one and Import.", new Vector2(0, 60), new Vector2(680, 40), TextAnchor.MiddleCenter);
        hint.color = C_TextSec; hint.fontStyle = FontStyle.Normal; hint.fontSize = 20;
        MakeButton(card, "Copy", new Vector2(-230, -220), new Vector2(170, 56), () =>
        {
            GUIUtility.systemCopyBuffer = input.text;
            SetStatus("Copied share code to clipboard.");
        }, C_Accent, new Vector2(0.5f, 0.5f));
        MakeButton(card, "Import", new Vector2(0, -220), new Vector2(170, 56), () =>
        {
            var l = LevelIO.FromShareCode(input.text);
            if (l != null) { level = l; selected = -1; history.Clear(); BuildPreview(); FocusCameraOnLevel(); SetStatus("Imported \"" + level.name + "\"."); CloseModal(); }
            else SetStatus("Invalid share code.");
        }, C_Green, new Vector2(0.5f, 0.5f));
        MakeButton(card, "Close", new Vector2(230, -220), new Vector2(170, 56), CloseModal, C_BgRaised, new Vector2(0.5f, 0.5f));
    }

    // ── uGUI factory helpers ─────────────────────────────────────
    GameObject Panel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color col)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<Image>().color = col;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.offsetMin = offMin; rt.offsetMax = offMax;
        return go;
    }

    Text MakeText(Transform parent, string content, Vector2 pos, Vector2 size, TextAnchor align)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.text = content; t.font = font; t.fontSize = 24; t.color = C_TextPri;
        t.alignment = align; t.fontStyle = FontStyle.Normal;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var rt = t.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return t;
    }

    Button MakeButton(Transform parent, string label, Vector2 pos, Vector2 size,
        UnityEngine.Events.UnityAction onClick, Color col, Vector2? anchor = null)
    {
        var go = new GameObject("Btn_" + label);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        UIKit.Rounded(img, col);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        if (onClick != null) btn.onClick.AddListener(onClick);
        var rt = go.GetComponent<RectTransform>();
        var a = anchor ?? new Vector2(0, 1);
        rt.anchorMin = rt.anchorMax = rt.pivot = a;
        rt.anchoredPosition = pos; rt.sizeDelta = size;

        // subtle bottom edge for depth (added before the label so it sits behind)
        var sh = new GameObject("Shadow");
        sh.transform.SetParent(go.transform, false);
        sh.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);   // kit: rounded, no flat bottom bar
        var shrt = sh.GetComponent<RectTransform>();
        shrt.anchorMin = new Vector2(0, 0); shrt.anchorMax = new Vector2(1, 0);
        shrt.offsetMin = new Vector2(0, -3); shrt.offsetMax = new Vector2(0, 3);

        var txt = MakeText(go.transform, label, Vector2.zero, size, TextAnchor.MiddleCenter);
        var trt = txt.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        txt.fontSize = 24; txt.color = Color.white;
        var tol = txt.gameObject.AddComponent<Outline>(); tol.effectColor = new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.85f); tol.effectDistance = new Vector2(2, -2);
        return btn;
    }

    InputField MakeInput(Transform parent, string value, Vector2 pos)
    {
        var go = new GameObject("Input");
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        UIKit.Rounded(img, C_BgRaised);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(680, 60);

        var txtGO = new GameObject("Text");
        txtGO.transform.SetParent(go.transform, false);
        var txt = txtGO.AddComponent<Text>();
        txt.font = font; txt.fontSize = 24; txt.color = Color.white;
        txt.alignment = TextAnchor.MiddleLeft; txt.supportRichText = false;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        var trt = txt.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(12, 4); trt.offsetMax = new Vector2(-12, -4);

        var inp = go.AddComponent<InputField>();
        inp.textComponent = txt;
        inp.text = value;
        inp.lineType = InputField.LineType.SingleLine;
        return inp;
    }

    static Sprite _quad;
    static Sprite MakeQuad()
    {
        if (_quad != null) return _quad;
        var tex = new Texture2D(4, 4);
        var px = new Color[16];
        for (int i = 0; i < 16; i++) px[i] = Color.white;
        tex.SetPixels(px); tex.Apply();
        _quad = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 4);
        return _quad;
    }
}
