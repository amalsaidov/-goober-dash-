using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// M21: title splash before the super round (4 → 1). Three mode cards (lava crater / saw dodge / first to the top)
/// with a preview shot each; a highlight runs over them like a roulette, slows down and lands on the picked mode,
/// which pops while the others fade; then the mode name + its one-line rule. ~4 s, tap / any key skips to the result.
/// Built in code (own overlay canvas), unscaled time; thumbnails Resources/UI/final_{lava,saw,climb}.png.
public class SuperSplash : MonoBehaviour
{
    static readonly string[] Keys = { "lava", "saw", "climb", "beat", "chain", "knock", "crown" };
    static readonly Color[] Accent = { new Color(1f, 0.42f, 0.18f), new Color(0.55f, 0.82f, 1f), new Color(1f, 0.55f, 0.78f), new Color(0.45f, 0.95f, 0.85f), new Color(1f, 0.8f, 0.3f), new Color(1f, 0.4f, 0.35f), new Color(1f, 0.86f, 0.35f) };

    const int NC = 7;
    public static bool Running { get; private set; }

    /// Mode index → names/rules (RU/EN).
    static string Name(int m, bool ru) => m == 0 ? (ru ? "ЛАВА В КРАТЕРЕ" : "LAVA CRATER")
                                       : m == 1 ? (ru ? "ПИЛОРАМА" : "SAW DODGE")
                                       : m == 2 ? (ru ? "КТО ПЕРВЫЙ НАВЕРХ" : "FIRST TO THE TOP")
                                       : m == 3 ? (ru ? "ПОЛ ПО БИТЕ" : "BEAT FLOOR")
                                       : m == 4 ? (ru ? "ЦЕПЬ НА ДВОИХ" : "CHAINED DUOS")
                                       : m == 5 ? (ru ? "СБРОСЬ!" : "KNOCK-OFF!")
                                       : (ru ? "КОРОНА" : "CROWN");
    static string Rule(int m, bool ru) => m == 0 ? (ru ? "Лава поднимается — последний живой побеждает" : "The lava rises — last one standing wins")
                                       : m == 1 ? (ru ? "Пилы ускоряются — последний живой побеждает" : "The saws speed up — last one standing wins")
                                       : m == 2 ? (ru ? "Сложный подъём — первый на вершине побеждает" : "A hard climb — first on the summit wins")
                                       : m == 3 ? (ru ? "Плитки исчезают в ритм — последний на полу побеждает" : "Tiles drop on the beat — last one standing wins")
                                       : m == 4 ? (ru ? "Пары на цепи лезут на башню, снизу прилив — первый дуэт у ворот побеждает" : "Chained pairs climb the tower, the tide rises — first duo through the gate wins")
                                       : m == 5 ? (ru ? "Рывок = удар, чем больше %, тем дальше летишь · 3 жизни" : "Dash = hit, more % = you fly farther · 3 lives, last one wins")
                                       : (ru ? "Держи корону, рывком отбирай — больше всех секунд побеждает" : "Hold the crown, dash the holder — most crown seconds wins");

    /// Runs the splash for the picked mode; yields until it is gone.
    public static IEnumerator Play(int picked)
    {
        Running = true;
        var go = new GameObject("SuperSplash");
        var s = go.AddComponent<SuperSplash>();
        s.Build(picked);
        yield return s.Run(picked);
        Object.Destroy(go);
        Running = false;
    }

    CanvasGroup _group;
    Image _dim;
    Text _title, _sub, _name, _rule;
    RectTransform[] _cards = new RectTransform[NC];
    Image[] _frames = new Image[NC];
    CanvasGroup[] _cardGroups = new CanvasGroup[NC];
    bool _ru;

    static Font F => Resources.Load<Font>("Fonts/RussoOne") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    void Build(int picked)
    {
        _ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        var cv = gameObject.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 950;
        var sc = gameObject.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        _group = gameObject.AddComponent<CanvasGroup>(); _group.alpha = 0f;

        // dark lacquer backdrop + a red band behind the cards
        _dim = Rect(transform, "dim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
        _dim.color = new Color(0.05f, 0.03f, 0.09f, 0.95f);
        var band = Rect(transform, "band", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -255), new Vector2(0, 215)).gameObject.AddComponent<Image>();
        band.color = new Color(0.55f, 0.06f, 0.12f, 0.55f); band.raycastTarget = false;

        _title = Label(transform, "title", new Vector2(0, 410), new Vector2(1600, 130), 104, new Color(1f, 0.84f, 0.3f));
        _title.text = _ru ? "ФИНАЛ" : "FINAL";   // SH1: the show's 4th trial
        _sub = Label(transform, "sub", new Vector2(0, 320), new Vector2(1600, 70), 44, new Color(0.96f, 0.92f, 0.82f));
        _sub.text = _ru ? "Испытание 4 из 4 · выбираем режим…" : "Trial 4 of 4 · picking the mode…";

        var thumbs = new Texture2D[NC];
        for (int i = 0; i < NC; i++) thumbs[i] = Resources.Load<Texture2D>("UI/final_" + Keys[i]);
        for (int i = 0; i < NC; i++)
        {
            // T9: seven modes = two rows (4 + 3)
            int row = i < 4 ? 0 : 1, inRow = row == 0 ? 4 : NC - 4, col = row == 0 ? i : i - 4;
            var card = Rect(transform, "card" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((col - (inRow - 1) * 0.5f) * 330, row == 0 ? 95 : -135), new Vector2(310, 215));
            _cards[i] = card;
            _cardGroups[i] = card.gameObject.AddComponent<CanvasGroup>();
            _frames[i] = card.gameObject.AddComponent<Image>(); _frames[i].color = new Color(1f, 1f, 1f, 0.18f); _frames[i].raycastTarget = false;
            var pic = Rect(card, "pic", Vector2.zero, Vector2.one, new Vector2(8, 64), new Vector2(-8, -8), true);
            if (thumbs[i] != null) { var ri = pic.gameObject.AddComponent<RawImage>(); ri.texture = thumbs[i]; ri.raycastTarget = false; }
            else { var ph = pic.gameObject.AddComponent<Image>(); ph.color = Accent[i] * 0.5f; ph.raycastTarget = false; }
            var strip = Rect(card, "strip", new Vector2(0, 0), new Vector2(1, 0), new Vector2(8, 8), new Vector2(-8, 62), true).gameObject.AddComponent<Image>();
            strip.color = new Color(0.08f, 0.05f, 0.12f, 0.95f); strip.raycastTarget = false;
            var acc = Rect(card, "acc", new Vector2(0, 0), new Vector2(1, 0), new Vector2(8, 62), new Vector2(-8, 68), true).gameObject.AddComponent<Image>();
            acc.color = Accent[i]; acc.raycastTarget = false;
            var nm = Label(card, "name", Vector2.zero, Vector2.zero, 26, Accent[i]);
            var nrt = nm.rectTransform; nrt.anchorMin = new Vector2(0, 0); nrt.anchorMax = new Vector2(1, 0); nrt.pivot = new Vector2(0.5f, 0);
            nrt.offsetMin = new Vector2(10, 8); nrt.offsetMax = new Vector2(-10, 62);
            nm.text = Name(i, _ru);
        }

        _name = Label(transform, "pickName", new Vector2(0, -320), new Vector2(1800, 110), 92, Color.white);
        _name.text = ""; _name.gameObject.AddComponent<Outline>().effectColor = new Color(0.3f, 0.02f, 0.08f, 0.9f);
        _rule = Label(transform, "rule", new Vector2(0, -410), new Vector2(1800, 70), 42, new Color(0.96f, 0.92f, 0.82f));
        _rule.text = "";
    }

    bool _skip;
    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current; var ms = UnityEngine.InputSystem.Mouse.current; var ts = UnityEngine.InputSystem.Touchscreen.current;
        if ((kb != null && kb.anyKey.wasPressedThisFrame) || (ms != null && ms.leftButton.wasPressedThisFrame)
            || (ts != null && ts.primaryTouch.press.wasPressedThisFrame)) _skip = true;
    }

    IEnumerator Run(int picked)
    {
        // fade in
        for (float t = 0; t < 0.25f && !_skip; t += Time.unscaledDeltaTime) { _group.alpha = t / 0.25f; yield return null; }
        _group.alpha = 1f;

        // roulette: ~11-13 steps, intervals growing, the last step lands on the picked card
        int steps = 12 + ((picked - 12 % NC) % NC + NC) % NC;   // steps % NC == picked → we land on it (starting at card 0)
        int cur = 0;
        for (int k = 0; k <= steps && !_skip; k++)
        {
            cur = k % NC;
            Highlight(cur, false);
            Sfx.Play("click", 0.7f, 0.02f, 0.12f);
            float wait = Mathf.Lerp(0.07f, 0.34f, Mathf.Pow(k / (float)steps, 2.2f));
            for (float t = 0; t < wait && !_skip; t += Time.unscaledDeltaTime) yield return null;
        }

        // land
        Highlight(picked, true);
        Sfx.Play("go", 0.9f);
        _sub.text = picked == 4 ? (_ru ? "Испытание 4 из 4 · победит дуэт" : "Trial 4 of 4 · one duo wins") : (_ru ? "Испытание 4 из 4 · победит один" : "Trial 4 of 4 · one winner");
        _name.text = Name(picked, _ru); _name.color = Accent[picked];
        _rule.text = Rule(picked, _ru);
        bool skipped = _skip; _skip = false;
        float hold = skipped ? 0.9f : 1.7f;
        for (float t = 0; t < hold && !_skip; t += Time.unscaledDeltaTime)
        {
            float p = Mathf.Clamp01(t / 0.3f);
            float pop = 1f + 0.12f * Mathf.Sin(p * Mathf.PI * 0.5f) + 0.05f * Mathf.Sin(Mathf.Clamp01(t / 0.45f) * Mathf.PI);
            _cards[picked].localScale = Vector3.one * pop;
            _name.transform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, p);
            for (int i = 0; i < NC; i++) if (i != picked) _cardGroups[i].alpha = Mathf.Lerp(1f, 0.28f, p);
            yield return null;
        }
        for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime) { _group.alpha = 1f - t / 0.25f; yield return null; }
    }

    void Highlight(int on, bool final)
    {
        for (int i = 0; i < NC; i++)
        {
            bool me = i == on;
            _frames[i].color = me ? Accent[i] : new Color(1f, 1f, 1f, 0.18f);
            _cards[i].localScale = Vector3.one * (me ? 1.06f : 0.96f);
            _cardGroups[i].alpha = me || !final ? (me ? 1f : 0.7f) : 0.28f;
        }
    }

    /// offsets=true or stretched anchors: a/b = offsetMin/offsetMax; point anchors: a/b = anchoredPosition/sizeDelta.
    static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 a, Vector2 b, bool offsets = false)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        if (offsets || aMin != aMax) { rt.offsetMin = a; rt.offsetMax = b; }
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
