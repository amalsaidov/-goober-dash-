using UnityEngine;
using UnityEngine.UI;

/// U55: hub tutorial path. While the player waits in the lobby hub, a small lacquer card on the left lists five moves:
/// jump → short hop (KRIS 12-27 D: no double jump) → dash ×2 → wall jump → dash+jump. Each move ticks when the human really does it (fed from
/// Achievements.Bump, which only the human's PlayerController calls). All five → +30 coins, banner, never shown again.
/// Progress is saved per step (tut_hub_*), the card never takes input (FORCE START / LEAVE stay free).
/// Review: ?hubtut=1 resets the tutorial for this session start.
public class HubTutorial : MonoBehaviour
{
    const int REWARD = 30;
    static readonly string[] KEYS = { "jump", "hop", "dash", "wall", "super" };
    static readonly int[] NEED = { 1, 1, 2, 1, 1 };
    static readonly string[] EN = { "Jump", "Short hop", "Dash ×2", "Wall jump", "Dash + jump" };
    static readonly string[] RU = { "Прыжок", "Низкий прыжок", "Рывок ×2", "Прыжок от стены", "Рывок + прыжок" };
    static readonly string[] HINT_KB_EN = { "SPACE", "tap SPACE briefly", "SHIFT, twice", "jump at a wall", "SHIFT, then SPACE" };
    static readonly string[] HINT_KB_RU = { "ПРОБЕЛ", "коротко тапни ПРОБЕЛ", "SHIFT два раза", "прыжок у стены", "SHIFT, затем ПРОБЕЛ" };
    static readonly string[] HINT_T_EN = { "tap JUMP", "quick tap on JUMP", "tap DASH twice", "JUMP at a wall", "DASH, then JUMP" };
    static readonly string[] HINT_T_RU = { "тап ПРЫЖОК", "короткий тап ПРЫЖОК", "РЫВОК два раза", "ПРЫЖОК у стены", "РЫВОК, затем ПРЫЖОК" };

    static HubTutorial _inst;
    static bool _resetChecked;
    readonly int[] _cnt = new int[5];
    GameObject _card; RectTransform _cardRt; Text _title;
    readonly Text[] _lab = new Text[5], _hint = new Text[5];
    readonly Image[] _box = new Image[5], _bar = new Image[5];
    readonly GameObject[] _tick = new GameObject[5];
    readonly float[] _flash = { -1, -1, -1, -1, -1 };
    float _shown, _doneT = -1f; bool _lastRu, _lastTouch;

    static bool Done => PlayerPrefs.GetInt("tut_hub_done", 0) == 1;
    static bool Step(int i) => PlayerPrefs.GetInt("tut_hub_" + i, 0) == 1;

    /// Called from Achievements.Bump for every human action.
    public static void On(string c)
    {
        if (!RaceManager.InHub || !RaceManager.Gathering || Done) return;
        if (_inst == null || _inst._card == null || !_inst._card.activeSelf) return;
        _inst.Count(c);
    }

    void Count(string c)
    {
        int cur = Current();
        if (cur < 0) return;
        // only the highlighted move counts (keeps the order readable)
        for (int i = 0; i < 5; i++)
        {
            if (Step(i) || KEYS[i] != c) continue;
            if (i != cur) continue;
            _cnt[i]++;
            if (_cnt[i] >= NEED[i]) Complete(i);
            else _flash[i] = Time.unscaledTime;   // dash 1/2: small pulse
        }
    }

    static int Current() { for (int i = 0; i < 5; i++) if (!Step(i)) return i; return -1; }

    void Complete(int i)
    {
        PlayerPrefs.SetInt("tut_hub_" + i, 1);
        _flash[i] = Time.unscaledTime;
        Sfx.Play("coin", 0.55f, 0.04f, 0.02f);
        Haptics.Buzz(1);
        Debug.Log($"[HubTut] step {i} {KEYS[i]} done");
        if (Current() < 0)
        {
            PlayerPrefs.SetInt("tut_hub_done", 1);
            CoinHud.Add(REWARD); CoinHud.Flush();
            bool ru = Ru;
            HubHud.ShowBanner(ru ? "МАСТЕР ПАРКУРА!" : "PARKOUR MASTER!", string.Format(ru ? "ОБУЧЕНИЕ ПРОЙДЕНО  +{0} МОНЕТ" : "TUTORIAL DONE  +{0} COINS", REWARD));
            Sfx.Play("coin", 1f, 0f, 0f);
            _doneT = Time.unscaledTime;
            Debug.Log($"[HubTut] complete +{REWARD} coins");
        }
        PlayerPrefs.Save();
        Refresh();
    }

    static bool Ru { get { var L = LocalizationManager.Instance; return L != null && L.Current == LocalizationManager.Lang.Russian; } }

    // ── driver ─────────────────────────────────────────────────────────────
    public static void Ensure()
    {
        var ui = UIManager.Instance; if (ui == null) return;
        if (_inst == null) _inst = ui.gameObject.AddComponent<HubTutorial>();
    }

    void Update()
    {
        if (!_resetChecked)
        {
            _resetChecked = true;
            if ((Application.absoluteURL ?? "").Contains("hubtut=1"))
            { PlayerPrefs.DeleteKey("tut_hub_done"); for (int i = 0; i < 5; i++) PlayerPrefs.DeleteKey("tut_hub_" + i); }
        }
        bool want = RaceManager.InHub && RaceManager.Gathering && (!Done || (_doneT > 0f && Time.unscaledTime - _doneT < 2.4f));
        if (!want)
        {
            if (_card != null && _card.activeSelf) _card.SetActive(false);
            if (!RaceManager.InHub) { _doneT = -1f; for (int i = 0; i < 5; i++) _cnt[i] = 0; }
            return;
        }
        if (!Build()) return;
        if (!_card.activeSelf) { _card.SetActive(true); _shown = Time.unscaledTime; Refresh(); }
        if (Ru != _lastRu || TouchControlsOverlay.TouchMode != _lastTouch) Refresh();
        _card.transform.SetAsLastSibling();

        float now = Time.unscaledTime;
        // slide in from the left
        float k = Mathf.Clamp01((now - _shown) / 0.3f); k = 1f - (1f - k) * (1f - k) * (1f - k);
        if (Opts.ReduceMotion) k = 1f;
        float x = Mathf.Lerp(-460f, 24f, k);
        // fade out after the last tick
        float a = _doneT > 0f ? Mathf.Clamp01(1f - (now - _doneT - 1.6f) / 0.6f) : 1f;
        _cardRt.anchoredPosition = new Vector2(x, _cardRt.anchoredPosition.y);
        var cg = _card.GetComponent<CanvasGroup>(); cg.alpha = a;

        int cur = Current();
        for (int i = 0; i < 5; i++)
        {
            float f = _flash[i] > 0f ? Mathf.Clamp01((now - _flash[i]) / 0.45f) : 1f;
            float pop = f < 1f ? 1f + 0.35f * Mathf.Sin(f * Mathf.PI) : 1f;
            _box[i].rectTransform.localScale = new Vector3(pop, pop, 1f);
            if (i == cur)
            {   // gentle breathing highlight on the current move
                float p = Opts.ReduceMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(now * 4f);
                _bar[i].color = new Color(1f, 0.824f, 0.227f, 0.14f + 0.12f * p);
            }
        }
    }

    void Refresh()
    {
        if (_card == null) return;
        bool ru = Ru, touch = TouchControlsOverlay.TouchMode;
        _lastRu = ru; _lastTouch = touch;
        int cur = Current(), done = 0;
        for (int i = 0; i < 5; i++)
        {
            bool ok = Step(i); if (ok) done++;
            string lab = ru ? RU[i] : EN[i];
            if (i == 2 && !ok && _cnt[2] == 1) lab += "  1/2";
            _lab[i].text = lab;
            _hint[i].text = touch ? (ru ? HINT_T_RU[i] : HINT_T_EN[i]) : (ru ? HINT_KB_RU[i] : HINT_KB_EN[i]);
            _hint[i].gameObject.SetActive(i == cur);
            _lab[i].color = ok ? new Color(1f, 0.84f, 0.30f) : i == cur ? new Color(1f, 0.97f, 0.90f) : new Color(0.639f, 0.671f, 0.741f, 0.8f);
            _box[i].color = ok ? new Color(1f, 0.78f, 0.25f) : i == cur ? new Color(0.953f, 0.961f, 0.976f) : new Color(0.38f, 0.42f, 0.50f);
            _tick[i].SetActive(ok);
            _bar[i].color = i == cur ? new Color(1f, 0.824f, 0.227f, 0.2f) : new Color(0, 0, 0, 0);
        }
        _title.text = (ru ? "ОБУЧЕНИЕ  " : "TUTORIAL  ") + done + "/5" + (done < 5 ? "   <color=#FFD54D>+" + REWARD + "</color>" : "");
        Layout(cur);
    }

    const float W = 420f, ROW = 46f, HINT_H = 30f, TOP = 62f;

    void Layout(int cur)
    {
        float y = -TOP;
        for (int i = 0; i < 5; i++)
        {
            float h = ROW + (i == cur ? HINT_H : 0f);
            var br = _bar[i].rectTransform; br.anchoredPosition = new Vector2(0f, y); br.sizeDelta = new Vector2(W - 16f, h);
            y -= h;
        }
        _cardRt.sizeDelta = new Vector2(W, -y + 14f);
    }

    bool Build()
    {
        if (_card != null) return true;
        var ui = UIManager.Instance; if (ui == null || ui.hudRoot == null) return false;
        Font font = ui.timerText != null ? ui.timerText.font : (ui.positionText != null ? ui.positionText.font : null);
        _card = new GameObject("HubTutorial", typeof(RectTransform), typeof(CanvasGroup));
        _card.GetComponent<CanvasGroup>().blocksRaycasts = false; _card.GetComponent<CanvasGroup>().interactable = false;
        _cardRt = (RectTransform)_card.transform; _cardRt.SetParent(ui.hudRoot.transform, false);
        _cardRt.anchorMin = _cardRt.anchorMax = _cardRt.pivot = new Vector2(0f, 1f);
        _cardRt.anchoredPosition = new Vector2(24f, -200f); _cardRt.sizeDelta = new Vector2(W, 320f);
        var bg = _card.AddComponent<Image>(); bg.raycastTarget = false; bg.color = new Color(0.090f, 0.110f, 0.157f, 0.88f);
        var bol = _card.AddComponent<Outline>(); bol.effectColor = new Color(1f, 1f, 1f, 0.16f); bol.effectDistance = new Vector2(3, -3);
        // gold lacquer strip on top
        var strip = Img(_cardRt, "Strip", new Color(1f, 0.78f, 0.25f, 0.95f));
        var srt = strip.rectTransform; srt.anchorMin = new Vector2(0f, 1f); srt.anchorMax = new Vector2(1f, 1f); srt.pivot = new Vector2(0.5f, 1f);
        srt.anchoredPosition = Vector2.zero; srt.sizeDelta = new Vector2(0f, 5f);
        _title = Txt(_cardRt, "Title", font, 30, new Color(1f, 0.92f, 0.62f), new Vector2(20f, -12f), new Vector2(W - 40f, 40f));
        _title.supportRichText = true;
        for (int i = 0; i < 5; i++)
        {
            _bar[i] = Img(_cardRt, "Row" + i, new Color(0, 0, 0, 0));
            var br = _bar[i].rectTransform; br.anchorMin = br.anchorMax = br.pivot = new Vector2(0.5f, 1f);
            br.anchorMin = br.anchorMax = new Vector2(0.5f, 1f);
            _box[i] = Img(br, "Box", Color.white);
            var bx = _box[i].rectTransform; bx.anchorMin = bx.anchorMax = bx.pivot = new Vector2(0f, 1f);
            bx.anchoredPosition = new Vector2(14f, -9f); bx.sizeDelta = new Vector2(28f, 28f);
            var tex = Resources.Load<Texture2D>("UI/circle_mask");
            if (tex != null) _box[i].sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            _tick[i] = MakeTick(bx);
            _lab[i] = Txt(br, "Label", font, 28, Color.white, new Vector2(56f, -6f), new Vector2(W - 80f, 34f));
            _hint[i] = Txt(br, "Hint", font, 22, new Color(1f, 0.80f, 0.88f), new Vector2(56f, -40f), new Vector2(W - 80f, 28f));
        }
        _card.SetActive(false);
        return true;
    }

    static GameObject MakeTick(RectTransform parent)
    {   // procedural check mark: two dark bars (the font has no ✓)
        var go = new GameObject("Tick", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = Vector2.zero;
        var c = new Color(0.16f, 0.08f, 0.22f, 1f);
        var a = Img(rt, "A", c).rectTransform; a.sizeDelta = new Vector2(5f, 11f); a.anchoredPosition = new Vector2(-4f, -2f); a.localEulerAngles = new Vector3(0, 0, 45f);
        var b = Img(rt, "B", c).rectTransform; b.sizeDelta = new Vector2(5f, 19f); b.anchoredPosition = new Vector2(3f, 1f); b.localEulerAngles = new Vector3(0, 0, -38f);
        return go;
    }

    static Image Img(Transform parent, string name, Color col)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
        var im = go.GetComponent<Image>(); im.raycastTarget = false; im.color = col; return im;
    }

    static Text Txt(Transform parent, string name, Font font, int size, Color col, Vector2 pos, Vector2 box)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>(); t.raycastTarget = false; t.font = font; t.fontSize = size; t.color = col;
        t.alignment = TextAnchor.MiddleLeft; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0.063f, 0.075f, 0.102f, 0.95f); ol.effectDistance = new Vector2(2, -2);
        var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos; rt.sizeDelta = box;
        return t;
    }
}
