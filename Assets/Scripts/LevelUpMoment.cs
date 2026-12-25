using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// U32: full-screen level-up moment. Shown by the results screen once the XP bar has rolled over a level
/// (CoinHud is the single level source). Hero cheer pose (never mirrored) on slow sakura rays, «Уровень 9!» and a card
/// with what this level unlocked (frame / title / mode) or, if nothing, the next reward. Tap / ОТЛИЧНО closes.
/// ?screen=levelup[&lv=N] review aid (display only, nothing saved).
public class LevelUpMoment : MonoBehaviour
{
    static LevelUpMoment _inst;
    public static bool IsOpen => _inst != null;

    internal class Unlock { public int lv; public string kind, id, en, ru; }
    /// task 50: the PASS page lists these as the free level-reward track
    internal static Unlock[] Track => UNLOCKS;
    static readonly Unlock[] UNLOCKS =
    {
        new Unlock { lv = 3,  kind = "frame", id = "sakura", en = "Sakura frame",  ru = "Рамка «Сакура»" },
        new Unlock { lv = 5,  kind = "title", id = "roof",   en = "Title «Rooftop runner»", ru = "Титул «Бегун по крышам»" },
        new Unlock { lv = 8,  kind = "frame", id = "jade",   en = "Jade frame",    ru = "Рамка «Нефрит»" },
        new Unlock { lv = 10, kind = "mode",  id = "ranked", en = "Ranked mode",   ru = "Режим «Рейтинг»" },
        new Unlock { lv = 15, kind = "frame", id = "gold",   en = "Gold frame",    ru = "Рамка «Золото»" },
    };

    static bool Ru => LobbyV2.Ru;
    static string L(string en, string ru) => Ru ? ru : en;
    static readonly Color Gold = new Color(1f, 0.82f, 0.23f), Petal = new Color(1f, 0.93f, 0.70f);

    int _lv0, _lv1; float _t0; RectTransform _stage, _hero, _rays, _title, _card, _disc; Text _discT; CanvasGroup _cg; bool _closing; float _closeT;
    readonly List<(RectTransform rt, Vector2 v, float spin)> _petals = new List<(RectTransform, Vector2, float)>();
    bool _motion;

    public static void Show(int lv0, int lv1)
    {
        if (_inst != null) Destroy(_inst.gameObject);
        var go = new GameObject("LevelUpMoment", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 900;
        var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
        _inst = go.AddComponent<LevelUpMoment>();
        _inst._lv0 = Mathf.Max(1, lv0); _inst._lv1 = Mathf.Max(_inst._lv0 + 1, lv1);
        _inst.Build();
    }

    static GameObject UI(string n, Transform p, params Type[] t)
    {
        var l = new List<Type> { typeof(RectTransform) }; l.AddRange(t);
        var g = new GameObject(n, l.ToArray()); g.transform.SetParent(p, false); return g;
    }
    static RectTransform Place(GameObject g, Vector2 pos, Vector2 size)
    {
        var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = size; return r;
    }
    static Text Label(Transform p, string s, int size, Color c, Vector2 pos, Vector2 box, TextAnchor a = TextAnchor.MiddleCenter)
    {
        var t = UI("T", p, typeof(Text)).GetComponent<Text>();
        t.font = UIKit.Font(); t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false; t.fontStyle = FontStyle.Italic;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.resizeTextForBestFit = true; t.resizeTextMaxSize = size; t.resizeTextMinSize = Mathf.Max(12, size / 2);
        Place(t.gameObject, pos, box); return t;
    }
    static Sprite _circle;
    static Sprite Circle()
    {
        if (_circle != null) return _circle;
        var tex = Resources.Load<Texture2D>("UI/circle_mask");
        if (tex != null) _circle = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        return _circle;
    }

    static Texture2D _raysTex;
    static Texture2D RaysTex()
    {
        if (_raysTex != null) return _raysTex;
        const int N = 256; _raysTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "lvup_rays" };
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx), ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 6f)), 6f);
                float fall = Mathf.Clamp01(1f - r); fall *= fall;
                float glow = Mathf.Clamp01(1f - r * 1.6f); glow *= glow;
                float a = Mathf.Clamp01(ray * fall * 0.55f + glow * 0.6f);
                Color c = Color.Lerp(new Color(1f, 0.70f, 0.20f), new Color(1f, 0.90f, 0.55f), glow);
                px[y * N + x] = new Color(c.r, c.g, c.b, a);
            }
        _raysTex.SetPixels(px); _raysTex.Apply(false, true);
        return _raysTex;
    }

    static Texture2D HeroTex()
    {
        string set = CharacterRunner.SETS[Mathf.Abs(Mathf.Max(0, CharacterRunner.PlayerChoice)) % CharacterRunner.SETS.Length];
        var t = Resources.Load<Texture2D>("Characters/menu_" + set + "_cheer") ?? Resources.Load<Texture2D>("Characters/menu_" + set + "_idle")
             ?? Resources.Load<Texture2D>("Characters/" + set + "_victory");
        if (t != null) t.filterMode = FilterMode.Point;
        return t;
    }

    void Build()
    {
        _t0 = Time.unscaledTime; _motion = !Opts.ReduceMotion;
        var root = (RectTransform)transform;
        _cg = gameObject.AddComponent<CanvasGroup>();
        // full-screen scrim = tap catcher
        var scrim = UI("Scrim", root, typeof(Image), typeof(Button));
        var srt = (RectTransform)scrim.transform; srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
        scrim.GetComponent<Image>().color = new Color(0.051f, 0.067f, 0.098f, 0.97f);
        var sb = scrim.GetComponent<Button>(); sb.transition = Selectable.Transition.None; sb.onClick.AddListener(() => { if (Time.unscaledTime - _t0 > 0.9f) Close(); });

        // stage 1500x860, scaled to fit the canvas (portrait-safe)
        _stage = Place(UI("Stage", root), Vector2.zero, new Vector2(1500, 860));

        // rays + hero (left)
        var rays = UI("Rays", _stage, typeof(RawImage)).GetComponent<RawImage>(); rays.texture = RaysTex(); rays.raycastTarget = false;
        _rays = Place(rays.gameObject, new Vector2(-330, 10), new Vector2(980, 980));
        var heroTex = HeroTex();
        var hero = UI("Hero", _stage, typeof(RawImage)).GetComponent<RawImage>(); hero.texture = heroTex; hero.raycastTarget = false;
        float hh = 640f, hw = heroTex != null ? hh * heroTex.width / heroTex.height : 320f;
        _hero = Place(hero.gameObject, new Vector2(-330, 0), new Vector2(hw, hh));

        // right column
        float cx = 330f;
        Label(_stage, L("NEW LEVEL", "НОВЫЙ УРОВЕНЬ"), 34, UIKit.Muted, new Vector2(cx, 300), new Vector2(640, 50));
        var title = Label(_stage, L("Level " + _lv1 + "!", "Уровень " + _lv1 + "!"), 110, Gold, new Vector2(cx, 200), new Vector2(720, 140));
        title.fontStyle = FontStyle.Normal; UIKit.Title(title); title.color = Gold; _title = title.rectTransform;

        // level disc old → new
        var disc = UI("Disc", _stage, typeof(Image)).GetComponent<Image>(); disc.sprite = Circle(); disc.color = Gold; disc.raycastTarget = false;
        _disc = Place(disc.gameObject, new Vector2(cx, 70), new Vector2(96, 96));
        var din = UI("In", _disc, typeof(Image)).GetComponent<Image>(); din.sprite = Circle(); din.color = UIKit.Ink; din.raycastTarget = false;
        Place(din.gameObject, Vector2.zero, new Vector2(80, 80));
        _discT = Label(_disc, _lv0.ToString(), 40, Gold, Vector2.zero, new Vector2(80, 80)); _discT.fontStyle = FontStyle.Bold;

        BuildCard(cx);

        // buttons
        var u = UnlockAt(_lv0, _lv1);
        bool wear = u != null && (u.kind == "frame" || u.kind == "title");
        if (wear)
            Btn(_stage, u.kind == "frame" ? L("WEAR", "НАДЕТЬ") : L("USE", "ВЫБРАТЬ"), false, new Vector2(cx - 155, -330), new Vector2(280, 96), () =>
            {
                if (!IsDemo) { if (u.kind == "frame") Customize.FrameId = u.id; else Customize.TitleId = u.id; }
                Close();
            });
        Btn(_stage, L("GREAT", "ОТЛИЧНО"), true, wear ? new Vector2(cx + 155, -330) : new Vector2(cx, -330), new Vector2(wear ? 280 : 360, 96), Close);
        Label(_stage, L("tap anywhere to continue", "нажми, чтобы продолжить"), 22, new Color(1, 1, 1, 0.45f), new Vector2(cx, -405), new Vector2(600, 30));

        if (_motion) for (int i = 0; i < 28; i++) SpawnPetal(i);
        Sfx.Play("finish");
        Fit();
        Tick(0f);
    }

    static bool IsDemo => (Application.absoluteURL ?? "").Contains("screen=levelup");

    static Unlock UnlockAt(int lv0, int lv1)
    {
        Unlock best = null;
        foreach (var u in UNLOCKS) if (u.lv > lv0 && u.lv <= lv1) best = u;   // highest unlocked in this jump
        return best;
    }
    static Unlock NextAfter(int lv) { foreach (var u in UNLOCKS) if (u.lv > lv) return u; return null; }

    void BuildCard(float cx)
    {
        var u = UnlockAt(_lv0, _lv1); bool got = u != null;
        if (!got) u = NextAfter(_lv1);
        if (u == null) return;
        var card = UI("Card", _stage, typeof(Image)).GetComponent<Image>(); UIKit.Rounded(card, got ? new Color(Gold.r, Gold.g, Gold.b, 0.9f) : new Color(1, 1, 1, 0.18f)); card.raycastTarget = false;
        _card = Place(card.gameObject, new Vector2(cx, -120), new Vector2(620, 220));
        UIKit.Inset(card.transform, "Fill", UIKit.Raised, 4f);
        // icon block
        var iconBox = Place(UI("Icon", _card), new Vector2(-200, 0), new Vector2(150, 150));
        if (u.kind == "frame")
        {
            var av = Customize.Avatar(iconBox, 112, Customize.Portrait, u.id);
            av.anchorMin = av.anchorMax = av.pivot = new Vector2(0.5f, 0.5f); av.anchoredPosition = Vector2.zero;
        }
        else
        {
            var bg = UI("Bg", iconBox, typeof(Image)).GetComponent<Image>(); UIKit.Rounded(bg, new Color(0.141f, 0.169f, 0.235f)); bg.raycastTarget = false;
            Place(bg.gameObject, Vector2.zero, new Vector2(130, 130));
            var ic = UI("Ic", iconBox, typeof(RawImage)).GetComponent<RawImage>(); ic.raycastTarget = false;
            ic.texture = Resources.Load<Texture2D>(u.kind == "mode" ? "UI2/ic_trophy" : "UI2/ic_star"); ic.color = Gold;
            Place(ic.gameObject, Vector2.zero, new Vector2(78, 78));
        }
        if (!got)
        {
            var lk = UI("Lock", iconBox, typeof(RawImage)).GetComponent<RawImage>(); lk.texture = Resources.Load<Texture2D>("UI2/ic_lock"); lk.raycastTarget = false;
            lk.color = Gold; Place(lk.gameObject, new Vector2(56, -56), new Vector2(40, 40));
        }
        Label(_card, got ? L("UNLOCKED", "ОТКРЫТО") : L("NEXT REWARD", "СЛЕДУЮЩАЯ НАГРАДА"), 24, got ? Gold : UIKit.Muted, new Vector2(80, 58), new Vector2(400, 34), TextAnchor.MiddleLeft);
        var nm = Label(_card, Ru ? u.ru : u.en, 36, UIKit.Cream, new Vector2(80, 6), new Vector2(400, 60), TextAnchor.MiddleLeft); nm.fontStyle = FontStyle.Normal;
        string sub = got ? (u.kind == "mode" ? L("Find it in the mode list", "Ищи в списке режимов") : L("Profile › Overview › avatar", "Профиль › Обзор › аватар"))
                         : L("at level " + u.lv, "на " + u.lv + " уровне");
        Label(_card, sub, 22, UIKit.Muted, new Vector2(80, -52), new Vector2(400, 34), TextAnchor.MiddleLeft);
    }

    GameObject Btn(Transform p, string label, bool primary, Vector2 pos, Vector2 size, Action click)
    {
        var b = UI("Btn_" + label, p, typeof(Image), typeof(Button)); Place(b, pos, size);
        var t = Label(b.transform, label, 34, UIKit.Cream, Vector2.zero, size);
        UIKit.StyleButton(b, primary); t.transform.SetAsLastSibling();
        b.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click"); click(); });
        b.AddComponent<ButtonHover>();
        return b;
    }

    void SpawnPetal(int i)
    {
        var im = UI("Petal", _stage, typeof(Image)).GetComponent<Image>(); im.sprite = Circle(); im.raycastTarget = false;
        im.color = i % 3 == 0 ? Gold : Petal;
        float s = UnityEngine.Random.Range(12f, 24f);
        var rt = Place(im.gameObject, new Vector2(-330, 60), new Vector2(s, s * 0.7f));
        float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f), sp = UnityEngine.Random.Range(380f, 820f);
        _petals.Add((rt, new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.8f + 0.35f) * sp, UnityEngine.Random.Range(-360f, 360f)));
        rt.SetSiblingIndex(1);
    }

    Vector2 _lastCanvas;
    void Fit()
    {
        var c = ((RectTransform)transform).rect.size;
        if (c == _lastCanvas || c.x < 1f) return;
        _lastCanvas = c;
        float k = Mathf.Min(1f, c.x / 1560f, c.y / 900f);
        _stage.localScale = new Vector3(k, k, 1f);
    }

    static float Back(float x) { x = Mathf.Clamp01(x); float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f); }

    void Tick(float t)
    {
        float m = _motion ? 1f : 0f;
        _cg.alpha = _closing ? Mathf.Clamp01(1f - (Time.unscaledTime - _closeT) / 0.25f) : Mathf.Clamp01(t / 0.2f);
        if (_rays != null) { _rays.localEulerAngles = new Vector3(0, 0, -t * 12f * m); float rs = _motion ? Back(t / 0.6f) : 1f; _rays.localScale = new Vector3(rs, rs, 1f); }
        float hs = _motion ? Back((t - 0.1f) / 0.45f) : 1f;
        _hero.localScale = new Vector3(hs, hs, 1f);   // uniform scale only — never mirrored
        _hero.anchoredPosition = new Vector2(-330, Mathf.Sin(t * 2.2f) * 8f * m);
        float ts = _motion ? Back((t - 0.3f) / 0.4f) : 1f;
        _title.localScale = new Vector3(ts, ts, 1f);
        // disc rolls old → new at 0.6 s with a bump
        if (t >= 0.6f || !_motion) _discT.text = _lv1.ToString();
        float db = t - 0.6f; float dk = (db > 0f && db < 0.25f && _motion) ? 1f + 0.25f * Mathf.Sin(db / 0.25f * Mathf.PI) : 1f;
        _disc.localScale = new Vector3(dk, dk, 1f);
        if (_card != null) { float cs = _motion ? Back((t - 0.75f) / 0.4f) : 1f; _card.localScale = new Vector3(cs, cs, 1f); }
        float dt = Time.unscaledDeltaTime;
        for (int i = 0; i < _petals.Count; i++)
        {
            var p = _petals[i]; if (p.rt == null) continue;
            p.v += new Vector2(0f, -520f) * dt; p.v *= 1f - 0.9f * dt;
            p.rt.anchoredPosition += p.v * dt; p.rt.localEulerAngles += new Vector3(0, 0, p.spin * dt);
            var im = p.rt.GetComponent<Image>(); var c = im.color; c.a = Mathf.Clamp01(1.6f - t * 0.6f); im.color = c;
            _petals[i] = p;
        }
    }

    void Update()
    {
        Fit();
        Tick(Time.unscaledTime - _t0);
        if (!_closing && Time.unscaledTime - _t0 > 0.9f && UnityEngine.InputSystem.Keyboard.current != null &&
            (UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame || UnityEngine.InputSystem.Keyboard.current.enterKey.wasPressedThisFrame)) Close();
        if (_closing && Time.unscaledTime - _closeT > 0.25f) Destroy(gameObject);
    }

    void Close() { if (_closing) return; _closing = true; _closeT = Time.unscaledTime; _cg.blocksRaycasts = false; }
    void OnDestroy() { if (_inst == this) _inst = null; }
}
