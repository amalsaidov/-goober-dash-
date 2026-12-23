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

    static readonly Color Gold = new Color(1f, 0.80f, 0.24f), Silver = new Color(0.82f, 0.86f, 0.95f), Bronze = new Color(0.86f, 0.54f, 0.30f);

    public static void Close()
    {
        RacerCard.Close();
        if (_inst != null && _inst._root != null) Destroy(_inst._root);
        if (_inst != null) { _inst._petals.Clear(); _inst._winner = null; }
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
        Sfx.Play("finish");
        float t = 0f;
        _inst._skip = false;
        while (t < SHOW && !(_inst._skip && t > 1.4f)) { if (!RacerCard.IsOpen) t += Time.unscaledDeltaTime; else _inst._skip = false; yield return null; }   // U11: a open card holds the podium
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
        var hint = Label(rrt, ru ? "нажми, чтобы продолжить" : "tap to continue", 26, new Color(1, 1, 1, 0.55f), new Vector2(0, -505), new Vector2(800, 40));

        // sakura confetti
        if (_petal == null) _petal = SakuraPetals.MakePetal();
        _petals.Clear();
        for (int i = 0; i < 70; i++) SpawnPetal(rrt, true);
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
        im.color = r < 0.55f ? new Color(1f, 0.70f, 0.82f) : r < 0.8f ? new Color(1f, 0.92f, 0.95f) : new Color(1f, 0.84f, 0.35f);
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
