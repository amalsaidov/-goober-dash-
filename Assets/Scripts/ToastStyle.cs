using UnityEngine;
using UnityEngine.UI;

/// Design audit D056: the race had three message looks (blue-striped centre banner, pink/olive rounded map-hint pill, the
/// lobby's dark plate). Now every in-race toast is the lobby toast: dark cut-corner plate, a yellow stripe on the left edge,
/// Fira Sans Condensed Bold. Used by UIManager.ShowMessage (centre banner) and OptsOverlay.Hint (first-time trap hints).
public static class ToastStyle
{
    public static readonly Color Bg = LobbyV2.Hex(0x0b0e15, 0.94f);

    public static void Apply(Image bg, Text t)
    {
        if (bg != null)
        {
            bg.sprite = LobbyV2.Cut(10); bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 2f; bg.color = Bg;
            foreach (var sh in bg.GetComponents<Shadow>()) Object.Destroy(sh);
            if (bg.transform.Find("ToastStripe") == null)
            {
                var s = new GameObject("ToastStripe", typeof(RectTransform), typeof(Image));
                s.layer = bg.gameObject.layer; s.transform.SetParent(bg.transform, false); s.transform.SetSiblingIndex(0);
                var im = s.GetComponent<Image>(); im.color = LobbyV2.Yel; im.raycastTarget = false;
                var r = (RectTransform)s.transform; r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 0.5f);
                r.offsetMin = new Vector2(0, 12); r.offsetMax = new Vector2(7, -12);
            }
        }
        if (t != null)
        {
            t.font = LobbyV2.Bold; t.fontStyle = FontStyle.Normal;
            foreach (var o in t.GetComponents<Shadow>()) Object.Destroy(o);   // Outline derives from Shadow
        }
    }
}
