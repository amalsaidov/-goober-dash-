using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.UI;

/// KRIS 21:36: «ставить рейтинг карте и оставлять описание». 1–5 stars + optional comment + SEND, from the results
/// screen (one tab per map of the show) and from every card of the map picker. Sent as a plain POST (no secrets in the
/// client) to the ntfy topic the orchestrator archives; a local copy lives in PlayerPrefs (the picker shows your stars).
/// Failed sends are queued and retried on the next send / next launch.
public class MapRating : MonoBehaviour
{
    const string URL = "https://ntfy.sh/sakura-rate-6449285060da2225";
    const string QKEY = "rate_queue";
    static MapRating _inst;
    public static bool IsOpen => _inst != null && _inst._modal != null && _inst._modal.activeSelf;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern string SR_Ver();
#else
    static string SR_Ver() => Application.isEditor ? "editor" : Application.version;
#endif

    static string Key(string map) => (map ?? "").Replace(" ", "").ToLowerInvariant();
    public static int Stars(string map) => PlayerPrefs.GetInt("rate_s_" + Key(map), 0);
    static string Comment(string map) => PlayerPrefs.GetString("rate_c_" + Key(map), "");
    static string L(string en, string ru) => LobbyV2.L(en, ru);
    static readonly Color Gold = new Color(1f, 0.82f, 0.25f), Off = new Color(1f, 1f, 1f, 0.20f);
    static readonly string[] WORD_RU = { "", "Плохо", "Так себе", "Нормально", "Хорошо", "Отлично!" };
    static readonly string[] WORD_EN = { "", "Bad", "Meh", "OK", "Good", "Great!" };

    static MapRating Inst
    {
        get
        {
            if (_inst != null) return _inst;
            var go = new GameObject("MapRating", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);
            var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 950;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            _inst = go.AddComponent<MapRating>();
            return _inst;
        }
    }

    void Start() { StartCoroutine(Flush(null)); }

    // ── small helpers ────────────────────────────────────────────────────────────────────────────
    static GameObject UI(string n, Transform p, params Type[] t)
    {
        var l = new List<Type> { typeof(RectTransform) }; l.AddRange(t);
        var g = new GameObject(n, l.ToArray()); g.transform.SetParent(p, false); return g;
    }
    static RectTransform Place(GameObject g, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = anchor; r.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos; r.sizeDelta = size; return r;
    }
    static Text Txt(Transform p, string s, int size, Color c, TextAnchor a, Vector2 pos, Vector2 box, Vector2? anchor = null, Vector2? pivot = null)
    {
        var t = UI("T", p, typeof(Text)).GetComponent<Text>();
        t.font = UIKit.Font(); t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = false;
        Place(t.gameObject, anchor ?? new Vector2(0.5f, 0.5f), pos, box, pivot);
        return t;
    }
    static Texture2D _star, _fill;
    /// solid 5-point star (the kit icon is an outline): ray-cast polygon test, 4x4 supersampled edges
    static Texture2D FillStar()
    {
        if (_fill != null) return _fill;
        const int N = 128; var pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float r = i % 2 == 0 ? 0.47f : 0.205f, a = Mathf.PI / 2f + i * Mathf.PI / 5f;
            pts[i] = new Vector2(0.5f + r * Mathf.Cos(a), 0.52f + r * Mathf.Sin(a));
        }
        bool In(float x, float y)
        {
            bool c = false;
            for (int i = 0, j = 9; i < 10; j = i++)
                if ((pts[i].y > y) != (pts[j].y > y) && x < (pts[j].x - pts[i].x) * (y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) c = !c;
            return c;
        }
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            int n = 0;
            for (int sy = 0; sy < 4; sy++) for (int sx = 0; sx < 4; sx++) if (In((x + (sx + 0.5f) / 4f) / N, (y + (sy + 0.5f) / 4f) / N)) n++;
            px[y * N + x] = new Color32(255, 255, 255, (byte)(n * 255 / 16));
        }
        _fill = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        _fill.SetPixels32(px); _fill.Apply(false, true);
        return _fill;
    }
    static void SetOn(RawImage ri, bool on)
    {
        if (ri == null) return;
        if (_star == null) _star = Resources.Load<Texture2D>("UI2/ic_star");
        ri.texture = on ? FillStar() : _star; ri.color = on ? Gold : Off;
    }
    static RawImage Star(Transform p, Vector2 anchor, Vector2 pos, float size, bool on)
    {
        var ri = UI("Star", p, typeof(RawImage)).GetComponent<RawImage>(); SetOn(ri, on); ri.raycastTarget = false;
        Place(ri.gameObject, anchor, pos, new Vector2(size, size));
        return ri;
    }
    static Button Btn(Transform p, string label, bool primary, Vector2 pos, Vector2 size, Action onClick, int fs = 34)
    {
        var g = UI("Btn_" + label, p, typeof(Image), typeof(Button));
        Place(g, new Vector2(0.5f, 0.5f), pos, size);
        var t = Txt(g.transform, label, fs, Color.white, TextAnchor.MiddleCenter, Vector2.zero, size);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIKit.StyleButton(g, primary);
        var b = g.GetComponent<Button>(); b.onClick.AddListener(() => { Sfx.Play("click", 0.7f); onClick(); });
        return b;
    }

    // ── live star rows (results chip + picker cards) refresh after a send ──────────────────────
    class Row { public string map; public RawImage[] stars; public Text label; public bool chip; }
    static readonly List<Row> _rows = new List<Row>();
    static void Refresh()
    {
        _rows.RemoveAll(r => r.label == null);
        foreach (var r in _rows)
        {
            int s = Stars(r.map);
            for (int i = 0; i < r.stars.Length; i++) SetOn(r.stars[i], i < s);
            if (r.chip) r.label.text = s > 0 ? L("YOUR RATING", "ТВОЯ ОЦЕНКА") : L("RATE THIS MAP", "ОЦЕНИ КАРТУ");
            else r.label.text = s > 0 ? L("CHANGE", "ИЗМЕНИТЬ") : L("RATE", "ОЦЕНИТЬ");
        }
    }

    /// Results screen: compact card «ОЦЕНИ КАРТУ · <map> · ☆☆☆☆☆». maps = the show's maps (last = the one just raced).
    public static void Chip(Transform parent, Vector2 pos, List<string> maps)
    {
        if (parent == null || maps == null || maps.Count == 0) return;
        string map = maps[maps.Count - 1];
        if (Inst == null) return;   // creates the sheet canvas → retries queued ratings
        var card = UI("RateChip", parent, typeof(Image), typeof(Button));
        Place(card, new Vector2(0.5f, 0.5f), pos, new Vector2(640, 108));
        UIKit.Rounded(card.GetComponent<Image>(), new Color(Gold.r, Gold.g, Gold.b, 0.55f));
        var fill = UIKit.Inset(card.transform, "Fill", new Color(0.075f, 0.08f, 0.10f, 1f), 3f);
        var btn = card.GetComponent<Button>(); btn.targetGraphic = fill; btn.transition = Selectable.Transition.None;
        var lab = Txt(card.transform, "", 21, UIKit.Muted, TextAnchor.MiddleLeft, new Vector2(26, -14), new Vector2(330, 30), new Vector2(0, 1), new Vector2(0, 1));
        lab.horizontalOverflow = HorizontalWrapMode.Overflow;
        var nm = Txt(card.transform, RoundPath.MapTitle(map).ToUpperInvariant() + (maps.Count > 1 ? $"  +{maps.Count - 1}" : ""), 30, UIKit.Cream,
                     TextAnchor.MiddleLeft, new Vector2(26, 16), new Vector2(304, 40), new Vector2(0, 0), new Vector2(0, 0));
        nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 16; nm.resizeTextMaxSize = 30; nm.horizontalOverflow = HorizontalWrapMode.Wrap; nm.verticalOverflow = VerticalWrapMode.Truncate;   // one line, shrinks to fit
        var stars = new RawImage[5]; int have = Stars(map);
        for (int i = 0; i < 5; i++)
        {
            int k = i + 1;
            var hit = UI("S" + k, card.transform, typeof(Image), typeof(Button));
            Place(hit, new Vector2(1, 0.5f), new Vector2(-30 - (4 - i) * 56 - 26, 0), new Vector2(56, 96));
            hit.GetComponent<Image>().color = new Color(1, 1, 1, 0.001f);
            stars[i] = Star(hit.transform, new Vector2(0.5f, 0.5f), Vector2.zero, 50, i < have);
            hit.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click", 0.7f); Open(maps, maps.Count - 1, k, "results"); });
        }
        btn.onClick.AddListener(() => { Sfx.Play("click", 0.7f); Open(maps, maps.Count - 1, 0, "results"); });
        _rows.Add(new Row { map = map, stars = stars, label = lab, chip = true });
        Refresh();
    }

    /// Map picker card: small star row (your last stars) + «ОЦЕНИТЬ»; tap = rating sheet (the card itself still plays).
    public static void CardRow(Transform card, string map, Vector2 topLeft, float width)
    {
        if (card == null || string.IsNullOrEmpty(map)) return;
        var row = UI("RateRow", card, typeof(Image), typeof(Button));
        Place(row, new Vector2(0, 1), topLeft, new Vector2(width, 44), new Vector2(0, 1));
        UIKit.Rounded(row.GetComponent<Image>(), new Color(1f, 1f, 1f, 0.06f));
        var stars = new RawImage[5]; int have = Stars(map);
        for (int i = 0; i < 5; i++) stars[i] = Star(row.transform, new Vector2(0, 0.5f), new Vector2(26 + i * 36, 0), 30, i < have);
        var lab = Txt(row.transform, "", 22, Gold, TextAnchor.MiddleRight, new Vector2(-16, 0), new Vector2(160, 40), new Vector2(1, 0.5f), new Vector2(1, 0.5f));
        lab.horizontalOverflow = HorizontalWrapMode.Overflow;
        row.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click", 0.7f); Open(new List<string> { map }, 0, 0, "picker"); });
        _rows.Add(new Row { map = map, stars = stars, label = lab });
        Refresh();
    }

    // ── the sheet ─────────────────────────────────────────────────────────────────────────────
    GameObject _modal; RectTransform _tabs; Text _title, _word, _status; RawImage[] _big = new RawImage[5];
    InputField _input; Button _send; List<string> _maps; int _sel, _stars; string _from = ""; bool _sending;

    public static void Open(List<string> maps, int sel, int stars, string from)
    {
        var m = Inst;
        if (m._modal == null) m.Build();
        m._maps = new List<string>(maps); m._from = from ?? "";
        m._modal.SetActive(true);
        m.Select(Mathf.Clamp(sel, 0, maps.Count - 1));
        if (stars > 0) m.SetStars(stars);
        Debug.Log($"[Rate] open {m._maps[m._sel]} from {from}");
    }

    void Build()
    {
        _modal = UI("Sheet", transform, typeof(Image), typeof(Button));
        var mr = (RectTransform)_modal.transform; mr.anchorMin = Vector2.zero; mr.anchorMax = Vector2.one; mr.offsetMin = mr.offsetMax = Vector2.zero;
        _modal.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.04f, 0.82f);
        _modal.GetComponent<Button>().transition = Selectable.Transition.None;   // blocks taps to the screen behind

        var card = UI("Card", _modal.transform, typeof(Image));
        Place(card, new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1160, 820));
        UIKit.Rounded(card.GetComponent<Image>(), new Color(Gold.r, Gold.g, Gold.b, 0.6f));
        UIKit.Inset(card.transform, "Fill", new Color(0.075f, 0.08f, 0.11f, 1f), 4f);
        var c = card.transform;

        var head = Txt(c, L("RATE THE MAP", "ОЦЕНИ КАРТУ"), 30, UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(0, 360), new Vector2(1000, 40));
        head.horizontalOverflow = HorizontalWrapMode.Overflow;
        var tabs = UI("Tabs", c); _tabs = Place(tabs, new Vector2(0.5f, 0.5f), new Vector2(0, 300), new Vector2(1080, 56));
        _title = Txt(c, "", 60, UIKit.Cream, TextAnchor.MiddleCenter, new Vector2(0, 228), new Vector2(1080, 80));
        UIKit.Title(_title); _title.resizeTextForBestFit = true; _title.resizeTextMinSize = 30; _title.resizeTextMaxSize = 60;

        for (int i = 0; i < 5; i++)
        {
            int k = i + 1;
            var hit = UI("Big" + k, c, typeof(Image), typeof(Button));
            Place(hit, new Vector2(0.5f, 0.5f), new Vector2((i - 2) * 150, 100), new Vector2(140, 140));
            hit.GetComponent<Image>().color = new Color(1, 1, 1, 0.001f);
            _big[i] = Star(hit.transform, new Vector2(0.5f, 0.5f), Vector2.zero, 118, false);
            hit.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("coin", 0.5f); SetStars(k); });
        }
        _word = Txt(c, "", 32, Gold, TextAnchor.MiddleCenter, new Vector2(0, 8), new Vector2(800, 44));

        var box = UI("Comment", c, typeof(Image), typeof(InputField));
        Place(box, new Vector2(0.5f, 0.5f), new Vector2(0, -122), new Vector2(1000, 180));
        UIKit.Rounded(box.GetComponent<Image>(), new Color(1f, 1f, 1f, 0.07f));
        var it = Txt(box.transform, "", 30, UIKit.Cream, TextAnchor.UpperLeft, Vector2.zero, Vector2.zero);
        var itr = (RectTransform)it.transform; itr.anchorMin = Vector2.zero; itr.anchorMax = Vector2.one; itr.offsetMin = new Vector2(24, 16); itr.offsetMax = new Vector2(-24, -16);
        it.verticalOverflow = VerticalWrapMode.Truncate;
        var ph = Txt(box.transform, L("What should I fix or keep? (optional)", "Что починить или оставить? (необязательно)"), 30, new Color(1f, 1f, 1f, 0.35f), TextAnchor.UpperLeft, Vector2.zero, Vector2.zero);
        var phr = (RectTransform)ph.transform; phr.anchorMin = Vector2.zero; phr.anchorMax = Vector2.one; phr.offsetMin = new Vector2(24, 16); phr.offsetMax = new Vector2(-24, -16);
        ph.fontStyle = FontStyle.Italic;
        _input = box.GetComponent<InputField>(); _input.textComponent = it; _input.placeholder = ph; _input.characterLimit = 500;
        _input.lineType = InputField.LineType.MultiLineNewline; _input.targetGraphic = box.GetComponent<Image>();

        _status = Txt(c, "", 28, UIKit.Muted, TextAnchor.MiddleCenter, new Vector2(0, -244), new Vector2(1000, 40));
        Btn(c, L("CANCEL", "ОТМЕНА"), false, new Vector2(-250, -330), new Vector2(380, 96), Close);
        _send = Btn(c, L("SEND", "ОТПРАВИТЬ"), true, new Vector2(250, -330), new Vector2(380, 96), Send);
    }

    void Select(int i)
    {
        _sel = i; string map = _maps[i];
        _title.text = RoundPath.MapTitle(map).ToUpperInvariant();
        _input.text = Comment(map);
        _status.text = ""; _sending = false;
        SetStars(Stars(map));
        // tabs = the maps of this show (only when there is more than one)
        for (int k = _tabs.childCount - 1; k >= 0; k--) Destroy(_tabs.GetChild(k).gameObject);
        if (_maps.Count > 1)
        {
            float w = Mathf.Min(420f, 1080f / _maps.Count - 12f);
            for (int k = 0; k < _maps.Count; k++)
            {
                int kk = k; bool on = k == i;
                var t = UI("Tab" + k, _tabs, typeof(Image), typeof(Button));
                Place(t, new Vector2(0.5f, 0.5f), new Vector2((k - (_maps.Count - 1) / 2f) * (w + 12f), 0), new Vector2(w, 58));
                UIKit.Rounded(t.GetComponent<Image>(), on ? Gold : new Color(1f, 1f, 1f, 0.10f));
                string nm = RoundPath.MapTitle(_maps[k]);
                int st = Stars(_maps[k]);
                var tt = Txt(t.transform, nm + (st > 0 ? "  " + st + "/5" : ""), 28, on ? UIKit.Ink : UIKit.Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(w - 24, 50));
                tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 18; tt.resizeTextMaxSize = 28; tt.verticalOverflow = VerticalWrapMode.Truncate;
                t.GetComponent<Button>().onClick.AddListener(() => { Sfx.Play("click", 0.6f); Select(kk); });
            }
        }
    }

    void SetStars(int s)
    {
        _stars = Mathf.Clamp(s, 0, 5);
        for (int i = 0; i < 5; i++) SetOn(_big[i], i < _stars);
        _word.text = _stars > 0 ? (LobbyV2.Ru ? WORD_RU : WORD_EN)[_stars] : L("Tap a star", "Нажми на звезду");
        _word.color = _stars > 0 ? Gold : UIKit.Muted;
        _send.interactable = _stars > 0 && !_sending;
    }

    void Close() { if (_modal != null) _modal.SetActive(false); }

    void Update()
    {
        if (!IsOpen) return;
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
    }

    static string Esc(string s)
    {
        var b = new StringBuilder();
        foreach (char ch in s ?? "")
        {
            switch (ch)
            {
                case '"': b.Append("\\\""); break;
                case '\\': b.Append("\\\\"); break;
                case '\n': b.Append("\\n"); break;
                case '\r': break;
                case '\t': b.Append("\\t"); break;
                default: if (ch < 0x20) b.Append("\\u").Append(((int)ch).ToString("x4")); else b.Append(ch); break;
            }
        }
        return b.ToString();
    }
    static string TrialId(string map)
    {
        foreach (var id in DefaultLevels.PICKER) { var lv = DefaultLevels.Trial(id); if (lv != null && lv.name == map) return id; }
        foreach (var id in new[] { "A", "B", "K", "D", "G" }) { var lv = DefaultLevels.Trial(id); if (lv != null && lv.name == map) return id; }
        return "";
    }

    void Send()
    {
        if (_stars <= 0 || _sending) return;
        string map = _maps[_sel], text = (_input.text ?? "").Trim();
        PlayerPrefs.SetInt("rate_s_" + Key(map), _stars);
        PlayerPrefs.SetString("rate_c_" + Key(map), text);
        PlayerPrefs.Save();
        string ver = ""; try { ver = SR_Ver() ?? ""; } catch (Exception) { }
        string json = "{\"map\":\"" + Esc(map) + "\",\"id\":\"" + TrialId(map) + "\",\"stars\":" + _stars + ",\"text\":\"" + Esc(text) +
                      "\",\"ver\":\"" + Esc(ver) + "\",\"t\":" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() + ",\"from\":\"" + _from +
                      "\",\"lang\":\"" + (LobbyV2.Ru ? "ru" : "en") + "\",\"nick\":\"" + Esc(PlayerPrefs.GetString("AutoNick", PlayerPrefs.GetString("PlayerNickname", ""))) + "\"}";
        Debug.Log($"[Rate] send {map} {_stars}* text={text.Length} body={json}");
        _sending = true; _send.interactable = false;
        _status.color = UIKit.Muted; _status.text = L("Sending…", "Отправляю…");
        Refresh();
        StartCoroutine(Flush(json));
    }

    /// sends the queue (+ json if given); keeps whatever failed
    IEnumerator Flush(string json)
    {
        var q = new List<string>();
        foreach (var l in PlayerPrefs.GetString(QKEY, "").Split('\n')) if (l.Length > 2) q.Add(l);
        if (json != null) q.Add(json);
        if (q.Count == 0) yield break;
        var failed = new List<string>(); bool mineOk = json == null;
        foreach (var body in q)
        {
            bool ok = false;
            using (var rq = new UnityWebRequest(URL, "POST"))
            {
                rq.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)) { contentType = "text/plain" };
                rq.downloadHandler = new DownloadHandlerBuffer();
                rq.timeout = 15;
                yield return rq.SendWebRequest();
                ok = rq.result == UnityWebRequest.Result.Success;
                if (!ok) Debug.LogWarning("[Rate] post failed: " + rq.error);
            }
            if (!ok) failed.Add(body); else if (body == json) mineOk = true;
        }
        PlayerPrefs.SetString(QKEY, string.Join("\n", failed.GetRange(Mathf.Max(0, failed.Count - 30), Mathf.Min(30, failed.Count))));
        PlayerPrefs.Save();
        if (json == null) yield break;
        Debug.Log("[Rate] sent ok=" + mineOk);
        _sending = false;
        if (_status != null)
        {
            _status.color = mineOk ? new Color(0.45f, 0.9f, 0.55f) : Gold;
            _status.text = mineOk ? L("Thanks, sent!", "Спасибо, отправлено!") : L("Saved — will send when online", "Сохранено — отправлю, когда будет сеть");
        }
        if (_send != null) _send.interactable = _stars > 0;
        yield return new WaitForSecondsRealtime(1.1f);
        if (_maps != null && _maps.Count > 1 && IsOpen)
        {   // more maps in this show → jump to the next unrated one, else close
            int next = -1;
            for (int k = 1; k < _maps.Count && next < 0; k++) { int j = (_sel + k) % _maps.Count; if (Stars(_maps[j]) == 0) next = j; }
            if (next >= 0) { Select(next); yield break; }
        }
        Close();
    }
}
