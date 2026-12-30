using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// UI 2.0 U21 «Путь к победе»: a ~3 s overlay after each round you survive — the 32→16→8→4→1 nodes (shared
/// ResultsPanel.Timeline widget), your new node ringed, your place in the round just played, and what's next
/// (round + map + "N of M go through", or the super round). Replaces the plain "16 QUALIFIED!" message.
/// U23 round intro card: before the flyover of round 1, a 1.5 s band with the round name, the map and the rule.
/// Own overlay canvas, unscaled time, tap / click / key skips (the tap that triggers the skip is not passed on).
public class RoundPath : MonoBehaviour
{
    public static bool Running { get; private set; }
    static bool RU => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
    static readonly Color Gold = new Color(1f, 0.82f, 0.25f), Cream = new Color(0.96f, 0.92f, 0.82f);

    /// U21. e = the live match entry (rounds so far), round = the round about to start, field = racers left,
    /// keep = how many of them go through next, map = next map name ("" = super round), lastPlace/lastField = your result.
    public static IEnumerator Path(MatchLog.Entry live, int round, int field, int keep, string map, int lastPlace, int lastField, float hold = 3f)
    {
        Running = true;
        var go = new GameObject("RoundPath");
        var s = go.AddComponent<RoundPath>();
        s.BuildPath(live, round, field, keep, map, lastPlace, lastField);
        yield return s.RunPath(hold);
        Destroy(go);
        Running = false;
    }

    /// U23. Big round name + map + rule for 1.5 s.
    public static IEnumerator Intro(int round, int field, int keep, string map, float hold = 1.5f)
    {
        Running = true;
        var go = new GameObject("RoundIntro");
        var s = go.AddComponent<RoundPath>();
        s.BuildIntro(round, field, keep, map);
        yield return s.RunIntro(hold);
        Destroy(go);
        Running = false;
    }

    /// SH1 show: which of the 4 trials a round is (rounds 1–3 = trials 1–3, the 4-racer final = trial 4)
    public const int TRIALS = 4;
    public static int TrialNo(int round, int field) => round > 1 && field <= 4 ? TRIALS : Mathf.Clamp(round, 1, TRIALS - 1);
    /// type of the trial as it is played today (trials 2–3 are races until SH3/SH4 arenas land)
    public static string TrialType(int no) => no >= TRIALS ? (RU ? "ФИНАЛ" : "FINAL")
        : DefaultLevels.SetShow && DefaultLevels.SetId(no) == "E" ? (RU ? "СХВАТКА" : "CROWN BRAWL")
        : DefaultLevels.SetShow && DefaultLevels.SetId(no) == "C" && BoulderChase.WillRun(no) ? (RU ? "ВАЛУН" : "BOULDER")
        : no == 1 && BoulderChase.WillRun(1) ? (RU ? "ВАЛУН" : "BOULDER") : (RU ? "ЗАБЕГ" : "RACE");

    /// SH1 trial card before every race trial: «ИСПЫТАНИЕ 2 ИЗ 4», 4 pips, the map name, [ЗАБЕГ] chip + the funnel/rule.
    public static IEnumerator Trial(int round, int field, int keep, string map, float hold = 2.1f)
    {
        Running = true;
        var go = new GameObject("TrialCard");
        var s = go.AddComponent<RoundPath>();
        s.BuildTrial(TrialNo(round, field), field, keep, map);
        yield return s.RunIntro(hold);
        Destroy(go);
        Running = false;
    }

    /// ?screen=path / ?screen=roundcard review aids (hold long for screenshots). Runs on its own host object
    /// (the lobby object that asks for it is switched off by HideMainMenu, which would stop the coroutine).
    public static void DemoStart(bool intro) => new GameObject("RoundPathDemo").AddComponent<RoundPath>().StartCoroutine(Demo(intro));
    static IEnumerator Demo(bool intro)
    {
        if (intro) { yield return Trial(1, 32, 16, RaceManager.R1MapName, 60f); yield break; }
        var e = new MatchLog.Entry { field = 32, reached = "R2" };
        e.rounds.Add(new MatchLog.RoundRec { r = 1, map = RaceManager.R1MapName, place = 7, field = 32 });
        yield return Path(e, 2, 16, 8, RaceManager.R1MapName, 7, 32, 60f);
    }

    public static string MapTitle(string map)
    {
        if (string.IsNullOrEmpty(map)) return "";
        if (RU && map == "Hanami Festival") return "Фестиваль ханами";
        if (RU && map == "Training Ring") return "Ринг";
        if (RU && map == "Proving Ground") return "Полигон";
        if (RU && map == "Boulder Mountain") return "Валун горы";
        if (RU && map == "Hanami Shrine") return "Храм ханами";
        if (RU && map == "Hanami Matsuri") return "Ханами-мацури";
        if (RU && map == "Oni Forge") return "Кузница они";
        if (RU && map == "Oni Forge Volcano") return "Вулкан-кузница они";
        if (RU && map == "Flip Courtyard") return "Двор-перевёртыш";
        if (RU && map == "Tengu Trail") return "Тропа тэнгу";
        if (RU && map == "Mechanism Yard") return "Двор механизмов";
        if (RU && map == "Wall Lab") return "Полигон стены";
        if (RU && map == "Snowy Onsen Mountain") return "Снежный онсэн";
        if (RU && map == "Lantern Festival Night") return "Ночь фонарей";
        if (RU && map == "Kappa River & Waterfalls") return "Река каппы";
        if (RU && map == "Sky Temple of Kites") return "Небесный храм змеев";
        return map;
    }

    // ── build ───────────────────────────────────────────────────────────────
    CanvasGroup _group; RectTransform _tlHost, _band; MatchLog.Entry _e; Text _big;
    int _reach;

    void Canvas0()
    {
        var cv = gameObject.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 940;
        var sc = gameObject.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();   // blocks taps reaching the HUD while it is up
        _group = gameObject.AddComponent<CanvasGroup>(); _group.alpha = 0f;
    }

    void BuildPath(MatchLog.Entry live, int round, int field, int keep, string map, int lastPlace, int lastField)
    {
        Canvas0();
        bool ru = RU, super = string.IsNullOrEmpty(map) || field <= 4;
        var dim = Rect(transform, "dim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
        dim.color = new Color(0.05f, 0.03f, 0.09f, 0.9f);
        var band = Rect(transform, "band", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -150), new Vector2(0, 170)).gameObject.AddComponent<Image>();
        band.color = new Color(0.55f, 0.06f, 0.12f, 0.45f); band.raycastTarget = false;

        Label(transform, "kicker", new Vector2(0, 430), new Vector2(1600, 60), 40, Cream).text = ru ? "ПУТЬ К ПОБЕДЕ" : "ROAD TO VICTORY";
        _big = Label(transform, "title", new Vector2(0, 345), new Vector2(1700, 120), 100, Gold);
        _big.text = ru ? "ТЫ ПРОШЁЛ ДАЛЬШЕ!" : "YOU'RE THROUGH!";
        _big.gameObject.AddComponent<Outline>().effectColor = new Color(0.3f, 0.02f, 0.08f, 0.9f);
        if (lastPlace > 0)
            Label(transform, "place", new Vector2(0, 262), new Vector2(1600, 60), 44, Color.white).text =
                ru ? $"Испытание {round - 1}  ·  место #{lastPlace} из {lastField}" : $"Trial {round - 1}  ·  place #{lastPlace} of {lastField}";

        // timeline: a copy of the live entry with reached = the round about to start
        _e = new MatchLog.Entry { field = live != null ? live.field : 32, won = false };
        if (live != null) _e.rounds.AddRange(live.rounds);
        _e.reached = super ? "FINAL" : "R" + Mathf.Clamp(round, 1, 3);
        _reach = ResultsPanel.ReachedIndex(_e, ResultsPanel.Fields(_e).Count);
        _tlHost = Rect(transform, "tl", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(10, 10));
        _tlHost.localScale = Vector3.one * 1.25f;

        // what's next
        var next = Label(transform, "next", new Vector2(0, -120), new Vector2(1800, 90), 66, Color.white);
        next.gameObject.AddComponent<Outline>().effectColor = new Color(0.3f, 0.02f, 0.08f, 0.9f);
        var rule = Label(transform, "rule", new Vector2(0, -192), new Vector2(1800, 56), 40, Cream);
        if (super)
        {
            next.text = ru ? $"ДАЛЕЕ:  ИСПЫТАНИЕ {TRIALS} ИЗ {TRIALS}  ·  ФИНАЛ" : $"NEXT:  TRIAL {TRIALS} OF {TRIALS}  ·  FINAL";
            rule.text = ru ? $"Финал {field}  ·  победит только один" : $"Final {field}  ·  only one wins";
        }
        else
        {
            next.text = ru ? $"ДАЛЕЕ:  ИСПЫТАНИЕ {TrialNo(round, field)} ИЗ {TRIALS}  ·  {TrialType(TrialNo(round, field))}" : $"NEXT:  TRIAL {TrialNo(round, field)} OF {TRIALS}  ·  {TrialType(TrialNo(round, field))}";
            rule.text = (map.Length > 0 ? MapTitle(map) + "  ·  " : "") + (ru ? $"пройдут {keep} из {field}" : $"{keep} of {field} go through");
        }
        Label(transform, "hint", new Vector2(0, -470), new Vector2(1600, 40), 28, new Color(1, 1, 1, 0.45f)).text =
            ru ? "нажми, чтобы продолжить" : "tap to continue";
    }

    static string Racers(int n) { int a = n % 100, b = n % 10; return a >= 11 && a <= 14 ? "игроков" : b == 1 ? "игрок" : b >= 2 && b <= 4 ? "игрока" : "игроков"; }

    void BuildIntro(int round, int field, int keep, string map)
    {
        Canvas0();
        bool ru = RU;
        _band = Rect(transform, "band", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -130), new Vector2(0, 200));
        var bi = _band.gameObject.AddComponent<Image>(); bi.color = new Color(0.08f, 0.03f, 0.10f, 0.82f); bi.raycastTarget = false;
        var top = Rect(_band, "top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -8), new Vector2(0, 0)).gameObject.AddComponent<Image>();
        top.color = new Color(0.86f, 0.18f, 0.32f, 1f); top.raycastTarget = false;
        var bot = Rect(_band, "bot", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 8)).gameObject.AddComponent<Image>();
        bot.color = new Color(0.86f, 0.18f, 0.32f, 1f); bot.raycastTarget = false;
        _big = Label(_band, "round", new Vector2(0, 88), new Vector2(1800, 120), 104, Gold);
        bool one = RaceManager.OneRound && keep >= field;   // #148: a one-round race has no rounds and nobody is cut
        _big.text = one ? (ru ? "ЗАБЕГ" : "RACE") : ru ? $"РАУНД {round}" : $"ROUND {round}";
        _big.gameObject.AddComponent<Outline>().effectColor = new Color(0.3f, 0.02f, 0.08f, 0.9f);
        Label(_band, "map", new Vector2(0, -4), new Vector2(1800, 70), 56, Color.white).text = MapTitle(map);
        Label(_band, "rule", new Vector2(0, -78), new Vector2(1800, 60), 44, Cream).text = one
            ? (ru ? $"{field} {Racers(field)}  ·  один забег  ·  первый на финише побеждает" : $"{field} racers  ·  one race  ·  first to the finish wins")
            : ru ? $"Пройдут {keep} из {field}" : $"{keep} of {field} go through";
        // the intro doesn't block the screen: no dim, taps fall through to the flyover skip too
        GetComponent<GraphicRaycaster>().enabled = false;
    }

    void BuildTrial(int no, int field, int keep, string map)
    {
        Canvas0();
        bool ru = RU;
        _band = Rect(transform, "band", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -170), new Vector2(0, 230));
        var bi = _band.gameObject.AddComponent<Image>(); bi.color = new Color(0.08f, 0.03f, 0.10f, 0.86f); bi.raycastTarget = false;
        var top = Rect(_band, "top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -8), new Vector2(0, 0)).gameObject.AddComponent<Image>();
        top.color = new Color(0.86f, 0.18f, 0.32f, 1f); top.raycastTarget = false;
        var bot = Rect(_band, "bot", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 8)).gameObject.AddComponent<Image>();
        bot.color = new Color(0.86f, 0.18f, 0.32f, 1f); bot.raycastTarget = false;

        // kicker + 4 pips (done = gold, current = big gold, later = dim)
        var kick = Label(_band, "kicker", new Vector2(0, 158), new Vector2(1600, 54), 40, Cream);
        kick.text = ru ? $"ИСПЫТАНИЕ {no} ИЗ {TRIALS}" : $"TRIAL {no} OF {TRIALS}";
        for (int i = 1; i <= TRIALS; i++)
        {
            bool cur = i == no;
            var pip = Rect(_band, "pip" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - (TRIALS + 1) * 0.5f) * 46f, 112), new Vector2(cur ? 26 : 18, cur ? 26 : 18));
            pip.localRotation = Quaternion.Euler(0, 0, 45);
            var pi = pip.gameObject.AddComponent<Image>(); pi.raycastTarget = false;
            pi.color = i < no ? Gold : cur ? Gold : new Color(1f, 1f, 1f, 0.22f);
            if (i < no) pi.color = new Color(Gold.r, Gold.g, Gold.b, 0.55f);
        }
        _big = Label(_band, "name", new Vector2(0, 30), new Vector2(1800, 120), 100, Gold);
        _big.text = MapTitle(map).ToUpperInvariant();
        _big.gameObject.AddComponent<Outline>().effectColor = new Color(0.3f, 0.02f, 0.08f, 0.9f);

        // [ЗАБЕГ] chip + rule, centred as one row
        string type = TrialType(no);
        string rule = ru ? $"пройдут {keep} из {field}  ·  остальные вылетают"
                         : $"{keep} of {field} go through  ·  the rest are out";   // RussoOne has no arrow glyph
        if (no == 1 && BoulderChase.WillRun(1))
        {   // SH2: trial 1 is «run from the boulder» on this map
            _big.text = ru ? "УБЕГАЙ ОТ ВАЛУНА" : "RUN FROM THE BOULDER";
            rule = ru ? $"{MapTitle(map)}  ·  догонит — отбросит на чекпоинт  ·  пройдут {keep} из {field}"
                      : $"{MapTitle(map)}  ·  caught = back to checkpoint  ·  {keep} of {field} go through";
        }
        var rt = Label(_band, "rule", new Vector2(0, -68), new Vector2(1500, 60), 42, Color.white);
        rt.text = rule; rt.alignment = TextAnchor.MiddleLeft;
        var ct = Label(_band, "type", Vector2.zero, new Vector2(10, 52), 36, new Color(0.10f, 0.06f, 0.14f));
        ct.text = type;
        float cw = ct.preferredWidth + 44f, rw = rt.preferredWidth, gap = 24f, total = cw + gap + rw, x0 = -total * 0.5f;
        var chip = Rect(_band, "chip", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x0 + cw * 0.5f, -68), new Vector2(cw, 56));
        var chi = chip.gameObject.AddComponent<Image>(); chi.color = new Color(1f, 0.82f, 0.25f); chi.raycastTarget = false;
        chip.SetSiblingIndex(ct.transform.GetSiblingIndex());
        ct.rectTransform.SetParent(chip, false); ct.rectTransform.anchoredPosition = Vector2.zero; ct.rectTransform.sizeDelta = new Vector2(cw, 56);
        ct.fontStyle = FontStyle.Italic;
        rt.rectTransform.sizeDelta = new Vector2(rw + 10f, 60); rt.rectTransform.anchoredPosition = new Vector2(x0 + cw + gap + rw * 0.5f + 5f, -68);
        GetComponent<GraphicRaycaster>().enabled = false;
    }

    // ── run ─────────────────────────────────────────────────────────────────
    bool _skip; int _frames;
    void Update()
    {
        if (++_frames < 3) return;   // the tap that ended the previous screen doesn't count
        var kb = UnityEngine.InputSystem.Keyboard.current; var ms = UnityEngine.InputSystem.Mouse.current; var ts = UnityEngine.InputSystem.Touchscreen.current;
        if ((kb != null && kb.anyKey.wasPressedThisFrame) || (ms != null && ms.leftButton.wasPressedThisFrame)
            || (ts != null && ts.primaryTouch.press.wasPressedThisFrame)) _skip = true;
    }

    IEnumerator RunPath(float hold)
    {
        for (float t = 0; t < 0.2f && !_skip; t += Time.unscaledDeltaTime) { _group.alpha = t / 0.2f; yield return null; }
        _group.alpha = 1f;
        Sfx.Play("go", 0.6f);
        // nodes light one by one up to yours, your node pops in
        float lit = -1f, t0 = 0f;
        int nodes = ResultsPanel.Fields(_e).Count;
        for (float t = 0; t < hold && !_skip; t += Time.unscaledDeltaTime)
        {
            float want = Mathf.Min(_reach + 1.6f, t / 0.28f);
            if (Mathf.Floor(want) != Mathf.Floor(lit))
            {
                lit = want;
                for (int i = _tlHost.childCount - 1; i >= 0; i--) Destroy(_tlHost.GetChild(i).gameObject);
                ResultsPanel.Timeline(_tlHost, _e, Vector2.zero, Mathf.Min(1300, 260f * (nodes - 1)), Mathf.Floor(lit) + 0.6f, true);
                if (Mathf.Floor(lit) <= _reach) Sfx.Play("click", 0.6f, 0.03f, 0.1f);
                if (Mathf.Floor(lit) == _reach) t0 = t;
            }
            _big.transform.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, Mathf.Clamp01(t / 0.3f));
            if (t0 > 0f) _tlHost.localScale = Vector3.one * (1.25f + 0.05f * Mathf.Sin(Mathf.Clamp01((t - t0) / 0.35f) * Mathf.PI));
            yield return null;
        }
        if (_skip && lit < _reach + 0.5f)   // skipped mid-animation: show the full path for a beat
        {
            for (int i = _tlHost.childCount - 1; i >= 0; i--) Destroy(_tlHost.GetChild(i).gameObject);
            ResultsPanel.Timeline(_tlHost, _e, Vector2.zero, Mathf.Min(1300, 260f * (nodes - 1)), _reach + 1.6f, true);
        }
        for (float t = 0; t < 0.2f; t += Time.unscaledDeltaTime) { _group.alpha = 1f - t / 0.2f; yield return null; }
    }

    IEnumerator RunIntro(float hold)
    {
        for (float t = 0; t < 0.18f && !_skip; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.18f; _group.alpha = k; _band.localScale = new Vector3(1f, Mathf.Lerp(0.2f, 1f, k), 1f); yield return null;
        }
        _group.alpha = 1f; _band.localScale = Vector3.one;
        for (float t = 0; t < hold && !_skip; t += Time.unscaledDeltaTime)
        {
            _big.transform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, Mathf.Clamp01(t / 0.25f));
            yield return null;
        }
        for (float t = 0; t < 0.15f; t += Time.unscaledDeltaTime) { _group.alpha = 1f - t / 0.15f; yield return null; }
    }

    static Font F => Resources.Load<Font>("Fonts/RussoOne") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 a, Vector2 b)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        if (aMin != aMax) { rt.offsetMin = a; rt.offsetMax = b; }
        else { rt.anchoredPosition = a; rt.sizeDelta = b; }
        return rt;
    }

    static Text Label(Transform parent, string name, Vector2 pos, Vector2 size, int fs, Color col)
    {
        var rt = Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = F; t.fontSize = fs; t.fontStyle = FontStyle.Italic; t.alignment = TextAnchor.MiddleCenter; t.color = col;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
        return t;
    }
}
