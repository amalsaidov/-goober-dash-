using UnityEngine;
using UnityEngine.UI;

/// Animates the loading screen while it's visible: a filling progress bar, animated "LOADING..." dots,
/// U66: the player's hero (front idle art, never mirrored) with a soft breathe + one gameplay tip (EN/RU, rotating).
/// Uses unscaled time so it runs regardless of timeScale.
public class LoadingScreen : MonoBehaviour
{
    public RectTransform fill;
    public Text          label;
    public float         trackWidth = 560f;
    public float         fillSeconds = 1.1f;

    float _t, _tipT;
    int _tip;
    RawImage _hero; RectTransform _heroRt; int _heroShown = -1;
    Text _tipText;

    static readonly string[] TIPS_EN =
    {
        "Push off walls to climb shafts — jump again while sliding",
        "One jump only — time it: a short tap hops low, hold for full height",
        "DASH works in the air too — use it to cross big gaps",
        "Only the front half of the field goes through each round",
        "Checkpoints keep your progress — a fall is not the end",
        "Coins sit on the risky routes. Worth the gamble?",
        "Bounce pads throw you high — steer while you fly",
        "Each hero moves a little differently — try them all in the lobby",
        "At the start the gate holds a few seconds — find your spot in the crowd",
        "On a wall: DASH + JUMP together = a boost straight up",
        "Dash into a rival — he slides away. Two dashes head-on bounce both back",
        "Grab a bamboo staff, fan or mallet on the track — ATTACK swings it, rivals fly",
    };
    static readonly string[] TIPS_RU =
    {
        "Отталкивайся от стен, чтобы забираться в шахты — прыгай во время скольжения",
        "Прыжок один — выбирай момент: короткий тап — низко, держи — в полную высоту",
        "РЫВОК работает и в воздухе — так перелетают большие пропасти",
        "В каждом раунде дальше проходит только первая половина",
        "Чекпоинты сохраняют прогресс — падение ещё не конец",
        "Монеты лежат на рискованных путях. Рискнёшь?",
        "Батуты подбрасывают высоко — рули в полёте",
        "Каждый герой двигается по-своему — попробуй всех в лобби",
        "На старте ворота держат пару секунд — займи место в толпе",
        "На стене РЫВОК + ПРЫЖОК вместе = буст вверх",
        "Рывком в соперника — он уезжает по инерции. Рывок в рывок — отскакивают оба",
        "Хватай на трассе бамбук, веер или молот — УДАР им, и соперник улетает",
    };

    static bool Ru => LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;

    void EnsureBuilt()
    {
        if (_tipText != null) return;
        var font = label != null ? label.font : UIKit.Font();

        var hgo = new GameObject("LD_Hero", typeof(RectTransform), typeof(RawImage));
        hgo.transform.SetParent(transform, false);
        _heroRt = (RectTransform)hgo.transform;
        _heroRt.anchorMin = _heroRt.anchorMax = new Vector2(0.5f, 0.5f);
        _heroRt.pivot = new Vector2(0.5f, 0f);                         // feet on the bottom edge
        _heroRt.sizeDelta = new Vector2(540, 440);                      // 270x220 art at 2x
        _heroRt.anchoredPosition = new Vector2(-600, -330);
        _hero = hgo.GetComponent<RawImage>(); _hero.raycastTarget = false;

        // soft floor glow under the hero
        var sh = new GameObject("LD_HeroShadow", typeof(RectTransform), typeof(Image));
        sh.transform.SetParent(transform, false); sh.transform.SetSiblingIndex(hgo.transform.GetSiblingIndex());
        var srt = (RectTransform)sh.transform; srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
        srt.sizeDelta = new Vector2(300, 26); srt.anchoredPosition = new Vector2(-600, -330);
        var si = sh.GetComponent<Image>(); si.sprite = UIKit.Round(); si.type = Image.Type.Sliced;
        si.color = new Color(1f, 0.824f, 0.227f, 0.14f); si.raycastTarget = false;

        var tgo = new GameObject("LD_Tip", typeof(RectTransform), typeof(Text));
        tgo.transform.SetParent(transform, false);
        var trt = (RectTransform)tgo.transform; trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
        trt.sizeDelta = new Vector2(1040, 110); trt.anchoredPosition = new Vector2(120, -265);
        _tipText = tgo.GetComponent<Text>(); _tipText.font = font; _tipText.fontSize = 30;
        _tipText.alignment = TextAnchor.UpperCenter; _tipText.color = new Color(0.96f, 0.92f, 0.82f, 0.85f);
        _tipText.horizontalOverflow = HorizontalWrapMode.Wrap; _tipText.verticalOverflow = VerticalWrapMode.Overflow;
        _tipText.raycastTarget = false;

        // move the bar + label to the right of the hero so the two read as one block
        if (label != null) ((RectTransform)label.transform).anchoredPosition = new Vector2(120, -120);
        if (fill != null && fill.parent is RectTransform tr) tr.anchoredPosition = new Vector2(120, -175);
        var logo = transform.Find("GameLogo") as RectTransform;
        if (logo != null) logo.anchoredPosition = new Vector2(120, logo.anchoredPosition.y);
    }

    void ShowHero()
    {
        int h = Mathf.Max(0, CharacterRunner.PlayerChoice) % CharacterRunner.SETS.Length;
        if (h == _heroShown) return;
        _heroShown = h;
        var tex = Resources.Load<Texture2D>("Characters/" + CharacterRunner.SETS[h] + "_idle");
        _hero.texture = tex; _hero.enabled = tex != null;
        UIKit.FitTex(_heroRt, tex, 540, 440);   // KRIS 16:3x: keep the aspect (tight idle crop was stretched to 540x440)
    }

    void SetTip()
    {
        var arr = Ru ? TIPS_RU : TIPS_EN;
        _tipText.text = (Ru ? "СОВЕТ · " : "TIP · ") + arr[_tip % arr.Length];
    }

    void OnEnable()
    {
        EnsureBuilt();
        ShowHero();
        _t = 0f; _tipT = 0f;
        _tip = Random.Range(0, TIPS_EN.Length);
        SetTip();
        if (fill != null) { var s = fill.sizeDelta; s.x = 0f; fill.sizeDelta = s; }
        if (label != null) label.text = Ru ? "ЗАГРУЗКА" : "LOADING";
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        _t += dt; _tipT += dt;
        if (fill != null)
        {
            float p = Mathf.Clamp01(_t / fillSeconds);
            var s = fill.sizeDelta; s.x = trackWidth * p; fill.sizeDelta = s;
        }
        if (label != null)
        {
            int dots = ((int)(_t * 3f)) % 4;
            label.text = (Ru ? "ЗАГРУЗКА" : "LOADING") + new string('.', dots);
        }
        if (_heroRt != null)
        {   // breathe: tiny vertical stretch from the feet (no flip, no turn)
            float b = Opts.ReduceMotion ? 0f : Mathf.Sin(_t * 2.6f) * 0.018f;
            _heroRt.localScale = new Vector3(1f - b * 0.5f, 1f + b, 1f);
        }
        if (_tipT > 3.2f) { _tipT = 0f; _tip++; SetTip(); }
    }
}
