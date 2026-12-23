using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

/// U42 — live preview pane in Settings (+ U41 responsive layout).
/// A tiny looping scene (your hero + a bot running on a treadmill strip with spikes, a saw and a coin) is built far
/// away from the game world, filmed by its own camera into a RenderTexture and shown in the right third of Settings.
/// Every visual option (theme, trails, shake, petals, quality, button opacity, your colour, language, hero/outfit)
/// is hashed each frame, so a change shows up on the very next frame. The qualify chip and the touch buttons are
/// UI overlays on the picture. Wide screens: side pane; 4:3: small thumbnail in the header; very narrow: hidden.
/// Camera + scene exist only while Settings is open.
public class SettingsPreview : MonoBehaviour
{
    static readonly Vector3 O = new Vector3(-6000f, -6000f, 0f);
    static readonly Color[] SWATCH = {
        new Color(.20f,.55f,1f), new Color(.95f,.22f,.22f), new Color(.22f,.85f,.22f), new Color(1.0f,.60f,.10f),
        new Color(.72f,.18f,.88f), new Color(.15f,.85f,.85f), new Color(1.0f,.35f,.70f), new Color(1.0f,.90f,.18f),
        new Color(.00f,.75f,.65f), new Color(.65f,.95f,.10f) };
    const float SPEED = 3.0f, SPAN = 9f, HERO_X = -0.6f, BOT_X = -2.5f, JUMP_T = 0.62f, JUMP_H = 1.55f;

    RectTransform _panel, _content, _pane, _imgRt, _chipRt, _youRt;
    RawImage _img; Text _title, _live, _hint, _chip, _you; Image _chipBg, _youPlate;
    Image[] _btns = new Image[4]; RawImage[] _btnIc = new RawImage[4]; RectTransform[] _btnRt = new RectTransform[4];
    int _mode = -1; float _lastW = -1f, _lastH = -1f;

    Camera _cam; RenderTexture _rt; GameObject _world;
    readonly List<(SpriteRenderer sr, Color c)> _tinted = new List<(SpriteRenderer, Color)>();
    Runner _hero, _bot;
    Transform _spikes, _saw, _coin; SpriteRenderer _coinSr;
    float _scroll, _shakeT;
    readonly List<Transform> _petals = new List<Transform>();
    readonly SpriteRenderer[] _ghosts = new SpriteRenderer[6];
    readonly Vector3[] _ghostPos = new Vector3[6]; readonly float[] _ghostAge = new float[6]; int _ghostNext; float _ghostT;
    int _hash = int.MinValue, _heroKey = -1;

    class Runner
    {
        public Transform t; public SpriteRenderer sr; public Sprite[] run; public Sprite jump, fall; public float fps;
        public float x, jumpT = -1f, anim; public bool landed;
    }

    // ── lifecycle ──────────────────────────────────────────────────────────
    void Awake()
    {
        _panel = (RectTransform)transform;
        _content = transform.Find("ST_Content") as RectTransform;
        BuildPane();
        var ob = transform.GetComponentsInChildren<Button>(true);
        foreach (var b in ob) if (b.name == "ST_OpenProfile") b.onClick.AddListener(OpenProfile);
    }

    void OnEnable()
    {
        if (_world == null) BuildWorld(); else _world.SetActive(true);
        if (_cam) _cam.enabled = true;
        _hash = int.MinValue; _mode = -1;
        var nick = transform.GetComponentsInChildren<Text>(true);
        bool inRace = UIManager.Instance != null && UIManager.Instance.hudRoot != null && UIManager.Instance.hudRoot.activeInHierarchy;
        foreach (var t in nick)
        {
            if (t.name == "ST_NickVal") t.text = ProfilePanel.Nick;
            if (t.name == "ST_OpenProfile_Lbl") t.transform.parent.gameObject.SetActive(!inRace);
        }
    }

    void OnDisable()
    {
        if (_cam) _cam.enabled = false;
        if (_world) _world.SetActive(false);
    }

    void OnDestroy()
    {
        if (_rt) { _rt.Release(); Destroy(_rt); }
        if (_world) Destroy(_world);
    }

    void OpenProfile()
    {
        MainMenuManager.Instance?.OnSettingsBack();
        ProfilePanel.Show(0);
    }

    static string L(string k) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(k) : LocalizationManager.Default(k);

    // ── UI pane ────────────────────────────────────────────────────────────
    static Text Txt(Transform p, string s, int size, Color c, TextAnchor a)
    {
        var g = new GameObject("T", typeof(RectTransform)); g.transform.SetParent(p, false);
        var t = g.AddComponent<Text>(); t.font = UIKit.Font(); t.text = s; t.fontSize = size; t.color = c; t.alignment = a;
        t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    void BuildPane()
    {
        var pane = new GameObject("ST_Preview", typeof(RectTransform), typeof(Image));
        pane.transform.SetParent(transform, false);
        _pane = (RectTransform)pane.transform;
        var rim = UIKit.Rounded(pane.GetComponent<Image>(), new Color(UIKit.Pink.r, UIKit.Pink.g, UIKit.Pink.b, 0.85f)); rim.raycastTarget = false;
        UIKit.Inset(pane.transform, "Fill", UIKit.Glass, 3f);

        _title = Txt(pane.transform, L("prev.title"), 28, UIKit.Cream, TextAnchor.MiddleLeft);
        var trt = _title.rectTransform; trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0, 1); trt.anchoredPosition = new Vector2(22, -12); trt.sizeDelta = new Vector2(300, 40);
        _live = Txt(pane.transform, "• " + L("prev.live"), 22, UIKit.Pink, TextAnchor.MiddleRight);
        var lrt = _live.rectTransform; lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(1, 1); lrt.anchoredPosition = new Vector2(-22, -12); lrt.sizeDelta = new Vector2(240, 40);

        var ig = new GameObject("ST_PreviewImg", typeof(RectTransform), typeof(RawImage));
        ig.transform.SetParent(pane.transform, false);
        _img = ig.GetComponent<RawImage>(); _img.raycastTarget = false; _img.color = Color.white;
        _imgRt = (RectTransform)ig.transform;
        _imgRt.anchorMin = _imgRt.anchorMax = _imgRt.pivot = new Vector2(0.5f, 1f);
        // qualify chip (top-left of the picture)
        var chip = new GameObject("Chip", typeof(RectTransform), typeof(Image)); chip.transform.SetParent(ig.transform, false);
        _chipBg = UIKit.Rounded(chip.GetComponent<Image>(), new Color(0.13f, 0.62f, 0.36f, 0.95f)); _chipBg.raycastTarget = false;
        _chipRt = (RectTransform)chip.transform; _chipRt.anchorMin = _chipRt.anchorMax = _chipRt.pivot = new Vector2(0, 1);
        _chip = Txt(chip.transform, "", 22, Color.white, TextAnchor.MiddleCenter);
        var crt = _chip.rectTransform; crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = crt.offsetMax = Vector2.zero;
        var csh = _chip.gameObject.AddComponent<Shadow>(); csh.effectColor = new Color(0, 0, 0, 0.6f); csh.effectDistance = new Vector2(1, -2);

        // name tag over your hero (+ U44 dark plate behind it in high contrast)
        var plate = new GameObject("YouPlate", typeof(RectTransform), typeof(Image)); plate.transform.SetParent(ig.transform, false);
        _youPlate = UIKit.Rounded(plate.GetComponent<Image>(), new Color(0.05f, 0.03f, 0.09f, 0.82f)); _youPlate.raycastTarget = false;
        _you = Txt(ig.transform, "", 20, Color.white, TextAnchor.MiddleCenter);
        _youRt = _you.rectTransform; _youRt.anchorMin = _youRt.anchorMax = new Vector2(0, 0); _youRt.pivot = new Vector2(0.5f, 0f); _youRt.sizeDelta = new Vector2(200, 28);
        var yol = _you.gameObject.AddComponent<Outline>(); yol.effectColor = UIKit.Ink; yol.effectDistance = new Vector2(2, -2);

        // touch buttons: ← → bottom-left, JUMP DASH bottom-right
        string[] ics = { "UI/ic_left", "UI/ic_right", "UI/ic_dash", "UI/ic_jump" };
        for (int i = 0; i < 4; i++)
        {
            var b = new GameObject("Btn" + i, typeof(RectTransform), typeof(Image)); b.transform.SetParent(ig.transform, false);
            _btns[i] = b.GetComponent<Image>(); _btns[i].sprite = UIKit.Round(); _btns[i].type = Image.Type.Sliced; _btns[i].raycastTarget = false;
            _btnRt[i] = (RectTransform)b.transform;
            var ic = new GameObject("ic", typeof(RectTransform), typeof(RawImage)); ic.transform.SetParent(b.transform, false);
            _btnIc[i] = ic.GetComponent<RawImage>(); _btnIc[i].texture = Resources.Load<Texture2D>(ics[i]); _btnIc[i].raycastTarget = false;
            var irt = (RectTransform)ic.transform; irt.anchorMin = new Vector2(0.2f, 0.2f); irt.anchorMax = new Vector2(0.8f, 0.8f); irt.offsetMin = irt.offsetMax = Vector2.zero;
        }

        _hint = Txt(pane.transform, L("prev.hint"), 22, UIKit.Muted, TextAnchor.UpperCenter);
        _hint.horizontalOverflow = HorizontalWrapMode.Wrap;
        var hrt = _hint.rectTransform; hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 1f);
    }

    void Layout()
    {
        float W = _panel.rect.width, H = _panel.rect.height;
        int mode = W >= 1700f ? 0 : (W >= 1000f ? 1 : 2);
        if (mode == _mode && Mathf.Abs(W - _lastW) < 1f && Mathf.Abs(H - _lastH) < 1f) return;
        _mode = mode; _lastW = W; _lastH = H;
        _pane.gameObject.SetActive(mode != 2);
        float imgW, imgH;
        if (mode == 0)
        {
            float pw = Mathf.Clamp((W - 404f - 40f) * 0.34f, 420f, 640f);
            if (_content) _content.offsetMax = new Vector2(-(40f + pw + 20f), -140f);
            _pane.anchorMin = new Vector2(1, 0); _pane.anchorMax = new Vector2(1, 1); _pane.pivot = new Vector2(1, 0.5f);
            _pane.offsetMin = new Vector2(-(40f + pw), 40f); _pane.offsetMax = new Vector2(-40f, -140f);
            float ph = H - 180f;
            imgW = pw - 28f; imgH = Mathf.Min(ph - 150f, imgW * 1.1f);
            _imgRt.anchoredPosition = new Vector2(0, -60f);
            _title.enabled = _live.enabled = _hint.enabled = true;
            var hrt = _hint.rectTransform; hrt.sizeDelta = new Vector2(imgW - 20f, 80f); hrt.anchoredPosition = new Vector2(0, -60f - imgH - 18f);
        }
        else
        {
            if (_content) _content.offsetMax = new Vector2(-40f, -140f);
            _pane.anchorMin = _pane.anchorMax = _pane.pivot = new Vector2(0, 1);
            _pane.sizeDelta = new Vector2(236f, 126f); _pane.anchoredPosition = new Vector2(250f, -8f);
            imgW = 222f; imgH = 112f;
            _imgRt.anchoredPosition = new Vector2(0, -7f);
            _title.enabled = _live.enabled = _hint.enabled = false;
        }
        _imgRt.sizeDelta = new Vector2(imgW, imgH);
        float bs = Mathf.Clamp(imgH * 0.16f, 22f, 92f), pad = bs * 0.25f;
        for (int i = 0; i < 4; i++)
        {
            var r = _btnRt[i]; bool right = i >= 2;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(right ? 1 : 0, 0);
            float k = i % 2;
            r.sizeDelta = new Vector2(bs, bs);
            r.anchoredPosition = right ? new Vector2(-(pad + (1 - k) * (bs + pad)), pad + (i == 3 ? bs * 0.55f : 0f))
                                       : new Vector2(pad + k * (bs + pad), pad);
        }
        float cs = mode == 0 ? 1f : 0.45f;
        _chipRt.sizeDelta = new Vector2(230f * cs, 40f * cs); _chipRt.anchoredPosition = new Vector2(12f * cs, -12f * cs);
        _chip.fontSize = Mathf.RoundToInt(22 * cs); _you.fontSize = Mathf.RoundToInt(20 * Mathf.Max(cs, 0.6f));
        _hash = int.MinValue;   // re-make the RT at the new size
    }

    // ── world ──────────────────────────────────────────────────────────────
    static Sprite _white, _ramp, _disc, _petal;
    static Sprite White { get { if (_white == null) { var t = new Texture2D(4, 4); var px = new Color[16]; for (int i = 0; i < 16; i++) px[i] = Color.white; t.SetPixels(px); t.Apply(); _white = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 4f); } return _white; } }
    static Sprite Ramp { get { if (_ramp == null) { var t = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < 64; y++) t.SetPixel(0, y, new Color(1, 1, 1, 1f - y / 63f)); t.Apply(); _ramp = Sprite.Create(t, new Rect(0, 0, 1, 64), new Vector2(.5f, .5f), 64f); } return _ramp; } }
    static Sprite Disc(ref Sprite cache, float sx)
    {
        if (cache != null) return cache;
        const int S = 64; var t = new Texture2D(S, S);
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float dx = (x + .5f - S / 2f) / (S / 2f) / sx, dy = (y + .5f - S / 2f) / (S / 2f);
            float r = Mathf.Sqrt(dx * dx + dy * dy); t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1f - r) * 12f)));
        }
        t.Apply(); return cache = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(.5f, .5f), S);
    }

    SpriteRenderer Spr(Transform p, string n, Sprite s, Color c, Vector3 lp, Vector3 scale, int order, bool tint = true)
    {
        var g = new GameObject(n); g.transform.SetParent(p, false); g.transform.localPosition = lp; g.transform.localScale = scale;
        var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.color = c; sr.sortingOrder = order;
        if (tint) _tinted.Add((sr, c));
        return sr;
    }

    void BuildWorld()
    {
        _world = new GameObject("SettingsPreviewWorld"); _world.transform.position = O;
        var w = _world.transform;
        // sky: night plum + warm glow near the horizon, moon
        Spr(w, "Sky", White, new Color(0.10f, 0.06f, 0.20f), new Vector3(0, 6, 0), new Vector3(40, 30, 1), -100);
        var glow = Spr(w, "Glow", Ramp, new Color(0.85f, 0.32f, 0.52f, 0.75f), new Vector3(0, 2.2f, 0), new Vector3(2560f, 5f, 1), -99);
        Spr(w, "Moon", Disc(ref _disc, 1f), new Color(1f, 0.93f, 0.78f), new Vector3(2.4f, 3.6f, 0), new Vector3(1.3f, 1.3f, 1), -98);
        Spr(w, "MoonHalo", Disc(ref _disc, 1f), new Color(1f, 0.8f, 0.85f, 0.18f), new Vector3(2.4f, 3.6f, 0), new Vector3(2.6f, 2.6f, 1), -98);
        // far hills
        for (int i = 0; i < 4; i++)
            Spr(w, "Hill" + i, Disc(ref _disc, 1f), new Color(0.20f, 0.10f, 0.28f), new Vector3(-5f + i * 3.4f, -0.2f, 0), new Vector3(4.2f, 2.6f, 1), -97);
        // ground
        Spr(w, "Ground", White, new Color(0.27f, 0.11f, 0.22f), new Vector3(0, -2.5f, 0), new Vector3(40, 5f, 1), -10);
        Spr(w, "GroundBand", White, new Color(0.36f, 0.15f, 0.28f), new Vector3(0, -0.45f, 0), new Vector3(40, 0.5f, 1), -9);
        Spr(w, "Grass", White, new Color(0.96f, 0.52f, 0.68f), new Vector3(0, -0.08f, 0), new Vector3(40, 0.16f, 1), -8);

        // treadmill hazards
        _spikes = new GameObject("Spikes").transform; _spikes.SetParent(w, false);
        var sp = Spr(_spikes, "s", RuntimeLevelBuilder.SpikeSprite, Color.white, new Vector3(0, 0.31f, 0), Vector3.one, 4, false);
        sp.drawMode = SpriteDrawMode.Tiled; sp.size = new Vector2(1.5f, 0.625f);
        _saw = new GameObject("Saw").transform; _saw.SetParent(w, false);
        Spr(_saw, "slot", White, new Color(0.12f, 0.05f, 0.10f), new Vector3(0, -0.05f, 0), new Vector3(1.3f, 0.12f, 1), 3);
        var saw = Spr(_saw, "blade", RuntimeLevelBuilder.SawSprite, Color.white, new Vector3(0, 0.12f, 0), new Vector3(1.15f, 1.15f, 1), 2, false);
        saw.name = "blade";
        _coin = new GameObject("Coin").transform; _coin.SetParent(w, false);
        _coinSr = Spr(_coin, "c", SakuraCoin.CoinSprite, Color.white, Vector3.zero, Vector3.one * 0.62f, 6, false);
        AccessFx.Hazard(_spikes.gameObject); AccessFx.Hazard(saw.gameObject);   // U44 outlines

        // petals
        for (int i = 0; i < 18; i++)
        {
            var p = Spr(w, "Petal" + i, Disc(ref _petal, 0.55f), new Color(1f, 0.72f, 0.84f, 0.9f),
                        new Vector3(Random.Range(-5f, 5f), Random.Range(-0.5f, 7f), 0), Vector3.one * Random.Range(0.13f, 0.22f), 8);
            p.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            _petals.Add(p.transform);
        }

        _hero = MakeRunner(w, "Hero", HERO_X, 10);
        _bot = MakeRunner(w, "Bot", BOT_X, 7);
        for (int i = 0; i < _ghosts.Length; i++)
        {
            _ghosts[i] = Spr(w, "Ghost" + i, null, Color.clear, Vector3.zero, Vector3.one, 9, false);
            _ghostAge[i] = 99f;
        }

        var cg = new GameObject("SettingsPreviewCam"); cg.transform.SetParent(w, false);
        _cam = cg.AddComponent<Camera>();
        _cam.orthographic = true; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.10f, 0.06f, 0.20f);
        _cam.depth = -50; _cam.nearClipPlane = 0.1f; _cam.farClipPlane = 50f; _cam.allowHDR = false; _cam.allowMSAA = false;
        cg.transform.localPosition = new Vector3(0, 1.5f, -10f);
        _heroKey = -1;
    }

    Runner MakeRunner(Transform w, string n, float x, int order)
    {
        var r = new Runner { x = x };
        r.t = new GameObject(n).transform; r.t.SetParent(w, false); r.t.localPosition = new Vector3(x, 0, 0);
        r.sr = r.t.gameObject.AddComponent<SpriteRenderer>(); r.sr.sortingOrder = order;
        return r;
    }

    static void LoadRunner(Runner r, int hero, int skin)
    {
        string set = CharacterRunner.SETS[Mathf.Abs(hero) % CharacterRunner.SETS.Length];
        var names = new List<string>();
        for (int i = 0; i < 40; i++) { string nm = set + "_run_" + i.ToString("00"); if (Resources.Load<Texture2D>("Characters/" + nm) == null) break; names.Add(nm); }
        bool smooth = names.Count >= 8;
        if (!smooth) { names.Clear(); for (int i = 0; i < 4; i++) names.Add(set + "_" + i); }
        var list = new List<Sprite>(); float ppu = 0f;
        foreach (var nm in names)
        {
            var tex = Skins.Load(nm, skin); if (tex == null) continue;
            tex.filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point;
            ppu = tex.height / 1.9f;
            list.Add(Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), ppu));
        }
        r.run = list.ToArray();
        int steps = smooth ? (set == "hoodie" ? 3 : 2) : 2;
        r.fps = Mathf.Max(6f, r.run.Length * 4.2f / steps * 0.5f);
        Sprite Pose(string p) { var t = Skins.Load(set + "_" + p, skin); if (t == null || ppu <= 0f) return null; t.filterMode = FilterMode.Point; return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0f), ppu); }
        r.jump = Pose("jump"); r.fall = Pose("fall");
    }

    // ── frame ──────────────────────────────────────────────────────────────
    void LateUpdate()
    {
        if (_world == null) return;
        Layout();
        ApplySettingsIfChanged();
        if (_mode == 2) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        _scroll += SPEED * dt;

        // treadmill objects (positions repeat every SPAN units)
        float Wrap(float off) => Mathf.Repeat(off - _scroll + SPAN * 0.5f, SPAN) - SPAN * 0.5f;
        float spx = Wrap(3.5f), sawx = Wrap(3.5f + SPAN * 0.5f);
        _spikes.localPosition = new Vector3(spx, 0, 0);
        _saw.localPosition = new Vector3(sawx, 0, 0);
        var blade = _saw.Find("blade"); if (blade) blade.localRotation = Quaternion.Euler(0, 0, -_scroll * 150f);
        bool coinGone = spx < HERO_X - 0.2f && spx > -SPAN * 0.5f + 0.5f;
        _coin.localPosition = new Vector3(spx, 2.15f, 0);
        _coinSr.enabled = !coinGone;
        _coin.localScale = new Vector3(Mathf.Abs(Mathf.Cos(Time.unscaledTime * 3.2f)) * 0.62f + 0.06f, 0.62f, 1f);

        StepRunner(_hero, spx, sawx, dt);
        StepRunner(_bot, spx, sawx, dt);

        // trail ghosts stream to the left with the world
        bool trails = GameSettings.Instance == null || GameSettings.Instance.playerTrails;
        _ghostT -= dt;
        if (trails && _ghostT <= 0f && _hero.sr.sprite != null)
        {
            _ghostT = 0.045f; int g = _ghostNext; _ghostNext = (_ghostNext + 1) % _ghosts.Length;
            _ghosts[g].sprite = _hero.sr.sprite; _ghostPos[g] = _hero.t.localPosition; _ghostAge[g] = 0f;
        }
        for (int i = 0; i < _ghosts.Length; i++)
        {
            _ghostAge[i] += dt; float a = trails ? Mathf.Clamp01(1f - _ghostAge[i] / 0.26f) * 0.45f : 0f;
            _ghosts[i].enabled = a > 0.01f;
            if (!_ghosts[i].enabled) continue;
            _ghosts[i].transform.localPosition = _ghostPos[i] - new Vector3(SPEED * _ghostAge[i], 0, 0);
            var hc = _hero.sr.color; _ghosts[i].color = new Color(hc.r * 1f, hc.g * 0.75f, hc.b * 0.95f, a);
        }

        // petals drift down-left and wrap
        for (int i = 0; i < _petals.Count; i++)
        {
            var p = _petals[i]; if (!p.gameObject.activeSelf) continue;
            var lp = p.localPosition; lp.x -= (0.5f + (i % 3) * 0.25f) * dt; lp.y -= (0.55f + (i % 4) * 0.12f) * dt;
            lp.x += Mathf.Sin(Time.unscaledTime * 1.3f + i) * 0.006f;
            if (lp.y < -0.6f) { lp.y = 7.5f; lp.x = Random.Range(-4f, 6f); }
            if (lp.x < -6f) lp.x = 6f;
            p.localPosition = lp; p.localRotation = Quaternion.Euler(0, 0, Time.unscaledTime * (40f + i * 7f));
        }

        // camera framing + shake
        float aspect = _rt != null ? (float)_rt.width / Mathf.Max(1, _rt.height) : 1f;
        float size = Mathf.Max(2.3f, 7.2f / Mathf.Max(0.3f, aspect) * 0.5f);
        _cam.orthographicSize = size; _cam.aspect = aspect;
        Vector3 cp = new Vector3(0.2f, 0.52f * size, -10f);
        if (_shakeT > 0f) { _shakeT -= dt; float k = _shakeT / 0.2f * 0.09f; cp += new Vector3(Mathf.Sin(Time.unscaledTime * 90f) * k, Mathf.Cos(Time.unscaledTime * 77f) * k, 0); }
        _cam.transform.localPosition = cp;

        // name tag over the hero, in picture space
        Vector3 vp = _cam.WorldToViewportPoint(_hero.t.position + new Vector3(0, 2.05f, 0));
        _youRt.anchoredPosition = new Vector2(vp.x * _imgRt.rect.width, vp.y * _imgRt.rect.height);
        if (_youPlate.enabled)
        {
            var prt = _youPlate.rectTransform; prt.anchorMin = prt.anchorMax = Vector2.zero; prt.pivot = new Vector2(0.5f, 0f);
            prt.sizeDelta = new Vector2(_you.preferredWidth + 18f, _you.fontSize + 8f);
            prt.anchoredPosition = _youRt.anchoredPosition + new Vector2(0, (_youRt.sizeDelta.y - _you.fontSize - 8f) * 0.5f);
        }
    }

    void StepRunner(Runner r, float spx, float sawx, float dt)
    {
        if (r.run == null || r.run.Length == 0) return;
        // jump when a hazard gets close (the bot is a beat later because it stands further left)
        if (r.jumpT < 0f)
        {
            float d1 = spx - r.x, d2 = sawx - r.x;
            if ((d1 > 0.55f && d1 < 1.05f) || (d2 > 0.55f && d2 < 1.05f)) { r.jumpT = 0f; r.landed = false; }
        }
        float y = 0f; Sprite s;
        if (r.jumpT >= 0f)
        {
            r.jumpT += dt; float u = r.jumpT / JUMP_T;
            if (u >= 1f)
            {
                r.jumpT = -1f; y = 0f;
                if (r == _hero && (GameSettings.Instance == null || GameSettings.Instance.cameraShake)) _shakeT = 0.2f;
            }
            else y = 4f * JUMP_H * u * (1f - u);
            s = r.jumpT < 0f ? r.run[0] : (u < 0.5f ? (r.jump ?? r.run[0]) : (r.fall ?? r.run[0]));
        }
        else
        {
            r.anim += dt * r.fps;
            s = r.run[(int)r.anim % r.run.Length];
        }
        r.sr.sprite = s;
        r.t.localPosition = new Vector3(r.x, y, 0);
    }

    // ── settings → preview (checked every frame, applied the same frame) ─────
    void ApplySettingsIfChanged()
    {
        var gs = GameSettings.Instance;
        int theme = gs != null ? gs.worldTheme : 0, q = gs != null ? gs.qualityLevel : 2, pet = gs != null ? gs.petals : 1, op = gs != null ? gs.buttonOpacity : 1;
        int col = PlayerPrefs.GetInt("GS_colorIndex", 0);
        int lang = LocalizationManager.Instance != null ? (int)LocalizationManager.Instance.Current : 0;
        int hero = Mathf.Max(0, CharacterRunner.PlayerChoice), skin = Skins.Selected;
        int h = theme | q << 2 | pet << 5 | op << 7 | col << 9 | lang << 14 | hero << 15 | skin << 19 | _mode << 26;
        h = h * 31 + AccessFx.Mode * 8 + Mathf.RoundToInt(AccessFx.Strength * 4f) + (AccessFx.HighContrast ? 100 : 0);
        if (h == _hash) return;
        _hash = h;

        int heroKey = hero * 64 + skin;
        if (heroKey != _heroKey)
        {
            _heroKey = heroKey;
            LoadRunner(_hero, hero, skin);
            LoadRunner(_bot, hero == 1 ? 0 : 1, 0);
        }

        // theme: same rule as the game (WorldThemeManager — colour tints go greyscale, sky black)
        bool bw = theme == 1;
        foreach (var (sr, c) in _tinted)
        {
            if (sr == null) continue;
            if (bw) { float g = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f; sr.color = new Color(g, g, g, c.a); }
            else sr.color = c;
        }
        float bgm = AccessFx.BgMul;   // U44: background layers −40 %
        _cam.backgroundColor = bw ? Color.black : new Color(0.10f * bgm, 0.06f * bgm, 0.20f * bgm);
        foreach (var (sr, c) in _tinted)
            if (sr != null && sr.sortingOrder <= -97) { var k = sr.color; sr.color = new Color(k.r * bgm, k.g * bgm, k.b * bgm, k.a); }
        // U43: colour filter runs as post-processing on this camera too; UI chip colours get the same matrix
        var ucd = _cam.GetUniversalAdditionalCameraData();
        if (ucd != null) ucd.renderPostProcessing = AccessFx.Mode != 0;
        _chipBg.color = AccessFx.Ui(new Color(0.13f, 0.62f, 0.36f, 0.95f));
        _youPlate.enabled = AccessFx.HighContrast;

        // petals Off / Light / Full
        int np = pet == 0 ? 0 : (pet == 1 ? 7 : 18);
        for (int i = 0; i < _petals.Count; i++) _petals[i].gameObject.SetActive(i < np);

        // quality: render scale + filtering (Low looks chunky, Ultra gets 2x MSAA)
        float scale = new[] { 0.45f, 0.7f, 1f, 1f }[Mathf.Clamp(q, 0, 3)];
        var canvas = GetComponentInParent<Canvas>();
        float sf = canvas != null ? canvas.scaleFactor : 1f;
        int rw = Mathf.Clamp(Mathf.RoundToInt(_imgRt.rect.width * sf * scale), 32, 1280);
        int rh = Mathf.Clamp(Mathf.RoundToInt(_imgRt.rect.height * sf * scale), 32, 1280);
        int aa = q >= 3 ? 2 : 1;
        if (_rt == null || _rt.width != rw || _rt.height != rh || _rt.antiAliasing != aa)
        {
            if (_rt != null) { _cam.targetTexture = null; _rt.Release(); Destroy(_rt); }
            _rt = new RenderTexture(rw, rh, 16) { antiAliasing = aa, name = "SettingsPreviewRT" };
            _rt.Create();
            _cam.targetTexture = _rt; _img.texture = _rt;
        }
        _rt.filterMode = q == 0 ? FilterMode.Point : FilterMode.Bilinear;

        // touch buttons: same opacities as the in-race overlay
        float a = new[] { 0.45f, 0.82f, 1f }[Mathf.Clamp(op, 0, 2)];
        for (int i = 0; i < 4; i++)
        {
            _btns[i].color = new Color(0.08f, 0.05f, 0.14f, 0.55f * a);
            _btnIc[i].color = new Color(1f, 1f, 1f, a);
        }

        // texts + your colour
        _title.text = L("prev.title"); _live.text = "• " + L("prev.live"); _hint.text = L("prev.hint");
        _chip.text = "#5  " + L("prev.chip");
        _you.text = ProfilePanel.Nick.ToUpperInvariant();
        _you.color = SWATCH[Mathf.Clamp(col, 0, SWATCH.Length - 1)];
    }
}
