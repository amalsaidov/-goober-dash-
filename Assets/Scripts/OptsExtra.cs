using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// S1 Settings 2.0 part 2 (Kris 09:58) — the systems behind the Game / Accessibility / Other options.
/// UiScaler: interface scale for the race HUD + touch buttons. BigFont: «large font» (texts grow only when they still fit).
/// OptProgress: optional race progress strip. TrapHints: first-time trap hints. Captions: sound subtitles.
/// SettingAction: buttons in the settings list (show tutorial again / reset settings / delete local data).

static class OptsText
{
    public static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    public static string L(string en, string ru) => Ru ? ru : en;
}

/// Interface scale 90..130 %: applied to the overlay canvases while you race (HUD chips, touch buttons, toasts);
/// menus keep their tuned 100 % layout.
public static class UiScaler
{
    static readonly Dictionary<int, Vector2> _base = new Dictionary<int, Vector2>();
    public static void Pass()
    {
        var rm = RaceManager.Instance;
        bool race = rm != null && (rm.IsRacing || RaceManager.Gathering);
        float s = race ? Opts.UiScale : 1f;
        foreach (var cs in Object.FindObjectsByType<CanvasScaler>(FindObjectsSortMode.None))
        {
            if (cs.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) continue;
            int id = cs.GetInstanceID();
            if (!_base.TryGetValue(id, out var b)) { b = cs.referenceResolution; _base[id] = b; }
            var want = b / s;
            if ((cs.referenceResolution - want).sqrMagnitude > 0.5f) cs.referenceResolution = want;
        }
    }
}

/// «Large font» + U49 menu text size. Menus keep their tuned 100 % layout (a 1920x1080 canvas at 130 % would push the
/// lobby off a 932x430 phone), so in menus the interface-size step scales the TEXT instead: 90 % shrinks every label,
/// 115/130 % (and «large font», +18 %) let labels grow only as far as they still fit their box — best-fit with the designed
/// size as the floor, so nothing gets clipped in EN or RU. While racing the HUD canvases are scaled whole (UiScaler) and
/// only «large font» touches the text. World-space labels are left alone.
public static class BigFont
{
    struct Orig { public bool fit; public int min, max, size; public float f; public bool conv; public int applied; }
    static readonly Dictionary<Text, Orig> _done = new Dictionary<Text, Orig>();
    static readonly List<Text> _dead = new List<Text>();
    static float _last = 1f;
    /// current text factor for screen-space labels (also read by the settings preview)
    public static float Factor
    {
        get
        {
            var rm = RaceManager.Instance;
            bool race = rm != null && (rm.IsRacing || RaceManager.Gathering);
            return (race ? 1f : Opts.UiScale) * (Opts.On("a_font") ? 1.18f : 1f);
        }
    }
    public static bool Active => Mathf.Abs(Factor - 1f) > 0.01f || _done.Count > 0;

    public static void Pass()
    {
        float f = Factor;
        bool one = Mathf.Abs(f - 1f) < 0.01f;
        if (one && _done.Count == 0) { _last = 1f; return; }
        if (one)
        {
            foreach (var kv in _done) if (kv.Key != null) Restore(kv.Key, kv.Value);
            _done.Clear(); _last = 1f; return;
        }
        _last = f;
        foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
        {
            var cv = t.canvas; if (cv == null) continue;
            if (cv.rootCanvas.renderMode == RenderMode.WorldSpace) continue;
            if (_done.TryGetValue(t, out var o))
            {
                // the code changed the size after we scaled it (count-ups, fit-to-width buttons) → take that as the new design
                bool changed = o.conv ? (t.fontSize != o.size) : (!o.fit && t.fontSize != o.applied);
                if (!changed && Mathf.Abs(o.f - f) < 0.001f) continue;
                if (changed) { int sz = t.fontSize; Restore(t, o); o = new Orig { fit = t.resizeTextForBestFit, min = t.resizeTextMinSize, max = t.resizeTextMaxSize, size = sz }; }
                else Restore(t, o);
            }
            else o = new Orig { fit = t.resizeTextForBestFit, min = t.resizeTextMinSize, max = t.resizeTextMaxSize, size = t.fontSize };
            o.f = f; o.conv = false; o.applied = o.size;
            if (o.fit)
            {
                int mx = Mathf.Max(6, Mathf.RoundToInt(o.max * f));
                t.resizeTextMaxSize = mx;
                t.resizeTextMinSize = f < 1f ? Mathf.Max(6, Mathf.Min(mx, Mathf.RoundToInt(o.min * f))) : Mathf.Min(o.min, mx);
            }
            else if (f < 1f)
            {
                o.applied = Mathf.Max(6, Mathf.RoundToInt(o.size * f));
                t.fontSize = o.applied;
            }
            else if (t.horizontalOverflow == HorizontalWrapMode.Wrap && t.verticalOverflow == VerticalWrapMode.Truncate)
            {
                o.conv = true;
                t.resizeTextForBestFit = true; t.resizeTextMinSize = o.size; t.resizeTextMaxSize = Mathf.RoundToInt(o.size * f);
            }
            else if (t.horizontalOverflow == HorizontalWrapMode.Overflow && !string.IsNullOrEmpty(t.text))
            {
                // single-line labels: grow only into the free room of their own box (a label that already spills stays put)
                var r = t.rectTransform.rect; float pw = t.preferredWidth, ph = t.preferredHeight;
                if (pw > 1f && ph > 1f)
                {
                    float g = Mathf.Min(f, Mathf.Max(1f, r.width / pw), Mathf.Max(1f, r.height / ph));
                    int sz = Mathf.FloorToInt(o.size * g);
                    if (sz > o.size) { o.applied = sz; t.fontSize = sz; }
                }
            }
            _done[t] = o;
        }
        _dead.Clear();
        foreach (var kv in _done) if (kv.Key == null) _dead.Add(kv.Key);
        foreach (var k in _dead) _done.Remove(k);
    }

    static void Restore(Text t, Orig o)
    {
        t.resizeTextForBestFit = o.fit; t.resizeTextMinSize = o.min; t.resizeTextMaxSize = o.max; t.fontSize = o.size;
    }
}

/// «Progress strip»: a slim start → finish bar under the top HUD strip (off by default).
public static class OptProgress
{
    static GameObject _bar;
    public static void Pass()
    {
        bool on = Opts.On("g_bar") || (Application.absoluteURL ?? "").Contains("bar=1");   // ?bar=1 review aid (not saved)
        if (!on) { if (_bar != null && _bar.activeSelf) _bar.SetActive(false); return; }
        var ui = UIManager.Instance; if (ui == null || ui.hudRoot == null) return;
        if (_bar == null)
        {
            _bar = new GameObject("OptRaceTrack", typeof(RectTransform), typeof(Image));
            _bar.transform.SetParent(ui.hudRoot.transform, false);
            var ti = UIKit.Rounded(_bar.GetComponent<Image>(), new Color(0.090f, 0.110f, 0.157f, 0.70f)); ti.raycastTarget = false;
            var trt = (RectTransform)_bar.transform; trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0, -96); trt.sizeDelta = new Vector2(640, 12);
            var end = new GameObject("EndTick", typeof(RectTransform), typeof(Image)); end.transform.SetParent(_bar.transform, false);
            end.GetComponent<Image>().color = new Color(1f, 0.82f, 0.25f); end.GetComponent<Image>().raycastTarget = false;
            var ert = (RectTransform)end.transform; ert.anchorMin = ert.anchorMax = new Vector2(1, 0.5f); ert.sizeDelta = new Vector2(6, 28);
            _bar.AddComponent<RaceProgressBar>().track = trt;
        }
        if (!_bar.activeSelf) _bar.SetActive(true);
    }
}

/// Shared little overlay canvas for the hint pill (top) and the captions (bottom).
public class OptsOverlay : MonoBehaviour
{
    static OptsOverlay _i;
    public static OptsOverlay I
    {
        get
        {
            if (_i != null) return _i;
            var go = new GameObject("OptsOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 930;
            var cs = go.GetComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 1f;
            _i = go.AddComponent<OptsOverlay>();
            _i.Build();
            return _i;
        }
    }

    RectTransform _hint; Text _hintT; CanvasGroup _hintG; float _hintLeft;
    readonly List<(Text t, float left)> _caps = new List<(Text, float)>();
    RectTransform _capRoot;

    void Build()
    {
        var h = new GameObject("Hint", typeof(RectTransform), typeof(Image), typeof(CanvasGroup)); h.transform.SetParent(transform, false);
        _hint = (RectTransform)h.transform; _hint.anchorMin = _hint.anchorMax = _hint.pivot = new Vector2(0.5f, 1f);
        _hint.anchoredPosition = new Vector2(0, -128); _hint.sizeDelta = new Vector2(820, 70);
        h.GetComponent<Image>().raycastTarget = false;
        _hintG = h.GetComponent<CanvasGroup>(); _hintG.alpha = 0f; _hintG.blocksRaycasts = false;
        _hintT = Txt(h.transform, 32, LobbyV2.Txt);
        ToastStyle.Apply(h.GetComponent<Image>(), _hintT);   // design audit D056: same plate as every race toast
        var r = _hintT.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(30, 0); r.offsetMax = new Vector2(-24, 0);
        h.SetActive(false);

        var c = new GameObject("Captions", typeof(RectTransform)); c.transform.SetParent(transform, false);
        _capRoot = (RectTransform)c.transform; _capRoot.anchorMin = _capRoot.anchorMax = _capRoot.pivot = new Vector2(0.5f, 0f);
        _capRoot.anchoredPosition = new Vector2(0, 150); _capRoot.sizeDelta = new Vector2(700, 200);
    }

    static Text Txt(Transform p, int size, Color c)
    {
        var g = new GameObject("T", typeof(RectTransform)); g.transform.SetParent(p, false);
        var t = g.AddComponent<Text>(); t.font = UIKit.Font(); t.fontSize = size; t.color = c; t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.resizeTextForBestFit = true; t.resizeTextMinSize = 20; t.resizeTextMaxSize = size;
        return t;
    }

    public void Hint(string s)
    {
        _hint.gameObject.SetActive(true);
        _hintT.text = s; _hintLeft = 2.6f;
        _hint.sizeDelta = new Vector2(Mathf.Clamp(_hintT.preferredWidth + 70f, 420f, 1100f), 76f);   // hugs the line like the lobby toast
        Sfx.Play("click", 0.4f);
    }

    public void Caption(string s)
    {
        foreach (var c in _caps) if (c.t != null && c.t.text == s) return;   // same sound twice in a row: one line
        var g = new GameObject("Cap", typeof(RectTransform), typeof(Image)); g.transform.SetParent(_capRoot, false);
        var rt = (RectTransform)g.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f); rt.sizeDelta = new Vector2(420, 46);
        UIKit.Rounded(g.GetComponent<Image>(), new Color(0f, 0f, 0f, 0.6f)).raycastTarget = false;
        var t = Txt(g.transform, 26, new Color(1f, 1f, 1f, 0.92f)); t.text = s;
        var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        _caps.Add((t, 1.8f));
        if (_caps.Count > 3) { if (_caps[0].t) Destroy(_caps[0].t.transform.parent.gameObject); _caps.RemoveAt(0); }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (_hint.gameObject.activeSelf)
        {
            _hintLeft -= dt;
            float a = Mathf.Clamp01(Mathf.Min((2.6f - _hintLeft) / 0.18f, _hintLeft / 0.3f));
            _hintG.alpha = a;
            if (_hintLeft <= 0f) _hint.gameObject.SetActive(false);
        }
        for (int i = _caps.Count - 1; i >= 0; i--)
        {
            var c = _caps[i]; c.left -= dt; _caps[i] = c;
            if (c.t == null) { _caps.RemoveAt(i); continue; }
            var rt = (RectTransform)c.t.transform.parent;
            rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, new Vector2(0, (_caps.Count - 1 - i) * 54f), 1f - Mathf.Exp(-14f * dt));
            c.t.canvasRenderer.SetAlpha(Mathf.Clamp01(c.left / 0.35f));
            rt.GetComponent<Image>().canvasRenderer.SetAlpha(Mathf.Clamp01(c.left / 0.35f));
            if (c.left <= 0f) { Destroy(rt.gameObject); _caps.RemoveAt(i); }
        }
    }
}

/// «Map hints»: the first time a trap type comes up ahead of you, a 2.6 s pill says how to deal with it. Once per type.
public static class TrapHints
{
    struct Kind { public System.Type type; public string key, en, ru; }
    static readonly Kind[] K =
    {
        new Kind { type = typeof(SawBlade),        key = "saw",     en = "Saw ahead: jump over it or wait for the gap",   ru = "Впереди пила: перепрыгни или дождись окна" },
        new Kind { type = typeof(SawArm),          key = "sawarm",  en = "Swinging saw: pass when it swings away",        ru = "Пила на рычаге: проходи, когда она уходит" },
        new Kind { type = typeof(SawRail),         key = "sawrail", en = "Saw on a rail: watch where it is going",        ru = "Пила на рельсе: следи, куда она едет" },
        new Kind { type = typeof(Crusher),         key = "crusher", en = "Crusher: slip under when it rises",             ru = "Давилка: проскочи, когда поднимется" },
        new Kind { type = typeof(CrumblePlatform), key = "crumble", en = "Cracked floor falls: don't stop on it",         ru = "Треснувший пол падает: не стой на нём" },
        new Kind { type = typeof(WindColumn),      key = "wind",    en = "Wind shaft: jump in and it lifts you up",       ru = "Ветер: прыгни в поток, он поднимет" },
        new Kind { type = typeof(Zipline),         key = "zip",     en = "Zipline: jump to grab it",                      ru = "Зиплайн: прыгни, чтобы зацепиться" },
        new Kind { type = typeof(ClimbRope),       key = "rope2",   en = "Climb rope: inside it, tap JUMP again and again", ru = "Канат: внутри жми прыжок снова и снова — лезешь" },
        new Kind { type = typeof(BouncePad),       key = "bounce",  en = "Bounce pad: it throws you up high",             ru = "Батут: подбросит высоко вверх" },
        new Kind { type = typeof(SpeedPad),        key = "speed",   en = "Speed pad: a burst of speed forward",           ru = "Ускоритель: рывок вперёд" },
        new Kind { type = typeof(RisingHazard),    key = "flood",   en = "It is rising: keep climbing",                   ru = "Поднимается снизу: лезь выше" },
        new Kind { type = typeof(Pusher),          key = "pusher",  en = "Pusher: time your pass",                        ru = "Толкатель: подгадай момент" },
        new Kind { type = typeof(BarrierBoom),     key = "barrier", en = "Barrier: go through while it is open",          ru = "Шлагбаум: проходи, пока открыт" },
        new Kind { type = typeof(Windmill),        key = "mill",    en = "Windmill: ride the blades up",                  ru = "Мельница: прокатись на лопастях" },
        new Kind { type = typeof(BlinkPlatform),   key = "blink",   en = "Blink planks: hop on the beat, the dots count down", ru = "Мигающие доски: прыгай в такт, точки считают биты" },
        new Kind { type = typeof(StepPlatform),    key = "steppl",  en = "Step plank: it moves one step per beat",        ru = "Шаговая доска: шаг на каждый бит" },
    };
    static readonly List<(Transform t, int k)> _objs = new List<(Transform, int)>();
    static float _scanT, _tickT, _quietT;
    static Transform _player;

    public static void ResetSeen()
    {
        foreach (var k in K) PlayerPrefs.DeleteKey("hint_" + k.key);
        PlayerPrefs.Save();
    }

    public static void Tick()
    {
        if (!Opts.On("g_hints") || BotSim.Active) return;
        var rm = RaceManager.Instance;
        if (rm == null || !rm.IsRacing || Time.timeScale < 0.5f) { _scanT = 0f; return; }
        float dt = Time.unscaledDeltaTime;
        _quietT -= dt;
        if ((_tickT -= dt) > 0f) return;
        _tickT = 0.25f;
        if (_player == null || !_player.gameObject.activeInHierarchy) { var p = GameObject.Find("Player"); _player = p != null ? p.transform : null; }
        if (_player == null) return;
        if ((_scanT -= 0.25f) <= 0f)
        {
            _scanT = 3f; _objs.Clear();
            for (int i = 0; i < K.Length; i++)
            {
                if (PlayerPrefs.GetInt("hint_" + K[i].key, 0) == 1) continue;
                foreach (var o in Object.FindObjectsByType(K[i].type, FindObjectsSortMode.None))
                    if (o is Component c) _objs.Add((c.transform, i));
            }
        }
        if (_quietT > 0f || _objs.Count == 0) return;
        Vector3 pp = _player.position;
        foreach (var (t, k) in _objs)
        {
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            Vector3 d = t.position - pp;
            if (d.x < -1f || d.x > 8f || Mathf.Abs(d.y) > 5f) continue;
            if (PlayerPrefs.GetInt("hint_" + K[k].key, 0) == 1) continue;
            PlayerPrefs.SetInt("hint_" + K[k].key, 1);
            OptsOverlay.I.Hint(OptsText.L(K[k].en, K[k].ru));
            _quietT = 4f;
            _scanT = 0f;   // drop this kind from the list on the next pass
            return;
        }
    }
}

/// «Sound captions»: short text lines for the game sounds that carry information.
public static class Captions
{
    static readonly Dictionary<string, (string en, string ru)> M = new Dictionary<string, (string, string)>
    {
        { "beep",       ("[ countdown beep ]", "[ сигнал отсчёта ]") },
        { "go",         ("[ GO! ]", "[ СТАРТ! ]") },
        { "checkpoint", ("[ checkpoint ]", "[ чекпоинт ]") },
        { "finish",     ("[ finish fanfare ]", "[ фанфары финиша ]") },
        { "crumble",    ("[ floor cracking ]", "[ треск пола ]") },
        { "death",      ("[ knocked out ]", "[ сбит ]") },
        { "bonk",       ("[ bonk ]", "[ удар ]") },
        { "shield_pop", ("[ shield breaks ]", "[ щит лопнул ]") },
        { "bounce",     ("[ boing ]", "[ пружина ]") },
        { "speed",      ("[ whoosh: speed ]", "[ свист: ускорение ]") },
        { "whoosh",     ("[ whoosh ]", "[ свист ]") },
    };
    public static void Sound(string name)
    {
        if (!Opts.On("a_subs") || BotSim.Active) return;
        if (!M.TryGetValue(name, out var s)) return;
        var rm = RaceManager.Instance;
        if (rm == null || !(rm.IsRacing || RaceManager.Gathering)) return;
        OptsOverlay.I.Caption(OptsText.L(s.en, s.ru));
    }
}





/// U52: a small «✓ SAVED» chip (top-right) every time a setting changes — there is no Save button, this is the reassurance.
public class SavedTick : MonoBehaviour
{
    static SavedTick _i;
    CanvasGroup _g; Text _t; float _left;

    public static void Ping()
    {
        var ui = UIManager.Instance;
        bool open = ui != null && ((ui.settingsPanel != null && ui.settingsPanel.activeInHierarchy) || (ui.pausePanel != null && ui.pausePanel.activeInHierarchy));
        if (!open) return;
        if (_i == null) _i = new GameObject("SavedTick").AddComponent<SavedTick>();
        _i.Show();
    }

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
        var cv = gameObject.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 960;
        var sc = gameObject.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
        _g = gameObject.AddComponent<CanvasGroup>(); _g.alpha = 0f; _g.blocksRaycasts = false; _g.interactable = false;
        var chip = new GameObject("Chip", typeof(RectTransform), typeof(Image)); chip.transform.SetParent(transform, false);
        var im = chip.GetComponent<Image>(); im.sprite = Resources.Load<Sprite>("UI/hud_chip_sm"); im.raycastTarget = false;
        if (im.sprite == null) im.color = new Color(0.07f, 0.04f, 0.14f, 0.9f);
        var rt = (RectTransform)chip.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0, 34); rt.sizeDelta = new Vector2(250, 58);
        var tg = new GameObject("T", typeof(RectTransform)); tg.transform.SetParent(chip.transform, false);
        var trt = (RectTransform)tg.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        _t = tg.AddComponent<Text>(); _t.font = Resources.Load<Font>("Fonts/RussoOne") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _t.fontSize = 26; _t.alignment = TextAnchor.MiddleCenter; _t.raycastTarget = false; _t.color = new Color(0.55f, 0.95f, 0.65f);
        _t.horizontalOverflow = HorizontalWrapMode.Overflow;
    }

    void Show()
    {
        _t.text = OptsText.L("SAVED", "СОХРАНЕНО");
        // settings: in the empty foot of the left tab column; pause: under the card
        var ui = UIManager.Instance; bool inSettings = ui != null && ui.settingsPanel != null && ui.settingsPanel.activeInHierarchy;
        var rt = (RectTransform)_t.transform.parent;
        rt.anchorMin = rt.anchorMax = rt.pivot = inSettings ? new Vector2(0f, 0f) : new Vector2(0.5f, 0f);
        rt.anchoredPosition = inSettings ? new Vector2(85f, 70f) : new Vector2(0f, 34f);
        _left = 1.4f;
        if (Opts.ReduceMotion) _g.alpha = 1f;
    }

    void Update()
    {
        if (_left <= 0f) { if (_g.alpha > 0f) _g.alpha = Mathf.MoveTowards(_g.alpha, 0f, Time.unscaledDeltaTime * (Opts.ReduceMotion ? 99f : 4f)); return; }
        _left -= Time.unscaledDeltaTime;
        _g.alpha = Mathf.MoveTowards(_g.alpha, 1f, Time.unscaledDeltaTime * 8f);
    }
}
