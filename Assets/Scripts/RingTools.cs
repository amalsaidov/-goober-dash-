using UnityEngine;
using UnityEngine.UI;

/// KRIS 12-29 00:2x (b) / 00:3x / 00:4x — the RING panel, the SAME for every player (no tester mode, no accounts):
/// a gear button next to pause opens a small side panel (the game keeps running; tap outside closes it):
///   HERO  — five portraits, tap = swap the hero in place (position, momentum and weapon kept; frames, combo set,
///           mass and hero flavour follow the new hero; the pick is saved like a pick in HEROES);
///   FLY   — on/off: no gravity, JUMP held = up, DOWN (S / arrow) = down, otherwise a slow sink; dash still works;
///   RESET DUMMIES — every dummy back on its mark;
///   read-only numbers: speed, last hit (move + knockback), combo step.
/// Only in the solo ring (Training + training dummies on the map). Keyboard: T panel, 1-5 heroes, F fly.
[DefaultExecutionOrder(20)]
public class RingTools : MonoBehaviour
{
    static RingTools _inst;
    public static bool Fly { get; private set; }
    public static int Swaps;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (_inst != null) return;
        var go = new GameObject("RingTools"); DontDestroyOnLoad(go); _inst = go.AddComponent<RingTools>();
    }

    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    static string L(string en, string ru) => Ru ? ru : en;

    // human
    RacerBody _me; Rigidbody2D _rb; CharacterRunner _cr; RacerAttack _ra; PlayerController _pc;
    float _gSaved = -1f, _scanT;
    int _pendingHero = -1;

    // UI
    Canvas _cv; GameObject _btn, _panel, _blocker; Text _flyLbl, _stats; Image _flyFill;
    readonly Image[] _rims = new Image[5];
    bool _open;

    bool Active
    {
        get
        {
            if (Showcase.Running) return false;
            if (NetRoom.InRace || !RaceManager.Training || TrainingDummy.All.Count == 0 || RaceManager.Instance == null || !RaceManager.Instance.IsRacing) return false;
            if (PauseManager.Instance != null && PauseManager.Instance.IsPaused) return false;
            return _me != null && _me.isActiveAndEnabled;
        }
    }

    void Update()
    {
        if (_me == null && Time.unscaledTime > _scanT)
        {
            _scanT = Time.unscaledTime + 0.5f;
            foreach (var b in RacerBody.All) if (b != null && b.IsHuman) { Bind(b); break; }
        }
        bool on = Active;
        if (!on)
        {
            if (Fly) SetFly(false);
            if (_cv != null && _cv.gameObject.activeSelf) { _cv.gameObject.SetActive(false); }
            return;
        }
        // cycle 46: a freshly built canvas is already active, so the old "activate → Show(false)" never ran on the first
        // ring entry: the panel came up OPEN with an empty FLY row (_open was false → no Refresh) and its full-screen
        // tap-outside blocker ate the first touch on the move/jump buttons. Start closed.
        if (_cv == null) { Build(); Show(false); }
        if (!_cv.gameObject.activeSelf) { _cv.gameObject.SetActive(true); Show(false); }

        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (kb.tKey.wasPressedThisFrame) Show(!_open);
            if (kb.fKey.wasPressedThisFrame) SetFly(!Fly);
            if (kb.digit1Key.wasPressedThisFrame) Swap(0);
            if (kb.digit2Key.wasPressedThisFrame) Swap(1);
            if (kb.digit3Key.wasPressedThisFrame) Swap(2);
            if (kb.digit4Key.wasPressedThisFrame) Swap(3);
            if (kb.digit5Key.wasPressedThisFrame) Swap(4);
        }
        if (_pendingHero >= 0 && (_ra == null || !_ra.Busy)) { int h = _pendingHero; _pendingHero = -1; DoSwap(h); }
        if (_open) Refresh();
    }

    void Bind(RacerBody b)
    {
        _me = b; _rb = b.GetComponent<Rigidbody2D>(); _cr = b.GetComponent<CharacterRunner>();
        _ra = b.GetComponent<RacerAttack>(); _pc = b.GetComponent<PlayerController>();
        _gSaved = -1f; Fly = false;
    }

    // ── FLY ───────────────────────────────────────────────────────────────────────────────────────
    const float FLY_UP = 8f, FLY_DOWN = -8f, FLY_SINK = -1.5f;
    void SetFly(bool on)
    {
        if (on == Fly) return;
        Fly = on;
        if (_rb != null)
        {
            if (on) { _gSaved = _rb.gravityScale; _rb.gravityScale = 0f; _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, Mathf.Max(0f, _rb.linearVelocity.y)); }
            else if (_gSaved >= 0f) _rb.gravityScale = _gSaved;
        }
        Debug.Log("[RingTools] fly=" + (on ? 1 : 0));
        if (_flyLbl != null) Refresh();
    }

    void FixedUpdate()
    {
        if (!Fly || _rb == null) return;
        if (_rb.gravityScale != 0f) { _gSaved = _rb.gravityScale; _rb.gravityScale = 0f; }
        if (_ra != null && _ra.Busy) return;   // dive / comet keep their own path
        var kb = UnityEngine.InputSystem.Keyboard.current;
        bool up = (kb != null && kb.spaceKey.isPressed) || TouchInput.jumpHeld;
        bool down = kb != null && (kb.sKey.isPressed || kb.downArrowKey.isPressed);
        float vy = up ? FLY_UP : down ? FLY_DOWN : FLY_SINK;
        _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, vy);
    }

    // ── HERO swap ─────────────────────────────────────────────────────────────────────────────────
    void Swap(int i)
    {
        if (_cr == null) return;
        i = Mathf.Abs(i) % CharacterRunner.SETS.Length;
        if (_ra != null && _ra.Busy) { _pendingHero = i; return; }
        DoSwap(i);
    }
    void DoSwap(int i)
    {
        if (_cr == null || _cr.setIndex == i) { Refresh(); return; }
        CharacterRunner.PlayerChoice = i;
        _cr.SetCharacter(i);
        if (_ra != null) _ra.RefreshHeroLook();
        Swaps++;
        var p = _me.transform.position;
        DashFx.DjPuff(new Vector2(p.x, p.y - 0.5f), 9);
        Sfx.PlayPitched("shield", 0.7f, 1.2f, 0.05f, 0.03f);
        UIManager.Instance?.ShowMessage(ProfilePanel.HERO_NAMES[i], new Color(1f, 0.85f, 0.4f));
        Debug.Log($"[RingTools] hero={i} {CharacterRunner.SETS[i]}");
        Refresh();
    }

    // ── UI ────────────────────────────────────────────────────────────────────────────────────────
    void Build()
    {
        var cgo = new GameObject("RingToolsCanvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);
        _cv = cgo.AddComponent<Canvas>(); _cv.renderMode = RenderMode.ScreenSpaceOverlay; _cv.sortingOrder = 205;
        var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
        cgo.AddComponent<GraphicRaycaster>();
        var root = Rt("Safe", cgo.transform); Stretch(root);
        FitSafe(root);

        // tap-outside blocker (transparent), under the panel
        _blocker = Rt("Blocker", root).gameObject; Stretch((RectTransform)_blocker.transform);
        var bi = _blocker.AddComponent<Image>(); bi.color = new Color(0f, 0f, 0f, 0.001f);
        _blocker.AddComponent<Button>().onClick.AddListener(() => Show(false));

        // gear button, right of the pause button (pause: top-left 78,-78, 124 px since design audit D052)
        var b = Rt("RT_Btn", root); b.anchorMin = b.anchorMax = new Vector2(0, 1); b.pivot = new Vector2(0.5f, 0.5f);
        b.sizeDelta = new Vector2(96, 96); b.anchoredPosition = new Vector2(204, -78);
        var bimg = b.gameObject.AddComponent<Image>(); UIKit.Rounded(bimg, new Color(0f, 0f, 0f, 0.45f));
        var ring = UIKit.Inset(b, "Rim", new Color(1f, 0.82f, 0.23f, 0.9f), 0f); ring.transform.SetAsFirstSibling();
        UIKit.Inset(b, "Fill", new Color(0.09f, 0.11f, 0.16f, 0.92f), 4f);
        var ic = Rt("Icon", b); ic.sizeDelta = new Vector2(56, 56);
        var icI = ic.gameObject.AddComponent<RawImage>(); icI.texture = Resources.Load<Texture2D>("UI/gear"); icI.raycastTarget = false;
        b.gameObject.AddComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); Show(!_open); });
        _btn = b.gameObject;

        // panel
        var pn = Rt("RT_Panel", root); pn.anchorMin = pn.anchorMax = new Vector2(0, 1); pn.pivot = new Vector2(0, 1);
        pn.sizeDelta = new Vector2(520, 520); pn.anchoredPosition = new Vector2(16, -116);
        var pimg = pn.gameObject.AddComponent<Image>(); UIKit.Rounded(pimg, new Color(1f, 1f, 1f, 0.16f));
        UIKit.Inset(pn, "Fill", new Color(0.09f, 0.11f, 0.157f, 0.94f), 3f);
        _panel = pn.gameObject;
        float y = -22f;
        Label(pn, L("RING", "РИНГ"), 34, UIKit.Pink, new Vector2(24, y), new Vector2(472, 44), TextAnchor.MiddleLeft);
        y -= 54f;
        Label(pn, L("HERO", "ГЕРОЙ"), 24, UIKit.Muted, new Vector2(24, y), new Vector2(472, 30), TextAnchor.MiddleLeft);
        y -= 36f;
        for (int i = 0; i < 5; i++)
        {
            int idx = i;
            var c = Rt("Hero" + i, pn); c.anchorMin = c.anchorMax = new Vector2(0, 1); c.pivot = new Vector2(0, 1);
            c.sizeDelta = new Vector2(88, 120); c.anchoredPosition = new Vector2(24 + i * 96, y);
            var cim = c.gameObject.AddComponent<Image>(); UIKit.Rounded(cim, new Color(1f, 1f, 1f, 0.16f)); _rims[i] = cim;
            UIKit.Inset(c, "Fill", new Color(0.141f, 0.169f, 0.235f, 1f), 4f);
            var av = Rt("Ava", c); av.anchorMin = av.anchorMax = new Vector2(0.5f, 1f); av.pivot = new Vector2(0.5f, 1f);
            av.sizeDelta = new Vector2(76, 76); av.anchoredPosition = new Vector2(0, -6);
            var ai = av.gameObject.AddComponent<RawImage>(); ai.texture = Customize.AvaTex(i); ai.raycastTarget = false;
            var nm = Label(c, ProfilePanel.HERO_NAMES[i], 22, UIKit.Cream, new Vector2(0, -86), new Vector2(88, 28), TextAnchor.MiddleCenter);
            nm.rectTransform.anchoredPosition = new Vector2(0, -86);
            c.gameObject.AddComponent<Button>().onClick.AddListener(() => Swap(idx));
        }
        y -= 136f;
        // FLY toggle
        var fb = BigButton(pn, "Fly", new Vector2(24, y), out _flyLbl, out _flyFill);
        fb.onClick.AddListener(() => { Sfx.Play("click"); SetFly(!Fly); });
        y -= 96f;
        var rb = BigButton(pn, "Reset", new Vector2(24, y), out var rl, out _);
        rl.text = L("RESET DUMMIES", "СБРОСИТЬ МАНЕКЕНЫ");
        rb.onClick.AddListener(() => { Sfx.Play("click"); TrainingDummy.ResetAll(); Debug.Log("[RingTools] reset dummies"); });
        y -= 100f;
        _stats = Label(pn, "", 28, UIKit.Cream, new Vector2(24, y), new Vector2(472, 72), TextAnchor.UpperLeft);
        pn.sizeDelta = new Vector2(520, -y + 84f);
    }

    Button BigButton(RectTransform parent, string name, Vector2 at, out Text lbl, out Image fill)
    {
        var r = Rt(name, parent); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1);
        r.sizeDelta = new Vector2(472, 84); r.anchoredPosition = at;
        var im = r.gameObject.AddComponent<Image>(); UIKit.Rounded(im, new Color(1f, 1f, 1f, 0.16f));
        fill = UIKit.Inset(r, "Fill", new Color(0.141f, 0.169f, 0.235f, 1f), 4f);
        lbl = Label(r, "", 30, UIKit.Cream, Vector2.zero, new Vector2(472, 84), TextAnchor.MiddleCenter);
        lbl.rectTransform.anchorMin = lbl.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); lbl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        lbl.rectTransform.anchoredPosition = Vector2.zero;
        return r.gameObject.AddComponent<Button>();
    }

    void Show(bool open)
    {
        _open = open;
        if (_panel != null) _panel.SetActive(open);
        if (_blocker != null) _blocker.SetActive(open);
        if (open) Refresh();
        Debug.Log("[RingTools] panel=" + (open ? 1 : 0));
    }

    void Refresh()
    {
        if (_panel == null) return;
        int cur = _cr != null ? _cr.setIndex % 5 : 0;
        for (int i = 0; i < 5; i++) if (_rims[i] != null) _rims[i].color = i == cur ? UIKit.Pink : new Color(1f, 1f, 1f, 0.16f);
        if (_flyLbl != null)
        {
            _flyLbl.text = L("FLY: ", "ПОЛЁТ: ") + (Fly ? L("ON", "ВКЛ") : L("OFF", "ВЫКЛ"));
            _flyLbl.color = Fly ? UIKit.Ink : UIKit.Cream;
            _flyFill.color = Fly ? UIKit.Pink : new Color(0.141f, 0.169f, 0.235f, 1f);
        }
        if (_stats != null && _rb != null)
        {
            float sp = Mathf.Abs(_rb.linearVelocity.x);
            string hit = TrainingDummy.LastKb >= 0f ? TrainingDummy.LastMove + " " + TrainingDummy.LastKb.ToString("0.#") : "—";
            int step = _ra != null ? _ra.StringHits : 0;
            _stats.text = L("SPEED ", "СКОРОСТЬ ") + sp.ToString("0.0") + "    " + L("COMBO ", "КОМБО ") + (step > 0 ? step.ToString() : "—")
                        + "\n" + L("LAST HIT ", "УДАР ") + hit;
        }
    }

    // ── helpers ───────────────────────────────────────────────────────────────────────────────────
    static RectTransform Rt(string n, Transform parent)
    {
        var go = new GameObject(n, typeof(RectTransform)); go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
    static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static void FitSafe(RectTransform r)
    {
        var sa = SafeArea.Rect; float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
        r.anchorMin = new Vector2(sa.xMin / w, sa.yMin / h); r.anchorMax = new Vector2(sa.xMax / w, sa.yMax / h);
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
    static Text Label(RectTransform parent, string s, int size, Color c, Vector2 at, Vector2 sz, TextAnchor a)
    {
        var r = Rt("T", parent); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1);
        r.sizeDelta = sz; r.anchoredPosition = at;
        var t = r.gameObject.AddComponent<Text>(); t.font = UIKit.Font(); t.fontSize = size; t.color = c; t.alignment = a; t.text = s;
        t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
