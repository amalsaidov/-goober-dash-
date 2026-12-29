using UnityEngine;
using UnityEngine.UI;

/// KRIS 12-29 19:5x — «Авторы / Credits» (Settings > Other): the authors and licences of the third-party music / assets in the
/// build. Text = Resources/credits.txt (made from ~/goober-diag/assets_lib/CREDITS.md; CC-BY tracks need author + licence).
/// Review aid: ?screen=credits opens it over the lobby.
public class CreditsPanel : MonoBehaviour
{
    static CreditsPanel _i;
    public static bool IsOpen => _i != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if ((Application.absoluteURL ?? "").Contains("screen=credits")) { var go = new GameObject("CreditsBoot"); go.AddComponent<Late>(); }
    }
    class Late : MonoBehaviour { float _t; void Update() { _t += Time.unscaledDeltaTime; if (_t > 3f) { Open(); Destroy(gameObject); } } }

    public static void Open()
    {
        if (_i != null) return;
        var go = new GameObject("CreditsPanel", typeof(RectTransform));
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 900;
        var cs = go.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 1f;
        go.AddComponent<GraphicRaycaster>();
        _i = go.AddComponent<CreditsPanel>(); _i.Build();
        Debug.Log("[Credits] open");
    }

    static RectTransform Box(Transform p, string n, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(p, false);
        var rt = (RectTransform)g.transform; rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
        return rt;
    }

    void Build()
    {
        bool ru = LocalizationManager.Instance != null && LocalizationManager.Instance.Current == LocalizationManager.Lang.Russian;
        var scrim = Box(transform, "Scrim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var si = scrim.gameObject.AddComponent<Image>(); si.color = new Color(0.03f, 0.04f, 0.07f, 0.92f);
        scrim.gameObject.AddComponent<Button>().onClick.AddListener(Close);

        var card = Box(transform, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-640, -470), new Vector2(640, 470));
        UIKit.Rounded(card.gameObject.AddComponent<Image>(), UIKit.Rim);
        UIKit.Inset(card, "Fill", UIKit.Glass, 4f);

        var title = Box(card, "Title", new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -110), new Vector2(-200, -24));
        var tt = title.gameObject.AddComponent<Text>(); tt.text = ru ? "АВТОРЫ" : "CREDITS"; tt.fontSize = 56; tt.alignment = TextAnchor.MiddleLeft;
        tt.font = UIKit.Font(); tt.color = UIKit.Pink; tt.raycastTarget = false;

        var close = Box(card, "Close", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-190, -104), new Vector2(-30, -30));
        close.gameObject.AddComponent<Image>(); var cb = close.gameObject.AddComponent<Button>(); cb.onClick.AddListener(Close);
        var cl = Box(close, "Lbl", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var ct = cl.gameObject.AddComponent<Text>(); ct.text = ru ? "ЗАКРЫТЬ" : "CLOSE"; ct.fontSize = 26; ct.alignment = TextAnchor.MiddleCenter; ct.raycastTarget = false;
        UIKit.StyleButton(close.gameObject, true);

        // scroll area
        var view = Box(card, "View", Vector2.zero, Vector2.one, new Vector2(40, 34), new Vector2(-40, -124));
        view.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.012f);
        view.gameObject.AddComponent<RectMask2D>();
        var content = Box(view, "Content", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
        content.pivot = new Vector2(0.5f, 1f);
        var body = content.gameObject.AddComponent<Text>();
        var ta = Resources.Load<TextAsset>("credits");
        body.text = ta != null ? ta.text : "credits.txt missing";
        body.font = UIKit.Font(); body.fontSize = 28; body.lineSpacing = 1.15f; body.color = UIKit.Cream; body.alignment = TextAnchor.UpperLeft;
        body.horizontalOverflow = HorizontalWrapMode.Wrap; body.verticalOverflow = VerticalWrapMode.Overflow; body.supportRichText = true;
        var fit = content.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = view.gameObject.AddComponent<ScrollRect>(); sr.content = content; sr.viewport = view; sr.horizontal = false; sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f;
    }

    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
    }

    public static void Close()
    {
        if (_i == null) return;
        Sfx.Play("click");
        Destroy(_i.gameObject); _i = null;
    }
}
