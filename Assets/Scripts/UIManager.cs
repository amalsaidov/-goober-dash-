using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    [Header("HUD")]
    public GameObject hudRoot;          // all gameplay HUD chips — hidden in the menu
    public Text scoreText;
    public Text livesText;
    public Text timerText;
    public Text playerCountText;
    public Text roundText;
    public Text positionText;

    [Header("Loading")]
    public GameObject loadingPanel;

    [Header("Countdown")]
    public GameObject countdownPanel;
    public Text countdownText;

    [Header("Message")]
    public GameObject messagePanel;
    public Text messageText;

    [Header("Main Menu")]
    public GameObject mainMenuPanel;

    [Header("Settings")]
    public GameObject settingsPanel;

    [Header("Difficulty")]
    public GameObject difficultyPanel;

    [Header("Character Select")]
    public GameObject charSelectPanel;
    public GameObject recordsPanel;

    public void ShowRecords()
    {
        if (recordsPanel == null) return;
        HideMainMenu();
        recordsPanel.transform.SetAsLastSibling();
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelIn(recordsPanel); else recordsPanel.SetActive(true);
    }

    public void HideRecords()
    {
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelOut(recordsPanel); else recordsPanel?.SetActive(false);
        ShowMainMenu();
    }

    [Header("End Screen")]
    public GameObject endPanel;
    public Text endTitleText;
    public Text endSubText;

    [Header("Pause")]
    public GameObject pausePanel;

    [Header("Lobby")]
    public GameObject lobbyPanel;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // ── HUD ────────────────────────────────────────────────────────────────

    public void ShowHUD() { if (hudRoot) hudRoot.SetActive(true);  TouchControlsOverlay.Instance?.SetVisible(true); IsolateDynamic(); }

    // ── U75 HUD canvas split: chips that change every frame (timer pulse, place punch, progress dots, feed slide)
    // get their own nested Canvas, so a change re-batches only that chip and not the whole static HUD.
    // Only non-interactive graphics: a nested canvas without its own GraphicRaycaster would swallow button taps.
    bool _isolated;
    public static void Isolate(GameObject go)
    {
        if (go == null || go.GetComponent<Canvas>() != null) return;
        go.AddComponent<Canvas>();   // nested: inherits sorting + render mode from the HUD canvas
    }
    void IsolateDynamic()
    {
        if (_isolated || !hudRoot) return;
        _isolated = true;
        if (TimerChip()) Isolate(TimerChip().gameObject);
        if (positionText) Isolate(positionText.transform.parent.gameObject);
        var bar = hudRoot.GetComponentInChildren<RaceProgressBar>(true);
        if (bar != null) Isolate(bar.gameObject);
    }
    Transform _timerChip;
    Transform TimerChip()
    {
        if (_timerChip == null && timerText)   // cached: Object.name allocates a new string on every call
            _timerChip = timerText.transform.parent != null && timerText.transform.parent.name.EndsWith("_HBg") ? timerText.transform.parent : timerText.transform;
        return _timerChip;
    }
    public void HideHUD() { if (hudRoot) hudRoot.SetActive(false); TouchControlsOverlay.Instance?.SetVisible(false); }

    public void ShowLoading() { if (loadingPanel) loadingPanel.SetActive(true); }
    public void HideLoading() { if (loadingPanel) loadingPanel.SetActive(false); }

    public void UpdateScore(int score)
    {
        if (scoreText) scoreText.text = "Score: " + score;
    }

    public void UpdateLives(int lives) { }

    int _lastTimerSec = -1, _lastPos = -1, _lastPosTotal = -1;
    bool _timerScaled = true;
    CanvasGroup _timerCg;
    public void UpdateTimer(float time)
    {
        if (!timerText) return;
        // S1: round timer can be hidden (the chip goes with it)
        var chip = TimerChip();
        if (!Opts.On("g_timer")) { if (chip.gameObject.activeSelf) chip.gameObject.SetActive(false); return; }
        bool tr = RaceManager.Training;   // D3b: training counts the run time up (no limit, never red)
        if (tr) time = RaceManager.Instance != null && RaceManager.Instance.IsRacing ? Mathf.Max(0f, 999f - time) : 0f;
        int t = Mathf.Max(0, tr ? Mathf.FloorToInt(time) : Mathf.CeilToInt(time));
        if (t != _lastTimerSec)                       // called every frame: no string garbage unless the second changed
        { _lastTimerSec = t; timerText.text = (t / 60) + ":" + (t % 60).ToString("00"); }
        // Task 48 (GAPS G8a): the long par×k clock (3:40, 6:15) lied — the real clock is "first finisher → 25 s". Before the
        // first finish the clock stays hidden unless 30 s or less are left; after it the 25 s run red.
        var rm = RaceManager.Instance;
        bool cut = rm != null && rm.FirstFinishCut;
        bool hide = !tr && rm != null && !cut && t > 30 && !RaceManager.SurvivalOn;
        if (_timerCg == null) _timerCg = chip.GetComponent<CanvasGroup>() ?? chip.gameObject.AddComponent<CanvasGroup>();
        float wantA = hide ? 0f : 1f;
        if (_timerCg.alpha != wantA) _timerCg.alpha = wantA;
        // last 10 s (or after the first finisher): red; pulse only in the last 10 s
        bool red = !tr && (t <= 10 || cut);
        bool hurry = t <= 10 && !tr;
        timerText.color = red ? new Color(1f, 0.35f, 0.35f) : new Color(0.96f, 0.92f, 0.79f);   // setter no-ops when equal
        if (!hurry && !_timerScaled) return;      // U75: nothing changes → no canvas touch at all
        float k = hurry ? 1f + 0.08f * Mathf.Abs(Mathf.Sin(Time.time * 6f)) : 1f;
        _timerScaled = hurry;
        timerText.transform.localScale = new Vector3(k, k, 1f);
    }

    public void UpdatePlayerCount(int count)
    {
        if (playerCountText)
            playerCountText.text = string.Format(
                LocalizationManager.Instance?.Get("hud.players.fmt") ?? "Players: {0}", count);
    }

    public void ShowRoundText(string text)
    {
        if (!roundText) return;
        roundText.text = text;
        // D055 follow-up: «Испытание 1 · забег» ran out of the 220-u chip in Russian — the chip grows up to 300 u, then the font steps down
        if (roundText.transform.parent is RectTransform prt && prt.name.EndsWith("_HBg"))
        {
            if (_roundFont0 == 0) _roundFont0 = roundText.fontSize;
            roundText.fontSize = _roundFont0;
            float need = roundText.preferredWidth + 52f;
            prt.sizeDelta = new Vector2(Mathf.Clamp(need, 220f, 300f), prt.sizeDelta.y);
            if (need > 300f) roundText.fontSize = Mathf.Max(18, Mathf.FloorToInt(_roundFont0 * 248f / (need - 52f)));
        }
    }
    int _roundFont0;

    // ── Countdown ──────────────────────────────────────────────────────────

    // Kris #3: the digit was small and static. Bigger type + a punch-in on every step (1.6x → 1x, ease-out back).
    Coroutine _cdPunch; int _cdBaseSize;
    public void ShowCountdown(string text)
    {
        if (countdownPanel) countdownPanel.SetActive(true);
        if (countdownText)
        {
            if (_cdBaseSize == 0)
            {
                _cdBaseSize = Mathf.Clamp(countdownText.fontSize, 60, 190);   // M22: compact (scene sets 84)
                var rt = countdownText.rectTransform; rt.sizeDelta = new Vector2(1600f, 260f);
                countdownText.horizontalOverflow = HorizontalWrapMode.Overflow;
                countdownText.verticalOverflow   = VerticalWrapMode.Overflow;
            }
            bool go = text == "GO!";
            bool word = !go && text.Length > 2;                  // GET READY / ПРИГОТОВЬСЯ
            countdownText.text     = text;
            countdownText.fontSize = go ? Mathf.RoundToInt(_cdBaseSize * 1.75f) : word ? Mathf.RoundToInt(_cdBaseSize * 0.62f) : Mathf.RoundToInt(_cdBaseSize * 1.4f);
            countdownText.color    = go ? new Color(1f, 0.84f, 0.30f) : new Color(0.96f, 0.92f, 0.79f);
            PlaceCountdown();
            if (_cdPunch != null) StopCoroutine(_cdPunch);
            _cdPunch = StartCoroutine(Punch(countdownText.transform, word ? 1.15f : 1.35f, 0.22f));
        }
    }

    /// TASKS40 #111: the 3-2-1 sat on top of the start tower's decks (M, A). While a tower stands, the countdown moves into
    /// the wider empty side beside it (vertically at the tower's middle) and shrinks to fit that gap; otherwise high centre.
    StartTower _cdTower; bool _cdLeft;
    void PlaceCountdown()
    {
        var rt = countdownText.rectTransform;
        var cam = Camera.main; var cv = countdownText.canvas;
        var parent = rt.parent as RectTransform;
        if (!RaceManager.InHub && StartTower.Inst != null && StartTower.Frame.width > 0.1f && cam != null && cv != null && parent != null)
        {
            Rect f = StartTower.Frame;
            Vector2 a = cam.WorldToScreenPoint(new Vector3(f.xMin, f.yMin, 0f)), b = cam.WorldToScreenPoint(new Vector3(f.xMax, f.yMax, 0f));
            float left = Mathf.Max(0f, a.x), right = Mathf.Max(0f, Screen.width - b.x);
            float side = Mathf.Max(left, right);
            if (side > Screen.width * 0.16f)
            {
                // one side for the whole countdown of this tower (the camera still settles between the steps)
                if (_cdTower != StartTower.Inst) { _cdTower = StartTower.Inst; _cdLeft = left >= right; }
                if ((_cdLeft ? left : right) < Screen.width * 0.16f) _cdLeft = !_cdLeft;
                side = _cdLeft ? left : right;
                float sx = _cdLeft ? left * 0.5f : b.x + right * 0.5f;
                float sy = Mathf.Clamp((a.y + b.y) * 0.5f, Screen.height * 0.3f, Screen.height * 0.75f);
                var ucam = cv.renderMode == RenderMode.ScreenSpaceOverlay ? null : cv.worldCamera;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, new Vector2(sx, sy), ucam, out var lp))
                {
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = lp;
                    float avail = side * 0.86f / Mathf.Max(0.01f, cv.scaleFactor);
                    float pw = countdownText.preferredWidth;
                    if (pw > avail && pw > 1f) countdownText.fontSize = Mathf.Max(30, Mathf.FloorToInt(countdownText.fontSize * avail / pw));
                    return;
                }
            }
        }
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.76f); rt.anchoredPosition = Vector2.zero;
    }

    static IEnumerator Punch(Transform t, float from, float dur)
    {
        float s = 0f;
        while (s < dur)
        {
            float k = s / dur;
            // ease-out back: overshoots a little below 1x, settles at 1x
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float e = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
            float sc = Mathf.LerpUnclamped(from, 1f, e);
            t.localScale = new Vector3(sc, sc, 1f);
            s += Time.captureFramerate > 0 ? Time.deltaTime : Time.unscaledDeltaTime;   // real time; capture videos step with the game
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    public void HideCountdown()
    {
        if (_cdPunch != null) { StopCoroutine(_cdPunch); _cdPunch = null; }
        if (countdownText) countdownText.transform.localScale = Vector3.one;
        if (countdownPanel) countdownPanel.SetActive(false);
    }

    // ── Message ────────────────────────────────────────────────────────────

    Coroutine _msgCo; float _msgLockUntil;
    public void ShowMessage(string msg, Color color) => ShowMessage(msg, color, false);
    /// important = finish / last-seconds / out: held 3 s and not overwritten by minor pops (BOOST, SHIELD …)
    public void ShowMessage(string msg, Color color, bool important)
    {
        if (!important && Time.unscaledTime < _msgLockUntil) return;
        // design audit D057: nothing from the race prints over the PAUSED card
        if (PauseManager.Instance != null && PauseManager.Instance.IsPaused && pausePanel != null && pausePanel.activeInHierarchy) return;
        if (important) _msgLockUntil = Time.unscaledTime + 3f;
        if (messagePanel)
        {
            if (!_toastStyled)
            {   // design audit D056: one toast look in the race (dark plate + yellow left stripe, like the lobby toast)
                _toastStyled = true;
                foreach (var n in new[] { "MsgLine", "MsgBar" }) { var c = messagePanel.transform.Find(n); if (c != null) c.gameObject.SetActive(false); }
                ToastStyle.Apply(messagePanel.GetComponent<Image>(), messageText);
                if (messageText != null) messageText.fontSize = 42;
            }
            messagePanel.SetActive(true);
            messagePanel.transform.SetAsLastSibling();   // draw on top of menu panels
            // P3: while the eliminated human spectates, the centre is the big ДОМОЙ button → show toasts below it
            // review-2 R2: ДОМОЙ now sits bottom-left and the result shrinks into a top strip → toasts go right under that strip
            // cycle 46: in the solo ring the camera sits close and the hero's head is just under the centre — the hero-swap
            // name / pickup toasts covered him. Ring toasts go up under the HUD strip and stay 1.6 s.
            float my = SpectateHud.Out ? (SpectateHud.Compact ? 200f : -185f) : InRing ? 390f : 0f;
            if (messagePanel.transform is RectTransform mrt) mrt.anchoredPosition = new Vector2(0f, my);
        }
        if (messageText)
        {
            messageText.text  = msg;
            messageText.color = color;
            FitMessage();
        }
        if (_msgCo != null) StopCoroutine(_msgCo);      // an older timer used to hide the NEW message early
        _msgCo = StartCoroutine(AutoHideMessage(!important && InRing ? 1.6f : 3f));
    }
    static bool InRing => RaceManager.Training && TrainingDummy.All.Count > 0;
    bool _toastStyled;

    /// review2 #111: the banner card was a fixed 700 px while its top accent stripe was anchored from the centre to the right
    /// edge + 700 px (a blue line running far past the card) and long lines wrapped over the card's edges. Now the card hugs
    /// the text on one line (400..1150 px wide, 24 px padding) and the stripe spans exactly the card.
    void FitMessage()
    {
        if (messagePanel == null || messageText == null || !(messagePanel.transform is RectTransform prt)) return;
        var line = messagePanel.transform.Find("MsgLine") as RectTransform;
        if (line != null) { line.anchorMin = new Vector2(0f, 1f); line.anchorMax = new Vector2(1f, 1f); line.pivot = new Vector2(0.5f, 1f); line.sizeDelta = new Vector2(0f, 3f); line.anchoredPosition = Vector2.zero; }
        var trt = messageText.rectTransform;
        messageText.horizontalOverflow = HorizontalWrapMode.Overflow;
        float w = Mathf.Clamp(messageText.preferredWidth + 64f, 400f, 1150f);
        bool wrap = messageText.preferredWidth + 64f > 1150f;
        messageText.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        prt.sizeDelta = new Vector2(w, wrap ? 150f : 100f);
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f); trt.anchoredPosition = Vector2.zero;
        trt.sizeDelta = new Vector2(w - 40f, wrap ? 140f : 90f);
    }

    IEnumerator AutoHideMessage(float delay)
    {
        yield return new WaitForSeconds(delay);
        _msgCo = null;
        HideMessage();
    }

    public void HideMessage()
    {
        if (messagePanel) messagePanel.SetActive(false);
    }

    // ── Main Menu ──────────────────────────────────────────────────────────

    public void ShowMainMenu()
    {
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelIn(mainMenuPanel);
        else mainMenuPanel?.SetActive(true);
    }

    public void HideMainMenu()
    {
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelOut(mainMenuPanel);
        else mainMenuPanel?.SetActive(false);
    }

    // ── Character Select ─────────────────────────────────────────────────────

    public void ShowCharSelect()
    {
        HideMainMenu();   // don't let the menu bleed through the overlay
        if (charSelectPanel) charSelectPanel.transform.SetAsLastSibling();
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelIn(charSelectPanel);
        else charSelectPanel?.SetActive(true);
    }

    public void HideCharSelect()
    {
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelOut(charSelectPanel);
        else charSelectPanel?.SetActive(false);
        ShowMainMenu();
    }

    // ── Settings ───────────────────────────────────────────────────────────

    public void ShowSettings()
    {
        mainMenuPanel?.SetActive(false);   // don't let the menu ghost through the settings scrim
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelIn(settingsPanel);
        else settingsPanel?.SetActive(true);
    }

    public void HideSettings()
    {
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelOut(settingsPanel);
        else settingsPanel?.SetActive(false);
        if (hudRoot == null || !hudRoot.activeInHierarchy) mainMenuPanel?.SetActive(true);
    }

    // ── Difficulty ─────────────────────────────────────────────────────────

    public void ShowDifficultyPanel()
    {
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelIn(difficultyPanel);
        else difficultyPanel?.SetActive(true);
    }

    public void HideDifficultyPanel()
    {
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelOut(difficultyPanel);
        else difficultyPanel?.SetActive(false);
    }

    // ── End Screen ─────────────────────────────────────────────────────────

    public void ShowEndScreen(string title, string sub, Color color)
    {
        HideHUD();   // touch buttons + race chips used to draw over the results card
        // the 3 s "YOU'RE OUT!" banner used to overlap the results subtitle
        if (_msgCo != null) { StopCoroutine(_msgCo); _msgCo = null; }
        _msgLockUntil = 0f; HideMessage();
        if (ResultsPanel.TryShow(title, sub, color)) { endPanel?.SetActive(false); return; }   // U31: real match → results screen
        if (endTitleText) { endTitleText.text = title; endTitleText.color = color; }
        if (endSubText)   endSubText.text = sub;
        LayoutEndCard(sub);
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelIn(endPanel);
        else endPanel?.SetActive(true);
    }

    // review-2 R7: 3-4 result lines overflowed the 60 px sub box both ways and covered the title → top-anchored sub under
    // the divider, title nudged up, font shrinks to fit the space above the buttons
    Vector2 _endTitlePos = new Vector2(float.NaN, 0f);
    void LayoutEndCard(string sub)
    {
        if (!endSubText || !endTitleText) return;
        var trt = endTitleText.rectTransform; var srt = endSubText.rectTransform;
        if (float.IsNaN(_endTitlePos.x)) _endTitlePos = trt.anchoredPosition;
        int lines = string.IsNullOrEmpty(sub) ? 1 : sub.Split('\n').Length;
        trt.anchoredPosition = _endTitlePos + new Vector2(0f, lines > 2 ? 30f : 0f);
        float top = lines > 2 ? 70f : 50f, bottom = -88f;
        srt.pivot = new Vector2(0.5f, 1f);
        srt.anchoredPosition = new Vector2(srt.anchoredPosition.x, top);
        srt.sizeDelta = new Vector2(Mathf.Max(srt.sizeDelta.x, 1000f), top - bottom);
        endSubText.alignment = TextAnchor.UpperCenter;
        endSubText.verticalOverflow = VerticalWrapMode.Overflow;
        endSubText.fontSize = Mathf.Clamp(Mathf.FloorToInt((top - bottom) / (lines * 1.18f)), 24, 38);
    }

    public void HideEndScreen()
    {
        ResultsPanel.Hide();
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelOut(endPanel);
        else endPanel?.SetActive(false);
    }

    // ── Pause Menu ─────────────────────────────────────────────────────────

    public void ShowPauseMenu()
    {
        TouchControlsOverlay.Instance?.SetVisible(false);   // nothing over the PAUSED card (and no held buttons)
        if (_msgCo != null) { StopCoroutine(_msgCo); _msgCo = null; }
        HideMessage();                                      // design audit D057: the HIT hint lay over the pause card
        if (MenuAnimator.Instance) MenuAnimator.Instance.PauseIn(pausePanel);
        else pausePanel?.SetActive(true);
    }

    public void HidePauseMenu(System.Action onDone = null)
    {
        if (hudRoot != null && hudRoot.activeInHierarchy) TouchControlsOverlay.Instance?.SetVisible(true);
        if (MenuAnimator.Instance) MenuAnimator.Instance.PauseOut(pausePanel, onDone);
        else { pausePanel?.SetActive(false); onDone?.Invoke(); }
    }

    // ── Lobby ──────────────────────────────────────────────────────────────

    public void ShowLobbyPanel()
    {
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelIn(lobbyPanel);
        else lobbyPanel?.SetActive(true);
    }

    public void HideLobbyPanel()
    {
        if (MenuAnimator.Instance) MenuAnimator.Instance.PanelOut(lobbyPanel);
        else lobbyPanel?.SetActive(false);
    }

    // ── Position ───────────────────────────────────────────────────────────

    /// English ordinal suffix for any n: 1st 2nd 3rd 4th … 11th 12th 13th … 21st 22nd …
    public static string Ordinal(int n)
    {
        int h = n % 100;
        if (h >= 11 && h <= 13) return "th";
        switch (n % 10) { case 1: return "st"; case 2: return "nd"; case 3: return "rd"; default: return "th"; }
    }
    int _pendPos = -1; float _pendT;
    public void ResetPosition() { _lastPos = -1; _lastPosTotal = -1; _lastKeep = -1; _pendPos = -1; ShowToCut(0); }
    /// Before GO: no place yet → "– / N" in cream (was: last round's "1st" / "4th/16" stayed up through the countdown).
    public void ResetPosition(int total)
    {
        ResetPosition();
        if (!positionText) return;
        positionText.transform.localScale = Vector3.one;
        if (SpectateHud.Out) { ShowOutChip(); return; }
        // review-2 R2: no "– / 16" before GO — the chip stays hidden (scale 0; clones of it reset their own scale) until the first place
        positionText.text = "";
        positionText.transform.parent.localScale = Vector3.zero;
        SetMark(positionText.transform.parent, 0);
    }
    /// task 30: called the moment the human is out (lava / cut) — the chip switches to OUT right away
    public void ShowOut()
    {
        if (!positionText) return;
        _lastPos = -2; _pendPos = -1; ShowToCut(0);
        ShowOutChip();
    }
    /// review-2 R2: the eliminated spectator sees a grey OUT / ВЫБЫЛ chip instead of "– / 8"
    void ShowOutChip()
    {
        SetMark(positionText.transform.parent, 0);
        bool ru = LocalizationManager.Instance?.Current == LocalizationManager.Lang.Russian;
        positionText.transform.parent.localScale = Vector3.one;
        positionText.supportRichText = true;
        positionText.text = ru ? "ВЫБЫЛ" : "OUT";
        positionText.color = new Color(0.62f, 0.60f, 0.66f);
    }

    // ── Qualified chip (Kris C2: "N из M прошли") — under the place chip, same slanted plate ──────────
    Text _qualText; string _qualLast; Coroutine _qualPulse;
    Text QualChip()
    {
        if (_qualText != null) return _qualText;
        if (!positionText) return null;
        var src = positionText.transform.parent;               // Pos_HBg (already skinned by PanelSkin)
        var go = Instantiate(src.gameObject, src.parent, false); go.name = "Qual_HBg"; StripMark(go);
        var rt = (RectTransform)go.transform; var srt = (RectTransform)src;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
        rt.anchoredPosition = new Vector2(srt.anchoredPosition.x, srt.anchoredPosition.y - srt.sizeDelta.y - 6f);
        rt.sizeDelta = new Vector2(330, 58);
        _qualText = go.GetComponentInChildren<Text>(true); _qualText.gameObject.name = "Qual";
        _qualText.fontSize = 26; _qualText.text = ""; go.transform.localScale = Vector3.one;
        return _qualText;
    }
    /// done finishers of keep places; final = last round (first one over the line wins).
    int _qDone, _qKeep = -1; bool _qFinal;
    void OnEnable()  { LocalizationManager.OnLanguageChanged += RefreshQualified; }
    void OnDisable() { LocalizationManager.OnLanguageChanged -= RefreshQualified; }
    void RefreshQualified()
    {
        if (_qKeep >= 0) { _qualLast = null; ShowQualified(_qDone, _qKeep, _qFinal); }   // review-8 nit 2
        _cutN = -1;
        if (_lastPos > 0) _lastPos = -1;   // U29: the place chip re-renders too ("3rd / 16" ↔ "3 / 16")
    }
    /// CV2 crown round: the qualify chip shows the rule instead of «0 / 16 QUALIFIED»
    public void SetQualText(string s)
    {
        var t = QualChip(); if (t == null || t.text == s) return;
        _qualLast = s; t.text = s; t.color = AccessFx.Ui(new Color(1f, 0.85f, 0.3f)); SetMark(t.transform.parent, 0);
    }
    public void ShowQualified(int done, int keep, bool final)
    {
        var t = QualChip(); if (t == null) return;
        _qDone = done; _qKeep = keep; _qFinal = final;
        var L = LocalizationManager.Instance;
        bool ruQ = L != null && L.Current == LocalizationManager.Lang.Russian;
        string s = final && RaceManager.CrownFinal ? (ruQ ? "ФИНАЛ \u00b7 больше всех с короной" : "FINAL \u00b7 most crown time")
                 : final && RaceManager.SurvivalOn ? (ruQ ? "ФИНАЛ \u00b7 выживает последний" : "FINAL \u00b7 last one standing")
                 : final && RaceManager.ChainFinal ? (ruQ ? "ФИНАЛ \u00b7 первый дуэт" : "FINAL \u00b7 first duo wins")
                 : final ? (L != null ? L.Get("hud.final.rule") : "FINAL \u00b7 first wins")
                 : RaceManager.Training ? (ruQ ? "ТРЕНИРОВКА \u00b7 без таймера" : "TRAINING \u00b7 no timer")
                 : RaceManager.OneRound ? string.Format(ruQ ? "ФИНИШ {0} / {1}" : "FINISHED {0} / {1}", Mathf.Min(done, keep), keep)
                         : string.Format(L != null ? L.Get("hud.qualified.fmt") : "{0} / {1} QUALIFIED", Mathf.Min(done, keep), keep);
        bool full = !final && done >= keep;
        t.color = AccessFx.Ui(full ? new Color(0.45f, 0.95f, 0.5f) : final ? new Color(1f, 0.85f, 0.25f) : new Color(0.96f, 0.92f, 0.79f));
        SetMark(t.transform.parent, full ? 1 : 0);   // U61: all places taken = ✓, not only green
        if (s == _qualLast) return;
        bool pulse = _qualLast != null && done > 0;
        _qualLast = s; t.text = s;
        if (pulse && isActiveAndEnabled) { if (_qualPulse != null) StopCoroutine(_qualPulse); _qualPulse = StartCoroutine(PulseQual(t.transform.parent)); }
    }
    IEnumerator PulseQual(Transform t)
    {
        float d = 0f;
        while (d < 0.2f) { d += Time.unscaledDeltaTime; float k = Mathf.Lerp(1.15f, 1f, d / 0.2f); t.localScale = new Vector3(k, k, 1f); yield return null; }
        t.localScale = Vector3.one; _qualPulse = null;
    }
    // ── B4 lobby: "X joined" feed (top-left, under the pause button) + big "PLAYERS N / 16" chip ─────────
    /// Race-only chips (timer, place, qualified) are hidden while racers gather in the lobby.
    public void SetRaceChips(bool on)
    {
        if (timerText) timerText.transform.parent.gameObject.SetActive(on && Opts.On("g_timer"));
        if (positionText) positionText.transform.parent.gameObject.SetActive(on);
        var q = QualChip(); if (q != null) q.transform.parent.gameObject.SetActive(on);
        if (!on) ShowToCut(0);
    }

    Text _lobbyText; Coroutine _lobbyPulse;
    Text LobbyChip()
    {
        if (_lobbyText != null) return _lobbyText;
        if (!positionText) return null;
        var src = positionText.transform.parent;
        var go = Instantiate(src.gameObject, src.parent, false); go.name = "Lobby_HBg"; StripMark(go);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -168f); rt.sizeDelta = new Vector2(560, 76);   // under the coin chip
        go.transform.localScale = Vector3.one; go.SetActive(true);
        _lobbyText = go.GetComponentInChildren<Text>(true); _lobbyText.gameObject.name = "LobbyCount";
        _lobbyText.fontSize = 38; _lobbyText.text = ""; _lobbyText.supportRichText = true;
        _lobbyText.color = new Color(0.96f, 0.92f, 0.79f);
        _lobbyText.transform.localScale = Vector3.one;
        return _lobbyText;
    }
    public void ShowLobbyCount(int n, int total, bool pulse)
    {
        var t = LobbyChip(); if (t == null) return;
        t.transform.parent.gameObject.SetActive(true);
        var L = LocalizationManager.Instance;
        string fk = RaceManager.InHub && n < total ? "lobby.search.fmt" : "lobby.count.fmt";   // U22 «SEARCHING 27/32»
        t.text = string.Format(L != null ? L.Get(fk) : "PLAYERS  {0} / {1}", n, total);
        t.color = n >= total ? new Color(0.45f, 0.95f, 0.5f) : new Color(0.96f, 0.92f, 0.79f);
        if (pulse && isActiveAndEnabled) { if (_lobbyPulse != null) StopCoroutine(_lobbyPulse); _lobbyPulse = StartCoroutine(PulseLobby(t.transform.parent)); }
    }
    IEnumerator PulseLobby(Transform t)
    {
        float d = 0f;
        while (d < 0.22f) { d += Time.captureFramerate > 0 ? Time.deltaTime : Time.unscaledDeltaTime; float k = Mathf.Lerp(1.12f, 1f, d / 0.22f); t.localScale = new Vector3(k, k, 1f); yield return null; }
        t.localScale = Vector3.one; _lobbyPulse = null;
    }

    readonly System.Collections.Generic.List<Text> _feed = new System.Collections.Generic.List<Text>();
    const int FEED_MAX = 3; const float FEED_LINE = 38f;
    public void LobbyJoined(string who)
    {
        if (!hudRoot) return;
        var L = LocalizationManager.Instance;
        string s = string.Format(L != null ? L.Get("lobby.joined.fmt") : "{0} joined", who);
        while (_feed.Count >= FEED_MAX) { var old = _feed[0]; _feed.RemoveAt(0); if (old) Destroy(old.gameObject); }
        var go = new GameObject("LobbyFeed", typeof(RectTransform));
        go.transform.SetParent(hudRoot.transform, false);
        var tx = go.AddComponent<Text>(); tx.raycastTarget = false;
        tx.font = timerText ? timerText.font : null; tx.fontSize = 26; tx.alignment = TextAnchor.MiddleLeft;
        tx.horizontalOverflow = HorizontalWrapMode.Overflow; tx.verticalOverflow = VerticalWrapMode.Overflow;
        tx.supportRichText = true;
        tx.text = "<color=#FF8FB8>+</color> " + s; tx.color = new Color(0.96f, 0.92f, 0.79f);
        var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0.063f, 0.075f, 0.102f, 0.95f); ol.effectDistance = new Vector2(2, -2);
        var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(520, FEED_LINE);
        _feed.Add(tx); LayoutFeed();
        StartCoroutine(FadeFeed(tx));
    }
    void LayoutFeed()
    {
        for (int i = 0; i < _feed.Count; i++)
            if (_feed[i]) ((RectTransform)_feed[i].transform).anchoredPosition = new Vector2(28f, -160f - FEED_LINE * i);
    }
    IEnumerator FadeFeed(Text tx)
    {
        float d = 0f;
        while (tx != null && d < 2.4f)
        {
            d += Time.captureFramerate > 0 ? Time.deltaTime : Time.unscaledDeltaTime;
            var c = tx.color; c.a = d < 2f ? 1f : 1f - (d - 2f) / 0.4f; tx.color = c;
            yield return null;
        }
        if (tx != null) { _feed.Remove(tx); Destroy(tx.gameObject); LayoutFeed(); }
    }
    public void HideLobby()
    {
        if (_lobbyText != null) _lobbyText.transform.parent.gameObject.SetActive(false);
        foreach (var t in _feed) if (t) Destroy(t.gameObject);
        _feed.Clear();
    }

    public void UpdatePosition(int pos, int total) => UpdatePosition(pos, total, total);
    /// keep = how many advance this round: outside the cut the chip is red, inside green-ish/gold.
    public void UpdatePosition(int pos, int total, int keep) => UpdatePosition(pos, total, keep, false);
    /// stalled (review2 #105): no forward progress for 5 s → inside the cut the place turns amber and the ✓ hides (never a green «you're fine» to a player who is stuck)
    public void UpdatePosition(int pos, int total, int keep, bool stalled)
    {
        if (!positionText) return;
        if (SpectateHud.Out) { if (_lastPos != -2) { _lastPos = -2; ShowOutChip(); } return; }
        positionText.transform.parent.localScale = Vector3.one;
        if (_lastPos == -2) _lastPos = -1;
        // debounce: two racers side by side made the number flicker every frame
        if (pos != _lastPos && _lastPos > 0)
        {
            if (pos != _pendPos) { _pendPos = pos; _pendT = Time.unscaledTime; return; }
            if (Time.unscaledTime - _pendT < 0.25f) return;
        }
        if (pos == _lastPos && total == _lastPosTotal && keep == _lastKeep && stalled == _lastStall) return;
        _lastStall = stalled;
        bool up = _lastPos > 0 && pos < _lastPos;
        _lastPos = pos; _lastPosTotal = total; _lastKeep = keep; _pendPos = -1;
        bool isRussian = LocalizationManager.Instance?.Current == LocalizationManager.Lang.Russian;
        // suffix a size smaller so "16th / 16" still fits the place chip
        string suf = isRussian ? "" : "<size=" + Mathf.RoundToInt(positionText.fontSize * 0.62f) + ">" + Ordinal(pos) + "</size>";
        positionText.supportRichText = true;
        positionText.text = pos + suf + " / " + total;
        FitPosChip();
        bool outOfCut = keep < total && pos > keep;
        bool amber = stalled && !outOfCut && keep < total && !_qFinal;
        positionText.color = AccessFx.Ui(outOfCut ? new Color(1f, 0.32f, 0.32f) : amber ? new Color(1f, 0.72f, 0.25f) :
                             pos == 1 ? new Color(1f, 0.85f, 0.1f) :
                             pos == 2 ? new Color(0.8f, 0.8f, 0.8f) :
                             pos == 3 ? new Color(0.95f, 0.6f, 0.3f) : new Color(0.55f, 0.95f, 0.6f));
        if (up) StartCoroutine(PunchPos());
        ShowToCut(outOfCut && !_qFinal ? pos - keep : 0);
        // U61: red place = ✕ badge, inside the cut = ✓ badge (never colour alone; no badge in the final / single race)
        SetMark(positionText.transform.parent, keep < total && !_qFinal ? (outOfCut ? -1 : amber ? 0 : 1) : 0);
    }
    int _lastKeep = -1; bool _lastStall;
    /// design audit D054: the place badge ran into the right screen edge ("28th / 32" is wider than the 190-u chip, the frame
    /// was cut off). It now sits 40 u further in and grows with its text (the safe-area fit of the HUD root keeps notches out).
    void FitPosChip()
    {
        if (!(positionText.transform.parent is RectTransform prt) || prt.anchorMin.x < 0.99f) return;
        prt.anchoredPosition = new Vector2(-58f, prt.anchoredPosition.y);
        prt.sizeDelta = new Vector2(Mathf.Max(190f, positionText.preferredWidth + 56f), prt.sizeDelta.y);
    }

    // ── U26 «ещё 3 места до прохода»: under the qualified chip while you are outside the cut (icon + text, not colour only) ──
    Text _cutText; GameObject _cutRoot; int _cutN = -1;
    void ShowToCut(int n)
    {
        if (n <= 0 || SpectateHud.Out) { if (_cutRoot != null && _cutRoot.activeSelf) _cutRoot.SetActive(false); _cutN = 0; return; }
        if (_cutRoot == null)
        {
            var q = QualChip(); if (q == null) return;
            var qrt = (RectTransform)q.transform.parent;
            _cutRoot = new GameObject("ToCut", typeof(RectTransform));
            _cutRoot.transform.SetParent(qrt.parent, false);
            var rt = (RectTransform)_cutRoot.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(qrt.anchoredPosition.x - 14f, qrt.anchoredPosition.y - qrt.sizeDelta.y - 4f);
            rt.sizeDelta = new Vector2(460, 42);
            var tgo = new GameObject("Txt", typeof(RectTransform)); tgo.transform.SetParent(rt, false);
            var trt = (RectTransform)tgo.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            _cutText = tgo.AddComponent<Text>(); _cutText.font = positionText.font; _cutText.fontSize = 30;
            _cutText.alignment = TextAnchor.MiddleRight; _cutText.raycastTarget = false;
            _cutText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ol = tgo.AddComponent<Outline>(); ol.effectColor = new Color(0.07f, 0.04f, 0.14f, 0.95f); ol.effectDistance = new Vector2(2, -2);
            var igo = new GameObject("Up", typeof(RectTransform), typeof(RawImage)); igo.transform.SetParent(rt, false);
            var ri = igo.GetComponent<RawImage>(); ri.texture = Resources.Load<Texture2D>("UI/ic_jump"); ri.raycastTarget = false;
            ri.color = new Color(1f, 0.42f, 0.42f);
            var irt = (RectTransform)igo.transform; irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(1, 0.5f); irt.sizeDelta = new Vector2(40, 40);
            igo.AddComponent<Outline>().effectColor = new Color(0.07f, 0.04f, 0.14f, 0.95f);
        }
        if (!_cutRoot.activeSelf) _cutRoot.SetActive(true);
        if (n == _cutN) return;
        _cutN = n;
        bool ru = LocalizationManager.Instance?.Current == LocalizationManager.Lang.Russian;
        string w = ru ? (n % 10 == 1 && n % 100 != 11 ? "место" : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? "места" : "мест") : (n == 1 ? "place" : "places");
        _cutText.text = ru ? $"ещё {n} {w} до прохода" : $"{n} more {w} to qualify";
        _cutText.color = AccessFx.Ui(new Color(1f, 0.55f, 0.55f));
        // icon sits just left of the right-aligned text
        var irt2 = (RectTransform)_cutRoot.transform.Find("Up");
        irt2.anchoredPosition = new Vector2(-_cutText.preferredWidth - 2f, 0f);
    }
    // ── U61 ✓ / ✕ badge on a HUD chip: dark disc just outside the chip's left edge, shape-drawn mark ──
    const string MARK = "U61Mark";
    public static void StripMark(GameObject clone) { var m = clone.transform.Find(MARK); if (m) { m.name = "deadMark"; Destroy(m.gameObject); } }
    /// state: 1 = ✓, -1 = ✕, 0 = hidden
    static void SetMark(Transform chip, int state)
    {
        if (chip == null) return;
        var m = chip.Find(MARK);
        if (state == 0) { if (m && m.gameObject.activeSelf) m.gameObject.SetActive(false); return; }
        if (m == null)
        {
            var go = new GameObject(MARK, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(chip, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-6f, 0f); rt.sizeDelta = new Vector2(56f, 56f);
            var ri = go.GetComponent<RawImage>(); ri.texture = Resources.Load<Texture2D>("UI/circle_mask"); ri.raycastTarget = false;
            ri.color = new Color(0.090f, 0.110f, 0.157f, 0.92f);
            ResultsPanel.Mark(go.transform, true, Vector2.zero, 36f, AccessFx.Ui(new Color(0.45f, 0.95f, 0.5f)));
            ResultsPanel.Mark(go.transform, false, Vector2.zero, 32f, AccessFx.Ui(new Color(1f, 0.38f, 0.38f)));
            m = go.transform;
        }
        if (!m.gameObject.activeSelf) m.gameObject.SetActive(true);
        var tick = m.Find("Tick"); var cross = m.Find("Cross");
        if (tick && tick.gameObject.activeSelf != (state > 0)) tick.gameObject.SetActive(state > 0);
        if (cross && cross.gameObject.activeSelf != (state < 0)) cross.gameObject.SetActive(state < 0);
    }
    IEnumerator PunchPos()
    {
        var t = positionText.transform; float d = 0f;
        while (d < 0.25f) { d += Time.unscaledDeltaTime; float k = 1f + 0.25f * Mathf.Sin(d / 0.25f * Mathf.PI); t.localScale = new Vector3(k, k, 1f); yield return null; }
        t.localScale = Vector3.one;
    }
}
