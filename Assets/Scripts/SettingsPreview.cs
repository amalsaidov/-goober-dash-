using UnityEngine;
using UnityEngine.UI;

/// U42fix (Kris 09:55) — settings preview = a STATIC game frame, only on the picture tabs (Graphics, Accessibility).
/// The frame (Resources/UI/prev_frame.png, a real race shot) is drawn through Hidden/SakuraGrade, which applies what
/// the picture options would do in a race: quality (pixel size), colour-blind matrix (AccessFx.Matrix), B&W theme,
/// high contrast; petals show as a few petals over the frame. No camera, no running characters.
/// Wide screens: side pane; 4:3: small thumbnail in the header; very narrow or other tabs: hidden (content gets the width).
public class SettingsPreview : MonoBehaviour
{
    const float ASPECT = 680f / 360f;
    static readonly Vector2[] PETALS = {
        new Vector2(.08f,.82f), new Vector2(.27f,.64f), new Vector2(.46f,.90f), new Vector2(.63f,.58f), new Vector2(.81f,.78f),
        new Vector2(.93f,.40f), new Vector2(.15f,.30f), new Vector2(.36f,.20f), new Vector2(.55f,.36f), new Vector2(.72f,.14f),
        new Vector2(.88f,.62f), new Vector2(.04f,.52f), new Vector2(.42f,.48f), new Vector2(.67f,.86f) };

    // D5: content insets (the C3e kit header is taller and respects the safe area); Ver bumps force a re-layout
    public static float Left = 404f, Top = 140f, Right = 40f, ThumbX = 250f, ThumbY = -8f; public static int Ver;
    int _ver = -1;
    RectTransform _panel, _content, _pane, _imgRt;
    RawImage _img; Text _title, _hint;
    Image[] _petals;
    Material _mat, _petalMat;
    SettingsTabs _tabs;
    int _mode = -1, _tab = -1, _hash = int.MinValue; float _lastW = -1f, _lastH = -1f;

    void Awake()
    {
        _panel = (RectTransform)transform;
        _content = transform.Find("ST_Content") as RectTransform;
        _tabs = GetComponent<SettingsTabs>();
        BuildPane();
        var ob = transform.GetComponentsInChildren<Button>(true);
        foreach (var b in ob) if (b.name == "ST_OpenProfile") b.onClick.AddListener(OpenProfile);
    }

    void OnEnable()
    {
        _hash = int.MinValue; _mode = -1;
        var nick = transform.GetComponentsInChildren<Text>(true);
        bool inRace = UIManager.Instance != null && UIManager.Instance.hudRoot != null && UIManager.Instance.hudRoot.activeInHierarchy;
        foreach (var t in nick)
        {
            if (t.name == "ST_NickVal") t.text = ProfilePanel.Nick;
            if (t.name == "ST_OpenProfile_Lbl") t.transform.parent.gameObject.SetActive(!inRace);
        }
    }

    void OnDestroy()
    {
        if (_mat) Destroy(_mat);
        if (_petalMat) Destroy(_petalMat);
    }

    void OpenProfile()
    {
        MainMenuManager.Instance?.OnSettingsBack();
        ProfilePanel.Show(0);
    }

    static string L(string k) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(k) : LocalizationManager.Default(k);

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
        var trt = _title.rectTransform; trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0, 1); trt.anchoredPosition = new Vector2(22, -12); trt.sizeDelta = new Vector2(400, 40);

        var sh = Shader.Find("Hidden/SakuraGrade");
        if (sh != null) { _mat = new Material(sh); _petalMat = new Material(sh); }

        var ig = new GameObject("ST_PreviewImg", typeof(RectTransform), typeof(RawImage));
        ig.transform.SetParent(pane.transform, false);
        _img = ig.GetComponent<RawImage>(); _img.raycastTarget = false; _img.color = Color.white;
        _img.texture = Resources.Load<Texture2D>("UI/prev_frame");
        if (_mat) _img.material = _mat;
        _imgRt = (RectTransform)ig.transform;
        _imgRt.anchorMin = _imgRt.anchorMax = _imgRt.pivot = new Vector2(0.5f, 1f);

        // a thin dark frame line around the picture
        var ol = ig.AddComponent<Outline>(); ol.effectColor = new Color(0, 0, 0, 0.55f); ol.effectDistance = new Vector2(2, -2);

        _petals = new Image[PETALS.Length];
        for (int i = 0; i < PETALS.Length; i++)
        {
            var g = new GameObject("Petal" + i, typeof(RectTransform), typeof(Image)); g.transform.SetParent(ig.transform, false);
            var im = g.GetComponent<Image>(); im.sprite = UIKit.Round(); im.type = Image.Type.Sliced; im.raycastTarget = false;
            im.color = new Color(1f, 0.72f, 0.84f, 0.92f);
            if (_petalMat) im.material = _petalMat;
            var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = PETALS[i]; r.localRotation = Quaternion.Euler(0, 0, 25f + i * 47f);
            _petals[i] = im;
        }

        _hint = Txt(pane.transform, L("prev.hint"), 22, UIKit.Muted, TextAnchor.UpperCenter);
        _hint.horizontalOverflow = HorizontalWrapMode.Wrap;
        var hrt = _hint.rectTransform; hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 1f);
    }

    static bool PictureTab(int t) => t == 2 || t == 4;   // Graphics, Accessibility

    void Layout()
    {
        float W = _panel.rect.width, H = _panel.rect.height;
        int tab = _tabs != null ? _tabs.Current : 2;
        int mode = !PictureTab(tab) ? 3 : (W >= 1700f ? 0 : (W >= 1000f ? 1 : 2));
        if (mode == _mode && Mathf.Abs(W - _lastW) < 1f && Mathf.Abs(H - _lastH) < 1f && _ver == Ver) return;
        _ver = Ver; _mode = mode; _lastW = W; _lastH = H;
        bool show = mode == 0 || mode == 1;
        _pane.gameObject.SetActive(show);
        float imgW, imgH;
        if (mode == 0)
        {
            float pw = Mathf.Clamp((W - Left - Right) * 0.36f, 440f, 660f);
            if (_content) _content.offsetMax = new Vector2(-(Right + pw + 20f), -Top);
            imgW = pw - 36f; imgH = imgW / ASPECT;
            _pane.anchorMin = _pane.anchorMax = _pane.pivot = new Vector2(1, 1);
            _pane.sizeDelta = new Vector2(pw, 64f + imgH + 96f); _pane.anchoredPosition = new Vector2(-Right, -Top);
            _imgRt.anchoredPosition = new Vector2(0, -64f);
            _title.enabled = _hint.enabled = true;
            var hrt = _hint.rectTransform; hrt.sizeDelta = new Vector2(imgW - 10f, 70f); hrt.anchoredPosition = new Vector2(0, -64f - imgH - 18f);
        }
        else
        {
            if (_content) _content.offsetMax = new Vector2(-Right, -Top);
            imgW = 222f; imgH = imgW / ASPECT;
            _pane.anchorMin = _pane.anchorMax = _pane.pivot = new Vector2(0, 1);
            _pane.sizeDelta = new Vector2(imgW + 14f, imgH + 14f); _pane.anchoredPosition = new Vector2(ThumbX, ThumbY);
            _imgRt.anchoredPosition = new Vector2(0, -7f);
            _title.enabled = _hint.enabled = false;
        }
        _imgRt.sizeDelta = new Vector2(imgW, imgH);
        float ps = Mathf.Max(6f, imgW * 0.026f);
        foreach (var p in _petals) p.rectTransform.sizeDelta = new Vector2(ps * 1.6f, ps);
        _hash = int.MinValue;
    }

    void LateUpdate()
    {
        Layout();
        if (_mode != 0 && _mode != 1) return;
        ApplySettingsIfChanged();
    }

    // ── settings → graded still (checked every frame, applied the same frame) ─────
    void ApplySettingsIfChanged()
    {
        var gs = GameSettings.Instance;
        int theme = gs != null ? gs.worldTheme : 0, q = gs != null ? gs.qualityLevel : 2, pet = gs != null ? gs.petals : 1;
        int lang = LocalizationManager.Instance != null ? (int)LocalizationManager.Instance.Current : 0;
        int st = Opts.Get("g_style"), br = Opts.Get("g_bright"), sa = Opts.Get("g_sat"), co = Opts.Get("g_con"), res = Opts.Get("g_res"), bl = Opts.Get("g_bloom");
        int h = theme | q << 2 | pet << 5 | lang << 8 | _mode << 10;
        h = h * 31 + AccessFx.Mode * 8 + Mathf.RoundToInt(AccessFx.Strength * 4f) + (AccessFx.HighContrast ? 100 : 0);
        h = h * 31 + st + br * 4 + sa * 64 + co * 1024 + res * 16384 + bl * 131072;
        if (h == _hash) return;
        _hash = h;

        bool bw = theme == 1, hc = AccessFx.HighContrast;
        // S1 picture options: style + brightness / saturation / contrast (same numbers the race grading uses)
        Opts.StyleParams(st, out float ss, out float sc, out float sb, out Color tint);
        float bright = (0.5f + 0.1f * br) * sb * (hc ? 0.9f : 1f) * (bl == 1 ? 1.05f : 1f);
        float sat = 0.1f * sa * ss, con = (0.5f + 0.1f * co) * sc * (hc ? 1.22f : 1f);
        var m = AccessFx.Mode != 0 ? AccessFx.Matrix : Matrix4x4.identity;
        foreach (var mat in new[] { _mat, _petalMat })
        {
            if (mat == null) continue;
            mat.SetVector("_MR", new Vector4(m.m00, m.m01, m.m02, 0) * tint.r);
            mat.SetVector("_MG", new Vector4(m.m10, m.m11, m.m12, 0) * tint.g);
            mat.SetVector("_MB", new Vector4(m.m20, m.m21, m.m22, 0) * tint.b);
            mat.SetFloat("_Gray", bw ? 1f : 0f);
            mat.SetFloat("_Contrast", con);
            mat.SetFloat("_Bright", bright);
            mat.SetFloat("_Sat", sat);
            mat.SetVector("_Pix", Vector4.zero);
        }
        // render resolution below 100 % → bigger pixels here
        if (_mat != null && _img.texture != null)
        {
            float k = res >= 5 ? 0f : (0.5f + 0.1f * res) * 0.62f;
            _mat.SetVector("_Pix", k > 0f ? new Vector4(_img.texture.width * k, _img.texture.height * k, 0, 0) : Vector4.zero);
        }
        if (_img.texture != null) _img.texture.filterMode = res <= 1 ? FilterMode.Point : FilterMode.Bilinear;

        // petals Off / Light / Full
        int np = pet == 0 ? 0 : (pet == 1 ? 5 : _petals.Length);
        for (int i = 0; i < _petals.Length; i++) _petals[i].enabled = i < np;

        _title.text = L("prev.title"); _hint.text = L("prev.hint");
        // force the RawImage to pick up the changed material values
        _img.SetMaterialDirty();
        foreach (var p in _petals) p.SetMaterialDirty();
    }
}
