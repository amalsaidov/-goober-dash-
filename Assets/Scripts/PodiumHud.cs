using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// E2: winner podium at the end of a match — top 3 on gold / silver / bronze blocks (winner in the victory pose,
/// hopping), sakura-petal confetti, then the result card (menu / rematch). Tap to skip after a moment.
public class PodiumHud : MonoBehaviour
{
    static PodiumHud _inst;
    GameObject _root;
    bool _skip;
    readonly List<(RectTransform rt, Vector2 v, float spin, float ph)> _petals = new List<(RectTransform, Vector2, float, float)>();
    RectTransform _winner; Vector2 _winnerBase;
    static Sprite _petal;
    const float SHOW = 6f;
    // U34: «Сохранить кадр»
    GameObject _saveBtn, _logo; Text _hint, _toast; bool _saving; float _toastT, _hold;
    public static bool HoldForShot;   // ?screen=podium review aid: podium stays until tapped
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int SB_SavePng(byte[] data, int len, string name);
#endif

    static readonly Color Gold = new Color(1f, 0.80f, 0.24f), Silver = new Color(0.82f, 0.86f, 0.95f), Bronze = new Color(0.86f, 0.54f, 0.30f);

    public static void Close()
    {
        RacerCard.Close();
        if (_inst != null && _inst._root != null) Destroy(_inst._root);
        if (_inst != null) { _inst._petals.Clear(); _inst._winner = null; }
    }

    /// ?screen=podium review aid (runs on RaceManager — the lobby that parsed the link is disabled by then)
    public static IEnumerator Demo(float wait)
    {
        yield return new WaitForSecondsRealtime(wait);
        if (RaceManager.Instance == null) yield break;
        var list = new List<RacePlayer>(RaceManager.Instance.GetActivePlayers());
        int hi = list.FindIndex(rp => rp != null && rp.isHuman);
        if (hi > 1) { var hp = list[hi]; list.RemoveAt(hi); list.Insert(1, hp); }
        HoldForShot = true;
        Debug.Log("[Podium] demo n=" + list.Count);
        yield return Run(list);
    }

    public static IEnumerator Run(List<RacePlayer> ranking)
    {
        var ui = UIManager.Instance;
        if (ui == null || ui.hudRoot == null || ranking == null || ranking.Count == 0) yield break;
        if (_inst == null) _inst = ui.gameObject.AddComponent<PodiumHud>();
        Close();
        ui.HideHUD();
        ui.HideMessage();
        _inst.Build(ui, ranking);
        if (MusicBox.I != null && Sfx.MusicOn) MusicBox.Jingle(); else Sfx.Play("finish");   // KRIS 19:5x: library win fanfare
        float t = 0f;
        _inst._skip = false;
        _inst._hold = 0f; _inst._saving = false;
        while ((t < SHOW || HoldForShot) && !(_inst._skip && t > 1.4f))
        {   // U11: an open card holds the podium; U34: so does saving the frame (+ a moment to read the toast)
            if (RacerCard.IsOpen || _inst._saving) _inst._skip = false;
            else if (_inst._hold > 0f) { _inst._hold -= Time.unscaledDeltaTime; _inst._skip = false; }
            else t += Time.unscaledDeltaTime;
            yield return null;
        }
        HoldForShot = false;
        Close();
    }

    void Build(UIManager ui, List<RacePlayer> ranking)
    {
        var parent = ui.hudRoot.transform.parent;
        _root = new GameObject("Podium", typeof(RectTransform), typeof(Image), typeof(Button));
        var rrt = (RectTransform)_root.transform; rrt.SetParent(parent, false); rrt.SetAsLastSibling();
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
        var scrim = _root.GetComponent<Image>(); scrim.color = new Color(0.04f, 0.02f, 0.09f, 0.80f);
        var btn = _root.GetComponent<Button>(); btn.transition = Selectable.Transition.None; btn.onClick.AddListener(() => _skip = true);

        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        var w = ranking[0];
        string wn = w == null ? "" : w.isHuman ? (ru ? "ТЫ" : "YOU") : PlayerNameTag.NameOf(w.transform);
        Label(rrt, ru ? "ПОБЕДИТЕЛЬ!" : "WINNER!", 92, Gold, new Vector2(0, 410), new Vector2(1200, 120));
        Label(rrt, wn, 52, w != null && w.isHuman ? UIKit.Pink : Color.white, new Vector2(0, 325), new Vector2(1000, 70));
        if (w != null && w.isHuman) { var wt = Label(rrt, Customize.Title, 28, Gold, new Vector2(0, 278), new Vector2(1000, 36)); }   // U9

        // podium: 2nd left, 1st centre (tallest), 3rd right
        int[] order = { 1, 0, 2 };
        float[] xs = { -300f, 0f, 300f };
        float baseY = -400f;
        for (int k = 0; k < 3; k++)
        {
            int place = order[k];
            if (place >= ranking.Count || ranking[place] == null) continue;
            var p = ranking[place];
            float h = place == 0 ? 250f : place == 1 ? 175f : 120f;
            Color c = place == 0 ? Gold : place == 1 ? Silver : Bronze;
            var blk = new GameObject("Step" + (place + 1), typeof(RectTransform), typeof(Image));
            var brt = (RectTransform)blk.transform; brt.SetParent(rrt, false);
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f); brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(xs[k], baseY); brt.sizeDelta = new Vector2(270f, h);
            UIKit.Rounded(blk.GetComponent<Image>(), c).raycastTarget = false;
            var top = UIKit.Inset(brt, "Face", Color.Lerp(c, Color.white, 0.18f), 10f);
            ((RectTransform)top.transform).offsetMin = new Vector2(10f, h - 34f);   // light top lip
            Label(brt, (place + 1).ToString(), place == 0 ? 120 : 96, new Color(0.18f, 0.09f, 0.03f, 0.85f), new Vector2(0, h * 0.5f - 6f), new Vector2(240, 140), new Vector2(0.5f, 0f));
            string nm = p.isHuman ? (ru ? "ТЫ" : "YOU") : PlayerNameTag.NameOf(p.transform);
            Label(rrt, nm, 34, p.isHuman ? UIKit.Pink : UIKit.Cream, new Vector2(xs[k], baseY - 34f), new Vector2(300, 50));
            if (p.isHuman)
            {   // U9: your title under your name
                var tt = Label(rrt, Customize.Title, 22, new Color(1f, 0.82f, 0.25f), new Vector2(xs[k], baseY - 66f), new Vector2(300, 30));
                while (tt.fontSize > 14 && tt.preferredWidth > 290f) tt.fontSize--;
            }
            {   // U11: tap the racer (name, step or hero) → mini card
                var tap = new GameObject("Tap" + (place + 1), typeof(RectTransform), typeof(Image), typeof(Button));
                var trt = (RectTransform)tap.transform; trt.SetParent(rrt, false);
                trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f); trt.pivot = new Vector2(0.5f, 0f);
                trt.anchoredPosition = new Vector2(xs[k], baseY - 64f); trt.sizeDelta = new Vector2(290f, h + 64f + (place == 0 ? 280f : 225f));
                tap.GetComponent<Image>().color = new Color(0, 0, 0, 0);
                var tb = tap.GetComponent<Button>(); tb.transition = Selectable.Transition.None; var pp = p;
                tb.onClick.AddListener(() => RacerCard.Show(pp));
            }

            // the hero standing on the step
            var cr = p.GetComponent<CharacterRunner>();
            var spr = cr != null ? cr.PodiumSprite(place == 0) : null;
            if (spr != null)
            {
                var hero = new GameObject("Hero" + (place + 1), typeof(RectTransform), typeof(Image));
                var hrt = (RectTransform)hero.transform; hrt.SetParent(rrt, false);
                hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.5f); hrt.pivot = new Vector2(0.5f, 0f);
                float sc = place == 0 ? 1.25f : 1.0f;
                hrt.sizeDelta = new Vector2(270f, 220f) * sc;
                hrt.anchoredPosition = new Vector2(xs[k], baseY + h - 6f);
                var im = hero.GetComponent<Image>(); im.sprite = spr; im.preserveAspect = true; im.raycastTarget = false;
                if (place == 0) { _winner = hrt; _winnerBase = hrt.anchoredPosition; }
            }
        }
        _hint = Label(rrt, ru ? "нажми, чтобы продолжить" : "tap to continue", 26, new Color(1, 1, 1, 0.55f), new Vector2(0, -505), new Vector2(800, 40));
        BuildShare(rrt, ru);

        // sakura confetti
        if (_petal == null) _petal = SakuraPetals.MakePetal();
        _petals.Clear();
        for (int i = 0; i < 70; i++) SpawnPetal(rrt, true);
    }

    // ── U34: save the podium as a PNG ─────────────────────────────────────────────────────────────
    void BuildShare(RectTransform rrt, bool ru)
    {
        // logo — only drawn into the saved frame (top-left), hidden on the live podium
        var ltex = Resources.Load<Texture2D>("UI/sakura_logo2");
        if (ltex != null)
        {
            _logo = new GameObject("ShotLogo", typeof(RectTransform), typeof(RawImage));
            var lrt = (RectTransform)_logo.transform; lrt.SetParent(rrt, false);
            lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(0f, 1f);
            lrt.anchoredPosition = new Vector2(44f, -34f); lrt.sizeDelta = new Vector2(340f, 340f * ltex.height / ltex.width);
            var raw = _logo.GetComponent<RawImage>(); raw.texture = ltex; raw.raycastTarget = false;
            _logo.SetActive(false);
        }
        // button bottom-right inside the safe area
        _saveBtn = new GameObject("SaveFrame", typeof(RectTransform), typeof(Image), typeof(Button));
        var brt = (RectTransform)_saveBtn.transform; brt.SetParent(rrt, false);
        brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1f, 0f);
        Vector2 inset = SafeInset(rrt);
        brt.anchoredPosition = new Vector2(-40f - inset.x, 36f + inset.y); brt.sizeDelta = new Vector2(360f, 88f);
        var lab = new GameObject("Label", typeof(RectTransform), typeof(Text));
        var lt = (RectTransform)lab.transform; lt.SetParent(brt, false);
        lt.anchorMin = Vector2.zero; lt.anchorMax = Vector2.one; lt.offsetMin = new Vector2(78f, 0f); lt.offsetMax = new Vector2(-16f, 0f);
        var tx = lab.GetComponent<Text>(); tx.text = ru ? "СОХРАНИТЬ КАДР" : "SAVE PHOTO"; tx.fontSize = 28; tx.alignment = TextAnchor.MiddleCenter;
        tx.raycastTarget = false; tx.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIKit.StyleButton(_saveBtn, false);
        tx.font = UIKit.Font(); while (tx.fontSize > 18 && tx.preferredWidth > 262f) tx.fontSize--;
        var ic = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
        var irt = (RectTransform)ic.transform; irt.SetParent(brt, false);
        irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f); irt.pivot = new Vector2(0.5f, 0.5f);
        irt.anchoredPosition = new Vector2(46f, 0f); irt.sizeDelta = new Vector2(46f, 46f);
        var ir = ic.GetComponent<RawImage>(); ir.texture = CameraIcon(); ir.color = UIKit.Cream; ir.raycastTarget = false;
        _saveBtn.GetComponent<Button>().onClick.AddListener(() => { if (!_saving) StartCoroutine(SaveFrame(ru)); });

        _toast = Label(rrt, "", 28, UIKit.Cream, Vector2.zero, new Vector2(360f, 40f));   // just above the button
        var tort = (RectTransform)_toast.transform; tort.anchorMin = tort.anchorMax = tort.pivot = new Vector2(1f, 0f);
        tort.anchoredPosition = brt.anchoredPosition + new Vector2(0f, 98f);
        _toast.enabled = false;
    }

    static Vector2 SafeInset(RectTransform canvasRt)
    {
        var sa = SafeArea.Rect; float k = Screen.width > 0 ? canvasRt.rect.width / Screen.width : 1f;
        return new Vector2(Mathf.Max(0f, Screen.width - sa.xMax) * k, Mathf.Max(0f, sa.yMin) * k);
    }

    static Texture2D _camIcon;
    static Texture2D CameraIcon()
    {   // small white camera glyph drawn in code (body + lens ring + viewfinder bump)
        if (_camIcon != null) return _camIcon;
        const int N = 64; var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f, a = 0f;
                // rounded body 6..58 x 10..48
                float dx = Mathf.Max(0f, Mathf.Max(12f - fx, fx - 52f)), dy = Mathf.Max(0f, Mathf.Max(16f - fy, fy - 42f));
                float body = Mathf.Sqrt(dx * dx + dy * dy) - 6f;
                // bump on top 20..36 x 48..54
                float bx = Mathf.Max(0f, Mathf.Max(22f - fx, fx - 36f)), by = Mathf.Max(0f, Mathf.Max(46f - fy, fy - 52f));
                float bump = Mathf.Sqrt(bx * bx + by * by) - 2f;
                float shape = Mathf.Min(body, bump);
                float lens = Vector2.Distance(new Vector2(fx, fy), new Vector2(32f, 29f));
                a = Mathf.Clamp01(0.5f - shape);
                a *= Mathf.Clamp01(lens - 11.5f) + Mathf.Clamp01(7.5f - lens);   // ring cut-out, dot inside
                px[y * N + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(a)));
            }
        _camIcon = new Texture2D(N, N, TextureFormat.RGBA32, false); _camIcon.SetPixels32(px); _camIcon.Apply(false, true);
        _camIcon.wrapMode = TextureWrapMode.Clamp;
        return _camIcon;
    }

    IEnumerator SaveFrame(bool ru)
    {
        _saving = true;
        _saveBtn.SetActive(false); if (_hint != null) _hint.enabled = false; if (_toast != null) _toast.enabled = false;
        if (_logo != null) _logo.SetActive(true);
        yield return null;                       // let the layout settle with the logo in
        yield return new WaitForEndOfFrame();
        bool ok = false;
        Texture2D tex = null;
        try
        {
            tex = ScreenCapture.CaptureScreenshotAsTexture();
            byte[] png = tex != null ? tex.EncodeToPNG() : null;
            if (png != null && png.Length > 0)
            {
                string name = "sakura_dash_" + System.DateTime.Now.ToString("yyyyMMdd_HHmm") + ".png";
#if UNITY_WEBGL && !UNITY_EDITOR
                ok = SB_SavePng(png, png.Length, name) == 1;
#else
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath, name), png); ok = true;
#endif
                Debug.Log("[Podium] saved frame " + tex.width + "x" + tex.height + " " + png.Length + " B ok=" + ok);
            }
        }
        catch (System.Exception e) { Debug.LogWarning("[Podium] save failed: " + e.Message); }
        if (tex != null) Destroy(tex);
        if (_root == null) { _saving = false; yield break; }
        if (_logo != null) _logo.SetActive(false);
        _saveBtn.SetActive(true); if (_hint != null) _hint.enabled = true;
        Sfx.Play(ok ? "coin" : "bonk");
        if (_toast != null)
        {
            _toast.text = ok ? (ru ? "Кадр сохранён" : "Photo saved") : (ru ? "Не получилось сохранить" : "Couldn't save");
            _toast.enabled = true; _toastT = 2.2f;
        }
        _hold = 2.2f;
        _saving = false;
    }

    void SpawnPetal(RectTransform parent, bool anywhere)
    {
        var go = new GameObject("Petal", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        float s = Random.Range(18f, 34f);
        rt.sizeDelta = new Vector2(s, s * 1.25f);
        rt.anchoredPosition = new Vector2(Random.Range(-1000f, 1000f), anywhere ? Random.Range(-200f, 700f) : 620f);
        var im = go.GetComponent<Image>(); im.sprite = _petal; im.raycastTarget = false;
        float r = Random.value;
        im.color = r < 0.55f ? new Color(1f, 0.824f, 0.227f) : r < 0.8f ? new Color(0.95f, 0.96f, 0.98f) : new Color(0.50f, 0.85f, 1f);
        rt.localEulerAngles = new Vector3(0, 0, Random.Range(0f, 360f));
        _petals.Add((rt, new Vector2(Random.Range(-40f, 40f), Random.Range(-260f, -140f)), Random.Range(-200f, 200f), Random.Range(0f, 6.3f)));
    }

    void Update()
    {
        if (_root == null) return;
        float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
        for (int i = 0; i < _petals.Count; i++)
        {
            var (rt, v, spin, ph) = _petals[i];
            if (rt == null) continue;
            var p = rt.anchoredPosition;
            p += new Vector2(v.x + Mathf.Sin(t * 2.2f + ph) * 70f, v.y) * dt;
            if (p.y < -620f) p = new Vector2(Random.Range(-1000f, 1000f), 620f);
            rt.anchoredPosition = p;
            rt.localEulerAngles += new Vector3(0, 0, spin * dt);
            float flip = Mathf.Abs(Mathf.Sin(t * 3f + ph));
            rt.localScale = new Vector3(0.35f + 0.65f * flip, 1f, 1f);   // tumbling petal
        }
        if (_toast != null && _toast.enabled && (_toastT -= dt) <= 0f) _toast.enabled = false;
        if (_winner != null)
        {   // victory hops
            float hop = Mathf.Abs(Mathf.Sin(t * 4.2f)) * 34f;
            _winner.anchoredPosition = _winnerBase + new Vector2(0, hop);
        }
    }

    static Text Label(RectTransform parent, string s, int size, Color c, Vector2 pos, Vector2 box, Vector2? pivot = null)
    {
        var go = new GameObject("T", typeof(RectTransform), typeof(Text), typeof(Outline));
        var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
        Vector2 a = pivot.HasValue ? pivot.Value : new Vector2(0.5f, 0.5f);
        rt.anchorMin = rt.anchorMax = a; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = box;
        var t = go.GetComponent<Text>(); t.font = UIKit.Font(); t.fontSize = size; t.color = c; t.text = s;
        t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        var o = go.GetComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.55f); o.effectDistance = new Vector2(2, -2);
        return t;
    }
}
