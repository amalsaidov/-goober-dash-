using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// D1 (Kris: «ТЫ ПРОШЁЛ!» + наблюдение за другими < имя >): after the human crosses the line in a non-final round the
/// camera follows the racers still running. Bottom bar "<  WATCHING name  >", arrows / A-D / taps cycle (leader first),
/// auto-skip when the watched racer finishes. Built at runtime from the skinned place chip, like the qualified chip.
public class SpectateHud : MonoBehaviour
{
    public static bool Active { get; private set; }
    /// D2: the human was eliminated and keeps watching the remaining rounds (ДОМОЙ button) — survives round changes.
    public static bool Out { get; private set; }
    /// D4: the finished human chose ПРИЗРАК (free-flying ghost) instead of watching.
    public static bool Ghosting { get; private set; }
    static SpectateHud _inst;

    RacePlayer _human, _watch;
    GameObject _root;
    Text _banner, _name, _hint, _sub, _tabWatch, _tabGhost, _home;
    GameObject _barL, _barR, _barN, _tabs, _homeGo;
    float _bannerT;

    static SpectateHud Inst()
    {
        if (_inst != null) return _inst;
        var ui = UIManager.Instance; if (ui == null) return null;
        _inst = ui.gameObject.AddComponent<SpectateHud>();
        return _inst;
    }

    public static void Begin(RacePlayer human) => Begin(human, false, null);

    /// D2: eliminated → «ТЫ ВЫБЫЛ!» + result line + spectate bar + big ДОМОЙ.
    public static void BeginOut(RacePlayer human, string sub) => Begin(human, true, sub);

    static void Begin(RacePlayer human, bool outMode, string sub)
    {
        var s = Inst(); if (s == null || human == null) return;
        if (!s.Build()) return;
        Out = outMode; Ghosting = false;
        s._subText = sub ?? "";
        s._human = human; s._watch = null;
        if (human.TryGetComponent<PlayerController>(out var pc)) pc.canControl = false;   // the hero is done — inert
        if (human.TryGetComponent<Rigidbody2D>(out var rb)) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        if (human.TryGetComponent<RacerBody>(out var body)) body.IntentVx = 0f;
        TouchControlsOverlay.Instance?.SetMoveButtonsVisible(false);   // pause stays
        Active = true;
        s._root.SetActive(true);
        s._bannerT = 0f;
        s.Layout();
        s.Refresh();
        if (!s.WatchIndex(0)) { End(true); return; }
        Debug.Log("[Spectate] begin, watching " + PlayerNameTag.NameOf(s._watch.transform));
    }

    /// Round changes call End() — an eliminated spectator (Out) keeps watching; force=true for menu / rematch / match over.
    public static void End(bool force = false)
    {
        if (!Active) return;
        if (Out && !force) return;
        Active = false; Out = false;
        var s = _inst; if (s == null) return;
        if (Ghosting && s._human != null) GhostFly.Stop(s._human.gameObject);
        Ghosting = false;
        if (s._root != null) s._root.SetActive(false);
        var cf = CameraFollow.Instance;
        if (cf != null && s._human != null) { cf.enabled = true; cf.SetTarget(s._human.transform); }
        TouchControlsOverlay.Instance?.SetMoveButtonsVisible(true);
        s._watch = null;
        Debug.Log("[Spectate] end");
    }

    string _subText = "";

    /// D4 tabs: СМОТРЕТЬ ↔ ПРИЗРАК
    void SetGhost(bool on)
    {
        if (!Active || Out || _human == null || on == Ghosting) return;
        Ghosting = on;
        if (on)
        {
            GhostFly.Begin(_human.gameObject);
            CameraFollow.Instance?.SetTarget(_human.transform);
            TouchControlsOverlay.Instance?.SetMoveButtonsVisible(true);
        }
        else
        {
            GhostFly.Stop(_human.gameObject);
            TouchControlsOverlay.Instance?.SetMoveButtonsVisible(false);
            WatchIndex(0);
        }
        Sfx.Play("beep", 0.25f);
        Layout(); Refresh();
        Debug.Log("[Spectate] mode " + (on ? "ghost" : "watch"));
    }

    void GoHome()
    {
        Debug.Log("[Spectate] home");
        Sfx.Play("beep", 0.25f);
        RaceManager.Instance?.ReturnToMainMenu();
    }

    /// which pieces show in each mode
    void Layout()
    {
        bool bar = !Ghosting;
        if (_barL) _barL.SetActive(bar); if (_barR) _barR.SetActive(bar); if (_barN) _barN.SetActive(bar);
        if (_hint) _hint.gameObject.SetActive(true);
        if (_tabs) _tabs.SetActive(!Out);
        if (_homeGo) _homeGo.SetActive(Out);
        if (_sub) _sub.gameObject.SetActive(Out && _subText.Length > 0);
        if (_banner) _banner.color = Out ? new Color(1f, 0.42f, 0.52f) : new Color(1f, 0.84f, 0.30f);
    }

    List<RacePlayer> Candidates() => RaceManager.Instance != null ? RaceManager.Instance.SpectateCandidates() : new List<RacePlayer>();

    bool WatchIndex(int i)
    {
        var c = Candidates(); if (c.Count == 0) return false;
        i = ((i % c.Count) + c.Count) % c.Count;
        _watch = c[i];
        CameraFollow.Instance?.SetTarget(_watch.transform);
        SetName();
        return true;
    }

    void Cycle(int dir)
    {
        var c = Candidates(); if (c.Count == 0) return;
        int i = _watch != null ? c.IndexOf(_watch) : -1;
        WatchIndex(i < 0 ? 0 : i + dir);
        Sfx.Play("beep", 0.2f);
    }

    void Update()
    {
        if (!Active) return;
        if (PauseManager.Instance != null && PauseManager.Instance.IsPaused) return;
        var kb = Keyboard.current;
        if (kb != null && !Ghosting)
        {
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Cycle(+1);
            else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Cycle(-1);
        }
        // watched racer crossed the line / was removed → jump to the leader still running (camera stays if nobody is)
        if (!Ghosting && (_watch == null || !_watch.gameObject.activeInHierarchy || _watch.hasFinished)) WatchIndex(0);
        // banner pops in (overshoot) during its first 0.35 s
        if (_banner != null && _bannerT < 0.35f)
        {
            _bannerT += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_bannerT / 0.35f);
            float sc = k < 0.6f ? Mathf.Lerp(0.4f, 1.12f, k / 0.6f) : Mathf.Lerp(1.12f, 1f, (k - 0.6f) / 0.4f);
            _banner.transform.localScale = new Vector3(sc, sc, 1f);
        }
    }

    void OnEnable()  { LocalizationManager.OnLanguageChanged += Refresh; }
    void OnDisable() { LocalizationManager.OnLanguageChanged -= Refresh; }

    void Refresh()
    {
        if (_root == null) return;
        var L = LocalizationManager.Instance;
        bool ru = L != null && L.Current == LocalizationManager.Lang.Russian;
        _banner.text = Out ? (ru ? "ТЫ ВЫБЫЛ!" : "YOU'RE OUT!") : (L != null ? L.Get("spectate.qualified") : "YOU QUALIFIED!");
        _hint.text = Ghosting ? (ru ? "ты призрак: летай где хочешь, никому не мешаешь" : "you're a ghost: fly anywhere, you can't touch anyone")
                              : (L != null ? L.Get("spectate.hint") : "<  >   switch racer");
        if (_sub) _sub.text = _subText;
        if (_tabWatch) { _tabWatch.text = ru ? "СМОТРЕТЬ" : "WATCH"; _tabWatch.color = Ghosting ? new Color(0.96f, 0.92f, 0.79f, 0.55f) : new Color(1f, 0.84f, 0.30f); }
        if (_tabGhost) { _tabGhost.text = ru ? "ПРИЗРАК" : "GHOST"; _tabGhost.color = Ghosting ? new Color(1f, 0.84f, 0.30f) : new Color(0.96f, 0.92f, 0.79f, 0.55f); }
        if (_home) _home.text = ru ? "ДОМОЙ" : "HOME";
        SetName();
    }

    void SetName()
    {
        if (_name == null) return;
        var L = LocalizationManager.Instance;
        string who = _watch != null ? PlayerNameTag.NameOf(_watch.transform) : "";
        _name.text = string.Format(L != null ? L.Get("spectate.watching.fmt") : "WATCHING {0}", "<color=#FFD54A>" + who + "</color>");
    }

    // ── UI ─────────────────────────────────────────────────────────────────
    bool Build()
    {
        if (_root != null) return true;
        var ui = UIManager.Instance;
        if (ui == null || ui.hudRoot == null || ui.positionText == null) return false;
        var chip = ui.positionText.transform.parent.gameObject;          // skinned slanted plate (Pos_HBg)
        Font font = ui.timerText != null ? ui.timerText.font : ui.positionText.font;

        _root = new GameObject("Spectate", typeof(RectTransform));
        var rrt = (RectTransform)_root.transform;
        rrt.SetParent(ui.hudRoot.transform, false);
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;

        // big gold banner under the coin chip
        var bgo = new GameObject("SpecBanner", typeof(RectTransform));
        bgo.transform.SetParent(_root.transform, false);
        _banner = bgo.AddComponent<Text>(); _banner.raycastTarget = false; _banner.font = font;
        _banner.fontSize = 84; _banner.alignment = TextAnchor.MiddleCenter;
        _banner.horizontalOverflow = HorizontalWrapMode.Overflow; _banner.verticalOverflow = VerticalWrapMode.Overflow;
        _banner.color = new Color(1f, 0.84f, 0.30f);
        var bol = bgo.AddComponent<Outline>(); bol.effectColor = new Color(0.11f, 0.06f, 0.19f, 1f); bol.effectDistance = new Vector2(5, -5);
        var bsh = bgo.AddComponent<Shadow>(); bsh.effectColor = new Color(0.91f, 0.12f, 0.39f, 1f); bsh.effectDistance = new Vector2(0, -9);
        var brt = (RectTransform)bgo.transform; brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 1f);
        brt.anchoredPosition = new Vector2(0f, -190f); brt.sizeDelta = new Vector2(1200, 110);

        // bottom bar: [<] [ WATCHING name ] [>]
        _name = ChipClone(chip, "SpecName", new Vector2(0f, 46f), new Vector2(620, 84), 34);
        _name.supportRichText = true;
        var l = ChipClone(chip, "SpecPrev", new Vector2(-380f, 46f), new Vector2(110, 84), 48); l.text = "<";
        var r = ChipClone(chip, "SpecNext", new Vector2(380f, 46f), new Vector2(110, 84), 48); r.text = ">";
        MakeButton(l.transform.parent.gameObject, () => Cycle(-1));
        MakeButton(r.transform.parent.gameObject, () => Cycle(+1));
        _barN = _name.transform.parent.gameObject; _barL = l.transform.parent.gameObject; _barR = r.transform.parent.gameObject;

        // D2 result line under the banner
        var sgo = new GameObject("SpecSub", typeof(RectTransform));
        sgo.transform.SetParent(_root.transform, false);
        _sub = sgo.AddComponent<Text>(); _sub.raycastTarget = false; _sub.font = font;
        _sub.fontSize = 30; _sub.alignment = TextAnchor.UpperCenter;
        _sub.horizontalOverflow = HorizontalWrapMode.Overflow; _sub.verticalOverflow = VerticalWrapMode.Overflow;
        _sub.color = new Color(0.96f, 0.92f, 0.79f);
        var sol = sgo.AddComponent<Outline>(); sol.effectColor = new Color(0.11f, 0.06f, 0.19f, 0.95f); sol.effectDistance = new Vector2(3, -3);
        var srt = (RectTransform)sgo.transform; srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 1f);
        srt.anchoredPosition = new Vector2(0f, -300f); srt.sizeDelta = new Vector2(1200, 120);

        // D4 tabs [СМОТРЕТЬ] [ПРИЗРАК] under the banner (top half: clear of the touch buttons)
        _tabs = new GameObject("SpecTabs", typeof(RectTransform));
        var trt = (RectTransform)_tabs.transform; trt.SetParent(_root.transform, false);
        trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 1f); trt.anchoredPosition = new Vector2(0f, -310f); trt.sizeDelta = new Vector2(10, 10);
        _tabWatch = ChipClone(chip, "SpecTabWatch", new Vector2(-170f, 0f), new Vector2(300, 80), 36, _tabs.transform, 1f);
        _tabGhost = ChipClone(chip, "SpecTabGhost", new Vector2(170f, 0f), new Vector2(300, 80), 36, _tabs.transform, 1f);
        MakeButton(_tabWatch.transform.parent.gameObject, () => SetGhost(false));
        MakeButton(_tabGhost.transform.parent.gameObject, () => SetGhost(true));

        // D2 big ДОМОЙ button
        _home = ChipClone(chip, "SpecHome", new Vector2(0f, -430f), new Vector2(440, 110), 56, _root.transform, 1f);
        _home.color = new Color(1f, 0.84f, 0.30f);
        _homeGo = _home.transform.parent.gameObject;
        var himg = _homeGo.GetComponent<Image>(); if (himg != null) himg.color = new Color(0.91f, 0.12f, 0.39f, 1f);
        MakeButton(_homeGo, GoHome);

        var hgo = new GameObject("SpecHint", typeof(RectTransform));
        hgo.transform.SetParent(_root.transform, false);
        _hint = hgo.AddComponent<Text>(); _hint.raycastTarget = false; _hint.font = font;
        _hint.fontSize = 24; _hint.alignment = TextAnchor.MiddleCenter;
        _hint.horizontalOverflow = HorizontalWrapMode.Overflow; _hint.verticalOverflow = VerticalWrapMode.Overflow;
        _hint.color = new Color(0.96f, 0.92f, 0.79f, 0.85f);
        var hol = hgo.AddComponent<Outline>(); hol.effectColor = new Color(0.11f, 0.06f, 0.19f, 0.95f); hol.effectDistance = new Vector2(2, -2);
        var hrt = (RectTransform)hgo.transform; hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 0f);
        hrt.anchoredPosition = new Vector2(0f, 142f); hrt.sizeDelta = new Vector2(800, 36);

        _root.SetActive(false);
        return true;
    }

    Text ChipClone(GameObject src, string name, Vector2 pos, Vector2 size, int fontSize) => ChipClone(src, name, pos, size, fontSize, _root.transform, 0f);

    Text ChipClone(GameObject src, string name, Vector2 pos, Vector2 size, int fontSize, Transform parent, float anchorY)
    {
        var go = Instantiate(src, parent, false); go.name = name + "_HBg";
        go.SetActive(true);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, anchorY);
        rt.anchoredPosition = pos; rt.sizeDelta = size; go.transform.localScale = Vector3.one;
        var t = go.GetComponentInChildren<Text>(true); t.gameObject.name = name;
        t.fontSize = fontSize; t.text = ""; t.color = new Color(0.96f, 0.92f, 0.79f);
        t.alignment = TextAnchor.MiddleCenter; t.transform.localScale = Vector3.one; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }

    static void MakeButton(GameObject go, UnityEngine.Events.UnityAction onClick)
    {
        var img = go.GetComponent<Image>();
        if (img == null) { img = go.AddComponent<Image>(); img.color = new Color(0, 0, 0, 0); }
        img.raycastTarget = true;
        var b = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(onClick);
    }
}
