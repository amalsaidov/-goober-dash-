using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// U17 + U18 (lobby). The C3e lobby background is a pre-rendered festival run (heroes baked in), so the hero switch lives in
/// a kit card under the event/pass banners: ‹ [portrait] ТВОЙ ГЕРОЙ · NAME › — arrows or a horizontal swipe on the card cycle
/// the heroes (CharacterRunner.PlayerChoice, saved), the portrait + name crossfade with a short slide (no flip / mirror ever),
/// a tap on the middle opens the hero screen. Every few seconds the portrait does a small breath/nod (idle variant).
/// U18: foreground petal drift over the video tied to Settings › Petals (Off / Light 6 / Full 14), with ±8 px parallax opposite
/// to the video's (LobbyVideo); Reduce motion = no petals, no idle nod. Cost: ≤14 Images moved per frame, no allocations.
public partial class LobbyV2
{
    RectTransform _hc, _hcContent; CanvasGroup _hcCg; RawImage _hcAva; Text _hcName, _hcCap; float _hcNextIdle = 4f, _hcIdleT = -9f;
    int _hcShown = -1; internal int _hcSwipeFrame = -9;
    RectTransform _petalRoot; RectTransform[] _petals; Vector4[] _petalV; Vector2[] _petalP; int _petalLvl = -1;

    static int HeroCount => CharacterRunner.SETS.Length;

    void BuildAlive()
    {
        BuildPetals();
        // ── hero card (left column, under the pass banner, same width as the banners)
        var ps = _P.ContainsKey("ps") ? _P["ps"] : new Rect(48, 284, 540, 112);
        var card = Panel(_safe, "L2_Hero", Pan, 14, true); _hc = card.rectTransform;
        _hc.anchorMin = _hc.anchorMax = new Vector2(0, 1); _hc.pivot = new Vector2(0, 1);
        _hc.sizeDelta = new Vector2(ps.width, 104f); _hc.anchoredPosition = new Vector2(ps.x, -(ps.yMax + 14f));
        card.GetComponent<Button>().onClick.AddListener(() => { if (Time.frameCount - _hcSwipeFrame <= 1) return; Sfx.Play("click", 0.7f); UIManager.Instance?.ShowCharSelect(); });
        card.gameObject.AddComponent<HeroSwipe>().owner = this;
        var bar = Go("y", card.transform, typeof(Image)).GetComponent<Image>(); bar.color = Yel; bar.raycastTarget = false;
        var br = bar.rectTransform; br.anchorMin = Vector2.zero; br.anchorMax = new Vector2(0, 1); br.pivot = new Vector2(0, 0.5f); br.offsetMin = new Vector2(0, 18); br.offsetMax = new Vector2(5, -18);

        Arrow(card.transform, -1); Arrow(card.transform, 1);

        _hcContent = (RectTransform)Go("content", card.transform).transform;
        _hcContent.anchorMin = Vector2.zero; _hcContent.anchorMax = Vector2.one; _hcContent.offsetMin = new Vector2(78, 0); _hcContent.offsetMax = new Vector2(-78, 0);
        _hcCg = _hcContent.gameObject.AddComponent<CanvasGroup>(); _hcCg.blocksRaycasts = false;
        var ab = Panel(_hcContent, "avabg", In2, 6); Place(ab.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(80, 80));
        _hcAva = Go("ava", ab.transform, typeof(RawImage)).GetComponent<RawImage>(); _hcAva.raycastTarget = false;
        var ar = _hcAva.rectTransform; ar.anchorMin = ar.anchorMax = new Vector2(0.5f, 0f); ar.pivot = new Vector2(0.5f, 0f); ar.sizeDelta = new Vector2(76, 76); ar.anchoredPosition = new Vector2(0, 2);
        _hcCap = T(_hcContent, "", 19, Yel, XBold); Place(_hcCap.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(100, 4), new Vector2(260, 26));
        _hcCap.gameObject.AddComponent<UILetterSpacing>().spacing = 2f;
        _hcName = T(_hcContent, "", 40, Txt, Heavy); Place(_hcName.gameObject, new Vector2(0, 0.5f), new Vector2(0, 1), new Vector2(98, 4), new Vector2(260, 48));
        // page dots, bottom-right of the content
        for (int i = 0; i < HeroCount; i++)
        {
            var d = Go("dot" + i, _hcContent, typeof(Image)).GetComponent<Image>(); d.raycastTarget = false;
            Place(d.gameObject, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-(HeroCount - 1 - i) * 14f, 14), new Vector2(8, 8));
        }
        ShowHero(CharacterRunner.PlayerChoice, 0);
    }

    void Arrow(Transform card, int dir)
    {
        var b = Go(dir < 0 ? "Prev" : "Next", card, typeof(Image), typeof(Button));
        var im = b.GetComponent<Image>(); im.color = new Color(1, 1, 1, 0.001f);   // invisible hit box, 72 x full height
        var bt = b.GetComponent<Button>(); bt.targetGraphic = im; bt.transition = Selectable.Transition.None;
        Click(bt, () => StepHero(dir));
        var r = (RectTransform)b.transform; r.anchorMin = new Vector2(dir < 0 ? 0 : 1, 0); r.anchorMax = new Vector2(dir < 0 ? 0 : 1, 1);
        r.pivot = new Vector2(dir < 0 ? 0 : 1, 0.5f); r.sizeDelta = new Vector2(76, 0); r.anchoredPosition = new Vector2(dir < 0 ? 6 : -4, 0);
        var plate = Panel(b.transform, "plate", Btn, 6); Place(plate.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 64));
        var ic = Icon(plate.transform, "chev", 34, Txt); Place(ic.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34));
        if (dir < 0) ic.rectTransform.localEulerAngles = new Vector3(0, 0, 180);   // the arrow icon, not a character
    }

    internal void StepHero(int dir)
    {
        int n = HeroCount, cur = Mathf.Abs(CharacterRunner.PlayerChoice) % n;
        int next = ((cur + dir) % n + n) % n;
        CharacterRunner.PlayerChoice = next;
        var pl = GameObject.Find("Player");
        if (pl != null && pl.TryGetComponent<CharacterRunner>(out var cr)) cr.SetCharacter(next);
        ShowHero(next, dir);
        Refresh();
    }

    void ShowHero(int hero, int dir)
    {
        if (_hcContent == null) return;
        hero = Mathf.Abs(hero) % HeroCount;
        _hcShown = hero;   // the target, so AliveTick doesn't treat a running crossfade as an outside change
        void Apply()
        {
            _hcAva.texture = Customize.AvaTex(hero);
            _hcName.text = ProfilePanel.HERO_NAMES[hero % ProfilePanel.HERO_NAMES.Length];
            _hcCap.text = L("YOUR HERO", "ТВОЙ ГЕРОЙ") + "  " + (hero + 1) + "/" + HeroCount;
            for (int i = 0; i < HeroCount; i++)
            {
                var d = _hcContent.Find("dot" + i); if (d == null) continue;
                d.GetComponent<Image>().color = i == hero ? Yel : new Color(Mut.r, Mut.g, Mut.b, 0.45f);
            }
        }
        if (dir == 0 || Opts.ReduceMotion) { Fx(_hcCg, null, 1f, 1f, Vector2.zero, Vector2.zero, 0f); Apply(); _hcCg.alpha = 1f; _hcContent.anchoredPosition = Vector2.zero; return; }
        // crossfade: out 90 ms towards the side you came from, in 140 ms from the side you go to (translate only)
        _hcContent.anchoredPosition = Vector2.zero;
        Fx(_hcCg, _hcContent, _hcCg.alpha, 0f, Vector2.zero, new Vector2(-dir * 26f, 0), 0.09f, () =>
        {
            Apply();
            _hcContent.anchoredPosition = Vector2.zero; _hcContent.localScale = Vector3.one;   // rest position (stretch, symmetric)
            Fx(_hcCg, _hcContent, 0f, 1f, new Vector2(dir * 26f, 0), Vector2.zero, 0.14f);
        }, 1f, 1f, true);
        _hcNextIdle = 5f;
    }

    void AliveTick()
    {
        if (_hc == null) return;
        // external changes (hero screen, onboarding, profile) follow on the card
        int pc = Mathf.Abs(CharacterRunner.PlayerChoice) % HeroCount;
        if (pc != _hcShown) ShowHero(pc, 0);
        // idle variant: a small breath + nod of the portrait every 4–7 s (uniform scale and a lift only)
        float dt = Time.unscaledDeltaTime;
        if (!Opts.ReduceMotion && (_hcNextIdle -= dt) <= 0f) { _hcNextIdle = Random.Range(4f, 7f); _hcIdleT = 0f; }
        if (_hcIdleT >= 0f)
        {
            _hcIdleT += dt; float a = Mathf.Clamp01(_hcIdleT / 0.7f), w = Mathf.Sin(a * Mathf.PI);
            _hcAva.rectTransform.anchoredPosition = new Vector2(0, 2 + 4f * w);
            float s = 1f + 0.035f * w; _hcAva.rectTransform.localScale = new Vector3(s, s, 1f);
            if (a >= 1f) _hcIdleT = -9f;
        }
        PetalTick(dt);
    }

    // ── U18 foreground petals ───────────────────────────────────────────────────────────────────
    void BuildPetals()
    {
        _petalRoot = (RectTransform)Go("L2_Petals", _root).transform; Stretch(_petalRoot); _petalRoot.SetAsFirstSibling();
        const int max = 14; _petalLvl = -1; _hcShown = -1;
        _petals = new RectTransform[max]; _petalV = new Vector4[max]; _petalP = new Vector2[max];
        var spr = SakuraPetals.MakePetal();
        for (int i = 0; i < max; i++)
        {
            var im = Go("p" + i, _petalRoot, typeof(Image)).GetComponent<Image>(); im.sprite = spr; im.raycastTarget = false; im.preserveAspect = true;
            float k = Random.Range(0.55f, 1f);
            im.color = new Color(1f, 0.9f, 0.93f, 0.35f + 0.45f * k);
            _petals[i] = im.rectTransform; _petals[i].sizeDelta = Vector2.one * Mathf.Lerp(16f, 34f, k);
            _petalV[i] = new Vector4(Random.Range(-70f, -30f) * k, Random.Range(-95f, -55f) * k, Random.Range(-90f, 90f), Random.Range(0f, 6.28f));
            _petalP[i] = new Vector2(Random.value, Random.value);
            _petals[i].gameObject.SetActive(false);
        }
    }
    int PetalCount()
    {
        if (Opts.ReduceMotion) return 0;
        int lv = GameSettings.Instance != null ? GameSettings.Instance.petals : 1;
        return lv <= 0 ? 0 : lv == 1 ? 6 : 14;
    }
    void PetalTick(float dt)
    {
        if (_petals == null) return;
        int n = PetalCount();
        if (n != _petalLvl) { _petalLvl = n; for (int i = 0; i < _petals.Length; i++) _petals[i].gameObject.SetActive(i < n); }
        if (n == 0) return;
        var size = _petalRoot.rect.size; if (size.x <= 0f) return;
        var par = LobbyVideo.Parallax * -1.6f;   // foreground moves against the background
        float t = Time.unscaledTime;
        for (int i = 0; i < n; i++)
        {
            var v = _petalV[i]; var p = _petalP[i];
            p.x += v.x * dt / size.x; p.y += v.y * dt / size.y;
            if (p.y < -0.06f || p.x < -0.06f) { p.y = 1.05f; p.x = Random.Range(0.1f, 1.2f); }
            _petalP[i] = p;
            float sway = Mathf.Sin(t * 1.3f + v.w) * 18f;
            _petals[i].anchorMin = _petals[i].anchorMax = Vector2.zero;
            _petals[i].anchoredPosition = new Vector2(p.x * size.x + sway, p.y * size.y) + par;
            _petals[i].localEulerAngles = new Vector3(0, 0, t * v.z + v.w * 57f);
        }
    }
}

/// U17: a horizontal swipe on the lobby hero card switches the hero (a tap still opens the hero screen).
/// Judged on pointer-up (press → release distance), which works for mouse and touch alike; the card's click is skipped then.
public class HeroSwipe : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    internal LobbyV2 owner;
    public void OnPointerDown(PointerEventData e) { }
    public void OnPointerUp(PointerEventData e)
    {
        var d = e.position - e.pressPosition;
        float min = Mathf.Max(24f, Screen.height * 0.05f);
        if (Mathf.Abs(d.x) > min && Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.2f && owner != null)
        { owner._hcSwipeFrame = Time.frameCount; owner.StepHero(d.x < 0 ? 1 : -1); }
    }
}
