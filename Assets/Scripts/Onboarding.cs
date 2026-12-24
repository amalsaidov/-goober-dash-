using UnityEngine;
using UnityEngine.UI;

/// U54 first launch: two quick screens over the lobby — pick a nickname (with a random suggestion) → pick a hero.
/// SKIP on both; shown once (PlayerPrefs "onboard_v1"). Players who already have a nickname or matches are marked done
/// silently. Not on ?screen= review links / BotSim; ?onboard=1 forces it (review shots), ?onboard=0 suppresses it.
/// Built in code on its own overlay canvas; heroes shown front-facing, never mirrored.
public class Onboarding : MonoBehaviour
{
    const string KEY = "onboard_v1";
    public static bool Open { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Open || BotSim.Active) return;
        var u = Application.absoluteURL ?? "";
        bool force = u.Contains("onboard=1");
        if (!force)
        {
            if (PlayerPrefs.GetInt(KEY, 0) == 1 || u.Contains("screen=") || u.Contains("onboard=0") || u.Contains("trial=")) return;
            bool veteran = !string.IsNullOrWhiteSpace(PlayerPrefs.GetString("PlayerNickname", "")) || MatchLog.All().Count > 0;
            if (veteran) { PlayerPrefs.SetInt(KEY, 1); PlayerPrefs.Save(); return; }
        }
        if (GameObject.Find("GameCanvas") == null) return;   // editor / community scenes
        new GameObject("Onboarding").AddComponent<Onboarding>();
    }

    static readonly string[] A = { "Swift", "Lucky", "Neon", "Tiny", "Brave", "Sleepy", "Wild", "Paper", "Mighty", "Silent", "Happy", "Turbo" };
    static readonly string[] B = { "Fox", "Koi", "Tanuki", "Petal", "Lantern", "Comet", "Mochi", "Crane", "Ember", "Ronin", "Bun", "Kite" };
    public static string RandomNick() => A[Random.Range(0, A.Length)] + B[Random.Range(0, B.Length)] + Random.Range(1, 100);

    bool _ru;
    CanvasGroup _cg;
    RectTransform _card;
    GameObject _step1, _step2;
    InputField _in;
    int _hero;
    Image[] _heroFrames;
    Text _heroName;
    float _fade; int _fadeDir = 1; bool _closing;

    Font F => UIKit.Font();

    void Start()
    {
        Open = true;
        _ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        _hero = Mathf.Max(0, CharacterRunner.PlayerChoice) % CharacterRunner.SETS.Length;
        var cv = gameObject.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 900;
        var sc = gameObject.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
        gameObject.AddComponent<GraphicRaycaster>();
        _cg = gameObject.AddComponent<CanvasGroup>(); _cg.alpha = 0f;

        var dim = R(transform, "dim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
        dim.color = UIKit.Scrim;
        _card = R(transform, "card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1300, 760));
        UIKit.Rounded(_card.gameObject.AddComponent<Image>(), new Color(0.075f, 0.08f, 0.10f, 0.985f));
        var acc = R(_card, "acc", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -8), new Vector2(0, 8)).gameObject.AddComponent<Image>();
        acc.color = UIKit.Pink; acc.raycastTarget = false;

        BuildStep1(); BuildStep2();
        _step2.SetActive(false);
        Debug.Log("[Onboarding] open");
    }

    // ── step 1: nickname ─────────────────────────────────────────────────
    void BuildStep1()
    {
        _step1 = R(_card, "step1", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
        var t = _step1.transform;
        Lbl(t, _ru ? "ДОБРО ПОЖАЛОВАТЬ!" : "WELCOME!", new Vector2(0, 280), new Vector2(1200, 90), 68, UIKit.Cream);
        Lbl(t, _ru ? "Шаг 1 из 2 · Как тебя звать?" : "Step 1 of 2 · What's your name?", new Vector2(0, 200), new Vector2(1200, 60), 36, UIKit.Muted);

        var box = R(t, "NickInput", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-60, 40), new Vector2(720, 110));
        UIKit.Rounded(box.gameObject.AddComponent<Image>(), UIKit.Raised);
        var txt = Lbl(box, "", Vector2.zero, new Vector2(680, 100), 56, Color.white); Fill(txt.rectTransform, 28);
        txt.alignment = TextAnchor.MiddleLeft;
        var ph = Lbl(box, _ru ? "Ник" : "Nickname", Vector2.zero, new Vector2(680, 100), 56, new Color(1, 1, 1, 0.3f)); Fill(ph.rectTransform, 28);
        ph.alignment = TextAnchor.MiddleLeft;
        _in = box.gameObject.AddComponent<InputField>(); _in.textComponent = txt; _in.placeholder = ph; _in.characterLimit = 14;
        _in.text = ProfilePanel.Nick;   // task 45: the same random name the lobby already shows

        // dice = random suggestion (drawn pips, RussoOne has no dice glyph)
        var dice = Btn(t, "Dice", "", new Vector2(390, 40), new Vector2(110, 110), false, () => _in.text = RandomNick());
        var face = R(dice.transform, "face", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56)).gameObject.AddComponent<Image>();
        face.sprite = UIKit.Round(); face.type = Image.Type.Sliced; face.color = UIKit.Cream; face.raycastTarget = false;
        foreach (var p in new[] { new Vector2(-14, 14), new Vector2(0, 0), new Vector2(14, -14) })
        {
            var pip = R(face.transform, "pip", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), p, new Vector2(11, 11)).gameObject.AddComponent<Image>();
            pip.sprite = UIKit.Round(); pip.color = UIKit.Ink; pip.raycastTarget = false;
        }
        Lbl(t, _ru ? "Нажми на кубик — случайный ник" : "Tap the dice for a random name", new Vector2(0, -50), new Vector2(1200, 50), 28, UIKit.Muted);

        Btn(t, "Skip1", _ru ? "ПРОПУСТИТЬ" : "SKIP", new Vector2(-260, -250), new Vector2(380, 100), false, Finish);
        Btn(t, "Next", _ru ? "ДАЛЕЕ" : "NEXT", new Vector2(260, -250), new Vector2(380, 100), true, () =>
        {
            var s = (_in.text ?? "").Trim();
            if (s.Length >= 2) { ProfilePanel.Nick = s; LobbyHud.RefreshName(); }
            _step1.SetActive(false); _step2.SetActive(true);
        });
    }

    // ── step 2: hero ─────────────────────────────────────────────────────
    void BuildStep2()
    {
        _step2 = R(_card, "step2", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
        var t = _step2.transform;
        Lbl(t, _ru ? "ВЫБЕРИ ГЕРОЯ" : "PICK YOUR HERO", new Vector2(0, 280), new Vector2(1200, 90), 68, UIKit.Cream);
        Lbl(t, _ru ? "Шаг 2 из 2 · сменить можно в любой момент" : "Step 2 of 2 · you can change it any time", new Vector2(0, 200), new Vector2(1200, 60), 36, UIKit.Muted);

        int n = CharacterRunner.SETS.Length;
        _heroFrames = new Image[n];
        for (int i = 0; i < n; i++)
        {
            int idx = i;
            var b = Btn(t, "Hero" + i, "", new Vector2((i - (n - 1) * 0.5f) * 236, 10), new Vector2(216, 250), false, () => { _hero = idx; PaintHeroes(); });
            _heroFrames[i] = b.GetComponent<Image>();
            var tex = Resources.Load<Texture2D>("Characters/" + CharacterRunner.SETS[i] + "_idle");
            if (tex != null)
            {   // 270x220 art, feet on the bottom edge; front-facing as drawn
                var ri = R(b.transform, "art", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 52), new Vector2(240, 196)).gameObject.AddComponent<RawImage>();
                ri.rectTransform.pivot = new Vector2(0.5f, 0); ri.texture = tex; ri.raycastTarget = false;
            }
            var nm = Lbl(b.transform, ProfilePanel.HERO_NAMES[i % ProfilePanel.HERO_NAMES.Length], Vector2.zero, new Vector2(216, 44), 32, UIKit.Cream);
            var nrt = nm.rectTransform; nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0); nrt.anchoredPosition = new Vector2(0, 28);
        }
        PaintHeroes();

        Btn(t, "Skip2", _ru ? "ПРОПУСТИТЬ" : "SKIP", new Vector2(-260, -250), new Vector2(380, 100), false, Finish);
        Btn(t, "Go", _ru ? "ПОЕХАЛИ!" : "LET'S GO!", new Vector2(260, -250), new Vector2(380, 100), true, () =>
        {
            CharacterRunner.PlayerChoice = _hero;
            var pl = GameObject.Find("Player");
            if (pl != null && pl.TryGetComponent<CharacterRunner>(out var cr)) cr.SetCharacter(_hero);
            Finish();
        });
    }

    void PaintHeroes()
    {
        for (int i = 0; i < _heroFrames.Length; i++)
        {
            bool on = i == _hero;
            _heroFrames[i].color = on ? UIKit.Pink : UIKit.Raised;
            _heroFrames[i].transform.localScale = Vector3.one * (on ? 1.06f : 1f);
        }
    }

    void Finish()
    {
        if (_closing) return;
        _closing = true; _fadeDir = -1;
        PlayerPrefs.SetInt(KEY, 1); PlayerPrefs.Save();
        Debug.Log("[Onboarding] done nick=" + ProfilePanel.Nick + " hero=" + CharacterRunner.PlayerChoice);
    }

    void Update()
    {
        // wait for the splash before fading in
        if (_fadeDir > 0 && !SplashController.Done) return;
        float k = Opts.ReduceMotion ? 1f : Time.unscaledDeltaTime / 0.22f;
        _fade = Mathf.Clamp01(_fade + _fadeDir * k);
        _cg.alpha = _fade;
        float s = 0.96f + 0.04f * Mathf.SmoothStep(0, 1, _fade);
        _card.localScale = new Vector3(s, s, 1);
        _cg.blocksRaycasts = _fadeDir > 0;
        if (_closing && _fade <= 0f) { Open = false; Destroy(gameObject); }
        else if (!_closing && UnityEngine.InputSystem.Keyboard.current != null)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb.escapeKey.wasPressedThisFrame) Finish();
        }
    }

    // ── tiny UI helpers ──────────────────────────────────────────────────
    static RectTransform R(Transform p, string n, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(n, typeof(RectTransform)); go.transform.SetParent(p, false);
        var r = (RectTransform)go.transform; r.anchorMin = aMin; r.anchorMax = aMax;
        if (aMin == aMax) { r.anchoredPosition = pos; r.sizeDelta = size; }
        else { r.offsetMin = pos; r.offsetMax = size; }
        return r;
    }
    static void Fill(RectTransform r, float padX)
    { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(padX, 0); r.offsetMax = new Vector2(-padX, 0); }

    Text Lbl(Transform p, string s, Vector2 pos, Vector2 size, int fs, Color c)
    {
        var r = R(p, "T", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        var t = r.gameObject.AddComponent<Text>(); t.font = F; t.text = s; t.fontSize = fs; t.color = c;
        t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    Button Btn(Transform p, string n, string label, Vector2 pos, Vector2 size, bool primary, System.Action onClick)
    {
        var r = R(p, n, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        UIKit.Rounded(r.gameObject.AddComponent<Image>(), primary ? UIKit.Pink : UIKit.Raised);
        var b = r.gameObject.AddComponent<Button>();
        b.onClick.AddListener(() => onClick());   // ButtonFeel plays the tick
        if (!string.IsNullOrEmpty(label))
        {
            var t = Lbl(r, label, Vector2.zero, size, 40, primary ? UIKit.Ink : UIKit.Cream);
            Fill(t.rectTransform, 8);
        }
        return b;
    }
}
