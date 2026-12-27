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
    /// M1: the finished ghost's FLY toggle (off = physical ghost that runs/jumps and uses the mechanics)
    public static bool Flying { get; private set; }
    const string PREF_FLY = "spec_fly";
    /// review-2 R2: the out banner has shrunk into the compact top strip (after 2.5 s)
    public static bool Compact { get; private set; }
    static SpectateHud _inst;

    RacePlayer _human, _watch;
    GameObject _root;
    Text _banner, _name, _hint, _sub, _tabWatch, _tabGhost, _home, _again, _fly;
    GameObject _barL, _barR, _barN, _tabs, _homeGo, _againGo, _flyGo;
    float _bannerT, _outT;
    static readonly Vector2 BANNER_FULL = new Vector2(0f, -190f), BANNER_SMALL = new Vector2(0f, -165f);
    static readonly Vector2 SUB_FULL = new Vector2(0f, -300f), SUB_SMALL = new Vector2(0f, -228f);
    const float COMPACT_AT = 2.5f, COMPACT_DUR = 0.4f, BANNER_SMALL_SCALE = 0.55f;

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
        s._bannerT = 0f; s._outT = 0f; Compact = false;
        s.ApplyCompact(0f);
        s.Layout();
        s.Refresh();
        if (outMode) UIManager.Instance?.ShowOut();   // task 30: OUT chip at once (the old place stayed up)
        if (!s.WatchIndex(0))
        {
            // task 29 / G32: out at the cut → everyone left has finished, nobody to watch yet. Stay in the show and pick
            // the leader as soon as the next round's racers exist (Update retries every frame).
            if (!outMode) { End(true); return; }
            s._watch = null; s.SetName();
        }
        Debug.Log("[Spectate] begin, watching " + (s._watch != null ? PlayerNameTag.NameOf(s._watch.transform) : "(next round)") + (outMode ? " (out)" : ""));
        // Kris 00:25: remember the last choice (watch vs ghost)
        if (PlayerPrefs.GetInt(PREF_GHOST, 0) == 1) s.SetGhost(true, false);
    }

    const string PREF_GHOST = "spec_ghost";

    /// a new round was set up (maybe on a new map): an eliminated ghost moves to the start of it, re-reading floor/ceiling
    public static void OnRoundReset(Vector3 start)
    {
        var s = _inst;
        if (!Active || !Out || !Ghosting || s == null || s._human == null) return;
        GhostFly.Stop(s._human.gameObject);
        GhostFly.StopPhysical(s._human.gameObject);
        s._human.ReviveAsGhostHost(true, start + new Vector3(0f, 1.5f, 0f));
        Physics2D.SyncTransforms();
        GhostFly.Begin(s._human.gameObject);
        CameraFollow.Instance?.SetTarget(s._human.transform);
        CameraFollow.Instance?.Snap();
        Debug.Log($"[Spectate] out-ghost moved to round start {start.x:F1},{start.y:F1}");
    }

    /// Round changes call End() — an eliminated spectator (Out) keeps watching; force=true for menu / rematch / match over.
    public static void End(bool force = false)
    {
        if (!Active) return;
        if (Out && !force) return;
        var s = _inst; if (s != null) s._wasOut = Out;
        Active = false; Out = false; Compact = false;
        if (s == null) return;
        bool wasOut = Out || s._wasOut;
        if (Ghosting && s._human != null)
        {
            GhostFly.Stop(s._human.gameObject);
            GhostFly.StopPhysical(s._human.gameObject);
            if (wasOut) s._human.gameObject.SetActive(false);   // an eliminated ghost doesn't stay in the world as a body
        }
        Ghosting = false; s._wasOut = false;
        if (s._root != null) s._root.SetActive(false);
        var cf = CameraFollow.Instance;
        if (cf != null && s._human != null) { cf.enabled = true; cf.SetTarget(s._human.transform); }
        TouchControlsOverlay.Instance?.SetMoveButtonsVisible(true);
        s._watch = null;
        Debug.Log("[Spectate] end");
    }

    string _subText = "";
    bool _wasOut;

    /// D4 tabs: СМОТРЕТЬ ↔ ПРИЗРАК
    void SetGhost(bool on) => SetGhost(on, true);

    void SetGhost(bool on, bool save)
    {
        if (!Active || _human == null || on == Ghosting) return;
        Ghosting = on;
        if (save) PlayerPrefs.SetInt(PREF_GHOST, on ? 1 : 0);
        if (on)
        {
            // Kris 00:25: eliminated too — the faded-out hero comes back as a ghost next to the racer you were watching
            if (Out)
            {
                bool gone = !_human.gameObject.activeSelf || (_human.TryGetComponent<GhostFx>(out var gfx) && gfx.Active && !gfx.Free);
                Vector3 at = _watch != null ? _watch.transform.position + new Vector3(0f, 1.5f, 0f) : _human.transform.position;
                _human.ReviveAsGhostHost(gone && _watch != null, at);
                if (_human.TryGetComponent<GhostFx>(out var efx) && efx.Active && !efx.Free) efx.End();   // colliders back → GhostFly reads the body size
                Physics2D.SyncTransforms();
            }
            // M1: after a finish the ghost is PHYSICAL (runs, jumps, rides pads/ropes/ziplines) unless FLY is on;
            // an eliminated ghost (its body already left the race) keeps the free flight
            Flying = Out || PlayerPrefs.GetInt(PREF_FLY, 0) == 1;
            if (Flying) GhostFly.Begin(_human.gameObject); else GhostFly.BeginPhysical(_human.gameObject);
            CameraFollow.Instance?.SetTarget(_human.transform);
            TouchControlsOverlay.Instance?.SetMoveButtonsVisible(true);
        }
        else
        {
            GhostFly.Stop(_human.gameObject);
            GhostFly.StopPhysical(_human.gameObject);
            if (Out) _human.gameObject.SetActive(false);
            TouchControlsOverlay.Instance?.SetMoveButtonsVisible(false);
            WatchIndex(0);
        }
        Sfx.Play("beep", 0.25f);
        Layout(); Refresh();
        Debug.Log("[Spectate] mode " + (on ? "ghost" : "watch"));
    }

    /// M1: FLY toggle for the finished ghost (button / F key)
    void ToggleFly()
    {
        if (!Active || !Ghosting || Out || _human == null) return;
        Flying = !Flying;
        PlayerPrefs.SetInt(PREF_FLY, Flying ? 1 : 0);
        if (Flying) GhostFly.Begin(_human.gameObject); else GhostFly.BeginPhysical(_human.gameObject);
        Sfx.Play("beep", 0.25f);
        Refresh();
        Debug.Log("[Spectate] fly " + (Flying ? "on" : "off"));
    }

    void PlayAgain()
    {
        Debug.Log("[Spectate] play again");
        Sfx.Play("beep", 0.25f);
        RaceManager.Instance?.PlayAgain();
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
        // Kris 00:25: СМОТРЕТЬ / ПРИЗРАК also when out — shown once the result shrank into the top strip
        if (_tabs) _tabs.SetActive(!Out || Compact);
        if (_tabs)
        {   // C5: out + compact → the tabs shrink and tuck under the strip (full size they covered the middle of the race you watch)
            bool small = Out && Compact;
            var trt = (RectTransform)_tabs.transform;
            trt.anchoredPosition = new Vector2(0f, small ? -300f : -310f);
            trt.localScale = Vector3.one * (small ? 0.62f : 1f);
        }
        if (_flyGo) _flyGo.SetActive(Ghosting && !Out);
        if (_homeGo)
        {
            _homeGo.SetActive(Out);
            // ghost mode shows the move buttons bottom-left → ДОМОЙ sits above them
            ((RectTransform)_homeGo.transform).anchoredPosition = new Vector2(40f, Out && Ghosting ? 330f : 150f);
        }
        if (_againGo)
        {
            _againGo.SetActive(Out);
            ((RectTransform)_againGo.transform).anchoredPosition = new Vector2(40f, Out && Ghosting ? 430f : 250f);
        }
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
        if (kb != null && Ghosting && !Out && kb.fKey.wasPressedThisFrame) ToggleFly();
        if (kb != null && !Ghosting)
        {
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Cycle(+1);
            else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Cycle(-1);
        }
        // watched racer crossed the line / was removed → jump to the leader still running (camera stays if nobody is)
        if (!Ghosting && (_watch == null || !_watch.gameObject.activeInHierarchy || _watch.hasFinished))
        {
            bool had = _watch != null;
            if (!WatchIndex(0) && had) { _watch = null; SetName(); }
            else if (!had && _watch != null) Debug.Log("[Spectate] now watching " + PlayerNameTag.NameOf(_watch.transform));
        }
        // review-2 R2: out → full result for 2.5 s, then it shrinks into a top strip so the race you watch stays clear
        if (Out && _outT < COMPACT_AT + COMPACT_DUR)
        {
            _outT += Time.unscaledDeltaTime;
            if (_outT >= COMPACT_AT)
            {
                if (!Compact) { Compact = true; if (_sub) _sub.text = CompactSub(_subText); Layout(); }
                ApplyCompact(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_outT - COMPACT_AT) / COMPACT_DUR)));
            }
        }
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
        _hint.text = Ghosting && !Flying && !Out ? (ru ? "ты призрак: бегай, прыгай, батуты и верёвки работают — сквозь гонщиков" : "you're a ghost: run, jump, use pads and ropes — racers pass through you")
                   : Ghosting ? (ru ? "ты призрак: летай где хочешь, никому не мешаешь" : "you're a ghost: fly anywhere, you can't touch anyone")
                              : (L != null ? L.Get("spectate.hint") : "<  >   switch racer");
        if (_sub) _sub.text = Compact ? CompactSub(_subText) : _subText;
        if (_tabWatch) { _tabWatch.text = ru ? "СМОТРЕТЬ" : "WATCH"; _tabWatch.color = Ghosting ? new Color(0.96f, 0.92f, 0.79f, 0.55f) : new Color(1f, 0.84f, 0.30f); }
        if (_tabGhost) { _tabGhost.text = ru ? "ПРИЗРАК" : "GHOST"; _tabGhost.color = Ghosting ? new Color(1f, 0.84f, 0.30f) : new Color(0.96f, 0.92f, 0.79f, 0.55f); }
        if (_home) _home.text = ru ? "ДОМОЙ" : "HOME";
        if (_again) _again.text = ru ? "ЕЩЁ МАТЧ" : "PLAY AGAIN";
        if (_fly) { _fly.text = Flying ? (ru ? "ПОЛЁТ: ВКЛ  (F)" : "FLY: ON  (F)") : (ru ? "ПОЛЁТ: ВЫКЛ  (F)" : "FLY: OFF  (F)");
                    _fly.color = Flying ? new Color(0.62f, 0.9f, 1f) : new Color(0.96f, 0.92f, 0.79f); }
        SetName();
    }

    void ApplyCompact(float k)
    {
        if (_banner != null)
        {
            ((RectTransform)_banner.transform).anchoredPosition = Vector2.Lerp(BANNER_FULL, BANNER_SMALL, k);
            if (_bannerT >= 0.35f || k > 0f) { float sc = Mathf.Lerp(1f, BANNER_SMALL_SCALE, k); _banner.transform.localScale = new Vector3(sc, sc, 1f); }
        }
        if (_sub != null)
        {
            ((RectTransform)_sub.transform).anchoredPosition = Vector2.Lerp(SUB_FULL, SUB_SMALL, k);
            _sub.fontSize = Mathf.RoundToInt(Mathf.Lerp(30f, 26f, k));
        }
    }

    /// one line for the strip: "Round 1 · place #16 · +10 coins · +20 XP" (drops "try again!" and the bonk stats)
    static string CompactSub(string full)
    {
        if (string.IsNullOrEmpty(full)) return "";
        var lines = full.Split('\n');
        string first = lines[0].Replace("  ·  попробуй ещё!", "").Replace("  ·  try again!", "");
        string last = lines.Length > 1 ? lines[lines.Length - 1] : "";
        return last.StartsWith("+") ? first + "  ·  " + last : first;
    }

    void SetName()
    {
        if (_name == null) return;
        var L = LocalizationManager.Instance;
        if (_watch == null)
        {   // task 29: between rounds nobody is running yet
            bool ru = L != null && L.Current == LocalizationManager.Lang.Russian;
            _name.text = ru ? "СЛЕДУЮЩИЙ РАУНД..." : "NEXT ROUND...";
            return;
        }
        string who = PlayerNameTag.NameOf(_watch.transform);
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
        var bol = bgo.AddComponent<Outline>(); bol.effectColor = new Color(0.063f, 0.075f, 0.102f, 1f); bol.effectDistance = new Vector2(5, -5);
        var bsh = bgo.AddComponent<Shadow>(); bsh.effectColor = new Color(0f, 0f, 0f, 0.75f); bsh.effectDistance = new Vector2(0, -9);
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
        var sol = sgo.AddComponent<Outline>(); sol.effectColor = new Color(0.063f, 0.075f, 0.102f, 0.95f); sol.effectDistance = new Vector2(3, -3);
        var srt = (RectTransform)sgo.transform; srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 1f);
        srt.anchoredPosition = new Vector2(0f, -300f); srt.sizeDelta = new Vector2(1200, 120);

        // D4 tabs [СМОТРЕТЬ] [ПРИЗРАК] under the banner (top half: clear of the touch buttons)
        _tabs = new GameObject("SpecTabs", typeof(RectTransform));
        var trt = (RectTransform)_tabs.transform; trt.SetParent(_root.transform, false);
        trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 1f); trt.anchoredPosition = new Vector2(0f, -310f); trt.sizeDelta = new Vector2(10, 10);
        // M1: big and clear right after the finish
        _tabWatch = ChipClone(chip, "SpecTabWatch", new Vector2(-200f, 0f), new Vector2(360, 100), 46, _tabs.transform, 1f);
        _tabGhost = ChipClone(chip, "SpecTabGhost", new Vector2(200f, 0f), new Vector2(360, 100), 46, _tabs.transform, 1f);
        // M1: FLY toggle under the tabs (ghost mode only)
        _fly = ChipClone(chip, "SpecFly", new Vector2(0f, -118f), new Vector2(380, 72), 32, _tabs.transform, 1f);
        _flyGo = _fly.transform.parent.gameObject;
        MakeButton(_flyGo, ToggleFly);
        MakeButton(_tabWatch.transform.parent.gameObject, () => SetGhost(false));
        MakeButton(_tabGhost.transform.parent.gameObject, () => SetGhost(true));

        // D2 ДОМОЙ button — review-2 R2: bottom-left corner on the WATCHING bar's row (was centre screen: hid the racer you
        // watch and the round countdown digit drew over it)
        _home = ChipClone(chip, "SpecHome", Vector2.zero, new Vector2(300, 88), 44, _root.transform, 0f);
        { var hrt0 = (RectTransform)_home.transform.parent; hrt0.anchorMin = hrt0.anchorMax = hrt0.pivot = Vector2.zero; hrt0.anchoredPosition = new Vector2(40f, 150f); }
        _home.color = new Color(0.96f, 0.97f, 0.98f);   // FIX1: the skinned plate is dark → light label (dark-on-dark was invisible)
        _homeGo = _home.transform.parent.gameObject;
        var himg = _homeGo.GetComponent<Image>(); if (himg != null) himg.color = new Color(1f, 0.824f, 0.227f, 1f);
        MakeButton(_homeGo, GoHome);
        // FIX1: out of the match → «ЕЩЁ МАТЧ» right above ДОМОЙ (new match straight away, through the hub)
        _again = ChipClone(chip, "SpecAgain", Vector2.zero, new Vector2(340, 88), 44, _root.transform, 0f);
        { var art = (RectTransform)_again.transform.parent; art.anchorMin = art.anchorMax = art.pivot = Vector2.zero; art.anchoredPosition = new Vector2(40f, 250f); }
        _again.color = new Color(1f, 0.824f, 0.227f);   // primary action: C3e yellow
        _againGo = _again.transform.parent.gameObject;
        var aimg = _againGo.GetComponent<Image>(); if (aimg != null) aimg.color = new Color(0.141f, 0.169f, 0.235f, 0.96f);
        MakeButton(_againGo, PlayAgain);

        var hgo = new GameObject("SpecHint", typeof(RectTransform));
        hgo.transform.SetParent(_root.transform, false);
        _hint = hgo.AddComponent<Text>(); _hint.raycastTarget = false; _hint.font = font;
        _hint.fontSize = 24; _hint.alignment = TextAnchor.MiddleCenter;
        _hint.horizontalOverflow = HorizontalWrapMode.Overflow; _hint.verticalOverflow = VerticalWrapMode.Overflow;
        _hint.color = new Color(0.96f, 0.92f, 0.79f, 0.85f);
        var hol = hgo.AddComponent<Outline>(); hol.effectColor = new Color(0.063f, 0.075f, 0.102f, 0.95f); hol.effectDistance = new Vector2(2, -2);
        var hrt = (RectTransform)hgo.transform; hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 0f);
        hrt.anchoredPosition = new Vector2(0f, 142f); hrt.sizeDelta = new Vector2(800, 36);

        _root.SetActive(false);
        return true;
    }

    Text ChipClone(GameObject src, string name, Vector2 pos, Vector2 size, int fontSize) => ChipClone(src, name, pos, size, fontSize, _root.transform, 0f);

    Text ChipClone(GameObject src, string name, Vector2 pos, Vector2 size, int fontSize, Transform parent, float anchorY)
    {
        var go = Instantiate(src, parent, false); go.name = name + "_HBg"; UIManager.StripMark(go);
        // FIX1: Pos_HBg got a nested Canvas (U75 isolate) → clones had no raycaster and every spectate button
        // (СМОТРЕТЬ / ПРИЗРАК / ДОМОЙ / < >) was dead. Give the clone its own GraphicRaycaster.
        if (go.GetComponent<Canvas>() != null && go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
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
